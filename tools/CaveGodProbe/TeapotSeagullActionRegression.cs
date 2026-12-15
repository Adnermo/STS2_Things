// Native headless gameplay regression + live lit-actor Godot 4.5.1 Coastal Train preview renderer
// for ThingsTeapotCrabSeagullEncounter (茶壶寄居蟹 ×2 + 煤烟海鸥: ThingsTeapotHermitCrab,
// ThingsSootSeagull, ThingsBoilingShellPower, ThingsBeakSnatchPower).
using System.Reflection;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Acts;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Hooks;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static string TeapotSeagullOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--teapot-seagull-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/teapot-seagull-actions", subdir);
    }

    private static bool TeapotSeagullCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not (ThingsTeapotHermitCrab or ThingsSootSeagull) && !__instance.IsPlayer) return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private sealed record TeapotSeagullFixture(
        CombatState State,
        ThingsTeapotHermitCrab CrabFront,
        ThingsTeapotHermitCrab CrabRear,
        ThingsSootSeagull Seagull);

    private static TeapotSeagullFixture TeapotSeagullScenario(
        int playerCount,
        int ascension = 0,
        string seed = "teapot-seagull-probe")
    {
        var players = Enumerable.Range(1, playerCount)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);

        var encounter = (ThingsTeapotCrabSeagullEncounter)ModelDb.Encounter<ThingsTeapotCrabSeagullEncounter>().ToMutable();
        var room = new CombatRoom(encounter, run);
        run.PushRoom(room);
        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(1000);
            player.Creature.SetCurrentHpInternal(1000);
        }

        var crabFront = (ThingsTeapotHermitCrab)ModelDb.Monster<ThingsTeapotHermitCrab>().ToMutable();
        crabFront.StartsWithBrew = true;
        var crabFrontCreature = room.CombatState.CreateCreature(crabFront, CombatSide.Enemy, ThingsTeapotCrabSeagullEncounter.CrabFrontSlot);
        room.CombatState.AddCreature(crabFrontCreature);

        var crabRear = (ThingsTeapotHermitCrab)ModelDb.Monster<ThingsTeapotHermitCrab>().ToMutable();
        crabRear.StartsWithBrew = false;
        var crabRearCreature = room.CombatState.CreateCreature(crabRear, CombatSide.Enemy, ThingsTeapotCrabSeagullEncounter.CrabRearSlot);
        room.CombatState.AddCreature(crabRearCreature);

        var seagull = (ThingsSootSeagull)ModelDb.Monster<ThingsSootSeagull>().ToMutable();
        var seagullCreature = room.CombatState.CreateCreature(seagull, CombatSide.Enemy, ThingsTeapotCrabSeagullEncounter.SeagullSlot);
        room.CombatState.AddCreature(seagullCreature);

        ActivateSyntheticCombat(room.CombatState);
        return new TeapotSeagullFixture(room.CombatState, crabFront, crabRear, seagull);
    }

    private static async Task StartTeapotSeagullCombatAsync(TeapotSeagullFixture fix)
    {
        MonsterModel[] monsters = [fix.CrabFront, fix.CrabRear, fix.Seagull];
        foreach (MonsterModel m in monsters)
        {
            await m.BeforeCombatStart();
            await m.AfterAddedToRoom();
            m.SetUpForCombat();
            m.Creature.OnSideSwitch();
            m.RollMove(fix.State.PlayerCreatures);
        }

        fix.State.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(fix.State, CombatSide.Player, fix.State.PlayerCreatures);
        await Hook.AfterSideTurnStart(fix.State, CombatSide.Player, fix.State.PlayerCreatures);
    }

    /// <summary>
    /// Mirrors native <c>CombatManager.cs</c> exact Enemy Turn Start order:
    /// <c>BeforeTurnStart</c> -> <c>Hook.BeforeSideTurnStart</c> (BEFORE enemy Block expires, so
    /// <see cref="ThingsBoilingShellPower"/> checks remaining Block accurately) ->
    /// <c>Creature.AfterTurnStart</c> (clears enemy Block) -> <c>Hook.AfterBlockCleared</c> ->
    /// <c>TakeTurn()</c> -> <c>AfterSideTurnEnd</c> -> Player Turn Start (+ optional Draw +
    /// <c>Hook.AfterPlayerTurnStart</c> firing <c>AfterPlayerTurnStartLate</c>).
    /// </summary>
    private static async Task ExecuteTeapotSeagullTurnAsync(
        TeapotSeagullFixture fix,
        int drawCardsAtNextPlayerTurn = 0,
        bool triggerPlayerTurnStartHooks = true,
        Action? onAfterEnemyBlockClear = null)
    {
        CombatState state = fix.State;
        state.CurrentSide = CombatSide.Enemy;
        Creature[] startingEnemies = state.Enemies.Where(e => e.IsAlive).ToArray();
        foreach (Creature enemy in startingEnemies)
        {
            enemy.BeforeTurnStart(CombatSide.Enemy);
        }

        await Hook.BeforeSideTurnStart(state, CombatSide.Enemy, startingEnemies);

        foreach (Creature enemy in startingEnemies)
        {
            if (enemy.IsAlive)
            {
                int blockBefore = enemy.Block;
                await enemy.AfterTurnStart(CombatSide.Enemy);
                if (blockBefore > 0 && enemy.Block == 0)
                {
                    await Hook.AfterBlockCleared(state, enemy);
                }
            }
        }

        onAfterEnemyBlockClear?.Invoke();

        await Hook.AfterSideTurnStart(state, CombatSide.Enemy, startingEnemies);

        foreach (Creature enemy in state.Enemies.ToList())
        {
            if (enemy.IsAlive && state.ContainsCreature(enemy) && enemy.Monster != null)
            {
                await enemy.TakeTurn();
            }
        }

        await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, state.Enemies.ToArray());

        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        foreach (Creature enemy in state.Enemies.ToList())
        {
            if (enemy.IsAlive && state.ContainsCreature(enemy) && enemy.Monster != null)
            {
                enemy.Monster.RollMove(state.PlayerCreatures);
            }
        }

        if (drawCardsAtNextPlayerTurn > 0)
        {
            foreach (Player player in state.Players)
            {
                if (player.Creature.IsAlive)
                {
                    await CardPileCmd.Draw(Choice, drawCardsAtNextPlayerTurn, player);
                }
            }
        }

        if (triggerPlayerTurnStartHooks)
        {
            foreach (Player player in state.Players)
            {
                if (player.Creature.IsAlive)
                {
                    await Hook.AfterPlayerTurnStart(state, Choice, player);
                }
            }
        }

        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
    }

    private async Task VerifyTeapotSeagullActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = TeapotSeagullOutput(root, "actions");
        Directory.CreateDirectory(output);

        var checks = new List<string>();
        void Assert(bool cond, string msg)
        {
            if (!cond) throw new InvalidOperationException("ASSERT FAILED: " + msg);
            checks.Add("OK: " + msg);
        }

        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");

        var spineExtStatus = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(spineExtStatus is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded,
            $"Suite 0: Spine GDExtension loaded cleanly ({spineExtStatus})");

        // Suite 0 — Static Assets, 3-Slot Scene, 3-Biome Backgrounds, Power Icons & Journey Routing / Config
        {
            var canonicalEnc = ModelDb.Encounter<ThingsTeapotCrabSeagullEncounter>();
            var canonicalCrab = ModelDb.Monster<ThingsTeapotHermitCrab>();
            var canonicalGull = ModelDb.Monster<ThingsSootSeagull>();
            var canonicalBoiling = ModelDb.Power<ThingsBoilingShellPower>();
            var canonicalBeak = ModelDb.Power<ThingsBeakSnatchPower>();
            var canonicalJourney = ModelDb.Act<ThingsJourney>();

            Assert(canonicalEnc.RoomType == RoomType.Monster && !canonicalEnc.IsWeak,
                "Suite 0: ThingsTeapotCrabSeagullEncounter is Act 3 Regular Monster (!IsWeak)");
            Assert(canonicalEnc.HasScene && canonicalEnc.Slots.SequenceEqual(
                [ThingsTeapotCrabSeagullEncounter.CrabFrontSlot, ThingsTeapotCrabSeagullEncounter.CrabRearSlot, ThingsTeapotCrabSeagullEncounter.SeagullSlot]),
                "Suite 0: Encounter HasScene == true and Slots == ['crab_front', 'crab_rear', 'seagull']");
            Assert(canonicalEnc.AllPossibleMonsters.Contains(canonicalCrab) && canonicalEnc.AllPossibleMonsters.Contains(canonicalGull),
                "Suite 0: Encounter AllPossibleMonsters contains ThingsTeapotHermitCrab and ThingsSootSeagull");

            Assert(ThingsJourney.AllTrainRegularEncounters.Contains(canonicalEnc),
                "Suite 0: ThingsJourney.AllTrainRegularEncounters contains ThingsTeapotCrabSeagullEncounter");
            Assert(ThingsJourney.GetEnabledTrainRegularEncounters().Contains(canonicalEnc),
                "Suite 0: ThingsJourney.GetEnabledTrainRegularEncounters() contains ThingsTeapotCrabSeagullEncounter");
            List<EncounterModel> journeyEncounters = canonicalJourney.GenerateAllEncounters().ToList();
            Assert(journeyEncounters.Any(e => e.Id == canonicalEnc.Id),
                "Suite 0: Runtime ThingsJourney.GenerateAllEncounters() includes enabled ThingsTeapotCrabSeagullEncounter for Act/ModelDb lookup");
            Assert(ThingsJourney.IsTrainExclusiveNonBossEncounter(canonicalEnc),
                "Suite 0: ThingsTeapotCrabSeagullEncounter is marked Train-exclusive non-boss (excluded during Corridor GenerateRooms)");
            Assert(!ModelDb.Act<Glory>().AllEncounters.Any(e => e.Id == canonicalEnc.Id),
                "Suite 0: Vanilla Glory encounter pool is untouched by ThingsTeapotCrabSeagullEncounter");

            Assert(EncounterSelectionPolicy.EnabledKey(canonicalEnc) == ThingsModConfig.EncounterTeapotCrabSeagullEnabled,
                "Suite 0: EncounterSelectionPolicy.EnabledKey resolves EncounterTeapotCrabSeagullEnabled");
            Assert(EncounterSelectionPolicy.WeightKey(canonicalEnc) == ThingsModConfig.EncounterTeapotCrabSeagullWeightPercent,
                "Suite 0: EncounterSelectionPolicy.WeightKey resolves EncounterTeapotCrabSeagullWeightPercent");
            Assert(EncounterSelectionPolicy.StatKey(canonicalEnc) == ThingsModConfig.EncounterTeapotCrabSeagullStatPercent,
                "Suite 0: EncounterSelectionPolicy.StatKey resolves EncounterTeapotCrabSeagullStatPercent");
            Assert(EncounterSelectionPolicy.IsAvailable(canonicalEnc)
                && EncounterSelectionPolicy.GetWeight(canonicalEnc) > 0
                && EncounterSelectionPolicy.GetStatMultiplier(canonicalEnc) > 0m,
                "Suite 0: EncounterSelectionPolicy reports encounter available with positive weight and stat multiplier");

            Assert(canonicalCrab.MinInitialHp == 48 && canonicalCrab.MaxInitialHp == 54,
                $"Suite 0: ThingsTeapotHermitCrab A0 HP range is 48..54 (got {canonicalCrab.MinInitialHp}..{canonicalCrab.MaxInitialHp})");
            Assert(canonicalGull.MinInitialHp == 56 && canonicalGull.MaxInitialHp == 62,
                $"Suite 0: ThingsSootSeagull A0 HP range is 56..62 (got {canonicalGull.MinInitialHp}..{canonicalGull.MaxInitialHp})");

            Assert(ResourceLoader.Exists("res://scenes/encounters/things_teapot_crab_seagull_encounter.tscn"),
                "Suite 0: scenes/encounters/things_teapot_crab_seagull_encounter.tscn exists");
            var encScene = GD.Load<PackedScene>("res://scenes/encounters/things_teapot_crab_seagull_encounter.tscn").Instantiate<Control>();
            try
            {
                Assert(encScene.GetNodeOrNull<Marker2D>("crab_front") != null
                    && encScene.GetNodeOrNull<Marker2D>("crab_rear") != null
                    && encScene.GetNodeOrNull<Marker2D>("seagull") != null,
                    "Suite 0: Encounter scene has all 3 slot Marker2Ds (crab_front, crab_rear, seagull)");
            }
            finally
            {
                encScene.Free();
            }

            Assert(ResourceLoader.Exists("res://scenes/creature_visuals/teapot_hermit_crab.tscn"),
                "Suite 0: scenes/creature_visuals/teapot_hermit_crab.tscn exists");
            Assert(ResourceLoader.Exists("res://scenes/creature_visuals/soot_seagull.tscn"),
                "Suite 0: scenes/creature_visuals/soot_seagull.tscn exists");

            var crabScene = GD.Load<PackedScene>("res://scenes/creature_visuals/teapot_hermit_crab.tscn").Instantiate<Node2D>();
            try
            {
                Node? crabVisuals = crabScene.GetNodeOrNull("Visuals");
                Assert(crabVisuals != null && crabVisuals.GetClass() == "SpineSprite",
                    "Suite 0: teapot_hermit_crab.tscn instantiates SpineSprite Visuals cleanly");
            }
            finally
            {
                crabScene.Free();
            }

            var gullScene = GD.Load<PackedScene>("res://scenes/creature_visuals/soot_seagull.tscn").Instantiate<Node2D>();
            try
            {
                Node? gullVisuals = gullScene.GetNodeOrNull("Visuals");
                Node? boneNode = gullScene.GetNodeOrNull("Visuals/BeakCardBoneNode");
                Marker2D? stolenMarker = gullScene.GetNodeOrNull<Marker2D>("%StolenCardPos");
                Assert(gullVisuals != null && gullVisuals.GetClass() == "SpineSprite",
                    "Suite 0: soot_seagull.tscn instantiates SpineSprite Visuals cleanly");
                GodotObject? gullSkelData = gullVisuals!.Get("skeleton_data_res").AsGodotObject();
                Assert(gullSkelData != null
                    && gullSkelData.Call("find_animation", "swoop_dive").AsGodotObject() != null
                    && gullSkelData.Call("find_animation", "fly_back").AsGodotObject() != null
                    && gullSkelData.Call("find_animation", "snatch").AsGodotObject() != null
                    && gullSkelData.Call("find_animation", "holding_idle_loop").AsGodotObject() != null,
                    "Suite 0: soot_seagull.spjson exposes swoop_dive, fly_back, snatch, and holding_idle_loop animations");
                Assert(boneNode != null && boneNode.GetClass() == "SpineBoneNode"
                    && boneNode.Get("bone_name").AsString() == "beak_card"
                    && (bool)boneNode.Get("show_behind_parent"),
                    "Suite 0: soot_seagull.tscn has Visuals/BeakCardBoneNode (SpineBoneNode, bone_name='beak_card', show_behind_parent=true)");
                Assert(stolenMarker != null && stolenMarker.GetParent() == boneNode,
                    "Suite 0: soot_seagull.tscn mounts %StolenCardPos Marker2D directly under BeakCardBoneNode");
            }
            finally
            {
                gullScene.Free();
            }

            Assert(canonicalCrab.AssetPaths.Contains(ModelDb.Power<BarricadePower>().ResolvedBigIconPath),
                "Suite 0: ThingsTeapotHermitCrab.AssetPaths preloads vanilla BarricadePower icon");

            // Verify SeagullSnatchFlightChoreography deterministic flight curve & bank-turn invariants
            {
                Vector2 target = new(-1040f, -35f);
                var s0 = SeagullSnatchFlightChoreography.Evaluate(0f, target);
                var sArr = SeagullSnatchFlightChoreography.Evaluate(SeagullSnatchFlightChoreography.SwoopDuration, target);
                var sEnd = SeagullSnatchFlightChoreography.Evaluate(SeagullSnatchFlightChoreography.TotalDuration, target);
                Assert(s0.LocalPositionOffset.Length() < 0.01f && MathF.Abs(s0.ScaleXFactor - 1f) < 0.001f
                    && !s0.IsFlippedRight && s0.ActiveClip == "swoop_dive" && s0.ZIndexOffset > 0,
                    "Suite 0: FlightChoreography starts at (0,0), ScaleX=+1.0, clip='swoop_dive', elevated ZIndex");
                Assert(sArr.LocalPositionOffset.DistanceTo(target) < 0.01f && MathF.Abs(sArr.ScaleXFactor - 1f) < 0.001f
                    && sArr.ActiveClip == "snatch",
                    $"Suite 0: FlightChoreography arrives at targetLocalOffset at t=0.46 (err={sArr.LocalPositionOffset.DistanceTo(target):F3})");

                float minY = 0f;
                float minAbsScaleX = float.MaxValue;
                bool flipIntervalOk = true;
                for (int step = 0; step <= 152; step++)
                {
                    float t = step * 0.01f;
                    var sample = SeagullSnatchFlightChoreography.Evaluate(t, target);
                    minY = MathF.Min(minY, sample.LocalPositionOffset.Y);
                    minAbsScaleX = MathF.Min(minAbsScaleX, MathF.Abs(sample.ScaleXFactor));
                    if (t >= 0.88f && t < 1.46f && (!sample.IsFlippedRight || MathF.Abs(sample.ScaleXFactor) < 0.19f))
                        flipIntervalOk = false;
                }

                Assert(minY < -100f, $"Suite 0: FlightChoreography peaks overhead arc mid-flight (minY={minY:F1} < -100)");
                Assert(flipIntervalOk && minAbsScaleX >= 0.19f,
                    $"Suite 0: FlightChoreography flips IsFlippedRight during [0.88, 1.46) with |ScaleXFactor| >= 0.19 (minAbs={minAbsScaleX:F3})");
                Assert(sEnd.LocalPositionOffset.Length() < 0.01f && MathF.Abs(sEnd.ScaleXFactor - 1f) < 0.001f
                    && !sEnd.IsFlippedRight && sEnd.ZIndexOffset == 0,
                    "Suite 0: FlightChoreography returns cleanly to (0,0), ScaleX=+1.0, ZIndexOffset=0 at t=1.52");
            }

            Assert(ResourceLoader.Exists("res://scenes/backgrounds/things_teapot_crab_seagull_encounter/things_teapot_crab_seagull_encounter_background.tscn"),
                "Suite 0: things_teapot_crab_seagull_encounter_background.tscn exists");
            Assert(ResourceLoader.Exists("res://scenes/backgrounds/things_teapot_crab_seagull_encounter/layers/things_teapot_crab_seagull_encounter_bg_00_a.tscn")
                && ResourceLoader.Exists("res://scenes/backgrounds/things_teapot_crab_seagull_encounter/layers/things_teapot_crab_seagull_encounter_bg_00_b.tscn")
                && ResourceLoader.Exists("res://scenes/backgrounds/things_teapot_crab_seagull_encounter/layers/things_teapot_crab_seagull_encounter_bg_00_c.tscn")
                && ResourceLoader.Exists("res://scenes/backgrounds/things_teapot_crab_seagull_encounter/layers/things_teapot_crab_seagull_encounter_fg_a.tscn"),
                "Suite 0: All 3 Journey Train biome layers (_bg_00_a, _bg_00_b, _bg_00_c) + _fg_a exist");

            Assert(ResourceLoader.Exists(canonicalBoiling.ResolvedBigIconPath)
                && ResourceLoader.Exists("res://images/atlases/power_atlas.sprites/things_boiling_shell_power.tres"),
                $"Suite 0: ThingsBoilingShellPower icon & atlas .tres exist ({canonicalBoiling.ResolvedBigIconPath})");
            Assert(ResourceLoader.Exists(canonicalBeak.ResolvedBigIconPath)
                && ResourceLoader.Exists("res://images/atlases/power_atlas.sprites/things_beak_snatch_power.tres"),
                $"Suite 0: ThingsBeakSnatchPower icon & atlas .tres exist ({canonicalBeak.ResolvedBigIconPath})");
        }

        // Suite 1, 2 & 3 — Turn 1 Staggered Opening, Turn 2 AfterPlayerTurnStartLate Live Hand Snatch, & 2-Hit Knock-Loose Counterplay
        {
            var fix = TeapotSeagullScenario(playerCount: 1, ascension: 0, seed: "ts-suite1-3-snatch-drop");
            Player player = fix.State.Players[0];
            try
            {
                await StartTeapotSeagullCombatAsync(fix);

                ThingsBoilingShellPower? frontShell = fix.CrabFront.Creature.GetPower<ThingsBoilingShellPower>();
                ThingsBoilingShellPower? rearShell = fix.CrabRear.Creature.GetPower<ThingsBoilingShellPower>();
                ThingsBeakSnatchPower? beakPower = fix.Seagull.Creature.GetPower<ThingsBeakSnatchPower>();

                Assert(frontShell != null && frontShell.Amount == 1 && rearShell != null && rearShell.Amount == 1,
                    "Suite 1: Both Teapot Hermit Crabs start with ThingsBoilingShellPower (Amount == 1 on A0)");
                Assert(fix.CrabFront.Creature.HasPower<BarricadePower>() && fix.CrabRear.Creature.HasPower<BarricadePower>()
                    && !fix.Seagull.Creature.HasPower<BarricadePower>(),
                    "Suite 1: Both Teapot Hermit Crabs start with innate vanilla BarricadePower (Seagull does not)");
                Assert(beakPower != null && !beakPower.HasHeldCards && beakPower.DisplayAmount == 0 && !fix.Seagull.IsHoldingCard,
                    "Suite 1: Soot Seagull starts with ThingsBeakSnatchPower (empty beak, DisplayAmount == 0)");

                Assert(fix.CrabFront.NextMove?.Id == ThingsTeapotHermitCrab.BrewShellMoveId
                    && fix.CrabFront.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(fix.State.PlayerCreatures, fix.CrabFront.Creature) == 5
                    && fix.CrabFront.NextMove.Intents.Any(i => i is DefendIntent),
                    $"Suite 1: crab_front Turn 1 intent is BREW_SHELL_MOVE (5 dmg + Defend), got {fix.CrabFront.NextMove?.Id}");
                Assert(fix.CrabRear.NextMove?.Id == ThingsTeapotHermitCrab.ClawPinchMoveId
                    && fix.CrabRear.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(fix.State.PlayerCreatures, fix.CrabRear.Creature) == 6
                    && fix.CrabRear.NextMove.Intents.Any(i => i is DefendIntent),
                    $"Suite 1: crab_rear Turn 1 intent is CLAW_PINCH_MOVE (6 dmg + Defend), got {fix.CrabRear.NextMove?.Id}");
                Assert(fix.Seagull.NextMove?.Id == ThingsSootSeagull.SnatchSwoopMoveId
                    && fix.Seagull.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(fix.State.PlayerCreatures, fix.Seagull.Creature) == 7
                    && fix.Seagull.NextMove.Intents.Any(i => i is CardDebuffIntent),
                    $"Suite 1: seagull Turn 1 intent is SNATCH_SWOOP_MOVE (7 dmg + CardDebuffIntent), got {fix.Seagull.NextMove?.Id}");

                int deckCountBefore = player.Deck.Cards.Count;
                CardModel[] deckSnapshotBefore = player.Deck.Cards.ToArray();
                Assert(PileType.Hand.GetPile(player).Cards.Count == 0, "Suite 1: Player Hand is empty entering Enemy Turn 1");

                // Execute Enemy Turn 1 -> Player Turn 2 (WITHOUT Player Turn Start hooks first, to verify armed deferred snatch!)
                int hpBeforeT1 = player.Creature.CurrentHp;
                await ExecuteTeapotSeagullTurnAsync(fix, drawCardsAtNextPlayerTurn: 5, triggerPlayerTurnStartHooks: false);

                Assert(hpBeforeT1 - player.Creature.CurrentHp == 18,
                    $"Suite 1: Enemy Turn 1 dealt exact 5 (crab_front) + 6 (crab_rear) + 7 (seagull) = 18 dmg (lost {hpBeforeT1 - player.Creature.CurrentHp})");
                Assert(fix.CrabFront.Creature.Block == 5 && fix.CrabRear.Creature.Block == 7 && fix.Seagull.Creature.Block == 2,
                    $"Suite 1: Turn 1 Attack+Defend Block == front 5, rear 2+5=7, gull 2 (front={fix.CrabFront.Creature.Block}, rear={fix.CrabRear.Creature.Block}, gull={fix.Seagull.Creature.Block})");
                Assert(beakPower!.HasPendingSnatchForPlayer(player) && !beakPower.HasHeldCards && beakPower.DisplayAmount == 0,
                    "Suite 1: SNATCH_SWOOP with empty Hand armed deferred Turn-Start Hand snatch");

                // Suite 2 — Fire AfterPlayerTurnStartLate after Player drew 5 cards!
                CardPile handPile = PileType.Hand.GetPile(player);
                Assert(handPile.Cards.Count == 5, $"Suite 2: Player drew 5 cards entering Turn 2 (got {handPile.Cards.Count})");
                CardModel[] drawnBeforeSnatch = handPile.Cards.ToArray();

                await Hook.AfterPlayerTurnStart(fix.State, Choice, player);

                Assert(handPile.Cards.Count == 4 && beakPower.HasHeldCards && beakPower.HeldCards.Count == 1,
                    $"Suite 2: AfterPlayerTurnStartLate live-snatched 1 card from Hand (hand={handPile.Cards.Count}, held={beakPower.HeldCards.Count})");
                CardModel snatchedCard = beakPower.HeldCards[0];
                Assert(drawnBeforeSnatch.Contains(snatchedCard) && !handPile.Cards.Contains(snatchedCard)
                    && snatchedCard.Pile == null && snatchedCard.HasBeenRemovedFromState,
                    $"Suite 2: Snatched card '{snatchedCard.Id}' was cleanly removed from Hand combat pile");
                Assert(beakPower.DisplayAmount == 2 && fix.Seagull.IsHoldingCard,
                    $"Suite 2: DisplayAmount == 2 and IsHoldingCard == true (disp={beakPower.DisplayAmount}, holding={fix.Seagull.IsHoldingCard})");
                static IEnumerable<IHoverTip> ReadExtraHoverTips(PowerModel power) =>
#if STS2_V111_1
                    (IEnumerable<IHoverTip>)typeof(PowerModel)
                        .GetProperty("ExtraHoverTips", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .GetValue(power)!;
#else
                    power.GetExtraHoverTips();
#endif
                CardHoverTip[] cardTips = ReadExtraHoverTips(beakPower).OfType<CardHoverTip>().ToArray();
                Assert(cardTips.Length == 1 && ReferenceEquals(cardTips[0].Card, snatchedCard),
                    "Suite 2: ThingsBeakSnatchPower.ExtraHoverTips exposes the EXACT snatched CardModel");
                Assert(player.Deck.Cards.Count == deckCountBefore && player.Deck.Cards.SequenceEqual(deckSnapshotBefore),
                    "Suite 2: Permanent Deck is completely untouched by Hand snatch");

                // Suite 3 — Knock-Loose Counterplay (2 Powered Attack Hits, ignoring non-Attack Unpowered damage!)
                CardModel strike1 = fix.State.CreateCard<StrikeIronclad>(player);
                await DamageCmd.Attack(6m).FromCard(strike1, null).Targeting(fix.Seagull.Creature).Execute(Choice);
                Assert(beakPower.HasHeldCards && beakPower.DisplayAmount == 1 && fix.Seagull.IsHoldingCard
                    && !handPile.Cards.Contains(snatchedCard),
                    $"Suite 3: 1st Attack hit decremented DisplayAmount 2 -> 1 while still holding (disp={beakPower.DisplayAmount})");

                // Non-attack unpowered damage must NOT decrement hits-to-drop!
                await CreatureCmd.Damage(Choice, fix.Seagull.Creature, 5m, ValueProp.Unpowered | ValueProp.Unblockable, player.Creature);
                Assert(beakPower.HasHeldCards && beakPower.DisplayAmount == 1,
                    $"Suite 3: Unpowered non-Attack damage did NOT knock loose (disp={beakPower.DisplayAmount})");

                // Simulated external combat preview damage must NOT decrement hits-to-drop or drop card!
                using (STS2_Things.Compatibility.ExternalCombatSimulationGuard.BeginSimulatedExternalPreviewForTest())
                {
                    CardModel simStrike = fix.State.CreateCard<StrikeIronclad>(player);
                    await DamageCmd.Attack(6m).FromCard(simStrike, null).Targeting(fix.Seagull.Creature).Execute(Choice);
                }
                Assert(beakPower.HasHeldCards && beakPower.DisplayAmount == 1 && !handPile.Cards.Contains(snatchedCard),
                    $"Suite 3: External preview simulation did NOT decrement hits-to-drop (disp={beakPower.DisplayAmount})");

                // 2nd Attack hit knocks the EXACT card straight back into Hand!
                CardModel strike2 = fix.State.CreateCard<StrikeIronclad>(player);
                await DamageCmd.Attack(6m).FromCard(strike2, null).Targeting(fix.Seagull.Creature).Execute(Choice);
                Assert(!beakPower.HasHeldCards && beakPower.HeldCards.Count == 0 && beakPower.DisplayAmount == 0
                    && !fix.Seagull.IsHoldingCard && ReadExtraHoverTips(beakPower).OfType<CardHoverTip>().Count() == 0,
                    $"Suite 3: 2nd Attack hit knocked card loose (held={beakPower.HeldCards.Count}, disp={beakPower.DisplayAmount}, holding={fix.Seagull.IsHoldingCard})");
                Assert(handPile.Cards.Contains(snatchedCard) && !snatchedCard.HasBeenRemovedFromState
                    && snatchedCard.Pile?.Type == PileType.Hand,
                    $"Suite 3: Exact snatched card '{snatchedCard.Id}' returned straight into Hand with HasBeenRemovedFromState == false");

                // Verify the returned card is immediately playable via native AutoPlay!
                Creature? playTarget = snatchedCard.TargetType == TargetType.AnyEnemy ? fix.CrabFront.Creature : null;
                await CardCmd.AutoPlay(Choice, snatchedCard, playTarget, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                Assert(snatchedCard.Pile?.Type == PileType.Discard,
                    $"Suite 3: Returned card '{snatchedCard.Id}' played cleanly to Discard (pile={snatchedCard.Pile?.Type})");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // Suite 4 — Immediate Retained-Hand Snatch (No Double-Snatch) & Smart Seagull ConditionalBranchState Flow
        {
            var fix = TeapotSeagullScenario(playerCount: 1, ascension: 0, seed: "ts-suite4-retained-branch");
            Player player = fix.State.Players[0];
            try
            {
                await StartTeapotSeagullCombatAsync(fix);
                ThingsBeakSnatchPower beakPower = fix.Seagull.Creature.GetPower<ThingsBeakSnatchPower>()!;

                CardPile handPile = PileType.Hand.GetPile(player);
                CardModel retainedBash = fix.State.CreateCard<Bash>(player);
                CardModel retainedDefend = fix.State.CreateCard<DefendIronclad>(player);
                await CardPileCmd.Add(retainedBash, PileType.Hand, skipVisuals: true);
                await CardPileCmd.Add(retainedDefend, PileType.Hand, skipVisuals: true);
                Assert(handPile.Cards.Count == 2, "Suite 4: Prepared 2 Retained cards in Hand before Enemy Turn 1");

                // Enemy Turn 1 SNATCH_SWOOP snatches 1 Retained card IMMEDIATELY; Turn 2 draw + hooks must NOT double-snatch!
                await ExecuteTeapotSeagullTurnAsync(fix, drawCardsAtNextPlayerTurn: 3, triggerPlayerTurnStartHooks: true);
                Assert(beakPower.HasHeldCards && beakPower.HeldCards.Count == 1 && !beakPower.HasPendingSnatchForPlayer(player)
                    && beakPower.DisplayAmount == 2 && fix.Seagull.IsHoldingCard,
                    $"Suite 4: Retained Hand card snatched immediately with ZERO double-snatch (held={beakPower.HeldCards.Count}, pending={beakPower.PendingSnatchCount})");
                Assert(handPile.Cards.Count == 4, $"Suite 4: Hand has 1 remaining Retained + 3 drawn = 4 cards (got {handPile.Cards.Count})");
                Assert(fix.Seagull.NextMove?.Id == ThingsSootSeagull.SootGaleMoveId,
                    $"Suite 4: Seagull Turn 2 is SOOT_GALE_MOVE (got {fix.Seagull.NextMove?.Id})");

                // Leave card held through Turn 2 SOOT_GALE -> Turn 3 MUST roll BEAK_PECK_MOVE (not SNATCH_SWOOP!)
                await ExecuteTeapotSeagullTurnAsync(fix, drawCardsAtNextPlayerTurn: 0, triggerPlayerTurnStartHooks: true);
                Assert(fix.Seagull.NextMove?.Id == ThingsSootSeagull.BeakPeckMoveId
                    && fix.Seagull.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(fix.State.PlayerCreatures, fix.Seagull.Creature) == 8,
                    $"Suite 4: While holding card, Seagull Turn 3 rolls BEAK_PECK_MOVE (8 dmg), got {fix.Seagull.NextMove?.Id}");

                // Knock the card loose on Turn 3 -> after BEAK_PECK, Turn 4 MUST re-roll SNATCH_SWOOP_MOVE!
                CardModel hitA = fix.State.CreateCard<StrikeIronclad>(player);
                CardModel hitB = fix.State.CreateCard<StrikeIronclad>(player);
                await DamageCmd.Attack(6m).FromCard(hitA, null).Targeting(fix.Seagull.Creature).Execute(Choice);
                await DamageCmd.Attack(6m).FromCard(hitB, null).Targeting(fix.Seagull.Creature).Execute(Choice);
                Assert(!beakPower.HasHeldCards && !fix.Seagull.IsHoldingCard,
                    "Suite 4: Knocked card loose on Turn 3");

                await ExecuteTeapotSeagullTurnAsync(fix, drawCardsAtNextPlayerTurn: 0, triggerPlayerTurnStartHooks: true);
                Assert(fix.Seagull.NextMove?.Id == ThingsSootSeagull.SnatchSwoopMoveId,
                    $"Suite 4: After losing held card, Seagull Turn 4 re-rolls SNATCH_SWOOP_MOVE (got {fix.Seagull.NextMove?.Id})");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // Suite 5 — Death Release Counterplay
        {
            var fix = TeapotSeagullScenario(playerCount: 1, ascension: 0, seed: "ts-suite5-death-release");
            Player player = fix.State.Players[0];
            try
            {
                await StartTeapotSeagullCombatAsync(fix);
                ThingsBeakSnatchPower beakPower = fix.Seagull.Creature.GetPower<ThingsBeakSnatchPower>()!;

                await ExecuteTeapotSeagullTurnAsync(fix, drawCardsAtNextPlayerTurn: 5, triggerPlayerTurnStartHooks: true);
                Assert(beakPower.HasHeldCards && beakPower.HeldCards.Count == 1,
                    "Suite 5: Seagull is holding 1 snatched card before lethal hit");
                CardModel heldBeforeDeath = beakPower.HeldCards[0];
                CardPile handPile = PileType.Hand.GetPile(player);
                Assert(!handPile.Cards.Contains(heldBeforeDeath), "Suite 5: Held card is absent from Hand before Seagull dies");

                // Kill Soot Seagull outright in 1 lethal strike (keeps crabs alive so combat does not end!)
                CardModel lethalStrike = fix.State.CreateCard<StrikeIronclad>(player);
                await DamageCmd.Attack(500m).FromCard(lethalStrike, null).Targeting(fix.Seagull.Creature).Execute(Choice);

                Assert(fix.Seagull.Creature.IsDead, "Suite 5: Soot Seagull died from lethal attack");
                Assert(!beakPower.HasHeldCards && beakPower.HeldCards.Count == 0 && !fix.Seagull.IsHoldingCard,
                    "Suite 5: BeforeDeath cleared held cards and reset IsHoldingCard");
                Assert(handPile.Cards.Contains(heldBeforeDeath) && !heldBeforeDeath.HasBeenRemovedFromState
                    && heldBeforeDeath.Pile?.Type == PileType.Hand,
                    $"Suite 5: Killing Soot Seagull returned EXACT card '{heldBeforeDeath.Id}' straight back to Hand");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // Suite 6 — Barricade Persistence + Boiling Shell Counterplay (Unbroken vs Broken Block), All 3 Crab Moves Attack+Defend, Scalding Pour Weak, & Soot Gale
        {
            var fix = TeapotSeagullScenario(playerCount: 1, ascension: 0, seed: "ts-suite6-boiling-soot-weak");
            Player player = fix.State.Players[0];
            try
            {
                await StartTeapotSeagullCombatAsync(fix);

                // Turn 1: crab_front BREW_SHELL (5 dmg, +5 self, +2 rear, +2 gull) + crab_rear CLAW_PINCH (6 dmg, +5 self -> 7) + seagull SNATCH_SWOOP (7 dmg)
                await ExecuteTeapotSeagullTurnAsync(fix, drawCardsAtNextPlayerTurn: 0, triggerPlayerTurnStartHooks: false);
                Assert(fix.CrabFront.Creature.Block == 5 && fix.CrabFront.IsBoiling,
                    $"Suite 6: crab_front holds 5 Block (IsBoiling == true, got {fix.CrabFront.Creature.Block})");
                Assert(fix.CrabRear.Creature.Block == 7 && fix.CrabRear.IsBoiling,
                    $"Suite 6: crab_rear holds 7 Block (2 ally + 5 Claw Pinch, got {fix.CrabRear.Creature.Block})");
                Assert(fix.Seagull.Creature.Block == 2,
                    $"Suite 6: seagull holds 2 Block from front Brew Shell (got {fix.Seagull.Creature.Block})");

                // Player Turn 2: Break crab_rear's 7 Block completely down to 0, leaving crab_front's 5 Block intact!
                CardModel breakerStrike = fix.State.CreateCard<StrikeIronclad>(player);
                await DamageCmd.Attack(14m).FromCard(breakerStrike, null).Targeting(fix.CrabRear.Creature).Execute(Choice);
                Assert(fix.CrabRear.Creature.Block == 0 && !fix.CrabRear.IsBoiling,
                    $"Suite 6: Breaking crab_rear's Block cleared it to 0 (Block={fix.CrabRear.Creature.Block})");
                Assert(fix.CrabFront.Creature.Block == 5 && fix.CrabFront.IsBoiling,
                    "Suite 6: crab_front's Block remained unbroken (5)");

                Assert(fix.CrabFront.NextMove?.Id == ThingsTeapotHermitCrab.ScaldingPourMoveId
                    && fix.CrabFront.NextMove.Intents.OfType<MultiAttackIntent>().Single().GetTotalDamage(fix.State.PlayerCreatures, fix.CrabFront.Creature) == 8
                    && fix.CrabFront.NextMove.Intents.Any(i => i is DefendIntent)
                    && fix.CrabFront.NextMove.Intents.Any(i => i is DebuffIntent),
                    $"Suite 6: crab_front Turn 2 is SCALDING_POUR_MOVE (4x2 + Defend + Debuff, got {fix.CrabFront.NextMove?.Id})");
                Assert(fix.CrabRear.NextMove?.Id == ThingsTeapotHermitCrab.BrewShellMoveId
                    && fix.CrabRear.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(fix.State.PlayerCreatures, fix.CrabRear.Creature) == 5
                    && fix.CrabRear.NextMove.Intents.Any(i => i is DefendIntent),
                    $"Suite 6: crab_rear Turn 2 is BREW_SHELL_MOVE (5 dmg + Defend, got {fix.CrabRear.NextMove?.Id})");
                Assert(fix.Seagull.NextMove?.Id == ThingsSootSeagull.SootGaleMoveId,
                    $"Suite 6: seagull Turn 2 is SOOT_GALE_MOVE (got {fix.Seagull.NextMove?.Id})");

                // Execute Enemy Turn 2:
                // - BeforeSideTurnStart: crab_front boils over (+1 Str!), crab_rear gets +0 Str!
                // - AfterTurnStart: crab_front KEEPS 5 Block via BarricadePower; seagull's 2 Block clears to 0!
                // - crab_front SCALDING_POUR deals (4+1)*2 = 10 dmg + 4 self Block + 1 Weak!
                // - crab_rear BREW_SHELL deals 5 dmg + 5 self Block + 2 ally Block!
                // - seagull SOOT_GALE deals 5 dmg, adds 1 vanilla Soot to Discard, grants +3 Block to all 3 allies!
                int hpBeforeT2 = player.Creature.CurrentHp;
                int sootBeforeT2 = PileType.Discard.GetPile(player).Cards.Count(c => c is Soot);

                await ExecuteTeapotSeagullTurnAsync(
                    fix,
                    drawCardsAtNextPlayerTurn: 0,
                    triggerPlayerTurnStartHooks: false,
                    onAfterEnemyBlockClear: () =>
                    {
                        Assert(fix.CrabFront.Creature.Block == 5,
                            $"Suite 6: BarricadePower preserved crab_front's 5 Block across AfterTurnStart (got {fix.CrabFront.Creature.Block})");
                        Assert(fix.CrabFront.Creature.GetPowerAmount<StrengthPower>() == 1,
                            $"Suite 6: BoilingShellPower still boiled over as usual for +1 Strength (Str={fix.CrabFront.Creature.GetPowerAmount<StrengthPower>()})");
                        Assert(fix.CrabRear.Creature.Block == 0 && fix.CrabRear.Creature.GetPowerAmount<StrengthPower>() == 0,
                            $"Suite 6: Broken crab_rear remained at 0 Block and gained 0 Strength (Block={fix.CrabRear.Creature.Block}, Str={fix.CrabRear.Creature.GetPowerAmount<StrengthPower>()})");
                        Assert(fix.Seagull.Creature.Block == 0,
                            $"Suite 6: Non-Barricade seagull cleared its 2 Block normally at AfterTurnStart (Block={fix.Seagull.Creature.Block})");
                    });

                Assert(hpBeforeT2 - player.Creature.CurrentHp == 20,
                    $"Suite 6: Turn 2 dealt exact (4+1)*2 = 10 (Scalding Pour) + 5 (rear Brew Shell) + 5 (Soot Gale) = 20 dmg (lost {hpBeforeT2 - player.Creature.CurrentHp})");
                Assert(player.Creature.GetPowerAmount<WeakPower>() >= 1,
                    $"Suite 6: Scalding Pour applied WeakPower to player (Weak={player.Creature.GetPowerAmount<WeakPower>()})");
                int sootAfterT2 = PileType.Discard.GetPile(player).Cards.Count(c => c is Soot);
                Assert(sootAfterT2 == sootBeforeT2 + 1,
                    $"Suite 6: Soot Gale added exact 1 vanilla Soot card to player's Discard (delta={sootAfterT2 - sootBeforeT2})");
                Assert(fix.CrabFront.Creature.Block == 14 && fix.CrabRear.Creature.Block == 8 && fix.Seagull.Creature.Block == 5,
                    $"Suite 6: Turn 2 cumulative Block == front 5(Barricade)+4+2+3=14, rear 5+3=8, gull 2+3=5 (front={fix.CrabFront.Creature.Block}, rear={fix.CrabRear.Creature.Block}, gull={fix.Seagull.Creature.Block})");
                Assert(fix.CrabFront.NextMove?.Id == ThingsTeapotHermitCrab.ClawPinchMoveId
                    && fix.CrabFront.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(fix.State.PlayerCreatures, fix.CrabFront.Creature) == 7
                    && fix.CrabFront.NextMove.Intents.Any(i => i is DefendIntent),
                    $"Suite 6: crab_front Turn 3 rolls CLAW_PINCH_MOVE (6+1=7 dmg + Defend, got {fix.CrabFront.NextMove?.Id})");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // Suite 7 — A9+ (ToughEnemies + DeadlyEnemies) Scaling & 4-Player Co-op Isolation
        {
            var fix = TeapotSeagullScenario(playerCount: 4, ascension: 9, seed: "ts-suite7-a9-4p");
            try
            {
                await StartTeapotSeagullCombatAsync(fix);

                Assert(fix.CrabFront.MinInitialHp == 54 && fix.CrabFront.MaxInitialHp == 60,
                    $"Suite 7: A9+ Teapot Hermit Crab HP range is 54..60 (got {fix.CrabFront.MinInitialHp}..{fix.CrabFront.MaxInitialHp})");
                Assert(fix.Seagull.MinInitialHp == 62 && fix.Seagull.MaxInitialHp == 68,
                    $"Suite 7: A9+ Soot Seagull HP range is 62..68 (got {fix.Seagull.MinInitialHp}..{fix.Seagull.MaxInitialHp})");
                Assert(fix.CrabFront.BoilingShellStrength == 1
                    && fix.CrabFront.BrewShellDamage == 6 && fix.CrabFront.BrewSelfBlock == 6 && fix.CrabFront.BrewAllyBlock == 3
                    && fix.CrabFront.ScaldingPourDamage == 4 && fix.CrabFront.ScaldingPourBlock == 5
                    && fix.CrabFront.ClawPinchDamage == 8 && fix.CrabFront.ClawPinchBlock == 6,
                    "Suite 7: A9+ Crab values match BoilingShell +1, Brew 6dmg+6/3blk, ScaldingPour 4x2+5blk, ClawPinch 8dmg+6blk");
                Assert(fix.Seagull.SnatchSwoopDamage == 9
                    && fix.Seagull.SootGaleDamage == 7 && fix.Seagull.SootGaleAllyBlock == 4
                    && fix.Seagull.BeakPeckDamage == 10,
                    "Suite 7: A9+ Seagull values match SnatchSwoop 9, SootGale 7 (+4 ally Block), BeakPeck 10");
                Assert(fix.CrabFront.Creature.GetPowerAmount<ThingsBoilingShellPower>() == 1
                    && fix.CrabFront.Creature.HasPower<BarricadePower>()
                    && fix.CrabRear.Creature.HasPower<BarricadePower>(),
                    $"Suite 7: A9+ both crabs start with Boiling Shell Amount == 1 and innate BarricadePower (got {fix.CrabFront.Creature.GetPowerAmount<ThingsBoilingShellPower>()})");

                ThingsBeakSnatchPower beakPower = fix.Seagull.Creature.GetPower<ThingsBeakSnatchPower>()!;

                // Enemy Turn 1 -> Player Turn 2: each of the 4 players draws 5 cards & Seagull snatches 1 distinct card from EACH player!
                await ExecuteTeapotSeagullTurnAsync(fix, drawCardsAtNextPlayerTurn: 5, triggerPlayerTurnStartHooks: true);

                Assert(beakPower.HasHeldCards && beakPower.HeldCards.Count == 4
                    && beakPower.RequiredHitsToDrop == 4 && beakPower.DisplayAmount == 4
                    && fix.Seagull.HasHeldCardForAllAlivePlayers,
                    $"Suite 7: 4P Turn 2 live snatch holds exact 4 cards (1 per player), DisplayAmount == 4 (held={beakPower.HeldCards.Count}, req={beakPower.RequiredHitsToDrop}, disp={beakPower.DisplayAmount})");

                var heldByPlayer = new Dictionary<ulong, CardModel>(4);
                foreach (Player p in fix.State.Players)
                {
                    CardModel? owned = beakPower.HeldCards.SingleOrDefault(c => c.Owner == p);
                    Assert(owned != null && PileType.Hand.GetPile(p).Cards.Count == 4,
                        $"Suite 7: Player {p.NetId} has exact 1 card held in beak and 4 cards left in Hand");
                    heldByPlayer[p.NetId] = owned!;
                }

                // Hitting Seagull 4 times (RequiredHitsToDrop = max(2, livingPlayers)) knocks loose ALL 4 cards and returns EACH card to its EXACT owning player's Hand!
                CardModel p0Hit1 = fix.State.CreateCard<StrikeIronclad>(fix.State.Players[0]);
                CardModel p1Hit2 = fix.State.CreateCard<StrikeIronclad>(fix.State.Players[1]);
                CardModel p2Hit3 = fix.State.CreateCard<StrikeIronclad>(fix.State.Players[2]);
                CardModel p3Hit4 = fix.State.CreateCard<StrikeIronclad>(fix.State.Players[3]);
                await DamageCmd.Attack(6m).FromCard(p0Hit1, null).Targeting(fix.Seagull.Creature).Execute(Choice);
                Assert(beakPower.DisplayAmount == 3 && beakPower.HeldCards.Count == 4,
                    "Suite 7: 4P 1st Attack hit decrements DisplayAmount 4 -> 3");
                await DamageCmd.Attack(6m).FromCard(p1Hit2, null).Targeting(fix.Seagull.Creature).Execute(Choice);
                Assert(beakPower.DisplayAmount == 2 && beakPower.HeldCards.Count == 4,
                    "Suite 7: 4P 2nd Attack hit decrements DisplayAmount 3 -> 2");
                await DamageCmd.Attack(6m).FromCard(p2Hit3, null).Targeting(fix.Seagull.Creature).Execute(Choice);
                Assert(beakPower.DisplayAmount == 1 && beakPower.HeldCards.Count == 4,
                    "Suite 7: 4P 3rd Attack hit decrements DisplayAmount 2 -> 1");
                await DamageCmd.Attack(6m).FromCard(p3Hit4, null).Targeting(fix.Seagull.Creature).Execute(Choice);
                Assert(!beakPower.HasHeldCards && beakPower.HeldCards.Count == 0 && beakPower.DisplayAmount == 0,
                    "Suite 7: 4P 4th Attack hit released all 4 held cards");

                foreach (Player p in fix.State.Players)
                {
                    CardModel expectedCard = heldByPlayer[p.NetId];
                    CardPile pHand = PileType.Hand.GetPile(p);
                    Assert(pHand.Cards.Contains(expectedCard) && pHand.Cards.Count == 5 && expectedCard.Owner == p,
                        $"Suite 7: Player {p.NetId}'s EXACT snatched card '{expectedCard.Id}' returned to Player {p.NetId}'s Hand");
                }

                // Enemy Turn 2 (crab_front still has unbroken 4P-scaled Block via Barricade!) -> A9+ Boiling Shell grants exact +1 Strength!
                int frontBlockBeforeTurn2 = fix.CrabFront.Creature.Block;
                Assert(frontBlockBeforeTurn2 >= 6,
                    $"Suite 7: A9+ 4P crab_front holds scaled Barricade Block >= 6 before Turn 2 (Block={frontBlockBeforeTurn2})");
                await ExecuteTeapotSeagullTurnAsync(
                    fix,
                    drawCardsAtNextPlayerTurn: 0,
                    triggerPlayerTurnStartHooks: false,
                    onAfterEnemyBlockClear: () =>
                    {
                        Assert(fix.CrabFront.Creature.Block == frontBlockBeforeTurn2,
                            $"Suite 7: A9+ Barricade preserved crab_front's full {frontBlockBeforeTurn2} Block across AfterTurnStart (Block={fix.CrabFront.Creature.Block})");
                    });
                Assert(fix.CrabFront.Creature.GetPowerAmount<StrengthPower>() == 1,
                    $"Suite 7: A9+ unbroken crab_front boiled over for exact +1 Strength (Str={fix.CrabFront.Creature.GetPowerAmount<StrengthPower>()})");

                // RequiredHitsToDrop tracks livingPlayers (floored at 2) instead of raw/dead party size
                fix.State.Players[3].Creature.SetCurrentHpInternal(0);
                Assert(beakPower.RequiredHitsToDrop == 3,
                    $"Suite 7: With 3/4 living players, RequiredHitsToDrop == 3 (got {beakPower.RequiredHitsToDrop})");
                fix.State.Players[2].Creature.SetCurrentHpInternal(0);
                fix.State.Players[1].Creature.SetCurrentHpInternal(0);
                Assert(beakPower.RequiredHitsToDrop == 2,
                    $"Suite 7: With 1/4 living players, RequiredHitsToDrop floors at 2 (got {beakPower.RequiredHitsToDrop})");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        File.WriteAllText(Path.Combine(output, "checks.json"),
            JsonSerializer.Serialize(checks, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"ThingsTeapotCrabSeagull actions regression: PASS ({checks.Count} checks: static/Spine swoop_dive+fly_back & FlightChoreography math, innate Barricade + Boiling Shell, all 3 Attack+Defend Crab moves, T2 AfterPlayerTurnStartLate live snatch + hover tip + untouched Deck, Retained immediate snatch + no double-snatch, 2-hit knock-loose + playable return, death release, Barricade Block persistence vs broken Block, Scalding Pour Weak, Soot Gale Soot+Block, A9+ 4P isolation OK)");
    }

    private async Task RenderTeapotSeagullPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = TeapotSeagullOutput(root, "preview");
        Directory.CreateDirectory(output);
        foreach (string f in Directory.GetFiles(output, "frame_*.png")) File.Delete(f);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine extension load failed");

        var fix = TeapotSeagullScenario(playerCount: 1, ascension: 0, seed: "ts-preview");
        fix.State.Players[0].Creature.SetMaxHpInternal(80);
        fix.State.Players[0].Creature.SetCurrentHpInternal(80);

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

        // Mount live Intact Coastal Sea Train background (`things_teapot_crab_seagull_encounter_background.tscn` -> NJourneyTrainBackground)!
        var bgScene = GD.Load<PackedScene>("res://scenes/backgrounds/things_teapot_crab_seagull_encounter/things_teapot_crab_seagull_encounter_background.tscn");
        var bg00Scene = GD.Load<PackedScene>("res://scenes/backgrounds/things_teapot_crab_seagull_encounter/layers/things_teapot_crab_seagull_encounter_bg_00_a.tscn");
        var fgScene = GD.Load<PackedScene>("res://scenes/backgrounds/things_teapot_crab_seagull_encounter/layers/things_teapot_crab_seagull_encounter_fg_a.tscn");
        var bg = bgScene.Instantiate<NJourneyTrainBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = bg00Scene.Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = fgScene.Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);
        bg.GetNode<Control>("Foreground").ZIndex = 20;

        var encScene = GD.Load<PackedScene>("res://scenes/encounters/things_teapot_crab_seagull_encounter.tscn").Instantiate<Control>();
        Vector2 crabFrontPos = encScene.GetNode<Marker2D>(ThingsTeapotCrabSeagullEncounter.CrabFrontSlot).Position;
        Vector2 crabRearPos = encScene.GetNode<Marker2D>(ThingsTeapotCrabSeagullEncounter.CrabRearSlot).Position;
        Vector2 seagullPos = encScene.GetNode<Marker2D>(ThingsTeapotCrabSeagullEncounter.SeagullSlot).Position;
        encScene.QueueFree();

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var harmony = new Harmony("ThingsTeapotSeagull.PreviewRender");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TeapotSeagullCreatureNode)));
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
            var refreshActors = typeof(NJourneyTrainBackground).GetMethod("RefreshActorBindings", BindingFlags.Instance | BindingFlags.NonPublic);

            NCreature MountCreature(Creature entity, NCreatureVisuals vis, Vector2 pos, int zIndex)
            {
                var nc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(nc, entity);
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(nc, vis);
                nc.Position = pos;
                nc.ZIndex = zIndex;
                nodes.Add(nc);
                room.AddChild(nc);
                return nc;
            }

            NCreature MountMonsterCreature(Creature entity, string visualsScenePath, Vector2 pos, int zIndex)
                => MountCreature(entity, GD.Load<PackedScene>(visualsScenePath).Instantiate<NCreatureVisuals>(), pos, zIndex);

            NCreature MountPlayerCreature(Player player, Vector2 pos, int zIndex)
            {
                NCreatureVisuals vis = ResourceLoader.Exists("res://scenes/creature_visuals/ironclad.tscn")
                    ? GD.Load<PackedScene>("res://scenes/creature_visuals/ironclad.tscn").Instantiate<NCreatureVisuals>()
                    : player.Character.CreateVisuals();
                return MountCreature(player.Creature, vis, pos, zIndex);
            }

            ActionRoom = null;
            Vector2 ironcladPos = new(470f, 792f);
            NCreature ironcladNc = MountPlayerCreature(fix.State.Players[0], ironcladPos, 10);
            NCreature crabFrontNc = MountMonsterCreature(fix.CrabFront.Creature, "res://scenes/creature_visuals/teapot_hermit_crab.tscn", crabFrontPos, 11);
            NCreature crabRearNc = MountMonsterCreature(fix.CrabRear.Creature, "res://scenes/creature_visuals/teapot_hermit_crab.tscn", crabRearPos, 10);
            NCreature seagullNc = MountMonsterCreature(fix.Seagull.Creature, "res://scenes/creature_visuals/soot_seagull.tscn", seagullPos, 12);

            for (int i = 0; i < 6; i++)
            {
                bg._Process(0.016);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            ActionRoom = room;
            refreshActors?.Invoke(bg, null);

            await StartTeapotSeagullCombatAsync(fix);

            NCreatureStateDisplay? GetDisplay(NCreature nc)
            {
                var disp = (NCreatureStateDisplay?)typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(nc);
                if (disp != null)
                {
                    disp.Visible = true;
                    disp.Modulate = Colors.White;
                    refreshValues?.Invoke(disp, null);
                }
                return disp;
            }

            NCreatureStateDisplay? ironcladDisp = GetDisplay(ironcladNc);
            NCreatureStateDisplay? frontDisp = GetDisplay(crabFrontNc);
            NCreatureStateDisplay? rearDisp = GetDisplay(crabRearNc);
            NCreatureStateDisplay? gullDisp = GetDisplay(seagullNc);

            void RefreshAllDisplays()
            {
                if (ironcladDisp != null) refreshValues?.Invoke(ironcladDisp, null);
                if (frontDisp != null) refreshValues?.Invoke(frontDisp, null);
                if (rearDisp != null) refreshValues?.Invoke(rearDisp, null);
                if (gullDisp != null) refreshValues?.Invoke(gullDisp, null);
            }

            (Node2D sprite, GodotObject animState, GodotObject skel) SetupManualSpine(NCreature nc)
            {
                Node2D sp = nc.Visuals.Body ?? nc.Visuals.GetNode<Node2D>("Visuals");
                sp.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                var aState = sp.Call("get_animation_state").AsGodotObject()!;
                var sk = sp.Call("get_skeleton").AsGodotObject()!;
                return (sp, aState, sk);
            }

            var ironcladRig = SetupManualSpine(ironcladNc);
            var frontRig = SetupManualSpine(crabFrontNc);
            var rearRig = SetupManualSpine(crabRearNc);
            var gullRig = SetupManualSpine(seagullNc);

            void PlayClip((Node2D sprite, GodotObject animState, GodotObject skel) rig, string clip, bool loop, string? chainLoop = null, bool resetPose = false, float mixDuration = 0.14f)
            {
                if (resetPose)
                {
                    rig.animState.Call("clear_tracks");
                    rig.skel.Call("set_to_setup_pose");
                }
                using Variant ev = rig.animState.Call("set_animation", clip, loop, 0);
                ev.AsGodotObject()?.Call("set_mix_duration", resetPose ? 0f : mixDuration);
                if (!loop && !string.IsNullOrEmpty(chainLoop))
                {
                    rig.animState.Call("add_animation", chainLoop, 0f, true, 0);
                }
            }

            // Prepare real live NCard (Bash / 痛击) to clamp directly onto seagull's %StolenCardPos (BeakCardBoneNode -> beak_card)!
            Marker2D? beakCardMarker = seagullNc.GetSpecialNode<Marker2D>("%StolenCardPos")
                ?? seagullNc.Visuals.GetNodeOrNull<Marker2D>("Visuals/BeakCardBoneNode/StolenCardPos");
            NCard? mountedBeakCard = null;
            var cardScene = GD.Load<PackedScene>("res://scenes/cards/card.tscn");
            CardModel previewSnatchedCard = fix.State.CreateCard<Bash>(fix.State.Players[0]);

            void MountPreviewBeakCard()
            {
                if (beakCardMarker == null || !GodotObject.IsInstanceValid(beakCardMarker))
                    return;
                if (mountedBeakCard != null && GodotObject.IsInstanceValid(mountedBeakCard))
                    return;
                if (beakCardMarker.GetChildCount() > 0)
                {
                    beakCardMarker.Visible = true;
                    return;
                }

                var nCard = cardScene.Instantiate<NCard>();
                nCard.Model = previewSnatchedCard;
                beakCardMarker.AddChild(nCard);
                nCard.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
                nCard.Position = Vector2.Zero;
                nCard.MouseFilter = Control.MouseFilterEnum.Ignore;
                beakCardMarker.Visible = true;
                mountedBeakCard = nCard;
            }

            void ClearPreviewBeakCard()
            {
                if (mountedBeakCard != null && GodotObject.IsInstanceValid(mountedBeakCard))
                {
                    mountedBeakCard.GetParent()?.RemoveChild(mountedBeakCard);
                    mountedBeakCard.QueueFree();
                }
                mountedBeakCard = null;
                if (beakCardMarker != null && GodotObject.IsInstanceValid(beakCardMarker))
                {
                    foreach (Node child in beakCardMarker.GetChildren().ToArray())
                    {
                        beakCardMarker.RemoveChild(child);
                        child.QueueFree();
                    }
                    beakCardMarker.Visible = false;
                }
            }

            // Capture Seagull's exact base flight transforms & cross-carriage target offset right in front of Ironclad!
            Vector2 gullBasePos = gullRig.sprite.Position;
            Vector2 gullBaseScale = gullRig.sprite.Scale;
            int gullBaseZ = gullRig.sprite.ZIndex;
            Vector2 cardBaseScale = beakCardMarker != null && GodotObject.IsInstanceValid(beakCardMarker)
                ? beakCardMarker.Scale
                : new Vector2(0.88f, 0.88f);
            float cardBaseRot = beakCardMarker != null && GodotObject.IsInstanceValid(beakCardMarker)
                ? beakCardMarker.Rotation
                : -0.1f;
            Vector2 flightTargetOffset = SeagullSnatchFlightChoreography.ComputeTargetLocalOffset(seagullNc, ironcladNc);

            // Warm up all 4 actors (Ironclad + 2 Teapot Crabs + Soot Seagull) on idle_loop so actor lighting & shadows settle cleanly
            PlayClip(ironcladRig, "idle_loop", loop: true, resetPose: true);
            PlayClip(frontRig, "idle_loop", loop: true, resetPose: true);
            PlayClip(rearRig, "idle_loop", loop: true, resetPose: true);
            PlayClip(gullRig, "idle_loop", loop: true, resetPose: true);
            ironcladRig.sprite.Call("update_skeleton", 0.0001f);
            frontRig.sprite.Call("update_skeleton", 0.0001f);
            rearRig.sprite.Call("update_skeleton", 0.17f);
            gullRig.sprite.Call("update_skeleton", 0.0001f);
            for (int i = 0; i < 6; i++)
            {
                bg._Process(0.016);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            refreshActors?.Invoke(bg, null);
            bg._Process(0.016);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            const float fps = 20f;
            const float dt = 1f / fps;
            int globalFrame = 0;
            var manifest = new List<object>();
            var fullRect = new Rect2I(0, 0, 1920, 1080);

            async Task StepSegment(
                string segId,
                string label,
                float dur,
                Func<float, Task>? onTime = null,
                Action<float, Image>? onAfterDraw = null)
            {
                int steps = Math.Max(1, (int)Math.Round(dur * fps));
                for (int s = 0; s < steps; s++)
                {
                    float t = s * dt;
                    if (onTime != null) await onTime(t);
                    float stepDt = s == 0 ? 0.0001f : dt;
                    ironcladRig.sprite.Call("update_skeleton", stepDt);
                    frontRig.sprite.Call("update_skeleton", stepDt);
                    rearRig.sprite.Call("update_skeleton", stepDt);
                    gullRig.sprite.Call("update_skeleton", stepDt);
                    bg._Process(dt);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using var full = viewport.GetTexture().GetImage();
                    onAfterDraw?.Invoke(t, full);
                    using var scaled = full.GetRegion(fullRect);
                    scaled.Resize(960, 540, Image.Interpolation.Lanczos);
                    string fname = $"frame_{globalFrame:D4}.png";
                    scaled.SavePng(Path.Combine(output, fname));
                    manifest.Add(new { frame = globalFrame, file = fname, segment = segId, label, t = Math.Round(t, 3) });
                    globalFrame++;
                }
            }

            // Phase 1 (0.00–2.40s, 48 frames): Idle & crab_front power_up (Attack+Defend + Barricade fortify slam!) -> boiling_idle_loop + full_idle.png!
            bool triggeredBrew = false;
            bool gainedBrewBlock = false;
            bool savedIdle = false;
            await StepSegment("phase1_idle_brew", "阶段 1 · 待机与沸壳压境（crab_front power_up 攻防叠甲 + 双蟹壁垒与沸水茶壳 -> boiling_idle_loop）", 2.40f,
                onTime: async t =>
                {
                    if (!triggeredBrew && t >= 0.45f)
                    {
                        triggeredBrew = true;
                        PlayClip(frontRig, "power_up", loop: false, chainLoop: "boiling_idle_loop");
                    }
                    if (!gainedBrewBlock && t >= 0.87f)
                    {
                        gainedBrewBlock = true;
                        await CreatureCmd.GainBlock(fix.CrabFront.Creature, fix.CrabFront.BrewSelfBlock, ValueProp.Move, null);
                        await CreatureCmd.GainBlock(fix.CrabRear.Creature, fix.CrabFront.BrewAllyBlock + fix.CrabRear.ClawPinchBlock, ValueProp.Move, null);
                        await CreatureCmd.GainBlock(fix.Seagull.Creature, fix.CrabFront.BrewAllyBlock, ValueProp.Move, null);
                        PlayClip(rearRig, "boiling_idle_loop", loop: true);
                        RefreshAllDisplays();
                    }
                },
                onAfterDraw: (t, full) =>
                {
                    if (!savedIdle && t >= 1.85f)
                    {
                        savedIdle = true;
                        full.SavePng(Path.Combine(output, "full_idle.png"));
                    }
                });

            // Phase 2 (2.40–5.20s, 56 frames): THE STAR SHOWCASE — Soot Seagull FULL cross-carriage flight via SeagullSnatchFlightChoreography!
            const float flightStart = 0.10f;
            bool startedSwoop = false;
            bool startedSnatch = false;
            bool mountedCard = false;
            bool startedFlyBack = false;
            bool landedAtPerch = false;
            bool savedSwoopChomp = false;
            bool savedFlyBack = false;
            bool savedSnatch = false;
            await StepSegment("phase2_seagull_flight", "阶段 2 · 煤烟海鸥跨厢俯冲叼牌（swoop_dive 飞越双蟹 -> 铁甲战士面前 snatch 叼走痛击 -> 180° 折返 fly_back -> holding_idle_loop）", 2.80f,
                onTime: async t =>
                {
                    if (t < flightStart)
                        return;

                    float tFlight = t - flightStart;
                    if (!startedSwoop)
                    {
                        startedSwoop = true;
                        PlayClip(gullRig, "swoop_dive", loop: false, chainLoop: "holding_idle_loop", mixDuration: 0.08f);
                    }
                    if (!startedSnatch && tFlight >= SeagullSnatchFlightChoreography.SwoopDuration)
                    {
                        startedSnatch = true;
                        PlayClip(gullRig, "snatch", loop: false, chainLoop: "holding_idle_loop", mixDuration: 0.06f);
                    }
                    if (!mountedCard && tFlight >= SeagullSnatchFlightChoreography.ChompGlobalTime)
                    {
                        mountedCard = true;
                        await CardPileCmd.Add(previewSnatchedCard, PileType.Hand, skipVisuals: true);
                        ThingsBeakSnatchPower? beak = fix.Seagull.Creature.GetPower<ThingsBeakSnatchPower>();
                        if (beak != null)
                        {
                            await beak.SnatchFromPlayerHandAsync(fix.State.Players[0], playFlightAnim: false);
                        }
                        MountPreviewBeakCard();
                        RefreshAllDisplays();
                    }
                    if (!startedFlyBack && tFlight >= SeagullSnatchFlightChoreography.SnatchEndTime)
                    {
                        startedFlyBack = true;
                        PlayClip(gullRig, "fly_back", loop: false, chainLoop: "holding_idle_loop", mixDuration: 0.06f);
                    }

                    if (tFlight < SeagullSnatchFlightChoreography.TotalDuration)
                    {
                        var sample = SeagullSnatchFlightChoreography.Evaluate(tFlight, flightTargetOffset);
                        SeagullSnatchFlightChoreography.ApplyFlightSample(
                            gullRig.sprite,
                            beakCardMarker,
                            gullBasePos,
                            gullBaseScale,
                            gullBaseZ,
                            cardBaseScale,
                            cardBaseRot,
                            sample);
                    }
                    else if (!landedAtPerch)
                    {
                        landedAtPerch = true;
                        var endSample = SeagullSnatchFlightChoreography.Evaluate(SeagullSnatchFlightChoreography.TotalDuration, flightTargetOffset);
                        SeagullSnatchFlightChoreography.ApplyFlightSample(
                            gullRig.sprite,
                            beakCardMarker,
                            gullBasePos,
                            gullBaseScale,
                            gullBaseZ,
                            cardBaseScale,
                            cardBaseRot,
                            endSample);
                        gullRig.sprite.Position = gullBasePos;
                        gullRig.sprite.Scale = gullBaseScale;
                        gullRig.sprite.ZIndex = gullBaseZ;
                    }
                },
                onAfterDraw: (t, full) =>
                {
                    float tFlight = t - flightStart;
                    if (!savedSwoopChomp && tFlight >= 0.64f)
                    {
                        savedSwoopChomp = true;
                        full.SavePng(Path.Combine(output, "full_swoop_chomp.png"));
                    }
                    if (!savedFlyBack && tFlight >= 1.14f)
                    {
                        savedFlyBack = true;
                        full.SavePng(Path.Combine(output, "full_flyback.png"));
                    }
                    if (!savedSnatch && t >= 2.20f)
                    {
                        savedSnatch = true;
                        full.SavePng(Path.Combine(output, "full_snatch.png"));
                    }
                });

            // Phase 3 (5.20–8.00s, 56 frames): Trio Attack+Defend assault (crab_front multi_attack Scalding Pour + crab_rear attack Claw Pinch + seagull cast Soot Gale) + full_action.png!
            bool rearAttacked = false;
            bool gullCast = false;
            bool savedAction = false;
            PlayClip(frontRig, "multi_attack", loop: false, chainLoop: "boiling_idle_loop");
            await StepSegment("phase3_trio_assault", "阶段 3 · 三怪攻防齐袭（滚茶护壳 multi_attack + 沸壳夹击 attack + 煤烟疾风 cast）", 2.80f,
                onTime: t =>
                {
                    if (!rearAttacked && t >= 0.30f)
                    {
                        rearAttacked = true;
                        PlayClip(rearRig, "attack", loop: false, chainLoop: "boiling_idle_loop");
                    }
                    if (!gullCast && t >= 0.45f)
                    {
                        gullCast = true;
                        PlayClip(gullRig, "cast", loop: false, chainLoop: "holding_idle_loop");
                    }
                    return Task.CompletedTask;
                },
                onAfterDraw: (t, full) =>
                {
                    if (!savedAction && t >= 0.85f)
                    {
                        savedAction = true;
                        full.SavePng(Path.Combine(output, "full_action.png"));
                    }
                });

            // Phase 4 (8.00–11.00s, 60 frames): Seagull hurt -> drop (spitting out 痛击 card!) -> die collapse + crab_front die (bouncing brass lid)!
            bool droppedCard = false;
            bool died = false;
            PlayClip(gullRig, "hurt", loop: false, chainLoop: "holding_idle_loop");
            await StepSegment("phase4_drop_and_die", "阶段 4 · 连击吐牌与倒地（hurt -> drop 吐出痛击 -> die 崩解 + 蟹壳顶盖弹飞）", 3.00f,
                onTime: async t =>
                {
                    if (!droppedCard && t >= 0.55f)
                    {
                        droppedCard = true;
                        ClearPreviewBeakCard();
                        ThingsBeakSnatchPower? beak = fix.Seagull.Creature.GetPower<ThingsBeakSnatchPower>();
                        if (beak != null)
                        {
                            await beak.ReleaseHeldCardsAsync(playDropAnim: false);
                        }
                        PlayClip(gullRig, "drop", loop: false, chainLoop: "idle_loop");
                        RefreshAllDisplays();
                    }
                    if (!died && t >= 1.55f)
                    {
                        died = true;
                        PlayClip(gullRig, "die", loop: false, chainLoop: null);
                        PlayClip(frontRig, "die", loop: false, chainLoop: null);
                    }
                });

            ClearPreviewBeakCard();
            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ThingsTeapotCrabSeagull preview render: PASS ({globalFrame} frames -> {output})");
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
}
