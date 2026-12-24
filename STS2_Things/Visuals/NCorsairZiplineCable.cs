using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Encounters;
using STS2_Things.Hooks;
using STS2_Things.Monsters;
using STS2_Things.Platform;

namespace STS2_Things.Visuals;

/// <summary>
/// Combat-room visual &amp; depth controller for <see cref="ThingsCorsairGalleonEncounter"/> (铁帆海盗船).
/// - Maintains strict relative Z-order inside <c>SceneContainer</c> (<c>-10</c>, <c>ZAsRelative = true</c>,
///   so vanilla <c>AllyContainer</c> players and landed bots share native <c>-10</c> depth, strictly
///   below <c>CombatVfxContainer</c> (<c>-9</c>), <c>Foreground</c> (<c>-7</c>), and <c>NCombatUi</c> (<c>0</c>):
///   * <c>NJourneyTrainBackground/Layer_00</c> (<c>OceanBackdrop</c> + <c>TrainInteriorPlate</c>): <c>ZIndex = -8</c> (effective <c>-18</c>)
///   * <c>shipNode</c>: <c>ZIndex = -7</c> (effective <c>-17</c>; its <c>%HealthBar</c> &amp; <c>%Intents</c> elevated by <c>+7</c> to <c>-10</c>)
///   * Clipped ruined sill &amp; right steel-rib occluder (<c>x = 740..1920, y = 0..605</c>): <c>ZIndex = -6</c> (effective <c>-16</c>, behind all players!)
///   * Back atmosphere (<c>BrassLampGlows</c>, <c>TrainTyndallRaysBack</c>, <c>CoastalDustMotesBack</c>): <c>Layer_00 + 3</c> (effective <c>-15</c>, eliminates sill vertical seam)
///   * <c>zipline_a</c> / <c>zipline_b</c> anchors: <c>ZIndex = -4</c> (effective <c>-14</c>)
///   * <see cref="NCorsairZiplineCable"/> braided hemp cables &amp; friction sparks: <c>ZIndex = -3</c> (effective <c>-13</c>)
///   * Actively zip-lining pirate bots: <c>ZIndex = -2</c> (effective <c>-12</c>)
///   * Player &amp; landed-bot floor cast shadows: <c>-1</c> (effective <c>-11</c>)
///   * Players (<c>AllyContainer</c>, unmodified) &amp; landed pirate bots: <c>ZIndex = 0</c> (effective <c>-10</c>), bots Y-sorted ascending via <c>MoveChild</c>
/// - Dynamically tracks Spine bones <c>pulley_aft</c>/<c>pulley_fore</c> on the ship, <c>cable_ring</c>
///   on each anchor, and <c>trolley_hook</c> on sliding bots (using Spine-Godot's native Y-down
///   <c>GetGlobalBoneTransform</c>, falling back to <c>get_world_x/get_world_y</c> in Godot Y-down space
///   and measured pixel offsets when unavailable).
/// - Pure <c>_Draw()</c> lineless matte-gouache rendering, zero RNG consumption, headless-safe,
///   with permanent whip-recoil sever animations and deterministic preview stepping.
/// </summary>
public partial class NCorsairZiplineCable : Node2D
{
    public const int LaneCount = 2;
    public const int BackgroundLayerZIndex = -8;
    public const int ShipZIndex = -7;
    public const int SillOccluderZIndex = -6;
    public const int BackAtmosphereRelativeZIndex = 3;
    public const int AnchorZIndex = -4;
    public const int CableZIndex = -3;
    public const int SlidingBotZIndex = -2;
    public const int LandedBotZIndex = 0;
    public const int ShipUiZIndex = 7;

    public const float SnapDurationSeconds = 0.55f;
    public const float SnapSplitT = 0.52f;
    public const float DefaultLoadDip = 18f;
    public const float LaneASag = 10f;
    public const float LaneBSag = 14f;

    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;
    private const float SillCropMinX = 740f;
    private const float SillCropMaxY = 605f;
    // Expands seamlessly down to y=920 only while the galleon is sinking (dead) so the descending hull
    // disappears cleanly behind the mahogany sill & wall without affecting live bot floor shadows.
    private const float SillCropSinkingMaxY = 920f;
    private const int CableSegments = 40;
    private const float DanglingStumpLength = 58f;

    // Lineless matte-gouache braided hemp cable palette matching V2 anchor spools
    private static readonly Color CableShadow = new(68f / 255f, 56f / 255f, 42f / 255f, 225f / 255f);
    private static readonly Color CableBody = new(146f / 255f, 128f / 255f, 96f / 255f, 1f);
    private static readonly Color CableNotch = new(104f / 255f, 88f / 255f, 62f / 255f, 165f / 255f);
    private static readonly Color CableHighlight = new(186f / 255f, 168f / 255f, 128f / 255f, 210f / 255f);
    private static readonly Color HempFrayPale = new(202f / 255f, 184f / 255f, 146f / 255f, 0.92f);
    private static readonly Color SparkGold = new(252f / 255f, 224f / 255f, 126f / 255f, 0.96f);
    private static readonly Color SparkAmber = new(242f / 255f, 168f / 255f, 58f / 255f, 0.92f);
    private static readonly Color SparkCore = new(1f, 244f / 255f, 206f / 255f, 0.95f);

    // Fallback offsets matching exact V2 player-scale Spine 4.2 rest-pose tracker bones (Godot Y-down)
    private static readonly Vector2 FallbackPulleyAOffset = new(-124.10f, -261.35f);
    private static readonly Vector2 FallbackPulleyBOffset = new(92.31f, -255.54f);
    private static readonly Vector2 FallbackRingAOffset = new(3.14f, -153.85f);
    private static readonly Vector2 FallbackRingBOffset = new(3.14f, -153.85f);
    private static readonly Vector2 FallbackTrolleyHookOffset = new(0f, -216f);
    private static readonly Vector2[] FallbackCannonMuzzleOffsets =
    [
        new(-92.31f, -62.97f),
        new(-13.45f, -60.83f),
        new(81.31f, -64.19f),
    ];

    private static readonly StringName MethodFindBone = "find_bone";
    private static readonly StringName MethodGetWorldX = "get_world_x";
    private static readonly StringName MethodGetWorldY = "get_world_y";

    private sealed class RiderState
    {
        public required int Lane;
        public required NCreature BotNode;
        public float Progress;
        public float LoadDip;
    }

    private sealed class LaneState
    {
        public bool Snapped;
        public float SnapAge;
        public Vector2 FrozenAnchorGlobal;
        public bool HasFrozenAnchor;
        public Vector2 SnapSplitGlobal;
        public float TwangAge = 99f;
        public float TwangAmp;
        public float TwangOriginT = 0.85f;
    }

    private static NCorsairZiplineCable? _active;
    private const string InteriorLightingLowPerfShaderPath = "res://shaders/backgrounds/train_interior_lighting_lowperf.gdshader";
    private static Shader? _sharedSillLightShader;
    private static readonly StringName ParamTimeSec = new("time_sec");
    private static readonly StringName ParamTravelOffset = new("travel_offset");
    private static readonly StringName[] StaticSillShaderParams =
    [
        new("window_mask"),
        new("motion_direction"),
        new("pole_spacing"),
        new("horizon_y"),
        new("floor_light_slope_x"),
        new("floor_light_strength"),
        new("ruined_vista"),
        new("sconce_y"),
        new("sconce_glow_strength"),
        new("sconce_xs_a"),
        new("sconce_xs_b"),
        new("forest_theme"),
        new("emerald_forest_theme"),
        new("parallel_train_glow"),
        new("forest_canopy_tex"),
        new("stone_arch_tex"),
        new("plate_uv_y_range"),
    ];
    private static readonly float[] FraySpreads = [-0.46f, 0.04f, 0.50f];
    private static readonly float[] FrayLengths = [11f, 14f, 10f];

    private readonly LaneState[] _lanes = [new LaneState(), new LaneState()];
    private readonly List<RiderState> _riders = new(4);
    private readonly List<NCreature> _sortScratch = new(16);
    private readonly Vector2[] _drawPts = new Vector2[CableSegments + 1];
    private readonly Vector2[] _drawShadowPts = new Vector2[CableSegments + 1];
    private readonly Vector2[] _drawHiPts = new Vector2[CableSegments + 1];
    private readonly Vector2[]?[] _slicePtsCache = new Vector2[CableSegments + 2][];
    private readonly Vector2[]?[] _sliceShadowCache = new Vector2[CableSegments + 2][];
    private readonly Vector2[]?[] _sliceHiCache = new Vector2[CableSegments + 2][];
    private readonly Vector2[] _sliverQuad = new Vector2[4];

    private Creature? _shipCreature;
    private NCreature? _shipNode;
    private NCreature? _elevatedShipRef;
    private CanvasItem? _cachedShipHpCanvas;
    private CanvasItem? _cachedShipIntentCanvas;
    private readonly NCreature?[] _anchorNodes = new NCreature?[LaneCount];
    private NJourneyTrainBackground? _backgroundOverride;
    private NJourneyTrainBackground? _cachedBg;
    private NJourneyTrainBackground? _depthConfiguredBg;
    private bool _windowDepthSafe;
    private bool _shipUiElevatedByCorsair;
    private Control? _sillClip;
    private TextureRect? _sillTexRect;
    private ShaderMaterial? _sillLightMat;
    private ShaderMaterial? _syncedSillPlateMat;
    private Shader? _syncedSillPlateShader;
    private NJourneyTrainBackground.TrainDamagePreset _lastSillPreset = (NJourneyTrainBackground.TrainDamagePreset)(-1);
    private NJourneyTrainBackground.TrainBackdropTheme _lastSillTheme = (NJourneyTrainBackground.TrainBackdropTheme)(-1);
    private float _lastSillTimeSec = float.NaN;
    private float _lastSillTravelOffset = float.NaN;
    private bool _sillLayoutInitialized;
    private bool _lastSillVisible;
    private Texture2D? _lastSillTexture;
    private float _lastSillEffectiveMaxY = float.NaN;
    private Vector2 _lastSillPlateSize;
    private Transform2D _lastSillPlateInContainer;
    private Color _lastSillModulate;
    private Color _lastSillSelfModulate;
    private TextureRect.ExpandModeEnum _lastSillExpandMode;
    private TextureRect.StretchModeEnum _lastSillStretchMode;
    private bool _lastSillFlipH;
    private bool _lastSillFlipV;
    private float _time;
    private bool _redrawDirty = true;
    private bool _exiting;

    /// <summary>When true (preview/GIF capture only), <c>_Process</c> skips auto time advance so caller steps exact dt.</summary>
    public bool ManualStepOnly { get; set; }

    public static NCorsairZiplineCable? Active =>
        _active != null && GodotObject.IsInstanceValid(_active) && _active.IsInsideTree()
            ? _active
            : null;

    public static NCorsairZiplineCable? EnsureAttached(Creature ship)
    {
        NCreature? shipNode = Sts2VersionSeam.GetCreatureNode(ship)
            ?? (TestMode.IsOff ? ship.GetCreatureNode() : null);
        if (shipNode == null || !GodotObject.IsInstanceValid(shipNode) || !shipNode.IsInsideTree())
            return null;

        Node? container = shipNode.GetParent();
        if (container == null || !GodotObject.IsInstanceValid(container))
            return null;

        NCorsairZiplineCable? controller = EnsureAttachedToContainer(container, shipNode);
        if (controller != null)
        {
            controller._shipCreature = ship;
            controller.RefreshCreatureBindings();
            controller.SyncSillOccluder();
            controller.EnforceCombatZOrder();
            controller.QueueRedraw();
        }

        return controller;
    }

    /// <summary>
    /// Attaches or updates the zip-line controller inside <paramref name="container"/> (live
    /// <c>EnemyContainer</c> or a standalone offscreen preview container).
    /// </summary>
    public static NCorsairZiplineCable? EnsureAttachedToContainer(
        Node container,
        NCreature? shipNode,
        NCreature? anchorANode = null,
        NCreature? anchorBNode = null,
        NJourneyTrainBackground? background = null)
    {
        if (container == null || !GodotObject.IsInstanceValid(container))
            return null;

        NCorsairZiplineCable? existing = container.GetNodeOrNull<NCorsairZiplineCable>("ThingsCorsairZiplineCable");
        if (existing != null && GodotObject.IsInstanceValid(existing) && !existing._exiting)
        {
            if (shipNode != null)
                existing._shipNode = shipNode;
            if (anchorANode != null)
                existing._anchorNodes[0] = anchorANode;
            if (anchorBNode != null)
                existing._anchorNodes[1] = anchorBNode;
            if (background != null)
                existing._backgroundOverride = background;
            _active = existing;
            existing.EnsureSillOccluder(container);
            existing.SyncSillOccluder();
            existing.EnforceCombatZOrder();
            return existing;
        }

        var node = new NCorsairZiplineCable
        {
            Name = "ThingsCorsairZiplineCable",
            ZAsRelative = true,
            ZIndex = 0,
            ProcessPriority = 40,
            _shipNode = shipNode,
            _backgroundOverride = background,
        };
        node._anchorNodes[0] = anchorANode;
        node._anchorNodes[1] = anchorBNode;

        container.AddChild(node);
        _active = node;
        node.EnsureSillOccluder(container);
        node.SyncSillOccluder();
        node.EnforceCombatZOrder();
        node.QueueRedraw();
        return node;
    }

    public override void _ExitTree()
    {
        _exiting = true;
        if (_active == this)
            _active = null;
        if (_depthConfiguredBg != null && GodotObject.IsInstanceValid(_depthConfiguredBg))
            _depthConfiguredBg.SetCorsairWindowDepthActive(false);
        _depthConfiguredBg = null;
        _cachedBg = null;
        _windowDepthSafe = false;
        _shipUiElevatedByCorsair = false;
        _elevatedShipRef = null;
        _cachedShipHpCanvas = null;
        _cachedShipIntentCanvas = null;
        _sillLightMat = null;
        _syncedSillPlateMat = null;
        _syncedSillPlateShader = null;
        _sillLayoutInitialized = false;
        if (_sillClip != null && GodotObject.IsInstanceValid(_sillClip) && !_sillClip.IsQueuedForDeletion())
            _sillClip.QueueFreeSafely();
        _sillClip = null;
        _sillTexRect = null;
        _riders.Clear();
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        if (_exiting)
            return;

        if (!ManualStepOnly && delta > 0.0)
        {
            StepTimers((float)delta);
            _redrawDirty = true;
        }

        PruneInvalidRiders();
        RefreshCreatureBindings();
        SyncSillOccluder();
        EnforceCombatZOrder();

        if (_redrawDirty && IsVisibleInTree())
        {
            QueueRedraw();
            _redrawDirty = false;
        }
    }

    /// <summary>
    /// Deterministically advances sway and snap recoil timers for offscreen preview / GIF renders.
    /// </summary>
    public void AdvanceDeterministicForPreview(float dt)
    {
        if (_exiting)
            return;

        StepTimers(MathF.Max(0f, dt));
        PruneInvalidRiders();
        RefreshCreatureBindings();
        SyncSillOccluder();
        EnforceCombatZOrder();
        QueueRedraw();
    }

    public void RegisterAnchorNode(int lane, NCreature anchorNode)
    {
        if ((uint)lane >= LaneCount || !GodotObject.IsInstanceValid(anchorNode))
            return;

        _anchorNodes[lane] = anchorNode;
        EnforceCombatZOrder();
        QueueRedraw();
    }

    public void RegisterRider(int lane, NCreature botNode, float progress01, float loadDip = DefaultLoadDip)
    {
        if ((uint)lane >= LaneCount || !GodotObject.IsInstanceValid(botNode))
            return;

        float clampedT = Mathf.Clamp(progress01, 0f, 1f);
        for (int i = 0; i < _riders.Count; i++)
        {
            if (_riders[i].BotNode == botNode)
            {
                _riders[i].Lane = lane;
                _riders[i].Progress = clampedT;
                _riders[i].LoadDip = MathF.Max(0f, loadDip);
                botNode.ZAsRelative = true;
                botNode.ZIndex = SlidingBotZIndex;
                QueueRedraw();
                return;
            }
        }

        _riders.Add(new RiderState
        {
            Lane = lane,
            BotNode = botNode,
            Progress = clampedT,
            LoadDip = MathF.Max(0f, loadDip),
        });
        botNode.ZAsRelative = true;
        botNode.ZIndex = SlidingBotZIndex;
        QueueRedraw();
    }

    public void UpdateRiderProgress(NCreature botNode, float progress01)
    {
        if (!GodotObject.IsInstanceValid(botNode))
            return;

        float clampedT = Mathf.Clamp(progress01, 0f, 1f);
        for (int i = 0; i < _riders.Count; i++)
        {
            if (_riders[i].BotNode == botNode)
            {
                _riders[i].Progress = clampedT;
                QueueRedraw();
                return;
            }
        }
    }

    public void TriggerLaneTwang(int lane, float amp = 22f, float originT = 0.85f)
    {
        if ((uint)lane >= LaneCount || _lanes[lane].Snapped)
            return;

        LaneState state = _lanes[lane];
        state.TwangAge = 0f;
        state.TwangAmp = MathF.Max(state.TwangAmp * 0.45f, MathF.Max(0f, amp));
        state.TwangOriginT = Mathf.Clamp(originT, 0.1f, 0.95f);
        QueueRedraw();
    }

    public void ClearRider(NCreature botNode)
    {
        bool removed = false;
        for (int i = _riders.Count - 1; i >= 0; i--)
        {
            if (_riders[i].BotNode == botNode || !GodotObject.IsInstanceValid(_riders[i].BotNode))
            {
                int releasedLane = _riders[i].Lane;
                float releasedT = _riders[i].Progress;
                float releasedDip = _riders[i].LoadDip;
                _riders.RemoveAt(i);
                removed = true;
                if (releasedDip > 1f)
                    TriggerLaneTwang(releasedLane, releasedDip * 1.15f, releasedT);
            }
        }

        if (GodotObject.IsInstanceValid(botNode))
        {
            botNode.ZAsRelative = true;
            botNode.ZIndex = LandedBotZIndex;
        }

        if (removed)
        {
            EnforceCombatZOrder();
            QueueRedraw();
        }
    }

    public bool IsLaneSnapped(int lane)
        => (uint)lane < LaneCount && _lanes[lane].Snapped;

    /// <summary>
    /// Permanently severs <paramref name="lane"/> near <c>t = 0.52</c>, playing a <c>0.55s</c>
    /// whip-recoil animation before settling into a swaying frayed rope stump under the ship's pulley.
    /// Returns the global split position so callers can trigger matching burst VFX.
    /// </summary>
    public Vector2 SnapLane(int lane)
    {
        if ((uint)lane >= LaneCount)
            return GlobalPosition;

        LaneState state = _lanes[lane];
        Vector2 p0 = ResolveShipPulleyGlobal(lane);
        Vector2 p1 = ResolveAnchorRingGlobal(lane);
        Vector2 splitGlobal = EvaluateUnloadedCatenary(p0, p1, lane, SnapSplitT);

        if (state.Snapped)
            return state.SnapSplitGlobal != Vector2.Zero ? state.SnapSplitGlobal : splitGlobal;

        state.Snapped = true;
        state.SnapAge = 0f;
        state.FrozenAnchorGlobal = p1;
        state.HasFrozenAnchor = true;
        state.SnapSplitGlobal = splitGlobal;
        QueueRedraw();
        return splitGlobal;
    }

    /// <summary>
    /// Immediately places <paramref name="lane"/> into its settled swaying frayed-stump severed state.
    /// </summary>
    public void SetLaneSnappedImmediate(int lane)
    {
        if ((uint)lane >= LaneCount)
            return;

        LaneState state = _lanes[lane];
        Vector2 p0 = ResolveShipPulleyGlobal(lane);
        Vector2 p1 = ResolveAnchorRingGlobal(lane);
        state.Snapped = true;
        state.SnapAge = SnapDurationSeconds + 1f;
        state.FrozenAnchorGlobal = p1;
        state.HasFrozenAnchor = true;
        state.SnapSplitGlobal = EvaluateUnloadedCatenary(p0, p1, lane, SnapSplitT);
        QueueRedraw();
    }

    /// <summary>
    /// Evaluates the exact global coordinate on <paramref name="lane"/> at normalized parameter
    /// <paramref name="t"/> (<c>0</c> = ship pulley, <c>1</c> = deck anchor ring), including catenary sag
    /// and the exact tapered triangular load dip so a sliding bot's <c>trolley_hook</c> stays glued to the cable.
    /// </summary>
    public Vector2 EvaluateCablePoint(int lane, float t, float loadDip = DefaultLoadDip)
    {
        int clampedLane = Math.Clamp(lane, 0, LaneCount - 1);
        float clampedT = Mathf.Clamp(t, 0f, 1f);
        Vector2 p0 = ResolveShipPulleyGlobal(clampedLane);
        Vector2 p1 = ResolveAnchorRingGlobal(clampedLane);
        Vector2 pt = EvaluateUnloadedCatenary(p0, p1, clampedLane, clampedT);
        pt.Y += ComputeEffectiveLoadDip(clampedT, loadDip);
        return pt;
    }

    /// <summary>
    /// Computes the natural cable release parameter (<c>0.36..0.82</c>) closest horizontally to
    /// <paramref name="landingGlobalPos"/> so boarding automatons drop steeply into their own side of the
    /// carpet instead of sliding past the anchor and flying sideways across the carriage.
    /// </summary>
    public float ComputeNaturalReleaseT(int lane, Vector2 landingGlobalPos)
    {
        int clampedLane = Math.Clamp(lane, 0, LaneCount - 1);
        Vector2 p0 = ResolveShipPulleyGlobal(clampedLane);
        Vector2 p1 = ResolveAnchorRingGlobal(clampedLane);
        float dx = p1.X - p0.X;
        if (MathF.Abs(dx) < 1f)
            return 0.72f;

        float projected = (landingGlobalPos.X - p0.X) / dx;
        return Mathf.Clamp(projected, 0.36f, 0.82f);
    }

    public Vector2 ResolveShipCannonMuzzleGlobal(int muzzleIndex)
    {
        int idx = ((muzzleIndex % 3) + 3) % 3;
        string boneName = idx switch
        {
            0 => "cannon_muzzle_1",
            1 => "cannon_muzzle_2",
            _ => "cannon_muzzle_3",
        };
        if (_shipNode != null && GodotObject.IsInstanceValid(_shipNode))
        {
            if (TryResolveBoneGlobal(_shipNode, boneName) is { } bonePos)
                return bonePos;
            return _shipNode.GlobalPosition + FallbackCannonMuzzleOffsets[idx] * GetNodeScaleFactor(_shipNode);
        }

        Vector2 shipFallback = ResolveEncounterCoordGlobal(
            ThingsCorsairGalleonEncounter.SlotLandingPositions[ThingsCorsairGalleonEncounter.ShipSlot]);
        return shipFallback + FallbackCannonMuzzleOffsets[idx];
    }

    /// <summary>
    /// Maps a <c>1920x1080</c> encounter-space coordinate (from <see cref="ThingsCorsairGalleonEncounter"/>)
    /// into live Godot global canvas space across 16:9, 21:9, 32:15, and preview rooms.
    /// </summary>
    public Vector2 ResolveEncounterCoordGlobal(Vector2 coord1920)
    {
        Node? parent = GetParent();
        if (parent != null && GodotObject.IsInstanceValid(parent))
        {
            if (FindEncounterSlotsRoot(parent) is CanvasItem slotsRoot)
            {
                return slotsRoot.GetGlobalTransform() * coord1920;
            }
        }

        if (_shipNode != null && GodotObject.IsInstanceValid(_shipNode))
        {
            Vector2 shipRef = ThingsCorsairGalleonEncounter.SlotLandingPositions[ThingsCorsairGalleonEncounter.ShipSlot];
            return _shipNode.GlobalPosition + (coord1920 - shipRef);
        }

        if (parent is CanvasItem canvasParent)
        {
            return canvasParent.GetGlobalTransform() * (coord1920 - new Vector2(ReferenceWidth * 0.5f, ReferenceHeight * 0.5f));
        }

        return coord1920;
    }

    /// <summary>
    /// Returns the global-space vector from <paramref name="botNode"/>'s root origin to its Spine
    /// <c>trolley_hook</c> bone so positioning <c>botNode.GlobalPosition = cablePt - offset</c> locks the
    /// brass trolley wheel onto the cable.
    /// </summary>
    public static Vector2 TryGetBotTrolleyHookOffset(NCreature? botNode)
    {
        if (botNode == null || !GodotObject.IsInstanceValid(botNode))
            return FallbackTrolleyHookOffset;

        if (TryResolveBoneGlobal(botNode, "trolley_hook") is { } hookGlobal)
        {
            Vector2 delta = hookGlobal - botNode.GlobalPosition;
            if (float.IsFinite(delta.X) && float.IsFinite(delta.Y) && delta.LengthSquared() > 4f)
                return delta;
        }

        return FallbackTrolleyHookOffset * GetNodeScaleFactor(botNode);
    }

    /// <summary>
    /// Re-applies strict relative Z-order inside <c>EnemyContainer</c> and Y-sorts landed bots
    /// ascending by <c>GlobalPosition.Y</c> without unnecessary scene-tree churn.
    /// </summary>
    public void EnforceCombatZOrder()
    {
        if (_exiting)
            return;

        Node? parent = GetParent();
        bool useDepthSandwich = _windowDepthSafe &&
            _depthConfiguredBg != null &&
            GodotObject.IsInstanceValid(_depthConfiguredBg) &&
            parent is CanvasItem containerCanvas &&
            _depthConfiguredBg.IsCorsairWindowDepthSafeFor(containerCanvas, ShipZIndex);

        int targetCableZ = useDepthSandwich ? CableZIndex : 0;
        int targetShipZ = useDepthSandwich ? ShipZIndex : 0;
        int targetAnchorZ = useDepthSandwich ? AnchorZIndex : 0;
        int targetSlidingBotZ = useDepthSandwich ? SlidingBotZIndex : 0;

        if (!ZAsRelative)
            ZAsRelative = true;
        if (ZIndex != targetCableZ)
            ZIndex = targetCableZ;

        if (_sillClip != null && GodotObject.IsInstanceValid(_sillClip))
        {
            if (!useDepthSandwich)
            {
                if (_sillClip.Visible)
                    _sillClip.Visible = false;
                _lastSillVisible = false;
            }
            else
            {
                if (!_sillClip.ZAsRelative)
                    _sillClip.ZAsRelative = true;
                if (_sillClip.ZIndex != SillOccluderZIndex)
                    _sillClip.ZIndex = SillOccluderZIndex;
            }
        }

        if (_shipNode != null && GodotObject.IsInstanceValid(_shipNode))
        {
            if (!_shipNode.ZAsRelative)
                _shipNode.ZAsRelative = true;
            if (_shipNode.ZIndex != targetShipZ)
                _shipNode.ZIndex = targetShipZ;
            ElevateShipUi(_shipNode, useDepthSandwich);
        }

        for (int i = 0; i < LaneCount; i++)
        {
            NCreature? anchor = _anchorNodes[i];
            if (anchor != null && GodotObject.IsInstanceValid(anchor))
            {
                if (!anchor.ZAsRelative)
                    anchor.ZAsRelative = true;
                if (anchor.ZIndex != targetAnchorZ)
                    anchor.ZIndex = targetAnchorZ;
            }
        }

        if (parent == null || !GodotObject.IsInstanceValid(parent))
            return;

        _sortScratch.Clear();
        int childCount = parent.GetChildCount();
        for (int i = 0; i < childCount; i++)
        {
            if (parent.GetChild(i) is not NCreature creatureNode || !GodotObject.IsInstanceValid(creatureNode))
                continue;
            if (creatureNode == _shipNode || creatureNode == _anchorNodes[0] || creatureNode == _anchorNodes[1])
                continue;
            if (creatureNode.Entity?.Monster is not ThingsCorsairBotBase)
                continue;

            bool isRiding = IsNodeActiveRider(creatureNode);
            int targetBotZ = isRiding ? targetSlidingBotZ : LandedBotZIndex;
            if (!creatureNode.ZAsRelative)
                creatureNode.ZAsRelative = true;
            if (creatureNode.ZIndex != targetBotZ)
                creatureNode.ZIndex = targetBotZ;
            if (!isRiding)
                _sortScratch.Add(creatureNode);
        }

        if (_sortScratch.Count <= 1)
            return;

        // Sort landed bots ascending by GlobalPosition.Y (tie-break by X, then instance ID for determinism).
        bool needsSort = false;
        for (int i = 1; i < _sortScratch.Count; i++)
        {
            if (CompareBotDepth(_sortScratch[i - 1], _sortScratch[i]) > 0)
            {
                needsSort = true;
                break;
            }
        }

        if (!needsSort)
            return;

        _sortScratch.Sort(CompareBotDepth);
        int baseIndex = int.MaxValue;
        for (int i = 0; i < _sortScratch.Count; i++)
        {
            int idx = _sortScratch[i].GetIndex();
            if (idx < baseIndex)
                baseIndex = idx;
        }

        for (int i = 0; i < _sortScratch.Count; i++)
        {
            NCreature bot = _sortScratch[i];
            int targetIndex = Math.Min(parent.GetChildCount() - 1, baseIndex + i);
            if (bot.GetIndex() != targetIndex)
                parent.MoveChild(bot, targetIndex);
        }
    }

    public override void _Draw()
    {
        if (_exiting)
            return;

        for (int lane = 0; lane < LaneCount; lane++)
        {
            LaneState state = _lanes[lane];
            Vector2 p0 = ToLocal(ResolveShipPulleyGlobal(lane));
            if (!state.Snapped)
            {
                Vector2 p1 = ToLocal(ResolveAnchorRingGlobal(lane));
                DrawIntactLane(lane, p0, p1);
            }
            else
            {
                Vector2 p1 = ToLocal(state.HasFrozenAnchor ? state.FrozenAnchorGlobal : ResolveAnchorRingGlobal(lane));
                DrawSnappedLane(lane, state, p0, p1);
            }
        }
    }

    private void DrawIntactLane(int lane, Vector2 p0, Vector2 p1)
    {
        float sag = lane == 0 ? LaneASag : LaneBSag;
        // Subtle calm sea-breeze taut vibration when unloaded + physical spring-twang wave after rider release!
        float breeze = MathF.Sin(_time * 2.6f + lane * 1.85f) * 1.35f;
        LaneState laneState = _lanes[lane];
        float twangEnv = laneState.TwangAge < 0.72f
            ? laneState.TwangAmp * MathF.Exp(-6.2f * laneState.TwangAge)
            : 0f;

        for (int i = 0; i <= CableSegments; i++)
        {
            float s = i / (float)CableSegments;
            Vector2 pt = p0.Lerp(p1, s);
            pt.Y += (sag + breeze) * 4f * s * (1f - s);

            if (twangEnv > 0.08f)
            {
                float fundamental = MathF.Sin(s * MathF.PI) * -MathF.Cos(laneState.TwangAge * 25.0f);
                float overtone = MathF.Sin(s * MathF.PI * 2f) * MathF.Sin(laneState.TwangAge * 42.0f + (s - laneState.TwangOriginT) * 4.0f) * 0.28f;
                pt.Y += twangEnv * (fundamental + overtone);
            }

            for (int r = 0; r < _riders.Count; r++)
            {
                RiderState rider = _riders[r];
                if (rider.Lane != lane || !GodotObject.IsInstanceValid(rider.BotNode))
                    continue;

                float lt = rider.Progress;
                float effDip = ComputeEffectiveLoadDip(lt, rider.LoadDip);
                if (effDip <= 0.01f)
                    continue;

                float tri = s <= lt
                    ? s / MathF.Max(0.001f, lt)
                    : (1f - s) / MathF.Max(0.001f, 1f - lt);
                pt.Y += effDip * tri;
            }

            _drawPts[i] = pt;
            _drawShadowPts[i] = new Vector2(pt.X, pt.Y + 1.8f);
            _drawHiPts[i] = new Vector2(pt.X, pt.Y - 1.3f);
        }

        DrawBraidedHempPolyline(_drawPts, _drawShadowPts, _drawHiPts, CableSegments + 1, 1f);

        // Draw deterministic flat-gouache golden friction spark slivers trailing behind each active rider
        for (int r = 0; r < _riders.Count; r++)
        {
            RiderState rider = _riders[r];
            if (rider.Lane != lane || !GodotObject.IsInstanceValid(rider.BotNode))
                continue;

            DrawRiderFrictionSparks(lane, p0, p1, rider.Progress, rider.LoadDip);
        }
    }

    private void DrawSnappedLane(int lane, LaneState state, Vector2 p0, Vector2 p1)
    {
        float age = state.SnapAge;
        Vector2 splitLocal = ToLocal(state.SnapSplitGlobal);

        if (age < SnapDurationSeconds)
        {
            float u = Mathf.Clamp(age / SnapDurationSeconds, 0f, 1f);
            float recoilEase = 1f - MathF.Pow(1f - u, 2.35f);
            float damp = MathF.Exp(-u * 3.8f);

            // Upper severed half: whips & curls back toward the ship's brass mast pulley
            float settledSway = MathF.Sin(_time * 2.15f + lane * 1.4f) * 6.5f;
            Vector2 upperTipTarget = p0 + new Vector2(settledSway, DanglingStumpLength);
            Vector2 upperTip = splitLocal.Lerp(upperTipTarget, recoilEase);
            upperTip += new Vector2(
                MathF.Sin(u * 17.5f + lane * 1.2f) * 28f * damp,
                -MathF.Sin(u * MathF.PI) * 34f * damp);
            DrawWhipSegment(p0, upperTip, 14, whipAmp: 24f * damp, phase: u * 19f + lane, alpha: 1f, drawFrayTip: true);

            // Lower severed half: whips down toward the deck anchor ring and fades cleanly
            float lowerAlpha = 1f - Mathf.SmoothStep(0.32f, 1f, u);
            if (lowerAlpha > 0.02f)
            {
                Vector2 lowerTipTarget = p1 + new Vector2(lane == 0 ? 22f : -22f, 26f);
                Vector2 lowerTip = splitLocal.Lerp(lowerTipTarget, recoilEase);
                lowerTip += new Vector2(
                    -MathF.Sin(u * 15.2f + lane) * 24f * damp,
                    MathF.Pow(u, 1.6f) * 32f);
                DrawWhipSegment(p1, lowerTip, 12, whipAmp: 20f * damp, phase: -u * 16f + lane * 2f, alpha: lowerAlpha, drawFrayTip: true);
            }

            // Flat hemp fiber & golden snap shards bursting from split point
            float shardAlpha = 1f - Mathf.SmoothStep(0.42f, 0.88f, u);
            if (shardAlpha > 0.02f)
            {
                float burstEase = 1f - MathF.Pow(1f - Mathf.Clamp(u / 0.88f, 0f, 1f), 2.2f);
                for (int i = 0; i < 10; i++)
                {
                    float ang = -2.95f + i * (Mathf.Tau / 10f) + lane * 0.35f;
                    Vector2 dir = Vector2.FromAngle(ang);
                    float dist = Mathf.Lerp(4f, 44f + (i % 3) * 18f, burstEase);
                    Vector2 pos = splitLocal + dir * dist + Vector2.Down * (42f * u * u);
                    float len = (10f - (i % 3) * 2.2f) * (1f - 0.35f * u);
                    Color col = i % 2 == 0 ? SparkGold : HempFrayPale;
                    DrawLine(pos - dir * len * 0.5f, pos + dir * len * 0.5f, WithAlpha(col, shardAlpha), i % 2 == 0 ? 2.6f : 2.1f, antialiased: true);
                }
            }

            return;
        }

        // Settled permanent state: short quietly swaying frayed hemp stump dangling under ship pulley
        float sway = MathF.Sin(_time * 2.15f + lane * 1.4f) * 6.5f + MathF.Sin(_time * 4.4f + lane) * 1.8f;
        Vector2 stumpTip = p0 + new Vector2(sway, DanglingStumpLength);
        DrawWhipSegment(p0, stumpTip, 10, whipAmp: 3.2f, phase: _time * 2.15f + lane * 1.4f, alpha: 1f, drawFrayTip: true);
    }

    private void DrawWhipSegment(
        Vector2 root,
        Vector2 tip,
        int segs,
        float whipAmp,
        float phase,
        float alpha,
        bool drawFrayTip)
    {
        int count = Math.Clamp(segs, 4, CableSegments) + 1;
        Vector2 span = tip - root;
        float len = MathF.Max(1f, span.Length());
        Vector2 normal = new(-span.Y / len, span.X / len);

        for (int i = 0; i < count; i++)
        {
            float s = i / (float)(count - 1);
            float env = MathF.Sin(s * MathF.PI) * (0.35f + 0.65f * s);
            Vector2 pt = root.Lerp(tip, s) + normal * (MathF.Sin(phase + s * 5.2f) * whipAmp * env);
            _drawPts[i] = pt;
            _drawShadowPts[i] = new Vector2(pt.X, pt.Y + 1.6f);
            _drawHiPts[i] = new Vector2(pt.X, pt.Y - 1.1f);
        }

        DrawBraidedHempPolyline(_drawPts, _drawShadowPts, _drawHiPts, count, alpha);

        if (drawFrayTip && count >= 2)
        {
            Vector2 end = _drawPts[count - 1];
            Vector2 tailDir = (end - _drawPts[count - 2]).Normalized();
            if (tailDir.LengthSquared() < 0.01f)
                tailDir = Vector2.Down;

            for (int f = 0; f < FraySpreads.Length; f++)
            {
                Vector2 fd = tailDir.Rotated(FraySpreads[f]);
                DrawLine(end, end + fd * FrayLengths[f], WithAlpha(CableShadow, 0.72f * alpha), 2.4f, antialiased: true);
                DrawLine(end, end + fd * FrayLengths[f], WithAlpha(f == 1 ? HempFrayPale : CableHighlight, 0.92f * alpha), 1.6f, antialiased: true);
            }
        }
    }

    private static Vector2[] AcquireSliceBuffer(Vector2[] src, Vector2[]?[] cache, int count)
    {
        if (count == src.Length)
            return src;

        Vector2[]? buf = cache[count];
        if (buf == null)
        {
            buf = new Vector2[count];
            cache[count] = buf;
        }
        Array.Copy(src, buf, count);
        return buf;
    }

    private void DrawBraidedHempPolyline(
        Vector2[] pts,
        Vector2[] shadowPts,
        Vector2[] hiPts,
        int count,
        float alpha)
    {
        if (count < 2 || alpha <= 0.01f)
            return;

        Vector2[] bodySlice = AcquireSliceBuffer(pts, _slicePtsCache, count);
        Vector2[] shadowSlice = AcquireSliceBuffer(shadowPts, _sliceShadowCache, count);
        Vector2[] hiSlice = AcquireSliceBuffer(hiPts, _sliceHiCache, count);

        // 1. Soft local dark-umber shadow underside (ZERO thick #000 comic ink outlines)
        DrawPolyline(shadowSlice, WithAlpha(CableShadow, CableShadow.A * alpha), 6.0f, antialiased: true);
        // 2. Warm muted hemp-tan rope body
        DrawPolyline(bodySlice, WithAlpha(CableBody, alpha), 5.0f, antialiased: true);

        // 3. Subtle diagonal local-brown strand twist notches
        Color notchColor = WithAlpha(CableNotch, CableNotch.A * alpha);
        for (int i = 2; i < count - 1; i += 2)
        {
            Vector2 c = pts[i];
            Vector2 tangent = pts[i + 1] - pts[i - 1];
            float tLen = tangent.Length();
            if (tLen < 0.01f)
                continue;
            Vector2 td = tangent / tLen;
            Vector2 n = new(-td.Y, td.X);
            DrawLine(c - n * 1.6f, c + n * 1.8f + td * 2.5f, notchColor, 2.0f, antialiased: true);
        }

        // 4. Flat sunlit ochre top highlight plane
        DrawPolyline(hiSlice, WithAlpha(CableHighlight, CableHighlight.A * alpha), 2.0f, antialiased: true);
    }

    private void DrawRiderFrictionSparks(int lane, Vector2 p0, Vector2 p1, float t, float loadDip)
    {
        Vector2 pt = EvaluateUnloadedCatenary(p0, p1, lane, t);
        pt.Y += ComputeEffectiveLoadDip(t, loadDip);

        Vector2 trailDir = (p0 - p1).Normalized();
        if (trailDir.LengthSquared() < 0.01f)
            trailDir = Vector2.Up;

        float baseAng = trailDir.Angle();
        // 5 deterministic flat-gouache golden spark slivers fanning backward behind the brass trolley wheel
        for (int i = 0; i < 5; i++)
        {
            float cycle = (_time * 9.5f + t * 14f + i * 0.21f + lane * 0.37f) % 1f;
            float spread = (i - 2) * 0.26f + MathF.Sin(i * 2.3f + t * 9f) * 0.08f;
            Vector2 dir = Vector2.FromAngle(baseAng + spread);
            float dist = Mathf.Lerp(3f, 26f + (i % 3) * 7f, cycle);
            float len = Mathf.Lerp(14f, 4.5f, cycle);
            float alpha = (1f - cycle) * 0.96f;
            Vector2 tail = pt + dir * dist + Vector2.Up * (5f * MathF.Sin(cycle * MathF.PI));
            Color col = i == 2 ? SparkCore : (i % 2 == 0 ? SparkGold : SparkAmber);
            DrawTaperedSliver(tail, dir, len, i == 2 ? 2.4f : 1.9f, WithAlpha(col, alpha));
        }

        // Crisp hot contact glint right where the brass wheel rides the hemp strand
        DrawTaperedSliver(pt, trailDir, 8.5f, 3.0f, SparkCore);
    }

    private void DrawTaperedSliver(Vector2 center, Vector2 dir, float length, float halfWidth, Color color)
    {
        if (length < 1f || halfWidth < 0.4f || color.A <= 0.01f)
            return;

        Vector2 n = new(-dir.Y, dir.X);
        float halfLen = length * 0.5f;
        _sliverQuad[0] = center - dir * halfLen;
        _sliverQuad[1] = center + n * halfWidth;
        _sliverQuad[2] = center + dir * halfLen;
        _sliverQuad[3] = center - n * halfWidth;
        DrawColoredPolygon(_sliverQuad, color);
    }

    private void StepTimers(float dt)
    {
        _time += dt;
        for (int i = 0; i < LaneCount; i++)
        {
            if (_lanes[i].Snapped && _lanes[i].SnapAge < SnapDurationSeconds + 2f)
                _lanes[i].SnapAge += dt;
            if (_lanes[i].TwangAge < 2f)
                _lanes[i].TwangAge += dt;
        }
    }

    private void PruneInvalidRiders()
    {
        for (int i = _riders.Count - 1; i >= 0; i--)
        {
            if (!GodotObject.IsInstanceValid(_riders[i].BotNode) || !_riders[i].BotNode.IsInsideTree())
                _riders.RemoveAt(i);
        }
    }

    private void RefreshCreatureBindings()
    {
        if ((_shipNode == null || !GodotObject.IsInstanceValid(_shipNode)) && _shipCreature != null)
        {
            _shipNode = Sts2VersionSeam.GetCreatureNode(_shipCreature) ?? _shipCreature.GetCreatureNode();
        }

        bool needAnchor0 = !_lanes[0].Snapped && (_anchorNodes[0] == null || !GodotObject.IsInstanceValid(_anchorNodes[0]));
        bool needAnchor1 = !_lanes[1].Snapped && (_anchorNodes[1] == null || !GodotObject.IsInstanceValid(_anchorNodes[1]));
        if (needAnchor0 || needAnchor1)
        {
            ICombatState? combatState = _shipCreature?.CombatState ?? _shipNode?.Entity?.CombatState;
            if (combatState != null)
            {
                foreach (Creature enemy in combatState.Enemies)
                {
                    if (enemy.Monster is ThingsCorsairZipline anchor)
                    {
                        int lane = anchor.ResolvedLaneIndex;
                        if ((uint)lane < LaneCount && (_anchorNodes[lane] == null || !GodotObject.IsInstanceValid(_anchorNodes[lane])))
                        {
                            _anchorNodes[lane] = Sts2VersionSeam.GetCreatureNode(enemy) ?? enemy.GetCreatureNode();
                        }
                    }
                }
            }
            else if (GetParent() is { } parent && GodotObject.IsInstanceValid(parent))
            {
                foreach (Node child in parent.GetChildren())
                {
                    if (child is not NCreature cn || !GodotObject.IsInstanceValid(cn))
                        continue;
                    if (cn.Entity?.Monster is ThingsCorsairZipline anchor)
                    {
                        int lane = anchor.ResolvedLaneIndex;
                        if ((uint)lane < LaneCount)
                            _anchorNodes[lane] = cn;
                    }
                }
            }
        }

        for (int lane = 0; lane < LaneCount; lane++)
        {
            if (_lanes[lane].Snapped)
                continue;
            NCreature? anchorNode = _anchorNodes[lane];
            if (anchorNode != null && GodotObject.IsInstanceValid(anchorNode) && anchorNode.IsInsideTree())
            {
                _lanes[lane].FrozenAnchorGlobal = ResolveAnchorRingGlobal(lane);
                _lanes[lane].HasFrozenAnchor = true;
            }
        }
    }

    private void EnsureSillOccluder(Node container)
    {
        if (_sillClip != null && GodotObject.IsInstanceValid(_sillClip) && _sillClip.GetParent() == container)
            return;

        Control? existing = container.GetNodeOrNull<Control>("ThingsCorsairSillOccluder");
        if (existing != null && GodotObject.IsInstanceValid(existing))
        {
            _sillClip = existing;
            _sillTexRect = existing.GetNodeOrNull<TextureRect>("PlateSlice");
            if (_sillTexRect == null)
            {
                _sillTexRect = CreateSillTextureRect();
                _sillClip.AddChild(_sillTexRect);
            }
            _sillLayoutInitialized = false;
            return;
        }

        _sillClip = new Control
        {
            Name = "ThingsCorsairSillOccluder",
            ClipContents = true,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZAsRelative = true,
            ZIndex = SillOccluderZIndex,
            Visible = false,
        };
        _sillTexRect = CreateSillTextureRect();
        _sillClip.AddChild(_sillTexRect);
        container.AddChild(_sillClip);
        _sillLayoutInitialized = false;
    }

    private static TextureRect CreateSillTextureRect() => new()
    {
        Name = "PlateSlice",
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    private void SyncSillMaterial(NJourneyTrainBackground bg, Material? plateMaterial)
    {
        if (_sillTexRect == null || !GodotObject.IsInstanceValid(_sillTexRect))
            return;

        if (plateMaterial is ShaderMaterial plateMat)
        {
            Shader? plateShader = plateMat.Shader;
            bool plateUsesLowPerf = plateShader?.ResourcePath?.EndsWith(
                "train_interior_lighting_lowperf.gdshader",
                StringComparison.OrdinalIgnoreCase) == true;
            if (plateUsesLowPerf)
            {
                if (_sillTexRect.Material != plateMat)
                    _sillTexRect.Material = plateMat;
                _syncedSillPlateMat = plateMat;
                _syncedSillPlateShader = plateShader;
                return;
            }

            if (_sharedSillLightShader == null || !GodotObject.IsInstanceValid(_sharedSillLightShader))
                _sharedSillLightShader = ResourceLoader.Load<Shader>(InteriorLightingLowPerfShaderPath);
            if (_sharedSillLightShader != null && GodotObject.IsInstanceValid(_sharedSillLightShader))
            {
                if (_sillLightMat == null || !GodotObject.IsInstanceValid(_sillLightMat))
                    _sillLightMat = new ShaderMaterial { Shader = _sharedSillLightShader };
                else if (_sillLightMat.Shader != _sharedSillLightShader)
                    _sillLightMat.Shader = _sharedSillLightShader;

                if (_sillTexRect.Material != _sillLightMat)
                    _sillTexRect.Material = _sillLightMat;

                if (!ReferenceEquals(_syncedSillPlateMat, plateMat) ||
                    !ReferenceEquals(_syncedSillPlateShader, plateShader) ||
                    _lastSillPreset != bg.CurrentPreset ||
                    _lastSillTheme != bg.CurrentTheme)
                {
                    _syncedSillPlateMat = plateMat;
                    _syncedSillPlateShader = plateShader;
                    _lastSillPreset = bg.CurrentPreset;
                    _lastSillTheme = bg.CurrentTheme;
                    _lastSillTimeSec = float.NaN;
                    _lastSillTravelOffset = float.NaN;

                    for (int i = 0; i < StaticSillShaderParams.Length; i++)
                    {
                        StringName param = StaticSillShaderParams[i];
                        _sillLightMat.SetShaderParameter(param, plateMat.GetShaderParameter(param));
                    }
                }

                float timeSec = plateMat.GetShaderParameter(ParamTimeSec).AsSingle();
                if (float.IsNaN(_lastSillTimeSec) || MathF.Abs(timeSec - _lastSillTimeSec) > 1e-4f)
                {
                    _lastSillTimeSec = timeSec;
                    _sillLightMat.SetShaderParameter(ParamTimeSec, timeSec);
                }

                float travelOffset = plateMat.GetShaderParameter(ParamTravelOffset).AsSingle();
                if (float.IsNaN(_lastSillTravelOffset) || MathF.Abs(travelOffset - _lastSillTravelOffset) > 1e-4f)
                {
                    _lastSillTravelOffset = travelOffset;
                    _sillLightMat.SetShaderParameter(ParamTravelOffset, travelOffset);
                }
                return;
            }
        }

        if (_sillTexRect.Material != plateMaterial)
            _sillTexRect.Material = plateMaterial;
    }

    private void SyncSillOccluder()
    {
        if (_sillClip == null || !GodotObject.IsInstanceValid(_sillClip) ||
            _sillTexRect == null || !GodotObject.IsInstanceValid(_sillTexRect))
        {
            return;
        }

        Node? parentNode = GetParent();
        CanvasItem? containerCanvas = parentNode as CanvasItem;
        NJourneyTrainBackground? bg = _backgroundOverride != null && GodotObject.IsInstanceValid(_backgroundOverride)
            ? _backgroundOverride
            : (_cachedBg != null && GodotObject.IsInstanceValid(_cachedBg) && _cachedBg.IsInsideTree()
                ? _cachedBg
                : (_cachedBg = NJourneyTrainBackground.FindActiveBackground(parentNode)));
        if (!ReferenceEquals(_depthConfiguredBg, bg))
        {
            if (_depthConfiguredBg != null && GodotObject.IsInstanceValid(_depthConfiguredBg))
                _depthConfiguredBg.SetCorsairWindowDepthActive(false);
            _depthConfiguredBg = bg;
        }
        if (bg != null && GodotObject.IsInstanceValid(bg))
            bg.SetCorsairWindowDepthActive(true, containerCanvas);

        _windowDepthSafe = bg != null &&
            GodotObject.IsInstanceValid(bg) &&
            containerCanvas != null &&
            bg.IsCorsairWindowDepthSafeFor(containerCanvas, ShipZIndex);

        TextureRect? plate = _windowDepthSafe ? bg?.InteriorPlate : null;
        if (!_windowDepthSafe ||
            plate == null || !GodotObject.IsInstanceValid(plate) || !plate.IsInsideTree() ||
            plate.Texture == null || !GodotObject.IsInstanceValid(plate.Texture) ||
            plate.Size.X < 4f || plate.Size.Y < 4f ||
            _sillClip.GetParent() is not CanvasItem container)
        {
            if (_sillClip.Visible)
                _sillClip.Visible = false;
            _lastSillVisible = false;
            return;
        }

        bool shipSinking = (_shipCreature != null && _shipCreature.IsDead) ||
            (_shipNode != null && GodotObject.IsInstanceValid(_shipNode) && _shipNode.Entity is { IsDead: true });
        float effectiveMaxY = shipSinking ? SillCropSinkingMaxY : SillCropMaxY;

        Transform2D plateInContainer = container.GetGlobalTransform().AffineInverse() * plate.GetGlobalTransform();
        bool layoutDirty = !_sillLayoutInitialized ||
            _lastSillVisible != plate.Visible ||
            !ReferenceEquals(_lastSillTexture, plate.Texture) ||
            MathF.Abs(effectiveMaxY - _lastSillEffectiveMaxY) > 1e-3f ||
            _lastSillPlateSize != plate.Size ||
            !_lastSillPlateInContainer.IsEqualApprox(plateInContainer) ||
            _lastSillModulate != plate.Modulate ||
            _lastSillSelfModulate != plate.SelfModulate ||
            _lastSillExpandMode != plate.ExpandMode ||
            _lastSillStretchMode != plate.StretchMode ||
            _lastSillFlipH != plate.FlipH ||
            _lastSillFlipV != plate.FlipV;

        if (layoutDirty)
        {
            float cropX = plate.Size.X * (SillCropMinX / ReferenceWidth);
            float cropY = 0f;
            float cropW = MathF.Max(1f, plate.Size.X - cropX);
            float cropH = MathF.Max(1f, plate.Size.Y * (effectiveMaxY / ReferenceHeight));
            Vector2 cropOrigin = new(cropX, cropY);

            _sillClip.Position = plateInContainer * cropOrigin;
            _sillClip.Rotation = plateInContainer.Rotation;
            _sillClip.Scale = plateInContainer.Scale;
            _sillClip.Size = new Vector2(cropW, cropH);
            _sillClip.Visible = plate.Visible;

            if (_sillTexRect.Texture != plate.Texture)
                _sillTexRect.Texture = plate.Texture;
            _sillTexRect.ExpandMode = plate.ExpandMode;
            _sillTexRect.StretchMode = plate.StretchMode;
            _sillTexRect.FlipH = plate.FlipH;
            _sillTexRect.FlipV = plate.FlipV;
            _sillTexRect.Modulate = plate.Modulate;
            _sillTexRect.SelfModulate = plate.SelfModulate;
            _sillTexRect.Position = -cropOrigin;
            _sillTexRect.Size = plate.Size;

            _sillLayoutInitialized = true;
            _lastSillVisible = plate.Visible;
            _lastSillTexture = plate.Texture;
            _lastSillEffectiveMaxY = effectiveMaxY;
            _lastSillPlateSize = plate.Size;
            _lastSillPlateInContainer = plateInContainer;
            _lastSillModulate = plate.Modulate;
            _lastSillSelfModulate = plate.SelfModulate;
            _lastSillExpandMode = plate.ExpandMode;
            _lastSillStretchMode = plate.StretchMode;
            _lastSillFlipH = plate.FlipH;
            _lastSillFlipV = plate.FlipV;
        }

        SyncSillMaterial(bg!, plate.Material);
    }

    private Vector2 ResolveShipPulleyGlobal(int lane)
    {
        string boneName = lane == 0 ? "pulley_aft" : "pulley_fore";
        Vector2 fallbackOffset = lane == 0 ? FallbackPulleyAOffset : FallbackPulleyBOffset;
        if (_shipNode != null && GodotObject.IsInstanceValid(_shipNode) && _shipNode.IsInsideTree())
        {
            if (TryResolveBoneGlobal(_shipNode, boneName) is { } bonePos)
                return bonePos;
            return _shipNode.GlobalPosition + fallbackOffset * GetNodeScaleFactor(_shipNode);
        }

        Vector2 shipPos = ResolveEncounterCoordGlobal(
            ThingsCorsairGalleonEncounter.SlotLandingPositions[ThingsCorsairGalleonEncounter.ShipSlot]);
        return shipPos + fallbackOffset;
    }

    private Vector2 ResolveAnchorRingGlobal(int lane)
    {
        Vector2 fallbackOffset = lane == 0 ? FallbackRingAOffset : FallbackRingBOffset;
        NCreature? anchorNode = _anchorNodes[lane];
        if (anchorNode != null && GodotObject.IsInstanceValid(anchorNode) && anchorNode.IsInsideTree())
        {
            if (TryResolveBoneGlobal(anchorNode, "cable_ring") is { } bonePos)
                return bonePos;
            return anchorNode.GlobalPosition + fallbackOffset * GetNodeScaleFactor(anchorNode);
        }

        if (_lanes[lane].HasFrozenAnchor)
            return _lanes[lane].FrozenAnchorGlobal;

        string slotKey = lane == 0
            ? ThingsCorsairGalleonEncounter.ZiplineASlot
            : ThingsCorsairGalleonEncounter.ZiplineBSlot;
        Vector2 anchorPos = ResolveEncounterCoordGlobal(ThingsCorsairGalleonEncounter.SlotLandingPositions[slotKey]);
        return anchorPos + fallbackOffset;
    }

    private static Vector2? TryResolveBoneGlobal(NCreature creatureNode, string boneName)
    {
        MegaSprite? spineBody = creatureNode.Visuals?.SpineBody;
        if (spineBody == null || !GodotObject.IsInstanceValid(spineBody.BoundObject))
            return null;

        // Primary path: Spine-Godot native C++ get_global_bone_transform (already in Godot Y-down canvas space).
        Transform2D? xf = spineBody.GetGlobalBoneTransform(boneName);
        if (xf.HasValue && float.IsFinite(xf.Value.Origin.X) && float.IsFinite(xf.Value.Origin.Y))
        {
            return xf.Value.Origin;
        }

        // Secondary fallback: SpineBone.get_world_x / get_world_y (spine-godot enforces Bone::setYDown(true),
        // matching NCaveGodBossBackground.cs line 2447: spineNode.GlobalTransform * new Vector2(wx, wy)).
        if (spineBody.BoundObject is Node2D spineNode && spineNode.IsInsideTree())
        {
            GodotObject? skeleton = spineBody.GetSkeleton()?.BoundObject;
            if (skeleton != null && GodotObject.IsInstanceValid(skeleton))
            {
                using Variant boneVar = skeleton.Call(MethodFindBone, boneName);
                GodotObject? bone = boneVar.AsGodotObject();
                if (bone != null && GodotObject.IsInstanceValid(bone))
                {
                    float wx = bone.Call(MethodGetWorldX).AsSingle();
                    float wy = bone.Call(MethodGetWorldY).AsSingle();
                    if (float.IsFinite(wx) && float.IsFinite(wy))
                        return spineNode.GlobalTransform * new Vector2(wx, wy);
                }
            }
        }

        return null;
    }

    private static Vector2 EvaluateUnloadedCatenary(Vector2 p0, Vector2 p1, int lane, float t)
    {
        float sag = lane == 0 ? LaneASag : LaneBSag;
        Vector2 pt = p0.Lerp(p1, t);
        pt.Y += sag * 4f * t * (1f - t);
        return pt;
    }

    private static float ComputeEffectiveLoadDip(float t, float loadDip)
    {
        if (loadDip <= 0f)
            return 0f;
        float edgeTaper = Mathf.Clamp(MathF.Min(t, 1f - t) / 0.12f, 0f, 1f);
        return loadDip * edgeTaper;
    }

    private void ElevateShipUi(NCreature shipNode, bool useDepthSandwich)
    {
        if (!ReferenceEquals(_elevatedShipRef, shipNode))
        {
            _elevatedShipRef = shipNode;
            Node? healthBar = shipNode.GetNodeOrNull("%StateDisplay")
                ?? shipNode.GetNodeOrNull("StateDisplay")
                ?? shipNode.GetNodeOrNull("%HealthBar")
                ?? shipNode.GetNodeOrNull("HealthBar");
            _cachedShipHpCanvas = healthBar as CanvasItem;

            Node? intents = (Node?)shipNode.IntentContainer
                ?? shipNode.GetNodeOrNull("%Intents")
                ?? shipNode.GetNodeOrNull("%IntentContainer")
                ?? shipNode.GetNodeOrNull("Intents");
            _cachedShipIntentCanvas = intents as CanvasItem;
        }

        if (!useDepthSandwich)
        {
            if (_shipUiElevatedByCorsair)
            {
                if (_cachedShipHpCanvas != null && GodotObject.IsInstanceValid(_cachedShipHpCanvas) && _cachedShipHpCanvas.ZAsRelative)
                    _cachedShipHpCanvas.ZIndex = 0;
                if (_cachedShipIntentCanvas != null && GodotObject.IsInstanceValid(_cachedShipIntentCanvas) && _cachedShipIntentCanvas.ZAsRelative)
                    _cachedShipIntentCanvas.ZIndex = 0;
                _shipUiElevatedByCorsair = false;
                BossStateDisplayLayerPatch.Apply(shipNode);
            }
            return;
        }

        _shipUiElevatedByCorsair = true;
        if (_cachedShipHpCanvas != null && GodotObject.IsInstanceValid(_cachedShipHpCanvas))
        {
            if (!_cachedShipHpCanvas.ZAsRelative)
                _cachedShipHpCanvas.ZAsRelative = true;
            if (_cachedShipHpCanvas.ZIndex != ShipUiZIndex)
                _cachedShipHpCanvas.ZIndex = ShipUiZIndex;
        }

        if (_cachedShipIntentCanvas != null && GodotObject.IsInstanceValid(_cachedShipIntentCanvas))
        {
            if (!_cachedShipIntentCanvas.ZAsRelative)
                _cachedShipIntentCanvas.ZAsRelative = true;
            if (_cachedShipIntentCanvas.ZIndex != ShipUiZIndex)
                _cachedShipIntentCanvas.ZIndex = ShipUiZIndex;
        }
    }

    private static Node? FindEncounterSlotsRoot(Node enemyContainer)
    {
        if (enemyContainer.FindChild(ThingsCorsairGalleonEncounter.ShipSlot, recursive: true, owned: false) is Marker2D shipMarker)
            return shipMarker.GetParent();
        return null;
    }

    private bool IsNodeActiveRider(NCreature node)
    {
        for (int i = 0; i < _riders.Count; i++)
        {
            if (_riders[i].BotNode == node)
                return true;
        }
        return false;
    }

    private static int CompareBotDepth(NCreature a, NCreature b)
    {
        int cmpY = a.GlobalPosition.Y.CompareTo(b.GlobalPosition.Y);
        if (cmpY != 0)
            return cmpY;
        int cmpX = a.GlobalPosition.X.CompareTo(b.GlobalPosition.X);
        if (cmpX != 0)
            return cmpX;
        return a.GetInstanceId().CompareTo(b.GetInstanceId());
    }

    private static Vector2 GetNodeScaleFactor(NCreature node)
    {
        if (node.Visuals != null && GodotObject.IsInstanceValid(node.Visuals))
        {
            return new Vector2(MathF.Abs(node.Visuals.Scale.X), MathF.Abs(node.Visuals.Scale.Y));
        }
        return Vector2.One;
    }

    private static Color WithAlpha(Color c, float a)
        => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));
}
