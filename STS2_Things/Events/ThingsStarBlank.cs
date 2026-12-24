using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Cards;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

public sealed class ThingsStarBlank : ThingsEventModel
{
    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static p =>
            !p.Creature.IsDead
            && !p.Deck.Cards.Any(static c => c is ThingsStarBlankQuest))
        && (runState.CurrentActIndex < 2 || HasForwardNode(runState, static p => p.PointType == MapPointType.RestSite));

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "TAKE_BLANK", "SHATTER_SCRAP");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat(ModelDb.Card<ThingsStarBlankQuest>().AllPortraitPaths)
            .Distinct();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool hasUpgradable = EventOwner.Deck.Cards.Any(static c => c.IsUpgradable);
        EventOption shatterOption = hasUpgradable
            ? new EventOption(this, ShatterScrapAsync, InitialOptionKey("SHATTER_SCRAP"))
            : new EventOption(this, null, InitialOptionKey("SHATTER_SCRAP_LOCKED"));

        return
        [
            new EventOption(
                this,
                TakeBlankAsync,
                InitialOptionKey("TAKE_BLANK"),
                HoverTipFactory.FromCardWithCardHoverTips<ThingsStarBlankQuest>()),
            shatterOption,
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

    private async Task TakeBlankAsync()
    {
        if (!BeginSettlement())
            return;

        ThingsStarBlankQuest card = EventOwner.RunState.CreateCard<ThingsStarBlankQuest>(EventOwner);
        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(card, PileType.Deck));
        await Cmd.CustomScaledWait(0.5f, 1.2f);
        Finish("TAKE_BLANK.description");
    }

    private Task ShatterScrapAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;

        List<CardModel> upgradable = EventOwner.Deck.Cards.Where(static c => c.IsUpgradable).ToList();
        if (upgradable.Count == 0)
        {
            CancelToInitial();
            return Task.CompletedTask;
        }

        Rng rng = base.Rng ?? EventOwner.PlayerRng.Rewards;
        List<CardModel> pool = new(upgradable);
        List<CardModel> toUpgrade = [];
        int count = Math.Min(2, pool.Count);
        for (int i = 0; i < count; i++)
        {
            int index = rng.NextInt(pool.Count);
            toUpgrade.Add(pool[index]);
            pool.RemoveAt(index);
        }

        foreach (CardModel card in toUpgrade)
        {
            CardCmd.Upgrade(card, CardPreviewStyle.EventLayout);
        }

        Finish("SHATTER_SCRAP.description");
        return Task.CompletedTask;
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
