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
/// Lightweight procedural 2D gouache woodblock ink-stamp VFX for <see cref="Monsters.ThingsMisprintTypeImp"/>.
/// Pure <c>_Draw()</c> vector/ink shapes (zero external textures, zero RNG consumption, headless-safe):
/// - <see cref="PlayStampImpact"/> / <see cref="CreateStampImpact"/>: carved vermilion or cobalt woodblock seal + 6 radial ink droplets (0.42s).
/// - <see cref="PlayStampSwap"/>: expanding ink ring + flipping diamond seal flash around the imp's head/torso (0.48s).
/// - <see cref="PlayGlyphTrigger"/>: crisp pulse halo + upward ink flecks when Blade or Shield Glyph triggers (0.34s).
/// </summary>
public partial class NMisprintStampVfx : Node2D
{
    private enum EffectMode
    {
        StampImpact,
        StampSwap,
        GlyphTrigger,
    }

    public const float ImpactDuration = 0.42f;
    public const float SwapDuration = 0.48f;
    public const float GlyphTriggerDuration = 0.34f;

    private static readonly Color VermilionInk = new("D63D2F");
    private static readonly Color VermilionHighlight = new("F4846E");
    private static readonly Color CobaltInk = new("2B6CB8");
    private static readonly Color CobaltHighlight = new("7FB4EE");
    private static readonly Color WoodblockCharcoal = new("201A19");
    private static readonly Color ParchmentRim = new("F4E7CF");

    private EffectMode _mode;
    private bool _isBlade;
    private Vector2 _worldOrigin;
    private Vector2 _localOrigin;
    private float _duration;
    private float _age;
    private bool _exiting;

    // Cached scratch polygon buffers eliminate per-frame Vector2[] allocations inside _Draw().
    private readonly Vector2[] _pts4 = new Vector2[4];
    private readonly Vector2[] _pts4Inner = new Vector2[4];
    private readonly Vector2[] _pts5 = new Vector2[5];
    private readonly Vector2[] _pts6 = new Vector2[6];
    private readonly Vector2[] _pts7 = new Vector2[7];
    private readonly Vector2[] _pts8 = new Vector2[8];
    private readonly Vector2[] _pts9 = new Vector2[9];

    /// <summary>When true (preview capture only), automatic _Process is disabled so caller steps exact dt.</summary>
    public bool ManualStepOnly { get; set; }

    public static NMisprintStampVfx? CreateStampImpact(Creature target, bool isBlade)
    {
        if (TestMode.IsOn)
            return null;

        var room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room))
            return null;

        var targetNode = Sts2VersionSeam.GetCreatureNode(target) ?? target.GetCreatureNode();
        if (targetNode == null || !GodotObject.IsInstanceValid(targetNode))
            return null;

        return CreateNode(EffectMode.StampImpact, isBlade, targetNode.VfxSpawnPosition, ImpactDuration);
    }

    public static NMisprintStampVfx? PlayStampImpact(Creature target, bool isBlade)
    {
        NMisprintStampVfx? effect = CreateStampImpact(target, isBlade);
        return AttachToCombatVfx(effect);
    }

    public static NMisprintStampVfx? PlayStampSwap(Creature owner, bool toBlade)
    {
        if (TestMode.IsOn)
            return null;

        var room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room))
            return null;

        var ownerNode = Sts2VersionSeam.GetCreatureNode(owner) ?? owner.GetCreatureNode();
        if (ownerNode == null || !GodotObject.IsInstanceValid(ownerNode))
            return null;

        Vector2 origin = ownerNode.VfxSpawnPosition + new Vector2(-10f, -78f);
        NMisprintStampVfx effect = CreateNode(EffectMode.StampSwap, toBlade, origin, SwapDuration);
        return AttachToCombatVfx(effect);
    }

    public static NMisprintStampVfx? PlayGlyphTrigger(Creature owner, bool isBlade)
    {
        if (TestMode.IsOn)
            return null;

        var room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room))
            return null;

        var ownerNode = Sts2VersionSeam.GetCreatureNode(owner) ?? owner.GetCreatureNode();
        if (ownerNode == null || !GodotObject.IsInstanceValid(ownerNode))
            return null;

        Vector2 origin = ownerNode.VfxSpawnPosition + new Vector2(-10f, -72f);
        NMisprintStampVfx effect = CreateNode(EffectMode.GlyphTrigger, isBlade, origin, GlyphTriggerDuration);
        return AttachToCombatVfx(effect);
    }

    public static NMisprintStampVfx? PlayAt(
        Node? container,
        Vector2 worldOrigin,
        bool isBlade,
        int modeIndex = 0,
        bool addImmediately = false,
        bool manualStepOnly = false)
    {
        if (container == null || !GodotObject.IsInstanceValid(container))
            return null;

        EffectMode mode = modeIndex switch
        {
            1 => EffectMode.StampSwap,
            2 => EffectMode.GlyphTrigger,
            _ => EffectMode.StampImpact,
        };
        float duration = mode switch
        {
            EffectMode.StampSwap => SwapDuration,
            EffectMode.GlyphTrigger => GlyphTriggerDuration,
            _ => ImpactDuration,
        };

        NMisprintStampVfx effect = CreateNode(mode, isBlade, worldOrigin, duration);
        effect.ManualStepOnly = manualStepOnly;
        if (addImmediately)
            container.AddChild(effect);
        else
            container.AddChildSafely(effect);
        return effect;
    }

    private static NMisprintStampVfx CreateNode(EffectMode mode, bool isBlade, Vector2 worldOrigin, float duration) =>
        new()
        {
            _mode = mode,
            _isBlade = isBlade,
            _worldOrigin = worldOrigin,
            _duration = duration,
            ZAsRelative = true,
            ZIndex = 5,
        };

    private static NMisprintStampVfx? AttachToCombatVfx(NMisprintStampVfx? effect)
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
        Color ink = _isBlade ? VermilionInk : CobaltInk;
        Color hi = _isBlade ? VermilionHighlight : CobaltHighlight;

        switch (_mode)
        {
            case EffectMode.StampImpact:
                DrawStampImpact(u, ink, hi);
                break;
            case EffectMode.StampSwap:
                DrawStampSwap(u, ink, hi);
                break;
            case EffectMode.GlyphTrigger:
                DrawGlyphTrigger(u, ink, hi);
                break;
        }
    }

    private void DrawStampImpact(float u, Color ink, Color hi)
    {
        // Snappy woodblock strike slam (quick scale punch in 0..0.18, then crisp gouache fade)
        float punch = u < 0.18f
            ? Mathf.Lerp(1.38f, 0.96f, u / 0.18f)
            : Mathf.Lerp(0.96f, 1.08f, (u - 0.18f) / 0.82f);
        float alpha = (1f - Mathf.SmoothStep(0.32f, 1.0f, u)) * Mathf.SmoothStep(0f, 0.06f, u);
        if (alpha <= 0.01f)
            return;

        float half = 42f * punch;
        float tilt = _isBlade ? -0.11f : 0.09f;

        // Carved rectangular woodblock seal stamp border (double frame with notched corners)
        DrawRotatedBeveledRect(_localOrigin, new Vector2(half * 2.0f, half * 2.0f), tilt, WithAlpha(WoodblockCharcoal, 0.42f * alpha), filled: true);
        DrawRotatedBeveledRect(_localOrigin, new Vector2(half * 1.92f, half * 1.92f), tilt, WithAlpha(ink, 0.90f * alpha), filled: false, lineWidth: 5.5f);
        DrawRotatedBeveledRect(_localOrigin, new Vector2(half * 1.54f, half * 1.54f), tilt, WithAlpha(hi, 0.72f * alpha), filled: false, lineWidth: 2.4f);

        // Inner carved emblem: crossed blade slash (刃) or faceted shield crest (盾)
        if (_isBlade)
        {
            DrawBladeEmblem(_localOrigin, half * 0.70f, tilt, ink, hi, alpha);
        }
        else
        {
            DrawShieldEmblem(_localOrigin, half * 0.68f, tilt, ink, hi, alpha);
        }

        // 6 deterministic radial gouache ink droplets splattering outward from impact center
        for (int i = 0; i < 6; i++)
        {
            float angle = i * (Mathf.Tau / 6f) + (i % 2 == 0 ? 0.22f : -0.16f) + tilt;
            float dist = Mathf.Lerp(20f, 78f + (i % 3) * 14f, 1f - MathF.Pow(1f - u, 2.2f));
            Vector2 dir = Vector2.FromAngle(angle);
            Vector2 pos = _localOrigin + dir * dist + Vector2.Down * (18f * u * u);
            float radius = (6.8f - (i % 2) * 1.6f) * (1f - 0.55f * u);
            float dropAlpha = alpha * (1f - 0.25f * u);

            DrawTeardrop(_localOrigin + dir * (dist * 0.94f) + Vector2.Down * (18f * u * u), dir, radius * 1.25f, WithAlpha(WoodblockCharcoal, 0.52f * dropAlpha));
            DrawTeardrop(pos, dir, radius, WithAlpha(i % 3 == 0 ? hi : ink, 0.92f * dropAlpha));
        }
    }

    private void DrawStampSwap(float u, Color ink, Color hi)
    {
        Color oldInk = _isBlade ? CobaltInk : VermilionInk;
        float alpha = (1f - Mathf.SmoothStep(0.55f, 1.0f, u)) * Mathf.SmoothStep(0f, 0.08f, u);
        if (alpha <= 0.01f)
            return;

        // Expanding carved ink ring tightly framing the flipping forehead stamp
        float ringRadius = Mathf.Lerp(18f, 64f, 1f - MathF.Pow(1f - u, 2.0f));
        float ringWidth = Mathf.Lerp(5.8f, 1.8f, u);
        DrawArc(_localOrigin, ringRadius, 0f, Mathf.Tau, 36, WithAlpha(WoodblockCharcoal, 0.34f * alpha), ringWidth + 2.4f, antialiased: true);
        DrawArc(_localOrigin, ringRadius, 0f, Mathf.Tau, 36, WithAlpha(ink, 0.88f * alpha), ringWidth, antialiased: true);

        // Secondary crisp inner ring flashing during the snap turn (0.28..0.85)
        if (u > 0.22f)
        {
            float su = Mathf.Clamp((u - 0.22f) / 0.78f, 0f, 1f);
            float innerR = Mathf.Lerp(12f, 48f, su);
            DrawArc(_localOrigin, innerR, 0f, Mathf.Tau, 28, WithAlpha(hi, 0.72f * (1f - su)), 2.8f * (1f - 0.5f * su), antialiased: true);
        }

        // Flipping diamond seal plate: foreshortens horizontally through cosine flip at u = 0.46!
        float flipCos = MathF.Cos(u * Mathf.Pi);
        float scaleX = MathF.Max(0.08f, MathF.Abs(flipCos));
        bool showNewFace = u >= 0.46f;
        Color faceInk = showNewFace ? ink : oldInk;
        float diamondSize = Mathf.Lerp(18f, 28f, MathF.Sin(u * Mathf.Pi)) * (showNewFace ? 1.06f : 0.95f);

        _pts4[0] = _localOrigin + new Vector2(0f, -diamondSize);
        _pts4[1] = _localOrigin + new Vector2(diamondSize * scaleX, 0f);
        _pts4[2] = _localOrigin + new Vector2(0f, diamondSize);
        _pts4[3] = _localOrigin + new Vector2(-diamondSize * scaleX, 0f);

        _pts4Inner[0] = _localOrigin + new Vector2(0f, -diamondSize * 0.72f);
        _pts4Inner[1] = _localOrigin + new Vector2(diamondSize * 0.72f * scaleX, 0f);
        _pts4Inner[2] = _localOrigin + new Vector2(0f, diamondSize * 0.72f);
        _pts4Inner[3] = _localOrigin + new Vector2(-diamondSize * 0.72f * scaleX, 0f);

        DrawColoredPolygon(_pts4, WithAlpha(WoodblockCharcoal, 0.52f * alpha));
        DrawColoredPolygon(_pts4Inner, WithAlpha(faceInk, 0.86f * alpha));

        _pts5[0] = _pts4[0];
        _pts5[1] = _pts4[1];
        _pts5[2] = _pts4[2];
        _pts5[3] = _pts4[3];
        _pts5[4] = _pts4[0];
        DrawPolyline(_pts5, WithAlpha(showNewFace ? ParchmentRim : hi, 0.88f * alpha), 2.4f, antialiased: true);

        // Snap-flash cross right at flip completion (u around 0.46)
        float snapDist = MathF.Abs(u - 0.46f);
        if (snapDist < 0.16f)
        {
            float flash = 1f - snapDist / 0.16f;
            float flareR = 16f + 22f * flash;
            DrawLine(_localOrigin + new Vector2(-flareR, 0f), _localOrigin + new Vector2(flareR, 0f), WithAlpha(ParchmentRim, 0.88f * flash), 2.8f, antialiased: true);
            DrawLine(_localOrigin + new Vector2(0f, -flareR * 0.8f), _localOrigin + new Vector2(0f, flareR * 0.8f), WithAlpha(hi, 0.88f * flash), 2.4f, antialiased: true);
        }
    }

    private void DrawGlyphTrigger(float u, Color ink, Color hi)
    {
        float alpha = (1f - Mathf.SmoothStep(0.45f, 1.0f, u)) * Mathf.SmoothStep(0f, 0.08f, u);
        if (alpha <= 0.01f)
            return;

        // Crisp pulsing ink halo
        float haloR = Mathf.Lerp(20f, 62f, 1f - MathF.Pow(1f - u, 1.8f));
        float haloW = Mathf.Lerp(5.5f, 1.6f, u);
        DrawArc(_localOrigin, haloR, 0f, Mathf.Tau, 30, WithAlpha(ink, 0.86f * alpha), haloW, antialiased: true);
        DrawArc(_localOrigin, haloR * 0.72f, 0f, Mathf.Tau, 24, WithAlpha(hi, 0.65f * alpha), 2.2f, antialiased: true);

        // Small center woodblock badge silhouette
        float badgeScale = Mathf.Lerp(1.18f, 0.88f, u);
        if (_isBlade)
            DrawBladeEmblem(_localOrigin, 18f * badgeScale, 0f, ink, hi, alpha * 0.90f);
        else
            DrawShieldEmblem(_localOrigin, 18f * badgeScale, 0f, ink, hi, alpha * 0.90f);

        // 5 deterministic upward drifting ink flecks
        for (int i = 0; i < 5; i++)
        {
            float spreadX = (i - 2) * 18f + (i % 2 == 0 ? 4f : -4f);
            float rise = Mathf.Lerp(6f, 66f + (i % 3) * 14f, 1f - MathF.Pow(1f - u, 1.6f));
            float sway = MathF.Sin(u * 9f + i * 1.4f) * 5f;
            Vector2 pos = _localOrigin + new Vector2(spreadX + sway, -rise);
            float sz = (5.2f - (i % 2) * 1.2f) * (1f - 0.5f * u);
            DrawDiamond(pos, sz, WithAlpha(i % 2 == 0 ? ink : hi, 0.92f * alpha));
        }
    }

    private void DrawBladeEmblem(Vector2 center, float size, float rot, Color ink, Color hi, float alpha)
    {
        // Stylized woodblock carved blade stroke (sharp diagonal katana/nib slash + cross guard)
        Vector2 tip = center + Rotate(new Vector2(size * 0.92f, -size * 0.92f), rot);
        Vector2 butt = center + Rotate(new Vector2(-size * 0.82f, size * 0.82f), rot);
        Vector2 leftWing = center + Rotate(new Vector2(-size * 0.45f, -size * 0.16f), rot);
        Vector2 rightWing = center + Rotate(new Vector2(size * 0.24f, size * 0.52f), rot);

        _pts4[0] = tip;
        _pts4[1] = rightWing;
        _pts4[2] = butt;
        _pts4[3] = leftWing;
        DrawColoredPolygon(_pts4, WithAlpha(ink, 0.92f * alpha));
        DrawLine(butt, tip, WithAlpha(ParchmentRim, 0.80f * alpha), 2.6f, antialiased: true);
        DrawLine(leftWing, rightWing, WithAlpha(hi, 0.85f * alpha), 3.0f, antialiased: true);
    }

    private void DrawShieldEmblem(Vector2 center, float size, float rot, Color ink, Color hi, float alpha)
    {
        // Stylized woodblock heater-shield glyph with inner parchment rib
        _pts6[0] = center + Rotate(new Vector2(0f, -size * 0.92f), rot);
        _pts6[1] = center + Rotate(new Vector2(size * 0.80f, -size * 0.46f), rot);
        _pts6[2] = center + Rotate(new Vector2(size * 0.64f, size * 0.36f), rot);
        _pts6[3] = center + Rotate(new Vector2(0f, size * 0.96f), rot);
        _pts6[4] = center + Rotate(new Vector2(-size * 0.64f, size * 0.36f), rot);
        _pts6[5] = center + Rotate(new Vector2(-size * 0.80f, -size * 0.46f), rot);
        DrawColoredPolygon(_pts6, WithAlpha(ink, 0.88f * alpha));
        for (int i = 0; i < 6; i++)
            _pts7[i] = _pts6[i];
        _pts7[6] = _pts6[0];
        DrawPolyline(_pts7, WithAlpha(hi, 0.92f * alpha), 2.8f, antialiased: true);
        DrawLine(
            center + Rotate(new Vector2(0f, -size * 0.56f), rot),
            center + Rotate(new Vector2(0f, size * 0.62f), rot),
            WithAlpha(ParchmentRim, 0.78f * alpha),
            2.6f,
            antialiased: true);
    }

    private void DrawRotatedBeveledRect(Vector2 center, Vector2 size, float rot, Color color, bool filled, float lineWidth = 2f)
    {
        float hx = size.X * 0.5f;
        float hy = size.Y * 0.5f;
        float cut = MathF.Min(hx, hy) * 0.20f;
        _pts8[0] = center + Rotate(new Vector2(-hx + cut, -hy), rot);
        _pts8[1] = center + Rotate(new Vector2(hx - cut, -hy), rot);
        _pts8[2] = center + Rotate(new Vector2(hx, -hy + cut), rot);
        _pts8[3] = center + Rotate(new Vector2(hx, hy - cut), rot);
        _pts8[4] = center + Rotate(new Vector2(hx - cut, hy), rot);
        _pts8[5] = center + Rotate(new Vector2(-hx + cut, hy), rot);
        _pts8[6] = center + Rotate(new Vector2(-hx, hy - cut), rot);
        _pts8[7] = center + Rotate(new Vector2(-hx, -hy + cut), rot);

        if (filled)
        {
            DrawColoredPolygon(_pts8, color);
        }
        else
        {
            for (int i = 0; i < 8; i++)
                _pts9[i] = _pts8[i];
            _pts9[8] = _pts8[0];
            DrawPolyline(_pts9, color, lineWidth, antialiased: true);
        }
    }

    private void DrawTeardrop(Vector2 center, Vector2 dir, float radius, Color color)
    {
        Vector2 n = new(-dir.Y, dir.X);
        _pts4[0] = center + dir * (radius * 1.45f);
        _pts4[1] = center + n * (radius * 0.68f);
        _pts4[2] = center - dir * (radius * 0.85f);
        _pts4[3] = center - n * (radius * 0.68f);
        DrawColoredPolygon(_pts4, color);
    }

    private void DrawDiamond(Vector2 center, float size, Color color)
    {
        _pts4[0] = center + new Vector2(0f, -size * 1.25f);
        _pts4[1] = center + new Vector2(size * 0.78f, 0f);
        _pts4[2] = center + new Vector2(0f, size * 1.25f);
        _pts4[3] = center + new Vector2(-size * 0.78f, 0f);
        DrawColoredPolygon(_pts4, color);
    }

    private static Vector2 Rotate(Vector2 v, float angle)
    {
        float cs = MathF.Cos(angle);
        float sn = MathF.Sin(angle);
        return new Vector2(v.X * cs - v.Y * sn, v.X * sn + v.Y * cs);
    }

    private static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));
}
