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
/// Living 60 FPS Frutiger Aero eco-glass, soap-bubble &amp; Vista-aurora aura and combat VFX mounted on
/// 想象之兽's <see cref="NCreature"/> while in Frutiger Aero Form:
///   - Persistent behind-body aura (<c>ZIndex = -1</c>): gracefully rotating hollow iridescent Bubble
///     Halo (<c>aero_bubble_halo.png</c>) + flanking crystal eco-orb (<c>aero_glass_orb.png</c>) &amp;
///     pearlescent aurora ribbon (<c>aero_aurora_ribbon.png</c>) + 5 smoothly orbiting glossy tropical
///     fish &amp; soap bubbles + translucent aqua-caustic halo arcs &amp; 4-point lens-flare glints!
///   - <see cref="PlayAquaSlashVfx"/>: 2-beat crisp crystal-water crescent slash arcing smoothly across
///     the target zone with translucent aqua ribbon wake &amp; bursting iridescent soap bubbles.
///   - <see cref="PlayAuroraBloomVfx"/>: expanding radiant Vista/XMB aurora ribbon curls + glossy
///     bubble halo pulse + rising soap bubbles &amp; sparkling 4-point lens-flare glints.
///   - <see cref="PlayTidalPrismVfx"/>: Boss-to-Player sweeping iridescent aqua-lime-pearl aurora
///     stream + darting school of glossy tropical fish + soap bubbles surging into a glowing crystal
///     bubble-halo impact burst at <c>targetGlobalPos</c>.
///   - <see cref="PlayHurtBubbleSplashVfx"/>: snappy 0.38s liquid-crystal droplet &amp; soap-bubble
///     recoil splash when the Beast takes damage in Aero form.
/// </summary>
[GlobalClass]
public partial class NAeroBeastTheatreProps : Node2D
{
    public const string NodeName = "AeroBeastTheatreProps";

    internal static readonly Color AeroCerulean = new(0.14f, 0.66f, 0.98f, 1.0f);
    internal static readonly Color AeroAqua = new(0.24f, 0.92f, 0.98f, 1.0f);
    internal static readonly Color AeroMint = new(0.34f, 0.98f, 0.84f, 1.0f);
    internal static readonly Color AeroLime = new(0.62f, 0.98f, 0.56f, 1.0f);
    internal static readonly Color AeroPearlRose = new(0.98f, 0.74f, 0.94f, 1.0f);
    internal static readonly Color AeroCrystalWhite = new(0.94f, 0.99f, 1.00f, 1.0f);

    private Sprite2D? _bubbleHalo;
    private Sprite2D? _glassOrbFlank;
    private Sprite2D? _auroraFlank;
    private readonly Sprite2D?[] _orbitSprites = new Sprite2D?[5];
    private readonly bool[] _orbitIsFish = new bool[5];
    private readonly bool[] _orbitIsSlash = new bool[5];

    private float _elapsed;
    private float _visibilityAlpha;
    private float _targetWeight = 1.0f;
    private float? _morphRevealOverride;
    private bool _active;
    private float? _deterministicTime;
    private float _pulseEnergy;
    private float _spinOffset;
    private float _hurtFlash;
    private int _slashParity;
    private float _lastSlashElapsed = -10f;
    private int _lastLowPerfTick30 = int.MinValue;
    private bool _lastLowPerfEnabled;

    public bool IsAeroAuraActive => _active;

    public static void EnsureAttached(NCreature creatureVisuals)
    {
        if (!GodotObject.IsInstanceValid(creatureVisuals))
            return;

        NAeroBeastTheatreProps? existing = creatureVisuals.GetNodeOrNull<NAeroBeastTheatreProps>(NodeName);
        if (existing != null && GodotObject.IsInstanceValid(existing))
            return;

        existing = new NAeroBeastTheatreProps
        {
            Name = NodeName,
            Position = new Vector2(14f, -332f),
            ZIndex = -1,
            Visible = false,
            _active = false,
            _visibilityAlpha = 0f,
            _targetWeight = 0f,
        };
        creatureVisuals.AddChild(existing);
        creatureVisuals.MoveChild(existing, 0);
    }

    public static NAeroBeastTheatreProps? Find(NCreature creatureVisuals)
    {
        if (!GodotObject.IsInstanceValid(creatureVisuals))
            return null;

        NAeroBeastTheatreProps? existing = creatureVisuals.GetNodeOrNull<NAeroBeastTheatreProps>(NodeName);
        return existing != null && GodotObject.IsInstanceValid(existing) ? existing : null;
    }

    public static void SetActive(NCreature creatureVisuals, bool active, float weight = 1f)
    {
        if (!GodotObject.IsInstanceValid(creatureVisuals))
            return;

        NAeroBeastTheatreProps? existing = Find(creatureVisuals);
        if (existing == null)
        {
            if (!active)
                return;

            EnsureAttached(creatureVisuals);
            existing = Find(creatureVisuals);
            if (existing == null)
                return;
        }

        existing.SetAuraActive(active, weight);
    }

    public static NAeroBeastTheatreProps? SyncOnCreature(NCreature creatureNode, bool active, float strength01 = 1.0f)
    {
        if (!GodotObject.IsInstanceValid(creatureNode))
            return null;

        SetActive(creatureNode, active, strength01);
        return Find(creatureNode);
    }

    public static NAeroBeastTheatreProps? AttachOnVisualHost(Node2D host, Vector2 localCenter, bool active = true)
    {
        if (!GodotObject.IsInstanceValid(host))
            return null;

        NAeroBeastTheatreProps? existing = host.GetNodeOrNull<NAeroBeastTheatreProps>(NodeName);
        if (existing == null || !GodotObject.IsInstanceValid(existing))
        {
            existing = new NAeroBeastTheatreProps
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
        ApplyPose(_deterministicTime ?? _elapsed);
        SetVisibleGuarded(_visibilityAlpha > 0.005f);
        SyncProcessState();
    }

    private void BuildSprites()
    {
        _bubbleHalo = CreateSprite(NAeroTheatreStage.BubbleHaloTexPath, Vector2.Zero, new Vector2(1.12f, 1.12f), 0.84f);
        _glassOrbFlank = CreateSprite(NAeroTheatreStage.GlassOrbTexPath, new Vector2(168f, -82f), new Vector2(0.42f, 0.42f), 0.90f);
        _auroraFlank = CreateSprite(NAeroTheatreStage.AuroraRibbonTexPath, new Vector2(-172f, 48f), new Vector2(0.48f, 0.48f), 0.84f);

        string[] orbitPaths =
        [
            NAeroTheatreStage.TropicalFishTexPath,
            NAeroTheatreStage.SoapBubbleTexPath,
            NAeroTheatreStage.WaterSlashTexPath,
            NAeroTheatreStage.TropicalFishTexPath,
            NAeroTheatreStage.SoapBubbleTexPath,
        ];
        for (int i = 0; i < _orbitSprites.Length; i++)
        {
            string path = orbitPaths[i];
            _orbitIsFish[i] = path == NAeroTheatreStage.TropicalFishTexPath;
            _orbitIsSlash[i] = path == NAeroTheatreStage.WaterSlashTexPath;
            float baseScale = _orbitIsFish[i] ? 0.42f : (_orbitIsSlash[i] ? 0.38f : 0.36f);
            _orbitSprites[i] = CreateSprite(path, Vector2.Zero, new Vector2(baseScale, baseScale), 0.90f);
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
            Modulate = new Color(0.98f, 1.00f, 1.00f, alpha),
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
        float target = _active ? _targetWeight : 0f;
        return target > 0.001f || _visibilityAlpha > 0.001f || _pulseEnergy > 0.001f || _hurtFlash > 0.001f;
    }

    private void SyncProcessState()
    {
        bool want = ShouldProcess();
        if (IsProcessing() != want)
            SetProcess(want);
    }

    public void SetAeroWeight(float weight)
    {
        float clamped = Mathf.Clamp(weight, 0f, 1f);
        SetAuraActive(clamped > 0.01f, clamped);
    }

    public void SetAuraActive(bool active, float strength01 = 1.0f)
    {
        _active = active;
        _targetWeight = active ? Mathf.Clamp(strength01, 0f, 1f) : 0f;
        _lastLowPerfTick30 = int.MinValue;
        if (_morphRevealOverride.HasValue)
        {
            ApplyMorphRevealState(_morphRevealOverride.Value);
            SyncProcessState();
            return;
        }

        if (_deterministicTime.HasValue)
        {
            _visibilityAlpha = _targetWeight;
            SetVisibleGuarded(_visibilityAlpha > 0.01f);
            ApplyPose(_deterministicTime.Value);
        }
        else if (active && _targetWeight > 0.01f && !Visible)
        {
            SetVisibleGuarded(true);
        }

        SyncProcessState();
    }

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
            _visibilityAlpha = _active ? _targetWeight : 0f;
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
            _visibilityAlpha = _morphRevealOverride ?? (_active ? _targetWeight : 0f);
            SetVisibleGuarded(_visibilityAlpha > 0.01f);
            ApplyPose(timeSeconds.Value);
        }

        SyncProcessState();
    }

    /// <summary>
    /// Fires a 3-beat escalating crystal-water crescent slash (<c>aero_water_slash.png</c>) arcing smoothly
    /// across the target zone with translucent aqua ribbon wakes &amp; bursting iridescent soap bubbles!
    /// </summary>
    public void PlayAquaSlashVfx(int? explicitBeat = null)
    {
        NCreature? bossNode = GetParent() as NCreature;
        NCreature? targetNode = ResolvePrimaryPlayerNode();
        Vector2 targetGlobal = NStarryBeastVfx.ResolveTargetCenter(bossNode, targetNode);

        float now = _deterministicTime ?? _elapsed;
        int beat;
        if (explicitBeat.HasValue)
        {
            beat = Math.Clamp(explicitBeat.Value, 0, 2);
        }
        else
        {
            beat = (now - _lastSlashElapsed < 1.25f) ? ((_slashParity + 1) % 3) : 0;
        }
        _slashParity = beat;
        _lastSlashElapsed = now;

        float pulse = beat switch
        {
            0 => 0.96f,
            1 => 1.18f,
            _ => 1.42f,
        };
        TriggerPulse(pulse, isHurt: false);

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (container == null)
            return;

        Vector2 localPos = NStarryBeastVfx.ToContainerLocal(container, targetGlobal);
        var vfx = NAeroAquaSlashVfx.Create(localPos, beat);
        container.AddChild(vfx);

        NGame.Instance?.ScreenShake(
            beat == 2 ? ShakeStrength.Strong : (beat == 1 ? ShakeStrength.Medium : ShakeStrength.Weak),
            ShakeDuration.Short);
    }

    /// <summary>
    /// Emits expanding radiant Vista/XMB aurora ribbon curls (<c>aero_aurora_ribbon.png</c>) + glossy
    /// bubble halo pulse (<c>aero_bubble_halo.png</c>) + rising soap bubbles &amp; sparkling 4-point glints!
    /// </summary>
    public void PlayAuroraBloomVfx()
    {
        NCreature? bossNode = GetParent() as NCreature;
        TriggerPulse(1.22f, isHurt: false);

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (container == null)
            return;

        Vector2 originGlobal = NStarryBeastVfx.ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(0f, -255f));
        Vector2 localPos = NStarryBeastVfx.ToContainerLocal(container, originGlobal);
        var vfx = NAeroAuroraBloomVfx.Create(localPos);
        container.AddChild(vfx);
    }

    /// <summary>
    /// Fires the Boss-to-Player sweeping iridescent aqua-lime-pearl aurora stream + darting school of
    /// glossy tropical fish (<c>aero_tropical_fish.png</c>) + soap bubbles surging into a glowing crystal
    /// bubble-halo impact burst (<c>aero_bubble_halo.png</c>) at <paramref name="targetGlobalPos"/>!
    /// </summary>
    public void PlayTidalPrismVfx(Vector2 targetGlobalPos)
    {
        NCreature? bossNode = GetParent() as NCreature;
        TriggerPulse(1.45f, isHurt: false);

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (container == null)
            return;

        Vector2 fromGlobal = NStarryBeastVfx.ResolveBossBoneOrOffset(bossNode, "jaw_bone", new Vector2(-140f, -265f));
        Vector2 resolvedTarget = targetGlobalPos.LengthSquared() > 1f
            ? targetGlobalPos
            : NStarryBeastVfx.ResolveTargetCenter(bossNode, ResolvePrimaryPlayerNode());

        Vector2 fromLocal = NStarryBeastVfx.ToContainerLocal(container, fromGlobal);
        Vector2 toLocal = NStarryBeastVfx.ToContainerLocal(container, resolvedTarget);
        var torrent = NAeroTidalPrismVfx.Create(fromLocal, toLocal);
        container.AddChild(torrent);

        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
    }

    /// <summary>
    /// Spawns a snappy 0.38s liquid-crystal droplet &amp; soap-bubble recoil splash when the Beast takes
    /// damage in Frutiger Aero form!
    /// </summary>
    public void PlayHurtBubbleSplashVfx()
    {
        NCreature? bossNode = GetParent() as NCreature;
        TriggerPulse(0.95f, isHurt: true);

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (container == null)
            return;

        Vector2 originGlobal = NStarryBeastVfx.ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(0f, -255f));
        Vector2 localPos = NStarryBeastVfx.ToContainerLocal(container, originGlobal);
        var splash = NAeroHurtBubbleSplashVfx.Create(localPos);
        container.AddChild(splash);
    }

    private static NCreature? ResolvePrimaryPlayerNode()
    {
        if (NCombatRoom.Instance is not { } room)
            return null;

        foreach (NCreature node in room.CreatureNodes)
        {
            if (GodotObject.IsInstanceValid(node) &&
                node.IsInsideTree() &&
                node.Entity != null &&
                node.Entity.IsPlayer &&
                node.Entity.IsAlive)
            {
                return node;
            }
        }

        return null;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (!_deterministicTime.HasValue)
        {
            _elapsed += dt;
            if (_pulseEnergy > 0.001f)
            {
                _spinOffset += dt * _pulseEnergy * 1.75f;
                _pulseEnergy = Mathf.MoveToward(_pulseEnergy, 0f, dt * 1.90f);
            }
            else
            {
                _pulseEnergy = 0f;
            }

            if (_hurtFlash > 0.001f)
            {
                _hurtFlash = Mathf.MoveToward(_hurtFlash, 0f, dt * 3.10f);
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
                float target = _active ? _targetWeight : 0f;
                _visibilityAlpha = Mathf.MoveToward(_visibilityAlpha, target, dt * 3.0f);
                if (target <= 0.001f && _visibilityAlpha <= 0.001f)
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

        Color baseTint = new(0.97f, 1.00f, 1.00f, 1f);
        Color hurtTint = new(1.00f, 0.80f, 0.96f, 1f);
        Color activeTint = hurtLevel > 0.001f
            ? baseTint.Lerp(hurtTint, Mathf.Clamp(hurtLevel * 0.72f, 0f, 0.82f))
            : (pulseLevel > 0.001f
                ? baseTint.Lerp(AeroCrystalWhite, Mathf.Clamp(pulseLevel * 0.45f, 0f, 0.55f))
                : baseTint);

        if (_bubbleHalo != null && GodotObject.IsInstanceValid(_bubbleHalo))
        {
            _bubbleHalo.Rotation = t * 0.26f + _spinOffset * 0.78f;
            float breathe = (1.12f + 0.048f * MathF.Sin(t * 1.55f)) * haloKick;
            _bubbleHalo.Scale = new Vector2(breathe, breathe) * bloomScale;
            _bubbleHalo.Modulate = new Color(activeTint.R, activeTint.G, activeTint.B, Mathf.Min(1f, (0.84f + 0.14f * pulseLevel) * a));
        }

        if (_glassOrbFlank != null && GodotObject.IsInstanceValid(_glassOrbFlank))
        {
            float bobY = MathF.Sin(t * 1.45f) * 10f;
            float driftX = MathF.Cos(t * 0.95f) * 6f + 12f * pulseLevel;
            _glassOrbFlank.Position = new Vector2(168f + driftX, -82f + bobY - 8f * pulseLevel) * bloomRadial;
            _glassOrbFlank.Rotation = MathF.Sin(t * 0.80f) * 0.08f;
            float s = 0.42f * bloomScale * (1.0f + 0.14f * pulseLevel);
            _glassOrbFlank.Scale = new Vector2(s, s);
            _glassOrbFlank.Modulate = new Color(activeTint.R, activeTint.G, activeTint.B, Mathf.Min(1f, (0.90f + 0.10f * pulseLevel) * a));
        }

        if (_auroraFlank != null && GodotObject.IsInstanceValid(_auroraFlank))
        {
            float bobY = MathF.Cos(t * 1.25f + 0.7f) * 10f;
            float driftX = MathF.Sin(t * 0.92f) * 9f - 10f * pulseLevel;
            _auroraFlank.Position = new Vector2(-172f + driftX, 48f + bobY) * bloomRadial;
            _auroraFlank.Rotation = MathF.Sin(t * 1.05f + 0.4f) * 0.11f;
            float s = 0.48f * bloomScale * (1.0f + 0.10f * pulseLevel);
            float stretch = 0.95f + 0.05f * MathF.Sin(t * 1.85f);
            _auroraFlank.Scale = new Vector2(s * stretch, s * (2.0f - stretch));
            _auroraFlank.Modulate = new Color(activeTint.R, activeTint.G, activeTint.B, 0.84f * a);
        }

        for (int i = 0; i < _orbitSprites.Length; i++)
        {
            Sprite2D? sp = _orbitSprites[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            float speed = (i % 2 == 0 ? 0.50f : -0.42f) * (1.0f + 0.34f * pulseLevel);
            float orbitAng = t * speed + _spinOffset * 0.46f + i * (MathF.Tau / _orbitSprites.Length);
            float rx = (232f + (i % 3) * 24f) * bloomRadial * (1.0f + 0.10f * pulseLevel);
            float ry = (118f + (i % 2) * 22f) * bloomRadial * (1.0f + 0.10f * pulseLevel);
            sp.Position = new Vector2(MathF.Cos(orbitAng) * rx, MathF.Sin(orbitAng) * ry);

            if (_orbitIsFish[i])
            {
                float vx = -MathF.Sin(orbitAng) * speed;
                sp.FlipH = vx < 0f;
                sp.Rotation = MathF.Sin(t * 2.4f + i * 1.4f) * 0.11f;
                float swimSway = 0.92f + 0.08f * MathF.Sin(t * 4.8f + i * 2.0f);
                float sc = 0.42f * bloomScale * (1.0f + 0.10f * pulseLevel);
                sp.Scale = new Vector2(sc, sc * swimSway);
            }
            else if (_orbitIsSlash[i])
            {
                Vector2 tangent = new(-MathF.Sin(orbitAng) * rx * speed, MathF.Cos(orbitAng) * ry * speed);
                sp.Rotation = MathF.Atan2(tangent.Y, tangent.X) + MathF.PI * 0.5f;
                float sc = 0.38f * bloomScale * (1.0f + 0.14f * pulseLevel);
                sp.Scale = new Vector2(sc, sc);
            }
            else
            {
                // Iridescent soap bubble gentle wobble
                sp.Rotation = MathF.Sin(t * 1.35f + i * 1.3f) * 0.14f;
                float wob = 0.94f + 0.06f * MathF.Sin(t * 2.9f + i);
                float sc = 0.36f * bloomScale * (1.0f + 0.10f * pulseLevel);
                sp.Scale = new Vector2(sc * wob, sc * (2.0f - wob));
            }

            sp.Modulate = new Color(activeTint.R, activeTint.G, activeTint.B, 0.90f * a);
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
        float breathe = 1.0f + 0.030f * MathF.Sin(t * 1.55f);
        float rxBase = 226f * scale * breathe;
        float ryBase = 136f * scale * breathe;

        // 1. Subtle soft translucent aqua-caustic & Vista-aurora halo arcs behind the Boss
        //    (all 4 ribbons = 64 convex quads batched into ONE single CanvasItemAddTriangleArray draw call!)
        float spin = t * 0.38f + _spinOffset * 0.68f;
        _haloBatchVertCount = 0;
        _haloBatchIndexCount = 0;
        AppendAeroHaloRibbon(
            rxBase * 1.04f, ryBase * 1.00f, tilt: -0.07f,
            startAng: spin, arcSpan: 2.40f, maxHalfWidth: 15f * bloom,
            color: AeroAqua, alpha: Mathf.Min(0.28f, (0.16f + 0.09f * pulse) * a), time: t, waveFreq: 4.0f);
        AppendAeroHaloRibbon(
            rxBase * 1.02f, ryBase * 0.98f, tilt: -0.07f,
            startAng: spin + MathF.PI, arcSpan: 2.20f, maxHalfWidth: 13f * bloom,
            color: AeroLime, alpha: Mathf.Min(0.26f, (0.14f + 0.08f * pulse) * a), time: t + 1.2f, waveFreq: 3.5f);
        AppendAeroHaloRibbon(
            rxBase * 0.86f, ryBase * 0.82f, tilt: 0.06f,
            startAng: -spin * 1.25f + 0.7f, arcSpan: 2.55f, maxHalfWidth: 10f * bloom,
            color: AeroCrystalWhite, alpha: Mathf.Min(0.28f, (0.18f + 0.09f * pulse) * a), time: t + 2.1f, waveFreq: 5.0f);

        Color rimCol = AeroPearlRose.Lerp(AeroAqua, 0.35f + 0.35f * MathF.Sin(t * 1.6f));
        float rimAlpha = Mathf.Min(0.32f, (0.15f + 0.12f * pulse + 0.14f * hurt) * a);
        AppendAeroHaloRibbon(
            rxBase * 0.73f, ryBase * 0.70f, tilt: -0.04f,
            startAng: spin * 1.55f + 1.8f, arcSpan: 2.30f, maxHalfWidth: (7.0f + 3.5f * pulse) * bloom,
            color: rimCol, alpha: rimAlpha, time: t + 0.8f, waveFreq: 6.0f);
        FlushAeroHaloRibbonBatch();

        // 2. Delicate tapered luminous cyan/lime/pearl-rose aurora polylines (width 1.8..3.8px)
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();
        for (int s = 0; s < 5; s++)
        {
            float baseAng = spin * (s % 2 == 0 ? 1.18f : -0.96f) + s * (MathF.Tau / 5f);
            const int segs = 14;
            Vector2[] pts = _auroraTrailBuf;
            float rx = rxBase * (0.78f + (s % 3) * 0.13f);
            float ry = ryBase * (0.76f + (s % 2) * 0.15f);
            for (int k = 0; k <= segs; k++)
            {
                float u = k / (float)segs;
                float ang = baseAng + u * 0.96f;
                float wob = 1.0f + 0.048f * MathF.Sin(u * MathF.PI * 2f + t * 2.2f + s);
                pts[k] = new Vector2(MathF.Cos(ang) * rx * wob, MathF.Sin(ang) * ry * wob);
            }

            Color lineCol = (s % 4) switch
            {
                0 => AeroCrystalWhite,
                1 => AeroAqua,
                2 => AeroLime,
                _ => AeroPearlRose,
            };
            _triBatch.AddFeatheredPolyline(
                canvasRid,
                pts,
                segs + 1,
                (2.0f + (s % 2) * 1.2f) * bloom,
                WithAlpha(lineCol, (0.50f + 0.24f * pulse) * a));
        }

        // 3. Buoyant rising micro soap-bubbles & sparkling 4-point star lens glints
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        int moteCount = lowPerf ? 9 : 14;
        int bubbleArcPts = lowPerf ? 12 : 16;
        for (int i = 0; i < moteCount; i++)
        {
            float seed = i * 1.6180339f;
            float cycle = (t * (0.22f + (i % 4) * 0.048f) + (seed % 1.0f)) % 1.0f;
            float fade = MathF.Sin(cycle * MathF.PI);
            float xStart = MathF.Sin(seed * 4.7f) * 236f * bloom;
            float xDrift = MathF.Sin(t * 1.65f + seed * 3.1f) * 20f;
            float yPos = (98f - cycle * 224f + MathF.Cos(seed * 2.9f) * 26f) * bloom;
            Vector2 mPos = new(xStart + xDrift, yPos);
            float sz = (5.0f + (i % 3) * 2.6f) * (0.65f + 0.35f * fade) * bloom;

            if (i % 3 == 0)
            {
                _triBatch.AddFourPointStar(
                    canvasRid,
                    mPos,
                    sz * 1.55f,
                    t * 1.4f + seed,
                    WithAlpha(AeroCrystalWhite, (0.78f + 0.20f * pulse) * fade * a));
            }
            else
            {
                Color bCol = (i % 2 == 0) ? AeroAqua : AeroPearlRose;
                _triBatch.AddDisc(canvasRid, mPos, sz, WithAlpha(bCol, 0.18f * fade * a), bubbleArcPts);
                _triBatch.AddFeatheredEllipticalArc(canvasRid, mPos, sz, 1.0f, 0f, MathF.Tau, bubbleArcPts, WithAlpha(AeroCrystalWhite, 0.68f * fade * a), 1.6f);
                _triBatch.AddDisc(canvasRid, mPos + new Vector2(-sz * 0.32f, -sz * 0.32f), sz * 0.26f, WithAlpha(AeroCrystalWhite, 0.85f * fade * a), 8);
            }
        }
        _triBatch.Flush(canvasRid);
    }

    private const int HaloRibbonSteps = 16;
    private const int HaloRibbonVertsPerRibbon = (HaloRibbonSteps + 1) * 2;
    private const int HaloRibbonIndicesPerRibbon = HaloRibbonSteps * 6;
    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 4096);
    private readonly Vector2[] _auroraTrailBuf = new Vector2[15];
    private readonly Vector2[] _haloBatchVerts = new Vector2[4 * HaloRibbonVertsPerRibbon];
    private readonly Color[] _haloBatchCols = new Color[4 * HaloRibbonVertsPerRibbon];
    private readonly int[] _haloBatchIndices = new int[4 * HaloRibbonIndicesPerRibbon];
    private int _haloBatchVertCount;
    private int _haloBatchIndexCount;

    private static readonly Vector2[] DropletQuadBuf = new Vector2[4];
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

    private void AppendAeroHaloRibbon(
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
        const int steps = HaloRibbonSteps;
        Color fill = WithAlpha(color, alpha);
        int baseVert = _haloBatchVertCount;
        int v = baseVert;

        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            float ang = startAng + u * arcSpan;
            float taper = MathF.Sin(u * MathF.PI);
            float hw = MathF.Max(2.6f, maxHalfWidth * (0.18f + 0.82f * MathF.Pow(taper, 0.72f)));
            float ripple = 1.0f + 0.042f * MathF.Sin(u * waveFreq * MathF.PI + time * 1.95f);

            float ex = MathF.Cos(ang) * rx * ripple;
            float ey = MathF.Sin(ang) * ry * ripple;
            Vector2 center = new(ex * cosT - ey * sinT, ex * sinT + ey * cosT);
            float rCenter = MathF.Max(center.Length(), 10f);
            Vector2 radial = center / rCenter;

            float rOut = rCenter + hw;
            float rIn = MathF.Min(rCenter - hw, rOut - 5.0f);
            rIn = MathF.Max(2.0f, rIn);
            _haloBatchVerts[v] = radial * rOut;
            _haloBatchCols[v] = fill;
            _haloBatchVerts[v + 1] = radial * rIn;
            _haloBatchCols[v + 1] = fill;
            v += 2;
        }

        int idx = _haloBatchIndexCount;
        for (int i = 0; i < steps; i++)
        {
            int o0 = baseVert + i * 2;
            int i0 = o0 + 1;
            int o1 = o0 + 2;
            int i1 = o0 + 3;
            _haloBatchIndices[idx++] = o0;
            _haloBatchIndices[idx++] = o1;
            _haloBatchIndices[idx++] = i1;
            _haloBatchIndices[idx++] = o0;
            _haloBatchIndices[idx++] = i1;
            _haloBatchIndices[idx++] = i0;
        }

        _haloBatchVertCount = v;
        _haloBatchIndexCount = idx;
    }

    private void FlushAeroHaloRibbonBatch()
    {
        if (_haloBatchIndexCount < 3 || _haloBatchVertCount < 3)
            return;

        RenderingServer.CanvasItemAddTriangleArray(
            GetCanvasItem(),
            _haloBatchIndices.AsSpan(0, _haloBatchIndexCount),
            _haloBatchVerts.AsSpan(0, _haloBatchVertCount),
            _haloBatchCols.AsSpan(0, _haloBatchVertCount),
            ReadOnlySpan<Vector2>.Empty,
            ReadOnlySpan<int>.Empty,
            ReadOnlySpan<float>.Empty,
            default,
            -1);
        _haloBatchVertCount = 0;
        _haloBatchIndexCount = 0;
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

    internal static void AddCrystalDropletBatched(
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
            center + d * (length * 0.56f),
            center + d * (length * 0.14f) + p * halfWidth,
            center - d * (length * 0.76f),
            center + d * (length * 0.14f) - p * halfWidth,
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
        float wobbleFreq = 6f,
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

    internal static void DrawCrystalDroplet(CanvasItem item, Vector2 center, Vector2 dir, float length, float halfWidth, Color color)
    {
        if (length < 1.2f || halfWidth < 0.6f || color.A <= 0.004f)
            return;

        Vector2 d = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector2.Right;
        Vector2 p = new(-d.Y, d.X);
        // Strictly convex teardrop kite quad
        DropletQuadBuf[0] = center + d * (length * 0.56f);
        DropletQuadBuf[1] = center + d * (length * 0.14f) + p * halfWidth;
        DropletQuadBuf[2] = center - d * (length * 0.76f);
        DropletQuadBuf[3] = center + d * (length * 0.14f) - p * halfWidth;
        item.DrawColoredPolygon(DropletQuadBuf, color);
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
        float wobbleFreq = 6f,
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
}

/// <summary>
/// 2-beat crisp crystal-water crescent slash VFX at smooth 60 FPS (<see cref="NAeroBeastTheatreProps.PlayAquaSlashVfx"/>):
///   - Beat A: primary crystal-water crescent blade (<c>aero_water_slash.png</c>) + translucent aqua ribbon wake
///   - Beat B: staggered counter-arc water crescent + bursting iridescent soap bubbles (<c>aero_soap_bubble.png</c>) &amp; 4-point glints!
/// </summary>
public partial class NAeroAquaSlashVfx : Node2D
{
    private const float DurationSec = 0.74f;

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 4096);
    private int _beat;
    private Sprite2D? _slashA;
    private Sprite2D? _slashB;
    private readonly Sprite2D?[] _bubbles = new Sprite2D?[7];
    private readonly Vector2[] _bubbleVels = new Vector2[7];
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

    public static NAeroAquaSlashVfx Create(Vector2 localPos, int beat = 0)
    {
        int normalizedBeat = Math.Clamp(beat, 0, 2);
        bool flipLead = normalizedBeat == 1;
        bool isClimax = normalizedBeat >= 2;
        float scaleMul = isClimax ? 1.18f : (normalizedBeat == 1 ? 1.05f : 0.95f);

        var vfx = new NAeroAquaSlashVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 5,
            ProcessMode = ProcessModeEnum.Inherit,
            _beat = normalizedBeat,
        };

        Texture2D? slashTex = NAeroBeastTheatreProps.LoadTex(NAeroTheatreStage.WaterSlashTexPath);
        if (slashTex != null)
        {
            vfx._slashA = new Sprite2D
            {
                Texture = slashTex,
                FlipH = flipLead,
                Scale = new Vector2(scaleMul, scaleMul),
            };
            vfx.AddChild(vfx._slashA);

            vfx._slashB = new Sprite2D
            {
                Texture = slashTex,
                FlipH = !flipLead,
                Scale = new Vector2(scaleMul * 1.10f, scaleMul * 1.10f),
                Visible = false,
            };
            vfx.AddChild(vfx._slashB);
        }

        Texture2D? bubbleTex = NAeroBeastTheatreProps.LoadTex(NAeroTheatreStage.SoapBubbleTexPath);
        for (int i = 0; i < vfx._bubbles.Length; i++)
        {
            float ang = -MathF.PI * 0.85f + i * (MathF.Tau / vfx._bubbles.Length) + (flipLead ? 0.25f : -0.18f);
            float spd = 165f + (i % 3) * 52f;
            vfx._bubbleVels[i] = new Vector2(MathF.Cos(ang) * spd, MathF.Sin(ang) * spd - 42f);
            if (bubbleTex == null)
                continue;

            var sp = new Sprite2D
            {
                Texture = bubbleTex,
                Scale = new Vector2(0.28f, 0.28f),
                Visible = false,
            };
            vfx.AddChild(sp);
            vfx._bubbles[i] = sp;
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
        float sign = _beat == 1 ? -1f : 1f;
        float climaxMul = _beat >= 2 ? 1.16f : (_beat == 1 ? 1.05f : 1.0f);

        // Beat A: sweeping primary crystal-water crescent slash
        if (_slashA != null && GodotObject.IsInstanceValid(_slashA))
        {
            float tA = Mathf.Clamp(p / 0.56f, 0f, 1f);
            float easeA = 1.0f - MathF.Pow(1.0f - tA, 2.5f);
            float aA = Mathf.SmoothStep(0f, 0.12f, tA) * (1.0f - Mathf.SmoothStep(0.54f, 1.0f, tA));
            bool wantVisA = aA > 0.01f;
            if (_slashA.Visible != wantVisA)
                _slashA.Visible = wantVisA;
            _slashA.Position = new Vector2(Mathf.Lerp(92f * sign, -82f * sign, easeA), Mathf.Lerp(-82f, 70f, easeA));
            _slashA.Rotation = Mathf.Lerp(-0.88f * sign, 0.64f * sign, easeA);
            float sc = Mathf.Lerp(0.72f, 1.24f, easeA) * climaxMul;
            _slashA.Scale = new Vector2(sc, sc);
            _slashA.Modulate = new Color(0.95f, 1.00f, 1.00f, aA * 0.96f);
        }

        // Beat B: staggered crisp counter-arc crystal-water crescent
        if (_slashB != null && GodotObject.IsInstanceValid(_slashB))
        {
            float tB = Mathf.Clamp((p - 0.14f) / 0.58f, 0f, 1f);
            float easeB = 1.0f - MathF.Pow(1.0f - tB, 2.5f);
            float aB = p >= 0.14f ? Mathf.SmoothStep(0f, 0.12f, tB) * (1.0f - Mathf.SmoothStep(0.56f, 1.0f, tB)) : 0f;
            bool wantVisB = aB > 0.01f;
            if (_slashB.Visible != wantVisB)
                _slashB.Visible = wantVisB;
            _slashB.Position = new Vector2(Mathf.Lerp(-94f * sign, 92f * sign, easeB), Mathf.Lerp(74f, -78f, easeB));
            _slashB.Rotation = Mathf.Lerp(1.05f * sign, -0.58f * sign, easeB);
            float sc = Mathf.Lerp(0.76f, 1.32f, easeB) * climaxMul;
            _slashB.Scale = new Vector2(sc, sc);
            _slashB.Modulate = new Color(0.96f, 1.00f, 0.98f, aB * 0.94f);
        }

        // Bursting buoyant iridescent soap bubbles!
        float bT = Mathf.Clamp((p - 0.10f) / 0.90f, 0f, 1f);
        float bEase = 1.0f - MathF.Pow(1.0f - bT, 2.2f);
        float bAlpha = bT > 0.01f ? Mathf.SmoothStep(0f, 0.12f, bT) * (1.0f - Mathf.SmoothStep(0.52f, 1.0f, bT)) : 0f;
        bool wantBubbleVis = bAlpha > 0.01f;
        for (int i = 0; i < _bubbles.Length; i++)
        {
            Sprite2D? sp = _bubbles[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            if (sp.Visible != wantBubbleVis)
                sp.Visible = wantBubbleVis;
            if (!wantBubbleVis)
                continue;

            Vector2 v = _bubbleVels[i];
            float sway = MathF.Sin(bT * 8.5f + i * 1.4f) * 10f;
            sp.Position = new Vector2(v.X * bEase + sway, v.Y * bEase - 24f * bT);
            sp.Rotation = (i % 2 == 0 ? 1f : -1f) * bT * 1.6f;
            float wob = 0.92f + 0.08f * MathF.Sin(bT * 11f + i);
            float sc = Mathf.Lerp(0.22f, 0.42f, bEase);
            sp.Scale = new Vector2(sc * wob, sc * (2.0f - wob));
            sp.Modulate = new Color(0.97f, 1.00f, 1.00f, bAlpha * 0.92f);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _currentP;
        float fadeOut = 1.0f - Mathf.SmoothStep(0.54f, 1.0f, p);
        if (fadeOut <= 0.005f)
            return;

        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        float sign = _beat == 0 ? 1f : -1f;
        float headA = 1.0f - MathF.Pow(1.0f - Mathf.Clamp(p / 0.34f, 0f, 1f), 2.8f);
        float tailA = Mathf.Clamp((p - 0.16f) / 0.72f, 0f, 1f);
        tailA *= tailA;
        AddAquaSlashArcBatched(canvasRid, new Vector2(34f * sign, 16f), 178f, -1.62f * sign, 0.88f * sign, tailA, headA, 1.0f, fadeOut);

        float rawB = Mathf.Clamp((p - 0.14f) / 0.34f, 0f, 1f);
        if (rawB > 0.02f)
        {
            float headB = 1.0f - MathF.Pow(1.0f - rawB, 2.8f);
            float tailB = Mathf.Clamp((p - 0.30f) / 0.64f, 0f, 1f);
            tailB *= tailB;
            AddAquaSlashArcBatched(canvasRid, new Vector2(-32f * sign, -14f), 192f, 1.54f * sign, -0.94f * sign, tailB, headB, 1.12f, fadeOut);
        }

        // Translucent iridescent bubble-ripple impact ring (strictly convex quads!)
        float ringEase = 1.0f - MathF.Pow(1.0f - p, 2.3f);
        float rOut = Mathf.Lerp(26f, 168f, ringEase);
        float rIn = MathF.Min(rOut - 5.0f, rOut * 0.86f);
        NAeroBeastTheatreProps.AddConvexAnnularRingBatched(
            _triBatch, canvasRid, Vector2.Zero, rOut, rIn, 0f, MathF.Tau, 28,
            NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroAqua, 0.22f * fadeOut),
            wobbleAmp: 5.0f, wobbleFreq: 6f, wobblePhase: p * 4.2f);

        // Sparkling water droplets & 4-point prism glints!
        const int dropCount = 14;
        float burstEase = 1.0f - MathF.Pow(1.0f - p, 2.2f);
        for (int i = 0; i < dropCount; i++)
        {
            float fi = i;
            float ang = -0.35f + (fi / dropCount - 0.5f) * 4.2f + MathF.Sin(fi * 2.5f) * 0.25f;
            float speed = 115f + (i % 4) * 46f;
            Vector2 dPos = new(MathF.Cos(ang) * speed * burstEase, MathF.Sin(ang) * speed * burstEase + p * p * 42f);
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));

            if (i % 3 == 0)
            {
                _triBatch.AddFourPointStar(
                    canvasRid, dPos, (8.5f + (i % 3) * 2.8f) * fadeOut, p * 4.2f + fi,
                    NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroCrystalWhite, 0.94f * fadeOut));
            }
            else
            {
                Color c = (i % 2 == 0) ? NAeroBeastTheatreProps.AeroAqua : NAeroBeastTheatreProps.AeroMint;
                NAeroBeastTheatreProps.AddCrystalDropletBatched(
                    _triBatch, canvasRid, dPos, dir, (15f + (i % 3) * 6.5f) * fadeOut, (3.8f + (i % 2) * 1.6f) * fadeOut,
                    NAeroBeastTheatreProps.WithAlpha(c, 0.86f * fadeOut));
            }
        }

        _triBatch.Flush(canvasRid);
    }

    private void AddAquaSlashArcBatched(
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

        // Soft translucent aqua/lime washes (alpha 0.16..0.24) + delicate tapered luminous polylines (width 1.8..4.2px)
        AddTaperedAquaRibbonBatched(canvasRid, center, radius, curStart, curEnd, 26f * scaleMul * fadeOut, NAeroBeastTheatreProps.AeroCerulean, 0.20f * fadeOut);
        AddTaperedAquaRibbonBatched(canvasRid, center, radius + 4f, curStart, curEnd, 14f * scaleMul * fadeOut, NAeroBeastTheatreProps.AeroAqua, 0.24f * fadeOut);
        AddShimmerStrandBatched(canvasRid, center, radius - 2f, curStart, curEnd, 3.8f * scaleMul * fadeOut + 0.8f, NAeroBeastTheatreProps.AeroCrystalWhite, 0.82f * fadeOut, 0.0f);
        AddShimmerStrandBatched(canvasRid, center, radius + 7f, curStart, curEnd, 2.2f * scaleMul * fadeOut + 0.6f, NAeroBeastTheatreProps.AeroLime, 0.70f * fadeOut, 1.4f);
        AddShimmerStrandBatched(canvasRid, center, radius - 8f, curStart, curEnd, 1.8f * scaleMul * fadeOut + 0.5f, NAeroBeastTheatreProps.AeroPearlRose, 0.62f * fadeOut, 2.6f);
    }

    private readonly Vector2[] _shimmerBuf = new Vector2[21];
    private readonly Vector2[] _aquaOuterBuf = new Vector2[19];
    private readonly Vector2[] _aquaInnerBuf = new Vector2[19];

    private void AddShimmerStrandBatched(Rid canvasRid, Vector2 center, float radius, float a0, float a1, float width, Color color, float alpha, float phaseOff)
    {
        if (width < 0.6f || alpha <= 0.005f)
            return;

        const int steps = 20;
        Vector2[] pts = _shimmerBuf;
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            float ang = Mathf.Lerp(a0, a1, u);
            float wob = MathF.Sin(u * 12f + phaseOff + _beat * 1.6f) * 3.0f;
            float r = MathF.Max(8f, radius + wob);
            pts[i] = center + new Vector2(MathF.Cos(ang) * r, MathF.Sin(ang) * r);
        }

        _triBatch.AddFeatheredPolyline(canvasRid, pts, steps + 1, width, NAeroBeastTheatreProps.WithAlpha(color, alpha));
    }

    private void AddTaperedAquaRibbonBatched(Rid canvasRid, Vector2 center, float radius, float a0, float a1, float maxWidth, Color color, float alpha)
    {
        if (maxWidth < 2.0f || alpha <= 0.005f)
            return;

        const int steps = 18;
        Vector2[] outerPts = _aquaOuterBuf;
        Vector2[] innerPts = _aquaInnerBuf;
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            float ang = Mathf.Lerp(a0, a1, u);
            float taper = MathF.Sin(u * MathF.PI);
            float halfW = MathF.Max(2.6f, maxWidth * 0.5f * (0.16f + 0.84f * MathF.Pow(taper, 0.72f)));
            float wob = MathF.Sin(u * 13f + _beat * 1.9f) * 3.2f;
            float rMid = MathF.Max(halfW + 6f, radius + wob);
            float rOut = rMid + halfW;
            float rIn = MathF.Min(rMid - halfW, rOut - 5.0f);
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            outerPts[i] = center + dir * rOut;
            innerPts[i] = center + dir * MathF.Max(1.5f, rIn);
        }

        Color fill = NAeroBeastTheatreProps.WithAlpha(color, alpha);
        _triBatch.AddQuadStrip(canvasRid, outerPts, innerPts, steps, fill);
    }
}

/// <summary>
/// Expanding radiant Vista/XMB aurora ribbon curls + glossy bubble halo pulse + rising iridescent
/// soap bubbles &amp; sparkling 4-point lens-flare glints (<see cref="NAeroBeastTheatreProps.PlayAuroraBloomVfx"/>)!
/// </summary>
public partial class NAeroAuroraBloomVfx : Node2D
{
    private const float DurationSec = 0.94f;

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 4096);
    private Sprite2D? _haloPulse;
    private readonly Sprite2D?[] _ribbons = new Sprite2D?[4];
    private readonly Sprite2D?[] _bubbles = new Sprite2D?[8];
    private readonly Vector2[] _bubbleVels = new Vector2[8];
    private readonly Vector2[] _bloomFilamentBuf = new Vector2[25];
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

    public static NAeroAuroraBloomVfx Create(Vector2 localPos)
    {
        var vfx = new NAeroAuroraBloomVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 4,
            ProcessMode = ProcessModeEnum.Inherit,
        };

        Texture2D? haloTex = NAeroBeastTheatreProps.LoadTex(NAeroTheatreStage.BubbleHaloTexPath);
        if (haloTex != null)
        {
            vfx._haloPulse = new Sprite2D
            {
                Texture = haloTex,
                Scale = new Vector2(0.45f, 0.45f),
            };
            vfx.AddChild(vfx._haloPulse);
        }

        Texture2D? ribbonTex = NAeroBeastTheatreProps.LoadTex(NAeroTheatreStage.AuroraRibbonTexPath);
        if (ribbonTex != null)
        {
            for (int i = 0; i < vfx._ribbons.Length; i++)
            {
                var sp = new Sprite2D
                {
                    Texture = ribbonTex,
                    FlipH = (i % 2) == 1,
                    Scale = new Vector2(0.42f, 0.42f),
                };
                vfx.AddChild(sp);
                vfx._ribbons[i] = sp;
            }
        }

        Texture2D? bubbleTex = NAeroBeastTheatreProps.LoadTex(NAeroTheatreStage.SoapBubbleTexPath);
        Texture2D? orbTex = NAeroBeastTheatreProps.LoadTex(NAeroTheatreStage.GlassOrbTexPath);
        for (int i = 0; i < vfx._bubbles.Length; i++)
        {
            float ang = i * (MathF.Tau / vfx._bubbles.Length) + (i % 3) * 0.16f;
            float speed = 185f + (i % 4) * 48f;
            vfx._bubbleVels[i] = new Vector2(MathF.Cos(ang) * speed, MathF.Sin(ang) * speed * 0.72f - 62f);

            Texture2D? tex = (i % 4 == 3 && orbTex != null) ? orbTex : bubbleTex;
            if (tex == null)
                continue;

            var sp = new Sprite2D
            {
                Texture = tex,
                Scale = new Vector2(0.32f, 0.32f),
            };
            vfx.AddChild(sp);
            vfx._bubbles[i] = sp;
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

        if (_haloPulse != null && GodotObject.IsInstanceValid(_haloPulse))
        {
            float sc = Mathf.Lerp(0.45f, 1.54f, ease);
            _haloPulse.Rotation = p * 1.15f;
            _haloPulse.Scale = new Vector2(sc, sc);
            _haloPulse.Modulate = new Color(0.96f, 1.00f, 1.00f, alpha * 0.90f);
        }

        for (int i = 0; i < _ribbons.Length; i++)
        {
            Sprite2D? sp = _ribbons[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            float ang = i * (MathF.Tau / _ribbons.Length) + 0.45f + p * 0.85f;
            float dist = Mathf.Lerp(42f, 208f, ease);
            sp.Position = new Vector2(MathF.Cos(ang) * dist, MathF.Sin(ang) * dist * 0.72f);
            sp.Rotation = ang + MathF.Sin(p * 4.5f + i) * 0.24f;
            float sc = Mathf.Lerp(0.36f, 0.72f, ease);
            sp.Scale = new Vector2(sc, sc * (0.90f + 0.10f * MathF.Sin(p * 6f + i)));
            sp.Modulate = new Color(0.96f, 1.00f, 1.00f, alpha * 0.88f);
        }

        for (int i = 0; i < _bubbles.Length; i++)
        {
            Sprite2D? sp = _bubbles[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            Vector2 v = _bubbleVels[i];
            float sway = MathF.Sin(p * 6.0f + i * 1.3f) * 14f;
            sp.Position = new Vector2(v.X * ease + sway, v.Y * ease - 22f * p);
            sp.Rotation = MathF.Sin(p * 3.2f + i) * 0.22f;
            float wob = 0.93f + 0.07f * MathF.Sin(p * 9f + i);
            float sc = Mathf.Lerp(0.24f, 0.44f, ease);
            sp.Scale = new Vector2(sc * wob, sc * (2.0f - wob));
            sp.Modulate = new Color(0.97f, 1.00f, 1.00f, alpha * 0.92f);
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

        // 1. Expanding soft translucent iridescent aqua/lime/pearl-rose convex bloom rings
        float outerR = Mathf.Lerp(42f, 294f, ease);
        float outerIn = MathF.Min(outerR - 5.0f, outerR * Mathf.Lerp(0.56f, 0.78f, ease));
        NAeroBeastTheatreProps.AddConvexAnnularRingBatched(
            _triBatch, canvasRid, Vector2.Zero, outerR, outerIn, 0f, MathF.Tau, 32,
            NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroAqua, 0.20f * a),
            wobbleAmp: 10f * (1.0f - 0.3f * p), wobbleFreq: 6f, wobblePhase: p * 3.0f);

        float midOut = outerR * 0.88f;
        float midIn = MathF.Min(midOut - 5.0f, midOut * 0.86f);
        NAeroBeastTheatreProps.AddConvexAnnularRingBatched(
            _triBatch, canvasRid, Vector2.Zero, midOut, midIn, p * 1.4f, p * 1.4f + MathF.Tau * 0.80f, 28,
            NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroLime, 0.18f * a),
            wobbleAmp: 6.5f, wobbleFreq: 4f, wobblePhase: -p * 2.4f);

        // 2. Delicate curved Vista aurora filament polylines (width 1.8..3.8px)
        for (int b = 0; b < 3; b++)
        {
            const int segs = 24;
            Vector2[] pts = _bloomFilamentBuf;
            float rScale = 0.78f + b * 0.11f;
            float aStart = p * (b % 2 == 0 ? 1.6f : -1.4f) + b * 1.25f;
            for (int k = 0; k <= segs; k++)
            {
                float ang = aStart + (k / (float)segs) * MathF.Tau * 0.76f;
                float rr = outerR * rScale + MathF.Sin(ang * 5f + p * 3.2f + b) * 6.5f;
                pts[k] = new Vector2(MathF.Cos(ang) * rr, MathF.Sin(ang) * rr);
            }

            Color col = b switch
            {
                0 => NAeroBeastTheatreProps.AeroCrystalWhite,
                1 => NAeroBeastTheatreProps.AeroAqua,
                _ => NAeroBeastTheatreProps.AeroPearlRose,
            };
            _triBatch.AddFeatheredPolyline(canvasRid, pts, segs + 1, (3.4f - b * 0.7f) * a + 0.8f, NAeroBeastTheatreProps.WithAlpha(col, 0.72f * a));
        }

        // 3. 16 sparkling 4-point lens-flare glints expanding with the aurora bloom!
        for (int i = 0; i < 16; i++)
        {
            float fi = i;
            float ang = fi * (MathF.Tau / 16f) + p * 1.15f;
            float dist = outerR * (0.72f + (i % 3) * 0.16f);
            Vector2 gp = new(MathF.Cos(ang) * dist, MathF.Sin(ang) * dist - p * 28f);
            Color gc = (i % 3 == 0) ? NAeroBeastTheatreProps.AeroCrystalWhite : (i % 3 == 1 ? NAeroBeastTheatreProps.AeroAqua : NAeroBeastTheatreProps.AeroLime);
            _triBatch.AddFourPointStar(canvasRid, gp, (8.5f + (i % 3) * 3.2f) * a, p * 4.2f + fi, NAeroBeastTheatreProps.WithAlpha(gc, 0.92f * a));
        }

        _triBatch.Flush(canvasRid);
    }
}

/// <summary>
/// Boss-to-Player sweeping iridescent aqua-lime-pearl aurora stream + darting school of glossy
/// tropical fish (<c>aero_tropical_fish.png</c>) + soap bubbles surging into a glowing crystal
/// bubble-halo impact burst (<c>aero_bubble_halo.png</c>) (<see cref="NAeroBeastTheatreProps.PlayTidalPrismVfx"/>)!
/// </summary>
public partial class NAeroTidalPrismVfx : Node2D
{
    private const float DurationSec = 0.94f;
    private const float ArrivalProgress = 0.22f;

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 4096);
    private Vector2 _from;
    private Vector2 _to;
    private Sprite2D? _haloImpact;
    private Sprite2D? _orbImpact;
    private readonly Sprite2D?[] _streamSchool = new Sprite2D?[8];
    private readonly bool[] _streamIsFish = new bool[8];
    private readonly Sprite2D?[] _burstSprites = new Sprite2D?[12];
    private readonly Vector2[] _burstVels = new Vector2[12];
    private readonly bool[] _burstIsFish = new bool[12];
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

    public static NAeroTidalPrismVfx Create(Vector2 fromLocal, Vector2 toLocal)
    {
        Vector2 delta = toLocal - fromLocal;
        if (delta.LengthSquared() < 16f)
        {
            toLocal = fromLocal + new Vector2(-500f, 75f);
            delta = toLocal - fromLocal;
        }
        Vector2 dir = delta.Normalized();

        var vfx = new NAeroTidalPrismVfx
        {
            Position = Vector2.Zero,
            ZAsRelative = true,
            ZIndex = 6,
            ProcessMode = ProcessModeEnum.Inherit,
            _from = fromLocal,
            _to = toLocal,
        };

        Texture2D? haloTex = NAeroBeastTheatreProps.LoadTex(NAeroTheatreStage.BubbleHaloTexPath);
        if (haloTex != null)
        {
            vfx._haloImpact = new Sprite2D
            {
                Texture = haloTex,
                Position = toLocal,
                Scale = new Vector2(0.48f, 0.48f),
                Visible = false,
            };
            vfx.AddChild(vfx._haloImpact);
        }

        Texture2D? orbTex = NAeroBeastTheatreProps.LoadTex(NAeroTheatreStage.GlassOrbTexPath);
        if (orbTex != null)
        {
            vfx._orbImpact = new Sprite2D
            {
                Texture = orbTex,
                Position = toLocal,
                Scale = new Vector2(0.45f, 0.45f),
                Visible = false,
            };
            vfx.AddChild(vfx._orbImpact);
        }

        // Darting school of glossy tropical fish & iridescent soap bubbles / aurora curls riding along the arched stream!
        string[] streamPaths =
        [
            NAeroTheatreStage.TropicalFishTexPath,
            NAeroTheatreStage.SoapBubbleTexPath,
            NAeroTheatreStage.TropicalFishTexPath,
            NAeroTheatreStage.AuroraRibbonTexPath,
            NAeroTheatreStage.TropicalFishTexPath,
            NAeroTheatreStage.SoapBubbleTexPath,
            NAeroTheatreStage.TropicalFishTexPath,
            NAeroTheatreStage.AuroraRibbonTexPath,
        ];
        for (int i = 0; i < vfx._streamSchool.Length; i++)
        {
            string sPath = streamPaths[i];
            vfx._streamIsFish[i] = sPath == NAeroTheatreStage.TropicalFishTexPath;
            Texture2D? sTex = NAeroBeastTheatreProps.LoadTex(sPath);
            if (sTex == null)
                continue;

            var sp = new Sprite2D
            {
                Texture = sTex,
                Position = fromLocal,
                Scale = new Vector2(0.42f, 0.42f),
                FlipH = vfx._streamIsFish[i] && delta.X < 0f,
                Visible = false,
            };
            vfx.AddChild(sp);
            vfx._streamSchool[i] = sp;
        }

        string[] burstPaths =
        [
            NAeroTheatreStage.SoapBubbleTexPath,
            NAeroTheatreStage.TropicalFishTexPath,
            NAeroTheatreStage.WaterSlashTexPath,
            NAeroTheatreStage.AuroraRibbonTexPath,
        ];
        for (int i = 0; i < vfx._burstSprites.Length; i++)
        {
            string path = burstPaths[i % burstPaths.Length];
            vfx._burstIsFish[i] = path == NAeroTheatreStage.TropicalFishTexPath;
            float ang = i * (MathF.Tau / vfx._burstSprites.Length) + (i % 3) * 0.14f;
            float spd = 210f + (i % 4) * 56f;
            vfx._burstVels[i] = new Vector2(MathF.Cos(ang) * spd, MathF.Sin(ang) * spd - 45f) + dir * 60f;

            Texture2D? tex = NAeroBeastTheatreProps.LoadTex(path);
            if (tex == null)
                continue;

            var sp = new Sprite2D
            {
                Texture = tex,
                Position = toLocal,
                Scale = new Vector2(0.40f, 0.40f),
                FlipH = vfx._burstIsFish[i] && vfx._burstVels[i].X < 0f,
                Visible = false,
            };
            vfx.AddChild(sp);
            vfx._burstSprites[i] = sp;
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
        if (_haloImpact != null && GodotObject.IsInstanceValid(_haloImpact))
        {
            if (_haloImpact.Visible != wantImpactVis)
                _haloImpact.Visible = wantImpactVis;
            if (wantImpactVis)
            {
                float sc = Mathf.Lerp(0.48f, 1.66f, iEase);
                _haloImpact.Position = _to;
                _haloImpact.Rotation = ip * 1.55f;
                _haloImpact.Scale = new Vector2(sc, sc);
                _haloImpact.Modulate = new Color(0.96f, 1.00f, 1.00f, iFade * 0.94f);
            }
        }

        if (_orbImpact != null && GodotObject.IsInstanceValid(_orbImpact))
        {
            if (_orbImpact.Visible != wantImpactVis)
                _orbImpact.Visible = wantImpactVis;
            if (wantImpactVis)
            {
                float sc = ip < 0.20f
                    ? Mathf.Lerp(0.28f, 0.62f, ip / 0.20f)
                    : Mathf.Lerp(0.62f, 0.42f, (ip - 0.20f) / 0.80f);
                _orbImpact.Position = _to;
                _orbImpact.Rotation = -ip * 0.85f;
                _orbImpact.Scale = new Vector2(sc, sc);
                _orbImpact.Modulate = new Color(0.96f, 1.00f, 1.00f, iFade * 0.78f);
            }
        }

        // Animate darting school of tropical fish, soap bubbles & aurora ribbons surging along the arched stream!
        Vector2 streamMid = (_from + _to) * 0.5f + new Vector2(0f, -142f);
        float sHead = 1.0f - MathF.Pow(1.0f - Mathf.Clamp(p / ArrivalProgress, 0f, 1f), 2.7f);
        float sTail = Mathf.Clamp((p - 0.24f) / 0.68f, 0f, 1f);
        sTail *= sTail;
        float sFade = 1.0f - Mathf.SmoothStep(0.56f, 1.0f, p);
        for (int i = 0; i < _streamSchool.Length; i++)
        {
            Sprite2D? scSp = _streamSchool[i];
            if (scSp == null || !GodotObject.IsInstanceValid(scSp))
                continue;

            float frac = (i + 0.5f) / _streamSchool.Length;
            float u = Mathf.Lerp(sTail, sHead, frac);
            bool vis = sHead - sTail > 0.05f && sFade > 0.01f && u > 0.02f && u < 0.98f;
            if (scSp.Visible != vis)
                scSp.Visible = vis;
            if (!vis)
                continue;

            float omt = 1.0f - u;
            Vector2 pos = omt * omt * _from + 2f * omt * u * streamMid + u * u * _to;
            Vector2 tan = (2f * omt * (streamMid - _from) + 2f * u * (_to - streamMid)).Normalized();
            float lateral = MathF.Sin(u * 12f - p * 11f + i * 1.45f) * 28f;
            scSp.Position = pos + new Vector2(-tan.Y, tan.X) * lateral;

            if (_streamIsFish[i])
            {
                bool goingLeft = tan.X < 0f;
                scSp.FlipH = goingLeft;
                float swimAng = goingLeft ? MathF.Atan2(-tan.Y, -tan.X) : MathF.Atan2(tan.Y, tan.X);
                scSp.Rotation = swimAng + MathF.Sin(p * 14f + i) * 0.12f;
                float flex = 0.90f + 0.10f * MathF.Sin(p * 18f + i * 1.7f);
                float sz = 0.36f + 0.18f * MathF.Sin(frac * MathF.PI);
                scSp.Scale = new Vector2(sz, sz * flex);
            }
            else
            {
                scSp.Rotation = (i % 2 == 0 ? 1f : -1f) * (u * 1.4f + p * 2.2f);
                float sz = 0.32f + 0.20f * MathF.Sin(frac * MathF.PI);
                scSp.Scale = new Vector2(sz, sz);
            }

            scSp.Modulate = new Color(0.97f, 1.00f, 1.00f, sFade * 0.92f);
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
            sp.Position = _to + new Vector2(v.X * iEase, v.Y * iEase + 64f * ip * ip);
            sp.Rotation = _burstIsFish[i]
                ? MathF.Sin(ip * 9.5f + i) * 0.16f
                : (i % 2 == 0 ? 1f : -1f) * ip * 2.8f;
            float sc = Mathf.Lerp(0.28f, 0.50f, iEase);
            float flex = _burstIsFish[i] ? (0.88f + 0.12f * MathF.Sin(ip * 14f + i)) : 1.0f;
            sp.Scale = new Vector2(sc, sc * flex);
            sp.Modulate = new Color(0.97f, 1.00f, 1.00f, iFade * 0.92f);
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

        // 1. Boss-to-Player sweeping iridescent aqua-lime-pearl aurora stream (soft translucent convex washes + luminous filaments!)
        Vector2 mid = (_from + _to) * 0.5f + new Vector2(0f, -142f);
        float headU = Mathf.Clamp(p / ArrivalProgress, 0f, 1f);
        float headEase = 1.0f - MathF.Pow(1.0f - headU, 2.7f);
        float tailU = Mathf.Clamp((p - 0.24f) / 0.68f, 0f, 1f);
        float tailEase = tailU * tailU;

        if (headEase - tailEase > 0.02f)
        {
            // Soft translucent layered aurora washes (alpha 0.15..0.26, NEVER opaque blocks!)
            AddAuroraStreamRibbonBatched(canvasRid, _from, mid, _to, tailEase, headEase, 82f * fadeOut, 0f, NAeroBeastTheatreProps.AeroCerulean, 0.18f * fadeOut, p);
            AddAuroraStreamRibbonBatched(canvasRid, _from, mid, _to, tailEase, headEase, 48f * fadeOut, -8f, NAeroBeastTheatreProps.AeroAqua, 0.24f * fadeOut, p + 0.18f);
            AddAuroraStreamRibbonBatched(canvasRid, _from, mid, _to, tailEase, headEase, 34f * fadeOut, 10f, NAeroBeastTheatreProps.AeroLime, 0.20f * fadeOut, p + 0.42f);
            AddAuroraStreamRibbonBatched(canvasRid, _from, mid, _to, tailEase, headEase, 22f * fadeOut, -4f, NAeroBeastTheatreProps.AeroPearlRose, 0.18f * fadeOut, p + 0.66f);

            // 7 delicate shimmering Vista/XMB aurora filaments undulating gracefully along the stream!
            AddAuroraFilamentStrandBatched(canvasRid, _from, mid, _to, tailEase, headEase, -18f, 4.4f * fadeOut + 0.8f, NAeroBeastTheatreProps.AeroCrystalWhite, 0.86f * fadeOut, p);
            AddAuroraFilamentStrandBatched(canvasRid, _from, mid, _to, tailEase, headEase, -5f, 3.6f * fadeOut + 0.7f, NAeroBeastTheatreProps.AeroAqua, 0.80f * fadeOut, p + 0.20f);
            AddAuroraFilamentStrandBatched(canvasRid, _from, mid, _to, tailEase, headEase, 14f, 3.2f * fadeOut + 0.7f, NAeroBeastTheatreProps.AeroLime, 0.76f * fadeOut, p + 0.44f);
            AddAuroraFilamentStrandBatched(canvasRid, _from, mid, _to, tailEase, headEase, -12f, 2.6f * fadeOut + 0.6f, NAeroBeastTheatreProps.AeroMint, 0.78f * fadeOut, p + 0.34f);
            AddAuroraFilamentStrandBatched(canvasRid, _from, mid, _to, tailEase, headEase, 6f, 2.2f * fadeOut + 0.5f, NAeroBeastTheatreProps.AeroCrystalWhite, 0.76f * fadeOut, p + 0.60f);
            AddAuroraFilamentStrandBatched(canvasRid, _from, mid, _to, tailEase, headEase, 20f, 2.0f * fadeOut + 0.5f, NAeroBeastTheatreProps.AeroPearlRose, 0.72f * fadeOut, p + 0.76f);
            AddAuroraFilamentStrandBatched(canvasRid, _from, mid, _to, tailEase, headEase, -24f, 1.8f * fadeOut + 0.4f, NAeroBeastTheatreProps.AeroAqua, 0.62f * fadeOut, p + 0.90f);
        }

        // 2. Glowing crystal bubble-halo impact detonation at _to (p >= ArrivalProgress)
        if (p >= ArrivalProgress)
        {
            float ip = Mathf.Clamp((p - ArrivalProgress) / (1.0f - ArrivalProgress), 0f, 1f);
            float iEase = 1.0f - MathF.Pow(1.0f - ip, 2.5f);
            float iFade = 1.0f - Mathf.SmoothStep(0.48f, 1.0f, ip);

            if (iFade > 0.01f)
            {
                float outerR = Mathf.Lerp(36f, 248f, iEase);
                float outerIn = MathF.Min(outerR - 6.0f, outerR * 0.80f);
                NAeroBeastTheatreProps.AddConvexAnnularRingBatched(
                    _triBatch, canvasRid, _to, outerR, outerIn, 0f, MathF.Tau, 32,
                    NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroAqua, 0.22f * iFade),
                    wobbleAmp: 10f, wobbleFreq: 6f, wobblePhase: ip * 4.2f);

                float midR = outerR * 0.86f;
                float midIn = MathF.Min(midR - 5.0f, midR * 0.86f);
                NAeroBeastTheatreProps.AddConvexAnnularRingBatched(
                    _triBatch, canvasRid, _to, midR, midIn, ip * 2.0f, ip * 2.0f + MathF.Tau * 0.82f, 28,
                    NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroLime, 0.20f * iFade),
                    wobbleAmp: 6.5f, wobbleFreq: 5f, wobblePhase: -ip * 3.6f);

                // 3 slender iridescent glossy bubble-meniscus impact arcs
                for (int b = 0; b < 3; b++)
                {
                    const int segs = 24;
                    Vector2[] aPts = _impactArcBuf;
                    float ar = outerR * (0.86f + b * 0.07f);
                    float a0 = ip * (b % 2 == 0 ? 1.8f : -1.5f) + b * 1.4f;
                    for (int k = 0; k <= segs; k++)
                    {
                        float ang = a0 + (k / (float)segs) * MathF.Tau * 0.76f;
                        float rr = ar + MathF.Sin(ang * 6f + b) * 5.5f;
                        aPts[k] = _to + new Vector2(MathF.Cos(ang) * rr, MathF.Sin(ang) * rr);
                    }

                    Color c = b == 0 ? NAeroBeastTheatreProps.AeroCrystalWhite : (b == 1 ? NAeroBeastTheatreProps.AeroAqua : NAeroBeastTheatreProps.AeroPearlRose);
                    _triBatch.AddFeatheredPolyline(canvasRid, aPts, segs + 1, (3.4f - b * 0.6f) * iFade + 0.8f, NAeroBeastTheatreProps.WithAlpha(c, 0.74f * iFade));
                }

                // 18 sparkling water droplets & 4-point star lens glints bursting outward
                for (int i = 0; i < 18; i++)
                {
                    float fi = i;
                    float ang = fi * (MathF.Tau / 18f) + MathF.Sin(fi * 2.1f) * 0.22f;
                    float dist = (108f + (i % 4) * 56f) * iEase;
                    Vector2 dPos = _to + new Vector2(MathF.Cos(ang) * dist, MathF.Sin(ang) * dist + ip * ip * 48f);
                    Vector2 dDir = new(MathF.Cos(ang), MathF.Sin(ang));

                    if (i % 3 == 0)
                    {
                        _triBatch.AddFourPointStar(
                            canvasRid, dPos, (10.0f + (i % 3) * 3.2f) * iFade, ip * 5.0f + fi,
                            NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroCrystalWhite, 0.94f * iFade));
                    }
                    else
                    {
                        Color col = (i % 4 == 1) ? NAeroBeastTheatreProps.AeroLime : (i % 4 == 2 ? NAeroBeastTheatreProps.AeroAqua : NAeroBeastTheatreProps.AeroPearlRose);
                        NAeroBeastTheatreProps.AddCrystalDropletBatched(
                            _triBatch, canvasRid, dPos, dDir, (17f + (i % 3) * 6.5f) * iFade, (4.2f + (i % 2) * 1.8f) * iFade,
                            NAeroBeastTheatreProps.WithAlpha(col, 0.88f * iFade));
                    }
                }
            }
        }

        _triBatch.Flush(canvasRid);
    }

    private readonly Vector2[] _impactArcBuf = new Vector2[25];
    private readonly Vector2[] _streamTopBuf = new Vector2[25];
    private readonly Vector2[] _streamBotBuf = new Vector2[25];
    private readonly Vector2[] _filamentStrandBuf = new Vector2[27];

    private void AddAuroraStreamRibbonBatched(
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
        Vector2[] topPts = _streamTopBuf;
        Vector2[] botPts = _streamBotBuf;
        for (int i = 0; i <= steps; i++)
        {
            float s = i / (float)steps;
            float u = Mathf.Lerp(u0, u1, s);
            float omt = 1.0f - u;
            Vector2 pos = omt * omt * p0 + 2.0f * omt * u * p1 + u * u * p2;
            Vector2 tan = (2.0f * omt * (p1 - p0) + 2.0f * u * (p2 - p1)).Normalized();
            Vector2 norm = new(-tan.Y, tan.X);

            float wave = MathF.Sin(u * 14f - phase * 12f) * 15f;
            float env = MathF.Sin(s * MathF.PI);
            float halfW = MathF.Max(2.6f, maxWidth * 0.5f * (0.18f + 0.82f * MathF.Pow(env, 0.65f)));
            Vector2 center = pos + norm * (normalBias + wave);

            topPts[i] = center + norm * halfW;
            botPts[i] = center - norm * halfW;
        }

        Color fill = NAeroBeastTheatreProps.WithAlpha(color, alpha);
        _triBatch.AddQuadStrip(canvasRid, topPts, botPts, steps, fill);
    }

    private void AddAuroraFilamentStrandBatched(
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
        Vector2[] pts = _filamentStrandBuf;
        for (int i = 0; i <= steps; i++)
        {
            float s = i / (float)steps;
            float u = Mathf.Lerp(u0, u1, s);
            float omt = 1.0f - u;
            Vector2 pos = omt * omt * p0 + 2.0f * omt * u * p1 + u * u * p2;
            Vector2 tan = (2.0f * omt * (p1 - p0) + 2.0f * u * (p2 - p1)).Normalized();
            Vector2 norm = new(-tan.Y, tan.X);
            float wave = MathF.Sin(u * 15f - phase * 11f) * 16f + MathF.Cos(u * 27f + phase * 7f) * 4.5f;
            float env = MathF.Sin(s * MathF.PI);
            pts[i] = pos + norm * (normalBias * (0.35f + 0.65f * env) + wave * (0.45f + 0.55f * env));
        }

        _triBatch.AddFeatheredPolyline(canvasRid, pts, steps + 1, width, NAeroBeastTheatreProps.WithAlpha(color, alpha));
    }
}

/// <summary>
/// Snappy 0.38s 60 FPS Frutiger Aero hurt reaction: liquid-crystal droplet &amp; popping iridescent
/// soap-bubble recoil splash radiating from the Boss when damaged (<see cref="NAeroBeastTheatreProps.PlayHurtBubbleSplashVfx"/>)!
/// </summary>
public partial class NAeroHurtBubbleSplashVfx : Node2D
{
    private const float DurationSec = 0.38f;

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 4096);
    private readonly Sprite2D?[] _bubbles = new Sprite2D?[8];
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

    public static NAeroHurtBubbleSplashVfx Create(Vector2 localPos)
    {
        var vfx = new NAeroHurtBubbleSplashVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 5,
            ProcessMode = ProcessModeEnum.Inherit,
        };

        string[] paths =
        [
            NAeroTheatreStage.SoapBubbleTexPath,
            NAeroTheatreStage.WaterSlashTexPath,
            NAeroTheatreStage.SoapBubbleTexPath,
            NAeroTheatreStage.SoapBubbleTexPath,
        ];
        for (int i = 0; i < vfx._bubbles.Length; i++)
        {
            float ang = i * (MathF.Tau / vfx._bubbles.Length) + (i % 3) * 0.18f;
            float speed = 190f + (i % 3) * 52f;
            vfx._vels[i] = new Vector2(MathF.Cos(ang) * speed, MathF.Sin(ang) * speed * 0.84f - 36f);

            Texture2D? tex = NAeroBeastTheatreProps.LoadTex(paths[i % paths.Length]);
            if (tex == null)
                continue;

            float sc = (i % 4 == 1) ? 0.34f : 0.28f;
            var sp = new Sprite2D
            {
                Texture = tex,
                Scale = new Vector2(sc, sc),
            };
            vfx.AddChild(sp);
            vfx._bubbles[i] = sp;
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
        float ease = 1.0f - MathF.Pow(1.0f - p, 2.4f);
        float alpha = 1.0f - Mathf.SmoothStep(0.42f, 1.0f, p);

        for (int i = 0; i < _bubbles.Length; i++)
        {
            Sprite2D? sp = _bubbles[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            Vector2 v = _vels[i];
            sp.Position = new Vector2(v.X * ease, v.Y * ease + 56f * p * p);
            sp.Rotation = (i % 2 == 0 ? 1f : -1f) * p * (2.4f + (i % 3) * 0.5f);
            float baseSc = (i % 4 == 1) ? 0.34f : 0.28f;
            float sc = baseSc * Mathf.Lerp(0.74f, 1.16f, ease);
            sp.Scale = new Vector2(sc, sc);
            sp.Modulate = new Color(0.96f, 1.00f, 1.00f, alpha * 0.92f);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _currentP;
        float alpha = 1.0f - Mathf.SmoothStep(0.36f, 0.98f, p);
        if (alpha <= 0.008f)
            return;

        float ease = 1.0f - MathF.Pow(1.0f - p, 2.4f);
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        // 1. Snappy translucent soap-bubble & crystal-water recoil shockwave (strictly convex quads!)
        float rOut = Mathf.Lerp(24f, 138f, ease);
        float rIn = MathF.Min(rOut - 5.0f, rOut * 0.80f);
        NAeroBeastTheatreProps.AddConvexAnnularRingBatched(
            _triBatch, canvasRid, Vector2.Zero, rOut, rIn, 0f, MathF.Tau, 24,
            NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroAqua, 0.24f * alpha),
            wobbleAmp: 7.0f, wobbleFreq: 6f, wobblePhase: p * 4.5f);

        _triBatch.AddFeatheredEllipticalArc(
            canvasRid, Vector2.Zero, rOut * 0.92f, 1.0f, 0f, MathF.Tau, 28,
            NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroCrystalWhite, 0.78f * alpha),
            2.6f * alpha + 0.8f);
        _triBatch.AddFeatheredEllipticalArc(
            canvasRid, Vector2.Zero, rOut * 0.74f, 1.0f, p * 1.8f, p * 1.8f + MathF.Tau * 0.75f, 22,
            NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroPearlRose, 0.68f * alpha),
            2.0f * alpha + 0.6f);

        // 2. 14 radiating crystal water teardrops & sparkling 4-point prism glints
        const int dropCount = 14;
        for (int i = 0; i < dropCount; i++)
        {
            float fi = i;
            float ang = fi * (MathF.Tau / dropCount) + 0.18f * MathF.Sin(fi * 3.1f);
            float dist = (96f + (i % 4) * 44f) * ease;
            Vector2 dPos = new(MathF.Cos(ang) * dist, MathF.Sin(ang) * dist + p * p * 44f);
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));

            if (i % 3 == 0)
            {
                _triBatch.AddFourPointStar(
                    canvasRid, dPos, (7.5f + (i % 3) * 2.4f) * alpha, p * 5.0f + fi,
                    NAeroBeastTheatreProps.WithAlpha(NAeroBeastTheatreProps.AeroCrystalWhite, 0.94f * alpha));
            }
            else
            {
                Color col = (i % 4 == 1) ? NAeroBeastTheatreProps.AeroMint : NAeroBeastTheatreProps.AeroCerulean;
                NAeroBeastTheatreProps.AddCrystalDropletBatched(
                    _triBatch, canvasRid, dPos, dir, (15f + (i % 3) * 6.0f) * alpha, (3.8f + (i % 2) * 1.6f) * alpha,
                    NAeroBeastTheatreProps.WithAlpha(col, 0.90f * alpha));
            }
        }

        _triBatch.Flush(canvasRid);
    }
}
