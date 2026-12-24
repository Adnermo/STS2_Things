using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「海风敞窗 / The Open Sea Window」.
/// - LET_WIND_TAKE: Choose 1..2 non-Basic transformable cards to Transform and Upgrade.
/// - HOLD_CORNERS: Choose 1 card from your Deck to Remove.
/// </summary>
public sealed class ThingsOpenSeaWindow : ThingsEventModel
{
    public const int MaxTransformCards = 2;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CardsVar("TransformCount", MaxTransformCards)];

    private static bool IsNonBasicTransformable(CardModel? card) =>
        card != null && card.Rarity != CardRarity.Basic && card.IsTransformable;

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static p =>
            !p.Creature.IsDead
            && (p.Deck.Cards.Any(static c => c.Rarity != CardRarity.Basic && c.IsTransformable)
                || p.Deck.Cards.Any(static c => c.IsRemovable)));

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "LET_WIND_TAKE", "HOLD_CORNERS");

    public override void CalculateVars()
    {
        SyncDynamicVars();
    }

    private void SyncDynamicVars()
    {
        if (Owner == null)
            return;

        int nonBasicTransformableCount = EventOwner.Deck.Cards.Count(IsNonBasicTransformable);
        DynamicVars["TransformCount"].BaseValue = nonBasicTransformableCount > 0
            ? Math.Min(MaxTransformCards, nonBasicTransformableCount)
            : 1;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        SyncDynamicVars();

        int nonBasicTransformableCount = EventOwner.Deck.Cards.Count(IsNonBasicTransformable);
        EventOption windOption = nonBasicTransformableCount > 0
            ? new EventOption(
                this,
                LetWindTakeAsync,
                InitialOptionKey("LET_WIND_TAKE"),
                HoverTipFactory.Static(StaticHoverTip.Transform))
            : new EventOption(
                this,
                null,
                InitialOptionKey("LET_WIND_TAKE_LOCKED"),
                HoverTipFactory.Static(StaticHoverTip.Transform));

        bool hasRemovable = EventOwner.Deck.Cards.Any(static c => c.IsRemovable);
        EventOption holdOption = hasRemovable
            ? new EventOption(this, HoldCornersAsync, InitialOptionKey("HOLD_CORNERS"))
            : new EventOption(this, null, InitialOptionKey("HOLD_CORNERS_LOCKED"));

        List<EventOption> options = [windOption, holdOption];
        // Zero-softlock fallback when both options are locked (e.g. a co-op peer with no transformable non-Basic or removable cards).
        if (nonBasicTransformableCount == 0 && !hasRemovable)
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
            Finish("ABORTED.description");
        else
            SetEventState(InitialDescription, GenerateInitialOptions());
    }

    private async Task LetWindTakeAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        int available = player.Deck.Cards.Count(IsNonBasicTransformable);
        if (available <= 0)
        {
            CancelToInitial();
            return;
        }

        int maxSelect = Math.Min(MaxTransformCards, available);
        DynamicVars["TransformCount"].BaseValue = maxSelect;
        LocString prompt = L10NLookup($"{Id.Entry}.windPrompt");
        DynamicVars.AddTo(prompt);
        var prefs = new CardSelectorPrefs(prompt, 1, maxSelect)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };

        List<CardModel> selected = (await CardSelectCmd.FromDeckGeneric(
            player,
            prefs,
            IsNonBasicTransformable)).ToList();

        if (selected.Count == 0 || player.Creature.IsDead)
        {
            CancelToInitial();
            return;
        }

        foreach (CardModel card in selected)
        {
            if (!player.Deck.Cards.Contains(card) || !IsNonBasicTransformable(card))
                continue;

            CardPileAddResult result = await CardCmd.TransformToRandom(card, Rng, CardPreviewStyle.None);
            if (result.cardAdded is { } transformed)
            {
                if (transformed.IsUpgradable)
                    CardCmd.Upgrade(transformed, CardPreviewStyle.None);
                CardCmd.Preview(transformed, 1.3f, CardPreviewStyle.EventLayout);
            }
        }

        Finish("LET_WIND_TAKE.description");
    }

    private async Task HoldCornersAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (!player.Deck.Cards.Any(static c => c.IsRemovable))
        {
            CancelToInitial();
            return;
        }

        var prefs = new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };
        CardModel? selected = (await CardSelectCmd.FromDeckForRemoval(player, prefs)).FirstOrDefault();
        if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected))
        {
            CancelToInitial();
            return;
        }

        await CardPileCmd.RemoveFromDeck([selected]);
        Finish("HOLD_CORNERS.description");
    }

    private Task LeaveAsync()
    {
        if (IsFinished || _settling)
            return Task.CompletedTask;
        _settling = true;
        Finish("LEAVE.description");
        return Task.CompletedTask;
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
