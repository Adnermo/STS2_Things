using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Things.Core.Localization;
using STS2_Things.Core.Models;
using STS2_Things.Enchantments;

namespace STS2_Things.Events;

/// <summary>
/// Depths event offering Tezcatara's Ember (0 cost + Eternal + +3 Attack damage) for 8 Max HP + 2 Eternal Burns,
/// or Removal (+ Common Relic if Rare) paired with a Disperse-enchanted Burn.
/// </summary>
public sealed class ThingsCrackedBrazier : ThingsEventModel
{
    public const int TemperMaxHpLoss = 8;
    public const int TemperEternalBurnCount = 2;
    internal const string EternalKeywordSavedPropertyName = "ThingsEternalKeyword";

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new MaxHpVar(TemperMaxHpLoss),
        new IntVar("EternalBurnCount", TemperEternalBurnCount),
        new LocalizedStringVar("Burn", static _ => new LocString("cards", "BURN.title").GetFormattedText()),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(player =>
            !player.Creature.IsDead
            && ((player.Creature.MaxHp > TemperMaxHpLoss && player.Deck.Cards.Any(CanTemper))
                || player.Deck.Cards.Any(card => card.IsRemovable)));

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "TEMPER", "BURN_CARD");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat([ModelDb.Enchantment<TezcatarasEmber>().IconPath, ModelDb.Enchantment<ThingsDisperse>().IconPath])
            .Concat(ModelDb.Card<Burn>().AllPortraitPaths)
            .Distinct();

    private static bool CanTemper(CardModel? card) =>
        card != null
        && !card.EnergyCost.CostsX
        && ModelDb.Enchantment<TezcatarasEmber>().CanEnchant(card);

    private static CardModel CreateEternalBurnPreview()
    {
        CardModel preview = ModelDb.Card<Burn>().ToMutable();
        preview.AddKeyword(CardKeyword.Eternal);
        return preview;
    }

    private static CardModel CreateDispersedBurnPreview()
    {
        CardModel preview = ModelDb.Card<Burn>().ToMutable();
        CardCmd.Enchant<ThingsDisperse>(preview, 1m);
        return preview;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool lowMaxHp = EventOwner.Creature.MaxHp <= TemperMaxHpLoss;
        bool hasTemperCard = EventOwner.Deck.Cards.Any(CanTemper);
        CardModel previewBurn = CreateEternalBurnPreview();
        IEnumerable<IHoverTip> temperHoverTips = IHoverTip.RemoveDupes(
            HoverTipFactory.FromEnchantment<TezcatarasEmber>()
                .Append(HoverTipFactory.FromCard(previewBurn))
                .Concat(previewBurn.HoverTips));
        EventOption temperOption = (lowMaxHp, hasTemperCard) switch
        {
            (true, _) => new EventOption(
                this,
                null,
                InitialOptionKey("TEMPER_LOW_HP"),
                temperHoverTips),
            (false, false) => new EventOption(
                this,
                null,
                InitialOptionKey("TEMPER_NO_CARD"),
                temperHoverTips),
            _ => new EventOption(
                this,
                TemperCard,
                InitialOptionKey("TEMPER"),
                temperHoverTips)
                .ThatDecreasesMaxHp(TemperMaxHpLoss),
        };

        bool hasRemovable = EventOwner.Deck.Cards.Any(card => card.IsRemovable);
        CardModel previewDispersedBurn = CreateDispersedBurnPreview();
        IEnumerable<IHoverTip> burnHoverTips = IHoverTip.RemoveDupes(
            HoverTipFactory.FromEnchantment<ThingsDisperse>()
                .Append(HoverTipFactory.FromCard(previewDispersedBurn))
                .Concat(previewDispersedBurn.HoverTips));
        EventOption burnOption = hasRemovable
            ? new EventOption(
                this,
                BurnCard,
                InitialOptionKey("BURN_CARD"),
                burnHoverTips)
            : new EventOption(
                this,
                null,
                InitialOptionKey("BURN_NO_CARD"),
                burnHoverTips);

        bool canTemper = !lowMaxHp && hasTemperCard;
        List<EventOption> options = [temperOption, burnOption];
        // Zero-softlock fallback only when both temper and burn options are locked.
        if (!canTemper && !hasRemovable)
        {
            options.Add(new EventOption(this, Leave, InitialOptionKey("LEAVE")));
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

    private async Task TemperCard()
    {
        if (!BeginSettlement())
            return;
        Player player = EventOwner;
        if (player.Creature.MaxHp <= TemperMaxHpLoss || !player.Deck.Cards.Any(CanTemper))
        {
            CancelToInitial();
            return;
        }

        CardModel? selected = await ThingsEventHelpers.SelectCardForEnchantmentAsync<TezcatarasEmber>(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.temperPrompt"), 1) { Cancelable = true, RequireManualConfirmation = true },
            CanTemper);

        if (selected == null || player.Creature.IsDead || player.Creature.MaxHp <= TemperMaxHpLoss ||
            !player.Deck.Cards.Contains(selected) || !CanTemper(selected))
        {
            CancelToInitial();
            return;
        }

        await LoseEventOwnerMaxHpAsync(new ThrowingPlayerChoiceContext(), TemperMaxHpLoss);
        if (player.Creature.IsDead)
        {
            Finish("TEMPER.loss");
            return;
        }

        CardCmd.Enchant<TezcatarasEmber>(selected, 1m);
        CardCmd.Preview(selected, 1.4f, CardPreviewStyle.EventLayout);
        CardModel[] burns = new CardModel[TemperEternalBurnCount];
        for (int i = 0; i < TemperEternalBurnCount; i++)
        {
            CardModel burn = player.RunState.CreateCard<Burn>(player);
            burn.AddKeyword(CardKeyword.Eternal);
            burns[i] = burn;
        }

        IReadOnlyList<CardPileAddResult> burnResults = await CardPileCmd.Add(burns, PileType.Deck);
        CardCmd.PreviewCardPileAdd(burnResults, 2f);
        Finish("TEMPER.description");
    }

    private async Task BurnCard()
    {
        if (!BeginSettlement())
            return;
        Player player = EventOwner;
        if (!player.Deck.Cards.Any(card => card.IsRemovable))
        {
            CancelToInitial();
            return;
        }

        CardModel? selected = (await CardSelectCmd.FromDeckForRemoval(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.burnPrompt"), 1) { Cancelable = true, RequireManualConfirmation = true },
            card => card.IsRemovable)).FirstOrDefault();

        if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected) || !selected.IsRemovable)
        {
            CancelToInitial();
            return;
        }

        bool wasRare = selected.Rarity == CardRarity.Rare;
        await CardPileCmd.RemoveFromDeck([selected]);
        CardModel dispersedBurn = player.RunState.CreateCard<Burn>(player);
        CardCmd.Enchant<ThingsDisperse>(dispersedBurn, 1m);
        CardPileAddResult burnResult = await CardPileCmd.Add(dispersedBurn, PileType.Deck);
        CardCmd.PreviewCardPileAdd([burnResult], 1.8f, CardPreviewStyle.EventLayout);
        if (wasRare && ThingsEventHelpers.HasGrabBagRelic(player, RelicRarity.Common))
        {
            await ThingsEventHelpers.ObtainGrabBagRelicAsync(player, RelicRarity.Common);
            Finish("BURN_RARE.description");
            return;
        }

        Finish("BURN_CARD.description");
    }

    private Task Leave()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;
        Finish("LEAVE.description");
        return Task.CompletedTask;
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
