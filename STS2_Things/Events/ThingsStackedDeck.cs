using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;
using STS2_Things.Enchantments;

namespace STS2_Things.Events;

/// <summary>
/// Act 1 shared event (Overgrowth + Underdocks): 「老千的洗牌台 / The Stacked Deck」.
/// Mirrors vanilla enchantment events (<c>FieldOfManSizedHoles</c> / <c>WaterloggedScriptorium</c>):
/// - BOTTOM_DECK: Enchant up to 3 eligible cards in Deck with <see cref="ThingsBottomDecked"/> (沉铅 / Lead-Clipped)
///   via native <see cref="CardSelectCmd.FromDeckForEnchantment"/> + <see cref="CardCmd.Enchant{T}"/> + <see cref="NCardEnchantVfx"/>.
/// - SECOND_TURN_DRAW: Enchant 1 eligible card in Deck with <see cref="ThingsSecondTurn"/> (暗藏 / Sleeved).
/// - FLIP_COMPARTMENT: Add 1 pre-rolled cross-class 0-cost card to Deck (always available).
/// </summary>
public sealed class ThingsStackedDeck : ThingsEventModel
{
    public const int MaxBottomDeckCards = 3;

    private CardModel? _compartmentCard;
    private bool _rolled;
    private bool _settling;

    public override bool IsShared => false;

    public CardModel? CompartmentCard => _compartmentCard;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _compartmentCard = null;
        _rolled = false;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("BottomCount", MaxBottomDeckCards),
        new StringVar("BottomEnchant"),
        new StringVar("SleeveEnchant"),
        new StringVar("CompartmentCard"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "BOTTOM_DECK", "SECOND_TURN_DRAW", "FLIP_COMPARTMENT");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat([ModelDb.Enchantment<ThingsBottomDecked>().IconPath, ModelDb.Enchantment<ThingsSecondTurn>().IconPath])
            .Distinct();

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        if (!isPreFinished)
            EnsureOfferRolled();
        return Task.CompletedTask;
    }

    public override void CalculateVars()
    {
        ((StringVar)DynamicVars["BottomEnchant"]).StringValue =
            ModelDb.Enchantment<ThingsBottomDecked>().Title.GetFormattedText();
        ((StringVar)DynamicVars["SleeveEnchant"]).StringValue =
            ModelDb.Enchantment<ThingsSecondTurn>().Title.GetFormattedText();

        if (Owner == null)
            return;
        EnsureOfferRolled();
    }

    private static bool IsEligibleCrossClassZeroCost(CardModel card, IRunState runState)
    {
        if (card.EnergyCost.CostsX || card.EnergyCost.Canonical != 0)
            return false;
        if (card.Rarity is not (CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare))
            return false;
        if (card.Type is not (CardType.Attack or CardType.Skill or CardType.Power))
            return false;
        if (runState.Players.Count > 1 && card.MultiplayerConstraint == CardMultiplayerConstraint.SingleplayerOnly)
            return false;
        if (runState.Players.Count <= 1 && card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly)
            return false;
        return card.CanBeGeneratedInCombat;
    }

    private void EnsureOfferRolled()
    {
        ((StringVar)DynamicVars["BottomEnchant"]).StringValue =
            ModelDb.Enchantment<ThingsBottomDecked>().Title.GetFormattedText();
        ((StringVar)DynamicVars["SleeveEnchant"]).StringValue =
            ModelDb.Enchantment<ThingsSecondTurn>().Title.GetFormattedText();

        if (Owner == null)
            return;

        if (!_rolled)
        {
            _rolled = true;
            Player player = EventOwner;
            IRunState runState = player.RunState;
            List<CardModel> candidates = ModelDb.AllCharacterCardPools
                .Where(pool => pool.Id != player.Character.CardPool.Id)
                .SelectMany(pool => pool.GetUnlockedCards(player.UnlockState, runState.CardMultiplayerConstraint))
                .Where(card => IsEligibleCrossClassZeroCost(card, runState))
                .GroupBy(static card => card.Id)
                .Select(static g => g.First())
                .OrderBy(static card => card.Id.Entry)
                .ToList();

            if (candidates.Count == 0)
            {
                candidates = player.Character.CardPool
                    .GetUnlockedCards(player.UnlockState, runState.CardMultiplayerConstraint)
                    .Where(card => IsEligibleCrossClassZeroCost(card, runState))
                    .OrderBy(static card => card.Id.Entry)
                    .ToList();
            }

            CardModel canonical = candidates.Count > 0
                ? Rng.NextItem(candidates)!
                : ModelDb.Card<Finesse>();
            _compartmentCard = (CardModel)canonical.ToMutable();
            _compartmentCard.Owner = player;
        }

        ((StringVar)DynamicVars["CompartmentCard"]).StringValue = _compartmentCard?.Title ?? string.Empty;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        EnsureOfferRolled();
        Player player = EventOwner;

        ThingsBottomDecked bottomCanonical = ModelDb.Enchantment<ThingsBottomDecked>();
        bool canBottom = player.Deck.Cards.Any(bottomCanonical.CanEnchant);
        EventOption bottomOption = canBottom
            ? new EventOption(this, BottomDeckAsync, InitialOptionKey("BOTTOM_DECK"), HoverTipFactory.FromEnchantment<ThingsBottomDecked>())
            : new EventOption(this, null, InitialOptionKey("BOTTOM_DECK_LOCKED"));

        ThingsSecondTurn sleeveCanonical = ModelDb.Enchantment<ThingsSecondTurn>();
        bool canSecondTurn = player.Deck.Cards.Any(sleeveCanonical.CanEnchant);
        EventOption secondTurnOption = canSecondTurn
            ? new EventOption(this, SecondTurnDrawAsync, InitialOptionKey("SECOND_TURN_DRAW"), HoverTipFactory.FromEnchantment<ThingsSecondTurn>())
            : new EventOption(this, null, InitialOptionKey("SECOND_TURN_DRAW_LOCKED"));

        List<IHoverTip> cardTips = [];
        if (_compartmentCard != null)
        {
            cardTips.Add(HoverTipFactory.FromCard(_compartmentCard));
            cardTips.AddRange(_compartmentCard.HoverTips);
        }

        EventOption flipOption = new(
            this,
            FlipCompartmentAsync,
            InitialOptionKey("FLIP_COMPARTMENT"),
            cardTips);

        return [bottomOption, secondTurnOption, flipOption];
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
        LocString desc = InitialDescription;
        DynamicVars.AddTo(desc);
        SetEventState(desc, GenerateInitialOptions());
    }

    private static void SpawnEnchantVfx(CardModel card)
    {
        NCardEnchantVfx? vfx = NCardEnchantVfx.Create(card);
        if (vfx != null)
            NRun.Instance?.GlobalUi.CardPreviewContainer.AddChildSafely(vfx);
    }

    private async Task BottomDeckAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        ThingsBottomDecked enchantment = ModelDb.Enchantment<ThingsBottomDecked>();
        int eligibleCount = player.Deck.Cards.Count(enchantment.CanEnchant);
        if (eligibleCount <= 0)
        {
            CancelToInitial();
            return;
        }

        int maxSelect = Math.Min(MaxBottomDeckCards, eligibleCount);
        CardSelectorPrefs prefs = new(CardSelectorPrefs.EnchantSelectionPrompt, 1, maxSelect)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };
        List<CardModel> selected = (await CardSelectCmd.FromDeckForEnchantment(player, enchantment, 1, prefs))
            .Where(c => player.Deck.Cards.Contains(c) && enchantment.CanEnchant(c))
            .Take(MaxBottomDeckCards)
            .ToList();
        if (selected.Count == 0 || player.Creature.IsDead)
        {
            CancelToInitial();
            return;
        }

        foreach (CardModel card in selected)
        {
            CardCmd.Enchant<ThingsBottomDecked>(card, 1m);
            SpawnEnchantVfx(card);
        }

        Finish("BOTTOM_DECK");
    }

    private async Task SecondTurnDrawAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        ThingsSecondTurn enchantment = ModelDb.Enchantment<ThingsSecondTurn>();
        if (!player.Deck.Cards.Any(enchantment.CanEnchant))
        {
            CancelToInitial();
            return;
        }

        CardSelectorPrefs prefs = new(CardSelectorPrefs.EnchantSelectionPrompt, 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };
        CardModel? selected = (await CardSelectCmd.FromDeckForEnchantment(player, enchantment, 1, prefs))
            .FirstOrDefault();
        if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected) || !enchantment.CanEnchant(selected))
        {
            CancelToInitial();
            return;
        }

        CardCmd.Enchant<ThingsSecondTurn>(selected, 1m);
        SpawnEnchantVfx(selected);
        Finish("SECOND_TURN_DRAW");
    }

    private async Task FlipCompartmentAsync()
    {
        if (!BeginSettlement())
            return;

        EnsureOfferRolled();
        if (_compartmentCard != null)
        {
            CardModel granted = EventOwner.RunState.CreateCard(_compartmentCard.CanonicalInstance, EventOwner);
            CardPileAddResult addResult = await CardPileCmd.Add(granted, PileType.Deck);
            CardCmd.PreviewCardPileAdd(addResult);
        }

        Finish("FLIP_COMPARTMENT");
    }

    private void Finish(string pageKey)
    {
        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }
}
