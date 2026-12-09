using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace STS2_Things.Visuals;

/// <summary>
/// Living 9 FPS Synthetic Cubism gallery aura &amp; attack VFX mounted on 想象之兽's
/// <see cref="NCreature"/> while in Picasso Form:
///   - Persistent behind-body halo: rotating hollow Cubist Eye prismatic ring + flanking
///     Fractured Guitar &amp; Sun-Moon Medallion + 5 orbiting geometric shards &amp; doves quantized at 9 FPS,
///     with reactive attack/cast/hurt angular facet pulses (<see cref="TriggerPulse"/>).
///   - <see cref="PlayPerspectiveCleaveVfx"/>: 2-beat Synthetic Cubism crescent prism cleave (beat 0:
///     top-right -> bottom-left cleave + diamond flash; beat 1: counter-diagonal heavy twin-crescent
///     shatter + expanding 9-sided stained-glass polygon).
///   - <see cref="PlayPrismBurstVfx"/>: bursts tumbling geometric shards, doves &amp; blades outward
///     during Cubist Facets, Prism Refract, or radial style transitions.
///   - <see cref="PlayPrismRefractLanceVfx"/>: 12-FPS segmented angular leaded stained-glass prism
///     lance firing from the Boss's frontal eye/maw through the target, detonating into an 11-sided
///     diamond shockwave &amp; charcoal fracture lines.
///   - <see cref="PlayHurtPrismSplashVfx"/>: 11-FPS hurt reaction shatter burst of 8 Cubist shards
///     and angular geometric crack lines radiating from the Boss.
/// </summary>
public partial class NPicassoBeastTheatreProps : Node2D
{
    public const string NodeName = "PicassoBeastTheatreProps";
    private const float CubismFps = 9.0f;

    private Sprite2D? _haloRing;
    private Sprite2D? _guitarFlank;
    private Sprite2D? _medallionFlank;
    private readonly Sprite2D?[] _orbitShards = new Sprite2D?[5];

    private float _elapsed;
    private float _visibilityAlpha;
    private float? _morphRevealOverride;
    private bool _active;
    private float? _deterministicTime;
    private float _pulseEnergy;
    private float _pulseFacetStep;
    private float _hurtFlash;

    private bool _hasPoseCache;
    private float _lastPoseQt = float.NaN;
    private float _lastPoseFacetSteps = float.NaN;
    private int _lastPoseJitterParity;
    private float _lastPoseAlpha = float.NaN;
    private float _lastPosePulse = float.NaN;
    private float _lastPoseHurt = float.NaN;
    private bool _lastPoseMorphMode;

    public bool IsPicassoAuraActive => _active;

    public static NPicassoBeastTheatreProps? SyncOnCreature(NCreature creatureNode, bool active, float strength01 = 1.0f)
    {
        if (!GodotObject.IsInstanceValid(creatureNode))
            return null;

        NPicassoBeastTheatreProps? existing = creatureNode.GetNodeOrNull<NPicassoBeastTheatreProps>(NodeName);
        if (existing == null || !GodotObject.IsInstanceValid(existing))
        {
            if (!active)
                return null;

            existing = new NPicassoBeastTheatreProps
            {
                Name = NodeName,
                Position = new Vector2(14f, -332f),
                ZIndex = -1,
            };
            creatureNode.AddChild(existing);
            creatureNode.MoveChild(existing, 0);
        }

        existing.SetAuraActive(active, strength01);
        return existing;
    }

    public static NPicassoBeastTheatreProps? AttachOnVisualHost(Node2D host, Vector2 localCenter, bool active = true)
    {
        if (!GodotObject.IsInstanceValid(host))
            return null;

        NPicassoBeastTheatreProps? existing = host.GetNodeOrNull<NPicassoBeastTheatreProps>(NodeName);
        if (existing == null || !GodotObject.IsInstanceValid(existing))
        {
            existing = new NPicassoBeastTheatreProps
            {
                Name = NodeName,
                Position = localCenter,
                ZIndex = -1,
            };
            host.AddChild(existing);
            host.MoveChild(existing, 0);
        }

        existing.SetAuraActive(active, 1.0f);
        return existing;
    }

    public override void _Ready()
    {
        BuildSprites();
        ApplyPose(0f, force: true);
        SetVisibleGuarded(_visibilityAlpha > 0.005f);
        SyncProcessState();
    }

    private void BuildSprites()
    {
        _haloRing = CreateSprite(NPicassoTheatreStage.HaloRingTexPath, Vector2.Zero, new Vector2(0.92f, 0.92f), 0.78f);
        _guitarFlank = CreateSprite(NPicassoTheatreStage.GuitarCutoutTexPath, new Vector2(154f, -72f), new Vector2(0.54f, 0.54f), 0.86f);
        _medallionFlank = CreateSprite(NPicassoTheatreStage.SunMoonMedallionTexPath, new Vector2(-158f, 44f), new Vector2(0.50f, 0.50f), 0.88f);

        string[] orbitPaths =
        [
            NPicassoTheatreStage.PrismShardTexPath,
            NPicassoTheatreStage.DoveWingTexPath,
            NPicassoTheatreStage.CleaveBladeTexPath,
            NPicassoTheatreStage.PrismShardTexPath,
            NPicassoTheatreStage.DoveWingTexPath,
        ];
        for (int i = 0; i < _orbitShards.Length; i++)
        {
            _orbitShards[i] = CreateSprite(orbitPaths[i], Vector2.Zero, new Vector2(0.42f, 0.42f), 0.92f);
        }
    }

    private Sprite2D? CreateSprite(string path, Vector2 pos, Vector2 scale, float alpha)
    {
        Texture2D? tex = LoadTex(path);
        if (tex == null)
            return null;

        var sprite = new Sprite2D
        {
            Texture = tex,
            Position = pos,
            Scale = scale,
            Modulate = new Color(1f, 0.99f, 0.96f, alpha),
        };
        AddChild(sprite);
        return sprite;
    }

    private void SetVisibleGuarded(bool want)
    {
        if (Visible != want)
            Visible = want;
    }

    private bool ShouldProcess()
    {
        if (_deterministicTime.HasValue)
            return false;
        if (_morphRevealOverride.HasValue)
            return _morphRevealOverride.Value > 0.001f || _pulseEnergy > 0.001f || _hurtFlash > 0.001f;
        return _active || _visibilityAlpha > 0.001f || _pulseEnergy > 0.001f || _hurtFlash > 0.001f;
    }

    private void SyncProcessState()
    {
        bool want = ShouldProcess();
        if (IsProcessing() != want)
            SetProcess(want);
    }

    public void SetAuraActive(bool active, float strength01 = 1.0f)
    {
        _active = active;
        if (_morphRevealOverride.HasValue)
        {
            ApplyMorphRevealState(_morphRevealOverride.Value);
            SyncProcessState();
            return;
        }

        if (_deterministicTime.HasValue)
        {
            _visibilityAlpha = active ? Mathf.Clamp(strength01, 0f, 1f) : 0f;
            SetVisibleGuarded(_visibilityAlpha > 0.01f);
            ApplyPose(_deterministicTime.Value, force: true);
        }
        else if (active && !Visible)
        {
            SetVisibleGuarded(true);
        }

        SyncProcessState();
    }

    /// <summary>
    /// Triggers a reactive Synthetic Cubism aura pulse on attacks, casts, or incoming damage:
    /// snaps the hollow Cubist Eye Halo through extra angular facet steps, kicks its scale (+14%),
    /// jitters the flanking guitar &amp; sun-moon medallion dramatically, and flashes warm cadmium-vermilion!
    /// </summary>
    public void TriggerPulse(float intensity = 1.0f, bool isHurt = false)
    {
        float clamped = Mathf.Clamp(intensity, 0.1f, 1.5f);
        _pulseEnergy = Mathf.Clamp(Mathf.Max(_pulseEnergy, clamped), 0f, 1.5f);
        _pulseFacetStep += isHurt ? 2.0f : 1.0f;
        if (isHurt)
        {
            _hurtFlash = Mathf.Clamp(Mathf.Max(_hurtFlash, clamped), 0f, 1.5f);
        }

        if (Visible)
        {
            ApplyPose(_deterministicTime ?? _elapsed, force: true);
        }

        SyncProcessState();
    }

    public void SetMorphReveal(float? reveal01)
    {
        _morphRevealOverride = reveal01.HasValue ? Mathf.Clamp(reveal01.Value, 0f, 1f) : null;
        if (_morphRevealOverride.HasValue)
        {
            ApplyMorphRevealState(_morphRevealOverride.Value);
        }
        else
        {
            _visibilityAlpha = _active ? 1f : 0f;
            SetVisibleGuarded(_visibilityAlpha > 0.01f);
            ApplyPose(_deterministicTime ?? _elapsed, force: true);
        }

        SyncProcessState();
    }

    private void ApplyMorphRevealState(float reveal01)
    {
        _visibilityAlpha = reveal01;
        SetVisibleGuarded(reveal01 > 0.01f);
        ApplyPose(_deterministicTime ?? _elapsed, force: true);
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTime = timeSeconds;
        if (timeSeconds.HasValue)
        {
            _visibilityAlpha = _morphRevealOverride ?? (_active ? 1f : 0f);
            SetVisibleGuarded(_visibilityAlpha > 0.01f);
            ApplyPose(timeSeconds.Value, force: true);
        }

        SyncProcessState();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (!_deterministicTime.HasValue)
        {
            _elapsed += dt;
            if (_pulseEnergy > 0.001f)
            {
                _pulseFacetStep += dt * _pulseEnergy * 6.0f;
                _pulseEnergy = Mathf.MoveToward(_pulseEnergy, 0f, dt * 2.25f);
            }
            else
            {
                _pulseEnergy = 0f;
            }

            if (_hurtFlash > 0.001f)
            {
                _hurtFlash = Mathf.MoveToward(_hurtFlash, 0f, dt * 3.1f);
            }
            else
            {
                _hurtFlash = 0f;
            }

            if (_morphRevealOverride.HasValue)
            {
                _visibilityAlpha = _morphRevealOverride.Value;
                SetVisibleGuarded(_visibilityAlpha > 0.01f);
            }
            else
            {
                float target = _active ? 1f : 0f;
                _visibilityAlpha = Mathf.MoveToward(_visibilityAlpha, target, dt * 3.2f);
                if (!_active && _visibilityAlpha <= 0.001f)
                    _visibilityAlpha = 0f;
                SetVisibleGuarded(_visibilityAlpha > 0.005f);
            }
        }

        if (!ShouldProcess())
        {
            SetProcess(false);
            return;
        }

        if (!Visible || (!_deterministicTime.HasValue && !IsVisibleInTree()))
            return;

        ApplyPose(_deterministicTime ?? _elapsed, force: false);
    }

    private void ApplyPose(float t, bool force = false)
    {
        float qt = MathF.Floor(t * CubismFps) / CubismFps;
        float a = _visibilityAlpha;
        float pulseLevel = Mathf.Clamp(_pulseEnergy, 0f, 1.5f);
        float hurtLevel = Mathf.Clamp(_hurtFlash, 0f, 1.5f);
        float facetStepsExtra = MathF.Floor(_pulseFacetStep);
        bool morphMode = _morphRevealOverride.HasValue;
        int jitterStep = (int)MathF.Floor(t * 14.0f + facetStepsExtra);
        int effectiveJitterParity = pulseLevel > 0.0005f ? (jitterStep & 1) : 0;

        if (!force &&
            _hasPoseCache &&
            qt == _lastPoseQt &&
            facetStepsExtra == _lastPoseFacetSteps &&
            effectiveJitterParity == _lastPoseJitterParity &&
            morphMode == _lastPoseMorphMode &&
            MathF.Abs(a - _lastPoseAlpha) <= 0.0005f &&
            MathF.Abs(pulseLevel - _lastPosePulse) <= 0.0005f &&
            MathF.Abs(hurtLevel - _lastPoseHurt) <= 0.0005f)
        {
            return;
        }

        _hasPoseCache = true;
        _lastPoseQt = qt;
        _lastPoseFacetSteps = facetStepsExtra;
        _lastPoseJitterParity = effectiveJitterParity;
        _lastPoseAlpha = a;
        _lastPosePulse = pulseLevel;
        _lastPoseHurt = hurtLevel;
        _lastPoseMorphMode = morphMode;

        float haloScaleKick = 1.0f + 0.14f * Mathf.Clamp(pulseLevel, 0f, 1.25f);

        float bloomScale = _morphRevealOverride.HasValue ? Mathf.Lerp(0.22f, 1.0f, a) : (0.72f + 0.28f * a);
        float bloomRadial = _morphRevealOverride.HasValue ? Mathf.Lerp(0.20f, 1.0f, a) : 1.0f;

        Color baseTint = new(1f, 0.99f, 0.96f, 1f);
        Color cadmiumFlash = new(1.00f, 0.84f, 0.30f, 1f);
        Color vermilionFlash = new(0.98f, 0.36f, 0.22f, 1f);
        Color activeTint = pulseLevel > 0.001f
            ? baseTint.Lerp(cadmiumFlash, Mathf.Clamp(pulseLevel * 0.58f, 0f, 0.72f))
            : baseTint;
        if (hurtLevel > 0.001f)
        {
            activeTint = activeTint.Lerp(vermilionFlash, Mathf.Clamp(hurtLevel * 0.84f, 0f, 0.90f));
        }
        else if (pulseLevel > 0.32f)
        {
            activeTint = activeTint.Lerp(vermilionFlash, Mathf.Clamp((pulseLevel - 0.32f) * 0.44f, 0f, 0.44f));
        }

        // Quantized angular Cubist snap-jitter sign for flanking guitar & sun-moon medallion
        float jitterSign = (jitterStep & 1) == 0 ? 1f : -1f;

        if (_haloRing != null && GodotObject.IsInstanceValid(_haloRing))
        {
            float stepRot = MathF.Floor(qt * 0.45f * 16.0f + facetStepsExtra) / 16.0f;
            _haloRing.Rotation = stepRot * MathF.Tau;
            float pulse = (1.18f + 0.05f * MathF.Sin(qt * 2.4f)) * haloScaleKick;
            _haloRing.Scale = new Vector2(pulse, pulse) * bloomScale;
            _haloRing.Modulate = new Color(activeTint.R, activeTint.G, activeTint.B, Mathf.Min(1f, (0.80f + 0.16f * pulseLevel) * a));
        }

        if (_guitarFlank != null && GodotObject.IsInstanceValid(_guitarFlank))
        {
            float bob = MathF.Sin(qt * 2.1f) * 8f;
            Vector2 jitter = new(jitterSign * 17f * pulseLevel, -jitterSign * 13f * pulseLevel);
            _guitarFlank.Position = (new Vector2(154f, -72f + bob) + jitter) * bloomRadial;
            _guitarFlank.Rotation = -0.18f + MathF.Sin(qt * 1.9f) * 0.14f + jitterSign * 0.28f * pulseLevel;
            _guitarFlank.Scale = new Vector2(0.54f, 0.54f) * bloomScale * (1.0f + 0.11f * pulseLevel);
            _guitarFlank.Modulate = new Color(activeTint.R, activeTint.G, activeTint.B, Mathf.Min(1f, (0.86f + 0.12f * pulseLevel) * a));
        }

        if (_medallionFlank != null && GodotObject.IsInstanceValid(_medallionFlank))
        {
            float bob = MathF.Cos(qt * 2.3f) * 7f;
            Vector2 jitter = new(-jitterSign * 16f * pulseLevel, jitterSign * 14f * pulseLevel);
            _medallionFlank.Position = (new Vector2(-158f, 44f + bob) + jitter) * bloomRadial;
            _medallionFlank.Rotation = MathF.Sin(qt * 1.7f + 0.8f) * 0.16f - jitterSign * 0.30f * pulseLevel;
            _medallionFlank.Scale = new Vector2(0.50f, 0.50f) * bloomScale * (1.0f + 0.11f * pulseLevel);
            _medallionFlank.Modulate = new Color(activeTint.R, activeTint.G, activeTint.B, Mathf.Min(1f, (0.88f + 0.10f * pulseLevel) * a));
        }

        for (int i = 0; i < _orbitShards.Length; i++)
        {
            Sprite2D? shard = _orbitShards[i];
            if (shard == null || !GodotObject.IsInstanceValid(shard))
                continue;

            float orbitAng = qt * (0.82f + (i % 2) * 0.22f) + facetStepsExtra * 0.16f + i * (MathF.Tau / _orbitShards.Length);
            float rx = (224f + (i % 3) * 26f) * bloomRadial * (1.0f + 0.10f * pulseLevel);
            float ry = (118f + (i % 2) * 22f) * bloomRadial * (1.0f + 0.10f * pulseLevel);
            shard.Position = new Vector2(MathF.Cos(orbitAng) * rx, MathF.Sin(orbitAng) * ry);
            shard.Rotation = MathF.Sin(qt * 2.9f + i * 1.4f) * 0.58f + jitterSign * 0.18f * pulseLevel;
            float plane = 0.74f + 0.26f * MathF.Abs(MathF.Cos(qt * 2.4f + i));
            shard.Scale = new Vector2(0.42f, 0.42f * plane) * bloomScale * (1.0f + 0.08f * pulseLevel);
            shard.Modulate = new Color(activeTint.R, activeTint.G, activeTint.B, 0.92f * a);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float a = _visibilityAlpha;
        if (a <= 0.01f)
            return;

        float t = _deterministicTime ?? _elapsed;
        float qt = MathF.Floor(t * CubismFps) / CubismFps;
        float pulse = Mathf.Clamp(_pulseEnergy, 0f, 1.5f);
        float hurt = Mathf.Clamp(_hurtFlash, 0f, 1.5f);
        float facetStepsExtra = MathF.Floor(_pulseFacetStep);
        float bloom = _morphRevealOverride.HasValue ? Mathf.Lerp(0.22f, 1.0f, a) : (0.74f + 0.26f * a);
        float scale = (1.0f + 0.14f * Mathf.Clamp(pulse, 0f, 1.25f)) * bloom;

        Color terracotta = new(0.88f, 0.34f, 0.18f, 1f);
        Color cadmium = new(0.99f, 0.82f, 0.28f, 1f);
        Color cobalt = new(0.22f, 0.48f, 0.92f, 1f);
        Color viridian = new(0.16f, 0.56f, 0.52f, 1f);
        Color ivory = new(1.00f, 0.97f, 0.88f, 1f);
        Color charcoal = new(0.08f, 0.09f, 0.12f, 1f);

        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        // 1. Four shifting Synthetic Cubism multi-perspective translucent color planes behind the whale
        Color[] planeCols = _planeColsBuf;
        planeCols[0] = terracotta;
        planeCols[1] = cadmium;
        planeCols[2] = cobalt;
        planeCols[3] = viridian;
        for (int i = 0; i < 4; i++)
        {
            float baseAng = i * (MathF.PI * 0.5f) + 0.42f + MathF.Floor((qt * 0.32f + facetStepsExtra * 0.06f) * 12f) / 12f * MathF.Tau;
            float radial = (108f + (i % 2) * 32f + pulse * 26f) * bloom;
            Vector2 center = new(MathF.Cos(baseAng) * radial * 1.35f, MathF.Sin(baseAng) * radial * 0.72f);
            float pw = (74f + (i % 2) * 20f) * scale;
            float ph = (52f + ((i + 1) % 2) * 18f) * scale;
            float skew = (i % 2 == 0 ? 18f : -18f) * scale;
            Vector2 q0 = center + new Vector2(-pw + skew, -ph);
            Vector2 q1 = center + new Vector2(pw, -ph * 0.72f);
            Vector2 q2 = center + new Vector2(pw - skew, ph);
            Vector2 q3 = center + new Vector2(-pw * 0.86f, ph * 0.78f);
            Color pc = planeCols[i].Lerp(terracotta, hurt * 0.55f);
            _triBatch.AddQuad(canvasRid, q0, q1, q2, q3, new Color(pc.R, pc.G, pc.B, (0.24f + 0.16f * pulse) * a));
            _quadOutlineBuf[0] = q0; _quadOutlineBuf[1] = q1; _quadOutlineBuf[2] = q2; _quadOutlineBuf[3] = q3; _quadOutlineBuf[4] = q0;
            _triBatch.AddFeatheredPolyline(
                canvasRid,
                _quadOutlineBuf,
                5,
                2.4f,
                new Color(charcoal.R, charcoal.G, charcoal.B, (0.64f + 0.22f * pulse) * a),
                closed: true);
        }

        // 2. Dual counter-rotating Cubist perspective drafting triangles framing the hollow Eye Halo
        float triRotA = MathF.Floor((qt * 0.40f + facetStepsExtra * 0.07f) * 16f) / 16f * MathF.Tau;
        float triRotB = -triRotA * 1.25f + 0.52f;
        AddDraftTriangleBatched(canvasRid, 215f * scale, triRotA, new Color(cadmium.R, cadmium.G, cadmium.B, (0.48f + 0.28f * pulse) * a), 2.2f);
        AddDraftTriangleBatched(canvasRid, 184f * scale, triRotB, new Color(ivory.R, ivory.G, ivory.B, (0.40f + 0.28f * pulse) * a), 1.8f);

        // 3. Radiating charcoal & cadmium architectural construction lines + 6 snapping diamond catchlights
        for (int i = 0; i < 6; i++)
        {
            float ang = i * (MathF.Tau / 6f) + triRotA * 0.5f;
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            Vector2 p0 = dir * (112f * scale);
            Vector2 p1 = dir * ((238f + (i % 2) * 28f) * scale);
            Color lineCol = (i % 2 == 0) ? charcoal : cadmium;
            _triBatch.AddFeatheredSegment(canvasRid, p0, p1, 1.8f, new Color(lineCol.R, lineCol.G, lineCol.B, (0.34f + 0.26f * pulse) * a));

            // Snapping Cubist diamond catchlight riding along the construction ray
            float glintT = 0.5f + 0.5f * MathF.Sin(qt * 4.2f + i * 1.6f);
            Vector2 dPos = p0.Lerp(p1, 0.72f + 0.20f * glintT);
            float dr = (7.5f + 4.5f * glintT + 5.0f * pulse) * bloom;
            Vector2 d0 = dPos + new Vector2(0f, -dr);
            Vector2 d1 = dPos + new Vector2(dr * 0.72f, 0f);
            Vector2 d2 = dPos + new Vector2(0f, dr);
            Vector2 d3 = dPos + new Vector2(-dr * 0.72f, 0f);
            _triBatch.AddQuad(canvasRid, d0, d1, d2, d3, new Color(ivory.R, ivory.G, ivory.B, (0.68f + 0.28f * pulse) * a));
            _quadOutlineBuf[0] = d0; _quadOutlineBuf[1] = d1; _quadOutlineBuf[2] = d2; _quadOutlineBuf[3] = d3; _quadOutlineBuf[4] = d0;
            _triBatch.AddFeatheredPolyline(
                canvasRid,
                _quadOutlineBuf,
                5,
                1.5f,
                new Color(charcoal.R, charcoal.G, charcoal.B, 0.78f * a),
                closed: true);
        }

        _triBatch.Flush(canvasRid);
    }

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 3072);
    private readonly Vector2[] _quadOutlineBuf = new Vector2[5];
    private readonly Vector2[] _draftTriBuf = new Vector2[4];
    private readonly Color[] _planeColsBuf = new Color[4];

    private void AddDraftTriangleBatched(Rid canvasRid, float radius, float rotation, Color color, float width)
    {
        if (radius < 4f || color.A <= 0.004f)
            return;

        Vector2[] pts = _draftTriBuf;
        for (int i = 0; i < 3; i++)
        {
            float ang = rotation + i * (MathF.Tau / 3f);
            pts[i] = new Vector2(MathF.Cos(ang) * radius * 1.12f, MathF.Sin(ang) * radius * 0.84f);
        }
        pts[3] = pts[0];
        _triBatch.AddFeatheredPolyline(canvasRid, pts, 4, width, color, closed: true);
    }

    /// <summary>
    /// Fires a 2-beat Synthetic Cubism crescent prism cleave VFX in <c>CombatVfxContainer</c>
    /// whenever the Boss executes <c>PERSPECTIVE_CLEAVE_MOVE</c>:
    ///   - Beat 0: top-right -> bottom-left cleave + charcoal fractures + diamond flash + 8 shards + weak shake.
    ///   - Beat 1: counter-diagonal bottom-right -> top-left heavy twin-crescent shatter (1.18x) +
    ///     expanding 9-sided stained-glass shatter polygon + 12 shards &amp; dove wings + medium shake.
    /// </summary>
    public static void PlayPerspectiveCleaveVfx(NCreature? bossNode, NCreature? targetNode = null, int beat = 0)
    {
        int normalizedBeat = Math.Clamp(beat, 0, 2);
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode))
        {
            float pulse = normalizedBeat switch
            {
                0 => 0.80f,
                1 => 1.08f,
                _ => 1.38f,
            };
            bossNode.GetNodeOrNull<NPicassoBeastTheatreProps>(NodeName)
                ?.TriggerPulse(pulse, isHurt: false);
        }

        Control? container = NCombatRoom.Instance?.CombatVfxContainer;
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.IsInsideTree())
            return;

        Vector2 spawnGlobal = targetNode != null && GodotObject.IsInstanceValid(targetNode)
            ? targetNode.GlobalPosition + new Vector2(0f, -125f)
            : (bossNode != null && GodotObject.IsInstanceValid(bossNode)
                ? bossNode.GlobalPosition + new Vector2(-240f, -160f)
                : container.GetGlobalRect().GetCenter());

        Vector2 localPos = container.GetGlobalTransform().AffineInverse() * spawnGlobal;
        var cleave = NPicassoPerspectiveCleaveVfx.Create(localPos, normalizedBeat);
        container.AddChild(cleave);

        NGame.Instance?.ScreenShake(
            normalizedBeat == 2 ? ShakeStrength.Strong : (normalizedBeat == 1 ? ShakeStrength.Medium : ShakeStrength.Weak),
            ShakeDuration.Short);
    }

    public static void PlayPrismBurstVfx(NCreature? bossNode, int count = 14)
    {
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode))
        {
            bossNode.GetNodeOrNull<NPicassoBeastTheatreProps>(NodeName)
                ?.TriggerPulse(0.85f, isHurt: false);
        }

        Control? container = NCombatRoom.Instance?.CombatVfxContainer;
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.IsInsideTree())
            return;

        Vector2 originGlobal = bossNode != null && GodotObject.IsInstanceValid(bossNode)
            ? bossNode.GlobalPosition + new Vector2(0f, -185f)
            : container.GetGlobalRect().GetCenter();

        Vector2 localPos = container.GetGlobalTransform().AffineInverse() * originGlobal;
        var burst = NPicassoPrismBurstVfx.Create(localPos, Math.Clamp(count, 6, 18));
        container.AddChild(burst);
    }

    /// <summary>
    /// Fires the Boss-to-Player ultimate 12-FPS Prismatic Refraction Lance on <c>PRISM_REFRACT_MOVE</c> hit!
    /// </summary>
    public static void PlayPrismRefractLanceVfx(NCreature? bossNode, NCreature? targetNode = null)
    {
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode))
        {
            bossNode.GetNodeOrNull<NPicassoBeastTheatreProps>(NodeName)
                ?.TriggerPulse(1.25f, isHurt: false);
        }

        Control? container = NCombatRoom.Instance?.CombatVfxContainer;
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.IsInsideTree())
            return;

        Vector2 fromGlobal = bossNode != null && GodotObject.IsInstanceValid(bossNode)
            ? bossNode.GlobalPosition + new Vector2(-120f, -215f)
            : container.GetGlobalRect().GetCenter() + new Vector2(280f, -65f);
        Vector2 toGlobal = targetNode != null && GodotObject.IsInstanceValid(targetNode)
            ? targetNode.GlobalPosition + new Vector2(0f, -125f)
            : fromGlobal + new Vector2(-480f, 65f);

        Transform2D inv = container.GetGlobalTransform().AffineInverse();
        var lance = NPicassoPrismLanceVfx.Create(inv * fromGlobal, inv * toGlobal);
        container.AddChild(lance);

        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
    }

    /// <summary>
    /// Spawns a snappy 0.55s 11-FPS Cubist shatter burst of 8 faceted shards + angular geometric
    /// crack lines radiating from the Boss when damaged, and triggers a vermilion hurt pulse on its halo!
    /// </summary>
    public static void PlayHurtPrismSplashVfx(NCreature? bossNode)
    {
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode))
        {
            bossNode.GetNodeOrNull<NPicassoBeastTheatreProps>(NodeName)
                ?.TriggerPulse(0.85f, isHurt: true);
        }

        Control? container = NCombatRoom.Instance?.CombatVfxContainer;
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.IsInsideTree())
            return;

        Vector2 originGlobal = bossNode != null && GodotObject.IsInstanceValid(bossNode)
            ? bossNode.GlobalPosition + new Vector2(0f, -200f)
            : container.GetGlobalRect().GetCenter();

        Vector2 localPos = container.GetGlobalTransform().AffineInverse() * originGlobal;
        var splash = NPicassoHurtPrismSplashVfx.Create(localPos);
        container.AddChild(splash);
    }

    internal static Texture2D? LoadTex(string path) =>
        ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
}

/// <summary>
/// 2-beat Synthetic Cubism crescent prism cleave VFX at 11 FPS:
///   - Beat 0: crisp top-right -> bottom-left crescent cleave + charcoal fracture lines +
///     terracotta/cadmium/cobalt diamond flash + 8 tumbling prism shards.
///   - Beat 1: counter-diagonal bottom-right -> top-left heavy twin-crescent shatter (1.18x) +
///     expanding 9-sided Cubist stained-glass shatter polygon + 12 flying shards &amp; dove wings.
/// </summary>
public partial class NPicassoPerspectiveCleaveVfx : Node2D
{
    private const float DurationSec = 0.74f;
    private const float CleaveFps = 11.0f;

    private static readonly Color Terracotta = new(0.91f, 0.30f, 0.20f, 1f);
    private static readonly Color CadmiumYellow = new(0.98f, 0.78f, 0.18f, 1f);
    private static readonly Color CobaltBlue = new(0.18f, 0.40f, 0.86f, 1f);
    private static readonly Color ViridianTeal = new(0.15f, 0.68f, 0.62f, 1f);
    private static readonly Color BlazingIvory = new(0.99f, 0.96f, 0.88f, 1f);
    private static readonly Color CharcoalInk = new(0.10f, 0.10f, 0.12f, 1f);

    private static readonly Color[] ShatterPalette = [Terracotta, CadmiumYellow, CobaltBlue, ViridianTeal, BlazingIvory];

    private int _beat;
    private Sprite2D? _slashA;
    private Sprite2D? _slashB;
    private Sprite2D?[] _shards = [];
    private Vector2[] _shardVels = [];
    private readonly Vector2[] _shatterOuterBuf = new Vector2[10];
    private readonly Vector2[] _shatterInnerBuf = new Vector2[10];
    private readonly Vector2[] _triBuf = new Vector2[3];
    private readonly Vector2[] _quadBuf = new Vector2[4];
    private readonly Vector2[] _poly5Buf = new Vector2[5];
    private float _elapsed;
    private float _currentT;
    private float _lastEvalT = float.NaN;
    private float? _deterministicProgress;

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
        {
            Evaluate(_deterministicProgress.Value, force: true);
            SetProcess(false);
        }
        else
        {
            SetProcess(true);
        }
    }

    public static NPicassoPerspectiveCleaveVfx Create(Vector2 localPos, int beat = 0)
    {
        int normalizedBeat = Math.Clamp(beat, 0, 2);
        bool isHeavyBeat = normalizedBeat >= 1;
        bool isClimaxBeat = normalizedBeat >= 2;
        int shardCount = isClimaxBeat ? 15 : (isHeavyBeat ? 11 : 8);

        var vfx = new NPicassoPerspectiveCleaveVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 5,
            ProcessMode = ProcessModeEnum.Inherit,
            _beat = normalizedBeat,
            _shards = new Sprite2D?[shardCount],
            _shardVels = new Vector2[shardCount],
        };

        Texture2D? bladeTex = NPicassoBeastTheatreProps.LoadTex(NPicassoTheatreStage.CleaveBladeTexPath);
        if (bladeTex != null)
        {
            float baseScale = isClimaxBeat ? 1.24f : (isHeavyBeat ? 1.08f : 0.94f);
            vfx._slashA = new Sprite2D
            {
                Texture = bladeTex,
                FlipV = normalizedBeat == 1,
                Scale = new Vector2(baseScale, baseScale),
            };
            vfx._slashB = new Sprite2D
            {
                Texture = bladeTex,
                FlipH = isHeavyBeat,
                FlipV = !isClimaxBeat && isHeavyBeat,
                Scale = new Vector2(baseScale * (isClimaxBeat ? 1.04f : 0.94f), baseScale * (isClimaxBeat ? 1.04f : 0.94f)),
            };
            vfx.AddChild(vfx._slashA);
            vfx.AddChild(vfx._slashB);
        }

        string[] paths = isHeavyBeat
            ?
            [
                NPicassoTheatreStage.PrismShardTexPath,
                NPicassoTheatreStage.DoveWingTexPath,
                NPicassoTheatreStage.CleaveBladeTexPath,
                NPicassoTheatreStage.DoveWingTexPath,
            ]
            :
            [
                NPicassoTheatreStage.PrismShardTexPath,
                NPicassoTheatreStage.CleaveBladeTexPath,
                NPicassoTheatreStage.DoveWingTexPath,
            ];

        for (int i = 0; i < shardCount; i++)
        {
            Texture2D? stex = NPicassoBeastTheatreProps.LoadTex(paths[i % paths.Length]);
            if (stex == null)
                continue;

            float ang = isHeavyBeat
                ? -MathF.PI * 0.96f + i * (MathF.PI * 1.92f / shardCount) + (i % 3) * 0.12f
                : -MathF.PI * 0.90f + i * (MathF.PI * 1.80f / shardCount);
            float spd = isHeavyBeat
                ? 215f + (i % 4) * 62f
                : 185f + (i % 3) * 60f;
            vfx._shardVels[i] = new Vector2(MathF.Cos(ang) * spd, MathF.Sin(ang) * spd - (isHeavyBeat ? 45f : 35f));

            float sc = isHeavyBeat ? 0.40f : 0.36f;
            var sp = new Sprite2D
            {
                Texture = stex,
                Scale = new Vector2(sc, sc),
                Visible = false,
            };
            vfx.AddChild(sp);
            vfx._shards[i] = sp;
        }

        vfx.Evaluate(0f);
        return vfx;
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        _elapsed += (float)delta;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            QueueFree();
            return;
        }

        Evaluate(progress);
    }

    private void Evaluate(float progress, bool force = false)
    {
        float qt = MathF.Floor(progress * (DurationSec * CleaveFps)) / (DurationSec * CleaveFps);
        float t = Mathf.Clamp(qt, 0f, 1f);
        if (!force && t == _lastEvalT)
            return;
        _lastEvalT = t;
        _currentT = t;

        bool isHeavyBeat = _beat != 0;
        float beatScaleMul = isHeavyBeat ? 1.18f : 1.0f;

        if (!isHeavyBeat)
        {
            // Beat 0: Crisp top-right -> bottom-left Cubist crescent prism cleave + chromatic prism echo
            if (_slashA != null && GodotObject.IsInstanceValid(_slashA))
            {
                float tA = Mathf.Clamp(t / 0.56f, 0f, 1f);
                float aA = Mathf.Clamp(tA / 0.15f, 0f, 1f) * (1.0f - Mathf.SmoothStep(0.56f, 1.0f, tA));
                bool wantVisA = aA > 0.01f;
                if (_slashA.Visible != wantVisA)
                    _slashA.Visible = wantVisA;
                _slashA.Position = new Vector2(Mathf.Lerp(104f, -92f, tA), Mathf.Lerp(-82f, 74f, tA));
                _slashA.Rotation = Mathf.Lerp(-1.18f, 0.56f, tA);
                float scA = Mathf.Lerp(0.60f, 1.20f, tA);
                _slashA.Scale = new Vector2(scA, scA);
                _slashA.Modulate = new Color(1f, 0.99f, 0.95f, aA);
            }

            if (_slashB != null && GodotObject.IsInstanceValid(_slashB))
            {
                float tB = Mathf.Clamp((t - 0.08f) / 0.52f, 0f, 1f);
                float aB = t >= 0.08f ? Mathf.Clamp(tB / 0.18f, 0f, 1f) * (1.0f - Mathf.SmoothStep(0.52f, 1.0f, tB)) : 0f;
                bool wantVisB = aB > 0.01f;
                if (_slashB.Visible != wantVisB)
                    _slashB.Visible = wantVisB;
                _slashB.Position = new Vector2(Mathf.Lerp(118f, -76f, tB), Mathf.Lerp(-68f, 88f, tB));
                _slashB.Rotation = Mathf.Lerp(-1.08f, 0.64f, tB);
                float scB = Mathf.Lerp(0.52f, 1.02f, tB);
                _slashB.Scale = new Vector2(scB, scB);
                _slashB.Modulate = new Color(0.98f, 0.86f, 0.56f, aB * 0.72f);
            }
        }
        else
        {
            // Beat 1: Counter-diagonal bottom-right -> top-left heavy twin-crescent shatter (scale 1.18x)
            if (_slashA != null && GodotObject.IsInstanceValid(_slashA))
            {
                float tA = Mathf.Clamp(t / 0.56f, 0f, 1f);
                float aA = Mathf.Clamp(tA / 0.15f, 0f, 1f) * (1.0f - Mathf.SmoothStep(0.58f, 1.0f, tA));
                bool wantVisA = aA > 0.01f;
                if (_slashA.Visible != wantVisA)
                    _slashA.Visible = wantVisA;
                _slashA.Position = new Vector2(Mathf.Lerp(108f, -104f, tA), Mathf.Lerp(84f, -82f, tA));
                _slashA.Rotation = Mathf.Lerp(1.22f, -0.58f, tA);
                float scA = Mathf.Lerp(0.62f, 1.20f, tA) * beatScaleMul;
                _slashA.Scale = new Vector2(scA, scA);
                _slashA.Modulate = new Color(1f, 0.97f, 0.90f, aA);
            }

            if (_slashB != null && GodotObject.IsInstanceValid(_slashB))
            {
                float tB = Mathf.Clamp((t - 0.14f) / 0.58f, 0f, 1f);
                float aB = t >= 0.14f ? Mathf.Clamp(tB / 0.15f, 0f, 1f) * (1.0f - Mathf.SmoothStep(0.58f, 1.0f, tB)) : 0f;
                bool wantVisB = aB > 0.01f;
                if (_slashB.Visible != wantVisB)
                    _slashB.Visible = wantVisB;
                _slashB.Position = new Vector2(Mathf.Lerp(92f, -118f, tB), Mathf.Lerp(102f, -66f, tB));
                _slashB.Rotation = Mathf.Lerp(0.92f, -0.84f, tB);
                float scB = Mathf.Lerp(0.58f, 1.16f, tB) * beatScaleMul;
                _slashB.Scale = new Vector2(scB, scB);
                _slashB.Modulate = new Color(1f, 0.90f, 0.72f, aB * 0.94f);
            }
        }

        float burstT = Mathf.Clamp((t - 0.18f) / 0.82f, 0f, 1f);
        float shardAlpha = burstT > 0.01f ? (1.0f - Mathf.SmoothStep(0.54f, 1.0f, burstT)) : 0f;
        float baseShardScale = isHeavyBeat ? 0.40f : 0.36f;
        bool wantShardVis = burstT > 0.01f;
        for (int i = 0; i < _shards.Length; i++)
        {
            Sprite2D? sp = _shards[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            if (sp.Visible != wantShardVis)
                sp.Visible = wantShardVis;
            if (!wantShardVis)
                continue;

            Vector2 v = _shardVels[i];
            sp.Position = new Vector2(v.X * burstT, v.Y * burstT + 130f * burstT * burstT);
            sp.Rotation = (i % 2 == 0 ? 1f : -1f) * burstT * (4.6f + i * 0.38f);
            float plane = 0.66f + 0.34f * MathF.Abs(MathF.Cos(burstT * 8.5f + i));
            sp.Scale = new Vector2(baseShardScale, baseShardScale * plane);
            sp.Modulate = new Color(1f, 0.99f, 0.96f, shardAlpha);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float t = _currentT;
        float fxAlpha = Mathf.SmoothStep(0f, 0.10f, t + 0.04f) * (1.0f - Mathf.SmoothStep(0.46f, 0.95f, t));
        if (fxAlpha <= 0.01f)
            return;

        bool isHeavyBeat = _beat != 0;

        if (!isHeavyBeat)
        {
            // Beat 0: Terracotta / Cadmium / Cobalt faceted diamond flash + leaded charcoal fracture lines
            float dEase = 1.0f - MathF.Pow(1.0f - Mathf.Clamp(t / 0.72f, 0f, 1f), 2.1f);
            float rx = Mathf.Lerp(32f, 114f, dEase);
            float ry = Mathf.Lerp(26f, 88f, dEase);
            float tilt = -0.68f;
            Vector2 ax = new(MathF.Cos(tilt), MathF.Sin(tilt));
            Vector2 ay = new(-ax.Y, ax.X);

            Vector2 top = -ay * ry;
            Vector2 right = ax * rx;
            Vector2 bottom = ay * ry;
            Vector2 left = -ax * rx;

            // 4 asymmetrical Synthetic Cubism stained-glass diamond quadrants
            _triBuf[0] = Vector2.Zero; _triBuf[1] = left; _triBuf[2] = top;
            DrawColoredPolygon(_triBuf, WithAlpha(Terracotta, 0.78f * fxAlpha));
            _triBuf[1] = top; _triBuf[2] = right;
            DrawColoredPolygon(_triBuf, WithAlpha(CadmiumYellow, 0.84f * fxAlpha));
            _triBuf[1] = right; _triBuf[2] = bottom;
            DrawColoredPolygon(_triBuf, WithAlpha(CobaltBlue, 0.76f * fxAlpha));
            _triBuf[1] = bottom; _triBuf[2] = left;
            DrawColoredPolygon(_triBuf, WithAlpha(Terracotta.Lerp(CadmiumYellow, 0.35f), 0.72f * fxAlpha));

            // Crisp ivory inner diamond core
            float coreScale = 0.44f * (1.0f - 0.35f * dEase);
            _quadBuf[0] = top * coreScale; _quadBuf[1] = right * coreScale; _quadBuf[2] = bottom * coreScale; _quadBuf[3] = left * coreScale;
            DrawColoredPolygon(_quadBuf, WithAlpha(BlazingIvory, 0.94f * fxAlpha));

            // Bold leaded charcoal perimeter + cross-chords
            _poly5Buf[0] = top; _poly5Buf[1] = right; _poly5Buf[2] = bottom; _poly5Buf[3] = left; _poly5Buf[4] = top;
            DrawPolyline(_poly5Buf, WithAlpha(CharcoalInk, 0.92f * fxAlpha), 3.2f, antialiased: true);
            DrawLine(left * 1.38f, right * 1.38f, WithAlpha(CharcoalInk, 0.90f * fxAlpha), 3.4f, antialiased: true);
            DrawLine(top * 1.24f, bottom * 1.24f, WithAlpha(CharcoalInk, 0.86f * fxAlpha), 2.8f, antialiased: true);

            // 6 leaded dark-charcoal geometric fracture rays
            for (int i = 0; i < 6; i++)
            {
                float ang = tilt + i * (MathF.Tau / 6f) + (i % 2 == 0 ? 0.22f : -0.18f);
                Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                Vector2 perp = new(-dir.Y, dir.X);
                float len = Mathf.Lerp(54f, 152f + (i % 3) * 22f, dEase);
                Vector2 bend = dir * (len * 0.55f) + perp * ((i % 2 == 0 ? 1f : -1f) * 14f);
                _triBuf[0] = dir * 16f; _triBuf[1] = bend; _triBuf[2] = dir * len;
                DrawPolyline(_triBuf, WithAlpha(CharcoalInk, 0.88f * fxAlpha), 3.0f, antialiased: true);
            }
        }
        else
        {
            // Beat 1: Expanding 9-sided Cubist stained-glass shatter polygon + counter-diagonal fracture lines
            float sEase = 1.0f - MathF.Pow(1.0f - Mathf.Clamp(t / 0.82f, 0f, 1f), 2.0f);
            float outerR = Mathf.Lerp(30f, 162f, sEase);
            float innerR = outerR * Mathf.Lerp(0.32f, 0.56f, sEase);

            const int sides = 9;
            Vector2[] outerPts = _shatterOuterBuf;
            Vector2[] innerPts = _shatterInnerBuf;
            Color[] palette = ShatterPalette;

            for (int i = 0; i <= sides; i++)
            {
                int idx = i % sides;
                float ang = idx * (MathF.Tau / sides) + 0.34f;
                float facetMod = idx % 3 == 0 ? 1.15f : (idx % 2 == 0 ? 0.90f : 1.04f);
                Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                outerPts[i] = dir * (outerR * facetMod);
                innerPts[i] = dir * (innerR * (idx % 2 == 0 ? 1.08f : 0.88f));
            }

            // Faceted stained-glass shatter wedges & ring panes
            for (int i = 0; i < sides; i++)
            {
                Color paneCol = palette[i % palette.Length];
                _quadBuf[0] = outerPts[i]; _quadBuf[1] = outerPts[i + 1]; _quadBuf[2] = innerPts[i + 1]; _quadBuf[3] = innerPts[i];
                DrawColoredPolygon(_quadBuf, WithAlpha(paneCol, 0.78f * fxAlpha));
                if (t < 0.48f)
                {
                    float coreA = (1.0f - t / 0.48f) * fxAlpha;
                    Color coreCol = i % 2 == 0 ? BlazingIvory : CadmiumYellow;
                    _triBuf[0] = Vector2.Zero; _triBuf[1] = innerPts[i]; _triBuf[2] = innerPts[i + 1];
                    DrawColoredPolygon(_triBuf, WithAlpha(coreCol, 0.72f * coreA));
                }

                // Radial dark-charcoal lead seams
                DrawLine(innerPts[i], outerPts[i], WithAlpha(CharcoalInk, 0.90f * fxAlpha), 3.0f, antialiased: true);
            }

            DrawPolyline(outerPts, WithAlpha(CharcoalInk, 0.94f * fxAlpha), 3.4f, antialiased: true);
            DrawPolyline(innerPts, WithAlpha(CharcoalInk, 0.86f * fxAlpha), 2.6f, antialiased: true);

            // Counter-diagonal bottom-right -> top-left intersecting perspective fracture slashes
            Vector2 mainDiag = new Vector2(-104f, -82f).Normalized();
            Vector2 crossDiag = new(-mainDiag.Y, mainDiag.X);
            float slashLen = Mathf.Lerp(90f, 195f, sEase);
            DrawLine(-mainDiag * slashLen, mainDiag * slashLen, WithAlpha(CharcoalInk, 0.92f * fxAlpha), 4.2f, antialiased: true);
            DrawLine(-mainDiag * (slashLen * 0.86f), mainDiag * (slashLen * 0.86f), WithAlpha(BlazingIvory, 0.92f * fxAlpha), 2.0f, antialiased: true);
            DrawLine(-crossDiag * (slashLen * 0.72f), crossDiag * (slashLen * 0.72f), WithAlpha(CharcoalInk, 0.84f * fxAlpha), 2.8f, antialiased: true);
        }
    }

    private static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));
}

/// <summary>
/// 9 FPS radial Cubist geometric prism shard burst emitted from the Imagination Beast on Picasso spells &amp; form switches.
/// </summary>
public partial class NPicassoPrismBurstVfx : Node2D
{
    private const float DurationSec = 0.88f;
    private const float BurstFps = 9.0f;

    private Sprite2D?[] _shards = [];
    private Vector2[] _vels = [];
    private float _elapsed;
    private float _lastEvalT = float.NaN;
    private float? _deterministicProgress;

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
        {
            Evaluate(_deterministicProgress.Value, force: true);
            SetProcess(false);
        }
        else
        {
            SetProcess(true);
        }
    }

    public static NPicassoPrismBurstVfx Create(Vector2 localPos, int count)
    {
        var vfx = new NPicassoPrismBurstVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 4,
            ProcessMode = ProcessModeEnum.Inherit,
            _shards = new Sprite2D?[count],
            _vels = new Vector2[count],
        };

        string[] paths =
        [
            NPicassoTheatreStage.PrismShardTexPath,
            NPicassoTheatreStage.CleaveBladeTexPath,
            NPicassoTheatreStage.DoveWingTexPath,
            NPicassoTheatreStage.GuitarCutoutTexPath,
            NPicassoTheatreStage.SunMoonMedallionTexPath,
        ];
        for (int i = 0; i < count; i++)
        {
            Texture2D? tex = NPicassoBeastTheatreProps.LoadTex(paths[i % paths.Length]);
            if (tex == null)
                continue;

            float ang = i * (MathF.Tau / count) + (i % 3) * 0.14f;
            float speed = 235f + (i % 4) * 62f;
            vfx._vels[i] = new Vector2(MathF.Cos(ang) * speed, MathF.Sin(ang) * speed * 0.74f - 60f);
            var sp = new Sprite2D
            {
                Texture = tex,
                Scale = new Vector2(0.42f, 0.42f),
            };
            vfx.AddChild(sp);
            vfx._shards[i] = sp;
        }

        vfx.Evaluate(0f);
        return vfx;
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        _elapsed += (float)delta;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            QueueFree();
            return;
        }

        Evaluate(progress);
    }

    private void Evaluate(float progress, bool force = false)
    {
        float qt = MathF.Floor(progress * (DurationSec * BurstFps)) / (DurationSec * BurstFps);
        float t = Mathf.Clamp(qt, 0f, 1f);
        if (!force && t == _lastEvalT)
            return;
        _lastEvalT = t;
        float ease = 1.0f - MathF.Pow(1.0f - t, 2.2f);
        float alpha = 1.0f - Mathf.SmoothStep(0.56f, 1.0f, t);

        for (int i = 0; i < _shards.Length; i++)
        {
            Sprite2D? sp = _shards[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            Vector2 v = _vels[i];
            sp.Position = new Vector2(v.X * ease, v.Y * ease + 150f * t * t);
            sp.Rotation = (i % 2 == 0 ? 1f : -1f) * t * (4.0f + (i % 3) * 0.85f);
            float plane = 0.68f + 0.32f * MathF.Abs(MathF.Cos(t * 7.5f + i));
            sp.Scale = new Vector2(0.42f, 0.42f * plane);
            sp.Modulate = new Color(1f, 0.99f, 0.96f, alpha);
        }
    }
}

/// <summary>
/// 12-FPS Synthetic Cubism Boss-to-Player Prismatic Refraction Lance VFX for <c>PRISM_REFRACT_MOVE</c>:
///   - Segmented angular leaded stained-glass prism beam shooting directly from the Boss's frontal
///     eye/maw (<c>fromLocal</c>) through the target (<c>toLocal</c>), built from alternating
///     terracotta vermilion, cadmium yellow, cobalt blue, viridian teal, and blazing ivory core
///     triangles outlined in crisp 3px charcoal ink.
///   - Detonates on arrival (<c>p &gt;= 0.24f</c>) into an expanding 11-sided geometric diamond
///     shockwave, intersecting charcoal perspective fracture lines, and 10 tumbling Cubist sprites!
/// </summary>
public partial class NPicassoPrismLanceVfx : Node2D
{
    private const float DurationSec = 0.88f;
    private const float LanceFps = 12.0f;
    private const float ArrivalProgress = 0.24f;

    private static readonly Color Terracotta = new(0.91f, 0.30f, 0.20f, 1f);
    private static readonly Color CadmiumYellow = new(0.98f, 0.78f, 0.18f, 1f);
    private static readonly Color CobaltBlue = new(0.18f, 0.40f, 0.86f, 1f);
    private static readonly Color ViridianTeal = new(0.15f, 0.68f, 0.62f, 1f);
    private static readonly Color BlazingIvory = new(0.99f, 0.97f, 0.90f, 1f);
    private static readonly Color CharcoalInk = new(0.09f, 0.09f, 0.11f, 1f);

    private static readonly Color[] StainedPalette = [Terracotta, CadmiumYellow, CobaltBlue, ViridianTeal];

    private Vector2 _delta;
    private Vector2 _dir;
    private Vector2 _perp;
    private float _dist;
    private readonly Sprite2D?[] _impactSprites = new Sprite2D?[10];
    private readonly Vector2[] _impactVels = new Vector2[10];
    private readonly float[] _impactScales = new float[10];
    private readonly Vector2[] _shockOuterBuf = new Vector2[12];
    private readonly Vector2[] _shockInnerBuf = new Vector2[12];
    private readonly Vector2[] _triBuf = new Vector2[3];
    private readonly Vector2[] _quadBuf = new Vector2[4];
    private readonly Vector2[] _poly5Buf = new Vector2[5];
    private float _elapsed;
    private float _rawProgress;
    private float _quantizedProgress;
    private float _frameIndex;
    private float _lastPostFlashFrame = float.NaN;
    private float _lastPostFlashImpT = float.NaN;
    private float? _deterministicProgress;

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
        {
            Evaluate(_deterministicProgress.Value, force: true);
            SetProcess(false);
        }
        else
        {
            SetProcess(true);
        }
    }

    public static NPicassoPrismLanceVfx Create(Vector2 fromLocal, Vector2 toLocal)
    {
        Vector2 delta = toLocal - fromLocal;
        if (delta.LengthSquared() < 16f)
        {
            delta = new Vector2(-480f, 65f);
        }

        float dist = delta.Length();
        Vector2 dir = delta / dist;
        Vector2 perp = new(-dir.Y, dir.X);

        var vfx = new NPicassoPrismLanceVfx
        {
            Position = fromLocal,
            ZAsRelative = true,
            ZIndex = 6,
            ProcessMode = ProcessModeEnum.Inherit,
            _delta = delta,
            _dir = dir,
            _perp = perp,
            _dist = dist,
        };

        string[] paths =
        [
            NPicassoTheatreStage.PrismShardTexPath,
            NPicassoTheatreStage.CleaveBladeTexPath,
            NPicassoTheatreStage.DoveWingTexPath,
            NPicassoTheatreStage.PrismShardTexPath,
            NPicassoTheatreStage.DoveWingTexPath,
            NPicassoTheatreStage.CleaveBladeTexPath,
            NPicassoTheatreStage.PrismShardTexPath,
            NPicassoTheatreStage.DoveWingTexPath,
            NPicassoTheatreStage.CleaveBladeTexPath,
            NPicassoTheatreStage.PrismShardTexPath,
        ];

        for (int i = 0; i < vfx._impactSprites.Length; i++)
        {
            float ang = i * (MathF.Tau / vfx._impactSprites.Length) + (i % 3) * 0.14f;
            float spd = 205f + (i % 4) * 56f;
            // Bias slightly along the lance pierce vector so debris bursts dynamically through the target
            vfx._impactVels[i] = new Vector2(MathF.Cos(ang) * spd, MathF.Sin(ang) * spd - 35f) + dir * 55f;
            vfx._impactScales[i] = i % 3 == 1 ? 0.44f : 0.38f;

            Texture2D? tex = NPicassoBeastTheatreProps.LoadTex(paths[i]);
            if (tex == null)
                continue;

            var sp = new Sprite2D
            {
                Texture = tex,
                Scale = new Vector2(vfx._impactScales[i], vfx._impactScales[i]),
                Visible = false,
            };
            vfx.AddChild(sp);
            vfx._impactSprites[i] = sp;
        }

        vfx.Evaluate(0f);
        return vfx;
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        _elapsed += (float)delta;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            QueueFree();
            return;
        }

        Evaluate(progress);
    }

    private void Evaluate(float progress, bool force = false)
    {
        float p = Mathf.Clamp(progress, 0f, 1f);
        float totalFrames = DurationSec * LanceFps;
        float frame = MathF.Floor(p * totalFrames);
        float qt = Mathf.Clamp(frame / totalFrames, 0f, 1f);

        bool arrived = p >= ArrivalProgress;
        float impRaw = arrived ? Mathf.Clamp((p - ArrivalProgress) / (1.0f - ArrivalProgress), 0f, 1f) : 0f;
        float impT = arrived
            ? QuantizePhase(impRaw, 8f)
            : 0f;

        if (!force && arrived && impRaw >= 0.36f && frame == _lastPostFlashFrame && impT == _lastPostFlashImpT)
            return;

        if (arrived && impRaw >= 0.36f)
        {
            _lastPostFlashFrame = frame;
            _lastPostFlashImpT = impT;
        }
        else
        {
            _lastPostFlashFrame = float.NaN;
            _lastPostFlashImpT = float.NaN;
        }

        _rawProgress = p;
        _quantizedProgress = qt;
        _frameIndex = frame;

        float impEase = 1.0f - MathF.Pow(1.0f - MathF.Max(impT, 0.26f), 2.2f);
        float spriteAlpha = arrived ? (1.0f - Mathf.SmoothStep(0.54f, 1.0f, impT)) : 0f;
        bool wantSpriteVis = arrived && spriteAlpha > 0.01f;

        for (int i = 0; i < _impactSprites.Length; i++)
        {
            Sprite2D? sp = _impactSprites[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            if (sp.Visible != wantSpriteVis)
                sp.Visible = wantSpriteVis;
            if (!wantSpriteVis)
                continue;

            Vector2 v = _impactVels[i];
            float sc = _impactScales[i];
            sp.Position = _delta + new Vector2(v.X * impEase, v.Y * impEase + 135f * impT * impT);
            sp.Rotation = (i % 2 == 0 ? 1f : -1f) * (0.4f + impT * (4.8f + (i % 3) * 0.7f));
            float plane = 0.62f + 0.38f * MathF.Abs(MathF.Cos(impT * 9.0f + i));
            sp.Scale = new Vector2(sc, sc * plane);
            sp.Modulate = new Color(1f, 0.99f, 0.96f, spriteAlpha);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _rawProgress;
        float qt = _quantizedProgress;

        Color[] stainedPalette = StainedPalette;

        // 1. Segmented angular leaded stained-glass prism beam shooting from eye/maw through target
        float beamExtend = Mathf.Clamp(p / ArrivalProgress, 0f, 1f);
        float beamAlpha = Mathf.SmoothStep(0f, 0.05f, p) * (1.0f - Mathf.SmoothStep(0.48f, 0.80f, qt));

        if (beamAlpha > 0.01f && beamExtend > 0.02f)
        {
            float totalLen = (_dist + 76f) * beamExtend;
            float beamWidthScale = 1.0f - 0.52f * Mathf.SmoothStep(0.42f, 0.80f, qt);
            const int segs = 10;
            float segLen = totalLen / segs;

            // Source Cubist Eye diamond flare at origin (Vector2.Zero)
            float originR = Mathf.Lerp(26f, 44f, MathF.Min(1f, beamExtend * 1.4f)) * beamWidthScale;
            Vector2 oN = -_perp * originR;
            Vector2 oS = _perp * originR;
            Vector2 oE = _dir * (originR * 1.15f);
            Vector2 oW = -_dir * (originR * 0.75f);
            _triBuf[0] = Vector2.Zero; _triBuf[1] = oW; _triBuf[2] = oN;
            DrawColoredPolygon(_triBuf, WithAlpha(CobaltBlue, 0.85f * beamAlpha));
            _triBuf[1] = oN; _triBuf[2] = oE;
            DrawColoredPolygon(_triBuf, WithAlpha(CadmiumYellow, 0.90f * beamAlpha));
            _triBuf[1] = oE; _triBuf[2] = oS;
            DrawColoredPolygon(_triBuf, WithAlpha(Terracotta, 0.88f * beamAlpha));
            _triBuf[1] = oS; _triBuf[2] = oW;
            DrawColoredPolygon(_triBuf, WithAlpha(ViridianTeal, 0.85f * beamAlpha));
            _poly5Buf[0] = oN; _poly5Buf[1] = oE; _poly5Buf[2] = oS; _poly5Buf[3] = oW; _poly5Buf[4] = oN;
            DrawPolyline(_poly5Buf, WithAlpha(CharcoalInk, 0.94f * beamAlpha), 3.0f, antialiased: true);

            // Twin refracted translucent chromatic prism echo rays fanning ±6° off the main lance!
            float echoLen = totalLen * 0.92f;
            Vector2 upperRayEnd = _dir * echoLen + _perp * (echoLen * 0.115f);
            Vector2 lowerRayEnd = _dir * echoLen - _perp * (echoLen * 0.115f);
            _triBuf[0] = Vector2.Zero; _triBuf[1] = _perp * (28f * beamWidthScale); _triBuf[2] = upperRayEnd;
            DrawColoredPolygon(_triBuf, WithAlpha(Terracotta, 0.34f * beamAlpha));
            _triBuf[1] = -_perp * (28f * beamWidthScale); _triBuf[2] = lowerRayEnd;
            DrawColoredPolygon(_triBuf, WithAlpha(CobaltBlue, 0.34f * beamAlpha));
            DrawLine(Vector2.Zero, upperRayEnd, WithAlpha(CadmiumYellow, 0.65f * beamAlpha), 2.2f, antialiased: true);
            DrawLine(Vector2.Zero, lowerRayEnd, WithAlpha(BlazingIvory, 0.58f * beamAlpha), 2.0f, antialiased: true);

            // Tapered jagged leaded stained-glass spear shaft (wide prism flare at jaws -> razor spearhead through target!)
            for (int i = 0; i < segs; i++)
            {
                float s0 = i * segLen;
                float s1 = (i + 1) * segLen;
                float sm = (s0 + s1) * 0.5f;
                float u0 = i / (float)segs;
                float u1 = (i + 1) / (float)segs;
                float taper0 = Mathf.Lerp(1.38f, 0.28f, u0) * (i == 0 ? 1.08f : 1.0f);
                float taper1 = i == segs - 1 ? 0.04f : Mathf.Lerp(1.38f, 0.28f, u1);
                float facetJitter = ((i + (int)_frameIndex) % 2 == 0) ? 1.18f : 0.84f;
                float halfW = 30f * taper0 * facetJitter * beamWidthScale;
                float nextHalfW = i == segs - 1 ? 1.5f : 30f * taper1 * (2.02f - facetJitter) * beamWidthScale;

                Vector2 c0 = _dir * s0;
                Vector2 c1 = _dir * s1;
                Vector2 top0 = c0 + _perp * halfW;
                Vector2 bot0 = c0 - _perp * halfW;
                Vector2 top1 = c1 + _perp * nextHalfW;
                Vector2 bot1 = c1 - _perp * nextHalfW;
                Vector2 spineMid = _dir * sm + _perp * (((i % 2 == 0) ? 1f : -1f) * halfW * 0.16f);

                Color topCol = stainedPalette[(i + (int)_frameIndex) % stainedPalette.Length];
                Color botCol = stainedPalette[(i + 2 + (int)_frameIndex) % stainedPalette.Length];

                // Translucent jewel-toned stained-glass prism bevels + blazing white-gold inner refraction core
                _quadBuf[0] = c0; _quadBuf[1] = top0; _quadBuf[2] = top1; _quadBuf[3] = c1;
                DrawColoredPolygon(_quadBuf, WithAlpha(topCol, 0.72f * beamAlpha));
                _quadBuf[0] = c0; _quadBuf[1] = c1; _quadBuf[2] = bot1; _quadBuf[3] = bot0;
                DrawColoredPolygon(_quadBuf, WithAlpha(botCol, 0.72f * beamAlpha));

                Vector2 coreTop = spineMid + _perp * (MathF.Max(halfW, nextHalfW) * 0.42f);
                Vector2 coreBot = spineMid - _perp * (MathF.Max(halfW, nextHalfW) * 0.42f);
                _quadBuf[0] = c0; _quadBuf[1] = coreTop; _quadBuf[2] = c1; _quadBuf[3] = coreBot;
                DrawColoredPolygon(_quadBuf, WithAlpha(BlazingIvory, 0.96f * beamAlpha));

                // Crisp angular charcoal lead outlines + diagonal refraction cut
                _poly5Buf[0] = top0; _poly5Buf[1] = top1; _poly5Buf[2] = c1; _poly5Buf[3] = bot1; _poly5Buf[4] = bot0;
                DrawPolyline(_poly5Buf, WithAlpha(CharcoalInk, 0.88f * beamAlpha), 2.6f, antialiased: true);
                DrawLine(c0, (i % 2 == 0) ? top1 : bot1, WithAlpha(CharcoalInk, 0.74f * beamAlpha), 2.0f, antialiased: true);
            }
        }

        // 2. Arrival detonation at _delta (p >= 0.24f): expanding 11-sided geometric diamond shockwave + charcoal fracture lines
        if (p >= ArrivalProgress)
        {
            float impRaw = Mathf.Clamp((p - ArrivalProgress) / (1.0f - ArrivalProgress), 0f, 1f);
            float impT = QuantizePhase(impRaw, 8f);
            float shockAlpha = 1.0f - Mathf.SmoothStep(0.46f, 1.0f, impT);
            float impEase = 1.0f - MathF.Pow(1.0f - MathF.Max(impT, 0.08f), 2.0f);

            if (shockAlpha > 0.01f)
            {
                const int sides = 11;
                float outerR = Mathf.Lerp(32f, 178f, impEase);
                float innerR = outerR * Mathf.Lerp(0.36f, 0.68f, impEase);
                Vector2[] outerPts = _shockOuterBuf;
                Vector2[] innerPts = _shockInnerBuf;

                for (int i = 0; i <= sides; i++)
                {
                    int idx = i % sides;
                    float ang = idx * (MathF.Tau / sides) + _frameIndex * 0.09f;
                    float diamondMod = (idx % 2 == 0 ? 1.18f : 0.86f);
                    Vector2 radial = new(MathF.Cos(ang), MathF.Sin(ang));
                    outerPts[i] = _delta + radial * (outerR * diamondMod);
                    innerPts[i] = _delta + radial * (innerR * (idx % 2 == 0 ? 0.90f : 1.08f));
                }

                // 11 faceted stained-glass shockwave panes
                for (int i = 0; i < sides; i++)
                {
                    Color facetCol = i % 5 == 4 ? BlazingIvory : stainedPalette[i % stainedPalette.Length];
                    _quadBuf[0] = outerPts[i]; _quadBuf[1] = outerPts[i + 1]; _quadBuf[2] = innerPts[i + 1]; _quadBuf[3] = innerPts[i];
                    DrawColoredPolygon(_quadBuf, WithAlpha(facetCol, 0.84f * shockAlpha));
                    DrawLine(innerPts[i], outerPts[i], WithAlpha(CharcoalInk, 0.92f * shockAlpha), 3.0f, antialiased: true);
                }

                // Initial blazing ivory/cadmium 11-point core flash
                if (impRaw < 0.36f)
                {
                    float coreFlash = (1.0f - impRaw / 0.36f) * 0.94f;
                    _triBuf[0] = _delta;
                    for (int i = 0; i < sides; i++)
                    {
                        _triBuf[1] = innerPts[i]; _triBuf[2] = innerPts[i + 1];
                        DrawColoredPolygon(_triBuf, WithAlpha(i % 2 == 0 ? BlazingIvory : CadmiumYellow, coreFlash));
                    }
                }

                // Crisp 3px charcoal ink outer & inner 11-sided borders
                DrawPolyline(outerPts, WithAlpha(CharcoalInk, 0.95f * shockAlpha), 3.2f, antialiased: true);
                DrawPolyline(innerPts, WithAlpha(CharcoalInk, 0.88f * shockAlpha), 2.8f, antialiased: true);

                // 9 intersecting charcoal perspective fracture lines slicing across impact center
                const int fractureCount = 9;
                for (int i = 0; i < fractureCount; i++)
                {
                    float ang = i * (MathF.Tau / fractureCount) + 0.19f;
                    Vector2 ray = new(MathF.Cos(ang), MathF.Sin(ang));
                    Vector2 side = new(-ray.Y, ray.X);
                    float len = Mathf.Lerp(62f, 174f + (i % 3) * 26f, impEase);
                    Vector2 start = _delta - ray * (len * 0.24f) + side * ((i % 2 == 0 ? 1f : -1f) * 8f);
                    Vector2 kink = _delta + ray * (len * 0.48f) - side * ((i % 2 == 0 ? 1f : -1f) * 14f);
                    Vector2 end = _delta + ray * len;
                    _triBuf[0] = start; _triBuf[1] = kink; _triBuf[2] = end;
                    DrawPolyline(_triBuf, WithAlpha(CharcoalInk, 0.92f * shockAlpha), 3.2f, antialiased: true);
                    if (i % 2 == 0)
                    {
                        DrawLine(_delta, kink, WithAlpha(BlazingIvory, 0.78f * shockAlpha), 1.6f, antialiased: true);
                    }
                }
            }
        }
    }

    private static float QuantizePhase(float u01, float steps)
    {
        float clamped = Mathf.Clamp(u01, 0f, 1f);
        return Mathf.Clamp(MathF.Floor(clamped * steps + 0.0001f) / steps, 0f, 1f);
    }

    private static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));
}

/// <summary>
/// Snappy 0.55s 11-FPS Picasso Form hurt reaction: 8 faceted Cubist shards + angular geometric
/// crack lines radiating from the Boss when damaged.
/// </summary>
public partial class NPicassoHurtPrismSplashVfx : Node2D
{
    private const float DurationSec = 0.55f;
    private const float HurtFps = 11.0f;

    private static readonly Color Terracotta = new(0.93f, 0.30f, 0.20f, 1f);
    private static readonly Color CadmiumYellow = new(0.98f, 0.78f, 0.18f, 1f);
    private static readonly Color CobaltBlue = new(0.18f, 0.42f, 0.88f, 1f);
    private static readonly Color ViridianTeal = new(0.15f, 0.68f, 0.62f, 1f);
    private static readonly Color BlazingIvory = new(0.99f, 0.96f, 0.88f, 1f);
    private static readonly Color CharcoalInk = new(0.09f, 0.09f, 0.12f, 1f);

    private static readonly Color[] SplashPalette = [Terracotta, CadmiumYellow, CobaltBlue, ViridianTeal];

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 3072);
    private readonly Sprite2D?[] _shards = new Sprite2D?[8];
    private readonly Vector2[] _vels = new Vector2[8];
    private readonly Vector2[] _flashPolyBuf = new Vector2[8];
    private readonly Vector2[] _triBuf = new Vector2[3];
    private readonly Vector2[] _triLineBuf = new Vector2[4];
    private float _elapsed;
    private float _currentT;
    private float _lastEvalT = float.NaN;
    private float? _deterministicProgress;

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
        {
            Evaluate(_deterministicProgress.Value, force: true);
            SetProcess(false);
        }
        else
        {
            SetProcess(true);
        }
    }

    public static NPicassoHurtPrismSplashVfx Create(Vector2 localPos)
    {
        var vfx = new NPicassoHurtPrismSplashVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 5,
            ProcessMode = ProcessModeEnum.Inherit,
        };

        string[] paths =
        [
            NPicassoTheatreStage.PrismShardTexPath,
            NPicassoTheatreStage.CleaveBladeTexPath,
            NPicassoTheatreStage.DoveWingTexPath,
            NPicassoTheatreStage.PrismShardTexPath,
            NPicassoTheatreStage.CleaveBladeTexPath,
            NPicassoTheatreStage.PrismShardTexPath,
            NPicassoTheatreStage.DoveWingTexPath,
            NPicassoTheatreStage.PrismShardTexPath,
        ];

        for (int i = 0; i < vfx._shards.Length; i++)
        {
            float ang = i * (MathF.Tau / vfx._shards.Length) + (i % 3) * 0.16f;
            float speed = 195f + (i % 3) * 56f;
            vfx._vels[i] = new Vector2(MathF.Cos(ang) * speed, MathF.Sin(ang) * speed * 0.84f - 36f);

            Texture2D? tex = NPicassoBeastTheatreProps.LoadTex(paths[i]);
            if (tex == null)
                continue;

            var sp = new Sprite2D
            {
                Texture = tex,
                Scale = new Vector2(0.40f, 0.40f),
            };
            vfx.AddChild(sp);
            vfx._shards[i] = sp;
        }

        vfx.Evaluate(0f);
        return vfx;
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        _elapsed += (float)delta;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            QueueFree();
            return;
        }

        Evaluate(progress);
    }

    private void Evaluate(float progress, bool force = false)
    {
        float steps = DurationSec * HurtFps;
        float qt = MathF.Floor(Mathf.Clamp(progress, 0f, 1f) * steps) / steps;
        float t = Mathf.Clamp(qt, 0f, 1f);
        if (!force && t == _lastEvalT)
            return;
        _lastEvalT = t;
        _currentT = t;

        float ease = 1.0f - MathF.Pow(1.0f - t, 2.2f);
        float alpha = 1.0f - Mathf.SmoothStep(0.50f, 1.0f, t);
        float flashWeight = 1.0f - Mathf.SmoothStep(0f, 0.50f, t);
        Color shardTint = new Color(1f, 0.99f, 0.96f, 1f).Lerp(new Color(1f, 0.62f, 0.42f, 1f), flashWeight * 0.72f);

        for (int i = 0; i < _shards.Length; i++)
        {
            Sprite2D? sp = _shards[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            Vector2 v = _vels[i];
            sp.Position = new Vector2(v.X * ease, v.Y * ease + 115f * t * t);
            sp.Rotation = (i % 2 == 0 ? 1f : -1f) * t * (4.6f + (i % 3) * 0.8f);
            float plane = 0.62f + 0.38f * MathF.Abs(MathF.Cos(t * 9.5f + i));
            sp.Scale = new Vector2(0.40f, 0.40f * plane);
            sp.Modulate = new Color(shardTint.R, shardTint.G, shardTint.B, alpha);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float t = _currentT;
        float alpha = 1.0f - Mathf.SmoothStep(0.34f, 0.96f, t);
        if (alpha <= 0.01f)
            return;

        float ease = 1.0f - MathF.Pow(1.0f - MathF.Max(t, 0.08f), 2.0f);
        Color[] palette = SplashPalette;
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        // 9 angular geometric crack lines radiating from the Boss
        const int crackCount = 9;
        for (int i = 0; i < crackCount; i++)
        {
            float ang = i * (MathF.Tau / crackCount) + 0.22f;
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            Vector2 perp = new(-dir.Y, dir.X);

            float r0 = Mathf.Lerp(14f, 40f, ease);
            float r1 = Mathf.Lerp(44f, 102f, ease);
            float r2 = Mathf.Lerp(68f, 146f + (i % 3) * 18f, ease);
            float kink = (i % 2 == 0 ? 1f : -1f) * 15f;

            Vector2 p0 = dir * r0;
            Vector2 p1 = dir * r1 + perp * kink;
            Vector2 p2 = dir * r2 - perp * (kink * 0.45f);

            _triBuf[0] = p0; _triBuf[1] = p1; _triBuf[2] = p2;
            _triBatch.AddFeatheredPolyline(canvasRid, _triBuf, 3, 3.4f, WithAlpha(CharcoalInk, 0.92f * alpha));
            _triBatch.AddFeatheredSegment(canvasRid, p0, p1, 1.8f, WithAlpha(i % 2 == 0 ? Terracotta : CadmiumYellow, 0.88f * alpha));
        }

        // 8 angular leaded Cubist mini-shard triangles bursting between the crack lines
        const int shardCount = 8;
        for (int i = 0; i < shardCount; i++)
        {
            float ang = i * (MathF.Tau / shardCount) + 0.46f;
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            Vector2 perp = new(-dir.Y, dir.X);
            float dist = Mathf.Lerp(26f, 118f + (i % 3) * 20f, ease);
            float sz = Mathf.Lerp(15f, 9f, t);
            Vector2 c = dir * dist;

            Vector2 v0 = c + dir * sz * 1.35f;
            Vector2 v1 = c - dir * sz * 0.70f + perp * sz * 0.92f;
            Vector2 v2 = c - dir * sz * 0.50f - perp * sz * 0.82f;
            _triBatch.AddTriangle(canvasRid, v0, v1, v2, WithAlpha(palette[i % palette.Length], 0.88f * alpha));
            _triLineBuf[0] = v0; _triLineBuf[1] = v1; _triLineBuf[2] = v2; _triLineBuf[3] = v0;
            _triBatch.AddFeatheredPolyline(canvasRid, _triLineBuf, 4, 2.4f, WithAlpha(CharcoalInk, 0.92f * alpha), closed: true);
        }

        // Snappy 7-sided Cubist vermilion/ivory center shatter flash
        if (t < 0.46f)
        {
            float flashAlpha = (1.0f - t / 0.46f) * 0.90f;
            float r = Mathf.Lerp(24f, 88f, ease);
            const int sides = 7;
            Vector2[] poly = _flashPolyBuf;
            for (int i = 0; i <= sides; i++)
            {
                int idx = i % sides;
                float a = idx * (MathF.Tau / sides) + 0.14f;
                float mod = idx % 2 == 0 ? 1.16f : 0.84f;
                poly[i] = new Vector2(MathF.Cos(a), MathF.Sin(a)) * (r * mod);
            }

            for (int i = 0; i < sides; i++)
            {
                _triBatch.AddTriangle(
                    canvasRid,
                    Vector2.Zero,
                    poly[i],
                    poly[i + 1],
                    WithAlpha(i % 2 == 0 ? Terracotta : BlazingIvory, 0.72f * flashAlpha));
            }

            _triBatch.AddFeatheredPolyline(canvasRid, poly, sides + 1, 3.0f, WithAlpha(CharcoalInk, 0.94f * flashAlpha), closed: true);
        }

        _triBatch.Flush(canvasRid);
    }

    private static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));
}
