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

namespace STS2_Things.Audio;

/// <summary>
/// Vanilla FMOD .bank-grade adaptive multi-phase Boss BGM controller for Act 3 "Journey" Boss:
/// 《杰作 #A0002 日 · #A0003 月 / 未竟之作 #A???? 曀》 (<c>ThingsSunAndMoonBossEncounter</c>).
///
/// Mirrors vanilla STS2 boss banks (The Queen + Test Subject) via parameter
/// <c>sun_and_moon_progress</c> (0..5):
///   0 = Intro (20.03s) -> Phase 1 Moon loop (39.91s, hardware sample-accurate loop_begin = 961440)
///   1 = Dawn Rest Turn intermission hold (warm 760 Hz low-passed twilight drone, -27.5 dBFS)
///   2 = Sunrise sweep (2.495s one-shot) -> Phase 2 Sun loop (39.39s blazing brass &amp; pipe organ)
///   3 = Syzygy convergence hold (9.76s towering suspended cathedral organ/brass chords)
///   4 = Phase 3 Eclipse climax loop (29.51s: C2 natural release out of Syzygy + C1 full assault)
///   5 = Victory / Defeat stinger (5.27s final bar cadence + full natural hall decay)
///
/// Pure presentation: never touches combat RNG, simulation state, or saves.
/// </summary>
public sealed partial class SunAndMoonBossMusicController : Node
{
    public const string BusName = "ThingsSunAndMoonBgm";
    public const string ProgressParameter = "sun_and_moon_progress";
    private const string NodeName = "ThingsSunAndMoonBossMusicController";

    internal const string MoonThemePath = "res://music/sun_and_moon/sun_and_moon_boss_theme.wav";
    internal const string DawnHoldPath = "res://music/sun_and_moon/sun_and_moon_dawn_hold.wav";
    internal const string SunriseTransitPath = "res://music/sun_and_moon/sun_and_moon_sunrise_transit.wav";
    internal const string SunLoopPath = "res://music/sun_and_moon/sun_and_moon_sun_loop.wav";
    internal const string SyzygyHoldPath = "res://music/sun_and_moon/sun_and_moon_syzygy_hold.wav";
    internal const string EclipseLoopPath = "res://music/sun_and_moon/sun_and_moon_eclipse_loop.wav";
    internal const string DefeatStingerPath = "res://music/sun_and_moon/sun_and_moon_defeat_stinger.wav";

    internal static readonly string[] AllStemPaths =
    [
        MoonThemePath,
        DawnHoldPath,
        SunriseTransitPath,
        SunLoopPath,
        SyzygyHoldPath,
        EclipseLoopPath,
        DefeatStingerPath,
    ];

    // Exact sample/time anchors exported by tools/BossMusic/prepare_sun_and_moon_music.py (~97.6 BPM @ 48 kHz).
    internal const int MoonLoopBeginSample = 961_440;
    internal const float MoonLoopBeginSec = 20.030f;
    internal const float SunriseHandoffSec = 2.495f;
    internal const float HalfBarSec = 1.2296f;
    internal const float MaxQuantizeWaitSec = 0.85f;
    private const float MaxCutoffHz = 20000f;
    private const float DefaultAuthoredVolumeDb = -4.5f;

    public enum BossPhase
    {
        Inactive = -1,
        Moon = 0,
        DawnHold = 1,
        Sun = 2,
        SyzygyHold = 3,
        Eclipse = 4,
        DefeatStinger = 5,
    }

    public enum MoodTint
    {
        Normal = 0,
        MoonSetPending = 1,
        EclipseWarning = 2,
    }

    private static SunAndMoonBossMusicController? _instance;
    private static int _sessionGeneration;
    private static bool _active;
    private static bool _playingDefeatStinger;
    private static bool _fadingOut;
    private static float _authoredVolumeDb = DefaultAuthoredVolumeDb;
    private static BossPhase _currentPhase = BossPhase.Inactive;
    private static float _lastProgressValue;
    private static bool _pendingSunriseFlag;

    private readonly HashSet<string> _threadedRequestedPaths = new(StringComparer.Ordinal);

    private AudioStreamPlayer? _deckA;
    private AudioStreamPlayer? _deckB;
    private AudioStreamPlayer? _stingerDeck;
    private AudioEffectLowPassFilter? _busFilter;
    private int _busIdx = -1;
    private int _filterIdx = -1;
    private bool _filterEnabled;

    // 0 = DeckA is active foreground, 1 = DeckB is active foreground
    private int _foregroundDeck;
    private float _xfadeElapsed;
    private float _xfadeDuration;
    private bool _xfadeActive;
    private float _masterFadeGain = 1f;
    private float _masterFadeSpeed;
    private bool _masterFadingOut;

    private float _curMoodGain = 1f;
    private float _targetMoodGain = 1f;
    private float _curCutoffHz = MaxCutoffHz;
    private float _targetCutoffHz = MaxCutoffHz;
    private float _moodSpeed = 2.2f;

    // Internal one-shot transit tracking (SunriseTransit -> SunLoop at 2.495s)
    private bool _inSunriseTransit;
    private bool _sunriseHandoffDone;
    private double _sunriseWallElapsed;

    // Bar-quantized deferred transition (never allocates in _Process)
    private bool _hasQueuedTransition;
    private BossPhase _queuedPhase;
    private float _queuedWaitSec;
    private float _queuedCrossfadeSec;
    private bool _queuedUseSunriseTransit;

    // Stinger entry crossfade
    private bool _stingerActive;
    private float _stingerFadeInElapsed;
    private float _stingerFadeInDuration;
    private float _stingerBgFadeGain = 1f;

    public static bool IsActive => _active;
    public static bool IsPlayingDefeatStinger => _active && _playingDefeatStinger;
    public static bool IsFadingOut => _active && _fadingOut;
    public static BossPhase CurrentPhase => _currentPhase;
    public static float LastProgressValue => _lastProgressValue;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        EnsureBusAndPlayers();
        SetProcess(false);
    }

    public override void _ExitTree()
    {
        ReleaseAllStreams();
        if (ReferenceEquals(_instance, this))
        {
            ResetBusVolume();
            _instance = null;
            _active = false;
            _playingDefeatStinger = false;
            _fadingOut = false;
            _currentPhase = BossPhase.Inactive;
        }
    }

    /// <summary>
    /// Starts the adaptive Sun &amp; Moon Boss suite for the active combat.
    /// When <paramref name="resumeLivePhase"/> is true (e.g. player re-enabled Custom BGM mid-fight),
    /// inspects live enemies to jump straight into the matching phase (skipping the 20s Intro for Moon).
    /// </summary>
    internal static void StartForCombat(float authoredVolumeDb = DefaultAuthoredVolumeDb, bool resumeLivePhase = false)
    {
        if (NonInteractiveMode.IsActive || !ModMusicPolicy.Enabled)
            return;

        int gen = Interlocked.Increment(ref _sessionGeneration);
        _authoredVolumeDb = authoredVolumeDb;
        _active = true;
        _playingDefeatStinger = false;
        _fadingOut = false;

        BossPhase detectedPhase = ResolveLivePhaseFromCombat();
        BossPhase startPhase = resumeLivePhase
            ? detectedPhase
            : (detectedPhase == BossPhase.Sun || detectedPhase == BossPhase.Eclipse ? detectedPhase : BossPhase.Moon);
        bool skipIntro = resumeLivePhase && startPhase == BossPhase.Moon;
        _lastProgressValue = (float)startPhase;

        DispatchOnMainThread(() =>
        {
            if (gen != Volatile.Read(ref _sessionGeneration) || !_active || !ModMusicPolicy.Enabled)
                return;
            if (!CombatManager.Instance.IsInProgress)
            {
                StopImmediate();
                return;
            }

            SunAndMoonBossMusicController? ctrl = EnsureInstance();
            if (ctrl == null)
            {
                _active = false;
                return;
            }

            ctrl.BeginSession(startPhase, skipIntro);
        });
    }

    /// <summary>
    /// Handles vanilla-style <c>sun_and_moon_progress</c> values (0..5).
    /// </summary>
    public static void ApplyProgressParameter(float value)
    {
        _lastProgressValue = value;
        if (NonInteractiveMode.IsActive || !ModMusicPolicy.Enabled || !_active)
            return;

        if (value >= 4.5f)
        {
            TransitionTo(BossPhase.DefeatStinger, immediate: true, crossfadeSec: 0.14f);
        }
        else if (value >= 3.5f)
        {
            TransitionTo(BossPhase.Eclipse, immediate: true, crossfadeSec: 0.045f);
        }
        else if (value >= 2.5f)
        {
            TransitionTo(BossPhase.SyzygyHold, immediate: false, crossfadeSec: 1.05f);
        }
        else if (value >= 1.5f)
        {
            bool useTransit = _pendingSunriseFlag || _currentPhase == BossPhase.DawnHold;
            _pendingSunriseFlag = false;
            TransitionTo(BossPhase.Sun, immediate: useTransit, crossfadeSec: useTransit ? 0.42f : 0.85f, useSunriseTransit: useTransit);
        }
        else if (value >= 0.5f)
        {
            TransitionTo(BossPhase.DawnHold, immediate: false, crossfadeSec: 1.55f);
        }
        else
        {
            TransitionTo(BossPhase.Moon, immediate: false, crossfadeSec: 1.0f);
        }
    }

    /// <summary>
    /// Requests a specific Boss music phase from monster choreography cues.
    /// Safe to call even when custom BGM is disabled or in headless tests (records progress only).
    /// </summary>
    internal static void RequestPhase(
        BossPhase phase,
        bool immediate = false,
        float crossfadeSec = 0.90f,
        bool useSunriseTransit = false,
        MoodTint mood = MoodTint.Normal)
    {
        _lastProgressValue = (float)phase;
        _pendingSunriseFlag = useSunriseTransit;

        if (NonInteractiveMode.IsActive || !ModMusicPolicy.Enabled)
            return;

        if (!_active)
        {
            // Direct single-phase spawn / test combat that skipped Moon start — keep state synced.
            return;
        }

        int gen = Volatile.Read(ref _sessionGeneration);
        DispatchOnMainThread(() =>
        {
            if (gen != Volatile.Read(ref _sessionGeneration) || !_active)
                return;
            _instance?.ApplyMoodTint(mood);
            _instance?.QueueOrExecutePhase(phase, immediate, crossfadeSec, useSunriseTransit);
        });
    }

    internal static void TransitionTo(
        BossPhase phase,
        bool immediate,
        float crossfadeSec,
        bool useSunriseTransit = false)
    {
        RequestPhase(phase, immediate, crossfadeSec, useSunriseTransit, MoodTint.Normal);
    }

    internal static void SetMood(MoodTint mood)
    {
        if (NonInteractiveMode.IsActive || !ModMusicPolicy.Enabled || !_active)
            return;

        int gen = Volatile.Read(ref _sessionGeneration);
        DispatchOnMainThread(() =>
        {
            if (gen != Volatile.Read(ref _sessionGeneration) || !_active)
                return;
            _instance?.ApplyMoodTint(mood);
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
                _currentPhase = BossPhase.Inactive;
                return;
            }

            if (durationSeconds <= 0.02f)
            {
                StopImmediate();
                return;
            }

            _instance._hasQueuedTransition = false;
            _instance._inSunriseTransit = false;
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
        _pendingSunriseFlag = false;
        _currentPhase = BossPhase.Inactive;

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
                _instance.UpdateAllDeckVolumes();
        });
    }

    /// <summary>
    /// Ensures the dedicated <see cref="BusName"/> index is returned when this suite is active,
    /// so <c>NSunAndMoonBossBackground.TriggerConvergenceAudioDuck</c> ducks only Boss BGM
    /// without muting combat SFX on <c>Master</c>.
    /// </summary>
    internal static int TryGetActiveDuckBusIndex()
    {
        if (!_active || _instance == null || !IsInstanceValid(_instance))
            return -1;
        int idx = AudioServer.GetBusIndex(BusName);
        return idx >= 0 ? idx : -1;
    }

    /// <summary>
    /// Pure helper for resolving which musical phase matches live enemies inside combat.
    /// </summary>
    internal static BossPhase ResolveLivePhaseFromCombat()
    {
        CombatState? state = CombatManager.Instance.DebugOnlyGetState();
        if (state == null)
            return BossPhase.Moon;

        foreach (Creature enemy in state.Enemies)
        {
            if (enemy.Monster is ThingsEclipseCelestial && enemy.IsAlive)
                return BossPhase.Eclipse;
        }

        foreach (Creature enemy in state.Enemies)
        {
            if (enemy.Monster is ThingsSunCelestial)
                return _lastProgressValue >= 2.5f ? BossPhase.SyzygyHold : BossPhase.Sun;
        }

        foreach (Creature enemy in state.Enemies)
        {
            if (enemy.Monster is ThingsMoonCelestial moon)
                return moon.IsInDawnIntermission || _lastProgressValue >= 0.5f
                    ? BossPhase.DawnHold
                    : BossPhase.Moon;
        }

        return BossPhase.Moon;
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
                    Log.Warn($"[SunAndMoonBossMusicController] Deferred action error: {ex.Message}");
                }
            }).CallDeferred();
        }
        catch (Exception ex)
        {
            Log.Warn($"[SunAndMoonBossMusicController] Dispatch error: {ex.Message}");
        }
    }

    private static SunAndMoonBossMusicController? EnsureInstance()
    {
        if (_instance != null && IsInstanceValid(_instance) && _instance.IsInsideTree())
        {
            _instance.EnsureBusAndPlayers();
            return _instance;
        }

        if (Engine.GetMainLoop() is not SceneTree { Root: { } root } || !IsInstanceValid(root))
            return null;

        var existing = root.GetNodeOrNull<SunAndMoonBossMusicController>(NodeName);
        if (existing != null && IsInstanceValid(existing))
        {
            _instance = existing;
            existing.EnsureBusAndPlayers();
            return existing;
        }

        var created = new SunAndMoonBossMusicController { Name = NodeName };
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
        }

        _deckA ??= CreateDeck("SunMoonDeckA", isStinger: false);
        if (!IsInstanceValid(_deckA))
            _deckA = CreateDeck("SunMoonDeckA", isStinger: false);

        _deckB ??= CreateDeck("SunMoonDeckB", isStinger: false);
        if (!IsInstanceValid(_deckB))
            _deckB = CreateDeck("SunMoonDeckB", isStinger: false);

        _stingerDeck ??= CreateDeck("SunMoonStingerDeck", isStinger: true);
        if (!IsInstanceValid(_stingerDeck))
            _stingerDeck = CreateDeck("SunMoonStingerDeck", isStinger: true);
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

        AudioStreamPlayer? fg = GetForegroundDeck();
        if (!ReferenceEquals(player, fg))
            return;

        if (_inSunriseTransit)
        {
            if (!_sunriseHandoffDone)
                CompleteSunriseHandoff();
            return;
        }

        // Safety net if a looping AudioStream lacks hardware loop flags.
        if (player.Stream != null)
        {
            float seekSec = _currentPhase == BossPhase.Moon ? MoonLoopBeginSec : 0f;
            player.Play(seekSec);
        }
    }

    private void OnStingerFinished()
    {
        if (!_stingerActive)
            return;
        _stingerActive = false;
        _playingDefeatStinger = false;
        _active = false;
        _fadingOut = false;
        _currentPhase = BossPhase.Inactive;
        ReleaseAllStreams();
        ResetBusVolume();
        SetProcess(false);
    }

    private void BeginSession(BossPhase startPhase, bool skipMoonIntro)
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
        _inSunriseTransit = false;
        _sunriseHandoffDone = false;
        _hasQueuedTransition = false;
        _stingerActive = false;
        _playingDefeatStinger = false;
        _fadingOut = false;
        _stingerBgFadeGain = 1f;

        _curMoodGain = 1f;
        _targetMoodGain = 1f;
        _curCutoffHz = MaxCutoffHz;
        _targetCutoffHz = MaxCutoffHz;
        UpdateBusFilter(force: true);

        AudioStream? stream = LoadStemForPhase(startPhase);
        if (stream == null)
        {
            Log.Warn($"[SunAndMoonBossMusicController] Failed to load initial stem for phase {startPhase}.");
            _active = false;
            _currentPhase = BossPhase.Inactive;
            return;
        }

        _currentPhase = startPhase;
        AudioStreamPlayer fg = _deckA!;
        fg.Stream = stream;
        fg.StreamPaused = false;
        float startOffset = (startPhase == BossPhase.Moon && skipMoonIntro) ? MoonLoopBeginSec : 0f;
        fg.Play(startOffset);

        UpdateAllDeckVolumes();
        PreloadUpcomingStems(startPhase);
        SetProcess(false);
    }

    private void ApplyMoodTint(MoodTint mood)
    {
        switch (mood)
        {
            case MoodTint.MoonSetPending:
                _targetMoodGain = 0.86f;
                _targetCutoffHz = 2200f;
                _moodSpeed = 1.6f;
                break;
            case MoodTint.EclipseWarning:
                _targetMoodGain = 0.94f;
                _targetCutoffHz = 6800f;
                _moodSpeed = 2.0f;
                break;
            default:
                _targetMoodGain = 1.0f;
                _targetCutoffHz = MaxCutoffHz;
                _moodSpeed = 3.2f;
                break;
        }

        SetProcess(true);
    }

    private void QueueOrExecutePhase(BossPhase target, bool immediate, float crossfadeSec, bool useSunriseTransit)
    {
        if (_masterFadingOut)
            return;

        if (_stingerActive && target != BossPhase.DefeatStinger)
            return;

        if (target == _currentPhase && !_hasQueuedTransition && !_inSunriseTransit)
        {
            // Keep rolling idempotently without re-triggering the loop!
            if (target == BossPhase.SyzygyHold)
                ApplyMoodTint(MoodTint.Normal);
            return;
        }

        if (target == BossPhase.DefeatStinger)
        {
            _hasQueuedTransition = false;
            _inSunriseTransit = false;
            StartDefeatStinger(Math.Clamp(crossfadeSec, 0.04f, 0.40f));
            return;
        }

        if (immediate)
        {
            _hasQueuedTransition = false;
            ExecutePhaseSwitch(target, crossfadeSec, useSunriseTransit);
            return;
        }

        float waitSec = ComputeHalfBarQuantizeWaitSec();
        if (waitSec <= 0.045f)
        {
            _hasQueuedTransition = false;
            ExecutePhaseSwitch(target, crossfadeSec, useSunriseTransit);
            return;
        }

        _hasQueuedTransition = true;
        _queuedPhase = target;
        _queuedWaitSec = waitSec;
        _queuedCrossfadeSec = crossfadeSec;
        _queuedUseSunriseTransit = useSunriseTransit;
        PreloadUpcomingStems(target);
        SetProcess(true);
    }

    private float ComputeHalfBarQuantizeWaitSec()
    {
        AudioStreamPlayer? fg = GetForegroundDeck();
        if (fg == null || !IsInstanceValid(fg) || !fg.Playing || fg.StreamPaused)
            return 0f;

        float pos = fg.GetPlaybackPosition() + (float)AudioServer.GetTimeSinceLastMix();
        if (_currentPhase == BossPhase.Moon)
        {
            if (pos < MoonLoopBeginSec)
                pos = MathF.Max(0f, pos);
            else
                pos -= MoonLoopBeginSec;
        }

        float remainder = pos % HalfBarSec;
        float wait = HalfBarSec - remainder;
        return Math.Clamp(wait, 0f, MaxQuantizeWaitSec);
    }

    private void ExecutePhaseSwitch(BossPhase target, float crossfadeSec, bool useSunriseTransit)
    {
        // Clear any leftover duck attenuation when bursting into Phase 3 Eclipse Totality!
        if (target == BossPhase.Eclipse)
            ResetBusVolume();

        if (target == BossPhase.Sun && useSunriseTransit)
        {
            AudioStream? transitStream = LoadOneShotStem(SunriseTransitPath);
            if (transitStream != null)
            {
                _currentPhase = BossPhase.Sun;
                _inSunriseTransit = true;
                _sunriseHandoffDone = false;
                _sunriseWallElapsed = 0.0;
                CrossfadeToStream(transitStream, Math.Clamp(crossfadeSec, 0.05f, 1.2f), startOffsetSec: 0f);
                RequestThreadedPreload(SunLoopPath);
                PreloadUpcomingStems(BossPhase.Sun);
                SetProcess(true);
                return;
            }
        }

        _inSunriseTransit = false;
        _sunriseHandoffDone = false;

        AudioStream? stream = LoadStemForPhase(target);
        if (stream == null)
        {
            Log.Warn($"[SunAndMoonBossMusicController] Missing stem for phase {target}; keeping current audio.");
            return;
        }

        _currentPhase = target;
        float seek = target == BossPhase.Moon ? MoonLoopBeginSec : 0f;
        CrossfadeToStream(stream, Math.Clamp(crossfadeSec, 0.02f, 2.5f), seek);
        PreloadUpcomingStems(target);
        SetProcess(true);
    }

    private void CompleteSunriseHandoff()
    {
        _sunriseHandoffDone = true;
        _inSunriseTransit = false;

        AudioStream? sunStream = LoadStemForPhase(BossPhase.Sun);
        if (sunStream == null)
            return;

        _currentPhase = BossPhase.Sun;
        // 65ms crisp equal-power handoff riding the 300ms overhang built into sunrise_transit.wav
        CrossfadeToStream(sunStream, 0.065f, startOffsetSec: 0f);
        SetProcess(true);
    }

    private void CrossfadeToStream(AudioStream nextStream, float durationSec, float startOffsetSec)
    {
        int nextIdx = 1 - _foregroundDeck;
        AudioStreamPlayer nextDeck = nextIdx == 0 ? _deckA! : _deckB!;
        AudioStreamPlayer prevDeck = _foregroundDeck == 0 ? _deckA! : _deckB!;

        nextDeck.Stop();
        nextDeck.Stream = nextStream;
        nextDeck.StreamPaused = false;
        nextDeck.VolumeLinear = 0f;
        nextDeck.Play(startOffsetSec);

        _foregroundDeck = nextIdx;
        if (durationSec <= 0.015f || !prevDeck.Playing)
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
            _xfadeDuration = durationSec;
        }

        UpdateAllDeckVolumes();
    }

    private void StartDefeatStinger(float crossfadeSec)
    {
        ResetBusVolume();
        _targetMoodGain = 1.0f;
        _targetCutoffHz = MaxCutoffHz;
        _curMoodGain = 1.0f;
        _curCutoffHz = MaxCutoffHz;
        UpdateBusFilter(force: true);

        AudioStream? stingerStream = LoadOneShotStem(DefeatStingerPath);
        if (stingerStream == null)
        {
            FadeOutAndStop(1.5f);
            return;
        }

        _currentPhase = BossPhase.DefeatStinger;
        _playingDefeatStinger = true;
        _stingerActive = true;
        _stingerFadeInElapsed = 0f;
        _stingerFadeInDuration = MathF.Max(0.03f, crossfadeSec);
        _stingerBgFadeGain = 1f;

        AudioStreamPlayer sd = _stingerDeck!;
        sd.Stop();
        sd.Stream = stingerStream;
        sd.StreamPaused = false;
        sd.VolumeLinear = 0f;
        sd.Play(0f);

        UpdateAllDeckVolumes();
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

        // 1. Bar-quantized deferred transition countdown
        if (_hasQueuedTransition && !_masterFadingOut && !_stingerActive)
        {
            _queuedWaitSec -= dt;
            if (_queuedWaitSec <= 0f)
            {
                _hasQueuedTransition = false;
                ExecutePhaseSwitch(_queuedPhase, _queuedCrossfadeSec, _queuedUseSunriseTransit);
            }
            needsMoreFrames = true;
        }

        // 2. Sample-tight SunriseTransit -> SunLoop handoff at 2.495s
        if (_inSunriseTransit && !_sunriseHandoffDone && !_masterFadingOut && !_stingerActive)
        {
            _sunriseWallElapsed += dt;
            AudioStreamPlayer? fg = GetForegroundDeck();
            float mixPos = (fg != null && IsInstanceValid(fg) && fg.Playing)
                ? fg.GetPlaybackPosition() + (float)AudioServer.GetTimeSinceLastMix()
                : (float)_sunriseWallElapsed;
            if (mixPos >= SunriseHandoffSec - 0.012f || _sunriseWallElapsed >= SunriseHandoffSec + 0.08f)
            {
                CompleteSunriseHandoff();
            }
            needsMoreFrames = true;
        }

        // 3. Equal-power A/B loop crossfade
        if (_xfadeActive)
        {
            _xfadeElapsed += dt;
            if (_xfadeElapsed >= _xfadeDuration)
            {
                _xfadeActive = false;
                _xfadeElapsed = _xfadeDuration;
                StopDeck(GetBackgroundDeck());
            }
            else
            {
                needsMoreFrames = true;
            }
        }

        // 4. Defeat Stinger entry crossfade
        if (_stingerActive)
        {
            if (_stingerFadeInElapsed < _stingerFadeInDuration)
            {
                _stingerFadeInElapsed += dt;
                float u = Math.Clamp(_stingerFadeInElapsed / _stingerFadeInDuration, 0f, 1f);
                _stingerBgFadeGain = MathF.Cos(u * 0.5f * MathF.PI);
                if (u >= 1f)
                {
                    _stingerBgFadeGain = 0f;
                    StopDeck(_deckA);
                    StopDeck(_deckB);
                    _xfadeActive = false;
                }
                else
                {
                    needsMoreFrames = true;
                }
            }
        }

        // 5. Mood tint gain & log-frequency bus LPF interpolation
        float moodLerp = 1f - MathF.Exp(-_moodSpeed * dt);
        _curMoodGain += (_targetMoodGain - _curMoodGain) * moodLerp;
        _curCutoffHz = InterpCutoffLog(_curCutoffHz, _targetCutoffHz, moodLerp);
        bool moodSettled = MathF.Abs(_curMoodGain - _targetMoodGain) <= 0.001f &&
                           MathF.Abs(_curCutoffHz - _targetCutoffHz) <= 2f;
        if (moodSettled)
        {
            _curMoodGain = _targetMoodGain;
            _curCutoffHz = _targetCutoffHz;
        }
        else
        {
            needsMoreFrames = true;
        }

        // 6. Combat-end master fadeout (non-victory exits)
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

    private void UpdateAllDeckVolumes()
    {
        float baseDb = NativeSfxPlayer.ResolveMusicVolumeDb(_authoredVolumeDb);
        float baseLinear = baseDb <= -79.5f ? 0f : Mathf.DbToLinear(baseDb);
        float masterScale = baseLinear * _masterFadeGain * _curMoodGain;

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
            fgGain *= _stingerBgFadeGain;
            bgGain *= _stingerBgFadeGain;
            float su = _stingerFadeInDuration > 0f
                ? Math.Clamp(_stingerFadeInElapsed / _stingerFadeInDuration, 0f, 1f)
                : 1f;
            float stingerGain = MathF.Sin(su * 0.5f * MathF.PI);
            if (_stingerDeck != null && IsInstanceValid(_stingerDeck))
                _stingerDeck.VolumeLinear = MathF.Max(0f, baseLinear * stingerGain);
        }

        AudioStreamPlayer? fg = GetForegroundDeck();
        AudioStreamPlayer? bg = GetBackgroundDeck();
        if (fg != null && IsInstanceValid(fg))
            fg.VolumeLinear = MathF.Max(0f, masterScale * fgGain);
        if (bg != null && IsInstanceValid(bg))
            bg.VolumeLinear = MathF.Max(0f, masterScale * bgGain);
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
        STS2_Things.Visuals.NSunAndMoonBossBackground.CancelActiveAudioDuck(idx);
        if (idx >= 0 && idx < AudioServer.BusCount)
            AudioServer.SetBusVolumeDb(idx, 0f);
    }

    private void ShutdownInternal()
    {
        _active = false;
        _playingDefeatStinger = false;
        _fadingOut = false;
        _currentPhase = BossPhase.Inactive;
        _hasQueuedTransition = false;
        _inSunriseTransit = false;
        _sunriseHandoffDone = false;
        _xfadeActive = false;
        _stingerActive = false;
        _masterFadingOut = false;
        _curCutoffHz = MaxCutoffHz;
        _targetCutoffHz = MaxCutoffHz;
        UpdateBusFilter(force: true);
        ResetBusVolume();
        ReleaseAllStreams();
        SetProcess(false);
    }

    private void ReleaseAllStreams()
    {
        StopDeck(_deckA);
        StopDeck(_deckB);
        StopDeck(_stingerDeck);
        if (_threadedRequestedPaths.Count > 0)
        {
            List<string>? stillInProgress = null;
            foreach (string path in _threadedRequestedPaths)
            {
                try
                {
                    ResourceLoader.ThreadLoadStatus status = ResourceLoader.LoadThreadedGetStatus(path);
                    if (status == ResourceLoader.ThreadLoadStatus.Loaded)
                        _ = ResourceLoader.LoadThreadedGet(path);
                    else if (status == ResourceLoader.ThreadLoadStatus.InProgress)
                        (stillInProgress ??= []).Add(path);
                }
                catch (Exception ex)
                {
                    Log.Debug($"[SunAndMoonBossMusicController] Threaded preload drain skipped for {path}: {ex.Message}");
                }
            }
            _threadedRequestedPaths.Clear();
            if (stillInProgress != null)
            {
                foreach (string path in stillInProgress)
                    _threadedRequestedPaths.Add(path);
            }
        }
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

    private void PreloadUpcomingStems(BossPhase current)
    {
        switch (current)
        {
            case BossPhase.Moon:
                RequestThreadedPreload(DawnHoldPath);
                RequestThreadedPreload(SunriseTransitPath);
                break;
            case BossPhase.DawnHold:
                RequestThreadedPreload(SunriseTransitPath);
                RequestThreadedPreload(SunLoopPath);
                break;
            case BossPhase.Sun:
                RequestThreadedPreload(SyzygyHoldPath);
                RequestThreadedPreload(EclipseLoopPath);
                break;
            case BossPhase.SyzygyHold:
                RequestThreadedPreload(EclipseLoopPath);
                RequestThreadedPreload(DefeatStingerPath);
                break;
            case BossPhase.Eclipse:
                RequestThreadedPreload(DefeatStingerPath);
                break;
        }
    }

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
            Log.Warn($"[SunAndMoonBossMusicController] Threaded preload failed for {path}: {ex.Message}");
        }
    }

    private AudioStream? ConsumeThreadedOrLoad(string path, bool loop)
    {
        if (_threadedRequestedPaths.Remove(path))
        {
            try
            {
                ResourceLoader.ThreadLoadStatus status = ResourceLoader.LoadThreadedGetStatus(path);
                if (status == ResourceLoader.ThreadLoadStatus.Loaded ||
                    status == ResourceLoader.ThreadLoadStatus.InProgress)
                {
                    if (ResourceLoader.LoadThreadedGet(path) is AudioStream threaded && IsInstanceValid(threaded))
                        return loop
                            ? NativeSfxPlayer.EnsureLoopingMusicStream(threaded)
                            : NativeSfxPlayer.EnsureOneShotMusicStream(threaded);
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"[SunAndMoonBossMusicController] Threaded consume failed for {path}: {ex.Message}");
            }
        }

        return loop
            ? NativeSfxPlayer.LoadLoopingMusicStream(path)
            : NativeSfxPlayer.LoadOneShotMusicStream(path);
    }

    private AudioStream? LoadStemForPhase(BossPhase phase)
    {
        return phase switch
        {
            BossPhase.Moon => EnsureMoonIntroLoopPoint(ConsumeThreadedOrLoad(MoonThemePath, loop: true)),
            BossPhase.DawnHold => ConsumeThreadedOrLoad(DawnHoldPath, loop: true),
            BossPhase.Sun => ConsumeThreadedOrLoad(SunLoopPath, loop: true),
            BossPhase.SyzygyHold => ConsumeThreadedOrLoad(SyzygyHoldPath, loop: true),
            BossPhase.Eclipse => ConsumeThreadedOrLoad(EclipseLoopPath, loop: true),
            BossPhase.DefeatStinger => LoadOneShotStem(DefeatStingerPath),
            _ => null,
        };
    }

    private AudioStream? LoadOneShotStem(string path) => ConsumeThreadedOrLoad(path, loop: false);

    private static AudioStream? EnsureMoonIntroLoopPoint(AudioStream? stream)
    {
        if (stream is not AudioStreamWav wav || !IsInstanceValid(wav))
            return stream;

        // Baked .sample already has LoopMode=Forward and LoopBegin=961440; reuse with zero copy.
        if (wav.LoopMode == AudioStreamWav.LoopModeEnum.Forward &&
            wav.LoopBegin == MoonLoopBeginSample &&
            wav.LoopEnd > MoonLoopBeginSample)
            return wav;

        int totalSamples = wav.LoopEnd > MoonLoopBeginSample
            ? wav.LoopEnd
            : (int)Math.Round(wav.GetLength() * Math.Max(1, wav.MixRate));
        if (totalSamples <= MoonLoopBeginSample)
            return wav;

        var copy = (AudioStreamWav)wav.Duplicate();
        copy.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        copy.LoopBegin = MoonLoopBeginSample;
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
