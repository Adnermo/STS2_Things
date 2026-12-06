// Native headless gameplay regression + live Overgrowth Godot 4.5.1 1080p preview renderer
// for the Act 1 Overgrowth hanging-branch insect family:
//   - ThingsHangingWormsWeak (2x ThingsHangingWorm: default + moss skin, staggered Bite/Curl)
//   - ThingsHangingCocoonWeak (1x ThingsHangingCocoon: Plating natural decay + non-runaway Harden)
//   - ThingsBloodwingMothNormal (1x ThingsBloodwingMoth: per-turn InvertedSuspend -50% + CocoonWeave AfterBlockCleared + NoRepeatBag)
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Hooks;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static string OvergrowthHangingOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--overgrowth-hanging-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/overgrowth-hanging-verify", subdir);
    }

    private static bool OvergrowthHangingCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not (ThingsHangingWorm or ThingsHangingCocoon or ThingsBloodwingMoth) && !__instance.IsPlayer)
            return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static CombatState BuildOvergrowthHangingScenario(
        EncounterModel encounter,
        int playerCount,
        int ascension,
        string seed,
        out List<MonsterModel> spawnedMonsters)
    {
        var players = Enumerable.Range(1, playerCount)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);

        var mutableEnc = (EncounterModel)encounter.ToMutable();
        mutableEnc.GenerateMonstersWithSlots(run);
        var room = new CombatRoom(mutableEnc, run);
        run.PushRoom(room);

        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(1000);
            player.Creature.SetCurrentHpInternal(1000);
        }

        spawnedMonsters = new List<MonsterModel>();
        foreach (var (monster, slot) in mutableEnc.MonstersWithSlots)
        {
            var creature = room.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
            room.CombatState.AddCreature(creature);
            spawnedMonsters.Add(monster);
        }

        ActivateSyntheticCombat(room.CombatState);
        return room.CombatState;
    }

    private static async Task StartOvergrowthHangingCombatAsync(CombatState state, IReadOnlyList<MonsterModel> monsters)
    {
        foreach (MonsterModel m in monsters)
        {
            await m.BeforeCombatStart();
            await m.AfterAddedToRoom();
            m.SetUpForCombat();
            m.Creature.OnSideSwitch();
            m.RollMove(state.PlayerCreatures);
        }

        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
    }

    private static async Task StepOvergrowthHangingEnemyTurnAsync(CombatState state, IReadOnlyList<MonsterModel> monsters)
    {
        // End player turn -> Start enemy turn (exact CombatManager.cs order)
        await Hook.BeforeSideTurnEnd(state, CombatSide.Player, state.PlayerCreatures);
        await Hook.AfterSideTurnEnd(state, CombatSide.Player, state.PlayerCreatures);

        state.CurrentSide = CombatSide.Enemy;
        Creature[] living = state.Enemies.Where(e => e.IsAlive).ToArray();
        foreach (Creature e in living) e.BeforeTurnStart(CombatSide.Enemy);
        await Hook.BeforeSideTurnStart(state, CombatSide.Enemy, living);

        foreach (Creature e in living)
        {
            if (!e.IsAlive) continue;
            await e.AfterTurnStart(CombatSide.Enemy);
            await Hook.AfterBlockCleared(state, e);
        }

        await Hook.AfterSideTurnStart(state, CombatSide.Enemy, living);

        foreach (MonsterModel m in monsters)
        {
            if (m.Creature.IsAlive)
            {
                await m.Creature.TakeTurn();
            }
        }

        await Hook.BeforeSideTurnEnd(state, CombatSide.Enemy, state.Enemies.Where(e => e.IsAlive).ToArray());
        await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, state.Enemies.Where(e => e.IsAlive).ToArray());

        foreach (MonsterModel m in monsters)
        {
            if (m.Creature.IsAlive)
            {
                m.Creature.OnSideSwitch();
                m.RollMove(state.PlayerCreatures);
            }
        }

        state.RoundNumber++;
        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        foreach (Creature p in state.PlayerCreatures)
        {
            if (!p.IsAlive) continue;
            await p.AfterTurnStart(CombatSide.Player);
            await Hook.AfterBlockCleared(state, p);
        }
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
    }

    private async Task VerifyOvergrowthHanging()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = OvergrowthHangingOutput(root, "verify");
        Directory.CreateDirectory(output);

        var checks = new List<string>();
        void Check(bool cond, string msg)
        {
            if (!cond) throw new InvalidOperationException("ASSERT FAILED: " + msg);
            checks.Add("OK: " + msg);
        }

        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");

        var spineStatus = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Check(spineStatus is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded,
            $"Suite 0: Spine GDExtension loaded ({spineStatus})");

        var harmony = new Harmony("Things.OvergrowthHanging.Verify");
        Type ogPoolPatch = AccessTools.TypeByName("STS2_Things.Hooks.OvergrowthEncounterPoolPatch")!;
        Type ogBossPatch = AccessTools.TypeByName("STS2_Things.Hooks.OvergrowthBossDiscoveryPatch")!;
        harmony.Patch(AccessTools.Method(typeof(Overgrowth), nameof(Overgrowth.GenerateAllEncounters)),
            postfix: new HarmonyMethod(AccessTools.Method(ogPoolPatch, "Postfix")!));
        harmony.Patch(AccessTools.PropertyGetter(typeof(Overgrowth), nameof(Overgrowth.BossDiscoveryOrder)),
            postfix: new HarmonyMethod(AccessTools.Method(ogBossPatch, "Postfix")!));

        try
        {
            // Suite 0: Registration, Config, Scenes, Spine Skeletons & Power Assets
            var encWorms = ModelDb.Encounter<ThingsHangingWormsWeak>();
            var encCocoon = ModelDb.Encounter<ThingsHangingCocoonWeak>();
            var encMoth = ModelDb.Encounter<ThingsBloodwingMothNormal>();
            var monWorm = ModelDb.Monster<ThingsHangingWorm>();
            var monCocoon = ModelDb.Monster<ThingsHangingCocoon>();
            var monMoth = ModelDb.Monster<ThingsBloodwingMoth>();

            var ogAll = ModelDb.Act<Overgrowth>().GenerateAllEncounters().ToList();
            var ogBosses = ModelDb.Act<Overgrowth>().BossDiscoveryOrder.ToList();
            Check(ogAll.Any(e => e.Id == encWorms.Id) && ogAll.Any(e => e.Id == encCocoon.Id) && ogAll.Any(e => e.Id == encMoth.Id),
                "Suite 0: All 3 hanging encounters registered in Overgrowth.GenerateAllEncounters()");
            Check(!ogBosses.Any(e => e.Id == encWorms.Id || e.Id == encCocoon.Id || e.Id == encMoth.Id),
                "Suite 0: Hanging encounters do NOT leak into Overgrowth.BossDiscoveryOrder");
            Check(encWorms.IsWeak && encCocoon.IsWeak && !encMoth.IsWeak,
                "Suite 0: Pool tiers match (Worms=Weak, Cocoon=Weak, BloodwingMoth=Normal)");

            Check(EncounterSelectionPolicy.EnabledKey(encWorms) == ThingsModConfig.EncounterHangingWormsWeakEnabled
                && EncounterSelectionPolicy.EnabledKey(encCocoon) == ThingsModConfig.EncounterHangingCocoonWeakEnabled
                && EncounterSelectionPolicy.EnabledKey(encMoth) == ThingsModConfig.EncounterBloodwingMothNormalEnabled,
                "Suite 0: EncounterSelectionPolicy EnabledKey resolves for all 3 encounters");

            foreach (var (scenePath, slots) in new (string, string[])[]
            {
                ("res://scenes/encounters/things_hanging_worms_weak.tscn", ["left", "right"]),
                ("res://scenes/encounters/things_hanging_cocoon_weak.tscn", ["center"]),
                ("res://scenes/encounters/things_bloodwing_moth_normal.tscn", ["center"]),
            })
            {
                var encNode = GD.Load<PackedScene>(scenePath).Instantiate<NHangingBranchEncounterVisuals>();
                AddChild(encNode);
                try
                {
                    foreach (string s in slots)
                    {
                        Marker2D? m = encNode.GetNodeOrNull<Marker2D>(s);
                        Check(m != null, $"Suite 0: {scenePath} has direct Marker2D '{s}'");
                        Check(encNode.TryGetBranchAnchorGlobalPosition(s, out Vector2 anchor) && anchor.Y < m!.Position.Y - 400f,
                            $"Suite 0: {scenePath} branch anchor '{s}' ({anchor}) sits >400px above floor slot ({m!.Position})");
                    }
                }
                finally
                {
                    RemoveChild(encNode);
                    encNode.Free();
                }
            }

            string[] reqAnims = ["idle_loop", "attack", "cast", "hurt", "die", "summon", "power_up", "revive"];
            foreach (string slug in new[] { "hanging_worm", "hanging_cocoon", "bloodwing_moth" })
            {
                var vis = GD.Load<PackedScene>($"res://scenes/creature_visuals/{slug}.tscn").Instantiate<NHangingCreatureVisuals>();
                try
                {
                    Node? sp = vis.GetNodeOrNull("Visuals");
                    Check(sp != null && sp.GetClass() == "SpineSprite", $"Suite 0: {slug}.tscn has SpineSprite Visuals");
                    GodotObject? skelData = sp!.Get("skeleton_data_res").AsGodotObject();
                    Check(skelData != null, $"Suite 0: {slug}.tscn skeleton_data_res loaded");
                    foreach (string a in reqAnims)
                    {
                        Check(skelData!.Call("find_animation", a).AsGodotObject() != null,
                            $"Suite 0: {slug} Spine skeleton exposes '{a}'");
                    }
                    if (slug == "hanging_worm")
                    {
                        Check(skelData!.Call("find_skin", "moss").AsGodotObject() != null,
                            "Suite 0: hanging_worm Spine skeleton exposes 'moss' skin");
                    }
                }
                finally
                {
                    vis.Free();
                }
            }

            Check(monMoth.AssetPaths.Contains(ModelDb.Power<ThingsInvertedSuspendPower>().ResolvedBigIconPath)
                && monMoth.AssetPaths.Contains(ModelDb.Power<ThingsCocoonWeavePower>().ResolvedBigIconPath),
                "Suite 0: BloodwingMoth.AssetPaths preloads both custom power big icons");

            GD.Print("[OvergrowthHanging] Suite 0 (Registration, Scenes, Spine & Preload): PASS");

            // Suite 1: 2x Hanging Worms Weak (staggered Bite/Curl, moss skin, A0 & A9)
            {
                var state = BuildOvergrowthHangingScenario(encWorms, playerCount: 1, ascension: 0, seed: "oh-worms-a0", out var mons);
                try
                {
                    await StartOvergrowthHangingCombatAsync(state, mons);
                    Check(mons.Count == 2 && mons[0] is ThingsHangingWorm && mons[1] is ThingsHangingWorm,
                        "Suite 1: Worms encounter spawns 2x ThingsHangingWorm");
                    var wLeft = (ThingsHangingWorm)mons[0];
                    var wRight = (ThingsHangingWorm)mons[1];
                    Check(!wLeft.StartWithCurl && !wLeft.UseMossSkin && wRight.StartWithCurl && wRight.UseMossSkin,
                        "Suite 1: Left worm starts Bite (default skin), right worm starts Curl (moss skin)");
                    Check(wLeft.Creature.MaxHp is >= 20 and <= 23 && wRight.Creature.MaxHp is >= 20 and <= 23,
                        $"Suite 1: A0 Worm HP in 20..23 (left={wLeft.Creature.MaxHp}, right={wRight.Creature.MaxHp})");
                    Check(wLeft.NextMove.Id == "BITE_MOVE" && wRight.NextMove.Id == "CURL_MOVE",
                        $"Suite 1: T1 staggered moves (left={wLeft.NextMove.Id}, right={wRight.NextMove.Id})");

                    int hp0 = state.PlayerCreatures[0].CurrentHp;
                    await StepOvergrowthHangingEnemyTurnAsync(state, mons);
                    int dmgT1 = hp0 - state.PlayerCreatures[0].CurrentHp;
                    Check(dmgT1 == 4, $"Suite 1: A0 T1 staggered damage == 4 (2x2), got {dmgT1}");
                    Check(wRight.Creature.Block == 4 && wRight.Creature.GetPowerAmount<StrengthPower>() == 1,
                        $"Suite 1: A0 T1 right worm Curl granted +4 Blk & +1 Str (blk={wRight.Creature.Block}, str={wRight.Creature.GetPowerAmount<StrengthPower>()})");
                    Check(wLeft.NextMove.Id == "CURL_MOVE" && wRight.NextMove.Id == "BITE_MOVE",
                        "Suite 1: T2 alternated moves cleanly");

                    int hp1 = state.PlayerCreatures[0].CurrentHp;
                    await StepOvergrowthHangingEnemyTurnAsync(state, mons);
                    int dmgT2 = hp1 - state.PlayerCreatures[0].CurrentHp;
                    Check(dmgT2 == 6, $"Suite 1: A0 T2 buffed right worm Bite == 6 (3x2), got {dmgT2}");
                }
                finally
                {
                    DeactivateSyntheticCombat();
                }

                // A9 check (2x3 hits, +5 Blk)
                var stateA9 = BuildOvergrowthHangingScenario(encWorms, playerCount: 1, ascension: 9, seed: "oh-worms-a9", out var monsA9);
                try
                {
                    await StartOvergrowthHangingCombatAsync(stateA9, monsA9);
                    int hp0 = stateA9.PlayerCreatures[0].CurrentHp;
                    await StepOvergrowthHangingEnemyTurnAsync(stateA9, monsA9);
                    int dmgT1 = hp0 - stateA9.PlayerCreatures[0].CurrentHp;
                    Check(dmgT1 == 6, $"Suite 1: A9 T1 left worm Bite == 6 (2x3), got {dmgT1}");
                    Check(monsA9[1].Creature.Block == 5, $"Suite 1: A9 T1 right worm Curl Blk == 5 (got {monsA9[1].Creature.Block})");
                }
                finally
                {
                    DeactivateSyntheticCombat();
                }
            }
            GD.Print("[OvergrowthHanging] Suite 1 (2x Hanging Worms Weak A0/A9): PASS");

            // Suite 2: Hanging Cocoon Weak (no initial Plating buff, Harden single-turn Block + 2 Str, A0 & A8)
            {
                var state = BuildOvergrowthHangingScenario(encCocoon, playerCount: 1, ascension: 0, seed: "oh-cocoon-a0", out var mons);
                try
                {
                    await StartOvergrowthHangingCombatAsync(state, mons);
                    var cocoon = (ThingsHangingCocoon)mons[0];
                    Check(cocoon.Creature.MaxHp is >= 26 and <= 29, $"Suite 2: A0 Cocoon HP in 26..29 ({cocoon.Creature.MaxHp})");
                    Check(!cocoon.Creature.HasPower<PlatingPower>() && cocoon.Creature.GetPowerAmount<PlatingPower>() == 0,
                        $"Suite 2: A0 Cocoon must NOT start with Plating (got {cocoon.Creature.GetPowerAmount<PlatingPower>()})");
                    Check(cocoon.NextMove.Id == "SLAM_MOVE", $"Suite 2: Cocoon starts with SLAM_MOVE ({cocoon.NextMove.Id})");

                    int hp0 = state.PlayerCreatures[0].CurrentHp;
                    await StepOvergrowthHangingEnemyTurnAsync(state, mons);
                    Check(hp0 - state.PlayerCreatures[0].CurrentHp == 9,
                        $"Suite 2: A0 T1 Slam deals 9 dmg (got {hp0 - state.PlayerCreatures[0].CurrentHp})");
                    Check(cocoon.NextMove.Id == "HARDEN_MOVE", "Suite 2: T2 transitions to HARDEN_MOVE");

                    await StepOvergrowthHangingEnemyTurnAsync(state, mons);
                    Check(!cocoon.Creature.HasPower<PlatingPower>(),
                        $"Suite 2: Cocoon remains without Plating after Harden (got {cocoon.Creature.GetPowerAmount<PlatingPower>()})");
                    Check(cocoon.Creature.GetPowerAmount<StrengthPower>() == 2,
                        $"Suite 2: Harden granted +2 Strength (got {cocoon.Creature.GetPowerAmount<StrengthPower>()})");
                    Check(cocoon.Creature.Block == 5, $"Suite 2: A0 Harden granted exact 5 Block (got {cocoon.Creature.Block})");

                    int hp2 = state.PlayerCreatures[0].CurrentHp;
                    await StepOvergrowthHangingEnemyTurnAsync(state, mons);
                    Check(hp2 - state.PlayerCreatures[0].CurrentHp == 11,
                        $"Suite 2: A0 T3 buffed Slam deals 11 dmg (9+2 Str, got {hp2 - state.PlayerCreatures[0].CurrentHp})");
                }
                finally
                {
                    DeactivateSyntheticCombat();
                }

                var stateA8 = BuildOvergrowthHangingScenario(encCocoon, playerCount: 1, ascension: 8, seed: "oh-cocoon-a8", out var monsA8);
                try
                {
                    await StartOvergrowthHangingCombatAsync(stateA8, monsA8);
                    var cocoonA8 = (ThingsHangingCocoon)monsA8[0];
                    Check(!cocoonA8.Creature.HasPower<PlatingPower>(),
                        $"Suite 2: A8 Cocoon must NOT start with Plating (got {cocoonA8.Creature.GetPowerAmount<PlatingPower>()})");
                    await StepOvergrowthHangingEnemyTurnAsync(stateA8, monsA8);
                    await StepOvergrowthHangingEnemyTurnAsync(stateA8, monsA8);
                    Check(cocoonA8.Creature.Block == 6, $"Suite 2: A8 Harden granted exact 6 Block (got {cocoonA8.Creature.Block})");
                }
                finally
                {
                    DeactivateSyntheticCombat();
                }

                // Verify NHangingCreatureVisuals elevates %HealthBar to match Bounds.OffsetBottom (same gap as grounded monsters).
                var origPosField = typeof(NCreatureStateDisplay).GetField("_originalPosition", BindingFlags.Instance | BindingFlags.NonPublic);
                var alignMethod = typeof(NHangingCreatureVisuals).GetMethod("AlignStateDisplayVertical", BindingFlags.Instance | BindingFlags.NonPublic);
                Check(alignMethod != null, "Suite 2: NHangingCreatureVisuals.AlignStateDisplayVertical must exist");
                foreach (var (slug, expectedBottom) in new[] { ("hanging_cocoon", -176f), ("hanging_worm", -196f), ("bloodwing_moth", -106f) })
                {
                    var vis = GD.Load<PackedScene>($"res://scenes/creature_visuals/{slug}.tscn").Instantiate<NHangingCreatureVisuals>();
                    var disp = new NCreatureStateDisplay { Position = new Vector2(0f, 12f) };
                    origPosField?.SetValue(disp, new Vector2(0f, 12f));
                    typeof(NCreatureVisuals).GetProperty(nameof(NCreatureVisuals.Bounds))!.SetValue(vis, vis.GetNode<Control>("%Bounds"));
                    alignMethod!.Invoke(vis, [disp]);
                    float expectedY = 12f + expectedBottom;
                    Check(Mathf.IsEqualApprox(disp.Position.Y, expectedY),
                        $"Suite 2: {slug} %HealthBar Y must elevate to {expectedY} (got {disp.Position.Y})");
                    Check(origPosField?.GetValue(disp) is Vector2 orig && Mathf.IsEqualApprox(orig.Y, expectedY),
                        $"Suite 2: {slug} %HealthBar _originalPosition.Y must update to {expectedY}");
                    disp.Free();
                    vis.Free();
                }
            }
            GD.Print("[OvergrowthHanging] Suite 2 (Hanging Cocoon Weak No Plating, Harden & Elevated HP Bar): PASS");

            // Suite 3: Bloodwing Moth Normal (per-turn InvertedSuspend -50%, CocoonWeave AfterBlockCleared, NoRepeatBag, 2p)
            {
                var state = BuildOvergrowthHangingScenario(encMoth, playerCount: 1, ascension: 0, seed: "oh-moth-a0", out var mons);
                try
                {
                    await StartOvergrowthHangingCombatAsync(state, mons);
                    var moth = (ThingsBloodwingMoth)mons[0];
                    Creature player = state.PlayerCreatures[0];

                    Check(moth.Creature.MaxHp is >= 44 and <= 48, $"Suite 3: A0 Moth HP in 44..48 ({moth.Creature.MaxHp})");
                    Check(moth.Creature.HasPower<ThingsInvertedSuspendPower>(), "Suite 3: Moth starts with ThingsInvertedSuspendPower");
                    Check(moth.NextMove.Id == "SILK_BIND_MOVE", $"Suite 3: T1 move is SILK_BIND_MOVE ({moth.NextMove.Id})");

                    // Turn 1 Hit 1 (10 dmg) -> reduced 50% to 5!
                    int hpStart = moth.Creature.CurrentHp;
                    await CreatureCmd.Damage(Choice, moth.Creature, 10m, ValueProp.Move, player);
                    int lost1 = hpStart - moth.Creature.CurrentHp;
                    Check(lost1 == 5, $"Suite 3: T1 Hit 1 (10 dmg) reduced by InvertedSuspend to 5 (got {lost1})");

                    // Turn 1 Hit 2 (10 dmg) -> FULL 10 dmg!
                    int hpAfter1 = moth.Creature.CurrentHp;
                    await CreatureCmd.Damage(Choice, moth.Creature, 10m, ValueProp.Move, player);
                    int lost2 = hpAfter1 - moth.Creature.CurrentHp;
                    Check(lost2 == 10, $"Suite 3: T1 Hit 2 (10 dmg) deals full 10 dmg (got {lost2})");

                    // End T1 -> Moth executes SILK_BIND_MOVE (+1 CocoonWeave)
                    await StepOvergrowthHangingEnemyTurnAsync(state, mons);
                    Check(moth.Creature.GetPowerAmount<ThingsCocoonWeavePower>() == 1,
                        $"Suite 3: T1 Silk Bind applied 1 CocoonWeave (got {moth.Creature.GetPowerAmount<ThingsCocoonWeavePower>()})");
                    Check(moth.NextMove.Id is "BITE_MOVE" or "RAZOR_WING_MOVE",
                        $"Suite 3: T2 after Silk Bind is NOT COCOON_MOVE (got {moth.NextMove.Id})");

                    // Turn 2: InvertedSuspend MUST have reset for new player turn! Test 1-dmg edge case -> halved to 0 AND consumes trigger!
                    int hpT2 = moth.Creature.CurrentHp;
                    await CreatureCmd.Damage(Choice, moth.Creature, 1m, ValueProp.Move, player);
                    int lostT2Hit1 = hpT2 - moth.Creature.CurrentHp;
                    Check(lostT2Hit1 == 0, $"Suite 3: T2 Hit 1 (1 dmg) halved to 0 (got {lostT2Hit1})");

                    int hpT2After1 = moth.Creature.CurrentHp;
                    await CreatureCmd.Damage(Choice, moth.Creature, 6m, ValueProp.Move, player);
                    int lostT2Hit2 = hpT2After1 - moth.Creature.CurrentHp;
                    Check(lostT2Hit2 == 6, $"Suite 3: T2 Hit 2 (6 dmg) after 1-dmg probe deals FULL 6 dmg (got {lostT2Hit2})");

                    // End T2 -> Enemy T2 start: CocoonWeave triggers in AfterBlockCleared -> +7 HP heal & +10 Block surviving block clear!
                    int hpBeforeWeave = moth.Creature.CurrentHp;
                    await StepOvergrowthHangingEnemyTurnAsync(state, mons);
                    Check(!moth.Creature.HasPower<ThingsCocoonWeavePower>(), "Suite 3: CocoonWeave removed on enemy T2 start");
                    Check(moth.Creature.CurrentHp == Math.Min(moth.Creature.MaxHp, hpBeforeWeave + 7),
                        $"Suite 3: CocoonWeave healed +7 HP (before={hpBeforeWeave}, after={moth.Creature.CurrentHp})");
                    Check(moth.Creature.Block == 10,
                        $"Suite 3: CocoonWeave granted 10 Block surviving turn-start block clear (got {moth.Creature.Block})");
                }
                finally
                {
                    DeactivateSyntheticCombat();
                }

                // Multi-seed No-Repeat Bag audit (20 seeds × 10 turns)
                for (int s = 0; s < 20; s++)
                {
                    var st = BuildOvergrowthHangingScenario(encMoth, playerCount: 1, ascension: 0, seed: $"oh-moth-bag-{s}", out var bagMons);
                    try
                    {
                        await StartOvergrowthHangingCombatAsync(st, bagMons);
                        var m = (ThingsBloodwingMoth)bagMons[0];
                        var seq = new List<string> { m.NextMove.Id };
                        for (int turn = 0; turn < 9; turn++)
                        {
                            m.MoveStateMachine!.OnMovePerformed(m.NextMove);
                            m.RollMove(st.PlayerCreatures);
                            seq.Add(m.NextMove.Id);
                        }
                        Check(seq[0] == "SILK_BIND_MOVE", $"Suite 3 bag[{s}]: T1 == SILK_BIND_MOVE");
                        Check(seq[1] != "COCOON_MOVE", $"Suite 3 bag[{s}]: T2 != COCOON_MOVE (got {seq[1]})");
                        for (int b = 0; b < 3; b++)
                        {
                            var bag = seq.Skip(1 + b * 3).Take(3).ToHashSet();
                            Check(bag.Count == 3 && bag.Contains("BITE_MOVE") && bag.Contains("RAZOR_WING_MOVE") && bag.Contains("COCOON_MOVE"),
                                $"Suite 3 bag[{s}] cycle {b}: exact 3-move permutation ({string.Join(",", seq.Skip(1 + b * 3).Take(3))})");
                        }
                        for (int i = 2; i < seq.Count; i++)
                        {
                            Check(seq[i] != seq[i - 1], $"Suite 3 bag[{s}]: no back-to-back repeat at T{i + 1} ({seq[i]})");
                        }
                    }
                    finally
                    {
                        DeactivateSyntheticCombat();
                    }
                }
            }
            GD.Print("[OvergrowthHanging] Suite 3 (Bloodwing Moth Per-Turn InvertedSuspend, CocoonWeave & 20-Seed Bag): PASS");

            // Suite 4: Zero-Detachment Branch-Anchored Ranged Attack Choreography & VFX contract invariants
            {
                SaveManager.Instance.InitPrefsDataForTest();
                SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;
                foreach (string atlasName in new[] { "intent_atlas", "power_atlas", "ui_atlas" })
                {
                    if (!AtlasManager.IsAtlasLoaded(atlasName))
                    {
                        AtlasManager.LoadAtlas(atlasName);
                    }
                }

                var vfxViewport = new SubViewport
                {
                    Size = new Vector2I(1920, 1080),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
                };
                AddChild(vfxViewport);
                try
                {
                    foreach (HangingAttackKind kind in Enum.GetValues<HangingAttackKind>())
                    {
                        float total = HangingAttackChoreography.GetTotalDuration(kind);
                        float hitTime = HangingAttackChoreography.GetHitTime(kind);
                        Vector2 target = HangingAttackChoreography.GetFallbackOffset(kind);
                        bool usesSilk = HangingAttackChoreography.UsesSilkTether(kind);
                        float maxAllowedOffset = HangingAttackChoreography.GetMaxAllowedBranchOffset(kind);
                        IReadOnlyList<float> launches = HangingAttackChoreography.GetLaunchTimes(kind);
                        IReadOnlyList<float> hits = HangingAttackChoreography.GetSpineHitTimes(kind);

                        AttackFlightSample start = HangingAttackChoreography.Evaluate(kind, 0f, target);
                        AttackFlightSample end = HangingAttackChoreography.Evaluate(kind, total, target);
                        AttackFlightSample hit = HangingAttackChoreography.Evaluate(kind, hitTime, target);

                        Check(!usesSilk, $"Suite 4 ({kind}): UsesSilkTether is strictly false (zero stray Line2D tether)");
                        Check(maxAllowedOffset <= 0.5f,
                            $"Suite 4 ({kind}): MaxAllowedBranchOffset enforces zero sliding ({maxAllowedOffset:0.00}px)");
                        Check(HangingAttackChoreography.MaxAllowedExtraRotationRad <= 0.001f,
                            $"Suite 4 ({kind}): MaxAllowedExtraRotationRad enforces zero rotation ({HangingAttackChoreography.MaxAllowedExtraRotationRad:0.0000} rad)");
                        Check(start.LocalPositionOffset.Length() < 0.001f && end.LocalPositionOffset.Length() < 0.001f,
                            $"Suite 4 ({kind}): starts & ends cleanly anchored on branch (start={start.LocalPositionOffset}, end={end.LocalPositionOffset})");
                        Check(start.ZIndexOffset == 0 && end.ZIndexOffset == 0 && hit.ZIndexOffset == HangingAttackChoreography.BranchAttackZIndexOffset,
                            $"Suite 4 ({kind}): ZIndex stays tucked behind foreground branch leaves ({hit.ZIndexOffset})");
                        Check(launches.Count == hits.Count && launches.Count >= 1,
                            $"Suite 4 ({kind}): launch/hit timing tables match ({launches.Count} shots)");

                        float maxOffsetLen = 0f;
                        float maxAbsRot = 0f;
                        float maxSilk = 0f;
                        float minFloorHeight = float.MaxValue;
                        float maxFloorHeight = float.MinValue;
                        for (float t = 0f; t <= total + 0.001f; t += 0.02f)
                        {
                            AttackFlightSample sample = HangingAttackChoreography.Evaluate(kind, t, target);
                            maxOffsetLen = MathF.Max(maxOffsetLen, sample.LocalPositionOffset.Length());
                            maxAbsRot = MathF.Max(maxAbsRot, MathF.Abs(sample.ExtraRotationRad));
                            maxSilk = MathF.Max(maxSilk, sample.SilkAlpha);
                            minFloorHeight = MathF.Min(minFloorHeight, sample.FloorHeightFactor);
                            maxFloorHeight = MathF.Max(maxFloorHeight, sample.FloorHeightFactor);
                        }

                        Check(maxOffsetLen <= 0.5f,
                            $"Suite 4 ({kind}): strict zero whole-sprite sliding <= 0.5px (max={maxOffsetLen:0.000}px)");
                        Check(maxAbsRot <= 0.001f,
                            $"Suite 4 ({kind}): strict zero whole-sprite rotation <= 0.001 rad (max={maxAbsRot:0.0000})");
                        Check(maxSilk == 0f,
                            $"Suite 4 ({kind}): strict zero silk tether alpha (max={maxSilk:0.000})");
                        Check(minFloorHeight >= 0.24f && maxFloorHeight <= 0.56f,
                            $"Suite 4 ({kind}): FloorHeightFactor stays smoothly bounded ({minFloorHeight:0.00}..{maxFloorHeight:0.00})");

                        Vector2 orig = new(1420f, 520f);
                        Vector2 impact = new(440f, 670f);
                        NHangingRangedAttackVfx? vfx = kind switch
                        {
                            HangingAttackKind.WormSilkBite => NHangingRangedAttackVfx.SpawnWormSilkDart(vfxViewport, orig, impact, isMoss: false),
                            HangingAttackKind.CocoonBungeeSlam => NHangingRangedAttackVfx.SpawnCocoonSilkMortar(vfxViewport, orig, impact),
                            HangingAttackKind.MothHoverBite => NHangingRangedAttackVfx.SpawnBloodwingQuill(vfxViewport, orig, impact, shotIndex: 0),
                            HangingAttackKind.MothRazorSwoop => NHangingRangedAttackVfx.SpawnBloodwingRazorWave(vfxViewport, orig, impact),
                            _ => null,
                        };
                        Check(vfx != null, $"Suite 4 ({kind}): ranged VFX spawner creates live Node2D");
                        if (vfx != null)
                        {
                            vfx.SetDeterministicElapsed(0f);
                            Check(vfx.EvaluateCurrentProjectilePosition().DistanceTo(orig) < 1f,
                                $"Suite 4 ({kind}): ranged VFX begins cleanly at Spine muzzle");
                            vfx.SetDeterministicElapsed(vfx.FlightDuration);
                            float expectedTargetRadius = kind == HangingAttackKind.MothHoverBite ? 20f : 1f;
                            Check(
                                vfx.EvaluateCurrentProjectilePosition().DistanceTo(vfx.TargetLocal) < 1f &&
                                vfx.TargetLocal.DistanceTo(impact) <= expectedTargetRadius,
                                $"Suite 4 ({kind}): ranged VFX arrives on Ironclad at exact impact (err={vfx.EvaluateCurrentProjectilePosition().DistanceTo(vfx.TargetLocal):0.00}, spread={vfx.TargetLocal.DistanceTo(impact):0.00})");
                            vfx.QueueFree();
                        }
                    }

                    // Gameplay-honest Worm A0 (2-hit) vs A9 (3-hit) ranged dart count parity
                    foreach (var (asc, expectedShots) in new[] { (0, 2), (9, 3) })
                    {
                        BuildOvergrowthHangingScenario(encWorms, playerCount: 1, ascension: asc, seed: $"oh-vfx-worm-a{asc}", out var wormMons);
                        NCreature? wormNc = null;
                        var spawned = new List<NHangingRangedAttackVfx>();
                        try
                        {
                            var worm = (ThingsHangingWorm)wormMons[0];
                            Check(worm.BiteHitCount == expectedShots,
                                $"Suite 4 (Worm A{asc}): BiteHitCount == {expectedShots} (got {worm.BiteHitCount})");

                            var wormVis = GD.Load<PackedScene>("res://scenes/creature_visuals/hanging_worm.tscn").Instantiate<NCreatureVisuals>();
                            wormNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(wormNc, worm.Creature);
                            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(wormNc, wormVis);
                            wormNc.Position = new Vector2(1380f, 720f);
                            vfxViewport.AddChild(wormNc);
                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                            float prevT = -0.001f;
                            for (float t = 0f; t <= HangingAttackChoreography.WormSilkBiteDuration + 0.001f; t += 0.05f)
                            {
                                var batch = HangingAttackChoreography.TriggerChoreographyRangedProjectiles(
                                    vfxViewport,
                                    wormNc,
                                    null,
                                    HangingAttackKind.WormSilkBite,
                                    prevT,
                                    t);
                                spawned.AddRange(batch);
                                prevT = t;
                            }

                            Check(spawned.Count == expectedShots,
                                $"Suite 4 (Worm A{asc}): auto ranged dart count == {expectedShots} matching BiteHitCount (got {spawned.Count})");

                            if (asc == 9)
                            {
                                var capped = new List<NHangingRangedAttackVfx>();
                                float capPrevT = -0.001f;
                                for (float t = 0f; t <= HangingAttackChoreography.WormSilkBiteDuration + 0.001f; t += 0.05f)
                                {
                                    var batch = HangingAttackChoreography.TriggerChoreographyRangedProjectiles(
                                        vfxViewport,
                                        wormNc,
                                        null,
                                        HangingAttackKind.WormSilkBite,
                                        capPrevT,
                                        t,
                                        maxShotCount: 1);
                                    capped.AddRange(batch);
                                    capPrevT = t;
                                }
                                Check(capped.Count == 1,
                                    $"Suite 4 (Worm A9 override): explicit maxShotCount=1 launches 1 dart (got {capped.Count})");
                                spawned.AddRange(capped);
                            }
                        }
                        finally
                        {
                            foreach (NHangingRangedAttackVfx fx in spawned)
                            {
                                if (GodotObject.IsInstanceValid(fx))
                                    fx.QueueFree();
                            }
                            if (wormNc != null && GodotObject.IsInstanceValid(wormNc))
                                wormNc.QueueFree();
                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                            DeactivateSyntheticCombat();
                        }
                    }
                }
                finally
                {
                    vfxViewport.QueueFree();
                }
            }
            GD.Print("[OvergrowthHanging] Suite 4 (Zero-Detachment Branch-Anchored Choreography & VFX Invariants): PASS");

            File.WriteAllLines(Path.Combine(output, "checks.txt"), checks);
            GD.Print($"Overgrowth Hanging Encounters verification: PASS ({checks.Count} assertions)");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }

    private async Task RenderOvergrowthHangingPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = OvergrowthHangingOutput(root, "preview");
        Directory.CreateDirectory(output);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var spineStatus = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(spineStatus is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine extension load failed");

        foreach (string atlasName in new[] { "intent_atlas", "power_atlas", "ui_atlas" })
        {
            if (!AtlasManager.IsAtlasLoaded(atlasName))
            {
                AtlasManager.LoadAtlas(atlasName);
            }
        }

        async Task CaptureEncounterAsync(
            EncounterModel enc,
            string scenePath,
            string tag,
            Func<
                CombatState,
                List<MonsterModel>,
                NCreature,
                List<NCreature>,
                List<(Node2D sprite, GodotObject animState, GodotObject skel)>,
                NHangingBranchEncounterVisuals,
                Func<float, Func<float, Task>?, Task>,
                Func<string, Task>,
                Task> choreography)
        {
            var state = BuildOvergrowthHangingScenario(enc, playerCount: 1, ascension: 0, seed: $"oh-prev-{tag}", out var mons);
            state.Players[0].Creature.SetMaxHpInternal(80);
            state.Players[0].Creature.SetCurrentHpInternal(76);

            GetTree().Root.Size = new Vector2I(1920, 1080);
            var viewport = new SubViewport
            {
                Size = new Vector2I(1920, 1080),
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            };
            AddChild(viewport);

            var room = new CaveGodProbeRoom();
            viewport.AddChild(room);
            ActionRoom = room;

            // Mount authentic vanilla Act 1 Overgrowth combat background!
            var bg = GD.Load<PackedScene>("res://scenes/backgrounds/overgrowth/overgrowth_background.tscn").Instantiate<Control>();
            bg.Position = new Vector2(960f, 540f);
            bg.Scale = Vector2.One * 0.9f;
            bg.ZIndex = -20;
            foreach (var (layerNode, resPath) in new[]
            {
                ("Layer_00", "res://scenes/backgrounds/overgrowth/layers/overgrowth_bg_00_a.tscn"),
                ("Layer_01", "res://scenes/backgrounds/overgrowth/layers/overgrowth_bg_01_a.tscn"),
                ("Layer_02", "res://scenes/backgrounds/overgrowth/layers/overgrowth_bg_02_a.tscn"),
                ("Layer_03", "res://scenes/backgrounds/overgrowth/layers/overgrowth_bg_03_a.tscn"),
                ("Layer_04", "res://scenes/backgrounds/overgrowth/layers/overgrowth_bg_04_a.tscn"),
                ("Foreground", "res://scenes/backgrounds/overgrowth/layers/overgrowth_fg_a.tscn"),
            })
            {
                if (ResourceLoader.Exists(resPath) && bg.GetNodeOrNull<Control>(layerNode) is { } slotNode)
                {
                    var layerInst = GD.Load<PackedScene>(resPath).Instantiate<Control>();
                    layerInst.Visible = true;
                    slotNode.AddChild(layerInst);
                }
            }
            room.AddChild(bg);
            if (bg.GetNodeOrNull<Control>("Foreground") is { } fgCtrl) fgCtrl.ZIndex = 20;

            // Mount authentic EnemyContainer holding our NHangingBranchEncounterVisuals + Enemy NCreatures!
            var enemyContainer = new Control
            {
                Name = "EnemyContainer",
                Position = Vector2.Zero,
                Size = new Vector2(1920f, 1080f),
                ZIndex = 0,
            };
            room.AddChild(enemyContainer);

            var branchScene = GD.Load<PackedScene>(scenePath).Instantiate<NHangingBranchEncounterVisuals>();
            enemyContainer.AddChild(branchScene);

            var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
            var harmony = new Harmony($"Things.OvergrowthHanging.Preview.{tag}");
            harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
            harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
            harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(OvergrowthHangingCreatureNode)));
            if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
                harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
            if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
                harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
            harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
            if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
                harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));

            try
            {
                var refreshValues = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var mountedEnemies = new List<NCreature>();

                // Detach ActionRoom while mounting NCreature children so NCreatureStateDisplay._EnterTree skips live combat-HUD queries cleanly
                ActionRoom = null;

                // Mount Ironclad player
                var pVis = ResourceLoader.Exists("res://scenes/creature_visuals/ironclad.tscn")
                    ? GD.Load<PackedScene>("res://scenes/creature_visuals/ironclad.tscn").Instantiate<NCreatureVisuals>()
                    : state.Players[0].Character.CreateVisuals();
                var pNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(pNc, state.Players[0].Creature);
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(pNc, pVis);
                pNc.Position = new Vector2(465f, 740f);
                pNc.ZIndex = 0;
                nodes.Add(pNc);
                room.AddChild(pNc);

                // Mount hanging monsters directly into enemyContainer at exact Marker2D slots!
                foreach (MonsterModel m in mons)
                {
                    string slug = m switch
                    {
                        ThingsHangingWorm => "hanging_worm",
                        ThingsHangingCocoon => "hanging_cocoon",
                        ThingsBloodwingMoth => "bloodwing_moth",
                        _ => throw new InvalidOperationException("Unexpected monster " + m.GetType().Name),
                    };
                    var mVis = GD.Load<PackedScene>($"res://scenes/creature_visuals/{slug}.tscn").Instantiate<NCreatureVisuals>();
                    var mNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(mNc, m.Creature);
                    typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(mNc, mVis);
                    Vector2 slotPos = branchScene.GetNode<Marker2D>(m.Creature.SlotName!).Position;
                    mNc.Position = slotPos;
                    mNc.ZIndex = 0;
                    nodes.Add(mNc);
                    enemyContainer.AddChild(mNc);
                    mountedEnemies.Add(mNc);
                }

                for (int f = 0; f < 4; f++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;

                await StartOvergrowthHangingCombatAsync(state, mons);

                (Node2D sprite, GodotObject animState, GodotObject skel) SetupManualPreview(NCreature nc)
                {
                    Node2D sp = nc.Visuals.Body ?? nc.Visuals.GetNode<Node2D>("Visuals");
                    sp.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                    var aState = sp.Call("get_animation_state").AsGodotObject()!;
                    var sk = sp.Call("get_skeleton").AsGodotObject()!;
                    return (sp, aState, sk);
                }

                // Apply Spine skins, switch to deterministic manual stepping & force displays/intents visible
                var ironcladRig = SetupManualPreview(pNc);
                var enemyRigs = new List<(Node2D sprite, GodotObject animState, GodotObject skel)>();
                for (int i = 0; i < mons.Count; i++)
                {
                    if (mountedEnemies[i].Visuals.SpineBody is { } sb && sb.GetSkeleton() is { } skel)
                    {
                        mons[i].SetupSkins(sb, skel);
                    }
                    await mountedEnemies[i].UpdateIntent(state.PlayerCreatures);
                    enemyRigs.Add(SetupManualPreview(mountedEnemies[i]));
                }

                branchScene.SetProcess(false);
                foreach (var nc in mountedEnemies)
                {
                    if (nc.Visuals is NHangingCreatureVisuals hv) hv.SetProcess(false);
                }

                void SetInitialLoop((Node2D sprite, GodotObject animState, GodotObject skel) rig)
                {
                    using Variant ev = rig.animState.Call("set_animation", "idle_loop", true, 0);
                    ev.AsGodotObject()?.Call("set_mix_duration", 0f);
                }

                SetInitialLoop(ironcladRig);
                ironcladRig.sprite.Call("update_skeleton", 0.001f);
                for (int i = 0; i < enemyRigs.Count; i++)
                {
                    SetInitialLoop(enemyRigs[i]);
                    enemyRigs[i].sprite.Call("update_skeleton", i * 0.45f + 0.001f);
                }
                branchScene._Process(0.016);
                foreach (var nc in mountedEnemies)
                {
                    if (nc.Visuals is NHangingCreatureVisuals hv) hv._Process(0.016);
                }

                void RefreshDisplays()
                {
                    foreach (var nc in nodes)
                    {
                        if (typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(nc) is NCreatureStateDisplay disp)
                        {
                            disp.Visible = true;
                            disp.Modulate = Colors.White;
                            disp.ZIndex = 4;
                            refreshValues?.Invoke(disp, null);
                        }
                        if (nc.IntentContainer != null)
                        {
                            nc.IntentContainer.Visible = true;
                            nc.IntentContainer.Modulate = Colors.White;
                            nc.IntentContainer.ZIndex = 4;
                        }
                    }
                }

                const float previewFps = 60f;
                const float previewDt = 1f / previewFps;

                async Task StepPreviewAsync(float durSec, Func<float, Task>? onTime)
                {
                    int steps = Math.Max(1, (int)Math.Round(durSec * previewFps));
                    for (int s = 0; s < steps; s++)
                    {
                        float t = s * previewDt;
                        branchScene._Process(previewDt);
                        foreach (var nc in mountedEnemies)
                        {
                            if (nc.Visuals is NHangingCreatureVisuals hv) hv._Process(previewDt);
                        }
                        if (onTime != null) await onTime(t);
                        ironcladRig.sprite.Call("update_skeleton", previewDt);
                        foreach (var rig in enemyRigs)
                        {
                            rig.sprite.Call("update_skeleton", previewDt);
                        }
                    }
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }

                async Task SaveShot(string filename)
                {
                    RefreshDisplays();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    using Image img = viewport.GetTexture().GetImage();
                    img.SavePng(Path.Combine(output, filename));
                }

                await choreography(state, mons, pNc, mountedEnemies, enemyRigs, branchScene, StepPreviewAsync, SaveShot);
            }
            finally
            {
                harmony.UnpatchAll(harmony.Id);
                nodes.Clear();
                ActionRoom = null;
                room.QueueFree();
                viewport.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                DeactivateSyntheticCombat();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }

        void PlayPreviewClip((Node2D sprite, GodotObject animState, GodotObject skel) rig, string clip, string? chainLoop = "idle_loop", float mix = 0.08f)
        {
            string resolvedClip = clip;
            GodotObject? skelData = rig.skel.Call("get_data").AsGodotObject();
            if (skelData != null && skelData.Call("find_animation", clip).AsGodotObject() == null)
            {
                resolvedClip = "attack";
            }

            using Variant ev = rig.animState.Call("set_animation", resolvedClip, false, 0);
            ev.AsGodotObject()?.Call("set_mix_duration", mix);
            if (!string.IsNullOrEmpty(chainLoop))
            {
                rig.animState.Call("add_animation", chainLoop, 0f, true, 0);
            }
        }

        async Task CaptureMidFlightAttackAsync(
            NCreature attackerNc,
            NCreature playerNc,
            (Node2D sprite, GodotObject animState, GodotObject skel) rig,
            NHangingBranchEncounterVisuals branch,
            HangingAttackKind kind,
            string clip,
            float recoilStrength,
            float captureAtSec,
            Func<float, Func<float, Task>?, Task> step,
            Func<string, Task> save,
            string filename,
            Func<float, Task>? extraOnTime = null)
        {
            NHangingCreatureVisuals? hv = attackerNc.Visuals as NHangingCreatureVisuals;
            string? slotName = attackerNc.Entity?.SlotName;
            Vector2 targetOffset = HangingAttackChoreography.ComputeTargetOffset(kind, attackerNc, playerNc);
            int shotCount = HangingAttackChoreography.ResolveShotCount(kind, attackerNc);
            float prevT = -0.001f;
            var activeVfx = new List<NHangingRangedAttackVfx>();
            Node? vfxParent = HangingAttackChoreography.ResolveVfxParent(ActionRoom, branch, attackerNc);

            PlayPreviewClip(rig, clip);
            try
            {
                await step(captureAtSec, async t =>
                {
                    float dtStep = prevT < 0f ? 0f : MathF.Max(0f, t - prevT);
                    for (int i = activeVfx.Count - 1; i >= 0; i--)
                    {
                        if (!activeVfx[i].StepDeterministic(dtStep))
                            activeVfx.RemoveAt(i);
                    }

                    HangingAttackChoreography.TriggerChoreographyRecoil(branch, slotName, kind, prevT, t, recoilStrength, shotCount);
                    IReadOnlyList<NHangingRangedAttackVfx> launched =
                        HangingAttackChoreography.TriggerChoreographyRangedProjectiles(
                            vfxParent,
                            attackerNc,
                            playerNc,
                            kind,
                            prevT,
                            t,
                            maxShotCount: shotCount);
                    foreach (NHangingRangedAttackVfx fx in launched)
                    {
                        fx.SetDeterministicElapsed(fx.Elapsed);
                        activeVfx.Add(fx);
                    }

                    prevT = t;

                    if (hv != null)
                    {
                        AttackFlightSample sample = HangingAttackChoreography.Evaluate(kind, t, targetOffset);
                        HangingAttackChoreography.ApplyVisualSample(hv, branch, slotName, kind, sample);
                    }

                    if (extraOnTime != null)
                    {
                        await extraOnTime(t);
                    }
                });

                await save(filename);
            }
            finally
            {
                foreach (NHangingRangedAttackVfx fx in activeVfx)
                {
                    if (GodotObject.IsInstanceValid(fx))
                        fx.QueueFree();
                }
                hv?.ClearAttackFlight();
            }
        }

        // 1. 2x Hanging Worms Weak (Idle + Left Worm mid-flight silk-fang dart & Right Moss Worm hand-painted curl!)
        await CaptureEncounterAsync(
            ModelDb.Encounter<ThingsHangingWormsWeak>(),
            "res://scenes/encounters/things_hanging_worms_weak.tscn",
            "worms",
            async (state, mons, playerNc, ncs, rigs, branch, step, save) =>
            {
                await step(0.35f, null);
                await save("01_worms_idle_1080p.png");

                // Left Worm launches dart #1 at 0.36s -> at 0.44s dart is mid-flight toward Ironclad,
                // while Right Moss Worm holds full hand-painted `moss/worm_curl`!
                bool appliedCurlBuff = false;
                PlayPreviewClip(rigs[1], "cast");
                await CaptureMidFlightAttackAsync(
                    ncs[0],
                    playerNc,
                    rigs[0],
                    branch,
                    HangingAttackKind.WormSilkBite,
                    "attack",
                    recoilStrength: 0.85f,
                    captureAtSec: 0.44f,
                    step,
                    save,
                    "02_worms_attack_curl_1080p.png",
                    async t =>
                    {
                        if (!appliedCurlBuff && t >= 0.35f)
                        {
                            appliedCurlBuff = true;
                            await CreatureCmd.GainBlock(mons[1].Creature, 4m, ValueProp.Move, null);
                            await PowerCmd.Apply<StrengthPower>(Choice, mons[1].Creature, 1m, mons[1].Creature, null);
                        }
                    });
            });

        // 2. Solo Hanging Cocoon Weak (Idle with Plating 5 + Hand-painted Armored Harden + Mid-Flight Crimson-Core Mortar!)
        await CaptureEncounterAsync(
            ModelDb.Encounter<ThingsHangingCocoonWeak>(),
            "res://scenes/encounters/things_hanging_cocoon_weak.tscn",
            "cocoon",
            async (state, mons, playerNc, ncs, rigs, branch, step, save) =>
            {
                await step(0.35f, null);
                await save("03_cocoon_idle_1080p.png");

                // Armored Lock Hold (`cocoon_harden` active 0.46s..1.10s)
                PlayPreviewClip(rigs[0], "cast");
                bool appliedHarden = false;
                await step(0.72f, async t =>
                {
                    if (!appliedHarden && t >= 0.50f)
                    {
                        appliedHarden = true;
                        await CreatureCmd.GainBlock(mons[0].Creature, 5m, ValueProp.Move, null);
                        await PowerCmd.Apply<StrengthPower>(Choice, mons[0].Creature, 2m, mons[0].Creature, null);
                    }
                });
                await save("07_cocoon_harden_1080p.png");

                // Finish cast cleanly back to idle, then capture spinning crimson-core mortar pod mid-arc (0.38s + 0.10s)
                await step(0.90f, null);
                await CaptureMidFlightAttackAsync(
                    ncs[0],
                    playerNc,
                    rigs[0],
                    branch,
                    HangingAttackKind.CocoonBungeeSlam,
                    "attack",
                    recoilStrength: 1.35f,
                    captureAtSec: 0.48f,
                    step,
                    save,
                    "08_cocoon_mortar_1080p.png");
            });

        // 3. Solo Bloodwing Moth Normal (Idle w/ InvertedSuspend+CocoonWeave, Gothic Bat-Cloak Wrap, Razor Wave Mid-Flight, Floor Collapse Death!)
        await CaptureEncounterAsync(
            ModelDb.Encounter<ThingsBloodwingMothNormal>(),
            "res://scenes/encounters/things_bloodwing_moth_normal.tscn",
            "moth",
            async (state, mons, playerNc, ncs, rigs, branch, step, save) =>
            {
                await PowerCmd.Apply<ThingsCocoonWeavePower>(Choice, mons[0].Creature, 1m, mons[0].Creature, null);
                await step(0.35f, null);
                await save("04_moth_idle_1080p.png");

                // Hand-painted gothic vampire bat-cloak wrap (`cast` peak @ 0.55s)
                PlayPreviewClip(rigs[0], "cast");
                await step(0.55f, null);
                await save("05_moth_cocoon_wrap_1080p.png");

                // Finish cast back to idle, then capture flagship twin crescent razor wave swooping mid-flight (@ 0.415s)
                await step(1.05f, null);
                await CaptureMidFlightAttackAsync(
                    ncs[0],
                    playerNc,
                    rigs[0],
                    branch,
                    HangingAttackKind.MothRazorSwoop,
                    "attack_razor",
                    recoilStrength: 1.15f,
                    captureAtSec: 0.415f,
                    step,
                    save,
                    "09_moth_razor_wave_1080p.png");

                // Settle back to idle, then detach & collapse onto Overgrowth forest floor (`die` @ 1.20s)
                await step(0.95f, null);
                (ncs[0].Visuals as NHangingCreatureVisuals)?.NotifyDetachingForDeath();
                PlayPreviewClip(rigs[0], "die", chainLoop: null, mix: 0.08f);
                await step(1.20f, null);
                await save("06_moth_death_fall_1080p.png");
            });

        GD.Print($"Overgrowth Hanging Encounters preview render: PASS (9 captures -> {output})");
    }

    private async Task RenderOvergrowthHangingGifs()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = OvergrowthHangingOutput(root, "gif");
        Directory.CreateDirectory(output);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var spineStatus = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(spineStatus is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine extension load failed");

        foreach (string atlasName in new[] { "intent_atlas", "power_atlas", "ui_atlas" })
        {
            if (!AtlasManager.IsAtlasLoaded(atlasName))
            {
                AtlasManager.LoadAtlas(atlasName);
            }
        }

        async Task RecordEncounterAsync(
            EncounterModel enc,
            string scenePath,
            string tag,
            Func<
                CombatState,
                List<MonsterModel>,
                NCreature,
                List<NCreature>,
                List<(Node2D sprite, GodotObject animState, GodotObject skel)>,
                NHangingBranchEncounterVisuals,
                Action,
                Func<float, Func<float, Task>?, Task>,
                Task> choreography)
        {
            string seqDir = Path.Combine(output, tag);
            Directory.CreateDirectory(seqDir);
            foreach (string f in Directory.GetFiles(seqDir, "frame_*.png")) File.Delete(f);

            var state = BuildOvergrowthHangingScenario(enc, playerCount: 1, ascension: 0, seed: $"oh-gif-{tag}", out var mons);
            state.Players[0].Creature.SetMaxHpInternal(80);
            state.Players[0].Creature.SetCurrentHpInternal(76);

            GetTree().Root.Size = new Vector2I(1920, 1080);
            var viewport = new SubViewport
            {
                Size = new Vector2I(1920, 1080),
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            };
            AddChild(viewport);

            var room = new CaveGodProbeRoom();
            viewport.AddChild(room);
            ActionRoom = room;

            var bg = GD.Load<PackedScene>("res://scenes/backgrounds/overgrowth/overgrowth_background.tscn").Instantiate<Control>();
            bg.Position = new Vector2(960f, 540f);
            bg.Scale = Vector2.One * 0.9f;
            bg.ZIndex = -20;
            foreach (var (layerNode, resPath) in new[]
            {
                ("Layer_00", "res://scenes/backgrounds/overgrowth/layers/overgrowth_bg_00_a.tscn"),
                ("Layer_01", "res://scenes/backgrounds/overgrowth/layers/overgrowth_bg_01_a.tscn"),
                ("Layer_02", "res://scenes/backgrounds/overgrowth/layers/overgrowth_bg_02_a.tscn"),
                ("Layer_03", "res://scenes/backgrounds/overgrowth/layers/overgrowth_bg_03_a.tscn"),
                ("Layer_04", "res://scenes/backgrounds/overgrowth/layers/overgrowth_bg_04_a.tscn"),
                ("Foreground", "res://scenes/backgrounds/overgrowth/layers/overgrowth_fg_a.tscn"),
            })
            {
                if (ResourceLoader.Exists(resPath) && bg.GetNodeOrNull<Control>(layerNode) is { } slotNode)
                {
                    var layerInst = GD.Load<PackedScene>(resPath).Instantiate<Control>();
                    layerInst.Visible = true;
                    slotNode.AddChild(layerInst);
                }
            }
            room.AddChild(bg);
            if (bg.GetNodeOrNull<Control>("Foreground") is { } fgCtrl) fgCtrl.ZIndex = 20;

            var enemyContainer = new Control
            {
                Name = "EnemyContainer",
                Position = Vector2.Zero,
                Size = new Vector2(1920f, 1080f),
                ZIndex = 0,
            };
            room.AddChild(enemyContainer);

            var branchScene = GD.Load<PackedScene>(scenePath).Instantiate<NHangingBranchEncounterVisuals>();
            enemyContainer.AddChild(branchScene);

            var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
            var harmony = new Harmony($"Things.OvergrowthHanging.Gif.{tag}");
            harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
            harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
            harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(OvergrowthHangingCreatureNode)));
            if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
                harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
            if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
                harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
            harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
            if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
                harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));

            try
            {
                var refreshValues = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var mountedEnemies = new List<NCreature>();

                ActionRoom = null;

                var pVis = ResourceLoader.Exists("res://scenes/creature_visuals/ironclad.tscn")
                    ? GD.Load<PackedScene>("res://scenes/creature_visuals/ironclad.tscn").Instantiate<NCreatureVisuals>()
                    : state.Players[0].Character.CreateVisuals();
                var pNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(pNc, state.Players[0].Creature);
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(pNc, pVis);
                pNc.Position = new Vector2(465f, 740f);
                pNc.ZIndex = 0;
                nodes.Add(pNc);
                room.AddChild(pNc);

                foreach (MonsterModel m in mons)
                {
                    string slug = m switch
                    {
                        ThingsHangingWorm => "hanging_worm",
                        ThingsHangingCocoon => "hanging_cocoon",
                        ThingsBloodwingMoth => "bloodwing_moth",
                        _ => throw new InvalidOperationException("Unexpected monster " + m.GetType().Name),
                    };
                    var mVis = GD.Load<PackedScene>($"res://scenes/creature_visuals/{slug}.tscn").Instantiate<NCreatureVisuals>();
                    var mNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(mNc, m.Creature);
                    typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(mNc, mVis);
                    Vector2 slotPos = branchScene.GetNode<Marker2D>(m.Creature.SlotName!).Position;
                    mNc.Position = slotPos;
                    mNc.ZIndex = 0;
                    nodes.Add(mNc);
                    enemyContainer.AddChild(mNc);
                    mountedEnemies.Add(mNc);
                }

                for (int f = 0; f < 4; f++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;
                await StartOvergrowthHangingCombatAsync(state, mons);

                (Node2D sprite, GodotObject animState, GodotObject skel) SetupManual(NCreature nc)
                {
                    Node2D sp = nc.Visuals.Body ?? nc.Visuals.GetNode<Node2D>("Visuals");
                    sp.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                    var aState = sp.Call("get_animation_state").AsGodotObject()!;
                    var sk = sp.Call("get_skeleton").AsGodotObject()!;
                    return (sp, aState, sk);
                }

                var ironcladRig = SetupManual(pNc);
                var enemyRigs = new List<(Node2D sprite, GodotObject animState, GodotObject skel)>();
                for (int i = 0; i < mons.Count; i++)
                {
                    if (mountedEnemies[i].Visuals.SpineBody is { } sb && sb.GetSkeleton() is { } skel)
                    {
                        mons[i].SetupSkins(sb, skel);
                    }
                    enemyRigs.Add(SetupManual(mountedEnemies[i]));
                }

                // Switch branch & hanging creature controllers to manual exact dt stepping!
                branchScene.SetProcess(false);
                foreach (var nc in mountedEnemies)
                {
                    if (nc.Visuals is NHangingCreatureVisuals hv) hv.SetProcess(false);
                }

                void PlayClip((Node2D sprite, GodotObject animState, GodotObject skel) rig, string clip, bool loop, string? chainLoop = null, float mix = 0.12f)
                {
                    using Variant ev = rig.animState.Call("set_animation", clip, loop, 0);
                    ev.AsGodotObject()?.Call("set_mix_duration", mix);
                    if (!loop && !string.IsNullOrEmpty(chainLoop))
                    {
                        rig.animState.Call("add_animation", chainLoop, 0f, true, 0);
                    }
                }

                void RefreshDisplays()
                {
                    foreach (var nc in nodes)
                    {
                        if (typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(nc) is NCreatureStateDisplay disp)
                        {
                            disp.Visible = true;
                            disp.Modulate = Colors.White;
                            disp.ZIndex = 4;
                            refreshValues?.Invoke(disp, null);
                        }
                    }
                }

                PlayClip(ironcladRig, "idle_loop", loop: true, mix: 0f);
                for (int i = 0; i < enemyRigs.Count; i++)
                {
                    PlayClip(enemyRigs[i], "idle_loop", loop: true, mix: 0f);
                    enemyRigs[i].sprite.Call("update_skeleton", i * 0.45f + 0.001f);
                }
                ironcladRig.sprite.Call("update_skeleton", 0.001f);
                branchScene._Process(0.016);
                foreach (var nc in mountedEnemies)
                {
                    if (nc.Visuals is NHangingCreatureVisuals hv) hv._Process(0.016);
                }
                RefreshDisplays();

                const float fps = 20f;
                const float dt = 1f / fps;
                int frameIdx = 0;
                var fullRect = new Rect2I(0, 0, 1920, 1080);

                async Task StepDur(float durSec, Func<float, Task>? onTime)
                {
                    int steps = Math.Max(1, (int)Math.Round(durSec * fps));
                    for (int s = 0; s < steps; s++)
                    {
                        float t = s * dt;
                        branchScene._Process(dt);
                        foreach (var nc in mountedEnemies)
                        {
                            if (nc.Visuals is NHangingCreatureVisuals hv) hv._Process(dt);
                        }
                        if (onTime != null) await onTime(t);
                        ironcladRig.sprite.Call("update_skeleton", dt);
                        foreach (var rig in enemyRigs)
                        {
                            rig.sprite.Call("update_skeleton", dt);
                        }
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        RenderingServer.ForceDraw(false);
                        using Image full = viewport.GetTexture().GetImage();
                        using Image scaled = full.GetRegion(fullRect);
                        scaled.Resize(960, 540, Image.Interpolation.Lanczos);
                        scaled.SavePng(Path.Combine(seqDir, $"frame_{frameIdx:D4}.png"));
                        frameIdx++;
                    }
                }

                await choreography(state, mons, pNc, mountedEnemies, enemyRigs, branchScene, RefreshDisplays, StepDur);
                GD.Print($"[OvergrowthHangingGif] {tag}: {frameIdx} frames -> {seqDir}");
            }
            finally
            {
                harmony.UnpatchAll(harmony.Id);
                nodes.Clear();
                ActionRoom = null;
                room.QueueFree();
                viewport.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                DeactivateSyntheticCombat();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }

        void TriggerClip((Node2D sprite, GodotObject animState, GodotObject skel) rig, string clip, string? chainLoop = "idle_loop", float mix = 0.12f)
        {
            string resolvedClip = clip;
            GodotObject? skelData = rig.skel.Call("get_data").AsGodotObject();
            if (skelData != null && skelData.Call("find_animation", clip).AsGodotObject() == null)
            {
                resolvedClip = "attack";
            }

            using Variant ev = rig.animState.Call("set_animation", resolvedClip, false, 0);
            ev.AsGodotObject()?.Call("set_mix_duration", mix);
            if (!string.IsNullOrEmpty(chainLoop))
            {
                rig.animState.Call("add_animation", chainLoop, 0f, true, 0);
            }
        }

        async Task RunAttackFlightAsync(
            NCreature attackerNc,
            NCreature playerNc,
            (Node2D sprite, GodotObject animState, GodotObject skel) rig,
            NHangingBranchEncounterVisuals branch,
            HangingAttackKind kind,
            string clip,
            float recoilStrength,
            Func<float, Func<float, Task>?, Task> step,
            float postAttackLingerSec = 0.25f)
        {
            NHangingCreatureVisuals? hv = attackerNc.Visuals as NHangingCreatureVisuals;
            string? slotName = attackerNc.Entity?.SlotName;
            Vector2 targetOffset = HangingAttackChoreography.ComputeTargetOffset(kind, attackerNc, playerNc);
            float totalDur = HangingAttackChoreography.GetTotalDuration(kind);
            int shotCount = HangingAttackChoreography.ResolveShotCount(kind, attackerNc);
            float prevT = -0.001f;
            var activeVfx = new List<NHangingRangedAttackVfx>();
            Node? vfxParent = HangingAttackChoreography.ResolveVfxParent(ActionRoom, branch, attackerNc);

            TriggerClip(rig, clip);
            try
            {
                await step(totalDur, t =>
                {
                    float dtStep = prevT < 0f ? 0f : MathF.Max(0f, t - prevT);
                    for (int i = activeVfx.Count - 1; i >= 0; i--)
                    {
                        if (!activeVfx[i].StepDeterministic(dtStep))
                            activeVfx.RemoveAt(i);
                    }

                    HangingAttackChoreography.TriggerChoreographyRecoil(branch, slotName, kind, prevT, t, recoilStrength, shotCount);
                    IReadOnlyList<NHangingRangedAttackVfx> launched =
                        HangingAttackChoreography.TriggerChoreographyRangedProjectiles(
                            vfxParent,
                            attackerNc,
                            playerNc,
                            kind,
                            prevT,
                            t,
                            maxShotCount: shotCount);
                    foreach (NHangingRangedAttackVfx fx in launched)
                    {
                        fx.SetDeterministicElapsed(fx.Elapsed);
                        activeVfx.Add(fx);
                    }

                    prevT = t;

                    if (hv != null)
                    {
                        AttackFlightSample sample = HangingAttackChoreography.Evaluate(kind, t, targetOffset);
                        HangingAttackChoreography.ApplyVisualSample(hv, branch, slotName, kind, sample);
                    }
                    return Task.CompletedTask;
                });

                hv?.ClearAttackFlight();

                // Keep active projectiles & impact bursts stepping cleanly after totalDur (never vanish abruptly!)
                const float gifFrameDt = 1f / 20f;
                float minLingerSec = MathF.Max(0f, postAttackLingerSec);
                float maxLingerSec = MathF.Max(minLingerSec, 0.30f);
                float lingeredSec = 0f;
                while (lingeredSec < minLingerSec - 0.001f || (activeVfx.Count > 0 && lingeredSec < maxLingerSec - 0.001f))
                {
                    await step(gifFrameDt, _ =>
                    {
                        for (int i = activeVfx.Count - 1; i >= 0; i--)
                        {
                            if (!activeVfx[i].StepDeterministic(gifFrameDt))
                                activeVfx.RemoveAt(i);
                        }
                        return Task.CompletedTask;
                    });
                    lingeredSec += gifFrameDt;
                }
            }
            finally
            {
                foreach (NHangingRangedAttackVfx fx in activeVfx)
                {
                    if (GodotObject.IsInstanceValid(fx))
                        fx.QueueFree();
                }
                hv?.ClearAttackFlight();
            }
        }

        // GIF 1: 2x Hanging Worms Weak (Idle -> Left Worm branch-anchored ranged silk-fang darts + linger -> Right Moss Worm full curl/uncurl -> Hurt -> Left Worm death drop & floor settle!)
        await RecordEncounterAsync(
            ModelDb.Encounter<ThingsHangingWormsWeak>(),
            "res://scenes/encounters/things_hanging_worms_weak.tscn",
            "worms",
            async (state, mons, playerNc, ncs, rigs, branch, refresh, step) =>
            {
                await step(0.90f, null);

                await RunAttackFlightAsync(
                    ncs[0],
                    playerNc,
                    rigs[0],
                    branch,
                    HangingAttackKind.WormSilkBite,
                    "attack",
                    recoilStrength: 0.85f,
                    step,
                    postAttackLingerSec: 0.25f);

                bool gainedCurl = false;
                TriggerClip(rigs[1], "cast");
                await step(1.45f, async t =>
                {
                    if (!gainedCurl && t >= 0.45f)
                    {
                        gainedCurl = true;
                        await CreatureCmd.GainBlock(mons[1].Creature, 4m, ValueProp.Move, null);
                        await PowerCmd.Apply<StrengthPower>(Choice, mons[1].Creature, 1m, mons[1].Creature, null);
                        refresh();
                    }
                });

                TriggerClip(rigs[0], "hurt");
                branch.TriggerBranchRecoil("left", -0.6f);
                await step(0.70f, null);

                (ncs[0].Visuals as NHangingCreatureVisuals)?.NotifyDetachingForDeath();
                TriggerClip(rigs[0], "die", chainLoop: null, mix: 0.08f);
                await step(1.50f, null);
            });

        // GIF 2: Hanging Cocoon Weak (Idle w/ Plating 5 -> Branch-anchored crimson-core silk mortar + explosion linger -> Full Harden lock & unlock -> Hurt -> Stem snap death drop!)
        await RecordEncounterAsync(
            ModelDb.Encounter<ThingsHangingCocoonWeak>(),
            "res://scenes/encounters/things_hanging_cocoon_weak.tscn",
            "cocoon",
            async (state, mons, playerNc, ncs, rigs, branch, refresh, step) =>
            {
                await step(0.90f, null);

                await RunAttackFlightAsync(
                    ncs[0],
                    playerNc,
                    rigs[0],
                    branch,
                    HangingAttackKind.CocoonBungeeSlam,
                    "attack",
                    recoilStrength: 1.35f,
                    step,
                    postAttackLingerSec: 0.25f);

                bool gainedHarden = false;
                TriggerClip(rigs[0], "cast");
                await step(1.50f, async t =>
                {
                    if (!gainedHarden && t >= 0.55f)
                    {
                        gainedHarden = true;
                        await CreatureCmd.GainBlock(mons[0].Creature, 5m, ValueProp.Move, null);
                        await PowerCmd.Apply<StrengthPower>(Choice, mons[0].Creature, 2m, mons[0].Creature, null);
                        refresh();
                    }
                });

                TriggerClip(rigs[0], "hurt");
                branch.TriggerBranchRecoil("center", -0.7f);
                await step(0.70f, null);

                (ncs[0].Visuals as NHangingCreatureVisuals)?.NotifyDetachingForDeath();
                TriggerClip(rigs[0], "die", chainLoop: null, mix: 0.08f);
                await step(1.50f, null);
            });

        // GIF 3: Bloodwing Moth Normal (Idle -> Full Gothic Bat-Cloak Wrap + 织茧 -> 3-Quill Ranged Volley (attack) -> Twin Crescent Razor Wave (attack_razor) -> Hurt -> Floor Collapse Death!)
        await RecordEncounterAsync(
            ModelDb.Encounter<ThingsBloodwingMothNormal>(),
            "res://scenes/encounters/things_bloodwing_moth_normal.tscn",
            "moth",
            async (state, mons, playerNc, ncs, rigs, branch, refresh, step) =>
            {
                await step(0.90f, null);

                bool appliedWeave = false;
                TriggerClip(rigs[0], "cast");
                await step(1.50f, async t =>
                {
                    if (!appliedWeave && t >= 0.45f)
                    {
                        appliedWeave = true;
                        await PowerCmd.Apply<ThingsCocoonWeavePower>(Choice, mons[0].Creature, 1m, mons[0].Creature, null);
                        refresh();
                    }
                });

                await RunAttackFlightAsync(
                    ncs[0],
                    playerNc,
                    rigs[0],
                    branch,
                    HangingAttackKind.MothHoverBite,
                    "attack",
                    recoilStrength: 1.0f,
                    step,
                    postAttackLingerSec: 0.20f);

                await RunAttackFlightAsync(
                    ncs[0],
                    playerNc,
                    rigs[0],
                    branch,
                    HangingAttackKind.MothRazorSwoop,
                    "attack_razor",
                    recoilStrength: 1.15f,
                    step,
                    postAttackLingerSec: 0.25f);

                TriggerClip(rigs[0], "hurt");
                branch.TriggerBranchRecoil("center", -0.65f);
                await step(0.70f, null);

                (ncs[0].Visuals as NHangingCreatureVisuals)?.NotifyDetachingForDeath();
                TriggerClip(rigs[0], "die", chainLoop: null, mix: 0.08f);
                await step(1.50f, null);
            });

        GD.Print($"Overgrowth Hanging Encounters GIF frame capture: PASS -> {output}");
    }
}
