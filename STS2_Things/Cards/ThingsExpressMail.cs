using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Cards;

public sealed class ThingsExpressMail : ThingsCardModel
{
    public const int PostageGold = 120;
    public const int DiscountPercent = 30;
    public const decimal PriceMultiplier = 0.70m;

    private int _mailActIndex = -1;
    private int _mailCol = -1;
    private int _mailRow = -1;
    private bool _hasMarkedCoord;
    private bool _deliveredAtMarkedMerchant;
    private bool _postagePaid;

    public ThingsExpressMail()
        : base(-1, CardType.Quest, CardRarity.Quest, TargetType.None)
    {
    }

    public override int MaxUpgradeLevel => 0;

    public override bool CanBeGeneratedInCombat => false;

    public override CardPoolModel Pool => ModelDb.CardPool<QuestCardPool>();

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar(PostageGold),
        new DynamicVar("Discount", DiscountPercent),
    ];

    [SavedProperty]
    public int MailActIndex
    {
        get => _mailActIndex;
        set
        {
            AssertMutable();
            _mailActIndex = value;
        }
    }

    [SavedProperty]
    public int MailCol
    {
        get => _mailCol;
        set
        {
            AssertMutable();
            _mailCol = value;
        }
    }

    [SavedProperty]
    public int MailRow
    {
        get => _mailRow;
        set
        {
            AssertMutable();
            _mailRow = value;
        }
    }

    [SavedProperty]
    public bool HasMarkedCoord
    {
        get => _hasMarkedCoord;
        set
        {
            AssertMutable();
            _hasMarkedCoord = value;
        }
    }

    [SavedProperty]
    public bool DeliveredAtMarkedMerchant
    {
        get => _deliveredAtMarkedMerchant;
        set
        {
            AssertMutable();
            _deliveredAtMarkedMerchant = value;
        }
    }

    [SavedProperty]
    public bool PostagePaid
    {
        get => _postagePaid;
        set
        {
            AssertMutable();
            _postagePaid = value;
        }
    }

    public bool MarkReachableMerchant(IRunState runState)
    {
        ActMap? map = runState.Map;
        if (map == null || Owner == null)
            return false;

        List<MapPoint> candidates = CollectForwardPoints(runState, map, MapPointType.Shop);
        if (candidates.Count == 0)
            return false;

        MapPoint chosen = FindExistingSharedMark(runState, runState.CurrentActIndex, candidates)
            ?? candidates[CreateSharedActRng(runState, runState.CurrentActIndex).NextInt(candidates.Count)];

        MailActIndex = runState.CurrentActIndex;
        MailCol = chosen.coord.col;
        MailRow = chosen.coord.row;
        HasMarkedCoord = true;

        if (!chosen.Quests.Contains(this))
            chosen.AddQuest(this);

        return true;
    }

    private Rng CreateSharedActRng(IRunState runState, int actIndex) =>
        new(runState.Rng.Seed, $"{Id.Entry}:act{actIndex}");

    private MapPoint? FindExistingSharedMark(IRunState runState, int actIndex, List<MapPoint> validCandidates)
    {
        foreach (Player player in runState.Players)
        {
            foreach (CardModel card in player.Deck.Cards)
            {
                if (card is not ThingsExpressMail other || ReferenceEquals(other, this) ||
                    other.DeliveredAtMarkedMerchant || other.PostagePaid)
                {
                    continue;
                }
                if (!other.HasMarkedCoord || other.MailActIndex != actIndex)
                    continue;

                MapPoint? match = validCandidates.FirstOrDefault(
                    p => p.coord.col == other.MailCol && p.coord.row == other.MailRow);
                if (match != null)
                    return match;
            }
        }

        return null;
    }

    private bool IsAtMarkedCoord(IRunState runState) =>
        HasMarkedCoord
        && runState.CurrentActIndex == MailActIndex
        && runState.CurrentMapCoord is { } coord
        && coord.col == MailCol
        && coord.row == MailRow;

    private void RemoveQuestBadge(ActMap? map)
    {
        if (map == null || !HasMarkedCoord)
            return;

        MapCoord coord = new() { col = MailCol, row = MailRow };
        if (map.HasPoint(coord))
            map.GetPoint(coord)?.RemoveQuest(this);
    }

    private void EnsureMarkedOnMap(ActMap map, int actIndex)
    {
        if (Pile?.Type != PileType.Deck || Owner == null || DeliveredAtMarkedMerchant || PostagePaid)
            return;

        if (HasMarkedCoord && actIndex == MailActIndex)
        {
            MapCoord coord = new() { col = MailCol, row = MailRow };
            if (map.HasPoint(coord) && map.GetPoint(coord) is { } existing && !existing.Quests.Contains(this))
                existing.AddQuest(this);
            return;
        }

        if (actIndex == MailActIndex)
            return;

        List<MapPoint> shops = map.GetAllMapPoints()
            .Where(static p => p.PointType == MapPointType.Shop)
            .OrderBy(static p => p.coord.row)
            .ThenBy(static p => p.coord.col)
            .ToList();

        if (shops.Count == 0)
        {
            MailActIndex = actIndex;
            MailCol = -1;
            MailRow = -1;
            HasMarkedCoord = false;
            return;
        }

        MapPoint chosen = FindExistingSharedMark(Owner.RunState, actIndex, shops)
            ?? shops[CreateSharedActRng(Owner.RunState, actIndex).NextInt(shops.Count)];

        MailActIndex = actIndex;
        MailCol = chosen.coord.col;
        MailRow = chosen.coord.row;
        HasMarkedCoord = true;

        if (!chosen.Quests.Contains(this))
            chosen.AddQuest(this);
    }

    public override ActMap ModifyGeneratedMapLate(IRunState runState, ActMap map, int actIndex)
    {
        EnsureMarkedOnMap(map, actIndex);
        return map;
    }

    public override Task AfterMapGenerated(ActMap map, int actIndex)
    {
        EnsureMarkedOnMap(map, actIndex);
        return Task.CompletedTask;
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card != this || Pile?.Type != PileType.Deck || Owner == null || DeliveredAtMarkedMerchant || PostagePaid)
            return Task.CompletedTask;

        if (HasMarkedCoord && Owner.RunState.CurrentActIndex == MailActIndex)
        {
            MapCoord coord = new() { col = MailCol, row = MailRow };
            ActMap? map = Owner.RunState.Map;
            if (map != null && map.HasPoint(coord) && map.GetPoint(coord) is { } point && !point.Quests.Contains(this))
                point.AddQuest(this);
        }

        return Task.CompletedTask;
    }

    public override Task BeforeCardRemoved(CardModel card)
    {
        if (card != this || Owner == null || !HasMarkedCoord)
            return Task.CompletedTask;

        if (Owner.RunState.CurrentActIndex == MailActIndex)
            RemoveQuestBadge(Owner.RunState.Map);

        return Task.CompletedTask;
    }

    public override async Task BeforeRoomEntered(AbstractRoom room)
    {
        if (Pile?.Type != PileType.Deck || Owner == null)
            return;

        if (DeliveredAtMarkedMerchant && !IsAtMarkedCoord(Owner.RunState))
        {
            await CardPileCmd.RemoveFromDeck(this);
            return;
        }

        if (room is MerchantRoom && IsAtMarkedCoord(Owner.RunState))
        {
            DeliveredAtMarkedMerchant = true;
        }
    }

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (Pile?.Type != PileType.Deck || Owner == null)
            return;

        if (room is MerchantRoom && DeliveredAtMarkedMerchant && !PostagePaid)
        {
            PostagePaid = true;
            RemoveQuestBadge(Owner.RunState.Map);
            PlayerCmd.CompleteQuest(this);
            await PlayerCmd.GainGold(DynamicVars.Gold.BaseValue, Owner);
        }
    }

    public override decimal ModifyMerchantPrice(Player player, MerchantEntry entry, decimal cost)
    {
        if (Pile?.Type == PileType.Deck && player == Owner && DeliveredAtMarkedMerchant && IsAtMarkedCoord(player.RunState))
            return cost * PriceMultiplier;

        return cost;
    }

    private static List<MapPoint> CollectForwardPoints(IRunState runState, ActMap map, MapPointType targetType)
    {
        MapPoint? current = runState.CurrentMapCoord is { } coord ? map.GetPoint(coord) : null;
        if (current?.PointType == MapPointType.Boss)
            return [];

        HashSet<MapCoord> seen = [];
        if (current != null)
            seen.Add(current.coord);

        HashSet<MapCoord> visited = runState is RunState concreteState
            ? concreteState.VisitedMapCoords.ToHashSet()
            : [];

        Queue<MapPoint> queue = new();
        IEnumerable<MapPoint> initial = current != null ? current.Children : map.startMapPoints;
        foreach (MapPoint next in initial.OrderBy(static p => p.coord.row).ThenBy(static p => p.coord.col))
        {
            if (seen.Add(next.coord))
                queue.Enqueue(next);
        }

        List<MapPoint> matches = [];
        while (queue.Count > 0)
        {
            MapPoint point = queue.Dequeue();
            if (visited.Contains(point.coord))
                continue;

            if (point.PointType == targetType)
                matches.Add(point);

            if (point.PointType == MapPointType.Boss)
                continue;

            foreach (MapPoint child in point.Children.OrderBy(static p => p.coord.row).ThenBy(static p => p.coord.col))
            {
                if (seen.Add(child.coord))
                    queue.Enqueue(child);
            }
        }

        matches.Sort(static (a, b) =>
        {
            int rowCmp = a.coord.row.CompareTo(b.coord.row);
            return rowCmp != 0 ? rowCmp : a.coord.col.CompareTo(b.coord.col);
        });
        return matches;
    }
}
