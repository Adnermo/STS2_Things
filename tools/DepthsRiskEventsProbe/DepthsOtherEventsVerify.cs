using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using System.Reflection;
using STS2_Things.Events;
using STS2_Things.Relics;

public partial class DepthsProbeNode
{
    private RunState NewEventTestRun(string seed, int gold = 200, bool withRestSite = false)
    {
        RunState run = NewRun(seed);
        if (withRestSite)
            run.Map = new ProbeRestSiteMap();
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(RunManager.Instance, null);
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        Player player = run.Players[0];
        if (gold > player.Gold)
            PlayerCmd.GainGold(gold - player.Gold, player).GetAwaiter().GetResult();
        else if (gold < player.Gold)
            PlayerCmd.LoseGold(player.Gold - gold, player, GoldLossType.Spent).GetAwaiter().GetResult();
        return run;
    }

    private async Task VerifyAllOtherDepthsEvents(string lang)
    {
        VerifyAllEventMetadata(lang);
        await VerifyRealityAlignedHouses();
        await VerifyShadowCloakroom();
        await VerifyEchoingWell();
        await VerifyPoliteMaw();
        await VerifyMycelialBank();
        await VerifyUnlitFire();
        await VerifyRelicWorkshop();
        await VerifyPotionTasting();
        await VerifyNarrowGate();
        await VerifyMultiplayerPoliteMawAndSafeFallbacks();
    }

    private void VerifyAllEventMetadata(string lang)
    {
        EventModel[] all =
        [
            ModelDb.Event<ThingsRealityAlignedHouses>(),
            ModelDb.Event<ThingsShadowCloakroom>(),
            ModelDb.Event<ThingsEchoingWell>(),
            ModelDb.Event<ThingsPoliteMaw>(),
            ModelDb.Event<ThingsMycelialBank>(),
            ModelDb.Event<ThingsUnlitFire>(),
            ModelDb.Event<ThingsRelicWorkshop>(),
            ModelDb.Event<ThingsPotionTasting>(),
            ModelDb.Event<ThingsNarrowGate>(),
            ModelDb.Event<ThingsBitingChest>(),
            ModelDb.Event<ThingsCrowdedWard>(),
        ];

        foreach (EventModel canonical in all)
        {
            RunState run = NewEventTestRun("meta-" + canonical.Id.Entry, gold: 200, withRestSite: true);
            Player p = run.Players[0];
            EventModel model = Begin<EventModelStub>(p, canonical).GetAwaiter().GetResult();
            foreach (LocString info in model.GameInfoOptions)
            {
                string rendered = info.GetFormattedText();
                Assert(!string.IsNullOrWhiteSpace(rendered) && !rendered.Contains('{'),
                    $"GameInfoOption cleanly formatted ({lang}, {canonical.Id.Entry}): {rendered}");
            }
        }

        foreach (string id in new[] { "THINGS_REALITY_ALIGNED_HOUSES", "THINGS_MYCELIAL_BANK", "THINGS_BITING_CHEST", "THINGS_POLITE_MAW", "THINGS_RELIC_WORKSHOP" })
        {
            var loss = new LocString("events", $"{id}.loss");
            Assert(loss.Exists(), $"RunHistory .loss key exists ({lang}): {id}");
        }
    }

    private async Task<EventModel> Begin<TStub>(Player owner, EventModel canonical) where TStub : class
    {
        var model = (EventModel)canonical.ToMutable();
        MethodInfo method = typeof(EventModel).GetMethods().Single(m => m.Name == nameof(EventModel.BeginEvent));
        object?[] args = method.GetParameters()
            .Select(p => p.ParameterType == typeof(Player) ? (object)owner : p.ParameterType == typeof(bool) ? false : null)
            .ToArray();
        await (Task)method.Invoke(model, args)!;
        foreach (EventOption option in model.CurrentOptions)
        {
            model.DynamicVars.AddTo(option.Description);
            model.DynamicVars.AddTo(option.Title);
            Assert(!option.Description.GetFormattedText().Contains('{'), "Formatted option " + option.TextKey);
            Assert(!string.IsNullOrWhiteSpace(option.Title.GetFormattedText()), "Option title " + option.TextKey);
        }
        return model;
    }

    private async Task VerifyRealityAlignedHouses()
    {
        // 1. Cancel merge & address finish with ABORTED leaving state unchanged; low gold locks MERGE
        RunState runCancelMerge = NewEventTestRun("houses-cancel-merge", gold: 100);
        Player pCancelMerge = runCancelMerge.Players[0];
        int hpCancel = pCancelMerge.Creature.CurrentHp;
        int deckCancel = pCancelMerge.Deck.Cards.Count;
        var evCancelMerge = await Begin<ThingsRealityAlignedHouses>(pCancelMerge);
        Assert(evCancelMerge.CurrentOptions.Count == 4 && !evCancelMerge.CurrentOptions[0].IsLocked,
            "RealityAlignedHouses has 4 options with MERGE unlocked at 100 Gold");
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(_ => [])))
        {
            await evCancelMerge.CurrentOptions[0].Chosen();
            Assert(evCancelMerge.IsFinished && pCancelMerge.Creature.CurrentHp == hpCancel && pCancelMerge.Gold == 100 && pCancelMerge.Deck.Cards.Count == deckCancel,
                "Cancel merge finishes cleanly with state unchanged");
        }

        RunState runLowGold = NewEventTestRun("houses-low-gold", gold: ThingsRealityAlignedHouses.MergeGoldCost - 1);
        var evLowGold = await Begin<ThingsRealityAlignedHouses>(runLowGold.Players[0]);
        Assert(evLowGold.CurrentOptions[0].IsLocked && evLowGold.CurrentOptions[0].TextKey.EndsWith(".MERGE_LOCKED", StringComparison.Ordinal),
            "RealityAlignedHouses locks MERGE below 45 Gold");

        RunState runCancelAddr = NewEventTestRun("houses-cancel-addr", gold: 100);
        Player pCancelAddr = runCancelAddr.Players[0];
        int maxHpCancel = pCancelAddr.Creature.MaxHp;
        var evCancelAddr = await Begin<ThingsRealityAlignedHouses>(pCancelAddr);
        Assert(evCancelAddr.CurrentOptions[1].WillKillPlayer != null, "ADDRESS advertises MaxHP loss");
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(_ => [])))
        {
            await evCancelAddr.CurrentOptions[1].Chosen();
            Assert(evCancelAddr.IsFinished && pCancelAddr.Creature.MaxHp == maxHpCancel && pCancelAddr.Gold == 100,
                "Cancel address finishes cleanly with MaxHP unchanged");
        }

        // Blue Back Door heals 10 HP
        RunState runBlue = NewEventTestRun("houses-blue", gold: 100);
        Player pBlue = runBlue.Players[0];
        await CreatureCmd.SetCurrentHp(pBlue.Creature, 40);
        var evBlue = await Begin<ThingsRealityAlignedHouses>(pBlue);
        Assert(evBlue.CurrentOptions[3].TextKey.EndsWith(".BLUE", StringComparison.Ordinal), "Option 3 is BLUE");
        await evBlue.CurrentOptions[3].Chosen();
        Assert(evBlue.IsFinished && ThingsRealityAlignedHouses.BlueHeal == 10
            && pBlue.Creature.CurrentHp == 40 + ThingsRealityAlignedHouses.BlueHeal && pBlue.Gold == 100,
            "Blue Back Door heals 10 HP with Gold unchanged");

        // 2. Road laps double 4/35 -> 8/70 -> stop = -12 HP, +105 Gold
        RunState runRoad = NewEventTestRun("houses-road", gold: 100);
        Player pRoad = runRoad.Players[0];
        int hpStart = pRoad.Creature.CurrentHp;
        var evRoad = await Begin<ThingsRealityAlignedHouses>(pRoad);
        Assert(evRoad.CurrentOptions[2].WillKillPlayer != null, "ROAD advertises HP damage");
        await evRoad.CurrentOptions[2].Chosen();
        Assert(!evRoad.IsFinished && ThingsRealityAlignedHouses.InitialRoadHpLoss == 4
            && ThingsRealityAlignedHouses.InitialRoadGold == 35
            && pRoad.Creature.CurrentHp == hpStart - 4 && pRoad.Gold == 135,
            "Road lap 1 costs 4 HP and grants 35 Gold");
        Assert(evRoad.CurrentOptions[0].WillKillPlayer != null, "Road CONTINUE advertises doubled HP damage");
        await evRoad.CurrentOptions[0].Chosen();
        Assert(!evRoad.IsFinished && pRoad.Creature.CurrentHp == hpStart - 12 && pRoad.Gold == 205,
            "Road lap 2 costs 8 HP and grants 70 Gold");
        await evRoad.CurrentOptions[1].Chosen();
        Assert(evRoad.IsFinished, "Road STOP ends event cleanly");

        // 3. Merge spends 45 Gold (0 HP loss), reduces count by 1 & upgrades keeper; Address -5 MaxHP + Upgrade + PerfectFit
        RunState runMerge = NewEventTestRun("houses-merge", gold: 100);
        Player pMerge = runMerge.Players[0];
        int mergeHpBefore = pMerge.Creature.CurrentHp;
        int initialCount = pMerge.Deck.Cards.Count;
        var evMerge = await Begin<ThingsRealityAlignedHouses>(pMerge);
        Assert(evMerge.CurrentOptions[0].WillKillPlayer == null, "MERGE has no HP damage warning");
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(cards => cards.Take(1))))
            await evMerge.CurrentOptions[0].Chosen();
        Assert(evMerge.IsFinished && ThingsRealityAlignedHouses.MergeGoldCost == 45
            && pMerge.Gold == 100 - ThingsRealityAlignedHouses.MergeGoldCost
            && pMerge.Creature.CurrentHp == mergeHpBefore
            && pMerge.Deck.Cards.Count == initialCount - 1 && pMerge.Deck.Cards.Any(c => c.IsUpgraded),
            "Merge spends 45 Gold (0 HP loss) and folds duplicate into Upgraded copy");

        RunState runAddr = NewEventTestRun("houses-address");
        Player pAddr = runAddr.Players[0];
        int maxHpBefore = pAddr.Creature.MaxHp;
        var evAddr = await Begin<ThingsRealityAlignedHouses>(pAddr);
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(cards => cards.Take(1))))
            await evAddr.CurrentOptions[1].Chosen();
        Assert(evAddr.IsFinished && ThingsRealityAlignedHouses.AddressMaxHpLoss == 5
            && pAddr.Creature.MaxHp == maxHpBefore - ThingsRealityAlignedHouses.AddressMaxHpLoss
            && pAddr.Deck.Cards.Any(c => c.IsUpgraded && c.Enchantment is PerfectFit),
            "Address deducts 5 MaxHP and applies Upgrade + PerfectFit");
    }

    private async Task VerifyShadowCloakroom()
    {
        // Lock check with 0 Gold: DEPOSIT & SWAP_COAT locked -> anti-softlock LEAVE exposed (no CLAIM_LOST)
        RunState runLocked = NewEventTestRun("cloakroom-lock", gold: 0);
        var evLocked = await Begin<ThingsShadowCloakroom>(runLocked.Players[0]);
        Assert(evLocked.CurrentOptions.Count == 3
            && evLocked.CurrentOptions[0].IsLocked
            && evLocked.CurrentOptions[1].IsLocked
            && !evLocked.CurrentOptions[2].IsLocked
            && evLocked.CurrentOptions[2].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal),
            "ShadowCloakroom with 0 Gold locks both paid options and exposes anti-softlock LEAVE");
        await evLocked.CurrentOptions[2].Chosen();
        Assert(evLocked.IsFinished, "ShadowCloakroom fallback LEAVE finishes cleanly");

        // Cancel deposit / swap spends 0 Gold, normally shows 2 options without LEAVE
        RunState runCancel = NewEventTestRun("cloakroom-cancel", gold: 100);
        Player pCancel = runCancel.Players[0];
        int deckBefore = pCancel.Deck.Cards.Count;
        var evCancel = await Begin<ThingsShadowCloakroom>(pCancel);
        Assert(evCancel.CurrentOptions.Count == 2
            && !evCancel.CurrentOptions[0].IsLocked
            && !evCancel.CurrentOptions[1].IsLocked,
            "ShadowCloakroom with 100 Gold shows 2 unlocked options [DEPOSIT, SWAP_COAT]");
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(_ => [])))
        {
            await evCancel.CurrentOptions[0].Chosen();
            await evCancel.CurrentOptions[1].Chosen();
            Assert(!evCancel.IsFinished && pCancel.Gold == 100 && pCancel.Deck.Cards.Count == deckBefore,
                "Cancelable Deposit/Swap spend 0 Gold");
        }

        // Deposit (25G) grants Claim Ticket & locks on revisit
        RunState runDep = NewEventTestRun("cloakroom-deposit", gold: 100);
        Player pDep = runDep.Players[0];
        var evDep = await Begin<ThingsShadowCloakroom>(pDep);
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(cards => cards.Take(1))))
            await evDep.CurrentOptions[0].Chosen();
        Assert(evDep.IsFinished && ThingsShadowCloakroom.DepositCost == 25
            && pDep.Gold == 100 - ThingsShadowCloakroom.DepositCost
            && pDep.GetRelic<ThingsShadowClaimTicket>() != null,
            "Deposit spends 25G and grants Claim Ticket");
        var evDepAgain = await Begin<ThingsShadowCloakroom>(pDep);
        Assert(evDepAgain.CurrentOptions[0].IsLocked, "Already storing locks Deposit");

        // Swap Coat (60G) transforms card to an Upgraded Colorless card
        RunState runSwap = NewEventTestRun("cloakroom-swap", gold: 100);
        Player pSwap = runSwap.Players[0];
        CardModel victim = pSwap.Deck.Cards.First(c => c.IsTransformable);
        var evSwap = await Begin<ThingsShadowCloakroom>(pSwap);
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(cards => [cards.Contains(victim) ? victim : cards[0]])))
            await evSwap.CurrentOptions[1].Chosen();
        CardModel? transformed = pSwap.Deck.Cards.FirstOrDefault(c => c.Pool is ColorlessCardPool);
        Assert(evSwap.IsFinished && ThingsShadowCloakroom.SwapCost == 60
            && pSwap.Gold == 100 - ThingsShadowCloakroom.SwapCost
            && !pSwap.Deck.Cards.Contains(victim)
            && transformed != null
            && (!transformed.IsUpgradable || transformed.IsUpgraded),
            "Swap Coat spends 60G and Transforms into an Upgraded Colorless card");
    }

    private async Task VerifyEchoingWell()
    {
        RunState runLocked = NewEventTestRun("well-lock", gold: 0);
        var evLocked = await Begin<ThingsEchoingWell>(runLocked.Players[0]);
        Assert(evLocked.CurrentOptions.Count == 3 && !evLocked.CurrentOptions[0].IsLocked
            && evLocked.CurrentOptions[1].IsLocked && !evLocked.CurrentOptions[2].IsLocked
            && evLocked.CurrentOptions[2].TextKey.EndsWith(".LISTEN", StringComparison.Ordinal),
            "EchoingWell has 3 options, locks Spiral at 0 Gold, and exposes LISTEN");

        // Cancel RECORD/SPIRAL keeps state unchanged; LISTEN heals 10 HP
        RunState runListen = NewEventTestRun("well-listen", gold: 100);
        Player pListen = runListen.Players[0];
        await CreatureCmd.SetCurrentHp(pListen.Creature, 40);
        var evListen = await Begin<ThingsEchoingWell>(pListen);
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(_ => [])))
        {
            await evListen.CurrentOptions[0].Chosen();
            await evListen.CurrentOptions[1].Chosen();
            Assert(!evListen.IsFinished && pListen.Gold == 100, "Cancel Record/Spiral preserves Gold");
        }
        await evListen.CurrentOptions[2].Chosen();
        Assert(evListen.IsFinished && ThingsEchoingWell.ListenHeal == 10
            && pListen.Creature.CurrentHp == 40 + ThingsEchoingWell.ListenHeal && pListen.Gold == 100,
            "EchoingWell LISTEN heals 10 HP with Gold unchanged");

        // SPIRAL (-65G, enchants Strike/Defend with Spiral)
        RunState runSpiral = NewEventTestRun("well-spiral", gold: 100);
        Player pSpiral = runSpiral.Players[0];
        var evSpiral = await Begin<ThingsEchoingWell>(pSpiral);
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(cards => cards.Take(1))))
            await evSpiral.CurrentOptions[1].Chosen();
        Assert(evSpiral.IsFinished && ThingsEchoingWell.SpiralCost == 65
            && pSpiral.Gold == 100 - ThingsEchoingWell.SpiralCost
            && pSpiral.Deck.Cards.Any(c => c.Enchantment is Spiral),
            "Carve Spiral costs 65G and enchants Basic card with Spiral");

        // RECORD removes 1 card and grants Bottled Echo
        RunState runRecord = NewEventTestRun("well-record", gold: 100);
        Player pRecord = runRecord.Players[0];
        int countBefore = pRecord.Deck.Cards.Count;
        var evRecord = await Begin<ThingsEchoingWell>(pRecord);
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(cards => cards.Take(1))))
            await evRecord.CurrentOptions[0].Chosen();
        Assert(evRecord.IsFinished && pRecord.Deck.Cards.Count == countBefore - 1
            && pRecord.GetRelic<ThingsBottledEcho>() != null,
            "Record removes card and grants Bottled Echo");
    }

    private async Task VerifyPoliteMaw()
    {
        RunState runAttack = NewEventTestRun("maw-attack", gold: 50);
        Player pAttack = runAttack.Players[0];
        int attackHpBefore = pAttack.Creature.CurrentHp;
        int attackDeckBefore = pAttack.Deck.Cards.Count;
        var evAttack = await Begin<ThingsPoliteMaw>(pAttack);
        Assert(evAttack.CurrentOptions.Count == 4
            && evAttack.CurrentOptions.All(o => !o.TextKey.EndsWith(".LEAVE", StringComparison.Ordinal))
            && evAttack.CurrentOptions[0].WillKillPlayer == null,
            "PoliteMaw exposes 4 feeding options without LEAVE normally and ATTACK has no HP loss");
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(cards => cards.Take(1))))
            await evAttack.CurrentOptions[0].Chosen();
        Assert(evAttack.IsFinished && pAttack.Deck.Cards.Count == attackDeckBefore - 1
            && pAttack.Creature.CurrentHp == attackHpBefore,
            "PoliteMaw ATTACK removes 1 Attack with 0 HP loss");

        RunState runSkill = NewEventTestRun("maw-skill", gold: 50);
        Player pSkill = runSkill.Players[0];
        await CardPileCmd.Add(runSkill.CreateCard<Inflame>(pSkill), PileType.Deck);
        await CardPileCmd.AddCurseToDeck<Injury>(pSkill);
        int skillHpBefore = pSkill.Creature.CurrentHp;
        int skillDeckBefore = pSkill.Deck.Cards.Count;
        var evSkill = await Begin<ThingsPoliteMaw>(pSkill);
        Assert(evSkill.CurrentOptions.Count == 4 && evSkill.CurrentOptions.All(o => !o.IsLocked)
            && evSkill.CurrentOptions.All(o => !o.TextKey.EndsWith(".LEAVE", StringComparison.Ordinal)),
            "PoliteMaw unlocks all 4 feeding options with Attack/Skill/Power/Curse and omits LEAVE");
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(cards => cards.Take(1))))
            await evSkill.CurrentOptions[1].Chosen();
        Assert(evSkill.IsFinished && ThingsPoliteMaw.SkillGold == 75
            && pSkill.Deck.Cards.Count == skillDeckBefore - 1
            && pSkill.Creature.CurrentHp == skillHpBefore && pSkill.Gold == 50 + ThingsPoliteMaw.SkillGold,
            "PoliteMaw SKILL removes 1 Skill with 0 HP loss and grants +75 Gold");

        RunState runPower = NewEventTestRun("maw-power", gold: 50);
        Player pPower = runPower.Players[0];
        await CardPileCmd.Add(runPower.CreateCard<Inflame>(pPower), PileType.Deck);
        int powerMaxHpBefore = pPower.Creature.MaxHp;
        int powerDeckBefore = pPower.Deck.Cards.Count;
        int powerRelicsBefore = pPower.Relics.Count;
        var evPower = await Begin<ThingsPoliteMaw>(pPower);
        Assert(evPower.CurrentOptions[2].WillKillPlayer == null, "PoliteMaw POWER has no MaxHP loss");
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(cards => cards.Take(1))))
            await evPower.CurrentOptions[2].Chosen();
        Assert(evPower.IsFinished && pPower.Deck.Cards.Count == powerDeckBefore - 1
            && pPower.Creature.MaxHp >= powerMaxHpBefore
            && pPower.Relics.Count == powerRelicsBefore + 1
            && pPower.Relics.Last().Rarity == RelicRarity.Uncommon,
            "PoliteMaw POWER removes 1 Power with 0 MaxHP loss and grants Uncommon relic");

        RunState runLeave = NewEventTestRun("maw-leave", gold: 50);
        Player pLeave = runLeave.Players[0];
        var evStarter = await Begin<ThingsPoliteMaw>(pLeave);
        Assert(evStarter.CurrentOptions.Count == 4
            && !evStarter.CurrentOptions[0].IsLocked && !evStarter.CurrentOptions[1].IsLocked
            && evStarter.CurrentOptions[2].IsLocked && evStarter.CurrentOptions[3].IsLocked
            && evStarter.CurrentOptions.All(o => !o.TextKey.EndsWith(".LEAVE", StringComparison.Ordinal)),
            "Starter deck locks Power & Curse while Attack/Skill stay unlocked and omits LEAVE (4 options)");

        // When all 4 feeding options are locked party-wide (<= 1 card in deck), LEAVE appears as 5th option
        await CardPileCmd.RemoveFromDeck(pLeave.Deck.Cards.Skip(1).ToList());
        int leaveHpBefore = pLeave.Creature.CurrentHp;
        int leaveDeckBefore = pLeave.Deck.Cards.Count;
        var evLeave = await Begin<ThingsPoliteMaw>(pLeave);
        Assert(evLeave.CurrentOptions.Count == 5
            && evLeave.CurrentOptions[0].IsLocked && evLeave.CurrentOptions[1].IsLocked
            && evLeave.CurrentOptions[2].IsLocked && evLeave.CurrentOptions[3].IsLocked
            && !evLeave.CurrentOptions[4].IsLocked && evLeave.CurrentOptions[4].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal),
            "PoliteMaw adds LEAVE as 5th option when all 4 feeding options are locked party-wide");
        await evLeave.CurrentOptions[4].Chosen();
        Assert(evLeave.IsFinished && pLeave.Gold == 50 && pLeave.Creature.CurrentHp == leaveHpBefore
            && pLeave.Deck.Cards.Count == leaveDeckBefore,
            "PoliteMaw all-locked LEAVE finishes with Gold, HP, and deck unchanged");
    }

    private async Task VerifyMycelialBank()
    {
        RunState runShort = NewEventTestRun("bank-short");
        Player pShort = runShort.Players[0];
        int hpBefore = pShort.Creature.CurrentHp;
        var evShort = await Begin<ThingsMycelialBank>(pShort);
        Assert(evShort.CurrentOptions.Count == 2
            && evShort.CurrentOptions.All(o => !o.TextKey.EndsWith(".LEAVE", StringComparison.Ordinal))
            && evShort.CurrentOptions[0].WillKillPlayer != null && evShort.CurrentOptions[1].WillKillPlayer != null,
            "MycelialBank exposes 2 deposit options normally (no LEAVE) advertising HP/MaxHP loss");
        await evShort.CurrentOptions[0].Chosen();
        var depShort = pShort.GetRelic<ThingsMycelialDeposit>();
        Assert(evShort.IsFinished && pShort.Creature.CurrentHp == hpBefore - 10 && depShort != null
            && depShort.PaymentsRemaining == 3 && ThingsMycelialDeposit.ShortRepayment == 8,
            "MycelialBank SHORT costs 10 HP for 3x8 repayment");

        // Owning deposit locks both SHORT & LONG -> LEAVE appears as 3rd fallback option
        var evOwned = await Begin<ThingsMycelialBank>(pShort);
        Assert(evOwned.CurrentOptions.Count == 3
            && evOwned.CurrentOptions[0].IsLocked && evOwned.CurrentOptions[1].IsLocked
            && !evOwned.CurrentOptions[2].IsLocked && evOwned.CurrentOptions[2].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal),
            "MycelialBank exposes LEAVE as 3rd option when player already holds a deposit");

        RunState runLong = NewEventTestRun("bank-long");
        Player pLong = runLong.Players[0];
        int maxHpBefore = pLong.Creature.MaxHp;
        var evLong = await Begin<ThingsMycelialBank>(pLong);
        Assert(evLong.CurrentOptions.Count == 2, "MycelialBank LONG run exposes 2 options normally");
        await evLong.CurrentOptions[1].Chosen();
        Assert(evLong.IsFinished && pLong.Creature.MaxHp == maxHpBefore - 6
            && pLong.GetRelic<ThingsMycelialDeposit>() != null && ThingsMycelialDeposit.LongRepayment == 15,
            "MycelialBank LONG costs 6 MaxHP for +15 MaxHP after Boss");

        // Low HP & MaxHP locks both SHORT & LONG -> LEAVE appears as 3rd fallback option
        RunState runLeave = NewEventTestRun("bank-leave");
        Player pLeave = runLeave.Players[0];
        pLeave.Creature.SetMaxHpInternal(ThingsMycelialDeposit.LongPrincipal);
        pLeave.Creature.SetCurrentHpInternal(ThingsMycelialDeposit.LongPrincipal);
        int leaveMaxBefore = pLeave.Creature.MaxHp;
        int leaveHpBefore = pLeave.Creature.CurrentHp;
        var evLeave = await Begin<ThingsMycelialBank>(pLeave);
        Assert(evLeave.CurrentOptions.Count == 3
            && evLeave.CurrentOptions[0].IsLocked && evLeave.CurrentOptions[1].IsLocked
            && !evLeave.CurrentOptions[2].IsLocked && evLeave.CurrentOptions[2].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal),
            "MycelialBank exposes LEAVE as 3rd option when !CanShort && !CanLong");
        await evLeave.CurrentOptions[2].Chosen();
        Assert(evLeave.IsFinished && pLeave.Creature.MaxHp == leaveMaxBefore
            && pLeave.Creature.CurrentHp == leaveHpBefore
            && pLeave.GetRelic<ThingsMycelialDeposit>() == null,
            "MycelialBank fallback LEAVE finishes with MaxHP/HP unchanged and no deposit relic");
    }

    private async Task VerifyUnlitFire()
    {
        // 1. Cancel BORROW smith returns to 2 options without healing, upgrading, or granting Ember Pact
        RunState runBorrow = NewEventTestRun("fire-borrow", gold: 60, withRestSite: true);
        Player pBorrow = runBorrow.Players[0];
        await CreatureCmd.SetCurrentHp(pBorrow.Creature, 40);
        int expectedHeal = (int)HealRestSiteOption.GetHealAmount(pBorrow);
        int upgradedBefore = pBorrow.Deck.Cards.Count(c => c.IsUpgraded);
        var evBorrow = await Begin<ThingsUnlitFire>(pBorrow);
        Assert(evBorrow.CurrentOptions.Count == 2 && !evBorrow.CurrentOptions[0].IsLocked && !evBorrow.CurrentOptions[1].IsLocked,
            "UnlitFire exposes 2 merged options when RestSite ahead");

        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(_ => [])))
        {
            await evBorrow.CurrentOptions[0].Chosen();
            Assert(!evBorrow.IsFinished && evBorrow.CurrentOptions.Count == 2
                && pBorrow.Creature.CurrentHp == 40
                && pBorrow.Deck.Cards.Count(c => c.IsUpgraded) == upgradedBefore
                && pBorrow.GetRelic<ThingsBorrowedEmber>() == null,
                "Canceling UnlitFire BORROW smith preserves HP, cards, and Ember Pact");
        }

        // 2. Confirm BORROW rests (heals 30% MaxHP) + smiths 1 card + grants debt Ember Pact
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(cards => cards.Take(1))))
        {
            await evBorrow.CurrentOptions[0].Chosen();
        }
        var debtEmber = pBorrow.GetRelic<ThingsBorrowedEmber>();
        Assert(evBorrow.IsFinished
            && pBorrow.Creature.CurrentHp == 40 + expectedHeal
            && pBorrow.Deck.Cards.Count(c => c.IsUpgraded) == upgradedBefore + 1
            && debtEmber != null && !debtEmber.Kindled && debtEmber.State == 0,
            "UnlitFire BORROW rests, upgrades 1 card, and grants debt Ember Pact");

        // 3. Fallback when deck has no upgradable cards still lets player rest + take debt Ember Pact
        RunState runNoSmith = NewEventTestRun("fire-no-smith", gold: 60, withRestSite: true);
        Player pNoSmith = runNoSmith.Players[0];
        await CreatureCmd.SetCurrentHp(pNoSmith.Creature, 40);
        foreach (var c in pNoSmith.Deck.Cards.Where(c => c.IsUpgradable).ToList()) CardCmd.Upgrade(c);
        var evNoSmith = await Begin<ThingsUnlitFire>(pNoSmith);
        Assert(!evNoSmith.CurrentOptions[0].IsLocked, "UnlitFire option 0 stays available when no upgradable cards remain");
        await evNoSmith.CurrentOptions[0].Chosen();
        var fallbackEmber = pNoSmith.GetRelic<ThingsBorrowedEmber>();
        Assert(evNoSmith.IsFinished && pNoSmith.Creature.CurrentHp == 40 + expectedHeal && fallbackEmber != null && !fallbackEmber.Kindled,
            "UnlitFire REST fallback heals and grants debt Ember Pact");

        // 4. Option 1 (FUEL): 40G -> +25 next RestSite Ember Pact (2 options only, CHARCOAL removed)
        RunState runFuel = NewEventTestRun("fire-fuel", gold: 100, withRestSite: true);
        Player pFuel = runFuel.Players[0];
        var evFuel = await Begin<ThingsUnlitFire>(pFuel);
        Assert(evFuel.CurrentOptions.Count == 2
            && !evFuel.CurrentOptions[0].IsLocked
            && !evFuel.CurrentOptions[1].IsLocked,
            "UnlitFire exposes 2 options [BORROW, FUEL] without CHARCOAL");
        await evFuel.CurrentOptions[1].Chosen();
        var ember = pFuel.GetRelic<ThingsBorrowedEmber>();
        Assert(evFuel.IsFinished && ThingsUnlitFire.FuelCost == 40
            && pFuel.Gold == 100 - ThingsUnlitFire.FuelCost
            && ember != null && ember.Kindled && ThingsBorrowedEmber.KindledHeal == 25,
            "UnlitFire FUEL spends 40G and grants +25 Ember Pact");

        // Re-entering with existing Ember Pact locks both BORROW and FUEL -> exposes anti-softlock LEAVE
        var evLocked = await Begin<ThingsUnlitFire>(pFuel);
        Assert(evLocked.CurrentOptions.Count == 3
            && evLocked.CurrentOptions[0].IsLocked
            && evLocked.CurrentOptions[1].IsLocked
            && !evLocked.CurrentOptions[2].IsLocked
            && evLocked.CurrentOptions[2].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal),
            "UnlitFire exposes anti-softlock LEAVE when both BORROW and FUEL are locked");
        await evLocked.CurrentOptions[2].Chosen();
        Assert(evLocked.IsFinished, "UnlitFire fallback LEAVE finishes cleanly");
    }

    private async Task VerifyRelicWorkshop()
    {
        RunState runTrade = NewEventTestRun("workshop-trade", gold: 100);
        Player pTrade = runTrade.Players[0];
        await RelicCmd.Obtain(ModelDb.Relic<Vajra>().ToMutable(), pTrade);
        int relicsBefore = pTrade.Relics.Count;
        var evTrade = await Begin<ThingsRelicWorkshop>(pTrade);
        await evTrade.CurrentOptions[0].Chosen(); // SELECT_TRADE
        await evTrade.CurrentOptions[0].Chosen(); // TRADE Vajra
        Assert(evTrade.IsFinished && ThingsRelicWorkshop.TradeCost == 50
            && pTrade.Gold == 100 - ThingsRelicWorkshop.TradeCost
            && pTrade.Relics.Count == relicsBefore
            && pTrade.Relics.Last().Rarity == RelicRarity.Uncommon,
            "RelicWorkshop TRADE costs 50G and grants an Uncommon relic");

        RunState runSell = NewEventTestRun("workshop-sell", gold: 50);
        Player pSell = runSell.Players[0];
        await RelicCmd.Obtain(ModelDb.Relic<Anchor>().ToMutable(), pSell);
        int sellCountBefore = pSell.Relics.Count;
        var evSell = await Begin<ThingsRelicWorkshop>(pSell);
        await evSell.CurrentOptions[1].Chosen(); // SELECT_SELL
        await evSell.CurrentOptions[0].Chosen(); // SELL Anchor
        Assert(evSell.IsFinished && ThingsRelicWorkshop.SaleGold == 180
            && pSell.Gold == 50 + ThingsRelicWorkshop.SaleGold
            && pSell.Relics.Count == sellCountBefore - 1,
            "RelicWorkshop SELL grants +180 Gold");

        RunState runReforge = NewEventTestRun("workshop-reforge", gold: 0);
        Player pRef = runReforge.Players[0];
        int refHpBefore = pRef.Creature.CurrentHp;
        CardModel first = pRef.Deck.Cards[0];
        var evRef = await Begin<ThingsRelicWorkshop>(pRef);
        Assert(evRef.CurrentOptions.Count == 4
            && evRef.CurrentOptions[2].TextKey.EndsWith(".REFORGE", StringComparison.Ordinal)
            && evRef.CurrentOptions[2].WillKillPlayer == null
            && evRef.CurrentOptions[3].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal)
            && evRef.CurrentOptions[3].WillKillPlayer != null,
            "RelicWorkshop exposes free REFORGE and 5-damage LEAVE");
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(_ => [])))
        {
            await evRef.CurrentOptions[2].Chosen();
            Assert(!evRef.IsFinished && pRef.Creature.CurrentHp == refHpBefore && pRef.Deck.Cards.Contains(first),
                "Cancel reforge stays on initial page without card loss");
        }
        using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(_ => [first])))
            await evRef.CurrentOptions[2].Chosen();
        Assert(evRef.IsFinished && pRef.Creature.CurrentHp == refHpBefore && !pRef.Deck.Cards.Contains(first),
            "Reforge transforms 1 deck card with 0 HP loss");

        // Empty deck omits REFORGE and keeps LEAVE (5 HP damage) at index 2
        RunState runLeave = NewEventTestRun("workshop-leave");
        Player pLeave = runLeave.Players[0];
        await CardPileCmd.RemoveFromDeck(pLeave.Deck.Cards.ToList());
        await CreatureCmd.SetCurrentHp(pLeave.Creature, 40);
        var evLeave = await Begin<ThingsRelicWorkshop>(pLeave);
        Assert(evLeave.CurrentOptions.Count == 3
            && evLeave.CurrentOptions[2].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal)
            && evLeave.CurrentOptions[2].WillKillPlayer != null
            && !evLeave.CurrentOptions[2].WillKillPlayer!(pLeave),
            "Empty deck RelicWorkshop exposes 5-damage LEAVE at index 2");
        await evLeave.CurrentOptions[2].Chosen();
        Assert(evLeave.IsFinished
            && ThingsRelicWorkshop.LeaveDamage == 5
            && pLeave.Creature.CurrentHp == 40 - ThingsRelicWorkshop.LeaveDamage
            && evLeave.Description != null
            && evLeave.Description.GetRawText() == new LocString("events", "THINGS_RELIC_WORKSHOP.pages.LEAVE.description").GetRawText(),
            "RelicWorkshop LEAVE deals 5 HP damage and uses LEAVE.description when non-lethal");

        // Lethal LEAVE when HP <= 5 kills player and uses LEAVE.loss
        RunState runLeaveLethal = NewEventTestRun("workshop-leave-lethal");
        Player pLeaveLethal = runLeaveLethal.Players[0];
        await CreatureCmd.SetCurrentHp(pLeaveLethal.Creature, ThingsRelicWorkshop.LeaveDamage);
        var evLeaveLethal = await Begin<ThingsRelicWorkshop>(pLeaveLethal);
        Assert(evLeaveLethal.CurrentOptions.Count == 4
            && evLeaveLethal.CurrentOptions[3].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal)
            && evLeaveLethal.CurrentOptions[3].WillKillPlayer!(pLeaveLethal),
            "RelicWorkshop LEAVE advertises lethal WillKillPlayer when HP <= 5");
        await evLeaveLethal.CurrentOptions[3].Chosen();
        Assert(evLeaveLethal.IsFinished
            && pLeaveLethal.Creature.IsDead
            && evLeaveLethal.Description != null
            && evLeaveLethal.Description.GetRawText() == new LocString("events", "THINGS_RELIC_WORKSHOP.pages.LEAVE.loss").GetRawText(),
            "RelicWorkshop LEAVE is lethal at HP <= 5 and uses LEAVE.loss");

        // Trapped low-HP peer (0 tradable relics, 0 transformable cards, HP <= 5) receives 0-damage LEAVE_SAFE instead of unavoidable death
        RunState runTrapped = NewEventTestRun("workshop-trapped-safe-leave");
        Player pTrapped = runTrapped.Players[0];
        await CardPileCmd.RemoveFromDeck(pTrapped.Deck.Cards.ToList());
        foreach (RelicModel r in pTrapped.Relics.Where(r => r.IsTradable).ToList())
            await RelicCmd.Remove(r);
        await CreatureCmd.SetCurrentHp(pTrapped.Creature, ThingsRelicWorkshop.LeaveDamage);
        var evTrapped = await Begin<ThingsRelicWorkshop>(pTrapped);
        Assert(evTrapped.CurrentOptions.Count == 3
            && evTrapped.CurrentOptions[0].IsLocked
            && evTrapped.CurrentOptions[1].IsLocked
            && !evTrapped.CurrentOptions[2].IsLocked
            && evTrapped.CurrentOptions[2].TextKey.EndsWith(".LEAVE_SAFE", StringComparison.Ordinal)
            && evTrapped.CurrentOptions[2].WillKillPlayer == null,
            "Trapped low-HP peer with no relics/cards gets 0-damage LEAVE_SAFE");
        await evTrapped.CurrentOptions[2].Chosen();
        Assert(evTrapped.IsFinished && !pTrapped.Creature.IsDead && pTrapped.Creature.CurrentHp == ThingsRelicWorkshop.LeaveDamage,
            "RelicWorkshop LEAVE_SAFE exits cleanly with 0 damage");
    }

    private async Task VerifyPotionTasting()
    {
        RunState runSample = NewEventTestRun("potion-sample", gold: 0);
        Player pSample = runSample.Players[0];
        await CreatureCmd.SetCurrentHp(pSample.Creature, 40);
        var evSample = await Begin<ThingsPotionTasting>(pSample);
        Assert(evSample.CurrentOptions.Count == 3 && !evSample.CurrentOptions[0].IsLocked
            && evSample.CurrentOptions[0].TextKey.EndsWith(".SAMPLE", StringComparison.Ordinal)
            && evSample.CurrentOptions[0].WillKillPlayer == null
            && evSample.CurrentOptions.All(o => !o.TextKey.EndsWith(".LEAVE", StringComparison.Ordinal)),
            "PotionTasting exposes 3 options with free SAMPLE unlocked and no direct LEAVE");
        await evSample.CurrentOptions[0].Chosen(); // SAMPLE (free 1 random potion)
        Assert(evSample.IsFinished && pSample.Creature.CurrentHp == 40,
            "PotionTasting SAMPLE finishes with 0 HP loss");

        RunState runBuy = NewEventTestRun("potion-buy", gold: 100);
        Player pBuy = runBuy.Players[0];
        await CreatureCmd.SetCurrentHp(pBuy.Creature, 40);
        var evBuy = await Begin<ThingsPotionTasting>(pBuy);
        await evBuy.CurrentOptions[1].Chosen(); // BUY (-60G, 2 potions, no heal)
        Assert(evBuy.IsFinished && ThingsPotionTasting.PairCost == 60
            && pBuy.Gold == 100 - ThingsPotionTasting.PairCost && pBuy.Creature.CurrentHp == 40,
            "PotionTasting BUY spends 60G without healing");

        RunState runBarter = NewEventTestRun("potion-barter", gold: 0);
        Player pBarter = runBarter.Players[0];
        await PotionCmd.TryToProcure<PotionShapedRock>(pBarter);
        PotionModel offeredPotion = pBarter.Potions.First();
        int maxHpBefore = pBarter.Creature.MaxHp;
        var evBarter = await Begin<ThingsPotionTasting>(pBarter);
        await evBarter.CurrentOptions[2].Chosen(); // PAYMENT page
        await evBarter.CurrentOptions[0].Chosen(); // GIVE potion -> discards 1 potion, 0 MaxHP loss, 2 potions
        Assert(evBarter.IsFinished && !pBarter.Potions.Contains(offeredPotion)
            && pBarter.Creature.MaxHp == maxHpBefore,
            "PotionTasting BARTER discards offered potion with 0 MaxHP loss");

        // Full potion belt: Option 0 stays unlocked SAMPLE (no WATER / no SAMPLE_LOCKED) and BARTER stays unlocked
        RunState runFullBelt = NewEventTestRun("potion-full-belt", gold: 0);
        Player pFullBelt = runFullBelt.Players[0];
        while (pFullBelt.HasOpenPotionSlots)
            await PotionCmd.TryToProcure<PotionShapedRock>(pFullBelt);
        var evFullBelt = await Begin<ThingsPotionTasting>(pFullBelt);
        Assert(!pFullBelt.HasOpenPotionSlots
            && evFullBelt.CurrentOptions.Count == 3
            && !evFullBelt.CurrentOptions[0].IsLocked
            && evFullBelt.CurrentOptions[0].TextKey.EndsWith(".SAMPLE", StringComparison.Ordinal)
            && !evFullBelt.CurrentOptions[2].IsLocked,
            "PotionTasting keeps SAMPLE unlocked even when potion belt is full (no WATER)");
        // Freeing a slot (as the player can in NRewardsScreen) lets full-belt SAMPLE complete cleanly in TestMode
        await PotionCmd.Discard(pFullBelt.Potions.First());
        await evFullBelt.CurrentOptions[0].Chosen();
        Assert(evFullBelt.IsFinished, "PotionTasting full-belt SAMPLE completes cleanly once a slot is freed");

        // Under Sozu: IsAllowed false for solo; if entered (co-op), all 3 lock and anti-softlock LEAVE appears
        RunState runSozu = NewEventTestRun("potion-sozu", gold: 0);
        Player pSozu = runSozu.Players[0];
        await RelicCmd.Obtain(ModelDb.Relic<Sozu>().ToMutable(), pSozu);
        Assert(!ModelDb.Event<ThingsPotionTasting>().IsAllowed(runSozu),
            "PotionTasting IsAllowed false when all living players are blocked by Sozu");
        var evSozu = await Begin<ThingsPotionTasting>(pSozu);
        Assert(evSozu.CurrentOptions.Count == 4
            && evSozu.CurrentOptions[0].IsLocked
            && evSozu.CurrentOptions[0].TextKey.EndsWith(".SAMPLE_LOCKED", StringComparison.Ordinal)
            && evSozu.CurrentOptions[1].IsLocked
            && evSozu.CurrentOptions[2].IsLocked
            && !evSozu.CurrentOptions[3].IsLocked
            && evSozu.CurrentOptions[3].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal),
            "PotionTasting under Sozu locks SAMPLE/BUY/BARTER and exposes anti-softlock LEAVE");
        await evSozu.CurrentOptions[3].Chosen();
        Assert(evSozu.IsFinished, "PotionTasting Sozu fallback LEAVE finishes cleanly");
    }

    private async Task VerifyNarrowGate()
    {
        // Ironclad has 10 cards -> 3 shown initially, 3 more on 1st reroll, 3 on 2nd reroll, 1 left on 3rd reroll, then NO_ALTERNATIVES!
        RunState runGate = NewEventTestRun("narrow-gate", gold: 200);
        Player pGate = runGate.Players[0];
        var evGate = await Begin<ThingsNarrowGate>(pGate);
        Assert(evGate.CurrentOptions.Count == 4 && !evGate.CurrentOptions[3].IsLocked
            && evGate.CurrentOptions.All(o => !o.TextKey.EndsWith(".LEAVE", StringComparison.Ordinal)),
            "NarrowGate shows 3 removable candidates + REROLL with no direct LEAVE");

        await evGate.CurrentOptions[3].Chosen(); // 1st reroll (-25G)
        Assert(ThingsNarrowGate.RerollCost == 25 && evGate.GoldOrNull(pGate) == 175
            && evGate.Description?.GetRawText() == new LocString("events", "THINGS_NARROW_GATE.pages.REROLLED.description").GetRawText(),
            "1st NarrowGate reroll costs 25G and uses REROLLED.description");

        await evGate.CurrentOptions[3].Chosen(); // 2nd reroll (-25G)
        Assert(pGate.Gold == 150
            && evGate.Description?.GetRawText() == new LocString("events", "THINGS_NARROW_GATE.pages.REROLLED_MORE.description").GetRawText(),
            "2nd NarrowGate reroll costs 25G and uses REROLLED_MORE.description");

        await evGate.CurrentOptions[3].Chosen(); // 3rd reroll (final unseen card!)
        Assert(pGate.Gold == 125 && evGate.CurrentOptions[3].IsLocked,
            "Exhausting all unseen cards locks NarrowGate REROLL");

        // Remove chosen card on final reroll deals 0 HP and finishes event cleanly
        int deckCount = pGate.Deck.Cards.Count;
        int gateHpBefore = pGate.Creature.CurrentHp;
        Assert(evGate.CurrentOptions[0].WillKillPlayer == null, "NarrowGate card removal has no HP loss");
        await evGate.CurrentOptions[0].Chosen();
        Assert(evGate.IsFinished && pGate.Creature.CurrentHp == gateHpBefore && pGate.Deck.Cards.Count == deckCount - 1,
            "NarrowGate removes selected card with 0 HP loss");

        // 0 removable cards -> 4 locked options + LEAVE at index 4 keeping HP unchanged
        RunState runLeave = NewEventTestRun("narrow-leave");
        Player pLeave = runLeave.Players[0];
        await CardPileCmd.RemoveFromDeck(pLeave.Deck.Cards.ToList());
        await CreatureCmd.SetCurrentHp(pLeave.Creature, 40);
        var evLeave = await Begin<ThingsNarrowGate>(pLeave);
        Assert(evLeave.CurrentOptions.Count == 5 && evLeave.CurrentOptions[0].IsLocked
            && !evLeave.CurrentOptions[4].IsLocked && evLeave.CurrentOptions[4].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal),
            "NarrowGate empty deck locks removal/reroll and keeps LEAVE unlocked at index 4");
        await evLeave.CurrentOptions[4].Chosen();
        Assert(evLeave.IsFinished && pLeave.Creature.CurrentHp == 40,
            "NarrowGate empty-deck LEAVE finishes with HP unchanged");
    }

    private async Task VerifyMultiplayerPoliteMawAndSafeFallbacks()
    {
        // 1. PoliteMaw shared voting: P0 has Power, P1 has NO Power -> BOTH see POWER unlocked; P1 finishes cleanly via NO_FOOD.
        RunState mawCoop = NewRun("maw-coop-power-any", count: 2);
        Player mawP0 = mawCoop.Players[0];
        Player mawP1 = mawCoop.Players[1];
        await CardPileCmd.Add(mawCoop.CreateCard<Inflame>(mawP0), PileType.Deck);
        var evP0 = await Begin<ThingsPoliteMaw>(mawP0);
        var evP1 = await Begin<ThingsPoliteMaw>(mawP1);
        Assert(evP0.CurrentOptions.Count == 4 && evP1.CurrentOptions.Count == 4
            && !evP0.CurrentOptions[2].IsLocked && !evP1.CurrentOptions[2].IsLocked,
            "PoliteMaw POWER option unlock state and 4-option count are identical across co-op peers when only P0 has a Power");
        int p1DeckBefore = mawP1.Deck.Cards.Count;
        int p1MaxHpBefore = mawP1.Creature.MaxHp;
        int p1RelicsBefore = mawP1.Relics.Count;
        await evP1.CurrentOptions[2].Chosen();
        Assert(evP1.IsFinished && mawP1.Deck.Cards.Count == p1DeckBefore
            && mawP1.Creature.MaxHp == p1MaxHpBefore && mawP1.Relics.Count == p1RelicsBefore,
            "PoliteMaw POWER skips removal/relic for ineligible teammate via NO_FOOD");

        // Also verify low-MaxHP peer (has Power, MaxHP == 5) feeds Power safely with 0 MaxHP loss and obtains Uncommon relic.
        RunState mawLowMax = NewRun("maw-coop-power-lowmax", count: 2);
        Player lowP0 = mawLowMax.Players[0];
        Player lowP1 = mawLowMax.Players[1];
        await CardPileCmd.Add(mawLowMax.CreateCard<Inflame>(lowP0), PileType.Deck);
        await CardPileCmd.Add(mawLowMax.CreateCard<Inflame>(lowP1), PileType.Deck);
        lowP1.Creature.SetMaxHpInternal(5);
        lowP1.Creature.SetCurrentHpInternal(5);
        int lowP1RelicsBefore = lowP1.Relics.Count;
        var evLow0 = await Begin<ThingsPoliteMaw>(lowP0);
        var evLow1 = await Begin<ThingsPoliteMaw>(lowP1);
        Assert(!evLow0.CurrentOptions[2].IsLocked && !evLow1.CurrentOptions[2].IsLocked,
            "PoliteMaw POWER option stays peer-uniform for low-MaxHP peer");
        LocalContext.NetId = lowP1.NetId;
        try
        {
            using (ProbeRuntimeApi.UseSelector(new LambdaCardSelector(cards => cards.Take(1))))
                await evLow1.CurrentOptions[2].Chosen();
        }
        finally
        {
            LocalContext.NetId = lowP0.NetId;
        }
        Assert(evLow1.IsFinished && !lowP1.Creature.IsDead && lowP1.Creature.MaxHp >= 5
            && lowP1.Relics.Count == lowP1RelicsBefore + 1,
            "PoliteMaw POWER feeds safely without MaxHP loss for 5-MaxHP peer");

        // 2. Low-HP behavior + CrowdedWard full-HP behavior.
        RunState runLedger = NewEventTestRun("fallback-ledger-1hp", gold: 0);
        Player pLedger = runLedger.Players[0];
        pLedger.Creature.SetCurrentHpInternal(1);
        var evLedger = await Begin<ThingsWallCrackLedger>(pLedger);
        Assert(evLedger.CurrentOptions.Count == 2
            && !evLedger.CurrentOptions[0].IsLocked
            && evLedger.CurrentOptions[0].TextKey.EndsWith(".SIGN_LOAN", StringComparison.Ordinal)
            && evLedger.CurrentOptions[0].WillKillPlayer == null
            && evLedger.CurrentOptions[1].IsLocked,
            "WallCrackLedger exposes 2 options with safe SIGN_LOAN at 1 HP and no pawnable relic");
        await evLedger.CurrentOptions[0].Chosen();
        Assert(evLedger.IsFinished && !pLedger.Creature.IsDead && pLedger.Creature.CurrentHp >= 1
            && pLedger.Gold >= ThingsWallCrackLedger.LoanGold,
            "WallCrackLedger SIGN_LOAN finishes cleanly at 1 HP without dealing HP damage");

        RunState runGate = NewEventTestRun("fallback-gate-1hp", gold: 0);
        Player pGate = runGate.Players[0];
        pGate.Creature.SetCurrentHpInternal(1);
        var evGate = await Begin<ThingsNarrowGate>(pGate);
        int gate1HpDeckBefore = pGate.Deck.Cards.Count;
        Assert(evGate.CurrentOptions.Count == 4
            && !evGate.CurrentOptions[0].IsLocked
            && evGate.CurrentOptions[0].WillKillPlayer == null
            && evGate.CurrentOptions.All(o => !o.TextKey.EndsWith(".LEAVE", StringComparison.Ordinal)),
            "NarrowGate hides direct LEAVE at 1 HP because removal has 0 HP cost");
        await evGate.CurrentOptions[0].Chosen();
        Assert(evGate.IsFinished && pGate.Creature.CurrentHp == 1 && pGate.Deck.Cards.Count == gate1HpDeckBefore - 1,
            "NarrowGate 1 HP card removal finishes safely with 1 HP intact");

        RunState runShop = NewEventTestRun("fallback-workshop-1hp", gold: 0);
        Player pShop = runShop.Players[0];
        pShop.Creature.SetCurrentHpInternal(1);
        var evShop = await Begin<ThingsRelicWorkshop>(pShop);
        Assert(evShop.CurrentOptions.Count == 4
            && evShop.CurrentOptions[2].TextKey.EndsWith(".REFORGE", StringComparison.Ordinal)
            && evShop.CurrentOptions[2].WillKillPlayer == null
            && evShop.CurrentOptions[3].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal)
            && evShop.CurrentOptions[3].WillKillPlayer!(pShop),
            "RelicWorkshop exposes free REFORGE and lethal 5-damage LEAVE at 1 HP");
        await evShop.CurrentOptions[3].Chosen();
        Assert(evShop.IsFinished && pShop.Creature.IsDead
            && evShop.Description != null
            && evShop.Description.GetRawText() == new LocString("events", "THINGS_RELIC_WORKSHOP.pages.LEAVE.loss").GetRawText(),
            "RelicWorkshop LEAVE kills at 1 HP and uses LEAVE.loss");

        RunState runCut = NewEventTestRun("fallback-cut-1hp", gold: 0);
        Player pCut = runCut.Players[0];
        await CardPileCmd.RemoveFromDeck(pCut.Deck.Cards.Where(c => c.Type == CardType.Attack).ToList());
        pCut.Creature.SetCurrentHpInternal(1);
        var evCut = await Begin<ThingsCuttingItClose>(pCut);
        Assert(evCut.CurrentOptions.Count == 3 && evCut.CurrentOptions[0].IsLocked && !evCut.CurrentOptions[2].IsLocked,
            "CuttingItClose exposes safe LEAVE at 1 HP when no Split candidate exists");
        await evCut.CurrentOptions[2].Chosen();
        Assert(evCut.IsFinished && pCut.Creature.CurrentHp == 1,
            "CuttingItClose low-HP LEAVE finishes cleanly with 1 HP intact");

        RunState runBack = NewEventTestRun("fallback-backrooms-1hp", gold: 0);
        Player pBack = runBack.Players[0];
        pBack.Creature.SetMaxHpInternal(ThingsBackrooms.RestMaxHpLoss);
        pBack.Creature.SetCurrentHpInternal(1);
        var evBack = await Begin<ThingsBackrooms>(pBack);
        Assert(evBack.CurrentOptions.Count == 3 && evBack.CurrentOptions[2].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal),
            "Backrooms exposes safe LEAVE at 1 HP / 5 MaxHP");
        await evBack.CurrentOptions[2].Chosen();
        Assert(evBack.IsFinished && pBack.Creature.CurrentHp == 1,
            "Backrooms low-HP/MaxHP LEAVE finishes cleanly with 1 HP intact");

        RunState runWard = NewEventTestRun("fallback-ward-fullhp", gold: 100);
        Player pWard = runWard.Players[0];
        Assert(!ModelDb.Event<ThingsCrowdedWard>().IsAllowed(runWard), "CrowdedWard IsAllowed false at full HP");
        var evWard = await Begin<ThingsCrowdedWard>(pWard);
        Assert(evWard.CurrentOptions.Count == 2
            && evWard.CurrentOptions[0].TextKey.EndsWith(".TREAT", StringComparison.Ordinal)
            && evWard.CurrentOptions[1].TextKey.EndsWith(".ANESTHETIZE", StringComparison.Ordinal),
            "CrowdedWard exposes 2 options (TREAT, ANESTHETIZE) without BANDAGES or LEAVE");
        await evWard.CurrentOptions[1].Chosen();
        Assert(evWard.IsFinished && pWard.Gold == 100 && pWard.Creature.CurrentHp == pWard.Creature.MaxHp
            && pWard.Relics.OfType<ThingsAnestheticChart>().Count() == 1,
            "CrowdedWard ANESTHETIZE finishes cleanly at full HP keeping 100 Gold and capping HP");
    }

    private sealed class EventModelStub { }

    private sealed class LambdaCardSelector(Func<IReadOnlyList<CardModel>, IEnumerable<CardModel>> pick) : ICardSelector
    {
        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect) =>
            Task.FromResult(pick(options.ToList()));

        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives) =>
            new() { card = options.FirstOrDefault()?.Card };
    }

    private sealed class ProbeRestSiteMap : ActMap
    {
        private readonly MapPoint?[,] _grid;
        private readonly MapPoint _boss;
        private readonly MapPoint _start;

        public override MapPoint BossMapPoint => _boss;
        public override MapPoint StartingMapPoint => _start;
        protected override MapPoint?[,] Grid => _grid;

        public ProbeRestSiteMap()
        {
            _grid = new MapPoint?[1, 3];
            _start = new MapPoint(0, 0);
            var rest = new MapPoint(0, 1) { PointType = MapPointType.RestSite };
            _boss = new MapPoint(0, 2) { PointType = MapPointType.Boss };
            _grid[0, 1] = rest;
            _grid[0, 2] = _boss;
            startMapPoints.Add(rest);
            rest.AddChildPoint(_boss);
        }
    }
}

internal static class ProbePlayerExtensions
{
    public static int GoldOrNull(this EventModel _, Player p) => p.Gold;
}
