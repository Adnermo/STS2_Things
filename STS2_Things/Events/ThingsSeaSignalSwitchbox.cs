using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Acts;
using STS2_Things.Core.Models;
using STS2_Things.Map;
using STS2_Things.Potions;
using STS2_Things.Relics;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey Railway-exclusive shared event: 「海上信号楼与扳道闸 / The Sea-Signal Switchbox」.
/// - RED_LEVER: Convert up to 2 reachable ahead Monster nodes into 1 Rest Site + 1 Treasure Room;
///   each player obtains 「超速罚单」 (<see cref="ThingsOverrunTicket"/>: next 2 combats enemies +2 Str, victory +65 Gold).
/// - BLUE_LEVER: Convert 1 reachable ahead Elite node into a Treasure Room;
///   each player obtains 「信号烟雾弹」 (<see cref="ThingsSignalSmokePotion"/>: +12 Block, all enemies -4 Strength this turn).
/// - GOLD_LEVER: Each player obtains 「星轨时刻表」 (<see cref="ThingsStarRailTimetable"/>:
///   Railway station -> Heal 6 &amp; +25 Gold; Corridor -> +1 Turn-1 Draw).
/// </summary>
public sealed class ThingsSeaSignalSwitchbox : ThingsEventModel
{
    public const int MaxRedMonsterConversions = 2;
    public const int DuplicateTimetableFallbackGold = 100;
    public const int BlockedPotionFallbackGold = 55;

    private bool _settling;

    public override bool IsShared => true;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("ConvertedMonsters", MaxRedMonsterConversions),
        new IntVar("OverrunCombats", ThingsOverrunTicket.Duration),
        new IntVar("OverrunStrength", ThingsOverrunTicket.EnemyStrengthAmount),
        new GoldVar("OverrunGold", ThingsOverrunTicket.BonusGoldAmount),
        new IntVar("SmokeBlock", ThingsSignalSmokePotion.BlockAmount),
        new IntVar("SmokeStrengthLoss", ThingsSignalSmokePotion.StrengthLossAmount),
        new HealVar("TimetableHeal", ThingsStarRailTimetable.RailHealAmount),
        new GoldVar("TimetableGold", ThingsStarRailTimetable.RailGoldAmount),
        new IntVar("TimetableDraw", ThingsStarRailTimetable.CorridorDrawAmount),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Act is ThingsJourney
        && runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "RED_LEVER", "BLUE_LEVER", "GOLD_LEVER");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Append(ModelDb.Relic<ThingsOverrunTicket>().PackedIconPath)
            .Append(ModelDb.Relic<ThingsStarRailTimetable>().PackedIconPath)
            .Append(ModelDb.Potion<ThingsSignalSmokePotion>().DirectPackedImagePath)
            .Append(ModelDb.Potion<ThingsSignalSmokePotion>().LargeImagePath)
            .Distinct();

    public override void OnRoomEnter()
    {
        base.OnRoomEnter();
        if (Node?.GetNodeOrNull<Control>("%EventDescription") is { } description)
            description.CustomMinimumSize = new Vector2(description.CustomMinimumSize.X, 144);
    }

    public static List<MapPoint> GetReachableModifiableAheadPoints(IRunState runState, MapPointType targetType)
    {
        List<MapPoint> matches = [];
        if (runState.Map is not { } map || runState.CurrentMapCoord is not { } startCoord)
            return matches;

        MapPoint? startPoint = map.GetPoint(startCoord);
        if (startPoint == null)
            return matches;

        HashSet<MapCoord> visitedCoords = runState is RunState concrete
            ? concrete.VisitedMapCoords.ToHashSet()
            : [];
        HashSet<MapCoord> seen = [startPoint.coord];
        Queue<MapPoint> queue = new();
        queue.Enqueue(startPoint);

        while (queue.Count > 0)
        {
            MapPoint current = queue.Dequeue();
            if (current.PointType == MapPointType.Boss)
                continue;

            List<MapPoint> orderedChildren = current.Children
                .OrderBy(static c => c.coord.row)
                .ThenBy(static c => c.coord.col)
                .ToList();

            foreach (MapPoint child in orderedChildren)
            {
                if (!seen.Add(child.coord))
                    continue;

                if (visitedCoords.Contains(child.coord))
                    continue;

                if (child.PointType == targetType && child.CanBeModified && child.Quests.Count == 0)
                    matches.Add(child);

                if (child.PointType != MapPointType.Boss)
                    queue.Enqueue(child);
            }
        }

        return matches
            .OrderBy(static p => p.coord.row)
            .ThenBy(static p => p.coord.col)
            .ToList();
    }

    private LocString PageDescription(string page) =>
        L10NLookup($"{Id.Entry}.pages.{page}.description");

    private bool IsPrimarySharedActor
    {
        get
        {
            IReadOnlyList<Player> players = EventOwner.RunState.Players;
            if (players.Count == 0)
                return true;
            Player primary = players.FirstOrDefault(static p => !p.Creature.IsDead) ?? players[0];
            return ReferenceEquals(EventOwner, primary);
        }
    }

    private static void RefreshLiveMapVisuals(IRunState runState)
    {
        if (runState is RunState concrete && concrete.Map != null)
            Crossroads.Ledger(concrete)?.EnsurePlan(concrete, concrete.Map, concrete.CurrentActIndex);

        if (!TestMode.IsOff || runState.Map == null || NMapScreen.Instance is not { } screen || !GodotObject.IsInstanceValid(screen))
            return;

        screen.SetMap(runState.Map, runState.Rng.Seed, clearDrawings: false);
        if (runState.CurrentMapCoord is { } coord &&
            screen.GetNodeOrNull<Node>("TheMap/MapMarker") != null &&
            runState.Map.GetPoint(coord) != null)
        {
            screen.InitMarker(coord);
        }
        screen.RefreshAllPointVisuals();
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool hasMonsters = GetReachableModifiableAheadPoints(EventOwner.RunState, MapPointType.Monster).Count > 0;
        bool hasElites = GetReachableModifiableAheadPoints(EventOwner.RunState, MapPointType.Elite).Count > 0;

        PotionModel smokeCanonical = ModelDb.Potion<ThingsSignalSmokePotion>();
        List<IHoverTip> smokeTips = [HoverTipFactory.FromPotion(smokeCanonical)];
        smokeTips.AddRange(smokeCanonical.ExtraHoverTips);

        EventOption redOption = hasMonsters
            ? new EventOption(
                this,
                PullRedLeverAsync,
                InitialOptionKey("RED_LEVER"),
                HoverTipFactory.FromRelic<ThingsOverrunTicket>())
            : new EventOption(
                this,
                null,
                InitialOptionKey("RED_LEVER_LOCKED"),
                HoverTipFactory.FromRelic<ThingsOverrunTicket>());

        EventOption blueOption = hasElites
            ? new EventOption(
                this,
                LockBlueLeverAsync,
                InitialOptionKey("BLUE_LEVER"),
                smokeTips)
            : new EventOption(
                this,
                null,
                InitialOptionKey("BLUE_LEVER_LOCKED"),
                smokeTips);

        EventOption goldOption = new(
            this,
            RingGoldLeverAsync,
            InitialOptionKey("GOLD_LEVER"),
            HoverTipFactory.FromRelic<ThingsStarRailTimetable>());

        return [redOption, blueOption, goldOption];
    }

    private async Task PullRedLeverAsync()
    {
        if (_settling)
            return;

        _settling = true;
        try
        {
            if (IsPrimarySharedActor)
            {
                List<MapPoint> monsters = GetReachableModifiableAheadPoints(EventOwner.RunState, MapPointType.Monster);
                List<MapPoint> picked = monsters.TakeRandom(Math.Min(MaxRedMonsterConversions, monsters.Count), Rng).ToList();
                if (picked.Count >= 1)
                    picked[0].PointType = MapPointType.RestSite;
                if (picked.Count >= 2)
                    picked[1].PointType = MapPointType.Treasure;

                if (picked.Count > 0)
                    RefreshLiveMapVisuals(EventOwner.RunState);
            }

            if (!EventOwner.Creature.IsDead)
            {
                ThingsOverrunTicket? existing = EventOwner.GetRelic<ThingsOverrunTicket>();
                if (existing != null)
                    existing.Extend();
                else
                    await RelicCmd.Obtain<ThingsOverrunTicket>(EventOwner);
            }

            SetEventFinished(PageDescription("RED_DONE"));
        }
        finally
        {
            _settling = false;
        }
    }

    private async Task LockBlueLeverAsync()
    {
        if (_settling)
            return;

        _settling = true;
        try
        {
            if (IsPrimarySharedActor)
            {
                List<MapPoint> elites = GetReachableModifiableAheadPoints(EventOwner.RunState, MapPointType.Elite);
                if (elites.Count > 0)
                {
                    MapPoint targetElite = Rng.NextItem(elites)!;
                    targetElite.PointType = MapPointType.Treasure;
                    RefreshLiveMapVisuals(EventOwner.RunState);
                }
            }

            if (!EventOwner.Creature.IsDead)
            {
                PotionModel smoke = ModelDb.Potion<ThingsSignalSmokePotion>().ToMutable();
                if (PlayerCanModifyPotions &&
                    Hook.ShouldProcurePotion(EventOwner.RunState, EventOwner.Creature.CombatState, smoke, EventOwner))
                {
                    if (EventOwner.HasOpenPotionSlots)
                    {
                        PotionProcureResult result = await PotionCmd.TryToProcure(smoke, EventOwner);
                        if (!result.success)
                            await RewardsCmd.OfferCustom(EventOwner, [new PotionReward(smoke, EventOwner)]);
                    }
                    else
                    {
                        await RewardsCmd.OfferCustom(EventOwner, [new PotionReward(smoke, EventOwner)]);
                    }
                }
                else
                {
                    await PlayerCmd.GainGold(BlockedPotionFallbackGold, EventOwner);
                }
            }

            SetEventFinished(PageDescription("BLUE_DONE"));
        }
        finally
        {
            _settling = false;
        }
    }

    private async Task RingGoldLeverAsync()
    {
        if (_settling)
            return;

        _settling = true;
        try
        {
            if (!EventOwner.Creature.IsDead)
            {
                if (EventOwner.Relics.Any(static relic => relic is ThingsStarRailTimetable))
                    await PlayerCmd.GainGold(DuplicateTimetableFallbackGold, EventOwner);
                else
                    await RelicCmd.Obtain<ThingsStarRailTimetable>(EventOwner);
            }

            SetEventFinished(PageDescription("GOLD_DONE"));
        }
        finally
        {
            _settling = false;
        }
    }
}
