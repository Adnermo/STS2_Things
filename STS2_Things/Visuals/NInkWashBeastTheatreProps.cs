using System;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Living 60 FPS Song-Yuan splash-ink &amp; martial calligraphy aura and attack VFX mounted on
/// 想象之兽's <see cref="NCreature"/> while in InkWash Form:
///   - Persistent behind-body aura (<c>ZIndex = -1</c>): slowly rotating calligraphic Zen Enso halo +
///     flanking antique cinnabar square seal &amp; ink-cloud swirl + 5 smoothly orbiting cranes,
///     ink-clouds &amp; feibai slashes + layered convex sumi/Xuan-paper cloud ribbons, dry-brush arcs &amp;
///     cinnabar embers, flaring reactively via <see cref="TriggerPulse"/>.
///   - <see cref="PlayInkSweepVfx"/>: 2-beat martial calligraphy slash (beat 0: downward feibai ink &amp;
///     cinnabar crescent + ink droplets + weak shake; beat 1: counter-arc twin cross-slash 1.2x +
///     vermilion seal stamp flash + soaring crane silhouette + medium shake).
///   - <see cref="PlayBlankMistVfx"/>: expanding serene Xuan rice-paper cloud-mist ring + drifting
///     ink-clouds, cranes &amp; cinnabar seals blooming outward during <c>CLOUD_BLANK_MOVE</c> &amp; form entry.
///   - <see cref="PlaySumiTorrentVfx"/>: Boss-to-Player ultimate 泼墨飞瀑 (Splash-Ink Waterfall Dragon
///     Wave) multi-ribbon sumi &amp; feibai calligraphic torrent detonating into an Enso Zen impact ring,
///     cinnabar seal stamp flash, flying cranes &amp; ink droplets + strong shake.
///   - <see cref="PlayHurtInkSplashVfx"/>: snappy 0.58s wet sumi-ink splatter burst + flying cinnabar
///     embers &amp; ink-cloud wisps on incoming damage.
/// </summary>
public partial class NInkWashBeastTheatreProps : Node2D
{
    public const string NodeName = "InkWashBeastTheatreProps";

    internal static readonly Color CharredSumi = new(0.078f, 0.090f, 0.110f, 1.0f);   // #14171C
    internal static readonly Color WetInkWash = new(0.18f, 0.20f, 0.23f, 1.0f);
    internal static readonly Color MistInk = new(0.42f, 0.44f, 0.46f, 1.0f);
    internal static readonly Color XuanIvory = new(0.953f, 0.925f, 0.867f, 1.0f);     // #F3ECDD
    internal static readonly Color BrightFeibai = new(0.985f, 0.968f, 0.925f, 1.0f);
    internal static readonly Color CinnabarRed = new(0.776f, 0.180f, 0.133f, 1.0f);   // #C62E22
    internal static readonly Color CinnabarGlow = new(0.92f, 0.30f, 0.20f, 1.0f);

    private Sprite2D? _ensoHalo;
    private Sprite2D? _sealFlank;
    private Sprite2D? _cloudFlank;
    private readonly Sprite2D?[] _orbitSprites = new Sprite2D?[5];
    private readonly bool[] _orbitIsCrane = new bool[5];
    private readonly bool[] _orbitIsSlash = new bool[5];

    private float _elapsed;
    private float _visibilityAlpha;
    private float? _morphRevealOverride;
    private bool _active;
    private float? _deterministicTime;
    private float _pulseEnergy;
    private float _spinOffset;
    private float _hurtFlash;
    private int _lastLowPerfTick30 = int.MinValue;
    private bool _lastLowPerfEnabled;

    public bool IsInkWashAuraActive => _active;

    public static NInkWashBeastTheatreProps? SyncOnCreature(NCreature creatureNode, bool active, float strength01 = 1.0f)
    {
        if (!GodotObject.IsInstanceValid(creatureNode))
            return null;

        NInkWashBeastTheatreProps? existing = creatureNode.GetNodeOrNull<NInkWashBeastTheatreProps>(NodeName);
        if (existing == null || !GodotObject.IsInstanceValid(existing))
        {
            if (!active)
                return null;

            existing = new NInkWashBeastTheatreProps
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

    public static NInkWashBeastTheatreProps? AttachOnVisualHost(Node2D host, Vector2 localCenter, bool active = true)
    {
        if (!GodotObject.IsInstanceValid(host))
            return null;

        NInkWashBeastTheatreProps? existing = host.GetNodeOrNull<NInkWashBeastTheatreProps>(NodeName);
        if (existing == null || !GodotObject.IsInstanceValid(existing))
        {
            existing = new NInkWashBeastTheatreProps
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
        ApplyPose(0f);
        SetVisibleGuarded(_visibilityAlpha > 0.005f);
        SyncProcessState();
    }

    private void BuildSprites()
    {
        _ensoHalo = CreateSprite(NInkWashTheatreStage.EnsoHaloTexPath, Vector2.Zero, new Vector2(1.16f, 1.16f), 0.78f);
        _sealFlank = CreateSprite(NInkWashTheatreStage.VermilionSealTexPath, new Vector2(166f, -82f), new Vector2(0.38f, 0.38f), 0.88f);
        _cloudFlank = CreateSprite(NInkWashTheatreStage.InkLotusTexPath, new Vector2(-168f, 52f), new Vector2(0.54f, 0.54f), 0.82f);

        string[] orbitPaths =
        [
            NInkWashTheatreStage.CraneTexPath,
            NInkWashTheatreStage.InkLotusTexPath,
            NInkWashTheatreStage.BrushSlashTexPath,
            NInkWashTheatreStage.CraneTexPath,
            NInkWashTheatreStage.InkLotusTexPath,
        ];
        for (int i = 0; i < _orbitSprites.Length; i++)
        {
            string path = orbitPaths[i];
            _orbitIsCrane[i] = path == NInkWashTheatreStage.CraneTexPath;
            _orbitIsSlash[i] = path == NInkWashTheatreStage.BrushSlashTexPath;
            float baseScale = _orbitIsCrane[i] ? 0.44f : (_orbitIsSlash[i] ? 0.42f : 0.46f);
            _orbitSprites[i] = CreateSprite(path, Vector2.Zero, new Vector2(baseScale, baseScale), 0.88f);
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
        _lastLowPerfTick30 = int.MinValue;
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
            ApplyPose(_deterministicTime.Value);
        }
        else if (active && !Visible)
        {
            SetVisibleGuarded(true);
        }

        SyncProcessState();
    }

    /// <summary>
    /// Triggers a fluid Song-Yuan aura pulse on attacks, casts, or incoming damage:
    /// expands the Enso Zen halo smoothly with a warm cinnabar lacquer rim and accelerates
    /// the surrounding calligraphy ink ribbons &amp; cranes!
    /// </summary>
    public void TriggerPulse(float intensity = 1.0f, bool isHurt = false)
    {
        float clamped = Mathf.Clamp(intensity, 0.1f, 1.6f);
        _pulseEnergy = Mathf.Clamp(Mathf.Max(_pulseEnergy, clamped), 0f, 1.6f);
        _lastLowPerfTick30 = int.MinValue;
        if (isHurt)
        {
            _hurtFlash = Mathf.Clamp(Mathf.Max(_hurtFlash, clamped), 0f, 1.5f);
        }

        if (Visible)
        {
            ApplyPose(_deterministicTime ?? _elapsed);
        }

        SyncProcessState();
    }

    public void SetMorphReveal(float? reveal01)
    {
        _morphRevealOverride = reveal01.HasValue ? Mathf.Clamp(reveal01.Value, 0f, 1f) : null;
        _lastLowPerfTick30 = int.MinValue;
        if (_morphRevealOverride.HasValue)
        {
            ApplyMorphRevealState(_morphRevealOverride.Value);
        }
        else
        {
            _visibilityAlpha = _active ? 1f : 0f;
            SetVisibleGuarded(_visibilityAlpha > 0.01f);
            ApplyPose(_deterministicTime ?? _elapsed);
        }

        SyncProcessState();
    }

    private void ApplyMorphRevealState(float reveal01)
    {
        _visibilityAlpha = reveal01;
        SetVisibleGuarded(reveal01 > 0.01f);
        ApplyPose(_deterministicTime ?? _elapsed);
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTime = timeSeconds;
        _lastLowPerfTick30 = int.MinValue;
        if (timeSeconds.HasValue)
        {
            _visibilityAlpha = _morphRevealOverride ?? (_active ? 1f : 0f);
            SetVisibleGuarded(_visibilityAlpha > 0.01f);
            ApplyPose(timeSeconds.Value);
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
                _spinOffset += dt * _pulseEnergy * 1.65f;
                _pulseEnergy = Mathf.MoveToward(_pulseEnergy, 0f, dt * 1.85f);
            }
            else
            {
                _pulseEnergy = 0f;
            }

            if (_hurtFlash > 0.001f)
            {
                _hurtFlash = Mathf.MoveToward(_hurtFlash, 0f, dt * 2.85f);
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
                _visibilityAlpha = Mathf.MoveToward(_visibilityAlpha, target, dt * 3.0f);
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

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        if (lowPerf && !_deterministicTime.HasValue)
        {
            int tick30 = (int)MathF.Floor(_elapsed * 30.0f);
            if (_lastLowPerfEnabled && tick30 == _lastLowPerfTick30)
                return;
            _lastLowPerfTick30 = tick30;
        }
        else if (_lastLowPerfEnabled != lowPerf)
        {
            _lastLowPerfTick30 = int.MinValue;
        }
        _lastLowPerfEnabled = lowPerf;

        ApplyPose(_deterministicTime ?? _elapsed);
    }

    private void ApplyPose(float t)
    {
        float a = _visibilityAlpha;
        float pulseLevel = Mathf.Clamp(_pulseEnergy, 0f, 1.6f);
        float hurtLevel = Mathf.Clamp(_hurtFlash, 0f, 1.5f);
        float haloKick = 1.0f + 0.15f * Mathf.Clamp(pulseLevel, 0f, 1.3f);

        float bloomScale = _morphRevealOverride.HasValue ? Mathf.Lerp(0.24f, 1.0f, a) : (0.74f + 0.26f * a);
        float bloomRadial = _morphRevealOverride.HasValue ? Mathf.Lerp(0.22f, 1.0f, a) : 1.0f;

        Color baseTint = new(1f, 0.99f, 0.96f, 1f);
        Color cinnabarTint = new(1.00f, 0.44f, 0.34f, 1f);
        Color activeTint = hurtLevel > 0.001f
            ? baseTint.Lerp(cinnabarTint, Mathf.Clamp(hurtLevel * 0.72f, 0f, 0.80f))
            : (pulseLevel > 0.001f
                ? baseTint.Lerp(new Color(1.00f, 0.86f, 0.76f, 1f), Mathf.Clamp(pulseLevel * 0.45f, 0f, 0.55f))
                : baseTint);

        if (_ensoHalo != null && GodotObject.IsInstanceValid(_ensoHalo))
        {
            _ensoHalo.Rotation = t * 0.22f + _spinOffset * 0.72f;
            float breathe = (1.16f + 0.045f * MathF.Sin(t * 1.45f)) * haloKick;
            _ensoHalo.Scale = new Vector2(breathe, breathe) * bloomScale;
            _ensoHalo.Modulate = new Color(activeTint.R, activeTint.G, activeTint.B, Mathf.Min(1f, (0.78f + 0.16f * pulseLevel) * a));
        }

        if (_sealFlank != null && GodotObject.IsInstanceValid(_sealFlank))
        {
            float bobY = MathF.Sin(t * 1.35f) * 9f;
            float driftX = MathF.Cos(t * 0.92f) * 5f + 12f * pulseLevel;
            _sealFlank.Position = new Vector2(166f + driftX, -82f + bobY - 8f * pulseLevel) * bloomRadial;
            _sealFlank.Rotation = MathF.Sin(t * 0.85f) * 0.07f;
            float s = 0.38f * bloomScale * (1.0f + 0.14f * pulseLevel);
            _sealFlank.Scale = new Vector2(s, s);
            _sealFlank.Modulate = new Color(1f, 0.96f, 0.92f, Mathf.Min(1f, (0.88f + 0.12f * pulseLevel) * a));
        }

        if (_cloudFlank != null && GodotObject.IsInstanceValid(_cloudFlank))
        {
            float bobY = MathF.Cos(t * 1.18f + 0.7f) * 10f;
            float driftX = MathF.Sin(t * 0.88f) * 8f - 10f * pulseLevel;
            _cloudFlank.Position = new Vector2(-168f + driftX, 52f + bobY) * bloomRadial;
            _cloudFlank.Rotation = MathF.Sin(t * 0.95f + 0.4f) * 0.08f;
            float s = 0.54f * bloomScale * (1.0f + 0.08f * pulseLevel);
            _cloudFlank.Scale = new Vector2(s, s * (0.94f + 0.06f * MathF.Sin(t * 1.6f)));
            _cloudFlank.Modulate = new Color(activeTint.R, activeTint.G, activeTint.B, 0.82f * a);
        }

        for (int i = 0; i < _orbitSprites.Length; i++)
        {
            Sprite2D? sp = _orbitSprites[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            float speed = (i % 2 == 0 ? 0.46f : -0.38f) * (1.0f + 0.32f * pulseLevel);
            float orbitAng = t * speed + _spinOffset * 0.42f + i * (MathF.Tau / _orbitSprites.Length);
            float rx = (232f + (i % 3) * 24f) * bloomRadial * (1.0f + 0.10f * pulseLevel);
            float ry = (118f + (i % 2) * 22f) * bloomRadial * (1.0f + 0.10f * pulseLevel);
            Vector2 pos = new(MathF.Cos(orbitAng) * rx, MathF.Sin(orbitAng) * ry);
            sp.Position = pos;

            if (_orbitIsCrane[i])
            {
                float vx = -MathF.Sin(orbitAng) * speed;
                sp.FlipH = vx < 0f;
                sp.Rotation = MathF.Sin(t * 1.9f + i * 1.5f) * 0.10f;
                float flap = 0.86f + 0.14f * MathF.Sin(t * 3.8f + i * 2.1f);
                float sc = 0.44f * bloomScale * (1.0f + 0.08f * pulseLevel);
                sp.Scale = new Vector2(sc, sc * flap);
            }
            else if (_orbitIsSlash[i])
            {
                Vector2 tangent = new(-MathF.Sin(orbitAng) * rx * speed, MathF.Cos(orbitAng) * ry * speed);
                sp.Rotation = MathF.Atan2(tangent.Y, tangent.X) + MathF.PI * 0.5f;
                float sc = 0.42f * bloomScale * (1.0f + 0.14f * pulseLevel);
                sp.Scale = new Vector2(sc, sc);
            }
            else
            {
                sp.Rotation = MathF.Sin(t * 1.25f + i * 1.3f) * 0.14f;
                float sc = 0.46f * bloomScale * (1.0f + 0.08f * pulseLevel);
                sp.Scale = new Vector2(sc, sc * (0.92f + 0.08f * MathF.Cos(t * 1.8f + i)));
            }

            sp.Modulate = new Color(activeTint.R, activeTint.G, activeTint.B, 0.88f * a);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float a = _visibilityAlpha;
        if (a <= 0.008f)
            return;

        float t = _deterministicTime ?? _elapsed;
        float pulse = Mathf.Clamp(_pulseEnergy, 0f, 1.6f);
        float hurt = Mathf.Clamp(_hurtFlash, 0f, 1.5f);
        float bloom = _morphRevealOverride.HasValue ? Mathf.Lerp(0.24f, 1.0f, a) : (0.74f + 0.26f * a);
        float scale = (1.0f + 0.14f * Mathf.Clamp(pulse, 0f, 1.3f)) * bloom;
        float breathe = 1.0f + 0.028f * MathF.Sin(t * 1.45f);
        float rxBase = 228f * scale * breathe;
        float ryBase = 136f * scale * breathe;

        // 1. Flowing multi-layer translucent sumi-ink & Xuan rice-paper calligraphic cloud ribbons
        //    (all 4 ribbons = 64 convex quads batched into ONE single CanvasItemAddTriangleArray draw call!)
        float spin = t * 0.34f + _spinOffset * 0.65f;
        _orbitBatchVertCount = 0;
        _orbitBatchIndexCount = 0;
        AppendInkRibbonOrbit(
            rxBase * 1.04f, ryBase * 1.00f, tilt: -0.08f,
            startAng: spin, arcSpan: 2.35f, maxHalfWidth: 16f * bloom,
            color: WetInkWash, alpha: (0.28f + 0.16f * pulse) * a, time: t, waveFreq: 4.0f);
        AppendInkRibbonOrbit(
            rxBase * 1.04f, ryBase * 1.00f, tilt: -0.08f,
            startAng: spin + MathF.PI, arcSpan: 2.15f, maxHalfWidth: 14f * bloom,
            color: CharredSumi, alpha: (0.34f + 0.16f * pulse) * a, time: t + 1.2f, waveFreq: 3.5f);
        AppendInkRibbonOrbit(
            rxBase * 0.86f, ryBase * 0.82f, tilt: 0.07f,
            startAng: -spin * 1.25f + 0.6f, arcSpan: 2.60f, maxHalfWidth: 10f * bloom,
            color: XuanIvory, alpha: (0.32f + 0.18f * pulse) * a, time: t + 2.1f, waveFreq: 5.0f);

        // Cinnabar lacquer accent ribbon flaring around the Enso on attacks, casts, and hurt!
        float rimAlpha = (0.26f + 0.42f * pulse + 0.38f * hurt) * a;
        Color rimCol = CinnabarRed.Lerp(CinnabarGlow, Mathf.Clamp(pulse * 0.45f + hurt * 0.55f, 0f, 1f));
        AppendInkRibbonOrbit(
            rxBase * 0.72f, ryBase * 0.70f, tilt: -0.04f,
            startAng: spin * 1.55f + 1.8f, arcSpan: 2.25f, maxHalfWidth: (6.5f + 4.0f * pulse) * bloom,
            color: rimCol, alpha: Mathf.Min(0.88f, rimAlpha), time: t + 0.7f, waveFreq: 6.0f);
        FlushInkRibbonOrbitBatch();

        // 2. Delicate calligraphic feibai dry-brush ink-arc trails sweeping around the halo
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();
        for (int s = 0; s < 5; s++)
        {
            float baseAng = spin * (s % 2 == 0 ? 1.15f : -0.95f) + s * (MathF.Tau / 5f);
            const int segs = 12;
            Vector2[] pts = _feibaiTrailBuf;
            float rx = rxBase * (0.78f + (s % 3) * 0.14f);
            float ry = ryBase * (0.76f + (s % 2) * 0.16f);
            for (int k = 0; k <= segs; k++)
            {
                float u = k / (float)segs;
                float ang = baseAng + u * 0.92f;
                float wob = 1.0f + 0.05f * MathF.Sin(u * MathF.PI * 2f + t * 2.1f + s);
                pts[k] = new Vector2(MathF.Cos(ang) * rx * wob, MathF.Sin(ang) * ry * wob);
            }

            Color trailCol = (s % 3 == 0) ? XuanIvory : (s == 4 ? rimCol : CharredSumi);
            _triBatch.AddFeatheredPolyline(canvasRid, pts, segs + 1, (2.4f + (s % 2) * 1.2f) * bloom, WithAlpha(trailCol, (0.48f + 0.24f * pulse) * a));
        }

        // 3. Floating ink-splatter teardrop droplets & glowing vermilion embers
        int moteCount = ThingsPerfProfile.IsLowPerfEnabled ? 9 : 14;
        for (int i = 0; i < moteCount; i++)
        {
            float seed = i * 1.6180339f;
            float cycle = (t * (0.20f + (i % 4) * 0.045f) + (seed % 1.0f)) % 1.0f;
            float fade = MathF.Sin(cycle * MathF.PI);
            float xStart = MathF.Sin(seed * 4.7f) * 238f * bloom;
            float xDrift = MathF.Sin(t * 1.45f + seed * 3.1f) * 22f + cycle * 32f;
            float yPos = (96f - cycle * 218f + MathF.Cos(seed * 2.9f) * 28f) * bloom;
            Vector2 mPos = new(xStart + xDrift, yPos);
            float sz = (4.8f + (i % 3) * 2.4f) * (0.65f + 0.35f * fade) * bloom;

            if (i % 3 == 0)
            {
                // Vermilion seal ember diamond (strictly convex 4-vertex quad!)
                AddEmberDiamondBatched(_triBatch, canvasRid, mPos, sz * 1.15f, t * 1.6f + seed, WithAlpha(CinnabarGlow, (0.74f + 0.22f * pulse) * fade * a));
            }
            else
            {
                // Calligraphic ink droplet teardrop (strictly convex 4-vertex quad!)
                Vector2 velDir = new Vector2(0.28f + MathF.Cos(t * 1.45f + seed * 3.1f) * 0.22f, -1.0f).Normalized();
                Color dropCol = (i % 4 == 1) ? XuanIvory : CharredSumi;
                AddInkDropletBatched(_triBatch, canvasRid, mPos, velDir, sz * 1.45f, sz * 0.62f, WithAlpha(dropCol, 0.72f * fade * a));
            }
        }
        _triBatch.Flush(canvasRid);
    }

    private const int OrbitRibbonSteps = 16;
    private const int OrbitRibbonVertsPerRibbon = (OrbitRibbonSteps + 1) * 2;
    private const int OrbitRibbonIndicesPerRibbon = OrbitRibbonSteps * 6;
    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 3072);
    private readonly Vector2[] _feibaiTrailBuf = new Vector2[13];
    private readonly Vector2[] _orbitBatchVerts = new Vector2[4 * OrbitRibbonVertsPerRibbon];
    private readonly Color[] _orbitBatchCols = new Color[4 * OrbitRibbonVertsPerRibbon];
    private readonly int[] _orbitBatchIndices = new int[4 * OrbitRibbonIndicesPerRibbon];
    private int _orbitBatchVertCount;
    private int _orbitBatchIndexCount;

    private static readonly Vector2[] InkDropletQuadBuf = new Vector2[4];
    private static readonly Vector2[] EmberDiamondQuadBuf = new Vector2[4];
    private static Vector2[] _annularOuterBuf = new Vector2[48];
    private static Vector2[] _annularInnerBuf = new Vector2[48];
    private static Vector2[] _stripVertsBuf = new Vector2[96];
    private static Color[] _stripColsBuf = new Color[96];
    private static int[] _stripIndicesBuf = new int[288];

    private static T[] EnsureScratch<T>(ref T[] buf, int requiredLen)
    {
        if (buf.Length < requiredLen)
            buf = new T[requiredLen];
        return buf;
    }

    private void AppendInkRibbonOrbit(
        float rx,
        float ry,
        float tilt,
        float startAng,
        float arcSpan,
        float maxHalfWidth,
        Color color,
        float alpha,
        float time,
        float waveFreq)
    {
        if (alpha <= 0.004f || maxHalfWidth < 1.2f || rx < 12f || ry < 12f)
            return;

        float cosT = MathF.Cos(tilt);
        float sinT = MathF.Sin(tilt);
        const int steps = OrbitRibbonSteps;
        Color fill = WithAlpha(color, alpha);
        int baseVert = _orbitBatchVertCount;
        int v = baseVert;

        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            float ang = startAng + u * arcSpan;
            float taper = MathF.Sin(u * MathF.PI);
            float hw = MathF.Max(2.6f, maxHalfWidth * (0.18f + 0.82f * MathF.Pow(taper, 0.72f)));
            float ripple = 1.0f + 0.045f * MathF.Sin(u * waveFreq * MathF.PI + time * 1.85f);

            float ex = MathF.Cos(ang) * rx * ripple;
            float ey = MathF.Sin(ang) * ry * ripple;
            Vector2 center = new(ex * cosT - ey * sinT, ex * sinT + ey * cosT);
            float rCenter = MathF.Max(center.Length(), 10f);
            Vector2 radial = center / rCenter;

            float rOut = rCenter + hw;
            float rIn = MathF.Min(rCenter - hw, rOut - 5.0f);
            rIn = MathF.Max(2.0f, rIn);
            _orbitBatchVerts[v] = radial * rOut;
            _orbitBatchCols[v] = fill;
            _orbitBatchVerts[v + 1] = radial * rIn;
            _orbitBatchCols[v + 1] = fill;
            v += 2;
        }

        int idx = _orbitBatchIndexCount;
        for (int i = 0; i < steps; i++)
        {
            int o0 = baseVert + i * 2;
            int i0 = o0 + 1;
            int o1 = o0 + 2;
            int i1 = o0 + 3;
            _orbitBatchIndices[idx++] = o0;
            _orbitBatchIndices[idx++] = o1;
            _orbitBatchIndices[idx++] = i1;
            _orbitBatchIndices[idx++] = o0;
            _orbitBatchIndices[idx++] = i1;
            _orbitBatchIndices[idx++] = i0;
        }

        _orbitBatchVertCount = v;
        _orbitBatchIndexCount = idx;
    }

    private void FlushInkRibbonOrbitBatch()
    {
        if (_orbitBatchIndexCount < 3 || _orbitBatchVertCount < 3)
            return;

        RenderingServer.CanvasItemAddTriangleArray(
            GetCanvasItem(),
            _orbitBatchIndices.AsSpan(0, _orbitBatchIndexCount),
            _orbitBatchVerts.AsSpan(0, _orbitBatchVertCount),
            _orbitBatchCols.AsSpan(0, _orbitBatchVertCount),
            ReadOnlySpan<Vector2>.Empty,
            ReadOnlySpan<int>.Empty,
            ReadOnlySpan<float>.Empty,
            default,
            -1);
        _orbitBatchVertCount = 0;
        _orbitBatchIndexCount = 0;
    }

    internal static void DrawQuadStripBatched(CanvasItem item, Vector2[] outerPts, Vector2[] innerPts, int segments, Color fill)
    {
        if (segments < 1 || fill.A <= 0.002f)
            return;

        int vertCount = (segments + 1) * 2;
        int indexCount = segments * 6;
        Vector2[] verts = EnsureScratch(ref _stripVertsBuf, vertCount);
        Color[] cols = EnsureScratch(ref _stripColsBuf, vertCount);
        int[] indices = EnsureScratch(ref _stripIndicesBuf, indexCount);

        for (int i = 0; i <= segments; i++)
        {
            int v = i * 2;
            verts[v] = outerPts[i];
            cols[v] = fill;
            verts[v + 1] = innerPts[i];
            cols[v + 1] = fill;
        }

        for (int i = 0; i < segments; i++)
        {
            int o0 = i * 2;
            int idx = i * 6;
            indices[idx] = o0;
            indices[idx + 1] = o0 + 2;
            indices[idx + 2] = o0 + 3;
            indices[idx + 3] = o0;
            indices[idx + 4] = o0 + 3;
            indices[idx + 5] = o0 + 1;
        }

        RenderingServer.CanvasItemAddTriangleArray(
            item.GetCanvasItem(),
            indices.AsSpan(0, indexCount),
            verts.AsSpan(0, vertCount),
            cols.AsSpan(0, vertCount),
            ReadOnlySpan<Vector2>.Empty,
            ReadOnlySpan<int>.Empty,
            ReadOnlySpan<float>.Empty,
            default,
            -1);
    }

    internal static void AddInkDropletBatched(
        NRealismTheatreStage.CanvasTriBatch triBatch,
        Rid canvasRid,
        Vector2 center,
        Vector2 dir,
        float length,
        float halfWidth,
        Color color)
    {
        if (length < 1.2f || halfWidth < 0.6f || color.A <= 0.004f)
            return;

        Vector2 d = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector2.Right;
        Vector2 p = new(-d.Y, d.X);
        triBatch.AddQuad(
            canvasRid,
            center + d * (length * 0.58f),
            center + d * (length * 0.14f) + p * halfWidth,
            center - d * (length * 0.78f),
            center + d * (length * 0.14f) - p * halfWidth,
            color);
    }

    internal static void AddEmberDiamondBatched(
        NRealismTheatreStage.CanvasTriBatch triBatch,
        Rid canvasRid,
        Vector2 center,
        float radius,
        float rotation,
        Color color)
    {
        if (radius < 1.0f || color.A <= 0.004f)
            return;

        Vector2 x = new(MathF.Cos(rotation), MathF.Sin(rotation));
        Vector2 y = new(-x.Y, x.X);
        float w = radius * 0.68f;
        triBatch.AddQuad(
            canvasRid,
            center + x * radius,
            center + y * w,
            center - x * radius,
            center - y * w,
            color);
    }

    internal static void AddConvexAnnularRingBatched(
        NRealismTheatreStage.CanvasTriBatch triBatch,
        Rid canvasRid,
        Vector2 center,
        float outerRadius,
        float innerRadius,
        float startAngle,
        float endAngle,
        int segments,
        Color color,
        float wobbleAmp = 0f,
        float wobbleFreq = 5f,
        float wobblePhase = 0f)
    {
        if (color.A <= 0.004f || segments < 3)
            return;

        float rOutBase = MathF.Max(outerRadius, 7.0f);
        float rInBase = Mathf.Clamp(innerRadius, 1.5f, rOutBase - 5.0f);
        int count = segments + 1;
        Vector2[] outerPts = EnsureScratch(ref _annularOuterBuf, count);
        Vector2[] innerPts = EnsureScratch(ref _annularInnerBuf, count);

        for (int i = 0; i <= segments; i++)
        {
            float u = i / (float)segments;
            float ang = Mathf.Lerp(startAngle, endAngle, u);
            float wob = wobbleAmp > 0.001f ? MathF.Sin(ang * wobbleFreq + wobblePhase) * wobbleAmp : 0f;
            float rOut = MathF.Max(7.0f, rOutBase + wob);
            float rIn = Mathf.Clamp(rInBase + wob * 0.65f, 1.5f, rOut - 5.0f);
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            outerPts[i] = center + dir * rOut;
            innerPts[i] = center + dir * rIn;
        }

        triBatch.AddQuadStrip(canvasRid, outerPts, innerPts, segments, color);
    }

    internal static void DrawInkDroplet(CanvasItem item, Vector2 center, Vector2 dir, float length, float halfWidth, Color color)
    {
        if (length < 1.2f || halfWidth < 0.6f || color.A <= 0.004f)
            return;

        Vector2 d = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector2.Right;
        Vector2 p = new(-d.Y, d.X);
        // Strictly convex teardrop kite quad: rounded leading head -> wide shoulder -> tapered ink tail
        InkDropletQuadBuf[0] = center + d * (length * 0.58f);
        InkDropletQuadBuf[1] = center + d * (length * 0.14f) + p * halfWidth;
        InkDropletQuadBuf[2] = center - d * (length * 0.78f);
        InkDropletQuadBuf[3] = center + d * (length * 0.14f) - p * halfWidth;
        item.DrawColoredPolygon(InkDropletQuadBuf, color);
    }

    internal static void DrawEmberDiamond(CanvasItem item, Vector2 center, float radius, float rotation, Color color)
    {
        if (radius < 1.0f || color.A <= 0.004f)
            return;

        Vector2 x = new(MathF.Cos(rotation), MathF.Sin(rotation));
        Vector2 y = new(-x.Y, x.X);
        float w = radius * 0.68f;
        EmberDiamondQuadBuf[0] = center + x * radius;
        EmberDiamondQuadBuf[1] = center + y * w;
        EmberDiamondQuadBuf[2] = center - x * radius;
        EmberDiamondQuadBuf[3] = center - y * w;
        item.DrawColoredPolygon(EmberDiamondQuadBuf, color);
    }

    internal static void DrawConvexAnnularRing(
        CanvasItem item,
        Vector2 center,
        float outerRadius,
        float innerRadius,
        float startAngle,
        float endAngle,
        int segments,
        Color color,
        float wobbleAmp = 0f,
        float wobbleFreq = 5f,
        float wobblePhase = 0f)
    {
        if (color.A <= 0.004f || segments < 3)
            return;

        float rOutBase = MathF.Max(outerRadius, 7.0f);
        float rInBase = Mathf.Clamp(innerRadius, 1.5f, rOutBase - 5.0f);
        int count = segments + 1;
        Vector2[] outerPts = EnsureScratch(ref _annularOuterBuf, count);
        Vector2[] innerPts = EnsureScratch(ref _annularInnerBuf, count);

        for (int i = 0; i <= segments; i++)
        {
            float u = i / (float)segments;
            float ang = Mathf.Lerp(startAngle, endAngle, u);
            float wob = wobbleAmp > 0.001f ? MathF.Sin(ang * wobbleFreq + wobblePhase) * wobbleAmp : 0f;
            float rOut = MathF.Max(7.0f, rOutBase + wob);
            float rIn = Mathf.Clamp(rInBase + wob * 0.65f, 1.5f, rOut - 5.0f);
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            outerPts[i] = center + dir * rOut;
            innerPts[i] = center + dir * rIn;
        }

        DrawQuadStripBatched(item, outerPts, innerPts, segments, color);
    }

    internal static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));

    internal static Texture2D? LoadTex(string path) =>
        ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;

    /// <summary>
    /// Fires a 2-beat Song-Yuan martial calligraphy slash VFX in <c>CombatVfxContainer</c>:
    ///   - Beat 0: sweeping downward feibai black-ink &amp; cinnabar crescent + convex ink-ribbon trail +
    ///     flying ink splatter droplets + weak shake.
    ///   - Beat 1: ferocious counter-arc twin calligraphic cross-slash (1.22x) + bursting vermilion seal
    ///     stamp flash + soaring crane silhouette + medium shake.
    /// </summary>
    public static void PlayInkSweepVfx(NCreature? bossNode, NCreature? targetNode = null, int beat = 0)
    {
        int normalizedBeat = beat & 1;
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode))
        {
            bossNode.GetNodeOrNull<NInkWashBeastTheatreProps>(NodeName)
                ?.TriggerPulse(normalizedBeat == 0 ? 0.85f : 1.15f, isHurt: false);
        }

        Control? container = NCombatRoom.Instance?.CombatVfxContainer;
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.IsInsideTree())
            return;

        Vector2 spawnGlobal = NStarryBeastVfx.ResolveTargetCenter(bossNode, targetNode);
        Vector2 localPos = container.GetGlobalTransform().AffineInverse() * spawnGlobal;
        var vfx = NInkWashBrushSweepVfx.Create(localPos, normalizedBeat);
        container.AddChild(vfx);

        NGame.Instance?.ScreenShake(
            normalizedBeat == 0 ? ShakeStrength.Weak : ShakeStrength.Medium,
            ShakeDuration.Short);
    }

    /// <summary>
    /// Emits an expanding serene Xuan rice-paper cloud-mist ring + drifting ink-clouds, cranes &amp;
    /// cinnabar seals during <c>CLOUD_BLANK_MOVE</c> and InkWash form entry!
    /// </summary>
    public static void PlayBlankMistVfx(NCreature? bossNode, int count = 12)
    {
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode))
        {
            bossNode.GetNodeOrNull<NInkWashBeastTheatreProps>(NodeName)
                ?.TriggerPulse(0.92f, isHurt: false);
        }

        Control? container = NCombatRoom.Instance?.CombatVfxContainer;
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.IsInsideTree())
            return;

        Vector2 originGlobal = NStarryBeastVfx.ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(0f, -240f));
        Vector2 localPos = container.GetGlobalTransform().AffineInverse() * originGlobal;
        var vfx = NInkWashBlankMistVfx.Create(localPos, Math.Clamp(count, 6, 18));
        container.AddChild(vfx);
    }

    /// <summary>
    /// Fires the Boss-to-Player ultimate 泼墨飞瀑 (Splash-Ink Waterfall Dragon Wave):
    /// sweeping multi-ribbon charred-sumi &amp; feibai calligraphic torrent surging from the Boss's maw
    /// across the screen through the player, erupting into an Enso Zen impact ring, cinnabar seal
    /// stamp flash, flying cranes &amp; ink droplets + strong screen shake!
    /// </summary>
    public static void PlaySumiTorrentVfx(NCreature? bossNode, NCreature? targetNode = null)
    {
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode))
        {
            bossNode.GetNodeOrNull<NInkWashBeastTheatreProps>(NodeName)
                ?.TriggerPulse(1.40f, isHurt: false);
        }

        Control? container = NCombatRoom.Instance?.CombatVfxContainer;
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.IsInsideTree())
            return;

        Vector2 fromGlobal = NStarryBeastVfx.ResolveBossBoneOrOffset(bossNode, "jaw_bone", new Vector2(-140f, -265f));
        Vector2 toGlobal = NStarryBeastVfx.ResolveTargetCenter(bossNode, targetNode);

        Transform2D inv = container.GetGlobalTransform().AffineInverse();
        var torrent = NInkWashSumiTorrentVfx.Create(inv * fromGlobal, inv * toGlobal);
        container.AddChild(torrent);

        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
    }

    /// <summary>
    /// Spawns a snappy 0.58s wet sumi-ink splatter burst + flying cinnabar embers &amp; ink-cloud wisps
    /// when the InkWash Boss takes damage, and triggers a cinnabar hurt pulse on its Enso halo!
    /// </summary>
    public static void PlayHurtInkSplashVfx(NCreature? bossNode)
    {
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode))
        {
            bossNode.GetNodeOrNull<NInkWashBeastTheatreProps>(NodeName)
                ?.TriggerPulse(0.92f, isHurt: true);
        }

        Control? container = NCombatRoom.Instance?.CombatVfxContainer;
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.IsInsideTree())
            return;

        Vector2 originGlobal = NStarryBeastVfx.ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(0f, -255f));
        Vector2 localPos = container.GetGlobalTransform().AffineInverse() * originGlobal;
        var splash = NInkWashHurtSplashVfx.Create(localPos);
        container.AddChild(splash);
    }
}

/// <summary>
/// 2-beat Song-Yuan martial calligraphy slash VFX at smooth 60 FPS:
///   - Beat 0: sweeping downward feibai black-ink &amp; cinnabar crescent + convex ink-ribbon trail + ink droplets.
///   - Beat 1: counter-arc twin calligraphic cross-slash (1.22x) + bursting vermilion chop flash + soaring crane!
/// </summary>
public partial class NInkWashBrushSweepVfx : Node2D
{
    private const float DurationSec = 0.72f;

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 4096);
    private int _beat;
    private Sprite2D? _slashA;
    private Sprite2D? _slashB;
    private Sprite2D? _sealStamp;
    private Sprite2D? _soaringCrane;
    private Sprite2D?[] _cloudWisps = [];
    private Vector2[] _wispVels = [];
    private float _elapsed;
    private float _currentP;
    private float _lowPerfAccum;
    private bool _lastLowPerf;
    private float? _deterministicProgress;

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
        {
            Evaluate(_deterministicProgress.Value);
            SetProcess(false);
        }
        else
        {
            SetProcess(true);
        }
    }

    public static NInkWashBrushSweepVfx Create(Vector2 localPos, int beat = 0)
    {
        int normalizedBeat = beat & 1;
        bool isHeavyBeat = normalizedBeat != 0;
        int wispCount = isHeavyBeat ? 8 : 5;

        var vfx = new NInkWashBrushSweepVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 5,
            ProcessMode = ProcessModeEnum.Inherit,
            _beat = normalizedBeat,
            _cloudWisps = new Sprite2D?[wispCount],
            _wispVels = new Vector2[wispCount],
        };

        Texture2D? slashTex = NInkWashBeastTheatreProps.LoadTex(NInkWashTheatreStage.BrushSlashTexPath);
        if (slashTex != null)
        {
            float baseScale = isHeavyBeat ? 1.16f : 0.96f;
            vfx._slashA = new Sprite2D
            {
                Texture = slashTex,
                Scale = new Vector2(baseScale, baseScale),
            };
            vfx.AddChild(vfx._slashA);

            if (isHeavyBeat)
            {
                vfx._slashB = new Sprite2D
                {
                    Texture = slashTex,
                    FlipH = true,
                    Scale = new Vector2(baseScale * 1.06f, baseScale * 1.06f),
                    Visible = false,
                };
                vfx.AddChild(vfx._slashB);
            }
        }

        if (isHeavyBeat)
        {
            Texture2D? sealTex = NInkWashBeastTheatreProps.LoadTex(NInkWashTheatreStage.VermilionSealTexPath);
            if (sealTex != null)
            {
                vfx._sealStamp = new Sprite2D
                {
                    Texture = sealTex,
                    Scale = new Vector2(0.55f, 0.55f),
                    Visible = false,
                };
                vfx.AddChild(vfx._sealStamp);
            }

            Texture2D? craneTex = NInkWashBeastTheatreProps.LoadTex(NInkWashTheatreStage.CraneTexPath);
            if (craneTex != null)
            {
                vfx._soaringCrane = new Sprite2D
                {
                    Texture = craneTex,
                    Scale = new Vector2(0.52f, 0.52f),
                    Visible = false,
                };
                vfx.AddChild(vfx._soaringCrane);
            }
        }

        Texture2D? cloudTex = NInkWashBeastTheatreProps.LoadTex(NInkWashTheatreStage.InkLotusTexPath);
        for (int i = 0; i < wispCount; i++)
        {
            float ang = -MathF.PI * 0.85f + i * (MathF.Tau / wispCount) + (isHeavyBeat ? 0.25f : -0.15f);
            float spd = (isHeavyBeat ? 190f : 155f) + (i % 3) * 48f;
            vfx._wispVels[i] = new Vector2(MathF.Cos(ang) * spd, MathF.Sin(ang) * spd - 24f);
            if (cloudTex == null)
                continue;

            var sp = new Sprite2D
            {
                Texture = cloudTex,
                Scale = new Vector2(0.32f, 0.32f),
                Visible = false,
            };
            vfx.AddChild(sp);
            vfx._cloudWisps[i] = sp;
        }

        vfx.Evaluate(0f);
        return vfx;
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        float dt = (float)delta;
        _elapsed += dt;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            this.QueueFreeSafely();
            return;
        }

        if (NStarryBeastVfx.ShouldStepLowPerfRedraw(dt, ref _lowPerfAccum, ref _lastLowPerf))
            Evaluate(progress);
    }

    private void Evaluate(float progress)
    {
        float p = Mathf.Clamp(progress, 0f, 1f);
        _currentP = p;
        bool isHeavyBeat = _beat != 0;

        if (!isHeavyBeat)
        {
            // Beat 0: Sweeping downward-left feibai ink crescent
            if (_slashA != null && GodotObject.IsInstanceValid(_slashA))
            {
                float tA = Mathf.Clamp(p / 0.58f, 0f, 1f);
                float easeA = 1.0f - MathF.Pow(1.0f - tA, 2.4f);
                float aA = Mathf.SmoothStep(0f, 0.14f, tA) * (1.0f - Mathf.SmoothStep(0.54f, 1.0f, tA));
                bool wantVisA = aA > 0.01f;
                if (_slashA.Visible != wantVisA)
                    _slashA.Visible = wantVisA;
                _slashA.Position = new Vector2(Mathf.Lerp(92f, -78f, easeA), Mathf.Lerp(-86f, 68f, easeA));
                _slashA.Rotation = Mathf.Lerp(-0.92f, 0.68f, easeA);
                float sc = Mathf.Lerp(0.68f, 1.24f, easeA);
                _slashA.Scale = new Vector2(sc, sc);
                _slashA.Modulate = new Color(1f, 0.99f, 0.96f, aA);
            }
        }
        else
        {
            // Beat 1: Ferocious counter-arc twin calligraphic cross-slash (1.22x) + vermilion chop + soaring crane!
            if (_slashA != null && GodotObject.IsInstanceValid(_slashA))
            {
                float tA = Mathf.Clamp(p / 0.56f, 0f, 1f);
                float easeA = 1.0f - MathF.Pow(1.0f - tA, 2.5f);
                float aA = Mathf.SmoothStep(0f, 0.12f, tA) * (1.0f - Mathf.SmoothStep(0.55f, 1.0f, tA));
                bool wantVisA = aA > 0.01f;
                if (_slashA.Visible != wantVisA)
                    _slashA.Visible = wantVisA;
                _slashA.Position = new Vector2(Mathf.Lerp(108f, -94f, easeA), Mathf.Lerp(82f, -86f, easeA));
                _slashA.Rotation = Mathf.Lerp(1.18f, -0.58f, easeA);
                float sc = Mathf.Lerp(0.76f, 1.42f, easeA);
                _slashA.Scale = new Vector2(sc, sc);
                _slashA.Modulate = new Color(1f, 0.99f, 0.96f, aA);
            }

            if (_slashB != null && GodotObject.IsInstanceValid(_slashB))
            {
                float tB = Mathf.Clamp((p - 0.10f) / 0.56f, 0f, 1f);
                float easeB = 1.0f - MathF.Pow(1.0f - tB, 2.5f);
                float aB = p >= 0.10f ? Mathf.SmoothStep(0f, 0.12f, tB) * (1.0f - Mathf.SmoothStep(0.56f, 1.0f, tB)) : 0f;
                bool wantVisB = aB > 0.01f;
                if (_slashB.Visible != wantVisB)
                    _slashB.Visible = wantVisB;
                _slashB.Position = new Vector2(Mathf.Lerp(-96f, 96f, easeB), Mathf.Lerp(78f, -82f, easeB));
                _slashB.Rotation = Mathf.Lerp(-1.12f, 0.62f, easeB);
                float sc = Mathf.Lerp(0.74f, 1.46f, easeB);
                _slashB.Scale = new Vector2(sc, sc);
                _slashB.Modulate = new Color(1f, 0.97f, 0.92f, aB);
            }

            if (_sealStamp != null && GodotObject.IsInstanceValid(_sealStamp))
            {
                float tS = Mathf.Clamp((p - 0.12f) / 0.72f, 0f, 1f);
                float aS = p >= 0.12f ? Mathf.SmoothStep(0f, 0.10f, tS) * (1.0f - Mathf.SmoothStep(0.52f, 1.0f, tS)) : 0f;
                bool wantVisS = aS > 0.01f;
                if (_sealStamp.Visible != wantVisS)
                    _sealStamp.Visible = wantVisS;
                float snapScale = tS < 0.20f
                    ? Mathf.Lerp(0.76f, 0.42f, tS / 0.20f)
                    : Mathf.Lerp(0.42f, 0.52f, (tS - 0.20f) / 0.80f);
                _sealStamp.Position = new Vector2(36f, -34f);
                _sealStamp.Rotation = -0.08f;
                _sealStamp.Scale = new Vector2(snapScale, snapScale);
                _sealStamp.Modulate = new Color(1f, 0.94f, 0.90f, aS * 0.78f);
            }

            if (_soaringCrane != null && GodotObject.IsInstanceValid(_soaringCrane))
            {
                float tC = Mathf.Clamp((p - 0.14f) / 0.86f, 0f, 1f);
                float easeC = 1.0f - MathF.Pow(1.0f - tC, 2.0f);
                float aC = p >= 0.14f ? Mathf.SmoothStep(0f, 0.15f, tC) * (1.0f - Mathf.SmoothStep(0.58f, 1.0f, tC)) : 0f;
                bool wantVisC = aC > 0.01f;
                if (_soaringCrane.Visible != wantVisC)
                    _soaringCrane.Visible = wantVisC;
                _soaringCrane.Position = new Vector2(Mathf.Lerp(-44f, 178f, easeC), Mathf.Lerp(26f, -156f, easeC));
                _soaringCrane.Rotation = Mathf.Lerp(0.18f, -0.14f, easeC);
                float flap = 0.86f + 0.14f * MathF.Sin(tC * 12f);
                float sc = Mathf.Lerp(0.36f, 0.62f, easeC);
                _soaringCrane.Scale = new Vector2(sc, sc * flap);
                _soaringCrane.Modulate = new Color(1f, 0.99f, 0.96f, aC * 0.94f);
            }
        }

        float wispT = Mathf.Clamp((p - 0.12f) / 0.88f, 0f, 1f);
        float wispEase = 1.0f - MathF.Pow(1.0f - wispT, 2.2f);
        float wispAlpha = wispT > 0.01f ? (1.0f - Mathf.SmoothStep(0.48f, 1.0f, wispT)) : 0f;
        bool wantWispVis = wispAlpha > 0.01f;
        for (int i = 0; i < _cloudWisps.Length; i++)
        {
            Sprite2D? sp = _cloudWisps[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            if (sp.Visible != wantWispVis)
                sp.Visible = wantWispVis;
            if (!wantWispVis)
                continue;

            Vector2 v = _wispVels[i];
            sp.Position = new Vector2(v.X * wispEase, v.Y * wispEase + 42f * wispT * wispT);
            sp.Rotation = (i % 2 == 0 ? 1f : -1f) * wispT * 1.4f;
            float sc = Mathf.Lerp(0.24f, 0.44f, wispEase);
            sp.Scale = new Vector2(sc, sc);
            sp.Modulate = new Color(1f, 0.99f, 0.96f, wispAlpha * 0.78f);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _currentP;
        float fadeOut = 1.0f - Mathf.SmoothStep(0.52f, 1.0f, p);
        if (fadeOut <= 0.005f)
            return;

        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        bool isHeavyBeat = _beat != 0;
        float headT = Mathf.Clamp(p / 0.34f, 0f, 1f);
        float headEase = 1.0f - MathF.Pow(1.0f - headT, 2.8f);
        float tailT = Mathf.Clamp((p - 0.16f) / 0.72f, 0f, 1f);
        float tailEase = tailT * tailT;

        if (!isHeavyBeat)
        {
            AddCalligraphySlashArcBatched(canvasRid, new Vector2(36f, 16f), 174f, -1.68f, 0.92f, tailEase, headEase, 1.0f, fadeOut);
        }
        else
        {
            // Twin intersecting martial calligraphy arcs
            AddCalligraphySlashArcBatched(canvasRid, new Vector2(32f, -18f), 204f, 1.56f, -0.96f, tailEase, headEase, 1.22f, fadeOut);
            float headB = Mathf.Clamp((p - 0.08f) / 0.34f, 0f, 1f);
            float tailB = Mathf.Clamp((p - 0.24f) / 0.68f, 0f, 1f);
            if (headB > 0.02f)
            {
                AddCalligraphySlashArcBatched(canvasRid, new Vector2(-34f, -12f), 196f, -2.55f, -0.15f, tailB * tailB, 1.0f - MathF.Pow(1.0f - headB, 2.8f), 1.18f, fadeOut);
            }

            // Delicate translucent vermilion wet-ink shock halo echoing the seal stamp!
            float ringEase = 1.0f - MathF.Pow(1.0f - p, 2.3f);
            float rOut = Mathf.Lerp(28f, 176f, ringEase);
            float rIn = MathF.Min(rOut - 5.0f, rOut * 0.86f);
            NInkWashBeastTheatreProps.AddConvexAnnularRingBatched(
                _triBatch, canvasRid, Vector2.Zero, rOut, rIn, 0f, MathF.Tau, 28,
                NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.CinnabarRed, 0.24f * fadeOut),
                wobbleAmp: 5.5f, wobbleFreq: 5f, wobblePhase: p * 4f);
        }

        // Flying calligraphic ink-splatter droplets & vermilion seal embers!
        int dropCount = isHeavyBeat ? 16 : 10;
        float burstEase = 1.0f - MathF.Pow(1.0f - p, 2.2f);
        for (int i = 0; i < dropCount; i++)
        {
            float fi = i;
            float ang = (isHeavyBeat ? 0.35f : -0.45f) + (fi / dropCount - 0.5f) * 3.8f + MathF.Sin(fi * 2.3f) * 0.25f;
            float speed = (isHeavyBeat ? 140f : 115f) + (i % 4) * 48f;
            Vector2 dPos = new(MathF.Cos(ang) * speed * burstEase, MathF.Sin(ang) * speed * burstEase + p * p * 54f);
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));

            if (i % 4 == 0)
            {
                NInkWashBeastTheatreProps.AddEmberDiamondBatched(
                    _triBatch, canvasRid, dPos, (7.5f + (i % 3) * 2.5f) * fadeOut, p * 4.5f + fi,
                    NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.CinnabarGlow, 0.92f * fadeOut));
            }
            else
            {
                Color c = (i % 3 == 1) ? NInkWashBeastTheatreProps.XuanIvory : NInkWashBeastTheatreProps.CharredSumi;
                NInkWashBeastTheatreProps.AddInkDropletBatched(
                    _triBatch, canvasRid, dPos, dir, (16f + (i % 3) * 7f) * fadeOut, (4.2f + (i % 2) * 2.0f) * fadeOut,
                    NInkWashBeastTheatreProps.WithAlpha(c, 0.90f * fadeOut));
            }
        }

        _triBatch.Flush(canvasRid);
    }

    private void AddCalligraphySlashArcBatched(
        Rid canvasRid,
        Vector2 center,
        float radius,
        float startAng,
        float endAng,
        float tailEase,
        float headEase,
        float scaleMul,
        float fadeOut)
    {
        float curStart = Mathf.Lerp(startAng, endAng, tailEase);
        float curEnd = Mathf.Lerp(startAng, endAng, headEase);
        if (MathF.Abs(curEnd - curStart) < 0.04f)
            return;

        // Soft translucent wet-ink wash wake + delicate split-bristle feibai calligraphic brush strokes!
        AddTaperedInkRibbonBatched(canvasRid, center, radius, curStart, curEnd, 28f * scaleMul * fadeOut, NInkWashBeastTheatreProps.WetInkWash, 0.24f * fadeOut);
        AddTaperedInkRibbonBatched(canvasRid, center, radius + 3f, curStart, curEnd, 14f * scaleMul * fadeOut, NInkWashBeastTheatreProps.XuanIvory, 0.22f * fadeOut);
        AddFeibaiArcBristleBatched(canvasRid, center, radius - 3f, curStart, curEnd, 4.2f * scaleMul * fadeOut + 0.8f, NInkWashBeastTheatreProps.CharredSumi, 0.72f * fadeOut, 0.0f);
        AddFeibaiArcBristleBatched(canvasRid, center, radius + 6f, curStart, curEnd, 2.2f * scaleMul * fadeOut + 0.6f, NInkWashBeastTheatreProps.XuanIvory, 0.74f * fadeOut, 1.3f);
        AddFeibaiArcBristleBatched(canvasRid, center, radius - 9f, curStart, curEnd, 2.2f * scaleMul * fadeOut + 0.6f, NInkWashBeastTheatreProps.CinnabarRed, 0.64f * fadeOut, 2.4f);
    }

    private readonly Vector2[] _bristleBuf = new Vector2[21];
    private readonly Vector2[] _ribbonOuterBuf = new Vector2[19];
    private readonly Vector2[] _ribbonInnerBuf = new Vector2[19];

    private void AddFeibaiArcBristleBatched(Rid canvasRid, Vector2 center, float radius, float a0, float a1, float width, Color color, float alpha, float phaseOff)
    {
        if (width < 0.6f || alpha <= 0.005f)
            return;
        const int steps = 20;
        Vector2[] pts = _bristleBuf;
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            float ang = Mathf.Lerp(a0, a1, u);
            float wob = MathF.Sin(u * 13f + phaseOff + _beat * 1.7f) * 3.2f;
            float r = MathF.Max(8f, radius + wob);
            pts[i] = center + new Vector2(MathF.Cos(ang) * r, MathF.Sin(ang) * r);
        }
        _triBatch.AddFeatheredPolyline(canvasRid, pts, steps + 1, width, NInkWashBeastTheatreProps.WithAlpha(color, alpha));
    }

    private void AddTaperedInkRibbonBatched(Rid canvasRid, Vector2 center, float radius, float a0, float a1, float maxWidth, Color color, float alpha)
    {
        if (maxWidth < 2.0f || alpha <= 0.005f)
            return;

        const int steps = 18;
        Vector2[] outerPts = _ribbonOuterBuf;
        Vector2[] innerPts = _ribbonInnerBuf;
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            float ang = Mathf.Lerp(a0, a1, u);
            float taper = MathF.Sin(u * MathF.PI);
            float halfW = MathF.Max(2.6f, maxWidth * 0.5f * (0.16f + 0.84f * MathF.Pow(taper, 0.70f)));
            float bristleWobble = MathF.Sin(u * 14f + _beat * 2.1f) * 3.8f;
            float rMid = MathF.Max(halfW + 6f, radius + bristleWobble);
            float rOut = rMid + halfW;
            float rIn = MathF.Min(rMid - halfW, rOut - 5.0f);
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            outerPts[i] = center + dir * rOut;
            innerPts[i] = center + dir * MathF.Max(1.5f, rIn);
        }

        Color fill = NInkWashBeastTheatreProps.WithAlpha(color, alpha);
        _triBatch.AddQuadStrip(canvasRid, outerPts, innerPts, steps, fill);
    }
}

/// <summary>
/// Expanding serene Xuan rice-paper cloud-mist ring + drifting ink-clouds, cranes &amp; cinnabar seals
/// emitted during <c>CLOUD_BLANK_MOVE</c> and InkWash form entry!
/// </summary>
public partial class NInkWashBlankMistVfx : Node2D
{
    private const float DurationSec = 0.96f;

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 3072);
    private Sprite2D?[] _motifs = [];
    private Vector2[] _vels = [];
    private bool[] _isCrane = [];
    private float _elapsed;
    private float _currentP;
    private float _lowPerfAccum;
    private bool _lastLowPerf;
    private float? _deterministicProgress;

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
        {
            Evaluate(_deterministicProgress.Value);
            SetProcess(false);
        }
        else
        {
            SetProcess(true);
        }
    }

    public static NInkWashBlankMistVfx Create(Vector2 localPos, int count)
    {
        var vfx = new NInkWashBlankMistVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 4,
            ProcessMode = ProcessModeEnum.Inherit,
            _motifs = new Sprite2D?[count],
            _vels = new Vector2[count],
            _isCrane = new bool[count],
        };

        string[] paths =
        [
            NInkWashTheatreStage.InkLotusTexPath,
            NInkWashTheatreStage.CraneTexPath,
            NInkWashTheatreStage.InkLotusTexPath,
            NInkWashTheatreStage.VermilionSealTexPath,
        ];
        for (int i = 0; i < count; i++)
        {
            string path = paths[i % paths.Length];
            Texture2D? tex = NInkWashBeastTheatreProps.LoadTex(path);
            float ang = i * (MathF.Tau / count) + (i % 3) * 0.14f;
            float speed = 195f + (i % 4) * 52f;
            vfx._vels[i] = new Vector2(MathF.Cos(ang) * speed, MathF.Sin(ang) * speed * 0.72f - 46f);
            vfx._isCrane[i] = path == NInkWashTheatreStage.CraneTexPath;
            if (tex == null)
                continue;

            float baseSc = path == NInkWashTheatreStage.VermilionSealTexPath ? 0.34f : 0.44f;
            var sp = new Sprite2D
            {
                Texture = tex,
                Scale = new Vector2(baseSc, baseSc),
                FlipH = vfx._isCrane[i] && MathF.Cos(ang) < 0f,
            };
            vfx.AddChild(sp);
            vfx._motifs[i] = sp;
        }

        vfx.Evaluate(0f);
        return vfx;
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        float dt = (float)delta;
        _elapsed += dt;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            this.QueueFreeSafely();
            return;
        }

        if (NStarryBeastVfx.ShouldStepLowPerfRedraw(dt, ref _lowPerfAccum, ref _lastLowPerf))
            Evaluate(progress);
    }

    private void Evaluate(float progress)
    {
        float p = Mathf.Clamp(progress, 0f, 1f);
        _currentP = p;
        float ease = 1.0f - MathF.Pow(1.0f - p, 2.3f);
        float alpha = Mathf.SmoothStep(0f, 0.14f, p) * (1.0f - Mathf.SmoothStep(0.55f, 1.0f, p));

        for (int i = 0; i < _motifs.Length; i++)
        {
            Sprite2D? sp = _motifs[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            Vector2 v = _vels[i];
            sp.Position = new Vector2(v.X * ease, v.Y * ease + MathF.Sin(p * 4.5f + i) * 14f);
            sp.Rotation = _isCrane[i]
                ? MathF.Sin(p * 4.2f + i) * 0.14f
                : MathF.Sin(p * 3.0f + i * 1.4f) * 0.22f;
            float baseSc = (i % 4 == 3) ? 0.34f : 0.44f;
            float sc = baseSc * Mathf.Lerp(0.65f, 1.15f, ease);
            float flap = _isCrane[i] ? (0.86f + 0.14f * MathF.Sin(p * 11f + i)) : 1.0f;
            sp.Scale = new Vector2(sc, sc * flap);
            sp.Modulate = new Color(1f, 0.99f, 0.96f, alpha * 0.92f);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _currentP;
        float a = Mathf.SmoothStep(0f, 0.12f, p) * (1.0f - Mathf.SmoothStep(0.56f, 1.0f, p));
        if (a <= 0.005f)
            return;

        float ease = 1.0f - MathF.Pow(1.0f - p, 2.4f);
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        // 1. Expanding serene Xuan rice-paper blank-mist cloud ring (留白雾环, strictly convex quads!)
        float mistOut = Mathf.Lerp(42f, 296f, ease);
        float mistIn = MathF.Min(mistOut - 5.0f, mistOut * Mathf.Lerp(0.48f, 0.72f, ease));
        NInkWashBeastTheatreProps.AddConvexAnnularRingBatched(
            _triBatch, canvasRid, Vector2.Zero, mistOut, mistIn, 0f, MathF.Tau, 32,
            NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.XuanIvory, 0.46f * a),
            wobbleAmp: 12f * (1.0f - 0.3f * p), wobbleFreq: 5f, wobblePhase: p * 2.8f);

        // 2. Delicate charcoal sumi-ink inner horizon ring & cinnabar Zen accent arc
        float inkOut = mistOut * 0.96f;
        float inkIn = MathF.Min(inkOut - 5.0f, inkOut - 10f * a - 5f);
        NInkWashBeastTheatreProps.AddConvexAnnularRingBatched(
            _triBatch, canvasRid, Vector2.Zero, inkOut, inkIn, p * 1.4f, p * 1.4f + MathF.Tau * 0.82f, 28,
            NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.CharredSumi, 0.62f * a),
            wobbleAmp: 7f, wobbleFreq: 5f, wobblePhase: p * 2.8f);

        float redOut = mistOut * 0.74f;
        float redIn = MathF.Min(redOut - 5.0f, redOut - 6.5f * a - 5f);
        NInkWashBeastTheatreProps.AddConvexAnnularRingBatched(
            _triBatch, canvasRid, Vector2.Zero, redOut, redIn, -p * 1.8f + 0.6f, -p * 1.8f + 0.6f + MathF.Tau * 0.62f, 22,
            NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.CinnabarRed, 0.56f * a),
            wobbleAmp: 4.5f, wobbleFreq: 3f, wobblePhase: -p * 2.2f);

        _triBatch.Flush(canvasRid);
    }
}

/// <summary>
/// Boss-to-Player ultimate 泼墨飞瀑 (Splash-Ink Waterfall Dragon Wave) at smooth 60 FPS:
///   - Sweeping multi-ribbon charred-sumi, Xuan-ivory feibai white-foam &amp; cinnabar dragon torrent
///     surging from the Boss's jaws (<c>_from</c>) across the arena through the target (<c>_to</c>).
///   - Erupts on arrival (<c>p &gt;= 0.22f</c>) into a huge spinning Enso Zen impact ring, cinnabar
///     seal stamp flash, calligraphic shockwave, flying cranes, ink-clouds &amp; ink droplets!
/// </summary>
public partial class NInkWashSumiTorrentVfx : Node2D
{
    private const float DurationSec = 0.94f;
    private const float ArrivalProgress = 0.22f;

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 4096);
    private Vector2 _from;
    private Vector2 _to;
    private Sprite2D? _ensoImpact;
    private Sprite2D? _sealImpact;
    private readonly Sprite2D?[] _burstSprites = new Sprite2D?[12];
    private readonly Vector2[] _burstVels = new Vector2[12];
    private readonly bool[] _burstIsCrane = new bool[12];
    private readonly Sprite2D?[] _streamClouds = new Sprite2D?[6];
    private float _elapsed;
    private float _currentP;
    private float _lowPerfAccum;
    private bool _lastLowPerf;
    private float? _deterministicProgress;

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
        {
            Evaluate(_deterministicProgress.Value);
            SetProcess(false);
        }
        else
        {
            SetProcess(true);
        }
    }

    public static NInkWashSumiTorrentVfx Create(Vector2 fromLocal, Vector2 toLocal)
    {
        Vector2 delta = toLocal - fromLocal;
        if (delta.LengthSquared() < 16f)
        {
            toLocal = fromLocal + new Vector2(-500f, 75f);
            delta = toLocal - fromLocal;
        }
        Vector2 dir = delta.Normalized();

        var vfx = new NInkWashSumiTorrentVfx
        {
            Position = Vector2.Zero,
            ZAsRelative = true,
            ZIndex = 6,
            ProcessMode = ProcessModeEnum.Inherit,
            _from = fromLocal,
            _to = toLocal,
        };

        Texture2D? ensoTex = NInkWashBeastTheatreProps.LoadTex(NInkWashTheatreStage.EnsoHaloTexPath);
        if (ensoTex != null)
        {
            vfx._ensoImpact = new Sprite2D
            {
                Texture = ensoTex,
                Position = toLocal,
                Scale = new Vector2(0.45f, 0.45f),
                Visible = false,
            };
            vfx.AddChild(vfx._ensoImpact);
        }

        Texture2D? sealTex = NInkWashBeastTheatreProps.LoadTex(NInkWashTheatreStage.VermilionSealTexPath);
        if (sealTex != null)
        {
            vfx._sealImpact = new Sprite2D
            {
                Texture = sealTex,
                Position = toLocal,
                Scale = new Vector2(0.72f, 0.72f),
                Visible = false,
            };
            vfx.AddChild(vfx._sealImpact);
        }

        string[] paths =
        [
            NInkWashTheatreStage.CraneTexPath,
            NInkWashTheatreStage.InkLotusTexPath,
            NInkWashTheatreStage.BrushSlashTexPath,
            NInkWashTheatreStage.InkLotusTexPath,
        ];
        for (int i = 0; i < vfx._burstSprites.Length; i++)
        {
            string path = paths[i % paths.Length];
            vfx._burstIsCrane[i] = path == NInkWashTheatreStage.CraneTexPath;
            float ang = i * (MathF.Tau / vfx._burstSprites.Length) + (i % 3) * 0.14f;
            float spd = 215f + (i % 4) * 58f;
            vfx._burstVels[i] = new Vector2(MathF.Cos(ang) * spd, MathF.Sin(ang) * spd - 40f) + dir * 64f;

            Texture2D? tex = NInkWashBeastTheatreProps.LoadTex(path);
            if (tex == null)
                continue;

            var sp = new Sprite2D
            {
                Texture = tex,
                Position = toLocal,
                Scale = new Vector2(0.44f, 0.44f),
                FlipH = vfx._burstIsCrane[i] && vfx._burstVels[i].X < 0f,
                Visible = false,
            };
            vfx.AddChild(sp);
            vfx._burstSprites[i] = sp;
        }

        // 6 hand-painted Song-Yuan ink-clouds & gliding cranes riding directly along the waterfall torrent wave!
        for (int i = 0; i < vfx._streamClouds.Length; i++)
        {
            string sPath = (i % 3 == 1) ? NInkWashTheatreStage.CraneTexPath : NInkWashTheatreStage.InkLotusTexPath;
            Texture2D? sTex = NInkWashBeastTheatreProps.LoadTex(sPath);
            if (sTex == null)
                continue;
            var sp = new Sprite2D
            {
                Texture = sTex,
                Position = fromLocal,
                Scale = new Vector2(0.40f, 0.40f),
                FlipH = (i % 3 == 1) && delta.X < 0f,
                Visible = false,
            };
            vfx.AddChild(sp);
            vfx._streamClouds[i] = sp;
        }

        vfx.Evaluate(0f);
        return vfx;
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        float dt = (float)delta;
        _elapsed += dt;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            this.QueueFreeSafely();
            return;
        }

        if (NStarryBeastVfx.ShouldStepLowPerfRedraw(dt, ref _lowPerfAccum, ref _lastLowPerf))
            Evaluate(progress);
    }

    private void Evaluate(float progress)
    {
        float p = Mathf.Clamp(progress, 0f, 1f);
        _currentP = p;

        bool arrived = p >= ArrivalProgress;
        float ip = arrived ? Mathf.Clamp((p - ArrivalProgress) / (1.0f - ArrivalProgress), 0f, 1f) : 0f;
        float iEase = 1.0f - MathF.Pow(1.0f - ip, 2.5f);
        float iFade = arrived ? (1.0f - Mathf.SmoothStep(0.50f, 1.0f, ip)) : 0f;

        bool wantImpactVis = arrived && iFade > 0.01f;
        if (_ensoImpact != null && GodotObject.IsInstanceValid(_ensoImpact))
        {
            if (_ensoImpact.Visible != wantImpactVis)
                _ensoImpact.Visible = wantImpactVis;
            if (wantImpactVis)
            {
                float sc = Mathf.Lerp(0.45f, 1.62f, iEase);
                _ensoImpact.Position = _to;
                _ensoImpact.Rotation = ip * 1.45f;
                _ensoImpact.Scale = new Vector2(sc, sc);
                _ensoImpact.Modulate = new Color(1f, 0.99f, 0.96f, iFade * 0.90f);
            }
        }

        if (_sealImpact != null && GodotObject.IsInstanceValid(_sealImpact))
        {
            if (_sealImpact.Visible != wantImpactVis)
                _sealImpact.Visible = wantImpactVis;
            if (wantImpactVis)
            {
                float sealScale = ip < 0.18f
                    ? Mathf.Lerp(0.84f, 0.44f, ip / 0.18f)
                    : Mathf.Lerp(0.44f, 0.56f, (ip - 0.18f) / 0.82f);
                _sealImpact.Position = _to + new Vector2(28f, -26f);
                _sealImpact.Rotation = -0.06f;
                _sealImpact.Scale = new Vector2(sealScale, sealScale);
                _sealImpact.Modulate = new Color(1f, 0.93f, 0.88f, iFade * 0.80f);
            }
        }

        // Animate hand-painted ink-clouds & cranes surging along the bezier waterfall torrent curve!
        Vector2 streamMid = (_from + _to) * 0.5f + new Vector2(0f, -148f);
        float sHead = 1.0f - MathF.Pow(1.0f - Mathf.Clamp(p / ArrivalProgress, 0f, 1f), 2.7f);
        float sTail = Mathf.Clamp((p - 0.25f) / 0.68f, 0f, 1f);
        sTail *= sTail;
        float sFade = 1.0f - Mathf.SmoothStep(0.56f, 1.0f, p);
        for (int i = 0; i < _streamClouds.Length; i++)
        {
            Sprite2D? scSp = _streamClouds[i];
            if (scSp == null || !GodotObject.IsInstanceValid(scSp))
                continue;
            float frac = (i + 0.5f) / _streamClouds.Length;
            float u = Mathf.Lerp(sTail, sHead, frac);
            bool vis = sHead - sTail > 0.05f && sFade > 0.01f && u > 0.02f && u < 0.98f;
            if (scSp.Visible != vis)
                scSp.Visible = vis;
            if (!vis)
                continue;
            float omt = 1.0f - u;
            Vector2 pos = omt * omt * _from + 2f * omt * u * streamMid + u * u * _to;
            float lateral = MathF.Sin(u * 11f - p * 10f + i * 1.3f) * 26f;
            scSp.Position = pos + new Vector2(0f, lateral);
            scSp.Rotation = (i % 3 == 1) ? MathF.Sin(p * 12f + i) * 0.14f : (i % 2 == 0 ? 1f : -1f) * (u * 1.2f);
            float sz = (0.34f + 0.24f * MathF.Sin(frac * MathF.PI));
            scSp.Scale = new Vector2(sz, sz);
            scSp.Modulate = new Color(1f, 0.99f, 0.96f, sFade * 0.88f);
        }

        for (int i = 0; i < _burstSprites.Length; i++)
        {
            Sprite2D? sp = _burstSprites[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            if (sp.Visible != wantImpactVis)
                sp.Visible = wantImpactVis;
            if (!wantImpactVis)
                continue;

            Vector2 v = _burstVels[i];
            sp.Position = _to + new Vector2(v.X * iEase, v.Y * iEase + 110f * ip * ip);
            sp.Rotation = _burstIsCrane[i]
                ? MathF.Sin(ip * 7.5f + i) * 0.16f
                : (i % 2 == 0 ? 1f : -1f) * ip * 3.4f;
            float sc = Mathf.Lerp(0.32f, 0.54f, iEase);
            float flap = _burstIsCrane[i] ? (0.84f + 0.16f * MathF.Sin(ip * 12f + i)) : 1.0f;
            sp.Scale = new Vector2(sc, sc * flap);
            sp.Modulate = new Color(1f, 0.99f, 0.96f, iFade * 0.92f);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _currentP;
        float fadeOut = 1.0f - Mathf.SmoothStep(0.58f, 1.0f, p);
        if (fadeOut <= 0.005f)
            return;

        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        // 1. Sweeping Song-Yuan Splash-Ink Waterfall Dragon Wave arching from Boss jaws -> Player!
        Vector2 mid = (_from + _to) * 0.5f + new Vector2(0f, -148f);
        float headU = Mathf.Clamp(p / ArrivalProgress, 0f, 1f);
        float headEase = 1.0f - MathF.Pow(1.0f - headU, 2.7f);
        float tailU = Mathf.Clamp((p - 0.25f) / 0.68f, 0f, 1f);
        float tailEase = tailU * tailU;

        if (headEase - tailEase > 0.02f)
        {
            // Soft feathered translucent wet-ink & Xuan-mist base wakes (never flat solid stripes!)
            AddDragonInkRibbonBatched(canvasRid, _from, mid, _to, tailEase, headEase, 86f * fadeOut, 0f, NInkWashBeastTheatreProps.WetInkWash, 0.24f * fadeOut, p);
            AddDragonInkRibbonBatched(canvasRid, _from, mid, _to, tailEase, headEase, 46f * fadeOut, -6f, NInkWashBeastTheatreProps.CharredSumi, 0.34f * fadeOut, p + 0.15f);
            AddDragonInkRibbonBatched(canvasRid, _from, mid, _to, tailEase, headEase, 32f * fadeOut, 8f, NInkWashBeastTheatreProps.XuanIvory, 0.26f * fadeOut, p + 0.42f);

            // 7 expressive split-bristle feibai calligraphic strands undulating gracefully along the waterfall torrent!
            AddDragonBristleStrandBatched(canvasRid, _from, mid, _to, tailEase, headEase, -18f, 6.2f * fadeOut + 1.0f, NInkWashBeastTheatreProps.CharredSumi, 0.82f * fadeOut, p);
            AddDragonBristleStrandBatched(canvasRid, _from, mid, _to, tailEase, headEase, -5f, 4.4f * fadeOut + 0.8f, NInkWashBeastTheatreProps.CharredSumi, 0.72f * fadeOut, p + 0.22f);
            AddDragonBristleStrandBatched(canvasRid, _from, mid, _to, tailEase, headEase, 14f, 3.6f * fadeOut + 0.8f, NInkWashBeastTheatreProps.CharredSumi, 0.68f * fadeOut, p + 0.48f);
            AddDragonBristleStrandBatched(canvasRid, _from, mid, _to, tailEase, headEase, -11f, 3.0f * fadeOut + 0.6f, NInkWashBeastTheatreProps.BrightFeibai, 0.80f * fadeOut, p + 0.35f);
            AddDragonBristleStrandBatched(canvasRid, _from, mid, _to, tailEase, headEase, 7f, 2.4f * fadeOut + 0.6f, NInkWashBeastTheatreProps.XuanIvory, 0.74f * fadeOut, p + 0.62f);
            AddDragonBristleStrandBatched(canvasRid, _from, mid, _to, tailEase, headEase, 20f, 2.2f * fadeOut + 0.5f, NInkWashBeastTheatreProps.CinnabarRed, 0.70f * fadeOut, p + 0.75f);
            AddDragonBristleStrandBatched(canvasRid, _from, mid, _to, tailEase, headEase, -24f, 1.8f * fadeOut + 0.5f, NInkWashBeastTheatreProps.CinnabarGlow, 0.56f * fadeOut, p + 0.90f);
        }

        // 2. Arrival detonation at _to (p >= ArrivalProgress)
        if (p >= ArrivalProgress)
        {
            float ip = Mathf.Clamp((p - ArrivalProgress) / (1.0f - ArrivalProgress), 0f, 1f);
            float iEase = 1.0f - MathF.Pow(1.0f - ip, 2.5f);
            float iFade = 1.0f - Mathf.SmoothStep(0.48f, 1.0f, ip);

            if (iFade > 0.01f)
            {
                // Soft feathered translucent wet-ink wash + delicate calligraphic feibai impact arcs
                float outerR = Mathf.Lerp(36f, 250f, iEase);
                float outerIn = MathF.Min(outerR - 6.0f, outerR * 0.80f);
                NInkWashBeastTheatreProps.AddConvexAnnularRingBatched(
                    _triBatch, canvasRid, _to, outerR, outerIn, 0f, MathF.Tau, 32,
                    NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.WetInkWash, 0.24f * iFade),
                    wobbleAmp: 11f, wobbleFreq: 5f, wobblePhase: ip * 4.5f);

                float midR = outerR * 0.86f;
                float midIn = MathF.Min(midR - 5.0f, midR * 0.86f);
                NInkWashBeastTheatreProps.AddConvexAnnularRingBatched(
                    _triBatch, canvasRid, _to, midR, midIn, ip * 2.2f, ip * 2.2f + MathF.Tau * 0.82f, 28,
                    NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.XuanIvory, 0.26f * iFade),
                    wobbleAmp: 7f, wobbleFreq: 7f, wobblePhase: -ip * 3.8f);

                // 3 slender split-bristle ink/ivory/cinnabar impact arcs
                for (int b = 0; b < 3; b++)
                {
                    const int segs = 24;
                    Vector2[] aPts = _impactArcBuf;
                    float ar = outerR * (0.88f + b * 0.07f);
                    float a0 = ip * (b % 2 == 0 ? 1.8f : -1.5f) + b * 1.4f;
                    for (int k = 0; k <= segs; k++)
                    {
                        float ang = a0 + (k / (float)segs) * MathF.Tau * 0.74f;
                        float rr = ar + MathF.Sin(ang * 5f + b) * 6f;
                        aPts[k] = _to + new Vector2(MathF.Cos(ang) * rr, MathF.Sin(ang) * rr);
                    }
                    Color c = b == 0 ? NInkWashBeastTheatreProps.CharredSumi : (b == 1 ? NInkWashBeastTheatreProps.XuanIvory : NInkWashBeastTheatreProps.CinnabarRed);
                    _triBatch.AddFeatheredPolyline(canvasRid, aPts, segs + 1, (3.4f - b * 0.6f) * iFade + 0.8f, NInkWashBeastTheatreProps.WithAlpha(c, 0.68f * iFade));
                }

                // 20 elongated calligraphic ink droplets & glowing cinnabar seal embers bursting through target
                for (int i = 0; i < 20; i++)
                {
                    float fi = i;
                    float ang = fi * (MathF.Tau / 20f) + MathF.Sin(fi * 2.1f) * 0.22f;
                    float dist = (112f + (i % 4) * 58f) * iEase;
                    Vector2 dPos = _to + new Vector2(MathF.Cos(ang) * dist, MathF.Sin(ang) * dist + ip * ip * 70f);
                    Vector2 dDir = new(MathF.Cos(ang), MathF.Sin(ang));

                    if (i % 4 == 0)
                    {
                        NInkWashBeastTheatreProps.AddEmberDiamondBatched(
                            _triBatch, canvasRid, dPos, (9.0f + (i % 3) * 3.0f) * iFade, ip * 5.2f + fi,
                            NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.CinnabarGlow, 0.94f * iFade));
                    }
                    else
                    {
                        Color col = (i % 3 == 1) ? NInkWashBeastTheatreProps.XuanIvory : NInkWashBeastTheatreProps.CharredSumi;
                        NInkWashBeastTheatreProps.AddInkDropletBatched(
                            _triBatch, canvasRid, dPos, dDir, (18f + (i % 3) * 7f) * iFade, (4.8f + (i % 2) * 2.2f) * iFade,
                            NInkWashBeastTheatreProps.WithAlpha(col, 0.92f * iFade));
                    }
                }
            }
        }

        _triBatch.Flush(canvasRid);
    }

    private readonly Vector2[] _impactArcBuf = new Vector2[25];
    private readonly Vector2[] _dragonTopBuf = new Vector2[25];
    private readonly Vector2[] _dragonBotBuf = new Vector2[25];
    private readonly Vector2[] _dragonStrandBuf = new Vector2[27];

    private void AddDragonInkRibbonBatched(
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
        if (maxWidth < 2.0f || alpha <= 0.004f)
            return;

        const int steps = 24;
        Vector2[] topPts = _dragonTopBuf;
        Vector2[] botPts = _dragonBotBuf;
        for (int i = 0; i <= steps; i++)
        {
            float s = i / (float)steps;
            float u = Mathf.Lerp(u0, u1, s);
            float omt = 1.0f - u;
            Vector2 pos = omt * omt * p0 + 2.0f * omt * u * p1 + u * u * p2;
            Vector2 tan = (2.0f * omt * (p1 - p0) + 2.0f * u * (p2 - p1)).Normalized();
            Vector2 norm = new(-tan.Y, tan.X);

            float wave = MathF.Sin(u * 15f - phase * 12f) * 16f;
            float env = MathF.Sin(s * MathF.PI);
            float halfW = MathF.Max(2.6f, maxWidth * 0.5f * (0.18f + 0.82f * MathF.Pow(env, 0.65f)));
            Vector2 center = pos + norm * (normalBias + wave);

            topPts[i] = center + norm * halfW;
            botPts[i] = center - norm * halfW;
        }

        Color fill = NInkWashBeastTheatreProps.WithAlpha(color, alpha);
        _triBatch.AddQuadStrip(canvasRid, topPts, botPts, steps, fill);
    }

    private void AddDragonBristleStrandBatched(
        Rid canvasRid,
        Vector2 p0,
        Vector2 p1,
        Vector2 p2,
        float u0,
        float u1,
        float normalBias,
        float width,
        Color color,
        float alpha,
        float phase)
    {
        if (width < 0.6f || alpha <= 0.004f)
            return;
        const int steps = 26;
        Vector2[] pts = _dragonStrandBuf;
        for (int i = 0; i <= steps; i++)
        {
            float s = i / (float)steps;
            float u = Mathf.Lerp(u0, u1, s);
            float omt = 1.0f - u;
            Vector2 pos = omt * omt * p0 + 2.0f * omt * u * p1 + u * u * p2;
            Vector2 tan = (2.0f * omt * (p1 - p0) + 2.0f * u * (p2 - p1)).Normalized();
            Vector2 norm = new(-tan.Y, tan.X);
            float wave = MathF.Sin(u * 16f - phase * 11f) * 18f + MathF.Cos(u * 29f + phase * 7f) * 5f;
            float env = MathF.Sin(s * MathF.PI);
            pts[i] = pos + norm * (normalBias * (0.35f + 0.65f * env) + wave * (0.45f + 0.55f * env));
        }
        _triBatch.AddFeatheredPolyline(canvasRid, pts, steps + 1, width, NInkWashBeastTheatreProps.WithAlpha(color, alpha));
    }
}

/// <summary>
/// Snappy 0.58s 60 FPS InkWash hurt reaction: wet sumi-ink splatter burst + flying cinnabar embers
/// and ink-cloud wisps radiating from the Boss when damaged.
/// </summary>
public partial class NInkWashHurtSplashVfx : Node2D
{
    private const float DurationSec = 0.58f;

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 3072);
    private readonly Sprite2D?[] _wisps = new Sprite2D?[8];
    private readonly Vector2[] _vels = new Vector2[8];
    private float _elapsed;
    private float _currentP;
    private float _lowPerfAccum;
    private bool _lastLowPerf;
    private float? _deterministicProgress;

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
        {
            Evaluate(_deterministicProgress.Value);
            SetProcess(false);
        }
        else
        {
            SetProcess(true);
        }
    }

    public static NInkWashHurtSplashVfx Create(Vector2 localPos)
    {
        var vfx = new NInkWashHurtSplashVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 5,
            ProcessMode = ProcessModeEnum.Inherit,
        };

        string[] paths =
        [
            NInkWashTheatreStage.InkLotusTexPath,
            NInkWashTheatreStage.BrushSlashTexPath,
            NInkWashTheatreStage.InkLotusTexPath,
            NInkWashTheatreStage.VermilionSealTexPath,
        ];
        for (int i = 0; i < vfx._wisps.Length; i++)
        {
            float ang = i * (MathF.Tau / vfx._wisps.Length) + (i % 3) * 0.16f;
            float speed = 185f + (i % 3) * 54f;
            vfx._vels[i] = new Vector2(MathF.Cos(ang) * speed, MathF.Sin(ang) * speed * 0.84f - 34f);

            Texture2D? tex = NInkWashBeastTheatreProps.LoadTex(paths[i % paths.Length]);
            if (tex == null)
                continue;

            float sc = (i % 4 == 3) ? 0.28f : 0.36f;
            var sp = new Sprite2D
            {
                Texture = tex,
                Scale = new Vector2(sc, sc),
            };
            vfx.AddChild(sp);
            vfx._wisps[i] = sp;
        }

        vfx.Evaluate(0f);
        return vfx;
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        float dt = (float)delta;
        _elapsed += dt;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            this.QueueFreeSafely();
            return;
        }

        if (NStarryBeastVfx.ShouldStepLowPerfRedraw(dt, ref _lowPerfAccum, ref _lastLowPerf))
            Evaluate(progress);
    }

    private void Evaluate(float progress)
    {
        float p = Mathf.Clamp(progress, 0f, 1f);
        _currentP = p;
        float ease = 1.0f - MathF.Pow(1.0f - p, 2.3f);
        float alpha = 1.0f - Mathf.SmoothStep(0.46f, 1.0f, p);

        for (int i = 0; i < _wisps.Length; i++)
        {
            Sprite2D? sp = _wisps[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            Vector2 v = _vels[i];
            sp.Position = new Vector2(v.X * ease, v.Y * ease + 95f * p * p);
            sp.Rotation = (i % 2 == 0 ? 1f : -1f) * p * (2.6f + (i % 3) * 0.55f);
            float baseSc = (i % 4 == 3) ? 0.28f : 0.36f;
            float sc = baseSc * Mathf.Lerp(0.75f, 1.12f, ease);
            sp.Scale = new Vector2(sc, sc);
            sp.Modulate = new Color(1f, 0.94f, 0.90f, alpha * 0.90f);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _currentP;
        float alpha = 1.0f - Mathf.SmoothStep(0.38f, 0.98f, p);
        if (alpha <= 0.008f)
            return;

        float ease = 1.0f - MathF.Pow(1.0f - p, 2.3f);
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        // 1. Snappy wet sumi-ink + cinnabar splatter impact ring (strictly convex quads!)
        float rOut = Mathf.Lerp(22f, 134f, ease);
        float rIn = MathF.Min(rOut - 5.0f, rOut * 0.80f);
        NInkWashBeastTheatreProps.AddConvexAnnularRingBatched(
            _triBatch, canvasRid, Vector2.Zero, rOut, rIn, 0f, MathF.Tau, 24,
            NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.CharredSumi, 0.78f * alpha),
            wobbleAmp: 8.5f, wobbleFreq: 5f, wobblePhase: p * 4.2f);

        float redOut = rOut * 0.78f;
        float redIn = MathF.Min(redOut - 5.0f, redOut * 0.84f);
        NInkWashBeastTheatreProps.AddConvexAnnularRingBatched(
            _triBatch, canvasRid, Vector2.Zero, redOut, redIn, p * 2.0f, p * 2.0f + MathF.Tau * 0.76f, 20,
            NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.CinnabarRed, 0.72f * alpha),
            wobbleAmp: 4.5f, wobbleFreq: 4f, wobblePhase: -p * 3.0f);

        // 2. 14 radiating wet sumi-ink teardrop splatters & flying cinnabar embers
        const int dropCount = 14;
        for (int i = 0; i < dropCount; i++)
        {
            float fi = i;
            float ang = fi * (MathF.Tau / dropCount) + 0.18f * MathF.Sin(fi * 3.1f);
            float dist = (96f + (i % 4) * 44f) * ease;
            Vector2 dPos = new(MathF.Cos(ang) * dist, MathF.Sin(ang) * dist + p * p * 62f);
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));

            if (i % 3 == 0)
            {
                NInkWashBeastTheatreProps.AddEmberDiamondBatched(
                    _triBatch, canvasRid, dPos, (7.0f + (i % 3) * 2.2f) * alpha, p * 5.0f + fi,
                    NInkWashBeastTheatreProps.WithAlpha(NInkWashBeastTheatreProps.CinnabarGlow, 0.94f * alpha));
            }
            else
            {
                Color col = (i % 4 == 1) ? NInkWashBeastTheatreProps.XuanIvory : NInkWashBeastTheatreProps.CharredSumi;
                NInkWashBeastTheatreProps.AddInkDropletBatched(
                    _triBatch, canvasRid, dPos, dir, (16f + (i % 3) * 6.5f) * alpha, (4.2f + (i % 2) * 1.8f) * alpha,
                    NInkWashBeastTheatreProps.WithAlpha(col, 0.92f * alpha));
            }
        }

        _triBatch.Flush(canvasRid);
    }
}
