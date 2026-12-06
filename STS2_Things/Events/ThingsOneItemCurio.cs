using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Acts;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 event (Glory + ThingsJourney): 「独件古董亭 / One-Item Curio」.
/// Pure vanilla Ranwid-style 3-way isomorphic payment for ONE concrete previewed Rare Relic:
/// - PAY_GOLD: Pay 220 Gold -> Obtain {FeaturedRelic}.
/// - TRADE_CARD: Remove 1 concrete pre-rolled Upgraded card -> Obtain {FeaturedRelic}.
/// - SMASH_GLASS: Obtain {FeaturedRelic}, add Guilty + Injury curses (zero-HP legal exit so never soft-locks).
/// </summary>
public sealed class ThingsOneItemCurio : ThingsEventModel
{
    public const int RelicPrice = 220;

    private RelicModel? _featuredRelic;
    private CardModel? _tradeCard;
    private bool _rolled;
    private bool _settling;

    public override bool IsShared => false;

    public RelicModel? FeaturedRelic => _featuredRelic;

    public CardModel? TradeCard => _tradeCard;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _featuredRelic = null;
        _tradeCard = null;
        _rolled = false;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("Price", RelicPrice),
        new StringVar("FeaturedRelic"),
        new StringVar("TradeCard"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Act is Glory or ThingsJourney
        && runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "PAY_GOLD", "TRADE_CARD", "SMASH_GLASS");

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        if (!isPreFinished)
            EnsureOffersRolled();
        return Task.CompletedTask;
    }

    public override void CalculateVars()
    {
        if (Owner == null)
            return;
        EnsureOffersRolled();
    }

    private static bool CanOfferForTrade(CardModel card) =>
        card.IsUpgraded
        && card.IsRemovable
        && card.Type is CardType.Attack or CardType.Skill or CardType.Power;

    private void EnsureOffersRolled()
    {
        if (Owner == null)
            return;

        if (!_rolled)
        {
            _rolled = true;
            RelicModel candidate = RelicFactory.PullNextRelicFromFront(
                EventOwner,
                RelicRarity.Rare,
                r => r.IsAllowedInShops && EventOwner.Relics.All(owned => owned.Id != r.Id));
            if (candidate is Circlet)
            {
                candidate = RelicFactory.PullNextRelicFromFront(
                    EventOwner,
                    RelicRarity.Rare,
                    r => EventOwner.Relics.All(owned => owned.Id != r.Id));
            }
            if (candidate is Circlet)
            {
                candidate = RelicFactory.PullNextRelicFromFront(
                    EventOwner,
                    RelicRarity.Uncommon,
                    r => EventOwner.Relics.All(owned => owned.Id != r.Id));
            }

            _featuredRelic = candidate.ToMutable();
            _featuredRelic.Owner = EventOwner;

            List<CardModel> upgradeds = EventOwner.Deck.Cards.Where(CanOfferForTrade).ToList();
            if (upgradeds.Count > 0)
                _tradeCard = Rng.NextItem(upgradeds);
        }

        ((StringVar)DynamicVars["FeaturedRelic"]).StringValue = _featuredRelic?.Title.GetFormattedText() ?? string.Empty;
        ((StringVar)DynamicVars["TradeCard"]).StringValue = _tradeCard?.Title ?? string.Empty;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        EnsureOffersRolled();
        List<IHoverTip> relicTips = _featuredRelic != null ? [.. _featuredRelic.HoverTips] : [];

        bool canPay = EventOwner.Gold >= RelicPrice;
        EventOption payOption = new(
            this,
            canPay ? PayGoldAsync : null,
            InitialOptionKey(canPay ? "PAY_GOLD" : "PAY_GOLD_LOCKED"),
            relicTips);

        bool canTrade = _tradeCard != null && EventOwner.Deck.Cards.Contains(_tradeCard) && CanOfferForTrade(_tradeCard);
        List<IHoverTip> tradeTips = [.. relicTips];
        if (canTrade && _tradeCard != null)
            tradeTips.Add(HoverTipFactory.FromCard(_tradeCard));
        EventOption tradeOption = new(
            this,
            canTrade ? TradeCardAsync : null,
            InitialOptionKey(canTrade ? "TRADE_CARD" : "TRADE_CARD_LOCKED"),
            tradeTips);

        List<IHoverTip> smashTips = [.. relicTips];
        smashTips.Add(HoverTipFactory.FromCard<Guilty>());
        smashTips.Add(HoverTipFactory.FromCard<Injury>());
        EventOption smashOption = new(
            this,
            SmashGlassAsync,
            InitialOptionKey("SMASH_GLASS"),
            smashTips);

        return [payOption, tradeOption, smashOption];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private async Task PayGoldAsync()
    {
        if (!BeginSettlement())
            return;
        if (EventOwner.Gold < RelicPrice)
        {
            _settling = false;
            SetEventState(InitialDescription, GenerateInitialOptions());
            return;
        }

        await PlayerCmd.LoseGold(RelicPrice, EventOwner, GoldLossType.Spent);
        if (_featuredRelic != null)
            await RelicCmd.Obtain(_featuredRelic, EventOwner);
        Finish("PAY_GOLD");
    }

    private async Task TradeCardAsync()
    {
        if (!BeginSettlement())
            return;
        if (_tradeCard == null || !EventOwner.Deck.Cards.Contains(_tradeCard) || !CanOfferForTrade(_tradeCard))
        {
            _settling = false;
            SetEventState(InitialDescription, GenerateInitialOptions());
            return;
        }

        await CardPileCmd.RemoveFromDeck(_tradeCard);
        if (_featuredRelic != null)
            await RelicCmd.Obtain(_featuredRelic, EventOwner);
        Finish("TRADE_CARD");
    }

    private async Task SmashGlassAsync()
    {
        if (!BeginSettlement())
            return;

        if (_featuredRelic != null)
            await RelicCmd.Obtain(_featuredRelic, EventOwner);
        await CardPileCmd.AddCurseToDeck<Guilty>(EventOwner);
        await CardPileCmd.AddCurseToDeck<Injury>(EventOwner);
        Finish("SMASH_GLASS");
    }

    private void Finish(string pageKey)
    {
        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }
}
