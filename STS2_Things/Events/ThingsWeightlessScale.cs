using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey Corridor &amp; Glory event: 「失重石秤 / The Weightless Scale」.
/// Pure vanilla 2-option cost-structure gamble:
/// - HEAVY_PAN: Lose 40 Max HP and add 1 vanilla Folly curse (Unplayable, Eternal, Innate, Ethereal) ->
///   Upgrade EVERY card in your deck costing >= 1 Energy.
/// - LIGHT_PAN: Randomly enchant 1 deck card with vanilla Swift 2 (Draw 2 the first time played each combat).
/// </summary>
public sealed class ThingsWeightlessScale : ThingsEventModel
{
    public const int HeavyMaxHpLoss = 40;
    public const int HeavyMinCost = 1;
    public const int LightEnchantCount = 1;
    public const int SwiftAmount = 2;

    private bool _settling;

    public override bool IsShared => false;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new MaxHpVar("MaxHpLoss", HeavyMaxHpLoss),
        new IntVar("MinCost", HeavyMinCost),
        new CardsVar("SwiftCards", LightEnchantCount),
        new IntVar("SwiftAmount", SwiftAmount),
        new StringVar("Enchantment"),
    ];

    public override void CalculateVars()
    {
        if (LocManager.Instance != null)
            ((StringVar)DynamicVars["Enchantment"]).StringValue = ModelDb.Enchantment<Swift>().Title.GetFormattedText();
    }

    private static bool IsHeavyUpgradable(CardModel card) =>
        card.IsUpgradable
        && !card.EnergyCost.CostsX
        && card.EnergyCost.GetWithModifiers(CostModifiers.None) >= HeavyMinCost;

    private static bool CanEnchantSwift(CardModel card) =>
        ModelDb.Enchantment<Swift>().CanEnchant(card);

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player =>
            !player.Creature.IsDead
            && ((player.Creature.MaxHp > HeavyMaxHpLoss && player.Deck.Cards.Any(IsHeavyUpgradable))
                || player.Deck.Cards.Any(CanEnchantSwift)));

    public override IEnumerable<LocString> GameInfoOptions
    {
        get
        {
            CalculateVars();
            return DepthsEventDefaults.DescribeOptions(this, "HEAVY_PAN", "LIGHT_PAN");
        }
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        CalculateVars();
        bool canHeavy = EventOwner.Creature.MaxHp > HeavyMaxHpLoss
                        && EventOwner.Deck.Cards.Any(IsHeavyUpgradable);
        EventOption heavy = canHeavy
            ? new EventOption(
                    this,
                    HeavyPanAsync,
                    InitialOptionKey("HEAVY_PAN"),
                    [HoverTipFactory.FromCard<Folly>()])
                .ThatDecreasesMaxHp(HeavyMaxHpLoss)
            : new EventOption(
                this,
                null,
                InitialOptionKey("HEAVY_PAN_LOCKED"),
                [HoverTipFactory.FromCard<Folly>()]);

        bool canLight = EventOwner.Deck.Cards.Any(CanEnchantSwift);
        EventOption light = canLight
            ? new EventOption(
                this,
                LightPanAsync,
                InitialOptionKey("LIGHT_PAN"),
                HoverTipFactory.FromEnchantment<Swift>(SwiftAmount))
            : new EventOption(
                this,
                null,
                InitialOptionKey("LIGHT_PAN_LOCKED"),
                HoverTipFactory.FromEnchantment<Swift>(SwiftAmount));

        List<EventOption> options = [heavy, light];
        // Zero-softlock fallback when both options are locked (e.g. a co-op peer lacking Max HP and eligible cards).
        if (!canHeavy && !canLight)
        {
            options.Add(new EventOption(this, LeaveAsync, InitialOptionKey("LEAVE")));
        }

        return options;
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
            Finish("ABORTED");
        else
            SetEventState(InitialDescription, GenerateInitialOptions());
    }

    private async Task HeavyPanAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        await LoseEventOwnerMaxHpAsync(new ThrowingPlayerChoiceContext(), HeavyMaxHpLoss);
        if (player.Creature.IsDead)
        {
            Finish("HEAVY_LOSS");
            return;
        }

        List<CardModel> heavyCards = player.Deck.Cards.Where(IsHeavyUpgradable).ToList();
        foreach (CardModel card in heavyCards)
            CardCmd.Upgrade(card, CardPreviewStyle.EventLayout);

        await CardPileCmd.AddCurseToDeck<Folly>(player);
        Finish("HEAVY_PAN");
    }

    private Task LightPanAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;

        Player player = EventOwner;
        List<CardModel> allEligible = player.Deck.Cards.Where(CanEnchantSwift).ToList();
        if (allEligible.Count == 0)
        {
            CancelToInitial();
            return Task.CompletedTask;
        }

        // Prefer non-zero-cost cards first, then fill from any remaining enchantable cards.
        List<CardModel> preferred = allEligible
            .Where(static c => !c.EnergyCost.CostsX && c.EnergyCost.GetWithModifiers(CostModifiers.None) >= 1)
            .ToList();
        List<CardModel> secondary = allEligible.Except(preferred).ToList();
        preferred.UnstableShuffle(Rng);
        secondary.UnstableShuffle(Rng);

        List<CardModel> chosen = preferred.Concat(secondary).Take(LightEnchantCount).ToList();
        foreach (CardModel card in chosen)
        {
            CardCmd.Enchant<Swift>(card, SwiftAmount);
            if (NCardEnchantVfx.Create(card) is { } vfx)
                NRun.Instance?.GlobalUi.CardPreviewContainer.AddChildSafely(vfx);
        }

        Finish("LIGHT_PAN");
        return Task.CompletedTask;
    }

    private Task LeaveAsync()
    {
        if (IsFinished || _settling)
            return Task.CompletedTask;
        _settling = true;
        Finish("ABORTED");
        return Task.CompletedTask;
    }

    private void Finish(string pageKey)
    {
        if (IsFinished)
            return;
        CalculateVars();
        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }
}
