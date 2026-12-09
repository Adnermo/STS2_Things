using System;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Config;
using STS2_Things.Platform;

namespace STS2_Things.Visuals;

/// <summary>
/// V2 Optical Cathedral Prism Refraction VFX linking a struck Stained-Glass Sparrow to the teammate
/// receiving the refracted half of an attack.
///
/// Combines three physically cohesive optical layers (zero RNG or gameplay impact):
///   1. GPU Continuous Chromatic Dispersion Beam (<c>prism_refraction_beam.gdshader</c>):
///      physical ruby-gold-ivory-cyan-cobalt wavelength fan across an arched light ray, racing caustic
///      filaments, twin diverging split sub-rays, blazing spearhead whip-crack, and sparkling crystal dissolve.
///   2. GPU Cut-Crystal Cathedral Rose-Window Bursts (<c>prism_refraction_burst.gdshader</c>):
///      source deflection prism flare + target chromatic-aberration octagonal shockwave &amp; directional lens flare.
///   3. Hand-faceted Leaded Stained-Glass Splinters &amp; Prism Motes (<c>_Draw</c>):
///      beveled pewter-framed jewel glass shards tumbling physically off the source &amp; target with specular glints,
///      plus a subtle cathedral resonance pulse across <see cref="NJourneyCorridorBackground"/> stained-glass windows!
/// </summary>
public partial class NPrismRefractionBeamVfx : Node2D
{
    public const float Duration = 0.58f;
    private const float ImpactDelay = 0.105f;
    private const float SourceBurstDuration = 0.34f;
    private const float TargetBurstDuration = 0.44f;

    private const string BeamShaderPath = "res://shaders/vfx/prism_refraction_beam.gdshader";
    private const string BeamLowPerfShaderPath = "res://shaders/vfx/prism_refraction_beam_lowperf.gdshader";
    private const string BurstShaderPath = "res://shaders/vfx/prism_refraction_burst.gdshader";
    private const string BurstLowPerfShaderPath = "res://shaders/vfx/prism_refraction_burst_lowperf.gdshader";

    private static readonly StringName ParamP0Uv = "p0_uv";
    private static readonly StringName ParamP1Uv = "p1_uv";
    private static readonly StringName ParamP2Uv = "p2_uv";
    private static readonly StringName ParamRectSize = "rect_size";
    private static readonly StringName ParamProgress = "progress";
    private static readonly StringName ParamAgeSec = "age_sec";
    private static readonly StringName ParamImpactAngle = "impact_angle";
    private static readonly StringName ParamIsTargetMode = "is_target_mode";

    private static readonly Color LeadFrame = new(0.11f, 0.12f, 0.17f, 1f);
    private static readonly Color RubyPane = new(0.92f, 0.17f, 0.30f, 1f);
    private static readonly Color AmberPane = new(0.98f, 0.74f, 0.22f, 1f);
    private static readonly Color CyanPane = new(0.20f, 0.78f, 0.96f, 1f);
    private static readonly Color CobaltPane = new(0.28f, 0.42f, 0.96f, 1f);
    private static readonly Color VioletPane = new(0.66f, 0.34f, 0.92f, 1f);
    private static readonly Color SpecularIvory = new(1.00f, 0.99f, 0.95f, 1f);
    private static readonly Color[] ShardPalette = [RubyPane, AmberPane, CyanPane, CobaltPane, VioletPane];

    private static Shader? _beamShader;
    private static Shader? _beamLowPerfShader;
    private static Shader? _burstShader;
    private static Shader? _burstLowPerfShader;

    private readonly struct ShardSpec
    {
        public readonly float Delay;
        public readonly float Lifetime;
        public readonly Vector2 Origin;
        public readonly Vector2 Velocity;
        public readonly float Gravity;
        public readonly float Size;
        public readonly float BaseAngle;
        public readonly float Spin;
        public readonly Color GlassColor;
        public readonly bool IsSpark;

        public ShardSpec(
            float delay,
            float lifetime,
            Vector2 origin,
            Vector2 velocity,
            float gravity,
            float size,
            float baseAngle,
            float spin,
            Color glassColor,
            bool isSpark)
        {
            Delay = delay;
            Lifetime = lifetime;
            Origin = origin;
            Velocity = velocity;
            Gravity = gravity;
            Size = size;
            BaseAngle = baseAngle;
            Spin = spin;
            GlassColor = glassColor;
            IsSpark = isSpark;
        }
    }

    private Vector2 _from;
    private Vector2 _to;
    private Vector2 _mid;
    private float _age;
    private float _arcHeight;
    private float _impactAngle;

    private ColorRect? _beamRect;
    private ShaderMaterial? _beamMat;
    private ColorRect? _srcBurstRect;
    private ShaderMaterial? _srcBurstMat;
    private ColorRect? _tgtBurstRect;
    private ShaderMaterial? _tgtBurstMat;
    private ShardSpec[] _shards = [];
    private readonly Vector2[] _cradlePts = new Vector2[15];
    private readonly Vector2[] _shardLeadPts = new Vector2[4];
    private readonly Vector2[] _shardPanePts = new Vector2[4];
    private readonly Vector2[] _shardGlintPts = new Vector2[3];
    private readonly Vector2[] _sparkPts = new Vector2[8];

    /// <summary>When true (preview capture only), automatic _Process is disabled so caller steps exact dt.</summary>
    public bool ManualStepOnly { get; set; }

    public static NPrismRefractionBeamVfx? Play(Creature source, Creature target)
    {
        var room = NCombatRoom.Instance;
        if (room == null)
            return null;

        var sourceNode = Sts2VersionSeam.GetCreatureNode(source) ?? source.GetCreatureNode();
        var targetNode = Sts2VersionSeam.GetCreatureNode(target) ?? target.GetCreatureNode();
        if (sourceNode == null || targetNode == null)
            return null;

        if (room.Background is NJourneyCorridorBackground bg && GodotObject.IsInstanceValid(bg))
            bg.PulseStainedGlassRefraction(0.75f);

        // Anchor the source prism deflection burst right off the sparrow's front twin-wing shield!
        Vector2 from = sourceNode.VfxSpawnPosition + new Vector2(-18f, -6f);
        Vector2 to = targetNode.VfxSpawnPosition;
        return PlayAt(room.CombatVfxContainer, from, to);
    }

    public static NPrismRefractionBeamVfx? PlayAt(
        Node? container,
        Vector2 from,
        Vector2 to,
        bool addImmediately = false,
        bool manualStepOnly = false)
    {
        if (container == null || !GodotObject.IsInstanceValid(container))
            return null;

        float dist = from.DistanceTo(to);
        var effect = new NPrismRefractionBeamVfx
        {
            _from = from,
            _to = to,
            _arcHeight = Mathf.Clamp(dist * 0.17f, 28f, 78f),
            ZAsRelative = true,
            ZIndex = 4,
            ManualStepOnly = manualStepOnly,
        };
        if (addImmediately)
        {
            container.AddChild(effect);
        }
        else
        {
            container.AddChildSafely(effect);
        }
        return effect;
    }

    public override void _Ready()
    {
        Vector2 p0 = ToLocal(_from);
        Vector2 p2 = ToLocal(_to);
        _mid = (p0 + p2) * 0.5f + Vector2.Up * _arcHeight;
        Vector2 impactTan = (p2 - _mid);
        if (impactTan.LengthSquared() < 0.01f)
            impactTan = p2 - p0;
        _impactAngle = impactTan.LengthSquared() > 0.01f ? impactTan.Angle() : 0f;

        BuildGpuLayers(p0, _mid, p2);
        BuildDeterministicShards(p0, _mid, p2);
        SyncUniforms();
        QueueRedraw();
    }

    public void Advance(float deltaSeconds)
    {
        _age += deltaSeconds;
        if (_age >= Duration)
        {
            this.QueueFreeSafely();
            return;
        }
        SyncUniforms();
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (ManualStepOnly)
            return;
        Advance((float)delta);
    }

    private static Shader? EnsureValidShader(ref Shader? field, string path)
    {
        if (field != null && GodotObject.IsInstanceValid(field))
            return field;

        field = null;
        if (string.IsNullOrWhiteSpace(path) || !ResourceLoader.Exists(path))
            return null;

        Shader? loaded = ResourceLoader.Load<Shader>(path, cacheMode: ResourceLoader.CacheMode.Reuse);
        if (loaded == null || !GodotObject.IsInstanceValid(loaded))
            loaded = ResourceLoader.Load<Shader>(path, cacheMode: ResourceLoader.CacheMode.Ignore);

        field = loaded != null && GodotObject.IsInstanceValid(loaded) ? loaded : null;
        return field;
    }

    private void BuildGpuLayers(Vector2 p0, Vector2 p1, Vector2 p2)
    {
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        Shader? beamShader = lowPerf
            ? EnsureValidShader(ref _beamLowPerfShader, BeamLowPerfShaderPath) ?? EnsureValidShader(ref _beamShader, BeamShaderPath)
            : EnsureValidShader(ref _beamShader, BeamShaderPath);
        Shader? burstShader = lowPerf
            ? EnsureValidShader(ref _burstLowPerfShader, BurstLowPerfShaderPath) ?? EnsureValidShader(ref _burstShader, BurstShaderPath)
            : EnsureValidShader(ref _burstShader, BurstShaderPath);

        // 1. Continuous GPU chromatic dispersion beam rect framing the quadratic Bezier arc cleanly
        if (beamShader != null)
        {
            const float pad = 92f;
            float minX = MathF.Min(p0.X, MathF.Min(p1.X, p2.X)) - pad;
            float maxX = MathF.Max(p0.X, MathF.Max(p1.X, p2.X)) + pad;
            float minY = MathF.Min(p0.Y, MathF.Min(p1.Y, p2.Y)) - pad;
            float maxY = MathF.Max(p0.Y, MathF.Max(p1.Y, p2.Y)) + pad;
            Vector2 rectPos = new(minX, minY);
            Vector2 rectSize = new(MathF.Max(maxX - minX, 32f), MathF.Max(maxY - minY, 32f));

            _beamMat = new ShaderMaterial
            {
                Shader = beamShader,
                ResourceLocalToScene = true,
            };
            _beamMat.SetShaderParameter(ParamP0Uv, (p0 - rectPos) / rectSize);
            _beamMat.SetShaderParameter(ParamP1Uv, (p1 - rectPos) / rectSize);
            _beamMat.SetShaderParameter(ParamP2Uv, (p2 - rectPos) / rectSize);
            _beamMat.SetShaderParameter(ParamRectSize, rectSize);

            _beamRect = new ColorRect
            {
                Name = "PrismDispersionBeam",
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = rectPos,
                Size = rectSize,
                Material = _beamMat,
                Color = Colors.White,
                ZIndex = 1,
            };
            AddChild(_beamRect);
        }

        // 2. Source deflection rose-window prism burst + Target impact chromatic shockwave
        if (burstShader != null)
        {
            const float srcSize = 186f;
            _srcBurstMat = new ShaderMaterial
            {
                Shader = burstShader,
                ResourceLocalToScene = true,
            };
            _srcBurstMat.SetShaderParameter(ParamImpactAngle, (p1 - p0).Angle());
            _srcBurstMat.SetShaderParameter(ParamIsTargetMode, 0.0f);
            _srcBurstRect = new ColorRect
            {
                Name = "SourcePrismBurst",
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = p0 - new Vector2(srcSize * 0.5f, srcSize * 0.5f),
                Size = new Vector2(srcSize, srcSize),
                Material = _srcBurstMat,
                Color = Colors.White,
                ZIndex = 2,
            };
            AddChild(_srcBurstRect);

            const float tgtSize = 236f;
            _tgtBurstMat = new ShaderMaterial
            {
                Shader = burstShader,
                ResourceLocalToScene = true,
            };
            _tgtBurstMat.SetShaderParameter(ParamImpactAngle, _impactAngle);
            _tgtBurstMat.SetShaderParameter(ParamIsTargetMode, 1.0f);
            _tgtBurstRect = new ColorRect
            {
                Name = "TargetPrismBurst",
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = p2 - new Vector2(tgtSize * 0.5f, tgtSize * 0.5f),
                Size = new Vector2(tgtSize, tgtSize),
                Material = _tgtBurstMat,
                Color = Colors.White,
                ZIndex = 2,
                Visible = false,
            };
            AddChild(_tgtBurstRect);
        }
    }

    private void BuildDeterministicShards(Vector2 p0, Vector2 p1, Vector2 p2)
    {
        // Deterministic purely visual beveled stained-glass splinters & floating prism motes (zero gameplay RNG!)
        Vector2 launchDir = (p1 - p0).Normalized();
        if (launchDir.LengthSquared() < 0.001f)
            launchDir = Vector2.Right;
        Vector2 hitDir = (p2 - p1).Normalized();
        if (hitDir.LengthSquared() < 0.001f)
            hitDir = Vector2.Right;

        // 5 source deflection shards + 5 traveling mid-arc sparks + 10 target impact cathedral glass splinters
        var list = new ShardSpec[20];
        int idx = 0;

        // Source deflection splinters radiating from the struck sparrow's rose window
        for (int i = 0; i < 5; i++)
        {
            float spread = (i - 2) * 0.58f;
            Vector2 v = launchDir.Rotated(spread) * (78f + (i % 3) * 26f) + Vector2.Up * 24f;
            list[idx++] = new ShardSpec(
                delay: 0.01f + i * 0.012f,
                lifetime: 0.34f,
                origin: p0 + launchDir.Rotated(spread) * 8f,
                velocity: v,
                gravity: 190f,
                size: 8.5f - (i % 2) * 1.8f,
                baseAngle: spread * 1.3f,
                spin: (i % 2 == 0 ? 1f : -1f) * (4.2f + i * 0.6f),
                glassColor: ShardPalette[i % ShardPalette.Length],
                isSpark: false);
        }

        // Mid-arc drifting chromatic dust motes left in the beam's crystalline wake
        for (int i = 0; i < 5; i++)
        {
            float s = 0.18f + i * 0.16f;
            Vector2 pt = EvalQuad(p0, p1, p2, s);
            float side = (i % 2 == 0 ? 1f : -1f);
            Vector2 norm = new(-hitDir.Y, hitDir.X);
            list[idx++] = new ShardSpec(
                delay: 0.05f + s * 0.14f,
                lifetime: 0.36f,
                origin: pt + norm * (side * 6f),
                velocity: norm * (side * (32f + i * 7f)) + Vector2.Up * (22f + (i % 3) * 12f),
                gravity: 40f,
                size: 4.8f + (i % 2) * 1.4f,
                baseAngle: s * 4.0f,
                spin: side * 3.0f,
                glassColor: ShardPalette[(i + 1) % ShardPalette.Length],
                isSpark: true);
        }

        // Target impact stained-glass shards bursting dramatically outward & forward along the refracted hit!
        for (int i = 0; i < 10; i++)
        {
            float frac = i / 10f;
            float ang = _impactAngle + (frac - 0.5f) * Mathf.Tau * 0.92f + ((i % 2 == 0) ? 0.18f : -0.14f);
            float speed = (i < 6) ? (132f + (i % 3) * 34f) : (74f + (i % 2) * 28f);
            Vector2 v = Vector2.FromAngle(ang) * speed + Vector2.Up * 36f;
            bool spark = i >= 7;
            list[idx++] = new ShardSpec(
                delay: ImpactDelay + (i % 3) * 0.012f,
                lifetime: spark ? 0.42f : 0.45f,
                origin: p2 + Vector2.FromAngle(ang) * 10f,
                velocity: v,
                gravity: spark ? 55f : 270f,
                size: spark ? 5.2f : (10.5f - (i % 3) * 1.9f),
                baseAngle: ang,
                spin: (i % 2 == 0 ? 1f : -1f) * (5.4f + (i % 4) * 1.4f),
                glassColor: ShardPalette[(i + 2) % ShardPalette.Length],
                isSpark: spark);
        }

        _shards = list;
    }

    private void SyncUniforms()
    {
        float u = Mathf.Clamp(_age / Duration, 0f, 1f);
        if (_beamMat != null && GodotObject.IsInstanceValid(_beamMat))
        {
            _beamMat.SetShaderParameter(ParamProgress, u);
            _beamMat.SetShaderParameter(ParamAgeSec, _age);
        }

        if (_srcBurstRect != null && GodotObject.IsInstanceValid(_srcBurstRect) &&
            _srcBurstMat != null && GodotObject.IsInstanceValid(_srcBurstMat))
        {
            float su = _age / SourceBurstDuration;
            bool visible = su >= 0f && su < 1f;
            _srcBurstRect.Visible = visible;
            if (visible)
                _srcBurstMat.SetShaderParameter(ParamProgress, Mathf.Clamp(su, 0f, 1f));
        }

        if (_tgtBurstRect != null && GodotObject.IsInstanceValid(_tgtBurstRect) &&
            _tgtBurstMat != null && GodotObject.IsInstanceValid(_tgtBurstMat))
        {
            float tu = (_age - ImpactDelay) / TargetBurstDuration;
            bool visible = tu >= 0f && tu < 1f;
            _tgtBurstRect.Visible = visible;
            if (visible)
                _tgtBurstMat.SetShaderParameter(ParamProgress, Mathf.Clamp(tu, 0f, 1f));
        }
    }

    public override void _Draw()
    {
        // Subtle dark pewter optical contrast cradle beneath the additive dispersion arc so
        // jewel-colored light stays razor-legible even over bright sunlit flagstones
        float u = Mathf.Clamp(_age / Duration, 0f, 1f);
        float headT = Mathf.SmoothStep(0f, 0.13f, _age);
        float cradleFade = (1f - Mathf.SmoothStep(0.24f, 0.50f, _age)) * headT;
        if (cradleFade > 0.02f)
        {
            Vector2 p0 = ToLocal(_from);
            Vector2 p2 = ToLocal(_to);
            const int segs = 14;
            for (int i = 0; i <= segs; i++)
            {
                float s = (i / (float)segs) * headT;
                _cradlePts[i] = EvalQuad(p0, _mid, p2, s);
            }
            DrawPolyline(_cradlePts, WithAlpha(LeadFrame, 0.22f * cradleFade), 26f * (1f - 0.25f * u), antialiased: true);
        }

        // Render hand-faceted leaded stained-glass splinters & glittering prism motes
        for (int i = 0; i < _shards.Length; i++)
        {
            ShardSpec s = _shards[i];
            float dt = _age - s.Delay;
            if (dt <= 0f || dt >= s.Lifetime)
                continue;

            float lu = dt / s.Lifetime;
            float fade = (1f - Mathf.SmoothStep(0.36f, 1.0f, lu)) * Mathf.SmoothStep(0f, 0.08f, lu);
            if (fade < 0.01f)
                continue;

            // Air drag deceleration + gentle gravity gives real crisp glass-shard weight!
            float dragT = dt * (1f - 0.32f * lu);
            Vector2 pos = s.Origin + s.Velocity * dragT + Vector2.Down * (0.5f * s.Gravity * dt * dt);
            float rot = s.BaseAngle + s.Spin * dt;
            float sz = s.Size * (1f - 0.28f * lu);

            if (s.IsSpark)
            {
                float twinkle = 0.65f + 0.35f * MathF.Sin(dt * 28f + i * 2.1f);
                DrawSparkCross(pos, sz * twinkle, WithAlpha(s.GlassColor, 0.90f * fade), rot);
                DrawSparkCross(pos, sz * 0.52f * twinkle, WithAlpha(SpecularIvory, 0.96f * fade), rot + 0.785f);
            }
            else
            {
                DrawLeadedGlassShard(pos, sz, rot, s.GlassColor, fade);
            }
        }
    }

    private void DrawLeadedGlassShard(Vector2 center, float size, float rot, Color glassCol, float alpha)
    {
        // Elongated kite-cut cathedral stained-glass splinter with dark pewter lead bezel + specular facet!
        ReadOnlySpan<Vector2> unit =
        [
            new(1.55f, 0.00f),
            new(0.18f, 0.66f),
            new(-1.10f, 0.16f),
            new(-0.22f, -0.62f),
        ];

        float cs = MathF.Cos(rot);
        float sn = MathF.Sin(rot);

        for (int i = 0; i < 4; i++)
        {
            Vector2 v = unit[i];
            Vector2 r = new(v.X * cs - v.Y * sn, v.X * sn + v.Y * cs);
            _shardLeadPts[i] = center + r * (size + 2.1f);
            _shardPanePts[i] = center + r * size;
        }
        // Bright specular triangle catching the upper-right facet of the spinning glass shard
        _shardGlintPts[0] = center + new Vector2(1.25f * cs, 1.25f * sn) * size;
        _shardGlintPts[1] = center + new Vector2(0.18f * cs - 0.52f * sn, 0.18f * sn + 0.52f * cs) * size;
        _shardGlintPts[2] = center;

        DrawColoredPolygon(_shardLeadPts, WithAlpha(LeadFrame, 0.88f * alpha));
        DrawColoredPolygon(_shardPanePts, WithAlpha(glassCol, 0.95f * alpha));
        DrawColoredPolygon(_shardGlintPts, WithAlpha(SpecularIvory, 0.78f * alpha));
    }

    private void DrawSparkCross(Vector2 center, float radius, Color color, float rot)
    {
        for (int i = 0; i < 8; i++)
        {
            float a = rot + i * (Mathf.Pi * 0.25f);
            float r = (i % 2 == 0) ? radius * 1.45f : radius * 0.26f;
            _sparkPts[i] = center + new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r);
        }
        DrawColoredPolygon(_sparkPts, color);
    }

    private static Vector2 EvalQuad(Vector2 p0, Vector2 p1, Vector2 p2, float t)
    {
        float it = 1f - t;
        return it * it * p0 + 2f * it * t * p1 + t * t * p2;
    }

    private static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));
}
