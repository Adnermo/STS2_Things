using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Audio;
using STS2_Things.Config;
using STS2_Things.Features.JourneyProps;

namespace STS2_Things.Visuals;

public partial class NJourneyTrainBackground
{
    private const string ParallelTurretIntactPath = "res://images/rooms/journey_train/journey_train_parallel_turret.png";
    private const string ParallelTurretWreckedPath = "res://images/rooms/journey_train/journey_train_parallel_turret_wrecked.png";

    private const float ParallelTurretWidth = 272.0f;
    private const float ParallelTurretHeight = 153.0f;
    private const float ParallelTurretBaseUvY = 0.9653f;

    // 3D depth separation (in room-px equivalent units) across the parallel track gap from the adjacent train
    // forward (+Z toward camera) to our foreground open-deck carriage where players stand!
    private const float ParallelTrackGapDepthZ = 420.0f;

    private static Texture2D? _sharedWreckSmokeTex;

    private Texture2D? _parallelTurretIntactTex;
    private Texture2D? _parallelTurretWreckedTex;
    private Control? _parallelCombatFxRoot;

    private readonly List<ParallelCarArmedRig> _parallelArmedRigs = new();
    private readonly List<ArmedTracerFx> _activeTracers = new();
    private readonly List<ArmedDebrisFx> _activeDebris = new();
    private readonly List<ArmedBlastPuffFx> _activeBlasts = new();

    private ThingsJourneyPropCombatSession? _boundParallelSession;
    private bool _parallelCombatControlled;
    private bool _parallelCombatEndedSubscribed;
    private int _parallelBindWaitFrames;
    private bool _parallelBindAttempted;
    private uint _fxRngState = 0x51A7BEEFu;

    private sealed class ParallelCarArmedRig
    {
        public required int CarIndex;
        public required ParallelTrainCarKind Kind;
        public required TextureRect CarNode;
        public required Vector2 TurretRoofBaseLocalPos;

        // Pure 2D cylindrical strip-mesh articulated turret (HumanFaceColumn / HumanFaceTower 2D transform!)
        public required NParallelTurret2D Turret2D;

        // Live 2D laser/optical lock-on line projected directly from the 2D muzzle tip toward target player
        public required Polygon2D LockAimBeam;

        // Wrecked state & continuous smoke/embers:
        public required TextureRect TurretWreckedRect;
        public required ShaderMaterial TurretWreckedMat;
        public required DirtyShaderCache TurretWreckedCache;
        public required CpuParticles2D WreckSmoke;
        public required CpuParticles2D WreckEmbers;

        public NParallelTrainCarTarget? TargetProxy;

        public bool IsTargetHighlighted;
        public float TargetHighlight;
        public float HitFlash;
        public float DamageRatio;
        public float WreckedProgress;
        public bool IsWrecked;
        public float WreckTiltSign;

        public float AimLockTimer;
        public float AimGlintTimer;
        public float CarShakeTimer;
        public Vector2? LockedAimTargetRoomPos;
        public float PendingWreckBlastTimer;
        public int PendingWreckBlastCount;
    }

    private sealed class ArmedTracerFx
    {
        public required Node2D Root;
        public required Vector2 StartPos;
        public required Vector2 EndPos;
        public required float Duration;
        public float Elapsed;
        public bool SpawnImpactOnEnd;
        public bool FrozenPreview;
    }

    private sealed class ArmedDebrisFx
    {
        public required Node2D Node;
        public required Vector2 Velocity;
        public required float AngularVelDeg;
        public required float Gravity;
        public required float Lifetime;
        public float Elapsed;
    }

    private sealed class ArmedBlastPuffFx
    {
        public required Node2D Node;
        public required float StartScale;
        public required float EndScale;
        public required Color BaseColor;
        public required float Lifetime;
        public float Elapsed;
    }

    public bool IsParallelTrainCombatControlled => _parallelCombatControlled;

    private static Vector2 GetTurretRoofUvForKind(ParallelTrainCarKind kind) => kind switch
    {
        ParallelTrainCarKind.ObservationCaboose => new Vector2(0.52f, 0.132f),
        ParallelTrainCarKind.RelicFlatbed => new Vector2(0.50f, 0.145f),
        ParallelTrainCarKind.DiningSalon => new Vector2(0.50f, 0.134f),
        ParallelTrainCarKind.Locomotive => new Vector2(0.35f, 0.140f),
        _ => new Vector2(0.50f, 0.134f),
    };

    private static Texture2D GetOrCreateWreckSmokeTexture()
    {
        if (_sharedWreckSmokeTex != null && GodotObject.IsInstanceValid(_sharedWreckSmokeTex))
            return _sharedWreckSmokeTex;

        var grad = new Gradient();
        grad.SetColor(0, new Color(0.14f, 0.13f, 0.13f, 0.80f));
        grad.AddPoint(0.45f, new Color(0.10f, 0.10f, 0.11f, 0.44f));
        grad.SetColor(grad.GetPointCount() - 1, new Color(0.08f, 0.08f, 0.09f, 0.0f));

        _sharedWreckSmokeTex = new GradientTexture2D
        {
            Width = 96,
            Height = 96,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0.0f),
            Gradient = grad,
        };
        return _sharedWreckSmokeTex;
    }

    private float NextFxFloat()
    {
        uint x = _fxRngState;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _fxRngState = x == 0u ? 0x6C8E9CF5u : x;
        return (_fxRngState & 0x00FFFFFFu) / 16777216.0f;
    }

    private float NextFxRange(float min, float max) => min + (max - min) * NextFxFloat();

    private void EnsureParallelTrainArmedVisuals()
    {
        if (SuppressArmedParallelTurrets || _parallelTrainTrackRoot == null || !GodotObject.IsInstanceValid(_parallelTrainTrackRoot))
            return;

        _parallelTurretIntactTex ??= LoadTextureIfExists(ParallelTurretIntactPath);
        _parallelTurretWreckedTex ??= LoadTextureIfExists(ParallelTurretWreckedPath);

        EnsureParallelCombatFxRoot();

        if (_parallelArmedRigs.Count == _parallelCarNodes.Count && _parallelArmedRigs.Count > 0)
        {
            for (int i = 0; i < _parallelArmedRigs.Count; i++)
            {
                ParallelCarArmedRig rig = _parallelArmedRigs[i];
                if (_parallelTurretWreckedTex != null && GodotObject.IsInstanceValid(rig.TurretWreckedRect))
                    rig.TurretWreckedRect.Texture = _parallelTurretWreckedTex;
                if (_parallelForestNearTex != null)
                    rig.TurretWreckedCache.SetTexture(ParamForestCanopyTex, _parallelForestNearTex);
            }
            ApplyArmedTrainPerfProfile();
            return;
        }

        _parallelArmedRigs.Clear();

        Texture2D? lightTex = ResourceLoader.Load<Texture2D>(SoftLightTexPath);
        Texture2D? dotTex = ResourceLoader.Load<Texture2D>(SoftDotTexPath);
        Texture2D smokeTex = GetOrCreateWreckSmokeTexture();

        var smokeLifeRamp = new Gradient();
        smokeLifeRamp.SetColor(0, new Color(0.18f, 0.16f, 0.15f, 0.0f));
        smokeLifeRamp.AddPoint(0.14f, new Color(0.15f, 0.14f, 0.14f, 0.84f));
        smokeLifeRamp.AddPoint(0.62f, new Color(0.10f, 0.10f, 0.11f, 0.50f));
        smokeLifeRamp.SetColor(smokeLifeRamp.GetPointCount() - 1, new Color(0.08f, 0.08f, 0.09f, 0.0f));

        for (int i = 0; i < _parallelCarNodes.Count && i < ParallelConsist.Length; i++)
        {
            TextureRect carNode = _parallelCarNodes[i];
            if (!GodotObject.IsInstanceValid(carNode))
                continue;

            ParallelTrainCarKind kind = ParallelConsist[i];
            Vector2 roofUv = GetTurretRoofUvForKind(kind);
            Vector2 roofBaseLocal = new(ParallelCarWidth * roofUv.X, ParallelCarHeight * roofUv.Y);

            // 1) Pure 2D Cylindrical Articulated Turret seated flush on the carriage roof beam!
            var turret2D = new NParallelTurret2D
            {
                Name = $"ParallelTurret2D_{i}",
                Position = roofBaseLocal + new Vector2(0.0f, 3.0f),
            };
            carNode.AddChild(turret2D);
            turret2D.EnsureBuilt();
            turret2D.SetTargetAngles(NParallelTurret2D.PatrolYawDeg, NParallelTurret2D.PatrolPitchDownDeg, snapImmediate: true);

            // 2) Sleek 2D crimson-amber lock-on optical sight line emerging directly from the projected 2D muzzle!
            var lockBeam = new Polygon2D
            {
                Name = $"ParallelTurretLockBeam_{i}",
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                Color = new Color(1.0f, 0.36f, 0.12f, 0.0f),
                Visible = false,
            };
            _parallelCombatFxRoot!.AddChild(lockBeam);

            // 3) Blown-Off Wrecked Turret Stump (hidden while intact; revealed cleanly on destruction!)
            (ShaderMaterial wreckedMat, DirtyShaderCache wreckedCache) = CreateTurretShaderMaterial(i, ParallelTurretWidth);
            wreckedCache.SetFloat(ParamWreckedProgress, 0.0f);
            var wreckedRect = new TextureRect
            {
                Name = $"ParallelTurretWrecked_{i}",
                MouseFilter = MouseFilterEnum.Ignore,
                Material = wreckedMat,
                Texture = _parallelTurretWreckedTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                Position = new Vector2(
                    roofBaseLocal.X - ParallelTurretWidth * 0.56f,
                    roofBaseLocal.Y - ParallelTurretHeight * ParallelTurretBaseUvY),
                Size = new Vector2(ParallelTurretWidth, ParallelTurretHeight),
                Visible = false,
            };
            carNode.AddChild(wreckedRect);

            var wreckSmoke = new CpuParticles2D
            {
                Name = $"ParallelCarWreckSmoke_{i}",
                Texture = smokeTex,
                Position = roofBaseLocal + new Vector2(0.0f, -18.0f),
                Amount = 28,
                Lifetime = 1.95f,
                Preprocess = 0.0f,
                LocalCoords = true,
                EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
                EmissionRectExtents = new Vector2(78.0f, 16.0f),
                Direction = new Vector2(-0.84f, -0.54f).Normalized(),
                Spread = 22.0f,
                Gravity = new Vector2(-115.0f, -58.0f),
                InitialVelocityMin = 95.0f,
                InitialVelocityMax = 185.0f,
                ScaleAmountMin = 0.62f,
                ScaleAmountMax = 1.65f,
                ColorRamp = smokeLifeRamp,
                Color = new Color(0.22f, 0.20f, 0.20f, 0.72f),
                Emitting = false,
            };
            carNode.AddChild(wreckSmoke);

            var wreckEmbers = new CpuParticles2D
            {
                Name = $"ParallelCarWreckEmbers_{i}",
                Texture = dotTex ?? lightTex,
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                Position = roofBaseLocal + new Vector2(0.0f, 12.0f),
                Amount = 22,
                Lifetime = 1.35f,
                Preprocess = 0.0f,
                LocalCoords = true,
                EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
                EmissionRectExtents = new Vector2(115.0f, 44.0f),
                Direction = new Vector2(-0.78f, -0.62f).Normalized(),
                Spread = 28.0f,
                Gravity = new Vector2(-120.0f, -24.0f),
                InitialVelocityMin = 90.0f,
                InitialVelocityMax = 240.0f,
                ScaleAmountMin = 0.018f,
                ScaleAmountMax = 0.046f,
                Color = new Color(1.0f, 0.56f, 0.14f, 0.96f),
                ColorRamp = CreateSoftFadeGradient(new Color(1.0f, 0.64f, 0.18f, 1.0f), 1.0f),
                Emitting = false,
            };
            carNode.AddChild(wreckEmbers);

            _parallelArmedRigs.Add(new ParallelCarArmedRig
            {
                CarIndex = i,
                Kind = kind,
                CarNode = carNode,
                TurretRoofBaseLocalPos = roofBaseLocal,
                Turret2D = turret2D,
                LockAimBeam = lockBeam,
                TurretWreckedRect = wreckedRect,
                TurretWreckedMat = wreckedMat,
                TurretWreckedCache = wreckedCache,
                WreckSmoke = wreckSmoke,
                WreckEmbers = wreckEmbers,
                WreckTiltSign = i % 2 == 0 ? -1.0f : 1.0f,
            });
        }

        ApplyArmedTrainPerfProfile();
    }

    private void ApplyArmedTrainPerfProfile()
    {
        for (int i = 0; i < _parallelArmedRigs.Count; i++)
        {
            ParallelCarArmedRig rig = _parallelArmedRigs[i];
            SyncRigWreckSmokeAmount(rig);
            ThingsPerfProfile.ApplyParticleScale(rig.WreckEmbers, TrainParticleLowPerfRatio, TrainParticleMinAmount);
        }
    }

    private static void SyncRigWreckSmokeAmount(ParallelCarArmedRig rig)
    {
        if (!GodotObject.IsInstanceValid(rig.WreckSmoke) || rig.WreckSmoke.IsQueuedForDeletion())
            return;

        int baseAmount = rig.IsWrecked ? 30 : (rig.DamageRatio >= 0.40f ? 12 : 28);
        int targetAmount = ThingsPerfProfile.ScaleParticleAmount(baseAmount, TrainParticleLowPerfRatio, TrainParticleMinAmount);
        if (rig.WreckSmoke.Amount != targetAmount)
            rig.WreckSmoke.Amount = targetAmount;
    }

    private void EnsureParallelCombatFxRoot()
    {
        if (_bgRoot == null || !GodotObject.IsInstanceValid(_bgRoot))
            return;

        if (_parallelCombatFxRoot != null && GodotObject.IsInstanceValid(_parallelCombatFxRoot))
            return;

        _parallelCombatFxRoot = new Control
        {
            Name = "ParallelTrainCombatFxRoot",
            MouseFilter = MouseFilterEnum.Ignore,
            ZAsRelative = true,
            ZIndex = 2,
        };
        _bgRoot.AddChild(_parallelCombatFxRoot);
    }

    private (ShaderMaterial Mat, DirtyShaderCache Cache) CreateTurretShaderMaterial(int carIndex, float widthRoomPx)
    {
        var mat = new ShaderMaterial
        {
            Shader = _parallelCarLightingShader,
            ResourceLocalToScene = true,
        };
        var cache = new DirtyShaderCache(mat);
        cache.SetFloat(ParamCarSeed, carIndex * 1.73f + 0.91f);
        cache.SetFloat(ParamIsLocomotive, 0.0f);
        cache.SetFloat(ParamIsCaboose, 0.0f);
        cache.SetFloat(ParamCarRoomUWidth, widthRoomPx / SegmentNominalWidth);
        if (_parallelForestNearTex != null)
            cache.SetTexture(ParamForestCanopyTex, _parallelForestNearTex);
        return (mat, cache);
    }

    /// <summary>
    /// Solves the exact 2D cylindrical turntable yaw (degrees: 0 = dead front facing foreground deck, -90 = left, +90 = right)
    /// and barrel pitch-down angle from carriage <paramref name="rig"/>'s rooftop turntable toward foreground deck coordinate
    /// <paramref name="targetRoomPos"/>, ensuring pixel-exact 2D screen collinearity between the drawn barrel and target!
    /// </summary>
    private (float YawDeg, float PitchDownDeg) Solve2DCylindricalAimToRoomTarget(ParallelCarArmedRig rig, Vector2 targetRoomPos)
    {
        Vector2 roofRoom = GodotObject.IsInstanceValid(rig.CarNode) && GodotObject.IsInstanceValid(rig.Turret2D)
            ? rig.CarNode.Position + rig.Turret2D.Position
            : GetParallelTurretTrunnionRoomPos(rig.CarIndex) + new Vector2(0.0f, 78.0f);

        float yawRad = 0.0f;
        float pitchDownDeg = 20.0f;
        for (int iter = 0; iter < 3; iter++)
        {
            Vector2 estTrunnion = roofRoom + new Vector2(
                56.0f * MathF.Sin(yawRad),
                -37.12f - 42.5f * NParallelTurret2D.CosAlpha + 56.0f * MathF.Cos(yawRad) * NParallelTurret2D.SinAlpha);
            float dx = targetRoomPos.X - estTrunnion.X;
            float dyDown = targetRoomPos.Y - estTrunnion.Y;
            float dzForward = ParallelTrackGapDepthZ;

            yawRad = MathF.Atan2(dx, dzForward);
            float horizDist = MathF.Sqrt(dx * dx + dzForward * dzForward);
            // Exact analytical inverse of NParallelTurret2D's cylindrical overhead projection (`projY = sin(p)*cosA + cos(p)*cosY*sinA`)
            float tanPitch = ((dyDown / MathF.Max(60.0f, horizDist)) - MathF.Cos(yawRad) * NParallelTurret2D.SinAlpha) / NParallelTurret2D.CosAlpha;
            pitchDownDeg = Mathf.RadToDeg(MathF.Atan(tanPitch));
        }

        return (
            NParallelTurret2D.WrapAngleDeg(Mathf.RadToDeg(yawRad)),
            Mathf.Clamp(pitchDownDeg, NParallelTurret2D.MinPitchDownDeg, NParallelTurret2D.MaxPitchDownDeg));
    }

    private void StepArmedParallelTrain(float dt)
    {
        if (_currentTheme != TrainBackdropTheme.ParallelForestTrain || SuppressParallelConsist || SuppressArmedParallelTurrets)
            return;

        if (!_parallelBindAttempted &&
            _boundParallelSession == null &&
            NCombatRoom.Instance != null &&
            GodotObject.IsInstanceValid(NCombatRoom.Instance) &&
            NCombatRoom.Instance.Mode == CombatRoomMode.ActiveCombat)
        {
            if (_parallelBindWaitFrames < 2)
            {
                _parallelBindWaitFrames++;
            }
            else
            {
                _parallelBindAttempted = true;
                TryBindParallelArmedCombatSession();
            }
        }

        if (_deterministicTimeSec.HasValue)
            return;

        List<Vector2>? cachedPlayerChests = null;
        int activeCombatCar = _boundParallelSession != null && !_boundParallelSession.IsSwitchingParallelCar
            ? _boundParallelSession.ActiveParallelCarIndex
            : -1;

        for (int i = 0; i < _parallelArmedRigs.Count; i++)
        {
            ParallelCarArmedRig rig = _parallelArmedRigs[i];
            float highlightTarget = rig.IsTargetHighlighted && !rig.IsWrecked ? 1.0f : 0.0f;
            rig.TargetHighlight = Mathf.Lerp(rig.TargetHighlight, highlightTarget, 1.0f - Mathf.Exp(-14.0f * dt));

            if (rig.HitFlash > 0.0f)
                rig.HitFlash = Mathf.Max(0.0f, rig.HitFlash - dt / 0.18f);
            if (rig.CarShakeTimer > 0.0f)
                rig.CarShakeTimer = Mathf.Max(0.0f, rig.CarShakeTimer - dt);
            if (rig.AimLockTimer > 0.0f)
                rig.AimLockTimer = Mathf.Max(0.0f, rig.AimLockTimer - dt);
            if (rig.AimGlintTimer > 0.0f)
                rig.AimGlintTimer = Mathf.Max(0.0f, rig.AimGlintTimer - dt);

            if (rig.IsWrecked && rig.WreckedProgress < 1.0f)
                rig.WreckedProgress = Mathf.Min(1.0f, rig.WreckedProgress + dt / 0.42f);

            if (rig.PendingWreckBlastCount > 0)
            {
                rig.PendingWreckBlastTimer -= dt;
                if (rig.PendingWreckBlastTimer <= 0.0f)
                {
                    rig.PendingWreckBlastCount--;
                    rig.PendingWreckBlastTimer = 0.09f;
                    SpawnCarriageExplosionBurst(rig, isPrimary: false);
                }
            }

            if (!rig.IsWrecked && GodotObject.IsInstanceValid(rig.Turret2D))
            {
                bool isActiveTrack = i == activeCombatCar;
                bool highTorqueLock = rig.AimLockTimer > 0.0f;

                if (highTorqueLock && rig.LockedAimTargetRoomPos.HasValue)
                {
                    // Locked cleanly onto targeted foreground player during aiming & rapid-fire volley!
                    (float lockYaw, float lockPitch) = Solve2DCylindricalAimToRoomTarget(rig, rig.LockedAimTargetRoomPos.Value);
                    rig.Turret2D.SetTargetAngles(lockYaw, lockPitch, snapImmediate: false);
                }
                else if (isActiveTrack)
                {
                    // Confirmed rhythm (A2): Active carriage performs a menacing slow 2D cylindrical sentry sweep toward our deck!
                    cachedPlayerChests ??= CollectLivingPlayerChestRoomPositions();
                    (float baseYaw, float basePitch) = Solve2DCylindricalAimToRoomTarget(rig, cachedPlayerChests[0]);
                    float sweepWave = Mathf.Sin(_elapsedSec * 0.92f + i * 1.4f);
                    // Sweep smoothly between side-patrol profile and angled front-left sentry watch
                    float patrolYaw = Mathf.Lerp(baseYaw - 24.0f, baseYaw + 10.0f, sweepWave * 0.5f + 0.5f);
                    float patrolPitch = Mathf.Clamp(basePitch * 0.72f + Mathf.Cos(_elapsedSec * 0.72f + i) * 3.5f, 6.0f, 34.0f);
                    rig.Turret2D.SetTargetAngles(patrolYaw, patrolPitch, snapImmediate: false);
                }
                else
                {
                    // Inactive carriages cruise smoothly along the parallel tracks with calm subtle patrol scan
                    float idleYaw = NParallelTurret2D.PatrolYawDeg + Mathf.Sin(_elapsedSec * 0.48f + i * 2.1f) * 11.0f;
                    float idlePitch = NParallelTurret2D.PatrolPitchDownDeg + Mathf.Cos(_elapsedSec * 0.62f + i) * 2.5f;
                    rig.Turret2D.SetTargetAngles(idleYaw, idlePitch, snapImmediate: false);
                }

                rig.Turret2D.StepKinematics(dt, highTorqueLock);
            }
        }

        StepArmedTransientVfx(dt);
    }

    private void TryBindParallelArmedCombatSession()
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room) || room.Mode != CombatRoomMode.ActiveCombat)
            return;

        CombatState? combatState = null;
        foreach (NCreature c in room.CreatureNodes)
        {
            if (GodotObject.IsInstanceValid(c) && c.Entity?.CombatState is CombatState cs)
            {
                combatState = cs;
                break;
            }
        }
        if (combatState == null)
            return;

        if (!ThingsJourneyPropRegistry.TryGetSession(combatState, out ThingsJourneyPropCombatSession? session) ||
            session == null ||
            !session.IsParallelTrainSession)
        {
            return;
        }

        EnsureParallelTrainNodes();
        EnsureParallelTrainArmedVisuals();

        CleanupArmedParallelTrainSession();

        _boundParallelSession = session;
        _parallelCombatControlled = true;

        session.ParallelCarAiming += OnParallelCarAiming;
        session.ParallelCarShotFired += OnParallelCarShotFired;
        session.ParallelCarWrecked += OnParallelCarWrecked;
        session.ParallelCarSwitched += OnParallelCarSwitched;

        if (!_parallelCombatEndedSubscribed && CombatManager.Instance != null)
        {
            CombatManager.Instance.CombatEnded += OnParallelTrainCombatEnded;
            _parallelCombatEndedSubscribed = true;
        }

        int initialCar = Math.Clamp(
            session.ActiveParallelCarIndex >= 0 ? session.ActiveParallelCarIndex : 1,
            0,
            ParallelConsist.Length - 1);
        SetParallelTargetCar(initialCar, snapImmediate: true);

        Vector2 railAnchorInCar = new(ParallelCarWidth * 0.5f, ParallelCarHeight * ParallelCarWheelUvY);

        for (int i = 0; i < _parallelArmedRigs.Count; i++)
        {
            ParallelCarArmedRig rig = _parallelArmedRigs[i];
            ThingsPropInstance? carProp = session.FindParallelCarProp(rig.CarIndex);
            if (carProp == null)
                continue;

            rig.IsWrecked = carProp.IsBroken;
            rig.WreckedProgress = carProp.IsBroken ? 1.0f : 0.0f;
            rig.DamageRatio = carProp.ShadowCreature.MaxHp > 0
                ? Math.Clamp(1.0f - carProp.ShadowCreature.CurrentHp / (float)carProp.ShadowCreature.MaxHp, 0.0f, 1.0f)
                : 0.0f;
            ApplyRigTurretAndSmokeMode(rig);

            bool isActive = !session.IsSwitchingParallelCar &&
                session.ActiveParallelCarIndex == rig.CarIndex &&
                !carProp.IsBroken;

            // Start active turret in classic side-profile so the player gets to WATCH it smoothly rotate into sentry watch!
            if (GodotObject.IsInstanceValid(rig.Turret2D))
                rig.Turret2D.SetTargetAngles(NParallelTurret2D.PatrolYawDeg, NParallelTurret2D.PatrolPitchDownDeg, snapImmediate: true);

            var targetProxy = new NParallelTrainCarTarget();
            rig.CarNode.AddChild(targetProxy);
            targetProxy.Initialize(
                this,
                carProp,
                rig.CarIndex,
                railAnchorInCar,
                rig.TurretRoofBaseLocalPos - railAnchorInCar);
            targetProxy.SetActiveCombatTarget(isActive);
            rig.TargetProxy = targetProxy;
        }
    }

    private void OnParallelTrainCombatEnded(CombatRoom _)
    {
        CleanupArmedParallelTrainSession();
    }

    private void CleanupArmedParallelTrainSession()
    {
        if (_boundParallelSession != null)
        {
            _boundParallelSession.ParallelCarAiming -= OnParallelCarAiming;
            _boundParallelSession.ParallelCarShotFired -= OnParallelCarShotFired;
            _boundParallelSession.ParallelCarWrecked -= OnParallelCarWrecked;
            _boundParallelSession.ParallelCarSwitched -= OnParallelCarSwitched;
            _boundParallelSession = null;
        }

        if (_parallelCombatEndedSubscribed && CombatManager.Instance != null)
        {
            CombatManager.Instance.CombatEnded -= OnParallelTrainCombatEnded;
            _parallelCombatEndedSubscribed = false;
        }

        _parallelCombatControlled = false;
        _parallelBindAttempted = false;
        _parallelBindWaitFrames = 0;

        for (int i = 0; i < _parallelArmedRigs.Count; i++)
        {
            ParallelCarArmedRig rig = _parallelArmedRigs[i];
            if (rig.TargetProxy != null && GodotObject.IsInstanceValid(rig.TargetProxy))
                rig.TargetProxy.QueueFree();
            rig.TargetProxy = null;
            if (GodotObject.IsInstanceValid(rig.LockAimBeam))
                rig.LockAimBeam.Visible = false;
        }

        ClearArmedTransientVfx();
    }

    internal void SetParallelCarTargetHighlight(int carIndex, bool highlighted)
    {
        if (carIndex < 0 || carIndex >= _parallelArmedRigs.Count)
            return;

        _parallelArmedRigs[carIndex].IsTargetHighlighted = highlighted;
    }

    internal void OnParallelCarVisualDamaged(int carIndex, int unblockedDamage, float damageRatio)
    {
        if (carIndex < 0 || carIndex >= _parallelArmedRigs.Count)
            return;

        ParallelCarArmedRig rig = _parallelArmedRigs[carIndex];
        rig.HitFlash = 1.0f;
        rig.CarShakeTimer = 0.24f;
        rig.DamageRatio = Math.Clamp(damageRatio, 0.0f, 1.0f);
        if (GodotObject.IsInstanceValid(rig.Turret2D))
            rig.Turret2D.AddAngularImpulse(NextFxRange(-85.0f, 85.0f), NextFxRange(-95.0f, 95.0f));
        ApplyRigTurretAndSmokeMode(rig);

        Vector2 impactOrigin = GetParallelCarMidHullRoomPos(carIndex);
        int shardCount = Math.Clamp(6 + unblockedDamage / 5, 6, 12);
        SpawnMetalDebrisBurst(impactOrigin, shardCount, speedMin: 160.0f, speedMax: 410.0f, includeEmbers: true);
    }

    private void OnParallelCarAiming(ThingsPropInstance prop)
    {
        int idx = prop.ParallelCarIndex;
        if (idx < 0 || idx >= _parallelArmedRigs.Count)
            return;

        ParallelCarArmedRig rig = _parallelArmedRigs[idx];
        if (rig.IsWrecked || !GodotObject.IsInstanceValid(rig.Turret2D))
            return;

        List<Vector2> targets = CollectLivingPlayerChestRoomPositions();
        Vector2 primaryTarget = targets[0];
        (float yawDeg, float pitchDeg) = Solve2DCylindricalAimToRoomTarget(rig, primaryTarget);

        rig.LockedAimTargetRoomPos = primaryTarget;
        rig.AimLockTimer = 1.05f;
        rig.AimGlintTimer = 0.38f;
        rig.Turret2D.SetTargetAngles(yawDeg, pitchDeg, snapImmediate: false);

        float yawErr = NParallelTurret2D.ShortestAngleDeltaDeg(rig.Turret2D.CurrentYawDeg, yawDeg);
        float pitchErr = pitchDeg - rig.Turret2D.CurrentPitchDownDeg;
        rig.Turret2D.AddAngularImpulse(
            MathF.Sign(yawErr) * MathF.Min(180.0f, MathF.Abs(yawErr) * 3.8f),
            MathF.Sign(pitchErr) * MathF.Min(140.0f, MathF.Abs(pitchErr) * 3.8f));

        ThingsSfx.Play(ThingsSfx.TrainTurretAim, volumeDb: 5.4f);
    }

    private void OnParallelCarShotFired(ThingsPropInstance prop, int shotIndex, int totalShots)
    {
        _ = totalShots;
        int idx = prop.ParallelCarIndex;
        if (idx < 0 || idx >= _parallelArmedRigs.Count)
            return;

        ParallelCarArmedRig rig = _parallelArmedRigs[idx];
        if (rig.IsWrecked || !GodotObject.IsInstanceValid(rig.Turret2D))
            return;

        ThingsSfx.Play(ThingsSfx.TrainMgShot, volumeDb: 5.5f);

        List<Vector2> targetPositions = CollectLivingPlayerChestRoomPositions();
        // In multiplayer co-op, sweep horizontally across every living player across the burst!
        int primaryIdx = shotIndex % targetPositions.Count;
        Vector2 primaryTarget = targetPositions[primaryIdx];
        (float shotYaw, float shotPitch) = Solve2DCylindricalAimToRoomTarget(rig, primaryTarget);

        rig.LockedAimTargetRoomPos = primaryTarget;
        rig.AimLockTimer = 0.55f;
        rig.AimGlintTimer = 0.0f;
        rig.Turret2D.SetTargetAngles(shotYaw, shotPitch, snapImmediate: true);
        rig.Turret2D.TriggerShotRecoil(flashStrength: 1.0f);

        Vector2 muzzlePos = GetParallelTurretMuzzleRoomPos(idx);
        Vector2 ejectPos = GetParallelTurretEjectRoomPos(idx);
        SpawnShellCasing(ejectPos, rig.Turret2D.CurrentYawDeg);

        for (int i = 0; i < targetPositions.Count; i++)
        {
            Vector2 jitter = i == primaryIdx
                ? new Vector2(NextFxRange(-8.0f, 8.0f), NextFxRange(-10.0f, 8.0f))
                : new Vector2(NextFxRange(-18.0f, 18.0f), NextFxRange(-20.0f, 16.0f));
            SpawnBulletTracer(muzzlePos, targetPositions[i] + jitter, duration: 0.11f, frozenPreview: false);
        }
    }

    private void OnParallelCarWrecked(ThingsPropInstance prop, ThingsFloorPickupInstance? spawnedPickup, int cooldownTurns)
    {
        _ = cooldownTurns;
        int idx = prop.ParallelCarIndex;
        if (idx < 0 || idx >= _parallelArmedRigs.Count)
            return;

        ParallelCarArmedRig rig = _parallelArmedRigs[idx];
        rig.IsWrecked = true;
        rig.IsTargetHighlighted = false;
        rig.TargetHighlight = 0.0f;
        rig.DamageRatio = 1.0f;
        rig.HitFlash = 1.0f;
        rig.CarShakeTimer = 0.44f;
        rig.AimLockTimer = 0.0f;
        rig.AimGlintTimer = 0.0f;
        rig.PendingWreckBlastCount = 3;
        rig.PendingWreckBlastTimer = 0.07f;

        ThingsSfx.Play(ThingsSfx.TrainCarWreck, volumeDb: 6.5f);

        ApplyRigTurretAndSmokeMode(rig);
        SpawnCarriageExplosionBurst(rig, isPrimary: true);
        LaunchBlownOffTurret(rig);

        Vector2 roofOrigin = GetParallelCarRoofTurretRoomPos(idx);
        SpawnMetalDebrisBurst(roofOrigin, count: 18, speedMin: 240.0f, speedMax: 640.0f, includeEmbers: true);

        if (spawnedPickup != null && _propLayer != null && GodotObject.IsInstanceValid(_propLayer))
        {
            float spreadX = ((idx % 3) - 1) * 76.0f;
            float spreadY = (idx / 3) * 26.0f;
            Vector2 deckDropPos = new(168.0f + spreadX, 118.0f + spreadY);
            _propLayer.SpawnFloorPickupAt(spawnedPickup, deckDropPos, startHeightPx: 255.0f);
        }
    }

    private void OnParallelCarSwitched(int newCarIndex, ThingsPropInstance newProp)
    {
        _ = newProp;
        int clamped = Math.Clamp(newCarIndex, 0, ParallelConsist.Length - 1);

        ThingsSfx.Play(ThingsSfx.TrainCarShift, volumeDb: 5.8f);
        SetParallelTargetCar(clamped, snapImmediate: false);

        for (int i = 0; i < _parallelArmedRigs.Count; i++)
        {
            ParallelCarArmedRig rig = _parallelArmedRigs[i];
            if (rig.TargetProxy != null && GodotObject.IsInstanceValid(rig.TargetProxy))
            {
                rig.TargetProxy.SetActiveCombatTarget(i == clamped && !rig.IsWrecked);
            }
        }
    }

    private void ApplyRigTurretAndSmokeMode(ParallelCarArmedRig rig)
    {
        if (GodotObject.IsInstanceValid(rig.Turret2D))
            rig.Turret2D.SetRenderActive(!rig.IsWrecked);
        if (GodotObject.IsInstanceValid(rig.LockAimBeam) && rig.IsWrecked)
            rig.LockAimBeam.Visible = false;
        if (GodotObject.IsInstanceValid(rig.TurretWreckedRect))
            rig.TurretWreckedRect.Visible = rig.IsWrecked;

        if (GodotObject.IsInstanceValid(rig.WreckSmoke))
        {
            if (rig.IsWrecked)
            {
                rig.WreckSmoke.Emitting = true;
                int targetAmount = ThingsPerfProfile.ScaleParticleAmount(30, TrainParticleLowPerfRatio, TrainParticleMinAmount);
                if (rig.WreckSmoke.Amount != targetAmount)
                    rig.WreckSmoke.Amount = targetAmount;
                rig.WreckSmoke.ScaleAmountMin = 0.72f;
                rig.WreckSmoke.ScaleAmountMax = 1.78f;
                rig.WreckSmoke.Color = new Color(0.16f, 0.15f, 0.15f, 0.84f);
            }
            else if (rig.DamageRatio >= 0.40f)
            {
                rig.WreckSmoke.Emitting = true;
                int targetAmount = ThingsPerfProfile.ScaleParticleAmount(12, TrainParticleLowPerfRatio, TrainParticleMinAmount);
                if (rig.WreckSmoke.Amount != targetAmount)
                    rig.WreckSmoke.Amount = targetAmount;
                rig.WreckSmoke.ScaleAmountMin = 0.36f;
                rig.WreckSmoke.ScaleAmountMax = 0.82f;
                rig.WreckSmoke.Color = new Color(0.32f, 0.31f, 0.30f, 0.44f);
            }
            else
            {
                rig.WreckSmoke.Emitting = false;
            }
        }

        if (GodotObject.IsInstanceValid(rig.WreckEmbers))
        {
            rig.WreckEmbers.Emitting = rig.IsWrecked;
        }
    }

    private void UpdateLockAimBeam(ParallelCarArmedRig rig)
    {
        if (!GodotObject.IsInstanceValid(rig.LockAimBeam))
            return;

        float glintNorm = Mathf.Clamp(rig.AimGlintTimer / 0.38f, 0.0f, 1.0f);
        if (rig.IsWrecked || glintNorm <= 0.02f || !rig.LockedAimTargetRoomPos.HasValue)
        {
            rig.LockAimBeam.Visible = false;
            return;
        }

        Vector2 startPos = GetParallelTurretMuzzleRoomPos(rig.CarIndex);
        Vector2 endPos = rig.LockedAimTargetRoomPos.Value;
        Vector2 delta = endPos - startPos;
        float len = delta.Length();
        if (len < 12.0f)
        {
            rig.LockAimBeam.Visible = false;
            return;
        }

        Vector2 dir = delta / len;
        Vector2 perp = new(-dir.Y, dir.X);
        float pulse = Mathf.Sin(glintNorm * MathF.PI);

        rig.LockAimBeam.Visible = true;
        rig.LockAimBeam.Position = Vector2.Zero;
        rig.LockAimBeam.Color = new Color(1.0f, 0.34f, 0.12f, 0.44f * pulse);
        rig.LockAimBeam.Polygon =
        [
            startPos + perp * 2.4f,
            endPos + perp * 0.7f,
            endPos - perp * 0.7f,
            startPos - perp * 2.4f,
        ];
    }

    private void ApplyArmedParallelCarFrameOverlay(
        int carIndex,
        float t,
        float travel,
        float dir,
        float accelFx,
        float brakeFx,
        float roomUMin)
    {
        if (carIndex < 0 || carIndex >= _parallelArmedRigs.Count)
            return;

        ParallelCarArmedRig rig = _parallelArmedRigs[carIndex];
        TextureRect carNode = rig.CarNode;
        if (!GodotObject.IsInstanceValid(carNode))
            return;

        if (!carNode.Visible)
        {
            if (GodotObject.IsInstanceValid(rig.Turret2D))
                rig.Turret2D.SetRenderActive(false);
            if (GodotObject.IsInstanceValid(rig.LockAimBeam))
                rig.LockAimBeam.Visible = false;
            return;
        }

        float wreck = rig.WreckedProgress;
        float sagY = wreck * 10.5f;
        float wreckTiltDeg = wreck * 2.15f * rig.WreckTiltSign;

        float shakeX = 0.0f;
        float shakeY = 0.0f;
        if (rig.CarShakeTimer > 0.0f)
        {
            float amp = MathF.Min(1.0f, rig.CarShakeTimer / 0.24f);
            shakeX = Mathf.Sin(t * 58.0f + carIndex * 3.1f) * 9.5f * amp;
            shakeY = Mathf.Cos(t * 47.0f + carIndex * 2.2f) * 5.0f * amp;
        }

        carNode.Position += new Vector2(shakeX, sagY + shakeY);
        carNode.RotationDegrees += wreckTiltDeg;

        if (carIndex < _parallelCarCaches.Count)
        {
            DirtyShaderCache carCache = _parallelCarCaches[carIndex];
            carCache.SetFloat(ParamHitFlash, rig.HitFlash);
            carCache.SetFloat(ParamTargetHighlight, rig.TargetHighlight);
            carCache.SetFloat(ParamDamageRatio, rig.DamageRatio);
            carCache.SetFloat(ParamWreckedProgress, wreck);
        }

        float carCenterX = carNode.Position.X + ParallelCarWidth * 0.5f;
        bool onScreen = MathF.Abs(carCenterX) < 1950.0f;

        if (GodotObject.IsInstanceValid(rig.Turret2D))
        {
            bool shouldRender = !rig.IsWrecked && onScreen;
            rig.Turret2D.SetRenderActive(shouldRender);
            if (shouldRender)
            {
                // Approximate dappled cathedral forest sunbeam sweep in sync with carriage scrolling!
                float sunPhase = (roomUMin + 0.18f + travel * dir * 0.72f) * MathF.Tau * 1.4f;
                float sunOpen = 0.52f + 0.42f * MathF.Sin(sunPhase);
                float lampAlert = Mathf.Clamp(
                    MathF.Max(rig.AimGlintTimer / 0.38f, rig.AimLockTimer > 0.0f ? 0.65f : 0.0f),
                    0.0f,
                    1.0f);
                rig.Turret2D.SetLightingAndDamageState(t, sunOpen, rig.DamageRatio, rig.TargetHighlight, rig.HitFlash, lampAlert);
            }
        }

        UpdateLockAimBeam(rig);

        if (GodotObject.IsInstanceValid(rig.TurretWreckedRect) && rig.TurretWreckedRect.Visible)
        {
            float turretRoomUMin = roomUMin + (rig.TurretRoofBaseLocalPos.X / SegmentNominalWidth);
            SyncTurretShaderParams(
                rig.TurretWreckedCache,
                t,
                travel,
                dir,
                turretRoomUMin,
                0.0f,
                brakeFx,
                rig.HitFlash,
                0.0f,
                0.0f,
                0.0f);
        }
    }

    private void ApplyArmedLocomotiveWreckOverride()
    {
        int locoIndex = ParallelConsist.Length - 1;
        if (locoIndex < 0 || locoIndex >= _parallelArmedRigs.Count)
            return;

        ParallelCarArmedRig locoRig = _parallelArmedRigs[locoIndex];
        if (!locoRig.IsWrecked && locoRig.WreckedProgress < 0.35f)
            return;

        float alive = Mathf.Clamp(1.0f - locoRig.WreckedProgress, 0.0f, 1.0f);
        if (_parallelLocoHeadlamp != null && GodotObject.IsInstanceValid(_parallelLocoHeadlamp))
        {
            Color c = _parallelLocoHeadlamp.Modulate;
            _parallelLocoHeadlamp.Modulate = new Color(c.R, c.G, c.B, c.A * alive);
        }
        if (_parallelLocoSteam != null && GodotObject.IsInstanceValid(_parallelLocoSteam) && alive < 0.25f)
            _parallelLocoSteam.Emitting = false;
        if (_parallelLocoEmbers != null && GodotObject.IsInstanceValid(_parallelLocoEmbers) && alive < 0.25f)
            _parallelLocoEmbers.Emitting = false;
    }

    private static void SyncTurretShaderParams(
        DirtyShaderCache cache,
        float t,
        float travel,
        float dir,
        float roomUMin,
        float accelFx,
        float brakeFx,
        float hitFlash,
        float targetHighlight,
        float damageRatio,
        float wreckedProgress)
    {
        cache.SetFloat(ParamTimeSec, t);
        cache.SetFloat(ParamTravelOffset, travel);
        cache.SetFloat(ParamMotionDirection, dir);
        cache.SetFloat(ParamCarRoomUMin, roomUMin);
        cache.SetFloat(ParamAccelFactor, accelFx);
        cache.SetFloat(ParamBrakeFactor, brakeFx);
        cache.SetFloat(ParamHitFlash, hitFlash);
        cache.SetFloat(ParamTargetHighlight, targetHighlight);
        cache.SetFloat(ParamDamageRatio, damageRatio);
        cache.SetFloat(ParamWreckedProgress, wreckedProgress);
    }

    /// <summary>
    /// Returns the exact live 2D cylindrical room-space trunnion pivot of carriage <paramref name="carIndex"/>'s turret.
    /// </summary>
    public Vector2 GetParallelTurretTrunnionRoomPos(int carIndex)
    {
        int clamped = Math.Clamp(carIndex, 0, ParallelConsist.Length - 1);
        if (clamped < _parallelArmedRigs.Count &&
            GodotObject.IsInstanceValid(_parallelArmedRigs[clamped].CarNode) &&
            GodotObject.IsInstanceValid(_parallelArmedRigs[clamped].Turret2D))
        {
            ParallelCarArmedRig rig = _parallelArmedRigs[clamped];
            return rig.CarNode.Position + rig.Turret2D.Position + rig.Turret2D.GetProjectedTrunnionOffsetFromRoofAnchor();
        }

        Vector2 roofUv = GetTurretRoofUvForKind(ParallelConsist[clamped]);
        float centerX = (clamped - CurrentParallelCarPosition) * ParallelCarPitch;
        float topY = ParallelRailTopY - ParallelCarHeight * ParallelCarWheelUvY;
        return new Vector2(centerX + (roofUv.X - 0.5f) * ParallelCarWidth, topY + ParallelCarHeight * roofUv.Y - 68.0f);
    }

    /// <summary>
    /// Returns the live 2D screen-space projected aiming unit vector of carriage <paramref name="carIndex"/>'s gun barrel.
    /// </summary>
    public Vector2 GetParallelTurretBarrelDirectionRoom(int carIndex)
    {
        int clamped = Math.Clamp(carIndex, 0, ParallelConsist.Length - 1);
        if (clamped < _parallelArmedRigs.Count && GodotObject.IsInstanceValid(_parallelArmedRigs[clamped].Turret2D))
            return _parallelArmedRigs[clamped].Turret2D.GetProjectedBarrelDir2D();
        return new Vector2(-0.98f, 0.18f).Normalized();
    }

    /// <summary>
    /// Returns the canonical directional unit vector (+X right, +Y up, +Z forward toward foreground deck) of carriage <paramref name="carIndex"/>.
    /// </summary>
    public Vector3 GetParallelTurretBarrelForwardVector(int carIndex)
    {
        int clamped = Math.Clamp(carIndex, 0, ParallelConsist.Length - 1);
        if (clamped < _parallelArmedRigs.Count && GodotObject.IsInstanceValid(_parallelArmedRigs[clamped].Turret2D))
            return _parallelArmedRigs[clamped].Turret2D.GetBarrelForwardVector();
        return new Vector3(-1.0f, 0.0f, 0.0f);
    }

    /// <summary>
    /// Returns the exact live 2D cylindrical room-space muzzle tip of carriage <paramref name="carIndex"/>'s machine gun!
    /// </summary>
    public Vector2 GetParallelTurretMuzzleRoomPos(int carIndex)
    {
        int clamped = Math.Clamp(carIndex, 0, ParallelConsist.Length - 1);
        if (clamped < _parallelArmedRigs.Count &&
            GodotObject.IsInstanceValid(_parallelArmedRigs[clamped].CarNode) &&
            GodotObject.IsInstanceValid(_parallelArmedRigs[clamped].Turret2D))
        {
            ParallelCarArmedRig rig = _parallelArmedRigs[clamped];
            return rig.CarNode.Position + rig.Turret2D.Position + rig.Turret2D.GetProjectedMuzzleOffsetFromRoofAnchor();
        }

        return GetParallelTurretTrunnionRoomPos(clamped) + new Vector2(-115.0f, 18.0f);
    }

    private Vector2 GetParallelTurretEjectRoomPos(int carIndex)
    {
        int clamped = Math.Clamp(carIndex, 0, ParallelConsist.Length - 1);
        if (clamped < _parallelArmedRigs.Count &&
            GodotObject.IsInstanceValid(_parallelArmedRigs[clamped].CarNode) &&
            GodotObject.IsInstanceValid(_parallelArmedRigs[clamped].Turret2D))
        {
            ParallelCarArmedRig rig = _parallelArmedRigs[clamped];
            return rig.CarNode.Position + rig.Turret2D.Position + rig.Turret2D.GetProjectedEjectOffsetFromRoofAnchor();
        }
        return GetParallelTurretTrunnionRoomPos(clamped) + new Vector2(42.0f, -18.0f);
    }

    private Vector2 GetParallelCarRoofTurretRoomPos(int carIndex)
    {
        int clamped = Math.Clamp(carIndex, 0, ParallelConsist.Length - 1);
        if (clamped < _parallelArmedRigs.Count && GodotObject.IsInstanceValid(_parallelArmedRigs[clamped].CarNode))
        {
            ParallelCarArmedRig rig = _parallelArmedRigs[clamped];
            return rig.CarNode.Position + rig.TurretRoofBaseLocalPos + new Vector2(0.0f, -40.0f);
        }
        return GetParallelTurretTrunnionRoomPos(clamped) + new Vector2(0.0f, 18.0f);
    }

    private Vector2 GetParallelCarMidHullRoomPos(int carIndex)
    {
        int clamped = Math.Clamp(carIndex, 0, ParallelConsist.Length - 1);
        if (clamped < _parallelCarNodes.Count && GodotObject.IsInstanceValid(_parallelCarNodes[clamped]))
        {
            return _parallelCarNodes[clamped].Position + new Vector2(ParallelCarWidth * 0.5f, ParallelCarHeight * 0.44f);
        }
        float centerX = (clamped - CurrentParallelCarPosition) * ParallelCarPitch;
        float topY = ParallelRailTopY - ParallelCarHeight * ParallelCarWheelUvY;
        return new Vector2(centerX, topY + ParallelCarHeight * 0.44f);
    }

    private List<Vector2> CollectLivingPlayerChestRoomPositions()
    {
        var targets = new List<Vector2>();
        if (_parallelCombatFxRoot != null &&
            GodotObject.IsInstanceValid(_parallelCombatFxRoot) &&
            NCombatRoom.Instance is { } room &&
            GodotObject.IsInstanceValid(room))
        {
            Transform2D invFx = _parallelCombatFxRoot.GetGlobalTransformWithCanvas().AffineInverse();
            foreach (NCreature node in room.CreatureNodes)
            {
                if (!GodotObject.IsInstanceValid(node) ||
                    node.Entity == null ||
                    !node.Entity.IsPlayer ||
                    !node.Entity.IsAlive)
                {
                    continue;
                }

                Vector2 chestGlobal = node.Visuals?.VfxSpawnPosition != null && GodotObject.IsInstanceValid(node.Visuals.VfxSpawnPosition)
                    ? node.Visuals.VfxSpawnPosition.GlobalPosition
                    : node.GlobalPosition + new Vector2(0.0f, -110.0f);
                targets.Add(invFx * chestGlobal);
            }
        }

        if (targets.Count == 0)
            targets.Add(new Vector2(-460.0f, 150.0f));

        return targets;
    }

    private void SpawnBulletTracer(Vector2 startPos, Vector2 endPos, float duration, bool frozenPreview, float previewProgress = 0.52f)
    {
        EnsureParallelCombatFxRoot();
        if (_parallelCombatFxRoot == null || !GodotObject.IsInstanceValid(_parallelCombatFxRoot))
            return;

        Vector2 delta = endPos - startPos;
        float angle = delta.Angle();

        var root = new Node2D
        {
            Name = "ParallelMgTracer",
            Position = frozenPreview ? startPos.Lerp(endPos, Mathf.Clamp(previewProgress, 0.05f, 0.95f)) : startPos,
            Rotation = angle,
        };

        var glowBeam = new Polygon2D
        {
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
            Color = new Color(1.0f, 0.56f, 0.14f, 0.88f),
            Polygon =
            [
                new Vector2(-185.0f, -2.5f),
                new Vector2(28.0f, -7.5f),
                new Vector2(46.0f, 0.0f),
                new Vector2(28.0f, 7.5f),
                new Vector2(-185.0f, 2.5f),
            ],
        };
        root.AddChild(glowBeam);

        var hotCore = new Polygon2D
        {
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
            Color = new Color(1.0f, 0.97f, 0.84f, 0.98f),
            Polygon =
            [
                new Vector2(-120.0f, -1.0f),
                new Vector2(24.0f, -3.2f),
                new Vector2(36.0f, 0.0f),
                new Vector2(24.0f, 3.2f),
                new Vector2(-120.0f, 1.0f),
            ],
        };
        root.AddChild(hotCore);

        _parallelCombatFxRoot.AddChild(root);
        _activeTracers.Add(new ArmedTracerFx
        {
            Root = root,
            StartPos = startPos,
            EndPos = endPos,
            Duration = MathF.Max(0.05f, duration),
            Elapsed = frozenPreview ? duration * previewProgress : 0.0f,
            SpawnImpactOnEnd = !frozenPreview,
            FrozenPreview = frozenPreview,
        });
    }

    private void SpawnShellCasing(Vector2 ejectPos, float currentYawDeg)
    {
        EnsureParallelCombatFxRoot();
        if (_parallelCombatFxRoot == null || !GodotObject.IsInstanceValid(_parallelCombatFxRoot))
            return;

        // Eject perpendicular to the 3D cupola facing direction
        float ejectDirX = MathF.Cos(Mathf.DegToRad(currentYawDeg)) >= 0.0f
            ? (currentYawDeg <= 0.0f ? 1.0f : -1.0f)
            : -1.0f;
        var casing = new Polygon2D
        {
            Name = "BrassShellCasing",
            Position = ejectPos,
            Color = new Color(0.95f, 0.78f, 0.34f, 0.98f),
            Polygon =
            [
                new Vector2(-6.0f, -2.4f),
                new Vector2(6.0f, -2.4f),
                new Vector2(6.0f, 2.4f),
                new Vector2(-6.0f, 2.4f),
            ],
        };
        _parallelCombatFxRoot.AddChild(casing);

        _activeDebris.Add(new ArmedDebrisFx
        {
            Node = casing,
            Velocity = new Vector2(NextFxRange(90.0f, 220.0f) * ejectDirX, NextFxRange(-310.0f, -190.0f)),
            AngularVelDeg = NextFxRange(540.0f, 1080.0f) * ejectDirX,
            Gravity = 1350.0f,
            Lifetime = 0.78f,
        });
    }

    private void SpawnImpactSparkBurst(Vector2 impactPos)
    {
        EnsureParallelCombatFxRoot();
        if (_parallelCombatFxRoot == null || !GodotObject.IsInstanceValid(_parallelCombatFxRoot))
            return;

        Texture2D? lightTex = ResourceLoader.Load<Texture2D>(SoftLightTexPath);
        if (lightTex != null)
        {
            var flash = new Sprite2D
            {
                Name = "TracerImpactFlash",
                Texture = lightTex,
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                Position = impactPos,
                Scale = new Vector2(0.32f, 0.32f),
                Modulate = new Color(1.0f, 0.72f, 0.24f, 0.95f),
            };
            _parallelCombatFxRoot.AddChild(flash);
            _activeBlasts.Add(new ArmedBlastPuffFx
            {
                Node = flash,
                StartScale = 0.26f,
                EndScale = 0.78f,
                BaseColor = new Color(1.0f, 0.72f, 0.24f, 0.95f),
                Lifetime = 0.16f,
            });
        }

        SpawnMetalDebrisBurst(impactPos, count: 5, speedMin: 140.0f, speedMax: 340.0f, includeEmbers: true);
    }

    private void SpawnCarriageExplosionBurst(ParallelCarArmedRig rig, bool isPrimary)
    {
        EnsureParallelCombatFxRoot();
        if (_parallelCombatFxRoot == null || !GodotObject.IsInstanceValid(_parallelCombatFxRoot))
            return;

        Vector2 baseCenter = isPrimary
            ? GetParallelCarRoofTurretRoomPos(rig.CarIndex)
            : GetParallelCarMidHullRoomPos(rig.CarIndex) + new Vector2(NextFxRange(-220.0f, 220.0f), NextFxRange(-125.0f, 45.0f));

        Texture2D? lightTex = ResourceLoader.Load<Texture2D>(SoftLightTexPath);
        Texture2D smokeTex = GetOrCreateWreckSmokeTexture();

        var sootPuff = new Sprite2D
        {
            Name = "WreckBlastSoot",
            Texture = smokeTex,
            Position = baseCenter + new Vector2(NextFxRange(-24.0f, 24.0f), NextFxRange(-14.0f, 14.0f)),
            Scale = Vector2.One * (isPrimary ? 1.5f : 1.05f),
            Modulate = new Color(0.14f, 0.12f, 0.12f, 0.88f),
        };
        _parallelCombatFxRoot.AddChild(sootPuff);
        _activeBlasts.Add(new ArmedBlastPuffFx
        {
            Node = sootPuff,
            StartScale = isPrimary ? 1.35f : 0.95f,
            EndScale = isPrimary ? 4.40f : 3.10f,
            BaseColor = new Color(0.16f, 0.14f, 0.14f, 0.86f),
            Lifetime = isPrimary ? 0.82f : 0.64f,
        });

        if (lightTex != null)
        {
            var fireball = new Sprite2D
            {
                Name = "WreckBlastFireball",
                Texture = lightTex,
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                Position = baseCenter,
                Scale = Vector2.One * (isPrimary ? 0.55f : 0.36f),
                Modulate = new Color(1.0f, 0.56f, 0.14f, 0.98f),
            };
            _parallelCombatFxRoot.AddChild(fireball);
            _activeBlasts.Add(new ArmedBlastPuffFx
            {
                Node = fireball,
                StartScale = isPrimary ? 0.48f : 0.34f,
                EndScale = isPrimary ? 2.35f : 1.65f,
                BaseColor = new Color(1.0f, 0.56f, 0.14f, 0.98f),
                Lifetime = isPrimary ? 0.36f : 0.28f,
            });
        }
    }

    private void LaunchBlownOffTurret(ParallelCarArmedRig rig)
    {
        EnsureParallelCombatFxRoot();
        if (_parallelCombatFxRoot == null || !GodotObject.IsInstanceValid(_parallelCombatFxRoot) || _parallelTurretIntactTex == null)
            return;

        Vector2 startPos = GetParallelCarRoofTurretRoomPos(rig.CarIndex);
        Vector2 texSize = _parallelTurretIntactTex.GetSize();
        float sx = texSize.X > 1.0f ? ParallelTurretWidth / texSize.X : 0.5f;
        float sy = texSize.Y > 1.0f ? ParallelTurretHeight / texSize.Y : 0.5f;

        var flyingTurret = new Sprite2D
        {
            Name = "BlownOffTurretDebris",
            Texture = _parallelTurretIntactTex,
            Position = startPos,
            Scale = new Vector2(sx, sy),
            Modulate = new Color(0.76f, 0.68f, 0.62f, 1.0f),
        };
        _parallelCombatFxRoot.AddChild(flyingTurret);

        _activeDebris.Add(new ArmedDebrisFx
        {
            Node = flyingTurret,
            Velocity = new Vector2(NextFxRange(-260.0f, -110.0f), NextFxRange(-680.0f, -520.0f)),
            AngularVelDeg = NextFxRange(-560.0f, -320.0f),
            Gravity = 1480.0f,
            Lifetime = 1.15f,
        });
    }

    private void SpawnMetalDebrisBurst(Vector2 origin, int count, float speedMin, float speedMax, bool includeEmbers)
    {
        EnsureParallelCombatFxRoot();
        if (_parallelCombatFxRoot == null || !GodotObject.IsInstanceValid(_parallelCombatFxRoot))
            return;

        for (int i = 0; i < count; i++)
        {
            bool isEmber = includeEmbers && i % 3 == 0;
            float w = isEmber ? NextFxRange(5.0f, 10.0f) : NextFxRange(9.0f, 22.0f);
            float h = isEmber ? NextFxRange(4.0f, 8.0f) : NextFxRange(6.0f, 15.0f);
            Color col = isEmber
                ? new Color(1.0f, NextFxRange(0.45f, 0.80f), 0.14f, 1.0f)
                : (i % 2 == 0
                    ? new Color(0.24f, 0.25f, 0.27f, 1.0f)
                    : new Color(0.58f, 0.44f, 0.22f, 1.0f));

            var shard = new Polygon2D
            {
                Position = origin + new Vector2(NextFxRange(-28.0f, 28.0f), NextFxRange(-18.0f, 18.0f)),
                Color = col,
                Polygon =
                [
                    new Vector2(-w * 0.5f, -h * 0.4f),
                    new Vector2(w * 0.45f, -h * 0.55f),
                    new Vector2(w * 0.55f, h * 0.45f),
                    new Vector2(-w * 0.4f, h * 0.5f),
                ],
            };
            if (isEmber)
                shard.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

            _parallelCombatFxRoot.AddChild(shard);

            float angle = NextFxRange(-MathF.PI * 0.94f, -MathF.PI * 0.06f);
            float speed = NextFxRange(speedMin, speedMax);
            _activeDebris.Add(new ArmedDebrisFx
            {
                Node = shard,
                Velocity = new Vector2(MathF.Cos(angle) * speed, MathF.Sin(angle) * speed),
                AngularVelDeg = NextFxRange(-720.0f, 720.0f),
                Gravity = isEmber ? 720.0f : 1380.0f,
                Lifetime = NextFxRange(0.45f, 0.98f),
            });
        }
    }

    private void StepArmedTransientVfx(float dt)
    {
        for (int i = _activeTracers.Count - 1; i >= 0; i--)
        {
            ArmedTracerFx tr = _activeTracers[i];
            if (!GodotObject.IsInstanceValid(tr.Root))
            {
                _activeTracers.RemoveAt(i);
                continue;
            }

            if (tr.FrozenPreview)
                continue;

            tr.Elapsed += dt;
            float u = Mathf.Clamp(tr.Elapsed / tr.Duration, 0.0f, 1.0f);
            tr.Root.Position = tr.StartPos.Lerp(tr.EndPos, u);
            if (u >= 1.0f)
            {
                if (tr.SpawnImpactOnEnd)
                    SpawnImpactSparkBurst(tr.EndPos);
                tr.Root.QueueFree();
                _activeTracers.RemoveAt(i);
            }
        }

        for (int i = _activeDebris.Count - 1; i >= 0; i--)
        {
            ArmedDebrisFx d = _activeDebris[i];
            if (!GodotObject.IsInstanceValid(d.Node))
            {
                _activeDebris.RemoveAt(i);
                continue;
            }

            d.Elapsed += dt;
            float u = d.Elapsed / d.Lifetime;
            if (u >= 1.0f)
            {
                d.Node.QueueFree();
                _activeDebris.RemoveAt(i);
                continue;
            }

            d.Velocity += new Vector2(0.0f, d.Gravity * dt);
            d.Node.Position += d.Velocity * dt;
            d.Node.RotationDegrees += d.AngularVelDeg * dt;
            if (u > 0.68f)
            {
                Color c = d.Node.Modulate;
                d.Node.Modulate = new Color(c.R, c.G, c.B, Mathf.Clamp((1.0f - u) / 0.32f, 0.0f, 1.0f));
            }
        }

        for (int i = _activeBlasts.Count - 1; i >= 0; i--)
        {
            ArmedBlastPuffFx b = _activeBlasts[i];
            if (!GodotObject.IsInstanceValid(b.Node))
            {
                _activeBlasts.RemoveAt(i);
                continue;
            }

            b.Elapsed += dt;
            float u = b.Elapsed / b.Lifetime;
            if (u >= 1.0f)
            {
                b.Node.QueueFree();
                _activeBlasts.RemoveAt(i);
                continue;
            }

            float easeOut = 1.0f - (1.0f - u) * (1.0f - u);
            float scale = Mathf.Lerp(b.StartScale, b.EndScale, easeOut);
            b.Node.Scale = new Vector2(scale, scale);
            float alpha = (1.0f - u) * (1.0f - u * 0.35f) * b.BaseColor.A;
            b.Node.Modulate = new Color(b.BaseColor.R, b.BaseColor.G, b.BaseColor.B, Mathf.Clamp(alpha, 0.0f, 1.0f));
        }
    }

    private void ClearArmedTransientVfx()
    {
        for (int i = 0; i < _activeTracers.Count; i++)
        {
            if (GodotObject.IsInstanceValid(_activeTracers[i].Root))
                _activeTracers[i].Root.QueueFree();
        }
        _activeTracers.Clear();

        for (int i = 0; i < _activeDebris.Count; i++)
        {
            if (GodotObject.IsInstanceValid(_activeDebris[i].Node))
                _activeDebris[i].Node.QueueFree();
        }
        _activeDebris.Clear();

        for (int i = 0; i < _activeBlasts.Count; i++)
        {
            if (GodotObject.IsInstanceValid(_activeBlasts[i].Node))
                _activeBlasts[i].Node.QueueFree();
        }
        _activeBlasts.Clear();
    }

    /// <summary>
    /// Deterministically rotates carriage <paramref name="carIndex"/>'s 2D cylindrical turret toward foreground deck
    /// coordinate <paramref name="targetRoomPos"/> and returns its directional vector!
    /// </summary>
    public Vector3 AimParallelTurretAtRoomPos(
        int carIndex,
        Vector2 targetRoomPos,
        bool snapImmediate = true,
        float recoilNorm = 0.0f,
        float aimGlintNorm = 0.0f)
    {
        EnsureParallelTrainNodes();
        EnsureParallelTrainArmedVisuals();

        if (_layersBound)
            ApplyFrameUniforms();

        if (carIndex < 0 || carIndex >= _parallelArmedRigs.Count)
            return GetParallelTurretBarrelForwardVector(carIndex);

        ParallelCarArmedRig rig = _parallelArmedRigs[carIndex];
        (float yawDeg, float pitchDeg) = Solve2DCylindricalAimToRoomTarget(rig, targetRoomPos);
        rig.LockedAimTargetRoomPos = targetRoomPos;
        rig.AimGlintTimer = Mathf.Clamp(aimGlintNorm, 0.0f, 1.0f) * 0.38f;
        rig.AimLockTimer = aimGlintNorm > 0.05f ? 0.5f : 0.0f;

        if (GodotObject.IsInstanceValid(rig.Turret2D))
        {
            rig.Turret2D.SetTargetAngles(yawDeg, pitchDeg, snapImmediate);
            rig.Turret2D.SetDeterministicFx(recoilNorm, muzzleFlashNorm: 0.0f, lampAlert: aimGlintNorm);
        }

        if (_layersBound)
            ApplyFrameUniforms();

        return GetParallelTurretBarrelForwardVector(carIndex);
    }

    /// <summary>
    /// Deterministically sets explicit 2D cylindrical turntable yaw &amp; pitch angles on carriage <paramref name="carIndex"/>.
    /// </summary>
    public void SetDeterministicParallelTurret2DAngles(
        int carIndex,
        float yawDeg,
        float pitchDownDeg,
        float recoilNorm = 0.0f,
        float muzzleFlashNorm = 0.0f,
        float lampAlert = 0.0f)
    {
        EnsureParallelTrainNodes();
        EnsureParallelTrainArmedVisuals();

        if (carIndex < 0 || carIndex >= _parallelArmedRigs.Count)
            return;

        ParallelCarArmedRig rig = _parallelArmedRigs[carIndex];
        rig.LockedAimTargetRoomPos = null;
        rig.AimGlintTimer = 0.0f;
        if (GodotObject.IsInstanceValid(rig.Turret2D))
        {
            rig.Turret2D.SetTargetAngles(yawDeg, pitchDownDeg, snapImmediate: true);
            rig.Turret2D.SetDeterministicFx(recoilNorm, muzzleFlashNorm, lampAlert);
        }

        if (_layersBound)
            ApplyFrameUniforms();
    }

    /// <summary>
    /// Deterministically drives a carriage's battle-damage, scrapped-wreck transformation, smoke/embers,
    /// aim highlight, and hit flash for automated visual probes without a live CombatState.
    /// </summary>
    public void SetDeterministicParallelCarVisualState(
        int carIndex,
        float damageRatio,
        float wreckedProgress,
        float targetHighlight = 0.0f,
        float hitFlash = 0.0f)
    {
        EnsureParallelTrainNodes();
        EnsureParallelTrainArmedVisuals();

        if (carIndex < 0 || carIndex >= _parallelArmedRigs.Count)
            return;

        ParallelCarArmedRig rig = _parallelArmedRigs[carIndex];
        rig.DamageRatio = Mathf.Clamp(damageRatio, 0.0f, 1.0f);
        rig.WreckedProgress = Mathf.Clamp(wreckedProgress, 0.0f, 1.0f);
        rig.IsWrecked = rig.WreckedProgress >= 0.5f;
        rig.TargetHighlight = Mathf.Clamp(targetHighlight, 0.0f, 1.0f);
        rig.IsTargetHighlighted = rig.TargetHighlight > 0.05f;
        rig.HitFlash = Mathf.Clamp(hitFlash, 0.0f, 1.0f);

        ApplyRigTurretAndSmokeMode(rig);
        if (rig.IsWrecked)
        {
            if (GodotObject.IsInstanceValid(rig.WreckSmoke))
            {
                rig.WreckSmoke.Preprocess = 1.6f;
                rig.WreckSmoke.Restart();
            }
            if (GodotObject.IsInstanceValid(rig.WreckEmbers))
            {
                rig.WreckEmbers.Preprocess = 1.1f;
                rig.WreckEmbers.Restart();
            }
        }

        if (_layersBound)
            ApplyFrameUniforms();
    }

    /// <summary>
    /// Deterministically rotates <paramref name="carIndex"/>'s 3D turret to aim directly at the foreground player,
    /// freezes a volumetric 3D muzzle flash + coaxial barrel recoil + barrel heat glow, and spawns glowing 2D bullet
    /// tracers emerging pixel-exact from the live projected 3D gun muzzle!
    /// </summary>
    public void TriggerPreviewMachineGunVolley(
        int carIndex,
        IReadOnlyList<Vector2> targetRoomPositions,
        float tracerProgress = 0.52f)
    {
        EnsureParallelTrainNodes();
        EnsureParallelTrainArmedVisuals();

        if (carIndex < 0 || carIndex >= _parallelArmedRigs.Count || targetRoomPositions.Count == 0)
            return;

        AimParallelTurretAtRoomPos(carIndex, targetRoomPositions[0], snapImmediate: true, recoilNorm: 0.58f, aimGlintNorm: 0.0f);

        ParallelCarArmedRig rig = _parallelArmedRigs[carIndex];
        if (GodotObject.IsInstanceValid(rig.Turret2D))
            rig.Turret2D.SetDeterministicFx(recoilNorm: 0.58f, muzzleFlashNorm: 0.95f, lampAlert: 0.95f, barrelHeat: 0.85f);

        if (_layersBound)
            ApplyFrameUniforms();

        Vector2 muzzlePos = GetParallelTurretMuzzleRoomPos(carIndex);
        for (int i = 0; i < targetRoomPositions.Count; i++)
        {
            float p = Mathf.Clamp(tracerProgress - i * 0.14f, 0.22f, 0.84f);
            SpawnBulletTracer(muzzlePos, targetRoomPositions[i], duration: 0.11f, frozenPreview: true, previewProgress: p);
        }
    }
}
