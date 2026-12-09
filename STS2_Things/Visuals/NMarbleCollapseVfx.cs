using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Visuals;

/// <summary>
/// Painterly 2D matte marble-rubble, soft billowing stone-dust plume, and floor shockwave VFX spawned when
/// <see cref="Monsters.ThingsCrumblingPillar"/> crashes leftward onto the player for 30 damage.
/// Uses a procedural soft radial-falloff dust texture (zero hard circle edges) and purely local deterministic RNG.
/// </summary>
public partial class NMarbleCollapseVfx : Node2D
{
    private const float TotalLifetime = 1.05f;
    private static readonly Color[] MarbleTones =
    [
        new Color(0.80f, 0.75f, 0.71f, 1f),
        new Color(0.68f, 0.65f, 0.64f, 1f),
        new Color(0.56f, 0.54f, 0.55f, 1f),
        new Color(0.58f, 0.45f, 0.27f, 1f), // Tarnished antique bronze clamp shard
    ];
    private static ImageTexture? _softDustTex;

    private sealed class MarbleShard
    {
        public Vector2 Pos;
        public Vector2 Vel;
        public float Rot;
        public float AngVel;
        public Vector2[] Poly = [];
        public Vector2[] TransformedPoly = [];
        public Vector2[] TransformedClosed = [];
        public Color Fill;
        public Color Rim;
        public float FloorY;
    }

    private sealed class DustPuff
    {
        public Vector2 Pos;
        public Vector2 Vel;
        public float Radius;
        public float MaxRadius;
        public float Delay;
        public float Rot;
        public float AngVel;
        public Color Tint;
    }

    private readonly List<MarbleShard> _shards = [];
    private readonly List<DustPuff> _puffs = [];
    private readonly Vector2[] _ellipseRingPts = new Vector2[29];
    private Vector2 _impactOrigin;
    private float _elapsed;

    private static ImageTexture GetSoftDustTexture()
    {
        if (_softDustTex != null && GodotObject.IsInstanceValid(_softDustTex))
            return _softDustTex;

        _softDustTex = null;

        const int sz = 96;
        var img = Image.CreateEmpty(sz, sz, false, Image.Format.Rgba8);
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                // Subtle asymmetric cloud lobes so puffs feel organic, never geometric circles
                float ang = Mathf.Atan2(dy, dx);
                float lobe = 1f + 0.14f * Mathf.Sin(ang * 3f + 0.6f) + 0.08f * Mathf.Cos(ang * 5f - 0.9f);
                float r = Mathf.Sqrt(dx * dx + dy * dy) / lobe;
                float a = r >= 1f ? 0f : Mathf.Pow(1f - r * r, 2.4f);
                // Subtle dry-brush mineral grain modulation
                float grain = 0.88f + 0.12f * Mathf.Sin(x * 0.91f + y * 1.37f) * Mathf.Cos(x * 1.13f - y * 0.67f);
                img.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp(a * grain, 0f, 1f)));
            }
        }

        _softDustTex = ImageTexture.CreateFromImage(img);
        return _softDustTex;
    }

    public static void PlayOnTargets(Creature pillarCreature, IReadOnlyList<Creature> targets)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room == null)
            return;

        NCreature? pillarNode = GetCreatureNode(pillarCreature);
        Vector2 origin = pillarNode != null
            ? pillarNode.GlobalPosition + new Vector2(-190f, -18f)
            : new Vector2(960f, 750f);

        Vector2 targetPos = origin + new Vector2(-360f, -20f);
        if (targets.Count > 0)
        {
            NCreature? targetNode = GetCreatureNode(targets[0]);
            if (targetNode != null)
                targetPos = targetNode.GlobalPosition + new Vector2(18f, -22f);
        }

        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);

        var vfx = new NMarbleCollapseVfx();
        vfx.Initialize(origin, targetPos);
        Node? vfxContainer = room.CombatVfxContainer;
        if (vfxContainer != null && GodotObject.IsInstanceValid(vfxContainer))
        {
            vfx.ZAsRelative = true;
            vfx.ZIndex = 7;
            vfxContainer.AddChild(vfx);
        }
        else
        {
            vfx.ZAsRelative = false;
            vfx.ZIndex = -2;
            room.AddChild(vfx);
        }
    }

    /// <summary>Public entry point for live preview scenes where NCombatRoom is not active.</summary>
    public static NMarbleCollapseVfx CreateStandalone(Vector2 origin, Vector2 impactPos)
    {
        var vfx = new NMarbleCollapseVfx();
        vfx.Initialize(origin, impactPos);
        return vfx;
    }

    private void Initialize(Vector2 origin, Vector2 impactPos)
    {
        ZAsRelative = true;
        ZIndex = 7;
        GlobalPosition = Vector2.Zero;
        _impactOrigin = impactPos;

        var rng = new Random(unchecked(origin.GetHashCode() * 397 ^ impactPos.GetHashCode()));

        float floorY = impactPos.Y + 24f;
        for (int i = 0; i < 16; i++)
        {
            float t = i / 15f;
            Vector2 start = origin.Lerp(impactPos, 0.25f + 0.70f * t) + new Vector2(
                (float)(rng.NextDouble() * 90.0 - 45.0),
                (float)(-18.0 - rng.NextDouble() * 95.0));

            float vx = (float)(-110.0 - rng.NextDouble() * 360.0) + (i % 4 == 0 ? 150f : 0f);
            float vy = (float)(-200.0 - rng.NextDouble() * 290.0);

            bool isBronze = i is 3 or 9 or 14;
            Color fill = isBronze ? MarbleTones[3] : MarbleTones[i % 3];
            Color rim = fill.Darkened(0.36f);

            float rx = (float)(9.0 + rng.NextDouble() * 14.0);
            float ry = (float)(7.0 + rng.NextDouble() * 10.0);
            int sides = 5 + (i % 3);
            var poly = new Vector2[sides];
            for (int k = 0; k < sides; k++)
            {
                float ang = (k / (float)sides) * Mathf.Tau + (float)(rng.NextDouble() * 0.28 - 0.14);
                float rad = (float)(0.74 + rng.NextDouble() * 0.34);
                poly[k] = new Vector2(Mathf.Cos(ang) * rx * rad, Mathf.Sin(ang) * ry * rad);
            }

            _shards.Add(new MarbleShard
            {
                Pos = start,
                Vel = new Vector2(vx, vy),
                Rot = (float)(rng.NextDouble() * Mathf.Tau),
                AngVel = (float)((rng.NextDouble() * 2.0 - 1.0) * 10.0),
                Poly = poly,
                TransformedPoly = new Vector2[sides],
                TransformedClosed = new Vector2[sides + 1],
                Fill = fill,
                Rim = rim,
                FloorY = floorY + (float)(rng.NextDouble() * 24.0 - 10.0),
            });
        }

        for (int i = 0; i < 14; i++)
        {
            float frac = i / 13f;
            Vector2 p = origin.Lerp(impactPos, 0.12f + 0.90f * frac) + new Vector2(
                (float)(rng.NextDouble() * 100.0 - 50.0),
                (float)(rng.NextDouble() * 26.0 - 16.0));
            _puffs.Add(new DustPuff
            {
                Pos = p,
                Vel = new Vector2((float)(-75.0 - rng.NextDouble() * 135.0), (float)(-28.0 - rng.NextDouble() * 62.0)),
                Radius = (float)(38.0 + rng.NextDouble() * 28.0),
                MaxRadius = (float)(115.0 + rng.NextDouble() * 78.0),
                Delay = frac * 0.14f,
                Rot = (float)(rng.NextDouble() * Mathf.Tau),
                AngVel = (float)((rng.NextDouble() * 2.0 - 1.0) * 0.9),
                Tint = i % 2 == 0
                    ? new Color(0.82f, 0.76f, 0.70f, 0.44f)
                    : new Color(0.68f, 0.65f, 0.63f, 0.38f),
            });
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _elapsed += dt;
        if (_elapsed >= TotalLifetime)
        {
            QueueFree();
            return;
        }

        const float gravity = 1480f;
        foreach (MarbleShard s in _shards)
        {
            s.Vel.Y += gravity * dt;
            s.Pos += s.Vel * dt;
            s.Rot += s.AngVel * dt;
            if (s.Pos.Y > s.FloorY)
            {
                s.Pos.Y = s.FloorY;
                s.Vel.Y = -s.Vel.Y * 0.34f;
                s.Vel.X *= 0.68f;
                s.AngVel *= 0.62f;
            }
        }

        foreach (DustPuff p in _puffs)
        {
            if (_elapsed >= p.Delay)
            {
                p.Pos += p.Vel * dt;
                p.Vel *= Mathf.Pow(0.24f, dt);
                p.Rot += p.AngVel * dt;
            }
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float u = Mathf.Clamp(_elapsed / TotalLifetime, 0f, 1f);
        ImageTexture dustTex = GetSoftDustTexture();

        // 1. Subtle warm stone-dust floor shockwave ellipse on impact (0..0.38s)
        if (_elapsed < 0.38f)
        {
            float su = _elapsed / 0.38f;
            float rx = Mathf.Lerp(40f, 265f, 1f - Mathf.Pow(1f - su, 3f));
            float ry = rx * 0.22f;
            float alpha = (1f - su) * 0.42f;
            DrawEllipseRing(_impactOrigin + new Vector2(0f, 18f), rx, ry, new Color(0.86f, 0.80f, 0.72f, alpha), 4.5f * (1f - su * 0.6f));
        }

        // 2. Soft painterly billowing marble dust plumes (zero hard circle outlines!)
        foreach (DustPuff p in _puffs)
        {
            float pt = _elapsed - p.Delay;
            if (pt <= 0f)
                continue;
            float pu = Mathf.Clamp(pt / (TotalLifetime - p.Delay), 0f, 1f);
            float rad = Mathf.Lerp(p.Radius, p.MaxRadius, 1f - Mathf.Pow(1f - pu, 2.2f));
            float a = p.Tint.A * Mathf.Sin(Mathf.Pi * Mathf.Pow(pu, 0.68f)) * (1f - pu * 0.28f);
            if (a > 0.01f)
            {
                DrawSetTransform(p.Pos, p.Rot, new Vector2(1.22f, 0.86f));
                DrawTextureRect(dustTex, new Rect2(-rad, -rad, rad * 2f, rad * 2f), false,
                    new Color(p.Tint.R, p.Tint.G, p.Tint.B, a));
            }
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // 3. Tumbling weathered marble & bronze shards with thin local-color edges
        float shardFade = 1f - Mathf.SmoothStep(0.68f, 1f, u);
        if (shardFade > 0.01f)
        {
            foreach (MarbleShard s in _shards)
            {
                Vector2[] poly = s.Poly;
                Vector2[] transformed = s.TransformedPoly;
                Vector2[] closed = s.TransformedClosed;
                float cs = Mathf.Cos(s.Rot);
                float sn = Mathf.Sin(s.Rot);
                for (int k = 0; k < poly.Length; k++)
                {
                    Vector2 v = poly[k];
                    Vector2 pt = s.Pos + new Vector2(v.X * cs - v.Y * sn, v.X * sn + v.Y * cs);
                    transformed[k] = pt;
                    closed[k] = pt;
                }
                closed[poly.Length] = closed[0];

                Color fCol = new(s.Fill.R, s.Fill.G, s.Fill.B, s.Fill.A * shardFade);
                Color rCol = new(s.Rim.R, s.Rim.G, s.Rim.B, s.Rim.A * shardFade);
                DrawColoredPolygon(transformed, fCol);
                DrawPolyline(closed, rCol, 1.4f, antialiased: true);
            }
        }
    }

    private void DrawEllipseRing(Vector2 center, float rx, float ry, Color col, float width)
    {
        const int segs = 28;
        for (int i = 0; i <= segs; i++)
        {
            float ang = (i / (float)segs) * Mathf.Tau;
            _ellipseRingPts[i] = center + new Vector2(Mathf.Cos(ang) * rx, Mathf.Sin(ang) * ry);
        }
        DrawPolyline(_ellipseRingPts, col, width, antialiased: true);
    }
}
