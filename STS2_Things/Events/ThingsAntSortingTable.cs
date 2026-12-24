using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Localization;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Hive event offering batch duplicate removal (two matching cards + Doubt curse),
/// or Goopy enchantment on a Defend card for Gold.
/// </summary>
public sealed class ThingsAntSortingTable : ThingsEventModel
{
    public const int GlueGoldCost = 45;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar(GlueGoldCost),
        new LocalizedStringVar("Curse", static _ => new LocString("cards", "DOUBT.title").GetFormattedText()),
    ];

    public override bool IsAllowed(IRunState runState)
    {
        List<Player> alive = runState.Players.Where(static player => !player.Creature.IsDead).ToList();
        return alive.Count > 0
            && alive.All(static player => player.Gold >= GlueGoldCost)
            && alive.Any(static player => DuplicateRemovableCandidates(player).Count >= 2
                                          || player.Deck.Cards.Any(CanApplyGoopy));
    }

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "CULL", "GLUE");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat([ModelDb.Enchantment<Goopy>().IconPath])
            .Distinct();

    private static List<CardModel> DuplicateRemovableCandidates(Player player)
    {
        List<CardModel> removable = player.Deck.Cards.Where(card => card.IsRemovable).ToList();
        HashSet<ModelId> duplicateIds = removable
            .GroupBy(card => card.Id)
            .Where(group => group.Count() >= 2)
            .Select(group => group.Key)
            .ToHashSet();
        return removable.Where(card => duplicateIds.Contains(card.Id)).ToList();
    }

    private static bool CanApplyGoopy(CardModel? card) =>
        card != null && ModelDb.Enchantment<Goopy>().CanEnchant(card);

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool canCull = DuplicateRemovableCandidates(EventOwner).Count >= 2;
        EventOption cullOption = canCull
            ? new EventOption(
                this,
                CullDuplicates,
                InitialOptionKey("CULL"),
                HoverTipFactory.FromCardWithCardHoverTips<Doubt>())
            : new EventOption(
                this,
                null,
                InitialOptionKey("CULL_NO_PAIRS"),
                HoverTipFactory.FromCardWithCardHoverTips<Doubt>());

        bool hasGoopyCard = EventOwner.Deck.Cards.Any(CanApplyGoopy);
        bool hasGold = EventOwner.Gold >= GlueGoldCost;
        EventOption glueOption = (!hasGoopyCard, !hasGold) switch
        {
            (true, _) => new EventOption(
                this,
                null,
                InitialOptionKey("GLUE_NO_CARD"),
                HoverTipFactory.FromEnchantment<Goopy>()),
            (false, true) => new EventOption(
                this,
                null,
                InitialOptionKey("GLUE_NO_GOLD"),
                HoverTipFactory.FromEnchantment<Goopy>()),
            _ => new EventOption(
                this,
                ApplyChitinGlue,
                InitialOptionKey("GLUE"),
                HoverTipFactory.FromEnchantment<Goopy>()),
        };

        bool canGlue = hasGoopyCard && hasGold;
        List<EventOption> options = [cullOption, glueOption];
        if (!canCull && !canGlue)
            options.Add(new EventOption(this, Leave, InitialOptionKey("LEAVE")));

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

    private async Task CullDuplicates()
    {
        if (!BeginSettlement())
            return;
        Player player = EventOwner;
        HashSet<CardModel> candidates = DuplicateRemovableCandidates(player).ToHashSet();
        if (candidates.Count < 2)
        {
            CancelToInitial();
            return;
        }

        CardModel? first = (await CardSelectCmd.FromDeckForRemoval(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.cullFirstPrompt"), 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            },
            candidates.Contains))
            .FirstOrDefault();

        if (first == null || player.Creature.IsDead || !player.Deck.Cards.Contains(first) || !first.IsRemovable)
        {
            CancelToInitial();
            return;
        }

        CardModel? second = (await CardSelectCmd.FromDeckForRemoval(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.cullSecondPrompt"), 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            },
            card => card != first && card.Id == first.Id && card.IsRemovable))
            .FirstOrDefault();

        if (second == null || player.Creature.IsDead ||
            !player.Deck.Cards.Contains(first) || !player.Deck.Cards.Contains(second))
        {
            CancelToInitial();
            return;
        }

        await CardPileCmd.RemoveFromDeck([first, second]);
        await CardPileCmd.AddCurseToDeck<Doubt>(player);
        Finish("CULL.description");
    }

    private async Task ApplyChitinGlue()
    {
        if (!BeginSettlement())
            return;
        Player player = EventOwner;
        if (player.Gold < GlueGoldCost || !player.Deck.Cards.Any(CanApplyGoopy))
        {
            CancelToInitial();
            return;
        }

        CardModel? selected = await ThingsEventHelpers.SelectCardForEnchantmentAsync<Goopy>(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.gluePrompt"), 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            },
            CanApplyGoopy);

        if (selected == null || player.Creature.IsDead || player.Gold < GlueGoldCost ||
            !player.Deck.Cards.Contains(selected) || !CanApplyGoopy(selected))
        {
            CancelToInitial();
            return;
        }

        await PlayerCmd.LoseGold(GlueGoldCost, player, GoldLossType.Spent);
        // Goopy starts at Amount = 1 (adding Amount - 1 = 0 initially) and increments +1 each play.
        CardCmd.Enchant<Goopy>(selected, 1m);
        CardCmd.Preview(selected, 1.4f, CardPreviewStyle.EventLayout);
        Finish("GLUE.description");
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
