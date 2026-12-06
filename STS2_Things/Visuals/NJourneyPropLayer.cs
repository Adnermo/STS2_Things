using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Features.JourneyProps;

namespace STS2_Things.Visuals;

public readonly record struct JourneyCorridorLightingState(
    Texture2D? WindowMask,
    Texture2D? StainedGlassLight,
    float MoodDay,
    float MoodDusk,
    float MoodNight,
    float DawnCoolBias,
    float EclipseProgress,
    float VanGoghProgress,
    float VanGoghSurge,
    float StainedGlassStrength,
    float RefractPulse,
    Vector2 RayVector,
    float DynamicRayActive,
    float CycleBeamScale,
    float SconceY,
    Vector4 SconceXsA,
    Vector4 SconceXsB,
    float TimeSec,
    float ShadowDirX);

public readonly record struct JourneyTrainLightingState(
    Texture2D? WindowMask,
    float TimeSec,
    float TravelOffset,
    float MotionDirection,
    float PoleSpacing,
    float HorizonY,
    float FloorLightSlopeX,
    bool IsRuined,
    float SconceY,
    float SconceGlowStrength,
    Vector4 SconceXsA,
    Vector4 SconceXsB,
    float ForestTheme = 0.0f,
    Texture2D? ForestCanopyTex = null,
    Texture2D? StoneArchTex = null,
    float EmeraldForestTheme = 0.0f);

public readonly record struct JourneySunAndMoonLightingState(
    Texture2D? WindowMask,
    float TimeSec,
    float TravelOffset,
    float MotionDirection,
    float PoleSpacing,
    float MoonRiseProgress,
    float MoonLuminance,
    float BloodMoonMix,
    float FrostChillMix,
    float DeckWetness,
    float StrikePulse,
    float DawnProgress,
    float SunDaylightMix,
    float SunRiseProgress,
    float SunLuminance,
    float ZenithBlazeMix,
    float SolarScorchMix,
    float DeckHeat,
    float SconceX,
    float SconceY,
    float SconceGlowStrength,
    float EclipseMix = 0.0f,
    float EclipseCoronaBoost = 0.0f);

/// <summary>
/// Background-mounted manager node hosting all destructible Journey architecture, props, and dropped floor pickups
/// inside the active background motion hierarchy (<c>CarriageMotionRoot</c> or <c>CorridorSegment</c>)
/// so props and pickups move 1:1 with carriage sway, camera shake, Sun &amp; Moon tremor, and corridor scroll.
/// Performs semantic pier/window/sill matching plus live global-rect hitbox avoidance against every monster,
/// player, and HUD safe zone, and pushes real-time per-pixel lighting + rotating floor shadows every frame.
/// </summary>
[GlobalClass]
public partial class NJourneyPropLayer : Control
{
    public const string NodeName = "JourneyPropLayer";

    private const float CreatureExclusionPadX = 20f;
    private const float CreatureExclusionPadY = 14f;
    private const float PropExclusionPad = 14f;

    private JourneyPropSceneKind _sceneKind;
    private JourneyCorridorLayoutVariant _corridorLayout = JourneyCorridorLayoutVariant.ThreePier01;
    private CombatState? _boundCombatState;
    private bool _hasSpawnedForCombat;
    private int _deferredWaitFrames;
    private Color _ambientTint = Colors.White;

    private int _activeLightingMode = -1;
    private JourneyCorridorLightingState _lastCorridorLighting;
    private JourneyTrainLightingState _lastTrainLighting;
    private JourneySunAndMoonLightingState _lastSunAndMoonLighting;

    private readonly List<NJourneyPropNode> _propNodes = new();
    private readonly List<NJourneyFloorPickupNode> _pickupNodes = new();

    public JourneyPropSceneKind SceneKind => _sceneKind;
    public JourneyCorridorLayoutVariant CorridorLayout => _corridorLayout;
    public IReadOnlyList<NJourneyPropNode> PropNodes => _propNodes;
    public IReadOnlyList<NJourneyFloorPickupNode> PickupNodes => _pickupNodes;

    public static NJourneyPropLayer EnsureMounted(
        Node hostParent,
        JourneyPropSceneKind sceneKind,
        int insertIndex = -1,
        JourneyCorridorLayoutVariant corridorLayout = JourneyCorridorLayoutVariant.ThreePier01)
    {
        NJourneyPropLayer? existing = hostParent.GetNodeOrNull<NJourneyPropLayer>(NodeName);
        if (existing != null && GodotObject.IsInstanceValid(existing))
        {
            existing.UpdateSceneKind(sceneKind, corridorLayout);
            return existing;
        }

        var layer = new NJourneyPropLayer
        {
            Name = NodeName,
            MouseFilter = MouseFilterEnum.Ignore,
            _sceneKind = sceneKind,
            _corridorLayout = corridorLayout,
        };
        hostParent.AddChild(layer);
        if (insertIndex >= 0 && insertIndex < hostParent.GetChildCount())
            hostParent.MoveChild(layer, insertIndex);

        return layer;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CombatManager.Instance.CombatEnded += OnCombatEnded;
        Callable.From(TryScheduleCombatSpawn).CallDeferred();
    }

    public override void _ExitTree()
    {
        CombatManager.Instance.CombatEnded -= OnCombatEnded;
        ClearVisuals();
    }

    public override void _Process(double delta)
    {
        _ = delta;
        if (_hasSpawnedForCombat)
        {
            SetProcess(false);
            return;
        }

        if (NCombatRoom.Instance == null || !GodotObject.IsInstanceValid(NCombatRoom.Instance))
            return;

        // Wait 2 process frames so NCombatRoom + Boss/Party layout patches finish positioning all monsters & players
        // before sampling live global hitboxes for collision avoidance!
        if (_deferredWaitFrames < 2)
        {
            _deferredWaitFrames++;
            return;
        }

        TrySpawnForActiveCombat();
        SetProcess(false);
    }

    public void UpdateSceneKind(
        JourneyPropSceneKind sceneKind,
        JourneyCorridorLayoutVariant corridorLayout = JourneyCorridorLayoutVariant.ThreePier01)
    {
        _sceneKind = sceneKind;
        _corridorLayout = corridorLayout;
    }

    public void SetAmbientTint(Color tint)
    {
        _ambientTint = tint;
        for (int i = 0; i < _propNodes.Count; i++)
        {
            if (GodotObject.IsInstanceValid(_propNodes[i]))
                _propNodes[i].SetAmbientTint(tint);
        }

        for (int i = 0; i < _pickupNodes.Count; i++)
        {
            if (GodotObject.IsInstanceValid(_pickupNodes[i]))
                _pickupNodes[i].SetAmbientTint(tint);
        }
    }

    public void ApplyCorridorLighting(in JourneyCorridorLightingState state)
    {
        _activeLightingMode = 0;
        _lastCorridorLighting = state;

        for (int i = 0; i < _propNodes.Count; i++)
        {
            if (GodotObject.IsInstanceValid(_propNodes[i]))
                _propNodes[i].ApplyCorridorLighting(state);
        }
    }

    public void ApplyTrainLighting(in JourneyTrainLightingState state)
    {
        _activeLightingMode = 1;
        _lastTrainLighting = state;

        for (int i = 0; i < _propNodes.Count; i++)
        {
            if (GodotObject.IsInstanceValid(_propNodes[i]))
                _propNodes[i].ApplyTrainLighting(state);
        }
    }

    public void ApplySunAndMoonLighting(in JourneySunAndMoonLightingState state)
    {
        _activeLightingMode = 2;
        _lastSunAndMoonLighting = state;

        for (int i = 0; i < _propNodes.Count; i++)
        {
            if (GodotObject.IsInstanceValid(_propNodes[i]))
                _propNodes[i].ApplySunAndMoonLighting(state);
        }
    }

    public void SpawnFloorPickupAt(ThingsFloorPickupInstance pickup, Vector2 propBaseLocalPos, float startHeightPx)
    {
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree())
            return;

        Vector2 landingPos = propBaseLocalPos + new Vector2(0f, 8f);
        foreach (NJourneyFloorPickupNode existing in _pickupNodes)
        {
            if (GodotObject.IsInstanceValid(existing) && existing.Position.DistanceTo(landingPos) < 62f)
                landingPos.X += landingPos.X >= 0f ? -58f : 58f;
        }

        var pickupNode = new NJourneyFloorPickupNode();
        AddChild(pickupNode);
        pickupNode.Initialize(pickup, _boundCombatState, landingPos, startHeightPx);
        pickupNode.SetAmbientTint(_ambientTint);
        _pickupNodes.Add(pickupNode);
    }

    /// <summary>
    /// Deterministically populates visual props &amp; architecture for automated layout/render probes
    /// without requiring a live CombatState.
    /// </summary>
    public List<Rect2> PopulatePreviewProps(
        JourneyPropSceneKind sceneKind,
        uint seed,
        IReadOnlyList<Rect2>? globalExclusionRects = null,
        IReadOnlyList<ThingsJourneyPropSpec>? forcedSpecs = null,
        bool spawnSamplePickups = false,
        JourneyCorridorLayoutVariant? corridorLayoutOverride = null)
    {
        _sceneKind = sceneKind;
        if (corridorLayoutOverride.HasValue)
            _corridorLayout = corridorLayoutOverride.Value;
        _hasSpawnedForCombat = true;
        SetProcess(false);
        ClearVisuals();

        List<ThingsJourneyPropSpec> specs = forcedSpecs != null
            ? forcedSpecs.ToList()
            : ThingsJourneyPropRegistry.RollPropSpecs(sceneKind, seed);

        var exclusions = new List<Rect2>();
        if (globalExclusionRects != null)
            exclusions.AddRange(globalExclusionRects);
        AddHudAndViewportExclusionRects(exclusions);

        List<PlacementResult> placements = SolveNonOverlappingPlacements(
            sceneKind,
            _corridorLayout,
            specs,
            seed,
            exclusions);

        var placedGlobalRects = new List<Rect2>(placements.Count);
        for (int i = 0; i < placements.Count; i++)
        {
            PlacementResult p = placements[i];
            var node = new NJourneyPropNode();
            AddChild(node);
            node.Initialize(this, null, p.Spec, p.Anchor.NominalLocalPos, p.Anchor.DepthScale, p.FlipX);
            SyncCachedLightingToNode(node);
            _propNodes.Add(node);
            placedGlobalRects.Add(p.GlobalRect);

            if (spawnSamplePickups && p.Spec.GuaranteedDrop != JourneyFloorPickupKind.None)
            {
                var samplePickup = new ThingsFloorPickupInstance
                {
                    PickupId = i + 1,
                    SourcePropSlotIndex = i,
                    Kind = p.Spec.GuaranteedDrop == JourneyFloorPickupKind.RandomPotion
                        ? JourneyFloorPickupKind.EnergyCore
                        : p.Spec.GuaranteedDrop,
                    GoldAmount = 16,
                };
                SpawnFloorPickupAt(samplePickup, p.Anchor.NominalLocalPos + new Vector2(88f, 18f), 42f);
            }
        }

        SortChildrenByFloorY();
        return placedGlobalRects;
    }

    private void SyncCachedLightingToNode(NJourneyPropNode node)
    {
        node.SetAmbientTint(_ambientTint);
        switch (_activeLightingMode)
        {
            case 0:
                node.ApplyCorridorLighting(_lastCorridorLighting);
                break;
            case 1:
                node.ApplyTrainLighting(_lastTrainLighting);
                break;
            case 2:
                node.ApplySunAndMoonLighting(_lastSunAndMoonLighting);
                break;
        }
    }

    private void TryScheduleCombatSpawn()
    {
        if (!IsInsideTree() || _hasSpawnedForCombat)
            return;

        if (NCombatRoom.Instance == null || !GodotObject.IsInstanceValid(NCombatRoom.Instance))
            return;

        _deferredWaitFrames = 0;
        SetProcess(true);
    }

    private void TrySpawnForActiveCombat()
    {
        if (_hasSpawnedForCombat || !IsInsideTree())
            return;

        NCombatRoom? room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room) || room.Mode != CombatRoomMode.ActiveCombat)
            return;

        CombatState? combatState = ResolveActiveCombatState(room);
        if (combatState == null)
            return;

        _boundCombatState = combatState;
        _hasSpawnedForCombat = true;
        ClearVisuals();

        if (!STS2_Things.Config.ThingsModConfig.JourneyCombatPropsEnabled)
            return;

        // Read the authoritative deterministic session created during CombatManager.SetUpCombat
        // (or fall back idempotently to deterministic RollPropSpecs for standalone visual probes).
        // NEVER mutate, downgrade, or drop session props based on local viewport or hitboxes!
        if (!ThingsJourneyPropRegistry.TryGetSession(combatState, out ThingsJourneyPropCombatSession? session) ||
            session == null)
        {
            session = ThingsJourneyPropRegistry.GetOrCreateSession(combatState, _sceneKind);
        }

        if (session.Props.Count == 0)
            return;

        // Parallel Forest Train sessions host the 6-car armed consist exclusively inside NJourneyTrainBackground
        // (no extra small floor props cluttering the open deck); this layer still hosts dropped Gold Pouches!
        if (session.IsParallelTrainSession)
        {
            foreach (ThingsFloorPickupInstance pickup in session.Pickups)
            {
                if (pickup.IsConsumed)
                    continue;
                if (pickup.BoundPickupNode != null &&
                    pickup.BoundPickupNode.TryGetTarget(out NJourneyFloorPickupNode? existingPickupNode) &&
                    GodotObject.IsInstanceValid(existingPickupNode))
                {
                    continue;
                }

                SpawnFloorPickupAt(pickup, new Vector2(180f, 128f), 180f);
            }
            return;
        }

        List<Rect2> exclusions = CollectLiveExclusionRects(room);
        List<SessionPropPlacement> placements = SolvePlacementsForSessionProps(
            session.SceneKind,
            _corridorLayout,
            session.Props,
            session.SessionSeed,
            exclusions);

        for (int i = 0; i < placements.Count; i++)
        {
            SessionPropPlacement p = placements[i];
            ThingsPropInstance propInstance = p.Prop;
            if (propInstance.IsBroken)
                continue;

            var propNode = new NJourneyPropNode();
            AddChild(propNode);
            propNode.Initialize(this, propInstance, propInstance.Spec, p.LocalPos, p.DepthScale, p.FlipX);
            SyncCachedLightingToNode(propNode);
            _propNodes.Add(propNode);
        }

        // Materialize any unconsumed pickups from props that broke before this visual layer mounted.
        foreach (ThingsFloorPickupInstance pickup in session.Pickups)
        {
            if (pickup.IsConsumed)
                continue;
            if (pickup.BoundPickupNode != null &&
                pickup.BoundPickupNode.TryGetTarget(out NJourneyFloorPickupNode? existingPickupNode) &&
                GodotObject.IsInstanceValid(existingPickupNode))
            {
                continue;
            }

            Vector2 originPos = Vector2.Zero;
            for (int i = 0; i < placements.Count; i++)
            {
                if (placements[i].Prop.SlotIndex == pickup.SourcePropSlotIndex)
                {
                    originPos = placements[i].LocalPos;
                    break;
                }
            }

            SpawnFloorPickupAt(pickup, originPos, 24f);
        }

        // Depth-sort props by floor Y so closer props render cleanly in front of slightly farther props.
        SortChildrenByFloorY();
    }

    private void SortChildrenByFloorY()
    {
        _propNodes.Sort(static (a, b) => a.Position.Y.CompareTo(b.Position.Y));
        for (int i = 0; i < _propNodes.Count; i++)
        {
            if (GodotObject.IsInstanceValid(_propNodes[i]))
                MoveChild(_propNodes[i], i);
        }
    }

    private void OnCombatEnded(CombatRoom _)
    {
        foreach (NJourneyFloorPickupNode pickupNode in _pickupNodes)
        {
            if (GodotObject.IsInstanceValid(pickupNode))
                pickupNode.PlayCollectedAndRemove();
        }
        _pickupNodes.Clear();
    }

    private void ClearVisuals()
    {
        for (int i = 0; i < _propNodes.Count; i++)
        {
            if (GodotObject.IsInstanceValid(_propNodes[i]))
                _propNodes[i].QueueFree();
        }
        _propNodes.Clear();

        for (int i = 0; i < _pickupNodes.Count; i++)
        {
            if (GodotObject.IsInstanceValid(_pickupNodes[i]))
                _pickupNodes[i].QueueFree();
        }
        _pickupNodes.Clear();
    }

    private static CombatState? ResolveActiveCombatState(NCombatRoom room)
    {
        foreach (NCreature creatureNode in room.CreatureNodes)
        {
            if (GodotObject.IsInstanceValid(creatureNode) && creatureNode.Entity?.CombatState is CombatState cs)
                return cs;
        }
        return null;
    }

    private List<Rect2> CollectLiveExclusionRects(NCombatRoom room)
    {
        var rects = new List<Rect2>();
        foreach (NCreature creatureNode in room.CreatureNodes)
        {
            if (!GodotObject.IsInstanceValid(creatureNode) || !creatureNode.Visible)
                continue;

            Rect2? union = null;
            if (creatureNode.Hitbox != null && GodotObject.IsInstanceValid(creatureNode.Hitbox) && creatureNode.Hitbox.Size.LengthSquared() > 4f)
            {
                union = creatureNode.Hitbox.GetGlobalRect();
            }

            if (creatureNode.Visuals?.Bounds != null &&
                GodotObject.IsInstanceValid(creatureNode.Visuals.Bounds) &&
                creatureNode.Visuals.Bounds.Size.LengthSquared() > 4f)
            {
                Rect2 boundsRect = creatureNode.Visuals.Bounds.GetGlobalRect();
                union = union.HasValue ? union.Value.Merge(boundsRect) : boundsRect;
            }

            if (union.HasValue)
            {
                rects.Add(union.Value.GrowIndividual(
                    CreatureExclusionPadX,
                    CreatureExclusionPadY,
                    CreatureExclusionPadX,
                    CreatureExclusionPadY + 26f)); // also clear creature's bottom HP bar!
            }
        }

        AddHudAndViewportExclusionRects(rects);
        return rects;
    }

    private void AddHudAndViewportExclusionRects(List<Rect2> rects)
    {
        Vector2 vp = GetViewportRect().Size;
        if (vp.X < 320f || vp.Y < 240f)
            vp = new Vector2(1920f, 1080f);

        // Top bar HUD
        rects.Add(new Rect2(0f, 0f, vp.X, vp.Y * 0.088f));
        // Bottom hand fan & combat controls
        rects.Add(new Rect2(0f, vp.Y * 0.785f, vp.X, vp.Y * 0.215f));
        // End Turn button safe box (scaled from 1920x1080 [1560, 790, 340, 175])
        float sx = vp.X / 1920f;
        float sy = vp.Y / 1080f;
        rects.Add(new Rect2(1555f * sx, 785f * sy, 355f * sx, 190f * sy));
    }

    private readonly record struct PlacementResult(
        ThingsJourneyPropSpec Spec,
        JourneyPropAnchorCandidate Anchor,
        bool FlipX,
        Rect2 GlobalRect);

    private readonly record struct SessionPropPlacement(
        ThingsPropInstance Prop,
        Vector2 LocalPos,
        float DepthScale,
        bool FlipX);

    private List<SessionPropPlacement> SolvePlacementsForSessionProps(
        JourneyPropSceneKind sceneKind,
        JourneyCorridorLayoutVariant corridorLayout,
        IReadOnlyList<ThingsPropInstance> sessionProps,
        uint seed,
        List<Rect2> exclusionRects)
    {
        var results = new List<SessionPropPlacement>(sessionProps.Count);
        IReadOnlyList<JourneyPropAnchorCandidate> rawAnchors = ThingsJourneyPropCatalog.GetAnchors(sceneKind, corridorLayout);

        var rng = new Rng(ThingsJourneyPropRegistry.MixHash(seed, 0xA341316Cu));
        var shuffledAnchors = rawAnchors.ToList();
        for (int i = shuffledAnchors.Count - 1; i > 0; i--)
        {
            int j = rng.NextInt(0, i + 1);
            (shuffledAnchors[i], shuffledAnchors[j]) = (shuffledAnchors[j], shuffledAnchors[i]);
        }

        // Prioritize architectural & zone-strict props when claiming anchors, while keeping every
        // session prop's exact Spec, CombatId, HP, and drops 100% immutable.
        List<ThingsPropInstance> orderedProps = sessionProps
            .OrderByDescending(static p => p.Spec.IsArchitecture ? 1 : 0)
            .ThenBy(static p => CountAllowedZones(p.Spec.AllowedZones))
            .ThenByDescending(static p => (int)p.Spec.SizeTier)
            .ThenBy(static p => p.SlotIndex)
            .ToList();

        var usedAnchorIndices = new HashSet<int>();
        var liveExclusions = new List<Rect2>(exclusionRects);
        var bgExclusions = new List<Rect2>();
        Transform2D globalXform = GetGlobalTransform();
        Transform2D invGlobalXform = globalXform.AffineInverse();
        IReadOnlyList<Rect2> bgObstacles = ThingsJourneyPropCatalog.GetBackgroundObstacles(sceneKind, corridorLayout);
        for (int o = 0; o < bgObstacles.Count; o++)
            bgExclusions.Add(TransformRect(globalXform, bgObstacles[o]));

        var workingExclusions = new List<Rect2>(liveExclusions.Count + bgExclusions.Count);
        workingExclusions.AddRange(liveExclusions);
        workingExclusions.AddRange(bgExclusions);

        Vector2 vp = GetViewportRect().Size;
        if (vp.X < 320f || vp.Y < 240f)
            vp = new Vector2(1920f, 1080f);
        Rect2 safeViewport = new(vp.X * 0.028f, vp.Y * 0.092f, vp.X * 0.944f, vp.Y * 0.695f);

        for (int s = 0; s < orderedProps.Count; s++)
        {
            ThingsPropInstance prop = orderedProps[s];
            ThingsJourneyPropSpec spec = prop.Spec;

            if (shuffledAnchors.Count > 0 &&
                TryPlaceSpec(spec, shuffledAnchors, usedAnchorIndices, workingExclusions, safeViewport, out PlacementResult placed, out int anchorIdx))
            {
                results.Add(new SessionPropPlacement(prop, placed.Anchor.NominalLocalPos, placed.Anchor.DepthScale, placed.FlipX));
                usedAnchorIndices.Add(anchorIdx);
                Rect2 padded = placed.GlobalRect.Grow(PropExclusionPad);
                liveExclusions.Add(padded);
                workingExclusions.Add(padded);
                continue;
            }

            // Visual-only fallback for cramped aspect ratios / crowded boards: NEVER drop or downgrade
            // a prop from the deterministic session! Pick the least-overlapping anchor and clamp cleanly
            // into safeViewport bounds so every client can always see and target every session prop.
            SessionPropPlacement fallback = PlaceSessionPropWithViewportClamp(
                prop,
                s,
                shuffledAnchors,
                usedAnchorIndices,
                liveExclusions,
                bgExclusions,
                safeViewport,
                globalXform,
                invGlobalXform,
                out int chosenIdx,
                out Rect2 placedGlobalRect);

            results.Add(fallback);
            if (chosenIdx >= 0)
                usedAnchorIndices.Add(chosenIdx);
            Rect2 fallbackPadded = placedGlobalRect.Grow(PropExclusionPad);
            liveExclusions.Add(fallbackPadded);
            workingExclusions.Add(fallbackPadded);
        }

        return results;
    }

    private SessionPropPlacement PlaceSessionPropWithViewportClamp(
        ThingsPropInstance prop,
        int orderIndex,
        IReadOnlyList<JourneyPropAnchorCandidate> anchors,
        HashSet<int> usedAnchorIndices,
        IReadOnlyList<Rect2> liveExclusions,
        IReadOnlyList<Rect2> bgExclusions,
        Rect2 safeViewport,
        Transform2D globalXform,
        Transform2D invGlobalXform,
        out int bestAnchorIdx,
        out Rect2 bestGlobalRect)
    {
        ThingsJourneyPropSpec spec = prop.Spec;
        Vector2 aspectRatioSize = EstimateNominalSize(spec);

        bestAnchorIdx = -1;
        Vector2 bestLocalPos = Vector2.Zero;
        float bestDepthScale = 0.94f;
        bool bestFlipX = false;
        bestGlobalRect = default;
        float bestScore = float.PositiveInfinity;

        for (int pass = 0; pass < 2; pass++)
        {
            bool allowReusedAnchor = pass == 1;
            for (int i = 0; i < anchors.Count; i++)
            {
                if (!allowReusedAnchor && usedAnchorIndices.Contains(i))
                    continue;

                JourneyPropAnchorCandidate anchor = anchors[i];
                float depthScale = Math.Clamp(anchor.DepthScale, 0.72f, 1.18f);
                Vector2 size = aspectRatioSize * depthScale;

                Vector2 clampedLocalPos = ClampLocalOriginToSafeViewport(
                    anchor.NominalLocalPos,
                    size,
                    safeViewport,
                    globalXform,
                    invGlobalXform,
                    out Rect2 clampedGlobalRect,
                    out float clampShiftPx);

                float score = 0f;
                if (IsWallMountZone(anchor.Zone) != spec.IsWallMounted)
                    score += 1_000_000f;
                if ((spec.AllowedZones & anchor.Zone) == 0)
                    score += spec.IsArchitecture ? 40_000f : 12_000f;
                if (spec.RequiresWallBacking && !anchor.HasWallBacking)
                    score += 25_000f;
                if (spec.SizeTier > anchor.MaxSizeTier)
                    score += 8_000f;

                for (int e = 0; e < liveExclusions.Count; e++)
                    score += ComputeIntersectionArea(clampedGlobalRect, liveExclusions[e]) * 4.0f;

                for (int b = 0; b < bgExclusions.Count; b++)
                    score += ComputeIntersectionArea(clampedGlobalRect, bgExclusions[b]) * 1.5f;

                score += clampShiftPx * 25f;

                if (score < bestScore)
                {
                    bestScore = score;
                    bestAnchorIdx = i;
                    bestLocalPos = clampedLocalPos;
                    bestDepthScale = depthScale;
                    bestFlipX = spec.AllowFlipX && anchor.PreferFlipX;
                    bestGlobalRect = clampedGlobalRect;
                }
            }

            if (bestAnchorIdx >= 0)
                break;
        }

        if (bestAnchorIdx < 0)
        {
            float spreadX = (orderIndex - 1) * 320f;
            float baseY = spec.IsWallMounted ? -220f : -24f;
            Vector2 size = aspectRatioSize * bestDepthScale;
            bestLocalPos = ClampLocalOriginToSafeViewport(
                new Vector2(spreadX, baseY),
                size,
                safeViewport,
                globalXform,
                invGlobalXform,
                out bestGlobalRect,
                out _);
        }

        return new SessionPropPlacement(prop, bestLocalPos, bestDepthScale, bestFlipX);
    }

    private static Vector2 ClampLocalOriginToSafeViewport(
        Vector2 localOrigin,
        Vector2 localSize,
        Rect2 safeViewport,
        Transform2D globalXform,
        Transform2D invGlobalXform,
        out Rect2 clampedGlobalRect,
        out float clampShiftPx)
    {
        Rect2 localRect = new(
            localOrigin.X - localSize.X * 0.5f,
            localOrigin.Y - localSize.Y,
            localSize.X,
            localSize.Y);
        Rect2 globalRect = TransformRect(globalXform, localRect);

        Vector2 deltaGlobal = Vector2.Zero;
        if (globalRect.Size.X <= safeViewport.Size.X)
        {
            if (globalRect.Position.X < safeViewport.Position.X)
                deltaGlobal.X = safeViewport.Position.X - globalRect.Position.X;
            else if (globalRect.End.X > safeViewport.End.X)
                deltaGlobal.X = safeViewport.End.X - globalRect.End.X;
        }
        else
        {
            deltaGlobal.X = safeViewport.GetCenter().X - globalRect.GetCenter().X;
        }

        if (globalRect.Size.Y <= safeViewport.Size.Y)
        {
            if (globalRect.Position.Y < safeViewport.Position.Y)
                deltaGlobal.Y = safeViewport.Position.Y - globalRect.Position.Y;
            else if (globalRect.End.Y > safeViewport.End.Y)
                deltaGlobal.Y = safeViewport.End.Y - globalRect.End.Y;
        }
        else
        {
            deltaGlobal.Y = safeViewport.GetCenter().Y - globalRect.GetCenter().Y;
        }

        clampShiftPx = deltaGlobal.Length();
        if (clampShiftPx <= 0.01f)
        {
            clampedGlobalRect = globalRect;
            return localOrigin;
        }

        Vector2 clampedLocal = invGlobalXform * ((globalXform * localOrigin) + deltaGlobal);
        Rect2 clampedLocalRect = new(
            clampedLocal.X - localSize.X * 0.5f,
            clampedLocal.Y - localSize.Y,
            localSize.X,
            localSize.Y);
        clampedGlobalRect = TransformRect(globalXform, clampedLocalRect);
        return clampedLocal;
    }

    private static float ComputeIntersectionArea(Rect2 a, Rect2 b)
    {
        float w = MathF.Min(a.End.X, b.End.X) - MathF.Max(a.Position.X, b.Position.X);
        if (w <= 0f)
            return 0f;
        float h = MathF.Min(a.End.Y, b.End.Y) - MathF.Max(a.Position.Y, b.Position.Y);
        return h > 0f ? w * h : 0f;
    }

    private static bool IsWallMountZone(JourneyPropPlacementZone zone) =>
        (zone & (JourneyPropPlacementZone.CorridorWallMount |
                 JourneyPropPlacementZone.CorridorWallMountFlat |
                 JourneyPropPlacementZone.TrainWallMount)) != 0;

    private List<PlacementResult> SolveNonOverlappingPlacements(
        JourneyPropSceneKind sceneKind,
        JourneyCorridorLayoutVariant corridorLayout,
        IReadOnlyList<ThingsJourneyPropSpec> desiredSpecs,
        uint seed,
        List<Rect2> exclusionRects)
    {
        var results = new List<PlacementResult>(desiredSpecs.Count);
        IReadOnlyList<JourneyPropAnchorCandidate> rawAnchors = ThingsJourneyPropCatalog.GetAnchors(sceneKind, corridorLayout);
        if (rawAnchors.Count == 0)
            return results;

        var rng = new Rng(ThingsJourneyPropRegistry.MixHash(seed, 0xA341316Cu));
        var shuffledAnchors = rawAnchors.ToList();
        for (int i = shuffledAnchors.Count - 1; i > 0; i--)
        {
            int j = rng.NextInt(0, i + 1);
            (shuffledAnchors[i], shuffledAnchors[j]) = (shuffledAnchors[j], shuffledAnchors[i]);
        }

        // Prioritize zone-strict architectural structures first so pillars, window benches, tables,
        // and breach railings claim their exact natural architectural spots before freestanding clutter!
        List<ThingsJourneyPropSpec> orderedSpecs = desiredSpecs
            .OrderByDescending(static s => s.IsArchitecture ? 1 : 0)
            .ThenBy(static s => CountAllowedZones(s.AllowedZones))
            .ThenByDescending(static s => (int)s.SizeTier)
            .ToList();

        var usedAnchorIndices = new HashSet<int>();
        var usedSpecIds = new HashSet<string>(StringComparer.Ordinal);
        var workingExclusions = new List<Rect2>(exclusionRects);
        Transform2D globalXform = GetGlobalTransform();
        IReadOnlyList<Rect2> bgObstacles = ThingsJourneyPropCatalog.GetBackgroundObstacles(sceneKind, corridorLayout);
        for (int o = 0; o < bgObstacles.Count; o++)
            workingExclusions.Add(TransformRect(globalXform, bgObstacles[o]));

        Vector2 vp = GetViewportRect().Size;
        if (vp.X < 320f || vp.Y < 240f)
            vp = new Vector2(1920f, 1080f);
        Rect2 safeViewport = new(vp.X * 0.028f, vp.Y * 0.092f, vp.X * 0.944f, vp.Y * 0.695f);

        for (int s = 0; s < orderedSpecs.Count; s++)
        {
            ThingsJourneyPropSpec candidateSpec = orderedSpecs[s];
            if (usedSpecIds.Contains(candidateSpec.Id))
                continue;

            if (TryPlaceSpec(candidateSpec, shuffledAnchors, usedAnchorIndices, workingExclusions, safeViewport, out PlacementResult placed, out int anchorIdx))
            {
                results.Add(placed);
                usedAnchorIndices.Add(anchorIdx);
                usedSpecIds.Add(placed.Spec.Id);
                workingExclusions.Add(placed.GlobalRect.Grow(PropExclusionPad));
                continue;
            }

            // Smart size-tier downgrade fallback: Large -> Medium -> Small before skipping!
            for (int tier = (int)candidateSpec.SizeTier - 1; tier >= 0; tier--)
            {
                ThingsJourneyPropSpec? smaller = ThingsJourneyPropRegistry.PickDowngradedSpec(
                    sceneKind,
                    (JourneyPropSizeTier)tier,
                    candidateSpec.IsFunctional,
                    usedSpecIds,
                    ThingsJourneyPropRegistry.MixHash(seed, (uint)((s + 1) * 97 + tier)),
                    wallMountedFilter: candidateSpec.IsWallMounted);

                if (smaller == null)
                    continue;

                if (TryPlaceSpec(smaller, shuffledAnchors, usedAnchorIndices, workingExclusions, safeViewport, out PlacementResult smallerPlaced, out int smallAnchorIdx))
                {
                    results.Add(smallerPlaced);
                    usedAnchorIndices.Add(smallAnchorIdx);
                    usedSpecIds.Add(smallerPlaced.Spec.Id);
                    workingExclusions.Add(smallerPlaced.GlobalRect.Grow(PropExclusionPad));
                    break;
                }
            }
        }

        return results;
    }

    private bool TryPlaceSpec(
        ThingsJourneyPropSpec spec,
        IReadOnlyList<JourneyPropAnchorCandidate> anchors,
        HashSet<int> usedAnchorIndices,
        IReadOnlyList<Rect2> exclusions,
        Rect2 safeViewport,
        out PlacementResult result,
        out int chosenIndex)
    {
        Vector2 aspectRatioSize = EstimateNominalSize(spec);
        Transform2D globalXform = GetGlobalTransform();

        // Pass 0: strict semantic zone match (e.g. Pillar -> Pillar, WindowBay -> WindowBay, SeaEdge -> SeaEdge)
        // Pass 1 (non-architectural fallback only): allow compatible floor/flank spots if all primary zones are blocked
        int passCount = spec.IsArchitecture ? 1 : 2;
        for (int pass = 0; pass < passCount; pass++)
        {
            bool strictZone = pass == 0;
            for (int i = 0; i < anchors.Count; i++)
            {
                if (usedAnchorIndices.Contains(i))
                    continue;

                JourneyPropAnchorCandidate anchor = anchors[i];
                if (IsWallMountZone(anchor.Zone) != spec.IsWallMounted)
                    continue;
                if (spec.SizeTier > anchor.MaxSizeTier)
                    continue;
                if (spec.RequiresWallBacking && !anchor.HasWallBacking)
                    continue;
                if (strictZone && (spec.AllowedZones & anchor.Zone) == 0)
                    continue;

                Vector2 size = aspectRatioSize * Math.Clamp(anchor.DepthScale, 0.72f, 1.18f);
                Rect2 localRect = new(
                    anchor.NominalLocalPos.X - size.X * 0.5f,
                    anchor.NominalLocalPos.Y - size.Y,
                    size.X,
                    size.Y);

                Rect2 globalRect = TransformRect(globalXform, localRect);

                // Must fit cleanly within the visible 16:9 / current viewport safe zone
                if (!safeViewport.Encloses(globalRect))
                    continue;

                bool overlaps = false;
                for (int e = 0; e < exclusions.Count; e++)
                {
                    if (globalRect.Intersects(exclusions[e]))
                    {
                        overlaps = true;
                        break;
                    }
                }

                if (overlaps)
                    continue;

                bool flipX = spec.AllowFlipX && anchor.PreferFlipX;
                result = new PlacementResult(spec, anchor, flipX, globalRect);
                chosenIndex = i;
                return true;
            }
        }

        result = default;
        chosenIndex = -1;
        return false;
    }

    private static int CountAllowedZones(JourneyPropPlacementZone zones)
    {
        int bits = (int)zones;
        int count = 0;
        while (bits != 0)
        {
            bits &= bits - 1;
            count++;
        }
        return count;
    }

    private static Vector2 EstimateNominalSize(ThingsJourneyPropSpec spec)
    {
        Texture2D? tex = ResourceLoader.Load<Texture2D>(spec.TexturePath, null, ResourceLoader.CacheMode.Reuse);
        if (tex != null)
        {
            Vector2 ts = tex.GetSize();
            if (ts.Y > 1f)
                return new Vector2(spec.NominalHeightPx * (ts.X / ts.Y), spec.NominalHeightPx);
        }

        return new Vector2(spec.NominalHeightPx * 0.85f, spec.NominalHeightPx);
    }

    private static Rect2 TransformRect(Transform2D xform, Rect2 localRect)
    {
        Vector2 p0 = xform * localRect.Position;
        Vector2 p1 = xform * new Vector2(localRect.End.X, localRect.Position.Y);
        Vector2 p2 = xform * new Vector2(localRect.Position.X, localRect.End.Y);
        Vector2 p3 = xform * localRect.End;

        float minX = MathF.Min(MathF.Min(p0.X, p1.X), MathF.Min(p2.X, p3.X));
        float minY = MathF.Min(MathF.Min(p0.Y, p1.Y), MathF.Min(p2.Y, p3.Y));
        float maxX = MathF.Max(MathF.Max(p0.X, p1.X), MathF.Max(p2.X, p3.X));
        float maxY = MathF.Max(MathF.Max(p0.Y, p1.Y), MathF.Max(p2.Y, p3.Y));
        return new Rect2(minX, minY, maxX - minX, maxY - minY);
    }
}
