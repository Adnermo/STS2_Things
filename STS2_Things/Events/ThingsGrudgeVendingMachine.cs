using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Audio;
using STS2_Things.Core.Localization;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Depths event featuring a spiteful vending cabinet: buy 1 of 3 shown potions,
/// escalate up to 3 kicks (free +40G bait -> confiscate 1 random Potion or Debt for Common Relic
/// -> Shame + lose 50% current Gold for Rare Relic), or take jammed loose change from the return slot.
/// </summary>
public sealed class ThingsGrudgeVendingMachine : ThingsEventModel
{
    public const int CoinCost = 40;
    public const int Kick1Gold = 40;
    public const int ReturnSlotGold = 18;

    private PotionModel[]? _vendingPotions;
    private bool _previousPotionPermission;
    private bool _permissionCaptured;
    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _vendingPotions = null;
        _previousPotionPermission = false;
        _permissionCaptured = false;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar(CoinCost),
        new GoldVar("Kick1Gold", Kick1Gold),
        new GoldVar("Kick3GoldLoss", 0),
        new GoldVar("ReturnGold", ReturnSlotGold),
        new LocalizedStringVar("DebtCurse", static _ => new LocString("cards", "DEBT.title").GetFormattedText()),
        new LocalizedStringVar("Curse", static _ => new LocString("cards", "SHAME.title").GetFormattedText()),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "INSERT_COIN", "KICK_ONCE", "COIN_RETURN");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState).Concat(ThingsSfx.GrudgeVendingMachineAssetPaths).Distinct();

    private bool CanReceive(PotionModel potion) =>
        EventOwner.HasOpenPotionSlots
        && Hook.ShouldProcurePotion(EventOwner.RunState, EventOwner.Creature.CombatState, potion.ToMutable(), EventOwner);

    private bool HasRelic(RelicRarity rarity) => ModelDb.AllRelics.Any(relic =>
        relic.Rarity == rarity
        && relic.IsAllowed(EventOwner.RunState)
        && EventOwner.RelicGrabBag.Contains(relic)
        && EventOwner.Relics.All(owned => owned.Id != relic.Id));

    private int ComputeKick3GoldLoss() => Math.Max(0, EventOwner.Gold / 2);

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        if (isPreFinished)
            return Task.CompletedTask;

        var foreignModPotions = GetPlayerPotionOptions()
            .Where(potion =>
            {
                var assembly = potion.GetType().Assembly;
                return assembly != typeof(PotionModel).Assembly && assembly != typeof(STS2_ThingsInit).Assembly;
            });
        _vendingPotions ??= PotionFactory.CreateRandomPotionsOutOfCombat(EventOwner, 3, Rng, foreignModPotions)
            .Where(potion => potion != null)
            .ToArray();

        _previousPotionPermission = PlayerCanModifyPotions;
        _permissionCaptured = true;
        PlayerCanModifyPotions = false;
        return Task.CompletedTask;
    }

    protected override void OnEventFinished()
    {
        if (_permissionCaptured)
            PlayerCanModifyPotions = _previousPotionPermission;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        PotionModel[] receivable = (_vendingPotions ?? []).Where(CanReceive).ToArray();
        bool canOpenSlots = EventOwner.HasOpenPotionSlots && receivable.Length > 0;
        bool hasGold = EventOwner.Gold >= CoinCost;

        EventOption coinOption = (!canOpenSlots, !hasGold) switch
        {
            (true, _) => new EventOption(this, null, InitialOptionKey("COIN_FULL")),
            (false, true) => new EventOption(this, null, InitialOptionKey("COIN_NO_GOLD")),
            _ => new EventOption(this, ShowPotionTray, InitialOptionKey("INSERT_COIN"))
                .ThatWontSaveToChoiceHistory(),
        };

        return
        [
            coinOption,
            new EventOption(this, KickOnce, InitialOptionKey("KICK_ONCE")),
            new EventOption(this, TakeReturnCoin, InitialOptionKey("COIN_RETURN")),
        ];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private Task ShowPotionTray()
    {
        if (IsFinished || _settling)
            return Task.CompletedTask;
        PotionModel[] optionsPotions = (_vendingPotions ?? []).Where(CanReceive).ToArray();
        if (optionsPotions.Length == 0 || EventOwner.Gold < CoinCost)
            return BackToInitial();

        List<EventOption> options = [];
        foreach (PotionModel potion in optionsPotions)
        {
            const string key = "THINGS_GRUDGE_VENDING_MACHINE.pages.TRAY.options.BUY_POTION";
            LocString title = L10NLookup(key + ".title");
            title.Add("Potion", potion.Title.GetFormattedText());
            LocString desc = L10NLookup(key + ".description");
            desc.Add("Potion", potion.Title.GetFormattedText());
            DynamicVars.AddTo(desc);
            options.Add(new EventOption(
                this,
                () => BuyChosenPotion(potion),
                title,
                desc,
                key,
                [HoverTipFactory.FromPotion(potion)])
                .ThatHasDynamicTitle());
        }
        options.Add(new EventOption(this, BackToInitial, "THINGS_GRUDGE_VENDING_MACHINE.pages.TRAY.options.BACK")
            .ThatWontSaveToChoiceHistory());
        SetEventState(L10NLookup("THINGS_GRUDGE_VENDING_MACHINE.pages.TRAY.description"), options);
        return Task.CompletedTask;
    }

    private Task BackToInitial()
    {
        if (!IsFinished && !_settling)
            SetEventState(InitialDescription, GenerateInitialOptions());
        return Task.CompletedTask;
    }

    private async Task BuyChosenPotion(PotionModel canonical)
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return;
        if (EventOwner.Gold < CoinCost || !CanReceive(canonical))
        {
            await BackToInitial();
            return;
        }

        _settling = true;
        ThingsSfx.PlayForLocal(EventOwner, ThingsSfx.EventVendingDispense);
        await PlayerCmd.LoseGold(CoinCost, EventOwner, GoldLossType.Spent);
        if (_permissionCaptured)
            PlayerCanModifyPotions = _previousPotionPermission;
        await PotionCmd.TryToProcure(canonical.ToMutable(), EventOwner);
        Finish("BOUGHT.description");
    }

    private async Task KickOnce()
    {
        if (!BeginSettlement())
            return;
        ThingsSfx.PlayForLocal(EventOwner, ThingsSfx.EventVendingKick);
        await PlayerCmd.GainGold(Kick1Gold, EventOwner);
        _settling = false;

        bool hasCommon = HasRelic(RelicRarity.Common);
        bool hasPotion = EventOwner.Potions.Any();
        EventOption kickAgain = (!hasCommon, hasPotion) switch
        {
            (true, _) => new EventOption(
                this,
                null,
                "THINGS_GRUDGE_VENDING_MACHINE.pages.KICK_1.options.EMPTY"),
            (false, true) => new EventOption(
                this,
                () => KickTwice(confiscatePotion: true),
                "THINGS_GRUDGE_VENDING_MACHINE.pages.KICK_1.options.KICK_TWICE_POTION"),
            (false, false) => new EventOption(
                this,
                () => KickTwice(confiscatePotion: false),
                "THINGS_GRUDGE_VENDING_MACHINE.pages.KICK_1.options.KICK_TWICE_DEBT",
                HoverTipFactory.FromCardWithCardHoverTips<Debt>()),
        };

        SetEventState(L10NLookup("THINGS_GRUDGE_VENDING_MACHINE.pages.KICK_1.description"),
        [
            kickAgain,
            new EventOption(
                this,
                () => LeaveFromKick("KICK_1_LEAVE.description"),
                "THINGS_GRUDGE_VENDING_MACHINE.pages.KICK_1.options.STOP"),
        ]);
    }

    private async Task KickTwice(bool confiscatePotion)
    {
        if (!BeginSettlement())
            return;

        ThingsSfx.PlayForLocal(EventOwner, ThingsSfx.EventVendingKick);
        bool tookPotion = false;
        if (confiscatePotion && EventOwner.Potions.Any())
        {
            List<PotionModel> held = EventOwner.Potions.ToList();
            if (Rng.NextItem(held) is { } victim)
            {
                await PotionCmd.Discard(victim);
                tookPotion = true;
            }
        }

        if (!tookPotion)
            await CardPileCmd.AddCurseToDeck<Debt>(EventOwner);

        if (HasRelic(RelicRarity.Common))
            await ObtainRelic(RelicRarity.Common);

        _settling = false;
        DynamicVars["Kick3GoldLoss"].BaseValue = ComputeKick3GoldLoss();

        EventOption kickFinal = HasRelic(RelicRarity.Rare)
            ? new EventOption(
                this,
                KickThrice,
                "THINGS_GRUDGE_VENDING_MACHINE.pages.KICK_2.options.KICK_THRICE",
                HoverTipFactory.FromCardWithCardHoverTips<Shame>())
            : new EventOption(
                this,
                null,
                "THINGS_GRUDGE_VENDING_MACHINE.pages.KICK_2.options.EMPTY");

        string kick2DescKey = tookPotion
            ? "THINGS_GRUDGE_VENDING_MACHINE.pages.KICK_2_POTION.description"
            : "THINGS_GRUDGE_VENDING_MACHINE.pages.KICK_2_DEBT.description";

        SetEventState(L10NLookup(kick2DescKey),
        [
            kickFinal,
            new EventOption(
                this,
                () => LeaveFromKick("KICK_2_LEAVE.description"),
                "THINGS_GRUDGE_VENDING_MACHINE.pages.KICK_2.options.STOP"),
        ]);
    }

    private async Task KickThrice()
    {
        if (!BeginSettlement())
            return;

        ThingsSfx.PlayForLocal(EventOwner, ThingsSfx.EventVendingKick);
        int goldLoss = Math.Min(EventOwner.Gold, (int)DynamicVars["Kick3GoldLoss"].BaseValue);
        if (goldLoss > 0)
            await PlayerCmd.LoseGold(goldLoss, EventOwner, GoldLossType.Stolen);

        await CardPileCmd.AddCurseToDeck<Shame>(EventOwner);

        if (HasRelic(RelicRarity.Rare))
            await ObtainRelic(RelicRarity.Rare);

        Finish("KICK_3.description");
    }

    private Task LeaveFromKick(string pageSuffix)
    {
        if (!IsFinished && !_settling)
        {
            _settling = true;
            Finish(pageSuffix);
        }
        return Task.CompletedTask;
    }

    private async Task TakeReturnCoin()
    {
        if (!BeginSettlement())
            return;
        ThingsSfx.PlayForLocal(EventOwner, ThingsSfx.EventVendingDispense);
        await PlayerCmd.GainGold(ReturnSlotGold, EventOwner);
        Finish("COIN_RETURN.description");
    }

    private async Task ObtainRelic(RelicRarity rarity)
    {
        RelicModel relic = RelicFactory.PullNextRelicFromFront(
            EventOwner,
            rarity,
            candidate => EventOwner.Relics.All(owned => owned.Id != candidate.Id));
        await RelicCmd.Obtain(relic.ToMutable(), EventOwner);
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
