using System;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace STS2_Things.Visuals;

/// <summary>
/// Hand-painted 2D gouache ranged projectile &amp; impact VFX controller for Act 1 Overgrowth
/// branch-hanging monsters (<c>ThingsHangingWorm</c>, <c>ThingsHangingCocoon</c>,
/// <c>ThingsBloodwingMoth</c>). Renders purely via <see cref="Node2D._Draw"/> using tapered
/// Bezier ribbons, crisp dark-ink contoured polygons, crescent razor blades, and deterministic
/// shard/ember scatter—zero <c>Line2D</c> nodes, zero global RNG, and automatic
/// <c>QueueFreeSafely()</c> cleanup on finish or tree exit.
/// </summary>
public partial class NHangingRangedAttackVfx : Node2D
{
    public enum RangedVfxKind
    {
        WormSilkDart,
        CocoonSilkMortar,
        BloodwingQuill,
        BloodwingRazorWave,
    }

    public const int DefaultZIndex = 6;

    private const float WormDartFlightSec = 0.14f;
    private const float WormDartTotalSec = 0.42f;

    private const float CocoonMortarFlightSec = 0.20f;
    private const float CocoonMortarTotalSec = 0.56f;

    private const float MothQuillFlightSec = 0.13f;
    private const float MothQuillTotalSec = 0.40f;

    private const float MothRazorFlightSec = 0.15f;
    private const float MothRazorTotalSec = 0.58f;

    // Hanging Worm palettes (default bark/ochre vs moss skin)
    private static readonly Color WormDefaultInk = new(0.165f, 0.122f, 0.094f, 1f);
    private static readonly Color WormDefaultChitin = new(0.427f, 0.361f, 0.286f, 1f);
    private static readonly Color WormDefaultHighlight = new(0.784f, 0.659f, 0.424f, 1f);
    private static readonly Color WormDefaultSilkMain = new(0.918f, 0.894f, 0.800f, 1f);
    private static readonly Color WormDefaultSilkSub = new(0.612f, 0.573f, 0.392f, 1f);

    private static readonly Color WormMossInk = new(0.129f, 0.149f, 0.086f, 1f);
    private static readonly Color WormMossChitin = new(0.369f, 0.392f, 0.224f, 1f);
    private static readonly Color WormMossHighlight = new(0.596f, 0.588f, 0.325f, 1f);
    private static readonly Color WormMossSilkMain = new(0.894f, 0.925f, 0.784f, 1f);
    private static readonly Color WormMossSilkSub = new(0.498f, 0.502f, 0.286f, 1f);

    private static readonly Color WormFangIvory = new(0.949f, 0.922f, 0.843f, 1f);
    private static readonly Color WormBiteSpark = new(0.835f, 0.285f, 0.210f, 1f);

    // Hanging Cocoon palette
    private static readonly Color CocoonInk = new(0.141f, 0.141f, 0.110f, 1f);
    private static readonly Color CocoonShellMid = new(0.365f, 0.369f, 0.298f, 1f);
    private static readonly Color CocoonShellLight = new(0.545f, 0.541f, 0.412f, 1f);
    private static readonly Color CocoonSilkIvory = new(0.890f, 0.863f, 0.745f, 1f);
    private static readonly Color CocoonCoreDark = new(0.545f, 0.145f, 0.137f, 1f);
    private static readonly Color CocoonCoreFlare = new(0.865f, 0.255f, 0.195f, 1f);
    private static readonly Color CocoonCoreHot = new(0.972f, 0.804f, 0.663f, 1f);

    // Bloodwing Moth palette
    private static readonly Color MothInk = new(0.165f, 0.055f, 0.071f, 1f);
    private static readonly Color MothBurgundy = new(0.467f, 0.114f, 0.153f, 1f);
    private static readonly Color MothCrimson = new(0.745f, 0.192f, 0.235f, 1f);
    private static readonly Color MothBrightSlash = new(0.882f, 0.245f, 0.205f, 1f);
    private static readonly Color MothDustyMauve = new(0.725f, 0.490f, 0.529f, 1f);
    private static readonly Color MothPaleIvory = new(0.965f, 0.925f, 0.871f, 1f);
    private static readonly Color MothCoralFlash = new(0.961f, 0.561f, 0.451f, 1f);

    private RangedVfxKind _kind;
    private Vector2 _origin;
    private Vector2 _control;
    private Vector2 _target;
    private bool _isMoss;
    private int _shotIndex;
    private float _flightDuration;
    private float _totalDuration;
    private float _elapsed;
    private float _timeScale = 1f;
    private float? _deterministicElapsed;

    public RangedVfxKind Kind => _kind;
    public Vector2 OriginLocal => _origin;
    public Vector2 TargetLocal => _target;
    public float FlightDuration => _flightDuration;
    public float TotalDuration => _totalDuration;
    public float Elapsed => _deterministicElapsed ?? _elapsed;
    public bool IsFinished => Elapsed >= _totalDuration;

    public static NHangingRangedAttackVfx? SpawnWormSilkDart(
        Node parent,
        Vector2 origin,
        Vector2 target,
        bool isMoss)
    {
        if (!CanSpawnInParent(parent, origin, target, out float defaultTimeScale))
            return null;

        Vector2 localOrigin = ToParentLocal(parent, origin);
        Vector2 localTarget = ToParentLocal(parent, target);
        EnsureDistinctEndpoints(ref localOrigin, ref localTarget);

        Vector2 dir = (localTarget - localOrigin).Normalized();
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 control = (localOrigin + localTarget) * 0.5f + perp * -20f;

        return AttachToParent(parent, new NHangingRangedAttackVfx
        {
            _kind = RangedVfxKind.WormSilkDart,
            _origin = localOrigin,
            _control = control,
            _target = localTarget,
            _isMoss = isMoss,
            _flightDuration = WormDartFlightSec,
            _totalDuration = WormDartTotalSec,
            _timeScale = defaultTimeScale,
        });
    }

    public static NHangingRangedAttackVfx? SpawnCocoonSilkMortar(
        Node parent,
        Vector2 origin,
        Vector2 target)
    {
        if (!CanSpawnInParent(parent, origin, target, out float defaultTimeScale))
            return null;

        Vector2 localOrigin = ToParentLocal(parent, origin);
        Vector2 localTarget = ToParentLocal(parent, target);
        EnsureDistinctEndpoints(ref localOrigin, ref localTarget);

        Vector2 control = (localOrigin + localTarget) * 0.5f + new Vector2(0f, -128f);

        return AttachToParent(parent, new NHangingRangedAttackVfx
        {
            _kind = RangedVfxKind.CocoonSilkMortar,
            _origin = localOrigin,
            _control = control,
            _target = localTarget,
            _flightDuration = CocoonMortarFlightSec,
            _totalDuration = CocoonMortarTotalSec,
            _timeScale = defaultTimeScale,
        });
    }

    public static NHangingRangedAttackVfx? SpawnBloodwingQuill(
        Node parent,
        Vector2 origin,
        Vector2 target,
        int shotIndex)
    {
        if (!CanSpawnInParent(parent, origin, target, out float defaultTimeScale))
            return null;

        int clampedIdx = Math.Clamp(shotIndex, 0, 2);
        Vector2 localOrigin = ToParentLocal(parent, origin);
        Vector2 localTarget = ToParentLocal(parent, target) + (clampedIdx switch
        {
            0 => new Vector2(-10f, -14f),
            1 => new Vector2(8f, 8f),
            _ => new Vector2(-4f, -2f),
        });
        EnsureDistinctEndpoints(ref localOrigin, ref localTarget);

        Vector2 dir = (localTarget - localOrigin).Normalized();
        Vector2 perp = new(-dir.Y, dir.X);
        float bow = clampedIdx switch
        {
            0 => -34f,
            1 => 18f,
            _ => -48f,
        };
        Vector2 control = (localOrigin + localTarget) * 0.5f + perp * bow;

        return AttachToParent(parent, new NHangingRangedAttackVfx
        {
            _kind = RangedVfxKind.BloodwingQuill,
            _origin = localOrigin,
            _control = control,
            _target = localTarget,
            _shotIndex = clampedIdx,
            _flightDuration = MothQuillFlightSec,
            _totalDuration = MothQuillTotalSec,
            _timeScale = defaultTimeScale,
        });
    }

    public static NHangingRangedAttackVfx? SpawnBloodwingRazorWave(
        Node parent,
        Vector2 origin,
        Vector2 target)
    {
        if (!CanSpawnInParent(parent, origin, target, out float defaultTimeScale))
            return null;

        Vector2 localOrigin = ToParentLocal(parent, origin);
        Vector2 localTarget = ToParentLocal(parent, target);
        EnsureDistinctEndpoints(ref localOrigin, ref localTarget);

        Vector2 control = (localOrigin + localTarget) * 0.5f + new Vector2(-24f, -44f);

        return AttachToParent(parent, new NHangingRangedAttackVfx
        {
            _kind = RangedVfxKind.BloodwingRazorWave,
            _origin = localOrigin,
            _control = control,
            _target = localTarget,
            _flightDuration = MothRazorFlightSec,
            _totalDuration = MothRazorTotalSec,
            _timeScale = defaultTimeScale,
        });
    }

    public void SetTimeScale(float timeScale)
    {
        _timeScale = float.IsFinite(timeScale) ? MathF.Max(0.1f, timeScale) : 1f;
    }

    public void AdvanceInitialElapsed(float initialElapsedSec)
    {
        if (!float.IsFinite(initialElapsedSec) || initialElapsedSec <= 0f)
            return;

        _elapsed = Math.Clamp(initialElapsedSec, 0f, _totalDuration * 0.99f);
        if (_deterministicElapsed.HasValue)
            _deterministicElapsed = _elapsed;
        QueueRedraw();
    }

    public void SetDeterministicElapsed(float? elapsedSec)
    {
        _deterministicElapsed = elapsedSec.HasValue
            ? Math.Clamp(elapsedSec.Value, 0f, _totalDuration)
            : null;
        QueueRedraw();
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicElapsed = progress01.HasValue
            ? Math.Clamp(progress01.Value, 0f, 1f) * _totalDuration
            : null;
        QueueRedraw();
    }

    public bool StepDeterministic(float dt)
    {
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree())
            return false;

        float current = _deterministicElapsed ?? _elapsed;
        float next = current + MathF.Max(0f, dt) * _timeScale;
        if (next >= _totalDuration)
        {
            _deterministicElapsed = _totalDuration;
            this.QueueFreeSafely();
            return false;
        }

        _deterministicElapsed = next;
        QueueRedraw();
        return true;
    }

    public Vector2 EvaluateCurrentProjectilePosition()
    {
        float t = Elapsed;
        float rawU = Math.Clamp(t / MathF.Max(0.001f, _flightDuration), 0f, 1f);
        float u = _kind switch
        {
            RangedVfxKind.CocoonSilkMortar => 1f - MathF.Pow(1f - rawU, 1.25f),
            RangedVfxKind.BloodwingRazorWave => 1f - MathF.Pow(1f - rawU, 1.45f),
            _ => 1f - MathF.Pow(1f - rawU, 1.55f),
        };
        return QuadBezier(_origin, _control, _target, u);
    }

    public override void _Process(double delta)
    {
        if (!IsInsideTree() || _deterministicElapsed.HasValue)
            return;

        float dt = Math.Clamp((float)delta, 0f, 0.05f) * _timeScale;
        _elapsed += dt;
        if (_elapsed >= _totalDuration)
        {
            this.QueueFreeSafely();
            return;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float t = Elapsed;
        if (t < 0f || t >= _totalDuration)
            return;

        switch (_kind)
        {
            case RangedVfxKind.WormSilkDart:
                DrawWormSilkDart(t);
                break;
            case RangedVfxKind.CocoonSilkMortar:
                DrawCocoonSilkMortar(t);
                break;
            case RangedVfxKind.BloodwingQuill:
                DrawBloodwingQuill(t);
                break;
            case RangedVfxKind.BloodwingRazorWave:
                DrawBloodwingRazorWave(t);
                break;
        }
    }

    private void DrawWormSilkDart(float t)
    {
        Color ink = _isMoss ? WormMossInk : WormDefaultInk;
        Color chitin = _isMoss ? WormMossChitin : WormDefaultChitin;
        Color highlight = _isMoss ? WormMossHighlight : WormDefaultHighlight;
        Color silkMain = _isMoss ? WormMossSilkMain : WormDefaultSilkMain;
        Color silkSub = _isMoss ? WormMossSilkSub : WormDefaultSilkSub;

        // 1. Brief silk-spit snap at worm mouth (fades briskly so no detached trail artifact lingers)
        if (t <= 0.068f)
        {
            float mp = t / 0.068f;
            float mFade = MathF.Sin(mp * MathF.PI);
            Vector2 launchFwd = (_control - _origin).Normalized();
            Vector2 launchPerp = new(-launchFwd.Y, launchFwd.X);
            DrawSlashWedge(_origin + launchFwd * 6f, launchFwd, 34f * (0.5f + 0.55f * mp), 9.0f * mFade, ink, silkSub, silkMain, 0.88f * mFade);

            for (int i = 0; i < 4; i++)
            {
                float side = (i - 1.5f) * 0.28f;
                Vector2 d = (launchFwd + launchPerp * side).Normalized();
                Vector2 p = _origin + d * (10f + mp * 30f);
                DrawAngularShard(p, d.Angle(), 4.8f * mFade, 2.4f * mFade, WithAlpha(silkMain, 0.88f * mFade), WithAlpha(ink, 0.82f * mFade));
            }
        }

        // 2. High-velocity fang-needle & crisp comet-length braided pale-silk wake
        float rawU = Math.Clamp(t / _flightDuration, 0f, 1f);
        float headU = 1f - MathF.Pow(1f - rawU, 1.55f);
        float tailU = Math.Clamp((t - 0.025f) / (_flightDuration * 1.05f), 0f, 1f);
        tailU = MathF.Max(tailU * tailU, headU - 0.38f);
        tailU = Math.Clamp(tailU, 0f, headU);

        float flightAlpha = t <= _flightDuration
            ? 1f
            : 1f - SmoothStep((t - _flightDuration) / 0.075f);

        if (flightAlpha > 0.01f && headU - tailU > 0.02f)
        {
            DrawTaperedBezierRibbon(
                _origin, _control, _target,
                tailU, headU,
                13.5f * flightAlpha, 0f, 3.6f, 18f, t * 28f,
                WithAlpha(ink, 0.62f * flightAlpha));
            DrawTaperedBezierRibbon(
                _origin, _control, _target,
                tailU, headU,
                10.2f * flightAlpha, 0f, 3.6f, 18f, t * 28f,
                WithAlpha(silkSub, 0.84f * flightAlpha));
            DrawTaperedBezierRibbon(
                _origin, _control, _target,
                MathF.Max(tailU, headU - 0.28f), headU,
                5.8f * flightAlpha, 0f, -2.6f, 24f, t * 34f + 1.2f,
                WithAlpha(silkMain, 0.96f * flightAlpha));
        }

        if (t <= _flightDuration + 0.015f)
        {
            Vector2 pos = QuadBezier(_origin, _control, _target, headU);
            Vector2 fwd = QuadBezierTangent(_origin, _control, _target, headU);
            Vector2 perp = new(-fwd.Y, fwd.X);
            float headAlpha = t <= _flightDuration ? 1f : 1f - (t - _flightDuration) / 0.015f;

            // Bold ~1.20x barbed chitin fang-needle (strictly star-convex fan around pos for crisp 540p/1080p readability)
            Vector2[] outerBlade =
            [
                pos + fwd * 29f,
                pos + fwd * 4f + perp * 9.2f,
                pos - fwd * 17f + perp * 14.0f,
                pos - fwd * 9.5f + perp * 4.2f,
                pos - fwd * 26f,
                pos - fwd * 9.5f - perp * 4.2f,
                pos - fwd * 17f - perp * 14.0f,
                pos + fwd * 4f - perp * 9.2f,
            ];
            DrawConvexFan(pos, outerBlade, WithAlpha(ink, headAlpha));

            Vector2[] innerBlade =
            [
                pos + fwd * 24.5f,
                pos + fwd * 2.5f + perp * 6.4f,
                pos - fwd * 13.5f + perp * 10.2f,
                pos - fwd * 7.2f + perp * 2.6f,
                pos - fwd * 20.5f,
                pos - fwd * 7.2f - perp * 2.6f,
                pos - fwd * 13.5f - perp * 10.2f,
                pos + fwd * 2.5f - perp * 6.4f,
            ];
            DrawConvexFan(pos, innerBlade, WithAlpha(chitin, headAlpha));

            // Matte gouache lit upper facet on chitin barb
            DrawSafeQuad(
                pos + fwd * 23f,
                pos + fwd * 2.5f + perp * 5.8f,
                pos - fwd * 12f + perp * 9.0f,
                pos - fwd * 6.5f + perp * 2.2f,
                WithAlpha(highlight, 0.78f * headAlpha));

            // Sharp ivory fang spine
            DrawSafeQuad(
                pos + fwd * 25.5f,
                pos + fwd * 1.5f + perp * 3.4f,
                pos - fwd * 13.5f,
                pos + fwd * 1.5f - perp * 3.4f,
                WithAlpha(WormFangIvory, 0.97f * headAlpha));

            // Wrapped pale silk collar band near barb rear (with dark ink framing)
            DrawSafeQuad(
                pos - fwd * 3.8f + perp * 8.6f,
                pos - fwd * 11.4f + perp * 9.8f,
                pos - fwd * 11.4f - perp * 9.8f,
                pos - fwd * 3.8f - perp * 8.6f,
                WithAlpha(ink, 0.90f * headAlpha));
            DrawSafeQuad(
                pos - fwd * 4.8f + perp * 7.5f,
                pos - fwd * 10.4f + perp * 8.6f,
                pos - fwd * 10.4f - perp * 8.6f,
                pos - fwd * 4.8f - perp * 7.5f,
                WithAlpha(silkMain, 0.97f * headAlpha));
        }

        // 3. Impact detonation: crisp mandible X-bite slash, torn silk burst & chitin shards
        if (t >= _flightDuration)
        {
            float ip = Math.Clamp((t - _flightDuration) / (_totalDuration - _flightDuration), 0f, 1f);
            float iEase = 1f - MathF.Pow(1f - ip, 2.5f);
            float iFade = 1f - SmoothStep((ip - 0.35f) / 0.65f);

            // Clamping mandible X-bite slash wedges
            if (ip <= 0.66f)
            {
                float biteU = ip / 0.66f;
                float biteFade = 1f - SmoothStep((biteU - 0.25f) / 0.75f);
                float biteLen = Mathf.Lerp(48f, 104f, 1f - MathF.Pow(1f - biteU, 2.2f));
                float biteThick = Mathf.Lerp(17.5f, 3.6f, biteU);
                Vector2 dirA = new Vector2(-0.86f, 0.51f).Normalized();
                Vector2 dirB = new Vector2(-0.82f, -0.57f).Normalized();
                DrawSlashWedge(_target + new Vector2(0f, -10f), dirA, biteLen, biteThick, ink, WormBiteSpark, WormFangIvory, biteFade);
                DrawSlashWedge(_target + new Vector2(0f, 10f), dirB, biteLen, biteThick, ink, highlight, WormFangIvory, biteFade);

                // Sharp ink-framed diamond core spark
                if (biteU <= 0.46f)
                {
                    float coreFade = 1f - biteU / 0.46f;
                    DrawFourPointDiamond(_target, Mathf.Lerp(35f, 11f, biteU / 0.46f), 0.38f, WithAlpha(WormBiteSpark, 0.94f * coreFade), WithAlpha(ink, 0.88f * coreFade));
                    DrawFourPointDiamond(_target, Mathf.Lerp(21f, 6f, biteU / 0.46f), 0.38f, WithAlpha(WormFangIvory, coreFade));
                }
            }

            // Torn curling silk bursts (ink-backed for Overgrowth contrast)
            for (int s = 0; s < 5; s++)
            {
                float baseAng = -2.2f + s * 0.95f + MathF.Sin(s * 2.1f) * 0.2f;
                float reach = Mathf.Lerp(20f, 82f + (s % 2) * 24f, iEase);
                Vector2 dir = new(MathF.Cos(baseAng), MathF.Sin(baseAng));
                Vector2 perp = new(-dir.Y, dir.X);
                Vector2 p0 = _target + dir * (reach * 0.18f);
                Vector2 p2 = _target + dir * reach + new Vector2(0f, ip * ip * 20f);
                Vector2 p1 = (p0 + p2) * 0.5f + perp * ((s % 2 == 0 ? 1f : -1f) * 24f * (0.4f + ip));
                Color strandCol = s % 2 == 0 ? silkMain : silkSub;
                DrawTaperedBezierRibbon(p0, p1, p2, 0.04f, 0.96f, 7.2f * iFade, 0f, 0f, 0f, 0f, WithAlpha(ink, 0.62f * iFade), steps: 8);
                DrawTaperedBezierRibbon(p0, p1, p2, 0.06f, 0.94f, 4.8f * iFade, 0f, 0f, 0f, 0f, WithAlpha(strandCol, 0.92f * iFade), steps: 8);
            }

            // Brief chitin shard scatter
            for (int k = 0; k < 7; k++)
            {
                float fi = k;
                float ang = -2.6f + (fi / 6f) * 3.4f + MathF.Sin(fi * 3.3f) * 0.25f;
                float speed = 140f + (k % 3) * 65f;
                Vector2 pos = _target + new Vector2(MathF.Cos(ang) * speed * ip, MathF.Sin(ang) * speed * ip + 290f * ip * ip);
                float rx = (6.0f + (k % 3) * 2.2f) * iFade;
                float ry = rx * 0.60f;
                Color fill = k % 3 == 0 ? highlight : chitin;
                DrawAngularShard(pos, ang + ip * (k % 2 == 0 ? 8f : -8f), rx, ry, WithAlpha(fill, 0.95f * iFade), WithAlpha(ink, 0.92f * iFade));
            }
        }
    }

    private void DrawCocoonSilkMortar(float t)
    {
        // 1. Weighty muzzle aperture web-snap burst at core_orb
        if (t <= 0.105f)
        {
            float mp = t / 0.105f;
            float mFade = MathF.Sin(mp * MathF.PI);
            float burstR = Mathf.Lerp(22f, 52f, mp);
            DrawJaggedBurstPoly(_origin, burstR + 6f, 0.2f + mp * 1.1f, 6, WithAlpha(CocoonInk, 0.84f * mFade));
            DrawJaggedBurstPoly(_origin, burstR * 0.88f, 0.2f + mp * 1.1f, 6, WithAlpha(CocoonCoreDark, 0.92f * mFade));
            DrawFourPointDiamond(_origin, burstR * 0.90f, 0.2f + mp * 1.4f, WithAlpha(CocoonCoreFlare, 0.94f * mFade));
            DrawFourPointDiamond(_origin, burstR * 0.52f, 0.2f + mp * 1.4f, WithAlpha(CocoonCoreHot, 0.96f * mFade));
            for (int w = 0; w < 5; w++)
            {
                float ang = 1.75f + w * 0.58f;
                Vector2 d = new(MathF.Cos(ang), MathF.Sin(ang));
                Vector2 mid = _origin + d * (20f + 14f * mp) + new Vector2(0f, -9f);
                Vector2 end = _origin + d * (40f + 30f * mp);
                DrawTaperedBezierRibbon(_origin, mid, end, 0f, 1f, 6.4f * mFade, 0f, 0f, 0f, 0f, WithAlpha(CocoonInk, 0.62f * mFade), steps: 6);
                DrawTaperedBezierRibbon(_origin, mid, end, 0.04f, 0.96f, 4.0f * mFade, 0f, 0f, 0f, 0f, WithAlpha(CocoonSilkIvory, 0.90f * mFade), steps: 6);
            }
        }

        // 2. Ballistic flight & dense comet-length swirling ink-framed silk wake
        float rawU = Math.Clamp(t / _flightDuration, 0f, 1f);
        float headU = 1f - MathF.Pow(1f - rawU, 1.25f);
        float tailU = Math.Clamp((t - 0.035f) / (_flightDuration * 1.05f), 0f, 1f);
        tailU = MathF.Max(tailU * tailU, headU - 0.48f);
        tailU = Math.Clamp(tailU, 0f, headU);

        float trailAlpha = t <= _flightDuration
            ? 1f
            : 1f - SmoothStep((t - _flightDuration) / 0.10f);

        if (trailAlpha > 0.01f && headU - tailU > 0.02f)
        {
            DrawTaperedBezierRibbon(
                _origin, _control, _target,
                tailU, headU,
                22.0f * trailAlpha, 0f, 7.5f, 16f, t * 22f,
                WithAlpha(CocoonInk, 0.62f * trailAlpha));
            DrawTaperedBezierRibbon(
                _origin, _control, _target,
                tailU, headU,
                17.8f * trailAlpha, 0f, 7.5f, 16f, t * 22f,
                WithAlpha(CocoonShellLight, 0.86f * trailAlpha));
            DrawTaperedBezierRibbon(
                _origin, _control, _target,
                MathF.Max(tailU, headU - 0.36f), headU,
                9.8f * trailAlpha, 0f, -6.5f, 20f, t * 26f + 1.5f,
                WithAlpha(CocoonSilkIvory, 0.94f * trailAlpha));
            DrawTaperedBezierRibbon(
                _origin, _control, _target,
                MathF.Max(tailU, headU - 0.26f), headU,
                5.0f * trailAlpha, 0f, 3.5f, 24f, t * 30f,
                WithAlpha(CocoonCoreFlare, 0.84f * trailAlpha));
        }

        if (t <= _flightDuration + 0.015f)
        {
            Vector2 pos = QuadBezier(_origin, _control, _target, headU);
            float headAlpha = t <= _flightDuration ? 1f : 1f - (t - _flightDuration) / 0.015f;
            float spin = t * 24f;

            // Heavy ~1.18x spinning 4-barb olive cocoon mortar pod with fissured glowing crimson pupal core
            for (int b = 0; b < 4; b++)
            {
                float bAng = spin + b * (MathF.PI * 0.5f);
                Vector2 dir = new(MathF.Cos(bAng), MathF.Sin(bAng));
                Vector2 perp = new(-dir.Y, dir.X);
                DrawSafeTriangle(
                    pos + dir * 38.5f,
                    pos + dir * 16f + perp * 9.5f,
                    pos + dir * 11f - perp * 9.5f,
                    WithAlpha(CocoonInk, headAlpha));
                DrawSafeTriangle(
                    pos + dir * 33.5f,
                    pos + dir * 16f + perp * 6.0f,
                    pos + dir * 12f - perp * 6.0f,
                    WithAlpha(CocoonShellLight, headAlpha));
            }

            DrawAngularShard(pos, spin, 26.5f, 22.0f, WithAlpha(CocoonShellMid, headAlpha), WithAlpha(CocoonInk, headAlpha), vertices: 7);

            // Wrapped pale silk band across the heavy carapace
            Vector2 bandDir = new(MathF.Cos(spin + 0.55f), MathF.Sin(spin + 0.55f));
            Vector2 bandPerp = new(-bandDir.Y, bandDir.X);
            DrawSafeQuad(
                pos + bandDir * 19f + bandPerp * 3.8f,
                pos - bandDir * 19f + bandPerp * 2.8f,
                pos - bandDir * 19f - bandPerp * 3.2f,
                pos + bandDir * 19f - bandPerp * 2.6f,
                WithAlpha(CocoonSilkIvory, 0.86f * headAlpha));

            DrawAngularShard(pos, spin + 0.4f, 14.5f, 11.2f, WithAlpha(CocoonCoreDark, headAlpha), WithAlpha(CocoonInk, headAlpha), vertices: 6);
            DrawAngularShard(pos, spin - 0.3f, 9.2f, 6.4f, WithAlpha(CocoonCoreFlare, headAlpha), WithAlpha(CocoonCoreDark, headAlpha), vertices: 5);
            DrawFourPointDiamond(pos, 9.0f, spin, WithAlpha(CocoonCoreHot, 0.96f * headAlpha));
        }

        // 3. Impact detonation: weighty crimson inner-core eruption, fractured web-ring & fiber shreds
        if (t >= _flightDuration)
        {
            float ip = Math.Clamp((t - _flightDuration) / (_totalDuration - _flightDuration), 0f, 1f);
            float iEase = 1f - MathF.Pow(1f - ip, 2.3f);
            float iFade = 1f - SmoothStep((ip - 0.36f) / 0.64f);

            // Weighty jagged crimson inner-core eruption star (peaking crisply right on detonation)
            if (ip <= 0.62f)
            {
                float fp = ip / 0.62f;
                float flashFade = 1f - SmoothStep((fp - 0.18f) / 0.82f);
                float flashR = Mathf.Lerp(34f, 102f, 1f - MathF.Pow(1f - fp, 2.6f));
                DrawJaggedBurstPoly(_target, flashR + 5f, 0.25f, 7, WithAlpha(CocoonInk, 0.88f * flashFade));
                DrawJaggedBurstPoly(_target, flashR * 0.90f, 0.25f, 7, WithAlpha(CocoonCoreDark, 0.95f * flashFade));
                DrawJaggedBurstPoly(_target, flashR * 0.70f, 0.45f, 6, WithAlpha(CocoonCoreFlare, 0.96f * flashFade));
                DrawJaggedBurstPoly(_target, flashR * 0.44f, 0.65f, 5, WithAlpha(CocoonCoreHot, flashFade));
            }

            // Fractured expanding silk web-ring segments + snapped anchor spokes
            float webRadius = Mathf.Lerp(30f, 138f, iEase);
            float webFade = 1f - SmoothStep((ip - 0.28f) / 0.72f);
            const int webSegments = 8;
            for (int w = 0; w < webSegments; w++)
            {
                float a0 = w * (MathF.Tau / webSegments) + 0.14f;
                float a1 = a0 + (MathF.Tau / webSegments) * 0.68f;
                float rJitter = webRadius * (0.90f + 0.16f * MathF.Sin(w * 2.3f));
                Vector2 p0 = _target + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * rJitter;
                Vector2 p2 = _target + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * rJitter;
                Vector2 p1 = _target + new Vector2(MathF.Cos((a0 + a1) * 0.5f), MathF.Sin((a0 + a1) * 0.5f)) * (rJitter * 0.84f);
                DrawTaperedBezierRibbon(p0, p1, p2, 0f, 1f, 8.6f * webFade, 0f, 0f, 0f, 0f, WithAlpha(CocoonInk, 0.82f * webFade), steps: 6);
                DrawTaperedBezierRibbon(p0, p1, p2, 0.04f, 0.96f, 5.2f * webFade, 0f, 0f, 0f, 0f, WithAlpha(CocoonSilkIvory, 0.95f * webFade), steps: 6);

                // Radial snapped web spoke
                Vector2 spokeStart = _target + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * (rJitter * 0.40f);
                DrawTaperedBezierRibbon(spokeStart, (spokeStart + p0) * 0.5f, p0, 0f, 1f, 5.2f * webFade, 0f, 0f, 0f, 0f, WithAlpha(CocoonInk, 0.68f * webFade), steps: 5);
                DrawTaperedBezierRibbon(spokeStart, (spokeStart + p0) * 0.5f, p0, 0.04f, 0.96f, 3.2f * webFade, 0f, 0f, 0f, 0f, WithAlpha(CocoonShellLight, 0.88f * webFade), steps: 5);
            }

            // Trailing fiber shreds & crimson droplets
            for (int k = 0; k < 10; k++)
            {
                float fi = k;
                float ang = fi * (MathF.Tau / 10f) + MathF.Sin(fi * 1.9f) * 0.25f;
                float speed = 160f + (k % 4) * 60f;
                Vector2 pos = _target + new Vector2(MathF.Cos(ang) * speed * ip, MathF.Sin(ang) * speed * ip + 340f * ip * ip);
                bool isCore = k % 3 == 0;
                Color fill = isCore ? CocoonCoreFlare : (k % 2 == 0 ? CocoonSilkIvory : CocoonShellLight);
                Color rim = isCore ? CocoonCoreDark : CocoonInk;
                float rx = (7.2f + (k % 3) * 2.4f) * iFade;
                DrawAngularShard(pos, ang + ip * 11f, rx, rx * 0.56f, WithAlpha(fill, 0.95f * iFade), WithAlpha(rim, 0.94f * iFade));
            }
        }
    }

    private void DrawBloodwingQuill(float t)
    {
        // 0. Crisp muzzle snap spark at moth crest/chin
        if (t <= 0.065f)
        {
            float mp = t / 0.065f;
            float mFade = MathF.Sin(mp * MathF.PI);
            Vector2 launchFwd = (_control - _origin).Normalized();
            DrawSlashWedge(_origin + launchFwd * 8f, launchFwd, 34f * (0.5f + 0.55f * mp), 9.0f * mFade, MothInk, MothCrimson, MothPaleIvory, 0.88f * mFade);
        }

        // 1. Dark-ink framed comet-length dusty-mauve wake & bold swept bloodwing quill dart
        float rawU = Math.Clamp(t / _flightDuration, 0f, 1f);
        float headU = 1f - MathF.Pow(1f - rawU, 1.6f);
        float tailU = Math.Clamp((t - 0.02f) / (_flightDuration * 1.05f), 0f, 1f);
        tailU = MathF.Max(tailU * tailU, headU - 0.38f);
        tailU = Math.Clamp(tailU, 0f, headU);

        float trailAlpha = t <= _flightDuration
            ? 1f
            : 1f - SmoothStep((t - _flightDuration) / 0.075f);

        if (trailAlpha > 0.01f && headU - tailU > 0.02f)
        {
            DrawTaperedBezierRibbon(
                _origin, _control, _target,
                tailU, headU,
                15.0f * trailAlpha, 0f, 1.8f, 14f, t * 24f,
                WithAlpha(MothInk, 0.64f * trailAlpha));
            DrawTaperedBezierRibbon(
                _origin, _control, _target,
                tailU, headU,
                11.8f * trailAlpha, 0f, 1.8f, 14f, t * 24f,
                WithAlpha(MothDustyMauve, 0.86f * trailAlpha));
            DrawTaperedBezierRibbon(
                _origin, _control, _target,
                MathF.Max(tailU, headU - 0.26f), headU,
                6.0f * trailAlpha, 0f, 0f, 0f, 0f,
                WithAlpha(MothCrimson, 0.95f * trailAlpha));
        }

        if (t <= _flightDuration + 0.015f)
        {
            Vector2 pos = QuadBezier(_origin, _control, _target, headU);
            Vector2 fwd = QuadBezierTangent(_origin, _control, _target, headU);
            Vector2 perp = new(-fwd.Y, fwd.X);
            float headAlpha = t <= _flightDuration ? 1f : 1f - (t - _flightDuration) / 0.015f;

            // Dark matte feather silhouette + 2-tone gouache swept vane + pale ivory quill rib
            Vector2[] outerQuill =
            [
                pos + fwd * 31f,
                pos + fwd * 6f + perp * 9.0f,
                pos - fwd * 20f + perp * 13.2f,
                pos - fwd * 13f + perp * 2.8f,
                pos - fwd * 29f,
                pos - fwd * 15f - perp * 5.8f,
                pos - fwd * 2f - perp * 7.2f,
            ];
            DrawConvexFan(pos, outerQuill, WithAlpha(MothInk, headAlpha));

            Vector2[] innerQuill =
            [
                pos + fwd * 26.5f,
                pos + fwd * 4.5f + perp * 6.2f,
                pos - fwd * 17f + perp * 9.8f,
                pos - fwd * 11f + perp * 1.6f,
                pos - fwd * 23.5f,
                pos - fwd * 13f - perp * 3.6f,
                pos - fwd * 2f - perp * 4.6f,
            ];
            DrawConvexFan(pos, innerQuill, WithAlpha(MothCrimson, headAlpha));

            // Deep burgundy lower-vane gouache shade
            DrawSafeQuad(
                pos + fwd * 24f,
                pos - fwd * 2f - perp * 4.2f,
                pos - fwd * 13f - perp * 3.2f,
                pos - fwd * 22f,
                WithAlpha(MothBurgundy, 0.85f * headAlpha));

            DrawSafeQuad(
                pos + fwd * 28.5f,
                pos + fwd * 2.2f + perp * 2.5f,
                pos - fwd * 21.5f,
                pos + fwd * 2.2f - perp * 2.5f,
                WithAlpha(MothPaleIvory, 0.97f * headAlpha));
        }

        // 2. Crisp diagonal crimson hit slash + fluttering wing-barb embers
        if (t >= _flightDuration)
        {
            float ip = Math.Clamp((t - _flightDuration) / (_totalDuration - _flightDuration), 0f, 1f);
            float iFade = 1f - SmoothStep((ip - 0.34f) / 0.66f);

            if (ip <= 0.68f)
            {
                float sp = ip / 0.68f;
                float sFade = 1f - SmoothStep((sp - 0.22f) / 0.78f);
                float slashAngle = _shotIndex switch
                {
                    0 => -0.52f,
                    1 => 0.58f,
                    _ => -0.24f,
                };
                Vector2 slashDir = new(MathF.Cos(slashAngle), MathF.Sin(slashAngle));
                float slashLen = Mathf.Lerp(58f, 134f, 1f - MathF.Pow(1f - sp, 2.3f));
                float slashThick = Mathf.Lerp(19.5f, 3.8f, sp);
                DrawSlashWedge(_target, slashDir, slashLen, slashThick, MothInk, MothBrightSlash, MothPaleIvory, sFade);

                if (sp <= 0.38f)
                {
                    float coreFade = 1f - sp / 0.38f;
                    DrawFourPointDiamond(_target, Mathf.Lerp(30f, 9f, sp / 0.38f), slashAngle, WithAlpha(MothCoralFlash, 0.92f * coreFade), WithAlpha(MothInk, 0.88f * coreFade));
                    DrawFourPointDiamond(_target, Mathf.Lerp(17f, 4f, sp / 0.38f), slashAngle, WithAlpha(MothPaleIvory, coreFade));
                }
            }

            // Fluttering wing-barb embers
            for (int k = 0; k < 7; k++)
            {
                float fi = k;
                float ang = -2.5f + (fi / 6f) * 3.8f + MathF.Sin(fi * 2.4f + _shotIndex) * 0.3f;
                float speed = 135f + (k % 3) * 62f;
                float flutter = MathF.Sin(ip * 18f + fi * 1.4f) * 8f * ip;
                Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                Vector2 perp = new(-dir.Y, dir.X);
                Vector2 pos = _target + dir * (speed * ip) + perp * flutter + new Vector2(0f, 140f * ip * ip);
                Color fill = k % 3 == 0 ? MothBrightSlash : (k % 2 == 0 ? MothDustyMauve : MothCrimson);
                DrawFeatherBarb(pos, ang + ip * (k % 2 == 0 ? 6.5f : -6.5f), (9.5f + (k % 3) * 2.6f) * iFade, WithAlpha(fill, 0.95f * iFade), WithAlpha(MothInk, 0.92f * iFade));
            }
        }
    }

    private void DrawBloodwingRazorWave(float t)
    {
        Vector2 launchFwd = QuadBezierTangent(_origin, _control, _target, 0f);
        float launchAng = launchFwd.Angle();

        // 1. Brisk muzzle wing-shear release arc off razor_l_tip (clears quickly before wave crosses mid-arena)
        if (t <= 0.078f)
        {
            float mp = t / 0.078f;
            float mFade = MathF.Sin(mp * MathF.PI);
            DrawCrescentArc(
                _origin + launchFwd * 10f,
                Mathf.Lerp(34f, 62f, mp),
                launchAng - 0.95f,
                launchAng + 0.95f,
                16f * mFade,
                MothInk,
                MothCrimson,
                MothPaleIvory,
                0.88f * mFade,
                MothBurgundy);
        }

        // 2. Flagship wide spinning twin crimson-and-ivory crescent razor scythe wave!
        // Swoops diagonally from razor_l_tip straight into Ironclad's chest at t = 0.15s, slicing through to 0.23s.
        float flyEnd = _flightDuration + 0.08f;
        if (t <= flyEnd)
        {
            float rawU = t / _flightDuration;
            float u = rawU <= 1f
                ? 1f - MathF.Pow(1f - rawU, 1.45f)
                : 1f + (rawU - 1f) * 0.24f;
            Vector2 pos = QuadBezierUnclamped(_origin, _control, _target, u);
            Vector2 fwd = QuadBezierTangent(_origin, _control, _target, Math.Clamp(u, 0f, 1f));
            float travelAngle = fwd.Angle();
            float bladeAlpha = t <= _flightDuration
                ? 1f
                : 1f - SmoothStep((t - _flightDuration) / 0.08f);

            // Organic tapered crescent-horn slipstream wakes & fluttering crimson feather barbs (no stiff railway bars!)
            float baseTailU = Math.Clamp((t - 0.015f) / (_flightDuration * 1.05f), 0f, 1f);
            float headU = Math.Clamp(u, 0f, 1f);
            float hornTailU = Math.Clamp(MathF.Max(baseTailU * baseTailU, headU - 0.30f), 0f, headU);
            float coreTailU = Math.Clamp(MathF.Max(baseTailU * baseTailU, headU - 0.22f), 0f, headU);
            if (headU - hornTailU > 0.02f)
            {
                Vector2 perp = new(-fwd.Y, fwd.X);
                // Tapered curved slipstream trailing off upper & lower crescent horns
                DrawTaperedBezierRibbon(
                    _origin + perp * 38f, _control + perp * 62f, _target + perp * 82f,
                    hornTailU, headU, 10.5f * bladeAlpha, 0f, 5.5f, 16f, t * 26f,
                    WithAlpha(MothInk, 0.50f * bladeAlpha));
                DrawTaperedBezierRibbon(
                    _origin + perp * 38f, _control + perp * 62f, _target + perp * 82f,
                    hornTailU, headU, 7.2f * bladeAlpha, 0f, 5.5f, 16f, t * 26f,
                    WithAlpha(MothDustyMauve, 0.74f * bladeAlpha));

                DrawTaperedBezierRibbon(
                    _origin - perp * 38f, _control - perp * 62f, _target - perp * 82f,
                    hornTailU, headU, 10.5f * bladeAlpha, 0f, -5.5f, 16f, t * 26f + 1.6f,
                    WithAlpha(MothInk, 0.50f * bladeAlpha));
                DrawTaperedBezierRibbon(
                    _origin - perp * 38f, _control - perp * 62f, _target - perp * 82f,
                    hornTailU, headU, 7.2f * bladeAlpha, 0f, -5.5f, 16f, t * 26f + 1.6f,
                    WithAlpha(MothDustyMauve, 0.74f * bladeAlpha));

                if (headU - coreTailU > 0.02f)
                {
                    DrawTaperedBezierRibbon(
                        _origin, _control, _target,
                        coreTailU, headU, 15.0f * bladeAlpha, 0f, 3.0f, 20f, t * 30f,
                        WithAlpha(MothCrimson, 0.42f * bladeAlpha));
                }

                // 5 swept dark-crimson feather barbs tumbling in the crescent wake
                for (int fb = 0; fb < 5; fb++)
                {
                    float frac = 0.16f + fb * 0.18f;
                    float fu = Mathf.Lerp(hornTailU, headU, frac);
                    float side = ((fb % 2 == 0) ? 1f : -1f) * (24f + (fb % 3) * 18f);
                    Vector2 fPos = QuadBezier(_origin, _control, _target, fu) + perp * side;
                    float fFade = bladeAlpha * MathF.Sin(frac * MathF.PI);
                    Color fCol = fb % 2 == 0 ? MothCrimson : MothDustyMauve;
                    DrawFeatherBarb(fPos, travelAngle + ((fb % 2 == 0) ? 0.45f : -0.45f) + t * 8f, (8.5f + (fb % 3) * 2.2f) * fFade, WithAlpha(fCol, 0.90f * fFade), WithAlpha(MothInk, 0.85f * fFade));
                }
            }

            // Primary outer curved razor scythe + secondary nested trailing scythe
            float spin1 = travelAngle + MathF.Sin(rawU * MathF.PI) * 0.34f - 0.16f;
            float spin2 = travelAngle - MathF.Sin(rawU * MathF.PI) * 0.38f + 0.18f;
            float r1 = Mathf.Lerp(88f, 122f, Math.Clamp(rawU, 0f, 1.2f));
            float r2 = Mathf.Lerp(64f, 90f, Math.Clamp(rawU, 0f, 1.2f));

            DrawCrescentArc(
                pos - fwd * 24f,
                r2,
                spin2 - 0.94f,
                spin2 + 0.94f,
                22f * bladeAlpha,
                MothInk,
                MothBurgundy,
                MothDustyMauve,
                0.90f * bladeAlpha);

            DrawCrescentArc(
                pos,
                r1,
                spin1 - 1.08f,
                spin1 + 1.08f,
                30f * bladeAlpha,
                MothInk,
                MothCrimson,
                MothPaleIvory,
                bladeAlpha,
                MothBurgundy);
        }

        // 3. Detonation at Ironclad: crisp diagonal X-slash flash, shear shock arcs, sparks & severed feathers
        if (t >= _flightDuration)
        {
            float ip = Math.Clamp((t - _flightDuration) / (_totalDuration - _flightDuration), 0f, 1f);
            float iFade = 1f - SmoothStep((ip - 0.36f) / 0.64f);
            float impactAng = QuadBezierTangent(_origin, _control, _target, 1f).Angle();

            // Bold crossing hand-painted X-slash flash across Ironclad's chest
            if (ip <= 0.58f)
            {
                float xp = ip / 0.58f;
                float xFade = 1f - SmoothStep((xp - 0.18f) / 0.82f);
                float xLenA = Mathf.Lerp(82f, 204f, 1f - MathF.Pow(1f - xp, 2.5f));
                float xLenB = Mathf.Lerp(70f, 174f, 1f - MathF.Pow(1f - xp, 2.3f));
                float xThick = Mathf.Lerp(28f, 4.8f, xp);

                Vector2 dirA = new Vector2(MathF.Cos(-0.56f), MathF.Sin(-0.56f));
                Vector2 dirB = new Vector2(MathF.Cos(0.76f), MathF.Sin(0.76f));
                DrawSlashWedge(_target, dirA, xLenA, xThick, MothInk, MothCrimson, MothPaleIvory, xFade);
                DrawSlashWedge(_target, dirB, xLenB, xThick * 0.88f, MothInk, MothBrightSlash, MothPaleIvory, xFade);

                if (xp <= 0.46f)
                {
                    float coreFade = 1f - xp / 0.46f;
                    DrawFourPointDiamond(_target, Mathf.Lerp(56f, 15f, xp / 0.46f), 0.15f, WithAlpha(MothCoralFlash, 0.94f * coreFade), WithAlpha(MothInk, 0.88f * coreFade));
                    DrawFourPointDiamond(_target, Mathf.Lerp(34f, 8f, xp / 0.46f), 0.15f, WithAlpha(MothPaleIvory, coreFade));
                }
            }

            // Broken opposing shear crescent echoes oriented along impact travel vector (no round neon ring!)
            float echoEase = 1f - MathF.Pow(1f - ip, 2.2f);
            float echoFade = 1f - SmoothStep((ip - 0.25f) / 0.75f);
            float echoR = Mathf.Lerp(50f, 148f, echoEase);
            Vector2 echoAxis = new(MathF.Cos(impactAng), MathF.Sin(impactAng));
            DrawCrescentArc(_target + echoAxis * 12f, echoR, impactAng - 0.88f, impactAng + 0.88f, 17f * echoFade, MothInk, MothBurgundy, MothPaleIvory, 0.86f * echoFade);
            DrawCrescentArc(_target - echoAxis * 12f, echoR * 0.85f, impactAng + MathF.PI - 0.78f, impactAng + MathF.PI + 0.78f, 14f * echoFade, MothInk, MothCrimson, MothDustyMauve, 0.78f * echoFade);

            // Micro-sparks bursting along the X-slash axes
            for (int k = 0; k < 10; k++)
            {
                float axisAng = (k % 2 == 0) ? -0.56f : 0.76f;
                float side = (k < 5) ? 0f : MathF.PI;
                float spread = ((k % 5) - 2) * 0.22f;
                float ang = axisAng + side + spread;
                float speed = 195f + (k % 3) * 75f;
                Vector2 sPos = _target + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * (speed * ip * (1f - 0.35f * ip));
                Color fill = k % 3 == 0 ? MothPaleIvory : MothBrightSlash;
                DrawAngularShard(sPos, ang, (8.2f + (k % 3) * 2.4f) * iFade, 2.8f * iFade, WithAlpha(fill, 0.96f * iFade), WithAlpha(MothInk, 0.90f * iFade), vertices: 4);
            }

            // Trailing severed-feather wisps
            for (int f = 0; f < 7; f++)
            {
                float fi = f;
                float ang = -2.7f + (fi / 6f) * 4.2f + MathF.Sin(fi * 1.7f) * 0.25f;
                float speed = 115f + (f % 3) * 48f;
                float sway = MathF.Sin(ip * 14f + fi * 1.9f) * 14f * ip;
                Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                Vector2 perp = new(-dir.Y, dir.X);
                Vector2 fPos = _target + dir * (speed * ip) + perp * sway + new Vector2(0f, 95f * ip * ip);
                Color fFill = f % 2 == 0 ? MothCrimson : MothDustyMauve;
                DrawFeatherBarb(fPos, ang + ip * (f % 2 == 0 ? 5.2f : -5.2f), (13.5f + (f % 3) * 3.0f) * iFade, WithAlpha(fFill, 0.95f * iFade), WithAlpha(MothInk, 0.92f * iFade));
            }
        }
    }

    private void DrawTaperedBezierRibbon(
        Vector2 p0,
        Vector2 p1,
        Vector2 p2,
        float u0,
        float u1,
        float maxWidth,
        float normalBias,
        float waveAmp,
        float waveFreq,
        float wavePhase,
        Color color,
        int steps = 14)
    {
        if (maxWidth < 0.6f || color.A <= 0.005f || u1 <= u0 + 0.005f)
            return;

        var topPts = new Vector2[steps + 1];
        var botPts = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float s = i / (float)steps;
            float u = Mathf.Lerp(u0, u1, s);
            Vector2 pos = QuadBezier(p0, p1, p2, u);
            Vector2 fwd = QuadBezierTangent(p0, p1, p2, u);
            Vector2 norm = new(-fwd.Y, fwd.X);

            float taper = MathF.Sin(s * MathF.PI);
            float halfW = maxWidth * 0.5f * (0.12f + 0.88f * MathF.Pow(taper, 0.72f));
            float wave = waveAmp != 0f ? MathF.Sin(u * waveFreq - wavePhase) * waveAmp * taper : 0f;
            Vector2 center = pos + norm * (normalBias + wave);
            topPts[i] = center + norm * halfW;
            botPts[i] = center - norm * halfW;
        }

        for (int i = 0; i < steps; i++)
        {
            DrawSafeQuad(topPts[i], topPts[i + 1], botPts[i + 1], botPts[i], color);
        }
    }

    private void DrawCrescentArc(
        Vector2 center,
        float radius,
        float startAng,
        float endAng,
        float maxThickness,
        Color inkRim,
        Color bodyColor,
        Color edgeColor,
        float alpha,
        Color? innerShade = null)
    {
        if (maxThickness < 1.0f || alpha <= 0.005f || endAng <= startAng + 0.04f || radius < 8f)
            return;

        DrawCrescentLayer(center, radius + 1.5f, startAng, endAng, maxThickness + 6.4f, WithAlpha(inkRim, 0.96f * alpha));
        DrawCrescentLayer(center, radius, startAng, endAng, maxThickness, WithAlpha(bodyColor, 0.97f * alpha));
        if (innerShade.HasValue)
        {
            DrawCrescentLayer(
                center,
                radius - maxThickness * 0.24f,
                startAng + 0.04f,
                endAng - 0.04f,
                maxThickness * 0.40f,
                WithAlpha(innerShade.Value, 0.86f * alpha));
        }

        if (endAng - startAng > 0.14f)
        {
            DrawCrescentLayer(
                center,
                radius + maxThickness * 0.24f,
                startAng + 0.05f,
                endAng - 0.05f,
                maxThickness * 0.38f,
                WithAlpha(edgeColor, 0.97f * alpha));
        }
    }

    private void DrawCrescentLayer(
        Vector2 center,
        float radius,
        float startAng,
        float endAng,
        float maxThickness,
        Color color)
    {
        if (maxThickness < 0.6f || color.A <= 0.005f || endAng <= startAng + 0.02f || radius < 6f)
            return;

        const int steps = 16;
        var outerPts = new Vector2[steps + 1];
        var innerPts = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            float ang = Mathf.Lerp(startAng, endAng, u);
            float taper = MathF.Sin(u * MathF.PI);
            float thickness = maxThickness * (0.05f + 0.95f * MathF.Pow(taper, 0.68f));
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            float rOuter = radius + thickness * 0.42f;
            float rInner = MathF.Min(rOuter - 0.5f, MathF.Max(4f, radius - thickness * 0.58f));
            outerPts[i] = center + dir * rOuter;
            innerPts[i] = center + dir * rInner;
        }

        for (int i = 0; i < steps; i++)
        {
            DrawSafeQuad(outerPts[i], outerPts[i + 1], innerPts[i + 1], innerPts[i], color);
        }
    }

    private void DrawSlashWedge(
        Vector2 center,
        Vector2 dir,
        float length,
        float thickness,
        Color ink,
        Color body,
        Color core,
        float alpha)
    {
        if (length < 4f || thickness < 0.8f || alpha <= 0.005f || dir.LengthSquared() < 0.0001f)
            return;

        Vector2 fwd = dir.Normalized();
        Vector2 perp = new(-fwd.Y, fwd.X);
        float halfLen = length * 0.5f;
        float halfThick = thickness * 0.5f;

        DrawSafeQuad(
            center + fwd * (halfLen + 4.5f),
            center + fwd * (halfLen * 0.22f) + perp * (halfThick + 3.0f),
            center - fwd * (halfLen + 4.5f),
            center - fwd * (halfLen * 0.18f) - perp * (halfThick + 3.0f),
            WithAlpha(ink, 0.94f * alpha));

        DrawSafeQuad(
            center + fwd * halfLen,
            center + fwd * (halfLen * 0.20f) + perp * halfThick,
            center - fwd * halfLen,
            center - fwd * (halfLen * 0.16f) - perp * halfThick,
            WithAlpha(body, 0.96f * alpha));

        DrawSafeQuad(
            center + fwd * (halfLen * 0.92f),
            center + fwd * (halfLen * 0.16f) + perp * (halfThick * 0.44f),
            center - fwd * (halfLen * 0.86f),
            center - fwd * (halfLen * 0.14f) - perp * (halfThick * 0.44f),
            WithAlpha(core, 0.98f * alpha));
    }

    private void DrawFourPointDiamond(Vector2 center, float radius, float rotation, Color color, Color? inkRim = null)
    {
        if (radius < 1f || color.A <= 0.004f)
            return;

        float cosR = MathF.Cos(rotation);
        float sinR = MathF.Sin(rotation);
        Vector2 xAxis = new(cosR, sinR);
        Vector2 yAxis = new(-sinR, cosR);

        if (inkRim.HasValue && inkRim.Value.A > 0.004f)
        {
            float rimR = radius + 3.2f;
            float rimW = radius * 0.28f + 2.2f;
            DrawSafeQuad(center + xAxis * rimR, center + yAxis * rimW, center - xAxis * rimR, center - yAxis * rimW, inkRim.Value);
            DrawSafeQuad(center + yAxis * rimR, center - xAxis * rimW, center - yAxis * rimR, center + xAxis * rimW, inkRim.Value);
        }

        float w = radius * 0.28f;
        DrawSafeQuad(center + xAxis * radius, center + yAxis * w, center - xAxis * radius, center - yAxis * w, color);
        DrawSafeQuad(center + yAxis * radius, center - xAxis * w, center - yAxis * radius, center + xAxis * w, color);
    }

    private void DrawJaggedBurstPoly(Vector2 center, float radius, float rotation, int spikes, Color color)
    {
        if (radius < 2f || color.A <= 0.005f || spikes < 3)
            return;

        int count = spikes * 2;
        var pts = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            float ang = rotation + i * (MathF.Tau / count);
            bool isTip = i % 2 == 0;
            float r = isTip
                ? radius * (0.86f + 0.22f * MathF.Sin(i * 1.7f))
                : radius * (0.34f + 0.08f * MathF.Cos(i * 2.1f));
            pts[i] = center + new Vector2(MathF.Cos(ang) * r, MathF.Sin(ang) * r);
        }

        DrawConvexFan(center, pts, color);
    }

    private void DrawConvexFan(Vector2 center, Vector2[] ring, Color color)
    {
        if (ring.Length < 3 || color.A <= 0.004f)
            return;

        for (int i = 0; i < ring.Length; i++)
        {
            Vector2 a = ring[i];
            Vector2 b = ring[(i + 1) % ring.Length];
            DrawSafeTriangle(center, a, b, color);
        }
    }

    private void DrawSafeQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
    {
        if (color.A <= 0.004f)
            return;

        DrawSafeTriangle(a, b, c, color);
        DrawSafeTriangle(a, c, d, color);
    }

    private static readonly Vector2[] s_emptyUvs = [];
    private readonly Vector2[] _triPts = new Vector2[3];
    private readonly Color[] _triCols = new Color[3];

    private void DrawSafeTriangle(Vector2 a, Vector2 b, Vector2 c, Color color)
    {
        if (color.A <= 0.004f || !IsFiniteVec(a) || !IsFiniteVec(b) || !IsFiniteVec(c))
            return;

        // Skip collinear or degenerate subpixel triangles, and emit via DrawPrimitive so Godot
        // never runs origin-relative float32 shoelace triangulation at large world coordinates.
        float area2 = MathF.Abs((b - a).Cross(c - a));
        if (!float.IsFinite(area2) || area2 < 0.05f)
            return;

        _triPts[0] = a;
        _triPts[1] = b;
        _triPts[2] = c;
        _triCols[0] = color;
        _triCols[1] = color;
        _triCols[2] = color;
        DrawPrimitive(_triPts, _triCols, s_emptyUvs);
    }

    private void DrawAngularShard(Vector2 center, float rot, float rx, float ry, Color fill, Color rim, int vertices = 5)
    {
        if (rx < 1f || ry < 0.8f || fill.A <= 0.005f || vertices < 3)
            return;

        var outerPoly = new Vector2[vertices];
        var innerPoly = new Vector2[vertices];
        float cs = MathF.Cos(rot);
        float sn = MathF.Sin(rot);
        float rimPadX = MathF.Min(2.8f, 1.4f + rx * 0.10f);
        float rimPadY = MathF.Min(2.4f, 1.2f + ry * 0.10f);
        for (int i = 0; i < vertices; i++)
        {
            float ang = (i / (float)vertices) * MathF.Tau + 0.18f * MathF.Sin(i * 2.3f);
            float scale = 0.78f + 0.28f * MathF.Cos(i * 1.9f);
            float cosA = MathF.Cos(ang);
            float sinA = MathF.Sin(ang);

            Vector2 localOuter = new(cosA * (rx + rimPadX) * scale, sinA * (ry + rimPadY) * scale);
            outerPoly[i] = center + new Vector2(localOuter.X * cs - localOuter.Y * sn, localOuter.X * sn + localOuter.Y * cs);

            Vector2 localInner = new(cosA * rx * scale, sinA * ry * scale);
            innerPoly[i] = center + new Vector2(localInner.X * cs - localInner.Y * sn, localInner.X * sn + localInner.Y * cs);
        }

        // Solid dark local-color contour silhouette underneath matte gouache fill (zero hairline aliasing at 540p)
        if (rim.A > 0.005f)
            DrawConvexFan(center, outerPoly, rim);
        DrawConvexFan(center, innerPoly, fill);
    }

    private void DrawFeatherBarb(Vector2 center, float rot, float length, Color fill, Color ink)
    {
        if (length < 2f || fill.A <= 0.005f)
            return;

        Vector2 fwd = new(MathF.Cos(rot), MathF.Sin(rot));
        Vector2 perp = new(-fwd.Y, fwd.X);
        float half = length * 0.5f;
        float w = length * 0.28f;

        DrawSafeQuad(
            center + fwd * (half + 2.2f),
            center + fwd * (half * 0.15f) + perp * (w + 1.8f),
            center - fwd * (half + 2.2f),
            center - fwd * (half * 0.30f) - perp * (w * 0.55f + 1.5f),
            ink);

        DrawSafeQuad(
            center + fwd * half,
            center + fwd * (half * 0.15f) + perp * w,
            center - fwd * half,
            center - fwd * (half * 0.30f) - perp * (w * 0.55f),
            fill);

        if (length >= 10f)
        {
            DrawSafeQuad(
                center + fwd * (half * 0.78f),
                center + fwd * (half * 0.12f) + perp * (w * 0.24f),
                center - fwd * (half * 0.70f),
                center - fwd * (half * 0.18f) - perp * (w * 0.18f),
                WithAlpha(MothPaleIvory, 0.55f * fill.A));
        }
    }

    private static bool CanSpawnInParent(Node? parent, Vector2 origin, Vector2 target, out float defaultTimeScale)
    {
        defaultTimeScale = 1f;
        if (parent == null || !GodotObject.IsInstanceValid(parent) || !parent.IsInsideTree())
            return false;

        if (!IsFiniteVec(origin) || !IsFiniteVec(target))
            return false;

        FastModeType fastMode = SaveManager.Instance?.PrefsSave?.FastMode ?? FastModeType.Normal;
        if (fastMode == FastModeType.Instant)
            return false;

        if (fastMode == FastModeType.Fast)
            defaultTimeScale = HangingAttackChoreography.FastModeTimeScale;

        return true;
    }

    private static NHangingRangedAttackVfx AttachToParent(Node parent, NHangingRangedAttackVfx vfx)
    {
        vfx.Position = Vector2.Zero;
        if (parent is NCombatRoom)
        {
            vfx.ZAsRelative = false;
            vfx.ZIndex = -3;
        }
        else
        {
            vfx.ZAsRelative = true;
            vfx.ZIndex = DefaultZIndex;
        }
        parent.AddChildSafely(vfx);
        vfx.QueueRedraw();
        return vfx;
    }

    private static Vector2 ToParentLocal(Node parent, Vector2 globalPos)
    {
        if (parent is CanvasItem canvasParent &&
            GodotObject.IsInstanceValid(canvasParent) &&
            canvasParent.IsInsideTree())
        {
            return canvasParent.GetGlobalTransform().AffineInverse() * globalPos;
        }

        return globalPos;
    }

    private static void EnsureDistinctEndpoints(ref Vector2 origin, ref Vector2 target)
    {
        if (origin.DistanceSquaredTo(target) < 16f)
            target = origin + new Vector2(-640f, 120f);
    }

    private static bool IsFiniteVec(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);

    private static Color WithAlpha(Color c, float alpha) =>
        new(c.R, c.G, c.B, Math.Clamp(c.A * alpha, 0f, 1f));

    private static Vector2 QuadBezier(Vector2 p0, Vector2 p1, Vector2 p2, float u)
    {
        float clamped = Math.Clamp(u, 0f, 1f);
        return QuadBezierUnclamped(p0, p1, p2, clamped);
    }

    private static Vector2 QuadBezierUnclamped(Vector2 p0, Vector2 p1, Vector2 p2, float u)
    {
        float inv = 1f - u;
        return (inv * inv * p0) + (2f * inv * u * p1) + (u * u * p2);
    }

    private static Vector2 QuadBezierTangent(Vector2 p0, Vector2 p1, Vector2 p2, float u)
    {
        float clamped = Math.Clamp(u, 0f, 1f);
        Vector2 tan = 2f * (1f - clamped) * (p1 - p0) + 2f * clamped * (p2 - p1);
        return tan.LengthSquared() > 0.0001f ? tan.Normalized() : new Vector2(-1f, 0f);
    }

    private static float SmoothStep(float u)
    {
        float c = Math.Clamp(u, 0f, 1f);
        return c * c * (3f - 2f * c);
    }
}
