using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;

namespace STS2_Things.Map.Journey;

/// <summary>
/// 9-column, +1-floor dual side-by-side boss ActMap for <c>ThingsJourney</c>.
/// Generates a 19th-century horizontally &amp; vertically crisscrossing 3-branch coastal railway
/// network (Sweeping Mainline + Opposite-Margin Cross-Express + Upper Cross-Switch Loop) feeding
/// exclusively into <see cref="SecondBossMapPoint"/> (Rail Boss), interwoven with a planar 9-column
/// Corridor path network whose top RestSites feed exclusively into <see cref="BossMapPoint"/>
/// (Corridor Boss), with strict DAG acyclicity, level crossings, and zero Corridor-vs-Corridor crossings.
/// </summary>
public sealed class ThingsJourneyActMap : ActMap
{
    public const int MapWidth = 9;
    public const int RailwayStartRow = 3;
    public const int LeftBossCol = 2;
    public const int RightBossCol = 6;

    private const int FreePathCount = 4;
    private const int MinCorridorTopNodes = 2;
    private const int MinRailwayMonsters = 4;
    private const int MaxPreferredRailwayMonsters = 8;

    private static readonly Dictionary<MapPointType, int> LowestRowByPointType = new()
    {
        [MapPointType.RestSite] = 4,
        [MapPointType.Elite] = 6
    };

    private static readonly HashSet<MapPointType> UpperMapPointRestrictions = [MapPointType.RestSite];

    private static readonly HashSet<MapPointType> ParentChildRestrictions =
    [
        MapPointType.Elite,
        MapPointType.RestSite,
        MapPointType.Treasure,
        MapPointType.Shop
    ];

    private static readonly HashSet<MapPointType> SiblingPointTypeRestrictions =
    [
        MapPointType.RestSite,
        MapPointType.Monster,
        MapPointType.Unknown,
        MapPointType.Elite,
        MapPointType.Shop
    ];

    private readonly MapPointTypeCounts _pointTypeCounts;
    private readonly int _mapLength;
    private readonly int _topRow;
    private readonly int _midTreasureRow;
    private readonly int _lateTreasureRow;
    private readonly Rng _rng;
    private readonly bool _railOnLeft;
    private readonly int _entryEdgeSide;
    private readonly int _uTop;
    private readonly int _railTopCol;

    private readonly List<JourneyRailBranch> _railBranches = [];
    private readonly List<MapPoint> _mainlineStations = [];
    private readonly List<MapPoint> _allRailStations = [];
    private readonly HashSet<MapCoord> _railCoordSet = [];
    private readonly HashSet<(MapCoord From, MapCoord To)> _railEdges = [];
    private readonly HashSet<MapCoord> _protectedCoords = [];
    private readonly HashSet<(MapCoord From, MapCoord To)> _protectedEdges = [];
    private readonly Dictionary<int, int> _rowHorizontalDirU = [];
    private readonly Dictionary<int, int> _rowHorizontalHops = [];

    private MapPoint? _track2EntryStation;
    private int _apexRow;
    private int _farU;

    public override MapPoint BossMapPoint { get; }
    public override MapPoint StartingMapPoint { get; }
    public override MapPoint? SecondBossMapPoint { get; }
    public bool ShouldReplaceTreasureWithElites { get; }
    public JourneyRailwayPlan RailwayPlan { get; }

    protected override MapPoint?[,] Grid { get; }

    public ThingsJourneyActMap(
        Rng mapRng,
        ActModel actModel,
        bool isMultiplayer,
        bool shouldReplaceTreasureWithElites,
        MapPointTypeCounts? mapPointTypeCountsOverride = null)
    {
        _rng = mapRng;
        _mapLength = Math.Max(RailwayStartRow + 10, actModel.GetNumberOfRooms(isMultiplayer) + 1);
        _topRow = _mapLength - 1;
        _midTreasureRow = _mapLength - 7;
        _lateTreasureRow = _topRow - 1;
        ShouldReplaceTreasureWithElites = shouldReplaceTreasureWithElites;
        Grid = new MapPoint?[MapWidth, _mapLength];

        // Carve ALL 3 crisscrossing railway tracks FIRST before consuming RNG for MapPointTypeCounts
        // so modifiers like BigGameHunter (supplying mapPointTypeCountsOverride) and Save/Load replay
        // reproduce the exact same multi-branch railway topology bit-for-bit.
        _railOnLeft = _rng.NextBool();
        _entryEdgeSide = _railOnLeft ? -1 : 1;
        int railBossCol = _railOnLeft ? LeftBossCol : RightBossCol;
        int corridorBossCol = _railOnLeft ? RightBossCol : LeftBossCol;

        BossMapPoint = new MapPoint(corridorBossCol, _mapLength);
        SecondBossMapPoint = new MapPoint(railBossCol, _mapLength);
        StartingMapPoint = new MapPoint(MapWidth / 2, 0);

        _uTop = _rng.NextInt(1, 3); // 1 or 2 columns inward from the rail boss side
        _railTopCol = ToCol(_uTop);

        BuildRailwayNetwork();

        _pointTypeCounts = mapPointTypeCountsOverride ?? actModel.GetMapPointTypes(_rng);

        GenerateCorridorNetwork();
        EnsureRailwayInterchanges();
        WireTopRowAndStarts();
        AssignPointTypes();
        EnsureRailwayStationVariety();
        PruneAndStraightenCorridorSafely();
        VerifyAndRepairInvariants();

        RailwayPlan = new JourneyRailwayPlan(
            _railBranches,
            _railEdges,
            SecondBossMapPoint.coord,
            BossMapPoint.coord,
            _entryEdgeSide,
            RailwayStartRow);
    }

    public static ThingsJourneyActMap CreateFor(IRunState runState, bool replaceTreasureWithElites)
        => CreateFor(runState, replaceTreasureWithElites, mapPointTypeCountsOverride: null);

    public static ThingsJourneyActMap CreateFor(
        IRunState runState,
        bool replaceTreasureWithElites,
        MapPointTypeCounts? mapPointTypeCountsOverride)
    {
        return new ThingsJourneyActMap(
            new Rng(runState.Rng.Seed, $"act_{runState.CurrentActIndex + 1}_map"),
            runState.Act,
            runState.Players.Count > 1,
            replaceTreasureWithElites,
            mapPointTypeCountsOverride);
    }

    // Rail-relative column coordinate u in [0 .. MapWidth - 1]:
    // u = 0 is the Mainline border (_railOnLeft ? col 0 : col 8);
    // u = 8 is the opposite border (_railOnLeft ? col 8 : col 0).
    private int ToCol(int u) => _railOnLeft ? u : (MapWidth - 1 - u);

    private int ToU(int col) => _railOnLeft ? col : (MapWidth - 1 - col);

    private int GetAllowedMinU(int row)
    {
        int rowsRemaining = _topRow - row;
        return Math.Max(0, _uTop - rowsRemaining);
    }

    private bool IsHorizontalRowAllowed(int row) =>
        row >= RailwayStartRow + 1 &&
        row <= _topRow - 2 &&
        row != _midTreasureRow &&
        row != _lateTreasureRow &&
        row != _topRow - 7;

    private MapPoint GetOrCreatePoint(int col, int row)
    {
        MapPoint? existing = Grid[col, row];
        if (existing != null)
            return existing;

        MapPoint created = new MapPoint(col, row);
        Grid[col, row] = created;
        return created;
    }

    private MapPoint RegisterRailStation(int u, int row)
    {
        MapPoint pt = GetOrCreatePoint(ToCol(u), row);
        if (_railCoordSet.Add(pt.coord))
            _allRailStations.Add(pt);
        _protectedCoords.Add(pt.coord);
        return pt;
    }

    private void RegisterRailEdge(MapPoint from, MapPoint to)
    {
        from.AddChildPoint(to);
        _railEdges.Add((from.coord, to.coord));
        _protectedEdges.Add((from.coord, to.coord));
        if (from.coord.row == to.coord.row)
        {
            int dirU = Math.Sign(ToU(to.coord.col) - ToU(from.coord.col));
            if (dirU != 0)
            {
                _rowHorizontalDirU[from.coord.row] = dirU;
                _rowHorizontalHops[from.coord.row] =
                    _rowHorizontalHops.TryGetValue(from.coord.row, out int count) ? count + 1 : 1;
            }
        }
    }

    private void BuildRailwayNetwork()
    {
        // Track 1: Wide S-Curve Sweeping Mainline (u = 0 at Row 3 -> farU in {5,6,7} -> uTop at TopRow -> Rail Boss)
        _farU = _rng.NextInt(5, 8);
        int minApex = RailwayStartRow + 4;
        int maxApex = Math.Max(minApex, _topRow - 5);
        _apexRow = Math.Clamp(_midTreasureRow + _rng.NextInt(0, 2), minApex, maxApex);

        // Ensure farU is reachable on outbound leg using at most 2 horizontal hops on one row.
        if (_farU - 2 > _apexRow - RailwayStartRow)
        {
            _apexRow = Math.Min(maxApex, _apexRow + 1);
            if (_farU - 2 > _apexRow - RailwayStartRow)
                _farU = (_apexRow - RailwayStartRow) + 2;
        }

        List<int> lowerAllowed = [];
        for (int r = RailwayStartRow + 1; r < _apexRow; r++)
        {
            if (IsHorizontalRowAllowed(r))
                lowerAllowed.Add(r);
        }

        // Reserve one distinct lower horizontal row for Track 2's opposite-margin entry, and one for Track 1 outbound.
        List<int> t2RowCandidates = lowerAllowed
            .Where(r => _apexRow - r >= 2 && _apexRow - r <= 4)
            .ToList();
        if (t2RowCandidates.Count == 0)
            t2RowCandidates = lowerAllowed.ToList();
        int t2EntryRow = t2RowCandidates[_rng.NextInt(0, t2RowCandidates.Count)];

        List<int> outRowCandidates = lowerAllowed.Where(r => r != t2EntryRow).ToList();
        int outHRow = outRowCandidates.Count > 0
            ? outRowCandidates[_rng.NextInt(0, outRowCandidates.Count)]
            : lowerAllowed[0];

        BuildTrack1Mainline(outHRow);
        BuildTrack2CrossExpress(t2EntryRow);
        BuildTrack3UpperSwitchLoop();
    }

    private void BuildTrack1Mainline(int outHRow)
    {
        // Outbound leg: (u = 0, Row 3) -> (u = _farU, _apexRow)
        int outVerticalRows = _apexRow - RailwayStartRow;
        int minOutH = Math.Max(1, _farU - outVerticalRows);
        int maxOutH = Math.Min(2, _farU);
        int outHSteps = minOutH >= maxOutH
            ? minOutH
            : (_rng.NextFloat() < 0.65f ? maxOutH : minOutH);

        int remDiagOut = Math.Clamp(_farU - outHSteps, 0, outVerticalRows);
        int[] outStepU = BuildHorizontalFriendlySteps(
            outVerticalRows,
            remDiagOut,
            stepSign: 1,
            preferredStraightIndex: Math.Clamp(outHRow - RailwayStartRow, 0, outVerticalRows - 1));

        // Return leg: (u = _farU, _apexRow) -> (u = _uTop, _topRow)
        int retVerticalRows = _topRow - _apexRow;
        int deltaBack = _farU - _uTop;

        List<int> upperAllowed = [];
        for (int r = _apexRow + 1; r <= _topRow - 2; r++)
        {
            if (IsHorizontalRowAllowed(r))
                upperAllowed.Add(r);
        }

        int retHRow = upperAllowed[_rng.NextInt(0, upperAllowed.Count)];
        int minRetH = Math.Max(1, deltaBack - retVerticalRows);
        int maxRetH = Math.Min(2, Math.Max(1, deltaBack - 1));

        // Balance horizontal stretch lengths across outbound & return so Track 1 stays sleek and architectural.
        int retHSteps;
        if (minRetH >= maxRetH)
        {
            retHSteps = minRetH;
        }
        else if (outHSteps >= 2)
        {
            retHSteps = _rng.NextFloat() < 0.35f ? maxRetH : minRetH;
        }
        else
        {
            retHSteps = _rng.NextFloat() < 0.70f ? maxRetH : minRetH;
        }

        // Occasionally add a 3rd crisp 1-hop horizontal stretch on a second upper row when plenty of upper rows exist.
        int? secondRetHRow = null;
        if (upperAllowed.Count >= 4 && retHSteps == 1 && deltaBack >= 4 && _rng.NextFloat() < 0.35f)
        {
            List<int> altUpper = upperAllowed.Where(r => Math.Abs(r - retHRow) >= 2).ToList();
            if (altUpper.Count > 0)
                secondRetHRow = altUpper[_rng.NextInt(0, altUpper.Count)];
        }

        int totalRetH = retHSteps + (secondRetHRow.HasValue ? 1 : 0);
        int remDiagRet = Math.Clamp(deltaBack - totalRetH, 0, retVerticalRows);
        int[] retStepU = BuildHorizontalFriendlySteps(
            retVerticalRows,
            remDiagRet,
            stepSign: -1,
            preferredStraightIndex: Math.Clamp(retHRow - _apexRow, 0, retVerticalRows - 1));

        // Walk Track 1 stations from Row 3 to _topRow
        int u = 0;
        MapPoint current = RegisterRailStation(u, RailwayStartRow);
        _mainlineStations.Add(current);

        // Outbound climb
        for (int row = RailwayStartRow; row < _apexRow; row++)
        {
            if (row == outHRow)
            {
                for (int h = 0; h < outHSteps; h++)
                {
                    u = Math.Clamp(u + 1, 0, MapWidth - 1);
                    MapPoint hNext = RegisterRailStation(u, row);
                    RegisterRailEdge(current, hNext);
                    _mainlineStations.Add(hNext);
                    current = hNext;
                }
            }

            u = Math.Clamp(u + outStepU[row - RailwayStartRow], 0, MapWidth - 1);
            MapPoint next = RegisterRailStation(u, row + 1);
            RegisterRailEdge(current, next);
            _mainlineStations.Add(next);
            current = next;
        }

        // Return climb
        for (int row = _apexRow; row < _topRow; row++)
        {
            int hopsHere = row == retHRow ? retHSteps : (secondRetHRow == row ? 1 : 0);
            for (int h = 0; h < hopsHere; h++)
            {
                if (u <= _uTop)
                    break;
                u--;
                MapPoint hNext = RegisterRailStation(u, row);
                RegisterRailEdge(current, hNext);
                _mainlineStations.Add(hNext);
                current = hNext;
            }

            int nextU = Math.Clamp(u + retStepU[row - _apexRow], GetAllowedMinU(row + 1), MapWidth - 1);
            // Guarantee final step lands exactly on _uTop.
            if (row + 1 == _topRow)
                nextU = _uTop;

            MapPoint next = RegisterRailStation(nextU, row + 1);
            RegisterRailEdge(current, next);
            _mainlineStations.Add(next);
            current = next;
            u = nextU;
        }

        // Record terminal station -> Rail Boss edge (wired in WireTopRowAndStarts).
        _railEdges.Add((_mainlineStations[^1].coord, SecondBossMapPoint!.coord));
        _protectedEdges.Add((_mainlineStations[^1].coord, SecondBossMapPoint.coord));

        _railBranches.Add(new JourneyRailBranch(
            _mainlineStations.Select(p => p.coord).ToArray(),
            _entryEdgeSide,
            connectsToRailBoss: true));
    }

    private int[] BuildHorizontalFriendlySteps(int length, int moveCount, int stepSign, int preferredStraightIndex)
    {
        if (length <= 0)
            return [];

        int clampedMoves = Math.Clamp(moveCount, 0, length);
        int straightCount = length - clampedMoves;

        // Place a crisp straight vertical climb right beside the horizontal stretch whenever available
        // so horizontal-to-vertical corners form unmistakable 90-degree railroad bends.
        bool reserveStraight = straightCount > 0 && preferredStraightIndex >= 0 && preferredStraightIndex < length;
        List<int> pool = new(length);
        for (int i = 0; i < clampedMoves; i++)
            pool.Add(stepSign);
        for (int i = 0; i < straightCount - (reserveStraight ? 1 : 0); i++)
            pool.Add(0);
        pool.UnstableShuffle(_rng);

        int[] result = new int[length];
        int cursor = 0;
        for (int i = 0; i < length; i++)
        {
            if (reserveStraight && i == preferredStraightIndex)
                result[i] = 0;
            else
                result[i] = pool[cursor++];
        }

        return result;
    }

    private void BuildTrack2CrossExpress(int t2EntryRow)
    {
        int t2EntrySide = -_entryEdgeSide;
        int startU = MapWidth - 1; // Opposite parchment border (u = 8)

        int t1MaxOnEntryRow = _mainlineStations
            .Where(p => p.coord.row == t2EntryRow)
            .Select(p => ToU(p.coord.col))
            .DefaultIfEmpty(0)
            .Max();

        int dU = startU - _farU; // 1, 2, or 3
        int safeMaxH = Math.Min(2, Math.Max(1, startU - (t1MaxOnEntryRow + 1)));
        int t2HSteps = (dU >= 3 || (dU == 2 && _rng.NextBool()))
            ? Math.Min(2, safeMaxH)
            : 1;
        t2HSteps = Math.Clamp(t2HSteps, 1, Math.Max(1, Math.Min(dU, safeMaxH)));

        List<MapPoint> branchPoints = [];
        int curU = startU;
        MapPoint current = RegisterRailStation(curU, t2EntryRow);
        branchPoints.Add(current);
        _track2EntryStation = current;

        // Crisp opposite-margin horizontal express run inward (-u)
        if (!_rowHorizontalDirU.ContainsKey(t2EntryRow) && IsHorizontalRowAllowed(t2EntryRow))
        {
            for (int h = 0; h < t2HSteps; h++)
            {
                int nextU = curU - 1;
                if (nextU <= t1MaxOnEntryRow)
                    break;
                MapPoint hNext = RegisterRailStation(nextU, t2EntryRow);
                RegisterRailEdge(current, hNext);
                branchPoints.Add(hNext);
                current = hNext;
                curU = nextU;
            }
        }

        // Climb cleanly into the Mainline apex (or an earlier Mainline station if they meet)
        int curRow = t2EntryRow;
        while (curRow < _apexRow)
        {
            int remRows = _apexRow - curRow;
            int needLeft = curU - _farU;

            int stepU;
            if (needLeft >= remRows)
                stepU = -1;
            else if (needLeft <= 0)
                stepU = 0;
            else if (curRow == t2EntryRow)
                stepU = 0; // Crisp 90-degree climb leaving the horizontal entry stretch
            else
                stepU = _rng.NextBool() ? -1 : 0;

            int nextU = Math.Clamp(curU + stepU, _farU, MapWidth - 1);

            // Prevent mid-air rail-vs-rail X-crossings with Track 1: stepping straight up merges directly at the station.
            if (CrossesExistingRailForwardEdge(curU, curRow, nextU))
            {
                nextU = curU;
            }

            MapCoord nextCoord = new(ToCol(nextU), curRow + 1);
            bool hitsMainline = _railCoordSet.Contains(nextCoord);
            MapPoint next = RegisterRailStation(nextU, curRow + 1);
            RegisterRailEdge(current, next);
            branchPoints.Add(next);
            current = next;
            curU = nextU;
            curRow++;

            if (hitsMainline)
                break;
        }

        _railBranches.Add(new JourneyRailBranch(
            branchPoints.Select(p => p.coord).ToArray(),
            t2EntrySide,
            connectsToRailBoss: false));
    }

    private readonly struct SwitchLoopCandidate(List<(int U, int Row)> nodes, int score)
    {
        public List<(int U, int Row)> Nodes { get; } = nodes;
        public int Score { get; } = score;
    }

    private void BuildTrack3UpperSwitchLoop()
    {
        Dictionary<int, int> track1MinU = [];
        Dictionary<int, int> track1MaxU = [];
        foreach (MapPoint st in _mainlineStations)
        {
            int r = st.coord.row;
            int u = ToU(st.coord.col);
            track1MinU[r] = track1MinU.TryGetValue(r, out int lo) ? Math.Min(lo, u) : u;
            track1MaxU[r] = track1MaxU.TryGetValue(r, out int hi) ? Math.Max(hi, u) : u;
        }

        // Alternate between Inner Chord Bypass (Mode B) and Outer Upper Arch (Mode A) across seeds.
        bool[] sideOrder = _rng.NextBool() ? [true, false] : [false, true];

        // Pass 1: require a dedicated unused horizontal row for Track 3; Pass 2: allow wide sweep fallback.
        for (int pass = 0; pass < 2; pass++)
        {
            bool requireDedicatedHoriz = pass == 0;
            foreach (bool innerSide in sideOrder)
            {
                List<SwitchLoopCandidate> candidates = FindSwitchLoopCandidates(
                    innerSide,
                    requireDedicatedHoriz,
                    track1MinU,
                    track1MaxU);
                if (candidates.Count == 0)
                    continue;

                int bestScore = candidates.Max(c => c.Score);
                List<SwitchLoopCandidate> topPool = candidates
                    .Where(c => c.Score >= bestScore - 15)
                    .ToList();
                SwitchLoopCandidate chosen = topPool[_rng.NextInt(0, topPool.Count)];

                CommitSwitchLoop(chosen.Nodes);
                return;
            }
        }
    }

    private List<SwitchLoopCandidate> FindSwitchLoopCandidates(
        bool innerSide,
        bool requireDedicatedHoriz,
        Dictionary<int, int> track1MinU,
        Dictionary<int, int> track1MaxU)
    {
        List<SwitchLoopCandidate> results = [];

        int minForkRow = innerSide ? RailwayStartRow + 2 : _apexRow;
        int maxForkRow = innerSide ? _apexRow : _topRow - 4;

        for (int forkRow = minForkRow; forkRow <= maxForkRow; forkRow++)
        {
            if (!track1MinU.ContainsKey(forkRow))
                continue;

            int forkU = innerSide ? track1MinU[forkRow] : track1MaxU[forkRow];
            int minRejoinRow = Math.Max(forkRow + 3, _apexRow + 1);
            int maxRejoinRow = Math.Min(forkRow + 5, _topRow - 1);

            for (int rejoinRow = minRejoinRow; rejoinRow <= maxRejoinRow; rejoinRow++)
            {
                if (!track1MinU.ContainsKey(rejoinRow))
                    continue;

                int rejoinU = innerSide ? track1MinU[rejoinRow] : track1MaxU[rejoinRow];
                List<(int U, int Row)> path = [(forkU, forkRow)];

                SearchLoopDfs(
                    curU: forkU,
                    curRow: forkRow,
                    rejoinU: rejoinU,
                    rejoinRow: rejoinRow,
                    innerSide: innerSide,
                    requireDedicatedHoriz: requireDedicatedHoriz,
                    usedHorizOnRow: false,
                    totalHorizHops: 0,
                    maxSep: 0,
                    path: path,
                    track1MinU: track1MinU,
                    track1MaxU: track1MaxU,
                    results: results);
            }
        }

        return results;
    }

    private void SearchLoopDfs(
        int curU,
        int curRow,
        int rejoinU,
        int rejoinRow,
        bool innerSide,
        bool requireDedicatedHoriz,
        bool usedHorizOnRow,
        int totalHorizHops,
        int maxSep,
        List<(int U, int Row)> path,
        Dictionary<int, int> track1MinU,
        Dictionary<int, int> track1MaxU,
        List<SwitchLoopCandidate> results)
    {
        if (results.Count >= 160)
            return;

        int remRows = rejoinRow - curRow;
        int maxHorizBudget = totalHorizHops == 0 ? 1 : 0;
        if (Math.Abs(curU - rejoinU) > remRows + maxHorizBudget)
            return;

        // Option 1: Take 1 crisp horizontal hop on an intermediate allowed row.
        if (curRow > path[0].Row &&
            curRow < rejoinRow &&
            !usedHorizOnRow &&
            totalHorizHops == 0 &&
            IsHorizontalRowAllowed(curRow) &&
            !_rowHorizontalDirU.ContainsKey(curRow))
        {
            for (int dirU = -1; dirU <= 1; dirU += 2)
            {
                int nextU = curU + dirU;
                if (!IsLegalSwitchIntermediateU(nextU, curRow, innerSide, track1MinU, track1MaxU))
                    continue;

                int sep = innerSide ? track1MinU[curRow] - nextU : nextU - track1MaxU[curRow];
                path.Add((nextU, curRow));
                SearchLoopDfs(
                    nextU,
                    curRow,
                    rejoinU,
                    rejoinRow,
                    innerSide,
                    requireDedicatedHoriz,
                    usedHorizOnRow: true,
                    totalHorizHops: 1,
                    maxSep: Math.Max(maxSep, sep),
                    path,
                    track1MinU,
                    track1MaxU,
                    results);
                path.RemoveAt(path.Count - 1);
            }
        }

        // Option 2: Climb 1 row upward (du in {-1, 0, +1}).
        int nextRow = curRow + 1;
        for (int du = -1; du <= 1; du++)
        {
            int nextU = curU + du;
            if (nextU < 0 || nextU >= MapWidth)
                continue;

            if (nextRow == rejoinRow)
            {
                if (nextU != rejoinU)
                    continue;
                if (CrossesExistingRailForwardEdge(curU, curRow, nextU))
                    continue;
                if (requireDedicatedHoriz && totalHorizHops == 0)
                    continue;

                int newStationCount = path.Count - 1; // excludes fork; rejoin not yet added
                if (newStationCount < 2 || newStationCount > 5)
                    continue;

                List<(int U, int Row)> completed = new(path.Count + 1);
                completed.AddRange(path);
                completed.Add((rejoinU, rejoinRow));

                int score = 0;
                if (totalHorizHops > 0)
                    score += 100;
                score += Math.Min(3, maxSep) * 18;
                score += newStationCount is 3 or 4 ? 30 : (newStationCount == 2 ? 12 : 8);
                if (rejoinRow >= _topRow - 3)
                    score += 16;

                results.Add(new SwitchLoopCandidate(completed, score));
                continue;
            }

            if (!IsLegalSwitchIntermediateU(nextU, nextRow, innerSide, track1MinU, track1MaxU))
                continue;
            if (CrossesExistingRailForwardEdge(curU, curRow, nextU))
                continue;

            int sep = innerSide ? track1MinU[nextRow] - nextU : nextU - track1MaxU[nextRow];
            path.Add((nextU, nextRow));
            SearchLoopDfs(
                nextU,
                nextRow,
                rejoinU,
                rejoinRow,
                innerSide,
                requireDedicatedHoriz,
                usedHorizOnRow: false,
                totalHorizHops: totalHorizHops,
                maxSep: Math.Max(maxSep, sep),
                path,
                track1MinU,
                track1MaxU,
                results);
            path.RemoveAt(path.Count - 1);
        }
    }

    private bool IsLegalSwitchIntermediateU(
        int u,
        int row,
        bool innerSide,
        Dictionary<int, int> track1MinU,
        Dictionary<int, int> track1MaxU)
    {
        if (u < GetAllowedMinU(row) || u >= MapWidth)
            return false;
        if (!track1MinU.ContainsKey(row))
            return false;
        if (innerSide ? u >= track1MinU[row] : u <= track1MaxU[row])
            return false;

        MapCoord coord = new(ToCol(u), row);
        return !_railCoordSet.Contains(coord);
    }

    private void CommitSwitchLoop(List<(int U, int Row)> nodes)
    {
        List<MapPoint> points = new(nodes.Count);
        MapPoint? prev = null;
        foreach ((int u, int row) in nodes)
        {
            MapPoint pt = RegisterRailStation(u, row);
            if (prev != null)
                RegisterRailEdge(prev, pt);
            points.Add(pt);
            prev = pt;
        }

        _railBranches.Add(new JourneyRailBranch(
            points.Select(p => p.coord).ToArray(),
            entryEdgeSide: 0,
            connectsToRailBoss: false));
    }

    private bool CrossesExistingRailForwardEdge(int fromU, int row, int toU)
    {
        int fromCol = ToCol(fromU);
        int toCol = ToCol(toU);
        int dx = toCol - fromCol;
        if (dx == 0)
            return false;

        MapPoint? neighbor = Grid[toCol, row];
        if (neighbor == null)
            return false;

        foreach (MapPoint child in neighbor.Children)
        {
            if (child.coord.row == row + 1 &&
                child.coord.col - neighbor.coord.col == -dx &&
                _railEdges.Contains((neighbor.coord, child.coord)))
            {
                return true;
            }
        }

        return false;
    }

    private (int MinCol, int MaxCol) GetAllowedColumnBounds(int row)
    {
        int rowsRemaining = _topRow - row;
        if (_railOnLeft)
        {
            int minCol = Math.Max(0, _railTopCol - rowsRemaining);
            return (minCol, MapWidth - 1);
        }

        int maxCol = Math.Min(MapWidth - 1, _railTopCol + rowsRemaining);
        return (0, maxCol);
    }

    private bool IsOnCorridorSideOfTop(int col)
        => _railOnLeft ? col > _railTopCol : col < _railTopCol;

    private void GenerateCorridorNetwork()
    {
        // Path 0A: Guaranteed Row 1 -> Row 2 -> Row 3 Mainline Entry Station boarding path.
        MapPoint startStation = _mainlineStations[0];
        int r2Col = _railOnLeft ? _rng.NextInt(0, 2) : _rng.NextInt(MapWidth - 2, MapWidth);
        int r1Col = _railOnLeft ? _rng.NextInt(0, 2) : _rng.NextInt(MapWidth - 2, MapWidth);
        MapPoint boardR1 = GetOrCreatePoint(r1Col, 1);
        MapPoint boardR2 = GetOrCreatePoint(r2Col, 2);
        boardR1.AddChildPoint(boardR2);
        boardR2.AddChildPoint(startStation);
        startMapPoints.Add(boardR1);
        _protectedCoords.Add(boardR1.coord);
        _protectedCoords.Add(boardR2.coord);
        _protectedEdges.Add((boardR1.coord, boardR2.coord));
        _protectedEdges.Add((boardR2.coord, startStation.coord));

        // Path 0B: Guaranteed Row 1 -> ... -> Opposite-Margin Track 2 Entry Station boarding path.
        if (_track2EntryStation != null)
        {
            BuildTrack2BoardingPath(_track2EntryStation);
        }

        // Paths 1 & 2: Two dedicated Corridor-side paths (central-corridor & outer-corridor)
        // to ensure a broad Corridor network reaching at least two distinct Corridor RestSites on top row.
        int corrInnerCol = _rng.NextInt(3, 6);
        int corrOuterCol = _railOnLeft ? _rng.NextInt(6, MapWidth) : _rng.NextInt(0, 3);
        foreach (int cCol in new[] { corrInnerCol, corrOuterCol })
        {
            MapPoint start = GetOrCreatePoint(cCol, 1);
            startMapPoints.Add(start);
            GeneratePath(start, preferCorridorSideAtTop: true, targetStation: null, avoidRailStations: true);
        }

        // Paths 3 & 4: Two guided Corridor <-> Railway interchange paths (one early-mid, one mid-late).
        int earlyTargetRow = Math.Clamp(RailwayStartRow + 2 + _rng.NextInt(0, 2), RailwayStartRow + 1, _topRow - 4);
        int lateTargetRow = Math.Clamp(_topRow - 4 - _rng.NextInt(0, 2), earlyTargetRow + 2, _topRow - 2);
        GenerateInterchangePath(earlyTargetRow);
        GenerateInterchangePath(lateTargetRow);

        // Paths 5..8: Four stratified planar Corridor paths across Left / Center / Right thirds
        // so all 9 columns stay lush and balanced.
        int[] stratifiedCols =
        [
            _rng.NextInt(0, 3),
            _rng.NextInt(3, 5),
            _rng.NextInt(4, 6),
            _rng.NextInt(6, MapWidth),
        ];
        for (int i = 0; i < FreePathCount; i++)
        {
            int col = i < stratifiedCols.Length ? stratifiedCols[i] : _rng.NextInt(0, MapWidth);
            if (startMapPoints.Count < 3)
            {
                int attempts = 0;
                while (Grid[col, 1] != null && startMapPoints.Contains(Grid[col, 1]!) && attempts++ < 16)
                {
                    col = _rng.NextInt(0, MapWidth);
                }
            }

            MapPoint start = GetOrCreatePoint(col, 1);
            startMapPoints.Add(start);
            GeneratePath(start, preferCorridorSideAtTop: i >= 2, targetStation: null, avoidRailStations: true);
        }

        EnsureMinimumCorridorTopNodes();
        EnsureCorridorNodeBudget();
    }

    private void BuildTrack2BoardingPath(MapPoint t2Entry)
    {
        int entryRow = t2Entry.coord.row;
        int u = _rng.NextInt(MapWidth - 2, MapWidth); // 7 or 8 on opposite margin
        MapPoint prev = GetOrCreatePoint(ToCol(u), 1);
        startMapPoints.Add(prev);
        _protectedCoords.Add(prev.coord);

        for (int r = 2; r < entryRow; r++)
        {
            int nextU = r == entryRow - 1 ? _rng.NextInt(MapWidth - 2, MapWidth) : u;
            int nextCol = ToCol(nextU);
            if (HasNonRailCrossover(prev, nextCol))
                nextCol = prev.coord.col;

            MapPoint next = GetOrCreatePoint(nextCol, r);
            prev.AddChildPoint(next);
            _protectedCoords.Add(next.coord);
            _protectedEdges.Add((prev.coord, next.coord));
            prev = next;
            u = ToU(nextCol);
        }

        prev.AddChildPoint(t2Entry);
        _protectedEdges.Add((prev.coord, t2Entry.coord));
    }

    private void EnsureCorridorNodeBudget()
    {
        int targetCorridorNodes = (int)Math.Ceiling(_railCoordSet.Count * 1.40);
        for (int extra = 0; extra < 4; extra++)
        {
            int corridorCount = GetAllMapPoints().Count(p => !_railCoordSet.Contains(p.coord));
            if (corridorCount >= targetCorridorNodes)
                break;

            // Pick the column with the lowest existing occupancy across the grid so new Corridor nodes spread evenly.
            int bestCol = Enumerable.Range(0, MapWidth)
                .OrderBy(c =>
                {
                    int occupied = 0;
                    for (int r = 1; r <= _topRow; r++)
                    {
                        if (Grid[c, r] != null)
                            occupied++;
                    }
                    return occupied;
                })
                .ThenBy(_ => _rng.NextInt(0, 1000))
                .First();

            MapPoint start = GetOrCreatePoint(bestCol, 1);
            startMapPoints.Add(start);
            GeneratePath(start, preferCorridorSideAtTop: true, targetStation: null, avoidRailStations: true);
        }
    }

    private void GenerateInterchangePath(int targetRow)
    {
        List<MapPoint> rowStations = _allRailStations.Where(s => s.coord.row == targetRow).ToList();
        if (rowStations.Count == 0)
            return;

        MapPoint station = rowStations[_rng.NextInt(0, rowStations.Count)];
        int offset = _railOnLeft ? _rng.NextInt(1, 4) : -_rng.NextInt(1, 4);
        int startCol = Math.Clamp(station.coord.col + offset, 0, MapWidth - 1);
        MapPoint start = GetOrCreatePoint(startCol, 1);
        startMapPoints.Add(start);
        GeneratePath(start, preferCorridorSideAtTop: true, targetStation: station, avoidRailStations: false);
    }

    private void GeneratePath(
        MapPoint startingPoint,
        bool preferCorridorSideAtTop,
        MapPoint? targetStation,
        bool avoidRailStations)
    {
        MapPoint current = startingPoint;
        while (current.coord.row < _topRow)
        {
            MapCoord nextCoord = GenerateNextCoord(current, preferCorridorSideAtTop, targetStation, avoidRailStations);
            MapPoint next = GetOrCreatePoint(nextCoord.col, nextCoord.row);
            current.AddChildPoint(next);
            current = next;
        }
    }

    private MapCoord GenerateNextCoord(
        MapPoint current,
        bool preferCorridorSideAtTop,
        MapPoint? targetStation,
        bool avoidRailStations)
    {
        int nextRow = current.coord.row + 1;
        (int minCol, int maxCol) = GetAllowedColumnBounds(nextRow);

        if (preferCorridorSideAtTop && nextRow >= _topRow - 2)
        {
            int rowsLeft = _topRow - nextRow;
            if (_railOnLeft)
            {
                int corridorMin = Math.Max(minCol, (_railTopCol + 1) - rowsLeft);
                if (current.coord.col + 1 >= corridorMin)
                    minCol = Math.Min(corridorMin, maxCol);
            }
            else
            {
                int corridorMax = Math.Min(maxCol, (_railTopCol - 1) + rowsLeft);
                if (current.coord.col - 1 <= corridorMax)
                    maxCol = Math.Max(corridorMax, minCol);
            }
        }

        List<int> candidates = [];
        for (int delta = -1; delta <= 1; delta++)
        {
            int candidateCol = current.coord.col + delta;
            if (candidateCol >= minCol && candidateCol <= maxCol)
                candidates.Add(candidateCol);
        }

        candidates.UnstableShuffle(_rng);

        if (targetStation != null && nextRow <= targetStation.coord.row)
        {
            candidates.Sort((a, b) =>
                Math.Abs(a - targetStation.coord.col).CompareTo(Math.Abs(b - targetStation.coord.col)));
        }
        else if (nextRow == _topRow && preferCorridorSideAtTop)
        {
            candidates.Sort((a, b) =>
            {
                int aEmpty = (Grid[a, nextRow] == null && IsOnCorridorSideOfTop(a)) ? 0 : 1;
                int bEmpty = (Grid[b, nextRow] == null && IsOnCorridorSideOfTop(b)) ? 0 : 1;
                return aEmpty.CompareTo(bEmpty);
            });
        }
        else if (avoidRailStations)
        {
            candidates.Sort((a, b) =>
            {
                int aRail = _railCoordSet.Contains(new MapCoord(a, nextRow)) ? 1 : 0;
                int bRail = _railCoordSet.Contains(new MapCoord(b, nextRow)) ? 1 : 0;
                if (aRail != bRail)
                    return aRail.CompareTo(bRail);
                int aOcc = Grid[a, nextRow] != null ? 1 : 0;
                int bOcc = Grid[b, nextRow] != null ? 1 : 0;
                return aOcc.CompareTo(bOcc);
            });
        }

        foreach (int candidateCol in candidates)
        {
            MapCoord cand = new(candidateCol, nextRow);
            if (_railEdges.Contains((current.coord, cand)) || !HasNonRailCrossover(current, candidateCol))
                return cand;
        }

        // Fallback across full legal bounds (straight-up or inward-clamped step is guaranteed Corridor-cross-free).
        (int fullMin, int fullMax) = GetAllowedColumnBounds(nextRow);
        for (int delta = 0; delta <= 1; delta++)
        {
            int[] fallbackCols = delta == 0
                ? [current.coord.col]
                : [current.coord.col + 1, current.coord.col - 1];
            foreach (int fallbackCol in fallbackCols)
            {
                if (fallbackCol >= fullMin && fallbackCol <= fullMax)
                {
                    MapCoord cand = new(fallbackCol, nextRow);
                    if (_railEdges.Contains((current.coord, cand)) || !HasNonRailCrossover(current, fallbackCol))
                        return cand;
                }
            }
        }

        throw new InvalidOperationException(
            $"Unable to find Corridor-planar next map coordinate from {current.coord} to row {nextRow}.");
    }

    /// <summary>
    /// Checks whether adding a non-rail forward edge from <paramref name="current"/> to
    /// <c>(targetCol, current.coord.row + 1)</c> would X-cross any other non-rail forward edge.
    /// Railway edges are permitted to cross Corridor arrows as cartographic level crossings (平交道口).
    /// </summary>
    private bool HasNonRailCrossover(MapPoint current, int targetCol)
    {
        int dx = targetCol - current.coord.col;
        if (dx == 0)
            return false;

        MapPoint? neighbor = Grid[targetCol, current.coord.row];
        if (neighbor == null)
            return false;

        foreach (MapPoint child in neighbor.Children)
        {
            if (child.coord.row == current.coord.row + 1 &&
                child.coord.col - neighbor.coord.col == -dx &&
                !_railEdges.Contains((neighbor.coord, child.coord)))
            {
                return true;
            }
        }

        return false;
    }

    private void EnsureMinimumCorridorTopNodes()
    {
        List<int> existingCorridorTopCols = [];
        for (int c = 0; c < MapWidth; c++)
        {
            if (Grid[c, _topRow] != null && c != _railTopCol)
                existingCorridorTopCols.Add(c);
        }

        if (existingCorridorTopCols.Count >= MinCorridorTopNodes)
            return;

        List<int> availableCols = [];
        for (int c = 0; c < MapWidth; c++)
        {
            if (IsOnCorridorSideOfTop(c) && Grid[c, _topRow] == null)
                availableCols.Add(c);
        }
        availableCols.UnstableShuffle(_rng);

        foreach (int targetCol in availableCols)
        {
            if (existingCorridorTopCols.Count >= MinCorridorTopNodes)
                break;

            // A vertical column path (dx == 0) is strictly inside allowed bounds and cross-free.
            MapPoint prev = GetOrCreatePoint(targetCol, 1);
            startMapPoints.Add(prev);
            for (int r = 2; r <= _topRow; r++)
            {
                MapPoint next = GetOrCreatePoint(targetCol, r);
                prev.AddChildPoint(next);
                prev = next;
            }
            existingCorridorTopCols.Add(targetCol);
        }
    }

    private void EnsureRailwayInterchanges()
    {
        int existingBoarding = 0;
        int existingDisembarking = 0;
        HashSet<int> boardingRows = [];
        HashSet<int> disembarkingRows = [];

        foreach (MapPoint station in _allRailStations)
        {
            int r = station.coord.row;
            if (r >= RailwayStartRow + 1 && r <= _topRow - 2 &&
                station.parents.Any(p => !_railCoordSet.Contains(p.coord)))
            {
                existingBoarding++;
                boardingRows.Add(r);
            }
            if (r >= RailwayStartRow && r <= _topRow - 2 &&
                station.Children.Any(c => !_railCoordSet.Contains(c.coord)))
            {
                existingDisembarking++;
                disembarkingRows.Add(r);
            }
        }

        List<MapPoint> boardCandidates = _allRailStations
            .Where(s => s.coord.row >= RailwayStartRow + 1 && s.coord.row <= _topRow - 2)
            .ToList();
        boardCandidates.UnstableShuffle(_rng);

        for (int pass = 0; pass < 2 && existingBoarding < 4; pass++)
        {
            bool enforceSpacing = pass == 0;
            foreach (MapPoint station in boardCandidates)
            {
                if (existingBoarding >= 4)
                    break;
                int r = station.coord.row;
                if (boardingRows.Contains(r))
                    continue;
                if (enforceSpacing && boardingRows.Any(br => Math.Abs(br - r) < 2))
                    continue;

                if (TryConnectNonRailParent(station))
                {
                    existingBoarding++;
                    boardingRows.Add(r);
                }
            }
        }

        List<MapPoint> exitCandidates = _allRailStations
            .Where(s => s.coord.row >= RailwayStartRow && s.coord.row <= _topRow - 2)
            .ToList();
        exitCandidates.UnstableShuffle(_rng);

        for (int pass = 0; pass < 2 && existingDisembarking < 4; pass++)
        {
            bool enforceSpacing = pass == 0;
            foreach (MapPoint station in exitCandidates)
            {
                if (existingDisembarking >= 4)
                    break;
                int r = station.coord.row;
                if (disembarkingRows.Contains(r))
                    continue;
                if (enforceSpacing && disembarkingRows.Any(dr => Math.Abs(dr - r) < 2))
                    continue;

                if (TryConnectNonRailChild(station))
                {
                    existingDisembarking++;
                    disembarkingRows.Add(r);
                }
            }
        }
    }

    private bool TryConnectNonRailParent(MapPoint station)
    {
        int prevRow = station.coord.row - 1;
        int[] offsets = _railOnLeft ? [1, 0, -1] : [-1, 0, 1];
        foreach (int offset in offsets)
        {
            int col = station.coord.col + offset;
            if (col < 0 || col >= MapWidth)
                continue;
            MapPoint? parent = Grid[col, prevRow];
            if (parent == null || _railCoordSet.Contains(parent.coord))
                continue;
            if (parent.Children.Contains(station))
                return true;
            if (!HasNonRailCrossover(parent, station.coord.col))
            {
                parent.AddChildPoint(station);
                return true;
            }
        }

        return false;
    }

    private bool TryConnectNonRailChild(MapPoint station)
    {
        int nextRow = station.coord.row + 1;
        int[] offsets = _railOnLeft ? [1, 0, -1] : [-1, 0, 1];
        foreach (int offset in offsets)
        {
            int col = station.coord.col + offset;
            if (col < 0 || col >= MapWidth)
                continue;
            MapPoint? child = Grid[col, nextRow];
            if (child == null || _railCoordSet.Contains(child.coord))
                continue;
            if (station.Children.Contains(child))
                return true;
            if (!HasNonRailCrossover(station, child.coord.col))
            {
                station.AddChildPoint(child);
                return true;
            }
        }

        return false;
    }

    private void WireTopRowAndStarts()
    {
        MapPoint railTerminal = _mainlineStations[^1];

        // Strict top-row Boss split:
        // - Railway Terminal RestSite connects ONLY to SecondBossMapPoint (Rail Boss).
        // - Every other top-row RestSite connects ONLY to BossMapPoint (Corridor Boss).
        // - Do NOT connect BossMapPoint -> SecondBossMapPoint.
        for (int c = 0; c < MapWidth; c++)
        {
            MapPoint? topPoint = Grid[c, _topRow];
            if (topPoint == null)
                continue;

            foreach (MapPoint existingChild in topPoint.Children.ToList())
                topPoint.RemoveChildPoint(existingChild);

            if (topPoint.coord == railTerminal.coord)
                topPoint.AddChildPoint(SecondBossMapPoint!);
            else
                topPoint.AddChildPoint(BossMapPoint);
        }

        startMapPoints.Clear();
        foreach (MapPoint existingChild in StartingMapPoint.Children.ToList())
            StartingMapPoint.RemoveChildPoint(existingChild);

        for (int c = 0; c < MapWidth; c++)
        {
            MapPoint? row1Point = Grid[c, 1];
            if (row1Point == null)
                continue;

            startMapPoints.Add(row1Point);
            StartingMapPoint.AddChildPoint(row1Point);
        }
    }

    private void AssignPointTypes()
    {
        ForEachInRow(_topRow, static p =>
        {
            p.PointType = MapPointType.RestSite;
            p.CanBeModified = false;
        });

        MapPointType treasureRowType = ShouldReplaceTreasureWithElites
            ? MapPointType.Elite
            : MapPointType.Treasure;

        if (_midTreasureRow >= 2 && _midTreasureRow < _topRow)
        {
            ForEachInRow(_midTreasureRow, p =>
            {
                p.PointType = treasureRowType;
                p.CanBeModified = false;
            });
        }

        if (_lateTreasureRow >= 2 && _lateTreasureRow < _topRow && _lateTreasureRow != _midTreasureRow)
        {
            ForEachInRow(_lateTreasureRow, p =>
            {
                p.PointType = treasureRowType;
                p.CanBeModified = false;
            });
        }

        ForEachInRow(1, static p =>
        {
            p.PointType = MapPointType.Monster;
            p.CanBeModified = false;
        });

        List<MapPointType> orderedPool = [];
        for (int i = 0; i < _pointTypeCounts.NumOfRests; i++)
            orderedPool.Add(MapPointType.RestSite);
        for (int i = 0; i < _pointTypeCounts.NumOfShops; i++)
            orderedPool.Add(MapPointType.Shop);
        for (int i = 0; i < _pointTypeCounts.NumOfElites; i++)
            orderedPool.Add(MapPointType.Elite);
        for (int i = 0; i < _pointTypeCounts.NumOfUnknowns; i++)
            orderedPool.Add(MapPointType.Unknown);

        Queue<MapPointType> queue = new Queue<MapPointType>(orderedPool);
        for (int pass = 0; pass < 3 && queue.Count > 0; pass++)
        {
            List<MapPoint> unassigned = GetAllMapPoints()
                .Where(p => p.PointType == MapPointType.Unassigned)
                .ToList();
            unassigned.StableShuffle(_rng);
            foreach (MapPoint point in unassigned)
            {
                if (queue.Count == 0)
                    break;
                point.PointType = GetNextValidPointType(queue, point);
            }
        }

        foreach (MapPoint point in GetAllMapPoints().Where(p => p.PointType == MapPointType.Unassigned))
        {
            point.PointType = MapPointType.Monster;
        }

        BossMapPoint.PointType = MapPointType.Boss;
        BossMapPoint.CanBeModified = false;
        SecondBossMapPoint!.PointType = MapPointType.Boss;
        SecondBossMapPoint.CanBeModified = false;
        StartingMapPoint.PointType = MapPointType.Ancient;
        StartingMapPoint.CanBeModified = false;
    }

    private void EnsureRailwayStationVariety()
    {
        List<MapPoint> modifiableStations = _allRailStations
            .Where(p => p.coord.row >= RailwayStartRow && p.coord.row < _topRow && p.CanBeModified)
            .ToList();

        int monsterCount = modifiableStations.Count(p => p.PointType == MapPointType.Monster);
        int preferredMinMonsters = Math.Min(5, modifiableStations.Count);

        // Guarantee at least MinRailwayMonsters (4, ideally 5-8) Monster stations distributed across railway tracks.
        if (monsterCount < preferredMinMonsters)
        {
            List<MapPoint> candidates = modifiableStations
                .Where(p => p.PointType != MapPointType.Monster)
                .OrderBy(p => p.PointType == MapPointType.Unknown ? 0 : 1)
                .ThenBy(p => p.coord.row)
                .ToList();

            foreach (MapPoint station in candidates)
            {
                if (monsterCount >= preferredMinMonsters)
                    break;

                MapPointType displacedType = station.PointType;
                MapPoint? swapTarget = GetAllMapPoints()
                    .Where(p => p.CanBeModified &&
                                !_railCoordSet.Contains(p.coord) &&
                                p.PointType == MapPointType.Monster &&
                                IsValidPointType(displacedType, p))
                    .FirstOrDefault();

                if (swapTarget == null && monsterCount >= MinRailwayMonsters)
                    continue;

                station.PointType = MapPointType.Monster;
                if (swapTarget != null)
                    swapTarget.PointType = displacedType;

                monsterCount++;
            }
        }

        // If too many stations ended up Monster (> 8), perform clean rule-respecting swaps with Corridor
        // Unknown/Shop/Rest/Elite nodes so the multi-branch railway network stays rich and varied.
        if (monsterCount > MaxPreferredRailwayMonsters)
        {
            List<MapPoint> railMonsters = modifiableStations
                .Where(p => p.PointType == MapPointType.Monster)
                .ToList();
            railMonsters.StableShuffle(_rng);

            List<MapPoint> corridorSpecials = GetAllMapPoints()
                .Where(p => p.CanBeModified &&
                            !_railCoordSet.Contains(p.coord) &&
                            p.PointType is MapPointType.Unknown or MapPointType.Shop or MapPointType.RestSite or MapPointType.Elite)
                .ToList();
            corridorSpecials.StableShuffle(_rng);

            foreach (MapPoint station in railMonsters)
            {
                if (monsterCount <= MaxPreferredRailwayMonsters)
                    break;

                MapPoint? swapTarget = corridorSpecials.FirstOrDefault(c =>
                    c.PointType != MapPointType.Monster &&
                    IsValidPointType(c.PointType, station));
                if (swapTarget == null)
                    break;

                station.PointType = swapTarget.PointType;
                swapTarget.PointType = MapPointType.Monster;
                corridorSpecials.Remove(swapTarget);
                monsterCount--;
            }
        }
    }

    private void PruneAndStraightenCorridorSafely()
    {
        int corridorCount = GetAllMapPoints().Count(p => !_railCoordSet.Contains(p.coord));
        int minCorridorCount = (int)Math.Ceiling(_railCoordSet.Count * 1.35);

        // 1. Remove strictly redundant non-rail twin nodes without touching any Railway node,
        //    boarding ramp, or violating the >= 55% Corridor node share budget.
        for (int row = 2; row < _topRow; row++)
        {
            List<MapPoint> rowNodes = GetPointsInRow(row).ToList();
            for (int i = 0; i < rowNodes.Count; i++)
            {
                if (corridorCount <= minCorridorCount)
                    break;

                MapPoint candidate = rowNodes[i];
                if (_protectedCoords.Contains(candidate.coord) || !candidate.CanBeModified)
                    continue;
                if (candidate.parents.Count != 1 || candidate.Children.Count != 1)
                    continue;

                MapPoint parent = candidate.parents.First();
                MapPoint child = candidate.Children.First();
                if (_protectedEdges.Contains((parent.coord, candidate.coord)) ||
                    _protectedEdges.Contains((candidate.coord, child.coord)))
                    continue;
                if (parent.Children.Count <= 1 || child.parents.Count <= 1)
                    continue;

                bool hasSameTypeTwin = parent.Children.Any(sibling =>
                    sibling != candidate &&
                    sibling.PointType == candidate.PointType &&
                    sibling.Children.Contains(child));
                if (!hasSameTypeTwin)
                    continue;

                Grid[candidate.coord.col, candidate.coord.row] = null;
                parent.RemoveChildPoint(candidate);
                candidate.RemoveChildPoint(child);
                corridorCount--;
            }
        }

        // 2. Straighten single-parent, single-child non-rail Corridor nodes when Corridor-planar.
        for (int row = 2; row < _topRow; row++)
        {
            (int minCol, int maxCol) = GetAllowedColumnBounds(row);
            for (int col = 0; col < MapWidth; col++)
            {
                MapPoint? point = Grid[col, row];
                if (point == null || _protectedCoords.Contains(point.coord))
                    continue;
                if (point.parents.Count != 1 || point.Children.Count != 1)
                    continue;

                MapPoint parent = point.parents.First();
                MapPoint child = point.Children.First();
                if (parent.coord.row != row - 1 || child.coord.row != row + 1)
                    continue;

                int targetCol = col;
                if (col < parent.coord.col && col < child.coord.col)
                    targetCol = col + 1;
                else if (col > parent.coord.col && col > child.coord.col)
                    targetCol = col - 1;

                if (targetCol == col || targetCol < minCol || targetCol > maxCol || Grid[targetCol, row] != null)
                    continue;
                if (Math.Abs(targetCol - parent.coord.col) > 1 || Math.Abs(targetCol - child.coord.col) > 1)
                    continue;

                Grid[col, row] = null;
                point.coord.col = targetCol;
                Grid[targetCol, row] = point;

                bool createsCrossing = HasNonRailCrossover(parent, targetCol) ||
                                       HasNonRailCrossover(point, child.coord.col);
                if (createsCrossing)
                {
                    Grid[targetCol, row] = null;
                    point.coord.col = col;
                    Grid[col, row] = point;
                }
            }
        }
    }

    private void VerifyAndRepairInvariants()
    {
        // Ensure every node in rows 1 .. _topRow - 1 has at least one outgoing edge (horizontal or upward).
        for (int row = 1; row < _topRow; row++)
        {
            (int nextMin, int nextMax) = GetAllowedColumnBounds(row + 1);
            for (int col = 0; col < MapWidth; col++)
            {
                MapPoint? point = Grid[col, row];
                if (point == null || point.Children.Count > 0)
                    continue;

                int[] candidateCols = [col, col + 1, col - 1];
                foreach (int nextCol in candidateCols)
                {
                    if (nextCol < nextMin || nextCol > nextMax)
                        continue;
                    if (!HasNonRailCrossover(point, nextCol))
                    {
                        MapPoint child = GetOrCreatePoint(nextCol, row + 1);
                        if (child.PointType == MapPointType.Unassigned)
                        {
                            int childRow = row + 1;
                            if (childRow == _topRow)
                            {
                                child.PointType = MapPointType.RestSite;
                                child.CanBeModified = false;
                            }
                            else if (childRow == _midTreasureRow || childRow == _lateTreasureRow)
                            {
                                child.PointType = ShouldReplaceTreasureWithElites
                                    ? MapPointType.Elite
                                    : MapPointType.Treasure;
                                child.CanBeModified = false;
                            }
                            else
                            {
                                child.PointType = MapPointType.Monster;
                            }
                        }
                        point.AddChildPoint(child);
                        break;
                    }
                }
            }
        }

        // Re-assert strict top-row Boss split and Row 1 start wiring.
        WireTopRowAndStarts();
    }

    private void ForEachInRow(int rowIndex, Action<MapPoint> processor)
    {
        for (int col = 0; col < MapWidth; col++)
        {
            MapPoint? point = Grid[col, rowIndex];
            if (point != null)
                processor(point);
        }
    }

    private MapPointType GetNextValidPointType(Queue<MapPointType> queue, MapPoint mapPoint)
    {
        MapPointType[] items = queue.ToArray();
        for (int i = 0; i < items.Length; i++)
        {
            MapPointType candidate = items[i];
            if (!_pointTypeCounts.ShouldIgnoreMapPointRulesForMapPointType(candidate) &&
                !IsValidPointType(candidate, mapPoint))
            {
                continue;
            }

            queue.Clear();
            for (int j = 0; j < items.Length; j++)
            {
                if (j != i)
                    queue.Enqueue(items[j]);
            }
            return candidate;
        }

        return MapPointType.Unassigned;
    }

    public bool IsValidPointType(MapPointType pointType, MapPoint mapPoint)
    {
        if (mapPoint.coord.row >= _mapLength - 3 && UpperMapPointRestrictions.Contains(pointType))
            return false;

        if (LowestRowByPointType.TryGetValue(pointType, out int minRow) && mapPoint.coord.row < minRow)
            return false;

        if (ParentChildRestrictions.Contains(pointType))
        {
            if (mapPoint.parents.Any(p => p.PointType == pointType) ||
                mapPoint.Children.Any(c => c.PointType == pointType))
            {
                return false;
            }
        }

        if (SiblingPointTypeRestrictions.Contains(pointType))
        {
            foreach (MapPoint parent in mapPoint.parents)
            {
                foreach (MapPoint sibling in parent.Children)
                {
                    if (!ReferenceEquals(sibling, mapPoint) && sibling.PointType == pointType)
                        return false;
                }
            }
        }

        return true;
    }
}
