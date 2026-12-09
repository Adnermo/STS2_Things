using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Config;
using STS2_Things.Features.JourneyProps;

namespace STS2_Things.Visuals;

/// <summary>
/// Renders a grounded destructible Journey background prop or architectural fixture with real-time per-pixel
/// room lighting (<c>journey_prop_lighting.gdshader</c>) and rotating/directional floor cast shadows
/// (<c>journey_actor_shadow.gdshader</c>), hosts its detached <see cref="NCreature"/> proxy,
/// manages the deep-blue vanilla HP bar (hidden until targeted by a single-target Attack card),
/// and drives hit recoil, debris chips, and fractured texture-shard destruction animation.
/// </summary>
[GlobalClass]
public partial class NJourneyPropNode : Control, IJourneyPropVisualTarget
{
    public const int HealthBarWorldZIndex = -6;
    private const float MinHealthBarWidthPx = 116f;
    private const float PostHitBarRevealSeconds = 0.72f;
    private const float RoomPlateWidth = 2764.8f;
    private const float RoomPlateHeight = 1296.0f;

    private const string PropLightingShaderPath = "res://shaders/backgrounds/journey_prop_lighting.gdshader";
    private const string PropLightingLowPerfShaderPath = "res://shaders/backgrounds/journey_prop_lighting_lowperf.gdshader";
    private const string ActorShadowShaderPath = "res://shaders/backgrounds/journey_actor_shadow.gdshader";

    private static readonly StringName ParamLightMode = "light_mode";
    private static readonly StringName ParamPropUvRect = "prop_uv_rect";
    private static readonly StringName ParamFlipX = "flip_x";
    private static readonly StringName ParamWindowMask = "window_mask";
    private static readonly StringName ParamStainedGlassLight = "stained_glass_light";
    private static readonly StringName ParamTimeSec = "time_sec";

    private static readonly StringName ParamMoodDay = "mood_day";
    private static readonly StringName ParamMoodDusk = "mood_dusk";
    private static readonly StringName ParamMoodNight = "mood_night";
    private static readonly StringName ParamDawnCoolBias = "dawn_cool_bias";
    private static readonly StringName ParamEclipseProgress = "eclipse_progress";
    private static readonly StringName ParamVanGoghProgress = "van_gogh_progress";
    private static readonly StringName ParamVanGoghSurge = "van_gogh_surge";
    private static readonly StringName ParamStainedGlassStrength = "stained_glass_strength";
    private static readonly StringName ParamRefractPulse = "refract_pulse";
    private static readonly StringName ParamRayVector = "ray_vector";
    private static readonly StringName ParamDynamicRayActive = "dynamic_ray_active";
    private static readonly StringName ParamCycleBeamScale = "cycle_beam_scale";

    private static readonly StringName ParamSconceY = "sconce_y";
    private static readonly StringName ParamSconceGlowStrength = "sconce_glow_strength";
    private static readonly StringName ParamSconceXsA = "sconce_xs_a";
    private static readonly StringName ParamSconceXsB = "sconce_xs_b";

    private static readonly StringName ParamTravelOffset = "travel_offset";
    private static readonly StringName ParamMotionDirection = "motion_direction";
    private static readonly StringName ParamPoleSpacing = "pole_spacing";
    private static readonly StringName ParamHorizonY = "horizon_y";
    private static readonly StringName ParamFloorLightSlopeX = "floor_light_slope_x";
    private static readonly StringName ParamRuinedVista = "ruined_vista";
    private static readonly StringName ParamForestTheme = "forest_theme";
    private static readonly StringName ParamEmeraldForestTheme = "emerald_forest_theme";
    private static readonly StringName ParamForestCanopyTex = "forest_canopy_tex";
    private static readonly StringName ParamStoneArchTex = "stone_arch_tex";

    private static readonly StringName ParamMoonRiseProgress = "moon_rise_progress";
    private static readonly StringName ParamMoonLuminance = "moon_luminance";
    private static readonly StringName ParamBloodMoonMix = "blood_moon_mix";
    private static readonly StringName ParamFrostChillMix = "frost_chill_mix";
    private static readonly StringName ParamDeckWetness = "deck_wetness";
    private static readonly StringName ParamStrikePulse = "strike_pulse";
    private static readonly StringName ParamDawnProgress = "dawn_progress";
    private static readonly StringName ParamSunDaylightMix = "sun_daylight_mix";
    private static readonly StringName ParamSunRiseProgress = "sun_rise_progress";
    private static readonly StringName ParamSunLuminance = "sun_luminance";
    private static readonly StringName ParamZenithBlazeMix = "zenith_blaze_mix";
    private static readonly StringName ParamSolarScorchMix = "solar_scorch_mix";
    private static readonly StringName ParamDeckHeat = "deck_heat";
    private static readonly StringName ParamEclipseMix = "eclipse_mix";
    private static readonly StringName ParamEclipseCoronaBoost = "eclipse_corona_boost";

    private static readonly StringName ParamHitFlash = "hit_flash";
    private static readonly StringName ParamHitFlashColor = "hit_flash_color";
    private static readonly StringName ParamTargetHighlight = "target_highlight";

    private static readonly StringName ParamBeamExposure = "beam_exposure";
    private static readonly StringName ParamActorAlpha = "actor_alpha";
    private static readonly StringName ParamShadowDirX = "shadow_dir_x";
    private static readonly StringName ParamShadowCycleScale = "shadow_cycle_scale";

    private static readonly MethodInfo? NCreatureUpdateBoundsMethod =
        AccessTools.Method(typeof(NCreature), "UpdateBounds", [typeof(Node)]);

    private static readonly FieldInfo? StateDisplayHpBarHitboxField =
        AccessTools.Field(typeof(NCreatureStateDisplay), "_hpBarHitbox");

#if !STS2_V113_1
    private static readonly FieldInfo? StateDisplayOriginalPosField =
        AccessTools.Field(typeof(NCreatureStateDisplay), "_originalPosition");
#endif

    private static Shader? _sharedPropLightShader;
    private static Shader? _sharedPropLightLowPerfShader;
    private static Shader? _sharedActorShadowShader;
    private static GradientTexture2D? _sharedFallbackShadowTexture;

    private bool _subscribedPerfProfile;

    private ThingsPropInstance? _prop;
    private ThingsJourneyPropSpec? _spec;
    private NJourneyPropLayer? _ownerLayer;

    private ColorRect? _shadowRect;
    private ShaderMaterial? _shadowMat;
    private Sprite2D? _wallDropShadow;
    private Sprite2D? _fallbackShadowSprite;
    private Sprite2D? _propSprite;
    private ShaderMaterial? _propLightMat;
    private NCreature? _creatureProxy;
    private NCreatureStateDisplay? _stateDisplay;

    private Texture2D? _loadedTexture;
    private Texture2D? _boundWindowMask;
    private Texture2D? _boundStainedGlassLight;
    private Texture2D? _boundForestCanopyTex;
    private Texture2D? _boundStoneArchTex;
    private int _boundLightMode = -1;
    private bool _hasCorridorLightCache;
    private float _lastMoodDay;
    private float _lastMoodDusk;
    private float _lastMoodNight;
    private float _lastDawnCoolBias;
    private float _lastEclipseProgress;
    private float _lastVanGoghProgress;
    private float _lastVanGoghSurge;
    private float _lastStainedGlassStrength;
    private float _lastRefractPulse;
    private Vector2 _lastRayVector;
    private float _lastDynamicRayActive;
    private float _lastCycleBeamScale;
    private float _lastSconceY;
    private Vector4 _lastSconceXsA;
    private Vector4 _lastSconceXsB;
    private float _lastTimeSec;
    private float _lastTravelOffset;
    private bool _hasTrainLightCache;
    private float _lastTrainMotionDirection;
    private float _lastTrainPoleSpacing;
    private float _lastTrainHorizonY;
    private float _lastTrainFloorLightSlopeX;
    private float _lastTrainRuinedVista;
    private float _lastTrainForestTheme;
    private float _lastTrainEmeraldForestTheme;
    private float _lastTrainSconceGlowStrength;
    private bool _hasSunMoonLightCache;
    private float _lastSmMotionDirection;
    private float _lastSmPoleSpacing;
    private float _lastSmMoonRiseProgress;
    private float _lastSmMoonLuminance;
    private float _lastSmBloodMoonMix;
    private float _lastSmFrostChillMix;
    private float _lastSmDeckWetness;
    private float _lastSmStrikePulse;
    private float _lastSmDawnProgress;
    private float _lastSmSunDaylightMix;
    private float _lastSmSunRiseProgress;
    private float _lastSmSunLuminance;
    private float _lastSmZenithBlazeMix;
    private float _lastSmSolarScorchMix;
    private float _lastSmDeckHeat;
    private float _lastSmSconceGlowStrength;
    private float _lastSmEclipseMix;
    private float _lastSmEclipseCoronaBoost;
    private bool _hasShadowLightCache;
    private float _lastShadowMoodDay;
    private float _lastShadowMoodDusk;
    private float _lastShadowMoodNight;
    private float _lastShadowVanGoghProgress;
    private float _lastShadowExposure;
    private float _lastShadowDirX;
    private float _lastShadowCycleScale;
    private float _lastShadowActorAlpha;
    private Vector2 _baseSpriteScale = Vector2.One;
    private Vector2 _renderedSize = new(140f, 180f);
    private Color _ambientTint = Colors.White;

    private bool _flipX;
    private bool _isTargeted;
    private bool _isBrokenVisual;
    private float _postHitRevealTimer;
    private float _shadowAlpha = 0.92f;

    private Tween? _recoilTween;
    private Tween? _flashTween;
    private Tween? _barFadeTween;

    private readonly List<DebrisPiece> _activeDebris = new();

    private sealed class DebrisPiece
    {
        public required Node2D Node;
        public required Vector2 Velocity;
        public required float AngularVelocity;
        public required float Gravity;
        public required float FloorY;
        public required float Lifetime;
        public float Elapsed;
        public int Bounces;
    }

    public ThingsPropInstance? PropInstance => _prop;
    public ThingsJourneyPropSpec? PropSpec => _spec;
    public NCreature? CreatureProxy => _creatureProxy;
    public Vector2 RenderedSize => _renderedSize;
    public bool IsTargetedByIndicator => _isTargeted;
    public bool HasDynamicLightingMaterial => _propLightMat != null && _propSprite != null && _propSprite.Material == _propLightMat;
    public bool HasDynamicCastShadow => (_shadowMat != null && _shadowRect != null && _shadowRect.Material == _shadowMat) || _wallDropShadow != null;
    public bool HasWallDropShadow => _wallDropShadow != null;

    public override void _Ready()
    {
        base._Ready();
        UpdateProcessState();
    }

    private void UpdateProcessState()
    {
        bool needsProcess = (_postHitRevealTimer > 0f && !_isBrokenVisual) || _activeDebris.Count > 0;
        if (IsProcessing() != needsProcess)
            SetProcess(needsProcess);
    }

    public Rect2 GetLocalFootprintRect()
    {
        float halfW = _renderedSize.X * 0.5f;
        return new Rect2(-halfW, -_renderedSize.Y, _renderedSize.X, _renderedSize.Y);
    }

    public void Initialize(
        NJourneyPropLayer ownerLayer,
        ThingsPropInstance? propInstance,
        ThingsJourneyPropSpec spec,
        Vector2 nominalLocalPos,
        float depthScale,
        bool flipX)
    {
        _ownerLayer = ownerLayer;
        _prop = propInstance;
        _spec = spec;
        _flipX = flipX;

        Name = propInstance != null ? $"JourneyProp_{propInstance.SlotIndex}_{spec.Id}" : $"JourneyPropPreview_{spec.Id}";
        Position = nominalLocalPos;
        MouseFilter = MouseFilterEnum.Ignore;

        _loadedTexture = ResourceLoader.Load<Texture2D>(spec.TexturePath, null, ResourceLoader.CacheMode.Reuse);
        Vector2 texSize = _loadedTexture?.GetSize() ?? new Vector2(512f, 512f);
        float texW = MathF.Max(16f, texSize.X);
        float texH = MathF.Max(16f, texSize.Y);

        float targetHeight = spec.NominalHeightPx * Math.Clamp(depthScale, 0.72f, 1.18f);
        float uniformScale = targetHeight / texH;
        float renderedW = texW * uniformScale;
        float renderedH = texH * uniformScale;
        _renderedSize = new Vector2(renderedW, renderedH);
        _baseSpriteScale = new Vector2(flipX ? -uniformScale : uniformScale, uniformScale);

        BuildVisualChildren(renderedW, renderedH, texH);

        if (propInstance != null && !TestMode.IsOn)
        {
            MountDetachedCreatureProxy(propInstance, renderedW, renderedH);
        }
    }

    public void SetAmbientTint(Color tint)
    {
        _ambientTint = tint;
        if (_propLightMat == null && _propSprite != null && GodotObject.IsInstanceValid(_propSprite) && !_isBrokenVisual)
        {
            _propSprite.Modulate = ComputeFallbackSpriteModulate();
        }
    }

    private static bool PropParamChanged(float a, float b) => MathF.Abs(a - b) > 1e-5f;
    private static bool PropParamChanged(Vector2 a, Vector2 b) => a.DistanceSquaredTo(b) > 1e-10f;
    private static bool PropParamChanged(Vector4 a, Vector4 b) =>
        MathF.Abs(a.X - b.X) > 1e-5f ||
        MathF.Abs(a.Y - b.Y) > 1e-5f ||
        MathF.Abs(a.Z - b.Z) > 1e-5f ||
        MathF.Abs(a.W - b.W) > 1e-5f;

    public void ApplyCorridorLighting(in JourneyCorridorLightingState state)
    {
        if (_isBrokenVisual)
            return;

        if (_propLightMat != null && GodotObject.IsInstanceValid(_propLightMat))
        {
            if (_boundLightMode != 0)
            {
                _boundLightMode = 0;
                _hasCorridorLightCache = false;
                _hasTrainLightCache = false;
                _hasSunMoonLightCache = false;
                _propLightMat.SetShaderParameter(ParamLightMode, 0);
            }

            if (state.WindowMask != null && GodotObject.IsInstanceValid(state.WindowMask) &&
                (!GodotObject.IsInstanceValid(_boundWindowMask) || !ReferenceEquals(_boundWindowMask, state.WindowMask)))
            {
                _boundWindowMask = state.WindowMask;
                _propLightMat.SetShaderParameter(ParamWindowMask, state.WindowMask);
            }

            if (state.StainedGlassLight != null && GodotObject.IsInstanceValid(state.StainedGlassLight) &&
                (!GodotObject.IsInstanceValid(_boundStainedGlassLight) || !ReferenceEquals(_boundStainedGlassLight, state.StainedGlassLight)))
            {
                _boundStainedGlassLight = state.StainedGlassLight;
                _propLightMat.SetShaderParameter(ParamStainedGlassLight, state.StainedGlassLight);
            }

            bool init = !_hasCorridorLightCache;
            if (init || PropParamChanged(_lastMoodDay, state.MoodDay)) { _lastMoodDay = state.MoodDay; _propLightMat.SetShaderParameter(ParamMoodDay, state.MoodDay); }
            if (init || PropParamChanged(_lastMoodDusk, state.MoodDusk)) { _lastMoodDusk = state.MoodDusk; _propLightMat.SetShaderParameter(ParamMoodDusk, state.MoodDusk); }
            if (init || PropParamChanged(_lastMoodNight, state.MoodNight)) { _lastMoodNight = state.MoodNight; _propLightMat.SetShaderParameter(ParamMoodNight, state.MoodNight); }
            if (init || PropParamChanged(_lastDawnCoolBias, state.DawnCoolBias)) { _lastDawnCoolBias = state.DawnCoolBias; _propLightMat.SetShaderParameter(ParamDawnCoolBias, state.DawnCoolBias); }
            if (init || PropParamChanged(_lastEclipseProgress, state.EclipseProgress)) { _lastEclipseProgress = state.EclipseProgress; _propLightMat.SetShaderParameter(ParamEclipseProgress, state.EclipseProgress); }
            if (init || PropParamChanged(_lastVanGoghProgress, state.VanGoghProgress)) { _lastVanGoghProgress = state.VanGoghProgress; _propLightMat.SetShaderParameter(ParamVanGoghProgress, state.VanGoghProgress); }
            if (init || PropParamChanged(_lastVanGoghSurge, state.VanGoghSurge)) { _lastVanGoghSurge = state.VanGoghSurge; _propLightMat.SetShaderParameter(ParamVanGoghSurge, state.VanGoghSurge); }
            if (init || PropParamChanged(_lastStainedGlassStrength, state.StainedGlassStrength)) { _lastStainedGlassStrength = state.StainedGlassStrength; _propLightMat.SetShaderParameter(ParamStainedGlassStrength, state.StainedGlassStrength); }
            if (init || PropParamChanged(_lastRefractPulse, state.RefractPulse)) { _lastRefractPulse = state.RefractPulse; _propLightMat.SetShaderParameter(ParamRefractPulse, state.RefractPulse); }
            if (init || PropParamChanged(_lastRayVector, state.RayVector)) { _lastRayVector = state.RayVector; _propLightMat.SetShaderParameter(ParamRayVector, state.RayVector); }
            if (init || PropParamChanged(_lastDynamicRayActive, state.DynamicRayActive)) { _lastDynamicRayActive = state.DynamicRayActive; _propLightMat.SetShaderParameter(ParamDynamicRayActive, state.DynamicRayActive); }
            if (init || PropParamChanged(_lastCycleBeamScale, state.CycleBeamScale)) { _lastCycleBeamScale = state.CycleBeamScale; _propLightMat.SetShaderParameter(ParamCycleBeamScale, state.CycleBeamScale); }
            if (init || PropParamChanged(_lastSconceY, state.SconceY)) { _lastSconceY = state.SconceY; _propLightMat.SetShaderParameter(ParamSconceY, state.SconceY); }
            if (init || PropParamChanged(_lastSconceXsA, state.SconceXsA)) { _lastSconceXsA = state.SconceXsA; _propLightMat.SetShaderParameter(ParamSconceXsA, state.SconceXsA); }
            if (init || PropParamChanged(_lastSconceXsB, state.SconceXsB)) { _lastSconceXsB = state.SconceXsB; _propLightMat.SetShaderParameter(ParamSconceXsB, state.SconceXsB); }
            if (init || PropParamChanged(_lastTimeSec, state.TimeSec)) { _lastTimeSec = state.TimeSec; _propLightMat.SetShaderParameter(ParamTimeSec, state.TimeSec); }
            _hasCorridorLightCache = true;
        }

        if (_shadowMat != null && GodotObject.IsInstanceValid(_shadowMat))
        {
            float exposure = Mathf.Clamp(0.32f + 0.52f * state.CycleBeamScale, 0.24f, 0.92f);
            float cycleScale = Mathf.Clamp(0.40f + 0.65f * state.CycleBeamScale, 0.34f, 1.05f);
            float clampedShadowDirX = Mathf.Clamp(state.ShadowDirX, -1.15f, 1.15f);
            ApplyCastShadowUniforms(state.MoodDay, state.MoodDusk, state.MoodNight, state.VanGoghProgress, exposure, clampedShadowDirX, cycleScale);
        }
    }

    private void ApplyCastShadowUniforms(
        float moodDay,
        float moodDusk,
        float moodNight,
        float vanGoghProgress,
        float exposure,
        float shadowDirX,
        float cycleScale)
    {
        if (_shadowMat == null || !GodotObject.IsInstanceValid(_shadowMat))
            return;

        bool initShadow = !_hasShadowLightCache;
        if (initShadow || PropParamChanged(_lastShadowMoodDay, moodDay)) { _lastShadowMoodDay = moodDay; _shadowMat.SetShaderParameter(ParamMoodDay, moodDay); }
        if (initShadow || PropParamChanged(_lastShadowMoodDusk, moodDusk)) { _lastShadowMoodDusk = moodDusk; _shadowMat.SetShaderParameter(ParamMoodDusk, moodDusk); }
        if (initShadow || PropParamChanged(_lastShadowMoodNight, moodNight)) { _lastShadowMoodNight = moodNight; _shadowMat.SetShaderParameter(ParamMoodNight, moodNight); }
        if (initShadow || PropParamChanged(_lastShadowVanGoghProgress, vanGoghProgress)) { _lastShadowVanGoghProgress = vanGoghProgress; _shadowMat.SetShaderParameter(ParamVanGoghProgress, vanGoghProgress); }
        if (initShadow || PropParamChanged(_lastShadowExposure, exposure)) { _lastShadowExposure = exposure; _shadowMat.SetShaderParameter(ParamBeamExposure, exposure); }
        if (initShadow || PropParamChanged(_lastShadowDirX, shadowDirX)) { _lastShadowDirX = shadowDirX; _shadowMat.SetShaderParameter(ParamShadowDirX, shadowDirX); }
        if (initShadow || PropParamChanged(_lastShadowCycleScale, cycleScale)) { _lastShadowCycleScale = cycleScale; _shadowMat.SetShaderParameter(ParamShadowCycleScale, cycleScale); }
        if (initShadow || PropParamChanged(_lastShadowActorAlpha, _shadowAlpha)) { _lastShadowActorAlpha = _shadowAlpha; _shadowMat.SetShaderParameter(ParamActorAlpha, _shadowAlpha); }
        _hasShadowLightCache = true;
    }

    public void ApplyTrainLighting(in JourneyTrainLightingState state)
    {
        if (_isBrokenVisual)
            return;

        if (_propLightMat != null && GodotObject.IsInstanceValid(_propLightMat))
        {
            if (_boundLightMode != 1)
            {
                _boundLightMode = 1;
                _hasCorridorLightCache = false;
                _hasTrainLightCache = false;
                _hasSunMoonLightCache = false;
                _propLightMat.SetShaderParameter(ParamLightMode, 1);
            }

            if (state.WindowMask != null && GodotObject.IsInstanceValid(state.WindowMask) &&
                (!GodotObject.IsInstanceValid(_boundWindowMask) || !ReferenceEquals(_boundWindowMask, state.WindowMask)))
            {
                _boundWindowMask = state.WindowMask;
                _propLightMat.SetShaderParameter(ParamWindowMask, state.WindowMask);
            }

            if (state.ForestCanopyTex != null && GodotObject.IsInstanceValid(state.ForestCanopyTex) &&
                (!GodotObject.IsInstanceValid(_boundForestCanopyTex) || !ReferenceEquals(_boundForestCanopyTex, state.ForestCanopyTex)))
            {
                _boundForestCanopyTex = state.ForestCanopyTex;
                _propLightMat.SetShaderParameter(ParamForestCanopyTex, state.ForestCanopyTex);
            }

            if (state.StoneArchTex != null && GodotObject.IsInstanceValid(state.StoneArchTex) &&
                (!GodotObject.IsInstanceValid(_boundStoneArchTex) || !ReferenceEquals(_boundStoneArchTex, state.StoneArchTex)))
            {
                _boundStoneArchTex = state.StoneArchTex;
                _propLightMat.SetShaderParameter(ParamStoneArchTex, state.StoneArchTex);
            }

            bool init = !_hasTrainLightCache;
            float ruinedVista = state.IsRuined ? 1.0f : 0.0f;
            if (init || PropParamChanged(_lastTimeSec, state.TimeSec)) { _lastTimeSec = state.TimeSec; _propLightMat.SetShaderParameter(ParamTimeSec, state.TimeSec); }
            if (init || PropParamChanged(_lastTravelOffset, state.TravelOffset)) { _lastTravelOffset = state.TravelOffset; _propLightMat.SetShaderParameter(ParamTravelOffset, state.TravelOffset); }
            if (init || PropParamChanged(_lastTrainMotionDirection, state.MotionDirection)) { _lastTrainMotionDirection = state.MotionDirection; _propLightMat.SetShaderParameter(ParamMotionDirection, state.MotionDirection); }
            if (init || PropParamChanged(_lastTrainPoleSpacing, state.PoleSpacing)) { _lastTrainPoleSpacing = state.PoleSpacing; _propLightMat.SetShaderParameter(ParamPoleSpacing, state.PoleSpacing); }
            if (init || PropParamChanged(_lastTrainHorizonY, state.HorizonY)) { _lastTrainHorizonY = state.HorizonY; _propLightMat.SetShaderParameter(ParamHorizonY, state.HorizonY); }
            if (init || PropParamChanged(_lastTrainFloorLightSlopeX, state.FloorLightSlopeX)) { _lastTrainFloorLightSlopeX = state.FloorLightSlopeX; _propLightMat.SetShaderParameter(ParamFloorLightSlopeX, state.FloorLightSlopeX); }
            if (init || PropParamChanged(_lastTrainRuinedVista, ruinedVista)) { _lastTrainRuinedVista = ruinedVista; _propLightMat.SetShaderParameter(ParamRuinedVista, ruinedVista); }
            if (init || PropParamChanged(_lastTrainForestTheme, state.ForestTheme)) { _lastTrainForestTheme = state.ForestTheme; _propLightMat.SetShaderParameter(ParamForestTheme, state.ForestTheme); }
            if (init || PropParamChanged(_lastTrainEmeraldForestTheme, state.EmeraldForestTheme)) { _lastTrainEmeraldForestTheme = state.EmeraldForestTheme; _propLightMat.SetShaderParameter(ParamEmeraldForestTheme, state.EmeraldForestTheme); }
            if (init || PropParamChanged(_lastSconceY, state.SconceY)) { _lastSconceY = state.SconceY; _propLightMat.SetShaderParameter(ParamSconceY, state.SconceY); }
            if (init || PropParamChanged(_lastTrainSconceGlowStrength, state.SconceGlowStrength)) { _lastTrainSconceGlowStrength = state.SconceGlowStrength; _propLightMat.SetShaderParameter(ParamSconceGlowStrength, state.SconceGlowStrength); }
            if (init || PropParamChanged(_lastSconceXsA, state.SconceXsA)) { _lastSconceXsA = state.SconceXsA; _propLightMat.SetShaderParameter(ParamSconceXsA, state.SconceXsA); }
            if (init || PropParamChanged(_lastSconceXsB, state.SconceXsB)) { _lastSconceXsB = state.SconceXsB; _propLightMat.SetShaderParameter(ParamSconceXsB, state.SconceXsB); }
            _hasTrainLightCache = true;
        }

        if (_shadowMat != null && GodotObject.IsInstanceValid(_shadowMat))
        {
            float propCuvX = (Position.X + RoomPlateWidth * 0.5f) / RoomPlateWidth;
            float poleSweep = 1.0f;
            if (state.PoleSpacing > 0.08f)
            {
                float proj = propCuvX + state.TravelOffset * state.MotionDirection * 0.85f;
                float cell = proj / state.PoleSpacing;
                float frac = cell - MathF.Floor(cell);
                float dist = MathF.Abs(frac - 0.5f) * state.PoleSpacing;
                poleSweep = 1.0f - MathF.Exp(-(dist * dist) / 0.0020f) * 0.28f;
            }

            ApplyCastShadowUniforms(1.0f, 0.0f, 0.0f, 0.0f, (state.IsRuined ? 0.78f : 0.62f) * poleSweep, 0.42f, 0.90f);
        }
    }

    public void ApplySunAndMoonLighting(in JourneySunAndMoonLightingState state)
    {
        if (_isBrokenVisual)
            return;

        if (_propLightMat != null && GodotObject.IsInstanceValid(_propLightMat))
        {
            if (_boundLightMode != 2)
            {
                _boundLightMode = 2;
                _hasCorridorLightCache = false;
                _hasTrainLightCache = false;
                _hasSunMoonLightCache = false;
                _propLightMat.SetShaderParameter(ParamLightMode, 2);
            }

            if (state.WindowMask != null && GodotObject.IsInstanceValid(state.WindowMask) &&
                (!GodotObject.IsInstanceValid(_boundWindowMask) || !ReferenceEquals(_boundWindowMask, state.WindowMask)))
            {
                _boundWindowMask = state.WindowMask;
                _propLightMat.SetShaderParameter(ParamWindowMask, state.WindowMask);
            }

            bool init = !_hasSunMoonLightCache;
            Vector4 sconceXsA = new(state.SconceX, -1.0f, -1.0f, -1.0f);
            Vector4 sconceXsB = new(-1.0f, -1.0f, -1.0f, -1.0f);
            if (init || PropParamChanged(_lastSmMotionDirection, state.MotionDirection)) { _lastSmMotionDirection = state.MotionDirection; _propLightMat.SetShaderParameter(ParamMotionDirection, state.MotionDirection); }
            if (init || PropParamChanged(_lastSmPoleSpacing, state.PoleSpacing)) { _lastSmPoleSpacing = state.PoleSpacing; _propLightMat.SetShaderParameter(ParamPoleSpacing, state.PoleSpacing); }
            if (init || PropParamChanged(_lastSconceY, state.SconceY)) { _lastSconceY = state.SconceY; _propLightMat.SetShaderParameter(ParamSconceY, state.SconceY); }
            if (init || PropParamChanged(_lastSmSconceGlowStrength, state.SconceGlowStrength)) { _lastSmSconceGlowStrength = state.SconceGlowStrength; _propLightMat.SetShaderParameter(ParamSconceGlowStrength, state.SconceGlowStrength); }
            if (init || PropParamChanged(_lastSconceXsA, sconceXsA)) { _lastSconceXsA = sconceXsA; _propLightMat.SetShaderParameter(ParamSconceXsA, sconceXsA); }
            if (init || PropParamChanged(_lastSconceXsB, sconceXsB)) { _lastSconceXsB = sconceXsB; _propLightMat.SetShaderParameter(ParamSconceXsB, sconceXsB); }
            if (init || PropParamChanged(_lastTimeSec, state.TimeSec)) { _lastTimeSec = state.TimeSec; _propLightMat.SetShaderParameter(ParamTimeSec, state.TimeSec); }
            if (init || PropParamChanged(_lastTravelOffset, state.TravelOffset)) { _lastTravelOffset = state.TravelOffset; _propLightMat.SetShaderParameter(ParamTravelOffset, state.TravelOffset); }
            if (init || PropParamChanged(_lastSmMoonRiseProgress, state.MoonRiseProgress)) { _lastSmMoonRiseProgress = state.MoonRiseProgress; _propLightMat.SetShaderParameter(ParamMoonRiseProgress, state.MoonRiseProgress); }
            if (init || PropParamChanged(_lastSmMoonLuminance, state.MoonLuminance)) { _lastSmMoonLuminance = state.MoonLuminance; _propLightMat.SetShaderParameter(ParamMoonLuminance, state.MoonLuminance); }
            if (init || PropParamChanged(_lastSmBloodMoonMix, state.BloodMoonMix)) { _lastSmBloodMoonMix = state.BloodMoonMix; _propLightMat.SetShaderParameter(ParamBloodMoonMix, state.BloodMoonMix); }
            if (init || PropParamChanged(_lastSmFrostChillMix, state.FrostChillMix)) { _lastSmFrostChillMix = state.FrostChillMix; _propLightMat.SetShaderParameter(ParamFrostChillMix, state.FrostChillMix); }
            if (init || PropParamChanged(_lastSmDeckWetness, state.DeckWetness)) { _lastSmDeckWetness = state.DeckWetness; _propLightMat.SetShaderParameter(ParamDeckWetness, state.DeckWetness); }
            if (init || PropParamChanged(_lastSmStrikePulse, state.StrikePulse)) { _lastSmStrikePulse = state.StrikePulse; _propLightMat.SetShaderParameter(ParamStrikePulse, state.StrikePulse); }
            if (init || PropParamChanged(_lastSmDawnProgress, state.DawnProgress)) { _lastSmDawnProgress = state.DawnProgress; _propLightMat.SetShaderParameter(ParamDawnProgress, state.DawnProgress); }
            if (init || PropParamChanged(_lastSmSunDaylightMix, state.SunDaylightMix)) { _lastSmSunDaylightMix = state.SunDaylightMix; _propLightMat.SetShaderParameter(ParamSunDaylightMix, state.SunDaylightMix); }
            if (init || PropParamChanged(_lastSmSunRiseProgress, state.SunRiseProgress)) { _lastSmSunRiseProgress = state.SunRiseProgress; _propLightMat.SetShaderParameter(ParamSunRiseProgress, state.SunRiseProgress); }
            if (init || PropParamChanged(_lastSmSunLuminance, state.SunLuminance)) { _lastSmSunLuminance = state.SunLuminance; _propLightMat.SetShaderParameter(ParamSunLuminance, state.SunLuminance); }
            if (init || PropParamChanged(_lastSmZenithBlazeMix, state.ZenithBlazeMix)) { _lastSmZenithBlazeMix = state.ZenithBlazeMix; _propLightMat.SetShaderParameter(ParamZenithBlazeMix, state.ZenithBlazeMix); }
            if (init || PropParamChanged(_lastSmSolarScorchMix, state.SolarScorchMix)) { _lastSmSolarScorchMix = state.SolarScorchMix; _propLightMat.SetShaderParameter(ParamSolarScorchMix, state.SolarScorchMix); }
            if (init || PropParamChanged(_lastSmDeckHeat, state.DeckHeat)) { _lastSmDeckHeat = state.DeckHeat; _propLightMat.SetShaderParameter(ParamDeckHeat, state.DeckHeat); }
            if (init || PropParamChanged(_lastSmEclipseMix, state.EclipseMix)) { _lastSmEclipseMix = state.EclipseMix; _propLightMat.SetShaderParameter(ParamEclipseMix, state.EclipseMix); }
            if (init || PropParamChanged(_lastSmEclipseCoronaBoost, state.EclipseCoronaBoost)) { _lastSmEclipseCoronaBoost = state.EclipseCoronaBoost; _propLightMat.SetShaderParameter(ParamEclipseCoronaBoost, state.EclipseCoronaBoost); }
            _hasSunMoonLightCache = true;
        }

        if (_shadowMat != null && GodotObject.IsInstanceValid(_shadowMat))
        {
            // Radial directional cast shadow fanning away from the colossal central Moon/Sun/Eclipse orb!
            float radialDirX = Mathf.Clamp(Position.X / 820.0f, -0.85f, 0.85f);
            float activeRise = MathF.Max(state.MoonRiseProgress, MathF.Max(state.SunRiseProgress, state.DawnProgress * 0.65f));
            float ecl = Mathf.Clamp(state.EclipseMix, 0.0f, 1.0f);
            float cboost = Mathf.Clamp(state.EclipseCoronaBoost, 0.0f, 1.0f);
            float wd = Mathf.Clamp(state.SunDaylightMix, 0.0f, 1.0f) * (1.0f - ecl);
            float wk = Mathf.Clamp(MathF.Max(MathF.Max(state.DawnProgress * (1.0f - state.SunDaylightMix * 0.65f), state.BloodMoonMix * 0.85f) * (1.0f - ecl), ecl * 0.28f), 0.0f, 1.0f);
            float wn = Mathf.Clamp(MathF.Max(1.0f - wd * 0.90f - wk * 0.65f, ecl * 0.92f), 0.08f, 1.0f);
            float exposure = Mathf.Clamp(0.36f + 0.52f * activeRise + ecl * (0.12f + 0.22f * cboost), 0.28f, 0.96f);
            float cycleScale = Mathf.Clamp(0.48f + 0.52f * activeRise + ecl * (0.08f + 0.14f * cboost), 0.42f, 1.08f);

            ApplyCastShadowUniforms(wd, wk, wn, 0.0f, exposure, radialDirX, cycleScale);
        }
    }

    /// <summary>
    /// Reveals or hides the deep-blue vanilla HP bar strictly in response to the player's
    /// single-target Attack targeting indicator.
    /// </summary>
    public void SetTargetedByIndicator(bool targeted)
    {
        if (_isBrokenVisual)
            targeted = false;

        if (_isTargeted == targeted)
            return;

        _isTargeted = targeted;
        if (_propLightMat != null && GodotObject.IsInstanceValid(_propLightMat))
        {
            _propLightMat.SetShaderParameter(ParamTargetHighlight, targeted ? 1.0f : 0.0f);
        }
        else if (_propSprite != null && GodotObject.IsInstanceValid(_propSprite))
        {
            _propSprite.Modulate = ComputeFallbackSpriteModulate();
        }

        if (_stateDisplay == null || !GodotObject.IsInstanceValid(_stateDisplay))
            return;

        if (targeted)
        {
            ShowHealthBar(withNameplate: true);
        }
        else
        {
            _stateDisplay.HideNameplate();
            if (_postHitRevealTimer <= 0f)
                HideHealthBarImmediate();
        }
    }

    /// <summary>
    /// Forces the deep-blue HP bar visible for visual preview/inspection probes.
    /// </summary>
    public void ForcePreviewHealthBarVisible(bool visible, bool showNameplate = true)
    {
        if (_stateDisplay == null || !GodotObject.IsInstanceValid(_stateDisplay))
            return;

        if (visible)
        {
            _stateDisplay.Visible = true;
            _stateDisplay.Modulate = Colors.White;
            if (showNameplate)
                _stateDisplay.ShowNameplate();
            else
                _stateDisplay.HideNameplate();
        }
        else
        {
            _stateDisplay.HideNameplate();
            HideHealthBarImmediate();
        }
    }

    public void OnPropDamaged(int unblockedDamage)
    {
        if (_isBrokenVisual || !GodotObject.IsInstanceValid(this))
            return;

        _postHitRevealTimer = PostHitBarRevealSeconds;
        ShowHealthBar(withNameplate: _isTargeted);
        PlayHitRecoilAndFlash(unblockedDamage);
        SpawnHitDebrisChips(Math.Clamp(4 + unblockedDamage / 5, 4, 8));
        UpdateProcessState();
    }

    public void OnPropBroken(ThingsFloorPickupInstance? spawnedPickup)
    {
        if (_isBrokenVisual || !GodotObject.IsInstanceValid(this))
            return;

        _isBrokenVisual = true;
        _isTargeted = false;
        _postHitRevealTimer = 0f;

        DisableProxyInteractionImmediate();
        HideHealthBarImmediate();

        PlayShatterAnimation();
        UpdateProcessState();

        if (spawnedPickup != null && _ownerLayer != null && GodotObject.IsInstanceValid(_ownerLayer))
        {
            if (_spec?.IsWallMounted == true)
            {
                float targetFloorY = _spec.Family == JourneyPropSceneFamily.Corridor ? -36f : -8f;
                Vector2 floorLanding = new(Position.X, MathF.Max(Position.Y + 8f, targetFloorY));
                float dropHeight = MathF.Max(90f, (floorLanding.Y - Position.Y) + _renderedSize.Y * 0.45f);
                _ownerLayer.SpawnFloorPickupAt(spawnedPickup, floorLanding, dropHeight);
            }
            else
            {
                _ownerLayer.SpawnFloorPickupAt(spawnedPickup, Position, _renderedSize.Y * 0.45f);
            }
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Clamp(delta, 0.0, 0.08);

        if (_postHitRevealTimer > 0f && !_isBrokenVisual)
        {
            _postHitRevealTimer -= dt;
            if (_postHitRevealTimer <= 0f && !_isTargeted)
            {
                FadeOutHealthBar(0.22f);
            }
        }

        if (_activeDebris.Count > 0)
        {
            for (int i = _activeDebris.Count - 1; i >= 0; i--)
            {
                DebrisPiece piece = _activeDebris[i];
                if (!GodotObject.IsInstanceValid(piece.Node))
                {
                    _activeDebris.RemoveAt(i);
                    continue;
                }

                piece.Elapsed += dt;
                if (piece.Elapsed >= piece.Lifetime)
                {
                    piece.Node.QueueFreeSafely();
                    _activeDebris.RemoveAt(i);
                    continue;
                }

                piece.Velocity = new Vector2(piece.Velocity.X * MathF.Pow(0.28f, dt), piece.Velocity.Y + piece.Gravity * dt);
                Vector2 nextPos = piece.Node.Position + piece.Velocity * dt;
                if (nextPos.Y > piece.FloorY)
                {
                    nextPos.Y = piece.FloorY;
                    if (piece.Bounces < 2 && MathF.Abs(piece.Velocity.Y) > 65f)
                    {
                        piece.Velocity = new Vector2(piece.Velocity.X * 0.62f, -piece.Velocity.Y * 0.36f);
                        piece.AngularVelocity *= 0.55f;
                        piece.Bounces++;
                    }
                    else
                    {
                        piece.Velocity = new Vector2(piece.Velocity.X * 0.45f, 0f);
                        piece.AngularVelocity *= 0.35f;
                    }
                }

                piece.Node.Position = nextPos;
                piece.Node.Rotation += piece.AngularVelocity * dt;

                float t = piece.Elapsed / piece.Lifetime;
                float alpha = t < 0.52f ? 1f : Mathf.Clamp(1f - (t - 0.52f) / 0.48f, 0f, 1f);
                Color mod = piece.Node.Modulate;
                mod.A = alpha;
                piece.Node.Modulate = mod;
            }
        }

        UpdateProcessState();
    }

    public override void _ExitTree()
    {
        if (_subscribedPerfProfile)
        {
            _subscribedPerfProfile = false;
            ThingsPerfProfile.Changed -= OnPerfProfileChanged;
        }
        _recoilTween?.Kill();
        _flashTween?.Kill();
        _barFadeTween?.Kill();
        for (int i = 0; i < _activeDebris.Count; i++)
        {
            if (GodotObject.IsInstanceValid(_activeDebris[i].Node))
                _activeDebris[i].Node.QueueFreeSafely();
        }
        _activeDebris.Clear();
    }

    private void BuildVisualChildren(float renderedW, float renderedH, float texH)
    {
        if (_spec?.IsWallMounted == true)
        {
            // Wall-mounted frames & tapestries cast a crisp silhouette contact drop-shadow directly onto the masonry/wood behind them!
            _wallDropShadow = new Sprite2D
            {
                Name = "WallDropShadow",
                Texture = _loadedTexture,
                Centered = true,
                Offset = new Vector2(0f, -texH * 0.5f),
                Position = new Vector2(6f, 8f),
                Scale = _baseSpriteScale * 1.015f,
                Modulate = new Color(0.03f, 0.03f, 0.05f, 0.46f),
            };
            AddChild(_wallDropShadow);
        }
        else
        {
            if (_sharedActorShadowShader == null || !GodotObject.IsInstanceValid(_sharedActorShadowShader))
            {
                Shader? loadedShadowShader = ResourceLoader.Exists(ActorShadowShaderPath)
                    ? ResourceLoader.Load<Shader>(ActorShadowShaderPath, null, ResourceLoader.CacheMode.Reuse)
                    : null;
                if (loadedShadowShader != null && !GodotObject.IsInstanceValid(loadedShadowShader))
                    loadedShadowShader = ResourceLoader.Load<Shader>(ActorShadowShaderPath, null, ResourceLoader.CacheMode.Ignore);
                _sharedActorShadowShader = loadedShadowShader != null && GodotObject.IsInstanceValid(loadedShadowShader)
                    ? loadedShadowShader
                    : null;
            }
            if (_sharedActorShadowShader != null && GodotObject.IsInstanceValid(_sharedActorShadowShader))
            {
                float shadowW = MathF.Max(148f, renderedW * (_spec?.ShadowWidthRatio ?? 0.9f) * 2.35f);
                float shadowH = Math.Clamp(renderedW * 0.62f, 76f, 152f);
                _shadowMat = new ShaderMaterial { Shader = _sharedActorShadowShader };
                _hasShadowLightCache = false;
            _shadowMat.SetShaderParameter(ParamMoodDay, 1.0f);
                _shadowMat.SetShaderParameter(ParamMoodDusk, 0.0f);
                _shadowMat.SetShaderParameter(ParamMoodNight, 0.0f);
                _shadowMat.SetShaderParameter(ParamVanGoghProgress, 0.0f);
                _shadowMat.SetShaderParameter(ParamBeamExposure, 0.65f);
                _shadowMat.SetShaderParameter(ParamShadowDirX, 0.50f);
                _shadowMat.SetShaderParameter(ParamShadowCycleScale, 0.92f);
                _shadowMat.SetShaderParameter(ParamActorAlpha, _shadowAlpha);

                _shadowRect = new ColorRect
                {
                    Name = "DirectionalCastShadow",
                    Material = _shadowMat,
                    MouseFilter = MouseFilterEnum.Ignore,
                    Position = new Vector2(-shadowW * 0.5f, -shadowH * 0.44f + 2f),
                    Size = new Vector2(shadowW, shadowH),
                    Color = Colors.White,
                };
                AddChild(_shadowRect);
            }
            else
            {
                _fallbackShadowSprite = new Sprite2D
                {
                    Name = "ContactShadow",
                    Texture = GetOrCreateFallbackShadowTexture(),
                    Position = new Vector2(0f, -2f),
                    Scale = new Vector2(
                        MathF.Max(0.45f, renderedW * (_spec?.ShadowWidthRatio ?? 0.9f) / 64f),
                        Math.Clamp(renderedW * 0.22f, 20f, 46f) / 32f),
                    Modulate = new Color(1f, 1f, 1f, 0.86f),
                };
                AddChild(_fallbackShadowSprite);
            }
        }

        Shader? activePropShader = null;
        if (ThingsPerfProfile.IsLowPerfEnabled && ResourceLoader.Exists(PropLightingLowPerfShaderPath))
        {
            if (_sharedPropLightLowPerfShader == null || !GodotObject.IsInstanceValid(_sharedPropLightLowPerfShader))
                _sharedPropLightLowPerfShader = ResourceLoader.Load<Shader>(PropLightingLowPerfShaderPath, null, ResourceLoader.CacheMode.Reuse);
            activePropShader = _sharedPropLightLowPerfShader;
        }
        if (activePropShader == null || !GodotObject.IsInstanceValid(activePropShader))
        {
            if (_sharedPropLightShader == null || !GodotObject.IsInstanceValid(_sharedPropLightShader))
                _sharedPropLightShader = ResourceLoader.Load<Shader>(PropLightingShaderPath, null, ResourceLoader.CacheMode.Reuse);
            activePropShader = _sharedPropLightShader;
        }

        if (activePropShader != null && GodotObject.IsInstanceValid(activePropShader))
        {
            float uMin = (Position.X - renderedW * 0.5f + RoomPlateWidth * 0.5f) / RoomPlateWidth;
            float vMin = (Position.Y - renderedH + RoomPlateHeight * 0.5f) / RoomPlateHeight;
            float uW = renderedW / RoomPlateWidth;
            float vH = renderedH / RoomPlateHeight;
            Color flash = _spec?.FlashTint ?? new Color(1.0f, 0.95f, 0.85f);

            _propLightMat = new ShaderMaterial { Shader = activePropShader };
            _propLightMat.SetShaderParameter(ParamPropUvRect, new Vector4(uMin, vMin, uW, vH));
            _propLightMat.SetShaderParameter(ParamFlipX, _flipX ? 1.0f : 0.0f);
            _propLightMat.SetShaderParameter(ParamHitFlash, 0.0f);
            _propLightMat.SetShaderParameter(ParamHitFlashColor, new Vector3(flash.R, flash.G, flash.B));
            _propLightMat.SetShaderParameter(ParamTargetHighlight, 0.0f);

            if (!_subscribedPerfProfile)
            {
                _subscribedPerfProfile = true;
                ThingsPerfProfile.Changed += OnPerfProfileChanged;
            }
        }

        _propSprite = new Sprite2D
        {
            Name = "PropSprite",
            Texture = _loadedTexture,
            Centered = true,
            Offset = new Vector2(0f, -texH * 0.5f),
            Position = Vector2.Zero,
            Scale = _baseSpriteScale,
            Modulate = _propLightMat != null ? Colors.White : _ambientTint,
            Material = _propLightMat,
        };
        AddChild(_propSprite);
    }

    private void OnPerfProfileChanged()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        if (ThingsPerfProfile.SyncMaterialShaderVariant(_propLightMat, PropLightingShaderPath, PropLightingLowPerfShaderPath))
        {
            _boundLightMode = -1;
            _hasCorridorLightCache = false;
            _hasTrainLightCache = false;
            _hasSunMoonLightCache = false;
            _hasShadowLightCache = false;
            _boundWindowMask = null;
            _boundStainedGlassLight = null;
            _boundForestCanopyTex = null;
            _boundStoneArchTex = null;
        }
    }

    private void MountDetachedCreatureProxy(ThingsPropInstance propInstance, float renderedW, float renderedH)
    {
        NCreature? creatureNode = NCreature.Create(propInstance.ShadowCreature);
        if (creatureNode == null)
            return;

        _creatureProxy = creatureNode;
        creatureNode.Name = $"PropProxy_{propInstance.ReservedCombatId}";
        creatureNode.Position = Vector2.Zero;
        creatureNode.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(creatureNode);

        ConfigureDetachedCreatureLayout(creatureNode, renderedW, renderedH);
        ThingsJourneyPropRegistry.BindPropVisual(propInstance, this, creatureNode);

        Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(this) && GodotObject.IsInstanceValid(creatureNode))
                ConfigureDetachedCreatureLayout(creatureNode, renderedW, renderedH);
        }).CallDeferred();
    }

    private void ConfigureDetachedCreatureLayout(NCreature creatureNode, float renderedW, float renderedH)
    {
        float hitboxW = MathF.Max(MinHealthBarWidthPx, renderedW * 0.92f);
        float hitboxH = MathF.Max(88f, renderedH * 0.94f);
        float halfW = hitboxW * 0.5f;

        if (creatureNode.Visuals != null && GodotObject.IsInstanceValid(creatureNode.Visuals))
        {
            Control bounds = creatureNode.Visuals.Bounds;
            if (bounds != null && GodotObject.IsInstanceValid(bounds))
            {
                bounds.OffsetLeft = -halfW;
                bounds.OffsetRight = halfW;
                bounds.OffsetTop = -hitboxH;
                bounds.OffsetBottom = 0f;
                bounds.Position = new Vector2(-halfW, -hitboxH);
                bounds.Size = new Vector2(hitboxW, hitboxH);
            }

            if (creatureNode.Visuals.VfxSpawnPosition != null && GodotObject.IsInstanceValid(creatureNode.Visuals.VfxSpawnPosition))
                creatureNode.Visuals.VfxSpawnPosition.Position = new Vector2(0f, -renderedH * 0.52f);

            if (creatureNode.Visuals.IntentPosition != null && GodotObject.IsInstanceValid(creatureNode.Visuals.IntentPosition))
                creatureNode.Visuals.IntentPosition.Position = new Vector2(0f, -renderedH - 18f);

            NCreatureUpdateBoundsMethod?.Invoke(creatureNode, [creatureNode.Visuals]);
        }

        if (creatureNode.IntentContainer != null && GodotObject.IsInstanceValid(creatureNode.IntentContainer))
            creatureNode.IntentContainer.Visible = false;

        _stateDisplay = creatureNode.GetNodeOrNull<NCreatureStateDisplay>("%HealthBar");
        if (_stateDisplay != null && GodotObject.IsInstanceValid(_stateDisplay))
        {
            _stateDisplay.ZAsRelative = false;
            _stateDisplay.ZIndex = HealthBarWorldZIndex;
#if STS2_V113_1
            _stateDisplay.Reposition(new Vector2(0f, 6f));
#else
            _stateDisplay.Position = new Vector2(0f, 6f);
            StateDisplayOriginalPosField?.SetValue(_stateDisplay, new Vector2(0f, 6f));
#endif

            if (StateDisplayHpBarHitboxField?.GetValue(_stateDisplay) is Control hpHitbox &&
                GodotObject.IsInstanceValid(hpHitbox))
            {
                hpHitbox.MouseFilter = MouseFilterEnum.Ignore;
            }

            if (!_isTargeted && _postHitRevealTimer <= 0f)
                HideHealthBarImmediate();
        }
    }

    private void ShowHealthBar(bool withNameplate)
    {
        if (_stateDisplay == null || !GodotObject.IsInstanceValid(_stateDisplay))
            return;

        _barFadeTween?.Kill();
        _stateDisplay.Visible = true;
        _stateDisplay.ZAsRelative = false;
        _stateDisplay.ZIndex = HealthBarWorldZIndex;

        Color cur = _stateDisplay.Modulate;
        if (cur.A < 0.95f)
        {
            _stateDisplay.Modulate = new Color(1f, 1f, 1f, MathF.Max(cur.A, 0.25f));
            _barFadeTween = CreateTween();
            _barFadeTween.TweenProperty(_stateDisplay, "modulate:a", 1f, 0.09)
                .SetEase(Tween.EaseType.Out)
                .SetTrans(Tween.TransitionType.Quad);
        }
        else
        {
            _stateDisplay.Modulate = Colors.White;
        }

        if (withNameplate)
            _stateDisplay.ShowNameplate();
    }

    private void FadeOutHealthBar(float duration)
    {
        if (_stateDisplay == null || !GodotObject.IsInstanceValid(_stateDisplay))
            return;

        _barFadeTween?.Kill();
        _barFadeTween = CreateTween();
        _barFadeTween.TweenProperty(_stateDisplay, "modulate:a", 0f, duration)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Sine);
        _barFadeTween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(_stateDisplay) && !_isTargeted && _postHitRevealTimer <= 0f)
                _stateDisplay.Visible = false;
        }));
    }

    private void HideHealthBarImmediate()
    {
        _barFadeTween?.Kill();
        if (_stateDisplay == null || !GodotObject.IsInstanceValid(_stateDisplay))
            return;

        _stateDisplay.HideImmediately();
        _stateDisplay.Visible = false;
    }

    private void DisableProxyInteractionImmediate()
    {
        if (_creatureProxy == null || !GodotObject.IsInstanceValid(_creatureProxy))
            return;

        _creatureProxy.HideHoverTips();
        _creatureProxy.HideSingleSelectReticle();
        _creatureProxy.HideMultiselectReticle();
        if (_creatureProxy.Hitbox != null && GodotObject.IsInstanceValid(_creatureProxy.Hitbox))
        {
            _creatureProxy.Hitbox.MouseFilter = MouseFilterEnum.Ignore;
            _creatureProxy.Hitbox.FocusMode = FocusModeEnum.None;
            _creatureProxy.Hitbox.Visible = false;
        }
    }

    private void PlayHitRecoilAndFlash(int unblockedDamage)
    {
        if (_propSprite == null || !GodotObject.IsInstanceValid(_propSprite))
            return;

        float intensity = Mathf.Clamp(0.65f + unblockedDamage * 0.045f, 0.7f, 1.45f);
        float sign = _flipX ? -1f : 1f;
        float kickX = 9f * intensity * (Rng.Chaotic.NextBool() ? 1f : -1f);

        _recoilTween?.Kill();
        _recoilTween = CreateTween();
        _recoilTween.SetParallel(true);
        _recoilTween.TweenProperty(_propSprite, "scale", new Vector2(_baseSpriteScale.X * 1.07f, _baseSpriteScale.Y * 0.91f), 0.05)
            .SetEase(Tween.EaseType.Out);
        _recoilTween.TweenProperty(_propSprite, "position:x", kickX, 0.05)
            .SetEase(Tween.EaseType.Out);
        _recoilTween.TweenProperty(_propSprite, "rotation_degrees", 3.6f * intensity * sign, 0.05);

        _recoilTween.Chain().SetParallel(true);
        _recoilTween.TweenProperty(_propSprite, "scale", new Vector2(_baseSpriteScale.X * 0.97f, _baseSpriteScale.Y * 1.03f), 0.08)
            .SetEase(Tween.EaseType.Out);
        _recoilTween.TweenProperty(_propSprite, "position:x", -kickX * 0.35f, 0.08);
        _recoilTween.TweenProperty(_propSprite, "rotation_degrees", -1.4f * sign, 0.08);

        _recoilTween.Chain().SetParallel(true);
        _recoilTween.TweenProperty(_propSprite, "scale", _baseSpriteScale, 0.11)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Back);
        _recoilTween.TweenProperty(_propSprite, "position:x", 0f, 0.11);
        _recoilTween.TweenProperty(_propSprite, "rotation_degrees", 0f, 0.11);

        _flashTween?.Kill();
        if (_propLightMat != null && GodotObject.IsInstanceValid(_propLightMat))
        {
            _propLightMat.SetShaderParameter(ParamHitFlash, 1.0f);
            _flashTween = CreateTween();
            _flashTween.TweenProperty(_propLightMat, "shader_parameter/hit_flash", 0.0f, 0.18)
                .SetEase(Tween.EaseType.Out);
        }
        else
        {
            Color flashColor = _spec?.FlashTint ?? Colors.White;
            _propSprite.Modulate = new Color(
                Mathf.Min(1.9f, flashColor.R * 1.55f),
                Mathf.Min(1.9f, flashColor.G * 1.55f),
                Mathf.Min(1.9f, flashColor.B * 1.55f),
                1f);
            _flashTween = CreateTween();
            _flashTween.TweenProperty(_propSprite, "modulate", ComputeFallbackSpriteModulate(), 0.18)
                .SetEase(Tween.EaseType.Out);
        }
    }

    private void SpawnHitDebrisChips(int count)
    {
        Color primary = (_spec?.DebrisPrimaryColor ?? new Color(0.65f, 0.58f, 0.48f)) * _ambientTint;
        Color secondary = (_spec?.DebrisSecondaryColor ?? new Color(0.85f, 0.78f, 0.62f)) * _ambientTint;
        primary.A = 1.0f;
        secondary.A = 1.0f;

        float baseFloorOffset = _spec?.IsWallMounted == true
            ? MathF.Max(18f, (_spec.Family == JourneyPropSceneFamily.Corridor ? -42f : -12f) - Position.Y)
            : 0f;

        for (int i = 0; i < count; i++)
        {
            float sz = Rng.Chaotic.NextFloat(5.5f, 11.5f);
            var chip = new Polygon2D
            {
                Color = (i % 3 == 0) ? secondary : primary,
                Polygon =
                [
                    new Vector2(-sz * 0.6f, -sz * 0.4f),
                    new Vector2(sz * 0.7f, -sz * 0.2f),
                    new Vector2(sz * 0.25f, sz * 0.6f),
                    new Vector2(-sz * 0.5f, sz * 0.35f),
                ],
                Position = new Vector2(
                    Rng.Chaotic.NextFloat(-_renderedSize.X * 0.26f, _renderedSize.X * 0.26f),
                    Rng.Chaotic.NextFloat(-_renderedSize.Y * 0.78f, -_renderedSize.Y * 0.24f)),
                Rotation = Rng.Chaotic.NextFloat(0f, MathF.Tau),
            };
            AddChild(chip);

            _activeDebris.Add(new DebrisPiece
            {
                Node = chip,
                Velocity = new Vector2(
                    Rng.Chaotic.NextFloat(-170f, 170f),
                    Rng.Chaotic.NextFloat(-240f, -95f)),
                AngularVelocity = Rng.Chaotic.NextFloat(-11f, 11f),
                Gravity = 680f,
                FloorY = baseFloorOffset + Rng.Chaotic.NextFloat(-6f, 10f),
                Lifetime = Rng.Chaotic.NextFloat(0.42f, 0.65f),
            });
        }
    }

    private void PlayShatterAnimation()
    {
        if (_propSprite != null && GodotObject.IsInstanceValid(_propSprite))
            _propSprite.Visible = false;

        if (_wallDropShadow != null && GodotObject.IsInstanceValid(_wallDropShadow))
        {
            Tween shadowTween = CreateTween();
            shadowTween.TweenProperty(_wallDropShadow, "modulate:a", 0f, 0.22)
                .SetEase(Tween.EaseType.Out);
        }
        else if (_shadowMat != null && GodotObject.IsInstanceValid(_shadowMat))
        {
            _shadowAlpha = 0f;
            _hasShadowLightCache = false;
            Tween shadowTween = CreateTween();
            shadowTween.TweenProperty(_shadowMat, "shader_parameter/actor_alpha", 0.0f, 0.28)
                .SetEase(Tween.EaseType.Out);
        }
        else if (_fallbackShadowSprite != null && GodotObject.IsInstanceValid(_fallbackShadowSprite))
        {
            Tween shadowTween = CreateTween();
            shadowTween.TweenProperty(_fallbackShadowSprite, "modulate:a", 0f, 0.28)
                .SetEase(Tween.EaseType.Out);
        }

        // Brief bright radial burst at shatter center
        Texture2D? lightTex = ResourceLoader.Load<Texture2D>("res://images/vfx/light.png", null, ResourceLoader.CacheMode.Reuse);
        if (lightTex != null)
        {
            var burst = new Sprite2D
            {
                Texture = lightTex,
                Position = new Vector2(0f, -_renderedSize.Y * 0.48f),
                Scale = new Vector2(0.18f, 0.18f),
                Modulate = _spec?.FlashTint ?? Colors.White,
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
            };
            AddChild(burst);
            Tween burstTween = CreateTween().SetParallel();
            burstTween.TweenProperty(burst, "scale", new Vector2(0.58f, 0.58f), 0.18).SetEase(Tween.EaseType.Out);
            burstTween.TweenProperty(burst, "modulate:a", 0f, 0.22).SetEase(Tween.EaseType.Out);
            burstTween.Chain().TweenCallback(Callable.From(burst.QueueFreeSafely));
        }

        // Slice the actual prop texture into a 3x3 fractured shard burst!
        if (_loadedTexture != null)
        {
            Vector2 texSize = _loadedTexture.GetSize();
            const int cols = 3;
            const int rows = 3;
            float cellW = texSize.X / cols;
            float cellH = texSize.Y / rows;
            float absScale = MathF.Abs(_baseSpriteScale.X);

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    var atlas = new AtlasTexture
                    {
                        Atlas = _loadedTexture,
                        Region = new Rect2(c * cellW, r * cellH, cellW, cellH),
                    };

                    float normX = ((c + 0.5f) / cols) - 0.5f;
                    float normY = ((r + 0.5f) / rows) - 1.0f;
                    if (_flipX)
                        normX = -normX;

                    var shard = new Sprite2D
                    {
                        Texture = atlas,
                        Position = new Vector2(normX * _renderedSize.X, normY * _renderedSize.Y),
                        Scale = new Vector2(_flipX ? -absScale : absScale, absScale) * Rng.Chaotic.NextFloat(0.84f, 1.04f),
                        Modulate = _ambientTint,
                    };
                    AddChild(shard);

                    float radialX = normX * 360f + Rng.Chaotic.NextFloat(-85f, 85f);
                    float launchY = Rng.Chaotic.NextFloat(-340f, -135f) - (1f - (r / (float)rows)) * 85f;
                    float shatterFloorOffset = _spec?.IsWallMounted == true
                        ? MathF.Max(18f, (_spec.Family == JourneyPropSceneFamily.Corridor ? -42f : -12f) - Position.Y)
                        : 0f;
                    _activeDebris.Add(new DebrisPiece
                    {
                        Node = shard,
                        Velocity = new Vector2(radialX, launchY),
                        AngularVelocity = (radialX >= 0f ? 1f : -1f) * Rng.Chaotic.NextFloat(4.5f, 11.5f),
                        Gravity = 790f,
                        FloorY = shatterFloorOffset + Rng.Chaotic.NextFloat(-4f, 14f),
                        Lifetime = Rng.Chaotic.NextFloat(0.56f, 0.80f),
                    });
                }
            }
        }

        // Material dust & glint chips
        SpawnHitDebrisChips(12);
    }

    private Color ComputeFallbackSpriteModulate()
    {
        if (!_isTargeted)
            return _ambientTint;

        return new Color(
            Mathf.Min(1.24f, _ambientTint.R * 1.15f + 0.06f),
            Mathf.Min(1.26f, _ambientTint.G * 1.16f + 0.08f),
            Mathf.Min(1.32f, _ambientTint.B * 1.22f + 0.12f),
            _ambientTint.A);
    }

    private static GradientTexture2D GetOrCreateFallbackShadowTexture()
    {
        if (_sharedFallbackShadowTexture != null && GodotObject.IsInstanceValid(_sharedFallbackShadowTexture))
            return _sharedFallbackShadowTexture;

        var gradient = new Gradient();
        gradient.SetOffset(0, 0f);
        gradient.SetColor(0, new Color(0.04f, 0.03f, 0.03f, 0.56f));
        gradient.SetOffset(1, 1f);
        gradient.SetColor(1, new Color(0.04f, 0.03f, 0.03f, 0f));
        gradient.AddPoint(0.58f, new Color(0.04f, 0.03f, 0.03f, 0.32f));

        _sharedFallbackShadowTexture = new GradientTexture2D
        {
            Gradient = gradient,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1.0f, 0.5f),
            Width = 64,
            Height = 32,
        };
        return _sharedFallbackShadowTexture;
    }
}
