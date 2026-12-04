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
/// Procedural 2D matte-gouache impasto VFX for <see cref="Monsters.ThingsUnframedPortrait"/>
/// and <see cref="Monsters.ThingsStillLifeFrame"/>.
/// Pure <c>_Draw()</c> vector/brushstroke shapes (zero external textures, zero RNG consumption, headless-safe):
/// - <see cref="PlayCanvasRetreat"/> (mode 0, 0.52s): Prussian-indigo &amp; pale cyan wet-paint vortex rings pulling inward.
/// - <see cref="PlayCanvasBreach"/> / <see cref="CreateCanvasBreach"/> (mode 1, 0.46s): vermilion &amp; antique-gold impasto palette-knife slash arc + 8 gouache droplets.
/// - <see cref="PlayGildedGlaze"/> (mode 2, 0.48s): warm tarnished-gold oil-glaze wave &amp; corner frame brackets.
/// - <see cref="PlayPigmentSplash"/> / <see cref="CreatePigmentSplash"/> (mode 3, 0.42s): bruised crimson-plum &amp; ochre thick paint splatter burst.
/// - <see cref="PlayFrameShatter"/> (mode 4, 0.54s): fracturing tarnished-gold frame splinters + shockwave canvas-rip lines.
/// </summary>
public partial class NPaintSplashVfx : Node2D
{
    private enum EffectMode
    {
        CanvasRetreat = 0,
        CanvasBreach = 1,
        GildedGlaze = 2,
        PigmentSplash = 3,
        FrameShatter = 4,
    }

    public const float CanvasRetreatDuration = 0.52f;
    public const float CanvasBreachDuration = 0.46f;
    public const float GildedGlazeDuration = 0.48f;
    public const float PigmentSplashDuration = 0.42f;
    public const float FrameShatterDuration = 0.54f;

    // Matte-gouache gallery pigment palette
    private static readonly Color PrussianIndigo = new("1E3C6E");
    private static readonly Color CeruleanWash = new("457BA8");
    private static readonly Color PaleCyanHighlight = new("A6DFEC");
    private static readonly Color VermilionImpasto = new("D93B2B");
    private static readonly Color AntiqueGold = new("D9A84E");
    private static readonly Color TarnishedGold = new("B98434");
    private static readonly Color PaleGoldGlint = new("F6DFA0");
    private static readonly Color CrimsonPlum = new("7D2446");
    private static readonly Color WarmOchre = new("CE8E34");
    private static readonly Color RawCanvasCream = new("F0E3C7");
    private static readonly Color WalnutCharcoal = new("241B19");

    private EffectMode _mode;
    private Vector2 _worldOrigin;
    private Vector2 _localOrigin;
    private float _duration;
    private float _age;
    private bool _exiting;

    /// <summary>When true (preview capture only), automatic _Process is disabled so caller steps exact dt.</summary>
    public bool ManualStepOnly { get; set; }

    public static NPaintSplashVfx? PlayCanvasRetreat(Creature owner)
    {
        Vector2? origin = TryResolveCreatureOrigin(owner, new Vector2(0f, -24f));
        if (!origin.HasValue)
            return null;

        return AttachToCombatVfx(CreateNode(EffectMode.CanvasRetreat, origin.Value, CanvasRetreatDuration));
    }

    public static NPaintSplashVfx? CreateCanvasBreach(Creature target)
    {
        Vector2? origin = TryResolveCreatureOrigin(target, Vector2.Zero);
        if (!origin.HasValue)
            return null;

        return CreateNode(EffectMode.CanvasBreach, origin.Value, CanvasBreachDuration);
    }

    public static NPaintSplashVfx? PlayCanvasBreach(Creature target)
    {
        return AttachToCombatVfx(CreateCanvasBreach(target));
    }

    public static NPaintSplashVfx? PlayGildedGlaze(Creature target)
    {
        Vector2? origin = TryResolveCreatureOrigin(target, new Vector2(0f, -12f));
        if (!origin.HasValue)
            return null;

        return AttachToCombatVfx(CreateNode(EffectMode.GildedGlaze, origin.Value, GildedGlazeDuration));
    }

    public static NPaintSplashVfx? CreatePigmentSplash(Creature target)
    {
        Vector2? origin = TryResolveCreatureOrigin(target, Vector2.Zero);
        if (!origin.HasValue)
            return null;

        return CreateNode(EffectMode.PigmentSplash, origin.Value, PigmentSplashDuration);
    }

    public static NPaintSplashVfx? PlayPigmentSplash(Creature target)
    {
        return AttachToCombatVfx(CreatePigmentSplash(target));
    }

    public static NPaintSplashVfx? PlayFrameShatter(Creature owner)
    {
        Vector2? origin = TryResolveCreatureOrigin(owner, new Vector2(0f, -28f));
        if (!origin.HasValue)
            return null;

        return AttachToCombatVfx(CreateNode(EffectMode.FrameShatter, origin.Value, FrameShatterDuration));
    }

    public static NPaintSplashVfx? PlayAt(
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
            1 => EffectMode.CanvasBreach,
            2 => EffectMode.GildedGlaze,
            3 => EffectMode.PigmentSplash,
            4 => EffectMode.FrameShatter,
            _ => EffectMode.CanvasRetreat,
        };
        float duration = mode switch
        {
            EffectMode.CanvasBreach => CanvasBreachDuration,
            EffectMode.GildedGlaze => GildedGlazeDuration,
            EffectMode.PigmentSplash => PigmentSplashDuration,
            EffectMode.FrameShatter => FrameShatterDuration,
            _ => CanvasRetreatDuration,
        };

        NPaintSplashVfx effect = CreateNode(mode, worldOrigin, duration);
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

        var room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room))
            return null;

        var creatureNode = Sts2VersionSeam.GetCreatureNode(creature) ?? creature.GetCreatureNode();
        if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode))
            return null;

        return creatureNode.VfxSpawnPosition + offset;
    }

    private static NPaintSplashVfx CreateNode(EffectMode mode, Vector2 worldOrigin, float duration) =>
        new()
        {
            _mode = mode,
            _worldOrigin = worldOrigin,
            _duration = duration,
            ZAsRelative = false,
            ZIndex = 44,
        };

    private static NPaintSplashVfx? AttachToCombatVfx(NPaintSplashVfx? effect)
    {
        if (effect == null)
            return null;

        var container = NCombatRoom.Instance?.CombatVfxContainer;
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
            case EffectMode.CanvasRetreat:
                DrawCanvasRetreat(u);
                break;
            case EffectMode.CanvasBreach:
                DrawCanvasBreach(u);
                break;
            case EffectMode.GildedGlaze:
                DrawGildedGlaze(u);
                break;
            case EffectMode.PigmentSplash:
                DrawPigmentSplash(u);
                break;
            case EffectMode.FrameShatter:
                DrawFrameShatter(u);
                break;
        }
    }

    private void DrawCanvasRetreat(float u)
    {
        // Soft Rembrandt-indigo & spectral pale-cyan tapered brushstroke swirls pulling into the canvas
        float alpha = Mathf.SmoothStep(0f, 0.14f, u) * (1f - Mathf.SmoothStep(0.68f, 1.0f, u));
        if (alpha <= 0.01f)
            return;

        float easeIn = MathF.Pow(u, 1.40f);
        float spin = -u * Mathf.Tau * 1.05f;

        // Subtle matte indigo wash shrinking inside the frame aperture (elliptical to fit portrait aspect)
        float poolRx = Mathf.Lerp(78f, 18f, easeIn);
        float poolRy = Mathf.Lerp(98f, 24f, easeIn);
        DrawSoftEllipse(_localOrigin, poolRx, poolRy, 24, WithAlpha(PrussianIndigo, 0.24f * alpha));

        // 3 tapered crescent oil-varnish wisps spiraling inward (pointed ends, zero blunt ring seams)
        for (int ring = 0; ring < 3; ring++)
        {
            float ringPhase = Mathf.Clamp(u * 1.14f - ring * 0.09f, 0f, 1f);
            float rBase = Mathf.Lerp(102f - ring * 20f, 16f + ring * 5f, MathF.Pow(ringPhase, 1.32f));
            float peakW = Mathf.Lerp(12.5f - ring * 2.2f, 3.0f, ringPhase);
            float startAngle = spin * (1f + ring * 0.30f) + ring * 2.15f;
            float sweep = Mathf.Tau * (0.54f - ring * 0.07f);

            Color strokeColor = ring switch
            {
                0 => PrussianIndigo,
                1 => CeruleanWash,
                _ => PaleCyanHighlight,
            };

            DrawTaperedArc(_localOrigin, rBase, rBase * 1.18f, startAngle, startAngle + sweep, 26, peakW + 3.0f, WithAlpha(WalnutCharcoal, 0.34f * alpha));
            DrawTaperedArc(_localOrigin, rBase, rBase * 1.18f, startAngle, startAngle + sweep, 26, peakW, WithAlpha(strokeColor, (ring == 2 ? 0.68f : 0.78f) * alpha));

            // Delicate trailing ethereal Intangible highlight ribbon on opposite side
            float oppStart = startAngle + Mathf.Pi + 0.22f;
            DrawTaperedArc(_localOrigin, rBase * 0.86f, rBase * 1.02f, oppStart, oppStart + sweep * 0.44f, 16, MathF.Max(2.0f, peakW * 0.42f), WithAlpha(PaleCyanHighlight, 0.56f * alpha));
        }

        // 7 wet pigment droplets spiraling gently inward toward the painting bust
        for (int i = 0; i < 7; i++)
        {
            float baseAngle = i * (Mathf.Tau / 7f) + spin * 1.28f + (i % 2 == 0 ? 0.14f : -0.09f);
            float dist = Mathf.Lerp(98f + (i % 3) * 14f, 10f, easeIn);
            Vector2 dir = new(MathF.Cos(baseAngle), MathF.Sin(baseAngle) * 1.16f);
            Vector2 inwardTangent = Vector2.FromAngle(baseAngle + 2.25f);
            Vector2 pos = _localOrigin + dir * dist;
            float radius = Mathf.Lerp(6.2f, 2.2f, u);

            DrawTeardrop(pos, inwardTangent, radius * 1.24f, WithAlpha(WalnutCharcoal, 0.38f * alpha));
            DrawTeardrop(pos, inwardTangent, radius, WithAlpha(i % 2 == 0 ? PaleCyanHighlight : CeruleanWash, 0.82f * alpha));
        }

        // Subtle ghostly seal shimmer as the figure flattens onto oil canvas
        if (u > 0.56f)
        {
            float flashU = (u - 0.56f) / 0.44f;
            float coreAlpha = MathF.Sin(flashU * Mathf.Pi) * 0.58f;
            DrawDiamond(_localOrigin, Mathf.Lerp(20f, 8f, flashU), WithAlpha(PaleCyanHighlight, coreAlpha));
        }
    }

    private void DrawCanvasBreach(float u)
    {
        // Explosive tapered vermilion & antique-gold impasto palette-knife slash crescent + gouache droplets
        float alpha = Mathf.SmoothStep(0f, 0.06f, u) * (1f - Mathf.SmoothStep(0.46f, 1.0f, u));
        if (alpha <= 0.01f)
            return;

        float sweepProg = 1f - MathF.Pow(1f - Mathf.Clamp(u / 0.42f, 0f, 1f), 2.8f);
        float slashRadius = Mathf.Lerp(80f, 122f, 1f - MathF.Pow(1f - u, 2.0f));
        Vector2 arcCenter = _localOrigin + new Vector2(32f, 26f);

        float startAngle = -2.52f;
        float endAngle = Mathf.Lerp(-2.12f, -0.46f, sweepProg);
        float arcSpan = MathF.Max(0.24f, endAngle - startAngle);
        float peakThick = Mathf.Lerp(36f, 10f, u);

        // Dark walnut under-stroke giving crisp hand-painted gouache silhouette weight
        DrawTaperedArc(arcCenter, slashRadius, slashRadius * 0.94f, startAngle - 0.04f, startAngle + arcSpan + 0.04f, 28, peakThick + 8f, WithAlpha(WalnutCharcoal, 0.58f * alpha));
        // Wide vermilion impasto knife smear tapering cleanly to razor points
        DrawTaperedArc(arcCenter, slashRadius, slashRadius * 0.94f, startAngle, startAngle + arcSpan, 28, peakThick, WithAlpha(VermilionImpasto, 0.94f * alpha));
        // Secondary crimson-plum dry-brush streak along inner belly
        DrawTaperedArc(arcCenter, slashRadius - peakThick * 0.24f, (slashRadius - peakThick * 0.24f) * 0.94f, startAngle + arcSpan * 0.10f, startAngle + arcSpan * 0.90f, 22, peakThick * 0.40f, WithAlpha(CrimsonPlum, 0.72f * alpha));
        // Antique-gold inner bevel edge along palette-knife ridge
        DrawTaperedArc(arcCenter, slashRadius + peakThick * 0.14f, (slashRadius + peakThick * 0.14f) * 0.94f, startAngle + arcSpan * 0.18f, startAngle + arcSpan * 0.98f, 22, MathF.Max(3.4f, peakThick * 0.28f), WithAlpha(AntiqueGold, 0.88f * alpha));
        // Crisp warm cream impasto crest near leading edge
        DrawTaperedArc(arcCenter, slashRadius + peakThick * 0.26f, (slashRadius + peakThick * 0.26f) * 0.94f, startAngle + arcSpan * 0.42f, startAngle + arcSpan * 0.99f, 16, MathF.Max(2.0f, peakThick * 0.14f), WithAlpha(RawCanvasCream, 0.86f * alpha));

        // Sharp tapered diagonal palette-knife scar crossing impact center
        float scarLen = Mathf.Lerp(42f, 88f, sweepProg);
        Vector2 scarDir = Vector2.FromAngle(-0.62f);
        float scarHalfW = Mathf.Lerp(5.8f, 1.6f, u);
        DrawTaperedBlade(_localOrigin, scarDir, scarLen + 6f, scarHalfW + 1.8f, WithAlpha(WalnutCharcoal, 0.48f * alpha));
        DrawTaperedBlade(_localOrigin, scarDir, scarLen, scarHalfW, WithAlpha(AntiqueGold, 0.88f * alpha));
        DrawTaperedBlade(_localOrigin, scarDir, scarLen * 0.70f, scarHalfW * 0.45f, WithAlpha(PaleGoldGlint, 0.92f * alpha));

        // 9 asymmetric radial gouache paint droplets bursting outward
        for (int i = 0; i < 9; i++)
        {
            float angle = -2.62f + i * 0.34f + (i % 2 == 0 ? 0.09f : -0.12f);
            float maxDist = 72f + (i % 3) * 28f + (i % 2) * 10f;
            float dist = Mathf.Lerp(16f, maxDist, 1f - MathF.Pow(1f - u, 2.3f));
            Vector2 dir = Vector2.FromAngle(angle);
            Vector2 pos = _localOrigin + dir * dist + Vector2.Down * (28f * u * u);
            float dropR = (7.8f - (i % 3) * 1.5f) * (1f - 0.50f * u);
            Color dropColor = (i % 3) switch
            {
                0 => VermilionImpasto,
                1 => AntiqueGold,
                _ => CrimsonPlum,
            };

            DrawTeardrop(pos - dir * 2.5f, dir, dropR * 1.24f, WithAlpha(WalnutCharcoal, 0.46f * alpha));
            DrawTeardrop(pos, dir, dropR, WithAlpha(dropColor, 0.92f * alpha));
        }
    }

    private void DrawGildedGlaze(float u)
    {
        // Painterly molten-honey & tarnished-gold oil-varnish brushstrokes sweeping up across the canvas
        float alpha = Mathf.SmoothStep(0f, 0.14f, u) * (1f - Mathf.SmoothStep(0.60f, 1.0f, u));
        if (alpha <= 0.01f)
            return;

        float easeOut = 1f - MathF.Pow(1f - u, 2.1f);

        // Soft warm amber-gold glaze wash (vertical portrait-proportioned ellipse)
        DrawSoftEllipse(_localOrigin, Mathf.Lerp(46f, 76f, easeOut), Mathf.Lerp(62f, 96f, easeOut), 24, WithAlpha(AntiqueGold, 0.20f * alpha));

        // Diagonal glossy varnish sheen ribbon wiping downward across the painting
        float wipeY = Mathf.Lerp(-76f, 64f, easeOut);
        Vector2 sheenCenter = _localOrigin + new Vector2(0f, wipeY);
        Vector2 sheenDir = Vector2.FromAngle(-0.34f);
        DrawTaperedBlade(sheenCenter, sheenDir, 68f, Mathf.Lerp(9.5f, 3.0f, u), WithAlpha(PaleGoldGlint, 0.32f * alpha));

        // 2 asymmetric sweeping tarnished-gold lacquer ribbon arcs embracing left & right sides (no hard reticle brackets)
        float rx = Mathf.Lerp(42f, 78f, easeOut);
        float ry = Mathf.Lerp(56f, 98f, easeOut);
        float ribW = Mathf.Lerp(12.0f, 2.8f, u);
        float leftStart = 2.15f - easeOut * 0.45f;
        float rightStart = -0.95f - easeOut * 0.45f;

        DrawTaperedArc(_localOrigin, rx, ry, leftStart, leftStart + 1.85f, 22, ribW + 2.8f, WithAlpha(WalnutCharcoal, 0.34f * alpha));
        DrawTaperedArc(_localOrigin, rx, ry, leftStart, leftStart + 1.85f, 22, ribW, WithAlpha(TarnishedGold, 0.78f * alpha));
        DrawTaperedArc(_localOrigin, rx * 0.96f, ry * 0.96f, leftStart + 0.25f, leftStart + 1.60f, 18, ribW * 0.44f, WithAlpha(PaleGoldGlint, 0.84f * alpha));

        DrawTaperedArc(_localOrigin, rx, ry, rightStart, rightStart + 1.85f, 22, ribW + 2.8f, WithAlpha(WalnutCharcoal, 0.34f * alpha));
        DrawTaperedArc(_localOrigin, rx, ry, rightStart, rightStart + 1.85f, 22, ribW, WithAlpha(AntiqueGold, 0.80f * alpha));
        DrawTaperedArc(_localOrigin, rx * 0.96f, ry * 0.96f, rightStart + 0.25f, rightStart + 1.60f, 18, ribW * 0.44f, WithAlpha(PaleGoldGlint, 0.84f * alpha));

        // 7 rising gold-leaf paint flecks & small honey-varnish glints
        float[] xOffsets = [-56f, -34f, -14f, 10f, 32f, 52f, -4f];
        float[] yStarts = [36f, -18f, 48f, -26f, 28f, -6f, 12f];
        for (int i = 0; i < xOffsets.Length; i++)
        {
            float rise = Mathf.Lerp(0f, 58f + (i % 3) * 18f, easeOut);
            float sway = MathF.Sin(u * 6.5f + i * 1.4f) * 5f;
            Vector2 pos = _localOrigin + new Vector2(xOffsets[i] + sway, yStarts[i] - rise);
            float sz = (5.8f - (i % 3) * 1.2f) * (1f - 0.42f * u);
            Color c = i % 2 == 0 ? PaleGoldGlint : AntiqueGold;
            DrawDiamond(pos, sz * 1.28f, WithAlpha(WalnutCharcoal, 0.30f * alpha));
            DrawDiamond(pos, sz, WithAlpha(c, 0.90f * alpha));
        }
    }

    private void DrawPigmentSplash(float u)
    {
        // Bruised crimson-plum & warm ochre thick paint splatter burst
        float alpha = Mathf.SmoothStep(0f, 0.08f, u) * (1f - Mathf.SmoothStep(0.42f, 1.0f, u));
        if (alpha <= 0.01f)
            return;

        float burst = 1f - MathF.Pow(1f - u, 2.5f);
        float coreScale = Mathf.Lerp(0.55f, 1.15f, burst);

        // Organic asymmetric 9-point thick gouache paint blotch at impact center
        var blotch = new Vector2[9];
        var innerBlotch = new Vector2[9];
        float[] radBias = [1.08f, 0.56f, 0.94f, 0.62f, 1.16f, 0.52f, 1.02f, 0.64f, 0.88f];
        for (int i = 0; i < 9; i++)
        {
            float ang = i * (Mathf.Tau / 9f) + 0.18f;
            float rad = 32f * radBias[i] * coreScale;
            blotch[i] = _localOrigin + Vector2.FromAngle(ang) * rad;
            innerBlotch[i] = _localOrigin + Vector2.FromAngle(ang + 0.06f) * (rad * 0.82f);
        }
        DrawColoredPolygon(blotch, WithAlpha(WalnutCharcoal, 0.44f * alpha));
        DrawColoredPolygon(innerBlotch, WithAlpha(CrimsonPlum, 0.88f * alpha));

        // Warm ochre secondary dab slightly offset
        DrawSoftEllipse(_localOrigin + new Vector2(-10f * burst, -8f * burst), 13f * (1f - 0.25f * u), 10f * (1f - 0.25f * u), 12, WithAlpha(WarmOchre, 0.85f * alpha));

        // 7 deterministic radial wet-paint splatter teardrops
        for (int i = 0; i < 7; i++)
        {
            float ang = i * (Mathf.Tau / 7f) - 0.35f + (i % 2 == 0 ? 0.14f : -0.12f);
            float dist = Mathf.Lerp(16f, 76f + (i % 3) * 18f, burst);
            Vector2 dir = Vector2.FromAngle(ang);
            Vector2 pos = _localOrigin + dir * dist + Vector2.Down * (22f * u * u);
            float r = (7.4f - (i % 3) * 1.4f) * (1f - 0.48f * u);
            Color c = i % 2 == 0 ? CrimsonPlum : WarmOchre;

            DrawTeardrop(pos - dir * 2.5f, dir, r * 1.22f, WithAlpha(WalnutCharcoal, 0.45f * alpha));
            DrawTeardrop(pos, dir, r, WithAlpha(c, 0.92f * alpha));
        }
    }

    private void DrawFrameShatter(float u)
    {
        // Painterly shattered antique gilded frame wood splinters, torn linen-canvas wisps & dried paint chips
        // (Strictly asymmetric angles & broken tapered dust puffs — zero geometric rings or 4-fold crosshair cracks)
        float alpha = Mathf.SmoothStep(0f, 0.06f, u) * (1f - Mathf.SmoothStep(0.54f, 1.0f, u));
        if (alpha <= 0.01f)
            return;

        float easeOut = 1f - MathF.Pow(1f - u, 2.35f);

        // Soft warm plaster/varnish dust flash behind flying splinters
        DrawSoftEllipse(_localOrigin, Mathf.Lerp(32f, 94f, easeOut), Mathf.Lerp(38f, 102f, easeOut), 18, WithAlpha(TarnishedGold, 0.16f * alpha));

        // 3 broken, tapered warm-linen dust wave wisps (non-continuous, staggered radii)
        float[] puffStart = [-2.65f, -0.58f, 1.28f];
        float[] puffSpan = [1.45f, 1.32f, 1.52f];
        float[] puffScale = [0.94f, 1.08f, 0.98f];
        for (int p = 0; p < 3; p++)
        {
            float r = Mathf.Lerp(26f, 108f * puffScale[p], easeOut);
            float w = Mathf.Lerp(10.5f, 2.2f, u);
            DrawTaperedArc(_localOrigin, r, r * 1.06f, puffStart[p], puffStart[p] + puffSpan[p], 18, w + 2.4f, WithAlpha(WalnutCharcoal, 0.30f * alpha));
            DrawTaperedArc(_localOrigin, r, r * 1.06f, puffStart[p], puffStart[p] + puffSpan[p], 18, w, WithAlpha(RawCanvasCream, 0.56f * alpha));
        }

        // 5 irregular outward-tapered canvas-tear shreds (prime count, staggered starts & angles)
        float[] tearAngles = [-2.58f, -1.42f, -0.26f, 0.94f, 2.16f];
        float[] tearLengths = [72f, 52f, 84f, 48f, 66f];
        float[] tearOffsets = [10f, 22f, 14f, 26f, 16f];
        for (int i = 0; i < tearAngles.Length; i++)
        {
            Vector2 dir = Vector2.FromAngle(tearAngles[i]);
            float startR = Mathf.Lerp(4f, tearOffsets[i], easeOut);
            float reach = Mathf.Lerp(18f, tearLengths[i], easeOut);
            Vector2 mid = _localOrigin + dir * (startR + reach * 0.45f);
            float halfLen = reach * 0.36f;
            float halfW = Mathf.Lerp(3.2f, 1.0f, u) * (i % 2 == 0 ? 1.05f : 0.78f);
            DrawTaperedBlade(mid, dir, halfLen + 2.5f, halfW + 1.2f, WithAlpha(WalnutCharcoal, 0.36f * alpha));
            DrawTaperedBlade(mid, dir, halfLen, halfW, WithAlpha(i % 2 == 0 ? PaleGoldGlint : RawCanvasCream, 0.70f * alpha));
        }

        // 11 tumbling antique gilded-wood & dark walnut frame splinters bursting outward with gravity
        float[] shardAngles = [-2.88f, -2.30f, -1.78f, -1.18f, -0.68f, -0.14f, 0.36f, 0.92f, 1.54f, 2.18f, 2.66f];
        float[] shardDists = [108f, 134f, 94f, 126f, 142f, 104f, 128f, 88f, 118f, 136f, 96f];
        for (int i = 0; i < shardAngles.Length; i++)
        {
            float ang = shardAngles[i];
            Vector2 dir = Vector2.FromAngle(ang);
            float dist = Mathf.Lerp(22f, shardDists[i], easeOut);
            float gravity = (48f + (i % 3) * 18f) * u * u;
            Vector2 pos = _localOrigin + dir * dist + Vector2.Down * gravity;
            float rot = ang + 0.4f + u * (i % 2 == 0 ? 4.2f : -3.7f);
            float halfLen = (13.5f + (i % 4) * 3.8f) * (1f - 0.24f * u);
            float halfW = (4.8f - (i % 3) * 1.0f) * (1f - 0.22f * u);
            Color woodColor = (i % 3) switch
            {
                0 => TarnishedGold,
                1 => AntiqueGold,
                _ => new Color("5C3D26"), // aged walnut inner frame wood
            };

            DrawSplinter(pos, halfLen, halfW, rot, woodColor, alpha);
        }

        // 6 small chipped oil-paint flakes (ochre, dusty crimson, raw canvas) fluttering loose
        float[] chipAngles = [-2.05f, -0.92f, 0.12f, 1.24f, 2.42f, -3.02f];
        for (int i = 0; i < chipAngles.Length; i++)
        {
            Vector2 dir = Vector2.FromAngle(chipAngles[i]);
            float dist = Mathf.Lerp(14f, 86f + (i % 3) * 20f, easeOut);
            Vector2 pos = _localOrigin + dir * dist + Vector2.Down * (36f * u * u);
            float r = (5.4f - (i % 2) * 1.2f) * (1f - 0.35f * u);
            Color chipColor = (i % 3) switch
            {
                0 => WarmOchre,
                1 => CrimsonPlum,
                _ => RawCanvasCream,
            };
            DrawTeardrop(pos, dir, r * 1.25f, WithAlpha(WalnutCharcoal, 0.45f * alpha));
            DrawTeardrop(pos, dir, r, WithAlpha(chipColor, 0.88f * alpha));
        }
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

        // Prevent closed-loop self-intersection in earcut triangulation
        if (span > Mathf.Tau - 0.12f)
            endAngle = startAngle + Mathf.Tau - 0.12f;

        float maxHalfW = MathF.Min(rx, ry) * 0.62f;
        // Deduplicate start & end tips (2 * segments strictly unique vertices on a simple Jordan curve)
        var poly = new Vector2[segments * 2];

        poly[0] = center + new Vector2(MathF.Cos(startAngle) * rx, MathF.Sin(startAngle) * ry);
        poly[segments] = center + new Vector2(MathF.Cos(endAngle) * rx, MathF.Sin(endAngle) * ry);

        for (int i = 1; i < segments; i++)
        {
            float t = i / (float)segments;
            float ang = Mathf.Lerp(startAngle, endAngle, t);
            // Smooth teardrop taper: razor pointed at ends, fuller near 58% toward leading tip
            float env = MathF.Sin(t * Mathf.Pi);
            float rawHalfW = peakWidth * 0.5f * MathF.Pow(env, 0.82f) * (0.78f + 0.32f * t);
            float halfW = Mathf.Clamp(rawHalfW, 0.45f, maxHalfW);

            float cs = MathF.Cos(ang);
            float sn = MathF.Sin(ang);
            Vector2 spine = center + new Vector2(cs * rx, sn * ry);
            Vector2 normal = new Vector2(cs / rx, sn / ry).Normalized();

            poly[i] = spine + normal * halfW;
            poly[segments * 2 - i] = spine - normal * halfW;
        }

        if (Geometry2D.TriangulatePolygon(poly).Length < 3)
            return;

        DrawColoredPolygon(poly, color);
    }

    private void DrawTaperedBlade(Vector2 center, Vector2 dir, float halfLen, float halfW, Color color)
    {
        if (color.A <= 0.005f)
            return;

        Vector2 n = new(-dir.Y, dir.X);
        var pts = new Vector2[]
        {
            center - dir * halfLen,
            center - dir * (halfLen * 0.20f) + n * halfW,
            center + dir * halfLen,
            center + dir * (halfLen * 0.15f) - n * halfW,
        };
        DrawColoredPolygon(pts, color);
    }

    private void DrawSoftEllipse(Vector2 center, float rx, float ry, int segments, Color color)
    {
        if (segments < 6 || color.A <= 0.005f)
            return;

        var pts = new Vector2[segments];
        for (int i = 0; i < segments; i++)
        {
            float ang = i * (Mathf.Tau / segments);
            pts[i] = center + new Vector2(MathF.Cos(ang) * rx, MathF.Sin(ang) * ry);
        }
        DrawColoredPolygon(pts, color);
    }

    private void DrawSplinter(Vector2 center, float halfLen, float halfW, float rot, Color goldColor, float alpha)
    {
        var pts = new Vector2[]
        {
            center + Rotate(new Vector2(-halfLen, -halfW * 0.65f), rot),
            center + Rotate(new Vector2(halfLen * 0.85f, -halfW), rot),
            center + Rotate(new Vector2(halfLen, halfW * 0.35f), rot),
            center + Rotate(new Vector2(-halfLen * 0.72f, halfW), rot),
        };
        DrawColoredPolygon(pts, WithAlpha(goldColor, 0.92f * alpha));
        var loop = new Vector2[5] { pts[0], pts[1], pts[2], pts[3], pts[0] };
        DrawPolyline(loop, WithAlpha(WalnutCharcoal, 0.65f * alpha), 1.8f, antialiased: true);
        DrawLine(
            center + Rotate(new Vector2(-halfLen * 0.65f, -halfW * 0.2f), rot),
            center + Rotate(new Vector2(halfLen * 0.65f, -halfW * 0.2f), rot),
            WithAlpha(PaleGoldGlint, 0.80f * alpha),
            1.4f,
            antialiased: true);
    }

    private void DrawTeardrop(Vector2 center, Vector2 dir, float radius, Color color)
    {
        Vector2 n = new(-dir.Y, dir.X);
        var pts = new Vector2[]
        {
            center + dir * (radius * 1.45f),
            center + n * (radius * 0.68f),
            center - dir * (radius * 0.85f),
            center - n * (radius * 0.68f),
        };
        DrawColoredPolygon(pts, color);
    }

    private void DrawDiamond(Vector2 center, float size, Color color)
    {
        var pts = new Vector2[]
        {
            center + new Vector2(0f, -size * 1.25f),
            center + new Vector2(size * 0.78f, 0f),
            center + new Vector2(0f, size * 1.25f),
            center + new Vector2(-size * 0.78f, 0f),
        };
        DrawColoredPolygon(pts, color);
    }

    private static Vector2 Rotate(Vector2 v, float angle)
    {
        float cs = MathF.Cos(angle);
        float sn = MathF.Sin(angle);
        return new Vector2(v.X * cs - v.Y * sn, v.X * sn + v.Y * cs);
    }

    private static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));
}
