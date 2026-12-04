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
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Acts;
using STS2_Things.Cards;
using STS2_Things.Core.Models;
using STS2_Things.Map.Journey;
using STS2_Things.Relics;

namespace STS2_Things.Events;

public sealed class ThingsStampBookEvent : ThingsEventModel
{
    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    public override bool IsAllowed(IRunState runState) =>
        runState.Act is ThingsJourney
        && runState.Players.Any(static p =>
            !p.Creature.IsDead
            && !p.Deck.Cards.Any(static c => c is ThingsStampBookQuest)
            && p.GetRelic<ThingsGildedPass>() == null)
        && CanReachAllStampCategories(runState);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "TAKE_BOOK", "TEAR_PAGE");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat(ModelDb.Card<ThingsStampBookQuest>().AllPortraitPaths)
            .Distinct();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool hasRemovable = EventOwner.Deck.Cards.Any(static c => c.IsRemovable);
        EventOption tearPageOption = hasRemovable
            ? new EventOption(this, TearPage, InitialOptionKey("TEAR_PAGE"))
            : new EventOption(this, null, InitialOptionKey("TEAR_PAGE_LOCKED"));

        return
        [
            new EventOption(
                this,
                TakeBook,
                InitialOptionKey("TAKE_BOOK"),
                HoverTipFactory.FromCardWithCardHoverTips<ThingsStampBookQuest>()),
            tearPageOption,
        ];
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

    private async Task TakeBook()
    {
        if (!BeginSettlement())
            return;

        ThingsStampBookQuest card = EventOwner.RunState.CreateCard<ThingsStampBookQuest>(EventOwner);
        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(card, PileType.Deck));
        await Cmd.CustomScaledWait(0.5f, 1.2f);
        Finish("TAKE_BOOK.description");
    }

    private async Task TearPage()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (!player.Deck.Cards.Any(static c => c.IsRemovable))
        {
            CancelToInitial();
            return;
        }

        CardModel? selected = (await CardSelectCmd.FromDeckForRemoval(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.removePrompt"), 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            },
            static card => card.IsRemovable)).FirstOrDefault();

        if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected) || !selected.IsRemovable)
        {
            CancelToInitial();
            return;
        }

        await CardPileCmd.RemoveFromDeck(selected);
        Finish("TEAR_PAGE.description");
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }

    private static bool CanReachAllStampCategories(IRunState runState)
    {
        ActMap? map = runState.Map;
        if (map == null)
            return false;

        JourneyRailwayPlan? plan = JourneyRailwayPlan.Resolve(runState, map);
        if (plan == null)
            return false;

        MapPoint? current = runState.CurrentMapCoord is { } coord ? map.GetPoint(coord) : null;
        if (current?.PointType == MapPointType.Boss)
            return false;

        HashSet<MapCoord> seen = [];
        if (current != null)
            seen.Add(current.coord);

        HashSet<MapCoord> visited = runState is RunState concreteState
            ? concreteState.VisitedMapCoords.ToHashSet()
            : [];

        Queue<MapPoint> queue = new();
        IEnumerable<MapPoint> initial = current != null ? current.Children : map.startMapPoints;
        foreach (MapPoint next in initial)
        {
            if (seen.Add(next.coord))
                queue.Enqueue(next);
        }

        bool hasRail = false;
        bool hasCorridor = false;
        bool hasService = false;

        while (queue.Count > 0)
        {
            MapPoint point = queue.Dequeue();
            if (visited.Contains(point.coord) || point.PointType == MapPointType.Boss)
                continue;

            if (plan.IsRailStation(point.coord) && point.coord.row >= plan.StartRow)
                hasRail = true;
            else if (!plan.IsRailStation(point.coord))
                hasCorridor = true;

            if (point.PointType is MapPointType.RestSite or MapPointType.Shop)
                hasService = true;

            if (hasRail && hasCorridor && hasService)
                return true;

            foreach (MapPoint child in point.Children)
            {
                if (seen.Add(child.coord))
                    queue.Enqueue(child);
            }
        }

        return hasRail && hasCorridor && hasService;
    }
}
