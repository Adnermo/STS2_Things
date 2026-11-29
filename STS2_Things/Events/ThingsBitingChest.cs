using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Localization;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>Personal, seeded risk. Only the chosen reward pulls from the native bag.</summary>
public sealed class ThingsBitingChest : ThingsEventModel
{
    public const int BiteDamage = 16;
    public const int FirstReachChance = 50;
    public const int SecondReachChance = 75;
    public const int SecondFailChance = 25;
    public const int WedgeGoldCost = 55;
    public const int WedgeFallbackDamage = 10;
    public const int LooseGold = 50;
    private const int PageSize = 3;

    private bool _previousPotionPermission;
    private bool _permissionCaptured;
    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _previousPotionPermission = false;
        _permissionCaptured = false;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar("BiteDamage", BiteDamage, ValueProp.Unblockable | ValueProp.Unpowered),
        new GoldVar("WedgeGold", WedgeGoldCost),
        new DamageVar("WedgeDamage", WedgeFallbackDamage, ValueProp.Unblockable | ValueProp.Unpowered),
        new GoldVar(LooseGold),
        new IntVar("Chance", FirstReachChance),
        new IntVar("SecondChance", SecondReachChance),
        new IntVar("SecondFailChance", SecondFailChance),
        new LocalizedStringVar("Curse", static _ => new LocString("cards", "INJURY.title").GetFormattedText()),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(p =>
            !p.Creature.IsDead
            && (p.Potions.Any()
                || p.Gold >= WedgeGoldCost
                || p.Creature.CurrentHp > WedgeFallbackDamage));

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "REACH", "WEDGE_POTION", "COINS");

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        if (isPreFinished)
            return Task.CompletedTask;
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

    private bool HasRelic(RelicRarity rarity) => ModelDb.AllRelics.Any(relic =>
        relic.Rarity == rarity
        && relic.IsAllowed(EventOwner.RunState)
        && EventOwner.RelicGrabBag.Contains(relic)
        && EventOwner.Relics.All(owned => owned.Id != relic.Id));

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool hasRare = HasRelic(RelicRarity.Rare);
        bool hasCommon = HasRelic(RelicRarity.Common);

        EventOption reachOption = new(
            this,
            hasRare ? Reach : null,
            InitialOptionKey(hasRare ? "REACH" : "EMPTY"));
        if (hasRare)
            reachOption.ThatDoesDamage(BiteDamage);

        EventOption wedgeOption;
        if (!hasCommon)
        {
            wedgeOption = new EventOption(this, null, InitialOptionKey("EMPTY"));
        }
        else if (EventOwner.Potions.Any())
        {
            wedgeOption = new EventOption(
                this,
                () => ShowWedgePotionMenu(0),
                InitialOptionKey("WEDGE_POTION"))
                .ThatWontSaveToChoiceHistory();
        }
        else if (EventOwner.Gold >= WedgeGoldCost)
        {
            wedgeOption = new EventOption(
                this,
                WedgeWithGold,
                InitialOptionKey("WEDGE_GOLD"));
        }
        else
        {
            wedgeOption = new EventOption(
                this,
                WedgeWithHp,
                InitialOptionKey("WEDGE"))
                .ThatDoesDamage(WedgeFallbackDamage);
        }

        return
        [
            reachOption,
            wedgeOption,
            new EventOption(this, TakeCoins, InitialOptionKey("COINS")),
        ];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private Task BackToInitial()
    {
        if (!IsFinished && !_settling)
            SetEventState(InitialDescription, GenerateInitialOptions());
        return Task.CompletedTask;
    }

    private async Task Reach()
    {
        if (!BeginSettlement())
            return;
        if (Rng.NextInt(2) == 0)
        {
            await Obtain(RelicRarity.Rare);
            SetEventFinished(L10NLookup("THINGS_BITING_CHEST.pages.RELIC.description"));
            return;
        }

        await CreatureCmd.Damage(
            new ThrowingPlayerChoiceContext(),
            EventOwner.Creature,
            DynamicVars["BiteDamage"].BaseValue,
            ValueProp.Unblockable | ValueProp.Unpowered,
            null,
            null);
        if (EventOwner.Creature.IsDead)
        {
            SetEventFinished(L10NLookup("THINGS_BITING_CHEST.pages.BITTEN.loss"));
            return;
        }

        _settling = false;
        SetEventState(
            L10NLookup("THINGS_BITING_CHEST.pages.BITTEN_RETRY.description"),
            [
                new EventOption(
                    this,
                    ReachAgain,
                    "THINGS_BITING_CHEST.pages.BITTEN_RETRY.options.REACH_AGAIN",
                    HoverTipFactory.FromCardWithCardHoverTips<Injury>()),
                new EventOption(
                    this,
                    LeaveAfterBite,
                    "THINGS_BITING_CHEST.pages.BITTEN_RETRY.options.LEAVE"),
            ]);
    }

    private async Task ReachAgain()
    {
        if (!BeginSettlement())
            return;

        if (Rng.NextInt(100) < SecondReachChance)
        {
            if (HasRelic(RelicRarity.Rare))
                await Obtain(RelicRarity.Rare);
            SetEventFinished(L10NLookup("THINGS_BITING_CHEST.pages.RELIC_RETRY.description"));
            return;
        }

        await CardPileCmd.AddCurseToDeck<Injury>(EventOwner);
        SetEventFinished(L10NLookup("THINGS_BITING_CHEST.pages.BITTEN_RETRY_FAIL.description"));
    }

    private Task LeaveAfterBite()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;
        SetEventFinished(L10NLookup("THINGS_BITING_CHEST.pages.BITTEN_LEAVE.description"));
        return Task.CompletedTask;
    }

    private Task ShowWedgePotionMenu(int page)
    {
        if (IsFinished || _settling)
            return Task.CompletedTask;

        PotionModel[] potions = EventOwner.Potions.ToArray();
        if (potions.Length == 0 || !HasRelic(RelicRarity.Common))
            return BackToInitial();

        int pages = (potions.Length + PageSize - 1) / PageSize;
        page %= pages;
        List<EventOption> options = [];
        foreach (PotionModel potion in potions.Skip(page * PageSize).Take(PageSize))
        {
            const string key = "THINGS_BITING_CHEST.pages.WEDGE_POTION_PICK.options.USE_POTION";
            LocString title = L10NLookup(key + ".title");
            title.Add("Potion", potion.Title.GetFormattedText());
            LocString desc = L10NLookup(key + ".description");
            desc.Add("Potion", potion.Title.GetFormattedText());
            options.Add(new EventOption(
                this,
                () => WedgeWithPotion(potion),
                title,
                desc,
                key,
                [HoverTipFactory.FromPotion(potion)])
                .ThatHasDynamicTitle());
        }

        if (pages > 1)
        {
            int nextPage = (page + 1) % pages;
            const string moreKey = "THINGS_BITING_CHEST.pages.WEDGE_POTION_PICK.options.MORE";
            LocString moreDesc = L10NLookup(moreKey + ".description");
            moreDesc.Add("Page", page + 1);
            moreDesc.Add("Pages", pages);
            options.Add(new EventOption(
                this,
                () => ShowWedgePotionMenu(nextPage),
                L10NLookup(moreKey + ".title"),
                moreDesc,
                moreKey,
                Array.Empty<IHoverTip>())
                .ThatWontSaveToChoiceHistory());
        }

        options.Add(new EventOption(
            this,
            BackToInitial,
            "THINGS_BITING_CHEST.pages.WEDGE_POTION_PICK.options.BACK")
            .ThatWontSaveToChoiceHistory());

        SetEventState(L10NLookup("THINGS_BITING_CHEST.pages.WEDGE_POTION_PICK.description"), options);
        return Task.CompletedTask;
    }

    private async Task WedgeWithPotion(PotionModel potion)
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return;
        if (!EventOwner.Potions.Contains(potion) || !HasRelic(RelicRarity.Common))
        {
            await BackToInitial();
            return;
        }

        _settling = true;
        await PotionCmd.Discard(potion);
        await Obtain(RelicRarity.Common);
        SetEventFinished(L10NLookup("THINGS_BITING_CHEST.pages.WEDGED_POTION.description"));
    }

    private async Task WedgeWithGold()
    {
        if (!BeginSettlement())
            return;
        if (EventOwner.Gold < WedgeGoldCost || !HasRelic(RelicRarity.Common))
        {
            _settling = false;
            SetEventState(InitialDescription, GenerateInitialOptions());
            return;
        }

        await PlayerCmd.LoseGold(WedgeGoldCost, EventOwner, GoldLossType.Spent);
        await Obtain(RelicRarity.Common);
        SetEventFinished(L10NLookup("THINGS_BITING_CHEST.pages.WEDGED_GOLD.description"));
    }

    private async Task WedgeWithHp()
    {
        if (!BeginSettlement())
            return;
        await CreatureCmd.Damage(
            new ThrowingPlayerChoiceContext(),
            EventOwner.Creature,
            DynamicVars["WedgeDamage"].BaseValue,
            ValueProp.Unblockable | ValueProp.Unpowered,
            null,
            null);
        if (EventOwner.Creature.IsDead)
        {
            SetEventFinished(L10NLookup("THINGS_BITING_CHEST.pages.WEDGED.loss"));
            return;
        }

        if (HasRelic(RelicRarity.Common))
            await Obtain(RelicRarity.Common);
        SetEventFinished(L10NLookup("THINGS_BITING_CHEST.pages.WEDGED.description"));
    }

    private async Task Obtain(RelicRarity rarity)
    {
        RelicModel relic = RelicFactory.PullNextRelicFromFront(
            EventOwner,
            rarity,
            candidate => EventOwner.Relics.All(owned => owned.Id != candidate.Id));
        await RelicCmd.Obtain(relic.ToMutable(), EventOwner);
    }

    private async Task TakeCoins()
    {
        if (!BeginSettlement())
            return;
        await PlayerCmd.GainGold(LooseGold, EventOwner);
        SetEventFinished(L10NLookup("THINGS_BITING_CHEST.pages.COINS.description"));
    }
}
