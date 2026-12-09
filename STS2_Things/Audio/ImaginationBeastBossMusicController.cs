using System;
using System.Collections.Generic;
using System.Threading;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Audio;

/// <summary>
/// Eight-form sample-accurate, beat- &amp; melody-locked adaptive Boss BGM controller for Act 3 "Journey" Boss:
/// 《想象之兽》 (<c>ThingsImaginationBeastBossEncounter</c>).
///
/// Mirrors vanilla FMOD vertical-layering boss banks (Kaiser Crab / Waterfall Giant / The Insatiable):
///   - All 8 art-style tracks share the EXACT SAME loop duration (6,507,560 samples = 135.574s @ 48 kHz,
///     62 bars at ~110.34 BPM in F# minor), piecewise time-aligned via librubberband and LUFS-matched via ebur128.
///   - <c>starry_night</c> carries an unedited 9.033s Intro with hardware <c>loop_begin = 433580</c> (zero splice).
///   - During T1–T3 fixed Starry Night progressive painting (0% -&gt; 33% -&gt; 66% -&gt; 100%), smoothly opens a
///     12 dB/oct low-pass filter on the dedicated <see cref="BusName"/> bus (1150 -&gt; 2200 -&gt; 4800 -&gt; 20000 Hz).
///   - Whenever a form changes, launches the incoming art-style track at the EXACT same loop-relative beat
///     timestamp (with <c>AudioServer.GetTimeSinceLastMix()</c> compensation) using an equal-power sin/cos
///     crossfade synced to the radial brushstroke wave (~0.59s) or Realism's 6-blade shutter snap (0.24s).
///   - Only keeps &lt;= 2 QOA streams resident at any moment; incoming streams are released after fadeout.
///   - On death, plays <c>imagination_beast_defeat_stinger.wav</c> (7.500s) whose monumental final F# chord
///     lands exactly at <c>DissolveStartSec = 3.00f</c> (normal) or <c>1.909f</c> (fast mode via seek).
///
/// Pure presentation: never touches combat RNG, simulation state, or saves.
/// </summary>
public sealed partial class ImaginationBeastBossMusicController : Node
{
    public const string BusName = "ThingsImaginationBgm";
    public const string ProgressParameter = "imagination_beast_progress";
    private const string NodeName = "ThingsImaginationBeastBossMusicController";

    internal const string StarryNightThemePath = "res://music/imagination_beast/imagination_beast_boss_theme.wav";
    internal const string CollageLoopPath = "res://music/imagination_beast/imagination_beast_collage.wav";
    internal const string PicassoLoopPath = "res://music/imagination_beast/imagination_beast_picasso.wav";
    internal const string InkWashLoopPath = "res://music/imagination_beast/imagination_beast_inkwash.wav";
    internal const string AeroLoopPath = "res://music/imagination_beast/imagination_beast_aero.wav";
    internal const string MaximalistLoopPath = "res://music/imagination_beast/imagination_beast_maximalist.wav";
    internal const string AsciiLoopPath = "res://music/imagination_beast/imagination_beast_ascii.wav";
    internal const string RealismLoopPath = "res://music/imagination_beast/imagination_beast_realism.wav";
    internal const string DefeatStingerPath = "res://music/imagination_beast/imagination_beast_defeat_stinger.wav";

    // Exact QOA-slice-aligned anchors exported by tools/BossMusic/prepare_imagination_beast_music.py
    internal const int StarryNightIntroSamples = 433_580;
    internal const int LoopSamples = 6_507_560;
    internal const float StarryNightIntroSec = StarryNightIntroSamples / 48_000f; // 9.032917s
    internal const float LoopDurationSec = LoopSamples / 48_000f;               // 135.574167s
    internal const float BarDurationSec = LoopDurationSec / 62f;                // ~2.18668s

    // Death stinger hit timing aligned to NImaginationDeathController (4.40s normal / 2.80s fast)
    private const float StingerChordHitSec = 3.000f;
    private const float FastDurationScale = 2.80f / 4.40f;
    private const float FastModeSeekSec = StingerChordHitSec * (1f - FastDurationScale); // ~1.0909s
    private const float InstantModeSeekSec = 2.72f;
    private const float MaxCutoffHz = 20000f;
    private const float DefaultAuthoredVolumeDb = -4.5f;

    private static readonly Dictionary<string, string> FormTrackPaths = new(StringComparer.Ordinal)
    {
        [ImaginationCorridorStyleSpec.StarryNightStyleId] = StarryNightThemePath,
        [ImaginationCorridorStyleSpec.CollageStyleId] = CollageLoopPath,
        [ImaginationCorridorStyleSpec.PicassoStyleId] = PicassoLoopPath,
        [ImaginationCorridorStyleSpec.InkWashStyleId] = InkWashLoopPath,
        [ImaginationCorridorStyleSpec.AeroStyleId] = AeroLoopPath,
        [ImaginationCorridorStyleSpec.MaximalistStyleId] = MaximalistLoopPath,
        [ImaginationCorridorStyleSpec.AsciiStyleId] = AsciiLoopPath,
        [ImaginationCorridorStyleSpec.RealismStyleId] = RealismLoopPath,
    };

    private static ImaginationBeastBossMusicController? _instance;
    private static int _sessionGeneration;
    private static bool _active;
    private static bool _playingDefeatStinger;
    private static bool _fadingOut;
    private static float _authoredVolumeDb = DefaultAuthoredVolumeDb;
    private static string _currentFormId = ImaginationCorridorStyleSpec.StarryNightStyleId;
    private static int _currentPaintStage;

    private readonly HashSet<string> _threadedRequestedPaths = new(StringComparer.Ordinal);

    private AudioStreamPlayer? _deckA;
    private AudioStreamPlayer? _deckB;
    private AudioStreamPlayer? _stingerDeck;
    private AudioEffectLowPassFilter? _busFilter;
    private int _busIdx = -1;
    private int _filterIdx = -1;
    private bool _filterEnabled;

    // 0 = DeckA foreground, 1 = DeckB foreground
    private int _foregroundDeck;
    private bool _xfadeActive;
    private float _xfadeElapsed;
    private float _xfadeDuration;

    // T1–T3 progressive Starry Night painting filter bloom
    private float _curPaintGain = 1f;
    private float _targetPaintGain = 1f;
    private float _curCutoffHz = MaxCutoffHz;
    private float _targetCutoffHz = MaxCutoffHz;
    private float _paintLerpSpeed = 2.4f;

    // Non-victory master fadeout
    private float _masterFadeGain = 1f;
    private float _masterFadeSpeed;
    private bool _masterFadingOut;

    // Death flashback stinger envelope (subtly ducks during Act II rapid SFX chimes, blooms to 1.0 before chord hit!)
    private bool _stingerActive;
    private float _stingerFadeElapsed;
    private float _stingerFadeDuration;
    private float _stingerBgGain = 1f;
    private float _stingerWallElapsed;
    private float _stingerFlashbackEndSec;
    private float _stingerDuckGain = 1f;

    // Pending non-blocking threaded form transition (latest wins; polled in _Process without blocking frame 0)
    private string? _pendingFormId;
    private string? _pendingFormPath;
    private float _pendingXfadeDurationSec;
    private bool _pendingIsSessionStart;
    private bool _pendingSkipStarryIntro;
    private bool _defeatStingerPrewarmed;

    // Cached resolved base linear volume (refreshed on transitions, RefreshVolume, or at ~2 Hz in _Process).
    private const ulong VolumeRefreshIntervalMsec = 500;
    private float _cachedBaseLinear = 1f;
    private float _cachedAuthoredDb = float.NaN;
    private ulong _lastVolumeResolveMsec;
    private bool _hasCachedBaseLinear;

    public static bool IsActive => _active;
    public static bool IsPlayingDefeatStinger => _active && _playingDefeatStinger;
    public static bool IsFadingOut => _active && _fadingOut;
    public static string CurrentFormId => _currentFormId;
    public static int CurrentPaintStage => _currentPaintStage;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        EnsureBusAndPlayers();
        SetProcess(false);
    }

    public override void _ExitTree()
    {
        ReleaseAllStreams();
        ResetBusVolume();
        if (ReferenceEquals(_instance, this))
            _instance = null;
        _active = false;
        _playingDefeatStinger = false;
        _fadingOut = false;
    }

    internal static string ResolveTrackPath(string? formId)
    {
        if (!string.IsNullOrWhiteSpace(formId) && FormTrackPaths.TryGetValue(formId, out string? path))
            return path;
        return StarryNightThemePath;
    }

    internal static string NormalizeFormId(string? formId)
    {
        if (!string.IsNullOrWhiteSpace(formId) && FormTrackPaths.ContainsKey(formId))
            return formId;
        return ImaginationCorridorStyleSpec.StarryNightStyleId;
    }

    /// <summary>
    /// Starts the 8-form adaptive Imagination Beast Boss suite for the active combat.
    /// When <paramref name="resumeLiveState"/> is true (player toggled Custom BGM ON mid-fight),
    /// resumes straight on the boss's current form &amp; paint stage (skipping the 9s intro on Starry Night).
    /// </summary>
    internal static void StartForCombat(float authoredVolumeDb = DefaultAuthoredVolumeDb, bool resumeLiveState = false)
    {
        if (NonInteractiveMode.IsActive || !ModMusicPolicy.Enabled)
            return;

        int gen = Interlocked.Increment(ref _sessionGeneration);
        _authoredVolumeDb = authoredVolumeDb;
        _active = true;
        _playingDefeatStinger = false;
        _fadingOut = false;

        (string liveForm, int liveStage) = ResolveLiveStateFromCombat();
        string startForm = liveForm;
        int startStage = string.Equals(startForm, ImaginationCorridorStyleSpec.StarryNightStyleId, StringComparison.Ordinal)
            ? liveStage
            : ThingsFlowingScribblesPower.MaxPaintStage;
        bool skipIntro = resumeLiveState && string.Equals(startForm, ImaginationCorridorStyleSpec.StarryNightStyleId, StringComparison.Ordinal);

        _currentFormId = startForm;
        _currentPaintStage = startStage;

        DispatchOnMainThread(() =>
        {
            if (gen != Volatile.Read(ref _sessionGeneration) || !_active || !ModMusicPolicy.Enabled)
                return;
            if (!CombatManager.Instance.IsInProgress)
            {
                StopImmediate();
                return;
            }

            ImaginationBeastBossMusicController? ctrl = EnsureInstance();
            if (ctrl == null)
            {
                _active = false;
                return;
            }

            ctrl.BeginSession(startForm, startStage, skipIntro);
        });
    }

    /// <summary>
    /// Handles numeric progress parameters mapped to the 8 forms (0..7) or death stinger (8 / 10).
    /// </summary>
    public static void ApplyProgressParameter(float value)
    {
        if (value >= 7.5f)
        {
            TriggerDeathFinale(fastMode: false, instantMode: false);
            return;
        }

        string formId = (int)MathF.Round(Math.Clamp(value, 0f, 7f)) switch
        {
            1 => ImaginationCorridorStyleSpec.CollageStyleId,
            2 => ImaginationCorridorStyleSpec.PicassoStyleId,
            3 => ImaginationCorridorStyleSpec.InkWashStyleId,
            4 => ImaginationCorridorStyleSpec.AeroStyleId,
            5 => ImaginationCorridorStyleSpec.MaximalistStyleId,
            6 => ImaginationCorridorStyleSpec.AsciiStyleId,
            7 => ImaginationCorridorStyleSpec.RealismStyleId,
            _ => ImaginationCorridorStyleSpec.StarryNightStyleId,
        };
        NotifyFormChanged(formId, 1.35f);
    }

    /// <summary>
    /// Updates T1–T3 progressive Starry Night painting filter bloom (0% -&gt; 33% -&gt; 66% -&gt; 100%).
    /// </summary>
    internal static void NotifyPaintStage(int stage, bool instant, float fadeSeconds)
    {
        int clamped = Math.Clamp(stage, 0, ThingsFlowingScribblesPower.MaxPaintStage);
        _currentPaintStage = clamped;
        if (NonInteractiveMode.IsActive || !ModMusicPolicy.Enabled || !_active)
            return;

        int gen = Volatile.Read(ref _sessionGeneration);
        DispatchOnMainThread(() =>
        {
            if (gen != Volatile.Read(ref _sessionGeneration) || !_active || _instance == null || !IsInstanceValid(_instance))
                return;
            _instance.SetPaintFilterTarget(clamped, instant, fadeSeconds);
        });
    }

    /// <summary>
    /// Hints the controller to start background-loading the upcoming form's QOA stream right before
    /// async exit/affliction handoff awaits complete.
    /// </summary>
    internal static void PreloadForm(string? targetFormId)
    {
        if (NonInteractiveMode.IsActive || !ModMusicPolicy.Enabled || !_active)
            return;

        string path = ResolveTrackPath(targetFormId);
        int gen = Volatile.Read(ref _sessionGeneration);
        DispatchOnMainThread(() =>
        {
            if (gen != Volatile.Read(ref _sessionGeneration) || !_active || _instance == null || !IsInstanceValid(_instance))
                return;
            _instance.RequestThreadedPreload(path);
        });
    }

    /// <summary>
    /// One-shot non-blocking hint to background-load the defeat stinger once boss HP drops below ~35%.
    /// </summary>
    internal static void PreloadDefeatStinger()
    {
        if (NonInteractiveMode.IsActive || !ModMusicPolicy.Enabled || !_active)
            return;

        int gen = Volatile.Read(ref _sessionGeneration);
        DispatchOnMainThread(() =>
        {
            if (gen != Volatile.Read(ref _sessionGeneration) || !_active || _instance == null || !IsInstanceValid(_instance))
                return;
            _instance.RequestDefeatStingerPrewarm();
        });
    }

    /// <summary>
    /// Seamless same-beat vertical style morph triggered on the exact frame the radial style-wave
    /// (or Realism's 6-blade optical shutter wave) starts radiating outward.
    /// </summary>
    internal static void NotifyFormChanged(string? targetFormId, float waveDurationSeconds = 1.35f)
    {
        string normalized = NormalizeFormId(targetFormId);
        _currentFormId = normalized;
        _currentPaintStage = ThingsFlowingScribblesPower.MaxPaintStage;

        if (NonInteractiveMode.IsActive || !ModMusicPolicy.Enabled || !_active)
            return;

        bool isRealism = string.Equals(normalized, ImaginationCorridorStyleSpec.RealismStyleId, StringComparison.Ordinal);
        float xfadeSec = waveDurationSeconds <= 0.05f
            ? 0.04f
            : (isRealism
                ? 0.24f // Sharp optical shutter disenchantment snap synced with NRealismShutterLockVfx (0.28s)
                : Math.Clamp(waveDurationSeconds * 0.44f, 0.12f, 0.72f)); // ~0.594s at default 1.35s wave

        int gen = Volatile.Read(ref _sessionGeneration);
        DispatchOnMainThread(() =>
        {
            if (gen != Volatile.Read(ref _sessionGeneration) || !_active || _instance == null || !IsInstanceValid(_instance))
                return;
            _instance.MorphToFormAtSameBeat(normalized, xfadeSec);
        });
    }

    /// <summary>
    /// Launches the 7.50s Starry Night defeat finale stinger whose monumental final F# chord aligns
    /// with NImaginationDeathController.DissolveStartSec (3.00s normal / 1.909s fast / instant hit).
    /// </summary>
    internal static void TriggerDeathFinale(bool fastMode, bool instantMode)
    {
        if (NonInteractiveMode.IsActive || !ModMusicPolicy.Enabled || !_active || _playingDefeatStinger)
            return;

        int gen = Volatile.Read(ref _sessionGeneration);
        DispatchOnMainThread(() =>
        {
            if (gen != Volatile.Read(ref _sessionGeneration) || !_active || _instance == null || !IsInstanceValid(_instance))
                return;
            _instance.StartDeathStinger(fastMode, instantMode);
        });
    }

    internal static void FadeOutAndStop(float durationSeconds = 1.5f)
    {
        if (!_active || _playingDefeatStinger)
            return;

        int gen = Volatile.Read(ref _sessionGeneration);
        _fadingOut = true;
        DispatchOnMainThread(() =>
        {
            if (gen != Volatile.Read(ref _sessionGeneration))
                return;
            if (_instance == null || !IsInstanceValid(_instance))
            {
                _active = false;
                _fadingOut = false;
                return;
            }

            if (durationSeconds <= 0.02f)
            {
                StopImmediate();
                return;
            }

            _instance.ClearPendingFormTransition();
            _instance._masterFadingOut = true;
            _instance._masterFadeSpeed = 1f / durationSeconds;
            _instance.SetProcess(true);
        });
    }

    internal static void StopImmediate()
    {
        int gen = Interlocked.Increment(ref _sessionGeneration);
        _active = false;
        _playingDefeatStinger = false;
        _fadingOut = false;
        _currentFormId = ImaginationCorridorStyleSpec.StarryNightStyleId;
        _currentPaintStage = 0;

        if (NonInteractiveMode.IsActive)
            return;

        DispatchOnMainThread(() =>
        {
            if (gen != Volatile.Read(ref _sessionGeneration))
                return;
            _instance?.ShutdownInternal();
        });
    }

    internal static void RefreshVolume()
    {
        if (NonInteractiveMode.IsActive || !_active)
            return;

        DispatchOnMainThread(() =>
        {
            if (_active && _instance != null && IsInstanceValid(_instance))
                _instance.UpdateAllDeckVolumes(forceRefreshBaseVolume: true);
        });
    }

    internal static (string FormId, int PaintStage) ResolveLiveStateFromCombat()
    {
        CombatState? state = CombatManager.Instance.DebugOnlyGetState();
        if (state == null)
            return (ImaginationCorridorStyleSpec.StarryNightStyleId, 0);

        foreach (Creature enemy in state.Enemies)
        {
            if (enemy.Monster is ThingsImaginationBeast boss && enemy.IsAlive)
            {
                ThingsFlowingScribblesPower? scribbles = enemy.GetPower<ThingsFlowingScribblesPower>();
                string fid = NormalizeFormId(scribbles?.ActiveFormId ?? boss.ActiveFormId);
                int stage = scribbles?.PaintStage ?? (string.Equals(fid, ImaginationCorridorStyleSpec.StarryNightStyleId, StringComparison.Ordinal) ? 0 : ThingsFlowingScribblesPower.MaxPaintStage);
                return (fid, Math.Clamp(stage, 0, ThingsFlowingScribblesPower.MaxPaintStage));
            }
        }

        return (ImaginationCorridorStyleSpec.StarryNightStyleId, 0);
    }

    private static void DispatchOnMainThread(Action action)
    {
        try
        {
            if (NGame.IsMainThread())
            {
                action();
                return;
            }

            Callable.From(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Log.Warn($"[ImaginationBeastBossMusicController] Deferred action error: {ex.Message}");
                }
            }).CallDeferred();
        }
        catch (Exception ex)
        {
            Log.Warn($"[ImaginationBeastBossMusicController] Dispatch error: {ex.Message}");
        }
    }

    private static ImaginationBeastBossMusicController? EnsureInstance()
    {
        if (_instance != null && IsInstanceValid(_instance) && _instance.IsInsideTree())
        {
            _instance.EnsureBusAndPlayers();
            return _instance;
        }

        if (Engine.GetMainLoop() is not SceneTree { Root: { } root } || !IsInstanceValid(root))
            return null;

        var existing = root.GetNodeOrNull<ImaginationBeastBossMusicController>(NodeName);
        if (existing != null && IsInstanceValid(existing))
        {
            _instance = existing;
            existing.EnsureBusAndPlayers();
            return existing;
        }

        var created = new ImaginationBeastBossMusicController { Name = NodeName };
        root.AddChild(created);
        _instance = created;
        created.EnsureBusAndPlayers();
        return created;
    }

    private void EnsureBusAndPlayers()
    {
        if (_busFilter == null || _busIdx < 0 || _filterIdx < 0 || _busIdx >= AudioServer.BusCount)
        {
            int idx = AudioServer.GetBusIndex(BusName);
            if (idx < 0)
            {
                idx = AudioServer.BusCount;
                AudioServer.AddBus(idx);
                AudioServer.SetBusName(idx, BusName);
                AudioServer.SetBusSend(idx, "Master");
                AudioServer.SetBusVolumeDb(idx, 0f);
            }

            AudioEffectLowPassFilter? found = null;
            int foundEffectIdx = -1;
            for (int i = 0; i < AudioServer.GetBusEffectCount(idx); i++)
            {
                if (AudioServer.GetBusEffect(idx, i) is AudioEffectLowPassFilter existing)
                {
                    found = existing;
                    foundEffectIdx = i;
                    break;
                }
            }

            if (found == null)
            {
                found = new AudioEffectLowPassFilter
                {
                    CutoffHz = MaxCutoffHz,
                    Resonance = 0.36f,
                    Db = AudioEffectFilter.FilterDB.Filter12Db,
                };
                foundEffectIdx = AudioServer.GetBusEffectCount(idx);
                AudioServer.AddBusEffect(idx, found, foundEffectIdx);
                AudioServer.SetBusEffectEnabled(idx, foundEffectIdx, false);
            }

            _busIdx = idx;
            _filterIdx = foundEffectIdx;
            _busFilter = found;
            _filterEnabled = AudioServer.IsBusEffectEnabled(idx, foundEffectIdx);
            _hasCachedBaseLinear = false;
        }

        if (_deckA == null || !IsInstanceValid(_deckA))
            _deckA = CreateDeck("ImaginationDeckA", isStinger: false);
        if (_deckB == null || !IsInstanceValid(_deckB))
            _deckB = CreateDeck("ImaginationDeckB", isStinger: false);
        if (_stingerDeck == null || !IsInstanceValid(_stingerDeck))
            _stingerDeck = CreateDeck("ImaginationStingerDeck", isStinger: true);
    }

    private AudioStreamPlayer CreateDeck(string name, bool isStinger)
    {
        var player = new AudioStreamPlayer
        {
            Name = name,
            Bus = BusName,
            VolumeLinear = 0f,
            ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(player);

        if (isStinger)
        {
            player.Finished += OnStingerFinished;
        }
        else
        {
            player.Finished += () => OnLoopDeckFinished(player);
        }

        return player;
    }

    private void OnLoopDeckFinished(AudioStreamPlayer player)
    {
        if (!_active || _masterFadingOut || _stingerActive || !IsInstanceValid(player))
            return;

        if (!ReferenceEquals(player, GetForegroundDeck()) || player.Stream == null)
            return;

        // Safety fallback if a stream lacked baked LoopMode=Forward flags.
        float seek = string.Equals(_currentFormId, ImaginationCorridorStyleSpec.StarryNightStyleId, StringComparison.Ordinal)
            ? StarryNightIntroSec
            : 0f;
        player.Play(seek);
    }

    private void OnStingerFinished()
    {
        if (!_stingerActive)
            return;
        ShutdownInternal();
    }

    private void BeginSession(string startFormId, int startPaintStage, bool skipStarryIntro)
    {
        ResetBusVolume();
        StopDeck(_deckA);
        StopDeck(_deckB);
        StopDeck(_stingerDeck);

        _foregroundDeck = 0;
        _xfadeActive = false;
        _xfadeElapsed = 0f;
        _xfadeDuration = 0f;
        _masterFadeGain = 1f;
        _masterFadingOut = false;
        _stingerActive = false;
        _playingDefeatStinger = false;
        _fadingOut = false;
        _stingerBgGain = 1f;
        _stingerDuckGain = 1f;
        _defeatStingerPrewarmed = false;
        ClearPendingFormTransition();

        _activeFormOnDeck = startFormId;
        SetPaintFilterTarget(startPaintStage, instant: true, fadeSeconds: 0f);

        TryAcquireFormStreamNonBlocking(startFormId, out string path, out AudioStream? stream, out bool isInProgress);
        if (stream != null)
        {
            StartOpeningDeck(startFormId, stream, skipStarryIntro);
            SetProcess(false);
            return;
        }

        if (isInProgress)
        {
            _pendingFormId = startFormId;
            _pendingFormPath = path;
            _pendingXfadeDurationSec = 0f;
            _pendingIsSessionStart = true;
            _pendingSkipStarryIntro = skipStarryIntro;
            SetProcess(true);
            return;
        }

        Log.Warn($"[ImaginationBeastBossMusicController] Failed to load opening stream for form '{startFormId}'.");
        _active = false;
        SetProcess(false);
    }

    private void StartOpeningDeck(string formId, AudioStream stream, bool skipStarryIntro)
    {
        _foregroundDeck = 0;
        _activeFormOnDeck = formId;
        AudioStreamPlayer fg = _deckA!;
        fg.Stream = stream;
        fg.StreamPaused = false;
        float startPos = (skipStarryIntro && string.Equals(formId, ImaginationCorridorStyleSpec.StarryNightStyleId, StringComparison.Ordinal))
            ? StarryNightIntroSec
            : 0f;
        fg.Play(startPos);
        UpdateAllDeckVolumes(forceRefreshBaseVolume: true);
    }

    private string _activeFormOnDeck = ImaginationCorridorStyleSpec.StarryNightStyleId;

    private void SetPaintFilterTarget(int stage, bool instant, float fadeSeconds)
    {
        (float cutoff, float gain) = stage switch
        {
            0 => (1150f, 0.86f), // Unpainted Daylight corridor: warm, clear horn solo, room awaiting brushstrokes
            1 => (2200f, 0.91f), // T1 33% Dusk: strings start opening up
            2 => (4800f, 0.96f), // T2 66% Starry Night: bright swirling eddies awaken
            _ => (MaxCutoffHz, 1.00f), // T3 100% Full Maelstrom & all FormCycle forms: LPF bypassed
        };

        _targetCutoffHz = cutoff;
        _targetPaintGain = gain;

        if (instant || fadeSeconds <= 0.02f)
        {
            _curCutoffHz = cutoff;
            _curPaintGain = gain;
            UpdateBusFilter(force: true);
            UpdateAllDeckVolumes(forceRefreshBaseVolume: true);
            return;
        }

        _paintLerpSpeed = Math.Clamp(3.6f / fadeSeconds, 0.8f, 10.0f);
        SetProcess(true);
    }

    private void MorphToFormAtSameBeat(string targetFormId, float xfadeDurationSec)
    {
        if (_masterFadingOut || _stingerActive)
        {
            ClearPendingFormTransition();
            return;
        }

        // Entering any cycled art style guarantees full 100% unfiltered clarity.
        SetPaintFilterTarget(ThingsFlowingScribblesPower.MaxPaintStage, instant: false, fadeSeconds: 0.45f);

        // Prewarm the small 290 KiB defeat stinger once Realism enters (one-shot guarded).
        if (string.Equals(targetFormId, ImaginationCorridorStyleSpec.RealismStyleId, StringComparison.Ordinal))
            RequestDefeatStingerPrewarm();

        AudioStreamPlayer? currentFg = GetForegroundDeck();
        bool alreadyResidentTarget = string.Equals(targetFormId, _activeFormOnDeck, StringComparison.Ordinal) &&
                                     currentFg != null && IsInstanceValid(currentFg) && currentFg.Stream != null;
        if (alreadyResidentTarget)
        {
            ClearPendingFormTransition();
            return;
        }

        if (_pendingFormPath != null && string.Equals(_pendingFormId, targetFormId, StringComparison.Ordinal))
        {
            _pendingXfadeDurationSec = xfadeDurationSec;
            _pendingIsSessionStart = false;
            _pendingSkipStarryIntro = false;
            SetProcess(true);
            return;
        }

        TryAcquireFormStreamNonBlocking(targetFormId, out string path, out AudioStream? nextStream, out bool isInProgress);
        if (nextStream != null)
        {
            ClearPendingFormTransition();
            ApplyCrossfadeToForm(targetFormId, nextStream, xfadeDurationSec);
            return;
        }

        if (isInProgress)
        {
            // Latest-wins non-blocking transition: poll in _Process until Loaded, then crossfade at live beat phase.
            _pendingFormId = targetFormId;
            _pendingFormPath = path;
            _pendingXfadeDurationSec = xfadeDurationSec;
            _pendingIsSessionStart = false;
            _pendingSkipStarryIntro = false;
            SetProcess(true);
            return;
        }

        ClearPendingFormTransition();
        Log.Warn($"[ImaginationBeastBossMusicController] Missing stream for form '{targetFormId}'; keeping '{_activeFormOnDeck}'.");
    }

    private void ApplyCrossfadeToForm(string targetFormId, AudioStream nextStream, float xfadeDurationSec)
    {
        AudioStreamPlayer prevDeck = GetForegroundDeck()!;
        float loopPosSec = ReadCurrentLoopPhaseSec(prevDeck, _activeFormOnDeck);
        bool targetIsStarry = string.Equals(targetFormId, ImaginationCorridorStyleSpec.StarryNightStyleId, StringComparison.Ordinal);
        float targetSeekSec = targetIsStarry ? StarryNightIntroSec + loopPosSec : loopPosSec;

        // Guard against rare float boundary equal to stream end
        float maxSeek = targetIsStarry ? (StarryNightIntroSec + LoopDurationSec - 0.005f) : (LoopDurationSec - 0.005f);
        targetSeekSec = Math.Clamp(targetSeekSec, 0f, maxSeek);

        int nextIdx = 1 - _foregroundDeck;
        AudioStreamPlayer nextDeck = nextIdx == 0 ? _deckA! : _deckB!;

        nextDeck.Stop();
        nextDeck.Stream = nextStream;
        nextDeck.StreamPaused = false;
        nextDeck.VolumeLinear = 0f;
        nextDeck.Play(targetSeekSec);

        _foregroundDeck = nextIdx;
        _activeFormOnDeck = targetFormId;

        if (xfadeDurationSec <= 0.02f || !prevDeck.Playing)
        {
            StopDeck(prevDeck);
            _xfadeActive = false;
            _xfadeElapsed = 0f;
            _xfadeDuration = 0f;
        }
        else
        {
            _xfadeActive = true;
            _xfadeElapsed = 0f;
            _xfadeDuration = xfadeDurationSec;
        }

        UpdateAllDeckVolumes(forceRefreshBaseVolume: true);
        SetProcess(true);
    }

    private static float ReadCurrentLoopPhaseSec(AudioStreamPlayer fg, string deckFormId)
    {
        if (!IsInstanceValid(fg) || !fg.Playing || fg.StreamPaused)
            return 0f;

        // AudioServer.GetTimeSinceLastMix() aligns both players onto the identical hardware mix block.
        float rawPos = MathF.Max(0f, fg.GetPlaybackPosition() + (float)AudioServer.GetTimeSinceLastMix());
        if (string.Equals(deckFormId, ImaginationCorridorStyleSpec.StarryNightStyleId, StringComparison.Ordinal))
        {
            if (rawPos >= StarryNightIntroSec)
                return WrapLoopSec(rawPos - StarryNightIntroSec);
            // Edge case: forced form switch during opening 9s intro -> stay beat-aligned within Bar 1.
            return WrapLoopSec(rawPos % BarDurationSec);
        }

        return WrapLoopSec(rawPos);
    }

    private static float WrapLoopSec(float sec)
    {
        float m = sec % LoopDurationSec;
        return m < 0f ? m + LoopDurationSec : m;
    }

    private void StartDeathStinger(bool fastMode, bool instantMode)
    {
        ClearPendingFormTransition();
        SetPaintFilterTarget(ThingsFlowingScribblesPower.MaxPaintStage, instant: true, fadeSeconds: 0f);
        ResetBusVolume();

        AudioStream? stingerStream = ConsumeThreadedOrLoad(DefeatStingerPath, loop: false);
        if (stingerStream == null)
        {
            FadeOutAndStop(1.5f);
            return;
        }

        _playingDefeatStinger = true;
        _stingerActive = true;
        _stingerFadeElapsed = 0f;
        _stingerFadeDuration = instantMode ? 0.12f : (fastMode ? 0.28f : 0.42f);
        _stingerBgGain = 1f;
        _stingerWallElapsed = 0f;
        _stingerFlashbackEndSec = instantMode ? 0f : (fastMode ? 2.52f * FastDurationScale : 2.52f);
        _stingerDuckGain = instantMode ? 1.0f : 0.70f; // Gentle -3.1 dB bed so Act II's 12 flashback SFX stay crisp!

        float seekSec = instantMode ? InstantModeSeekSec : (fastMode ? FastModeSeekSec : 0f);
        AudioStreamPlayer sd = _stingerDeck!;
        sd.Stop();
        sd.Stream = stingerStream;
        sd.StreamPaused = false;
        sd.VolumeLinear = 0f;
        sd.Play(seekSec);

        UpdateAllDeckVolumes(forceRefreshBaseVolume: true);
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        if (!_active)
        {
            SetProcess(false);
            return;
        }

        float dt = MathF.Min(0.1f, MathF.Max(0f, (float)delta));
        bool needsMoreFrames = false;

        // 0. Non-blocking poll for pending background-loaded 5 MiB QOA form stream
        if (_pendingFormPath != null)
        {
            if (_masterFadingOut || _stingerActive)
            {
                ClearPendingFormTransition();
            }
            else
            {
                PollPendingFormTransition(ref needsMoreFrames);
                if (!_active)
                {
                    SetProcess(false);
                    return;
                }
            }
        }

        // 1. Equal-power A/B vertical style crossfade
        if (_xfadeActive)
        {
            _xfadeElapsed += dt;
            if (_xfadeElapsed >= _xfadeDuration)
            {
                _xfadeActive = false;
                _xfadeElapsed = _xfadeDuration;
                // Release outgoing form stream immediately so <= 2 QOA streams stay resident in RAM!
                StopDeck(GetBackgroundDeck());
            }
            else
            {
                needsMoreFrames = true;
            }
        }

        // 2. Progressive T1–T3 Starry Night painting LPF & gain bloom
        float pLerp = 1f - MathF.Exp(-_paintLerpSpeed * dt);
        _curPaintGain += (_targetPaintGain - _curPaintGain) * pLerp;
        _curCutoffHz = InterpCutoffLog(_curCutoffHz, _targetCutoffHz, pLerp);
        if (MathF.Abs(_curPaintGain - _targetPaintGain) <= 0.001f &&
            MathF.Abs(_curCutoffHz - _targetCutoffHz) <= 2f)
        {
            _curPaintGain = _targetPaintGain;
            _curCutoffHz = _targetCutoffHz;
        }
        else
        {
            needsMoreFrames = true;
        }

        // 3. Death flashback stinger entry + Act III bloom to full impact before DissolveStartSec
        if (_stingerActive)
        {
            _stingerWallElapsed += dt;
            if (_stingerFadeElapsed < _stingerFadeDuration)
            {
                _stingerFadeElapsed += dt;
                float u = Math.Clamp(_stingerFadeElapsed / _stingerFadeDuration, 0f, 1f);
                _stingerBgGain = MathF.Cos(u * 0.5f * MathF.PI);
                if (u >= 1f)
                {
                    _stingerBgGain = 0f;
                    StopDeck(_deckA);
                    StopDeck(_deckB);
                    _xfadeActive = false;
                }
                else
                {
                    needsMoreFrames = true;
                }
            }

            if (_stingerFlashbackEndSec > 0f && _stingerDuckGain < 0.999f)
            {
                float bloomStart = _stingerFlashbackEndSec * 0.85f;
                float targetDuck = _stingerWallElapsed >= bloomStart ? 1.0f : 0.70f;
                _stingerDuckGain += (targetDuck - _stingerDuckGain) * (1f - MathF.Exp(-6.5f * dt));
                if (targetDuck >= 0.999f && MathF.Abs(1.0f - _stingerDuckGain) <= 0.002f)
                    _stingerDuckGain = 1.0f;
                else
                    needsMoreFrames = true;
            }
        }

        // 4. Non-victory combat end master fadeout
        if (_masterFadingOut)
        {
            _masterFadeGain = MathF.Max(0f, _masterFadeGain - _masterFadeSpeed * dt);
            if (_masterFadeGain <= 0.0005f)
            {
                ShutdownInternal();
                return;
            }
            needsMoreFrames = true;
        }

        UpdateBusFilter(force: false);
        UpdateAllDeckVolumes();

        if (!needsMoreFrames)
            SetProcess(false);
    }

    private float ResolveCachedBaseLinear(bool forceRefresh)
    {
        ulong nowMsec = Time.GetTicksMsec();
        if (!forceRefresh &&
            _hasCachedBaseLinear &&
            _cachedAuthoredDb == _authoredVolumeDb &&
            nowMsec >= _lastVolumeResolveMsec &&
            nowMsec - _lastVolumeResolveMsec < VolumeRefreshIntervalMsec)
        {
            return _cachedBaseLinear;
        }

        _cachedAuthoredDb = _authoredVolumeDb;
        _lastVolumeResolveMsec = nowMsec;
        _hasCachedBaseLinear = true;
        float baseDb = NativeSfxPlayer.ResolveMusicVolumeDb(_authoredVolumeDb);
        _cachedBaseLinear = baseDb <= -79.5f ? 0f : Mathf.DbToLinear(baseDb);
        return _cachedBaseLinear;
    }

    private void UpdateAllDeckVolumes(bool forceRefreshBaseVolume = false)
    {
        float baseLinear = ResolveCachedBaseLinear(forceRefreshBaseVolume);
        float deckScale = baseLinear * _masterFadeGain * _curPaintGain;

        float fgGain = 1f;
        float bgGain = 0f;
        if (_xfadeActive && _xfadeDuration > 0f)
        {
            float u = Math.Clamp(_xfadeElapsed / _xfadeDuration, 0f, 1f);
            float theta = u * 0.5f * MathF.PI;
            fgGain = MathF.Sin(theta);
            bgGain = MathF.Cos(theta);
        }

        if (_stingerActive)
        {
            fgGain *= _stingerBgGain;
            bgGain *= _stingerBgGain;
            float su = _stingerFadeDuration > 0f ? Math.Clamp(_stingerFadeElapsed / _stingerFadeDuration, 0f, 1f) : 1f;
            float sGain = MathF.Sin(su * 0.5f * MathF.PI) * _stingerDuckGain;
            if (_stingerDeck != null && IsInstanceValid(_stingerDeck))
                _stingerDeck.VolumeLinear = MathF.Max(0f, baseLinear * sGain);
        }

        AudioStreamPlayer? fg = GetForegroundDeck();
        AudioStreamPlayer? bg = GetBackgroundDeck();
        if (fg != null && IsInstanceValid(fg))
            fg.VolumeLinear = MathF.Max(0f, deckScale * fgGain);
        if (bg != null && IsInstanceValid(bg))
            bg.VolumeLinear = MathF.Max(0f, deckScale * bgGain);
    }

    private void UpdateBusFilter(bool force)
    {
        if (_busFilter != null)
            _busFilter.CutoffHz = _curCutoffHz;

        if (_busIdx < 0 || _filterIdx < 0 || _busIdx >= AudioServer.BusCount)
            return;

        bool shouldEnable = _active && _curCutoffHz < MaxCutoffHz - 1f;
        if (force || shouldEnable != _filterEnabled)
        {
            AudioServer.SetBusEffectEnabled(_busIdx, _filterIdx, shouldEnable);
            _filterEnabled = shouldEnable;
        }
    }

    private void ResetBusVolume()
    {
        int idx = _busIdx >= 0 && _busIdx < AudioServer.BusCount
            ? _busIdx
            : AudioServer.GetBusIndex(BusName);
        if (idx >= 0 && idx < AudioServer.BusCount)
            AudioServer.SetBusVolumeDb(idx, 0f);
    }

    private void ShutdownInternal()
    {
        _active = false;
        _playingDefeatStinger = false;
        _fadingOut = false;
        _xfadeActive = false;
        _stingerActive = false;
        _masterFadingOut = false;
        _defeatStingerPrewarmed = false;
        _hasCachedBaseLinear = false;
        ClearPendingFormTransition();
        _curCutoffHz = MaxCutoffHz;
        _targetCutoffHz = MaxCutoffHz;
        UpdateBusFilter(force: true);
        ResetBusVolume();
        ReleaseAllStreams();
        SetProcess(false);
    }

    private void ReleaseAllStreams()
    {
        ClearPendingFormTransition();
        _defeatStingerPrewarmed = false;
        StopDeck(_deckA);
        StopDeck(_deckB);
        StopDeck(_stingerDeck);
        _threadedRequestedPaths.Clear();
    }

    private static void StopDeck(AudioStreamPlayer? player)
    {
        if (player == null || !IsInstanceValid(player))
            return;
        if (player.Playing)
            player.Stop();
        player.Stream = null;
        player.VolumeLinear = 0f;
    }

    private AudioStreamPlayer? GetForegroundDeck() => _foregroundDeck == 0 ? _deckA : _deckB;
    private AudioStreamPlayer? GetBackgroundDeck() => _foregroundDeck == 0 ? _deckB : _deckA;

    private void RequestThreadedPreload(string path)
    {
        if (string.IsNullOrEmpty(path) || _threadedRequestedPaths.Contains(path) || !ResourceLoader.Exists(path))
            return;

        try
        {
            if (ResourceLoader.HasCached(path))
                return;

            ResourceLoader.ThreadLoadStatus status = ResourceLoader.LoadThreadedGetStatus(path);
            if (status == ResourceLoader.ThreadLoadStatus.InProgress ||
                status == ResourceLoader.ThreadLoadStatus.Loaded)
            {
                _threadedRequestedPaths.Add(path);
                return;
            }

            if (ResourceLoader.LoadThreadedRequest(path, "", useSubThreads: false, ResourceLoader.CacheMode.Reuse) == Error.Ok)
                _threadedRequestedPaths.Add(path);
        }
        catch (Exception ex)
        {
            Log.Warn($"[ImaginationBeastBossMusicController] Threaded preload failed for {path}: {ex.Message}");
        }
    }

    private void RequestDefeatStingerPrewarm()
    {
        if (_defeatStingerPrewarmed)
            return;
        _defeatStingerPrewarmed = true;
        RequestThreadedPreload(DefeatStingerPath);
    }

    private void ClearPendingFormTransition()
    {
        _pendingFormId = null;
        _pendingFormPath = null;
        _pendingXfadeDurationSec = 0f;
        _pendingIsSessionStart = false;
        _pendingSkipStarryIntro = false;
    }

    private void PollPendingFormTransition(ref bool needsMoreFrames)
    {
        string? pendingPath = _pendingFormPath;
        string? pendingFormId = _pendingFormId;
        if (string.IsNullOrEmpty(pendingPath) || string.IsNullOrEmpty(pendingFormId))
        {
            ClearPendingFormTransition();
            return;
        }

        ResourceLoader.ThreadLoadStatus status;
        try
        {
            status = ResourceLoader.LoadThreadedGetStatus(pendingPath);
        }
        catch (Exception ex)
        {
            Log.Warn($"[ImaginationBeastBossMusicController] Threaded status poll failed for {pendingPath}: {ex.Message}");
            status = ResourceLoader.ThreadLoadStatus.Failed;
        }

        if (status == ResourceLoader.ThreadLoadStatus.InProgress)
        {
            needsMoreFrames = true;
            return;
        }

        float xfadeSec = _pendingXfadeDurationSec;
        bool isSessionStart = _pendingIsSessionStart;
        bool skipIntro = _pendingSkipStarryIntro;
        ClearPendingFormTransition();
        _threadedRequestedPaths.Remove(pendingPath);

        AudioStream? stream = null;
        if (status == ResourceLoader.ThreadLoadStatus.Loaded)
        {
            try
            {
                stream = WrapLoadedFormStream(pendingFormId, ResourceLoader.LoadThreadedGet(pendingPath) as AudioStream);
            }
            catch (Exception ex)
            {
                Log.Warn($"[ImaginationBeastBossMusicController] Threaded consume failed for {pendingPath}: {ex.Message}");
            }
        }

        if (stream == null)
        {
            stream = LoadFormStreamSyncFallback(pendingFormId, pendingPath);
        }

        if (stream == null)
        {
            if (isSessionStart)
            {
                Log.Warn($"[ImaginationBeastBossMusicController] Failed to load opening stream for form '{pendingFormId}'.");
                _active = false;
            }
            else
            {
                Log.Warn($"[ImaginationBeastBossMusicController] Missing stream for form '{pendingFormId}'; keeping '{_activeFormOnDeck}'.");
            }
            return;
        }

        if (isSessionStart)
        {
            StartOpeningDeck(pendingFormId, stream, skipIntro);
        }
        else
        {
            ApplyCrossfadeToForm(pendingFormId, stream, xfadeSec);
            if (_xfadeActive)
                needsMoreFrames = true;
        }
    }

    private void TryAcquireFormStreamNonBlocking(
        string formId,
        out string path,
        out AudioStream? stream,
        out bool isInProgress)
    {
        path = ResolveTrackPath(formId);
        stream = null;
        isInProgress = false;

        if (string.IsNullOrEmpty(path) || !ResourceLoader.Exists(path))
            return;

        try
        {
            ResourceLoader.ThreadLoadStatus status = ResourceLoader.LoadThreadedGetStatus(path);
            if (status == ResourceLoader.ThreadLoadStatus.Loaded)
            {
                _threadedRequestedPaths.Remove(path);
                stream = WrapLoadedFormStream(formId, ResourceLoader.LoadThreadedGet(path) as AudioStream);
                if (stream != null)
                    return;
            }
            else if (status == ResourceLoader.ThreadLoadStatus.InProgress)
            {
                _threadedRequestedPaths.Add(path);
                isInProgress = true;
                return;
            }
            else if (status == ResourceLoader.ThreadLoadStatus.InvalidResource)
            {
                RequestThreadedPreload(path);
                ResourceLoader.ThreadLoadStatus postStatus = ResourceLoader.LoadThreadedGetStatus(path);
                if (postStatus == ResourceLoader.ThreadLoadStatus.InProgress)
                {
                    isInProgress = true;
                    return;
                }
                if (postStatus == ResourceLoader.ThreadLoadStatus.Loaded)
                {
                    _threadedRequestedPaths.Remove(path);
                    stream = WrapLoadedFormStream(formId, ResourceLoader.LoadThreadedGet(path) as AudioStream);
                    if (stream != null)
                        return;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[ImaginationBeastBossMusicController] Non-blocking stream probe failed for {path}: {ex.Message}");
        }

        _threadedRequestedPaths.Remove(path);
        stream = LoadFormStreamSyncFallback(formId, path);
    }

    private static AudioStream? WrapLoadedFormStream(string formId, AudioStream? raw)
    {
        if (raw == null || !IsInstanceValid(raw))
            return null;

        AudioStream? looping = NativeSfxPlayer.EnsureLoopingMusicStream(raw);
        if (string.Equals(formId, ImaginationCorridorStyleSpec.StarryNightStyleId, StringComparison.Ordinal))
            return EnsureStarryIntroLoopPoint(looping);
        return looping;
    }

    private static AudioStream? LoadFormStreamSyncFallback(string formId, string path)
    {
        AudioStream? stream = NativeSfxPlayer.LoadLoopingMusicStream(path);
        if (string.Equals(formId, ImaginationCorridorStyleSpec.StarryNightStyleId, StringComparison.Ordinal))
            return EnsureStarryIntroLoopPoint(stream);
        return stream;
    }

    private AudioStream? ConsumeThreadedOrLoad(string path, bool loop)
    {
        if (_threadedRequestedPaths.Remove(path))
        {
            try
            {
                ResourceLoader.ThreadLoadStatus status = ResourceLoader.LoadThreadedGetStatus(path);
                if (status == ResourceLoader.ThreadLoadStatus.Loaded)
                {
                    if (ResourceLoader.LoadThreadedGet(path) is AudioStream threaded && IsInstanceValid(threaded))
                        return loop
                            ? NativeSfxPlayer.EnsureLoopingMusicStream(threaded)
                            : NativeSfxPlayer.EnsureOneShotMusicStream(threaded);
                }
                else if (status == ResourceLoader.ThreadLoadStatus.InProgress)
                {
                    // One-shot small stinger fallback (290 KiB): only reached if boss died before prewarm completed.
                    if (ResourceLoader.LoadThreadedGet(path) is AudioStream threaded && IsInstanceValid(threaded))
                        return loop
                            ? NativeSfxPlayer.EnsureLoopingMusicStream(threaded)
                            : NativeSfxPlayer.EnsureOneShotMusicStream(threaded);
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"[ImaginationBeastBossMusicController] Threaded consume failed for {path}: {ex.Message}");
            }
        }

        return loop
            ? NativeSfxPlayer.LoadLoopingMusicStream(path)
            : NativeSfxPlayer.LoadOneShotMusicStream(path);
    }

    private static AudioStream? EnsureStarryIntroLoopPoint(AudioStream? stream)
    {
        if (stream is not AudioStreamWav wav || !IsInstanceValid(wav))
            return stream;

        // Baked .sample already has LoopMode=Forward & LoopBegin=433580; reuse zero-copy.
        if (wav.LoopMode == AudioStreamWav.LoopModeEnum.Forward &&
            wav.LoopBegin == StarryNightIntroSamples &&
            wav.LoopEnd > StarryNightIntroSamples)
            return wav;

        int totalSamples = wav.LoopEnd > StarryNightIntroSamples
            ? wav.LoopEnd
            : (int)Math.Round(wav.GetLength() * Math.Max(1, wav.MixRate));
        if (totalSamples <= StarryNightIntroSamples)
            return wav;

        var copy = (AudioStreamWav)wav.Duplicate();
        copy.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        copy.LoopBegin = StarryNightIntroSamples;
        copy.LoopEnd = totalSamples;
        return copy;
    }

    private static float InterpCutoffLog(float currentHz, float targetHz, float t)
    {
        float c = Math.Clamp(currentHz, 120f, MaxCutoffHz);
        float g = Math.Clamp(targetHz, 120f, MaxCutoffHz);
        if (MathF.Abs(c - g) < 2f)
            return g;
        float logC = MathF.Log(c);
        float logG = MathF.Log(g);
        return Math.Clamp(MathF.Exp(logC + (logG - logC) * Math.Clamp(t, 0f, 1f)), 120f, MaxCutoffHz);
    }
}
