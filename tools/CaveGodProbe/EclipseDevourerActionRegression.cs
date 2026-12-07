// Headless gameplay, real-time Solar Eclipse sky shader, 1.5x Charging damage without Block-break
// interrupt, Total Eclipse monster corona buff (zero player Block halving), A9 scaling, multiplayer,
// & Spine timing regression probe for 衔日食影兽 (ThingsEclipseDevourer).
using System.Reflection;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static string EclipseDevourerOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--eclipse-devourer-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/eclipse-devourer-actions", subdir);
    }

    private static readonly List<object> EclipseHits = [];
    private static readonly List<float> EclipseHitTimes = [];
    private static readonly List<string> EclipseHitClips = [];
    private static int EclipseAttackCommands;

    private static bool EclipseDevourerCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not ThingsEclipseDevourer)
            return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static void RecordEclipseDevourerAttack(AttackCommand __instance)
    {
        if (__instance.Attacker?.Monster is not ThingsEclipseDevourer)
            return;
        EclipseAttackCommands++;
        __instance.BeforeDamage(() =>
        {
            if (ActionSprites.Length == 0)
                return Task.CompletedTask;
            var state = new MegaSprite(ActionSprites[0]).GetAnimationState();
            using var track = state.GetCurrent(0);
            if (track == null)
                return Task.CompletedTask;
            float time = track.GetTrackTime();
            string clip = track.GetAnimationName();
            EclipseHitTimes.Add(time);
            EclipseHitClips.Add(clip);
            EclipseHits.Add(new { clock = ActionClock, time, clip });
            return Task.CompletedTask;
        });
    }

    private static (CombatState state, ThingsEclipseDevourer devourer) EclipseDevourerScenario(
        int count,
        int ascension = 0,
        string seed = "eclipse-devourer-actions")
    {
        var players = Enumerable.Range(1, count)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);
        var room = new CombatRoom(ModelDb.Encounter<ThingsEclipseDevourerEncounter>().ToMutable(), run);
        run.PushRoom(room);
        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(10000);
            player.Creature.SetCurrentHpInternal(10000);
        }

        var devourer = Add<ThingsEclipseDevourer>(room.CombatState, "eclipse_devourer");
        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, devourer);
    }

    private static ShaderMaterial GetCorridorSkyMaterial(NJourneyCorridorBackground bg, string context)
    {
        var sky = bg.FindChild("SkyBackdrop", recursive: true, owned: false) as CanvasItem;
        Assert(sky?.Material is ShaderMaterial, $"{context}: missing SkyBackdrop ShaderMaterial");
        return (ShaderMaterial)sky!.Material;
    }

    private static void AssertSolarEclipseShaderState(
        NJourneyCorridorBackground bg,
        bool expectedActive,
        float expectedProgress,
        string context)
    {
        Assert(bg.SolarEclipseActive == expectedActive,
            $"{context}: expected bg.SolarEclipseActive=={expectedActive}, got {bg.SolarEclipseActive}");
        Assert(MathF.Abs(bg.SolarEclipseProgress - expectedProgress) < 0.005f,
            $"{context}: expected bg.SolarEclipseProgress=={expectedProgress:F2}, got {bg.SolarEclipseProgress:F3}");

        ShaderMaterial skyMat = GetCorridorSkyMaterial(bg, context);
        float activeParam = skyMat.GetShaderParameter("solar_eclipse_active").AsSingle();
        float progressParam = skyMat.GetShaderParameter("solar_eclipse_progress").AsSingle();
        float expectedActiveFloat = expectedActive ? 1.0f : 0.0f;
        Assert(MathF.Abs(activeParam - expectedActiveFloat) < 0.005f,
            $"{context}: expected shader solar_eclipse_active=={expectedActiveFloat:F2}, got {activeParam:F3}");
        Assert(MathF.Abs(progressParam - expectedProgress) < 0.005f,
            $"{context}: expected shader solar_eclipse_progress=={expectedProgress:F2}, got {progressParam:F3}");
    }

    private static NJourneyCorridorBackground MountEclipseDevourerCorridor(
        NCombatRoom room,
        string bgPath,
        BackgroundAssets bgAssets)
    {
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        var layer00 = bg.GetNode<Control>("Layer_00");
        var bayControl = GD.Load<PackedScene>(bgAssets.BgLayers[0]).Instantiate<Control>();
        bayControl.Visible = true;
        layer00.AddChild(bayControl);
        if (!string.IsNullOrWhiteSpace(bgAssets.FgLayer) && bg.GetNodeOrNull<Control>("Foreground") is { } fgNode)
        {
            var fgControl = GD.Load<PackedScene>(bgAssets.FgLayer).Instantiate<Control>();
            fgControl.Visible = true;
            fgNode.AddChild(fgControl);
        }

        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);
        bg.RefreshBindingsAndApply();
        return bg;
    }

    private static async Task<CardModel> PlayCardFromHandAsync<TCard>(
        CombatState state,
        Player player,
        Creature? target) where TCard : CardModel
    {
        CardModel card = state.CreateCard<TCard>(player);
        await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
        await CardCmd.AutoPlay(Choice, card, target, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
        return card;
    }

    private static async Task RunEclipseEnemyTurnAsync(CombatState state, ThingsEclipseDevourer devourer)
    {
        state.CurrentSide = CombatSide.Enemy;
        devourer.Creature.LoseBlockInternal(devourer.Creature.Block);
        await Hook.BeforeSideTurnStart(state, CombatSide.Enemy, state.Enemies.ToArray());
        if (devourer.Creature.IsAlive)
        {
            await devourer.PerformMove();
        }
        await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, state.Enemies.ToArray());
    }

    private static async Task AdvanceEclipseToPlayerTurnAsync(CombatState state, ThingsEclipseDevourer devourer)
    {
        state.CurrentSide = CombatSide.Player;
        foreach (Player player in state.Players)
        {
            player.Creature.LoseBlockInternal(player.Creature.Block);
        }

        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        if (devourer.Creature.IsAlive)
        {
            devourer.RollMove(state.PlayerCreatures);
        }

        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        foreach (Player player in state.Players)
        {
            await Hook.AfterPlayerTurnStart(state, Choice, player);
        }
    }

    private async Task VerifyEclipseDevourerActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = EclipseDevourerOutput(root, "actions");
        Directory.CreateDirectory(output);
        MegaCrit.Sts2.Core.Localization.LocManager.Initialize();
        SaveManager.Instance.InitPrefsDataForTest();
        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        const string bgPath = "res://scenes/backgrounds/things_eclipse_devourer_encounter/things_eclipse_devourer_encounter_background.tscn";
        const string visualsPath = "res://scenes/creature_visuals/eclipse_devourer.tscn";

        // 1. ModelDb registration, power icons, encounter metadata, background layers, and standalone solar eclipse shader checks.
        BackgroundAssets bgAssets;
        {
            var encounter = ModelDb.Encounter<ThingsEclipseDevourerEncounter>();
            Assert(encounter.RoomType == RoomType.Elite && !encounter.IsWeak && !encounter.HasScene,
                "ThingsEclipseDevourerEncounter metadata mismatch (expected Elite, IsWeak=false, HasScene=false)");
            Assert(encounter.AllPossibleMonsters.Any(static m => m is ThingsEclipseDevourer),
                "ThingsEclipseDevourerEncounter missing ThingsEclipseDevourer in AllPossibleMonsters");

            var devourerProto = ModelDb.Monster<ThingsEclipseDevourer>();
            Assert(devourerProto != null, "ThingsEclipseDevourer missing from ModelDb");

            foreach (var power in new PowerModel[]
            {
                ModelDb.Power<ThingsSolarEclipsePower>(),
                ModelDb.Power<ThingsTotalEclipsePower>(),
            })
            {
                Assert(ResourceLoader.Exists(power.PackedIconPath) && power.Icon != null,
                    $"Eclipse Devourer power HUD icon missing: {power.Id} ({power.PackedIconPath})");
                Assert(ResourceLoader.Exists(power.ResolvedBigIconPath),
                    $"Eclipse Devourer power big icon missing: {power.Id} ({power.ResolvedBigIconPath})");
            }

            Assert(ResourceLoader.Exists(bgPath), $"Eclipse Devourer background missing: {bgPath}");
            bgAssets = new BackgroundAssets("things_eclipse_devourer_encounter", new Rng(1u));
            Assert(bgAssets.BackgroundScenePath == bgPath &&
                   bgAssets.BgLayers.Count > 0 &&
                   !string.IsNullOrWhiteSpace(bgAssets.FgLayer),
                $"BackgroundAssets('things_eclipse_devourer_encounter') did not resolve expected layers: bg={bgAssets.BgLayers.Count}, fg={bgAssets.FgLayer}");

            // Standalone NJourneyCorridorBackground.SetSolarEclipse(true, 0.0 / 0.38 / 0.74 / 1.0 / 0.0) shader checks!
            var standaloneBg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
            var bay0 = GD.Load<PackedScene>(bgAssets.BgLayers[0]).Instantiate<Control>();
            bay0.Visible = true;
            standaloneBg.GetNode<Control>("Layer_00").AddChild(bay0);
            AddChild(standaloneBg);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            standaloneBg.RefreshBindingsAndApply();

            AssertSolarEclipseShaderState(standaloneBg, expectedActive: false, expectedProgress: 0.0f, "Standalone/DefaultOff");

            foreach (float p in new[] { 0.0f, 0.38f, 0.74f, 1.0f, 0.0f })
            {
                standaloneBg.SetSolarEclipse(true, p, instant: true, fadeSeconds: 0f);
                AssertSolarEclipseShaderState(standaloneBg, expectedActive: true, expectedProgress: p, $"Standalone/Instant_{p:F2}");
            }

            // Verify smooth interpolation via _Process(double delta) as well.
            standaloneBg.SetSolarEclipse(true, 1.0f, instant: false, fadeSeconds: 1.6f);
            ShaderMaterial skyMat = GetCorridorSkyMaterial(standaloneBg, "Standalone/Fade");
            Assert(skyMat.GetShaderParameter("solar_eclipse_progress").AsSingle() < 0.05f,
                "Smooth SetSolarEclipse(0->1, 1.6s) should start near 0.0 before _Process");
            standaloneBg._Process(0.8);
            float midProg = skyMat.GetShaderParameter("solar_eclipse_progress").AsSingle();
            Assert(midProg > 0.40f && midProg < 0.60f,
                $"Smooth SetSolarEclipse midpoint expected ~0.50, got {midProg:F3}");
            standaloneBg._Process(0.9);
            AssertSolarEclipseShaderState(standaloneBg, expectedActive: true, expectedProgress: 1.0f, "Standalone/FadeComplete");

            // Verify SetMoodWeights for all 4 sky stages.
            for (int stage = 0; stage <= ThingsSolarEclipsePower.MaxEclipseStage; stage++)
            {
                var (weights, mood) = ThingsSolarEclipsePower.GetStageSkyMood(stage);
                standaloneBg.SetMoodWeights(weights, mood, instant: true, fadeSeconds: 0f);
                Assert(standaloneBg.ActiveMood == mood, $"Standalone/Stage{stage}: mood mismatch {standaloneBg.ActiveMood}");
                Assert(MathF.Abs(skyMat.GetShaderParameter("mood_day").AsSingle() - weights.X) < 0.01f &&
                       MathF.Abs(skyMat.GetShaderParameter("mood_dusk").AsSingle() - weights.Y) < 0.01f &&
                       MathF.Abs(skyMat.GetShaderParameter("mood_night").AsSingle() - weights.Z) < 0.01f,
                    $"Standalone/Stage{stage}: mood weight shader params mismatch");
            }

            standaloneBg.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        var room = new CaveGodProbeRoom();
        AddChild(room);
        ActionRoom = room;
        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var harmony = new Harmony("ThingsEclipseDevourer.ActionProbe");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.Wait), [typeof(float), typeof(CancellationToken), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionWait)));
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.CustomScaledWait)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionScaledWait)));
        harmony.Patch(AccessTools.Method(typeof(AttackCommand), nameof(AttackCommand.Execute)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordEclipseDevourerAttack)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(EclipseDevourerCreatureNode)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
        {
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        }

        var results = new List<object>();
        try
        {
            string[] expectedTriggers =
                ["Idle", "SolarBite", "EclipseAscend", "Attack", "EclipseRend", "SolarExhale", "Hit", "Dead", "Summon", "Revive"];
            string[] expectedClips =
                ["idle_loop", "solar_bite", "eclipse_ascend", "attack", "eclipse_rend", "solar_exhale", "hurt", "die", "summon", "revive"];

            foreach (int count in new[] { 1, 2, 4 })
            foreach (var mode in new[] { FastModeType.Normal, FastModeType.Fast, FastModeType.Instant })
            {
                var (state, devourer) = EclipseDevourerScenario(count, ascension: 0, seed: $"eclipse-devourer-{count}-{mode}");
                decimal blockFactor = count <= 2 ? count : count * ProbeRuntimeApi.MultiplayerScaling(state.Encounter, state.RunState.CurrentActIndex);
                int expectedHp = (int)Creature.ScaleHpForMultiplayer(340, state.Encounter, count, state.RunState.CurrentActIndex);
                Assert(devourer.Creature.MaxHp == expectedHp,
                    $"Initial MaxHp mismatch ({count}P/A0): got {devourer.Creature.MaxHp}, expected {expectedHp}");

                // Mount live NJourneyCorridorBackground and Spine visuals into synthetic NCombatRoom.
                NJourneyCorridorBackground bg = MountEclipseDevourerCorridor(room, bgPath, bgAssets);

                var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, devourer.Creature);
                Assert(ResourceLoader.Exists(visualsPath), $"Eclipse Devourer visuals missing: {visualsPath}");
                var visuals = GD.Load<PackedScene>(visualsPath).Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);

                ActionRoom = null;
                nodes.Add(node);
                room.AddChild(node);
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;
                bg.RefreshBindingsAndApply();

                var sprite = visuals.GetNode<Node2D>("Visuals");
                long manualMode = ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual");
                sprite.Call("set_update_mode", manualMode);
                ActionSprites = [sprite];

                var animator = (CreatureAnimator)typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(node)!;
                foreach (string trigger in expectedTriggers)
                {
                    Assert(animator.HasTrigger(trigger), $"ThingsEclipseDevourer animator missing trigger '{trigger}'");
                }

                GodotObject skelData = sprite.Call("get_skeleton").AsGodotObject().Call("get_data").AsGodotObject();
                foreach (string clip in expectedClips)
                {
                    Assert(skelData.Call("find_animation", clip).AsGodotObject() != null,
                        $"eclipse_devourer.tscn missing Spine clip '{clip}'");
                }

                SaveManager.Instance.PrefsSave.FastMode = mode;
                Player p0 = state.Players[0];

                // --- T1 Initial State (Idempotent init: Daylight 0.00, IsCharging=true) ---
                await devourer.AfterAddedToRoom();
                await devourer.BeforeCombatStart();

                var eclipse = devourer.Creature.GetPower<ThingsSolarEclipsePower>();
                Assert(eclipse != null, "AfterAddedToRoom must apply ThingsSolarEclipsePower");
                Assert(eclipse!.EclipseStage == 0 && eclipse.IsCharging && MathF.Abs(eclipse.CurrentEclipseProgress) < 0.001f,
                    $"Initial SolarEclipse state mismatch: stage={eclipse.EclipseStage}, charging={eclipse.IsCharging}, prog={eclipse.CurrentEclipseProgress:F2}");
                Assert(bg.ActiveMood == JourneySkyMood.Daylight, $"Initial corridor mood must be Daylight, got {bg.ActiveMood}");
                AssertSolarEclipseShaderState(bg, expectedActive: true, expectedProgress: 0.0f, $"T1_Init/{count}P/{mode}");
                Assert(devourer.NextMove.Id == ThingsEclipseDevourer.SolarPeckOneMoveId,
                    $"T1 intent must be SOLAR_PECK_ONE_MOVE, got {devourer.NextMove.Id}");

                // --- Player T1 (A1 #1): StrikeIronclad (6 base) deals 9 dmg (1.5x Charging!) ---
                {
                    int hpBefore = devourer.Creature.CurrentHp;
                    await PlayCardFromHandAsync<StrikeIronclad>(state, p0, devourer.Creature);
                    int dmgDealt = hpBefore - devourer.Creature.CurrentHp;
                    Assert(dmgDealt == 9,
                        $"Player T1 Charging ({count}P/{mode}): StrikeIronclad expected 6*1.5=9 dmg, got {dmgDealt}");
                }

                // --- Enemy T1: SOLAR_PECK_ONE_MOVE (0->1 [0.38 Dusk], 21 dmg, 15 Block) ---
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    EclipseHits.Clear(); EclipseHitTimes.Clear(); EclipseHitClips.Clear(); EclipseAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await RunEclipseEnemyTurnAsync(state, devourer);

                    Assert(EclipseAttackCommands == 1 && EclipseHitTimes.Count == 1 &&
                           EclipseHitClips[0] == "solar_bite" && Math.Abs(EclipseHitTimes[0] - ThingsEclipseDevourer.SolarBiteRelease) < 0.025,
                        $"T1 SolarPeckOne/{mode}: hit at {EclipseHitClips.FirstOrDefault()}@{EclipseHitTimes.FirstOrDefault():F3}, expected solar_bite@{ThingsEclipseDevourer.SolarBiteRelease:F3}");
                    AssertClipCompleted(sprite, "solar_bite", $"T1_SolarPeckOne/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 21,
                            $"T1 SolarPeckOne/{count}P: expected 21 dmg, got {hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp}");
                    Assert(eclipse.EclipseStage == 1 && eclipse.IsCharging && bg.ActiveMood == JourneySkyMood.Dusk,
                        $"T1 SolarPeckOne: expected stage=1, IsCharging=true, Dusk, got stage={eclipse.EclipseStage}, chg={eclipse.IsCharging}, mood={bg.ActiveMood}");
                    bg._Process(2.0);
                    AssertSolarEclipseShaderState(bg, expectedActive: true, expectedProgress: 0.38f, $"T1_After/{count}P/{mode}");
                    Assert(devourer.Creature.Block == (int)(15 * blockFactor),
                        $"T1 SolarPeckOne/{count}P: expected Block {(int)(15 * blockFactor)}, got {devourer.Creature.Block}");

                    await AdvanceEclipseToPlayerTurnAsync(state, devourer);
                    Assert(devourer.NextMove.Id == ThingsEclipseDevourer.SolarPeckTwoMoveId,
                        $"T2 intent must be SOLAR_PECK_TWO_MOVE, got {devourer.NextMove.Id}");
                    results.Add(new { count, mode = mode.ToString(), turn = 1, move = "SOLAR_PECK_ONE_MOVE", hits = EclipseHits.ToArray() });
                }

                // --- Player T2 (A1 #2): Break ALL Block with Attacks -> 1.5x dmg AND NO interrupt! ---
                {
                    int blockStart = devourer.Creature.Block;
                    int hpStart = devourer.Creature.CurrentHp;
                    Assert(blockStart > 0, $"Player T2 ({count}P/{mode}): expected active Block from T1");

                    int strikesPlayed = 0;
                    while (devourer.Creature.Block > 0 || devourer.Creature.CurrentHp == hpStart)
                    {
                        int bBefore = devourer.Creature.Block;
                        int hBefore = devourer.Creature.CurrentHp;
                        await PlayCardFromHandAsync<StrikeIronclad>(state, p0, devourer.Creature);
                        int absorbed = bBefore - devourer.Creature.Block;
                        int unblocked = hBefore - devourer.Creature.CurrentHp;
                        Assert(absorbed + unblocked == 9,
                            $"Player T2 Charging ({count}P/{mode}): Strike expected 9 total dmg (1.5x), got {absorbed}+{unblocked}");
                        strikesPlayed++;
                        Assert(strikesPlayed <= 16, "Safety guard: too many strikes needed to break Block");
                    }

                    Assert(devourer.Creature.Block == 0 && devourer.Creature.CurrentHp < hpStart,
                        $"Player T2 ({count}P/{mode}): Block must be fully broken");
                    Assert(devourer.NextMove.Id == ThingsEclipseDevourer.SolarPeckTwoMoveId &&
                           !devourer.NextMove.Intents.Any(static i => i is StunIntent),
                        $"A1 VIOLATION ({count}P/{mode}): Breaking Block must NOT interrupt SOLAR_PECK_TWO_MOVE (got {devourer.NextMove.Id})");
                    Assert(eclipse.EclipseStage == 1 && eclipse.IsCharging,
                        $"A1 VIOLATION ({count}P/{mode}): Breaking Block must keep EclipseStage=1 & IsCharging=true");
                }

                // --- Enemy T2: SOLAR_PECK_TWO_MOVE (1->2 [0.74 Crimson], 22 dmg, 17 Block) ---
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    EclipseHits.Clear(); EclipseHitTimes.Clear(); EclipseHitClips.Clear(); EclipseAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await RunEclipseEnemyTurnAsync(state, devourer);

                    Assert(EclipseAttackCommands == 1 && EclipseHitTimes.Count == 1 &&
                           EclipseHitClips[0] == "solar_bite" && Math.Abs(EclipseHitTimes[0] - ThingsEclipseDevourer.SolarBiteRelease) < 0.025,
                        $"T2 SolarPeckTwo/{mode}: hit at {EclipseHitClips.FirstOrDefault()}@{EclipseHitTimes.FirstOrDefault():F3}");
                    AssertClipCompleted(sprite, "solar_bite", $"T2_SolarPeckTwo/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 22,
                            $"T2 SolarPeckTwo/{count}P: expected 22 dmg, got {hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp}");
                    Assert(eclipse.EclipseStage == 2 && eclipse.IsCharging && bg.ActiveMood == JourneySkyMood.Dusk,
                        $"T2 SolarPeckTwo: expected stage=2, IsCharging=true, Dusk, got stage={eclipse.EclipseStage}, chg={eclipse.IsCharging}, mood={bg.ActiveMood}");
                    bg._Process(2.0);
                    AssertSolarEclipseShaderState(bg, expectedActive: true, expectedProgress: 0.74f, $"T2_After/{count}P/{mode}");
                    Assert(devourer.Creature.Block == (int)(17 * blockFactor),
                        $"T2 SolarPeckTwo/{count}P: expected Block {(int)(17 * blockFactor)}, got {devourer.Creature.Block}");

                    await AdvanceEclipseToPlayerTurnAsync(state, devourer);
                    Assert(devourer.NextMove.Id == ThingsEclipseDevourer.EclipseDescentMoveId,
                        $"T3 intent must be ECLIPSE_DESCENT_MOVE, got {devourer.NextMove.Id}");
                    results.Add(new { count, mode = mode.ToString(), turn = 2, move = "SOLAR_PECK_TWO_MOVE", hits = EclipseHits.ToArray() });
                }

                // --- Enemy T3: ECLIPSE_DESCENT_MOVE (18 dmg BEFORE Str, 2->3 [1.00 Total Eclipse], 18 Block, +5 Str, TotalEclipse(5)) ---
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    EclipseHits.Clear(); EclipseHitTimes.Clear(); EclipseHitClips.Clear(); EclipseAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await RunEclipseEnemyTurnAsync(state, devourer);

                    Assert(EclipseAttackCommands == 1 && EclipseHitTimes.Count == 1 &&
                           EclipseHitClips[0] == "eclipse_ascend" && Math.Abs(EclipseHitTimes[0] - ThingsEclipseDevourer.EclipseAscendRelease) < 0.025,
                        $"T3 EclipseDescent/{mode}: hit at {EclipseHitClips.FirstOrDefault()}@{EclipseHitTimes.FirstOrDefault():F3}, expected eclipse_ascend@{ThingsEclipseDevourer.EclipseAscendRelease:F3}");
                    AssertClipCompleted(sprite, "eclipse_ascend", $"T3_EclipseDescent/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 18,
                            $"T3 EclipseDescent/{count}P: expected exact 18 dmg (before +5 Str), got {hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp}");
                    Assert(eclipse.EclipseStage == 3 && !eclipse.IsCharging && bg.ActiveMood == JourneySkyMood.StarryNight,
                        $"T3 EclipseDescent: expected stage=3, IsCharging=false, StarryNight, got stage={eclipse.EclipseStage}, chg={eclipse.IsCharging}, mood={bg.ActiveMood}");
                    Assert(MathF.Abs(bg.SolarEclipseProgress - 1.0f) < 0.005f,
                        $"T3 EclipseDescent: expected corridor SolarEclipseProgress==1.0, got {bg.SolarEclipseProgress:F3}");
                    bg._Process(2.0);
                    AssertSolarEclipseShaderState(bg, expectedActive: true, expectedProgress: 1.0f, $"T3_After/{count}P/{mode}");
                    Assert(devourer.Creature.Block == (int)(18 * blockFactor),
                        $"T3 EclipseDescent/{count}P: expected Block {(int)(18 * blockFactor)}, got {devourer.Creature.Block}");
                    Assert(devourer.Creature.GetPowerAmount<StrengthPower>() == 5 && eclipse.EclipseBonusStrength == 5,
                        $"T3 EclipseDescent: expected Str=5 & EclipseBonus=5, got Str={devourer.Creature.GetPowerAmount<StrengthPower>()}, Bonus={eclipse.EclipseBonusStrength}");
                    Assert(devourer.Creature.GetPowerAmount<ThingsTotalEclipsePower>() == 5,
                        $"T3 EclipseDescent: expected ThingsTotalEclipsePower(5), got {devourer.Creature.GetPowerAmount<ThingsTotalEclipsePower>()}");

                    await AdvanceEclipseToPlayerTurnAsync(state, devourer);
                    Assert(devourer.NextMove.Id == ThingsEclipseDevourer.EclipseRendMoveId,
                        $"T4 intent must be ECLIPSE_REND_MOVE, got {devourer.NextMove.Id}");
                    results.Add(new { count, mode = mode.ToString(), turn = 3, move = "ECLIPSE_DESCENT_MOVE", hits = EclipseHits.ToArray() });
                }

                // --- Player T4 (A2): FULL player Defend (5 Block, NOT halved!) + 1.0x Strike + reactive +5 Corona Block! ---
                {
                    Assert(p0.Creature.Block == 0, "Player T4: player Block must start at 0");
                    await PlayCardFromHandAsync<DefendIronclad>(state, p0, null);
                    Assert(p0.Creature.Block == 5,
                        $"A2 VIOLATION ({count}P/{mode}): Player DefendIronclad must grant FULL 5 Block (NOT halved!), got {p0.Creature.Block}");
                    p0.Creature.LoseBlockInternal(p0.Creature.Block);

                    // 1) Blocked hit still triggers ThingsTotalEclipsePower(+5 Corona Block) and deals exact 1.0x (6 dmg)!
                    int blockBefore = devourer.Creature.Block;
                    int hpBeforeBlocked = devourer.Creature.CurrentHp;
                    await PlayCardFromHandAsync<StrikeIronclad>(state, p0, devourer.Creature);
                    Assert(devourer.Creature.CurrentHp == hpBeforeBlocked && devourer.Creature.Block == blockBefore - 6 + 5,
                        $"Player T4 Blocked Strike ({count}P/{mode}): expected 6 dmg absorbed + 5 Corona Block ({blockBefore - 1}), got block={devourer.Creature.Block}, hpDelta={hpBeforeBlocked - devourer.Creature.CurrentHp}");

                    // 2) Unblocked hit deals exact 6 dmg (1.0x, NOT 1.5x!) AND immediately grants +5 Corona Block!
                    devourer.Creature.LoseBlockInternal(devourer.Creature.Block);
                    int hpBeforeUnblocked = devourer.Creature.CurrentHp;
                    await PlayCardFromHandAsync<StrikeIronclad>(state, p0, devourer.Creature);
                    int dmgDealt = hpBeforeUnblocked - devourer.Creature.CurrentHp;
                    Assert(dmgDealt == 6,
                        $"Player T4 Total Eclipse ({count}P/{mode}): Strike must deal 6 dmg (1.0x, NOT 1.5x!), got {dmgDealt}");
                    Assert(devourer.Creature.Block == 5,
                        $"Player T4 Total Eclipse ({count}P/{mode}): ThingsTotalEclipsePower must immediately grant +5 Corona Block, got {devourer.Creature.Block}");
                }

                // --- Enemy T4: ECLIPSE_REND_MOVE (2 x (14+5) = 38 dmg, 15 Block) ---
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    EclipseHits.Clear(); EclipseHitTimes.Clear(); EclipseHitClips.Clear(); EclipseAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await RunEclipseEnemyTurnAsync(state, devourer);

                    Assert(EclipseAttackCommands == 1, $"T4 EclipseRend/{mode}: expected 1 native AttackCommand, got {EclipseAttackCommands}");
                    Assert(EclipseHitTimes.Count == 2, $"T4 EclipseRend/{mode}: expected 2 hits, got {EclipseHitTimes.Count}");
                    for (int h = 0; h < 2; h++)
                    {
                        Assert(EclipseHitClips[h] == "eclipse_rend" &&
                               Math.Abs(EclipseHitTimes[h] - ThingsEclipseDevourer.EclipseRendContacts[h]) < 0.025,
                            $"T4 EclipseRend/{mode}: hit {h} at {EclipseHitClips[h]}@{EclipseHitTimes[h]:F3}, expected eclipse_rend@{ThingsEclipseDevourer.EclipseRendContacts[h]:F3}");
                    }
                    AssertClipCompleted(sprite, "eclipse_rend", $"T4_EclipseRend/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 38,
                            $"T4 EclipseRend/{count}P: expected 2*(14+5)=38 dmg, got {hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp}");
                    Assert(devourer.Creature.Block == (int)(15 * blockFactor),
                        $"T4 EclipseRend/{count}P: expected Block {(int)(15 * blockFactor)}, got {devourer.Creature.Block}");

                    await AdvanceEclipseToPlayerTurnAsync(state, devourer);
                    Assert(devourer.NextMove.Id == ThingsEclipseDevourer.SolarExhaleMoveId &&
                           devourer.NextMove.Intents.Any(static i => i is BuffIntent),
                        $"T5 intent must be SOLAR_EXHALE_MOVE with BuffIntent, got {devourer.NextMove.Id}");
                    results.Add(new { count, mode = mode.ToString(), turn = 4, move = "ECLIPSE_REND_MOVE", hits = EclipseHits.ToArray() });
                }

                // --- Enemy T5: SOLAR_EXHALE_MOVE (29+5=34 dmg -> strips TotalEclipse & Eclipse Str, grants +2 permanent Str, resets 3->0 Daylight!) ---
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    EclipseHits.Clear(); EclipseHitTimes.Clear(); EclipseHitClips.Clear(); EclipseAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await RunEclipseEnemyTurnAsync(state, devourer);

                    Assert(EclipseAttackCommands == 1 && EclipseHitTimes.Count == 1 &&
                           EclipseHitClips[0] == "solar_exhale" && Math.Abs(EclipseHitTimes[0] - ThingsEclipseDevourer.SolarExhaleContact) < 0.025,
                        $"T5 SolarExhale/{mode}: hit at {EclipseHitClips.FirstOrDefault()}@{EclipseHitTimes.FirstOrDefault():F3}, expected solar_exhale@{ThingsEclipseDevourer.SolarExhaleContact:F3}");
                    AssertClipCompleted(sprite, "solar_exhale", $"T5_SolarExhale/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 34,
                            $"T5 SolarExhale/{count}P: expected 29+5=34 dmg, got {hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp}");
                    Assert(eclipse.EclipseStage == 0 && eclipse.IsCharging && bg.ActiveMood == JourneySkyMood.Daylight,
                        $"T5 SolarExhale: expected reset stage=0, IsCharging=true, Daylight, got stage={eclipse.EclipseStage}, chg={eclipse.IsCharging}, mood={bg.ActiveMood}");
                    Assert(MathF.Abs(bg.SolarEclipseProgress) < 0.005f,
                        $"T5 SolarExhale: expected corridor SolarEclipseProgress==0.0, got {bg.SolarEclipseProgress:F3}");
                    bg._Process(2.0);
                    AssertSolarEclipseShaderState(bg, expectedActive: true, expectedProgress: 0.0f, $"T5_After/{count}P/{mode}");
                    Assert(!devourer.Creature.HasPower<ThingsTotalEclipsePower>(),
                        "T5 SolarExhale must remove ThingsTotalEclipsePower");
                    Assert(devourer.Creature.GetPowerAmount<StrengthPower>() == 2 && eclipse.EclipseBonusStrength == 0,
                        $"T5 SolarExhale must strip tracked Eclipse Str and grant +2 permanent Str (Str={devourer.Creature.GetPowerAmount<StrengthPower>()}, Bonus={eclipse.EclipseBonusStrength})");

                    await AdvanceEclipseToPlayerTurnAsync(state, devourer);
                    Assert(devourer.NextMove.Id == ThingsEclipseDevourer.SolarPeckOneMoveId,
                        $"T6 intent must loop cleanly back to SOLAR_PECK_ONE_MOVE, got {devourer.NextMove.Id}");
                    results.Add(new { count, mode = mode.ToString(), turn = 5, move = "SOLAR_EXHALE_MOVE", hits = EclipseHits.ToArray() });
                }

                // --- Player T6 (Cycle 2 Charging Turn 1): 1.5x vulnerability re-opens! ---
                {
                    int hpBefore = devourer.Creature.CurrentHp;
                    await PlayCardFromHandAsync<StrikeIronclad>(state, p0, devourer.Creature);
                    int dmgDealt = hpBefore - devourer.Creature.CurrentHp;
                    Assert(dmgDealt == 9,
                        $"Player T6 Cycle 2 Charging ({count}P/{mode}): StrikeIronclad expected 6*1.5=9 dmg, got {dmgDealt}");
                }

                // --- Death clip & clean teardown ---
                {
                    // Set eclipse mid-stage before lethal hit so we verify death restores Daylight cleanly.
                    eclipse.SetEclipseStage(2, instant: true, fadeSeconds: 0f);
                    Assert(MathF.Abs(bg.SolarEclipseProgress - 0.74f) < 0.005f, "Pre-death eclipse stage setup failed");

                    animator.SetTrigger("Dead");
                    AdvanceAction(.4);
                    using (var deadTrack = new MegaSprite(sprite).GetAnimationState().GetCurrent(0))
                        Assert(deadTrack != null && deadTrack.GetAnimationName() == "die",
                            $"Dead trigger did not enter die clip ({count}P/{mode})");

                    await CreatureCmd.Damage(Choice, devourer.Creature, 100000m,
                        ValueProp.Unpowered | ValueProp.Unblockable, p0.Creature);
                    Assert(devourer.Creature.IsDead, "Eclipse Devourer should be dead after lethal hit");
                    Assert(MathF.Abs(bg.SolarEclipseProgress) < 0.005f && bg.ActiveMood == JourneySkyMood.Daylight,
                        $"Killing Eclipse Devourer must restore Daylight (prog={bg.SolarEclipseProgress:F2}, mood={bg.ActiveMood})");

                    nodes.Clear();
                    ActionRoom = null;
                    node.QueueFree();
                    typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, null);
                    bg.QueueFree();
                    ActionSprites = [];
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }

                DeactivateSyntheticCombat();
            }

            // 2. Ascension 9 (ToughEnemies + DeadlyEnemies) scaling & external Strength preservation check!
            {
                var (stateA9, devourerA9) = EclipseDevourerScenario(1, ascension: 9, seed: "eclipse-devourer-a9");
                await devourerA9.AfterAddedToRoom();
                await devourerA9.BeforeCombatStart();
                var ecA9 = devourerA9.Creature.GetPower<ThingsSolarEclipsePower>()!;
                Player pA9 = stateA9.Players[0];
                Assert(devourerA9.Creature.MaxHp == 368, $"A9 MaxHp expected 368, got {devourerA9.Creature.MaxHp}");

                // Inject +3 external Strength NOT tracked by SolarEclipse -> Solar Exhale must preserve exact +3 (plus +2 permanent = 5)!
                await PowerCmd.Apply<StrengthPower>(Choice, devourerA9.Creature, 3m, pA9.Creature, null, silent: true);

                // T1: 24 + 3(ext) = 27 dmg, 19 Block
                int hp = pA9.Creature.CurrentHp;
                await RunEclipseEnemyTurnAsync(stateA9, devourerA9);
                Assert(hp - pA9.Creature.CurrentHp == 27, $"A9 T1 dmg expected 27, got {hp - pA9.Creature.CurrentHp}");
                Assert(devourerA9.Creature.Block == 19, $"A9 T1 Block expected 19, got {devourerA9.Creature.Block}");
                await AdvanceEclipseToPlayerTurnAsync(stateA9, devourerA9);

                // T2: 26 + 3 = 29 dmg, 21 Block
                hp = pA9.Creature.CurrentHp;
                await RunEclipseEnemyTurnAsync(stateA9, devourerA9);
                Assert(hp - pA9.Creature.CurrentHp == 29, $"A9 T2 dmg expected 29, got {hp - pA9.Creature.CurrentHp}");
                Assert(devourerA9.Creature.Block == 21, $"A9 T2 Block expected 21, got {devourerA9.Creature.Block}");
                await AdvanceEclipseToPlayerTurnAsync(stateA9, devourerA9);

                // T3: 21 + 3 = 24 dmg (before +6 Eclipse Str), 22 Block, Str -> 9 (EclipseBonus=6), TotalEclipse(6)
                hp = pA9.Creature.CurrentHp;
                await RunEclipseEnemyTurnAsync(stateA9, devourerA9);
                Assert(hp - pA9.Creature.CurrentHp == 24, $"A9 T3 dmg expected 24, got {hp - pA9.Creature.CurrentHp}");
                Assert(devourerA9.Creature.Block == 22, $"A9 T3 Block expected 22, got {devourerA9.Creature.Block}");
                Assert(devourerA9.Creature.GetPowerAmount<StrengthPower>() == 9 && ecA9.EclipseBonusStrength == 6,
                    $"A9 T3 Str mismatch: Str={devourerA9.Creature.GetPowerAmount<StrengthPower>()}, Bonus={ecA9.EclipseBonusStrength}");
                Assert(devourerA9.Creature.GetPowerAmount<ThingsTotalEclipsePower>() == 6,
                    $"A9 T3 ThingsTotalEclipsePower expected 6, got {devourerA9.Creature.GetPowerAmount<ThingsTotalEclipsePower>()}");
                await AdvanceEclipseToPlayerTurnAsync(stateA9, devourerA9);

                // Player T4 A9: Full 5 Defend Block + 1.0x Strike (6 dmg) + +6 Corona Block!
                await PlayCardFromHandAsync<DefendIronclad>(stateA9, pA9, null);
                Assert(pA9.Creature.Block == 5, $"A9 Player T4 Defend expected full 5 Block, got {pA9.Creature.Block}");
                pA9.Creature.LoseBlockInternal(pA9.Creature.Block);

                devourerA9.Creature.LoseBlockInternal(devourerA9.Creature.Block);
                int devHpBefore = devourerA9.Creature.CurrentHp;
                await PlayCardFromHandAsync<StrikeIronclad>(stateA9, pA9, devourerA9.Creature);
                Assert(devHpBefore - devourerA9.Creature.CurrentHp == 6 && devourerA9.Creature.Block == 6,
                    $"A9 Player T4 Total Eclipse Strike expected 6 dmg & +6 Corona Block, got dmg={devHpBefore - devourerA9.Creature.CurrentHp}, blk={devourerA9.Creature.Block}");

                // T4: (16 + 9) * 2 = 50 dmg, 19 Block
                hp = pA9.Creature.CurrentHp;
                await RunEclipseEnemyTurnAsync(stateA9, devourerA9);
                Assert(hp - pA9.Creature.CurrentHp == 50, $"A9 T4 dmg expected 50, got {hp - pA9.Creature.CurrentHp}");
                Assert(devourerA9.Creature.Block == 19, $"A9 T4 Block expected 19, got {devourerA9.Creature.Block}");
                await AdvanceEclipseToPlayerTurnAsync(stateA9, devourerA9);

                // T5: 34 + 9 = 43 dmg -> strips exact 6 Eclipse Str (preserving +3 external Str!) + grants +2 permanent Str (total 5), removes TotalEclipse, resets stage 0!
                hp = pA9.Creature.CurrentHp;
                await RunEclipseEnemyTurnAsync(stateA9, devourerA9);
                Assert(hp - pA9.Creature.CurrentHp == 43, $"A9 T5 dmg expected 43, got {hp - pA9.Creature.CurrentHp}");
                Assert(devourerA9.Creature.GetPowerAmount<StrengthPower>() == 5 && ecA9.EclipseBonusStrength == 0,
                    $"A9 T5 SolarExhale must strip exact 6 Eclipse Str, preserve +3 external Str, and grant +2 permanent Str (got Str={devourerA9.Creature.GetPowerAmount<StrengthPower>()}, Bonus={ecA9.EclipseBonusStrength})");
                Assert(!devourerA9.Creature.HasPower<ThingsTotalEclipsePower>(), "A9 T5 must remove ThingsTotalEclipsePower");
                Assert(ecA9.EclipseStage == 0 && ecA9.IsCharging, "A9 T5 must reset to Stage 0 Charging");

                await AdvanceEclipseToPlayerTurnAsync(stateA9, devourerA9);
                devHpBefore = devourerA9.Creature.CurrentHp;
                await PlayCardFromHandAsync<StrikeIronclad>(stateA9, pA9, devourerA9.Creature);
                Assert(devHpBefore - devourerA9.Creature.CurrentHp == 9,
                    $"A9 Player T6 Cycle 2 Charging Strike expected 9 dmg (1.5x), got {devHpBefore - devourerA9.Creature.CurrentHp}");

                DeactivateSyntheticCombat();
            }
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
        }

        File.WriteAllText(Path.Combine(output, "measurements.json"),
            JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print("ThingsEclipseDevourer action regression: PASS");
    }
}
