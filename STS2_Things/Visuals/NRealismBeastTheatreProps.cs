using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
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
        existing.Visible = w > 0.01f;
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

    public override void _Ready()
    {
        QueueRedraw();
    }

    public void SetRealismWeight(float weight)
    {
        _realismWeight = Godot.Mathf.Clamp(weight, 0f, 1f);
        if (_morphRevealOverride.HasValue)
        {
            _visibilityAlpha = _morphRevealOverride.Value;
            Visible = _visibilityAlpha > 0.01f;
            QueueRedraw();
            return;
        }

        if (_deterministicTime.HasValue || !IsInsideTree())
        {
            _visibilityAlpha = _realismWeight;
            Visible = _visibilityAlpha > 0.01f;
            QueueRedraw();
            return;
        }

        if (_realismWeight > 0.01f && !Visible)
            Visible = true;
        QueueRedraw();
    }

    public void SetMorphReveal(float? reveal01)
    {
        _morphRevealOverride = reveal01.HasValue ? Godot.Mathf.Clamp(reveal01.Value, 0f, 1f) : null;
        _visibilityAlpha = _morphRevealOverride ?? _realismWeight;
        Visible = _visibilityAlpha > 0.01f;
        QueueRedraw();
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTime = timeSeconds;
        if (timeSeconds.HasValue)
        {
            SyncAnchorToSpineChest();
            _visibilityAlpha = _morphRevealOverride ?? _realismWeight;
            Visible = _visibilityAlpha > 0.01f;
            QueueRedraw();
        }
    }

    public void TriggerPulse(float strength = 1.0f)
    {
        float clamped = Godot.Mathf.Clamp(strength, 0.1f, 1.65f);
        _pulseEnergy = Godot.Mathf.Clamp(MathF.Max(_pulseEnergy, clamped), 0f, 1.65f);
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
                Visible = _visibilityAlpha > 0.01f;
            }
            else
            {
                _visibilityAlpha = Godot.Mathf.MoveToward(_visibilityAlpha, _realismWeight, dt * 3.2f);
                Visible = _visibilityAlpha > 0.005f;
            }
        }

        if (Visible)
        {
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
        // (ZERO glowing magic halos, ZERO arcane circles, ZERO hard polygon edges, ZERO per-frame allocations!)
        float t = _deterministicTime ?? _elapsed;
        float mistClock = _deterministicTime ?? _mistPhase;
        float rainClock = _deterministicTime ?? _rainPhase;
        float dripClock = _deterministicTime ?? _dripPhase;
        float pulse = Godot.Mathf.Clamp(_pulseEnergy, 0f, 1.65f);
        float hurt = Godot.Mathf.Clamp(_hurtRecoil, 0f, 1.5f);
        float spread = _morphRevealOverride.HasValue ? Godot.Mathf.Lerp(0.32f, 1.0f, a) : 1.0f;

        ImageTexture softMistTex = NRealismTheatreStage.GetSoftMistTexture();
        ImageTexture sprayPlumeTex = NRealismTheatreStage.GetSprayPlumeTexture();

        // 1. 8 cold translucent feathered sea-spray mist wisps drifting downwind off the humpback whale's flanks & fluke
        const int mistCount = 8;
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

            DrawSetTransform(new Vector2(cx, cy), rot, Vector2.One);
            DrawTextureRect(softMistTex, new Rect2(-rx * 1.18f, -ry * 1.20f, rx * 2.36f, ry * 2.40f), false,
                WithAlpha(SeaMistSilver, mistAlpha * 0.48f));
            DrawTextureRect(sprayPlumeTex, new Rect2(-rx, -ry, rx * 2.0f, ry * 2.0f), false,
                WithAlpha(SeaMistSilver, mistAlpha));
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // 2. 18 fine slanting rain droplets drifting past the whale's wet flanks (matching coastal storm wind!)
        const int rainCount = 18;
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
            DrawLine(p0, p1, WithAlpha(SeaMistSilver, dropAlpha), 1.05f + h3 * 0.45f, true);
        }

        // 3. 10 cold seawater drip beads shedding downward off the wet pectoral fins & belly under gravity
        const int dripCount = 10;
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
            float tailBoost = 1.0f + 0.28f * MathF.Min(pulse + hurt * 0.5f, 1.2f);
            DrawLine(
                pos + new Vector2(-3.5f * cyc * tailBoost, -10.0f * cyc * tailBoost),
                pos,
                WithAlpha(SeaMistSilver, beadAlpha * 0.65f),
                1.15f,
                true);
            DrawCircle(pos, r, WithAlpha(SeaFoamWhite, beadAlpha));
        }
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

    private float _elapsed;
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
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        _elapsed += (float)delta;
        if (_elapsed >= DurationSec)
        {
            this.QueueFreeSafely();
            return;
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

        // Minimalist SLR optical center autofocus reticle ticks
        float cGap = 9f;
        float cLen = 19f;
        Color retCol = NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.OpticalFlashWhite, (0.58f + 0.36f * lockFlash) * fadeOut);
        DrawLine(new Vector2(-cLen, 0f), new Vector2(-cGap, 0f), retCol, 1.5f, true);
        DrawLine(new Vector2(cGap, 0f), new Vector2(cLen, 0f), retCol, 1.5f, true);
        DrawLine(new Vector2(0f, -cLen), new Vector2(0f, -cGap), retCol, 1.5f, true);
        DrawLine(new Vector2(0f, cGap), new Vector2(0f, cLen), retCol, 1.5f, true);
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

    private readonly Vector2[] _outerArc = new Vector2[ArcSteps + 1];
    private readonly Vector2[] _innerArc = new Vector2[ArcSteps + 1];
    private readonly Vector2[] _quadBuf = new Vector2[4];

    private bool _isFinaleBreach;
    private int _variantSeed;
    private float _elapsed;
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
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        _elapsed += (float)delta;
        float dur = _isFinaleBreach ? BreachDurationSec : StandardDurationSec;
        if (_elapsed >= dur)
        {
            this.QueueFreeSafely();
            return;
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

        // 1. Expanding wet-basalt ground impact splash rings beneath target feet
        Vector2 footPos = new(0f, 92f);
        DrawSetTransform(footPos, 0f, new Vector2(1.0f, 0.26f));
        float ringR = Godot.Mathf.Lerp(26f, 195f * scale, ease);
        DrawArc(Vector2.Zero, ringR, 0f, MathF.Tau, 30,
            NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.DeepAtlantic, 0.56f * fadeOut), 8.5f * fadeOut * scale + 1.5f, true);
        DrawArc(Vector2.Zero, ringR * 0.88f, 0f, MathF.Tau, 28,
            NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaFoamWhite, 0.78f * fadeOut), 4.2f * fadeOut * scale + 1.0f, true);
        if (_isFinaleBreach)
        {
            float outerRingR = Godot.Mathf.Lerp(42f, 255f, ease);
            DrawArc(Vector2.Zero, outerRingR, 0f, MathF.Tau, 32,
                NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaMistSilver, 0.54f * fadeOut), 5.0f * fadeOut + 1.0f, true);
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // 2. Pressurized dark North Atlantic water-arc shockwave crashing diagonally onto target!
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
            DrawWaterRibbonArc(arcCenter, baseR, curStart, curEnd, 42f * scale * fadeOut, NRealismBeastTheatreProps.DeepAtlantic, 0.72f * fadeOut, p);
            DrawWaterRibbonArc(arcCenter, baseR + 6f * scale, curStart, curEnd, 26f * scale * fadeOut, NRealismBeastTheatreProps.StormTeal, 0.82f * fadeOut, p + 0.4f);
            DrawWaterRibbonArc(arcCenter, baseR + 14f * scale, curStart, curEnd, 11f * scale * fadeOut, NRealismBeastTheatreProps.SeaFoamWhite, 0.90f * fadeOut, p + 0.8f);

            if (_isFinaleBreach)
            {
                // Secondary massive breaking breach crest curling overhead
                DrawWaterRibbonArc(arcCenter + new Vector2(-18f, -22f), baseR * 1.20f, curStart, curEnd, 34f * fadeOut, NRealismBeastTheatreProps.DeepAtlantic, 0.56f * fadeOut, p + 0.2f);
                DrawWaterRibbonArc(arcCenter + new Vector2(-18f, -22f), baseR * 1.24f, curStart, curEnd, 14f * fadeOut, NRealismBeastTheatreProps.SeaFoamWhite, 0.86f * fadeOut, p + 0.6f);
            }
        }

        // 3. Billowing feathered cold saltwater mist clouds erupting from the impact base (cached radial/plume textures)
        ImageTexture softMistTex = NRealismTheatreStage.GetSoftMistTexture();
        ImageTexture sprayPlumeTex = NRealismTheatreStage.GetSprayPlumeTexture();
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

            DrawSetTransform(new Vector2(spreadX, riseY), rot, Vector2.One);
            DrawTextureRect(softMistTex, new Rect2(-rx * 1.18f, -ry * 1.18f, rx * 2.36f, ry * 2.36f), false,
                NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaMistSilver, mAlpha * 0.46f));
            DrawTextureRect(sprayPlumeTex, new Rect2(-rx, -ry, rx * 2.0f, ry * 2.0f), false,
                NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaMistSilver, mAlpha * 1.12f));
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // 4. Ballistic ocean-spray droplets & pressurized cold seawater streaks under realistic gravity
        int dropCount = _isFinaleBreach ? 34 : 22;
        for (int i = 0; i < dropCount; i++)
        {
            float h1 = NRealismTheatreStage.HashUnit(i * 19 + _variantSeed * 23 + 3);
            float h2 = NRealismTheatreStage.HashUnit(i * 37 + _variantSeed * 17 + 9);
            float h3 = NRealismTheatreStage.HashUnit(i * 59 + _variantSeed * 11 + 15);

            // Fountain-like upward/outward splash fan [-PI*0.92 .. -PI*0.08]
            float ang = Godot.Mathf.Lerp(-MathF.PI * 0.94f, -MathF.PI * 0.06f, h1);
            float speed = (118f + h2 * 185f) * scale;
            float vx = MathF.Cos(ang) * speed;
            float vy = MathF.Sin(ang) * speed;
            const float gravity = 430f;

            float tSim = p * dur;
            Vector2 pos = new(vx * tSim, 54f + vy * tSim + 0.5f * gravity * tSim * tSim);
            Vector2 vel = new(vx, vy + gravity * tSim);
            Vector2 vDir = vel.LengthSquared() > 1f ? vel.Normalized() : Vector2.Up;

            float dropAlpha = (0.64f + 0.30f * h3) * fadeOut;
            float streakLen = (9f + h3 * 18f) * scale * fadeOut;
            Color dCol = (i % 3 == 0)
                ? NRealismBeastTheatreProps.SeaFoamWhite
                : ((i % 3 == 1) ? NRealismBeastTheatreProps.SeaMistSilver : NRealismBeastTheatreProps.StormTeal);

            DrawLine(pos - vDir * streakLen, pos, NRealismBeastTheatreProps.WithAlpha(dCol, dropAlpha * 0.82f), (1.8f + h3 * 1.8f) * fadeOut + 0.5f, true);
            DrawCircle(pos, (2.2f + h3 * 2.8f) * scale * fadeOut, NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaFoamWhite, dropAlpha));
        }
    }

    private void DrawWaterRibbonArc(Vector2 center, float radius, float a0, float a1, float maxWidth, Color color, float alpha, float phase)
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
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            float rMid = MathF.Max(halfW + 4f, radius + chop);
            _outerArc[i] = center + dir * (rMid + halfW);
            _innerArc[i] = center + dir * (rMid - halfW);
        }

        Color fill = NRealismBeastTheatreProps.WithAlpha(color, alpha);
        for (int i = 0; i < ArcSteps; i++)
        {
            _quadBuf[0] = _outerArc[i];
            _quadBuf[1] = _outerArc[i + 1];
            _quadBuf[2] = _innerArc[i + 1];
            _quadBuf[3] = _innerArc[i];
            DrawColoredPolygon(_quadBuf, fill);
        }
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

    private readonly Vector2[] _topPts = new Vector2[SheetSteps + 1];
    private readonly Vector2[] _botPts = new Vector2[SheetSteps + 1];
    private readonly Vector2[] _quadBuf = new Vector2[4];

    private int _beat;
    private int _variantSeed;
    private float _elapsed;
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
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        _elapsed += (float)delta;
        if (_elapsed >= DurationSec)
        {
            this.QueueFreeSafely();
            return;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _deterministicProgress ?? Godot.Mathf.Clamp(_elapsed / DurationSec, 0f, 1f);
        float fadeOut = 1.0f - Godot.Mathf.SmoothStep(0.56f, 1.0f, p);
        if (fadeOut <= 0.005f)
            return;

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

        if (MathF.Abs(curHeadX - curTailX) > 6f)
        {
            DrawWaveSheet(curTailX, curHeadX, slantY, 34f * fadeOut, 6f, NRealismBeastTheatreProps.DeepAtlantic, 0.72f * fadeOut, p);
            DrawWaveSheet(curTailX, curHeadX, slantY, 21f * fadeOut, 0f, NRealismBeastTheatreProps.StormTeal, 0.84f * fadeOut, p + 0.35f);
            DrawWaveSheet(curTailX, curHeadX, slantY, 8.5f * fadeOut, -8f, NRealismBeastTheatreProps.SeaFoamWhite, 0.92f * fadeOut, p + 0.70f);
        }

        // Fast horizontal-whipped saltwater spray streaks & cold splash droplets across the target
        const int sprayCount = 16;
        for (int i = 0; i < sprayCount; i++)
        {
            float h1 = NRealismTheatreStage.HashUnit(i * 23 + _beat * 41 + _variantSeed * 7 + 5);
            float h2 = NRealismTheatreStage.HashUnit(i * 43 + _beat * 19 + _variantSeed * 11 + 13);
            float h3 = NRealismTheatreStage.HashUnit(i * 61 + _beat * 31 + 3);

            float travel = Godot.Mathf.Lerp(-140f, 185f + h2 * 70f, 1.0f - (1.0f - p) * (1.0f - p)) * sweepDir;
            float yOff = Godot.Mathf.Lerp(-82f, 78f, h1) + travel * slantY + p * p * 36f;
            Vector2 pos = new(travel, yOff);
            Vector2 dir = new Vector2(sweepDir, slantY + 0.14f * p).Normalized();

            float len = (18f + h3 * 26f) * fadeOut;
            float alpha = (0.58f + 0.34f * h3) * fadeOut;
            Color c = (i % 2 == 0) ? NRealismBeastTheatreProps.SeaFoamWhite : NRealismBeastTheatreProps.SeaMistSilver;
            DrawLine(pos - dir * len, pos, NRealismBeastTheatreProps.WithAlpha(c, alpha * 0.82f), 1.6f + h3 * 1.4f, true);
            DrawCircle(pos, (1.8f + h3 * 2.0f) * fadeOut, NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.OpticalFlashWhite, alpha));
        }
    }

    private void DrawWaveSheet(float x0, float x1, float slantY, float maxHeight, float yBias, Color color, float alpha, float phase)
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

        Color fill = NRealismBeastTheatreProps.WithAlpha(color, alpha);
        for (int i = 0; i < SheetSteps; i++)
        {
            _quadBuf[0] = _topPts[i];
            _quadBuf[1] = _topPts[i + 1];
            _quadBuf[2] = _botPts[i + 1];
            _quadBuf[3] = _botPts[i];
            DrawColoredPolygon(_quadBuf, fill);
        }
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

    private float _elapsed;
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
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        _elapsed += (float)delta;
        if (_elapsed >= DurationSec)
        {
            this.QueueFreeSafely();
            return;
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

        // 2. 6 feathered cold saltwater mist puffs scattering outward (cached radial/plume textures)
        ImageTexture softMistTex = NRealismTheatreStage.GetSoftMistTexture();
        ImageTexture sprayPlumeTex = NRealismTheatreStage.GetSprayPlumeTexture();
        const int mistCount = 6;
        for (int i = 0; i < mistCount; i++)
        {
            float ang = i * (MathF.Tau / mistCount) + 0.25f;
            float dist = (38f + (i % 3) * 26f) * ease;
            Vector2 c = new(MathF.Cos(ang) * dist, MathF.Sin(ang) * dist + p * p * 22f);
            float rx = 24f * (0.74f + 0.54f * ease) * 1.42f;
            float ry = 13f * (0.74f + 0.46f * ease) * 1.65f;
            float rot = ang + 0.18f * ease;

            DrawSetTransform(c, rot, Vector2.One);
            DrawTextureRect(softMistTex, new Rect2(-rx * 1.15f, -ry * 1.15f, rx * 2.30f, ry * 2.30f), false,
                NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaMistSilver, 0.09f * fade));
            DrawTextureRect(sprayPlumeTex, new Rect2(-rx, -ry, rx * 2.0f, ry * 2.0f), false,
                NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaMistSilver, 0.20f * fade));
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // 3. 20 realistic ballistic saltwater droplets & fine spray streaks under gravity
        const int dropCount = 20;
        float tSim = p * DurationSec;
        const float gravity = 390f;
        for (int i = 0; i < dropCount; i++)
        {
            float h1 = NRealismTheatreStage.HashUnit(i * 19 + 7);
            float h2 = NRealismTheatreStage.HashUnit(i * 37 + 13);
            float h3 = NRealismTheatreStage.HashUnit(i * 53 + 29);

            float ang = i * (MathF.Tau / dropCount) + (h1 - 0.5f) * 0.34f;
            float speed = 130f + h2 * 165f;
            float vx = MathF.Cos(ang) * speed;
            float vy = MathF.Sin(ang) * speed - 40f;

            Vector2 pos = new(vx * tSim, vy * tSim + 0.5f * gravity * tSim * tSim);
            Vector2 vel = new(vx, vy + gravity * tSim);
            Vector2 vDir = vel.LengthSquared() > 1f ? vel.Normalized() : Vector2.Right;

            float streakLen = (10f + h3 * 16f) * fade;
            float alpha = (0.62f + 0.30f * h3) * fade;
            Color col = (i % 3 == 0)
                ? NRealismBeastTheatreProps.SeaFoamWhite
                : ((i % 3 == 1) ? NRealismBeastTheatreProps.SeaMistSilver : NRealismBeastTheatreProps.StormTeal);

            DrawLine(pos - vDir * streakLen, pos, NRealismBeastTheatreProps.WithAlpha(col, alpha * 0.80f), 1.5f + h3 * 1.4f, true);
            DrawCircle(pos, (2.0f + h3 * 2.2f) * fade, NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaFoamWhite, alpha));
        }
    }
}
