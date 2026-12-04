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
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Cards;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

public sealed class ThingsRegisteredMail : ThingsEventModel
{
    public const int FoulPotionCount = 2;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar("FoulCount", FoulPotionCount)];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static p =>
            !p.Creature.IsDead
            && !p.Deck.Cards.Any(static c => c is ThingsExpressMail))
        && HasForwardNode(runState, static p => p.PointType == MapPointType.Shop);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "ACCEPT_DELIVERY", "OPEN_MAIL");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat(ModelDb.Card<ThingsExpressMail>().AllPortraitPaths)
            .Distinct();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        return
        [
            new EventOption(
                this,
                AcceptDelivery,
                InitialOptionKey("ACCEPT_DELIVERY"),
                HoverTipFactory.FromCardWithCardHoverTips<ThingsExpressMail>()),
            new EventOption(
                this,
                OpenMail,
                InitialOptionKey("OPEN_MAIL"),
                HoverTipFactory.FromPotion<FoulPotion>()),
        ];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private async Task AcceptDelivery()
    {
        if (!BeginSettlement())
            return;

        ThingsExpressMail card = EventOwner.RunState.CreateCard<ThingsExpressMail>(EventOwner);
        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(card, PileType.Deck));
        if (card.Pile?.Type == PileType.Deck)
            card.MarkReachableMerchant(EventOwner.RunState);

        await Cmd.CustomScaledWait(0.5f, 1.2f);
        Finish("ACCEPT_DELIVERY.description");
    }

    private async Task OpenMail()
    {
        if (!BeginSettlement())
            return;

        List<Reward> rewards =
        [
            new PotionReward(ModelDb.Potion<FoulPotion>().ToMutable(), EventOwner),
            new PotionReward(ModelDb.Potion<FoulPotion>().ToMutable(), EventOwner),
        ];
        await RewardsCmd.OfferCustom(EventOwner, rewards);
        Finish("OPEN_MAIL.description");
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
