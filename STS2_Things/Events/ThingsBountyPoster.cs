using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Cards;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

public sealed class ThingsBountyPoster : ThingsEventModel
{
    public const int DepositGold = 45;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new GoldVar("DepositGold", DepositGold)];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static p =>
            !p.Creature.IsDead
            && !p.Deck.Cards.Any(static c => c is ThingsBountyNotice))
        && HasForwardNode(runState, static p => p.PointType == MapPointType.Elite);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "TEAR_POSTER", "TAKE_DEPOSIT");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat(ModelDb.Card<ThingsBountyNotice>().AllPortraitPaths)
            .Distinct();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        return
        [
            new EventOption(
                this,
                TearPoster,
                InitialOptionKey("TEAR_POSTER"),
                HoverTipFactory.FromCardWithCardHoverTips<ThingsBountyNotice>()),
            new EventOption(
                this,
                TakeDeposit,
                InitialOptionKey("TAKE_DEPOSIT")),
        ];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private async Task TearPoster()
    {
        if (!BeginSettlement())
            return;

        ThingsBountyNotice card = EventOwner.RunState.CreateCard<ThingsBountyNotice>(EventOwner);
        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(card, PileType.Deck));
        if (card.Pile?.Type == PileType.Deck)
            card.MarkReachableElite(EventOwner.RunState);

        await Cmd.CustomScaledWait(0.5f, 1.2f);
        Finish("TEAR_POSTER.description");
    }

    private async Task TakeDeposit()
    {
        if (!BeginSettlement())
            return;

        await PlayerCmd.GainGold(DynamicVars["DepositGold"].BaseValue, EventOwner);
        Finish("TAKE_DEPOSIT.description");
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }

    private static bool HasForwardNode(IRunState runState, Func<MapPoint, bool> predicate)
    {
        ActMap? map = runState.Map;
        if (map == null)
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

        while (queue.Count > 0)
        {
            MapPoint point = queue.Dequeue();
            if (visited.Contains(point.coord) || point.PointType == MapPointType.Boss)
                continue;

            if (predicate(point))
                return true;

            foreach (MapPoint child in point.Children)
            {
                if (seen.Add(child.coord))
                    queue.Enqueue(child);
            }
        }

        return false;
    }
}
