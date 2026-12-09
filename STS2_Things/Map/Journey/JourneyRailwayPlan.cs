using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using STS2_Things.Acts;
using STS2_Things.Platform;

namespace STS2_Things.Map.Journey;

/// <summary>
/// Immutable descriptor of a single directed railway branch on a <see cref="ThingsJourneyActMap"/>.
/// Nodes are stored in strict traversal order (start -&gt; end) and may contain both same-row
/// horizontal hops <c>(c, r) -&gt; (c±1, r)</c> and upward hops <c>(c, r) -&gt; (c + d, r + 1)</c>.
/// </summary>
public sealed class JourneyRailBranch
{
    public IReadOnlyList<MapCoord> Nodes { get; }

    /// <summary>
    /// <c>-1</c> if this branch enters from the left parchment border,
    /// <c>+1</c> if it enters from the right parchment border, or
    /// <c>0</c> if it forks from an internal junction station.
    /// </summary>
    public int EntryEdgeSide { get; }

    /// <summary>
    /// <c>true</c> for the mainline branch whose terminal RestSite connects to <c>RailBossCoord</c>.
    /// </summary>
    public bool ConnectsToRailBoss { get; }

    public JourneyRailBranch(
        IReadOnlyList<MapCoord> nodes,
        int entryEdgeSide,
        bool connectsToRailBoss)
    {
        Nodes = nodes.ToArray();
        EntryEdgeSide = entryEdgeSide < 0 ? -1 : entryEdgeSide > 0 ? 1 : 0;
        ConnectsToRailBoss = connectsToRailBoss;
    }
}

/// <summary>
/// Immutable descriptor of the multi-branch crisscrossing railway network and dual side-by-side bosses
/// on a <see cref="ThingsJourneyActMap"/> (or its <see cref="SavedActMap"/> reconstruction).
/// </summary>
public sealed class JourneyRailwayPlan
{
    private sealed class CachedPlan(JourneyRailwayPlan? plan)
    {
        public JourneyRailwayPlan? Plan { get; } = plan;
    }

    private static readonly ConditionalWeakTable<ActMap, CachedPlan> PlanCache = new();
    private static readonly ConditionalWeakTable<RunState, HashSet<int>> DoubleBossActIndicesByRun = new();
    private static readonly AccessTools.FieldRef<ActModel, RoomSet?> ActRoomsRef =
        AccessTools.FieldRefAccess<ActModel, RoomSet?>("_rooms");
    private static readonly AccessTools.FieldRef<RoomSet, EncounterModel?> RoomSetBossRef =
        AccessTools.FieldRefAccess<RoomSet, EncounterModel?>("_boss");

    [ThreadStatic]
    private static RunState? _recordingGenerateRoomsState;

    /// <summary>Mainline stations in strict traversal order (start -&gt; terminal RestSite).</summary>
    public IReadOnlyList<MapCoord> StationCoords { get; }

    /// <summary>All railway stations across every branch in <see cref="Branches"/>.</summary>
    public IReadOnlySet<MapCoord> StationSet { get; }

    /// <summary>
    /// All directed railway edges <c>(from, to)</c> across every branch, including same-row
    /// horizontal railway hops and the terminal RestSite -&gt; <see cref="RailBossCoord"/> edge.
    /// </summary>
    public IReadOnlySet<(MapCoord From, MapCoord To)> RailEdges { get; }

    /// <summary>All branches forming the crisscrossing railway network.</summary>
    public IReadOnlyList<JourneyRailBranch> Branches { get; }

    /// <summary>
    /// Railway junction stations touched by at least 2 branches or with total railway degree
    /// (in-degree + out-degree across <see cref="RailEdges"/>) &gt;= 3.
    /// </summary>
    public IReadOnlySet<MapCoord> JunctionSet { get; }

    public MapCoord RailBossCoord { get; }
    public MapCoord CorridorBossCoord { get; }
    public int EntryEdgeSide { get; }
    public int StartRow { get; }

    /// <summary>
    /// <c>true</c> when reconstructed via topology trace fallback (mainline only; secondary branches omitted).
    /// </summary>
    public bool IsTopologyFallback { get; }

    public JourneyRailwayPlan(
        IReadOnlyList<JourneyRailBranch> branches,
        IReadOnlySet<(MapCoord From, MapCoord To)> railEdges,
        MapCoord railBossCoord,
        MapCoord corridorBossCoord,
        int entryEdgeSide,
        int startRow,
        bool isTopologyFallback = false)
    {
        JourneyRailBranch[] branchArray = branches.Where(b => b.Nodes.Count > 0).ToArray();
        Branches = branchArray;

        JourneyRailBranch? mainline = branchArray.FirstOrDefault(b => b.ConnectsToRailBoss)
            ?? branchArray.FirstOrDefault();
        StationCoords = mainline != null ? mainline.Nodes.ToArray() : Array.Empty<MapCoord>();

        HashSet<MapCoord> allStations = [];
        Dictionary<MapCoord, int> branchTouchCounts = [];
        HashSet<(MapCoord From, MapCoord To)> edgeSet = new(railEdges);

        foreach (JourneyRailBranch branch in branchArray)
        {
            HashSet<MapCoord> seenInBranch = [];
            for (int i = 0; i < branch.Nodes.Count; i++)
            {
                MapCoord node = branch.Nodes[i];
                allStations.Add(node);
                if (seenInBranch.Add(node))
                {
                    branchTouchCounts[node] = branchTouchCounts.TryGetValue(node, out int c) ? c + 1 : 1;
                }

                if (i + 1 < branch.Nodes.Count)
                {
                    edgeSet.Add((node, branch.Nodes[i + 1]));
                }
            }

            if (branch.ConnectsToRailBoss && branch.Nodes.Count > 0)
            {
                edgeSet.Add((branch.Nodes[branch.Nodes.Count - 1], railBossCoord));
            }
        }

        StationSet = allStations;
        RailEdges = edgeSet;

        Dictionary<MapCoord, int> railDegree = [];
        foreach ((MapCoord from, MapCoord to) in edgeSet)
        {
            if (allStations.Contains(from))
                railDegree[from] = railDegree.TryGetValue(from, out int dOut) ? dOut + 1 : 1;
            if (allStations.Contains(to))
                railDegree[to] = railDegree.TryGetValue(to, out int dIn) ? dIn + 1 : 1;
        }

        HashSet<MapCoord> junctions = [];
        foreach (MapCoord station in allStations)
        {
            int touches = branchTouchCounts.TryGetValue(station, out int t) ? t : 0;
            int degree = railDegree.TryGetValue(station, out int d) ? d : 0;
            if (touches >= 2 || degree >= 3)
            {
                junctions.Add(station);
            }
        }

        JunctionSet = junctions;
        RailBossCoord = railBossCoord;
        CorridorBossCoord = corridorBossCoord;
        EntryEdgeSide = entryEdgeSide < 0 ? -1 : 1;
        StartRow = startRow;
        IsTopologyFallback = isTopologyFallback;
    }

    public JourneyRailwayPlan(
        IReadOnlyList<MapCoord> stationCoords,
        IReadOnlySet<(MapCoord From, MapCoord To)> railEdges,
        MapCoord railBossCoord,
        MapCoord corridorBossCoord,
        int entryEdgeSide,
        int startRow)
        : this(
            stationCoords.Count > 0
                ? [new JourneyRailBranch(stationCoords, entryEdgeSide < 0 ? -1 : 1, connectsToRailBoss: true)]
                : Array.Empty<JourneyRailBranch>(),
            railEdges,
            railBossCoord,
            corridorBossCoord,
            entryEdgeSide,
            startRow)
    {
    }

    public bool IsRailStation(MapCoord coord) => StationSet.Contains(coord);

    public bool IsRailEdge(MapCoord from, MapCoord to) => RailEdges.Contains((from, to));

    public bool IsHorizontalRailEdge(MapCoord from, MapCoord to) =>
        from.row == to.row && IsRailEdge(from, to);

    public bool IsJunctionStation(MapCoord coord) => JunctionSet.Contains(coord);

    public static bool IsJourneyDualBossMap(IRunState? runState, ActMap? map)
    {
        if (runState == null || map == null)
            return false;
        if (Sts2VersionSeam.IsBlitz(runState))
            return false;
        if (runState.Act is not ThingsJourney)
            return false;
        if (map is ThingsJourneyActMap)
            return true;

        return map.SecondBossMapPoint != null &&
               map.BossMapPoint.coord.row == map.SecondBossMapPoint.coord.row &&
               map.BossMapPoint.coord.col != map.SecondBossMapPoint.coord.col;
    }

    public static bool IsDualBossA10Active()
    {
        RunManager? runManager = RunManager.Instance;
        IRunState? runState = runManager?.DebugOnlyGetState();
        return IsDualBossA10Active(runState);
    }

    internal static bool IsRecordingGenerateRoomsFor(RunState? state) =>
        state != null && ReferenceEquals(_recordingGenerateRoomsState, state);

    internal static void BeginGenerateRoomsCapture(RunState? state)
    {
        _recordingGenerateRoomsState = state;
        if (state == null)
            return;

        HashSet<int> indices = DoubleBossActIndicesByRun.GetOrCreateValue(state);
        indices.Clear();
    }

    internal static void RecordGenerateRoomsSecondBossTarget(ActModel? act)
    {
        RunState? state = _recordingGenerateRoomsState;
        if (state == null || act == null)
            return;

        IReadOnlyList<ActModel> acts = state.Acts;
        for (int i = 0; i < acts.Count; i++)
        {
            if (ReferenceEquals(acts[i], act))
            {
                DoubleBossActIndicesByRun.GetOrCreateValue(state).Add(i);
                return;
            }
        }
    }

    internal static void EndGenerateRoomsCapture(RunState? state)
    {
        if (state == null || ReferenceEquals(_recordingGenerateRoomsState, state))
        {
            _recordingGenerateRoomsState = null;
        }
    }

    private static bool TryReadHasSecondBoss(ActModel? act) =>
        act != null && ActRoomsRef(act)?.HasSecondBoss == true;

    private static bool HasGeneratedBoss(ActModel? act) =>
        act != null && ActRoomsRef(act) is { } rooms && RoomSetBossRef(rooms) != null;

    internal static bool IsDualBossA10Active(IRunState? runState)
    {
        if (Sts2VersionSeam.IsBlitz(runState))
            return false;

        RunManager? runManager = RunManager.Instance;
        bool doubleBossAscension = runManager is { IsInProgress: true, AscensionManager: not null }
            ? runManager.AscensionManager.HasLevel(AscensionLevel.DoubleBoss)
            : Sts2VersionSeam.HasDoubleBossAscension(runState);
        if (!doubleBossAscension)
            return false;

        if (runState == null)
            return true;

        IReadOnlyList<ActModel> acts = runState.Acts;
        int currentActIndex = runState.CurrentActIndex;
        if (acts.Count == 0 || currentActIndex < 0 || currentActIndex >= acts.Count)
            return true;

        // Layer 1: exact runtime signal recorded during RunManager.GenerateRooms (covers vanilla,
        // Act4Heart's IL-shifted Act 3 double-boss slot, ActLikeIt2 swaps, and arbitrary multi-act mods).
        if (runState is RunState concreteState &&
            DoubleBossActIndicesByRun.TryGetValue(concreteState, out HashSet<int>? recordedIndices))
        {
            return recordedIndices.Contains(currentActIndex);
        }

        // Layer 2: structural fallback for save/reload, upgraded Act-4 saves, and test fixtures
        // where RunManager.GenerateRooms did not run in the current process.
        for (int j = currentActIndex + 1; j < acts.Count; j++)
        {
            if (TryReadHasSecondBoss(acts[j]))
                return false;
        }

        if (currentActIndex == acts.Count - 1)
        {
            // Journey is the final act. Stay active unless an earlier non-Journey act (excluding an
            // all-acts double-boss run where Act 1 also has a second boss) already holds the slot.
            bool act0HasSecondBoss = acts.Count > 1 && TryReadHasSecondBoss(acts[0]);
            if (!act0HasSecondBoss)
            {
                for (int j = 1; j < currentActIndex; j++)
                {
                    if (acts[j] is not ThingsJourney && TryReadHasSecondBoss(acts[j]))
                        return false;
                }
            }

            return true;
        }

        // Trailing acts exist after currentActIndex (e.g. Act 4 epilogue such as TheEnding):
        // double-boss applies here only when every trailing act is a non-Double-Boss epilogue
        // (single-boss pool or already generated without a second boss).
        for (int j = currentActIndex + 1; j < acts.Count; j++)
        {
            ActModel trailing = acts[j];
            bool singleBossPool = trailing.AllBossEncounters.Take(2).Count() <= 1;
            if (!singleBossPool && !HasGeneratedBoss(trailing))
                return false;
        }

        return true;
    }

    internal static bool IsInActiveBossCombat(IRunState? runState) =>
        runState?.CurrentRoom is CombatRoom { RoomType: RoomType.Boss, IsPreFinished: false };

    internal static bool IsA10SecondBossUnlocked(IRunState? runState) =>
        runState != null &&
        IsDualBossA10Active(runState) &&
        GetBossesDefeatedInCurrentAct(runState) == 1 &&
        !IsInActiveBossCombat(runState);

    public static int GetBossesDefeatedInCurrentAct(IRunState runState)
    {
        // Count ONLY terminal boss map points (MapPointType.Boss), never arbitrary event/mod
        // rooms that happened to push a RoomType.Boss entry earlier in Act 3.
        int historyBossCount = 0;
        if (runState.CurrentActIndex >= 0 && runState.CurrentActIndex < runState.MapPointHistory.Count)
        {
            IReadOnlyList<MapPointHistoryEntry> actHistory = runState.MapPointHistory[runState.CurrentActIndex];
            for (int i = 0; i < actHistory.Count; i++)
            {
                if (actHistory[i].MapPointType == MapPointType.Boss)
                {
                    historyBossCount++;
                }
            }
        }

        int visitedBossCount = 0;
        if (runState is RunState concreteState && concreteState.Map != null)
        {
            ActMap map = concreteState.Map;
            MapCoord bossCoord = map.BossMapPoint.coord;
            MapCoord? secondBossCoord = map.SecondBossMapPoint?.coord;
            bool visitedFirst = false;
            bool visitedSecond = false;
            IReadOnlyList<MapCoord> visited = concreteState.VisitedMapCoords;
            for (int i = 0; i < visited.Count; i++)
            {
                MapCoord coord = visited[i];
                if (coord == bossCoord)
                    visitedFirst = true;
                else if (secondBossCoord.HasValue && coord == secondBossCoord.Value)
                    visitedSecond = true;
            }

            if (visitedFirst)
                visitedBossCount++;
            if (visitedSecond)
                visitedBossCount++;
        }

        return Math.Max(historyBossCount, visitedBossCount);
    }

    public static MapPoint? GetOtherBossPoint(ActMap map, MapCoord coord)
    {
        if (map.SecondBossMapPoint == null)
            return null;
        if (coord == map.BossMapPoint.coord)
            return map.SecondBossMapPoint;
        if (coord == map.SecondBossMapPoint.coord)
            return map.BossMapPoint;
        return null;
    }

    public static JourneyRailwayPlan? Resolve(IRunState? runState, ActMap? map)
    {
        if (map == null)
            return null;

        if (map is ThingsJourneyActMap journeyMap)
            return journeyMap.RailwayPlan;

        if (!IsJourneyDualBossMap(runState, map))
            return null;

        if (PlanCache.TryGetValue(map, out CachedPlan? cached))
            return cached.Plan;

        JourneyRailwayPlan? resolved = ReconstructForSavedMap(runState!, map);
        PlanCache.AddOrUpdate(map, new CachedPlan(resolved));
        return resolved;
    }

    private static JourneyRailwayPlan? ReconstructForSavedMap(IRunState runState, ActMap map)
    {
        if (map.SecondBossMapPoint == null)
            return null;

        // Strategy 1: Deterministic replay of ThingsJourneyActMap using the run seed.
        // Because ThingsJourneyActMap carves all railway branches before reading MapPointTypeCounts,
        // the replayed network matches both standard maps and BigGameHunter-modified maps.
        try
        {
            ThingsJourneyActMap standardReplay = ThingsJourneyActMap.CreateFor(runState, replaceTreasureWithElites: false);
            if (MatchesMap(standardReplay.RailwayPlan, map))
                return standardReplay.RailwayPlan;

            ThingsJourneyActMap eliteRowReplay = ThingsJourneyActMap.CreateFor(runState, replaceTreasureWithElites: true);
            if (MatchesMap(eliteRowReplay.RailwayPlan, map))
                return eliteRowReplay.RailwayPlan;
        }
        catch (Exception)
        {
            // Fall through to topology trace if act/map state was externally mutated.
        }

        // Strategy 2: Deterministic topology trace backward from SecondBossMapPoint's top-row parent.
        return TraceFallbackPlanFromTopology(map);
    }

    private static bool MatchesMap(JourneyRailwayPlan candidate, ActMap map)
    {
        if (map.SecondBossMapPoint == null)
            return false;
        if (candidate.RailBossCoord != map.SecondBossMapPoint.coord)
            return false;
        if (candidate.CorridorBossCoord != map.BossMapPoint.coord)
            return false;
        if (candidate.Branches.Count == 0 || candidate.StationCoords.Count == 0)
            return false;

        foreach (MapCoord station in candidate.StationSet)
        {
            if (map.GetPoint(station) == null)
                return false;
        }

        foreach ((MapCoord from, MapCoord to) in candidate.RailEdges)
        {
            MapPoint? parent = map.GetPoint(from);
            if (parent == null || !parent.Children.Any(c => c.coord == to))
                return false;
        }

        return true;
    }

    private static JourneyRailwayPlan? TraceFallbackPlanFromTopology(ActMap map)
    {
        MapPoint? railBoss = map.SecondBossMapPoint;
        if (railBoss == null)
            return null;

        int topRow = map.GetRowCount() - 1;
        bool railOnLeft = railBoss.coord.col < map.BossMapPoint.coord.col;

        MapPoint? terminal = railBoss.parents
            .Where(p => p.coord.row == topRow)
            .OrderBy(p => Math.Abs(p.coord.col - railBoss.coord.col))
            .ThenBy(p => railOnLeft ? p.coord.col : -p.coord.col)
            .FirstOrDefault();

        if (terminal == null)
            return null;

        List<MapCoord> reversedStations = [terminal.coord];
        HashSet<MapCoord> visited = [terminal.coord];
        MapPoint current = terminal;
        int startRow = Math.Min(ThingsJourneyActMap.RailwayStartRow, topRow);

        while (current.coord.row > startRow)
        {
            int targetRow = current.coord.row - 1;
            MapPoint? nextParent = current.parents
                .Where(p => !visited.Contains(p.coord) && (p.coord.row == current.coord.row || p.coord.row == targetRow))
                .OrderBy(p => p.coord.row == current.coord.row ? 0 : 1)
                .ThenBy(p => Math.Abs(p.coord.col - current.coord.col))
                .ThenBy(p => railOnLeft ? p.coord.col : -p.coord.col)
                .FirstOrDefault();

            if (nextParent == null)
                break;

            visited.Add(nextParent.coord);
            reversedStations.Add(nextParent.coord);
            current = nextParent;
        }

        reversedStations.Reverse();
        HashSet<(MapCoord From, MapCoord To)> edges = [];
        for (int i = 0; i < reversedStations.Count - 1; i++)
        {
            edges.Add((reversedStations[i], reversedStations[i + 1]));
        }
        edges.Add((terminal.coord, railBoss.coord));

        int entrySide = reversedStations[0].col <= map.GetColumnCount() / 2 ? -1 : 1;
        JourneyRailBranch mainline = new(reversedStations, entrySide, connectsToRailBoss: true);
        return new JourneyRailwayPlan(
            [mainline],
            edges,
            railBoss.coord,
            map.BossMapPoint.coord,
            entrySide,
            reversedStations[0].row,
            isTopologyFallback: true);
    }
}
