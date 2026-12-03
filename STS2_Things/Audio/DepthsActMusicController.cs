using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using STS2_Things.Acts;
using Cue = STS2_Things.Audio.DepthsMusicSequence.Cue;
using MusicState = STS2_Things.Audio.DepthsMusicSequence.State;

namespace STS2_Things.Audio;

/// <summary>Native Progress selects synchronized Depths arrangements.
/// FMOD retains ambience, merchants and dedicated boss/event music.</summary>
public sealed partial class DepthsActMusicController : Node, IDepthsMusicOutput
{
    private const string Root = "res://music/depths/release02/";
    private static readonly string[] Names = ["explore", "combat", "event", "intro", "elite_entry", "elite_phase1", "elite_bridge", "elite_phase2"];
    private static readonly Dictionary<Cue, int> CueAssets = new()
    {
        [Cue.Intro] = 3, [Cue.Entry] = 4, [Cue.Phase1] = 5, [Cue.Bridge] = 6, [Cue.Phase2] = 7
    };
    private static DepthsActMusicController? _instance;
    private static long _generation;
    private static IRunState? _observedRun;
    private static ActModel? _observedAct;
    private static bool _introEligible;
    private static string? _customTrack;
    private static AbstractRoom? _customRoom, _progressRoom;
    private static IRunState? _customRun, _progressRun;
    private static int? _progress;
    private static bool _scheduled;
    private static NRunMusicController? _controller;
    private IRunState? _run;
    private AbstractRoom? _room;
    private DepthsMusicSequence _sequence = null!;
    private readonly Dictionary<Cue, AudioStreamPlayer> _players = new();
    private readonly Dictionary<Cue, double> _gains = new();
    private AudioStreamSynchronized? _chapter;
    private bool _loaded, _failed, _suppressed;
    private ulong _lastTick;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _sequence = new DepthsMusicSequence(this);
        _lastTick = Time.GetTicksMsec();
        SetProcess(false);
    }
    public override void _ExitTree()
    {
        Release();
        if (ReferenceEquals(_instance, this)) _instance = null;
    }
    public override void _Process(double delta) { Tick(); RefreshOutput(); }
    private void Tick()
    {
        ulong now = Time.GetTicksMsec();
        _sequence.Advance((now - _lastTick) / 1000.0);
        _lastTick = now;
    }

    internal static void NotifyProgress(NRunMusicController controller, string label, float value)
    {
        if (label != "Progress" || !float.IsFinite(value)) return;
        _progressRun = RunManager.Instance.DebugOnlyGetState();
        _progressRoom = _progressRun?.CurrentRoom;
        _progress = (int)value;
        SyncWithCurrentRun(controller);
    }
    internal static void SyncWithCurrentRun(NRunMusicController? controller)
    {
        if (NonInteractiveMode.IsActive) return;
        if (controller != null && IsInstanceValid(controller)) _controller = controller;
        IRunState? state = RunManager.Instance.DebugOnlyGetState();
        if (ReferenceEquals(_observedRun, state) && _observedAct is not null &&
            _observedAct is not ThingsDepths && state?.Act is ThingsDepths) _introEligible = true;
        if (!ReferenceEquals(_observedRun, state)) _introEligible = false;
        _observedRun = state;
        _observedAct = state?.Act;
        if (_scheduled) return;
        _scheduled = true;
        long generation = _generation;
        Callable.From(() =>
        {
            if (generation != _generation) return;
            _scheduled = false;
            NRunMusicController? live = _controller != null && IsInstanceValid(_controller)
                ? _controller : NRunMusicController.Instance;
            try { Sync(live); }
            catch (Exception ex)
            {
                Log.Warn($"[DepthsMusic] Failed; restoring native music: {ex.Message}");
                if (_instance is { } instance)
                {
                    instance.Release();
                    instance._run = RunManager.Instance.DebugOnlyGetState();
                    if (_customTrack == null) instance.RestoreNative(live, ResolveProgress(instance._run));
                    instance._failed = true;
                }
            }
        }).CallDeferred();
    }
    internal static void NotifyCustomMusicStarted(string? track)
    {
        if (string.IsNullOrEmpty(track) || (CustomMusicPlayPatch.IsModMusicTrack(track) && !ModMusicPolicy.Enabled)) return;
        _customTrack = track;
        _customRun = RunManager.Instance.DebugOnlyGetState();
        _customRoom = _customRun?.CurrentRoom;
        SyncWithCurrentRun(NRunMusicController.Instance);
    }
    internal static void NotifyCustomMusicStopped(NRunMusicController? controller = null)
    {
        _customTrack = null;
        var native = controller ?? NRunMusicController.Instance;
        if (native != null) NotifyProgress(native, "Progress", 7);
    }
    internal static void NotifyEliteSecondPhase(NRunMusicController? controller = null)
    {
        if (RunManager.Instance.DebugOnlyGetState()?.CurrentRoom is not CombatRoom { RoomType: RoomType.Elite } ||
            !CombatManager.Instance.IsInProgress) return;
        if ((controller ?? NRunMusicController.Instance) is { } native) NotifyProgress(native, "Progress", 8);
    }
    internal static void NotifySettingsVolumeChanged()
    {
        if (NonInteractiveMode.IsActive) return;
        NativeSfxPlayer.RefreshMusicVolume();
        _instance?.RefreshOutput();
    }
    internal static void NotifyRunMusicStopped(NRunMusicController? controller = null)
    {
        // A retiring scene's _ExitTree must not stop its replacement controller.
        if (controller != null && _controller != null && !ReferenceEquals(controller, _controller)) return;
        _generation++;
        _scheduled = false;
        _customTrack = null;
        _customRoom = _progressRoom = null;
        _customRun = _progressRun = _observedRun = null;
        _observedAct = null;
        _progress = null;
        _introEligible = false;
        _controller = null;
        // Godot-thread lifecycle calls: a delayed Stop must never kill a new run.
        if (!NonInteractiveMode.IsActive) _instance?.Release();
    }
    private static void Sync(NRunMusicController? native)
    {
        IRunState? state = RunManager.Instance.DebugOnlyGetState();
        bool inDepths = state?.Act is ThingsDepths;
        if (!inDepths || !ModMusicPolicy.Enabled)
        {
            if (_instance is { } old)
            {
                bool restore = inDepths && old._suppressed;
                old.Release();
                if (restore) old.RestoreNative(native, ResolveProgress(state));
            }
            return;
        }
        if (native == null || !IsInstanceValid(native)) return;
        if (_instance == null || !IsInstanceValid(_instance))
        {
            if (Engine.GetMainLoop() is not SceneTree tree) return;
            _instance = new DepthsActMusicController { Name = "ThingsDepthsActMusicController" };
            tree.Root.AddChild(_instance);
        }
        _instance.Apply(native, state!);
    }
    private void Apply(NRunMusicController native, IRunState state)
    {
        _controller = native;
        bool newRun = !ReferenceEquals(_run, state);
        if (newRun) { Release(); _failed = false; _run = state; }
        bool newRoom = !ReferenceEquals(_room, state.CurrentRoom);
        _room = state.CurrentRoom;
        if (!ReferenceEquals(_customRun, state) || !ReferenceEquals(_customRoom, _room)) _customTrack = null;
        int progress = ResolveProgress(state);
        bool custom = _customTrack != null;
        if (_room is CombatRoom { Encounter.HasBgm: true } combat &&
            (CombatManager.Instance.IsInProgress || combat.RoomType == RoomType.Boss))
            custom |= !CustomMusicPlayPatch.IsModMusicTrack(combat.Encounter.CustomBgm) || ModMusicPolicy.Enabled;
        bool delegated = custom || _room is { IsVictoryRoom: true } || progress is 2 or 9 ||
            (_room?.RoomType == RoomType.Boss && progress is 6 or 8);
        if (_failed) return;
        // Do not load chapter assets or touch a dedicated event merely to yield to it.
        if (delegated && !_loaded) return;
        if (!EnsureLoaded()) { _failed = true; return; }
        Tick();
        MusicState desired = delegated ? MusicState.Delegated : progress switch
        {
            1 => MusicState.Combat, 3 => MusicState.Rest, 4 or 5 => MusicState.Event,
            6 => MusicState.Elite, 8 => MusicState.ElitePhase2, 7 => MusicState.CombatEnd,
            _ => MusicState.Explore
        };
        bool intro = _introEligible && desired == MusicState.Explore;
        _introEligible = false;
        _sequence.Change(desired, newRoom, intro);
        _sequence.Advance(0);
        if (delegated)
        {
            if (!custom && _room is not { IsVictoryRoom: true }) RestoreNative(native, progress);
            else _suppressed = false;
        }
        else SuppressNative(native);
        RefreshOutput();
        SetProcess(true);
    }
    private static int ResolveProgress(IRunState? state)
    {
        if (ReferenceEquals(_progressRun, state) && ReferenceEquals(_progressRoom, state?.CurrentRoom) && _progress.HasValue)
            return _progress.Value;
        AbstractRoom? room = state?.CurrentRoom;
        if (room == null) return 0;
        if (room.RoomType.IsCombatRoom() && !CombatManager.Instance.IsInProgress) return 7;
        return room.RoomType switch
        {
            RoomType.Shop => NMapScreen.Instance?.IsVisible() == true ? 9 : 2,
            RoomType.RestSite => 3, RoomType.Treasure => 5, RoomType.Monster => 1,
            RoomType.Elite or RoomType.Boss => 6,
            RoomType.Event => room is EventRoom { CanonicalEvent: AncientEventModel } ? 0 : 4,
            _ => 0
        };
    }
    private bool EnsureLoaded()
    {
        if (_loaded) return true;
        // Ogg packets stay compressed; full PCM masters are never resident.
        var streams = new AudioStreamOggVorbis[Names.Length];
        for (int i = 0; i < Names.Length; i++)
        {
            var source = ResourceLoader.Load<AudioStreamOggVorbis>(Root + Names[i] + ".ogg");
            if (source == null) throw new InvalidOperationException($"Missing Depths music: {Names[i]}");
            streams[i] = (AudioStreamOggVorbis)source.Duplicate();
            streams[i].Loop = i < 3 || i is 5 or 7;
            streams[i].LoopOffset = 0;
            if (i < 3 && Math.Abs(streams[i].GetLength() - 12068571.0 / 48000) > 1.0 / 48000)
                throw new InvalidOperationException($"Depths loop length mismatch: {Names[i]}");
        }
        _chapter = new AudioStreamSynchronized { StreamCount = 3 };
        for (int i = 0; i < 3; i++)
        {
            _chapter.SetSyncStream(i, streams[i]);
            _chapter.SetSyncStreamVolume(i, float.NegativeInfinity);
        }
        AddPlayer(Cue.Chapter, _chapter);
        foreach (var pair in CueAssets) AddPlayer(pair.Key, streams[pair.Value]);
        _loaded = true;
        _lastTick = Time.GetTicksMsec();
        return true;
    }
    private void AddPlayer(Cue cue, AudioStream stream)
    {
        var player = new AudioStreamPlayer { Name = "Depths" + cue, Stream = stream, Bus = "Master", VolumeLinear = 0 };
        AddChild(player);
        _players.Add(cue, player);
        _gains[cue] = cue == Cue.Chapter ? 1 : 0;
        // No Finished->Play: resources loop; one-shots always end once.
    }
    void IDepthsMusicOutput.Start(Cue cue, double offset)
    {
        if (!_players.TryGetValue(cue, out var player)) return;
        if (cue != Cue.Chapter) _gains[cue] = 1;
        player.VolumeLinear = (float)(_gains[cue] * SettingsGain());
        player.Play((float)offset);
    }
    void IDepthsMusicOutput.Stop(Cue cue)
    {
        if (_players.TryGetValue(cue, out var player) && player.Playing) player.Stop();
    }
    void IDepthsMusicOutput.Gain(Cue cue, double gain) => _gains[cue] = gain;
    void IDepthsMusicOutput.ChapterGain(int index, double gain) =>
        _chapter?.SetSyncStreamVolume(index, gain <= 0 ? float.NegativeInfinity : Mathf.LinearToDb((float)gain));
    private static float SettingsGain()
    {
        if (SaveManager.Instance?.SettingsSave is not { } s) return 1;
        // NativeSfxPlayer's default-volume convention, capped at unity; no per-room normalization.
        return Math.Clamp(s.VolumeMaster * s.VolumeBgm / .25f, 0, 1);
    }
    private void RefreshOutput()
    {
        float settings = SettingsGain();
        foreach (var pair in _players) pair.Value.VolumeLinear = settings * (float)_gains.GetValueOrDefault(pair.Key);
    }
    private void Release()
    {
        _sequence?.Stop();
        foreach (var player in _players.Values)
        {
            player.Stop();
            player.Stream = null;
            RemoveChild(player);
            player.QueueFree();
        }
        _players.Clear(); _gains.Clear();
        _chapter = null; _loaded = false; _suppressed = false;
        _room = null; _run = null;
        SetProcess(false);
    }
    private void SuppressNative(NRunMusicController native)
    {
        Node? proxy = native.GetNodeOrNull<Node>("Proxy");
        if (proxy == null) return;
        Variant ev = proxy.Get("_musicEv");
        if (ev.VariantType != Variant.Type.Nil && ev.AsGodotObject() != null) proxy.Call("stop_music");
        _suppressed = true;
    }
    private void RestoreNative(NRunMusicController? native, int progress)
    {
        if (native == null || !IsInstanceValid(native)) return;
        Node? proxy = native.GetNodeOrNull<Node>("Proxy");
        if (proxy == null) return;
        Variant ev = proxy.Get("_musicEv");
        if (ev.VariantType == Variant.Type.Nil || ev.AsGodotObject() == null)
        {
            string track = proxy.Get("_currentTrack").AsString();
            if (!string.IsNullOrEmpty(track)) proxy.Call("update_music", track);
        }
        proxy.Call("update_global_parameter", "Progress", progress);
        _suppressed = false;
    }
}

[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController.UpdateMusic))]
internal static class DepthsMusicUpdateActPatch
{
    [HarmonyPostfix] private static void Postfix(NRunMusicController __instance) => DepthsActMusicController.SyncWithCurrentRun(__instance);
}
[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController.UpdateTrack), new[] { typeof(string), typeof(float) })]
internal static class DepthsMusicProgressPatch
{
    [HarmonyPostfix] private static void Postfix(NRunMusicController __instance, string __0, float __1) =>
        DepthsActMusicController.NotifyProgress(__instance, __0, __1);
}
[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController.PlayCustomMusic))]
internal static class DepthsMusicYieldOnCustomPatch
{
    [HarmonyPostfix] private static void Postfix(string customMusic) => DepthsActMusicController.NotifyCustomMusicStarted(customMusic);
}
[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController.StopCustomMusic))]
internal static class DepthsMusicResumeAfterCustomPatch
{
    [HarmonyPostfix] private static void Postfix(NRunMusicController __instance) => DepthsActMusicController.NotifyCustomMusicStopped(__instance);
}
[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController.ToggleMerchantTrack))]
internal static class DepthsMusicMerchantTogglePatch
{
    [HarmonyPostfix] private static void Postfix(NRunMusicController __instance) =>
        DepthsActMusicController.NotifyProgress(__instance, "Progress", NMapScreen.Instance?.IsVisible() == true ? 9 : 2);
}
[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController.TriggerEliteSecondPhase))]
internal static class DepthsMusicElitePhasePatch
{
    [HarmonyPostfix] private static void Postfix(NRunMusicController __instance) => DepthsActMusicController.NotifyEliteSecondPhase(__instance);
}
[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController.StopMusic))]
internal static class DepthsMusicStopPatch
{
    [HarmonyPostfix] private static void Postfix(NRunMusicController __instance) => DepthsActMusicController.NotifyRunMusicStopped(__instance);
}
[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController._ExitTree))]
internal static class DepthsMusicExitTreePatch
{
    [HarmonyPostfix] private static void Postfix(NRunMusicController __instance) => DepthsActMusicController.NotifyRunMusicStopped(__instance);
}
[HarmonyPatch(typeof(NAudioManager), nameof(NAudioManager.SetMasterVol))]
internal static class DepthsMusicMasterVolumePatch
{
    [HarmonyPostfix] private static void Postfix() => DepthsActMusicController.NotifySettingsVolumeChanged();
}
[HarmonyPatch(typeof(NAudioManager), nameof(NAudioManager.SetBgmVol))]
internal static class DepthsMusicBgmVolumePatch
{
    [HarmonyPostfix] private static void Postfix() => DepthsActMusicController.NotifySettingsVolumeChanged();
}
