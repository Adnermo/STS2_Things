using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Relics;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「半幅星夜 / Half-Finished Starry Night」.
/// - OVERPAINT: Remove 1 chosen card, pick 1 of 3 Upgraded Uncommon/Rare class cards;
///   gain 1-combat event relic 「未干油彩」 (<see cref="ThingsWetOilPaint"/>) that scribbles 2 opening Hand cards.
/// - SCRAPE_REPAINT: Free Transform of up to 2 chosen cards.
/// - TAKE_CANVAS: Free 3-card Colorless card reward.
/// </summary>
public sealed class ThingsHalfStarryNight : ThingsEventModel
{
    public const int OverpaintOfferCount = 3;
    public const int TransformMaxCards = 2;
    public const int ColorlessOfferCount = 3;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar("OfferCount", OverpaintOfferCount),
        new CardsVar("TransformCount", TransformMaxCards),
        new CardsVar("ColorlessCount", ColorlessOfferCount),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "OVERPAINT", "SCRAPE_REPAINT", "TAKE_CANVAS");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Append(ModelDb.Affliction<ThingsScribbled>().OverlayPath)
            .Distinct();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool canRemove = EventOwner.Deck.Cards.Any(static c => c.IsRemovable);
        EventOption overpaintOption = canRemove
            ? new EventOption(
                this,
                OverpaintAsync,
                InitialOptionKey("OVERPAINT"),
                HoverTipFactory.FromRelic<ThingsWetOilPaint>())
            : new EventOption(
                this,
                null,
                InitialOptionKey("OVERPAINT_LOCKED"),
                HoverTipFactory.FromRelic<ThingsWetOilPaint>());

        int transformableCount = EventOwner.Deck.Cards.Count(static c => c.IsTransformable);
        DynamicVars["TransformCount"].BaseValue = Math.Min(TransformMaxCards, Math.Max(1, transformableCount));
        EventOption scrapeOption = transformableCount > 0
            ? new EventOption(
                this,
                ScrapeRepaintAsync,
                InitialOptionKey("SCRAPE_REPAINT"),
                HoverTipFactory.Static(StaticHoverTip.Transform))
            : new EventOption(
                this,
                null,
                InitialOptionKey("SCRAPE_REPAINT_LOCKED"),
                HoverTipFactory.Static(StaticHoverTip.Transform));

        EventOption canvasOption = new(
            this,
            TakeCanvasAsync,
            InitialOptionKey("TAKE_CANVAS"));

        return [overpaintOption, scrapeOption, canvasOption];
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

    private async Task OverpaintAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (!player.Deck.Cards.Any(static c => c.IsRemovable))
        {
            CancelToInitial();
            return;
        }

        var removePrefs = new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };
        CardModel? removed = (await CardSelectCmd.FromDeckForRemoval(player, removePrefs)).FirstOrDefault();
        if (removed == null || player.Creature.IsDead || !player.Deck.Cards.Contains(removed))
        {
            CancelToInitial();
            return;
        }

        await CardPileCmd.RemoveFromDeck([removed]);

        CardCreationOptions highTierOptions = CardCreationOptions.ForNonCombatWithUniformOdds(
                [player.Character.CardPool],
                static card => card.Rarity is CardRarity.Uncommon or CardRarity.Rare)
            .WithFlags(CardCreationFlags.NoRarityModification);
        List<CardCreationResult> offers = CardFactory.CreateForReward(player, OverpaintOfferCount, highTierOptions).ToList();

        foreach (CardCreationResult offer in offers)
        {
            if (offer.Card.IsUpgradable)
                CardCmd.Upgrade(offer.Card, CardPreviewStyle.None);
        }

        if (offers.Count > 0)
        {
            var pickPrefs = new CardSelectorPrefs(L10NLookup($"{Id.Entry}.overpaintPrompt"), 1);
            List<CardModel> chosen = (await CardSelectCmd.FromSimpleGridForRewards(
                new BlockingPlayerChoiceContext(),
                offers,
                player,
                pickPrefs)).ToList();

            foreach (CardModel card in chosen)
            {
                CardPileAddResult added = await CardPileCmd.Add(card, PileType.Deck);
                CardCmd.PreviewCardPileAdd(added, 1.3f, CardPreviewStyle.EventLayout);
            }

            PlayerMapPointHistoryEntry? historyEntry = player.RunState.CurrentMapPointHistoryEntry?.GetEntry(player.NetId);
            if (historyEntry != null)
            {
                foreach (CardCreationResult skipped in offers.Where(o => !chosen.Contains(o.Card)))
                    historyEntry.CardChoices.Add(new CardChoiceHistoryEntry(skipped.Card, wasPicked: false));
            }
        }

        if (player.Relics.OfType<ThingsWetOilPaint>().FirstOrDefault() is { } existingPaint)
            existingPaint.Extend();
        else
            await RelicCmd.Obtain<ThingsWetOilPaint>(player);

        Finish("OVERPAINT.description");
    }

    private async Task ScrapeRepaintAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        int available = player.Deck.Cards.Count(static c => c.IsTransformable);
        if (available <= 0)
        {
            CancelToInitial();
            return;
        }

        int count = Math.Min(TransformMaxCards, available);
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, 1, count)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };
        List<CardModel> selected = (await CardSelectCmd.FromDeckForTransformation(player, prefs)).ToList();
        if (selected.Count == 0 || player.Creature.IsDead)
        {
            CancelToInitial();
            return;
        }

        foreach (CardModel card in selected)
        {
            if (player.Deck.Cards.Contains(card) && card.IsTransformable)
                await CardCmd.TransformToRandom(card, Rng, CardPreviewStyle.EventLayout);
        }

        Finish("SCRAPE_REPAINT.description");
    }

    private async Task TakeCanvasAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        CardCreationOptions colorlessOptions = CardCreationOptions
            .ForNonCombatWithDefaultOdds([ModelDb.CardPool<ColorlessCardPool>()]);
        await RewardsCmd.OfferCustom(player, [new CardReward(colorlessOptions, ColorlessOfferCount, player)]);
        Finish("TAKE_CANVAS.description");
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
