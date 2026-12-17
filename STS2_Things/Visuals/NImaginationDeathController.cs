using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using STS2_Things.Config;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Visuals;

/// <summary>
/// Orchestrates 想象之兽 (Beast of Imagination)'s 8-form accelerando flashback death symphony
/// ("大梦初醒 · 史诗渐快倒叙八态交响"):
/// <list type="bullet">
///   <item>Act I   (<c>0.00s → 0.30s</c>): Lethal hitstop impact gasp, damped micro-tremor, smooth
///         opening paint-over ramp (for Turn 1–3 kills), and active prop fade-out (<c>0.12s → 0.30s</c>).</item>
///   <item>Act II  (<c>0.30s → 2.52s</c>): Accelerando reverse-chronological 8-form flashback sweep
///         (scrubbing Spine <c>"die"</c> below <c>0.55s</c> with buoyant hover, pitch-roll tilt,
///         elastic squash/stretch, zero-duplicate wave SDF modes, radial body SDF morph + ghost echo,
///         full-world corridor wave, fast glitch title hold, and 1:1 balanced FMOD cues).</item>
///   <item>Act III (<c>2.52s → 3.00s</c>): Anticipation inhale → poised lifted peak expansion,
///         8-hue prism convergence, and early decode to <c>想象之兽</c> (<c>2.55s → 2.73s</c>).</item>
///   <item>Act IV  (<c>3.00s → 4.40s</c>): Golden-ink brushstroke dissolution (<c>3.00s → 4.05s</c>) with
///         preserved vivid Spine slot colors, serene upward spiritual ascent, smooth floor cast shadow fade
///         (<c>3.00s → 3.85s</c>), and warm golden-dawn sunrise corridor transition (<c>2.98s → 4.25s</c>).</item>
/// </list>
/// Implements <see cref="IDeathDelayer"/> on <see cref="NCreature"/> so vanilla <c>AnimDie</c> does not free
/// the dying creature node before the sequence completes. Strictly visual, deterministic (zero RNG mutation),
/// PRG-6985 wrapper-leak-free, and unified across STS2 <c>v114.0</c> and <c>v111.1</c>.
/// </summary>
public sealed partial class NImaginationDeathController : Node, IDeathDelayer
{
    public const string NodeName = "ImaginationBeastDeathController";

    public const float StandardDurationSec = 4.40f;
    public const float FastDurationSec = 2.80f;
    public const float HitstopEndSec = 0.30f;
    public const float FlashbackEndSec = 2.52f;
    public const float ClimaxEndSec = 3.00f;
    public const float DissolveStartSec = 3.00f;
    public const float DissolveEndSec = 4.05f;

    private const float PropFadeStartSec = 0.12f;
    private const float ClimaxSfxTriggerSec = 2.58f;
    private const float AwakeningTriggerSec = 2.98f;
    private const float AwakeningWaveSfxTriggerSec = 3.10f;
    private const float SunriseMidSec = 3.45f;
    private const float SunriseEndSec = 4.25f;
    private const float ShadowFadeEndSec = 3.85f;
    private const float VignetteFadeEndSec = 3.85f;
    private const float TitleFadeStartSec = 3.40f;
    private const float TitleFadeEndSec = 3.94f;
    private const float TitleAnchorUpwardLiftPx = 14.0f;
    private const float HeroSafeMaxXGlobalDefault = 700.0f;
    private const float DefaultDieAnimEndSec = 1.60f;
    private const float ActFourDieAnimEndSec = 1.08f;
    private const float DefaultMorphMaxRadius = 960f;
    private const float BeatBodyMorphFraction = 0.62f;
    private const float BeatGhostEchoEndFraction = 0.78f;
    private const float BeatTitleScrambleEnd = 0.14f;
    private const float BeatTitleRevealEnd = 0.38f;
    private const float UniformEpsilon = 1e-4f;
    private const float LowPerfFrameIntervalSec = 1f / 30f;

    private static readonly Vector2 DefaultChestLocalOrigin = new(-67f, -640f);
    private static readonly Vector2 DefaultWhaleCenterOffset = new(0f, -310f);
    private static readonly Vector2 DefaultTitleAnchorOffset = new(0f, -26f);
    private static readonly Vector3 DefaultAwakeningEdgeColor = new(1.00f, 0.88f, 0.50f);
    private static readonly Vector3 SunriseStartMood = new(0.00f, 0.06f, 0.94f);
    private static readonly Vector3 SunriseMidMood = new(0.42f, 0.36f, 0.22f);
    private static readonly Vector3 SunriseEndMood = new(1.00f, 0.00f, 0.00f);

    // Override Spine "die" keyframed lavender-grey fade so shader death_dissolve stays at 100% vibrancy
    // across body, ribbons, and doodle accessories without premature slot vanishing.
    private static readonly (string Name, Color Color)[] PreservedSlotSpecs =
    [
        ("torso_mesh", Colors.White),
        ("eye_iris", Colors.White),
        ("fin_near", Colors.White),
        ("fin_far", Colors.White),
        ("jaw_lower", Colors.White),
        ("mouth_interior", Colors.White),
        ("ribbon_crimson", new Color(1f, 1f, 1f, 0.84f)),
        ("ribbon_cobalt", new Color(1f, 1f, 1f, 0.84f)),
        ("ribbon_gold", new Color(1f, 1f, 1f, 0.84f)),
        ("doodle_star_a", new Color(1f, 1f, 1f, 0.86f)),
        ("doodle_star_b", new Color(1f, 1f, 1f, 0.86f)),
        ("doodle_crescent", new Color(1f, 1f, 1f, 0.86f)),
    ];

    private static readonly string[] CanonicalNonStarryOrder =
    [
        ImaginationCorridorStyleSpec.RealismStyleId,
        ImaginationCorridorStyleSpec.AsciiStyleId,
        ImaginationCorridorStyleSpec.MaximalistStyleId,
        ImaginationCorridorStyleSpec.AeroStyleId,
        ImaginationCorridorStyleSpec.InkWashStyleId,
        ImaginationCorridorStyleSpec.PicassoStyleId,
        ImaginationCorridorStyleSpec.CollageStyleId,
    ];

    private static readonly string[] StarryKillCanonicalOrder =
    [
        ImaginationCorridorStyleSpec.CollageStyleId,
        ImaginationCorridorStyleSpec.PicassoStyleId,
        ImaginationCorridorStyleSpec.InkWashStyleId,
        ImaginationCorridorStyleSpec.AeroStyleId,
        ImaginationCorridorStyleSpec.MaximalistStyleId,
        ImaginationCorridorStyleSpec.AsciiStyleId,
        ImaginationCorridorStyleSpec.RealismStyleId,
    ];

    private static readonly float[] SevenTransitionDurations =
        [0.39f, 0.36f, 0.33f, 0.30f, 0.28f, 0.26f, 0.30f];

    private static readonly float[] EightTransitionDurations =
        [0.34f, 0.31f, 0.29f, 0.27f, 0.25f, 0.24f, 0.25f, 0.27f];

    private static readonly float[] SingleTransitionDurations =
        [FlashbackEndSec - HitstopEndSec];

    // Verified dual-version (v114.0 & v111.1) FMOD event paths reused verbatim from ImaginationForms/*.cs.
    // Note: t = 0.00s impact obscura_buff is now played cleanly by ThingsImaginationBeast.DeathSfx.
    private const string ClimaxSfxPath = "event:/sfx/enemy/enemy_attacks/soul_fysh/soul_fysh_intangible";
    private const string AwakeningForgeSfxPath = "event:/sfx/characters/regent/regent_forge";
    private const string AwakeningWaveSfxPath = "event:/sfx/enemy/enemy_attacks/soul_fysh/soul_fysh_wave";

    private static readonly StringName ClassSpineConstant = "SpineConstant";
    private static readonly StringName ConstUpdateModeManual = "UpdateMode_Manual";
    private static readonly StringName MethodUpdateSkeleton = "update_skeleton";
    private static readonly StringName MethodGetUpdateMode = "get_update_mode";
    private static readonly StringName MethodSetUpdateMode = "set_update_mode";
    private static readonly StringName MethodFindSlot = "find_slot";
    private static readonly StringName MethodSetColor = "set_color";
    private static readonly StringName MethodFindAnimation = "find_animation";
    private static readonly StringName SignalBeforeWorldTransformsChange = "before_world_transforms_change";

    // Cached shader parameter keys matching imagination_beast_doodle.gdshader.
    private static readonly StringName ParamStarryIntensity = "starry_intensity";
    private static readonly StringName ParamPaintSurge = "paint_surge";
    private static readonly StringName ParamStyleTint = "style_tint";
    private static readonly StringName ParamFlowSpeed = "flow_speed";
    private static readonly StringName ParamStyleMotionMode = "style_motion_mode";
    private static readonly StringName ParamTimeSec = "time_sec";
    private static readonly StringName ParamMorphActive = "morph_active";
    private static readonly StringName ParamMorphProgress = "morph_progress";
    private static readonly StringName ParamMorphOrigin = "morph_origin";
    private static readonly StringName ParamMorphMaxRadius = "morph_max_radius";
    private static readonly StringName ParamPrevSkinTex = "prev_skin_tex";
    private static readonly StringName ParamPrevSkinHasTex = "prev_skin_has_tex";
    private static readonly StringName ParamPrevMotionMode = "prev_motion_mode";
    private static readonly StringName ParamPrevStyleTint = "prev_style_tint";
    private static readonly StringName ParamPrevFlowSpeed = "prev_flow_speed";
    private static readonly StringName ParamMorphCrestColor = "morph_crest_color";
    private static readonly StringName ParamMorphGlowColor = "morph_glow_color";
    private static readonly StringName ParamStyleWaveSdfMode = "style_wave_sdf_mode";
    private static readonly StringName ParamDeathDissolve = "death_dissolve";
    private static readonly StringName ParamDeathFlash = "death_flash";
    private static readonly StringName ParamDeathChroma = "death_chroma";
    private static readonly StringName ParamDeathPrism = "death_prism";
    private static readonly StringName ParamDeathEdgeColor = "death_edge_color";

    private readonly TaskCompletionSource _completionTcs =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly Dictionary<string, Texture2D?> _skinTexCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _threadedSkinPathToStyleId = new(StringComparer.Ordinal);
    private readonly HashSet<string> _threadedSkinRequests = new(StringComparer.Ordinal);
    private readonly HashSet<string> _threadedSkinLowPerfKeepPaths = new(StringComparer.Ordinal);
    private readonly GodotObject?[] _cachedSlotObjects = new GodotObject?[PreservedSlotSpecs.Length];

    private NCreature? _creatureNode;
    private Creature? _creature;
    private NJourneyCorridorBackground? _bg;
    private NImaginationNameplateController? _nameplateController;
    private NImaginationDeathBackHaloVfx? _backHalo;
    private NImaginationDeathVfx? _vfx;

    // Cached Spine wrappers (owned by this controller, disposed once on FinishAndCleanup / _ExitTree — PRG-6985).
    private MegaAnimationState? _cachedAnimState;
    private MegaSkeleton? _cachedSkeleton;
    private ShaderMaterial? _cachedMaterial;
    private bool _hasUpdateSkeleton;
    private float _dieAnimEnd = DefaultDieAnimEndSec;
    private bool _dieTrackVerified;
    private long? _prevSpineUpdateMode;
    private bool _spineUpdateModeOverridden;
    private Callable _beforeTransformCallable;
    private bool _beforeTransformConnected;
    private bool _slotColorsAppliedInSignal;
    private bool _spineBindingsCached;

    // Cached behind-body theatre props so Act I fades smoothly and Beats 2..8 never re-scan 7 nodes.
    private NStarryBeastAuraProps? _cachedStarryAura;
    private bool _starryAuraLookupDone;
    private float _lastStarryAuraStrength = -1f;
    private float? _lastStarryAuraDetTime;
    private bool _nonStarryPropsDisabled;
    private Action<float>? _lethalPropRevealSetter;
    private float _lastLethalPropReveal = 1.0f;

    // Dirty-checked whale shader uniform cache.
    private ShaderMaterial? _cachedUniformMat;
    private float _uTimeSec = float.NaN;
    private float _uStarryIntensity = float.NaN;
    private float _uPaintSurge = float.NaN;
    private bool _hasUStyleTint;
    private Vector3 _uStyleTint;
    private float _uFlowSpeed = float.NaN;
    private float _uStyleMotionMode = float.NaN;
    private float _uMorphActive = float.NaN;
    private float _uMorphProgress = float.NaN;
    private bool _hasUMorphOrigin;
    private Vector2 _uMorphOrigin;
    private float _uMorphMaxRadius = float.NaN;
    private Texture2D? _uPrevSkinTex;
    private float _uPrevSkinHasTex = float.NaN;
    private float _uPrevMotionMode = float.NaN;
    private bool _hasUPrevStyleTint;
    private Vector3 _uPrevStyleTint;
    private float _uPrevFlowSpeed = float.NaN;
    private bool _hasUMorphCrest;
    private Vector3 _uMorphCrest;
    private bool _hasUMorphGlow;
    private Vector3 _uMorphGlow;
    private float _uStyleWaveSdfMode = float.NaN;
    private float _uDeathDissolve = float.NaN;
    private float _uDeathFlash = float.NaN;
    private float _uDeathChroma = float.NaN;
    private float _uDeathPrism = float.NaN;
    private bool _hasUDeathEdge;
    private Vector3 _uDeathEdge;
    private bool _morphParamsCleared;

    // Glitch title tick cache to avoid per-frame string allocations between 28 Hz ticks.
    private bool _hasCachedGlitchTitle;
    private string _cachedGlitchFrom = string.Empty;
    private string _cachedGlitchTo = string.Empty;
    private int _cachedGlitchSeed;
    private int _cachedGlitchTick;
    private int _cachedGlitchBucket;
    private string _cachedGlitchResult = string.Empty;

    private string[] _sequence = [ImaginationCorridorStyleSpec.StarryNightStyleId];
    private string[] _sequenceTitles = ["星夜之兽"];
    private (Color Accent, Color Outline)[] _sequenceColors = [];
    private string _baseTitle = "想象之兽";
    private (Color Accent, Color Outline) _baseTitleColors;

    private float[] _beatDurations = SevenTransitionDurations;
    private float[] _beatStartTimes = [];
    private int _beatCount;

    private bool _fastMode;
    private float _actualDurationSec = StandardDurationSec;
    private float _durationScale = 1.0f;
    private float _actualElapsedSec;
    private float _liveWallElapsedSec;
    private long _liveWallLastTick;
    private bool _hasLiveWallAnchor;
    private float _canonicalTimeSec;
    private int _triggeredBeatCount;
    private int _currentBeatIndex;
    private string? _appliedSkinName;

    private float _initialStarryIntensity = 1.0f;
    private float _initialBgProgress = 1.0f;
    private float _lastShadowAlphaOverride = -1f;
    private Vector2 _lastWhaleCenterGlobal;
    private bool _dissolveFinalized;

    private Vector2 _baseVisualsPos;
    private Vector2 _baseVisualsScale = Vector2.One;
    private float _baseVisualsRot;
    private bool _capturedVisualsTransform;
    private Vector2 _titleAnchorGlobal;

    private bool _deterministicMode;
    private bool _lowPerfFlashback;
    private float _lowPerfLastTickActualSec = float.NegativeInfinity;
    private int _lastEvaluatedActIndex;
    private bool _climaxSfxPlayed;
    private bool _awakeningTriggered;
    private bool _awakeningWaveSfxPlayed;
    private bool _completedNaturally;
    private bool _finished;

    public Task CompletionTask => _completionTcs.Task;

    Task IDeathDelayer.GetDelayTask() => _completionTcs.Task;

    public IReadOnlyList<string> Sequence => _sequence;

    public IReadOnlyList<float> BeatDurations => _beatDurations;

    public int CurrentBeatIndex => _currentBeatIndex;

    public float CanonicalElapsedSec => _canonicalTimeSec;

    public float ActualDurationSec => _actualDurationSec;

    public bool IsFinished => _finished;

    public bool IsDeterministicMode => _deterministicMode;

    public void SetDeterministicMode(bool enabled)
    {
        _deterministicMode = enabled;
        SetProcess(!enabled && !_finished);
    }

    /// <summary>
    /// Builds the exact reverse-chronological 8-form flashback sequence:
    /// <list type="bullet">
    ///   <item>If <paramref name="lethalFormId"/> is not <c>starry_night</c>: length 8, starting at
    ///         <paramref name="lethalFormId"/>, then distinct forms from <paramref name="visitedHistory"/>
    ///         in reverse order, then remaining unvisited forms from the canonical high-contrast order
    ///         rotated after <paramref name="lethalFormId"/>, ending on <c>starry_night</c>.</item>
    ///   <item>If <paramref name="lethalFormId"/> is <c>starry_night</c> (or unknown/empty): length 9,
    ///         starting at <c>starry_night</c>, sweeping all 7 other forms (reversed visited first, then
    ///         canonical high-contrast order), ending back on <c>starry_night</c>.</item>
    /// </list>
    /// </summary>
    public static IReadOnlyList<string> BuildFlashbackSequence(
        string lethalFormId,
        IReadOnlyList<string>? visitedHistory = null)
    {
        string normalizedLethal = NormalizeFormId(lethalFormId);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        if (!string.Equals(normalizedLethal, ImaginationCorridorStyleSpec.StarryNightStyleId, StringComparison.Ordinal))
        {
            var result = new List<string>(8) { normalizedLethal };
            seen.Add(normalizedLethal);

            AppendReversedVisitedNonStarry(result, seen, visitedHistory);

            int startIdx = Array.IndexOf(CanonicalNonStarryOrder, normalizedLethal);
            if (startIdx < 0)
                startIdx = 0;

            for (int offset = 1; offset <= CanonicalNonStarryOrder.Length; offset++)
            {
                string candidate = CanonicalNonStarryOrder[(startIdx + offset) % CanonicalNonStarryOrder.Length];
                if (seen.Add(candidate))
                    result.Add(candidate);
            }

            result.Add(ImaginationCorridorStyleSpec.StarryNightStyleId);
            return result;
        }

        var starryResult = new List<string>(9) { ImaginationCorridorStyleSpec.StarryNightStyleId };
        AppendReversedVisitedNonStarry(starryResult, seen, visitedHistory);

        for (int i = 0; i < StarryKillCanonicalOrder.Length; i++)
        {
            string candidate = StarryKillCanonicalOrder[i];
            if (seen.Add(candidate))
                starryResult.Add(candidate);
        }

        starryResult.Add(ImaginationCorridorStyleSpec.StarryNightStyleId);
        return starryResult;
    }

    /// <summary>
    /// Builds the visited-only flashback sequence used on real mobile hardware:
    /// <c>[lethal, ...reversed distinct non-starry visited forms, starry_night]</c>,
    /// guaranteeing at least 2 entries (1 beat) with zero extra VRAM beyond forms already visited in combat.
    /// </summary>
    public static IReadOnlyList<string> BuildLowPerfFlashbackSequence(
        string lethalFormId,
        IReadOnlyList<string>? visitedHistory = null)
    {
        string normalizedLethal = NormalizeFormId(lethalFormId);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>(9) { normalizedLethal };

        if (!string.Equals(normalizedLethal, ImaginationCorridorStyleSpec.StarryNightStyleId, StringComparison.Ordinal))
            seen.Add(normalizedLethal);

        AppendReversedVisitedNonStarry(result, seen, visitedHistory);
        result.Add(ImaginationCorridorStyleSpec.StarryNightStyleId);
        return result;
    }

    /// <summary>
    /// Computes accelerando Act II beat durations summing strictly to <c>FlashbackEndSec - HitstopEndSec</c>
    /// for any transition count (<c>sequence.Count - 1</c>, handling sequence lengths <c>2..9+</c>).
    /// </summary>
    public static float[] BuildLowPerfBeatDurations(int beatCount)
    {
        if (beatCount <= 0)
            return [];

        if (beatCount == 1)
            return [.. SingleTransitionDurations];
        if (beatCount == 7)
            return [.. SevenTransitionDurations];
        if (beatCount == 8)
            return [.. EightTransitionDurations];

        float totalSpan = FlashbackEndSec - HitstopEndSec;
        var weights = new float[beatCount];
        float weightSum = 0f;
        if (beatCount == 2)
        {
            weights[0] = 1.12f;
            weights[1] = 0.95f;
            weightSum = weights[0] + weights[1];
        }
        else
        {
            int accelLast = beatCount - 2;
            for (int i = 0; i <= accelLast; i++)
            {
                float frac = accelLast > 0 ? (float)i / accelLast : 0f;
                float w = Mathf.Lerp(1.25f, 0.82f, frac);
                weights[i] = w;
                weightSum += w;
            }
            weights[beatCount - 1] = 0.95f;
            weightSum += 0.95f;
        }

        var durations = new float[beatCount];
        float assigned = 0f;
        for (int i = 0; i < beatCount - 1; i++)
        {
            float d = totalSpan * (weights[i] / weightSum);
            durations[i] = d;
            assigned += d;
        }
        durations[beatCount - 1] = MathF.Max(0.01f, totalSpan - assigned);
        return durations;
    }

    public static NImaginationDeathController Start(
        NCreature creatureNode,
        NJourneyCorridorBackground? bg,
        Node? vfxParent,
        string lethalFormId,
        IReadOnlyList<string>? visitedHistory,
        bool fastMode,
        bool deterministicMode = false)
    {
        ArgumentNullException.ThrowIfNull(creatureNode);

        NImaginationDeathController? previous = creatureNode.GetNodeOrNull<NImaginationDeathController>(NodeName);
        if (previous != null && GodotObject.IsInstanceValid(previous))
        {
            previous.FinishAndCleanup(snapBackgroundToCalm: false);
            previous.GetParent()?.RemoveChild(previous);
            previous.QueueFree();
        }

        var controller = new NImaginationDeathController
        {
            Name = NodeName,
        };
        creatureNode.AddChild(controller);
        try
        {
            controller.InitializeAndBegin(creatureNode, bg, vfxParent, lethalFormId, visitedHistory, fastMode, deterministicMode);
        }
        catch (Exception)
        {
            controller.FinishAndCleanup(snapBackgroundToCalm: true);
            if (GodotObject.IsInstanceValid(controller))
            {
                controller.GetParent()?.RemoveChild(controller);
                controller.QueueFree();
            }
            throw;
        }
        return controller;
    }

    /// <summary>
    /// Deterministically evaluates the flashback timeline at <paramref name="canonicalTimeSec"/>
    /// (in <c>[0.00, 4.40]</c>) for headless frame captures and automated visual probes.
    /// </summary>
    public void StepDeterministic(float canonicalTimeSec)
    {
        if (_finished)
            return;

        _deterministicMode = true;
        _hasLiveWallAnchor = false;
        SetProcess(false);
        _bg?.SetLiveDeathFlashbackActive(false);

        float clamped = Math.Clamp(canonicalTimeSec, 0f, StandardDurationSec);
        if (clamped + 1e-4f < _canonicalTimeSec)
        {
            // Support deterministic backward seeks in visual probes/tests cleanly.
            _triggeredBeatCount = 0;
            _currentBeatIndex = 0;
            _lastEvaluatedActIndex = 0;
            _lowPerfLastTickActualSec = float.NegativeInfinity;
            _climaxSfxPlayed = false;
            _awakeningTriggered = false;
            _awakeningWaveSfxPlayed = false;
            _nonStarryPropsDisabled = false;
            _dissolveFinalized = false;
            _lastStarryAuraStrength = -1f;
            _lastStarryAuraDetTime = null;
            _lastShadowAlphaOverride = -1f;
            _lastLethalPropReveal = -1f;
            _morphParamsCleared = false;
            _hasCachedGlitchTitle = false;

            if (_bg != null && GodotObject.IsInstanceValid(_bg))
            {
                _bg.SetActorShadowAlphaOverride(_creature, null);
            }

            if (_backHalo != null && GodotObject.IsInstanceValid(_backHalo))
            {
                _backHalo.ClearBeatRecords();
            }

            if (_vfx != null && GodotObject.IsInstanceValid(_vfx))
            {
                _vfx.ClearBeatRecords();
            }

            ImaginationCorridorStyleSpec initialSpec = GetStyleSpec(_sequence[0]);
            ApplySkinImmediate(initialSpec);
            ApplyBaseStyleShaderParams(initialSpec, starryIntensity: _initialStarryIntensity, paintSurge: 0.45f);
            if (_bg != null && GodotObject.IsInstanceValid(_bg))
            {
                _bg.SetMoodWeights(
                    initialSpec.FullMoodWeights,
                    initialSpec.FullLogicalMood,
                    instant: true,
                    fadeSeconds: 0f,
                    apply: false);
                if (_initialBgProgress < 0.99f)
                {
                    _bg.SetImaginationStyleProgress(
                        initialSpec,
                        active: true,
                        progress: _initialBgProgress,
                        surge: 0f,
                        instant: true,
                        fadeSeconds: 0f,
                        surgeDecaySeconds: 0f);
                    _bg.SetImaginationStyleProgress(
                        initialSpec,
                        active: true,
                        progress: 1.0f,
                        surge: 0f,
                        instant: false,
                        fadeSeconds: HitstopEndSec,
                        surgeDecaySeconds: 0f);
                }
                else
                {
                    _bg.SetImaginationStyleProgress(
                        initialSpec,
                        active: true,
                        progress: 1.0f,
                        surge: 0f,
                        instant: true,
                        fadeSeconds: 0f,
                        surgeDecaySeconds: 0f);
                }
            }

            FireBeatZeroImpact(initialSpec);
        }

        EvaluateCanonicalTime(clamped, isDeterministicStep: true);
    }

    /// <summary>
    /// Idempotently completes the death sequence, keeps the dissolved whale hidden so it never pops
    /// visible before <c>QueueFreeSafely()</c>, resets the background to calm stone, disposes all
    /// cached Spine wrappers on the main thread (PRG-6985), frees transient VFX nodes, and completes
    /// the <see cref="IDeathDelayer"/> task.
    /// </summary>
    public void FinishAndCleanup(bool snapBackgroundToCalm)
    {
        if (_finished)
            return;

        _finished = true;
        _hasLiveWallAnchor = false;
        SetProcess(false);

        if (_creatureNode != null && GodotObject.IsInstanceValid(_creatureNode))
        {
            if (ResolveWhaleMaterial() is { } mat)
            {
                SetWhaleFloat(mat, ParamMorphActive, ref _uMorphActive, 0.0f);
                SetWhaleFloat(mat, ParamMorphProgress, ref _uMorphProgress, 1.0f);
                SetWhaleFloat(mat, ParamPrevSkinHasTex, ref _uPrevSkinHasTex, 0.0f);
                SetWhaleFloat(mat, ParamStyleWaveSdfMode, ref _uStyleWaveSdfMode, 0.0f);
                SetWhaleFloat(mat, ParamDeathDissolve, ref _uDeathDissolve, 1.0f);
                SetWhaleFloat(mat, ParamDeathFlash, ref _uDeathFlash, 0.0f);
                SetWhaleFloat(mat, ParamDeathChroma, ref _uDeathChroma, 0.0f);
                SetWhaleFloat(mat, ParamDeathPrism, ref _uDeathPrism, 0.0f);
            }

            if (_creatureNode.Visuals is { } visuals && GodotObject.IsInstanceValid(visuals))
            {
                if (_capturedVisualsTransform)
                {
                    visuals.Position = _baseVisualsPos;
                    visuals.Scale = _baseVisualsScale;
                    visuals.Rotation = _baseVisualsRot;
                }

                visuals.Visible = false;
            }

            if (!_nonStarryPropsDisabled)
            {
                DisableAllNonStarryBeastTheatreProps(_creatureNode);
                _nonStarryPropsDisabled = true;
            }
            SetStarryAuraStrength(0f, deterministicTime: null);
        }

        DisposeCachedSpineBindings();

        if (_bg != null && GodotObject.IsInstanceValid(_bg))
        {
            _bg.SetActorShadowAlphaOverride(_creature, null);
            _bg.SetDeathFlashbackCrtCap(null);
            if (_lowPerfFlashback)
                _bg.EvictLowPerfStyleTexturesExcept(ImaginationCorridorStyleSpec.StarryNightStyleId, null);
            _bg.SetLowPerfDeathFlashbackActive(false);
            _bg.SetLiveDeathFlashbackActive(false);

            if (!_awakeningTriggered || snapBackgroundToCalm)
            {
                _bg.SetMoodWeights(
                    SunriseEndMood,
                    JourneySkyMood.Daylight,
                    instant: snapBackgroundToCalm,
                    fadeSeconds: 0.25f,
                    apply: false);
            }

            _bg.SetImaginationStyleProgress(
                ImaginationCorridorStyleSpec.StarryNight,
                active: false,
                progress: 0f,
                surge: 0f,
                instant: snapBackgroundToCalm,
                fadeSeconds: 0.25f,
                surgeDecaySeconds: 0f);
        }

        if (_vfx != null && GodotObject.IsInstanceValid(_vfx))
        {
            _vfx.QueueFree();
        }
        _vfx = null;

        if (_backHalo != null && GodotObject.IsInstanceValid(_backHalo))
        {
            _backHalo.QueueFree();
        }
        _backHalo = null;

        _lethalPropRevealSetter = null;
        _cachedStarryAura = null;
        _cachedMaterial = null;
        _cachedUniformMat = null;
        _uPrevSkinTex = null;
        _threadedSkinLowPerfKeepPaths.Clear();
        DrainLoadedThreadedSkinTextures(cacheCompleted: false);
        _threadedSkinRequests.Clear();
        _threadedSkinPathToStyleId.Clear();
        _skinTexCache.Clear();

        _completionTcs.TrySetResult();
    }

    public override void _ExitTree()
    {
        FinishAndCleanup(snapBackgroundToCalm: !_completedNaturally);
        base._ExitTree();
    }

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what == NotificationPaused)
        {
            _hasLiveWallAnchor = false;
        }
        else if (what == NotificationUnpaused && !_deterministicMode && !_finished)
        {
            _liveWallLastTick = Stopwatch.GetTimestamp();
            _hasLiveWallAnchor = true;
        }
    }

    public override void _Process(double delta)
    {
        if (_deterministicMode || _finished)
            return;

        if (GetTree()?.Paused == true)
        {
            _hasLiveWallAnchor = false;
            return;
        }

        if (_threadedSkinRequests.Count > 0)
            DrainLoadedThreadedSkinTextures(cacheCompleted: !_lowPerfFlashback);

        float dt = MathF.Max(0f, (float)delta);
        long nowTick = Stopwatch.GetTimestamp();
        if (_hasLiveWallAnchor)
        {
            double wallDelta = (nowTick - _liveWallLastTick) / (double)Stopwatch.Frequency;
            if (wallDelta > 0.0)
                _liveWallElapsedSec += (float)wallDelta;
        }
        _liveWallLastTick = nowTick;
        _hasLiveWallAnchor = true;

        _actualElapsedSec = MathF.Max(_actualElapsedSec + dt, _liveWallElapsedSec);

        float canonical = _actualDurationSec > 0.001f
            ? Math.Clamp(_actualElapsedSec * (StandardDurationSec / _actualDurationSec), 0f, StandardDurationSec)
            : StandardDurationSec;

        int nextAct = canonical < HitstopEndSec
            ? 1
            : (canonical < FlashbackEndSec ? 2 : (canonical < ClimaxEndSec ? 3 : 4));
        int nextBeat = nextAct == 2 ? ResolveBeatIndexAtTime(canonical) : (nextAct >= 3 ? _beatCount : 0);
        bool beatOrActChanged = nextAct != _lastEvaluatedActIndex
            || nextBeat != _currentBeatIndex
            || (nextAct == 2 && nextBeat > _triggeredBeatCount);
        bool criticalTrigger = (!_climaxSfxPlayed && canonical >= ClimaxSfxTriggerSec)
            || (!_awakeningTriggered && canonical >= AwakeningTriggerSec)
            || (!_awakeningWaveSfxPlayed && canonical >= AwakeningWaveSfxTriggerSec)
            || (_actualElapsedSec >= _actualDurationSec);

        if (!_lowPerfFlashback ||
            beatOrActChanged ||
            criticalTrigger ||
            (_actualElapsedSec - _lowPerfLastTickActualSec) >= LowPerfFrameIntervalSec)
        {
            _lowPerfLastTickActualSec = _actualElapsedSec;
            _lastEvaluatedActIndex = nextAct;
            EvaluateCanonicalTime(canonical, isDeterministicStep: false, forceVfxImmediate: beatOrActChanged);
        }

        if (_actualElapsedSec >= _actualDurationSec)
        {
            _completedNaturally = true;
            FinishAndCleanup(snapBackgroundToCalm: false);
        }
    }

    private void InitializeAndBegin(
        NCreature creatureNode,
        NJourneyCorridorBackground? bg,
        Node? vfxParent,
        string lethalFormId,
        IReadOnlyList<string>? visitedHistory,
        bool fastMode,
        bool deterministicMode)
    {
        _creatureNode = creatureNode;
        _creature = creatureNode.Entity;
        _bg = bg != null && GodotObject.IsInstanceValid(bg) ? bg : null;
        _fastMode = fastMode;
        _deterministicMode = deterministicMode;
        _actualDurationSec = fastMode ? FastDurationSec : StandardDurationSec;
        _durationScale = _actualDurationSec / StandardDurationSec;
        _actualElapsedSec = 0f;
        _liveWallElapsedSec = 0f;
        _hasLiveWallAnchor = !deterministicMode;
        _liveWallLastTick = deterministicMode ? 0L : Stopwatch.GetTimestamp();
        _canonicalTimeSec = 0f;
        _triggeredBeatCount = 0;
        _currentBeatIndex = 0;
        _nonStarryPropsDisabled = false;
        _dissolveFinalized = false;
        _climaxSfxPlayed = false;
        _awakeningTriggered = false;
        _awakeningWaveSfxPlayed = false;
        _lastStarryAuraStrength = -1f;
        _lastStarryAuraDetTime = null;
        _lastShadowAlphaOverride = -1f;
        _lastLethalPropReveal = 1.0f;
        _morphParamsCleared = false;
        _hasCachedGlitchTitle = false;

        _lowPerfFlashback = ThingsPerfProfile.IsLowPerfEnabled;
        _lowPerfLastTickActualSec = float.NegativeInfinity;
        _lastEvaluatedActIndex = 0;
        bool restrictToVisitedOnly = _lowPerfFlashback && ThingsPerfProfile.IsMobileHardware();
        IReadOnlyList<string> seq = restrictToVisitedOnly
            ? BuildLowPerfFlashbackSequence(lethalFormId, visitedHistory)
            : BuildFlashbackSequence(lethalFormId, visitedHistory);
        _sequence = new string[seq.Count];
        _sequenceTitles = new string[seq.Count];
        _sequenceColors = new (Color Accent, Color Outline)[seq.Count];
        for (int i = 0; i < seq.Count; i++)
        {
            _sequence[i] = seq[i];
            _sequenceTitles[i] = NImaginationNameplateController.ResolveTitleForStyle(seq[i]);
            _sequenceColors[i] = NImaginationNameplateController.ResolveColorsForStyle(seq[i]);
        }

        _baseTitle = NImaginationNameplateController.ResolveTitleForStyle("base");
        _baseTitleColors = NImaginationNameplateController.ResolveColorsForStyle("base");

        _beatCount = Math.Max(0, _sequence.Length - 1);
        _beatDurations = BuildLowPerfBeatDurations(_beatCount);
        _beatStartTimes = new float[_beatCount];
        float cursor = HitstopEndSec;
        for (int i = 0; i < _beatCount; i++)
        {
            _beatStartTimes[i] = cursor;
            cursor += i < _beatDurations.Length ? _beatDurations[i] : 0.28f;
        }

        // Keep desktop Low-Perf death flashbacks visually complete (mounting any unvisited
        // world stages too), reserving stage-mount skip strictly for mobile hardware.
        if (restrictToVisitedOnly)
            _bg?.SetLowPerfDeathFlashbackActive(true);

        if (_deterministicMode || NonInteractiveMode.IsActive)
        {
            PreloadAllSkinTextures();
            if (!_lowPerfFlashback)
                _bg?.PrewarmAllImaginationStyleTextures();
        }
        else
        {
            _bg?.SetLiveDeathFlashbackActive(true);
            RequestLiveLookaheadFromBeat(0);
        }
        NImaginationDeathVfx.PrewarmTextures();

        // Cap viewport-wide ASCII CRT intensity cleanly during fast death flashbacks.
        _bg?.SetDeathFlashbackCrtCap(_fastMode ? 0.55f : 0.68f);

        // Stop any running in-combat radial morph so it cannot overwrite morph_active / prev_skin_tex during death.
        NImaginationBeastFormMorph? activeMorph =
            creatureNode.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName);
        if (activeMorph != null && GodotObject.IsInstanceValid(activeMorph))
        {
            activeMorph.CancelMorph(creatureNode);
            activeMorph.SetProcess(false);
        }

        if (creatureNode.Visuals is { } visuals && GodotObject.IsInstanceValid(visuals))
        {
            _baseVisualsPos = visuals.Position;
            _baseVisualsScale = visuals.Scale;
            _baseVisualsRot = visuals.Rotation;
            _capturedVisualsTransform = true;
            visuals.Visible = true;
        }

        // Cache active lethal behind-body theatre prop so Act I can fade it smoothly across 0.12..0.30s.
        _lethalPropRevealSetter = ResolveLethalNonStarryPropRevealSetter(creatureNode, _sequence[0]);

        // Capture nameplate anchor & font directly from dying NCreature (already in RemovingCreatureNodes!),
        // lift by +14px upward to clear vanilla red "死亡" text at t = 0.00s, and suppress the vanilla nameplate.
        _nameplateController = FindNameplateControllerDirect(creatureNode);
        Font? titleFont = null;
        int titleFontSize = 22;
        Vector2 rawAnchor;
        if (_nameplateController != null && GodotObject.IsInstanceValid(_nameplateController))
        {
            (Vector2 centerGlobal, Font? font, int fontSize) = _nameplateController.CaptureDeathBannerAnchor();
            rawAnchor = centerGlobal != Vector2.Zero
                ? centerGlobal
                : creatureNode.GlobalPosition + DefaultTitleAnchorOffset;
            titleFont = font;
            titleFontSize = fontSize;
            _nameplateController.SetSuppressedForDeathFlashback(true);
        }
        else
        {
            rawAnchor = creatureNode.GlobalPosition + DefaultTitleAnchorOffset;
        }
        _titleAnchorGlobal = new Vector2(rawAnchor.X, rawAnchor.Y - TitleAnchorUpwardLiftPx);

        // Mount back halo right behind visuals on NCreature.
        _backHalo = new NImaginationDeathBackHaloVfx
        {
            Name = "ImaginationDeathBackHaloVfx",
            ZIndex = -1,
            ShowBehindParent = true,
        };
        creatureNode.AddChild(_backHalo);
        if (creatureNode.Visuals is { } v && GodotObject.IsInstanceValid(v) && v.GetParent() == creatureNode)
        {
            creatureNode.MoveChild(_backHalo, v.GetIndex());
        }
        else
        {
            creatureNode.MoveChild(_backHalo, 0);
        }

        // Mount foreground death VFX + floating title banner in CombatVfxContainer (fallback to creature parent).
        Node? targetVfxParent = (vfxParent != null && GodotObject.IsInstanceValid(vfxParent))
            ? vfxParent
            : (NCombatRoom.Instance?.CombatVfxContainer is { } cvc && GodotObject.IsInstanceValid(cvc)
                ? cvc
                : creatureNode.GetParent());

        _vfx = new NImaginationDeathVfx
        {
            Name = "ImaginationDeathVfx",
            ZAsRelative = true,
            ZIndex = 6,
        };
        targetVfxParent?.AddChild(_vfx);

        // Cache Spine animation state, skeleton, material, 12 preserved slots, and switch to manual update mode.
        CacheSpineBindings();
        ResetWhaleUniformCache();

        // Capture opening-turn paint state (0% / 33% / 66% kills) so Act I sweeps smoothly to 100%
        // instead of hard-cutting on Beat 1 frame 1.
        _initialStarryIntensity = ReadInitialStarryIntensity();
        _initialBgProgress = _bg?.VanGoghSkyCurrentProgress ?? 1.0f;
        ImaginationCorridorStyleSpec initialSpec = GetStyleSpec(_sequence[0]);
        if (_bg != null && _initialBgProgress < 0.99f)
        {
            float scale = _deterministicMode ? 1.0f : _durationScale;
            _bg.SetImaginationStyleProgress(
                initialSpec,
                active: true,
                progress: 1.0f,
                surge: 0f,
                instant: false,
                fadeSeconds: HitstopEndSec * scale,
                surgeDecaySeconds: 0f);
        }

        // Lock initial Spine skin & scrub "die" to 0.0s before computing initial whale chest center.
        ApplySkinImmediate(initialSpec);
        ApplyBaseStyleShaderParams(initialSpec, starryIntensity: _initialStarryIntensity, paintSurge: 0.45f);
        ScrubSpineDieAnimation(0f);

        Vector2 initialChestLocal = QueryChestOriginLocal(out bool hasChestLocal);
        Vector2 initialWhaleCenter = ComputeWhaleCenterGlobal(initialChestLocal, hasChestLocal);
        _lastWhaleCenterGlobal = initialWhaleCenter;
        _vfx.Initialize(initialWhaleCenter, _titleAnchorGlobal);
        _vfx.SetTitleFont(titleFont, titleFontSize);

        // Fire Act I Beat 0 impact signature (e.g. crisp 6-blade SLR aperture snap on realism kill).
        FireBeatZeroImpact(initialSpec);

        SetProcess(!_deterministicMode);
        EvaluateCanonicalTime(0f, isDeterministicStep: _deterministicMode, forceVfxImmediate: true);
        _lowPerfLastTickActualSec = 0f;
        _lastEvaluatedActIndex = 1;
    }

    private void EvaluateCanonicalTime(float t, bool isDeterministicStep, bool forceVfxImmediate = false)
    {
        _canonicalTimeSec = t;

        if (_creatureNode == null || !GodotObject.IsInstanceValid(_creatureNode))
            return;

        float? detTime = isDeterministicStep ? t : null;
        ShaderMaterial? mat = ResolveWhaleMaterial();

        float elapsedNorm = Math.Clamp(t / StandardDurationSec, 0f, 1f);
        int actIndex;
        int beatIndex;
        float beatLocal01;
        float beatPulse;
        float climaxConverge01 = 0f;
        float dissolve01 = 0f;
        float awakening01 = 0f;
        string activeStyleId;
        string previousStyleId;
        Color activeCrest;
        Color activeGlow;
        Color titleAccent;
        Color titleOutline;
        string displayTitle;
        string titleLockFrom;
        string titleLockTo;
        float titleAlpha = 1.0f;
        float titleLiftPx = 0f;
        float vignetteAlpha;
        float flashAlpha;
        float mappedDieTime = 0f;
        Vector2 bodyOffset = Vector2.Zero;
        Vector2 bodyScaleVec = Vector2.One;
        float bodyRot = 0f;
        bool skipWhaleUpdate = false;
        bool spineAlreadyScrubbed = false;
        Vector2 chestLocal = DefaultChestLocalOrigin;
        bool hasChestLocal = false;

        if (t < HitstopEndSec)
        {
            // Act I (0.00s -> 0.30s): Upward death gasp, damped micro-tremor, smooth prop fade & paint ease.
            actIndex = 1;
            beatIndex = 0;
            _currentBeatIndex = 0;
            float u = Math.Clamp(t / HitstopEndSec, 0f, 1f);
            float uSmooth = SmoothStep01(u);
            beatLocal01 = u;
            beatPulse = MathF.Pow(1f - u, 2.0f);

            activeStyleId = _sequence[0];
            previousStyleId = _sequence[0];
            ImaginationCorridorStyleSpec spec = GetStyleSpec(activeStyleId);
            activeCrest = spec.WaveCrestColor;
            activeGlow = spec.WaveGlowColor;
            (titleAccent, titleOutline) = _sequenceColors[0];
            displayTitle = _sequenceTitles[0];
            titleLockFrom = _sequenceTitles[0];
            titleLockTo = _sequenceTitles[0];

            // Fade active lethal behind-body theatre props smoothly 1.0 -> 0.0 across 0.12..0.30s.
            float propReveal = t <= PropFadeStartSec
                ? 1.0f
                : 1.0f - SmoothStep(PropFadeStartSec, HitstopEndSec, t);
            ApplyLethalPropReveal(propReveal);

            // Quick eased surge up into the death gasp, hovering with tremor near 0.17s.
            float gaspEase = 1f - MathF.Pow(1f - u, 2.6f);
            mappedDieTime = Mathf.Lerp(0.00f, 0.17f, gaspEase);

            float tremorAmp = Mathf.Lerp(5.5f, 1.0f, u);
            bodyOffset = new Vector2(
                MathF.Sin(t * 148.0f) * tremorAmp,
                MathF.Cos(t * 117.0f) * (tremorAmp * 0.55f) - 2.0f * gaspEase);
            float s = 1.0f + 0.035f * (1f - u) * (1f - u);
            bodyScaleVec = new Vector2(s, s);
            bodyRot = 0f;

            vignetteAlpha = Mathf.Lerp(0.0f, 0.24f, uSmooth);
            flashAlpha = 0.19f * MathF.Pow(1f - u, 2.4f);

            if (mat != null)
            {
                if (isDeterministicStep)
                    SetWhaleFloat(mat, ParamTimeSec, ref _uTimeSec, t);
                ClearMorphShaderParamsOnce(mat);
                float easedStarry = Mathf.Lerp(_initialStarryIntensity, 1.0f, uSmooth);
                SetWhaleFloat(mat, ParamStarryIntensity, ref _uStarryIntensity, easedStarry);
                SetWhaleFloat(mat, ParamDeathDissolve, ref _uDeathDissolve, 0.0f);
                SetWhaleFloat(mat, ParamDeathFlash, ref _uDeathFlash, 0.65f * (1f - EaseOutQuad(u)));
                SetWhaleFloat(mat, ParamDeathChroma, ref _uDeathChroma, 0.38f * (1f - u * 0.55f));
                SetWhaleFloat(mat, ParamDeathPrism, ref _uDeathPrism, 0.0f);
                SetWhaleVec3(mat, ParamDeathEdgeColor, ref _hasUDeathEdge, ref _uDeathEdge,
                    ImaginationCorridorStyleSpec.ColorToVec3(spec.WaveCrestColor));
            }
        }
        else if (t < FlashbackEndSec)
        {
            // Act II (0.30s -> 2.52s): Accelerando 8-form reverse flashback sweep with buoyant secondary motion.
            actIndex = 2;
            float act2U = Math.Clamp((t - HitstopEndSec) / (FlashbackEndSec - HitstopEndSec), 0f, 1f);
            int targetBeat = ResolveBeatIndexAtTime(t);
            EnsureBeatsTriggeredUpTo(targetBeat, isDeterministicStep);

            beatIndex = targetBeat;
            _currentBeatIndex = beatIndex;
            float beatStart = _beatStartTimes[beatIndex - 1];
            float beatDur = _beatDurations[beatIndex - 1];
            beatLocal01 = beatDur > 0.0001f ? Math.Clamp((t - beatStart) / beatDur, 0f, 1f) : 1f;
            beatPulse = MathF.Pow(1f - beatLocal01, 2.2f);

            previousStyleId = _sequence[beatIndex - 1];
            activeStyleId = _sequence[beatIndex];
            ImaginationCorridorStyleSpec nextSpec = GetStyleSpec(activeStyleId);
            activeCrest = nextSpec.WaveCrestColor;
            activeGlow = nextSpec.WaveGlowColor;

            // Strictly < 0.55s across all 8 flashbacks; slot colors also stay preserved via signal hook.
            float dieBlend = Mathf.Lerp(act2U, SmoothStep01(act2U), 0.35f);
            mappedDieTime = Mathf.Lerp(0.17f, 0.49f, dieBlend);

            float recoilSign = (beatIndex % 2 == 0) ? 1f : -1f;
            float endTaper = 1.0f - SmoothStep(0.92f, 1.0f, act2U);
            float hoverY = -10.0f * MathF.Sin(act2U * MathF.PI) + MathF.Sin(t * 5.2f) * 3.5f * endTaper;
            bodyOffset = new Vector2(
                recoilSign * 4.0f * beatPulse,
                hoverY - 3.5f * beatPulse);
            bodyRot = recoilSign * Mathf.DegToRad(2.4f + 1.4f * act2U) * beatPulse;
            bodyScaleVec = new Vector2(
                1.0f + 0.036f * beatPulse,
                1.0f - 0.020f * beatPulse);

            titleLockFrom = _sequenceTitles[beatIndex - 1];
            titleLockTo = _sequenceTitles[beatIndex];
            displayTitle = BuildCachedGlitchTitle(
                titleLockFrom,
                titleLockTo,
                beatLocal01,
                seed: beatIndex,
                scrambleEnd: BeatTitleScrambleEnd,
                revealEnd: BeatTitleRevealEnd);
            float colorT = SmoothStep01(Math.Clamp((beatLocal01 - 0.12f) / 0.28f, 0f, 1f));
            titleAccent = _sequenceColors[beatIndex - 1].Accent.Lerp(_sequenceColors[beatIndex].Accent, colorT);
            titleOutline = _sequenceColors[beatIndex - 1].Outline.Lerp(_sequenceColors[beatIndex].Outline, colorT);
            titleLiftPx = beatPulse * 6.0f + act2U * 8.0f;

            vignetteAlpha = Mathf.Lerp(0.24f, 0.33f, act2U) + 0.03f * beatPulse;
            flashAlpha = (0.08f + 0.07f * act2U) * MathF.Pow(1f - beatLocal01, 3.0f);

            // Softly bloom Starry Night behind-body aura when landing on the final home beat.
            if (beatIndex == _beatCount &&
                string.Equals(activeStyleId, ImaginationCorridorStyleSpec.StarryNightStyleId, StringComparison.Ordinal))
            {
                float auraBloom = SmoothStep01(Math.Clamp((beatLocal01 - 0.38f) / 0.62f, 0f, 1f)) * 0.45f;
                SetStarryAuraStrength(auraBloom, detTime);
            }
            else
            {
                SetStarryAuraStrength(0f, detTime);
            }

            // Scrub Spine once and query spine_chest local position once (reused for world center after visuals move).
            ScrubSpineDieAnimation(mappedDieTime);
            spineAlreadyScrubbed = true;
            chestLocal = QueryChestOriginLocal(out hasChestLocal);

            if (mat != null)
            {
                if (isDeterministicStep)
                    SetWhaleFloat(mat, ParamTimeSec, ref _uTimeSec, t);

                _skinTexCache.TryGetValue(previousStyleId, out Texture2D? prevTex);
                if ((prevTex == null || !GodotObject.IsInstanceValid(prevTex)) &&
                    _lowPerfFlashback &&
                    !string.Equals(previousStyleId, activeStyleId, StringComparison.Ordinal))
                {
                    ImaginationCorridorStyleSpec prevSpec = GetStyleSpec(previousStyleId);
                    string? prevPath = prevSpec.SpineSkinTexPath;
                    if (!string.IsNullOrWhiteSpace(prevPath) &&
                        ResourceLoader.LoadThreadedGetStatus(prevPath) == ResourceLoader.ThreadLoadStatus.Loaded &&
                        ResourceLoader.LoadThreadedGet(prevPath) is Texture2D loadedPrev &&
                        GodotObject.IsInstanceValid(loadedPrev))
                    {
                        prevTex = loadedPrev;
                        _skinTexCache[previousStyleId] = loadedPrev;
                        _threadedSkinRequests.Remove(prevPath);
                        _threadedSkinPathToStyleId.Remove(prevPath);
                    }
                }

                bool hasDistinctPrev = prevTex != null &&
                    GodotObject.IsInstanceValid(prevTex) &&
                    !string.Equals(previousStyleId, activeStyleId, StringComparison.Ordinal);
                if (hasDistinctPrev && !ReferenceEquals(_uPrevSkinTex, prevTex))
                {
                    _uPrevSkinTex = prevTex;
                    mat.SetShaderParameter(ParamPrevSkinTex, prevTex!);
                }

                float chroma = (0.18f + 0.26f * act2U) * (0.35f + 0.65f * beatPulse);
                if (hasDistinctPrev && beatLocal01 < BeatBodyMorphFraction)
                {
                    float morphRaw = Math.Clamp(beatLocal01 / BeatBodyMorphFraction, 0f, 1f);
                    float morphProg = Mathf.Lerp(morphRaw, SmoothStep01(morphRaw), 0.40f);
                    SetWhaleFloat(mat, ParamMorphActive, ref _uMorphActive, 1.0f);
                    SetWhaleFloat(mat, ParamMorphProgress, ref _uMorphProgress, morphProg);
                    SetWhaleVec2(mat, ParamMorphOrigin, ref _hasUMorphOrigin, ref _uMorphOrigin, chestLocal);
                    SetWhaleFloat(mat, ParamPrevSkinHasTex, ref _uPrevSkinHasTex, 1.0f);
                    SetWhaleFloat(mat, ParamStyleWaveSdfMode, ref _uStyleWaveSdfMode, ResolveWaveSdfModeForBeat(beatIndex));
                    _morphParamsCleared = false;
                }
                else if (hasDistinctPrev && beatLocal01 < BeatGhostEchoEndFraction)
                {
                    // Trailing double-exposure memory silhouette after body morph completes (0.62 -> 0.78).
                    float echoU = Math.Clamp(
                        (beatLocal01 - BeatBodyMorphFraction) / (BeatGhostEchoEndFraction - BeatBodyMorphFraction),
                        0f,
                        1f);
                    float echoDecay = 1.0f - SmoothStep01(echoU);
                    chroma = MathF.Max(chroma, (0.16f + 0.14f * act2U) * echoDecay);
                    SetWhaleFloat(mat, ParamMorphActive, ref _uMorphActive, 0.0f);
                    SetWhaleFloat(mat, ParamMorphProgress, ref _uMorphProgress, 1.0f);
                    SetWhaleFloat(mat, ParamPrevSkinHasTex, ref _uPrevSkinHasTex, 1.0f);
                    _morphParamsCleared = false;
                }
                else
                {
                    ClearMorphShaderParamsOnce(mat);
                }

                SetWhaleFloat(mat, ParamStarryIntensity, ref _uStarryIntensity, 1.0f);
                SetWhaleFloat(mat, ParamPaintSurge, ref _uPaintSurge, 0.30f + 0.60f * beatPulse);
                SetWhaleFloat(mat, ParamDeathDissolve, ref _uDeathDissolve, 0.0f);
                SetWhaleFloat(mat, ParamDeathFlash, ref _uDeathFlash, 0.28f * beatPulse);
                SetWhaleFloat(mat, ParamDeathChroma, ref _uDeathChroma, chroma);
                // Keep death_prism = 0 during Act II to avoid wasted 4-tap rim fetches.
                SetWhaleFloat(mat, ParamDeathPrism, ref _uDeathPrism, 0.0f);
                SetWhaleVec3(mat, ParamDeathEdgeColor, ref _hasUDeathEdge, ref _uDeathEdge,
                    ImaginationCorridorStyleSpec.ColorToVec3(nextSpec.WaveCrestColor));
            }
        }
        else if (t < ClimaxEndSec)
        {
            // Act III (2.52s -> 3.00s): Continuous inhale pullback -> poised lifted peak -> settle.
            actIndex = 3;
            EnsureBeatsTriggeredUpTo(_beatCount, isDeterministicStep);
            beatIndex = _beatCount;
            _currentBeatIndex = beatIndex;

            if (!_climaxSfxPlayed && t >= ClimaxSfxTriggerSec)
            {
                _climaxSfxPlayed = true;
                PlayDeathSfx(ClimaxSfxPath, 0.68f);
            }

            if (!_awakeningTriggered && t >= AwakeningTriggerSec)
            {
                TriggerAwakeningPeel(t, isDeterministicStep);
            }
            else if (_awakeningTriggered && t >= AwakeningTriggerSec)
            {
                UpdateActFourSunriseMood(t);
            }

            float climaxU = Math.Clamp((t - FlashbackEndSec) / (ClimaxEndSec - FlashbackEndSec), 0f, 1f);
            float climaxSmooth = SmoothStep01(climaxU);
            beatLocal01 = climaxU;
            beatPulse = 0f;
            climaxConverge01 = climaxU;

            activeStyleId = ImaginationCorridorStyleSpec.StarryNightStyleId;
            previousStyleId = _beatCount > 0 ? _sequence[_beatCount - 1] : activeStyleId;
            ImaginationCorridorStyleSpec starry = ImaginationCorridorStyleSpec.StarryNight;
            activeCrest = starry.WaveCrestColor;
            activeGlow = starry.WaveGlowColor;

            mappedDieTime = Mathf.Lerp(0.49f, 0.54f, climaxSmooth);

            // C1-continuous anticipation inhale (0..0.52) -> lifted peak (0.72) -> poised settle (1.00).
            float dx;
            float dy;
            float rotDeg;
            float bodyScale;
            if (climaxU <= 0.52f)
            {
                float inhale = SmoothStep01(climaxU / 0.52f);
                dx = 10.0f * inhale;
                dy = 6.0f * inhale;
                rotDeg = -1.8f * inhale;
                bodyScale = 1.0f - 0.015f * inhale;
            }
            else if (climaxU <= 0.72f)
            {
                float lift = SmoothStep01((climaxU - 0.52f) / 0.20f);
                dx = Mathf.Lerp(10.0f, 0.0f, lift);
                dy = Mathf.Lerp(6.0f, -14.0f, lift);
                rotDeg = Mathf.Lerp(-1.8f, 0.8f, lift);
                bodyScale = Mathf.Lerp(0.985f, 1.032f, lift);
            }
            else
            {
                float settle = SmoothStep01((climaxU - 0.72f) / 0.28f);
                dx = 0.0f;
                dy = -14.0f;
                rotDeg = Mathf.Lerp(0.8f, 0.0f, settle);
                bodyScale = Mathf.Lerp(1.032f, 1.000f, settle);
            }
            bodyOffset = new Vector2(dx, dy);
            bodyRot = Mathf.DegToRad(rotDeg);
            bodyScaleVec = new Vector2(bodyScale, bodyScale);

            SetStarryAuraStrength(Mathf.Lerp(0.45f, 0.78f, climaxSmooth), detTime);

            // Decode "星夜之兽" -> "想象之兽" early (climaxU 0.06..0.44 => t = 2.55..2.73s)
            // so clean "想象之兽" shines across the entire peak of the prism spiral (2.73..3.00s).
            int lastIdx = _sequence.Length - 1;
            titleLockFrom = _sequenceTitles[lastIdx];
            titleLockTo = _baseTitle;
            float titleT = Math.Clamp((climaxU - 0.06f) / 0.38f, 0f, 1f);
            displayTitle = BuildCachedGlitchTitle(
                titleLockFrom,
                titleLockTo,
                titleT,
                seed: 99,
                scrambleEnd: 0.32f,
                revealEnd: 0.90f);
            float colorT = SmoothStep01(Math.Clamp((titleT - 0.20f) / 0.65f, 0f, 1f));
            titleAccent = _sequenceColors[lastIdx].Accent.Lerp(_baseTitleColors.Accent, colorT);
            titleOutline = _sequenceColors[lastIdx].Outline.Lerp(_baseTitleColors.Outline, colorT);
            titleLiftPx = Mathf.Lerp(8.0f, 18.0f, climaxSmooth);

            vignetteAlpha = Mathf.Lerp(0.33f, 0.36f, climaxU);
            flashAlpha = MathF.Pow(climaxU, 2.8f) * 0.20f;
            if (t >= AwakeningTriggerSec)
            {
                awakening01 = Math.Clamp((t - AwakeningTriggerSec) / (StandardDurationSec - AwakeningTriggerSec), 0f, 1f);
            }

            if (mat != null)
            {
                if (isDeterministicStep)
                    SetWhaleFloat(mat, ParamTimeSec, ref _uTimeSec, t);
                ClearMorphShaderParamsOnce(mat);
                SetWhaleFloat(mat, ParamStarryIntensity, ref _uStarryIntensity, 1.0f);
                SetWhaleFloat(mat, ParamPaintSurge, ref _uPaintSurge, Mathf.Lerp(0.30f, 0.90f, climaxSmooth));
                SetWhaleFloat(mat, ParamDeathDissolve, ref _uDeathDissolve, 0.0f);
                SetWhaleFloat(mat, ParamDeathFlash, ref _uDeathFlash, MathF.Pow(climaxU, 2.2f) * 0.52f);
                SetWhaleFloat(mat, ParamDeathChroma, ref _uDeathChroma, Mathf.Lerp(0.16f, 0.44f, climaxU));
                SetWhaleFloat(mat, ParamDeathPrism, ref _uDeathPrism, climaxSmooth);
                SetWhaleVec3(mat, ParamDeathEdgeColor, ref _hasUDeathEdge, ref _uDeathEdge, DefaultAwakeningEdgeColor);
            }
        }
        else
        {
            // Act IV (3.00s -> 4.40s): Serene upward spiritual ascent & golden-ink dissolution into golden dawn.
            actIndex = 4;
            EnsureBeatsTriggeredUpTo(_beatCount, isDeterministicStep);
            beatIndex = _beatCount;
            _currentBeatIndex = beatIndex;

            if (!_climaxSfxPlayed)
            {
                _climaxSfxPlayed = true;
                PlayDeathSfx(ClimaxSfxPath, 0.68f);
            }

            if (!_awakeningTriggered)
            {
                TriggerAwakeningPeel(t, isDeterministicStep);
            }
            else
            {
                UpdateActFourSunriseMood(t);
            }

            if (!_awakeningWaveSfxPlayed && t >= AwakeningWaveSfxTriggerSec)
            {
                _awakeningWaveSfxPlayed = true;
                PlayDeathSfx(AwakeningWaveSfxPath, 0.34f);
            }

            float act4U = Math.Clamp((t - ClimaxEndSec) / (StandardDurationSec - ClimaxEndSec), 0f, 1f);
            float rawDissolve = Math.Clamp((t - DissolveStartSec) / (DissolveEndSec - DissolveStartSec), 0f, 1f);
            dissolve01 = rawDissolve >= 1.0f
                ? 1.0f
                : Mathf.Lerp(rawDissolve, SmoothStep01(rawDissolve), 0.35f);
            awakening01 = Math.Clamp((t - AwakeningTriggerSec) / (StandardDurationSec - AwakeningTriggerSec), 0f, 1f);
            beatLocal01 = act4U;
            beatPulse = 0f;
            climaxConverge01 = 1.0f - Math.Clamp(act4U / 0.35f, 0f, 1f);

            activeStyleId = ImaginationCorridorStyleSpec.StarryNightStyleId;
            previousStyleId = activeStyleId;
            ImaginationCorridorStyleSpec starry = ImaginationCorridorStyleSpec.StarryNight;
            activeCrest = starry.WaveCrestColor;
            activeGlow = starry.WaveGlowColor;

            // Smooth Boss floor cast shadow fade across 3.00..3.85s.
            float shadowAlpha = 1.0f - SmoothStep(DissolveStartSec, ShadowFadeEndSec, t);
            if (_bg != null && GodotObject.IsInstanceValid(_bg) &&
                MathF.Abs(shadowAlpha - _lastShadowAlphaOverride) > UniformEpsilon)
            {
                _lastShadowAlphaOverride = shadowAlpha;
                _bg.SetActorShadowAlphaOverride(_creature, shadowAlpha);
            }

            // Graceful parting pose (0.54 -> 1.08s) + counter-compensated gentle upward rise toward the sunlit arch.
            mappedDieTime = Mathf.Lerp(0.54f, ActFourDieAnimEndSec, rawDissolve);
            float ascentY = Mathf.Lerp(-14.0f, -124.0f, EaseOutQuad(rawDissolve));
            bodyOffset = new Vector2(-16.0f * rawDissolve, ascentY);
            bodyRot = -Mathf.DegToRad(6.2f * rawDissolve);
            bodyScaleVec = Vector2.One;

            float auraFade = 1.0f - SmoothStep01(Math.Clamp(act4U / 0.68f, 0f, 1f));
            SetStarryAuraStrength(0.78f * auraFade, detTime);

            displayTitle = _baseTitle;
            titleLockFrom = _baseTitle;
            titleLockTo = _baseTitle;
            (titleAccent, titleOutline) = _baseTitleColors;
            titleLiftPx = Mathf.Lerp(18.0f, 44.0f, SmoothStep01(act4U));
            // Fade "想象之兽" cleanly across 3.40..3.94s right before the final spark at 4.05s.
            titleAlpha = t <= TitleFadeStartSec
                ? 1.0f
                : 1.0f - SmoothStep(TitleFadeStartSec, TitleFadeEndSec, t);

            // Single clean vignette fade 0.36 -> 0.0 over 3.00..3.85s.
            vignetteAlpha = 0.36f * (1.0f - SmoothStep(DissolveStartSec, VignetteFadeEndSec, t));
            flashAlpha = 0.20f * MathF.Pow(1.0f - Math.Clamp(act4U / 0.26f, 0f, 1f), 2.4f);

            if (dissolve01 >= 1.0f)
            {
                skipWhaleUpdate = true;
                if (!_dissolveFinalized && mat != null)
                {
                    ClearMorphShaderParamsOnce(mat);
                    SetWhaleFloat(mat, ParamDeathDissolve, ref _uDeathDissolve, 1.0f);
                    SetWhaleFloat(mat, ParamDeathFlash, ref _uDeathFlash, 0.0f);
                    SetWhaleFloat(mat, ParamDeathChroma, ref _uDeathChroma, 0.0f);
                    SetWhaleFloat(mat, ParamDeathPrism, ref _uDeathPrism, 0.0f);
                    SetWhaleFloat(mat, ParamPaintSurge, ref _uPaintSurge, 0.0f);
                    _dissolveFinalized = true;
                }
            }
            else
            {
                _dissolveFinalized = false;
                if (mat != null)
                {
                    if (isDeterministicStep)
                        SetWhaleFloat(mat, ParamTimeSec, ref _uTimeSec, t);
                    ClearMorphShaderParamsOnce(mat);
                    SetWhaleFloat(mat, ParamPaintSurge, ref _uPaintSurge, 0.90f * (1.0f - SmoothStep(0.0f, 0.55f, act4U)));
                    SetWhaleFloat(mat, ParamDeathDissolve, ref _uDeathDissolve, dissolve01);
                    SetWhaleFloat(mat, ParamDeathFlash, ref _uDeathFlash, 0.52f * MathF.Pow(1.0f - Math.Clamp(act4U / 0.30f, 0f, 1f), 2.0f));
                    SetWhaleFloat(mat, ParamDeathChroma, ref _uDeathChroma, 0.44f * (1.0f - Math.Clamp(act4U / 0.45f, 0f, 1f)));
                    SetWhaleFloat(mat, ParamDeathPrism, ref _uDeathPrism, 1.0f - SmoothStep01(Math.Clamp(act4U / 0.72f, 0f, 1f)));
                    SetWhaleVec3(mat, ParamDeathEdgeColor, ref _hasUDeathEdge, ref _uDeathEdge, DefaultAwakeningEdgeColor);
                }
            }
        }

        Vector2 whaleCenterGlobal;
        if (skipWhaleUpdate)
        {
            if (_creatureNode.Visuals is { } hiddenVisuals &&
                GodotObject.IsInstanceValid(hiddenVisuals) &&
                hiddenVisuals.Visible)
            {
                hiddenVisuals.Visible = false;
            }
            whaleCenterGlobal = _lastWhaleCenterGlobal;
        }
        else
        {
            if (!spineAlreadyScrubbed)
            {
                ScrubSpineDieAnimation(mappedDieTime);
                chestLocal = QueryChestOriginLocal(out hasChestLocal);
            }

            if (_capturedVisualsTransform &&
                _creatureNode.Visuals is { } visuals &&
                GodotObject.IsInstanceValid(visuals))
            {
                visuals.Position = _baseVisualsPos + bodyOffset;
                visuals.Rotation = _baseVisualsRot + bodyRot;
                visuals.Scale = new Vector2(
                    _baseVisualsScale.X * bodyScaleVec.X,
                    _baseVisualsScale.Y * bodyScaleVec.Y);
                bool shouldBeVisible = dissolve01 < 0.999f;
                if (visuals.Visible != shouldBeVisible)
                    visuals.Visible = shouldBeVisible;
            }

            whaleCenterGlobal = ComputeWhaleCenterGlobal(chestLocal, hasChestLocal);
            _lastWhaleCenterGlobal = whaleCenterGlobal;
        }

        var vfxState = new ImaginationDeathVfxState
        {
            ElapsedNorm = elapsedNorm,
            CanonicalTimeSec = t,
            ActIndex = actIndex,
            BeatIndex = beatIndex,
            BeatLocal01 = beatLocal01,
            BeatPulse = beatPulse,
            ClimaxConverge01 = climaxConverge01,
            Dissolve01 = dissolve01,
            Awakening01 = awakening01,
            ActiveStyleId = activeStyleId,
            PreviousStyleId = previousStyleId,
            ActiveCrestColor = activeCrest,
            ActiveGlowColor = activeGlow,
            TitleAccentColor = titleAccent,
            TitleOutlineColor = titleOutline,
            DisplayTitleText = displayTitle,
            TitleLockFromText = titleLockFrom,
            TitleLockToText = titleLockTo,
            HeroSafeMaxXGlobal = HeroSafeMaxXGlobalDefault,
            TitleAlpha = titleAlpha,
            TitleLiftPx = titleLiftPx,
            WhaleCenterGlobal = whaleCenterGlobal,
            TitleAnchorGlobal = _titleAnchorGlobal,
            VignetteAlpha = vignetteAlpha,
            FlashAlpha = flashAlpha,
        };

        bool vfxImmediate = isDeterministicStep || forceVfxImmediate;
        if (_backHalo != null && GodotObject.IsInstanceValid(_backHalo))
        {
            Vector2 whaleCenterLocal = _backHalo.IsInsideTree()
                ? _backHalo.ToLocal(whaleCenterGlobal)
                : whaleCenterGlobal - _creatureNode.GlobalPosition;
            _backHalo.ApplyState(in vfxState, whaleCenterLocal, vfxImmediate);
        }

        if (_vfx != null && GodotObject.IsInstanceValid(_vfx))
        {
            _vfx.ApplyState(in vfxState, vfxImmediate);
        }
    }

    private int ResolveWaveSdfModeForBeat(int beatIndex)
    {
        if (_sequence.Length < 2)
            return 0;

        // Starry-night kills (length 9 on desktop, 2..9 on mobile visited-only):
        // intermediate beats use entering SDF (all unique), final beat (-> starry_night) forces
        // smooth golden-cobalt Van Gogh oil brushstroke return.
        if (string.Equals(_sequence[0], ImaginationCorridorStyleSpec.StarryNightStyleId, StringComparison.Ordinal))
            return beatIndex >= _beatCount ? 2 : 0;

        // Non-starry kills (length 8 on desktop, 2..8 on mobile visited-only):
        // exiting prev form drives every SDF -> every visited form gets its own unique SDF, 0 duplicates!
        return 1;
    }

    private void FireBeatZeroImpact(ImaginationCorridorStyleSpec initialSpec)
    {
        if (_backHalo != null && GodotObject.IsInstanceValid(_backHalo))
        {
            _backHalo.NotifyBeatTransition(0, initialSpec.StyleId, initialSpec.WaveCrestColor, initialSpec.WaveGlowColor, 0f);
        }

        if (_vfx != null && GodotObject.IsInstanceValid(_vfx))
        {
            _vfx.NotifyBeatTransition(0, initialSpec.StyleId, initialSpec.WaveCrestColor, initialSpec.WaveGlowColor, 0f);
        }
    }

    private int ResolveBeatIndexAtTime(float t)
    {
        if (_beatCount <= 0)
            return 0;

        int beat = 1;
        for (int i = 0; i < _beatCount; i++)
        {
            if (t >= _beatStartTimes[i])
                beat = i + 1;
            else
                break;
        }

        return Math.Clamp(beat, 1, _beatCount);
    }

    private void EnsureBeatsTriggeredUpTo(int targetBeat, bool isDeterministicStep)
    {
        int clamped = Math.Clamp(targetBeat, 0, _beatCount);
        if (_triggeredBeatCount >= clamped)
            return;

        while (_triggeredBeatCount < clamped)
        {
            int nextBeat = _triggeredBeatCount + 1;
            bool isSkippedIntermediate = nextBeat < clamped;
            // When multiple beats are skipped in one frame or seek, only snap the background once
            // for clamped - 1 so _previousImaginationStyle is exact without loading discarded beats.
            bool snapBackgroundForSkipped = isSkippedIntermediate && nextBeat == clamped - 1;
            EnterBeat(nextBeat, isSkippedIntermediate, snapBackgroundForSkipped, isDeterministicStep);
            _triggeredBeatCount = nextBeat;
        }
    }

    private void EnterBeat(
        int beatIndex,
        bool isSkippedIntermediate,
        bool snapBackgroundForSkipped,
        bool isDeterministicStep)
    {
        string prevStyleId = _sequence[beatIndex - 1];
        string nextStyleId = _sequence[beatIndex];
        ImaginationCorridorStyleSpec prevSpec = GetStyleSpec(prevStyleId);
        ImaginationCorridorStyleSpec nextSpec = GetStyleSpec(nextStyleId);
        float beatStartSec = _beatStartTimes[beatIndex - 1];
        float beatDur = _beatDurations[beatIndex - 1];
        int waveSdfMode = ResolveWaveSdfModeForBeat(beatIndex);

        if (!_nonStarryPropsDisabled && _creatureNode != null && GodotObject.IsInstanceValid(_creatureNode))
        {
            // Clear behind-body theatre props once on Beat 1 so no stale cutout/CRT/shard lingers.
            DisableAllNonStarryBeastTheatreProps(_creatureNode);
            _nonStarryPropsDisabled = true;
            _lastLethalPropReveal = 0f;
        }

        if (!isSkippedIntermediate)
        {
            ApplySkinImmediate(nextSpec);
            ApplyBaseStyleShaderParams(nextSpec, starryIntensity: 1.0f, paintSurge: 0.90f);
            PushBeatMorphInvariantParams(prevSpec, nextSpec, waveSdfMode, isDeterministicStep);
        }

        if (_bg != null && GodotObject.IsInstanceValid(_bg) && (!isSkippedIntermediate || snapBackgroundForSkipped))
        {
            if (_lowPerfFlashback)
                _bg.EvictLowPerfStyleTexturesExcept(prevSpec.StyleId, nextSpec.StyleId);
            Vector2 originUv = _bg.ResolveCreatureCorridorUv(_creatureNode);
            if (isSkippedIntermediate)
            {
                // Snap only the immediately preceding jumped beat so _previousImaginationStyle matches _sequence[targetBeat - 1].
                _bg.TriggerImaginationStyleWave(
                    nextSpec,
                    originUv,
                    durationSeconds: 0f,
                    surge: 0.50f,
                    instant: true,
                    surgeDecaySeconds: 0f,
                    waveSdfMode: waveSdfMode);
            }
            else
            {
                float scale = isDeterministicStep ? 1.0f : _durationScale;
                _bg.TriggerImaginationStyleWave(
                    nextSpec,
                    originUv,
                    durationSeconds: beatDur * scale * 0.68f,
                    surge: 0.90f,
                    instant: false,
                    surgeDecaySeconds: beatDur * scale * 1.15f,
                    waveSdfMode: waveSdfMode);
            }
        }

        if (!isSkippedIntermediate && !isDeterministicStep && !NonInteractiveMode.IsActive)
            RequestLiveLookaheadFromBeat(beatIndex);

        if (_backHalo != null && GodotObject.IsInstanceValid(_backHalo))
        {
            _backHalo.NotifyBeatTransition(beatIndex, nextSpec.StyleId, nextSpec.WaveCrestColor, nextSpec.WaveGlowColor, beatStartSec);
        }

        if (_vfx != null && GodotObject.IsInstanceValid(_vfx))
        {
            _vfx.NotifyBeatTransition(beatIndex, nextSpec.StyleId, nextSpec.WaveCrestColor, nextSpec.WaveGlowColor, beatStartSec);
        }

        if (!isSkippedIntermediate)
        {
            // Match FMOD cue 1:1 with the active wave SDF form (e.g. shutter click on realism Beat 1 when mode == 1).
            string sfxStyleId = waveSdfMode == 1 ? prevSpec.StyleId : nextSpec.StyleId;
            float volume;
            if (beatIndex == _beatCount)
            {
                volume = 0.48f;
            }
            else
            {
                float frac = _beatCount > 2 ? (float)(beatIndex - 1) / (_beatCount - 2) : 1.0f;
                volume = Mathf.Lerp(0.32f, 0.52f, frac);
            }
            if (_fastMode)
                volume *= 0.80f;

            PlayDeathSfx(GetBeatSfxPath(sfxStyleId), volume);
        }
    }

    private void TriggerAwakeningPeel(float canonicalTimeSec, bool isDeterministicStep)
    {
        _awakeningTriggered = true;

        if (_bg != null && GodotObject.IsInstanceValid(_bg))
        {
            float fadeSeconds = 1.25f * (isDeterministicStep ? 1.0f : _durationScale);
            // Seed exact sunrise curve weights without an extra ApplyAllParameters(), then peel paint
            // with surge = 0.0 to eliminate the shader ph = t * (... + 0.38 * surge) phase-teleport!
            UpdateActFourSunriseMood(canonicalTimeSec);
            _bg.SetImaginationStyleProgress(
                ImaginationCorridorStyleSpec.StarryNight,
                active: false,
                progress: 0f,
                surge: 0.0f,
                instant: false,
                fadeSeconds: fadeSeconds,
                surgeDecaySeconds: 0f);
        }

        // Stagger regent_forge (2.98s) and soul_fysh_wave (3.10s, +120ms separation) for a clean mix.
        PlayDeathSfx(AwakeningForgeSfxPath, 0.50f);
    }

    private void UpdateActFourSunriseMood(float t)
    {
        if (_bg == null || !GodotObject.IsInstanceValid(_bg))
            return;

        Vector3 weights;
        if (t <= AwakeningTriggerSec)
        {
            weights = SunriseStartMood;
        }
        else if (t < SunriseMidSec)
        {
            float s1 = SmoothStep01((t - AwakeningTriggerSec) / (SunriseMidSec - AwakeningTriggerSec));
            weights = SunriseStartMood.Lerp(SunriseMidMood, s1);
        }
        else if (t < SunriseEndSec)
        {
            float s2 = SmoothStep01((t - SunriseMidSec) / (SunriseEndSec - SunriseMidSec));
            weights = SunriseMidMood.Lerp(SunriseEndMood, s2);
        }
        else
        {
            weights = SunriseEndMood;
        }

        float sum = weights.X + weights.Y + weights.Z;
        if (sum > 0.0001f)
            weights /= sum;

        JourneySkyMood mood = t < 3.22f
            ? JourneySkyMood.StarryNight
            : (t < 3.80f ? JourneySkyMood.Dusk : JourneySkyMood.Daylight);
        _bg.SetMoodWeights(weights, mood, instant: true, fadeSeconds: 0f, apply: false);
    }

    private void CacheSpineBindings()
    {
        if (_spineBindingsCached)
            return;

        MegaSprite? spineBody = ResolveSpineBody();
        if (spineBody == null)
            return;

        _spineBindingsCached = true;
        _cachedAnimState = spineBody.TryGetAnimationState();
        _cachedSkeleton = spineBody.GetSkeleton();
        _cachedMaterial = ResolveWhaleMaterialUncached(spineBody);
        _hasUpdateSkeleton = spineBody.BoundObject.HasMethod(MethodUpdateSkeleton);
        _dieAnimEnd = DefaultDieAnimEndSec;
        _dieTrackVerified = false;

        // Switch SpineSprite to UpdateMode_Manual during death so our explicit update_skeleton(0f)
        // runs ONCE per frame instead of double-ticking on top of UpdateMode_Process.
        if (spineBody.BoundObject.HasMethod(MethodSetUpdateMode) &&
            ClassDB.ClassExists(ClassSpineConstant) &&
            ClassDB.ClassHasIntegerConstant(ClassSpineConstant, ConstUpdateModeManual))
        {
            if (spineBody.BoundObject.HasMethod(MethodGetUpdateMode))
            {
                using Variant prevVar = spineBody.BoundObject.Call(MethodGetUpdateMode);
                _prevSpineUpdateMode = prevVar.AsInt64();
            }

            long manualMode = ClassDB.ClassGetIntegerConstant(ClassSpineConstant, ConstUpdateModeManual);
            using Variant _ = spineBody.BoundObject.Call(MethodSetUpdateMode, manualMode);
            _spineUpdateModeOverridden = true;
        }

        // Cache the 12 Spine slot GodotObject wrappers once (works on both v114.0 and v111.1 with zero #if).
        if (_cachedSkeleton?.BoundObject != null &&
            GodotObject.IsInstanceValid(_cachedSkeleton.BoundObject) &&
            _cachedSkeleton.BoundObject.HasMethod(MethodFindSlot))
        {
            for (int i = 0; i < PreservedSlotSpecs.Length; i++)
            {
                using Variant slotVar = _cachedSkeleton.BoundObject.Call(MethodFindSlot, PreservedSlotSpecs[i].Name);
                GC.KeepAlive(_cachedSkeleton.BoundObject);
                GodotObject? slotObj = slotVar.VariantType == Variant.Type.Object ? slotVar.AsGodotObject() : null;
                if (slotObj != null && GodotObject.IsInstanceValid(slotObj) && slotObj.HasMethod(MethodSetColor))
                {
                    _cachedSlotObjects[i] = slotObj;
                }
                else
                {
                    DisposeIfDisposable(slotObj);
                    _cachedSlotObjects[i] = null;
                }
            }
        }

        // Re-apply preserved slot colors right after update_skeleton()'s internal animation_state.apply()
        // and immediately before Spine rebuilds world transforms and mesh vertex colors.
        if (!_beforeTransformConnected)
        {
            _beforeTransformCallable = Callable.From((Variant _) =>
            {
                if (_finished || !GodotObject.IsInstanceValid(this))
                    return;
                ApplyPreservedSlotColors();
                _slotColorsAppliedInSignal = true;
            });
            spineBody.ConnectBeforeWorldTransformsChange(_beforeTransformCallable);
            _beforeTransformConnected = true;
        }
    }

    private void DisposeCachedSpineBindings()
    {
        MegaSprite? spineBody = ResolveSpineBody();
        if (_beforeTransformConnected && spineBody != null && GodotObject.IsInstanceValid(spineBody.BoundObject))
        {
            if (spineBody.BoundObject.IsConnected(SignalBeforeWorldTransformsChange, _beforeTransformCallable))
            {
                spineBody.DisconnectBeforeWorldTransformsChange(_beforeTransformCallable);
            }
        }
        _beforeTransformConnected = false;

        if (_spineUpdateModeOverridden &&
            _prevSpineUpdateMode.HasValue &&
            spineBody != null &&
            GodotObject.IsInstanceValid(spineBody.BoundObject) &&
            spineBody.BoundObject.HasMethod(MethodSetUpdateMode))
        {
            using Variant _ = spineBody.BoundObject.Call(MethodSetUpdateMode, _prevSpineUpdateMode.Value);
        }
        _spineUpdateModeOverridden = false;
        _prevSpineUpdateMode = null;

        for (int i = 0; i < _cachedSlotObjects.Length; i++)
        {
            GodotObject? slotObj = _cachedSlotObjects[i];
            _cachedSlotObjects[i] = null;
            DisposeIfDisposable(slotObj);
        }

        // Never call Dispose() on long-lived MegaAnimationState / MegaSkeleton wrappers (owned by SpineSprite).
        _cachedAnimState = null;
        _cachedSkeleton = null;

        _spineBindingsCached = false;
        _dieTrackVerified = false;
    }

    private void ApplyPreservedSlotColors()
    {
        for (int i = 0; i < _cachedSlotObjects.Length; i++)
        {
            GodotObject? slot = _cachedSlotObjects[i];
            if (slot == null || !GodotObject.IsInstanceValid(slot))
                continue;

            using Variant _ = slot.Call(MethodSetColor, PreservedSlotSpecs[i].Color);
            GC.KeepAlive(slot);
        }
    }

    private void ApplySkinImmediate(ImaginationCorridorStyleSpec spec)
    {
        string? desiredSkin = spec.SpineSkinName;
        if (string.IsNullOrWhiteSpace(desiredSkin))
            desiredSkin = "default";

        if (string.Equals(_appliedSkinName, desiredSkin, StringComparison.Ordinal))
            return;

        if (!_spineBindingsCached)
            CacheSpineBindings();

        MegaSkeleton? skeleton = _cachedSkeleton;
        if (skeleton?.BoundObject == null || !GodotObject.IsInstanceValid(skeleton.BoundObject))
            return;

        MegaSkeletonDataResource? skelData = null;
        MegaSkin? skin = null;
        try
        {
            skelData = skeleton.GetData();
            skin = skelData?.FindSkin(desiredSkin);
            if (skin == null)
                return;

            skeleton.SetSkin(skin);
            skeleton.SetSlotsToSetupPose();
        }
        finally
        {
            // Dispose only the transient MegaSkin wrapper; never dispose shared MegaSkeletonDataResource.
            DisposeIfDisposable(skin);
        }

        // Immediately re-apply current animation state + preserved slot colors to avoid any 1-frame flash.
        if (_cachedAnimState?.BoundObject != null && GodotObject.IsInstanceValid(_cachedAnimState.BoundObject))
        {
            _cachedAnimState.Apply(skeleton);
        }
        ApplyPreservedSlotColors();
        _appliedSkinName = desiredSkin;
    }

    private void ScrubSpineDieAnimation(float mappedDieTime)
    {
        MegaSprite? spineBody = ResolveSpineBody();
        if (spineBody == null)
            return;

        if (!_spineBindingsCached)
            CacheSpineBindings();

        MegaAnimationState? animState = _cachedAnimState;
        MegaSkeleton? skeleton = _cachedSkeleton;
        if (animState?.BoundObject == null || !GodotObject.IsInstanceValid(animState.BoundObject))
            return;

        if (!_dieTrackVerified)
        {
            bool needsSetDie = false;
            using (TrackEntryScope(animState.GetCurrent(0), out MegaTrackEntry? existing))
            {
                if (existing != null && string.Equals(existing.GetAnimationName(), "die", StringComparison.Ordinal))
                {
                    // Reuse the single GetCurrent(0) track entry directly (no second wrapper fetch).
                    existing.SetMixDuration(0f);
                    existing.SetTimeScale(0f);
                    float animEnd = existing.GetAnimationEnd();
                    _dieAnimEnd = animEnd > 0.01f ? animEnd : DefaultDieAnimEndSec;
                    existing.SetTrackTime(Math.Clamp(mappedDieTime, 0f, _dieAnimEnd));
                    _dieTrackVerified = true;
                }
                else
                {
                    needsSetDie = true;
                }
            }

            if (needsSetDie)
            {
                if (HasAnimationNoLeak(skeleton, "die"))
                {
                    animState.SetAnimation("die", loop: false, trackId: 0);
                }

                using (TrackEntryScope(animState.GetCurrent(0), out MegaTrackEntry? track))
                {
                    if (track != null)
                    {
                        track.SetMixDuration(0f);
                        track.SetTimeScale(0f);
                        float animEnd = track.GetAnimationEnd();
                        _dieAnimEnd = animEnd > 0.01f ? animEnd : DefaultDieAnimEndSec;
                        track.SetTrackTime(Math.Clamp(mappedDieTime, 0f, _dieAnimEnd));
                        _dieTrackVerified = true;
                    }
                }
            }
        }
        else
        {
            using (TrackEntryScope(animState.GetCurrent(0), out MegaTrackEntry? track))
            {
                if (track != null)
                {
                    track.SetTrackTime(Math.Clamp(mappedDieTime, 0f, _dieAnimEnd));
                }
                else
                {
                    _dieTrackVerified = false;
                }
            }
        }

        if (skeleton?.BoundObject != null && GodotObject.IsInstanceValid(skeleton.BoundObject))
        {
            animState.Apply(skeleton);
            if (!_hasUpdateSkeleton || !_beforeTransformConnected)
            {
                ApplyPreservedSlotColors();
            }
        }

        if (_hasUpdateSkeleton)
        {
            _slotColorsAppliedInSignal = false;
            using Variant _ = spineBody.BoundObject.Call(MethodUpdateSkeleton, 0f);
            if (!_slotColorsAppliedInSignal)
            {
                ApplyPreservedSlotColors();
            }
        }
    }

    private static bool HasAnimationNoLeak(MegaSkeleton? skeleton, string animName)
    {
        if (skeleton?.BoundObject == null || !GodotObject.IsInstanceValid(skeleton.BoundObject))
            return false;

        MegaSkeletonDataResource? skelData = skeleton.GetData();
        if (skelData?.BoundObject == null || !GodotObject.IsInstanceValid(skelData.BoundObject))
            return false;

        using Variant animVar = skelData.BoundObject.Call(MethodFindAnimation, animName);
        GC.KeepAlive(skelData.BoundObject);
        using GodotObject? animObj = animVar.VariantType == Variant.Type.Object ? animVar.AsGodotObject() : null;
        return animObj != null;
    }

    private static void DisposeIfDisposable(object? obj)
    {
        if (obj == null)
            return;

        if (obj is MegaSpineBinding binding)
        {
            if (binding.BoundObject != null && GodotObject.IsInstanceValid(binding.BoundObject))
            {
                ((object)binding as IDisposable)?.Dispose();
            }
            return;
        }

        if (obj is GodotObject godotObj)
        {
            if (GodotObject.IsInstanceValid(godotObj))
            {
                godotObj.Dispose();
            }
            return;
        }

        (obj as IDisposable)?.Dispose();
    }

    private float ReadInitialStarryIntensity()
    {
        if (ResolveWhaleMaterial() is not { } mat)
            return 1.0f;

        using Variant val = mat.GetShaderParameter(ParamStarryIntensity);
        if (val.VariantType is Variant.Type.Float or Variant.Type.Int)
        {
            float f = val.AsSingle();
            if (float.IsFinite(f))
                return Math.Clamp(f, 0f, 1f);
        }

        return 1.0f;
    }

    private void ApplyBaseStyleShaderParams(
        ImaginationCorridorStyleSpec spec,
        float starryIntensity,
        float paintSurge)
    {
        if (ResolveWhaleMaterial() is not { } mat)
            return;

        SetWhaleFloat(mat, ParamStarryIntensity, ref _uStarryIntensity, starryIntensity);
        SetWhaleFloat(mat, ParamPaintSurge, ref _uPaintSurge, paintSurge);
        SetWhaleVec3(mat, ParamStyleTint, ref _hasUStyleTint, ref _uStyleTint,
            ImaginationCorridorStyleSpec.ColorToVec3(spec.MonsterStyleTint));
        SetWhaleFloat(mat, ParamFlowSpeed, ref _uFlowSpeed, Math.Clamp(spec.MonsterFlowSpeed, 0.05f, 4.0f));
        SetWhaleFloat(mat, ParamStyleMotionMode, ref _uStyleMotionMode, spec.MotionMode);
    }

    private void PushBeatMorphInvariantParams(
        ImaginationCorridorStyleSpec prevSpec,
        ImaginationCorridorStyleSpec nextSpec,
        int waveSdfMode,
        bool isDeterministicStep)
    {
        if (ResolveWhaleMaterial() is not { } mat)
            return;

        bool allowBlocking = isDeterministicStep || NonInteractiveMode.IsActive;
        Texture2D? prevTex = null;
        if (_lowPerfFlashback)
        {
            EvictOtherLowPerfSkinTextures(prevSpec.StyleId, nextSpec.StyleId);
            if (!string.Equals(prevSpec.StyleId, nextSpec.StyleId, StringComparison.Ordinal))
                prevTex = GetOrLoadSkinTexture(prevSpec, allowBlocking);
        }
        else if (!string.Equals(prevSpec.StyleId, nextSpec.StyleId, StringComparison.Ordinal))
        {
            prevTex = GetOrLoadSkinTexture(prevSpec, allowBlocking);
        }
        if (prevTex != null && GodotObject.IsInstanceValid(prevTex) && !ReferenceEquals(_uPrevSkinTex, prevTex))
        {
            _uPrevSkinTex = prevTex;
            mat.SetShaderParameter(ParamPrevSkinTex, prevTex);
        }

        SetWhaleFloat(mat, ParamPrevMotionMode, ref _uPrevMotionMode, prevSpec.MotionMode);
        SetWhaleVec3(mat, ParamPrevStyleTint, ref _hasUPrevStyleTint, ref _uPrevStyleTint,
            ImaginationCorridorStyleSpec.ColorToVec3(prevSpec.MonsterStyleTint));
        SetWhaleFloat(mat, ParamPrevFlowSpeed, ref _uPrevFlowSpeed, Math.Clamp(prevSpec.MonsterFlowSpeed, 0.05f, 4.0f));
        SetWhaleVec3(mat, ParamMorphCrestColor, ref _hasUMorphCrest, ref _uMorphCrest,
            ImaginationCorridorStyleSpec.ColorToVec3(nextSpec.WaveCrestColor));
        SetWhaleVec3(mat, ParamMorphGlowColor, ref _hasUMorphGlow, ref _uMorphGlow,
            ImaginationCorridorStyleSpec.ColorToVec3(nextSpec.WaveGlowColor));
        SetWhaleFloat(mat, ParamMorphMaxRadius, ref _uMorphMaxRadius, DefaultMorphMaxRadius);
        SetWhaleFloat(mat, ParamStyleWaveSdfMode, ref _uStyleWaveSdfMode, waveSdfMode);
        _morphParamsCleared = false;
    }

    private void ClearMorphShaderParamsOnce(ShaderMaterial mat)
    {
        if (_morphParamsCleared)
            return;

        SetWhaleFloat(mat, ParamMorphActive, ref _uMorphActive, 0.0f);
        SetWhaleFloat(mat, ParamMorphProgress, ref _uMorphProgress, 1.0f);
        SetWhaleFloat(mat, ParamPrevSkinHasTex, ref _uPrevSkinHasTex, 0.0f);
        SetWhaleFloat(mat, ParamStyleWaveSdfMode, ref _uStyleWaveSdfMode, 0.0f);
        _morphParamsCleared = true;
    }

    private void ResetWhaleUniformCache()
    {
        _uTimeSec = float.NaN;
        _uStarryIntensity = float.NaN;
        _uPaintSurge = float.NaN;
        _hasUStyleTint = false;
        _uFlowSpeed = float.NaN;
        _uStyleMotionMode = float.NaN;
        _uMorphActive = float.NaN;
        _uMorphProgress = float.NaN;
        _hasUMorphOrigin = false;
        _uMorphMaxRadius = float.NaN;
        _uPrevSkinTex = null;
        _uPrevSkinHasTex = float.NaN;
        _uPrevMotionMode = float.NaN;
        _hasUPrevStyleTint = false;
        _uPrevFlowSpeed = float.NaN;
        _hasUMorphCrest = false;
        _hasUMorphGlow = false;
        _uStyleWaveSdfMode = float.NaN;
        _uDeathDissolve = float.NaN;
        _uDeathFlash = float.NaN;
        _uDeathChroma = float.NaN;
        _uDeathPrism = float.NaN;
        _hasUDeathEdge = false;
        _morphParamsCleared = false;
    }

    private static void SetWhaleFloat(ShaderMaterial mat, StringName param, ref float cached, float value)
    {
        if (!float.IsNaN(cached) && MathF.Abs(cached - value) <= UniformEpsilon)
            return;

        cached = value;
        mat.SetShaderParameter(param, value);
    }

    private static void SetWhaleVec2(ShaderMaterial mat, StringName param, ref bool hasCached, ref Vector2 cached, Vector2 value)
    {
        if (hasCached && cached.DistanceSquaredTo(value) <= UniformEpsilon * UniformEpsilon)
            return;

        hasCached = true;
        cached = value;
        mat.SetShaderParameter(param, value);
    }

    private static void SetWhaleVec3(ShaderMaterial mat, StringName param, ref bool hasCached, ref Vector3 cached, Vector3 value)
    {
        if (hasCached && cached.DistanceSquaredTo(value) <= UniformEpsilon * UniformEpsilon)
            return;

        hasCached = true;
        cached = value;
        mat.SetShaderParameter(param, value);
    }

    private string BuildCachedGlitchTitle(
        string fromTitle,
        string toTitle,
        float t01,
        int seed,
        float scrambleEnd,
        float revealEnd)
    {
        float t = Math.Clamp(t01, 0f, 1f);
        if (t <= 0f)
            return fromTitle.Length > 0 ? fromTitle : toTitle;
        if (t >= revealEnd)
            return toTitle;

        int tick = seed * 37 + (int)MathF.Floor(t * 28.0f);
        int bucket;
        if (t < scrambleEnd)
        {
            string src = fromTitle.Length > 0 ? fromTitle : toTitle;
            float u = t / scrambleEnd;
            bucket = u < 0.45f
                ? Math.Max(1, (int)MathF.Ceiling((u / 0.45f) * src.Length))
                : src.Length + 1;
        }
        else
        {
            float revealU = (t - scrambleEnd) / (revealEnd - scrambleEnd);
            bucket = 1000 + Math.Clamp((int)MathF.Floor(revealU * (toTitle.Length + 0.5f)), 0, toTitle.Length);
        }

        if (_hasCachedGlitchTitle &&
            _cachedGlitchSeed == seed &&
            _cachedGlitchTick == tick &&
            _cachedGlitchBucket == bucket &&
            string.Equals(_cachedGlitchFrom, fromTitle, StringComparison.Ordinal) &&
            string.Equals(_cachedGlitchTo, toTitle, StringComparison.Ordinal))
        {
            return _cachedGlitchResult;
        }

        string built = NImaginationNameplateController.BuildDeterministicGlitchTitle(
            fromTitle,
            toTitle,
            t,
            seed,
            scrambleEnd,
            revealEnd);
        _hasCachedGlitchTitle = true;
        _cachedGlitchFrom = fromTitle;
        _cachedGlitchTo = toTitle;
        _cachedGlitchSeed = seed;
        _cachedGlitchTick = tick;
        _cachedGlitchBucket = bucket;
        _cachedGlitchResult = built;
        return built;
    }

    private void PreloadAllSkinTextures()
    {
        if (_lowPerfFlashback || ThingsPerfProfile.IsLowPerfEnabled)
            return;

        ImaginationCorridorStyleSpec[] allSpecs =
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

        for (int i = 0; i < allSpecs.Length; i++)
        {
            ImaginationCorridorStyleSpec spec = allSpecs[i];
            if (_skinTexCache.TryGetValue(spec.StyleId, out Texture2D? existing) &&
                (existing == null || GodotObject.IsInstanceValid(existing)))
            {
                continue;
            }

            _ = GetOrLoadSkinTexture(spec);
        }
    }

    private void RequestLiveLookaheadFromBeat(int currentBeatIndex)
    {
        if (_deterministicMode || NonInteractiveMode.IsActive || _sequence.Length == 0)
            return;

        if (_lowPerfFlashback)
        {
            _threadedSkinLowPerfKeepPaths.Clear();
            string? nextStyleA = currentBeatIndex + 1 < _sequence.Length ? _sequence[currentBeatIndex + 1] : null;
            string? nextStyleB = currentBeatIndex + 2 < _sequence.Length ? _sequence[currentBeatIndex + 2] : null;

            // Keep/request skin textures needed as prev_skin_tex on the upcoming 1–2 beats only.
            for (int offset = 0; offset <= 1; offset++)
            {
                int idx = currentBeatIndex + offset;
                if (idx >= _sequence.Length - 1)
                    break;
                ImaginationCorridorStyleSpec spec = GetStyleSpec(_sequence[idx]);
                if (!string.IsNullOrWhiteSpace(spec.SpineSkinTexPath))
                    _threadedSkinLowPerfKeepPaths.Add(spec.SpineSkinTexPath);
                RequestThreadedSkinPreload(spec);
            }

            if (currentBeatIndex > 0 && currentBeatIndex - 1 < _sequence.Length)
            {
                ImaginationCorridorStyleSpec curPrev = GetStyleSpec(_sequence[currentBeatIndex - 1]);
                if (!string.IsNullOrWhiteSpace(curPrev.SpineSkinTexPath))
                    _threadedSkinLowPerfKeepPaths.Add(curPrev.SpineSkinTexPath);
            }

            DrainLoadedThreadedSkinTextures(cacheCompleted: false);
            if (_bg != null && GodotObject.IsInstanceValid(_bg))
                _bg.SetLowPerfThreadedLookaheadStyles(nextStyleA, nextStyleB);
            return;
        }

        // Standard mode: stagger live lookahead (preload next 3 upcoming beats at beat 0, then advance rolling window).
        int maxIdx = Math.Min(_sequence.Length - 1, currentBeatIndex + 3);
        for (int i = currentBeatIndex; i <= maxIdx; i++)
        {
            ImaginationCorridorStyleSpec spec = GetStyleSpec(_sequence[i]);
            if (i < _sequence.Length - 1 && i <= currentBeatIndex + 2)
                RequestThreadedSkinPreload(spec);
            if (i > 0 && _bg != null && GodotObject.IsInstanceValid(_bg))
                _bg.RequestThreadedPrewarmStyle(spec);
        }
    }

    private void RequestThreadedSkinPreload(ImaginationCorridorStyleSpec spec)
    {
        string? path = spec.SpineSkinTexPath;
        if (string.IsNullOrWhiteSpace(path) || _threadedSkinRequests.Contains(path))
            return;

        if (_skinTexCache.TryGetValue(spec.StyleId, out Texture2D? cached) &&
            (cached == null || GodotObject.IsInstanceValid(cached)))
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
                _threadedSkinRequests.Add(path);
                _threadedSkinPathToStyleId[path] = spec.StyleId;
                return;
            }

            if (ResourceLoader.LoadThreadedRequest(path, "", useSubThreads: false, ResourceLoader.CacheMode.Reuse) == Error.Ok)
            {
                _threadedSkinRequests.Add(path);
                _threadedSkinPathToStyleId[path] = spec.StyleId;
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[NImaginationDeathController] Threaded skin preload failed for {path}: {ex.Message}");
        }
    }

    private Texture2D? TryConsumeLoadedThreadedSkin(string path, out bool isInProgress)
    {
        isInProgress = false;
        if (!_threadedSkinRequests.Contains(path))
            return null;

        try
        {
            ResourceLoader.ThreadLoadStatus status = ResourceLoader.LoadThreadedGetStatus(path);
            if (status == ResourceLoader.ThreadLoadStatus.Loaded)
            {
                _threadedSkinRequests.Remove(path);
                _threadedSkinPathToStyleId.Remove(path);
                if (ResourceLoader.LoadThreadedGet(path) is Texture2D tex && GodotObject.IsInstanceValid(tex))
                    return tex;
                return null;
            }

            if (status == ResourceLoader.ThreadLoadStatus.InProgress)
            {
                isInProgress = true;
                return null;
            }

            // Failed or InvalidResource: clear pending entry and fall back cleanly.
            _threadedSkinRequests.Remove(path);
            _threadedSkinPathToStyleId.Remove(path);
        }
        catch (Exception ex)
        {
            _threadedSkinRequests.Remove(path);
            _threadedSkinPathToStyleId.Remove(path);
            Log.Warn($"[NImaginationDeathController] Threaded skin collect failed for {path}: {ex.Message}");
        }

        return null;
    }

    private void DrainLoadedThreadedSkinTextures(bool cacheCompleted)
    {
        if (_threadedSkinRequests.Count == 0)
            return;

        List<string>? toRemove = null;
        foreach (string path in _threadedSkinRequests)
        {
            try
            {
                ResourceLoader.ThreadLoadStatus status = ResourceLoader.LoadThreadedGetStatus(path);
                if (status == ResourceLoader.ThreadLoadStatus.Loaded)
                {
                    if (_lowPerfFlashback && !cacheCompleted && _threadedSkinLowPerfKeepPaths.Contains(path))
                        continue;

                    (toRemove ??= new List<string>(4)).Add(path);
                    Resource? res = ResourceLoader.LoadThreadedGet(path);
                    if (cacheCompleted &&
                        res is Texture2D tex &&
                        GodotObject.IsInstanceValid(tex) &&
                        _threadedSkinPathToStyleId.TryGetValue(path, out string? styleId))
                    {
                        _skinTexCache[styleId] = tex;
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
                Log.Warn($"[NImaginationDeathController] Threaded skin drain skipped for {path}: {ex.Message}");
            }
        }

        if (toRemove != null)
        {
            for (int i = 0; i < toRemove.Count; i++)
            {
                _threadedSkinRequests.Remove(toRemove[i]);
                _threadedSkinPathToStyleId.Remove(toRemove[i]);
            }
        }
    }

    private Texture2D? GetOrLoadSkinTexture(ImaginationCorridorStyleSpec spec, bool allowBlocking = true)
    {
        if (_skinTexCache.TryGetValue(spec.StyleId, out Texture2D? cached) &&
            (cached == null || GodotObject.IsInstanceValid(cached)))
        {
            return cached;
        }

        string? path = spec.SpineSkinTexPath;
        if (string.IsNullOrWhiteSpace(path) || !ResourceLoader.Exists(path))
        {
            _skinTexCache[spec.StyleId] = null;
            return null;
        }

        Texture2D? threaded = TryConsumeLoadedThreadedSkin(path, out bool isInProgress);
        if (threaded != null)
        {
            _skinTexCache[spec.StyleId] = threaded;
            return threaded;
        }

        if (!allowBlocking)
        {
            if (isInProgress)
                return null;

            if (ResourceLoader.HasCached(path))
            {
                Texture2D? cachedRes = ResourceLoader.Load<Texture2D>(path, cacheMode: ResourceLoader.CacheMode.Reuse);
                if (cachedRes != null && GodotObject.IsInstanceValid(cachedRes))
                {
                    _skinTexCache[spec.StyleId] = cachedRes;
                    return cachedRes;
                }
            }

            // Non-essential _uPrevSkinTex in live mode: request async instead of stalling the lethal turn.
            RequestThreadedSkinPreload(spec);
            return null;
        }

        Texture2D? tex = isInProgress
            ? ResourceLoader.Load<Texture2D>(path, cacheMode: ResourceLoader.CacheMode.Ignore)
            : ResourceLoader.Load<Texture2D>(path, cacheMode: ResourceLoader.CacheMode.Reuse);
        if (tex != null && !GodotObject.IsInstanceValid(tex))
            tex = ResourceLoader.Load<Texture2D>(path, cacheMode: ResourceLoader.CacheMode.Ignore);
        if (tex != null && !GodotObject.IsInstanceValid(tex))
            tex = null;

        _skinTexCache[spec.StyleId] = tex;
        return tex;
    }

    private void EvictOtherLowPerfSkinTextures(string keepStyleA, string keepStyleB)
    {
        if (!_lowPerfFlashback || _skinTexCache.Count == 0)
            return;

        List<string>? toRemove = null;
        foreach (string key in _skinTexCache.Keys)
        {
            if (!string.Equals(key, keepStyleA, StringComparison.Ordinal) &&
                !string.Equals(key, keepStyleB, StringComparison.Ordinal))
            {
                toRemove ??= new List<string>(2);
                toRemove.Add(key);
            }
        }

        if (toRemove != null)
        {
            for (int i = 0; i < toRemove.Count; i++)
                _skinTexCache.Remove(toRemove[i]);
        }
    }

    private MegaSprite? ResolveSpineBody()
    {
        if (_creatureNode == null || !GodotObject.IsInstanceValid(_creatureNode))
            return null;

        MegaSprite? body = _creatureNode.Visuals?.SpineBody;
        if (body?.BoundObject == null || !GodotObject.IsInstanceValid(body.BoundObject))
            return null;

        return body;
    }

    private ShaderMaterial? ResolveWhaleMaterial()
    {
        if (_cachedMaterial != null && GodotObject.IsInstanceValid(_cachedMaterial))
        {
            if (!ReferenceEquals(_cachedMaterial, _cachedUniformMat))
            {
                _cachedUniformMat = _cachedMaterial;
                ResetWhaleUniformCache();
            }
            return _cachedMaterial;
        }

        MegaSprite? spineBody = ResolveSpineBody();
        if (spineBody == null)
            return null;

        _cachedMaterial = ResolveWhaleMaterialUncached(spineBody);
        if (_cachedMaterial != null && !ReferenceEquals(_cachedMaterial, _cachedUniformMat))
        {
            _cachedUniformMat = _cachedMaterial;
            ResetWhaleUniformCache();
        }
        return _cachedMaterial;
    }

    private static ShaderMaterial? ResolveWhaleMaterialUncached(MegaSprite spineBody)
    {
        if (spineBody.BoundObject is not GodotObject spineBound || !GodotObject.IsInstanceValid(spineBound))
            return null;

        if (spineBody.GetNormalMaterial() is ShaderMaterial normalMat &&
            GodotObject.IsInstanceValid(normalMat))
        {
            return normalMat;
        }

        if (spineBound is CanvasItem canvasItem &&
            canvasItem.Material is ShaderMaterial fallbackMat &&
            GodotObject.IsInstanceValid(fallbackMat))
        {
            return fallbackMat;
        }

        return null;
    }

    private Vector2 QueryChestOriginLocal(out bool hasValidBone)
    {
        MegaSprite? spineBody = ResolveSpineBody();
        if (spineBody?.BoundObject is Node2D spineNode &&
            GodotObject.IsInstanceValid(spineNode) &&
            spineNode.IsInsideTree())
        {
            Transform2D? chestGlobal = spineBody.GetGlobalBoneTransform("spine_chest");
            if (chestGlobal.HasValue)
            {
                Vector2 local = spineNode.GetGlobalTransform().AffineInverse() * chestGlobal.Value.Origin;
                if (float.IsFinite(local.X) && float.IsFinite(local.Y))
                {
                    hasValidBone = true;
                    return local;
                }
            }
        }

        hasValidBone = false;
        return DefaultChestLocalOrigin;
    }

    private Vector2 ComputeWhaleCenterGlobal(Vector2 chestLocal, bool hasValidBone)
    {
        if (_creatureNode == null || !GodotObject.IsInstanceValid(_creatureNode))
            return Vector2.Zero;

        if (hasValidBone)
        {
            MegaSprite? spineBody = ResolveSpineBody();
            if (spineBody?.BoundObject is Node2D spineNode &&
                GodotObject.IsInstanceValid(spineNode) &&
                spineNode.IsInsideTree())
            {
                Vector2 world = spineNode.GetGlobalTransform() * chestLocal;
                if (float.IsFinite(world.X) && float.IsFinite(world.Y))
                    return world;
            }
        }

        if (_creatureNode.Visuals?.Bounds is { } bounds &&
            GodotObject.IsInstanceValid(bounds) &&
            bounds.IsInsideTree())
        {
            Rect2 rect = bounds.GetGlobalRect();
            if (rect.Size.X > 10f && rect.Size.Y > 10f)
                return rect.Position + rect.Size * 0.5f;
        }

        return _creatureNode.GlobalPosition + DefaultWhaleCenterOffset;
    }

    private void SetStarryAuraStrength(float strength01, float? deterministicTime)
    {
        if (_creatureNode == null || !GodotObject.IsInstanceValid(_creatureNode))
            return;

        float clamped = Math.Clamp(strength01, 0f, 1f);
        bool inactive = clamped <= 0.005f;
        float effective = inactive ? 0f : clamped;

        if (MathF.Abs(effective - _lastStarryAuraStrength) < 0.002f &&
            (inactive || _lastStarryAuraDetTime == deterministicTime))
        {
            return;
        }

        _lastStarryAuraStrength = effective;
        _lastStarryAuraDetTime = deterministicTime;

        if (inactive)
        {
            if (!_starryAuraLookupDone)
            {
                _cachedStarryAura = _creatureNode.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName);
                _starryAuraLookupDone = true;
            }

            if (_cachedStarryAura != null && GodotObject.IsInstanceValid(_cachedStarryAura))
            {
                _cachedStarryAura.SetAuraActive(false, 0f);
                _cachedStarryAura.SetMorphReveal(0f);
            }

            return;
        }

        if (_cachedStarryAura == null || !GodotObject.IsInstanceValid(_cachedStarryAura))
        {
            _cachedStarryAura = NStarryBeastAuraProps.SyncOnCreature(
                _creatureNode,
                active: true,
                strength01: effective);
            _starryAuraLookupDone = true;
        }
        else
        {
            _cachedStarryAura.SetAuraActive(true, effective);
        }

        if (_cachedStarryAura != null && GodotObject.IsInstanceValid(_cachedStarryAura))
        {
            if (deterministicTime.HasValue)
                _cachedStarryAura.SetDeterministicTime(deterministicTime.Value);
            _cachedStarryAura.SetMorphReveal(effective);
        }
    }

    private void ApplyLethalPropReveal(float reveal01)
    {
        if (_lethalPropRevealSetter == null)
            return;

        float clamped = Math.Clamp(reveal01, 0f, 1f);
        if (MathF.Abs(clamped - _lastLethalPropReveal) < 0.002f)
            return;

        _lastLethalPropReveal = clamped;
        _lethalPropRevealSetter(clamped);
    }

    private static Action<float>? ResolveLethalNonStarryPropRevealSetter(NCreature creatureNode, string lethalStyleId)
    {
        switch (lethalStyleId)
        {
            case ImaginationCorridorStyleSpec.CollageStyleId:
            {
                NCollageBeastTheatreProps? prop = creatureNode.GetNodeOrNull<NCollageBeastTheatreProps>(NCollageBeastTheatreProps.NodeName);
                return prop != null && GodotObject.IsInstanceValid(prop)
                    ? r => { if (GodotObject.IsInstanceValid(prop)) prop.SetMorphReveal(r); }
                    : null;
            }
            case ImaginationCorridorStyleSpec.PicassoStyleId:
            {
                NPicassoBeastTheatreProps? prop = creatureNode.GetNodeOrNull<NPicassoBeastTheatreProps>(NPicassoBeastTheatreProps.NodeName);
                return prop != null && GodotObject.IsInstanceValid(prop)
                    ? r => { if (GodotObject.IsInstanceValid(prop)) prop.SetMorphReveal(r); }
                    : null;
            }
            case ImaginationCorridorStyleSpec.InkWashStyleId:
            {
                NInkWashBeastTheatreProps? prop = creatureNode.GetNodeOrNull<NInkWashBeastTheatreProps>(NInkWashBeastTheatreProps.NodeName);
                return prop != null && GodotObject.IsInstanceValid(prop)
                    ? r => { if (GodotObject.IsInstanceValid(prop)) prop.SetMorphReveal(r); }
                    : null;
            }
            case ImaginationCorridorStyleSpec.AeroStyleId:
            {
                NAeroBeastTheatreProps? prop = NAeroBeastTheatreProps.Find(creatureNode);
                return prop != null && GodotObject.IsInstanceValid(prop)
                    ? r => { if (GodotObject.IsInstanceValid(prop)) prop.SetMorphReveal(r); }
                    : null;
            }
            case ImaginationCorridorStyleSpec.MaximalistStyleId:
            {
                NMaximalistBeastTheatreProps? prop = NMaximalistBeastTheatreProps.Find(creatureNode);
                return prop != null && GodotObject.IsInstanceValid(prop)
                    ? r => { if (GodotObject.IsInstanceValid(prop)) prop.SetMorphReveal(r); }
                    : null;
            }
            case ImaginationCorridorStyleSpec.AsciiStyleId:
            {
                NAsciiBeastTheatreProps? prop = NAsciiBeastTheatreProps.FindOnNode(creatureNode);
                return prop != null && GodotObject.IsInstanceValid(prop)
                    ? r => { if (GodotObject.IsInstanceValid(prop)) prop.SetMorphReveal(r); }
                    : null;
            }
            case ImaginationCorridorStyleSpec.RealismStyleId:
            {
                NRealismBeastTheatreProps? prop = NRealismBeastTheatreProps.FindOnNode(creatureNode);
                return prop != null && GodotObject.IsInstanceValid(prop)
                    ? r => { if (GodotObject.IsInstanceValid(prop)) prop.SetMorphReveal(r); }
                    : null;
            }
            default:
                return null;
        }
    }

    private static void DisableAllNonStarryBeastTheatreProps(NCreature creatureNode)
    {
        NCollageBeastTheatreProps? collage =
            creatureNode.GetNodeOrNull<NCollageBeastTheatreProps>(NCollageBeastTheatreProps.NodeName);
        if (collage != null && GodotObject.IsInstanceValid(collage))
        {
            NCollageBeastTheatreProps.SyncOnCreature(creatureNode, active: false, strength01: 0f);
            collage.SetMorphReveal(0f);
        }

        NPicassoBeastTheatreProps? picasso =
            creatureNode.GetNodeOrNull<NPicassoBeastTheatreProps>(NPicassoBeastTheatreProps.NodeName);
        if (picasso != null && GodotObject.IsInstanceValid(picasso))
        {
            NPicassoBeastTheatreProps.SyncOnCreature(creatureNode, active: false, strength01: 0f);
            picasso.SetMorphReveal(0f);
        }

        NInkWashBeastTheatreProps? inkwash =
            creatureNode.GetNodeOrNull<NInkWashBeastTheatreProps>(NInkWashBeastTheatreProps.NodeName);
        if (inkwash != null && GodotObject.IsInstanceValid(inkwash))
        {
            NInkWashBeastTheatreProps.SyncOnCreature(creatureNode, active: false, strength01: 0f);
            inkwash.SetMorphReveal(0f);
        }

        NAeroBeastTheatreProps? aero = NAeroBeastTheatreProps.Find(creatureNode);
        if (aero != null && GodotObject.IsInstanceValid(aero))
        {
            NAeroBeastTheatreProps.SyncOnCreature(creatureNode, active: false, strength01: 0f);
            aero.SetMorphReveal(0f);
        }

        NMaximalistBeastTheatreProps? maximalist = NMaximalistBeastTheatreProps.Find(creatureNode);
        if (maximalist != null && GodotObject.IsInstanceValid(maximalist))
        {
            NMaximalistBeastTheatreProps.SyncOnCreature(creatureNode, active: false, strength01: 0f);
            maximalist.SetMorphReveal(0f);
        }

        NAsciiBeastTheatreProps? ascii = NAsciiBeastTheatreProps.FindOnNode(creatureNode);
        if (ascii != null && GodotObject.IsInstanceValid(ascii))
        {
            NAsciiBeastTheatreProps.SyncOnCreatureNode(creatureNode, active: false, weight: 0f);
            ascii.SetMorphReveal(0f);
        }

        NRealismBeastTheatreProps? realism = NRealismBeastTheatreProps.FindOnNode(creatureNode);
        if (realism != null && GodotObject.IsInstanceValid(realism))
        {
            NRealismBeastTheatreProps.SyncOnCreatureNode(creatureNode, active: false, weight: 0f);
            realism.SetMorphReveal(0f);
        }
    }

    private static NImaginationNameplateController? FindNameplateControllerDirect(NCreature creatureNode)
    {
        NCreatureStateDisplay? display = creatureNode.GetNodeOrNull<NCreatureStateDisplay>("%HealthBar");
        NImaginationNameplateController? direct = NImaginationNameplateController.Find(display);
        if (direct != null && GodotObject.IsInstanceValid(direct))
            return direct;

        return FindNameplateRecursive(creatureNode);
    }

    private static NImaginationNameplateController? FindNameplateRecursive(Node root)
    {
        int count = root.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            Node child = root.GetChild(i);
            if (!GodotObject.IsInstanceValid(child))
                continue;
            if (child is NImaginationNameplateController found)
                return found;
            NImaginationNameplateController? nested = FindNameplateRecursive(child);
            if (nested != null)
                return nested;
        }

        return null;
    }

    private void PlayDeathSfx(string eventPath, float volume)
    {
        if (_deterministicMode || NonInteractiveMode.IsActive)
        {
            return;
        }

        NAudioManager.Instance?.PlayOneShot(eventPath, volume);
    }

    private static void AppendReversedVisitedNonStarry(
        List<string> destination,
        HashSet<string> seen,
        IReadOnlyList<string>? visitedHistory)
    {
        if (visitedHistory == null || visitedHistory.Count == 0)
            return;

        for (int i = visitedHistory.Count - 1; i >= 0; i--)
        {
            string? id = TryNormalizeKnownFormId(visitedHistory[i]);
            if (id != null &&
                !string.Equals(id, ImaginationCorridorStyleSpec.StarryNightStyleId, StringComparison.Ordinal) &&
                seen.Add(id))
            {
                destination.Add(id);
            }
        }
    }

    private static string NormalizeFormId(string? formId) =>
        TryNormalizeKnownFormId(formId) ?? ImaginationCorridorStyleSpec.StarryNightStyleId;

    private static string? TryNormalizeKnownFormId(string? formId)
    {
        if (string.IsNullOrWhiteSpace(formId))
            return null;

        return formId.Trim().ToLowerInvariant() switch
        {
            ImaginationCorridorStyleSpec.StarryNightStyleId => ImaginationCorridorStyleSpec.StarryNightStyleId,
            ImaginationCorridorStyleSpec.CollageStyleId => ImaginationCorridorStyleSpec.CollageStyleId,
            ImaginationCorridorStyleSpec.PicassoStyleId => ImaginationCorridorStyleSpec.PicassoStyleId,
            ImaginationCorridorStyleSpec.InkWashStyleId => ImaginationCorridorStyleSpec.InkWashStyleId,
            ImaginationCorridorStyleSpec.AeroStyleId => ImaginationCorridorStyleSpec.AeroStyleId,
            ImaginationCorridorStyleSpec.MaximalistStyleId => ImaginationCorridorStyleSpec.MaximalistStyleId,
            ImaginationCorridorStyleSpec.AsciiStyleId => ImaginationCorridorStyleSpec.AsciiStyleId,
            ImaginationCorridorStyleSpec.RealismStyleId => ImaginationCorridorStyleSpec.RealismStyleId,
            _ => null,
        };
    }

    private static ImaginationCorridorStyleSpec GetStyleSpec(string styleId) => styleId switch
    {
        ImaginationCorridorStyleSpec.CollageStyleId => ImaginationCorridorStyleSpec.Collage,
        ImaginationCorridorStyleSpec.PicassoStyleId => ImaginationCorridorStyleSpec.Picasso,
        ImaginationCorridorStyleSpec.InkWashStyleId => ImaginationCorridorStyleSpec.InkWash,
        ImaginationCorridorStyleSpec.AeroStyleId => ImaginationCorridorStyleSpec.Aero,
        ImaginationCorridorStyleSpec.MaximalistStyleId => ImaginationCorridorStyleSpec.Maximalist,
        ImaginationCorridorStyleSpec.AsciiStyleId => ImaginationCorridorStyleSpec.Ascii,
        ImaginationCorridorStyleSpec.RealismStyleId => ImaginationCorridorStyleSpec.Realism,
        _ => ImaginationCorridorStyleSpec.StarryNight,
    };

    private static string GetBeatSfxPath(string styleId) => styleId switch
    {
        ImaginationCorridorStyleSpec.RealismStyleId => "event:/sfx/enemy/enemy_attacks/crossbow_ruby_raider/crossbow_ruby_raider_reload",
        ImaginationCorridorStyleSpec.AsciiStyleId => "event:/sfx/characters/defect/defect_plasma_channel",
        ImaginationCorridorStyleSpec.MaximalistStyleId => "event:/sfx/characters/regent/regent_guiding_star",
        ImaginationCorridorStyleSpec.AeroStyleId => "event:/sfx/characters/defect/defect_glass_channel",
        ImaginationCorridorStyleSpec.InkWashStyleId => "event:/sfx/enemy/enemy_attacks/vantom/vantom_inky_lance",
        ImaginationCorridorStyleSpec.PicassoStyleId => "event:/sfx/enemy/enemy_attacks/infested_prisms/infested_prisms_buff",
        ImaginationCorridorStyleSpec.CollageStyleId => "event:/sfx/enemy/enemy_attacks/kaiser_crab/kaiser_crab_left_attack_scissor",
        _ => "event:/sfx/enemy/enemy_attacks/obscura/obscura_summon",
    };

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        if (edge1 <= edge0 + 1e-6f)
            return x >= edge1 ? 1f : 0f;
        return SmoothStep01((x - edge0) / (edge1 - edge0));
    }

    private static float SmoothStep01(float x)
    {
        float c = Math.Clamp(x, 0f, 1f);
        return c * c * (3f - 2f * c);
    }

    private static float EaseOutQuad(float x)
    {
        float c = Math.Clamp(x, 0f, 1f);
        return 1f - (1f - c) * (1f - c);
    }
}
