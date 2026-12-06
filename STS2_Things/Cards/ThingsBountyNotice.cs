using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Cards;

public sealed class ThingsBountyNotice : ThingsCardModel
{
    public const int EnrageMaxHpPercent = 20;
    public const int EnrageStrength = 2;
    public const int BonusGold = 150;

    private int _bountyActIndex = -1;
    private int _bountyCol = -1;
    private int _bountyRow = -1;
    private bool _hasMarkedCoord;
    private bool _bountySettled;

    public ThingsBountyNotice()
        : base(-1, CardType.Quest, CardRarity.Quest, TargetType.None)
    {
    }

    public override int MaxUpgradeLevel => 0;

    public override bool CanBeGeneratedInCombat => false;

    public override CardPoolModel Pool => ModelDb.CardPool<QuestCardPool>();

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar(BonusGold),
        new DynamicVar("HpPercent", EnrageMaxHpPercent),
        new PowerVar<StrengthPower>(EnrageStrength),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<StrengthPower>()];

    [SavedProperty]
    public int BountyActIndex
    {
        get => _bountyActIndex;
        set
        {
            AssertMutable();
            _bountyActIndex = value;
        }
    }

    [SavedProperty]
    public int BountyCol
    {
        get => _bountyCol;
        set
        {
            AssertMutable();
            _bountyCol = value;
        }
    }

    [SavedProperty]
    public int BountyRow
    {
        get => _bountyRow;
        set
        {
            AssertMutable();
            _bountyRow = value;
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

    [SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]
    public bool BountySettled
    {
        get => _bountySettled;
        set
        {
            AssertMutable();
            _bountySettled = value;
        }
    }

    public bool MarkReachableElite(IRunState runState)
    {
        ActMap? map = runState.Map;
        if (map == null || Owner == null)
            return false;

        List<MapPoint> candidates = CollectForwardPoints(runState, map, MapPointType.Elite);
        if (candidates.Count == 0)
            return false;

        MapPoint chosen = FindExistingSharedMark(runState, runState.CurrentActIndex, candidates)
            ?? candidates[CreateSharedActRng(runState, runState.CurrentActIndex).NextInt(candidates.Count)];

        BountyActIndex = runState.CurrentActIndex;
        BountyCol = chosen.coord.col;
        BountyRow = chosen.coord.row;
        HasMarkedCoord = true;

        if (!chosen.Quests.Contains(this))
            chosen.AddQuest(this);

        return true;
    }

    private Rng CreateSharedActRng(IRunState runState, int actIndex) =>
        new(runState.Rng.Seed, $"{Id.Entry}:act{actIndex}");

    private MapPoint? FindExistingSharedMark(IRunState runState, int actIndex, List<MapPoint> validCandidates)
    {
        // Iterate players in canonical slot order so every peer resolves the exact same target.
        // Because new marks also use a slot-independent run-seed RNG, concurrent multiplayer choices
        // remain strictly click-order-independent while aligning cross-floor or carryover holders.
        foreach (Player player in runState.Players)
        {
            foreach (CardModel card in player.Deck.Cards)
            {
                if (card is not ThingsBountyNotice other || ReferenceEquals(other, this) || other.BountySettled)
                    continue;
                if (!other.HasMarkedCoord || other.BountyActIndex != actIndex)
                    continue;

                MapPoint? match = validCandidates.FirstOrDefault(
                    p => p.coord.col == other.BountyCol && p.coord.row == other.BountyRow);
                if (match != null)
                    return match;
            }
        }

        return null;
    }

    private bool IsPrimaryActiveEmpowerer(IRunState runState)
    {
        foreach (Player player in runState.Players)
        {
            if (!player.IsActiveForHooks)
                continue;

            foreach (CardModel card in player.Deck.Cards)
            {
                if (card is ThingsBountyNotice notice && !notice.BountySettled && notice.IsAtMarkedCoord(runState))
                    return ReferenceEquals(notice, this);
            }
        }

        return true;
    }

    private bool IsAtMarkedCoord(IRunState runState) =>
        HasMarkedCoord
        && runState.CurrentActIndex == BountyActIndex
        && runState.CurrentMapCoord is { } coord
        && coord.col == BountyCol
        && coord.row == BountyRow;

    private void RemoveQuestBadge(ActMap? map)
    {
        if (map == null || !HasMarkedCoord)
            return;

        MapCoord coord = new() { col = BountyCol, row = BountyRow };
        if (map.HasPoint(coord))
            map.GetPoint(coord)?.RemoveQuest(this);
    }

    private void EnsureMarkedOnMap(ActMap map, int actIndex)
    {
        if (Pile?.Type != PileType.Deck || Owner == null || BountySettled)
            return;

        if (HasMarkedCoord && actIndex == BountyActIndex)
        {
            MapCoord coord = new() { col = BountyCol, row = BountyRow };
            if (map.HasPoint(coord) && map.GetPoint(coord) is { } existing && !existing.Quests.Contains(this))
                existing.AddQuest(this);
            return;
        }

        if (actIndex == BountyActIndex)
            return;

        List<MapPoint> elites = map.GetAllMapPoints()
            .Where(static p => p.PointType == MapPointType.Elite)
            .OrderBy(static p => p.coord.row)
            .ThenBy(static p => p.coord.col)
            .ToList();

        if (elites.Count == 0)
        {
            BountyActIndex = actIndex;
            BountyCol = -1;
            BountyRow = -1;
            HasMarkedCoord = false;
            return;
        }

        MapPoint chosen = FindExistingSharedMark(Owner.RunState, actIndex, elites)
            ?? elites[CreateSharedActRng(Owner.RunState, actIndex).NextInt(elites.Count)];

        BountyActIndex = actIndex;
        BountyCol = chosen.coord.col;
        BountyRow = chosen.coord.row;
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
        if (card != this || Pile?.Type != PileType.Deck || Owner == null || BountySettled)
            return Task.CompletedTask;

        if (HasMarkedCoord && Owner.RunState.CurrentActIndex == BountyActIndex)
        {
            MapCoord coord = new() { col = BountyCol, row = BountyRow };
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

        if (Owner.RunState.CurrentActIndex == BountyActIndex)
            RemoveQuestBadge(Owner.RunState.Map);

        return Task.CompletedTask;
    }

    public override async Task BeforeCombatStart()
    {
        if (Pile?.Type != PileType.Deck || Owner == null || BountySettled || !IsAtMarkedCoord(Owner.RunState))
            return;

        // When multiple players (or duplicate copies) share the same marked elite,
        // apply the +20% Max HP / +2 Strength empowerment only once instead of compounding.
        if (!IsPrimaryActiveEmpowerer(Owner.RunState))
            return;

        ICombatState? combatState = Owner.Creature.CombatState;
        if (combatState == null)
            return;

        List<Creature> enemies = combatState.Enemies.Where(static e => e.IsAlive).ToList();
        decimal hpPercent = DynamicVars["HpPercent"].BaseValue;
        decimal strengthBonus = DynamicVars.Strength.BaseValue;

        foreach (Creature enemy in enemies)
        {
            if (!enemy.IsAlive)
                continue;

            int hpBonus = Math.Max(1, (int)Math.Round(enemy.MaxHp * (hpPercent / 100m)));
            await CreatureCmd.GainMaxHp(enemy, hpBonus);
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                enemy,
                strengthBonus,
                null,
                null);
        }
    }

    public override bool TryModifyRewardsLate(Player player, List<Reward> rewards, AbstractRoom? room)
    {
        if (Pile?.Type != PileType.Deck || BountySettled || player != Owner || room is not CombatRoom || !IsAtMarkedCoord(player.RunState))
            return false;

        BountySettled = true;
        rewards.Add(new GoldReward(DynamicVars.Gold.IntValue, player));
        rewards.Add(CreateRareRelicReward(player));
        return true;
    }

    public override async Task AfterCombatVictory(CombatRoom room)
    {
        if (Pile?.Type != PileType.Deck || Owner == null || !IsAtMarkedCoord(Owner.RunState))
            return;

        if (!BountySettled)
        {
            BountySettled = true;
            room.AddExtraReward(Owner, new GoldReward(DynamicVars.Gold.IntValue, Owner));
            room.AddExtraReward(Owner, CreateRareRelicReward(Owner));
        }

        RemoveQuestBadge(Owner.RunState.Map);
        PlayerCmd.CompleteQuest(this);
        await CardPileCmd.RemoveFromDeck(this);
    }

    private static RelicReward CreateRareRelicReward(Player player)
    {
        player.PopulateRelicGrabBagIfNecessary(player.RunState.Rng.UpFront);
        RelicModel rareRelic = RelicFactory.PullNextRelicFromFront(
            player,
            RelicRarity.Rare,
            candidate => player.Relics.All(owned => owned.Id != candidate.Id));
        return new RelicReward(rareRelic.ToMutable(), player);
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
