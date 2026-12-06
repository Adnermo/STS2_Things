using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using STS2_Things.Config;
using STS2_Things.Platform;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Visuals;

/// <summary>
/// 35mm documentary North Atlantic Realism creature ambience and combat VFX suite mounted on
/// 想象之兽's <see cref="NCreature"/> while in Realism Form (现实之兽):
///   - Persistent behind-body grounded presence (<c>ZIndex = -1</c>, ZERO glowing magic halos or circles):
///     cold drifting sea-spray mist wisps, fine slanting Atlantic rain streaks, and wet seawater droplets
///     shedding realistically off the humpback whale's flanks.
///   - <see cref="PlayShutterLockVfx"/> -&gt; <see cref="NRealismShutterLockVfx"/> (0.28s optical camera-shutter flash &amp; viewfinder focus-box lock)
///   - <see cref="PlayRealismSlamVfx"/> -&gt; <see cref="NRealismSlamVfx"/> (pressurized North Atlantic water-arc shockwave &amp; ocean spray; scales heavier on finale breach)
///   - <see cref="PlayRealismTideVfx"/> -&gt; <see cref="NRealismTideVfx"/> (alternating left/right cold Atlantic wave-sheet splash streaks)
///   - <see cref="PlayRealismHurtVfx"/> -&gt; <see cref="NRealismHurtVfx"/> (ballistic sea-water droplet &amp; mist recoil scatter).
/// Strictly ZERO per-frame heap allocations in every <c>_Draw()</c> method!
/// </summary>
[GlobalClass]
public partial class NRealismBeastTheatreProps : Node2D
{
    public const string NodeName = "RealismBeastTheatreProps";

    internal static readonly Color DeepAtlantic = new(0.09f, 0.17f, 0.21f, 1.0f);
    internal static readonly Color StormTeal = new(0.24f, 0.36f, 0.41f, 1.0f);
    internal static readonly Color SeaMistSilver = new(0.76f, 0.82f, 0.86f, 1.0f);
    internal static readonly Color SeaFoamWhite = new(0.90f, 0.94f, 0.96f, 1.0f);
    internal static readonly Color OpticalFlashWhite = new(0.96f, 0.98f, 1.00f, 1.0f);
    internal static readonly Color ShutterSlate = new(0.14f, 0.17f, 0.21f, 1.0f);

    private float _elapsed;
    private float _mistPhase;
    private float _rainPhase;
    private float _dripPhase;
    private float _realismWeight;
    private float _visibilityAlpha;
    private float? _morphRevealOverride;
    private float? _deterministicTime;
    private float _pulseEnergy;
    private float _hurtRecoil;
    private float _redrawAccum;
    private bool _lastLowPerf;

    private readonly NRealismTheatreStage.PuffQuadBatch _softMistBatch = new(12);
    private readonly NRealismTheatreStage.PuffQuadBatch _sprayPlumeBatch = new(12);
    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(256, 512);
    private readonly Vector2[] _rainPtsThin = new Vector2[18 * 2];
    private readonly Color[] _rainColsThin = new Color[18];
    private readonly Vector2[] _rainPtsMed = new Vector2[18 * 2];
    private readonly Color[] _rainColsMed = new Color[18];
    private readonly Vector2[] _dripPts = new Vector2[10 * 2];
    private readonly Color[] _dripCols = new Color[10];

    public bool IsRealismPropsActive => _realismWeight > 0.02f;

    public float RealismWeight => _realismWeight;

    public static void SyncOnCreature(Creature? creature, bool active)
    {
        NCreature? node = ResolveCreatureNode(creature);
        if (node == null)
            return;

        SyncOnCreatureNode(node, active, active ? 1.0f : 0.0f);
    }

    public static void SetMorphReveal(Creature? creature, float reveal, bool reverse)
    {
        NCreature? node = ResolveCreatureNode(creature);
        if (node == null)
            return;

        float clamped = Godot.Mathf.Clamp(reveal, 0f, 1f);
        float effectiveAlpha = reverse ? (1.0f - clamped) : clamped;
        NRealismBeastTheatreProps? existing = FindOnNode(node);
        if (existing == null)
        {
            if (effectiveAlpha <= 0.01f)
                return;

            existing = EnsureAttachedNode(node);
            if (existing == null)
                return;
        }

        existing.SetMorphReveal(effectiveAlpha);
    }

    public static void PlayShutterLockVfx(Creature? bossCreature)
    {
        NCreature? bossNode = ResolveCreatureNode(bossCreature);
        FindOnNode(bossNode)?.TriggerPulse(1.12f);
        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (container == null)
            return;

        Vector2 originGlobal = NStarryBeastVfx.ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(0f, -310f));
        Vector2 localPos = NStarryBeastVfx.ToContainerLocal(container, originGlobal);
        var vfx = NRealismShutterLockVfx.Create(localPos);
        container.AddChild(vfx);
    }

    public static void PlayRealismSlamVfx(Creature? bossCreature, IReadOnlyList<Node2D> targetNodes, bool isFinaleBreach)
    {
        NCreature? bossNode = ResolveCreatureNode(bossCreature);
        FindOnNode(bossNode)?.TriggerPulse(isFinaleBreach ? 1.55f : 1.18f);
        NGame.Instance?.ScreenShake(
            isFinaleBreach ? ShakeStrength.Strong : ShakeStrength.Medium,
            isFinaleBreach ? ShakeDuration.Normal : ShakeDuration.Short);

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (container == null)
            return;

        int spawned = 0;
        if (targetNodes != null)
        {
            for (int i = 0; i < targetNodes.Count; i++)
            {
                Node2D? target = targetNodes[i];
                if (target == null || !GodotObject.IsInstanceValid(target))
                    continue;

                Vector2 targetGlobal = ResolveTargetNodeCenter(bossNode, target);
                Vector2 localPos = NStarryBeastVfx.ToContainerLocal(container, targetGlobal);
                var vfx = NRealismSlamVfx.Create(localPos, isFinaleBreach, variantSeed: i);
                container.AddChild(vfx);
                spawned++;
            }
        }

        if (spawned == 0)
        {
            Vector2 fallbackGlobal = NStarryBeastVfx.ResolveTargetCenter(bossNode, ResolvePrimaryPlayerNode());
            Vector2 localPos = NStarryBeastVfx.ToContainerLocal(container, fallbackGlobal);
            var vfx = NRealismSlamVfx.Create(localPos, isFinaleBreach, variantSeed: 0);
            container.AddChild(vfx);
        }
    }

    public static void PlayRealismTideVfx(Creature? bossCreature, IReadOnlyList<Node2D> targetNodes, int beat)
    {
        NCreature? bossNode = ResolveCreatureNode(bossCreature);
        int normalizedBeat = beat & 1;
        FindOnNode(bossNode)?.TriggerPulse(normalizedBeat == 0 ? 0.96f : 1.24f);
        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (container == null)
            return;

        int spawned = 0;
        if (targetNodes != null)
        {
            for (int i = 0; i < targetNodes.Count; i++)
            {
                Node2D? target = targetNodes[i];
                if (target == null || !GodotObject.IsInstanceValid(target))
                    continue;

                Vector2 targetGlobal = ResolveTargetNodeCenter(bossNode, target);
                Vector2 localPos = NStarryBeastVfx.ToContainerLocal(container, targetGlobal);
                var vfx = NRealismTideVfx.Create(localPos, normalizedBeat, variantSeed: i);
                container.AddChild(vfx);
                spawned++;
            }
        }

        if (spawned == 0)
        {
            Vector2 fallbackGlobal = NStarryBeastVfx.ResolveTargetCenter(bossNode, ResolvePrimaryPlayerNode());
            Vector2 localPos = NStarryBeastVfx.ToContainerLocal(container, fallbackGlobal);
            var vfx = NRealismTideVfx.Create(localPos, normalizedBeat, variantSeed: 0);
            container.AddChild(vfx);
        }
    }

    public static void PlayRealismHurtVfx(Creature? bossCreature)
    {
        NCreature? bossNode = ResolveCreatureNode(bossCreature);
        FindOnNode(bossNode)?.TriggerHurtRecoil(1.05f);

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (container == null)
            return;

        Vector2 originGlobal = NStarryBeastVfx.ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(0f, -295f));
        Vector2 localPos = NStarryBeastVfx.ToContainerLocal(container, originGlobal);
        var vfx = NRealismHurtVfx.Create(localPos);
        container.AddChild(vfx);
    }

    public static NRealismBeastTheatreProps? EnsureAttached(Creature? creature) =>
        EnsureAttachedNode(ResolveCreatureNode(creature));

    public static NRealismBeastTheatreProps? Find(Creature? creature) =>
        FindOnNode(ResolveCreatureNode(creature));

    public static NRealismBeastTheatreProps AttachOnVisualHost(Node2D visualHost, Vector2 localCenter, bool active = true)
    {
        ArgumentNullException.ThrowIfNull(visualHost);

        NRealismBeastTheatreProps? existing = visualHost.GetNodeOrNull<NRealismBeastTheatreProps>(NodeName);
        if (existing == null || !GodotObject.IsInstanceValid(existing))
        {
            existing = new NRealismBeastTheatreProps
            {
                Name = NodeName,
                Position = localCenter,
                ZIndex = -1,
            };
            visualHost.AddChild(existing);
            visualHost.MoveChild(existing, 0);
        }

        float w = active ? 1.0f : 0.0f;
        existing._realismWeight = w;
        existing._visibilityAlpha = w;
        existing.SetVisibleIfChanged(w > 0.01f);
        existing._redrawAccum = NRealismTheatreStage.LowPerfRedrawInterval;
        existing.UpdateProcessingState();
        existing.QueueRedraw();
        return existing;
    }

    internal static NRealismBeastTheatreProps? EnsureAttachedNode(NCreature? creatureNode)
    {
        if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode))
            return null;

        NRealismBeastTheatreProps? existing = creatureNode.GetNodeOrNull<NRealismBeastTheatreProps>(NodeName);
        if (existing != null && GodotObject.IsInstanceValid(existing))
            return existing;

        existing = new NRealismBeastTheatreProps
        {
            Name = NodeName,
            Position = new Vector2(12f, -328f),
            ZIndex = -1,
            Visible = false,
            _realismWeight = 0f,
            _visibilityAlpha = 0f,
        };
        creatureNode.AddChild(existing);
        creatureNode.MoveChild(existing, 0);
        return existing;
    }

    internal static NRealismBeastTheatreProps? FindOnNode(NCreature? creatureNode)
    {
        if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode))
            return null;

        NRealismBeastTheatreProps? existing = creatureNode.GetNodeOrNull<NRealismBeastTheatreProps>(NodeName);
        return existing != null && GodotObject.IsInstanceValid(existing) ? existing : null;
    }

    internal static NRealismBeastTheatreProps? SyncOnCreatureNode(NCreature? creatureNode, bool active, float weight = 1.0f)
    {
        if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode))
            return null;

        float targetW = active ? Godot.Mathf.Clamp(weight, 0f, 1f) : 0f;
        NRealismBeastTheatreProps? existing = FindOnNode(creatureNode);
        if (existing == null)
        {
            if (!active && targetW <= 0.01f)
                return null;

            existing = EnsureAttachedNode(creatureNode);
            if (existing == null)
                return null;
        }

        existing.SetRealismWeight(targetW);
        return existing;
    }

    private static NCreature? ResolveCreatureNode(Creature? creature)
    {
        if (creature == null)
            return null;
        NCreature? node = Sts2VersionSeam.GetCreatureNode(creature) ?? creature.GetCreatureNode();
        return node != null && GodotObject.IsInstanceValid(node) ? node : null;
    }

    private static Vector2 ResolveTargetNodeCenter(NCreature? bossNode, CanvasItem targetNode)
    {
        if (targetNode is NCreature nc)
            return NStarryBeastVfx.ResolveTargetCenter(bossNode, nc);
        if (targetNode is Node2D node2D)
            return node2D.GlobalPosition + new Vector2(0f, -115f);
        return NStarryBeastVfx.ResolveTargetCenter(bossNode, null);
    }

    private static NCreature? ResolvePrimaryPlayerNode()
    {
        if (NCombatRoom.Instance is not { } room)
            return null;

        foreach (NCreature node in room.CreatureNodes)
        {
            if (GodotObject.IsInstanceValid(node) &&
                node.IsInsideTree() &&
                node.Entity != null &&
                node.Entity.IsPlayer &&
                node.Entity.IsAlive)
            {
                return node;
            }
        }

        return null;
    }

    private void SetVisibleIfChanged(bool wantVisible)
    {
        if (Visible != wantVisible)
            Visible = wantVisible;
    }

    private bool ShouldSleep()
    {
        float target = _morphRevealOverride ?? _realismWeight;
        if (_deterministicTime.HasValue)
            return !Visible && target <= 0.001f && _visibilityAlpha <= 0.001f;

        return target <= 0.001f &&
               _visibilityAlpha <= 0.001f &&
               _pulseEnergy <= 0.001f &&
               _hurtRecoil <= 0.001f;
    }

    private void UpdateProcessingState()
    {
        bool shouldRun = !ShouldSleep();
        if (IsProcessing() != shouldRun)
            SetProcess(shouldRun);
    }

    public override void _Ready()
    {
        _lastLowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        _redrawAccum = NRealismTheatreStage.LowPerfRedrawInterval;
        UpdateProcessingState();
        if (Visible)
            QueueRedraw();
    }

    public void SetRealismWeight(float weight)
    {
        _realismWeight = Godot.Mathf.Clamp(weight, 0f, 1f);
        _redrawAccum = NRealismTheatreStage.LowPerfRedrawInterval;
        if (_morphRevealOverride.HasValue)
        {
            _visibilityAlpha = _morphRevealOverride.Value;
            SetVisibleIfChanged(_visibilityAlpha > 0.01f);
            UpdateProcessingState();
            QueueRedraw();
            return;
        }

        if (_deterministicTime.HasValue || !IsInsideTree())
        {
            _visibilityAlpha = _realismWeight;
            SetVisibleIfChanged(_visibilityAlpha > 0.01f);
            UpdateProcessingState();
            QueueRedraw();
            return;
        }

        if (_realismWeight > 0.01f)
            SetVisibleIfChanged(true);
        UpdateProcessingState();
        QueueRedraw();
    }

    public void SetMorphReveal(float? reveal01)
    {
        _morphRevealOverride = reveal01.HasValue ? Godot.Mathf.Clamp(reveal01.Value, 0f, 1f) : null;
        _visibilityAlpha = _morphRevealOverride ?? _realismWeight;
        SetVisibleIfChanged(_visibilityAlpha > 0.01f);
        _redrawAccum = NRealismTheatreStage.LowPerfRedrawInterval;
        UpdateProcessingState();
        QueueRedraw();
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTime = timeSeconds;
        _redrawAccum = NRealismTheatreStage.LowPerfRedrawInterval;
        if (timeSeconds.HasValue)
        {
            SyncAnchorToSpineChest();
            _visibilityAlpha = _morphRevealOverride ?? _realismWeight;
            SetVisibleIfChanged(_visibilityAlpha > 0.01f);
            UpdateProcessingState();
            QueueRedraw();
            return;
        }

        UpdateProcessingState();
    }

    public void TriggerPulse(float strength = 1.0f)
    {
        float clamped = Godot.Mathf.Clamp(strength, 0.1f, 1.65f);
        _pulseEnergy = Godot.Mathf.Clamp(MathF.Max(_pulseEnergy, clamped), 0f, 1.65f);
        _redrawAccum = NRealismTheatreStage.LowPerfRedrawInterval;
        UpdateProcessingState();
        if (Visible)
        {
            SyncAnchorToSpineChest();
            QueueRedraw();
        }
    }

    public void TriggerHurtRecoil(float intensity = 1.0f)
    {
        float clamped = Godot.Mathf.Clamp(intensity, 0.2f, 1.5f);
        _hurtRecoil = Godot.Mathf.Clamp(MathF.Max(_hurtRecoil, clamped), 0f, 1.5f);
        _pulseEnergy = Godot.Mathf.Clamp(MathF.Max(_pulseEnergy, clamped * 0.85f), 0f, 1.65f);
        _redrawAccum = NRealismTheatreStage.LowPerfRedrawInterval;
        UpdateProcessingState();
        if (Visible)
        {
            SyncAnchorToSpineChest();
            QueueRedraw();
        }
    }

    private void SyncAnchorToSpineChest()
    {
        if (GetParent() is not NCreature bossNode || !GodotObject.IsInstanceValid(bossNode) || !bossNode.IsInsideTree())
            return;

        Vector2 chestGlobal = NStarryBeastVfx.ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(12f, -328f));
        Vector2 localChest = NStarryBeastVfx.ToContainerLocal(bossNode, chestGlobal);
        if (Position.DistanceSquaredTo(localChest) > 0.25f)
            Position = localChest;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool wasVisible = Visible;
        if (!_deterministicTime.HasValue)
        {
            _elapsed += dt;
            // Integrate monotonic phase accumulators so decaying pulse/hurt NEVER drives particles backward!
            float pulseNow = Godot.Mathf.Clamp(_pulseEnergy, 0f, 1.65f);
            float hurtNow = Godot.Mathf.Clamp(_hurtRecoil, 0f, 1.5f);
            _mistPhase += dt * (1.0f + 0.55f * pulseNow + 0.45f * hurtNow);
            _rainPhase += dt * (1.0f + 0.30f * pulseNow);
            _dripPhase += dt * (1.0f + 0.45f * pulseNow + 0.35f * hurtNow);

            _pulseEnergy = _pulseEnergy > 0.001f ? Godot.Mathf.MoveToward(_pulseEnergy, 0f, dt * 1.85f) : 0f;
            _hurtRecoil = _hurtRecoil > 0.001f ? Godot.Mathf.MoveToward(_hurtRecoil, 0f, dt * 2.90f) : 0f;

            if (_morphRevealOverride.HasValue)
            {
                _visibilityAlpha = _morphRevealOverride.Value;
                SetVisibleIfChanged(_visibilityAlpha > 0.01f);
            }
            else
            {
                _visibilityAlpha = Godot.Mathf.MoveToward(_visibilityAlpha, _realismWeight, dt * 3.2f);
                SetVisibleIfChanged(_visibilityAlpha > 0.005f);
            }
        }

        if (ShouldSleep())
        {
            SetVisibleIfChanged(false);
            SetProcess(false);
            return;
        }

        if (Visible)
        {
            bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
            if (!_deterministicTime.HasValue && lowPerf && lowPerf == _lastLowPerf && wasVisible)
            {
                _redrawAccum += dt;
                if (_redrawAccum < NRealismTheatreStage.LowPerfRedrawInterval)
                    return;
                _redrawAccum = 0f;
            }
            else
            {
                _redrawAccum = 0f;
                _lastLowPerf = lowPerf;
            }

            SyncAnchorToSpineChest();
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        float a = _visibilityAlpha;
        if (a <= 0.008f)
            return;

        // Strictly photorealistic grounded North Atlantic sea-spray mist & rain shedding off the whale's wet flanks
        // Batched via PuffQuadBatch + DrawMultilineColors + CanvasTriBatch (6 icalls vs 63, ZERO DrawSetTransform!)
        float t = _deterministicTime ?? _elapsed;
        float mistClock = _deterministicTime ?? _mistPhase;
        float rainClock = _deterministicTime ?? _rainPhase;
        float dripClock = _deterministicTime ?? _dripPhase;
        float pulse = Godot.Mathf.Clamp(_pulseEnergy, 0f, 1.65f);
        float hurt = Godot.Mathf.Clamp(_hurtRecoil, 0f, 1.5f);
        float spread = _morphRevealOverride.HasValue ? Godot.Mathf.Lerp(0.32f, 1.0f, a) : 1.0f;
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;

        Rid canvasRid = GetCanvasItem();
        Rid softMistRid = NRealismTheatreStage.GetSoftMistTextureRid();
        Rid sprayPlumeRid = NRealismTheatreStage.GetSprayPlumeTextureRid();

        // 1. 8 (Low-Perf: 5) cold translucent feathered sea-spray mist wisps -> 2 batched icalls!
        _softMistBatch.Clear();
        _sprayPlumeBatch.Clear();
        int mistCount = lowPerf ? 5 : 8;
        for (int i = 0; i < mistCount; i++)
        {
            float h1 = NRealismTheatreStage.HashUnit(i * 23 + 7);
            float h2 = NRealismTheatreStage.HashUnit(i * 41 + 19);
            float baseSpeed = 0.14f + (i % 3) * 0.045f;
            float cyc = NRealismTheatreStage.Wrap01(mistClock * baseSpeed + h1);

            float env = MathF.Sin(cyc * MathF.PI);
            float mistAlpha = (0.052f + 0.036f * h2 + 0.034f * MathF.Min(pulse + hurt * 0.6f, 1.25f)) * env * a;
            if (mistAlpha <= 0.004f)
                continue;

            float startX = Godot.Mathf.Lerp(-170f, 120f, h1) * spread;
            float startY = Godot.Mathf.Lerp(-120f, 118f, h2) * spread;
            float cx = startX + cyc * (128f + h2 * 52f) * spread;
            float cy = startY + cyc * 24f + MathF.Sin(t * 1.4f + i * 1.9f) * 8f;
            float stretch = 1.0f + 0.14f * MathF.Min(pulse, 1.2f);
            float rx = (46f + (i % 3) * 18f) * (0.76f + 0.48f * cyc) * 1.32f * stretch * spread;
            float ry = (13f + (i % 2) * 7f) * (0.84f + 0.34f * cyc) * 1.55f * spread;
            float rot = 0.12f + (h1 - 0.5f) * 0.22f + cyc * 0.09f;
            Vector2 center = new(cx, cy);

            _softMistBatch.Add(canvasRid, softMistRid, center, rx * 1.18f, ry * 1.20f, rot,
                WithAlpha(SeaMistSilver, mistAlpha * 0.48f));
            _sprayPlumeBatch.Add(canvasRid, sprayPlumeRid, center, rx, ry, rot,
                WithAlpha(SeaMistSilver, mistAlpha));
        }
        _softMistBatch.Flush(canvasRid, softMistRid);
        _sprayPlumeBatch.Flush(canvasRid, sprayPlumeRid);

        // 2. 18 (Low-Perf: 10) fine slanting rain droplets -> 2 DrawMultilineColors icalls!
        int rainCount = lowPerf ? 10 : 18;
        int thinCount = 0;
        int medCount = 0;
        for (int i = 0; i < rainCount; i++)
        {
            float h1 = NRealismTheatreStage.HashUnit(i * 31 + 11);
            float h2 = NRealismTheatreStage.HashUnit(i * 53 + 29);
            float h3 = NRealismTheatreStage.HashUnit(i * 71 + 3);

            float baseSpeed = 0.88f + h3 * 0.42f;
            float cyc = NRealismTheatreStage.Wrap01(rainClock * baseSpeed + h1 * 2.7f);

            float env = MathF.Sin(cyc * MathF.PI);
            float dropAlpha = (0.14f + 0.12f * h3 + 0.05f * MathF.Min(pulse, 1.0f)) * env * a;
            if (dropAlpha <= 0.01f)
                continue;

            float x = (Godot.Mathf.Lerp(-265f, 225f, h2) + cyc * 92f) * spread;
            float y = Godot.Mathf.Lerp(-210f, 190f, cyc) * spread;
            float len = (16f + h3 * 16f) * (1.0f + 0.24f * MathF.Min(pulse, 1.2f));
            Vector2 p0 = new(x, y);
            Vector2 p1 = new(x + len * 0.37f, y + len * 0.93f);
            Color col = WithAlpha(SeaMistSilver, dropAlpha);
            if (h3 < 0.5f)
            {
                _rainPtsThin[thinCount * 2] = p0;
                _rainPtsThin[thinCount * 2 + 1] = p1;
                _rainColsThin[thinCount++] = col;
            }
            else
            {
                _rainPtsMed[medCount * 2] = p0;
                _rainPtsMed[medCount * 2 + 1] = p1;
                _rainColsMed[medCount++] = col;
            }
        }
        if (thinCount > 0)
            DrawMultilineColors(_rainPtsThin.AsSpan(0, thinCount * 2), _rainColsThin.AsSpan(0, thinCount), 1.16f, true);
        if (medCount > 0)
            DrawMultilineColors(_rainPtsMed.AsSpan(0, medCount * 2), _rainColsMed.AsSpan(0, medCount), 1.39f, true);

        // 3. 10 (Low-Perf: 6) cold seawater drip beads -> 1 DrawMultilineColors + 1 CanvasTriBatch icall!
        int dripCount = lowPerf ? 6 : 10;
        int dripLineCount = 0;
        _triBatch.Clear();
        float tailBoost = 1.0f + 0.28f * MathF.Min(pulse + hurt * 0.5f, 1.2f);
        for (int i = 0; i < dripCount; i++)
        {
            float h1 = NRealismTheatreStage.HashUnit(i * 37 + 5);
            float h2 = NRealismTheatreStage.HashUnit(i * 61 + 17);
            float baseSpeed = 0.42f + h2 * 0.28f;
            float cyc = NRealismTheatreStage.Wrap01(dripClock * baseSpeed + h1 * 3.1f);

            float env = Godot.Mathf.SmoothStep(0.0f, 0.14f, cyc) * (1.0f - Godot.Mathf.SmoothStep(0.64f, 1.0f, cyc));
            float beadAlpha = (0.28f + 0.16f * MathF.Min(pulse + hurt * 0.5f, 1.2f)) * env * a;
            if (beadAlpha <= 0.01f)
                continue;

            float x = (Godot.Mathf.Lerp(-185f, 185f, h1) + cyc * 34f) * spread;
            float y = (Godot.Mathf.Lerp(-24f, 88f, h2) + cyc * cyc * 145f) * spread;
            Vector2 pos = new(x, y);
            float r = (1.8f + h2 * 1.7f) * (1.0f - 0.35f * cyc);
            _dripPts[dripLineCount * 2] = pos + new Vector2(-3.5f * cyc * tailBoost, -10.0f * cyc * tailBoost);
            _dripPts[dripLineCount * 2 + 1] = pos;
            _dripCols[dripLineCount++] = WithAlpha(SeaMistSilver, beadAlpha * 0.65f);
            _triBatch.AddDisc(canvasRid, pos, r, WithAlpha(SeaFoamWhite, beadAlpha), 10);
        }
        if (dripLineCount > 0)
            DrawMultilineColors(_dripPts.AsSpan(0, dripLineCount * 2), _dripCols.AsSpan(0, dripLineCount), 1.15f, true);
        _triBatch.Flush(canvasRid);
    }

    internal static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Godot.Mathf.Clamp(a, 0f, 1f));
}

/// <summary>
/// Crisp 0.28s 35mm optical camera-shutter flash + brief SLR autofocus corner-bracket lock snap
/// right around the Boss (<see cref="NRealismBeastTheatreProps.PlayShutterLockVfx"/>).
/// Strictly ZERO per-frame heap allocations in <c>_Draw()</c>.
/// </summary>
public partial class NRealismShutterLockVfx : Node2D
{
    private const float DurationSec = 0.28f;
    private const int HexSegs = 6;

    private readonly Vector2[] _hexPts = new Vector2[HexSegs + 1];
    private readonly Vector2[] _cornerBuf = new Vector2[3];
    private readonly Vector2[] _reticlePts = new Vector2[8];

    private float _elapsed;
    private float _redrawAccum;
    private float? _deterministicProgress;

    public static NRealismShutterLockVfx Create(Vector2 localPos)
    {
        return new NRealismShutterLockVfx
        {
            Position = localPos,
            ZAsRelative = false,
            ZIndex = 46,
            ProcessMode = ProcessModeEnum.Always,
        };
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Godot.Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
        {
            SetProcess(false);
            return;
        }

        float dt = (float)delta;
        _elapsed += dt;
        if (_elapsed >= DurationSec)
        {
            this.QueueFreeSafely();
            return;
        }

        if (ThingsPerfProfile.IsLowPerfEnabled)
        {
            _redrawAccum += dt;
            if (_redrawAccum < NRealismTheatreStage.LowPerfRedrawInterval)
                return;
            _redrawAccum = 0f;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _deterministicProgress ?? Godot.Mathf.Clamp(_elapsed / DurationSec, 0f, 1f);
        float fadeOut = 1.0f - Godot.Mathf.SmoothStep(0.64f, 1.0f, p);
        if (fadeOut <= 0.005f)
            return;

        // 1. Brief clean optical shutter flash pulse (0.00..0.44) — translucent crisp white-silver, never whiteout!
        float flashEnv = Godot.Mathf.SmoothStep(0.0f, 0.09f, p) * (1.0f - Godot.Mathf.SmoothStep(0.14f, 0.52f, p));
        if (flashEnv > 0.008f)
        {
            float flashR = Godot.Mathf.Lerp(95f, 235f, p);
            DrawCircle(Vector2.Zero, flashR, NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaMistSilver, 0.14f * flashEnv));
            DrawCircle(Vector2.Zero, flashR * 0.56f, NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.OpticalFlashWhite, 0.22f * flashEnv));
        }

        // 2. Rapidly snapping 6-blade hexagonal optical shutter iris ring
        float irisEase = 1.0f - (1.0f - p) * (1.0f - p);
        float irisR = Godot.Mathf.Lerp(178f, 108f, irisEase);
        float irisRot = p * 0.58f;
        for (int i = 0; i <= HexSegs; i++)
        {
            float ang = irisRot + (i % HexSegs) * (MathF.Tau / HexSegs);
            _hexPts[i] = new Vector2(MathF.Cos(ang) * irisR, MathF.Sin(ang) * irisR);
        }
        DrawPolyline(_hexPts, NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.ShutterSlate, 0.45f * fadeOut), 4.2f, true);
        DrawPolyline(_hexPts, NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.OpticalFlashWhite, 0.84f * fadeOut), 1.8f, true);

        // 3. Contracting 35mm SLR autofocus corner-bracket frame snapping onto the Boss!
        float snapT = Godot.Mathf.Clamp(p / 0.42f, 0f, 1f);
        float snapEase = 1.0f - (1.0f - snapT) * (1.0f - snapT) * (1.0f - snapT);
        float lockFlash = Godot.Mathf.SmoothStep(0.28f, 0.40f, p) * (1.0f - Godot.Mathf.SmoothStep(0.42f, 0.72f, p));

        float halfW = Godot.Mathf.Lerp(256f, 174f, snapEase);
        float halfH = Godot.Mathf.Lerp(164f, 110f, snapEase);
        float arm = 34f;
        Color bracketCol = NRealismBeastTheatreProps.SeaMistSilver.Lerp(NRealismBeastTheatreProps.OpticalFlashWhite, 0.45f + 0.55f * lockFlash);
        Color drawCol = NRealismBeastTheatreProps.WithAlpha(bracketCol, (0.76f + 0.24f * lockFlash) * fadeOut);
        float bw = 2.4f + 1.2f * lockFlash;

        // Top-left ┌
        _cornerBuf[0] = new Vector2(-halfW, -halfH + arm);
        _cornerBuf[1] = new Vector2(-halfW, -halfH);
        _cornerBuf[2] = new Vector2(-halfW + arm, -halfH);
        DrawPolyline(_cornerBuf, drawCol, bw, true);

        // Top-right ┐
        _cornerBuf[0] = new Vector2(halfW - arm, -halfH);
        _cornerBuf[1] = new Vector2(halfW, -halfH);
        _cornerBuf[2] = new Vector2(halfW, -halfH + arm);
        DrawPolyline(_cornerBuf, drawCol, bw, true);

        // Bottom-left └
        _cornerBuf[0] = new Vector2(-halfW, halfH - arm);
        _cornerBuf[1] = new Vector2(-halfW, halfH);
        _cornerBuf[2] = new Vector2(-halfW + arm, halfH);
        DrawPolyline(_cornerBuf, drawCol, bw, true);

        // Bottom-right ┘
        _cornerBuf[0] = new Vector2(halfW - arm, halfH);
        _cornerBuf[1] = new Vector2(halfW, halfH);
        _cornerBuf[2] = new Vector2(halfW, halfH - arm);
        DrawPolyline(_cornerBuf, drawCol, bw, true);

        // Minimalist SLR optical center autofocus reticle ticks -> 1 DrawMultiline icall
        float cGap = 9f;
        float cLen = 19f;
        Color retCol = NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.OpticalFlashWhite, (0.58f + 0.36f * lockFlash) * fadeOut);
        _reticlePts[0] = new Vector2(-cLen, 0f);
        _reticlePts[1] = new Vector2(-cGap, 0f);
        _reticlePts[2] = new Vector2(cGap, 0f);
        _reticlePts[3] = new Vector2(cLen, 0f);
        _reticlePts[4] = new Vector2(0f, -cLen);
        _reticlePts[5] = new Vector2(0f, -cGap);
        _reticlePts[6] = new Vector2(0f, cGap);
        _reticlePts[7] = new Vector2(0f, cLen);
        DrawMultiline(_reticlePts, retCol, 1.5f, true);
        DrawArc(Vector2.Zero, 26f + 6f * (1f - snapEase), 0f, MathF.Tau, 24, retCol, 1.25f, true);
    }
}

/// <summary>
/// Pressurized North Atlantic cold ocean-spray burst, dark slate-teal water-arc shockwave, and wet mist
/// impact VFX (<see cref="NRealismBeastTheatreProps.PlayRealismSlamVfx"/>). Scales heavier when
/// <c>isFinaleBreach</c> is true! Strictly ZERO per-frame heap allocations in <c>_Draw()</c>.
/// </summary>
public partial class NRealismSlamVfx : Node2D
{
    private const float StandardDurationSec = 0.66f;
    private const float BreachDurationSec = 0.86f;
    private const int ArcSteps = 18;
    private const int MaxDrops = 34;

    private readonly Vector2[] _outerArc = new Vector2[ArcSteps + 1];
    private readonly Vector2[] _innerArc = new Vector2[ArcSteps + 1];
    private readonly Vector2[] _dropPtsThin = new Vector2[MaxDrops * 2];
    private readonly Color[] _dropColsThin = new Color[MaxDrops];
    private readonly Vector2[] _dropPtsMed = new Vector2[MaxDrops * 2];
    private readonly Color[] _dropColsMed = new Color[MaxDrops];
    private readonly NRealismTheatreStage.PuffQuadBatch _softMistBatch = new(12);
    private readonly NRealismTheatreStage.PuffQuadBatch _sprayPlumeBatch = new(12);
    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 3072);

    private bool _isFinaleBreach;
    private int _variantSeed;
    private float _elapsed;
    private float _redrawAccum;
    private float? _deterministicProgress;

    public static NRealismSlamVfx Create(Vector2 localPos, bool isFinaleBreach, int variantSeed = 0)
    {
        return new NRealismSlamVfx
        {
            Position = localPos,
            ZAsRelative = false,
            ZIndex = 46,
            ProcessMode = ProcessModeEnum.Always,
            _isFinaleBreach = isFinaleBreach,
            _variantSeed = variantSeed,
        };
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Godot.Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
        {
            SetProcess(false);
            return;
        }

        float dt = (float)delta;
        _elapsed += dt;
        float dur = _isFinaleBreach ? BreachDurationSec : StandardDurationSec;
        if (_elapsed >= dur)
        {
            this.QueueFreeSafely();
            return;
        }

        if (ThingsPerfProfile.IsLowPerfEnabled)
        {
            _redrawAccum += dt;
            if (_redrawAccum < NRealismTheatreStage.LowPerfRedrawInterval)
                return;
            _redrawAccum = 0f;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float dur = _isFinaleBreach ? BreachDurationSec : StandardDurationSec;
        float p = _deterministicProgress ?? Godot.Mathf.Clamp(_elapsed / dur, 0f, 1f);
        float fadeOut = 1.0f - Godot.Mathf.SmoothStep(0.54f, 1.0f, p);
        if (fadeOut <= 0.005f)
            return;

        float scale = _isFinaleBreach ? 1.38f : 1.0f;
        float ease = 1.0f - MathF.Pow(1.0f - p, 2.5f);
        Rid canvasRid = GetCanvasItem();

        // 1. Expanding wet-basalt ground impact splash rings + 2. Water-arc shockwaves -> 1 CanvasTriBatch icall!
        _triBatch.Clear();
        Vector2 footPos = new(0f, 92f);
        float ringR = Godot.Mathf.Lerp(26f, 195f * scale, ease);
        _triBatch.AddFeatheredEllipticalArc(
            canvasRid, footPos, ringR, 0.26f, 0f, MathF.Tau, 30,
            NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.DeepAtlantic, 0.56f * fadeOut),
            8.5f * fadeOut * scale + 1.5f);
        _triBatch.AddFeatheredEllipticalArc(
            canvasRid, footPos, ringR * 0.88f, 0.26f, 0f, MathF.Tau, 28,
            NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaFoamWhite, 0.78f * fadeOut),
            4.2f * fadeOut * scale + 1.0f);
        if (_isFinaleBreach)
        {
            float outerRingR = Godot.Mathf.Lerp(42f, 255f, ease);
            _triBatch.AddFeatheredEllipticalArc(
                canvasRid, footPos, outerRingR, 0.26f, 0f, MathF.Tau, 32,
                NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaMistSilver, 0.54f * fadeOut),
                5.0f * fadeOut + 1.0f);
        }

        float headT = Godot.Mathf.Clamp(p / 0.32f, 0f, 1f);
        float headEase = 1.0f - MathF.Pow(1.0f - headT, 3.0f);
        float tailT = Godot.Mathf.Clamp((p - 0.16f) / 0.72f, 0f, 1f);
        float tailEase = tailT * tailT;

        float startAng = -2.28f;
        float endAng = 0.42f;
        float curStart = Godot.Mathf.Lerp(startAng, endAng, tailEase);
        float curEnd = Godot.Mathf.Lerp(startAng, endAng, headEase);

        if (curEnd - curStart > 0.04f)
        {
            Vector2 arcCenter = new(32f * scale, 48f);
            float baseR = 148f * scale;
            AddWaterRibbonArc(canvasRid, arcCenter, baseR, curStart, curEnd, 42f * scale * fadeOut, NRealismBeastTheatreProps.DeepAtlantic, 0.72f * fadeOut, p);
            AddWaterRibbonArc(canvasRid, arcCenter, baseR + 6f * scale, curStart, curEnd, 26f * scale * fadeOut, NRealismBeastTheatreProps.StormTeal, 0.82f * fadeOut, p + 0.4f);
            AddWaterRibbonArc(canvasRid, arcCenter, baseR + 14f * scale, curStart, curEnd, 11f * scale * fadeOut, NRealismBeastTheatreProps.SeaFoamWhite, 0.90f * fadeOut, p + 0.8f);

            if (_isFinaleBreach)
            {
                AddWaterRibbonArc(canvasRid, arcCenter + new Vector2(-18f, -22f), baseR * 1.20f, curStart, curEnd, 34f * fadeOut, NRealismBeastTheatreProps.DeepAtlantic, 0.56f * fadeOut, p + 0.2f);
                AddWaterRibbonArc(canvasRid, arcCenter + new Vector2(-18f, -22f), baseR * 1.24f, curStart, curEnd, 14f * fadeOut, NRealismBeastTheatreProps.SeaFoamWhite, 0.86f * fadeOut, p + 0.6f);
            }
        }
        _triBatch.Flush(canvasRid);

        // 3. Billowing feathered cold saltwater mist clouds -> 2 PuffQuadBatch icalls (ZERO DrawSetTransform!)
        Rid softMistRid = NRealismTheatreStage.GetSoftMistTextureRid();
        Rid sprayPlumeRid = NRealismTheatreStage.GetSprayPlumeTextureRid();
        _softMistBatch.Clear();
        _sprayPlumeBatch.Clear();
        int mistCount = _isFinaleBreach ? 9 : 6;
        for (int i = 0; i < mistCount; i++)
        {
            float h1 = NRealismTheatreStage.HashUnit(i * 29 + _variantSeed * 13 + 5);
            float h2 = NRealismTheatreStage.HashUnit(i * 47 + _variantSeed * 7 + 11);
            float spreadX = Godot.Mathf.Lerp(-125f, 125f, h1) * scale * ease;
            float riseY = 64f - (48f + h2 * 120f) * scale * ease;
            float rx = (34f + h2 * 28f) * scale * (0.72f + 0.58f * ease) * 1.38f;
            float ry = (16f + h1 * 14f) * scale * (0.72f + 0.48f * ease) * 1.58f;
            float rot = (h1 - 0.5f) * 0.52f + 0.14f * ease;
            float mAlpha = (0.17f + 0.09f * h2) * fadeOut;
            Vector2 center = new(spreadX, riseY);

            _softMistBatch.Add(canvasRid, softMistRid, center, rx * 1.18f, ry * 1.18f, rot,
                NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaMistSilver, mAlpha * 0.46f));
            _sprayPlumeBatch.Add(canvasRid, sprayPlumeRid, center, rx, ry, rot,
                NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaMistSilver, mAlpha * 1.12f));
        }
        _softMistBatch.Flush(canvasRid, softMistRid);
        _sprayPlumeBatch.Flush(canvasRid, sprayPlumeRid);

        // 4. Ballistic ocean-spray droplets & pressurized cold seawater streaks -> 2 DrawMultilineColors + 1 CanvasTriBatch!
        int dropCount = _isFinaleBreach ? 34 : 22;
        int thinCount = 0;
        int medCount = 0;
        _triBatch.Clear();
        const float gravity = 430f;
        float tSim = p * dur;
        for (int i = 0; i < dropCount; i++)
        {
            float h1 = NRealismTheatreStage.HashUnit(i * 19 + _variantSeed * 23 + 3);
            float h2 = NRealismTheatreStage.HashUnit(i * 37 + _variantSeed * 17 + 9);
            float h3 = NRealismTheatreStage.HashUnit(i * 59 + _variantSeed * 11 + 15);

            float ang = Godot.Mathf.Lerp(-MathF.PI * 0.94f, -MathF.PI * 0.06f, h1);
            float speed = (118f + h2 * 185f) * scale;
            (float sinA, float cosA) = MathF.SinCos(ang);
            float vx = cosA * speed;
            float vy = sinA * speed;

            Vector2 pos = new(vx * tSim, 54f + vy * tSim + 0.5f * gravity * tSim * tSim);
            Vector2 vel = new(vx, vy + gravity * tSim);
            Vector2 vDir = vel.LengthSquared() > 1f ? vel.Normalized() : Vector2.Up;

            float dropAlpha = (0.64f + 0.30f * h3) * fadeOut;
            float streakLen = (9f + h3 * 18f) * scale * fadeOut;
            Color dCol = (i % 3 == 0)
                ? NRealismBeastTheatreProps.SeaFoamWhite
                : ((i % 3 == 1) ? NRealismBeastTheatreProps.SeaMistSilver : NRealismBeastTheatreProps.StormTeal);
            Color sCol = NRealismBeastTheatreProps.WithAlpha(dCol, dropAlpha * 0.82f);

            if (h3 < 0.5f)
            {
                _dropPtsThin[thinCount * 2] = pos - vDir * streakLen;
                _dropPtsThin[thinCount * 2 + 1] = pos;
                _dropColsThin[thinCount++] = sCol;
            }
            else
            {
                _dropPtsMed[medCount * 2] = pos - vDir * streakLen;
                _dropPtsMed[medCount * 2 + 1] = pos;
                _dropColsMed[medCount++] = sCol;
            }

            _triBatch.AddDisc(canvasRid, pos, (2.2f + h3 * 2.8f) * scale * fadeOut,
                NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaFoamWhite, dropAlpha), 10);
        }
        if (thinCount > 0)
            DrawMultilineColors(_dropPtsThin.AsSpan(0, thinCount * 2), _dropColsThin.AsSpan(0, thinCount), 2.25f * fadeOut + 0.5f, true);
        if (medCount > 0)
            DrawMultilineColors(_dropPtsMed.AsSpan(0, medCount * 2), _dropColsMed.AsSpan(0, medCount), 3.15f * fadeOut + 0.5f, true);
        _triBatch.Flush(canvasRid);
    }

    private void AddWaterRibbonArc(Rid canvasRid, Vector2 center, float radius, float a0, float a1, float maxWidth, Color color, float alpha, float phase)
    {
        if (maxWidth < 0.8f || alpha <= 0.005f)
            return;

        for (int i = 0; i <= ArcSteps; i++)
        {
            float u = i / (float)ArcSteps;
            float ang = Godot.Mathf.Lerp(a0, a1, u);
            float taper = MathF.Sin(u * MathF.PI);
            float halfW = maxWidth * 0.5f * (0.16f + 0.84f * MathF.Pow(taper, 0.70f));
            float chop = MathF.Sin(u * 14f - phase * 10f) * 4.5f;
            (float sinA, float cosA) = MathF.SinCos(ang);
            Vector2 dir = new(cosA, sinA);
            float rMid = MathF.Max(halfW + 4f, radius + chop);
            _outerArc[i] = center + dir * (rMid + halfW);
            _innerArc[i] = center + dir * (rMid - halfW);
        }

        _triBatch.AddQuadStrip(canvasRid, _outerArc, _innerArc, ArcSteps, NRealismBeastTheatreProps.WithAlpha(color, alpha));
    }
}

/// <summary>
/// Alternating left/right cold North Atlantic wave-sheet splash streaks across target nodes
/// (<see cref="NRealismBeastTheatreProps.PlayRealismTideVfx"/>, <c>beat = 0 / 1</c>).
/// Strictly ZERO per-frame heap allocations in <c>_Draw()</c>.
/// </summary>
public partial class NRealismTideVfx : Node2D
{
    private const float DurationSec = 0.60f;
    private const int SheetSteps = 18;
    private const int SprayCount = 16;

    private readonly Vector2[] _topPts = new Vector2[SheetSteps + 1];
    private readonly Vector2[] _botPts = new Vector2[SheetSteps + 1];
    private readonly Vector2[] _dropPtsThin = new Vector2[SprayCount * 2];
    private readonly Color[] _dropColsThin = new Color[SprayCount];
    private readonly Vector2[] _dropPtsMed = new Vector2[SprayCount * 2];
    private readonly Color[] _dropColsMed = new Color[SprayCount];
    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(512, 1536);

    private int _beat;
    private int _variantSeed;
    private float _elapsed;
    private float _redrawAccum;
    private float? _deterministicProgress;

    public static NRealismTideVfx Create(Vector2 localPos, int beat, int variantSeed = 0)
    {
        return new NRealismTideVfx
        {
            Position = localPos,
            ZAsRelative = false,
            ZIndex = 46,
            ProcessMode = ProcessModeEnum.Always,
            _beat = beat & 1,
            _variantSeed = variantSeed,
        };
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Godot.Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
        {
            SetProcess(false);
            return;
        }

        float dt = (float)delta;
        _elapsed += dt;
        if (_elapsed >= DurationSec)
        {
            this.QueueFreeSafely();
            return;
        }

        if (ThingsPerfProfile.IsLowPerfEnabled)
        {
            _redrawAccum += dt;
            if (_redrawAccum < NRealismTheatreStage.LowPerfRedrawInterval)
                return;
            _redrawAccum = 0f;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _deterministicProgress ?? Godot.Mathf.Clamp(_elapsed / DurationSec, 0f, 1f);
        float fadeOut = 1.0f - Godot.Mathf.SmoothStep(0.56f, 1.0f, p);
        if (fadeOut <= 0.005f)
            return;

        Rid canvasRid = GetCanvasItem();
        // Beat 0: right-to-left storm surge (-1); Beat 1: back-lash left-to-right (+1)
        float sweepDir = _beat == 0 ? -1.0f : 1.0f;
        float slantY = _beat == 0 ? -0.18f : 0.16f;

        float headT = Godot.Mathf.Clamp(p / 0.34f, 0f, 1f);
        float headEase = 1.0f - MathF.Pow(1.0f - headT, 2.8f);
        float tailT = Godot.Mathf.Clamp((p - 0.14f) / 0.76f, 0f, 1f);
        float tailEase = tailT * tailT;

        float xStart = -sweepDir * 195f;
        float xEnd = sweepDir * 205f;
        float curTailX = Godot.Mathf.Lerp(xStart, xEnd, tailEase);
        float curHeadX = Godot.Mathf.Lerp(xStart, xEnd, headEase);

        _triBatch.Clear();
        if (MathF.Abs(curHeadX - curTailX) > 6f)
        {
            AddWaveSheet(canvasRid, curTailX, curHeadX, slantY, 34f * fadeOut, 6f, NRealismBeastTheatreProps.DeepAtlantic, 0.72f * fadeOut, p);
            AddWaveSheet(canvasRid, curTailX, curHeadX, slantY, 21f * fadeOut, 0f, NRealismBeastTheatreProps.StormTeal, 0.84f * fadeOut, p + 0.35f);
            AddWaveSheet(canvasRid, curTailX, curHeadX, slantY, 8.5f * fadeOut, -8f, NRealismBeastTheatreProps.SeaFoamWhite, 0.92f * fadeOut, p + 0.70f);
        }
        _triBatch.Flush(canvasRid);

        // Fast horizontal-whipped saltwater spray streaks & cold splash droplets -> 2 DrawMultilineColors + 1 CanvasTriBatch!
        Vector2 dir = new Vector2(sweepDir, slantY + 0.14f * p).Normalized();
        float travelEase = 1.0f - (1.0f - p) * (1.0f - p);
        int thinCount = 0;
        int medCount = 0;
        _triBatch.Clear();
        for (int i = 0; i < SprayCount; i++)
        {
            float h1 = NRealismTheatreStage.HashUnit(i * 23 + _beat * 41 + _variantSeed * 7 + 5);
            float h2 = NRealismTheatreStage.HashUnit(i * 43 + _beat * 19 + _variantSeed * 11 + 13);
            float h3 = NRealismTheatreStage.HashUnit(i * 61 + _beat * 31 + 3);

            float travel = Godot.Mathf.Lerp(-140f, 185f + h2 * 70f, travelEase) * sweepDir;
            float yOff = Godot.Mathf.Lerp(-82f, 78f, h1) + travel * slantY + p * p * 36f;
            Vector2 pos = new(travel, yOff);

            float len = (18f + h3 * 26f) * fadeOut;
            float alpha = (0.58f + 0.34f * h3) * fadeOut;
            Color c = (i % 2 == 0) ? NRealismBeastTheatreProps.SeaFoamWhite : NRealismBeastTheatreProps.SeaMistSilver;
            Color sCol = NRealismBeastTheatreProps.WithAlpha(c, alpha * 0.82f);
            if (h3 < 0.5f)
            {
                _dropPtsThin[thinCount * 2] = pos - dir * len;
                _dropPtsThin[thinCount * 2 + 1] = pos;
                _dropColsThin[thinCount++] = sCol;
            }
            else
            {
                _dropPtsMed[medCount * 2] = pos - dir * len;
                _dropPtsMed[medCount * 2 + 1] = pos;
                _dropColsMed[medCount++] = sCol;
            }
            _triBatch.AddDisc(canvasRid, pos, (1.8f + h3 * 2.0f) * fadeOut,
                NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.OpticalFlashWhite, alpha), 10);
        }
        if (thinCount > 0)
            DrawMultilineColors(_dropPtsThin.AsSpan(0, thinCount * 2), _dropColsThin.AsSpan(0, thinCount), 1.95f, true);
        if (medCount > 0)
            DrawMultilineColors(_dropPtsMed.AsSpan(0, medCount * 2), _dropColsMed.AsSpan(0, medCount), 2.65f, true);
        _triBatch.Flush(canvasRid);
    }

    private void AddWaveSheet(Rid canvasRid, float x0, float x1, float slantY, float maxHeight, float yBias, Color color, float alpha, float phase)
    {
        if (maxHeight < 0.8f || alpha <= 0.005f)
            return;

        for (int i = 0; i <= SheetSteps; i++)
        {
            float u = i / (float)SheetSteps;
            float x = Godot.Mathf.Lerp(x0, x1, u);
            float env = MathF.Sin(u * MathF.PI);
            float halfH = maxHeight * 0.5f * (0.14f + 0.86f * MathF.Pow(env, 0.65f));
            float wave = MathF.Sin(u * 12f - phase * 14f) * 9.5f * env;
            float cy = x * slantY + yBias + wave;
            _topPts[i] = new Vector2(x, cy - halfH);
            _botPts[i] = new Vector2(x, cy + halfH);
        }

        _triBatch.AddQuadStrip(canvasRid, _topPts, _botPts, SheetSteps, NRealismBeastTheatreProps.WithAlpha(color, alpha));
    }
}

/// <summary>
/// Crisp 0.48s realistic sea-water droplet &amp; cold mist scatter burst when 想象之兽 takes damage
/// in Realism Form (<see cref="NRealismBeastTheatreProps.PlayRealismHurtVfx"/>).
/// Strictly ZERO per-frame heap allocations in <c>_Draw()</c>.
/// </summary>
public partial class NRealismHurtVfx : Node2D
{
    private const float DurationSec = 0.48f;
    private const int DropCount = 20;

    private readonly Vector2[] _dropPtsThin = new Vector2[DropCount * 2];
    private readonly Color[] _dropColsThin = new Color[DropCount];
    private readonly Vector2[] _dropPtsMed = new Vector2[DropCount * 2];
    private readonly Color[] _dropColsMed = new Color[DropCount];
    private readonly NRealismTheatreStage.PuffQuadBatch _softMistBatch = new(8);
    private readonly NRealismTheatreStage.PuffQuadBatch _sprayPlumeBatch = new(8);
    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(320, 960);

    private float _elapsed;
    private float _redrawAccum;
    private float? _deterministicProgress;

    public static NRealismHurtVfx Create(Vector2 localPos)
    {
        return new NRealismHurtVfx
        {
            Position = localPos,
            ZAsRelative = false,
            ZIndex = 46,
            ProcessMode = ProcessModeEnum.Always,
        };
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Godot.Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
        {
            SetProcess(false);
            return;
        }

        float dt = (float)delta;
        _elapsed += dt;
        if (_elapsed >= DurationSec)
        {
            this.QueueFreeSafely();
            return;
        }

        if (ThingsPerfProfile.IsLowPerfEnabled)
        {
            _redrawAccum += dt;
            if (_redrawAccum < NRealismTheatreStage.LowPerfRedrawInterval)
                return;
            _redrawAccum = 0f;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _deterministicProgress ?? Godot.Mathf.Clamp(_elapsed / DurationSec, 0f, 1f);
        float fade = 1.0f - Godot.Mathf.SmoothStep(0.42f, 1.0f, p);
        if (fade <= 0.005f)
            return;

        float ease = 1.0f - MathF.Pow(1.0f - p, 2.4f);
        Rid canvasRid = GetCanvasItem();

        // 1. Subtle pressurized cold saltwater impact mist ring
        DrawArc(
            Vector2.Zero,
            Godot.Mathf.Lerp(16f, 114f, ease),
            0f,
            MathF.Tau,
            24,
            NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaMistSilver, 0.48f * fade),
            4.2f * fade + 0.8f,
            true);

        // 2. 6 feathered cold saltwater mist puffs scattering outward -> 2 PuffQuadBatch icalls!
        Rid softMistRid = NRealismTheatreStage.GetSoftMistTextureRid();
        Rid sprayPlumeRid = NRealismTheatreStage.GetSprayPlumeTextureRid();
        _softMistBatch.Clear();
        _sprayPlumeBatch.Clear();
        const int mistCount = 6;
        float rx = 24f * (0.74f + 0.54f * ease) * 1.42f;
        float ry = 13f * (0.74f + 0.46f * ease) * 1.65f;
        Color softCol = NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaMistSilver, 0.09f * fade);
        Color plumeCol = NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaMistSilver, 0.20f * fade);
        for (int i = 0; i < mistCount; i++)
        {
            float ang = i * (MathF.Tau / mistCount) + 0.25f;
            float dist = (38f + (i % 3) * 26f) * ease;
            (float sinA, float cosA) = MathF.SinCos(ang);
            Vector2 c = new(cosA * dist, sinA * dist + p * p * 22f);
            float rot = ang + 0.18f * ease;

            _softMistBatch.Add(canvasRid, softMistRid, c, rx * 1.15f, ry * 1.15f, rot, softCol);
            _sprayPlumeBatch.Add(canvasRid, sprayPlumeRid, c, rx, ry, rot, plumeCol);
        }
        _softMistBatch.Flush(canvasRid, softMistRid);
        _sprayPlumeBatch.Flush(canvasRid, sprayPlumeRid);

        // 3. 20 realistic ballistic saltwater droplets & fine spray streaks -> 2 DrawMultilineColors + 1 CanvasTriBatch!
        float tSim = p * DurationSec;
        const float gravity = 390f;
        int thinCount = 0;
        int medCount = 0;
        _triBatch.Clear();
        for (int i = 0; i < DropCount; i++)
        {
            float h1 = NRealismTheatreStage.HashUnit(i * 19 + 7);
            float h2 = NRealismTheatreStage.HashUnit(i * 37 + 13);
            float h3 = NRealismTheatreStage.HashUnit(i * 53 + 29);

            float ang = i * (MathF.Tau / DropCount) + (h1 - 0.5f) * 0.34f;
            float speed = 130f + h2 * 165f;
            (float sinA, float cosA) = MathF.SinCos(ang);
            float vx = cosA * speed;
            float vy = sinA * speed - 40f;

            Vector2 pos = new(vx * tSim, vy * tSim + 0.5f * gravity * tSim * tSim);
            Vector2 vel = new(vx, vy + gravity * tSim);
            Vector2 vDir = vel.LengthSquared() > 1f ? vel.Normalized() : Vector2.Right;

            float streakLen = (10f + h3 * 16f) * fade;
            float alpha = (0.62f + 0.30f * h3) * fade;
            Color col = (i % 3 == 0)
                ? NRealismBeastTheatreProps.SeaFoamWhite
                : ((i % 3 == 1) ? NRealismBeastTheatreProps.SeaMistSilver : NRealismBeastTheatreProps.StormTeal);
            Color sCol = NRealismBeastTheatreProps.WithAlpha(col, alpha * 0.80f);
            if (h3 < 0.5f)
            {
                _dropPtsThin[thinCount * 2] = pos - vDir * streakLen;
                _dropPtsThin[thinCount * 2 + 1] = pos;
                _dropColsThin[thinCount++] = sCol;
            }
            else
            {
                _dropPtsMed[medCount * 2] = pos - vDir * streakLen;
                _dropPtsMed[medCount * 2 + 1] = pos;
                _dropColsMed[medCount++] = sCol;
            }

            _triBatch.AddDisc(canvasRid, pos, (2.0f + h3 * 2.2f) * fade,
                NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaFoamWhite, alpha), 10);
        }
        if (thinCount > 0)
            DrawMultilineColors(_dropPtsThin.AsSpan(0, thinCount * 2), _dropColsThin.AsSpan(0, thinCount), 1.85f, true);
        if (medCount > 0)
            DrawMultilineColors(_dropPtsMed.AsSpan(0, medCount * 2), _dropColsMed.AsSpan(0, medCount), 2.55f, true);
        _triBatch.Flush(canvasRid);
    }
}
