using System;
using System.Threading;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using STS2_Things.Acts;
using STS2_Things.Hooks;

namespace STS2_Things.Audio;

/// <summary>
/// Dedicated BGM controller for Act 3 "The Journey" (<see cref="ThingsJourney"/>) dual rest-site scenes:
/// Coastal Waiting Station (<c>ThingsJourneyRestSite</c>) and Broken Sky-Bridge Corridor
/// (<c>ThingsJourneyCorridorRestSite</c>).
///
/// Refined studio fade-in / fade-out design (v13):
/// - **True perceptual dB-domain <c>InOutSine</c> fading** across <c>[-40 dB .. 0 dB]</c> with a smooth
///   raised-cosine floor ramp (<c>level ∈ [0 .. 0.10]</c>) to exact digital zero — eliminating both rapid
///   initial pop-in and abrupt tail cutoff. Every mid-fade interruption continues smoothly from the exact
///   live level with proportional duration scaling (<c>C⁰</c>-continuous, zero volume jumps).
/// - **Synchronized entry fade-in**: sends FMOD <c>Progress = 3</c> (<c>Rest</c>) so the previous room's
///   native reverb tail decays smoothly for <c>0.55 s</c> before stopping <c>_musicEv</c> (always keeping
///   <c>_ambienceEv</c> and native campfire crackle untouched), while the acoustic guitar blossoms from
///   exact digital silence (<c>-80 dB / 0 linear</c>) across <c>2.20 s</c> (Normal) / <c>1.45 s</c> (Fast)
///   / <c>1.10 s</c> (Instant).
/// - **Synchronized exit fade-out**: hooks <see cref="RunManager.FadeOut"/> so the instant the player picks
///   the next map node and the visual screen transition begins (<c>1.10 s</c> Normal / <c>0.60 s</c> Fast),
///   the music recedes immediately (<c>1.35 s</c> Normal -> <c>-40.7 dB</c> by full black, <c>0.95 s</c> Fast,
///   <c>0.85 s</c> Instant) with a same-room bounce guard so stray <c>UpdateTrack</c> calls cannot restart it.
/// - **Clash-free native FMOD handover**: if entering a normal subsequent room while the guitar is still
///   above <c>-24 dB</c> (Fast/Instant mode or direct room jump without <c>FadeOut</c>), native Act FMOD
///   restoration waits cleanly (up to <c>0.55 s</c>) until the guitar crosses below <c>-24 dB</c>. Entering
///   a custom-BGM Boss (Sun &amp; Moon, Imagination Beast), silent victory room, or act change immediately
///   cancels any pending restore so native FMOD never bleeds underneath.
/// - **Soft exit on Save &amp; Quit / Abandon** (<c>0.55 s</c> fade-out instead of a hard click) while freeing
///   the <see cref="AudioStream"/> immediately upon reaching silence (zero lingering RAM outside rest sites).
/// - Pure presentation: never touches gameplay RNG, combat simulation, or saves.
/// </summary>
public sealed partial class JourneyRestSiteMusicController : Node
{
    public const string TrackPath = "res://music/journey/journey_rest_site_theme.wav";
    public const string StationBgNodeName = "ThingsJourneyRestSite";
    public const string CorridorBgNodeName = JourneyCorridorRestSitePatch.CorridorBgNodeName;

    // WAV is mastered to -21.50 LUFS (pure uniform linear gain, zero limiting).
    // -4.5 dB authored gain aligns lit campfire playback to ~-26.0 LUFS (calm & clear beneath SFX/crackle).
    public const float DefaultAuthoredVolumeDb = -4.5f;

    // Perceptual dB fade mapping constants:
    //   level = 0.00        -> exact 0.0 linear (-inf dB)
    //   level ∈ (0, 0.10)   -> raised-cosine micro-ramp to -40 dB (zero click/step on start & stop)
    //   level ∈ [0.10, 1.0] -> uniform dB span [-40.0 dB .. 0.0 dB]
    public const float FadeFloorDb = -40.0f;
    public const float FadeFloorRampSplit = 0.10f;
    public const float LitTargetGain = 1.0f;
    // Exact normalized level producing -3.5000 dB relative to lit playback (~-29.5 LUFS under moonlight).
    public const float ExtinguishedTargetGain =
        FadeFloorRampSplit + (1f - FadeFloorRampSplit) * (1f - 3.5f / -FadeFloorDb); // 0.92125f
    // Native FMOD handover threshold (-24.0 dB relative to lit playback) preventing exit overlap clashes.
    public const float FmodRestoreHandoverLevel =
        FadeFloorRampSplit + (1f - FadeFloorRampSplit) * (1f - 24.0f / -FadeFloorDb); // 0.46000f

    public const float FadeInNormalSec = 2.20f;
    public const float FadeInFastSec = 1.45f;
    public const float FadeInInstantSec = 1.10f;
    public const float ExitFadeNormalSec = 1.35f;
    public const float ExitFadeFastSec = 0.95f;
    public const float ExitFadeInstantSec = 0.85f;
    public const float DirectExitFadeSec = 1.20f;
    public const float ExtinguishDuckDurationSec = 2.30f;
    public const float YieldCustomFadeSec = 0.80f;
    public const float ToggleOffFadeSec = 0.65f;
    public const float RunStopFadeOutSec = 0.55f;
    public const float FmodSuppressDelaySec = 0.55f;
    public const float FmodRestoreMaxWaitSec = 0.55f;
    private const float MinSegmentDurationSec = 0.12f;

    private const string NodeName = "ThingsJourneyRestSiteMusicController";
    private const string RoomHookMetaKey = "sts2_things_journey_music_hooked";

    private static readonly AccessTools.FieldRef<NRunMusicController, string?>? RunMusicCurrentTrackRef =
        TryCreateFieldRef<NRunMusicController, string?>("_currentTrack");

    private static JourneyRestSiteMusicController? _instance;
    private static bool _customEventMusicActive;
    private static bool _eliteSecondPhase;
    private static bool _campfireLit = true;
    private static bool _syncScheduled;
    private static NRunMusicController? _pendingSyncController;
    private static int _stopGeneration;
    private static int _syncGeneration;

    private AudioStreamPlayer? _player;
    private bool _active;
    private bool _fmodActSuppressed;

    // Fade envelope state (normalized perceptual loudness level in [0, 1]).
    private float _curLevel;
    private float _fadeStartLevel;
    private float _fadeTargetLevel;
    private float _fadeElapsed;
    private float _fadeDuration;
    private bool _isFading;

    // Prevents stray UpdateTrack calls on the departing room from re-inflating an active FadeOut.
    private bool _leavingViaFadeOut;
    private WeakReference<NRestSiteRoom>? _leavingRoomRef;

    // Delayed FMOD stop on entry (lets previous room's Progress=3 tail decay cleanly for 0.55 s).
    private bool _pendingFmodSuppress;
    private float _fmodSuppressRemainingSec;
    private WeakReference<NRunMusicController>? _suppressControllerRef;

    // Delayed FMOD restore on exit (prevents Glory FMOD from slamming on top of a fading guitar in Fast/Instant mode).
    private bool _pendingFmodRestore;
    private float _fmodRestoreElapsedSec;
    private int _pendingFmodRestoreProgress;
    private WeakReference<NRunMusicController>? _restoreControllerRef;

    public static bool IsActive => _instance != null && IsInstanceValid(_instance) && _instance._active;
    public static float CurrentTargetGain => _instance != null && IsInstanceValid(_instance) ? _instance._fadeTargetLevel : 0f;
    public static float CurrentLevel => _instance != null && IsInstanceValid(_instance) ? _instance._curLevel : 0f;
    public static bool IsCampfireLit => _campfireLit;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        EnsurePlayer();
        SetProcess(false);
    }

    public override void _ExitTree()
    {
        StopImmediate(clearFmodSuppressed: true);
        if (ReferenceEquals(_instance, this))
            _instance = null;
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        if (dt <= 0f)
            return;

        if (_isFading)
        {
            _fadeElapsed += dt;
            float u = _fadeDuration > 0.0001f ? Math.Clamp(_fadeElapsed / _fadeDuration, 0f, 1f) : 1f;
            float eased = EaseInOutSine(u);
            _curLevel = _fadeStartLevel + (_fadeTargetLevel - _fadeStartLevel) * eased;

            if (u >= 1f || MathF.Abs(_curLevel - _fadeTargetLevel) <= 0.0003f)
            {
                _curLevel = _fadeTargetLevel;
                _isFading = false;
                if (!_active && _curLevel <= 0.0003f)
                {
                    _curLevel = 0f;
                    ReleaseStream();
                }
            }

            ApplyOutputVolume();
        }

        if (_pendingFmodSuppress)
        {
            _fmodSuppressRemainingSec -= dt;
            if (_fmodSuppressRemainingSec <= 0f)
            {
                _pendingFmodSuppress = false;
                if (_active)
                {
                    NRunMusicController? ctrl = ResolveLiveController(_suppressControllerRef);
                    ExecuteSuppressFmodActMusic(ctrl);
                }
                _suppressControllerRef = null;
            }
        }

        if (_pendingFmodRestore)
        {
            _fmodRestoreElapsedSec += dt;
            bool guitarQuietEnough = _curLevel <= FmodRestoreHandoverLevel;
            bool waitExpired = _fmodRestoreElapsedSec >= FmodRestoreMaxWaitSec;
            if (guitarQuietEnough || waitExpired)
            {
                int progress = _pendingFmodRestoreProgress;
                NRunMusicController? ctrl = ResolveLiveController(_restoreControllerRef);
                CancelPendingFmodRestore();
                if (!_active && _fmodActSuppressed && !DoesCustomMusicOwnPlayback())
                    RestoreFmodActMusic(ctrl, progress);
            }
        }

        if (!_isFading && !_pendingFmodSuppress && !_pendingFmodRestore)
            SetProcess(false);
    }

    // =========================================================================
    // Pure, deterministic policy & fade helpers (verified by native probe)
    // =========================================================================

    public static float EaseInOutSine(float u)
    {
        float clamped = Math.Clamp(u, 0f, 1f);
        return 0.5f - 0.5f * MathF.Cos(MathF.PI * clamped);
    }

    /// <summary>
    /// Converts a normalized perceptual loudness level (<c>0..1</c>) to linear amplitude using a uniform
    /// <c>[-40 dB .. 0 dB]</c> span plus a raised-cosine micro-ramp across <c>[0 .. 0.10]</c> to exact <c>0</c>.
    /// </summary>
    public static float ShapeFadeGain(float level)
    {
        float l = Math.Clamp(level, 0f, 1f);
        if (l <= 0f)
            return 0f;
        if (l >= 1f)
            return 1f;

        float floorLinear = Mathf.DbToLinear(FadeFloorDb);
        if (l < FadeFloorRampSplit)
        {
            float r = l / FadeFloorRampSplit;
            return floorLinear * (0.5f - 0.5f * MathF.Cos(MathF.PI * r));
        }

        float t = (l - FadeFloorRampSplit) / (1f - FadeFloorRampSplit);
        float db = FadeFloorDb * (1f - t);
        return Mathf.DbToLinear(db);
    }

    public static float ResolveFadeInDuration(FastModeType fastMode) => fastMode switch
    {
        FastModeType.Fast => FadeInFastSec,
        FastModeType.Instant => FadeInInstantSec,
        _ => FadeInNormalSec,
    };

    public static float ResolveExitFadeOutDuration(FastModeType fastMode) => fastMode switch
    {
        FastModeType.Fast => ExitFadeFastSec,
        FastModeType.Instant => ExitFadeInstantSec,
        _ => ExitFadeNormalSec,
    };

    public static float ScaleSegmentDuration(float currentLevel, float targetLevel, float fullRangeDuration)
    {
        float delta = MathF.Abs(targetLevel - currentLevel);
        if (delta <= 0.0005f || fullRangeDuration <= 0f)
            return 0f;
        return Math.Max(MinSegmentDurationSec, fullRangeDuration * Math.Clamp(delta, 0f, 1f));
    }

    public static bool HasJourneyRestSiteBackground(NRestSiteRoom? room)
    {
        if (room == null || !GodotObject.IsInstanceValid(room))
            return false;

        Control? bgContainer = room.GetNodeOrNull<Control>("BgContainer");
        if (bgContainer == null || !GodotObject.IsInstanceValid(bgContainer))
            return false;

        Control? corridor = bgContainer.GetNodeOrNull<Control>(CorridorBgNodeName);
        if (corridor != null && GodotObject.IsInstanceValid(corridor))
            return true;

        Control? station = bgContainer.GetNodeOrNull<Control>(StationBgNodeName);
        return station != null && GodotObject.IsInstanceValid(station);
    }

    public static bool ShouldPlayForScene(
        bool isJourneyAct,
        bool isRestSiteRoom,
        bool hasMountedRestSiteRoom,
        bool hasJourneyBg,
        bool customBgmEnabled,
        bool customEventMusicActive)
    {
        if (!customBgmEnabled || customEventMusicActive || !isRestSiteRoom)
            return false;

        return hasMountedRestSiteRoom ? hasJourneyBg : isJourneyAct;
    }

    public static float ResolveActiveTargetGain(bool campfireLit) =>
        campfireLit ? LitTargetGain : ExtinguishedTargetGain;

    public static bool ShouldRestoreNativeActMusic(AbstractRoom? nextRoom, bool customMusicOwnsPlayback)
    {
        if (customMusicOwnsPlayback || nextRoom == null || nextRoom.IsVictoryRoom || nextRoom is MapRoom)
            return false;

        if (nextRoom is CombatRoom { Encounter.HasBgm: true })
            return false;

        return true;
    }

    public static int ComputeNativeProgressIndex(AbstractRoom? room, bool eliteSecondPhase, bool mapVisible)
    {
        if (room == null)
            return 0;
        if (room.RoomType.IsCombatRoom() && !CombatManager.Instance.IsInProgress)
            return 7; // CombatEnd
        return room.RoomType switch
        {
            RoomType.Shop => mapVisible ? 9 : 2,
            RoomType.RestSite => 3,
            RoomType.Treasure => 5,
            RoomType.Monster => 1,
            RoomType.Event => room is EventRoom er && er.CanonicalEvent is AncientEventModel ? 0 : 4,
            RoomType.Elite => eliteSecondPhase ? 8 : 6,
            RoomType.Boss => 6,
            _ => 0,
        };
    }

    /// <summary>
    /// Simulates a single fade envelope segment at a fixed frame rate (used by native probe contracts
    /// to verify monotonicity, smoothness, zero pop-in/cutoff, and handover timing deterministically).
    /// </summary>
    public static float[] SampleFadeSegmentLinear(float startLevel, float targetLevel, float durationSec, int steps)
    {
        int count = Math.Max(2, steps);
        float[] result = new float[count];
        for (int i = 0; i < count; i++)
        {
            float u = durationSec <= 0.0001f ? 1f : (float)i / (count - 1);
            float lvl = startLevel + (targetLevel - startLevel) * EaseInOutSine(u);
            result[i] = ShapeFadeGain(lvl);
        }
        return result;
    }

    // =========================================================================
    // Lifecycle entry points wired from music, rest-site & room-fade hooks
    // =========================================================================

    internal static void NotifyRoomFadeOutStarted()
    {
        if (NonInteractiveMode.IsActive)
            return;
        if (_instance == null || !IsInstanceValid(_instance))
            return;
        if (!_instance._active && _instance._curLevel <= 0.0005f)
            return;

        // Only trigger early departure fade-out while currently inside a RestSiteRoom.
        IRunState? state = RunManager.Instance?.DebugOnlyGetState();
        if (state?.CurrentRoom is not RestSiteRoom)
            return;

        NRestSiteRoom? currentRoom = NRestSiteRoom.Instance;
        FastModeType fastMode = GetCurrentFastMode();
        float duration = ResolveExitFadeOutDuration(fastMode);

        void Begin()
        {
            if (_instance == null || !IsInstanceValid(_instance))
                return;
            _instance._active = false;
            _instance.CancelPendingFmodSuppress();
            _instance._leavingViaFadeOut = true;
            _instance._leavingRoomRef = currentRoom != null && GodotObject.IsInstanceValid(currentRoom)
                ? new WeakReference<NRestSiteRoom>(currentRoom)
                : null;
            _instance.StartFade(0f, duration, scaleByDelta: true, preserveExistingIfSameTarget: true);
        }

        if (NGame.IsMainThread())
            Begin();
        else
            Callable.From(Begin).CallDeferred();
    }

    internal static void NotifyRestSiteReady(NRestSiteRoom room, bool campfireLit)
    {
        if (NonInteractiveMode.IsActive || room == null || !GodotObject.IsInstanceValid(room))
            return;
        if (!IsLiveRunRestSiteRoom(room) || !HasJourneyRestSiteBackground(room))
            return;

        if (!room.HasMeta(RoomHookMetaKey))
        {
            room.SetMeta(RoomHookMetaKey, true);
            room.TreeExiting += () => NotifyRestSiteExiting(room);
        }

        if (_instance != null && IsInstanceValid(_instance) && !_instance.IsSameLeavingRoom(room))
            _instance.ClearLeavingGuard();

        _campfireLit = campfireLit;
        SyncWithCurrentRun(NRunMusicController.Instance);
    }

    internal static void SyncCampfireLitState(NRestSiteRoom? room, bool lit)
    {
        if (NonInteractiveMode.IsActive)
            return;
        if (room != null && !IsLiveRunRestSiteRoom(room))
            return;

        _campfireLit = lit;
        if (_instance == null || !IsInstanceValid(_instance) || !_instance._active || _instance._leavingViaFadeOut)
            return;

        float target = ResolveActiveTargetGain(lit);
        // Full 2.30 s calm moonlight duck across the small 1.0 -> 0.92125 (-3.5 dB) transition;
        // do NOT shrink by delta so the extinguish duck breathes serenely.
        _instance.StartFade(target, ExtinguishDuckDurationSec, scaleByDelta: false, preserveExistingIfSameTarget: true);
    }

    internal static void NotifyRestSiteExiting(NRestSiteRoom room)
    {
        if (NonInteractiveMode.IsActive)
            return;
        if (_instance == null || !IsInstanceValid(_instance))
            return;
        if (NRestSiteRoom.Instance != null &&
            GodotObject.IsInstanceValid(NRestSiteRoom.Instance) &&
            !ReferenceEquals(room, NRestSiteRoom.Instance))
            return;

        // If RunManager.FadeOut() already started fading this room out, keep that exact curve rolling!
        if (_instance._active || (_instance._curLevel > 0.0005f && _instance._fadeTargetLevel > 0.0005f))
        {
            _instance._active = false;
            _instance.CancelPendingFmodSuppress();
            _instance.StartFade(0f, DirectExitFadeSec, scaleByDelta: true, preserveExistingIfSameTarget: true);
        }
    }

    internal static void SyncWithCurrentRun(NRunMusicController? controller)
    {
        if (NonInteractiveMode.IsActive)
            return;

        int gen = Interlocked.Increment(ref _stopGeneration);
        Volatile.Write(ref _syncGeneration, gen);

        if (controller != null && GodotObject.IsInstanceValid(controller))
            _pendingSyncController = controller;

        if (_syncScheduled)
            return;

        _syncScheduled = true;
        Callable.From(() =>
        {
            NRunMusicController? pending = _pendingSyncController;
            _pendingSyncController = null;
            _syncScheduled = false;
            if (Volatile.Read(ref _stopGeneration) != Volatile.Read(ref _syncGeneration))
                return;

            try
            {
                NRunMusicController? target = pending != null && GodotObject.IsInstanceValid(pending)
                    ? pending
                    : NRunMusicController.Instance;
                SyncOnMainThread(target);
            }
            catch (Exception ex)
            {
                Log.Warn($"[JourneyRestSiteMusicController] Sync error: {ex.Message}");
            }
        }).CallDeferred();
    }

    internal static void NotifyActMusicUpdated(NRunMusicController? controller)
    {
        _customEventMusicActive = false;
        _eliteSecondPhase = false;
        if (_instance != null && IsInstanceValid(_instance))
        {
            _instance._fmodActSuppressed = false;
            _instance.CancelPendingFmodRestore();
            _instance.CancelPendingFmodSuppress();
        }
        SyncWithCurrentRun(controller ?? NRunMusicController.Instance);
    }

    internal static void NotifyCustomMusicStarted(string? customMusic)
    {
        if (NonInteractiveMode.IsActive || string.IsNullOrEmpty(customMusic))
            return;

        bool isModTrack = CustomMusicPlayPatch.IsModMusicTrack(customMusic);
        if (isModTrack && !ModMusicPolicy.Enabled)
            return;

        _customEventMusicActive = true;
        if (_instance != null && IsInstanceValid(_instance))
        {
            // Custom music now owns FMOD state; never revive native Act music over it.
            _instance._fmodActSuppressed = false;
            _instance.CancelPendingFmodRestore();
            _instance.CancelPendingFmodSuppress();
            if (_instance._active || _instance._curLevel > 0.0005f)
            {
                _instance._active = false;
                _instance.StartFade(0f, YieldCustomFadeSec, scaleByDelta: true, preserveExistingIfSameTarget: false);
            }
        }
    }

    internal static void NotifyCustomMusicStopped(NRunMusicController? controller = null)
    {
        _customEventMusicActive = false;
        SyncWithCurrentRun(controller ?? NRunMusicController.Instance);
    }

    internal static void NotifyEliteSecondPhase()
    {
        _eliteSecondPhase = true;
    }

    internal static void RefreshVolume()
    {
        if (NonInteractiveMode.IsActive)
            return;
        if (_instance != null && IsInstanceValid(_instance) && (_instance._active || _instance._curLevel > 0.0005f))
            _instance.ApplyOutputVolume();
    }

    internal static void NotifyRunMusicStopped()
    {
        _customEventMusicActive = false;
        _eliteSecondPhase = false;
        _campfireLit = true;
        int stopGen = Interlocked.Increment(ref _stopGeneration);
        if (NonInteractiveMode.IsActive)
            return;

        Callable.From(() =>
        {
            if (stopGen != Volatile.Read(ref _stopGeneration))
                return;
            try
            {
                if (_instance != null && IsInstanceValid(_instance))
                    _instance.BeginSoftStopForRunEnd();
            }
            catch (Exception ex)
            {
                Log.Warn($"[JourneyRestSiteMusicController] Stop error: {ex.Message}");
            }
        }).CallDeferred();
    }

    // =========================================================================
    // Internal playback, fade engine & FMOD handover
    // =========================================================================

    private static FastModeType GetCurrentFastMode() =>
        SaveManager.Instance?.PrefsSave?.FastMode ?? FastModeType.Normal;

    private static bool DoesCustomMusicOwnPlayback() =>
        _customEventMusicActive ||
        CustomMusicPlayPatch.StartAfterCombatSetup ||
        CustomMusicPlayPatch.SuppressedNativeTrackForModMusic ||
        SunAndMoonBossMusicController.IsActive ||
        ImaginationBeastBossMusicController.IsActive ||
        CustomMusicPlayPatch.IsModMusicTrack(NativeSfxPlayer.ActiveMusicPath);

    private static bool IsLiveRunRestSiteRoom(NRestSiteRoom room)
    {
        if (NRun.Instance == null || !GodotObject.IsInstanceValid(NRun.Instance))
            return false;
        NRestSiteRoom? current = NRestSiteRoom.Instance;
        return current != null && GodotObject.IsInstanceValid(current) && ReferenceEquals(room, current);
    }

    private static NRunMusicController? ResolveLiveController(WeakReference<NRunMusicController>? weakRef)
    {
        if (weakRef != null && weakRef.TryGetTarget(out NRunMusicController? cached) && GodotObject.IsInstanceValid(cached))
            return cached;
        NRunMusicController? live = NRunMusicController.Instance;
        return live != null && GodotObject.IsInstanceValid(live) ? live : null;
    }

    private static JourneyRestSiteMusicController? EnsureInstance()
    {
        if (_instance != null && IsInstanceValid(_instance) && _instance.IsInsideTree())
            return _instance;

        if (Engine.GetMainLoop() is not SceneTree { Root: { } root } || !GodotObject.IsInstanceValid(root))
            return null;

        var existing = root.GetNodeOrNull<JourneyRestSiteMusicController>(NodeName);
        if (existing != null && IsInstanceValid(existing))
        {
            _instance = existing;
            _instance.EnsurePlayer();
            return _instance;
        }

        var created = new JourneyRestSiteMusicController { Name = NodeName };
        root.AddChild(created);
        _instance = created;
        created.EnsurePlayer();
        return created;
    }

    private bool IsSameLeavingRoom(NRestSiteRoom? room)
    {
        if (!_leavingViaFadeOut)
            return false;
        if (room == null || _leavingRoomRef == null)
            return false;
        return _leavingRoomRef.TryGetTarget(out NRestSiteRoom? leaving) && ReferenceEquals(leaving, room);
    }

    private void ClearLeavingGuard()
    {
        _leavingViaFadeOut = false;
        _leavingRoomRef = null;
    }

    private static void SyncOnMainThread(NRunMusicController? controller)
    {
        if (controller == null || !GodotObject.IsInstanceValid(controller))
        {
            NRunMusicController? live = NRunMusicController.Instance;
            controller = live != null && GodotObject.IsInstanceValid(live) ? live : null;
        }

        IRunState? runState = RunManager.Instance?.DebugOnlyGetState();
        AbstractRoom? currentRoom = runState?.CurrentRoom;
        if (currentRoom is not CombatRoom { RoomType: RoomType.Elite })
            _eliteSecondPhase = false;

        bool isJourneyAct = runState?.Act is ThingsJourney;
        bool isRestSiteRoom = currentRoom is RestSiteRoom;
        NRestSiteRoom? liveRoom = NRestSiteRoom.Instance;
        bool hasMountedRoom = liveRoom != null && GodotObject.IsInstanceValid(liveRoom) && liveRoom.IsInsideTree();
        bool hasJourneyBg = hasMountedRoom && HasJourneyRestSiteBackground(liveRoom);

        if (_instance != null && IsInstanceValid(_instance))
        {
            if (!isRestSiteRoom || (hasMountedRoom && !_instance.IsSameLeavingRoom(liveRoom)))
                _instance.ClearLeavingGuard();
            else if (_instance._leavingViaFadeOut && isRestSiteRoom && _instance.IsSameLeavingRoom(liveRoom))
                return; // Keep departure FadeOut rolling smoothly without bouncing back up!
        }

        bool shouldPlay = ShouldPlayForScene(
            isJourneyAct: isJourneyAct,
            isRestSiteRoom: isRestSiteRoom,
            hasMountedRestSiteRoom: hasMountedRoom,
            hasJourneyBg: hasJourneyBg,
            customBgmEnabled: ModMusicPolicy.Enabled,
            customEventMusicActive: _customEventMusicActive);

        if (shouldPlay)
        {
            JourneyRestSiteMusicController? inst = EnsureInstance();
            inst?.ActivateForRestSite(controller, liveRoom);
            return;
        }

        if (_instance != null && IsInstanceValid(_instance))
        {
            bool customOwnsPlayback = DoesCustomMusicOwnPlayback();
            bool shouldRestoreFmod =
                _instance._fmodActSuppressed &&
                runState != null &&
                !(runState.Act is ThingsDepths && ModMusicPolicy.Enabled) &&
                !(runState.Act is ThingsJourney && ModMusicPolicy.Enabled) &&
                ShouldRestoreNativeActMusic(currentRoom, customOwnsPlayback);

            float fadeDuration = !ModMusicPolicy.Enabled
                ? ToggleOffFadeSec
                : customOwnsPlayback
                    ? YieldCustomFadeSec
                    : DirectExitFadeSec;

            _instance.TransitionToInactive(controller, shouldRestoreFmod, currentRoom, fadeDuration, customOwnsPlayback);
        }
    }

    private void EnsurePlayer()
    {
        if (_player != null && IsInstanceValid(_player))
            return;

        _player = new AudioStreamPlayer
        {
            Name = "JourneyRestSiteBgmPlayer",
            Bus = "Master",
            VolumeDb = -80f,
            VolumeLinear = 0f,
            ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(_player);
        _player.Finished += () =>
        {
            if (_player != null && IsInstanceValid(_player) && _active && _fadeTargetLevel > 0.001f)
            {
                ApplyOutputVolume();
                _player.Play();
            }
        };
    }

    private void ActivateForRestSite(NRunMusicController? controller, NRestSiteRoom? liveRoom)
    {
        EnsurePlayer();
        if (_player == null || !IsInstanceValid(_player))
            return;

        CancelPendingFmodRestore();
        ClearLeavingGuard();

        bool wasInactive = !_active;
        if (wasInactive && liveRoom != null && IsInstanceValid(liveRoom))
            _campfireLit = JourneyRestSiteExtinguishPatch.IsLightingVisible(liveRoom);

        bool alreadyPlaying = _player.Stream != null && _player.Playing && !_player.StreamPaused;
        if (!alreadyPlaying)
        {
            AudioStream? stream = _player.Stream ?? NativeSfxPlayer.LoadLoopingMusicStream(TrackPath);
            if (stream == null || !GodotObject.IsInstanceValid(stream))
            {
                Log.Warn($"[JourneyRestSiteMusicController] Could not load rest-site BGM stream: {TrackPath}");
                return;
            }

            _curLevel = 0f;
            _player.VolumeDb = -80f;
            _player.VolumeLinear = 0f;
            _player.Stream = stream;
            _player.StreamPaused = false;
            _player.Play(0f);
        }

        // Let the previous room's native FMOD music tail decay smoothly via Progress=3 (Rest) for 0.55 s
        // before stopping _musicEv; leaves _ambienceEv and native campfire crackle completely intact.
        ScheduleSuppressFmodActMusic(controller);

        _active = true;
        float target = ResolveActiveTargetGain(_campfireLit);
        if (wasInactive)
        {
            float fadeInDur = ResolveFadeInDuration(GetCurrentFastMode());
            StartFade(target, fadeInDur, scaleByDelta: true, preserveExistingIfSameTarget: true);
        }
        else if (MathF.Abs(_fadeTargetLevel - target) > 0.0005f)
        {
            StartFade(target, ExtinguishDuckDurationSec, scaleByDelta: false, preserveExistingIfSameTarget: true);
        }
    }

    private void TransitionToInactive(
        NRunMusicController? controller,
        bool restoreNativeActMusic,
        AbstractRoom? nextRoom,
        float fadeDuration,
        bool forceNewFasterFade)
    {
        _active = false;
        CancelPendingFmodSuppress();

        if (restoreNativeActMusic)
        {
            bool mapVisible = NMapScreen.Instance != null &&
                              GodotObject.IsInstanceValid(NMapScreen.Instance) &&
                              NMapScreen.Instance.IsVisible();
            int progress = ComputeNativeProgressIndex(nextRoom, _eliteSecondPhase, mapVisible);
            if (_curLevel <= FmodRestoreHandoverLevel)
            {
                CancelPendingFmodRestore();
                RestoreFmodActMusic(controller, progress);
            }
            else
            {
                // Hold native FMOD restore briefly until the guitar recedes below -24 dB (zero clash!).
                _pendingFmodRestore = true;
                _fmodRestoreElapsedSec = 0f;
                _pendingFmodRestoreProgress = progress;
                _restoreControllerRef = controller != null && GodotObject.IsInstanceValid(controller)
                    ? new WeakReference<NRunMusicController>(controller)
                    : null;
                SetProcess(true);
            }
        }
        else if (_fmodActSuppressed && nextRoom != null && nextRoom is not MapRoom)
        {
            CancelPendingFmodRestore();
            _fmodActSuppressed = false;
        }

        if (_curLevel <= 0.0005f)
        {
            _curLevel = 0f;
            _fadeTargetLevel = 0f;
            _isFading = false;
            ReleaseStream();
            if (!_pendingFmodRestore)
                SetProcess(false);
        }
        else
        {
            StartFade(0f, fadeDuration, scaleByDelta: true, preserveExistingIfSameTarget: !forceNewFasterFade);
        }
    }

    private void BeginSoftStopForRunEnd()
    {
        _active = false;
        _fmodActSuppressed = false;
        ClearLeavingGuard();
        CancelPendingFmodSuppress();
        CancelPendingFmodRestore();

        if (_curLevel <= 0.0005f || !IsInsideTree())
        {
            StopImmediate(clearFmodSuppressed: true);
            return;
        }

        StartFade(0f, RunStopFadeOutSec, scaleByDelta: true, preserveExistingIfSameTarget: false);
    }

    private void StartFade(
        float targetLevel,
        float durationSec,
        bool scaleByDelta,
        bool preserveExistingIfSameTarget)
    {
        float clampedTarget = Math.Clamp(targetLevel, 0f, 1f);
        float computedDur = scaleByDelta
            ? ScaleSegmentDuration(_curLevel, clampedTarget, durationSec)
            : Math.Max(MinSegmentDurationSec, durationSec);

        if (preserveExistingIfSameTarget &&
            _isFading &&
            MathF.Abs(_fadeTargetLevel - clampedTarget) <= 0.0005f)
        {
            float remaining = Math.Max(0f, _fadeDuration - _fadeElapsed);
            if (remaining <= computedDur + 0.05f)
                return;
        }

        if (MathF.Abs(_curLevel - clampedTarget) <= 0.0003f || computedDur <= 0.0001f)
        {
            _curLevel = clampedTarget;
            _fadeStartLevel = clampedTarget;
            _fadeTargetLevel = clampedTarget;
            _fadeElapsed = 0f;
            _fadeDuration = 0f;
            _isFading = false;
            if (!_active && _curLevel <= 0.0003f)
            {
                _curLevel = 0f;
                ReleaseStream();
            }
            ApplyOutputVolume();
            return;
        }

        _fadeStartLevel = _curLevel;
        _fadeTargetLevel = clampedTarget;
        _fadeElapsed = 0f;
        _fadeDuration = computedDur;
        _isFading = true;
        SetProcess(true);
    }

    private void StopImmediate(bool clearFmodSuppressed)
    {
        _active = false;
        _isFading = false;
        _curLevel = 0f;
        _fadeStartLevel = 0f;
        _fadeTargetLevel = 0f;
        _fadeElapsed = 0f;
        _fadeDuration = 0f;
        ClearLeavingGuard();
        CancelPendingFmodSuppress();
        CancelPendingFmodRestore();
        if (clearFmodSuppressed)
            _fmodActSuppressed = false;
        ReleaseStream();
        SetProcess(false);
    }

    private void ReleaseStream()
    {
        if (_player == null || !IsInstanceValid(_player))
            return;

        _player.VolumeDb = -80f;
        _player.VolumeLinear = 0f;
        if (_player.Playing)
            _player.Stop();
        _player.StreamPaused = false;
        _player.Stream = null;
    }

    private void ApplyOutputVolume()
    {
        if (_player == null || !IsInstanceValid(_player))
            return;

        if (_curLevel <= 0.0003f)
        {
            _player.VolumeDb = -80f;
            _player.VolumeLinear = 0f;
            return;
        }

        float baseDb = NativeSfxPlayer.ResolveMusicVolumeDb(DefaultAuthoredVolumeDb);
        if (baseDb <= -79.5f)
        {
            _player.VolumeDb = -80f;
            _player.VolumeLinear = 0f;
            return;
        }

        float shaped = ShapeFadeGain(_curLevel);
        float linear = Math.Max(0f, Mathf.DbToLinear(baseDb) * shaped);
        if (linear <= 0.00001f)
        {
            _player.VolumeDb = -80f;
            _player.VolumeLinear = 0f;
            return;
        }

        _player.VolumeLinear = linear;
    }

    private void ScheduleSuppressFmodActMusic(NRunMusicController? controller)
    {
        if (_fmodActSuppressed || _pendingFmodSuppress)
            return;
        if (controller == null || !GodotObject.IsInstanceValid(controller))
            return;

        Node? proxy = controller.GetNodeOrNull<Node>("Proxy");
        if (proxy == null || !GodotObject.IsInstanceValid(proxy))
            return;

        Variant ev = proxy.Get("_musicEv");
        if (ev.VariantType == Variant.Type.Nil || ev.AsGodotObject() == null)
        {
            _fmodActSuppressed = true;
            return;
        }

        // First nudge native FMOD into Progress=3 (Rest) so its reverb tail fades out organically.
        proxy.Call("update_global_parameter", "Progress", 3);
        _pendingFmodSuppress = true;
        _fmodSuppressRemainingSec = FmodSuppressDelaySec;
        _suppressControllerRef = new WeakReference<NRunMusicController>(controller);
        SetProcess(true);
    }

    private void CancelPendingFmodSuppress()
    {
        _pendingFmodSuppress = false;
        _fmodSuppressRemainingSec = 0f;
        _suppressControllerRef = null;
    }

    private void CancelPendingFmodRestore()
    {
        _pendingFmodRestore = false;
        _fmodRestoreElapsedSec = 0f;
        _restoreControllerRef = null;
    }

    private void ExecuteSuppressFmodActMusic(NRunMusicController? controller)
    {
        if (controller == null || !GodotObject.IsInstanceValid(controller))
            return;

        Node? proxy = controller.GetNodeOrNull<Node>("Proxy");
        if (proxy == null || !GodotObject.IsInstanceValid(proxy))
            return;

        // Only stop _musicEv if instantiated; leaves _ambienceEv, campfire ambience, and loaded banks intact.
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
            string? track = proxy.Get("_currentTrack").AsString();
            if (string.IsNullOrEmpty(track) && RunMusicCurrentTrackRef != null)
                track = RunMusicCurrentTrackRef(controller);
            if (!string.IsNullOrEmpty(track))
                proxy.Call("update_music", track);
        }

        proxy.Call("update_global_parameter", "Progress", progressIndex);
        _fmodActSuppressed = false;
    }

    private static AccessTools.FieldRef<TOwner, TField>? TryCreateFieldRef<TOwner, TField>(string fieldName)
        where TOwner : class
    {
        try
        {
            return AccessTools.FieldRefAccess<TOwner, TField>(fieldName);
        }
        catch (Exception)
        {
            return null;
        }
    }
}

/// <summary>
/// Starts the Journey rest-site BGM fade-out in lockstep with <see cref="RunManager.FadeOut"/>
/// (when the player selects the next map node and the screen begins fading to black) rather than
/// waiting until the incoming room mounts.
/// </summary>
[HarmonyPatch(typeof(RunManager), nameof(RunManager.FadeOut))]
internal static class JourneyRestSiteRoomFadeOutMusicPatch
{
    [HarmonyPrefix]
    private static void Prefix()
    {
        try
        {
            JourneyRestSiteMusicController.NotifyRoomFadeOutStarted();
        }
        catch (Exception ex)
        {
            Log.Warn($"[JourneyRestSiteRoomFadeOutMusicPatch] Prefix error: {ex.Message}");
        }
    }
}
