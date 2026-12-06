// Native headless duo gameplay regression + live lit-actor Godot 4.5.1 Intact Coastal Train preview renderer
// for ThingsTicketInspector + ThingsTicketSeller + ThingsScrapTicket + ThingsFareInspectionPower (列车检票员与售票员).
using System.Reflection;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Cards;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static string TicketInspectorOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--ticket-inspector-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/ticket-inspector-actions", subdir);
    }

    private static bool TicketInspectorCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not (ThingsTicketInspector or ThingsTicketSeller)) return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static (CombatState state, ThingsTicketInspector inspector, ThingsTicketSeller seller) TicketInspectorScenario(
        int playerCount,
        int initialGold = 260,
        int ascension = 0,
        string seed = "ticket-inspector-duo-probe")
    {
        var players = Enumerable.Range(1, playerCount)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);

        var encounter = (ThingsTicketInspectorEncounter)ModelDb.Encounter<ThingsTicketInspectorEncounter>().ToMutable();
        var room = new CombatRoom(encounter, run);
        run.PushRoom(room);
        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(1000);
            player.Creature.SetCurrentHpInternal(1000);
            player.Gold = initialGold;
        }

        var inspector = (ThingsTicketInspector)ModelDb.Monster<ThingsTicketInspector>().ToMutable();
        var inspectorCreature = room.CombatState.CreateCreature(inspector, CombatSide.Enemy, ThingsTicketInspectorEncounter.InspectorSlot);
        room.CombatState.AddCreature(inspectorCreature);

        var seller = (ThingsTicketSeller)ModelDb.Monster<ThingsTicketSeller>().ToMutable();
        var sellerCreature = room.CombatState.CreateCreature(seller, CombatSide.Enemy, ThingsTicketInspectorEncounter.SellerSlot);
        room.CombatState.AddCreature(sellerCreature);

        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, inspector, seller);
    }

    private static async Task StartTicketDuoCombatAsync(CombatState state, ThingsTicketInspector inspector, ThingsTicketSeller seller)
    {
        foreach (MonsterModel m in new MonsterModel[] { inspector, seller })
        {
            await m.BeforeCombatStart();
            await m.AfterAddedToRoom();
            m.SetUpForCombat();
            m.Creature.OnSideSwitch();
            m.RollMove(state.PlayerCreatures);
        }
    }

    private static async Task ExecuteTicketDuoTurnAsync(CombatState state, ThingsTicketInspector inspector, ThingsTicketSeller seller)
    {
        foreach (MonsterModel m in new MonsterModel[] { inspector, seller })
        {
            if (m.Creature.IsAlive && state.ContainsCreature(m.Creature))
            {
                await m.Creature.TakeTurn();
            }
        }

        foreach (MonsterModel m in new MonsterModel[] { inspector, seller })
        {
            if (m.Creature.IsAlive && state.ContainsCreature(m.Creature))
            {
                m.RollMove(state.PlayerCreatures);
            }
        }
    }

    private async Task VerifyTicketInspectorActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = TicketInspectorOutput(root, "actions");
        Directory.CreateDirectory(output);

        var checks = new List<string>();
        void Assert(bool cond, string msg)
        {
            if (!cond) throw new InvalidOperationException("ASSERT FAILED: " + msg);
            checks.Add("OK: " + msg);
        }

        // 0. Static contracts: Duo Encounter, Both Monsters, Card, Power, Scenes, Icons, Portraits
        var canonicalEnc = ModelDb.Encounter<ThingsTicketInspectorEncounter>();
        var canonicalInspector = ModelDb.Monster<ThingsTicketInspector>();
        var canonicalSeller = ModelDb.Monster<ThingsTicketSeller>();
        var canonicalCard = ModelDb.Card<ThingsScrapTicket>();
        var canonicalPwr = ModelDb.Power<ThingsFareInspectionPower>();

        Assert(canonicalEnc.RoomType == RoomType.Monster && !canonicalEnc.IsWeak, "Encounter is Act 3 Normal/Strong Monster room");
        Assert(canonicalEnc.HasScene && canonicalEnc.Slots.SequenceEqual([ThingsTicketInspectorEncounter.InspectorSlot, ThingsTicketInspectorEncounter.SellerSlot]),
            "Encounter scene + duo slots (inspector, seller)");
        Assert(canonicalEnc.AllPossibleMonsters.Contains(canonicalInspector) && canonicalEnc.AllPossibleMonsters.Contains(canonicalSeller),
            "Encounter AllPossibleMonsters contains Inspector and Seller");
        Assert(ResourceLoader.Exists("res://scenes/encounters/things_ticket_inspector_encounter.tscn"), "Encounter .tscn exists");
        Assert(ResourceLoader.Exists("res://scenes/creature_visuals/ticket_inspector.tscn"), "Inspector visuals .tscn exists");
        Assert(ResourceLoader.Exists("res://scenes/creature_visuals/ticket_seller.tscn"), "Seller visuals .tscn exists");
        Assert(ResourceLoader.Exists("res://scenes/backgrounds/things_ticket_inspector_encounter/things_ticket_inspector_encounter_background.tscn"), "Custom intact train background .tscn exists");
        Assert(ResourceLoader.Exists("res://scenes/backgrounds/things_ticket_inspector_encounter/layers/things_ticket_inspector_encounter_bg_00_a.tscn"), "Custom train bg_00_a layer exists");
        Assert(ResourceLoader.Exists("res://scenes/backgrounds/things_ticket_inspector_encounter/layers/things_ticket_inspector_encounter_fg_a.tscn"), "Custom train fg_a layer exists");
        Assert(ResourceLoader.Exists(canonicalCard.PortraitPath), $"Scrap Ticket portrait exists ({canonicalCard.PortraitPath})");
        Assert(ResourceLoader.Exists(canonicalPwr.ResolvedBigIconPath), $"Fare Inspection big icon exists ({canonicalPwr.ResolvedBigIconPath})");
        Assert(ResourceLoader.Exists("res://images/atlases/power_atlas.sprites/things_fare_inspection_power.tres"), "Fare Inspection atlas .tres exists");
        Assert(canonicalCard.Pool is TokenCardPool, "ThingsScrapTicket uses TokenCardPool");
        Assert(canonicalCard.EnergyCost.Canonical == 1 && canonicalCard.HasTurnEndInHandEffect, "ThingsScrapTicket is 1-cost with TurnEndInHand effect");
        Assert(canonicalCard.CanonicalKeywords.Contains(CardKeyword.Exhaust), "ThingsScrapTicket has Exhaust keyword");
        Assert(canonicalInspector.MinInitialHp == 142 && canonicalInspector.MaxInitialHp == 150
            && canonicalInspector.CheckBlockAmount == 8 && canonicalInspector.FareEvasionDamage == 13
            && canonicalInspector.PunchClipDamage == 7 && canonicalInspector.ConductorFiningDamage == 11
            && canonicalInspector.ConductorFiningBlock == 9 && canonicalInspector.ConductorFiningStrength == 1
            && canonicalInspector.EmergencyBrakeDamage == 16,
            "Inspector A0 baseline HP/damage/block/buff values (142..150 HP, 13 / 7x2 / 11 / 16 dmg)");
        Assert(canonicalSeller.MinInitialHp == 76 && canonicalSeller.MaxInitialHp == 84
            && canonicalSeller.PeacefulBlockAmount == 6 && canonicalSeller.PrintAttackDamage == 7
            && canonicalSeller.SurchargeStrengthAmount == 1 && canonicalSeller.SurchargeAllyBlock == 8
            && canonicalSeller.AlarmBellBlock == 8 && canonicalSeller.AlarmBellVulnerable == 1,
            "Seller A0 baseline HP/damage/block/buff values (76..84 HP, 7 dmg, +1 Str)");

        // 1. Path A: Peaceful Duo Turns 1 & 2 (player never attacks either automaton) -> deducts exact 150G ONCE & BOTH escape!
        {
            var (state, inspector, seller) = TicketInspectorScenario(playerCount: 1, initialGold: 260, ascension: 0, seed: "ti-duo-peaceful");
            var player = state.Players[0];
            try
            {
                await StartTicketDuoCombatAsync(state, inspector, seller);

                Assert(!inspector.IsProvoked && !seller.IsProvoked, "Path A: both start peaceful");
                Assert(inspector.Creature.GetPowerAmount<ThingsFareInspectionPower>() == 2
                    && seller.Creature.GetPowerAmount<ThingsFareInspectionPower>() == 2,
                    "Path A: both start with 2 Fare Inspection stacks");
                Assert(inspector.NextMove?.Id == ThingsTicketInspector.TicketCheckMoveId
                    && seller.NextMove?.Id == ThingsTicketSeller.PrepareReceiptMoveId,
                    "Path A: Turn 1 intents are TICKET_CHECK_MOVE & PREPARE_RECEIPT_MOVE");

                // Turn 1 peaceful
                await ExecuteTicketDuoTurnAsync(state, inspector, seller);
                Assert(player.Creature.CurrentHp == 1000 && player.Gold == 260, "Path A: Turn 1 deals 0 damage and deducts 0 Gold");
                Assert(inspector.Creature.Block == inspector.CheckBlockAmount + seller.PeacefulBlockAmount,
                    $"Path A: Turn 1 Inspector gained combined Block ({inspector.Creature.Block})");
                Assert(seller.Creature.Block == seller.PeacefulBlockAmount,
                    $"Path A: Turn 1 Seller gained {seller.PeacefulBlockAmount} Block");
                Assert(inspector.Creature.GetPowerAmount<ThingsFareInspectionPower>() == 1
                    && seller.Creature.GetPowerAmount<ThingsFareInspectionPower>() == 1,
                    "Path A: Both Fare Inspection stacks decremented 2 -> 1");
                Assert(inspector.NextMove?.Id == ThingsTicketInspector.CollectFareMoveId
                    && seller.NextMove?.Id == ThingsTicketSeller.IssueReceiptEscapeMoveId,
                    "Path A: Turn 2 intents are COLLECT_FARE_MOVE & ISSUE_RECEIPT_ESCAPE_MOVE");
                Assert(inspector.NextMove!.Intents.Any(i => i is EscapeIntent)
                    && seller.NextMove!.Intents.Any(i => i is EscapeIntent),
                    "Path A: Both show EscapeIntent on Turn 2");

                // Turn 2 peaceful -> Inspector deducts 150G ONCE & escapes; Seller bows & escapes WITHOUT double-charging!
                await ExecuteTicketDuoTurnAsync(state, inspector, seller);
                Assert(inspector.FareCollected, "Path A: Inspector marked FareCollected=true");
                Assert(player.Gold == 110, $"Path A: Turn 2 deducted exact 150 Gold ONCE (260 -> {player.Gold}, never double-charged!)");
                Assert(!state.ContainsCreature(inspector.Creature) && !state.ContainsCreature(seller.Creature),
                    "Path A: Both automatons removed from live CombatState");
                Assert(state.EscapedCreatures.Contains(inspector.Creature) && state.EscapedCreatures.Contains(seller.Creature),
                    "Path A: Both recorded in EscapedCreatures");
                Assert(!state.Enemies.Any(e => e.IsAlive && e.IsPrimaryEnemy), "Path A: Zero living primary enemies -> combat ends immediately");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // 2. Path A2: Low-Gold Clamping (80 -> 0) + Seller-Solo Fallback Deduction when Inspector died before Turn 2
        {
            var (state, inspector, seller) = TicketInspectorScenario(playerCount: 1, initialGold: 80, ascension: 0, seed: "ti-duo-lowgold");
            var player = state.Players[0];
            try
            {
                await StartTicketDuoCombatAsync(state, inspector, seller);
                await ExecuteTicketDuoTurnAsync(state, inspector, seller);
                await ExecuteTicketDuoTurnAsync(state, inspector, seller);
                Assert(player.Gold == 0, $"Path A2: Low Gold clamped cleanly (80 -> {player.Gold})");
                Assert(!state.ContainsCreature(inspector.Creature) && !state.ContainsCreature(seller.Creature), "Path A2: Both escaped even with < 150 Gold");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }

            var (state2, inspector2, seller2) = TicketInspectorScenario(playerCount: 1, initialGold: 220, ascension: 0, seed: "ti-seller-fallback");
            var player2 = state2.Players[0];
            try
            {
                await StartTicketDuoCombatAsync(state2, inspector2, seller2);
                await ExecuteTicketDuoTurnAsync(state2, inspector2, seller2);
                // Simulate non-attack HP loss killing Inspector before Turn 2 (e.g. Poison/Thorns) -> Seller safely collects 150G once!
                await CreatureCmd.Kill(inspector2.Creature);
                await ExecuteTicketDuoTurnAsync(state2, inspector2, seller2);
                Assert(player2.Gold == 70, $"Path A2b: Seller fallback deducted exact 150G when Inspector died pre-Turn2 (220 -> {player2.Gold})");
                Assert(!state2.ContainsCreature(seller2.Creature), "Path A2b: Seller escaped cleanly after fallback deduction");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // 3. Path B: Attack Inspector on Turn 1 -> Immediate DUO Provocation + Scrap Tickets + Full Duo Hostile Cycle!
        {
            var (state, inspector, seller) = TicketInspectorScenario(playerCount: 1, initialGold: 200, ascension: 0, seed: "ti-duo-provoke-t1");
            var player = state.Players[0];
            try
            {
                await StartTicketDuoCombatAsync(state, inspector, seller);

                CardModel strike = player.Deck.Cards.First(c => c.Type == CardType.Attack);
                await DamageCmd.Attack(8m).FromCard(strike, null).Targeting(inspector.Creature).Execute(new BlockingPlayerChoiceContext());

                Assert(inspector.IsProvoked && seller.IsProvoked, "Path B: Attacking Inspector immediately provokes BOTH automatons");
                Assert(!inspector.Creature.HasPower<ThingsFareInspectionPower>() && !seller.Creature.HasPower<ThingsFareInspectionPower>(),
                    "Path B: Fare Inspection removed from BOTH automatons");
                Assert(inspector.NextMove?.Id == ThingsTicketInspector.FareEvasionMoveId
                    && seller.NextMove?.Id == ThingsTicketSeller.StampSurchargeMoveId,
                    "Path B: Intents snapped immediately to FARE_EVASION_MOVE & STAMP_SURCHARGE_MOVE");

                // Enemy Turn 1: Inspector deals 13 + 2 Scrap Tickets to Hand; Seller buffs BOTH (+1 Str) + 8 Block to Inspector!
                await ExecuteTicketDuoTurnAsync(state, inspector, seller);
                Assert(player.Creature.CurrentHp == 1000 - inspector.FareEvasionDamage,
                    $"Path B: FARE_EVASION dealt {inspector.FareEvasionDamage} damage (HP={player.Creature.CurrentHp})");
                var handTickets = PileType.Hand.GetPile(player).Cards.OfType<ThingsScrapTicket>().ToList();
                Assert(handTickets.Count == 2, $"Path B: Added exact 2 ThingsScrapTicket cards to Hand (got {handTickets.Count})");
                Assert(inspector.Creature.GetPowerAmount<StrengthPower>() == seller.SurchargeStrengthAmount
                    && seller.Creature.GetPowerAmount<StrengthPower>() == seller.SurchargeStrengthAmount,
                    $"Path B: Seller STAMP_SURCHARGE granted +{seller.SurchargeStrengthAmount} Strength to BOTH automatons");
                Assert(inspector.Creature.Block == seller.SurchargeAllyBlock,
                    $"Path B: Seller STAMP_SURCHARGE granted {seller.SurchargeAllyBlock} Block to Inspector");

                // Path D: Play/Exhaust 1 Scrap Ticket (0G), leave 1 in Hand at Turn End (-20G)!
                var playedTicket = handTickets[0];
                await CardCmd.Exhaust(new BlockingPlayerChoiceContext(), playedTicket);
                Assert(PileType.Exhaust.GetPile(player).Cards.Contains(playedTicket) && player.Gold == 200, "Path D: Exhausted Scrap Ticket costs 0 Gold");
                foreach (var remaining in PileType.Hand.GetPile(player).Cards.OfType<ThingsScrapTicket>().ToList())
                {
                    await remaining.OnTurnEndInHandWrapper(new BlockingPlayerChoiceContext());
                }
                Assert(player.Gold == 180, $"Path D: 1 unplayed Scrap Ticket deducted 20 Gold (200 -> {player.Gold})");

                // Path E: Enemy Turn 2 -> Inspector PUNCH_CLIP ((7+1)x2 = 16 + 1 Frail), Seller PRINT_SCRAP_TICKETS (7+1 = 8 + 2 Scrap Tickets to Discard)
                Assert(inspector.NextMove?.Id == ThingsTicketInspector.PunchClipMoveId
                    && seller.NextMove?.Id == ThingsTicketSeller.PrintScrapTicketsMoveId,
                    "Path E: Turn 2 hostile moves are PUNCH_CLIP & PRINT_SCRAP_TICKETS");
                int hpBeforeT2 = player.Creature.CurrentHp;
                await ExecuteTicketDuoTurnAsync(state, inspector, seller);
                int expectedT2 = (inspector.PunchClipDamage + 1) * ThingsTicketInspector.PunchClipHits + (seller.PrintAttackDamage + 1);
                Assert(hpBeforeT2 - player.Creature.CurrentHp == expectedT2,
                    $"Path E: Duo T2 dealt {expectedT2} dmg (got {hpBeforeT2 - player.Creature.CurrentHp})");
                Assert(player.Creature.GetPowerAmount<FrailPower>() == ThingsTicketInspector.PunchClipFrailStacks, "Path E: PUNCH_CLIP applied 1 Frail");
                Assert(PileType.Discard.GetPile(player).Cards.OfType<ThingsScrapTicket>().Count() == ThingsTicketSeller.PrintedScrapTickets,
                    "Path E: Seller PRINT_SCRAP_TICKETS added 2 Scrap Tickets to Discard");

                // Enemy Turn 3 -> Inspector CONDUCTOR_FINING (11+1 = 12 + Block +1 Str + 2 Scrap Tickets), Seller RING_ALARM_BELL (Block both + 1 Vulnerable!)
                Assert(inspector.NextMove?.Id == ThingsTicketInspector.ConductorFiningMoveId
                    && seller.NextMove?.Id == ThingsTicketSeller.RingAlarmBellMoveId,
                    "Path E: Turn 3 hostile moves are CONDUCTOR_FINING & RING_ALARM_BELL");
                int hpBeforeT3 = player.Creature.CurrentHp;
                await ExecuteTicketDuoTurnAsync(state, inspector, seller);
                Assert(hpBeforeT3 - player.Creature.CurrentHp == inspector.ConductorFiningDamage + 1,
                    $"Path E: CONDUCTOR_FINING dealt {inspector.ConductorFiningDamage + 1} dmg");
                Assert(inspector.Creature.GetPowerAmount<StrengthPower>() == 2, "Path E: Inspector Strength reached 2");
                Assert(player.Creature.GetPowerAmount<VulnerablePower>() == seller.AlarmBellVulnerable,
                    "Path E: Seller RING_ALARM_BELL applied Vulnerable");
                Assert(seller.Creature.Block >= seller.AlarmBellBlock, "Path E: Seller RING_ALARM_BELL granted team Block");
                Assert(PileType.Discard.GetPile(player).Cards.OfType<ThingsScrapTicket>().Count() == 4,
                    "Path E: Discard now holds 4 total Scrap Tickets (2 Seller + 2 Inspector)");

                // Enemy Turn 4 -> Inspector EMERGENCY_BRAKE_SLAM ((16+2)*1.5 Vuln = 27 dmg!), Seller wraps back to STAMP_SURCHARGE!
                Assert(inspector.NextMove?.Id == ThingsTicketInspector.EmergencyBrakeSlamMoveId
                    && seller.NextMove?.Id == ThingsTicketSeller.StampSurchargeMoveId,
                    "Path E: Turn 4 hostile moves are EMERGENCY_BRAKE_SLAM & STAMP_SURCHARGE (wrapped cleanly)");
                int hpBeforeT4 = player.Creature.CurrentHp;
                await ExecuteTicketDuoTurnAsync(state, inspector, seller);
                Assert(hpBeforeT4 - player.Creature.CurrentHp == 27,
                    $"Path E: Vulnerable EMERGENCY_BRAKE_SLAM dealt 27 dmg (got {hpBeforeT4 - player.Creature.CurrentHp})");
                Assert(inspector.NextMove?.Id == ThingsTicketInspector.PunchClipMoveId
                    && seller.NextMove?.Id == ThingsTicketSeller.PrintScrapTicketsMoveId,
                    "Path E: Both cycles wrapped cleanly");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // 4. Path C: Attack SELLER on Turn 2 (100% absorbed by Seller's 6 Block!) -> STILL interrupts BOTH EscapeIntents!
        {
            var (state, inspector, seller) = TicketInspectorScenario(playerCount: 1, initialGold: 250, ascension: 0, seed: "ti-duo-provoke-seller-t2");
            var player = state.Players[0];
            try
            {
                await StartTicketDuoCombatAsync(state, inspector, seller);
                await ExecuteTicketDuoTurnAsync(state, inspector, seller);
                Assert(inspector.NextMove?.Id == ThingsTicketInspector.CollectFareMoveId
                    && seller.NextMove?.Id == ThingsTicketSeller.IssueReceiptEscapeMoveId,
                    "Path C: Turn 2 starts on dual Escape intents");

                int sellerHpBefore = seller.Creature.CurrentHp;
                CardModel strike2 = player.Deck.Cards.First(c => c.Type == CardType.Attack);
                await DamageCmd.Attack(6m).FromCard(strike2, null).Targeting(seller.Creature).Execute(new BlockingPlayerChoiceContext());
                Assert(seller.Creature.CurrentHp == sellerHpBefore, "Path C: 6-dmg Attack fully absorbed by Seller's Turn 1 Block");
                Assert(inspector.IsProvoked && seller.IsProvoked, "Path C: Fully blocked Attack on Seller STILL provokes BOTH automatons!");
                Assert(inspector.NextMove?.Id == ThingsTicketInspector.FareEvasionMoveId
                    && seller.NextMove?.Id == ThingsTicketSeller.StampSurchargeMoveId,
                    "Path C: Interrupted BOTH Escape moves immediately");

                await ExecuteTicketDuoTurnAsync(state, inspector, seller);
                Assert(player.Gold == 250, "Path C: Zero fare Gold deducted after Turn 2 provocation");
                Assert(state.ContainsCreature(inspector.Creature) && state.ContainsCreature(seller.Creature), "Path C: Both remained in combat");
                Assert(PileType.Hand.GetPile(player).Cards.OfType<ThingsScrapTicket>().Count() == 2, "Path C: Inspector stuffed 2 Scrap Tickets into Hand");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // 5. Path C2: One-Shot Kill Seller on Turn 1 -> Surviving Inspector is STILL immediately provoked!
        {
            var (state, inspector, seller) = TicketInspectorScenario(playerCount: 1, initialGold: 250, ascension: 0, seed: "ti-duo-oneshot-seller");
            var player = state.Players[0];
            try
            {
                await StartTicketDuoCombatAsync(state, inspector, seller);
                CardModel strike3 = player.Deck.Cards.First(c => c.Type == CardType.Attack);
                await DamageCmd.Attack(300m).FromCard(strike3, null).Targeting(seller.Creature).Execute(new BlockingPlayerChoiceContext());

                Assert(seller.Creature.IsDead, "Path C2: Seller killed in one Attack");
                Assert(inspector.IsProvoked, "Path C2: Surviving Inspector STILL provoked when Seller is one-shot!");
                Assert(!inspector.Creature.HasPower<ThingsFareInspectionPower>(), "Path C2: Inspector Fare Inspection removed");
                Assert(inspector.NextMove?.Id == ThingsTicketInspector.FareEvasionMoveId, "Path C2: Inspector immediately queued FARE_EVASION_MOVE");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // 6. Path F: A9+ Ascension Scaling + 4-Player Coop Peaceful Duo (each player pays exact 150G ONCE!)
        {
            var (state, inspector, seller) = TicketInspectorScenario(playerCount: 4, initialGold: 300, ascension: 9, seed: "ti-duo-a9-4p");
            try
            {
                await StartTicketDuoCombatAsync(state, inspector, seller);

                Assert(inspector.FareEvasionDamage == 15 && inspector.PunchClipDamage == 8
                    && inspector.ConductorFiningDamage == 13 && inspector.EmergencyBrakeDamage == 20,
                    "A9+ Inspector damage scaling: 15 / 8x2 / 13 / 20");
                Assert(inspector.MinInitialHp == 154 && inspector.MaxInitialHp == 162 && inspector.CheckBlockAmount == 11
                    && inspector.ConductorFiningBlock == 12 && inspector.ConductorFiningStrength == 2,
                    "A9+ Inspector HP, Block & Str scaling");
                Assert(seller.MinInitialHp == 84 && seller.MaxInitialHp == 92 && seller.PeacefulBlockAmount == 8
                    && seller.SurchargeStrengthAmount == 2 && seller.SurchargeAllyBlock == 11
                    && seller.PrintAttackDamage == 9 && seller.AlarmBellBlock == 10 && seller.AlarmBellVulnerable == 1,
                    "A9+ Seller HP/Block/Str/Dmg/Vuln scaling");

                await ExecuteTicketDuoTurnAsync(state, inspector, seller);
                await ExecuteTicketDuoTurnAsync(state, inspector, seller);
                Assert(state.Players.All(p => p.Gold == 150), "4P Coop Peaceful Duo Turn 2: all 4 players paid exact 150G ONCE");
                Assert(!state.ContainsCreature(inspector.Creature) && !state.ContainsCreature(seller.Creature),
                    "4P Coop Peaceful Duo Turn 2: both automatons escaped cleanly");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        File.WriteAllText(Path.Combine(output, "checks.json"),
            JsonSerializer.Serialize(checks, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"ThingsTicketInspector actions regression: PASS ({checks.Count} duo checks, peaceful=150Gx1+dualEscape, sellerFallback, T1/T2/oneShot duo provoke, -20G/unplayed, A9+4P OK)");
    }

    private async Task RenderTicketInspectorPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = TicketInspectorOutput(root, "preview");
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

        var (state, inspector, seller) = TicketInspectorScenario(playerCount: 1, initialGold: 260, ascension: 0, seed: "ti-duo-preview");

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

        // Mount REAL Intact Coastal Train background (`things_ticket_inspector_encounter_background.tscn` -> NJourneyTrainBackground)!
        var bgScene = GD.Load<PackedScene>("res://scenes/backgrounds/things_ticket_inspector_encounter/things_ticket_inspector_encounter_background.tscn");
        var bg00Scene = GD.Load<PackedScene>("res://scenes/backgrounds/things_ticket_inspector_encounter/layers/things_ticket_inspector_encounter_bg_00_a.tscn");
        var fgScene = GD.Load<PackedScene>("res://scenes/backgrounds/things_ticket_inspector_encounter/layers/things_ticket_inspector_encounter_fg_a.tscn");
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

        var encScene = GD.Load<PackedScene>("res://scenes/encounters/things_ticket_inspector_encounter.tscn").Instantiate<Control>();
        Vector2 inspectorPos = encScene.GetNode<Marker2D>(ThingsTicketInspectorEncounter.InspectorSlot).Position;
        Vector2 sellerPos = encScene.GetNode<Marker2D>(ThingsTicketInspectorEncounter.SellerSlot).Position;
        encScene.QueueFree();

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var harmony = new Harmony("ThingsTicketDuo.PreviewRender");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TicketInspectorCreatureNode)));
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

            NCreature SpawnNode(Creature entity, string scenePath, Vector2 pos, int zIndex)
            {
                var nc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(nc, entity);
                var vis = GD.Load<PackedScene>(scenePath).Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(nc, vis);
                nc.Position = pos;
                nc.ZIndex = zIndex;
                ActionRoom = null;
                nodes.Add(nc);
                room.AddChild(nc);
                return nc;
            }

            // Spawn BOTH automatons as real NCreature nodes so NJourneyTrainBackground binds real window sunlight + carpet shadows + HP bars!
            var sellerNc = SpawnNode(seller.Creature, "res://scenes/creature_visuals/ticket_seller.tscn", sellerPos, zIndex: 9);
            var inspectorNc = SpawnNode(inspector.Creature, "res://scenes/creature_visuals/ticket_inspector.tscn", inspectorPos, zIndex: 11);

            for (int i = 0; i < 6; i++)
            {
                bg._Process(0.016);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            ActionRoom = room;
            refreshActors?.Invoke(bg, null);

            await StartTicketDuoCombatAsync(state, inspector, seller);

            var inspectorDisplay = (NCreatureStateDisplay?)typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(inspectorNc);
            var sellerDisplay = (NCreatureStateDisplay?)typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(sellerNc);
            foreach (var d in new[] { inspectorDisplay, sellerDisplay })
            {
                if (d != null)
                {
                    d.Modulate = Colors.White;
                    refreshValues?.Invoke(d, null);
                }
            }

            var inspSprite = inspectorNc.Visuals.GetNode<Node2D>("Visuals");
            var sellSprite = sellerNc.Visuals.GetNode<Node2D>("Visuals");
            foreach (var sp in new[] { inspSprite, sellSprite })
                sp.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));

            var inspState = inspSprite.Call("get_animation_state").AsGodotObject()!;
            var inspSkel = inspSprite.Call("get_skeleton").AsGodotObject()!;
            var sellState = sellSprite.Call("get_animation_state").AsGodotObject()!;
            var sellSkel = sellSprite.Call("get_skeleton").AsGodotObject()!;

            void PlayClip(GodotObject animSt, GodotObject skel, string clip, bool loop, string? chainLoop = null, bool resetPose = false)
            {
                if (resetPose)
                {
                    animSt.Call("clear_tracks");
                    skel.Call("set_to_setup_pose");
                }
                using Variant ev = animSt.Call("set_animation", clip, loop, 0);
                var tr = ev.AsGodotObject()!;
                tr.Call("set_mix_duration", resetPose ? 0f : 0.16f);
                if (!loop && !string.IsNullOrEmpty(chainLoop))
                    animSt.Call("add_animation", chainLoop, 0f, true, 0);
            }

            PlayClip(inspState, inspSkel, "idle_loop", loop: true, resetPose: true);
            PlayClip(sellState, sellSkel, "idle_loop", loop: true, resetPose: true);
            inspSprite.Call("update_skeleton", 0.0001f);
            sellSprite.Call("update_skeleton", 0.45f); // Offset Seller's breathing phase naturally from Inspector!
            for (int i = 0; i < 6; i++)
            {
                bg._Process(0.016);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            refreshActors?.Invoke(bg, null);
            bg._Process(0.016);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            // Capture Full 1920x1080 Wide Framing Shot (Calm Lit Duo on Sunlit Intact Coastal Train!)
            RenderingServer.ForceDraw(false);
            using (var fullCalm = viewport.GetTexture().GetImage())
                fullCalm.SavePng(Path.Combine(output, "full_calm_train.png"));

            const float fps = 20f;
            const float dt = 1f / fps;
            int globalFrame = 0;
            var manifest = new List<object>();
            var cropRect = new Rect2I(520, 120, 1380, 776);

            async Task StepSegment(string segId, string label, float dur, Func<float, Task>? onTime = null)
            {
                int steps = Math.Max(1, (int)Math.Ceiling(dur * fps));
                for (int s = 0; s <= steps; s++)
                {
                    float t = Math.Min(s * dt, dur);
                    if (onTime != null) await onTime(t);
                    float stepDt = s == 0 ? 0.0001f : dt;
                    inspSprite.Call("update_skeleton", stepDt);
                    sellSprite.Call("update_skeleton", stepDt);
                    bg._Process(dt);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using var full = viewport.GetTexture().GetImage();
                    using var cropped = full.GetRegion(cropRect);
                    cropped.Resize(960, 540, Image.Interpolation.Lanczos);
                    string fname = $"frame_{globalFrame:D4}.png";
                    cropped.SavePng(Path.Combine(output, fname));
                    manifest.Add(new { frame = globalFrame, file = fname, segment = segId, label, t = Math.Round(t, 3) });
                    globalFrame++;
                }
            }

            // 1. Calm Inspection Idle on sunlit moving coastal train (2.40s to showcase clockwork head peer + pincer click + Seller reel tick!)
            await StepSegment("calm_idle", "列车检票员与售票员 · 完好沿海列车待机（发条检视微动作 + 零滑步平底贴地）", 2.40f);

            // 2. Turn 1: Inspector Amber Scan Beam + Seller Golden Hand-Bell Chime
            PlayClip(inspState, inspSkel, "scan", loop: false, chainLoop: "idle_loop");
            PlayClip(sellState, sellSkel, "scan", loop: false, chainLoop: "idle_loop");
            await StepSegment("turn1_scan", "第 1 回合 · 查验车票 + 备好票据（扫描光束 & 黄铜摇铃叠甲）", 1.40f);

            // 3. Duo Provoked! Both Pop Caps & Blaze CRIMSON!
            PlayClip(inspState, inspSkel, "alert", loop: false, chainLoop: "hostile_idle_loop");
            PlayClip(sellState, sellSkel, "alert", loop: false, chainLoop: "hostile_idle_loop");
            bool savedHostile = false;
            await StepSegment("alert_provoke", "玩家攻击任一方！双机械同时掀帽警报 -> 全身红灯敌对姿态！", 1.30f, async t =>
            {
                if (!savedHostile && t >= 0.72f)
                {
                    savedHostile = true;
                    using var fullH = viewport.GetTexture().GetImage();
                    fullH.SavePng(Path.Combine(output, "full_hostile_train.png"));
                }
                await Task.CompletedTask;
            });

            // 4. First Hostile Turn: Inspector FARE_EVASION (2x Real Scrap Tickets + Crescent Slash) + Seller STAMP_SURCHARGE (Red Alarm Bell Buff!)
            PlayClip(inspState, inspSkel, "cast", loop: false, chainLoop: "hostile_idle_loop");
            PlayClip(sellState, sellSkel, "power_up", loop: false, chainLoop: "hostile_idle_loop");
            bool savedCast = false;
            await StepSegment("fare_evasion_cast", "逃票惩戒 + 加盖罚戳 · 连发 3 张「杂票」& 售票员摇铃增力叠甲！", 1.30f, async t =>
            {
                if (!savedCast && t >= 0.62f)
                {
                    savedCast = true;
                    using var fullC = viewport.GetTexture().GetImage();
                    fullC.SavePng(Path.Combine(output, "full_tickets_cast.png"));
                }
                await Task.CompletedTask;
            });

            // 5. Turn 2 Hostile: Inspector Double Pincer Clip + Seller Spins Reel & Prints 2x Scrap Tickets!
            PlayClip(inspState, inspSkel, "multi_attack", loop: false, chainLoop: "hostile_idle_loop");
            PlayClip(sellState, sellSkel, "cast", loop: false, chainLoop: "hostile_idle_loop");
            await StepSegment("double_clip", "铁钳连剪 + 狂印杂票 · 二段变招咬钳 & 售票员滚轴狂印 2 张杂票！", 1.30f);

            // 6. Turn 3/4 Hostile: Inspector Emergency Brake Slam + Seller Dedicated Counterweight Mallet Smash (`attack`!)
            PlayClip(inspState, inspSkel, "attack", loop: false, chainLoop: "hostile_idle_loop");
            PlayClip(sellState, sellSkel, "attack", loop: false, chainLoop: "hostile_idle_loop");
            await StepSegment("heavy_slam", "急刹重撞 + 孤守重敲 · 蓄力震颤重斩 & 售票员配重挥锤重砸！", 1.20f);

            // 7. Peaceful Turn 2 Showcase: Deduct 150G ONCE -> Both Bow, Tip Caps & Walk Off Right Together!
            PlayClip(inspState, inspSkel, "flee", loop: false);
            PlayClip(sellState, sellSkel, "flee", loop: false);
            await StepSegment("turn2_flee", "和平路线第 2 回合 · 合计扣 150 金币补票 -> 双人脱帽鞠躬迈步离场", 1.65f);

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ThingsTicketInspector preview render: PASS ({globalFrame} duo frames -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            ActionRoom = null;
            room.QueueFree();
            viewport.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
