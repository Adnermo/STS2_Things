// Native headless Elite gameplay regression + live lit-actor Godot 4.5.1 Intact Coastal Train preview renderer
// for ThingsBrakeFiend + ThingsBrakeFiendEncounter + ThingsTrainSpeedPower (司闸鬼与疾驰车速).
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
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Cards;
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
using STS2_Things.Acts;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Hooks;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static string BrakeFiendOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--brake-fiend-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/brake-fiend-actions", subdir);
    }

    private static bool BrakeFiendCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not ThingsBrakeFiend) return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static (CombatState state, ThingsBrakeFiend fiend) BrakeFiendScenario(
        int playerCount,
        int ascension = 0,
        string seed = "brake-fiend-probe")
    {
        var players = Enumerable.Range(1, playerCount)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);

        var encounter = (ThingsBrakeFiendEncounter)ModelDb.Encounter<ThingsBrakeFiendEncounter>().ToMutable();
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

        var fiend = (ThingsBrakeFiend)ModelDb.Monster<ThingsBrakeFiend>().ToMutable();
        var fiendCreature = room.CombatState.CreateCreature(fiend, CombatSide.Enemy, ThingsBrakeFiendEncounter.BrakeFiendSlot);
        room.CombatState.AddCreature(fiendCreature);

        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, fiend);
    }

    private static async Task StartBrakeFiendCombatAsync(CombatState state, ThingsBrakeFiend fiend)
    {
        await fiend.BeforeCombatStart();
        await fiend.AfterAddedToRoom();
        fiend.SetUpForCombat();
        fiend.Creature.OnSideSwitch();
        fiend.RollMove(state.PlayerCreatures);

        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
    }

    private static async Task ExecuteBrakeFiendTurnAsync(CombatState state, ThingsBrakeFiend fiend)
    {
        state.CurrentSide = CombatSide.Enemy;
        if (fiend.Creature.Block > 0)
        {
            fiend.Creature.LoseBlockInternal(fiend.Creature.Block);
        }

        await Hook.BeforeSideTurnStart(state, CombatSide.Enemy, state.Enemies.ToArray());
        if (fiend.Creature.IsAlive && state.ContainsCreature(fiend.Creature))
        {
            await fiend.Creature.TakeTurn();
        }
        await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, state.Enemies.ToArray());

        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        if (fiend.Creature.IsAlive && state.ContainsCreature(fiend.Creature))
        {
            fiend.RollMove(state.PlayerCreatures);
        }
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
    }

    private static Task PlayBrakeFiendCardAsync(CardModel card)
        => CardCmd.AutoPlay(new BlockingPlayerChoiceContext(), card, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);

    private static async Task<CardModel> AddAndPlaySkillCardAsync(CombatState state, Player player)
    {
        CardModel card = state.CreateCard<DefendIronclad>(player);
        await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
        await PlayBrakeFiendCardAsync(card);
        return card;
    }

    private static void ResetCreatureBlock(Creature creature)
    {
        if (creature.Block > 0)
        {
            creature.LoseBlockInternal(creature.Block);
        }
    }

    private async Task VerifyBrakeFiendActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = BrakeFiendOutput(root, "actions");
        Directory.CreateDirectory(output);

        var checks = new List<string>();
        void Assert(bool cond, string msg)
        {
            if (!cond) throw new InvalidOperationException("ASSERT FAILED: " + msg);
            checks.Add("OK: " + msg);
        }

        // Suite 0 — Static & Routing Contracts
        {
            var canonicalEnc = ModelDb.Encounter<ThingsBrakeFiendEncounter>();
            var canonicalFiend = ModelDb.Monster<ThingsBrakeFiend>();
            var canonicalSpeed = ModelDb.Power<ThingsTrainSpeedPower>();
            var canonicalJourney = ModelDb.Act<ThingsJourney>();

            Assert(canonicalEnc.RoomType == RoomType.Elite && !canonicalEnc.IsWeak,
                "Suite 0: ThingsBrakeFiendEncounter is Act 3 Elite (!IsWeak)");
            Assert(canonicalEnc.HasScene && canonicalEnc.Slots.SequenceEqual([ThingsBrakeFiendEncounter.BrakeFiendSlot]),
                "Suite 0: Encounter HasScene == true and Slots == ['brake_fiend']");
            Assert(canonicalEnc.AllPossibleMonsters.Contains(canonicalFiend),
                "Suite 0: Encounter AllPossibleMonsters contains ThingsBrakeFiend");

            Assert(ThingsJourney.AllTrainEliteEncounters.Contains(canonicalEnc),
                "Suite 0: ThingsJourney.AllTrainEliteEncounters contains ThingsBrakeFiendEncounter");
            Assert(ThingsJourney.GetEnabledTrainEliteEncounters().Contains(canonicalEnc),
                "Suite 0: ThingsJourney.GetEnabledTrainEliteEncounters() contains ThingsBrakeFiendEncounter");
            List<EncounterModel> journeyEncounters = canonicalJourney.GenerateAllEncounters().ToList();
            Assert(journeyEncounters.Any(e => e.Id == canonicalEnc.Id),
                "Suite 0: Runtime ThingsJourney.GenerateAllEncounters() includes enabled ThingsBrakeFiendEncounter for Act/ModelDb lookup");
            Assert(ThingsJourney.IsTrainExclusiveNonBossEncounter(canonicalEnc),
                "Suite 0: ThingsBrakeFiendEncounter is marked Train-exclusive non-boss (excluded during Corridor GenerateRooms)");
            Assert(!ModelDb.Act<Glory>().AllEncounters.Any(e => e.Id == canonicalEnc.Id),
                "Suite 0: Vanilla Glory encounter pool is untouched by ThingsBrakeFiendEncounter");

            Assert(EncounterSelectionPolicy.EnabledKey(canonicalEnc) == ThingsModConfig.EncounterBrakeFiendEnabled,
                "Suite 0: EncounterSelectionPolicy.EnabledKey resolves EncounterBrakeFiendEnabled");
            Assert(EncounterSelectionPolicy.WeightKey(canonicalEnc) == ThingsModConfig.EncounterBrakeFiendWeightPercent,
                "Suite 0: EncounterSelectionPolicy.WeightKey resolves EncounterBrakeFiendWeightPercent");
            Assert(EncounterSelectionPolicy.StatKey(canonicalEnc) == ThingsModConfig.EncounterBrakeFiendStatPercent,
                "Suite 0: EncounterSelectionPolicy.StatKey resolves EncounterBrakeFiendStatPercent");
            Assert(EncounterSelectionPolicy.IsAvailable(canonicalEnc)
                && EncounterSelectionPolicy.GetWeight(canonicalEnc) > 0
                && EncounterSelectionPolicy.GetStatMultiplier(canonicalEnc) > 0m,
                "Suite 0: EncounterSelectionPolicy reports BrakeFiend available with positive weight and stat multiplier");

            Assert(canonicalFiend.MinInitialHp == 292 && canonicalFiend.MaxInitialHp == 308,
                $"Suite 0: ThingsBrakeFiend A0 HP range is 292..308 (got {canonicalFiend.MinInitialHp}..{canonicalFiend.MaxInitialHp})");
            Assert(Math.Abs(canonicalFiend.HpBarSizeReduction - 72f) < 0.01f,
                $"Suite 0: ThingsBrakeFiend HpBarSizeReduction == 72f (got {canonicalFiend.HpBarSizeReduction})");

            Assert(ResourceLoader.Exists("res://scenes/encounters/things_brake_fiend_encounter.tscn"),
                "Suite 0: scenes/encounters/things_brake_fiend_encounter.tscn exists");
            Assert(ResourceLoader.Exists("res://scenes/creature_visuals/brake_fiend.tscn"),
                "Suite 0: scenes/creature_visuals/brake_fiend.tscn exists");
            Assert(ResourceLoader.Exists("res://scenes/backgrounds/things_brake_fiend_encounter/things_brake_fiend_encounter_background.tscn"),
                "Suite 0: scenes/backgrounds/things_brake_fiend_encounter/things_brake_fiend_encounter_background.tscn exists");
            Assert(ResourceLoader.Exists("res://scenes/backgrounds/things_brake_fiend_encounter/layers/things_brake_fiend_encounter_bg_00_a.tscn"),
                "Suite 0: things_brake_fiend_encounter_bg_00_a.tscn exists");
            Assert(ResourceLoader.Exists("res://scenes/backgrounds/things_brake_fiend_encounter/layers/things_brake_fiend_encounter_fg_a.tscn"),
                "Suite 0: things_brake_fiend_encounter_fg_a.tscn exists");
            Assert(ResourceLoader.Exists("res://images/rooms/journey_train/journey_train_locomotive_interior.png"),
                "Suite 0: journey_train_locomotive_interior.png exists");
            Assert(ResourceLoader.Exists("res://images/rooms/journey_train/journey_train_locomotive_window_mask.png"),
                "Suite 0: journey_train_locomotive_window_mask.png exists");
            Assert(ResourceLoader.Exists("res://images/rooms/journey_train/journey_train_locomotive_fg.png"),
                "Suite 0: journey_train_locomotive_fg.png exists");
            var bgProbe = GD.Load<PackedScene>("res://scenes/backgrounds/things_brake_fiend_encounter/things_brake_fiend_encounter_background.tscn").Instantiate<NJourneyTrainBackground>();
            try
            {
                Assert(bgProbe.InitialPreset == NJourneyTrainBackground.TrainDamagePreset.LocomotiveCab,
                    $"Suite 0: things_brake_fiend_encounter_background uses TrainDamagePreset.LocomotiveCab (got {bgProbe.InitialPreset})");
                Assert(bgProbe.InitialTheme == NJourneyTrainBackground.TrainBackdropTheme.SnowyConiferForest,
                    $"Suite 0: things_brake_fiend_encounter_background uses TrainBackdropTheme.SnowyConiferForest (got {bgProbe.InitialTheme})");
            }
            finally
            {
                bgProbe.Free();
            }
            Assert(ResourceLoader.Exists(canonicalSpeed.ResolvedBigIconPath),
                $"Suite 0: ThingsTrainSpeedPower big icon exists ({canonicalSpeed.ResolvedBigIconPath})");
            Assert(ResourceLoader.Exists("res://images/atlases/power_atlas.sprites/things_train_speed_power.tres"),
                "Suite 0: res://images/atlases/power_atlas.sprites/things_train_speed_power.tres exists");
        }

        // Suite 1 — Turn 1 Throttle Surge & Card-to-Gear Progression (1P A0)
        {
            var (state, fiend) = BrakeFiendScenario(playerCount: 1, ascension: 0, seed: "bf-suite1-throttle");
            Player player = state.Players[0];
            try
            {
                await StartBrakeFiendCombatAsync(state, fiend);

                ThingsTrainSpeedPower? speed = fiend.Creature.GetPower<ThingsTrainSpeedPower>();
                Assert(speed != null && speed.CurrentGear == 1 && speed.DisplayAmount == 1 && speed.CardsTowardNextGear == 0,
                    $"Suite 1: Starts with ThingsTrainSpeedPower at Gear 1, DisplayAmount 1 (gear={speed?.CurrentGear}, disp={speed?.DisplayAmount})");
                Assert(fiend.NextMove?.Id == ThingsBrakeFiend.ThrottleSurgeMoveId,
                    $"Suite 1: Turn 1 intent is THROTTLE_SURGE_MOVE (got {fiend.NextMove?.Id})");
                SingleAttackIntent? t1Attack = fiend.NextMove!.Intents.OfType<SingleAttackIntent>().SingleOrDefault();
                Assert(t1Attack != null && t1Attack.GetTotalDamage(state.PlayerCreatures, fiend.Creature) == 19
                    && fiend.NextMove.Intents.Any(i => i is DefendIntent)
                    && fiend.NextMove.Intents.Any(i => i is BuffIntent),
                    "Suite 1: THROTTLE_SURGE_MOVE advertises 19 dmg + DefendIntent + BuffIntent");
                Assert(speed!.ModifyHandDraw(player, 5m) == 5m,
                    "Suite 1: Gear 1 ModifyHandDraw(5) == 5 (no High-Speed bonus yet)");

                // Play 1st & 2nd cards -> still Gear 1 (CardsPerGear == 3 in 1P)
                await AddAndPlaySkillCardAsync(state, player);
                Assert(speed.CurrentGear == 1 && speed.DisplayAmount == 1 && speed.CardsTowardNextGear == 1,
                    $"Suite 1: Playing 1st card stays Gear 1 with CardsTowardNextGear == 1 (gear={speed.CurrentGear}, count={speed.CardsTowardNextGear})");
                await AddAndPlaySkillCardAsync(state, player);
                Assert(speed.CurrentGear == 1 && speed.DisplayAmount == 1 && speed.CardsTowardNextGear == 2,
                    $"Suite 1: Playing 2nd card stays Gear 1 with CardsTowardNextGear == 2 (gear={speed.CurrentGear}, count={speed.CardsTowardNextGear})");

                // Play 3rd card -> immediately advances to Gear 2!
                await AddAndPlaySkillCardAsync(state, player);
                Assert(speed.CurrentGear == 2 && speed.DisplayAmount == 2 && speed.CardsTowardNextGear == 0,
                    $"Suite 1: Playing 3rd card advances immediately to Gear 2 (gear={speed.CurrentGear}, disp={speed.DisplayAmount}, count={speed.CardsTowardNextGear})");

                // Execute Enemy Turn 1 (THROTTLE_SURGE_MOVE): exact 19 dmg, 14 Block, Gear 2 -> 3!
                ResetCreatureBlock(player.Creature);
                int hpBeforeT1 = player.Creature.CurrentHp;
                await ExecuteBrakeFiendTurnAsync(state, fiend);
                Assert(hpBeforeT1 - player.Creature.CurrentHp == 19,
                    $"Suite 1: Turn 1 THROTTLE_SURGE dealt exact 19 dmg (lost {hpBeforeT1 - player.Creature.CurrentHp})");
                Assert(fiend.Creature.Block == 14,
                    $"Suite 1: Turn 1 THROTTLE_SURGE gained exact 14 Block (Block={fiend.Creature.Block})");
                Assert(speed.CurrentGear == 3 && speed.DisplayAmount == 3 && speed.IsHighSpeed && !speed.IsRedline,
                    $"Suite 1: Turn 1 THROTTLE_SURGE advanced Gear 2 -> 3 (gear={speed.CurrentGear})");

                // Verify Turn 2 rolls CHAIN_WHIP_MOVE with 3 hits AND High-Speed +1 extra draw!
                Assert(fiend.NextMove?.Id == ThingsBrakeFiend.ChainWhipMoveId,
                    $"Suite 1: Turn 2 rolled CHAIN_WHIP_MOVE (got {fiend.NextMove?.Id})");
                MultiAttackIntent? t2Whip = fiend.NextMove!.Intents.OfType<MultiAttackIntent>().SingleOrDefault();
                Assert(t2Whip != null && t2Whip.Repeats == 3 && t2Whip.GetTotalDamage(state.PlayerCreatures, fiend.Creature) == 27,
                    $"Suite 1: Turn 2 CHAIN_WHIP advertises 3 hits (9x3=27) at Gear 3 (repeats={t2Whip?.Repeats})");
                Assert(speed.ModifyHandDraw(player, 5m) == 6m,
                    $"Suite 1: Gear 3 High-Speed ModifyHandDraw(5) == 6 (got {speed.ModifyHandDraw(player, 5m)})");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // Suite 2 & Suite 3 — Live Chain Whip Escalation (2 -> 3 hits mid-turn), Gear 5 Redline Lurch + Live Intent Snap,
        //                     Emergency Brake Resolution, Retained-Card Fling, Gear Reset to 0, Exact 1-Turn Self-Vulnerable & Repressurize
        {
            var (state, fiend) = BrakeFiendScenario(playerCount: 1, ascension: 0, seed: "bf-suite2-3-redline-brake");
            Player player = state.Players[0];
            try
            {
                await StartBrakeFiendCombatAsync(state, fiend);
                ThingsTrainSpeedPower speed = fiend.Creature.GetPower<ThingsTrainSpeedPower>()!;

                // Suite 2: Skip playing cards on T1 so Throttle Surge puts Gear at 2, and Turn 2 rolls CHAIN_WHIP_MOVE with 2 hits
                await ExecuteBrakeFiendTurnAsync(state, fiend);
                Assert(speed.CurrentGear == 2 && speed.DisplayAmount == 2 && !speed.IsHighSpeed,
                    $"Suite 2: Skipping T1 cards puts Gear at 2 after Throttle Surge (gear={speed.CurrentGear})");
                Assert(fiend.NextMove?.Id == ThingsBrakeFiend.ChainWhipMoveId,
                    $"Suite 2: Turn 2 rolled CHAIN_WHIP_MOVE (got {fiend.NextMove?.Id})");
                MultiAttackIntent whipIntent = fiend.NextMove!.Intents.OfType<MultiAttackIntent>().Single();
                Assert(whipIntent.Repeats == 2 && whipIntent.GetTotalDamage(state.PlayerCreatures, fiend.Creature) == 18,
                    $"Suite 2: Turn 2 CHAIN_WHIP starts at 2 hits (repeats={whipIntent.Repeats})");

                // Play 3 cards on Turn 2 -> Gear 2 -> 3 -> CHAIN_WHIP live intent IMMEDIATELY updates to 3 hits!
                await AddAndPlaySkillCardAsync(state, player);
                await AddAndPlaySkillCardAsync(state, player);
                Assert(speed.CurrentGear == 2 && whipIntent.Repeats == 2,
                    "Suite 2: After 2 cards on T2, still Gear 2 with 2 hits");
                await AddAndPlaySkillCardAsync(state, player);
                Assert(speed.CurrentGear == 3 && speed.DisplayAmount == 3 && speed.IsHighSpeed,
                    $"Suite 2: After 3rd card on T2, advanced to Gear 3 (gear={speed.CurrentGear})");
                Assert(fiend.NextMove?.Id == ThingsBrakeFiend.ChainWhipMoveId && whipIntent.Repeats == 3,
                    $"Suite 2: CHAIN_WHIP live intent IMMEDIATELY updated 2 -> 3 hits (repeats={whipIntent.Repeats})");

                // Play 3 more cards -> Gear 3 -> 4
                await AddAndPlaySkillCardAsync(state, player);
                await AddAndPlaySkillCardAsync(state, player);
                await AddAndPlaySkillCardAsync(state, player);
                Assert(speed.CurrentGear == 4 && speed.DisplayAmount == 4 && !speed.IsRedline,
                    $"Suite 2: After 3 more cards, advanced to Gear 4 (gear={speed.CurrentGear})");

                // Put 6 cards in Hand so playing 3 + flinging 1 naturally leaves exact 2 Retained cards for Suite 3!
                CardPile handPile = PileType.Hand.GetPile(player);
                CardPile discardPile = PileType.Discard.GetPile(player);
                CardModel[] redlineBatch = Enumerable.Range(0, 6)
                    .Select(_ => (CardModel)state.CreateCard<DefendIronclad>(player))
                    .ToArray();
                foreach (CardModel c in redlineBatch)
                {
                    await CardPileCmd.Add(c, PileType.Hand, skipVisuals: true);
                }
                Assert(handPile.Cards.Count >= 4 && handPile.Cards.Count == 6,
                    $"Suite 2: Prepared Hand with 6 cards (>= 4) before Redline push (count={handPile.Cards.Count})");

                // Play first 2 of final 3 cards -> Gear still 4, 4 cards left in Hand
                await PlayBrakeFiendCardAsync(redlineBatch[0]);
                await PlayBrakeFiendCardAsync(redlineBatch[1]);
                Assert(speed.CurrentGear == 4 && speed.CardsTowardNextGear == 2 && handPile.Cards.Count == 4,
                    $"Suite 2: First 2 cards at Gear 4 leave 4 cards in Hand and Gear 4 (gear={speed.CurrentGear}, hand={handPile.Cards.Count})");

                // Play 3rd card -> Gear 4 -> 5 (REDLINE!)
                CardModel redlineTriggerCard = redlineBatch[2];
                List<CardModel> otherUnplayed = handPile.Cards.Where(c => c != redlineTriggerCard).ToList();
                int discardBeforeRedline = discardPile.Cards.Count;
                Assert(otherUnplayed.Count == 3, "Suite 2: 3 other unplayed cards in Hand before Redline trigger");

                await PlayBrakeFiendCardAsync(redlineTriggerCard);

                Assert(speed.CurrentGear == 5 && speed.IsRedline && speed.DisplayAmount == 5 && fiend.IsRedline,
                    $"Suite 2: Hit Gear 5 REDLINE (gear={speed.CurrentGear}, isRedline={speed.IsRedline}, disp={speed.DisplayAmount})");
                Assert(redlineTriggerCard.Pile?.Type == PileType.Discard,
                    "Suite 2: Triggering card moved to Discard after AutoPlay");
                int flungByRedline = otherUnplayed.Count(c => c.Pile?.Type == PileType.Discard);
                int keptInHand = otherUnplayed.Count(c => c.Pile?.Type == PileType.Hand);
                Assert(flungByRedline == 1 && keptInHand == 2
                    && handPile.Cards.Count == 2
                    && discardPile.Cards.Count == discardBeforeRedline + 2,
                    $"Suite 2: Redline Lurch discarded exact 1 random remaining unplayed card (flung={flungByRedline}, kept={keptInHand}, hand={handPile.Cards.Count})");
                Assert(fiend.NextMove?.Id == ThingsBrakeFiend.EmergencyBrakeMoveId,
                    $"Suite 2: Intent SNAPPED LIVE to EMERGENCY_BRAKE_MOVE (got {fiend.NextMove?.Id})");
                SingleAttackIntent? brakeIntent = fiend.NextMove!.Intents.OfType<SingleAttackIntent>().SingleOrDefault();
                Assert(brakeIntent != null && brakeIntent.GetTotalDamage(state.PlayerCreatures, fiend.Creature) == 39
                    && fiend.NextMove.Intents.Any(i => i is DebuffIntent)
                    && fiend.NextMove.Intents.Any(i => i is BuffIntent),
                    $"Suite 2: EMERGENCY_BRAKE_MOVE dynamic intent total damage == 14 + 5*5 = 39 + Debuff + Buff (got {brakeIntent?.GetTotalDamage(state.PlayerCreatures, fiend.Creature)})");

                // Suite 3 — Emergency Brake Resolution, Retained-Card Fling, Gear Reset to 0, Exact 1-Turn Self-Vulnerable, +1 Permanent Strength & Repressurize
                ResetCreatureBlock(player.Creature);
                int hpBeforeBrake = player.Creature.CurrentHp;
                int discardBeforeBrake = discardPile.Cards.Count;
                Assert(handPile.Cards.Count == 2,
                    $"Suite 3: Holding 2 unplayed/Retained cards in Hand entering EMERGENCY_BRAKE_MOVE (hand={handPile.Cards.Count})");

                await ExecuteBrakeFiendTurnAsync(state, fiend);

                Assert(hpBeforeBrake - player.Creature.CurrentHp == 39,
                    $"Suite 3: EMERGENCY_BRAKE_MOVE dealt exact 39 dmg (lost {hpBeforeBrake - player.Creature.CurrentHp})");
                Assert(fiend.Creature.GetPowerAmount<StrengthPower>() == 1,
                    $"Suite 3: EMERGENCY_BRAKE_MOVE granted +1 permanent Strength after damage (Str={fiend.Creature.GetPowerAmount<StrengthPower>()})");
                Assert(handPile.Cards.Count == 0 && discardPile.Cards.Count == discardBeforeBrake + 2,
                    $"Suite 3: EMERGENCY_BRAKE_MOVE flung both Retained cards straight to Discard (hand={handPile.Cards.Count}, discardDelta={discardPile.Cards.Count - discardBeforeBrake})");
                Assert(fiend.Creature.HasPower<ThingsTrainSpeedPower>()
                    && speed.CurrentGear == 0
                    && speed.DisplayAmount == 0
                    && !speed.IsHighSpeed
                    && !speed.IsRedline,
                    $"Suite 3: Gear reset to 0 while ThingsTrainSpeedPower REMAINS on Brake Fiend (hasPower={fiend.Creature.HasPower<ThingsTrainSpeedPower>()}, gear={speed.CurrentGear}, disp={speed.DisplayAmount})");

                VulnerablePower? selfVuln = fiend.Creature.GetPower<VulnerablePower>();
                Assert(selfVuln != null && selfVuln.Amount == 1 && !selfVuln.SkipNextDurationTick,
                    $"Suite 3: Self-Vulnerable(1) survived Enemy Turn End with SkipNextDurationTick consumed (amt={selfVuln?.Amount}, skip={selfVuln?.SkipNextDurationTick})");
                Assert(speed.ModifyHandDraw(player, 5m) == 5m,
                    $"Suite 3: Gear 0 Halted ModifyHandDraw(5) == 5 (got {speed.ModifyHandDraw(player, 5m)})");
                Assert(fiend.NextMove?.Id == ThingsBrakeFiend.RepressurizeMoveId,
                    $"Suite 3: Next move after Emergency Brake is REPRESSURIZE_MOVE (got {fiend.NextMove?.Id})");

                // Punish Turn: Player 10-dmg Attack deals 1.5x Vulnerable damage (10 -> 15)!
                CardModel punishStrike = state.CreateCard<StrikeIronclad>(player);
                int fiendHpBeforePunish = fiend.Creature.CurrentHp;
                Assert(fiend.Creature.Block == 0, $"Suite 3: Brake Fiend has 0 Block during punish turn (Block={fiend.Creature.Block})");
                await DamageCmd.Attack(10m).FromCard(punishStrike, null).Targeting(fiend.Creature).Execute(new BlockingPlayerChoiceContext());
                Assert(fiendHpBeforePunish - fiend.Creature.CurrentHp == 15,
                    $"Suite 3: Punish turn 10-dmg Attack dealt exact 1.5x Vulnerable damage = 15 (lost {fiendHpBeforePunish - fiend.Creature.CurrentHp})");

                // Execute Enemy Turn (REPRESSURIZE_MOVE): 14 + 1(permanent Str) = 15 dmg, 16 Block, Speed 0 -> 2, Vulnerable ticks cleanly down to 0!
                ResetCreatureBlock(player.Creature);
                int hpBeforeRepress = player.Creature.CurrentHp;
                await ExecuteBrakeFiendTurnAsync(state, fiend);

                Assert(hpBeforeRepress - player.Creature.CurrentHp == 15,
                    $"Suite 3: REPRESSURIZE_MOVE dealt exact 14+1=15 dmg (lost {hpBeforeRepress - player.Creature.CurrentHp})");
                Assert(fiend.Creature.Block == 16,
                    $"Suite 3: REPRESSURIZE_MOVE gained exact 16 Block (Block={fiend.Creature.Block})");
                Assert(speed.CurrentGear == 2 && speed.DisplayAmount == 2,
                    $"Suite 3: REPRESSURIZE_MOVE set Speed 0 -> 2 (gear={speed.CurrentGear}, disp={speed.DisplayAmount})");
                Assert(!fiend.Creature.HasPower<VulnerablePower>(),
                    $"Suite 3: Self-Vulnerable ticked cleanly down to 0 after Repressurize turn end (amt={fiend.Creature.GetPowerAmount<VulnerablePower>()})");
                Assert(fiend.NextMove?.Id == ThingsBrakeFiend.ChainWhipMoveId,
                    $"Suite 3: Next move after Repressurize returns to CHAIN_WHIP_MOVE (got {fiend.NextMove?.Id})");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // Suite 4 — Anti-Turtle Slow-Play Branch (PRESSURE_STROKE_MOVE)
        {
            var (state, fiend) = BrakeFiendScenario(playerCount: 1, ascension: 0, seed: "bf-suite4-anti-turtle");
            Player player = state.Players[0];
            try
            {
                await StartBrakeFiendCombatAsync(state, fiend);
                ThingsTrainSpeedPower speed = fiend.Creature.GetPower<ThingsTrainSpeedPower>()!;

                // Play 0 cards on T1 -> Throttle Surge moves Gear 1 -> 2, T2 rolls 2-hit CHAIN_WHIP_MOVE
                await ExecuteBrakeFiendTurnAsync(state, fiend);
                Assert(speed.CurrentGear == 2 && fiend.NextMove?.Id == ThingsBrakeFiend.ChainWhipMoveId,
                    $"Suite 4: T1 slow-play sets Gear 2 and rolls CHAIN_WHIP_MOVE (gear={speed.CurrentGear}, move={fiend.NextMove?.Id})");
                Assert(fiend.NextMove!.Intents.OfType<MultiAttackIntent>().Single().Repeats == 2,
                    "Suite 4: T2 CHAIN_WHIP_MOVE advertises 2 hits at Gear 2");

                // Play 0 cards on T2 -> CHAIN_WHIP hits 9x2 = 18 dmg, T3 rolls PRESSURE_STROKE_MOVE!
                int hpBeforeT2 = player.Creature.CurrentHp;
                await ExecuteBrakeFiendTurnAsync(state, fiend);
                Assert(hpBeforeT2 - player.Creature.CurrentHp == 18,
                    $"Suite 4: T2 CHAIN_WHIP_MOVE dealt exact 9x2 = 18 dmg (lost {hpBeforeT2 - player.Creature.CurrentHp})");
                Assert(fiend.NextMove?.Id == ThingsBrakeFiend.PressureStrokeMoveId,
                    $"Suite 4: T3 anti-turtle branch rolled PRESSURE_STROKE_MOVE (got {fiend.NextMove?.Id})");
                SingleAttackIntent? psIntent = fiend.NextMove!.Intents.OfType<SingleAttackIntent>().SingleOrDefault();
                Assert(psIntent != null && psIntent.GetTotalDamage(state.PlayerCreatures, fiend.Creature) == 21
                    && fiend.NextMove.Intents.Any(i => i is BuffIntent),
                    $"Suite 4: PRESSURE_STROKE_MOVE advertises 21 dmg + BuffIntent (dmg={psIntent?.GetTotalDamage(state.PlayerCreatures, fiend.Creature)})");

                // Execute T3 (PRESSURE_STROKE_MOVE): 21 dmg, +3 Strength, Speed 2 -> 3!
                int hpBeforeT3 = player.Creature.CurrentHp;
                await ExecuteBrakeFiendTurnAsync(state, fiend);
                Assert(hpBeforeT3 - player.Creature.CurrentHp == 21,
                    $"Suite 4: T3 PRESSURE_STROKE_MOVE dealt exact 21 dmg (lost {hpBeforeT3 - player.Creature.CurrentHp})");
                Assert(fiend.Creature.GetPowerAmount<StrengthPower>() == 3,
                    $"Suite 4: T3 PRESSURE_STROKE_MOVE granted +3 Strength (Str={fiend.Creature.GetPowerAmount<StrengthPower>()})");
                Assert(speed.CurrentGear == 3 && speed.DisplayAmount == 3 && speed.IsHighSpeed,
                    $"Suite 4: T3 PRESSURE_STROKE_MOVE advanced Speed 2 -> 3 (gear={speed.CurrentGear})");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // Suite 5 — A9+ Ascension & 4-Player Co-op Scaling
        {
            var (state, fiend) = BrakeFiendScenario(playerCount: 4, ascension: 9, seed: "bf-suite5-a9-4p");
            try
            {
                await StartBrakeFiendCombatAsync(state, fiend);
                ThingsTrainSpeedPower speed = fiend.Creature.GetPower<ThingsTrainSpeedPower>()!;

                Assert(fiend.MinInitialHp == 314 && fiend.MaxInitialHp == 330,
                    $"Suite 5: A9+ HP range is 314..330 (got {fiend.MinInitialHp}..{fiend.MaxInitialHp})");
                Assert(fiend.ThrottleDamage == 22 && fiend.ThrottleBlock == 18
                    && fiend.ChainWhipDamage == 10
                    && fiend.PressureStrokeDamage == 25 && fiend.PressureStrokeStrengthGain == 4
                    && fiend.EmergencyBrakeBaseDamage == 16 && fiend.EmergencyBrakePerGearDamage == 6
                    && fiend.ComputeEmergencyBrakeDamage(3) == 34
                    && fiend.ComputeEmergencyBrakeDamage(4) == 40
                    && fiend.ComputeEmergencyBrakeDamage(5) == 46
                    && fiend.RepressurizeDamage == 17 && fiend.RepressurizeBlock == 20,
                    "Suite 5: A9+ values match Throttle 22/18, ChainWhip 10, PressureStroke 25/+4 Str, Brake 16+6*Gear (34/40/46 @ Gear 3/4/5), Repressurize 17/20");

                // CardsPerGear == 3 * 4 == 12
                Assert(speed.GetCardsPerGear() == 12,
                    $"Suite 5: 4P CardsPerGear == 3 * 4 == 12 (got {speed.GetCardsPerGear()})");
                for (int i = 0; i < 11; i++)
                {
                    await AddAndPlaySkillCardAsync(state, state.Players[0]);
                }
                Assert(speed.CurrentGear == 1 && speed.CardsTowardNextGear == 11,
                    $"Suite 5: Playing 11 cards in 4P keeps Gear 1 (gear={speed.CurrentGear}, count={speed.CardsTowardNextGear})");

                await AddAndPlaySkillCardAsync(state, state.Players[1]);
                Assert(speed.CurrentGear == 2 && speed.DisplayAmount == 2 && speed.CardsTowardNextGear == 0,
                    $"Suite 5: 12th card in 4P advances Gear 1 -> 2 (gear={speed.CurrentGear}, count={speed.CardsTowardNextGear})");

                // Execute T1 Throttle Surge -> Gear 2 -> 3; verify ALL 4 living players get ModifyHandDraw(p, 5) == 6!
                await ExecuteBrakeFiendTurnAsync(state, fiend);
                Assert(speed.CurrentGear == 3 && speed.IsHighSpeed,
                    $"Suite 5: 4P Turn 1 Throttle Surge advanced Gear 2 -> 3 (gear={speed.CurrentGear})");
                foreach (Player p in state.Players)
                {
                    Assert(speed.ModifyHandDraw(p, 5m) == 6m,
                        $"Suite 5: Gear 3+ grants Player {p.NetId} ModifyHandDraw(5) == 6 (got {speed.ModifyHandDraw(p, 5m)})");
                }

                // Advance Gear 3 -> 4 (12 cards), then play 11 cards toward Gear 5
                for (int i = 0; i < 12; i++)
                {
                    await AddAndPlaySkillCardAsync(state, state.Players[0]);
                }
                Assert(speed.CurrentGear == 4 && speed.CardsTowardNextGear == 0,
                    $"Suite 5: 12 more cards advanced Gear 3 -> 4 (gear={speed.CurrentGear})");

                for (int i = 0; i < 11; i++)
                {
                    await AddAndPlaySkillCardAsync(state, state.Players[0]);
                }
                Assert(speed.CurrentGear == 4 && speed.CardsTowardNextGear == 11,
                    $"Suite 5: 11 cards at Gear 4 primed CardsTowardNextGear == 11 (gear={speed.CurrentGear}, count={speed.CardsTowardNextGear})");

                // Populate ALL 4 players' Hands, then trigger Gear 4 -> 5 by Player 0 ONLY!
                CardModel[] p0Cards = Enumerable.Range(0, 5)
                    .Select(_ => (CardModel)state.CreateCard<DefendIronclad>(state.Players[0]))
                    .ToArray();
                foreach (CardModel c in p0Cards)
                {
                    await CardPileCmd.Add(c, PileType.Hand, skipVisuals: true);
                }

                var otherPlayersHands = new List<CardModel[]>(3);
                for (int i = 1; i < 4; i++)
                {
                    Player other = state.Players[i];
                    CardModel[] cards = Enumerable.Range(0, 3)
                        .Select(_ => (CardModel)state.CreateCard<DefendIronclad>(other))
                        .ToArray();
                    foreach (CardModel c in cards)
                    {
                        await CardPileCmd.Add(c, PileType.Hand, skipVisuals: true);
                    }
                    otherPlayersHands.Add(cards);
                }

                CardModel[] p0Remaining = p0Cards.Skip(1).ToArray();
                await PlayBrakeFiendCardAsync(p0Cards[0]);

                Assert(speed.CurrentGear == 5 && speed.IsRedline && fiend.NextMove?.Id == ThingsBrakeFiend.EmergencyBrakeMoveId,
                    $"Suite 5: Player 0's 12th card hit Gear 5 REDLINE & snapped to EMERGENCY_BRAKE_MOVE (gear={speed.CurrentGear}, move={fiend.NextMove?.Id})");
                SingleAttackIntent brakeIntentA9 = fiend.NextMove!.Intents.OfType<SingleAttackIntent>().Single();
                Assert(brakeIntentA9.GetTotalDamage(state.PlayerCreatures, fiend.Creature) == 46,
                    $"Suite 5: A9+ Gear 5 EMERGENCY_BRAKE_MOVE dynamic intent == 46 (got {brakeIntentA9.GetTotalDamage(state.PlayerCreatures, fiend.Creature)})");
                Assert(p0Remaining.Count(c => c.Pile?.Type == PileType.Discard) == 1
                    && p0Remaining.Count(c => c.Pile?.Type == PileType.Hand) == 3
                    && PileType.Hand.GetPile(state.Players[0]).Cards.Count == 3,
                    "Suite 5: Player 0 had exact 1 remaining Hand card flung to Discard by Redline Lurch");

                for (int i = 1; i < 4; i++)
                {
                    Player other = state.Players[i];
                    CardModel[] expectedUntouched = otherPlayersHands[i - 1];
                    Assert(PileType.Hand.GetPile(other).Cards.Count == 3
                        && expectedUntouched.All(c => c.Pile?.Type == PileType.Hand),
                        $"Suite 5: Player {other.NetId} Hand remained completely untouched when Player 0 hit Gear 5 (hand={PileType.Hand.GetPile(other).Cards.Count})");
                }
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // Suite 6 — Regression (F2 8b251f91): Sly Survivor safety in EmergencyBrakeMove & Redline Lurch
        {
            PropertyInfo choiceSyncProp = typeof(RunManager).GetProperty(
                "PlayerChoiceSynchronizer", BindingFlags.Instance | BindingFlags.Public)!;
            PropertyInfo? netServiceProp = typeof(RunManager).GetProperty(
                "NetService", BindingFlags.Instance | BindingFlags.Public);

            bool HasActiveCardSelector(Player p)
            {
                object? stack = typeof(RunManager).GetProperty("CardSelectorStack", BindingFlags.Instance | BindingFlags.Public)
                    ?.GetValue(RunManager.Instance);
                if (stack != null)
                    return stack.GetType().GetMethod("GetSelector", [typeof(Player)])?.Invoke(stack, [p]) != null;
                return typeof(CardSelectCmd).GetProperty("Selector", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    ?.GetValue(null) != null;
            }

            // Test 6a: EmergencyBrakeMove during enemy turn with Sly + Retain Survivor + companion Retained card
            // and EMPTY CardSelectorStack (must flush via CardPileCmd.Add without Sly auto-play or ThrowingPlayerChoiceContext crash).
            {
                var (state, fiend) = BrakeFiendScenario(playerCount: 1, ascension: 0, seed: "bf-suite6a-sly-survivor");
                Player player = state.Players[0];
                object? prevChoiceSync = choiceSyncProp.GetValue(RunManager.Instance);
                object? prevNetService = netServiceProp?.GetValue(RunManager.Instance);
                var testNetService = new MegaCrit.Sts2.Core.Multiplayer.NetSingleplayerGameService();
                using var testChoiceSync = new PlayerChoiceSynchronizer(
                    testNetService,
                    state.RunState);
                netServiceProp?.SetValue(RunManager.Instance, testNetService);
                choiceSyncProp.SetValue(RunManager.Instance, testChoiceSync);
                try
                {
                    await StartBrakeFiendCombatAsync(state, fiend);
                    Assert(!HasActiveCardSelector(player),
                        "Suite 6a: CardSelectorStack is empty (no probe selector overriding SignalPlayerChoiceBegun)");

                    ThingsTrainSpeedPower speed = fiend.Creature.GetPower<ThingsTrainSpeedPower>()!;
                    await speed.SetGearDirectAsync(new BlockingPlayerChoiceContext(), ThingsBrakeFiend.MaxGear);
                    Assert(fiend.NextMove?.Id == ThingsBrakeFiend.EmergencyBrakeMoveId,
                        $"Suite 6a: Brake Fiend queued EMERGENCY_BRAKE_MOVE at Gear 5 (got {fiend.NextMove?.Id})");

                    CardPile handPile = PileType.Hand.GetPile(player);
                    CardPile discardPile = PileType.Discard.GetPile(player);
                    CardModel slySurvivor = state.CreateCard<Survivor>(player);
                    slySurvivor.AddKeyword(CardKeyword.Sly);
                    slySurvivor.AddKeyword(CardKeyword.Retain);
                    await CardPileCmd.Add(slySurvivor, PileType.Hand, skipVisuals: true);

                    CardModel companionRetained = state.CreateCard<DefendIronclad>(player);
                    companionRetained.AddKeyword(CardKeyword.Retain);
                    await CardPileCmd.Add(companionRetained, PileType.Hand, skipVisuals: true);

                    ResetCreatureBlock(player.Creature);
                    int discardBefore = discardPile.Cards.Count;
                    int hpBefore = player.Creature.CurrentHp;
                    Assert(handPile.Cards.Count == 2
                        && slySurvivor.IsSlyThisTurn
                        && slySurvivor.ShouldRetainThisTurn
                        && companionRetained.ShouldRetainThisTurn
                        && player.Creature.Block == 0,
                        "Suite 6a: Hand holds Sly+Retain Survivor and companion Retained card with 0 Block");

                    await ExecuteBrakeFiendTurnAsync(state, fiend);

                    Assert(hpBefore - player.Creature.CurrentHp == 39,
                        $"Suite 6a: EmergencyBrakeMove completed cleanly with exact 39 dmg (lost {hpBefore - player.Creature.CurrentHp})");
                    Assert(handPile.Cards.Count == 0
                        && slySurvivor.Pile?.Type == PileType.Discard
                        && companionRetained.Pile?.Type == PileType.Discard
                        && discardPile.Cards.Count == discardBefore + 2,
                        $"Suite 6a: Both Retained cards flushed cleanly to Discard and Hand is empty (hand={handPile.Cards.Count}, discardDelta={discardPile.Cards.Count - discardBefore})");
                    Assert(player.Creature.Block == 0,
                        $"Suite 6a: Player Block remained 0 (Sly Survivor did NOT auto-play during enemy turn; block={player.Creature.Block})");
                    Assert(speed.CurrentGear == 0,
                        $"Suite 6a: Brake Fiend reset Train Speed to Gear 0 (gear={speed.CurrentGear})");
                }
                finally
                {
                    choiceSyncProp.SetValue(RunManager.Instance, prevChoiceSync);
                    netServiceProp?.SetValue(RunManager.Instance, prevNetService);
                    DeactivateSyntheticCombat();
                }
            }

            // Test 6b: Player-turn OnGearChangedAsync Redline Lurch flinging a Sly Survivor when given
            // ThrowingPlayerChoiceContext with empty CardSelectorStack (must harden to BlockingPlayerChoiceContext
            // with zero NotImplementedException, and non-player side must flush via CardPileCmd.Add).
            {
                var (state, fiend) = BrakeFiendScenario(playerCount: 1, ascension: 0, seed: "bf-suite6b-redline-sly");
                Player player = state.Players[0];
                object? prevChoiceSync = choiceSyncProp.GetValue(RunManager.Instance);
                object? prevNetService = netServiceProp?.GetValue(RunManager.Instance);
                var testNetService = new MegaCrit.Sts2.Core.Multiplayer.NetSingleplayerGameService();
                using var testChoiceSync = new PlayerChoiceSynchronizer(
                    testNetService,
                    state.RunState);
                netServiceProp?.SetValue(RunManager.Instance, testNetService);
                choiceSyncProp.SetValue(RunManager.Instance, testChoiceSync);
                try
                {
                    await StartBrakeFiendCombatAsync(state, fiend);
                    Assert(state.CurrentSide == CombatSide.Player && !HasActiveCardSelector(player),
                        "Suite 6b: Player turn with empty CardSelectorStack so SignalPlayerChoiceBegun is exercised");

                    ThingsTrainSpeedPower speed = fiend.Creature.GetPower<ThingsTrainSpeedPower>()!;
                    await speed.SetGearDirectAsync(new BlockingPlayerChoiceContext(), ThingsBrakeFiend.MaxGear - 1);

                    CardPile handPile = PileType.Hand.GetPile(player);
                    CardModel slySurvivor = state.CreateCard<Survivor>(player);
                    slySurvivor.AddKeyword(CardKeyword.Sly);
                    await CardPileCmd.Add(slySurvivor, PileType.Hand, skipVisuals: true);
                    ResetCreatureBlock(player.Creature);

                    await speed.AdjustGearAsync(
                        new ThrowingPlayerChoiceContext(),
                        +1,
                        triggeringPlayer: player,
                        playedCard: null);

                    Assert(speed.CurrentGear == ThingsBrakeFiend.MaxGear
                        && fiend.NextMove?.Id == ThingsBrakeFiend.EmergencyBrakeMoveId,
                        $"Suite 6b: Redline Lurch reached Gear 5 and snapped intent to EMERGENCY_BRAKE_MOVE (gear={speed.CurrentGear}, move={fiend.NextMove?.Id})");
                    Assert(handPile.Cards.Count == 0 && slySurvivor.Pile?.Type == PileType.Discard,
                        $"Suite 6b: Sly Survivor flung to Discard without NotImplementedException (hand={handPile.Cards.Count}, pile={slySurvivor.Pile?.Type})");
                    Assert(player.Creature.Block == 8,
                        $"Suite 6b: Player-turn Sly Survivor auto-played cleanly for 8 Block via BlockingPlayerChoiceContext (block={player.Creature.Block})");

                    // Enemy-side defensive guard in OnGearChangedAsync: must flush via CardPileCmd.Add without Sly auto-play.
                    state.CurrentSide = CombatSide.Enemy;
                    ResetCreatureBlock(player.Creature);
                    CardModel enemySideSlySurvivor = state.CreateCard<Survivor>(player);
                    enemySideSlySurvivor.AddKeyword(CardKeyword.Sly);
                    await CardPileCmd.Add(enemySideSlySurvivor, PileType.Hand, skipVisuals: true);

                    await fiend.OnGearChangedAsync(
                        ThingsBrakeFiend.MaxGear - 1,
                        ThingsBrakeFiend.MaxGear,
                        player,
                        playedCard: null,
                        new ThrowingPlayerChoiceContext());

                    Assert(handPile.Cards.Count == 0
                        && enemySideSlySurvivor.Pile?.Type == PileType.Discard
                        && player.Creature.Block == 0,
                        $"Suite 6b: Enemy-side OnGearChangedAsync flushed Sly Survivor cleanly without auto-play (hand={handPile.Cards.Count}, pile={enemySideSlySurvivor.Pile?.Type}, block={player.Creature.Block})");
                }
                finally
                {
                    choiceSyncProp.SetValue(RunManager.Instance, prevChoiceSync);
                    netServiceProp?.SetValue(RunManager.Instance, prevNetService);
                    DeactivateSyntheticCombat();
                }
            }
        }

        File.WriteAllText(Path.Combine(output, "checks.json"),
            JsonSerializer.Serialize(checks, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"ThingsBrakeFiend actions regression: PASS ({checks.Count} checks: static & Journey Train Elite routing, T1 Throttle Surge + card-to-gear, live Chain Whip 2->3 & Gear 5 Redline Lurch + intent snap, Emergency Brake 39 dmg + +1 permanent Str + Retained fling + Gear 0 + 1-turn self-Vulnerable + Repressurize, anti-turtle Pressure Stroke, A9+ 4P scaling, Sly Survivor safety OK)");
    }

    private async Task RenderBrakeFiendPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = BrakeFiendOutput(root, "preview");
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

        var (state, fiend) = BrakeFiendScenario(playerCount: 1, ascension: 0, seed: "bf-preview");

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

        // Mount REAL Intact Coastal Train background (`things_brake_fiend_encounter_background.tscn` -> NJourneyTrainBackground)!
        var bgScene = GD.Load<PackedScene>("res://scenes/backgrounds/things_brake_fiend_encounter/things_brake_fiend_encounter_background.tscn");
        var bg00Scene = GD.Load<PackedScene>("res://scenes/backgrounds/things_brake_fiend_encounter/layers/things_brake_fiend_encounter_bg_00_a.tscn");
        var fgScene = GD.Load<PackedScene>("res://scenes/backgrounds/things_brake_fiend_encounter/layers/things_brake_fiend_encounter_fg_a.tscn");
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

        var encScene = GD.Load<PackedScene>("res://scenes/encounters/things_brake_fiend_encounter.tscn").Instantiate<Control>();
        Vector2 fiendPos = encScene.GetNode<Marker2D>(ThingsBrakeFiendEncounter.BrakeFiendSlot).Position;
        encScene.QueueFree();

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var harmony = new Harmony("ThingsBrakeFiend.PreviewRender");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(BrakeFiendCreatureNode)));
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

            var fiendNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(fiendNc, fiend.Creature);
            var vis = GD.Load<PackedScene>("res://scenes/creature_visuals/brake_fiend.tscn").Instantiate<NCreatureVisuals>();
            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(fiendNc, vis);
            fiendNc.Position = fiendPos;
            fiendNc.ZIndex = 11;
            ActionRoom = null;
            nodes.Add(fiendNc);
            room.AddChild(fiendNc);

            for (int i = 0; i < 6; i++)
            {
                bg._Process(0.016);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            ActionRoom = room;
            refreshActors?.Invoke(bg, null);

            await StartBrakeFiendCombatAsync(state, fiend);
            ThingsTrainSpeedPower speed = fiend.Creature.GetPower<ThingsTrainSpeedPower>()!;

            var fiendDisplay = (NCreatureStateDisplay?)typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(fiendNc);
            if (fiendDisplay != null)
            {
                fiendDisplay.Modulate = Colors.White;
                refreshValues?.Invoke(fiendDisplay, null);
            }

            var fiendSprite = fiendNc.Visuals.GetNode<Node2D>("Visuals");
            fiendSprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            var fiendAnimState = fiendSprite.Call("get_animation_state").AsGodotObject()!;
            var fiendSkel = fiendSprite.Call("get_skeleton").AsGodotObject()!;

            void SetGaugeTrack(int gear, float mixDuration = 0.08f)
            {
                int clamped = Math.Clamp(gear, 0, ThingsBrakeFiend.MaxGear);
                using Variant gv = fiendAnimState.Call("set_animation", $"gauge_{clamped}", true, 1);
                gv.AsGodotObject()?.Call("set_mix_duration", mixDuration);
            }

            void PlayClip(string clip, bool loop, string? chainLoop = null, bool resetPose = false, int? gaugeGear = null, float mixDuration = 0.14f)
            {
                if (resetPose)
                {
                    fiendAnimState.Call("clear_tracks");
                    fiendSkel.Call("set_to_setup_pose");
                }
                using Variant ev = fiendAnimState.Call("set_animation", clip, loop, 0);
                var tr = ev.AsGodotObject()!;
                tr.Call("set_mix_duration", resetPose ? 0f : mixDuration);
                if (!loop && !string.IsNullOrEmpty(chainLoop))
                {
                    fiendAnimState.Call("add_animation", chainLoop, 0f, true, 0);
                }
                if (gaugeGear.HasValue)
                {
                    SetGaugeTrack(gaugeGear.Value, resetPose ? 0f : 0.08f);
                }
            }

            async Task SyncHudGearAsync(int gear)
            {
                await speed.SetGearDirectAsync(Choice, gear, triggerEmergencyFx: false);
                if (fiendDisplay != null)
                {
                    refreshValues?.Invoke(fiendDisplay, null);
                }
            }

            // Warm up at Gear 1 cruise so actor light shader, floor shadow, and chest speedometer needle settle cleanly
            bg.SetTrainSpeedGear(1, immediate: true);
            PlayClip("idle_loop", loop: true, resetPose: true, gaugeGear: 1);
            fiendSprite.Call("update_skeleton", 0.0001f);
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
            var cropRect = new Rect2I(320, 120, 1600, 900);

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
                    fiendSprite.Call("update_skeleton", stepDt);
                    bg._Process(dt);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using var full = viewport.GetTexture().GetImage();
                    onAfterDraw?.Invoke(t, full);
                    using var cropped = full.GetRegion(cropRect);
                    cropped.Resize(960, 540, Image.Interpolation.Lanczos);
                    string fname = $"frame_{globalFrame:D4}.png";
                    cropped.SavePng(Path.Combine(output, fname));
                    manifest.Add(new { frame = globalFrame, file = fname, segment = segId, label, t = Math.Round(t, 3) });
                    globalFrame++;
                }
            }

            // Phase 1 (0.0–1.5s): Gear 1 cruise (idle_loop + Track 1 gauge_1, SetTrainSpeedGear(1, immediate: true)) — capture full_cruise!
            bool savedCruise = false;
            bg.SetTrainSpeedGear(1, immediate: true);
            await StepSegment("cruise_gear1", "司闸鬼 · 1 档巡航待机（idle_loop + 胸口速度表 gauge_1）", 1.50f,
                onAfterDraw: (t, full) =>
                {
                    if (!savedCruise && t >= 0.50f)
                    {
                        savedCruise = true;
                        full.SavePng(Path.Combine(output, "full_cruise.png"));
                    }
                });

            // Phase 2 (1.5–3.0s): Gear 3 High-Speed Turbo (high_speed_idle_loop + Track 1 gauge_3 -> multi_attack spinning brake-wheel chain whip!)
            await SyncHudGearAsync(3);
            bg.SetTrainSpeedGear(3, immediate: true);
            PlayClip("high_speed_idle_loop", loop: true, gaugeGear: 3);
            await StepSegment("high_speed_gear3", "3 档高速疾驰 · high_speed_idle_loop + gauge_3（海面电杆提速！）", 0.55f);

            PlayClip("multi_attack", loop: false, chainLoop: "high_speed_idle_loop", gaugeGear: 3);
            await StepSegment("chain_whip", "链条抽打 · multi_attack（3 档屈肘重铁三连链鞭！）", 1.45f);

            // Phase 3 (3.0–5.0s): Gear 5 REDLINE ALARM (alert -> redline_idle_loop + Track 1 gauge_5, SetTrainSpeedGear(5, immediate: true) + SetDeterministicBrakeFx(0.65f, 0.0f)) — capture full_redline!
            await SyncHudGearAsync(5);
            bg.SetTrainSpeedGear(5, immediate: true);
            bg.SetDeterministicBrakeFx(0.65f, 0.0f);
            PlayClip("alert", loop: false, chainLoop: "redline_idle_loop", gaugeGear: 5);
            bool savedRedline = false;
            await StepSegment("redline_alarm", "5 档超速红线警报！alert -> redline_idle_loop + gauge_5 + 车厢猩红警灯", 2.00f,
                onAfterDraw: (t, full) =>
                {
                    if (!savedRedline && t >= 1.20f)
                    {
                        savedRedline = true;
                        full.SavePng(Path.Combine(output, "full_redline.png"));
                    }
                });

            // Phase 4 (5.0–7.2s): EMERGENCY BRAKE HALT (pull_brake + TriggerEmergencyBrakeFx() + live crimson flash + braking lurch + needle snapping to gauge_0 + speed screeching down to 0.06x!) — capture full_brake at exact lever slam (t = 0.54s)!
            PlayClip("pull_brake", loop: false, chainLoop: "idle_loop", gaugeGear: 5);
            bool triggeredBrakeSlam = false;
            bool savedBrake = false;
            await StepSegment("emergency_brake", "紧急急刹！pull_brake 拉杆砸落 + 猩红闪爆 + 车厢顿挫 + 指针归零 gauge_0 + 0.06x 骤停！", 2.20f,
                onTime: async t =>
                {
                    if (!triggeredBrakeSlam && t >= 0.54f)
                    {
                        triggeredBrakeSlam = true;
                        bg.SetDeterministicBrakeFx(-1.0f, 0.0f);
                        await SyncHudGearAsync(0);
                        if (!fiend.Creature.HasPower<VulnerablePower>())
                        {
                            await PowerCmd.Apply<VulnerablePower>(Choice, fiend.Creature, 1m, fiend.Creature, null);
                            if (fiendDisplay != null)
                            {
                                refreshValues?.Invoke(fiendDisplay, null);
                            }
                        }
                        SetGaugeTrack(0, mixDuration: 0f);
                        bg.TriggerEmergencyBrakeFx();
                    }
                },
                onAfterDraw: (t, full) =>
                {
                    if (!savedBrake && t >= 0.54f)
                    {
                        savedBrake = true;
                        full.SavePng(Path.Combine(output, "full_brake.png"));
                    }
                });

            // Phase 5 (7.2–8.8s): repressurize (Gear 0 -> 2, gauge_2)
            bg.SetDeterministicBrakeFx(-1.0f, 0.0f);
            PlayClip("repressurize", loop: false, chainLoop: "idle_loop", gaugeGear: 0);
            bool repressurized = false;
            await StepSegment("repressurize", "重新蓄压 · repressurize（车速 0 -> 2 档恢复，gauge_2）", 1.60f,
                onTime: async t =>
                {
                    if (!repressurized && t >= 0.52f)
                    {
                        repressurized = true;
                        if (fiend.Creature.GetPower<VulnerablePower>() is { } vuln)
                        {
                            await PowerCmd.Remove(vuln);
                        }
                        await SyncHudGearAsync(2);
                        SetGaugeTrack(2, mixDuration: 0.12f);
                        bg.SetTrainSpeedGear(2, immediate: false);
                    }
                });

            // Phase 6 (8.8–10.0s): attack (THROTTLE_SURGE_MOVE)
            PlayClip("attack", loop: false, chainLoop: "idle_loop", gaugeGear: 2);
            bool throttleBoosted = false;
            await StepSegment("throttle_surge", "油门突进 · attack（THROTTLE_SURGE_MOVE 挥砸叠甲提速）", 1.20f,
                onTime: async t =>
                {
                    if (!throttleBoosted && t >= 0.50f)
                    {
                        throttleBoosted = true;
                        await SyncHudGearAsync(3);
                        SetGaugeTrack(3, mixDuration: 0.10f);
                        bg.SetTrainSpeedGear(3, immediate: false);
                    }
                });

            // Phase 7 (10.0–11.2s): die (pressure collapse!)
            PlayClip("die", loop: false, chainLoop: null, gaugeGear: 3);
            bool pressureCollapsed = false;
            await StepSegment("die", "泄压解体 · die（气缸爆散倒地，速度表归零）", 1.20f,
                onTime: t =>
                {
                    if (!pressureCollapsed && t >= 0.20f)
                    {
                        pressureCollapsed = true;
                        SetGaugeTrack(0, mixDuration: 0.15f);
                        bg.SetTrainSpeedGear(0, immediate: false);
                    }
                    return Task.CompletedTask;
                });

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ThingsBrakeFiend preview render: PASS ({globalFrame} frames -> {output})");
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
