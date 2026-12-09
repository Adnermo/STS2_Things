using System;
using System.Collections.Generic;
using Godot;

namespace STS2_Things.Visuals;

/// <summary>
/// Pure 2D cylindrical strip-mesh &amp; orbital-perspective articulated rooftop machine-gun turret
/// for the Parallel Forest Train — inspired directly by <c>ThingsHumanFaceColumn</c> (人面柱) and
/// <c>ThingsHumanFaceTower</c> (人面塔) 2D cylindrical transforms!
///
/// Zero 3D nodes, zero SubViewports, zero Camera3D:
/// - Fixed hand-painted bolted roof pedestal &amp; swivel ring (<c>journey_train_parallel_turret_base.png</c>)
/// - Real-time 2D domed cylindrical <see cref="ArrayMesh"/> strip projection (<c>28 x 5</c> smooth bilinear quads)
///   wrapping the seamless 360° hand-painted armor panorama (<c>journey_train_parallel_turret_cupola_wrap.png</c>)
///   with exact <c>x = r(v)*sin(theta)</c>, <c>y = -h(v)*cos(alpha) + r(v)*cos(theta)*sin(alpha)</c>,
///   directional vertex cosine shading, and crisp dark hand-inked outer silhouette contour!
/// - Synchronously spinning 2D foreshortened domed roof hatch (<c>journey_train_parallel_turret_dome_cap.png</c>)
///   whose twin brass ribs weld 1:1 onto the cylindrical side wall ribs across all 360°.
/// - Orbiting foreshortened 2D spoked brass cogwheels on both flanks, orbiting brass ammo drum + cartridge belt
///   with smooth front/back Z-order wrap behind the cupola silhouette, and hooded amber-to-crimson optical lantern
///   morphing smoothly between side profile and front headlamp view.
/// - Perspective-foreshortened hand-painted perforated brass barrel with near-cheek mantlet slot occlusion,
///   opening hollow circular front muzzle bell (<c>journey_train_parallel_turret_muzzle_front.png</c>),
///   pure coaxial 2D recoil, barrel cooling-jacket heat glow, and soft painterly radial 2D muzzle flash!
/// </summary>
[GlobalClass]
public partial class NParallelTurret2D : Node2D
{
    public const string Turret2DShaderPath = "res://shaders/backgrounds/train_parallel_turret_2d.gdshader";

    public const string BaseTexPath = "res://images/rooms/journey_train/journey_train_parallel_turret_base.png";
    public const string CupolaWrapTexPath = "res://images/rooms/journey_train/journey_train_parallel_turret_cupola_wrap.png";
    public const string DomeCapTexPath = "res://images/rooms/journey_train/journey_train_parallel_turret_dome_cap.png";
    public const string GearTexPath = "res://images/rooms/journey_train/journey_train_parallel_turret_gear.png";
    public const string DrumTexPath = "res://images/rooms/journey_train/journey_train_parallel_turret_drum.png";
    public const string LampSideTexPath = "res://images/rooms/journey_train/journey_train_parallel_turret_lamp.png";
    public const string LampFrontTexPath = "res://images/rooms/journey_train/journey_train_parallel_turret_lamp_front.png";
    public const string BarrelTexPath = "res://images/rooms/journey_train/journey_train_parallel_turret_barrel.png";
    public const string MuzzleFrontTexPath = "res://images/rooms/journey_train/journey_train_parallel_turret_muzzle_front.png";

    public const float MinPitchDownDeg = -10.0f;
    public const float MaxPitchDownDeg = 68.0f;
    public const float PatrolYawDeg = -84.0f; // Classic side-profile pointing left along tracks
    public const float PatrolPitchDownDeg = 10.0f;

    // Overhead perspective tilt (identical concept to HumanFaceColumn DEPTH/RADIUS cylindrical arc!)
    public const float CameraTiltDeg = 13.5f;
    public static readonly float CosAlpha = MathF.Cos(Mathf.DegToRad(CameraTiltDeg));
    public static readonly float SinAlpha = MathF.Sin(Mathf.DegToRad(CameraTiltDeg));

    // Canonical turret dimensions in room pixels (origin (0, 0) = exact roof mounting baseline!)
    private const float BaseSpriteScale = 0.64f;
    private const float SwivelCenterXInBase = 309.0f;
    private const float RoofBaseYInBase = 278.0f;
    private const float SwivelSeamYInBase = 220.0f;
    private const float SwivelSeamY = -(RoofBaseYInBase - SwivelSeamYInBase) * BaseSpriteScale; // -37.12 px

    private const int CylStrips = 28;
    private static readonly float[] ProfileV = [0.00f, 0.12f, 0.28f, 0.54f, 0.84f, 1.00f];
    private static readonly float[] ProfileR = [42.0f, 53.5f, 61.5f, 64.0f, 63.2f, 62.2f];
    private static readonly float[] ProfileH = [74.0f, 68.5f, 56.5f, 35.0f, 11.5f, 0.0f];

    private const float TrunnionRadius = 56.0f;
    private const float TrunnionHeight = 42.5f;
    private const float RestBarrelLengthPx = 128.0f;
    private const float MaxRecoilPx = 16.5f;
    private const float BarrelPivotXInTex = 260.0f;
    private const float BarrelPivotYInTex = 64.0f;
    private const float BarrelMuzzleXInTex = 32.0f;
    private const float BarrelTexLengthPx = BarrelPivotXInTex - BarrelMuzzleXInTex; // 228 px

    private const float GearAngleOffsetDeg = 64.0f;
    private const float GearHeight = 31.0f;
    private const float GearRadius = 65.5f;
    private const float GearDisplayScale = 0.58f;

    private const float DrumAngleOffsetDeg = 114.0f;
    private const float DrumHeight = 32.0f;
    private const float DrumRadius = 66.5f;
    private const float DrumDisplayScale = 0.64f;

    private const float LampAngleOffsetDeg = -26.0f;
    private const float LampHeight = 77.5f;
    private const float LampRadius = 38.0f;
    private const float LampDisplayScale = 0.66f;

    private const float EjectAngleOffsetDeg = -100.0f;
    private const float EjectHeight = 52.0f;
    private const float EjectRadius = 64.0f;

    private const float GearPitchRatio = 3.6f;
    private const float GearYawRatio = 1.4f;
    private const float LightAzimuthRad = -0.56f; // Warm cathedral sunlight from upper-left-front (-32 deg)

    private static readonly StringName ParamWrapU = new("wrap_u");
    private static readonly StringName ParamUOffset = new("u_offset");
    private static readonly StringName ParamTimeSec = new("time_sec");
    private static readonly StringName ParamSunOpen = new("sun_open");
    private static readonly StringName ParamDamageRatio = new("damage_ratio");
    private static readonly StringName ParamTargetHighlight = new("target_highlight");
    private static readonly StringName ParamHitFlash = new("hit_flash");
    private static readonly StringName ParamBarrelHeat = new("barrel_heat");

    private static Shader? _sharedTurretShader;
    private static Texture2D? _texBase;
    private static Texture2D? _texCupolaWrap;
    private static Texture2D? _texDomeCap;
    private static Texture2D? _texGear;
    private static Texture2D? _texDrum;
    private static Texture2D? _texLampSide;
    private static Texture2D? _texLampFront;
    private static Texture2D? _texBarrel;
    private static Texture2D? _texMuzzleFront;
    private static Texture2D? _texLight;
    private static Texture2D? _texDot;

    private Sprite2D? _baseSprite;
    private MeshInstance2D? _cupolaMeshNode;
    private ArrayMesh? _cupolaMesh;
    private MeshInstance2D? _nearCheekMeshNode;
    private ArrayMesh? _nearCheekMesh;
    private Line2D? _cupolaOutline;
    private Node2D? _domeCapSquash;
    private Sprite2D? _domeCapSprite;

    private Node2D? _gearRightHolder;
    private Sprite2D? _gearRightSprite;
    private Node2D? _gearLeftHolder;
    private Sprite2D? _gearLeftSprite;

    private Node2D? _drumHolder;
    private Sprite2D? _drumSprite;

    private Node2D? _lampHolder;
    private Sprite2D? _lampSideSprite;
    private Sprite2D? _lampFrontSprite;
    private Sprite2D? _lampGlowSprite;

    private Node2D? _barrelRoot;
    private Sprite2D? _barrelSprite;
    private Sprite2D? _muzzleFrontSprite;
    private Sprite2D? _muzzleFlash2DGlow;
    private Sprite2D? _muzzleFlash2DCore;

    private ShaderMaterial? _wrapMat;
    private ShaderMaterial? _cheekMat;
    private ShaderMaterial? _partMat;
    private ShaderMaterial? _barrelMat;
    private readonly List<ShaderMaterial> _allMats = new();

    private Godot.Collections.Array? _cheekArrays;
    private float _lastCheekYawRad = float.NaN;
    private bool _lastCheekVisible;

    private bool _rigDirty = true;
    private bool _uniformsDirty = true;
    private float _lastWrapUOffset = float.NaN;
    private float _lastSunOpen = float.NaN;
    private float _lastDamageRatio = float.NaN;
    private float _lastTargetHighlight = float.NaN;
    private float _lastHitFlash = float.NaN;
    private float _lastBarrelHeat = float.NaN;
    private float _lastTimeSec = float.NaN;

    // Reusable buffers for zero-GC per-frame cylindrical strip projection!
    private readonly Vector2[] _cylVerts = new Vector2[(CylStrips + 1) * 6];
    private readonly Vector2[] _cylUvs = new Vector2[(CylStrips + 1) * 6];
    private readonly Color[] _cylCols = new Color[(CylStrips + 1) * 6];
    private readonly int[] _cylIndices = new int[CylStrips * 5 * 6];

    private const int CheekStrips = 4;
    private readonly Vector2[] _cheekVerts = new Vector2[(CheekStrips + 1) * 6];
    private readonly Vector2[] _cheekUvs = new Vector2[(CheekStrips + 1) * 6];
    private readonly Color[] _cheekCols = new Color[(CheekStrips + 1) * 6];
    private readonly int[] _cheekIndices = new int[CheekStrips * 5 * 6];

    // Second-order spring-damper 2D cylindrical kinematics
    private float _currentYawDeg = PatrolYawDeg;
    private float _yawVelDeg;
    private float _targetYawDeg = PatrolYawDeg;

    private float _currentPitchDownDeg = PatrolPitchDownDeg;
    private float _pitchVelDeg;
    private float _targetPitchDownDeg = PatrolPitchDownDeg;

    private float _gearSpinDeg;
    private float _recoilNorm;
    private float _muzzleFlashNorm;
    private float _barrelHeat;
    private float _lampAlert;
    private float _sunOpen = 0.65f;
    private float _damageRatio;
    private float _targetHighlight;
    private float _hitFlash;
    private float _timeSec;
    private bool _built;
    private bool _drumInFront = true;
    private bool _barrelInFront = true;
    private bool _lampInFront = true;
    private int _appliedDrawOrderMask = -1;

    // Live cached 2D anchors relative to this node's roof-contact origin (0, 0)
    private Vector2 _cachedTrunnionPos = new(-54.0f, -78.0f);
    private Vector2 _cachedMuzzlePos = new(-178.0f, -56.0f);
    private Vector2 _cachedBarrelDir2D = new(-0.98f, 0.18f);
    private Vector2 _cachedEjectPos = new(44.0f, -86.0f);

    public float CurrentYawDeg => _currentYawDeg;
    public float CurrentPitchDownDeg => _currentPitchDownDeg;
    public float TargetYawDeg => _targetYawDeg;
    public float TargetPitchDownDeg => _targetPitchDownDeg;

    public override void _Ready()
    {
        EnsureBuilt();
    }

    public override void _ExitTree()
    {
        _cheekArrays?.Clear();
        _cheekArrays?.Dispose();
        _cheekArrays = null;
        base._ExitTree();
    }

    public void EnsureBuilt()
    {
        if (_built)
            return;
        _built = true;

        LoadSharedResources();
        BuildMeshIndexBuffers();

        _wrapMat = CreateShaderMaterial(wrapU: true);
        _cheekMat = CreateShaderMaterial(wrapU: true);
        _partMat = CreateShaderMaterial(wrapU: false);
        _barrelMat = CreateShaderMaterial(wrapU: false);

        _cheekArrays = new Godot.Collections.Array();
        _cheekArrays.Resize((int)Mesh.ArrayType.Max);
        _cheekArrays[(int)Mesh.ArrayType.Index] = _cheekIndices;

        // All turret children stay at ZAsRelative = true, ZIndex = 0 so the turret remains locked
        // inside _parallelTrainTrackRoot (-12) behind the carriage window mullions & curtains.
        // Internal back-to-front layering is maintained via sibling order in SyncChildDrawOrder().

        // Layer 0: Fixed bolted roof mounting flange & swivel ring (never rotates!)
        _baseSprite = new Sprite2D
        {
            Name = "FixedRoofBase",
            Texture = _texBase,
            Centered = false,
            Position = new Vector2(-SwivelCenterXInBase * BaseSpriteScale, -RoofBaseYInBase * BaseSpriteScale),
            Scale = new Vector2(BaseSpriteScale, BaseSpriteScale),
            Modulate = new Color(1.22f, 1.26f, 1.30f, 1.0f),
            Material = _partMat,
            ZAsRelative = true,
            ZIndex = 0,
        };
        AddChild(_baseSprite);

        // Layer 2: Real-time 2D Cylindrical Strip-Mesh Armored Cupola (built once; yaw rotates via shader u_offset!)
        _cupolaMesh = new ArrayMesh();
        BuildStaticCupolaCylinderMesh();
        _cupolaMeshNode = new MeshInstance2D
        {
            Name = "CylindricalCupola2D",
            Mesh = _cupolaMesh,
            Texture = _texCupolaWrap,
            TextureRepeat = TextureRepeatEnum.Enabled,
            TextureFilter = TextureFilterEnum.Linear,
            Material = _wrapMat,
            ZAsRelative = true,
            ZIndex = 0,
        };
        AddChild(_cupolaMeshNode);

        // Layer 3: Crisp 2.2px dark hand-inked silhouette contour matching STS2 painted train art
        _cupolaOutline = new Line2D
        {
            Name = "CupolaSilhouetteInk",
            Width = 2.4f,
            DefaultColor = new Color(0.085f, 0.098f, 0.112f, 0.96f),
            JointMode = Line2D.LineJointMode.Round,
            BeginCapMode = Line2D.LineCapMode.Round,
            EndCapMode = Line2D.LineCapMode.Round,
            Antialiased = true,
            Closed = true,
            ZAsRelative = true,
            ZIndex = 0,
        };
        BuildStaticCupolaSilhouetteOutline();
        AddChild(_cupolaOutline);

        // Layer 4: Synchronously rotating foreshortened 2D domed roof hatch (brass ribs weld 1:1 to cylinder wall!)
        _domeCapSquash = new Node2D
        {
            Name = "DomeCapSquash",
            Position = new Vector2(0.0f, SwivelSeamY - ProfileH[0] * CosAlpha),
            Scale = new Vector2(1.0f, SinAlpha),
            ZAsRelative = true,
            ZIndex = 0,
        };
        AddChild(_domeCapSquash);

        float capTexRadius = _texDomeCap != null ? MathF.Max(1.0f, _texDomeCap.GetWidth() * 0.5f * (122.0f / 128.0f)) : 122.0f;
        float capScale = (ProfileR[0] + 1.2f) / capTexRadius;
        _domeCapSprite = new Sprite2D
        {
            Name = "DomeCapSprite",
            Texture = _texDomeCap,
            Centered = true,
            Scale = new Vector2(capScale, capScale),
            Material = _partMat,
        };
        _domeCapSquash.AddChild(_domeCapSprite);

        // Layer 5: Orbiting foreshortened 2D spoked brass elevation cogwheels on BOTH flanks
        (_gearRightHolder, _gearRightSprite) = CreateOrbitingGear("GearRightFlank");
        (_gearLeftHolder, _gearLeftSprite) = CreateOrbitingGear("GearLeftFlank");

        // Layer 5 / 1 (dynamic front/back sibling wrap): Orbiting hand-painted brass ammo drum + cartridge feed belt
        _drumHolder = new Node2D
        {
            Name = "AmmoDrumOrbit",
            ZAsRelative = true,
            ZIndex = 0,
        };
        AddChild(_drumHolder);
        _drumSprite = new Sprite2D
        {
            Name = "AmmoDrumSprite",
            Texture = _texDrum,
            Centered = false,
            Offset = new Vector2(-78.0f, -84.0f), // Exact circular drum center baked in 144x144 canvas
            Scale = new Vector2(DrumDisplayScale, DrumDisplayScale),
            Material = _partMat,
        };
        _drumHolder.AddChild(_drumSprite);

        // Layer 6 / 1 (dynamic front/back sibling wrap): Articulated perspective-foreshortened machine-gun barrel
        _barrelRoot = new Node2D
        {
            Name = "ArticulatedBarrelRoot",
            ZAsRelative = true,
            ZIndex = 0,
        };
        AddChild(_barrelRoot);

        // Note: `journey_train_parallel_turret_barrel.png` points LEFT (-X) with trunnion at (260, 64)!
        // We flip local X so Angle=0 points along +X (`dir2D.Angle()`), making rotation 100% standard!
        _barrelSprite = new Sprite2D
        {
            Name = "PerforatedBarrelSprite",
            Texture = _texBarrel,
            Centered = false,
            Offset = new Vector2(-BarrelPivotXInTex, -BarrelPivotYInTex),
            Material = _barrelMat,
        };
        _barrelRoot.AddChild(_barrelSprite);

        _muzzleFrontSprite = new Sprite2D
        {
            Name = "HollowMuzzleFrontBell",
            Texture = _texMuzzleFront,
            Centered = true,
            Material = _partMat,
            Visible = false,
        };
        _barrelRoot.AddChild(_muzzleFrontSprite);

        // Layer 7: Near curved brass mantlet arch lip (overlaps the barrel breech socket cleanly at 3/4 & side angles!)
        _nearCheekMesh = new ArrayMesh();
        _nearCheekMeshNode = new MeshInstance2D
        {
            Name = "NearMantletCheekOverlay",
            Mesh = _nearCheekMesh,
            Texture = _texCupolaWrap,
            TextureRepeat = TextureRepeatEnum.Enabled,
            TextureFilter = TextureFilterEnum.Linear,
            Material = _cheekMat,
            ZAsRelative = true,
            ZIndex = 0,
            Visible = false,
        };
        AddChild(_nearCheekMeshNode);

        // Layer 8 / 1 (dynamic front/back sibling wrap): Orbiting hooded optical sight lantern (side <-> front headlamp morph!)
        _lampHolder = new Node2D
        {
            Name = "OpticalSightLanternOrbit",
            ZAsRelative = true,
            ZIndex = 0,
        };
        AddChild(_lampHolder);

        _lampSideSprite = new Sprite2D
        {
            Name = "LampSideProfile",
            Texture = _texLampSide,
            Centered = true,
            Scale = new Vector2(LampDisplayScale, LampDisplayScale),
            Material = _partMat,
        };
        _lampHolder.AddChild(_lampSideSprite);

        _lampFrontSprite = new Sprite2D
        {
            Name = "LampFrontView",
            Texture = _texLampFront,
            Centered = true,
            Scale = new Vector2(LampDisplayScale * 0.88f, LampDisplayScale * 0.88f),
            Material = _partMat,
            Visible = false,
        };
        _lampHolder.AddChild(_lampFrontSprite);

        if (_texLight != null)
        {
            _lampGlowSprite = new Sprite2D
            {
                Name = "LampOpticalGlow",
                Texture = _texLight,
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                Scale = new Vector2(0.18f, 0.18f),
                Modulate = new Color(1.0f, 0.68f, 0.18f, 0.36f),
            };
            _lampHolder.AddChild(_lampGlowSprite);
        }

        // Layer 9: Soft painterly radial 2D muzzle flash anchored pixel-exact on projected 2D muzzle tip!
        if (_texLight != null)
        {
            _muzzleFlash2DGlow = new Sprite2D
            {
                Name = "MuzzleFlash2DGlow",
                Texture = _texLight,
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                Visible = false,
                ZAsRelative = true,
                ZIndex = 0,
            };
            AddChild(_muzzleFlash2DGlow);
        }
        if (_texDot != null || _texLight != null)
        {
            _muzzleFlash2DCore = new Sprite2D
            {
                Name = "MuzzleFlash2DCore",
                Texture = _texDot ?? _texLight,
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                Visible = false,
                ZAsRelative = true,
                ZIndex = 0,
            };
            AddChild(_muzzleFlash2DCore);
        }

        _rigDirty = false;
        _uniformsDirty = false;
        ApplyRigTransforms();
        ApplyShaderUniforms();
    }

    public void SetRenderActive(bool active)
    {
        bool wasVisible = Visible;
        Visible = active;
        if (active && !wasVisible && _built)
        {
            if (_rigDirty)
                ApplyRigTransforms();
            if (_uniformsDirty)
                ApplyShaderUniforms();
        }
    }

    /// <summary>
    /// Commands desired cylindrical turntable yaw (degrees: 0 = dead front facing camera/player deck,
    /// -90 = left along track, +90 = right along track, ±180 = rear) and barrel pitch-down angle.
    /// </summary>
    public void SetTargetAngles(float yawDeg, float pitchDownDeg, bool snapImmediate = false)
    {
        _targetYawDeg = WrapAngleDeg(yawDeg);
        _targetPitchDownDeg = Mathf.Clamp(pitchDownDeg, MinPitchDownDeg, MaxPitchDownDeg);

        if (snapImmediate)
        {
            float dYaw = ShortestAngleDeltaDeg(_currentYawDeg, _targetYawDeg);
            float dPitch = _targetPitchDownDeg - _currentPitchDownDeg;
            _gearSpinDeg += -dPitch * GearPitchRatio + dYaw * GearYawRatio;
            _currentYawDeg = _targetYawDeg;
            _currentPitchDownDeg = _targetPitchDownDeg;
            _yawVelDeg = 0.0f;
            _pitchVelDeg = 0.0f;
            ApplyRigTransforms();
        }
    }

    public void AddAngularImpulse(float yawVelImpulseDeg, float pitchVelImpulseDeg)
    {
        _yawVelDeg += yawVelImpulseDeg;
        _pitchVelDeg += pitchVelImpulseDeg;
    }

    public void TriggerShotRecoil(float flashStrength = 1.0f)
    {
        _recoilNorm = 1.0f;
        _muzzleFlashNorm = Mathf.Clamp(flashStrength, 0.0f, 1.0f);
        _barrelHeat = Mathf.Min(1.0f, _barrelHeat + 0.44f);
        _pitchVelDeg -= 65.0f;
        ApplyRigTransforms();
        ApplyShaderUniforms();
    }

    public void SetDeterministicFx(float recoilNorm, float muzzleFlashNorm, float lampAlert, float barrelHeat = 0.0f)
    {
        _recoilNorm = Mathf.Clamp(recoilNorm, 0.0f, 1.0f);
        _muzzleFlashNorm = Mathf.Clamp(muzzleFlashNorm, 0.0f, 1.0f);
        _lampAlert = Mathf.Clamp(lampAlert, 0.0f, 1.0f);
        _barrelHeat = Mathf.Clamp(barrelHeat, 0.0f, 1.0f);
        ApplyRigTransforms();
        ApplyShaderUniforms();
    }

    public void SetLightingAndDamageState(
        float timeSec,
        float sunOpen,
        float damageRatio,
        float targetHighlight,
        float hitFlash,
        float lampAlert)
    {
        _timeSec = timeSec;
        _sunOpen = Mathf.Clamp(sunOpen, 0.0f, 1.0f);
        _damageRatio = Mathf.Clamp(damageRatio, 0.0f, 1.0f);
        _targetHighlight = Mathf.Clamp(targetHighlight, 0.0f, 1.0f);
        _hitFlash = Mathf.Clamp(hitFlash, 0.0f, 1.0f);
        _lampAlert = Mathf.Clamp(lampAlert, 0.0f, 1.0f);
        ApplyShaderUniforms();
        if (Visible)
            UpdateOpticalLampVisuals();
    }

    public void StepKinematics(float dt, bool highTorqueLock)
    {
        if (!_built)
            EnsureBuilt();

        float yawStiff = highTorqueLock ? 175.0f : 52.0f;
        float yawDamp = highTorqueLock ? 20.5f : 12.2f;
        float pitchStiff = highTorqueLock ? 210.0f : 64.0f;
        float pitchDamp = highTorqueLock ? 21.5f : 13.0f;

        float prevYaw = _currentYawDeg;
        float prevPitch = _currentPitchDownDeg;

        float yawErr = ShortestAngleDeltaDeg(_currentYawDeg, _targetYawDeg);
        _yawVelDeg += (yawErr * yawStiff - _yawVelDeg * yawDamp) * dt;
        _currentYawDeg = WrapAngleDeg(_currentYawDeg + _yawVelDeg * dt);

        float pitchErr = _targetPitchDownDeg - _currentPitchDownDeg;
        _pitchVelDeg += (pitchErr * pitchStiff - _pitchVelDeg * pitchDamp) * dt;
        _currentPitchDownDeg = Mathf.Clamp(_currentPitchDownDeg + _pitchVelDeg * dt, MinPitchDownDeg - 4.0f, MaxPitchDownDeg + 4.0f);

        float dYaw = ShortestAngleDeltaDeg(prevYaw, _currentYawDeg);
        float dPitch = _currentPitchDownDeg - prevPitch;
        _gearSpinDeg += -dPitch * GearPitchRatio + dYaw * GearYawRatio;

        if (_recoilNorm > 0.0f)
            _recoilNorm = Mathf.Max(0.0f, _recoilNorm - dt * 7.4f);
        if (_muzzleFlashNorm > 0.0f)
            _muzzleFlashNorm = Mathf.Max(0.0f, _muzzleFlashNorm - dt * 9.5f);
        bool hadHeat = _barrelHeat > 0.001f || (!float.IsNaN(_lastBarrelHeat) && _lastBarrelHeat > 0.001f);
        if (_barrelHeat > 0.0f)
            _barrelHeat = Mathf.Max(0.0f, _barrelHeat - dt * 0.35f);

        ApplyRigTransforms();
        if (hadHeat)
            ApplyShaderUniforms();
    }

    public Vector2 GetProjectedMuzzleOffsetFromRoofAnchor() => _cachedMuzzlePos;

    public Vector2 GetProjectedTrunnionOffsetFromRoofAnchor() => _cachedTrunnionPos;

    public Vector2 GetProjectedEjectOffsetFromRoofAnchor() => _cachedEjectPos;

    public Vector2 GetProjectedBarrelDir2D() => _cachedBarrelDir2D;

    /// <summary>
    /// Returns the canonical 3D-equivalent aiming unit vector (+X right, +Y up, +Z toward foreground deck)
    /// derived from the current 2D cylindrical yaw &amp; pitch.
    /// </summary>
    public Vector3 GetBarrelForwardVector()
    {
        float yawRad = Mathf.DegToRad(_currentYawDeg);
        float pitchRad = Mathf.DegToRad(_currentPitchDownDeg);
        float cosP = MathF.Cos(pitchRad);
        return new Vector3(cosP * MathF.Sin(yawRad), -MathF.Sin(pitchRad), cosP * MathF.Cos(yawRad)).Normalized();
    }

    private (Node2D Holder, Sprite2D Sprite) CreateOrbitingGear(string name)
    {
        var holder = new Node2D
        {
            Name = name,
            ZAsRelative = true,
            ZIndex = 0,
        };
        AddChild(holder);

        var sp = new Sprite2D
        {
            Name = name + "Sprite",
            Texture = _texGear,
            Centered = true,
            Scale = new Vector2(GearDisplayScale, GearDisplayScale),
            Material = _partMat,
        };
        holder.AddChild(sp);
        return (holder, sp);
    }

    private ShaderMaterial CreateShaderMaterial(bool wrapU)
    {
        var mat = new ShaderMaterial
        {
            Shader = _sharedTurretShader,
            ResourceLocalToScene = true,
        };
        mat.SetShaderParameter(ParamWrapU, wrapU ? 1.0f : 0.0f);
        _allMats.Add(mat);
        return mat;
    }

    private static Vector2 ProjectCylinderPoint(float thetaRad, float radius, float height)
    {
        float sx = radius * MathF.Sin(thetaRad);
        float sy = SwivelSeamY - height * CosAlpha + radius * MathF.Cos(thetaRad) * SinAlpha;
        return new Vector2(sx, sy);
    }

    private static Color EvaluateCylinderShade(float thetaRad, float vNorm = 0.5f)
    {
        float sunCos = MathF.Max(0.0f, MathF.Cos(thetaRad - LightAzimuthRad));
        float rimCos = MathF.Max(0.0f, MathF.Cos(thetaRad));
        float domeTopLift = 1.0f + 0.12f * MathF.Exp(-MathF.Pow(vNorm / 0.24f, 2.0f));
        float shade = (0.86f + 0.28f * sunCos) * (0.86f + 0.14f * rimCos) * domeTopLift;
        // Readable blue-slate steel tones harmonized with the parallel train carriages under cathedral sunlight
        float r = Mathf.Clamp(shade * (0.98f + 0.06f * sunCos), 0.62f, 1.24f);
        float g = Mathf.Clamp(shade * (1.02f + 0.03f * sunCos), 0.66f, 1.25f);
        float b = Mathf.Clamp(shade * (1.07f - 0.02f * sunCos), 0.70f, 1.28f);
        return new Color(r, g, b, 1.0f);
    }

    private void BuildMeshIndexBuffers()
    {
        int rowCount = ProfileV.Length; // 6
        int idx = 0;
        for (int s = 0; s < CylStrips; s++)
        {
            for (int r = 0; r < rowCount - 1; r++)
            {
                int v00 = s * rowCount + r;
                int v10 = (s + 1) * rowCount + r;
                int v01 = v00 + 1;
                int v11 = v10 + 1;
                _cylIndices[idx++] = v00;
                _cylIndices[idx++] = v10;
                _cylIndices[idx++] = v01;
                _cylIndices[idx++] = v10;
                _cylIndices[idx++] = v11;
                _cylIndices[idx++] = v01;
            }
        }

        int cIdx = 0;
        for (int s = 0; s < CheekStrips; s++)
        {
            for (int r = 0; r < rowCount - 1; r++)
            {
                int v00 = s * rowCount + r;
                int v10 = (s + 1) * rowCount + r;
                int v01 = v00 + 1;
                int v11 = v10 + 1;
                _cheekIndices[cIdx++] = v00;
                _cheekIndices[cIdx++] = v10;
                _cheekIndices[cIdx++] = v01;
                _cheekIndices[cIdx++] = v10;
                _cheekIndices[cIdx++] = v11;
                _cheekIndices[cIdx++] = v01;
            }
        }
    }

    private void BuildStaticCupolaSilhouetteOutline()
    {
        if (_cupolaOutline == null)
            return;

        // Exact surface-of-revolution outer contour (left profile bottom->top, back top rim, right profile top->bottom, front bottom skirt!)
        var pts = new List<Vector2>(48);
        int rows = ProfileV.Length;

        // Left silhouette edge (theta = -pi/2, bottom -> top)
        for (int r = rows - 1; r >= 0; r--)
            pts.Add(ProjectCylinderPoint(-MathF.PI * 0.5f, ProfileR[r], ProfileH[r]));

        // Rear half of top dome rim (theta = -pi/2 -> -pi -> +pi/2, visible top edge of dome cap)
        for (int i = 1; i < 14; i++)
        {
            float t = -MathF.PI * 0.5f - (i / 14.0f) * MathF.PI;
            pts.Add(ProjectCylinderPoint(t, ProfileR[0] + 1.0f, ProfileH[0]));
        }

        // Right silhouette edge (theta = +pi/2, top -> bottom)
        for (int r = 0; r < rows; r++)
            pts.Add(ProjectCylinderPoint(MathF.PI * 0.5f, ProfileR[r], ProfileH[r]));

        // Front curved bottom brass skirt (theta = +pi/2 -> 0 -> -pi/2)
        for (int i = 1; i < 16; i++)
        {
            float t = MathF.PI * 0.5f - (i / 16.0f) * MathF.PI;
            pts.Add(ProjectCylinderPoint(t, ProfileR[rows - 1], ProfileH[rows - 1]));
        }

        _cupolaOutline.Points = pts.ToArray();
    }

    private void BuildStaticCupolaCylinderMesh()
    {
        if (_cupolaMesh == null)
            return;

        int rows = ProfileV.Length;
        for (int s = 0; s <= CylStrips; s++)
        {
            float frac = s / (float)CylStrips;
            float theta = -MathF.PI * 0.5f + frac * MathF.PI;
            // Base unwrapped U; horizontal turntable yaw scrolls via shader `u_offset = -yawRad / TAU` with ZERO per-frame mesh rebuilds!
            float u = 0.5f + theta / MathF.Tau;
            float sinT = MathF.Sin(theta);
            float cosT = MathF.Cos(theta);

            for (int r = 0; r < rows; r++)
            {
                int vi = s * rows + r;
                float rad = ProfileR[r];
                float h = ProfileH[r];
                _cylVerts[vi] = new Vector2(rad * sinT, SwivelSeamY - h * CosAlpha + rad * cosT * SinAlpha);
                _cylUvs[vi] = new Vector2(u, ProfileV[r]);
                _cylCols[vi] = EvaluateCylinderShade(theta, ProfileV[r]);
            }
        }

        _cupolaMesh.ClearSurfaces();
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _cylVerts;
        arrays[(int)Mesh.ArrayType.TexUV] = _cylUvs;
        arrays[(int)Mesh.ArrayType.Color] = _cylCols;
        arrays[(int)Mesh.ArrayType.Index] = _cylIndices;
        _cupolaMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
    }

    private Godot.Collections.Array EnsureCheekArrays()
    {
        if (_cheekArrays != null)
            return _cheekArrays;
        _cheekArrays = new Godot.Collections.Array();
        _cheekArrays.Resize((int)Mesh.ArrayType.Max);
        _cheekArrays[(int)Mesh.ArrayType.Index] = _cheekIndices;
        return _cheekArrays;
    }

    private void RebuildNearMantletCheekMesh(float yawRad)
    {
        if (_nearCheekMesh == null || _nearCheekMeshNode == null)
            return;
        Godot.Collections.Array cheekArrays = EnsureCheekArrays();

        if (!float.IsNaN(_lastCheekYawRad) && MathF.Abs(yawRad - _lastCheekYawRad) <= 4e-4f)
            return;

        // When aiming sideways or 3/4 (|yaw| > 18° and still on front hemisphere), draw the camera-side
        // brass reinforcement arch rib OVER the barrel breech so the gun physically emerges FROM INSIDE the slot!
        float absYawDeg = MathF.Abs(_currentYawDeg);
        float cosYaw = MathF.Cos(yawRad);
        if (absYawDeg < 18.0f || cosYaw < -0.05f)
        {
            if (_lastCheekVisible)
            {
                _nearCheekMeshNode.Visible = false;
                _lastCheekVisible = false;
            }
            _lastCheekYawRad = yawRad;
            return;
        }

        // Aiming left (yaw < 0): the +phi cheek (+11.5°..+24°) is closer to camera than the slot center!
        // Aiming right (yaw > 0): the -phi cheek (-24°..-11.5°) is closer to camera than the slot center!
        float phiStartDeg = _currentYawDeg < 0.0f ? 11.2f : -24.5f;
        float phiEndDeg = _currentYawDeg < 0.0f ? 24.5f : -11.2f;

        float thetaStart = Mathf.Clamp(WrapRad(yawRad + Mathf.DegToRad(phiStartDeg)), -MathF.PI * 0.495f, MathF.PI * 0.495f);
        float thetaEnd = Mathf.Clamp(WrapRad(yawRad + Mathf.DegToRad(phiEndDeg)), -MathF.PI * 0.495f, MathF.PI * 0.495f);
        if (thetaEnd - thetaStart < 0.03f)
        {
            if (_lastCheekVisible)
            {
                _nearCheekMeshNode.Visible = false;
                _lastCheekVisible = false;
            }
            _lastCheekYawRad = yawRad;
            return;
        }

        int rows = ProfileV.Length;
        for (int s = 0; s <= CheekStrips; s++)
        {
            float frac = s / (float)CheekStrips;
            float theta = Mathf.Lerp(thetaStart, thetaEnd, frac);
            float u = 0.5f + (theta - yawRad) / MathF.Tau;
            float sinT = MathF.Sin(theta);
            float cosT = MathF.Cos(theta);

            for (int r = 0; r < rows; r++)
            {
                int vi = s * rows + r;
                float rad = ProfileR[r] + 0.5f;
                float h = ProfileH[r];
                _cheekVerts[vi] = new Vector2(rad * sinT, SwivelSeamY - h * CosAlpha + rad * cosT * SinAlpha);
                _cheekUvs[vi] = new Vector2(u, ProfileV[r]);
                _cheekCols[vi] = EvaluateCylinderShade(theta, ProfileV[r]);
            }
        }

        _nearCheekMesh.ClearSurfaces();
        cheekArrays[(int)Mesh.ArrayType.Vertex] = _cheekVerts;
        cheekArrays[(int)Mesh.ArrayType.TexUV] = _cheekUvs;
        cheekArrays[(int)Mesh.ArrayType.Color] = _cheekCols;
        _nearCheekMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, cheekArrays);
        if (!_lastCheekVisible)
        {
            _nearCheekMeshNode.Visible = true;
            _lastCheekVisible = true;
        }
        _lastCheekYawRad = yawRad;
    }

    private void UpdateProjectedAnchors(float yawRad, float pitchRad)
    {
        float cosY = MathF.Cos(yawRad);
        float sinY = MathF.Sin(yawRad);
        float cosP = MathF.Cos(pitchRad);
        float sinP = MathF.Sin(pitchRad);

        _cachedTrunnionPos = ProjectCylinderPoint(WrapRad(yawRad), TrunnionRadius, TrunnionHeight);

        float dirX = cosP * sinY;
        float dirYDown = sinP;
        float dirZFront = cosP * cosY;

        Vector2 projVec = new(dirX, dirYDown * CosAlpha + dirZFront * SinAlpha);
        float projLenNorm = projVec.Length();
        if (projLenNorm < 0.08f)
        {
            projVec = new Vector2(sinY >= 0.0f ? 0.02f : -0.02f, 0.12f);
            projLenNorm = projVec.Length();
        }
        Vector2 dir2D = projVec / projLenNorm;
        _cachedBarrelDir2D = dir2D;

        float fullLen = MathF.Max(22.0f, RestBarrelLengthPx * projLenNorm * (1.0f + 0.10f * MathF.Max(0.0f, dirZFront)));
        float recoilShift = _recoilNorm * MaxRecoilPx * projLenNorm;
        float tipDist = MathF.Max(14.0f, fullLen - recoilShift);
        _cachedMuzzlePos = _cachedTrunnionPos + dir2D * tipDist;
        _cachedEjectPos = ProjectCylinderPoint(WrapRad(yawRad + Mathf.DegToRad(EjectAngleOffsetDeg)), EjectRadius, EjectHeight);
    }

    private void ApplyRigTransforms()
    {
        if (!_built)
            return;

        float yawRad = Mathf.DegToRad(_currentYawDeg);
        float visualPitchDeg = _currentPitchDownDeg - _recoilNorm * 2.6f;
        float pitchRad = Mathf.DegToRad(visualPitchDeg);

        if (!Visible)
        {
            UpdateProjectedAnchors(yawRad, pitchRad);
            _rigDirty = true;
            return;
        }

        _rigDirty = false;

        // 1) Scroll cylindrical cupola wrap via shader `u_offset` + update mantlet cheek & synchronized roof cap!
        float uOffset = -yawRad / MathF.Tau;
        if (_wrapMat != null && GodotObject.IsInstanceValid(_wrapMat) &&
            (float.IsNaN(_lastWrapUOffset) || MathF.Abs(uOffset - _lastWrapUOffset) > 1e-6f))
        {
            _lastWrapUOffset = uOffset;
            _wrapMat.SetShaderParameter(ParamUOffset, uOffset);
        }
        RebuildNearMantletCheekMesh(yawRad);

        if (_domeCapSprite != null && GodotObject.IsInstanceValid(_domeCapSprite))
        {
            // Negative yawRad keeps dome cap's +Y front brass arch ribs 100% locked onto cylinder front ribs!
            _domeCapSprite.Rotation = -yawRad;
        }

        // 2) Orbiting foreshortened 2D spoked brass elevation cogwheels on both flanks!
        float gearSpinRad = Mathf.DegToRad(_gearSpinDeg + _recoilNorm * 16.0f);
        UpdateOrbitingGear(_gearRightHolder, _gearRightSprite, WrapRad(yawRad + Mathf.DegToRad(GearAngleOffsetDeg)), gearSpinRad);
        UpdateOrbitingGear(_gearLeftHolder, _gearLeftSprite, WrapRad(yawRad - Mathf.DegToRad(GearAngleOffsetDeg)), -gearSpinRad);

        // 3) Orbiting hand-painted brass ammo drum + cartridge feed belt (smooth front <-> rear Z wrap!)
        UpdateOrbitingDrum(WrapRad(yawRad + Mathf.DegToRad(DrumAngleOffsetDeg)));

        // 4) Articulated 2D perspective-foreshortened perforated brass barrel + opening front muzzle bell!
        UpdateArticulatedBarrel(yawRad, pitchRad);

        // 5) Orbiting hooded optical sight lantern + dynamic alert glow
        UpdateOpticalLampVisuals();

        // 6) Shell ejection port anchor on left flank
        float ejectTheta = WrapRad(yawRad + Mathf.DegToRad(EjectAngleOffsetDeg));
        _cachedEjectPos = ProjectCylinderPoint(ejectTheta, EjectRadius, EjectHeight);

        // 7) Soft painterly radial 2D muzzle flash anchored pixel-exact on projected 2D muzzle tip!
        UpdateMuzzleFlash2D();

        // 8) Keep all direct children at ZIndex = 0 with deterministic sibling draw order.
        SyncChildDrawOrder();
    }

    private void SyncChildDrawOrder()
    {
        int mask = (_drumInFront ? 1 : 0) | (_barrelInFront ? 2 : 0) | (_lampInFront ? 4 : 0);
        if (mask == _appliedDrawOrderMask)
            return;
        _appliedDrawOrderMask = mask;

        int idx = 0;
        PlaceChild(_baseSprite, ref idx);
        if (!_drumInFront)
            PlaceChild(_drumHolder, ref idx);
        if (!_barrelInFront)
            PlaceChild(_barrelRoot, ref idx);
        if (!_lampInFront)
            PlaceChild(_lampHolder, ref idx);
        PlaceChild(_cupolaMeshNode, ref idx);
        PlaceChild(_cupolaOutline, ref idx);
        PlaceChild(_domeCapSquash, ref idx);
        PlaceChild(_gearRightHolder, ref idx);
        PlaceChild(_gearLeftHolder, ref idx);
        if (_drumInFront)
            PlaceChild(_drumHolder, ref idx);
        if (_barrelInFront)
            PlaceChild(_barrelRoot, ref idx);
        PlaceChild(_nearCheekMeshNode, ref idx);
        if (_lampInFront)
            PlaceChild(_lampHolder, ref idx);
        PlaceChild(_muzzleFlash2DGlow, ref idx);
        PlaceChild(_muzzleFlash2DCore, ref idx);
    }

    private void PlaceChild(Node? child, ref int index)
    {
        if (child == null || !GodotObject.IsInstanceValid(child) || child.GetParent() != this)
            return;
        if (child.GetIndex() != index)
            MoveChild(child, index);
        index++;
    }

    private void UpdateOrbitingGear(Node2D? holder, Sprite2D? sprite, float theta, float spinRad)
    {
        if (holder == null || sprite == null || !GodotObject.IsInstanceValid(holder) || !GodotObject.IsInstanceValid(sprite))
            return;

        float cosT = MathF.Cos(theta);
        if (cosT <= 0.04f)
        {
            holder.Visible = false;
            return;
        }

        holder.Visible = true;
        holder.Position = ProjectCylinderPoint(theta, GearRadius, GearHeight);
        // True 2D elliptical perspective foreshortening: child spins inside the cos(theta)-squashed holder!
        holder.Scale = new Vector2(MathF.Max(0.06f, cosT), 1.0f);
        holder.Skew = MathF.Sin(theta) * SinAlpha * 0.42f;
        sprite.Rotation = spinRad;

        Color shade = EvaluateCylinderShade(theta, 0.58f);
        float edgeAlpha = Mathf.SmoothStep(0.04f, 0.16f, cosT);
        sprite.Modulate = new Color(shade.R, shade.G, shade.B, edgeAlpha);
    }

    private void UpdateOrbitingDrum(float theta)
    {
        if (_drumHolder == null || _drumSprite == null || !GodotObject.IsInstanceValid(_drumHolder) || !GodotObject.IsInstanceValid(_drumSprite))
            return;

        float cosT = MathF.Cos(theta);
        float sinT = MathF.Sin(theta);
        // Hide only when deeply hidden dead-center behind the cupola back wall
        if (cosT < -0.58f && MathF.Abs(sinT) < 0.72f)
        {
            _drumHolder.Visible = false;
            _drumInFront = false;
            return;
        }

        _drumHolder.Visible = true;
        // Seamless front <-> back sibling draw-order transition right at the cylinder silhouette rim (cosT = 0)!
        _drumInFront = cosT >= 0.02f;
        _drumHolder.Position = ProjectCylinderPoint(theta, DrumRadius + (cosT < 0.0f ? 6.0f : 0.0f), DrumHeight);

        // Preserve solid brass cylinder thickness (>= 0.28) as drum rolls past the silhouette rim!
        float foreshortenX = 0.28f + 0.72f * MathF.Abs(cosT);
        // Flip cleanly when peeking on the opposite silhouette so cylindrical drum casing curves away from cupola
        float facingSign = sinT < -0.25f && cosT < 0.15f ? -1.0f : 1.0f;
        _drumHolder.Scale = new Vector2(foreshortenX * facingSign, 1.0f);
        _drumHolder.Skew = sinT * SinAlpha * 0.28f;

        Color shade = EvaluateCylinderShade(Mathf.Clamp(theta, -MathF.PI * 0.5f, MathF.PI * 0.5f), 0.58f);
        float rearDim = cosT < 0.0f ? Mathf.Lerp(0.92f, 0.68f, MathF.Min(1.0f, -cosT)) : 1.0f;
        _drumSprite.Modulate = new Color(shade.R * rearDim, shade.G * rearDim, shade.B * rearDim, 1.0f);
    }

    private void UpdateArticulatedBarrel(float yawRad, float pitchRad)
    {
        if (_barrelRoot == null || _barrelSprite == null || !GodotObject.IsInstanceValid(_barrelRoot) || !GodotObject.IsInstanceValid(_barrelSprite))
            return;

        float cosY = MathF.Cos(yawRad);
        float sinY = MathF.Sin(yawRad);
        float cosP = MathF.Cos(pitchRad);
        float sinP = MathF.Sin(pitchRad);

        // Anchor trunnion cleanly inside the front mantlet slot on the cylindrical cupola!
        float trunnionTheta = WrapRad(yawRad);
        _cachedTrunnionPos = ProjectCylinderPoint(trunnionTheta, TrunnionRadius, TrunnionHeight);

        // True 3D aiming unit vector projected into 2D under our exact overhead tilt `CameraTiltDeg`!
        float dirX = cosP * sinY;
        float dirYDown = sinP;
        float dirZFront = cosP * cosY;

        float projX = dirX;
        float projY = dirYDown * CosAlpha + dirZFront * SinAlpha;
        Vector2 projVec = new(projX, projY);
        float projLenNorm = projVec.Length();
        if (projLenNorm < 0.08f)
        {
            projVec = new Vector2(sinY >= 0.0f ? 0.02f : -0.02f, 0.12f);
            projLenNorm = projVec.Length();
        }
        Vector2 dir2D = projVec / projLenNorm;
        _cachedBarrelDir2D = dir2D;

        // Mild perspective proximity swell when barrel swings forward (+Z) toward camera!
        float perspProximity = 1.0f + 0.16f * Mathf.Clamp(dirZFront, -0.35f, 1.0f);
        float fullLen = MathF.Max(22.0f, RestBarrelLengthPx * projLenNorm * (1.0f + 0.10f * MathF.Max(0.0f, dirZFront)));
        float recoilShift = _recoilNorm * MaxRecoilPx * projLenNorm;
        float tipDist = MathF.Max(14.0f, fullLen - recoilShift);
        _cachedMuzzlePos = _cachedTrunnionPos + dir2D * tipDist;

        // Dynamic front/rear sibling draw-order: barrel naturally tucks BEHIND cupola when aiming into rear hemisphere!
        _barrelInFront = cosY >= -0.06f;
        _barrelRoot.Position = _cachedTrunnionPos;

        // Orient side-profile perforated brass barrel along exact screen direction `dir2D`!
        // Source sprite `journey_train_parallel_turret_barrel.png` points LEFT (-X, 228 px from pivot to muzzle),
        // so rotating by `dir2D.Angle() + PI` aligns its muzzle dead onto `+dir2D`!
        float barrelAngle = dir2D.Angle();
        bool pointingRight = dir2D.X > 0.0f;
        float barrelScaleX = MathF.Max(0.18f, fullLen / BarrelTexLengthPx);
        float barrelScaleY = BaseSpriteScale * 0.92f * perspProximity * (pointingRight ? -1.0f : 1.0f);

        // Slide rigid barrel coaxially backward into the armored mantlet breech on recoil (zero double-counting!)
        _barrelSprite.Position = -dir2D * recoilShift;
        _barrelSprite.Rotation = barrelAngle + MathF.PI;
        _barrelSprite.Scale = new Vector2(barrelScaleX, barrelScaleY);

        Color barrelShade = EvaluateCylinderShade(Mathf.Clamp(yawRad, -MathF.PI * 0.5f, MathF.PI * 0.5f), 0.45f);
        float rearBarrelDim = cosY < 0.0f ? 0.80f : 1.0f;
        _barrelSprite.Modulate = new Color(barrelShade.R * rearBarrelDim, barrelShade.G * rearBarrelDim, barrelShade.B * rearBarrelDim, 1.0f);

        // Opening hollow circular dark iron muzzle bell + brass collar when aiming forward toward player (`dirZFront > 0.22`)!
        if (_muzzleFrontSprite != null && GodotObject.IsInstanceValid(_muzzleFrontSprite))
        {
            float frontness = Mathf.SmoothStep(0.22f, 0.86f, dirZFront);
            if (frontness > 0.02f)
            {
                _muzzleFrontSprite.Visible = true;
                _muzzleFrontSprite.Position = dir2D * MathF.Max(10.0f, tipDist - 3.0f);
                _muzzleFrontSprite.Rotation = barrelAngle;
                float bellBaseScale = 0.34f * perspProximity;
                float bellEllipseX = Mathf.Lerp(0.42f, 1.00f, frontness);
                _muzzleFrontSprite.Scale = new Vector2(bellBaseScale * bellEllipseX, bellBaseScale);
                _muzzleFrontSprite.Modulate = new Color(barrelShade.R, barrelShade.G, barrelShade.B, frontness);
            }
            else
            {
                _muzzleFrontSprite.Visible = false;
            }
        }
    }

    private void UpdateOpticalLampVisuals()
    {
        if (_lampHolder == null || !GodotObject.IsInstanceValid(_lampHolder))
            return;

        float yawRad = Mathf.DegToRad(_currentYawDeg);
        float lampTheta = WrapRad(yawRad + Mathf.DegToRad(LampAngleOffsetDeg));
        float cosL = MathF.Cos(lampTheta);
        float sinY = MathF.Sin(yawRad);
        float cosY = MathF.Cos(yawRad);

        _lampHolder.Position = ProjectCylinderPoint(lampTheta, LampRadius, LampHeight);
        _lampInFront = cosL >= -0.15f;
        SyncChildDrawOrder();

        Color lampShade = EvaluateCylinderShade(Mathf.Clamp(lampTheta, -MathF.PI * 0.5f, MathF.PI * 0.5f), 0.05f);
        float frontBlend = Mathf.SmoothStep(0.42f, 0.88f, cosY);

        if (_lampSideSprite != null && GodotObject.IsInstanceValid(_lampSideSprite))
        {
            float sideAlpha = 1.0f - frontBlend;
            _lampSideSprite.Visible = sideAlpha > 0.02f;
            if (_lampSideSprite.Visible)
            {
                float flipX = sinY > 0.0f ? -1.0f : 1.0f;
                float sideSquash = Mathf.Lerp(0.70f, 1.00f, MathF.Abs(sinY));
                _lampSideSprite.Scale = new Vector2(LampDisplayScale * sideSquash * flipX, LampDisplayScale);
                _lampSideSprite.Modulate = new Color(lampShade.R, lampShade.G, lampShade.B, sideAlpha);
            }
        }

        if (_lampFrontSprite != null && GodotObject.IsInstanceValid(_lampFrontSprite))
        {
            _lampFrontSprite.Visible = frontBlend > 0.02f;
            if (_lampFrontSprite.Visible)
            {
                float wScale = Mathf.Lerp(0.76f, 1.00f, frontBlend);
                _lampFrontSprite.Scale = new Vector2(LampDisplayScale * 0.88f * wScale, LampDisplayScale * 0.88f);
                _lampFrontSprite.Modulate = new Color(lampShade.R, lampShade.G, lampShade.B, frontBlend);
            }
        }

        if (_lampGlowSprite != null && GodotObject.IsInstanceValid(_lampGlowSprite))
        {
            float alert = Mathf.Clamp(MathF.Max(_lampAlert, _muzzleFlashNorm * 0.9f), 0.0f, 1.0f);
            float lensVisible = Mathf.SmoothStep(-0.18f, 0.30f, cosY);
            _lampGlowSprite.Visible = lensVisible > 0.02f;
            if (_lampGlowSprite.Visible)
            {
                float lensOffsetX = (1.0f - frontBlend) * (sinY > 0.0f ? 6.0f : -6.0f);
                _lampGlowSprite.Position = new Vector2(lensOffsetX, -2.0f);
                float pulse = 0.88f + 0.12f * MathF.Sin(_timeSec * 14.0f);
                float gs = (0.14f + 0.18f * alert) * pulse;
                _lampGlowSprite.Scale = new Vector2(gs, gs);
                Color glowCol = new Color(1.0f, 0.68f, 0.18f).Lerp(new Color(1.0f, 0.24f, 0.08f), alert);
                _lampGlowSprite.Modulate = new Color(glowCol.R, glowCol.G, glowCol.B, (0.28f + 0.56f * alert) * lensVisible);
            }
        }
    }

    private void UpdateMuzzleFlash2D()
    {
        bool showFlash = _muzzleFlashNorm > 0.02f;
        float flashAngle = _cachedBarrelDir2D.Angle();

        if (_muzzleFlash2DGlow != null && GodotObject.IsInstanceValid(_muzzleFlash2DGlow))
        {
            _muzzleFlash2DGlow.Visible = showFlash;
            if (showFlash)
            {
                float s = 0.56f + 0.58f * _muzzleFlashNorm;
                _muzzleFlash2DGlow.Position = _cachedMuzzlePos + _cachedBarrelDir2D * 10.0f;
                _muzzleFlash2DGlow.Rotation = flashAngle;
                _muzzleFlash2DGlow.Scale = new Vector2(s * 1.18f, s * 0.74f);
                _muzzleFlash2DGlow.Modulate = new Color(1.0f, 0.68f, 0.20f, 0.96f * _muzzleFlashNorm);
            }
        }
        if (_muzzleFlash2DCore != null && GodotObject.IsInstanceValid(_muzzleFlash2DCore))
        {
            _muzzleFlash2DCore.Visible = showFlash;
            if (showFlash)
            {
                float s = 0.14f + 0.16f * _muzzleFlashNorm;
                _muzzleFlash2DCore.Position = _cachedMuzzlePos + _cachedBarrelDir2D * 6.0f;
                _muzzleFlash2DCore.Rotation = flashAngle;
                _muzzleFlash2DCore.Scale = new Vector2(s * 1.35f, s * 0.82f);
                _muzzleFlash2DCore.Modulate = new Color(1.0f, 0.98f, 0.86f, 1.0f * _muzzleFlashNorm);
            }
        }
    }

    private void ApplyShaderUniforms()
    {
        if (!_built)
            return;
        if (!Visible)
        {
            _uniformsDirty = true;
            return;
        }

        _uniformsDirty = false;
        bool updateSun = float.IsNaN(_lastSunOpen) || MathF.Abs(_sunOpen - _lastSunOpen) > 1e-4f;
        bool updateDmg = float.IsNaN(_lastDamageRatio) || MathF.Abs(_damageRatio - _lastDamageRatio) > 1e-4f;
        bool updateHi = float.IsNaN(_lastTargetHighlight) || MathF.Abs(_targetHighlight - _lastTargetHighlight) > 1e-4f;
        bool updateFlash = float.IsNaN(_lastHitFlash) || MathF.Abs(_hitFlash - _lastHitFlash) > 1e-4f;
        if (updateSun || updateDmg || updateHi || updateFlash)
        {
            for (int i = 0; i < _allMats.Count; i++)
            {
                ShaderMaterial mat = _allMats[i];
                if (!GodotObject.IsInstanceValid(mat))
                    continue;
                if (updateSun)
                    mat.SetShaderParameter(ParamSunOpen, _sunOpen);
                if (updateDmg)
                    mat.SetShaderParameter(ParamDamageRatio, _damageRatio);
                if (updateHi)
                    mat.SetShaderParameter(ParamTargetHighlight, _targetHighlight);
                if (updateFlash)
                    mat.SetShaderParameter(ParamHitFlash, _hitFlash);
            }

            _lastSunOpen = _sunOpen;
            _lastDamageRatio = _damageRatio;
            _lastTargetHighlight = _targetHighlight;
            _lastHitFlash = _hitFlash;
        }

        if (_barrelMat != null && GodotObject.IsInstanceValid(_barrelMat))
        {
            if (float.IsNaN(_lastBarrelHeat) || MathF.Abs(_barrelHeat - _lastBarrelHeat) > 1e-4f)
            {
                _lastBarrelHeat = _barrelHeat;
                _barrelMat.SetShaderParameter(ParamBarrelHeat, _barrelHeat);
            }

            if (_barrelHeat > 0.01f &&
                (float.IsNaN(_lastTimeSec) || MathF.Abs(_timeSec - _lastTimeSec) > 1e-4f))
            {
                _lastTimeSec = _timeSec;
                _barrelMat.SetShaderParameter(ParamTimeSec, _timeSec);
            }
        }
    }

    private static void LoadSharedResources()
    {
        EnsureValidResource(ref _sharedTurretShader, Turret2DShaderPath);
        EnsureValidResource(ref _texBase, BaseTexPath);
        EnsureValidResource(ref _texCupolaWrap, CupolaWrapTexPath);
        EnsureValidResource(ref _texDomeCap, DomeCapTexPath);
        EnsureValidResource(ref _texGear, GearTexPath);
        EnsureValidResource(ref _texDrum, DrumTexPath);
        EnsureValidResource(ref _texLampSide, LampSideTexPath);
        EnsureValidResource(ref _texLampFront, LampFrontTexPath);
        EnsureValidResource(ref _texBarrel, BarrelTexPath);
        EnsureValidResource(ref _texMuzzleFront, MuzzleFrontTexPath);
        EnsureValidResource(ref _texLight, "res://images/vfx/light.png");
        EnsureValidResource(ref _texDot, "res://images/vfx/dot.png");
    }

    private static T? EnsureValidResource<T>(ref T? field, string path) where T : Resource
    {
        if (field != null && GodotObject.IsInstanceValid(field))
            return field;

        field = LoadIfExists<T>(path);
        return field;
    }

    private static T? LoadIfExists<T>(string path) where T : Resource
    {
        if (string.IsNullOrWhiteSpace(path) || !ResourceLoader.Exists(path))
            return null;

        T? loaded = ResourceLoader.Load<T>(path, cacheMode: ResourceLoader.CacheMode.Reuse);
        if (loaded != null && GodotObject.IsInstanceValid(loaded))
            return loaded;

        loaded = ResourceLoader.Load<T>(path, cacheMode: ResourceLoader.CacheMode.Ignore);
        return loaded != null && GodotObject.IsInstanceValid(loaded) ? loaded : null;
    }

    private static float WrapRad(float rad)
    {
        float w = (rad + MathF.PI) % MathF.Tau;
        if (w < 0.0f)
            w += MathF.Tau;
        return w - MathF.PI;
    }

    public static float WrapAngleDeg(float deg)
    {
        float w = (deg + 180.0f) % 360.0f;
        if (w < 0.0f)
            w += 360.0f;
        return w - 180.0f;
    }

    public static float ShortestAngleDeltaDeg(float fromDeg, float toDeg) =>
        WrapAngleDeg(toDeg - fromDeg);
}
