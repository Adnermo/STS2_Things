using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Living Van Gogh Starry Night painterly aura mounted behind 想象之兽's <see cref="NCreature"/>
/// while in Starry Night Form, achieving full visual parity with <see cref="NCollageBeastTheatreProps"/>
/// and <see cref="NPicassoBeastTheatreProps"/>:
///   - Soft nocturnal indigo-cobalt halo glow + 3 counter-rotating Van Gogh impasto brushstroke vortex rings.
///   - 6 orbiting twinkling chalk stars &amp; golden crescent halo with warm ochre aureoles.
///   - 14 rising buoyant impasto paint motes &amp; swirling slipstream wisps.
///   - Synchronizes inside-out bloom/collapse with <see cref="NImaginationBeastFormMorph"/> via
///     <see cref="SetMorphReveal"/> and flares dynamically via <see cref="TriggerPulse"/> on attacks/casts/hurt!
/// </summary>
public partial class NStarryBeastAuraProps : Node2D
{
    public const string NodeName = "StarryBeastAuraProps";

    private static readonly Color DeepIndigoGlow = new(0.08f, 0.14f, 0.36f, 1.0f);
    private static readonly Color CobaltStroke = new(0.16f, 0.36f, 0.78f, 1.0f);
    private static readonly Color CeruleanStroke = new(0.32f, 0.62f, 0.94f, 1.0f);
    private static readonly Color CadmiumGold = new(0.99f, 0.80f, 0.28f, 1.0f);
    private static readonly Color StarIvory = new(1.00f, 0.97f, 0.84f, 1.0f);
    private static readonly Color HurtVermilion = new(0.96f, 0.36f, 0.24f, 1.0f);

    private readonly Vector2[] _ellipse28Buf = new Vector2[28];
    private readonly Vector2[] _ellipse24Buf = new Vector2[24];
    private readonly Vector2[] _ellipse20Buf = new Vector2[20];
    private Vector2[]? _ellipseFallbackBuf;
    private readonly Vector2[] _dashPtsBuf = new Vector2[10];
    private readonly Vector2[] _starQuadBuf = new Vector2[4];

    private float _elapsed;
    private float _visibilityAlpha;
    private float? _morphRevealOverride;
    private bool _active;
    private float? _deterministicTime;

    private float _pulseEnergy;
    private float _spinOffset;
    private float _hurtFlash;
    private float _lowPerfRedrawAccum;
    private bool _lastDrawLowPerf;
    private bool _forceNextDraw;

    public NStarryBeastAuraProps()
    {
        Visible = false;
        SetProcess(false);
    }

    public bool IsStarryAuraActive => _active;

    public static NStarryBeastAuraProps? SyncOnCreature(NCreature creatureNode, bool active, float strength01 = 1.0f)
    {
        if (!GodotObject.IsInstanceValid(creatureNode))
            return null;

        NStarryBeastAuraProps? existing = creatureNode.GetNodeOrNull<NStarryBeastAuraProps>(NodeName);
        if (existing == null || !GodotObject.IsInstanceValid(existing))
        {
            if (!active)
                return null;

            existing = new NStarryBeastAuraProps
            {
                Name = NodeName,
                Position = new Vector2(10f, -328f),
                ZIndex = -1,
            };
            creatureNode.AddChild(existing);
            creatureNode.MoveChild(existing, 0);
        }

        existing.SetAuraActive(active, strength01);
        return existing;
    }

    public static NStarryBeastAuraProps? AttachOnVisualHost(Node2D host, Vector2 localCenter, bool active = true)
    {
        if (!GodotObject.IsInstanceValid(host))
            return null;

        NStarryBeastAuraProps? existing = host.GetNodeOrNull<NStarryBeastAuraProps>(NodeName);
        if (existing == null || !GodotObject.IsInstanceValid(existing))
        {
            existing = new NStarryBeastAuraProps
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
        SyncProcessState();
        if (Visible)
        {
            _forceNextDraw = false;
            QueueRedraw();
        }
    }

    public override void _ExitTree()
    {
        SetProcess(false);
        base._ExitTree();
    }

    private bool ShouldProcess()
    {
        if (_deterministicTime.HasValue)
            return false;
        if (_morphRevealOverride.HasValue)
            return _morphRevealOverride.Value > 0.01f || _pulseEnergy > 0.001f || _hurtFlash > 0.001f;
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
        bool activeChanged = _active != active;
        _active = active;
        if (_morphRevealOverride.HasValue)
        {
            ApplyMorphRevealState(_morphRevealOverride.Value);
            return;
        }

        if (_deterministicTime.HasValue)
        {
            _visibilityAlpha = active ? Mathf.Clamp(strength01, 0f, 1f) : 0f;
            bool wantVis = _visibilityAlpha > 0.01f;
            if (Visible != wantVis)
                Visible = wantVis;
            SyncProcessState();
            if (wantVis)
                QueueRedraw();
            return;
        }

        bool becameVisible = false;
        if (active && !Visible)
        {
            Visible = true;
            becameVisible = true;
        }
        if (activeChanged || becameVisible)
            _forceNextDraw = true;
        SyncProcessState();
        if (becameVisible)
        {
            _lowPerfRedrawAccum = 0f;
            QueueRedraw();
        }
    }

    /// <summary>
    /// Synchronizes an inside-out radial bloom/collapse reveal (<c>0..1</c>) during
    /// <see cref="NImaginationBeastFormMorph"/>. Pass <c>null</c> once the morph completes.
    /// </summary>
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
            bool wantVis = _visibilityAlpha > 0.01f;
            if (Visible != wantVis)
                Visible = wantVis;
            _forceNextDraw = wantVis;
            SyncProcessState();
            if (wantVis)
                QueueRedraw();
        }
    }

    public void TriggerPulse(float intensity = 1.0f, bool isHurt = false)
    {
        float clamped = Mathf.Clamp(intensity, 0.2f, 1.8f);
        _pulseEnergy = MathF.Max(_pulseEnergy, clamped);
        if (isHurt)
        {
            _hurtFlash = MathF.Max(_hurtFlash, Mathf.Clamp(clamped, 0.35f, 1.0f));
        }

        _forceNextDraw = true;
        _lowPerfRedrawAccum = 0f;
        SyncProcessState();
        if (Visible)
            QueueRedraw();
    }

    private void ApplyMorphRevealState(float reveal01)
    {
        _visibilityAlpha = reveal01;
        bool wantVis = reveal01 > 0.01f;
        if (Visible != wantVis)
            Visible = wantVis;
        _forceNextDraw = wantVis;
        SyncProcessState();
        if (wantVis)
            QueueRedraw();
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTime = timeSeconds;
        if (timeSeconds.HasValue)
        {
            _visibilityAlpha = _morphRevealOverride ?? (_active ? 1f : 0f);
            bool wantVis = _visibilityAlpha > 0.01f;
            if (Visible != wantVis)
                Visible = wantVis;
            SyncProcessState();
            if (wantVis)
                QueueRedraw();
        }
        else
        {
            _forceNextDraw = true;
            SyncProcessState();
        }
    }

    public override void _Process(double delta)
    {
        if (_deterministicTime.HasValue)
        {
            SyncProcessState();
            return;
        }

        float dt = (float)delta;
        _elapsed += dt;
        if (_pulseEnergy > 0.001f)
        {
            _spinOffset += dt * _pulseEnergy * 2.4f;
            _pulseEnergy = Mathf.MoveToward(_pulseEnergy, 0f, dt * 1.9f);
            if (_pulseEnergy <= 0.001f)
                _pulseEnergy = 0f;
        }
        else
        {
            _pulseEnergy = 0f;
        }

        if (_hurtFlash > 0.001f)
        {
            _hurtFlash = Mathf.MoveToward(_hurtFlash, 0f, dt * 3.4f);
            if (_hurtFlash <= 0.001f)
                _hurtFlash = 0f;
        }
        else
        {
            _hurtFlash = 0f;
        }

        bool wantVis;
        if (_morphRevealOverride.HasValue)
        {
            _visibilityAlpha = _morphRevealOverride.Value;
            wantVis = _visibilityAlpha > 0.01f;
        }
        else
        {
            float target = _active ? 1f : 0f;
            _visibilityAlpha = Mathf.MoveToward(_visibilityAlpha, target, dt * 3.0f);
            if (!_active && _visibilityAlpha <= 0.001f)
                _visibilityAlpha = 0f;
            wantVis = _visibilityAlpha > 0.005f;
        }

        bool becameVisible = wantVis && !Visible;
        if (Visible != wantVis)
            Visible = wantVis;

        if (!wantVis)
        {
            _lowPerfRedrawAccum = 0f;
            _forceNextDraw = false;
            SyncProcessState();
            return;
        }

        if (!IsVisibleInTree())
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        if (lowPerf)
        {
            const float lowPerfInterval = 1f / 30f;
            _lowPerfRedrawAccum += dt;
            if (!becameVisible && !_forceNextDraw && _lastDrawLowPerf && _lowPerfRedrawAccum < lowPerfInterval)
                return;
            _lowPerfRedrawAccum = _lowPerfRedrawAccum >= lowPerfInterval
                ? MathF.Min(_lowPerfRedrawAccum - lowPerfInterval, lowPerfInterval)
                : 0f;
        }
        else
        {
            _lowPerfRedrawAccum = 0f;
        }

        _lastDrawLowPerf = lowPerf;
        _forceNextDraw = false;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float a = _visibilityAlpha;
        if (a <= 0.005f)
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float t = _deterministicTime ?? _elapsed;
        float pulse = _pulseEnergy;
        float bloom = _morphRevealOverride.HasValue ? Mathf.Lerp(0.22f, 1.0f, a) : (0.76f + 0.24f * a);
        float scaleKick = (1.0f + 0.11f * pulse) * bloom;
        float breathe = 1.0f + 0.032f * MathF.Sin(t * 1.75f);
        float rxBase = 232f * scaleKick * breathe;
        float ryBase = 138f * scaleKick * breathe;

        // 1. Soft nocturnal cobalt-indigo luminous aura behind the whale's torso
        Color glowTint = DeepIndigoGlow.Lerp(HurtVermilion, _hurtFlash * 0.45f);
        DrawEllipseFilled(Vector2.Zero, rxBase * 1.18f, ryBase * 1.18f, new Color(glowTint.R, glowTint.G, glowTint.B, 0.17f * a), 28);
        DrawEllipseFilled(Vector2.Zero, rxBase * 0.84f, ryBase * 0.84f, new Color(CobaltStroke.R, CobaltStroke.G, CobaltStroke.B, (0.14f + 0.10f * pulse) * a), 24);
        DrawEllipseFilled(new Vector2(-18f, -12f) * bloom, rxBase * 0.48f, ryBase * 0.48f, new Color(CadmiumGold.R, CadmiumGold.G, CadmiumGold.B, (0.09f + 0.09f * pulse) * a), 20);

        // 2. Three counter-rotating Van Gogh impasto brushstroke vortex rings
        float baseSpin = t * 0.42f + _spinOffset;
        DrawBrushstrokeVortexRing(
            rx: rxBase * 1.06f,
            ry: ryBase * 1.02f,
            tilt: -0.09f,
            spin: baseSpin,
            dashCount: lowPerf ? 8 : 11,
            arcSpan: 0.36f,
            width: 5.5f + 2.0f * pulse,
            color: CobaltStroke.Lerp(CeruleanStroke, 0.45f),
            alpha: (0.48f + 0.22f * pulse) * a,
            time: t,
            wavePhase: 0.0f);

        DrawBrushstrokeVortexRing(
            rx: rxBase * 0.86f,
            ry: ryBase * 0.80f,
            tilt: 0.07f,
            spin: -baseSpin * 1.35f + 0.9f,
            dashCount: lowPerf ? 7 : 9,
            arcSpan: 0.42f,
            width: 4.4f + 1.8f * pulse,
            color: CeruleanStroke.Lerp(CadmiumGold, 0.38f + 0.35f * pulse).Lerp(HurtVermilion, _hurtFlash * 0.55f),
            alpha: (0.56f + 0.24f * pulse) * a,
            time: t,
            wavePhase: 1.7f);

        DrawBrushstrokeVortexRing(
            rx: rxBase * 0.64f,
            ry: ryBase * 0.62f,
            tilt: -0.05f,
            spin: baseSpin * 1.85f + 2.1f,
            dashCount: lowPerf ? 5 : 7,
            arcSpan: 0.48f,
            width: 3.4f + 1.4f * pulse,
            color: CadmiumGold.Lerp(StarIvory, 0.32f).Lerp(HurtVermilion, _hurtFlash * 0.42f),
            alpha: (0.62f + 0.24f * pulse) * a,
            time: t,
            wavePhase: 3.1f);

        // 3. Orbiting hand-painted twinkling chalk stars & golden halo aureoles
        int starCount = lowPerf ? 5 : 6;
        int starArcSegs = lowPerf ? 12 : 16;
        for (int i = 0; i < starCount; i++)
        {
            float fi = i;
            float speed = (i % 2 == 0 ? 0.56f : -0.44f) * (1.0f + 0.35f * pulse);
            float ang = t * speed + fi * (MathF.Tau / starCount) + _spinOffset * 0.45f;
            float orbitRx = rxBase * (0.94f + 0.18f * (i % 3));
            float orbitRy = ryBase * (0.90f + 0.16f * ((i + 1) % 2));
            Vector2 pos = new(MathF.Cos(ang) * orbitRx, MathF.Sin(ang) * orbitRy);
            float twinkle = 0.72f + 0.28f * MathF.Sin(t * (3.2f + i * 0.55f) + fi * 1.9f);
            float starRadius = (7.0f + (i % 3) * 2.8f) * twinkle * (1.0f + 0.22f * pulse) * bloom;

            // Warm Van Gogh concentric ochre aureole ring around each star
            DrawCircle(pos, starRadius * 2.15f, new Color(CadmiumGold.R, CadmiumGold.G, CadmiumGold.B, 0.14f * twinkle * a));
            DrawArc(pos, starRadius * 1.55f, 0f, MathF.Tau, starArcSegs, new Color(CadmiumGold.R, CadmiumGold.G, CadmiumGold.B, 0.36f * twinkle * a), 1.6f, true);
            DrawStarBurst(pos, starRadius, t * (i % 2 == 0 ? 0.8f : -0.7f) + fi, StarIvory, CadmiumGold, (0.88f * twinkle) * a);
        }

        // 4. Buoyant rising impasto paint motes & drifting stardust wake
        int moteCount = lowPerf ? 9 : 14;
        for (int i = 0; i < moteCount; i++)
        {
            float seed = i * 1.6180339f;
            float cycle = (t * (0.24f + (i % 4) * 0.055f) + (seed % 1.0f)) % 1.0f;
            float fade = MathF.Sin(cycle * MathF.PI);
            float xStart = MathF.Sin(seed * 4.3f) * 235f * bloom;
            float xDrift = MathF.Sin(t * 1.9f + seed * 3.1f) * 24f + cycle * 42f;
            float yPos = (98f - cycle * 220f + MathF.Cos(seed * 2.7f) * 32f) * bloom;
            Vector2 mPos = new(xStart + xDrift, yPos);

            Color moteCol = (i % 3) switch
            {
                0 => CadmiumGold,
                1 => CeruleanStroke,
                _ => StarIvory,
            };
            float rad = (2.2f + (i % 3) * 1.4f) * (0.65f + 0.35f * fade) * bloom;
            DrawCircle(mPos, rad * 1.9f, new Color(moteCol.R, moteCol.G, moteCol.B, 0.18f * fade * a));
            DrawCircle(mPos, rad, new Color(moteCol.R, moteCol.G, moteCol.B, 0.78f * fade * a));
        }
    }

    private Vector2[] GetEllipseBuffer(int segments)
    {
        switch (segments)
        {
            case 28:
                return _ellipse28Buf;
            case 24:
                return _ellipse24Buf;
            case 20:
                return _ellipse20Buf;
            default:
                if (_ellipseFallbackBuf == null || _ellipseFallbackBuf.Length != segments)
                    _ellipseFallbackBuf = new Vector2[segments];
                return _ellipseFallbackBuf;
        }
    }

    private void DrawEllipseFilled(Vector2 center, float rx, float ry, Color color, int segments)
    {
        if (rx < 1f || ry < 1f || color.A <= 0.002f)
            return;

        Vector2[] pts = GetEllipseBuffer(segments);
        for (int i = 0; i < segments; i++)
        {
            float ang = i * (MathF.Tau / segments);
            pts[i] = center + new Vector2(MathF.Cos(ang) * rx, MathF.Sin(ang) * ry);
        }

        DrawColoredPolygon(pts, color);
    }

    private void DrawBrushstrokeVortexRing(
        float rx,
        float ry,
        float tilt,
        float spin,
        int dashCount,
        float arcSpan,
        float width,
        Color color,
        float alpha,
        float time,
        float wavePhase)
    {
        if (alpha <= 0.004f || rx < 4f || ry < 4f)
            return;

        float cosT = MathF.Cos(tilt);
        float sinT = MathF.Sin(tilt);
        const int segs = 9;
        Vector2[] pts = _dashPtsBuf;

        for (int d = 0; d < dashCount; d++)
        {
            float baseAng = spin + d * (MathF.Tau / dashCount);
            float radialRipple = 1.0f + 0.06f * MathF.Sin(time * 2.2f + d * 1.3f + wavePhase);
            float localAlpha = alpha * (0.68f + 0.32f * MathF.Sin(time * 2.8f + d * 2.1f + wavePhase));

            for (int s = 0; s <= segs; s++)
            {
                float u = s / (float)segs;
                float ang = baseAng + u * arcSpan;
                float swirl = radialRipple * (0.96f + 0.08f * MathF.Sin(u * MathF.PI));
                float ex = MathF.Cos(ang) * rx * swirl;
                float ey = MathF.Sin(ang) * ry * swirl;
                pts[s] = new Vector2(ex * cosT - ey * sinT, ex * sinT + ey * cosT);
            }

            // Outer translucent painterly brush wash + bright inner impasto ridge
            DrawPolyline(pts, new Color(color.R, color.G, color.B, localAlpha * 0.42f), width * 1.9f, true);
            DrawPolyline(pts, new Color(color.R, color.G, color.B, localAlpha), width, true);
        }
    }

    private void DrawStarBurst(Vector2 center, float radius, float rotation, Color coreColor, Color glowColor, float alpha)
    {
        if (radius < 1f || alpha <= 0.005f)
            return;

        float cosR = MathF.Cos(rotation);
        float sinR = MathF.Sin(rotation);
        Vector2 xAxis = new(cosR, sinR);
        Vector2 yAxis = new(-sinR, cosR);
        Vector2[] q = _starQuadBuf;

        Color glow = new(glowColor.R, glowColor.G, glowColor.B, alpha * 0.72f);
        float gw = radius * 0.30f;
        q[0] = center + xAxis * radius;
        q[1] = center + yAxis * gw;
        q[2] = center - xAxis * radius;
        q[3] = center - yAxis * gw;
        DrawColoredPolygon(q, glow);

        q[0] = center + yAxis * radius;
        q[1] = center - xAxis * gw;
        q[2] = center - yAxis * radius;
        q[3] = center + xAxis * gw;
        DrawColoredPolygon(q, glow);

        Color core = new(coreColor.R, coreColor.G, coreColor.B, alpha);
        float cr = radius * 0.62f;
        float cw = radius * 0.22f;
        q[0] = center + xAxis * cr;
        q[1] = center + yAxis * cw;
        q[2] = center - xAxis * cr;
        q[3] = center - yAxis * cw;
        DrawColoredPolygon(q, core);

        q[0] = center + yAxis * cr;
        q[1] = center - xAxis * cw;
        q[2] = center - yAxis * cr;
        q[3] = center + xAxis * cw;
        DrawColoredPolygon(q, core);
    }
}
