using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Screens.Bestiary;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Monsters;

namespace STS2_Things.Visuals;

/// <summary>
/// Dedicated Bestiary presenter for Act 3 Journey Boss “日与月” ("Sun and Moon") across all 3 celestial phases:
/// <see cref="ThingsMoonCelestial"/> (Phase 1 Moon), <see cref="ThingsSunCelestial"/> (Phase 2 Colossal Sun),
/// and <see cref="ThingsEclipseCelestial"/> (Phase 3 Total Solar Eclipse).
/// Renders the live 3D volumetric celestial orb &amp; coastal ocean shaders centered inside the safe Bestiary window
/// without mutating <see cref="NSunAndMoonBossBackground.Current"/>, and drives every move preview via
/// <see cref="BestiaryMonsterMove.FromAction"/>.
/// </summary>
public sealed partial class NBestiaryLayoutSunAndMoon : NBestiaryLayout
{
    private const string SeaShaderPath = "res://shaders/backgrounds/sun_and_moon_sea_backdrop.gdshader";
    private const string SeaLowPerfShaderPath = "res://shaders/backgrounds/sun_and_moon_sea_backdrop_lowperf.gdshader";
    private const string OrbShaderPath = "res://shaders/backgrounds/sun_and_moon_celestial_orb.gdshader";
    private const string OrbLowPerfShaderPath = "res://shaders/backgrounds/sun_and_moon_celestial_orb_lowperf.gdshader";
    private const string MoonTexPath = "res://images/rooms/sun_and_moon/moon_surface_equirect.png";
    private const string SunTexPath = "res://images/rooms/sun_and_moon/sun_surface_equirect.png";

    // Centered Bestiary safe showcase window on 1920x1080: x = [490, 1470] (w=980), y = [190, 850] (h=660).
    private const float StageOffsetLeft = -470f;
    private const float StageOffsetRight = 510f;
    private const float StageOffsetTop = -350f;
    private const float StageOffsetBottom = 310f;

    // Preserve exact 32:15 (2.1333:1) aspect matching sun_and_moon_celestial_orb.gdshader's ASPECT constant
    // so celestial spheres render as mathematically perfect circles inside the 980x660 clipped Bestiary stage!
    private const float CanvasHeight = 960.0f;
    private const float CanvasWidth = CanvasHeight * (32.0f / 15.0f); // 2048.0f -> exact 32:15 aspect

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

    private enum PreviewForm
    {
        Moon = 0,
        Sun = 1,
        Eclipse = 2,
    }

    private Control? _stageClip;
    private ColorRect? _oceanRect;
    private ShaderMaterial? _oceanMat;
    private DirtyShaderCache? _oceanCache;
    private ColorRect? _orbRect;
    private ShaderMaterial? _orbMat;
    private DirtyShaderCache? _orbCache;
    private NCreature? _creature;
    private bool _perfProfileSubscribed;

    private PreviewForm _form = PreviewForm.Moon;
    private float _elapsed;
    private float _travel;
    private float _moonSpin = 0.08f;
    private float _sunSpin = 0.14f;

    private float _bloodMix;
    private float _targetBloodMix;
    private float _frostMix;
    private float _targetFrostMix;
    private float _scorchMix;
    private float _targetScorchMix;
    private float _zenithMix;
    private float _targetZenithMix;
    private float _flareIntensity;
    private float _targetFlareIntensity;
    private float _eclipseMeltMix;
    private float _targetEclipseMeltMix;
    private float _diamondPulse;
    private float _strikePulse;
    private float _hurtFlash;
    private float _tidePulse;
    private float _syzygyLevel = 0.66f;
    private float _moonRise = 1.0f;
    private float _targetMoonRise = 1.0f;
    private float _sunRise;
    private float _targetSunRise;
    private float _eclipseMix;
    private float _targetEclipseMix;
    private float _previewDecayTimer;

    public static NBestiaryLayoutSunAndMoon Create() => new();

    public override void _Ready()
    {
        if (!_perfProfileSubscribed)
        {
            Config.ThingsPerfProfile.Changed += OnPerfProfileChanged;
            _perfProfileSubscribed = true;
        }
        EnsureInitialized();
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (_perfProfileSubscribed)
        {
            Config.ThingsPerfProfile.Changed -= OnPerfProfileChanged;
            _perfProfileSubscribed = false;
        }
    }

    private void OnPerfProfileChanged()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;

        ApplyPerfProfile();
        if (IsInsideTree())
            ApplyUniforms();
    }

    private void ApplyPerfProfile()
    {
        if (Config.ThingsPerfProfile.SyncMaterialShaderVariant(_oceanMat, SeaShaderPath, SeaLowPerfShaderPath))
            _oceanCache?.Clear();
        if (Config.ThingsPerfProfile.SyncMaterialShaderVariant(_orbMat, OrbShaderPath, OrbLowPerfShaderPath))
            _orbCache?.Clear();

        float mobileMode = (Config.ThingsPerfProfile.IsLowPerfEnabled && Config.ThingsPerfProfile.IsMobileHardware()) ? 1.0f : 0.0f;
        _oceanCache?.SetFloat(ParamMobileMode, mobileMode);
        _orbCache?.SetFloat(ParamMobileMode, mobileMode);
    }

    public override void Cleanup()
    {
        _creature?.QueueFreeSafely();
        _creature = null;
    }

    public override IEnumerable<NCreature> GetCreatures()
    {
        if (_creature == null || !GodotObject.IsInstanceValid(_creature))
            return Array.Empty<NCreature>();
        return [_creature];
    }

    public override List<BestiaryMonsterMove> Setup(BestiaryEntry entry, Tween tween)
    {
        EnsureInitialized();
        Cleanup();

        MonsterModel monsterModel = (entry.monsterModel ?? ModelDb.Monster<ThingsMoonCelestial>()).ToMutable();
        monsterModel.Rng = Rng.Chaotic;
        monsterModel.RunRng = new RunRngSet(Rng.Chaotic);
        monsterModel.SetUpForCombat();

        _form = monsterModel switch
        {
            ThingsEclipseCelestial => PreviewForm.Eclipse,
            ThingsSunCelestial => PreviewForm.Sun,
            _ => PreviewForm.Moon,
        };

        ResetToFormIdle();

        Creature entity = new Creature(monsterModel, CombatSide.Enemy, null)
        {
            CombatState = NullCombatState.Instance
        };
        _creature = NCreature.Create(entity);
        if (_creature != null && _stageClip != null)
        {
            _stageClip.AddChildSafely(_creature);
            _creature.SetupForBestiary();
            _creature.Position = new Vector2(490f, 430f);
        }

        if (_stageClip != null)
        {
            _stageClip.Modulate = new Color(1f, 1f, 1f, 0f);
            if (tween != null && GodotObject.IsInstanceValid(tween))
                tween.TweenProperty(_stageClip, "modulate", Colors.White, 0.25);
            else
                _stageClip.Modulate = Colors.White;
        }

        ApplyUniforms();
        return BuildMoves(monsterModel);
    }

    public override void _Process(double delta)
    {
        if (_orbMat == null || _oceanMat == null)
            return;

        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        _elapsed += dt;
        _travel += dt * 0.22f;
        _moonSpin = (_moonSpin + dt * 0.020f) % 1.0f;
        _sunSpin = (_sunSpin + dt * 0.016f) % 1.0f;

        if (_previewDecayTimer > 0f)
        {
            _previewDecayTimer -= dt;
            if (_previewDecayTimer <= 0f)
                ReturnTargetsToIdle();
        }

        _moonRise = Mathf.MoveToward(_moonRise, _targetMoonRise, dt * 0.85f);
        _sunRise = Mathf.MoveToward(_sunRise, _targetSunRise, dt * 0.85f);
        _eclipseMix = Mathf.MoveToward(_eclipseMix, _targetEclipseMix, dt * 0.90f);
        _bloodMix = Mathf.MoveToward(_bloodMix, _targetBloodMix, dt * 2.0f);
        _frostMix = Mathf.MoveToward(_frostMix, _targetFrostMix, dt * 2.0f);
        _scorchMix = Mathf.MoveToward(_scorchMix, _targetScorchMix, dt * 2.0f);
        _zenithMix = Mathf.MoveToward(_zenithMix, _targetZenithMix, dt * 2.0f);
        _flareIntensity = Mathf.MoveToward(_flareIntensity, _targetFlareIntensity, dt * 2.2f);
        _eclipseMeltMix = Mathf.MoveToward(_eclipseMeltMix, _targetEclipseMeltMix, dt * 2.0f);

        if (_diamondPulse > 0.001f)
            _diamondPulse = MathF.Max(0f, _diamondPulse - dt * 1.45f);
        if (_strikePulse > 0.001f)
            _strikePulse = MathF.Max(0f, _strikePulse - dt * 1.85f);
        if (_hurtFlash > 0.001f)
            _hurtFlash = MathF.Max(0f, _hurtFlash - dt * 2.8f);
        if (_tidePulse > 0.001f)
            _tidePulse = MathF.Max(0f, _tidePulse - dt * 1.4f);

        ApplyUniforms();
    }

    private void EnsureInitialized()
    {
        if (_stageClip != null && GodotObject.IsInstanceValid(_stageClip))
            return;

        Name = "BestiaryLayoutSunAndMoon";
        SetAnchorsPreset(LayoutPreset.FullRect);
        OffsetLeft = 0f;
        OffsetTop = 0f;
        OffsetRight = 0f;
        OffsetBottom = 0f;
        MouseFilter = MouseFilterEnum.Ignore;

        _stageClip = new Control
        {
            Name = "SunAndMoonBestiaryStage",
            AnchorLeft = 0.5f,
            AnchorTop = 0.5f,
            AnchorRight = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = StageOffsetLeft,
            OffsetRight = StageOffsetRight,
            OffsetTop = StageOffsetTop,
            OffsetBottom = StageOffsetBottom,
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_stageClip);

        float stageW = StageOffsetRight - StageOffsetLeft;
        float canvasLeft = (stageW - CanvasWidth) * 0.5f;

        Shader? seaShader = LoadAsset<Shader>(Config.ThingsPerfProfile.IsLowPerfEnabled ? SeaLowPerfShaderPath : SeaShaderPath)
            ?? LoadAsset<Shader>(SeaShaderPath);
        Shader? orbShader = LoadAsset<Shader>(Config.ThingsPerfProfile.IsLowPerfEnabled ? OrbLowPerfShaderPath : OrbShaderPath)
            ?? LoadAsset<Shader>(OrbShaderPath);
        Texture2D? moonTex = LoadAsset<Texture2D>(MoonTexPath);
        Texture2D? sunTex = LoadAsset<Texture2D>(SunTexPath);

        if (seaShader != null)
        {
            _oceanMat = new ShaderMaterial { Shader = seaShader };
            _oceanCache = new DirtyShaderCache(_oceanMat);
            _oceanMat.SetShaderParameter("has_sky_occluder_mask", 0.0f);
            _oceanMat.SetShaderParameter("sea_horizon_y", 0.39f);
            _oceanMat.SetShaderParameter("cutoff_y", 0.72f);

            _oceanRect = new ColorRect
            {
                Name = "BestiaryOceanBackdrop",
                Material = _oceanMat,
                Position = new Vector2(canvasLeft, 0f),
                Size = new Vector2(CanvasWidth, CanvasHeight),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _stageClip.AddChild(_oceanRect);
        }

        if (orbShader != null)
        {
            _orbMat = new ShaderMaterial { Shader = orbShader };
            _orbCache = new DirtyShaderCache(_orbMat);
            if (moonTex != null)
                _orbMat.SetShaderParameter("moon_tex", moonTex);
            if (sunTex != null)
                _orbMat.SetShaderParameter("sun_tex", sunTex);
            _orbMat.SetShaderParameter("has_sky_occluder_mask", 0.0f);
            _orbMat.SetShaderParameter("sea_horizon_y", 0.39f);
            _orbMat.SetShaderParameter("pole_opacity", 0.0f);
            _orbMat.SetShaderParameter("viaduct_strength", 0.0f);

            _orbRect = new ColorRect
            {
                Name = "BestiaryOrbLayer",
                Material = _orbMat,
                Position = new Vector2(canvasLeft, 0f),
                Size = new Vector2(CanvasWidth, CanvasHeight),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _stageClip.AddChild(_orbRect);
            if (ThingsChristmasHatCatalog.IsSeasonActive())
            {
                NThingsChristmasHat.CreateDynamic(
                    _stageClip,
                    ComputeBestiaryCelestialHatPose,
                    ThingsChristmasHatVariant.ClassicLeft,
                    nodeName: "SunAndMoonBestiaryChristmasHat",
                    insertAfterSibling: _orbRect);
            }
        }

        ApplyPerfProfile();
    }

    private ThingsChristmasHatDynamicPose? ComputeBestiaryCelestialHatPose()
    {
        if (_orbRect == null || !GodotObject.IsInstanceValid(_orbRect) || !_orbRect.IsInsideTree())
            return null;

        float rise = _form == PreviewForm.Sun ? _sunRise : _moonRise;
        if (rise < 0.10f)
            return null;

        float orbY = _form switch
        {
            PreviewForm.Eclipse => 0.215f,
            PreviewForm.Sun => Mathf.Lerp(0.48f, 0.205f, _sunRise),
            _ => Mathf.Lerp(0.45f, 0.200f, _moonRise),
        };
        float orbR = _form switch
        {
            PreviewForm.Eclipse => 0.154f,
            PreviewForm.Sun => 0.162f,
            _ => 0.132f,
        };
        float bob = _form == PreviewForm.Sun
            ? MathF.Sin(_elapsed * 0.75f + 0.6f) * 0.003f
            : MathF.Sin(_elapsed * 0.9f) * 0.003f;

        Vector2 topUv = new(0.50f, orbY + bob - (orbR * (_form == PreviewForm.Moon ? 0.80f : 0.72f)));
        Vector2 localInOrb = new(topUv.X * CanvasWidth, topUv.Y * CanvasHeight);
        Transform2D orbGlobal = _orbRect.GetGlobalTransform();
        Vector2 globalPos = orbGlobal * localInOrb;
        float globalScaleY = MathF.Max(0.1f, orbGlobal.Y.Length());
        float hatWidth = 2f * orbR * CanvasHeight * globalScaleY * (_form == PreviewForm.Moon ? 0.58f : 0.40f);

        return new ThingsChristmasHatDynamicPose(
            GlobalPosition: globalPos,
            GlobalRotationRad: Mathf.DegToRad(-6f),
            HatWidthPx: hatWidth,
            Visible: true,
            Modulate: new Color(1f, 1f, 1f, Mathf.Clamp((rise - 0.10f) / 0.25f, 0f, 1f)));
    }

    private void ResetToFormIdle()
    {
        _bloodMix = _targetBloodMix = 0f;
        _frostMix = _targetFrostMix = 0f;
        _scorchMix = _targetScorchMix = 0f;
        _zenithMix = _targetZenithMix = 0f;
        _flareIntensity = _targetFlareIntensity = 0f;
        _eclipseMeltMix = _targetEclipseMeltMix = 0f;
        _diamondPulse = 0f;
        _strikePulse = 0f;
        _hurtFlash = 0f;
        _tidePulse = 0f;
        _previewDecayTimer = 0f;
        _syzygyLevel = 0.66f;

        switch (_form)
        {
            case PreviewForm.Moon:
                _moonRise = _targetMoonRise = 1.0f;
                _sunRise = _targetSunRise = 0.0f;
                _eclipseMix = _targetEclipseMix = 0.0f;
                break;
            case PreviewForm.Sun:
                _moonRise = _targetMoonRise = 0.0f;
                _sunRise = _targetSunRise = 1.0f;
                _eclipseMix = _targetEclipseMix = 0.0f;
                break;
            case PreviewForm.Eclipse:
                _moonRise = _targetMoonRise = 1.0f;
                _sunRise = _targetSunRise = 1.0f;
                _eclipseMix = _targetEclipseMix = 1.0f;
                break;
        }
    }

    private void ReturnTargetsToIdle()
    {
        _targetBloodMix = 0f;
        _targetFrostMix = 0f;
        _targetScorchMix = 0f;
        _targetZenithMix = 0f;
        _targetFlareIntensity = 0f;
        _targetEclipseMeltMix = 0f;
        _targetMoonRise = _form is PreviewForm.Moon or PreviewForm.Eclipse ? 1.0f : 0.0f;
        _targetSunRise = _form is PreviewForm.Sun or PreviewForm.Eclipse ? 1.0f : 0.0f;
        _targetEclipseMix = _form == PreviewForm.Eclipse ? 1.0f : 0.0f;
    }

    private void ApplyUniforms()
    {
        float dayMix = _form == PreviewForm.Moon ? 0.0f : 1.0f;
        float dawnMix = _form == PreviewForm.Moon ? 0.0f : 1.0f;
        float moonY = _form == PreviewForm.Eclipse
            ? Mathf.Lerp(0.42f, 0.215f, _moonRise)
            : Mathf.Lerp(0.45f, 0.200f, _moonRise);
        float sunY = _form == PreviewForm.Eclipse
            ? 0.215f
            : Mathf.Lerp(0.48f, 0.205f, _sunRise);
        float moonR = _form == PreviewForm.Eclipse ? 0.1518f : 0.132f;
        float sunR = _form == PreviewForm.Eclipse ? 0.154f : 0.162f;

        Vector2 moonCenter = new(0.50f, moonY + MathF.Sin(_elapsed * 0.9f) * 0.003f);
        Vector2 sunCenter = new(0.50f, sunY + MathF.Sin(_elapsed * 0.75f + 0.6f) * 0.003f);
        float moonLum = 1.0f + _bloodMix * 1.15f + _frostMix * 0.22f + _strikePulse * 0.45f;
        float sunLum = 1.06f + _zenithMix * 1.35f + _scorchMix * 0.26f + _diamondPulse * 1.25f + _strikePulse * 0.45f;

        float mobileMode = (Config.ThingsPerfProfile.IsLowPerfEnabled && Config.ThingsPerfProfile.IsMobileHardware()) ? 1.0f : 0.0f;

        if (_oceanCache != null)
        {
            _oceanCache.SetFloat(ParamMobileMode, mobileMode);
            _oceanCache.SetFloat(ParamTimeSec, _elapsed);
            _oceanCache.SetFloat(ParamTravelOffset, _travel);
            _oceanCache.SetFloat(ParamMoonRiseProgress, _moonRise);
            _oceanCache.SetVec2(ParamMoonCenterUv, moonCenter);
            _oceanCache.SetFloat(ParamMoonRadiusY, moonR);
            _oceanCache.SetFloat(ParamMoonLuminance, moonLum);
            _oceanCache.SetFloat(ParamBloodMoonMix, _bloodMix);
            _oceanCache.SetFloat(ParamFrostChillMix, _frostMix);
            _oceanCache.SetFloat(ParamTideLevel, 0.45f);
            _oceanCache.SetFloat(ParamTideSurgeLift, _tidePulse * 0.55f);
            _oceanCache.SetFloat(ParamStrikePulse, _strikePulse);
            _oceanCache.SetFloat(ParamDawnProgress, dawnMix);
            _oceanCache.SetFloat(ParamSunDaylightMix, dayMix);
            _oceanCache.SetFloat(ParamSunRiseProgress, _sunRise);
            _oceanCache.SetVec2(ParamSunCenterUv, sunCenter);
            _oceanCache.SetFloat(ParamSunRadiusY, sunR);
            _oceanCache.SetFloat(ParamSunLuminance, sunLum);
            _oceanCache.SetFloat(ParamZenithBlazeMix, _zenithMix);
            _oceanCache.SetFloat(ParamSolarScorchMix, _scorchMix);
            _oceanCache.SetFloat(ParamFlareIntensity, _flareIntensity);
            _oceanCache.SetFloat(ParamFlareHitPulse, _strikePulse);
            _oceanCache.SetFloat(ParamEclipseMix, _eclipseMix);
            _oceanCache.SetFloat(ParamEclipseWarning, 0.0f);
            _oceanCache.SetFloat(ParamDiamondRingPulse, _diamondPulse);
            _oceanCache.SetFloat(ParamSyzygyLevel, _syzygyLevel);
        }

        if (_orbCache != null)
        {
            _orbCache.SetFloat(ParamMobileMode, mobileMode);
            _orbCache.SetFloat(ParamTimeSec, _elapsed);
            _orbCache.SetFloat(ParamTravelOffset, _travel);
            _orbCache.SetFloat(ParamMoonRiseProgress, _moonRise);
            _orbCache.SetVec2(ParamMoonCenterUv, moonCenter);
            _orbCache.SetFloat(ParamMoonRadiusY, moonR);
            _orbCache.SetFloat(ParamMoonSpin, _moonSpin);
            _orbCache.SetFloat(ParamMoonLuminance, moonLum);
            _orbCache.SetFloat(ParamBloodMoonMix, _bloodMix);
            _orbCache.SetFloat(ParamFrostChillMix, _frostMix);
            _orbCache.SetFloat(ParamTideLevel, 0.45f);
            _orbCache.SetFloat(ParamTideSurgeLift, _tidePulse * 0.55f);
            _orbCache.SetFloat(ParamTidePulse, _tidePulse);
            _orbCache.SetFloat(ParamDawnProgress, dawnMix);
            _orbCache.SetFloat(ParamSunDaylightMix, dayMix);
            _orbCache.SetFloat(ParamSunRiseProgress, _sunRise);
            _orbCache.SetVec2(ParamSunCenterUv, sunCenter);
            _orbCache.SetFloat(ParamSunRadiusY, sunR);
            _orbCache.SetFloat(ParamSunSpin, _sunSpin);
            _orbCache.SetFloat(ParamSunLuminance, sunLum);
            _orbCache.SetFloat(ParamZenithBlazeMix, _zenithMix);
            _orbCache.SetFloat(ParamSolarScorchMix, _scorchMix);
            _orbCache.SetFloat(ParamFlarePulse, _flareIntensity * 0.45f);
            _orbCache.SetFloat(ParamFlareIntensity, _flareIntensity);
            _orbCache.SetFloat(ParamFlareHitPulse, _strikePulse);
            _orbCache.SetFloat(ParamStrikePulse, _strikePulse);
            _orbCache.SetFloat(ParamHurtFlash, _hurtFlash);
            _orbCache.SetFloat(ParamMoonHurtFlash, _form != PreviewForm.Sun ? _hurtFlash : 0.0f);
            _orbCache.SetFloat(ParamSunHurtFlash, _form == PreviewForm.Sun ? _hurtFlash : 0.0f);
            _orbCache.SetFloat(ParamEclipseMix, _eclipseMix);
            _orbCache.SetFloat(ParamEclipseWarning, 0.0f);
            _orbCache.SetFloat(ParamDiamondRingPulse, _diamondPulse);
            _orbCache.SetFloat(ParamSyzygyLevel, _syzygyLevel);
            _orbCache.SetFloat(ParamEclipseMeltMix, _eclipseMeltMix);
        }
    }

    private List<BestiaryMonsterMove> BuildMoves(MonsterModel model)
    {
        return _form switch
        {
            PreviewForm.Sun =>
            [
                BestiaryMonsterMove.FromAction(MoveName(model, "SOLAR_RAY"), () => TriggerMove(() => _strikePulse = 0.85f, "event:/sfx/enemy/enemy_attacks/torch_head_amalgam/torch_head_amalgam_beam", 1.8f)),
                BestiaryMonsterMove.FromAction(MoveName(model, "SOLAR_PROMINENCE"), () => TriggerMove(() => { _targetFlareIntensity = 1.0f; _strikePulse = 0.7f; }, "event:/sfx/enemy/enemy_attacks/obscura/obscura_attack", 2.4f)),
                BestiaryMonsterMove.FromAction(MoveName(model, "SCORCHING_HALO"), () => TriggerMove(() => _targetScorchMix = 1.0f, "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_cast_shield", 2.4f)),
                BestiaryMonsterMove.FromAction(MoveName(model, "ZENITH_BLAZE"), () => TriggerMove(() => { _targetZenithMix = 1.0f; _strikePulse = 1.0f; }, "event:/sfx/enemy/enemy_attacks/torch_head_amalgam/torch_head_amalgam_beam", 2.6f)),
                BestiaryMonsterMove.FromAction(MoveName(model, "SOLAR_ECLIPSE_DUSK"), () => TriggerMove(() => _strikePulse = 0.72f, "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_soul_beam", 1.8f)),
                BestiaryMonsterMove.FromAction(new LocString("bestiary", "ACTION_NAME.hurt"), () => TriggerMove(() => _hurtFlash = 1.0f, model.HurtSfx, 1.0f)),
                BestiaryMonsterMove.FromAction(new LocString("bestiary", "ACTION_NAME.die"), () => TriggerMove(() => _targetSunRise = 0.0f, model.DeathSfx, 2.4f)),
            ],
            PreviewForm.Eclipse =>
            [
                BestiaryMonsterMove.FromAction(MoveName(model, "TOTALITY_DESCENT"), () => TriggerMove(() => { _strikePulse = 0.88f; _syzygyLevel = 0.75f; }, "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_soul_beam", 2.0f)),
                BestiaryMonsterMove.FromAction(MoveName(model, "CORONAL_MELT"), () => TriggerMove(() => { _targetEclipseMeltMix = 1.0f; _syzygyLevel = 0.90f; }, "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_cast_shield", 2.5f)),
                BestiaryMonsterMove.FromAction(MoveName(model, "CORONAL_MAELSTROM"), () => TriggerMove(() => { _targetFlareIntensity = 1.0f; _tidePulse = 1.0f; _strikePulse = 0.82f; }, "event:/sfx/enemy/enemy_attacks/obscura/obscura_attack", 2.6f)),
                BestiaryMonsterMove.FromAction(MoveName(model, "DIAMOND_RING"), () => TriggerMove(() => { _diamondPulse = 1.0f; _strikePulse = 1.0f; _syzygyLevel = 1.0f; }, "event:/sfx/enemy/enemy_attacks/torch_head_amalgam/torch_head_amalgam_beam", 2.6f)),
                BestiaryMonsterMove.FromAction(new LocString("bestiary", "ACTION_NAME.hurt"), () => TriggerMove(() => _hurtFlash = 1.0f, model.HurtSfx, 1.0f)),
                BestiaryMonsterMove.FromAction(new LocString("bestiary", "ACTION_NAME.die"), () => TriggerMove(() => { _targetMoonRise = 0.0f; _targetEclipseMix = 0.0f; }, model.DeathSfx, 2.6f)),
            ],
            _ =>
            [
                BestiaryMonsterMove.FromAction(MoveName(model, "LUNAR_PULL"), () => TriggerMove(() => _strikePulse = 0.75f, "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_soul_beam", 1.8f)),
                BestiaryMonsterMove.FromAction(MoveName(model, "TIDAL_SURGE"), () => TriggerMove(() => _tidePulse = 1.0f, "event:/sfx/enemy/enemy_attacks/obscura/obscura_attack", 2.2f)),
                BestiaryMonsterMove.FromAction(MoveName(model, "FROST_MOON"), () => TriggerMove(() => _targetFrostMix = 1.0f, "event:/sfx/characters/defect/defect_frost_channel", 2.4f)),
                BestiaryMonsterMove.FromAction(MoveName(model, "BLOOD_MOON"), () => TriggerMove(() => { _targetBloodMix = 1.0f; _strikePulse = 1.0f; }, "event:/sfx/enemy/enemy_attacks/torch_head_amalgam/torch_head_amalgam_beam", 2.6f)),
                BestiaryMonsterMove.FromAction(MoveName(model, "WANING_EBB"), () => TriggerMove(() => _strikePulse = 0.65f, "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_cast_shield", 1.8f)),
                BestiaryMonsterMove.FromAction(new LocString("bestiary", "ACTION_NAME.hurt"), () => TriggerMove(() => _hurtFlash = 1.0f, model.HurtSfx, 1.0f)),
                BestiaryMonsterMove.FromAction(new LocString("bestiary", "ACTION_NAME.die"), () => TriggerMove(() => _targetMoonRise = 0.0f, model.DeathSfx, 2.4f)),
            ],
        };
    }

    private Task TriggerMove(Action apply, string? sfx, float holdSeconds)
    {
        ReturnTargetsToIdle();
        apply();
        _previewDecayTimer = holdSeconds;
        PlayFmodSfx(sfx);
        ApplyUniforms();
        return Task.CompletedTask;
    }

    private static void PlayFmodSfx(string? sfx)
    {
        if (TestMode.IsOn || string.IsNullOrEmpty(sfx) || NAudioManager.Instance == null)
            return;
        NAudioManager.Instance.PlayOneShot(sfx);
    }

    private static LocString MoveName(MonsterModel model, string moveId) =>
        new("monsters", $"{model.Id.Entry}.moves.{moveId}.title");

    private static T? LoadAsset<T>(string path) where T : Resource
    {
        try
        {
            return PreloadManager.Cache.GetAsset<T>(path);
        }
        catch (Exception ex)
        {
            Log.Warn($"[BestiaryLayoutSunAndMoon] Cache load fallback for '{path}': {ex.Message}");
            return ResourceLoader.Load<T>(path);
        }
    }
}
