using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Things.Map.Journey;

namespace STS2_Things.Map;

public sealed class CrossroadRecord
{
    public int Row { get; set; }
    public int Left { get; set; }
    public int Right { get; set; }
    public int FromColumn { get; set; } = -1;
    public ulong Payer { get; set; }
    public bool IsOpen => FromColumn == Left || FromColumn == Right;
    public MapCoord A => new(Left, Row);
    public MapCoord B => new(Right, Row);
    public MapCoord From => new(FromColumn, Row);
    public MapCoord To => new(FromColumn == Left ? Right : Left, Row);
    public bool Touches(MapCoord coord) => coord == A || coord == B;
    public MapCoord Other(MapCoord coord) => coord == A ? B : A;
}

public sealed class CrossroadActPlan
{
    public int Act { get; set; }
    public ulong Fingerprint { get; set; }
    public List<CrossroadRecord> Roads { get; set; } = [];
    public List<MapCoord> History { get; set; } = [];
}

public static class CrossroadPlan
{
    public const int MaxRoads = 3;

    public static int PriceForAct(int actIndex) => actIndex switch
    {
        <= 0 => 50,
        1 => 75,
        _ => 100,
    };

    private static readonly Comparison<MapPoint> ComparePointCoord = static (a, b) =>
    {
        int rowCmp = a.coord.row.CompareTo(b.coord.row);
        return rowCmp != 0 ? rowCmp : a.coord.col.CompareTo(b.coord.col);
    };

    // Only forward edges participate: opening a side road never changes its ID.
    public static ulong Fingerprint(ActMap map)
    {
        ulong hash = 14695981039346656037UL;
        void Add(int value) { unchecked { hash = (hash ^ (uint)value) * 1099511628211UL; } }
        Add(map.GetColumnCount()); Add(map.GetRowCount());

        var points = new List<MapPoint>(map.GetAllMapPoints());
        points.Sort(ComparePointCoord);
        var forwardChildren = new List<MapPoint>(8);

        for (int i = 0; i < points.Count; i++)
        {
            MapPoint point = points[i];
            Add(point.coord.col); Add(point.coord.row); Add((int)point.PointType);

            forwardChildren.Clear();
            foreach (MapPoint child in point.Children)
            {
                if (child.coord.row > point.coord.row)
                    forwardChildren.Add(child);
            }
            if (forwardChildren.Count > 1)
                forwardChildren.Sort(ComparePointCoord);

            for (int j = 0; j < forwardChildren.Count; j++)
            {
                MapPoint child = forwardChildren[j];
                Add(child.coord.col); Add(child.coord.row);
            }
            Add(-1);
        }
        return hash;
    }

    public static List<CrossroadRecord> Generate(ActMap map, ulong seed, int act) =>
        Generate(map, seed, act, null);

    internal static List<CrossroadRecord> Generate(ActMap map, ulong seed, int act, RunState? run)
    {
        bool recoverEdges = map is SavedActMap;
        JourneyRailwayPlan? railway = recoverEdges ? JourneyRailwayPlan.Resolve(run, map) : null;
        bool isSideBySideDualBoss = map.SecondBossMapPoint != null
            && map.BossMapPoint.coord.row == map.SecondBossMapPoint.coord.row
            && map.BossMapPoint.coord.col != map.SecondBossMapPoint.coord.col;
        if (railway is { IsTopologyFallback: true } || (railway == null && isSideBySideDualBoss))
            recoverEdges = false;
        var candidates = new List<(CrossroadRecord road, int score, ulong tie)>();
        int rows = map.GetRowCount();
        for (int row = 2; row < rows - 2; row++)
        {
            var points = map.GetPointsInRow(row).OrderBy(p => p.coord.col).ToArray();
            for (int i = 0; i + 1 < points.Length; i++)
            {
                MapPoint a = points[i], b = points[i + 1];
                if (!Suitable(a) || !Suitable(b) || a.PointType == b.PointType || b.coord.col - a.coord.col > 3) continue;
                int score = Value(a) + Value(b);
                if (score == 0) continue;
                var road = new CrossroadRecord { Row = row, Left = a.coord.col, Right = b.coord.col };
                // SavedActMap retains an opened side edge. Restore its direction without changing the draw.
                bool fromLeft = a.Children.Contains(b);
                bool fromRight = b.Children.Contains(a);
                if (fromLeft || fromRight)
                {
                    if (!recoverEdges || (fromLeft && fromRight) ||
                        railway?.IsRailEdge(a.coord, b.coord) == true ||
                        railway?.IsRailEdge(b.coord, a.coord) == true) continue;
                    road.FromColumn = fromLeft ? road.Left : road.Right;
                }
                ulong tie = Mix(seed ^ ((ulong)(uint)act << 40) ^ ((ulong)(uint)row << 24) ^ ((ulong)(uint)a.coord.col << 12) ^ (uint)b.coord.col);
                candidates.Add((road, score, tie));
            }
        }
        var selected = new List<CrossroadRecord>();
        // Spread opportunities over the act instead of filling the treasure row.
        for (int band = 0; band < 3; band++)
        {
            var pick = candidates.Where(c => Math.Min(2, (c.road.Row - 2) * 3 / Math.Max(1, rows - 4)) == band &&
                    selected.All(r => Math.Abs(r.Row - c.road.Row) >= 2))
                .OrderByDescending(c => c.score).ThenBy(c => c.tie).FirstOrDefault();
            if (pick.road != null) selected.Add(pick.road);
        }
        foreach (var candidate in candidates.OrderByDescending(c => c.score).ThenBy(c => c.tie))
        {
            if (selected.Count == MaxRoads) break;
            if (selected.All(r => Math.Abs(r.Row - candidate.road.Row) >= 2)) selected.Add(candidate.road);
        }
        return selected.OrderBy(r => r.Row).ThenBy(r => r.Left).ToList();
    }

    public static bool Suitable(MapPoint point) => point.PointType is not (MapPointType.Unassigned or MapPointType.Boss or MapPointType.Ancient) &&
        point.parents.Count > 0 && point.Children.Any(c => c.coord.row > point.coord.row);

    private static int Value(MapPoint point) => point.PointType switch
    {
        MapPointType.RestSite or MapPointType.Shop or MapPointType.Treasure => 5,
        MapPointType.Unknown => 4,
        _ => point.Children.Any(c => c.coord.row == point.coord.row + 1 && c.PointType == MapPointType.Elite) ? 4 : 0,
    };

    private static ulong Mix(ulong value)
    {
        unchecked
        {
            value += 0x9e3779b97f4a7c15UL;
            value = (value ^ (value >> 30)) * 0xbf58476d1ce4e5b9UL;
            value = (value ^ (value >> 27)) * 0x94d049bb133111ebUL;
            return value ^ (value >> 31);
        }
    }
}
