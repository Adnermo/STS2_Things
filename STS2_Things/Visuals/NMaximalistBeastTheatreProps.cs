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
/// Living 60 FPS Maximalist Gothic Stained-Glass × Illuminated Manuscript × Cathedral Pipe-Organ
/// Sovereign Whale-Song Sonic Resonance aura and combat VFX mounted on 想象之兽's <see cref="NCreature"/>
/// while in Maximalist Form:
///   - Persistent behind-body aura (<c>ZIndex = -1</c>): ONE softly translucent hollow Gothic stained-glass
///     rose-window halo (<c>maximalist_rose_halo.png</c>, alpha ~0.46..0.56) framed by precision-engraved
///     burnished-gold astrolabe compass rings, graduated radial degree ticks, rotating octagram geometry,
///     4 tiny jewel orbital beads, and 2 wide-orbiting gossamer butterflies — keeping the gilded whale
///     silhouette 100% razor-sharp!
///   - <see cref="PlaySonicPulseVfx"/> / <see cref="PlayGildedSlashVfx"/>: twin low-frequency whale-song
///     harmonic sonic pulses firing cleanly from the roaring open alchemy-vortex mouth to the player with
///     perspective-tilted elliptical wavefronts, chromatic prism dispersion crescents, harmonic sine
///     filigree strands, and a hollow Gothic stained-glass chime ring at impact.
///   - <see cref="PlayHoardBloomVfx"/>: behind-body (<c>ZIndex = -1</c>) precision-engraved golden astrolabe
///     &amp; cymatic harmonic chord mandala with 8 sunlit cathedral rays and rising harmonic sparks (zero
///     opaque stickers occluding the whale!).
///   - <see cref="PlayOrganSonicCannonVfx"/> / <see cref="PlayKaleidoscopeFinaleVfx"/>: two-phase ultimate
///     (<c>1.24s</c>): Phase A (<c>0.00..0.30</c>) Throat-Vortex Vacuum Inhale Charge drawing golden light
///     filaments &amp; prism motes sharply into the whale's open jaws, erupting at <c>0.30</c> into Phase B
///     (<c>0.30..1.00</c>) Full-Corridor Cathedral Pipe-Organ Harmonic Resonance Beam + 3 counter-phased
///     standing-wave sine chords + 7 perspective cymatic sound rings + hollow stained-glass prism impact!
///   - <see cref="PlayHurtJewelShatterVfx"/>: crisp 0.42s faceted stained-glass shard scatter + fine
///     gold-leaf dust + delicate acoustic glass-chime ring.
/// </summary>
[GlobalClass]
public partial class NMaximalistBeastTheatreProps : Node2D
{
    public const string NodeName = "MaximalistBeastTheatreProps";

    internal static readonly Color BurnishedGold = new(0.95f, 0.78f, 0.39f, 1.0f);
    internal static readonly Color AntiqueGold = new(0.90f, 0.75f, 0.41f, 1.0f);   // #E6BE68 painterly antique burnished gold
    internal static readonly Color MoltenAmber = new(0.96f, 0.75f, 0.32f, 1.0f);   // #F4BE52 warm molten mid-halo
    internal static readonly Color AntiqueBrass = new(0.84f, 0.60f, 0.22f, 1.0f);
    internal static readonly Color GildedIvory = new(1.00f, 0.96f, 0.80f, 1.0f);   // #FFF5CC luminous pale-ivory-gold core
    internal static readonly Color RubyCrimson = new(0.88f, 0.16f, 0.34f, 1.0f);
    internal static readonly Color EmeraldGlass = new(0.14f, 0.78f, 0.56f, 1.0f);
    internal static readonly Color SapphireGlass = new(0.22f, 0.48f, 0.96f, 1.0f);
    internal static readonly Color AmethystGlass = new(0.68f, 0.24f, 0.88f, 1.0f);
    internal static readonly Color LeadCame = new(0.10f, 0.08f, 0.13f, 1.0f);

    private Sprite2D? _roseHalo;
    private readonly Sprite2D?[] _orbitButterflies = new Sprite2D?[2];

    private float _elapsed;
    private float _visibilityAlpha;
    private float _targetWeight = 1.0f;
    private float? _morphRevealOverride;
    private bool _active;
    private float? _deterministicTime;
    private float _pulseEnergy;
    private float _spinOffset;
    private float _hurtRecoil;
    private int _slashParity;
    private float _lastSlashElapsed = -10f;
    private float _redrawAccum;
    private bool _lastLowPerf;
    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(768, 2560);
    private readonly Vector2[] _majorTickPts = new Vector2[16];
    private readonly Vector2[] _minorTickPts = new Vector2[32];

    public bool IsMaximalistAuraActive => _active;

    public static NMaximalistBeastTheatreProps? EnsureAttached(NCreature? creatureNode)
    {
        if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode))
            return null;

        NMaximalistBeastTheatreProps? existing = creatureNode.GetNodeOrNull<NMaximalistBeastTheatreProps>(NodeName);
        if (existing != null && GodotObject.IsInstanceValid(existing))
            return existing;

        existing = new NMaximalistBeastTheatreProps
        {
            Name = NodeName,
            Position = new Vector2(14f, -332f),
            ZIndex = -1,
            Visible = false,
            _active = false,
            _visibilityAlpha = 0f,
            _targetWeight = 0f,
        };
        creatureNode.AddChild(existing);
        creatureNode.MoveChild(existing, 0);
        return existing;
    }

    public static NMaximalistBeastTheatreProps? Find(NCreature? creatureNode)
    {
        if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode))
            return null;

        NMaximalistBeastTheatreProps? existing = creatureNode.GetNodeOrNull<NMaximalistBeastTheatreProps>(NodeName);
        return existing != null && GodotObject.IsInstanceValid(existing) ? existing : null;
    }

    public static void SetActive(NCreature? creatureNode, bool active, float weight = 1f)
    {
        if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode))
            return;

        NMaximalistBeastTheatreProps? existing = Find(creatureNode);
        if (existing == null)
        {
            if (!active)
                return;

            existing = EnsureAttached(creatureNode);
            if (existing == null)
                return;
        }

        existing.SetAuraActive(active, weight);
    }

    public static NMaximalistBeastTheatreProps? SyncOnCreature(NCreature? creatureNode, bool active, float strength01 = 1.0f)
    {
        if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode))
            return null;

        SetActive(creatureNode, active, strength01);
        return Find(creatureNode);
    }

    public static NMaximalistBeastTheatreProps? AttachOnVisualHost(Node2D host, Vector2 localCenter, bool active = true)
    {
        if (!GodotObject.IsInstanceValid(host))
            return null;

        NMaximalistBeastTheatreProps? existing = host.GetNodeOrNull<NMaximalistBeastTheatreProps>(NodeName);
        if (existing == null || !GodotObject.IsInstanceValid(existing))
        {
            existing = new NMaximalistBeastTheatreProps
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

    private void SetVisibleIfChanged(bool wantVisible)
    {
        if (Visible != wantVisible)
            Visible = wantVisible;
    }

    private bool ShouldSleep()
    {
        if (_deterministicTime.HasValue)
            return true;

        float target = _morphRevealOverride ?? (_active ? _targetWeight : 0f);
        return target <= 0.001f &&
               _visibilityAlpha <= 0.001f &&
               _pulseEnergy <= 0.001f &&
               _hurtRecoil <= 0.001f;
    }

    private void UpdateProcessingState()
    {
        bool shouldRun = !ShouldSleep();
        if (IsProcessing() != shouldRun)
            SetProcess(shouldRun);
    }

    public override void _Ready()
    {
        _lastLowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        _redrawAccum = NRealismTheatreStage.LowPerfRedrawInterval;
        BuildSprites();
        if (Visible)
            ApplyPose(_deterministicTime ?? _elapsed);
        UpdateProcessingState();
    }

    private void BuildSprites()
    {
        // ONE refined, softly translucent hollow Gothic rose-window halo behind the whale
        _roseHalo = CreateSprite(NMaximalistTheatreStage.RoseHaloTexPath, Vector2.Zero, new Vector2(1.08f, 1.08f), 0.50f);

        // Just 2 small gossamer butterflies orbiting wide outside the whale's gilded silhouette
        for (int i = 0; i < _orbitButterflies.Length; i++)
        {
            _orbitButterflies[i] = CreateSprite(
                NMaximalistTheatreStage.ButterflyTexPath,
                Vector2.Zero,
                new Vector2(0.29f, 0.29f),
                0.76f);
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
            Modulate = new Color(1.00f, 0.96f, 0.88f, alpha),
        };
        AddChild(sprite);
        return sprite;
    }

    public void SetMaximalistWeight(float weight)
    {
        float clamped = Mathf.Clamp(weight, 0f, 1f);
        SetAuraActive(clamped > 0.01f, clamped);
    }

    public void SetAuraActive(bool active, float strength01 = 1.0f)
    {
        _active = active;
        _targetWeight = active ? Mathf.Clamp(strength01, 0f, 1f) : 0f;
        _redrawAccum = NRealismTheatreStage.LowPerfRedrawInterval;
        if (_morphRevealOverride.HasValue)
        {
            ApplyMorphRevealState(_morphRevealOverride.Value);
            return;
        }

        if (_deterministicTime.HasValue)
        {
            _visibilityAlpha = _targetWeight;
            SetVisibleIfChanged(_visibilityAlpha > 0.01f);
            ApplyPose(_deterministicTime.Value);
            UpdateProcessingState();
            return;
        }

        if (active && _targetWeight > 0.01f)
            SetVisibleIfChanged(true);
        UpdateProcessingState();
    }

    public void TriggerPulse(float intensity = 1f, bool dramatic = false)
    {
        float boost = dramatic ? 1.24f : 1.0f;
        float clamped = Mathf.Clamp(intensity * boost, 0.1f, 1.65f);
        _pulseEnergy = Mathf.Clamp(Mathf.Max(_pulseEnergy, clamped), 0f, 1.65f);
        if (dramatic)
        {
            _spinOffset += 0.22f * Mathf.Clamp(intensity, 0.3f, 1.5f);
        }

        _redrawAccum = NRealismTheatreStage.LowPerfRedrawInterval;
        UpdateProcessingState();
        if (Visible)
        {
            ApplyPose(_deterministicTime ?? _elapsed);
        }
    }

    private void TriggerHurtRecoil(float intensity)
    {
        float clamped = Mathf.Clamp(intensity, 0.2f, 1.5f);
        _hurtRecoil = Mathf.Clamp(Mathf.Max(_hurtRecoil, clamped), 0f, 1.5f);
        _pulseEnergy = Mathf.Clamp(Mathf.Max(_pulseEnergy, clamped * 0.88f), 0f, 1.65f);
        _redrawAccum = NRealismTheatreStage.LowPerfRedrawInterval;
        UpdateProcessingState();
        if (Visible)
        {
            ApplyPose(_deterministicTime ?? _elapsed);
        }
    }

    public void SetMorphReveal(float? reveal01)
    {
        _morphRevealOverride = reveal01.HasValue ? Mathf.Clamp(reveal01.Value, 0f, 1f) : null;
        _redrawAccum = NRealismTheatreStage.LowPerfRedrawInterval;
        if (_morphRevealOverride.HasValue)
        {
            ApplyMorphRevealState(_morphRevealOverride.Value);
        }
        else
        {
            _visibilityAlpha = _active ? _targetWeight : 0f;
            SetVisibleIfChanged(_visibilityAlpha > 0.01f);
            ApplyPose(_deterministicTime ?? _elapsed);
            UpdateProcessingState();
        }
    }

    private void ApplyMorphRevealState(float reveal01)
    {
        _visibilityAlpha = reveal01;
        SetVisibleIfChanged(reveal01 > 0.01f);
        ApplyPose(_deterministicTime ?? _elapsed);
        UpdateProcessingState();
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTime = timeSeconds;
        _redrawAccum = NRealismTheatreStage.LowPerfRedrawInterval;
        if (timeSeconds.HasValue)
        {
            _visibilityAlpha = _morphRevealOverride ?? (_active ? _targetWeight : 0f);
            SetVisibleIfChanged(_visibilityAlpha > 0.01f);
            ApplyPose(timeSeconds.Value);
        }
        UpdateProcessingState();
    }

    /// <summary>
    /// Fires a low-frequency whale-song harmonic sonic pulse cleanly from the roaring whale's
    /// open alchemy-vortex mouth to <paramref name="targetGlobalPos"/>.
    /// </summary>
    public void PlaySonicPulseVfx(Vector2 targetGlobalPos, int beat = 0)
    {
        NCreature? bossNode = GetParent() as NCreature;
        int normalizedBeat = beat & 1;
        TriggerPulse(normalizedBeat == 0 ? 0.96f : 1.24f, dramatic: normalizedBeat != 0);

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (container == null)
            return;

        Vector2 fromGlobal = NStarryBeastVfx.ResolveMouthOriginGlobal(bossNode);
        Vector2 resolvedTarget = targetGlobalPos.LengthSquared() > 1f
            ? targetGlobalPos
            : NStarryBeastVfx.ResolveTargetCenter(bossNode, ResolvePrimaryPlayerNode());

        Vector2 fromLocal = NStarryBeastVfx.ToContainerLocal(container, fromGlobal);
        Vector2 toLocal = NStarryBeastVfx.ToContainerLocal(container, resolvedTarget);
        var vfx = NMaximalistGildedSlashVfx.Create(fromLocal, toLocal, normalizedBeat);
        vfx.BindSourceBoss(bossNode);
        container.AddChild(vfx);

        NGame.Instance?.ScreenShake(
            normalizedBeat == 0 ? ShakeStrength.Weak : ShakeStrength.Medium,
            ShakeDuration.Short);
    }

    /// <summary>
    /// Compatibility entrypoint for Move 1 (<c>GILDED_MENAGERIE_MOVE</c>); forwards cleanly to
    /// <see cref="PlaySonicPulseVfx"/> with alternating 2-beat cadence.
    /// </summary>
    public void PlayGildedSlashVfx()
    {
        NCreature? bossNode = GetParent() as NCreature;
        NCreature? targetNode = ResolvePrimaryPlayerNode();
        Vector2 targetGlobal = NStarryBeastVfx.ResolveTargetCenter(bossNode, targetNode);

        float now = _deterministicTime ?? _elapsed;
        int beat = (now - _lastSlashElapsed < 1.25f) ? ((_slashParity + 1) & 1) : 0;
        _slashParity = beat;
        _lastSlashElapsed = now;

        PlaySonicPulseVfx(targetGlobal, beat);
    }

    /// <summary>
    /// Emits a strictly behind-body (<c>ZAsRelative = true, ZIndex = -1</c> on the Boss creature)
    /// precision-engraved golden astrolabe &amp; cymatic harmonic chord mandala framing the whale
    /// without occluding its silhouette.
    /// </summary>
    public void PlayHoardBloomVfx()
    {
        NCreature? bossNode = GetParent() as NCreature;
        TriggerPulse(1.22f, dramatic: true);

        Vector2 originGlobal = NStarryBeastVfx.ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(10f, -315f));
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode) && bossNode.IsInsideTree())
        {
            Vector2 localOnBoss = NStarryBeastVfx.ToContainerLocal(bossNode, originGlobal);
            var vfx = NMaximalistHoardBloomVfx.Create(localOnBoss);
            bossNode.AddChild(vfx);
            bossNode.MoveChild(vfx, 0);
            return;
        }

        Control? backContainer = NCombatRoom.Instance?.BackCombatVfxContainer;
        if (backContainer != null && GodotObject.IsInstanceValid(backContainer) && backContainer.IsInsideTree())
        {
            Vector2 localOnBack = NStarryBeastVfx.ToContainerLocal(backContainer, originGlobal);
            var backVfx = NMaximalistHoardBloomVfx.Create(localOnBack);
            backContainer.AddChild(backVfx);
            return;
        }

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (container == null)
            return;

        Vector2 localPos = NStarryBeastVfx.ToContainerLocal(container, originGlobal);
        var fallbackVfx = NMaximalistHoardBloomVfx.Create(localPos);
        fallbackVfx.ZIndex = -2;
        container.AddChild(fallbackVfx);
    }

    /// <summary>
    /// Launches the two-phase ultimate (<c>1.24s</c>): Phase A (<c>0.00..0.30</c>) Throat-Vortex Vacuum
    /// Inhale Charge directly at the whale's roaring mouth -> Phase B (<c>0.30..1.00</c>) Full-Corridor
    /// Cathedral Pipe-Organ Harmonic Resonance Cannon piercing through <paramref name="targetGlobalPos"/>.
    /// </summary>
    public void PlayOrganSonicCannonVfx(Vector2 targetGlobalPos)
    {
        NCreature? bossNode = GetParent() as NCreature;
        TriggerPulse(1.48f, dramatic: true);

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (container == null)
            return;

        Vector2 fromGlobal = NStarryBeastVfx.ResolveMouthOriginGlobal(bossNode);
        Vector2 resolvedTarget = targetGlobalPos.LengthSquared() > 1f
            ? targetGlobalPos
            : NStarryBeastVfx.ResolveTargetCenter(bossNode, ResolvePrimaryPlayerNode());

        Vector2 fromLocal = NStarryBeastVfx.ToContainerLocal(container, fromGlobal);
        Vector2 toLocal = NStarryBeastVfx.ToContainerLocal(container, resolvedTarget);
        var cannon = NMaximalistKaleidoscopeFinaleVfx.Create(fromLocal, toLocal);
        cannon.BindSourceBoss(bossNode);
        container.AddChild(cannon);

        // Subtle vacuum-inhale shudder right on cast; full Strong camera shake fires when Phase B erupts!
        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
    }

    /// <summary>
    /// Compatibility entrypoint for Move 3 (<c>KALEIDOSCOPE_FINALE_MOVE</c>); forwards cleanly to
    /// <see cref="PlayOrganSonicCannonVfx"/>.
    /// </summary>
    public void PlayKaleidoscopeFinaleVfx(Vector2 targetGlobalPos) =>
        PlayOrganSonicCannonVfx(targetGlobalPos);

    /// <summary>
    /// Spawns a crisp 0.42s burst of faceted stained-glass shards, fine gold-leaf dust, and a delicate
    /// acoustic glass-chime ripple when the Beast takes damage in Maximalist form.
    /// </summary>
    public void PlayHurtJewelShatterVfx()
    {
        NCreature? bossNode = GetParent() as NCreature;
        TriggerHurtRecoil(1.05f);

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (container == null)
            return;

        Vector2 originGlobal = NStarryBeastVfx.ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(0f, -295f));
        Vector2 localPos = NStarryBeastVfx.ToContainerLocal(container, originGlobal);
        var shatter = NMaximalistHurtJewelShatterVfx.Create(localPos);
        container.AddChild(shatter);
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
        bool wasVisible = Visible;
        if (!_deterministicTime.HasValue)
        {
            _elapsed += dt;
            if (_pulseEnergy > 0.001f)
            {
                _spinOffset += dt * _pulseEnergy * 1.35f;
                _pulseEnergy = Mathf.MoveToward(_pulseEnergy, 0f, dt * 1.80f);
            }
            else
            {
                _pulseEnergy = 0f;
            }

            if (_hurtRecoil > 0.001f)
            {
                _hurtRecoil = Mathf.MoveToward(_hurtRecoil, 0f, dt * 3.00f);
            }
            else
            {
                _hurtRecoil = 0f;
            }

            if (_morphRevealOverride.HasValue)
            {
                _visibilityAlpha = _morphRevealOverride.Value;
                SetVisibleIfChanged(_visibilityAlpha > 0.01f);
            }
            else
            {
                float target = _active ? _targetWeight : 0f;
                _visibilityAlpha = Mathf.MoveToward(_visibilityAlpha, target, dt * 3.0f);
                SetVisibleIfChanged(_visibilityAlpha > 0.005f);
            }
        }

        if (ShouldSleep())
        {
            if (!_deterministicTime.HasValue)
                SetVisibleIfChanged(false);
            SetProcess(false);
            return;
        }

        if (!Visible || (!_deterministicTime.HasValue && !IsVisibleInTree()))
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        if (!_deterministicTime.HasValue && lowPerf && lowPerf == _lastLowPerf && wasVisible)
        {
            _redrawAccum += dt;
            if (_redrawAccum < NRealismTheatreStage.LowPerfRedrawInterval)
                return;
            _redrawAccum = 0f;
        }
        else
        {
            _redrawAccum = 0f;
            _lastLowPerf = lowPerf;
        }

        ApplyPose(_deterministicTime ?? _elapsed);
    }

    private void ApplyPose(float t)
    {
        float a = _visibilityAlpha;
        float pulseLevel = Mathf.Clamp(_pulseEnergy, 0f, 1.65f);
        float hurtLevel = Mathf.Clamp(_hurtRecoil, 0f, 1.5f);
        float haloKick = (1.0f + 0.11f * Mathf.Clamp(pulseLevel, 0f, 1.3f)) * (1.0f - 0.07f * hurtLevel);

        float bloomScale = _morphRevealOverride.HasValue ? Mathf.Lerp(0.24f, 1.0f, a) : (0.76f + 0.24f * a);
        float bloomRadial = _morphRevealOverride.HasValue ? Mathf.Lerp(0.24f, 1.0f, a) : 1.0f;

        Color baseTint = new(1.00f, 0.96f, 0.88f, 1f);
        Color hurtTint = new(1.00f, 0.74f, 0.82f, 1f);
        Color activeTint = hurtLevel > 0.001f
            ? baseTint.Lerp(hurtTint, Mathf.Clamp(hurtLevel * 0.65f, 0f, 0.75f))
            : (pulseLevel > 0.001f
                ? baseTint.Lerp(GildedIvory, Mathf.Clamp(pulseLevel * 0.38f, 0f, 0.48f))
                : baseTint);

        if (_roseHalo != null && GodotObject.IsInstanceValid(_roseHalo))
        {
            _roseHalo.Rotation = t * 0.16f + _spinOffset * 0.56f - hurtLevel * 0.12f;
            float breathe = (1.08f + 0.032f * MathF.Sin(t * 1.35f)) * haloKick;
            _roseHalo.Scale = new Vector2(breathe, breathe) * bloomScale;
            // Softly translucent stained-glass backlighting (0.46..0.56) so the gilded whale reads 100% razor-sharp!
            float haloAlpha = Mathf.Clamp(0.48f + 0.08f * Mathf.Clamp(pulseLevel, 0f, 1.0f), 0.44f, 0.58f) * a;
            _roseHalo.Modulate = new Color(activeTint.R, activeTint.G, activeTint.B, haloAlpha);
        }

        // 2 small gossamer butterflies orbiting wide outside the whale's gilded silhouette
        for (int i = 0; i < _orbitButterflies.Length; i++)
        {
            Sprite2D? sp = _orbitButterflies[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            float speed = (i == 0 ? 0.34f : -0.29f) * (1.0f + 0.24f * pulseLevel);
            float orbitAng = t * speed + _spinOffset * 0.35f + i * MathF.PI + 0.42f;
            float rx = (332f + i * 26f) * bloomRadial * (1.0f + 0.07f * pulseLevel);
            float ry = (178f + i * 22f) * bloomRadial * (1.0f + 0.07f * pulseLevel);
            sp.Position = new Vector2(
                MathF.Cos(orbitAng) * rx,
                MathF.Sin(orbitAng) * ry - 14f);

            float vx = -MathF.Sin(orbitAng) * speed;
            bool wantFlip = vx < 0f;
            if (sp.FlipH != wantFlip)
                sp.FlipH = wantFlip;
            sp.Rotation = MathF.Sin(t * 2.4f + i * 1.8f) * 0.14f;
            float wingFlap = 0.78f + 0.22f * MathF.Sin(t * 7.8f + i * 2.3f);
            float sc = 0.29f * bloomScale * (1.0f + 0.08f * pulseLevel);
            sp.Scale = new Vector2(sc * (0.94f + 0.06f * wingFlap), sc * wingFlap);
            sp.Modulate = new Color(activeTint.R, activeTint.G, activeTint.B, 0.76f * a);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float a = _visibilityAlpha;
        if (a <= 0.008f)
            return;

        float t = _deterministicTime ?? _elapsed;
        float pulse = Mathf.Clamp(_pulseEnergy, 0f, 1.65f);
        float hurt = Mathf.Clamp(_hurtRecoil, 0f, 1.5f);
        float bloom = _morphRevealOverride.HasValue ? Mathf.Lerp(0.24f, 1.0f, a) : (0.76f + 0.24f * a);
        float scale = (1.0f + 0.10f * Mathf.Clamp(pulse, 0f, 1.3f)) * (1.0f - 0.05f * hurt) * bloom;
        float breathe = 1.0f + 0.025f * MathF.Sin(t * 1.35f);

        // 1. Soft cathedral stained-glass ambient backlighting behind the rose halo (feathered, never muddy!)
        float backR = 208f * scale * breathe;
        Color outerTint = hurt > 0.05f ? RubyCrimson : RubyCrimson.Lerp(SapphireGlass, 0.35f);
        DrawSoftRadialGlow(
            this, Vector2.Zero, backR * 1.14f,
            outerTint, MoltenAmber, GildedIvory,
            (0.26f + 0.14f * pulse + 0.12f * hurt) * a);

        // 2. Painterly antique burnished-gold (#E6BE68) astrolabe compass rings with soft warm outer glow halos
        float compassR = 224f * scale * breathe;
        float innerCompassR = compassR * 0.92f;
        float spin = t * 0.22f + _spinOffset * 0.55f;
        float ringAlpha = (0.86f + 0.14f * MathF.Min(pulse, 1.0f)) * a;

        DrawAntiqueGoldArc(this, Vector2.Zero, compassR, 0f, MathF.Tau, 72, 1.65f, ringAlpha);
        DrawAntiqueGoldArc(this, Vector2.Zero, innerCompassR, 0f, MathF.Tau, 64, 1.15f, ringAlpha * 0.72f);

        const int tickCount = 24;
        int majIdx = 0;
        int minIdx = 0;
        for (int i = 0; i < tickCount; i++)
        {
            float ang = spin + i * (MathF.Tau / tickCount);
            (float sinA, float cosA) = MathF.SinCos(ang);
            Vector2 dir = new(cosA, sinA);
            if ((i % 3) == 0)
            {
                _majorTickPts[majIdx * 2] = dir * (innerCompassR - 6f * bloom);
                _majorTickPts[majIdx * 2 + 1] = dir * (compassR + 8f * bloom);
                majIdx++;
            }
            else
            {
                _minorTickPts[minIdx * 2] = dir * innerCompassR;
                _minorTickPts[minIdx * 2 + 1] = dir * (compassR + 2.5f * bloom);
                minIdx++;
            }
        }
        DrawAntiqueGoldMultiline(this, _majorTickPts, 1.5f, 0.92f * ringAlpha);
        DrawAntiqueGoldMultiline(this, _minorTickPts, 1.0f, 0.62f * ringAlpha);

        // 3. Delicate counter-rotating 8-point sacred octagram geometry (soft antique gold with warm halo)
        float octR = compassR * 0.87f;
        float octSpin = -spin * 0.82f;
        for (int sq = 0; sq < 2; sq++)
        {
            float baseAng = octSpin + sq * (MathF.PI * 0.25f);
            Vector2[] sqPts = _octagramSqBuf;
            for (int k = 0; k <= 4; k++)
            {
                float ang = baseAng + (k % 4) * (MathF.PI * 0.5f);
                (float sinA, float cosA) = MathF.SinCos(ang);
                sqPts[k] = new Vector2(cosA * octR, sinA * octR);
            }

            DrawAntiqueGoldPolyline(this, sqPts, 1.15f, (sq == 0 ? 0.58f : 0.44f) * ringAlpha);
        }

        // 4. Softly glowing tilted equatorial astrolabe meridian ellipse
        DrawAntiqueGoldTiltedEllipse(
            this, Vector2.Zero,
            compassR * 1.12f, compassR * 0.34f,
            -0.24f + MathF.Sin(t * 0.42f) * 0.05f,
            56, 1.25f, 0.68f * ringAlpha);

        // 5. Four orbital jewel beads + 6. Ascending manuscript star-sparks -> 1 CanvasTriBatch icall (ZERO allocs!)
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();
        for (int j = 0; j < 4; j++)
        {
            float jAng = spin * 1.25f + j * (MathF.PI * 0.5f);
            (float sinJ, float cosJ) = MathF.SinCos(jAng);
            Vector2 jPos = new(cosJ * compassR, sinJ * compassR);
            Color jCol = j switch
            {
                0 => RubyCrimson,
                1 => EmeraldGlass,
                2 => SapphireGlass,
                _ => AntiqueGold,
            };
            float beadR = (4.2f + 1.2f * pulse) * bloom;
            _triBatch.AddDisc(canvasRid, jPos, beadR * 3.0f, WithAlpha(jCol, 0.12f * a), 16);
            _triBatch.AddDisc(canvasRid, jPos, beadR * 1.85f, WithAlpha(MoltenAmber, 0.20f * a), 14);
            _triBatch.AddDisc(canvasRid, jPos, beadR, WithAlpha(jCol, 0.84f * a), 12);
            _triBatch.AddFeatheredEllipticalArc(canvasRid, jPos, beadR, 1.0f, 0f, MathF.Tau, 16, WithAlpha(GildedIvory, 0.72f * a), 1.1f);
            _triBatch.AddFourPointStar(canvasRid, jPos, beadR * 1.75f, t * 1.6f + j, WithAlpha(GildedIvory, 0.58f * a));
        }

        int moteCount = ThingsPerfProfile.IsLowPerfEnabled ? 5 : 8;
        for (int i = 0; i < moteCount; i++)
        {
            float seed = i * 1.6180339f;
            float cycle = (t * (0.18f + (i % 3) * 0.042f) + (seed % 1.0f)) % 1.0f;
            float fade = MathF.Sin(cycle * MathF.PI);
            float xStart = (i % 2 == 0 ? 1f : -1f) * (150f + (i % 4) * 44f) * bloom;
            float xDrift = MathF.Sin(t * 1.35f + seed * 3.1f) * 14f;
            float yPos = (88f - cycle * 212f + MathF.Cos(seed * 2.7f) * 20f) * bloom;
            Vector2 mPos = new(xStart + xDrift, yPos);
            float sz = (4.0f + (i % 3) * 1.6f) * (0.65f + 0.35f * fade) * bloom;
            Color sCol = (i % 2 == 0) ? GildedIvory : AntiqueGold;
            _triBatch.AddDisc(canvasRid, mPos, sz * 2.2f, WithAlpha(MoltenAmber, 0.14f * fade * a), 14);
            _triBatch.AddFourPointStar(
                canvasRid, mPos, sz * 1.35f, t * 1.15f + seed,
                WithAlpha(sCol, (0.56f + 0.20f * pulse) * fade * a));
        }
        _triBatch.Flush(canvasRid);
    }

    internal static Color PickJewelColor(int index) => (Math.Abs(index) % 4) switch
    {
        0 => RubyCrimson,
        1 => EmeraldGlass,
        2 => SapphireGlass,
        _ => AmethystGlass,
    };

    /// <summary>
    /// 3-pass museum-grade optical light polyline:
    ///   1. Wide atmospheric stained-glass bloom (<c>width * 4.5</c>, <c>alpha * 0.14</c>)
    ///   2. Warm molten burnished-gold mid-halo (<c>width * 2.1</c>, <c>alpha * 0.36</c>)
    ///   3. Razor-clean luminous core (<c>width * 1.0</c>, <c>alpha * 0.92</c>)
    /// </summary>
    private readonly Vector2[] _octagramSqBuf = new Vector2[5];
    private static Vector2[] _staticPolyBuf = new Vector2[64];
    private static Vector2[] _staticRingOuterBuf = new Vector2[64];
    private static Vector2[] _staticRingInnerBuf = new Vector2[64];
    private static readonly Vector2[] _staticShardRimBuf = new Vector2[5];
    // Dedicated to self-contained internal static helpers (always cleared and flushed before return!)
    private static readonly NRealismTheatreStage.CanvasTriBatch _staticTriBatch = new(2048, 8192);

    private static Vector2[] EnsureScratch(ref Vector2[] buf, int requiredLen)
    {
        if (buf.Length < requiredLen)
            buf = new Vector2[requiredLen];
        return buf;
    }

    internal static void DrawLuminousPolyline(
        CanvasItem item,
        ReadOnlySpan<Vector2> pts,
        Color glowColor,
        Color midColor,
        Color coreColor,
        float coreWidth,
        float alpha)
    {
        if (pts.Length < 2 || alpha <= 0.004f || coreWidth < 0.35f)
            return;

        Rid rid = item.GetCanvasItem();
        _staticTriBatch.Clear();
        _staticTriBatch.AddFeatheredPolyline(rid, pts, pts.Length, coreWidth * 4.5f, WithAlpha(glowColor, alpha * 0.14f), closed: true);
        _staticTriBatch.AddFeatheredPolyline(rid, pts, pts.Length, coreWidth * 2.1f, WithAlpha(midColor, alpha * 0.36f), closed: true);
        _staticTriBatch.AddFeatheredPolyline(rid, pts, pts.Length, coreWidth, WithAlpha(coreColor, alpha * 0.92f), closed: true);
        _staticTriBatch.Flush(rid);
    }

    /// <summary>
    /// 3-pass museum-grade optical light segment (wide stained-glass bloom + warm molten mid-halo + crisp core).
    /// </summary>
    internal static void DrawLuminousLine(
        CanvasItem item,
        Vector2 p0,
        Vector2 p1,
        Color glowColor,
        Color midColor,
        Color coreColor,
        float coreWidth,
        float alpha)
    {
        if (alpha <= 0.004f || coreWidth < 0.35f || p0.DistanceSquaredTo(p1) < 0.25f)
            return;

        Rid rid = item.GetCanvasItem();
        _staticTriBatch.Clear();
        _staticTriBatch.AddFeatheredSegment(rid, p0, p1, coreWidth * 4.5f, WithAlpha(glowColor, alpha * 0.14f));
        _staticTriBatch.AddFeatheredSegment(rid, p0, p1, coreWidth * 2.1f, WithAlpha(midColor, alpha * 0.36f));
        _staticTriBatch.AddFeatheredSegment(rid, p0, p1, coreWidth, WithAlpha(coreColor, alpha * 0.92f));
        _staticTriBatch.Flush(rid);
    }

    /// <summary>
    /// 3-pass museum-grade optical light circular arc.
    /// </summary>
    internal static void DrawLuminousArc(
        CanvasItem item,
        Vector2 center,
        float radius,
        float startAng,
        float endAng,
        int segments,
        Color glowColor,
        Color midColor,
        Color coreColor,
        float coreWidth,
        float alpha)
    {
        if (alpha <= 0.004f || coreWidth < 0.35f || segments < 4 || radius < 1.5f)
            return;

        Rid rid = item.GetCanvasItem();
        _staticTriBatch.Clear();
        _staticTriBatch.AddFeatheredEllipticalArc(rid, center, radius, 1.0f, startAng, endAng, segments, WithAlpha(glowColor, alpha * 0.14f), coreWidth * 4.5f);
        _staticTriBatch.AddFeatheredEllipticalArc(rid, center, radius, 1.0f, startAng, endAng, segments, WithAlpha(midColor, alpha * 0.36f), coreWidth * 2.1f);
        _staticTriBatch.AddFeatheredEllipticalArc(rid, center, radius, 1.0f, startAng, endAng, segments, WithAlpha(coreColor, alpha * 0.92f), coreWidth);
        _staticTriBatch.Flush(rid);
    }

    /// <summary>
    /// Soft painterly antique burnished-gold (<c>#E6BE68</c>) arc with a warm outer glow halo
    /// (<c>alpha * 0.14</c> wide halo + <c>alpha * 0.58</c> refined antique-gold core) for behind-body astrolabes.
    /// </summary>
    internal static void DrawAntiqueGoldArc(
        CanvasItem item,
        Vector2 center,
        float radius,
        float startAng,
        float endAng,
        int segments,
        float coreWidth,
        float alpha)
    {
        if (alpha <= 0.004f || coreWidth < 0.35f || segments < 4 || radius < 1.5f)
            return;

        Rid rid = item.GetCanvasItem();
        _staticTriBatch.Clear();
        _staticTriBatch.AddFeatheredEllipticalArc(rid, center, radius, 1.0f, startAng, endAng, segments, WithAlpha(MoltenAmber, alpha * 0.14f), coreWidth * 4.2f);
        _staticTriBatch.AddFeatheredEllipticalArc(rid, center, radius, 1.0f, startAng, endAng, segments, WithAlpha(AntiqueGold, alpha * 0.58f), coreWidth);
        _staticTriBatch.Flush(rid);
    }

    internal static void DrawAntiqueGoldPolyline(CanvasItem item, ReadOnlySpan<Vector2> pts, float coreWidth, float alpha)
    {
        if (pts.Length < 2 || alpha <= 0.004f || coreWidth < 0.35f)
            return;

        Rid rid = item.GetCanvasItem();
        _staticTriBatch.Clear();
        _staticTriBatch.AddFeatheredPolyline(rid, pts, pts.Length, coreWidth * 4.2f, WithAlpha(MoltenAmber, alpha * 0.14f), closed: true);
        _staticTriBatch.AddFeatheredPolyline(rid, pts, pts.Length, coreWidth, WithAlpha(AntiqueGold, alpha * 0.58f), closed: true);
        _staticTriBatch.Flush(rid);
    }

    internal static void DrawLuminousMultiline(
        CanvasItem item,
        ReadOnlySpan<Vector2> pts,
        Color glowColor,
        Color midColor,
        Color coreColor,
        float coreWidth,
        float alpha)
    {
        if (pts.Length < 2 || alpha <= 0.004f || coreWidth < 0.35f)
            return;

        Rid rid = item.GetCanvasItem();
        _staticTriBatch.Clear();
        Color glowCol = WithAlpha(glowColor, alpha * 0.14f);
        Color midCol = WithAlpha(midColor, alpha * 0.36f);
        Color coreCol = WithAlpha(coreColor, alpha * 0.92f);
        float glowW = coreWidth * 4.5f;
        float midW = coreWidth * 2.1f;
        for (int i = 0; i + 1 < pts.Length; i += 2)
            _staticTriBatch.AddFeatheredSegment(rid, pts[i], pts[i + 1], glowW, glowCol);
        for (int i = 0; i + 1 < pts.Length; i += 2)
            _staticTriBatch.AddFeatheredSegment(rid, pts[i], pts[i + 1], midW, midCol);
        for (int i = 0; i + 1 < pts.Length; i += 2)
            _staticTriBatch.AddFeatheredSegment(rid, pts[i], pts[i + 1], coreWidth, coreCol);
        _staticTriBatch.Flush(rid);
    }

    internal static void DrawAntiqueGoldMultiline(CanvasItem item, ReadOnlySpan<Vector2> pts, float coreWidth, float alpha)
    {
        if (pts.Length < 2 || alpha <= 0.004f || coreWidth < 0.35f)
            return;

        Rid rid = item.GetCanvasItem();
        _staticTriBatch.Clear();
        Color glowCol = WithAlpha(MoltenAmber, alpha * 0.14f);
        Color coreCol = WithAlpha(AntiqueGold, alpha * 0.58f);
        float glowW = coreWidth * 4.2f;
        for (int i = 0; i + 1 < pts.Length; i += 2)
            _staticTriBatch.AddFeatheredSegment(rid, pts[i], pts[i + 1], glowW, glowCol);
        for (int i = 0; i + 1 < pts.Length; i += 2)
            _staticTriBatch.AddFeatheredSegment(rid, pts[i], pts[i + 1], coreWidth, coreCol);
        _staticTriBatch.Flush(rid);
    }

    internal static void DrawAntiqueGoldLine(CanvasItem item, Vector2 p0, Vector2 p1, float coreWidth, float alpha)
    {
        if (alpha <= 0.004f || coreWidth < 0.35f || p0.DistanceSquaredTo(p1) < 0.25f)
            return;

        Rid rid = item.GetCanvasItem();
        _staticTriBatch.Clear();
        _staticTriBatch.AddFeatheredSegment(rid, p0, p1, coreWidth * 4.2f, WithAlpha(MoltenAmber, alpha * 0.14f));
        _staticTriBatch.AddFeatheredSegment(rid, p0, p1, coreWidth, WithAlpha(AntiqueGold, alpha * 0.58f));
        _staticTriBatch.Flush(rid);
    }

    internal static void DrawAntiqueGoldTiltedEllipse(
        CanvasItem item,
        Vector2 center,
        float rx,
        float ry,
        float rotation,
        int segments,
        float coreWidth,
        float alpha)
    {
        if (alpha <= 0.004f || coreWidth < 0.35f || segments < 8 || rx < 2f || ry < 2f)
            return;

        float cosR = MathF.Cos(rotation);
        float sinR = MathF.Sin(rotation);
        int count = segments + 1;
        Vector2[] pts = EnsureScratch(ref _staticPolyBuf, count);
        for (int i = 0; i <= segments; i++)
        {
            float ang = i * (MathF.Tau / segments);
            float ex = MathF.Cos(ang) * rx;
            float ey = MathF.Sin(ang) * ry;
            pts[i] = center + new Vector2(ex * cosR - ey * sinR, ex * sinR + ey * cosR);
        }

        DrawAntiqueGoldPolyline(item, pts.AsSpan(0, count), coreWidth, alpha);
    }

    /// <summary>
    /// 3-pass luminous perspective-tilted elliptical wavefront arc aligned to firing basis
    /// (<paramref name="fwd"/>, <paramref name="perp"/>), with optional smooth Gothic rose scallops.
    /// </summary>
    internal static void DrawLuminousPerspectiveEllipse(
        CanvasItem item,
        Vector2 center,
        Vector2 fwd,
        Vector2 perp,
        float rx,
        float ry,
        float startAng,
        float endAng,
        int segments,
        Color glowColor,
        Color midColor,
        Color coreColor,
        float coreWidth,
        float alpha,
        float scallopAmp = 0f,
        float scallopFreq = 8f,
        float scallopPhase = 0f)
    {
        if (alpha <= 0.004f || coreWidth < 0.35f || segments < 6 || rx < 1.5f || ry < 1.5f)
            return;

        int count = segments + 1;
        Vector2[] pts = EnsureScratch(ref _staticPolyBuf, count);
        for (int i = 0; i <= segments; i++)
        {
            float u = i / (float)segments;
            float ang = Mathf.Lerp(startAng, endAng, u);
            float mod = scallopAmp > 0.0005f ? (1.0f + scallopAmp * MathF.Cos(ang * scallopFreq + scallopPhase)) : 1.0f;
            pts[i] = center + fwd * (MathF.Cos(ang) * rx * mod) + perp * (MathF.Sin(ang) * ry * mod);
        }

        DrawLuminousPolyline(item, pts.AsSpan(0, count), glowColor, midColor, coreColor, coreWidth, alpha);
    }

    /// <summary>
    /// 5-layer feathered concentric stained-glass radial glow batched into 1 triangle-array icall!
    /// </summary>
    internal static void DrawSoftRadialGlow(
        CanvasItem item,
        Vector2 center,
        float radius,
        Color outerTint,
        Color midTint,
        Color coreTint,
        float alpha)
    {
        if (alpha <= 0.004f || radius < 2.5f)
            return;

        Rid rid = item.GetCanvasItem();
        int outerSegs = radius > 120f ? 40 : (radius > 48f ? 32 : 22);
        int midSegs = Math.Max(16, outerSegs - 6);
        int innerSegs = Math.Max(12, outerSegs - 12);
        _staticTriBatch.Clear();
        _staticTriBatch.AddDisc(rid, center, radius, WithAlpha(outerTint, alpha * 0.14f), outerSegs);
        _staticTriBatch.AddDisc(rid, center, radius * 0.76f, WithAlpha(outerTint.Lerp(midTint, 0.45f), alpha * 0.20f), outerSegs);
        _staticTriBatch.AddDisc(rid, center, radius * 0.54f, WithAlpha(midTint, alpha * 0.28f), midSegs);
        _staticTriBatch.AddDisc(rid, center, radius * 0.34f, WithAlpha(midTint.Lerp(coreTint, 0.55f), alpha * 0.44f), midSegs);
        _staticTriBatch.AddDisc(rid, center, radius * 0.17f, WithAlpha(coreTint, alpha * 0.72f), innerSegs);
        _staticTriBatch.Flush(rid);
    }

    /// <summary>
    /// Draws a smooth multi-slice strictly-convex beam that widens gracefully from <paramref name="hwStart"/>
    /// to <paramref name="hwMid"/> along <paramref name="solidLen"/> and then feathers BOTH width AND alpha
    /// smoothly down to zero over <paramref name="featherLen"/> — batched into 1 triangle-array icall (ZERO allocs!).
    /// </summary>
    internal static void DrawTaperedFeatheredBeam(
        CanvasItem item,
        Vector2 origin,
        Vector2 fwd,
        Vector2 perp,
        float solidLen,
        float featherLen,
        float hwStart,
        float hwMid,
        Color color,
        float alpha)
    {
        if (alpha <= 0.004f || solidLen + featherLen < 8f)
            return;

        float h0 = MathF.Max(2.0f, hwStart);
        float h1 = MathF.Max(2.0f, hwMid);
        Rid rid = item.GetCanvasItem();
        _staticTriBatch.Clear();

        if (solidLen > 4f)
        {
            Vector2 midPt = origin + fwd * solidLen;
            float rootLen = MathF.Min(28f, solidLen * 0.22f);
            float hRoot = MathF.Max(1.6f, h0 * 0.48f);
            Vector2 rootEnd = origin + fwd * rootLen;
            _staticTriBatch.AddQuad(
                rid,
                origin + perp * hRoot, rootEnd + perp * h0, rootEnd - perp * h0, origin - perp * hRoot,
                WithAlpha(color, alpha * 0.62f));
            _staticTriBatch.AddQuad(
                rid,
                rootEnd + perp * h0, midPt + perp * h1, midPt - perp * h1, rootEnd - perp * h0,
                WithAlpha(color, alpha));
        }

        if (featherLen > 4f)
        {
            const int slices = 8;
            Vector2 featherOrigin = origin + fwd * solidLen;
            for (int i = 0; i < slices; i++)
            {
                float u0 = i / (float)slices;
                float u1 = (i + 1) / (float)slices;
                float uMid = 0.5f * (u0 + u1);
                float wMul0 = MathF.Pow(1.0f - u0, 1.35f);
                float wMul1 = MathF.Pow(1.0f - u1, 1.35f);
                float aMul = MathF.Pow(1.0f - uMid, 1.85f);
                float segAlpha = alpha * aMul;
                if (segAlpha <= 0.003f)
                    continue;

                float sh0 = MathF.Max(0.8f, h1 * wMul0);
                float sh1 = MathF.Max(0.4f, h1 * wMul1);
                Vector2 p0 = featherOrigin + fwd * (featherLen * u0);
                Vector2 p1 = featherOrigin + fwd * (featherLen * u1);
                _staticTriBatch.AddQuad(
                    rid,
                    p0 + perp * sh0, p1 + perp * sh1, p1 - perp * sh1, p0 - perp * sh0,
                    WithAlpha(color, segAlpha));
            }
        }

        _staticTriBatch.Flush(rid);
    }

    /// <summary>
    /// Draws a tilted antialiased ellipse outline using <paramref name="segments"/> segments.
    /// </summary>
    internal static void DrawTiltedEllipseOutline(
        CanvasItem item,
        Vector2 center,
        float rx,
        float ry,
        float rotation,
        int segments,
        Color color,
        float width)
    {
        if (color.A <= 0.004f || width < 0.4f || segments < 8 || rx < 2f || ry < 2f)
            return;

        float cosR = MathF.Cos(rotation);
        float sinR = MathF.Sin(rotation);
        int count = segments + 1;
        Vector2[] pts = EnsureScratch(ref _staticPolyBuf, count);
        for (int i = 0; i <= segments; i++)
        {
            float ang = i * (MathF.Tau / segments);
            float ex = MathF.Cos(ang) * rx;
            float ey = MathF.Sin(ang) * ry;
            pts[i] = center + new Vector2(ex * cosR - ey * sinR, ex * sinR + ey * cosR);
        }

        Rid rid = item.GetCanvasItem();
        _staticTriBatch.Clear();
        _staticTriBatch.AddFeatheredPolyline(rid, pts, count, width, color, closed: true);
        _staticTriBatch.Flush(rid);
    }

    /// <summary>
    /// Draws a perspective-tilted elliptical acoustic wavefront arc aligned to firing basis
    /// (<paramref name="fwd"/>, <paramref name="perp"/>), optionally scalloped with 8-fold Gothic rose modulation.
    /// </summary>
    internal static void DrawPerspectiveEllipticalArc(
        CanvasItem item,
        Vector2 center,
        Vector2 fwd,
        Vector2 perp,
        float rx,
        float ry,
        float startAng,
        float endAng,
        int segments,
        Color color,
        float width,
        float scallopAmp = 0f,
        float scallopFreq = 8f,
        float scallopPhase = 0f)
    {
        if (color.A <= 0.004f || width < 0.4f || segments < 4 || rx < 1.5f || ry < 1.5f)
            return;

        int count = segments + 1;
        Vector2[] pts = EnsureScratch(ref _staticPolyBuf, count);
        for (int i = 0; i <= segments; i++)
        {
            float u = i / (float)segments;
            float ang = Mathf.Lerp(startAng, endAng, u);
            float mod = scallopAmp > 0.001f ? (1.0f + scallopAmp * MathF.Cos(ang * scallopFreq + scallopPhase)) : 1.0f;
            pts[i] = center + fwd * (MathF.Cos(ang) * rx * mod) + perp * (MathF.Sin(ang) * ry * mod);
        }

        Rid rid = item.GetCanvasItem();
        _staticTriBatch.Clear();
        _staticTriBatch.AddFeatheredPolyline(rid, pts, count, width, color, closed: true);
        _staticTriBatch.Flush(rid);
    }

    /// <summary>
    /// Draws a strictly convex translucent perspective-tilted elliptical dispersion crescent band
    /// (enforcing <c>rIn &lt;= rOut - 5.0f</c> on the minor/major ellipse scale!).
    /// </summary>
    internal static void DrawPerspectiveEllipticalBand(
        CanvasItem item,
        Vector2 center,
        Vector2 fwd,
        Vector2 perp,
        float rxOuter,
        float ryOuter,
        float thickness,
        float startAng,
        float endAng,
        int segments,
        Color color)
    {
        if (color.A <= 0.004f || segments < 4 || rxOuter < 7f || ryOuter < 7f)
            return;

        float thick = MathF.Max(5.2f, thickness);
        float rxIn = MathF.Max(1.8f, MathF.Min(rxOuter - 5.0f, rxOuter - thick * 0.42f));
        float ryIn = MathF.Max(1.8f, MathF.Min(ryOuter - 5.0f, ryOuter - thick));

        int count = segments + 1;
        Vector2[] outerPts = EnsureScratch(ref _staticRingOuterBuf, count);
        Vector2[] innerPts = EnsureScratch(ref _staticRingInnerBuf, count);
        for (int i = 0; i <= segments; i++)
        {
            float u = i / (float)segments;
            float ang = Mathf.Lerp(startAng, endAng, u);
            (float sa, float ca) = MathF.SinCos(ang);
            outerPts[i] = center + fwd * (ca * rxOuter) + perp * (sa * ryOuter);
            innerPts[i] = center + fwd * (ca * rxIn) + perp * (sa * ryIn);
        }

        Rid rid = item.GetCanvasItem();
        _staticTriBatch.Clear();
        _staticTriBatch.AddQuadStrip(rid, outerPts.AsSpan(0, count), innerPts.AsSpan(0, count), segments, color);
        _staticTriBatch.Flush(rid);
    }

    /// <summary>
    /// Draws a strictly convex faceted stained-glass jewel shard (kite/lozenge quad) with an optional
    /// gilded bezel highlight stroke (ZERO per-call heap allocations!).
    /// </summary>
    internal static void DrawFacetedJewelShard(
        CanvasItem item,
        Vector2 center,
        Vector2 dir,
        float length,
        float halfWidth,
        Color fillColor,
        Color rimColor)
    {
        if (length < 1.4f || halfWidth < 0.7f || fillColor.A <= 0.004f)
            return;

        Vector2 d = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector2.Right;
        Vector2 p = new(-d.Y, d.X);
        Vector2 tip = center + d * (length * 0.56f);
        Vector2 left = center + d * (length * 0.06f) + p * halfWidth;
        Vector2 tail = center - d * (length * 0.56f);
        Vector2 right = center + d * (length * 0.06f) - p * halfWidth;

        Rid rid = item.GetCanvasItem();
        _staticTriBatch.Clear();
        _staticTriBatch.AddQuad(rid, tip, left, tail, right, fillColor);
        if (rimColor.A > 0.01f)
        {
            _staticShardRimBuf[0] = tip;
            _staticShardRimBuf[1] = left;
            _staticShardRimBuf[2] = tail;
            _staticShardRimBuf[3] = right;
            _staticShardRimBuf[4] = tip;
            _staticTriBatch.AddFeatheredPolyline(rid, _staticShardRimBuf, 5, 1.25f, rimColor, closed: true);
        }
        _staticTriBatch.Flush(rid);
    }

    internal static void AddFacetedJewelShardBatched(
        NRealismTheatreStage.CanvasTriBatch triBatch,
        Rid canvasRid,
        Vector2[] rimPts,
        Color[] rimCols,
        ref int rimSegCount,
        Vector2 center,
        Vector2 dir,
        float length,
        float halfWidth,
        Color fillColor,
        Color rimColor)
    {
        if (length < 1.4f || halfWidth < 0.7f || fillColor.A <= 0.004f)
            return;

        Vector2 d = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector2.Right;
        Vector2 p = new(-d.Y, d.X);
        Vector2 tip = center + d * (length * 0.56f);
        Vector2 left = center + d * (length * 0.06f) + p * halfWidth;
        Vector2 tail = center - d * (length * 0.56f);
        Vector2 right = center + d * (length * 0.06f) - p * halfWidth;

        triBatch.AddQuad(canvasRid, tip, left, tail, right, fillColor);
        if (rimColor.A > 0.01f && rimSegCount + 4 <= rimCols.Length)
        {
            int idx = rimSegCount;
            rimPts[idx * 2] = tip;       rimPts[idx * 2 + 1] = left;  rimCols[idx] = rimColor;
            rimPts[(idx + 1) * 2] = left; rimPts[(idx + 1) * 2 + 1] = tail; rimCols[idx + 1] = rimColor;
            rimPts[(idx + 2) * 2] = tail; rimPts[(idx + 2) * 2 + 1] = right; rimCols[idx + 2] = rimColor;
            rimPts[(idx + 3) * 2] = right; rimPts[(idx + 3) * 2 + 1] = tip; rimCols[idx + 3] = rimColor;
            rimSegCount = idx + 4;
        }
    }

    /// <summary>
    /// Draws an 8-fold scalloped Gothic rose-window annular ring using strictly convex quad strips
    /// batched into 1 triangle-array icall (ZERO heap allocations, always enforcing <c>rIn &lt;= rOut - 5.0f</c>!).
    /// </summary>
    internal static void DrawKaleidoscopeRoseRing(
        CanvasItem item,
        Vector2 center,
        float outerRadius,
        float innerRadius,
        float startAngle,
        float endAngle,
        int segments,
        Color color,
        float scallopAmp = 0f,
        float spinPhase = 0f)
    {
        if (color.A <= 0.004f || segments < 4)
            return;

        float rOutBase = MathF.Max(outerRadius, 7.0f);
        float rInBase = Mathf.Clamp(innerRadius, 1.5f, rOutBase - 5.0f);
        int count = segments + 1;
        Vector2[] outerPts = EnsureScratch(ref _staticRingOuterBuf, count);
        Vector2[] innerPts = EnsureScratch(ref _staticRingInnerBuf, count);

        for (int i = 0; i <= segments; i++)
        {
            float u = i / (float)segments;
            float ang = Mathf.Lerp(startAngle, endAngle, u);
            float sa = ang + spinPhase;
            float scallop = scallopAmp > 0.001f
                ? (MathF.Cos(8.0f * sa) + 0.45f * MathF.Cos(16.0f * sa)) * scallopAmp
                : 0f;
            float rOut = MathF.Max(7.0f, rOutBase + scallop);
            float rIn = Mathf.Clamp(rInBase + scallop * 0.58f, 1.5f, rOut - 5.0f);
            (float sinA, float cosA) = MathF.SinCos(ang);
            Vector2 dir = new(cosA, sinA);
            outerPts[i] = center + dir * rOut;
            innerPts[i] = center + dir * rIn;
        }

        Rid rid = item.GetCanvasItem();
        _staticTriBatch.Clear();
        _staticTriBatch.AddQuadStrip(rid, outerPts.AsSpan(0, count), innerPts.AsSpan(0, count), segments, color);
        _staticTriBatch.Flush(rid);
    }

    internal static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));

    internal static Texture2D? LoadTex(string path) =>
        ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
}

/// <summary>
/// Move 1 (<c>GILDED_MENAGERIE_MOVE</c>) Twin Whale-Song Low-Frequency Sonic Pulse VFX
/// (<see cref="NMaximalistBeastTheatreProps.PlaySonicPulseVfx"/> / <see cref="NMaximalistBeastTheatreProps.PlayGildedSlashVfx"/>):
///   - ZERO opaque sprites blocking Ironclad!
///   - Throat Vocal Ignition (<c>0.00..0.28</c>) right inside the whale's roaring open mouth
///   - 3 Perspective-Tilted Elliptical Sonic Wavefronts racing across the corridor with acoustic cone
///     dispersion, chromatic ruby/emerald/sapphire optical dispersion crescents, and razor-thin golden
///     harmonic sine strands
///   - Hollow 8-fold Gothic stained-glass geometric chime ring + 12 glittering jewel flecks on impact!
/// </summary>
public partial class NMaximalistGildedSlashVfx : Node2D
{
    private const float DurationSec = 0.72f;
    private static readonly float[] WaveDelays = [0.00f, 0.09f, 0.18f];
    private static readonly float[] WaveScaleMulsBeat0 = [1.00f, 0.88f, 0.76f];
    private static readonly float[] WaveScaleMulsBeat1 = [1.14f, 0.98f, 0.84f];

    private Vector2 _from;
    private Vector2 _to;
    private Vector2 _cachedMouthLocal;
    private int _beat;
    private float _elapsed;
    private float _redrawAccum;
    private float _currentP;
    private float? _deterministicProgress;
    private NCreature? _sourceBoss;
    private readonly Vector2[] _coneOuterTopBuf = new Vector2[15];
    private readonly Vector2[] _coneOuterBotBuf = new Vector2[15];
    private readonly Vector2[] _coneInnerTopBuf = new Vector2[15];
    private readonly Vector2[] _coneInnerBotBuf = new Vector2[15];
    private readonly Vector2[] _carrierSineBuf = new Vector2[35];
    private readonly Vector2[] _chimeRingBuf = new Vector2[49];
    private readonly Vector2[] _octPtsBuf = new Vector2[9];
    private readonly Vector2[] _mouthFlarePts = new Vector2[20];
    private readonly Vector2[] _majorNotchPts = new Vector2[10];
    private readonly Vector2[] _minorNotchPts = new Vector2[8];
    private readonly Vector2[] _shardRimPts = new Vector2[14 * 4 * 2];
    private readonly Color[] _shardRimCols = new Color[14 * 4];
    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 3072);

    private void RefreshCachedMouthLocal()
    {
        _cachedMouthLocal = NStarryBeastVfx.ResolveLiveMouthLocal(this, _sourceBoss, _from);
    }

    internal void BindSourceBoss(NCreature? bossNode)
    {
        _sourceBoss = bossNode;
        if (IsInsideTree())
            RefreshCachedMouthLocal();
    }

    public override void _Ready()
    {
        RefreshCachedMouthLocal();
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        if (_deterministicProgress.HasValue)
        {
            _currentP = _deterministicProgress.Value;
            RefreshCachedMouthLocal();
            QueueRedraw();
        }
    }

    /// <summary>
    /// Full mouth-to-target factory firing the whale-song low-frequency sonic pulse from
    /// <paramref name="fromLocal"/> to <paramref name="toLocal"/>.
    /// </summary>
    public static NMaximalistGildedSlashVfx Create(Vector2 fromLocal, Vector2 toLocal, int beat = 0)
    {
        Vector2 delta = toLocal - fromLocal;
        if (delta.LengthSquared() < 16f)
        {
            fromLocal = toLocal + new Vector2(632f, -134f);
        }

        var vfx = new NMaximalistGildedSlashVfx
        {
            Position = Vector2.Zero,
            ZAsRelative = true,
            ZIndex = 5,
            ProcessMode = ProcessModeEnum.Inherit,
            _from = fromLocal,
            _to = toLocal,
            _cachedMouthLocal = fromLocal,
            _beat = beat & 1,
        };
        vfx.QueueRedraw();
        return vfx;
    }

    /// <summary>
    /// Compatibility 2-argument factory (infers the standard roaring whale mouth offset relative to
    /// <paramref name="targetLocal"/> so showcase &amp; legacy callers automatically get mouth-to-target pulses).
    /// </summary>
    public static NMaximalistGildedSlashVfx Create(Vector2 targetLocal, int beat = 0) =>
        Create(targetLocal + new Vector2(632f, -134f), targetLocal, beat);

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
        {
            SetProcess(false);
            return;
        }

        float dt = (float)delta;
        _elapsed += dt;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            this.QueueFreeSafely();
            return;
        }

        _currentP = Mathf.Clamp(progress, 0f, 1f);
        if (ThingsPerfProfile.IsLowPerfEnabled)
        {
            _redrawAccum += dt;
            if (_redrawAccum < NRealismTheatreStage.LowPerfRedrawInterval)
                return;
            _redrawAccum = 0f;
        }

        RefreshCachedMouthLocal();
        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _currentP;
        float masterFade = 1.0f - Mathf.SmoothStep(0.74f, 1.0f, p);
        if (masterFade <= 0.005f)
            return;

        Rid canvasRid = GetCanvasItem();
        Vector2 mouthNow = _cachedMouthLocal;
        Vector2 delta = _to - _from;
        float dist = MathF.Max(delta.Length(), 32f);
        Vector2 fwd = delta / dist;
        Vector2 perp = new(-fwd.Y, fwd.X);

        Color prismPrimary = _beat == 0 ? NMaximalistBeastTheatreProps.RubyCrimson : NMaximalistBeastTheatreProps.SapphireGlass;
        Color prismSecondary = _beat == 0 ? NMaximalistBeastTheatreProps.EmeraldGlass : NMaximalistBeastTheatreProps.AmethystGlass;

        // 1. Blazing Layered Throat Vortex Muzzle Corona right inside the whale's open alchemy mouth (p = 0.00..0.38)
        if (p <= 0.38f)
        {
            float ip = Mathf.Clamp(p / 0.36f, 0f, 1f);
            float iEase = 1.0f - MathF.Pow(1.0f - ip, 2.2f);
            float iFade = Mathf.SmoothStep(0.0f, 0.14f, ip) * (1.0f - Mathf.SmoothStep(0.52f, 1.0f, ip));
            if (iFade > 0.008f)
            {
                NMaximalistBeastTheatreProps.DrawSoftRadialGlow(
                    this, mouthNow, Mathf.Lerp(32f, 64f, iEase),
                    prismPrimary.Lerp(NMaximalistBeastTheatreProps.SapphireGlass, 0.45f),
                    NMaximalistBeastTheatreProps.MoltenAmber,
                    NMaximalistBeastTheatreProps.GildedIvory,
                    0.56f * iFade);

                float mouthRy = Mathf.Lerp(20f, 70f, iEase);
                float mouthRx = mouthRy * 0.29f;
                NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                    this, mouthNow, fwd, perp, mouthRx, mouthRy, 0f, MathF.Tau, 40,
                    prismPrimary, NMaximalistBeastTheatreProps.MoltenAmber, NMaximalistBeastTheatreProps.GildedIvory,
                    2.1f, 0.90f * iFade, scallopAmp: 0.025f, scallopFreq: 8f, scallopPhase: p * 6f);

                NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                    this, mouthNow + fwd * 8f, fwd, perp, mouthRx * 0.74f, mouthRy * 0.74f,
                    -MathF.PI * 0.68f, MathF.PI * 0.68f, 28,
                    prismSecondary, prismPrimary.Lerp(NMaximalistBeastTheatreProps.MoltenAmber, 0.45f), NMaximalistBeastTheatreProps.GildedIvory,
                    1.35f, 0.72f * iFade);

                // 10 feathered luminous vocal flare rays -> 3 DrawMultiline icalls (down from 30!)
                for (int r = 0; r < 10; r++)
                {
                    float rAng = -1.02f + (r / 9f) * 2.04f;
                    (float sinR, float cosR) = MathF.SinCos(rAng);
                    Vector2 rDir = fwd * cosR + perp * sinR;
                    float r0 = 12f + iEase * 14f;
                    float r1 = r0 + (22f + (r % 2) * 16f) * iFade;
                    _mouthFlarePts[r * 2] = mouthNow + rDir * r0;
                    _mouthFlarePts[r * 2 + 1] = mouthNow + rDir * r1;
                }
                NMaximalistBeastTheatreProps.DrawLuminousMultiline(
                    this, _mouthFlarePts,
                    prismPrimary, NMaximalistBeastTheatreProps.MoltenAmber, NMaximalistBeastTheatreProps.GildedIvory,
                    1.25f, 0.68f * iFade);
            }
        }

        // 2. Soft Volumetric Acoustic Cone Light-Wash + 2 Multi-Pass Luminous Harmonic Carrier Sine Ribbons
        float packetLead = ComputeWaveTravel(Mathf.Clamp((p - 0.03f) / 0.56f, 0f, 1f));
        float packetTail = ComputeWaveTravel(Mathf.Clamp((p - 0.22f) / 0.60f, 0f, 1f));
        float strandFade = Mathf.SmoothStep(0.03f, 0.14f, p) * (1.0f - Mathf.SmoothStep(0.62f, 0.92f, p));
        if (strandFade > 0.008f && packetLead - packetTail > 0.03f)
        {
            const int coneSteps = 14;
            Vector2[] outerTop = _coneOuterTopBuf;
            Vector2[] outerBot = _coneOuterBotBuf;
            Vector2[] innerTop = _coneInnerTopBuf;
            Vector2[] innerBot = _coneInnerBotBuf;
            for (int i = 0; i <= coneSteps; i++)
            {
                float s = i / (float)coneSteps;
                float u = Mathf.Lerp(packetTail, packetLead, s);
                float env = MathF.Sin(s * MathF.PI);
                float outerHalfH = MathF.Max(8.0f, Mathf.Lerp(26f, 108f, u) * (0.24f + 0.76f * env));
                float innerHalfH = MathF.Max(5.0f, outerHalfH * 0.56f);
                Vector2 c = _from + fwd * (dist * u);
                outerTop[i] = c + perp * outerHalfH;
                outerBot[i] = c - perp * outerHalfH;
                innerTop[i] = c + perp * innerHalfH;
                innerBot[i] = c - perp * innerHalfH;
            }

            Color mistCol = prismPrimary.Lerp(NMaximalistBeastTheatreProps.SapphireGlass, 0.38f);
            Color goldWash = NMaximalistBeastTheatreProps.MoltenAmber;
            _triBatch.Clear();
            for (int i = 0; i < coneSteps; i++)
            {
                float sMid = (i + 0.5f) / coneSteps;
                float sliceEnv = MathF.Pow(MathF.Sin(sMid * MathF.PI), 0.75f);
                _triBatch.AddQuad(
                    canvasRid,
                    outerTop[i], outerTop[i + 1], outerBot[i + 1], outerBot[i],
                    NMaximalistBeastTheatreProps.WithAlpha(mistCol, 0.072f * sliceEnv * strandFade));
                _triBatch.AddQuad(
                    canvasRid,
                    innerTop[i], innerTop[i + 1], innerBot[i + 1], innerBot[i],
                    NMaximalistBeastTheatreProps.WithAlpha(goldWash, 0.115f * sliceEnv * strandFade));
            }
            _triBatch.Flush(canvasRid);

            // 2 counter-phased multi-pass luminous harmonic sine ribbons bridging between traveling wavefronts
            for (int st = 0; st < 2; st++)
            {
                const int segs = 34;
                Vector2[] pts = _carrierSineBuf;
                float sign = st == 0 ? 1f : -1f;
                float freq = st == 0 ? 18.0f : 26.0f;
                for (int i = 0; i <= segs; i++)
                {
                    float s = i / (float)segs;
                    float u = Mathf.Lerp(packetTail, packetLead, s);
                    float env = MathF.Sin(s * MathF.PI);
                    float amp = Mathf.Lerp(10f, 44f, u) * env;
                    float wave = MathF.Sin(u * freq - p * 34f + st * 1.9f) * amp * sign;
                    pts[i] = _from + fwd * (dist * u) + perp * wave;
                }

                Color glowCol = st == 0 ? prismPrimary : prismSecondary;
                Color midCol = st == 0 ? NMaximalistBeastTheatreProps.MoltenAmber : prismSecondary.Lerp(NMaximalistBeastTheatreProps.MoltenAmber, 0.45f);
                NMaximalistBeastTheatreProps.DrawLuminousPolyline(
                    this, pts, glowCol, midCol, NMaximalistBeastTheatreProps.GildedIvory,
                    st == 0 ? 1.55f : 1.20f, (st == 0 ? 0.84f : 0.66f) * strandFade);
            }

            // 14 shimmering acoustic dust motes -> 1 CanvasTriBatch icall (ZERO allocs!)
            const int dustCount = 14;
            _triBatch.Clear();
            for (int d = 0; d < dustCount; d++)
            {
                float s = (d + 0.5f) / dustCount;
                float u = Mathf.Lerp(packetTail, packetLead, s);
                float env = MathF.Sin(s * MathF.PI);
                float spread = Mathf.Lerp(16f, 82f, u) * env;
                float yOff = MathF.Sin(d * 2.39996f + p * 7.5f) * spread;
                Vector2 mPos = _from + fwd * (dist * u) + perp * yOff;
                float sz = (2.8f + (d % 3) * 1.3f) * env * strandFade;
                Color mCol = (d % 2 == 0) ? NMaximalistBeastTheatreProps.GildedIvory : prismSecondary;
                _triBatch.AddDisc(canvasRid, mPos, sz * 2.6f, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.MoltenAmber, 0.16f * env * strandFade), 12);
                _triBatch.AddFourPointStar(canvasRid, mPos, sz * 1.55f, p * 4.8f + d, NMaximalistBeastTheatreProps.WithAlpha(mCol, 0.82f * env * strandFade));
            }
            _triBatch.Flush(canvasRid);
        }

        // 3. 3 Perspective-Tilted Illuminated Gothic Rose-Window Sonic Wavefronts (zero per-frame float[] allocs!)
        float[] waveScaleMuls = _beat == 0 ? WaveScaleMulsBeat0 : WaveScaleMulsBeat1;
        _triBatch.Clear();
        for (int w = 0; w < WaveDelays.Length; w++)
        {
            float wp = (p - 0.04f - WaveDelays[w]) / 0.58f;
            if (wp <= 0.0f || wp >= 1.0f)
                continue;

            float u = ComputeWaveTravel(wp) * 1.04f;
            float wFade = Mathf.SmoothStep(0.0f, 0.10f, wp) * (1.0f - Mathf.SmoothStep(0.72f, 1.0f, wp));
            if (wFade <= 0.008f)
                continue;

            Vector2 center = _from + fwd * (dist * u);
            float ry = Mathf.Lerp(28f, 118f, u) * waveScaleMuls[w];
            float rx = ry * 0.27f;
            Color dispCol = (w % 2 == 0) ? prismPrimary : prismSecondary;
            float scallopPhase = p * 5.2f + w * 0.9f;

            NMaximalistBeastTheatreProps.DrawPerspectiveEllipticalBand(
                this, center - fwd * 5f, fwd, perp,
                rx * 1.05f, ry * 1.02f, 12f * wFade + 5.2f,
                -MathF.PI * 0.58f, MathF.PI * 0.58f, 24,
                NMaximalistBeastTheatreProps.WithAlpha(dispCol, (w == 0 ? 0.22f : 0.16f) * wFade));

            NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                this, center, fwd, perp, rx, ry,
                MathF.PI * 0.54f, MathF.PI * 1.46f, 24,
                dispCol, NMaximalistBeastTheatreProps.MoltenAmber, NMaximalistBeastTheatreProps.AntiqueGold,
                1.25f, 0.54f * wFade, scallopAmp: 0.024f, scallopFreq: 8f, scallopPhase: scallopPhase);

            NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                this, center, fwd, perp, rx, ry,
                -MathF.PI * 0.58f, MathF.PI * 0.58f, 34,
                dispCol, NMaximalistBeastTheatreProps.MoltenAmber, NMaximalistBeastTheatreProps.GildedIvory,
                w == 0 ? 2.35f : 1.85f, 0.96f * wFade, scallopAmp: 0.026f, scallopFreq: 8f, scallopPhase: scallopPhase);

            NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                this, center - fwd * 7f, fwd, perp, rx * 0.91f, ry * 0.91f,
                -MathF.PI * 0.52f, MathF.PI * 0.52f, 28,
                dispCol, dispCol.Lerp(NMaximalistBeastTheatreProps.MoltenAmber, 0.40f), NMaximalistBeastTheatreProps.GildedIvory,
                1.15f, 0.62f * wFade, scallopAmp: 0.018f, scallopFreq: 16f, scallopPhase: -scallopPhase);

            // 9 graduated luminous harmonic tick notches -> 6 DrawMultiline icalls (down from 27!)
            const int notchCount = 9;
            int majN = 0;
            int minN = 0;
            for (int n = 0; n < notchCount; n++)
            {
                float nAng = Mathf.Lerp(-MathF.PI * 0.46f, MathF.PI * 0.46f, n / (float)(notchCount - 1));
                (float sinN, float cosN) = MathF.SinCos(nAng);
                bool major = (n % 2) == 0;
                float mod = 1.0f + 0.026f * MathF.Cos(nAng * 8f + scallopPhase);
                Vector2 rimPt = center + fwd * (cosN * rx * mod) + perp * (sinN * ry * mod);
                float inScale = major ? 0.87f : 0.92f;
                Vector2 inPt = center + fwd * (cosN * rx * inScale) + perp * (sinN * ry * inScale);
                if (major)
                {
                    _majorNotchPts[majN * 2] = inPt;
                    _majorNotchPts[majN * 2 + 1] = rimPt;
                    majN++;
                }
                else
                {
                    _minorNotchPts[minN * 2] = inPt;
                    _minorNotchPts[minN * 2 + 1] = rimPt;
                    minN++;
                }
            }
            NMaximalistBeastTheatreProps.DrawLuminousMultiline(
                this, _majorNotchPts, dispCol, NMaximalistBeastTheatreProps.MoltenAmber, NMaximalistBeastTheatreProps.GildedIvory,
                1.25f, 0.72f * wFade);
            NMaximalistBeastTheatreProps.DrawLuminousMultiline(
                this, _minorNotchPts, dispCol, NMaximalistBeastTheatreProps.MoltenAmber, NMaximalistBeastTheatreProps.GildedIvory,
                0.85f, 0.48f * wFade);

            if (w < 2)
            {
                Vector2 topCrest = center + perp * ry;
                Vector2 botCrest = center - perp * ry;
                float crestR = (6.8f - w * 1.4f) * wFade;
                _triBatch.AddDisc(canvasRid, topCrest, crestR * 2.5f, NMaximalistBeastTheatreProps.WithAlpha(dispCol, 0.16f * wFade), 14);
                _triBatch.AddDisc(canvasRid, botCrest, crestR * 2.5f, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.MoltenAmber, 0.16f * wFade), 14);
                _triBatch.AddFourPointStar(
                    canvasRid, topCrest, crestR, p * 5f + w,
                    NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.GildedIvory, 0.90f * wFade));
                _triBatch.AddFourPointStar(
                    canvasRid, botCrest, crestR, -p * 5f + w,
                    NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.AntiqueGold, 0.86f * wFade));
            }
        }
        _triBatch.Flush(canvasRid);

        // 4. Radiant Hollow 8-Fold Stained-Glass Cathedral Chime Ring + 14 Jewel Flecks at Impact (p = 0.44..1.00)
        if (p >= 0.44f)
        {
            float ip = Mathf.Clamp((p - 0.44f) / 0.56f, 0f, 1f);
            float iEase = 1.0f - MathF.Pow(1.0f - ip, 2.3f);
            float iFade = Mathf.SmoothStep(0.0f, 0.12f, ip) * (1.0f - Mathf.SmoothStep(0.48f, 1.0f, ip));
            if (iFade > 0.008f)
            {
                float rOuter = Mathf.Lerp(26f, _beat == 0 ? 152f : 172f, iEase);
                float rInner = MathF.Min(rOuter - 5.2f, rOuter * 0.88f);

                NMaximalistBeastTheatreProps.DrawKaleidoscopeRoseRing(
                    this, _to, rOuter, rInner, 0f, MathF.Tau, 40,
                    NMaximalistBeastTheatreProps.WithAlpha(prismPrimary, 0.16f * iFade),
                    scallopAmp: 5.0f, spinPhase: ip * 1.15f);

                const int ringSegs = 48;
                Vector2[] chimePts = _chimeRingBuf;
                for (int i = 0; i <= ringSegs; i++)
                {
                    float ang = i * (MathF.Tau / ringSegs);
                    float r = rOuter + MathF.Cos(8f * (ang + ip * 1.15f)) * 4.8f;
                    (float sinA, float cosA) = MathF.SinCos(ang);
                    chimePts[i] = _to + new Vector2(cosA * r, sinA * r);
                }

                NMaximalistBeastTheatreProps.DrawLuminousPolyline(
                    this, chimePts, prismPrimary, NMaximalistBeastTheatreProps.MoltenAmber, NMaximalistBeastTheatreProps.GildedIvory,
                    1.95f, 0.90f * iFade);

                Vector2[] octPts = _octPtsBuf;
                float octR = rOuter * 0.78f;
                for (int i = 0; i <= 8; i++)
                {
                    float ang = (i % 8) * (MathF.Tau / 8f) - ip * 0.9f;
                    (float sinA, float cosA) = MathF.SinCos(ang);
                    octPts[i] = _to + new Vector2(cosA * octR, sinA * octR);
                }

                NMaximalistBeastTheatreProps.DrawLuminousPolyline(
                    this, octPts, prismSecondary, NMaximalistBeastTheatreProps.MoltenAmber, NMaximalistBeastTheatreProps.GildedIvory,
                    1.25f, 0.68f * iFade);

                // 14 glittering faceted jewel flecks & 4-point golden sparks -> 1 CanvasTriBatch + 1 DrawMultilineColors!
                const int fleckCount = 14;
                _triBatch.Clear();
                int rimSegCount = 0;
                Color rimCol = NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.AntiqueGold, 0.80f * iFade);
                for (int i = 0; i < fleckCount; i++)
                {
                    float fi = i;
                    float ang = fi * (MathF.Tau / fleckCount) + (_beat == 0 ? 0.18f : -0.22f);
                    float speed = 96f + (i % 3) * 34f;
                    (float sinA, float cosA) = MathF.SinCos(ang);
                    Vector2 fDir = new(cosA, sinA);
                    Vector2 fPos = _to + fDir * (24f + speed * iEase) + new Vector2(0f, ip * ip * 28f);

                    if (i % 3 == 0)
                    {
                        float sr = (6.4f + (i % 2) * 2.2f) * iFade;
                        _triBatch.AddDisc(canvasRid, fPos, sr * 2.3f, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.MoltenAmber, 0.16f * iFade), 14);
                        _triBatch.AddFourPointStar(
                            canvasRid, fPos, sr, ip * 4.5f + fi,
                            NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.GildedIvory, 0.92f * iFade));
                    }
                    else
                    {
                        Color jc = NMaximalistBeastTheatreProps.PickJewelColor(i + _beat);
                        NMaximalistBeastTheatreProps.AddFacetedJewelShardBatched(
                            _triBatch, canvasRid, _shardRimPts, _shardRimCols, ref rimSegCount,
                            fPos, fDir, (11.5f + (i % 3) * 3.2f) * iFade, (3.2f + (i % 2) * 1.1f) * iFade,
                            NMaximalistBeastTheatreProps.WithAlpha(jc, 0.84f * iFade),
                            rimCol);
                    }
                }
                _triBatch.Flush(canvasRid);
                if (rimSegCount > 0)
                    DrawMultilineColors(_shardRimPts.AsSpan(0, rimSegCount * 2), _shardRimCols.AsSpan(0, rimSegCount), 1.25f, true);
            }
        }
    }

    private static float ComputeWaveTravel(float t)
    {
        float clamped = Mathf.Clamp(t, 0f, 1f);
        return 1.0f - MathF.Pow(1.0f - clamped, 1.65f);
    }
}

/// <summary>
/// Move 2 (<c>WUNDERKAMMER_HOARD_MOVE</c>) Behind-Body Cathedral Rose-Window Projection &amp;
/// Painterly Antique-Gold Astrolabe Mandala (<see cref="NMaximalistBeastTheatreProps.PlayHoardBloomVfx"/>):
///   - Mounted STRICTLY behind the whale (<c>ZAsRelative = true, ZIndex = -1</c>; effective <c>-11</c> on the Boss creature) — ZERO opaque sprites
///     blocking the whale's face or torso!
///   - Translucent luminous stained-glass rose-window bloom with jewel petal radiance
///   - 3 counter-rotating softly-glowing antique burnished-gold (<c>#E6BE68</c>) astrolabe compass rings
///     with 24 graduated ticks &amp; 8 slender sunlit cathedral god-rays
///   - 20 ascending softly haloed manuscript gold-leaf harmonic star-sparks!
/// </summary>
public partial class NMaximalistHoardBloomVfx : Node2D
{
    private const float DurationSec = 0.96f;

    private float _elapsed;
    private float _redrawAccum;
    private float _currentP;
    private float? _deterministicProgress;
    private readonly Vector2[] _cardinalTickPts = new Vector2[16];
    private readonly Vector2[] _minorTickPts = new Vector2[32];
    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 3072);

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        if (_deterministicProgress.HasValue)
        {
            _currentP = _deterministicProgress.Value;
            QueueRedraw();
        }
    }

    public static NMaximalistHoardBloomVfx Create(Vector2 localPos)
    {
        var vfx = new NMaximalistHoardBloomVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = -1,
            ProcessMode = ProcessModeEnum.Inherit,
        };
        vfx.QueueRedraw();
        return vfx;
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
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            this.QueueFreeSafely();
            return;
        }

        _currentP = Mathf.Clamp(progress, 0f, 1f);
        if (ThingsPerfProfile.IsLowPerfEnabled)
        {
            _redrawAccum += dt;
            if (_redrawAccum < NRealismTheatreStage.LowPerfRedrawInterval)
                return;
            _redrawAccum = 0f;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _currentP;
        float a = Mathf.SmoothStep(0.0f, 0.14f, p) * (1.0f - Mathf.SmoothStep(0.58f, 1.0f, p));
        if (a <= 0.005f)
            return;

        Rid canvasRid = GetCanvasItem();
        float ease = 1.0f - MathF.Pow(1.0f - p, 2.3f);
        float baseR = Mathf.Lerp(102f, 342f, ease);
        float spin = p * 1.06f;

        // 0. Translucent cathedral rose-window ambient luminescence blooming behind the singing Leviathan
        NMaximalistBeastTheatreProps.DrawSoftRadialGlow(
            this, Vector2.Zero, baseR * 1.12f,
            NMaximalistBeastTheatreProps.AmethystGlass.Lerp(NMaximalistBeastTheatreProps.RubyCrimson, 0.50f),
            NMaximalistBeastTheatreProps.MoltenAmber,
            NMaximalistBeastTheatreProps.GildedIvory,
            0.34f * a);

        // 1. 8 dual-layer cathedral sunlit god-rays -> 1 CanvasTriBatch icall (ZERO allocs!)
        _triBatch.Clear();
        for (int r = 0; r < 8; r++)
        {
            float ang = r * (MathF.Tau / 8f) + spin * 0.42f;
            (float sinA, float cosA) = MathF.SinCos(ang);
            Vector2 axis = new(cosA, sinA);
            Vector2 perp = new(-sinA, cosA);
            float rayLen = baseR * (r % 2 == 0 ? 1.28f : 1.06f);
            float halfW = (r % 2 == 0 ? 16.0f : 10.5f) * a + 2.0f;
            float innerHalfW = MathF.Max(3.0f, halfW * 0.36f);
            Vector2 nearCenter = axis * (baseR * 0.22f);
            Vector2 farTip = axis * rayLen;
            Color outerRayCol = (r % 2 == 0)
                ? NMaximalistBeastTheatreProps.MoltenAmber
                : NMaximalistBeastTheatreProps.PickJewelColor(r);
            _triBatch.AddQuad(
                canvasRid,
                nearCenter + perp * (innerHalfW * 1.6f), farTip + perp * (halfW * 0.24f), farTip - perp * (halfW * 0.24f), nearCenter - perp * (innerHalfW * 1.6f),
                NMaximalistBeastTheatreProps.WithAlpha(outerRayCol, (r % 2 == 0 ? 0.085f : 0.065f) * a));
            _triBatch.AddQuad(
                canvasRid,
                nearCenter + perp * innerHalfW, farTip + perp * (halfW * 0.12f), farTip - perp * (halfW * 0.12f), nearCenter - perp * innerHalfW,
                NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.GildedIvory, (r % 2 == 0 ? 0.115f : 0.080f) * a));
        }
        _triBatch.Flush(canvasRid);

        // 2. 8-fold & 16-fold cathedral stained-glass rose-window petal projections (batched, ZERO allocs!)
        DrawCymaticPetalMandala(
            canvasRid,
            baseR * 0.96f, baseR * 0.76f,
            petalFreq: 8.0f, petalAmp: 0.078f,
            phase: spin * 1.10f,
            alpha: a, washAlpha: 0.19f,
            outlineWidth: 1.75f);

        DrawCymaticPetalMandala(
            canvasRid,
            baseR * 0.72f, baseR * 0.54f,
            petalFreq: 16.0f, petalAmp: 0.056f,
            phase: -spin * 1.35f,
            alpha: a, washAlpha: 0.16f,
            outlineWidth: 1.25f);

        // 3. 3 counter-rotating softly-glowing antique burnished-gold astrolabe rings + 24 ticks (batched!)
        float compassR = baseR * 1.04f;
        float midRingR = baseR * 0.87f;
        float innerRingR = baseR * 0.64f;

        NMaximalistBeastTheatreProps.DrawAntiqueGoldArc(this, Vector2.Zero, compassR, 0f, MathF.Tau, 76, 1.75f, a);
        NMaximalistBeastTheatreProps.DrawAntiqueGoldArc(this, Vector2.Zero, midRingR, 0f, MathF.Tau, 68, 1.25f, 0.82f * a);
        NMaximalistBeastTheatreProps.DrawLuminousArc(
            this, Vector2.Zero, innerRingR, 0f, MathF.Tau, 60,
            NMaximalistBeastTheatreProps.EmeraldGlass, NMaximalistBeastTheatreProps.MoltenAmber, NMaximalistBeastTheatreProps.AntiqueGold,
            1.15f, 0.68f * a);

        const int tickCount = 24;
        int cardIdx = 0;
        int minIdx = 0;
        for (int i = 0; i < tickCount; i++)
        {
            float ang = spin + i * (MathF.Tau / tickCount);
            (float sinA, float cosA) = MathF.SinCos(ang);
            Vector2 dir = new(cosA, sinA);
            if ((i % 3) == 0)
            {
                _cardinalTickPts[cardIdx * 2] = dir * (compassR - 14f);
                _cardinalTickPts[cardIdx * 2 + 1] = dir * (compassR + 10f);
                cardIdx++;
            }
            else
            {
                _minorTickPts[minIdx * 2] = dir * (compassR - 7f);
                _minorTickPts[minIdx * 2 + 1] = dir * (compassR + 3f);
                minIdx++;
            }
        }
        NMaximalistBeastTheatreProps.DrawAntiqueGoldMultiline(this, _cardinalTickPts, 1.55f, 0.94f * a);
        NMaximalistBeastTheatreProps.DrawAntiqueGoldMultiline(this, _minorTickPts, 1.0f, 0.62f * a);

        for (int sq = 0; sq < 2; sq++)
        {
            float baseAng = -spin * 0.90f + sq * (MathF.PI * 0.25f);
            Vector2[] sqPts = _bloomSqBuf;
            for (int k = 0; k <= 4; k++)
            {
                float ang = baseAng + (k % 4) * (MathF.PI * 0.5f);
                (float sinA, float cosA) = MathF.SinCos(ang);
                sqPts[k] = new Vector2(cosA * midRingR, sinA * midRingR);
            }

            NMaximalistBeastTheatreProps.DrawAntiqueGoldPolyline(this, sqPts, 1.15f, (sq == 0 ? 0.66f : 0.50f) * a);
        }

        // 4. 20 ascending softly haloed manuscript gold-leaf & stained-glass star sparks -> 1 CanvasTriBatch icall!
        const int sparkCount = 20;
        _triBatch.Clear();
        for (int i = 0; i < sparkCount; i++)
        {
            float fi = i;
            float ang = fi * (MathF.Tau / sparkCount) + spin * 0.55f;
            float dist = baseR * (0.68f + (i % 3) * 0.20f);
            (float sinA, float cosA) = MathF.SinCos(ang);
            Vector2 sp = new(
                cosA * dist + MathF.Sin(p * 6f + fi) * 7f,
                sinA * dist - p * (36f + (i % 4) * 14f));
            float sr = (4.8f + (i % 3) * 2.0f) * a;
            Color sc = (i % 3 == 0) ? NMaximalistBeastTheatreProps.GildedIvory : NMaximalistBeastTheatreProps.AntiqueGold;
            Color haloCol = (i % 4 == 0) ? NMaximalistBeastTheatreProps.PickJewelColor(i) : NMaximalistBeastTheatreProps.MoltenAmber;
            _triBatch.AddDisc(canvasRid, sp, sr * 2.4f, NMaximalistBeastTheatreProps.WithAlpha(haloCol, 0.16f * a), 14);
            _triBatch.AddFourPointStar(canvasRid, sp, sr * 1.40f, p * 4.2f + fi, NMaximalistBeastTheatreProps.WithAlpha(sc, 0.84f * a));
        }
        _triBatch.Flush(canvasRid);
    }

    private readonly Vector2[] _bloomSqBuf = new Vector2[5];
    private readonly Vector2[] _mandalaOuterBuf = new Vector2[57];
    private readonly Vector2[] _mandalaInnerBuf = new Vector2[57];

    private void DrawCymaticPetalMandala(
        Rid canvasRid,
        float rOuterBase,
        float rInnerBase,
        float petalFreq,
        float petalAmp,
        float phase,
        float alpha,
        float washAlpha,
        float outlineWidth)
    {
        const int segs = 56;
        Vector2[] outerPts = _mandalaOuterBuf;
        Vector2[] innerPts = _mandalaInnerBuf;

        for (int i = 0; i <= segs; i++)
        {
            float ang = i * (MathF.Tau / segs);
            float cosMod = MathF.Cos(petalFreq * ang + phase);
            float rOut = MathF.Max(10.0f, rOuterBase * (1.0f + petalAmp * cosMod));
            float rIn = Mathf.Clamp(rInnerBase * (1.0f + petalAmp * 0.45f * cosMod), 2.0f, rOut - 5.2f);
            (float sinA, float cosA) = MathF.SinCos(ang);
            Vector2 dir = new(cosA, sinA);
            outerPts[i] = dir * rOut;
            innerPts[i] = dir * rIn;
        }

        // 56 translucent jewel-stained cathedral rose-window petals -> 1 CanvasTriBatch icall (ZERO allocs!)
        _triBatch.Clear();
        float fillAlpha = washAlpha * alpha;
        for (int i = 0; i < segs; i++)
        {
            Color petalCol = (i % 7 == 0)
                ? NMaximalistBeastTheatreProps.MoltenAmber
                : NMaximalistBeastTheatreProps.PickJewelColor(i / 3);
            _triBatch.AddQuad(
                canvasRid,
                outerPts[i], outerPts[i + 1], innerPts[i + 1], innerPts[i],
                NMaximalistBeastTheatreProps.WithAlpha(petalCol, fillAlpha));
        }
        _triBatch.Flush(canvasRid);

        NMaximalistBeastTheatreProps.DrawAntiqueGoldPolyline(this, outerPts, outlineWidth, 0.92f * alpha);
        NMaximalistBeastTheatreProps.DrawAntiqueGoldPolyline(this, innerPts, outlineWidth * 0.68f, 0.62f * alpha);
    }
}

/// <summary>
/// Move 3 (<c>KALEIDOSCOPE_FINALE_MOVE</c>) Two-Phase Throat-Vortex Vacuum Inhale -> Full-Corridor
/// Cathedral Pipe-Organ Harmonic Resonance Cannon (<see cref="NMaximalistBeastTheatreProps.PlayOrganSonicCannonVfx"/> /
/// <see cref="NMaximalistBeastTheatreProps.PlayKaleidoscopeFinaleVfx"/>):
///   - ZERO bead-string sprites, ZERO giant opaque sticker pile hiding Ironclad!
///   - Phase A (<c>0.00..0.30</c>, ~<c>0.372s</c> matching <c>0.42s -> 0.78s</c>): 14 curving inward
///     vacuum streamlines + 26 accelerating jewel/gold dust motes + 2 contracting astrolabe focusing rings
///     collapsing into a blazing incandescent pale-gold vocal singularity right inside the whale's open jaws!
///   - Phase B (<c>0.30..1.00</c>): Full-corridor layered soft-feathered horizontal cathedral beam +
///     3 counter-phased sinusoidal standing-wave harmonic chords (gold, ruby, emerald) + 7 perspective-tilted
///     elliptical cymatic sound rings rocketing mouth-to-player + mouth recoil shock collar + hollow
///     stained-glass prism impact resonance leaving Ironclad heroically silhouetted in golden cathedral light!
/// </summary>
public partial class NMaximalistKaleidoscopeFinaleVfx : Node2D
{
    public const float DurationSec = 1.24f;
    public const float ChargeEndProgress = 0.30f;

    private Vector2 _from;
    private Vector2 _to;
    private Vector2 _cachedMouthLocal;
    private float _elapsed;
    private float _redrawAccum;
    private float _currentP;
    private bool _impactShakeFired;
    private float? _deterministicProgress;
    private NCreature? _sourceBoss;

    private void RefreshCachedMouthLocal()
    {
        _cachedMouthLocal = NStarryBeastVfx.ResolveLiveMouthLocal(this, _sourceBoss, _from);
    }

    internal void BindSourceBoss(NCreature? bossNode)
    {
        _sourceBoss = bossNode;
        if (IsInsideTree())
            RefreshCachedMouthLocal();
    }

    public override void _Ready()
    {
        RefreshCachedMouthLocal();
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        if (_deterministicProgress.HasValue)
        {
            _currentP = _deterministicProgress.Value;
            RefreshCachedMouthLocal();
            QueueRedraw();
        }
    }

    public static NMaximalistKaleidoscopeFinaleVfx Create(Vector2 fromLocal, Vector2 toLocal)
    {
        Vector2 delta = toLocal - fromLocal;
        if (delta.LengthSquared() < 16f)
        {
            toLocal = fromLocal + new Vector2(-632f, 134f);
        }

        var vfx = new NMaximalistKaleidoscopeFinaleVfx
        {
            Position = Vector2.Zero,
            ZAsRelative = true,
            ZIndex = 6,
            ProcessMode = ProcessModeEnum.Inherit,
            _from = fromLocal,
            _to = toLocal,
            _cachedMouthLocal = fromLocal,
        };
        vfx.QueueRedraw();
        return vfx;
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
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            this.QueueFreeSafely();
            return;
        }

        bool justErupted = false;
        if (!_impactShakeFired && progress >= ChargeEndProgress)
        {
            _impactShakeFired = true;
            justErupted = true;
            NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
        }

        _currentP = Mathf.Clamp(progress, 0f, 1f);
        if (!justErupted && ThingsPerfProfile.IsLowPerfEnabled)
        {
            _redrawAccum += dt;
            if (_redrawAccum < NRealismTheatreStage.LowPerfRedrawInterval)
                return;
            _redrawAccum = 0f;
        }
        else
        {
            _redrawAccum = 0f;
        }

        RefreshCachedMouthLocal();
        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _currentP;
        Rid canvasRid = GetCanvasItem();
        Vector2 mouthNow = _cachedMouthLocal;
        Vector2 delta = _to - mouthNow;
        float dist = MathF.Max(delta.Length(), 48f);
        Vector2 fwd = delta / dist;
        Vector2 perp = new(-fwd.Y, fwd.X);

        if (p < ChargeEndProgress)
        {
            DrawPhaseAVacuumInhale(canvasRid, p / ChargeEndProgress, mouthNow, fwd, perp);
        }
        else
        {
            float bp = Mathf.Clamp((p - ChargeEndProgress) / (1.0f - ChargeEndProgress), 0f, 1f);
            DrawPhaseBOrganCannon(canvasRid, bp, mouthNow, dist, fwd, perp);
        }
    }

    private void DrawPhaseAVacuumInhale(Rid canvasRid, float cp, Vector2 mouthNow, Vector2 fwd, Vector2 perp)
    {
        float fadeIn = Mathf.SmoothStep(0.0f, 0.14f, cp);
        if (fadeIn <= 0.005f)
            return;

        float accel = cp * cp;
        float rem = 1.0f - cp;

        // 0. Layered breathing golden-emerald-sapphire cathedral light-vortex INSIDE the open throat cavity
        float glowR = Mathf.Lerp(54f, 128f, MathF.Pow(cp, 0.85f));
        NMaximalistBeastTheatreProps.DrawSoftRadialGlow(
            this, mouthNow, glowR,
            NMaximalistBeastTheatreProps.SapphireGlass.Lerp(NMaximalistBeastTheatreProps.EmeraldGlass, 0.45f),
            NMaximalistBeastTheatreProps.MoltenAmber,
            NMaximalistBeastTheatreProps.GildedIvory,
            (0.42f + 0.42f * cp) * fadeIn);

        // 1. 16 tapered feathered light-filaments x 12 segs x 3 optical passes (576 AA DrawLines -> 1 SINGLE CanvasItemAddTriangleArray icall!)
        const int streamCount = 16;
        const int segs = 12;
        const int ringCount = segs + 1;
        float bloomScale = 0.85f + 0.30f * cp;
        float midScale = 0.85f + 0.25f * cp;

        // Precompute stream-invariant width taper arrays once per frame
        for (int k = 0; k < ringCount; k++)
        {
            float u = k / (float)segs;
            _vortexOuterW[k] = Mathf.Lerp(6.4f, 3.8f, u) * bloomScale;
            _vortexMidW[k] = Mathf.Lerp(2.4f, 2.8f, u) * midScale;
            _vortexCoreW[k] = Mathf.Lerp(0.85f, 1.85f, u);
        }

        _triBatch.Clear();
        for (int i = 0; i < streamCount; i++)
        {
            float fi = i;
            float baseAng = fi * (MathF.Tau / streamCount) + cp * 2.55f;
            float rOuter = Mathf.Lerp(286f + (i % 4) * 32f, 52f, accel);
            float rInner = MathF.Max(6f, rOuter - Mathf.Lerp(112f, 44f, cp));
            float spiralDir = (i % 2 == 0) ? 1f : -1f;
            Color jewelTint = NMaximalistBeastTheatreProps.PickJewelColor(i);

            Vector2[] pts = _vortexStreamBuf;
            for (int k = 0; k < ringCount; k++)
            {
                float u = k / (float)segs;
                float r = Mathf.Lerp(rOuter, rInner, MathF.Pow(u, 0.88f));
                float spiralAng = baseAng + MathF.Pow(u, 1.15f) * 0.82f * spiralDir;
                (float sinS, float cosS) = MathF.SinCos(spiralAng);
                pts[k] = mouthNow + new Vector2(cosS * r, sinS * r) + fwd * (22f * (1f - u) * rem);

                float tailFade = Mathf.SmoothStep(0.0f, 0.35f, u);
                float headHot = MathF.Pow(u, 1.35f);
                Color outerCol = jewelTint.Lerp(NMaximalistBeastTheatreProps.MoltenAmber, u * 0.45f);
                Color midCol = jewelTint.Lerp(NMaximalistBeastTheatreProps.MoltenAmber, 0.35f + 0.55f * u);
                Color coreCol = NMaximalistBeastTheatreProps.MoltenAmber.Lerp(NMaximalistBeastTheatreProps.GildedIvory, 0.35f + 0.65f * headHot);

                _vortexOuterCol[k] = NMaximalistBeastTheatreProps.WithAlpha(outerCol, (0.11f + 0.14f * u) * tailFade * fadeIn);
                _vortexMidCol[k] = NMaximalistBeastTheatreProps.WithAlpha(midCol, (0.24f + 0.26f * u) * tailFade * fadeIn);
                _vortexCoreCol[k] = NMaximalistBeastTheatreProps.WithAlpha(coreCol, (0.34f + 0.60f * headHot) * tailFade * fadeIn);
            }

            NRealismTheatreStage.CanvasTriBatch.ComputePolylineNormals(pts, _vortexNormBuf, ringCount);
            _triBatch.AddFeatheredPolylineRibbon(canvasRid, pts, _vortexNormBuf, _vortexOuterW, _vortexOuterCol, ringCount);
            _triBatch.AddFeatheredPolylineRibbon(canvasRid, pts, _vortexNormBuf, _vortexMidW, _vortexMidCol, ringCount);
            _triBatch.AddFeatheredPolylineRibbon(canvasRid, pts, _vortexNormBuf, _vortexCoreW, _vortexCoreCol, ringCount);
        }
        _triBatch.Flush(canvasRid);

        // 2. 2 contracting multi-pass glowing astrolabe focus rings with 20 fine radial compass ticks (60 DrawLines -> 6 DrawMultiline!)
        float rFocusA = Mathf.Lerp(218f, 26f, MathF.Pow(cp, 1.42f));
        float rFocusB = Mathf.Lerp(150f, 16f, MathF.Pow(cp, 1.28f));

        NMaximalistBeastTheatreProps.DrawLuminousArc(
            this, mouthNow, rFocusA, 0f, MathF.Tau, 60,
            NMaximalistBeastTheatreProps.SapphireGlass.Lerp(NMaximalistBeastTheatreProps.AmethystGlass, 0.50f),
            NMaximalistBeastTheatreProps.MoltenAmber,
            NMaximalistBeastTheatreProps.GildedIvory,
            1.45f + 0.55f * cp, (0.58f + 0.36f * cp) * fadeIn);

        NMaximalistBeastTheatreProps.DrawLuminousArc(
            this, mouthNow, rFocusB, 0f, MathF.Tau, 52,
            NMaximalistBeastTheatreProps.EmeraldGlass,
            NMaximalistBeastTheatreProps.MoltenAmber,
            NMaximalistBeastTheatreProps.GildedIvory,
            1.15f + 0.45f * cp, (0.50f + 0.42f * cp) * fadeIn);

        const int tickCount = 20;
        int majT = 0;
        int minT = 0;
        float majInner = MathF.Max(8f, rFocusA - 15f);
        float minInner = MathF.Max(8f, rFocusA - 8.5f);
        for (int t = 0; t < tickCount; t++)
        {
            float ang = t * (MathF.Tau / tickCount) - cp * 2.2f;
            (float sinA, float cosA) = MathF.SinCos(ang);
            Vector2 dir = new(cosA, sinA);
            if ((t % 5) == 0)
            {
                _phaseAMajorTickPts[majT * 2] = mouthNow + dir * rFocusA;
                _phaseAMajorTickPts[majT * 2 + 1] = mouthNow + dir * majInner;
                majT++;
            }
            else
            {
                _phaseAMinorTickPts[minT * 2] = mouthNow + dir * rFocusA;
                _phaseAMinorTickPts[minT * 2 + 1] = mouthNow + dir * minInner;
                minT++;
            }
        }
        NMaximalistBeastTheatreProps.DrawLuminousMultiline(
            this, _phaseAMajorTickPts,
            NMaximalistBeastTheatreProps.SapphireGlass,
            NMaximalistBeastTheatreProps.MoltenAmber,
            NMaximalistBeastTheatreProps.GildedIvory,
            1.25f, 0.78f * fadeIn);
        NMaximalistBeastTheatreProps.DrawLuminousMultiline(
            this, _phaseAMinorTickPts,
            NMaximalistBeastTheatreProps.SapphireGlass,
            NMaximalistBeastTheatreProps.MoltenAmber,
            NMaximalistBeastTheatreProps.GildedIvory,
            0.85f, 0.52f * fadeIn);

        // 3. 32 glittering gold-leaf & stained-glass diamond sparks -> 2 DrawMultilineColors + 1 CanvasTriBatch (160 icalls -> 3!)
        const int moteCount = 32;
        int activeMotes = 0;
        _triBatch.Clear();
        for (int i = 0; i < moteCount; i++)
        {
            float fi = i;
            float phase = (cp * 1.48f + (i * 0.059f)) % 1.0f;
            float mAccel = phase * phase;
            float ang = fi * 2.39996f + phase * 1.48f;
            float rad = Mathf.Lerp(296f + (i % 4) * 28f, 9f, mAccel);
            (float sinA, float cosA) = MathF.SinCos(ang);
            Vector2 dir = new(cosA, sinA);
            Vector2 pos = mouthNow + dir * rad;
            float mAlpha = Mathf.SmoothStep(0.0f, 0.16f, phase) * (1.0f - Mathf.SmoothStep(0.88f, 1.0f, phase)) * fadeIn;
            if (mAlpha <= 0.01f)
                continue;

            Color mc = (i % 3 == 0) ? NMaximalistBeastTheatreProps.MoltenAmber : NMaximalistBeastTheatreProps.PickJewelColor(i);
            float streakLen = Mathf.Lerp(8f, 26f, mAccel);
            _phaseAMoteOuterPts[activeMotes * 2] = pos;
            _phaseAMoteOuterPts[activeMotes * 2 + 1] = pos + dir * streakLen;
            _phaseAMoteOuterCols[activeMotes] = NMaximalistBeastTheatreProps.WithAlpha(mc, 0.22f * mAlpha);

            _phaseAMoteInnerPts[activeMotes * 2] = pos;
            _phaseAMoteInnerPts[activeMotes * 2 + 1] = pos + dir * (streakLen * 0.85f);
            _phaseAMoteInnerCols[activeMotes] = NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.GildedIvory, 0.72f * mAlpha);
            activeMotes++;

            _triBatch.AddDisc(canvasRid, pos, 5.2f + 2.2f * mAccel, NMaximalistBeastTheatreProps.WithAlpha(mc, 0.22f * mAlpha), 12);
            _triBatch.AddFourPointStar(
                canvasRid, pos, 3.4f + 2.4f * mAccel, cp * 5.0f + fi,
                NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.GildedIvory, 0.90f * mAlpha));
        }
        if (activeMotes > 0)
        {
            DrawMultilineColors(_phaseAMoteOuterPts.AsSpan(0, activeMotes * 2), _phaseAMoteOuterCols.AsSpan(0, activeMotes), 4.2f, true);
            DrawMultilineColors(_phaseAMoteInnerPts.AsSpan(0, activeMotes * 2), _phaseAMoteInnerCols.AsSpan(0, activeMotes), 1.25f, true);
        }
        _triBatch.Flush(canvasRid);

        // 4. Refined incandescent vocal singularity core + slender lens-flare cross (batched!)
        float coreR = Mathf.Lerp(12f, 44f, accel);
        NMaximalistBeastTheatreProps.DrawSoftRadialGlow(
            this, mouthNow, coreR * 1.65f,
            NMaximalistBeastTheatreProps.AmethystGlass,
            NMaximalistBeastTheatreProps.MoltenAmber,
            NMaximalistBeastTheatreProps.GildedIvory,
            0.94f * fadeIn);

        float flareLen = coreR * 1.95f;
        float flareAlpha = 0.84f * fadeIn;
        _triBatch.Clear();
        for (int r = 0; r < 4; r++)
        {
            float rAng = cp * 2.6f + r * (MathF.PI * 0.25f);
            bool even = (r % 2) == 0;
            float len = even ? flareLen : flareLen * 0.62f;
            (float sinR, float cosR) = MathF.SinCos(rAng);
            Vector2 axis = new(cosR, sinR);
            Vector2 p0 = mouthNow - axis * len;
            Vector2 p1 = mouthNow + axis * len;
            Color gCol = even ? NMaximalistBeastTheatreProps.SapphireGlass : NMaximalistBeastTheatreProps.EmeraldGlass;
            float cw = even ? 1.55f : 1.05f;
            _triBatch.AddFeatheredSegment(canvasRid, p0, p1, cw * 4.5f, NMaximalistBeastTheatreProps.WithAlpha(gCol, flareAlpha * 0.14f));
            _triBatch.AddFeatheredSegment(canvasRid, p0, p1, cw * 2.1f, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.MoltenAmber, flareAlpha * 0.36f));
            _triBatch.AddFeatheredSegment(canvasRid, p0, p1, cw, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.GildedIvory, flareAlpha * 0.92f));
        }
        _triBatch.Flush(canvasRid);

        // Perspective luminous throat-collar preview right before discharge (cp = 0.72..1.00)
        if (cp >= 0.72f)
        {
            float flash = (cp - 0.72f) / 0.28f;
            NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                this, mouthNow, fwd, perp,
                16f + 10f * flash, 56f + 28f * flash,
                0f, MathF.Tau, 44,
                NMaximalistBeastTheatreProps.SapphireGlass,
                NMaximalistBeastTheatreProps.MoltenAmber,
                NMaximalistBeastTheatreProps.GildedIvory,
                2.0f, 0.90f * flash, scallopAmp: 0.020f, scallopFreq: 8f, scallopPhase: cp * 6f);
        }
    }

    private void DrawPhaseBOrganCannon(Rid canvasRid, float bp, Vector2 mouthNow, float dist, Vector2 fwd, Vector2 perp)
    {
        float beamEnv = Mathf.SmoothStep(0.0f, 0.06f, bp) * (1.0f - Mathf.SmoothStep(0.62f, 1.0f, bp));
        if (beamEnv <= 0.004f)
            return;

        float reach = 1.0f - MathF.Pow(1.0f - Mathf.Clamp(bp / 0.12f, 0f, 1f), 3.0f);
        float solidLen = (dist + 18f) * reach;
        float featherLen = 142f * reach;
        float totalLen = solidLen + featherLen;
        float organPulse = 1.0f + 0.075f * MathF.Sin(bp * 46f);

        // 1. Multi-Pass Cathedral Pipe-Organ Radiance (each beam is now 1 triangle-array icall, ZERO allocs!)
        NMaximalistBeastTheatreProps.DrawTaperedFeatheredBeam(
            this, mouthNow, fwd, perp, solidLen, featherLen,
            44f * beamEnv * organPulse, 88f * beamEnv * organPulse,
            NMaximalistBeastTheatreProps.AmethystGlass.Lerp(NMaximalistBeastTheatreProps.SapphireGlass, 0.45f),
            0.12f * beamEnv);

        NMaximalistBeastTheatreProps.DrawTaperedFeatheredBeam(
            this, mouthNow + perp * (17f * beamEnv), fwd, perp, solidLen, featherLen * 0.92f,
            16f * beamEnv, 36f * beamEnv,
            NMaximalistBeastTheatreProps.EmeraldGlass, 0.10f * beamEnv);
        NMaximalistBeastTheatreProps.DrawTaperedFeatheredBeam(
            this, mouthNow - perp * (17f * beamEnv), fwd, perp, solidLen, featherLen * 0.92f,
            16f * beamEnv, 36f * beamEnv,
            NMaximalistBeastTheatreProps.RubyCrimson, 0.10f * beamEnv);

        NMaximalistBeastTheatreProps.DrawTaperedFeatheredBeam(
            this, mouthNow, fwd, perp, solidLen, featherLen * 0.94f,
            23f * beamEnv * organPulse, 42f * beamEnv * organPulse,
            NMaximalistBeastTheatreProps.MoltenAmber, 0.34f * beamEnv);

        NMaximalistBeastTheatreProps.DrawTaperedFeatheredBeam(
            this, mouthNow, fwd, perp, solidLen, featherLen * 0.82f,
            9.0f * beamEnv * organPulse, 14.0f * beamEnv * organPulse,
            NMaximalistBeastTheatreProps.GildedIvory, 0.90f * beamEnv);

        // 1e. Luminous feathered axis filament dissolving smoothly across the tail (21 DrawLines -> 1 CanvasTriBatch!)
        DrawFeatheredAxisLine(canvasRid, mouthNow, fwd, perp, solidLen, featherLen * 0.85f, beamEnv);

        // 2. 3 Multi-Pass Glowing Standing-Wave Harmonic Sine Ribbons (90 tail DrawLines -> 3 batched feathered ribbons!)
        DrawLuminousHarmonicChord(canvasRid, mouthNow, fwd, perp, solidLen, featherLen, bp,
            cycles: 3.6f, speed: 36f, phaseOff: 0.0f,
            ampMouth: 15f, ampFar: 54f,
            glowColor: NMaximalistBeastTheatreProps.SapphireGlass,
            midColor: NMaximalistBeastTheatreProps.MoltenAmber,
            coreColor: NMaximalistBeastTheatreProps.GildedIvory,
            alpha: 0.92f * beamEnv, coreWidth: 2.1f);
        DrawLuminousHarmonicChord(canvasRid, mouthNow, fwd, perp, solidLen, featherLen, bp,
            cycles: 5.4f, speed: 44f, phaseOff: 2.09f,
            ampMouth: 12f, ampFar: 44f,
            glowColor: NMaximalistBeastTheatreProps.RubyCrimson,
            midColor: NMaximalistBeastTheatreProps.RubyCrimson.Lerp(NMaximalistBeastTheatreProps.MoltenAmber, 0.35f),
            coreColor: NMaximalistBeastTheatreProps.GildedIvory.Lerp(NMaximalistBeastTheatreProps.RubyCrimson, 0.22f),
            alpha: 0.82f * beamEnv, coreWidth: 1.65f);
        DrawLuminousHarmonicChord(canvasRid, mouthNow, fwd, perp, solidLen, featherLen, bp,
            cycles: 7.2f, speed: 52f, phaseOff: 4.18f,
            ampMouth: 10f, ampFar: 36f,
            glowColor: NMaximalistBeastTheatreProps.EmeraldGlass,
            midColor: NMaximalistBeastTheatreProps.EmeraldGlass.Lerp(NMaximalistBeastTheatreProps.MoltenAmber, 0.30f),
            coreColor: NMaximalistBeastTheatreProps.GildedIvory.Lerp(NMaximalistBeastTheatreProps.EmeraldGlass, 0.22f),
            alpha: 0.80f * beamEnv, coreWidth: 1.50f);

        // 3. 7 Smoothly Anti-Aliased Multi-Pass Perspective Cymatic Sound Rings (crest glints batched into 1 CanvasTriBatch!)
        const int ringCount = 7;
        _triBatch.Clear();
        for (int r = 0; r < ringCount; r++)
        {
            float u = (bp * 1.48f + r * (1.0f / ringCount)) % 1.04f;
            if (u > reach || u < 0.025f)
                continue;

            float rFade = Mathf.SmoothStep(0.025f, 0.12f, u) * (1.0f - Mathf.SmoothStep(0.78f, 1.02f, u)) * beamEnv;
            if (rFade <= 0.008f)
                continue;

            Vector2 center = mouthNow + fwd * (totalLen * u);
            float ry = Mathf.Lerp(36f, 120f, u);
            float rx = ry * 0.25f;
            Color jewelTrim = NMaximalistBeastTheatreProps.PickJewelColor(r);

            NMaximalistBeastTheatreProps.DrawPerspectiveEllipticalBand(
                this, center - fwd * 4f, fwd, perp,
                rx * 1.04f, ry * 1.02f, 9.5f,
                -MathF.PI * 0.56f, MathF.PI * 0.56f, 26,
                NMaximalistBeastTheatreProps.WithAlpha(jewelTrim, 0.20f * rFade));

            NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                this, center, fwd, perp, rx, ry, 0f, MathF.Tau, 56,
                jewelTrim, NMaximalistBeastTheatreProps.MoltenAmber, NMaximalistBeastTheatreProps.GildedIvory,
                1.95f, 0.90f * rFade, scallopAmp: 0.022f, scallopFreq: 8f, scallopPhase: bp * 7.5f + r);

            NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                this, center, fwd, perp, rx * 0.84f, ry * 0.84f, 0f, MathF.Tau, 44,
                jewelTrim, jewelTrim.Lerp(NMaximalistBeastTheatreProps.MoltenAmber, 0.50f), NMaximalistBeastTheatreProps.GildedIvory,
                1.05f, 0.60f * rFade);

            Vector2 topCrest = center + perp * ry;
            Vector2 botCrest = center - perp * ry;
            _triBatch.AddDisc(canvasRid, topCrest, 7.5f * rFade, NMaximalistBeastTheatreProps.WithAlpha(jewelTrim, 0.20f * rFade), 12);
            _triBatch.AddDisc(canvasRid, botCrest, 7.5f * rFade, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.MoltenAmber, 0.20f * rFade), 12);
            _triBatch.AddFourPointStar(canvasRid, topCrest, 5.2f * rFade, bp * 5f + r, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.GildedIvory, 0.86f * rFade));
            _triBatch.AddFourPointStar(canvasRid, botCrest, 5.2f * rFade, -bp * 5f + r, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.GildedIvory, 0.82f * rFade));
        }
        _triBatch.Flush(canvasRid);

        // 4. Throat Muzzle Acoustic Collar blazing dead-center inside the whale's roaring vortex at mouthNow
        float collarEase = 1.0f - MathF.Pow(1.0f - Mathf.Clamp(bp / 0.42f, 0f, 1f), 2.3f);
        float collarFade = (1.0f - Mathf.SmoothStep(0.32f, 0.88f, bp));
        if (collarFade > 0.008f)
        {
            NMaximalistBeastTheatreProps.DrawSoftRadialGlow(
                this, mouthNow, Mathf.Lerp(52f, 92f, collarEase),
                NMaximalistBeastTheatreProps.SapphireGlass,
                NMaximalistBeastTheatreProps.MoltenAmber,
                NMaximalistBeastTheatreProps.GildedIvory,
                0.76f * collarFade);

            float cRy = Mathf.Lerp(40f, 138f, collarEase);
            float cRx = cRy * 0.28f;
            NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                this, mouthNow, fwd, perp, cRx, cRy, 0f, MathF.Tau, 48,
                NMaximalistBeastTheatreProps.SapphireGlass,
                NMaximalistBeastTheatreProps.MoltenAmber,
                NMaximalistBeastTheatreProps.GildedIvory,
                2.2f, 0.92f * collarFade, scallopAmp: 0.024f, scallopFreq: 8f, scallopPhase: -bp * 6.5f);
            NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                this, mouthNow - fwd * 12f, fwd, perp, cRx * 0.80f, cRy * 0.80f, 0f, MathF.Tau, 40,
                NMaximalistBeastTheatreProps.EmeraldGlass,
                NMaximalistBeastTheatreProps.MoltenAmber,
                NMaximalistBeastTheatreProps.GildedIvory,
                1.35f, 0.72f * collarFade);

            // 12 softly feathered golden acoustic corona rays -> 3 multiline icalls (down from 36!)
            float coronaAlpha = 0.66f * collarFade;
            float rInC = 20f + 14f * collarEase;
            float rOutC = 52f + 46f * collarEase;
            for (int c = 0; c < 12; c++)
            {
                float cAng = c * (MathF.Tau / 12f) + bp * 1.8f;
                (float sinC, float cosC) = MathF.SinCos(cAng);
                Vector2 cDir = new(cosC, sinC);
                _coronaPts[c * 2] = mouthNow + cDir * rInC;
                _coronaPts[c * 2 + 1] = mouthNow + cDir * rOutC;
                _coronaGlowCols[c] = NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.PickJewelColor(c), coronaAlpha * 0.14f);
            }
            DrawMultilineColors(_coronaPts, _coronaGlowCols, 1.25f * 4.5f, true);
            DrawMultiline(_coronaPts, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.MoltenAmber, coronaAlpha * 0.36f), 1.25f * 2.1f, true);
            DrawMultiline(_coronaPts, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.GildedIvory, coronaAlpha * 0.92f), 1.25f, true);
        }

        // 4b. Shimmering acoustic mist motes sparkling through the feathered beam tail -> 1 CanvasTriBatch icall!
        const int mistMotes = 14;
        _triBatch.Clear();
        for (int m = 0; m < mistMotes; m++)
        {
            float u = (bp * 1.75f + m * (1.0f / mistMotes)) % 1.0f;
            float along = solidLen * 0.72f + (totalLen - solidLen * 0.72f) * u;
            float spread = (1.0f - u * 0.55f) * 62f;
            float lateral = MathF.Sin(m * 2.39996f + bp * 8.5f) * spread;
            float mFade = MathF.Sin(u * MathF.PI) * beamEnv;
            if (mFade <= 0.01f)
                continue;

            Vector2 mPos = mouthNow + fwd * along + perp * lateral;
            Color mCol = (m % 2 == 0) ? NMaximalistBeastTheatreProps.GildedIvory : NMaximalistBeastTheatreProps.PickJewelColor(m);
            float sz = (3.4f + (m % 3) * 1.4f) * mFade;
            _triBatch.AddDisc(canvasRid, mPos, sz * 2.5f, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.MoltenAmber, 0.16f * mFade), 12);
            _triBatch.AddFourPointStar(canvasRid, mPos, sz * 1.55f, bp * 5.2f + m, NMaximalistBeastTheatreProps.WithAlpha(mCol, 0.86f * mFade));
        }
        _triBatch.Flush(canvasRid);

        // 5. Radiant Hollow Stained-Glass Rose Starburst at _to
        if (bp >= 0.06f)
        {
            float ip = Mathf.Clamp((bp - 0.06f) / 0.94f, 0f, 1f);
            float iEase = 1.0f - MathF.Pow(1.0f - ip, 2.4f);
            float iFade = Mathf.SmoothStep(0.0f, 0.08f, ip) * (1.0f - Mathf.SmoothStep(0.54f, 1.0f, ip));
            if (iFade > 0.008f)
            {
                float outerR = Mathf.Lerp(36f, 218f, iEase);
                float outerIn = MathF.Min(outerR - 5.5f, outerR * 0.88f);

                NMaximalistBeastTheatreProps.DrawKaleidoscopeRoseRing(
                    this, _to, outerR, outerIn, 0f, MathF.Tau, 48,
                    NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.MoltenAmber, 0.15f * iFade),
                    scallopAmp: 6.2f, spinPhase: ip * 1.25f);

                const int segs = 56;
                Vector2[] outerRingPts = _finaleOuterRingBuf;
                for (int i = 0; i <= segs; i++)
                {
                    float ang = i * (MathF.Tau / segs);
                    float r = outerR + MathF.Cos(8f * (ang + ip * 1.25f)) * 6.0f;
                    (float sinA, float cosA) = MathF.SinCos(ang);
                    outerRingPts[i] = _to + new Vector2(cosA * r, sinA * r);
                }

                NMaximalistBeastTheatreProps.DrawLuminousPolyline(
                    this, outerRingPts,
                    NMaximalistBeastTheatreProps.RubyCrimson.Lerp(NMaximalistBeastTheatreProps.AmethystGlass, 0.45f),
                    NMaximalistBeastTheatreProps.MoltenAmber,
                    NMaximalistBeastTheatreProps.GildedIvory,
                    2.05f, 0.92f * iFade);

                float octR = outerR * 0.72f;
                Vector2[] octPts = _finaleOctBuf;
                for (int i = 0; i <= 8; i++)
                {
                    float ang = (i % 8) * (MathF.Tau / 8f) - ip * 1.10f;
                    (float sinA, float cosA) = MathF.SinCos(ang);
                    octPts[i] = _to + new Vector2(cosA * octR, sinA * octR);
                }

                NMaximalistBeastTheatreProps.DrawLuminousPolyline(
                    this, octPts,
                    NMaximalistBeastTheatreProps.SapphireGlass,
                    NMaximalistBeastTheatreProps.MoltenAmber,
                    NMaximalistBeastTheatreProps.GildedIvory,
                    1.35f, 0.74f * iFade);

                // 8 dual-layer starburst rays + 24 glittering shards & sparks -> 1 CanvasTriBatch + 1 DrawMultilineColors!
                _triBatch.Clear();
                for (int r = 0; r < 8; r++)
                {
                    float rAng = r * (MathF.Tau / 8f) + ip * 0.52f;
                    (float sinR, float cosR) = MathF.SinCos(rAng);
                    Vector2 rAxis = new(cosR, sinR);
                    Vector2 rPerp = new(-sinR, cosR);
                    float rLen = outerR * (r % 2 == 0 ? 1.18f : 0.88f);
                    float rHalfW = (r % 2 == 0 ? 5.8f : 3.8f) * iFade + 0.9f;
                    Color outerRayCol = NMaximalistBeastTheatreProps.PickJewelColor(r);
                    _triBatch.AddQuad(
                        canvasRid,
                        _to + rAxis * (rLen * 1.04f), _to + rPerp * (rHalfW * 1.75f), _to - rAxis * (rLen * 0.14f), _to - rPerp * (rHalfW * 1.75f),
                        NMaximalistBeastTheatreProps.WithAlpha(outerRayCol, 0.10f * iFade));
                    _triBatch.AddQuad(
                        canvasRid,
                        _to + rAxis * rLen, _to + rPerp * rHalfW, _to - rAxis * (rLen * 0.14f), _to - rPerp * rHalfW,
                        NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.GildedIvory, 0.22f * iFade));
                }

                const int shardCount = 24;
                int rimSegCount = 0;
                Color rimCol = NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.AntiqueGold, 0.82f * iFade);
                for (int i = 0; i < shardCount; i++)
                {
                    float fi = i;
                    float ang = fi * (MathF.Tau / shardCount) + MathF.Sin(fi * 2.3f) * 0.18f;
                    float distOut = (44f + (i % 4) * 48f) * iEase + 26f;
                    (float sinA, float cosA) = MathF.SinCos(ang);
                    Vector2 sDir = new(cosA, sinA);
                    Vector2 sPos = _to + sDir * distOut + fwd * (32f * iEase) + new Vector2(0f, ip * ip * 36f);

                    if (i % 3 == 0)
                    {
                        float sr = (7.2f + (i % 3) * 2.2f) * iFade;
                        Color spCol = (i % 6 == 0) ? NMaximalistBeastTheatreProps.GildedIvory : NMaximalistBeastTheatreProps.AntiqueGold;
                        _triBatch.AddDisc(canvasRid, sPos, sr * 2.3f, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.MoltenAmber, 0.16f * iFade), 14);
                        _triBatch.AddFourPointStar(
                            canvasRid, sPos, sr, ip * 5.2f + fi,
                            NMaximalistBeastTheatreProps.WithAlpha(spCol, 0.92f * iFade));
                    }
                    else
                    {
                        Color jc = NMaximalistBeastTheatreProps.PickJewelColor(i);
                        NMaximalistBeastTheatreProps.AddFacetedJewelShardBatched(
                            _triBatch, canvasRid, _shardRimPts, _shardRimCols, ref rimSegCount,
                            sPos, sDir, (12.5f + (i % 3) * 4.0f) * iFade, (3.4f + (i % 2) * 1.2f) * iFade,
                            NMaximalistBeastTheatreProps.WithAlpha(jc, 0.86f * iFade),
                            rimCol);
                    }
                }
                _triBatch.Flush(canvasRid);
                if (rimSegCount > 0)
                    DrawMultilineColors(_shardRimPts.AsSpan(0, rimSegCount * 2), _shardRimCols.AsSpan(0, rimSegCount), 1.25f, true);
            }
        }
    }

    private void DrawFeatheredAxisLine(Rid canvasRid, Vector2 origin, Vector2 fwd, Vector2 perp, float solidLen, float featherLen, float beamEnv)
    {
        float baseW = 2.2f * beamEnv + 0.5f;
        float baseA = 0.94f * beamEnv;
        _triBatch.Clear();

        if (solidLen > 4f)
        {
            Vector2 pEnd = origin + fwd * solidLen;
            _triBatch.AddFeatheredSegment(canvasRid, origin, pEnd, baseW * 4.5f, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.SapphireGlass, baseA * 0.14f));
            _triBatch.AddFeatheredSegment(canvasRid, origin, pEnd, baseW * 2.1f, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.MoltenAmber, baseA * 0.36f));
            _triBatch.AddFeatheredSegment(canvasRid, origin, pEnd, baseW, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.GildedIvory, baseA * 0.92f));
        }

        if (featherLen > 4f)
        {
            const int slices = 6;
            const int count = slices + 1;
            Vector2 start = origin + fwd * solidLen;
            for (int i = 0; i < count; i++)
            {
                float u = i / (float)slices;
                float fade = MathF.Pow(1.0f - u, 1.85f);
                float cw = baseW * (1.0f - 0.65f * u);
                float a = baseA * fade;
                _tailPtsBuf[i] = start + fwd * (featherLen * u);
                _tailNormBuf[i] = perp;
                _tailOuterW[i] = cw * 4.5f;
                _tailMidW[i] = cw * 2.1f;
                _tailCoreW[i] = cw;
                _tailOuterCol[i] = NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.SapphireGlass, a * 0.14f);
                _tailMidCol[i] = NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.MoltenAmber, a * 0.36f);
                _tailCoreCol[i] = NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.GildedIvory, a * 0.92f);
            }
            _triBatch.AddFeatheredPolylineRibbon(canvasRid, _tailPtsBuf, _tailNormBuf, _tailOuterW, _tailOuterCol, count);
            _triBatch.AddFeatheredPolylineRibbon(canvasRid, _tailPtsBuf, _tailNormBuf, _tailMidW, _tailMidCol, count);
            _triBatch.AddFeatheredPolylineRibbon(canvasRid, _tailPtsBuf, _tailNormBuf, _tailCoreW, _tailCoreCol, count);
        }

        _triBatch.Flush(canvasRid);
    }

    private readonly Vector2[] _vortexStreamBuf = new Vector2[13];
    private readonly Vector2[] _vortexNormBuf = new Vector2[13];
    private readonly float[] _vortexOuterW = new float[13];
    private readonly float[] _vortexMidW = new float[13];
    private readonly float[] _vortexCoreW = new float[13];
    private readonly Color[] _vortexOuterCol = new Color[13];
    private readonly Color[] _vortexMidCol = new Color[13];
    private readonly Color[] _vortexCoreCol = new Color[13];
    private readonly Vector2[] _phaseAMajorTickPts = new Vector2[8];
    private readonly Vector2[] _phaseAMinorTickPts = new Vector2[32];
    private readonly Vector2[] _phaseAMoteOuterPts = new Vector2[64];
    private readonly Color[] _phaseAMoteOuterCols = new Color[32];
    private readonly Vector2[] _phaseAMoteInnerPts = new Vector2[64];
    private readonly Color[] _phaseAMoteInnerCols = new Color[32];
    private readonly Vector2[] _coronaPts = new Vector2[24];
    private readonly Color[] _coronaGlowCols = new Color[12];
    private readonly Vector2[] _finaleOuterRingBuf = new Vector2[57];
    private readonly Vector2[] _finaleOctBuf = new Vector2[9];
    private readonly Vector2[] _harmonicSolidBuf = new Vector2[41];
    private readonly Vector2[] _tailPtsBuf = new Vector2[11];
    private readonly Vector2[] _tailNormBuf = new Vector2[11];
    private readonly float[] _tailOuterW = new float[11];
    private readonly float[] _tailMidW = new float[11];
    private readonly float[] _tailCoreW = new float[11];
    private readonly Color[] _tailOuterCol = new Color[11];
    private readonly Color[] _tailMidCol = new Color[11];
    private readonly Color[] _tailCoreCol = new Color[11];
    private readonly Vector2[] _shardRimPts = new Vector2[24 * 4 * 2];
    private readonly Color[] _shardRimCols = new Color[24 * 4];
    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(4096, 18432);

    private void DrawLuminousHarmonicChord(
        Rid canvasRid,
        Vector2 origin,
        Vector2 fwd,
        Vector2 perp,
        float solidLen,
        float featherLen,
        float bp,
        float cycles,
        float speed,
        float phaseOff,
        float ampMouth,
        float ampFar,
        Color glowColor,
        Color midColor,
        Color coreColor,
        float alpha,
        float coreWidth)
    {
        float totalLen = solidLen + featherLen;
        if (totalLen < 12f || alpha <= 0.004f)
            return;

        const int solidSegs = 40;
        Vector2[] solidPts = _harmonicSolidBuf;
        float solidRatio = solidLen / MathF.Max(totalLen, 1f);
        for (int i = 0; i <= solidSegs; i++)
        {
            float s = i / (float)solidSegs;
            float u = s * solidRatio;
            float env = Mathf.SmoothStep(0.0f, 0.12f, u);
            float amp = Mathf.Lerp(ampMouth, ampFar, u) * (0.22f + 0.78f * env);
            float yOff = MathF.Sin(u * cycles * MathF.Tau - bp * speed + phaseOff) * amp;
            solidPts[i] = origin + fwd * (totalLen * u) + perp * yOff;
        }

        NMaximalistBeastTheatreProps.DrawLuminousPolyline(
            this, solidPts, glowColor, midColor, coreColor, coreWidth, alpha);

        // Smoothly feathered harmonic tail dissolving into mist -> 1 CanvasTriBatch icall (down from 30 DrawLines!)
        if (featherLen > 6f)
        {
            const int tailSegs = 10;
            const int count = tailSegs + 1;
            _tailPtsBuf[0] = solidPts[solidSegs];
            _tailOuterW[0] = coreWidth * 4.5f;
            _tailMidW[0] = coreWidth * 2.1f;
            _tailCoreW[0] = coreWidth;
            _tailOuterCol[0] = NMaximalistBeastTheatreProps.WithAlpha(glowColor, alpha * 0.14f);
            _tailMidCol[0] = NMaximalistBeastTheatreProps.WithAlpha(midColor, alpha * 0.36f);
            _tailCoreCol[0] = NMaximalistBeastTheatreProps.WithAlpha(coreColor, alpha * 0.92f);

            for (int i = 1; i <= tailSegs; i++)
            {
                float t = i / (float)tailSegs;
                float u = solidRatio + (1.0f - solidRatio) * t;
                float decay = MathF.Pow(1.0f - t, 1.75f);
                float amp = Mathf.Lerp(ampMouth, ampFar, u) * (1.0f - 0.78f * t);
                float yOff = MathF.Sin(u * cycles * MathF.Tau - bp * speed + phaseOff) * amp;
                _tailPtsBuf[i] = origin + fwd * (totalLen * u) + perp * yOff;

                float cw = coreWidth * (1.0f - 0.55f * t);
                float ta = alpha * decay;
                _tailOuterW[i] = cw * 4.5f;
                _tailMidW[i] = cw * 2.1f;
                _tailCoreW[i] = cw;
                _tailOuterCol[i] = NMaximalistBeastTheatreProps.WithAlpha(glowColor, ta * 0.14f);
                _tailMidCol[i] = NMaximalistBeastTheatreProps.WithAlpha(midColor, ta * 0.36f);
                _tailCoreCol[i] = NMaximalistBeastTheatreProps.WithAlpha(coreColor, ta * 0.92f);
            }

            NRealismTheatreStage.CanvasTriBatch.ComputePolylineNormals(_tailPtsBuf, _tailNormBuf, count);
            _triBatch.Clear();
            _triBatch.AddFeatheredPolylineRibbon(canvasRid, _tailPtsBuf, _tailNormBuf, _tailOuterW, _tailOuterCol, count);
            _triBatch.AddFeatheredPolylineRibbon(canvasRid, _tailPtsBuf, _tailNormBuf, _tailMidW, _tailMidCol, count);
            _triBatch.AddFeatheredPolylineRibbon(canvasRid, _tailPtsBuf, _tailNormBuf, _tailCoreW, _tailCoreCol, count);
            _triBatch.Flush(canvasRid);
        }
    }
}

/// <summary>
/// Crisp 0.42s 60 FPS Maximalist hurt reaction (<see cref="NMaximalistBeastTheatreProps.PlayHurtJewelShatterVfx"/>):
///   - ZERO cluttered sprite fragments!
///   - Delicate multi-pass luminous acoustic glass-chime double ring + subtle translucent jewel rim
///   - 14 ultra-crisp faceted stained-glass shards (ruby/emerald/sapphire/amethyst with gilded bevel rims)
///   - 12 fine gold-leaf dust specks &amp; 4-point ivory-gold glints!
/// </summary>
public partial class NMaximalistHurtJewelShatterVfx : Node2D
{
    private const float DurationSec = 0.42f;

    private float _elapsed;
    private float _redrawAccum;
    private float _currentP;
    private float? _deterministicProgress;
    private readonly Vector2[] _shardRimPts = new Vector2[20 * 4 * 2];
    private readonly Color[] _shardRimCols = new Color[20 * 4];
    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(512, 1536);

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        if (_deterministicProgress.HasValue)
        {
            _currentP = _deterministicProgress.Value;
            QueueRedraw();
        }
    }

    public static NMaximalistHurtJewelShatterVfx Create(Vector2 localPos)
    {
        var vfx = new NMaximalistHurtJewelShatterVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 5,
            ProcessMode = ProcessModeEnum.Inherit,
        };
        vfx.QueueRedraw();
        return vfx;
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
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            this.QueueFreeSafely();
            return;
        }

        _currentP = Mathf.Clamp(progress, 0f, 1f);
        if (ThingsPerfProfile.IsLowPerfEnabled)
        {
            _redrawAccum += dt;
            if (_redrawAccum < NRealismTheatreStage.LowPerfRedrawInterval)
                return;
            _redrawAccum = 0f;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float p = _currentP;
        float alpha = 1.0f - Mathf.SmoothStep(0.38f, 1.0f, p);
        if (alpha <= 0.008f)
            return;

        Rid canvasRid = GetCanvasItem();
        float ease = 1.0f - MathF.Pow(1.0f - p, 2.3f);

        // 1. Delicate multi-pass luminous acoustic glass-chime expanding double ring + faint stained-glass rim
        float rOut = Mathf.Lerp(22f, 146f, ease);
        float rIn = MathF.Min(rOut - 5.2f, rOut * 0.88f);
        NMaximalistBeastTheatreProps.DrawKaleidoscopeRoseRing(
            this, Vector2.Zero, rOut, rIn, 0f, MathF.Tau, 32,
            NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.RubyCrimson, 0.14f * alpha),
            scallopAmp: 4.2f, spinPhase: p * 1.5f);

        NMaximalistBeastTheatreProps.DrawLuminousArc(
            this, Vector2.Zero, rOut, 0f, MathF.Tau, 44,
            NMaximalistBeastTheatreProps.RubyCrimson,
            NMaximalistBeastTheatreProps.MoltenAmber,
            NMaximalistBeastTheatreProps.GildedIvory,
            1.8f * alpha + 0.5f, 0.88f * alpha);
        NMaximalistBeastTheatreProps.DrawLuminousArc(
            this, Vector2.Zero, rOut * 0.78f, p * 1.5f, p * 1.5f + MathF.Tau * 0.82f, 34,
            NMaximalistBeastTheatreProps.SapphireGlass,
            NMaximalistBeastTheatreProps.MoltenAmber,
            NMaximalistBeastTheatreProps.GildedIvory,
            1.2f * alpha + 0.35f, 0.72f * alpha);

        // 2. 14 stained-glass shards + 3. 12 gold-leaf dust flecks/glints -> 1 CanvasTriBatch + 1 DrawMultilineColors!
        _triBatch.Clear();
        int rimSegCount = 0;
        Color shardRimCol = NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.AntiqueGold, 0.84f * alpha);
        const int shardCount = 14;
        for (int i = 0; i < shardCount; i++)
        {
            float fi = i;
            float ang = fi * (MathF.Tau / shardCount) + 0.15f * MathF.Sin(fi * 3.1f);
            float dist = (92f + (i % 4) * 38f) * ease;
            (float sinA, float cosA) = MathF.SinCos(ang);
            Vector2 dPos = new(cosA * dist, sinA * dist + p * p * 46f);
            (float sinD, float cosD) = MathF.SinCos(ang + p * 1.4f);
            Vector2 dir = new(cosD, sinD);
            Color jCol = NMaximalistBeastTheatreProps.PickJewelColor(i);
            NMaximalistBeastTheatreProps.AddFacetedJewelShardBatched(
                _triBatch, canvasRid, _shardRimPts, _shardRimCols, ref rimSegCount,
                dPos, dir,
                (12.5f + (i % 3) * 4.0f) * alpha,
                (3.4f + (i % 2) * 1.2f) * alpha,
                NMaximalistBeastTheatreProps.WithAlpha(jCol, 0.88f * alpha),
                shardRimCol);
        }

        Color fleckFillCol = NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.AntiqueGold, 0.86f * alpha);
        Color fleckRimCol = NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.GildedIvory, 0.72f * alpha);
        const int dustCount = 12;
        for (int i = 0; i < dustCount; i++)
        {
            float fi = i;
            float ang = fi * (MathF.Tau / dustCount) + 0.28f;
            float dist = (64f + (i % 3) * 42f) * ease;
            (float sinA, float cosA) = MathF.SinCos(ang);
            Vector2 gPos = new(cosA * dist, sinA * dist + p * p * 26f);
            if (i % 2 == 0)
            {
                float sr = (5.6f + (i % 3) * 1.8f) * alpha;
                _triBatch.AddDisc(canvasRid, gPos, sr * 2.2f, NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.MoltenAmber, 0.16f * alpha), 12);
                _triBatch.AddFourPointStar(
                    canvasRid, gPos, sr, p * 5.2f + fi,
                    NMaximalistBeastTheatreProps.WithAlpha(NMaximalistBeastTheatreProps.GildedIvory, 0.90f * alpha));
            }
            else
            {
                float flutter = ang + p * 6.0f + fi;
                (float sinF, float cosF) = MathF.SinCos(flutter);
                NMaximalistBeastTheatreProps.AddFacetedJewelShardBatched(
                    _triBatch, canvasRid, _shardRimPts, _shardRimCols, ref rimSegCount,
                    gPos, new Vector2(cosF, sinF),
                    (8.5f + (i % 2) * 2.5f) * alpha, 2.4f * alpha,
                    fleckFillCol,
                    fleckRimCol);
            }
        }
        _triBatch.Flush(canvasRid);
        if (rimSegCount > 0)
            DrawMultilineColors(_shardRimPts.AsSpan(0, rimSegCount * 2), _shardRimCols.AsSpan(0, rimSegCount), 1.25f, true);
    }
}
