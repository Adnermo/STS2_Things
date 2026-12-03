using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Acts;
using STS2_Things.Audio;
using STS2_Things.Config;
using STS2_Things.Encounters;

public partial class DepthsProbeNode
{
    private const BindingFlags MusicPrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;
    private const BindingFlags MusicPrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

    private async Task VerifyDepthsMusicStages()
    {
        DeactivateSyntheticCombat();
        ResetSettings();

        // 3. Spin up real NRunMusicController + GDScript Proxy + DepthsActMusicController in SceneTree.
        var proxyScript = new GDScript
        {
            SourceCode = """
                extends Node
                var _musicEv = null
                var _currentTrack: String = "event:/music/act2_a1_v2"
                var stop_count: int = 0
                var update_calls: int = 0
                var last_progress: int = -1

                func _ready() -> void:
                    _musicEv = self

                func stop_music() -> void:
                    _musicEv = null
                    stop_count += 1

                func update_music(track: String) -> void:
                    _currentTrack = track
                    _musicEv = self
                    update_calls += 1

                func update_global_parameter(param: String, val: Variant) -> void:
                    if param == "Progress":
                        last_progress = int(val)

                func stop_custom_music() -> void:
                    pass

                func load_act_bank(_bank: String, _verify: String) -> bool:
                    return true

                func update_ambience(_ambience: String) -> void:
                    pass

                func stop_ambience() -> void:
                    pass

                func unload_act_banks() -> void:
                    pass
                """,
        };
        Assert(proxyScript.Reload() == Error.Ok, "Compiled GDScript FMOD Proxy double.");

        var proxy = new Node { Name = "Proxy" };
        proxy.SetScript(proxyScript);
        var musicController = new NRunMusicController { Name = "ProbeRunMusicController" };
        musicController.AddChild(proxy);
        AddChild(musicController);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        var run = CreateRun("depths-music-stage-probe", players: 1, ascension: 0);
        run.CurrentActIndex = 1; // ThingsDepths
        run.ActFloor = 1;
        typeof(RunManager).GetProperty("State", MusicPrivateInstance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, NativeAscension(0));
        var net = new NetSingleplayerGameService();
        typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance, net);
        // Native CancelCombat now resets this synchronizer, including in isolated music fixtures.
        var queue = new ActionQueueSet(run.Players);
        var buffer = new RunLocationTargetedMessageBuffer(net);
        var synchronizer = new ActionQueueSynchronizer(run, queue, buffer, net);
        typeof(RunManager).GetProperty(nameof(RunManager.ActionQueueSynchronizer))!.SetValue(RunManager.Instance, synchronizer);

        MethodInfo syncMain = typeof(DepthsActMusicController).GetMethod("Sync", MusicPrivateStatic)!;
        FieldInfo instanceField = typeof(DepthsActMusicController).GetField("_instance", MusicPrivateStatic)!;
        MethodInfo stopAll = typeof(DepthsActMusicController).GetMethod("Release", MusicPrivateInstance)!;
        FieldInfo sequenceField = typeof(DepthsActMusicController).GetField("_sequence", MusicPrivateInstance)!;
        object Sequence() => sequenceField.GetValue(instanceField.GetValue(null))!;
        string Stage() => Sequence().GetType().GetProperty("Current", MusicPrivateInstance)!.GetValue(Sequence())!.ToString()!;
        void PumpAudioController(double seconds = 5)
        {
            object seq = Sequence();
            seq.GetType().GetMethod("Advance", MusicPrivateInstance)!.Invoke(seq, [seconds]);
            typeof(DepthsActMusicController).GetMethod("RefreshOutput", MusicPrivateInstance)!.Invoke(instanceField.GetValue(null), null);
        }
        AudioStreamPlayer Chapter() => ((DepthsActMusicController)instanceField.GetValue(null)!).GetNode<AudioStreamPlayer>("DepthsChapter");
        float Weight(int i) => ((AudioStreamSynchronized)Chapter().Stream).GetSyncStreamVolume(i);
        musicController.SetRunState(run);
        MethodInfo nativeProgress = typeof(NRunMusicController).GetMethod("UpdateTrack", MusicPrivateInstance,
            null, [typeof(string), typeof(float)], null)!;
        void PopAllRooms()
        {
            while (run.CurrentRoom != null)
                run.PopCurrentRoom();
        }

        CombatRoom PushCombatRoom(EncounterModel canonical)
        {
            var room = new CombatRoom(canonical.ToMutable(), run);
            run.Players[0].ResetCombatState();
            room.CombatState.AddPlayer(run.Players[0]);
            room.Encounter.GenerateMonstersWithSlots(run);
            foreach ((MonsterModel monster, string? slot) in room.Encounter.MonstersWithSlots)
            {
                Creature enemy = room.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
                room.CombatState.AddCreature(enemy);
            }
            run.PushRoom(room);
            return room;
        }

        try
        {
            PopAllRooms();
            syncMain.Invoke(null, [musicController]); PumpAudioController();
            Assert(Stage() == "Explore" && Weight(0) == 0, "Explore uses chapter stream zero.");
            AudioStream chapterIdentity = Chapter().Stream;
            var fishRoom = PushCombatRoom(ModelDb.Encounter<ThingsLanternFishWeak>());
            ActivateSyntheticCombat(fishRoom.CombatState);
            syncMain.Invoke(null, [musicController]); PumpAudioController();
            Assert(Stage() == "Combat" && Weight(1) == 0, "Ordinary combat selects synchronized combat.");
            Assert(ReferenceEquals(chapterIdentity, Chapter().Stream), "Combat retains the same synchronized playback resource.");
            DeactivateSyntheticCombat(); syncMain.Invoke(null, [musicController]); PumpAudioController();
            Assert(Stage() == "CombatEnd" && Weight(0) == 0, "Combat end restores exploration, no permanent low-pass combat.");
            PopAllRooms(); run.PushRoom(new EventRoom(ModelDb.Act<ThingsDepths>().AllEvents.First()));
            syncMain.Invoke(null, [musicController]); PumpAudioController();
            Assert(Stage() == "Event" && Weight(2) == 0, "Unknown uses synchronized Event Sync01.");
            nativeProgress.Invoke(musicController, ["Progress", 1f]);
            syncMain.Invoke(null, [musicController]); PumpAudioController();
            Assert(Stage() == "Combat" && Weight(1) == 0, "Explicit native Progress wins over CurrentRoom inference.");
            nativeProgress.Invoke(musicController, ["Progress", 5f]);
            syncMain.Invoke(null, [musicController]); PumpAudioController();
            Assert(Stage() == "Event" && Weight(2) == 0, "Native treasure Progress uses event arrangement.");
            nativeProgress.Invoke(musicController, ["some_boss_parameter", 1f]);
            syncMain.Invoke(null, [musicController]);
            Assert(Stage() == "Event", "Unrelated native parameters do not select chapter states.");
            PopAllRooms(); run.PushRoom(new RestSiteRoom()); syncMain.Invoke(null, [musicController]); PumpAudioController();
            Assert(Stage() == "Rest" && float.IsNegativeInfinity(Weight(0)) && float.IsNegativeInfinity(Weight(2)), "Campfire fades chapter to silence.");
            Assert(Chapter().Playing && !Chapter().StreamPaused, "Silent chapter keeps advancing.");
            PopAllRooms(); run.PushRoom(new MerchantRoom());
            syncMain.Invoke(null, [musicController]); PumpAudioController();
            Assert(Stage() == "Delegated" && proxy.Get("last_progress").AsInt32() == 2, "Merchant restores native music.");
            PopAllRooms();
            var eliteRoom = PushCombatRoom(ModelDb.Act<ThingsDepths>().AllEliteEncounters.First());
            ActivateSyntheticCombat(eliteRoom.CombatState);
            syncMain.Invoke(null, [musicController]); PumpAudioController(3);
            var musicNode = (DepthsActMusicController)instanceField.GetValue(null)!;
            Assert(Stage() == "Elite" && musicNode.GetNode<AudioStreamPlayer>("DepthsPhase1").Playing, "Elite entry starts phase one.");
            // Inject the real native notification. This does not claim Depths encounters currently emit it.
            musicController.TriggerEliteSecondPhase();
            syncMain.Invoke(null, [musicController]); PumpAudioController(5);
            Assert(Stage() == "ElitePhase2" && musicNode.GetNode<AudioStreamPlayer>("DepthsPhase2").Playing, "Elite bridge starts phase two.");
            nativeProgress.Invoke(musicController, ["Progress", 6f]); syncMain.Invoke(null, [musicController]);
            Assert(Stage() == "ElitePhase2", "Repeated elite room notification cannot revert phase two.");
            DeactivateSyntheticCombat(); nativeProgress.Invoke(musicController, ["Progress", 7f]);
            syncMain.Invoke(null, [musicController]); PumpAudioController(3.6); PumpAudioController(.9);
            Assert(Stage() == "EliteEnding" && Chapter().Playing && Weight(0) == 0, "Elite exit restores exploration after waiting.");
            PopAllRooms(); run.PushRoom(new TreasureRoom(1)); syncMain.Invoke(null, [musicController]); PumpAudioController();
            Assert(Stage() == "Event" && Weight(2) == 0, "Treasure after elite uses synchronized event.");
            ThingsModConfig.SetValue(ThingsModConfig.FeatureCustomBgmEnabled, false); syncMain.Invoke(null, [musicController]);
            Assert(Stage() == "Stopped" && proxy.Get("last_progress").AsInt32() == 5, "Disabling mod BGM restores native current room.");
            ThingsModConfig.SetValue(ThingsModConfig.FeatureCustomBgmEnabled, true); syncMain.Invoke(null, [musicController]); PumpAudioController();
            Assert(Stage() == "Event", "Re-enabling BGM restores the current room.");
            PopAllRooms(); run.PushRoom(new CombatRoom(ModelDb.Encounter<ThingsHumanFaceTowerBossEncounter>().ToMutable(), run));
            syncMain.Invoke(null, [musicController]); PumpAudioController();
            Assert(Stage() == "Delegated" && float.IsNegativeInfinity(Weight(2)), "Depths boss keeps dedicated music priority.");
            PopAllRooms(); run.CurrentActIndex = 2; syncMain.Invoke(null, [musicController]);
            Assert(Stage() == "Stopped", "Leaving Depths stops and releases music.");
            // Stage O: Custom Mod Boss WAV full lifecycle (victory fade-out, instant-win race, defeat StopMusic,
            // StopCustomMusic, non-mod PlayCustomMusic, Act transition, and same-Act fallback).
            Type customMusicType = typeof(NativeSfxPlayer).Assembly.GetType("STS2_Things.Audio.CustomMusicPlayPatch")
                ?? throw new InvalidOperationException("Missing STS2_Things.Audio.CustomMusicPlayPatch.");
            PropertyInfo fadeProp = customMusicType.GetProperty("CombatEndFadeOutSeconds", MusicPrivateStatic)
                ?? throw new MissingMemberException("CustomMusicPlayPatch.CombatEndFadeOutSeconds");
            PropertyInfo suppressedProp = customMusicType.GetProperty("SuppressedNativeTrackForModMusic", MusicPrivateStatic)
                ?? throw new MissingMemberException("CustomMusicPlayPatch.SuppressedNativeTrackForModMusic");
            float originalFadeSeconds = (float)fadeProp.GetValue(null)!;
            bool previousTestMode = TestMode.IsOn;
            musicController.SetRunState(run);

            try
            {
                TestMode.IsOn = false;
                run.CurrentActIndex = 0; // Act 1 Overgrowth (vanilla Act)
                musicController.UpdateMusic();
                Assert(proxy.Get("last_progress").AsInt32() == 0, "Act 1 UpdateMusic sets Progress=0.");

                // O1: Start Mod WAV Boss -> plays after UpdateTrack(), fades out & stops on Boss victory!
                fadeProp.SetValue(null, 0.04f);
                var fogmogRoom = PushCombatRoom(ModelDb.Encounter<ThingsOriginFogmogBossEncounter>());
                ActivateSyntheticCombat(fogmogRoom.CombatState);
                string fogmogTrack = fogmogRoom.Encounter.CustomBgm;
                musicController.PlayCustomMusic(fogmogTrack);
                Assert(proxy.Get("_musicEv").VariantType == Variant.Type.Nil,
                    "Mod boss PlayCustomMusic suppresses native FMOD track.");
                musicController.UpdateTrack();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Assert(NativeSfxPlayer.HasActiveMusic && NativeSfxPlayer.ActiveMusicPath == fogmogTrack,
                    $"Mod boss track should actively play during combat (active={NativeSfxPlayer.HasActiveMusic}, path={NativeSfxPlayer.ActiveMusicPath}).");

                // Boss defeated -> CombatManager.EndCombatInternal clears IsInProgress and calls UpdateTrack()
                DeactivateSyntheticCombat();
                int updatesBeforeVictory = proxy.Get("update_calls").AsInt32();
                musicController.UpdateTrack();
                Assert(NativeSfxPlayer.ActiveMusicPath == null,
                    "Boss victory UpdateTrack immediately clears ActiveMusicPath and starts fade-out.");
                Assert(proxy.Get("update_calls").AsInt32() == updatesBeforeVictory && proxy.Get("_musicEv").VariantType == Variant.Type.Nil,
                    "Post-boss rewards room stays calm (does not prematurely restart Act FMOD music).");

                // Wait for 0.04s fade-out tween to finish releasing the AudioStreamPlayer (time-bounded for fast headless FPS)
                ulong fadeDeadlineMs = Time.GetTicksMsec() + 1000UL;
                while (NativeSfxPlayer.HasActiveMusic && Time.GetTicksMsec() < fadeDeadlineMs)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Assert(!NativeSfxPlayer.HasActiveMusic && !NativeSfxPlayer.IsMusicFadingOut,
                    "Mod boss WAV completely stops and frees its AudioStreamPlayer after victory fade-out.");

                // O2: Act transition after Boss victory -> new Act music stays at Progress=0 and clears suppression
                await fogmogRoom.Exit(run);
                DeactivateSyntheticCombat();
                PopAllRooms();
                run.CurrentActIndex = 2; // Glory (distinct track from Act 1)
                musicController.UpdateMusic();
                Assert(proxy.Get("last_progress").AsInt32() == 0 && !(bool)suppressedProp.GetValue(null)!,
                    "Act transition after mod boss starts next Act at Progress=0 and clears native suppression.");

                // O3: Same-frame / Turn-0 instant victory race -> deferred PlayMusic never revives after combat end
                run.CurrentActIndex = 0;
                musicController.UpdateMusic();
                var beetleRoom = PushCombatRoom(ModelDb.Encounter<ThingsScaleBeetleBossEncounter>());
                ActivateSyntheticCombat(beetleRoom.CombatState);
                musicController.PlayCustomMusic(beetleRoom.Encounter.CustomBgm);
                musicController.UpdateTrack(); // schedules deferred PlayMusic (ActiveMusicPath already set via _musicStartPending)
                DeactivateSyntheticCombat();
                musicController.UpdateTrack(); // immediately cancels pending start before deferred frame executes
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Assert(!NativeSfxPlayer.HasActiveMusic && NativeSfxPlayer.ActiveMusicPath == null,
                    "Instant victory before deferred PlayMusic frame must cancel playback completely.");

                // O4: Boss defeat / Game Over / Quit to Menu -> NRunMusicController.StopMusic() stops WAV immediately
                ActivateSyntheticCombat(beetleRoom.CombatState);
                musicController.PlayCustomMusic(beetleRoom.Encounter.CustomBgm);
                musicController.UpdateTrack();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Assert(NativeSfxPlayer.HasActiveMusic, "Boss WAV running before defeat StopMusic check.");
                musicController.StopMusic();
                Assert(!NativeSfxPlayer.HasActiveMusic && NativeSfxPlayer.ActiveMusicPath == null,
                    "NRunMusicController.StopMusic() immediately stops custom boss WAV on defeat or return to menu.");
                DeactivateSyntheticCombat();

                // O5: StopCustomMusic() & non-mod PlayCustomMusic() stop custom boss WAV immediately
                musicController.UpdateMusic();
                ActivateSyntheticCombat(beetleRoom.CombatState);
                musicController.PlayCustomMusic(beetleRoom.Encounter.CustomBgm);
                musicController.UpdateTrack();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                musicController.StopCustomMusic();
                Assert(!NativeSfxPlayer.HasActiveMusic, "StopCustomMusic() stops custom boss WAV immediately.");

                musicController.PlayCustomMusic(beetleRoom.Encounter.CustomBgm);
                musicController.UpdateTrack();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                musicController.PlayCustomMusic("event:/music/act1_boss_vantom");
                Assert(!NativeSfxPlayer.HasActiveMusic, "Non-mod PlayCustomMusic() stops any active mod boss WAV.");
                DeactivateSyntheticCombat();

                // O6: Leaving a mod WAV boss into a same-Act normal room restores the Act FMOD track
                musicController.UpdateMusic();
                ActivateSyntheticCombat(beetleRoom.CombatState);
                musicController.PlayCustomMusic(beetleRoom.Encounter.CustomBgm);
                musicController.UpdateTrack();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                DeactivateSyntheticCombat();
                musicController.UpdateTrack();
                await beetleRoom.Exit(run);
                DeactivateSyntheticCombat();
                PopAllRooms();
                EventModel act1Event = ModelDb.Act<Overgrowth>().AllEvents.First();
                run.PushRoom(new EventRoom(act1Event));
                int updatesBeforeSameActReturn = proxy.Get("update_calls").AsInt32();
                musicController.UpdateTrack();
                Assert(proxy.Get("update_calls").AsInt32() == updatesBeforeSameActReturn + 1 &&
                       proxy.Get("last_progress").AsInt32() == 4 &&
                       !(bool)suppressedProp.GetValue(null)!,
                    $"Same-Act return after mod boss restores native Act FMOD track and applies room Progress=4 (got {proxy.Get("last_progress").AsInt32()}).");
            }
            finally
            {
                TestMode.IsOn = previousTestMode;
                fadeProp.SetValue(null, originalFadeSeconds);
                NativeSfxPlayer.StopMusic();
            }

            GD.Print("PASS Depths synchronized chapter routing and unchanged custom boss lifecycle.");
        }
        finally
        {
            DeactivateSyntheticCombat(); PopAllRooms(); ResetSettings();
            if (instanceField.GetValue(null) is DepthsActMusicController inst) { stopAll.Invoke(inst, null); inst.Free(); }
            musicController.Free();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
