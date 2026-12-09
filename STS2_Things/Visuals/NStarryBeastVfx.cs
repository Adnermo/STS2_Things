using System;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using STS2_Things.Config;
using STS2_Things.Monsters;

namespace STS2_Things.Visuals;

/// <summary>
/// Comprehensive Starry Night combat VFX &amp; universal multi-form combat juice for 想象之兽
/// (Beast of Imagination). Strictly visual, deterministic (zero gameplay RNG), dual-version safe
/// (<c>v114.0</c> &amp; <c>v111.1</c>), and supports deterministic progress stepping for 20fps previews!
/// </summary>
public static class NStarryBeastVfx
{
    internal static readonly Color DeepIndigo = new(0.08f, 0.14f, 0.38f, 1.0f);
    internal static readonly Color CobaltBlue = new(0.18f, 0.40f, 0.86f, 1.0f);
    internal static readonly Color CeruleanGlow = new(0.36f, 0.68f, 0.98f, 1.0f);
    internal static readonly Color CadmiumGold = new(0.99f, 0.80f, 0.26f, 1.0f);
    internal static readonly Color StarIvory = new(1.00f, 0.97f, 0.86f, 1.0f);
    internal static readonly Color ImpastoCrimson = new(0.92f, 0.28f, 0.22f, 1.0f);
    internal static readonly Color ParchmentCream = new(0.95f, 0.88f, 0.72f, 1.0f);
    internal static readonly Color CollageCrimson = new(0.76f, 0.20f, 0.18f, 1.0f);
    internal static readonly Color CubistTerracotta = new(0.86f, 0.34f, 0.18f, 1.0f);
    internal static readonly Color CubistTeal = new(0.16f, 0.56f, 0.54f, 1.0f);
    internal static readonly Color CharcoalInk = new(0.09f, 0.10f, 0.13f, 1.0f);

    public static NStarryBrushSlashVfx? PlayBrushSweepSlashVfx(NCreature? bossNode, NCreature? targetNode)
    {
        PulseStarryAura(bossNode, 0.95f);
        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
        Control? container = ResolveContainer();
        if (container == null)
            return null;

        Vector2 pos = ToContainerLocal(container, ResolveTargetCenter(bossNode, targetNode));
        var vfx = NStarryBrushSlashVfx.Create(pos, beat: 0, isTailWave: false);
        container.AddChild(vfx);
        return vfx;
    }

    public static NStarryBrushSlashVfx? PlayStarTailSlamVfx(NCreature? bossNode, NCreature? targetNode, int beat = 0)
    {
        PulseStarryAura(bossNode, beat == 0 ? 0.95f : 1.25f);
        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
        Control? container = ResolveContainer();
        if (container == null)
            return null;

        Vector2 pos = ToContainerLocal(container, ResolveTargetCenter(bossNode, targetNode));
        var vfx = NStarryBrushSlashVfx.Create(pos, beat: beat, isTailWave: true);
        container.AddChild(vfx);
        return vfx;
    }

    public static NStarryRewriteVortexVfx? PlayRewriteSurgeVfx(NCreature? bossNode)
    {
        PulseStarryAura(bossNode, 1.35f);
        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
        Control? container = ResolveContainer();
        if (container == null)
            return null;

        Vector2 pos = ToContainerLocal(container, ResolveBossBoneOrOffset(bossNode, "spine_head", new Vector2(-120f, -290f)));
        var vfx = NStarryRewriteVortexVfx.Create(pos, isShieldMode: false);
        container.AddChild(vfx);
        return vfx;
    }

    public static NStarryRewriteVortexVfx? PlayManicDraftShieldVfx(NCreature? bossNode)
    {
        PulseStarryAura(bossNode, 1.40f);
        Control? container = ResolveContainer();
        if (container == null)
            return null;

        Vector2 pos = ToContainerLocal(container, ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(0f, -310f)));
        var vfx = NStarryRewriteVortexVfx.Create(pos, isShieldMode: true);
        container.AddChild(vfx);
        return vfx;
    }

    public static NStarryDelugeChargeVfx? PlayStarryDelugeChargeVfx(NCreature? bossNode)
    {
        PulseStarryAura(bossNode, 1.20f);
        Control? container = ResolveContainer();
        if (container == null)
            return null;

        Vector2 pos = ToContainerLocal(container, ResolveBossBoneOrOffset(bossNode, "jaw_bone", new Vector2(-150f, -310f)));
        var vfx = NStarryDelugeChargeVfx.Create(pos);
        container.AddChild(vfx);
        return vfx;
    }

    public static NStarryDelugeTorrentVfx? PlayStarryDelugeTorrentVfx(NCreature? bossNode, NCreature? targetNode)
    {
        PulseStarryAura(bossNode, 1.55f);
        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
        Control? container = ResolveContainer();
        if (container == null)
            return null;

        Vector2 fromLocal = ToContainerLocal(container, ResolveBossBoneOrOffset(bossNode, "jaw_bone", new Vector2(-145f, -310f)));
        Vector2 toLocal = ToContainerLocal(container, ResolveTargetCenter(bossNode, targetNode));
        var vfx = NStarryDelugeTorrentVfx.Create(fromLocal, toLocal);
        container.AddChild(vfx);
        return vfx;
    }

    public static NStarryBrushSlashVfx? PlayImpastoTideBeatVfx(NCreature? bossNode, NCreature? targetNode, int beat)
    {
        PulseStarryAura(bossNode, 0.85f + 0.25f * beat);
        NGame.Instance?.ScreenShake(beat >= 2 ? ShakeStrength.Medium : ShakeStrength.Weak, ShakeDuration.Short);
        Control? container = ResolveContainer();
        if (container == null)
            return null;

        Vector2 pos = ToContainerLocal(container, ResolveTargetCenter(bossNode, targetNode));
        var vfx = NStarryBrushSlashVfx.Create(pos, beat: beat, isTailWave: false, isImpastoBeat: true);
        container.AddChild(vfx);
        return vfx;
    }

    public static NStarryHurtSplashVfx? PlayHurtPaintSplashVfx(NCreature? bossNode)
    {
        PulseStarryAura(bossNode, 0.90f, isHurt: true);
        Control? container = ResolveContainer();
        if (container == null)
            return null;

        Vector2 pos = ToContainerLocal(container, ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(0f, -300f)));
        var vfx = NStarryHurtSplashVfx.Create(pos);
        container.AddChild(vfx);
        return vfx;
    }

    /// <summary>
    /// Fires a style-matched chest-core ignition shockwave right as the inside-out form morph starts!
    /// </summary>
    public static NImaginationMorphBurstVfx? PlayMorphIgniteBurstVfx(NCreature? bossNode, ImaginationCorridorStyleSpec targetStyle)
    {
        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
        Control? container = ResolveContainer();
        if (container == null)
            return null;

        Vector2 pos = ToContainerLocal(container, ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(0f, -320f)));
        int styleMode = ImaginationCorridorStyleSpec.IsRealismMotionMode(targetStyle.MotionMode)
            ? 7
            : (ImaginationCorridorStyleSpec.IsAsciiMotionMode(targetStyle.MotionMode)
                ? 6
                : (ImaginationCorridorStyleSpec.IsMaximalistMotionMode(targetStyle.MotionMode)
                    ? 5
                    : (ImaginationCorridorStyleSpec.IsAeroMotionMode(targetStyle.MotionMode)
                        ? 4
                        : (ImaginationCorridorStyleSpec.IsInkWashMotionMode(targetStyle.MotionMode)
                            ? 3
                            : (ImaginationCorridorStyleSpec.IsPicassoMotionMode(targetStyle.MotionMode)
                                ? 2
                                : (ImaginationCorridorStyleSpec.IsCollageMotionMode(targetStyle.MotionMode) ? 1 : 0))))));
        var vfx = NImaginationMorphBurstVfx.Create(pos, styleMode);
        container.AddChild(vfx);
        return vfx;
    }

    /// <summary>
    /// Fires style-matched mouth-origin whale-song harmonic sonic wave rings (or a two-phase
    /// vacuum-inhale -&gt; full-corridor harmonic resonance cannon when <paramref name="isFinaleCannon"/> is true)
    /// cleanly from 想象之兽's roaring open jaws to <paramref name="targetNode"/> across all forms!
    /// <c>styleMode</c>: 0 = Starry Night, 1 = Collage, 2 = Picasso Cubism, 3 = InkWash, 4 = Frutiger Aero.
    /// </summary>
    public static NImaginationSonicWaveVfx? PlaySonicWaveVfx(
        NCreature? bossNode,
        NCreature? targetNode,
        int styleMode,
        int beat = 0,
        bool isFinaleCannon = false)
    {
        Control? container = ResolveContainer();
        if (container == null)
            return null;

        Vector2 fromLocal = ToContainerLocal(container, ResolveMouthOriginGlobal(bossNode));
        Vector2 toLocal = ToContainerLocal(container, ResolveTargetCenter(bossNode, targetNode));
        var vfx = NImaginationSonicWaveVfx.Create(fromLocal, toLocal, styleMode, beat, isFinaleCannon);
        vfx.BindSourceBoss(bossNode);
        container.AddChild(vfx);
        return vfx;
    }

    private static void PulseStarryAura(NCreature? bossNode, float intensity, bool isHurt = false)
    {
        if (bossNode == null || !GodotObject.IsInstanceValid(bossNode))
            return;

        bossNode.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName)
            ?.TriggerPulse(intensity, isHurt);
    }

    internal static Control? ResolveContainer()
    {
        Control? container = NCombatRoom.Instance?.CombatVfxContainer;
        return container != null && GodotObject.IsInstanceValid(container) && container.IsInsideTree()
            ? container
            : null;
    }

    internal static Vector2 ToContainerLocal(Control container, Vector2 globalPos) =>
        container.GetGlobalTransform().AffineInverse() * globalPos;

    internal static Vector2 ResolveBossBoneOrOffset(NCreature? bossNode, string boneName, Vector2 fallbackOffset)
    {
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode) && bossNode.IsInsideTree())
        {
            if (bossNode.Visuals?.SpineBody is { } spine &&
                GodotObject.IsInstanceValid(spine.BoundObject) &&
                (spine.BoundObject is not Node spineNode || spineNode.IsInsideTree()))
            {
                Transform2D? xf = spine.GetGlobalBoneTransform(boneName);
                if (xf.HasValue && float.IsFinite(xf.Value.Origin.X) && float.IsFinite(xf.Value.Origin.Y))
                {
                    return xf.Value.Origin;
                }
            }

            return bossNode.GlobalPosition + fallbackOffset;
        }

        Control? container = ResolveContainer();
        return container != null ? container.GetGlobalRect().GetCenter() : Vector2.Zero;
    }

    /// <summary>
    /// Resolves the roaring whale's open swirling throat-vortex center in global space using live
    /// <c>spine_head</c> &amp; <c>jaw_bone</c> transforms weighted down into the wide-open jaw cavity
    /// (<c>Lerp(head.Y, jaw.Y, 0.72f) + 18f</c>), falling back to the verified throat-vortex offset
    /// <c>(-168, -264)</c> relative to <paramref name="bossNode"/>.
    /// </summary>
    public static Vector2 ResolveMouthOriginGlobal(NCreature? bossNode)
    {
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode))
        {
            if (bossNode.Visuals?.SpineBody is { } spine && GodotObject.IsInstanceValid(spine.BoundObject))
            {
                Transform2D? headXf = spine.GetGlobalBoneTransform("spine_head");
                Transform2D? jawXf = spine.GetGlobalBoneTransform("jaw_bone");
                if (headXf.HasValue && jawXf.HasValue &&
                    float.IsFinite(headXf.Value.Origin.X) && float.IsFinite(headXf.Value.Origin.Y) &&
                    float.IsFinite(jawXf.Value.Origin.X) && float.IsFinite(jawXf.Value.Origin.Y))
                {
                    Vector2 headOrigin = headXf.Value.Origin;
                    Vector2 jawOrigin = jawXf.Value.Origin;
                    // Swirling alchemy/starry vortex sits slightly forward of spine_head and deep inside the unhinged jaw
                    float forwardInset = Mathf.Clamp((jawOrigin.X - headOrigin.X) * 0.28f, -40f, 40f);
                    return new Vector2(
                        headOrigin.X - forwardInset,
                        Mathf.Lerp(headOrigin.Y, jawOrigin.Y, 0.72f) + 18f);
                }

                if (headXf.HasValue && float.IsFinite(headXf.Value.Origin.X) && float.IsFinite(headXf.Value.Origin.Y))
                {
                    return headXf.Value.Origin + new Vector2(-20f, 64f);
                }
            }

            return bossNode.GlobalPosition + new Vector2(-168f, -264f);
        }

        Control? container = ResolveContainer();
        return container != null ? container.GetGlobalRect().GetCenter() : Vector2.Zero;
    }

    /// <summary>
    /// Live-tracks 想象之兽's open throat-vortex center in <paramref name="vfxNode"/>'s parent local space
    /// so continuous vacuum singularities, muzzle coronas, and pipe-organ beams stay welded inside the
    /// whale's swirling jaws throughout elevation and recoil! Safely falls back to <paramref name="fallbackLocal"/>
    /// when no matching live boss is present or when coordinates belong to a synthetic test.
    /// </summary>
    internal static Vector2 ResolveLiveMouthLocal(Node2D vfxNode, NCreature? explicitBoss, Vector2 fallbackLocal)
    {
        NCreature? boss = (explicitBoss != null && GodotObject.IsInstanceValid(explicitBoss) && explicitBoss.IsInsideTree())
            ? explicitBoss
            : ResolveLiveImaginationBeastNode();
        if (boss == null)
            return fallbackLocal;

        Vector2 liveGlobal = ResolveMouthOriginGlobal(boss);
        Vector2 liveLocal = vfxNode.GetParent() is CanvasItem parentCi && GodotObject.IsInstanceValid(parentCi)
            ? parentCi.GetGlobalTransform().AffineInverse() * liveGlobal
            : liveGlobal;

        if (!float.IsFinite(liveLocal.X) || !float.IsFinite(liveLocal.Y))
            return fallbackLocal;

        return liveLocal.DistanceSquaredTo(fallbackLocal) <= 320f * 320f
            ? liveLocal
            : fallbackLocal;
    }

    internal static NCreature? ResolveLiveImaginationBeastNode()
    {
        if (NCombatRoom.Instance is not { } room)
            return null;

        foreach (NCreature node in room.CreatureNodes)
        {
            if (GodotObject.IsInstanceValid(node) &&
                node.IsInsideTree() &&
                node.Entity?.Monster is ThingsImaginationBeast)
            {
                return node;
            }
        }

        return null;
    }

    internal static Vector2 ResolveTargetCenter(NCreature? bossNode, NCreature? targetNode)
    {
        if (targetNode != null && GodotObject.IsInstanceValid(targetNode))
            return targetNode.GlobalPosition + new Vector2(0f, -125f);
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode))
            return bossNode.GlobalPosition + new Vector2(-360f, -155f);

        Control? container = ResolveContainer();
        return container != null ? container.GetGlobalRect().GetCenter() : Vector2.Zero;
    }

    private static readonly Vector2[] StarQuadBuf = new Vector2[4];

    internal static void DrawFourPointStar(CanvasItem item, Vector2 center, float radius, float rotation, Color color)
    {
        if (radius < 1f || color.A <= 0.004f)
            return;

        float cosR = MathF.Cos(rotation);
        float sinR = MathF.Sin(rotation);
        Vector2 xAxis = new(cosR, sinR);
        Vector2 yAxis = new(-sinR, cosR);
        float w = radius * 0.28f;
        // Two strictly convex crossing diamond spikes (zero concave triangulation risk, zero heap alloc!)
        StarQuadBuf[0] = center + xAxis * radius;
        StarQuadBuf[1] = center + yAxis * w;
        StarQuadBuf[2] = center - xAxis * radius;
        StarQuadBuf[3] = center - yAxis * w;
        item.DrawColoredPolygon(StarQuadBuf, color);

        StarQuadBuf[0] = center + yAxis * radius;
        StarQuadBuf[1] = center - xAxis * w;
        StarQuadBuf[2] = center - yAxis * radius;
        StarQuadBuf[3] = center + xAxis * w;
        item.DrawColoredPolygon(StarQuadBuf, color);
    }

    internal static bool ShouldStepLowPerfRedraw(float dt, ref float accum, ref bool lastLowPerf)
    {
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        if (!lowPerf)
        {
            accum = 0f;
            lastLowPerf = false;
            return true;
        }

        const float interval = 1f / 30f;
        accum += dt;
        if (lastLowPerf && accum < interval)
            return false;

        accum = accum >= interval ? MathF.Min(accum - interval, interval) : 0f;
        lastLowPerf = true;
        return true;
    }
}

/// <summary>
/// Sweeping curved Van Gogh impasto brushstroke slash &amp; celestial tail-whip crescent VFX.
/// Handles <c>BRUSH_SWEEP_MOVE</c>, <c>STAR_TAIL_SLAM_MOVE</c> (2 beats), and <c>IMPASTO_TIDE_MOVE</c> (3 beats).
/// </summary>
public partial class NStarryBrushSlashVfx : Node2D
{
    private const float DurationSec = 0.64f;

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 4096);
    private int _beat;
    private bool _isTailWave;
    private bool _isImpastoBeat;
    private float _elapsed;
    private float _lowPerfAccum;
    private bool _lastLowPerf;
    private float? _deterministicProgress;

    public static NStarryBrushSlashVfx Create(Vector2 localPos, int beat = 0, bool isTailWave = false, bool isImpastoBeat = false)
    {
        return new NStarryBrushSlashVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 5,
            _beat = beat,
            _isTailWave = isTailWave,
            _isImpastoBeat = isImpastoBeat,
        };
    }

    public override void _Ready()
    {
        SetProcess(!_deterministicProgress.HasValue);
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        _lowPerfAccum = 0f;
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

        if (IsVisibleInTree() && NStarryBeastVfx.ShouldStepLowPerfRedraw(dt, ref _lowPerfAccum, ref _lastLowPerf))
            QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _deterministicProgress ?? Mathf.Clamp(_elapsed / DurationSec, 0f, 1f);
        float fadeOut = 1.0f - Mathf.SmoothStep(0.56f, 1.0f, p);
        if (fadeOut <= 0.005f)
            return;

        // Distinct colors & sweep trajectories per move / beat
        Color primary;
        Color accent;
        float sweepAngle;
        float arcRadius;
        float sweepSign;

        if (_isTailWave)
        {
            primary = _beat == 0 ? NStarryBeastVfx.CobaltBlue : NStarryBeastVfx.CadmiumGold;
            accent = _beat == 0 ? NStarryBeastVfx.CadmiumGold : NStarryBeastVfx.StarIvory;
            sweepAngle = _beat == 0 ? -0.34f : 0.36f;
            arcRadius = _beat == 0 ? 178f : 212f;
            sweepSign = _beat == 0 ? 1f : -1f;
        }
        else if (_isImpastoBeat)
        {
            primary = _beat switch
            {
                0 => NStarryBeastVfx.CobaltBlue,
                1 => NStarryBeastVfx.CadmiumGold,
                _ => NStarryBeastVfx.ImpastoCrimson,
            };
            accent = _beat switch
            {
                0 => NStarryBeastVfx.CeruleanGlow,
                1 => NStarryBeastVfx.StarIvory,
                _ => NStarryBeastVfx.CadmiumGold,
            };
            sweepAngle = _beat switch
            {
                0 => -0.44f,
                1 => 0.48f,
                _ => -0.10f,
            };
            arcRadius = _beat == 2 ? 205f : 166f;
            sweepSign = _beat == 1 ? -1f : 1f;
        }
        else
        {
            primary = NStarryBeastVfx.CobaltBlue;
            accent = NStarryBeastVfx.CadmiumGold;
            sweepAngle = -0.38f;
            arcRadius = 188f;
            sweepSign = 1f;
        }

        // Fast leading-edge brushstroke sweep -> lingering pigment trail
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();
        float headT = Mathf.Clamp(p / 0.34f, 0f, 1f);
        float headEase = 1.0f - MathF.Pow(1.0f - headT, 3.0f);
        float tailT = Mathf.Clamp((p - 0.16f) / 0.72f, 0f, 1f);
        float tailEase = tailT * tailT;

        float startAng = sweepAngle - sweepSign * 1.25f;
        float endAng = sweepAngle + sweepSign * 1.25f;
        float curStart = Mathf.Lerp(startAng, endAng, tailEase);
        float curEnd = Mathf.Lerp(startAng, endAng, headEase);

        if (MathF.Abs(curEnd - curStart) > 0.03f)
        {
            Vector2 arcCenter = new(sweepSign * 44f, _isTailWave ? 26f : 14f);
            AddImpastoRibbonArcBatched(canvasRid, arcCenter, arcRadius, curStart, curEnd, 36f * fadeOut, NStarryBeastVfx.DeepIndigo, 0.52f * fadeOut);
            AddImpastoRibbonArcBatched(canvasRid, arcCenter, arcRadius, curStart, curEnd, 24f * fadeOut, primary, 0.90f * fadeOut);
            AddImpastoRibbonArcBatched(canvasRid, arcCenter, arcRadius + 10f * sweepSign, curStart, curEnd, 11f * fadeOut, accent, 0.95f * fadeOut);
            AddImpastoRibbonArcBatched(canvasRid, arcCenter, arcRadius - 12f * sweepSign, curStart, curEnd, 6.5f * fadeOut, NStarryBeastVfx.StarIvory, 0.85f * fadeOut);

            if (_isTailWave || (_isImpastoBeat && _beat == 2))
            {
                // Twin heavy outer crescent rim
                AddImpastoRibbonArcBatched(canvasRid, arcCenter, arcRadius * 1.18f, curStart, curEnd, 12f * fadeOut, accent, 0.72f * fadeOut);
            }
        }

        // Expanding painted impact ring right at the target core
        float ringR = Mathf.Lerp(18f, _isTailWave ? 158f : 126f, 1.0f - MathF.Pow(1.0f - p, 2.2f));
        float ringAlpha = (1.0f - p) * 0.76f;
        _triBatch.AddFeatheredEllipticalArc(canvasRid, Vector2.Zero, ringR, 1.0f, 0f, MathF.Tau, 28, new Color(accent.R, accent.G, accent.B, ringAlpha), (1.0f - p) * 7.5f + 1.5f);
        _triBatch.AddFeatheredEllipticalArc(canvasRid, Vector2.Zero, ringR * 0.76f, 1.0f, 0f, MathF.Tau, 24, new Color(NStarryBeastVfx.StarIvory.R, NStarryBeastVfx.StarIvory.G, NStarryBeastVfx.StarIvory.B, ringAlpha * 0.85f), (1.0f - p) * 4.0f + 1.0f);

        // Tangential impasto paint droplets & twinkling chalk star sparks
        int dropCount = (_isTailWave || (_isImpastoBeat && _beat == 2)) ? 14 : 10;
        for (int i = 0; i < dropCount; i++)
        {
            float fi = i;
            float dirAng = sweepAngle + (fi / dropCount - 0.5f) * 2.5f + MathF.Sin(fi * 2.7f) * 0.35f;
            float speed = 95f + (i % 4) * 46f;
            float dist = speed * (1.0f - MathF.Pow(1.0f - p, 2.1f));
            Vector2 dPos = new(MathF.Cos(dirAng) * dist, MathF.Sin(dirAng) * dist + p * p * 38f);
            float rad = (4.5f + (i % 3) * 2.6f) * fadeOut;

            if (i % 3 == 0)
            {
                _triBatch.AddFourPointStar(canvasRid, dPos, rad * 2.1f, p * 4.5f + fi, new Color(NStarryBeastVfx.StarIvory.R, NStarryBeastVfx.StarIvory.G, NStarryBeastVfx.StarIvory.B, fadeOut));
            }
            else
            {
                Color c = (i % 2 == 0) ? accent : primary;
                _triBatch.AddDisc(canvasRid, dPos, rad, new Color(c.R, c.G, c.B, 0.92f * fadeOut), 12);
            }
        }

        _triBatch.Flush(canvasRid);
    }

    private readonly Vector2[] _impastoOuterBuf = new Vector2[19];
    private readonly Vector2[] _impastoInnerBuf = new Vector2[19];

    private void AddImpastoRibbonArcBatched(Rid canvasRid, Vector2 center, float radius, float a0, float a1, float maxWidth, Color color, float alpha)
    {
        if (maxWidth < 0.8f || alpha <= 0.005f)
            return;

        const int steps = 18;
        Vector2[] outerPts = _impastoOuterBuf;
        Vector2[] innerPts = _impastoInnerBuf;
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            float ang = Mathf.Lerp(a0, a1, u);
            float taper = MathF.Sin(u * MathF.PI);
            float halfW = maxWidth * 0.5f * (0.20f + 0.80f * MathF.Pow(taper, 0.72f));
            float wobble = MathF.Sin(u * 12f + _beat * 1.7f) * 3.5f;
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            float rMid = MathF.Max(halfW + 4f, radius + wobble);
            outerPts[i] = center + dir * (rMid + halfW);
            innerPts[i] = center + dir * (rMid - halfW);
        }

        Color fill = new(color.R, color.G, color.B, alpha);
        _triBatch.AddQuadStrip(canvasRid, outerPts, innerPts, steps, fill);
    }
}

/// <summary>
/// Swirling Van Gogh cosmic brushstroke shockwave (<c>REWRITE_SURGE_MOVE</c>) and protective
/// paint-vortex shield dome (<c>MANIC_DRAFT_MOVE</c>) centered on 想象之兽.
/// </summary>
public partial class NStarryRewriteVortexVfx : Node2D
{
    private const float DurationSec = 0.92f;

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 4096);
    private bool _isShieldMode;
    private float _elapsed;
    private float _lowPerfAccum;
    private bool _lastLowPerf;
    private float? _deterministicProgress;
    private readonly Vector2[] _shieldDashBuf = new Vector2[10];
    private readonly Vector2[] _spiralArmBuf = new Vector2[14];

    public static NStarryRewriteVortexVfx Create(Vector2 localPos, bool isShieldMode)
    {
        return new NStarryRewriteVortexVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 4,
            _isShieldMode = isShieldMode,
        };
    }

    public override void _Ready()
    {
        SetProcess(!_deterministicProgress.HasValue);
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        _lowPerfAccum = 0f;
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

        if (IsVisibleInTree() && NStarryBeastVfx.ShouldStepLowPerfRedraw(dt, ref _lowPerfAccum, ref _lastLowPerf))
            QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _deterministicProgress ?? Mathf.Clamp(_elapsed / DurationSec, 0f, 1f);
        float fadeIn = Mathf.SmoothStep(0.0f, 0.14f, p);
        float fadeOut = 1.0f - Mathf.SmoothStep(0.62f, 1.0f, p);
        float a = fadeIn * fadeOut;
        if (a <= 0.005f)
            return;

        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        if (_isShieldMode)
        {
            // Swirling elliptical Van Gogh protective paint-vortex dome wrapping tightly around the Boss
            float expand = 0.52f + 0.58f * (1.0f - MathF.Pow(1.0f - p, 2.4f));
            float rx = 250f * expand;
            float ry = 162f * expand;

            for (int ring = 0; ring < 3; ring++)
            {
                float rScale = 1.0f - ring * 0.16f;
                float spin = p * (ring % 2 == 0 ? 4.8f : -5.6f) + ring * 1.4f;
                Color col = ring switch
                {
                    0 => NStarryBeastVfx.CobaltBlue,
                    1 => NStarryBeastVfx.CadmiumGold,
                    _ => NStarryBeastVfx.ImpastoCrimson,
                };
                int dashes = 8 - ring;
                for (int d = 0; d < dashes; d++)
                {
                    float a0 = spin + d * (MathF.Tau / dashes);
                    Vector2[] pts = _shieldDashBuf;
                    for (int s = 0; s < 10; s++)
                    {
                        float ang = a0 + (s / 9f) * 0.56f;
                        pts[s] = new Vector2(MathF.Cos(ang) * rx * rScale, MathF.Sin(ang) * ry * rScale);
                    }

                    _triBatch.AddFeatheredPolyline(canvasRid, pts, 10, (8.0f - ring * 1.6f) * a, new Color(col.R, col.G, col.B, 0.85f * a));
                }
            }

            // Orbiting golden guard stars
            for (int i = 0; i < 10; i++)
            {
                float ang = p * 4.4f + i * (MathF.Tau / 10f);
                Vector2 sPos = new(MathF.Cos(ang) * rx * 1.04f, MathF.Sin(ang) * ry * 1.04f);
                _triBatch.AddFourPointStar(canvasRid, sPos, (10f + (i % 3) * 3f) * a, p * 5f + i, new Color(NStarryBeastVfx.StarIvory.R, NStarryBeastVfx.StarIvory.G, NStarryBeastVfx.StarIvory.B, a));
            }
        }
        else
        {
            // Expanding dual-ring swirling cosmic roar shockwave radiating from the whale's throat
            float ease = 1.0f - MathF.Pow(1.0f - p, 2.5f);
            float rOuter = Mathf.Lerp(26f, 290f, ease);
            float rInner = Mathf.Lerp(14f, 205f, ease);

            _triBatch.AddFeatheredEllipticalArc(canvasRid, Vector2.Zero, rOuter, 1.0f, 0f, MathF.Tau, 36, new Color(NStarryBeastVfx.CobaltBlue.R, NStarryBeastVfx.CobaltBlue.G, NStarryBeastVfx.CobaltBlue.B, 0.72f * a), 14f * fadeOut + 2f);
            _triBatch.AddFeatheredEllipticalArc(canvasRid, Vector2.Zero, rOuter * 0.94f, 1.0f, 0f, MathF.Tau, 36, new Color(NStarryBeastVfx.CadmiumGold.R, NStarryBeastVfx.CadmiumGold.G, NStarryBeastVfx.CadmiumGold.B, 0.90f * a), 7.5f * fadeOut + 1.5f);
            _triBatch.AddFeatheredEllipticalArc(canvasRid, Vector2.Zero, rInner, 1.0f, 0f, MathF.Tau, 30, new Color(NStarryBeastVfx.StarIvory.R, NStarryBeastVfx.StarIvory.G, NStarryBeastVfx.StarIvory.B, 0.82f * a), 4.5f * fadeOut + 1f);

            // 3 spiral impasto brushstroke streamers erupting outward
            for (int arm = 0; arm < 3; arm++)
            {
                float baseAng = arm * (MathF.Tau / 3f) + p * 3.4f;
                Vector2[] pts = _spiralArmBuf;
                for (int s = 0; s < 14; s++)
                {
                    float u = s / 13f;
                    float rad = Mathf.Lerp(22f, rOuter * 1.12f, u);
                    float ang = baseAng + u * 1.65f;
                    pts[s] = new Vector2(MathF.Cos(ang) * rad, MathF.Sin(ang) * rad);
                }

                Color col = arm == 1 ? NStarryBeastVfx.CadmiumGold : NStarryBeastVfx.CeruleanGlow;
                _triBatch.AddFeatheredPolyline(canvasRid, pts, 14, 8.5f * fadeOut, new Color(col.R, col.G, col.B, 0.85f * a));
            }

            // 12 ascending & outward-spiraling twinkling chalk stars
            for (int i = 0; i < 12; i++)
            {
                float fi = i;
                float ang = fi * (MathF.Tau / 12f) + p * 2.1f;
                float dist = Mathf.Lerp(24f, 240f + (i % 3) * 44f, ease);
                Vector2 sPos = new(MathF.Cos(ang) * dist, MathF.Sin(ang) * dist - p * 48f);
                float sr = (8.5f + (i % 3) * 3.2f) * a;
                _triBatch.AddDisc(canvasRid, sPos, sr * 1.6f, new Color(NStarryBeastVfx.CadmiumGold.R, NStarryBeastVfx.CadmiumGold.G, NStarryBeastVfx.CadmiumGold.B, 0.22f * a));
                _triBatch.AddFourPointStar(canvasRid, sPos, sr, p * 4.5f + fi, new Color(NStarryBeastVfx.StarIvory.R, NStarryBeastVfx.StarIvory.G, NStarryBeastVfx.StarIvory.B, a));
            }
        }

        _triBatch.Flush(canvasRid);
    }
}

/// <summary>
/// Stage 1 of <c>STARRY_DELUGE_MOVE</c> (cast @ 0.42s): inward-spiraling cosmic stardust vortex
/// gathering right at the whale's roaring jaws before the plunging deluge crashes down!
/// </summary>
public partial class NStarryDelugeChargeVfx : Node2D
{
    private const float DurationSec = 0.46f;

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(512, 2048);
    private float _elapsed;
    private float _lowPerfAccum;
    private bool _lastLowPerf;
    private float? _deterministicProgress;

    public static NStarryDelugeChargeVfx Create(Vector2 localPos)
    {
        return new NStarryDelugeChargeVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 5,
        };
    }

    public override void _Ready()
    {
        SetProcess(!_deterministicProgress.HasValue);
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        _lowPerfAccum = 0f;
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

        if (IsVisibleInTree() && NStarryBeastVfx.ShouldStepLowPerfRedraw(dt, ref _lowPerfAccum, ref _lastLowPerf))
            QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _deterministicProgress ?? Mathf.Clamp(_elapsed / DurationSec, 0f, 1f);
        float a = Mathf.SmoothStep(0.0f, 0.18f, p) * (1.0f - Mathf.SmoothStep(0.84f, 1.0f, p));
        if (a <= 0.005f)
            return;

        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        // Blazing star-core growing inside the whale's jaws
        float coreR = Mathf.Lerp(10f, 52f, p * p);
        _triBatch.AddDisc(canvasRid, Vector2.Zero, coreR * 1.85f, new Color(NStarryBeastVfx.CobaltBlue.R, NStarryBeastVfx.CobaltBlue.G, NStarryBeastVfx.CobaltBlue.B, 0.28f * a));
        _triBatch.AddDisc(canvasRid, Vector2.Zero, coreR * 1.15f, new Color(NStarryBeastVfx.CadmiumGold.R, NStarryBeastVfx.CadmiumGold.G, NStarryBeastVfx.CadmiumGold.B, 0.56f * a));
        _triBatch.AddFourPointStar(canvasRid, Vector2.Zero, coreR * 1.35f, p * 6.5f, new Color(NStarryBeastVfx.StarIvory.R, NStarryBeastVfx.StarIvory.G, NStarryBeastVfx.StarIvory.B, 0.95f * a));

        // 14 inward-sucking painterly stardust streaks spiraling into the maw
        for (int i = 0; i < 14; i++)
        {
            float fi = i;
            float rem = 1.0f - p;
            float baseAng = fi * (MathF.Tau / 14f) + p * 4.2f;
            float rHead = Mathf.Lerp(16f, 225f + (i % 3) * 35f, rem * rem);
            float rTail = Mathf.Min(290f, rHead + 54f * rem + 14f);
            Vector2 p0 = new(MathF.Cos(baseAng) * rHead, MathF.Sin(baseAng) * rHead);
            Vector2 p1 = new(MathF.Cos(baseAng - 0.28f) * rTail, MathF.Sin(baseAng - 0.28f) * rTail);
            Color col = (i % 2 == 0) ? NStarryBeastVfx.CadmiumGold : NStarryBeastVfx.CeruleanGlow;
            _triBatch.AddFeatheredSegment(canvasRid, p0, p1, 4.5f * a + 1f, new Color(col.R, col.G, col.B, 0.82f * a));
            _triBatch.AddDisc(canvasRid, p0, 3.8f * a, new Color(NStarryBeastVfx.StarIvory.R, NStarryBeastVfx.StarIvory.G, NStarryBeastVfx.StarIvory.B, a), 10);
        }

        _triBatch.Flush(canvasRid);
    }
}

/// <summary>
/// Stage 2 of <c>STARRY_DELUGE_MOVE</c> (hit @ 0.78s): colossal sweeping Van Gogh Cosmic Starlight
/// Deluge Torrent crashing across the arena from the whale's jaws onto the player!
/// </summary>
public partial class NStarryDelugeTorrentVfx : Node2D
{
    private const float DurationSec = 0.86f;

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 4096);
    private Vector2 _from;
    private Vector2 _to;
    private float _elapsed;
    private float _lowPerfAccum;
    private bool _lastLowPerf;
    private float? _deterministicProgress;

    public static NStarryDelugeTorrentVfx Create(Vector2 fromLocal, Vector2 toLocal)
    {
        return new NStarryDelugeTorrentVfx
        {
            Position = Vector2.Zero,
            ZAsRelative = true,
            ZIndex = 6,
            _from = fromLocal,
            _to = toLocal,
        };
    }

    public override void _Ready()
    {
        SetProcess(!_deterministicProgress.HasValue);
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        _lowPerfAccum = 0f;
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

        if (IsVisibleInTree() && NStarryBeastVfx.ShouldStepLowPerfRedraw(dt, ref _lowPerfAccum, ref _lastLowPerf))
            QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _deterministicProgress ?? Mathf.Clamp(_elapsed / DurationSec, 0f, 1f);
        float fadeOut = 1.0f - Mathf.SmoothStep(0.60f, 1.0f, p);
        if (fadeOut <= 0.005f)
            return;

        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        // Sweeping high arched torrent trajectory from Boss jaws -> Player center
        Vector2 mid = (_from + _to) * 0.5f + new Vector2(0f, -135f);
        float headU = Mathf.Clamp(p / 0.24f, 0f, 1f);
        float headEase = 1.0f - MathF.Pow(1.0f - headU, 2.8f);
        float tailU = Mathf.Clamp((p - 0.26f) / 0.68f, 0f, 1f);
        float tailEase = tailU * tailU;

        if (headEase - tailEase > 0.02f)
        {
            AddTorrentRibbonBatched(canvasRid, _from, mid, _to, tailEase, headEase, 68f * fadeOut, 0f, NStarryBeastVfx.DeepIndigo, 0.55f * fadeOut, p);
            AddTorrentRibbonBatched(canvasRid, _from, mid, _to, tailEase, headEase, 44f * fadeOut, 0f, NStarryBeastVfx.CobaltBlue, 0.90f * fadeOut, p);
            AddTorrentRibbonBatched(canvasRid, _from, mid, _to, tailEase, headEase, 26f * fadeOut, -14f, NStarryBeastVfx.CeruleanGlow, 0.88f * fadeOut, p + 0.3f);
            AddTorrentRibbonBatched(canvasRid, _from, mid, _to, tailEase, headEase, 20f * fadeOut, 14f, NStarryBeastVfx.CadmiumGold, 0.94f * fadeOut, p + 0.6f);
            AddTorrentRibbonBatched(canvasRid, _from, mid, _to, tailEase, headEase, 9.5f * fadeOut, 0f, NStarryBeastVfx.StarIvory, 0.96f * fadeOut, p + 0.9f);
        }

        // Giant celestial impact detonation at the player once the torrent arrives (p >= 0.18)
        if (p >= 0.18f)
        {
            float ip = Mathf.Clamp((p - 0.18f) / 0.82f, 0f, 1f);
            float iEase = 1.0f - MathF.Pow(1.0f - ip, 2.6f);
            float iFade = 1.0f - Mathf.SmoothStep(0.50f, 1.0f, ip);

            float outerR = Mathf.Lerp(26f, 245f, iEase);
            _triBatch.AddDisc(canvasRid, _to, outerR * 0.58f, new Color(NStarryBeastVfx.CadmiumGold.R, NStarryBeastVfx.CadmiumGold.G, NStarryBeastVfx.CadmiumGold.B, 0.24f * iFade));
            _triBatch.AddFeatheredEllipticalArc(canvasRid, _to, outerR, 1.0f, 0f, MathF.Tau, 36, new Color(NStarryBeastVfx.CobaltBlue.R, NStarryBeastVfx.CobaltBlue.G, NStarryBeastVfx.CobaltBlue.B, 0.80f * iFade), 14f * iFade + 2f);
            _triBatch.AddFeatheredEllipticalArc(canvasRid, _to, outerR * 0.82f, 1.0f, 0f, MathF.Tau, 32, new Color(NStarryBeastVfx.CadmiumGold.R, NStarryBeastVfx.CadmiumGold.G, NStarryBeastVfx.CadmiumGold.B, 0.92f * iFade), 8f * iFade + 1.5f);
            _triBatch.AddFourPointStar(canvasRid, _to, Mathf.Lerp(120f, 24f, iEase), ip * 3.2f, new Color(NStarryBeastVfx.StarIvory.R, NStarryBeastVfx.StarIvory.G, NStarryBeastVfx.StarIvory.B, 0.92f * iFade));

            // 18 bursting stars & luminous oil-paint splash drops
            for (int i = 0; i < 18; i++)
            {
                float fi = i;
                float ang = fi * (MathF.Tau / 18f) + MathF.Sin(fi * 1.9f) * 0.25f;
                float dist = (105f + (i % 4) * 56f) * iEase;
                Vector2 dPos = _to + new Vector2(MathF.Cos(ang) * dist, MathF.Sin(ang) * dist + ip * ip * 65f);
                if (i % 3 == 0)
                {
                    _triBatch.AddFourPointStar(canvasRid, dPos, (10f + (i % 3) * 3.5f) * iFade, ip * 6f + fi, new Color(NStarryBeastVfx.StarIvory.R, NStarryBeastVfx.StarIvory.G, NStarryBeastVfx.StarIvory.B, iFade));
                }
                else
                {
                    Color col = (i % 2 == 0) ? NStarryBeastVfx.CadmiumGold : NStarryBeastVfx.CeruleanGlow;
                    _triBatch.AddDisc(canvasRid, dPos, (5.5f + (i % 3) * 2.5f) * iFade, new Color(col.R, col.G, col.B, 0.92f * iFade), 12);
                }
            }
        }

        _triBatch.Flush(canvasRid);
    }

    private void AddTorrentRibbonBatched(
        Rid canvasRid,
        Vector2 p0,
        Vector2 p1,
        Vector2 p2,
        float u0,
        float u1,
        float maxWidth,
        float normalBias,
        Color color,
        float alpha,
        float phase)
    {
        if (maxWidth < 0.8f || alpha <= 0.004f)
            return;

        const int steps = 22;
        Vector2[] topPts = _torrentTopBuf;
        Vector2[] botPts = _torrentBotBuf;
        for (int i = 0; i <= steps; i++)
        {
            float s = i / (float)steps;
            float u = Mathf.Lerp(u0, u1, s);
            float omt = 1.0f - u;
            Vector2 pos = omt * omt * p0 + 2.0f * omt * u * p1 + u * u * p2;
            Vector2 tan = (2.0f * omt * (p1 - p0) + 2.0f * u * (p2 - p1)).Normalized();
            Vector2 norm = new(-tan.Y, tan.X);

            float wave = MathF.Sin(u * 16f - phase * 14f) * 14f;
            float env = MathF.Sin(s * MathF.PI);
            float halfW = maxWidth * 0.5f * (0.18f + 0.82f * MathF.Pow(env, 0.65f));
            Vector2 center = pos + norm * (normalBias + wave);

            topPts[i] = center + norm * halfW;
            botPts[i] = center - norm * halfW;
        }

        Color fill = new(color.R, color.G, color.B, alpha);
        _triBatch.AddQuadStrip(canvasRid, topPts, botPts, steps, fill);
    }

    private readonly Vector2[] _torrentTopBuf = new Vector2[23];
    private readonly Vector2[] _torrentBotBuf = new Vector2[23];
}

/// <summary>
/// Instant painterly impasto droplet &amp; chalk spark splatter when 想象之兽 takes damage in Starry Night Form.
/// </summary>
public partial class NStarryHurtSplashVfx : Node2D
{
    private const float DurationSec = 0.54f;

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(512, 2048);
    private float _elapsed;
    private float _lowPerfAccum;
    private bool _lastLowPerf;
    private float? _deterministicProgress;

    public static NStarryHurtSplashVfx Create(Vector2 localPos)
    {
        return new NStarryHurtSplashVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 5,
        };
    }

    public override void _Ready()
    {
        SetProcess(!_deterministicProgress.HasValue);
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        _lowPerfAccum = 0f;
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

        if (IsVisibleInTree() && NStarryBeastVfx.ShouldStepLowPerfRedraw(dt, ref _lowPerfAccum, ref _lastLowPerf))
            QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _deterministicProgress ?? Mathf.Clamp(_elapsed / DurationSec, 0f, 1f);
        float fade = 1.0f - Mathf.SmoothStep(0.45f, 1.0f, p);
        if (fade <= 0.005f)
            return;

        float ease = 1.0f - MathF.Pow(1.0f - p, 2.4f);
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        _triBatch.AddFeatheredEllipticalArc(
            canvasRid, Vector2.Zero, Mathf.Lerp(14f, 118f, ease), 1.0f, 0f, MathF.Tau, 24,
            new Color(NStarryBeastVfx.StarIvory.R, NStarryBeastVfx.StarIvory.G, NStarryBeastVfx.StarIvory.B, 0.72f * fade),
            6.0f * fade);

        for (int i = 0; i < 12; i++)
        {
            float fi = i;
            float ang = fi * (MathF.Tau / 12f) + 0.22f * MathF.Sin(fi * 3.1f);
            float speed = 90f + (i % 4) * 44f;
            Vector2 pos = new(MathF.Cos(ang) * speed * ease, MathF.Sin(ang) * speed * ease + p * p * 64f);
            Color col = (i % 3) switch
            {
                0 => NStarryBeastVfx.CobaltBlue,
                1 => NStarryBeastVfx.CadmiumGold,
                _ => NStarryBeastVfx.ImpastoCrimson,
            };
            float rad = (5.0f + (i % 3) * 2.4f) * fade;
            _triBatch.AddDisc(canvasRid, pos, rad, new Color(col.R, col.G, col.B, 0.92f * fade), 12);
            if (i % 4 == 0)
            {
                _triBatch.AddFourPointStar(
                    canvasRid, pos, rad * 1.9f, p * 5f + fi,
                    new Color(NStarryBeastVfx.StarIvory.R, NStarryBeastVfx.StarIvory.G, NStarryBeastVfx.StarIvory.B, fade));
            }
        }

        _triBatch.Flush(canvasRid);
    }
}

/// <summary>
/// Style-matched chest-core ignition shockwave burst fired at the exact moment
/// <see cref="NImaginationBeastFormMorph"/> initiates an inside-out style transformation!
/// <c>styleMode</c>: 0 = Starry Night, 1 = Collage, 2 = Picasso Cubism, 3 = InkWash (Song-Yuan),
/// 4 = Frutiger Aero, 5 = Maximalist (Gothic Stained-Glass × Illuminated Manuscript),
/// 6 = Ascii (Multi-Color ANSI BBS Retro Terminal), 7 = Realism (35mm Documentary Stormy Atlantic).
/// </summary>
public partial class NImaginationMorphBurstVfx : Node2D
{
    private const float DurationSec = 0.74f;
    private static readonly char[] AsciiOuterRingGlyphs = ['@', '#', '▓', '▒', '░', '=', '+', '*', '~', '0', '1'];
    private static readonly char[] AsciiInnerRingGlyphs = ['╬', '═', '0', '1', 'A', 'F', '+', '*', '@', '#'];
    private static readonly char[] AsciiEjectGlyphs = ['@', '#', '%', '*', '0', '1', 'A', 'F', '╬', '═'];
    private static readonly string[] AsciiBurstHexTokens = ["01", "0xFF", ">>", "10", "[OK]"];

    private static readonly Color[] CubistBurstCols =
    [
        NStarryBeastVfx.CubistTerracotta,
        NStarryBeastVfx.CadmiumGold,
        NStarryBeastVfx.CobaltBlue,
        NStarryBeastVfx.CubistTeal,
    ];

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(2048, 8192);
    private readonly Vector2[] _realismHexOuter = new Vector2[7];
    private readonly Vector2[] _realismHexInner = new Vector2[7];
    private readonly Vector2[] _realismCornerBuf = new Vector2[3];
    private readonly Vector2[] _asciiOctBuf = new Vector2[9];
    private readonly Vector2[] _roseOuterBuf = new Vector2[33];
    private readonly Vector2[] _roseInnerBuf = new Vector2[33];
    private readonly Vector2[] _styleArcBuf = new Vector2[29];
    private readonly Vector2[] _cubistOuterBuf = new Vector2[12];
    private readonly Vector2[] _cubistInnerBuf = new Vector2[12];
    private readonly Vector2[] _shardRimBuf = new Vector2[5];

    private int _styleMode;
    private float _elapsed;
    private int _lastStopMotionTick = int.MinValue;
    private float _lowPerfAccum;
    private bool _lastLowPerf;
    private float? _deterministicProgress;

    public static NImaginationMorphBurstVfx Create(Vector2 localPos, int styleMode)
    {
        return new NImaginationMorphBurstVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 5,
            _styleMode = styleMode,
        };
    }

    public override void _Ready()
    {
        SetProcess(!_deterministicProgress.HasValue);
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        _lastStopMotionTick = int.MinValue;
        _lowPerfAccum = 0f;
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

        if (!IsVisibleInTree())
            return;

        if (_styleMode == 6)
        {
            bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
            int tick = (int)MathF.Floor(_elapsed * (lowPerf ? 15f : 24f));
            if (tick != _lastStopMotionTick || lowPerf != _lastLowPerf)
            {
                _lastStopMotionTick = tick;
                _lastLowPerf = lowPerf;
                QueueRedraw();
            }
            return;
        }

        if (_styleMode is 1 or 2)
        {
            float stopMotionFps = _styleMode == 1 ? 9f : 11f;
            int tick = (int)MathF.Floor(_elapsed * stopMotionFps);
            if (tick != _lastStopMotionTick)
            {
                _lastStopMotionTick = tick;
                QueueRedraw();
            }
            return;
        }

        if (NStarryBeastVfx.ShouldStepLowPerfRedraw(dt, ref _lowPerfAccum, ref _lastLowPerf))
            QueueRedraw();
    }

    public override void _Draw()
    {
        float rawP = _deterministicProgress ?? Mathf.Clamp(_elapsed / DurationSec, 0f, 1f);
        // Stop-motion cadence for Collage (9 FPS), Picasso (11 FPS), stepped hybrid for Ascii (14 FPS), smooth 60 FPS for painterly
        float p = _styleMode switch
        {
            1 => MathF.Floor(rawP * DurationSec * 9f) / (DurationSec * 9f),
            2 => MathF.Floor(rawP * DurationSec * 11f) / (DurationSec * 11f),
            6 => Godot.Mathf.Lerp(rawP, MathF.Floor(rawP * DurationSec * 14f) / (DurationSec * 14f), 0.45f),
            _ => rawP,
        };
        float fade = 1.0f - Godot.Mathf.SmoothStep(0.55f, 1.0f, rawP);
        if (fade <= 0.005f)
            return;

        float ease = 1.0f - MathF.Pow(1.0f - Godot.Mathf.Clamp(p, 0f, 1f), 2.5f);
        float radius = Godot.Mathf.Lerp(20f, 295f, ease);

        if (_styleMode == 7)
        {
            // Realism (smooth 60 FPS): crisp 6-blade SLR camera shutter aperture iris + cold North Atlantic sea-spray burst!
            float outerR = radius;
            float innerR = outerR * 0.84f;
            float irisRot = p * 0.56f;
            Rid canvasRid = GetCanvasItem();
            _triBatch.Clear();

            // 1. Brief clean optical shutter focus-flash veil at ignition (0.00..0.38)
            float flashEnv = (1.0f - Godot.Mathf.SmoothStep(0.08f, 0.44f, rawP)) * fade;
            if (flashEnv > 0.01f)
            {
                _triBatch.AddDisc(canvasRid, Vector2.Zero, outerR * 0.86f, NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaMistSilver, 0.14f * flashEnv), 36);
                _triBatch.AddDisc(canvasRid, Vector2.Zero, outerR * 0.46f, NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.OpticalFlashWhite, 0.24f * flashEnv), 28);
            }

            // 2. Expanding 6-blade hexagonal optical aperture iris contour + inner focus ring + blade seam ticks
            for (int s = 0; s <= 6; s++)
            {
                float ang = irisRot + (s % 6) * (MathF.Tau / 6f);
                float cosA = MathF.Cos(ang);
                float sinA = MathF.Sin(ang);
                _realismHexOuter[s] = new Vector2(cosA * outerR, sinA * outerR);
                _realismHexInner[s] = new Vector2(cosA * innerR, sinA * innerR);
            }

            _triBatch.AddFeatheredPolyline(canvasRid, _realismHexOuter, 7, 6.0f * fade + 1.4f, NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.ShutterSlate, 0.58f * fade), closed: true);
            _triBatch.AddFeatheredPolyline(canvasRid, _realismHexOuter, 7, 3.0f * fade + 0.8f, NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaMistSilver, 0.78f * fade), closed: true);
            _triBatch.AddFeatheredPolyline(canvasRid, _realismHexOuter, 7, 1.45f, NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.OpticalFlashWhite, 0.92f * fade), closed: true);
            _triBatch.AddFeatheredPolyline(canvasRid, _realismHexInner, 7, 1.6f * fade + 0.6f, NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.StormTeal, 0.48f * fade), closed: true);

            for (int b = 0; b < 6; b++)
            {
                float ang = irisRot + b * (MathF.Tau / 6f);
                Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                Vector2 tan = new(-dir.Y, dir.X);
                Vector2 vPt = _realismHexOuter[b];
                _triBatch.AddFeatheredSegment(
                    canvasRid,
                    vPt - tan * 16f * fade,
                    vPt + tan * 22f * fade + dir * 6f,
                    1.5f,
                    NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.OpticalFlashWhite, 0.72f * fade));
            }

            // 3. Expanding 35mm documentary viewfinder corner crop marks framing the focus pull
            float bw = outerR * 0.78f;
            float bh = outerR * 0.54f;
            float arm = 24f * (0.65f + 0.35f * fade);
            Color cCol = NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.OpticalFlashWhite, 0.62f * fade);
            _realismCornerBuf[0] = new Vector2(-bw, -bh + arm);
            _realismCornerBuf[1] = new Vector2(-bw, -bh);
            _realismCornerBuf[2] = new Vector2(-bw + arm, -bh);
            _triBatch.AddFeatheredPolyline(canvasRid, _realismCornerBuf, 3, 1.8f, cCol);

            _realismCornerBuf[0] = new Vector2(bw - arm, -bh);
            _realismCornerBuf[1] = new Vector2(bw, -bh);
            _realismCornerBuf[2] = new Vector2(bw, -bh + arm);
            _triBatch.AddFeatheredPolyline(canvasRid, _realismCornerBuf, 3, 1.8f, cCol);

            _realismCornerBuf[0] = new Vector2(-bw, bh - arm);
            _realismCornerBuf[1] = new Vector2(-bw, bh);
            _realismCornerBuf[2] = new Vector2(-bw + arm, bh);
            _triBatch.AddFeatheredPolyline(canvasRid, _realismCornerBuf, 3, 1.8f, cCol);

            _realismCornerBuf[0] = new Vector2(bw - arm, bh);
            _realismCornerBuf[1] = new Vector2(bw, bh);
            _realismCornerBuf[2] = new Vector2(bw, bh - arm);
            _triBatch.AddFeatheredPolyline(canvasRid, _realismCornerBuf, 3, 1.8f, cCol);

            // 4. 24 ballistic cold Atlantic sea-spray droplets & fine saltwater streaks bursting outward!
            const int sprayCount = 24;
            for (int i = 0; i < sprayCount; i++)
            {
                float h1 = NRealismTheatreStage.HashUnit(i * 19 + 11);
                float h2 = NRealismTheatreStage.HashUnit(i * 37 + 5);
                float ang = i * (MathF.Tau / sprayCount) + (h1 - 0.5f) * 0.24f;
                Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                float dist = outerR * (0.86f + h2 * 0.28f);
                Vector2 sp = dir * dist + new Vector2(0f, rawP * rawP * 42f);
                float dropAlpha = (0.58f + 0.34f * h2) * fade;
                Color dCol = (i % 3 == 0)
                    ? NRealismBeastTheatreProps.SeaFoamWhite
                    : ((i % 3 == 1) ? NRealismBeastTheatreProps.SeaMistSilver : NRealismBeastTheatreProps.StormTeal);
                _triBatch.AddFeatheredSegment(canvasRid, sp - dir * ((14f + h2 * 18f) * fade), sp, 1.4f + h2 * 1.1f, NRealismBeastTheatreProps.WithAlpha(dCol, dropAlpha * 0.78f));
                _triBatch.AddDisc(canvasRid, sp, (2.0f + h2 * 2.2f) * fade, NRealismBeastTheatreProps.WithAlpha(NRealismBeastTheatreProps.SeaFoamWhite, dropAlpha), 10);
            }

            _triBatch.Flush(canvasRid);
        }
        else if (_styleMode == 6)
        {
            // Ascii (14 FPS stepped ANSI BBS octagonal compile shockwave + radiant 01 hex sparks):
            bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
            Font? font = NAsciiTheatreStage.GetMonoFont();
            float outerR = radius;
            float innerR = radius * 0.72f;
            float spinPhase = p * 0.96f;

            // 0. Smooth radial emerald-cyan-gold phosphor ignition flash (ZERO hard step discs!)
            NAsciiBeastTheatreProps.DrawSmoothRadialGlow(
                this, Vector2.Zero, outerR * 0.96f,
                NAsciiBeastTheatreProps.AnsiCobalt.Lerp(NAsciiBeastTheatreProps.AnsiEmerald, 0.42f),
                NAsciiBeastTheatreProps.AnsiCyan,
                NAsciiBeastTheatreProps.AnsiWhite,
                0.38f * (1.0f - p * 0.42f) * fade);

            // 1. Expanding octagonal CP437 compile shockwave frame + 8 luminous ◈ corner nodes
            float octRot = spinPhase * 0.42f;
            NAsciiBeastTheatreProps.DrawConvexOctagonalRing(
                this, Vector2.Zero, outerR * 1.03f, outerR * 0.95f,
                octRot, 8, NAsciiBeastTheatreProps.WithAlpha(NAsciiBeastTheatreProps.AnsiCyan, 0.16f * fade));
            Vector2[] octPts = _asciiOctBuf;
            for (int s = 0; s <= 8; s++)
            {
                float ang = octRot + (s % 8) * (MathF.Tau / 8f);
                octPts[s] = new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * (outerR * 1.04f);
                if (s < 8)
                {
                    Color nodeCol = (s % 2 == 0) ? NAsciiBeastTheatreProps.AnsiGold : NAsciiBeastTheatreProps.AnsiEmerald;
                    NAsciiBeastTheatreProps.DrawRotatedGlyph(
                        this, font, '◈', octPts[s], ang, 17,
                        nodeCol, NAsciiBeastTheatreProps.AnsiWhite, 0.94f * fade, 1.0f, 0.12f);
                }
            }
            NMaximalistBeastTheatreProps.DrawLuminousPolyline(
                this, octPts,
                NAsciiBeastTheatreProps.AnsiEmerald,
                NAsciiBeastTheatreProps.AnsiCyan,
                NAsciiBeastTheatreProps.AnsiWhite,
                1.65f, 0.72f * fade);

            // 2. Outer expanding ring of 36 tangent-rotated glowing CP437/hex glyphs (@ # ▓ ▒ ░ = + * ~ 0 1)
            int outerSlots = lowPerf ? 24 : 36;
            for (int i = 0; i < outerSlots; i++)
            {
                float ang = i * (MathF.Tau / outerSlots) + spinPhase * 0.56f;
                Vector2 pos = new(MathF.Cos(ang) * outerR, MathF.Sin(ang) * outerR);
                float tangentRot = ang + MathF.PI * 0.5f;
                char ch = AsciiOuterRingGlyphs[i % AsciiOuterRingGlyphs.Length];
                Color glowCol = (i % 3) switch
                {
                    0 => NAsciiBeastTheatreProps.AnsiCyan,
                    1 => NAsciiBeastTheatreProps.AnsiEmerald,
                    _ => NAsciiBeastTheatreProps.AnsiGold,
                };
                bool heavy = ch is '@' or '#' or '▓' or '▒';
                Color coreCol = heavy
                    ? NAsciiBeastTheatreProps.AnsiWhite
                    : glowCol.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.55f);
                int fs = heavy ? 20 : 17;
                NAsciiBeastTheatreProps.DrawRotatedGlyph(
                    this, font, ch, pos, tangentRot, fs,
                    glowCol, coreCol, 0.96f * fade, 1.0f, heavy ? 0.14f : 0.08f);
            }

            // 3. Inner counter-rotating circular ring of 24 tangent-rotated glowing characters (╬ ═ 0 1 A F + * @ #)
            int innerSlots = lowPerf ? 16 : 24;
            for (int i = 0; i < innerSlots; i++)
            {
                float ang = i * (MathF.Tau / innerSlots) - spinPhase * 0.82f;
                Vector2 pos = new(MathF.Cos(ang) * innerR, MathF.Sin(ang) * innerR);
                float tangentRot = ang + MathF.PI * 0.5f;
                char ch = AsciiInnerRingGlyphs[i % AsciiInnerRingGlyphs.Length];
                Color glowCol = (i % 2 == 0) ? NAsciiBeastTheatreProps.AnsiEmerald : NAsciiBeastTheatreProps.AnsiGold;
                Color coreCol = glowCol.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.58f);
                NAsciiBeastTheatreProps.DrawRotatedGlyph(
                    this, font, ch, pos, tangentRot, ch == '╬' ? 18 : 15,
                    glowCol, coreCol, 0.92f * fade, 1.0f, 0.10f);
            }

            // 4. 4 expanding typographic corner brackets (╔═, ═╗, ╚═, ═╝) locking the compile ignition burst
            float br = outerR * 0.88f;
            NAsciiBeastTheatreProps.DrawRotatedTextRow(this, font, "╔═", new Vector2(-br, -br * 0.78f), 0f, 22, 13.5f, NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiWhite, 0.92f * fade, 1.0f, 0.10f);
            NAsciiBeastTheatreProps.DrawRotatedTextRow(this, font, "═╗", new Vector2(br, -br * 0.78f), 0f, 22, 13.5f, NAsciiBeastTheatreProps.AnsiEmerald, NAsciiBeastTheatreProps.AnsiWhite, 0.92f * fade, 1.0f, 0.10f);
            NAsciiBeastTheatreProps.DrawRotatedTextRow(this, font, "╚═", new Vector2(-br, br * 0.78f), 0f, 22, 13.5f, NAsciiBeastTheatreProps.AnsiGold, NAsciiBeastTheatreProps.AnsiWhite, 0.92f * fade, 1.0f, 0.10f);
            NAsciiBeastTheatreProps.DrawRotatedTextRow(this, font, "═╝", new Vector2(br, br * 0.78f), 0f, 22, 13.5f, NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiWhite, 0.92f * fade, 1.0f, 0.10f);

            // 5. 32 radially ejected radiant 01 / hex sparks & emerald-cyan-gold phosphor streaks!
            string[] burstHexTokens = AsciiBurstHexTokens;
            int ejectCount = lowPerf ? 20 : 32;
            for (int i = 0; i < ejectCount; i++)
            {
                float fi = i;
                float ang = fi * (MathF.Tau / ejectCount) + spinPhase * 0.65f + MathF.Sin(fi * 2.3f) * 0.08f;
                Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                float dist = outerR * (0.90f + (i % 4) * 0.145f);
                Vector2 sp = dir * dist;
                Color sc = (i % 3) switch
                {
                    0 => NAsciiBeastTheatreProps.AnsiEmerald,
                    1 => NAsciiBeastTheatreProps.AnsiCyan,
                    _ => NAsciiBeastTheatreProps.AnsiGold,
                };
                if ((i % 5) == 0)
                {
                    NMaximalistBeastTheatreProps.DrawLuminousLine(
                        this, sp - dir * (28f * fade), sp,
                        sc, NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiWhite,
                        1.45f, 0.65f * fade);
                    string tok = burstHexTokens[(i / 5) % burstHexTokens.Length];
                    NAsciiBeastTheatreProps.DrawGlowingGlyph(
                        this, font, tok, sp + dir * 10f, 13,
                        sc, sc.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.52f), 0.94f * fade);
                }
                else
                {
                    NMaximalistBeastTheatreProps.DrawLuminousLine(
                        this, sp - dir * (20f * fade), sp,
                        sc, sc, NAsciiBeastTheatreProps.AnsiWhite,
                        1.15f, 0.48f * fade);
                    char ch = AsciiEjectGlyphs[i % AsciiEjectGlyphs.Length];
                    int fs = 15 + (i % 3) * 2;
                    NAsciiBeastTheatreProps.DrawRotatedGlyph(
                        this, font, ch, sp, ang * 0.35f, fs,
                        sc, sc.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.48f), 0.96f * fade, 1.0f, 0.10f);
                }
            }
        }
        else if (_styleMode == 5)
        {
            // Maximalist (smooth 60 FPS): sleek hairline burnished-gold astrolabe compass & ethereal
            // translucent stained-glass rose-window shockwave (zero chunky neon bands!)
            float outerR = radius;
            float spinPhase = p * 1.05f;
            const int petals = 32;
            Vector2[] outerRosePts = _roseOuterBuf;
            Vector2[] innerRosePts = _roseInnerBuf;
            float scallopAmp = 9.5f * (1.0f - 0.25f * p);

            for (int i = 0; i <= petals; i++)
            {
                float ang = i * (MathF.Tau / petals);
                float sa = ang + spinPhase;
                float scallop = (MathF.Cos(8.0f * sa) + 0.35f * MathF.Cos(16.0f * sa)) * scallopAmp;
                float rOut = MathF.Max(10.0f, outerR + scallop);
                float rIn = Mathf.Clamp(outerR * 0.84f + scallop * 0.55f, 2.0f, rOut - 5.5f);
                Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                outerRosePts[i] = dir * rOut;
                innerRosePts[i] = dir * rIn;
            }

            Rid canvasRid = GetCanvasItem();
            _triBatch.Clear();

            // 1. Ethereal translucent stained-glass prism veil (strictly convex quads, alpha 0.16!)
            for (int i = 0; i < petals; i++)
            {
                Color jc = NMaximalistBeastTheatreProps.PickJewelColor(i / 2);
                _triBatch.AddQuad(
                    canvasRid,
                    outerRosePts[i],
                    outerRosePts[i + 1],
                    innerRosePts[i + 1],
                    innerRosePts[i],
                    NMaximalistBeastTheatreProps.WithAlpha(jc, 0.16f * fade));
            }
            _triBatch.Flush(canvasRid);

            // 2. Multi-pass luminous antique-gold rose-window contours + 16 softly glowing astrolabe ticks
            NMaximalistBeastTheatreProps.DrawLuminousPolyline(
                this, outerRosePts,
                NMaximalistBeastTheatreProps.RubyCrimson.Lerp(NMaximalistBeastTheatreProps.AmethystGlass, 0.45f),
                NMaximalistBeastTheatreProps.MoltenAmber,
                NMaximalistBeastTheatreProps.GildedIvory,
                2.0f * fade + 0.5f, 0.90f * fade);
            NMaximalistBeastTheatreProps.DrawAntiqueGoldPolyline(this, innerRosePts, 1.3f * fade + 0.35f, 0.84f * fade);
            NMaximalistBeastTheatreProps.DrawAntiqueGoldArc(this, Vector2.Zero, outerR * 1.06f, 0f, MathF.Tau, 64, 1.4f, 0.82f * fade);

            for (int tk = 0; tk < 16; tk++)
            {
                float ang = tk * (MathF.Tau / 16f) - spinPhase * 0.85f;
                Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                bool major = (tk % 2) == 0;
                NMaximalistBeastTheatreProps.DrawAntiqueGoldLine(
                    this,
                    dir * (outerR * (major ? 0.96f : 1.01f)),
                    dir * (outerR * (major ? 1.13f : 1.09f)),
                    major ? 1.5f : 1.0f, (major ? 0.92f : 0.64f) * fade);
            }

            // 3. 8 ultra-slender golden cathedral light rays (strictly convex diamond spikes!)
            _triBatch.Clear();
            float flashAlpha = (1.0f - Mathf.SmoothStep(0.16f, 0.82f, p)) * fade;
            if (flashAlpha > 0.01f)
            {
                for (int r = 0; r < 8; r++)
                {
                    float rAng = r * (MathF.Tau / 8f) - spinPhase * 0.55f;
                    Vector2 axis = new(MathF.Cos(rAng), MathF.Sin(rAng));
                    Vector2 perp = new(-axis.Y, axis.X);
                    float rayLen = outerR * (r % 2 == 0 ? 1.14f : 0.88f);
                    float rayW = (r % 2 == 0 ? 5.6f : 3.6f) * flashAlpha + 0.9f;
                    Color rayCol = (r % 2 == 0)
                        ? NMaximalistBeastTheatreProps.BurnishedGold
                        : NMaximalistBeastTheatreProps.GildedIvory;
                    _triBatch.AddQuad(
                        canvasRid,
                        axis * rayLen,
                        perp * rayW,
                        -axis * (rayLen * 0.16f),
                        -perp * rayW,
                        NMaximalistBeastTheatreProps.WithAlpha(rayCol, 0.18f * flashAlpha));
                }
            }

            // 4. 14 delicate faceted stained-glass shards & 4-point gilded-ivory star glints
            const int moteCount = 14;
            for (int i = 0; i < moteCount; i++)
            {
                float fi = i;
                float ang = fi * (MathF.Tau / moteCount) + p * 0.88f;
                Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                float dist = outerR * (0.94f + (i % 3) * 0.08f);
                Vector2 mp = dir * dist;
                if (i % 2 == 0)
                {
                    float starR = (7.2f + (i % 3) * 2.2f) * fade;
                    _triBatch.AddFourPointStar(
                        canvasRid, mp, starR, p * 4.0f + fi,
                        NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.GildedIvory, 0.92f * fade));
                }
                else
                {
                    Color jCol = NMaximalistBeastTheatreProps.PickJewelColor(i);
                    float shardLen = (12.5f + (i % 3) * 3.8f) * fade;
                    float shardHw = (3.2f + (i % 2) * 1.1f) * fade;
                    if (shardLen >= 1.4f && shardHw >= 0.7f && fade > 0.005f)
                    {
                        Vector2 sp = new(-dir.Y, dir.X);
                        Vector2 tip = mp + dir * (shardLen * 0.56f);
                        Vector2 left = mp + dir * (shardLen * 0.06f) + sp * shardHw;
                        Vector2 tail = mp - dir * (shardLen * 0.56f);
                        Vector2 right = mp + dir * (shardLen * 0.06f) - sp * shardHw;
                        _triBatch.AddQuad(canvasRid, tip, left, tail, right, NMaximalistBeastTheatreProps.WithAlpha(jCol, 0.88f * fade));
                        _shardRimBuf[0] = tip;
                        _shardRimBuf[1] = left;
                        _shardRimBuf[2] = tail;
                        _shardRimBuf[3] = right;
                        _shardRimBuf[4] = tip;
                        _triBatch.AddFeatheredPolyline(canvasRid, _shardRimBuf, 5, 1.25f, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.BurnishedGold, 0.84f * fade), closed: true);
                    }
                }
            }

            _triBatch.Flush(canvasRid);
        }
        else if (_styleMode == 4)
        {
            // Frutiger Aero (smooth 60 FPS): iridescent soap-bubble refraction shockwave + sparkling cyan-white 4-point lens glints!
            float outerR = radius;
            float veilIn = MathF.Min(outerR - 6.0f, outerR * 0.78f);
            Rid canvasRid = GetCanvasItem();
            _triBatch.Clear();

            NAeroBeastTheatreProps.AddConvexAnnularRingBatched(
                _triBatch, canvasRid, Vector2.Zero, outerR * 1.05f, veilIn, 0f, MathF.Tau, 32,
                NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroAqua, 0.22f * fade),
                wobbleAmp: 10f * (1.0f - 0.25f * p), wobbleFreq: 6f, wobblePhase: p * 4.0f);

            float midOut = outerR * 0.94f;
            float midIn = MathF.Min(midOut - 5.0f, midOut * 0.85f);
            NAeroBeastTheatreProps.AddConvexAnnularRingBatched(
                _triBatch, canvasRid, Vector2.Zero, midOut, midIn, p * 1.6f, p * 1.6f + MathF.Tau * 0.84f, 28,
                NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroLime, 0.20f * fade),
                wobbleAmp: 6.5f, wobbleFreq: 4f, wobblePhase: -p * 3.2f);

            // 4 iridescent glossy soap-bubble meniscus arcs (crystal white, aqua, spring-lime, pearl-rose)
            const int arcSegs = 28;
            for (int b = 0; b < 4; b++)
            {
                Vector2[] pts = _styleArcBuf;
                float rScale = 0.84f + b * 0.065f;
                float aStart = p * (b % 2 == 0 ? 1.6f : -1.35f) + b * 0.95f;
                float aSpan = MathF.Tau * (0.68f + (b % 2) * 0.14f);
                for (int i = 0; i <= arcSegs; i++)
                {
                    float u = i / (float)arcSegs;
                    float ang = aStart + u * aSpan;
                    float r = outerR * rScale + MathF.Sin(ang * (5f + b) + p * 3.8f) * (4.5f + b * 1.2f);
                    pts[i] = new Vector2(MathF.Cos(ang) * r, MathF.Sin(ang) * r);
                }

                Color arcCol = b switch
                {
                    0 => NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroCrystalWhite, 0.84f * fade),
                    1 => NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroAqua, 0.72f * fade),
                    2 => NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroLime, 0.64f * fade),
                    _ => NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroPearlRose, 0.66f * fade),
                };
                float w = (b == 0 ? 3.8f : 2.4f) * fade + 0.8f;
                _triBatch.AddFeatheredPolyline(canvasRid, pts, arcSegs + 1, w, arcCol);
            }

            // Buoyant translucent mini soap bubbles & sparkling cyan-white 4-point star lens glints!
            const int glintCount = 16;
            for (int i = 0; i < glintCount; i++)
            {
                float fi = i;
                float ang = fi * (MathF.Tau / glintCount) + p * 1.15f;
                Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                float r = outerR * (0.90f + (i % 3) * 0.09f);
                Vector2 sp = dir * r;
                if (i % 2 == 0)
                {
                    float starR = (9.5f + (i % 3) * 3.2f) * fade;
                    Color glowCol = (i % 4 == 0) ? NAeroBeastTheatreProps.AeroAqua : NAeroBeastTheatreProps.AeroLime;
                    _triBatch.AddDisc(canvasRid, sp, starR * 1.35f, NAeroBeastTheatreProps.WithAlpha(glowCol, 0.22f * fade), 14);
                    _triBatch.AddFourPointStar(
                        canvasRid, sp, starR, p * 4.5f + fi,
                        NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroCrystalWhite, 0.96f * fade));
                }
                else
                {
                    float br = (6.5f + (i % 3) * 2.8f) * fade;
                    _triBatch.AddDisc(canvasRid, sp, br, NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroAqua, 0.20f * fade), 14);
                    _triBatch.AddFeatheredEllipticalArc(canvasRid, sp, br, 1.0f, 0f, MathF.Tau, 16, NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroCrystalWhite, 0.78f * fade), 1.6f);
                    _triBatch.AddDisc(canvasRid, sp + new Vector2(-br * 0.30f, -br * 0.30f), br * 0.28f, NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroCrystalWhite, 0.88f * fade), 8);
                }
            }

            _triBatch.Flush(canvasRid);
        }
        else if (_styleMode == 3)
        {
            // Song-Yuan InkWash (smooth 60 FPS): soft translucent wet-ink wash veil + split-bristle feibai hairlines + cinnabar embers!
            float outerR = radius;
            float veilIn = MathF.Min(outerR - 6.0f, outerR * 0.78f);
            Rid canvasRid = GetCanvasItem();
            _triBatch.Clear();

            NInkWashBeastTheatreProps.AddConvexAnnularRingBatched(
                _triBatch, canvasRid, Vector2.Zero, outerR * 1.06f, veilIn, 0f, MathF.Tau, 32,
                NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.WetInkWash, 0.22f * fade),
                wobbleAmp: 12f * (1.0f - 0.25f * p), wobbleFreq: 5f, wobblePhase: p * 3.6f);

            float innerMistOut = outerR * 0.96f;
            float innerMistIn = MathF.Min(innerMistOut - 5.0f, innerMistOut * 0.86f);
            NInkWashBeastTheatreProps.AddConvexAnnularRingBatched(
                _triBatch, canvasRid, Vector2.Zero, innerMistOut, innerMistIn, p * 1.4f, p * 1.4f + MathF.Tau * 0.84f, 28,
                NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.XuanIvory, 0.28f * fade),
                wobbleAmp: 7f, wobbleFreq: 6f, wobblePhase: -p * 3.0f);

            // 5 staggered split-bristle calligraphic feibai strokes (goat-hair ink + rice-paper highlight + slender vermilion!)
            const int arcSegs = 28;
            for (int b = 0; b < 5; b++)
            {
                Vector2[] pts = _styleArcBuf;
                float rScale = 0.86f + b * 0.055f;
                float aStart = p * (b % 2 == 0 ? 1.5f : -1.3f) + b * 0.85f;
                float aSpan = MathF.Tau * (0.62f + (b % 3) * 0.11f);
                for (int i = 0; i <= arcSegs; i++)
                {
                    float u = i / (float)arcSegs;
                    float ang = aStart + u * aSpan;
                    float r = outerR * rScale + MathF.Sin(ang * (4f + b) + p * 3.4f) * (5.5f + b * 1.4f);
                    pts[i] = new Vector2(MathF.Cos(ang) * r, MathF.Sin(ang) * r);
                }
                Color bristleCol = b switch
                {
                    0 or 2 => NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.CharredSumi, 0.62f * fade),
                    1 or 3 => NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.XuanIvory, 0.66f * fade),
                    _ => NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.CinnabarRed, 0.56f * fade),
                };
                float w = (b == 0 ? 4.4f : (b == 4 ? 2.2f : 2.8f)) * fade + 0.8f;
                _triBatch.AddFeatheredPolyline(canvasRid, pts, arcSegs + 1, w, bristleCol);
            }

            // Radiating wet sumi ink-splatter droplets & subtle cinnabar embers leaping off the capillary front!
            const int sparkCount = 16;
            for (int i = 0; i < sparkCount; i++)
            {
                float ang = i * (MathF.Tau / sparkCount) + p * 0.85f;
                Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                float r = outerR * (0.94f + (i % 3) * 0.08f);
                Vector2 sp = dir * r;
                if (i % 3 == 0)
                {
                    NInkWashBeastTheatreProps.AddEmberDiamondBatched(
                        _triBatch, canvasRid, sp, (7.0f + (i % 3) * 2.2f) * fade, ang + p * 3.5f,
                        NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.CinnabarGlow, 0.86f * fade));
                }
                else
                {
                    NInkWashBeastTheatreProps.AddInkDropletBatched(
                        _triBatch, canvasRid, sp, dir, (16f + (i % 3) * 5.5f) * fade, (3.4f + (i % 2) * 1.4f) * fade,
                        NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.CharredSumi, 0.78f * fade));
                }
            }

            _triBatch.Flush(canvasRid);
        }
        else if (_styleMode == 2)
        {
            // Synthetic Cubism: expanding 11-sided leaded stained-glass prism shockwave + angular facet rays
            const int sides = 11;
            Vector2[] outerPts = _cubistOuterBuf;
            Vector2[] innerPts = _cubistInnerBuf;
            for (int i = 0; i <= sides; i++)
            {
                float ang = i * (MathF.Tau / sides) + p * 0.65f;
                float jag = 0.88f + 0.22f * ((i % 2 == 0) ? 1f : 0f);
                outerPts[i] = new Vector2(MathF.Cos(ang) * radius * jag, MathF.Sin(ang) * radius * jag);
                innerPts[i] = outerPts[i] * 0.88f;
            }

            Color[] cubistCols = CubistBurstCols;
            Rid canvasRid = GetCanvasItem();
            _triBatch.Clear();
            for (int i = 0; i < sides; i++)
            {
                Color fc = cubistCols[i % cubistCols.Length];
                _triBatch.AddQuad(canvasRid, innerPts[i], outerPts[i], outerPts[i + 1], innerPts[i + 1], new Color(fc.R, fc.G, fc.B, 0.62f * fade));
                Vector2 dir = outerPts[i].Normalized();
                _triBatch.AddFeatheredSegment(canvasRid, outerPts[i], outerPts[i] + dir * (28f * fade), 2.2f, new Color(NStarryBeastVfx.CadmiumGold.R, NStarryBeastVfx.CadmiumGold.G, NStarryBeastVfx.CadmiumGold.B, 0.72f * fade));
            }
            _triBatch.AddFeatheredPolyline(canvasRid, outerPts, sides + 1, 3.6f * fade + 1f, new Color(NStarryBeastVfx.CharcoalInk.R, NStarryBeastVfx.CharcoalInk.G, NStarryBeastVfx.CharcoalInk.B, 0.86f * fade), closed: true);
            _triBatch.AddFeatheredPolyline(canvasRid, innerPts, sides + 1, 2.2f * fade + 1f, new Color(NStarryBeastVfx.StarIvory.R, NStarryBeastVfx.StarIvory.G, NStarryBeastVfx.StarIvory.B, 0.84f * fade), closed: true);
            _triBatch.Flush(canvasRid);
        }
        else if (_styleMode == 1)
        {
            // Vintage Scrapbook Collage: jagged torn-parchment burst ring + dashed crimson tailor's stitch ring
            const int teeth = 28;
            Vector2[] tornPts = _styleArcBuf;
            for (int i = 0; i <= teeth; i++)
            {
                float ang = i * (MathF.Tau / teeth) + p * 0.35f;
                float r = radius * (i % 2 == 0 ? 1.07f : 0.91f);
                tornPts[i] = new Vector2(MathF.Cos(ang) * r, MathF.Sin(ang) * r);
            }

            Rid canvasRid = GetCanvasItem();
            _triBatch.Clear();
            _triBatch.AddFeatheredPolyline(canvasRid, tornPts, teeth + 1, 10f * fade + 2f, new Color(NStarryBeastVfx.ParchmentCream.R, NStarryBeastVfx.ParchmentCream.G, NStarryBeastVfx.ParchmentCream.B, 0.92f * fade), closed: true);
            for (int i = 0; i < 16; i++)
            {
                float a0 = i * (MathF.Tau / 16f) - p * 0.55f;
                float a1 = a0 + 0.20f;
                float sr = radius * 0.84f;
                _triBatch.AddFeatheredSegment(
                    canvasRid,
                    new Vector2(MathF.Cos(a0) * sr, MathF.Sin(a0) * sr),
                    new Vector2(MathF.Cos(a1) * sr, MathF.Sin(a1) * sr),
                    3.8f * fade + 1f,
                    new Color(NStarryBeastVfx.CollageCrimson.R, NStarryBeastVfx.CollageCrimson.G, NStarryBeastVfx.CollageCrimson.B, 0.92f * fade));
            }
            _triBatch.Flush(canvasRid);
        }
        else
        {
            // Starry Night: swirling Van Gogh cobalt-gold impasto shockwave + outward chalk stars
            Rid canvasRid = GetCanvasItem();
            _triBatch.Clear();
            _triBatch.AddFeatheredEllipticalArc(canvasRid, Vector2.Zero, radius, 1.0f, 0f, MathF.Tau, 40, new Color(NStarryBeastVfx.CobaltBlue.R, NStarryBeastVfx.CobaltBlue.G, NStarryBeastVfx.CobaltBlue.B, 0.82f * fade), 14f * fade + 2f);
            _triBatch.AddFeatheredEllipticalArc(canvasRid, Vector2.Zero, radius * 0.88f, 1.0f, 0f, MathF.Tau, 36, new Color(NStarryBeastVfx.CadmiumGold.R, NStarryBeastVfx.CadmiumGold.G, NStarryBeastVfx.CadmiumGold.B, 0.94f * fade), 7.5f * fade + 1.5f);
            for (int i = 0; i < 12; i++)
            {
                float ang = i * (MathF.Tau / 12f) + p * 2.6f;
                Vector2 sp = new(MathF.Cos(ang) * radius * 0.96f, MathF.Sin(ang) * radius * 0.96f);
                _triBatch.AddFourPointStar(canvasRid, sp, (11f + (i % 3) * 3f) * fade, p * 5f + i, new Color(NStarryBeastVfx.StarIvory.R, NStarryBeastVfx.StarIvory.G, NStarryBeastVfx.StarIvory.B, fade));
            }
            _triBatch.Flush(canvasRid);
        }
    }
}

/// <summary>
/// Universal mouth-origin Sovereign Whale-Song Sonic Resonance VFX spanning all 5 prior forms
/// (<c>0 = StarryNight</c>, <c>1 = Collage</c>, <c>2 = Picasso</c>, <c>3 = InkWash</c>, <c>4 = Aero</c>)
/// plus Maximalist fallback (<c>5</c>). Features live bone-tracked throat-vortex origin, multi-pass
/// optical bloom tailored to each art style, soft volumetric acoustic cone wash, tapered logarithmic
/// vacuum filaments, and smoothly feathered finale cannon streams (ZERO wireframe flatness or abrupt cutoff!).
/// </summary>
public partial class NImaginationSonicWaveVfx : Node2D
{
    private const float PulseDurationSec = 0.68f;
    private const float FinaleDurationSec = 1.18f;
    private const float ChargeEndProgress = 0.30f;

    private static readonly Color CollageSepia = new(0.71f, 0.54f, 0.29f, 1.0f);

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(4096, 12288);
    private Vector2 _from;
    private Vector2 _to;
    private Vector2 _cachedMouthLocal;
    private int _styleMode;
    private int _beat;
    private bool _isFinaleCannon;
    private float _elapsed;
    private int _lastStopMotionTick = int.MinValue;
    private float _lowPerfAccum;
    private bool _lastLowPerf;
    private float? _deterministicProgress;
    private NCreature? _sourceBoss;
    private bool _bossLookupDone;
    private static readonly float[] WaveDelays = [0.00f, 0.09f, 0.18f];
    private static readonly Color[] PicassoFacetCols =
    [
        NStarryBeastVfx.CadmiumGold,
        NStarryBeastVfx.CobaltBlue,
        NStarryBeastVfx.CubistTerracotta,
        NStarryBeastVfx.CubistTeal,
    ];

    private readonly Vector2[] _realismHexPts = new Vector2[7];
    private readonly Vector2[] _coneOuterTopBuf = new Vector2[13];
    private readonly Vector2[] _coneOuterBotBuf = new Vector2[13];
    private readonly Vector2[] _coneInnerTopBuf = new Vector2[13];
    private readonly Vector2[] _coneInnerBotBuf = new Vector2[13];
    private readonly Vector2[] _carrierSineBuf = new Vector2[31];
    private readonly Vector2[] _inhaleStreamBuf = new Vector2[11];
    private readonly Vector2[] _finaleChordBuf = new Vector2[35];
    private readonly Vector2[] _collageRingBuf = new Vector2[29];
    private readonly Vector2[] _picassoRingOuterBuf = new Vector2[9];
    private readonly Vector2[] _picassoRingInnerBuf = new Vector2[9];
    private readonly Vector2[] _impactOctBuf = new Vector2[9];

    private void RefreshCachedMouthLocal()
    {
        if (!_bossLookupDone && (_sourceBoss == null || !GodotObject.IsInstanceValid(_sourceBoss)))
        {
            _bossLookupDone = true;
            _sourceBoss = NStarryBeastVfx.ResolveLiveImaginationBeastNode();
        }

        if (_sourceBoss != null && GodotObject.IsInstanceValid(_sourceBoss) && _sourceBoss.IsInsideTree())
            _cachedMouthLocal = NStarryBeastVfx.ResolveLiveMouthLocal(this, _sourceBoss, _from);
    }

    internal void BindSourceBoss(NCreature? bossNode)
    {
        _sourceBoss = bossNode;
        _bossLookupDone = true;
        if (IsInsideTree())
            RefreshCachedMouthLocal();
    }

    public override void _Ready()
    {
        RefreshCachedMouthLocal();
        SetProcess(!_deterministicProgress.HasValue);
    }

    public static NImaginationSonicWaveVfx Create(
        Vector2 fromLocal,
        Vector2 toLocal,
        int styleMode,
        int beat = 0,
        bool isFinaleCannon = false)
    {
        Vector2 delta = toLocal - fromLocal;
        if (delta.LengthSquared() < 16f)
        {
            toLocal = fromLocal + new Vector2(-632f, 134f);
        }

        return new NImaginationSonicWaveVfx
        {
            Position = Vector2.Zero,
            ZAsRelative = true,
            ZIndex = 5,
            ProcessMode = ProcessModeEnum.Inherit,
            _from = fromLocal,
            _to = toLocal,
            _cachedMouthLocal = fromLocal,
            _styleMode = styleMode,
            _beat = beat,
            _isFinaleCannon = isFinaleCannon,
        };
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        _lastStopMotionTick = int.MinValue;
        _lowPerfAccum = 0f;
        if (_deterministicProgress.HasValue && IsInsideTree())
            RefreshCachedMouthLocal();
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
        float dur = _isFinaleCannon ? FinaleDurationSec : PulseDurationSec;
        if (_elapsed >= dur)
        {
            this.QueueFreeSafely();
            return;
        }

        if (!IsVisibleInTree())
            return;

        if (_styleMode == 6)
        {
            bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
            int tick = (int)MathF.Floor(_elapsed * (lowPerf ? 15f : 24f));
            if (tick != _lastStopMotionTick || lowPerf != _lastLowPerf)
            {
                _lastStopMotionTick = tick;
                _lastLowPerf = lowPerf;
                RefreshCachedMouthLocal();
                QueueRedraw();
            }
            return;
        }

        if (_styleMode is 1 or 2)
        {
            float stopMotionFps = _styleMode == 1 ? 10f : 11f;
            int tick = (int)MathF.Floor(_elapsed * stopMotionFps);
            if (tick != _lastStopMotionTick)
            {
                _lastStopMotionTick = tick;
                RefreshCachedMouthLocal();
                QueueRedraw();
            }
            return;
        }

        if (NStarryBeastVfx.ShouldStepLowPerfRedraw(dt, ref _lowPerfAccum, ref _lastLowPerf))
        {
            RefreshCachedMouthLocal();
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        float dur = _isFinaleCannon ? FinaleDurationSec : PulseDurationSec;
        float rawP = _deterministicProgress ?? Mathf.Clamp(_elapsed / dur, 0f, 1f);

        // Preserve stop-motion cadence for Collage (10 FPS), Picasso (11 FPS), stepped hybrid for Ascii (12 FPS), smooth 60 FPS for painterly!
        float p = _styleMode switch
        {
            1 => MathF.Floor(rawP * dur * 10f) / (dur * 10f),
            2 => MathF.Floor(rawP * dur * 11f) / (dur * 11f),
            6 => Mathf.Lerp(rawP, MathF.Floor(rawP * dur * 12f) / (dur * 12f), 0.45f),
            _ => rawP,
        };
        p = Mathf.Clamp(p, 0f, 1f);

        Vector2 mouthNow = _cachedMouthLocal;
        Vector2 originForDir = _isFinaleCannon ? mouthNow : _from;
        Vector2 delta = _to - originForDir;
        float dist = MathF.Max(delta.Length(), 48f);
        Vector2 fwd = delta / dist;
        Vector2 perp = new(-fwd.Y, fwd.X);

        ResolvePalette(out Color primary, out Color secondary, out Color highlight, out Color wash);

        if (_isFinaleCannon)
        {
            if (p < ChargeEndProgress)
            {
                DrawFinaleVacuumInhale(p / ChargeEndProgress, mouthNow, fwd, perp, primary, secondary, highlight, wash);
            }
            else
            {
                float bp = Mathf.Clamp((p - ChargeEndProgress) / (1.0f - ChargeEndProgress), 0f, 1f);
                DrawFinaleSonicStream(bp, rawP, mouthNow, dist, fwd, perp, primary, secondary, highlight, wash);
            }
        }
        else
        {
            DrawStandardSonicPulse(p, rawP, mouthNow, dist, fwd, perp, primary, secondary, highlight, wash);
        }
    }

    private void ResolvePalette(out Color primary, out Color secondary, out Color highlight, out Color wash)
    {
        switch (_styleMode)
        {
            case 1: // Collage: vintage ivory paper-cut, crimson stitch & warm sepia halo
                primary = NStarryBeastVfx.ParchmentCream;
                secondary = NStarryBeastVfx.CollageCrimson;
                highlight = CollageSepia;
                wash = CollageSepia.Lerp(NStarryBeastVfx.ParchmentCream, 0.45f);
                break;
            case 2: // Picasso: faceted cubist ochre-gold, ultramarine & terracotta
                primary = NStarryBeastVfx.CadmiumGold;
                secondary = (_beat % 2 == 0) ? NStarryBeastVfx.CobaltBlue : NStarryBeastVfx.CubistTerracotta;
                highlight = NStarryBeastVfx.CharcoalInk;
                wash = NStarryBeastVfx.CubistTeal;
                break;
            case 3: // InkWash: poetic Xuan-paper sumi ink ripples & subtle vermilion seal glow
                primary = NInkWashBeastTheatreProps.CharredSumi;
                secondary = NInkWashBeastTheatreProps.XuanIvory;
                highlight = NInkWashBeastTheatreProps.CinnabarRed;
                wash = NInkWashBeastTheatreProps.WetInkWash;
                break;
            case 4: // Aero: iridescent crystal-aqua soap-bubble sonar with pearlescent shimmer
                primary = NAeroBeastTheatreProps.AeroAqua;
                secondary = (_beat % 2 == 0) ? NAeroBeastTheatreProps.AeroMint : NAeroBeastTheatreProps.AeroPearlRose;
                highlight = NAeroBeastTheatreProps.AeroCrystalWhite;
                wash = NAeroBeastTheatreProps.AeroCerulean;
                break;
            case 5: // Maximalist fallback
                primary = NMaximalistBeastTheatreProps.MoltenAmber;
                secondary = NMaximalistBeastTheatreProps.RubyCrimson;
                highlight = NMaximalistBeastTheatreProps.GildedIvory;
                wash = NMaximalistBeastTheatreProps.AmethystGlass;
                break;
            case 6: // Ascii fallback: electric cyan, vivid magenta & phosphor gold
                primary = NAsciiBeastTheatreProps.AnsiCyan;
                secondary = NAsciiBeastTheatreProps.AnsiMagenta;
                highlight = NAsciiBeastTheatreProps.AnsiWhite;
                wash = NAsciiBeastTheatreProps.AnsiGold;
                break;
            case 7: // Realism: cold North Atlantic sea-foam silver, deep ocean slate & crisp optical shutter white
                primary = NRealismBeastTheatreProps.SeaFoamWhite;
                secondary = NRealismBeastTheatreProps.StormTeal;
                highlight = NRealismBeastTheatreProps.OpticalFlashWhite;
                wash = NRealismBeastTheatreProps.SeaMistSilver;
                break;
            default: // 0 = StarryNight: Van Gogh cobalt & gold impasto sonar rings
                primary = NStarryBeastVfx.CadmiumGold;
                secondary = NStarryBeastVfx.CobaltBlue;
                highlight = NStarryBeastVfx.StarIvory;
                wash = NStarryBeastVfx.CeruleanGlow;
                break;
        }
    }

    private void DrawStandardSonicPulse(
        float p,
        float rawP,
        Vector2 mouthNow,
        float dist,
        Vector2 fwd,
        Vector2 perp,
        Color primary,
        Color secondary,
        Color highlight,
        Color wash)
    {
        float masterFade = 1.0f - Mathf.SmoothStep(0.72f, 1.0f, rawP);
        if (masterFade <= 0.005f)
            return;

        // 1. Layered soft throat vocal luminescence + style collar directly inside the whale's roaring mouth
        if (p <= 0.38f)
        {
            float ip = Mathf.Clamp(p / 0.36f, 0f, 1f);
            float iEase = 1.0f - MathF.Pow(1.0f - ip, 2.2f);
            float iFade = Mathf.SmoothStep(0.0f, 0.14f, ip) * (1.0f - Mathf.SmoothStep(0.54f, 1.0f, ip));
            if (iFade > 0.008f)
            {
                float ry = Mathf.Lerp(18f, 60f, iEase);
                float rx = ry * 0.28f;
                NMaximalistBeastTheatreProps.DrawSoftRadialGlow(
                    this, mouthNow, Mathf.Lerp(26f, 54f, iEase),
                    wash, primary, _styleMode == 2 ? NStarryBeastVfx.StarIvory : highlight,
                    0.46f * iFade);
                DrawStyleSonicRing(mouthNow, fwd, perp, rx, ry, primary, secondary, highlight, wash, iFade * 0.90f, 0, p);
            }
        }

        // 2. Soft volumetric acoustic cone wash + 2 multi-pass luminous harmonic carrier sine ribbons
        float leadU = 1.0f - MathF.Pow(1.0f - Mathf.Clamp((p - 0.02f) / 0.54f, 0f, 1f), 1.65f);
        float tailU = 1.0f - MathF.Pow(1.0f - Mathf.Clamp((p - 0.20f) / 0.58f, 0f, 1f), 1.65f);
        float strandFade = Mathf.SmoothStep(0.02f, 0.12f, rawP) * (1.0f - Mathf.SmoothStep(0.60f, 0.92f, rawP));
        if (strandFade > 0.008f && leadU - tailU > 0.04f)
        {
            const int coneSteps = 12;
            Vector2[] outerTop = _coneOuterTopBuf;
            Vector2[] outerBot = _coneOuterBotBuf;
            Vector2[] innerTop = _coneInnerTopBuf;
            Vector2[] innerBot = _coneInnerBotBuf;
            for (int i = 0; i <= coneSteps; i++)
            {
                float s = i / (float)coneSteps;
                float u = Mathf.Lerp(tailU, leadU, s);
                float env = MathF.Sin(s * MathF.PI);
                float outerH = MathF.Max(7.0f, Mathf.Lerp(22f, 92f, u) * (0.24f + 0.76f * env));
                float innerH = MathF.Max(4.5f, outerH * 0.54f);
                Vector2 c = _from + fwd * (dist * u);
                outerTop[i] = c + perp * outerH;
                outerBot[i] = c - perp * outerH;
                innerTop[i] = c + perp * innerH;
                innerBot[i] = c - perp * innerH;
            }

            Rid canvasRid = GetCanvasItem();
            _triBatch.Clear();
            for (int i = 0; i < coneSteps; i++)
            {
                float sMid = (i + 0.5f) / coneSteps;
                float sliceEnv = MathF.Pow(MathF.Sin(sMid * MathF.PI), 0.75f);
                _triBatch.AddQuad(
                    canvasRid,
                    outerTop[i], outerTop[i + 1], outerBot[i + 1], outerBot[i],
                    WithAlpha(wash, 0.070f * sliceEnv * strandFade));
                _triBatch.AddQuad(
                    canvasRid,
                    innerTop[i], innerTop[i + 1], innerBot[i + 1], innerBot[i],
                    WithAlpha(primary, 0.090f * sliceEnv * strandFade));
            }
            _triBatch.Flush(canvasRid);

            Color ribbonCore = _styleMode is 2 or 3 ? secondary : highlight;
            for (int st = 0; st < 2; st++)
            {
                const int segs = 30;
                Vector2[] pts = _carrierSineBuf;
                float sign = st == 0 ? 1f : -1f;
                for (int i = 0; i <= segs; i++)
                {
                    float s = i / (float)segs;
                    float u = Mathf.Lerp(tailU, leadU, s);
                    float env = MathF.Sin(s * MathF.PI);
                    float amp = Mathf.Lerp(9f, 36f, u) * env;
                    float wave = MathF.Sin(u * (16f + st * 8f) - p * 32f + st * 2.0f) * amp * sign;
                    pts[i] = _from + fwd * (dist * u) + perp * wave;
                }

                Color glowC = st == 0 ? wash : secondary;
                Color midC = st == 0 ? primary : secondary;
                NMaximalistBeastTheatreProps.DrawLuminousPolyline(
                    this, pts, glowC, midC, st == 0 ? ribbonCore : primary,
                    st == 0 ? 1.50f : 1.15f, (st == 0 ? 0.78f : 0.62f) * strandFade);
            }
        }

        // 3. 3 Style-Authentic Multi-Pass Perspective-Tilted Elliptical Sonic Wavefronts racing mouth-to-target!
        float[] delays = WaveDelays;
        float beatBoost = 1.0f + (_beat % 3) * 0.08f;
        for (int w = 0; w < delays.Length; w++)
        {
            float wp = (p - 0.03f - delays[w]) / 0.56f;
            if (wp <= 0.0f || wp >= 1.0f)
                continue;

            float u = (1.0f - MathF.Pow(1.0f - wp, 1.65f)) * 1.02f;
            float wFade = Mathf.SmoothStep(0.0f, 0.10f, wp) * (1.0f - Mathf.SmoothStep(0.72f, 1.0f, wp));
            if (wFade <= 0.008f)
                continue;

            Vector2 center = _from + fwd * (dist * u);
            float ry = Mathf.Lerp(26f, 102f, u) * (1.0f - w * 0.12f) * beatBoost;
            float rx = ry * 0.27f;

            DrawStyleSonicRing(center, fwd, perp, rx, ry, primary, secondary, highlight, wash, wFade, w, p);
        }

        // 4. Clean hollow multi-pass acoustic impact ripple at _to (never covering the player!)
        if (p >= 0.42f)
        {
            float ip = Mathf.Clamp((p - 0.42f) / 0.58f, 0f, 1f);
            float iEase = 1.0f - MathF.Pow(1.0f - ip, 2.2f);
            float iFade = Mathf.SmoothStep(0.0f, 0.12f, ip) * (1.0f - Mathf.SmoothStep(0.50f, 1.0f, ip));
            if (iFade > 0.008f)
            {
                float ringR = Mathf.Lerp(22f, 134f, iEase);
                DrawStyleImpactRing(_to, ringR, primary, secondary, highlight, wash, iFade, ip);
            }
        }
    }

    private void DrawFinaleVacuumInhale(
        float cp,
        Vector2 mouthNow,
        Vector2 fwd,
        Vector2 perp,
        Color primary,
        Color secondary,
        Color highlight,
        Color wash)
    {
        float fadeIn = Mathf.SmoothStep(0.0f, 0.14f, cp);
        if (fadeIn <= 0.005f)
            return;

        float accel = cp * cp;
        float rem = 1.0f - cp;
        Color luminousCore = _styleMode == 2 ? NStarryBeastVfx.StarIvory : (_styleMode == 3 ? NInkWashBeastTheatreProps.XuanIvory : highlight);

        // 0. Breathing layered radial glow inside the open throat cavity
        NMaximalistBeastTheatreProps.DrawSoftRadialGlow(
            this, mouthNow, Mathf.Lerp(46f, 112f, MathF.Pow(cp, 0.85f)),
            wash, primary, luminousCore,
            (0.40f + 0.42f * cp) * fadeIn);

        // 1 & 2. Batched logarithmic vacuum filaments + accelerating inward sparks (486 draw calls -> 1!)
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        // 1. 14 tapered feathered logarithmic inward vacuum light-filaments spiraling into mouthNow
        const int streams = 14;
        for (int i = 0; i < streams; i++)
        {
            float ang = i * (MathF.Tau / streams) + cp * 2.4f;
            float rOuter = Mathf.Lerp(256f + (i % 3) * 30f, 44f, accel);
            float rInner = MathF.Max(7f, rOuter - Mathf.Lerp(96f, 38f, cp));
            float spiralDir = (i % 2 == 0) ? 1f : -1f;
            Color sc = (i % 2 == 0) ? primary : secondary;

            const int segs = 10;
            Vector2[] pts = _inhaleStreamBuf;
            for (int k = 0; k <= segs; k++)
            {
                float u = k / (float)segs;
                float r = Mathf.Lerp(rOuter, rInner, MathF.Pow(u, 0.88f));
                float sa = ang + MathF.Pow(u, 1.15f) * 0.72f * spiralDir;
                pts[k] = mouthNow + new Vector2(MathF.Cos(sa) * r, MathF.Sin(sa) * r) + fwd * (20f * (1f - u) * rem);
            }

            for (int k = 0; k < segs; k++)
            {
                float uMid = (k + 0.5f) / segs;
                float tailFade = Mathf.SmoothStep(0.0f, 0.35f, uMid);
                float headHot = MathF.Pow(uMid, 1.35f);
                Color outerCol = wash.Lerp(sc, uMid * 0.5f);
                Color coreCol = sc.Lerp(luminousCore, 0.30f + 0.70f * headHot);

                _triBatch.AddFeatheredSegment(canvasRid, pts[k], pts[k + 1], Mathf.Lerp(5.4f, 3.4f, uMid), WithAlpha(outerCol, (0.11f + 0.14f * uMid) * tailFade * fadeIn));
                _triBatch.AddFeatheredSegment(canvasRid, pts[k], pts[k + 1], Mathf.Lerp(2.2f, 2.5f, uMid), WithAlpha(sc, (0.24f + 0.24f * uMid) * tailFade * fadeIn));
                _triBatch.AddFeatheredSegment(canvasRid, pts[k], pts[k + 1], Mathf.Lerp(0.85f, 1.75f, uMid), WithAlpha(coreCol, (0.34f + 0.58f * headHot) * tailFade * fadeIn));
            }
        }

        // 2. 22 accelerating style-matched inward sparks with soft trails
        const int moteCount = 22;
        for (int i = 0; i < moteCount; i++)
        {
            float fi = i;
            float phase = (cp * 1.45f + (i * 0.067f)) % 1.0f;
            float mAccel = phase * phase;
            float ang = fi * 2.39996f + phase * 1.38f;
            float rad = Mathf.Lerp(268f + (i % 4) * 26f, 9f, mAccel);
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            Vector2 pos = mouthNow + dir * rad;
            Vector2 inward = -dir;
            float mAlpha = Mathf.SmoothStep(0.0f, 0.16f, phase) * (1.0f - Mathf.SmoothStep(0.88f, 1.0f, phase)) * fadeIn;
            if (mAlpha <= 0.01f)
                continue;

            Color mc = (i % 2 == 0) ? primary : secondary;
            float streakLen = Mathf.Lerp(7f, 22f, mAccel);
            _triBatch.AddFeatheredSegment(canvasRid, pos, pos - inward * streakLen, 3.8f, WithAlpha(mc, 0.24f * mAlpha));
            _triBatch.AddFeatheredSegment(canvasRid, pos, pos - inward * (streakLen * 0.8f), 1.2f, WithAlpha(luminousCore, 0.72f * mAlpha));
            _triBatch.AddDisc(canvasRid, pos, 3.4f + 1.5f * mAccel, WithAlpha(luminousCore, 0.82f * mAlpha), 10);
        }

        _triBatch.Flush(canvasRid);

        // 3. Contracting multi-pass harmonic focusing ring + refined vocal core singularity inside mouthNow
        float focusR = Mathf.Lerp(178f, 22f, MathF.Pow(cp, 1.4f));
        DrawStyleImpactRing(mouthNow, focusR, primary, secondary, highlight, wash, (0.48f + 0.44f * cp) * fadeIn, cp);

        float coreR = Mathf.Lerp(10f, 38f, accel);
        NMaximalistBeastTheatreProps.DrawSoftRadialGlow(
            this, mouthNow, coreR * 1.6f, wash, primary, luminousCore, 0.90f * fadeIn);

        float flareLen = coreR * 1.75f;
        for (int r = 0; r < 4; r++)
        {
            float rAng = cp * 2.4f + r * (MathF.PI * 0.25f);
            float len = (r % 2 == 0) ? flareLen : flareLen * 0.58f;
            Vector2 axis = new(MathF.Cos(rAng), MathF.Sin(rAng));
            NMaximalistBeastTheatreProps.DrawLuminousLine(
                this, mouthNow - axis * len, mouthNow + axis * len,
                wash, primary, luminousCore, (r % 2 == 0) ? 1.4f : 0.95f, 0.80f * fadeIn);
        }

        if (cp >= 0.72f)
        {
            float pre = (cp - 0.72f) / 0.28f;
            DrawStyleSonicRing(mouthNow, fwd, perp, 15f + 9f * pre, 50f + 24f * pre, primary, secondary, highlight, wash, 0.88f * pre, 0, cp);
        }
    }

    private void DrawFinaleSonicStream(
        float bp,
        float rawP,
        Vector2 mouthNow,
        float dist,
        Vector2 fwd,
        Vector2 perp,
        Color primary,
        Color secondary,
        Color highlight,
        Color wash)
    {
        float rawBp = Mathf.Clamp((rawP - ChargeEndProgress) / (1.0f - ChargeEndProgress), 0f, 1f);
        float beamEnv = Mathf.SmoothStep(0.0f, 0.06f, rawBp) * (1.0f - Mathf.SmoothStep(0.62f, 1.0f, rawBp));
        if (beamEnv <= 0.005f)
            return;

        float reach = 1.0f - MathF.Pow(1.0f - Mathf.Clamp(bp / 0.14f, 0f, 1f), 2.8f);
        float solidLen = (dist + 16f) * reach;
        float featherLen = 132f * reach;
        float totalLen = solidLen + featherLen;
        float pulse = 1.0f + 0.07f * MathF.Sin(bp * 42f);
        Color luminousCore = _styleMode == 2 ? NStarryBeastVfx.StarIvory : (_styleMode == 3 ? NInkWashBeastTheatreProps.XuanIvory : highlight);

        // 1. Multi-pass smoothly feathered harmonic corridor stream (ZERO abrupt flat vertical cutoff!)
        NMaximalistBeastTheatreProps.DrawTaperedFeatheredBeam(
            this, mouthNow, fwd, perp, solidLen, featherLen,
            34f * beamEnv * pulse, 72f * beamEnv * pulse, wash, 0.13f * beamEnv);
        NMaximalistBeastTheatreProps.DrawTaperedFeatheredBeam(
            this, mouthNow, fwd, perp, solidLen, featherLen * 0.94f,
            17f * beamEnv * pulse, 34f * beamEnv * pulse, primary, 0.28f * beamEnv);
        NMaximalistBeastTheatreProps.DrawTaperedFeatheredBeam(
            this, mouthNow, fwd, perp, solidLen, featherLen * 0.82f,
            6.5f * beamEnv * pulse, 11.5f * beamEnv * pulse, luminousCore, 0.72f * beamEnv);

        // Multi-pass luminous axis filament tapering smoothly through featherLen
        if (solidLen > 4f)
        {
            NMaximalistBeastTheatreProps.DrawLuminousLine(
                this, mouthNow, mouthNow + fwd * solidLen,
                wash, primary, luminousCore, 2.0f * beamEnv + 0.5f, 0.90f * beamEnv);
        }
        if (featherLen > 4f)
        {
            const int slices = 6;
            Vector2 fStart = mouthNow + fwd * solidLen;
            for (int i = 0; i < slices; i++)
            {
                float u0 = i / (float)slices;
                float u1 = (i + 1) / (float)slices;
                float uMid = 0.5f * (u0 + u1);
                float fade = MathF.Pow(1.0f - uMid, 1.85f);
                if (fade <= 0.01f)
                    continue;
                NMaximalistBeastTheatreProps.DrawLuminousLine(
                    this, fStart + fwd * (featherLen * u0), fStart + fwd * (featherLen * u1),
                    wash, primary, luminousCore, (2.0f * beamEnv + 0.5f) * (1.0f - 0.65f * uMid), 0.90f * beamEnv * fade);
            }
        }

        // 2. 2 multi-pass glowing sinusoidal standing-wave harmonic chords tapering seamlessly into the feathered tail
        float solidRatio = solidLen / MathF.Max(totalLen, 1f);
        for (int ch = 0; ch < 2; ch++)
        {
            const int segs = 34;
            Vector2[] pts = _finaleChordBuf;
            float cycles = ch == 0 ? 3.5f : 5.5f;
            float speed = ch == 0 ? 34f : 44f;
            for (int i = 0; i <= segs; i++)
            {
                float s = i / (float)segs;
                float u = s * solidRatio;
                float env = Mathf.SmoothStep(0.0f, 0.12f, u);
                float amp = Mathf.Lerp(14f, 44f, u) * (0.22f + 0.78f * env);
                float off = MathF.Sin(u * cycles * MathF.Tau - bp * speed + ch * 2.2f) * amp;
                pts[i] = mouthNow + fwd * (totalLen * u) + perp * off;
            }

            Color glowC = ch == 0 ? wash : secondary;
            Color midC = ch == 0 ? primary : secondary;
            Color coreC = ch == 0 ? luminousCore : primary;
            float w = ch == 0 ? 1.90f : 1.45f;
            float alpha = (ch == 0 ? 0.88f : 0.74f) * beamEnv;
            NMaximalistBeastTheatreProps.DrawLuminousPolyline(this, pts, glowC, midC, coreC, w, alpha);

            if (featherLen > 6f)
            {
                const int tailSegs = 8;
                Vector2 prev = pts[segs];
                for (int i = 1; i <= tailSegs; i++)
                {
                    float t = i / (float)tailSegs;
                    float u = solidRatio + (1.0f - solidRatio) * t;
                    float decay = MathF.Pow(1.0f - t, 1.75f);
                    float amp = Mathf.Lerp(14f, 44f, u) * (1.0f - 0.78f * t);
                    float off = MathF.Sin(u * cycles * MathF.Tau - bp * speed + ch * 2.2f) * amp;
                    Vector2 cur = mouthNow + fwd * (totalLen * u) + perp * off;
                    if (decay > 0.01f)
                    {
                        NMaximalistBeastTheatreProps.DrawLuminousLine(
                            this, prev, cur, glowC, midC, coreC, w * (1.0f - 0.55f * t), alpha * decay);
                    }

                    prev = cur;
                }
            }
        }

        // 3. Throat muzzle luminescence + 6 perspective-tilted style-matched sonic rings rocketing mouth-to-player
        float muzzleFade = 1.0f - Mathf.SmoothStep(0.36f, 0.88f, bp);
        if (muzzleFade > 0.01f)
        {
            NMaximalistBeastTheatreProps.DrawSoftRadialGlow(
                this, mouthNow, 68f * (0.75f + 0.25f * pulse), wash, primary, luminousCore, 0.64f * muzzleFade);
            DrawStyleSonicRing(mouthNow, fwd, perp, 28f, 96f, primary, secondary, highlight, wash, 0.80f * muzzleFade, 0, bp);
        }

        const int ringCount = 6;
        for (int r = 0; r < ringCount; r++)
        {
            float u = (bp * 1.45f + r * (1.0f / ringCount)) % 1.04f;
            if (u > reach || u < 0.025f)
                continue;

            float rFade = Mathf.SmoothStep(0.025f, 0.12f, u) * (1.0f - Mathf.SmoothStep(0.78f, 1.02f, u)) * beamEnv;
            if (rFade <= 0.008f)
                continue;

            Vector2 center = mouthNow + fwd * (totalLen * u);
            float ry = Mathf.Lerp(34f, 114f, u);
            float rx = ry * 0.26f;
            DrawStyleSonicRing(center, fwd, perp, rx, ry, primary, secondary, highlight, wash, rFade, r, bp);
        }

        // 4. Hollow multi-pass acoustic impact resonance ring at _to
        if (bp >= 0.08f)
        {
            float ip = Mathf.Clamp((bp - 0.08f) / 0.92f, 0f, 1f);
            float iEase = 1.0f - MathF.Pow(1.0f - ip, 2.3f);
            float iFade = Mathf.SmoothStep(0.0f, 0.10f, ip) * (1.0f - Mathf.SmoothStep(0.54f, 1.0f, ip));
            if (iFade > 0.008f)
            {
                DrawStyleImpactRing(_to, Mathf.Lerp(30f, 184f, iEase), primary, secondary, highlight, wash, iFade, ip);
            }
        }
    }

    private void DrawStyleSonicRing(
        Vector2 center,
        Vector2 fwd,
        Vector2 perp,
        float rx,
        float ry,
        Color primary,
        Color secondary,
        Color highlight,
        Color wash,
        float alpha,
        int ringIndex,
        float phase)
    {
        if (alpha <= 0.005f)
            return;

        switch (_styleMode)
        {
            case 1: // Collage: vintage paper-cut notched acoustic ring with warm paper glow + crimson tailor-stitch dashes
            {
                NMaximalistBeastTheatreProps.DrawPerspectiveEllipticalBand(
                    this, center - fwd * 4f, fwd, perp, rx * 1.04f, ry * 1.02f, 9f,
                    -MathF.PI * 0.60f, MathF.PI * 0.60f, 24, WithAlpha(wash, 0.20f * alpha));

                const int teeth = 28;
                Vector2[] pts = _collageRingBuf;
                for (int i = 0; i <= teeth; i++)
                {
                    float ang = i * (MathF.Tau / teeth);
                    float notch = (i % 2 == 0) ? 1.045f : 0.955f;
                    pts[i] = center + fwd * (MathF.Cos(ang) * rx * notch) + perp * (MathF.Sin(ang) * ry * notch);
                }

                NMaximalistBeastTheatreProps.DrawLuminousPolyline(
                    this, pts, highlight, wash, primary, 2.05f, 0.92f * alpha);

                // Multi-pass softly glowing dashed crimson tailor-stitch inner ring
                for (int d = 0; d < 12; d++)
                {
                    float a0 = d * (MathF.Tau / 12f) + phase * 1.4f;
                    float a1 = a0 + 0.24f;
                    Vector2 p0 = center + fwd * (MathF.Cos(a0) * rx * 0.86f) + perp * (MathF.Sin(a0) * ry * 0.86f);
                    Vector2 p1 = center + fwd * (MathF.Cos(a1) * rx * 0.86f) + perp * (MathF.Sin(a1) * ry * 0.86f);
                    NMaximalistBeastTheatreProps.DrawLuminousLine(
                        this, p0, p1, secondary, secondary, secondary.Lerp(primary, 0.25f), 1.75f, 0.86f * alpha);
                }
                break;
            }

            case 2: // Picasso: geometric octagonal faceted cubist prism soundwave with luminous painted edges
            {
                const int sides = 8;
                Vector2[] outerPts = _picassoRingOuterBuf;
                Vector2[] innerPts = _picassoRingInnerBuf;
                float spin = phase * 1.2f + ringIndex * 0.35f;
                float rxSafe = MathF.Max(rx, 8.0f);
                float rySafe = MathF.Max(ry, 12.0f);
                float rxIn = MathF.Max(2.0f, MathF.Min(rxSafe * 0.76f, rxSafe - 5.0f));
                float ryIn = MathF.Max(2.0f, MathF.Min(rySafe * 0.76f, rySafe - 5.0f));
                for (int i = 0; i <= sides; i++)
                {
                    float ang = (i % sides) * (MathF.Tau / sides) + spin;
                    float facet = (i % 2 == 0) ? 1.05f : 0.96f;
                    float ca = MathF.Cos(ang);
                    float sa = MathF.Sin(ang);
                    outerPts[i] = center + fwd * (ca * rxSafe * facet) + perp * (sa * rySafe * facet);
                    innerPts[i] = center + fwd * (ca * rxIn * facet) + perp * (sa * ryIn * facet);
                }

                // Translucent cubist facet edge blocks (strictly convex quads!)
                Color[] facets = PicassoFacetCols;
                Rid canvasRid = GetCanvasItem();
                _triBatch.Clear();
                for (int i = 0; i < sides; i++)
                {
                    Color fc = facets[(i + ringIndex) % facets.Length];
                    _triBatch.AddQuad(canvasRid, outerPts[i], outerPts[i + 1], innerPts[i + 1], innerPts[i], WithAlpha(fc, 0.24f * alpha));
                }
                _triBatch.Flush(canvasRid);

                NMaximalistBeastTheatreProps.DrawLuminousPolyline(this, outerPts, secondary, primary, highlight, 2.2f, 0.90f * alpha);
                NMaximalistBeastTheatreProps.DrawLuminousPolyline(this, innerPts, wash, primary, NStarryBeastVfx.StarIvory, 1.45f, 0.86f * alpha);
                break;
            }

            case 3: // InkWash: poetic concentric Xuan-paper sumi ink-wash water ripples + glowing vermilion resonance ring
            {
                NMaximalistBeastTheatreProps.DrawPerspectiveEllipticalBand(
                    this, center - fwd * 4f, fwd, perp, rx * 1.06f, ry * 1.04f, 12f,
                    0f, MathF.Tau, 32, WithAlpha(NInkWashBeastTheatreProps.WetInkWash, 0.20f * alpha));
                NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                    this, center, fwd, perp, rx, ry, 0f, MathF.Tau, 44,
                    NInkWashBeastTheatreProps.WetInkWash, NInkWashBeastTheatreProps.WetInkWash, primary,
                    2.2f, 0.86f * alpha, scallopAmp: 0.030f, scallopFreq: 5f, scallopPhase: phase * 4f + ringIndex);
                // Split-bristle feibai (flying-white) Xuan-paper luminous highlight arc
                NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                    this, center + fwd * 3f, fwd, perp, rx * 0.92f, ry * 0.92f, -MathF.PI * 0.62f, MathF.PI * 0.62f, 28,
                    secondary, secondary, secondary, 1.50f, 0.84f * alpha);
                // Subtle cinnabar vermilion inner harmonic seal glow
                if (ringIndex % 2 == 0)
                {
                    NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                        this, center - fwd * 5f, fwd, perp, rx * 0.80f, ry * 0.80f, -MathF.PI * 0.50f, MathF.PI * 0.50f, 22,
                        highlight, highlight, highlight.Lerp(secondary, 0.30f), 1.25f, 0.72f * alpha);
                }
                break;
            }

            case 4: // Aero: iridescent crystal-aqua soap-bubble sonar with dreamy rainbow thin-film optical bloom
            {
                NMaximalistBeastTheatreProps.DrawPerspectiveEllipticalBand(
                    this, center - fwd * 4f, fwd, perp, rx * 1.05f, ry * 1.03f, 10f,
                    -MathF.PI * 0.60f, MathF.PI * 0.60f, 28, WithAlpha(primary, 0.20f * alpha));
                NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                    this, center, fwd, perp, rx, ry, 0f, MathF.Tau, 48,
                    wash, primary, highlight, 2.05f, 0.94f * alpha);
                NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                    this, center - fwd * 5f, fwd, perp, rx * 0.93f, ry * 0.93f, -MathF.PI * 0.58f, MathF.PI * 0.58f, 28,
                    NAeroBeastTheatreProps.AeroLime, NAeroBeastTheatreProps.AeroMint, highlight, 1.35f, 0.74f * alpha);
                NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                    this, center - fwd * 9f, fwd, perp, rx * 0.86f, ry * 0.86f, -MathF.PI * 0.52f, MathF.PI * 0.52f, 24,
                    NAeroBeastTheatreProps.AeroPearlRose, NAeroBeastTheatreProps.AeroPearlRose, highlight, 1.25f, 0.70f * alpha);

                Vector2 topP = center + perp * ry;
                Vector2 botP = center - perp * ry;
                Rid canvasRid = GetCanvasItem();
                _triBatch.Clear();
                _triBatch.AddDisc(canvasRid, topP, 11f * alpha, WithAlpha(primary, 0.20f * alpha), 16);
                _triBatch.AddFourPointStar(canvasRid, topP, 6.2f * alpha, phase * 5f + ringIndex, WithAlpha(highlight, 0.94f * alpha));
                _triBatch.AddDisc(canvasRid, botP, 4.4f * alpha, WithAlpha(primary, 0.22f * alpha), 12);
                _triBatch.AddFeatheredEllipticalArc(canvasRid, botP, 4.4f * alpha, 1.0f, 0f, MathF.Tau, 14, WithAlpha(highlight, 0.82f * alpha), 1.3f);
                _triBatch.Flush(canvasRid);
                break;
            }

            case 6: // Ascii fallback: foreshortened 3D elliptical ring sculpted entirely out of glowing characters!
            {
                Font? font = NAsciiTheatreStage.GetMonoFont();
                const string ringGlyphs = "@#%*+=-:·";
                const int slots = 20;
                for (int i = 0; i < slots; i++)
                {
                    float phi = i * (MathF.Tau / slots) + phase * (ringIndex % 2 == 0 ? 4.0f : -4.0f) + ringIndex * 0.7f;
                    float cosP = MathF.Cos(phi);
                    float sinP = MathF.Sin(phi);
                    Vector2 gPos = center + fwd * (cosP * rx) + perp * (sinP * ry);
                    Vector2 tan = fwd * (-sinP * rx) + perp * (cosP * ry);
                    float rot = tan.LengthSquared() > 0.01f ? MathF.Atan2(tan.Y, tan.X) : 0f;
                    float depth01 = (cosP + 1.0f) * 0.5f;
                    Color gCol = (i % 2 == 0) ? primary : secondary;
                    NAsciiBeastTheatreProps.DrawRotatedGlyph(
                        this, font, ringGlyphs[i % ringGlyphs.Length], gPos, rot,
                        cosP >= 0f ? 17 : 14,
                        gCol, gCol.Lerp(highlight, 0.45f + 0.50f * depth01),
                        Godot.Mathf.Lerp(0.48f, 0.98f, depth01) * alpha,
                        Godot.Mathf.Lerp(0.76f, 1.22f, depth01),
                        cosP >= 0f ? 0.16f : 0.08f);
                }
                break;
            }

            case 7: // Realism: crisp perspective-tilted 6-blade optical aperture ring + pressurized Atlantic sea-spray!
            {
                NMaximalistBeastTheatreProps.DrawPerspectiveEllipticalBand(
                    this, center - fwd * 4f, fwd, perp, rx * 1.06f, ry * 1.03f, 10f,
                    0f, MathF.Tau, 28, WithAlpha(secondary, 0.22f * alpha));

                float spin = phase * 0.95f + ringIndex * 0.42f;
                for (int i = 0; i <= 6; i++)
                {
                    float ang = (i % 6) * (MathF.Tau / 6f) + spin;
                    _realismHexPts[i] = center + fwd * (MathF.Cos(ang) * rx) + perp * (MathF.Sin(ang) * ry);
                }
                Rid canvasRid = GetCanvasItem();
                _triBatch.Clear();
                _triBatch.AddFeatheredPolyline(canvasRid, _realismHexPts, 7, 3.6f, WithAlpha(NRealismBeastTheatreProps.ShutterSlate, 0.46f * alpha), closed: true);
                _triBatch.AddFeatheredPolyline(canvasRid, _realismHexPts, 7, 1.9f, WithAlpha(primary, 0.84f * alpha), closed: true);
                _triBatch.AddFeatheredPolyline(canvasRid, _realismHexPts, 7, 1.05f, WithAlpha(highlight, 0.90f * alpha), closed: true);

                // Cold sea-spray droplet beads along upper & lower wave crests
                Vector2 topP = center + perp * ry;
                Vector2 botP = center - perp * ry;
                _triBatch.AddDisc(canvasRid, topP, 5.2f * alpha, WithAlpha(wash, 0.34f * alpha), 12);
                _triBatch.AddDisc(canvasRid, topP, 2.4f * alpha, WithAlpha(highlight, 0.90f * alpha), 10);
                _triBatch.AddDisc(canvasRid, botP, 4.4f * alpha, WithAlpha(wash, 0.30f * alpha), 12);
                _triBatch.AddDisc(canvasRid, botP, 2.0f * alpha, WithAlpha(highlight, 0.86f * alpha), 10);
                _triBatch.Flush(canvasRid);
                break;
            }

            default: // 0 = StarryNight (and 5 fallback): Van Gogh cobalt & gold luminous impasto sonar rings + glowing stars
            {
                NMaximalistBeastTheatreProps.DrawPerspectiveEllipticalBand(
                    this, center - fwd * 4f, fwd, perp, rx * 1.05f, ry * 1.03f, 11f,
                    -MathF.PI * 0.58f, MathF.PI * 0.58f, 28, WithAlpha(secondary, 0.22f * alpha));
                NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                    this, center, fwd, perp, rx, ry, 0f, MathF.Tau, 48,
                    secondary, primary, highlight, 2.15f, 0.92f * alpha,
                    scallopAmp: 0.024f, scallopFreq: 6f, scallopPhase: phase * 5.4f + ringIndex);
                NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                    this, center + fwd * 3f, fwd, perp, rx * 0.89f, ry * 0.89f, -MathF.PI * 0.54f, MathF.PI * 0.54f, 26,
                    wash, primary, highlight, 1.35f, 0.78f * alpha);

                Vector2 starTop = center + perp * ry;
                Vector2 starBot = center - perp * ry;
                Rid canvasRid = GetCanvasItem();
                _triBatch.Clear();
                _triBatch.AddDisc(canvasRid, starTop, 11f * alpha, WithAlpha(primary, 0.18f * alpha), 16);
                _triBatch.AddDisc(canvasRid, starBot, 9f * alpha, WithAlpha(wash, 0.18f * alpha), 14);
                _triBatch.AddFourPointStar(canvasRid, starTop, 6.6f * alpha, phase * 5.2f + ringIndex, WithAlpha(highlight, 0.94f * alpha));
                _triBatch.AddFourPointStar(canvasRid, starBot, 5.2f * alpha, -phase * 4.5f + ringIndex, WithAlpha(primary, 0.88f * alpha));
                _triBatch.Flush(canvasRid);
                break;
            }
        }
    }

    private void DrawStyleImpactRing(
        Vector2 center,
        float radius,
        Color primary,
        Color secondary,
        Color highlight,
        Color wash,
        float alpha,
        float phase)
    {
        if (alpha <= 0.005f || radius < 4f)
            return;

        Color coreC = _styleMode == 2 ? NStarryBeastVfx.StarIvory : (_styleMode == 3 ? secondary : highlight);
        if (_styleMode == 7)
        {
            // Realism: crisp 6-blade SLR shutter aperture lock ring + cool silver-slate pressure splash ring!
            float spin = phase * 0.72f;
            for (int i = 0; i <= 6; i++)
            {
                float ang = (i % 6) * (MathF.Tau / 6f) + spin;
                _realismHexPts[i] = center + new Vector2(MathF.Cos(ang) * radius, MathF.Sin(ang) * radius);
            }
            Rid canvasRid = GetCanvasItem();
            _triBatch.Clear();
            _triBatch.AddFeatheredPolyline(canvasRid, _realismHexPts, 7, 4.4f, WithAlpha(NRealismBeastTheatreProps.ShutterSlate, 0.52f * alpha), closed: true);
            _triBatch.AddFeatheredPolyline(canvasRid, _realismHexPts, 7, 2.1f, WithAlpha(primary, 0.82f * alpha), closed: true);
            _triBatch.AddFeatheredPolyline(canvasRid, _realismHexPts, 7, 1.15f, WithAlpha(highlight, 0.92f * alpha), closed: true);
            _triBatch.AddFeatheredEllipticalArc(canvasRid, center, radius * 0.80f, 1.0f, 0f, MathF.Tau, 30, WithAlpha(wash, 0.58f * alpha), 2.2f);
            for (int i = 0; i < 6; i++)
            {
                Vector2 pt = _realismHexPts[i];
                Vector2 dir = (pt - center).LengthSquared() > 1f ? (pt - center).Normalized() : Vector2.Right;
                _triBatch.AddFeatheredSegment(canvasRid, pt, pt + dir * (16f * alpha), 1.4f, WithAlpha(highlight, 0.72f * alpha));
                _triBatch.AddDisc(canvasRid, pt, 2.4f * alpha, WithAlpha(highlight, 0.88f * alpha), 10);
            }
            _triBatch.Flush(canvasRid);
            return;
        }

        if (_styleMode == 6)
        {
            Font? font = NAsciiTheatreStage.GetMonoFont();
            const string crownGlyphs = "@#%*+=-:·";
            const int slots = 24;
            for (int i = 0; i < slots; i++)
            {
                float ang = i * (MathF.Tau / slots) + phase * 1.15f;
                Vector2 pt = center + new Vector2(MathF.Cos(ang) * radius, MathF.Sin(ang) * radius);
                Color gCol = (i % 3) switch
                {
                    0 => primary,
                    1 => secondary,
                    _ => wash,
                };
                NAsciiBeastTheatreProps.DrawRotatedGlyph(
                    this, font, crownGlyphs[i % crownGlyphs.Length], pt, ang + MathF.PI * 0.5f, 17,
                    gCol, gCol.Lerp(coreC, 0.55f), 0.94f * alpha, 1.0f, 0.15f);
            }
            return;
        }

        if (_styleMode == 2)
        {
            const int sides = 8;
            Vector2[] pts = _impactOctBuf;
            for (int i = 0; i <= sides; i++)
            {
                float ang = (i % sides) * (MathF.Tau / sides) + phase * 1.1f;
                pts[i] = center + new Vector2(MathF.Cos(ang) * radius, MathF.Sin(ang) * radius);
            }

            NMaximalistBeastTheatreProps.DrawLuminousPolyline(this, pts, secondary, primary, coreC, 2.0f, 0.88f * alpha);
            NMaximalistBeastTheatreProps.DrawLuminousArc(this, center, radius * 0.78f, 0f, MathF.Tau, 32, wash, secondary, primary, 1.35f, 0.70f * alpha);
            return;
        }

        NMaximalistBeastTheatreProps.DrawLuminousArc(this, center, radius, 0f, MathF.Tau, 44, wash, primary, coreC, 1.95f, 0.88f * alpha);
        NMaximalistBeastTheatreProps.DrawLuminousArc(
            this, center, radius * 0.80f, phase * 1.4f, phase * 1.4f + MathF.Tau * 0.78f, 34,
            secondary, primary, coreC, 1.35f, 0.72f * alpha);
        NMaximalistBeastTheatreProps.DrawLuminousArc(
            this, center, radius * 0.64f, -phase * 1.8f, -phase * 1.8f + MathF.Tau * 0.65f, 26,
            wash, secondary, coreC, 1.05f, 0.58f * alpha);
    }

    private static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));
}
