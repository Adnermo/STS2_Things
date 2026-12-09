using System;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Platform;

namespace STS2_Things.Visuals;

/// <summary>
/// Procedural 2D lineless matte-gouache combat VFX for <see cref="Encounters.ThingsCorsairGalleonEncounter"/>
/// (铁帆海盗船). Pure <c>_Draw()</c> polygons (zero external textures, zero RNG, headless-safe,
/// guarded by <c>Geometry2D.TriangulatePolygon</c>). All nodes stay strictly relative inside
/// <c>CombatVfxContainer</c> / <c>SceneContainer</c> (<c>ZAsRelative = true</c>, <c>ZIndex = 7</c>,
/// strictly below <c>NCombatUi</c> at <c>0</c>).
/// </summary>
public partial class NCorsairBattleVfx : Node2D
{
    public enum EffectMode
    {
        CannonImpact = 0,
        BroadsideShot = 1,
        PowderkegBackblast = 2,
        CableSnapBurst = 3,
        FoghornRallyWave = 4,
        HullPatchPulse = 5,
        CutlassSlash = 6,
    }

    public const int RelativeVfxZIndex = 7;

    public const float CannonImpactDuration = 0.44f;
    public const float BroadsideShotDuration = 0.42f;
    public const float PowderkegBackblastDuration = 0.64f;
    public const float CableSnapBurstDuration = 0.46f;
    public const float FoghornRallyWaveDuration = 0.56f;
    public const float HullPatchPulseDuration = 0.54f;
    public const float CutlassSlashDuration = 0.36f;

    // V2 lineless matte-gouache coastal pirate palette
    private static readonly Color DarkIron = new("2D2B2E");
    private static readonly Color GunmetalSlate = new("4C5058");
    private static readonly Color SmokeCream = new("F0E7D4");
    private static readonly Color SmokeAsh = new("BDB4A4");
    private static readonly Color BurstCrimson = new("C43824");
    private static readonly Color BurstOrange = new("EC6F22");
    private static readonly Color BurstGold = new("F8C24C");
    private static readonly Color BurstCore = new("FFF3CC");
    private static readonly Color WalnutDark = new("4B3120");
    private static readonly Color WalnutMid = new("784D30");
    private static readonly Color BrassWarm = new("D9A642");
    private static readonly Color BrassBright = new("F6D678");
    private static readonly Color HempTan = new("B29C74");
    private static readonly Color VerdigrisMid = new("4A9B8E");
    private static readonly Color VerdigrisBright = new("8ED0C2");
    private static readonly Color BonePale = new("F2EBD9");
    private static readonly Color SteelCyan = new("6FA4B4");
    private static readonly Color DeepTeal = new("2F515E");
    private static readonly float[] RepairChevronXs = [-68f, -26f, 22f, 66f];

    private readonly Vector2[] _triBuf = new Vector2[3];
    private readonly Vector2[] _quadBuf = new Vector2[4];
    private readonly Vector2[] _octBuf = new Vector2[8];
    private readonly Vector2[]?[] _ellipseBufCache = new Vector2[28][];
    private Vector2[] _arcVerts = new Vector2[64];
    private Color[] _arcCols = new Color[64];
    private int[] _arcIndices = new int[32 * 6];

    private EffectMode _mode;
    private Vector2 _worldStart;
    private Vector2 _worldEnd;
    private Vector2 _localStart;
    private Vector2 _localEnd;
    private float _duration;
    private float _age;
    private bool _exiting;

    /// <summary>When true (preview capture only), automatic <c>_Process</c> is disabled so caller steps exact dt.</summary>
    public bool ManualStepOnly { get; set; }

    public static NCorsairBattleVfx? CreateCannonImpact(Creature target)
    {
        Vector2? pos = TryResolveCreatureCenter(target, Vector2.Zero);
        if (!pos.HasValue)
            return null;

        return CreateNode(EffectMode.CannonImpact, pos.Value, pos.Value, CannonImpactDuration);
    }

    public static NCorsairBattleVfx? PlayCannonImpact(Creature target)
        => AttachToCombatVfx(CreateCannonImpact(target));

    public static NCorsairBattleVfx? PlayBroadsideShot(Vector2 muzzleGlobal, Creature target)
    {
        Vector2? end = TryResolveCreatureCenter(target, Vector2.Zero);
        if (!end.HasValue)
            return null;

        return AttachToCombatVfx(CreateNode(EffectMode.BroadsideShot, muzzleGlobal, end.Value, BroadsideShotDuration));
    }

    public static NCorsairBattleVfx? PlayPowderkegBackblast(Creature dyingKeg, Creature ship)
    {
        Vector2? start = TryResolveCreatureCenter(dyingKeg, new Vector2(0f, -24f));
        Vector2? end = TryResolveCreatureCenter(ship, new Vector2(-12f, -38f));
        if (!start.HasValue || !end.HasValue)
            return null;

        return AttachToCombatVfx(CreateNode(EffectMode.PowderkegBackblast, start.Value, end.Value, PowderkegBackblastDuration));
    }

    public static NCorsairBattleVfx? PlayCableSnapBurst(Vector2 worldPos)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room) || !room.IsInsideTree())
            return null;

        return AttachToCombatVfx(CreateNode(EffectMode.CableSnapBurst, worldPos, worldPos, CableSnapBurstDuration));
    }

    public static NCorsairBattleVfx? PlayFoghornRallyWave(Creature bosun)
    {
        Vector2? pos = TryResolveCreatureCenter(bosun, new Vector2(0f, -34f));
        if (!pos.HasValue)
            return null;

        return AttachToCombatVfx(CreateNode(EffectMode.FoghornRallyWave, pos.Value, pos.Value, FoghornRallyWaveDuration));
    }

    public static NCorsairBattleVfx? PlayHullPatchPulse(Creature bulwark, Creature ship)
    {
        Vector2? start = TryResolveCreatureCenter(bulwark, new Vector2(0f, -20f));
        Vector2? end = TryResolveCreatureCenter(ship, new Vector2(0f, -28f));
        if (!start.HasValue || !end.HasValue)
            return null;

        return AttachToCombatVfx(CreateNode(EffectMode.HullPatchPulse, start.Value, end.Value, HullPatchPulseDuration));
    }

    public static NCorsairBattleVfx? CreateCutlassSlash(Creature target)
    {
        Vector2? pos = TryResolveCreatureCenter(target, Vector2.Zero);
        if (!pos.HasValue)
            return null;

        return CreateNode(EffectMode.CutlassSlash, pos.Value, pos.Value, CutlassSlashDuration);
    }

    public static NCorsairBattleVfx? PlayCutlassSlash(Creature target)
        => AttachToCombatVfx(CreateCutlassSlash(target));

    /// <summary>
    /// Deterministic spawning helper for offscreen preview / GIF capture scenes.
    /// </summary>
    public static NCorsairBattleVfx? PlayAt(
        Node? container,
        EffectMode mode,
        Vector2 worldStart,
        Vector2 worldEnd,
        bool addImmediately = false,
        bool manualStepOnly = false)
    {
        if (container == null || !GodotObject.IsInstanceValid(container))
            return null;

        float duration = mode switch
        {
            EffectMode.CannonImpact => CannonImpactDuration,
            EffectMode.BroadsideShot => BroadsideShotDuration,
            EffectMode.PowderkegBackblast => PowderkegBackblastDuration,
            EffectMode.CableSnapBurst => CableSnapBurstDuration,
            EffectMode.FoghornRallyWave => FoghornRallyWaveDuration,
            EffectMode.HullPatchPulse => HullPatchPulseDuration,
            _ => CutlassSlashDuration,
        };

        NCorsairBattleVfx node = CreateNode(mode, worldStart, worldEnd, duration);
        node.ManualStepOnly = manualStepOnly;
        if (addImmediately)
            container.AddChild(node);
        else
            container.AddChildSafely(node);
        return node;
    }

    private static Vector2? TryResolveCreatureCenter(Creature creature, Vector2 offset)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room) || !room.IsInsideTree())
            return null;

        NCreature? node = Sts2VersionSeam.GetCreatureNode(creature)
            ?? (TestMode.IsOff ? creature.GetCreatureNode() : null);
        if (node == null || !GodotObject.IsInstanceValid(node))
            return null;

        return node.VfxSpawnPosition + offset;
    }

    private static NCorsairBattleVfx CreateNode(EffectMode mode, Vector2 worldStart, Vector2 worldEnd, float duration) =>
        new()
        {
            _mode = mode,
            _worldStart = worldStart,
            _worldEnd = worldEnd,
            _duration = duration,
            ZAsRelative = true,
            ZIndex = RelativeVfxZIndex,
        };

    private static NCorsairBattleVfx? AttachToCombatVfx(NCorsairBattleVfx? effect)
    {
        if (effect == null)
            return null;

        Node? container = NCombatRoom.Instance?.CombatVfxContainer
            ?? (Node?)NCorsairZiplineCable.Active?.GetParent();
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
        _localStart = ToLocal(_worldStart);
        _localEnd = ToLocal(_worldEnd);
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
            case EffectMode.CannonImpact:
                DrawCannonImpact(_localEnd, u, scale: 1f);
                break;
            case EffectMode.BroadsideShot:
                DrawBroadsideShot(u);
                break;
            case EffectMode.PowderkegBackblast:
                DrawPowderkegBackblast(u);
                break;
            case EffectMode.CableSnapBurst:
                DrawCableSnapBurst(u);
                break;
            case EffectMode.FoghornRallyWave:
                DrawFoghornRallyWave(u);
                break;
            case EffectMode.HullPatchPulse:
                DrawHullPatchPulse(u);
                break;
            case EffectMode.CutlassSlash:
                DrawCutlassSlash(u);
                break;
        }
    }

    private void DrawCannonImpact(Vector2 center, float u, float scale)
    {
        float alpha = Mathf.SmoothStep(0f, 0.06f, u) * (1f - Mathf.SmoothStep(0.48f, 1f, u));
        if (alpha <= 0.01f)
            return;

        float ease = 1f - MathF.Pow(1f - u, 2.4f);

        // Layered cream-and-ash matte-gouache smoke ring
        for (int i = 0; i < 6; i++)
        {
            float ang = -2.8f + i * (Mathf.Tau / 6f) + 0.18f;
            Vector2 dir = Vector2.FromAngle(ang);
            Vector2 puffPos = center + dir * Mathf.Lerp(10f, 54f * scale, ease);
            float rx = Mathf.Lerp(12f, 28f * scale, ease);
            float ry = rx * 0.84f;
            DrawEllipsePoly(puffPos + new Vector2(2f, 3f), rx, ry, 12, WithAlpha(SmokeAsh, 0.56f * alpha));
            DrawEllipsePoly(puffPos + new Vector2(-2f, -2f), rx * 0.78f, ry * 0.75f, 12, WithAlpha(SmokeCream, 0.76f * alpha));
        }

        // Chunky angular starburst spikes (convex triangles around origin — zero concave triangulation faults!)
        for (int i = 0; i < 8; i++)
        {
            float ang = i * (Mathf.Tau / 8f) + (i % 2 == 0 ? 0.12f : -0.08f);
            float outerR = Mathf.Lerp(20f, (i % 2 == 0 ? 78f : 56f) * scale, ease);
            float baseW = Mathf.Lerp(15f, 4.5f, u) * scale;
            DrawSpikeTriangle(center, ang, outerR, baseW, WithAlpha(i % 2 == 0 ? BurstOrange : BurstGold, 0.92f * alpha));
        }

        // Hot core polygon
        float coreR = Mathf.Lerp(26f, 10f, u) * scale;
        DrawEllipsePoly(center, coreR * 1.15f, coreR, 10, WithAlpha(BurstGold, 0.90f * alpha));
        DrawEllipsePoly(center, coreR * 0.65f, coreR * 0.58f, 10, WithAlpha(BurstCore, 0.95f * alpha));
    }

    private void DrawBroadsideShot(float u)
    {
        float flightEnd = 0.56f;
        float flightU = Mathf.Clamp(u / flightEnd, 0f, 1f);
        float impactU = Mathf.Clamp((u - 0.48f) / 0.52f, 0f, 1f);
        float arcLift = 64f;

        // Muzzle cream smoke puff at ship cannon mouth
        if (u < 0.48f)
        {
            float mu = u / 0.48f;
            float ma = (1f - mu * mu) * 0.82f;
            float mr = Mathf.Lerp(14f, 38f, mu);
            DrawEllipsePoly(_localStart + new Vector2(-12f * mu, -6f * mu), mr, mr * 0.82f, 12, WithAlpha(SmokeCream, ma));
            DrawSpikeTriangle(_localStart, (_localEnd - _localStart).Angle(), Mathf.Lerp(18f, 44f, mu), Mathf.Lerp(12f, 3f, mu), WithAlpha(BurstGold, ma));
        }

        // Arcing dark-iron cannonball + flat cream smoke trail
        if (u < 0.62f)
        {
            float ballAlpha = 1f - Mathf.SmoothStep(0.50f, 0.62f, u);
            for (int i = 1; i <= 7; i++)
            {
                float s = Mathf.Clamp(flightU - i * 0.065f, 0f, 1f);
                if (s <= 0.005f)
                    continue;
                Vector2 tp = EvalArc(_localStart, _localEnd, s, arcLift);
                float puffR = Mathf.Lerp(6f, 16f, i / 7f) * (1f - s * 0.25f);
                float puffA = (1f - i / 8f) * 0.68f * ballAlpha;
                DrawEllipsePoly(tp + new Vector2(0f, 2f), puffR, puffR * 0.85f, 10, WithAlpha(SmokeAsh, puffA * 0.7f));
                DrawEllipsePoly(tp + new Vector2(-2f, -2f), puffR * 0.8f, puffR * 0.72f, 10, WithAlpha(SmokeCream, puffA));
            }

            Vector2 ballPos = EvalArc(_localStart, _localEnd, flightU, arcLift);
            DrawEllipsePoly(ballPos, 11.5f, 11.5f, 12, WithAlpha(DarkIron, ballAlpha));
            DrawEllipsePoly(ballPos + new Vector2(-3f, -3f), 5.2f, 4.4f, 10, WithAlpha(GunmetalSlate, 0.92f * ballAlpha));
            DrawDiamond(ballPos + new Vector2(4f, -4f), 3.4f, WithAlpha(BurstOrange, 0.88f * ballAlpha));
        }

        if (impactU > 0f)
        {
            DrawCannonImpact(_localEnd, impactU, scale: 0.95f);
        }
    }

    private void DrawPowderkegBackblast(float u)
    {
        // Phase 1 (0..0.46): spinning burning walnut barrel rockets from dying bot straight into ship's hull!
        float flightEnd = 0.46f;
        float flightU = Mathf.Clamp(u / flightEnd, 0f, 1f);
        float impactU = Mathf.Clamp((u - 0.40f) / 0.60f, 0f, 1f);
        float arcLift = 115f;

        // Launch scorch flash at dying keg bot
        if (u < 0.34f)
        {
            float lu = u / 0.34f;
            float la = 1f - lu;
            DrawEllipsePoly(_localStart, Mathf.Lerp(16f, 48f, lu), Mathf.Lerp(14f, 40f, lu), 12, WithAlpha(BurstOrange, 0.65f * la));
            DrawEllipsePoly(_localStart, Mathf.Lerp(12f, 28f, lu), Mathf.Lerp(10f, 24f, lu), 10, WithAlpha(BurstCore, 0.85f * la));
        }

        if (u < 0.48f)
        {
            float kegAlpha = 1f - Mathf.SmoothStep(0.42f, 0.48f, u);
            // Blazing orange & cream smoke wake behind the spinning keg
            for (int i = 1; i <= 9; i++)
            {
                float s = Mathf.Clamp(flightU - i * 0.048f, 0f, 1f);
                if (s <= 0.005f)
                    continue;
                Vector2 tp = EvalArc(_localStart, _localEnd, s, arcLift);
                float r = Mathf.Lerp(10f, 24f, i / 9f);
                float pa = (1f - i / 10f) * 0.82f * kegAlpha;
                Color c = i <= 3 ? BurstOrange : (i <= 5 ? BurstGold : SmokeCream);
                DrawEllipsePoly(tp, r, r * 0.84f, 10, WithAlpha(c, pa));
            }

            Vector2 kegPos = EvalArc(_localStart, _localEnd, flightU, arcLift);
            float rot = flightU * 11.5f;
            DrawSpinningPowderKeg(kegPos, 20f, rot, kegAlpha);
        }

        // Phase 2 (0.40..1.0): massive chunky flat-gouache orange-crimson burst + spinning walnut stave shards!
        if (impactU > 0f)
        {
            float ia = Mathf.SmoothStep(0f, 0.06f, impactU) * (1f - Mathf.SmoothStep(0.55f, 1f, impactU));
            float ease = 1f - MathF.Pow(1f - impactU, 2.3f);

            // Outer billowing smoke puffs
            for (int i = 0; i < 8; i++)
            {
                float ang = -3.0f + i * (Mathf.Tau / 8f);
                Vector2 dir = Vector2.FromAngle(ang);
                Vector2 p = _localEnd + dir * Mathf.Lerp(18f, 128f, ease) + new Vector2(0f, -24f * ease);
                float r = Mathf.Lerp(22f, 52f + (i % 2) * 14f, ease);
                DrawEllipsePoly(p + new Vector2(3f, 5f), r, r * 0.84f, 12, WithAlpha(SmokeAsh, 0.56f * ia));
                DrawEllipsePoly(p + new Vector2(-4f, -4f), r * 0.78f, r * 0.74f, 12, WithAlpha(SmokeCream, 0.74f * ia));
            }

            // Massive layered crimson / orange / gold angular gouache blast spikes
            for (int i = 0; i < 12; i++)
            {
                float ang = i * (Mathf.Tau / 12f) + (i % 2 == 0 ? 0.08f : -0.10f);
                float len = Mathf.Lerp(32f, (i % 3 == 0 ? 158f : (i % 2 == 0 ? 124f : 96f)), ease);
                float w = Mathf.Lerp(26f, 7f, impactU);
                Color col = (i % 3) switch
                {
                    0 => BurstCrimson,
                    1 => BurstOrange,
                    _ => BurstGold,
                };
                DrawSpikeTriangle(_localEnd, ang, len, w, WithAlpha(col, 0.94f * ia));
            }

            // Expanding twin blast shock arcs
            float shockR = Mathf.Lerp(28f, 152f, ease);
            float shockW = Mathf.Lerp(16f, 3f, impactU);
            DrawTaperedArc(_localEnd, shockR, shockR * 0.88f, -2.85f, -0.35f, 18, shockW, WithAlpha(BurstGold, 0.78f * ia));
            DrawTaperedArc(_localEnd, shockR, shockR * 0.88f, 0.35f, 2.85f, 18, shockW, WithAlpha(BurstOrange, 0.72f * ia));

            // Hot incandescent center
            float coreR = Mathf.Lerp(54f, 18f, impactU);
            DrawEllipsePoly(_localEnd, coreR * 1.15f, coreR, 12, WithAlpha(BurstGold, 0.92f * ia));
            DrawEllipsePoly(_localEnd, coreR * 0.68f, coreR * 0.62f, 12, WithAlpha(BurstCore, 0.96f * ia));

            // 10 spinning walnut stave shards & iron band fragments
            for (int i = 0; i < 10; i++)
            {
                float ang = -2.92f + i * (Mathf.Tau / 10f) + (i % 2 == 0 ? 0.14f : -0.11f);
                Vector2 dir = Vector2.FromAngle(ang);
                float dist = Mathf.Lerp(22f, 146f + (i % 3) * 34f, ease);
                Vector2 sp = _localEnd + dir * dist + Vector2.Down * (78f * impactU * impactU);
                float rot = ang + impactU * (i % 2 == 0 ? 8.2f : -7.4f);
                bool isIron = i % 3 == 2;
                DrawRotatedRect(sp, isIron ? 17f : 22f, isIron ? 4.8f : 7.2f, rot, WithAlpha(isIron ? DarkIron : WalnutDark, 0.95f * ia));
                DrawRotatedRect(sp + new Vector2(0f, -1f), isIron ? 14f : 18f, isIron ? 2.4f : 3.8f, rot, WithAlpha(isIron ? GunmetalSlate : WalnutMid, 0.92f * ia));
            }
        }
    }

    private void DrawCableSnapBurst(float u)
    {
        float alpha = Mathf.SmoothStep(0f, 0.06f, u) * (1f - Mathf.SmoothStep(0.46f, 1f, u));
        if (alpha <= 0.01f)
            return;

        float ease = 1f - MathF.Pow(1f - u, 2.3f);

        // Warm frayed hemp dust puff
        for (int i = 0; i < 5; i++)
        {
            float ang = i * (Mathf.Tau / 5f) + 0.3f;
            Vector2 p = _localStart + Vector2.FromAngle(ang) * Mathf.Lerp(6f, 36f, ease);
            float r = Mathf.Lerp(10f, 24f, ease);
            DrawEllipsePoly(p, r, r * 0.82f, 10, WithAlpha(i % 2 == 0 ? HempTan : SmokeCream, 0.68f * alpha));
        }

        // Sharp golden metallic snap slivers radiating outward
        for (int i = 0; i < 12; i++)
        {
            float ang = i * (Mathf.Tau / 12f) + (i % 2 == 0 ? 0.09f : -0.07f);
            Vector2 dir = Vector2.FromAngle(ang);
            Vector2 p = _localStart + dir * Mathf.Lerp(10f, 68f + (i % 3) * 20f, ease) + Vector2.Down * (32f * u * u);
            float len = Mathf.Lerp(18f, 6f, u);
            float hw = i % 3 == 0 ? 3.2f : 2.1f;
            Color col = i % 3 == 0 ? BurstCore : (i % 2 == 0 ? BrassBright : BurstOrange);
            DrawTaperedBlade(p, dir, len * 0.5f, hw, WithAlpha(col, 0.96f * alpha));
        }

        // Crisp center flash
        float coreR = Mathf.Lerp(18f, 4f, u);
        DrawDiamond(_localStart, coreR, WithAlpha(BurstCore, 0.94f * alpha));
    }

    private void DrawFoghornRallyWave(float u)
    {
        float baseAlpha = Mathf.SmoothStep(0f, 0.08f, u) * (1f - Mathf.SmoothStep(0.58f, 1f, u));
        if (baseAlpha <= 0.01f)
            return;

        // 3 expanding flat warm-brass & cream acoustic wave rings sweeping over the pirate bots
        for (int r = 0; r < 3; r++)
        {
            float p = Mathf.Clamp((u - r * 0.14f) / 0.72f, 0f, 1f);
            if (p <= 0.01f)
                continue;

            float ra = (1f - Mathf.SmoothStep(0.45f, 1f, p)) * baseAlpha;
            float ease = 1f - MathF.Pow(1f - p, 2.0f);
            float rx = Mathf.Lerp(26f, 220f + r * 36f, ease);
            float ry = Mathf.Lerp(18f, 128f + r * 20f, ease);
            float w = Mathf.Lerp(14f - r * 1.8f, 3.0f, p);
            Color col = r == 1 ? SmokeCream : (r == 0 ? BrassBright : BrassWarm);

            // Split into upper & lower tapered halves so polygon never self-intersects
            DrawTaperedArc(_localStart, rx, ry, -Mathf.Pi * 0.94f, -Mathf.Pi * 0.06f, 22, w, WithAlpha(col, 0.86f * ra));
            DrawTaperedArc(_localStart, rx, ry, Mathf.Pi * 0.06f, Mathf.Pi * 0.94f, 22, w * 0.90f, WithAlpha(col, 0.80f * ra));
        }

        // Rising golden rally chevron glints
        float chevEase = 1f - MathF.Pow(1f - u, 1.9f);
        for (int i = 0; i < RepairChevronXs.Length; i++)
        {
            Vector2 p = _localStart + new Vector2(RepairChevronXs[i] * (0.7f + 0.5f * chevEase), -18f - chevEase * (56f + (i % 2) * 18f));
            DrawDiamond(p, Mathf.Lerp(6.5f, 2.5f, u), WithAlpha(i % 2 == 0 ? BrassBright : BurstCore, 0.88f * baseAlpha));
        }
    }

    private void DrawHullPatchPulse(float u)
    {
        float alpha = Mathf.SmoothStep(0f, 0.08f, u) * (1f - Mathf.SmoothStep(0.56f, 1f, u));
        if (alpha <= 0.01f)
            return;

        // Warm gold-and-verdigris repair arc streaming from Bulwark up onto Ship
        float travelU = Mathf.Clamp(u / 0.54f, 0f, 1f);
        float wardU = Mathf.Clamp((u - 0.36f) / 0.64f, 0f, 1f);
        float arcLift = 92f;

        if (u < 0.66f)
        {
            float ribbonAlpha = (1f - Mathf.SmoothStep(0.46f, 0.66f, u)) * alpha;
            for (int i = 0; i < 10; i++)
            {
                float s = Mathf.Clamp(travelU - i * 0.055f, 0f, 1f);
                if (s <= 0.01f)
                    continue;
                Vector2 pt = EvalArc(_localStart, _localEnd, s, arcLift);
                float sz = Mathf.Lerp(11f, 4.2f, i / 10f);
                Color col = i % 2 == 0 ? BrassBright : VerdigrisBright;
                DrawDiamond(pt, sz, WithAlpha(col, (1f - i / 11f) * 0.92f * ribbonAlpha));
            }
        }

        // Octagonal matte-gouache gold & verdigris hull ward pulse onto Ship
        if (wardU > 0f)
        {
            float wa = Mathf.SmoothStep(0f, 0.14f, wardU) * (1f - Mathf.SmoothStep(0.50f, 1f, wardU));
            float ease = 1f - MathF.Pow(1f - wardU, 2.1f);
            float outerR = Mathf.Lerp(32f, 104f, ease);
            float innerR = outerR * 0.78f;

            DrawRegularOctagon(_localEnd, outerR, WithAlpha(VerdigrisMid, 0.32f * wa));
            DrawRegularOctagon(_localEnd, innerR, WithAlpha(BrassWarm, 0.24f * wa));

            // 8 clean crisp outer edge bars forming the octagonal ward seal
            for (int i = 0; i < 8; i++)
            {
                float a0 = i * (Mathf.Tau / 8f) + Mathf.Pi / 8f;
                float a1 = (i + 1) * (Mathf.Tau / 8f) + Mathf.Pi / 8f;
                Vector2 p0 = _localEnd + Vector2.FromAngle(a0) * outerR;
                Vector2 p1 = _localEnd + Vector2.FromAngle(a1) * outerR;
                DrawLine(p0, p1, WithAlpha(i % 2 == 0 ? BrassBright : VerdigrisBright, 0.92f * wa), Mathf.Lerp(7.5f, 2.2f, wardU), antialiased: true);
            }
        }
    }

    private void DrawCutlassSlash(float u)
    {
        float alpha = Mathf.SmoothStep(0f, 0.07f, u) * (1f - Mathf.SmoothStep(0.45f, 1f, u));
        if (alpha <= 0.01f)
            return;

        float sweep = 1f - MathF.Pow(1f - Mathf.Clamp(u / 0.42f, 0f, 1f), 2.6f);
        float radius = Mathf.Lerp(56f, 96f, 1f - MathF.Pow(1f - u, 2f));
        Vector2 arcCenter = _localEnd + new Vector2(22f, 14f);
        float startAng = -2.42f;
        float endAng = Mathf.Lerp(-1.95f, -0.38f, sweep);
        float span = MathF.Max(0.24f, endAng - startAng);
        float peakW = Mathf.Lerp(28f, 7f, u);

        // Lineless pale-bone & muted-cyan angular slash crescent
        DrawTaperedArc(arcCenter, radius, radius * 0.90f, startAng, startAng + span, 20, peakW + 5f, WithAlpha(DeepTeal, 0.56f * alpha));
        DrawTaperedArc(arcCenter, radius, radius * 0.90f, startAng + span * 0.05f, startAng + span, 20, peakW, WithAlpha(SteelCyan, 0.90f * alpha));
        DrawTaperedArc(arcCenter, radius + peakW * 0.18f, (radius + peakW * 0.18f) * 0.90f, startAng + span * 0.22f, startAng + span, 16, MathF.Max(2.6f, peakW * 0.44f), WithAlpha(BonePale, 0.96f * alpha));

        // Crisp crossing steel glint blade
        Vector2 glintDir = Vector2.FromAngle(-0.62f);
        DrawTaperedBlade(_localEnd, glintDir, Mathf.Lerp(26f, 64f, sweep), Mathf.Lerp(4.2f, 1.2f, u), WithAlpha(BonePale, 0.92f * alpha));
    }

    private void DrawSpinningPowderKeg(Vector2 center, float radius, float rot, float alpha)
    {
        DrawRotatedRect(center, radius * 1.45f, radius * 1.15f, rot, WithAlpha(WalnutDark, alpha));
        DrawRotatedRect(center, radius * 1.26f, radius * 0.88f, rot, WithAlpha(WalnutMid, alpha));
        // Twin dark iron barrel hoops
        Vector2 axis = Vector2.FromAngle(rot);
        DrawRotatedRect(center - axis * (radius * 0.36f), radius * 0.22f, radius * 1.16f, rot, WithAlpha(DarkIron, alpha));
        DrawRotatedRect(center + axis * (radius * 0.36f), radius * 0.22f, radius * 1.16f, rot, WithAlpha(DarkIron, alpha));
        // Sizzling golden fuse flare at top stave
        Vector2 fuseTip = center + Vector2.FromAngle(rot - Mathf.Pi * 0.5f) * (radius * 0.85f);
        DrawDiamond(fuseTip, 8.5f, WithAlpha(BurstOrange, 0.92f * alpha));
        DrawDiamond(fuseTip, 4.8f, WithAlpha(BurstCore, 0.98f * alpha));
    }

    private void DrawSpikeTriangle(Vector2 origin, float angle, float length, float halfBaseWidth, Color color)
    {
        if (length < 2f || halfBaseWidth < 0.6f || color.A <= 0.005f)
            return;

        Vector2 dir = Vector2.FromAngle(angle);
        Vector2 n = new(-dir.Y, dir.X);
        _triBuf[0] = origin + n * halfBaseWidth;
        _triBuf[1] = origin + dir * length;
        _triBuf[2] = origin - n * halfBaseWidth;
        DrawColoredPolygon(_triBuf, color);
    }

    private void DrawRegularOctagon(Vector2 center, float radius, Color color)
    {
        if (radius < 2f || color.A <= 0.005f)
            return;

        for (int i = 0; i < 8; i++)
        {
            float a = i * (Mathf.Tau / 8f) + Mathf.Pi / 8f;
            _octBuf[i] = center + Vector2.FromAngle(a) * radius;
        }
        DrawColoredPolygon(_octBuf, color);
    }

    private void DrawRotatedRect(Vector2 center, float width, float height, float angle, Color color)
    {
        if (width < 1f || height < 1f || color.A <= 0.005f)
            return;

        Vector2 d = Vector2.FromAngle(angle) * (width * 0.5f);
        Vector2 n = new Vector2(-MathF.Sin(angle), MathF.Cos(angle)) * (height * 0.5f);
        _quadBuf[0] = center - d - n;
        _quadBuf[1] = center + d - n;
        _quadBuf[2] = center + d + n;
        _quadBuf[3] = center - d + n;
        DrawColoredPolygon(_quadBuf, color);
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
            float halfW = Mathf.Clamp(peakWidth * 0.5f * MathF.Pow(env, 0.82f), 0.45f, maxHalfW);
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

    private void DrawTaperedBlade(Vector2 center, Vector2 dir, float halfLen, float halfW, Color color)
    {
        if (halfLen < 1f || halfW < 0.5f || color.A <= 0.005f)
            return;

        Vector2 n = new(-dir.Y, dir.X);
        _quadBuf[0] = center - dir * halfLen;
        _quadBuf[1] = center - dir * (halfLen * 0.18f) + n * halfW;
        _quadBuf[2] = center + dir * halfLen;
        _quadBuf[3] = center + dir * (halfLen * 0.18f) - n * halfW;
        DrawColoredPolygon(_quadBuf, color);
    }

    private void DrawEllipsePoly(Vector2 center, float rx, float ry, int segments, Color color)
    {
        if (segments < 6 || rx < 1f || ry < 1f || color.A <= 0.005f)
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

    private void DrawDiamond(Vector2 center, float size, Color color)
    {
        if (size < 0.8f || color.A <= 0.005f)
            return;

        _quadBuf[0] = center + new Vector2(0f, -size * 1.2f);
        _quadBuf[1] = center + new Vector2(size * 0.8f, 0f);
        _quadBuf[2] = center + new Vector2(0f, size * 1.2f);
        _quadBuf[3] = center + new Vector2(-size * 0.8f, 0f);
        DrawColoredPolygon(_quadBuf, color);
    }

    private static Vector2 EvalArc(Vector2 start, Vector2 end, float t, float lift)
    {
        float ct = Mathf.Clamp(t, 0f, 1f);
        return start.Lerp(end, ct) + new Vector2(0f, -MathF.Sin(ct * MathF.PI) * lift);
    }

    private static Color WithAlpha(Color c, float a)
        => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));
}
