using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace STS2_Things.Visuals;

/// <summary>
/// Living stop-motion Vintage Scrapbook Collage aura &amp; attack VFX mounted on 想象之兽's
/// <see cref="NCreature"/> while in Collage Form:
///   - Persistent behind-body halo: giant ticking antique brass armillary ring + interlocking
///     counter-ticking gears + 5 orbiting torn-paper cutout scraps quantized at 7 FPS, with
///     reactive attack/cast/hurt aura pulses (<see cref="TriggerPulse"/>).
///   - <see cref="PlayScissorSnipVfx"/>: 2-beat antique tailor's scissor snip (steep downward cut
///     on beat 0, counter-diagonal rising heavy double-cut stitch shear on beat 1).
///   - <see cref="PlayScrapBurstVfx"/>: bursts tumbling ledger/crimson/star-chart scraps outward
///     during Scrap Patchwork, Cutout Rebind, or radial style transitions.
///   - <see cref="PlayCutoutRebindWaveVfx"/>: 12-FPS Boss-to-Player torn-parchment barrage ribbon
///     with crimson tailor's stitch trail, surfing collage cutouts, and impact gears.
///   - <see cref="PlayHurtScrapSplashVfx"/>: 10-FPS hurt reaction burst of torn clippings and
///     jagged paper-tear puff lines radiating from the Boss.
/// </summary>
public partial class NCollageBeastTheatreProps : Node2D
{
    public const string NodeName = "CollageBeastTheatreProps";
    private const float StopMotionFps = 7.0f;

    private Sprite2D? _armillaryHalo;
    private Sprite2D? _gearLarge;
    private Sprite2D? _gearSmall;
    private readonly Sprite2D?[] _orbitScraps = new Sprite2D?[5];

    private float _elapsed;
    private float _visibilityAlpha;
    private float? _morphRevealOverride;
    private bool _active;
    private float? _deterministicTime;
    private float _pulseEnergy;
    private float _pulseSpeedSpin;
    private float _hurtFlash;

    private bool _hasPoseCache;
    private float _lastPoseQt = float.NaN;
    private float _lastPoseQSpin = float.NaN;
    private float _lastPoseAlpha = float.NaN;
    private float _lastPosePulse = float.NaN;
    private float _lastPoseHurt = float.NaN;
    private bool _lastPoseMorphMode;

    public bool IsCollageAuraActive => _active;

    public static NCollageBeastTheatreProps? SyncOnCreature(NCreature creatureNode, bool active, float strength01 = 1.0f)
    {
        if (!GodotObject.IsInstanceValid(creatureNode))
            return null;

        NCollageBeastTheatreProps? existing = creatureNode.GetNodeOrNull<NCollageBeastTheatreProps>(NodeName);
        if (existing == null || !GodotObject.IsInstanceValid(existing))
        {
            if (!active)
                return null;

            existing = new NCollageBeastTheatreProps
            {
                Name = NodeName,
                Position = new Vector2(16f, -295f),
                ZIndex = -1,
            };
            creatureNode.AddChild(existing);
            creatureNode.MoveChild(existing, 0);
        }

        existing.SetAuraActive(active, strength01);
        return existing;
    }

    public static NCollageBeastTheatreProps? AttachOnVisualHost(Node2D host, Vector2 localCenter, bool active = true)
    {
        if (!GodotObject.IsInstanceValid(host))
            return null;

        NCollageBeastTheatreProps? existing = host.GetNodeOrNull<NCollageBeastTheatreProps>(NodeName);
        if (existing == null || !GodotObject.IsInstanceValid(existing))
        {
            existing = new NCollageBeastTheatreProps
            {
                Name = NodeName,
                Position = localCenter,
                ZIndex = -1,
            };
            host.AddChild(existing);
            host.MoveChild(existing, 0);
        }

        existing.SetAuraActive(active, 1.0f);
        return existing;
    }

    public override void _Ready()
    {
        BuildSprites();
        ApplyPose(0f, force: true);
        SetVisibleGuarded(_visibilityAlpha > 0.005f);
        SyncProcessState();
    }

    private void BuildSprites()
    {
        _armillaryHalo = CreateSprite(NCollageTheatreStage.ArmillaryRingTexPath, Vector2.Zero, new Vector2(0.86f, 0.86f), 0.72f);
        _gearLarge = CreateSprite(NCollageTheatreStage.GearLargeTexPath, new Vector2(142f, -68f), new Vector2(0.68f, 0.68f), 0.84f);
        _gearSmall = CreateSprite(NCollageTheatreStage.GearSmallTexPath, new Vector2(-156f, 52f), new Vector2(0.72f, 0.72f), 0.86f);

        string[] scrapPaths =
        [
            NCollageTheatreStage.FlutterScrapATexPath,
            NCollageTheatreStage.FlutterScrapBTexPath,
            NCollageTheatreStage.FlutterScrapCTexPath,
            NCollageTheatreStage.MothCutoutTexPath,
            NCollageTheatreStage.StampCutoutTexPath,
        ];
        for (int i = 0; i < _orbitScraps.Length; i++)
        {
            _orbitScraps[i] = CreateSprite(scrapPaths[i], Vector2.Zero, new Vector2(0.62f, 0.62f), 0.92f);
        }
    }

    private Sprite2D? CreateSprite(string path, Vector2 pos, Vector2 scale, float alpha)
    {
        Texture2D? tex = LoadTex(path);
        if (tex == null)
            return null;

        var sprite = new Sprite2D
        {
            Texture = tex,
            Position = pos,
            Scale = scale,
            Modulate = new Color(1f, 0.98f, 0.92f, alpha),
        };
        AddChild(sprite);
        return sprite;
    }

    private void SetVisibleGuarded(bool want)
    {
        if (Visible != want)
            Visible = want;
    }

    private bool ShouldProcess()
    {
        if (_deterministicTime.HasValue)
            return false;
        if (_morphRevealOverride.HasValue)
            return _morphRevealOverride.Value > 0.001f || _pulseEnergy > 0.001f || _hurtFlash > 0.001f;
        return _active || _visibilityAlpha > 0.001f || _pulseEnergy > 0.001f || _hurtFlash > 0.001f;
    }

    private void SyncProcessState()
    {
        bool want = ShouldProcess();
        if (IsProcessing() != want)
            SetProcess(want);
    }

    public void SetAuraActive(bool active, float strength01 = 1.0f)
    {
        _active = active;
        if (_morphRevealOverride.HasValue)
        {
            ApplyMorphRevealState(_morphRevealOverride.Value);
            SyncProcessState();
            return;
        }

        if (_deterministicTime.HasValue)
        {
            _visibilityAlpha = active ? Mathf.Clamp(strength01, 0f, 1f) : 0f;
            SetVisibleGuarded(_visibilityAlpha > 0.01f);
            ApplyPose(_deterministicTime.Value, force: true);
        }
        else if (active && !Visible)
        {
            SetVisibleGuarded(true);
        }

        SyncProcessState();
    }

    /// <summary>
    /// Triggers a reactive aura pulse on attacks, casts, or incoming damage: sharply accelerates
    /// ticking rotation of the brass armillary halo and interlocking gears, pops outward (+12% scale),
    /// and tints warm amber (or crimson when <paramref name="isHurt"/> is true).
    /// </summary>
    public void TriggerPulse(float intensity = 1.0f, bool isHurt = false)
    {
        float clamped = Mathf.Clamp(intensity, 0.1f, 1.5f);
        _pulseEnergy = Mathf.Clamp(Mathf.Max(_pulseEnergy, clamped), 0f, 1.5f);
        _pulseSpeedSpin += clamped * (isHurt ? 0.36f : 0.24f);
        if (isHurt)
        {
            _hurtFlash = Mathf.Clamp(Mathf.Max(_hurtFlash, clamped), 0f, 1.5f);
        }

        if (Visible)
        {
            ApplyPose(_deterministicTime ?? _elapsed, force: true);
        }

        SyncProcessState();
    }

    /// <summary>
    /// Synchronizes an inside-out radial bloom/peel reveal (<c>0..1</c>) during
    /// <see cref="NImaginationBeastFormMorph"/> so the brass armillary ring, interlocking gears,
    /// and orbiting clippings expand outward from the whale's core (or collapse cleanly on exit).
    /// Pass <c>null</c> once the body morph finishes to hand control back to steady-state aura logic.
    /// </summary>
    public void SetMorphReveal(float? reveal01)
    {
        _morphRevealOverride = reveal01.HasValue ? Mathf.Clamp(reveal01.Value, 0f, 1f) : null;
        if (_morphRevealOverride.HasValue)
        {
            ApplyMorphRevealState(_morphRevealOverride.Value);
        }
        else
        {
            _visibilityAlpha = _active ? 1f : 0f;
            SetVisibleGuarded(_visibilityAlpha > 0.01f);
            ApplyPose(_deterministicTime ?? _elapsed, force: true);
        }

        SyncProcessState();
    }

    private void ApplyMorphRevealState(float reveal01)
    {
        _visibilityAlpha = reveal01;
        SetVisibleGuarded(reveal01 > 0.01f);
        ApplyPose(_deterministicTime ?? _elapsed, force: true);
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTime = timeSeconds;
        if (timeSeconds.HasValue)
        {
            _visibilityAlpha = _morphRevealOverride ?? (_active ? 1f : 0f);
            SetVisibleGuarded(_visibilityAlpha > 0.01f);
            ApplyPose(timeSeconds.Value, force: true);
        }

        SyncProcessState();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (!_deterministicTime.HasValue)
        {
            _elapsed += dt;
            if (_pulseEnergy > 0.001f)
            {
                _pulseSpeedSpin += dt * _pulseEnergy * 4.4f;
                _pulseEnergy = Mathf.MoveToward(_pulseEnergy, 0f, dt * 2.1f);
            }
            else
            {
                _pulseEnergy = 0f;
            }

            if (_hurtFlash > 0.001f)
            {
                _hurtFlash = Mathf.MoveToward(_hurtFlash, 0f, dt * 3.0f);
            }
            else
            {
                _hurtFlash = 0f;
            }

            if (_morphRevealOverride.HasValue)
            {
                _visibilityAlpha = _morphRevealOverride.Value;
                SetVisibleGuarded(_visibilityAlpha > 0.01f);
            }
            else
            {
                float target = _active ? 1f : 0f;
                _visibilityAlpha = Mathf.MoveToward(_visibilityAlpha, target, dt * 3.2f);
                if (!_active && _visibilityAlpha <= 0.001f)
                    _visibilityAlpha = 0f;
                SetVisibleGuarded(_visibilityAlpha > 0.005f);
            }
        }

        if (!ShouldProcess())
        {
            SetProcess(false);
            return;
        }

        if (!Visible || (!_deterministicTime.HasValue && !IsVisibleInTree()))
            return;

        ApplyPose(_deterministicTime ?? _elapsed, force: false);
    }

    private void ApplyPose(float t, bool force = false)
    {
        float qt = MathF.Floor(t * StopMotionFps) / StopMotionFps;
        float qSpin = MathF.Floor(_pulseSpeedSpin * StopMotionFps) / StopMotionFps;
        float a = _visibilityAlpha;
        float pulseLevel = Mathf.Clamp(_pulseEnergy, 0f, 1.5f);
        float hurtLevel = Mathf.Clamp(_hurtFlash, 0f, 1.5f);
        bool morphMode = _morphRevealOverride.HasValue;

        if (!force &&
            _hasPoseCache &&
            qt == _lastPoseQt &&
            qSpin == _lastPoseQSpin &&
            morphMode == _lastPoseMorphMode &&
            MathF.Abs(a - _lastPoseAlpha) <= 0.0005f &&
            MathF.Abs(pulseLevel - _lastPosePulse) <= 0.0005f &&
            MathF.Abs(hurtLevel - _lastPoseHurt) <= 0.0005f)
        {
            return;
        }

        _hasPoseCache = true;
        _lastPoseQt = qt;
        _lastPoseQSpin = qSpin;
        _lastPoseAlpha = a;
        _lastPosePulse = pulseLevel;
        _lastPoseHurt = hurtLevel;
        _lastPoseMorphMode = morphMode;
        float pulseScalePop = 1.0f + 0.12f * Mathf.Clamp(pulseLevel, 0f, 1.25f);
        float pulseRadialKick = 1.0f + 0.10f * Mathf.Clamp(pulseLevel, 0f, 1.25f);

        // Inside-out radial bloom factor during morph (0 -> tight at chest core, 1 -> full orbit)
        float bloomScale = _morphRevealOverride.HasValue ? Mathf.Lerp(0.24f, 1.0f, a) : (0.72f + 0.28f * a);
        float bloomRadial = _morphRevealOverride.HasValue ? Mathf.Lerp(0.22f, 1.0f, a) : 1.0f;

        Color warmAmber = new(1.00f, 0.82f, 0.50f, 1f);
        Color crimsonFlash = new(1.00f, 0.44f, 0.38f, 1f);

        Color ComputeTint(Color baseColor)
        {
            Color tint = pulseLevel > 0.001f
                ? baseColor.Lerp(warmAmber, Mathf.Clamp(pulseLevel * 0.62f, 0f, 0.78f))
                : baseColor;
            if (hurtLevel > 0.001f)
            {
                tint = tint.Lerp(crimsonFlash, Mathf.Clamp(hurtLevel * 0.80f, 0f, 0.88f));
            }

            return tint;
        }

        if (_armillaryHalo != null && GodotObject.IsInstanceValid(_armillaryHalo))
        {
            _armillaryHalo.Rotation = qt * 0.42f + qSpin * 0.58f;
            float pulse = (0.86f + 0.04f * MathF.Sin(qt * 2.1f)) * pulseScalePop;
            _armillaryHalo.Scale = new Vector2(pulse, pulse) * bloomScale;
            Color c = ComputeTint(new Color(1f, 0.95f, 0.86f, 1f));
            _armillaryHalo.Modulate = new Color(c.R, c.G, c.B, Mathf.Min(1f, (0.68f + 0.18f * pulseLevel) * a));
        }

        if (_gearLarge != null && GodotObject.IsInstanceValid(_gearLarge))
        {
            _gearLarge.Position = new Vector2(142f, -68f) * bloomRadial * pulseRadialKick;
            _gearLarge.Rotation = qt * 0.88f + qSpin * 1.18f;
            _gearLarge.Scale = new Vector2(0.66f, 0.66f) * bloomScale * pulseScalePop;
            Color c = ComputeTint(new Color(1f, 0.96f, 0.88f, 1f));
            _gearLarge.Modulate = new Color(c.R, c.G, c.B, Mathf.Min(1f, (0.82f + 0.14f * pulseLevel) * a));
        }

        if (_gearSmall != null && GodotObject.IsInstanceValid(_gearSmall))
        {
            _gearSmall.Position = new Vector2(-156f, 52f) * bloomRadial * pulseRadialKick;
            _gearSmall.Rotation = -qt * 1.24f - qSpin * 1.62f;
            _gearSmall.Scale = new Vector2(0.70f, 0.70f) * bloomScale * pulseScalePop;
            Color c = ComputeTint(new Color(1f, 0.96f, 0.90f, 1f));
            _gearSmall.Modulate = new Color(c.R, c.G, c.B, Mathf.Min(1f, (0.86f + 0.12f * pulseLevel) * a));
        }

        for (int i = 0; i < _orbitScraps.Length; i++)
        {
            Sprite2D? scrap = _orbitScraps[i];
            if (scrap == null || !GodotObject.IsInstanceValid(scrap))
                continue;

            float orbitAng = qt * (0.72f + (i % 2) * 0.22f) + qSpin * (0.48f + (i % 2) * 0.18f) + i * (MathF.Tau / _orbitScraps.Length);
            float rx = (215f + (i % 3) * 28f) * bloomRadial * pulseRadialKick;
            float ry = (112f + (i % 2) * 24f) * bloomRadial * pulseRadialKick;
            scrap.Position = new Vector2(MathF.Cos(orbitAng) * rx, MathF.Sin(orbitAng) * ry);
            scrap.Rotation = MathF.Sin(qt * 2.6f + qSpin * 1.2f + i * 1.3f) * 0.68f;
            float tumble = 0.72f + 0.28f * MathF.Abs(MathF.Cos(qt * 2.1f + i));
            scrap.Scale = new Vector2(0.50f, 0.50f * tumble) * bloomScale * (1.0f + 0.08f * pulseLevel);
            Color c = ComputeTint(new Color(1f, 0.98f, 0.94f, 1f));
            scrap.Modulate = new Color(c.R, c.G, c.B, 0.90f * a);
        }
    }

    /// <summary>
    /// Fires a theatrical 2-beat antique cutout scissors VFX in <c>CombatVfxContainer</c>
    /// whenever the Boss executes <c>SCISSOR_SNIP_MOVE</c>:
    ///   - Beat 0: steep downward diagonal snip + cream paper-cut slash streak + 8 ledger/crimson scraps + weak shake.
    ///   - Beat 1: counter-diagonal rising heavy snip (1.16x, flipped sweep) + double-cut stitch flash + 12 scraps + medium shake.
    /// </summary>
    public static void PlayScissorSnipVfx(NCreature? bossNode, NCreature? targetNode = null, int beat = 0)
    {
        int normalizedBeat = (beat & 1);
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode))
        {
            bossNode.GetNodeOrNull<NCollageBeastTheatreProps>(NodeName)
                ?.TriggerPulse(normalizedBeat == 0 ? 0.80f : 1.05f, isHurt: false);
        }

        Control? container = NCombatRoom.Instance?.CombatVfxContainer;
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.IsInsideTree())
            return;

        Vector2 spawnGlobal = targetNode != null && GodotObject.IsInstanceValid(targetNode)
            ? targetNode.GlobalPosition + new Vector2(0f, -125f)
            : (bossNode != null && GodotObject.IsInstanceValid(bossNode)
                ? bossNode.GlobalPosition + new Vector2(-240f, -160f)
                : container.GetGlobalRect().GetCenter());

        Vector2 localPos = container.GetGlobalTransform().AffineInverse() * spawnGlobal;
        var snip = NCollageScissorSnipVfx.Create(localPos, normalizedBeat);
        container.AddChild(snip);

        NGame.Instance?.ScreenShake(
            normalizedBeat == 0 ? ShakeStrength.Weak : ShakeStrength.Medium,
            ShakeDuration.Short);
    }

    /// <summary>
    /// Bursts tumbling torn-paper scraps outward from the Imagination Beast in crisp stop-motion!
    /// </summary>
    public static void PlayScrapBurstVfx(NCreature? bossNode, int count = 12)
    {
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode))
        {
            bossNode.GetNodeOrNull<NCollageBeastTheatreProps>(NodeName)
                ?.TriggerPulse(0.85f, isHurt: false);
        }

        Control? container = NCombatRoom.Instance?.CombatVfxContainer;
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.IsInsideTree())
            return;

        Vector2 originGlobal = bossNode != null && GodotObject.IsInstanceValid(bossNode)
            ? bossNode.GlobalPosition + new Vector2(0f, -185f)
            : container.GetGlobalRect().GetCenter();

        Vector2 localPos = container.GetGlobalTransform().AffineInverse() * originGlobal;
        var burst = NCollageScrapBurstVfx.Create(localPos, Math.Clamp(count, 6, 18));
        container.AddChild(burst);
    }

    /// <summary>
    /// Fires the Boss-to-Player ultimate 12-FPS torn-page barrage wave on <c>CUTOUT_REBIND_MOVE</c> hit!
    /// </summary>
    public static void PlayCutoutRebindWaveVfx(NCreature? bossNode, NCreature? targetNode = null)
    {
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode))
        {
            bossNode.GetNodeOrNull<NCollageBeastTheatreProps>(NodeName)
                ?.TriggerPulse(1.25f, isHurt: false);
        }

        Control? container = NCombatRoom.Instance?.CombatVfxContainer;
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.IsInsideTree())
            return;

        Vector2 fromGlobal = bossNode != null && GodotObject.IsInstanceValid(bossNode)
            ? bossNode.GlobalPosition + new Vector2(-115f, -205f)
            : container.GetGlobalRect().GetCenter() + new Vector2(280f, -60f);
        Vector2 toGlobal = targetNode != null && GodotObject.IsInstanceValid(targetNode)
            ? targetNode.GlobalPosition + new Vector2(0f, -125f)
            : fromGlobal + new Vector2(-480f, 55f);

        Transform2D inv = container.GetGlobalTransform().AffineInverse();
        var wave = NCollageCutoutRebindVfx.Create(inv * fromGlobal, inv * toGlobal);
        container.AddChild(wave);

        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
    }

    /// <summary>
    /// Spawns a snappy 0.55s 10-FPS hurt reaction burst of torn clippings and paper-tear puff lines
    /// radiating from the Boss, and triggers a crimson hurt pulse on its Collage aura!
    /// </summary>
    public static void PlayHurtScrapSplashVfx(NCreature? bossNode)
    {
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode))
        {
            bossNode.GetNodeOrNull<NCollageBeastTheatreProps>(NodeName)
                ?.TriggerPulse(0.85f, isHurt: true);
        }

        Control? container = NCombatRoom.Instance?.CombatVfxContainer;
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.IsInsideTree())
            return;

        Vector2 originGlobal = bossNode != null && GodotObject.IsInstanceValid(bossNode)
            ? bossNode.GlobalPosition + new Vector2(0f, -195f)
            : container.GetGlobalRect().GetCenter();

        Vector2 localPos = container.GetGlobalTransform().AffineInverse() * originGlobal;
        var splash = NCollageHurtScrapSplashVfx.Create(localPos);
        container.AddChild(splash);
    }

    internal static Texture2D? LoadTex(string path) =>
        ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
}

/// <summary>
/// Stop-motion antique tailor's scissors VFX:
///   - Beat 0: steep downward diagonal snip (<c>rotation ≈ -0.28f</c>) with bright cream paper-cut
///     slash streak and 8 fluttering ledger/crimson scraps.
///   - Beat 1: counter-diagonal rising heavy snip (<c>rotation ≈ +0.42f</c>, 1.16x scale, flipped
///     blade sweep) with double-cut crimson stitch flash and 12 bursting parchment/moth/stamp scraps.
/// </summary>
public partial class NCollageScissorSnipVfx : Node2D
{
    private const float DurationSec = 0.78f;
    private const float SnipFps = 11.0f;

    private static readonly Color CreamSlash = new(1.00f, 0.96f, 0.84f, 1f);
    private static readonly Color WarmParchment = new(0.95f, 0.87f, 0.69f, 1f);
    private static readonly Color SepiaInk = new(0.22f, 0.14f, 0.10f, 1f);
    private static readonly Color StitchCrimson = new(0.84f, 0.19f, 0.17f, 1f);
    private static readonly Color BrassSpark = new(0.92f, 0.72f, 0.32f, 1f);

    private int _beat;
    private Sprite2D? _topBlade;
    private Sprite2D? _bottomBlade;
    private Sprite2D?[] _scraps = [];
    private Vector2[] _scrapVels = [];
    private readonly Vector2[] _triBuf = new Vector2[3];
    private readonly Vector2[] _quadBuf = new Vector2[4];
    private readonly Vector2[] _outlineBuf = new Vector2[7];
    private float _elapsed;
    private float _currentT;
    private float _lastEvalT = float.NaN;
    private float? _deterministicProgress;

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
        {
            Evaluate(_deterministicProgress.Value, force: true);
            SetProcess(false);
        }
        else
        {
            SetProcess(true);
        }
    }

    public static NCollageScissorSnipVfx Create(Vector2 localPos, int beat = 0)
    {
        int normalizedBeat = (beat & 1);
        bool isHeavyBeat = normalizedBeat != 0;
        int scrapCount = isHeavyBeat ? 12 : 8;

        var vfx = new NCollageScissorSnipVfx
        {
            Position = localPos,
            ZAsRelative = false,
            ZIndex = 14,
            ProcessMode = ProcessModeEnum.Always,
            _beat = normalizedBeat,
            _scraps = new Sprite2D?[scrapCount],
            _scrapVels = new Vector2[scrapCount],
        };

        float bladeScale = isHeavyBeat ? 1.16f * 1.16f : 1.16f;
        Texture2D? bladeTex = NCollageBeastTheatreProps.LoadTex(NCollageTheatreStage.ScissorBladeTexPath);
        if (bladeTex != null)
        {
            // V2 ornate Victorian filigree blade (320x160) has its brass pivot rivet DEAD CENTER at (160, 80) -> Offset = Zero!
            vfx._topBlade = new Sprite2D
            {
                Texture = bladeTex,
                Offset = Vector2.Zero,
                FlipH = isHeavyBeat,
                Scale = new Vector2(bladeScale, bladeScale),
            };
            vfx._bottomBlade = new Sprite2D
            {
                Texture = bladeTex,
                Offset = Vector2.Zero,
                FlipH = isHeavyBeat,
                FlipV = true,
                Scale = new Vector2(bladeScale, bladeScale),
            };
            vfx.AddChild(vfx._bottomBlade);
            vfx.AddChild(vfx._topBlade);
        }

        string[] paths = isHeavyBeat
            ?
            [
                NCollageTheatreStage.FlutterScrapATexPath,
                NCollageTheatreStage.MothCutoutTexPath,
                NCollageTheatreStage.StampCutoutTexPath,
                NCollageTheatreStage.FlutterScrapBTexPath,
                NCollageTheatreStage.FlutterScrapCTexPath,
                NCollageTheatreStage.TapeStripTexPath,
            ]
            :
            [
                NCollageTheatreStage.FlutterScrapATexPath,
                NCollageTheatreStage.FlutterScrapBTexPath,
                NCollageTheatreStage.FlutterScrapCTexPath,
                NCollageTheatreStage.TapeStripTexPath,
            ];

        for (int i = 0; i < scrapCount; i++)
        {
            Texture2D? stex = NCollageBeastTheatreProps.LoadTex(paths[i % paths.Length]);
            if (stex == null)
                continue;

            float ang = isHeavyBeat
                ? -MathF.PI * 0.96f + i * (MathF.PI * 1.92f / scrapCount) + (i % 3) * 0.11f
                : -MathF.PI * 0.85f + i * (MathF.PI * 1.70f / scrapCount);
            float spd = isHeavyBeat
                ? 208f + (i % 4) * 62f
                : 165f + (i % 3) * 58f;
            vfx._scrapVels[i] = new Vector2(MathF.Cos(ang) * spd, MathF.Sin(ang) * spd - (isHeavyBeat ? 54f : 45f));

            float sc = isHeavyBeat ? 0.46f : 0.42f;
            var sp = new Sprite2D
            {
                Texture = stex,
                Scale = new Vector2(sc, sc),
                Visible = false,
            };
            vfx.AddChild(sp);
            vfx._scraps[i] = sp;
        }

        vfx.Evaluate(0f);
        return vfx;
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        _elapsed += (float)delta;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            QueueFree();
            return;
        }

        Evaluate(progress);
    }

    private void Evaluate(float progress, bool force = false)
    {
        float qt = MathF.Floor(progress * (DurationSec * SnipFps)) / (DurationSec * SnipFps);
        float t = Mathf.Clamp(qt, 0f, 1f);
        if (!force && t == _lastEvalT)
            return;
        _lastEvalT = t;
        _currentT = t;

        bool isHeavyBeat = _beat != 0;

        // Decisive stop-motion scissor snips: open wide -> SNAP (t=0.28) -> open -> heavy SNAP (t=0.62) -> fade!
        float openAngle;
        if (t < 0.22f)
            openAngle = Mathf.Lerp(0.08f, isHeavyBeat ? 0.60f : 0.54f, t / 0.22f);
        else if (t < 0.34f)
            openAngle = Mathf.Lerp(isHeavyBeat ? 0.60f : 0.54f, 0.02f, (t - 0.22f) / 0.12f);
        else if (t < 0.54f)
            openAngle = Mathf.Lerp(0.02f, isHeavyBeat ? 0.54f : 0.48f, (t - 0.34f) / 0.20f);
        else if (t < 0.66f)
            openAngle = Mathf.Lerp(isHeavyBeat ? 0.54f : 0.48f, 0.01f, (t - 0.54f) / 0.12f);
        else
            openAngle = 0.01f;

        float bladeAlpha = Mathf.Clamp(t / 0.10f, 0f, 1f) * (1.0f - Mathf.SmoothStep(0.72f, 1.0f, t));
        float wholeTilt = isHeavyBeat
            ? 0.42f - MathF.Sin(t * MathF.PI * 2f) * 0.12f
            : -0.28f + MathF.Sin(t * MathF.PI * 2f) * 0.12f;

        // Subtle physical scissor lunge along the cut axis
        Vector2 cutAxis = new(MathF.Cos(wholeTilt), MathF.Sin(wholeTilt));
        float lungeSign = isHeavyBeat ? -1f : 1f;
        Vector2 bladeOffset = cutAxis * (lungeSign * Mathf.Lerp(-24f, 20f, Mathf.SmoothStep(0.10f, 0.66f, t)));

        // When FlipH is true (Beat 1), handle sits at top-right -> CCW (-openAngle) opens top jaw wide!
        float jawSign = isHeavyBeat ? -1f : 1f;
        Color bladeTint = isHeavyBeat
            ? new Color(1.00f, 0.96f, 0.88f, bladeAlpha)
            : new Color(1.00f, 0.98f, 0.94f, bladeAlpha);

        if (_topBlade != null && GodotObject.IsInstanceValid(_topBlade))
        {
            _topBlade.Position = bladeOffset;
            _topBlade.Rotation = wholeTilt + jawSign * openAngle;
            _topBlade.Modulate = bladeTint;
        }

        if (_bottomBlade != null && GodotObject.IsInstanceValid(_bottomBlade))
        {
            _bottomBlade.Position = bladeOffset;
            _bottomBlade.Rotation = wholeTilt - jawSign * openAngle;
            _bottomBlade.Modulate = bladeTint;
        }

        float burstT = Mathf.Clamp((t - 0.22f) / 0.78f, 0f, 1f);
        float scrapAlpha = burstT > 0.01f ? (1.0f - Mathf.SmoothStep(0.55f, 1.0f, burstT)) : 0f;
        float baseScrapScale = isHeavyBeat ? 0.46f : 0.42f;
        for (int i = 0; i < _scraps.Length; i++)
        {
            Sprite2D? sp = _scraps[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            bool wantVisible = burstT > 0.01f;
            if (sp.Visible != wantVisible)
                sp.Visible = wantVisible;
            if (!wantVisible)
                continue;

            Vector2 v = _scrapVels[i];
            float sway = MathF.Sin(burstT * 10f + i * 1.4f) * (isHeavyBeat ? 24f : 18f);
            sp.Position = new Vector2(v.X * burstT + sway, v.Y * burstT + 145f * burstT * burstT);
            sp.Rotation = (i % 2 == 0 ? 1f : -1f) * burstT * (4.2f + i * 0.35f);
            float tumble = 0.68f + 0.32f * MathF.Abs(MathF.Cos(burstT * 8.5f + i));
            sp.Scale = new Vector2(baseScrapScale, baseScrapScale * tumble);
            sp.Modulate = new Color(1f, 0.98f, 0.94f, scrapAlpha);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float t = _currentT;
        float flashT = Mathf.Clamp((t - 0.16f) / 0.64f, 0f, 1f);
        if (flashT <= 0.01f || flashT >= 0.99f)
            return;

        float flashAlpha = Mathf.SmoothStep(0f, 0.14f, flashT) * (1.0f - Mathf.SmoothStep(0.42f, 1.0f, flashT));
        if (flashAlpha <= 0.01f)
            return;

        bool isHeavyBeat = _beat != 0;
        float cutAngle = isHeavyBeat ? 0.42f : -0.28f;
        Vector2 dir = new(MathF.Cos(cutAngle), MathF.Sin(cutAngle));
        Vector2 perp = new(-dir.Y, dir.X);

        float reach = Mathf.Lerp(95f, isHeavyBeat ? 225f : 185f, Mathf.SmoothStep(0f, 0.38f, flashT));

        if (!isHeavyBeat)
        {
            // Beat 0: bright cream paper-cut slash streak with sepia deckle rim & brass notches
            DrawPaperCutRibbon(Vector2.Zero, dir, perp, reach, 18f * (1.0f - 0.38f * flashT), flashAlpha);

            for (int i = 0; i < 4; i++)
            {
                float s = -0.65f + i * 0.44f;
                Vector2 notchOrigin = dir * (reach * s) + perp * ((i % 2 == 0 ? 1f : -1f) * (14f + 16f * flashT));
                Vector2 notchEnd = notchOrigin + (dir * 0.4f + perp * (i % 2 == 0 ? 1f : -1f)) * (16f * (1f - 0.3f * flashT));
                DrawLine(notchOrigin, notchEnd, WithAlpha(BrassSpark, 0.85f * flashAlpha), 2.4f, antialiased: true);
            }
        }
        else
        {
            // Beat 1: counter-diagonal heavy double-cut stitch flash!
            float halfBand = 12f + 5f * flashT;
            float ribbonWidth = 15f * (1.0f - 0.34f * flashT);
            DrawPaperCutRibbon(perp * halfBand, dir, perp, reach, ribbonWidth, flashAlpha * 0.94f);
            DrawPaperCutRibbon(-perp * halfBand, dir, perp, reach * 0.94f, ribbonWidth * 0.92f, flashAlpha * 0.94f);

            // Crisp dashed crimson tailor's stitch line snapping taut down the center seam
            const int dashCount = 9;
            float span = reach * 1.72f;
            float dashStep = span / dashCount;
            for (int i = 0; i < dashCount; i++)
            {
                float d0 = -span * 0.5f + i * dashStep + dashStep * 0.14f;
                float d1 = d0 + dashStep * 0.56f;
                Vector2 a = dir * d0;
                Vector2 b = dir * d1;
                DrawLine(a, b, WithAlpha(SepiaInk, 0.72f * flashAlpha), 5.0f, antialiased: true);
                DrawLine(a, b, WithAlpha(StitchCrimson, 0.96f * flashAlpha), 2.8f, antialiased: true);

                // Cross-stitch X mark on every second seam knot
                if (i % 2 == 1)
                {
                    Vector2 mid = (a + b) * 0.5f;
                    Vector2 armA = (dir * 5.5f + perp * 7.5f);
                    Vector2 armB = (dir * 5.5f - perp * 7.5f);
                    DrawLine(mid - armA, mid + armA, WithAlpha(CreamSlash, 0.90f * flashAlpha), 2.2f, antialiased: true);
                    DrawLine(mid - armB, mid + armB, WithAlpha(StitchCrimson, 0.92f * flashAlpha), 2.2f, antialiased: true);
                }
            }

            // Sharp serrated parchment impact spark burst at center shear point
            if (flashT < 0.52f)
            {
                float starAlpha = (1.0f - flashT / 0.52f) * flashAlpha;
                float starR = Mathf.Lerp(26f, 68f, flashT / 0.52f);
                for (int k = 0; k < 8; k++)
                {
                    float ang = cutAngle + k * (MathF.Tau / 8f) + 0.18f;
                    Vector2 ray = new(MathF.Cos(ang), MathF.Sin(ang));
                    float len = (k % 2 == 0 ? 1.0f : 0.62f) * starR;
                    DrawLine(ray * 8f, ray * len, WithAlpha(k % 2 == 0 ? CreamSlash : BrassSpark, 0.88f * starAlpha), 3.0f, antialiased: true);
                }
            }
        }
    }

    private void DrawPaperCutRibbon(Vector2 center, Vector2 dir, Vector2 perp, float halfLen, float halfWidth, float alpha)
    {
        Vector2 p0 = center - dir * halfLen;
        Vector2 p1 = center - dir * (halfLen * 0.36f) + perp * (halfWidth * 0.95f);
        Vector2 p2 = center + dir * (halfLen * 0.32f) + perp * (halfWidth * 1.10f);
        Vector2 p3 = center + dir * halfLen;
        Vector2 p4 = center + dir * (halfLen * 0.36f) - perp * (halfWidth * 0.90f);
        Vector2 p5 = center - dir * (halfLen * 0.30f) - perp * (halfWidth * 1.05f);

        // Two convex quads (left half + right half) avoid any polygon triangulation glitches
        _triBuf[0] = p0; _triBuf[1] = p1; _triBuf[2] = p5;
        DrawColoredPolygon(_triBuf, WithAlpha(WarmParchment, 0.88f * alpha));
        _quadBuf[0] = p1; _quadBuf[1] = p2; _quadBuf[2] = p4; _quadBuf[3] = p5;
        DrawColoredPolygon(_quadBuf, WithAlpha(CreamSlash, 0.95f * alpha));
        _triBuf[0] = p2; _triBuf[1] = p3; _triBuf[2] = p4;
        DrawColoredPolygon(_triBuf, WithAlpha(WarmParchment, 0.88f * alpha));

        _outlineBuf[0] = p0; _outlineBuf[1] = p1; _outlineBuf[2] = p2; _outlineBuf[3] = p3;
        _outlineBuf[4] = p4; _outlineBuf[5] = p5; _outlineBuf[6] = p0;
        DrawPolyline(_outlineBuf, WithAlpha(SepiaInk, 0.78f * alpha), 2.4f, antialiased: true);

        // Bright crisp ivory center highlight line
        DrawLine(center - dir * (halfLen * 0.82f), center + dir * (halfLen * 0.82f), WithAlpha(CreamSlash, 0.96f * alpha), MathF.Max(2.2f, halfWidth * 0.36f), antialiased: true);
    }

    private static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));
}

/// <summary>
/// Stop-motion radial paper-scrap burst emitted from the Imagination Beast on Collage spells &amp; form switches.
/// </summary>
public partial class NCollageScrapBurstVfx : Node2D
{
    private const float DurationSec = 0.92f;
    private const float BurstFps = 9.0f;

    private Sprite2D?[] _scraps = [];
    private Vector2[] _vels = [];
    private float _elapsed;
    private float _lastEvalT = float.NaN;
    private float? _deterministicProgress;

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
        {
            Evaluate(_deterministicProgress.Value, force: true);
            SetProcess(false);
        }
        else
        {
            SetProcess(true);
        }
    }

    public static NCollageScrapBurstVfx Create(Vector2 localPos, int count)
    {
        var vfx = new NCollageScrapBurstVfx
        {
            Position = localPos,
            ZAsRelative = false,
            ZIndex = 13,
            ProcessMode = ProcessModeEnum.Always,
            _scraps = new Sprite2D?[count],
            _vels = new Vector2[count],
        };

        string[] paths =
        [
            NCollageTheatreStage.FlutterScrapATexPath,
            NCollageTheatreStage.FlutterScrapBTexPath,
            NCollageTheatreStage.FlutterScrapCTexPath,
            NCollageTheatreStage.MothCutoutTexPath,
            NCollageTheatreStage.StampCutoutTexPath,
            NCollageTheatreStage.TapeStripTexPath,
        ];
        for (int i = 0; i < count; i++)
        {
            Texture2D? tex = NCollageBeastTheatreProps.LoadTex(paths[i % paths.Length]);
            if (tex == null)
                continue;

            float ang = i * (MathF.Tau / count) + (i % 3) * 0.14f;
            float speed = 220f + (i % 4) * 65f;
            vfx._vels[i] = new Vector2(MathF.Cos(ang) * speed, MathF.Sin(ang) * speed * 0.72f - 65f);
            var sp = new Sprite2D
            {
                Texture = tex,
                Scale = new Vector2(0.52f, 0.52f),
            };
            vfx.AddChild(sp);
            vfx._scraps[i] = sp;
        }

        vfx.Evaluate(0f);
        return vfx;
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        _elapsed += (float)delta;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            QueueFree();
            return;
        }

        Evaluate(progress);
    }

    private void Evaluate(float progress, bool force = false)
    {
        float qt = MathF.Floor(progress * (DurationSec * BurstFps)) / (DurationSec * BurstFps);
        float t = Mathf.Clamp(qt, 0f, 1f);
        if (!force && t == _lastEvalT)
            return;
        _lastEvalT = t;
        float ease = 1.0f - MathF.Pow(1.0f - t, 2.2f);
        float alpha = 1.0f - Mathf.SmoothStep(0.56f, 1.0f, t);

        for (int i = 0; i < _scraps.Length; i++)
        {
            Sprite2D? sp = _scraps[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            Vector2 v = _vels[i];
            float sway = MathF.Sin(t * 9.5f + i * 1.7f) * 22f;
            sp.Position = new Vector2(v.X * ease + sway, v.Y * ease + 165f * t * t);
            sp.Rotation = (i % 2 == 0 ? 1f : -1f) * t * (3.6f + (i % 3) * 0.8f);
            float tumble = 0.62f + 0.38f * MathF.Abs(MathF.Cos(t * 8.0f + i));
            sp.Scale = new Vector2(0.52f, 0.52f * tumble);
            sp.Modulate = new Color(1f, 0.98f, 0.94f, alpha);
        }
    }
}

/// <summary>
/// 12-FPS stop-motion Boss-to-Player torn-page barrage VFX for <c>CUTOUT_REBIND_MOVE</c>:
///   - Animated jagged torn-parchment wave ribbon + dashed crimson tailor's stitch trail arching
///     from Boss (<c>fromLocal</c>) to Player (<c>toLocal</c>).
///   - 6 tumbling collage cutout sprites (brass gears, vintage stamps, moth, ledger/crimson scraps)
///     surfing along the wave trajectory and exploding outward on arrival (<c>p &gt;= 0.36f</c>).
///   - Expanding jagged torn-paper impact ring, 2 rotating miniature gears, and sepia/vermilion ink sparks!
/// </summary>
public partial class NCollageCutoutRebindVfx : Node2D
{
    private const float DurationSec = 0.92f;
    private const float WaveFps = 12.0f;
    private const float ArrivalProgress = 0.36f;

    private static readonly Color ParchmentCream = new(0.98f, 0.93f, 0.80f, 1f);
    private static readonly Color AgedPaper = new(0.91f, 0.82f, 0.64f, 1f);
    private static readonly Color SepiaInk = new(0.21f, 0.13f, 0.09f, 1f);
    private static readonly Color StitchCrimson = new(0.84f, 0.19f, 0.16f, 1f);
    private static readonly Color VermilionSpark = new(0.90f, 0.28f, 0.18f, 1f);
    private static readonly Color BrassGold = new(0.90f, 0.70f, 0.32f, 1f);

    private Vector2 _delta;
    private Vector2 _ctrl;
    private readonly Sprite2D?[] _cutouts = new Sprite2D?[6];
    private readonly Vector2[] _burstVels = new Vector2[6];
    private readonly float[] _baseScales = new float[6];
    private readonly Vector2[] _spineBuf = new Vector2[17];
    private readonly Vector2[] _topEdgeBuf = new Vector2[17];
    private readonly Vector2[] _botEdgeBuf = new Vector2[17];
    private readonly Vector2[] _shadowTopBuf = new Vector2[17];
    private readonly Vector2[] _shadowBotBuf = new Vector2[17];
    private readonly Vector2[] _ringOuterBuf = new Vector2[21];
    private readonly Vector2[] _ringInnerBuf = new Vector2[21];
    private readonly Vector2[] _quadBuf = new Vector2[4];
    private readonly Vector2[] _triBuf = new Vector2[3];
    private Sprite2D? _impactGearA;
    private Sprite2D? _impactGearB;
    private float _elapsed;
    private float _rawProgress;
    private float _quantizedProgress;
    private float _frameIndex;
    private float _lastPostFlashFrame = float.NaN;
    private float _lastPostFlashImpT = float.NaN;
    private float? _deterministicProgress;

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
        {
            Evaluate(_deterministicProgress.Value, force: true);
            SetProcess(false);
        }
        else
        {
            SetProcess(true);
        }
    }

    public static NCollageCutoutRebindVfx Create(Vector2 fromLocal, Vector2 toLocal)
    {
        Vector2 delta = toLocal - fromLocal;
        if (delta.LengthSquared() < 16f)
        {
            delta = new Vector2(-460f, 50f);
        }

        float arcLift = Mathf.Clamp(delta.Length() * 0.24f, 68f, 155f);
        var vfx = new NCollageCutoutRebindVfx
        {
            Position = fromLocal,
            ZAsRelative = false,
            ZIndex = 15,
            ProcessMode = ProcessModeEnum.Always,
            _delta = delta,
            _ctrl = delta * 0.5f + new Vector2(0f, -arcLift),
        };

        string[] cutoutPaths =
        [
            NCollageTheatreStage.GearLargeTexPath,
            NCollageTheatreStage.StampCutoutTexPath,
            NCollageTheatreStage.MothCutoutTexPath,
            NCollageTheatreStage.FlutterScrapATexPath,
            NCollageTheatreStage.FlutterScrapBTexPath,
            NCollageTheatreStage.FlutterScrapCTexPath,
        ];
        float[] cutoutScales = [0.36f, 0.50f, 0.52f, 0.54f, 0.52f, 0.54f];

        for (int i = 0; i < vfx._cutouts.Length; i++)
        {
            vfx._baseScales[i] = cutoutScales[i];
            float ang = -MathF.PI * 0.90f + i * (MathF.Tau / vfx._cutouts.Length) + 0.22f;
            float spd = 195f + (i % 3) * 58f;
            vfx._burstVels[i] = new Vector2(MathF.Cos(ang) * spd, MathF.Sin(ang) * spd - 48f);

            Texture2D? tex = NCollageBeastTheatreProps.LoadTex(cutoutPaths[i]);
            if (tex == null)
                continue;

            var sp = new Sprite2D
            {
                Texture = tex,
                Scale = new Vector2(cutoutScales[i], cutoutScales[i]),
            };
            vfx.AddChild(sp);
            vfx._cutouts[i] = sp;
        }

        Texture2D? gearLargeTex = NCollageBeastTheatreProps.LoadTex(NCollageTheatreStage.GearLargeTexPath);
        if (gearLargeTex != null)
        {
            vfx._impactGearA = new Sprite2D
            {
                Texture = gearLargeTex,
                Scale = new Vector2(0.38f, 0.38f),
                Visible = false,
            };
            vfx.AddChild(vfx._impactGearA);
        }

        Texture2D? gearSmallTex = NCollageBeastTheatreProps.LoadTex(NCollageTheatreStage.GearSmallTexPath);
        if (gearSmallTex != null)
        {
            vfx._impactGearB = new Sprite2D
            {
                Texture = gearSmallTex,
                Scale = new Vector2(0.42f, 0.42f),
                Visible = false,
            };
            vfx.AddChild(vfx._impactGearB);
        }

        vfx.Evaluate(0f);
        return vfx;
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        _elapsed += (float)delta;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            QueueFree();
            return;
        }

        Evaluate(progress);
    }

    private void Evaluate(float progress, bool force = false)
    {
        float p = Mathf.Clamp(progress, 0f, 1f);
        float totalFrames = DurationSec * WaveFps;
        float frame = MathF.Floor(p * totalFrames);
        float qt = Mathf.Clamp(frame / totalFrames, 0f, 1f);

        bool arrived = p >= ArrivalProgress;
        float impRaw = arrived ? Mathf.Clamp((p - ArrivalProgress) / (1.0f - ArrivalProgress), 0f, 1f) : 0f;
        float impT = arrived
            ? QuantizePhase(impRaw, 7f)
            : 0f;

        if (!force && arrived && impRaw >= 0.34f && frame == _lastPostFlashFrame && impT == _lastPostFlashImpT)
            return;

        if (arrived && impRaw >= 0.34f)
        {
            _lastPostFlashFrame = frame;
            _lastPostFlashImpT = impT;
        }
        else
        {
            _lastPostFlashFrame = float.NaN;
            _lastPostFlashImpT = float.NaN;
        }

        _rawProgress = p;
        _quantizedProgress = qt;
        _frameIndex = frame;

        float impEase = 1.0f - MathF.Pow(1.0f - impT, 2.2f);
        float cutoutFade = arrived ? (1.0f - Mathf.SmoothStep(0.56f, 1.0f, impT)) : Mathf.SmoothStep(0f, 0.08f, p);

        for (int i = 0; i < _cutouts.Length; i++)
        {
            Sprite2D? sp = _cutouts[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            float baseSc = _baseScales[i];
            if (!arrived)
            {
                float waveProgress = QuantizePhase(p / ArrivalProgress, 5f);
                float stagger = i * 0.085f;
                float s = Mathf.Clamp(waveProgress * 1.15f - stagger, 0f, 1f);
                Vector2 curvePos = EvalQuad(Vector2.Zero, _ctrl, _delta, s);
                Vector2 tangent = EvalQuadTangent(Vector2.Zero, _ctrl, _delta, s);
                Vector2 normal = new(-tangent.Y, tangent.X);
                float waveBob = MathF.Sin(s * MathF.PI * 3f + i * 1.5f) * (18f + (i % 2) * 10f);

                bool wantVis = s > 0.01f;
                if (sp.Visible != wantVis)
                    sp.Visible = wantVis;
                sp.Position = curvePos + normal * waveBob;
                sp.Rotation = (i % 2 == 0 ? 1f : -1f) * (waveProgress * 4.8f + i * 0.8f);
                float flip = 0.72f + 0.28f * MathF.Abs(MathF.Cos(waveProgress * 7.5f + i));
                sp.Scale = new Vector2(baseSc, baseSc * flip);
                sp.Modulate = new Color(1f, 0.98f, 0.93f, cutoutFade);
            }
            else
            {
                Vector2 v = _burstVels[i];
                float sway = MathF.Sin(impT * 9.0f + i * 1.6f) * 20f;
                bool wantVis = cutoutFade > 0.01f;
                if (sp.Visible != wantVis)
                    sp.Visible = wantVis;
                sp.Position = _delta + new Vector2(v.X * impEase + sway, v.Y * impEase + 135f * impT * impT);
                sp.Rotation = (i % 2 == 0 ? 1f : -1f) * (2.6f + impT * (4.4f + i * 0.45f));
                float tumble = 0.65f + 0.35f * MathF.Abs(MathF.Cos(impT * 8.0f + i));
                sp.Scale = new Vector2(baseSc * 1.08f, baseSc * 1.08f * tumble);
                sp.Modulate = new Color(1f, 0.97f, 0.92f, cutoutFade);
            }
        }

        float gearAlpha = arrived
            ? Mathf.SmoothStep(0f, 0.14f, impT + 0.12f) * (1.0f - Mathf.SmoothStep(0.58f, 1.0f, impT))
            : 0f;
        float gearPop = Mathf.Lerp(0.45f, 1.08f, impEase);
        bool wantGearVis = arrived && gearAlpha > 0.01f;

        if (_impactGearA != null && GodotObject.IsInstanceValid(_impactGearA))
        {
            if (_impactGearA.Visible != wantGearVis)
                _impactGearA.Visible = wantGearVis;
            _impactGearA.Position = _delta + new Vector2(-46f, -34f) * (0.72f + 0.55f * impEase);
            _impactGearA.Rotation = impT * 4.6f;
            _impactGearA.Scale = new Vector2(0.38f, 0.38f) * gearPop;
            _impactGearA.Modulate = new Color(1f, 0.95f, 0.85f, gearAlpha * 0.92f);
        }

        if (_impactGearB != null && GodotObject.IsInstanceValid(_impactGearB))
        {
            if (_impactGearB.Visible != wantGearVis)
                _impactGearB.Visible = wantGearVis;
            _impactGearB.Position = _delta + new Vector2(52f, 30f) * (0.72f + 0.55f * impEase);
            _impactGearB.Rotation = -impT * 5.8f;
            _impactGearB.Scale = new Vector2(0.42f, 0.42f) * gearPop;
            _impactGearB.Modulate = new Color(1f, 0.95f, 0.85f, gearAlpha * 0.92f);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _rawProgress;
        float qt = _quantizedProgress;

        // 1. Animated jagged torn-parchment wave ribbon + crimson tailor's stitch trail
        float headS = Mathf.Clamp(p / 0.36f, 0f, 1f);
        float tailS = Mathf.Clamp((qt - 0.24f) / 0.48f, 0f, 1f);
        float ribbonAlpha = Mathf.SmoothStep(0f, 0.06f, p) * (1.0f - Mathf.SmoothStep(0.56f, 0.82f, qt));

        if (ribbonAlpha > 0.01f && headS - tailS > 0.03f)
        {
            const int segs = 16;
            Vector2[] spine = _spineBuf;
            Vector2[] topEdge = _topEdgeBuf;
            Vector2[] botEdge = _botEdgeBuf;
            Vector2[] shadowTop = _shadowTopBuf;
            Vector2[] shadowBot = _shadowBotBuf;

            for (int i = 0; i <= segs; i++)
            {
                float frac = i / (float)segs;
                float s = Mathf.Lerp(tailS, headS, frac);
                Vector2 pos = EvalQuad(Vector2.Zero, _ctrl, _delta, s);
                Vector2 tan = EvalQuadTangent(Vector2.Zero, _ctrl, _delta, s);
                Vector2 norm = new(-tan.Y, tan.X);

                float envelope = MathF.Sin(frac * MathF.PI);
                float baseHalfW = (11f + 27f * MathF.Pow(envelope, 0.65f)) * (1.0f - 0.25f * tailS);
                float jagTop = ((i % 2 == 0) ? 1f : -1f) * 5.5f + MathF.Sin(i * 2.7f + _frameIndex * 1.3f) * 4.5f;
                float jagBot = ((i % 2 == 0) ? -1f : 1f) * 5.0f + MathF.Cos(i * 3.1f - _frameIndex * 1.1f) * 4.2f;

                spine[i] = pos;
                topEdge[i] = pos + norm * MathF.Max(3f, baseHalfW + jagTop * envelope);
                botEdge[i] = pos - norm * MathF.Max(3f, baseHalfW + jagBot * envelope);
                shadowTop[i] = topEdge[i] + new Vector2(4f, 7f);
                shadowBot[i] = botEdge[i] + new Vector2(4f, 7f);
            }

            // Sepia drop-shadow + torn parchment ribbon quads
            for (int i = 0; i < segs; i++)
            {
                _quadBuf[0] = shadowTop[i]; _quadBuf[1] = shadowTop[i + 1]; _quadBuf[2] = shadowBot[i + 1]; _quadBuf[3] = shadowBot[i];
                DrawColoredPolygon(_quadBuf, WithAlpha(SepiaInk, 0.26f * ribbonAlpha));
                Color paperCol = i % 2 == 0 ? ParchmentCream : AgedPaper;
                _quadBuf[0] = topEdge[i]; _quadBuf[1] = topEdge[i + 1]; _quadBuf[2] = botEdge[i + 1]; _quadBuf[3] = botEdge[i];
                DrawColoredPolygon(_quadBuf, WithAlpha(paperCol, 0.90f * ribbonAlpha));
            }

            // Deckle sepia ink edges
            DrawPolyline(topEdge, WithAlpha(SepiaInk, 0.82f * ribbonAlpha), 2.5f, antialiased: true);
            DrawPolyline(botEdge, WithAlpha(SepiaInk, 0.82f * ribbonAlpha), 2.5f, antialiased: true);

            // Dashed crimson tailor's stitch trail down the arching spine
            for (int i = 0; i < segs; i++)
            {
                Vector2 a = spine[i].Lerp(spine[i + 1], 0.14f);
                Vector2 b = spine[i].Lerp(spine[i + 1], 0.78f);
                DrawLine(a, b, WithAlpha(SepiaInk, 0.55f * ribbonAlpha), 4.6f, antialiased: true);
                DrawLine(a, b, WithAlpha(StitchCrimson, 0.96f * ribbonAlpha), 2.6f, antialiased: true);
                if (i % 3 == 1)
                {
                    DrawCircle(spine[i], 3.2f, WithAlpha(BrassGold, 0.90f * ribbonAlpha));
                }
            }
        }

        // 2. Arrival detonation at _delta (p >= 0.36f): jagged torn-paper impact ring + ink sparks
        if (p >= ArrivalProgress)
        {
            float impRaw = Mathf.Clamp((p - ArrivalProgress) / (1.0f - ArrivalProgress), 0f, 1f);
            float impT = QuantizePhase(impRaw, 7f);
            float ringAlpha = (1.0f - Mathf.SmoothStep(0.45f, 1.0f, impT));
            float impEase = 1.0f - MathF.Pow(1.0f - MathF.Max(impT, 0.08f), 2.1f);

            if (ringAlpha > 0.01f)
            {
                const int ringVerts = 20;
                float outerR = Mathf.Lerp(34f, 168f, impEase);
                float innerR = MathF.Max(10f, outerR - Mathf.Lerp(26f, 10f, impEase));
                Vector2[] outerPts = _ringOuterBuf;
                Vector2[] innerPts = _ringInnerBuf;

                for (int i = 0; i <= ringVerts; i++)
                {
                    int idx = i % ringVerts;
                    float ang = idx * (MathF.Tau / ringVerts) + _frameIndex * 0.08f;
                    float tooth = (idx % 2 == 0 ? 1.12f : 0.90f) + 0.05f * MathF.Sin(idx * 3.0f);
                    float rOut = outerR * tooth;
                    float rIn = MathF.Max(6f, MathF.Min(rOut - 5f, innerR * (0.92f + 0.06f * (idx % 2))));
                    Vector2 radial = new(MathF.Cos(ang), MathF.Sin(ang));
                    outerPts[i] = _delta + radial * rOut;
                    innerPts[i] = _delta + radial * rIn;
                }

                for (int i = 0; i < ringVerts; i++)
                {
                    Color segCol = i % 3 == 0 ? AgedPaper : ParchmentCream;
                    _quadBuf[0] = outerPts[i]; _quadBuf[1] = outerPts[i + 1]; _quadBuf[2] = innerPts[i + 1]; _quadBuf[3] = innerPts[i];
                    DrawColoredPolygon(_quadBuf, WithAlpha(segCol, 0.88f * ringAlpha));
                }

                DrawPolyline(outerPts, WithAlpha(SepiaInk, 0.86f * ringAlpha), 2.8f, antialiased: true);
                DrawPolyline(innerPts, WithAlpha(StitchCrimson, 0.82f * ringAlpha), 2.2f, antialiased: true);

                // Initial parchment sunburst flash on impact
                if (impRaw < 0.34f)
                {
                    float flashAlpha = (1.0f - impRaw / 0.34f) * 0.92f;
                    for (int k = 0; k < 8; k++)
                    {
                        float a0 = k * (MathF.Tau / 8f);
                        float a1 = a0 + 0.24f;
                        float r = Mathf.Lerp(38f, 92f, impRaw / 0.34f) * (k % 2 == 0 ? 1.0f : 0.72f);
                        Vector2 pA = _delta + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * r;
                        Vector2 pB = _delta + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * (r * 0.56f);
                        _triBuf[0] = _delta; _triBuf[1] = pA; _triBuf[2] = pB;
                        DrawColoredPolygon(_triBuf, WithAlpha(k % 2 == 0 ? ParchmentCream : BrassGold, flashAlpha));
                    }
                }
            }

            // 14 deterministic sepia & vermilion ink sparks radiating from impact center
            float sparkAlpha = 1.0f - Mathf.SmoothStep(0.38f, 1.0f, impT);
            if (sparkAlpha > 0.01f)
            {
                const int sparkCount = 14;
                for (int i = 0; i < sparkCount; i++)
                {
                    float ang = i * (MathF.Tau / sparkCount) + (i % 3) * 0.16f;
                    Vector2 ray = new(MathF.Cos(ang), MathF.Sin(ang));
                    float maxDist = 115f + (i % 4) * 34f;
                    float headDist = Mathf.Lerp(18f, maxDist, impEase);
                    float tailDist = MathF.Max(8f, headDist - Mathf.Lerp(34f, 14f, impEase));
                    Vector2 p0 = _delta + ray * tailDist;
                    Vector2 p1 = _delta + ray * headDist;

                    Color col = (i % 3) switch
                    {
                        0 => SepiaInk,
                        1 => VermilionSpark,
                        _ => BrassGold,
                    };
                    DrawLine(p0, p1, WithAlpha(col, 0.92f * sparkAlpha), i % 2 == 0 ? 3.4f : 2.5f, antialiased: true);
                }
            }
        }
    }

    private static float QuantizePhase(float u01, float steps)
    {
        float clamped = Mathf.Clamp(u01, 0f, 1f);
        return Mathf.Clamp(MathF.Floor(clamped * steps + 0.0001f) / steps, 0f, 1f);
    }

    private static Vector2 EvalQuad(Vector2 p0, Vector2 p1, Vector2 p2, float s)
    {
        float inv = 1f - s;
        return p0 * (inv * inv) + p1 * (2f * inv * s) + p2 * (s * s);
    }

    private static Vector2 EvalQuadTangent(Vector2 p0, Vector2 p1, Vector2 p2, float s)
    {
        Vector2 d = (p1 - p0) * (2f * (1f - s)) + (p2 - p1) * (2f * s);
        return d.LengthSquared() > 0.0001f ? d.Normalized() : Vector2.Left;
    }

    private static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));
}

/// <summary>
/// Snappy 0.55s 10-FPS Collage Form hurt reaction: 8 tumbling torn paper clippings + jagged
/// paper-tear puff lines radiating from the Boss's center when damaged.
/// </summary>
public partial class NCollageHurtScrapSplashVfx : Node2D
{
    private const float DurationSec = 0.55f;
    private const float HurtFps = 10.0f;

    private static readonly Color ParchmentCream = new(0.99f, 0.94f, 0.82f, 1f);
    private static readonly Color SepiaInk = new(0.24f, 0.14f, 0.10f, 1f);
    private static readonly Color HurtCrimson = new(0.86f, 0.24f, 0.20f, 1f);

    private readonly Sprite2D?[] _clippings = new Sprite2D?[8];
    private readonly Vector2[] _vels = new Vector2[8];
    private readonly Vector2[] _zigBuf = new Vector2[4];
    private readonly Vector2[] _puffRingBuf = new Vector2[15];
    private float _elapsed;
    private float _currentT;
    private float _lastEvalT = float.NaN;
    private float? _deterministicProgress;

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
        {
            Evaluate(_deterministicProgress.Value, force: true);
            SetProcess(false);
        }
        else
        {
            SetProcess(true);
        }
    }

    public static NCollageHurtScrapSplashVfx Create(Vector2 localPos)
    {
        var vfx = new NCollageHurtScrapSplashVfx
        {
            Position = localPos,
            ZAsRelative = false,
            ZIndex = 14,
            ProcessMode = ProcessModeEnum.Always,
        };

        string[] paths =
        [
            NCollageTheatreStage.FlutterScrapATexPath,
            NCollageTheatreStage.FlutterScrapBTexPath,
            NCollageTheatreStage.FlutterScrapCTexPath,
            NCollageTheatreStage.TapeStripTexPath,
            NCollageTheatreStage.StampCutoutTexPath,
            NCollageTheatreStage.MothCutoutTexPath,
            NCollageTheatreStage.FlutterScrapATexPath,
            NCollageTheatreStage.FlutterScrapBTexPath,
        ];

        for (int i = 0; i < vfx._clippings.Length; i++)
        {
            float ang = i * (MathF.Tau / vfx._clippings.Length) + (i % 2) * 0.21f;
            float speed = 185f + (i % 3) * 52f;
            vfx._vels[i] = new Vector2(MathF.Cos(ang) * speed, MathF.Sin(ang) * speed * 0.82f - 42f);

            Texture2D? tex = NCollageBeastTheatreProps.LoadTex(paths[i]);
            if (tex == null)
                continue;

            var sp = new Sprite2D
            {
                Texture = tex,
                Scale = new Vector2(0.46f, 0.46f),
            };
            vfx.AddChild(sp);
            vfx._clippings[i] = sp;
        }

        vfx.Evaluate(0f);
        return vfx;
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        _elapsed += (float)delta;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            QueueFree();
            return;
        }

        Evaluate(progress);
    }

    private void Evaluate(float progress, bool force = false)
    {
        float steps = DurationSec * HurtFps;
        float qt = MathF.Floor(Mathf.Clamp(progress, 0f, 1f) * steps) / steps;
        float t = Mathf.Clamp(qt, 0f, 1f);
        if (!force && t == _lastEvalT)
            return;
        _lastEvalT = t;
        _currentT = t;

        float ease = 1.0f - MathF.Pow(1.0f - t, 2.3f);
        float alpha = 1.0f - Mathf.SmoothStep(0.50f, 1.0f, t);
        float hurtTintWeight = 1.0f - Mathf.SmoothStep(0f, 0.55f, t);
        Color clipColor = new Color(1f, 0.98f, 0.93f, 1f).Lerp(new Color(1f, 0.72f, 0.65f, 1f), hurtTintWeight * 0.65f);

        for (int i = 0; i < _clippings.Length; i++)
        {
            Sprite2D? sp = _clippings[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            Vector2 v = _vels[i];
            float sway = MathF.Sin(t * 11f + i * 1.5f) * 16f;
            sp.Position = new Vector2(v.X * ease + sway, v.Y * ease + 110f * t * t);
            sp.Rotation = (i % 2 == 0 ? 1f : -1f) * t * (4.2f + (i % 3) * 0.75f);
            float tumble = 0.64f + 0.36f * MathF.Abs(MathF.Cos(t * 9.0f + i));
            sp.Scale = new Vector2(0.46f, 0.46f * tumble);
            sp.Modulate = new Color(clipColor.R, clipColor.G, clipColor.B, alpha);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float t = _currentT;
        float alpha = 1.0f - Mathf.SmoothStep(0.32f, 0.96f, t);
        if (alpha <= 0.01f)
            return;

        float ease = 1.0f - MathF.Pow(1.0f - MathF.Max(t, 0.08f), 2.0f);

        // 10 jagged paper-tear puff lines radiating from the Boss center
        const int tearCount = 10;
        for (int i = 0; i < tearCount; i++)
        {
            float ang = i * (MathF.Tau / tearCount) + 0.15f;
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            Vector2 perp = new(-dir.Y, dir.X);

            float rStart = Mathf.Lerp(16f, 44f, ease);
            float rMid = Mathf.Lerp(42f, 96f, ease);
            float rEnd = Mathf.Lerp(64f, 138f + (i % 3) * 18f, ease);
            float zig = (i % 2 == 0 ? 1f : -1f) * 11f;

            Vector2[] pts = _zigBuf;
            pts[0] = dir * rStart;
            pts[1] = dir * (rStart + (rMid - rStart) * 0.5f) + perp * zig;
            pts[2] = dir * rMid - perp * (zig * 0.85f);
            pts[3] = dir * rEnd + perp * (zig * 0.45f);

            Color lineCol = i % 3 == 0 ? HurtCrimson : (i % 2 == 0 ? ParchmentCream : SepiaInk);
            DrawPolyline(pts, WithAlpha(SepiaInk, 0.58f * alpha), 4.2f, antialiased: true);
            DrawPolyline(pts, WithAlpha(lineCol, 0.90f * alpha), 2.4f, antialiased: true);
        }

        // Snappy torn-paper center puff ring flash
        if (t < 0.52f)
        {
            float puffAlpha = (1.0f - t / 0.52f) * 0.88f;
            float r = Mathf.Lerp(28f, 94f, ease);
            const int n = 14;
            Vector2[] ring = _puffRingBuf;
            for (int i = 0; i <= n; i++)
            {
                int idx = i % n;
                float a = idx * (MathF.Tau / n);
                float jag = idx % 2 == 0 ? 1.14f : 0.86f;
                ring[i] = new Vector2(MathF.Cos(a), MathF.Sin(a)) * (r * jag);
            }

            DrawPolyline(ring, WithAlpha(ParchmentCream, puffAlpha), 5.0f, antialiased: true);
            DrawPolyline(ring, WithAlpha(HurtCrimson, puffAlpha * 0.90f), 2.2f, antialiased: true);
        }
    }

    private static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));
}
