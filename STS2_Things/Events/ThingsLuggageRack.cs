using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「失物招领行李架 / Lost &amp; Found Luggage Rack」.
/// - SWAP_SUITCASE: Trade 1 owned tradable Common/Uncommon relic for a choice between 2 pre-rolled offers
///   (1 Shop relic + 1 Rare relic, falling back to Uncommon) via SELECT_RELIC -> CHOOSE_OFFER.
/// - OPEN_PARCEL: Randomly Downgrade 1 Upgraded card (or pay 40 Gold if none) to pick 1 of 3 Upgraded
///   Uncommon/Rare cards from other characters' pools.
/// - CHECK_COAT: Procure 1 random out-of-combat potion + gain 30 Gold (or 65 Gold if potion cannot be procured).
/// </summary>
public sealed class ThingsLuggageRack : ThingsEventModel
{
    public const int ParcelGold = 40;
    public const int PocketGold = 30;
    public const int FullGold = 65;
    public const int CrossClassChoiceCount = 3;
    public const int PageSize = 3;

    private RelicModel? _shopOffer;
    private RelicModel? _rareOffer;
    private bool _offersRolled;
    private RelicModel? _selectedOwnedRelic;
    private List<CardModel>? _parcelOfferedCards;
    private bool _settling;

    public RelicModel? ShopOffer => _shopOffer;
    public RelicModel? RareOffer => _rareOffer;
    public RelicModel? SelectedOwnedRelic => _selectedOwnedRelic;

    private RelicModel[] EligibleOwnedRelics => EventOwner.Relics
        .Where(static r => r.IsTradable && r.Rarity is RelicRarity.Common or RelicRarity.Uncommon)
        .ToArray();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _shopOffer = null;
        _rareOffer = null;
        _offersRolled = false;
        _selectedOwnedRelic = null;
        _parcelOfferedCards = null;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("ParcelGold", ParcelGold),
        new GoldVar("PocketGold", PocketGold),
        new GoldVar("FullGold", FullGold),
        new IntVar("ChoiceCount", CrossClassChoiceCount),
        new StringVar("SelectedRelic"),
        new StringVar("ShopOffer"),
        new StringVar("RareOffer"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static p => !p.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "SWAP_SUITCASE", "OPEN_PARCEL", "CHECK_COAT");

    public override void OnRoomEnter()
    {
        base.OnRoomEnter();
        if (Node?.GetNodeOrNull<Control>("%EventDescription") is { } description)
            description.CustomMinimumSize = new Vector2(description.CustomMinimumSize.X, 144);
    }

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

    private void EnsureOffersRolled()
    {
        if (Owner == null)
            return;

        if (!_offersRolled)
        {
            _offersRolled = true;
            if (EligibleOwnedRelics.Length > 0)
            {
                RelicModel shopCandidate = RelicFactory.PullNextRelicFromFront(
                    EventOwner,
                    RelicRarity.Shop,
                    candidate => EventOwner.Relics.All(owned => owned.Id != candidate.Id));
                if (shopCandidate is not Circlet
                    && shopCandidate.Rarity == RelicRarity.Shop
                    && EventOwner.Relics.All(owned => owned.Id != shopCandidate.Id))
                {
                    _shopOffer = shopCandidate.ToMutable();
                    _shopOffer.Owner = EventOwner;
                }

                RelicModel rareCandidate = RelicFactory.PullNextRelicFromFront(
                    EventOwner,
                    RelicRarity.Rare,
                    candidate => EventOwner.Relics.All(owned => owned.Id != candidate.Id)
                                 && candidate.Id != _shopOffer?.Id);
                if (rareCandidate is not Circlet
                    && rareCandidate.Rarity == RelicRarity.Rare
                    && EventOwner.Relics.All(owned => owned.Id != rareCandidate.Id)
                    && rareCandidate.Id != _shopOffer?.Id)
                {
                    _rareOffer = rareCandidate.ToMutable();
                    _rareOffer.Owner = EventOwner;
                }
                else
                {
                    RelicModel uncommonCandidate = RelicFactory.PullNextRelicFromFront(
                        EventOwner,
                        RelicRarity.Uncommon,
                        candidate => EventOwner.Relics.All(owned => owned.Id != candidate.Id)
                                     && candidate.Id != _shopOffer?.Id);
                    if (uncommonCandidate is not Circlet
                        && uncommonCandidate.Rarity == RelicRarity.Uncommon
                        && EventOwner.Relics.All(owned => owned.Id != uncommonCandidate.Id)
                        && uncommonCandidate.Id != _shopOffer?.Id)
                    {
                        _rareOffer = uncommonCandidate.ToMutable();
                        _rareOffer.Owner = EventOwner;
                    }
                }
            }
        }

        SyncDynamicVars();
    }

    private void SyncDynamicVars()
    {
        if (Owner == null)
            return;

        ((StringVar)DynamicVars["SelectedRelic"]).StringValue = _selectedOwnedRelic?.Title.GetFormattedText() ?? string.Empty;
        ((StringVar)DynamicVars["ShopOffer"]).StringValue = _shopOffer?.Title.GetFormattedText() ?? string.Empty;
        ((StringVar)DynamicVars["RareOffer"]).StringValue = _rareOffer?.Title.GetFormattedText() ?? string.Empty;
    }

    private bool CanReceiveRandomPotion(Player player)
    {
        if (!player.HasOpenPotionSlots)
            return false;

        PotionModel? sample = GetPlayerPotionOptions().FirstOrDefault();
        return sample != null && Hook.ShouldProcurePotion(player.RunState, null, sample.ToMutable(), player);
    }

    private static List<CardModel> GetCrossClassCandidates(Player player) =>
        ModelDb.AllCharacters
            .Where(ch => ch.Id != player.Character.Id)
            .SelectMany(ch => ch.CardPool.GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint))
            .Where(static card => card.Rarity is CardRarity.Uncommon or CardRarity.Rare && card.CanBeGeneratedByModifiers)
            .DistinctBy(static card => card.Id)
            .OrderBy(static card => card.Id.Entry, StringComparer.Ordinal)
            .ToList();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        EnsureOffersRolled();

        bool canSwap = EligibleOwnedRelics.Length > 0 && (_shopOffer != null || _rareOffer != null);
        IEnumerable<IHoverTip> offerTips = (_shopOffer?.HoverTips ?? Array.Empty<IHoverTip>())
            .Concat(_rareOffer?.HoverTips ?? Array.Empty<IHoverTip>())
            .DistinctBy(static tip => tip.Id);
        EventOption swapOption = canSwap
            ? new EventOption(
                    this,
                    () => ShowRelicSelectPageAsync(0),
                    InitialOptionKey("SWAP_SUITCASE"),
                    offerTips)
                .ThatWontSaveToChoiceHistory()
            : new EventOption(
                this,
                null,
                InitialOptionKey("SWAP_SUITCASE_LOCKED"));

        bool hasCrossClass = GetCrossClassCandidates(EventOwner).Count > 0;
        bool hasUpgraded = EventOwner.Deck.Cards.Any(static c => c.IsUpgraded);
        bool canPayGold = EventOwner.Gold >= ParcelGold;
        EventOption parcelOption = hasCrossClass && hasUpgraded
            ? new EventOption(
                this,
                () => OpenParcelAsync(useDowngradeCost: true),
                InitialOptionKey("OPEN_PARCEL"))
            : hasCrossClass && canPayGold
                ? new EventOption(
                    this,
                    () => OpenParcelAsync(useDowngradeCost: false),
                    InitialOptionKey("OPEN_PARCEL_GOLD"))
                : new EventOption(
                    this,
                    null,
                    InitialOptionKey("OPEN_PARCEL_LOCKED"));

        bool canPotion = CanReceiveRandomPotion(EventOwner);
        EventOption coatOption = canPotion
            ? new EventOption(this, CheckCoatWithPotionAsync, InitialOptionKey("CHECK_COAT"))
            : new EventOption(this, CheckCoatGoldOnlyAsync, InitialOptionKey("CHECK_COAT_GOLD"));

        return [swapOption, parcelOption, coatOption];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private void CancelToInitial()
    {
        _settling = false;
        if (EventOwner.Creature.IsDead)
            Finish("ABORTED.description");
        else
            SetEventState(InitialDescription, GenerateInitialOptions());
    }

    private Task ShowRelicSelectPageAsync(int page)
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return Task.CompletedTask;

        RelicModel[] relics = EligibleOwnedRelics;
        if (relics.Length == 0 || (_shopOffer == null && _rareOffer == null))
            return BackToInitialAsync();

        int pages = (relics.Length + PageSize - 1) / PageSize;
        page %= pages;

        var options = new List<EventOption>();
        string pickKey = $"{Id.Entry}.pages.SELECT_RELIC.options.PICK";
        foreach (RelicModel relic in relics.Skip(page * PageSize).Take(PageSize))
        {
            LocString title = L10NLookup(pickKey + ".title");
            title.Add("Relic", relic.Title.GetFormattedText());
            LocString description = L10NLookup(pickKey + ".description");
            description.Add("Relic", relic.Title.GetFormattedText());
            options.Add(new EventOption(this, () => SelectOwnedRelicAsync(relic), title, description, pickKey, relic.HoverTips)
                .ThatHasDynamicTitle()
                .ThatWontSaveToChoiceHistory());
        }

        if (pages > 1)
        {
            int nextPage = (page + 1) % pages;
            string moreKey = $"{Id.Entry}.pages.SELECT_RELIC.options.MORE";
            LocString description = L10NLookup(moreKey + ".description");
            description.Add("Page", page + 1);
            description.Add("Pages", pages);
            options.Add(new EventOption(
                    this,
                    () => ShowRelicSelectPageAsync(nextPage),
                    L10NLookup(moreKey + ".title"),
                    description,
                    moreKey,
                    Array.Empty<IHoverTip>())
                .ThatWontSaveToChoiceHistory());
        }

        options.Add(new EventOption(this, BackToInitialAsync, $"{Id.Entry}.pages.SELECT_RELIC.options.BACK")
            .ThatWontSaveToChoiceHistory());

        LocString pageDesc = L10NLookup($"{Id.Entry}.pages.SELECT_RELIC.description");
        DynamicVars.AddTo(pageDesc);
        SetEventState(pageDesc, options);
        return Task.CompletedTask;
    }

    private Task SelectOwnedRelicAsync(RelicModel ownedRelic)
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return Task.CompletedTask;

        if (!EventOwner.Relics.Contains(ownedRelic) || !ownedRelic.IsTradable)
            return ShowRelicSelectPageAsync(0);

        _selectedOwnedRelic = ownedRelic;
        SyncDynamicVars();
        return ShowChooseOfferPageAsync();
    }

    private Task ShowChooseOfferPageAsync()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return Task.CompletedTask;

        if (_selectedOwnedRelic is not { } selectedOwned
            || !EventOwner.Relics.Contains(selectedOwned)
            || (_shopOffer == null && _rareOffer == null))
        {
            return BackToInitialAsync();
        }

        SyncDynamicVars();
        var options = new List<EventOption>();

        if (_shopOffer is { } shopOffer)
        {
            IEnumerable<IHoverTip> tips = shopOffer.HoverTips
                .Concat(selectedOwned.HoverTips)
                .DistinctBy(static tip => tip.Id);
            options.Add(new EventOption(
                    this,
                    () => ConfirmSwapAsync(shopOffer),
                    $"{Id.Entry}.pages.CHOOSE_OFFER.options.TAKE_SHOP",
                    tips)
                .ThatHasDynamicTitle());
        }

        if (_rareOffer is { } rareOffer)
        {
            IEnumerable<IHoverTip> tips = rareOffer.HoverTips
                .Concat(selectedOwned.HoverTips)
                .DistinctBy(static tip => tip.Id);
            options.Add(new EventOption(
                    this,
                    () => ConfirmSwapAsync(rareOffer),
                    $"{Id.Entry}.pages.CHOOSE_OFFER.options.TAKE_RARE",
                    tips)
                .ThatHasDynamicTitle());
        }

        options.Add(new EventOption(
                this,
                () => ShowRelicSelectPageAsync(0),
                $"{Id.Entry}.pages.CHOOSE_OFFER.options.BACK")
            .ThatWontSaveToChoiceHistory());

        LocString pageDesc = L10NLookup($"{Id.Entry}.pages.CHOOSE_OFFER.description");
        DynamicVars.AddTo(pageDesc);
        SetEventState(pageDesc, options);
        return Task.CompletedTask;
    }

    private async Task ConfirmSwapAsync(RelicModel offer)
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        RelicModel? selectedOwned = _selectedOwnedRelic;
        if (selectedOwned == null || !player.Relics.Contains(selectedOwned) || !selectedOwned.IsTradable)
        {
            CancelToInitial();
            return;
        }

        await RelicCmd.Remove(selectedOwned);
        await RelicCmd.Obtain(offer, player);
        Finish("SWAP_SUITCASE.description");
    }

    private Task BackToInitialAsync()
    {
        if (!IsFinished && !_settling)
        {
            if (EventOwner.Creature.IsDead)
                Finish("ABORTED.description");
            else
                SetEventState(InitialDescription, GenerateInitialOptions());
        }
        return Task.CompletedTask;
    }

    private async Task OpenParcelAsync(bool useDowngradeCost)
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (useDowngradeCost && !player.Deck.Cards.Any(static c => c.IsUpgraded))
        {
            CancelToInitial();
            return;
        }

        if (!useDowngradeCost && player.Gold < ParcelGold)
        {
            CancelToInitial();
            return;
        }

        if (_parcelOfferedCards == null)
        {
            List<CardModel> candidates = GetCrossClassCandidates(player);
            List<CardModel> pickedCanonicals = candidates
                .StableShuffle(Rng)
                .Take(CrossClassChoiceCount)
                .ToList();

            _parcelOfferedCards = new List<CardModel>(pickedCanonicals.Count);
            foreach (CardModel canonical in pickedCanonicals)
            {
                CardModel card = player.RunState.CreateCard(canonical, player);
                if (card.IsUpgradable)
                    CardCmd.Upgrade(card, CardPreviewStyle.None);
                _parcelOfferedCards.Add(card);
            }
        }

        if (_parcelOfferedCards.Count == 0)
        {
            CancelToInitial();
            return;
        }

        var prefs = new CardSelectorPrefs(L10NLookup($"{Id.Entry}.parcelPrompt"), 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };
        CardModel? chosen = (await CardSelectCmd.FromSimpleGrid(
            new BlockingPlayerChoiceContext(),
            _parcelOfferedCards,
            player,
            prefs)).FirstOrDefault();

        if (chosen == null || player.Creature.IsDead)
        {
            CancelToInitial();
            return;
        }

        if (useDowngradeCost)
        {
            List<CardModel> upgraded = player.Deck.Cards.Where(static c => c.IsUpgraded).ToList();
            if (upgraded.Count == 0)
            {
                CancelToInitial();
                return;
            }

            CardModel? downgraded = Rng.NextItem(upgraded);
            if (downgraded != null)
            {
                CardCmd.Downgrade(downgraded);
                CardCmd.Preview(downgraded, 1.2f, CardPreviewStyle.EventLayout);
            }
        }
        else
        {
            if (player.Gold < ParcelGold)
            {
                CancelToInitial();
                return;
            }

            await PlayerCmd.LoseGold(ParcelGold, player, GoldLossType.Spent);
        }

        CardPileAddResult added = await CardPileCmd.Add(chosen, PileType.Deck);
        CardCmd.PreviewCardPileAdd(added, 1.3f, CardPreviewStyle.EventLayout);
        Finish("OPEN_PARCEL.description");
    }

    private async Task CheckCoatWithPotionAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        PotionModel? potion = CanReceiveRandomPotion(player)
            ? ThingsEventHelpers.TryCreateRandomPotionOutOfCombat(player, Rng)
            : null;
        if (potion != null)
        {
            await PotionCmd.TryToProcure(potion.ToMutable(), player);
            await PlayerCmd.GainGold(PocketGold, player);
        }
        else
        {
            await PlayerCmd.GainGold(FullGold, player);
        }

        Finish("CHECK_COAT.description");
    }

    private async Task CheckCoatGoldOnlyAsync()
    {
        if (!BeginSettlement())
            return;

        await PlayerCmd.GainGold(FullGold, EventOwner);
        Finish("CHECK_COAT.description");
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
        {
            LocString desc = L10NLookup($"{Id.Entry}.pages.{pageSuffix}");
            DynamicVars.AddTo(desc);
            SetEventFinished(desc);
        }
    }
}
