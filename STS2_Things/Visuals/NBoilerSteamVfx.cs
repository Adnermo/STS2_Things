using System;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Platform;

namespace STS2_Things.Visuals;

/// <summary>
/// Procedural 2D matte-gouache industrial steam, soot &amp; molten-slag VFX for
/// <see cref="Monsters.ThingsCoalbellyFurnace"/> (燃煤胃炉) and <see cref="Cards.ThingsSlagCoal"/>.
/// Pure <c>_Draw()</c> vector/brushstroke shapes (zero external textures, zero RNG consumption, headless-safe):
/// - <see cref="PlayCoalFeed"/> (mode 0, 0.46s): molten orange-amber coal chunk &amp; bright cinder sparks streaking right into the furnace grate.
/// - <see cref="CreateShovelSlam"/> / <see cref="PlayShovelSlam"/> (mode 1, 0.42s): razor-tapered soot-iron, warm ochre &amp; ember-orange crescent slash arc + flying ash triangles.
/// - <see cref="CreateWhistleBlast"/> / <see cref="PlayWhistleBlast"/> (mode 2, 0.48s): pressurized horizontal matte-gouache cream-steam &amp; molten-amber shockwave rings + fiery lance streaks.
/// - <see cref="PlayBlowout"/> (mode 3, 0.58s): explosive billowing matte-gouache steam puffs + radial glowing slag shards bursting from the blown furnace door.
/// - <see cref="PlaySteamVent"/> (mode 4, 0.56s): upward rising cream-grey relief steam clouds &amp; warm ember wisps.
/// </summary>
public partial class NBoilerSteamVfx : Node2D
{
    private enum EffectMode
    {
        CoalFeed = 0,
        ShovelSlam = 1,
        WhistleBlast = 2,
        Blowout = 3,
        SteamVent = 4,
    }

    public const float CoalFeedDuration = 0.46f;
    public const float ShovelSlamDuration = 0.42f;
    public const float WhistleBlastDuration = 0.48f;
    public const float BlowoutDuration = 0.58f;
    public const float SteamVentDuration = 0.56f;

    // Matte-gouache locomotive boiler palette
    private static readonly Color SootCharcoal = new("241F1E");
    private static readonly Color CastIronSlate = new("453E3A");
    private static readonly Color WarmOchre = new("D1943A");
    private static readonly Color EmberOrange = new("E8641C");
    private static readonly Color MoltenAmber = new("F7B948");
    private static readonly Color IncandescentCore = new("FFF0C4");
    private static readonly Color SlagCrimson = new("B8321F");
    private static readonly Color SteamCream = new("EFE6D4");
    private static readonly Color SteamAshGrey = new("B9AFA0");

    private static readonly float[] SlagTriAngles = [-2.72f, -2.30f, -1.86f, -1.38f, -0.96f, -0.52f, -0.06f, 0.44f, 1.02f];
    private static readonly float[] WhistleYBands = [-44f, -26f, -12f, 0f, 14f, 29f, 46f];
    private static readonly float[] BlowoutWaveStarts = [-2.85f, -1.20f, 0.38f, 1.88f];
    private static readonly float[] BlowoutWaveSpans = [1.28f, 1.18f, 1.24f, 1.12f];
    private static readonly float[] BlowoutPuffAng = [-2.70f, -2.18f, -1.62f, -1.04f, -0.46f, 0.16f, 0.88f, 1.78f, 2.54f];
    private static readonly float[] BlowoutPuffDist = [96f, 122f, 106f, 114f, 88f, 76f, 82f, 98f, 118f];
    private static readonly float[] SteamJetX = [-34f, 0f, 34f];
    private static readonly float[] SteamPuffBaseX = [-54f, -32f, -14f, 4f, 22f, 44f, -20f, 18f];
    private static readonly float[] SteamPuffDelay = [0.00f, 0.06f, 0.02f, 0.08f, 0.04f, 0.10f, 0.14f, 0.16f];

    private readonly Vector2[] _triBuf = new Vector2[3];
    private readonly Vector2[] _quadBuf = new Vector2[4];
    private readonly Vector2[] _hexBuf = new Vector2[6];
    private readonly Vector2[]?[] _ellipseBufCache = new Vector2[28][];
    private Vector2[] _arcVerts = new Vector2[64];
    private Color[] _arcCols = new Color[64];
    private int[] _arcIndices = new int[32 * 6];

    private EffectMode _mode;
    private Vector2 _worldOrigin;
    private Vector2 _localOrigin;
    private float _duration;
    private float _age;
    private bool _exiting;

    /// <summary>When true (preview capture only), automatic _Process is disabled so caller steps exact dt.</summary>
    public bool ManualStepOnly { get; set; }

    public static NBoilerSteamVfx? PlayCoalFeed(Creature furnace)
    {
        Vector2? origin = TryResolveCreatureOrigin(furnace, new Vector2(-28f, 18f));
        if (!origin.HasValue)
            return null;

        return AttachToCombatVfx(CreateNode(EffectMode.CoalFeed, origin.Value, CoalFeedDuration));
    }

    public static NBoilerSteamVfx? CreateShovelSlam(Creature target)
    {
        Vector2? origin = TryResolveCreatureOrigin(target, Vector2.Zero);
        if (!origin.HasValue)
            return null;

        return CreateNode(EffectMode.ShovelSlam, origin.Value, ShovelSlamDuration);
    }

    public static NBoilerSteamVfx? PlayShovelSlam(Creature target)
        => AttachToCombatVfx(CreateShovelSlam(target));

    public static NBoilerSteamVfx? CreateWhistleBlast(Creature target)
    {
        Vector2? origin = TryResolveCreatureOrigin(target, new Vector2(14f, -8f));
        if (!origin.HasValue)
            return null;

        return CreateNode(EffectMode.WhistleBlast, origin.Value, WhistleBlastDuration);
    }

    public static NBoilerSteamVfx? PlayWhistleBlast(Creature target)
        => AttachToCombatVfx(CreateWhistleBlast(target));

    public static NBoilerSteamVfx? PlayBlowout(Creature furnace)
    {
        Vector2? origin = TryResolveCreatureOrigin(furnace, new Vector2(-24f, 10f));
        if (!origin.HasValue)
            return null;

        return AttachToCombatVfx(CreateNode(EffectMode.Blowout, origin.Value, BlowoutDuration));
    }

    public static NBoilerSteamVfx? PlaySteamVent(Creature furnace)
    {
        Vector2? origin = TryResolveCreatureOrigin(furnace, new Vector2(0f, -42f));
        if (!origin.HasValue)
            return null;

        return AttachToCombatVfx(CreateNode(EffectMode.SteamVent, origin.Value, SteamVentDuration));
    }

    public static NBoilerSteamVfx? PlayAt(
        Node? container,
        Vector2 worldOrigin,
        int modeIndex = 0,
        bool addImmediately = false,
        bool manualStepOnly = false)
    {
        if (container == null || !GodotObject.IsInstanceValid(container))
            return null;

        EffectMode mode = modeIndex switch
        {
            1 => EffectMode.ShovelSlam,
            2 => EffectMode.WhistleBlast,
            3 => EffectMode.Blowout,
            4 => EffectMode.SteamVent,
            _ => EffectMode.CoalFeed,
        };
        float duration = mode switch
        {
            EffectMode.ShovelSlam => ShovelSlamDuration,
            EffectMode.WhistleBlast => WhistleBlastDuration,
            EffectMode.Blowout => BlowoutDuration,
            EffectMode.SteamVent => SteamVentDuration,
            _ => CoalFeedDuration,
        };

        NBoilerSteamVfx effect = CreateNode(mode, worldOrigin, duration);
        effect.ManualStepOnly = manualStepOnly;
        if (addImmediately)
            container.AddChild(effect);
        else
            container.AddChildSafely(effect);
        return effect;
    }

    private static Vector2? TryResolveCreatureOrigin(Creature creature, Vector2 offset)
    {
        if (TestMode.IsOn)
            return null;

        NCombatRoom? room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room))
            return null;

        var creatureNode = Sts2VersionSeam.GetCreatureNode(creature) ?? creature.GetCreatureNode();
        if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode))
            return null;

        return creatureNode.VfxSpawnPosition + offset;
    }

    private static NBoilerSteamVfx CreateNode(EffectMode mode, Vector2 worldOrigin, float duration) =>
        new()
        {
            _mode = mode,
            _worldOrigin = worldOrigin,
            _duration = duration,
            ZAsRelative = true,
            ZIndex = 5,
        };

    private static NBoilerSteamVfx? AttachToCombatVfx(NBoilerSteamVfx? effect)
    {
        if (effect == null)
            return null;

        Node? container = NCombatRoom.Instance?.CombatVfxContainer;
        if (container == null || !GodotObject.IsInstanceValid(container))
        {
            effect.Free();
            return null;
        }

        container.AddChildSafely(effect);
        return effect;
    }

    public override void _Ready()
    {
        _localOrigin = ToLocal(_worldOrigin);
        QueueRedraw();
    }

    public override void _ExitTree()
    {
        _exiting = true;
        base._ExitTree();
    }

    public void StepManual(float dt) => Advance(dt);

    public void Advance(float deltaSeconds)
    {
        if (_exiting)
            return;

        _age += MathF.Max(0f, deltaSeconds);
        if (_age >= _duration)
        {
            _exiting = true;
            this.QueueFreeSafely();
            return;
        }

        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (ManualStepOnly || _exiting)
            return;

        Advance((float)delta);
    }

    public override void _Draw()
    {
        if (_exiting || _duration <= 0f)
            return;

        float u = Mathf.Clamp(_age / _duration, 0f, 1f);
        switch (_mode)
        {
            case EffectMode.CoalFeed:
                DrawCoalFeed(u);
                break;
            case EffectMode.ShovelSlam:
                DrawShovelSlam(u);
                break;
            case EffectMode.WhistleBlast:
                DrawWhistleBlast(u);
                break;
            case EffectMode.Blowout:
                DrawBlowout(u);
                break;
            case EffectMode.SteamVent:
                DrawSteamVent(u);
                break;
        }
    }

    private void DrawCoalFeed(float u)
    {
        // Molten orange-amber coal chunk streaking right (+X) along a shallow lob into the furnace grate
        float flightU = Mathf.Clamp(u / 0.62f, 0f, 1f);
        float impactU = Mathf.Clamp((u - 0.56f) / 0.44f, 0f, 1f);

        Vector2 startPos = _localOrigin + new Vector2(-190f, 34f);
        Vector2 endPos = _localOrigin + new Vector2(10f, 0f);
        float arcLift = MathF.Sin(flightU * Mathf.Pi) * 58f;
        Vector2 chunkPos = startPos.Lerp(endPos, MathF.Pow(flightU, 0.88f)) + new Vector2(0f, -arcLift);

        // Glowing trailing streak + cinder sparks while flying into grate
        if (u < 0.72f)
        {
            float chunkAlpha = Mathf.SmoothStep(0f, 0.10f, u) * (1f - Mathf.SmoothStep(0.54f, 0.72f, u));
            Vector2 prevPos = startPos.Lerp(endPos, MathF.Pow(MathF.Max(0f, flightU - 0.18f), 0.88f))
                + new Vector2(0f, -MathF.Sin(MathF.Max(0f, flightU - 0.18f) * Mathf.Pi) * 58f);
            Vector2 dir = (chunkPos - prevPos).Normalized();
            if (dir.LengthSquared() < 0.01f)
                dir = Vector2.Right;

            // Warm ember motion-trail ribbon
            float trailLen = Mathf.Lerp(26f, 52f, flightU);
            Vector2 trailCenter = chunkPos - dir * (trailLen * 0.58f);
            DrawTaperedBlade(trailCenter, dir, trailLen, 13.5f, WithAlpha(SlagCrimson, 0.46f * chunkAlpha));
            DrawTaperedBlade(trailCenter + dir * 4f, dir, trailLen * 0.78f, 8.2f, WithAlpha(EmberOrange, 0.78f * chunkAlpha));
            DrawTaperedBlade(trailCenter + dir * 8f, dir, trailLen * 0.52f, 4.0f, WithAlpha(MoltenAmber, 0.88f * chunkAlpha));

            // Tumbling jagged coal lump (dark soot body + hot glowing orange fissures)
            float rot = u * 8.4f;
            float sz = Mathf.Lerp(17f, 12.5f, flightU);
            DrawCoalChunk(chunkPos, sz, rot, chunkAlpha);

            // 7 trailing bright cinder sparks
            for (int i = 0; i < 7; i++)
            {
                float lag = 0.06f + i * 0.045f;
                float t = Mathf.Clamp(flightU - lag, 0f, 1f);
                if (t <= 0.01f)
                    continue;
                Vector2 spBase = startPos.Lerp(endPos, t) + new Vector2(0f, -MathF.Sin(t * Mathf.Pi) * 58f);
                float driftY = ((i % 3) - 1) * 14f - lag * 32f;
                float driftX = -lag * 18f;
                Vector2 sp = spBase + new Vector2(driftX, driftY);
                float r = (4.8f - (i % 3) * 1.0f) * (1f - t * 0.35f);
                Color c = i % 2 == 0 ? MoltenAmber : EmberOrange;
                DrawDiamond(sp, r * 1.25f, WithAlpha(SootCharcoal, 0.35f * chunkAlpha));
                DrawDiamond(sp, r, WithAlpha(c, 0.92f * chunkAlpha));
            }
        }

        // Firebox gulp flash + ember flare as the coal drops into the grate
        if (impactU > 0f)
        {
            float flareAlpha = Mathf.SmoothStep(0f, 0.14f, impactU) * (1f - Mathf.SmoothStep(0.38f, 1f, impactU));
            float ease = 1f - MathF.Pow(1f - impactU, 2.3f);

            DrawSoftEllipse(endPos, Mathf.Lerp(18f, 58f, ease), Mathf.Lerp(14f, 46f, ease), 18, WithAlpha(EmberOrange, 0.36f * flareAlpha));
            DrawSoftEllipse(endPos, Mathf.Lerp(12f, 34f, ease), Mathf.Lerp(10f, 28f, ease), 16, WithAlpha(MoltenAmber, 0.54f * flareAlpha));

            // Twin tapered grate flare arcs
            float r = Mathf.Lerp(18f, 64f, ease);
            float w = Mathf.Lerp(11f, 2.2f, impactU);
            DrawTaperedArc(endPos, r, r * 0.85f, -2.45f, -0.70f, 18, w, WithAlpha(MoltenAmber, 0.86f * flareAlpha));
            DrawTaperedArc(endPos, r, r * 0.85f, 0.65f, 2.40f, 18, w * 0.85f, WithAlpha(EmberOrange, 0.78f * flareAlpha));

            // 8 bright sparks popping out of the grate mouth
            for (int i = 0; i < 8; i++)
            {
                float ang = -2.75f + i * 0.42f + (i % 2 == 0 ? 0.08f : -0.10f);
                Vector2 dir = Vector2.FromAngle(ang);
                float dist = Mathf.Lerp(8f, 58f + (i % 3) * 18f, ease);
                Vector2 pos = endPos + dir * dist + Vector2.Down * (18f * impactU * impactU);
                float rSpark = (5.4f - (i % 3) * 1.1f) * (1f - 0.55f * impactU);
                Color c = i % 3 == 0 ? IncandescentCore : (i % 2 == 0 ? MoltenAmber : EmberOrange);
                DrawTeardrop(pos, dir, rSpark, WithAlpha(c, 0.94f * flareAlpha));
            }
        }
    }

    private void DrawShovelSlam(float u)
    {
        // Razor-tapered soot-iron, warm ochre & ember-orange crescent slash arc + flying ash triangles
        float alpha = Mathf.SmoothStep(0f, 0.07f, u) * (1f - Mathf.SmoothStep(0.45f, 1f, u));
        if (alpha <= 0.01f)
            return;

        float sweepProg = 1f - MathF.Pow(1f - Mathf.Clamp(u / 0.40f, 0f, 1f), 2.7f);
        float radius = Mathf.Lerp(68f, 114f, 1f - MathF.Pow(1f - u, 2.0f));
        Vector2 arcCenter = _localOrigin + new Vector2(28f, 20f);

        float startAngle = -2.48f;
        float endAngle = Mathf.Lerp(-2.02f, -0.44f, sweepProg);
        float span = MathF.Max(0.24f, endAngle - startAngle);
        float peakW = Mathf.Lerp(34f, 8.5f, u);

        // Heavy soot-iron outer blade silhouette
        DrawTaperedArc(arcCenter, radius, radius * 0.92f, startAngle - 0.04f, startAngle + span + 0.04f, 26, peakW + 9f, WithAlpha(SootCharcoal, 0.72f * alpha));
        DrawTaperedArc(arcCenter, radius, radius * 0.92f, startAngle, startAngle + span, 26, peakW, WithAlpha(CastIronSlate, 0.90f * alpha));
        // Scorched warm ochre bevel
        DrawTaperedArc(arcCenter, radius + peakW * 0.14f, (radius + peakW * 0.14f) * 0.92f, startAngle + span * 0.14f, startAngle + span * 0.96f, 22, MathF.Max(3.4f, peakW * 0.36f), WithAlpha(WarmOchre, 0.90f * alpha));
        // Molten ember-orange leading edge
        DrawTaperedArc(arcCenter, radius + peakW * 0.25f, (radius + peakW * 0.25f) * 0.92f, startAngle + span * 0.30f, startAngle + span * 0.99f, 18, MathF.Max(2.2f, peakW * 0.22f), WithAlpha(EmberOrange, 0.94f * alpha));
        // Hot amber leading glint
        DrawTaperedArc(arcCenter, radius + peakW * 0.31f, (radius + peakW * 0.31f) * 0.92f, startAngle + span * 0.56f, startAngle + span * 0.99f, 12, MathF.Max(1.6f, peakW * 0.11f), WithAlpha(MoltenAmber, 0.92f * alpha));

        // Crossing impact sear line
        Vector2 searDir = Vector2.FromAngle(-0.56f);
        float searLen = Mathf.Lerp(30f, 72f, sweepProg);
        DrawTaperedBlade(_localOrigin, searDir, searLen + 5f, Mathf.Lerp(6.2f, 1.8f, u), WithAlpha(SootCharcoal, 0.52f * alpha));
        DrawTaperedBlade(_localOrigin, searDir, searLen, Mathf.Lerp(3.8f, 1.1f, u), WithAlpha(MoltenAmber, 0.90f * alpha));

        // 9 flying angular ash & ember triangles
        for (int i = 0; i < SlagTriAngles.Length; i++)
        {
            float ang = SlagTriAngles[i];
            Vector2 dir = Vector2.FromAngle(ang);
            float dist = Mathf.Lerp(14f, 68f + (i % 3) * 26f, 1f - MathF.Pow(1f - u, 2.2f));
            Vector2 pos = _localOrigin + dir * dist + Vector2.Down * (26f * u * u);
            float sz = (8.8f - (i % 3) * 1.8f) * (1f - 0.40f * u);
            float rot = ang + u * (i % 2 == 0 ? 5.2f : -4.6f);
            Color fill = (i % 3) switch
            {
                0 => CastIronSlate,
                1 => EmberOrange,
                _ => WarmOchre,
            };
            DrawAshTriangle(pos, sz * 1.24f, rot, WithAlpha(SootCharcoal, 0.55f * alpha));
            DrawAshTriangle(pos, sz, rot, WithAlpha(fill, 0.90f * alpha));
        }
    }

    private void DrawWhistleBlast(float u)
    {
        // Pressurized horizontal matte-gouache cream-steam & molten-amber shockwave rings + fiery lance streaks
        float alpha = Mathf.SmoothStep(0f, 0.06f, u) * (1f - Mathf.SmoothStep(0.52f, 1f, u));
        if (alpha <= 0.01f)
            return;

        float easeOut = 1f - MathF.Pow(1f - u, 2.4f);

        // Horizontal pressurized blast core rushing leftward (-X) across the player
        Vector2 lanceOrigin = _localOrigin + new Vector2(108f * (1f - easeOut * 0.45f), 0f);
        float lanceLen = Mathf.Lerp(82f, 168f, easeOut);
        DrawTaperedBlade(lanceOrigin - new Vector2(lanceLen * 0.45f, 0f), Vector2.Left, lanceLen, Mathf.Lerp(32f, 10f, u), WithAlpha(SteamAshGrey, 0.34f * alpha));
        DrawTaperedBlade(lanceOrigin - new Vector2(lanceLen * 0.48f, 0f), Vector2.Left, lanceLen * 0.90f, Mathf.Lerp(21f, 6.5f, u), WithAlpha(SteamCream, 0.72f * alpha));
        DrawTaperedBlade(lanceOrigin - new Vector2(lanceLen * 0.50f, 0f), Vector2.Left, lanceLen * 0.72f, Mathf.Lerp(11f, 3.2f, u), WithAlpha(EmberOrange, 0.86f * alpha));
        DrawTaperedBlade(lanceOrigin - new Vector2(lanceLen * 0.52f, 0f), Vector2.Left, lanceLen * 0.48f, Mathf.Lerp(5.4f, 1.6f, u), WithAlpha(IncandescentCore, 0.92f * alpha));

        // 3 staggered elliptical vertical shockwave rings (split into two non-overlapping tapered halves)
        for (int rIdx = 0; rIdx < 3; rIdx++)
        {
            float p = Mathf.Clamp(u * 1.28f - rIdx * 0.14f, 0f, 1f);
            if (p <= 0.01f)
                continue;

            float ringAlpha = (1f - Mathf.SmoothStep(0.45f, 1f, p)) * alpha;
            float ringEase = 1f - MathF.Pow(1f - p, 2.1f);
            float xOff = Mathf.Lerp(78f - rIdx * 24f, -64f - rIdx * 28f, ringEase);
            Vector2 center = _localOrigin + new Vector2(xOff, (rIdx - 1) * 4f);
            float rx = Mathf.Lerp(12f, 30f + rIdx * 5f, ringEase);
            float ry = Mathf.Lerp(28f, 84f + rIdx * 16f, ringEase);
            float w = Mathf.Lerp(12.5f - rIdx * 1.8f, 2.4f, p);
            Color ringColor = rIdx == 1 ? MoltenAmber : SteamCream;

            DrawSplitShockRing(center, rx, ry, 18, w, ringColor, ringAlpha);
        }

        // 7 sharp horizontal fiery lance streaks & pressure darts
        for (int i = 0; i < WhistleYBands.Length; i++)
        {
            float shift = Mathf.Lerp(92f, -108f - (i % 3) * 26f, easeOut);
            Vector2 pos = _localOrigin + new Vector2(shift, WhistleYBands[i] * (0.72f + 0.35f * easeOut));
            float halfLen = (34f + (i % 3) * 14f) * (1f - 0.30f * u);
            float halfW = (4.2f - (i % 2) * 1.2f) * (1f - 0.38f * u);
            Color c = (i % 3) switch
            {
                0 => MoltenAmber,
                1 => EmberOrange,
                _ => SteamCream,
            };
            DrawTaperedBlade(pos, Vector2.Left, halfLen + 4f, halfW + 1.4f, WithAlpha(SootCharcoal, 0.36f * alpha));
            DrawTaperedBlade(pos, Vector2.Left, halfLen, halfW, WithAlpha(c, 0.90f * alpha));
        }
    }

    private void DrawBlowout(float u)
    {
        // Explosive billowing matte-gouache steam puffs + radial glowing slag shards bursting from blown furnace door
        float alpha = Mathf.SmoothStep(0f, 0.05f, u) * (1f - Mathf.SmoothStep(0.56f, 1f, u));
        if (alpha <= 0.01f)
            return;

        float easeOut = 1f - MathF.Pow(1f - u, 2.5f);

        // Initial hot firebox flash core
        if (u < 0.45f)
        {
            float flashU = u / 0.45f;
            float flashA = (1f - flashU * flashU) * alpha;
            DrawSoftEllipse(_localOrigin, Mathf.Lerp(28f, 92f, flashU), Mathf.Lerp(24f, 78f, flashU), 20, WithAlpha(EmberOrange, 0.46f * flashA));
            DrawSoftEllipse(_localOrigin, Mathf.Lerp(18f, 54f, flashU), Mathf.Lerp(16f, 46f, flashU), 16, WithAlpha(IncandescentCore, 0.72f * flashA));
        }

        // 4 broken tapered overpressure wave arcs
        for (int i = 0; i < BlowoutWaveStarts.Length; i++)
        {
            float r = Mathf.Lerp(26f, 138f + (i % 2) * 18f, easeOut);
            float w = Mathf.Lerp(15f, 2.8f, u);
            DrawTaperedArc(_localOrigin, r, r * 0.92f, BlowoutWaveStarts[i], BlowoutWaveStarts[i] + BlowoutWaveSpans[i], 18, w + 3.2f, WithAlpha(SootCharcoal, 0.34f * alpha));
            DrawTaperedArc(_localOrigin, r, r * 0.92f, BlowoutWaveStarts[i], BlowoutWaveStarts[i] + BlowoutWaveSpans[i], 18, w, WithAlpha(i % 2 == 0 ? SteamCream : MoltenAmber, 0.72f * alpha));
        }

        // 9 billowing layered matte-gouache steam puffs expanding outward & slightly upward
        for (int i = 0; i < BlowoutPuffAng.Length; i++)
        {
            Vector2 dir = Vector2.FromAngle(BlowoutPuffAng[i]);
            float d = Mathf.Lerp(14f, BlowoutPuffDist[i], easeOut);
            Vector2 pos = _localOrigin + dir * d + new Vector2(-18f * easeOut, -22f * easeOut);
            float rx = Mathf.Lerp(18f, 42f + (i % 3) * 10f, easeOut);
            float ry = rx * (0.82f + (i % 2) * 0.12f);

            // Two-tone gouache shadow under-lobe + cream lit top-lobe
            DrawSoftEllipse(pos + new Vector2(0f, 5f), rx * 1.06f, ry * 1.06f, 14, WithAlpha(SootCharcoal, 0.24f * alpha));
            DrawSoftEllipse(pos + new Vector2(2f, 4f), rx, ry, 14, WithAlpha(SteamAshGrey, 0.62f * alpha));
            DrawSoftEllipse(pos + new Vector2(-4f, -4f), rx * 0.78f, ry * 0.74f, 14, WithAlpha(SteamCream, 0.76f * alpha));
        }

        // 12 radial glowing slag & ember shards bursting from the blown firebox door
        for (int i = 0; i < 12; i++)
        {
            float ang = -3.02f + i * (Mathf.Tau / 12f) + (i % 2 == 0 ? 0.11f : -0.09f);
            Vector2 dir = Vector2.FromAngle(ang);
            float maxDist = 112f + (i % 4) * 24f;
            float dist = Mathf.Lerp(18f, maxDist, easeOut);
            float gravity = (56f + (i % 3) * 18f) * u * u;
            Vector2 pos = _localOrigin + dir * dist + Vector2.Down * gravity;
            float rot = ang + u * (i % 2 == 0 ? 5.6f : -4.8f);
            float sz = (10.5f - (i % 3) * 2.0f) * (1f - 0.30f * u);
            Color c = (i % 4) switch
            {
                0 => MoltenAmber,
                1 => EmberOrange,
                2 => SlagCrimson,
                _ => CastIronSlate,
            };

            DrawAshTriangle(pos, sz * 1.28f, rot, WithAlpha(SootCharcoal, 0.58f * alpha));
            DrawAshTriangle(pos, sz, rot, WithAlpha(c, 0.94f * alpha));
            if (i % 2 == 0)
            {
                DrawDiamond(pos, sz * 0.36f, WithAlpha(IncandescentCore, 0.85f * alpha));
            }
        }
    }

    private void DrawSteamVent(float u)
    {
        // Upward rising cream-grey relief steam clouds & warm ember wisps
        float alpha = Mathf.SmoothStep(0f, 0.12f, u) * (1f - Mathf.SmoothStep(0.58f, 1f, u));
        if (alpha <= 0.01f)
            return;

        float easeOut = 1f - MathF.Pow(1f - u, 1.85f);

        // 3 vertical tapered steam-jet ribbons curling upward from the relief stack
        for (int j = 0; j < SteamJetX.Length; j++)
        {
            float rise = Mathf.Lerp(10f, 118f + (j == 1 ? 26f : 0f), easeOut);
            float sway = MathF.Sin(u * 6.2f + j * 1.9f) * 10f;
            Vector2 center = _localOrigin + new Vector2(SteamJetX[j] + sway, -rise * 0.52f);
            Vector2 dir = new Vector2(sway * 0.012f, -1f).Normalized();
            float halfLen = Mathf.Lerp(26f, 64f, easeOut);
            float halfW = Mathf.Lerp(11f, 5.5f, u);
            DrawTaperedBlade(center, dir, halfLen, halfW + 2.5f, WithAlpha(SteamAshGrey, 0.42f * alpha));
            DrawTaperedBlade(center + new Vector2(-2f, -4f), dir, halfLen * 0.80f, halfW * 0.65f, WithAlpha(SteamCream, 0.68f * alpha));
        }

        // 8 rising matte-gouache two-tone steam puffs fanning gently into the carriage roof
        for (int i = 0; i < SteamPuffBaseX.Length; i++)
        {
            float p = Mathf.Clamp((u - SteamPuffDelay[i]) / MathF.Max(0.25f, 1f - SteamPuffDelay[i]), 0f, 1f);
            if (p <= 0.01f)
                continue;

            float puffAlpha = Mathf.SmoothStep(0f, 0.18f, p) * (1f - Mathf.SmoothStep(0.55f, 1f, p)) * alpha;
            float rise = Mathf.Lerp(0f, 146f + (i % 3) * 26f, 1f - MathF.Pow(1f - p, 1.75f));
            float fanX = SteamPuffBaseX[i] * (0.65f + 0.72f * p) + MathF.Sin(p * 5.4f + i) * 7f;
            Vector2 pos = _localOrigin + new Vector2(fanX, -rise);
            float rx = Mathf.Lerp(14f, 36f + (i % 3) * 8f, p);
            float ry = rx * 0.78f;

            DrawSoftEllipse(pos + new Vector2(2f, 4f), rx, ry, 14, WithAlpha(SteamAshGrey, 0.56f * puffAlpha));
            DrawSoftEllipse(pos + new Vector2(-3f, -3f), rx * 0.78f, ry * 0.72f, 14, WithAlpha(SteamCream, 0.78f * puffAlpha));
        }

        // 7 drifting warm ember wisps floating lazily up through the relief steam
        for (int i = 0; i < 7; i++)
        {
            float rise = Mathf.Lerp(8f, 132f + (i % 3) * 22f, easeOut);
            float sway = MathF.Sin(u * 7.8f + i * 1.55f) * 16f;
            float baseX = (i - 3) * 19f;
            Vector2 pos = _localOrigin + new Vector2(baseX + sway, -rise);
            float sz = (5.0f - (i % 3) * 1.0f) * (1f - 0.45f * u);
            Color c = i % 2 == 0 ? MoltenAmber : EmberOrange;
            DrawDiamond(pos, sz * 1.25f, WithAlpha(SootCharcoal, 0.30f * alpha));
            DrawDiamond(pos, sz, WithAlpha(c, 0.88f * alpha));
        }
    }

    private void DrawSplitShockRing(
        Vector2 center,
        float rx,
        float ry,
        int segmentsPerHalf,
        float peakWidth,
        Color color,
        float alpha)
    {
        if (alpha <= 0.01f)
            return;

        // Split full ellipse into two clean tapered arcs so endpoints never overlap in triangulation
        DrawTaperedArc(center, rx, ry, -Mathf.Pi * 0.92f, -Mathf.Pi * 0.08f, segmentsPerHalf, peakWidth + 2.6f, WithAlpha(SootCharcoal, 0.34f * alpha));
        DrawTaperedArc(center, rx, ry, -Mathf.Pi * 0.92f, -Mathf.Pi * 0.08f, segmentsPerHalf, peakWidth, WithAlpha(color, 0.84f * alpha));

        DrawTaperedArc(center, rx, ry, Mathf.Pi * 0.08f, Mathf.Pi * 0.92f, segmentsPerHalf, peakWidth + 2.6f, WithAlpha(SootCharcoal, 0.34f * alpha));
        DrawTaperedArc(center, rx, ry, Mathf.Pi * 0.08f, Mathf.Pi * 0.92f, segmentsPerHalf, peakWidth, WithAlpha(color, 0.84f * alpha));
    }

    private void EnsureArcBuffers(int vertCount, int idxCount)
    {
        if (_arcVerts.Length < vertCount)
            _arcVerts = new Vector2[vertCount];
        if (_arcCols.Length < vertCount)
            _arcCols = new Color[vertCount];
        if (_arcIndices.Length < idxCount)
            _arcIndices = new int[idxCount];
    }

    private Vector2[] AcquireEllipseBuffer(int segments)
    {
        if (segments < _ellipseBufCache.Length)
            return _ellipseBufCache[segments] ??= new Vector2[segments];
        return new Vector2[segments];
    }

    private void DrawTaperedArc(
        Vector2 center,
        float rx,
        float ry,
        float startAngle,
        float endAngle,
        int segments,
        float peakWidth,
        Color color)
    {
        float span = endAngle - startAngle;
        if (segments < 3 || peakWidth < 0.8f || color.A <= 0.005f || rx < 4f || ry < 4f || MathF.Abs(span) < 0.06f)
            return;

        if (span < 0f)
        {
            (startAngle, endAngle) = (endAngle, startAngle);
            span = -span;
        }

        // Prevent closed-loop self-intersection
        if (span > Mathf.Tau - 0.12f)
            endAngle = startAngle + Mathf.Tau - 0.12f;

        float maxHalfW = MathF.Min(rx, ry) * 0.62f;
        int vertCount = segments * 2;
        int idxCount = (segments - 1) * 6;
        EnsureArcBuffers(vertCount, idxCount);

        _arcVerts[0] = center + new Vector2(MathF.Cos(startAngle) * rx, MathF.Sin(startAngle) * ry);
        int endIdx = vertCount - 1;
        _arcVerts[endIdx] = center + new Vector2(MathF.Cos(endAngle) * rx, MathF.Sin(endAngle) * ry);

        for (int i = 1; i < segments; i++)
        {
            float t = i / (float)segments;
            float ang = Mathf.Lerp(startAngle, endAngle, t);
            float env = MathF.Sin(t * Mathf.Pi);
            float rawHalfW = peakWidth * 0.5f * MathF.Pow(env, 0.82f) * (0.78f + 0.32f * t);
            float halfW = Mathf.Clamp(rawHalfW, 0.45f, maxHalfW);

            float cs = MathF.Cos(ang);
            float sn = MathF.Sin(ang);
            Vector2 spine = center + new Vector2(cs * rx, sn * ry);
            Vector2 normal = new Vector2(cs / rx, sn / ry).Normalized();

            int vOut = 1 + (i - 1) * 2;
            _arcVerts[vOut] = spine + normal * halfW;
            _arcVerts[vOut + 1] = spine - normal * halfW;
        }

        for (int k = 0; k < vertCount; k++)
            _arcCols[k] = color;

        int idx = 0;
        _arcIndices[idx++] = 0;
        _arcIndices[idx++] = 1;
        _arcIndices[idx++] = 2;

        for (int i = 1; i < segments - 1; i++)
        {
            int o0 = 1 + (i - 1) * 2;
            int i0 = o0 + 1;
            int o1 = o0 + 2;
            int i1 = o0 + 3;
            _arcIndices[idx++] = o0;
            _arcIndices[idx++] = o1;
            _arcIndices[idx++] = i1;
            _arcIndices[idx++] = o0;
            _arcIndices[idx++] = i1;
            _arcIndices[idx++] = i0;
        }

        int lastO = 1 + (segments - 2) * 2;
        _arcIndices[idx++] = lastO;
        _arcIndices[idx++] = endIdx;
        _arcIndices[idx++] = lastO + 1;

        RenderingServer.CanvasItemAddTriangleArray(
            GetCanvasItem(),
            _arcIndices.AsSpan(0, idx),
            _arcVerts.AsSpan(0, vertCount),
            _arcCols.AsSpan(0, vertCount),
            ReadOnlySpan<Vector2>.Empty,
            ReadOnlySpan<int>.Empty,
            ReadOnlySpan<float>.Empty,
            default,
            -1);
    }

    private void DrawCoalChunk(Vector2 center, float radius, float rot, float alpha)
    {
        if (radius < 1.5f || alpha <= 0.01f)
            return;

        _hexBuf[0] = center + Rotate(new Vector2(-radius * 1.08f, -radius * 0.32f), rot);
        _hexBuf[1] = center + Rotate(new Vector2(-radius * 0.25f, -radius * 0.98f), rot);
        _hexBuf[2] = center + Rotate(new Vector2(radius * 0.96f, -radius * 0.56f), rot);
        _hexBuf[3] = center + Rotate(new Vector2(radius * 1.05f, radius * 0.44f), rot);
        _hexBuf[4] = center + Rotate(new Vector2(radius * 0.12f, radius * 0.94f), rot);
        _hexBuf[5] = center + Rotate(new Vector2(-radius * 0.86f, radius * 0.62f), rot);
        DrawColoredPolygon(_hexBuf, WithAlpha(SootCharcoal, 0.95f * alpha));

        _quadBuf[0] = center + Rotate(new Vector2(-radius * 0.56f, -radius * 0.16f), rot);
        _quadBuf[1] = center + Rotate(new Vector2(radius * 0.18f, -radius * 0.52f), rot);
        _quadBuf[2] = center + Rotate(new Vector2(radius * 0.58f, radius * 0.14f), rot);
        _quadBuf[3] = center + Rotate(new Vector2(-radius * 0.18f, radius * 0.48f), rot);
        DrawColoredPolygon(_quadBuf, WithAlpha(EmberOrange, 0.92f * alpha));

        DrawDiamond(center, radius * 0.28f, WithAlpha(MoltenAmber, 0.94f * alpha));
    }

    private void DrawAshTriangle(Vector2 center, float size, float rot, Color color)
    {
        if (size < 1.0f || color.A <= 0.005f)
            return;

        _triBuf[0] = center + Rotate(new Vector2(size * 1.15f, 0f), rot);
        _triBuf[1] = center + Rotate(new Vector2(-size * 0.72f, -size * 0.68f), rot);
        _triBuf[2] = center + Rotate(new Vector2(-size * 0.45f, size * 0.74f), rot);
        DrawColoredPolygon(_triBuf, color);
    }

    private void DrawTaperedBlade(Vector2 center, Vector2 dir, float halfLen, float halfW, Color color)
    {
        if (halfLen < 1.0f || halfW < 0.5f || color.A <= 0.005f)
            return;

        Vector2 n = new(-dir.Y, dir.X);
        _quadBuf[0] = center - dir * halfLen;
        _quadBuf[1] = center - dir * (halfLen * 0.20f) + n * halfW;
        _quadBuf[2] = center + dir * halfLen;
        _quadBuf[3] = center + dir * (halfLen * 0.15f) - n * halfW;
        DrawColoredPolygon(_quadBuf, color);
    }

    private void DrawSoftEllipse(Vector2 center, float rx, float ry, int segments, Color color)
    {
        if (segments < 6 || rx < 1.0f || ry < 1.0f || color.A <= 0.005f)
            return;

        Vector2[] pts = AcquireEllipseBuffer(segments);
        float step = Mathf.Tau / segments;
        for (int i = 0; i < segments; i++)
        {
            float ang = i * step;
            pts[i] = center + new Vector2(MathF.Cos(ang) * rx, MathF.Sin(ang) * ry);
        }
        DrawColoredPolygon(pts, color);
    }

    private void DrawTeardrop(Vector2 center, Vector2 dir, float radius, Color color)
    {
        if (radius < 0.8f || color.A <= 0.005f)
            return;

        Vector2 n = new(-dir.Y, dir.X);
        _quadBuf[0] = center + dir * (radius * 1.45f);
        _quadBuf[1] = center + n * (radius * 0.68f);
        _quadBuf[2] = center - dir * (radius * 0.85f);
        _quadBuf[3] = center - n * (radius * 0.68f);
        DrawColoredPolygon(_quadBuf, color);
    }

    private void DrawDiamond(Vector2 center, float size, Color color)
    {
        if (size < 0.8f || color.A <= 0.005f)
            return;

        _quadBuf[0] = center + new Vector2(0f, -size * 1.25f);
        _quadBuf[1] = center + new Vector2(size * 0.78f, 0f);
        _quadBuf[2] = center + new Vector2(0f, size * 1.25f);
        _quadBuf[3] = center + new Vector2(-size * 0.78f, 0f);
        DrawColoredPolygon(_quadBuf, color);
    }

    private static Vector2 Rotate(Vector2 v, float angle)
    {
        float cs = MathF.Cos(angle);
        float sn = MathF.Sin(angle);
        return new Vector2(v.X * cs - v.Y * sn, v.X * sn + v.Y * cs);
    }

    private static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));
}
