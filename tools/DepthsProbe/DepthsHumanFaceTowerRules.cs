using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Cards;
using STS2_Things.Encounters;
using STS2_Things.Intents;
using STS2_Things.Monsters;
using STS2_Things.Powers;

public partial class DepthsProbeNode
{
    private static void ClearCreatureBlock(Creature creature)
    {
        if (creature.Block > 0)
            creature.LoseBlockInternal(creature.Block);
    }

    private static async Task<Battle> TowerBattle(int players = 1, int ascension = 0, string seed = "human-face-tower")
    {
        var b = await StrongBattle(ModelDb.Encounter<ThingsHumanFaceTowerBossEncounter>(), players, ascension, seed);
        foreach (var c in b.State.Enemies)
            await c.Monster!.AfterAddedToRoom();
        foreach (var c in b.State.Enemies)
            await c.Monster!.BeforeCombatStart();
        foreach (var c in b.State.Enemies)
            c.Monster!.RollMove(b.Players.Select(p => p.Creature));
        foreach (var p in b.Players)
        {
            p.Creature.SetMaxHpInternal(10000);
            p.Creature.SetCurrentHpInternal(10000);
        }

        return b;
    }

    private static async Task RunTowerEnemyRoundAsync(Battle b)
    {
        b.State.CurrentSide = CombatSide.Enemy;
        Creature[] participants = b.State.Enemies.Where(c => c.IsAlive).ToArray();
        await Hook.AfterSideTurnStart(b.State, CombatSide.Enemy, participants);
        foreach (Creature c in participants)
        {
            await c.AfterTurnStart(CombatSide.Enemy);
        }

        foreach (Creature c in participants)
        {
            if (c.IsAlive)
                await c.Monster!.PerformMove();
        }

        await SideEnding(b, CombatSide.Enemy, b.State.Enemies.Where(c => c.IsAlive).ToArray());
        await SideEnded(b, CombatSide.Enemy, b.State.Enemies.Where(c => c.IsAlive).ToArray());
        b.State.CurrentSide = CombatSide.Player;
        foreach (Creature c in b.State.Enemies.Where(c => c.IsAlive))
            c.Monster!.RollMove(b.Players.Select(p => p.Creature));
    }

    private async Task VerifyHumanFaceTowerRules()
    {
        foreach (int players in new[] { 1, 4 })
        foreach (int asc in new[] { 0, 20 })
        {
            // 1) Full 8-turn 4-face rotation cycle + off-center immunity + random-target exclusion + Turn 8 Climax.
            var b = await TowerBattle(players, asc, $"tower-cycle-{players}-{asc}");
            var wrath = b.Monster<ThingsHumanFaceTowerWrath>();
            var lament = b.Monster<ThingsHumanFaceTowerLament>();
            var bastion = b.Monster<ThingsHumanFaceTowerBastion>();
            var mockery = b.Monster<ThingsHumanFaceTowerMockery>();
            var ctrl = wrath.Controller!;

            Assert(ctrl.LivingCount == 4 && ctrl.ActiveFace == wrath, "Wrath starts centered.");
            if (players == 1)
            {
                int rawHpSum = wrath.Creature.MaxHp + lament.Creature.MaxHp + bastion.Creature.MaxHp + mockery.Creature.MaxHp;
                Assert(wrath.Creature.MaxHp == (asc == 0 ? 94 : 101) &&
                       lament.Creature.MaxHp == (asc == 0 ? 98 : 106) &&
                       bastion.Creature.MaxHp == (asc == 0 ? 106 : 114) &&
                       mockery.Creature.MaxHp == (asc == 0 ? 94 : 101) &&
                       rawHpSum == (asc == 0 ? 392 : 422),
                    $"Act 2 Boss raw HP sum should be 392(A0)/422(A20), got {rawHpSum}.");
            }
            Assert(wrath.IsActiveFace && !lament.IsActiveFace && !bastion.IsActiveFace && !mockery.IsActiveFace,
                "At most one stone face is active.");
            Assert(wrath.Creature.IsHittable && !lament.Creature.IsHittable && !bastion.Creature.IsHittable && !mockery.Creature.IsHittable,
                "Off-center faces are non-hittable.");

            // Off-center direct & AoE immunity + random target exclusion.
            int lamentHpBefore = lament.Creature.CurrentHp;
            await CreatureCmd.Damage(Choice, lament.Creature, 50, ValueProp.Move, b.Players[0].Creature);
            Assert(lament.Creature.CurrentHp == lamentHpBefore, "Off-center face takes 0 damage.");

            int wrathHpBefore = wrath.Creature.CurrentHp;
            for (int r = 0; r < 4; r++)
            {
                var boomerang = b.State.CreateCard<SwordBoomerang>(b.Players[0]);
                await CardPileCmd.AddGeneratedCardToCombat(boomerang, PileType.Hand, null);
                await CardCmd.AutoPlay(Choice, boomerang, null, skipCardPileVisuals: true);
            }
            Assert(wrath.Creature.CurrentHp == wrathHpBefore - 36 &&
                   lament.Creature.CurrentHp == lamentHpBefore &&
                   bastion.Creature.CurrentHp == bastion.Creature.MaxHp &&
                   mockery.Creature.CurrentHp == mockery.Creature.MaxHp,
                "Random player attacks hit only the centered active face.");

            // Wrath passive: blocked attack gives 0 Strength; unblocked attack gives +2 Strength to ALL 4 living faces.
            await CreatureCmd.GainBlock(b.Players[0].Creature, 999, ValueProp.Unpowered, null);
            foreach (var p in b.Players.Skip(1))
                await CreatureCmd.GainBlock(p.Creature, 999, ValueProp.Unpowered, null);
            Assert(wrath.NextMove.Id == "HEAVY_MALLET_MOVE", "Wrath opens with Heavy Mallet.");
            await RunTowerEnemyRoundAsync(b);
            Assert((wrath.Creature.GetPower<StrengthPower>()?.Amount ?? 0) == 0 &&
                   (lament.Creature.GetPower<StrengthPower>()?.Amount ?? 0) == 0 &&
                   (bastion.Creature.GetPower<StrengthPower>()?.Amount ?? 0) == 0 &&
                   (mockery.Creature.GetPower<StrengthPower>()?.Amount ?? 0) == 0,
                "Fully blocked Wrath attack grants no Strength to any face.");
            Assert(ctrl.ActiveFace == wrath && ctrl.StayTurnIndex == 1 && wrath.NextMove.Id == "DOUBLE_JAW_MOVE",
                "Wrath stays for Turn 2 and rolls Double Jaw.");

            foreach (var p in b.Players)
                ClearCreatureBlock(p.Creature);
            await RunTowerEnemyRoundAsync(b);
            Assert(wrath.Creature.GetPower<StrengthPower>()?.Amount == 1 &&
                   lament.Creature.GetPower<StrengthPower>()?.Amount == 1 &&
                   bastion.Creature.GetPower<StrengthPower>()?.Amount == 1 &&
                   mockery.Creature.GetPower<StrengthPower>()?.Amount == 1,
                "Unblocked Wrath attack grants +1 Strength to ALL 4 living faces.");
            Assert(ctrl.ActiveFace == lament && ctrl.StayTurnIndex == 0 && lament.NextMove.Id == "WEATHERED_WAIL_MOVE",
                "After 2 turns, tower rotates 90° from Wrath to Lament.");

            // Round 3-4: Lament adds 2 ThingsLamentTear to Draw + 1 to Hand + Weak; holding Tears at Turn End grants permanent +1 Lamentation stack per card.
            int drawTearsBefore = PileType.Draw.GetPile(b.Players[0]).Cards.Count(c => c is ThingsLamentTear);
            int handTearsBefore = PileType.Hand.GetPile(b.Players[0]).Cards.Count(c => c is ThingsLamentTear);
            await RunTowerEnemyRoundAsync(b);
            int drawTearsAfter = PileType.Draw.GetPile(b.Players[0]).Cards.Count(c => c is ThingsLamentTear);
            int handTearsAfter = PileType.Hand.GetPile(b.Players[0]).Cards.Count(c => c is ThingsLamentTear);
            Assert(drawTearsAfter - drawTearsBefore == 2 &&
                   handTearsAfter - handTearsBefore == 1 &&
                   b.Players[0].Creature.HasPower<WeakPower>(),
                "Lament Weathered Wail adds 2 Lament Tears to Draw, 1 to Hand, and applies Weak.");
            Assert(ctrl.ActiveFace == lament && lament.NextMove.Id == "BLOOD_RAIN_MOVE", "Lament Turn 2 rolls Blood Rain.");

            b.State.CurrentSide = CombatSide.Player;
            var p0Tears = PileType.Hand.GetPile(b.Players[0]).Cards.OfType<ThingsLamentTear>().ToArray();
            Assert(p0Tears[0].EnergyCost.Canonical == 1 && p0Tears[0].Keywords.Contains(CardKeyword.Exhaust),
                "Lament Tear costs 1 Energy and has Exhaust.");
            await CardCmd.AutoPlay(Choice, p0Tears[0], null, skipCardPileVisuals: true);
            Assert(PileType.Exhaust.GetPile(b.Players[0]).Cards.Contains(p0Tears[0]) &&
                   !b.Players[0].Creature.HasPower<ThingsLamentSorrowPower>(),
                "Playing a Lament Tear exhausts it cleanly with 0 Lamentation applied.");

            var extraHandTear1 = b.State.CreateCard<ThingsLamentTear>(b.Players[0]);
            var extraHandTear2 = b.State.CreateCard<ThingsLamentTear>(b.Players[0]);
            await CardPileCmd.AddGeneratedCardsToCombat([extraHandTear1, extraHandTear2], PileType.Hand, b.Players[0]);
            int p0HpBeforeTurnEnd = b.Players[0].Creature.CurrentHp;
            int lamentStrBeforeTears = lament.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            foreach (var tear in PileType.Hand.GetPile(b.Players[0]).Cards.OfType<ThingsLamentTear>().ToArray())
            {
                await tear.OnTurnEndInHandWrapper(Choice);
            }
            Assert(p0HpBeforeTurnEnd == b.Players[0].Creature.CurrentHp &&
                   b.Players[0].Creature.GetPower<ThingsLamentSorrowPower>()?.Amount == 2 &&
                   (lament.Creature.GetPower<StrengthPower>()?.Amount ?? 0) == lamentStrBeforeTears &&
                   !lament.Creature.HasPower<PlatingPower>(),
                "Holding 2 Lament Tears at Turn End grants +2 permanent Lamentation on player without direct damage or buffing Lament Strength/Plating.");
            int bloodRainIntent = lament.NextMove.Intents.OfType<MultiAttackIntent>().Single()
                .GetTotalDamage([b.Players[0].Creature], lament.Creature);
            int expectedBloodRainP0 = (lament.BloodRainDamage + lamentStrBeforeTears + 2) * 3;
            Assert(bloodRainIntent == expectedBloodRainP0,
                $"Blood Rain intent previews shared Strength ({lamentStrBeforeTears}) + Lamentation +2 per hit ({bloodRainIntent} vs {expectedBloodRainP0}).");

            foreach (var p in b.Players) ClearCreatureBlock(p.Creature);
            int p0HpBeforeRain = b.Players[0].Creature.CurrentHp;
            int p1HpBeforeRain = players > 1 ? b.Players[1].Creature.CurrentHp : 0;
            await RunTowerEnemyRoundAsync(b);
            Assert(p0HpBeforeRain - b.Players[0].Creature.CurrentHp == expectedBloodRainP0,
                $"Blood Rain 3 hits dealt {expectedBloodRainP0} with {lamentStrBeforeTears} Strength + 2 Lamentation stacks (got {p0HpBeforeRain - b.Players[0].Creature.CurrentHp}).");
            if (players > 1)
            {
                int expectedBloodRainP1 = (lament.BloodRainDamage + lamentStrBeforeTears) * 3;
                Assert(!b.Players[1].Creature.HasPower<ThingsLamentSorrowPower>() &&
                       p1HpBeforeRain - b.Players[1].Creature.CurrentHp == expectedBloodRainP1,
                    "In multiplayer, Lamentation only amplifies damage for players who held Lament Tears.");
            }
            Assert(b.Players[0].Creature.GetPower<ThingsLamentSorrowPower>()?.Amount == 2,
                "Lamentation persists after Lament Enemy Turn ends and rotation completes.");
            Assert(ctrl.ActiveFace == bastion && ctrl.StayTurnIndex == 0, "After Turn 4, tower rotates to Bastion.");

            // Off-center check: rotated-away Lament still lets held Lament Tear add Lamentation, AND Lamentation amplifies ALL tower faces' attacks (including Bastion!).
            var offCenterTear = b.State.CreateCard<ThingsLamentTear>(b.Players[0]);
            await CardPileCmd.AddGeneratedCardToCombat(offCenterTear, PileType.Hand, null);
            await offCenterTear.OnTurnEndInHandWrapper(Choice);
            Assert(b.Players[0].Creature.GetPower<ThingsLamentSorrowPower>()?.Amount == 3,
                "While Lament is rotated off-center but still alive, holding a Lament Tear still grants +1 Lamentation.");

            // Round 5-6: Bastion enters bolted with EntrySealBlock, retains Block, unbolts on Block break!
            int expectedEntryBlock = players == 1 ? bastion.EntrySealBlock : (int)(bastion.EntrySealBlock * players * 1.2m);
            Assert(bastion.IsBolted && bastion.EntrySealBlock == (asc == 0 ? 12 : 15) && bastion.Creature.Block == expectedEntryBlock,
                $"Bastion enters center bolted with EntrySealBlock {expectedEntryBlock} ({players}p, A{asc}, got {bastion.Creature.Block}).");
            ClearCreatureBlock(b.Players[0].Creature);
            int bastionStrBeforePress = bastion.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            int hpBeforeBastionPress = b.Players[0].Creature.CurrentHp;
            await RunTowerEnemyRoundAsync(b); // Turn 5: Bulwark Press
            int expectedBastionPressDamage = bastion.BulwarkPressDamage + bastionStrBeforePress + 3;
            Assert(hpBeforeBastionPress - b.Players[0].Creature.CurrentHp == expectedBastionPressDamage,
                $"Bastion attack gains both shared Strength ({bastionStrBeforePress}) and Lamentation (+3) bonus damage (dealt {hpBeforeBastionPress - b.Players[0].Creature.CurrentHp}, expected {expectedBastionPressDamage}).");
            Assert(ctrl.ActiveFace == bastion && bastion.NextMove.Id == "COLOSSUS_DROP_MOVE",
                "Bastion Turn 2 rolls Colossus Drop.");
            Assert(bastion.ColossusDropDamage == (asc == 0 ? 19 : 22), "Bolted Colossus Drop uses full damage 19(22).");
            await CreatureCmd.Damage(Choice, bastion.Creature, bastion.Creature.Block + 5, ValueProp.Move, b.Players[0].Creature);
            Assert(!bastion.IsBolted && bastion.Creature.GetPower<VulnerablePower>()?.Amount == 2 &&
                   bastion.ColossusDropDamage == (asc == 0 ? 11 : 13),
                "Breaking Bastion Block triggers Unbolted (+2 Vulnerable and reduced Colossus Drop damage 11(13)).");
            string unboltedTip = bastion.Creature.GetPower<ThingsBastionSealPower>()!.HoverTips.OfType<MegaCrit.Sts2.Core.HoverTips.HoverTip>().First().Description;
            Assert(unboltedTip.Contains($"[blue]{bastion.EntrySealBlock}[/blue]") || unboltedTip.Contains($"[blue]{expectedEntryBlock}[/blue]"),
                $"Bastion unbolted tooltip should reflect {bastion.EntrySealBlock} (or scaled {expectedEntryBlock}) EntrySealBlock: {unboltedTip}");
            await RunTowerEnemyRoundAsync(b); // Turn 6 finishes -> rotates to Mockery!
            Assert(ctrl.ActiveFace == mockery && ctrl.StayTurnIndex == 0 && mockery.NextMove.Id == "SNEER_STAB_MOVE",
                "After Turn 6, tower rotates to Mockery.");

            // Round 7: Mockery card-type echo check (Attack -> Skill = 0; Skill -> Skill = +Block on Mockery & +1 permanent Strength to ALL 4 living faces).
            b.State.CurrentSide = CombatSide.Player;
            int wrathStrBeforeMockery = wrath.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            int lamentStrBeforeMockery = lament.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            int bastionStrBeforeMockery = bastion.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            int mockeryStrBeforeMockery = mockery.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            var strike = b.State.CreateCard<StrikeIronclad>(b.Players[0]);
            var defend1 = b.State.CreateCard<DefendIronclad>(b.Players[0]);
            var defend2 = b.State.CreateCard<DefendIronclad>(b.Players[0]);
            await CardPileCmd.AddGeneratedCardsToCombat([strike, defend1, defend2], PileType.Hand, b.Players[0]);
            await CardCmd.AutoPlay(Choice, strike, mockery.Creature, skipCardPileVisuals: true);
            await CardCmd.AutoPlay(Choice, defend1, null, skipCardPileVisuals: true);
            Assert((mockery.Creature.GetPower<StrengthPower>()?.Amount ?? 0) == mockeryStrBeforeMockery && mockery.Creature.Block == 0,
                "Alternating Attack -> Skill does not trigger Mockery.");
            await CardCmd.AutoPlay(Choice, defend2, null, skipCardPileVisuals: true);
            Assert(wrath.Creature.GetPower<StrengthPower>()?.Amount == wrathStrBeforeMockery + 1 &&
                   lament.Creature.GetPower<StrengthPower>()?.Amount == lamentStrBeforeMockery + 1 &&
                   bastion.Creature.GetPower<StrengthPower>()?.Amount == bastionStrBeforeMockery + 1 &&
                   mockery.Creature.GetPower<StrengthPower>()?.Amount == mockeryStrBeforeMockery + 1 &&
                   mockery.Creature.Block >= mockery.TauntBlock,
                "Consecutive Skill -> Skill triggers Mockery Block + 1 permanent Strength to ALL 4 living faces.");
            await SideEnded(b, CombatSide.Player, b.Players.Select(p => p.Creature).ToArray());

            await RunTowerEnemyRoundAsync(b); // Turn 7 finishes -> Permanent Strength persists, Turn 8 rolls CYCLE_CLIMAX_MOVE!
            Assert(mockery.Creature.GetPower<StrengthPower>()?.Amount == mockeryStrBeforeMockery + 1,
                "Mockery retains permanent Strength after Enemy Turn ends.");
            Assert(ctrl.ActiveFace == mockery && ctrl.StayTurnIndex == 1 && mockery.NextMove.Id == "CYCLE_CLIMAX_MOVE",
                "Turn 8 (full 4-face cycle completion) rolls CYCLE_CLIMAX_MOVE!");

            Assert(b.Players[0].Creature.GetPower<VulnerablePower>()?.Amount == 1,
                "Mockery Turn 7 Sneer Stab applied 1 Vulnerable ahead of Turn 8.");
            int wrathStrBeforeClimax = wrath.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            int lamentStrBeforeClimax = lament.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            int bastionStrBeforeClimax = bastion.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            int mockeryStrBeforeClimax = mockery.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            int sorrowBeforeClimax = b.Players[0].Creature.GetPower<ThingsLamentSorrowPower>()?.Amount ?? 0;
            int p0HpBeforeClimax = b.Players[0].Creature.CurrentHp;
            foreach (var p in b.Players) ClearCreatureBlock(p.Creature);
            ClearCreatureBlock(wrath.Creature);
            ClearCreatureBlock(mockery.Creature);
            await RunTowerEnemyRoundAsync(b); // Turn 8 executes Climax + rotates back to Wrath!
            int expectedClimaxGain = asc == 0 ? 2 : 3;
            int rawClimaxBlock = asc == 0 ? 10 : 12;
            int expectedClimaxBlock = players == 1 ? rawClimaxBlock : (int)(rawClimaxBlock * players * 1.2m);
            int expectedVulnerableClimaxDamage = (int)((mockery.ClimaxDamage + mockeryStrBeforeClimax + sorrowBeforeClimax) * 1.5m);
            Assert(p0HpBeforeClimax - b.Players[0].Creature.CurrentHp == expectedVulnerableClimaxDamage,
                $"Full-cycle climax dealt {p0HpBeforeClimax - b.Players[0].Creature.CurrentHp}, expected {expectedVulnerableClimaxDamage}.");
            Assert(!b.Players[0].Creature.HasPower<VulnerablePower>(),
                "Turn 7 Vulnerable expires after Turn 8 Enemy Turn.");
            Assert((wrath.Creature.GetPower<StrengthPower>()?.Amount ?? 0) == wrathStrBeforeClimax + expectedClimaxGain &&
                   lament.Creature.GetPower<StrengthPower>()?.Amount == lamentStrBeforeClimax + expectedClimaxGain &&
                   bastion.Creature.GetPower<StrengthPower>()?.Amount == bastionStrBeforeClimax + expectedClimaxGain &&
                   mockery.Creature.GetPower<StrengthPower>()?.Amount == mockeryStrBeforeClimax + expectedClimaxGain,
                "Full-cycle climax buffs all 4 living faces (including rotated-away faces).");
            Assert(wrath.Creature.Block == expectedClimaxBlock && mockery.Creature.Block == 0,
                $"Turn 8 Climax grants {expectedClimaxBlock} Block to incoming Wrath (got Wrath={wrath.Creature.Block}, Mockery={mockery.Creature.Block}).");
            Assert(ctrl.ActiveFace == wrath && ctrl.CycleActiveTurns == 0 && ctrl.StayTurnIndex == 0,
                "After Turn 8 Climax, tower wraps back to Wrath for the next cycle.");
            DeactivateSyntheticCombat();

            // 2) Mid-turn shatter -> emergency whip-rotate + 1-turn Stun + Shatter Enrage -> Post-break Rotational 2-Hit Combo (no extra Combo Strength, no Bastion double-Block) -> Final Stand (+Final Stand Strength)!
            b = await TowerBattle(players, asc, $"tower-combo-{players}-{asc}");
            wrath = b.Monster<ThingsHumanFaceTowerWrath>();
            lament = b.Monster<ThingsHumanFaceTowerLament>();
            bastion = b.Monster<ThingsHumanFaceTowerBastion>();
            mockery = b.Monster<ThingsHumanFaceTowerMockery>();
            ctrl = wrath.Controller!;

            int expectedShatterGain = asc == 0 ? 1 : 2;
            int expectedFinalStandGain = asc == 0 ? 2 : 3;

            // Shatter Wrath on Player Turn -> Lament emergency-rotates in STUNNED, and all 3 surviving faces gain Shatter Strength!
            b.State.CurrentSide = CombatSide.Player;
            await CreatureCmd.Damage(Choice, wrath.Creature, 99999, ValueProp.Unpowered, b.Players[0].Creature);
            Assert(!wrath.Creature.IsAlive && ctrl.LivingCount == 3 && ctrl.ActiveFace == lament,
                "Shattering Wrath immediately rotates Lament into center.");
            Assert(lament.NextMove.Id == "STUNNED", "Emergency-rotated Lament is stunned for the upcoming Enemy Turn.");
            Assert(lament.Creature.GetPower<StrengthPower>()?.Amount == expectedShatterGain &&
                   bastion.Creature.GetPower<StrengthPower>()?.Amount == expectedShatterGain &&
                   mockery.Creature.GetPower<StrengthPower>()?.Amount == expectedShatterGain,
                $"Shattering Wrath grants +{expectedShatterGain} Strength to all 3 surviving faces.");

            int hpBeforeStunTurn = b.Players[0].Creature.CurrentHp;
            await RunTowerEnemyRoundAsync(b);
            Assert(b.Players[0].Creature.CurrentHp == hpBeforeStunTurn && ctrl.ActiveFace == lament &&
                   ctrl.StayTurnIndex == 0 && lament.NextMove.Id == "WEATHERED_WAIL_MOVE",
                "Stunned entry turn deals 0 damage and preserves Lament's full 2-turn stay starting next round.");

            await RunTowerEnemyRoundAsync(b); // Lament Turn 1 -> Turn 2 should now be COMBO_ROTATE_MOVE!
            Assert(ctrl.ActiveFace == lament && ctrl.StayTurnIndex == 1 && lament.NextMove.Id == "COMBO_ROTATE_MOVE",
                "Once 1 face is defeated, remaining faces roll COMBO_ROTATE_MOVE on Turn 2.");
            Assert(lament.NextMove.Intents.Count == 2 &&
                   lament.NextMove.Intents[0] is SingleAttackIntent &&
                   lament.NextMove.Intents[1] is NextFaceComboAttackIntent,
                "COMBO_ROTATE_MOVE exposes dual attack intents (Starter + NextFaceComboAttackIntent) with no extra BuffIntent.");

            // Clear player Block before combo damage check.
            foreach (var p in b.Players) ClearCreatureBlock(p.Creature);
            int lamentStrBeforeCombo = lament.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            int bastionStrBeforeCombo = bastion.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            int mockeryStrBeforeCombo = mockery.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            int hpBeforeCombo = b.Players[0].Creature.CurrentHp;
            await RunTowerEnemyRoundAsync(b); // Lament strikes -> whip-rotates to Bastion (EntrySealBlock only, no double Block!) -> Bastion follows up (0 extra Combo Strength).
            int expectedComboTotal = (lament.ComboStarterDamage + lamentStrBeforeCombo) + (bastion.ComboFollowUpDamage + bastionStrBeforeCombo);
            Assert(hpBeforeCombo - b.Players[0].Creature.CurrentHp == expectedComboTotal,
                $"Rotational 2-hit combo dealt {hpBeforeCombo - b.Players[0].Creature.CurrentHp}, expected {expectedComboTotal}.");
            Assert(lament.Creature.GetPower<StrengthPower>()?.Amount == lamentStrBeforeCombo &&
                   bastion.Creature.GetPower<StrengthPower>()?.Amount == bastionStrBeforeCombo &&
                   mockery.Creature.GetPower<StrengthPower>()?.Amount == mockeryStrBeforeCombo,
                "Rotational 2-hit combo grants 0 extra Strength to living faces (no early-kill double-scaling).");
            int expectedBastionComboEntryBlock = players == 1 ? bastion.EntrySealBlock : (int)(bastion.EntrySealBlock * players * 1.2m);
            Assert(bastion.Creature.Block == expectedBastionComboEntryBlock,
                $"Bastion combo-entry must grant only EntrySealBlock ({expectedBastionComboEntryBlock}), not double-stacked BulwarkPressBlock (got {bastion.Creature.Block}).");
            Assert(ctrl.ActiveFace == bastion && ctrl.StayTurnIndex == 0 && bastion.NextMove.Id == "BULWARK_PRESS_MOVE",
                "After combo follow-up, Bastion stays centered for its Turn 1 move.");

            // Shatter Bastion -> remaining 2 faces gain Shatter Strength; Mockery rotates in stunned.
            b.State.CurrentSide = CombatSide.Player;
            int mockeryStrBeforeBastionShatter = mockery.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            int lamentStrBeforeBastionShatter = lament.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            await CreatureCmd.Damage(Choice, bastion.Creature, 99999, ValueProp.Unpowered, b.Players[0].Creature);
            Assert(ctrl.ActiveFace == mockery && mockery.NextMove.Id == "STUNNED", "Mockery emergency-rotates in stunned.");
            Assert(mockery.Creature.GetPower<StrengthPower>()?.Amount == mockeryStrBeforeBastionShatter + expectedShatterGain &&
                   lament.Creature.GetPower<StrengthPower>()?.Amount == lamentStrBeforeBastionShatter + expectedShatterGain,
                $"Shattering Bastion grants +{expectedShatterGain} Strength to both surviving faces.");
            await RunTowerEnemyRoundAsync(b); // Mockery recovers from stun -> Turn 1
            await RunTowerEnemyRoundAsync(b); // Mockery Turn 1 -> Turn 2 should combo into Lament (2 alive)
            Assert(mockery.NextMove.Id == "COMBO_ROTATE_MOVE" && mockery.PeekComboFollowUpFace() == lament,
                "With 2 faces alive, Mockery skips shattered Wrath/Bastion (270°/180°) and combos into Lament.");

            // Kill Mockery on Player Turn -> Lament is the LAST surviving face (LivingCount == 1) and gains Shatter Strength!
            b.State.CurrentSide = CombatSide.Player;
            int lamentStrBeforeMockeryShatter = lament.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            await CreatureCmd.Damage(Choice, mockery.Creature, 99999, ValueProp.Unpowered, b.Players[0].Creature);
            Assert(ctrl.LivingCount == 1 && ctrl.ActiveFace == lament && ctrl.TurnsUntilRotation == 0,
                "Last surviving face reports TurnsUntilRotation == 0.");
            int lamentFinalStandBaseStr = lamentStrBeforeMockeryShatter + expectedShatterGain;
            Assert(lament.Creature.GetPower<StrengthPower>()?.Amount == lamentFinalStandBaseStr,
                $"Shattering Mockery grants final face Lament +{expectedShatterGain} Strength.");
            await RunTowerEnemyRoundAsync(b); // Recover from stun
            Assert(lament.NextMove.Id == "WEATHERED_WAIL_MOVE", "Final face rolls Turn 1.");
            await RunTowerEnemyRoundAsync(b); // Turn 1 complete (StayTurnIndex == 1, no Final Stand Strength yet)
            Assert(ctrl.ActiveFace == lament && lament.NextMove.Id == "BLOOD_RAIN_MOVE" &&
                   lament.Creature.GetPower<StrengthPower>()?.Amount == lamentFinalStandBaseStr,
                "Final face rolls standard Turn 2 (no combo rotate when LivingCount == 1) and does not gain Final Stand Strength on Turn 1.");
            await RunTowerEnemyRoundAsync(b); // Turn 2 complete -> loops to Turn 1 and gains Final Stand Strength!
            Assert(ctrl.ActiveFace == lament && lament.NextMove.Id == "WEATHERED_WAIL_MOVE" &&
                   lament.Creature.GetPower<StrengthPower>()?.Amount == lamentFinalStandBaseStr + expectedFinalStandGain,
                $"Final face stays locked in center, loops back to Turn 1, and gains +{expectedFinalStandGain} Final Stand Strength every 2 turns.");

            // Kill final face -> encounter defeated!
            b.State.CurrentSide = CombatSide.Player;
            await CreatureCmd.Damage(Choice, lament.Creature, 99999, ValueProp.Unpowered, b.Players[0].Creature);
            Assert(ctrl.LivingCount == 0 && b.Enemies.Length == 0, "All 4 faces shattered cleanly.");
            DeactivateSyntheticCombat();

            // 2b) Defeating Lament mid-combat strips all player Lamentation stacks and stops held Lament Tears from reapplying.
            b = await TowerBattle(1, asc, $"tower-sorrow-cleanup-{asc}");
            wrath = b.Monster<ThingsHumanFaceTowerWrath>();
            lament = b.Monster<ThingsHumanFaceTowerLament>();
            bastion = b.Monster<ThingsHumanFaceTowerBastion>();
            ctrl = wrath.Controller!;

            b.State.CurrentSide = CombatSide.Player;
            await CreatureCmd.Damage(Choice, wrath.Creature, 99999, ValueProp.Unpowered, b.Players[0].Creature);
            var cleanTear1 = b.State.CreateCard<ThingsLamentTear>(b.Players[0]);
            var cleanTear2 = b.State.CreateCard<ThingsLamentTear>(b.Players[0]);
            await CardPileCmd.AddGeneratedCardsToCombat([cleanTear1, cleanTear2], PileType.Hand, b.Players[0]);
            await cleanTear1.OnTurnEndInHandWrapper(Choice);
            Assert(b.Players[0].Creature.GetPower<ThingsLamentSorrowPower>()?.Amount == 1,
                "Held Lament Tear inflicts 1 Lamentation while Lament lives.");
            await CreatureCmd.Damage(Choice, lament.Creature, 99999, ValueProp.Unpowered, b.Players[0].Creature);
            Assert(!lament.Creature.IsAlive && ctrl.ActiveFace == bastion &&
                   !b.Players[0].Creature.HasPower<ThingsLamentSorrowPower>(),
                "Defeating Lament mid-combat immediately strips Lamentation from players while remaining faces fight on.");
            await cleanTear2.OnTurnEndInHandWrapper(Choice);
            Assert(!b.Players[0].Creature.HasPower<ThingsLamentSorrowPower>(),
                "Holding a leftover Lament Tear after Lament dies does not reapply Lamentation.");
            DeactivateSyntheticCombat();
        }

        // 3) Act 2 Boss 8-turn unmitigated attack budget, dedicated Boss BGM & native tooltip parity check.
        var towerEncounter = ModelDb.Encounter<ThingsHumanFaceTowerBossEncounter>();
        var towerTheme = ResourceLoader.Load<AudioStreamWav>("res://music/human_face_tower/human_face_tower_boss_theme.wav");
        Assert(towerEncounter.CustomBgm == "res://music/human_face_tower/human_face_tower_boss_theme.wav" &&
               towerTheme != null &&
               towerTheme.LoopMode == AudioStreamWav.LoopModeEnum.Forward &&
               towerTheme.LoopEnd > 5_500_000 &&
               towerTheme.MixRate == 48_000 &&
               towerTheme.Stereo,
            $"Human-Faced Tower dedicated Boss BGM mismatch: bgm={towerEncounter.CustomBgm}, loaded={towerTheme != null}, mode={towerTheme?.LoopMode}, end={towerTheme?.LoopEnd}, rate={towerTheme?.MixRate}, stereo={towerTheme?.Stereo}.");
        foreach (int asc in new[] { 0, 20 })
        {
            var b = await TowerBattle(1, asc, $"tower-act2-budget-{asc}");
            var lament = b.Monster<ThingsHumanFaceTowerLament>();
            var bastion = b.Monster<ThingsHumanFaceTowerBastion>();
            var mockery = b.Monster<ThingsHumanFaceTowerMockery>();
            string sighTip = lament.Creature.GetPower<ThingsLamentSighPower>()!.HoverTips.OfType<MegaCrit.Sts2.Core.HoverTips.HoverTip>().First().Description;
            string mockeryTip = mockery.Creature.GetPower<ThingsMockeryEchoPower>()!.HoverTips.OfType<MegaCrit.Sts2.Core.HoverTips.HoverTip>().First().Description;
            string sorrowDesc = ModelDb.Power<ThingsLamentSorrowPower>().Description.GetFormattedText();
            var sorrowSmartLoc = ModelDb.Power<ThingsLamentSorrowPower>().SmartDescription;
            sorrowSmartLoc.Add("Amount", 1m);
            string sorrowSmart = sorrowSmartLoc.GetFormattedText();
            string tearDesc = b.State.CreateCard<ThingsLamentTear>(b.Players[0]).GetDescriptionForPile(PileType.Hand);
            string canonicalSealDesc = ModelDb.Power<ThingsBastionSealPower>().Description.GetFormattedText();
            Assert(sighTip.Contains("[blue]1[/blue]") &&
                   (sighTip.Contains("哀泪") || sighTip.Contains("Lament Tear")) &&
                   (sighTip.Contains("悲叹") || sighTip.Contains("Lamentation")),
                $"Lament passive tooltip should explain Lament Tear and Lamentation: {sighTip}");
            Assert((sorrowDesc.Contains("人面塔") || sorrowDesc.Contains("Visage Tower")) &&
                   (sorrowDesc.Contains("悲叹面") || sorrowDesc.Contains("Lament Visage")) &&
                   sorrowSmart.Contains("[blue]1[/blue]") &&
                   (sorrowSmart.Contains("人面塔") || sorrowSmart.Contains("Visage Tower")) &&
                   (sorrowSmart.Contains("悲叹面") || sorrowSmart.Contains("Lament Visage")),
                $"Lamentation power description should reference Visage Tower, Lament Visage, and +1 damage in SmartDescription: desc={sorrowDesc}; smart={sorrowSmart}");
            Assert(tearDesc.Contains("1") &&
                   (tearDesc.Contains("悲叹") || tearDesc.Contains("Lamentation")),
                $"Lament Tear card description should show 1 Lamentation: {tearDesc}");
            Assert(mockeryTip.Contains($"[blue]{(asc == 0 ? 4 : 5)}[/blue]") &&
                   mockeryTip.Contains("[blue]1[/blue]") &&
                   mockeryTip.Contains("[blue]2[/blue]") &&
                   !mockeryTip.Contains("临时") &&
                   !mockeryTip.Contains("temporary", StringComparison.OrdinalIgnoreCase),
                $"Mockery tooltip should reflect {(asc == 0 ? 4 : 5)} Block, 1 permanent Strength, and 2/turn cap: {mockeryTip}");
            Assert(canonicalSealDesc.Contains("[blue]12[/blue]"),
                $"Canonical Bastion Seal description should reflect 12 EntrySealBlock: {canonicalSealDesc}");

            int hpStart = b.Players[0].Creature.CurrentHp;
            for (int t = 0; t < 8; t++)
                await RunTowerEnemyRoundAsync(b);
            int total8TurnDamage = hpStart - b.Players[0].Creature.CurrentHp;
            int expected8Turn = asc == 0 ? 136 : 155;
            Assert(total8TurnDamage == expected8Turn,
                $"Human-Faced Tower 8-turn unmitigated damage at A{asc} was {total8TurnDamage}, expected {expected8Turn}.");
            DeactivateSyntheticCombat();
        }

        // 4) Regression A (F2 report 27953c5f): ThingsSurrender on Turn 4 Lament must NEVER cause hidden off-center Lament to ghost-attack alongside Bastion on Turn 5!
        {
            var b = await TowerBattle(2, 20, "tower-surrender-ghost-fix");
            var lament = b.Monster<ThingsHumanFaceTowerLament>();
            var bastion = b.Monster<ThingsHumanFaceTowerBastion>();
            var ctrl = lament.Controller!;

            await RunTowerEnemyRoundAsync(b); // T1 Wrath
            await RunTowerEnemyRoundAsync(b); // T2 Wrath -> rotates to Lament
            await RunTowerEnemyRoundAsync(b); // T3 Lament Wail
            Assert(ctrl.ActiveFace == lament && lament.NextMove.Id == "BLOOD_RAIN_MOVE",
                "Lament enters Turn 4 intending BLOOD_RAIN_MOVE.");

            b.State.CurrentSide = CombatSide.Player;
            var surrender = b.State.CreateCard<ThingsSurrender>(b.Players[0]);
            await CardPileCmd.AddGeneratedCardToCombat(surrender, PileType.Hand, null);
            await CardCmd.AutoPlay(Choice, surrender, lament.Creature, skipCardPileVisuals: true);
            Assert(lament.NextMove.Id == "DEBUFF_WEAK", "ThingsSurrender overrides Lament intent to DEBUFF_WEAK.");

            await RunTowerEnemyRoundAsync(b); // T4 Lament plays DEBUFF_WEAK -> rotates to Bastion!
            Assert(ctrl.ActiveFace == bastion && !lament.IsActiveFace && lament.NextMove.Id == "HIDDEN_MOVE",
                $"After Surrender + rotation, hidden Lament must roll HIDDEN_MOVE, got {lament.NextMove.Id}.");

            foreach (var p in b.Players) ClearCreatureBlock(p.Creature);
            int bastionStr = bastion.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            int expectedT5Damage = bastion.BulwarkPressDamage + bastionStr;
            int p0HpBeforeT5 = b.Players[0].Creature.CurrentHp;
            int p1HpBeforeT5 = b.Players[1].Creature.CurrentHp;
            await RunTowerEnemyRoundAsync(b); // T5: ONLY Bastion attacks!
            Assert(p0HpBeforeT5 - b.Players[0].Creature.CurrentHp == expectedT5Damage &&
                   p1HpBeforeT5 - b.Players[1].Creature.CurrentHp == expectedT5Damage,
                $"T5 damage must match Bastion Bulwark Press ({expectedT5Damage}) with zero ghost Blood Rain from hidden Lament (got p0={p0HpBeforeT5 - b.Players[0].Creature.CurrentHp}, p1={p1HpBeforeT5 - b.Players[1].Creature.CurrentHp}).");
            DeactivateSyntheticCombat();
        }

        // 5) Regression B (4P Mockery per-round Strength cap = 2): 4 players repeating same card type in 1 turn must cap at +2 Strength across all faces.
        {
            var b = await TowerBattle(4, 20, "tower-mockery-4p-cap");
            var wrath = b.Monster<ThingsHumanFaceTowerWrath>();
            var mockery = b.Monster<ThingsHumanFaceTowerMockery>();
            var ctrl = wrath.Controller!;

            await ctrl.ForceRotateToForTestAsync(mockery);
            b.State.CurrentSide = CombatSide.Player;
            int baseStr = mockery.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            foreach (var p in b.Players)
            {
                var s1 = b.State.CreateCard<StrikeIronclad>(p);
                var s2 = b.State.CreateCard<StrikeIronclad>(p);
                await CardPileCmd.AddGeneratedCardsToCombat([s1, s2], PileType.Hand, p);
                await CardCmd.AutoPlay(Choice, s1, mockery.Creature, skipCardPileVisuals: true);
                await CardCmd.AutoPlay(Choice, s2, mockery.Creature, skipCardPileVisuals: true);
            }
            int gainedMockeryStr = (mockery.Creature.GetPower<StrengthPower>()?.Amount ?? 0) - baseStr;
            int gainedWrathStr = (wrath.Creature.GetPower<StrengthPower>()?.Amount ?? 0) - baseStr;
            Assert(gainedMockeryStr == 2 && gainedWrathStr == 2,
                $"4P Mockery Echo must cap at +2 Strength per round for all living faces (got Mockery={gainedMockeryStr}, Wrath={gainedWrathStr}).");
            DeactivateSyntheticCombat();
        }

        // 6) Regression C (Osty absorption): Necrobinder Osty absorbing Wrath's unblocked hit must NOT trigger Wrathful Glare Strength.
        {
            var b = await TowerBattle(1, 20, "tower-osty-wrath-glare");
            var wrath = b.Monster<ThingsHumanFaceTowerWrath>();
            var lament = b.Monster<ThingsHumanFaceTowerLament>();
            var pet = b.State.CreateCreature(ModelDb.Monster<MegaCrit.Sts2.Core.Models.Monsters.Osty>().ToMutable(), CombatSide.Player, null);
            pet.PetOwner = b.Players[0];
            b.State.AddCreature(pet);
            pet.SetMaxHpInternal(100);
            pet.SetCurrentHpInternal(100);
            await PowerCmd.Apply<DieForYouPower>(Choice, pet, 1, pet, null);

            ClearCreatureBlock(b.Players[0].Creature);
            int p0HpBefore = b.Players[0].Creature.CurrentHp;
            await RunTowerEnemyRoundAsync(b); // Wrath Heavy Mallet (16) redirected into Osty!
            Assert(b.Players[0].Creature.CurrentHp == p0HpBefore && pet.CurrentHp == 100 - wrath.HeavyMalletDamage,
                $"Osty should absorb Wrath Heavy Mallet ({wrath.HeavyMalletDamage}), got playerLoss={p0HpBefore - b.Players[0].Creature.CurrentHp}, ostyHp={pet.CurrentHp}.");
            Assert((wrath.Creature.GetPower<StrengthPower>()?.Amount ?? 0) == 0 &&
                   (lament.Creature.GetPower<StrengthPower>()?.Amount ?? 0) == 0,
                "Osty absorbing Wrath damage must NOT trigger Wrathful Glare Strength.");
            DeactivateSyntheticCombat();
        }

        // 7) Regression D (Wrath Combo Intent Fidelity): Wrath Combo Starter drawing blood must defer +1 Strength until AFTER NextFace follow-up so actual combo damage matches displayed intents exactly.
        {
            var b = await TowerBattle(1, 20, "tower-wrath-combo-intent");
            var wrath = b.Monster<ThingsHumanFaceTowerWrath>();
            var lament = b.Monster<ThingsHumanFaceTowerLament>();
            var mockery = b.Monster<ThingsHumanFaceTowerMockery>();
            var ctrl = wrath.Controller!;

            // Kill Mockery off-center? No, rotate to Mockery, shatter Mockery -> Wrath rotates in stunned (3 living).
            await ctrl.ForceRotateToForTestAsync(mockery);
            b.State.CurrentSide = CombatSide.Player;
            await CreatureCmd.Damage(Choice, mockery.Creature, 99999, ValueProp.Unpowered, b.Players[0].Creature);
            Assert(ctrl.LivingCount == 3 && ctrl.ActiveFace == wrath && wrath.NextMove.Id == "STUNNED",
                "Shattering Mockery rotates Wrath in stunned with 3 faces alive.");
            await RunTowerEnemyRoundAsync(b); // Stun recovery -> Wrath T1
            await CreatureCmd.GainBlock(b.Players[0].Creature, 999, ValueProp.Unpowered, null);
            await RunTowerEnemyRoundAsync(b); // Wrath T1 blocked (0 Wrath Str) -> T2 rolls COMBO_ROTATE_MOVE!
            Assert(ctrl.ActiveFace == wrath && wrath.NextMove.Id == "COMBO_ROTATE_MOVE",
                "Wrath T2 with 3 faces alive rolls COMBO_ROTATE_MOVE into Lament.");

            int starterPreview = wrath.NextMove.Intents.OfType<SingleAttackIntent>().Single()
                .GetTotalDamage([b.Players[0].Creature], wrath.Creature);
            int followUpPreview = wrath.NextMove.Intents.OfType<NextFaceComboAttackIntent>().Single()
                .GetTotalDamage([b.Players[0].Creature], wrath.Creature);
            int strBeforeCombo = wrath.Creature.GetPower<StrengthPower>()?.Amount ?? 0;

            ClearCreatureBlock(b.Players[0].Creature);
            int hpBeforeWrathCombo = b.Players[0].Creature.CurrentHp;
            await RunTowerEnemyRoundAsync(b); // Wrath starter breaks HP -> deferred +1 Str -> Lament follows up at exact previewed dmg -> +1 Str applied after combo!
            int actualComboLoss = hpBeforeWrathCombo - b.Players[0].Creature.CurrentHp;
            Assert(actualComboLoss == starterPreview + followUpPreview,
                $"Wrath->Lament combo actual damage ({actualComboLoss}) must match previewed intents exactly ({starterPreview} + {followUpPreview} = {starterPreview + followUpPreview}).");
            Assert((wrath.Creature.GetPower<StrengthPower>()?.Amount ?? 0) == strBeforeCombo + 1 &&
                   (lament.Creature.GetPower<StrengthPower>()?.Amount ?? 0) == strBeforeCombo + 1,
                "Wrathful Glare +1 Strength still applies to all living faces right after the combo finishes.");
            DeactivateSyntheticCombat();
        }

        GD.Print("PASS Human-Faced Tower rules: A0/A20, 1p/4p, Act 2 Boss 392/422 HP & 136/155 8-turn budget, balanced shared Strength/Lamentation, Surrender ghost-attack fix, 4p Mockery +2/turn cap, Osty WrathGlare guard, Wrath combo intent fidelity, and Bastion single EntrySealBlock.");
    }
}
