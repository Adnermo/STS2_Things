using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Config;
using STS2_Things.Features.JourneyProps;
using STS2_Things.Monsters;

namespace STS2_Things.Visuals;

/// <summary>
/// Dynamic outdoor sky &amp; Tyndall lighting moods for Act 3 "Journey" (征程) corridors.
/// </summary>
public enum JourneySkyMood
{
    Daylight = 0,
    Dusk = 1,
    StarryNight = 2,
}

/// <summary>
/// Structural weathering / ruin tiers for modular Act 3 "Journey" (征程) corridor segments.
/// All tiers share the exact JourneyCorridorSeamSpec and chain seamlessly in any permutation.
/// </summary>
public enum JourneyCorridorDamageTier
{
    Intact = 0,
    LightlyDamaged = 1,
    HeavilyRuined = 2,
}

/// <summary>
/// Modular combat background controller for Act 3 "Journey" (征程) arched corridors.
/// Supports:
///   - Deterministic random selection or smooth crossfading among 3 animated outdoor skies
///     (Daylight sunbeams, Dusk drifting sunset clouds, Starry Night moving starfield).
///   - Window-mask-driven volumetric Tyndall light shafts + floor-projected arch light pools.
///   - Real-time per-pixel actor light integration (SpineSprite world-space Tyndall beam sampling,
///     directional key/shadow body modeling, Architect lantern bounce, and grounded floor cast shadows)
///     so players &amp; monsters physically inhabit the corridor's volumetric light field!
///   - Seamless horizontal chaining and continuous parallax scrolling of arbitrary corridor variants
///     sharing the JourneyCorridorSeamSpec (nominal segment width = 2764.8px, height = 1296.0px).
/// </summary>
[GlobalClass]
public partial class NJourneyCorridorBackground : NThingsCombatBackground
{
    public const float SegmentNominalWidth = 2764.8f;
    public const float SegmentNominalHeight = 1296.0f;

    public static readonly string[] IntactBayLayers =
    [
        "res://scenes/backgrounds/journey_corridor_01/layers/journey_corridor_01_bg_00_a.tscn",
        "res://scenes/backgrounds/journey_corridor_02/layers/journey_corridor_02_bg_00_a.tscn",
    ];

    public static readonly string[] LightlyDamagedBayLayers =
    [
        "res://scenes/backgrounds/journey_corridor_worn_01/layers/journey_corridor_worn_01_bg_00_a.tscn",
        "res://scenes/backgrounds/journey_corridor_worn_02/layers/journey_corridor_worn_02_bg_00_a.tscn",
    ];

    public static readonly string[] HeavilyRuinedBayLayers =
    [
        "res://scenes/backgrounds/journey_corridor_ruined_01/layers/journey_corridor_ruined_01_bg_00_a.tscn",
        "res://scenes/backgrounds/journey_corridor_ruined_02/layers/journey_corridor_ruined_02_bg_00_a.tscn",
    ];

    public const string ArchitectGateBayLayer =
        "res://scenes/backgrounds/journey_architect_gate/layers/journey_architect_gate_bg_00_a.tscn";

    public static readonly string[] AllBayLayers =
    [
        "res://scenes/backgrounds/journey_corridor_01/layers/journey_corridor_01_bg_00_a.tscn",
        "res://scenes/backgrounds/journey_corridor_02/layers/journey_corridor_02_bg_00_a.tscn",
        "res://scenes/backgrounds/journey_corridor_worn_01/layers/journey_corridor_worn_01_bg_00_a.tscn",
        "res://scenes/backgrounds/journey_corridor_worn_02/layers/journey_corridor_worn_02_bg_00_a.tscn",
        "res://scenes/backgrounds/journey_corridor_ruined_01/layers/journey_corridor_ruined_01_bg_00_a.tscn",
        "res://scenes/backgrounds/journey_corridor_ruined_02/layers/journey_corridor_ruined_02_bg_00_a.tscn",
    ];

    public static IReadOnlyList<string> GetBayLayers(JourneyCorridorDamageTier tier) => tier switch
    {
        JourneyCorridorDamageTier.Intact => IntactBayLayers,
        JourneyCorridorDamageTier.LightlyDamaged => LightlyDamagedBayLayers,
        JourneyCorridorDamageTier.HeavilyRuined => HeavilyRuinedBayLayers,
        _ => IntactBayLayers,
    };

    private const string ActorLightingShaderPath = "res://shaders/backgrounds/journey_actor_lighting.gdshader";
    private const string ActorLightingLowPerfShaderPath = "res://shaders/backgrounds/journey_actor_lighting_lowperf.gdshader";
    internal const string TyndallRaysShaderPath = "res://shaders/backgrounds/journey_tyndall_rays.gdshader";
    internal const string TyndallRaysLowPerfShaderPath = "res://shaders/backgrounds/journey_tyndall_rays_lowperf.gdshader";
    private const string ActorShadowShaderPath = "res://shaders/backgrounds/journey_actor_shadow.gdshader";
    private const string StainedGlassPaneShaderPath = "res://shaders/backgrounds/journey_stained_glass_pane.gdshader";
    private const string StainedGlassPaneLowPerfShaderPath = "res://shaders/backgrounds/journey_stained_glass_pane_lowperf.gdshader";
    private const string StainedGlassPane01Path = "res://images/rooms/journey_corridor/stained_glass_pane_01.png";
    private const string StainedGlassPane02Path = "res://images/rooms/journey_corridor/stained_glass_pane_02.png";
    private const string StainedGlassPaneWorn01Path = "res://images/rooms/journey_corridor/stained_glass_pane_worn_01.png";
    private const string StainedGlassLight01Path = "res://images/rooms/journey_corridor/stained_glass_light_01.png";
    private const string StainedGlassLight02Path = "res://images/rooms/journey_corridor/stained_glass_light_02.png";
    private const string StainedGlassLightWorn01Path = "res://images/rooms/journey_corridor/stained_glass_light_worn_01.png";
    private const string VanGoghPanoramaTexPath = "res://images/rooms/imagination_beast/van_gogh_starry_panorama.png";
    private const string VanGoghFlowTexPath = "res://images/rooms/imagination_beast/van_gogh_starry_flow.png";
    private const string VanGoghOilCorridorTexPath = "res://images/rooms/imagination_beast/van_gogh_oil_corridor.png";
    private const string VanGoghCorridorFlowTexPath = "res://images/rooms/imagination_beast/van_gogh_corridor_flow.png";

    // Cached StringName uniform keys eliminate ~100+ per-frame C# -> Godot StringName interop allocations!
    private static readonly StringName ParamMoodDay = "mood_day";
    private static readonly StringName ParamMoodDusk = "mood_dusk";
    private static readonly StringName ParamMoodNight = "mood_night";
    private static readonly StringName ParamDawnCoolBias = "dawn_cool_bias";
    private static readonly StringName ParamTimeSec = "time_sec";
    private static readonly StringName ParamDynamicRayActive = "dynamic_ray_active";
    private static readonly StringName ParamCycleBeamScale = "cycle_beam_scale";
    private static readonly StringName ParamRayVector = "ray_vector";
    private static readonly StringName ParamFloorLightSlopeX = "floor_light_slope_x";
    private static readonly StringName ParamScrollX = "scroll_x";
    private static readonly StringName ParamSkyOccluderMask = "sky_occluder_mask";
    private static readonly StringName ParamHasSkyOccluderMask = "has_sky_occluder_mask";
    private static readonly StringName ParamCelestialCycleActive = "celestial_cycle_active";
    private static readonly StringName ParamCelestialPhase = "celestial_phase";
    private static readonly StringName ParamSunSkyPos = "sun_sky_pos";
    private static readonly StringName ParamSunVisibility = "sun_visibility";
    private static readonly StringName ParamMoonSkyPos = "moon_sky_pos";
    private static readonly StringName ParamMoonVisibility = "moon_visibility";
    private static readonly StringName ParamSolarEclipseActive = "solar_eclipse_active";
    private static readonly StringName ParamSolarEclipseProgress = "solar_eclipse_progress";
    private static readonly StringName ParamVanGoghActive = "van_gogh_active";
    private static readonly StringName ParamVanGoghProgress = "van_gogh_progress";
    private static readonly StringName ParamVanGoghSurge = "van_gogh_surge";
    private static readonly StringName ParamVanGoghTex = "van_gogh_tex";
    private static readonly StringName ParamVanGoghFlow = "van_gogh_flow";
    private static readonly StringName ParamVanGoghOilCorridor = "van_gogh_oil_corridor";
    private static readonly StringName ParamVanGoghCorridorFlow = "van_gogh_corridor_flow";
    private static readonly StringName ParamVanGoghHasTex = "van_gogh_has_tex";
    private static readonly StringName ParamPrevStyleCorridor = "prev_style_corridor";
    private static readonly StringName ParamPrevStyleFlow = "prev_style_flow";
    private static readonly StringName ParamPrevStyleSkyTex = "prev_style_sky_tex";
    private static readonly StringName ParamPrevStyleSkyFlow = "prev_style_sky_flow";
    private static readonly StringName ParamPrevStyleHasTex = "prev_style_has_tex";
    private static readonly StringName ParamStyleTargetTint = "style_target_tint";
    private static readonly StringName ParamStylePrevTint = "style_prev_tint";
    private static readonly StringName ParamStyleFlowSpeed = "style_flow_speed";
    private static readonly StringName ParamStylePrevFlowSpeed = "style_prev_flow_speed";
    private static readonly StringName ParamStyleMotionMode = "style_motion_mode";
    private static readonly StringName ParamStylePrevMotionMode = "style_prev_motion_mode";
    private static readonly StringName ParamStyleFullWorld = "style_full_world";
    private static readonly StringName ParamStylePrevFullWorld = "style_prev_full_world";
    private static readonly StringName ParamStyleWaveActive = "style_wave_active";
    private static readonly StringName ParamStyleWaveProgress = "style_wave_progress";
    private static readonly StringName ParamStyleWaveOrigin = "style_wave_origin";
    private static readonly StringName ParamStyleWaveCrestColor = "style_wave_crest_color";
    private static readonly StringName ParamStyleWaveGlowColor = "style_wave_glow_color";
    private static readonly StringName ParamStyleWaveSdfMode = new("style_wave_sdf_mode");
    private static readonly StringName ParamStyleBeamTintA = "style_beam_tint_a";
    private static readonly StringName ParamStyleBeamTintB = "style_beam_tint_b";
    private static readonly StringName ParamStyleActorShadowTint = "style_actor_shadow_tint";
    private static readonly StringName ParamStyleActorKeyTint = "style_actor_key_tint";
    private static readonly StringName ParamStyleActorRimTint = "style_actor_rim_tint";
    private static readonly StringName ParamStyleFloorShadowTint = "style_floor_shadow_tint";
    private static readonly StringName ParamWindowMask = "window_mask";
    private static readonly StringName ParamWindowMaskA = "window_mask_a";
    private static readonly StringName ParamWindowMaskB = "window_mask_b";
    private static readonly StringName ParamHasMaskB = "has_mask_b";
    private static readonly StringName ParamHasLeftMask = "has_left_mask";
    private static readonly StringName ParamHasRightNeighbor = "has_right_neighbor";
    private static readonly StringName ParamLeftWindowMask = "left_window_mask";
    private static readonly StringName ParamRightWindowMask = "right_window_mask";
    private static readonly StringName ParamSegAUvMin = "seg_a_uv_min";
    private static readonly StringName ParamSegAUvSize = "seg_a_uv_size";
    private static readonly StringName ParamSegBOffsetX = "seg_b_offset_x";
    private static readonly StringName ParamActorCenterScreenUv = "actor_center_screen_uv";
    private static readonly StringName ParamActorExtentScreenUv = "actor_extent_screen_uv";
    private static readonly StringName ParamSconceY = "sconce_y";
    private static readonly StringName ParamSconceXsA = "sconce_xs_a";
    private static readonly StringName ParamSconceXsB = "sconce_xs_b";
    private static readonly StringName ParamBeamExposure = "beam_exposure";
    private static readonly StringName ParamActorAlpha = "actor_alpha";
    private static readonly StringName ParamShadowDirX = "shadow_dir_x";
    private static readonly StringName ParamShadowCycleScale = "shadow_cycle_scale";
    private static readonly StringName ParamStainedGlassLight = "stained_glass_light";
    private static readonly StringName ParamStainedGlassLightA = "stained_glass_light_a";
    private static readonly StringName ParamStainedGlassLightB = "stained_glass_light_b";
    private static readonly StringName ParamStainedGlassStrength = "stained_glass_strength";
    private static readonly StringName ParamRefractPulse = "refract_pulse";
    private static readonly StringName ParamUvRect = "uv_rect";
    private static readonly StringName ParamRealismNoiseLut = "realism_noise_lut";
    private static readonly StringName ParamRealismHasNoiseLut = "realism_has_noise_lut";
    private static readonly StringName ParamRayIntensity = "ray_intensity";

    [Export]
    public JourneySkyMood InitialMood { get; set; } = JourneySkyMood.Daylight;

    [Export]
    public bool RandomizeMoodOnReady { get; set; } = true;

    [Export]
    public bool AutoCycleMoods { get; set; } = false;

    [Export]
    public float AutoCycleHoldSeconds { get; set; } = 22.0f;

    [Export]
    public float AutoCycleFadeSeconds { get; set; } = 4.5f;

    [Export]
    public bool EnableCelestialCycle { get; set; } = true;

    [Export]
    public float CelestialCycleDurationSeconds { get; set; } = 28.0f;

    [Export]
    public bool EnableActorLightIntegration { get; set; } = true;

    [Export]
    public bool EnableStainedGlassWindows { get; set; } = false;

    private sealed class ActorLightBinding
    {
        public required ulong CreatureInstanceId { get; init; }
        public required NCreature Creature { get; init; }
        public required NCreatureVisuals Visuals { get; init; }
        public MegaSprite? SpineBody { get; init; }
        public Material? OriginalNormalMaterial { get; init; }
        public Color OriginalModulate { get; init; }
        public ShaderMaterial? ActorShaderMaterial { get; init; }
        public ColorRect? FloorShadowRect { get; set; }
        public ShaderMaterial? FloorShadowMaterial { get; set; }
        public bool UsesShader { get; init; }
        public SegmentMaskInfo? LastSegA { get; set; }
        public SegmentMaskInfo? LastSegB { get; set; }
        public bool HasSegB { get; set; }
        public float LastSegBOffset { get; set; }
        public bool HasSegAUv { get; set; }
        public Vector2 LastSegAMinUv { get; set; }
        public Vector2 LastSegASizeUv { get; set; }
        public bool HasActorUv { get; set; }
        public Vector2 LastCenterUv { get; set; }
        public Vector2 LastExtentUv { get; set; }
        public bool HasShadowLayout { get; set; }
        public Vector2 LastShadowPos { get; set; }
        public Vector2 LastShadowSize { get; set; }
        public bool HasActorAlpha { get; set; }
        public float LastActorAlpha { get; set; }
        public int LastLitLanternGroups { get; set; } = -1;
        public bool HasActorLightingCache { get; set; }
        public float LastWd { get; set; }
        public float LastWk { get; set; }
        public float LastWn { get; set; }
        public float LastDawnCool { get; set; }
        public float LastTimeSec { get; set; }
        public Vector2 LastRay { get; set; }
        public float LastDynamicFlag { get; set; }
        public float LastBeamScale { get; set; }
        public float LastVgProg { get; set; }
        public float LastVgSurge { get; set; }
        public Vector3 LastActorShadowTint { get; set; }
        public Vector3 LastActorKeyTint { get; set; }
        public Vector3 LastActorRimTint { get; set; }
        public float LastStainStrength { get; set; }
        public float LastRefractPulse { get; set; }
        public Texture2D? LastActorWindowMaskA { get; set; }
        public Texture2D? LastActorWindowMaskB { get; set; }
        public Texture2D? LastActorStainLightA { get; set; }
        public Texture2D? LastActorStainLightB { get; set; }
        public bool HasShadowLightingCache { get; set; }
        public float LastShadowWd { get; set; }
        public float LastShadowWk { get; set; }
        public float LastShadowWn { get; set; }
        public float LastShadowVgProg { get; set; }
        public Vector3 LastFloorShadowTint { get; set; }
        public float LastShadowDirX { get; set; }
        public float LastShadowCycleScale { get; set; }
    }

    private sealed class SyncedMaterialCache
    {
        public bool BindSkyStyleTextures { get; init; } = true;
        public bool BindCorridorStyleTextures { get; init; } = true;
        public bool Initialized { get; set; }
        public bool RealismLutBound { get; set; }
        public float Wd { get; set; }
        public float Wk { get; set; }
        public float Wn { get; set; }
        public float DawnCool { get; set; }
        public float TimeSec { get; set; }
        public float DynamicFlag { get; set; }
        public float BeamScale { get; set; }
        public Vector2 Ray { get; set; }
        public float FloorSlopeX { get; set; }
        public float VgProg { get; set; }
        public float VgSurge { get; set; }
        public float VgHasTex { get; set; }
        public float PrevHasTex { get; set; }
        public Vector3 StyleTargetTint { get; set; }
        public Vector3 StylePrevTint { get; set; }
        public float StyleFlowSpeed { get; set; }
        public float StylePrevFlowSpeed { get; set; }
        public float StyleMotionMode { get; set; }
        public float StylePrevMotionMode { get; set; }
        public float StyleFullWorld { get; set; }
        public float StylePrevFullWorld { get; set; }
        public float StyleWaveActive { get; set; }
        public float StyleWaveProgress { get; set; }
        public float StyleWaveSdfMode { get; set; }
        public Vector2 StyleWaveOrigin { get; set; }
        public Vector3 StyleWaveCrest { get; set; }
        public Vector3 StyleWaveGlow { get; set; }
        public Vector3 StyleBeamA { get; set; }
        public Vector3 StyleBeamB { get; set; }
        public float StainedStrength { get; set; }
        public float RefractPulse { get; set; }
    }

    private sealed class StainedPaneMaterialCache
    {
        public bool Initialized { get; set; }
        public float Wd { get; set; }
        public float Wk { get; set; }
        public float Wn { get; set; }
        public float TimeSec { get; set; }
        public float DynamicFlag { get; set; }
        public Vector2 SunPos { get; set; }
        public float SunVis { get; set; }
        public Vector2 MoonPos { get; set; }
        public float MoonVis { get; set; }
        public float StainedStrength { get; set; }
        public float RefractPulse { get; set; }
    }

    private sealed class SkyMaterialCache
    {
        public bool Initialized { get; set; }
        public float ScrollNorm { get; set; }
        public float DynamicFlag { get; set; }
        public float Phase { get; set; }
        public Vector2 SunPos { get; set; }
        public float SunVis { get; set; }
        public Vector2 MoonPos { get; set; }
        public float MoonVis { get; set; }
        public float EclipseActive { get; set; }
        public float EclipseProg { get; set; }
        public float VgActive { get; set; }
        public float VgProg { get; set; }
        public float VgSurge { get; set; }
        public float VgHasTex { get; set; }
        public float PrevHasTex { get; set; }
        public Vector3 StyleSkyTargetTint { get; set; }
        public Vector3 StyleSkyPrevTint { get; set; }
        public float StyleFlowSpeed { get; set; }
        public float StylePrevFlowSpeed { get; set; }
        public float StyleMotionMode { get; set; }
        public float StylePrevMotionMode { get; set; }
        public float StyleFullWorld { get; set; }
        public float StylePrevFullWorld { get; set; }
        public float StyleWaveActive { get; set; }
        public float StyleWaveProgress { get; set; }
        public float StyleWaveSdfMode { get; set; }
        public Vector2 StyleWaveOrigin { get; set; }
        public Vector3 StyleWaveCrest { get; set; }
        public Vector3 StyleWaveGlow { get; set; }
        public Texture2D? SkyOccluder { get; set; }
        public float HasSkyOccluder { get; set; }
    }

    private sealed class MoodNodeEntry
    {
        public required CanvasItem Node { get; init; }
        public required CpuParticles2D[] Particles { get; init; }
        public required float AlphaScale { get; init; }
        public bool IsStarGlints { get; init; }
    }

    private sealed class FrontVeilTextureCache
    {
        public CanvasItem? VeilNode { get; set; }
        public Texture2D? LastStainedGlassLight { get; set; }
        public Texture2D? LastWindowMask { get; set; }
    }

    private sealed class SegmentMaskInfo
    {
        public required TextureRect InteriorRect { get; init; }
        public ShaderMaterial? InteriorMaterial { get; init; }
        public Texture2D? WindowMask { get; set; }
        public string WindowMaskPath { get; init; } = string.Empty;
        public bool WindowMaskMissing { get; set; }
        public float SconceY { get; init; } = 0.299f;
        public Vector4 BaseSconceXsA { get; init; } = new(0.223f, 0.277f, 0.473f, 0.527f);
        public Vector4 BaseSconceXsB { get; init; } = new(0.723f, 0.777f, -1f, -1f);
        public Vector2 RayVector { get; init; } = new(0.24f, 0.56f);
        public int LastAppliedLitGroups { get; set; } = -1;
        public string VariantTag { get; init; } = "01";
        public ShaderMaterial? TyndallBackMaterial { get; init; }
        public Texture2D? StainedGlassLight { get; set; }
        public TextureRect? StainedGlassPaneNode { get; set; }
        public ShaderMaterial? StainedGlassPaneMaterial { get; set; }
        public bool StainedGlassLightMissing { get; set; }
        public bool StainedGlassPaneMissing { get; set; }
        public bool StainedGlassBound { get; set; }

        public Vector4 GetMaskedSconceXsA(int litGroups) => new(
            litGroups >= 1 ? BaseSconceXsA.X : -1.0f,
            litGroups >= 1 ? BaseSconceXsA.Y : -1.0f,
            litGroups >= 2 ? BaseSconceXsA.Z : -1.0f,
            litGroups >= 2 ? BaseSconceXsA.W : -1.0f);

        public Vector4 GetMaskedSconceXsB(int litGroups) => new(
            litGroups >= 3 ? BaseSconceXsB.X : -1.0f,
            litGroups >= 3 ? BaseSconceXsB.Y : -1.0f,
            litGroups >= 3 ? BaseSconceXsB.Z : -1.0f,
            litGroups >= 3 ? BaseSconceXsB.W : -1.0f);
    }

    private readonly List<ShaderMaterial> _syncedMaterials = new();
    private readonly List<SyncedMaterialCache> _syncedMaterialCaches = new();
    private readonly List<ShaderMaterial> _frontVeilMaterials = new();
    private readonly List<FrontVeilTextureCache> _frontVeilTextureCaches = new();
    private readonly List<ShaderMaterial> _stainedGlassPaneMaterials = new();
    private readonly List<StainedPaneMaterialCache> _stainedPaneCaches = new();
    private readonly List<MoodNodeEntry> _dayOnlyNodes = new();
    private readonly List<MoodNodeEntry> _duskOnlyNodes = new();
    private readonly List<MoodNodeEntry> _nightOnlyNodes = new();
    private readonly List<(CanvasItem Node, int Group, Vector2 BaseScale)> _lanternEntries = new();
    private readonly List<CpuParticles2D> _dustMotes = new();
    private readonly List<Control> _chainSegments = new();
    private readonly List<SegmentMaskInfo> _activeSegmentMasks = new();
    private readonly Dictionary<ShaderMaterial, (Vector4 A, Vector4 B)> _baseSconceCoords = new();
    private readonly Dictionary<ShaderMaterial, float> _baseSconceY = new();
    private readonly Dictionary<ShaderMaterial, Texture2D> _savedWindowMasks = new();
    private readonly List<CanvasItem> _skyBackdropNodes = new();
    private readonly List<(CanvasItem Node, ShaderMaterial Mat, float BaseRayIntensity)> _tyndallNodes = new();
    private readonly Dictionary<NCreature, ActorLightBinding> _actorBindings = new();
    private readonly Dictionary<Creature, float> _actorShadowAlphaOverrides = new();
    private readonly HashSet<ulong> _fallbackTintedActorIds = new();
    private readonly List<NCreature> _actorScanBuffer = new();
    private readonly List<NCreature> _staleActors = new();

    private ShaderMaterial? _skyMaterial;
    private bool _skyMaterialInSynced;
    private readonly SkyMaterialCache _skyCache = new();
    private bool _hasMoteTintCache;
    private Color _lastMoteTint;
    private Control? _segmentContainer;
    private Control? _foregroundSegmentContainer;
    private Control? _actorShadowHost;
    private const string BaseCorridorLightingShaderPath = "res://shaders/backgrounds/journey_corridor_lighting_base.gdshader";
    private const string BaseCorridorLightingLowPerfShaderPath = "res://shaders/backgrounds/journey_corridor_lighting_base_lowperf.gdshader";
    internal const string FullCorridorLightingShaderPath = "res://shaders/backgrounds/journey_corridor_lighting.gdshader";
    internal const string SteadyStarryCorridorShaderPath = "res://shaders/backgrounds/journey_corridor_steady_starry.gdshader";
    internal const string SteadyArtCorridorShaderPath = "res://shaders/backgrounds/journey_corridor_steady_art.gdshader";
    internal const string SteadyRealismCorridorShaderPath = "res://shaders/backgrounds/journey_corridor_steady_realism.gdshader";
    internal const string WaveArtCorridorShaderPath = "res://shaders/backgrounds/journey_corridor_wave_art.gdshader";
    internal const string MobileCorridorLightingShaderPath = "res://shaders/backgrounds/journey_corridor_lighting_mobile.gdshader";
    internal const string SteadyMobileCorridorShaderPath = "res://shaders/backgrounds/journey_corridor_steady_mobile.gdshader";
    internal const string RealismNoiseLutTexPath = "res://images/rooms/imagination_beast/realism_noise_lut.png";
    private const string BaseSkyBackdropShaderPath = "res://shaders/backgrounds/journey_sky_backdrop_base.gdshader";
    private const string BaseSkyBackdropLowPerfShaderPath = "res://shaders/backgrounds/journey_sky_backdrop_base_lowperf.gdshader";
    internal const string FullSkyBackdropShaderPath = "res://shaders/backgrounds/journey_sky_backdrop.gdshader";
    internal const string SteadyStarrySkyBackdropShaderPath = "res://shaders/backgrounds/journey_sky_backdrop_steady_starry.gdshader";
    internal const string MobileSkyBackdropShaderPath = "res://shaders/backgrounds/journey_sky_backdrop_mobile.gdshader";

    private enum CorridorShaderBucket
    {
        BaseOrUnset,
        Mobile,
        SteadyMobile,
        WaveTransition,
        WaveArt,
        SteadyStarry,
        SteadyArt,
        SteadyRealism,
    }

    private enum SkyShaderBucket
    {
        BaseOrUnset,
        Mobile,
        FullSky,
        SteadyStarry,
    }

    private static bool _forceLightweightImaginationShadersForProbe;
    private static bool _loggedMobileImaginationShader;

    /// <summary>
    /// Probe-only override allowing desktop <c>gl_compatibility</c> regressions to exercise the
    /// lightweight mobile Imagination Beast shader &amp; lazy stage-mounting path without modifying platform detection.
    /// </summary>
    public static bool ForceLightweightImaginationShadersForProbe
    {
        get => _forceLightweightImaginationShadersForProbe;
        set
        {
            if (_forceLightweightImaginationShadersForProbe == value)
                return;
            _forceLightweightImaginationShadersForProbe = value;
            ThingsPerfProfile.NotifyIfEffectiveStateChanged();
        }
    }

    /// <summary>
    /// Returns <see langword="true"/> only on real mobile hardware (Android/iOS or mobile tile GPU
    /// adapters) or when <see cref="ForceLightweightImaginationShadersForProbe"/> is enabled. Desktop
    /// Low-Perf mode (<see cref="ThingsPerfProfile.IsLowPerfEnabled"/>) uses optimized desktop shaders
    /// instead of the mobile shader bucket while still skipping <c>BackBufferCopy</c> CRT passes.
    /// </summary>
    public static bool IsMobileRuntime() =>
        ThingsPerfProfile.IsMobileHardware() || ForceLightweightImaginationShadersForProbe;

    private static string TryGetVideoAdapterName() => ThingsPerfProfile.TryGetVideoAdapterName();

    private Shader? _actorLightingShader;
    private Shader? _actorLightingLowPerfShader;
    private Shader? _actorShadowShader;
    private bool _subscribedPerfProfile;
    private bool _subscribedCombatEvents;
    private float _actorScanCooldown;
    private bool _actorScanDirty = true;
    private Shader? _stainedGlassPaneShader;
    private Shader? _fullCorridorLightingShader;
    private Shader? _steadyStarryCorridorShader;
    private Shader? _steadyArtCorridorShader;
    private Shader? _steadyRealismCorridorShader;
    private Shader? _waveArtCorridorShader;
    private Shader? _fullSkyBackdropShader;
    private Shader? _steadyStarrySkyBackdropShader;
    private Shader? _mobileCorridorLightingShader;
    private Shader? _steadyMobileCorridorShader;
    private Shader? _mobileSkyBackdropShader;
    private CorridorShaderBucket _corridorShaderBucket = CorridorShaderBucket.BaseOrUnset;
    private SkyShaderBucket _skyShaderBucket = SkyShaderBucket.BaseOrUnset;
    private bool _paramsDirty = true;
    private bool _needsTexRebindOnNextApply;
    private bool _hasVisibleAnimatedLanterns;
    private float _cachedLanternStrength;
    private float _cachedOilFlickerBlend;
    private float _cachedWd = 1f;
    private float _cachedWk;
    private float _cachedWn;
    private float _cachedDawnCoolBias;
    private float _cachedVgActiveProg;
    private float _cachedVgActiveSurge;
    private float _cachedStyleMotionModeF;
    private float _cachedStylePrevMotionModeF;
    private Vector2 _cachedActiveRay = new(0.24f, 0.56f);
    private float _cachedDynamicFlag;
    private float _cachedCorridorBeamScale = 1f;
    private float _cachedShadowDirX = 0.58f;
    private Vector3 _cachedStyleActorShadowVec;
    private Vector3 _cachedStyleActorKeyVec;
    private Vector3 _cachedStyleActorRimVec;
    private Vector3 _cachedStyleFloorShadowVec;
    private Vector2 _lastCachedVpSize;
    private float _lastCachedRectScrollPx;
    private int _lastCachedSegCount = -1;
    private Transform2D _lastCachedSelfGlobalTransform;
    private bool _segmentRectsDirty = true;
    private SegmentMaskInfo? _cachedSegA;
    private SegmentMaskInfo? _cachedSegB;
    private Vector2 _cachedSegAMinUv;
    private Vector2 _cachedSegASizeUv;
    private float _cachedSegBOffset = 1.0f;
    private Transform2D _cachedShadowHostInv = Transform2D.Identity;
    private Texture2D? _realismNoiseLutTex;
    private bool _realismNoiseLutMissing;
    private bool _imaginationStyleRuntimeReady;
    private Control? _theatreTargetSegment;
    private TextureRect? _theatreTargetInterior;
    private readonly Dictionary<string, Texture2D> _styleTexCache = new(StringComparer.Ordinal);
    private readonly HashSet<string> _threadedStyleTexRequests = new(StringComparer.Ordinal);
    private readonly HashSet<string> _threadedLowPerfKeepPaths = new(StringComparer.Ordinal);
    private ImaginationCorridorStyleSpec _activeImaginationStyle = ImaginationCorridorStyleSpec.StarryNight;
    private ImaginationCorridorStyleSpec _boundActiveStyle = ImaginationCorridorStyleSpec.StarryNight;
    private ImaginationCorridorStyleSpec _previousImaginationStyle = ImaginationCorridorStyleSpec.StarryNight;
    private Texture2D? _vanGoghPanoramaTex;
    private Texture2D? _vanGoghFlowTex;
    private Texture2D? _vanGoghOilCorridorTex;
    private Texture2D? _vanGoghCorridorFlowTex;
    private Texture2D? _prevStylePanoramaTex;
    private Texture2D? _prevStyleFlowTex;
    private Texture2D? _prevStyleCorridorTex;
    private Texture2D? _prevStyleCorridorFlowTex;
    private bool _vanGoghTexturesBound;
    private bool _everBoundVanGoghTextures;
    private bool _prevStyleTexturesBound;
    private bool _styleWaveActive;
    private float _styleWaveProgress;
    private float _styleWaveElapsed;
    private float _styleWaveDuration;
    private int _styleWaveSdfMode;
    private float? _deathFlashbackCrtCap;
    private bool _inLowPerfDeathFlashback;
    private bool _inLiveDeathFlashback;
    private Vector2 _styleWaveOrigin = new(0.65f, 0.50f);

    private Vector3 _currentWeights = new(1f, 0f, 0f);
    private Vector3 _targetWeights = new(1f, 0f, 0f);
    private Vector3 _fadeStartWeights = new(1f, 0f, 0f);
    private float _fadeDuration;
    private float _fadeElapsed;

    private JourneySkyMood _activeMood = JourneySkyMood.Daylight;
    private float _elapsedTime;
    private float _cycleTimer;
    private float? _deterministicTimeOverride;
    private float? _deterministicPhaseOverride;
    private float _celestialPhase = 0.25f;
    private bool _celestialTargetLocked;
    private float _celestialGlideStartPhase = 0.25f;
    private float _celestialGlideDelta;
    private float _targetCelestialPhase = 0.25f;
    private float _celestialGlideDuration;
    private float _celestialGlideElapsed;
    private float _scrollPx;
    private bool _hasExplicitMood;
    private int _litLanternGroupCount = 3;
    private float _currentEclipseProgress;
    private float _targetEclipseProgress;
    private float _fadeStartEclipseProgress;
    private float _eclipseFadeDuration;
    private float _eclipseFadeElapsed;
    private float _currentVanGoghProgress;
    private float _targetVanGoghProgress;
    private float _fadeStartVanGoghProgress;
    private float _vanGoghFadeDuration;
    private float _vanGoghFadeElapsed;
    private float _currentVanGoghSurge;
    private float _vanGoghSurgeDecayDuration;
    private float _vanGoghSurgeDecayElapsed;
    private float _vanGoghSurgeStart;
    private float _stainedGlassStrength;
    private float _targetStainedGlassStrength;
    private float _fadeStartStainedGlassStrength;
    private float _stainedGlassFadeDuration;
    private float _stainedGlassFadeElapsed;
    private float _refractPulse;
    private float _refractPulseStart;
    private float _refractPulseDecayDuration;
    private float _refractPulseDecayElapsed;

    public JourneySkyMood ActiveMood => _activeMood;
    public float CelestialPhase => _celestialPhase;
    public bool CelestialTargetLocked => _celestialTargetLocked;
    public float TargetCelestialPhase => _targetCelestialPhase;
    public Vector2 CurrentRayVector { get; private set; } = new(0.24f, 0.56f);
    public float CurrentShadowDirX { get; private set; } = 0.58f;
    public float ScrollPixels => _scrollPx;
    public int LitActorCount => _actorBindings.Count;
    public int LitLanternGroupCount { get; private set; } = 3;
    public bool SolarEclipseActive { get; private set; }
    public float SolarEclipseProgress { get; private set; }
    public bool VanGoghSkyActive { get; private set; }
    public float VanGoghSkyProgress { get; private set; }
    public float VanGoghSkyCurrentProgress => _currentVanGoghProgress;
    public float VanGoghSkySurge => _currentVanGoghSurge;
    public ImaginationCorridorStyleSpec ActiveImaginationStyle => _activeImaginationStyle;
    internal bool IsDeterministicTimeActive => _deterministicTimeOverride.HasValue;
    public string ActiveImaginationStyleId => _activeImaginationStyle.StyleId;
    public string PreviousImaginationStyleId => _previousImaginationStyle.StyleId;
    public bool StyleWaveActive => _styleWaveActive;
    public float StyleWaveProgress => _styleWaveProgress;
    public Vector2 StyleWaveOrigin => _styleWaveOrigin;
    public bool StainedGlassWindowsActive => EnableStainedGlassWindows || _stainedGlassStrength > 0.001f;
    public float StainedGlassStrength => _stainedGlassStrength;
    public float StainedGlassRefractPulse => _refractPulse;
    public NJourneyPropLayer? PropLayer => _propLayer;
    public NCollageTheatreStage CollageTheatreStage => _collageTheatreStage ??= new();
    public NPicassoTheatreStage PicassoTheatreStage => _picassoTheatreStage ??= new();
    public NInkWashTheatreStage InkWashTheatreStage => _inkWashTheatreStage ??= new();
    public NAeroTheatreStage AeroTheatreStage => _aeroTheatreStage ??= new();
    public NMaximalistTheatreStage MaximalistTheatreStage => _maximalistTheatreStage ??= new();
    public NAsciiTheatreStage AsciiTheatreStage => _asciiStage ??= new();
    public NAsciiTheatreStage? AsciiStage => _asciiStage;
    public NAsciiCrtScreenOverlay? AsciiCrtOverlay => _asciiCrtOverlay;
    public NAsciiCrtLowPerfFrameOverlay? AsciiCrtLowPerfFrameOverlay => _asciiCrtLowPerfOverlay;
    public float AsciiCrtIntensity => ThingsPerfProfile.IsLowPerfEnabled
        ? (IsValidObject(_asciiCrtLowPerfOverlay) ? _asciiCrtLowPerfOverlay!.Intensity : 0f)
        : (IsValidObject(_asciiCrtOverlay) ? _asciiCrtOverlay!.CrtIntensity : 0f);
    public NRealismTheatreStage RealismTheatreStage => _realismTheatreStage ??= new();

    private NJourneyPropLayer? _propLayer;
    private NCollageTheatreStage? _collageTheatreStage;
    private NPicassoTheatreStage? _picassoTheatreStage;
    private NInkWashTheatreStage? _inkWashTheatreStage;
    private NAeroTheatreStage? _aeroTheatreStage;
    private NMaximalistTheatreStage? _maximalistTheatreStage;
    private NAsciiTheatreStage? _asciiStage;
    private NRealismTheatreStage? _realismTheatreStage;
    private NAsciiCrtScreenOverlay? _asciiCrtOverlay;
    private NAsciiCrtLowPerfFrameOverlay? _asciiCrtLowPerfOverlay;

    public override void _Ready()
    {
        base._Ready();

        if (EnableStainedGlassWindows)
        {
            _stainedGlassStrength = 1.0f;
            _targetStainedGlassStrength = 1.0f;
            _fadeStartStainedGlassStrength = 1.0f;
        }

        if (GetNodeOrNull<Control>("Layer_00") is { } backLayer)
            backLayer.ZIndex = -2;
        if (GetNodeOrNull<Control>("Foreground") is { } foreground)
            foreground.ZIndex = 3;

        if (!_subscribedPerfProfile)
        {
            _subscribedPerfProfile = true;
            ThingsPerfProfile.Changed += OnPerfProfileChanged;
        }
        if (!_subscribedCombatEvents && CombatManager.Instance != null)
        {
            _subscribedCombatEvents = true;
            CombatManager.Instance.CreaturesChanged += OnCombatCreaturesChanged;
        }

        _paramsDirty = true;
        _segmentRectsDirty = true;
        DiscoverSceneBindings();

        if (!_hasExplicitMood && !_celestialTargetLocked && !_deterministicPhaseOverride.HasValue)
        {
            if (EnableCelestialCycle)
            {
                _celestialPhase = PickDeterministicStartPhase();
                ApplyAllParameters();
            }
            else
            {
                JourneySkyMood mood = RandomizeMoodOnReady ? PickDeterministicMood() : InitialMood;
                SetMood(mood, instant: true);
            }
        }
        else
        {
            ApplyAllParameters();
        }

        Callable.From(RefreshBindingsAndApply).CallDeferred();
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        _paramsDirty = true;
        _segmentRectsDirty = true;
    }

    public override void _ExitTree()
    {
        if (_subscribedPerfProfile)
        {
            _subscribedPerfProfile = false;
            ThingsPerfProfile.Changed -= OnPerfProfileChanged;
        }
        if (_subscribedCombatEvents && CombatManager.Instance != null)
        {
            _subscribedCombatEvents = false;
            CombatManager.Instance.CreaturesChanged -= OnCombatCreaturesChanged;
        }
        _actorScanCooldown = 0f;
        _actorScanDirty = true;
        _deathFlashbackCrtCap = null;
        _inLowPerfDeathFlashback = false;
        _inLiveDeathFlashback = false;
        _everBoundVanGoghTextures = false;
        _boundActiveStyle = ImaginationCorridorStyleSpec.StarryNight;
        _threadedLowPerfKeepPaths.Clear();
        DrainLoadedThreadedStyleTextures(cacheCompleted: false);
        _threadedStyleTexRequests.Clear();
        _actorShadowAlphaOverrides.Clear();
        if (IsValidObject(_asciiCrtOverlay))
            _asciiCrtOverlay!.SetIntensity(0f, 0f);
        if (IsValidObject(_asciiCrtLowPerfOverlay))
            _asciiCrtLowPerfOverlay!.SetIntensity(0f);
        _collageTheatreStage?.Reset();
        _picassoTheatreStage?.Reset();
        _inkWashTheatreStage?.Reset();
        _aeroTheatreStage?.Reset();
        _maximalistTheatreStage?.Reset();
        _asciiStage?.Reset();
        _realismTheatreStage?.Reset();
        _imaginationStyleRuntimeReady = false;
        _corridorShaderBucket = CorridorShaderBucket.BaseOrUnset;
        _skyShaderBucket = SkyShaderBucket.BaseOrUnset;
        _paramsDirty = true;
        _segmentRectsDirty = true;
        _cachedSegA = null;
        _cachedSegB = null;
        _theatreTargetSegment = null;
        _theatreTargetInterior = null;
        RestoreAllActorBindings();
        base._ExitTree();
    }

    private void OnCombatCreaturesChanged(CombatState _)
    {
        _actorScanDirty = true;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (_actorScanCooldown > 0f)
            _actorScanCooldown = MathF.Max(0f, _actorScanCooldown - dt);
        if (!_deterministicTimeOverride.HasValue)
            _elapsedTime += dt;

        if (EnableCelestialCycle)
        {
            if (_celestialTargetLocked)
            {
                if (_celestialGlideDuration > 0.0001f && _celestialGlideElapsed < _celestialGlideDuration)
                {
                    _paramsDirty = true;
                    _celestialGlideElapsed = MathF.Min(_celestialGlideElapsed + dt, _celestialGlideDuration);
                    float t = _celestialGlideElapsed / _celestialGlideDuration;
                    float smooth = t * t * (3f - 2f * t);
                    _celestialPhase = WrapPhase01(_celestialGlideStartPhase + _celestialGlideDelta * smooth);
                    if (_celestialGlideElapsed >= _celestialGlideDuration)
                    {
                        _celestialPhase = _targetCelestialPhase;
                        _celestialGlideDuration = 0f;
                        _celestialGlideElapsed = 0f;
                        _celestialGlideDelta = 0f;
                    }
                }
                else if (Changed(_celestialPhase, _targetCelestialPhase))
                {
                    _celestialPhase = _targetCelestialPhase;
                    _paramsDirty = true;
                }
            }
            else if (!_deterministicPhaseOverride.HasValue && !_deterministicTimeOverride.HasValue)
            {
                float dur = MathF.Max(CelestialCycleDurationSeconds, 2.0f);
                _celestialPhase = WrapPhase01(_celestialPhase + dt / dur);
                _paramsDirty = true;
            }
        }
        else
        {
            if (_fadeDuration > 0.0001f && _fadeElapsed < _fadeDuration)
            {
                _fadeElapsed = MathF.Min(_fadeElapsed + dt, _fadeDuration);
                float t = _fadeElapsed / _fadeDuration;
                float smooth = t * t * (3f - 2f * t);
                _currentWeights = _fadeStartWeights.Lerp(_targetWeights, smooth);
                _paramsDirty = true;
                if (_fadeElapsed >= _fadeDuration)
                {
                    _currentWeights = _targetWeights;
                    _fadeDuration = 0f;
                    _fadeElapsed = 0f;
                }
            }

            if (AutoCycleMoods && !_deterministicTimeOverride.HasValue)
            {
                _cycleTimer += dt;
                if (_cycleTimer >= AutoCycleHoldSeconds)
                {
                    _cycleTimer = 0f;
                    JourneySkyMood next = (JourneySkyMood)(((int)_activeMood + 1) % 3);
                    SetMood(next, instant: false, fadeSeconds: AutoCycleFadeSeconds);
                }
            }
        }

        if (_eclipseFadeDuration > 0.0001f && _eclipseFadeElapsed < _eclipseFadeDuration)
        {
            _eclipseFadeElapsed = MathF.Min(_eclipseFadeElapsed + dt, _eclipseFadeDuration);
            float t = _eclipseFadeElapsed / _eclipseFadeDuration;
            float smooth = t * t * (3f - 2f * t);
            _currentEclipseProgress = Mathf.Lerp(_fadeStartEclipseProgress, _targetEclipseProgress, smooth);
            _paramsDirty = true;
            if (_eclipseFadeElapsed >= _eclipseFadeDuration)
            {
                _currentEclipseProgress = _targetEclipseProgress;
                _eclipseFadeDuration = 0f;
                _eclipseFadeElapsed = 0f;
            }
        }

        if (_vanGoghFadeDuration > 0.0001f && _vanGoghFadeElapsed < _vanGoghFadeDuration)
        {
            _vanGoghFadeElapsed = MathF.Min(_vanGoghFadeElapsed + dt, _vanGoghFadeDuration);
            float t = _vanGoghFadeElapsed / _vanGoghFadeDuration;
            float smooth = t * t * (3f - 2f * t);
            _currentVanGoghProgress = Mathf.Lerp(_fadeStartVanGoghProgress, _targetVanGoghProgress, smooth);
            _paramsDirty = true;
            if (_vanGoghFadeElapsed >= _vanGoghFadeDuration)
            {
                _currentVanGoghProgress = _targetVanGoghProgress;
                _vanGoghFadeDuration = 0f;
                _vanGoghFadeElapsed = 0f;
            }
        }

        if (_vanGoghSurgeDecayDuration > 0.0001f && _vanGoghSurgeDecayElapsed < _vanGoghSurgeDecayDuration)
        {
            _vanGoghSurgeDecayElapsed = MathF.Min(_vanGoghSurgeDecayElapsed + dt, _vanGoghSurgeDecayDuration);
            float t = _vanGoghSurgeDecayElapsed / _vanGoghSurgeDecayDuration;
            float smooth = 1f - t * t * (3f - 2f * t);
            _currentVanGoghSurge = _vanGoghSurgeStart * smooth;
            _paramsDirty = true;
            if (_vanGoghSurgeDecayElapsed >= _vanGoghSurgeDecayDuration)
            {
                _currentVanGoghSurge = 0f;
                _vanGoghSurgeDecayDuration = 0f;
                _vanGoghSurgeDecayElapsed = 0f;
            }
        }

        if (_styleWaveActive)
        {
            _paramsDirty = true;
            if (_styleWaveDuration <= 0.0001f)
            {
                _styleWaveProgress = 1.0f;
                _styleWaveActive = false;
                _styleWaveSdfMode = 0;
                _previousImaginationStyle = _activeImaginationStyle;
            }
            else
            {
                _styleWaveElapsed = MathF.Min(_styleWaveElapsed + dt, _styleWaveDuration);
                float lin = _styleWaveElapsed / _styleWaveDuration;
                // Balanced theatrical pacing: bursts cleanly around the Boss, glides smoothly past players to the far arch!
                float smooth = lin * lin * (3.0f - 2.0f * lin);
                _styleWaveProgress = Mathf.Lerp(lin, smooth, 0.40f);
                if (_styleWaveElapsed >= _styleWaveDuration)
                {
                    _styleWaveProgress = 1.0f;
                    _styleWaveActive = false;
                    _styleWaveSdfMode = 0;
                    _previousImaginationStyle = _activeImaginationStyle;
                }
            }
        }

        if (_stainedGlassFadeDuration > 0.0001f && _stainedGlassFadeElapsed < _stainedGlassFadeDuration)
        {
            _stainedGlassFadeElapsed = MathF.Min(_stainedGlassFadeElapsed + dt, _stainedGlassFadeDuration);
            float t = _stainedGlassFadeElapsed / _stainedGlassFadeDuration;
            float smooth = t * t * (3f - 2f * t);
            _stainedGlassStrength = Mathf.Lerp(_fadeStartStainedGlassStrength, _targetStainedGlassStrength, smooth);
            _paramsDirty = true;
            if (_stainedGlassFadeElapsed >= _stainedGlassFadeDuration)
            {
                _stainedGlassStrength = _targetStainedGlassStrength;
                _stainedGlassFadeDuration = 0f;
                _stainedGlassFadeElapsed = 0f;
            }
        }

        if (_refractPulseDecayDuration > 0.0001f && _refractPulseDecayElapsed < _refractPulseDecayDuration)
        {
            _refractPulseDecayElapsed = MathF.Min(_refractPulseDecayElapsed + dt, _refractPulseDecayDuration);
            float t = _refractPulseDecayElapsed / _refractPulseDecayDuration;
            float smooth = 1f - t * t * (3f - 2f * t);
            _refractPulse = _refractPulseStart * smooth;
            _paramsDirty = true;
            if (_refractPulseDecayElapsed >= _refractPulseDecayDuration)
            {
                _refractPulse = 0f;
                _refractPulseDecayDuration = 0f;
                _refractPulseDecayElapsed = 0f;
            }
        }

        if (!_deterministicTimeOverride.HasValue && _threadedStyleTexRequests.Count > 0)
        {
            DrainLoadedThreadedStyleTextures(cacheCompleted: !ThingsPerfProfile.IsLowPerfEnabled);
            _paramsDirty = true;
        }

        ApplyAllParameters();
    }

    private static float WrapPhase01(float phase)
    {
        float wrapped = phase % 1.0f;
        if (wrapped < 0f)
            wrapped += 1.0f;
        return wrapped >= 1.0f ? 0f : wrapped;
    }

    private void ClearCelestialTargetLock()
    {
        _celestialTargetLocked = false;
        _celestialGlideDuration = 0f;
        _celestialGlideElapsed = 0f;
        _celestialGlideDelta = 0f;
    }

    /// <summary>
    /// Enable or disable continuous Sun-Moon celestial cycling with dynamically sweeping directional rays.
    /// </summary>
    public void SetCelestialCycle(bool enabled, float cycleDurationSeconds = 28.0f)
    {
        ClearCelestialTargetLock();
        EnableCelestialCycle = enabled;
        CelestialCycleDurationSeconds = MathF.Max(cycleDurationSeconds, 2.0f);
        if (!enabled)
            _deterministicPhaseOverride = null;
        _paramsDirty = true;
        ApplyAllParameters();
    }

    /// <summary>
    /// Deterministically position the Sun-Moon cycle at exact phase in [0..1):
    ///   0.00 = Sunrise (left), 0.25 = High Noon (overhead), 0.50 = Sunset (right),
    ///   0.50..1.00 = Moonrise (left) -> Midnight Moon (overhead) -> Moonset (right).
    /// Pass null to resume smooth real-time progression.
    /// </summary>
    public void SetCelestialPhase(float? phase01)
    {
        ClearCelestialTargetLock();
        if (phase01.HasValue)
        {
            EnableCelestialCycle = true;
            float wrapped = WrapPhase01(phase01.Value);
            _deterministicPhaseOverride = wrapped;
            _celestialPhase = wrapped;
        }
        else
        {
            _deterministicPhaseOverride = null;
        }
        _paramsDirty = true;
        ApplyAllParameters();
    }

    /// <summary>
    /// Smoothly glide the Sun-Moon celestial cycle toward <paramref name="targetPhase01"/> in [0..1)
    /// over <paramref name="durationSeconds"/> and hold at that target phase once reached instead of
    /// drifting freely. When <paramref name="forceForward"/> is true, always advances forward along
    /// the sky arc (wrapping cleanly across 1.0 -&gt; 0.0 without rewinding).
    /// </summary>
    public void SetCelestialPhaseSmooth(float targetPhase01, float durationSeconds = 0.55f, bool forceForward = true)
    {
        float wrapped = WrapPhase01(targetPhase01);
        _hasExplicitMood = true;
        EnableCelestialCycle = true;
        _deterministicPhaseOverride = null;
        _celestialTargetLocked = true;
        _targetCelestialPhase = wrapped;

        if (durationSeconds <= 0.001f)
        {
            _celestialPhase = wrapped;
            _celestialGlideStartPhase = wrapped;
            _celestialGlideDelta = 0f;
            _celestialGlideDuration = 0f;
            _celestialGlideElapsed = 0f;
        }
        else
        {
            float current = WrapPhase01(_celestialPhase);
            float delta;
            if (forceForward)
            {
                delta = WrapPhase01(wrapped - current);
                if (delta < 1e-5f || delta > 1f - 1e-5f)
                    delta = 0f;
            }
            else
            {
                delta = wrapped - current;
                if (delta > 0.5f)
                    delta -= 1f;
                else if (delta < -0.5f)
                    delta += 1f;
            }

            _celestialGlideStartPhase = current;
            _celestialGlideDelta = delta;
            _celestialGlideDuration = durationSeconds;
            _celestialGlideElapsed = 0f;
        }

        _paramsDirty = true;
        ApplyAllParameters();
    }

    /// <summary>
    /// Refresh shader/particle/actor references after dynamic layer population or corridor chaining.
    /// </summary>
    public void RefreshBindingsAndApply()
    {
        if (!GodotObject.IsInstanceValid(this))
            return;
        _paramsDirty = true;
        _segmentRectsDirty = true;
        DiscoverSceneBindings();
        ApplyAllParameters();
    }

    /// <summary>
    /// Lock the corridor to a single static outdoor sky mood (Daylight / Dusk / StarryNight),
    /// pausing continuous Sun-Moon cycling until SetCelestialCycle(true) is called again.
    /// </summary>
    public void SetMood(JourneySkyMood mood, bool instant = true, float fadeSeconds = 2.5f)
    {
        ClearCelestialTargetLock();
        _hasExplicitMood = true;
        EnableCelestialCycle = false;
        _deterministicPhaseOverride = null;
        _activeMood = mood;
        _targetWeights = MoodToWeights(mood);

        if (instant || fadeSeconds <= 0.001f)
        {
            _currentWeights = _targetWeights;
            _fadeStartWeights = _targetWeights;
            _fadeDuration = 0f;
            _fadeElapsed = 0f;
        }
        else
        {
            _fadeStartWeights = _currentWeights;
            _fadeDuration = fadeSeconds;
            _fadeElapsed = 0f;
        }

        _paramsDirty = true;
        ApplyAllParameters();
    }

    /// <summary>
    /// Crossfade the corridor sky and actor lighting directly to custom (Day, Dusk, Night) mood weights
    /// while updating the logical <see cref="ActiveMood"/>.
    /// </summary>
    public void SetMoodWeights(
        Vector3 targetWeights,
        JourneySkyMood logicalMood,
        bool instant = false,
        float fadeSeconds = 1.8f,
        bool apply = true)
    {
        ClearCelestialTargetLock();
        _hasExplicitMood = true;
        EnableCelestialCycle = false;
        _deterministicPhaseOverride = null;
        _activeMood = logicalMood;

        float x = MathF.Max(0f, targetWeights.X);
        float y = MathF.Max(0f, targetWeights.Y);
        float z = MathF.Max(0f, targetWeights.Z);
        float sum = x + y + z;
        _targetWeights = sum > 0.0001f
            ? new Vector3(x / sum, y / sum, z / sum)
            : MoodToWeights(logicalMood);

        if (instant || fadeSeconds <= 0.001f)
        {
            _currentWeights = _targetWeights;
            _fadeStartWeights = _targetWeights;
            _fadeDuration = 0f;
            _fadeElapsed = 0f;
        }
        else
        {
            _fadeStartWeights = _currentWeights;
            _fadeDuration = fadeSeconds;
            _fadeElapsed = 0f;
        }

        _paramsDirty = true;
        if (apply)
        {
            ApplyAllParameters();
        }
    }

    /// <summary>
    /// Multiplies the grounded floor cast shadow alpha for <paramref name="creature"/> (or clears
    /// the override when <paramref name="alpha01"/> is <see langword="null"/>).
    /// </summary>
    public void SetActorShadowAlphaOverride(Creature? creature, float? alpha01)
    {
        if (creature == null)
            return;

        if (alpha01.HasValue)
        {
            _actorShadowAlphaOverrides[creature] = Math.Clamp(alpha01.Value, 0f, 1f);
        }
        else
        {
            _actorShadowAlphaOverrides.Remove(creature);
        }
        _paramsDirty = true;
    }

    /// <summary>
    /// Scales viewport-wide ASCII CRT overlay intensity during fast death flashbacks (or clears the cap
    /// when <paramref name="maxIntensity"/> is <see langword="null"/>).
    /// </summary>
    public void SetDeathFlashbackCrtCap(float? maxIntensity)
    {
        _deathFlashbackCrtCap = maxIntensity.HasValue ? Math.Clamp(maxIntensity.Value, 0f, 1f) : null;
        _paramsDirty = true;
    }

    /// <summary>
    /// Suppresses mounting unmounted theatre stage nodes while the low-performance death flashback
    /// runs, avoiding synchronous VRAM spikes on mobile/low-perf GPUs without altering desktop play.
    /// </summary>
    public void SetLowPerfDeathFlashbackActive(bool active)
    {
        _inLowPerfDeathFlashback = active;
        _paramsDirty = true;
    }

    /// <summary>
    /// Marks whether a live (non-deterministic) death flashback is actively streaming style beats so
    /// in-flight threaded corridor loads can defer across frames instead of blocking the lethal turn.
    /// </summary>
    public void SetLiveDeathFlashbackActive(bool active)
    {
        _inLiveDeathFlashback = active;
        _paramsDirty = true;
        if (!active)
        {
            _threadedLowPerfKeepPaths.Clear();
            DrainLoadedThreadedStyleTextures(cacheCompleted: !ThingsPerfProfile.IsLowPerfEnabled);
        }
    }

    /// <summary>
    /// Drive the real-time Solar Eclipse Sun disc, occluding shadow bite, and Total Eclipse corona ring
    /// rendered inside Arch 1 of <c>journey_sky_backdrop.gdshader</c>.
    /// </summary>
    public void SetSolarEclipse(bool active, float progress, bool instant = false, float fadeSeconds = 1.6f)
    {
        ClearCelestialTargetLock();
        float clamped = Math.Clamp(progress, 0f, 1f);
        SolarEclipseActive = active;
        if (active)
        {
            EnableCelestialCycle = false;
            _deterministicPhaseOverride = null;
        }

        _targetEclipseProgress = clamped;
        SolarEclipseProgress = clamped;

        if (instant || fadeSeconds <= 0.001f)
        {
            _currentEclipseProgress = clamped;
            _fadeStartEclipseProgress = clamped;
            _eclipseFadeDuration = 0f;
            _eclipseFadeElapsed = 0f;
        }
        else
        {
            _fadeStartEclipseProgress = _currentEclipseProgress;
            _eclipseFadeDuration = fadeSeconds;
            _eclipseFadeElapsed = 0f;
        }

        _paramsDirty = true;
        ApplyAllParameters();
    }

    /// <summary>
    /// Drive the progressive Van Gogh "The Starry Night" swirling oil-paint sky paint-over
    /// rendered across the Journey corridor Gothic arches (0% -> 33% -> 66% -> 100%) alongside
    /// cobalt-and-gold Tyndall light shaft &amp; stone floor tinting.
    /// </summary>
    public void SetVanGoghSky(
        bool active,
        float progress,
        float surge = 0f,
        bool instant = false,
        float fadeSeconds = 1.8f,
        float surgeDecaySeconds = 1.6f)
    {
        SetImaginationStyleProgress(
            _activeImaginationStyle,
            active,
            progress,
            surge,
            instant,
            fadeSeconds,
            surgeDecaySeconds);
    }

    /// <summary>
    /// Drive the progressive painted corridor &amp; sky takeover (0% -&gt; 33% -&gt; 66% -&gt; 100%)
    /// for the specified <see cref="ImaginationCorridorStyleSpec"/> (default: Van Gogh Starry Night).
    /// </summary>
    public void SetImaginationStyleProgress(
        ImaginationCorridorStyleSpec style,
        bool active,
        float progress,
        float surge = 0f,
        bool instant = false,
        float fadeSeconds = 1.8f,
        float surgeDecaySeconds = 1.6f)
    {
        ArgumentNullException.ThrowIfNull(style);
        ClearCelestialTargetLock();

        if (!string.Equals(_activeImaginationStyle.StyleId, style.StyleId, StringComparison.Ordinal))
        {
            _activeImaginationStyle = style;
            _previousImaginationStyle = style;
            _vanGoghTexturesBound = false;
            _prevStyleTexturesBound = false;
        }
        else if (!ReferenceEquals(_activeImaginationStyle, style))
        {
            _activeImaginationStyle = style;
        }

        if (!active || progress <= 0.001f || instant)
        {
            _styleWaveActive = false;
            _styleWaveProgress = 0f;
            _styleWaveElapsed = 0f;
            _styleWaveDuration = 0f;
            _styleWaveSdfMode = 0;
            _previousImaginationStyle = _activeImaginationStyle;
        }

        float clamped = Math.Clamp(progress, 0f, 1f);
        float clampedSurge = Math.Clamp(surge, 0f, 1f);
        VanGoghSkyActive = active;
        if (active)
        {
            EnableCelestialCycle = false;
            _deterministicPhaseOverride = null;
        }

        _targetVanGoghProgress = clamped;
        VanGoghSkyProgress = clamped;

        if (instant || fadeSeconds <= 0.001f)
        {
            _currentVanGoghProgress = clamped;
            _fadeStartVanGoghProgress = clamped;
            _vanGoghFadeDuration = 0f;
            _vanGoghFadeElapsed = 0f;
        }
        else
        {
            _fadeStartVanGoghProgress = _currentVanGoghProgress;
            _vanGoghFadeDuration = fadeSeconds;
            _vanGoghFadeElapsed = 0f;
        }

        _currentVanGoghSurge = clampedSurge;
        _vanGoghSurgeStart = clampedSurge;
        if (clampedSurge > 0.001f && !instant && surgeDecaySeconds > 0.001f)
        {
            _vanGoghSurgeDecayDuration = surgeDecaySeconds;
            _vanGoghSurgeDecayElapsed = 0f;
        }
        else
        {
            _vanGoghSurgeDecayDuration = 0f;
            _vanGoghSurgeDecayElapsed = 0f;
        }

        _paramsDirty = true;
        ApplyAllParameters();
    }

    /// <summary>
    /// Trigger a one-shot radial brushstroke wave radiating outward from <paramref name="originCorridorUv"/>
    /// (typically the Imagination Beast's live center) to replace the entire corridor &amp; sky
    /// from the current painting style into <paramref name="targetStyle"/>.
    /// </summary>
    public void TriggerImaginationStyleWave(
        ImaginationCorridorStyleSpec targetStyle,
        Vector2? originCorridorUv = null,
        float durationSeconds = 1.35f,
        float surge = 0.95f,
        bool instant = false,
        float surgeDecaySeconds = 1.6f,
        int waveSdfMode = 0)
    {
        ArgumentNullException.ThrowIfNull(targetStyle);
        ClearCelestialTargetLock();

        // Under live LowPerf mode (never in deterministic probes/previews), avoid activating the heavy
        // dual-style radial wave (_styleWaveActive -> WaveTransition monolithic shader + FullSky +
        // 8-texture dual-style evaluation); switch cleanly into the target style's preloaded Steady*
        // shader with a smooth mood crossfade + decaying paint-surge glow pulse!
        bool useLightweightLowPerfTransition = !instant &&
            ThingsPerfProfile.IsLowPerfEnabled &&
            !_deterministicTimeOverride.HasValue &&
            !NonInteractiveMode.IsActive;

        ImaginationCorridorStyleSpec previous = _activeImaginationStyle;
        _previousImaginationStyle = useLightweightLowPerfTransition ? targetStyle : previous;
        _activeImaginationStyle = targetStyle;
        _vanGoghTexturesBound = false;
        _prevStyleTexturesBound = false;

        Vector2 origin = originCorridorUv ?? new Vector2(0.65f, 0.50f);
        _styleWaveOrigin = new Vector2(Math.Clamp(origin.X, 0.05f, 0.95f), Math.Clamp(origin.Y, 0.08f, 0.92f));

        // Style wave replaces an already-painted 100% canvas into the new style!
        VanGoghSkyActive = true;
        EnableCelestialCycle = false;
        _deterministicPhaseOverride = null;
        _targetVanGoghProgress = 1.0f;
        VanGoghSkyProgress = 1.0f;
        _currentVanGoghProgress = 1.0f;
        _fadeStartVanGoghProgress = 1.0f;
        _vanGoghFadeDuration = 0f;
        _vanGoghFadeElapsed = 0f;

        float moodFadeSec = useLightweightLowPerfTransition
            ? 0.45f
            : MathF.Max(durationSeconds * 0.85f, 0.25f);
        SetMoodWeights(
            targetStyle.FullMoodWeights,
            targetStyle.FullLogicalMood,
            instant: instant,
            fadeSeconds: moodFadeSec,
            apply: false);

        float clampedSurge = Math.Clamp(surge, 0f, 1f);
        float effectiveSurgeDecay = useLightweightLowPerfTransition
            ? MathF.Min(surgeDecaySeconds, 1.4f)
            : surgeDecaySeconds;
        _currentVanGoghSurge = clampedSurge;
        _vanGoghSurgeStart = clampedSurge;
        if (clampedSurge > 0.001f && !instant && effectiveSurgeDecay > 0.001f)
        {
            _vanGoghSurgeDecayDuration = effectiveSurgeDecay;
            _vanGoghSurgeDecayElapsed = 0f;
        }
        else
        {
            _vanGoghSurgeDecayDuration = 0f;
            _vanGoghSurgeDecayElapsed = 0f;
        }

        if (instant || durationSeconds <= 0.001f || useLightweightLowPerfTransition)
        {
            _styleWaveActive = false;
            _styleWaveProgress = 1.0f;
            _styleWaveElapsed = 0f;
            _styleWaveDuration = 0f;
            _styleWaveSdfMode = 0;
            _previousImaginationStyle = targetStyle;
        }
        else
        {
            _styleWaveActive = true;
            _styleWaveProgress = 0.0f;
            _styleWaveElapsed = 0.0f;
            _styleWaveDuration = durationSeconds;
            _styleWaveSdfMode = Math.Clamp(waveSdfMode, 0, 2);
        }

        _paramsDirty = true;
        ApplyAllParameters();
    }

    /// <summary>
    /// Map a live combat creature's visual center into primary corridor UV space [0..1, 0..1]
    /// so radial style-replacement waves radiate accurately from the Imagination Beast's body.
    /// Falls back cleanly to the canonical hovering Boss coordinates (0.65, 0.50) when headless.
    /// </summary>
    public Vector2 ResolveCreatureCorridorUv(NCreature? creature)
    {
        Vector2 fallback = new(0.65f, 0.50f);
        if (creature == null || !GodotObject.IsInstanceValid(creature) || !creature.IsInsideTree())
            return fallback;

        if (_activeSegmentMasks.Count == 0)
            DiscoverSceneBindings();
        if (_activeSegmentMasks.Count == 0)
            return fallback;

        TextureRect interiorRect = _activeSegmentMasks[0].InteriorRect;
        if (!GodotObject.IsInstanceValid(interiorRect))
            return fallback;

        Rect2 corridorRect = interiorRect.GetGlobalRect();
        if (corridorRect.Size.X < 1f || corridorRect.Size.Y < 1f)
            return fallback;

        Vector2 centerGlobal = creature.GlobalPosition + new Vector2(0f, -135f);
        if (creature.Visuals?.Bounds is { } bounds && GodotObject.IsInstanceValid(bounds))
        {
            Rect2 bRect = bounds.GetGlobalRect();
            if (bRect.Size.X > 10f && bRect.Size.Y > 10f)
                centerGlobal = bRect.Position + bRect.Size * 0.5f;
        }

        Vector2 uv = (centerGlobal - corridorRect.Position) / corridorRect.Size;
        return new Vector2(Math.Clamp(uv.X, 0.08f, 0.92f), Math.Clamp(uv.Y, 0.12f, 0.88f));
    }

    /// <summary>
    /// Enable or disable European Gothic cathedral stained-glass glazing on all visible corridor
    /// windows, driving multi-colored Tyndall shafts, stone floor caustic pools, and actor rim light.
    /// </summary>
    public void SetStainedGlassWindows(bool active, bool instant = true, float fadeSeconds = 0.85f)
    {
        EnableStainedGlassWindows = active;
        float target = active ? 1.0f : 0.0f;
        _targetStainedGlassStrength = target;

        if (instant || fadeSeconds <= 0.001f)
        {
            _stainedGlassStrength = target;
            _fadeStartStainedGlassStrength = target;
            _stainedGlassFadeDuration = 0f;
            _stainedGlassFadeElapsed = 0f;
        }
        else
        {
            _fadeStartStainedGlassStrength = _stainedGlassStrength;
            _stainedGlassFadeDuration = fadeSeconds;
            _stainedGlassFadeElapsed = 0f;
        }

        _paramsDirty = true;
        ApplyAllParameters();
    }

    /// <summary>
    /// Pulse a brief luminous resonance shimmer across the cathedral stained-glass panes and colored
    /// light beams whenever a Stained-Glass Sparrow refracts damage. Purely visual, zero gameplay RNG.
    /// </summary>
    public void PulseStainedGlassRefraction(float intensity = 0.78f, float decaySeconds = 0.42f)
    {
        if (!StainedGlassWindowsActive)
            return;

        float clamped = Math.Clamp(intensity, 0f, 1f);
        _refractPulse = MathF.Max(_refractPulse, clamped);
        _refractPulseStart = _refractPulse;
        _refractPulseDecayDuration = MathF.Max(decaySeconds, 0.05f);
        _refractPulseDecayElapsed = 0f;
        _paramsDirty = true;
        ApplyAllParameters();
    }

    /// <summary>
    /// Control how many corridor wall-lantern alcove groups remain lit (3 = all lit, 2 = right extinguished,
    /// 1 = center &amp; right extinguished, 0 = pitch blackout). Updates LanternGlow sprites, corridor wall
    /// shader halos, and real-time actor lantern bounce light simultaneously.
    /// </summary>
    public void SetLitLanternGroupCount(int litGroups)
    {
        int clamped = Math.Clamp(litGroups, 0, 3);
        _litLanternGroupCount = clamped;
        LitLanternGroupCount = clamped;
        _paramsDirty = true;
        ApplyAllParameters();
    }

    /// <summary>
    /// Lock shader animation clock to an exact timestamp (seconds) for deterministic testing or frame capture.
    /// Pass null to resume real-time playback.
    /// </summary>
    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTimeOverride = timeSeconds;
        _paramsDirty = true;
        ApplyAllParameters();
    }

    /// <summary>
    /// Scroll chained corridor segments horizontally (in nominal 2764.8px coordinates) with synced sky parallax.
    /// </summary>
    public void SetCorridorScroll(float scrollPixels)
    {
        _scrollPx = scrollPixels;
        if (_segmentContainer != null && GodotObject.IsInstanceValid(_segmentContainer))
            _segmentContainer.Position = new Vector2(-_scrollPx, 0f);
        if (_foregroundSegmentContainer != null && GodotObject.IsInstanceValid(_foregroundSegmentContainer))
            _foregroundSegmentContainer.Position = new Vector2(-_scrollPx, 0f);
        _paramsDirty = true;
        _segmentRectsDirty = true;
        ApplyAllParameters();
    }

    /// <summary>
    /// Deterministically assemble a random horizontal chain of corridor variants (optionally filtered to
    /// a single damage tier, or mixing Intact + LightlyDamaged + HeavilyRuined seamlessly!) while avoiding
    /// immediate back-to-back duplicate variants.
    /// </summary>
    public IReadOnlyList<string> MountRandomChainedCorridors(
        int segmentCount,
        ulong seed,
        JourneyCorridorDamageTier? filterTier = null,
        float initialScrollPx = 0f)
    {
        IReadOnlyList<string> pool = filterTier.HasValue ? GetBayLayers(filterTier.Value) : AllBayLayers;
        int count = Math.Max(1, segmentCount);
        var chosen = new List<string>(count);
        ulong state = seed == 0UL ? 0x9E3779B97F4A7C15UL : seed;
        int lastIdx = -1;

        for (int i = 0; i < count; i++)
        {
            // SplitMix64 step — deterministic, fast, multiplayer-safe (no Godot global RNG).
            state += 0x9E3779B97F4A7C15UL;
            ulong z = state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;

            int idx = (int)(z % (ulong)pool.Count);
            if (pool.Count > 1 && idx == lastIdx)
                idx = (idx + 1) % pool.Count;
            lastIdx = idx;
            chosen.Add(pool[idx]);
        }

        MountChainedCorridors(chosen, initialScrollPx);
        return chosen;
    }

    /// <summary>
    /// Mount multiple modular corridor bay variants edge-to-edge horizontally under the shared dynamic sky.
    /// Segment 0 sits centered at X = 0; segment i sits at X = i * SegmentNominalWidth.
    /// </summary>
    public void MountChainedCorridors(IReadOnlyList<string> bayLayerScenePaths, float initialScrollPx = 0f)
    {
        if (bayLayerScenePaths == null || bayLayerScenePaths.Count == 0)
            return;

        Control? layer00 = GetNodeOrNull<Control>("Layer_00");
        if (layer00 == null || !GodotObject.IsInstanceValid(layer00))
            return;

        _segmentContainer = layer00.GetNodeOrNull<Control>("CorridorChainHost");
        if (_segmentContainer == null)
        {
            _segmentContainer = new Control
            {
                Name = "CorridorChainHost",
                MouseFilter = MouseFilterEnum.Ignore,
            };
            layer00.AddChild(_segmentContainer);
        }

        foreach (Control old in _chainSegments)
        {
            if (GodotObject.IsInstanceValid(old))
            {
                if (old.GetNodeOrNull<Control>("CorridorSegment") is { } oldSeg &&
                    oldSeg.GetNodeOrNull<NJourneyPropLayer>(NJourneyPropLayer.NodeName) is { } oldChainPropLayer &&
                    GodotObject.IsInstanceValid(oldChainPropLayer))
                {
                    if (_propLayer == oldChainPropLayer)
                        _propLayer = null;
                    oldSeg.RemoveChild(oldChainPropLayer);
                    oldChainPropLayer.QueueFree();
                }
                old.QueueFree();
            }
        }
        _chainSegments.Clear();

        for (int c = 0; c < layer00.GetChildCount(); c++)
        {
            Node child = layer00.GetChild(c);
            if (child == _segmentContainer || child == _actorShadowHost)
                continue;
            if (child.GetNodeOrNull<Control>("CorridorSegment") is { } defaultSeg)
            {
                if (defaultSeg.GetNodeOrNull<NJourneyPropLayer>(NJourneyPropLayer.NodeName) is { } defaultPropLayer &&
                    GodotObject.IsInstanceValid(defaultPropLayer))
                {
                    if (_propLayer == defaultPropLayer)
                        _propLayer = null;
                    defaultSeg.RemoveChild(defaultPropLayer);
                    defaultPropLayer.QueueFree();
                }
                defaultSeg.Visible = false;
            }
        }

        for (int i = 0; i < bayLayerScenePaths.Count; i++)
        {
            PackedScene? packed = GD.Load<PackedScene>(bayLayerScenePaths[i]);
            if (packed == null)
                continue;

            Control bayInstance = packed.Instantiate<Control>();
            bayInstance.Name = $"ChainedBay_{i}";
            bayInstance.Position = new Vector2(i * SegmentNominalWidth, 0f);
            bayInstance.MouseFilter = MouseFilterEnum.Ignore;

            if (bayInstance.GetNodeOrNull<CanvasItem>("SkyBackdrop") is { } dupSky)
                dupSky.QueueFree();
            if (bayInstance.GetNodeOrNull<CanvasItem>("SkyParticles") is { } dupSkyParticles)
                dupSkyParticles.QueueFree();

            _segmentContainer.AddChild(bayInstance);
            _chainSegments.Add(bayInstance);
        }

        // Keep actor floor shadows above the chained corridor interiors inside Layer_00.
        EnsureActorShadowHost();

        Control? fg = GetNodeOrNull<Control>("Foreground");
        if (fg != null && GodotObject.IsInstanceValid(fg) && fg.GetChildCount() > 0)
        {
            _foregroundSegmentContainer = fg.GetNodeOrNull<Control>("ForegroundChainHost");
            Control? templateFg = null;
            for (int c = 0; c < fg.GetChildCount(); c++)
            {
                if (fg.GetChild(c) is Control candidate && candidate != _foregroundSegmentContainer)
                {
                    templateFg = candidate;
                    break;
                }
            }

            if (_foregroundSegmentContainer == null && templateFg != null)
            {
                _foregroundSegmentContainer = new Control
                {
                    Name = "ForegroundChainHost",
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                fg.AddChild(_foregroundSegmentContainer);
            }

            if (_foregroundSegmentContainer != null && templateFg != null)
            {
                for (int c = _foregroundSegmentContainer.GetChildCount() - 1; c >= 0; c--)
                    _foregroundSegmentContainer.GetChild(c).QueueFree();

                templateFg.Visible = false;
                for (int i = 0; i < bayLayerScenePaths.Count; i++)
                {
                    Control? segFg = null;
                    string bayPath = bayLayerScenePaths[i];
                    if (bayPath.EndsWith("_bg_00_a.tscn", StringComparison.Ordinal))
                    {
                        string matchedFgPath = bayPath[..^"_bg_00_a.tscn".Length] + "_fg_a.tscn";
                        if (ResourceLoader.Exists(matchedFgPath) &&
                            GD.Load<PackedScene>(matchedFgPath) is { } matchedFgPacked)
                        {
                            segFg = matchedFgPacked.Instantiate<Control>();
                        }
                    }

                    segFg ??= templateFg.Duplicate() as Control;
                    if (segFg != null)
                    {
                        segFg.Name = $"ChainedFg_{i}";
                        segFg.Visible = true;
                        segFg.Position = new Vector2(i * SegmentNominalWidth, 0f);
                        segFg.MouseFilter = MouseFilterEnum.Ignore;
                        _foregroundSegmentContainer.AddChild(segFg);
                    }
                }
            }
        }

        DiscoverSceneBindings();
        LinkChainedNeighborMasks();
        SetCorridorScroll(initialScrollPx);
    }

    private void LinkChainedNeighborMasks()
    {
        int count = _chainSegments.Count;
        if (count <= 0)
            return;

        var masks = new Texture2D?[count];
        for (int i = 0; i < count; i++)
        {
            if (_chainSegments[i].GetNodeOrNull<TextureRect>("CorridorSegment/CorridorInterior")?.Material is ShaderMaterial imat &&
                IsValidObject(imat))
            {
                masks[i] = TryGetValidTextureParam(imat, ParamWindowMask);
            }
        }

        for (int i = 0; i < count; i++)
        {
            Texture2D? leftMask = i > 0 && IsValidObject(masks[i - 1]) ? masks[i - 1] : null;
            Texture2D? rightMask = i < count - 1 && IsValidObject(masks[i + 1]) ? masks[i + 1] : null;
            float hasLeft = leftMask != null ? 1.0f : 0.0f;
            float hasRight = rightMask != null ? 1.0f : 0.0f;

            void ApplyNeighbor(CanvasItem? item)
            {
                if (item?.Material is not ShaderMaterial smat || !IsValidObject(smat))
                    return;
                smat.SetShaderParameter(ParamHasLeftMask, hasLeft);
                smat.SetShaderParameter(ParamHasRightNeighbor, hasRight);
                if (leftMask != null)
                    smat.SetShaderParameter(ParamLeftWindowMask, leftMask);
                if (rightMask != null)
                    smat.SetShaderParameter(ParamRightWindowMask, rightMask);
            }

            ApplyNeighbor(_chainSegments[i].GetNodeOrNull<CanvasItem>("CorridorSegment/CorridorInterior"));
            ApplyNeighbor(_chainSegments[i].GetNodeOrNull<CanvasItem>("CorridorSegment/TyndallShaftsBack"));

            if (_foregroundSegmentContainer != null &&
                GodotObject.IsInstanceValid(_foregroundSegmentContainer) &&
                _foregroundSegmentContainer.GetNodeOrNull<CanvasItem>($"ChainedFg_{i}/TyndallFrontVeil") is { } fgVeil)
            {
                ApplyNeighbor(fgVeil);
            }
        }
    }

    private void EnsureActorShadowHost()
    {
        Control? layer00 = GetNodeOrNull<Control>("Layer_00");
        if (layer00 == null || !GodotObject.IsInstanceValid(layer00))
            return;

        if (_actorShadowHost == null || !GodotObject.IsInstanceValid(_actorShadowHost))
        {
            _actorShadowHost = layer00.GetNodeOrNull<Control>("ActorFloorShadows");
            if (_actorShadowHost == null)
            {
                _actorShadowHost = new Control
                {
                    Name = "ActorFloorShadows",
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                layer00.AddChild(_actorShadowHost);
            }
        }

        // Draw grounded shadows on top of corridor stone floor & back Tyndall haze, strictly behind actors.
        // Only reorder when needed so Godot doesn't re-dirty the CanvasItem draw tree every frame!
        int lastIdx = layer00.GetChildCount() - 1;
        if (_actorShadowHost.GetIndex() != lastIdx)
        {
            layer00.MoveChild(_actorShadowHost, lastIdx);
            _segmentRectsDirty = true;
        }
    }

    private void DiscoverSceneBindings()
    {
        _syncedMaterials.Clear();
        _syncedMaterialCaches.Clear();
        _frontVeilMaterials.Clear();
        _frontVeilTextureCaches.Clear();
        _stainedGlassPaneMaterials.Clear();
        _stainedPaneCaches.Clear();
        _dayOnlyNodes.Clear();
        _duskOnlyNodes.Clear();
        _nightOnlyNodes.Clear();
        _lanternEntries.Clear();
        _dustMotes.Clear();
        _activeSegmentMasks.Clear();
        _skyBackdropNodes.Clear();
        _tyndallNodes.Clear();
        _skyMaterial = null;
        _skyMaterialInSynced = false;
        _skyCache.Initialized = false;
        _skyCache.SkyOccluder = null;
        _hasMoteTintCache = false;
        _vanGoghTexturesBound = false;
        _prevStyleTexturesBound = false;
        _corridorShaderBucket = CorridorShaderBucket.BaseOrUnset;
        _skyShaderBucket = SkyShaderBucket.BaseOrUnset;
        _paramsDirty = true;
        _segmentRectsDirty = true;

        if (_baseSconceCoords.Count > 0)
        {
            List<ShaderMaterial>? deadMats = null;
            foreach (ShaderMaterial cached in _baseSconceCoords.Keys)
            {
                if (!GodotObject.IsInstanceValid(cached))
                {
                    deadMats ??= [];
                    deadMats.Add(cached);
                }
            }
            if (deadMats != null)
            {
                for (int i = 0; i < deadMats.Count; i++)
                    _baseSconceCoords.Remove(deadMats[i]);
            }
        }
        PruneDeadMaterialDict(_baseSconceY);
        PruneDeadMaterialDict(_savedWindowMasks);

        CollectRecursive(this);
        SyncFrontVeilTextures(bindStainedGlass: false);
        EnsureActorShadowHost();
        EnsurePropLayerMounted();
        _actorScanDirty = true;
        ApplyPerfProfile(applyParameters: false);
    }

    private void OnPerfProfileChanged()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        ApplyPerfProfile(applyParameters: true);
    }

    /// <summary>
    /// Synchronizes Act 3 corridor shaders (sky backdrop, corridor lighting, Tyndall rays, stained glass panes,
    /// actor lighting, Imagination Beast doodle body shader) and ambient CPU particle budgets with <see cref="ThingsPerfProfile"/>.
    /// Safe to invoke live mid-combat when the user flips the local-only low-performance toggle.
    /// </summary>
    public void ApplyPerfProfile(bool applyParameters = true)
    {
        _paramsDirty = true;
        if (_imaginationStyleRuntimeReady)
        {
            EnsureImaginationShadersUpgraded();
        }

        for (int i = 0; i < _syncedMaterials.Count; i++)
        {
            ShaderMaterial mat = _syncedMaterials[i];
            if (!GodotObject.IsInstanceValid(mat))
                continue;
            bool tyndallSwapped = ThingsPerfProfile.SyncMaterialShaderVariant(mat, TyndallRaysShaderPath, TyndallRaysLowPerfShaderPath);
            bool baseCorridorSwapped = ThingsPerfProfile.SyncMaterialShaderVariant(mat, BaseCorridorLightingShaderPath, BaseCorridorLightingLowPerfShaderPath);
            bool baseSkySwapped = ThingsPerfProfile.SyncMaterialShaderVariant(mat, BaseSkyBackdropShaderPath, BaseSkyBackdropLowPerfShaderPath);
            if ((tyndallSwapped || baseCorridorSwapped || baseSkySwapped) && i < _syncedMaterialCaches.Count)
                _syncedMaterialCaches[i].Initialized = false;
            if (baseSkySwapped && ReferenceEquals(mat, _skyMaterial))
                _skyCache.Initialized = false;
        }

        if (!_skyMaterialInSynced &&
            _skyMaterial != null &&
            GodotObject.IsInstanceValid(_skyMaterial) &&
            ThingsPerfProfile.SyncMaterialShaderVariant(_skyMaterial, BaseSkyBackdropShaderPath, BaseSkyBackdropLowPerfShaderPath))
        {
            _skyCache.Initialized = false;
        }

        for (int i = 0; i < _frontVeilMaterials.Count; i++)
        {
            ShaderMaterial fmat = _frontVeilMaterials[i];
            if (!GodotObject.IsInstanceValid(fmat))
                continue;
            if (ThingsPerfProfile.SyncMaterialShaderVariant(fmat, TyndallRaysShaderPath, TyndallRaysLowPerfShaderPath) &&
                i < _frontVeilTextureCaches.Count)
            {
                _frontVeilTextureCaches[i].LastStainedGlassLight = null;
                _frontVeilTextureCaches[i].LastWindowMask = null;
            }
        }

        string activePaneShaderPath = ThingsPerfProfile.IsLowPerfEnabled
            ? StainedGlassPaneLowPerfShaderPath
            : StainedGlassPaneShaderPath;
        if (_stainedGlassPaneShader != null &&
            IsValidObject(_stainedGlassPaneShader) &&
            !string.Equals(_stainedGlassPaneShader.ResourcePath, activePaneShaderPath, StringComparison.Ordinal))
        {
            _stainedGlassPaneShader = null;
        }
        for (int i = 0; i < _stainedGlassPaneMaterials.Count; i++)
        {
            ShaderMaterial pmat = _stainedGlassPaneMaterials[i];
            if (!GodotObject.IsInstanceValid(pmat))
                continue;
            if (ThingsPerfProfile.SyncMaterialShaderVariant(pmat, StainedGlassPaneShaderPath, StainedGlassPaneLowPerfShaderPath) &&
                i < _stainedPaneCaches.Count)
            {
                _stainedPaneCaches[i].Initialized = false;
            }
        }

        foreach (ActorLightBinding binding in _actorBindings.Values)
        {
            if (binding.ActorShaderMaterial != null &&
                GodotObject.IsInstanceValid(binding.ActorShaderMaterial) &&
                ThingsPerfProfile.SyncMaterialShaderVariant(
                    binding.ActorShaderMaterial,
                    ActorLightingShaderPath,
                    ActorLightingLowPerfShaderPath))
            {
                binding.HasActorLightingCache = false;
                binding.LastSegA = null;
                binding.LastSegB = null;
                binding.HasSegAUv = false;
                binding.HasActorUv = false;
                binding.LastLitLanternGroups = -1;
                binding.LastActorWindowMaskA = null;
                binding.LastActorWindowMaskB = null;
                binding.LastActorStainLightA = null;
                binding.LastActorStainLightB = null;
            }

            if (binding.OriginalNormalMaterial is ShaderMaterial origMat &&
                GodotObject.IsInstanceValid(origMat))
            {
                ThingsImaginationBeast.SyncDoodleMaterialVariant(origMat);
            }
        }

        float particleRatio = ThingsPerfProfile.IsMobileHardware() ? 0.45f : 0.60f;
        ThingsPerfProfile.ApplyParticleScaleRecursive(this, particleRatio, minAmount: 4);

        if (applyParameters && IsInsideTree())
        {
            _actorScanDirty = true;
            ApplyAllParameters();
        }
    }

    private void EnsureAsciiCrtOverlayMounted()
    {
        if (_asciiCrtOverlay != null && GodotObject.IsInstanceValid(_asciiCrtOverlay))
            return;

        _asciiCrtOverlay = GetNodeOrNull<NAsciiCrtScreenOverlay>(NAsciiCrtScreenOverlay.NodeName);
        if (_asciiCrtOverlay == null || !GodotObject.IsInstanceValid(_asciiCrtOverlay))
        {
            _asciiCrtOverlay = new NAsciiCrtScreenOverlay();
            AddChild(_asciiCrtOverlay);
        }
    }

    private void EnsureAsciiCrtLowPerfOverlayMounted()
    {
        if (_asciiCrtLowPerfOverlay != null && GodotObject.IsInstanceValid(_asciiCrtLowPerfOverlay))
            return;

        _asciiCrtLowPerfOverlay = GetNodeOrNull<NAsciiCrtLowPerfFrameOverlay>(NAsciiCrtLowPerfFrameOverlay.NodeName);
        if (_asciiCrtLowPerfOverlay == null || !GodotObject.IsInstanceValid(_asciiCrtLowPerfOverlay))
        {
            _asciiCrtLowPerfOverlay = new NAsciiCrtLowPerfFrameOverlay
            {
                Name = NAsciiCrtLowPerfFrameOverlay.NodeName,
            };
            AddChild(_asciiCrtLowPerfOverlay);
        }
    }

    private void EnsurePropLayerMounted()
    {
        Control? targetSegment = null;
        if (_chainSegments.Count > 0 && GodotObject.IsInstanceValid(_chainSegments[0]))
        {
            targetSegment = _chainSegments[0].GetNodeOrNull<Control>("CorridorSegment");
        }

        if (targetSegment == null && GetNodeOrNull<Control>("Layer_00") is { } layer00)
        {
            for (int c = 0; c < layer00.GetChildCount(); c++)
            {
                Node child = layer00.GetChild(c);
                if (child == _actorShadowHost || child == _segmentContainer)
                    continue;
                if (child.GetNodeOrNull<Control>("CorridorSegment") is { } seg && seg.Visible)
                {
                    targetSegment = seg;
                    break;
                }
            }
        }

        if (targetSegment == null && _activeSegmentMasks.Count > 0 &&
            GodotObject.IsInstanceValid(_activeSegmentMasks[0].InteriorRect) &&
            _activeSegmentMasks[0].InteriorRect.GetParent() is Control segFromMask &&
            GodotObject.IsInstanceValid(segFromMask))
        {
            targetSegment = segFromMask;
        }

        if (targetSegment == null || !GodotObject.IsInstanceValid(targetSegment))
            return;

        TextureRect? interior = targetSegment.GetNodeOrNull<TextureRect>("CorridorInterior");
        Texture2D? interiorTex = IsValidObject(interior) ? interior!.Texture : null;
        string texPath = IsValidObject(interiorTex) ? (interiorTex!.ResourcePath ?? string.Empty) : string.Empty;
        JourneyPropSceneKind sceneKind = texPath.Contains("ruined", StringComparison.OrdinalIgnoreCase)
            ? JourneyPropSceneKind.CorridorRuined
            : texPath.Contains("worn", StringComparison.OrdinalIgnoreCase)
                ? JourneyPropSceneKind.CorridorWorn
                : JourneyPropSceneKind.CorridorIntact;
        JourneyCorridorLayoutVariant layoutVariant = texPath.Contains("architect_gate", StringComparison.OrdinalIgnoreCase)
            ? JourneyCorridorLayoutVariant.ArchitectGate
            : texPath.Contains("_02", StringComparison.OrdinalIgnoreCase)
                ? JourneyCorridorLayoutVariant.FivePier02
                : JourneyCorridorLayoutVariant.ThreePier01;

        int insertIndex = interior != null ? interior.GetIndex() + 1 : -1;
        _propLayer = NJourneyPropLayer.EnsureMounted(targetSegment, sceneKind, insertIndex, layoutVariant);
        _theatreTargetSegment = targetSegment;
        _theatreTargetInterior = interior;
        if (_imaginationStyleRuntimeReady)
        {
            MountTheatreStages();
        }
    }

    private static void PruneDeadMaterialDict<TValue>(Dictionary<ShaderMaterial, TValue> dict)
    {
        if (dict.Count == 0)
            return;
        List<ShaderMaterial>? dead = null;
        foreach (ShaderMaterial cached in dict.Keys)
        {
            if (!GodotObject.IsInstanceValid(cached))
            {
                dead ??= [];
                dead.Add(cached);
            }
        }
        if (dead != null)
        {
            for (int i = 0; i < dead.Count; i++)
                dict.Remove(dead[i]);
        }
    }

    private Texture2D? ResolveSegmentWindowMask(ShaderMaterial mat)
    {
        Texture2D? direct = TryGetValidTextureParam(mat, ParamWindowMask);
        if (direct != null)
        {
            _savedWindowMasks[mat] = direct;
            return direct;
        }
        return _savedWindowMasks.TryGetValue(mat, out Texture2D? saved) && IsValidObject(saved)
            ? saved
            : null;
    }

    private void MountTheatreStages()
    {
        if (_inLowPerfDeathFlashback)
            return;

        if (_theatreTargetSegment == null || !GodotObject.IsInstanceValid(_theatreTargetSegment) ||
            _theatreTargetInterior == null || !GodotObject.IsInstanceValid(_theatreTargetInterior))
        {
            return;
        }

        // Mount theatre stages lazily on both desktop and mobile so unvisited worlds incur zero scene/node/VRAM cost.
        EnsureTheatreStageMountedForMode(_activeImaginationStyle.MotionMode);
        if (_styleWaveActive)
        {
            EnsureTheatreStageMountedForMode(_previousImaginationStyle.MotionMode);
        }
    }

    private void EnsureTheatreStageMountedForMode(float motionMode)
    {
        if (_inLowPerfDeathFlashback)
            return;

        if (_theatreTargetSegment == null || !GodotObject.IsInstanceValid(_theatreTargetSegment) ||
            _theatreTargetInterior == null || !GodotObject.IsInstanceValid(_theatreTargetInterior))
        {
            return;
        }

        if (ImaginationCorridorStyleSpec.IsCollageMotionMode(motionMode))
        {
            _collageTheatreStage ??= new();
            if (!_collageTheatreStage.IsMounted)
                _collageTheatreStage.EnsureMounted(_theatreTargetSegment, _theatreTargetInterior);
        }
        else if (ImaginationCorridorStyleSpec.IsPicassoMotionMode(motionMode))
        {
            _picassoTheatreStage ??= new();
            if (!_picassoTheatreStage.IsMounted)
                _picassoTheatreStage.EnsureMounted(_theatreTargetSegment, _theatreTargetInterior);
        }
        else if (ImaginationCorridorStyleSpec.IsInkWashMotionMode(motionMode))
        {
            _inkWashTheatreStage ??= new();
            if (!_inkWashTheatreStage.IsMounted)
                _inkWashTheatreStage.EnsureMounted(_theatreTargetSegment, _theatreTargetInterior);
        }
        else if (ImaginationCorridorStyleSpec.IsAeroMotionMode(motionMode))
        {
            _aeroTheatreStage ??= new();
            if (!_aeroTheatreStage.IsMounted)
                _aeroTheatreStage.EnsureMounted(_theatreTargetSegment, _theatreTargetInterior);
        }
        else if (ImaginationCorridorStyleSpec.IsMaximalistMotionMode(motionMode))
        {
            _maximalistTheatreStage ??= new();
            if (!_maximalistTheatreStage.IsMounted)
                _maximalistTheatreStage.EnsureMounted(_theatreTargetSegment, _theatreTargetInterior);
        }
        else if (ImaginationCorridorStyleSpec.IsAsciiMotionMode(motionMode))
        {
            _asciiStage ??= new();
            if (!_asciiStage.IsMounted)
                _asciiStage.EnsureMounted(_theatreTargetSegment, _theatreTargetInterior);
        }
        else if (ImaginationCorridorStyleSpec.IsRealismMotionMode(motionMode))
        {
            _realismTheatreStage ??= new();
            if (!_realismTheatreStage.IsMounted)
                _realismTheatreStage.EnsureMounted(_theatreTargetSegment, _theatreTargetInterior);
        }
    }

    private static bool IsCorridorLightingShaderPath(string? shaderPath) =>
        string.Equals(shaderPath, BaseCorridorLightingShaderPath, StringComparison.Ordinal) ||
        string.Equals(shaderPath, BaseCorridorLightingLowPerfShaderPath, StringComparison.Ordinal) ||
        string.Equals(shaderPath, FullCorridorLightingShaderPath, StringComparison.Ordinal) ||
        string.Equals(shaderPath, SteadyStarryCorridorShaderPath, StringComparison.Ordinal) ||
        string.Equals(shaderPath, SteadyArtCorridorShaderPath, StringComparison.Ordinal) ||
        string.Equals(shaderPath, SteadyRealismCorridorShaderPath, StringComparison.Ordinal) ||
        string.Equals(shaderPath, WaveArtCorridorShaderPath, StringComparison.Ordinal) ||
        string.Equals(shaderPath, MobileCorridorLightingShaderPath, StringComparison.Ordinal) ||
        string.Equals(shaderPath, SteadyMobileCorridorShaderPath, StringComparison.Ordinal);

    private static bool IsSkyBackdropShaderPath(string? shaderPath) =>
        string.Equals(shaderPath, BaseSkyBackdropShaderPath, StringComparison.Ordinal) ||
        string.Equals(shaderPath, BaseSkyBackdropLowPerfShaderPath, StringComparison.Ordinal) ||
        string.Equals(shaderPath, FullSkyBackdropShaderPath, StringComparison.Ordinal) ||
        string.Equals(shaderPath, SteadyStarrySkyBackdropShaderPath, StringComparison.Ordinal) ||
        string.Equals(shaderPath, MobileSkyBackdropShaderPath, StringComparison.Ordinal);

    private Texture2D? EnsureRealismNoiseLutLoaded()
    {
        if (IsValidObject(_realismNoiseLutTex))
            return _realismNoiseLutTex;
        if (_realismNoiseLutMissing)
            return null;
        if (!ResourceLoader.Exists(RealismNoiseLutTexPath))
        {
            _realismNoiseLutMissing = true;
            return null;
        }
        bool inProgress = false;
        if (_threadedStyleTexRequests.Contains(RealismNoiseLutTexPath))
        {
            Texture2D? threaded = TryConsumeLoadedThreadedTexture(RealismNoiseLutTexPath, out inProgress);
            if (threaded != null)
            {
                _realismNoiseLutTex = threaded;
                return _realismNoiseLutTex;
            }
        }
        _realismNoiseLutTex = inProgress
            ? TryJoinThreadedResource<Texture2D>(RealismNoiseLutTexPath)
            : LoadValidResource<Texture2D>(RealismNoiseLutTexPath);
        if (_realismNoiseLutTex == null)
            _realismNoiseLutMissing = true;
        return _realismNoiseLutTex;
    }

    private bool ShouldAvoidMonolithicUberShaders(bool useMobile) =>
        !useMobile &&
        ThingsPerfProfile.IsLowPerfEnabled &&
        !NonInteractiveMode.IsActive &&
        !_deterministicTimeOverride.HasValue;

    private CorridorShaderBucket ResolveDesiredCorridorShaderBucket(
        bool useMobile,
        float vgActiveProg,
        bool vgTexturesLoaded,
        bool prevTexturesLoaded,
        bool waveActive,
        float styleMotionModeF,
        float stylePrevMotionModeF,
        bool activeIsFullWorld,
        bool prevIsFullWorld,
        bool avoidMonolithicUberShaders)
    {
        if (useMobile)
        {
            if (!waveActive &&
                activeIsFullWorld &&
                vgActiveProg >= 0.995f &&
                vgTexturesLoaded)
            {
                return CorridorShaderBucket.SteadyMobile;
            }
            return CorridorShaderBucket.Mobile;
        }

        if (waveActive && !avoidMonolithicUberShaders)
        {
            if (vgActiveProg >= 0.995f &&
                vgTexturesLoaded &&
                prevTexturesLoaded &&
                activeIsFullWorld &&
                prevIsFullWorld &&
                !ImaginationCorridorStyleSpec.IsRealismMotionMode(styleMotionModeF) &&
                !ImaginationCorridorStyleSpec.IsRealismMotionMode(stylePrevMotionModeF))
            {
                return CorridorShaderBucket.WaveArt;
            }
            return CorridorShaderBucket.WaveTransition;
        }

        if (activeIsFullWorld)
        {
            if (vgActiveProg >= 0.995f && vgTexturesLoaded)
            {
                if (ImaginationCorridorStyleSpec.IsRealismMotionMode(styleMotionModeF))
                    return CorridorShaderBucket.SteadyRealism;
                if (styleMotionModeF > 0.5f)
                    return CorridorShaderBucket.SteadyArt;
            }
            // Before any full-world paint has started (progress == 0), serve the base stone corridor via SteadyStarry
            // instead of compiling the monolithic 3,441-line WaveTransition uber-shader.
            if (vgActiveProg <= 0.001f)
                return CorridorShaderBucket.SteadyStarry;
            // Under live Desktop LowPerf, never fall back to the 3,441-line WaveTransition uber-shader during
            // async texture load (e.g. T1 death flashback before Starry Night was ever bound) or partial fade.
            if (avoidMonolithicUberShaders)
            {
                if (vgTexturesLoaded && vgActiveProg >= 0.5f)
                {
                    if (ImaginationCorridorStyleSpec.IsRealismMotionMode(styleMotionModeF))
                        return CorridorShaderBucket.SteadyRealism;
                    if (styleMotionModeF > 0.5f)
                        return CorridorShaderBucket.SteadyArt;
                }
                return CorridorShaderBucket.SteadyStarry;
            }
            return CorridorShaderBucket.WaveTransition;
        }

        if (styleMotionModeF <= 0.5f || avoidMonolithicUberShaders)
            return CorridorShaderBucket.SteadyStarry;
        return CorridorShaderBucket.WaveTransition;
    }

    private Shader? GetShaderForCorridorBucket(CorridorShaderBucket bucket) => bucket switch
    {
        CorridorShaderBucket.SteadyMobile =>
            EnsureValidShader(ref _steadyMobileCorridorShader, SteadyMobileCorridorShaderPath) ??
            EnsureValidShader(ref _mobileCorridorLightingShader, MobileCorridorLightingShaderPath),
        CorridorShaderBucket.Mobile =>
            EnsureValidShader(ref _mobileCorridorLightingShader, MobileCorridorLightingShaderPath),
        CorridorShaderBucket.SteadyStarry =>
            EnsureValidShader(ref _steadyStarryCorridorShader, SteadyStarryCorridorShaderPath) ??
            EnsureValidShader(ref _fullCorridorLightingShader, FullCorridorLightingShaderPath),
        CorridorShaderBucket.SteadyArt =>
            EnsureValidShader(ref _steadyArtCorridorShader, SteadyArtCorridorShaderPath) ??
            EnsureValidShader(ref _fullCorridorLightingShader, FullCorridorLightingShaderPath),
        CorridorShaderBucket.SteadyRealism =>
            EnsureValidShader(ref _steadyRealismCorridorShader, SteadyRealismCorridorShaderPath) ??
            EnsureValidShader(ref _fullCorridorLightingShader, FullCorridorLightingShaderPath),
        CorridorShaderBucket.WaveArt =>
            EnsureValidShader(ref _waveArtCorridorShader, WaveArtCorridorShaderPath) ??
            EnsureValidShader(ref _fullCorridorLightingShader, FullCorridorLightingShaderPath),
        _ =>
            EnsureValidShader(ref _fullCorridorLightingShader, FullCorridorLightingShaderPath),
    };

    private bool SyncCorridorShaderBucket(CorridorShaderBucket desired)
    {
        if (_corridorShaderBucket == desired)
            return false;

        Shader? targetCorridor = GetShaderForCorridorBucket(desired);
        if (targetCorridor == null)
            return false;

        bool swappedAny = false;
        for (int i = 0; i < _syncedMaterials.Count; i++)
        {
            ShaderMaterial mat = _syncedMaterials[i];
            if (!GodotObject.IsInstanceValid(mat))
                continue;
            Shader? currentShader = mat.Shader;
            string? shaderPath = IsValidObject(currentShader) ? currentShader!.ResourcePath : null;
            if (!IsCorridorLightingShaderPath(shaderPath))
                continue;
            if (!ReferenceEquals(currentShader, targetCorridor))
            {
                mat.Shader = targetCorridor;
                _syncedMaterialCaches[i].Initialized = false;
                _syncedMaterialCaches[i].RealismLutBound = false;
                swappedAny = true;
            }
        }

        _corridorShaderBucket = desired;

        if (swappedAny)
        {
            _vanGoghTexturesBound = false;
            _prevStyleTexturesBound = false;
            for (int s = 0; s < _activeSegmentMasks.Count; s++)
            {
                SegmentMaskInfo seg = _activeSegmentMasks[s];
                if (!IsValidObject(seg.InteriorMaterial))
                    continue;
                seg.LastAppliedLitGroups = -1;
                if (IsValidObject(seg.WindowMask))
                    seg.InteriorMaterial!.SetShaderParameter(ParamWindowMask, seg.WindowMask!);
                if (IsValidObject(seg.StainedGlassLight))
                    seg.InteriorMaterial!.SetShaderParameter(ParamStainedGlassLight, seg.StainedGlassLight!);
                seg.InteriorMaterial!.SetShaderParameter(ParamSconceY, seg.SconceY);
            }
        }

        return swappedAny;
    }

    private SkyShaderBucket ResolveDesiredSkyShaderBucket(
        bool useMobile,
        bool waveActive,
        float styleMotionModeF,
        bool activeIsFullWorld,
        float vgActiveProg,
        bool vgTexturesLoaded,
        bool avoidMonolithicUberShaders)
    {
        if (useMobile)
            return SkyShaderBucket.Mobile;

        if (!SolarEclipseActive && _currentEclipseProgress <= 0.001f)
        {
            // Under live Desktop LowPerf, never fall through to the 2,002-line FullSky uber-shader
            // while textures are loading asynchronously or during partial style transitions.
            if (avoidMonolithicUberShaders)
                return SkyShaderBucket.SteadyStarry;

            if (!waveActive)
            {
                if (styleMotionModeF <= 0.5f && !activeIsFullWorld)
                    return SkyShaderBucket.SteadyStarry;

                // When a steady full-bleed art/realism world completely occludes SkyBackdrop (Visible = false),
                // keep SteadyStarry bound instead of swapping to the 2,002-line FullSky uber-shader on a hidden node.
                if (activeIsFullWorld && vgActiveProg >= 0.995f && vgTexturesLoaded)
                    return SkyShaderBucket.SteadyStarry;
            }
        }

        return SkyShaderBucket.FullSky;
    }

    private Shader? GetShaderForSkyBucket(SkyShaderBucket bucket) => bucket switch
    {
        SkyShaderBucket.Mobile =>
            EnsureValidShader(ref _mobileSkyBackdropShader, MobileSkyBackdropShaderPath),
        SkyShaderBucket.SteadyStarry =>
            EnsureValidShader(ref _steadyStarrySkyBackdropShader, SteadyStarrySkyBackdropShaderPath) ??
            EnsureValidShader(ref _fullSkyBackdropShader, FullSkyBackdropShaderPath),
        _ =>
            EnsureValidShader(ref _fullSkyBackdropShader, FullSkyBackdropShaderPath),
    };

    private bool SyncSkyShaderBucket(SkyShaderBucket desired)
    {
        if (_skyShaderBucket == desired)
            return false;

        Shader? targetSky = GetShaderForSkyBucket(desired);
        if (targetSky == null)
            return false;

        bool swappedAny = false;
        for (int i = 0; i < _syncedMaterials.Count; i++)
        {
            ShaderMaterial mat = _syncedMaterials[i];
            if (!GodotObject.IsInstanceValid(mat))
                continue;
            Shader? currentShader = mat.Shader;
            string? shaderPath = IsValidObject(currentShader) ? currentShader!.ResourcePath : null;
            if (!IsSkyBackdropShaderPath(shaderPath))
                continue;
            if (!ReferenceEquals(currentShader, targetSky))
            {
                mat.Shader = targetSky;
                _syncedMaterialCaches[i].Initialized = false;
                _skyCache.Initialized = false;
                swappedAny = true;
            }
        }

        if (_skyMaterial != null && GodotObject.IsInstanceValid(_skyMaterial) &&
            IsValidObject(_skyMaterial.Shader))
        {
            string? skyPath = _skyMaterial.Shader!.ResourcePath;
            if (IsSkyBackdropShaderPath(skyPath) && !ReferenceEquals(_skyMaterial.Shader, targetSky))
            {
                _skyMaterial.Shader = targetSky;
                _skyCache.Initialized = false;
                swappedAny = true;
            }
        }

        _skyShaderBucket = desired;

        if (swappedAny)
        {
            _vanGoghTexturesBound = false;
            _prevStyleTexturesBound = false;
        }

        return swappedAny;
    }

    private void EnsureImaginationShadersUpgraded()
    {
        bool useMobile = IsMobileRuntime();
        bool avoidMonolithicUberShaders = ShouldAvoidMonolithicUberShaders(useMobile);
        if (!useMobile)
        {
            // Preload desktop corridor & sky shaders + optional 256x256 Realism noise LUT to prevent mid-combat hitches.
            // Under live Desktop LowPerf, skip eagerly loading all 3 monolithic uber-shaders (WaveTransition, WaveArt, FullSky).
            if (!avoidMonolithicUberShaders)
            {
                EnsureValidShader(ref _fullCorridorLightingShader, FullCorridorLightingShaderPath);
                EnsureValidShader(ref _fullSkyBackdropShader, FullSkyBackdropShaderPath);
                EnsureValidShader(ref _waveArtCorridorShader, WaveArtCorridorShaderPath);
            }
            EnsureValidShader(ref _steadyStarryCorridorShader, SteadyStarryCorridorShaderPath);
            EnsureValidShader(ref _steadyArtCorridorShader, SteadyArtCorridorShaderPath);
            EnsureValidShader(ref _steadyRealismCorridorShader, SteadyRealismCorridorShaderPath);
            EnsureValidShader(ref _steadyStarrySkyBackdropShader, SteadyStarrySkyBackdropShaderPath);
            EnsureRealismNoiseLutLoaded();
        }
        else
        {
            EnsureValidShader(ref _mobileCorridorLightingShader, MobileCorridorLightingShaderPath);
            EnsureValidShader(ref _steadyMobileCorridorShader, SteadyMobileCorridorShaderPath);
            EnsureValidShader(ref _mobileSkyBackdropShader, MobileSkyBackdropShaderPath);
        }

        bool vgEffNow = VanGoghSkyActive || _currentVanGoghProgress > 0.001f;
        float vgProgNow = vgEffNow ? _currentVanGoghProgress : 0.0f;
        ImaginationCorridorStyleSpec effectiveActiveNow = (!_vanGoghTexturesBound && _everBoundVanGoghTextures)
            ? _boundActiveStyle
            : _activeImaginationStyle;
        bool activeIsFull = effectiveActiveNow.IsFullWorld;
        bool prevIsFull = _previousImaginationStyle.IsFullWorld;
        bool vgReadyNow = IsValidObject(_vanGoghPanoramaTex) &&
            (activeIsFull || IsValidObject(_vanGoghFlowTex)) &&
            IsValidObject(_vanGoghOilCorridorTex) &&
            IsValidObject(_vanGoghCorridorFlowTex);
        bool prevReadyNow = IsValidObject(_prevStylePanoramaTex) &&
            (prevIsFull || IsValidObject(_prevStyleFlowTex)) &&
            IsValidObject(_prevStyleCorridorTex) &&
            IsValidObject(_prevStyleCorridorFlowTex);
        float styleMotionModeF = Math.Clamp(effectiveActiveNow.MotionMode, 0.0f, 8.0f);
        float stylePrevMotionModeF = Math.Clamp(_previousImaginationStyle.MotionMode, 0.0f, 8.0f);
        bool effectiveWaveNow = _styleWaveActive && vgEffNow;

        CorridorShaderBucket desiredBucket = ResolveDesiredCorridorShaderBucket(
            useMobile,
            vgProgNow,
            vgReadyNow,
            prevReadyNow,
            effectiveWaveNow,
            styleMotionModeF,
            stylePrevMotionModeF,
            activeIsFull,
            prevIsFull,
            avoidMonolithicUberShaders);

        _corridorShaderBucket = CorridorShaderBucket.BaseOrUnset;
        bool upgradedAny = SyncCorridorShaderBucket(desiredBucket);

        SkyShaderBucket desiredSkyBucket = ResolveDesiredSkyShaderBucket(
            useMobile,
            effectiveWaveNow,
            styleMotionModeF,
            activeIsFull,
            vgProgNow,
            vgReadyNow,
            avoidMonolithicUberShaders);
        _skyShaderBucket = SkyShaderBucket.BaseOrUnset;
        if (SyncSkyShaderBucket(desiredSkyBucket))
            upgradedAny = true;

        if (upgradedAny)
        {
            _vanGoghTexturesBound = false;
            _prevStyleTexturesBound = false;
            if (useMobile && !_loggedMobileImaginationShader)
            {
                _loggedMobileImaginationShader = true;
                string adapter = TryGetVideoAdapterName();
                Log.Info($"[JourneyCorridorBackground] Using lightweight mobile Imagination Beast shaders (probeOverride={ForceLightweightImaginationShadersForProbe}, os={OS.GetName()}, adapter={adapter}).");
            }
        }
    }

    private void EnsureImaginationStyleRuntimeReady()
    {
        bool firstActivation = !_imaginationStyleRuntimeReady;
        _imaginationStyleRuntimeReady = true;
        EnsureImaginationShadersUpgraded();
        if (firstActivation)
        {
            MountTheatreStages();
        }
    }

    private void CollectRecursive(Node node)
    {
        if (node == _actorShadowHost ||
            node == _propLayer ||
            node == _asciiCrtOverlay ||
            node == _asciiCrtLowPerfOverlay ||
            node.Name == NCollageTheatreStage.SkyHostName ||
            node.Name == NCollageTheatreStage.WallHostName ||
            node.Name == NCollageTheatreStage.WaveFrontHostName ||
            node.Name == NPicassoTheatreStage.SkyHostName ||
            node.Name == NPicassoTheatreStage.WallHostName ||
            node.Name == NPicassoTheatreStage.WaveFrontHostName ||
            node.Name == NInkWashTheatreStage.SkyHostName ||
            node.Name == NInkWashTheatreStage.WallHostName ||
            node.Name == NInkWashTheatreStage.WaveFrontHostName ||
            node.Name == NAeroTheatreStage.SkyHostName ||
            node.Name == NAeroTheatreStage.WallHostName ||
            node.Name == NAeroTheatreStage.WaveFrontHostName ||
            node.Name == NMaximalistTheatreStage.SkyHostName ||
            node.Name == NMaximalistTheatreStage.WallHostName ||
            node.Name == NMaximalistTheatreStage.WaveFrontHostName ||
            node.Name == NAsciiTheatreStage.SkyHostName ||
            node.Name == NAsciiTheatreStage.WallHostName ||
            node.Name == NAsciiTheatreStage.WaveFrontHostName ||
            node.Name == NRealismTheatreStage.SkyHostName ||
            node.Name == NRealismTheatreStage.WallHostName ||
            node.Name == NRealismTheatreStage.WaveFrontHostName ||
            node.Name == NAsciiCrtScreenOverlay.NodeName ||
            node.Name == NAsciiCrtLowPerfFrameOverlay.NodeName)
            return;

        if (node is CanvasItem ci)
        {
            if (ci.Material is ShaderMaterial mat)
            {
                if (!mat.ResourceLocalToScene)
                {
                    ShaderMaterial dup = (ShaderMaterial)mat.Duplicate();
                    dup.ResourceLocalToScene = true;
                    ci.Material = dup;
                    mat = dup;
                }

                if (!_syncedMaterials.Contains(mat))
                {
                    _syncedMaterials.Add(mat);
                    _syncedMaterialCaches.Add(CreateSyncedMaterialCache(ci, mat));
                }

                if (ci.Name == "SkyBackdrop")
                {
                    if (!_skyBackdropNodes.Contains(ci))
                        _skyBackdropNodes.Add(ci);
                    if (_skyMaterial == null)
                    {
                        _skyMaterial = mat;
                        _skyMaterialInSynced = true;
                    }
                }
                else if (ci.Name == "TyndallFrontVeil" && !_frontVeilMaterials.Contains(mat))
                {
                    _frontVeilMaterials.Add(mat);
                    _frontVeilTextureCaches.Add(new FrontVeilTextureCache { VeilNode = ci });
                }
                else if (ci.Name == "StainedGlassPane" && !_stainedGlassPaneMaterials.Contains(mat))
                {
                    _stainedGlassPaneMaterials.Add(mat);
                    _stainedPaneCaches.Add(new StainedPaneMaterialCache());
                }

                if (ci.Name == "TyndallShaftsBack" || ci.Name == "TyndallFrontVeil")
                {
                    Variant rayIntVar = mat.GetShaderParameter(ParamRayIntensity);
                    float baseRayInt = rayIntVar.VariantType == Variant.Type.Nil
                        ? 0.68f
                        : MathF.Max(0f, rayIntVar.AsSingle());
                    _tyndallNodes.Add((ci, mat, baseRayInt));
                }

                if (ci is TextureRect interiorRect &&
                    ci.Name == "CorridorInterior" &&
                    ci.IsVisibleInTree() &&
                    ResolveSegmentWindowMask(mat) is { } maskTex)
                {
                    Variant sconceYVar = mat.GetShaderParameter(ParamSconceY);
                    float sconceY = sconceYVar.VariantType == Variant.Type.Nil ? 0f : sconceYVar.AsSingle();
                    if (sconceY > 0.01f)
                        _baseSconceY[mat] = sconceY;
                    else if (_baseSconceY.TryGetValue(mat, out float savedSconceY))
                        sconceY = savedSconceY;
                    if (!_baseSconceCoords.TryGetValue(mat, out (Vector4 A, Vector4 B) baseSconce))
                    {
                        baseSconce = (
                            mat.GetShaderParameter(ParamSconceXsA).AsVector4(),
                            mat.GetShaderParameter(ParamSconceXsB).AsVector4());
                        _baseSconceCoords[mat] = baseSconce;
                    }
                    Vector2 rayVec = new(0.24f, 0.56f);
                    ShaderMaterial? tyndallBackMat = interiorRect.GetParent()?.GetNodeOrNull<ColorRect>("TyndallShaftsBack")?.Material as ShaderMaterial;
                    if (!IsValidObject(tyndallBackMat))
                        tyndallBackMat = null;
                    if (tyndallBackMat != null)
                        rayVec = tyndallBackMat.GetShaderParameter(ParamRayVector).AsVector2();

                    Texture2D? interiorTex = interiorRect.Texture;
                    string texPath = IsValidObject(interiorTex) ? (interiorTex!.ResourcePath ?? string.Empty) : string.Empty;
                    string variantTag = ResolveStainedGlassVariantTag(texPath);
                    TextureRect? existingPaneNode = interiorRect.GetParent()?.GetNodeOrNull<TextureRect>("StainedGlassPane");
                    if (!IsValidObject(existingPaneNode))
                        existingPaneNode = null;
                    ShaderMaterial? existingPaneMat = existingPaneNode?.Material as ShaderMaterial;
                    if (!IsValidObject(existingPaneMat))
                        existingPaneMat = null;

                    _activeSegmentMasks.Add(new SegmentMaskInfo
                    {
                        InteriorRect = interiorRect,
                        InteriorMaterial = mat,
                        TyndallBackMaterial = tyndallBackMat,
                        WindowMask = maskTex,
                        WindowMaskPath = maskTex.ResourcePath ?? string.Empty,
                        SconceY = sconceY > 0.01f ? sconceY : 0.299f,
                        BaseSconceXsA = baseSconce.A,
                        BaseSconceXsB = baseSconce.B,
                        RayVector = rayVec.LengthSquared() > 0.001f ? rayVec : new Vector2(0.24f, 0.56f),
                        VariantTag = variantTag,
                        StainedGlassPaneNode = existingPaneNode,
                        StainedGlassPaneMaterial = existingPaneMat,
                    });
                }
            }

            string name = ci.Name.ToString();
            if (name.StartsWith("DayOnly", StringComparison.Ordinal))
            {
                // Let upgraded shader-painted gouache clouds own the daytime sky cleanly (zero flat oval sprites!)
                float alphaScale = name.Contains("Cloud", StringComparison.OrdinalIgnoreCase) ? 0.0f : 1.0f;
                _dayOnlyNodes.Add(CreateMoodNodeEntry(ci, alphaScale));
            }
            else if (name.StartsWith("DuskOnly", StringComparison.Ordinal))
            {
                // Keep dusk cloud sprites disabled so backlit procedural gouache cloud banks stay clean & fast
                float alphaScale = name.Contains("Cloud", StringComparison.OrdinalIgnoreCase) ? 0.0f : 1.0f;
                _duskOnlyNodes.Add(CreateMoodNodeEntry(ci, alphaScale));
            }
            else if (name.StartsWith("NightOnly", StringComparison.Ordinal))
            {
                float alphaScale = name.Contains("Star", StringComparison.OrdinalIgnoreCase) ? 0.48f : 1.0f;
                bool isStarGlints = name.Equals("NightOnlyStarGlints", StringComparison.Ordinal);
                _nightOnlyNodes.Add(CreateMoodNodeEntry(ci, alphaScale, isStarGlints));
            }
            else if (name.StartsWith("LanternGlow", StringComparison.Ordinal))
            {
                Vector2 baseScale = ci switch
                {
                    Node2D n2d => n2d.Scale,
                    Control ctrl => ctrl.Scale,
                    _ => Vector2.One,
                };
                _lanternEntries.Add((ci, ResolveLanternGroup(ci.Name), baseScale));
            }

            if (ci is CpuParticles2D particles && name.Contains("DustMotes", StringComparison.Ordinal))
                _dustMotes.Add(particles);
        }

        int count = node.GetChildCount();
        for (int i = 0; i < count; i++)
            CollectRecursive(node.GetChild(i));
    }

    private static float Smoothstep(float edge0, float edge1, float x)
    {
        float t = Math.Clamp((x - edge0) / MathF.Max(edge1 - edge0, 1e-5f), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private void ComputeCelestialState(
        float phase01,
        out float wd,
        out float wk,
        out float wn,
        out float dawnCoolBias,
        out Vector2 sunPos,
        out float sunVis,
        out Vector2 moonPos,
        out float moonVis,
        out Vector2 dynamicRay,
        out float beamScale,
        out float shadowDirX)
    {
        float p = phase01 % 1.0f;
        if (p < 0f)
            p += 1.0f;

        // Smooth periodic Dawn (1.0 around phase=0.0/1.0) vs Sunset (0.0 around phase=0.5),
        // transitioning exclusively across Noon (0.25) and Midnight (0.75) where twilight weight == 0.
        float dawnRaw = 0.5f + 0.5f * MathF.Cos(p * MathF.PI * 2.0f);
        dawnCoolBias = Smoothstep(0.18f, 0.82f, dawnRaw);

        // Solar arc spans [0.00 .. 0.50]: Dawn left -> High Noon center-top -> Dusk right
        float u = Math.Clamp(p / 0.50f, 0f, 1f);
        bool isSunHalf = p < 0.50f;
        float sunElev = isSunHalf ? MathF.Sin(u * MathF.PI) : 0f;
        sunPos = new Vector2(Mathf.Lerp(0.10f, 0.90f, u), 0.96f - 0.78f * MathF.Pow(MathF.Max(sunElev, 0f), 0.78f));
        sunVis = isSunHalf ? Smoothstep(0.00f, 0.09f, sunElev) : 0f;

        // Lunar arc spans [0.50 .. 1.00]: Moonrise left -> Midnight center-top -> Moonset right
        float v = Math.Clamp((p - 0.50f) / 0.50f, 0f, 1f);
        float moonElev = !isSunHalf ? MathF.Sin(v * MathF.PI) : 0f;
        moonPos = new Vector2(Mathf.Lerp(0.10f, 0.90f, v), 0.96f - 0.76f * MathF.Pow(MathF.Max(moonElev, 0f), 0.78f));
        moonVis = !isSunHalf ? Smoothstep(0.00f, 0.09f, moonElev) : 0f;

        // Continuous mood weights: Dawn (0.00/0.96) & Sunset (0.44..0.54) drive twilight;
        // High Day (0.14..0.38) drives crisp Daylight; Night (0.56..0.92) drives Starry Night
        // with cool blue-hour moonrise/moonset transition!
        float dayCore = isSunHalf ? Smoothstep(0.08f, 0.20f, u) * (1f - Smoothstep(0.80f, 0.92f, u)) : 0f;
        float nightCore = !isSunHalf ? Smoothstep(0.04f, 0.20f, v) * (1f - Smoothstep(0.80f, 0.96f, v)) : 0f;
        float twilightBand = Math.Clamp(1f - dayCore - nightCore, 0f, 1f);

        float sum = MathF.Max(dayCore + twilightBand + nightCore, 1e-4f);
        wd = dayCore / sum;
        wk = twilightBand / sum;
        wn = nightCore / sum;

        // Continuously sweeping directional light vector:
        //   Sun/Moon on LEFT  -> rays sweep down-RIGHT (+rayX)
        //   Sun/Moon OVERHEAD -> rays fall steeply straight DOWN (rayX = 0)
        //   Sun/Moon on RIGHT -> rays sweep down-LEFT  (-rayX)
        if (isSunHalf)
        {
            float c = MathF.Cos(u * MathF.PI); // +1 at dawn -> 0 at noon -> -1 at dusk
            float rayX = c * 0.44f;
            float rayY = Mathf.Lerp(0.46f, 0.62f, MathF.Abs(c));
            dynamicRay = new Vector2(rayX, rayY);
            // Keep gentle luminous overhead presence at High Noon instead of going completely flat
            float noonCalm = Mathf.Lerp(0.76f, 1.02f, MathF.Abs(c));
            beamScale = (0.20f + 0.82f * Smoothstep(0.00f, 0.14f, sunElev)) * noonCalm;
            shadowDirX = c * 1.05f;
        }
        else
        {
            float c = MathF.Cos(v * MathF.PI); // +1 at moonrise -> 0 at midnight -> -1 at moonset
            float rayX = c * 0.36f;
            float rayY = Mathf.Lerp(0.46f, 0.58f, MathF.Abs(c));
            dynamicRay = new Vector2(rayX, rayY);
            float midnightCalm = Mathf.Lerp(0.78f, 0.98f, MathF.Abs(c));
            beamScale = (0.18f + 0.78f * Smoothstep(0.00f, 0.14f, moonElev)) * midnightCalm;
            shadowDirX = c * 0.88f;
        }
    }

    private static bool Changed(float a, float b) => MathF.Abs(a - b) > 1e-5f;
    private static bool Changed(Vector2 a, Vector2 b) => a.DistanceSquaredTo(b) > 1e-10f;
    private static bool Changed(Vector3 a, Vector3 b) => a.DistanceSquaredTo(b) > 1e-10f;

    private static readonly ImaginationCorridorStyleSpec[] AllImaginationStyles =
    [
        ImaginationCorridorStyleSpec.StarryNight,
        ImaginationCorridorStyleSpec.Collage,
        ImaginationCorridorStyleSpec.Picasso,
        ImaginationCorridorStyleSpec.InkWash,
        ImaginationCorridorStyleSpec.Aero,
        ImaginationCorridorStyleSpec.Maximalist,
        ImaginationCorridorStyleSpec.Ascii,
        ImaginationCorridorStyleSpec.Realism,
    ];

    private static bool ShouldReuseCorridorAsPanorama(ImaginationCorridorStyleSpec style) =>
        style.IsFullWorld ||
        string.Equals(style.SkyPanoramaTexPath, style.CorridorTexPath, StringComparison.Ordinal);

    private static void AddStyleTexturePaths(ImaginationCorridorStyleSpec style, HashSet<string> target)
    {
        if (!string.IsNullOrWhiteSpace(style.CorridorTexPath))
            target.Add(style.CorridorTexPath);
        if (!string.IsNullOrWhiteSpace(style.CorridorFlowTexPath))
            target.Add(style.CorridorFlowTexPath);
        if (!ShouldReuseCorridorAsPanorama(style) && !string.IsNullOrWhiteSpace(style.SkyPanoramaTexPath))
            target.Add(style.SkyPanoramaTexPath);
        if (!style.IsFullWorld && !string.IsNullOrWhiteSpace(style.SkyFlowTexPath))
            target.Add(style.SkyFlowTexPath);
    }

    /// <summary>
    /// Non-blocking background preload of every painting-style corridor &amp; sky texture in Standard mode
    /// so boss combat entry avoids a multi-second synchronous PNG decode hitch.
    /// </summary>
    public void RequestThreadedPrewarmAllImaginationStyles()
    {
        if (ThingsPerfProfile.IsLowPerfEnabled || _deterministicTimeOverride.HasValue || NonInteractiveMode.IsActive)
            return;

        for (int i = 0; i < AllImaginationStyles.Length; i++)
            RequestThreadedPrewarmStyle(AllImaginationStyles[i]);
        RequestThreadedTexturePath(RealismNoiseLutTexPath);
    }

    /// <summary>
    /// Requests non-blocking Godot worker-thread loading for a single painting style's textures.
    /// </summary>
    public void RequestThreadedPrewarmStyle(ImaginationCorridorStyleSpec style)
    {
        if (style == null || _deterministicTimeOverride.HasValue || NonInteractiveMode.IsActive)
            return;

        RequestThreadedTexturePath(style.CorridorTexPath);
        RequestThreadedTexturePath(style.CorridorFlowTexPath);
        if (!ShouldReuseCorridorAsPanorama(style))
            RequestThreadedTexturePath(style.SkyPanoramaTexPath);
        if (!style.IsFullWorld)
            RequestThreadedTexturePath(style.SkyFlowTexPath);
        if (string.Equals(style.StyleId, ImaginationCorridorStyleSpec.RealismStyleId, StringComparison.Ordinal))
            RequestThreadedTexturePath(RealismNoiseLutTexPath);
    }

    /// <summary>
    /// Advances the bounded 1–2 beat low-performance threaded lookahead window during live death flashbacks
    /// and drains any completed threaded requests outside active/previous/lookahead styles so VRAM stays bounded.
    /// </summary>
    public void SetLowPerfThreadedLookaheadStyles(string? lookaheadStyleA, string? lookaheadStyleB = null)
    {
        if (_deterministicTimeOverride.HasValue || NonInteractiveMode.IsActive)
            return;

        _threadedLowPerfKeepPaths.Clear();
        AddStyleTexturePaths(_activeImaginationStyle, _threadedLowPerfKeepPaths);
        AddStyleTexturePaths(_previousImaginationStyle, _threadedLowPerfKeepPaths);

        for (int i = 0; i < AllImaginationStyles.Length; i++)
        {
            ImaginationCorridorStyleSpec style = AllImaginationStyles[i];
            bool wanted =
                (!string.IsNullOrEmpty(lookaheadStyleA) && string.Equals(style.StyleId, lookaheadStyleA, StringComparison.Ordinal)) ||
                (!string.IsNullOrEmpty(lookaheadStyleB) && string.Equals(style.StyleId, lookaheadStyleB, StringComparison.Ordinal));
            if (!wanted)
                continue;

            AddStyleTexturePaths(style, _threadedLowPerfKeepPaths);
            if (string.Equals(style.StyleId, ImaginationCorridorStyleSpec.RealismStyleId, StringComparison.Ordinal))
                _threadedLowPerfKeepPaths.Add(RealismNoiseLutTexPath);
            RequestThreadedPrewarmStyle(style);
        }

        DrainLoadedThreadedStyleTextures(cacheCompleted: false);
    }

    private void RequestThreadedTexturePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) ||
            _deterministicTimeOverride.HasValue ||
            NonInteractiveMode.IsActive ||
            _threadedStyleTexRequests.Contains(path))
        {
            return;
        }

        if (string.Equals(path, RealismNoiseLutTexPath, StringComparison.Ordinal))
        {
            if (IsValidObject(_realismNoiseLutTex) || _realismNoiseLutMissing)
                return;
        }
        else if (_styleTexCache.TryGetValue(path, out Texture2D? cached) && IsValidObject(cached))
        {
            return;
        }

        if (!ResourceLoader.Exists(path))
            return;

        try
        {
            if (ResourceLoader.HasCached(path))
                return;

            ResourceLoader.ThreadLoadStatus existing = ResourceLoader.LoadThreadedGetStatus(path);
            if (existing == ResourceLoader.ThreadLoadStatus.InProgress ||
                existing == ResourceLoader.ThreadLoadStatus.Loaded)
            {
                _threadedStyleTexRequests.Add(path);
                return;
            }

            if (ResourceLoader.LoadThreadedRequest(path, "", useSubThreads: false, ResourceLoader.CacheMode.Reuse) == Error.Ok)
                _threadedStyleTexRequests.Add(path);
        }
        catch (Exception ex)
        {
            Log.Warn($"[NJourneyCorridorBackground] Threaded texture preload failed for {path}: {ex.Message}");
        }
    }

    private Texture2D? TryConsumeLoadedThreadedTexture(string path, out bool isInProgress)
    {
        isInProgress = false;
        if (!_threadedStyleTexRequests.Contains(path))
            return null;

        try
        {
            ResourceLoader.ThreadLoadStatus status = ResourceLoader.LoadThreadedGetStatus(path);
            if (status == ResourceLoader.ThreadLoadStatus.Loaded)
            {
                _threadedStyleTexRequests.Remove(path);
                _threadedLowPerfKeepPaths.Remove(path);
                if (ResourceLoader.LoadThreadedGet(path) is Texture2D threadedTex && IsValidObject(threadedTex))
                    return threadedTex;
                return null;
            }

            if (status == ResourceLoader.ThreadLoadStatus.InProgress)
            {
                isInProgress = true;
                return null;
            }

            // Failed or InvalidResource: drop stale tracking so callers fall back cleanly.
            _threadedStyleTexRequests.Remove(path);
            _threadedLowPerfKeepPaths.Remove(path);
        }
        catch (Exception ex)
        {
            _threadedStyleTexRequests.Remove(path);
            _threadedLowPerfKeepPaths.Remove(path);
            Log.Warn($"[NJourneyCorridorBackground] Threaded texture collect failed for {path}: {ex.Message}");
        }

        return null;
    }

    private void DrainLoadedThreadedStyleTextures(bool cacheCompleted)
    {
        if (_threadedStyleTexRequests.Count == 0)
            return;

        List<string>? toRemove = null;
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        foreach (string path in _threadedStyleTexRequests)
        {
            try
            {
                ResourceLoader.ThreadLoadStatus status = ResourceLoader.LoadThreadedGetStatus(path);
                if (status == ResourceLoader.ThreadLoadStatus.Loaded)
                {
                    if (lowPerf && !cacheCompleted && _threadedLowPerfKeepPaths.Contains(path))
                    {
                        // Keep completed low-perf lookahead ready until its upcoming beat consumes it,
                        // leaving _styleTexCache strictly bounded to active + previous styles.
                        continue;
                    }

                    (toRemove ??= new List<string>(4)).Add(path);
                    Resource? res = ResourceLoader.LoadThreadedGet(path);
                    if (cacheCompleted && !lowPerf && res is Texture2D tex && IsValidObject(tex))
                    {
                        if (string.Equals(path, RealismNoiseLutTexPath, StringComparison.Ordinal))
                            _realismNoiseLutTex = tex;
                        else
                            _styleTexCache[path] = tex;
                    }
                }
                else if (status != ResourceLoader.ThreadLoadStatus.InProgress)
                {
                    (toRemove ??= new List<string>(4)).Add(path);
                }
            }
            catch (Exception ex)
            {
                (toRemove ??= new List<string>(4)).Add(path);
                Log.Warn($"[NJourneyCorridorBackground] Threaded texture drain skipped for {path}: {ex.Message}");
            }
        }

        if (toRemove != null)
        {
            for (int i = 0; i < toRemove.Count; i++)
                _threadedStyleTexRequests.Remove(toRemove[i]);
        }
    }

    /// <summary>
    /// Idempotently pre-loads every painting-style corridor &amp; sky texture into <see cref="_styleTexCache"/>
    /// so rapid multi-world transitions (such as the 8-form flashback death sequence) incur zero disk-load hitch.
    /// </summary>
    public void PrewarmAllImaginationStyleTextures()
    {
        // Under Act 3 low-performance mode (or mobile GPUs), avoid the ~97.5 MB raw VRAM burst of
        // synchronously loading all 25 uncompressed painting-style PNGs up front; load each style lazily.
        if (ThingsPerfProfile.IsLowPerfEnabled)
            return;

        for (int i = 0; i < AllImaginationStyles.Length; i++)
        {
            ImaginationCorridorStyleSpec style = AllImaginationStyles[i];
            LoadStyleTextureCached(style.CorridorTexPath);
            LoadStyleTextureCached(style.CorridorFlowTexPath);
            if (!ShouldReuseCorridorAsPanorama(style))
                LoadStyleTextureCached(style.SkyPanoramaTexPath);
            if (!style.IsFullWorld)
                LoadStyleTextureCached(style.SkyFlowTexPath);
        }
        EnsureRealismNoiseLutLoaded();
    }

    /// <summary>
    /// Drops cached painting-style corridor/sky textures from <see cref="_styleTexCache"/> except those
    /// belonging to <paramref name="keepStyleA"/> and <paramref name="keepStyleB"/> when low-performance
    /// mode is active, keeping streaming 8-form death flashbacks bounded to ~1–2 active styles in VRAM.
    /// Does not dispose shared Godot resources directly so live shader uniform bindings stay valid.
    /// </summary>
    public void EvictLowPerfStyleTexturesExcept(string? keepStyleA, string? keepStyleB = null)
    {
        if (!ThingsPerfProfile.IsLowPerfEnabled || _styleTexCache.Count == 0)
            return;

        var keepPaths = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < AllImaginationStyles.Length; i++)
        {
            ImaginationCorridorStyleSpec style = AllImaginationStyles[i];
            if ((!string.IsNullOrEmpty(keepStyleA) && string.Equals(style.StyleId, keepStyleA, StringComparison.Ordinal)) ||
                (!string.IsNullOrEmpty(keepStyleB) && string.Equals(style.StyleId, keepStyleB, StringComparison.Ordinal)))
            {
                AddStyleTexturePaths(style, keepPaths);
            }
        }

        List<string>? toRemove = null;
        foreach (string key in _styleTexCache.Keys)
        {
            if (!keepPaths.Contains(key))
            {
                toRemove ??= new List<string>(_styleTexCache.Count);
                toRemove.Add(key);
            }
        }

        if (toRemove != null)
        {
            for (int i = 0; i < toRemove.Count; i++)
                _styleTexCache.Remove(toRemove[i]);
        }
    }

    private static bool IsValidObject<T>(T? obj) where T : GodotObject =>
        obj != null && GodotObject.IsInstanceValid(obj);

    private static T? LoadValidResource<T>(string path) where T : Resource
    {
        if (string.IsNullOrWhiteSpace(path) || !ResourceLoader.Exists(path))
            return null;

        T? loaded = ResourceLoader.Load<T>(path, cacheMode: ResourceLoader.CacheMode.Reuse);
        if (IsValidObject(loaded))
            return loaded;

        // If an external cache cleanup (e.g. AssetCache eviction or QuickSL reload) disposed the
        // managed Godot wrapper while the path remains in ResourceCache, reload an uncached wrapper.
        loaded = ResourceLoader.Load<T>(path, cacheMode: ResourceLoader.CacheMode.Ignore);
        return IsValidObject(loaded) ? loaded : null;
    }

    private T? TryJoinThreadedResource<T>(string path) where T : Resource
    {
        if (string.IsNullOrWhiteSpace(path) || !ResourceLoader.Exists(path))
            return null;
        try
        {
            ResourceLoader.ThreadLoadStatus status = ResourceLoader.LoadThreadedGetStatus(path);
            if (status == ResourceLoader.ThreadLoadStatus.InProgress ||
                status == ResourceLoader.ThreadLoadStatus.Loaded)
            {
                _threadedStyleTexRequests.Remove(path);
                _threadedLowPerfKeepPaths.Remove(path);
                if (ResourceLoader.LoadThreadedGet(path) is T joined && IsValidObject(joined))
                    return joined;
            }
        }
        catch (Exception ex)
        {
            _threadedStyleTexRequests.Remove(path);
            _threadedLowPerfKeepPaths.Remove(path);
            Log.Warn($"[NJourneyCorridorBackground] Threaded join failed for {path}: {ex.Message}");
        }
        return LoadValidResource<T>(path);
    }

    private static Shader? EnsureValidShader(ref Shader? slot, string path)
    {
        if (IsValidObject(slot))
            return slot;
        slot = LoadValidResource<Shader>(path);
        return slot;
    }

    private static Texture2D? TryGetValidTextureParam(ShaderMaterial? mat, StringName param)
    {
        if (!IsValidObject(mat))
            return null;
        return mat!.GetShaderParameter(param).AsGodotObject() is Texture2D tex && IsValidObject(tex)
            ? tex
            : null;
    }

    private static Texture2D? EnsureValidWindowMask(SegmentMaskInfo seg)
    {
        if (IsValidObject(seg.WindowMask))
            return seg.WindowMask;

        Texture2D? fromInterior = TryGetValidTextureParam(seg.InteriorMaterial, ParamWindowMask);
        if (fromInterior != null)
        {
            seg.WindowMask = fromInterior;
            return fromInterior;
        }

        if (seg.WindowMaskMissing || string.IsNullOrWhiteSpace(seg.WindowMaskPath))
        {
            seg.WindowMask = null;
            return null;
        }

        if (!ResourceLoader.Exists(seg.WindowMaskPath))
        {
            seg.WindowMaskMissing = true;
            seg.WindowMask = null;
            return null;
        }

        Texture2D? reloaded = LoadValidResource<Texture2D>(seg.WindowMaskPath);
        seg.WindowMask = reloaded;
        if (reloaded != null)
        {
            if (IsValidObject(seg.InteriorMaterial) && TryGetValidTextureParam(seg.InteriorMaterial, ParamWindowMask) == null)
                seg.InteriorMaterial!.SetShaderParameter(ParamWindowMask, reloaded);
            if (IsValidObject(seg.TyndallBackMaterial) && TryGetValidTextureParam(seg.TyndallBackMaterial, ParamWindowMask) == null)
                seg.TyndallBackMaterial!.SetShaderParameter(ParamWindowMask, reloaded);
        }
        return reloaded;
    }

    private Texture2D? LoadStyleTextureCached(string path) =>
        TryLoadStyleTextureCached(path, allowDeferIfInProgress: false, out _);

    private Texture2D? TryLoadStyleTextureCached(string path, bool allowDeferIfInProgress, out bool deferred)
    {
        deferred = false;
        if (string.IsNullOrWhiteSpace(path))
            return null;
        if (_styleTexCache.TryGetValue(path, out Texture2D? cached) && IsValidObject(cached))
            return cached;

        bool inProgress = false;
        if (allowDeferIfInProgress && !_threadedStyleTexRequests.Contains(path))
        {
            RequestThreadedTexturePath(path);
            if (ThingsPerfProfile.IsLowPerfEnabled && _threadedStyleTexRequests.Contains(path))
                _threadedLowPerfKeepPaths.Add(path);
        }

        if (_threadedStyleTexRequests.Contains(path))
        {
            Texture2D? threaded = TryConsumeLoadedThreadedTexture(path, out inProgress);
            if (threaded != null)
            {
                _styleTexCache[path] = threaded;
                return threaded;
            }
            if (inProgress && allowDeferIfInProgress)
            {
                deferred = true;
                return null;
            }
        }

        Texture2D? loaded = inProgress
            ? TryJoinThreadedResource<Texture2D>(path)
            : LoadValidResource<Texture2D>(path);
        if (loaded != null)
            _styleTexCache[path] = loaded;
        else
            _styleTexCache.Remove(path);
        return loaded;
    }

    private void ApplyAllParameters()
    {
        bool celestialActivelyChanging = EnableCelestialCycle &&
            !_celestialTargetLocked &&
            !_deterministicPhaseOverride.HasValue &&
            !_deterministicTimeOverride.HasValue;
        if (!_paramsDirty &&
            !celestialActivelyChanging &&
            !_deterministicTimeOverride.HasValue &&
            !_styleWaveActive &&
            _fadeDuration <= 0.0001f &&
            _eclipseFadeDuration <= 0.0001f &&
            _vanGoghFadeDuration <= 0.0001f &&
            _vanGoghSurgeDecayDuration <= 0.0001f &&
            _stainedGlassFadeDuration <= 0.0001f &&
            _refractPulseDecayDuration <= 0.0001f &&
            _threadedStyleTexRequests.Count == 0 &&
            !_needsTexRebindOnNextApply)
        {
            float settledT = _elapsedTime;
            bool vgEffSettled = VanGoghSkyActive || _currentVanGoghProgress > 0.001f;
            if (_imaginationStyleRuntimeReady)
            {
                SyncActiveMountedTheatreStages(
                    settledT,
                    _cachedStyleMotionModeF,
                    _cachedStylePrevMotionModeF,
                    _cachedVgActiveProg,
                    vgEffSettled,
                    effectiveWaveActive: false,
                    styleWaveProgF: 0f,
                    activeWaveSdfMode: 0);
            }

            if ((vgEffSettled && _cachedVgActiveProg > 0.005f &&
                 (ImaginationCorridorStyleSpec.IsAsciiMotionMode(_cachedStyleMotionModeF) ||
                  ImaginationCorridorStyleSpec.IsAsciiMotionMode(_cachedStylePrevMotionModeF))) ||
                IsValidObject(_asciiCrtOverlay) ||
                IsValidObject(_asciiCrtLowPerfOverlay))
            {
                SyncAsciiCrtScreenOverlay(
                    vgEffSettled,
                    _cachedVgActiveProg,
                    _cachedStyleMotionModeF,
                    _cachedStylePrevMotionModeF,
                    waveActive: false,
                    waveProgress: 0f);
            }

            if (_hasVisibleAnimatedLanterns)
                UpdateLanternVisuals(settledT, _cachedLanternStrength, _cachedOilFlickerBlend);

            if (EnableActorLightIntegration && IsInsideTree())
            {
                UpdateActorLighting(
                    _cachedWd, _cachedWk, _cachedWn, _cachedDawnCoolBias,
                    _cachedVgActiveProg, _cachedVgActiveSurge, -1.0f,
                    _cachedActiveRay, _cachedDynamicFlag, _cachedCorridorBeamScale, _cachedShadowDirX,
                    _cachedStyleActorShadowVec, _cachedStyleActorKeyVec, _cachedStyleActorRimVec, _cachedStyleFloorShadowVec);
            }
            return;
        }

        float t = _deterministicTimeOverride ?? _elapsedTime;
        float scrollNorm = _scrollPx / SegmentNominalWidth;

        float wd;
        float wk;
        float wn;
        float dawnCoolBias = 0f;
        Vector2 sunPos = new(0.16f, 0.22f);
        float sunVis = 0f;
        Vector2 moonPos = new(0.16f, 0.24f);
        float moonVis = 0f;
        Vector2 activeRay = new(0.24f, 0.56f);
        float beamScale = 1.0f;
        float shadowDirX = 0.58f;
        float dynamicFlag = 0.0f;

        if (EnableCelestialCycle)
        {
            float phase = _deterministicPhaseOverride ?? _celestialPhase;
            ComputeCelestialState(
                phase,
                out wd,
                out wk,
                out wn,
                out dawnCoolBias,
                out sunPos,
                out sunVis,
                out moonPos,
                out moonVis,
                out activeRay,
                out beamScale,
                out shadowDirX);
            _currentWeights = new Vector3(wd, wk, wn);
            _activeMood = wn >= 0.48f
                ? JourneySkyMood.StarryNight
                : (wk >= 0.42f ? JourneySkyMood.Dusk : JourneySkyMood.Daylight);
            dynamicFlag = 1.0f;
        }
        else
        {
            wd = _currentWeights.X;
            wk = _currentWeights.Y;
            wn = _currentWeights.Z;
            shadowDirX = wd * 0.56f + wk * 0.78f + wn * 0.48f;
        }

        CurrentRayVector = activeRay;
        CurrentShadowDirX = shadowDirX;
        float dynamicFloorSlopeX = (activeRay.X / MathF.Max(activeRay.Y, 0.10f)) * 0.56f;

        float shaderTimeSec = _deterministicTimeOverride ?? -1.0f;
        Vector2 rayToApply = EnableCelestialCycle ? activeRay : new Vector2(0.24f, 0.56f);
        float slopeToApply = EnableCelestialCycle ? dynamicFloorSlopeX : 0.24f;

        bool vgEffectiveActive = VanGoghSkyActive || _currentVanGoghProgress > 0.001f;
        float vgActiveProg = vgEffectiveActive ? _currentVanGoghProgress : 0.0f;
        float vgActiveSurge = vgEffectiveActive ? _currentVanGoghSurge : 0.0f;
        bool needVgTex = vgEffectiveActive && vgActiveProg > 0.001f;
        if (needVgTex || (_styleWaveActive && vgEffectiveActive))
        {
            EnsureImaginationStyleRuntimeReady();
        }
        bool isLiveLowPerfStreaming = ThingsPerfProfile.IsLowPerfEnabled &&
            !_deterministicTimeOverride.HasValue &&
            !NonInteractiveMode.IsActive;
        bool activeIsFullWorld = _activeImaginationStyle.IsFullWorld;
        bool prevIsFullWorld = _previousImaginationStyle.IsFullWorld;
        if (_vanGoghTexturesBound &&
            (!IsValidObject(_vanGoghPanoramaTex) ||
             (!activeIsFullWorld && !IsValidObject(_vanGoghFlowTex)) ||
             !IsValidObject(_vanGoghOilCorridorTex) ||
             !IsValidObject(_vanGoghCorridorFlowTex)))
        {
            _vanGoghTexturesBound = false;
        }
        bool activeReuseCorridorAsPano = ShouldReuseCorridorAsPanorama(_activeImaginationStyle);
        bool canHoldBoundActive = _everBoundVanGoghTextures &&
            IsValidObject(_vanGoghOilCorridorTex) &&
            IsValidObject(_vanGoghPanoramaTex) &&
            IsValidObject(_vanGoghCorridorFlowTex) &&
            (_boundActiveStyle.IsFullWorld || IsValidObject(_vanGoghFlowTex));
        bool allowDeferActive = !_deterministicTimeOverride.HasValue &&
            (_inLiveDeathFlashback || isLiveLowPerfStreaming) &&
            canHoldBoundActive;
        bool activeDeferred = false;
        if (needVgTex && !_vanGoghTexturesBound)
        {
            Texture2D? corridorTex = TryLoadStyleTextureCached(_activeImaginationStyle.CorridorTexPath, allowDeferActive, out bool corridorDeferred);
            Texture2D? corridorFlowTex = TryLoadStyleTextureCached(_activeImaginationStyle.CorridorFlowTexPath, allowDeferActive, out bool corridorFlowDeferred);
            bool skyPanoDeferred = false;
            Texture2D? skyPanoTex = activeReuseCorridorAsPano
                ? null
                : TryLoadStyleTextureCached(_activeImaginationStyle.SkyPanoramaTexPath, allowDeferActive, out skyPanoDeferred);
            bool skyFlowDeferred = false;
            Texture2D? skyFlowTex = activeIsFullWorld
                ? null
                : TryLoadStyleTextureCached(_activeImaginationStyle.SkyFlowTexPath, allowDeferActive, out skyFlowDeferred);
            if (corridorDeferred || corridorFlowDeferred || skyPanoDeferred || skyFlowDeferred)
            {
                activeDeferred = true;
            }
            else
            {
                _vanGoghOilCorridorTex = corridorTex ?? LoadStyleTextureCached(VanGoghOilCorridorTexPath);
                _vanGoghPanoramaTex = activeReuseCorridorAsPano
                    ? _vanGoghOilCorridorTex
                    : (skyPanoTex ?? LoadStyleTextureCached(VanGoghPanoramaTexPath));
                _vanGoghFlowTex = activeIsFullWorld
                    ? null
                    : (skyFlowTex ?? LoadStyleTextureCached(VanGoghFlowTexPath));
                _vanGoghCorridorFlowTex = corridorFlowTex ?? LoadStyleTextureCached(VanGoghCorridorFlowTexPath);
                _boundActiveStyle = _activeImaginationStyle;
            }
        }
        ImaginationCorridorStyleSpec renderActiveStyle = activeDeferred ? _boundActiveStyle : _activeImaginationStyle;
        bool renderActiveIsFullWorld = renderActiveStyle.IsFullWorld;
        bool vgTexturesLoaded = IsValidObject(_vanGoghPanoramaTex) &&
            (renderActiveIsFullWorld || IsValidObject(_vanGoghFlowTex)) &&
            IsValidObject(_vanGoghOilCorridorTex) &&
            IsValidObject(_vanGoghCorridorFlowTex);

        if (_prevStyleTexturesBound &&
            (!IsValidObject(_prevStylePanoramaTex) ||
             (!prevIsFullWorld && !IsValidObject(_prevStyleFlowTex)) ||
             !IsValidObject(_prevStyleCorridorTex) ||
             !IsValidObject(_prevStyleCorridorFlowTex)))
        {
            _prevStyleTexturesBound = false;
        }
        bool prevReuseCorridorAsPano = ShouldReuseCorridorAsPanorama(_previousImaginationStyle);
        bool allowDeferPrev = !_deterministicTimeOverride.HasValue &&
            (_inLiveDeathFlashback || isLiveLowPerfStreaming);
        bool prevDeferred = false;
        if (needVgTex && _styleWaveActive && !_prevStyleTexturesBound)
        {
            Texture2D? prevCorridor = TryLoadStyleTextureCached(_previousImaginationStyle.CorridorTexPath, allowDeferPrev, out bool prevCorridorDeferred);
            Texture2D? prevCorridorFlow = TryLoadStyleTextureCached(_previousImaginationStyle.CorridorFlowTexPath, allowDeferPrev, out bool prevFlowDeferred);
            bool prevSkyPanoDeferred = false;
            Texture2D? prevSkyPano = prevReuseCorridorAsPano
                ? null
                : TryLoadStyleTextureCached(_previousImaginationStyle.SkyPanoramaTexPath, allowDeferPrev, out prevSkyPanoDeferred);
            bool prevSkyFlowDeferred = false;
            Texture2D? prevSkyFlow = prevIsFullWorld
                ? null
                : TryLoadStyleTextureCached(_previousImaginationStyle.SkyFlowTexPath, allowDeferPrev, out prevSkyFlowDeferred);
            if (prevCorridorDeferred || prevFlowDeferred || prevSkyPanoDeferred || prevSkyFlowDeferred)
            {
                prevDeferred = true;
            }
            else
            {
                _prevStyleCorridorTex = prevCorridor
                    ?? (IsValidObject(_vanGoghOilCorridorTex) ? _vanGoghOilCorridorTex : null);
                _prevStylePanoramaTex = prevReuseCorridorAsPano
                    ? _prevStyleCorridorTex
                    : (prevSkyPano ?? (IsValidObject(_vanGoghPanoramaTex) ? _vanGoghPanoramaTex : null));
                _prevStyleFlowTex = prevIsFullWorld
                    ? null
                    : (prevSkyFlow ?? (IsValidObject(_vanGoghFlowTex) ? _vanGoghFlowTex : LoadStyleTextureCached(VanGoghFlowTexPath)));
                _prevStyleCorridorFlowTex = prevCorridorFlow
                    ?? (IsValidObject(_vanGoghCorridorFlowTex) ? _vanGoghCorridorFlowTex : null);
            }
        }
        bool prevTexturesLoaded = !prevDeferred &&
            IsValidObject(_prevStylePanoramaTex) &&
            (prevIsFullWorld || IsValidObject(_prevStyleFlowTex)) &&
            IsValidObject(_prevStyleCorridorTex) &&
            IsValidObject(_prevStyleCorridorFlowTex);

        bool useMobileRuntime = IsMobileRuntime();
        bool avoidMonolithicUberShaders = ShouldAvoidMonolithicUberShaders(useMobileRuntime);
        bool effectiveWaveActiveNow = _styleWaveActive && vgEffectiveActive;
        float styleMotionModeF = Math.Clamp(renderActiveStyle.MotionMode, 0.0f, 8.0f);
        float stylePrevMotionModeF = Math.Clamp(_previousImaginationStyle.MotionMode, 0.0f, 8.0f);
        if (_imaginationStyleRuntimeReady)
        {
            CorridorShaderBucket desiredBucket = ResolveDesiredCorridorShaderBucket(
                useMobileRuntime,
                vgActiveProg,
                vgTexturesLoaded,
                prevTexturesLoaded,
                effectiveWaveActiveNow,
                styleMotionModeF,
                stylePrevMotionModeF,
                renderActiveIsFullWorld,
                prevIsFullWorld,
                avoidMonolithicUberShaders);
            SyncCorridorShaderBucket(desiredBucket);

            SkyShaderBucket desiredSkyBucket = ResolveDesiredSkyShaderBucket(
                useMobileRuntime,
                effectiveWaveActiveNow,
                styleMotionModeF,
                renderActiveIsFullWorld,
                vgActiveProg,
                vgTexturesLoaded,
                avoidMonolithicUberShaders);
            SyncSkyShaderBucket(desiredSkyBucket);
        }

        if (needVgTex && !_vanGoghTexturesBound && !activeDeferred && vgTexturesLoaded)
        {
            for (int i = 0; i < _syncedMaterials.Count; i++)
            {
                ShaderMaterial mat = _syncedMaterials[i];
                if (!GodotObject.IsInstanceValid(mat))
                    continue;
                SyncedMaterialCache cache = _syncedMaterialCaches[i];
                if (!cache.BindSkyStyleTextures && !cache.BindCorridorStyleTextures)
                    continue;
                if (cache.BindSkyStyleTextures)
                {
                    mat.SetShaderParameter(ParamVanGoghTex, _vanGoghPanoramaTex!);
                    if (IsValidObject(_vanGoghFlowTex))
                        mat.SetShaderParameter(ParamVanGoghFlow, _vanGoghFlowTex!);
                }
                if (cache.BindCorridorStyleTextures)
                {
                    mat.SetShaderParameter(ParamVanGoghOilCorridor, _vanGoghOilCorridorTex!);
                    mat.SetShaderParameter(ParamVanGoghCorridorFlow, _vanGoghCorridorFlowTex!);
                }
                mat.SetShaderParameter(ParamVanGoghHasTex, 1.0f);
            }
            _vanGoghTexturesBound = true;
            _everBoundVanGoghTextures = true;
        }
        float vgHasTexFlag = ((_vanGoghTexturesBound || activeDeferred) && vgTexturesLoaded) ? 1.0f : 0.0f;

        if (needVgTex && _styleWaveActive && !_prevStyleTexturesBound && prevTexturesLoaded)
        {
            for (int i = 0; i < _syncedMaterials.Count; i++)
            {
                ShaderMaterial mat = _syncedMaterials[i];
                if (!GodotObject.IsInstanceValid(mat))
                    continue;
                SyncedMaterialCache cache = _syncedMaterialCaches[i];
                if (!cache.BindSkyStyleTextures && !cache.BindCorridorStyleTextures)
                    continue;
                if (cache.BindSkyStyleTextures)
                {
                    mat.SetShaderParameter(ParamPrevStyleSkyTex, _prevStylePanoramaTex!);
                    if (IsValidObject(_prevStyleFlowTex))
                        mat.SetShaderParameter(ParamPrevStyleSkyFlow, _prevStyleFlowTex!);
                }
                if (cache.BindCorridorStyleTextures)
                {
                    mat.SetShaderParameter(ParamPrevStyleCorridor, _prevStyleCorridorTex!);
                    mat.SetShaderParameter(ParamPrevStyleFlow, _prevStyleCorridorFlowTex!);
                }
                mat.SetShaderParameter(ParamPrevStyleHasTex, 1.0f);
            }
            _prevStyleTexturesBound = true;
        }
        float prevHasTexFlag = (_styleWaveActive && _prevStyleTexturesBound && prevTexturesLoaded) ? 1.0f : 0.0f;

        float styleWaveActiveF = effectiveWaveActiveNow ? 1.0f : 0.0f;
        float styleWaveProgF = _styleWaveActive ? Math.Clamp(_styleWaveProgress, 0f, 1f) : 0.0f;
        float styleWaveSdfModeF = _styleWaveActive ? _styleWaveSdfMode : 0.0f;
        float styleBlendT = _styleWaveActive ? Smoothstep(0.10f, 0.85f, styleWaveProgF) : 1.0f;

        Vector3 styleCorridorTargetTint = ImaginationCorridorStyleSpec.ColorToVec3(renderActiveStyle.CorridorTint);
        Vector3 styleCorridorPrevTint = ImaginationCorridorStyleSpec.ColorToVec3(_previousImaginationStyle.CorridorTint);
        Vector3 styleSkyTargetTint = ImaginationCorridorStyleSpec.ColorToVec3(renderActiveStyle.SkyTint);
        Vector3 styleSkyPrevTint = ImaginationCorridorStyleSpec.ColorToVec3(_previousImaginationStyle.SkyTint);
        float styleFlowSpeedF = Math.Clamp(renderActiveStyle.FlowSpeedScale, 0.05f, 4.0f);
        float stylePrevFlowSpeedF = Math.Clamp(_previousImaginationStyle.FlowSpeedScale, 0.05f, 4.0f);
        float styleFullWorldF = renderActiveIsFullWorld ? 1.0f : 0.0f;
        float stylePrevFullWorldF = prevIsFullWorld ? 1.0f : 0.0f;
        float blendedFullWorld = _styleWaveActive
            ? Mathf.Lerp(stylePrevFullWorldF, styleFullWorldF, styleBlendT)
            : styleFullWorldF;
        float fullWorldCoverage = vgEffectiveActive
            ? blendedFullWorld * Smoothstep(0.14f, 0.78f, vgActiveProg)
            : 0.0f;
        float corridorBeamScale = beamScale * (1.0f - fullWorldCoverage);

        bool skyFullyOccluded = vgEffectiveActive &&
            vgHasTexFlag > 0.5f &&
            renderActiveIsFullWorld &&
            vgActiveProg >= 0.995f &&
            (!effectiveWaveActiveNow || (prevIsFullWorld && prevHasTexFlag > 0.5f));
        bool wantSkyVisible = !skyFullyOccluded;
        for (int i = 0; i < _skyBackdropNodes.Count; i++)
        {
            CanvasItem skyNode = _skyBackdropNodes[i];
            if (GodotObject.IsInstanceValid(skyNode) && skyNode.Visible != wantSkyVisible)
                skyNode.Visible = wantSkyVisible;
        }
        for (int i = 0; i < _tyndallNodes.Count; i++)
        {
            (CanvasItem tyndallNode, _, float baseRayInt) = _tyndallNodes[i];
            if (!GodotObject.IsInstanceValid(tyndallNode))
                continue;
            bool wantTyndallVisible = baseRayInt * corridorBeamScale >= 0.002f;
            if (tyndallNode.Visible != wantTyndallVisible)
                tyndallNode.Visible = wantTyndallVisible;
        }

        Vector3 styleWaveCrestVec = ImaginationCorridorStyleSpec.ColorToVec3(renderActiveStyle.WaveCrestColor);
        Vector3 styleWaveGlowVec = ImaginationCorridorStyleSpec.ColorToVec3(renderActiveStyle.WaveGlowColor);
        Vector3 styleBeamAVec = ImaginationCorridorStyleSpec.ColorToVec3(_previousImaginationStyle.BeamTintA)
            .Lerp(ImaginationCorridorStyleSpec.ColorToVec3(renderActiveStyle.BeamTintA), styleBlendT);
        Vector3 styleBeamBVec = ImaginationCorridorStyleSpec.ColorToVec3(_previousImaginationStyle.BeamTintB)
            .Lerp(ImaginationCorridorStyleSpec.ColorToVec3(renderActiveStyle.BeamTintB), styleBlendT);
        Vector3 styleActorShadowVec = ImaginationCorridorStyleSpec.ColorToVec3(_previousImaginationStyle.ActorShadowTint)
            .Lerp(ImaginationCorridorStyleSpec.ColorToVec3(renderActiveStyle.ActorShadowTint), styleBlendT);
        Vector3 styleActorKeyVec = ImaginationCorridorStyleSpec.ColorToVec3(_previousImaginationStyle.ActorKeyTint)
            .Lerp(ImaginationCorridorStyleSpec.ColorToVec3(renderActiveStyle.ActorKeyTint), styleBlendT);
        Vector3 styleActorRimVec = ImaginationCorridorStyleSpec.ColorToVec3(_previousImaginationStyle.ActorRimTint)
            .Lerp(ImaginationCorridorStyleSpec.ColorToVec3(renderActiveStyle.ActorRimTint), styleBlendT);
        Vector3 styleFloorShadowVec = ImaginationCorridorStyleSpec.ColorToVec3(_previousImaginationStyle.FloorShadowTint)
            .Lerp(ImaginationCorridorStyleSpec.ColorToVec3(renderActiveStyle.FloorShadowTint), styleBlendT);
        Color styleMoteCol = _previousImaginationStyle.MoteTint.Lerp(renderActiveStyle.MoteTint, styleBlendT);

        bool stainedActive = StainedGlassWindowsActive;
        float stainedStrength = stainedActive ? Math.Clamp(_stainedGlassStrength, 0f, 1f) : 0f;
        float refractPulse = stainedActive ? Math.Clamp(_refractPulse, 0f, 1f) : 0f;
        if (stainedActive && stainedStrength > 0.001f)
            EnsureStainedGlassBindings();
        else
            SyncFrontVeilTextures(bindStainedGlass: false);

        bool bucketUsesRealismLut = _imaginationStyleRuntimeReady &&
            !useMobileRuntime &&
            (_corridorShaderBucket is CorridorShaderBucket.SteadyRealism or CorridorShaderBucket.WaveTransition);
        for (int i = 0; i < _syncedMaterials.Count; i++)
        {
            ShaderMaterial mat = _syncedMaterials[i];
            if (!GodotObject.IsInstanceValid(mat))
                continue;
            SyncedMaterialCache cache = _syncedMaterialCaches[i];
            bool init = !cache.Initialized;

            if (bucketUsesRealismLut && cache.BindCorridorStyleTextures && !cache.RealismLutBound)
            {
                Texture2D? lutTex = EnsureRealismNoiseLutLoaded();
                if (lutTex != null)
                {
                    mat.SetShaderParameter(ParamRealismNoiseLut, lutTex);
                    mat.SetShaderParameter(ParamRealismHasNoiseLut, 1.0f);
                }
                else
                {
                    mat.SetShaderParameter(ParamRealismHasNoiseLut, 0.0f);
                }
                cache.RealismLutBound = true;
            }

            if (init || Changed(cache.Wd, wd)) { cache.Wd = wd; mat.SetShaderParameter(ParamMoodDay, wd); }
            if (init || Changed(cache.Wk, wk)) { cache.Wk = wk; mat.SetShaderParameter(ParamMoodDusk, wk); }
            if (init || Changed(cache.Wn, wn)) { cache.Wn = wn; mat.SetShaderParameter(ParamMoodNight, wn); }
            if (init || Changed(cache.DawnCool, dawnCoolBias)) { cache.DawnCool = dawnCoolBias; mat.SetShaderParameter(ParamDawnCoolBias, dawnCoolBias); }
            if (init || Changed(cache.TimeSec, shaderTimeSec)) { cache.TimeSec = shaderTimeSec; mat.SetShaderParameter(ParamTimeSec, shaderTimeSec); }
            if (init || Changed(cache.DynamicFlag, dynamicFlag)) { cache.DynamicFlag = dynamicFlag; mat.SetShaderParameter(ParamDynamicRayActive, dynamicFlag); }
            if (init || Changed(cache.BeamScale, corridorBeamScale)) { cache.BeamScale = corridorBeamScale; mat.SetShaderParameter(ParamCycleBeamScale, corridorBeamScale); }
            if (init || Changed(cache.Ray, rayToApply)) { cache.Ray = rayToApply; mat.SetShaderParameter(ParamRayVector, rayToApply); }
            if (init || Changed(cache.FloorSlopeX, slopeToApply)) { cache.FloorSlopeX = slopeToApply; mat.SetShaderParameter(ParamFloorLightSlopeX, slopeToApply); }
            if (init || Changed(cache.VgProg, vgActiveProg)) { cache.VgProg = vgActiveProg; mat.SetShaderParameter(ParamVanGoghProgress, vgActiveProg); }
            if (init || Changed(cache.VgSurge, vgActiveSurge)) { cache.VgSurge = vgActiveSurge; mat.SetShaderParameter(ParamVanGoghSurge, vgActiveSurge); }
            if (init || Changed(cache.VgHasTex, vgHasTexFlag)) { cache.VgHasTex = vgHasTexFlag; mat.SetShaderParameter(ParamVanGoghHasTex, vgHasTexFlag); }
            if (init || Changed(cache.PrevHasTex, prevHasTexFlag)) { cache.PrevHasTex = prevHasTexFlag; mat.SetShaderParameter(ParamPrevStyleHasTex, prevHasTexFlag); }
            Vector3 matTargetTint = ReferenceEquals(mat, _skyMaterial) ? styleSkyTargetTint : styleCorridorTargetTint;
            Vector3 matPrevTint = ReferenceEquals(mat, _skyMaterial) ? styleSkyPrevTint : styleCorridorPrevTint;
            if (init || Changed(cache.StyleTargetTint, matTargetTint)) { cache.StyleTargetTint = matTargetTint; mat.SetShaderParameter(ParamStyleTargetTint, matTargetTint); }
            if (init || Changed(cache.StylePrevTint, matPrevTint)) { cache.StylePrevTint = matPrevTint; mat.SetShaderParameter(ParamStylePrevTint, matPrevTint); }
            if (init || Changed(cache.StyleFlowSpeed, styleFlowSpeedF)) { cache.StyleFlowSpeed = styleFlowSpeedF; mat.SetShaderParameter(ParamStyleFlowSpeed, styleFlowSpeedF); }
            if (init || Changed(cache.StylePrevFlowSpeed, stylePrevFlowSpeedF)) { cache.StylePrevFlowSpeed = stylePrevFlowSpeedF; mat.SetShaderParameter(ParamStylePrevFlowSpeed, stylePrevFlowSpeedF); }
            if (init || Changed(cache.StyleMotionMode, styleMotionModeF)) { cache.StyleMotionMode = styleMotionModeF; mat.SetShaderParameter(ParamStyleMotionMode, styleMotionModeF); }
            if (init || Changed(cache.StylePrevMotionMode, stylePrevMotionModeF)) { cache.StylePrevMotionMode = stylePrevMotionModeF; mat.SetShaderParameter(ParamStylePrevMotionMode, stylePrevMotionModeF); }
            if (init || Changed(cache.StyleFullWorld, styleFullWorldF)) { cache.StyleFullWorld = styleFullWorldF; mat.SetShaderParameter(ParamStyleFullWorld, styleFullWorldF); }
            if (init || Changed(cache.StylePrevFullWorld, stylePrevFullWorldF)) { cache.StylePrevFullWorld = stylePrevFullWorldF; mat.SetShaderParameter(ParamStylePrevFullWorld, stylePrevFullWorldF); }
            if (init || Changed(cache.StyleWaveActive, styleWaveActiveF)) { cache.StyleWaveActive = styleWaveActiveF; mat.SetShaderParameter(ParamStyleWaveActive, styleWaveActiveF); }
            if (init || Changed(cache.StyleWaveProgress, styleWaveProgF)) { cache.StyleWaveProgress = styleWaveProgF; mat.SetShaderParameter(ParamStyleWaveProgress, styleWaveProgF); }
            if (init || Changed(cache.StyleWaveSdfMode, styleWaveSdfModeF)) { cache.StyleWaveSdfMode = styleWaveSdfModeF; mat.SetShaderParameter(ParamStyleWaveSdfMode, styleWaveSdfModeF); }
            if (init || Changed(cache.StyleWaveOrigin, _styleWaveOrigin)) { cache.StyleWaveOrigin = _styleWaveOrigin; mat.SetShaderParameter(ParamStyleWaveOrigin, _styleWaveOrigin); }
            if (init || Changed(cache.StyleWaveCrest, styleWaveCrestVec)) { cache.StyleWaveCrest = styleWaveCrestVec; mat.SetShaderParameter(ParamStyleWaveCrestColor, styleWaveCrestVec); }
            if (init || Changed(cache.StyleWaveGlow, styleWaveGlowVec)) { cache.StyleWaveGlow = styleWaveGlowVec; mat.SetShaderParameter(ParamStyleWaveGlowColor, styleWaveGlowVec); }
            if (init || Changed(cache.StyleBeamA, styleBeamAVec)) { cache.StyleBeamA = styleBeamAVec; mat.SetShaderParameter(ParamStyleBeamTintA, styleBeamAVec); }
            if (init || Changed(cache.StyleBeamB, styleBeamBVec)) { cache.StyleBeamB = styleBeamBVec; mat.SetShaderParameter(ParamStyleBeamTintB, styleBeamBVec); }
            if (init || Changed(cache.StainedStrength, stainedStrength)) { cache.StainedStrength = stainedStrength; mat.SetShaderParameter(ParamStainedGlassStrength, stainedStrength); }
            if (init || Changed(cache.RefractPulse, refractPulse)) { cache.RefractPulse = refractPulse; mat.SetShaderParameter(ParamRefractPulse, refractPulse); }
            cache.Initialized = true;
        }

        for (int i = 0; i < _stainedGlassPaneMaterials.Count; i++)
        {
            ShaderMaterial pmat = _stainedGlassPaneMaterials[i];
            if (!GodotObject.IsInstanceValid(pmat))
                continue;
            StainedPaneMaterialCache pcache = _stainedPaneCaches[i];
            bool init = !pcache.Initialized;

            if (init || Changed(pcache.StainedStrength, stainedStrength)) { pcache.StainedStrength = stainedStrength; pmat.SetShaderParameter(ParamStainedGlassStrength, stainedStrength); }
            if (stainedStrength <= 0.001f && !init)
                continue;

            if (init || Changed(pcache.Wd, wd)) { pcache.Wd = wd; pmat.SetShaderParameter(ParamMoodDay, wd); }
            if (init || Changed(pcache.Wk, wk)) { pcache.Wk = wk; pmat.SetShaderParameter(ParamMoodDusk, wk); }
            if (init || Changed(pcache.Wn, wn)) { pcache.Wn = wn; pmat.SetShaderParameter(ParamMoodNight, wn); }
            if (init || Changed(pcache.TimeSec, shaderTimeSec)) { pcache.TimeSec = shaderTimeSec; pmat.SetShaderParameter(ParamTimeSec, shaderTimeSec); }
            if (init || Changed(pcache.DynamicFlag, dynamicFlag)) { pcache.DynamicFlag = dynamicFlag; pmat.SetShaderParameter(ParamCelestialCycleActive, dynamicFlag); }
            if (init || Changed(pcache.SunPos, sunPos)) { pcache.SunPos = sunPos; pmat.SetShaderParameter(ParamSunSkyPos, sunPos); }
            if (init || Changed(pcache.SunVis, sunVis)) { pcache.SunVis = sunVis; pmat.SetShaderParameter(ParamSunVisibility, sunVis); }
            if (init || Changed(pcache.MoonPos, moonPos)) { pcache.MoonPos = moonPos; pmat.SetShaderParameter(ParamMoonSkyPos, moonPos); }
            if (init || Changed(pcache.MoonVis, moonVis)) { pcache.MoonVis = moonVis; pmat.SetShaderParameter(ParamMoonVisibility, moonVis); }
            if (init || Changed(pcache.RefractPulse, refractPulse)) { pcache.RefractPulse = refractPulse; pmat.SetShaderParameter(ParamRefractPulse, refractPulse); }
            pcache.Initialized = true;
        }

        if (_skyMaterial != null && GodotObject.IsInstanceValid(_skyMaterial))
        {
            float phaseVal = _deterministicPhaseOverride ?? _celestialPhase;
            bool eclipseEffectiveActive = SolarEclipseActive || _currentEclipseProgress > 0.001f;
            float eclipseActiveF = eclipseEffectiveActive ? 1.0f : 0.0f;
            float vgActiveF = vgEffectiveActive ? 1.0f : 0.0f;
            Texture2D? skyOccluder = (_chainSegments.Count == 0 && MathF.Abs(_scrollPx) <= 0.5f && _activeSegmentMasks.Count == 1)
                ? EnsureValidWindowMask(_activeSegmentMasks[0])
                : null;
            float hasSkyOccluderF = IsValidObject(skyOccluder) ? 1.0f : 0.0f;

            bool init = !_skyCache.Initialized;
            if (init || Changed(_skyCache.ScrollNorm, scrollNorm)) { _skyCache.ScrollNorm = scrollNorm; _skyMaterial.SetShaderParameter(ParamScrollX, scrollNorm); }
            if (init || Changed(_skyCache.DynamicFlag, dynamicFlag)) { _skyCache.DynamicFlag = dynamicFlag; _skyMaterial.SetShaderParameter(ParamCelestialCycleActive, dynamicFlag); }
            if (init || Changed(_skyCache.Phase, phaseVal)) { _skyCache.Phase = phaseVal; _skyMaterial.SetShaderParameter(ParamCelestialPhase, phaseVal); }
            if (init || Changed(_skyCache.SunPos, sunPos)) { _skyCache.SunPos = sunPos; _skyMaterial.SetShaderParameter(ParamSunSkyPos, sunPos); }
            if (init || Changed(_skyCache.SunVis, sunVis)) { _skyCache.SunVis = sunVis; _skyMaterial.SetShaderParameter(ParamSunVisibility, sunVis); }
            if (init || Changed(_skyCache.MoonPos, moonPos)) { _skyCache.MoonPos = moonPos; _skyMaterial.SetShaderParameter(ParamMoonSkyPos, moonPos); }
            if (init || Changed(_skyCache.MoonVis, moonVis)) { _skyCache.MoonVis = moonVis; _skyMaterial.SetShaderParameter(ParamMoonVisibility, moonVis); }
            if (init || Changed(_skyCache.EclipseActive, eclipseActiveF)) { _skyCache.EclipseActive = eclipseActiveF; _skyMaterial.SetShaderParameter(ParamSolarEclipseActive, eclipseActiveF); }
            if (init || Changed(_skyCache.EclipseProg, _currentEclipseProgress)) { _skyCache.EclipseProg = _currentEclipseProgress; _skyMaterial.SetShaderParameter(ParamSolarEclipseProgress, _currentEclipseProgress); }
            if (init || Changed(_skyCache.VgActive, vgActiveF)) { _skyCache.VgActive = vgActiveF; _skyMaterial.SetShaderParameter(ParamVanGoghActive, vgActiveF); }
            if (!_skyMaterialInSynced)
            {
                if (init || Changed(_skyCache.VgProg, _currentVanGoghProgress)) { _skyCache.VgProg = _currentVanGoghProgress; _skyMaterial.SetShaderParameter(ParamVanGoghProgress, _currentVanGoghProgress); }
                if (init || Changed(_skyCache.VgSurge, _currentVanGoghSurge)) { _skyCache.VgSurge = _currentVanGoghSurge; _skyMaterial.SetShaderParameter(ParamVanGoghSurge, _currentVanGoghSurge); }
                if (init || Changed(_skyCache.VgHasTex, vgHasTexFlag)) { _skyCache.VgHasTex = vgHasTexFlag; _skyMaterial.SetShaderParameter(ParamVanGoghHasTex, vgHasTexFlag); }
                if (init || Changed(_skyCache.PrevHasTex, prevHasTexFlag)) { _skyCache.PrevHasTex = prevHasTexFlag; _skyMaterial.SetShaderParameter(ParamPrevStyleHasTex, prevHasTexFlag); }
                if (init || Changed(_skyCache.StyleSkyTargetTint, styleSkyTargetTint)) { _skyCache.StyleSkyTargetTint = styleSkyTargetTint; _skyMaterial.SetShaderParameter(ParamStyleTargetTint, styleSkyTargetTint); }
                if (init || Changed(_skyCache.StyleSkyPrevTint, styleSkyPrevTint)) { _skyCache.StyleSkyPrevTint = styleSkyPrevTint; _skyMaterial.SetShaderParameter(ParamStylePrevTint, styleSkyPrevTint); }
                if (init || Changed(_skyCache.StyleFlowSpeed, styleFlowSpeedF)) { _skyCache.StyleFlowSpeed = styleFlowSpeedF; _skyMaterial.SetShaderParameter(ParamStyleFlowSpeed, styleFlowSpeedF); }
                if (init || Changed(_skyCache.StylePrevFlowSpeed, stylePrevFlowSpeedF)) { _skyCache.StylePrevFlowSpeed = stylePrevFlowSpeedF; _skyMaterial.SetShaderParameter(ParamStylePrevFlowSpeed, stylePrevFlowSpeedF); }
                if (init || Changed(_skyCache.StyleMotionMode, styleMotionModeF)) { _skyCache.StyleMotionMode = styleMotionModeF; _skyMaterial.SetShaderParameter(ParamStyleMotionMode, styleMotionModeF); }
                if (init || Changed(_skyCache.StylePrevMotionMode, stylePrevMotionModeF)) { _skyCache.StylePrevMotionMode = stylePrevMotionModeF; _skyMaterial.SetShaderParameter(ParamStylePrevMotionMode, stylePrevMotionModeF); }
                if (init || Changed(_skyCache.StyleFullWorld, styleFullWorldF)) { _skyCache.StyleFullWorld = styleFullWorldF; _skyMaterial.SetShaderParameter(ParamStyleFullWorld, styleFullWorldF); }
                if (init || Changed(_skyCache.StylePrevFullWorld, stylePrevFullWorldF)) { _skyCache.StylePrevFullWorld = stylePrevFullWorldF; _skyMaterial.SetShaderParameter(ParamStylePrevFullWorld, stylePrevFullWorldF); }
                if (init || Changed(_skyCache.StyleWaveActive, styleWaveActiveF)) { _skyCache.StyleWaveActive = styleWaveActiveF; _skyMaterial.SetShaderParameter(ParamStyleWaveActive, styleWaveActiveF); }
                if (init || Changed(_skyCache.StyleWaveProgress, styleWaveProgF)) { _skyCache.StyleWaveProgress = styleWaveProgF; _skyMaterial.SetShaderParameter(ParamStyleWaveProgress, styleWaveProgF); }
                if (init || Changed(_skyCache.StyleWaveSdfMode, styleWaveSdfModeF)) { _skyCache.StyleWaveSdfMode = styleWaveSdfModeF; _skyMaterial.SetShaderParameter(ParamStyleWaveSdfMode, styleWaveSdfModeF); }
                if (init || Changed(_skyCache.StyleWaveOrigin, _styleWaveOrigin)) { _skyCache.StyleWaveOrigin = _styleWaveOrigin; _skyMaterial.SetShaderParameter(ParamStyleWaveOrigin, _styleWaveOrigin); }
                if (init || Changed(_skyCache.StyleWaveCrest, styleWaveCrestVec)) { _skyCache.StyleWaveCrest = styleWaveCrestVec; _skyMaterial.SetShaderParameter(ParamStyleWaveCrestColor, styleWaveCrestVec); }
                if (init || Changed(_skyCache.StyleWaveGlow, styleWaveGlowVec)) { _skyCache.StyleWaveGlow = styleWaveGlowVec; _skyMaterial.SetShaderParameter(ParamStyleWaveGlowColor, styleWaveGlowVec); }
            }
            if (init || !IsValidObject(_skyCache.SkyOccluder) || !ReferenceEquals(_skyCache.SkyOccluder, skyOccluder))
            {
                _skyCache.SkyOccluder = IsValidObject(skyOccluder) ? skyOccluder : null;
                if (_skyCache.SkyOccluder != null)
                    _skyMaterial.SetShaderParameter(ParamSkyOccluderMask, _skyCache.SkyOccluder);
            }
            if (init || Changed(_skyCache.HasSkyOccluder, hasSkyOccluderF)) { _skyCache.HasSkyOccluder = hasSkyOccluderF; _skyMaterial.SetShaderParameter(ParamHasSkyOccluderMask, hasSkyOccluderF); }
            _skyCache.Initialized = true;
        }

        if (_imaginationStyleRuntimeReady)
        {
            bool effectiveWaveActive = _styleWaveActive && vgEffectiveActive;
            int activeWaveSdfMode = effectiveWaveActive ? _styleWaveSdfMode : 0;
            SyncActiveMountedTheatreStages(
                t,
                styleMotionModeF,
                stylePrevMotionModeF,
                vgActiveProg,
                vgEffectiveActive,
                effectiveWaveActive,
                styleWaveProgF,
                activeWaveSdfMode);
        }

        SyncAsciiCrtScreenOverlay(
            vgEffectiveActive,
            vgActiveProg,
            styleMotionModeF,
            stylePrevMotionModeF,
            _styleWaveActive && vgEffectiveActive,
            styleWaveProgF);

        // Fade standard sky particle clouds cleanly out as painted sky / full-bleed world takes over;
        // preserve subtle twinkling stars behind Starry Night arched windows once painted (~0.35 weight).
        bool targetIsStarryNight = vgEffectiveActive && styleMotionModeF < 0.5f && !renderActiveIsFullWorld;
        float vgCloudSuppress = 1.0f - Smoothstep(0.10f, 0.50f, vgActiveProg);
        float starryNightStarWeight = targetIsStarryNight
            ? wn * Mathf.Lerp(1.0f, 0.35f, Smoothstep(0.10f, 0.50f, vgActiveProg)) * (1.0f - fullWorldCoverage)
            : -1f;
        ApplyMoodVisibility(_dayOnlyNodes, wd * vgCloudSuppress);
        ApplyMoodVisibility(_duskOnlyNodes, wk * vgCloudSuppress);
        ApplyMoodVisibility(_nightOnlyNodes, wn * vgCloudSuppress, starryNightStarWeight);

        // Harmonize additive hallway lantern glow sprites with Starry Night corridor, and fade cleanly to 0 for full-bleed worlds!
        float vgLanternHarmony = Mathf.Lerp(1.0f, 0.44f, Smoothstep(0.15f, 0.72f, vgActiveProg)) * (1.0f - fullWorldCoverage);
        float lanternStrength = (wd * 0.26f + wk * 0.64f + wn * 0.92f) * vgLanternHarmony;
        bool hasCorridorImagination = !renderActiveIsFullWorld || (_styleWaveActive && !_previousImaginationStyle.IsFullWorld);
        float oilFlickerBlend = (vgEffectiveActive && vgActiveProg > 0.01f && hasCorridorImagination && fullWorldCoverage < 0.99f)
            ? Smoothstep(0.01f, 0.22f, vgActiveProg) * (1.0f - fullWorldCoverage)
            : 0f;
        _cachedLanternStrength = lanternStrength;
        _cachedOilFlickerBlend = oilFlickerBlend;
        _hasVisibleAnimatedLanterns = UpdateLanternVisuals(t, lanternStrength, oilFlickerBlend);

        for (int i = 0; i < _activeSegmentMasks.Count; i++)
        {
            SegmentMaskInfo seg = _activeSegmentMasks[i];
            if (seg.InteriorMaterial != null &&
                GodotObject.IsInstanceValid(seg.InteriorMaterial) &&
                seg.LastAppliedLitGroups != _litLanternGroupCount)
            {
                seg.LastAppliedLitGroups = _litLanternGroupCount;
                seg.InteriorMaterial.SetShaderParameter(ParamSconceXsA, seg.GetMaskedSconceXsA(_litLanternGroupCount));
                seg.InteriorMaterial.SetShaderParameter(ParamSconceXsB, seg.GetMaskedSconceXsB(_litLanternGroupCount));
            }
        }

        Color moteTint =
            new Color(1.00f, 0.95f, 0.80f, 0.56f) * wd +
            new Color(1.00f, 0.72f, 0.48f, 0.60f) * wk +
            new Color(0.72f, 0.86f, 1.00f, 0.46f) * wn;

        if (_propLayer != null && GodotObject.IsInstanceValid(_propLayer))
        {
            float propPaintFade = 1.0f - Smoothstep(0.32f, 0.82f, vgActiveProg);
            bool propVisible = propPaintFade > 0.01f;
            if (_propLayer.Visible != propVisible)
                _propLayer.Visible = propVisible;
            if (propVisible)
            {
                Color propTint =
                    new Color(1.00f, 0.99f, 0.96f, 1.0f) * wd +
                    new Color(0.95f, 0.81f, 0.69f, 1.0f) * wk +
                    new Color(0.70f, 0.78f, 0.91f, 1.0f) * wn;
                _propLayer.Modulate = new Color(1f, 1f, 1f, propPaintFade);
                if (_currentEclipseProgress > 0.001f)
                {
                    propTint = propTint.Lerp(new Color(0.56f, 0.54f, 0.68f, 1.0f), _currentEclipseProgress * 0.55f);
                }
                propTint.A = 1.0f;
                _propLayer.SetAmbientTint(propTint);

                SegmentMaskInfo? primarySeg = _activeSegmentMasks.Count > 0 ? _activeSegmentMasks[0] : null;
                Vector2 propRay = EnableCelestialCycle
                    ? rayToApply
                    : (primarySeg != null ? primarySeg.RayVector : rayToApply);
                Texture2D? primaryMask = primarySeg != null ? EnsureValidWindowMask(primarySeg) : null;
                Texture2D? primaryLight = primarySeg != null && IsValidObject(primarySeg.StainedGlassLight)
                    ? primarySeg.StainedGlassLight
                    : null;
                var lightState = new JourneyCorridorLightingState(
                    WindowMask: primaryMask,
                    StainedGlassLight: primaryLight,
                    MoodDay: wd,
                    MoodDusk: wk,
                    MoodNight: wn,
                    DawnCoolBias: dawnCoolBias,
                    EclipseProgress: _currentEclipseProgress,
                    VanGoghProgress: vgActiveProg,
                    VanGoghSurge: vgActiveSurge,
                    StainedGlassStrength: stainedStrength,
                    RefractPulse: refractPulse,
                    RayVector: propRay,
                    DynamicRayActive: dynamicFlag,
                    CycleBeamScale: beamScale,
                    SconceY: primarySeg?.SconceY ?? 0.299f,
                    SconceXsA: primarySeg?.GetMaskedSconceXsA(_litLanternGroupCount) ?? new Vector4(0.223f, 0.277f, 0.473f, 0.527f),
                    SconceXsB: primarySeg?.GetMaskedSconceXsB(_litLanternGroupCount) ?? new Vector4(0.723f, 0.777f, -1.0f, -1.0f),
                    TimeSec: shaderTimeSec,
                    ShadowDirX: shadowDirX);
                _propLayer.ApplyCorridorLighting(in lightState);
            }
        }
        if (vgActiveProg > 0.005f)
        {
            moteTint = moteTint.Lerp(styleMoteCol, Math.Clamp(vgActiveProg, 0f, 1f) * 0.75f);

            // Fade additive dust motes cleanly to 0 in full-world InkWash & Realism (dark sumi tint on additive
            // CpuParticles2D produces muddy pale dots on bright Xuan paper, and Realism uses grounded documentary rain!).
            bool targetSuppressMotes = (ImaginationCorridorStyleSpec.IsInkWashMotionMode(styleMotionModeF) ||
                                        ImaginationCorridorStyleSpec.IsRealismMotionMode(styleMotionModeF)) &&
                                       renderActiveIsFullWorld;
            bool prevSuppressMotes = (ImaginationCorridorStyleSpec.IsInkWashMotionMode(stylePrevMotionModeF) ||
                                      ImaginationCorridorStyleSpec.IsRealismMotionMode(stylePrevMotionModeF)) &&
                                     _previousImaginationStyle.IsFullWorld;
            float blendedSuppressMotes = _styleWaveActive
                ? Mathf.Lerp(prevSuppressMotes ? 1.0f : 0.0f, targetSuppressMotes ? 1.0f : 0.0f, styleBlendT)
                : (targetSuppressMotes ? 1.0f : 0.0f);
            if (vgEffectiveActive && blendedSuppressMotes > 0.001f)
            {
                float moteFade = 1.0f - blendedSuppressMotes * Smoothstep(0.14f, 0.72f, vgActiveProg);
                moteTint.A *= moteFade;
            }
        }
        bool moteTintDirty = !_hasMoteTintCache ||
            MathF.Abs(_lastMoteTint.R - moteTint.R) > 0.002f ||
            MathF.Abs(_lastMoteTint.G - moteTint.G) > 0.002f ||
            MathF.Abs(_lastMoteTint.B - moteTint.B) > 0.002f ||
            MathF.Abs(_lastMoteTint.A - moteTint.A) > 0.002f;
        if (moteTintDirty)
        {
            _hasMoteTintCache = true;
            _lastMoteTint = moteTint;
        }
        bool motesVisible = moteTint.A > 0.01f;
        ProcessModeEnum moteProcessMode = motesVisible ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
        Vector2 targetMoteDir = EnableCelestialCycle ? new Vector2(activeRay.X * 1.45f, 0.85f).Normalized() : default;
        for (int i = 0; i < _dustMotes.Count; i++)
        {
            CpuParticles2D motes = _dustMotes[i];
            if (!GodotObject.IsInstanceValid(motes))
                continue;
            if (motes.Visible != motesVisible)
                motes.Visible = motesVisible;
            if (motes.ProcessMode != moteProcessMode)
                motes.ProcessMode = moteProcessMode;
            if (!motesVisible)
                continue;
            if (moteTintDirty)
                motes.Color = moteTint;
            if (EnableCelestialCycle && motes.Direction.DistanceSquaredTo(targetMoteDir) > 1e-4f)
                motes.Direction = targetMoteDir;
        }

        _cachedWd = wd;
        _cachedWk = wk;
        _cachedWn = wn;
        _cachedDawnCoolBias = dawnCoolBias;
        _cachedVgActiveProg = vgActiveProg;
        _cachedVgActiveSurge = vgActiveSurge;
        _cachedStyleMotionModeF = styleMotionModeF;
        _cachedStylePrevMotionModeF = stylePrevMotionModeF;
        _cachedActiveRay = activeRay;
        _cachedDynamicFlag = dynamicFlag;
        _cachedCorridorBeamScale = corridorBeamScale;
        _cachedShadowDirX = shadowDirX;
        _cachedStyleActorShadowVec = styleActorShadowVec;
        _cachedStyleActorKeyVec = styleActorKeyVec;
        _cachedStyleActorRimVec = styleActorRimVec;
        _cachedStyleFloorShadowVec = styleFloorShadowVec;
        _needsTexRebindOnNextApply = needVgTex && (!_vanGoghTexturesBound || (effectiveWaveActiveNow && !_prevStyleTexturesBound));
        _paramsDirty = _needsTexRebindOnNextApply;

        if (EnableActorLightIntegration && IsInsideTree())
            UpdateActorLighting(
                wd, wk, wn, dawnCoolBias, vgActiveProg, vgActiveSurge, shaderTimeSec, activeRay, dynamicFlag, corridorBeamScale, shadowDirX,
                styleActorShadowVec, styleActorKeyVec, styleActorRimVec, styleFloorShadowVec);
    }

    private void SyncActiveMountedTheatreStages(
        float t,
        float styleMotionModeF,
        float stylePrevMotionModeF,
        float vgActiveProg,
        bool vgEffectiveActive,
        bool effectiveWaveActive,
        float styleWaveProgF,
        int activeWaveSdfMode)
    {
        if (vgEffectiveActive)
        {
            EnsureTheatreStageMountedForMode(styleMotionModeF);
            if (effectiveWaveActive)
            {
                EnsureTheatreStageMountedForMode(stylePrevMotionModeF);
            }
        }
        // Drive living Collage (7 FPS), Picasso (9 FPS), Song-Yuan InkWash (60 FPS), Frutiger Aero (60 FPS), Maximalist (60 FPS) & ASCII (12 FPS) theatre stages!
        if (_collageTheatreStage is { IsMounted: true })
        {
            _collageTheatreStage.Sync(
                t,
                styleMotionModeF,
                stylePrevMotionModeF,
                vgActiveProg,
                effectiveWaveActive,
                styleWaveProgF,
                _styleWaveOrigin,
                isFullWorld: ImaginationCorridorStyleSpec.Collage.IsFullWorld,
                waveSdfMode: activeWaveSdfMode);
        }
        if (_picassoTheatreStage is { IsMounted: true })
        {
            _picassoTheatreStage.Sync(
                t,
                styleMotionModeF,
                stylePrevMotionModeF,
                vgActiveProg,
                effectiveWaveActive,
                styleWaveProgF,
                _styleWaveOrigin,
                isFullWorld: ImaginationCorridorStyleSpec.Picasso.IsFullWorld,
                waveSdfMode: activeWaveSdfMode);
        }
        if (_inkWashTheatreStage is { IsMounted: true })
        {
            _inkWashTheatreStage.Sync(
                t,
                styleMotionModeF,
                stylePrevMotionModeF,
                vgActiveProg,
                effectiveWaveActive,
                styleWaveProgF,
                _styleWaveOrigin,
                isFullWorld: ImaginationCorridorStyleSpec.InkWash.IsFullWorld,
                waveSdfMode: activeWaveSdfMode);
        }
        if (_aeroTheatreStage is { IsMounted: true })
        {
            _aeroTheatreStage.Sync(
                t,
                styleMotionModeF,
                stylePrevMotionModeF,
                vgActiveProg,
                effectiveWaveActive,
                styleWaveProgF,
                _styleWaveOrigin,
                isFullWorld: ImaginationCorridorStyleSpec.Aero.IsFullWorld,
                waveSdfMode: activeWaveSdfMode);
        }
        if (_maximalistTheatreStage is { IsMounted: true })
        {
            _maximalistTheatreStage.Sync(
                t,
                styleMotionModeF,
                stylePrevMotionModeF,
                vgActiveProg,
                effectiveWaveActive,
                styleWaveProgF,
                _styleWaveOrigin,
                isFullWorld: ImaginationCorridorStyleSpec.Maximalist.IsFullWorld,
                waveSdfMode: activeWaveSdfMode);
        }
        if (_asciiStage is { IsMounted: true })
        {
            _asciiStage.SetDeterministicTime(_deterministicTimeOverride, push: false);
            _asciiStage.Sync(
                t,
                styleMotionModeF,
                stylePrevMotionModeF,
                vgActiveProg,
                effectiveWaveActive,
                styleWaveProgF,
                _styleWaveOrigin,
                isFullWorld: ImaginationCorridorStyleSpec.Ascii.IsFullWorld,
                waveSdfMode: activeWaveSdfMode);
        }
        if (_realismTheatreStage is { IsMounted: true })
        {
            _realismTheatreStage.SetDeterministicTime(_deterministicTimeOverride, push: false);
            _realismTheatreStage.Sync(
                t,
                styleMotionModeF,
                stylePrevMotionModeF,
                vgActiveProg,
                effectiveWaveActive,
                styleWaveProgF,
                _styleWaveOrigin,
                isFullWorld: ImaginationCorridorStyleSpec.Realism.IsFullWorld,
                waveSdfMode: activeWaveSdfMode);
        }
    }

    private bool UpdateLanternVisuals(float t, float lanternStrength, float oilFlickerBlend)
    {
        bool anyVisible = false;
        float breathe = 0.93f + 0.07f * MathF.Sin(t * 2.1f);
        for (int i = 0; i < _lanternEntries.Count; i++)
        {
            (CanvasItem lantern, int group, Vector2 baseScale) = _lanternEntries[i];
            if (!GodotObject.IsInstanceValid(lantern))
                continue;

            float alphaMul = breathe;
            float scaleMul = 1.0f;
            if (oilFlickerBlend > 0.001f)
            {
                float phase = i * 1.73f;
                float h1 = MathF.Sin(t * 2.75f + phase);
                float h2 = MathF.Sin(t * 5.90f - phase * 1.37f);
                float h3 = MathF.Cos(t * 10.40f + phase * 2.11f);
                float oilAlpha = Math.Clamp(0.97f + 0.105f * h1 + 0.055f * h2 + 0.030f * h3, 0.78f, 1.16f);
                float oilScale = Math.Clamp(1.01f + 0.042f * h1 + 0.020f * h2 + 0.008f * h3, 0.94f, 1.08f);
                alphaMul = Mathf.Lerp(breathe, oilAlpha, oilFlickerBlend);
                scaleMul = Mathf.Lerp(1.0f, oilScale, oilFlickerBlend);
            }

            float lanternAlpha = Math.Clamp(lanternStrength * alphaMul, 0f, 1f);
            Vector2 targetScale = baseScale * scaleMul;
            if (lantern is Node2D n2d && n2d.Scale.DistanceSquaredTo(targetScale) > 1e-6f)
                n2d.Scale = targetScale;
            else if (lantern is Control ctrl && ctrl.Scale.DistanceSquaredTo(targetScale) > 1e-6f)
                ctrl.Scale = targetScale;

            if (group > _litLanternGroupCount || lanternAlpha <= 0.002f)
            {
                if (lantern.Visible)
                    lantern.Visible = false;
                Color c = lantern.Modulate;
                if (c.A > 0.001f)
                {
                    c.A = 0f;
                    lantern.Modulate = c;
                }
            }
            else
            {
                anyVisible = true;
                if (!lantern.Visible)
                    lantern.Visible = true;
                Color c = lantern.Modulate;
                if (MathF.Abs(c.A - lanternAlpha) > 0.003f)
                {
                    c.A = lanternAlpha;
                    lantern.Modulate = c;
                }
            }
        }
        return anyVisible;
    }

    private void SyncAsciiCrtScreenOverlay(
        bool vgEffectiveActive,
        float vgActiveProg,
        float targetMotionMode,
        float prevMotionMode,
        bool waveActive,
        float waveProgress)
    {
        bool targetIsAscii = vgEffectiveActive && vgActiveProg > 0.005f && ImaginationCorridorStyleSpec.IsAsciiMotionMode(targetMotionMode);
        bool prevIsAscii = vgEffectiveActive && vgActiveProg > 0.005f && ImaginationCorridorStyleSpec.IsAsciiMotionMode(prevMotionMode);

        float crtWeight;
        float powerSurge;
        if (waveActive)
        {
            if (targetIsAscii && !prevIsAscii)
            {
                crtWeight = Smoothstep(0.06f, 0.86f, waveProgress);
                powerSurge = Smoothstep(0.08f, 0.34f, waveProgress) * (1.0f - Smoothstep(0.46f, 0.78f, waveProgress)) * 0.85f;
            }
            else if (!targetIsAscii && prevIsAscii)
            {
                crtWeight = 1.0f - Smoothstep(0.08f, 0.86f, waveProgress);
                powerSurge = Smoothstep(0.04f, 0.24f, waveProgress) * (1.0f - Smoothstep(0.32f, 0.58f, waveProgress)) * 0.40f;
            }
            else if (targetIsAscii && prevIsAscii)
            {
                crtWeight = 1.0f;
                powerSurge = 0.0f;
            }
            else
            {
                crtWeight = 0.0f;
                powerSurge = 0.0f;
            }
        }
        else
        {
            crtWeight = targetIsAscii ? Smoothstep(0.08f, 0.42f, vgActiveProg) : 0.0f;
            powerSurge = 0.0f;
        }

        if (_deathFlashbackCrtCap.HasValue)
        {
            crtWeight *= _deathFlashbackCrtCap.Value;
        }

        bool combatEnded =
            NCombatRoom.Instance is { } activeRoom &&
            GodotObject.IsInstanceValid(activeRoom) &&
            (activeRoom.Mode == CombatRoomMode.FinishedCombat ||
             RunManager.Instance is { IsGameOver: true });

        if (combatEnded)
        {
            if (_asciiCrtOverlay != null && GodotObject.IsInstanceValid(_asciiCrtOverlay))
            {
                _asciiCrtOverlay.SetIntensity(0.0f, 0.0f);
                _asciiCrtOverlay.Visible = false;
            }
            if (_asciiCrtLowPerfOverlay != null && GodotObject.IsInstanceValid(_asciiCrtLowPerfOverlay))
            {
                _asciiCrtLowPerfOverlay.SetIntensity(0.0f);
                _asciiCrtLowPerfOverlay.Visible = false;
            }
            return;
        }

        if (ThingsPerfProfile.IsLowPerfEnabled)
        {
            if (_asciiCrtOverlay != null && GodotObject.IsInstanceValid(_asciiCrtOverlay))
            {
                _asciiCrtOverlay.SetIntensity(0.0f, 0.0f);
                _asciiCrtOverlay.Visible = false;
                _asciiCrtOverlay.GetParent()?.RemoveChild(_asciiCrtOverlay);
                _asciiCrtOverlay.QueueFree();
            }
            _asciiCrtOverlay = null;

            if (crtWeight > 0.01f)
            {
                EnsureAsciiCrtLowPerfOverlayMounted();
            }

            if (_asciiCrtLowPerfOverlay != null && GodotObject.IsInstanceValid(_asciiCrtLowPerfOverlay))
            {
                _asciiCrtLowPerfOverlay.SetDeterministicTime(_deterministicTimeOverride);
                _asciiCrtLowPerfOverlay.SetIntensity(crtWeight);
            }
            return;
        }

        if (_asciiCrtLowPerfOverlay != null && GodotObject.IsInstanceValid(_asciiCrtLowPerfOverlay))
        {
            _asciiCrtLowPerfOverlay.SetIntensity(0.0f);
            _asciiCrtLowPerfOverlay.Visible = false;
        }

        if (crtWeight > 0.01f || powerSurge > 0.01f)
        {
            EnsureAsciiCrtOverlayMounted();
        }

        if (_asciiCrtOverlay != null && GodotObject.IsInstanceValid(_asciiCrtOverlay))
        {
            _asciiCrtOverlay.SetDeterministicTime(_deterministicTimeOverride);
            _asciiCrtOverlay.SetIntensity(crtWeight, powerSurge);
        }
    }

    private void UpdateActorLighting(
        float wd,
        float wk,
        float wn,
        float dawnCoolBias,
        float vgActiveProg,
        float vgActiveSurge,
        float t,
        Vector2 activeRay,
        float dynamicFlag,
        float beamScale,
        float shadowDirX,
        Vector3 styleActorShadowTint,
        Vector3 styleActorKeyTint,
        Vector3 styleActorRimTint,
        Vector3 styleFloorShadowTint)
    {
        if (_activeSegmentMasks.Count == 0)
            DiscoverSceneBindings();
        if (_activeSegmentMasks.Count == 0)
            return;

        Viewport? viewport = GetViewport();
        if (viewport == null)
            return;

        Vector2 vpSize = GetViewportRect().Size;
        if (vpSize.X < 1f || vpSize.Y < 1f)
            return;

        EnsureActorShadowHost();

        // Discover active combat creatures in either live NCombatRoom or standalone SubViewport probes.
        // CreaturesChanged marks _actorScanDirty immediately on add/remove; poll only on cooldown as fallback.
        bool shouldRescanActors =
            _deterministicTimeOverride.HasValue ||
            _actorScanDirty ||
            _actorBindings.Count == 0 ||
            _actorScanCooldown <= 0f;
        if (shouldRescanActors)
        {
            _actorScanDirty = false;
            _actorScanCooldown = ThingsPerfProfile.IsLowPerfEnabled ? 0.25f : 0.20f;
            _actorScanBuffer.Clear();
            CollectActiveCreatures(_actorScanBuffer);

            // Bind any newly spawned creatures.
            for (int i = 0; i < _actorScanBuffer.Count; i++)
            {
                NCreature creature = _actorScanBuffer[i];
                if (!_actorBindings.ContainsKey(creature))
                    TryBindActor(creature);
            }
        }

        // Remove freed, exited, or spine-swapped creatures cleanly (third-party form/skin mods may replace SpineBody).
        _staleActors.Clear();
        foreach (KeyValuePair<NCreature, ActorLightBinding> kv in _actorBindings)
        {
            NCreature c = kv.Key;
            ActorLightBinding b = kv.Value;
            if (!GodotObject.IsInstanceValid(c) ||
                !c.IsInsideTree() ||
                !GodotObject.IsInstanceValid(b.Visuals) ||
                (b.UsesShader && (!IsSpineBodyValid(b.SpineBody) || b.ActorShaderMaterial == null || !GodotObject.IsInstanceValid(b.ActorShaderMaterial))))
            {
                _staleActors.Add(c);
            }
        }
        for (int i = 0; i < _staleActors.Count; i++)
            UnbindActor(_staleActors[i]);

        if (_actorBindings.Count == 0)
            return;

        // Select the primary visible segment (segA) and optional right-adjacent chained segment (segB)
        // overlapping the live viewport so arbitrary-length chains (3..N bays) always light actors cleanly,
        // caching global bounds and shadow host inverse across frames unless viewport/scroll/transform changes.
        Transform2D selfGlobal = GetGlobalTransform();
        bool segCacheValid = !_segmentRectsDirty &&
            vpSize == _lastCachedVpSize &&
            MathF.Abs(_scrollPx - _lastCachedRectScrollPx) < 0.01f &&
            _activeSegmentMasks.Count == _lastCachedSegCount &&
            selfGlobal == _lastCachedSelfGlobalTransform &&
            _cachedSegA != null &&
            GodotObject.IsInstanceValid(_cachedSegA.InteriorRect) &&
            (_cachedSegB == null || GodotObject.IsInstanceValid(_cachedSegB.InteriorRect)) &&
            (_actorShadowHost == null || GodotObject.IsInstanceValid(_actorShadowHost));

        SegmentMaskInfo? segA;
        SegmentMaskInfo? segB;
        Vector2 segAMinUv;
        Vector2 segASizeUv;
        float segBOffset;
        Transform2D shadowHostInv;

        if (segCacheValid)
        {
            segA = _cachedSegA!;
            segB = _cachedSegB;
            segAMinUv = _cachedSegAMinUv;
            segASizeUv = _cachedSegASizeUv;
            segBOffset = _cachedSegBOffset;
            shadowHostInv = _cachedShadowHostInv;
        }
        else
        {
            segA = null;
            segB = null;
            float bestLeftX = float.MaxValue;
            float secondLeftX = float.MaxValue;
            Rect2 segARectGlobal = default;
            Rect2 segBRectGlobal = default;
            for (int i = 0; i < _activeSegmentMasks.Count; i++)
            {
                SegmentMaskInfo cand = _activeSegmentMasks[i];
                if (!GodotObject.IsInstanceValid(cand.InteriorRect))
                    continue;
                Rect2 r = cand.InteriorRect.GetGlobalRect();
                if (r.Size.X < 1f || r.Size.Y < 1f)
                    continue;
                // Overlaps viewport horizontally [0 .. vpSize.X]
                if (r.Position.X + r.Size.X >= -64f && r.Position.X <= vpSize.X + 64f)
                {
                    if (r.Position.X < bestLeftX)
                    {
                        segB = segA;
                        secondLeftX = bestLeftX;
                        segBRectGlobal = segARectGlobal;
                        segA = cand;
                        bestLeftX = r.Position.X;
                        segARectGlobal = r;
                    }
                    else if (r.Position.X < secondLeftX)
                    {
                        segB = cand;
                        secondLeftX = r.Position.X;
                        segBRectGlobal = r;
                    }
                }
            }

            if (segA == null)
            {
                segA = _activeSegmentMasks[0];
                if (!GodotObject.IsInstanceValid(segA.InteriorRect))
                    return;
                segARectGlobal = segA.InteriorRect.GetGlobalRect();
            }
            if (!GodotObject.IsInstanceValid(segA.InteriorRect) || segARectGlobal.Size.X < 1f || segARectGlobal.Size.Y < 1f)
                return;

            segAMinUv = segARectGlobal.Position / vpSize;
            segASizeUv = segARectGlobal.Size / vpSize;

            segBOffset = 1.0f;
            if (segB != null && GodotObject.IsInstanceValid(segB.InteriorRect))
                segBOffset = (segBRectGlobal.Position.X - segARectGlobal.Position.X) / segARectGlobal.Size.X;
            else
                segB = null;

            shadowHostInv = _actorShadowHost != null && GodotObject.IsInstanceValid(_actorShadowHost)
                ? _actorShadowHost.GetGlobalTransform().AffineInverse()
                : Transform2D.Identity;

            _cachedSegA = segA;
            _cachedSegB = segB;
            _cachedSegAMinUv = segAMinUv;
            _cachedSegASizeUv = segASizeUv;
            _cachedSegBOffset = segBOffset;
            _cachedShadowHostInv = shadowHostInv;
            _lastCachedVpSize = vpSize;
            _lastCachedRectScrollPx = _scrollPx;
            _lastCachedSegCount = _activeSegmentMasks.Count;
            _lastCachedSelfGlobalTransform = selfGlobal;
            _segmentRectsDirty = false;
        }

        foreach (ActorLightBinding binding in _actorBindings.Values)
        {
            NCreature creature = binding.Creature;
            NCreatureVisuals visuals = binding.Visuals;

            // Compute actor chest center & extent in screen UV for directional key-vs-shadow body shading.
            Vector2 feetGlobal = creature.GlobalPosition;
            Vector2 boundsSize = new(180f, 240f);
            Vector2 centerGlobal = feetGlobal + new Vector2(0f, -110f);
            if (visuals.Bounds != null && GodotObject.IsInstanceValid(visuals.Bounds))
            {
                Rect2 bRect = visuals.Bounds.GetGlobalRect();
                if (bRect.Size.X > 10f && bRect.Size.Y > 10f)
                {
                    boundsSize = bRect.Size;
                    centerGlobal = bRect.Position + bRect.Size * 0.5f;
                    feetGlobal = new Vector2(centerGlobal.X, bRect.Position.Y + bRect.Size.Y);
                }
            }

            Vector2 centerScreenUv = centerGlobal / vpSize;
            Vector2 extentScreenUv = (boundsSize * 0.5f) / vpSize;

            if (binding.UsesShader && binding.ActorShaderMaterial != null && GodotObject.IsInstanceValid(binding.ActorShaderMaterial))
            {
                // Re-assert shader if no temporary vanilla liquid overlay is active.
                if (TryGetNormalMaterial(binding.SpineBody, out Material? curNormal) && curNormal == null)
                    TrySetNormalMaterial(binding.SpineBody, binding.ActorShaderMaterial);

                ShaderMaterial amat = binding.ActorShaderMaterial;
                // Upload texture masks & sconce arrays ONLY when the overlapping corridor segment, lit lantern count,
                // or underlying texture instance changes (or after an external texture disposal/reload).
                Texture2D? segAMask = EnsureValidWindowMask(segA);
                Texture2D? segALight = IsValidObject(segA.StainedGlassLight) ? segA.StainedGlassLight : null;
                bool segAChanged = !ReferenceEquals(binding.LastSegA, segA);
                if (segAChanged)
                {
                    binding.LastSegA = segA;
                    amat.SetShaderParameter(ParamSconceY, segA.SconceY);
                }
                if (segAMask != null && (!IsValidObject(binding.LastActorWindowMaskA) || !ReferenceEquals(binding.LastActorWindowMaskA, segAMask)))
                {
                    binding.LastActorWindowMaskA = segAMask;
                    amat.SetShaderParameter(ParamWindowMaskA, segAMask);
                }
                if (segALight != null && (segAChanged || !IsValidObject(binding.LastActorStainLightA) || !ReferenceEquals(binding.LastActorStainLightA, segALight)))
                {
                    binding.LastActorStainLightA = segALight;
                    amat.SetShaderParameter(ParamStainedGlassLightA, segALight);
                }

                if (segAChanged || binding.LastLitLanternGroups != _litLanternGroupCount)
                {
                    binding.LastLitLanternGroups = _litLanternGroupCount;
                    amat.SetShaderParameter(ParamSconceXsA, segA.GetMaskedSconceXsA(_litLanternGroupCount));
                    amat.SetShaderParameter(ParamSconceXsB, segA.GetMaskedSconceXsB(_litLanternGroupCount));
                }

                Texture2D? segBMask = segB != null ? EnsureValidWindowMask(segB) : null;
                Texture2D? segBLight = segB != null && IsValidObject(segB.StainedGlassLight) ? segB.StainedGlassLight : null;
                bool segBChanged = !binding.HasSegB || !ReferenceEquals(binding.LastSegB, segB) || MathF.Abs(binding.LastSegBOffset - segBOffset) > 1e-4f;
                if (segBChanged)
                {
                    binding.HasSegB = true;
                    binding.LastSegB = segB;
                    binding.LastSegBOffset = segBOffset;
                    if (segB != null && segBMask != null)
                    {
                        binding.LastActorWindowMaskB = segBMask;
                        amat.SetShaderParameter(ParamWindowMaskB, segBMask);
                        if (segBLight != null)
                        {
                            binding.LastActorStainLightB = segBLight;
                            amat.SetShaderParameter(ParamStainedGlassLightB, segBLight);
                        }
                        amat.SetShaderParameter(ParamHasMaskB, 1.0f);
                        amat.SetShaderParameter(ParamSegBOffsetX, segBOffset);
                    }
                    else
                    {
                        binding.LastActorWindowMaskB = null;
                        binding.LastActorStainLightB = null;
                        amat.SetShaderParameter(ParamHasMaskB, 0.0f);
                    }
                }
                else if (segB != null && segBMask != null &&
                         (!IsValidObject(binding.LastActorWindowMaskB) || !ReferenceEquals(binding.LastActorWindowMaskB, segBMask)))
                {
                    binding.LastActorWindowMaskB = segBMask;
                    amat.SetShaderParameter(ParamWindowMaskB, segBMask);
                    amat.SetShaderParameter(ParamHasMaskB, 1.0f);
                }

                if (!binding.HasSegAUv ||
                    binding.LastSegAMinUv.DistanceSquaredTo(segAMinUv) > 1e-8f ||
                    binding.LastSegASizeUv.DistanceSquaredTo(segASizeUv) > 1e-8f)
                {
                    binding.HasSegAUv = true;
                    binding.LastSegAMinUv = segAMinUv;
                    binding.LastSegASizeUv = segASizeUv;
                    amat.SetShaderParameter(ParamSegAUvMin, segAMinUv);
                    amat.SetShaderParameter(ParamSegAUvSize, segASizeUv);
                }

                if (!binding.HasActorUv ||
                    binding.LastCenterUv.DistanceSquaredTo(centerScreenUv) > 1e-8f ||
                    binding.LastExtentUv.DistanceSquaredTo(extentScreenUv) > 1e-8f)
                {
                    binding.HasActorUv = true;
                    binding.LastCenterUv = centerScreenUv;
                    binding.LastExtentUv = extentScreenUv;
                    amat.SetShaderParameter(ParamActorCenterScreenUv, centerScreenUv);
                    amat.SetShaderParameter(ParamActorExtentScreenUv, extentScreenUv);
                }

                bool initActor = !binding.HasActorLightingCache;
                Vector2 actorRay = EnableCelestialCycle ? activeRay : segA.RayVector;
                float actorStainStrength = StainedGlassWindowsActive ? Math.Clamp(_stainedGlassStrength, 0f, 1f) : 0f;
                float actorRefractPulse = StainedGlassWindowsActive ? Math.Clamp(_refractPulse, 0f, 1f) : 0f;

                if (initActor || Changed(binding.LastWd, wd)) { binding.LastWd = wd; amat.SetShaderParameter(ParamMoodDay, wd); }
                if (initActor || Changed(binding.LastWk, wk)) { binding.LastWk = wk; amat.SetShaderParameter(ParamMoodDusk, wk); }
                if (initActor || Changed(binding.LastWn, wn)) { binding.LastWn = wn; amat.SetShaderParameter(ParamMoodNight, wn); }
                if (initActor || Changed(binding.LastDawnCool, dawnCoolBias)) { binding.LastDawnCool = dawnCoolBias; amat.SetShaderParameter(ParamDawnCoolBias, dawnCoolBias); }
                if (initActor || Changed(binding.LastTimeSec, t)) { binding.LastTimeSec = t; amat.SetShaderParameter(ParamTimeSec, t); }
                if (initActor || Changed(binding.LastRay, actorRay)) { binding.LastRay = actorRay; amat.SetShaderParameter(ParamRayVector, actorRay); }
                if (initActor || Changed(binding.LastDynamicFlag, dynamicFlag)) { binding.LastDynamicFlag = dynamicFlag; amat.SetShaderParameter(ParamDynamicRayActive, dynamicFlag); }
                if (initActor || Changed(binding.LastBeamScale, beamScale)) { binding.LastBeamScale = beamScale; amat.SetShaderParameter(ParamCycleBeamScale, beamScale); }
                if (initActor || Changed(binding.LastVgProg, vgActiveProg)) { binding.LastVgProg = vgActiveProg; amat.SetShaderParameter(ParamVanGoghProgress, vgActiveProg); }
                if (initActor || Changed(binding.LastVgSurge, vgActiveSurge)) { binding.LastVgSurge = vgActiveSurge; amat.SetShaderParameter(ParamVanGoghSurge, vgActiveSurge); }
                if (initActor || Changed(binding.LastActorShadowTint, styleActorShadowTint)) { binding.LastActorShadowTint = styleActorShadowTint; amat.SetShaderParameter(ParamStyleActorShadowTint, styleActorShadowTint); }
                if (initActor || Changed(binding.LastActorKeyTint, styleActorKeyTint)) { binding.LastActorKeyTint = styleActorKeyTint; amat.SetShaderParameter(ParamStyleActorKeyTint, styleActorKeyTint); }
                if (initActor || Changed(binding.LastActorRimTint, styleActorRimTint)) { binding.LastActorRimTint = styleActorRimTint; amat.SetShaderParameter(ParamStyleActorRimTint, styleActorRimTint); }
                if (actorStainStrength > 0.001f && segALight != null &&
                    (!IsValidObject(binding.LastActorStainLightA) || !ReferenceEquals(binding.LastActorStainLightA, segALight)))
                {
                    binding.LastActorStainLightA = segALight;
                    amat.SetShaderParameter(ParamStainedGlassLightA, segALight);
                }
                if (actorStainStrength > 0.001f && segBLight != null &&
                    (!IsValidObject(binding.LastActorStainLightB) || !ReferenceEquals(binding.LastActorStainLightB, segBLight)))
                {
                    binding.LastActorStainLightB = segBLight;
                    amat.SetShaderParameter(ParamStainedGlassLightB, segBLight);
                }
                if (initActor || Changed(binding.LastStainStrength, actorStainStrength)) { binding.LastStainStrength = actorStainStrength; amat.SetShaderParameter(ParamStainedGlassStrength, actorStainStrength); }
                if (initActor || Changed(binding.LastRefractPulse, actorRefractPulse)) { binding.LastRefractPulse = actorRefractPulse; amat.SetShaderParameter(ParamRefractPulse, actorRefractPulse); }
                binding.HasActorLightingCache = true;
            }
            else if (_fallbackTintedActorIds.Add(binding.CreatureInstanceId))
            {
                // Clean fallback for non-Spine or custom-shader actors: apply ambient mood modulate
                // once on bind so combat hit-flashes and tint tweens are never overwritten every frame
                // (preserves Visuals.Modulate.A untouched for death/revive fades!).
                Color fallbackTint =
                    new Color(0.95f, 0.94f, 0.92f) * wd +
                    new Color(0.92f, 0.72f, 0.64f) * wk +
                    new Color(0.64f, 0.74f, 0.94f) * wn;
                visuals.Modulate = new Color(fallbackTint.R, fallbackTint.G, fallbackTint.B, visuals.Modulate.A);
            }

            // Update grounded floor contact + dynamically rotating directional cast shadow beneath the boots.
            if (binding.FloorShadowRect != null &&
                GodotObject.IsInstanceValid(binding.FloorShadowRect) &&
                binding.FloorShadowMaterial != null &&
                GodotObject.IsInstanceValid(binding.FloorShadowMaterial))
            {
                Vector2 feetLocal = shadowHostInv * feetGlobal;
                float shadowW = Math.Clamp(boundsSize.X * 2.70f, 340f, 760f);
                float shadowH = Math.Clamp(boundsSize.X * 0.84f, 108f, 236f);
                var shadowPos = new Vector2(feetLocal.X - shadowW * 0.50f, feetLocal.Y - shadowH * 0.44f);
                var shadowSize = new Vector2(shadowW, shadowH);
                if (!binding.HasShadowLayout ||
                    binding.LastShadowPos.DistanceSquaredTo(shadowPos) > 0.25f ||
                    binding.LastShadowSize.DistanceSquaredTo(shadowSize) > 0.25f)
                {
                    binding.HasShadowLayout = true;
                    binding.LastShadowPos = shadowPos;
                    binding.LastShadowSize = shadowSize;
                    binding.FloorShadowRect.Position = shadowPos;
                    binding.FloorShadowRect.Size = shadowSize;
                }

                float aAlpha = visuals.Modulate.A;
                if (creature.Entity is { } entity &&
                    _actorShadowAlphaOverrides.TryGetValue(entity, out float alphaOverride))
                {
                    aAlpha *= alphaOverride;
                }

                bool shouldBeVisible = creature.IsVisibleInTree() && visuals.IsVisibleInTree() && aAlpha > 0.001f;
                if (binding.FloorShadowRect.Visible != shouldBeVisible)
                    binding.FloorShadowRect.Visible = shouldBeVisible;

                ShaderMaterial smat = binding.FloorShadowMaterial;
                bool initShadow = !binding.HasShadowLightingCache;
                if (initShadow || Changed(binding.LastShadowWd, wd)) { binding.LastShadowWd = wd; smat.SetShaderParameter(ParamMoodDay, wd); }
                if (initShadow || Changed(binding.LastShadowWk, wk)) { binding.LastShadowWk = wk; smat.SetShaderParameter(ParamMoodDusk, wk); }
                if (initShadow || Changed(binding.LastShadowWn, wn)) { binding.LastShadowWn = wn; smat.SetShaderParameter(ParamMoodNight, wn); }
                if (initShadow || Changed(binding.LastShadowVgProg, vgActiveProg)) { binding.LastShadowVgProg = vgActiveProg; smat.SetShaderParameter(ParamVanGoghProgress, vgActiveProg); }
                if (initShadow || Changed(binding.LastFloorShadowTint, styleFloorShadowTint)) { binding.LastFloorShadowTint = styleFloorShadowTint; smat.SetShaderParameter(ParamStyleFloorShadowTint, styleFloorShadowTint); }
                if (!binding.HasActorAlpha || MathF.Abs(binding.LastActorAlpha - aAlpha) > 1e-4f)
                {
                    binding.HasActorAlpha = true;
                    binding.LastActorAlpha = aAlpha;
                    smat.SetShaderParameter(ParamActorAlpha, aAlpha);
                }
                if (initShadow || Changed(binding.LastShadowDirX, shadowDirX)) { binding.LastShadowDirX = shadowDirX; smat.SetShaderParameter(ParamShadowDirX, shadowDirX); }
                if (initShadow || Changed(binding.LastShadowCycleScale, beamScale)) { binding.LastShadowCycleScale = beamScale; smat.SetShaderParameter(ParamShadowCycleScale, beamScale); }
                binding.HasShadowLightingCache = true;
            }
        }
    }

    internal static bool IsSpineBodyValid(MegaSprite? spineBody) =>
        spineBody?.BoundObject is GodotObject bound && GodotObject.IsInstanceValid(bound);

    internal static bool TryGetNormalMaterial(MegaSprite? spineBody, out Material? material)
    {
        material = null;
        if (!IsSpineBodyValid(spineBody))
            return false;
        try
        {
            material = spineBody!.GetNormalMaterial();
            return true;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
    }

    internal static bool TrySetNormalMaterial(MegaSprite? spineBody, Material? material)
    {
        if (!IsSpineBodyValid(spineBody))
            return false;
        if (material != null && !GodotObject.IsInstanceValid(material))
            material = null;
        try
        {
            spineBody!.SetNormalMaterial(material!);
            return true;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
    }

    private void TryBindActor(NCreature creature)
    {
        if (!GodotObject.IsInstanceValid(creature) || creature.Visuals == null || !GodotObject.IsInstanceValid(creature.Visuals))
            return;

        NCreatureVisuals visuals = creature.Visuals;
        MegaSprite? spineBody = visuals.SpineBody;
        bool spineValid = TryGetNormalMaterial(spineBody, out Material? existingNormal);
        if (existingNormal is ShaderMaterial existingShaderMat && GodotObject.IsInstanceValid(existingShaderMat))
            ThingsImaginationBeast.SyncDoodleMaterialVariant(existingShaderMat);
        bool canUseShader = spineValid && existingNormal == null;

        ShaderMaterial? actorMat = null;
        if (canUseShader)
        {
            Shader? actorShader = ThingsPerfProfile.IsLowPerfEnabled && ResourceLoader.Exists(ActorLightingLowPerfShaderPath)
                ? EnsureValidShader(ref _actorLightingLowPerfShader, ActorLightingLowPerfShaderPath)
                : null;
            actorShader ??= EnsureValidShader(ref _actorLightingShader, ActorLightingShaderPath);
            if (actorShader != null)
            {
                actorMat = new ShaderMaterial
                {
                    Shader = actorShader,
                    ResourceLocalToScene = true,
                };
                if (!TrySetNormalMaterial(spineBody, actorMat))
                {
                    actorMat = null;
                    canUseShader = false;
                }
            }
            else
            {
                canUseShader = false;
            }
        }

        ColorRect? shadowRect = null;
        ShaderMaterial? shadowMat = null;
        if (_actorShadowHost != null && GodotObject.IsInstanceValid(_actorShadowHost))
        {
            Shader? shadowShader = EnsureValidShader(ref _actorShadowShader, ActorShadowShaderPath);
            if (shadowShader != null)
            {
                shadowMat = new ShaderMaterial
                {
                    Shader = shadowShader,
                    ResourceLocalToScene = true,
                };
                shadowMat.SetShaderParameter(ParamBeamExposure, 0.74f);
                shadowRect = new ColorRect
                {
                    Name = $"Shadow_{creature.GetInstanceId()}",
                    MouseFilter = MouseFilterEnum.Ignore,
                    Material = shadowMat,
                    Size = new Vector2(320f, 128f),
                };
                _actorShadowHost.AddChild(shadowRect);
            }
        }

        _actorBindings[creature] = new ActorLightBinding
        {
            CreatureInstanceId = creature.GetInstanceId(),
            Creature = creature,
            Visuals = visuals,
            SpineBody = spineBody,
            OriginalNormalMaterial = existingNormal,
            OriginalModulate = visuals.Modulate,
            ActorShaderMaterial = actorMat,
            FloorShadowRect = shadowRect,
            FloorShadowMaterial = shadowMat,
            UsesShader = canUseShader,
        };
    }

    private void UnbindActor(NCreature creature)
    {
        if (!_actorBindings.TryGetValue(creature, out ActorLightBinding? binding))
            return;

        _actorBindings.Remove(creature);
        _fallbackTintedActorIds.Remove(binding.CreatureInstanceId);

        if (binding.FloorShadowRect != null && GodotObject.IsInstanceValid(binding.FloorShadowRect))
            binding.FloorShadowRect.QueueFree();

        if (GodotObject.IsInstanceValid(binding.Visuals))
        {
            if (binding.UsesShader)
            {
                if (TryGetNormalMaterial(binding.SpineBody, out Material? curNormal) &&
                    ReferenceEquals(curNormal, binding.ActorShaderMaterial))
                {
                    TrySetNormalMaterial(binding.SpineBody, binding.OriginalNormalMaterial);
                }
            }
            else
            {
                Color cur = binding.Visuals.Modulate;
                binding.Visuals.Modulate = new Color(binding.OriginalModulate.R, binding.OriginalModulate.G, binding.OriginalModulate.B, cur.A);
            }
        }
    }

    private void RestoreAllActorBindings()
    {
        try
        {
            _staleActors.Clear();
            foreach (NCreature c in _actorBindings.Keys)
                _staleActors.Add(c);
            for (int i = 0; i < _staleActors.Count; i++)
                UnbindActor(_staleActors[i]);
        }
        finally
        {
            _actorBindings.Clear();
            _actorShadowAlphaOverrides.Clear();
            _fallbackTintedActorIds.Clear();
        }
    }

    private static SyncedMaterialCache CreateSyncedMaterialCache(CanvasItem ci, ShaderMaterial mat)
    {
        string nodeName = ci.Name.ToString();
        string shaderPath = IsValidObject(mat.Shader) ? (mat.Shader!.ResourcePath ?? string.Empty) : string.Empty;

        if (nodeName == "TyndallShaftsBack" ||
            nodeName == "TyndallFrontVeil" ||
            nodeName == "StainedGlassPane" ||
            shaderPath.EndsWith("journey_tyndall_rays.gdshader", StringComparison.Ordinal) ||
            shaderPath.EndsWith("journey_tyndall_rays_lowperf.gdshader", StringComparison.Ordinal) ||
            shaderPath.EndsWith("journey_stained_glass_pane.gdshader", StringComparison.Ordinal) ||
            shaderPath.EndsWith("journey_stained_glass_pane_lowperf.gdshader", StringComparison.Ordinal))
        {
            return new SyncedMaterialCache
            {
                BindSkyStyleTextures = false,
                BindCorridorStyleTextures = false,
            };
        }

        if (nodeName == "SkyBackdrop" ||
            shaderPath.Contains("journey_sky_backdrop", StringComparison.Ordinal))
        {
            return new SyncedMaterialCache
            {
                BindSkyStyleTextures = true,
                BindCorridorStyleTextures = false,
            };
        }

        if (nodeName == "CorridorInterior" ||
            shaderPath.Contains("journey_corridor_lighting", StringComparison.Ordinal) ||
            shaderPath.Contains("journey_corridor_steady_", StringComparison.Ordinal) ||
            shaderPath.Contains("journey_corridor_wave_", StringComparison.Ordinal))
        {
            return new SyncedMaterialCache
            {
                BindSkyStyleTextures = false,
                BindCorridorStyleTextures = true,
            };
        }

        return new SyncedMaterialCache
        {
            BindSkyStyleTextures = true,
            BindCorridorStyleTextures = true,
        };
    }

    private void CollectActiveCreatures(List<NCreature> results)
    {
        if (NCombatRoom.Instance is { } room)
        {
            foreach (NCreature c in room.CreatureNodes)
            {
                if (GodotObject.IsInstanceValid(c) && c.IsInsideTree())
                    results.Add(c);
            }
            if (results.Count > 0)
                return;
        }

        // Fallback for standalone preview scenes / SubViewport probes without NCombatRoom.Instance.
        Node? searchRoot = GetParent();
        if (searchRoot?.Name == "BgContainer" && searchRoot.GetParent() != null)
            searchRoot = searchRoot.GetParent();
        if (searchRoot != null)
            FindCreaturesRecursive(searchRoot, results);
    }

    private void FindCreaturesRecursive(Node node, List<NCreature> results)
    {
        if (node == this)
            return;

        if (node is NCreature creature && GodotObject.IsInstanceValid(creature) && creature.IsInsideTree())
        {
            results.Add(creature);
            return;
        }

        int count = node.GetChildCount();
        for (int i = 0; i < count; i++)
            FindCreaturesRecursive(node.GetChild(i), results);
    }

    private static string ResolveStainedGlassVariantTag(string interiorTexPath)
    {
        if (interiorTexPath.Contains("corridor_02", StringComparison.OrdinalIgnoreCase))
            return "02";
        if (interiorTexPath.Contains("worn_01", StringComparison.OrdinalIgnoreCase))
            return "worn_01";
        return "01";
    }

    private static (string PanePath, string LightPath) ResolveStainedGlassPaths(string variantTag) => variantTag switch
    {
        "02" => (StainedGlassPane02Path, StainedGlassLight02Path),
        "worn_01" => (StainedGlassPaneWorn01Path, StainedGlassLightWorn01Path),
        _ => (StainedGlassPane01Path, StainedGlassLight01Path),
    };

    private static Vector4 ResolveStainedGlassUvRect(string variantTag, Texture2D paneTex)
    {
        int w = paneTex.GetWidth();
        int h = paneTex.GetHeight();
        return variantTag switch
        {
            "02" when w == 1860 && h == 303 => new Vector4(95f / 2048f, 45f / 960f, 1860f / 2048f, 303f / 960f),
            "worn_01" when w == 1699 && h == 307 => new Vector4(182f / 2048f, 44f / 960f, 1699f / 2048f, 307f / 960f),
            "01" when w == 1710 && h == 297 => new Vector4(168f / 2048f, 47f / 960f, 1710f / 2048f, 297f / 960f),
            _ => new Vector4(0f, 0f, 1f, 1f),
        };
    }

    private void EnsureStainedGlassBindings()
    {
        if (_activeSegmentMasks.Count == 0)
            return;

        string activePaneShaderPath = ThingsPerfProfile.IsLowPerfEnabled
            ? StainedGlassPaneLowPerfShaderPath
            : StainedGlassPaneShaderPath;
        if (_stainedGlassPaneShader != null &&
            IsValidObject(_stainedGlassPaneShader) &&
            !string.Equals(_stainedGlassPaneShader.ResourcePath, activePaneShaderPath, StringComparison.Ordinal))
        {
            _stainedGlassPaneShader = null;
        }
        Shader? paneShader = EnsureValidShader(ref _stainedGlassPaneShader, activePaneShaderPath);

        for (int i = 0; i < _activeSegmentMasks.Count; i++)
        {
            SegmentMaskInfo seg = _activeSegmentMasks[i];
            if (!IsValidObject(seg.InteriorRect))
                continue;

            bool lightNeedsRebind = !seg.StainedGlassBound || (!seg.StainedGlassLightMissing && !IsValidObject(seg.StainedGlassLight));
            TextureRect? cachedPaneNode = IsValidObject(seg.StainedGlassPaneNode) ? seg.StainedGlassPaneNode : null;
            ShaderMaterial? cachedPaneMat = IsValidObject(seg.StainedGlassPaneMaterial) ? seg.StainedGlassPaneMaterial : null;
            bool paneNeedsRebind = !seg.StainedGlassBound ||
                (!seg.StainedGlassPaneMissing &&
                 paneShader != null &&
                 (cachedPaneNode == null ||
                  !IsValidObject(cachedPaneNode.Texture) ||
                  cachedPaneMat == null ||
                  !IsValidObject(cachedPaneMat.Shader)));

            if (lightNeedsRebind || paneNeedsRebind)
            {
                (string panePath, string lightPath) = ResolveStainedGlassPaths(seg.VariantTag);

                if (lightNeedsRebind)
                {
                    if (!ResourceLoader.Exists(lightPath))
                    {
                        seg.StainedGlassLightMissing = true;
                        seg.StainedGlassLight = null;
                    }
                    else
                    {
                        Texture2D? lightTex = LoadValidResource<Texture2D>(lightPath);
                        seg.StainedGlassLight = lightTex;
                        if (lightTex != null)
                        {
                            if (IsValidObject(seg.InteriorMaterial))
                                seg.InteriorMaterial!.SetShaderParameter(ParamStainedGlassLight, lightTex);
                            if (IsValidObject(seg.TyndallBackMaterial))
                                seg.TyndallBackMaterial!.SetShaderParameter(ParamStainedGlassLight, lightTex);
                        }
                    }
                }

                if (paneNeedsRebind &&
                    paneShader != null &&
                    seg.InteriorRect.GetParent() is Control parentCtrl &&
                    IsValidObject(parentCtrl))
                {
                    if (!ResourceLoader.Exists(panePath))
                    {
                        seg.StainedGlassPaneMissing = true;
                    }
                    else
                    {
                        Texture2D? paneTex = LoadValidResource<Texture2D>(panePath);
                        if (paneTex != null)
                        {
                            Vector4 uvRect = ResolveStainedGlassUvRect(seg.VariantTag, paneTex);
                            float ox = seg.InteriorRect.OffsetLeft;
                            float oy = seg.InteriorRect.OffsetTop;
                            float iw = seg.InteriorRect.OffsetRight - ox;
                            float ih = seg.InteriorRect.OffsetBottom - oy;
                            float paneLeft = ox + iw * uvRect.X;
                            float paneTop = oy + ih * uvRect.Y;
                            float paneRight = paneLeft + iw * uvRect.Z;
                            float paneBottom = paneTop + ih * uvRect.W;

                            TextureRect? paneNode = cachedPaneNode ?? parentCtrl.GetNodeOrNull<TextureRect>("StainedGlassPane");
                            if (!IsValidObject(paneNode))
                                paneNode = null;
                            ShaderMaterial? paneMat = paneNode?.Material as ShaderMaterial;
                            if (!IsValidObject(paneMat))
                                paneMat = null;

                            if (paneNode == null)
                            {
                                paneMat = new ShaderMaterial
                                {
                                    Shader = paneShader,
                                    ResourceLocalToScene = true,
                                };
                                paneNode = new TextureRect
                                {
                                    Name = "StainedGlassPane",
                                    MouseFilter = MouseFilterEnum.Ignore,
                                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                                    OffsetLeft = paneLeft,
                                    OffsetTop = paneTop,
                                    OffsetRight = paneRight,
                                    OffsetBottom = paneBottom,
                                    Texture = paneTex,
                                    Material = paneMat,
                                };
                                parentCtrl.AddChild(paneNode);
                                // Place strictly BEHIND CorridorInterior so carved stone mullions & rose tracery frame the glass!
                                parentCtrl.MoveChild(paneNode, seg.InteriorRect.GetIndex());
                            }
                            else
                            {
                                if (!IsValidObject(paneNode.Texture) || !ReferenceEquals(paneNode.Texture, paneTex))
                                    paneNode.Texture = paneTex;
                                paneNode.OffsetLeft = paneLeft;
                                paneNode.OffsetTop = paneTop;
                                paneNode.OffsetRight = paneRight;
                                paneNode.OffsetBottom = paneBottom;
                                if (paneMat == null)
                                {
                                    paneMat = new ShaderMaterial
                                    {
                                        Shader = paneShader,
                                        ResourceLocalToScene = true,
                                    };
                                    paneNode.Material = paneMat;
                                }
                                else if (!IsValidObject(paneMat.Shader))
                                {
                                    paneMat.Shader = paneShader;
                                    int matIdx = _stainedGlassPaneMaterials.IndexOf(paneMat);
                                    if (matIdx >= 0 && matIdx < _stainedPaneCaches.Count)
                                        _stainedPaneCaches[matIdx].Initialized = false;
                                }
                            }

                            paneMat?.SetShaderParameter(ParamUvRect, uvRect);

                            seg.StainedGlassPaneNode = paneNode;
                            seg.StainedGlassPaneMaterial = paneMat;
                            if (paneMat != null && !_stainedGlassPaneMaterials.Contains(paneMat))
                            {
                                _stainedGlassPaneMaterials.Add(paneMat);
                                _stainedPaneCaches.Add(new StainedPaneMaterialCache());
                            }
                        }
                    }
                }

                seg.StainedGlassBound = true;
            }
        }

        SyncFrontVeilTextures(bindStainedGlass: true);
    }

    private SegmentMaskInfo ResolveFrontVeilSegment(CanvasItem? veilNode, SegmentMaskInfo fallbackSeg)
    {
        if (_activeSegmentMasks.Count <= 1 || veilNode == null || !IsValidObject(veilNode))
            return fallbackSeg;

        string parentName = veilNode.GetParent()?.Name.ToString() ?? string.Empty;
        if (parentName.StartsWith("ChainedFg_", StringComparison.Ordinal) &&
            int.TryParse(parentName.AsSpan("ChainedFg_".Length), out int bayIdx) &&
            bayIdx >= 0)
        {
            if (bayIdx < _chainSegments.Count && GodotObject.IsInstanceValid(_chainSegments[bayIdx]))
            {
                TextureRect? bayInterior = _chainSegments[bayIdx].GetNodeOrNull<TextureRect>("CorridorSegment/CorridorInterior");
                if (bayInterior != null)
                {
                    for (int s = 0; s < _activeSegmentMasks.Count; s++)
                    {
                        if (ReferenceEquals(_activeSegmentMasks[s].InteriorRect, bayInterior))
                            return _activeSegmentMasks[s];
                    }
                }
            }
            if (bayIdx < _activeSegmentMasks.Count)
                return _activeSegmentMasks[bayIdx];
        }

        return fallbackSeg;
    }

    private void SyncFrontVeilTextures(bool bindStainedGlass)
    {
        if (_activeSegmentMasks.Count == 0 || _frontVeilMaterials.Count == 0)
            return;

        while (_frontVeilTextureCaches.Count < _frontVeilMaterials.Count)
            _frontVeilTextureCaches.Add(new FrontVeilTextureCache());

        SegmentMaskInfo fallbackSeg = _activeSegmentMasks[0];
        for (int i = 0; i < _frontVeilMaterials.Count; i++)
        {
            ShaderMaterial fmat = _frontVeilMaterials[i];
            if (!IsValidObject(fmat))
                continue;

            FrontVeilTextureCache fcache = _frontVeilTextureCaches[i];
            SegmentMaskInfo matchedSeg = ResolveFrontVeilSegment(fcache.VeilNode, fallbackSeg);

            Texture2D? segMask = EnsureValidWindowMask(matchedSeg);
            if (segMask != null && IsValidObject(segMask) &&
                (!IsValidObject(fcache.LastWindowMask) || !ReferenceEquals(fcache.LastWindowMask, segMask)))
            {
                fcache.LastWindowMask = segMask;
                fmat.SetShaderParameter(ParamWindowMask, segMask);
            }

            if (bindStainedGlass && IsValidObject(matchedSeg.StainedGlassLight))
            {
                Texture2D lightTex = matchedSeg.StainedGlassLight!;
                if (!IsValidObject(fcache.LastStainedGlassLight) || !ReferenceEquals(fcache.LastStainedGlassLight, lightTex))
                {
                    fcache.LastStainedGlassLight = lightTex;
                    fmat.SetShaderParameter(ParamStainedGlassLight, lightTex);
                }
            }
        }
    }

    private static int ResolveLanternGroup(StringName nodeName)
    {
        string name = nodeName.ToString();
        int underscore = name.LastIndexOf('_');
        if (underscore >= 0 && underscore + 1 < name.Length &&
            int.TryParse(name.AsSpan(underscore + 1), out int idx) &&
            idx >= 0)
        {
            return (idx / 2) + 1;
        }
        return 1;
    }

    private static MoodNodeEntry CreateMoodNodeEntry(CanvasItem node, float alphaScale, bool isStarGlints = false)
    {
        var particles = new List<CpuParticles2D>();
        CollectChildCpuParticles(node, particles);
        return new MoodNodeEntry
        {
            Node = node,
            Particles = particles.ToArray(),
            AlphaScale = alphaScale,
            IsStarGlints = isStarGlints,
        };
    }

    private static void CollectChildCpuParticles(Node node, List<CpuParticles2D> target)
    {
        if (node is CpuParticles2D p)
            target.Add(p);
        int count = node.GetChildCount();
        for (int i = 0; i < count; i++)
            CollectChildCpuParticles(node.GetChild(i), target);
    }

    private static void ApplyMoodVisibility(List<MoodNodeEntry> entries, float weight, float starGlintWeight = -1f)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            MoodNodeEntry entry = entries[i];
            CanvasItem node = entry.Node;
            if (!GodotObject.IsInstanceValid(node))
                continue;
            float entryWeight = (entry.IsStarGlints && starGlintWeight >= 0f) ? starGlintWeight : weight;
            float targetAlpha = Math.Clamp(entryWeight * entry.AlphaScale, 0f, 1f);
            bool vis = targetAlpha > 0.01f;
            if (node.Visible != vis)
                node.Visible = vis;

            // Freeze hidden Day/Dusk/Night particle subtrees via ProcessMode.Disabled:
            // spends zero CPU while hidden AND preserves pre-populated particle positions on crossfade!
            ProcessModeEnum targetMode = vis ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
            if (node.ProcessMode != targetMode)
                node.ProcessMode = targetMode;

            if (vis)
            {
                Color c = node.Modulate;
                if (MathF.Abs(c.A - targetAlpha) > 0.002f)
                {
                    c.A = targetAlpha;
                    node.Modulate = c;
                }
            }
        }
    }

    private static Vector3 MoodToWeights(JourneySkyMood mood) => mood switch
    {
        JourneySkyMood.Daylight => new Vector3(1f, 0f, 0f),
        JourneySkyMood.Dusk => new Vector3(0f, 1f, 0f),
        JourneySkyMood.StarryNight => new Vector3(0f, 0f, 1f),
        _ => new Vector3(1f, 0f, 0f),
    };

    private static float PickDeterministicStartPhase()
    {
        try
        {
            IRunState? state = RunManager.Instance?.DebugOnlyGetState();
            if (state != null)
            {
                ulong seed = (ulong)(uint)state.Rng.Seed + (ulong)state.TotalFloor * 2654435761UL;
                return (float)((seed % 1000UL) / 1000.0);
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

        // Default to golden late-morning sunrise arc (0.14) so immediate visuals showcase glowing diagonal sunbeams!
        return 0.14f;
    }

    private static JourneySkyMood PickDeterministicMood()
    {
        try
        {
            IRunState? state = RunManager.Instance?.DebugOnlyGetState();
            if (state != null)
            {
                ulong seed = (ulong)(uint)state.Rng.Seed + (ulong)state.TotalFloor * 2654435761UL;
                return (JourneySkyMood)(int)(seed % 3UL);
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

        ulong fallback = (ulong)Math.Abs(DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond);
        return (JourneySkyMood)(int)(fallback % 3UL);
    }
}
