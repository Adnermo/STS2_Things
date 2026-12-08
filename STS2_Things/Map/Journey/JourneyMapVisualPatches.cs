using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using STS2_Things.Acts;
using STS2_Things.Platform;

namespace STS2_Things.Map.Journey;

internal static class JourneyMapAssets
{
    internal const string RestIconPath = "res://images/packed/map/icons/things_journey/map_rest_things_journey.png";
    internal const string RestOutlinePath = "res://images/packed/map/icons/things_journey/map_rest_things_journey_outline.png";
    internal const string UnknownIconPath = "res://images/packed/map/icons/things_journey/map_unknown_things_journey.png";
    internal const string UnknownOutlinePath = "res://images/packed/map/icons/things_journey/map_unknown_things_journey_outline.png";
    internal const string PathDotPath = "res://images/packed/map/icons/things_journey/map_dot_things_journey.png";
    internal const string PathArrowPath = "res://images/packed/map/icons/things_journey/map_arrow_things_journey.png";

    internal static Texture2D? LoadTexture(string path)
    {
        if (!ResourceLoader.Exists(path))
            return null;
        Texture2D? tex = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        if (tex == null || !GodotObject.IsInstanceValid(tex))
            return null;
        if (tex.ResourcePath.Contains("missing_", StringComparison.OrdinalIgnoreCase))
            return null;
        return tex;
    }

    internal static bool IsBlitzMap(IRunState? runState, ActMap? map)
    {
        if (Sts2VersionSeam.IsBlitz(runState))
            return true;
#if STS2_V113_1
        if (map is BlitzActMap)
            return true;
#else
        _ = map;
#endif
        return false;
    }

    internal static bool IsJourneyStandardMap(IRunState? runState, ActMap? map) =>
        runState != null && runState.Act is ThingsJourney && map != null && !IsBlitzMap(runState, map);
}

/// <summary>
/// Polishes the Act 3 (<see cref="ThingsJourney"/>) 9-column map layout, places the dual bosses
/// side-by-side at the top of the astrolabe vellum scroll, swaps Journey custom legend icons,
/// rebuilds Corridor edges with Journey needle-dashes + directional arrowheads (hiding railway
/// and boss-bridge vanilla ticks without breaking <c>TravelToMapCoord</c>), and attaches
/// <see cref="NJourneyRailwayLayer"/>.
/// Runs at <see cref="Priority.High"/> so 9-col node positions settle before
/// <see cref="CrossroadMapDisplayPatch"/> attaches <see cref="NCrossroadLayer"/>.
/// Compatible with both v114.0 and v111.1.
/// </summary>
[HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen.SetMap))]
internal static class JourneyMapSetMapVisualPatch
{
    // Verified layout constants (1920x1080 center-anchored reference frame; containerCenter = (960, 540)):
    //   9 columns spanning 980px => 122.5px pitch (col 0 = -490, col 2 = -245, col 4 = 0, col 6 = +245, col 8 = +490).
    //   Full single-boss vertical span 2325px (row 1 center dy ≈ +602, row H-1 center dy = -1557).
    //   NBossMapPoint (Size 374x306, PivotOffset 187x153): offset_top = -1985 => center dy = -1832.
    //   Side-by-side at col 2 (-245) & col 6 (+245) with Scale = 0.82 => 490px center gap (>180px clear gap).
    private const float TotalGridSpanX = 980f;
    private const float TotalGridSpanY = 2325f;
    private const float Row0CenterOffsetY = 768f;
    private const float NodeJitterX = 9f;
    private const float NodeJitterY = 14f;
    private const float StartingAncientCenterOffsetY = 824f;
    private const float StartingNormalCenterOffsetY = 828f;
    private const float BossOffsetTop = -1985f;
    private const float BossDefaultPivotY = 153f;
    private const float DualBossCenterOffsetY = BossOffsetTop + BossDefaultPivotY; // -1832f
    private const float DualBossScale = 0.82f;

    private const float PathTickStep = 22f;
    private const float NormalEndClearance = 47f;
    private const float BossEndClearance = 128f;
    private const float AncientStartClearance = 76f;
    private const float BossStartClearance = 112f;
    private const float NormalStartClearance = 22f;
    private const float ArrowBackClearance = 17.5f;
    private const int HiddenRailTickCount = 4;

    private static readonly Vector2 DotSize = new(16f, 16f);
    private static readonly Vector2 ArrowSize = new(20f, 20f);
    private static readonly Vector2 TraveledDotScale = new(1.2f, 1.2f);
    private static readonly Vector2 TraveledArrowScale = new(1.18f, 1.18f);

    private static readonly AccessTools.FieldRef<NMapScreen, RunState?> RunStateRef =
        AccessTools.FieldRefAccess<NMapScreen, RunState?>("_runState");
    private static readonly AccessTools.FieldRef<NMapScreen, Control?> PointsRef =
        AccessTools.FieldRefAccess<NMapScreen, Control?>("_points");
    private static readonly AccessTools.FieldRef<NMapScreen, Control?> PathsContainerRef =
        AccessTools.FieldRefAccess<NMapScreen, Control?>("_pathsContainer");
    private static readonly AccessTools.FieldRef<NMapScreen, Dictionary<MapCoord, NMapPoint>> MapPointDictRef =
        AccessTools.FieldRefAccess<NMapScreen, Dictionary<MapCoord, NMapPoint>>("_mapPointDictionary");
    private static readonly AccessTools.FieldRef<NMapScreen, Dictionary<(MapCoord, MapCoord), IReadOnlyList<TextureRect>>> PathsDictRef =
        AccessTools.FieldRefAccess<NMapScreen, Dictionary<(MapCoord, MapCoord), IReadOnlyList<TextureRect>>>("_paths");
    private static readonly AccessTools.FieldRef<NMapScreen, NBossMapPoint?> BossPointRef =
        AccessTools.FieldRefAccess<NMapScreen, NBossMapPoint?>("_bossPointNode");
    private static readonly AccessTools.FieldRef<NMapScreen, NBossMapPoint?> SecondBossPointRef =
        AccessTools.FieldRefAccess<NMapScreen, NBossMapPoint?>("_secondBossPointNode");
    private static readonly AccessTools.FieldRef<NMapScreen, NMapPoint?> StartingPointRef =
        AccessTools.FieldRefAccess<NMapScreen, NMapPoint?>("_startingPointNode");
    private static readonly AccessTools.FieldRef<NMapScreen, Control?> LegendItemsRef =
        AccessTools.FieldRefAccess<NMapScreen, Control?>("_legendItems");

    // V111.1-only scroll spacing fields (null on V114.0, which computes row scroll dynamically).
    private static readonly FieldInfo? DistYField = AccessTools.Field(typeof(NMapScreen), "_distY");
    private static readonly FieldInfo? DistXField = AccessTools.Field(typeof(NMapScreen), "_distX");

    private sealed class LegendIconBackup
    {
        public Texture2D? RestIcon;
        public Texture2D? UnknownIcon;
    }

    private static readonly ConditionalWeakTable<NMapScreen, LegendIconBackup> LegendBackups = new();

    [HarmonyPriority(Priority.High)]
    private static void Postfix(NMapScreen __instance, ActMap map, ulong seed)
    {
        if (!GodotObject.IsInstanceValid(__instance) || __instance.IsQueuedForDeletion())
            return;

        Control? pointsContainer = PointsRef(__instance);
        Control? pathsContainer = PathsContainerRef(__instance);
        if (pointsContainer == null || !GodotObject.IsInstanceValid(pointsContainer) || pointsContainer.IsQueuedForDeletion() ||
            pathsContainer == null || !GodotObject.IsInstanceValid(pathsContainer) || pathsContainer.IsQueuedForDeletion())
            return;

        // Always synchronously detach any previous railway layer before evaluating the new map.
        NJourneyRailwayLayer.Detach(__instance);

        RunState? runState = RunStateRef(__instance);
        if (runState == null && CrossroadMapDisplayPatch.Owners.TryGetValue(__instance, out RunState? trackedRun))
            runState = trackedRun;

        bool isJourneyStandard = JourneyMapAssets.IsJourneyStandardMap(runState, map);
        ApplyLegendIcons(__instance, isJourneyStandard);

        if (!isJourneyStandard || runState == null)
            return;

        Dictionary<MapCoord, NMapPoint> pointDict = MapPointDictRef(__instance);
        Dictionary<(MapCoord, MapCoord), IReadOnlyList<TextureRect>> pathsDict = PathsDictRef(__instance);
        NBossMapPoint? bossNode = BossPointRef(__instance);
        NBossMapPoint? secondBossNode = SecondBossPointRef(__instance);
        NMapPoint? startingNode = StartingPointRef(__instance);

        JourneyRailwayPlan? plan = JourneyRailwayPlan.Resolve(runState, map);
        bool isDualBoss = plan != null && JourneyRailwayPlan.IsJourneyDualBossMap(runState, map);

        // 1. Reposition 9-column normal grid, starting node, and dual side-by-side bosses.
        RepositionJourneyNodes(
            __instance,
            pointsContainer,
            runState,
            map,
            seed,
            pointDict,
            startingNode,
            bossNode,
            secondBossNode,
            plan);

        // 2. Rebuild paths with Journey needle dashes + terminal directional arrowheads.
        RebuildJourneyPaths(
            __instance,
            pathsContainer,
            runState,
            map,
            seed,
            pointDict,
            pathsDict,
            plan);

        // 3. Attach procedural 19th-century cartographic railway tracks + station medallion rings.
        if (isDualBoss && plan != null)
        {
            NJourneyRailwayLayer.Attach(__instance, runState, map, plan);
        }
    }

    private static void RepositionJourneyNodes(
        NMapScreen screen,
        Control pointsContainer,
        RunState runState,
        ActMap map,
        ulong seed,
        Dictionary<MapCoord, NMapPoint> pointDict,
        NMapPoint? startingNode,
        NBossMapPoint? bossNode,
        NBossMapPoint? secondBossNode,
        JourneyRailwayPlan? plan)
    {
        int rowCount = Math.Max(2, map.GetRowCount());
        int colCount = Math.Max(2, map.GetColumnCount());
        float colCenterIndex = (colCount - 1) * 0.5f;
        float colPitch = TotalGridSpanX / (colCount - 1);
        float rowPitch = TotalGridSpanY / (rowCount - 1);

        // Keep V111.1 scroll math aligned with the restored full vertical height.
        DistXField?.SetValue(screen, colPitch);
        DistYField?.SetValue(screen, rowPitch);

        HashSet<MapCoord>? horizontalRailStations = null;
        if (plan != null)
        {
            foreach ((MapCoord from, MapCoord to) in plan.RailEdges)
            {
                if (from.row == to.row)
                {
                    horizontalRailStations ??= [];
                    horizontalRailStations.Add(from);
                    horizontalRailStations.Add(to);
                }
            }
        }

        Rng jitterRng = new(seed, $"things_journey_layout_{runState.CurrentActIndex}");
        foreach (MapPoint pt in map.GetAllMapPoints())
        {
            if (!pointDict.TryGetValue(pt.coord, out NMapPoint? node) || !IsNodeAlive(node))
                continue;

            float jx = jitterRng.NextFloat(-NodeJitterX, NodeJitterX);
            float jy = jitterRng.NextFloat(-NodeJitterY, NodeJitterY);
            if (horizontalRailStations != null && horizontalRailStations.Contains(pt.coord))
            {
                // Keep horizontal railway lines taut and level while preserving gentle hand-inked charm.
                jy *= 0.40f;
            }

            float dx = (pt.coord.col - colCenterIndex) * colPitch + jx;
            float dy = Row0CenterOffsetY - pt.coord.row * rowPitch + jy;
            SetPointCenterOffset(node, pointsContainer, dx, dy);
        }

        if (IsNodeAlive(startingNode))
        {
            float startDy = startingNode is NAncientMapPoint
                ? StartingAncientCenterOffsetY
                : StartingNormalCenterOffsetY;
            SetPointCenterOffset(startingNode!, pointsContainer, 0f, startDy);
        }

        if (IsNodeAlive(bossNode) && IsNodeAlive(secondBossNode))
        {
            int col1 = bossNode!.Point.coord.col;
            int col2 = secondBossNode!.Point.coord.col;
            float dx1;
            float dx2;
            if (col1 != col2)
            {
                dx1 = (col1 - colCenterIndex) * colPitch;
                dx2 = (col2 - colCenterIndex) * colPitch;
            }
            else
            {
                float railSign = (plan?.EntryEdgeSide ?? 1) < 0 ? -1f : 1f;
                dx2 = railSign * 2f * colPitch;
                dx1 = -railSign * 2f * colPitch;
            }

            Vector2 bossScale = new(DualBossScale, DualBossScale);
            bossNode.Scale = bossScale;
            secondBossNode.Scale = bossScale;

            // Keep BossMapPoint PivotOffset-centered so both icons sit symmetrically at offset_top = -1985.
            SetPointCenterOffset(bossNode, pointsContainer, dx1, DualBossCenterOffsetY);
            SetPointCenterOffset(secondBossNode, pointsContainer, dx2, DualBossCenterOffsetY);

            // Wire horizontal controller focus neighbors based on actual left/right visual order.
            NBossMapPoint leftBoss = dx1 <= dx2 ? bossNode : secondBossNode;
            NBossMapPoint rightBoss = dx1 <= dx2 ? secondBossNode : bossNode;

            NodePath leftPath = leftBoss.GetPath();
            NodePath rightPath = rightBoss.GetPath();
            leftBoss.FocusNeighborLeft = leftPath;
            leftBoss.FocusNeighborRight = rightPath;
            leftBoss.FocusNeighborTop = leftPath;
            leftBoss.FocusNeighborBottom = leftPath;

            rightBoss.FocusNeighborLeft = leftPath;
            rightBoss.FocusNeighborRight = rightPath;
            rightBoss.FocusNeighborTop = rightPath;
            rightBoss.FocusNeighborBottom = rightPath;
        }
        else if (IsNodeAlive(bossNode))
        {
            bossNode!.Scale = Vector2.One;
            SetPointCenterOffset(bossNode, pointsContainer, 0f, DualBossCenterOffsetY);
        }
    }

    private static void RebuildJourneyPaths(
        NMapScreen screen,
        Control pathsContainer,
        RunState runState,
        ActMap map,
        ulong seed,
        Dictionary<MapCoord, NMapPoint> pointDict,
        Dictionary<(MapCoord, MapCoord), IReadOnlyList<TextureRect>> pathsDict,
        JourneyRailwayPlan? plan)
    {
        // Synchronously detach and free vanilla ticks placed at pre-reposition coordinates.
        List<Node> oldChildren = [];
        foreach (Node child in pathsContainer.GetChildren())
            oldChildren.Add(child);
        foreach (Node child in oldChildren)
        {
            pathsContainer.RemoveChild(child);
            child.QueueFree();
        }
        pathsDict.Clear();

        var traveledEdges = new HashSet<(MapCoord, MapCoord)>();
        IReadOnlyList<MapCoord> visited = runState.VisitedMapCoords;
        for (int i = 0; i < visited.Count - 1; i++)
            traveledEdges.Add((visited[i], visited[i + 1]));

        Texture2D? dotTex = JourneyMapAssets.LoadTexture(JourneyMapAssets.PathDotPath)
            ?? NCrossroadLayer.LoadNativeMapDotTexture(screen);
        Texture2D? arrowTex = JourneyMapAssets.LoadTexture(JourneyMapAssets.PathArrowPath);

        Color traveledCol = runState.Act.MapTraveledColor;
        Color untraveledCol = runState.Act.MapUntraveledColor;
        Rng pathRng = new(seed, $"things_journey_paths_{runState.CurrentActIndex}");

        var builtEdges = new HashSet<(MapCoord, MapCoord)>();

        void EmitEdgesFrom(MapPoint? source)
        {
            if (source == null || !pointDict.TryGetValue(source.coord, out NMapPoint? fromNode) || !IsNodeAlive(fromNode))
                return;

            foreach (MapPoint child in source.Children)
            {
                (MapCoord, MapCoord) key = (source.coord, child.coord);
                if (!builtEdges.Add(key))
                    continue;
                if (!pointDict.TryGetValue(child.coord, out NMapPoint? toNode) || !IsNodeAlive(toNode))
                    continue;

                Vector2 start = GetPointCenter(fromNode);
                Vector2 end = GetPointCenter(toNode);
                bool isTraveled = traveledEdges.Contains(key);
                Color col = isTraveled ? traveledCol : untraveledCol;

                if (plan != null && IsRailwayOrHiddenBridgeEdge(plan, source.coord, child.coord))
                {
                    pathsDict[key] = CreateHiddenPathTicks(start, end, pathsContainer, dotTex, col);
                }
                else
                {
                    pathsDict[key] = CreateJourneyCorridorPath(
                        fromNode,
                        toNode,
                        start,
                        end,
                        pathsContainer,
                        dotTex,
                        arrowTex,
                        col,
                        isTraveled,
                        pathRng);
                }
            }
        }

        foreach (MapPoint pt in map.GetAllMapPoints())
            EmitEdgesFrom(pt);
        EmitEdgesFrom(map.StartingMapPoint);
        EmitEdgesFrom(map.BossMapPoint);
        EmitEdgesFrom(map.SecondBossMapPoint);

        // Seed invisible path ticks between both side-by-side bosses so NMapScreen.TravelToMapCoord
        // preserves its standard travel beat when crossing the dynamic A10 unlock bridge.
        if (plan != null &&
            JourneyRailwayPlan.IsJourneyDualBossMap(runState, map) &&
            pointDict.TryGetValue(plan.CorridorBossCoord, out NMapPoint? corridorNode) &&
            pointDict.TryGetValue(plan.RailBossCoord, out NMapPoint? railNode) &&
            IsNodeAlive(corridorNode) &&
            IsNodeAlive(railNode))
        {
            Vector2 corridorCenter = GetPointCenter(corridorNode);
            Vector2 railCenter = GetPointCenter(railNode);
            (MapCoord, MapCoord) cToR = (plan.CorridorBossCoord, plan.RailBossCoord);
            (MapCoord, MapCoord) rToC = (plan.RailBossCoord, plan.CorridorBossCoord);
            if (builtEdges.Add(cToR))
                pathsDict[cToR] = CreateHiddenPathTicks(corridorCenter, railCenter, pathsContainer, dotTex, traveledCol);
            if (builtEdges.Add(rToC))
                pathsDict[rToC] = CreateHiddenPathTicks(railCenter, corridorCenter, pathsContainer, dotTex, traveledCol);
        }
    }

    private static bool IsRailwayOrHiddenBridgeEdge(JourneyRailwayPlan plan, MapCoord from, MapCoord to)
    {
        if (plan.IsRailEdge(from, to) || plan.IsHorizontalRailEdge(from, to))
            return true;

        if (plan.StationCoords.Count > 0 &&
            from == plan.StationCoords[plan.StationCoords.Count - 1] &&
            to == plan.RailBossCoord)
            return true;

        if ((from == plan.CorridorBossCoord && to == plan.RailBossCoord) ||
            (from == plan.RailBossCoord && to == plan.CorridorBossCoord))
            return true;

        return false;
    }

    private static IReadOnlyList<TextureRect> CreateHiddenPathTicks(
        Vector2 start,
        Vector2 end,
        Control pathsContainer,
        Texture2D? dotTex,
        Color modulate)
    {
        // Keep invisible ticks in _paths so NMapScreen.TravelToMapCoord preserves its exact wait beat
        // without dividing by zero or displaying corridor dots on top of the railway track.
        var list = new List<TextureRect>(HiddenRailTickCount);
        for (int i = 1; i <= HiddenRailTickCount; i++)
        {
            float frac = (float)i / (HiddenRailTickCount + 1);
            TextureRect tick = CreateCenteredPathRect(pathsContainer, dotTex, DotSize, start.Lerp(end, frac), 0f, modulate);
            tick.Visible = false;
            list.Add(tick);
        }
        return list;
    }

    private static IReadOnlyList<TextureRect> CreateJourneyCorridorPath(
        NMapPoint fromNode,
        NMapPoint toNode,
        Vector2 start,
        Vector2 end,
        Control pathsContainer,
        Texture2D? dotTex,
        Texture2D? arrowTex,
        Color modulate,
        bool isTraveled,
        Rng rng)
    {
        var list = new List<TextureRect>();
        Vector2 delta = end - start;
        float dist = delta.Length();
        if (dist < 1f)
            return list;

        Vector2 dir = delta / dist;
        float baseRot = dir.Angle() + Mathf.Pi * 0.5f;

        float startClearance = fromNode is NAncientMapPoint
            ? AncientStartClearance
            : fromNode is NBossMapPoint
                ? BossStartClearance
                : NormalStartClearance;
        float endClearance = toNode is NBossMapPoint ? BossEndClearance : NormalEndClearance;
        float arrowDist = dist - endClearance;

        Vector2 dotScale = isTraveled ? TraveledDotScale : Vector2.One;
        Vector2 arrowScale = isTraveled ? TraveledArrowScale : Vector2.One;

        // Trailing needle dashes stop cleanly before the destination arrowhead so they never collide with its barbs.
        float maxDashDist = arrowTex != null && arrowDist > startClearance + 6f
            ? arrowDist - ArrowBackClearance
            : dist - endClearance * 0.6f;

        if (dotTex != null)
        {
            for (float d = startClearance; d <= maxDashDist; d += PathTickStep)
            {
                Vector2 jitter = new(rng.NextFloat(-2f, 2f), rng.NextFloat(-2f, 2f));
                float rot = baseRot + rng.NextFloat(-0.07f, 0.07f);
                TextureRect dot = CreateCenteredPathRect(pathsContainer, dotTex, DotSize, start + dir * d + jitter, rot, modulate);
                dot.FlipH = rng.NextBool();
                dot.Scale = dotScale;
                list.Add(dot);
            }
        }

        // Terminal directional arrowhead pointing cleanly into the destination room (never FlipH!).
        if (arrowTex != null && arrowDist > startClearance + 6f)
        {
            float arrowRot = baseRot + rng.NextFloat(-0.02f, 0.02f);
            TextureRect arrow = CreateCenteredPathRect(pathsContainer, arrowTex, ArrowSize, start + dir * arrowDist, arrowRot, modulate);
            arrow.FlipH = false;
            arrow.Scale = arrowScale;
            list.Add(arrow);
        }

        // Guarantee non-empty tick list for TravelToMapCoord even on unusually short edges.
        if (list.Count == 0)
        {
            TextureRect fallback = CreateCenteredPathRect(pathsContainer, dotTex, DotSize, start.Lerp(end, 0.5f), baseRot, modulate);
            fallback.Visible = false;
            list.Add(fallback);
        }

        return list;
    }

    private static TextureRect CreateCenteredPathRect(
        Control pathsContainer,
        Texture2D? texture,
        Vector2 size,
        Vector2 centerPos,
        float rotation,
        Color modulate)
    {
        var rect = new TextureRect
        {
            Texture = texture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AnchorLeft = 0.5f,
            AnchorTop = 0.5f,
            AnchorRight = 0.5f,
            AnchorBottom = 0.5f,
        };
        // Add to _pathsContainer FIRST so setting Position stores exact center-anchored offsets on both v114.0 & v111.1.
        pathsContainer.AddChildSafely(rect);
        rect.Size = size;
        rect.PivotOffset = size * 0.5f;
        rect.Position = centerPos - size * 0.5f;
        rect.Rotation = rotation;
        rect.Modulate = modulate;
        return rect;
    }

    private static void ApplyLegendIcons(NMapScreen screen, bool isJourneyAct)
    {
        Control? legendItems = LegendItemsRef(screen) ?? screen.GetNodeOrNull<Control>("MapLegend/LegendItems");
        if (legendItems == null || !GodotObject.IsInstanceValid(legendItems))
            return;

        TextureRect? restIcon = legendItems.GetNodeOrNull<TextureRect>("RestSiteLegendItem/Icon");
        TextureRect? unknownIcon = legendItems.GetNodeOrNull<TextureRect>("UnknownLegendItem/Icon");

        LegendIconBackup backup = LegendBackups.GetValue(screen, _ => new LegendIconBackup
        {
            RestIcon = restIcon?.Texture,
            UnknownIcon = unknownIcon?.Texture,
        });

        if (isJourneyAct)
        {
            if (restIcon != null && JourneyMapAssets.LoadTexture(JourneyMapAssets.RestIconPath) is { } journeyRest)
                restIcon.Texture = journeyRest;
            if (unknownIcon != null && JourneyMapAssets.LoadTexture(JourneyMapAssets.UnknownIconPath) is { } journeyUnknown)
                unknownIcon.Texture = journeyUnknown;
        }
        else
        {
            if (restIcon != null && backup.RestIcon != null && GodotObject.IsInstanceValid(backup.RestIcon))
                restIcon.Texture = backup.RestIcon;
            if (unknownIcon != null && backup.UnknownIcon != null && GodotObject.IsInstanceValid(backup.UnknownIcon))
                unknownIcon.Texture = backup.UnknownIcon;
        }
    }

    /// <summary>
    /// Positions a center-anchored <see cref="NMapPoint"/> (already child of <paramref name="pointsContainer"/>)
    /// so its visual pivot sits at <c>(dx, dy)</c> relative to <paramref name="pointsContainer"/>'s center.
    /// Invariant across container sizes, viewport aspect ratios, and both v114.0 and v111.1.
    /// </summary>
    private static void SetPointCenterOffset(NMapPoint point, Control pointsContainer, float dx, float dy)
    {
        Vector2 anchorCenter = pointsContainer.Size * 0.5f;
        Vector2 pivot = GetPointPivot(point);
        point.Position = new Vector2(anchorCenter.X + dx - pivot.X, anchorCenter.Y + dy - pivot.Y);
    }

    private static Vector2 GetPointCenter(NMapPoint point) => point.Position + GetPointPivot(point);

    private static Vector2 GetPointPivot(NMapPoint point) =>
        point.PivotOffset != Vector2.Zero ? point.PivotOffset : point.Size * 0.5f;

    private static bool IsNodeAlive([NotNullWhen(true)] NMapPoint? node) =>
        node != null && GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion();
}

/// <summary>
/// Defensive marker &amp; tooltip guards on <see cref="NMapScreen.Open"/> and <see cref="NMapScreen.Close"/>
/// for dual-boss Journey maps (ensuring <c>_marker</c> never lingers on either Boss icon, and clearing any
/// active point HoverTip cleanly if the player closes the map via hotkey while hovering a node).
/// </summary>
[HarmonyPatch]
internal static class JourneyMapOpenCloseGuardPatch
{
    private static readonly AccessTools.FieldRef<NMapScreen, RunState?> RunStateRef =
        AccessTools.FieldRefAccess<NMapScreen, RunState?>("_runState");
    private static readonly AccessTools.FieldRef<NMapScreen, NBossMapPoint?> BossPointRef =
        AccessTools.FieldRefAccess<NMapScreen, NBossMapPoint?>("_bossPointNode");
    private static readonly AccessTools.FieldRef<NMapScreen, NBossMapPoint?> SecondBossPointRef =
        AccessTools.FieldRefAccess<NMapScreen, NBossMapPoint?>("_secondBossPointNode");
    private static readonly AccessTools.FieldRef<NMapScreen, NMapMarker?> MarkerRef =
        AccessTools.FieldRefAccess<NMapScreen, NMapMarker?>("_marker");
    private static readonly AccessTools.FieldRef<NMapScreen, Dictionary<MapCoord, NMapPoint>> MapPointDictRef =
        AccessTools.FieldRefAccess<NMapScreen, Dictionary<MapCoord, NMapPoint>>("_mapPointDictionary");

    [HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen.Open))]
    [HarmonyPostfix]
    private static void AfterOpen(NMapScreen __instance)
    {
        if (!GodotObject.IsInstanceValid(__instance) || __instance.IsQueuedForDeletion())
            return;

        RunState? runState = RunStateRef(__instance);
        if (runState == null || runState.Act is not ThingsJourney || runState.VisitedMapCoords.Count == 0)
            return;

        MapCoord last = runState.VisitedMapCoords[runState.VisitedMapCoords.Count - 1];
        NBossMapPoint? boss = BossPointRef(__instance);
        NBossMapPoint? secondBoss = SecondBossPointRef(__instance);
        if ((boss != null && GodotObject.IsInstanceValid(boss) && !boss.IsQueuedForDeletion() && boss.Point != null && last == boss.Point.coord) ||
            (secondBoss != null && GodotObject.IsInstanceValid(secondBoss) && !secondBoss.IsQueuedForDeletion() && secondBoss.Point != null && last == secondBoss.Point.coord))
        {
            NMapMarker? marker = MarkerRef(__instance);
            if (marker != null && GodotObject.IsInstanceValid(marker) && !marker.IsQueuedForDeletion())
                marker.ResetMapPoint();
        }
    }

    [HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen.Close))]
    [HarmonyPostfix]
    private static void AfterClose(NMapScreen __instance)
    {
        if (!GodotObject.IsInstanceValid(__instance) || __instance.IsQueuedForDeletion())
            return;

        RunState? runState = RunStateRef(__instance);
        if (runState == null || runState.Act is not ThingsJourney)
            return;

        foreach (NMapPoint point in MapPointDictRef(__instance).Values)
        {
            if (GodotObject.IsInstanceValid(point) && !point.IsQueuedForDeletion())
                NHoverTipSet.Remove(point);
        }
    }
}

/// <summary>
/// Swaps Rest Site and untraveled/Event Unknown map icons to ThingsJourney's custom astrolabe-vellum
/// artwork while leaving revealed Unknown->Monster/Elite/Shop/Treasure icons on vanilla sprites.
/// Runs cleanly after both vanilla <c>UpdateIcon</c> and <see cref="CrossroadUnknownIconPatch"/>.
/// </summary>
[HarmonyPatch(typeof(NNormalMapPoint), "UpdateIcon")]
internal static class JourneyNormalMapPointIconPatch
{
    private static readonly AccessTools.FieldRef<NMapPoint, IRunState?> RunStateRef =
        AccessTools.FieldRefAccess<NMapPoint, IRunState?>("_runState");
    private static readonly AccessTools.FieldRef<NNormalMapPoint, TextureRect?> IconRef =
        AccessTools.FieldRefAccess<NNormalMapPoint, TextureRect?>("_icon");
    private static readonly AccessTools.FieldRef<NNormalMapPoint, TextureRect?> OutlineRef =
        AccessTools.FieldRefAccess<NNormalMapPoint, TextureRect?>("_outline");

    private static void Postfix(NNormalMapPoint __instance)
    {
        if (__instance.Point == null)
            return;

        IRunState? runState = RunStateRef(__instance);
        if (!JourneyMapAssets.IsJourneyStandardMap(runState, runState?.Map))
            return;

        TextureRect? icon = IconRef(__instance);
        TextureRect? outline = OutlineRef(__instance);
        if (icon == null || outline == null)
            return;

        if (__instance.Point.PointType == MapPointType.RestSite)
        {
            ApplyPair(icon, outline, JourneyMapAssets.RestIconPath, JourneyMapAssets.RestOutlinePath);
            return;
        }

        if (__instance.Point.PointType == MapPointType.Unknown)
        {
            if (__instance.State != MapPointState.Traveled)
            {
                ApplyPair(icon, outline, JourneyMapAssets.UnknownIconPath, JourneyMapAssets.UnknownOutlinePath);
                return;
            }

            MapPointHistoryEntry? entry = runState!.GetHistoryEntryFor(
                new MapLocation(__instance.Point.coord, runState.CurrentActIndex));
            bool revealedToNonEvent = entry != null &&
                entry.Rooms.Count > 0 &&
                entry.Rooms[0].RoomType is RoomType.Treasure or RoomType.Monster or RoomType.Shop or RoomType.Elite;

            if (!revealedToNonEvent)
            {
                ApplyPair(icon, outline, JourneyMapAssets.UnknownIconPath, JourneyMapAssets.UnknownOutlinePath);
            }
        }
    }

    private static void ApplyPair(TextureRect icon, TextureRect outline, string iconPath, string outlinePath)
    {
        if (JourneyMapAssets.LoadTexture(iconPath) is { } iconTex)
            icon.Texture = iconTex;
        if (JourneyMapAssets.LoadTexture(outlinePath) is { } outlineTex)
            outline.Texture = outlineTex;
    }
}

/// <summary>
/// Displays contextual HoverTips on Act 3 (<see cref="ThingsJourney"/>) dual-boss maps when hovering:
/// <list type="bullet">
///   <item>an untraveled Railway Station (<c>THINGS_JOURNEY.railway_station.*</c>),</item>
///   <item>the Rail Boss (<c>THINGS_JOURNEY.rail_boss.*</c> with <c>{BossName}</c>), or</item>
///   <item>the Corridor Boss (<c>THINGS_JOURNEY.corridor_boss.*</c> with <c>{BossName}</c>).</item>
/// </list>
/// </summary>
[HarmonyPatch]
internal static class JourneyMapPointHoverTipPatch
{
    private const string ActsTable = "acts";
    private const string RailwayStationTitleKey = "THINGS_JOURNEY.railway_station.title";
    private const string RailwayStationDescKey = "THINGS_JOURNEY.railway_station.description";
    private const string RailBossTitleKey = "THINGS_JOURNEY.rail_boss.title";
    private const string RailBossDescKey = "THINGS_JOURNEY.rail_boss.description";
    private const string CorridorBossTitleKey = "THINGS_JOURNEY.corridor_boss.title";
    private const string CorridorBossDescKey = "THINGS_JOURNEY.corridor_boss.description";
    private const string A10BossUnlockedTitleKey = "THINGS_JOURNEY.a10_boss_unlocked.title";
    private const string A10BossUnlockedDescKey = "THINGS_JOURNEY.a10_boss_unlocked.description";

    private static readonly AccessTools.FieldRef<NMapPoint, IRunState?> RunStateRef =
        AccessTools.FieldRefAccess<NMapPoint, IRunState?>("_runState");
    private static readonly AccessTools.FieldRef<NMapPoint, NMapScreen?> ScreenRef =
        AccessTools.FieldRefAccess<NMapPoint, NMapScreen?>("_screen");

    // V114.0 stores _bossEncounter on NBossMapPoint; V111.1 resolves from ActModel.BossEncounter / SecondBossEncounter.
    private static readonly FieldInfo? BossEncounterField =
        AccessTools.Field(typeof(NBossMapPoint), "_bossEncounter");

    [HarmonyPatch(typeof(NMapPoint), "OnFocus")]
    [HarmonyPostfix]
    private static void AfterOnFocus(NMapPoint __instance)
    {
        if (__instance.Point == null || !__instance.IsInsideTree() || NGame.Instance?.HoverTipsContainer == null)
            return;

        NMapScreen? screen = ScreenRef(__instance);
        if (screen == null || screen.IsTraveling || screen.Drawings?.GetLocalDrawingMode() != DrawingMode.None)
            return;

        IRunState? runState = RunStateRef(__instance);
        if (!JourneyMapAssets.IsJourneyStandardMap(runState, runState?.Map))
            return;

        ActMap map = runState!.Map;
        JourneyRailwayPlan? plan = JourneyRailwayPlan.Resolve(runState, map);
        if (plan == null || !JourneyRailwayPlan.IsJourneyDualBossMap(runState, map))
            return;

        MapCoord coord = __instance.Point.coord;

        // 1. Untraveled Railway Station tooltip (traveled nodes keep their native room-history tooltip).
        if (__instance is NNormalMapPoint &&
            __instance.State != MapPointState.Traveled &&
            plan.IsRailStation(coord))
        {
            var title = new LocString(ActsTable, RailwayStationTitleKey);
            var desc = new LocString(ActsTable, RailwayStationDescKey);
            ShowAlignedHoverTip(__instance, new HoverTip(title, desc));
            return;
        }

        // 2. Rail Boss or Corridor Boss tooltip.
        if (__instance is NBossMapPoint bossPoint &&
            (coord == plan.RailBossCoord || coord == plan.CorridorBossCoord))
        {
            // Never overwrite a traveled boss's native battle history hovertip.
            if (__instance.State == MapPointState.Traveled &&
                runState.MapLocation.coord != coord &&
                runState.GetHistoryEntryFor(new MapLocation(coord, runState.CurrentActIndex)) != null)
            {
                return;
            }

            bool isRailBoss = coord == plan.RailBossCoord;
            EncounterModel? encounter = ResolveBossEncounter(bossPoint, runState, map);
            string bossName = encounter?.Title.GetFormattedText() ?? string.Empty;

            bool isUnlockedSecondBoss = __instance.State == MapPointState.Travelable &&
                                        JourneyRailwayPlan.IsA10SecondBossUnlocked(runState);
            var title = new LocString(ActsTable, isUnlockedSecondBoss
                ? A10BossUnlockedTitleKey
                : (isRailBoss ? RailBossTitleKey : CorridorBossTitleKey));
            var desc = new LocString(ActsTable, isUnlockedSecondBoss
                ? A10BossUnlockedDescKey
                : (isRailBoss ? RailBossDescKey : CorridorBossDescKey));
            title.Add("BossName", bossName);
            desc.Add("BossName", bossName);
            ShowAlignedHoverTip(__instance, new HoverTip(title, desc));
        }
    }

    [HarmonyPatch(typeof(NBossMapPoint), "OnPress")]
    [HarmonyPostfix]
    private static void AfterBossOnPress(NBossMapPoint __instance)
    {
        NHoverTipSet.Remove(__instance);
    }

    private static EncounterModel? ResolveBossEncounter(NBossMapPoint bossPoint, IRunState runState, ActMap map)
    {
        if (BossEncounterField?.GetValue(bossPoint) is EncounterModel directEncounter)
            return directEncounter;

        if (map.SecondBossMapPoint != null && bossPoint.Point.coord == map.SecondBossMapPoint.coord)
            return runState.Act.SecondBossEncounter;

        return runState.Act.BossEncounter;
    }

    private static void ShowAlignedHoverTip(Control owner, HoverTip tip)
    {
        HoverTipAlignment alignment = ComputeHoverTipAlignment(owner);
        NHoverTipSet.CreateAndShow(owner, tip, alignment);
    }

    private static HoverTipAlignment ComputeHoverTipAlignment(Control node)
    {
        Viewport? viewport = node.GetViewport();
        float viewportWidth = viewport != null ? viewport.GetVisibleRect().Size.X : NGame.devResolution.X;
        float nodeCenterX = node.GlobalPosition.X + node.Size.X * node.Scale.X * 0.5f;
        return nodeCenterX > viewportWidth * 0.5f
            ? HoverTipAlignment.Left
            : HoverTipAlignment.Right;
    }
}
