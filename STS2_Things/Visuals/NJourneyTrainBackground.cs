using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Features.JourneyProps;

namespace STS2_Things.Visuals;

/// <summary>
/// Act 3 "Journey" Vintage Coastal Train (老式列车) combat background controller.
/// Supports:
/// - Two structural carriage presets:
///   * <see cref="TrainDamagePreset.Intact"/> (完好老式列车: arched mahogany windows, brass sconces &amp; velvet curtains)
///   * <see cref="TrainDamagePreset.Ruined"/> (严重破坏老式列车: only small shattered wall remnants on far left &amp; right, wide-open center vista)
/// - Default outdoor animated backdrop: Sparkling Sunlit Blue Sea (波光粼粼的蓝海) scrolling smoothly past
///   at a comfortable scenic railway pace (not too fast) with multi-layer perspective waves, drifting painted clouds,
///   distant coastal silhouettes, passing vintage telegraph poles/catenary wires, and synced moving sunlight shadows!
/// - Runtime preset switching (<see cref="SetPreset"/>), configurable <see cref="ScrollSpeed"/>, subtle railway
///   carriage micro-sway, brass lamp glow flicker, coastal dust/sea-breeze particles, and actor floor-shadow/lighting grounding.
/// </summary>
[GlobalClass]
public partial class NJourneyTrainBackground : NThingsCombatBackground
{
    public enum TrainDamagePreset
    {
        Intact = 0,
        Ruined = 1,
        LocomotiveCab = 2,
        OpenDeck = 3,
    }

    public enum TrainBackdropTheme
    {
        SparklingBlueSea = 0,
        SnowyConiferForest = 1,
        ParallelForestTrain = 2,
    }

    public enum ParallelTrainMotionState
    {
        Matching = 0,
        Accelerating = 1,
        Decelerating = 2,
    }

    public enum ParallelTrainCarKind
    {
        ObservationCaboose = 0,
        GrandPassenger = 1,
        RelicFlatbed = 2,
        DiningSalon = 3,
        Locomotive = 4,
    }

    public const float SegmentNominalWidth = 2764.8f;
    public const float SegmentNominalHeight = 1296.0f;

    public const float ParallelCarWidth = 1360.0f;
    public const float ParallelCarHeight = 595.0f;
    public const float ParallelCarPitch = 1030.0f;
    public const float ParallelRailTopY = 73.9f; // Exact UV.y = 0.557 in 1296px room coords (close adjacent track!)
    public const float ParallelCarWheelUvY = 0.90f;
    public const float ParallelCarBayFloorUvY = 0.712f; // Open side-door container interior walkable wood floor (room Y ≈ -38.0, UV.y ≈ 0.471)
    public const float ParallelCarRoofDeckUvY = 0.146f; // Flat steel walkable rooftop deck surface (room Y ≈ -374.7, UV.y ≈ 0.211, >21% headroom above!)

    private static readonly ParallelTrainCarKind[] ParallelConsist =
    [
        ParallelTrainCarKind.ObservationCaboose, // 0: Rear wrought-iron balcony & ruby tail lanterns (leftmost)
        ParallelTrainCarKind.GrandPassenger,     // 1: Vintage mahogany carriage matching player's own car
        ParallelTrainCarKind.RelicFlatbed,       // 2: Low open flatbed hauling chained Spire bronze astrolabe
        ParallelTrainCarKind.DiningSalon,        // 3: Vaulted glass-dome dining salon with golden chandeliers
        ParallelTrainCarKind.GrandPassenger,     // 4: Second vintage mahogany passenger carriage
        ParallelTrainCarKind.Locomotive,         // 5: Heavy brass-banded steam locomotive heading RIGHT (+X)
    ];

    private static readonly int[] ParallelChoreographyTargets = [1, 3, 5, 2, 0, 4];

    /// <summary>
    /// Base horizontal world travel rate (UV/sec at ScrollSpeed = 1.0).
    /// Calibrated to a relaxed, rhythmic scenic coastal express pace (~2.6s per passing telegraph pole).
    /// </summary>
    public const float BaseTravelUnitsPerSecond = 0.28f;

    /// <summary>
    /// Pole period in travel_offset units (pole_spacing / 0.85 = 0.62 / 0.85 = 0.7294118f).
    /// Advancing travel_offset by an integer multiple of this period produces a seamless trackside pole loop.
    /// </summary>
    public const float PoleLoopTravelPeriod = 0.62f / 0.85f;

    private const string IntactInteriorPath = "res://images/rooms/journey_train/journey_train_intact_interior.png";
    private const string IntactWindowMaskPath = "res://images/rooms/journey_train/journey_train_intact_window_mask.png";
    private const string IntactFgPath = "res://images/rooms/journey_train/journey_train_intact_fg.png";

    private const string RuinedInteriorPath = "res://images/rooms/journey_train/journey_train_ruined_interior.png";
    private const string RuinedWindowMaskPath = "res://images/rooms/journey_train/journey_train_ruined_window_mask.png";
    private const string RuinedFgPath = "res://images/rooms/journey_train/journey_train_ruined_fg.png";

    private const string LocomotiveInteriorPath = "res://images/rooms/journey_train/journey_train_locomotive_interior.png";
    private const string LocomotiveWindowMaskPath = "res://images/rooms/journey_train/journey_train_locomotive_window_mask.png";
    private const string LocomotiveFgPath = "res://images/rooms/journey_train/journey_train_locomotive_fg.png";

    private const string OpenDeckInteriorPath = "res://images/rooms/journey_train/journey_train_open_deck_interior.png";
    private const string OpenDeckWindowMaskPath = "res://images/rooms/journey_train/journey_train_open_deck_window_mask.png";
    private const string OpenDeckFgPath = "res://images/rooms/journey_train/journey_train_ruined_fg.png";

    private const string SoftLightTexPath = "res://images/vfx/light.png";
    private const string SoftDotTexPath = "res://images/vfx/dot.png";

    private const string OceanBackdropShaderPath = "res://shaders/backgrounds/train_ocean_backdrop.gdshader";
    private const string CoastalHorizonPath = "res://images/rooms/journey_train/journey_train_coastal_horizon.png";
    private const string CoastalMidPath = "res://images/rooms/journey_train/journey_train_coastal_mid.png";
    private const string CoastalNearPath = "res://images/rooms/journey_train/journey_train_coastal_near.png";
    private const string SnowForestBackdropShaderPath = "res://shaders/backgrounds/train_snowy_forest_backdrop.gdshader";
    private const string SnowForestEpicVistaPath = "res://images/rooms/journey_train/journey_train_snow_forest_epic_vista.png";
    private const string SnowForestFarPath = "res://images/rooms/journey_train/journey_train_snow_forest_far.png";
    private const string SnowForestMidPath = "res://images/rooms/journey_train/journey_train_snow_forest_mid.png";
    private const string SnowForestStoneArchPath = "res://images/rooms/journey_train/journey_train_snow_forest_stone_arch.png";
    private const string SnowForestNearPath = "res://images/rooms/journey_train/journey_train_snow_forest_near.png";

    private const string ParallelForestBackdropShaderPath = "res://shaders/backgrounds/train_parallel_forest_backdrop.gdshader";
    private const string ParallelCarLightingShaderPath = "res://shaders/backgrounds/train_parallel_car_lighting.gdshader";
    private const string ParallelForestEpicPath = "res://images/rooms/journey_train/journey_train_parallel_forest_epic.png";
    private const string ParallelForestMidPath = "res://images/rooms/journey_train/journey_train_parallel_forest_mid.png";
    private const string ParallelForestNearPath = "res://images/rooms/journey_train/journey_train_parallel_forest_near.png";
    private const string ParallelCarLocomotivePath = "res://images/rooms/journey_train/journey_train_parallel_car_locomotive.png";
    private const string ParallelCarPassengerPath = "res://images/rooms/journey_train/journey_train_parallel_car_passenger.png";
    private const string ParallelCarDiningPath = "res://images/rooms/journey_train/journey_train_parallel_car_dining.png";
    private const string ParallelCarFlatbedPath = "res://images/rooms/journey_train/journey_train_parallel_car_flatbed.png";
    private const string ParallelCarCaboosePath = "res://images/rooms/journey_train/journey_train_parallel_car_caboose.png";

    private const string ActorLightShaderPath = "res://shaders/backgrounds/journey_actor_lighting.gdshader";
    private const string ActorShadowShaderPath = "res://shaders/backgrounds/journey_actor_shadow.gdshader";

    private const string ActorShadowNodeName = "ThingsTrainActorShadow";

    private static readonly Vector2[] IntactLampPositions =
    [
        new(-923.2f, -388.8f),
        new(-460.9f, -388.8f),
        new(-1.1f, -388.8f),
        new(459.8f, -388.8f),
        new(919.6f, -388.8f),
    ];

    private static readonly Vector2[] RuinedLampPositions =
    [
        new(-785.8f, -342.9f),
    ];

    private static readonly Vector2[] LocomotiveLampPositions =
    [
        new(-1107.0f, -243.0f),
        new(-656.1f, -243.0f),
        new(-205.2f, -243.0f),
        new(245.7f, -243.0f),
    ];

    private static readonly Vector2[] OpenDeckLampPositions = [];

    [Export]
    public TrainDamagePreset InitialPreset { get; set; } = TrainDamagePreset.Intact;

    [Export]
    public TrainBackdropTheme InitialTheme { get; set; } = TrainBackdropTheme.SparklingBlueSea;

    [Export(PropertyHint.Range, "0.0,3.0,0.05")]
    public float ScrollSpeed { get; set; } = 1.0f;

    [Export]
    public float MotionDirection { get; set; } = 1.0f;

    [Export]
    public bool EnableCarriageSway { get; set; } = true;

    [Export]
    public bool EnableActorLightIntegration { get; set; } = true;

    [Export]
    public bool ParallelAutoChoreography { get; set; } = true;

    private Control? _layer00;
    private Control? _foreground;
    private Control? _bgRoot;
    private Control? _fgRoot;

    private ColorRect? _oceanBackdrop;
    private ShaderMaterial? _oceanMat;

    private Control? _carriageMotionRoot;
    private TextureRect? _interiorPlate;
    private ShaderMaterial? _interiorMat;
    private NJourneyPropLayer? _propLayer;

    private ColorRect? _tyndallBack;
    private ShaderMaterial? _tyndallBackMat;

    private ColorRect? _tyndallFront;
    private ShaderMaterial? _tyndallFrontMat;

    private TextureRect? _bottomShadowLip;
    private CpuParticles2D? _dustMotesBack;
    private CpuParticles2D? _dustMotesFront;

    private readonly List<Sprite2D> _lampGlows = new();
    private readonly List<float> _lampBaseAlphas = new();
    private readonly List<Color> _lampBaseColors = new();
    private Sprite2D? _fireboxGlow;
    private Sprite2D? _fireboxFloorGlow;
    private CpuParticles2D? _cabSteamEmbers;
    private CpuParticles2D? _cabValveSteam;

    private Shader? _oceanBackdropShader;
    private Texture2D? _coastalHorizonTex;
    private Texture2D? _coastalMidTex;
    private Texture2D? _coastalNearTex;
    private Shader? _snowForestBackdropShader;
    private Texture2D? _snowForestEpicVistaTex;
    private Texture2D? _snowForestFarTex;
    private Texture2D? _snowForestMidTex;
    private Texture2D? _snowForestStoneArchTex;
    private Texture2D? _snowForestNearTex;

    private Shader? _parallelForestBackdropShader;
    private Shader? _parallelCarLightingShader;
    private Texture2D? _parallelForestEpicTex;
    private Texture2D? _parallelForestMidTex;
    private Texture2D? _parallelForestNearTex;
    private Texture2D? _parallelCarLocomotiveTex;
    private Texture2D? _parallelCarPassengerTex;
    private Texture2D? _parallelCarDiningTex;
    private Texture2D? _parallelCarFlatbedTex;
    private Texture2D? _parallelCarCabooseTex;

    private Control? _parallelTrainTrackRoot;
    private ColorRect? _parallelRailShadow;
    private readonly List<TextureRect> _parallelCarNodes = new();
    private readonly List<ShaderMaterial> _parallelCarMats = new();
    private readonly List<Control> _parallelCouplerNodes = new();
    private Sprite2D? _parallelLocoHeadlamp;
    private CpuParticles2D? _parallelLocoSteam;
    private CpuParticles2D? _parallelLocoEmbers;
    private CpuParticles2D? _parallelBrakeSparksLeft;
    private CpuParticles2D? _parallelBrakeSparksRight;
    private CpuParticles2D? _parallelBrakeMistLeft;
    private CpuParticles2D? _parallelBrakeMistRight;
    private readonly List<Sprite2D> _parallelBrakeGlows = new();

    private ParallelTrainMotionState _parallelState = ParallelTrainMotionState.Matching;
    private ParallelTrainMotionState? _deterministicParallelState;
    private float? _deterministicParallelCarPos;
    private float? _deterministicParallelEffectIntensity;
    private float _parallelCarPos = 1.0f; // Starts aligned with GrandPassenger (index 1)
    private float _parallelRelCarVel;     // +cars/sec => train falls left (Decelerating); -cars/sec => train pulls right (Accelerating)
    private int? _parallelTargetCarIndex = 1;
    private bool _parallelHoldExplicitState;
    private float _parallelAccelFx;
    private float _parallelBrakeFx;
    private int _parallelChoreoStep;
    private float _parallelChoreoHoldTimer = 4.5f;

    private Shader? _actorLightShader;
    private Shader? _actorShadowShader;
    private Texture2D? _activeWindowMask;
    private readonly List<LitActorBinding> _litActors = new();

    private TrainDamagePreset _currentPreset;
    private TrainBackdropTheme _currentTheme;
    private bool _presetExplicitlySet;
    private bool _themeExplicitlySet;
    private float _elapsedSec;
    private float _travelOffset;
    private float _coastalVoyageOffset;
    private float? _deterministicTimeSec;
    private float? _deterministicTravelOffset;

    private const float CoastalVoyageTotalTravel = 179.6f;
    private static readonly float[] CoastalVoyageSlotStarts =
    [
        0.0f, 15.4f, 35.6f, 48.0f, 63.4f, 83.6f, 96.0f, 111.4f, 131.6f, 144.0f, 159.4f,
    ];
    private float _actorRefreshCooldown;
    private bool _layersBound;

    private int _activeSpeedGear = -1;
    private float? _targetScrollSpeed;
    private float _alarmFlashTimer;
    private float _alarmFlashDuration = 1.0f;
    private float _brakeLurchTimer;
    private float _brakeLurchDuration = 1.0f;
    private float _deterministicAlarmStrength = -1.0f;
    private float _deterministicBrakeLurch = 0.0f;

    public TrainDamagePreset CurrentPreset => _currentPreset;
    public TrainBackdropTheme CurrentTheme => _currentTheme;
    public float CurrentTravelOffset => _deterministicTravelOffset ?? _travelOffset;
    public int LitActorCount => _litActors.Count;
    public NJourneyPropLayer? PropLayer => _propLayer;
    public int ActiveSpeedGear => _activeSpeedGear;
    public ParallelTrainMotionState CurrentParallelState => _deterministicParallelState ?? _parallelState;
    public float CurrentParallelCarPosition => _deterministicParallelCarPos ?? _parallelCarPos;
    public int CurrentAlignedCarIndex => Math.Clamp((int)MathF.Round(CurrentParallelCarPosition), 0, ParallelConsist.Length - 1);
    public ParallelTrainCarKind CurrentAlignedCarKind => ParallelConsist[CurrentAlignedCarIndex];
    public int ParallelCarCount => ParallelConsist.Length;

    public static float SpeedMultiplierForGear(int gear) => Math.Clamp(gear, 0, 5) switch
    {
        0 => 0.32f,
        1 => 0.90f,
        2 => 1.45f,
        3 => 2.10f,
        4 => 2.85f,
        _ => 3.60f,
    };

    public static NJourneyTrainBackground? FindActiveBackground(Node? searchRoot = null)
    {
        if (searchRoot != null && GodotObject.IsInstanceValid(searchRoot))
        {
            if (searchRoot is NJourneyTrainBackground direct)
                return direct;
            if (FindTrainBgRecursive(searchRoot) is { } foundInHint)
                return foundInHint;
        }

        if (NCombatRoom.Instance is { } room && GodotObject.IsInstanceValid(room))
        {
            if (FindTrainBgRecursive(room) is { } foundInRoom)
                return foundInRoom;
        }

        return null;
    }

    private static NJourneyTrainBackground? FindTrainBgRecursive(Node node)
    {
        if (node is NJourneyTrainBackground trainBg && GodotObject.IsInstanceValid(trainBg))
            return trainBg;

        int childCount = node.GetChildCount();
        for (int i = 0; i < childCount; i++)
        {
            if (FindTrainBgRecursive(node.GetChild(i)) is { } found)
                return found;
        }

        return null;
    }

    private sealed class LitActorBinding
    {
        public required NCreature Creature;
        public required NCreatureVisuals Visuals;
        public MegaSprite? SpineBody;
        public Material? OriginalNormalMaterial;
        public ShaderMaterial? BodyMat;
        public required ColorRect ShadowRect;
        public required ShaderMaterial ShadowMat;
        public bool UsesShader;
    }

    public override void _Ready()
    {
        base._Ready();
        _currentPreset = InitialPreset;
        _currentTheme = InitialTheme;
        _coastalVoyageOffset = PickDeterministicCoastalVoyageOffset();
        _layer00 = GetNodeOrNull<Control>("Layer_00");
        _foreground = GetNodeOrNull<Control>("Foreground");
        _actorLightShader = ResourceLoader.Load<Shader>(ActorLightShaderPath);
        _actorShadowShader = ResourceLoader.Load<Shader>(ActorShadowShaderPath);

        TryBindLayers();
        CallDeferred(nameof(DeferredPostMountInit));
    }

    /// <summary>
    /// Deterministically picks a starting slot in the 11-wonder rare coastal voyage based on RunSeed + Floor
    /// (synchronized across multiplayer peers), beginning in a brief calm open-ocean lead-in before that room's
    /// lone eerie Spire wonder glides in from the right.
    /// </summary>
    private static float PickDeterministicCoastalVoyageOffset()
    {
        try
        {
            IRunState? state = RunManager.Instance?.DebugOnlyGetState();
            if (state != null)
            {
                ulong seed = (ulong)(uint)state.Rng.Seed + (ulong)state.TotalFloor * 2654435761UL;
                int slotIdx = (int)(seed % (ulong)CoastalVoyageSlotStarts.Length);
                // Lead in ~0.8 travel units (~3s + off-screen margin ~7-10s) of calm open sea before the lone wonder appears
                float raw = CoastalVoyageSlotStarts[slotIdx] - 0.8f;
                return raw < 0.0f ? raw + CoastalVoyageTotalTravel : raw;
            }
        }
        catch (InvalidOperationException)
        {
            // Standalone preview scenes without an active RunManager fall back cleanly below.
        }
        catch (NullReferenceException)
        {
            // Standalone preview scenes without an active RunManager fall back cleanly below.
        }

        return 0.0f;
    }

    public override void _ExitTree()
    {
        CleanupArmedParallelTrainSession();
        ClearSpeedAndBrakeOverrides();
        RestoreAndCleanupActorBindings();
        base._ExitTree();
    }

    private void DeferredPostMountInit()
    {
        if (!IsInsideTree())
            return;
        TryBindLayers();
        ApplyPresetVisuals();
        RefreshActorBindings();
        ApplyFrameUniforms();
    }

    /// <summary>
    /// Switches between the Intact vintage carriage and the Severely Ruined (far-left/right wall remnants only) carriage.
    /// Can be called before or during combat!
    /// </summary>
    public void SetPreset(TrainDamagePreset preset)
    {
        _currentPreset = preset;
        InitialPreset = preset;
        _presetExplicitlySet = true;
        if (!_layersBound)
            TryBindLayers();
        ApplyPresetVisuals();
        ApplyFrameUniforms();
    }

    /// <summary>
    /// Switches the outdoor scenic railway backdrop theme (e.g. SparklingBlueSea vs SnowyConiferForest)
    /// and synchronizes carriage lighting, volumetric Tyndall shafts, destructible props, and particles live!
    /// </summary>
    public void SetTheme(TrainBackdropTheme theme)
    {
        _currentTheme = theme;
        InitialTheme = theme;
        _themeExplicitlySet = true;
        if (!_layersBound)
            TryBindLayers();
        ApplyPresetVisuals();
        ApplyFrameUniforms();
    }

    /// <summary>
    /// Adjusts outdoor passing scenery speed multiplier (1.0 = default relaxed coastal express; 0.0 = halted).
    /// </summary>
    public void SetScrollSpeed(float speed)
    {
        ScrollSpeed = Mathf.Max(0.0f, speed);
    }

    /// <summary>
    /// Sets horizontal passing direction (+1.0 = scenery passes right-to-left; -1.0 = left-to-right).
    /// </summary>
    public void SetMotionDirection(float direction)
    {
        MotionDirection = direction >= 0.0f ? 1.0f : -1.0f;
        ApplyFrameUniforms();
    }

    /// <summary>
    /// Enables or disables the subtle railway carriage micro-sway &amp; rail-joint pulse.
    /// </summary>
    public void SetCarriageSwayEnabled(bool enabled)
    {
        EnableCarriageSway = enabled;
        ApplyFrameUniforms();
    }

    /// <summary>
    /// Couples the moving coastal train scenery, rail-joint cadence, and brass wall sconces to
    /// <c>ThingsBrakeFiend</c>'s 0–5 speedometer gear.
    /// </summary>
    public void SetTrainSpeedGear(int gear, bool immediate = false)
    {
        _activeSpeedGear = Math.Clamp(gear, 0, 5);
        float target = SpeedMultiplierForGear(_activeSpeedGear);
        _targetScrollSpeed = target;
        if (immediate)
            ScrollSpeed = target;
        if (_layersBound)
            ApplyFrameUniforms();
    }

    /// <summary>
    /// Fires a brief crimson cabin warning pulse &amp; lateral track jolt when Speed crosses Gear 5 (Redline).
    /// </summary>
    public void TriggerRedlineWarningFx()
    {
        _alarmFlashDuration = 0.90f;
        _alarmFlashTimer = _alarmFlashDuration;
        _brakeLurchDuration = 0.50f;
        _brakeLurchTimer = _brakeLurchDuration;
        if (_layersBound)
            ApplyFrameUniforms();
    }

    /// <summary>
    /// Slams the carriage into an emergency brake halt: cuts outdoor scroll speed to a screeching crawl,
    /// jolts the cabin forward, and flashes crimson emergency alarm lights across the mahogany walls.
    /// </summary>
    public void TriggerEmergencyBrakeFx(bool immediate = false)
    {
        _activeSpeedGear = 0;
        _targetScrollSpeed = SpeedMultiplierForGear(0);
        ScrollSpeed = 0.06f;
        _alarmFlashDuration = 1.55f;
        _alarmFlashTimer = _alarmFlashDuration;
        _brakeLurchDuration = 1.15f;
        _brakeLurchTimer = _brakeLurchDuration;
        if (immediate)
        {
            _deterministicAlarmStrength = 0.95f;
            _deterministicBrakeLurch = 1.0f;
        }
        if (_layersBound)
            ApplyFrameUniforms();
    }

    /// <summary>
    /// Sets deterministic red-alarm &amp; braking lurch overrides for preview frame capture (pass negative alarm to resume live timers).
    /// </summary>
    public void SetDeterministicBrakeFx(float alarmStrength, float brakeLurch = 0.0f)
    {
        _deterministicAlarmStrength = alarmStrength;
        _deterministicBrakeLurch = brakeLurch;
        if (_layersBound)
            ApplyFrameUniforms();
    }

    /// <summary>
    /// Clears all speed-gear &amp; emergency brake overrides, restoring standard scenic coastal express pace and warm brass lamps.
    /// </summary>
    public void ClearSpeedAndBrakeOverrides()
    {
        _activeSpeedGear = -1;
        _targetScrollSpeed = null;
        _alarmFlashTimer = 0.0f;
        _brakeLurchTimer = 0.0f;
        _deterministicAlarmStrength = -1.0f;
        _deterministicBrakeLurch = 0.0f;
        if (_cabValveSteam != null && GodotObject.IsInstanceValid(_cabValveSteam))
            _cabValveSteam.Emitting = false;
    }

    /// <summary>
    /// Commands the parallel vintage train's motion state:
    /// <see cref="ParallelTrainMotionState.Matching"/> (parallel cruise beside current car),
    /// <see cref="ParallelTrainMotionState.Accelerating"/> (surges ahead right, pulling rear cars across windows), or
    /// <see cref="ParallelTrainMotionState.Decelerating"/> (brakes with bogie sparks, falling back toward front cars).
    /// </summary>
    public void SetParallelTrainState(ParallelTrainMotionState state, bool immediate = false)
    {
        _parallelState = state;
        _parallelHoldExplicitState = state != ParallelTrainMotionState.Matching;
        if (state == ParallelTrainMotionState.Matching)
        {
            _parallelTargetCarIndex = Math.Clamp((int)MathF.Round(_parallelCarPos), 0, ParallelConsist.Length - 1);
            if (immediate)
            {
                _parallelRelCarVel = 0.0f;
                _parallelAccelFx = 0.0f;
                _parallelBrakeFx = 0.0f;
            }
        }
        else if (state == ParallelTrainMotionState.Accelerating)
        {
            _parallelTargetCarIndex = 0;
            if (immediate)
            {
                _parallelRelCarVel = -0.68f;
                _parallelAccelFx = 1.0f;
                _parallelBrakeFx = 0.0f;
            }
        }
        else
        {
            _parallelTargetCarIndex = ParallelConsist.Length - 1;
            if (immediate)
            {
                _parallelRelCarVel = 0.68f;
                _parallelAccelFx = 0.0f;
                _parallelBrakeFx = 1.0f;
            }
        }

        if (_layersBound)
            ApplyFrameUniforms();
    }

    /// <summary>
    /// Commands the parallel train to accelerate or brake smoothly until carriage <paramref name="carIndex"/>
    /// aligns directly beside the player's windows, then settles into <see cref="ParallelTrainMotionState.Matching"/>.
    /// </summary>
    public void SetParallelTargetCar(int carIndex, bool snapImmediate = false)
    {
        int clamped = Math.Clamp(carIndex, 0, ParallelConsist.Length - 1);
        _parallelTargetCarIndex = clamped;
        _parallelHoldExplicitState = false;
        if (snapImmediate)
        {
            _parallelCarPos = clamped;
            _parallelRelCarVel = 0.0f;
            _parallelState = ParallelTrainMotionState.Matching;
            _parallelAccelFx = 0.0f;
            _parallelBrakeFx = 0.0f;
        }
        else if (clamped < _parallelCarPos - 0.05f)
        {
            _parallelState = ParallelTrainMotionState.Accelerating;
        }
        else if (clamped > _parallelCarPos + 0.05f)
        {
            _parallelState = ParallelTrainMotionState.Decelerating;
        }
        else
        {
            _parallelState = ParallelTrainMotionState.Matching;
        }

        if (_layersBound)
            ApplyFrameUniforms();
    }

    /// <summary>
    /// Commands the parallel train to align with the closest carriage matching <paramref name="kind"/>
    /// (Caboose, GrandPassenger, RelicFlatbed, DiningSalon, or Locomotive).
    /// </summary>
    public void SetParallelTargetCar(ParallelTrainCarKind kind, bool snapImmediate = false)
    {
        int bestIndex = 1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < ParallelConsist.Length; i++)
        {
            if (ParallelConsist[i] != kind)
                continue;
            float d = MathF.Abs(i - _parallelCarPos);
            if (d < bestDist)
            {
                bestDist = d;
                bestIndex = i;
            }
        }
        SetParallelTargetCar(bestIndex, snapImmediate);
    }

    /// <summary>
    /// Enables or disables automatic live combat choreography cycling through Matching, Accelerating,
    /// and Decelerating across all 6 parallel carriages.
    /// </summary>
    public void SetParallelAutoChoreography(bool enabled)
    {
        ParallelAutoChoreography = enabled;
    }

    /// <summary>
    /// Locks parallel train state, continuous carriage alignment index (0.0..5.0), and throttle/brake FX intensity
    /// for deterministic previews &amp; probes. Pass nulls to resume live simulation.
    /// </summary>
    public void SetDeterministicParallelState(
        ParallelTrainMotionState? state,
        float? carPositionIndex = null,
        float? effectIntensity = null)
    {
        bool stateChanged = state != _deterministicParallelState;
        _deterministicParallelState = state;
        _deterministicParallelCarPos = carPositionIndex.HasValue
            ? Mathf.Clamp(carPositionIndex.Value, -0.35f, ParallelConsist.Length - 1 + 0.35f)
            : null;
        _deterministicParallelEffectIntensity = effectIntensity.HasValue
            ? Mathf.Clamp(effectIntensity.Value, 0.0f, 1.0f)
            : null;
        if (!_layersBound)
            TryBindLayers();
        ApplyFrameUniforms();

        // Prime particle streams immediately ONLY on state transitions so static captures look vivid
        // while consecutive animation frames let steam/embers/sparks travel smoothly!
        if (stateChanged && state == ParallelTrainMotionState.Accelerating)
        {
            if (_parallelLocoSteam != null && GodotObject.IsInstanceValid(_parallelLocoSteam))
                _parallelLocoSteam.Restart();
            if (_parallelLocoEmbers != null && GodotObject.IsInstanceValid(_parallelLocoEmbers))
                _parallelLocoEmbers.Restart();
        }
        else if (stateChanged && state == ParallelTrainMotionState.Decelerating)
        {
            if (_parallelBrakeSparksLeft != null && GodotObject.IsInstanceValid(_parallelBrakeSparksLeft))
                _parallelBrakeSparksLeft.Restart();
            if (_parallelBrakeSparksRight != null && GodotObject.IsInstanceValid(_parallelBrakeSparksRight))
                _parallelBrakeSparksRight.Restart();
            if (_parallelBrakeMistLeft != null && GodotObject.IsInstanceValid(_parallelBrakeMistLeft))
                _parallelBrakeMistLeft.Restart();
            if (_parallelBrakeMistRight != null && GodotObject.IsInstanceValid(_parallelBrakeMistRight))
                _parallelBrakeMistRight.Restart();
        }
    }

    /// <summary>
    /// Returns the live room-space anchor directly on the flat walkable interior floor inside
    /// parallel container carriage <paramref name="carIndex"/> (<paramref name="normalizedX"/> in [0..1]
    /// spans the open side-door interior bay from left to right). Moves automatically with the opposite train!
    /// </summary>
    public Vector2 GetParallelCarBaySlotRoomPos(int carIndex, float normalizedX = 0.5f)
    {
        int clamped = Math.Clamp(carIndex, 0, ParallelConsist.Length - 1);
        float t = Mathf.Clamp(normalizedX, 0.0f, 1.0f);
        float bayUvX = ParallelConsist[clamped] switch
        {
            ParallelTrainCarKind.ObservationCaboose => Mathf.Lerp(0.41f, 0.69f, t),
            ParallelTrainCarKind.Locomotive => Mathf.Lerp(0.14f, 0.28f, t), // Open engineer cab floor
            ParallelTrainCarKind.RelicFlatbed => Mathf.Lerp(0.24f, 0.78f, t),
            _ => Mathf.Lerp(0.28f, 0.72f, t),
        };
        if (clamped < _parallelCarNodes.Count && GodotObject.IsInstanceValid(_parallelCarNodes[clamped]))
        {
            Vector2 p = _parallelCarNodes[clamped].Position;
            return new Vector2(p.X + ParallelCarWidth * bayUvX, p.Y + ParallelCarHeight * ParallelCarBayFloorUvY);
        }
        float centerX = (clamped - CurrentParallelCarPosition) * ParallelCarPitch;
        float topY = ParallelRailTopY - ParallelCarHeight * ParallelCarWheelUvY;
        return new Vector2(centerX + (bayUvX - 0.5f) * ParallelCarWidth, topY + ParallelCarHeight * ParallelCarBayFloorUvY);
    }

    /// <summary>
    /// Returns the live room-space anchor right on top of parallel container carriage
    /// <paramref name="carIndex"/>'s dead-flat walkable steel rooftop deck (with ~21% open forest headroom above!).
    /// </summary>
    public Vector2 GetParallelCarRoofSlotRoomPos(int carIndex, float normalizedX = 0.5f)
    {
        int clamped = Math.Clamp(carIndex, 0, ParallelConsist.Length - 1);
        float t = Mathf.Clamp(normalizedX, 0.0f, 1.0f);
        float roofUvX = Mathf.Lerp(0.20f, 0.80f, t);
        float roofUvY = ParallelConsist[clamped] == ParallelTrainCarKind.ObservationCaboose
            ? 0.116f
            : ParallelCarRoofDeckUvY;
        if (clamped < _parallelCarNodes.Count && GodotObject.IsInstanceValid(_parallelCarNodes[clamped]))
        {
            Vector2 p = _parallelCarNodes[clamped].Position;
            return new Vector2(p.X + ParallelCarWidth * roofUvX, p.Y + ParallelCarHeight * roofUvY);
        }
        float centerX = (clamped - CurrentParallelCarPosition) * ParallelCarPitch;
        float topY = ParallelRailTopY - ParallelCarHeight * ParallelCarWheelUvY;
        return new Vector2(centerX + (roofUvX - 0.5f) * ParallelCarWidth, topY + ParallelCarHeight * roofUvY);
    }

    /// <summary>
    /// Converts <see cref="GetParallelCarBaySlotRoomPos"/> into global canvas coordinates for pinning enemy nodes.
    /// </summary>
    public Vector2 GetParallelCarBaySlotGlobalPos(int carIndex, float normalizedX = 0.5f)
    {
        Vector2 local = GetParallelCarBaySlotRoomPos(carIndex, normalizedX);
        return _parallelTrainTrackRoot != null && GodotObject.IsInstanceValid(_parallelTrainTrackRoot)
            ? _parallelTrainTrackRoot.GetGlobalTransformWithCanvas() * local
            : GetGlobalTransformWithCanvas() * local;
    }

    /// <summary>
    /// Converts <see cref="GetParallelCarRoofSlotRoomPos"/> into global canvas coordinates for pinning rooftop enemies.
    /// </summary>
    public Vector2 GetParallelCarRoofSlotGlobalPos(int carIndex, float normalizedX = 0.5f)
    {
        Vector2 local = GetParallelCarRoofSlotRoomPos(carIndex, normalizedX);
        return _parallelTrainTrackRoot != null && GodotObject.IsInstanceValid(_parallelTrainTrackRoot)
            ? _parallelTrainTrackRoot.GetGlobalTransformWithCanvas() * local
            : GetGlobalTransformWithCanvas() * local;
    }

    /// <summary>
    /// Locks shader time and travel offset for deterministic previews and automated verification probes.
    /// Pass null to resume real-time scrolling.
    /// </summary>
    public void SetDeterministicState(float? timeSec, float? travelOffset = null)
    {
        _deterministicTimeSec = timeSec;
        _deterministicTravelOffset = travelOffset;
        if (!_layersBound)
            TryBindLayers();
        ApplyFrameUniforms();
    }

    /// <summary>
    /// Forces immediate binding discovery and uniform refresh (used by probes after adding actors).
    /// </summary>
    public void RefreshBindingsAndApply()
    {
        TryBindLayers();
        ApplyPresetVisuals();
        RefreshActorBindings();
        ApplyFrameUniforms();
    }

    public override void _Process(double delta)
    {
        if (!_layersBound)
            TryBindLayers();

        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        if (_targetScrollSpeed is { } targetSpeed && _deterministicTravelOffset == null)
        {
            float rate = ScrollSpeed > targetSpeed ? 3.8f : 2.6f;
            ScrollSpeed = Mathf.Lerp(ScrollSpeed, targetSpeed, 1.0f - Mathf.Exp(-rate * dt));
        }

        if (_alarmFlashTimer > 0.0f)
            _alarmFlashTimer = Mathf.Max(0.0f, _alarmFlashTimer - dt);
        if (_brakeLurchTimer > 0.0f)
            _brakeLurchTimer = Mathf.Max(0.0f, _brakeLurchTimer - dt);

        if (_deterministicTimeSec == null)
            _elapsedSec += dt;
        if (_deterministicTravelOffset == null)
            _travelOffset += dt * BaseTravelUnitsPerSecond * Mathf.Max(0.0f, ScrollSpeed);

        if (_currentTheme == TrainBackdropTheme.ParallelForestTrain)
        {
            if (_deterministicParallelState == null && _deterministicParallelCarPos == null)
                StepParallelTrainPhysics(dt);
            StepArmedParallelTrain(dt);
        }

        if (EnableActorLightIntegration)
        {
            _actorRefreshCooldown -= dt;
            if (_actorRefreshCooldown <= 0.0f)
            {
                _actorRefreshCooldown = 0.35f;
                RefreshActorBindings();
            }
        }

        ApplyFrameUniforms();
    }

    private void TryBindLayers()
    {
        if (_layer00 == null)
            _layer00 = GetNodeOrNull<Control>("Layer_00");
        if (_foreground == null)
            _foreground = GetNodeOrNull<Control>("Foreground");

        if (_layer00 != null && _layer00.GetChildCount() > 0)
        {
            _bgRoot = _layer00.GetChildOrNull<Control>(0);
            if (_bgRoot != null)
            {
                _oceanBackdrop = _bgRoot.GetNodeOrNull<ColorRect>("OceanBackdrop");
                _oceanMat = _oceanBackdrop?.Material as ShaderMaterial;

                _carriageMotionRoot = _bgRoot.GetNodeOrNull<Control>("CarriageMotionRoot") ?? _bgRoot;
                _interiorPlate = _carriageMotionRoot.GetNodeOrNull<TextureRect>("TrainInteriorPlate")
                    ?? _bgRoot.GetNodeOrNull<TextureRect>("TrainInteriorPlate");
                _interiorMat = _interiorPlate?.Material as ShaderMaterial;

                _tyndallBack = _carriageMotionRoot.GetNodeOrNull<ColorRect>("TrainTyndallRaysBack")
                    ?? _bgRoot.GetNodeOrNull<ColorRect>("TrainTyndallRaysBack");
                _tyndallBackMat = _tyndallBack?.Material as ShaderMaterial;

                _dustMotesBack = _carriageMotionRoot.GetNodeOrNull<CpuParticles2D>("CoastalDustMotesBack")
                    ?? _bgRoot.GetNodeOrNull<CpuParticles2D>("CoastalDustMotesBack");

                _lampGlows.Clear();
                _lampBaseAlphas.Clear();
                _lampBaseColors.Clear();
                Node? lampContainer = _carriageMotionRoot.GetNodeOrNull<Node>("BrassLampGlows")
                    ?? _bgRoot.GetNodeOrNull<Node>("BrassLampGlows");
                if (lampContainer != null)
                {
                    foreach (Node child in lampContainer.GetChildren())
                    {
                        if (child is Sprite2D glow)
                        {
                            _lampGlows.Add(glow);
                            _lampBaseAlphas.Add(glow.Modulate.A);
                            _lampBaseColors.Add(glow.Modulate);
                        }
                    }
                }
            }
        }

        if (_foreground != null && _foreground.GetChildCount() > 0)
        {
            _fgRoot = _foreground.GetChildOrNull<Control>(0);
            if (_fgRoot != null)
            {
                _tyndallFront = _fgRoot.GetNodeOrNull<ColorRect>("TrainTyndallRaysFront");
                _tyndallFrontMat = _tyndallFront?.Material as ShaderMaterial;
                _bottomShadowLip = _fgRoot.GetNodeOrNull<TextureRect>("BottomShadowLip");
                _dustMotesFront = _fgRoot.GetNodeOrNull<CpuParticles2D>("CoastalDustMotesFront");
            }
        }

        if (_oceanMat != null && _interiorMat != null)
        {
            // Auto-detect backdrop theme & damage preset authored on the mounted Layer_00 variant
            // (e.g. encounter *_bg_00_b.tscn Snow Forest or *_bg_00_c.tscn OpenDeck Parallel Train)
            // unless SetTheme() / SetPreset() was explicitly called via code/API.
            if (!_presetExplicitlySet && _bgRoot != null && _bgRoot.HasMeta("train_damage_preset"))
            {
                int metaPreset = _bgRoot.GetMeta("train_damage_preset").AsInt32();
                if (Enum.IsDefined(typeof(TrainDamagePreset), metaPreset))
                    _currentPreset = (TrainDamagePreset)metaPreset;
            }
            if (!_themeExplicitlySet)
            {
                if (_bgRoot != null && _bgRoot.HasMeta("train_backdrop_theme"))
                {
                    int metaTheme = _bgRoot.GetMeta("train_backdrop_theme").AsInt32();
                    if (Enum.IsDefined(typeof(TrainBackdropTheme), metaTheme))
                        _currentTheme = (TrainBackdropTheme)metaTheme;
                }
                else if (_oceanMat.Shader?.ResourcePath?.Contains("train_parallel_forest_backdrop", StringComparison.OrdinalIgnoreCase) == true)
                {
                    _currentTheme = TrainBackdropTheme.ParallelForestTrain;
                }
                else if (_oceanMat.Shader?.ResourcePath?.Contains("train_snowy_forest_backdrop", StringComparison.OrdinalIgnoreCase) == true)
                {
                    _currentTheme = TrainBackdropTheme.SnowyConiferForest;
                }
            }

            _layersBound = true;
            ApplyPresetVisuals();
        }
    }

    private static Texture2D? LoadTextureIfExists(string path) =>
        ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;

    private void EnsureThemeResourcesLoaded(TrainBackdropTheme theme)
    {
        if (theme == TrainBackdropTheme.SnowyConiferForest)
        {
            _snowForestBackdropShader ??= ResourceLoader.Load<Shader>(SnowForestBackdropShaderPath);
            _snowForestEpicVistaTex ??= LoadTextureIfExists(SnowForestEpicVistaPath);
            _snowForestFarTex ??= LoadTextureIfExists(SnowForestFarPath);
            _snowForestMidTex ??= LoadTextureIfExists(SnowForestMidPath);
            _snowForestStoneArchTex ??= LoadTextureIfExists(SnowForestStoneArchPath);
            _snowForestNearTex ??= LoadTextureIfExists(SnowForestNearPath);
        }
        else if (theme == TrainBackdropTheme.ParallelForestTrain)
        {
            _parallelForestBackdropShader ??= ResourceLoader.Load<Shader>(ParallelForestBackdropShaderPath);
            _parallelCarLightingShader ??= ResourceLoader.Load<Shader>(ParallelCarLightingShaderPath);
            _parallelForestEpicTex ??= LoadTextureIfExists(ParallelForestEpicPath);
            _parallelForestMidTex ??= LoadTextureIfExists(ParallelForestMidPath);
            _parallelForestNearTex ??= LoadTextureIfExists(ParallelForestNearPath);
            _parallelCarLocomotiveTex ??= LoadTextureIfExists(ParallelCarLocomotivePath);
            _parallelCarPassengerTex ??= LoadTextureIfExists(ParallelCarPassengerPath);
            _parallelCarDiningTex ??= LoadTextureIfExists(ParallelCarDiningPath);
            _parallelCarFlatbedTex ??= LoadTextureIfExists(ParallelCarFlatbedPath);
            _parallelCarCabooseTex ??= LoadTextureIfExists(ParallelCarCaboosePath);
        }
        else
        {
            _oceanBackdropShader ??= ResourceLoader.Load<Shader>(OceanBackdropShaderPath);
            _coastalHorizonTex ??= LoadTextureIfExists(CoastalHorizonPath);
            _coastalMidTex ??= LoadTextureIfExists(CoastalMidPath);
            _coastalNearTex ??= LoadTextureIfExists(CoastalNearPath);
        }
    }

    private void ApplyPresetVisuals()
    {
        bool isRuined = _currentPreset == TrainDamagePreset.Ruined;
        bool isOpenDeck = _currentPreset == TrainDamagePreset.OpenDeck;
        bool isOpenAir = isRuined || isOpenDeck;
        bool isLocomotive = _currentPreset == TrainDamagePreset.LocomotiveCab;
        bool isSnowForest = _currentTheme == TrainBackdropTheme.SnowyConiferForest;
        bool isParallelForest = _currentTheme == TrainBackdropTheme.ParallelForestTrain;
        float ruinedVal = isOpenAir ? 1.0f : 0.0f;
        float forestVal = isSnowForest ? 1.0f : 0.0f;
        float emeraldVal = isParallelForest ? 1.0f : 0.0f;

        EnsureThemeResourcesLoaded(_currentTheme);

        string interiorPath = isLocomotive
            ? LocomotiveInteriorPath
            : (isOpenDeck ? OpenDeckInteriorPath : (isRuined ? RuinedInteriorPath : IntactInteriorPath));
        string windowMaskPath = isLocomotive
            ? LocomotiveWindowMaskPath
            : (isOpenDeck ? OpenDeckWindowMaskPath : (isRuined ? RuinedWindowMaskPath : IntactWindowMaskPath));
        string fgPath = isLocomotive
            ? LocomotiveFgPath
            : (isOpenDeck ? OpenDeckFgPath : (isRuined ? RuinedFgPath : IntactFgPath));

        Texture2D? interiorTex = ResourceLoader.Load<Texture2D>(interiorPath);
        Texture2D? windowMaskTex = ResourceLoader.Load<Texture2D>(windowMaskPath);
        Texture2D? fgTex = ResourceLoader.Load<Texture2D>(fgPath);
        _activeWindowMask = windowMaskTex;

        if (_interiorPlate != null && interiorTex != null)
            _interiorPlate.Texture = interiorTex;

        if (_bottomShadowLip != null && fgTex != null)
            _bottomShadowLip.Texture = fgTex;

        if (_oceanMat != null)
        {
            Shader? desiredBackdropShader = isParallelForest
                ? _parallelForestBackdropShader
                : (isSnowForest ? _snowForestBackdropShader : _oceanBackdropShader);
            if (desiredBackdropShader != null && _oceanMat.Shader != desiredBackdropShader)
                _oceanMat.Shader = desiredBackdropShader;

            _oceanMat.SetShaderParameter("ruined_vista", ruinedVal);
            _oceanMat.SetShaderParameter("cutoff_y", isParallelForest ? 0.60f : 0.56f);
            _oceanMat.SetShaderParameter("pole_spacing", 0.62f);
            if (windowMaskTex != null)
            {
                _oceanMat.SetShaderParameter("sky_occluder_mask", windowMaskTex);
                _oceanMat.SetShaderParameter("has_sky_occluder_mask", 1.0f);
            }

            if (isParallelForest)
            {
                _oceanMat.SetShaderParameter("sun_pos", new Vector2(0.24f, 0.085f));
                _oceanMat.SetShaderParameter("pole_opacity", 0.30f);
                _oceanMat.SetShaderParameter("rail_y", 0.557f);
                _oceanMat.SetShaderParameter("rail_strength", 1.0f);
                _oceanMat.SetShaderParameter("sunbeam_intensity", isOpenAir ? 1.18f : 1.28f);
                _oceanMat.SetShaderParameter("spore_glint_intensity", 1.0f);
                if (_parallelForestEpicTex != null)
                    _oceanMat.SetShaderParameter("epic_forest_tex", _parallelForestEpicTex);
                if (_parallelForestMidTex != null)
                    _oceanMat.SetShaderParameter("mid_forest_tex", _parallelForestMidTex);
                if (_parallelForestNearTex != null)
                    _oceanMat.SetShaderParameter("near_forest_tex", _parallelForestNearTex);
            }
            else if (isSnowForest)
            {
                _oceanMat.SetShaderParameter("viaduct_strength", isOpenAir ? 0.84f : 0.0f);
                _oceanMat.SetShaderParameter("viaduct_y", 0.454f);
                _oceanMat.SetShaderParameter("sun_pos", new Vector2(0.24f, 0.110f));
                _oceanMat.SetShaderParameter("pole_opacity", 0.44f);
                _oceanMat.SetShaderParameter("sunbeam_intensity", isOpenAir ? 1.26f : 1.36f);
                _oceanMat.SetShaderParameter("snow_glint_intensity", 1.0f);
                if (_snowForestEpicVistaTex != null)
                    _oceanMat.SetShaderParameter("epic_vista_tex", _snowForestEpicVistaTex);
                if (_snowForestFarTex != null)
                    _oceanMat.SetShaderParameter("far_forest_tex", _snowForestFarTex);
                if (_snowForestMidTex != null)
                    _oceanMat.SetShaderParameter("mid_forest_tex", _snowForestMidTex);
                if (_snowForestStoneArchTex != null)
                    _oceanMat.SetShaderParameter("stone_arch_tex", _snowForestStoneArchTex);
                if (_snowForestNearTex != null)
                    _oceanMat.SetShaderParameter("near_forest_tex", _snowForestNearTex);
            }
            else
            {
                _oceanMat.SetShaderParameter("viaduct_strength", isOpenAir ? 0.84f : 0.0f);
                _oceanMat.SetShaderParameter("viaduct_y", 0.448f);
                _oceanMat.SetShaderParameter("sea_horizon_y", 0.224f);
                _oceanMat.SetShaderParameter("sun_pos", new Vector2(0.30f, 0.125f));
                _oceanMat.SetShaderParameter("pole_opacity", 0.88f);
                _oceanMat.SetShaderParameter("sparkle_intensity", 1.05f);
                _oceanMat.SetShaderParameter("coastal_scenery_strength", 1.0f);
                if (_coastalHorizonTex != null)
                    _oceanMat.SetShaderParameter("coastal_horizon_tex", _coastalHorizonTex);
                if (_coastalMidTex != null)
                    _oceanMat.SetShaderParameter("coastal_mid_tex", _coastalMidTex);
                if (_coastalNearTex != null)
                    _oceanMat.SetShaderParameter("coastal_near_tex", _coastalNearTex);
            }
        }

        // Mount & toggle the articulated 6-car Parallel Industrial Container Train right between OceanBackdrop & CarriageMotionRoot!
        if (isParallelForest)
            EnsureParallelTrainNodes();
        if (_parallelTrainTrackRoot != null && GodotObject.IsInstanceValid(_parallelTrainTrackRoot))
            _parallelTrainTrackRoot.Visible = isParallelForest;

        if (_interiorMat != null)
        {
            if (windowMaskTex != null)
                _interiorMat.SetShaderParameter("window_mask", windowMaskTex);
            _interiorMat.SetShaderParameter("ruined_vista", ruinedVal);
            _interiorMat.SetShaderParameter("forest_theme", forestVal);
            _interiorMat.SetShaderParameter("emerald_forest_theme", emeraldVal);
            _interiorMat.SetShaderParameter("parallel_train_glow", isParallelForest ? 0.65f : 0.0f);
            if (isParallelForest && _parallelForestNearTex != null)
                _interiorMat.SetShaderParameter("forest_canopy_tex", _parallelForestNearTex);
            else if (isSnowForest && _snowForestNearTex != null)
                _interiorMat.SetShaderParameter("forest_canopy_tex", _snowForestNearTex);
            if (isSnowForest && _snowForestStoneArchTex != null)
                _interiorMat.SetShaderParameter("stone_arch_tex", _snowForestStoneArchTex);

            if (isLocomotive)
            {
                _interiorMat.SetShaderParameter("horizon_y", 0.559f);
                _interiorMat.SetShaderParameter("sconce_y", 0.313f);
                _interiorMat.SetShaderParameter("sconce_glow_strength", 0.34f);
                _interiorMat.SetShaderParameter("sconce_xs_a", new Vector4(0.100f, 0.263f, 0.426f, 0.589f));
                _interiorMat.SetShaderParameter("sconce_xs_b", new Vector4(-1.0f, -1.0f, -1.0f, -1.0f));
                _interiorMat.SetShaderParameter("floor_light_strength", (isSnowForest || isParallelForest) ? 0.26f : 0.22f);
            }
            else if (isOpenDeck)
            {
                _interiorMat.SetShaderParameter("horizon_y", 0.533f);
                _interiorMat.SetShaderParameter("sconce_y", 0.235f);
                _interiorMat.SetShaderParameter("sconce_glow_strength", 0.0f);
                _interiorMat.SetShaderParameter("sconce_xs_a", new Vector4(-1.0f, -1.0f, -1.0f, -1.0f));
                _interiorMat.SetShaderParameter("sconce_xs_b", new Vector4(-1.0f, -1.0f, -1.0f, -1.0f));
                _interiorMat.SetShaderParameter("floor_light_strength", 0.16f);
            }
            else if (isRuined)
            {
                _interiorMat.SetShaderParameter("horizon_y", 0.472f);
                _interiorMat.SetShaderParameter("sconce_y", 0.235f);
                _interiorMat.SetShaderParameter("sconce_glow_strength", 0.36f);
                _interiorMat.SetShaderParameter("sconce_xs_a", new Vector4(0.216f, -1.0f, -1.0f, -1.0f));
                _interiorMat.SetShaderParameter("sconce_xs_b", new Vector4(-1.0f, -1.0f, -1.0f, -1.0f));
                _interiorMat.SetShaderParameter("floor_light_strength", (isSnowForest || isParallelForest) ? 0.25f : 0.22f);
            }
            else
            {
                _interiorMat.SetShaderParameter("horizon_y", 0.472f);
                _interiorMat.SetShaderParameter("sconce_y", 0.200f);
                _interiorMat.SetShaderParameter("sconce_glow_strength", 0.44f);
                _interiorMat.SetShaderParameter("sconce_xs_a", new Vector4(0.166f, 0.333f, 0.500f, 0.666f));
                _interiorMat.SetShaderParameter("sconce_xs_b", new Vector4(0.833f, -1.0f, -1.0f, -1.0f));
                _interiorMat.SetShaderParameter("floor_light_strength", (isSnowForest || isParallelForest) ? 0.34f : 0.30f);
            }
        }

        if (_tyndallBackMat != null)
        {
            if (windowMaskTex != null)
                _tyndallBackMat.SetShaderParameter("window_mask", windowMaskTex);
            _tyndallBackMat.SetShaderParameter("ruined_vista", ruinedVal);
            _tyndallBackMat.SetShaderParameter("forest_theme", forestVal);
            _tyndallBackMat.SetShaderParameter("emerald_forest_theme", emeraldVal);
            if (isParallelForest && _parallelForestNearTex != null)
                _tyndallBackMat.SetShaderParameter("forest_canopy_tex", _parallelForestNearTex);
            else if (isSnowForest && _snowForestNearTex != null)
                _tyndallBackMat.SetShaderParameter("forest_canopy_tex", _snowForestNearTex);
            if (isSnowForest && _snowForestStoneArchTex != null)
                _tyndallBackMat.SetShaderParameter("stone_arch_tex", _snowForestStoneArchTex);
            _tyndallBackMat.SetShaderParameter("ray_intensity", isLocomotive
                ? ((isSnowForest || isParallelForest) ? 0.44f : 0.38f)
                : (isOpenAir
                    ? (isParallelForest ? 0.34f : (isSnowForest ? 0.44f : 0.36f))
                    : (isParallelForest ? 0.50f : (isSnowForest ? 0.58f : 0.50f))));
        }

        if (_tyndallFrontMat != null)
        {
            if (windowMaskTex != null)
                _tyndallFrontMat.SetShaderParameter("window_mask", windowMaskTex);
            _tyndallFrontMat.SetShaderParameter("ruined_vista", ruinedVal);
            _tyndallFrontMat.SetShaderParameter("forest_theme", forestVal);
            _tyndallFrontMat.SetShaderParameter("emerald_forest_theme", emeraldVal);
            if (isParallelForest && _parallelForestNearTex != null)
                _tyndallFrontMat.SetShaderParameter("forest_canopy_tex", _parallelForestNearTex);
            else if (isSnowForest && _snowForestNearTex != null)
                _tyndallFrontMat.SetShaderParameter("forest_canopy_tex", _snowForestNearTex);
            if (isSnowForest && _snowForestStoneArchTex != null)
                _tyndallFrontMat.SetShaderParameter("stone_arch_tex", _snowForestStoneArchTex);
            _tyndallFrontMat.SetShaderParameter("ray_intensity", isLocomotive
                ? ((isSnowForest || isParallelForest) ? 0.30f : 0.26f)
                : (isOpenAir
                    ? (isParallelForest ? 0.24f : (isSnowForest ? 0.32f : 0.28f))
                    : (isParallelForest ? 0.38f : (isSnowForest ? 0.46f : 0.40f))));
        }

        // Update additive brass sconce glow sprites to match active preset's surviving wall lamps
        Vector2[] activePositions = isLocomotive
            ? LocomotiveLampPositions
            : (isOpenDeck ? OpenDeckLampPositions : (isRuined ? RuinedLampPositions : IntactLampPositions));
        for (int i = 0; i < _lampGlows.Count; i++)
        {
            Sprite2D glow = _lampGlows[i];
            if (!GodotObject.IsInstanceValid(glow))
                continue;
            bool visible = i < activePositions.Length;
            glow.Visible = visible;
            if (visible)
                glow.Position = activePositions[i];
        }

        // Mount & toggle live coal-firebox glow + ember wisps exclusively for LocomotiveCab!
        EnsureLocomotiveCabFxNodes();
        if (_fireboxGlow != null && GodotObject.IsInstanceValid(_fireboxGlow))
            _fireboxGlow.Visible = isLocomotive;
        if (_fireboxFloorGlow != null && GodotObject.IsInstanceValid(_fireboxFloorGlow))
            _fireboxFloorGlow.Visible = isLocomotive;
        if (_cabSteamEmbers != null && GodotObject.IsInstanceValid(_cabSteamEmbers))
        {
            _cabSteamEmbers.Visible = isLocomotive;
            _cabSteamEmbers.Emitting = isLocomotive;
        }
        if (_cabValveSteam != null && GodotObject.IsInstanceValid(_cabValveSteam))
        {
            _cabValveSteam.Visible = isLocomotive;
            _cabValveSteam.Emitting = false;
        }

        // Tune atmospheric particles for active theme + carriage integrity
        ConfigureParticlesForPreset(_dustMotesBack, isOpenAir, isSnowForest, isParallelForest, isFront: false);
        ConfigureParticlesForPreset(_dustMotesFront, isOpenAir, isSnowForest, isParallelForest, isFront: true);

        // Mount & sync destructible passenger Journey props ONLY for Intact/Ruined/OpenDeck carriages (never in LocomotiveCab!)
        if (isLocomotive)
        {
            if (_propLayer != null && GodotObject.IsInstanceValid(_propLayer))
                _propLayer.Visible = false;
        }
        else if (_carriageMotionRoot != null && GodotObject.IsInstanceValid(_carriageMotionRoot))
        {
            JourneyPropSceneKind propKind = isParallelForest
                ? JourneyPropSceneKind.TrainParallelForest
                : (isOpenAir ? JourneyPropSceneKind.TrainRuined : JourneyPropSceneKind.TrainIntact);
            int insertIndex = _tyndallBack != null && _tyndallBack.GetParent() == _carriageMotionRoot
                ? _tyndallBack.GetIndex()
                : (_interiorPlate != null && _interiorPlate.GetParent() == _carriageMotionRoot
                    ? _interiorPlate.GetIndex() + 1
                    : -1);
            _propLayer = NJourneyPropLayer.EnsureMounted(_carriageMotionRoot, propKind, insertIndex);
            _propLayer.Visible = true;
            _propLayer.Position = new Vector2(0.0f, isOpenDeck ? 64.0f : 0.0f);
            _propLayer.SetAmbientTint(isRuined
                ? (isParallelForest ? new Color(0.95f, 1.00f, 0.94f, 1.0f) : (isSnowForest ? new Color(0.98f, 0.99f, 1.00f, 1.0f) : new Color(0.97f, 0.99f, 1.00f, 1.0f)))
                : (isParallelForest ? new Color(0.99f, 0.98f, 0.90f, 1.0f) : (isSnowForest ? new Color(1.00f, 0.96f, 0.90f, 1.0f) : new Color(1.00f, 0.97f, 0.92f, 1.0f))));
        }

        // Sync already-bound actors to the new preset's window mask
        if (windowMaskTex != null)
        {
            foreach (LitActorBinding binding in _litActors)
            {
                if (binding.BodyMat != null && GodotObject.IsInstanceValid(binding.BodyMat))
                    binding.BodyMat.SetShaderParameter("window_mask_a", windowMaskTex);
            }
        }
    }

    private void EnsureLocomotiveCabFxNodes()
    {
        if (_carriageMotionRoot == null || !GodotObject.IsInstanceValid(_carriageMotionRoot))
            return;

        Texture2D? lightTex = ResourceLoader.Load<Texture2D>(SoftLightTexPath);
        Texture2D? dotTex = ResourceLoader.Load<Texture2D>(SoftDotTexPath);

        if (_fireboxGlow == null || !GodotObject.IsInstanceValid(_fireboxGlow))
        {
            _fireboxGlow = _carriageMotionRoot.GetNodeOrNull<Sprite2D>("LocomotiveFireboxGlow");
            if (_fireboxGlow == null && lightTex != null)
            {
                _fireboxGlow = new Sprite2D
                {
                    Name = "LocomotiveFireboxGlow",
                    Texture = lightTex,
                    Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                    Position = new Vector2(822.8f, -17.6f),
                    Scale = new Vector2(1.38f, 1.15f),
                    Modulate = new Color(1.0f, 0.48f, 0.14f, 0.44f),
                    Visible = false,
                };
                _carriageMotionRoot.AddChild(_fireboxGlow);
            }
        }

        if (_fireboxFloorGlow == null || !GodotObject.IsInstanceValid(_fireboxFloorGlow))
        {
            _fireboxFloorGlow = _carriageMotionRoot.GetNodeOrNull<Sprite2D>("LocomotiveFireboxFloorGlow");
            if (_fireboxFloorGlow == null && lightTex != null)
            {
                _fireboxFloorGlow = new Sprite2D
                {
                    Name = "LocomotiveFireboxFloorGlow",
                    Texture = lightTex,
                    Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                    Position = new Vector2(659.3f, 281.0f),
                    Scale = new Vector2(2.00f, 0.85f),
                    Modulate = new Color(1.0f, 0.42f, 0.10f, 0.22f),
                    Visible = false,
                };
                _carriageMotionRoot.AddChild(_fireboxFloorGlow);
            }
        }

        if (_cabSteamEmbers == null || !GodotObject.IsInstanceValid(_cabSteamEmbers))
        {
            _cabSteamEmbers = _carriageMotionRoot.GetNodeOrNull<CpuParticles2D>("LocomotiveCabEmbers");
            if (_cabSteamEmbers == null && dotTex != null)
            {
                _cabSteamEmbers = new CpuParticles2D
                {
                    Name = "LocomotiveCabEmbers",
                    Texture = dotTex,
                    Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                    Position = new Vector2(805.0f, 14.0f),
                    Amount = 20,
                    Lifetime = 3.2f,
                    Preprocess = 2.0f,
                    LocalCoords = true,
                    EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
                    EmissionRectExtents = new Vector2(88.0f, 44.0f),
                    Direction = new Vector2(-0.45f, -0.88f).Normalized(),
                    Spread = 34.0f,
                    Gravity = new Vector2(-12.0f, -18.0f),
                    InitialVelocityMin = 18.0f,
                    InitialVelocityMax = 52.0f,
                    ScaleAmountMin = 0.010f,
                    ScaleAmountMax = 0.024f,
                    Color = new Color(1.0f, 0.56f, 0.18f, 0.62f),
                    Visible = false,
                    Emitting = false,
                };
                _carriageMotionRoot.AddChild(_cabSteamEmbers);
            }
        }

        if (_cabValveSteam == null || !GodotObject.IsInstanceValid(_cabValveSteam))
        {
            _cabValveSteam = _carriageMotionRoot.GetNodeOrNull<CpuParticles2D>("LocomotiveValveSteam");
            if (_cabValveSteam == null)
            {
                // Procedural true-alpha radial steam puff (transparent outer edge — never uses opaque-black additive light textures!)
                var steamGrad = new Gradient();
                steamGrad.SetColor(0, new Color(0.96f, 0.94f, 0.90f, 0.72f));
                steamGrad.AddPoint(0.45f, new Color(0.94f, 0.92f, 0.88f, 0.34f));
                steamGrad.SetColor(steamGrad.GetPointCount() - 1, new Color(0.92f, 0.90f, 0.86f, 0.0f));
                var steamTex = new GradientTexture2D
                {
                    Width = 96,
                    Height = 96,
                    Fill = GradientTexture2D.FillEnum.Radial,
                    FillFrom = new Vector2(0.5f, 0.5f),
                    FillTo = new Vector2(0.5f, 0.0f),
                    Gradient = steamGrad,
                };

                var lifeRamp = new Gradient();
                lifeRamp.SetColor(0, new Color(1.0f, 1.0f, 1.0f, 0.0f));
                lifeRamp.AddPoint(0.16f, new Color(1.0f, 1.0f, 1.0f, 1.0f));
                lifeRamp.AddPoint(0.65f, new Color(0.95f, 0.94f, 0.92f, 0.55f));
                lifeRamp.SetColor(lifeRamp.GetPointCount() - 1, new Color(0.90f, 0.90f, 0.90f, 0.0f));

                _cabValveSteam = new CpuParticles2D
                {
                    Name = "LocomotiveValveSteam",
                    Texture = steamTex,
                    Position = new Vector2(707.4f, -356.0f),
                    Amount = 20,
                    Lifetime = 1.40f,
                    Preprocess = 0.0f,
                    LocalCoords = true,
                    EmissionShape = CpuParticles2D.EmissionShapeEnum.Sphere,
                    EmissionSphereRadius = 14.0f,
                    Direction = new Vector2(-0.56f, -0.83f).Normalized(),
                    Spread = 24.0f,
                    Gravity = new Vector2(-38.0f, -28.0f),
                    InitialVelocityMin = 62.0f,
                    InitialVelocityMax = 136.0f,
                    DampingMin = 28.0f,
                    DampingMax = 52.0f,
                    ScaleAmountMin = 0.55f,
                    ScaleAmountMax = 1.35f,
                    ColorRamp = lifeRamp,
                    Color = new Color(0.96f, 0.94f, 0.90f, 0.42f),
                    Visible = false,
                    Emitting = false,
                };
                _carriageMotionRoot.AddChild(_cabValveSteam);
            }
        }
    }

    private Texture2D? GetTextureForParallelCarKind(ParallelTrainCarKind kind) => kind switch
    {
        ParallelTrainCarKind.Locomotive => _parallelCarLocomotiveTex,
        ParallelTrainCarKind.DiningSalon => _parallelCarDiningTex,
        ParallelTrainCarKind.RelicFlatbed => _parallelCarFlatbedTex,
        ParallelTrainCarKind.ObservationCaboose => _parallelCarCabooseTex,
        _ => _parallelCarPassengerTex,
    };

    private static Gradient CreateSoftFadeGradient(Color peak, float peakAlpha = 1.0f)
    {
        var g = new Gradient();
        g.Offsets = [0.0f, 0.16f, 0.68f, 1.0f];
        g.Colors =
        [
            new Color(peak.R, peak.G, peak.B, 0.0f),
            new Color(peak.R, peak.G, peak.B, peakAlpha),
            new Color(peak.R, peak.G, peak.B, peakAlpha * 0.52f),
            new Color(peak.R, peak.G, peak.B, 0.0f),
        ];
        return g;
    }

    private void EnsureParallelTrainNodes()
    {
        if (_bgRoot == null || !GodotObject.IsInstanceValid(_bgRoot))
            return;

        if (_parallelTrainTrackRoot != null && GodotObject.IsInstanceValid(_parallelTrainTrackRoot))
        {
            // Refresh car textures & forest canopy references in case textures loaded lazily
            for (int i = 0; i < _parallelCarNodes.Count && i < ParallelConsist.Length; i++)
            {
                Texture2D? carTex = GetTextureForParallelCarKind(ParallelConsist[i]);
                if (carTex != null && GodotObject.IsInstanceValid(_parallelCarNodes[i]))
                    _parallelCarNodes[i].Texture = carTex;
                if (i < _parallelCarMats.Count && _parallelForestNearTex != null)
                    _parallelCarMats[i].SetShaderParameter("forest_canopy_tex", _parallelForestNearTex);
            }
            EnsureParallelTrainArmedVisuals();
            return;
        }

        _parallelCarNodes.Clear();
        _parallelCarMats.Clear();
        _parallelCouplerNodes.Clear();
        _parallelBrakeGlows.Clear();

        _parallelTrainTrackRoot = new Control
        {
            Name = "ParallelTrainTrackRoot",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _bgRoot.AddChild(_parallelTrainTrackRoot);

        // Insert right after OceanBackdrop and directly BEFORE CarriageMotionRoot so the player's own
        // vintage carriage walls, window mullions, and velvet curtains naturally clip the parallel train!
        int targetIdx = _carriageMotionRoot != null && _carriageMotionRoot != _bgRoot && _carriageMotionRoot.GetParent() == _bgRoot
            ? _carriageMotionRoot.GetIndex()
            : (_oceanBackdrop != null && _oceanBackdrop.GetParent() == _bgRoot ? _oceanBackdrop.GetIndex() + 1 : 1);
        _bgRoot.MoveChild(_parallelTrainTrackRoot, targetIdx);

        Texture2D? lightTex = ResourceLoader.Load<Texture2D>(SoftLightTexPath);
        Texture2D? dotTex = ResourceLoader.Load<Texture2D>(SoftDotTexPath);

        // 1) Continuous grounded dark rail-contact shadow strip running under the entire 6-car consist
        _parallelRailShadow = new ColorRect
        {
            Name = "ParallelRailContactShadow",
            MouseFilter = MouseFilterEnum.Ignore,
            Color = new Color(0.03f, 0.05f, 0.05f, 0.58f),
            Size = new Vector2(ParallelConsist.Length * ParallelCarPitch + 100.0f, 24.0f),
            Position = new Vector2(-ParallelConsist.Length * ParallelCarPitch * 0.5f, ParallelRailTopY - 10.0f),
        };
        _parallelTrainTrackRoot.AddChild(_parallelRailShadow);

        // 2) Heavy cast-iron freight drawbar couplers & steel gangway footplates connecting adjacent container cars
        for (int c = 0; c < ParallelConsist.Length - 1; c++)
        {
            var coupler = new Control
            {
                Name = $"ParallelCoupler_{c}",
                MouseFilter = MouseFilterEnum.Ignore,
            };

            // Heavy riveted cast-iron drawbar beam bridging the tight buffer gap between container cars
            coupler.AddChild(new ColorRect
            {
                Name = "Drawbar",
                MouseFilter = MouseFilterEnum.Ignore,
                Color = new Color(0.10f, 0.11f, 0.11f, 0.96f),
                Position = new Vector2(-48.0f, ParallelRailTopY - 102.0f),
                Size = new Vector2(96.0f, 28.0f),
            });

            _parallelTrainTrackRoot.AddChild(coupler);
            _parallelCouplerNodes.Add(coupler);
        }

        // 3) Articulated 6-car consist (each carriage has its own real-time lighting + 3-state feedback ShaderMaterial!)
        for (int i = 0; i < ParallelConsist.Length; i++)
        {
            ParallelTrainCarKind kind = ParallelConsist[i];
            var carMat = new ShaderMaterial
            {
                Shader = _parallelCarLightingShader,
                ResourceLocalToScene = true,
            };
            carMat.SetShaderParameter("car_seed", i * 1.73f + 0.41f);
            carMat.SetShaderParameter("is_locomotive", kind == ParallelTrainCarKind.Locomotive ? 1.0f : 0.0f);
            carMat.SetShaderParameter("is_caboose", kind == ParallelTrainCarKind.ObservationCaboose ? 1.0f : 0.0f);
            carMat.SetShaderParameter("car_room_u_width", ParallelCarWidth / SegmentNominalWidth);
            if (_parallelForestNearTex != null)
                carMat.SetShaderParameter("forest_canopy_tex", _parallelForestNearTex);

            var carRect = new TextureRect
            {
                Name = $"ParallelCar_{i}_{kind}",
                MouseFilter = MouseFilterEnum.Ignore,
                Material = carMat,
                Texture = GetTextureForParallelCarKind(kind),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                Size = new Vector2(ParallelCarWidth, ParallelCarHeight),
                PivotOffset = new Vector2(ParallelCarWidth * 0.5f, ParallelCarHeight * ParallelCarWheelUvY),
            };
            _parallelTrainTrackRoot.AddChild(carRect);
            _parallelCarNodes.Add(carRect);
            _parallelCarMats.Add(carMat);

            // Attach live Steam Plume, Furnace Embers & Brass Headlamp directly onto the Locomotive (Car 5)!
            if (kind == ParallelTrainCarKind.Locomotive)
            {
                if (lightTex != null)
                {
                    _parallelLocoHeadlamp = new Sprite2D
                    {
                        Name = "LocomotiveHeadlampGlow",
                        Texture = lightTex,
                        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                        Position = new Vector2(ParallelCarWidth * 0.855f, ParallelCarHeight * 0.440f),
                        Scale = new Vector2(0.92f, 0.54f),
                        Modulate = new Color(1.0f, 0.88f, 0.54f, 0.52f),
                    };
                    carRect.AddChild(_parallelLocoHeadlamp);
                }

                if (dotTex != null)
                {
                    // Additive soft radial glow puffs (ZERO black-box artifacts on black-backed vanilla VFX textures!)
                    _parallelLocoSteam = new CpuParticles2D
                    {
                        Name = "LocomotiveSteamPlume",
                        Texture = lightTex ?? dotTex,
                        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                        Position = new Vector2(ParallelCarWidth * 0.715f, ParallelCarHeight * 0.095f),
                        Amount = 52,
                        Lifetime = 1.50f,
                        Preprocess = 1.4f,
                        LocalCoords = true,
                        EmissionShape = CpuParticles2D.EmissionShapeEnum.Sphere,
                        EmissionSphereRadius = 14.0f,
                        Direction = new Vector2(-0.92f, -0.38f).Normalized(),
                        Spread = 20.0f,
                        Gravity = new Vector2(-120.0f, -52.0f),
                        InitialVelocityMin = 210.0f,
                        InitialVelocityMax = 380.0f,
                        ScaleAmountMin = 0.22f,
                        ScaleAmountMax = 0.56f,
                        Color = new Color(0.90f, 0.94f, 0.88f, 0.42f),
                        ColorRamp = CreateSoftFadeGradient(new Color(0.92f, 0.96f, 0.90f, 1.0f), 0.48f),
                        Emitting = true,
                    };
                    carRect.AddChild(_parallelLocoSteam);

                    _parallelLocoEmbers = new CpuParticles2D
                    {
                        Name = "LocomotiveFurnaceCinders",
                        Texture = dotTex,
                        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                        Position = new Vector2(ParallelCarWidth * 0.715f, ParallelCarHeight * 0.115f),
                        Amount = 48,
                        Lifetime = 1.25f,
                        Preprocess = 1.0f,
                        LocalCoords = true,
                        EmissionShape = CpuParticles2D.EmissionShapeEnum.Sphere,
                        EmissionSphereRadius = 14.0f,
                        Direction = new Vector2(-0.94f, -0.34f).Normalized(),
                        Spread = 24.0f,
                        Gravity = new Vector2(-180.0f, 36.0f),
                        InitialVelocityMin = 280.0f,
                        InitialVelocityMax = 560.0f,
                        ScaleAmountMin = 0.024f,
                        ScaleAmountMax = 0.056f,
                        Color = new Color(1.0f, 0.72f, 0.24f, 0.98f),
                        ColorRamp = CreateSoftFadeGradient(new Color(1.0f, 0.76f, 0.28f, 1.0f), 1.0f),
                        Emitting = false,
                    };
                    carRect.AddChild(_parallelLocoEmbers);
                }
            }
        }

        // 4) Undercarriage Bogie Brake Sparks, Soft White Brake Steam (dot.png = ZERO black boxes!) & Molten Wheel Glows
        // Placed at ParallelRailTopY - 46px (upper cast-iron wheel/brake-shoe rim) so sparks & molten glow shine right through our open iron railing!
        if (dotTex != null)
        {
            _parallelBrakeSparksLeft = CreateBrakeSparkEmitter("ParallelBrakeSparksLeft", dotTex, new Vector2(-378.0f, ParallelRailTopY - 46.0f));
            _parallelBrakeSparksRight = CreateBrakeSparkEmitter("ParallelBrakeSparksRight", dotTex, new Vector2(378.0f, ParallelRailTopY - 46.0f));
            _parallelTrainTrackRoot.AddChild(_parallelBrakeSparksLeft);
            _parallelTrainTrackRoot.AddChild(_parallelBrakeSparksRight);

            _parallelBrakeMistLeft = CreateBrakeMistEmitter("ParallelBrakeMistLeft", dotTex, new Vector2(-384.0f, ParallelRailTopY - 58.0f));
            _parallelBrakeMistRight = CreateBrakeMistEmitter("ParallelBrakeMistRight", dotTex, new Vector2(384.0f, ParallelRailTopY - 58.0f));
            _parallelTrainTrackRoot.AddChild(_parallelBrakeMistLeft);
            _parallelTrainTrackRoot.AddChild(_parallelBrakeMistRight);
        }

        if (lightTex != null)
        {
            for (int g = 0; g < 4; g++)
            {
                var glow = new Sprite2D
                {
                    Name = $"ParallelBrakeGlow_{g}",
                    Texture = lightTex,
                    Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                    Position = new Vector2(-540.0f + g * 360.0f, ParallelRailTopY - 46.0f),
                    Scale = new Vector2(0.72f, 0.30f),
                    Modulate = new Color(1.0f, 0.42f, 0.12f, 0.0f),
                };
                _parallelTrainTrackRoot.AddChild(glow);
                _parallelBrakeGlows.Add(glow);
            }
        }

        EnsureParallelTrainArmedVisuals();
    }

    private static CpuParticles2D CreateBrakeSparkEmitter(string name, Texture2D dotTex, Vector2 pos) =>
        new()
        {
            Name = name,
            Texture = dotTex,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
            Position = pos,
            Amount = 56,
            Lifetime = 0.78f,
            Preprocess = 0.6f,
            LocalCoords = true,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(140.0f, 10.0f),
            Direction = new Vector2(-0.88f, -0.48f).Normalized(),
            Spread = 30.0f,
            Gravity = new Vector2(-140.0f, 220.0f),
            InitialVelocityMin = 280.0f,
            InitialVelocityMax = 560.0f,
            ScaleAmountMin = 0.024f,
            ScaleAmountMax = 0.058f,
            Color = new Color(1.0f, 0.62f, 0.16f, 1.0f),
            ColorRamp = CreateSoftFadeGradient(new Color(1.0f, 0.70f, 0.22f, 1.0f), 1.0f),
            Emitting = false,
        };

    private static CpuParticles2D CreateBrakeMistEmitter(string name, Texture2D dotTex, Vector2 pos) =>
        new()
        {
            Name = name,
            Texture = dotTex,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
            Position = pos,
            Amount = 22,
            Lifetime = 0.90f,
            Preprocess = 0.6f,
            LocalCoords = true,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(120.0f, 10.0f),
            Direction = new Vector2(-0.86f, -0.50f).Normalized(),
            Spread = 26.0f,
            Gravity = new Vector2(-95.0f, -28.0f),
            InitialVelocityMin = 130.0f,
            InitialVelocityMax = 240.0f,
            ScaleAmountMin = 0.14f,
            ScaleAmountMax = 0.32f,
            Color = new Color(0.94f, 0.96f, 0.94f, 0.34f),
            ColorRamp = CreateSoftFadeGradient(new Color(0.95f, 0.97f, 0.95f, 1.0f), 0.38f),
            Emitting = false,
        };

    private void StepParallelTrainPhysics(float dt)
    {
        float maxCar = ParallelConsist.Length - 1;

        if (_parallelHoldExplicitState)
        {
            float targetVel = _parallelState == ParallelTrainMotionState.Accelerating
                ? -0.64f
                : (_parallelState == ParallelTrainMotionState.Decelerating ? 0.64f : 0.0f);
            _parallelRelCarVel = Mathf.Lerp(_parallelRelCarVel, targetVel, 1.0f - Mathf.Exp(-3.4f * dt));
            _parallelCarPos += _parallelRelCarVel * dt;

            // Keep sustained explicit state smoothly bounded inside consist range (or gently loop if auto-choreography is on)
            if (_parallelCarPos < 0.0f)
            {
                _parallelCarPos = 0.0f;
                _parallelRelCarVel = 0.0f;
            }
            else if (_parallelCarPos > maxCar)
            {
                _parallelCarPos = maxCar;
                _parallelRelCarVel = 0.0f;
            }
        }
        else
        {
            if (!_parallelTargetCarIndex.HasValue)
                _parallelTargetCarIndex = Math.Clamp((int)MathF.Round(_parallelCarPos), 0, ParallelConsist.Length - 1);

            float diff = _parallelTargetCarIndex.Value - _parallelCarPos;
            float absDiff = MathF.Abs(diff);

            if (absDiff < 0.015f && MathF.Abs(_parallelRelCarVel) < 0.03f)
            {
                _parallelCarPos = _parallelTargetCarIndex.Value;
                _parallelRelCarVel = 0.0f;
                _parallelState = ParallelTrainMotionState.Matching;

                if (ParallelAutoChoreography && !_parallelCombatControlled)
                {
                    _parallelChoreoHoldTimer -= dt;
                    if (_parallelChoreoHoldTimer <= 0.0f)
                    {
                        _parallelChoreoStep = (_parallelChoreoStep + 1) % ParallelChoreographyTargets.Length;
                        _parallelTargetCarIndex = ParallelChoreographyTargets[_parallelChoreoStep];
                        _parallelChoreoHoldTimer = 4.6f;
                    }
                }
            }
            else
            {
                // Smooth realistic railway speed curve: brisk cruise between cars, gentle settle into exact parallel match!
                float desiredSpeed = Mathf.Clamp(absDiff * 1.15f, 0.14f, 0.68f);
                float desiredVel = MathF.Sign(diff) * desiredSpeed;
                _parallelRelCarVel = Mathf.Lerp(_parallelRelCarVel, desiredVel, 1.0f - Mathf.Exp(-3.2f * dt));
                _parallelCarPos = Mathf.Clamp(_parallelCarPos + _parallelRelCarVel * dt, 0.0f, maxCar);

                if (absDiff > 0.08f)
                {
                    _parallelState = diff < 0.0f
                        ? ParallelTrainMotionState.Accelerating
                        : ParallelTrainMotionState.Decelerating;
                }
                else
                {
                    _parallelState = ParallelTrainMotionState.Matching;
                }
            }
        }

        float targetAccel = _parallelState == ParallelTrainMotionState.Accelerating ? 1.0f : 0.0f;
        float targetBrake = _parallelState == ParallelTrainMotionState.Decelerating ? 1.0f : 0.0f;
        float fxRate = 1.0f - Mathf.Exp(-4.6f * dt);
        _parallelAccelFx = Mathf.Lerp(_parallelAccelFx, targetAccel, fxRate);
        _parallelBrakeFx = Mathf.Lerp(_parallelBrakeFx, targetBrake, fxRate);
    }

    private void UpdateParallelTrainVisuals(float t, float travel, float dir)
    {
        if (_currentTheme != TrainBackdropTheme.ParallelForestTrain)
            return;
        if (_parallelTrainTrackRoot == null || !GodotObject.IsInstanceValid(_parallelTrainTrackRoot))
            return;

        ParallelTrainMotionState activeState = _deterministicParallelState ?? _parallelState;
        float activePos = _deterministicParallelCarPos ?? _parallelCarPos;

        float accelFx;
        float brakeFx;
        if (_deterministicParallelState.HasValue)
        {
            float intensity = _deterministicParallelEffectIntensity ?? 1.0f;
            accelFx = activeState == ParallelTrainMotionState.Accelerating ? intensity : 0.0f;
            brakeFx = activeState == ParallelTrainMotionState.Decelerating ? intensity : 0.0f;
        }
        else
        {
            accelFx = _parallelAccelFx;
            brakeFx = _parallelBrakeFx;
        }

        // Gentle speed-governor breathing (+/- 11px) during Matching so parallel cruising feels organic & alive!
        float matchingWeight = Mathf.Clamp(1.0f - MathF.Max(accelFx, brakeFx), 0.0f, 1.0f);
        float breatheX = (Mathf.Sin(t * 0.72f) * 9.5f + Mathf.Sin(t * 1.65f + 1.1f) * 3.5f) * matchingWeight;

        float carBaseTopY = ParallelRailTopY - ParallelCarHeight * ParallelCarWheelUvY;
        float stateTiltDeg = accelFx * -0.18f + brakeFx * 0.22f;
        float railSpeedScale = Mathf.Clamp(ScrollSpeed + accelFx * 0.55f - brakeFx * 0.35f, 0.25f, 2.5f);

        // Compute warm cross-window glow factor (brighter when enclosed Passenger/Dining car sits beside us, cooler for Flatbed!)
        int nearestIdx = Math.Clamp((int)MathF.Round(activePos), 0, ParallelConsist.Length - 1);
        float warmCarGlow = ParallelConsist[nearestIdx] switch
        {
            ParallelTrainCarKind.DiningSalon => 0.90f,
            ParallelTrainCarKind.GrandPassenger => 0.78f,
            ParallelTrainCarKind.ObservationCaboose => 0.56f,
            ParallelTrainCarKind.Locomotive => 0.62f,
            _ => 0.20f, // Open RelicFlatbed lets emerald cathedral forest flood our windows!
        };
        if (_interiorMat != null)
            _interiorMat.SetShaderParameter("parallel_train_glow", warmCarGlow);

        // Track closest visible bogie X positions for live braking spark glows
        float nearestCarCenterX = (nearestIdx - activePos) * ParallelCarPitch + breatheX;

        for (int i = 0; i < _parallelCarNodes.Count && i < ParallelConsist.Length; i++)
        {
            TextureRect carNode = _parallelCarNodes[i];
            if (!GodotObject.IsInstanceValid(carNode))
                continue;

            float centerX = (i - activePos) * ParallelCarPitch + breatheX;
            float leftX = centerX - ParallelCarWidth * 0.5f;

            // Independent per-car rail-joint clack + subtle braking judder
            float carJointPhase = travel * 1.48f * railSpeedScale + i * 0.37f;
            float jf = carJointPhase - Mathf.Floor(carJointPhase);
            float bump1 = Mathf.Exp(-Mathf.Pow((jf - 0.14f) / 0.05f, 2.0f));
            float bump2 = Mathf.Exp(-Mathf.Pow((jf - 0.25f) / 0.05f, 2.0f)) * 0.70f;
            float carSwayY = (bump1 + bump2) * 1.55f + Mathf.Sin(t * 1.9f + i * 1.35f) * 0.85f;
            float brakeJudderY = brakeFx > 0.05f ? Mathf.Sin(t * 28.0f + i * 2.1f) * 1.25f * brakeFx : 0.0f;
            float carRotDeg = stateTiltDeg + Mathf.Sin(t * 1.25f + i * 1.7f) * 0.08f;

            carNode.Position = new Vector2(leftX, carBaseTopY + carSwayY + brakeJudderY);
            carNode.RotationDegrees = carRotDeg;

            float roomUMin = (leftX + SegmentNominalWidth * 0.5f) / SegmentNominalWidth;
            if (i < _parallelCarMats.Count)
            {
                ShaderMaterial mat = _parallelCarMats[i];
                mat.SetShaderParameter("time_sec", t);
                mat.SetShaderParameter("travel_offset", travel);
                mat.SetShaderParameter("motion_direction", dir);
                mat.SetShaderParameter("car_room_u_min", roomUMin);
                mat.SetShaderParameter("accel_factor", accelFx);
                mat.SetShaderParameter("brake_factor", brakeFx);
            }

            ApplyArmedParallelCarFrameOverlay(i, t, travel, dir, accelFx, brakeFx, roomUMin);
        }

        // Update flexible accordion gangway couplers centered cleanly between Car i and Car i+1
        for (int c = 0; c < _parallelCouplerNodes.Count; c++)
        {
            Control coupler = _parallelCouplerNodes[c];
            if (!GodotObject.IsInstanceValid(coupler))
                continue;
            float midX = ((c + 0.5f) - activePos) * ParallelCarPitch + breatheX;
            float midSwayY = Mathf.Sin(t * 1.9f + (c + 0.5f) * 1.35f) * 0.70f;
            coupler.Position = new Vector2(midX, midSwayY);
        }

        // Keep grounded contact shadow aligned under the entire 6-car consist
        if (_parallelRailShadow != null && GodotObject.IsInstanceValid(_parallelRailShadow))
        {
            float consistCenterX = ((ParallelConsist.Length - 1) * 0.5f - activePos) * ParallelCarPitch + breatheX;
            _parallelRailShadow.Position = new Vector2(
                consistCenterX - _parallelRailShadow.Size.X * 0.5f,
                ParallelRailTopY - 8.0f);
        }

        // Locomotive Throttle VFX: billowing white steam + fierce golden furnace cinders + bright headlamp!
        if (_parallelLocoSteam != null && GodotObject.IsInstanceValid(_parallelLocoSteam))
        {
            _parallelLocoSteam.Emitting = true;
            _parallelLocoSteam.InitialVelocityMin = Mathf.Lerp(210.0f, 480.0f, accelFx) * Mathf.Lerp(1.0f, 0.55f, brakeFx);
            _parallelLocoSteam.InitialVelocityMax = Mathf.Lerp(370.0f, 720.0f, accelFx) * Mathf.Lerp(1.0f, 0.60f, brakeFx);
            _parallelLocoSteam.ScaleAmountMin = Mathf.Lerp(0.24f, 0.38f, accelFx);
            _parallelLocoSteam.ScaleAmountMax = Mathf.Lerp(0.54f, 0.84f, accelFx);
            _parallelLocoSteam.Color = new Color(
                Mathf.Lerp(0.88f, 0.98f, accelFx),
                Mathf.Lerp(0.92f, 0.94f, accelFx),
                Mathf.Lerp(0.86f, 0.84f, accelFx),
                Mathf.Lerp(0.32f, 0.54f, accelFx) * Mathf.Lerp(1.0f, 0.48f, brakeFx));
        }

        if (_parallelLocoEmbers != null && GodotObject.IsInstanceValid(_parallelLocoEmbers))
        {
            _parallelLocoEmbers.Emitting = accelFx > 0.20f;
            _parallelLocoEmbers.InitialVelocityMin = Mathf.Lerp(280.0f, 510.0f, accelFx);
            _parallelLocoEmbers.InitialVelocityMax = Mathf.Lerp(480.0f, 820.0f, accelFx);
        }

        if (_parallelLocoHeadlamp != null && GodotObject.IsInstanceValid(_parallelLocoHeadlamp))
        {
            float lampPulse = 0.92f + 0.08f * Mathf.Sin(t * 6.5f);
            float lampAlpha = Mathf.Lerp(0.44f, 0.88f, accelFx) * Mathf.Lerp(1.0f, 0.72f, brakeFx) * lampPulse;
            _parallelLocoHeadlamp.Scale = new Vector2(Mathf.Lerp(1.02f, 1.68f, accelFx), Mathf.Lerp(0.58f, 0.80f, accelFx));
            _parallelLocoHeadlamp.Modulate = new Color(1.0f, 0.88f, 0.52f, lampAlpha);
        }

        ApplyArmedLocomotiveWreckOverride();

        // Decelerating Braking VFX: blazing undercarriage brake-spark showers + white brake steam + molten wheel glows!
        bool brakingActive = brakeFx > 0.16f;
        float bogieLeftX = nearestCarCenterX - ParallelCarWidth * 0.28f;
        float bogieRightX = nearestCarCenterX + ParallelCarWidth * 0.28f;

        if (_parallelBrakeSparksLeft != null && GodotObject.IsInstanceValid(_parallelBrakeSparksLeft))
        {
            _parallelBrakeSparksLeft.Position = new Vector2(bogieLeftX, ParallelRailTopY - 44.0f);
            _parallelBrakeSparksLeft.Emitting = brakingActive;
        }
        if (_parallelBrakeSparksRight != null && GodotObject.IsInstanceValid(_parallelBrakeSparksRight))
        {
            _parallelBrakeSparksRight.Position = new Vector2(bogieRightX, ParallelRailTopY - 44.0f);
            _parallelBrakeSparksRight.Emitting = brakingActive;
        }
        if (_parallelBrakeMistLeft != null && GodotObject.IsInstanceValid(_parallelBrakeMistLeft))
        {
            _parallelBrakeMistLeft.Position = new Vector2(bogieLeftX - 22.0f, ParallelRailTopY - 56.0f);
            _parallelBrakeMistLeft.Emitting = brakingActive;
        }
        if (_parallelBrakeMistRight != null && GodotObject.IsInstanceValid(_parallelBrakeMistRight))
        {
            _parallelBrakeMistRight.Position = new Vector2(bogieRightX - 22.0f, ParallelRailTopY - 56.0f);
            _parallelBrakeMistRight.Emitting = brakingActive;
        }

        float[] glowOffsets =
        [
            nearestCarCenterX - ParallelCarPitch + ParallelCarWidth * 0.28f,
            bogieLeftX,
            bogieRightX,
            nearestCarCenterX + ParallelCarPitch - ParallelCarWidth * 0.28f,
        ];
        for (int g = 0; g < _parallelBrakeGlows.Count && g < glowOffsets.Length; g++)
        {
            Sprite2D glow = _parallelBrakeGlows[g];
            if (!GodotObject.IsInstanceValid(glow))
                continue;
            float flicker = 0.72f + 0.28f * Mathf.Sin(t * 26.0f + g * 3.1f);
            glow.Position = new Vector2(glowOffsets[g], ParallelRailTopY - 46.0f);
            glow.Modulate = new Color(1.0f, 0.44f, 0.12f, brakeFx * 0.78f * flicker);
        }
    }

    private void ConfigureParticlesForPreset(CpuParticles2D? particles, bool isRuined, bool isSnowForest, bool isParallelForest, bool isFront)
    {
        if (particles == null || !GodotObject.IsInstanceValid(particles))
            return;

        float dirX = MotionDirection >= 0.0f ? -1.0f : 1.0f;
        if (isRuined)
        {
            if (isParallelForest)
            {
                // Sunlit cathedral forest pollen & glowing emerald-gold spores drifting across the open wrecked deck!
                particles.Direction = new Vector2(dirX * 0.88f, 0.22f).Normalized();
                particles.Spread = 24.0f;
                particles.Gravity = new Vector2(dirX * 14.0f, 6.0f);
                particles.InitialVelocityMin = isFront ? 72.0f : 56.0f;
                particles.InitialVelocityMax = isFront ? 142.0f : 114.0f;
                particles.ScaleAmountMin = isFront ? 0.011f : 0.009f;
                particles.ScaleAmountMax = isFront ? 0.024f : 0.020f;
                particles.Color = new Color(0.84f, 0.98f, 0.62f, isFront ? 0.42f : 0.56f);
            }
            else if (isSnowForest)
            {
                // Brisk drifting alpine snowflakes & sunlit diamond-frost flurries sweeping across the open wrecked deck!
                particles.Direction = new Vector2(dirX * 0.92f, 0.38f).Normalized();
                particles.Spread = 22.0f;
                particles.Gravity = new Vector2(dirX * 14.0f, 16.0f);
                particles.InitialVelocityMin = isFront ? 84.0f : 64.0f;
                particles.InitialVelocityMax = isFront ? 162.0f : 128.0f;
                particles.ScaleAmountMin = isFront ? 0.010f : 0.008f;
                particles.ScaleAmountMax = isFront ? 0.022f : 0.019f;
                particles.Color = new Color(0.98f, 0.82f, 0.90f, isFront ? 0.44f : 0.58f);
            }
            else
            {
                // Open-air sunlit coastal breeze gliding gently right-to-left across the wrecked deck
                particles.Direction = new Vector2(dirX, 0.14f).Normalized();
                particles.Spread = 16.0f;
                particles.Gravity = new Vector2(dirX * 18.0f, 3.0f);
                particles.InitialVelocityMin = isFront ? 95.0f : 72.0f;
                particles.InitialVelocityMax = isFront ? 175.0f : 138.0f;
                particles.ScaleAmountMin = isFront ? 0.014f : 0.011f;
                particles.ScaleAmountMax = isFront ? 0.028f : 0.024f;
                particles.Color = new Color(0.90f, 0.96f, 1.00f, isFront ? 0.34f : 0.48f);
            }
        }
        else
        {
            // Calm sunlit golden dust motes floating lazily inside the enclosed vintage mahogany carriage
            particles.Direction = new Vector2(dirX * 0.42f, 0.55f).Normalized();
            particles.Spread = 32.0f;
            particles.Gravity = new Vector2(dirX * 3.0f, 4.0f);
            particles.InitialVelocityMin = isFront ? 14.0f : 12.0f;
            particles.InitialVelocityMax = isFront ? 32.0f : 28.0f;
            particles.ScaleAmountMin = isFront ? 0.014f : 0.012f;
            particles.ScaleAmountMax = isFront ? 0.028f : 0.026f;
            particles.Color = isParallelForest
                ? new Color(0.94f, 0.96f, 0.64f, isFront ? 0.36f : 0.50f)
                : (isSnowForest
                    ? new Color(1.00f, 0.84f, 0.58f, isFront ? 0.38f : 0.54f)
                    : new Color(1.00f, 0.95f, 0.80f, isFront ? 0.32f : 0.46f));
        }
    }

    private void ApplyFrameUniforms()
    {
        float t = _deterministicTimeSec ?? _elapsedSec;
        float travel = _deterministicTravelOffset ?? _travelOffset;
        float dir = MotionDirection >= 0.0f ? 1.0f : -1.0f;

        if (_oceanMat != null)
        {
            _oceanMat.SetShaderParameter("time_sec", t);
            _oceanMat.SetShaderParameter("travel_offset", travel);
            _oceanMat.SetShaderParameter("motion_direction", dir);
            if (_currentTheme == TrainBackdropTheme.SparklingBlueSea)
            {
                float voyageOffset = _deterministicTravelOffset != null ? 0.0f : _coastalVoyageOffset;
                _oceanMat.SetShaderParameter("coastal_voyage_offset", voyageOffset);
            }
        }

        if (_interiorMat != null)
        {
            _interiorMat.SetShaderParameter("time_sec", t);
            _interiorMat.SetShaderParameter("travel_offset", travel);
            _interiorMat.SetShaderParameter("motion_direction", dir);
        }

        if (_tyndallBackMat != null)
        {
            _tyndallBackMat.SetShaderParameter("time_sec", t);
            _tyndallBackMat.SetShaderParameter("travel_offset", travel);
            _tyndallBackMat.SetShaderParameter("motion_direction", dir);
        }

        if (_tyndallFrontMat != null)
        {
            _tyndallFrontMat.SetShaderParameter("time_sec", t);
            _tyndallFrontMat.SetShaderParameter("travel_offset", travel);
            _tyndallFrontMat.SetShaderParameter("motion_direction", dir);
        }

        // Subtle, soothing vintage railway carriage micro-rhythm + speed-gear rattle & emergency brake lurch
        float brakeLurchFactor = _deterministicBrakeLurch > 0.001f
            ? _deterministicBrakeLurch
            : (_brakeLurchTimer > 0.0f && _brakeLurchDuration > 0.01f ? _brakeLurchTimer / _brakeLurchDuration : 0.0f);

        if (_carriageMotionRoot != null && _carriageMotionRoot != _bgRoot && GodotObject.IsInstanceValid(_carriageMotionRoot))
        {
            float clampedSpeed = Mathf.Clamp(ScrollSpeed, 0.0f, 3.6f);
            float speedFactor = clampedSpeed <= 1.0f ? clampedSpeed : Mathf.Pow(clampedSpeed, 0.72f);
            float offsetX = 0.0f;
            float offsetY = 0.0f;
            float rotDeg = 0.0f;

            if (EnableCarriageSway && speedFactor > 0.01f)
            {
                // Characteristic gentle vintage train "da-dum ... da-dum" vertical rail-joint impulse (~1.2px at 1.0x, intensifies at Gear 4-5)
                float jointPhase = travel * 1.42f;
                float f = jointPhase - Mathf.Floor(jointPhase);
                float click1 = Mathf.Exp(-Mathf.Pow((f - 0.12f) / 0.045f, 2.0f));
                float click2 = Mathf.Exp(-Mathf.Pow((f - 0.23f) / 0.045f, 2.0f)) * 0.72f;
                float gentleRoll = Mathf.Sin(t * (1.55f + clampedSpeed * 0.45f)) * 0.65f;
                offsetY = ((click1 + click2) * 1.25f + gentleRoll) * speedFactor;
                rotDeg = Mathf.Sin(t * (0.92f + clampedSpeed * 0.30f) + 0.6f) * 0.055f * speedFactor;
            }

            if (brakeLurchFactor > 0.001f)
            {
                float shakeWave = Mathf.Sin((1.0f - brakeLurchFactor) * 28.0f);
                float decay = brakeLurchFactor * brakeLurchFactor;
                offsetX += (-14.0f * brakeLurchFactor + shakeWave * 11.0f * decay);
                offsetY += Mathf.Abs(shakeWave) * 5.5f * decay;
                rotDeg += -0.45f * brakeLurchFactor + shakeWave * 0.22f * decay;
            }

            _carriageMotionRoot.Position = new Vector2(offsetX, offsetY);
            _carriageMotionRoot.RotationDegrees = rotDeg;
            if (_bottomShadowLip != null && GodotObject.IsInstanceValid(_bottomShadowLip))
                _bottomShadowLip.Position = new Vector2(-1382.4f + offsetX * 0.75f, -648.0f + offsetY * 0.85f);
        }

        // Compute boiler overpressure / emergency brake intensity (drives diegetic firebox flare, dynamo lamp flicker,
        // and pressurized boiler valve steam — strictly NO cheap full-screen red color wash!)
        float alarmStrength;
        if (_deterministicAlarmStrength >= 0.0f)
        {
            alarmStrength = Mathf.Clamp(_deterministicAlarmStrength, 0.0f, 1.0f);
        }
        else
        {
            float gearAlarm = _activeSpeedGear >= 5
                ? (0.55f + 0.28f * Mathf.Sin(t * 9.5f))
                : (_activeSpeedGear == 4 ? (0.20f + 0.10f * Mathf.Sin(t * 5.2f)) : 0.0f);
            float flashAlarm = _alarmFlashTimer > 0.0f && _alarmFlashDuration > 0.01f
                ? (_alarmFlashTimer / _alarmFlashDuration) * (0.72f + 0.28f * Mathf.Abs(Mathf.Sin(t * 14.0f)))
                : 0.0f;
            alarmStrength = Mathf.Clamp(Mathf.Max(gearAlarm, flashAlarm), 0.0f, 1.0f);
        }

        // Warm brass sconce wall lamps: stay authentic warm amber-gold; under Redline / Braking they show subtle
        // physical steam-dynamo voltage-dip flicker instead of washing the carriage in cheap red!
        for (int i = 0; i < _lampGlows.Count; i++)
        {
            Sprite2D glow = _lampGlows[i];
            if (!GodotObject.IsInstanceValid(glow) || !glow.Visible)
                continue;
            float baseAlpha = i < _lampBaseAlphas.Count ? _lampBaseAlphas[i] : 0.42f;
            Color baseCol = i < _lampBaseColors.Count ? _lampBaseColors[i] : new Color(1.0f, 0.88f, 0.62f, baseAlpha);
            float flicker = 0.88f
                + 0.08f * Mathf.Sin(t * 2.5f + i * 1.9f)
                + 0.04f * Mathf.Sin(t * 5.8f + i * 3.1f);
            if (alarmStrength > 0.01f)
            {
                float dynamoDip = 1.0f - alarmStrength * (0.16f + 0.14f * Mathf.Abs(Mathf.Sin(t * 18.5f + i * 2.3f)));
                Color warmSurge = new(1.0f, 0.72f, 0.34f, baseAlpha);
                Color blended = baseCol.Lerp(warmSurge, alarmStrength * 0.45f);
                glow.Modulate = new Color(blended.R, blended.G, blended.B, baseAlpha * flicker * dynamoDip);
            }
            else
            {
                glow.Modulate = new Color(baseCol.R, baseCol.G, baseCol.B, baseAlpha * flicker);
            }
        }

        // Live coal-burning firebox pulse, rising embers & overhead brass steam-vent blowdown for LocomotiveCab!
        if (_currentPreset == TrainDamagePreset.LocomotiveCab)
        {
            float gearHeat = _activeSpeedGear >= 0
                ? Mathf.Lerp(0.66f, 1.56f, Mathf.Clamp(_activeSpeedGear / 5.0f, 0.0f, 1.0f))
                : 1.0f;
            float pressureBoost = 1.0f + alarmStrength * 0.28f;
            float fireFlicker = 0.85f
                + 0.09f * Mathf.Sin(t * 7.8f)
                + 0.06f * Mathf.Sin(t * 16.4f + 1.1f);
            float heat = fireFlicker * gearHeat * pressureBoost;

            if (_fireboxGlow != null && GodotObject.IsInstanceValid(_fireboxGlow))
            {
                float g = Mathf.Lerp(0.48f, 0.60f, alarmStrength * 0.50f);
                float b = Mathf.Lerp(0.12f, 0.22f, alarmStrength * 0.50f);
                _fireboxGlow.Modulate = new Color(1.0f, g, b, Mathf.Clamp(0.44f * heat, 0.18f, 0.88f));
            }

            if (_fireboxFloorGlow != null && GodotObject.IsInstanceValid(_fireboxFloorGlow))
            {
                _fireboxFloorGlow.Modulate = new Color(1.0f, 0.44f, 0.12f, Mathf.Clamp(0.24f * heat, 0.08f, 0.48f));
            }

            if (_cabSteamEmbers != null && GodotObject.IsInstanceValid(_cabSteamEmbers))
            {
                float emberSpeed = Mathf.Lerp(0.75f, 1.85f, Mathf.Clamp((_activeSpeedGear >= 0 ? _activeSpeedGear / 5.0f : 0.35f) + alarmStrength * 0.35f, 0.0f, 1.0f));
                _cabSteamEmbers.SpeedScale = emberSpeed;
            }

            if (_cabValveSteam != null && GodotObject.IsInstanceValid(_cabValveSteam))
            {
                bool shouldVent = alarmStrength > 0.06f || _activeSpeedGear >= 3;
                _cabValveSteam.Emitting = shouldVent;
                if (shouldVent)
                {
                    float ventIntensity = Mathf.Clamp(
                        (_activeSpeedGear >= 3 ? (_activeSpeedGear - 2) * 0.22f : 0.0f) + alarmStrength * 0.72f,
                        0.18f, 1.0f);
                    _cabValveSteam.SpeedScale = Mathf.Lerp(0.85f, 1.65f, ventIntensity);
                    _cabValveSteam.Color = new Color(0.95f, 0.92f, 0.88f, Mathf.Lerp(0.18f, 0.44f, ventIntensity));
                }
            }
        }

        if (_propLayer != null && GodotObject.IsInstanceValid(_propLayer) && _propLayer.Visible)
        {
            bool isRuined = _currentPreset == TrainDamagePreset.Ruined;
            bool isOpenDeck = _currentPreset == TrainDamagePreset.OpenDeck;
            bool isOpenAir = isRuined || isOpenDeck;
            bool isSnowForest = _currentTheme == TrainBackdropTheme.SnowyConiferForest;
            bool isParallelForest = _currentTheme == TrainBackdropTheme.ParallelForestTrain;
            var propLight = new JourneyTrainLightingState(
                WindowMask: _activeWindowMask,
                TimeSec: t,
                TravelOffset: travel,
                MotionDirection: dir,
                PoleSpacing: 0.62f,
                HorizonY: isOpenDeck ? 0.533f : 0.472f,
                FloorLightSlopeX: 0.22f,
                IsRuined: isOpenAir,
                SconceY: isOpenAir ? 0.235f : 0.200f,
                SconceGlowStrength: isOpenDeck ? 0.0f : (isRuined ? 0.36f : 0.44f),
                SconceXsA: isOpenDeck
                    ? new Vector4(-1.0f, -1.0f, -1.0f, -1.0f)
                    : (isRuined
                        ? new Vector4(0.216f, -1.0f, -1.0f, -1.0f)
                        : new Vector4(0.166f, 0.333f, 0.500f, 0.666f)),
                SconceXsB: isOpenAir
                    ? new Vector4(-1.0f, -1.0f, -1.0f, -1.0f)
                    : new Vector4(0.833f, -1.0f, -1.0f, -1.0f),
                ForestTheme: isSnowForest ? 1.0f : 0.0f,
                ForestCanopyTex: isParallelForest ? _parallelForestNearTex : (isSnowForest ? _snowForestNearTex : null),
                StoneArchTex: isSnowForest ? _snowForestStoneArchTex : null,
                EmeraldForestTheme: isParallelForest ? 1.0f : 0.0f);
            _propLayer.ApplyTrainLighting(in propLight);
        }

        UpdateParallelTrainVisuals(t, travel, dir);
        UpdateActorMaterials(t, travel, dir);
    }

    private static bool IsSpineBodyValid(MegaSprite? spineBody) =>
        spineBody != null && GodotObject.IsInstanceValid(spineBody.BoundObject);

    private void RefreshActorBindings()
    {
        if (!EnableActorLightIntegration || _actorLightShader == null || _actorShadowShader == null || !IsInsideTree())
            return;

        for (int i = _litActors.Count - 1; i >= 0; i--)
        {
            LitActorBinding b = _litActors[i];
            if (!GodotObject.IsInstanceValid(b.Creature) ||
                !b.Creature.IsInsideTree() ||
                !GodotObject.IsInstanceValid(b.Visuals) ||
                !GodotObject.IsInstanceValid(b.ShadowRect) ||
                !GodotObject.IsInstanceValid(b.ShadowMat) ||
                (b.UsesShader && (!IsSpineBodyValid(b.SpineBody) || b.BodyMat == null || !GodotObject.IsInstanceValid(b.BodyMat))))
            {
                UnbindActor(b);
                _litActors.RemoveAt(i);
            }
        }

        var discovered = new List<NCreature>();
        CollectActiveCreatures(discovered);

        foreach (NCreature creature in discovered)
        {
            if (!GodotObject.IsInstanceValid(creature) || !creature.IsInsideTree())
                continue;

            bool alreadyBound = false;
            foreach (LitActorBinding existing in _litActors)
            {
                if (existing.Creature == creature)
                {
                    alreadyBound = true;
                    break;
                }
            }
            if (alreadyBound)
                continue;

            NCreatureVisuals? visuals = creature.Visuals;
            if (visuals == null || !GodotObject.IsInstanceValid(visuals))
                continue;

            MegaSprite? spineBody = visuals.SpineBody;
            bool spineValid = IsSpineBodyValid(spineBody);
            Material? existingNormal = spineValid ? spineBody!.GetNormalMaterial() : null;
            bool canUseShader = spineValid && existingNormal == null;

            ShaderMaterial? bodyMat = null;
            if (canUseShader)
            {
                bodyMat = new ShaderMaterial
                {
                    Shader = _actorLightShader,
                    ResourceLocalToScene = true,
                };
                if (_activeWindowMask != null)
                    bodyMat.SetShaderParameter("window_mask_a", _activeWindowMask);
                bodyMat.SetShaderParameter("has_mask_b", 0.0f);
                bodyMat.SetShaderParameter("mood_day", 1.0f);
                bodyMat.SetShaderParameter("mood_dusk", 0.0f);
                bodyMat.SetShaderParameter("mood_night", 0.0f);
                bodyMat.SetShaderParameter("ray_vector", new Vector2(0.22f, 0.56f));
                bodyMat.SetShaderParameter("dynamic_ray_active", 0.0f);
                bodyMat.SetShaderParameter("cycle_beam_scale", 0.82f);
                spineBody!.SetNormalMaterial(bodyMat);
            }

            (ColorRect shadowRect, ShaderMaterial shadowMat) = EnsureActorShadow(creature);
            _litActors.Add(new LitActorBinding
            {
                Creature = creature,
                Visuals = visuals,
                SpineBody = spineBody,
                OriginalNormalMaterial = existingNormal,
                BodyMat = bodyMat,
                ShadowRect = shadowRect,
                ShadowMat = shadowMat,
                UsesShader = canUseShader,
            });
        }
    }

    private void UpdateActorMaterials(float t, float travel, float dir)
    {
        if (_litActors.Count == 0 || !IsInsideTree())
            return;

        Viewport? vp = GetViewport();
        Vector2 vpSize = vp?.GetVisibleRect().Size ?? new Vector2(1920.0f, 1080.0f);
        if (vpSize.X < 1.0f || vpSize.Y < 1.0f)
            return;

        Vector2 segUvMin = Vector2.Zero;
        Vector2 segUvSize = Vector2.One;
        if (_interiorPlate != null && GodotObject.IsInstanceValid(_interiorPlate))
        {
            Rect2 rect = _interiorPlate.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, _interiorPlate.Size);
            segUvMin = new Vector2(rect.Position.X / vpSize.X, rect.Position.Y / vpSize.Y);
            segUvSize = new Vector2(Mathf.Max(rect.Size.X / vpSize.X, 0.001f), Mathf.Max(rect.Size.Y / vpSize.Y, 0.001f));
        }

        bool isRuined = _currentPreset == TrainDamagePreset.Ruined;
        bool isOpenDeck = _currentPreset == TrainDamagePreset.OpenDeck;
        bool isOpenAir = isRuined || isOpenDeck;
        bool isLocomotive = _currentPreset == TrainDamagePreset.LocomotiveCab;
        float sconceY = isLocomotive ? 0.313f : (isOpenAir ? 0.235f : 0.200f);
        Vector4 sconceA = isLocomotive
            ? new Vector4(0.100f, 0.263f, 0.426f, 0.589f)
            : (isOpenDeck
                ? new Vector4(-1.0f, -1.0f, -1.0f, -1.0f)
                : (isRuined
                    ? new Vector4(0.216f, -1.0f, -1.0f, -1.0f)
                    : new Vector4(0.166f, 0.333f, 0.500f, 0.666f)));
        Vector4 sconceB = (isOpenAir || isLocomotive)
            ? new Vector4(-1.0f, -1.0f, -1.0f, -1.0f)
            : new Vector4(0.833f, -1.0f, -1.0f, -1.0f);

        for (int i = _litActors.Count - 1; i >= 0; i--)
        {
            LitActorBinding b = _litActors[i];
            if (!GodotObject.IsInstanceValid(b.Creature) ||
                !b.Creature.IsInsideTree() ||
                !GodotObject.IsInstanceValid(b.Visuals))
            {
                UnbindActor(b);
                _litActors.RemoveAt(i);
                continue;
            }

            Vector2 footScreen = b.Creature.GetGlobalTransformWithCanvas().Origin;
            Vector2 centerUv = new(footScreen.X / vpSize.X, (footScreen.Y - 125.0f) / vpSize.Y);
            Vector2 extentUv = new(0.095f, 0.22f);

            // Synced subtle passing telegraph-pole sunlight modulation on combat actors!
            float actorCuvX = (centerUv.X - segUvMin.X) / segUvSize.X;
            float poleWorldX = actorCuvX + travel * dir * 0.85f;
            float poleCell = poleWorldX / 0.62f;
            float poleFrac = poleCell - Mathf.Floor(poleCell);
            float poleDist = Mathf.Abs(poleFrac - 0.5f) * 0.62f;
            float poleSweep = 1.0f - Mathf.Exp(-(poleDist * poleDist) / 0.0016f) * 0.26f;

            if (b.UsesShader &&
                b.BodyMat != null &&
                GodotObject.IsInstanceValid(b.BodyMat) &&
                IsSpineBodyValid(b.SpineBody))
            {
                // Re-assert shader if a temporary vanilla liquid overlay cleared the normal material.
                if (b.SpineBody!.GetNormalMaterial() == null)
                    b.SpineBody.SetNormalMaterial(b.BodyMat);

                b.BodyMat.SetShaderParameter("seg_a_uv_min", segUvMin);
                b.BodyMat.SetShaderParameter("seg_a_uv_size", segUvSize);
                b.BodyMat.SetShaderParameter("actor_center_screen_uv", centerUv);
                b.BodyMat.SetShaderParameter("actor_extent_screen_uv", extentUv);
                b.BodyMat.SetShaderParameter("time_sec", t);
                b.BodyMat.SetShaderParameter("sconce_y", sconceY);
                b.BodyMat.SetShaderParameter("sconce_xs_a", sconceA);
                b.BodyMat.SetShaderParameter("sconce_xs_b", sconceB);
                b.BodyMat.SetShaderParameter("cycle_beam_scale", (isRuined ? 0.72f : 0.88f) * poleSweep);
            }

            if (GodotObject.IsInstanceValid(b.ShadowRect) && GodotObject.IsInstanceValid(b.ShadowMat))
            {
                bool visible = b.Creature.IsVisibleInTree() && b.Visuals.IsVisibleInTree() && b.Creature.Modulate.A > 0.01f;
                b.ShadowRect.Visible = visible;
                if (visible)
                {
                    b.ShadowMat.SetShaderParameter("mood_day", 1.0f);
                    b.ShadowMat.SetShaderParameter("mood_dusk", 0.0f);
                    b.ShadowMat.SetShaderParameter("mood_night", 0.0f);
                    b.ShadowMat.SetShaderParameter("shadow_dir_x", 0.42f);
                    b.ShadowMat.SetShaderParameter("beam_exposure", (isRuined ? 0.80f : 0.62f) * poleSweep);
                    b.ShadowMat.SetShaderParameter("actor_alpha", b.Creature.Modulate.A * b.Visuals.Modulate.A);
                }
            }
        }
    }

    private (ColorRect Rect, ShaderMaterial Mat) EnsureActorShadow(NCreature creature)
    {
        if (creature.GetNodeOrNull<ColorRect>(ActorShadowNodeName) is { } existing &&
            GodotObject.IsInstanceValid(existing) &&
            existing.Material is ShaderMaterial existingMat &&
            GodotObject.IsInstanceValid(existingMat))
        {
            return (existing, existingMat);
        }

        var mat = new ShaderMaterial
        {
            Shader = _actorShadowShader,
            ResourceLocalToScene = true,
        };
        var rect = new ColorRect
        {
            Name = ActorShadowNodeName,
            Material = mat,
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = -1,
            Position = new Vector2(-210.0f, -66.0f),
            Size = new Vector2(420.0f, 152.0f),
            Color = Colors.White,
        };
        creature.AddChild(rect);
        creature.MoveChild(rect, 0);
        return (rect, mat);
    }

    private static void UnbindActor(LitActorBinding b)
    {
        if (b.UsesShader &&
            GodotObject.IsInstanceValid(b.Visuals) &&
            IsSpineBodyValid(b.SpineBody) &&
            ReferenceEquals(b.SpineBody!.GetNormalMaterial(), b.BodyMat))
        {
            b.SpineBody.SetNormalMaterial(b.OriginalNormalMaterial!);
        }

        if (GodotObject.IsInstanceValid(b.ShadowRect))
            b.ShadowRect.QueueFree();
    }

    private void RestoreAndCleanupActorBindings()
    {
        for (int i = 0; i < _litActors.Count; i++)
            UnbindActor(_litActors[i]);
        _litActors.Clear();
    }

    private void CollectActiveCreatures(List<NCreature> results)
    {
        if (NCombatRoom.Instance is { } room && GodotObject.IsInstanceValid(room))
        {
            foreach (NCreature c in room.CreatureNodes)
            {
                if (GodotObject.IsInstanceValid(c) &&
                    c.IsInsideTree() &&
                    !ThingsJourneyPropRegistry.IsPropCreature(c.Entity))
                {
                    results.Add(c);
                }
            }
            if (results.Count > 0)
                return;
        }

        // Fallback for standalone preview scenes / SubViewport probes without NCombatRoom.Instance.
        Node? searchRoot = GetParent();
        if (searchRoot != null &&
            GodotObject.IsInstanceValid(searchRoot) &&
            searchRoot.Name == "BgContainer" &&
            searchRoot.GetParent() is { } bgGrandParent &&
            GodotObject.IsInstanceValid(bgGrandParent))
        {
            searchRoot = bgGrandParent;
        }

        if (searchRoot != null && GodotObject.IsInstanceValid(searchRoot))
            CollectCreaturesRecursive(searchRoot, results);
    }

    private void CollectCreaturesRecursive(Node root, List<NCreature> results)
    {
        if (root == this || root is NJourneyPropLayer)
            return;

        if (root is NCreature creature)
        {
            if (GodotObject.IsInstanceValid(creature) &&
                creature.IsInsideTree() &&
                !ThingsJourneyPropRegistry.IsPropCreature(creature.Entity))
            {
                results.Add(creature);
            }
            return;
        }

        int count = root.GetChildCount();
        for (int i = 0; i < count; i++)
            CollectCreaturesRecursive(root.GetChild(i), results);
    }
}
