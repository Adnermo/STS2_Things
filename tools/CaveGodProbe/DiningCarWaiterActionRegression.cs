// Native headless duo gameplay regression + live lit-actor Godot 4.5.1 Intact Coastal Train preview renderer
// for ThingsDiningCart + ThingsDiningCarWaiter + 9 Coastal-Express Dish Cards + ThingsServiceCartPower + ThingsTableMannersPower + ThingsSkewerSpicePower + ThingsOysterAgilityPower (特快餐车与餐车侍者).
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
using MegaCrit.Sts2.Core.Models.CardPools;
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
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Cards;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static string DiningCarWaiterOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--dining-car-waiter-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/dining-car-waiter-actions", subdir);
    }

    private static bool DiningCarWaiterCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not (ThingsDiningCarWaiter or ThingsDiningCart)) return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static (CombatState state, ThingsDiningCart cart, ThingsDiningCarWaiter waiter) DiningCarWaiterScenario(
        int playerCount,
        int ascension = 0,
        string seed = "dining-car-waiter-probe")
    {
        var players = Enumerable.Range(1, playerCount)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);

        var encounter = (ThingsDiningCarWaiterEncounter)ModelDb.Encounter<ThingsDiningCarWaiterEncounter>().ToMutable();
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

        var cart = (ThingsDiningCart)ModelDb.Monster<ThingsDiningCart>().ToMutable();
        var cartCreature = room.CombatState.CreateCreature(cart, CombatSide.Enemy, ThingsDiningCarWaiterEncounter.CartSlot);
        room.CombatState.AddCreature(cartCreature);

        var waiter = (ThingsDiningCarWaiter)ModelDb.Monster<ThingsDiningCarWaiter>().ToMutable();
        var waiterCreature = room.CombatState.CreateCreature(waiter, CombatSide.Enemy, ThingsDiningCarWaiterEncounter.WaiterSlot);
        room.CombatState.AddCreature(waiterCreature);

        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, cart, waiter);
    }

    private static async Task StartDiningCarWaiterCombatAsync(
        CombatState state,
        ThingsDiningCart cart,
        ThingsDiningCarWaiter waiter)
    {
        foreach (MonsterModel m in new MonsterModel[] { cart, waiter })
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

    private static async Task ExecuteDiningCarWaiterTurnAsync(
        CombatState state,
        ThingsDiningCart cart,
        ThingsDiningCarWaiter waiter)
    {
        state.CurrentSide = CombatSide.Enemy;
        await Hook.BeforeSideTurnStart(state, CombatSide.Enemy, state.Enemies.ToArray());
        foreach (MonsterModel m in new MonsterModel[] { cart, waiter })
        {
            if (m.Creature.IsAlive && state.ContainsCreature(m.Creature))
            {
                await m.Creature.TakeTurn();
            }
        }
        await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, state.Enemies.ToArray());

        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        foreach (MonsterModel m in new MonsterModel[] { cart, waiter })
        {
            if (m.Creature.IsAlive && state.ContainsCreature(m.Creature))
            {
                m.RollMove(state.PlayerCreatures);
            }
        }
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
    }

    private static Task PlayDishCardAsync(CardModel card)
        => CardCmd.AutoPlay(new BlockingPlayerChoiceContext(), card, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);

    private async Task VerifyDiningCarWaiterActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = DiningCarWaiterOutput(root, "actions");
        Directory.CreateDirectory(output);

        var checks = new List<string>();
        void Assert(bool cond, string msg)
        {
            if (!cond) throw new InvalidOperationException("ASSERT FAILED: " + msg);
            checks.Add("OK: " + msg);
        }

        // 0. Static contracts: Duo Encounter, Cart + Waiter, 9 Dish Cards, 4 Powers, Scenes, Icons, Portraits
        var canonicalEnc = ModelDb.Encounter<ThingsDiningCarWaiterEncounter>();
        var canonicalCart = ModelDb.Monster<ThingsDiningCart>();
        var canonicalWaiter = ModelDb.Monster<ThingsDiningCarWaiter>();
        var canonicalServiceCart = ModelDb.Power<ThingsServiceCartPower>();
        var canonicalManners = ModelDb.Power<ThingsTableMannersPower>();
        var canonicalSpice = ModelDb.Power<ThingsSkewerSpicePower>();
        var canonicalOysterAgility = ModelDb.Power<ThingsOysterAgilityPower>();
        ThingsDiningDishCard[] canonicalDishes =
        [
            ModelDb.Card<ThingsSeaSaltBisque>(),
            ModelDb.Card<ThingsExpressVintage>(),
            ModelDb.Card<ThingsCaramelCustard>(),
            ModelDb.Card<ThingsCoalFiredSkewer>(),
            ModelDb.Card<ThingsEspressoShot>(),
            ModelDb.Card<ThingsIcedCitrusFizz>(),
            ModelDb.Card<ThingsCoastalOysters>(),
            ModelDb.Card<ThingsFlambeCrepe>(),
            ModelDb.Card<ThingsConductorsBento>(),
        ];

        Assert(canonicalEnc.RoomType == RoomType.Monster && !canonicalEnc.IsWeak, "Encounter is Act 3 Normal/Strong Monster room");
        Assert(canonicalEnc.HasScene && canonicalEnc.Slots.SequenceEqual([ThingsDiningCarWaiterEncounter.CartSlot, ThingsDiningCarWaiterEncounter.WaiterSlot]),
            "Encounter scene + duo slots ('cart', 'waiter')");
        Assert(canonicalEnc.AllPossibleMonsters.Contains(canonicalCart) && canonicalEnc.AllPossibleMonsters.Contains(canonicalWaiter),
            "Encounter AllPossibleMonsters contains ThingsDiningCart and ThingsDiningCarWaiter");
        Assert(canonicalWaiter.MinInitialHp == 180 && canonicalWaiter.MaxInitialHp == 190, "Waiter A0 HP range is 180-190");
        Assert(canonicalCart.MinInitialHp == 52 && canonicalCart.MaxInitialHp == 58, "Cart A0 HP range is 52-58");
        Assert(ThingsDiningCarWaiter.ComputeTabThreshold(1) == 4
            && ThingsDiningCarWaiter.ComputeTabThreshold(2) == 4
            && ThingsDiningCarWaiter.ComputeTabThreshold(3) == 7
            && ThingsDiningCarWaiter.ComputeTabThreshold(4) == 7
            && ThingsDiningCarWaiter.ComputeTabThreshold(5) == 10
            && ThingsDiningCarWaiter.ComputeTabThreshold(6) == 10
            && ThingsDiningCarWaiter.ComputeTabThreshold(7) == 13
            && ThingsDiningCarWaiter.ComputeTabThreshold(8) == 13,
            "ComputeTabThreshold follows calm * 3 + 1 (1P/2P:4, 3P/4P:7, 5P/6P:10, 7P/8P:13)");
        Assert(ThingsConductorsBento.WaiterHealAmount == 20
            && ThingsConductorsBento.ComputeScaledWaiterHeal(20m, 1) == 20m
            && ThingsConductorsBento.ComputeScaledWaiterHeal(20m, 2) == 30m
            && ThingsConductorsBento.ComputeScaledWaiterHeal(20m, 3) == 40m
            && ThingsConductorsBento.ComputeScaledWaiterHeal(20m, 4) == 50m
            && ThingsConductorsBento.ComputeScaledWaiterHeal(20m, 8) == 90m,
            "Conductor's Bento WaiterHeal scales gently (+50%/extra player: 1P:20, 2P:30, 3P:40, 4P:50, 8P:90)");
        Assert(Math.Abs(canonicalWaiter.HpBarSizeReduction - 84f) < 0.01f, "Waiter HpBarSizeReduction == 84f");
        Assert(Math.Abs(canonicalCart.HpBarSizeReduction - 68f) < 0.01f, "Cart HpBarSizeReduction == 68f");
        Assert(ResourceLoader.Exists("res://scenes/encounters/things_dining_car_waiter_encounter.tscn"), "Encounter .tscn exists");
        Assert(ResourceLoader.Exists("res://scenes/creature_visuals/dining_cart.tscn"), "Cart visuals .tscn exists");
        Assert(ResourceLoader.Exists("res://scenes/creature_visuals/dining_car_waiter.tscn"), "Waiter visuals .tscn exists");
        Assert(ResourceLoader.Exists("res://scenes/backgrounds/things_dining_car_waiter_encounter/things_dining_car_waiter_encounter_background.tscn"),
            "Custom intact train background .tscn exists");
        Assert(ResourceLoader.Exists("res://scenes/backgrounds/things_dining_car_waiter_encounter/layers/things_dining_car_waiter_encounter_bg_00_a.tscn"),
            "Custom train bg_00_a layer exists");
        Assert(ResourceLoader.Exists("res://scenes/backgrounds/things_dining_car_waiter_encounter/layers/things_dining_car_waiter_encounter_fg_a.tscn"),
            "Custom train fg_a layer exists");
        Assert(ResourceLoader.Exists(canonicalServiceCart.ResolvedBigIconPath), $"Service Cart big icon exists ({canonicalServiceCart.ResolvedBigIconPath})");
        Assert(ResourceLoader.Exists("res://images/atlases/power_atlas.sprites/things_service_cart_power.tres"), "Service Cart atlas .tres exists");
        Assert(ResourceLoader.Exists(canonicalManners.ResolvedBigIconPath), $"Table Manners big icon exists ({canonicalManners.ResolvedBigIconPath})");
        Assert(ResourceLoader.Exists("res://images/atlases/power_atlas.sprites/things_table_manners_power.tres"), "Table Manners atlas .tres exists");
        Assert(canonicalSpice.OriginModel == ModelDb.Card<ThingsCoalFiredSkewer>(), "ThingsSkewerSpicePower OriginModel points to ThingsCoalFiredSkewer");
        Assert(ResourceLoader.Exists(canonicalSpice.ResolvedBigIconPath), $"Skewer Spice big icon exists ({canonicalSpice.ResolvedBigIconPath})");
        Assert(ResourceLoader.Exists("res://images/atlases/power_atlas.sprites/things_skewer_spice_power.tres"), "Skewer Spice atlas .tres exists");
        Assert(canonicalOysterAgility.OriginModel == ModelDb.Card<ThingsCoastalOysters>(), "ThingsOysterAgilityPower OriginModel points to ThingsCoastalOysters");
        Assert(ResourceLoader.Exists(canonicalOysterAgility.ResolvedBigIconPath), $"Oyster Agility big icon exists ({canonicalOysterAgility.ResolvedBigIconPath})");
        Assert(ResourceLoader.Exists("res://images/atlases/power_atlas.sprites/things_oyster_agility_power.tres"), "Oyster Agility atlas .tres exists");

        foreach (ThingsDiningDishCard dish in canonicalDishes)
        {
            Assert(dish.Pool is TokenCardPool, $"{dish.Id.Entry} belongs to TokenCardPool");
            Assert(dish.EnergyCost.Canonical == 1 && dish.MaxUpgradeLevel == 0 && !dish.CanBeGeneratedInCombat,
                $"{dish.Id.Entry} is 1-cost non-upgradable non-generatable token");
            Assert(dish.CanonicalKeywords.Contains(CardKeyword.Exhaust) && dish.CanonicalKeywords.Contains(CardKeyword.Ethereal),
                $"{dish.Id.Entry} has Exhaust + Ethereal keywords");
            Assert(ResourceLoader.Exists(dish.PortraitPath), $"{dish.Id.Entry} portrait exists ({dish.PortraitPath})");
        }
        Assert(ModelDb.Card<ThingsCaramelCustard>().GainsBlock, "ThingsCaramelCustard sets GainsBlock = true");
        Assert(ModelDb.Card<ThingsFlambeCrepe>().Type == CardType.Attack && ModelDb.Card<ThingsFlambeCrepe>().TargetType == TargetType.AllEnemies,
            "ThingsFlambeCrepe is Attack targeting AllEnemies");

        // 1. Intact Cart: Turn 1 WARM_PLATTER + OPENING_SERVICE + Live Etiquette Downgrade + Alternating Polite Moves
        {
            var (state, cart, waiter) = DiningCarWaiterScenario(playerCount: 1, ascension: 0, seed: "dcw-polite-flow");
            var player = state.Players[0];
            try
            {
                await StartDiningCarWaiterCombatAsync(state, cart, waiter);

                Assert(cart.Creature.HasPower<MinionPower>() && cart.Creature.HasPower<ThingsServiceCartPower>(),
                    "Cart starts with MinionPower and ThingsServiceCartPower");
                Assert(cart.NextMove?.Id == ThingsDiningCart.WarmPlatterMoveId,
                    "Cart Turn 1 intent is WARM_PLATTER_MOVE");
                Assert(waiter.CanServeDishes && waiter.HasLivingDiningCart && !waiter.CartDestroyed,
                    "Waiter CanServeDishes == true while Cart stands");

                ThingsTableMannersPower? manners = waiter.Creature.GetPower<ThingsTableMannersPower>();
                Assert(manners != null && manners.Amount == 4 && manners.DisplayAmount == 4 && !manners.BillPending,
                    "Turn 1 starts with Table Manners at 4 stacks (1P threshold)");
                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.OpeningServiceMoveId && !waiter.IsOutraged,
                    "Turn 1 intent is OPENING_SERVICE_MOVE and calm");

                // Execute Enemy Turn 1: Cart WARM_PLATTER (+6 Waiter Block, +5 Cart Block) + Waiter OPENING_SERVICE (15 dmg + 9 Block + 2 DISTINCT dishes)!
                await ExecuteDiningCarWaiterTurnAsync(state, cart, waiter);
                Assert(player.Creature.CurrentHp == 1000 - 15, $"Turn 1 OPENING_SERVICE dealt 15 dmg (HP={player.Creature.CurrentHp})");
                Assert(cart.Creature.Block == 5, $"Turn 1 Cart WARM_PLATTER gained 5 self Block (Block={cart.Creature.Block})");
                Assert(waiter.Creature.Block == 6 + 9,
                    $"Turn 1 Waiter received 6 Cart Block + 9 OPENING_SERVICE Block = 15 (Block={waiter.Creature.Block})");
                List<ThingsDiningDishCard> t1Dishes = PileType.Hand.GetPile(player).Cards.OfType<ThingsDiningDishCard>().ToList();
                Assert(t1Dishes.Count == 2 && t1Dishes[0].GetType() != t1Dishes[1].GetType(),
                    $"Turn 1 served 2 DISTINCT dish cards ({string.Join(", ", t1Dishes.Select(d => d.GetType().Name))})");
                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.ScaldingOutrageMoveId && waiter.IsOutraged,
                    "Turn 2 rolls SCALDING_OUTRAGE_MOVE (IsOutraged == true)");
                Assert(cart.NextMove?.Id == ThingsDiningCart.WarmPlatterMoveId,
                    "Turn 2 Cart continues WARM_PLATTER_MOVE");

                // Live Etiquette Downgrade on Turn 2: Play 1 Dish -> Tab 4->3, calms down immediately to SERVE_NEXT_COURSE_MOVE!
                await PlayDishCardAsync(t1Dishes[0]);
                Assert(manners!.Amount == 3 && manners.DisplayAmount == 3 && !manners.BillPending,
                    $"Playing 1st Dish decremented Tab 4 -> {manners.Amount}");
                Assert(manners.DishesEatenThisTurn == 1, "DishesEatenThisTurn == 1 after tasting 1 dish");
                Assert(!waiter.IsOutraged && waiter.NextMove?.Id == ThingsDiningCarWaiter.ServeNextCourseMoveId,
                    $"Live downgrade swapped intent immediately to SERVE_NEXT_COURSE_MOVE (got {waiter.NextMove?.Id})");
                Assert(PileType.Exhaust.GetPile(player).Cards.Contains(t1Dishes[0]), "Played Dish card moved to Exhaust pile");

                // Execute Enemy Turn 2 (Cart +6/+5 Block, Waiter SERVE_NEXT_COURSE 15 dmg + 8 Block + 2 fresh distinct dishes!)
                if (player.Creature.GetPower<VulnerablePower>() is { } vuln) await PowerCmd.Remove(vuln);
                if (player.Creature.Block > 0) await CreatureCmd.LoseBlock(Choice, player.Creature, player.Creature.Block, null);
                int hpBeforeT2 = player.Creature.CurrentHp;
                int waiterBlockBeforeT2 = waiter.Creature.Block;
                int cartBlockBeforeT2 = cart.Creature.Block;
                int dishesBeforeT2 = PileType.Hand.GetPile(player).Cards.OfType<ThingsDiningDishCard>().Count();
                await ExecuteDiningCarWaiterTurnAsync(state, cart, waiter);
                Assert(hpBeforeT2 - player.Creature.CurrentHp == 15,
                    $"Turn 2 SERVE_NEXT_COURSE dealt exact 15 dmg (lost {hpBeforeT2 - player.Creature.CurrentHp})");
                Assert(waiter.Creature.Block - waiterBlockBeforeT2 == 6 + 8,
                    $"Turn 2 Waiter gained 6 Cart + 8 SERVE_NEXT_COURSE = 14 Block (gained {waiter.Creature.Block - waiterBlockBeforeT2})");
                Assert(cart.Creature.Block - cartBlockBeforeT2 == 5,
                    $"Turn 2 Cart gained 5 SelfBlock (gained {cart.Creature.Block - cartBlockBeforeT2})");
                List<ThingsDiningDishCard> t2Dishes = PileType.Hand.GetPile(player).Cards.OfType<ThingsDiningDishCard>().ToList();
                Assert(t2Dishes.Count == dishesBeforeT2 + 2, $"Turn 2 served 2 more dishes (now {t2Dishes.Count} in Hand)");
                Assert(manners.DishesEatenThisTurn == 0, "Turn 3 player turn start reset DishesEatenThisTurn to 0");
                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.ScaldingOutrageMoveId && waiter.IsOutraged,
                    "Turn 3 rolls SCALDING_OUTRAGE_MOVE again");

                // Live Etiquette Downgrade on Turn 3 (odd polite cycle): Play 1 Dish -> Tab 3->2, swaps to TEA_REFILL_MOVE (11x2)!
                await PlayDishCardAsync(t2Dishes[0]);
                Assert(manners.Amount == 2 && !waiter.IsOutraged && waiter.NextMove?.Id == ThingsDiningCarWaiter.TeaRefillMoveId,
                    $"Turn 3 live downgrade swapped to odd-cycle TEA_REFILL_MOVE (Tab={manners.Amount}, move={waiter.NextMove?.Id})");
                Assert(waiter.NextMove!.Intents.OfType<MultiAttackIntent>().Any(i => i.Repeats == 2),
                    "TEA_REFILL_MOVE advertises 2-hit MultiAttackIntent");

                if (player.Creature.GetPower<VulnerablePower>() is { } vuln2) await PowerCmd.Remove(vuln2);
                if (player.Creature.Block > 0) await CreatureCmd.LoseBlock(Choice, player.Creature, player.Creature.Block, null);
                int hpBeforeT3 = player.Creature.CurrentHp;
                await ExecuteDiningCarWaiterTurnAsync(state, cart, waiter);
                Assert(hpBeforeT3 - player.Creature.CurrentHp == 22,
                    $"Turn 3 TEA_REFILL dealt 11x2 = 22 dmg (lost {hpBeforeT3 - player.Creature.CurrentHp})");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // 2. All 4 Dish Card Effects Verified Individually
        {
            var (state, cart, waiter) = DiningCarWaiterScenario(playerCount: 1, ascension: 0, seed: "dcw-all-dishes");
            var player = state.Players[0];
            try
            {
                await StartDiningCarWaiterCombatAsync(state, cart, waiter);

                // (a) ThingsSeaSaltBisque: +2 cards drawn, +1 Vulnerable
                await CardPileCmd.AddToCombatAndPreview<ThingsSeaSaltBisque>(player.Creature, PileType.Hand, 1, null);
                ThingsSeaSaltBisque bisque = PileType.Hand.GetPile(player).Cards.OfType<ThingsSeaSaltBisque>().Single();
                int handBeforeBisque = PileType.Hand.GetPile(player).Cards.Count;
                await PlayDishCardAsync(bisque);
                Assert(PileType.Hand.GetPile(player).Cards.Count == handBeforeBisque - 1 + 2,
                    "ThingsSeaSaltBisque drew +2 cards");
                Assert(player.Creature.GetPowerAmount<VulnerablePower>() == 1,
                    "ThingsSeaSaltBisque applied +1 VulnerablePower");
                Assert(PileType.Exhaust.GetPile(player).Cards.Contains(bisque), "ThingsSeaSaltBisque exhausted");

                // (b) ThingsExpressVintage: +1 Energy, discards 1 random OTHER card from Hand
                await CardPileCmd.AddToCombatAndPreview<ThingsExpressVintage>(player.Creature, PileType.Hand, 1, null);
                ThingsExpressVintage vintage = PileType.Hand.GetPile(player).Cards.OfType<ThingsExpressVintage>().Single();
                int energyBefore = player.PlayerCombatState!.Energy;
                int handBeforeVintage = PileType.Hand.GetPile(player).Cards.Count;
                int discardBeforeVintage = PileType.Discard.GetPile(player).Cards.Count;
                Assert(handBeforeVintage >= 2, "Hand has at least 1 other card before Express Vintage");
                await PlayDishCardAsync(vintage);
                Assert(player.PlayerCombatState.Energy == energyBefore + 1,
                    $"ThingsExpressVintage granted +1 Energy ({energyBefore} -> {player.PlayerCombatState.Energy})");
                Assert(PileType.Discard.GetPile(player).Cards.Count == discardBeforeVintage + 1,
                    "ThingsExpressVintage discarded exact 1 random other card to Discard");
                Assert(PileType.Hand.GetPile(player).Cards.Count == handBeforeVintage - 2,
                    "Hand decreased by 2 (1 Vintage exhausted + 1 other discarded)");
                Assert(PileType.Exhaust.GetPile(player).Cards.Contains(vintage), "ThingsExpressVintage exhausted");

                // (c) ThingsCaramelCustard: +10 Block, +1 Weak
                await CardPileCmd.AddToCombatAndPreview<ThingsCaramelCustard>(player.Creature, PileType.Hand, 1, null);
                ThingsCaramelCustard custard = PileType.Hand.GetPile(player).Cards.OfType<ThingsCaramelCustard>().Single();
                int blockBefore = player.Creature.Block;
                await PlayDishCardAsync(custard);
                Assert(player.Creature.Block == blockBefore + 10,
                    $"ThingsCaramelCustard granted +10 Block ({blockBefore} -> {player.Creature.Block})");
                Assert(player.Creature.GetPowerAmount<WeakPower>() == 1,
                    "ThingsCaramelCustard applied +1 WeakPower");
                Assert(PileType.Exhaust.GetPile(player).Cards.Contains(custard), "ThingsCaramelCustard exhausted");

                // (d) ThingsCoalFiredSkewer: +3 temp Strength (ThingsSkewerSpicePower), -3 unblockable HP (ignores Custard's 10 Block!)
                await CardPileCmd.AddToCombatAndPreview<ThingsCoalFiredSkewer>(player.Creature, PileType.Hand, 1, null);
                ThingsCoalFiredSkewer skewer = PileType.Hand.GetPile(player).Cards.OfType<ThingsCoalFiredSkewer>().Single();
                int hpBeforeSkewer = player.Creature.CurrentHp;
                int blockBeforeSkewer = player.Creature.Block;
                Assert(blockBeforeSkewer >= 10, "Player has Block before Coal-Fired Skewer to prove unblockable HP loss");
                await PlayDishCardAsync(skewer);
                Assert(player.Creature.GetPowerAmount<StrengthPower>() == 3
                    && player.Creature.GetPowerAmount<ThingsSkewerSpicePower>() == 3,
                    "ThingsCoalFiredSkewer granted +3 Strength via ThingsSkewerSpicePower");
                Assert(player.Creature.CurrentHp == hpBeforeSkewer - 3 && player.Creature.Block == blockBeforeSkewer,
                    $"ThingsCoalFiredSkewer dealt 3 unblockable HP loss (HP {hpBeforeSkewer}->{player.Creature.CurrentHp}, Block kept at {player.Creature.Block})");
                Assert(PileType.Exhaust.GetPile(player).Cards.Contains(skewer), "ThingsCoalFiredSkewer exhausted");

                // End player turn -> ThingsSkewerSpicePower reverts temporary +3 Strength back to 0!
                await Hook.AfterSideTurnEnd(state, CombatSide.Player, state.PlayerCreatures);
                Assert(player.Creature.GetPowerAmount<StrengthPower>() == 0 && !player.Creature.HasPower<ThingsSkewerSpicePower>(),
                    "ThingsSkewerSpicePower cleanly reverted +3 temporary Strength at end of player turn");

                // (e) ThingsEspressoShot (#1): 1-cost, +2 Energy, applies NoDrawPower (blocks drawing additional cards this turn)
                await CardPileCmd.AddToCombatAndPreview<ThingsEspressoShot>(player.Creature, PileType.Hand, 1, null);
                ThingsEspressoShot espresso = PileType.Hand.GetPile(player).Cards.OfType<ThingsEspressoShot>().Single();
                Assert(espresso.EnergyCost.GetWithModifiers(CostModifiers.All) == 1, "ThingsEspressoShot resolves to 1 Energy cost");
                int energyBeforeEspresso = player.PlayerCombatState.Energy;
                await PlayDishCardAsync(espresso);
                Assert(player.PlayerCombatState.Energy == energyBeforeEspresso + 2,
                    $"ThingsEspressoShot granted +2 Energy ({energyBeforeEspresso} -> {player.PlayerCombatState.Energy})");
                Assert(player.Creature.HasPower<NoDrawPower>(), "ThingsEspressoShot applied NoDrawPower");
                int handBeforeBlockedDraw = PileType.Hand.GetPile(player).Cards.Count;
                await CardPileCmd.Draw(Choice, 2, player);
                Assert(PileType.Hand.GetPile(player).Cards.Count == handBeforeBlockedDraw,
                    "NoDrawPower from ThingsEspressoShot blocked drawing additional cards this turn");
                Assert(PileType.Exhaust.GetPile(player).Cards.Contains(espresso), "ThingsEspressoShot exhausted");
                await Hook.AfterSideTurnEnd(state, CombatSide.Player, state.PlayerCreatures);
                Assert(!player.Creature.HasPower<NoDrawPower>(), "NoDrawPower cleared cleanly at end of turn");

                // (f) ThingsIcedCitrusFizz (#2): 1-cost, +1 ArtifactPower, sets 1 random other playable-cost card in Hand to cost 3 this turn!
                await CardPileCmd.Draw(Choice, 2, player);
                await CardPileCmd.AddToCombatAndPreview<ThingsIcedCitrusFizz>(player.Creature, PileType.Hand, 1, null);
                ThingsIcedCitrusFizz fizz = PileType.Hand.GetPile(player).Cards.OfType<ThingsIcedCitrusFizz>().Single();
                List<CardModel> otherCardsBeforeFizz = PileType.Hand.GetPile(player).Cards
                    .Where(c => c != fizz && !c.EnergyCost.CostsX && c.EnergyCost.Canonical >= 0)
                    .ToList();
                Assert(otherCardsBeforeFizz.Count >= 1, "At least 1 other playable-cost card in Hand before Iced Citrus Fizz");
                Assert(otherCardsBeforeFizz.All(c => c.EnergyCost.GetWithModifiers(CostModifiers.All) != 3),
                    "Other cards in Hand start with cost != 3 before Iced Citrus Fizz");
                await PlayDishCardAsync(fizz);
                Assert(player.Creature.GetPowerAmount<ArtifactPower>() == 1,
                    "ThingsIcedCitrusFizz granted +1 ArtifactPower");
                List<CardModel> cost3Cards = otherCardsBeforeFizz
                    .Where(c => c.EnergyCost.GetWithModifiers(CostModifiers.All) == 3)
                    .ToList();
                Assert(cost3Cards.Count == 1,
                    $"ThingsIcedCitrusFizz set exact 1 random other Hand card to cost 3 (matched={cost3Cards.Count})");
                Assert(PileType.Exhaust.GetPile(player).Cards.Contains(fizz), "ThingsIcedCitrusFizz exhausted");

                // (g) ThingsCoastalOysters (#4): +3 temp Dexterity (ThingsOysterAgilityPower) AND permanent -1 Dexterity!
                // First verify Artifact synergy (Artifact blocks -1 permanent Dexterity while keeping +3 temp Dexterity), then test without Artifact!
                await CardPileCmd.AddToCombatAndPreview<ThingsCoastalOysters>(player.Creature, PileType.Hand, 1, null);
                ThingsCoastalOysters oystersWithArt = PileType.Hand.GetPile(player).Cards.OfType<ThingsCoastalOysters>().Single();
                await PlayDishCardAsync(oystersWithArt);
                Assert(player.Creature.GetPowerAmount<ArtifactPower>() == 0,
                    "Artifact consumed blocking Coastal Oysters' permanent -1 Dexterity debuff");
                Assert(player.Creature.GetPowerAmount<DexterityPower>() == 3
                    && player.Creature.GetPowerAmount<ThingsOysterAgilityPower>() == 3,
                    "With Artifact, Coastal Oysters yielded full +3 temporary Dexterity");
                await Hook.AfterSideTurnEnd(state, CombatSide.Player, state.PlayerCreatures);
                Assert(player.Creature.GetPowerAmount<DexterityPower>() == 0 && !player.Creature.HasPower<ThingsOysterAgilityPower>(),
                    "ThingsOysterAgilityPower cleanly reverted +3 temporary Dexterity at turn end");

                await CardPileCmd.AddToCombatAndPreview<ThingsCoastalOysters>(player.Creature, PileType.Hand, 1, null);
                ThingsCoastalOysters oysters = PileType.Hand.GetPile(player).Cards.OfType<ThingsCoastalOysters>().Single();
                await PlayDishCardAsync(oysters);
                Assert(player.Creature.GetPowerAmount<ThingsOysterAgilityPower>() == 3
                    && player.Creature.GetPowerAmount<DexterityPower>() == 2,
                    $"ThingsCoastalOysters granted +3 temp Dex and -1 permanent Dex = +2 net this turn (Dex={player.Creature.GetPowerAmount<DexterityPower>()})");
                Assert(PileType.Exhaust.GetPile(player).Cards.Contains(oysters), "ThingsCoastalOysters exhausted");
                await Hook.AfterSideTurnEnd(state, CombatSide.Player, state.PlayerCreatures);
                Assert(!player.Creature.HasPower<ThingsOysterAgilityPower>() && player.Creature.GetPowerAmount<DexterityPower>() == -1,
                    $"After turn end, ThingsCoastalOysters leaves exact -1 permanent Dexterity (Dex={player.Creature.GetPowerAmount<DexterityPower>()})");

                // (h) ThingsFlambeCrepe (#5): deals 12 damage to ALL living enemies (Cart + Waiter!) and adds 1 Burn to Hand!
                if (player.Creature.GetPower<WeakPower>() is { } weakBeforeCrepe) await PowerCmd.Remove(weakBeforeCrepe);
                if (cart.Creature.Block > 0) await CreatureCmd.LoseBlock(Choice, cart.Creature, cart.Creature.Block, null);
                if (waiter.Creature.Block > 0) await CreatureCmd.LoseBlock(Choice, waiter.Creature, waiter.Creature.Block, null);
                int cartHpBeforeCrepe = cart.Creature.CurrentHp;
                int waiterHpBeforeCrepe = waiter.Creature.CurrentHp;
                int burnsBeforeCrepe = PileType.Hand.GetPile(player).Cards.OfType<Burn>().Count();
                await CardPileCmd.AddToCombatAndPreview<ThingsFlambeCrepe>(player.Creature, PileType.Hand, 1, null);
                ThingsFlambeCrepe crepe = PileType.Hand.GetPile(player).Cards.OfType<ThingsFlambeCrepe>().Single();
                await PlayDishCardAsync(crepe);
                Assert(cartHpBeforeCrepe - cart.Creature.CurrentHp == 12 && waiterHpBeforeCrepe - waiter.Creature.CurrentHp == 12,
                    $"ThingsFlambeCrepe dealt 12 AOE damage to BOTH Cart ({cartHpBeforeCrepe}->{cart.Creature.CurrentHp}) and Waiter ({waiterHpBeforeCrepe}->{waiter.Creature.CurrentHp})");
                Assert(PileType.Hand.GetPile(player).Cards.OfType<Burn>().Count() == burnsBeforeCrepe + 1,
                    "ThingsFlambeCrepe added 1 Burn directly into Hand");
                Assert(PileType.Exhaust.GetPile(player).Cards.Contains(crepe), "ThingsFlambeCrepe exhausted");

                // (i) ThingsConductorsBento (#6): heals player for 5 HP AND heals living Dining Car Waiter for 20 HP (not Cart)!
                player.Creature.SetCurrentHpInternal(player.Creature.MaxHp - 20);
                await DamageCmd.Attack(50m).FromCard(crepe, null).Targeting(waiter.Creature).Execute(Choice);
                int playerHpBeforeBento = player.Creature.CurrentHp;
                int waiterHpBeforeBento = waiter.Creature.CurrentHp;
                int cartHpBeforeBento = cart.Creature.CurrentHp;
                Assert(playerHpBeforeBento <= player.Creature.MaxHp - 5, "Player is missing at least 5 HP before Conductor's Bento");
                Assert(waiterHpBeforeBento <= waiter.Creature.MaxHp - 20, "Waiter is missing at least 20 HP before Conductor's Bento");
                LocManager.Initialize();
                await CardPileCmd.AddToCombatAndPreview<ThingsConductorsBento>(player.Creature, PileType.Hand, 1, null);
                ThingsConductorsBento bento = PileType.Hand.GetPile(player).Cards.OfType<ThingsConductorsBento>().Single();
                string bento1pDesc = bento.GetDescriptionForPile(PileType.Hand);
                Assert(bento1pDesc.Contains("20", StringComparison.Ordinal) && !bento1pDesc.Contains("{WaiterHeal}", StringComparison.Ordinal),
                    $"1P ThingsConductorsBento resolves live WaiterHeal=20: {bento1pDesc}");
                await PlayDishCardAsync(bento);
                Assert(player.Creature.CurrentHp == playerHpBeforeBento + 5,
                    $"ThingsConductorsBento healed player for +5 HP ({playerHpBeforeBento} -> {player.Creature.CurrentHp})");
                Assert(waiter.Creature.CurrentHp == waiterHpBeforeBento + 20,
                    $"ThingsConductorsBento healed Waiter for +20 HP ({waiterHpBeforeBento} -> {waiter.Creature.CurrentHp})");
                Assert(cart.Creature.CurrentHp == cartHpBeforeBento,
                    "ThingsConductorsBento did NOT heal the Dining Cart");
                Assert(PileType.Exhaust.GetPile(player).Cards.Contains(bento), "ThingsConductorsBento exhausted");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // 2b. 9-Dish Serving Pool Coverage: verify Waiter always deals 2 DISTINCT dishes and covers all 9 dishes
        {
            HashSet<Type> observedDishes = [];
            for (int sample = 0; sample < 30; sample++)
            {
                var (sState, sCart, sWaiter) = DiningCarWaiterScenario(playerCount: 1, ascension: 0, seed: $"dcw-menu-pool-{sample}");
                try
                {
                    await StartDiningCarWaiterCombatAsync(sState, sCart, sWaiter);
                    await ExecuteDiningCarWaiterTurnAsync(sState, sCart, sWaiter);
                    List<ThingsDiningDishCard> served = PileType.Hand.GetPile(sState.Players[0]).Cards.OfType<ThingsDiningDishCard>().ToList();
                    Assert(served.Count == 2 && served[0].GetType() != served[1].GetType(),
                        $"Menu sample {sample} served 2 distinct dishes");
                    foreach (ThingsDiningDishCard d in served)
                        observedDishes.Add(d.GetType());
                }
                finally
                {
                    DeactivateSyntheticCombat();
                }
            }
            Assert(observedDishes.Count == 9,
                $"Waiter 9-dish menu served ALL 9 distinct dish types across 30 samples (observed={observedDishes.Count})");
        }

        // 3. Outrage Path (Intact Cart, eating 0 dishes on Turn 2 -> SCALDING_OUTRAGE_MOVE: 24 dmg + 2 Weak + +2 Str + 2 fresh dishes!)
        {
            var (state, cart, waiter) = DiningCarWaiterScenario(playerCount: 1, ascension: 0, seed: "dcw-outrage-path");
            var player = state.Players[0];
            try
            {
                await StartDiningCarWaiterCombatAsync(state, cart, waiter);
                await ExecuteDiningCarWaiterTurnAsync(state, cart, waiter); // Turn 1 Opening Service -> Turn 2 Outrage

                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.ScaldingOutrageMoveId && waiter.IsOutraged,
                    "Outrage Path: Turn 2 starts outraged");

                int hpBefore = player.Creature.CurrentHp;
                int dishesBefore = PileType.Hand.GetPile(player).Cards.OfType<ThingsDiningDishCard>().Count();
                await ExecuteDiningCarWaiterTurnAsync(state, cart, waiter); // Eat 0 dishes!

                Assert(hpBefore - player.Creature.CurrentHp == 24,
                    $"Outrage Path: SCALDING_OUTRAGE dealt 24 dmg (lost {hpBefore - player.Creature.CurrentHp})");
                Assert(player.Creature.GetPowerAmount<WeakPower>() == 2,
                    "Outrage Path: applied 2 Weak to player");
                Assert(waiter.Creature.GetPowerAmount<StrengthPower>() == 2,
                    "Outrage Path: granted +2 Strength to Waiter");
                Assert(PileType.Hand.GetPile(player).Cards.OfType<ThingsDiningDishCard>().Count() == dishesBefore + 2,
                    "Outrage Path: still served 2 fresh distinct dishes while Cart stands");
                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.ScaldingOutrageMoveId && waiter.IsOutraged,
                    "Outrage Path: remains on SCALDING_OUTRAGE_MOVE for Turn 3");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // 4. Bill Threshold Path (Intact Cart, eating 4 dishes in 1P -> snaps LIVE to PRESENT_THE_BILL_MOVE: 28 dmg + 12 Block + Tab resets to 4!)
        {
            var (state, cart, waiter) = DiningCarWaiterScenario(playerCount: 1, ascension: 0, seed: "dcw-bill-path");
            var player = state.Players[0];
            try
            {
                await StartDiningCarWaiterCombatAsync(state, cart, waiter);
                ThingsTableMannersPower manners = waiter.Creature.GetPower<ThingsTableMannersPower>()!;

                await ExecuteDiningCarWaiterTurnAsync(state, cart, waiter); // Turn 1 -> 2 dishes in Hand
                await CardPileCmd.AddToCombatAndPreview<ThingsCaramelCustard>(player.Creature, PileType.Hand, 2, null);

                List<ThingsDiningDishCard> fourDishes = PileType.Hand.GetPile(player).Cards
                    .OfType<ThingsDiningDishCard>()
                    .OrderBy(d => d is ThingsExpressVintage ? 1 : 0)
                    .Take(4)
                    .ToList();
                Assert(fourDishes.Count == 4, "Bill Path: 4 dishes available in Hand");

                await PlayDishCardAsync(fourDishes[0]); // 4 -> 3
                await PlayDishCardAsync(fourDishes[1]); // 3 -> 2
                await PlayDishCardAsync(fourDishes[2]); // 2 -> 1
                Assert(manners.Amount == 1 && manners.DisplayAmount == 1 && !manners.BillPending,
                    "Bill Path: after 3 dishes, Tab is at 1 remaining and BillPending == false");
                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.ServeNextCourseMoveId,
                    "Bill Path: after 3 dishes, Waiter is still on polite SERVE_NEXT_COURSE_MOVE");

                // 4th dish -> IMMEDIATELY triggers PRESENT_THE_BILL_MOVE!
                await PlayDishCardAsync(fourDishes[3]);
                Assert(manners.BillPending && manners.DisplayAmount == 0 && waiter.Creature.HasPower<ThingsTableMannersPower>(),
                    "Bill Path: 4th dish triggered BillPending=true, DisplayAmount=0, power retained on Waiter");
                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.PresentTheBillMoveId,
                    $"Bill Path: intent snapped IMMEDIATELY to PRESENT_THE_BILL_MOVE (got {waiter.NextMove?.Id})");

                // Clear block & Vulnerable before resolving Bill so exact 28 dmg is verified
                if (player.Creature.GetPower<VulnerablePower>() is { } vuln) await PowerCmd.Remove(vuln);
                if (player.Creature.Block > 0) await CreatureCmd.LoseBlock(Choice, player.Creature, player.Creature.Block, null);
                int hpBeforeBill = player.Creature.CurrentHp;
                int waiterBlockBeforeBill = waiter.Creature.Block;
                int dishesBeforeBill = PileType.Hand.GetPile(player).Cards.OfType<ThingsDiningDishCard>().Count();

                await ExecuteDiningCarWaiterTurnAsync(state, cart, waiter);
                Assert(hpBeforeBill - player.Creature.CurrentHp == 28,
                    $"Bill Path: PRESENT_THE_BILL dealt exact 28 dmg (lost {hpBeforeBill - player.Creature.CurrentHp})");
                Assert(waiter.Creature.Block - waiterBlockBeforeBill == 6 + 12,
                    $"Bill Path: Waiter gained 6 Cart + 12 PRESENT_THE_BILL = 18 Block (gained {waiter.Creature.Block - waiterBlockBeforeBill})");
                Assert(!manners.BillPending && manners.Amount == 4 && manners.DisplayAmount == 4,
                    $"Bill Path: Table Manners cleanly reset back to 4 (Amount={manners.Amount}, Display={manners.DisplayAmount})");
                Assert(PileType.Hand.GetPile(player).Cards.OfType<ThingsDiningDishCard>().Count() == dishesBeforeBill + 2,
                    "Bill Path: PRESENT_THE_BILL served 2 fresh distinct dishes");
                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.ScaldingOutrageMoveId,
                    "Bill Path: next turn rolls SCALDING_OUTRAGE_MOVE");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // 5. A9+ Ascension Scaling + 4-Player Coop (Tab threshold = calm(2) * 3 + 1 = 7; RequiredDishesToCalm = 2; Cart 8/6 Block; all 4 players receive 2 distinct dishes each!)
        {
            var (state, cart, waiter) = DiningCarWaiterScenario(playerCount: 4, ascension: 9, seed: "dcw-a9-4p");
            try
            {
                await StartDiningCarWaiterCombatAsync(state, cart, waiter);

                Assert(waiter.MinInitialHp == 196 && waiter.MaxInitialHp == 206, "A9+ Waiter HP range is 196-206");
                Assert(cart.MinInitialHp == 58 && cart.MaxInitialHp == 64, "A9+ Cart HP range is 58-64");
                Assert(cart.WaiterBlock == 8 && cart.SelfBlock == 6, "A9+ Cart WARM_PLATTER grants 8 Waiter Block / 6 Self Block");
                Assert(waiter.OpeningDamage == 18 && waiter.OpeningBlock == 12
                    && waiter.OutrageDamage == 28 && waiter.CartShatteredDamage == 27
                    && waiter.NextCourseDamage == 18 && waiter.NextCourseBlock == 10
                    && waiter.TeaRefillDamage == 12 && waiter.BillDamage == 33 && waiter.BillBlock == 15
                    && waiter.CartlessSlamDamage == 22 && waiter.CartlessSlamBlock == 10,
                    "A9+ Waiter damage/block scaling matches 18/12, 28, 27, 18/10, 12x2, 33/15, 22/10");

                ThingsTableMannersPower manners = waiter.Creature.GetPower<ThingsTableMannersPower>()!;
                Assert(manners.Amount == 7 && manners.DisplayAmount == 7 && manners.RequiredDishesToCalm == 2,
                    $"4P Coop Table Manners threshold == calm(2) * 3 + 1 = 7, RequiredDishesToCalm == 2 (got Amount={manners.Amount}, Calm={manners.RequiredDishesToCalm})");

                await ExecuteDiningCarWaiterTurnAsync(state, cart, waiter); // Turn 1 Cart +8/+6 Block (native 4P scaled!) + Waiter serves 2 distinct dishes to ALL 4 players!
                Assert(cart.Creature.Block >= 6 && waiter.Creature.Block >= 20 && waiter.Creature.Block > cart.Creature.Block * 2,
                    $"A9+ 4P Coop Turn 1 Block scaled cleanly: Cart={cart.Creature.Block}, Waiter={waiter.Creature.Block}");
                foreach (Player p in state.Players)
                {
                    List<ThingsDiningDishCard> pDishes = PileType.Hand.GetPile(p).Cards.OfType<ThingsDiningDishCard>().ToList();
                    Assert(pDishes.Count == 2 && pDishes[0].GetType() != pDishes[1].GetType(),
                        $"4P Coop player {p.NetId} received 2 DISTINCT dishes ({string.Join(", ", pDishes.Select(d => d.GetType().Name))})");
                }

                // Eat 6 dishes across players 1..3 -> in 4P, 1st dish keeps Waiter Outraged, 2nd dish calms to polite course; Tab 7 -> 1 (not yet Bill); 7th dish by player 4 triggers PRESENT_THE_BILL!
                Assert(waiter.IsOutraged && waiter.NextMove?.Id == ThingsDiningCarWaiter.ScaldingOutrageMoveId,
                    "4P Coop Turn 2 starts Outraged before any dish is eaten");
                for (int i = 0; i < 3; i++)
                {
                    List<ThingsDiningDishCard> pDishes = PileType.Hand.GetPile(state.Players[i]).Cards
                        .OfType<ThingsDiningDishCard>()
                        .OrderBy(d => d is ThingsExpressVintage ? 1 : 0)
                        .ToList();
                    await PlayDishCardAsync(pDishes[0]);
                    if (i == 0)
                    {
                        Assert(waiter.IsOutraged && waiter.NextMove?.Id == ThingsDiningCarWaiter.ScaldingOutrageMoveId,
                            $"4P Coop after 1st dish Waiter remains Outraged (RequiredDishesToCalm=2, move={waiter.NextMove?.Id})");
                    }
                    await PlayDishCardAsync(pDishes[1]);
                    if (i == 0)
                    {
                        Assert(!waiter.IsOutraged && waiter.NextMove?.Id == ThingsDiningCarWaiter.ServeNextCourseMoveId,
                            $"4P Coop after 2nd dish Waiter calms to SERVE_NEXT_COURSE_MOVE (move={waiter.NextMove?.Id})");
                    }
                }
                Assert(manners.Amount == 1 && !manners.BillPending,
                    $"4P Coop after 6 dishes: Tab == 1 and BillPending == false (Amount={manners.Amount})");

                ThingsDiningDishCard seventhDish = PileType.Hand.GetPile(state.Players[3]).Cards.OfType<ThingsDiningDishCard>().First();
                await PlayDishCardAsync(seventhDish);
                Assert(manners.BillPending && manners.DisplayAmount == 0
                    && waiter.NextMove?.Id == ThingsDiningCarWaiter.PresentTheBillMoveId,
                    "4P Coop 7th dish snapped Waiter immediately to PRESENT_THE_BILL_MOVE!");

                await CardPileCmd.AddToCombatAndPreview<ThingsConductorsBento>(state.Players[0].Creature, PileType.Hand, 1, null);
                ThingsConductorsBento bento4p = PileType.Hand.GetPile(state.Players[0]).Cards.OfType<ThingsConductorsBento>().Last();
                string bento4pDesc = bento4p.GetDescriptionForPile(PileType.Hand);
                Assert(bento4pDesc.Contains("50", StringComparison.Ordinal) && !bento4pDesc.Contains("{WaiterHeal}", StringComparison.Ordinal),
                    $"4P ThingsConductorsBento resolves live WaiterHeal=50: {bento4pDesc}");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // 6. Suite A — Break Cart on Turn 1 BEFORE Waiter acts!
        //    Waiter loses Table Manners + serving ability permanently, snaps LIVE to CART_SHATTERED_MOVE (0 StatusIntent),
        //    retaliates ONCE without serving dishes, and enters clean cartless brawl loop (CARTLESS_TEA_WHIP <-> CARTLESS_PLATTER_SLAM)!
        {
            var (state, cart, waiter) = DiningCarWaiterScenario(playerCount: 1, ascension: 0, seed: "dcw-suite-a-break-t1");
            var player = state.Players[0];
            try
            {
                await StartDiningCarWaiterCombatAsync(state, cart, waiter);

                CardModel strike = player.Deck.Cards.First(c => c.Type == CardType.Attack);
                await DamageCmd.Attack(500m).FromCard(strike, null).Targeting(cart.Creature).Execute(new BlockingPlayerChoiceContext());

                Assert(cart.Creature.IsDead, "Suite A: Cart destroyed on Turn 1");
                Assert(!waiter.Creature.HasPower<ThingsTableMannersPower>(),
                    "Suite A: ThingsTableMannersPower immediately REMOVED from Waiter");
                Assert(waiter.Creature.GetPowerAmount<VulnerablePower>() == ThingsDiningCarWaiter.CartDestroyedVulnerableStacks,
                    $"Suite A: Waiter self-applied 2 VulnerablePower on Cart destruction (got {waiter.Creature.GetPowerAmount<VulnerablePower>()})");
                Assert(!waiter.CanServeDishes && waiter.CartDestroyed && !waiter.HasLivingDiningCart,
                    "Suite A: Waiter permanently lost serving ability (CanServeDishes == false)");
                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.CartShatteredMoveId && waiter.IsOutraged,
                    $"Suite A: Waiter intent snapped LIVE to CART_SHATTERED_MOVE (got {waiter.NextMove?.Id})");
                Assert(!waiter.NextMove!.Intents.Any(i => i is StatusIntent),
                    "Suite A: CART_SHATTERED_MOVE advertises ZERO StatusIntent");

                // Execute Enemy Turn 1 (CART_SHATTERED_MOVE): 23 dmg, 2 Weak, +1 Str, 0 dishes!
                await ExecuteDiningCarWaiterTurnAsync(state, cart, waiter);
                Assert(player.Creature.CurrentHp == 1000 - 23,
                    $"Suite A: Turn 1 CART_SHATTERED dealt 23 dmg (HP={player.Creature.CurrentHp})");
                Assert(player.Creature.GetPowerAmount<WeakPower>() == 2,
                    "Suite A: Turn 1 CART_SHATTERED applied 2 Weak");
                Assert(waiter.Creature.GetPowerAmount<StrengthPower>() == ThingsDiningCarWaiter.CartShatteredStrengthGain,
                    $"Suite A: Turn 1 CART_SHATTERED granted +1 Strength (got {waiter.Creature.GetPowerAmount<StrengthPower>()})");
                Assert(waiter.Creature.GetPowerAmount<VulnerablePower>() == 1,
                    $"Suite A: Waiter Vulnerable ticked 2 -> 1 after Enemy Turn 1 (got {waiter.Creature.GetPowerAmount<VulnerablePower>()})");
                Assert(PileType.Hand.GetPile(player).Cards.OfType<ThingsDiningDishCard>().Count() == 0,
                    "Suite A: Turn 1 CART_SHATTERED served 0 dishes");
                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.CartlessTeaWhipMoveId && !waiter.IsOutraged,
                    $"Suite A: Turn 2 rolled CARTLESS_TEA_WHIP_MOVE (got {waiter.NextMove?.Id})");
                Assert(!waiter.NextMove!.Intents.Any(i => i is StatusIntent),
                    "Suite A: CARTLESS_TEA_WHIP_MOVE advertises ZERO StatusIntent");

                // Execute Enemy Turn 2 (CARTLESS_TEA_WHIP_MOVE): (11 + 1 Str) x 2 = 24 dmg, 0 dishes!
                int hpBeforeT2 = player.Creature.CurrentHp;
                await ExecuteDiningCarWaiterTurnAsync(state, cart, waiter);
                Assert(hpBeforeT2 - player.Creature.CurrentHp == (11 + 1) * 2,
                    $"Suite A: Turn 2 CARTLESS_TEA_WHIP dealt (11+1)x2 = 24 dmg (lost {hpBeforeT2 - player.Creature.CurrentHp})");
                Assert(!waiter.Creature.HasPower<VulnerablePower>(),
                    $"Suite A: Waiter Vulnerable expired cleanly after Enemy Turn 2 (got {waiter.Creature.GetPowerAmount<VulnerablePower>()})");
                Assert(PileType.Hand.GetPile(player).Cards.OfType<ThingsDiningDishCard>().Count() == 0,
                    "Suite A: Turn 2 CARTLESS_TEA_WHIP served 0 dishes");
                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.CartlessPlatterSlamMoveId,
                    $"Suite A: Turn 3 rolled CARTLESS_PLATTER_SLAM_MOVE (got {waiter.NextMove?.Id})");
                Assert(!waiter.NextMove!.Intents.Any(i => i is StatusIntent),
                    "Suite A: CARTLESS_PLATTER_SLAM_MOVE advertises ZERO StatusIntent");

                // Execute Enemy Turn 3 (CARTLESS_PLATTER_SLAM_MOVE): (19 + 1 Str) = 20 dmg + 8 Block, 0 dishes!
                int hpBeforeT3 = player.Creature.CurrentHp;
                int waiterBlockBeforeT3 = waiter.Creature.Block;
                await ExecuteDiningCarWaiterTurnAsync(state, cart, waiter);
                Assert(hpBeforeT3 - player.Creature.CurrentHp == 19 + 1,
                    $"Suite A: Turn 3 CARTLESS_PLATTER_SLAM dealt 19+1 = 20 dmg (lost {hpBeforeT3 - player.Creature.CurrentHp})");
                Assert(waiter.Creature.Block - waiterBlockBeforeT3 == 8,
                    $"Suite A: Turn 3 CARTLESS_PLATTER_SLAM gained 8 Block (gained {waiter.Creature.Block - waiterBlockBeforeT3})");
                Assert(PileType.Hand.GetPile(player).Cards.OfType<ThingsDiningDishCard>().Count() == 0,
                    "Suite A: Turn 3 CARTLESS_PLATTER_SLAM served 0 dishes");
                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.CartlessTeaWhipMoveId,
                    $"Suite A: Turn 4 rolled cleanly back to CARTLESS_TEA_WHIP_MOVE (got {waiter.NextMove?.Id})");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // 7. Suite B — Break Cart on Turn 2 AFTER Tasting a Dish!
        //    Waiter serves 2 dishes on T1 -> Player tastes 1 dish on T2 (calms to SERVE_NEXT_COURSE) ->
        //    Player destroys Cart -> Waiter immediately drops Table Manners & snaps to CART_SHATTERED ->
        //    Playing leftover 2nd dish still resolves its card effect cleanly while Waiter stays on CART_SHATTERED ->
        //    Turn 2 & Turn 3 serve 0 dishes!
        {
            var (state, cart, waiter) = DiningCarWaiterScenario(playerCount: 1, ascension: 0, seed: "dcw-suite-b-break-t2");
            var player = state.Players[0];
            try
            {
                await StartDiningCarWaiterCombatAsync(state, cart, waiter);
                await ExecuteDiningCarWaiterTurnAsync(state, cart, waiter); // Turn 1 serves 2 distinct dishes

                List<ThingsDiningDishCard> t1Dishes = PileType.Hand.GetPile(player).Cards
                    .OfType<ThingsDiningDishCard>()
                    .OrderBy(d => d is ThingsExpressVintage ? 1 : 0)
                    .ToList();
                Assert(t1Dishes.Count == 2, "Suite B: Turn 1 served 2 dishes");

                // Player tastes 1st dish on Turn 2 -> Waiter calms to SERVE_NEXT_COURSE_MOVE
                await PlayDishCardAsync(t1Dishes[0]);
                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.ServeNextCourseMoveId && !waiter.IsOutraged,
                    "Suite B: Tasting 1st dish calmed Waiter to SERVE_NEXT_COURSE_MOVE");

                // Player now destroys Cart on Turn 2!
                CardModel strike = player.Deck.Cards.First(c => c.Type == CardType.Attack);
                await DamageCmd.Attack(500m).FromCard(strike, null).Targeting(cart.Creature).Execute(new BlockingPlayerChoiceContext());

                Assert(cart.Creature.IsDead, "Suite B: Cart destroyed on Turn 2");
                Assert(!waiter.Creature.HasPower<ThingsTableMannersPower>(),
                    "Suite B: ThingsTableMannersPower immediately REMOVED on Turn 2 cart destruction");
                Assert(waiter.Creature.GetPowerAmount<VulnerablePower>() == ThingsDiningCarWaiter.CartDestroyedVulnerableStacks,
                    $"Suite B: Waiter gained 2 VulnerablePower on Turn 2 cart destruction (got {waiter.Creature.GetPowerAmount<VulnerablePower>()})");
                Assert(!waiter.CanServeDishes, "Suite B: Waiter CanServeDishes == false");
                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.CartShatteredMoveId && waiter.IsOutraged,
                    $"Suite B: Waiter snapped LIVE from polite move to CART_SHATTERED_MOVE (got {waiter.NextMove?.Id})");

                // Player plays the leftover 2nd dish -> card resolves & exhausts cleanly; Waiter stays on CART_SHATTERED_MOVE!
                await PlayDishCardAsync(t1Dishes[1]);
                Assert(PileType.Exhaust.GetPile(player).Cards.Contains(t1Dishes[1]),
                    "Suite B: Leftover 2nd dish still played and exhausted cleanly");
                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.CartShatteredMoveId && !waiter.Creature.HasPower<ThingsTableMannersPower>(),
                    "Suite B: Leftover 2nd dish did NOT calm Waiter or restore Table Manners");

                // Clean player Vulnerable/Block before verifying exact Turn 2 & Turn 3 damage + 0 dishes
                if (player.Creature.GetPower<VulnerablePower>() is { } vuln) await PowerCmd.Remove(vuln);
                if (player.Creature.Block > 0) await CreatureCmd.LoseBlock(Choice, player.Creature, player.Creature.Block, null);
                int hpBeforeT2 = player.Creature.CurrentHp;
                await ExecuteDiningCarWaiterTurnAsync(state, cart, waiter);
                Assert(hpBeforeT2 - player.Creature.CurrentHp == 23,
                    $"Suite B: Turn 2 CART_SHATTERED dealt 23 dmg (lost {hpBeforeT2 - player.Creature.CurrentHp})");
                Assert(PileType.Hand.GetPile(player).Cards.OfType<ThingsDiningDishCard>().Count() == 0,
                    "Suite B: Turn 2 CART_SHATTERED served 0 dishes");
                Assert(waiter.NextMove?.Id == ThingsDiningCarWaiter.CartlessTeaWhipMoveId,
                    $"Suite B: Turn 3 rolled CARTLESS_TEA_WHIP_MOVE (got {waiter.NextMove?.Id})");

                int hpBeforeT3 = player.Creature.CurrentHp;
                await ExecuteDiningCarWaiterTurnAsync(state, cart, waiter);
                Assert(hpBeforeT3 - player.Creature.CurrentHp == (11 + 1) * 2,
                    $"Suite B: Turn 3 CARTLESS_TEA_WHIP dealt (11+1)x2 = 24 dmg (lost {hpBeforeT3 - player.Creature.CurrentHp})");
                Assert(PileType.Hand.GetPile(player).Cards.OfType<ThingsDiningDishCard>().Count() == 0,
                    "Suite B: Turn 3 CARTLESS_TEA_WHIP served 0 dishes");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // 8. Suite C — Minion Flag Verification (killing Waiter ends combat cleanly without clearing the Cart!)
        {
            var (state, cart, waiter) = DiningCarWaiterScenario(playerCount: 1, ascension: 0, seed: "dcw-suite-c-minion");
            try
            {
                await StartDiningCarWaiterCombatAsync(state, cart, waiter);

                Assert(cart.Creature.HasPower<MinionPower>(), "Suite C: Cart has MinionPower");
                Assert(cart.Creature.IsSecondaryEnemy && !cart.Creature.IsPrimaryEnemy,
                    "Suite C: Cart is a secondary enemy (Minion), not a primary enemy");
                Assert(waiter.Creature.IsPrimaryEnemy, "Suite C: Waiter is the sole primary enemy");

                await CreatureCmd.Kill(waiter.Creature);
                Assert(!state.Enemies.Any(e => e.IsAlive && e.IsPrimaryEnemy),
                    "Suite C: Killing Waiter leaves zero living primary enemies -> combat ends cleanly");
                Assert(cart.Creature.IsDead,
                    "Suite C: Secondary Minion Cart automatically clears when Waiter dies");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        File.WriteAllText(Path.Combine(output, "checks.json"),
            JsonSerializer.Serialize(checks, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"ThingsDiningCarWaiter actions regression: PASS ({checks.Count} checks: static, Cart+Waiter T1 serve, polite alternation, all 9 dishes + 9-dish pool coverage, outrage, bill reset, A9+4P, Suite A T1 cart break, Suite B T2 cart break, Suite C Minion OK)");
    }

    private async Task RenderDiningCarWaiterPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = DiningCarWaiterOutput(root, "preview");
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

        var (state, cart, waiter) = DiningCarWaiterScenario(playerCount: 1, ascension: 0, seed: "dcw-preview");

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

        // Mount REAL Intact Coastal Train background (`things_dining_car_waiter_encounter_background.tscn` -> NJourneyTrainBackground)!
        var bgScene = GD.Load<PackedScene>("res://scenes/backgrounds/things_dining_car_waiter_encounter/things_dining_car_waiter_encounter_background.tscn");
        var bg00Scene = GD.Load<PackedScene>("res://scenes/backgrounds/things_dining_car_waiter_encounter/layers/things_dining_car_waiter_encounter_bg_00_a.tscn");
        var fgScene = GD.Load<PackedScene>("res://scenes/backgrounds/things_dining_car_waiter_encounter/layers/things_dining_car_waiter_encounter_fg_a.tscn");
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

        var encScene = GD.Load<PackedScene>("res://scenes/encounters/things_dining_car_waiter_encounter.tscn").Instantiate<Control>();
        Vector2 cartPos = encScene.GetNode<Marker2D>(ThingsDiningCarWaiterEncounter.CartSlot).Position;
        Vector2 waiterPos = encScene.GetNode<Marker2D>(ThingsDiningCarWaiterEncounter.WaiterSlot).Position;
        encScene.QueueFree();

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var harmony = new Harmony("ThingsDiningCarWaiter.PreviewRender");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(DiningCarWaiterCreatureNode)));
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

            // Mount BOTH Waiter (behind, ZIndex=11) and Dining Cart (front, ZIndex=12) as real lit NCreature nodes!
            var waiterNc = SpawnNode(waiter.Creature, "res://scenes/creature_visuals/dining_car_waiter.tscn", waiterPos, zIndex: 11);
            var cartNc = SpawnNode(cart.Creature, "res://scenes/creature_visuals/dining_cart.tscn", cartPos, zIndex: 12);

            for (int i = 0; i < 6; i++)
            {
                bg._Process(0.016);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            ActionRoom = room;
            refreshActors?.Invoke(bg, null);

            await StartDiningCarWaiterCombatAsync(state, cart, waiter);

            var waiterDisplay = (NCreatureStateDisplay?)typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(waiterNc);
            var cartDisplay = (NCreatureStateDisplay?)typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(cartNc);
            foreach (var display in new[] { waiterDisplay, cartDisplay })
            {
                if (display != null)
                {
                    display.Modulate = Colors.White;
                    refreshValues?.Invoke(display, null);
                }
            }

            var waiterSprite = waiterNc.Visuals.GetNode<Node2D>("Visuals");
            var cartSprite = cartNc.Visuals.GetNode<Node2D>("Visuals");
            foreach (var sp in new[] { waiterSprite, cartSprite })
                sp.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));

            var waiterAnimState = waiterSprite.Call("get_animation_state").AsGodotObject()!;
            var waiterSkel = waiterSprite.Call("get_skeleton").AsGodotObject()!;
            var cartAnimState = cartSprite.Call("get_animation_state").AsGodotObject()!;
            var cartSkel = cartSprite.Call("get_skeleton").AsGodotObject()!;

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

            PlayClip(cartAnimState, cartSkel, "idle_loop", loop: true, resetPose: true);
            PlayClip(waiterAnimState, waiterSkel, "idle_loop", loop: true, resetPose: true);
            cartSprite.Call("update_skeleton", 0.0001f);
            waiterSprite.Call("update_skeleton", 0.0001f);
            for (int i = 0; i < 6; i++)
            {
                bg._Process(0.016);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            refreshActors?.Invoke(bg, null);
            bg._Process(0.016);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            // Capture Full 1920x1080 Wide Framing Shot (Calm Lit Cart + Waiter + HP bars + Power icons!)
            RenderingServer.ForceDraw(false);
            using (var fullCalm = viewport.GetTexture().GetImage())
                fullCalm.SavePng(Path.Combine(output, "full_calm_waiter.png"));

            const float fps = 20f;
            const float dt = 1f / fps;
            int globalFrame = 0;
            var manifest = new List<object>();
            var cropRect = new Rect2I(720, 120, 1200, 675);

            async Task StepSegment(string segId, string label, float dur, Func<float, Task>? onTime = null)
            {
                int steps = Math.Max(1, (int)Math.Ceiling(dur * fps));
                for (int s = 0; s <= steps; s++)
                {
                    float t = Math.Min(s * dt, dur);
                    if (onTime != null) await onTime(t);
                    float stepDt = s == 0 ? 0.0001f : dt;
                    cartSprite.Call("update_skeleton", stepDt);
                    waiterSprite.Call("update_skeleton", stepDt);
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

            // 1. Calm Courteous Idle (Cart & Waiter together on sunlit moving coastal train)
            await StepSegment("idle_loop", "特快餐车与餐车侍者 · 沿海餐车待机（前排供膳餐车 + 银罩侍者）", 2.00f);

            // 2. Serve (Cart steaming `cast` + Waiter opening silver cloche `serve` simultaneously!)
            PlayClip(cartAnimState, cartSkel, "cast", loop: false, chainLoop: "idle_loop");
            PlayClip(waiterAnimState, waiterSkel, "serve", loop: false, chainLoop: "idle_loop");
            bool savedServe = false;
            await StepSegment("serve", "温盘护持 + 迎宾上菜 · 餐车冒汽叠甲 & 侍者掀开银罩端呈佳肴", 1.25f, async t =>
            {
                if (!savedServe && t >= 0.54f)
                {
                    savedServe = true;
                    using var fullServe = viewport.GetTexture().GetImage();
                    fullServe.SavePng(Path.Combine(output, "full_serve_steam.png"));
                }
                await Task.CompletedTask;
            });

            // 3. Courteous Bow (Waiter bows while Cart holds calm idle!)
            PlayClip(cartAnimState, cartSkel, "idle_loop", loop: true);
            PlayClip(waiterAnimState, waiterSkel, "bow", loop: false, chainLoop: "idle_loop");
            await StepSegment("bow", "礼貌鞠躬 · 玩家品尝菜品后侍者当场息怒降档", 1.05f);

            // 4. Cart Shattered! Cart dramatic `die` collapse + Waiter `alert` head-cloche pop simultaneously!
            PlayClip(cartAnimState, cartSkel, "die", loop: false);
            PlayClip(waiterAnimState, waiterSkel, "alert", loop: false, chainLoop: "outraged_idle_loop");
            await StepSegment("cart_shatter", "餐车击毁！特快餐车翻倒散架 -> 侍者永久失去上菜能力并掀罩暴怒！", 1.30f);

            // 5. Cast (Cart stays collapsed at end of `die` + Waiter blasts horizontal boiling tea splash `cast`!)
            PlayClip(waiterAnimState, waiterSkel, "cast", loop: false, chainLoop: "outraged_idle_loop");
            bool savedOutrage = false;
            await StepSegment("cast", "餐车掀翻 · 侍者怒泼滚烫热茶反击（不再上菜！）", 1.30f, async t =>
            {
                if (!savedOutrage && t >= 0.58f)
                {
                    savedOutrage = true;
                    using var fullOutrage = viewport.GetTexture().GetImage();
                    fullOutrage.SavePng(Path.Combine(output, "full_outrage_tea.png"));
                }
                await Task.CompletedTask;
            });

            // 6. Multi-Attack (Cartless Tea-Whip Double Strike)
            PlayClip(waiterAnimState, waiterSkel, "multi_attack", loop: false, chainLoop: "idle_loop");
            await StepSegment("multi_attack", "空手甩茶 · 无车二段连击挥洒", 1.25f);

            // 7. Attack (Cartless Heavy Silver Platter Cleave)
            PlayClip(waiterAnimState, waiterSkel, "attack", loop: false, chainLoop: "idle_loop");
            await StepSegment("attack", "银盘重砸 · 沉重银盘蓄力猛砸叠甲", 1.20f);

            // 8. Die (Waiter defeat collapse)
            PlayClip(waiterAnimState, waiterSkel, "die", loop: false);
            await StepSegment("die", "击毁倒地 · 餐车侍者退场", 1.30f);

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ThingsDiningCarWaiter preview render: PASS ({globalFrame} frames -> {output})");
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
