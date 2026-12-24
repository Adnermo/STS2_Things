using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Audio;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Features.JourneyProps;

namespace STS2_Things.Visuals;

/// <summary>
/// Full-screen monumental wrecked-train &amp; tri-phase celestial ocean stage controller for Act 3 Journey Boss
/// “日与月” ("Sun and Moon") — driving Phase 1 (The Moon), the 0-monster Dawn Rest Turn intermission,
/// Phase 2 (Colossal 3D rotating Sun), and Phase 3 (Total Solar Eclipse “日食” convergence &amp; syzygy totality!).
///
/// Renders in true physical depth order:
///   1. Dynamic Coastal Night / Dawn / Daylight / Eclipse Twilight Sky &amp; Sparkling Ocean (`OceanBackdrop`)
///   2. Colossal 3D Rotating Sun + Moon (Moon in front of Sun for real Eclipse occlusion) + Passing Poles (`MoonOrbLayer`)
///   3. Rear Towering Ocean Breaker Wall (`TidalWaveRear`, Moon Tidal Surge &amp; Eclipse Coronal Maelstrom)
///   4. Severely Wrecked Vintage Train Carriage (`TrainInteriorPlate`) dynamically relit across all 3 phases
///   5. Centered 1–4P / 5–32P Party grounded symmetrically on the flat ruined train carpet (`MonumentalBossPartyLayoutPatch`, ZIndex = -10)
///   6. Foreground Bottom Shadow Lip (`Foreground`, ZIndex = -6)
///   7. Foreground Sweeping Tidal Flood (`TidalWaveFront`), Volumetric Solar/Eclipse Lances (`SolarFlareFront`) &amp; Particles (ZIndex = -5, strictly behind Boss HUD at ZIndex = 0 and hand cards!)
/// </summary>
[GlobalClass]
public partial class NSunAndMoonBossBackground : Node2D
{
    public const float ChamberOverscanScale = 1.022f;
    public const float SegmentNominalWidth = 2764.8f;
    public const float SegmentNominalHeight = 1296.0f;

    public const float BaseTravelUnitsPerSecond = 0.28f;
    public const float PoleLoopTravelPeriod = 0.62f / 0.85f;

    public const float InitialMoonSpinPhase = 0.08f;
    public const float BaseMoonSpinRevPerSecond = 0.0185f; // ~54s per majestic full 360° horizontal rotation

    public const float InitialSunSpinPhase = 0.14f;
    public const float BaseSunSpinRevPerSecond = 0.0145f; // Slightly slower monumental stellar gravitas

    public const float PlayerFloorLocalOffsetY = 236f;
    public const float MaxPlayerFloorBottomInset = 296f;
    public const float AllyVisualScale = 0.67f;
    private const float NativeAllyLocalY = 200f;

    public static readonly Vector2 BossHudLocalOffset = new(0f, -180f);

    // Phase 1 Moon geometry (287px diameter on 1080p)
    private const float SubmergedMoonY = 0.455f;
    private const float FullRisenMoonY = 0.150f;
    private const float BaseMoonRadiusY = 0.130f;

    // Phase 2 Colossal Sun geometry (384px diameter on 1080p: +34% wider diameter / +79% larger disc area than Moon!)
    private const float SubmergedSunY = 0.515f;
    private const float FullRisenSunY = 0.152f;
    private const float BaseSunRadiusY = 0.174f;

    // Phase 3 Solar Eclipse (“明” / Solunar) convergence & totality geometry
    private const float WarningSunDipY = 0.164f;
    private const float EclipseCenterY = 0.186f;
    private const float EclipseSunRadiusY = 0.166f;
    private const float EclipseMoonRadiusY = 0.1635f;

    private const string SeaBackdropShaderPath = "res://shaders/backgrounds/sun_and_moon_sea_backdrop.gdshader";
    private const string SeaBackdropLowPerfShaderPath = "res://shaders/backgrounds/sun_and_moon_sea_backdrop_lowperf.gdshader";
    private const string CelestialOrbShaderPath = "res://shaders/backgrounds/sun_and_moon_celestial_orb.gdshader";
    private const string CelestialOrbLowPerfShaderPath = "res://shaders/backgrounds/sun_and_moon_celestial_orb_lowperf.gdshader";
    private const string TidalWaveShaderPath = "res://shaders/backgrounds/sun_and_moon_tidal_wave.gdshader";
    private const string TidalWaveLowPerfShaderPath = "res://shaders/backgrounds/sun_and_moon_tidal_wave_lowperf.gdshader";
    private const string TrainLightShaderPath = "res://shaders/backgrounds/sun_and_moon_train_lighting.gdshader";
    private const string TrainLightLowPerfShaderPath = "res://shaders/backgrounds/sun_and_moon_train_lighting_lowperf.gdshader";
    private static float ParticleLowPerfRatio => ThingsPerfProfile.IsMobileHardware() ? 0.45f : 0.60f;
    private const int ParticleMinAmount = 6;

    // Pre-cached StringName shader parameter keys (eliminates ~6,000 temporary native StringName allocations/sec at 60 FPS)
    private static readonly StringName ParamTimeSec = "time_sec";
    private static readonly StringName ParamTravelOffset = "travel_offset";
    private static readonly StringName ParamMoonRiseProgress = "moon_rise_progress";
    private static readonly StringName ParamMoonCenterUv = "moon_center_uv";
    private static readonly StringName ParamMoonRadiusY = "moon_radius_y";
    private static readonly StringName ParamMoonSpin = "moon_spin";
    private static readonly StringName ParamMoonLuminance = "moon_luminance";
    private static readonly StringName ParamBloodMoonMix = "blood_moon_mix";
    private static readonly StringName ParamFrostChillMix = "frost_chill_mix";
    private static readonly StringName ParamTideLevel = "tide_level";
    private static readonly StringName ParamTideSurgeLift = "tide_surge_lift";
    private static readonly StringName ParamTidePulse = "tide_pulse";
    private static readonly StringName ParamStrikePulse = "strike_pulse";
    private static readonly StringName ParamDawnProgress = "dawn_progress";
    private static readonly StringName ParamSunDaylightMix = "sun_daylight_mix";
    private static readonly StringName ParamSunRiseProgress = "sun_rise_progress";
    private static readonly StringName ParamSunCenterUv = "sun_center_uv";
    private static readonly StringName ParamSunRadiusY = "sun_radius_y";
    private static readonly StringName ParamSunSpin = "sun_spin";
    private static readonly StringName ParamSunLuminance = "sun_luminance";
    private static readonly StringName ParamZenithBlazeMix = "zenith_blaze_mix";
    private static readonly StringName ParamSolarScorchMix = "solar_scorch_mix";
    private static readonly StringName ParamFlarePulse = "flare_pulse";
    private static readonly StringName ParamFlareIntensity = "flare_intensity";
    private static readonly StringName ParamFlareHitPulse = "flare_hit_pulse";
    private static readonly StringName ParamEclipseMix = "eclipse_mix";
    private static readonly StringName ParamEclipseWarning = "eclipse_warning";
    private static readonly StringName ParamDiamondRingPulse = "diamond_ring_pulse";
    private static readonly StringName ParamSyzygyLevel = "syzygy_level";
    private static readonly StringName ParamEclipseMeltMix = "eclipse_melt_mix";
    private static readonly StringName ParamHurtFlash = "hurt_flash";
    private static readonly StringName ParamMoonHurtFlash = "moon_hurt_flash";
    private static readonly StringName ParamSunHurtFlash = "sun_hurt_flash";
    private static readonly StringName ParamTideFlowTime = "tide_flow_time";
    private static readonly StringName ParamTideFloodLevel = "tide_flood_level";
    private static readonly StringName ParamTideRecede = "tide_recede";
    private static readonly StringName ParamTideHitPulse = "tide_hit_pulse";
    private static readonly StringName ParamFlareFlowTime = "flare_flow_time";
    private static readonly StringName ParamFlareLevel = "flare_level";
    private static readonly StringName ParamFlareRecede = "flare_recede";
    private static readonly StringName ParamDeckWetness = "deck_wetness";
    private static readonly StringName ParamDeckHeat = "deck_heat";
    private static readonly StringName ParamEclipseCoronaBoost = "eclipse_corona_boost";
    private static readonly StringName ParamWindowMask = "window_mask";
    private static readonly StringName ParamMobileMode = "mobile_mode";

    private sealed class DirtyShaderCache(ShaderMaterial material)
    {
        private readonly Dictionary<StringName, float> _floats = new(36);
        private readonly Dictionary<StringName, Vector2> _vec2s = new(4);

        public void Clear()
        {
            _floats.Clear();
            _vec2s.Clear();
        }

        public void SetFloat(StringName key, float value)
        {
            if (_floats.TryGetValue(key, out float prev) && MathF.Abs(prev - value) <= 1e-5f)
                return;
            _floats[key] = value;
            material.SetShaderParameter(key, value);
        }

        public void SetVec2(StringName key, Vector2 value)
        {
            if (_vec2s.TryGetValue(key, out Vector2 prev) &&
                MathF.Abs(prev.X - value.X) <= 1e-5f &&
                MathF.Abs(prev.Y - value.Y) <= 1e-5f)
            {
                return;
            }
            _vec2s[key] = value;
            material.SetShaderParameter(key, value);
        }
    }

    private const int BackgroundZIndex = -20;
    private const int ForegroundLipZIndex = -6;
    private const int ForegroundWaveZIndex = -5;

    private static NSunAndMoonBossBackground? _activeInstance;
    private static int _busResetGeneration;

    public static NSunAndMoonBossBackground? Current =>
        _activeInstance != null && GodotObject.IsInstanceValid(_activeInstance) && _activeInstance.IsInsideTree()
            ? _activeInstance
            : null;

    [Export(PropertyHint.Range, "0.0,3.0,0.05")]
    public float ScrollSpeed { get; set; } = 1.0f;

    [Export]
    public bool EnableCarriageSway { get; set; } = true;

    public enum CelestialPhase
    {
        Moon = 0,
        MoonSetting = 1,
        DawnRest = 2,
        SunRising = 3,
        Sun = 4,
        SunDying = 5,
        EclipseConverging = 6,
        Eclipse = 7
    }

    public enum TidalSurgeStage
    {
        Idle = 0,
        SurgeIn = 1,
        HoldFlood = 2,
        RecedeOut = 3
    }

    public enum SolarFlareStage
    {
        Idle = 0,
        FlareIn = 1,
        HoldFlare = 2,
        FlareOut = 3
    }

    private ColorRect? _oceanBackdrop;
    private ShaderMaterial? _oceanMat;
    private DirtyShaderCache? _oceanCache;

    private ColorRect? _moonOrbLayer;
    private ShaderMaterial? _moonMat;
    private DirtyShaderCache? _moonCache;

    private ColorRect? _tidalWaveRear;
    private ShaderMaterial? _tidalRearMat;
    private DirtyShaderCache? _tidalRearCache;

    private Control? _carriageMotionRoot;
    private TextureRect? _interiorPlate;
    private ShaderMaterial? _interiorMat;
    private DirtyShaderCache? _interiorCache;
    private Texture2D? _propWindowMask;
    private Sprite2D? _leftLampGlow;
    private NJourneyPropLayer? _propLayer;

    private Node2D? _frontWaveOverlay;
    private ColorRect? _tidalWaveFront;
    private ShaderMaterial? _tidalFrontMat;
    private DirtyShaderCache? _tidalFrontCache;
    private static GradientTexture2D? _sharedVignetteTexture;
    private static readonly Vector2 CelestialAspect = new(2.133333f, 1.0f);

    private ColorRect? _solarFlareFront;
    private ShaderMaterial? _solarFlareFrontMat;
    private DirtyShaderCache? _solarFlareFrontCache;
    private TextureRect? _vignetteOverlay;
    private ColorRect? _flashOverlay;
    private float _lastVignetteAlpha = -1f;
    private float _lastFlashAlpha = -1f;
    private float _lastLeftLampAlpha = -1f;
    private Vector2 _lastCarriagePos = new(float.NaN, float.NaN);
    private float _lastCarriageRotDeg = float.NaN;
    private Color _lastSeaSprayColor = new(-1f, -1f, -1f, -1f);
    private Color _lastAmbientMistColor = new(-1f, -1f, -1f, -1f);
    private Color _lastPropTint = new(-1f, -1f, -1f, -1f);
    private Color _lastAllyTint = new(-1f, -1f, -1f, -1f);
    private int _lastTintedAllyCount = -1;
    private bool _hasBaseAllyContainerPos;
    private Vector2 _baseAllyContainerPos;
    private Vector2 _lastAppliedAllyMotionDelta;
    private Vector2 _currentCarriageMotionRig;
    private CpuParticles2D? _seaSprayParticles;
    private CpuParticles2D? _frostShardParticles;
    private CpuParticles2D? _bloodEmberParticles;
    private CpuParticles2D? _solarEmberParticles;
    private CpuParticles2D? _eclipseCoronaParticles;
    private CpuParticles2D? _ambientMistParticles;

    private Control? _cachedAllyContainer;
    private Vector2? _initialScenePos;
    private bool _hasSyncedTransform;
    private Vector2 _lastViewportSize;
    private Transform2D _lastParentGlobal;
    private Vector2 _lastScenePos;
    private int _lastCreatureCount = -1;
    private int _lastAllyCount = -1;
    private bool _presentationEnded;
    private bool _perfProfileSubscribed;

    private float _elapsedSec;
    private float _travelOffset;
    private float _dynamicSpeedScale = 1.0f;
    private float _targetDynamicSpeedScale = 1.0f;
    private float _dynamicSpeedRate = 0.85f;
    private float _dynamicSpeedOverrideTimer;
    private float _poleAvoidOffset;
    private float _moonSpin = InitialMoonSpinPhase;
    private float _sunSpin = InitialSunSpinPhase;
    private float? _detTimeSec;
    private float? _detTravelOffset;
    private float? _detMoonSpin;
    private float? _detSunSpin;

    // Convergence & totality cinema state
    private float _cinematicZoom = 1.0f;
    private float _lastSyncedZoom = 1.0f;
    private float _cinematicFlashMix;
    private float _cinematicFlashDecayRate = 2.9f;
    private float _cinematicVignetteMix;
    private float? _detFlashMix;
    private float? _detVignetteMix;
    private float? _detZoomScale;
    private bool _isDeathRecovering;
    private bool _autoDiamondFlashFired;
    private Tween? _audioDuckTween;
    private int _duckedAudioBusIndex = -1;
    private float _duckedAudioOriginalDb;
    private bool _hasActiveAudioDuck;
    private int _audioDuckGeneration;
    private int _audioDuckBusResetGen;

    // Phase 1 Moon state
    private CelestialPhase _phase = CelestialPhase.Moon;
    private float _moonRiseProgress;
    private float _targetMoonRise = 1.0f;
    private float _moonRiseSpeed = 0.55f;

    private float _bloodMoonMix;
    private float _targetBloodMoon;
    private float _bloodTransitionSpeed = 1.65f;

    private float _moonLuminance = 1.0f;
    private float _targetLuminance = 1.0f;
    private float _luminanceSpeed = 2.2f;

    private float _frostChillMix;
    private float _targetFrostChill;
    private float _frostSpeed = 1.45f;

    private float _tideLevel = 0.33f;
    private float _targetTideLevel = 0.33f;

    private TidalSurgeStage _tidalStage = TidalSurgeStage.Idle;
    private float _tideFloodLevel;
    private float _tideRecede;
    private float _tideFlowTime;
    private float _tideSurgeInDuration = 0.90f;
    private float _tideRecedeDuration = 1.60f;
    private float _tideHitPulse;
    private float _tidePulse;
    private float _deckWetness;

    // Phase 2 Dawn & Colossal Sun state
    private float _dawnProgress;
    private float _targetDawnProgress;
    private float _dawnSpeed = 0.45f;

    private float _sunDaylightMix;
    private float _targetSunDaylight;
    private float _sunDaylightSpeed = 0.42f;

    private float _sunRiseProgress;
    private float _targetSunRise;
    private float _sunRiseSpeed = 0.38f;

    private float _sunLuminance = 1.0f;
    private float _targetSunLuminance = 1.0f;
    private float _sunLuminanceSpeed = 2.2f;

    private float _zenithBlazeMix;
    private float _targetZenithBlaze;
    private float _zenithSpeed = 1.8f;

    private float _solarScorchMix;
    private float _targetSolarScorch;
    private float _solarScorchSpeed = 1.55f;

    private SolarFlareStage _solarFlareStage = SolarFlareStage.Idle;
    private float _flareLevel;
    private float _flareRecede;
    private float _flareFlowTime;
    private float _flareInDuration = 0.78f;
    private float _flareOutDuration = 1.40f;
    private float _flareHitPulse;
    private float _flarePulse;
    private float _deckHeat;

    // Phase 3 Total Solar Eclipse state
    private float _eclipseWarningMix;
    private float _targetEclipseWarning;
    private float _eclipseWarningSpeed = 0.75f;

    private float _eclipseConvergenceProgress;
    private float _targetEclipseConvergence;
    private float _eclipseConvergenceSpeed = 1.0f / 3.6f;

    private float _eclipseMix;
    private float _targetEclipseMix;
    private float _eclipseMixSpeed = 0.55f;

    private float _diamondRingPulse;
    private float _targetDiamondRingPulse;
    private float _diamondRingSpeed = 2.2f;

    private float _syzygyLevel = 0.33f;
    private float _targetSyzygyLevel = 0.33f;

    private float _eclipseMeltMix;
    private float _targetEclipseMelt;
    private float _eclipseMeltSpeed = 1.65f;

    // Phase 3 Eclipse 5-beat death finale ("日月解离 · 归序黎明") state
    private bool _eclipseDeathActive;
    private float _eclipseDeathElapsed;
    private float _eclipseDeathDuration = 4.2f;
    private bool _eclipseDeathSplitFxTriggered;
    private bool _combatEndedDuringEclipseDeath;
    private bool _eclipseDeathDawnSettled;
    private float? _detEclipseDeathProgress;

    private readonly record struct EclipseDeathFrameState(
        float MoonRise,
        float SunRise,
        Vector2 MoonCenterUv,
        Vector2 SunCenterUv,
        float MoonRadiusY,
        float SunRadiusY,
        float MoonLuminance,
        float SunLuminance,
        float EclipseMix,
        float EclipseWarning,
        float DiamondRingPulse,
        float SyzygyLevel,
        float EclipseMelt,
        float DawnProgress,
        float SunDaylightMix,
        float StrikePulse,
        float TrainSpeedScale,
        float Zoom,
        float Vignette,
        float Flash,
        float Tremor,
        Color AllyTint,
        float SconceAlphaScale);

    private float _strikePulse;
    private float _hurtFlash;
    private float _moonHurtFlash;
    private float _sunHurtFlash;
    private Vector2 _moonHurtOffset;
    private Vector2 _moonHurtVelocity;
    private Vector2? _detMoonHurtOffset;
    private float _lastMoonHurtAngle;
    private bool _hasLastMoonHurtAngle;
    private uint _moonHurtVisualSeed = 0x51F15EEDu;
    private float _cameraShakeIntensity;
    private Vector2 _lastMoonCenterUv = new(0.50f, FullRisenMoonY);
    private Vector2 _lastSunCenterUv = new(0.50f, FullRisenSunY);
    private float _lastMoonRadiusY = BaseMoonRadiusY;
    private float _lastSunRadiusY = BaseSunRadiusY;

    internal Control? OrbLayerNode => _moonOrbLayer;

    private Vector2 MapOrbUvToGlobal(Vector2 uv)
    {
        if (!IsInsideTree())
            return GlobalPosition;

        // Trimming MoonOrbLayer's Control rect does not alter rig-local nominal coordinates:
        // shader `full_uv` maps [0..1] onto the full SegmentNominalWidth x SegmentNominalHeight rect centered at (0,0).
        Vector2 localInRig = new(
            (uv.X - 0.5f) * SegmentNominalWidth,
            (uv.Y - 0.5f) * SegmentNominalHeight);
        return GetGlobalTransform() * localInRig;
    }

    internal Vector2 GetCelestialOrbGlobalPosition(bool isSun, bool isEclipse = false)
    {
        Vector2 uv = isEclipse
            ? (_lastMoonCenterUv + _lastSunCenterUv) * 0.5f
            : (isSun ? _lastSunCenterUv : _lastMoonCenterUv);
        return MapOrbUvToGlobal(uv);
    }

    public Vector2 GetMoonCenterGlobalPosition() => MapOrbUvToGlobal(_lastMoonCenterUv);

    public Vector2 GetSunCenterGlobalPosition() => MapOrbUvToGlobal(_lastSunCenterUv);

    public Vector2 GetDiamondRingGlobalPosition()
    {
        Vector2 offsetUv = new Vector2(0.722f, -0.692f) * _lastMoonRadiusY / CelestialAspect;
        return MapOrbUvToGlobal(_lastMoonCenterUv + offsetUv);
    }

    public Vector2 GetEclipseLimbGlobalPosition(float angleRad)
    {
        Vector2 centerUv = (_lastMoonCenterUv + _lastSunCenterUv) * 0.5f;
        float radiusY = MathF.Max(_lastMoonRadiusY, _lastSunRadiusY);
        Vector2 offsetUv = new Vector2(MathF.Cos(angleRad), MathF.Sin(angleRad)) * radiusY / CelestialAspect;
        return MapOrbUvToGlobal(centerUv + offsetUv);
    }

    public Vector2 GetOrbLimbGlobalPosition(bool isSun, float angleRad)
    {
        if (_phase == CelestialPhase.Eclipse || _eclipseMix >= 0.85f)
            return GetEclipseLimbGlobalPosition(angleRad);

        Vector2 centerUv = isSun ? _lastSunCenterUv : _lastMoonCenterUv;
        float radiusY = isSun ? _lastSunRadiusY : _lastMoonRadiusY;
        Vector2 offsetUv = new Vector2(MathF.Cos(angleRad), MathF.Sin(angleRad)) * radiusY / CelestialAspect;
        return MapOrbUvToGlobal(centerUv + offsetUv);
    }

    private ThingsChristmasHatDynamicPose? ComputeCelestialChristmasHatPose()
    {
        if (!IsInsideTree() || _presentationEnded)
            return null;

        bool isEclipse = _phase == CelestialPhase.Eclipse || _eclipseMix >= 0.55f;
        bool isSun = !isEclipse && (_phase == CelestialPhase.Sun || _sunRiseProgress > _moonRiseProgress);
        float rise = isEclipse ? MathF.Max(_moonRiseProgress, _sunRiseProgress) : (isSun ? _sunRiseProgress : _moonRiseProgress);
        if (rise < 0.12f)
            return null;

        Vector2 centerUv = isEclipse
            ? (_lastMoonCenterUv + _lastSunCenterUv) * 0.5f
            : (isSun ? _lastSunCenterUv : _lastMoonCenterUv);
        float radiusY = isEclipse
            ? MathF.Max(_lastMoonRadiusY, _lastSunRadiusY)
            : (isSun ? _lastSunRadiusY : _lastMoonRadiusY);

        Vector2 topUv = new(centerUv.X, centerUv.Y - (radiusY * 0.86f));
        Vector2 globalPos = MapOrbUvToGlobal(topUv);
        float globalScaleY = MathF.Max(0.1f, GetGlobalTransform().Y.Length());
        float hatWidth = 2f * radiusY * SegmentNominalHeight * globalScaleY * (isSun ? 0.58f : 0.66f);
        float alpha = Mathf.Clamp((rise - 0.12f) / 0.24f, 0f, 1f);

        return new ThingsChristmasHatDynamicPose(
            GlobalPosition: globalPos,
            GlobalRotationRad: Mathf.DegToRad(-6f),
            HatWidthPx: hatWidth,
            Visible: true,
            Modulate: new Color(1f, 1f, 1f, alpha));
    }

    public void PulseCoronaAbsorb()
    {
        _sunLuminance = MathF.Max(_sunLuminance, 1.48f);
        _strikePulse = MathF.Max(_strikePulse, 0.22f);
        ApplyFrameUniforms();
    }

    // Public read-only diagnostics for automated regression & preview probes
    public CelestialPhase CurrentPhase => _phase;
    public float MoonRiseProgress => _moonRiseProgress;
    public float MoonSpin => _detMoonSpin ?? _moonSpin;
    public float BloodMoonMix => _bloodMoonMix;
    public float MoonLuminance => _moonLuminance;
    public float FrostChillMix => _frostChillMix;
    public TidalSurgeStage CurrentTidalStage => _tidalStage;
    public float TideFloodLevel => _tideFloodLevel;
    public float TideRecede => _tideRecede;
    public float TideHitPulse => _tideHitPulse;
    public float DeckWetness => _deckWetness;

    public float DawnProgress => _dawnProgress;
    public float SunDaylightMix => _sunDaylightMix;
    public float SunRiseProgress => _sunRiseProgress;
    public float SunSpin => _detSunSpin ?? _sunSpin;
    public float SunLuminance => _sunLuminance;
    public float ZenithBlazeMix => _zenithBlazeMix;
    public float SolarScorchMix => _solarScorchMix;
    public SolarFlareStage CurrentSolarFlareStage => _solarFlareStage;
    public float FlareLevel => _flareLevel;
    public float FlareRecede => _flareRecede;
    public float FlareHitPulse => _flareHitPulse;
    public float DeckHeat => _deckHeat;

    public float EclipseMix => _eclipseMix;
    public float EclipseConvergenceProgress => _eclipseConvergenceProgress;
    public float DiamondRingPulse => _diamondRingPulse;
    public float EclipseWarningMix => _eclipseWarningMix;
    public float SyzygyLevel => _syzygyLevel;
    public float EclipseMeltMix => _eclipseMeltMix;
    public bool IsEclipseDeathActive => _eclipseDeathActive || _detEclipseDeathProgress.HasValue;
    public float EclipseDeathProgress => _detEclipseDeathProgress ?? (_eclipseDeathActive ? Mathf.Clamp(_eclipseDeathElapsed / MathF.Max(0.4f, _eclipseDeathDuration), 0f, 1f) : 0f);
    public Vector2 LastMoonCenterUv => _lastMoonCenterUv;
    public Vector2 LastSunCenterUv => _lastSunCenterUv;

    public float CurrentTravelOffset => _detTravelOffset ?? _travelOffset;
    public float DynamicSpeedScale => _dynamicSpeedScale;
    public Color CurrentAllyAmbientTint => _lastAllyTint.A < 0f ? Colors.White : _lastAllyTint;
    public Vector2 CurrentCarriageMotionLocal => _currentCarriageMotionRig;
    public Vector2 CurrentAllyMotionOffset => _lastAppliedAllyMotionDelta;
    public Vector2 CurrentMoonHurtOffset => _detMoonHurtOffset ?? _moonHurtOffset;
    public float CinematicZoom => _detZoomScale ?? _cinematicZoom;
    public float CinematicFlashMix => _detFlashMix ?? _cinematicFlashMix;
    public float CinematicVignetteMix => _detVignetteMix ?? _cinematicVignetteMix;
    public NJourneyPropLayer? PropLayer => _propLayer;

    public override void _Ready()
    {
        _activeInstance = this;
        CombatManager.Instance.CombatEnded += OnCombatEnded;
        if (!_perfProfileSubscribed)
        {
            ThingsPerfProfile.Changed += OnPerfProfileChanged;
            _perfProfileSubscribed = true;
        }

        if (GetParent() is CanvasItem bgRoot)
        {
            bgRoot.ZAsRelative = false;
            bgRoot.ZIndex = BackgroundZIndex;
            if (bgRoot.GetNodeOrNull<CanvasItem>("Foreground") is CanvasItem fgLayer)
            {
                fgLayer.ZAsRelative = false;
                fgLayer.ZIndex = ForegroundLipZIndex;
            }
        }

        _oceanBackdrop = GetNodeOrNull<ColorRect>("%OceanBackdrop") ?? GetNodeOrNull<ColorRect>("OceanBackdrop");
        _oceanMat = _oceanBackdrop?.Material as ShaderMaterial;
        _oceanCache = _oceanMat != null ? new DirtyShaderCache(_oceanMat) : null;

        _moonOrbLayer = GetNodeOrNull<ColorRect>("%MoonOrbLayer") ?? GetNodeOrNull<ColorRect>("MoonOrbLayer");
        _moonMat = _moonOrbLayer?.Material as ShaderMaterial;
        _moonCache = _moonMat != null ? new DirtyShaderCache(_moonMat) : null;

        if (ThingsChristmasHatCatalog.IsSeasonActive() && _moonOrbLayer?.GetParent() is Node orbParent)
        {
            NThingsChristmasHat.CreateDynamic(
                orbParent,
                ComputeCelestialChristmasHatPose,
                ThingsChristmasHatVariant.ClassicLeft,
                nodeName: "SunAndMoonChristmasHat",
                insertAfterSibling: _moonOrbLayer);
        }

        _tidalWaveRear = GetNodeOrNull<ColorRect>("%TidalWaveRear") ?? GetNodeOrNull<ColorRect>("TidalWaveRear");
        _tidalRearMat = _tidalWaveRear?.Material as ShaderMaterial;
        _tidalRearCache = _tidalRearMat != null ? new DirtyShaderCache(_tidalRearMat) : null;

        _carriageMotionRoot = GetNodeOrNull<Control>("%CarriageMotionRoot") ?? GetNodeOrNull<Control>("CarriageMotionRoot");
        _interiorPlate = _carriageMotionRoot?.GetNodeOrNull<TextureRect>("TrainInteriorPlate")
            ?? GetNodeOrNull<TextureRect>("%TrainInteriorPlate");
        _interiorMat = _interiorPlate?.Material as ShaderMaterial;
        _interiorCache = _interiorMat != null ? new DirtyShaderCache(_interiorMat) : null;
        _propWindowMask = _interiorMat?.GetShaderParameter(ParamWindowMask).AsGodotObject() as Texture2D;
        _leftLampGlow = _carriageMotionRoot?.GetNodeOrNull<Sprite2D>("LeftLampGlow");
        _ambientMistParticles = _carriageMotionRoot?.GetNodeOrNull<CpuParticles2D>("AmbientSeaMist");

        if (_carriageMotionRoot != null && GodotObject.IsInstanceValid(_carriageMotionRoot))
        {
            int insertIndex = _ambientMistParticles != null && _ambientMistParticles.GetParent() == _carriageMotionRoot
                ? _ambientMistParticles.GetIndex()
                : (_interiorPlate != null && _interiorPlate.GetParent() == _carriageMotionRoot
                    ? _interiorPlate.GetIndex() + 1
                    : -1);
            _propLayer = NJourneyPropLayer.EnsureMounted(
                _carriageMotionRoot,
                JourneyPropSceneKind.SunAndMoonRuinedTrain,
                insertIndex);
        }

        _frontWaveOverlay = GetNodeOrNull<Node2D>("%FrontWaveOverlay") ?? GetNodeOrNull<Node2D>("FrontWaveOverlay");
        if (_frontWaveOverlay != null)
        {
            _frontWaveOverlay.ZAsRelative = false;
            _frontWaveOverlay.ZIndex = ForegroundWaveZIndex;
            _tidalWaveFront = _frontWaveOverlay.GetNodeOrNull<ColorRect>("TidalWaveFront");
            _tidalFrontMat = _tidalWaveFront?.Material as ShaderMaterial;
            _tidalFrontCache = _tidalFrontMat != null ? new DirtyShaderCache(_tidalFrontMat) : null;
            _solarFlareFront = _frontWaveOverlay.GetNodeOrNull<ColorRect>("SolarFlareFront");
            _solarFlareFrontMat = _solarFlareFront?.Material as ShaderMaterial;
            _solarFlareFrontCache = _solarFlareFrontMat != null ? new DirtyShaderCache(_solarFlareFrontMat) : null;
            _seaSprayParticles = _frontWaveOverlay.GetNodeOrNull<CpuParticles2D>("SeaSprayParticles");
            _frostShardParticles = _frontWaveOverlay.GetNodeOrNull<CpuParticles2D>("FrostShardParticles");
            _bloodEmberParticles = _frontWaveOverlay.GetNodeOrNull<CpuParticles2D>("BloodEmberParticles");
            _solarEmberParticles = _frontWaveOverlay.GetNodeOrNull<CpuParticles2D>("SolarEmberParticles");
            _eclipseCoronaParticles = _frontWaveOverlay.GetNodeOrNull<CpuParticles2D>("EclipseCoronaParticles");
            EnsureCinematicOverlays();
        }

        _moonRiseProgress = 0.0f;
        _targetMoonRise = 0.0f;
        _sunRiseProgress = 0.0f;
        _targetSunRise = 0.0f;

        ApplyPerfProfile();
        SyncChamberTransform();
        ApplyFrameUniforms();
        Callable.From(AlignStageAndPlayers).CallDeferred();
    }

    public override void _ExitTree()
    {
        if (_perfProfileSubscribed)
        {
            ThingsPerfProfile.Changed -= OnPerfProfileChanged;
            _perfProfileSubscribed = false;
        }
        CombatManager.Instance.CombatEnded -= OnCombatEnded;
        _presentationEnded = true;
        ResetEclipseDeathState();
        RestoreAllyAmbientTint();
        RestoreAllyMotionOffset();
        RestoreDuckedAudioBusImmediate();
        _cachedAllyContainer = null;
        _hasSyncedTransform = false;
        if (_activeInstance == this)
            _activeInstance = null;
    }

    private void OnPerfProfileChanged()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;

        ApplyPerfProfile();
        if (IsInsideTree() && !_presentationEnded)
            ApplyFrameUniforms();
    }

    private void ApplyPerfProfile()
    {
        if (ThingsPerfProfile.SyncMaterialShaderVariant(_oceanMat, SeaBackdropShaderPath, SeaBackdropLowPerfShaderPath))
            _oceanCache?.Clear();
        if (ThingsPerfProfile.SyncMaterialShaderVariant(_moonMat, CelestialOrbShaderPath, CelestialOrbLowPerfShaderPath))
            _moonCache?.Clear();
        if (ThingsPerfProfile.SyncMaterialShaderVariant(_tidalRearMat, TidalWaveShaderPath, TidalWaveLowPerfShaderPath))
            _tidalRearCache?.Clear();
        if (ThingsPerfProfile.SyncMaterialShaderVariant(_tidalFrontMat, TidalWaveShaderPath, TidalWaveLowPerfShaderPath))
            _tidalFrontCache?.Clear();
        if (ThingsPerfProfile.SyncMaterialShaderVariant(_interiorMat, TrainLightShaderPath, TrainLightLowPerfShaderPath))
            _interiorCache?.Clear();

        float mobileMode = (ThingsPerfProfile.IsLowPerfEnabled && ThingsPerfProfile.IsMobileHardware()) ? 1.0f : 0.0f;
        _oceanCache?.SetFloat(ParamMobileMode, mobileMode);
        _moonCache?.SetFloat(ParamMobileMode, mobileMode);
        _tidalRearCache?.SetFloat(ParamMobileMode, mobileMode);
        _tidalFrontCache?.SetFloat(ParamMobileMode, mobileMode);
        _interiorCache?.SetFloat(ParamMobileMode, mobileMode);

        ThingsPerfProfile.ApplyParticleScaleRecursive(this, ParticleLowPerfRatio, ParticleMinAmount);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_presentationEnded)
            return;

        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        if (_detTimeSec == null)
            _elapsedSec += dt;
        if (_detTravelOffset == null)
            _travelOffset += dt * BaseTravelUnitsPerSecond * Mathf.Max(0.0f, ScrollSpeed) * _dynamicSpeedScale;

        if (_detTimeSec == null)
            UpdateAnimations(dt);

        SyncChamberTransformInternal(force: false);
        ApplyFrameUniforms();
    }

    private void UpdateAnimations(float dt)
    {
        bool flashTriggeredThisFrame = false;

        // Phase 1 Moonrise / Moonset (also driven smoothly during Phase 3 Eclipse Convergence)
        if (_phase == CelestialPhase.EclipseConverging)
        {
            if (MathF.Abs(_eclipseConvergenceProgress - _targetEclipseConvergence) > 0.0005f)
                _eclipseConvergenceProgress = Mathf.MoveToward(_eclipseConvergenceProgress, _targetEclipseConvergence, dt * _eclipseConvergenceSpeed);

            _moonRiseProgress = _eclipseConvergenceProgress;
            _targetMoonRise = _targetEclipseConvergence;
            _eclipseMix = ComputeEclipseMixFromConvergence(_eclipseConvergenceProgress);
            _targetEclipseMix = _eclipseMix;

            if (_eclipseMix >= 0.62f)
                SetParticlesEmitting(_eclipseCoronaParticles, true);

            if (!_autoDiamondFlashFired && _eclipseConvergenceProgress >= 0.90f)
            {
                _autoDiamondFlashFired = true;
                flashTriggeredThisFrame = true;
                TriggerDiamondFlash(0.56f, 0.38f);
            }

            if (_eclipseConvergenceProgress >= 0.995f)
            {
                _eclipseConvergenceProgress = 1.0f;
                _moonRiseProgress = 1.0f;
                _eclipseMix = 1.0f;
                _targetEclipseMix = 1.0f;
                _phase = CelestialPhase.Eclipse;
                _cameraShakeIntensity = MathF.Max(_cameraShakeIntensity, 0.45f);
                SetParticlesEmitting(_eclipseCoronaParticles, true);
            }
        }
        else
        {
            if (MathF.Abs(_moonRiseProgress - _targetMoonRise) > 0.0005f)
                _moonRiseProgress = Mathf.MoveToward(_moonRiseProgress, _targetMoonRise, dt * _moonRiseSpeed);

            if (MathF.Abs(_eclipseConvergenceProgress - _targetEclipseConvergence) > 0.0005f)
                _eclipseConvergenceProgress = Mathf.MoveToward(_eclipseConvergenceProgress, _targetEclipseConvergence, dt * _eclipseConvergenceSpeed);

            if (MathF.Abs(_eclipseMix - _targetEclipseMix) > 0.0005f)
                _eclipseMix = Mathf.MoveToward(_eclipseMix, _targetEclipseMix, dt * _eclipseMixSpeed);
        }

        if (_phase == CelestialPhase.MoonSetting && _moonRiseProgress <= 0.005f)
        {
            _phase = CelestialPhase.DawnRest;
            if (_targetDawnProgress < 0.86f)
            {
                _targetDawnProgress = 0.86f;
                _dawnSpeed = MathF.Max(_dawnSpeed, 0.14f);
            }
        }

        if (_detMoonSpin == null)
        {
            float riseSpinFactor = 0.35f + 0.65f * Mathf.Clamp(_moonRiseProgress, 0.0f, 1.0f);
            bool tideActive = _tidalStage != TidalSurgeStage.Idle;
            float dramaSpinBoost = 1.0f + 0.45f * _bloodMoonMix + (tideActive ? 0.55f : 0.0f) + 0.40f * _strikePulse + 0.25f * _eclipseMix;
            _moonSpin = (_moonSpin + dt * BaseMoonSpinRevPerSecond * riseSpinFactor * dramaSpinBoost) % 1.0f;
        }

        // Phase 2 Dawn / Colossal Sunrise
        if (MathF.Abs(_dawnProgress - _targetDawnProgress) > 0.0005f)
            _dawnProgress = Mathf.MoveToward(_dawnProgress, _targetDawnProgress, dt * _dawnSpeed);
        if (MathF.Abs(_sunDaylightMix - _targetSunDaylight) > 0.0005f)
            _sunDaylightMix = Mathf.MoveToward(_sunDaylightMix, _targetSunDaylight, dt * _sunDaylightSpeed);
        if (MathF.Abs(_sunRiseProgress - _targetSunRise) > 0.0005f)
            _sunRiseProgress = Mathf.MoveToward(_sunRiseProgress, _targetSunRise, dt * _sunRiseSpeed);

        if (_phase == CelestialPhase.SunRising && _sunRiseProgress >= 0.995f)
            _phase = CelestialPhase.Sun;

        if (_detSunSpin == null)
        {
            float sRiseSpin = 0.35f + 0.65f * Mathf.Clamp(_sunRiseProgress, 0.0f, 1.0f);
            bool flareActive = _solarFlareStage != SolarFlareStage.Idle;
            float sDramaBoost = 1.0f + 0.55f * _zenithBlazeMix + (flareActive ? 0.65f : 0.0f) + 0.45f * _strikePulse + 0.35f * _diamondRingPulse;
            _sunSpin = (_sunSpin + dt * BaseSunSpinRevPerSecond * sRiseSpin * sDramaBoost) % 1.0f;
        }

        _bloodMoonMix = Mathf.MoveToward(_bloodMoonMix, _targetBloodMoon, dt * _bloodTransitionSpeed);
        _moonLuminance = Mathf.MoveToward(_moonLuminance, _targetLuminance, dt * _luminanceSpeed);
        _frostChillMix = Mathf.MoveToward(_frostChillMix, _targetFrostChill, dt * _frostSpeed);
        _tideLevel = Mathf.MoveToward(_tideLevel, _targetTideLevel, dt * 0.9f);

        _zenithBlazeMix = Mathf.MoveToward(_zenithBlazeMix, _targetZenithBlaze, dt * _zenithSpeed);
        _sunLuminance = Mathf.MoveToward(_sunLuminance, _targetSunLuminance, dt * _sunLuminanceSpeed);
        _solarScorchMix = Mathf.MoveToward(_solarScorchMix, _targetSolarScorch, dt * _solarScorchSpeed);

        _eclipseWarningMix = Mathf.MoveToward(_eclipseWarningMix, _targetEclipseWarning, dt * _eclipseWarningSpeed);
        _diamondRingPulse = Mathf.MoveToward(_diamondRingPulse, _targetDiamondRingPulse, dt * _diamondRingSpeed);
        _syzygyLevel = Mathf.MoveToward(_syzygyLevel, _targetSyzygyLevel, dt * 0.9f);
        _eclipseMeltMix = Mathf.MoveToward(_eclipseMeltMix, _targetEclipseMelt, dt * _eclipseMeltSpeed);

        // Explicit 4-stage Tidal Surge state machine
        switch (_tidalStage)
        {
            case TidalSurgeStage.SurgeIn:
                _tideFlowTime += dt;
                _tideFloodLevel = Mathf.Min(1.0f, _tideFloodLevel + dt / MathF.Max(0.20f, _tideSurgeInDuration));
                _tidePulse = _tideFloodLevel < 0.52f ? Mathf.Clamp(_tideFloodLevel / 0.52f, 0.0f, 1.0f) : 0.0f;
                if (_tideFloodLevel >= 0.42f)
                {
                    SetParticlesEmitting(_seaSprayParticles, true);
                    _deckWetness = Mathf.Min(1.0f, _deckWetness + dt * 3.5f);
                }
                if (_tideFloodLevel >= 1.0f)
                {
                    _tideFloodLevel = 1.0f;
                    _tidePulse = 0.0f;
                    _tidalStage = TidalSurgeStage.HoldFlood;
                }
                break;

            case TidalSurgeStage.HoldFlood:
                _tideFlowTime += dt;
                _tideFloodLevel = 1.0f;
                _tideRecede = 0.0f;
                _tidePulse = Mathf.Max(0.0f, _tidePulse - dt * 3.0f);
                _deckWetness = 1.0f;
                SetParticlesEmitting(_seaSprayParticles, true);
                break;

            case TidalSurgeStage.RecedeOut:
                _tideFlowTime += dt;
                _tideRecede = Mathf.Min(1.0f, _tideRecede + dt / MathF.Max(0.30f, _tideRecedeDuration));
                _tidePulse = Mathf.Max(0.0f, _tidePulse - dt * 3.0f);
                SetParticlesEmitting(_seaSprayParticles, false);
                if (_tideRecede >= 1.0f)
                {
                    _tideFloodLevel = 0.0f;
                    _tideRecede = 0.0f;
                    _tidalStage = TidalSurgeStage.Idle;
                }
                break;

            default:
                _tidePulse = Mathf.Max(0.0f, _tidePulse - dt * 2.5f);
                if (_deckWetness > 0.001f)
                    _deckWetness = Mathf.Max(0.0f, _deckWetness - dt * 0.09f);
                break;
        }

        // Explicit 4-stage Solar Prominence state machine (exact mirror of Tidal Surge!)
        switch (_solarFlareStage)
        {
            case SolarFlareStage.FlareIn:
                _flareFlowTime += dt;
                _flareLevel = Mathf.Min(1.0f, _flareLevel + dt / MathF.Max(0.20f, _flareInDuration));
                _flarePulse = _flareLevel < 0.55f ? Mathf.Clamp(_flareLevel / 0.55f, 0.0f, 1.0f) : 0.0f;
                if (_flareLevel >= 0.38f)
                {
                    if (_eclipseMix < 0.45f)
                        SetParticlesEmitting(_solarEmberParticles, true);
                    else
                        SetParticlesEmitting(_eclipseCoronaParticles, true);
                    _deckHeat = Mathf.Min(1.0f, _deckHeat + dt * 3.5f);
                }
                if (_flareLevel >= 1.0f)
                {
                    _flareLevel = 1.0f;
                    _flarePulse = 0.0f;
                    _solarFlareStage = SolarFlareStage.HoldFlare;
                }
                break;

            case SolarFlareStage.HoldFlare:
                _flareFlowTime += dt;
                _flareLevel = 1.0f;
                _flareRecede = 0.0f;
                _flarePulse = Mathf.Max(0.0f, _flarePulse - dt * 3.0f);
                _deckHeat = 1.0f;
                if (_eclipseMix < 0.45f)
                    SetParticlesEmitting(_solarEmberParticles, true);
                else
                    SetParticlesEmitting(_eclipseCoronaParticles, true);
                break;

            case SolarFlareStage.FlareOut:
                _flareFlowTime += dt;
                _flareRecede = Mathf.Min(1.0f, _flareRecede + dt / MathF.Max(0.30f, _flareOutDuration));
                _flarePulse = Mathf.Max(0.0f, _flarePulse - dt * 3.0f);
                if (_targetSolarScorch < 0.05f && _targetZenithBlaze < 0.05f)
                    SetParticlesEmitting(_solarEmberParticles, false);
                if (_flareRecede >= 1.0f)
                {
                    _flareLevel = 0.0f;
                    _flareRecede = 0.0f;
                    _solarFlareStage = SolarFlareStage.Idle;
                }
                break;

            default:
                _flarePulse = Mathf.Max(0.0f, _flarePulse - dt * 2.5f);
                if (_deckHeat > 0.001f)
                    _deckHeat = Mathf.Max(0.0f, _deckHeat - dt * 0.12f);
                break;
        }

        if (_tideHitPulse > 0.001f)
            _tideHitPulse = Mathf.Max(0.0f, _tideHitPulse - dt * 4.2f);
        if (_flareHitPulse > 0.001f)
            _flareHitPulse = Mathf.Max(0.0f, _flareHitPulse - dt * 4.2f);
        if (_strikePulse > 0.001f)
            _strikePulse = Mathf.Max(0.0f, _strikePulse - dt * 2.2f);
        if (_hurtFlash > 0.001f)
            _hurtFlash = Mathf.Max(0.0f, _hurtFlash - dt * 3.2f);
        if (_moonHurtFlash > 0.001f)
            _moonHurtFlash = Mathf.Max(0.0f, _moonHurtFlash - dt * 3.2f);
        if (_sunHurtFlash > 0.001f)
            _sunHurtFlash = Mathf.Max(0.0f, _sunHurtFlash - dt * 3.2f);
        if (_cameraShakeIntensity > 0.001f)
            _cameraShakeIntensity = Mathf.Max(0.0f, _cameraShakeIntensity - dt * 2.8f);

        // Weighty damped-spring orbital recovery after the Moon is knocked off-center by a hit
        if (_moonHurtOffset.LengthSquared() > 1e-8f || _moonHurtVelocity.LengthSquared() > 1e-7f)
        {
            const float stiffness = 78.0f;
            const float damping = 14.5f; // zeta ≈ 0.82 -> punchy knock, smooth ~0.55s gravitational settle
            const float maxSubDt = 1.0f / 60.0f;
            float remaining = dt;
            while (remaining > 1e-5f)
            {
                float step = MathF.Min(remaining, maxSubDt);
                Vector2 accel = -stiffness * _moonHurtOffset - damping * _moonHurtVelocity;
                _moonHurtVelocity += accel * step;
                _moonHurtOffset += _moonHurtVelocity * step;
                remaining -= step;
            }

            if (_moonHurtOffset.LengthSquared() <= 1e-8f && _moonHurtVelocity.LengthSquared() <= 1e-7f)
            {
                _moonHurtOffset = Vector2.Zero;
                _moonHurtVelocity = Vector2.Zero;
            }
        }

        // Live 5-beat Eclipse death finale choreography ("日月解离 · 归序黎明"):
        // runs smoothly through Beats 1–4 into serene Beat 5 morning dawn even after CombatEnded fires,
        // then settles cleanly into the permanent Beat 5 dawn cruise once deathP >= 1.0f.
        if (_eclipseDeathActive && !_detEclipseDeathProgress.HasValue)
        {
            float duration = MathF.Max(0.4f, _eclipseDeathDuration);
            _eclipseDeathElapsed = MathF.Min(_eclipseDeathElapsed + dt, duration);
            float deathP = _eclipseDeathElapsed / duration;
            EclipseDeathFrameState deathState = EvaluateEclipseDeathState(deathP);
            ApplyEclipseDeathToFields(in deathState, applyShake: true);

            if (!_eclipseDeathSplitFxTriggered && deathP >= 0.13f)
            {
                _eclipseDeathSplitFxTriggered = true;
                NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
                NSunAndMoonCelestialVfx.SpawnEclipseUnbindingFinale(
                    this,
                    durationSec: MathF.Max(2.2f, _eclipseDeathDuration * 0.72f));
            }

            if (_combatEndedDuringEclipseDeath && deathP >= 1.0f)
            {
                SettleEclipseDeathAfterCombatEnd();
            }
            return;
        }

        // Dynamic train speed & time-dilation across celestial phases
        if (_dynamicSpeedOverrideTimer > 0.0f)
        {
            _dynamicSpeedOverrideTimer = MathF.Max(0.0f, _dynamicSpeedOverrideTimer - dt);
        }
        else
        {
            (_targetDynamicSpeedScale, _dynamicSpeedRate) = _phase switch
            {
                CelestialPhase.Moon => (_tidalStage is TidalSurgeStage.SurgeIn or TidalSurgeStage.HoldFlood ? 0.76f : 1.00f, 0.85f),
                CelestialPhase.MoonSetting => (0.78f, 0.70f),
                CelestialPhase.DawnRest => (0.62f, 0.65f),
                CelestialPhase.SunRising => (0.95f, 0.75f),
                CelestialPhase.Sun => (_zenithBlazeMix > 0.45f ? 1.45f : 1.18f, 0.90f),
                CelestialPhase.SunDying => (0.28f, 0.95f),
                CelestialPhase.EclipseConverging => (Mathf.Lerp(0.28f, 0.08f, Mathf.SmoothStep(0.0f, 0.85f, Mathf.Clamp(_eclipseConvergenceProgress, 0.0f, 1.0f))), 1.10f),
                CelestialPhase.Eclipse => _isDeathRecovering
                    ? (0.95f, 0.65f)
                    : (_diamondRingPulse > 0.55f ? 0.18f : 0.36f, 0.90f),
                _ => (1.00f, 0.85f),
            };
        }
        if (MathF.Abs(_dynamicSpeedScale - _targetDynamicSpeedScale) > 0.0005f)
            _dynamicSpeedScale = Mathf.MoveToward(_dynamicSpeedScale, _targetDynamicSpeedScale, dt * _dynamicSpeedRate);

        // Convergence & Diamond Ring cinematic zoom push
        float targetZoom = _phase switch
        {
            CelestialPhase.EclipseConverging => 1.0f + 0.052f * MathF.Sin(Mathf.Clamp(_eclipseConvergenceProgress, 0.0f, 1.0f) * MathF.PI),
            CelestialPhase.Eclipse when !_isDeathRecovering && _diamondRingPulse > 0.2f => 1.0f + 0.028f * _diamondRingPulse + 0.014f * _strikePulse,
            _ => 1.0f,
        };
        float zoomRate = _phase == CelestialPhase.EclipseConverging ? 0.28f : 0.22f;
        if (MathF.Abs(_cinematicZoom - targetZoom) > 0.0001f)
            _cinematicZoom = Mathf.MoveToward(_cinematicZoom, targetZoom, dt * zoomRate);

        // Edge vignette breath (idle-culled outside eclipse sequence)
        float targetVignette = _phase switch
        {
            CelestialPhase.SunDying => 0.24f * _eclipseWarningMix,
            CelestialPhase.EclipseConverging => Mathf.Lerp(0.18f, 0.58f, Mathf.SmoothStep(0.0f, 0.92f, Mathf.Clamp(_eclipseConvergenceProgress, 0.0f, 1.0f))),
            CelestialPhase.Eclipse when !_isDeathRecovering => Mathf.Lerp(0.20f, 0.42f, Mathf.Clamp(_diamondRingPulse, 0.0f, 1.0f)),
            _ => 0.0f,
        };
        float vignetteRate = _phase == CelestialPhase.Eclipse && !_isDeathRecovering ? 1.15f : 0.85f;
        if (MathF.Abs(_cinematicVignetteMix - targetVignette) > 0.0005f)
            _cinematicVignetteMix = Mathf.MoveToward(_cinematicVignetteMix, targetVignette, dt * vignetteRate);

        if (!flashTriggeredThisFrame && _cinematicFlashMix > 0.0005f)
            _cinematicFlashMix = Mathf.Max(0.0f, _cinematicFlashMix - dt * _cinematicFlashDecayRate);

        // Live-only telegraph pole avoidance so passing masts gently clear the central Eclipse face
        if (_detTravelOffset == null &&
            ScrollSpeed > 0.0f &&
            (_phase is CelestialPhase.SunDying or CelestialPhase.EclipseConverging || _diamondRingPulse > 0.25f))
        {
            float rawPhase = (0.50f + (_travelOffset + _poleAvoidOffset) * 0.85f) / 0.62f;
            float cell = rawPhase - MathF.Floor(rawPhase);
            if (MathF.Abs(cell - 0.5f) < 0.20f)
                _poleAvoidOffset += dt * 0.22f;
        }
    }

    public void SetDynamicSpeedTarget(float scale, float rate = 1.2f)
    {
        float clampedScale = Mathf.Clamp(scale, 0.0f, 3.0f);
        float clampedRate = MathF.Max(0.05f, rate);
        _targetDynamicSpeedScale = clampedScale;
        _dynamicSpeedRate = clampedRate;
        float delta = MathF.Abs(clampedScale - _dynamicSpeedScale);
        _dynamicSpeedOverrideTimer = Mathf.Clamp(delta / clampedRate + 0.65f, 0.85f, 4.0f);
    }

    public void TriggerDiamondFlash(float peakAlpha = 0.62f, float fadeDurationSec = 0.34f)
    {
        float clampedPeak = Mathf.Clamp(peakAlpha, 0.0f, 1.0f);
        float dur = MathF.Max(0.06f, fadeDurationSec);
        _cinematicFlashMix = MathF.Max(_cinematicFlashMix, clampedPeak);
        _cinematicFlashDecayRate = MathF.Max(0.25f, _cinematicFlashMix / dur);
        ApplyFrameUniforms();
    }

    public void TriggerConvergenceAudioDuck(float duckSeconds = 0.24f)
    {
        if (TestMode.IsOn || _presentationEnded || _combatEndedDuringEclipseDeath || !GodotObject.IsInstanceValid(this) || !IsInsideTree())
            return;

        int busIdx = ResolveDuckAudioBusIndex();
        if (busIdx < 0 || busIdx >= AudioServer.BusCount)
            return;

        if (_hasActiveAudioDuck && _duckedAudioBusIndex != busIdx)
            RestoreDuckedAudioBusImmediate();

        if (_audioDuckTween != null && GodotObject.IsInstanceValid(_audioDuckTween))
            _audioDuckTween.Kill();
        _audioDuckTween = null;

        int instanceGen = ++_audioDuckGeneration;
        int busResetGen = Volatile.Read(ref _busResetGeneration);
        _audioDuckBusResetGen = busResetGen;

        float originalDb = _hasActiveAudioDuck ? _duckedAudioOriginalDb : AudioServer.GetBusVolumeDb(busIdx);
        _duckedAudioBusIndex = busIdx;
        _duckedAudioOriginalDb = originalDb;
        _hasActiveAudioDuck = true;

        float startDb = AudioServer.GetBusVolumeDb(busIdx);
        float targetDuckDb = originalDb - 9.0f;
        float holdSec = MathF.Max(0.06f, duckSeconds);
        float attackSec = MathF.Min(0.10f, holdSec * 0.45f);
        float releaseSec = Mathf.Clamp(holdSec * 1.4f, 0.24f, 0.65f);

        Tween tween = CreateTween();
        _audioDuckTween = tween;
        tween.TweenMethod(
                Callable.From<float>(db => ApplyDuckedBusVolume(busIdx, db, instanceGen, busResetGen)),
                startDb,
                targetDuckDb,
                attackSec)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.Out);
        tween.TweenInterval(holdSec);
        tween.TweenMethod(
                Callable.From<float>(db => ApplyDuckedBusVolume(busIdx, db, instanceGen, busResetGen)),
                targetDuckDb,
                originalDb,
                releaseSec)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        tween.TweenCallback(Callable.From(() => FinishDuckedAudioBusFromTween(instanceGen, busResetGen)));
    }

    private static float ComputeEclipseMixFromConvergence(float convergence)
    {
        return Mathf.SmoothStep(0.28f, 0.95f, Mathf.Clamp(convergence, 0.0f, 1.0f));
    }

    public void AlignStageAndPlayers()
    {
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree() || _presentationEnded)
            return;
        SyncChamberTransform();
    }

    // =========================================================================
    // PHASE 1 — MOON CONTROLS
    // =========================================================================

    public void SetTideStacks(int stacks)
    {
        _targetTideLevel = Mathf.Clamp(stacks / 3.0f, 0.15f, 1.0f);
    }

    public void BeginMoonRise(float durationSec = 2.0f)
    {
        ResetEclipseDeathState();
        _phase = CelestialPhase.Moon;
        _isDeathRecovering = false;
        _dynamicSpeedOverrideTimer = 0.0f;
        ResetMoonHurtRecoil();
        _moonRiseProgress = 0.0f;
        _targetMoonRise = 1.0f;
        _moonRiseSpeed = 1.0f / MathF.Max(0.25f, durationSec);
        ApplyFrameUniforms();
    }

    public void BeginTidalSurge(float surgeInDurationSec = 0.90f)
    {
        _tidalStage = TidalSurgeStage.SurgeIn;
        _tideFloodLevel = 0.01f;
        _tideRecede = 0.0f;
        _tideFlowTime = 0.0f;
        _tideSurgeInDuration = MathF.Max(0.25f, surgeInDurationSec);
        _tidePulse = 0.01f;
        _tideHitPulse = 0.0f;
        _targetFrostChill = 0.0f;
        _moonLuminance = Mathf.Max(_moonLuminance, 1.42f);
        _targetLuminance = 1.08f;
        _luminanceSpeed = 0.75f;
        _cameraShakeIntensity = 0.42f;
        ApplyFrameUniforms();
    }

    public void PulseTidalHit(int hitIndex, int totalHits)
    {
        if (_tidalStage == TidalSurgeStage.Idle)
            _tidalStage = TidalSurgeStage.HoldFlood;
        if (_tidalStage == TidalSurgeStage.SurgeIn)
        {
            _tideFloodLevel = 1.0f;
            _tidalStage = TidalSurgeStage.HoldFlood;
        }

        _tideRecede = 0.0f;
        _tideHitPulse = 1.0f;
        _deckWetness = 1.0f;
        SetParticlesEmitting(_seaSprayParticles, true);
        _cameraShakeIntensity = hitIndex == 0 || hitIndex >= totalHits - 1 ? 0.78f : 0.44f;

        if (hitIndex == 0 || hitIndex >= totalHits - 1)
            NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
        else if (hitIndex % 3 == 0)
            NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);

        ApplyFrameUniforms();
    }

    public void BeginTidalRecede(float durationSec = 1.60f)
    {
        if (_tidalStage == TidalSurgeStage.Idle)
            return;
        _tidalStage = TidalSurgeStage.RecedeOut;
        _tideFloodLevel = Mathf.Max(_tideFloodLevel, 0.95f);
        _tideRecede = MathF.Max(_tideRecede, 0.005f);
        _tideRecedeDuration = MathF.Max(0.35f, durationSec);
        SetParticlesEmitting(_seaSprayParticles, false);
        ApplyFrameUniforms();
    }

    public void SetFrostMoonActive(bool active, bool burstParticles = false)
    {
        _targetFrostChill = active ? 1.0f : 0.0f;
        _frostSpeed = active ? 1.85f : 0.95f;
        if (active)
        {
            _targetBloodMoon = 0.0f;
            _targetLuminance = 1.24f;
            _luminanceSpeed = 1.6f;
            if (burstParticles)
                EmitOneShot(_frostShardParticles, true);
        }
        else if (_targetBloodMoon < 0.05f)
        {
            _targetLuminance = 1.0f;
            _luminanceSpeed = 1.2f;
        }
        ApplyFrameUniforms();
    }

    public void SetBloodMoonState(bool active, float luminance = 2.38f, float transitionSpeed = 2.2f)
    {
        _targetBloodMoon = active ? 1.0f : 0.0f;
        _bloodTransitionSpeed = MathF.Max(0.4f, transitionSpeed);
        _targetLuminance = active ? Mathf.Clamp(luminance, 1.4f, 2.8f) : 1.0f;
        _luminanceSpeed = MathF.Max(0.5f, transitionSpeed * 1.2f);
        if (active)
        {
            _targetFrostChill = 0.0f;
            SetParticlesEmitting(_bloodEmberParticles, true);
        }
        else
        {
            SetParticlesEmitting(_bloodEmberParticles, false);
        }
        ApplyFrameUniforms();
    }

    public void PulseBloodMoonStrike(float peakLuminance = 2.82f)
    {
        _moonLuminance = Mathf.Max(_moonLuminance, peakLuminance);
        _strikePulse = 1.0f;
        _cameraShakeIntensity = 0.88f;
        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
        ApplyFrameUniforms();
    }

    public void PulseLunarCast(float luminance = 1.42f)
    {
        _moonLuminance = Mathf.Max(_moonLuminance, luminance);
        _targetLuminance = 1.0f;
        _luminanceSpeed = 1.35f;
        ApplyFrameUniforms();
    }

    public void PlayMoonHurt(float intensity = 1.0f)
    {
        float scale = Mathf.Clamp(intensity, 0.5f, 1.5f);
        _hurtFlash = 0.0f;
        _moonHurtFlash = 1.0f;
        TriggerMoonHurtRecoil(baseAmplitude: 0.020f * scale, maxAmplitude: 0.030f);
        ApplyFrameUniforms();
    }

    public void BeginMoonSinkDeath(float durationSec = 2.1f)
    {
        _targetMoonRise = 0.0f;
        _moonRiseSpeed = 1.0f / MathF.Max(0.3f, durationSec);
        _targetBloodMoon = 0.0f;
        _targetFrostChill = 0.0f;
        _targetLuminance = 0.85f;
        SetParticlesEmitting(_bloodEmberParticles, false);
        ApplyFrameUniforms();
    }

    // =========================================================================
    // PHASE TRANSITION (IMMEDIATE MOONSET -> DAWN TWILIGHT -> COLOSSAL SUN RISE)
    // =========================================================================

    /// <summary>
    /// Beat 1 (on Moon defeat): Immediately sinks the Moon gracefully beneath the ocean horizon
    /// while ushering in serene violet-rose pre-dawn twilight!
    /// </summary>
    public void BeginMoonSetToDawn(float durationSec = 2.1f)
    {
        _phase = CelestialPhase.MoonSetting;
        _isDeathRecovering = false;
        _dynamicSpeedOverrideTimer = 0.0f;
        ResetMoonHurtRecoil();
        _targetMoonRise = 0.0f;
        float clampedDur = MathF.Max(0.3f, durationSec);
        _moonRiseSpeed = MathF.Max(_moonRiseProgress, 0.001f) / clampedDur;
        _targetBloodMoon = 0.0f;
        _targetFrostChill = 0.0f;
        _targetLuminance = 0.88f;
        _targetTideLevel = 0.15f;
        _targetDawnProgress = MathF.Max(_targetDawnProgress, 0.68f);
        _dawnSpeed = MathF.Max(0.20f, (_targetDawnProgress - _dawnProgress) / MathF.Max(0.4f, durationSec));
        SetParticlesEmitting(_bloodEmberParticles, false);
        SetParticlesEmitting(_seaSprayParticles, false);
        ApplyFrameUniforms();
    }

    /// <summary>
    /// Smoothly accelerates an in-progress Moonset so the Moon always visibly slips beneath the ocean
    /// horizon before <see cref="BeginSunRise"/> starts if the player ends their turn mid-descent.
    /// Returns the estimated remaining descent time in seconds (<c>0</c> if already below horizon).
    /// </summary>
    public float AccelerateMoonSetToHorizon(float maxDurationSec = 1.05f)
    {
        if (_moonRiseProgress <= 0.005f)
        {
            _moonRiseProgress = 0.0f;
            _targetMoonRise = 0.0f;
            if (_phase == CelestialPhase.MoonSetting)
                _phase = CelestialPhase.DawnRest;
            ApplyFrameUniforms();
            return 0.0f;
        }

        _phase = CelestialPhase.MoonSetting;
        _isDeathRecovering = false;
        _dynamicSpeedOverrideTimer = 0.0f;
        _targetMoonRise = 0.0f;

        float currentSpeed = MathF.Max(_moonRiseSpeed, 0.35f);
        float currentRemaining = _moonRiseProgress / currentSpeed;
        float clampedMax = MathF.Max(0.22f, maxDurationSec);
        float targetRemaining = MathF.Min(currentRemaining, clampedMax);
        targetRemaining = MathF.Max(targetRemaining, MathF.Min(0.22f, currentRemaining));

        _moonRiseSpeed = _moonRiseProgress / MathF.Max(0.05f, targetRemaining);
        _targetDawnProgress = MathF.Max(_targetDawnProgress, 0.72f);
        if (_targetDawnProgress > _dawnProgress)
            _dawnSpeed = MathF.Max(_dawnSpeed, (_targetDawnProgress - _dawnProgress) / MathF.Max(0.20f, targetRemaining));

        ApplyFrameUniforms();
        return targetRemaining;
    }

    /// <summary>
    /// Warms the empty coastal horizon from pre-dawn violet into golden crepuscular dawn rays
    /// (reached if Moon fell during an enemy turn, e.g. via Thorns, before next enemy turn's Sunrise).
    /// </summary>
    public void AdvanceDawnGlow(float durationSec = 1.8f)
    {
        _isDeathRecovering = false;
        _dynamicSpeedOverrideTimer = 0.0f;
        _targetMoonRise = 0.0f;
        if (_moonRiseProgress <= 0.005f)
        {
            _phase = CelestialPhase.DawnRest;
            _moonRiseProgress = 0.0f;
        }
        else
        {
            _phase = CelestialPhase.MoonSetting;
            _moonRiseSpeed = MathF.Max(_moonRiseSpeed, _moonRiseProgress / MathF.Max(0.35f, durationSec * 0.65f));
        }
        _targetDawnProgress = 1.0f;
        _dawnSpeed = MathF.Max(0.25f, (1.0f - _dawnProgress) / MathF.Max(0.4f, durationSec));
        ApplyFrameUniforms();
    }

    /// <summary>
    /// Beat 2 (next enemy turn): Slowly raises the even more colossal 3D rotating Sun from beneath the sunlit ocean horizon!
    /// </summary>
    public void BeginSunRise(float durationSec = 2.8f)
    {
        ResetEclipseDeathState();
        _phase = CelestialPhase.SunRising;
        _isDeathRecovering = false;
        _dynamicSpeedOverrideTimer = 0.0f;
        ResetMoonHurtRecoil();
        _moonRiseProgress = 0.0f;
        _targetMoonRise = 0.0f;
        _targetBloodMoon = 0.0f;
        _targetFrostChill = 0.0f;
        if (_dawnProgress < 0.40f)
            _dawnProgress = 0.72f;
        _targetDawnProgress = 1.0f;
        _dawnSpeed = MathF.Max(0.65f, (1.0f - _dawnProgress) / MathF.Max(0.35f, durationSec * 0.40f));
        _sunRiseProgress = 0.0f;
        _targetSunRise = 1.0f;
        _sunRiseSpeed = 1.0f / MathF.Max(0.35f, durationSec);
        _targetSunDaylight = 1.0f;
        _sunDaylightSpeed = 1.0f / MathF.Max(0.35f, durationSec * 0.92f);
        _sunLuminance = 1.05f;
        _targetSunLuminance = 1.05f;
        SetParticlesEmitting(_bloodEmberParticles, false);
        SetParticlesEmitting(_seaSprayParticles, false);
        ApplyFrameUniforms();
    }

    // =========================================================================
    // PHASE 2 — COLOSSAL SUN CONTROLS
    // =========================================================================

    public void SetSolarCoronaStacks(int stacks)
    {
        float coronaLevel = Mathf.Clamp(stacks / 3.0f, 0.15f, 1.0f);
        if (_targetZenithBlaze < 0.05f && _targetSolarScorch < 0.05f && _phase < CelestialPhase.SunDying)
        {
            _targetSunLuminance = 1.0f + (coronaLevel - 0.33f) * 0.24f;
            _sunLuminanceSpeed = 0.9f;
        }
    }

    public void BeginSolarProminence(float flareInDurationSec = 0.78f)
    {
        _solarFlareStage = SolarFlareStage.FlareIn;
        _flareLevel = 0.01f;
        _flareRecede = 0.0f;
        _flareFlowTime = 0.0f;
        _flareInDuration = MathF.Max(0.25f, flareInDurationSec);
        _flarePulse = 0.01f;
        _flareHitPulse = 0.0f;
        _targetSolarScorch = 0.0f;
        _sunLuminance = Mathf.Max(_sunLuminance, 1.52f);
        _targetSunLuminance = 1.18f;
        _sunLuminanceSpeed = 0.85f;
        _cameraShakeIntensity = 0.48f;
        ApplyFrameUniforms();
    }

    public void PulseSolarHit(int hitIndex, int totalHits)
    {
        if (_solarFlareStage == SolarFlareStage.Idle)
            _solarFlareStage = SolarFlareStage.HoldFlare;
        if (_solarFlareStage == SolarFlareStage.FlareIn)
        {
            _flareLevel = 1.0f;
            _solarFlareStage = SolarFlareStage.HoldFlare;
        }

        _flareRecede = 0.0f;
        _flareHitPulse = 1.0f;
        _deckHeat = 1.0f;
        SetParticlesEmitting(_solarEmberParticles, true);
        _cameraShakeIntensity = hitIndex == 0 || hitIndex >= totalHits - 1 ? 0.82f : 0.50f;

        if (hitIndex == 0 || hitIndex >= totalHits - 1)
            NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
        else if (hitIndex % 2 == 0)
            NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);

        ApplyFrameUniforms();
    }

    public void BeginSolarProminenceEnd(float durationSec = 1.40f)
    {
        if (_solarFlareStage == SolarFlareStage.Idle)
            return;
        _solarFlareStage = SolarFlareStage.FlareOut;
        _flareLevel = Mathf.Max(_flareLevel, 0.95f);
        _flareRecede = MathF.Max(_flareRecede, 0.005f);
        _flareOutDuration = MathF.Max(0.35f, durationSec);
        if (_targetSolarScorch < 0.05f && _targetZenithBlaze < 0.05f)
            SetParticlesEmitting(_solarEmberParticles, false);
        ApplyFrameUniforms();
    }

    public void SetScorchHaloActive(bool active, bool burstEmbers = false)
    {
        _targetSolarScorch = active ? 1.0f : 0.0f;
        _solarScorchSpeed = active ? 1.85f : 1.05f;
        if (active)
        {
            _targetZenithBlaze = 0.0f;
            _targetSunLuminance = 1.32f;
            _sunLuminanceSpeed = 1.6f;
            if (burstEmbers)
                SetParticlesEmitting(_solarEmberParticles, true);
        }
        else if (_targetZenithBlaze < 0.05f)
        {
            _targetSunLuminance = 1.0f;
            _sunLuminanceSpeed = 1.2f;
            if (_solarFlareStage == SolarFlareStage.Idle)
                SetParticlesEmitting(_solarEmberParticles, false);
        }
        ApplyFrameUniforms();
    }

    public void SetZenithBlazeState(bool active, float luminance = 2.65f, float transitionSpeed = 2.2f)
    {
        _targetZenithBlaze = active ? 1.0f : 0.0f;
        _zenithSpeed = MathF.Max(0.4f, transitionSpeed);
        _targetSunLuminance = active ? Mathf.Clamp(luminance, 1.4f, 3.1f) : 1.0f;
        _sunLuminanceSpeed = MathF.Max(0.5f, transitionSpeed * 1.2f);
        if (active)
        {
            _targetSolarScorch = 0.0f;
            SetParticlesEmitting(_solarEmberParticles, true);
        }
        else if (_solarFlareStage == SolarFlareStage.Idle && _targetSolarScorch < 0.05f)
        {
            SetParticlesEmitting(_solarEmberParticles, false);
        }
        ApplyFrameUniforms();
    }

    public void PulseZenithStrike(float peakLuminance = 3.05f)
    {
        _sunLuminance = Mathf.Max(_sunLuminance, peakLuminance);
        _strikePulse = 1.0f;
        _cameraShakeIntensity = 0.92f;
        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
        ApplyFrameUniforms();
    }

    public void PulseSolarCast(float luminance = 1.42f)
    {
        _sunLuminance = Mathf.Max(_sunLuminance, luminance);
        _targetSunLuminance = 1.05f;
        _sunLuminanceSpeed = 1.35f;
        ApplyFrameUniforms();
    }

    public void PlaySunHurt()
    {
        _hurtFlash = 0.0f;
        _sunHurtFlash = 1.0f;
        ApplyFrameUniforms();
    }

    public void BeginSunDeathFade(float durationSec = 2.0f)
    {
        _targetSunRise = 0.0f;
        _sunRiseSpeed = 1.0f / MathF.Max(0.35f, durationSec);
        _targetSunDaylight = 0.25f;
        _sunDaylightSpeed = 0.45f;
        _targetZenithBlaze = 0.0f;
        _targetSolarScorch = 0.0f;
        _targetSunLuminance = 0.72f;
        SetParticlesEmitting(_solarEmberParticles, false);
        ApplyFrameUniforms();
    }

    // =========================================================================
    // PHASE 3 — TOTAL SOLAR ECLIPSE (“日食”) CONVERGENCE & SYZYGY CONTROLS
    // =========================================================================

    /// <summary>
    /// Beat 1 (when Sun hits 0 HP): Sun dips subtly (0.152 -> 0.164), harsh white-gold luminance dims to brooding dark amber,
    /// eerie cold silver-blue glow surfaces beneath the ocean horizon, and zenith sky bruises twilight indigo-violet.
    /// </summary>
    public void BeginEclipseWarning(float durationSec = 1.4f)
    {
        _phase = CelestialPhase.SunDying;
        _isDeathRecovering = false;
        _dynamicSpeedOverrideTimer = 0.0f;
        float dur = MathF.Max(0.25f, durationSec);
        _targetEclipseWarning = 1.0f;
        _eclipseWarningSpeed = 1.0f / dur;
        _targetZenithBlaze = 0.0f;
        _targetSolarScorch = 0.0f;
        _targetSunLuminance = 0.82f;
        _sunLuminanceSpeed = 1.15f / dur;
        _targetSunDaylight = 0.88f;
        _sunDaylightSpeed = 0.35f;
        if (_solarFlareStage != SolarFlareStage.Idle)
        {
            _solarFlareStage = SolarFlareStage.FlareOut;
            _flareRecede = MathF.Max(_flareRecede, 0.005f);
            _flareOutDuration = MathF.Min(dur, 0.75f);
        }
        SetParticlesEmitting(_solarEmberParticles, false);
        _cameraShakeIntensity = MathF.Max(_cameraShakeIntensity, 0.38f);
        ApplyFrameUniforms();
    }

    /// <summary>
    /// Beat 2 (next enemy turn): Sun lowers slightly (0.152 -> 0.186, r 0.174 -> 0.166) while the Moon rises slowly
    /// from beneath the sea (0.455 -> 0.186, r 0.130 -> 0.160) to merge in front of the Sun into Total Solar Eclipse!
    /// </summary>
    public void BeginEclipseConvergence(float durationSec = 3.6f)
    {
        ResetEclipseDeathState();
        _phase = CelestialPhase.EclipseConverging;
        _isDeathRecovering = false;
        _autoDiamondFlashFired = false;
        ResetMoonHurtRecoil();
        _dynamicSpeedOverrideTimer = 0.0f;
        float dur = MathF.Max(0.4f, durationSec);
        _eclipseConvergenceProgress = 0.0f;
        _targetEclipseConvergence = 1.0f;
        _eclipseConvergenceSpeed = 1.0f / dur;

        _moonRiseProgress = 0.0f;
        _targetMoonRise = 1.0f;
        _moonRiseSpeed = 1.0f / dur;

        _sunRiseProgress = Mathf.Max(_sunRiseProgress, 1.0f);
        _targetSunRise = 1.0f;
        _targetDawnProgress = 1.0f;
        _targetSunDaylight = 1.0f;
        _sunDaylightSpeed = 0.8f;

        _targetEclipseWarning = 0.0f;
        _eclipseWarningSpeed = 0.45f / dur;
        _targetBloodMoon = 0.0f;
        _targetFrostChill = 0.0f;
        _targetZenithBlaze = 0.0f;
        _targetSolarScorch = 0.0f;
        _targetEclipseMelt = 0.0f;
        _targetDiamondRingPulse = 0.0f;

        _targetLuminance = 1.0f;
        _targetSunLuminance = 1.05f;
        _sunLuminanceSpeed = 0.8f;
        _cameraShakeIntensity = MathF.Max(_cameraShakeIntensity, 0.36f);

        SetParticlesEmitting(_bloodEmberParticles, false);
        SetParticlesEmitting(_solarEmberParticles, false);
        SetParticlesEmitting(_seaSprayParticles, false);
        ApplyFrameUniforms();
    }

    public void SetSyzygyCoronaStacks(int stacks)
    {
        _targetSyzygyLevel = Mathf.Clamp(stacks / 3.0f, 0.15f, 1.0f);
        if (_phase == CelestialPhase.Eclipse && _targetDiamondRingPulse < 0.05f && _targetEclipseMelt < 0.05f)
        {
            _targetSunLuminance = 1.02f + (_targetSyzygyLevel - 0.33f) * 0.32f;
            _sunLuminanceSpeed = 0.9f;
        }
    }

    public void SetEclipseMeltActive(bool active, bool burstParticles = false)
    {
        _targetEclipseMelt = active ? 1.0f : 0.0f;
        _eclipseMeltSpeed = active ? 1.85f : 1.05f;
        if (active)
        {
            _targetDiamondRingPulse = 0.0f;
            _targetSunLuminance = 1.34f;
            _sunLuminanceSpeed = 1.6f;
            SetParticlesEmitting(_eclipseCoronaParticles, true);
            if (burstParticles)
                _cameraShakeIntensity = MathF.Max(_cameraShakeIntensity, 0.30f);
        }
        else if (_targetDiamondRingPulse < 0.05f)
        {
            _targetSunLuminance = 1.02f + (_targetSyzygyLevel - 0.33f) * 0.32f;
            _sunLuminanceSpeed = 1.2f;
        }
        ApplyFrameUniforms();
    }

    public void BeginEclipseMaelstrom(float surgeInDurationSec = 0.85f)
    {
        float dur = MathF.Max(0.25f, surgeInDurationSec);
        _tidalStage = TidalSurgeStage.SurgeIn;
        _tideFloodLevel = 0.01f;
        _tideRecede = 0.0f;
        _tideFlowTime = 0.0f;
        _tideSurgeInDuration = dur;
        _tidePulse = 0.01f;
        _tideHitPulse = 0.0f;

        _solarFlareStage = SolarFlareStage.FlareIn;
        _flareLevel = 0.01f;
        _flareRecede = 0.0f;
        _flareFlowTime = 0.0f;
        _flareInDuration = MathF.Max(0.25f, dur * 0.92f);
        _flarePulse = 0.01f;
        _flareHitPulse = 0.0f;

        _targetEclipseMelt = 0.0f;
        _sunLuminance = Mathf.Max(_sunLuminance, 1.56f);
        _targetSunLuminance = 1.24f;
        _sunLuminanceSpeed = 0.85f;
        _cameraShakeIntensity = 0.56f;
        SetParticlesEmitting(_eclipseCoronaParticles, true);
        ApplyFrameUniforms();
    }

    public void PulseEclipseMaelstromHit(int hitIndex, int totalHits)
    {
        if (_tidalStage == TidalSurgeStage.Idle)
            _tidalStage = TidalSurgeStage.HoldFlood;
        if (_tidalStage == TidalSurgeStage.SurgeIn)
        {
            _tideFloodLevel = 1.0f;
            _tidalStage = TidalSurgeStage.HoldFlood;
        }
        if (_solarFlareStage == SolarFlareStage.Idle)
            _solarFlareStage = SolarFlareStage.HoldFlare;
        if (_solarFlareStage == SolarFlareStage.FlareIn)
        {
            _flareLevel = 1.0f;
            _solarFlareStage = SolarFlareStage.HoldFlare;
        }

        _tideRecede = 0.0f;
        _tideHitPulse = 1.0f;
        _deckWetness = 1.0f;

        _flareRecede = 0.0f;
        _flareHitPulse = 1.0f;
        _deckHeat = 0.78f;

        SetParticlesEmitting(_seaSprayParticles, true);
        SetParticlesEmitting(_eclipseCoronaParticles, true);
        _cameraShakeIntensity = hitIndex == 0 || hitIndex >= totalHits - 1 ? 0.86f : 0.52f;

        if (hitIndex == 0 || hitIndex >= totalHits - 1)
            NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
        else if (hitIndex % 2 == 0)
            NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);

        ApplyFrameUniforms();
    }

    public void BeginEclipseMaelstromEnd(float durationSec = 1.45f)
    {
        float dur = MathF.Max(0.35f, durationSec);
        if (_tidalStage != TidalSurgeStage.Idle)
        {
            _tidalStage = TidalSurgeStage.RecedeOut;
            _tideFloodLevel = Mathf.Max(_tideFloodLevel, 0.95f);
            _tideRecede = MathF.Max(_tideRecede, 0.005f);
            _tideRecedeDuration = dur;
        }
        if (_solarFlareStage != SolarFlareStage.Idle)
        {
            _solarFlareStage = SolarFlareStage.FlareOut;
            _flareLevel = Mathf.Max(_flareLevel, 0.95f);
            _flareRecede = MathF.Max(_flareRecede, 0.005f);
            _flareOutDuration = MathF.Max(0.35f, dur * 0.92f);
        }
        SetParticlesEmitting(_seaSprayParticles, false);
        SetParticlesEmitting(_solarEmberParticles, false);
        ApplyFrameUniforms();
    }

    public void SetDiamondRingState(bool active, float luminance = 2.65f, float transitionSpeed = 2.2f)
    {
        _targetDiamondRingPulse = active ? 1.0f : 0.0f;
        _diamondRingSpeed = MathF.Max(0.4f, transitionSpeed);
        _targetSunLuminance = active
            ? Mathf.Clamp(luminance, 1.4f, 3.3f)
            : 1.02f + (_targetSyzygyLevel - 0.33f) * 0.32f;
        _sunLuminanceSpeed = MathF.Max(0.5f, transitionSpeed * 1.2f);
        if (active)
        {
            _targetEclipseMelt = 0.0f;
            SetParticlesEmitting(_eclipseCoronaParticles, true);
        }
        ApplyFrameUniforms();
    }

    public void PulseDiamondRingStrike(float peakLuminance = 3.15f)
    {
        _sunLuminance = Mathf.Max(_sunLuminance, peakLuminance);
        _diamondRingPulse = Mathf.Max(_diamondRingPulse, 1.0f);
        _strikePulse = 1.0f;
        _cameraShakeIntensity = 0.96f;
        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
        ApplyFrameUniforms();
    }

    public void PulseEclipseCast(float luminance = 1.55f)
    {
        _sunLuminance = Mathf.Max(_sunLuminance, luminance);
        _targetSunLuminance = 1.04f + (_targetSyzygyLevel - 0.33f) * 0.30f;
        _sunLuminanceSpeed = 1.35f;
        _diamondRingPulse = Mathf.Max(_diamondRingPulse, 0.38f);
        ApplyFrameUniforms();
    }

    public void PlayEclipseHurt(float intensity = 1.0f)
    {
        float scale = Mathf.Clamp(intensity, 0.5f, 1.5f);
        // Keep the eclipsing black Moon pitch-black (no circular lavender hurt ripple over the obsidian disk),
        // while flashing the exposed golden solar crescent & directional Baily's Beads glint white-hot as the Moon recoils!
        _hurtFlash = 0.0f;
        _moonHurtFlash = 0.0f;
        _sunHurtFlash = 1.0f;
        TriggerMoonHurtRecoil(baseAmplitude: 0.025f * scale, maxAmplitude: 0.038f);
        ApplyFrameUniforms();
    }

    private float NextVisualRecoilUnit()
    {
        uint x = _moonHurtVisualSeed ^ (uint)(Time.GetTicksUsec() & 0xFFFFFFFFUL);
        x += 0x9E3779B9u;
        x = (x ^ (x >> 16)) * 0x85EBCA6Bu;
        x = (x ^ (x >> 13)) * 0xC2B2AE35u;
        x ^= x >> 16;
        _moonHurtVisualSeed = x;
        return (x & 0x00FFFFFFu) / 16777216.0f;
    }

    private void TriggerMoonHurtRecoil(float baseAmplitude, float maxAmplitude, float? explicitAngleRad = null)
    {
        float angle;
        if (explicitAngleRad.HasValue)
        {
            angle = explicitAngleRad.Value;
        }
        else if (_hasLastMoonHurtAngle && _moonHurtOffset.LengthSquared() > 0.000016f)
        {
            // Rapid multi-hit: pick a fresh visual-only direction (75°..285° from previous) without touching RunState RNG!
            float deltaAngle = NextVisualRecoilUnit() * (210.0f * MathF.PI / 180.0f) + (75.0f * MathF.PI / 180.0f);
            angle = (_lastMoonHurtAngle + deltaAngle) % MathF.Tau;
        }
        else
        {
            angle = NextVisualRecoilUnit() * MathF.Tau;
        }

        _lastMoonHurtAngle = angle;
        _hasLastMoonHurtAngle = true;
        Vector2 dir = new(MathF.Cos(angle), MathF.Sin(angle));

        // Immediate hit-frame jolt (46%) + outward impulse velocity so the Moon swings swiftly to apex (~75ms)
        // then smoothly springs back into exact orbital alignment (~0.55s).
        _moonHurtOffset += dir * (baseAmplitude * 0.46f);
        _moonHurtVelocity = _moonHurtVelocity * 0.35f + dir * (baseAmplitude * 9.0f);

        float lenSq = _moonHurtOffset.LengthSquared();
        if (lenSq > maxAmplitude * maxAmplitude)
            _moonHurtOffset *= maxAmplitude / MathF.Sqrt(lenSq);
    }

    private void ResetMoonHurtRecoil()
    {
        _moonHurtOffset = Vector2.Zero;
        _moonHurtVelocity = Vector2.Zero;
        _detMoonHurtOffset = null;
        _hasLastMoonHurtAngle = false;
    }

    private void ResetEclipseDeathState()
    {
        _eclipseDeathActive = false;
        _eclipseDeathElapsed = 0f;
        _eclipseDeathSplitFxTriggered = false;
        _combatEndedDuringEclipseDeath = false;
        _eclipseDeathDawnSettled = false;
        _detEclipseDeathProgress = null;
    }

    private static EclipseDeathFrameState EvaluateEclipseDeathState(float rawProgress)
    {
        float p = MathF.Max(0.0f, rawProgress);

        // Beat 1 · 失衡骤停 (p ∈ [0.00, 0.13], 0.00–0.55s)
        if (p < 0.13f)
        {
            float t1 = Mathf.Clamp(p / 0.13f, 0.0f, 1.0f);
            float t1Sq = t1 * t1;
            float shudderR = Mathf.Lerp(0.005f, 0.022f, t1);
            float angA = t1 * MathF.Tau * 4.5f;
            float angB = t1 * MathF.Tau * 9.5f + 0.7f;
            float harmonicW = 1.0f - Mathf.SmoothStep(0.82f, 1.0f, t1);
            Vector2 shudderDir = new(
                MathF.Cos(angA) * (1.0f - 0.28f * harmonicW) + MathF.Cos(angB) * (0.28f * harmonicW),
                MathF.Sin(angA) * (1.0f - 0.28f * harmonicW) + MathF.Sin(angB) * (0.28f * harmonicW));
            Vector2 moonCenter = new Vector2(0.50f, EclipseCenterY) + (shudderDir * shudderR) / CelestialAspect;
            Color tint1 = new Color(0.74f, 0.74f, 0.88f, 1.0f).Lerp(new Color(0.86f, 0.82f, 0.87f, 1.0f), t1Sq);

            return new EclipseDeathFrameState(
                MoonRise: 1.0f,
                SunRise: 1.0f,
                MoonCenterUv: moonCenter,
                SunCenterUv: new Vector2(0.50f, EclipseCenterY),
                MoonRadiusY: EclipseMoonRadiusY,
                SunRadiusY: EclipseSunRadiusY,
                MoonLuminance: 1.0f,
                SunLuminance: Mathf.Lerp(1.22f, 1.98f, t1Sq),
                EclipseMix: 1.0f,
                EclipseWarning: 0.0f,
                DiamondRingPulse: Mathf.Lerp(0.0f, 0.42f, t1Sq),
                SyzygyLevel: Mathf.Lerp(0.75f, 1.0f, t1),
                EclipseMelt: 0.0f,
                DawnProgress: 1.0f,
                SunDaylightMix: 0.28f,
                StrikePulse: 0.0f,
                TrainSpeedScale: 0.04f,
                Zoom: Mathf.Lerp(1.00f, 1.046f, t1),
                Vignette: Mathf.Lerp(0.20f, 0.44f, t1),
                Flash: 0.0f,
                Tremor: Mathf.Lerp(0.32f, 0.74f, t1),
                AllyTint: tint1,
                SconceAlphaScale: 1.0f);
        }

        // Beat 2 · 日月撕裂 (p ∈ [0.13, 0.39], 0.55–1.65s)
        if (p < 0.39f)
        {
            float t2 = (p - 0.13f) / 0.26f;
            float ease = 1.0f - MathF.Pow(1.0f - t2, 3.2f);
            float arcSin = MathF.Sin(t2 * MathF.PI);
            float moonX = Mathf.Lerp(0.50f, 0.315f, ease);
            float moonY = Mathf.Lerp(EclipseCenterY, 0.156f, ease) - arcSin * 0.018f;
            float sunX = Mathf.Lerp(0.50f, 0.685f, ease);
            float sunY = Mathf.Lerp(EclipseCenterY, 0.156f, ease) - arcSin * 0.014f;
            float flash = MathF.Exp(-t2 * 6.5f) * 0.62f;
            float tremor = 0.85f * MathF.Exp(-t2 * 4.2f) * (1.0f - Mathf.SmoothStep(0.85f, 1.0f, t2));
            Color tint2 = new Color(0.86f, 0.82f, 0.87f, 1.0f).Lerp(new Color(0.96f, 0.94f, 0.93f, 1.0f), ease);

            return new EclipseDeathFrameState(
                MoonRise: 1.0f,
                SunRise: 1.0f,
                MoonCenterUv: new Vector2(moonX, moonY),
                SunCenterUv: new Vector2(sunX, sunY),
                MoonRadiusY: Mathf.Lerp(EclipseMoonRadiusY, 0.138f, ease),
                SunRadiusY: Mathf.Lerp(EclipseSunRadiusY, 0.158f, ease),
                MoonLuminance: Mathf.Lerp(1.0f, 1.32f, ease),
                SunLuminance: Mathf.Lerp(2.25f, 1.24f, ease),
                EclipseMix: 1.0f - Mathf.SmoothStep(0.06f, 0.72f, t2),
                EclipseWarning: 0.0f,
                DiamondRingPulse: (1.0f - Mathf.SmoothStep(0.0f, 0.36f, t2)) * 0.55f,
                SyzygyLevel: Mathf.Lerp(1.0f, 0.0f, ease),
                EclipseMelt: 0.0f,
                DawnProgress: 1.0f,
                SunDaylightMix: Mathf.Lerp(0.28f, 0.34f, ease),
                StrikePulse: 0.0f,
                TrainSpeedScale: 0.04f,
                Zoom: Mathf.Lerp(1.046f, 1.032f, t2 * t2),
                Vignette: Mathf.Lerp(0.44f, 0.26f, t2),
                Flash: flash,
                Tremor: tremor,
                AllyTint: tint2,
                SconceAlphaScale: Mathf.Lerp(1.0f, 0.78f, ease));
        }

        // Beat 3 · 双星共悬一瞬 (p ∈ [0.39, 0.55], 1.65–2.30s)
        if (p < 0.55f)
        {
            float t3 = (p - 0.39f) / 0.16f;
            float floatY = MathF.Sin(t3 * MathF.PI) * 0.0045f;
            Color tint3 = new Color(0.96f, 0.94f, 0.93f, 1.0f).Lerp(new Color(0.99f, 0.97f, 0.95f, 1.0f), t3);

            return new EclipseDeathFrameState(
                MoonRise: 1.0f,
                SunRise: 1.0f,
                MoonCenterUv: new Vector2(Mathf.Lerp(0.315f, 0.305f, t3), 0.156f - floatY),
                SunCenterUv: new Vector2(Mathf.Lerp(0.685f, 0.695f, t3), 0.156f - floatY * 0.85f),
                MoonRadiusY: 0.138f,
                SunRadiusY: 0.158f,
                MoonLuminance: Mathf.Lerp(1.32f, 1.28f, t3),
                SunLuminance: Mathf.Lerp(1.24f, 1.20f, t3),
                EclipseMix: 0.0f,
                EclipseWarning: 0.0f,
                DiamondRingPulse: 0.0f,
                SyzygyLevel: 0.0f,
                EclipseMelt: 0.0f,
                DawnProgress: 1.0f,
                SunDaylightMix: Mathf.Lerp(0.34f, 0.40f, t3),
                StrikePulse: 0.0f,
                TrainSpeedScale: Mathf.Lerp(0.04f, 0.24f, t3),
                Zoom: Mathf.Lerp(1.032f, 1.014f, t3),
                Vignette: Mathf.Lerp(0.26f, 0.12f, t3),
                Flash: 0.0f,
                Tremor: 0.0f,
                AllyTint: tint3,
                SconceAlphaScale: Mathf.Lerp(0.78f, 0.65f, t3));
        }

        // Beat 4 · 温柔归海 (p ∈ [0.55, 0.91], 2.30–3.82s)
        if (p < 0.91f)
        {
            float t4 = (p - 0.55f) / 0.36f;
            float sinkEase = t4 * t4 * (3.0f - 2.0f * t4);
            float riseRemain = 1.0f - sinkEase;
            Color tint4 = new Color(0.99f, 0.97f, 0.95f, 1.0f).Lerp(Colors.White, sinkEase);

            return new EclipseDeathFrameState(
                MoonRise: riseRemain,
                SunRise: riseRemain,
                MoonCenterUv: new Vector2(Mathf.Lerp(0.305f, 0.282f, sinkEase), Mathf.Lerp(0.156f, SubmergedMoonY, sinkEase)),
                SunCenterUv: new Vector2(Mathf.Lerp(0.695f, 0.718f, sinkEase), Mathf.Lerp(0.156f, SubmergedSunY, sinkEase)),
                MoonRadiusY: 0.138f,
                SunRadiusY: 0.158f,
                MoonLuminance: Mathf.Lerp(1.28f, 0.96f, sinkEase),
                SunLuminance: Mathf.Lerp(1.20f, 0.94f, sinkEase),
                EclipseMix: 0.0f,
                EclipseWarning: 0.0f,
                DiamondRingPulse: 0.0f,
                SyzygyLevel: 0.0f,
                EclipseMelt: 0.0f,
                DawnProgress: 1.0f,
                SunDaylightMix: Mathf.Lerp(0.40f, 0.54f, sinkEase),
                StrikePulse: 0.0f,
                TrainSpeedScale: Mathf.Lerp(0.24f, 0.80f, sinkEase),
                Zoom: Mathf.Lerp(1.014f, 1.00f, sinkEase),
                Vignette: Mathf.Lerp(0.12f, 0.0f, sinkEase),
                Flash: 0.0f,
                Tremor: 0.0f,
                AllyTint: tint4,
                SconceAlphaScale: Mathf.Lerp(0.65f, 0.38f, sinkEase));
        }

        // Beat 5 · 澄明海天与列车复行 (p >= 0.91, 3.82–4.20s+ serene permanent dawn aftermath)
        float t5 = Mathf.Clamp((p - 0.91f) / 0.09f, 0.0f, 1.0f);
        float t5Ease = t5 * t5 * (3.0f - 2.0f * t5);

        return new EclipseDeathFrameState(
            MoonRise: 0.0f,
            SunRise: 0.0f,
            MoonCenterUv: new Vector2(0.282f, SubmergedMoonY),
            SunCenterUv: new Vector2(0.718f, SubmergedSunY),
            MoonRadiusY: 0.138f,
            SunRadiusY: 0.158f,
            MoonLuminance: 0.96f,
            SunLuminance: 0.94f,
            EclipseMix: 0.0f,
            EclipseWarning: 0.0f,
            DiamondRingPulse: 0.0f,
            SyzygyLevel: 0.0f,
            EclipseMelt: 0.0f,
            DawnProgress: Mathf.Lerp(1.0f, 0.86f, t5),
            SunDaylightMix: Mathf.Lerp(0.54f, 0.50f, t5),
            StrikePulse: 0.0f,
            TrainSpeedScale: Mathf.Lerp(0.80f, 0.95f, t5Ease),
            Zoom: 1.00f,
            Vignette: 0.0f,
            Flash: 0.0f,
            Tremor: 0.0f,
            AllyTint: Colors.White,
            SconceAlphaScale: Mathf.Lerp(0.38f, 0.32f, t5Ease));
    }

    private void ApplyEclipseDeathToFields(in EclipseDeathFrameState state, bool applyShake)
    {
        _phase = CelestialPhase.Eclipse;
        _isDeathRecovering = true;
        _moonRiseProgress = state.MoonRise;
        _targetMoonRise = state.MoonRise;
        _sunRiseProgress = state.SunRise;
        _targetSunRise = state.SunRise;
        _moonLuminance = state.MoonLuminance;
        _targetLuminance = state.MoonLuminance;
        _sunLuminance = state.SunLuminance;
        _targetSunLuminance = state.SunLuminance;
        _eclipseMix = state.EclipseMix;
        _targetEclipseMix = state.EclipseMix;
        _eclipseConvergenceProgress = state.EclipseMix;
        _targetEclipseConvergence = state.EclipseMix;
        _eclipseWarningMix = state.EclipseWarning;
        _targetEclipseWarning = state.EclipseWarning;
        _diamondRingPulse = state.DiamondRingPulse;
        _targetDiamondRingPulse = state.DiamondRingPulse;
        _syzygyLevel = state.SyzygyLevel;
        _targetSyzygyLevel = state.SyzygyLevel;
        _eclipseMeltMix = state.EclipseMelt;
        _targetEclipseMelt = state.EclipseMelt;
        _dawnProgress = state.DawnProgress;
        _targetDawnProgress = state.DawnProgress;
        _sunDaylightMix = state.SunDaylightMix;
        _targetSunDaylight = state.SunDaylightMix;
        _strikePulse = state.StrikePulse; // Strictly 0.0f so Phase 1's orange shock_ring never fires!

        _bloodMoonMix = 0.0f;
        _targetBloodMoon = 0.0f;
        _frostChillMix = 0.0f;
        _targetFrostChill = 0.0f;
        _zenithBlazeMix = 0.0f;
        _targetZenithBlaze = 0.0f;
        _solarScorchMix = 0.0f;
        _targetSolarScorch = 0.0f;

        _dynamicSpeedScale = state.TrainSpeedScale;
        _targetDynamicSpeedScale = state.TrainSpeedScale;
        _cinematicZoom = state.Zoom;
        _cinematicVignetteMix = state.Vignette;
        _cinematicFlashMix = state.Flash;
        if (applyShake)
            _cameraShakeIntensity = state.Tremor;

        _lastMoonCenterUv = state.MoonCenterUv;
        _lastSunCenterUv = state.SunCenterUv;
        _lastMoonRadiusY = state.MoonRadiusY;
        _lastSunRadiusY = state.SunRadiusY;
    }

    public void BeginEclipseDeathBurst(float durationSec = 4.2f)
    {
        _eclipseDeathActive = true;
        _eclipseDeathElapsed = 0f;
        _eclipseDeathDuration = MathF.Max(1.0f, durationSec);
        _eclipseDeathSplitFxTriggered = false;
        _combatEndedDuringEclipseDeath = false;
        _eclipseDeathDawnSettled = false;
        _detEclipseDeathProgress = null;
        _isDeathRecovering = true;
        _phase = CelestialPhase.Eclipse;
        _dynamicSpeedOverrideTimer = 0.0f;
        ResetMoonHurtRecoil();
        _hurtFlash = 0.0f;
        _moonHurtFlash = 0.0f;
        _sunHurtFlash = 0.0f;
        _strikePulse = 0.0f;

        if (_tidalStage != TidalSurgeStage.Idle)
        {
            _tidalStage = TidalSurgeStage.RecedeOut;
            _tideRecede = MathF.Max(_tideRecede, 0.005f);
            _tideRecedeDuration = MathF.Min(_eclipseDeathDuration, 0.7f);
        }
        if (_solarFlareStage != SolarFlareStage.Idle)
        {
            _solarFlareStage = SolarFlareStage.FlareOut;
            _flareRecede = MathF.Max(_flareRecede, 0.005f);
            _flareOutDuration = MathF.Min(_eclipseDeathDuration, 0.7f);
        }

        SetParticlesEmitting(_seaSprayParticles, false);
        SetParticlesEmitting(_frostShardParticles, false);
        SetParticlesEmitting(_bloodEmberParticles, false);
        SetParticlesEmitting(_solarEmberParticles, false);
        SetParticlesEmitting(_eclipseCoronaParticles, false);

        if (TestMode.IsOff)
            TriggerConvergenceAudioDuck(0.55f);

        EclipseDeathFrameState initial = EvaluateEclipseDeathState(0.0f);
        ApplyEclipseDeathToFields(in initial, applyShake: true);
        SyncChamberTransformInternal(force: false);
        ApplyFrameUniforms();
    }

    // =========================================================================
    // DETERMINISTIC RENDER STATE OVERRIDE (STILLS & 20FPS GIF SHOWCASES)
    // =========================================================================

    public void SetDeterministicVisualState(
        float? timeSec,
        float? travelOffset = null,
        float? moonRise = null,
        float? bloodMoon = null,
        float? luminance = null,
        float? frostChill = null,
        float? tideLevel = null,
        float? tideFloodLevel = null,
        float? tideRecede = null,
        float? tideHitPulse = null,
        float? tideFlowTime = null,
        float? deckWetness = null,
        float? hurtFlash = null,
        float? moonSpin = null,
        float? tidePulse = null,
        float? strikePulse = null,
        float? dawnProgress = null,
        float? sunDaylightMix = null,
        float? sunRise = null,
        float? sunSpin = null,
        float? sunLuminance = null,
        float? zenithBlaze = null,
        float? solarScorch = null,
        float? flareLevel = null,
        float? flareRecede = null,
        float? flareHitPulse = null,
        float? flareFlowTime = null,
        float? flarePulse = null,
        float? deckHeat = null,
        float? eclipseMix = null,
        float? eclipseWarning = null,
        float? eclipseConvergence = null,
        float? diamondRingPulse = null,
        float? syzygyLevel = null,
        float? eclipseMelt = null,
        float? cinematicFlash = null,
        float? cinematicVignette = null,
        float? cinematicZoom = null,
        float? cameraShake = null,
        Vector2? moonHurtOffset = null,
        float? sunHurtFlash = null,
        float? eclipseDeathProgress = null)
    {
        _detTimeSec = timeSec;
        _detTravelOffset = travelOffset;
        _detMoonSpin = moonSpin;
        _detSunSpin = sunSpin;
        _detFlashMix = cinematicFlash.HasValue ? Mathf.Clamp(cinematicFlash.Value, 0.0f, 1.0f) : null;
        _detVignetteMix = cinematicVignette.HasValue ? Mathf.Clamp(cinematicVignette.Value, 0.0f, 1.0f) : null;
        _detZoomScale = cinematicZoom.HasValue ? Mathf.Clamp(cinematicZoom.Value, 0.85f, 1.25f) : null;
        _detMoonHurtOffset = moonHurtOffset;
        _detEclipseDeathProgress = eclipseDeathProgress.HasValue
            ? Mathf.Clamp(eclipseDeathProgress.Value, 0.0f, 1.2f)
            : null;
        if (!_detEclipseDeathProgress.HasValue)
            _eclipseDeathDawnSettled = false;
        if (cameraShake.HasValue)
            _cameraShakeIntensity = Mathf.Clamp(cameraShake.Value, 0.0f, 1.5f);

        if (timeSec.HasValue)
        {
            HideParticles(_seaSprayParticles);
            HideParticles(_frostShardParticles);
            HideParticles(_bloodEmberParticles);
            HideParticles(_solarEmberParticles);
            HideParticles(_eclipseCoronaParticles);
        }
        else
        {
            ShowParticles(_seaSprayParticles);
            ShowParticles(_frostShardParticles);
            ShowParticles(_bloodEmberParticles);
            ShowParticles(_solarEmberParticles);
            ShowParticles(_eclipseCoronaParticles);
        }

        if (moonRise.HasValue)
        {
            _moonRiseProgress = Mathf.Clamp(moonRise.Value, 0.0f, 1.0f);
            _targetMoonRise = _moonRiseProgress;
        }
        if (bloodMoon.HasValue)
        {
            _bloodMoonMix = Mathf.Clamp(bloodMoon.Value, 0.0f, 1.0f);
            _targetBloodMoon = _bloodMoonMix;
        }
        if (luminance.HasValue)
        {
            _moonLuminance = Mathf.Clamp(luminance.Value, 0.5f, 3.4f);
            _targetLuminance = _moonLuminance;
        }
        if (frostChill.HasValue)
        {
            _frostChillMix = Mathf.Clamp(frostChill.Value, 0.0f, 1.0f);
            _targetFrostChill = _frostChillMix;
        }
        if (tideLevel.HasValue)
        {
            _tideLevel = Mathf.Clamp(tideLevel.Value, 0.0f, 1.0f);
            _targetTideLevel = _tideLevel;
        }
        if (tideFloodLevel.HasValue)
            _tideFloodLevel = Mathf.Clamp(tideFloodLevel.Value, 0.0f, 1.0f);
        if (tideRecede.HasValue)
            _tideRecede = Mathf.Clamp(tideRecede.Value, 0.0f, 1.0f);
        if (tideHitPulse.HasValue)
            _tideHitPulse = Mathf.Clamp(tideHitPulse.Value, 0.0f, 1.0f);
        if (tideFlowTime.HasValue)
            _tideFlowTime = MathF.Max(0.0f, tideFlowTime.Value);

        if (tideFloodLevel.HasValue || tideRecede.HasValue)
        {
            if (_tideFloodLevel <= 0.001f || _tideRecede >= 0.999f)
                _tidalStage = TidalSurgeStage.Idle;
            else if (_tideRecede > 0.001f)
                _tidalStage = TidalSurgeStage.RecedeOut;
            else if (_tideFloodLevel >= 0.995f)
                _tidalStage = TidalSurgeStage.HoldFlood;
            else
                _tidalStage = TidalSurgeStage.SurgeIn;
        }

        if (tidePulse.HasValue)
            _tidePulse = Mathf.Clamp(tidePulse.Value, 0.0f, 1.0f);
        if (deckWetness.HasValue)
            _deckWetness = Mathf.Clamp(deckWetness.Value, 0.0f, 1.0f);
        if (hurtFlash.HasValue)
        {
            _hurtFlash = Mathf.Clamp(hurtFlash.Value, 0.0f, 1.0f);
            _moonHurtFlash = _hurtFlash;
            _sunHurtFlash = _hurtFlash;
        }
        if (sunHurtFlash.HasValue)
            _sunHurtFlash = Mathf.Clamp(sunHurtFlash.Value, 0.0f, 1.0f);
        if (strikePulse.HasValue)
            _strikePulse = Mathf.Clamp(strikePulse.Value, 0.0f, 1.0f);

        if (dawnProgress.HasValue)
        {
            _dawnProgress = Mathf.Clamp(dawnProgress.Value, 0.0f, 1.0f);
            _targetDawnProgress = _dawnProgress;
        }
        if (sunDaylightMix.HasValue)
        {
            _sunDaylightMix = Mathf.Clamp(sunDaylightMix.Value, 0.0f, 1.0f);
            _targetSunDaylight = _sunDaylightMix;
        }
        if (sunRise.HasValue)
        {
            _sunRiseProgress = Mathf.Clamp(sunRise.Value, 0.0f, 1.0f);
            _targetSunRise = _sunRiseProgress;
        }
        if (sunLuminance.HasValue)
        {
            _sunLuminance = Mathf.Clamp(sunLuminance.Value, 0.6f, 3.6f);
            _targetSunLuminance = _sunLuminance;
        }
        if (zenithBlaze.HasValue)
        {
            _zenithBlazeMix = Mathf.Clamp(zenithBlaze.Value, 0.0f, 1.0f);
            _targetZenithBlaze = _zenithBlazeMix;
        }
        if (solarScorch.HasValue)
        {
            _solarScorchMix = Mathf.Clamp(solarScorch.Value, 0.0f, 1.0f);
            _targetSolarScorch = _solarScorchMix;
        }
        if (flareLevel.HasValue)
            _flareLevel = Mathf.Clamp(flareLevel.Value, 0.0f, 1.0f);
        if (flareRecede.HasValue)
            _flareRecede = Mathf.Clamp(flareRecede.Value, 0.0f, 1.0f);
        if (flareHitPulse.HasValue)
            _flareHitPulse = Mathf.Clamp(flareHitPulse.Value, 0.0f, 1.0f);
        if (flareFlowTime.HasValue)
            _flareFlowTime = MathF.Max(0.0f, flareFlowTime.Value);
        if (flarePulse.HasValue)
            _flarePulse = Mathf.Clamp(flarePulse.Value, 0.0f, 1.0f);
        if (deckHeat.HasValue)
            _deckHeat = Mathf.Clamp(deckHeat.Value, 0.0f, 1.0f);

        if (flareLevel.HasValue || flareRecede.HasValue)
        {
            if (_flareLevel <= 0.001f || _flareRecede >= 0.999f)
                _solarFlareStage = SolarFlareStage.Idle;
            else if (_flareRecede > 0.001f)
                _solarFlareStage = SolarFlareStage.FlareOut;
            else if (_flareLevel >= 0.995f)
                _solarFlareStage = SolarFlareStage.HoldFlare;
            else
                _solarFlareStage = SolarFlareStage.FlareIn;
        }

        if (eclipseWarning.HasValue)
        {
            _eclipseWarningMix = Mathf.Clamp(eclipseWarning.Value, 0.0f, 1.0f);
            _targetEclipseWarning = _eclipseWarningMix;
        }
        if (eclipseConvergence.HasValue)
        {
            _eclipseConvergenceProgress = Mathf.Clamp(eclipseConvergence.Value, 0.0f, 1.0f);
            _targetEclipseConvergence = _eclipseConvergenceProgress;
            if (_eclipseConvergenceProgress > 0.0005f)
            {
                if (!moonRise.HasValue || moonRise.Value <= 0.001f)
                {
                    _moonRiseProgress = _eclipseConvergenceProgress;
                    _targetMoonRise = _eclipseConvergenceProgress;
                }
                if (!sunRise.HasValue)
                {
                    _sunRiseProgress = 1.0f;
                    _targetSunRise = 1.0f;
                }
            }
            if (!eclipseMix.HasValue)
            {
                _eclipseMix = ComputeEclipseMixFromConvergence(_eclipseConvergenceProgress);
                _targetEclipseMix = _eclipseMix;
            }
        }
        if (eclipseMix.HasValue)
        {
            _eclipseMix = Mathf.Clamp(eclipseMix.Value, 0.0f, 1.0f);
            _targetEclipseMix = _eclipseMix;
            if (!eclipseConvergence.HasValue)
            {
                _eclipseConvergenceProgress = _eclipseMix;
                _targetEclipseConvergence = _eclipseMix;
                if (_eclipseMix > 0.5f)
                {
                    if (!moonRise.HasValue)
                    {
                        _moonRiseProgress = 1.0f;
                        _targetMoonRise = 1.0f;
                    }
                    if (!sunRise.HasValue)
                    {
                        _sunRiseProgress = 1.0f;
                        _targetSunRise = 1.0f;
                    }
                }
            }
        }
        if (diamondRingPulse.HasValue)
        {
            _diamondRingPulse = Mathf.Clamp(diamondRingPulse.Value, 0.0f, 1.0f);
            _targetDiamondRingPulse = _diamondRingPulse;
        }
        if (syzygyLevel.HasValue)
        {
            _syzygyLevel = Mathf.Clamp(syzygyLevel.Value, 0.0f, 1.0f);
            _targetSyzygyLevel = _syzygyLevel;
        }
        if (eclipseMelt.HasValue)
        {
            _eclipseMeltMix = Mathf.Clamp(eclipseMelt.Value, 0.0f, 1.0f);
            _targetEclipseMelt = _eclipseMeltMix;
        }

        if (_detEclipseDeathProgress.HasValue)
        {
            EclipseDeathFrameState ds = EvaluateEclipseDeathState(_detEclipseDeathProgress.Value);
            ApplyEclipseDeathToFields(in ds, applyShake: !cameraShake.HasValue);
            if (!hurtFlash.HasValue)
            {
                _hurtFlash = 0.0f;
                _moonHurtFlash = 0.0f;
            }
            if (!hurtFlash.HasValue && !sunHurtFlash.HasValue)
                _sunHurtFlash = 0.0f;
        }

        SyncChamberTransformInternal(force: false);
        ApplyFrameUniforms();
    }

    private void ApplyFrameUniforms()
    {
        float t = _detTimeSec ?? _elapsedSec;
        float travel = _detTravelOffset ?? (_travelOffset + _poleAvoidOffset);
        float mSpin = _detMoonSpin ?? _moonSpin;
        float sSpin = _detSunSpin ?? _sunSpin;

        EclipseDeathFrameState? deathState = null;
        if (_detEclipseDeathProgress.HasValue)
            deathState = EvaluateEclipseDeathState(_detEclipseDeathProgress.Value);
        else if (_eclipseDeathActive && !_detTimeSec.HasValue)
            deathState = EvaluateEclipseDeathState(_eclipseDeathElapsed / MathF.Max(0.4f, _eclipseDeathDuration));

        float conv;
        float easedMoonRise;
        float easedSunRise;
        float moonRadius;
        Vector2 moonCenter;
        float sunRadius;
        Vector2 sunCenter;

        if (deathState.HasValue)
        {
            EclipseDeathFrameState ds = deathState.Value;
            ApplyEclipseDeathToFields(in ds, applyShake: false);
            conv = ds.EclipseMix;
            easedMoonRise = ds.MoonRise;
            easedSunRise = ds.SunRise;
            moonCenter = ds.MoonCenterUv;
            moonRadius = ds.MoonRadiusY;
            sunCenter = ds.SunCenterUv;
            sunRadius = ds.SunRadiusY;
        }
        else
        {
            conv = Mathf.Clamp(_eclipseConvergenceProgress, 0.0f, 1.0f);
            float convEase = conv * conv * (3.0f - 2.0f * conv);
            bool isEclipseMotion = _phase >= CelestialPhase.EclipseConverging || conv > 0.0005f || _eclipseMix > 0.0005f;

            // Moon vertical kinematics (Phase 1: 0.455 -> 0.150, r = 0.130; Phase 3 Convergence: 0.455 -> 0.186, r = 0.130 -> 0.160)
            float clampedMoonRise = Mathf.Clamp(_moonRiseProgress, 0.0f, 1.0f);
            easedMoonRise = isEclipseMotion
                ? clampedMoonRise * clampedMoonRise * (3.0f - 2.0f * clampedMoonRise)
                : 1.0f - MathF.Pow(1.0f - clampedMoonRise, 2.35f);

            // Colossal Sun vertical kinematics (Phase 2: 0.515 -> 0.152, r = 0.174; Beat 1 dip -> 0.164; Phase 3 Convergence -> 0.186, r = 0.174 -> 0.166)
            float clampedSunRise = Mathf.Clamp(_sunRiseProgress, 0.0f, 1.0f);
            easedSunRise = 1.0f - MathF.Pow(1.0f - clampedSunRise, 2.55f);

            float eclipseHover = Mathf.Sin(t * 0.64f + 0.4f) * 0.0034f * MathF.Min(easedSunRise, easedMoonRise);

            float moonHoverW = Mathf.Clamp((easedMoonRise - 0.72f) / 0.28f, 0.0f, 1.0f);
            float moonHover = Mathf.Lerp(Mathf.Sin(t * 0.88f) * 0.0042f * moonHoverW, eclipseHover, convEase);
            float moonTargetTopY = isEclipseMotion ? EclipseCenterY : FullRisenMoonY;
            float moonY = Mathf.Lerp(SubmergedMoonY, moonTargetTopY, easedMoonRise) + moonHover;
            float baseMoonR = Mathf.Lerp(BaseMoonRadiusY, EclipseMoonRadiusY, convEase);
            moonRadius = baseMoonR * (1.0f + 0.055f * _bloodMoonMix * Mathf.Clamp((_moonLuminance - 1.0f) * 0.7f, 0.0f, 1.0f));
            Vector2 moonRecoil = _detMoonHurtOffset ?? (_detTimeSec.HasValue ? Vector2.Zero : _moonHurtOffset);
            moonCenter = new Vector2(0.50f, moonY) + moonRecoil / CelestialAspect;
            _lastMoonCenterUv = moonCenter;
            _lastMoonRadiusY = moonRadius;

            float sunHoverW = Mathf.Clamp((easedSunRise - 0.72f) / 0.28f, 0.0f, 1.0f);
            float sunHover = Mathf.Lerp(Mathf.Sin(t * 0.72f + 0.8f) * 0.0046f * sunHoverW, eclipseHover, convEase);
            float sunBaseY = Mathf.Lerp(SubmergedSunY, FullRisenSunY, easedSunRise);
            float warnDip = (WarningSunDipY - FullRisenSunY) * _eclipseWarningMix * (1.0f - convEase) * clampedSunRise;
            float sunY = Mathf.Lerp(sunBaseY, EclipseCenterY, convEase) + warnDip + sunHover;
            float baseSunR = Mathf.Lerp(BaseSunRadiusY, EclipseSunRadiusY, convEase);
            sunRadius = baseSunR * (1.0f + 0.052f * _zenithBlazeMix * Mathf.Clamp((_sunLuminance - 1.0f) * 0.65f, 0.0f, 1.0f) + 0.014f * _diamondRingPulse);
            sunCenter = new(0.50f, sunY);
            _lastSunCenterUv = sunCenter;
            _lastSunRadiusY = sunRadius;
        }

        // Ocean horizon surge synced to 4-state Tidal Surge machine (Moon Tidal Surge & Eclipse Coronal Maelstrom)
        float surgeLift = 0.0f;
        if (_tideFloodLevel > 0.001f && _tideRecede < 0.999f)
        {
            if (_tideRecede <= 0.001f && _tideFloodLevel < 0.34f)
            {
                float dp = _tideFloodLevel / 0.34f;
                surgeLift = -0.15f * Mathf.Sin(dp * Mathf.Pi);
            }
            else
            {
                float riseLift = Mathf.Clamp((_tideFloodLevel - 0.24f) / 0.60f, 0.0f, 1.0f);
                float recFade = 1.0f - Mathf.Clamp(_tideRecede / 0.88f, 0.0f, 1.0f);
                surgeLift = riseLift * recFade * (0.92f + 0.12f * _tideHitPulse);
            }
        }

        float flareIntensity = Mathf.Clamp(_flareLevel * (1.0f - _flareRecede), 0.0f, 1.0f);
        float eclipseCoronaBoost = Mathf.Clamp(_diamondRingPulse * 0.88f + _syzygyLevel * 0.36f + _strikePulse * 0.45f, 0.0f, 1.0f);

        float mobileMode = (ThingsPerfProfile.IsLowPerfEnabled && ThingsPerfProfile.IsMobileHardware()) ? 1.0f : 0.0f;

        if (_oceanCache != null)
        {
            _oceanCache.SetFloat(ParamMobileMode, mobileMode);
            _oceanCache.SetFloat(ParamTimeSec, t);
            _oceanCache.SetFloat(ParamTravelOffset, travel);
            _oceanCache.SetFloat(ParamMoonRiseProgress, easedMoonRise);
            _oceanCache.SetVec2(ParamMoonCenterUv, moonCenter);
            _oceanCache.SetFloat(ParamMoonRadiusY, moonRadius);
            _oceanCache.SetFloat(ParamMoonLuminance, _moonLuminance);
            _oceanCache.SetFloat(ParamBloodMoonMix, _bloodMoonMix);
            _oceanCache.SetFloat(ParamFrostChillMix, _frostChillMix);
            _oceanCache.SetFloat(ParamTideLevel, _tideLevel);
            _oceanCache.SetFloat(ParamTideSurgeLift, surgeLift);
            _oceanCache.SetFloat(ParamStrikePulse, _strikePulse);
            _oceanCache.SetFloat(ParamDawnProgress, _dawnProgress);
            _oceanCache.SetFloat(ParamSunDaylightMix, _sunDaylightMix);
            _oceanCache.SetFloat(ParamSunRiseProgress, easedSunRise);
            _oceanCache.SetVec2(ParamSunCenterUv, sunCenter);
            _oceanCache.SetFloat(ParamSunRadiusY, sunRadius);
            _oceanCache.SetFloat(ParamSunLuminance, _sunLuminance);
            _oceanCache.SetFloat(ParamZenithBlazeMix, _zenithBlazeMix);
            _oceanCache.SetFloat(ParamSolarScorchMix, _solarScorchMix);
            _oceanCache.SetFloat(ParamFlareIntensity, flareIntensity);
            _oceanCache.SetFloat(ParamFlareHitPulse, _flareHitPulse);
            _oceanCache.SetFloat(ParamEclipseMix, _eclipseMix);
            _oceanCache.SetFloat(ParamEclipseWarning, _eclipseWarningMix);
            _oceanCache.SetFloat(ParamDiamondRingPulse, _diamondRingPulse);
            _oceanCache.SetFloat(ParamSyzygyLevel, _syzygyLevel);
        }

        if (_moonCache != null)
        {
            _moonCache.SetFloat(ParamMobileMode, mobileMode);
            _moonCache.SetFloat(ParamTimeSec, t);
            _moonCache.SetFloat(ParamTravelOffset, travel);
            _moonCache.SetFloat(ParamMoonRiseProgress, easedMoonRise);
            _moonCache.SetVec2(ParamMoonCenterUv, moonCenter);
            _moonCache.SetFloat(ParamMoonRadiusY, moonRadius);
            _moonCache.SetFloat(ParamMoonSpin, mSpin);
            _moonCache.SetFloat(ParamMoonLuminance, _moonLuminance);
            _moonCache.SetFloat(ParamBloodMoonMix, _bloodMoonMix);
            _moonCache.SetFloat(ParamFrostChillMix, _frostChillMix);
            _moonCache.SetFloat(ParamTideLevel, _tideLevel);
            _moonCache.SetFloat(ParamTideSurgeLift, surgeLift);
            _moonCache.SetFloat(ParamTidePulse, _tidePulse);
            _moonCache.SetFloat(ParamDawnProgress, _dawnProgress);
            _moonCache.SetFloat(ParamSunDaylightMix, _sunDaylightMix);
            _moonCache.SetFloat(ParamSunRiseProgress, easedSunRise);
            _moonCache.SetVec2(ParamSunCenterUv, sunCenter);
            _moonCache.SetFloat(ParamSunRadiusY, sunRadius);
            _moonCache.SetFloat(ParamSunSpin, sSpin);
            _moonCache.SetFloat(ParamSunLuminance, _sunLuminance);
            _moonCache.SetFloat(ParamZenithBlazeMix, _zenithBlazeMix);
            _moonCache.SetFloat(ParamSolarScorchMix, _solarScorchMix);
            _moonCache.SetFloat(ParamFlarePulse, _flarePulse);
            _moonCache.SetFloat(ParamFlareIntensity, flareIntensity);
            _moonCache.SetFloat(ParamFlareHitPulse, _flareHitPulse);
            _moonCache.SetFloat(ParamEclipseMix, _eclipseMix);
            _moonCache.SetFloat(ParamEclipseWarning, _eclipseWarningMix);
            _moonCache.SetFloat(ParamDiamondRingPulse, _diamondRingPulse);
            _moonCache.SetFloat(ParamSyzygyLevel, _syzygyLevel);
            _moonCache.SetFloat(ParamEclipseMeltMix, _eclipseMeltMix);
            _moonCache.SetFloat(ParamStrikePulse, _strikePulse);
            _moonCache.SetFloat(ParamHurtFlash, _hurtFlash);
            _moonCache.SetFloat(ParamMoonHurtFlash, _moonHurtFlash);
            _moonCache.SetFloat(ParamSunHurtFlash, _sunHurtFlash);
        }

        // Visibility-cull idle full-screen 2765x1296 VFX quads (eliminates up to 3 full-screen draw calls / ~10.7M discarded fragments/frame!)
        bool tideVisible = _tideFloodLevel > 0.002f && _tideRecede < 0.998f;
        bool tideFrontVisible = tideVisible && _tideFloodLevel > 0.18f && _tideRecede < 0.992f;
        bool flareVisible = _flareLevel > 0.05f && _flareRecede < 0.985f;

        if (_tidalWaveRear != null && _tidalWaveRear.Visible != tideVisible)
            _tidalWaveRear.Visible = tideVisible;
        if (tideVisible && _tidalRearCache != null)
        {
            _tidalRearCache.SetFloat(ParamMobileMode, mobileMode);
            _tidalRearCache.SetFloat(ParamTimeSec, t);
            _tidalRearCache.SetFloat(ParamTravelOffset, travel);
            _tidalRearCache.SetFloat(ParamTideFlowTime, _tideFlowTime);
            _tidalRearCache.SetFloat(ParamTideFloodLevel, _tideFloodLevel);
            _tidalRearCache.SetFloat(ParamTideRecede, _tideRecede);
            _tidalRearCache.SetFloat(ParamTideHitPulse, _tideHitPulse);
            _tidalRearCache.SetFloat(ParamBloodMoonMix, _bloodMoonMix);
            _tidalRearCache.SetFloat(ParamFrostChillMix, _frostChillMix);
            _tidalRearCache.SetFloat(ParamEclipseMix, _eclipseMix);
        }

        if (_tidalWaveFront != null && _tidalWaveFront.Visible != tideFrontVisible)
            _tidalWaveFront.Visible = tideFrontVisible;
        if (tideFrontVisible && _tidalFrontCache != null)
        {
            _tidalFrontCache.SetFloat(ParamMobileMode, mobileMode);
            _tidalFrontCache.SetFloat(ParamTimeSec, t);
            _tidalFrontCache.SetFloat(ParamTravelOffset, travel);
            _tidalFrontCache.SetFloat(ParamTideFlowTime, _tideFlowTime);
            _tidalFrontCache.SetFloat(ParamTideFloodLevel, _tideFloodLevel);
            _tidalFrontCache.SetFloat(ParamTideRecede, _tideRecede);
            _tidalFrontCache.SetFloat(ParamTideHitPulse, _tideHitPulse);
            _tidalFrontCache.SetFloat(ParamBloodMoonMix, _bloodMoonMix);
            _tidalFrontCache.SetFloat(ParamFrostChillMix, _frostChillMix);
            _tidalFrontCache.SetFloat(ParamEclipseMix, _eclipseMix);
        }

        if (_solarFlareFront != null && _solarFlareFront.Visible != flareVisible)
            _solarFlareFront.Visible = flareVisible;
        if (flareVisible && _solarFlareFrontCache != null)
        {
            _solarFlareFrontCache.SetFloat(ParamTravelOffset, travel);
            _solarFlareFrontCache.SetFloat(ParamFlareFlowTime, _flareFlowTime);
            _solarFlareFrontCache.SetFloat(ParamFlareLevel, _flareLevel);
            _solarFlareFrontCache.SetFloat(ParamFlareRecede, _flareRecede);
            _solarFlareFrontCache.SetFloat(ParamFlareHitPulse, _flareHitPulse);
            _solarFlareFrontCache.SetVec2(ParamSunCenterUv, sunCenter);
            _solarFlareFrontCache.SetFloat(ParamEclipseMix, _eclipseMix);
        }

        if (_interiorCache != null)
        {
            _interiorCache.SetFloat(ParamMobileMode, mobileMode);
            _interiorCache.SetFloat(ParamTimeSec, t);
            _interiorCache.SetFloat(ParamTravelOffset, travel);
            _interiorCache.SetFloat(ParamMoonRiseProgress, easedMoonRise);
            _interiorCache.SetFloat(ParamMoonLuminance, _moonLuminance);
            _interiorCache.SetFloat(ParamBloodMoonMix, _bloodMoonMix);
            _interiorCache.SetFloat(ParamFrostChillMix, _frostChillMix);
            _interiorCache.SetFloat(ParamDeckWetness, _deckWetness);
            _interiorCache.SetFloat(ParamStrikePulse, _strikePulse);
            _interiorCache.SetFloat(ParamDawnProgress, _dawnProgress);
            _interiorCache.SetFloat(ParamSunDaylightMix, _sunDaylightMix);
            _interiorCache.SetFloat(ParamSunRiseProgress, easedSunRise);
            _interiorCache.SetFloat(ParamSunLuminance, _sunLuminance);
            _interiorCache.SetFloat(ParamZenithBlazeMix, _zenithBlazeMix);
            _interiorCache.SetFloat(ParamSolarScorchMix, _solarScorchMix);
            _interiorCache.SetFloat(ParamDeckHeat, _deckHeat);
            _interiorCache.SetFloat(ParamEclipseMix, _eclipseMix);
            _interiorCache.SetFloat(ParamEclipseCoronaBoost, eclipseCoronaBoost);
        }

        // Subtle vintage carriage rail-joint micro-sway + impact tremor
        if (_carriageMotionRoot != null && GodotObject.IsInstanceValid(_carriageMotionRoot))
        {
            float speedFactor = _detTimeSec == null
                ? Mathf.Clamp(ScrollSpeed * _dynamicSpeedScale, 0.0f, 1.5f)
                : Mathf.Clamp(ScrollSpeed * (deathState.HasValue ? deathState.Value.TrainSpeedScale : 1.0f), 0.0f, 1.5f);
            float offsetY = 0.0f;
            float offsetX = 0.0f;
            float rotDeg = 0.0f;
            if (EnableCarriageSway && speedFactor > 0.01f && !_combatEndedDuringEclipseDeath)
            {
                float jointPhase = travel * 1.42f;
                float f = jointPhase - Mathf.Floor(jointPhase);
                float click1 = Mathf.Exp(-Mathf.Pow((f - 0.12f) / 0.045f, 2.0f));
                float click2 = Mathf.Exp(-Mathf.Pow((f - 0.23f) / 0.045f, 2.0f)) * 0.72f;
                offsetY = ((click1 + click2) * 1.25f + Mathf.Sin(t * 1.55f) * 0.60f) * speedFactor;
                rotDeg = Mathf.Sin(t * 0.92f + 0.6f) * 0.05f * speedFactor;
            }
            if (_cameraShakeIntensity > 0.01f)
            {
                offsetX += Mathf.Sin(t * 58.0f) * 8.0f * _cameraShakeIntensity;
                offsetY += Mathf.Cos(t * 47.0f) * 6.5f * _cameraShakeIntensity;
            }
            if (float.IsNaN(_lastCarriagePos.X) || MathF.Abs(offsetX - _lastCarriagePos.X) > 1e-4f || MathF.Abs(offsetY - _lastCarriagePos.Y) > 1e-4f)
            {
                _lastCarriagePos = new Vector2(offsetX, offsetY);
                _carriageMotionRoot.Position = _lastCarriagePos;
            }
            if (float.IsNaN(_lastCarriageRotDeg) || MathF.Abs(rotDeg - _lastCarriageRotDeg) > 1e-4f)
            {
                _lastCarriageRotDeg = rotDeg;
                _carriageMotionRoot.RotationDegrees = rotDeg;
            }

            // Compute exact displacement of a boot resting on the train carpet beneath pivot (0, 0)
            // so AllyContainer moves in rigid pixel-for-pixel lockstep with rail-joint sway & impact tremor.
            float rotRad = Mathf.DegToRad(rotDeg);
            float carpetRigY = PlayerFloorLocalOffsetY * (SegmentNominalHeight / 1080.0f);
            _currentCarriageMotionRig = new Vector2(
                offsetX - carpetRigY * MathF.Sin(rotRad),
                offsetY + carpetRigY * (MathF.Cos(rotRad) - 1.0f));
        }
        else
        {
            _currentCarriageMotionRig = Vector2.Zero;
        }

        if (_leftLampGlow != null && GodotObject.IsInstanceValid(_leftLampGlow))
        {
            float flicker = 0.88f + 0.08f * Mathf.Sin(t * 2.5f + 1.2f) + 0.04f * Mathf.Sin(t * 5.9f);
            if (conv > 0.12f && conv < 0.90f && _phase == CelestialPhase.EclipseConverging)
            {
                float env = Mathf.SmoothStep(0.12f, 0.24f, conv) * (1.0f - Mathf.SmoothStep(0.82f, 0.90f, conv));
                float rawWave = 0.50f
                    + 0.28f * MathF.Sin(t * 17.3f + 0.4f)
                    + 0.18f * MathF.Sin(t * 31.7f + 1.9f)
                    + 0.14f * MathF.Cos(t * 53.1f + 0.7f);
                float dip = MathF.Pow(Mathf.Clamp(rawWave, 0.0f, 1.0f), 1.65f);
                float sputter = Mathf.Lerp(0.30f, 0.95f, dip);
                flicker = Mathf.Lerp(flicker, sputter, env);
            }
            float dayDim = MathF.Max(1.0f - _sunDaylightMix * 0.72f, _eclipseMix * 0.98f);
            if (_phase == CelestialPhase.EclipseConverging && conv >= 0.90f)
                dayDim = MathF.Max(dayDim, Mathf.SmoothStep(0.90f, 0.97f, conv) * 1.05f);
            if (deathState.HasValue)
                dayDim *= deathState.Value.SconceAlphaScale;
            else if (_eclipseDeathDawnSettled)
                dayDim *= 0.32f;
            float baseAlpha = 0.44f + _eclipseMix * 0.24f;
            float nextLampAlpha = Mathf.Clamp(baseAlpha * flicker * dayDim, 0.0f, 1.0f);
            if (MathF.Abs(nextLampAlpha - _lastLeftLampAlpha) > 5e-4f)
            {
                _lastLeftLampAlpha = nextLampAlpha;
                Color m = _leftLampGlow.Modulate;
                _leftLampGlow.Modulate = new Color(m.R, m.G, m.B, nextLampAlpha);
            }
        }

        // Idle-culled convergence edge vignette & platinum-ivory diamond flash overlays
        float effVignette = Mathf.Clamp(_detVignetteMix ?? _cinematicVignetteMix, 0.0f, 1.0f);
        float effFlash = Mathf.Clamp(_detFlashMix ?? _cinematicFlashMix, 0.0f, 1.0f);

        if (_vignetteOverlay != null && GodotObject.IsInstanceValid(_vignetteOverlay))
        {
            bool vigVisible = effVignette > 0.002f;
            if (_vignetteOverlay.Visible != vigVisible)
                _vignetteOverlay.Visible = vigVisible;
            if (vigVisible && MathF.Abs(effVignette - _lastVignetteAlpha) > 1e-4f)
            {
                _lastVignetteAlpha = effVignette;
                _vignetteOverlay.Modulate = new Color(1.0f, 1.0f, 1.0f, effVignette);
            }
            else if (!vigVisible)
            {
                _lastVignetteAlpha = 0.0f;
            }
        }

        if (_flashOverlay != null && GodotObject.IsInstanceValid(_flashOverlay))
        {
            float flashAlpha = effFlash * 0.56f;
            bool flashVisible = flashAlpha > 0.002f;
            if (_flashOverlay.Visible != flashVisible)
                _flashOverlay.Visible = flashVisible;
            if (flashVisible && MathF.Abs(flashAlpha - _lastFlashAlpha) > 1e-4f)
            {
                _lastFlashAlpha = flashAlpha;
                _flashOverlay.Color = new Color(1.00f, 0.98f, 0.91f, flashAlpha);
            }
            else if (!flashVisible)
            {
                _lastFlashAlpha = 0.0f;
            }
        }

        // Hero atmospheric ambient tint (strictly NCreature.Visuals.Modulate only — keeps HP bars/intents crisp white!)
        if (!_presentationEnded && !_combatEndedDuringEclipseDeath)
        {
            Color allyTint;
            if (deathState.HasValue)
            {
                allyTint = deathState.Value.AllyTint;
                if (effFlash > 0.002f)
                    allyTint = allyTint.Lerp(new Color(1.10f, 1.07f, 0.98f, 1.0f), Mathf.Clamp(effFlash * 0.55f, 0.0f, 0.45f));
                allyTint.A = 1.0f;
            }
            else
            {
                allyTint = new Color(0.86f, 0.91f, 1.00f, 1.0f)
                    .Lerp(new Color(0.82f, 0.96f, 1.00f, 1.0f), _frostChillMix * 0.80f)
                    .Lerp(new Color(1.00f, 0.80f, 0.78f, 1.0f), _bloodMoonMix * 0.85f)
                    .Lerp(new Color(0.98f, 0.90f, 0.86f, 1.0f), _dawnProgress * 0.85f)
                    .Lerp(new Color(1.04f, 0.98f, 0.89f, 1.0f), _sunDaylightMix)
                    .Lerp(new Color(1.08f, 1.02f, 0.90f, 1.0f), _zenithBlazeMix * 0.75f)
                    .Lerp(new Color(0.88f, 0.84f, 0.92f, 1.0f), _eclipseWarningMix * (1.0f - _eclipseMix) * 0.85f)
                    .Lerp(new Color(0.76f, 0.75f, 0.87f, 1.0f), _eclipseMix);
                float flashLift = Mathf.Clamp(_diamondRingPulse * (0.28f + 0.52f * _strikePulse) + effFlash * 0.65f, 0.0f, 0.85f);
                allyTint = allyTint.Lerp(new Color(1.12f, 1.08f, 0.98f, 1.0f), flashLift);
                allyTint.A = 1.0f;
            }

            Control? allyContainer = _cachedAllyContainer != null && GodotObject.IsInstanceValid(_cachedAllyContainer) && _cachedAllyContainer.IsInsideTree()
                ? _cachedAllyContainer
                : GetCachedAllyContainer(NCombatRoom.Instance?.SceneContainer ?? GetParent()?.GetParent()?.GetParent() as Control);
            int allyCount = allyContainer?.GetChildCount() ?? -1;
            if (!allyTint.IsEqualApprox(_lastAllyTint) || allyCount != _lastTintedAllyCount)
            {
                _lastAllyTint = allyTint;
                _lastTintedAllyCount = allyCount;
                if (allyContainer != null)
                {
                    for (int i = 0; i < allyCount; i++)
                    {
                        if (allyContainer.GetChild(i) is NCreature ally &&
                            GodotObject.IsInstanceValid(ally) &&
                            ally.Visuals != null &&
                            GodotObject.IsInstanceValid(ally.Visuals))
                        {
                            ally.Visuals.Modulate = allyTint;
                        }
                    }
                }
            }

            // Couple player party (allies, Osty/pets & HP bars) to the exact train carriage sway & impact shake
            // so boots stay firmly planted on the shaking carpet without interfering with creature animations.
            if ((_currentCarriageMotionRig.LengthSquared() > 1e-6f || _lastAppliedAllyMotionDelta.LengthSquared() > 1e-6f) &&
                allyContainer != null &&
                GodotObject.IsInstanceValid(allyContainer) &&
                allyContainer.GetParent() is CanvasItem allyParent)
            {
                Vector2 motionGlobal = GetGlobalTransform().BasisXform(_currentCarriageMotionRig);
                Vector2 motionInParent = allyParent.GetGlobalTransform().AffineInverse().BasisXform(motionGlobal);
                if (!_hasBaseAllyContainerPos)
                {
                    _baseAllyContainerPos = allyContainer.Position - _lastAppliedAllyMotionDelta;
                    _hasBaseAllyContainerPos = true;
                }

                if (motionInParent.DistanceSquaredTo(_lastAppliedAllyMotionDelta) > 0.0004f)
                {
                    _lastAppliedAllyMotionDelta = motionInParent;
                    allyContainer.Position = _baseAllyContainerPos + motionInParent;
                }
            }
        }

        if (tideVisible && _seaSprayParticles != null && GodotObject.IsInstanceValid(_seaSprayParticles))
        {
            Color moonSpray = new(0.88f, 0.97f, 1.00f, 0.90f);
            Color eclipseSpray = new(0.95f, 0.88f, 0.76f, 0.92f);
            Color nextSpray = moonSpray.Lerp(eclipseSpray, _eclipseMix);
            if (!nextSpray.IsEqualApprox(_lastSeaSprayColor))
            {
                _lastSeaSprayColor = nextSpray;
                _seaSprayParticles.Color = nextSpray;
            }
        }

        if (_ambientMistParticles != null && GodotObject.IsInstanceValid(_ambientMistParticles))
        {
            Color silver = new(0.76f, 0.88f, 1.00f, 0.44f);
            Color frost = new(0.74f, 0.96f, 1.00f, 0.56f);
            Color blood = new(1.00f, 0.42f, 0.24f, 0.58f);
            Color dawn = new(1.00f, 0.78f, 0.58f, 0.48f);
            Color sun = new(1.00f, 0.90f, 0.60f, 0.52f);
            Color zenith = new(1.00f, 0.96f, 0.76f, 0.64f);
            Color eclipse = new(0.82f, 0.78f, 0.94f, 0.52f);

            Color c = silver.Lerp(frost, _frostChillMix * 0.8f).Lerp(blood, _bloodMoonMix);
            c = c.Lerp(dawn, _dawnProgress * 0.85f);
            c = c.Lerp(sun, _sunDaylightMix);
            c = c.Lerp(zenith, _zenithBlazeMix * 0.75f);
            c = c.Lerp(eclipse, _eclipseMix);
            if (!c.IsEqualApprox(_lastAmbientMistColor))
            {
                _lastAmbientMistColor = c;
                _ambientMistParticles.Color = c;
            }
        }

        if (_propLayer != null && GodotObject.IsInstanceValid(_propLayer))
        {
            Color nightSilver = new(0.68f, 0.78f, 0.92f, 1.0f);
            Color frostTint = new(0.66f, 0.86f, 0.98f, 1.0f);
            Color bloodTint = new(0.92f, 0.56f, 0.54f, 1.0f);
            Color dawnTint = new(0.96f, 0.80f, 0.68f, 1.0f);
            Color sunTint = new(1.00f, 0.96f, 0.88f, 1.0f);
            Color eclipseTint = new(0.56f, 0.52f, 0.74f, 1.0f);

            Color propTint = nightSilver
                .Lerp(frostTint, _frostChillMix * 0.65f)
                .Lerp(bloodTint, _bloodMoonMix * 0.75f)
                .Lerp(dawnTint, _dawnProgress * 0.85f)
                .Lerp(sunTint, _sunDaylightMix)
                .Lerp(eclipseTint, _eclipseMix);
            propTint.A = 1.0f;
            if (!propTint.IsEqualApprox(_lastPropTint))
            {
                _lastPropTint = propTint;
                _propLayer.SetAmbientTint(propTint);
            }

            var celestialLight = new JourneySunAndMoonLightingState(
                WindowMask: _propWindowMask,
                TimeSec: t,
                TravelOffset: travel,
                MotionDirection: 1.0f,
                PoleSpacing: 0.62f,
                MoonRiseProgress: easedMoonRise,
                MoonLuminance: _moonLuminance,
                BloodMoonMix: _bloodMoonMix,
                FrostChillMix: _frostChillMix,
                DeckWetness: _deckWetness,
                StrikePulse: _strikePulse,
                DawnProgress: _dawnProgress,
                SunDaylightMix: _sunDaylightMix,
                SunRiseProgress: easedSunRise,
                SunLuminance: _sunLuminance,
                ZenithBlazeMix: _zenithBlazeMix,
                SolarScorchMix: _solarScorchMix,
                DeckHeat: _deckHeat,
                SconceX: 0.216f,
                SconceY: 0.235f,
                SconceGlowStrength: 0.40f,
                EclipseMix: _eclipseMix,
                EclipseCoronaBoost: eclipseCoronaBoost);
            _propLayer.ApplySunAndMoonLighting(in celestialLight);
        }
    }

    private static void SetParticlesEmitting(CpuParticles2D? particles, bool emitting)
    {
        if (particles != null && GodotObject.IsInstanceValid(particles) && particles.Emitting != emitting)
            particles.Emitting = emitting;
    }

    private static void HideParticles(CpuParticles2D? particles)
    {
        if (particles == null || !GodotObject.IsInstanceValid(particles))
            return;
        particles.Emitting = false;
        particles.Visible = false;
    }

    private static void ShowParticles(CpuParticles2D? particles)
    {
        if (particles == null || !GodotObject.IsInstanceValid(particles))
            return;
        particles.Visible = true;
    }

    private static void EmitOneShot(CpuParticles2D? particles, bool restart)
    {
        if (particles == null || !GodotObject.IsInstanceValid(particles))
            return;
        if (restart)
            particles.Restart();
        particles.Emitting = true;
    }

    public void SyncChamberTransform() => SyncChamberTransformInternal(force: true);

    private Control? GetCachedAllyContainer(Control? sceneContainer)
    {
        if (_cachedAllyContainer != null && GodotObject.IsInstanceValid(_cachedAllyContainer) && _cachedAllyContainer.IsInsideTree())
            return _cachedAllyContainer;

        Control? resolved = NCombatRoom.Instance?.GetNodeOrNull<Control>("%AllyContainer")
            ?? sceneContainer?.GetNodeOrNull<Control>("AllyContainer")
            ?? GetParent()?.GetParent()?.GetNodeOrNull<Control>("AllyContainer")
            ?? GetParent()?.GetParent()?.GetParent()?.GetNodeOrNull<Control>("AllyContainer");
        if (!ReferenceEquals(resolved, _cachedAllyContainer))
        {
            _cachedAllyContainer = resolved;
            _hasBaseAllyContainerPos = false;
            _lastAppliedAllyMotionDelta = Vector2.Zero;
        }
        return _cachedAllyContainer;
    }

    private void SyncChamberTransformInternal(bool force)
    {
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree())
            return;
        if (GetParent() is not Control bgControl || bgControl.GetParent() is not CanvasItem bgParent)
            return;

        Vector2 viewportSize = GetViewportRect().Size;
        if (viewportSize.X < 1f || viewportSize.Y < 1f)
            viewportSize = new Vector2(1920f, 1080f);

        NCombatRoom? room = NCombatRoom.Instance;
        Control? sceneContainer = room?.SceneContainer ?? bgParent.GetParent() as Control;
        Vector2 scenePos = sceneContainer?.Position ?? Vector2.Zero;
        Vector2 nativeShake = Vector2.Zero;
        if (sceneContainer != null)
        {
            _initialScenePos ??= scenePos;
            Vector2 deltaPos = scenePos - _initialScenePos.Value;
            if (deltaPos.LengthSquared() <= 4096f)
                nativeShake = deltaPos;
        }

        Transform2D parentGlobal = bgParent.GetGlobalTransform();
        Control? allyContainer = GetCachedAllyContainer(sceneContainer);
        int creatureCount = -1;
        if (room != null && !room.CreatureNodes.TryGetNonEnumeratedCount(out creatureCount))
        {
            creatureCount = 0;
            foreach (var _ in room.CreatureNodes)
                creatureCount++;
        }
        int allyCount = allyContainer?.GetChildCount() ?? -1;
        float effZoom = Mathf.Clamp(_detZoomScale ?? _cinematicZoom, 0.85f, 1.25f);

        if (!force &&
            _hasSyncedTransform &&
            viewportSize == _lastViewportSize &&
            parentGlobal == _lastParentGlobal &&
            scenePos == _lastScenePos &&
            creatureCount == _lastCreatureCount &&
            allyCount == _lastAllyCount &&
            MathF.Abs(effZoom - _lastSyncedZoom) <= 1e-4f)
        {
            return;
        }

        _hasSyncedTransform = true;
        _lastViewportSize = viewportSize;
        _lastParentGlobal = parentGlobal;
        _lastScenePos = scenePos;
        _lastCreatureCount = creatureCount;
        _lastAllyCount = allyCount;
        _lastSyncedZoom = effZoom;

        float targetGlobalScale = MathF.Max(viewportSize.X / SegmentNominalWidth, viewportSize.Y / SegmentNominalHeight) * ChamberOverscanScale * effZoom;
        float uiScale = MathF.Max(viewportSize.X / 1920f, viewportSize.Y / 1080f) * ChamberOverscanScale;
        Vector2 baseCenterGlobal = viewportSize * 0.5f + nativeShake;

        Vector2 parentScale = parentGlobal.Scale.Abs();
        if (parentScale.X > 0.001f && parentScale.Y > 0.001f)
        {
            bgControl.PivotOffset = Vector2.Zero;
            bgControl.Scale = new Vector2(targetGlobalScale / parentScale.X, targetGlobalScale / parentScale.Y);
            bgControl.Position = parentGlobal.AffineInverse() * baseCenterGlobal;
        }

        // Ground centered allies symmetrically on the flat ruined train carpet
        if (allyContainer != null && GodotObject.IsInstanceValid(allyContainer))
        {
            ApplyMonumentalScaleToAllies(allyContainer);
            if (allyContainer.GetParent() is CanvasItem allyParent)
            {
                float maxFloorY = MathF.Max(baseCenterGlobal.Y + 120f, viewportSize.Y - MaxPlayerFloorBottomInset);
                float baseFloorGlobalY = MathF.Min(baseCenterGlobal.Y + PlayerFloorLocalOffsetY * uiScale, maxFloorY);
                float zoomFloorDeltaY = (baseFloorGlobalY - baseCenterGlobal.Y) * (effZoom - 1.0f);
                float floorGlobalY = MathF.Min(baseFloorGlobalY + zoomFloorDeltaY, viewportSize.Y - 180f);
                Vector2 desiredFloorGlobal = new(baseCenterGlobal.X, floorGlobalY);
                Vector2 floorInParent = allyParent.GetGlobalTransform().AffineInverse() * desiredFloorGlobal;
                Vector2 desiredAllyBasePos = new(floorInParent.X, floorInParent.Y - NativeAllyLocalY * allyContainer.Scale.Y);
                _baseAllyContainerPos = desiredAllyBasePos;
                _hasBaseAllyContainerPos = true;
                Vector2 desiredAllyPos = (_presentationEnded || _combatEndedDuringEclipseDeath)
                    ? desiredAllyBasePos
                    : desiredAllyBasePos + _lastAppliedAllyMotionDelta;
                if (allyContainer.Position.DistanceSquaredTo(desiredAllyPos) > 0.0025f)
                    allyContainer.Position = desiredAllyPos;
            }
        }

        // Anchor the clickable Moon or Sun proxy cleanly over the colossal celestial orb
        Vector2 bossGlobal = baseCenterGlobal + BossHudLocalOffset * uiScale;
        if (room != null)
        {
            foreach (NCreature node in room.CreatureNodes)
                PositionCelestialProxy(node, bossGlobal);
        }
        else if (sceneContainer != null)
        {
            SyncContainerProxies(sceneContainer, bossGlobal);
            if (sceneContainer.GetNodeOrNull("EnemyContainer") is Node enemyContainer)
                SyncContainerProxies(enemyContainer, bossGlobal);
        }
    }

    private static void PositionCelestialProxy(NCreature node, Vector2 bossGlobal)
    {
        if (!GodotObject.IsInstanceValid(node) || node.Visuals is not NSunAndMoonProxyVisuals)
            return;
        node.GlobalPosition = bossGlobal;
    }

    private static void SyncContainerProxies(Node container, Vector2 bossGlobal)
    {
        int count = container.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            if (container.GetChild(i) is NCreature creature)
                PositionCelestialProxy(creature, bossGlobal);
        }
    }

    private static void ApplyMonumentalScaleToAllies(Node allyContainer)
    {
        int count = allyContainer.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            if (allyContainer.GetChild(i) is not NCreature ally ||
                !GodotObject.IsInstanceValid(ally) ||
                ally.Visuals == null ||
                !GodotObject.IsInstanceValid(ally.Visuals))
                continue;
            if (MathF.Abs(ally.Visuals.DefaultScale - AllyVisualScale) <= 0.001f)
                continue;
            bool untouchedScale = (ally.Visuals.Scale - Vector2.One).LengthSquared() < 0.001f;
            if (untouchedScale)
                ally.SetScaleAndHue(AllyVisualScale, 0f);
            ally.SetDefaultScaleTo(AllyVisualScale, 0f);
        }
    }

    private void EnsureCinematicOverlays()
    {
        if (_frontWaveOverlay == null || !GodotObject.IsInstanceValid(_frontWaveOverlay))
            return;

        _vignetteOverlay = _frontWaveOverlay.GetNodeOrNull<TextureRect>("CinematicVignetteOverlay");
        if (_vignetteOverlay == null)
        {
            _vignetteOverlay = new TextureRect
            {
                Name = "CinematicVignetteOverlay",
                OffsetLeft = -1382.4f,
                OffsetTop = -648.0f,
                OffsetRight = 1382.4f,
                OffsetBottom = 648.0f,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                Texture = GetOrCreateVignetteTexture(),
                Modulate = new Color(1.0f, 1.0f, 1.0f, 0.0f),
                Visible = false,
            };
            _frontWaveOverlay.AddChild(_vignetteOverlay);
        }

        _flashOverlay = _frontWaveOverlay.GetNodeOrNull<ColorRect>("CinematicFlashOverlay");
        if (_flashOverlay == null)
        {
            _flashOverlay = new ColorRect
            {
                Name = "CinematicFlashOverlay",
                OffsetLeft = -1382.4f,
                OffsetTop = -648.0f,
                OffsetRight = 1382.4f,
                OffsetBottom = 648.0f,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Color = new Color(1.00f, 0.98f, 0.91f, 0.0f),
                Visible = false,
            };
            _frontWaveOverlay.AddChild(_flashOverlay);
        }

        _lastVignetteAlpha = 0.0f;
        _lastFlashAlpha = 0.0f;
    }

    private static GradientTexture2D GetOrCreateVignetteTexture()
    {
        if (_sharedVignetteTexture != null && GodotObject.IsInstanceValid(_sharedVignetteTexture))
            return _sharedVignetteTexture;

        var gradient = new Gradient
        {
            Offsets = [0.0f, 0.42f, 1.0f],
            Colors =
            [
                new Color(0.02f, 0.015f, 0.05f, 0.0f),
                new Color(0.02f, 0.015f, 0.05f, 0.0f),
                new Color(0.015f, 0.012f, 0.038f, 0.72f),
            ],
        };
        _sharedVignetteTexture = new GradientTexture2D
        {
            Gradient = gradient,
            Width = 128,
            Height = 128,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1.0f, 0.0f),
        };
        return _sharedVignetteTexture;
    }

    private void RestoreAllyAmbientTint()
    {
        Control? allyContainer = _cachedAllyContainer != null && GodotObject.IsInstanceValid(_cachedAllyContainer)
            ? _cachedAllyContainer
            : (_lastTintedAllyCount > 0 && IsInsideTree()
                ? GetCachedAllyContainer(NCombatRoom.Instance?.SceneContainer ?? GetParent()?.GetParent()?.GetParent() as Control)
                : null);

        if (allyContainer != null && GodotObject.IsInstanceValid(allyContainer))
        {
            int count = allyContainer.GetChildCount();
            for (int i = 0; i < count; i++)
            {
                if (allyContainer.GetChild(i) is NCreature ally &&
                    GodotObject.IsInstanceValid(ally) &&
                    ally.Visuals != null &&
                    GodotObject.IsInstanceValid(ally.Visuals))
                {
                    ally.Visuals.Modulate = Colors.White;
                }
            }
        }

        _lastAllyTint = new Color(-1f, -1f, -1f, -1f);
        _lastTintedAllyCount = -1;
    }

    private void RestoreAllyMotionOffset()
    {
        Control? allyContainer = _cachedAllyContainer != null && GodotObject.IsInstanceValid(_cachedAllyContainer)
            ? _cachedAllyContainer
            : null;
        if (allyContainer != null && _hasBaseAllyContainerPos)
            allyContainer.Position = _baseAllyContainerPos;

        _lastAppliedAllyMotionDelta = Vector2.Zero;
        _currentCarriageMotionRig = Vector2.Zero;
        _hasBaseAllyContainerPos = false;
    }

    private static int ResolveDuckAudioBusIndex()
    {
        int sunMoonIdx = SunAndMoonBossMusicController.TryGetActiveDuckBusIndex();
        if (sunMoonIdx >= 0)
            return sunMoonIdx;
        int bgmIdx = AudioServer.GetBusIndex("BGM");
        if (bgmIdx >= 0)
            return bgmIdx;
        int musicIdx = AudioServer.GetBusIndex("Music");
        if (musicIdx >= 0)
            return musicIdx;
        return AudioServer.GetBusIndex("Master");
    }

    internal static void CancelActiveAudioDuck(int resetBusIdx = -1)
    {
        NSunAndMoonBossBackground? active = _activeInstance;
        if (active != null && GodotObject.IsInstanceValid(active))
        {
            if (resetBusIdx >= 0 && active._hasActiveAudioDuck && active._duckedAudioBusIndex == resetBusIdx)
            {
                active._audioDuckGeneration++;
                if (active._audioDuckTween != null && GodotObject.IsInstanceValid(active._audioDuckTween))
                    active._audioDuckTween.Kill();
                active._audioDuckTween = null;
                active._hasActiveAudioDuck = false;
                active._duckedAudioBusIndex = -1;
                active._duckedAudioOriginalDb = 0.0f;
            }
            else
            {
                active.RestoreDuckedAudioBusImmediate();
            }
        }
        Interlocked.Increment(ref _busResetGeneration);
    }

    private void ApplyDuckedBusVolume(int busIdx, float volumeDb, int instanceGen, int busResetGen)
    {
        if (instanceGen != _audioDuckGeneration ||
            busResetGen != Volatile.Read(ref _busResetGeneration) ||
            _presentationEnded ||
            !GodotObject.IsInstanceValid(this) ||
            !IsInsideTree())
        {
            if (instanceGen == _audioDuckGeneration)
            {
                if (_audioDuckTween != null && GodotObject.IsInstanceValid(_audioDuckTween))
                    _audioDuckTween.Kill();
                _audioDuckTween = null;
                _hasActiveAudioDuck = false;
                _duckedAudioBusIndex = -1;
                _duckedAudioOriginalDb = 0.0f;
            }
            return;
        }
        if (_hasActiveAudioDuck && _duckedAudioBusIndex == busIdx && busIdx >= 0 && busIdx < AudioServer.BusCount)
            AudioServer.SetBusVolumeDb(busIdx, volumeDb);
    }

    private void FinishDuckedAudioBusFromTween(int instanceGen, int busResetGen)
    {
        if (instanceGen != _audioDuckGeneration)
            return;
        if (busResetGen != Volatile.Read(ref _busResetGeneration) || _presentationEnded)
        {
            _audioDuckTween = null;
            _hasActiveAudioDuck = false;
            _duckedAudioBusIndex = -1;
            _duckedAudioOriginalDb = 0.0f;
            return;
        }
        FinishDuckedAudioBus();
    }

    private void FinishDuckedAudioBus()
    {
        _audioDuckTween = null;
        if (!_hasActiveAudioDuck)
            return;

        if (_audioDuckBusResetGen == Volatile.Read(ref _busResetGeneration) &&
            _duckedAudioBusIndex >= 0 && _duckedAudioBusIndex < AudioServer.BusCount)
            AudioServer.SetBusVolumeDb(_duckedAudioBusIndex, _duckedAudioOriginalDb);
        _hasActiveAudioDuck = false;
        _duckedAudioBusIndex = -1;
        _duckedAudioOriginalDb = 0.0f;
    }

    private void RestoreDuckedAudioBusImmediate()
    {
        _audioDuckGeneration++;
        if (_audioDuckTween != null && GodotObject.IsInstanceValid(_audioDuckTween))
            _audioDuckTween.Kill();
        FinishDuckedAudioBus();
    }

    private void CleanupCombatOnlyEffects()
    {
        _tidalStage = TidalSurgeStage.Idle;
        _tideFloodLevel = 0.0f;
        _tideRecede = 0.0f;
        _tideHitPulse = 0.0f;
        _solarFlareStage = SolarFlareStage.Idle;
        _flareLevel = 0.0f;
        _flareRecede = 0.0f;
        _flareHitPulse = 0.0f;
        _hurtFlash = 0.0f;
        _moonHurtFlash = 0.0f;
        _sunHurtFlash = 0.0f;
        _strikePulse = 0.0f;
        ResetMoonHurtRecoil();
        RestoreAllyAmbientTint();
        RestoreAllyMotionOffset();
        RestoreDuckedAudioBusImmediate();
        SetParticlesEmitting(_seaSprayParticles, false);
        SetParticlesEmitting(_frostShardParticles, false);
        SetParticlesEmitting(_solarEmberParticles, false);
        SetParticlesEmitting(_bloodEmberParticles, false);
        SetParticlesEmitting(_eclipseCoronaParticles, false);
    }

    private void SettleEclipseDeathAfterCombatEnd()
    {
        EclipseDeathFrameState finalDawn = EvaluateEclipseDeathState(1.0f);
        ApplyEclipseDeathToFields(in finalDawn, applyShake: true);
        _eclipseDeathActive = false;
        _eclipseDeathDawnSettled = true;
        _cinematicZoom = 1.0f;
        _cinematicFlashMix = 0.0f;
        _cinematicVignetteMix = 0.0f;
        _cameraShakeIntensity = 0.0f;
        _detFlashMix = null;
        _detVignetteMix = null;
        _detZoomScale = null;
        _lastVignetteAlpha = 0.0f;
        _lastFlashAlpha = 0.0f;
        if (_carriageMotionRoot != null && GodotObject.IsInstanceValid(_carriageMotionRoot))
        {
            _lastCarriagePos = Vector2.Zero;
            _lastCarriageRotDeg = 0.0f;
            _carriageMotionRoot.Position = Vector2.Zero;
            _carriageMotionRoot.RotationDegrees = 0.0f;
        }
        if (_vignetteOverlay != null && GodotObject.IsInstanceValid(_vignetteOverlay))
            _vignetteOverlay.Visible = false;
        if (_flashOverlay != null && GodotObject.IsInstanceValid(_flashOverlay))
            _flashOverlay.Visible = false;
        CleanupCombatOnlyEffects();
        if (GodotObject.IsInstanceValid(this) && IsInsideTree())
            SyncChamberTransform();
    }

    private void OnCombatEnded(CombatRoom room)
    {
        if (room.Encounter is not ThingsSunAndMoonBossEncounter)
            return;

        // Keep the 5-beat Phase 3 Eclipse death finale ("日月解离 · 归序黎明") running through
        // Beat 5 morning dawn instead of aborting/freezing at frame 0 when CombatEnded fires.
        if (_eclipseDeathActive && !_detEclipseDeathProgress.HasValue)
        {
            _combatEndedDuringEclipseDeath = true;
            CleanupCombatOnlyEffects();
            if (EclipseDeathProgress >= 1.0f)
            {
                SettleEclipseDeathAfterCombatEnd();
                if (GodotObject.IsInstanceValid(this) && IsInsideTree())
                    ApplyFrameUniforms();
            }
            else if (GodotObject.IsInstanceValid(this) && IsInsideTree())
            {
                SyncChamberTransform();
                ApplyFrameUniforms();
            }
            return;
        }

        if (_eclipseDeathDawnSettled)
        {
            CleanupCombatOnlyEffects();
            return;
        }

        _presentationEnded = true;
        ResetEclipseDeathState();
        CleanupCombatOnlyEffects();
        _cinematicZoom = 1.0f;
        _cinematicFlashMix = 0.0f;
        _cinematicVignetteMix = 0.0f;
        _cameraShakeIntensity = 0.0f;
        _detFlashMix = null;
        _detVignetteMix = null;
        _detZoomScale = null;
        _lastVignetteAlpha = 0.0f;
        _lastFlashAlpha = 0.0f;
        if (_carriageMotionRoot != null && GodotObject.IsInstanceValid(_carriageMotionRoot))
        {
            _lastCarriagePos = Vector2.Zero;
            _lastCarriageRotDeg = 0.0f;
            _carriageMotionRoot.Position = Vector2.Zero;
            _carriageMotionRoot.RotationDegrees = 0.0f;
        }
        if (_vignetteOverlay != null && GodotObject.IsInstanceValid(_vignetteOverlay))
            _vignetteOverlay.Visible = false;
        if (_flashOverlay != null && GodotObject.IsInstanceValid(_flashOverlay))
            _flashOverlay.Visible = false;
        if (GodotObject.IsInstanceValid(this) && IsInsideTree())
            SyncChamberTransform();
    }
}
