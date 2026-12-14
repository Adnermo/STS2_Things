using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Acts;

namespace STS2_Things.Map.Journey;

/// <summary>
/// Procedural 19th-century astrolabe-vellum cartographic multi-branch railway renderer for Act 3 (ThingsJourney).
/// Renders as two cleanly separated <see cref="Node2D"/> sub-layers inside <see cref="NMapScreen"/>:
/// <list type="bullet">
///   <item><c>ThingsJourneyRailwayTracks</c> inside <c>TheMap/Paths</c> (underneath all room &amp; boss icons).</item>
///   <item><c>ThingsJourneyRailwayStations</c> inside <c>TheMap/Points</c> at child index 0 (framing stations behind icons).</item>
/// </list>
/// Uses non-overshooting quadratic Bezier corner fillets so straight horizontal and vertical rail stretches
/// remain taut and crisp while corners curve with authentic railroad engineering geometry.
/// </summary>
[GlobalClass]
public partial class NJourneyRailwayLayer : Node2D
{
    public const string TracksNodeName = "ThingsJourneyRailwayTracks";
    public const string StationsNodeName = "ThingsJourneyRailwayStations";

    private const float MarginStubTargetExtent = 170f;
    private const float ParchmentBorderHalfWidth = 618f;
    private const float BossStopRadius = 92f;
    private const float BossTaperArcLength = 28f;
    private const float CornerFilletMaxRadius = 28f;
    private const float CornerFilletFraction = 0.36f;
    private const int CornerFilletSteps = 10;
    private const float StraightSampleSpacing = 12f;
    private const float SleeperSpacing = 11.5f;
    private const float SleeperLength = 13.5f;
    private const float RailHalfGauge = 3.8f;
    private const float GlintHalfGauge = 2.5f;
    private const float HaloWidth = 14.0f;
    private const float StationInnerRadius = 35.0f;
    private const float StationOuterRadius = 39.0f;
    private const float JunctionInnerRadius = 36.5f;
    private const float JunctionOuterRadius = 42.0f;
    private const float BossBridgeClearance = 138f;
    private const float BridgePulseRedrawInterval = 1f / 30f;
    private const int StationRingSegments = 32;
    private const int JunctionRingSegments = 36;
    private const int SmallDotSides = 8;
    private const int MedallionFillSides = 24;

    private static readonly Vector2[] UnitSmallDot = BuildUnitRing(SmallDotSides);
    private static readonly Vector2[] UnitMedallionFill = BuildUnitRing(MedallionFillSides);

    private static readonly Color GildedBronzeGlint = new("A8864D");
    private static readonly Color CelestialGoldHalo = new("C89F55");
    private static readonly Color CelestialGoldDash = new("B48942");
    private static readonly Color CelestialMoonHighlight = new("EADBB8");

    private enum RenderRole
    {
        Tracks,
        Stations,
    }

    private readonly struct TrackSample(
        Vector2 position,
        Vector2 tangent,
        Vector2 normal,
        float arcLength,
        float alpha,
        float taper,
        bool isTraveled)
    {
        public Vector2 Position { get; } = position;
        public Vector2 Tangent { get; } = tangent;
        public Vector2 Normal { get; } = normal;
        public float ArcLength { get; } = arcLength;
        public float Alpha { get; } = alpha;
        public float Taper { get; } = taper;
        public bool IsTraveled { get; } = isTraveled;
    }

    private readonly struct BranchRenderData(
        List<TrackSample> samples,
        int branchIndex,
        bool hasEntryStub,
        MapCoord entryCoord,
        Vector2 entryPos,
        Vector2 entryTangent)
    {
        public List<TrackSample> Samples { get; } = samples;
        public int BranchIndex { get; } = branchIndex;
        public bool HasEntryStub { get; } = hasEntryStub;
        public MapCoord EntryCoord { get; } = entryCoord;
        public Vector2 EntryPos { get; } = entryPos;
        public Vector2 EntryTangent { get; } = entryTangent;
    }

    private readonly struct SleeperDrawCmd(Vector2 start, Vector2 end, Color color, float width)
    {
        public Vector2 Start { get; } = start;
        public Vector2 End { get; } = end;
        public Color Color { get; } = color;
        public float Width { get; } = width;
    }

    private readonly struct RailRunDrawCmd(
        Vector2[] leftPts,
        Vector2[] rightPts,
        Color[] cols,
        float railWidth,
        bool isTraveled,
        Vector2[]? leftGlint,
        Vector2[]? rightGlint,
        Color[]? glintCols)
    {
        public Vector2[] LeftPts { get; } = leftPts;
        public Vector2[] RightPts { get; } = rightPts;
        public Color[] Cols { get; } = cols;
        public float RailWidth { get; } = railWidth;
        public bool IsTraveled { get; } = isTraveled;
        public Vector2[]? LeftGlint { get; } = leftGlint;
        public Vector2[]? RightGlint { get; } = rightGlint;
        public Color[]? GlintCols { get; } = glintCols;
    }

    private readonly struct TaperedRailDrawCmd(
        Vector2 leftA,
        Vector2 leftB,
        Vector2 rightA,
        Vector2 rightB,
        Color railColor,
        float railWidth,
        bool isTraveled,
        Vector2 glintLeftA,
        Vector2 glintLeftB,
        Vector2 glintRightA,
        Vector2 glintRightB,
        Color glintColor,
        float glintWidth)
    {
        public Vector2 LeftA { get; } = leftA;
        public Vector2 LeftB { get; } = leftB;
        public Vector2 RightA { get; } = rightA;
        public Vector2 RightB { get; } = rightB;
        public Color RailColor { get; } = railColor;
        public float RailWidth { get; } = railWidth;
        public bool IsTraveled { get; } = isTraveled;
        public Vector2 GlintLeftA { get; } = glintLeftA;
        public Vector2 GlintLeftB { get; } = glintLeftB;
        public Vector2 GlintRightA { get; } = glintRightA;
        public Vector2 GlintRightB { get; } = glintRightB;
        public Color GlintColor { get; } = glintColor;
        public float GlintWidth { get; } = glintWidth;
    }

    private readonly struct BakedBranchDrawData(
        Vector2[] haloPts,
        Color[] haloCols,
        SleeperDrawCmd[] untraveledSleepers,
        SleeperDrawCmd[] traveledSleepers,
        RailRunDrawCmd[] untraveledRails,
        RailRunDrawCmd[] traveledRails,
        TaperedRailDrawCmd[] untraveledTapered,
        TaperedRailDrawCmd[] traveledTapered,
        bool hasEntryStub,
        Vector2 entryPos,
        Vector2 entryTangent,
        Color entryInk,
        bool entryVisited)
    {
        public Vector2[] HaloPts { get; } = haloPts;
        public Color[] HaloCols { get; } = haloCols;
        public SleeperDrawCmd[] UntraveledSleepers { get; } = untraveledSleepers;
        public SleeperDrawCmd[] TraveledSleepers { get; } = traveledSleepers;
        public RailRunDrawCmd[] UntraveledRails { get; } = untraveledRails;
        public RailRunDrawCmd[] TraveledRails { get; } = traveledRails;
        public TaperedRailDrawCmd[] UntraveledTapered { get; } = untraveledTapered;
        public TaperedRailDrawCmd[] TraveledTapered { get; } = traveledTapered;
        public bool HasEntryStub { get; } = hasEntryStub;
        public Vector2 EntryPos { get; } = entryPos;
        public Vector2 EntryTangent { get; } = entryTangent;
        public Color EntryInk { get; } = entryInk;
        public bool EntryVisited { get; } = entryVisited;
    }

    private readonly struct BridgeDashData(
        Vector2 a,
        Vector2 b,
        bool hasPip,
        Vector2 pipPos,
        Vector2 pipTan,
        Vector2 pipNorm)
    {
        public Vector2 A { get; } = a;
        public Vector2 B { get; } = b;
        public bool HasPip { get; } = hasPip;
        public Vector2 PipPos { get; } = pipPos;
        public Vector2 PipTan { get; } = pipTan;
        public Vector2 PipNorm { get; } = pipNorm;
    }

    private RenderRole _role = RenderRole.Tracks;
    private NMapScreen _screen = null!;
    private IRunState _run = null!;
    private ActMap _map = null!;
    private JourneyRailwayPlan _plan = null!;
    private Dictionary<MapCoord, NMapPoint> _points = [];
    private NJourneyRailwayLayer? _stationsSibling;

    private MapCoord[] _allTrackedStations = [];
    private Vector2[] _cachedStationPositions = [];
    private Vector2 _cachedRailBossPos = new(float.NaN, float.NaN);
    private Vector2 _cachedCorridorBossPos = new(float.NaN, float.NaN);
    private bool _hasRailBossPos;
    private bool _hasCorridorBossPos;
    private float _cachedContainerCenterX = float.NaN;
    private long _lastStateFingerprint = long.MinValue;
    private bool _isA10BridgeActive;
    private float _bridgePulseTime;
    private float _bridgeRedrawAccum;
    private bool _snapshotInitialized;
    private bool _tracksGeometryDirty = true;
    private bool _screenSignalsHooked;

    private readonly HashSet<MapCoord> _visitedSet = [];
    private readonly HashSet<(MapCoord From, MapCoord To)> _traveledEdges = [];
    private readonly HashSet<MapCoord> _borderEntries = [];
    private bool _borderEntriesBuilt;
    private readonly Vector2[] _diamondVerts = new Vector2[4];
    private readonly Vector2[] _smallDotVerts = new Vector2[SmallDotSides];
    private readonly Vector2[] _medallionFillVerts = new Vector2[MedallionFillSides];
    private readonly List<BakedBranchDrawData> _bakedBranches = [];

    private const int BridgeArcSamples = 32;
    private readonly Vector2[] _bridgeCurvePts = new Vector2[BridgeArcSamples + 1];
    private readonly Vector2[] _bridgeUpperGuide = new Vector2[BridgeArcSamples + 1];
    private readonly Vector2[] _bridgeLowerGuide = new Vector2[BridgeArcSamples + 1];
    private readonly List<BridgeDashData> _bridgeDashes = [];
    private Vector2 _bridgeFromBoss;
    private Vector2 _bridgeToBoss;
    private Vector2 _bridgeEndTip;
    private Vector2 _bridgeWingL;
    private Vector2 _bridgeWingR;
    private bool _bridgeCacheValid;

    /// <summary>
    /// Synchronously detaches and frees any existing Journey railway track or station layers
    /// from <paramref name="screen"/> so rapid <c>SetMap</c> rebuilds never collide on names
    /// or retain retiring <see cref="NMapPoint"/> references.
    /// </summary>
    public static void Detach(NMapScreen screen)
    {
        if (!GodotObject.IsInstanceValid(screen))
            return;

        DetachFromContainer(screen.GetNodeOrNull<Control>("TheMap/Paths"), TracksNodeName);
        DetachFromContainer(screen.GetNodeOrNull<Control>("TheMap/Points"), StationsNodeName);
    }

    /// <summary>
    /// Attaches freshly built Track (<c>TheMap/Paths</c>) and Station Ring (<c>TheMap/Points</c> index 0)
    /// layers for the active <see cref="JourneyRailwayPlan"/>.
    /// </summary>
    public static void Attach(NMapScreen screen, IRunState runState, ActMap map, JourneyRailwayPlan plan)
    {
        if (!GodotObject.IsInstanceValid(screen))
            return;

        Detach(screen);
        if (plan.StationSet.Count == 0 && plan.StationCoords.Count == 0)
            return;

        Control? pathsContainer = screen.GetNodeOrNull<Control>("TheMap/Paths");
        Control? pointsContainer = screen.GetNodeOrNull<Control>("TheMap/Points");
        if (pathsContainer == null || pointsContainer == null)
            return;

        // Filter out retiring NMapPoint children that SetMap queued for end-of-frame deletion.
        var livePoints = new Dictionary<MapCoord, NMapPoint>();
        foreach (NMapPoint point in pointsContainer.GetChildren().OfType<NMapPoint>())
        {
            if (!GodotObject.IsInstanceValid(point) || point.IsQueuedForDeletion() || point.Point == null)
                continue;
            livePoints[point.Point.coord] = point;
        }

        if (livePoints.Count == 0)
            return;

        MapCoord[] trackedStations = plan.StationSet
            .OrderBy(c => c.row)
            .ThenBy(c => c.col)
            .ToArray();

        var stationsLayer = new NJourneyRailwayLayer
        {
            Name = StationsNodeName,
            _role = RenderRole.Stations,
            _screen = screen,
            _run = runState,
            _map = map,
            _plan = plan,
            _points = livePoints,
            _allTrackedStations = trackedStations,
        };
        pointsContainer.AddChild(stationsLayer);
        pointsContainer.MoveChild(stationsLayer, 0);

        var tracksLayer = new NJourneyRailwayLayer
        {
            Name = TracksNodeName,
            _role = RenderRole.Tracks,
            _screen = screen,
            _run = runState,
            _map = map,
            _plan = plan,
            _points = livePoints,
            _allTrackedStations = trackedStations,
            _stationsSibling = stationsLayer,
        };
        pathsContainer.AddChild(tracksLayer);
    }

    public override void _Ready()
    {
        if (_role == RenderRole.Stations)
        {
            SetProcess(false);
            return;
        }

        HookScreenSignals();
        if (SyncProcessState())
            RefreshSnapshotAndCheckDirty(forceRedraw: false);
    }

    public override void _ExitTree()
    {
        UnhookScreenSignals();
    }

    public override void _Process(double delta)
    {
        if (_role != RenderRole.Tracks)
            return;

        if (!GodotObject.IsInstanceValid(_screen) || (!_screen.IsOpen && !_screen.Visible))
        {
            SetProcess(false);
            return;
        }

        bool changed = RefreshSnapshotAndCheckDirty(forceRedraw: false);
        if (_isA10BridgeActive)
        {
            _bridgePulseTime += (float)delta;
            _bridgeRedrawAccum += (float)delta;
            if (!changed && _bridgeRedrawAccum >= BridgePulseRedrawInterval)
            {
                _bridgeRedrawAccum = 0f;
                QueueRedraw();
            }
        }
        else
        {
            _bridgeRedrawAccum = 0f;
        }
    }

    private void HookScreenSignals()
    {
        if (_screenSignalsHooked || _screen == null || !GodotObject.IsInstanceValid(_screen))
            return;

        _screenSignalsHooked = true;
        _screen.Opened += OnScreenOpened;
        _screen.Closed += OnScreenClosed;
        _screen.VisibilityChanged += OnScreenVisibilityChanged;
    }

    private void UnhookScreenSignals()
    {
        if (!_screenSignalsHooked || _screen == null || !GodotObject.IsInstanceValid(_screen))
            return;

        _screenSignalsHooked = false;
        _screen.Opened -= OnScreenOpened;
        _screen.Closed -= OnScreenClosed;
        _screen.VisibilityChanged -= OnScreenVisibilityChanged;
    }

    private void OnScreenOpened()
    {
        SyncProcessState();
        RefreshSnapshotAndCheckDirty(forceRedraw: false);
    }

    private void OnScreenClosed()
    {
        SyncProcessState();
    }

    private void OnScreenVisibilityChanged()
    {
        bool active = SyncProcessState();
        if (active)
            RefreshSnapshotAndCheckDirty(forceRedraw: false);
    }

    private bool SyncProcessState()
    {
        bool active = _role == RenderRole.Tracks &&
                      GodotObject.IsInstanceValid(_screen) &&
                      (_screen.IsOpen || _screen.Visible);
        SetProcess(active);
        return active;
    }

    public override void _Draw()
    {
        if (_plan == null || _run == null || _map == null)
            return;

        if (_role == RenderRole.Tracks)
            DrawTracksLayer();
        else
            DrawStationsLayer();
    }

    private static void DetachFromContainer(Control? container, string targetName)
    {
        if (container == null || !GodotObject.IsInstanceValid(container))
            return;

        List<Node> toRemove = [];
        foreach (Node child in container.GetChildren())
        {
            if (child is NJourneyRailwayLayer || child.Name == targetName)
                toRemove.Add(child);
        }

        foreach (Node old in toRemove)
        {
            container.RemoveChild(old);
            old.QueueFree();
        }
    }

    private bool RefreshSnapshotAndCheckDirty(bool forceRedraw, bool queueRedraw = true)
    {
        int stationCount = _allTrackedStations.Length;
        if (_cachedStationPositions.Length != stationCount)
        {
            _cachedStationPositions = new Vector2[stationCount];
            for (int i = 0; i < stationCount; i++)
                _cachedStationPositions[i] = new Vector2(float.NaN, float.NaN);
            forceRedraw = true;
        }

        bool dirty = forceRedraw || !_snapshotInitialized;
        float containerCenterX = GetContainerCenterX();
        if (float.IsNaN(_cachedContainerCenterX) || !Mathf.IsEqualApprox(containerCenterX, _cachedContainerCenterX))
        {
            _cachedContainerCenterX = containerCenterX;
            dirty = true;
        }

        for (int i = 0; i < stationCount; i++)
        {
            if (TryGetLivePointLocalCenter(_allTrackedStations[i], out Vector2 pos))
            {
                if (!pos.IsEqualApprox(_cachedStationPositions[i]))
                {
                    _cachedStationPositions[i] = pos;
                    dirty = true;
                }
            }
        }

        bool hasRailBoss = TryGetLivePointLocalCenter(_plan.RailBossCoord, out Vector2 railBossPos);
        if (hasRailBoss != _hasRailBossPos || (hasRailBoss && !railBossPos.IsEqualApprox(_cachedRailBossPos)))
        {
            _hasRailBossPos = hasRailBoss;
            _cachedRailBossPos = railBossPos;
            dirty = true;
        }

        bool hasCorridorBoss = TryGetLivePointLocalCenter(_plan.CorridorBossCoord, out Vector2 corridorBossPos);
        if (hasCorridorBoss != _hasCorridorBossPos ||
            (hasCorridorBoss && !corridorBossPos.IsEqualApprox(_cachedCorridorBossPos)))
        {
            _hasCorridorBossPos = hasCorridorBoss;
            _cachedCorridorBossPos = corridorBossPos;
            dirty = true;
        }

        long fingerprint = ComputeStateFingerprint(out bool bridgeActive);
        _isA10BridgeActive = bridgeActive;
        if (fingerprint != _lastStateFingerprint)
        {
            _lastStateFingerprint = fingerprint;
            dirty = true;
        }

        _snapshotInitialized = true;
        if (dirty)
        {
            _tracksGeometryDirty = true;
            if (queueRedraw)
            {
                QueueRedraw();
                if (_stationsSibling != null &&
                    GodotObject.IsInstanceValid(_stationsSibling) &&
                    !_stationsSibling.IsQueuedForDeletion())
                {
                    _stationsSibling.QueueRedraw();
                }
            }
        }

        return dirty;
    }

    private long ComputeStateFingerprint(out bool a10BridgeActive)
    {
        unchecked
        {
            long hash = 17;
            IReadOnlyList<MapCoord> visited = GetVisitedMapCoords();
            hash = hash * 31 + visited.Count;
            if (visited.Count > 0)
            {
                MapCoord last = visited[visited.Count - 1];
                hash = hash * 31 + last.col;
                hash = hash * 31 + last.row;
            }

            foreach (MapCoord coord in _allTrackedStations)
            {
                int stateCode = _points.TryGetValue(coord, out NMapPoint? pt) && IsPointAlive(pt)
                    ? (int)pt.State
                    : -1;
                hash = hash * 31 + stateCode;
            }

            int railBossState = _points.TryGetValue(_plan.RailBossCoord, out NMapPoint? rb) && IsPointAlive(rb)
                ? (int)rb.State
                : -1;
            int corridorBossState = _points.TryGetValue(_plan.CorridorBossCoord, out NMapPoint? cb) && IsPointAlive(cb)
                ? (int)cb.State
                : -1;
            hash = hash * 31 + railBossState;
            hash = hash * 31 + corridorBossState;

            int defeatedBosses = JourneyRailwayPlan.GetBossesDefeatedInCurrentAct(_run);
            a10BridgeActive = JourneyRailwayPlan.IsA10SecondBossUnlocked(_run);
            hash = hash * 31 + defeatedBosses;
            hash = hash * 31 + (a10BridgeActive ? 1 : 0);
            return hash;
        }
    }

    private void DrawTracksLayer()
    {
        if (!_snapshotInitialized)
            RefreshSnapshotAndCheckDirty(forceRedraw: false, queueRedraw: false);

        if (_plan.Branches.Count == 0)
            return;

        if (_tracksGeometryDirty)
            RebuildCachedTrackGeometry();

        Color bgColor = ThingsJourney.JourneyMapBgColor;
        Color traveledInk = ThingsJourney.JourneyMapTraveledColor;

        if (_bakedBranches.Count > 0)
        {
            // Pass 1: Soft parchment halo knockout across ALL branches FIRST so branches never erase each other's
            // steel rails near junctions while cleanly knocking out Corridor dotted arrows at level crossings.
            for (int i = 0; i < _bakedBranches.Count; i++)
            {
                BakedBranchDrawData br = _bakedBranches[i];
                if (br.HaloPts.Length >= 2)
                    DrawPolylineColors(br.HaloPts, br.HaloCols, HaloWidth, antialiased: true);
            }

            // Pass 2: Perpendicular wooden sleepers (untraveled first, traveled on top for crisp junction hierarchy).
            for (int i = 0; i < _bakedBranches.Count; i++)
            {
                DrawSleeperCmds(_bakedBranches[i].UntraveledSleepers);
            }
            for (int i = 0; i < _bakedBranches.Count; i++)
            {
                DrawSleeperCmds(_bakedBranches[i].TraveledSleepers);
            }

            // Pass 3: Twin steel rails + gilded bronze inner glint (untraveled first, traveled on top).
            for (int i = 0; i < _bakedBranches.Count; i++)
            {
                DrawRailCmds(_bakedBranches[i].UntraveledRails, _bakedBranches[i].UntraveledTapered);
            }
            for (int i = 0; i < _bakedBranches.Count; i++)
            {
                DrawRailCmds(_bakedBranches[i].TraveledRails, _bakedBranches[i].TraveledTapered);
            }

            // Pass 4: Antique whistle-stop diamond ticks at every border-entry station (Mainline & Cross-Express).
            for (int i = 0; i < _bakedBranches.Count; i++)
            {
                BakedBranchDrawData br = _bakedBranches[i];
                if (!br.HasEntryStub)
                    continue;
                DrawStartStationWhistleStop(br.EntryPos, br.EntryTangent, br.EntryInk, br.EntryVisited);
            }
        }

        // Pass 5: A10 Twin-Boss celestial unlock bridge once Boss #1 is actually defeated (pre-finished).
        if (_isA10BridgeActive && _bridgeCacheValid)
        {
            DrawA10TwinBossBridge(bgColor, traveledInk);
        }
    }

    private void DrawStationsLayer()
    {
        if (_allTrackedStations.Length == 0)
            return;

        PopulateVisitedSet();
        if (!_borderEntriesBuilt)
        {
            _borderEntries.Clear();
            foreach (JourneyRailBranch branch in _plan.Branches)
            {
                if (branch.EntryEdgeSide != 0 && branch.Nodes.Count > 0)
                    _borderEntries.Add(branch.Nodes[0]);
            }
            _borderEntriesBuilt = true;
        }

        Color bgColor = ThingsJourney.JourneyMapBgColor;
        Color liftFill = bgColor.Lightened(0.04f);
        Color untraveledInk = ThingsJourney.JourneyMapUntraveledColor;
        Color traveledInk = ThingsJourney.JourneyMapTraveledColor;

        foreach (MapCoord coord in _allTrackedStations)
        {
            if (!TryGetLivePointLocalCenter(coord, out Vector2 pos))
                continue;

            bool isTraveled = _visitedSet.Contains(coord) || IsPointTraveled(coord);
            bool isTravelable = IsPointTravelable(coord);
            bool isActive = isTraveled || isTravelable;
            bool isEntry = _borderEntries.Contains(coord);
            bool isJunction = _plan.IsJunctionStation(coord);

            if (isJunction)
            {
                DrawGrandJunctionMedallion(pos, liftFill, bgColor, untraveledInk, traveledInk, isTraveled, isActive);
            }
            else
            {
                DrawStandardStationMedallion(pos, liftFill, bgColor, untraveledInk, traveledInk, isTraveled, isActive, isEntry);
            }
        }
    }

    private void DrawStandardStationMedallion(
        Vector2 pos,
        Color liftFill,
        Color bgColor,
        Color untraveledInk,
        Color traveledInk,
        bool isTraveled,
        bool isActive,
        bool isEntry)
    {
        // Gentle parchment fill lift inside the station ring so room icons remain crisp over rails.
        DrawDisc(pos, StationInnerRadius - 0.5f, new Color(liftFill, isActive ? 0.76f : 0.66f));

        Color ringInk = isActive ? traveledInk : untraveledInk;
        float innerAlpha = isActive ? 0.85f : 0.62f;
        float outerAlpha = isActive ? 0.68f : 0.48f;
        float innerWidth = isActive ? 1.85f : 1.6f;
        float outerWidth = isActive ? 1.25f : 1.15f;

        // Double-concentric antique cartographic station frame.
        DrawArc(pos, StationInnerRadius, 0f, Mathf.Tau, StationRingSegments, new Color(ringInk, innerAlpha), innerWidth, true);
        DrawArc(pos, StationOuterRadius, 0f, Mathf.Tau, StationRingSegments, new Color(ringInk, outerAlpha), outerWidth, true);

        // Subtle antique brass accent ring on visited stations.
        if (isTraveled)
        {
            DrawArc(
                pos,
                (StationInnerRadius + StationOuterRadius) * 0.5f,
                0f,
                Mathf.Tau,
                StationRingSegments,
                new Color(GildedBronzeGlint, 0.52f),
                1.0f,
                true);
        }

        // 4 cardinal compass-rivet pips around the outer ring.
        float rivetRadius = isActive ? 2.3f : 2.0f;
        Color rivetColor = new Color(ringInk, isActive ? 0.90f : 0.70f);
        for (int k = 0; k < 4; k++)
        {
            float angle = k * (Mathf.Pi * 0.5f);
            Vector2 pip = pos + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * StationOuterRadius;
            DrawSmallDot(pip, rivetRadius, rivetColor);
            if (isEntry || isTraveled)
            {
                DrawSmallDot(pip, 0.9f, new Color(isTraveled ? GildedBronzeGlint : bgColor, 0.92f));
            }
        }
    }

    private void DrawGrandJunctionMedallion(
        Vector2 pos,
        Color liftFill,
        Color bgColor,
        Color untraveledInk,
        Color traveledInk,
        bool isTraveled,
        bool isActive)
    {
        // Slightly fuller warm parchment lift cleanly separates converging tracks behind the room icon.
        DrawDisc(pos, JunctionInnerRadius - 0.5f, new Color(liftFill, isActive ? 0.84f : 0.74f));

        Color ringInk = isActive ? traveledInk : untraveledInk;
        float innerAlpha = isActive ? 0.92f : 0.72f;
        float outerAlpha = isActive ? 0.76f : 0.58f;
        float innerWidth = isActive ? 2.15f : 1.85f;
        float outerWidth = isActive ? 1.50f : 1.30f;

        // Ornate double-ring junction bezel.
        DrawArc(pos, JunctionInnerRadius, 0f, Mathf.Tau, JunctionRingSegments, new Color(ringInk, innerAlpha), innerWidth, true);
        DrawArc(pos, JunctionOuterRadius, 0f, Mathf.Tau, JunctionRingSegments, new Color(ringInk, outerAlpha), outerWidth, true);

        // Permanent subtle inner gilded brass band identifying this station as a Grand Junction.
        float brassAlpha = isTraveled ? 0.74f : (isActive ? 0.58f : 0.44f);
        DrawArc(
            pos,
            (JunctionInnerRadius + JunctionOuterRadius) * 0.5f,
            0f,
            Mathf.Tau,
            JunctionRingSegments,
            new Color(GildedBronzeGlint, brassAlpha),
            1.25f,
            true);

        // 8 compass/rivet ticks (4 cardinal major + 4 intercardinal minor) around the outer ring.
        Color tickColor = new Color(ringInk, isActive ? 0.92f : 0.76f);
        Color brassCore = new Color(isTraveled ? GildedBronzeGlint : bgColor.Lightened(0.06f), 0.94f);
        for (int k = 0; k < 8; k++)
        {
            float angle = k * (Mathf.Pi * 0.25f);
            bool cardinal = (k & 1) == 0;
            Vector2 dir = new(MathF.Cos(angle), MathF.Sin(angle));

            float tickInner = JunctionOuterRadius + 0.5f;
            float tickOuter = JunctionOuterRadius + (cardinal ? 5.2f : 3.4f);
            DrawLine(pos + dir * tickInner, pos + dir * tickOuter, tickColor, cardinal ? 1.55f : 1.15f, antialiased: true);

            Vector2 pip = pos + dir * JunctionOuterRadius;
            float pipRadius = cardinal ? (isActive ? 2.65f : 2.35f) : (isActive ? 2.0f : 1.75f);
            DrawSmallDot(pip, pipRadius, tickColor);
            if (cardinal)
            {
                DrawSmallDot(pip, 1.0f, brassCore);
            }
        }
    }

    private bool TryBuildBranchRenderData(
        JourneyRailBranch branch,
        int branchIndex,
        HashSet<MapCoord> visitedSet,
        HashSet<(MapCoord From, MapCoord To)> traveledEdges,
        bool hasRailBoss,
        Vector2 railBossPos,
        out BranchRenderData renderData)
    {
        renderData = default;
        var branchCoords = new List<MapCoord>(branch.Nodes.Count);
        var branchPos = new List<Vector2>(branch.Nodes.Count);
        for (int i = 0; i < branch.Nodes.Count; i++)
        {
            if (TryGetLivePointLocalCenter(branch.Nodes[i], out Vector2 pos))
            {
                branchCoords.Add(branch.Nodes[i]);
                branchPos.Add(pos);
            }
        }

        if (branchPos.Count == 0)
            return false;

        var rawPoints = new List<(Vector2 Pos, float Alpha, float Taper, bool IsTraveled)>(256);

        bool hasEntryStub = branch.EntryEdgeSide != 0;
        Vector2 entryTangent = Vector2.Up;

        // 1. Incoming parchment-border lead-in stub for border-entry branches (Mainline & Opposite-Margin Cross-Express).
        if (hasEntryStub)
        {
            Vector2 pStart = branchPos[0];
            Vector2 pSecond = branchPos.Count >= 2 ? branchPos[1] : pStart + new Vector2(0f, -166f);
            Vector2 firstLegDir = (pSecond - pStart).LengthSquared() > 1f
                ? (pSecond - pStart).Normalized()
                : Vector2.Up;

            int side = branch.EntryEdgeSide < 0 ? -1 : 1;
            float centerX = GetContainerCenterX();
            float rawEdgeX = pStart.X + side * MarginStubTargetExtent;
            float borderLimitX = centerX + side * ParchmentBorderHalfWidth;
            float edgeX = side < 0 ? MathF.Max(rawEdgeX, borderLimitX) : MathF.Min(rawEdgeX, borderLimitX);
            float dxAbs = MathF.Abs(edgeX - pStart.X);

            bool horizontalEntry = MathF.Abs(firstLegDir.X) > 0.72f;
            float dropY = horizontalEntry
                ? Mathf.Clamp(62f - dxAbs * 0.18f, 24f, 54f)
                : Mathf.Clamp(168f - dxAbs * 0.55f, 58f, 128f);

            Vector2 pEdge = new(edgeX, pStart.Y + dropY);
            Vector2 b0 = pEdge;
            Vector2 b1 = horizontalEntry
                ? pEdge + new Vector2(-side * MathF.Max(38f, dxAbs * 0.45f), -dropY * 0.25f)
                : pEdge + new Vector2(-side * MathF.Max(42f, dxAbs * 0.48f), -dropY * 0.14f);
            Vector2 b2 = horizontalEntry
                ? pStart - firstLegDir * MathF.Min(64f, dxAbs * 0.52f)
                : pStart - firstLegDir * MathF.Min(86f, dropY * 0.84f) + new Vector2(side * 20f, 0f);
            Vector2 b3 = pStart;

            bool stubTraveled = visitedSet.Contains(branchCoords[0]) || IsPointTraveled(branchCoords[0]);
            const int stubSteps = 18;
            for (int s = 0; s <= stubSteps; s++)
            {
                float u = (float)s / stubSteps;
                Vector2 pt = EvalCubicBezier(b0, b1, b2, b3, u);
                float fadeAlpha = SmoothStep(0f, 0.48f, u);
                rawPoints.Add((pt, fadeAlpha, 1f, stubTraveled));
            }

            Vector2 stubLeadInPoint = EvalCubicBezier(b0, b1, b2, b3, 0.74f);
            Vector2 rawStartTan = pStart - stubLeadInPoint;
            entryTangent = rawStartTan.LengthSquared() > 1e-4f ? rawStartTan.Normalized() : firstLegDir;
        }

        // 2. Assemble polyline vertices: all branch stations + optional Rail Boss approach stop point.
        var polyPts = new List<Vector2>(branchPos.Count + 1);
        polyPts.AddRange(branchPos);

        var edgeTraveled = new List<bool>(branchPos.Count);
        for (int i = 0; i < branchCoords.Count - 1; i++)
        {
            edgeTraveled.Add(traveledEdges.Contains((branchCoords[i], branchCoords[i + 1])));
        }

        bool hasBossApproach = false;
        if (branch.ConnectsToRailBoss && hasRailBoss)
        {
            Vector2 pTerm = branchPos[branchPos.Count - 1];
            Vector2 toBoss = railBossPos - pTerm;
            float distToBoss = toBoss.Length();
            if (distToBoss > BossStopRadius + 6f)
            {
                Vector2 bossDir = toBoss / distToBoss;
                polyPts.Add(railBossPos - bossDir * BossStopRadius);
                edgeTraveled.Add(traveledEdges.Contains((branchCoords[branchCoords.Count - 1], _plan.RailBossCoord)));
                hasBossApproach = true;
            }
        }

        // 3. Emit taut straight stretches + smooth quadratic Bezier corner fillets (filletRadius = min(28px, 0.36 * segLen)).
        if (polyPts.Count >= 2)
        {
            int vCount = polyPts.Count;
            Vector2[] filletStart = new Vector2[vCount];
            Vector2[] filletEnd = new Vector2[vCount];
            bool[] hasFillet = new bool[vCount];

            filletStart[0] = polyPts[0];
            filletEnd[0] = polyPts[0];
            filletStart[vCount - 1] = polyPts[vCount - 1];
            filletEnd[vCount - 1] = polyPts[vCount - 1];

            for (int k = 1; k < vCount - 1; k++)
            {
                Vector2 vIn = polyPts[k] - polyPts[k - 1];
                Vector2 vOut = polyPts[k + 1] - polyPts[k];
                float lenIn = vIn.Length();
                float lenOut = vOut.Length();
                if (lenIn < 1e-3f || lenOut < 1e-3f)
                {
                    filletStart[k] = polyPts[k];
                    filletEnd[k] = polyPts[k];
                    continue;
                }

                Vector2 dirIn = vIn / lenIn;
                Vector2 dirOut = vOut / lenOut;
                float radius = MathF.Min(CornerFilletMaxRadius, CornerFilletFraction * MathF.Min(lenIn, lenOut));
                filletStart[k] = polyPts[k] - dirIn * radius;
                filletEnd[k] = polyPts[k] + dirOut * radius;
                hasFillet[k] = radius > 1.5f;
            }

            if (rawPoints.Count == 0)
            {
                rawPoints.Add((polyPts[0], 1f, 1f, edgeTraveled[0]));
            }

            for (int seg = 0; seg < vCount - 1; seg++)
            {
                Vector2 segStart = filletEnd[seg];
                Vector2 segEnd = filletStart[seg + 1];
                bool isTraveled = edgeTraveled[seg];
                bool isBossSeg = hasBossApproach && seg == vCount - 2;

                float segLen = segStart.DistanceTo(segEnd);
                int steps = Math.Max(2, (int)MathF.Ceiling(segLen / StraightSampleSpacing));
                for (int s = 1; s <= steps; s++)
                {
                    float u = (float)s / steps;
                    Vector2 pt = segStart.Lerp(segEnd, u);
                    float alpha = 1f;
                    float taper = 1f;

                    if (isBossSeg)
                    {
                        float rem = segLen * (1f - u);
                        if (rem < BossTaperArcLength)
                        {
                            float tipFactor = rem / BossTaperArcLength;
                            alpha = Mathf.Lerp(0.16f, 1f, SmoothStep(0f, 1f, tipFactor));
                            taper = Mathf.Lerp(0.54f, 1f, tipFactor);
                        }
                    }

                    rawPoints.Add((pt, alpha, taper, isTraveled));
                }

                // Emit smooth quadratic Bezier corner fillet at intermediate vertex k = seg + 1.
                int k = seg + 1;
                if (k < vCount - 1 && hasFillet[k])
                {
                    bool nextTraveled = edgeTraveled[seg + 1];
                    for (int s = 1; s <= CornerFilletSteps; s++)
                    {
                        float t = (float)s / CornerFilletSteps;
                        Vector2 pt = EvalQuadBezier(filletStart[k], polyPts[k], filletEnd[k], t);
                        bool filletTraveled = t <= 0.5f ? isTraveled : nextTraveled;
                        rawPoints.Add((pt, 1f, 1f, filletTraveled));
                    }
                }
            }
        }

        // Convert raw polyline points to TrackSamples with smooth tangents, normals, and cumulative arc length.
        var samples = new List<TrackSample>(rawPoints.Count);
        float cumulativeArc = 0f;
        for (int i = 0; i < rawPoints.Count; i++)
        {
            if (i > 0)
            {
                float stepDist = rawPoints[i - 1].Pos.DistanceTo(rawPoints[i].Pos);
                if (stepDist < 1e-4f && i < rawPoints.Count - 1)
                    continue;
                cumulativeArc += stepDist;
            }

            Vector2 prev = rawPoints[Math.Max(0, i - 1)].Pos;
            Vector2 next = rawPoints[Math.Min(rawPoints.Count - 1, i + 1)].Pos;
            Vector2 tan = next - prev;
            if (tan.LengthSquared() < 1e-6f)
                tan = samples.Count > 0 ? samples[samples.Count - 1].Tangent : Vector2.Up;
            else
                tan = tan.Normalized();

            Vector2 normal = new(-tan.Y, tan.X);
            var item = rawPoints[i];
            samples.Add(new TrackSample(item.Pos, tan, normal, cumulativeArc, item.Alpha, item.Taper, item.IsTraveled));
        }

        renderData = new BranchRenderData(
            samples,
            branchIndex,
            hasEntryStub,
            branchCoords[0],
            branchPos[0],
            entryTangent);
        return samples.Count >= 2;
    }

    private void RebuildCachedTrackGeometry()
    {
        _tracksGeometryDirty = false;
        _bakedBranches.Clear();
        PopulateVisitedSet();
        PopulateTraveledEdgeSet();

        Color bgColor = ThingsJourney.JourneyMapBgColor;
        Color untraveledInk = ThingsJourney.JourneyMapUntraveledColor;
        Color traveledInk = ThingsJourney.JourneyMapTraveledColor;

        bool hasRailBoss = TryGetLivePointLocalCenter(_plan.RailBossCoord, out Vector2 railBossPos);
        for (int b = 0; b < _plan.Branches.Count; b++)
        {
            JourneyRailBranch branch = _plan.Branches[b];
            if (TryBuildBranchRenderData(
                    branch,
                    b,
                    _visitedSet,
                    _traveledEdges,
                    hasRailBoss,
                    railBossPos,
                    out BranchRenderData renderData) &&
                renderData.Samples.Count >= 2)
            {
                _bakedBranches.Add(BakeBranchDrawData(renderData, bgColor, untraveledInk, traveledInk));
            }
        }

        RebuildA10BridgeCache();
    }

    private BakedBranchDrawData BakeBranchDrawData(
        BranchRenderData renderData,
        Color bgColor,
        Color untraveledInk,
        Color traveledInk)
    {
        List<TrackSample> samples = renderData.Samples;
        var haloPts = new Vector2[samples.Count];
        var haloCols = new Color[samples.Count];
        for (int i = 0; i < samples.Count; i++)
        {
            haloPts[i] = samples[i].Position;
            haloCols[i] = new Color(bgColor, 0.58f * samples[i].Alpha * samples[i].Taper);
        }

        BakeSleepers(
            samples,
            renderData.BranchIndex,
            untraveledInk,
            traveledInk,
            out SleeperDrawCmd[] untraveledSleepers,
            out SleeperDrawCmd[] traveledSleepers);

        BakeTwinRails(
            samples,
            untraveledInk,
            traveledInk,
            out RailRunDrawCmd[] untraveledRails,
            out RailRunDrawCmd[] traveledRails,
            out TaperedRailDrawCmd[] untraveledTapered,
            out TaperedRailDrawCmd[] traveledTapered);

        bool entryVisited = renderData.HasEntryStub &&
                            (_visitedSet.Contains(renderData.EntryCoord) || IsPointTraveled(renderData.EntryCoord));
        Color entryInk = entryVisited ? traveledInk : untraveledInk;

        return new BakedBranchDrawData(
            haloPts,
            haloCols,
            untraveledSleepers,
            traveledSleepers,
            untraveledRails,
            traveledRails,
            untraveledTapered,
            traveledTapered,
            renderData.HasEntryStub,
            renderData.EntryPos,
            renderData.EntryTangent,
            entryInk,
            entryVisited);
    }

    private static void BakeSleepers(
        List<TrackSample> samples,
        int branchIndex,
        Color untraveledInk,
        Color traveledInk,
        out SleeperDrawCmd[] untraveledSleepers,
        out SleeperDrawCmd[] traveledSleepers)
    {
        float totalArc = samples[samples.Count - 1].ArcLength;
        if (totalArc < SleeperSpacing)
        {
            untraveledSleepers = [];
            traveledSleepers = [];
            return;
        }

        var untraveledList = new List<SleeperDrawCmd>();
        var traveledList = new List<SleeperDrawCmd>();

        int cursor = 0;
        int sleeperIndex = 0;
        int seedSalt = branchIndex * 997;
        for (float d = SleeperSpacing * 0.65f; d < totalArc - 4f; d += SleeperSpacing, sleeperIndex++)
        {
            while (cursor < samples.Count - 2 && samples[cursor + 1].ArcLength < d)
                cursor++;

            TrackSample a = samples[cursor];
            TrackSample b = samples[cursor + 1];
            float span = b.ArcLength - a.ArcLength;
            float frac = span > 1e-4f ? Mathf.Clamp((d - a.ArcLength) / span, 0f, 1f) : 0f;

            bool isTraveled = frac < 0.5f ? a.IsTraveled : b.IsTraveled;
            Vector2 pos = a.Position.Lerp(b.Position, frac);
            Vector2 tan = a.Tangent.Lerp(b.Tangent, frac);
            tan = tan.LengthSquared() > 1e-5f ? tan.Normalized() : a.Tangent;
            Vector2 norm = new(-tan.Y, tan.X);

            float alpha = Mathf.Lerp(a.Alpha, b.Alpha, frac);
            float taper = Mathf.Lerp(a.Taper, b.Taper, frac);
            if (alpha < 0.06f)
                continue;

            // Subtle deterministic hand-inked nuance per sleeper.
            float hashA = DeterministicSignedNoise((sleeperIndex + seedSalt) * 37 + 11);
            float hashB = DeterministicSignedNoise((sleeperIndex + seedSalt) * 73 + 29);
            float angleJitter = hashA * 0.026f;
            Vector2 sleeperDir = norm.Rotated(angleJitter);
            float halfLen = (SleeperLength * 0.5f + hashB * 0.65f) * taper;
            float width = (isTraveled ? 2.25f : 2.05f) * Mathf.Lerp(0.70f, 1f, taper);

            Color baseInk = isTraveled ? traveledInk : untraveledInk;
            Color col = new(baseInk, (isTraveled ? 0.90f : 0.78f) * alpha);
            var cmd = new SleeperDrawCmd(pos - sleeperDir * halfLen, pos + sleeperDir * halfLen, col, width);
            if (isTraveled)
                traveledList.Add(cmd);
            else
                untraveledList.Add(cmd);
        }

        untraveledSleepers = untraveledList.ToArray();
        traveledSleepers = traveledList.ToArray();
    }

    private static void BakeTwinRails(
        List<TrackSample> samples,
        Color untraveledInk,
        Color traveledInk,
        out RailRunDrawCmd[] untraveledRails,
        out RailRunDrawCmd[] traveledRails,
        out TaperedRailDrawCmd[] untraveledTapered,
        out TaperedRailDrawCmd[] traveledTapered)
    {
        var untraveledRunList = new List<RailRunDrawCmd>();
        var traveledRunList = new List<RailRunDrawCmd>();
        var untraveledTapList = new List<TaperedRailDrawCmd>();
        var traveledTapList = new List<TaperedRailDrawCmd>();

        int start = 0;
        while (start < samples.Count - 1)
        {
            bool runTraveled = samples[start].IsTraveled;
            bool runTapered = samples[start].Taper < 0.999f || samples[start + 1].Taper < 0.999f;

            if (runTapered)
            {
                TaperedRailDrawCmd tapCmd = BakeTaperedRailSegment(samples[start], samples[start + 1], untraveledInk, traveledInk);
                if (tapCmd.IsTraveled)
                    traveledTapList.Add(tapCmd);
                else
                    untraveledTapList.Add(tapCmd);
                start++;
                continue;
            }

            int end = start + 1;
            while (end < samples.Count - 1 &&
                   samples[end].IsTraveled == runTraveled &&
                   samples[end].Taper >= 0.999f &&
                   samples[end + 1].Taper >= 0.999f)
            {
                end++;
            }

            int count = end - start + 1;
            if (count >= 2)
            {
                var leftPts = new Vector2[count];
                var rightPts = new Vector2[count];
                var railCols = new Color[count];

                Color ink = runTraveled ? traveledInk : untraveledInk;
                float railAlpha = runTraveled ? 0.96f : 0.88f;
                float railWidth = runTraveled ? 2.5f : 2.1f;

                for (int i = 0; i < count; i++)
                {
                    TrackSample s = samples[start + i];
                    leftPts[i] = s.Position - s.Normal * RailHalfGauge;
                    rightPts[i] = s.Position + s.Normal * RailHalfGauge;
                    railCols[i] = new Color(ink, railAlpha * s.Alpha);
                }

                Vector2[]? leftGlint = null;
                Vector2[]? rightGlint = null;
                Color[]? glintCols = null;
                if (runTraveled)
                {
                    leftGlint = new Vector2[count];
                    rightGlint = new Vector2[count];
                    glintCols = new Color[count];
                    for (int i = 0; i < count; i++)
                    {
                        TrackSample s = samples[start + i];
                        leftGlint[i] = s.Position - s.Normal * GlintHalfGauge;
                        rightGlint[i] = s.Position + s.Normal * GlintHalfGauge;
                        glintCols[i] = new Color(GildedBronzeGlint, 0.66f * s.Alpha);
                    }
                }

                var runCmd = new RailRunDrawCmd(
                    leftPts,
                    rightPts,
                    railCols,
                    railWidth,
                    runTraveled,
                    leftGlint,
                    rightGlint,
                    glintCols);
                if (runTraveled)
                    traveledRunList.Add(runCmd);
                else
                    untraveledRunList.Add(runCmd);
            }

            start = end;
        }

        untraveledRails = untraveledRunList.ToArray();
        traveledRails = traveledRunList.ToArray();
        untraveledTapered = untraveledTapList.ToArray();
        traveledTapered = traveledTapList.ToArray();
    }

    private static TaperedRailDrawCmd BakeTaperedRailSegment(
        TrackSample a,
        TrackSample b,
        Color untraveledInk,
        Color traveledInk)
    {
        bool isTraveled = a.IsTraveled || b.IsTraveled;
        Color ink = isTraveled ? traveledInk : untraveledInk;
        float avgAlpha = (a.Alpha + b.Alpha) * 0.5f;
        float avgTaper = (a.Taper + b.Taper) * 0.5f;
        float railWidth = (isTraveled ? 2.5f : 2.1f) * avgTaper;
        Color railCol = new(ink, (isTraveled ? 0.96f : 0.88f) * avgAlpha);

        float gaugeA = RailHalfGauge * Mathf.Lerp(0.88f, 1f, a.Taper);
        float gaugeB = RailHalfGauge * Mathf.Lerp(0.88f, 1f, b.Taper);
        Vector2 leftA = a.Position - a.Normal * gaugeA;
        Vector2 leftB = b.Position - b.Normal * gaugeB;
        Vector2 rightA = a.Position + a.Normal * gaugeA;
        Vector2 rightB = b.Position + b.Normal * gaugeB;

        if (!isTraveled)
        {
            return new TaperedRailDrawCmd(
                leftA, leftB, rightA, rightB, railCol, railWidth, false,
                Vector2.Zero, Vector2.Zero, Vector2.Zero, Vector2.Zero, Colors.Transparent, 0f);
        }

        Color glintCol = new(GildedBronzeGlint, 0.62f * avgAlpha);
        float gA = GlintHalfGauge * Mathf.Lerp(0.88f, 1f, a.Taper);
        float gB = GlintHalfGauge * Mathf.Lerp(0.88f, 1f, b.Taper);
        return new TaperedRailDrawCmd(
            leftA,
            leftB,
            rightA,
            rightB,
            railCol,
            railWidth,
            true,
            a.Position - a.Normal * gA,
            b.Position - b.Normal * gB,
            a.Position + a.Normal * gA,
            b.Position + b.Normal * gB,
            glintCol,
            1.05f * avgTaper);
    }

    private void DrawSleeperCmds(SleeperDrawCmd[] sleepers)
    {
        for (int i = 0; i < sleepers.Length; i++)
        {
            SleeperDrawCmd s = sleepers[i];
            DrawLine(s.Start, s.End, s.Color, s.Width, antialiased: true);
        }
    }

    private void DrawRailCmds(RailRunDrawCmd[] runs, TaperedRailDrawCmd[] tapered)
    {
        for (int i = 0; i < runs.Length; i++)
        {
            RailRunDrawCmd r = runs[i];
            DrawPolylineColors(r.LeftPts, r.Cols, r.RailWidth, antialiased: true);
            DrawPolylineColors(r.RightPts, r.Cols, r.RailWidth, antialiased: true);
            if (r.IsTraveled && r.LeftGlint != null && r.RightGlint != null && r.GlintCols != null)
            {
                DrawPolylineColors(r.LeftGlint, r.GlintCols, 1.15f, antialiased: true);
                DrawPolylineColors(r.RightGlint, r.GlintCols, 1.15f, antialiased: true);
            }
        }

        for (int i = 0; i < tapered.Length; i++)
        {
            TaperedRailDrawCmd t = tapered[i];
            DrawLine(t.LeftA, t.LeftB, t.RailColor, t.RailWidth, antialiased: true);
            DrawLine(t.RightA, t.RightB, t.RailColor, t.RailWidth, antialiased: true);
            if (t.IsTraveled)
            {
                DrawLine(t.GlintLeftA, t.GlintLeftB, t.GlintColor, t.GlintWidth, antialiased: true);
                DrawLine(t.GlintRightA, t.GlintRightB, t.GlintColor, t.GlintWidth, antialiased: true);
            }
        }
    }

    private void DrawStartStationWhistleStop(Vector2 stationCenter, Vector2 entryTangent, Color ink, bool visited)
    {
        Vector2 tan = entryTangent.LengthSquared() > 1e-4f ? entryTangent.Normalized() : Vector2.Up;
        Vector2 perp = new(-tan.Y, tan.X);

        Color tickColor = new(ink, visited ? 0.88f : 0.72f);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 dir = perp * sign;
            Vector2 tickInner = stationCenter + dir * (StationOuterRadius + 2.5f);
            Vector2 tickOuter = stationCenter + dir * (StationOuterRadius + 7.5f);
            DrawLine(tickInner, tickOuter, tickColor, 1.5f, antialiased: true);

            Vector2 diamondCenter = stationCenter + dir * (StationOuterRadius + 11.5f);
            DrawDiamond(diamondCenter, tan, dir, 4.4f, 3.0f, tickColor);
            if (visited)
            {
                DrawSmallDot(diamondCenter, 1.2f, new Color(GildedBronzeGlint, 0.92f));
            }
        }
    }

    private void RebuildA10BridgeCache()
    {
        _bridgeCacheValid = false;
        _bridgeDashes.Clear();
        if (!_isA10BridgeActive)
            return;

        if (!TryGetLivePointLocalCenter(_plan.CorridorBossCoord, out _) ||
            !TryGetLivePointLocalCenter(_plan.RailBossCoord, out _))
            return;

        bool corridorDefeated = _visitedSet.Contains(_plan.CorridorBossCoord) || IsPointTraveled(_plan.CorridorBossCoord);
        bool railDefeated = _visitedSet.Contains(_plan.RailBossCoord) || IsPointTraveled(_plan.RailBossCoord);
        if (corridorDefeated == railDefeated)
            return;

        MapCoord defeatedCoord = corridorDefeated ? _plan.CorridorBossCoord : _plan.RailBossCoord;
        MapCoord targetCoord = JourneyRailwayPlan.GetOtherBossPoint(_map, defeatedCoord)?.coord
            ?? (corridorDefeated ? _plan.RailBossCoord : _plan.CorridorBossCoord);

        if (!TryGetLivePointLocalCenter(defeatedCoord, out Vector2 fromBoss) ||
            !TryGetLivePointLocalCenter(targetCoord, out Vector2 toBoss))
            return;

        Vector2 chord = toBoss - fromBoss;
        float dist = chord.Length();
        if (dist <= BossBridgeClearance * 2f + 24f)
            return;

        Vector2 chordDir = chord / dist;
        Vector2 startPt = fromBoss + chordDir * BossBridgeClearance;
        Vector2 endPt = toBoss - chordDir * BossBridgeClearance;
        Vector2 mid = (startPt + endPt) * 0.5f + new Vector2(0f, 34f);

        Span<float> arcLengths = stackalloc float[BridgeArcSamples + 1];
        for (int i = 0; i <= BridgeArcSamples; i++)
        {
            float t = (float)i / BridgeArcSamples;
            _bridgeCurvePts[i] = EvalQuadBezier(startPt, mid, endPt, t);
            arcLengths[i] = i > 0 ? arcLengths[i - 1] + _bridgeCurvePts[i - 1].DistanceTo(_bridgeCurvePts[i]) : 0f;
        }

        for (int i = 0; i <= BridgeArcSamples; i++)
        {
            Vector2 prev = _bridgeCurvePts[Math.Max(0, i - 1)];
            Vector2 next = _bridgeCurvePts[Math.Min(BridgeArcSamples, i + 1)];
            Vector2 tan = (next - prev).LengthSquared() > 1e-4f ? (next - prev).Normalized() : chordDir;
            Vector2 norm = new(-tan.Y, tan.X);
            _bridgeUpperGuide[i] = _bridgeCurvePts[i] - norm * 4.4f;
            _bridgeLowerGuide[i] = _bridgeCurvePts[i] + norm * 4.4f;
        }

        float totalLen = arcLengths[BridgeArcSamples];
        const float dashLen = 12f;
        const float gapLen = 10f;
        float stride = dashLen + gapLen;
        float[] arcLengthsArr = arcLengths.ToArray();
        for (float s = 4f; s < totalLen - 16f; s += stride)
        {
            float sEnd = MathF.Min(s + dashLen, totalLen - 14f);
            Vector2 pA = SamplePolylineAtArc(_bridgeCurvePts, arcLengthsArr, s);
            Vector2 pB = SamplePolylineAtArc(_bridgeCurvePts, arcLengthsArr, sEnd);

            float pipArc = sEnd + gapLen * 0.5f;
            bool hasPip = pipArc < totalLen - 15f;
            Vector2 pipPos = Vector2.Zero;
            Vector2 pipTan = chordDir;
            Vector2 pipNorm = new(-chordDir.Y, chordDir.X);
            if (hasPip)
            {
                pipPos = SamplePolylineAtArc(_bridgeCurvePts, arcLengthsArr, pipArc);
                pipTan = (pB - pA).LengthSquared() > 1e-4f ? (pB - pA).Normalized() : chordDir;
                pipNorm = new(-pipTan.Y, pipTan.X);
            }

            _bridgeDashes.Add(new BridgeDashData(pA, pB, hasPip, pipPos, pipTan, pipNorm));
        }

        Vector2 endTan = (_bridgeCurvePts[BridgeArcSamples] - _bridgeCurvePts[BridgeArcSamples - 2]).Normalized();
        Vector2 endNorm = new(-endTan.Y, endTan.X);
        _bridgeFromBoss = fromBoss;
        _bridgeToBoss = toBoss;
        _bridgeEndTip = endPt + endTan * 4f;
        _bridgeWingL = _bridgeEndTip - endTan * 12f + endNorm * 8.5f;
        _bridgeWingR = _bridgeEndTip - endTan * 12f - endNorm * 8.5f;
        _bridgeCacheValid = true;
    }

    private void DrawA10TwinBossBridge(Color bgColor, Color traveledInk)
    {
        float sinWave = MathF.Sin(_bridgePulseTime * 2.4f);
        float pulse = 0.85f + 0.15f * sinWave;

        // Soft parchment + pulsing celestial gold halo beneath the bridge.
        DrawPolyline(_bridgeCurvePts, new Color(bgColor, 0.52f), 15f, antialiased: true);
        DrawPolyline(_bridgeCurvePts, new Color(CelestialGoldHalo, 0.30f * pulse), 9.5f, antialiased: true);

        // Twin hairline cartographic ink guide rails flanking the celestial dashes.
        Color guideColor = new(traveledInk, 0.44f * pulse);
        DrawPolyline(_bridgeUpperGuide, guideColor, 1.15f, antialiased: true);
        DrawPolyline(_bridgeLowerGuide, guideColor, 1.15f, antialiased: true);

        // Crisp alternating celestial gold dashes + tiny diamond pips along the arc.
        Color dashColor = new(CelestialGoldDash, 0.94f * pulse);
        Color dashHiColor = new(CelestialMoonHighlight, 0.55f * pulse);
        Color pipColor = new(CelestialGoldDash, 0.90f * pulse);
        for (int i = 0; i < _bridgeDashes.Count; i++)
        {
            BridgeDashData d = _bridgeDashes[i];
            DrawLine(d.A, d.B, dashColor, 2.5f, antialiased: true);
            DrawLine(d.A, d.B, dashHiColor, 1.0f, antialiased: true);
            if (d.HasPip)
            {
                DrawDiamond(d.PipPos, d.PipTan, d.PipNorm, 3.2f, 2.4f, pipColor);
            }
        }

        // Subtle defeated cartographic ring at Boss #1 so cleared vs newly unlocked Boss #2 read distinctly
        // (vanilla NBossMapPoint shades both Traveled and Travelable in the same MapTraveledColor ink).
        DrawArc(_bridgeFromBoss, BossBridgeClearance - 10f, 0f, MathF.Tau, 40, new Color(traveledInk, 0.24f), 2.0f, antialiased: true);

        // Pulsing celestial gold unlock halo framing the newly unlocked adjacent Boss #2.
        float haloRadius = BossBridgeClearance - 4f + 3.5f * sinWave;
        DrawArc(_bridgeToBoss, haloRadius, 0f, MathF.Tau, 48, new Color(CelestialGoldHalo, 0.34f * pulse), 7.5f, antialiased: true);
        DrawArc(_bridgeToBoss, haloRadius, 0f, MathF.Tau, 48, new Color(CelestialGoldDash, 0.82f * pulse), 2.2f, antialiased: true);
        DrawArc(_bridgeToBoss, haloRadius - 5f, 0f, MathF.Tau, 48, new Color(CelestialMoonHighlight, 0.42f * pulse), 1.0f, antialiased: true);

        // Crisp directional chevron pointing into the newly unlocked opposite Boss.
        Color chevronInk = new(traveledInk, 0.92f);
        Color chevronGold = new(CelestialGoldDash, 0.96f * pulse);
        DrawLine(_bridgeWingL, _bridgeEndTip, chevronInk, 3.6f, antialiased: true);
        DrawLine(_bridgeWingR, _bridgeEndTip, chevronInk, 3.6f, antialiased: true);
        DrawLine(_bridgeWingL, _bridgeEndTip, chevronGold, 2.0f, antialiased: true);
        DrawLine(_bridgeWingR, _bridgeEndTip, chevronGold, 2.0f, antialiased: true);
    }

    private void DrawDiamond(Vector2 center, Vector2 axisA, Vector2 axisB, float halfA, float halfB, Color color)
    {
        _diamondVerts[0] = center + axisA * halfA;
        _diamondVerts[1] = center + axisB * halfB;
        _diamondVerts[2] = center - axisA * halfA;
        _diamondVerts[3] = center - axisB * halfB;
        DrawColoredPolygon(_diamondVerts, color);
    }

    private void DrawSmallDot(Vector2 center, float radius, Color color)
    {
        if (radius <= 0f)
            return;
        for (int i = 0; i < SmallDotSides; i++)
            _smallDotVerts[i] = center + UnitSmallDot[i] * radius;
        DrawColoredPolygon(_smallDotVerts, color);
    }

    private void DrawDisc(Vector2 center, float radius, Color color)
    {
        if (radius <= 0f)
            return;
        for (int i = 0; i < MedallionFillSides; i++)
            _medallionFillVerts[i] = center + UnitMedallionFill[i] * radius;
        DrawColoredPolygon(_medallionFillVerts, color);
    }

    private static Vector2[] BuildUnitRing(int sides)
    {
        var ring = new Vector2[sides];
        float step = Mathf.Tau / sides;
        for (int i = 0; i < sides; i++)
        {
            float angle = i * step;
            ring[i] = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        }
        return ring;
    }

    private IReadOnlyList<MapCoord> GetVisitedMapCoords() =>
        _run is RunState concrete ? concrete.VisitedMapCoords : Array.Empty<MapCoord>();

    private void PopulateVisitedSet()
    {
        _visitedSet.Clear();
        IReadOnlyList<MapCoord> visited = GetVisitedMapCoords();
        for (int i = 0; i < visited.Count; i++)
            _visitedSet.Add(visited[i]);
    }

    private void PopulateTraveledEdgeSet()
    {
        _traveledEdges.Clear();
        IReadOnlyList<MapCoord> visited = GetVisitedMapCoords();
        for (int i = 0; i < visited.Count - 1; i++)
            _traveledEdges.Add((visited[i], visited[i + 1]));
    }

    private bool IsPointTraveled(MapCoord coord) =>
        _points.TryGetValue(coord, out NMapPoint? point) && IsPointAlive(point) && point.State == MapPointState.Traveled;

    private bool IsPointTravelable(MapCoord coord) =>
        _points.TryGetValue(coord, out NMapPoint? point) && IsPointAlive(point) && point.State == MapPointState.Travelable;

    private bool TryGetLivePointLocalCenter(MapCoord coord, out Vector2 localCenter)
    {
        if (!_points.TryGetValue(coord, out NMapPoint? point) || !IsPointAlive(point))
        {
            localCenter = Vector2.Zero;
            return false;
        }

        Vector2 pivot = point.PivotOffset != Vector2.Zero ? point.PivotOffset : point.Size * 0.5f;
        if (IsInsideTree() && point.IsInsideTree())
            localCenter = ToLocal(point.GetGlobalTransform() * pivot);
        else
            localCenter = point.Position + pivot;
        return true;
    }

    private float GetContainerCenterX()
    {
        if (GetParent() is Control parent && parent.Size.X > 1f)
            return parent.Size.X * 0.5f;
        return 960f;
    }

    private static bool IsPointAlive([NotNullWhen(true)] NMapPoint? point) =>
        point != null && GodotObject.IsInstanceValid(point) && !point.IsQueuedForDeletion();

    private static Vector2 EvalCubicBezier(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float u = 1f - t;
        return (u * u * u) * p0 + (3f * u * u * t) * p1 + (3f * u * t * t) * p2 + (t * t * t) * p3;
    }

    private static Vector2 EvalQuadBezier(Vector2 p0, Vector2 p1, Vector2 p2, float t)
    {
        float u = 1f - t;
        return (u * u) * p0 + (2f * u * t) * p1 + (t * t) * p2;
    }

    private static Vector2 SamplePolylineAtArc(Vector2[] pts, float[] arcLengths, float targetArc)
    {
        if (pts.Length == 0)
            return Vector2.Zero;
        if (targetArc <= arcLengths[0])
            return pts[0];
        int last = pts.Length - 1;
        if (targetArc >= arcLengths[last])
            return pts[last];

        for (int i = 0; i < last; i++)
        {
            if (arcLengths[i + 1] >= targetArc)
            {
                float span = arcLengths[i + 1] - arcLengths[i];
                float f = span > 1e-4f ? (targetArc - arcLengths[i]) / span : 0f;
                return pts[i].Lerp(pts[i + 1], f);
            }
        }

        return pts[last];
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp((x - edge0) / MathF.Max(1e-5f, edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float DeterministicSignedNoise(int seed)
    {
        unchecked
        {
            uint x = (uint)seed;
            x ^= x >> 16;
            x *= 0x7FEB352Du;
            x ^= x >> 15;
            x *= 0x846CA68Bu;
            x ^= x >> 16;
            return (x & 0xFFFFu) / 32767.5f - 1f;
        }
    }
}
