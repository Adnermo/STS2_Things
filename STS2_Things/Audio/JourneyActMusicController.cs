using System;
using System.Collections.Generic;
using System.Threading;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Acts;
using STS2_Things.Map.Journey;

namespace STS2_Things.Audio;

/// <summary>
/// Vanilla-bank-faithful dual-route adaptive Act music controller for Act 3 "征程 / The Journey"
/// (<see cref="ThingsJourney"/>), faithfully mirroring native <c>act3_a1.bank</c> / <c>act3_a2.bank</c>:
///   - Two independent routes with remembered playback timelines:
///       * <b>Coastal Railway (铁道)</b>: <c>Locomotive Dissonance</c> (112.50 BPM, 4/4, 6-bar hardware
///         <c>loop_begin = 615160</c> intro + 62-bar loop = 6,961,920 samples = 145.040s).
///       * <b>Sky Corridor (长廊)</b>: <c>Twilight Corridor</c> (~90.9 BPM solemn pulse, 9,897,600 samples = 206.200s).
///   - Sample-count-identical 3-layer vertical stems per route (<c>Combat</c>, <c>Explore/NonCombat</c>,
///     <c>Unknown/Event</c>) crossfaded at the <b>exact same beat timestamp</b> with
///     <see cref="AudioServer.GetTimeSinceLastMix"/> latency compensation, plus an ethereal bass-cleared
///     <c>Init</c> sky-cloud loop (<c>journey_corridor_intro.wav</c>, 32.000s) for Act 3 entry / Ancient rooms.
///   - Delegates native FMOD <c>Glory</c> tracks for <c>Shop</c> (<c>Progress = 2/9</c>) and <c>Elite</c>
///     (<c>Progress = 6/8</c>) while leaving <c>_ambienceEv</c> intact; yields cleanly to
///     <see cref="JourneyRestSiteMusicController"/> in Rest Sites, to dedicated Boss/Event custom tracks
///     (including victory defeat-stingers), and enforces silence in <c>TheArchitect</c> victory rooms.
///   - Zero <c>#if</c> directives and zero new Harmony patches (dispatched from the existing
///     <see cref="DepthsActMusicController"/> patch hub). Strict <c>&lt;= 2</c> QOA stream RAM residency
///     (outgoing deck stream is released immediately on crossfade completion).
///
/// Pure presentation: never touches combat RNG, simulation state, or saves.
/// </summary>
public sealed partial class JourneyActMusicController : Node
{
    public const string BusName = "ThingsJourneyBgm";
    private const string NodeName = "ThingsJourneyActMusicController";

    internal const string CorridorIntroPath = "res://music/journey/journey_corridor_intro.wav";
    internal const string TrainCombatPath = "res://music/journey/journey_train_combat.wav";
    internal const string TrainExplorePath = "res://music/journey/journey_train_explore.wav";
    internal const string TrainUnknownPath = "res://music/journey/journey_train_unknown.wav";
    internal const string CorridorCombatPath = "res://music/journey/journey_corridor_combat.wav";
    internal const string CorridorExplorePath = "res://music/journey/journey_corridor_explore.wav";
    internal const string CorridorUnknownPath = "res://music/journey/journey_corridor_unknown.wav";

    // Exact QOA-20-aligned frame counts exported by tools/JourneyMusic/prepare_journey_music.py
    internal const int CorridorIntroSamples = 1_536_000;
    internal const int TrainIntroSamples = 615_160;
    internal const int TrainTotalSamples = 6_961_920;
    internal const int TrainLoopSamples = TrainTotalSamples - TrainIntroSamples; // 6,346,760
    internal const int CorridorTotalSamples = 9_897_600;

    internal const float CorridorIntroSec = CorridorIntroSamples / 48_000f; // 32.000s
    internal const float TrainIntroSec = TrainIntroSamples / 48_000f;       // 12.815833s
    internal const float TrainTotalSec = TrainTotalSamples / 48_000f;       // 145.040s
    internal const float TrainLoopSec = TrainLoopSamples / 48_000f;         // 132.224167s
    internal const float CorridorTotalSec = CorridorTotalSamples / 48_000f; // 206.200s

    private const float AuthoredVolumeDb = -4.5f;
    private const float MaxCutoffHz = 20500f;
    private const float FilterResonance = 0.36f;

    private enum RouteKind
    {
        Corridor = 0,
        Train = 1,
    }

    private enum Stage
    {
        Inactive = 0,
        Silent,
        YieldToCustom,
        YieldToRestSite,
        DelegateFmodMerchant,
        DelegateFmodElite,
        Init,
        Combat,
        Explore,
        Unknown,
    }

    private static JourneyActMusicController? _instance;
    private static NRunMusicController? _pendingSyncController;
    private static bool _syncQueued;
    private static int _syncGeneration;
    private static int _stopGeneration;

    private static bool _customEventMusicActive;
    private static bool _eliteSecondPhase;
    private static string? _lastActId;

    private static HashSet<ModelId>? _trainEncounterIds;
    private static HashSet<ModelId>? _corridorEncounterIds;
    private static HashSet<ModelId>? _trainEventIds;

    private AudioStreamPlayer? _deckA;
    private AudioStreamPlayer? _deckB;
    private AudioEffectLowPassFilter? _busFilter;
    private int _busIdx = -1;
    private int _filterIdx = -1;
    private bool _filterEnabled;

    // 0 = DeckA foreground, 1 = DeckB foreground
    private int _fgDeck;
    private string? _fgPath;
    private RouteKind _fgRoute = RouteKind.Corridor;
    private Stage _fgLayerStage = Stage.Inactive;

    private Stage _currentStage = Stage.Inactive;
    private RouteKind _currentRoute = RouteKind.Corridor;
    private bool _fmodActSuppressed;

    // Crossfade & master fade envelope (equal-power sin/cos)
    private bool _xfadeActive;
    private float _xfadeElapsed;
    private float _xfadeDuration;

    private float _curStageGain = 1f;
    private float _targetStageGain = 1f;
    private float _stageGainSpeed = 1.5f;

    private float _curMasterGain;
    private float _targetMasterGain;
    private float _masterFadeSpeed = 1.5f;

    private float _curCutoffHz = MaxCutoffHz;
    private float _targetCutoffHz = MaxCutoffHz;
    private float _cutoffLerpSpeed = 2.0f;

    // Per-route remembered playback clocks (so Corridor <-> Train interchanges resume seamlessly)
    private bool _hasExitedInit;
    private bool _hasStartedTrain;
    private bool _hasStartedCorridor;
    private float _savedTrainPosSec;
    private float _savedCorridorPosSec;
    private float _savedInitPosSec;

    private readonly HashSet<string> _threadedRequestedPaths = new(StringComparer.Ordinal);

    public static bool IsActive =>
        _instance != null && IsInstanceValid(_instance) &&
        _instance._currentStage is Stage.Init or Stage.Combat or Stage.Explore or Stage.Unknown;

    internal static void NotifyActMusicUpdated(NRunMusicController? controller)
    {
        _customEventMusicActive = false;
        _eliteSecondPhase = false;
        IRunState? runState = RunManager.Instance?.DebugOnlyGetState();
        string? actId = runState?.Act?.Id.Entry;
        if (!string.Equals(actId, _lastActId, StringComparison.Ordinal))
        {
            _lastActId = actId;
            if (_instance != null && IsInstanceValid(_instance))
                _instance.ResetRouteClocks();
        }
        SyncWithCurrentRun(controller);
    }

    internal static void NotifyCustomMusicStarted(string? customMusic)
    {
        if (string.IsNullOrWhiteSpace(customMusic))
            return;
        _customEventMusicActive = true;
        if (_instance != null && IsInstanceValid(_instance))
            SyncWithCurrentRun(NRunMusicController.Instance);
    }

    internal static void NotifyCustomMusicStopped(NRunMusicController? controller)
    {
        _customEventMusicActive = false;
        SyncWithCurrentRun(controller);
    }

    internal static void NotifyEliteSecondPhase()
    {
        _eliteSecondPhase = true;
        if (_instance != null && IsInstanceValid(_instance))
            SyncWithCurrentRun(NRunMusicController.Instance);
    }

    internal static void NotifyRunMusicStopped()
    {
        Interlocked.Increment(ref _stopGeneration);
        Interlocked.Increment(ref _syncGeneration);
        _pendingSyncController = null;
        _syncQueued = false;
        _customEventMusicActive = false;
        _eliteSecondPhase = false;
        _lastActId = null;

        if (_instance != null && IsInstanceValid(_instance))
            _instance.StopImmediate(clearFmodSuppressed: true, resetClocks: true);
    }

    internal static void RefreshVolume()
    {
        if (_instance != null && IsInstanceValid(_instance))
            _instance.UpdateAllDeckVolumes();
    }

    internal static void SyncWithCurrentRun(NRunMusicController? controller)
    {
        if (NonInteractiveMode.IsActive)
            return;

        _pendingSyncController = controller ?? NRunMusicController.Instance;
        int gen = Interlocked.Increment(ref _syncGeneration);
        int stopGen = Volatile.Read(ref _stopGeneration);
        if (_syncQueued)
            return;
        _syncQueued = true;

        Callable.From(() =>
        {
            _syncQueued = false;
            if (stopGen != Volatile.Read(ref _stopGeneration))
                return;
            if (gen != Volatile.Read(ref _syncGeneration) && _pendingSyncController == null)
                return;

            NRunMusicController? target = _pendingSyncController ?? NRunMusicController.Instance;
            _pendingSyncController = null;
            ApplySyncOnMainThread(target);
        }).CallDeferred();
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        EnsureAudioBus();
        EnsureDecks();
        SetProcess(false);
    }

    public override void _ExitTree()
    {
        StopImmediate(clearFmodSuppressed: true, resetClocks: true);
        if (ReferenceEquals(_instance, this))
            _instance = null;
    }

    private static JourneyActMusicController? EnsureInstance()
    {
        if (_instance != null && IsInstanceValid(_instance))
            return _instance;

        if (Engine.GetMainLoop() is not SceneTree tree || tree.Root == null)
            return null;

        var existing = tree.Root.GetNodeOrNull<JourneyActMusicController>(NodeName);
        if (existing != null && IsInstanceValid(existing))
        {
            _instance = existing;
            return existing;
        }

        var created = new JourneyActMusicController { Name = NodeName };
        tree.Root.AddChild(created);
        _instance = created;
        return created;
    }

    private static void ApplySyncOnMainThread(NRunMusicController? controller)
    {
        try
        {
            IRunState? runState = RunManager.Instance?.DebugOnlyGetState();
            bool inJourney = runState?.Act is ThingsJourney;

            if (!inJourney)
            {
                if (_instance != null && IsInstanceValid(_instance))
                    _instance.StopImmediate(clearFmodSuppressed: true, resetClocks: true);
                return;
            }

            string? actId = runState!.Act.Id.Entry;
            if (!string.Equals(actId, _lastActId, StringComparison.Ordinal))
            {
                _lastActId = actId;
                if (_instance != null && IsInstanceValid(_instance))
                    _instance.ResetRouteClocks();
            }

            AbstractRoom? room = runState.CurrentRoom;
            bool mapVisible = IsMapScreenVisible();

            if (!ModMusicPolicy.Enabled)
            {
                if (_instance != null && IsInstanceValid(_instance))
                {
                    bool customOwns = IsCustomOrBossMusicOwning(room);
                    bool shouldRestore = _instance._fmodActSuppressed
                        && !customOwns
                        && room is not { IsVictoryRoom: true }
                        && room?.RoomType != RoomType.RestSite;
                    if (shouldRestore)
                    {
                        int progress = ComputeVanillaProgressIndex(room, mapVisible, _eliteSecondPhase);
                        _instance.RestoreFmodActMusic(controller, progress);
                    }
                    else
                    {
                        _instance._fmodActSuppressed = false;
                    }
                    _instance.FadeOutToStage(Stage.Inactive, 0.55f);
                }
                return;
            }

            JourneyActMusicController? inst = EnsureInstance();
            if (inst == null)
                return;

            inst.ApplyRunState(controller, runState, room, mapVisible);
        }
        catch (Exception ex)
        {
            Log.Warn($"[JourneyActMusicController] Sync error: {ex.Message}");
        }
    }

    private void ApplyRunState(
        NRunMusicController? controller,
        IRunState runState,
        AbstractRoom? room,
        bool mapVisible)
    {
        EnsureAudioBus();
        EnsureDecks();

        if (room is { RoomType: not RoomType.Elite })
            _eliteSecondPhase = false;

        // 1. Victory room (The Architect): stay strictly silent like vanilla.
        if (room is { IsVictoryRoom: true })
        {
            SuppressFmodActMusic(controller);
            FadeOutToStage(Stage.Silent, 0.65f);
            return;
        }

        // 2. Boss & custom event tracks (Sun & Moon, Imagination Beast, vanilla bosses, Wongos).
        if (IsCustomOrBossMusicOwning(room))
        {
            _fmodActSuppressed = false;
            FadeOutToStage(Stage.YieldToCustom, 0.56f);
            return;
        }

        // 3. Rest Site: yield seamlessly to JourneyRestSiteMusicController (Coastal Station & Cloud Deck).
        if (room is { RoomType: RoomType.RestSite })
        {
            _fmodActSuppressed = false;
            FadeOutToStage(Stage.YieldToRestSite, 1.25f);
            return;
        }

        // 4. Merchant: delegate to native Glory Act 3 Merchant FMOD track (Progress 2 / 9).
        if (room is { RoomType: RoomType.Shop })
        {
            SaveForegroundClock();
            RestoreFmodActMusic(controller, mapVisible ? 9 : 2);
            FadeOutToStage(Stage.DelegateFmodMerchant, 0.90f);
            return;
        }

        // 5. Active Elite combat: delegate to native Glory Elite FMOD track (Progress 6 / 8).
        bool combatActive = CombatManager.Instance != null && CombatManager.Instance.IsInProgress;
        if (room is { RoomType: RoomType.Elite } && combatActive)
        {
            SaveForegroundClock();
            RestoreFmodActMusic(controller, _eliteSecondPhase ? 8 : 6);
            FadeOutToStage(Stage.DelegateFmodElite, 0.78f);
            return;
        }

        // All remaining states are owned by JourneyActMusicController's vertical QOA stems!
        SuppressFmodActMusic(controller);

        RouteKind targetRoute = ResolveRoute(runState, room);
        Stage targetStage;
        float stageGain = 1.0f;
        float cutoffHz = MaxCutoffHz;

        bool isAncient = room is EventRoom { CanonicalEvent: AncientEventModel };
        bool isAtActEntry = room == null || isAncient || (room.RoomType == RoomType.Map && !_hasExitedInit && IsAtRowZeroOrNone(runState));

        if (isAtActEntry)
        {
            targetStage = Stage.Init;
            stageGain = 0.78f; // Ethereal hushed Init cloud (~-37 dBFS in-game, matches Glory 3-A/3-B Intro)
            targetRoute = RouteKind.Corridor;
        }
        else if (room!.RoomType is RoomType.Monster or RoomType.Boss && combatActive)
        {
            // Regular / weak / event combat, plus fallback if a third-party boss lacks CustomBgm
            _hasExitedInit = true;
            targetStage = Stage.Combat;
        }
        else if (room.RoomType == RoomType.Event)
        {
            _hasExitedInit = true;
            targetStage = Stage.Unknown;
        }
        else if (room.RoomType == RoomType.Treasure)
        {
            _hasExitedInit = true;
            targetStage = Stage.Explore;
            stageGain = 0.94f;
            cutoffHz = 12000f;
        }
        else
        {
            // Post-combat CombatEnd (Monster / Elite / non-BGM Boss) and Map between rooms -> Explore
            _hasExitedInit = true;
            targetStage = Stage.Explore;
        }

        TransitionToVerticalStem(targetRoute, targetStage, stageGain, cutoffHz);
    }

    private void TransitionToVerticalStem(RouteKind targetRoute, Stage targetStage, float stageGain, float cutoffHz)
    {
        string targetPath = ResolveStemPath(targetRoute, targetStage);
        Stage prevStage = _currentStage;
        RouteKind prevRoute = _currentRoute;
        bool wasPlayingStem = prevStage is Stage.Init or Stage.Combat or Stage.Explore or Stage.Unknown;
        bool departingRestSite = prevStage == Stage.YieldToRestSite || JourneyRestSiteMusicController.IsActive;

        _currentRoute = targetRoute;
        _currentStage = targetStage;

        // Preload complementary layer lazily only during steady combat/event if desired?
        // To keep memory strictly minimal (<= 2 resident QOA streams), unload unused paths and only
        // preload on room state hint when combat is running (so post-combat Explore is instant).
        if (targetStage == Stage.Combat)
            RequestThreadedPreload(ResolveStemPath(targetRoute, Stage.Explore));
        else if (targetStage == Stage.Unknown)
            RequestThreadedPreload(ResolveStemPath(targetRoute, Stage.Combat));

        // Update filter / stage gain targets
        _targetStageGain = stageGain;
        _stageGainSpeed = targetStage == Stage.Combat ? 2.2f : 1.1f;
        _targetCutoffHz = cutoffHz;
        _cutoffLerpSpeed = targetStage == Stage.Combat ? 2.6f : 1.4f;

        AudioStreamPlayer fg = GetForegroundDeck()!;
        bool sameStemAlreadyActive = string.Equals(_fgPath, targetPath, StringComparison.Ordinal) && fg.Playing;
        if (sameStemAlreadyActive)
        {
            // Simply re-inflate master gain if we were fading out (e.g., toggled back on or quick map reopen)
            float fadeIn = targetStage == Stage.Combat ? 0.70f : 1.20f;
            _targetMasterGain = 1.0f;
            _masterFadeSpeed = 1.0f / MathF.Max(0.05f, fadeIn);
            SetProcess(true);
            return;
        }

        AudioStream? nextStream = LoadStemStream(targetPath);
        if (nextStream == null)
        {
            Log.Warn($"[JourneyActMusicController] Missing stem '{targetPath}'; keeping current state.");
            return;
        }

        // Compute target seek position
        bool sameRouteVertical =
            wasPlayingStem &&
            fg.Playing &&
            _fgRoute == targetRoute &&
            _fgLayerStage is Stage.Combat or Stage.Explore or Stage.Unknown &&
            targetStage is Stage.Combat or Stage.Explore or Stage.Unknown;

        float seekSec;
        float xfadeSec;

        if (sameRouteVertical)
        {
            // EXACT same-beat vertical layer swap (Combat <-> Explore <-> Unknown)!
            seekSec = ReadLiveStreamPositionSec(fg, targetRoute, _fgLayerStage);
            SaveClockFor(targetRoute, targetStage, seekSec);
            xfadeSec = targetStage switch
            {
                Stage.Combat => 0.75f,
                Stage.Explore => 1.65f,
                Stage.Unknown => 1.85f,
                _ => 1.25f,
            };
        }
        else
        {
            // Save outgoing route's live position before switching route or entering/leaving Init!
            SaveForegroundClock();

            if (targetStage == Stage.Init)
            {
                seekSec = WrapCorridorIntro(_savedInitPosSec);
                xfadeSec = wasPlayingStem ? 1.80f : 1.40f;
            }
            else if (targetRoute == RouteKind.Train)
            {
                if (_hasStartedTrain)
                {
                    seekSec = WrapTrainPosition(_savedTrainPosSec);
                }
                else
                {
                    // First time boarding the railway: start at 0.0s to play the unedited 6-bar startup rumble!
                    seekSec = 0f;
                    _hasStartedTrain = true;
                }
                xfadeSec = departingRestSite
                    ? 1.35f
                    : (wasPlayingStem && prevRoute != targetRoute ? 1.80f : (targetStage == Stage.Combat ? 0.90f : 1.40f));
            }
            else
            {
                if (_hasStartedCorridor)
                {
                    seekSec = WrapCorridorPosition(_savedCorridorPosSec);
                }
                else
                {
                    seekSec = 0f;
                    _hasStartedCorridor = true;
                }
                xfadeSec = departingRestSite
                    ? 1.45f
                    : (prevStage == Stage.Init ? 1.45f : (wasPlayingStem && prevRoute != targetRoute ? 1.80f : (targetStage == Stage.Combat ? 0.95f : 1.45f)));
            }
        }

        float maxSeek = ResolveMaxSeekSec(targetRoute, targetStage);
        seekSec = Math.Clamp(seekSec, 0f, maxSeek);

        bool canCrossfadeFromFg = fg.Playing && _curMasterGain > 0.015f;
        if (!canCrossfadeFromFg)
        {
            // Cold start from silence / FMOD / RestSite
            StopDeck(_deckA);
            StopDeck(_deckB);
            _fgDeck = 0;
            _fgPath = targetPath;
            _fgRoute = targetRoute;
            _fgLayerStage = targetStage;
            _xfadeActive = false;
            _xfadeElapsed = 0f;
            _xfadeDuration = 0f;

            _curStageGain = stageGain;
            _curCutoffHz = cutoffHz;
            UpdateBusFilter(force: true);

            AudioStreamPlayer startDeck = _deckA!;
            startDeck.Stream = nextStream;
            startDeck.StreamPaused = false;
            startDeck.VolumeLinear = 0f;
            startDeck.Play(seekSec);

            _curMasterGain = 0f;
            _targetMasterGain = 1.0f;
            _masterFadeSpeed = 1.0f / MathF.Max(0.10f, xfadeSec);
            UpdateAllDeckVolumes();
            SetProcess(true);
            return;
        }

        // Live equal-power A/B crossfade (releases background deck as soon as xfade finishes)
        int nextIdx = 1 - _fgDeck;
        AudioStreamPlayer nextDeck = nextIdx == 0 ? _deckA! : _deckB!;

        // If an earlier xfade was still mid-flight, hard-clear its old background stream first.
        StopDeck(nextDeck);
        nextDeck.Stream = nextStream;
        nextDeck.StreamPaused = false;
        nextDeck.VolumeLinear = 0f;
        nextDeck.Play(seekSec);

        _fgDeck = nextIdx;
        _fgPath = targetPath;
        _fgRoute = targetRoute;
        _fgLayerStage = targetStage;

        _xfadeActive = true;
        _xfadeElapsed = 0f;
        _xfadeDuration = MathF.Max(0.05f, xfadeSec);
        _targetMasterGain = 1.0f;
        _masterFadeSpeed = MathF.Max(_masterFadeSpeed, 1.0f / MathF.Max(0.25f, xfadeSec * 0.7f));

        UpdateAllDeckVolumes();
        SetProcess(true);
    }

    private void FadeOutToStage(Stage nextStage, float durationSec)
    {
        SaveForegroundClock();
        _currentStage = nextStage;
        _targetMasterGain = 0f;
        _masterFadeSpeed = 1.0f / MathF.Max(0.05f, durationSec);

        bool anyPlaying = (_deckA != null && _deckA.Playing) || (_deckB != null && _deckB.Playing);
        if (!anyPlaying || _curMasterGain <= 0.001f)
        {
            _curMasterGain = 0f;
            _xfadeActive = false;
            StopDeck(_deckA);
            StopDeck(_deckB);
            _fgPath = null;
            _fgLayerStage = Stage.Inactive;
            UpdateBusFilter(force: true);
            SetProcess(false);
            return;
        }

        SetProcess(true);
    }

    private void StopImmediate(bool clearFmodSuppressed, bool resetClocks)
    {
        if (!resetClocks)
            SaveForegroundClock();

        _currentStage = Stage.Inactive;
        _xfadeActive = false;
        _xfadeElapsed = 0f;
        _xfadeDuration = 0f;
        _curMasterGain = 0f;
        _targetMasterGain = 0f;
        _curStageGain = 1f;
        _targetStageGain = 1f;
        _curCutoffHz = MaxCutoffHz;
        _targetCutoffHz = MaxCutoffHz;
        _fgPath = null;
        _fgLayerStage = Stage.Inactive;

        StopDeck(_deckA);
        StopDeck(_deckB);
        DrainThreadedPreloads();
        UpdateBusFilter(force: true);

        if (clearFmodSuppressed)
            _fmodActSuppressed = false;
        if (resetClocks)
            ResetRouteClocks();

        SetProcess(false);
    }

    private void ResetRouteClocks()
    {
        _hasExitedInit = false;
        _hasStartedTrain = false;
        _hasStartedCorridor = false;
        _savedTrainPosSec = 0f;
        _savedCorridorPosSec = 0f;
        _savedInitPosSec = 0f;
    }

    public override void _Process(double delta)
    {
        float dt = MathF.Min(0.1f, MathF.Max(0f, (float)delta));
        if (dt <= 0f)
            return;

        bool needsMoreFrames = false;

        // 1. Equal-power A/B vertical or cross-route crossfade
        if (_xfadeActive)
        {
            _xfadeElapsed += dt;
            if (_xfadeElapsed >= _xfadeDuration)
            {
                _xfadeActive = false;
                _xfadeElapsed = _xfadeDuration;
                // Release outgoing stream immediately -> steady state holds <= 1 QOA stream in RAM!
                StopDeck(GetBackgroundDeck());
            }
            else
            {
                needsMoreFrames = true;
            }
        }

        // 2. Stage gain (e.g. Init 0.78x, Treasure 0.94x, Combat/Explore/Unknown 1.00x)
        if (MathF.Abs(_curStageGain - _targetStageGain) > 0.001f)
        {
            _curStageGain = Mathf.MoveToward(_curStageGain, _targetStageGain, _stageGainSpeed * dt);
            needsMoreFrames = true;
        }
        else
        {
            _curStageGain = _targetStageGain;
        }

        // 3. Master fade in/out envelope
        if (MathF.Abs(_curMasterGain - _targetMasterGain) > 0.0005f)
        {
            _curMasterGain = Mathf.MoveToward(_curMasterGain, _targetMasterGain, _masterFadeSpeed * dt);
            needsMoreFrames = true;
        }
        else
        {
            _curMasterGain = _targetMasterGain;
        }

        // 4. Optional bus low-pass filter smoothing
        if (MathF.Abs(_curCutoffHz - _targetCutoffHz) > 2f)
        {
            float t = 1f - MathF.Exp(-4.0f * _cutoffLerpSpeed * dt);
            _curCutoffHz = InterpCutoffLog(_curCutoffHz, _targetCutoffHz, t);
            needsMoreFrames = true;
        }
        else
        {
            _curCutoffHz = _targetCutoffHz;
        }

        // If faded completely to silence, release all streams cleanly.
        if (_targetMasterGain <= 0.0001f && _curMasterGain <= 0.0005f)
        {
            _curMasterGain = 0f;
            _xfadeActive = false;
            StopDeck(_deckA);
            StopDeck(_deckB);
            _fgPath = null;
            _fgLayerStage = Stage.Inactive;
            UpdateBusFilter(force: true);
            SetProcess(false);
            return;
        }

        UpdateBusFilter(force: false);
        UpdateAllDeckVolumes();
        if (!needsMoreFrames)
            SetProcess(false);
    }

    private void UpdateAllDeckVolumes()
    {
        float baseDb = NativeSfxPlayer.ResolveMusicVolumeDb(AuthoredVolumeDb);
        float baseLin = baseDb <= -79.5f ? 0f : Mathf.DbToLinear(baseDb);
        // Smooth perceptual curve on master fade so silence tail vanishes without abrupt shelf
        float masterShaped = _curMasterGain * (0.35f + 0.65f * _curMasterGain);
        float env = baseLin * masterShaped * _curStageGain;

        AudioStreamPlayer? fg = GetForegroundDeck();
        AudioStreamPlayer? bg = GetBackgroundDeck();

        if (_xfadeActive && _xfadeDuration > 0.001f)
        {
            float u = Math.Clamp(_xfadeElapsed / _xfadeDuration, 0f, 1f);
            float fgGain = MathF.Sin(u * 0.5f * MathF.PI);
            float bgGain = MathF.Cos(u * 0.5f * MathF.PI);
            ApplyDeckGain(fg, env * fgGain);
            ApplyDeckGain(bg, env * bgGain);
        }
        else
        {
            ApplyDeckGain(fg, env);
            ApplyDeckGain(bg, 0f);
        }
    }

    private static void ApplyDeckGain(AudioStreamPlayer? player, float linear)
    {
        if (player == null || !IsInstanceValid(player))
            return;

        if (linear <= 0.0001f)
        {
            player.VolumeLinear = 0f;
            player.VolumeDb = -80f;
            return;
        }

        player.VolumeLinear = linear;
    }

    private void EnsureAudioBus()
    {
        int idx = AudioServer.GetBusIndex(BusName);
        if (idx < 0)
        {
            idx = AudioServer.BusCount;
            AudioServer.AddBus(idx);
            AudioServer.SetBusName(idx, BusName);
            AudioServer.SetBusSend(idx, "Master");
        }
        _busIdx = idx;

        int existingCount = AudioServer.GetBusEffectCount(idx);
        for (int i = 0; i < existingCount; i++)
        {
            if (AudioServer.GetBusEffect(idx, i) is AudioEffectLowPassFilter existing)
            {
                _busFilter = existing;
                _filterIdx = i;
                _filterEnabled = AudioServer.IsBusEffectEnabled(idx, i);
                return;
            }
        }

        var lpf = new AudioEffectLowPassFilter
        {
            CutoffHz = MaxCutoffHz,
            Resonance = FilterResonance,
            Db = AudioEffectFilter.FilterDB.Filter12Db,
        };
        AudioServer.AddBusEffect(idx, lpf, 0);
        AudioServer.SetBusEffectEnabled(idx, 0, false);
        _busFilter = lpf;
        _filterIdx = 0;
        _filterEnabled = false;
    }

    private void UpdateBusFilter(bool force)
    {
        if (_busIdx < 0 || _filterIdx < 0 || _busFilter == null)
            return;

        _busFilter.CutoffHz = Math.Clamp(_curCutoffHz, 120f, MaxCutoffHz);
        bool audible = _curMasterGain > 0.001f && ((_deckA?.Playing ?? false) || (_deckB?.Playing ?? false));
        bool shouldEnable = audible && _curCutoffHz < MaxCutoffHz - 2f;
        if (force || shouldEnable != _filterEnabled)
        {
            AudioServer.SetBusEffectEnabled(_busIdx, _filterIdx, shouldEnable);
            _filterEnabled = shouldEnable;
        }
    }

    private static float InterpCutoffLog(float currentHz, float targetHz, float t)
    {
        float c = Math.Clamp(currentHz, 120f, MaxCutoffHz);
        float g = Math.Clamp(targetHz, 120f, MaxCutoffHz);
        float logC = MathF.Log(c);
        float logG = MathF.Log(g);
        return MathF.Exp(logC + (logG - logC) * Math.Clamp(t, 0f, 1f));
    }

    private void EnsureDecks()
    {
        if (_deckA == null || !IsInstanceValid(_deckA))
            _deckA = CreateDeck("JourneyDeckA", 0);
        if (_deckB == null || !IsInstanceValid(_deckB))
            _deckB = CreateDeck("JourneyDeckB", 1);
    }

    private AudioStreamPlayer CreateDeck(string name, int deckIndex)
    {
        var p = new AudioStreamPlayer
        {
            Name = name,
            Bus = BusName,
            VolumeLinear = 0f,
            VolumeDb = -80f,
            ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(p);
        p.Finished += () => OnDeckFinished(deckIndex);
        return p;
    }

    private void OnDeckFinished(int deckIndex)
    {
        // Safety fallback if hardware loop ever hits stream boundary on a weird device driver.
        if (deckIndex != _fgDeck || _targetMasterGain <= 0.001f)
            return;
        AudioStreamPlayer? p = GetForegroundDeck();
        if (p == null || !IsInstanceValid(p) || p.Stream == null)
            return;
        float restartPos = (_fgRoute == RouteKind.Train && _fgLayerStage != Stage.Init) ? TrainIntroSec : 0f;
        p.Play(restartPos);
    }

    private AudioStreamPlayer? GetForegroundDeck() => _fgDeck == 0 ? _deckA : _deckB;
    private AudioStreamPlayer? GetBackgroundDeck() => _fgDeck == 0 ? _deckB : _deckA;

    private static void StopDeck(AudioStreamPlayer? deck)
    {
        if (deck == null || !IsInstanceValid(deck))
            return;
        if (deck.Playing)
            deck.Stop();
        deck.Stream = null;
        deck.VolumeLinear = 0f;
        deck.VolumeDb = -80f;
    }

    private void DrainThreadedPreloads()
    {
        if (_threadedRequestedPaths.Count == 0)
            return;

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
                Log.Debug($"[JourneyActMusicController] Threaded preload drain skipped for {path}: {ex.Message}");
            }
        }

        _threadedRequestedPaths.Clear();
        if (stillInProgress != null)
        {
            foreach (string path in stillInProgress)
                _threadedRequestedPaths.Add(path);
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

            ResourceLoader.ThreadLoadStatus existing = ResourceLoader.LoadThreadedGetStatus(path);
            if (existing == ResourceLoader.ThreadLoadStatus.InProgress ||
                existing == ResourceLoader.ThreadLoadStatus.Loaded)
            {
                _threadedRequestedPaths.Add(path);
                return;
            }

            Error err = ResourceLoader.LoadThreadedRequest(path, "", useSubThreads: false, ResourceLoader.CacheMode.Reuse);
            if (err == Error.Ok)
                _threadedRequestedPaths.Add(path);
        }
        catch (Exception ex)
        {
            Log.Warn($"[JourneyActMusicController] Threaded preload request failed for {path}: {ex.Message}");
        }
    }

    private AudioStream? LoadStemStream(string path)
    {
        if (_threadedRequestedPaths.Remove(path))
        {
            try
            {
                ResourceLoader.ThreadLoadStatus status = ResourceLoader.LoadThreadedGetStatus(path);
                if (status is ResourceLoader.ThreadLoadStatus.Loaded or ResourceLoader.ThreadLoadStatus.InProgress)
                {
                    // Join the in-flight threaded task via LoadThreadedGet instead of falling through to
                    // synchronous ResourceLoader.Load, which can trigger Godot 4.5 Invalid Task ID errors.
                    Resource? res = ResourceLoader.LoadThreadedGet(path);
                    if (res is AudioStream stream && IsInstanceValid(stream))
                        return NativeSfxPlayer.EnsureLoopingMusicStream(stream);
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"[JourneyActMusicController] Threaded consume failed for {path}: {ex.Message}");
            }
        }

        return NativeSfxPlayer.LoadLoopingMusicStream(path);
    }

    private void SaveForegroundClock()
    {
        AudioStreamPlayer? fg = GetForegroundDeck();
        if (fg == null || !IsInstanceValid(fg) || !fg.Playing)
            return;
        if (_fgLayerStage is not (Stage.Init or Stage.Combat or Stage.Explore or Stage.Unknown))
            return;

        float pos = ReadLiveStreamPositionSec(fg, _fgRoute, _fgLayerStage);
        SaveClockFor(_fgRoute, _fgLayerStage, pos);
    }

    private void SaveClockFor(RouteKind route, Stage layerStage, float posSec)
    {
        if (layerStage == Stage.Init)
            _savedInitPosSec = WrapCorridorIntro(posSec);
        else if (route == RouteKind.Train)
            _savedTrainPosSec = WrapTrainPosition(posSec);
        else
            _savedCorridorPosSec = WrapCorridorPosition(posSec);
    }

    private static float ReadLiveStreamPositionSec(AudioStreamPlayer player, RouteKind route, Stage layerStage)
    {
        float raw = player.GetPlaybackPosition() + (float)Math.Max(0.0, AudioServer.GetTimeSinceLastMix());
        if (layerStage == Stage.Init)
            return WrapCorridorIntro(raw);
        return route == RouteKind.Train ? WrapTrainPosition(raw) : WrapCorridorPosition(raw);
    }

    private static float WrapTrainPosition(float posSec)
    {
        if (posSec < 0f)
            return 0f;
        if (posSec < TrainIntroSec)
            return posSec; // Preserve unedited 6-bar locomotive startup intro!
        float inLoop = (posSec - TrainIntroSec) % TrainLoopSec;
        if (inLoop < 0f)
            inLoop += TrainLoopSec;
        return TrainIntroSec + inLoop;
    }

    private static float WrapCorridorPosition(float posSec)
    {
        float w = posSec % CorridorTotalSec;
        return w < 0f ? w + CorridorTotalSec : w;
    }

    private static float WrapCorridorIntro(float posSec)
    {
        float w = posSec % CorridorIntroSec;
        return w < 0f ? w + CorridorIntroSec : w;
    }

    private static float ResolveMaxSeekSec(RouteKind route, Stage layerStage)
    {
        if (layerStage == Stage.Init)
            return CorridorIntroSec - 0.01f;
        return route == RouteKind.Train ? TrainTotalSec - 0.01f : CorridorTotalSec - 0.01f;
    }

    private static string ResolveStemPath(RouteKind route, Stage stage)
    {
        if (stage == Stage.Init)
            return CorridorIntroPath;

        return (route, stage) switch
        {
            (RouteKind.Train, Stage.Combat) => TrainCombatPath,
            (RouteKind.Train, Stage.Unknown) => TrainUnknownPath,
            (RouteKind.Train, _) => TrainExplorePath,
            (RouteKind.Corridor, Stage.Combat) => CorridorCombatPath,
            (RouteKind.Corridor, Stage.Unknown) => CorridorUnknownPath,
            _ => CorridorExplorePath,
        };
    }

    private static RouteKind ResolveRoute(IRunState runState, AbstractRoom? room)
    {
        EnsureIdSets();

        // 1. Explicit CombatRoom encounter classification handles debug spawns, forced corridor
        //    elites on rail nodes, event-injected fights, and disabled train encounter fallbacks.
        if (room is CombatRoom { Encounter: { } encounter })
        {
            if (_trainEncounterIds!.Contains(encounter.Id))
                return RouteKind.Train;
            if (_corridorEncounterIds!.Contains(encounter.Id))
                return RouteKind.Corridor;
        }

        // 2. Explicit EventRoom classification handles debug train events and Ancient room.
        if (room is EventRoom { CanonicalEvent: { } ev })
        {
            if (ev is AncientEventModel)
                return RouteKind.Corridor;
            if (_trainEventIds!.Contains(ev.Id))
                return RouteKind.Train;
        }

        // 3. Canonical JourneyRailwayPlan coordinate rule (mirrors JourneyEncounterRouter &
        //    JourneyCorridorRestSitePatch across live maps, SavedActMap save/load, Interchanges,
        //    Crossroads horizontal side roads, and free-travel relics; Blitz returns null -> Corridor).
        if (runState.CurrentMapCoord is { } coord && runState.Map != null)
        {
            JourneyRailwayPlan? plan = JourneyRailwayPlan.Resolve(runState, runState.Map);
            if (plan != null &&
                ((plan.IsRailStation(coord) && coord.row >= plan.StartRow) || coord == plan.RailBossCoord))
            {
                return RouteKind.Train;
            }
        }

        return RouteKind.Corridor;
    }

    private static void EnsureIdSets()
    {
        if (_trainEncounterIds != null)
            return;

        var trainEnc = new HashSet<ModelId>();
        foreach (EncounterModel e in ThingsJourney.AllTrainRegularEncounters)
            trainEnc.Add(e.Id);
        foreach (EncounterModel e in ThingsJourney.AllTrainEliteEncounters)
            trainEnc.Add(e.Id);
        foreach (EncounterModel e in ThingsJourney.AllRailBossEncounters)
            trainEnc.Add(e.Id);

        var corrEnc = new HashSet<ModelId>();
        foreach (EncounterModel e in ThingsJourney.AllCorridorWeakEncounters)
            corrEnc.Add(e.Id);
        foreach (EncounterModel e in ThingsJourney.AllCorridorRegularEncounters)
            corrEnc.Add(e.Id);
        foreach (EncounterModel e in ThingsJourney.AllCorridorEliteEncounters)
            corrEnc.Add(e.Id);
        foreach (EncounterModel e in ThingsJourney.AllCorridorBossEncounters)
            corrEnc.Add(e.Id);

        var trainEv = new HashSet<ModelId>();
        foreach (EventModel ev in ThingsJourney.AllTrainEvents)
            trainEv.Add(ev.Id);

        _trainEncounterIds = trainEnc;
        _corridorEncounterIds = corrEnc;
        _trainEventIds = trainEv;
    }

    private static bool IsAtRowZeroOrNone(IRunState runState) =>
        runState.CurrentMapCoord is not { } coord || coord.row <= 0;

    private static bool IsCustomOrBossMusicOwning(AbstractRoom? room)
    {
        if (SunAndMoonBossMusicController.IsActive || SunAndMoonBossMusicController.IsPlayingDefeatStinger)
            return true;
        if (ImaginationBeastBossMusicController.IsActive || ImaginationBeastBossMusicController.IsPlayingDefeatStinger)
            return true;
        if (CustomMusicPlayPatch.StartAfterCombatSetup)
            return true;
        if (CustomMusicPlayPatch.IsModMusicTrack(NativeSfxPlayer.ActiveMusicPath))
            return true;
        if (room is CombatRoom { Encounter.HasBgm: true })
            return true;
        return _customEventMusicActive;
    }

    private static bool IsMapScreenVisible()
    {
        NMapScreen? map = NMapScreen.Instance;
        return map != null && GodotObject.IsInstanceValid(map) && map.Visible;
    }

    private static int ComputeVanillaProgressIndex(AbstractRoom? room, bool mapVisible, bool eliteSecondPhase)
    {
        if (room == null)
            return 0;

        bool combatActive = CombatManager.Instance != null && CombatManager.Instance.IsInProgress;
        bool isCombatRoom = room.RoomType is RoomType.Monster or RoomType.Elite or RoomType.Boss;
        if (isCombatRoom && !combatActive)
            return 7; // CombatEnd

        return room.RoomType switch
        {
            RoomType.Monster => 1,
            RoomType.Shop => mapVisible ? 9 : 2,
            RoomType.RestSite => 3,
            RoomType.Event => room is EventRoom { CanonicalEvent: AncientEventModel } ? 0 : 4,
            RoomType.Treasure => 5,
            RoomType.Elite => eliteSecondPhase ? 8 : 6,
            RoomType.Boss => 6,
            _ => 0,
        };
    }

    private void SuppressFmodActMusic(NRunMusicController? controller)
    {
        if (controller == null || !GodotObject.IsInstanceValid(controller))
            return;

        Node? proxy = controller.GetNodeOrNull<Node>("Proxy");
        if (proxy == null || !GodotObject.IsInstanceValid(proxy))
            return;

        // Only stop _musicEv if instantiated; leaves _ambienceEv and loaded Glory banks intact.
        Variant ev = proxy.Get("_musicEv");
        if (ev.VariantType != Variant.Type.Nil && ev.AsGodotObject() != null)
            proxy.Call("stop_music");

        _fmodActSuppressed = true;
    }

    private void RestoreFmodActMusic(NRunMusicController? controller, int progressIndex)
    {
        if (controller == null || !GodotObject.IsInstanceValid(controller))
        {
            _fmodActSuppressed = false;
            return;
        }

        Node? proxy = controller.GetNodeOrNull<Node>("Proxy");
        if (proxy == null || !GodotObject.IsInstanceValid(proxy))
        {
            _fmodActSuppressed = false;
            return;
        }

        Variant ev = proxy.Get("_musicEv");
        bool hasActiveEvent = ev.VariantType != Variant.Type.Nil && ev.AsGodotObject() != null;
        if (!hasActiveEvent)
        {
            string track = proxy.Get("_currentTrack").AsString();
            if (!string.IsNullOrEmpty(track))
                proxy.Call("update_music", track);
        }

        proxy.Call("update_global_parameter", "Progress", progressIndex);
        _fmodActSuppressed = false;
    }
}
