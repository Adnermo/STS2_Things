using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using STS2_Things.Config;
using STS2_Things.Platform;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Visuals;

/// <summary>
/// Multi-Color ANSI BBS Retro Terminal Sovereign Whale-Song kinetic typography aura and combat VFX suite
/// mounted on 想象之兽's <see cref="NCreature"/> while in Ascii Form (纯字符形态):
///   - Persistent behind-body living typographic aura (<c>ZIndex = -1</c>, NEVER occludes the whale's ASCII body):
///     two counter-rotating circular typographic halo rings sculpted out of tangent-rotated glowing monospace
///     characters, 4 breathing CP437 corner brackets (<c>╔═</c>, <c>═╗</c>, <c>╚═</c>, <c>═╝</c>), and slowly
///     rising luminous ambient character motes stepping at 12 FPS.
///   - <see cref="PlayAsciiSonicPulseVfx"/> -&gt; <see cref="NAsciiSonicPulseVfx"/>
///   - <see cref="PlaySyntaxCompileBloomVfx"/> -&gt; <see cref="NAsciiSyntaxCompileBloomVfx"/>
///   - <see cref="PlayTerminalOverflowCannonVfx"/> -&gt; <see cref="NAsciiTerminalOverflowCannonVfx"/>
///   - <see cref="PlayHurtGlitchShatterVfx"/> -&gt; <see cref="NAsciiHurtGlitchShatterVfx"/>
/// </summary>
[GlobalClass]
public partial class NAsciiBeastTheatreProps : Node2D
{
    public const string NodeName = "AsciiBeastTheatreProps";

    internal static readonly Color AnsiCyan = new(0.086f, 0.933f, 1.000f, 1.0f);     // #16EEFF
    internal static readonly Color AnsiMagenta = new(1.000f, 0.267f, 0.800f, 1.0f);  // #FF44CC
    internal static readonly Color AnsiGold = new(1.000f, 0.831f, 0.278f, 1.0f);     // #FFD447
    internal static readonly Color AnsiEmerald = new(0.141f, 1.000f, 0.620f, 1.0f);  // #24FF9E
    internal static readonly Color AnsiCobalt = new(0.302f, 0.494f, 1.000f, 1.0f);   // #4D7EFF
    internal static readonly Color AnsiViolet = new(0.690f, 0.365f, 1.000f, 1.0f);   // #B05DFF
    internal static readonly Color AnsiWhite = new(0.925f, 0.992f, 1.000f, 1.0f);    // #ECFDFF
    internal static readonly Color AnsiVoid = new(0.020f, 0.032f, 0.075f, 1.0f);

    private const string InnerHaloCalligraphy = "◈ 0x07 ══ SOL::ARCS ◈ 0xFF ══ NYX::CHORD ◈ 0x7F ══ AETHER::01 ◈ ";
    private const string OuterConstellationGlyphs = "│·│◈│·│─│·│◈│·│┼│·│◈│·│─│·│◈│·││·│◈│·│─│·│◈│·│┼│";
    private const string InnerRimGlyphs = "─ · ═ · ─ · ◈ · ─ · ═ · ─ · ◈ · ";
    private static readonly char[] AmbientMoteChars = ['@', '#', '0', '1', '~', '*', '+', '◈'];
    private static readonly char[] OscilloscopeChars = ['~', '-', '=', '+', '·', '~', '-', '='];
    private static readonly char[] HarmonicBarGlyphs = ['▁', '▂', '▃', '▄', '▅', '▆', '▇', '█'];
    private static readonly string[] AsciiStrings = BuildAsciiLookup();
    private static readonly Dictionary<char, string> NonAsciiCharStrings = new(32);
    private static readonly Vector2[] Cp437ElbowBuf = new Vector2[3];
    private static readonly Vector2[] Cp437DiamondBuf = new Vector2[5];
    private static readonly Vector2[] Cp437WaveBuf = new Vector2[4];

    private const float TickPhaseOffset = 0.75f;

    private Texture2D? _glyphRamp;
    private readonly Vector2[] _oscPts = new Vector2[23];
    private float _elapsed;
    private float _asciiWeight;
    private float _visibilityAlpha;
    private float? _morphRevealOverride;
    private float? _deterministicTime;
    private float _pulseEnergy;
    private float _spinOffset;
    private float _hurtRecoil;
    private int _lastDrawTick = int.MinValue;
    private float _lastDrawFps;
    private float _lastDrawAlpha = -1f;
    private float _lastDrawPulse = -1f;
    private float _lastDrawHurt = -1f;
    private bool _lastDrawLowPerf;

    public NAsciiBeastTheatreProps()
    {
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        SetProcess(false);
    }

    private static string GetCachedCharString(char ch)
    {
        if (ch < 128)
            return AsciiStrings[ch];
        if (NonAsciiCharStrings.TryGetValue(ch, out string? cached))
            return cached;
        if (NonAsciiCharStrings.Count >= 512)
            NonAsciiCharStrings.Clear();
        string created = ch.ToString();
        NonAsciiCharStrings[ch] = created;
        return created;
    }

    private static string[] BuildAsciiLookup()
    {
        var table = new string[128];
        for (int i = 0; i < 128; i++)
        {
            table[i] = ((char)i).ToString();
        }
        return table;
    }

    public bool IsAsciiAuraActive => _asciiWeight > 0.02f;

    public float AsciiWeight => _asciiWeight;

    public static NAsciiBeastTheatreProps? EnsureAttached(Creature? creature) =>
        EnsureAttachedNode(ResolveCreatureNode(creature));

    public static NAsciiBeastTheatreProps? Find(Creature? creature) =>
        FindOnNode(ResolveCreatureNode(creature));

    public static void SetActive(Creature? creature, bool active)
    {
        NCreature? node = ResolveCreatureNode(creature);
        if (node == null)
            return;

        NAsciiBeastTheatreProps? existing = FindOnNode(node);
        if (existing == null)
        {
            if (!active)
                return;

            existing = EnsureAttachedNode(node);
            if (existing == null)
                return;
        }

        existing.SetAsciiWeight(active ? 1.0f : 0.0f);
    }

    public static void SyncOnCreature(Creature? creature, float weight, bool instant = false)
    {
        NCreature? node = ResolveCreatureNode(creature);
        if (node == null)
            return;

        float clamped = Godot.Mathf.Clamp(weight, 0f, 1f);
        NAsciiBeastTheatreProps? existing = FindOnNode(node);
        if (existing == null)
        {
            if (clamped <= 0.01f)
                return;

            existing = EnsureAttachedNode(node);
            if (existing == null)
                return;
        }

        existing.SetAsciiWeight(clamped, instant);
    }

    public static NAsciiBeastTheatreProps AttachOnVisualHost(Node2D visualHost)
    {
        ArgumentNullException.ThrowIfNull(visualHost);
        return AttachOnVisualHost(visualHost, new Vector2(14f, -332f), active: true);
    }

    public static NAsciiBeastTheatreProps AttachOnVisualHost(Node2D visualHost, Vector2 localCenter, bool active = true)
    {
        ArgumentNullException.ThrowIfNull(visualHost);

        NAsciiBeastTheatreProps? existing = visualHost.GetNodeOrNull<NAsciiBeastTheatreProps>(NodeName);
        if (existing == null || !GodotObject.IsInstanceValid(existing))
        {
            existing = new NAsciiBeastTheatreProps
            {
                Name = NodeName,
                Position = localCenter,
                ZIndex = -1,
            };
            visualHost.AddChild(existing);
            visualHost.MoveChild(existing, 0);
        }

        float w = active ? 1.0f : 0.0f;
        existing._asciiWeight = w;
        existing._visibilityAlpha = w;
        bool wantVisible = w > 0.01f;
        if (existing.Visible != wantVisible)
            existing.Visible = wantVisible;
        existing.SyncProcessState();
        if (wantVisible)
            existing.MarkDirtyAndRedraw();
        else
            existing._lastDrawTick = int.MinValue;
        return existing;
    }

    internal static NAsciiBeastTheatreProps? EnsureAttachedNode(NCreature? creatureNode)
    {
        if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode))
            return null;

        NAsciiBeastTheatreProps? existing = creatureNode.GetNodeOrNull<NAsciiBeastTheatreProps>(NodeName);
        if (existing != null && GodotObject.IsInstanceValid(existing))
            return existing;

        existing = new NAsciiBeastTheatreProps
        {
            Name = NodeName,
            Position = new Vector2(14f, -332f),
            ZIndex = -1,
            Visible = false,
            _asciiWeight = 0f,
            _visibilityAlpha = 0f,
        };
        creatureNode.AddChild(existing);
        creatureNode.MoveChild(existing, 0);
        return existing;
    }

    internal static NAsciiBeastTheatreProps? FindOnNode(NCreature? creatureNode)
    {
        if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode))
            return null;

        NAsciiBeastTheatreProps? existing = creatureNode.GetNodeOrNull<NAsciiBeastTheatreProps>(NodeName);
        return existing != null && GodotObject.IsInstanceValid(existing) ? existing : null;
    }

    internal static NAsciiBeastTheatreProps? SyncOnCreatureNode(NCreature? creatureNode, bool active, float weight, bool instant = false)
    {
        if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode))
            return null;

        float targetW = active ? Godot.Mathf.Clamp(weight, 0f, 1f) : 0f;
        NAsciiBeastTheatreProps? existing = FindOnNode(creatureNode);
        if (existing == null)
        {
            if (!active && targetW <= 0.01f)
                return null;

            existing = EnsureAttachedNode(creatureNode);
            if (existing == null)
                return null;
        }

        existing.SetAsciiWeight(targetW, instant);
        return existing;
    }

    private static NCreature? ResolveCreatureNode(Creature? creature)
    {
        if (creature == null)
            return null;
        NCreature? node = Sts2VersionSeam.GetCreatureNode(creature) ?? creature.GetCreatureNode();
        return node != null && GodotObject.IsInstanceValid(node) ? node : null;
    }

    public override void _Ready()
    {
        _glyphRamp ??= NAsciiTheatreStage.LoadGlyphRamp();
        AsciiGlyphAtlas.EnsureBakeStarted(this, NAsciiTheatreStage.GetMonoFont());
        SyncProcessState();
        if (Visible)
            MarkDirtyAndRedraw();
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
            return _morphRevealOverride.Value > 0.01f || _pulseEnergy > 0.001f || _hurtRecoil > 0.001f;
        return _asciiWeight > 0.001f || _visibilityAlpha > 0.001f || _pulseEnergy > 0.001f || _hurtRecoil > 0.001f;
    }

    private void SyncProcessState()
    {
        bool want = ShouldProcess();
        if (IsProcessing() != want)
            SetProcess(want);
    }

    private void MarkDirtyAndRedraw()
    {
        _lastDrawTick = int.MinValue;
        QueueRedraw();
    }

    public void SetAsciiWeight(float weight, bool instant = false)
    {
        float clamped = Godot.Mathf.Clamp(weight, 0f, 1f);
        float prevWeight = _asciiWeight;
        _asciiWeight = clamped;
        if (_morphRevealOverride.HasValue)
        {
            _visibilityAlpha = _morphRevealOverride.Value;
            bool wantVis = _visibilityAlpha > 0.01f;
            if (Visible != wantVis)
                Visible = wantVis;
            SyncProcessState();
            if (wantVis && MathF.Abs(prevWeight - clamped) > 0.002f)
                MarkDirtyAndRedraw();
            return;
        }

        if (instant || _deterministicTime.HasValue || !IsInsideTree())
        {
            _visibilityAlpha = _asciiWeight;
            bool wantVis = _visibilityAlpha > 0.01f;
            if (Visible != wantVis)
                Visible = wantVis;
            SyncProcessState();
            if (wantVis)
                MarkDirtyAndRedraw();
            else
                _lastDrawTick = int.MinValue;
            return;
        }

        bool becameVisible = false;
        if (_asciiWeight > 0.01f && !Visible)
        {
            Visible = true;
            becameVisible = true;
            if (!AsciiGlyphAtlas.IsReady)
                AsciiGlyphAtlas.EnsureBakeStarted(this, NAsciiTheatreStage.GetMonoFont());
        }
        SyncProcessState();
        if (becameVisible || (Visible && MathF.Abs(prevWeight - clamped) > 0.005f))
        {
            MarkDirtyAndRedraw();
        }
    }

    public void SetMorphReveal(float? reveal01)
    {
        float? clamped = reveal01.HasValue ? Godot.Mathf.Clamp(reveal01.Value, 0f, 1f) : null;
        bool changed = _morphRevealOverride != clamped;
        _morphRevealOverride = clamped;
        _visibilityAlpha = _morphRevealOverride ?? _asciiWeight;
        bool wantVis = _visibilityAlpha > 0.01f;
        bool visChanged = Visible != wantVis;
        if (visChanged)
            Visible = wantVis;
        SyncProcessState();
        if (wantVis)
        {
            bool immediateRedraw =
                visChanged ||
                _deterministicTime.HasValue ||
                !IsProcessing() ||
                (changed && (!clamped.HasValue ||
                             (clamped.Value >= 0.999f && _lastDrawAlpha < 0.999f) ||
                             MathF.Abs(_visibilityAlpha - _lastDrawAlpha) > 0.22f));
            if (immediateRedraw)
                MarkDirtyAndRedraw();
        }
        else
        {
            _lastDrawTick = int.MinValue;
        }
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTime = timeSeconds;
        if (timeSeconds.HasValue)
        {
            SyncAnchorToSpineChest();
            _visibilityAlpha = _morphRevealOverride ?? _asciiWeight;
            bool wantVis = _visibilityAlpha > 0.01f;
            if (Visible != wantVis)
                Visible = wantVis;
            SyncProcessState();
            if (wantVis)
                MarkDirtyAndRedraw();
            else
                _lastDrawTick = int.MinValue;
        }
        else
        {
            _lastDrawTick = int.MinValue;
            SyncProcessState();
        }
    }

    public void SetDeterministicEnergy(float pulseEnergy, float hurtRecoil = 0f)
    {
        _pulseEnergy = Godot.Mathf.Clamp(pulseEnergy, 0f, 1.65f);
        _hurtRecoil = Godot.Mathf.Clamp(hurtRecoil, 0f, 1.5f);
        SyncProcessState();
        if (Visible)
        {
            SyncAnchorToSpineChest();
            MarkDirtyAndRedraw();
        }
    }

    private void SyncAnchorToSpineChest()
    {
        if (GetParent() is not NCreature bossNode || !GodotObject.IsInstanceValid(bossNode) || !bossNode.IsInsideTree())
            return;

        Vector2 chestGlobal = NStarryBeastVfx.ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(14f, -332f));
        Vector2 localChest = NStarryBeastVfx.ToContainerLocal(bossNode, chestGlobal);
        if (Position.DistanceSquaredTo(localChest) > 0.25f)
        {
            Position = localChest;
        }
    }

    public void TriggerPulse(float strength = 1.0f)
    {
        float clamped = Godot.Mathf.Clamp(strength, 0.1f, 1.65f);
        _pulseEnergy = Godot.Mathf.Clamp(MathF.Max(_pulseEnergy, clamped), 0f, 1.65f);
        if (clamped >= 1.1f)
        {
            _spinOffset += 0.22f * Godot.Mathf.Clamp(clamped, 0.3f, 1.5f);
        }
        SyncProcessState();
        if (Visible)
        {
            SyncAnchorToSpineChest();
            MarkDirtyAndRedraw();
        }
    }

    public void TriggerHurtRecoil(float intensity)
    {
        float clamped = Godot.Mathf.Clamp(intensity, 0.2f, 1.5f);
        _hurtRecoil = Godot.Mathf.Clamp(MathF.Max(_hurtRecoil, clamped), 0f, 1.5f);
        _pulseEnergy = Godot.Mathf.Clamp(MathF.Max(_pulseEnergy, clamped * 0.88f), 0f, 1.65f);
        SyncProcessState();
        if (Visible)
        {
            SyncAnchorToSpineChest();
            MarkDirtyAndRedraw();
        }
    }

    /// <summary>
    /// 1. Fires a dual baritone-to-soprano kinetic ASCII wavefront (<c>beat == 0</c> electric cyan-emerald,
    /// <c>beat == 1</c> vivid magenta-gold) sculpted from 3 layered curved typographic crescents and
    /// intertwined streaming character sine-waves from live bone-tracked
    /// <see cref="NStarryBeastVfx.ResolveMouthOriginGlobal"/> straight to <paramref name="targetGlobalPos"/>.
    /// </summary>
    public void PlayAsciiSonicPulseVfx(Vector2 targetGlobalPos, int beat = 0)
    {
        NCreature? bossNode = GetParent() as NCreature;
        int normalizedBeat = beat & 1;
        TriggerPulse(normalizedBeat == 0 ? 1.02f : 1.28f);

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (container == null)
            return;

        Vector2 fromGlobal = NStarryBeastVfx.ResolveMouthOriginGlobal(bossNode);
        Vector2 resolvedTarget = targetGlobalPos.LengthSquared() > 1f
            ? targetGlobalPos
            : NStarryBeastVfx.ResolveTargetCenter(bossNode, ResolvePrimaryPlayerNode());

        Vector2 fromLocal = NStarryBeastVfx.ToContainerLocal(container, fromGlobal);
        Vector2 toLocal = NStarryBeastVfx.ToContainerLocal(container, resolvedTarget);
        var vfx = NAsciiSonicPulseVfx.Create(fromLocal, toLocal, normalizedBeat);
        vfx.BindSourceBoss(bossNode);
        container.AddChild(vfx);

        NGame.Instance?.ScreenShake(
            normalizedBeat == 0 ? ShakeStrength.Weak : ShakeStrength.Medium,
            ShakeDuration.Short);
    }

    /// <summary>
    /// 2. Spawns a strictly behind-body (<c>ZAsRelative = true, ZIndex = -1</c> on the Boss creature)
    /// 3-tier rotating concentric ANSI celestial compiler mandala sculpted from glowing monospace rings,
    /// radial character starbursts, and flanking foreground rune filaments (<c>ZAsRelative = true, ZIndex = 4</c>
    /// inside <c>CombatVfxContainer</c>).
    /// </summary>
    public void PlaySyntaxCompileBloomVfx()
    {
        NCreature? bossNode = GetParent() as NCreature;
        TriggerPulse(1.24f);

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode) && bossNode.IsInsideTree())
        {
            Vector2 originGlobal = NStarryBeastVfx.ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(10f, -315f));
            Vector2 localOnBoss = NStarryBeastVfx.ToContainerLocal(bossNode, originGlobal);
            var vfx = NAsciiSyntaxCompileBloomVfx.Create(localOnBoss);
            bossNode.AddChild(vfx);
            bossNode.MoveChild(vfx, 0);
            if (container != null)
            {
                Vector2 localOnContainer = NStarryBeastVfx.ToContainerLocal(container, originGlobal);
                vfx.MountForegroundLayer(container, localOnContainer);
            }
            return;
        }

        if (container == null)
            return;

        Vector2 fallbackGlobal = NStarryBeastVfx.ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(10f, -315f));
        Vector2 localPos = NStarryBeastVfx.ToContainerLocal(container, fallbackGlobal);
        var fallbackVfx = NAsciiSyntaxCompileBloomVfx.Create(localPos);
        container.AddChild(fallbackVfx);
        fallbackVfx.MountForegroundLayer(container, localPos);
    }

    /// <summary>
    /// 3. Launches the 3-phase Sovereign ANSI BBS Kinetic Typography Overflow Cannon from live
    /// <see cref="NStarryBeastVfx.ResolveMouthOriginGlobal"/>:
    ///   - Phase 1 (<c>0.00..0.34</c>): 5-arm logarithmic throat-vortex inhaling 60 multi-scale glowing characters
    ///     into a blazing <c>[ @ ]</c> / <c>[ █ ]</c> core framed by contracting inward arrows <c>&gt; &gt; &gt;</c>
    ///   - Phase 2 (<c>0.34..0.74</c>): 3 parallel scrolling character streams + 6 foreshortened 3D elliptical
    ///     character rings + hollow orbiting typographic impact crown &amp; <c>&lt;&lt;&lt;=== [ OVERFLOW ] ===&gt;&gt;&gt;</c>
    ///   - Phase 3 (<c>0.74..1.00</c>): Phosphor afterglow &amp; cascading falling rain of ASCII embers.
    /// </summary>
    public void PlayTerminalOverflowCannonVfx(Vector2 targetGlobalPos)
    {
        NCreature? bossNode = GetParent() as NCreature;
        TriggerPulse(1.50f);

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (container == null)
            return;

        Vector2 fromGlobal = NStarryBeastVfx.ResolveMouthOriginGlobal(bossNode);
        Vector2 resolvedTarget = targetGlobalPos.LengthSquared() > 1f
            ? targetGlobalPos
            : NStarryBeastVfx.ResolveTargetCenter(bossNode, ResolvePrimaryPlayerNode());

        Vector2 fromLocal = NStarryBeastVfx.ToContainerLocal(container, fromGlobal);
        Vector2 toLocal = NStarryBeastVfx.ToContainerLocal(container, resolvedTarget);
        var cannon = NAsciiTerminalOverflowCannonVfx.Create(fromLocal, toLocal);
        cannon.BindSourceBoss(bossNode);
        container.AddChild(cannon);

        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
    }

    /// <summary>
    /// 4. Triggers crisp RGB-split horizontal ASCII error tear lines + 28 chromatic-echo phosphor
    /// character shards on Boss damage in Ascii Form.
    /// </summary>
    public void PlayHurtGlitchShatterVfx()
    {
        NCreature? bossNode = GetParent() as NCreature;
        TriggerHurtRecoil(1.08f);
        NAsciiCrtScreenOverlay.TriggerActiveDegauss(0.82f);

        Control? container = NStarryBeastVfx.ResolveContainer();
        if (container == null)
            return;

        Vector2 originGlobal = NStarryBeastVfx.ResolveBossBoneOrOffset(bossNode, "spine_chest", new Vector2(0f, -295f));
        Vector2 localPos = NStarryBeastVfx.ToContainerLocal(container, originGlobal);
        var shatter = NAsciiHurtGlitchShatterVfx.Create(localPos);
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
        if (_deterministicTime.HasValue)
        {
            SyncProcessState();
            return;
        }

        float dt = (float)delta;
        _elapsed += dt;
        if (_pulseEnergy > 0.001f)
        {
            _spinOffset += dt * _pulseEnergy * 1.35f;
            _pulseEnergy = Godot.Mathf.MoveToward(_pulseEnergy, 0f, dt * 1.80f);
            if (_pulseEnergy <= 0.001f)
                _pulseEnergy = 0f;
        }
        else
        {
            _pulseEnergy = 0f;
        }

        if (_hurtRecoil > 0.001f)
        {
            _hurtRecoil = Godot.Mathf.MoveToward(_hurtRecoil, 0f, dt * 3.00f);
            if (_hurtRecoil <= 0.001f)
                _hurtRecoil = 0f;
        }
        else
        {
            _hurtRecoil = 0f;
        }

        bool wantVisible;
        if (_morphRevealOverride.HasValue)
        {
            _visibilityAlpha = _morphRevealOverride.Value;
            wantVisible = _visibilityAlpha > 0.01f;
        }
        else
        {
            _visibilityAlpha = Godot.Mathf.MoveToward(_visibilityAlpha, _asciiWeight, dt * 3.2f);
            if (_asciiWeight <= 0.001f && _visibilityAlpha <= 0.001f)
                _visibilityAlpha = 0f;
            wantVisible = _visibilityAlpha > 0.005f;
        }

        bool becameVisible = wantVisible && !Visible;
        if (Visible != wantVisible)
            Visible = wantVisible;

        if (!wantVisible)
        {
            _lastDrawTick = int.MinValue;
            SyncProcessState();
            return;
        }

        if (!IsVisibleInTree())
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        bool highEnergy = _pulseEnergy > 0.05f ||
            _hurtRecoil > 0.05f ||
            MathF.Abs(_visibilityAlpha - _asciiWeight) > 0.02f ||
            _morphRevealOverride.HasValue;
        float targetFps = lowPerf
            ? (highEnergy ? 12f : 10f)
            : (highEnergy ? 24f : 12f);
        int tick = (int)MathF.Floor(_elapsed * targetFps + TickPhaseOffset);

        bool settledBoundary =
            (_visibilityAlpha >= 0.999f && _lastDrawAlpha < 0.999f) ||
            (_pulseEnergy <= 0.001f && _lastDrawPulse > 0.001f) ||
            (_hurtRecoil <= 0.001f && _lastDrawHurt > 0.001f);
        bool largeEnergyJump =
            MathF.Abs(_visibilityAlpha - _lastDrawAlpha) > 0.25f ||
            MathF.Abs(_pulseEnergy - _lastDrawPulse) > 0.35f ||
            MathF.Abs(_hurtRecoil - _lastDrawHurt) > 0.35f;

        bool needsRedraw = becameVisible ||
            tick != _lastDrawTick ||
            targetFps != _lastDrawFps ||
            lowPerf != _lastDrawLowPerf ||
            settledBoundary ||
            largeEnergyJump;

        if (needsRedraw)
        {
            _lastDrawTick = tick;
            _lastDrawFps = targetFps;
            _lastDrawLowPerf = lowPerf;
            _lastDrawAlpha = _visibilityAlpha;
            _lastDrawPulse = _pulseEnergy;
            _lastDrawHurt = _hurtRecoil;
            SyncAnchorToSpineChest();
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        float a = _visibilityAlpha;
        if (a <= 0.008f)
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        bool isMobile = lowPerf && ThingsPerfProfile.IsMobileHardware();
        _glyphRamp ??= NAsciiTheatreStage.LoadGlyphRamp();
        Font? font = NAsciiTheatreStage.GetMonoFont();
        if (!AsciiGlyphAtlas.IsReady)
            AsciiGlyphAtlas.EnsureBakeStarted(this, font);

        float t = _deterministicTime ?? _elapsed;
        float qt12 = MathF.Floor(t * 12f) / 12f;
        float pulse = Godot.Mathf.Clamp(_pulseEnergy, 0f, 1.65f);
        float hurt = Godot.Mathf.Clamp(_hurtRecoil, 0f, 1.5f);
        float bloom = _morphRevealOverride.HasValue ? Godot.Mathf.Lerp(0.24f, 1.0f, a) : (0.76f + 0.24f * a);
        float scale = (1.0f + 0.08f * Godot.Mathf.Clamp(pulse, 0f, 1.3f)) * (1.0f - 0.04f * hurt) * bloom;
        float breathe = 1.0f + 0.022f * MathF.Sin(t * 1.65f);

        Rid canvasRid = GetCanvasItem();
        Rid atlasRid = AsciiGlyphAtlas.AtlasRid;
        Rid glowTexRid = NAsciiTheatreStage.GetSoftGlowTextureRid();
        GlyphAtlasBatch glyphBatch = NAsciiTheatreStage.SharedGlyphBatch;
        NRealismTheatreStage.PuffQuadBatch glowBatch = NAsciiTheatreStage.SharedGlowBatch;
        glyphBatch.Clear();
        glowBatch.Clear();

        try
        {
            // 0. Inner soft cyan-indigo phosphor rim eclipse glow strictly behind the whale (ZERO hard disc cutouts!)
            float backR = 248f * scale * breathe;
            Color outerTint = hurt > 0.05f ? AnsiMagenta : AnsiCobalt.Lerp(AnsiViolet, 0.26f);
            AddSmoothRadialGlow(
                glowBatch, canvasRid, glowTexRid, Vector2.Zero, backR,
                outerTint, AnsiCyan, AnsiWhite,
                (0.20f + 0.14f * pulse + 0.10f * hurt) * a);

            float ringAlpha = (0.86f + 0.14f * MathF.Min(pulse, 1.0f)) * a;

            // 1. Dial Ring 1 (Inner Harmonic Rim, r ~ 170px, slow clockwise)
            float innerRimR = 170f * scale * breathe;
            float rimSpin = t * 0.16f + _spinOffset * 0.40f;
            int rimLen = InnerRimGlyphs.Length;
            int rimCursor = ((int)MathF.Floor(t * 10f)) % rimLen;
            if (rimCursor < 0)
                rimCursor += rimLen;
            for (int i = 0; i < rimLen; i++)
            {
                char ch = InnerRimGlyphs[i];
                if (ch == ' ')
                    continue;
                if (isMobile && ch == '·')
                    continue;

                float ang = rimSpin + i * (MathF.Tau / rimLen);
                Vector2 pos = new(MathF.Cos(ang) * innerRimR, MathF.Sin(ang) * innerRimR);
                int lag = (rimCursor - i + rimLen) % rimLen;
                float trail = lag <= 3 ? (1.0f - lag / 4.0f) : 0.0f;
                Color gCol = ch == '◈' ? AnsiCyan : AnsiCobalt.Lerp(AnsiCyan, 0.55f);
                Color cCol = trail > 0.01f ? gCol.Lerp(AnsiWhite, 0.65f * trail) : gCol.Lerp(AnsiWhite, 0.35f);
                bool singlePassDot = lowPerf && ch == '·';
                AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                    this, font, ch, pos, ang + MathF.PI * 0.5f, ch == '◈' ? 14 : 12,
                    gCol, cCol, (0.46f + 0.36f * trail) * ringAlpha,
                    1.0f + 0.10f * trail, singlePassDot ? 0f : (ch == '◈' ? 0.14f : 0.06f),
                    simplifyBloom: singlePassDot, lowPerf: lowPerf);
            }

            // 2. Dial Ring 2 (Middle Hex/Op-Code Telemetry Ring, r ~ 220px, counter-clockwise)
            float midR = 220f * scale * breathe;
            float midSpin = -t * 0.15f - _spinOffset * 0.45f;
            int midLen = InnerHaloCalligraphy.Length;
            int cursorHead = ((int)MathF.Floor(t * 11f)) % midLen;
            if (cursorHead < 0)
                cursorHead += midLen;

            for (int i = 0; i < midLen; i++)
            {
                char ch = InnerHaloCalligraphy[i];
                if (ch == ' ')
                    continue;

                float ang = midSpin + i * (MathF.Tau / midLen);
                Vector2 pos = new(MathF.Cos(ang) * midR, MathF.Sin(ang) * midR);
                float tangentRot = ang + MathF.PI * 0.5f;

                int lag = (cursorHead - i + midLen) % midLen;
                bool isCursor = lag == 0;
                float cursorTrail = lag <= 5 ? (1.0f - lag / 6.0f) : 0.0f;

                bool isDiamond = ch == '◈';
                bool isAccent = ch is ':' or '_' or '·';
                Color baseGlow = hurt > 0.15f
                    ? AnsiMagenta
                    : (isDiamond ? AnsiGold : (isAccent ? AnsiEmerald : AnsiCyan));
                Color baseCore = isDiamond
                    ? AnsiWhite
                    : (isAccent ? AnsiEmerald.Lerp(AnsiWhite, 0.55f) : AnsiCyan.Lerp(AnsiWhite, 0.52f));

                Color glowCol = isCursor ? AnsiCyan.Lerp(AnsiWhite, 0.35f) : baseGlow;
                Color coreCol = cursorTrail > 0.01f ? baseCore.Lerp(AnsiWhite, 0.72f * cursorTrail) : baseCore;
                float charScale = isCursor ? 1.22f : (isDiamond ? 1.12f : (1.0f + 0.10f * cursorTrail));
                float charAlpha = (isCursor ? 0.98f : (isDiamond ? 0.92f : (0.68f + 0.24f * cursorTrail))) * ringAlpha;
                float haloStr = isDiamond ? 0.22f : (isCursor ? 0.24f : (0.08f + 0.10f * cursorTrail));

                AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                    this, font, ch, pos, tangentRot, isDiamond ? 17 : 15,
                    glowCol, coreCol, charAlpha, charScale, haloStr, simplifyBloom: false, lowPerf: lowPerf);
            }

            // 4 glowing cardinal diamond nodes (◈) anchored around Dial Ring 2
            for (int q = 0; q < 4; q++)
            {
                float ang = midSpin + q * (MathF.PI * 0.5f);
                Vector2 nodePos = new(MathF.Cos(ang) * (midR + 10f * scale), MathF.Sin(ang) * (midR + 10f * scale));
                float nodePulse = 0.80f + 0.20f * MathF.Sin(qt12 * 3.8f + q * 1.57f);
                Color nCol = (q % 2 == 0) ? AnsiCyan : AnsiGold;
                AddSmoothRadialGlow(glowBatch, canvasRid, glowTexRid, nodePos, 18f * scale, nCol, nCol, AnsiWhite, 0.34f * nodePulse * ringAlpha);
                AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                    this, font, '◈', nodePos, ang, 16, nCol, AnsiWhite,
                    0.94f * nodePulse * ringAlpha, 1.0f, 0.18f, simplifyBloom: false, lowPerf: lowPerf);
            }

            // 3. Dial Ring 3 (Outer Notched Degree Ring, r ~ 274px, slow clockwise) in gold / magenta / cyan
            float outerR = 274f * scale * breathe;
            float outerSpin = t * 0.11f + _spinOffset * 0.32f;
            int outerLen = OuterConstellationGlyphs.Length;
            for (int i = 0; i < outerLen; i++)
            {
                char ch = OuterConstellationGlyphs[i];
                if (isMobile && ch == '·')
                    continue;
                float ang = outerSpin + i * (MathF.Tau / outerLen);
                Vector2 pos = new(MathF.Cos(ang) * outerR, MathF.Sin(ang) * outerR);
                float tangentRot = ang + MathF.PI * 0.5f;

                float twinkle = 0.68f + 0.32f * MathF.Sin(qt12 * 4.2f + i * 0.78f);
                Color glowCol = (i % 4) switch
                {
                    0 => AnsiGold,
                    1 => AnsiCyan,
                    2 => AnsiMagenta,
                    _ => AnsiViolet,
                };
                bool isNode = ch is '◈' or '┼';
                Color coreCol = isNode ? AnsiWhite : glowCol.Lerp(AnsiWhite, 0.42f);
                int fs = ch == '◈' ? 17 : (ch == '┼' ? 15 : 12);
                bool singlePassDot = lowPerf && ch == '·';
                AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                    this, font, ch, pos, tangentRot, fs,
                    glowCol, coreCol, (isNode ? 0.88f : 0.58f + 0.24f * twinkle) * ringAlpha,
                    1.0f + 0.06f * twinkle, singlePassDot ? 0f : (isNode ? 0.18f : 0.06f),
                    simplifyBloom: singlePassDot, lowPerf: lowPerf);
            }

            // 4. Subtle Harmonic Oscilloscope Sine Tick Line undulating behind the dorsal crest
            //    When AsciiGlyphAtlas is ready, keep all glows & glyphs in a single combined pass and draw the
            //    oscilloscope carrier line once between the unified glow flush and unified glyph flush (3 draw calls total).
            Color oscLineCol = hurt > 0.15f ? AnsiMagenta : AnsiCyan.Lerp(AnsiEmerald, 0.40f);
            Color oscStrokeCol = WithAlpha(oscLineCol, (0.24f + 0.16f * pulse) * a);
            bool deferOscLine = AsciiGlyphAtlas.IsReady && atlasRid.IsValid && canvasRid.IsValid;
            {
                const int oscCols = 23;
                float oscSpan = 198f * scale;
                float oscBaseY = -152f * scale * breathe;
                float oscAmp = (6.5f + 6.0f * pulse) * scale;
                for (int i = 0; i < oscCols; i++)
                {
                    float u = i / (float)(oscCols - 1);
                    float env = MathF.Sin(u * MathF.PI);
                    float x = Godot.Mathf.Lerp(-oscSpan, oscSpan, u);
                    float wave = MathF.Sin(u * MathF.Tau * 2.2f - t * 3.4f) * oscAmp * env;
                    _oscPts[i] = new Vector2(x, oscBaseY + wave);
                }
                if (!deferOscLine)
                {
                    if (glowBatch.HasPending)
                        glowBatch.Flush(canvasRid, glowTexRid);
                    if (glyphBatch.HasPending)
                        glyphBatch.Flush(canvasRid, atlasRid);
                    DrawPolyline(_oscPts, oscStrokeCol, 1.35f, true);
                }
                int oscStep = lowPerf ? 4 : 2;
                for (int i = 0; i < oscCols; i += oscStep)
                {
                    float u = i / (float)(oscCols - 1);
                    float env = MathF.Sin(u * MathF.PI);
                    if (env <= 0.14f)
                        continue;
                    char oc = OscilloscopeChars[(i + (int)MathF.Floor(qt12 * 8f)) % OscilloscopeChars.Length];
                    AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                        this, font, oc, _oscPts[i], 0f, 11,
                        oscLineCol, oscLineCol.Lerp(AnsiWhite, 0.52f),
                        (0.56f + 0.24f * pulse) * env * a, 1.0f, 0.08f, simplifyBloom: false, lowPerf: lowPerf);
                }
            }

            // 5. Sculptural Celestial Astrolabe Cardinal Arcs (pure curved ANSI typography at 45° diagonals —
            //    ZERO boxy sniper brackets!) framing the halo with quiet calligraphic elegance
            float arcR = 298f * scale * breathe;
            float arcSpin = -t * 0.06f;
            Color arcGlowA = hurt > 0.15f ? AnsiMagenta : AnsiCyan;
            Color arcGlowB = hurt > 0.15f ? AnsiMagenta : AnsiGold;
            const string diagArcGlyphs = "·═◈═·";
            for (int q = 0; q < 4; q++)
            {
                float baseAng = arcSpin + (q * 0.5f + 0.25f) * MathF.PI;
                Color qGlow = (q % 2 == 0) ? arcGlowA : arcGlowB;
                for (int k = 0; k < diagArcGlyphs.Length; k++)
                {
                    float offAng = (k - 2) * 0.065f;
                    float ang = baseAng + offAng;
                    Vector2 pt = new(MathF.Cos(ang) * arcR, MathF.Sin(ang) * arcR);
                    char g = diagArcGlyphs[k];
                    bool isGem = g == '◈';
                    AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                        this, font, g, pt, ang + MathF.PI * 0.5f, isGem ? 17 : 13,
                        qGlow, isGem ? AnsiWhite : qGlow.Lerp(AnsiWhite, 0.44f),
                        (isGem ? 0.90f : 0.62f) * ringAlpha, 1.0f, isGem ? 0.16f : 0.08f, simplifyBloom: false, lowPerf: lowPerf);
                }
            }

            // 6. Sculptural Unicode Block-Bar Whale-Song Harmonic Wave (▁▂▃▄▅▆▇█) nestled gently along
            //    the lower ventral arc — authentic ANSI character craft reacting to breathing & TriggerPulse!
            {
                int harmCols = lowPerf ? 11 : 17;
                float harmSpan = 166f * scale;
                float harmBaseY = 178f * scale * breathe;
                for (int i = 0; i < harmCols; i++)
                {
                    float u = i / (float)(harmCols - 1);
                    float env = MathF.Sin(u * MathF.PI);
                    if (env <= 0.08f)
                        continue;

                    float x = Godot.Mathf.Lerp(-harmSpan, harmSpan, u);
                    float archY = harmBaseY + MathF.Cos((u - 0.5f) * MathF.PI) * 14f * scale;
                    float wave = 0.5f + 0.5f * MathF.Sin(qt12 * 4.8f - MathF.Abs(u - 0.5f) * 8.5f + i * 0.35f);
                    float level = Godot.Mathf.Clamp((0.18f + 0.58f * wave + 0.32f * MathF.Min(pulse, 1.0f)) * env, 0.05f, 1.0f);
                    int barIdx = Math.Clamp((int)MathF.Floor(level * HarmonicBarGlyphs.Length), 0, HarmonicBarGlyphs.Length - 1);
                    Color hCol = hurt > 0.15f
                        ? AnsiMagenta
                        : (barIdx >= 5 ? AnsiGold : (barIdx >= 3 ? AnsiCyan : AnsiEmerald));
                    AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                        this, font, HarmonicBarGlyphs[barIdx], new Vector2(x, archY), 0f, 14,
                        hCol, hCol.Lerp(AnsiWhite, 0.36f + 0.25f * level),
                        (0.42f + 0.36f * env + 0.16f * MathF.Min(pulse, 1.0f)) * a, 1.0f, 0.09f, simplifyBloom: false, lowPerf: lowPerf);
                }
            }

            // 7. Slowly drifting luminous orbital data-rune motes (@ # 0 1 ~ * + ◈) behind the whale
            int moteCount = lowPerf ? 12 : 20;
            int step12 = (int)MathF.Floor(MathF.Max(0f, t) * 12f);
            for (int i = 0; i < moteCount; i++)
            {
                float fi = i;
                float speed = 0.075f + (i % 4) * 0.022f;
                float life = (t * speed + fi * 0.173f) % 1.0f;
                if (life < 0f)
                    life += 1.0f;

                float env = MathF.Sin(life * MathF.PI);
                if (env <= 0.04f)
                    continue;

                float sideSign = (i % 2 == 0) ? -1f : 1f;
                float baseX = sideSign * (134f + ((i * 53) % 192));
                float swayX = MathF.Sin(t * (0.9f + (i % 3) * 0.35f) + fi * 1.7f) * 18f;
                float y = Godot.Mathf.Lerp(186f, -220f, life);
                Vector2 pos = new((baseX + swayX) * bloom, y * bloom);

                int cycleRate = 1 + (i % 3);
                char moteCh = AmbientMoteChars[(i * 3 + (step12 / (4 - cycleRate + 1))) % AmbientMoteChars.Length];
                Color mc = (i % 5) switch
                {
                    0 => AnsiCyan,
                    1 => AnsiMagenta,
                    2 => AnsiGold,
                    3 => AnsiEmerald,
                    _ => AnsiViolet,
                };
                float flicker = 0.72f + 0.28f * MathF.Sin(qt12 * 6.5f + fi * 2.3f);
                int fs = 13 + (i % 3) * 2;
                AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                    this, font, moteCh, pos, 0f, fs,
                    mc, mc.Lerp(AnsiWhite, 0.45f), 0.74f * env * flicker * a,
                    1.0f, 0.10f, simplifyBloom: false, lowPerf: lowPerf);
            }

            if (glowBatch.HasPending)
                glowBatch.Flush(canvasRid, glowTexRid);
            if (deferOscLine)
                DrawPolyline(_oscPts, oscStrokeCol, 1.35f, true);
            if (glyphBatch.HasPending)
                glyphBatch.Flush(canvasRid, atlasRid);
        }
        finally
        {
            glowBatch.Clear();
            glyphBatch.Clear();
        }
    }

    internal static void DrawSmoothRadialGlow(
        CanvasItem item,
        Vector2 center,
        float radius,
        Color outerTint,
        Color midTint,
        Color coreTint,
        float alpha)
    {
        if (alpha <= 0.004f || radius < 4f)
            return;

        NAsciiTheatreStage.DrawSmoothGlow(item, center, radius, outerTint, alpha * 0.38f);
        NAsciiTheatreStage.DrawSmoothGlow(item, center, radius * 0.68f, midTint, alpha * 0.48f);
        NAsciiTheatreStage.DrawSmoothGlow(item, center, radius * 0.34f, coreTint, alpha * 0.62f);
    }

    internal static void AddSmoothRadialGlow(
        NRealismTheatreStage.PuffQuadBatch glowBatch,
        Rid canvasRid,
        Rid glowTexRid,
        Vector2 center,
        float radius,
        Color outerTint,
        Color midTint,
        Color coreTint,
        float alpha)
    {
        if (alpha <= 0.004f || radius < 4f)
            return;

        NAsciiTheatreStage.AddSmoothGlow(glowBatch, canvasRid, glowTexRid, center, radius, outerTint, alpha * 0.38f);
        NAsciiTheatreStage.AddSmoothGlow(glowBatch, canvasRid, glowTexRid, center, radius * 0.68f, midTint, alpha * 0.48f);
        NAsciiTheatreStage.AddSmoothGlow(glowBatch, canvasRid, glowTexRid, center, radius * 0.34f, coreTint, alpha * 0.62f);
    }

    internal static bool IsProceduralCp437(char ch) => ch is
        '█' or '▓' or '▒' or '░' or
        '▁' or '▂' or '▃' or '▄' or '▅' or '▆' or '▇' or
        '▀' or '▌' or '▐' or
        '═' or '─' or '║' or '│' or
        '╔' or '╗' or '╚' or '╝' or
        '┌' or '┐' or '└' or '┘' or
        '╤' or '╧' or
        '╬' or '┼' or '·' or
        '◎' or '◈' or '●' or '○' or
        '≈' or '»' or '«';

    /// <summary>
    /// Draws razor-sharp IBM VGA / CP437 box-drawing, shade-block, and geometric astrolabe glyphs centered at
    /// local <c>(0, 0)</c> with 2-pass phosphor bloom. Guarantees ZERO missing-glyph tofu boxes on every platform!
    /// </summary>
    internal static void DrawProceduralCp437Glyph(
        CanvasItem item,
        char ch,
        float sizePx,
        Color glowCol,
        Color coreCol,
        float alpha) =>
        DrawProceduralCp437GlyphAt(item, ch, Vector2.Zero, sizePx, glowCol, coreCol, alpha, suppressInnerGlow: false, simplifyBloom: false, lowPerf: ThingsPerfProfile.IsLowPerfEnabled);

    internal static void DrawProceduralCp437GlyphForAtlas(
        CanvasItem item,
        char ch,
        Vector2 offset,
        float sizePx,
        bool isHalo) =>
        DrawProceduralCp437GlyphAt(
            item,
            ch,
            offset,
            sizePx,
            Colors.White,
            Colors.White,
            1.0f,
            suppressInnerGlow: true,
            simplifyBloom: !isHalo,
            lowPerf: false,
            atlasHaloPass: isHalo,
            forceFullStipple: true);

    private static void DrawProceduralCp437GlyphAt(
        CanvasItem item,
        char ch,
        Vector2 offset,
        float sizePx,
        Color glowCol,
        Color coreCol,
        float alpha,
        bool suppressInnerGlow,
        bool simplifyBloom,
        bool lowPerf,
        bool atlasHaloPass = false,
        bool forceFullStipple = false)
    {
        if (alpha <= 0.004f || sizePx < 4f)
            return;

        float cw = sizePx * 0.58f;
        float chH = sizePx * 0.76f;
        float hw = cw * 0.5f;
        float hh = chH * 0.5f;
        float glowW = MathF.Max(3.0f, sizePx * 0.19f);
        float coreW = MathF.Max(1.30f, sizePx * 0.090f);
        float gap = MathF.Max(1.60f, sizePx * 0.112f);

        bool singlePass = !atlasHaloPass && (simplifyBloom || alpha < 0.25f || (lowPerf && sizePx <= 12f));
        bool allowInnerGlow = !atlasHaloPass && !suppressInnerGlow && !simplifyBloom && alpha >= (lowPerf ? 0.42f : 0.24f);
        Color blendedGlow = atlasHaloPass
            ? new Color(1f, 1f, 1f, 0.84f)
            : WithAlpha(glowCol.Lerp(coreCol, 0.18f), 0.52f * alpha);
        Color outerAtlasHalo = new(1f, 1f, 1f, 0.44f);
        Color core = atlasHaloPass
            ? new Color(1f, 1f, 1f, 0.94f)
            : WithAlpha(coreCol, 0.98f * alpha);

        void DrawBar(Vector2 p0, Vector2 p1)
        {
            Vector2 a = offset + p0;
            Vector2 b = offset + p1;
            if (atlasHaloPass)
                item.DrawLine(a, b, outerAtlasHalo, glowW * 1.40f, true);
            if (!singlePass)
                item.DrawLine(a, b, blendedGlow, glowW, true);
            item.DrawLine(a, b, core, coreW, true);
        }

        void DrawElbow(Vector2 a, Vector2 corner, Vector2 b)
        {
            Cp437ElbowBuf[0] = offset + a;
            Cp437ElbowBuf[1] = offset + corner;
            Cp437ElbowBuf[2] = offset + b;
            if (atlasHaloPass)
                item.DrawPolyline(Cp437ElbowBuf, outerAtlasHalo, glowW * 1.40f, true);
            if (!singlePass)
                item.DrawPolyline(Cp437ElbowBuf, blendedGlow, glowW, true);
            item.DrawPolyline(Cp437ElbowBuf, core, coreW, true);
        }

        void DrawHaloBlockRect(Rect2 r)
        {
            if (atlasHaloPass)
            {
                float padOuter = MathF.Max(2.8f, sizePx * 0.12f);
                float padInner = MathF.Max(1.4f, sizePx * 0.06f);
                item.DrawRect(r.Grow(padOuter), outerAtlasHalo);
                item.DrawRect(r.Grow(padInner), blendedGlow);
            }
            item.DrawRect(r, core);
        }

        switch (ch)
        {
            case '█':
                if (allowInnerGlow)
                    NAsciiTheatreStage.DrawSmoothGlow(item, offset, sizePx * 0.72f, glowCol, 0.24f * alpha);
                DrawHaloBlockRect(new Rect2(offset.X - hw * 0.88f, offset.Y - hh * 0.90f, cw * 0.88f, chH * 0.90f));
                break;

            case '▁':
            case '▂':
            case '▃':
            case '▄':
            case '▅':
            case '▆':
            case '▇':
            {
                float frac = (ch - '▁' + 1) / 8.0f;
                float bh = MathF.Max(1.6f, chH * 0.90f * frac);
                float bw = cw * 0.84f;
                float topY = hh * 0.90f - bh;
                if (allowInnerGlow)
                    NAsciiTheatreStage.DrawSmoothGlow(item, new Vector2(offset.X, offset.Y + topY + bh * 0.5f), sizePx * 0.56f, glowCol, 0.20f * alpha);
                DrawHaloBlockRect(new Rect2(offset.X - bw * 0.5f, offset.Y + topY, bw, bh));
                break;
            }

            case '▀':
                if (allowInnerGlow)
                    NAsciiTheatreStage.DrawSmoothGlow(item, new Vector2(offset.X, offset.Y - hh * 0.45f), sizePx * 0.56f, glowCol, 0.20f * alpha);
                DrawHaloBlockRect(new Rect2(offset.X - hw * 0.88f, offset.Y - hh * 0.90f, cw * 0.88f, chH * 0.45f));
                break;

            case '▌':
                if (allowInnerGlow)
                    NAsciiTheatreStage.DrawSmoothGlow(item, new Vector2(offset.X - hw * 0.44f, offset.Y), sizePx * 0.56f, glowCol, 0.20f * alpha);
                DrawHaloBlockRect(new Rect2(offset.X - hw * 0.88f, offset.Y - hh * 0.90f, cw * 0.44f, chH * 0.90f));
                break;

            case '▐':
                if (allowInnerGlow)
                    NAsciiTheatreStage.DrawSmoothGlow(item, new Vector2(offset.X + hw * 0.44f, offset.Y), sizePx * 0.56f, glowCol, 0.20f * alpha);
                DrawHaloBlockRect(new Rect2(offset.X, offset.Y - hh * 0.90f, cw * 0.44f, chH * 0.90f));
                break;

            case '▓':
            case '▒':
            case '░':
            {
                if (allowInnerGlow)
                {
                    float backA = ch == '▓' ? 0.20f : (ch == '▒' ? 0.14f : 0.09f);
                    NAsciiTheatreStage.DrawSmoothGlow(item, offset, sizePx * 0.65f, glowCol, backA * alpha);
                }
                if (!forceFullStipple && lowPerf && ch == '▓')
                {
                    // Compact stippled approximation in LowPerf (3 rects instead of 9)
                    item.DrawRect(new Rect2(offset.X - hw * 0.86f, offset.Y - hh * 0.88f, cw * 0.86f, chH * 0.88f), WithAlpha(coreCol, 0.72f * alpha));
                    float barH = MathF.Max(1.2f, chH * 0.22f);
                    item.DrawRect(new Rect2(offset.X - hw * 0.80f, offset.Y - hh * 0.70f, cw * 0.56f, barH), core);
                    item.DrawRect(new Rect2(offset.X - hw * 0.22f, offset.Y + hh * 0.16f, cw * 0.56f, barH), core);
                    break;
                }
                const int cols = 3;
                const int rows = 4;
                float cellW = cw / cols;
                float cellH = chH / rows;
                float pad = MathF.Max(0.45f, sizePx * 0.025f);
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        bool filled = ch switch
                        {
                            '▓' => ((r + c) % 4) != 3,
                            '▒' => ((r + c) & 1) == 0,
                            _ => (r % 2 == 0) && (((c + (r / 2)) & 1) == 0),
                        };
                        if (!filled)
                            continue;

                        float rx = offset.X - hw + c * cellW + pad;
                        float ry = offset.Y - hh + r * cellH + pad;
                        float rw = MathF.Max(1.2f, cellW - pad * 2f);
                        float rh = MathF.Max(1.2f, cellH - pad * 2f);
                        DrawHaloBlockRect(new Rect2(rx, ry, rw, rh));
                    }
                }
                break;
            }

            case '═':
                DrawBar(new Vector2(-hw, -gap), new Vector2(hw, -gap));
                DrawBar(new Vector2(-hw, gap), new Vector2(hw, gap));
                break;

            case '─':
                DrawBar(new Vector2(-hw, 0f), new Vector2(hw, 0f));
                break;

            case '║':
                DrawBar(new Vector2(-gap, -hh), new Vector2(-gap, hh));
                DrawBar(new Vector2(gap, -hh), new Vector2(gap, hh));
                break;

            case '│':
                DrawBar(new Vector2(0f, -hh), new Vector2(0f, hh));
                break;

            case '╔':
                DrawElbow(new Vector2(hw, -gap), new Vector2(-gap, -gap), new Vector2(-gap, hh));
                DrawElbow(new Vector2(hw, gap), new Vector2(gap, gap), new Vector2(gap, hh));
                break;

            case '╗':
                DrawElbow(new Vector2(-hw, -gap), new Vector2(gap, -gap), new Vector2(gap, hh));
                DrawElbow(new Vector2(-hw, gap), new Vector2(-gap, gap), new Vector2(-gap, hh));
                break;

            case '╚':
                DrawElbow(new Vector2(hw, gap), new Vector2(-gap, gap), new Vector2(-gap, -hh));
                DrawElbow(new Vector2(hw, -gap), new Vector2(gap, -gap), new Vector2(gap, -hh));
                break;

            case '╝':
                DrawElbow(new Vector2(-hw, gap), new Vector2(gap, gap), new Vector2(gap, -hh));
                DrawElbow(new Vector2(-hw, -gap), new Vector2(-gap, -gap), new Vector2(-gap, -hh));
                break;

            case '┌':
                DrawElbow(new Vector2(hw, 0f), new Vector2(0f, 0f), new Vector2(0f, hh));
                break;

            case '┐':
                DrawElbow(new Vector2(-hw, 0f), new Vector2(0f, 0f), new Vector2(0f, hh));
                break;

            case '└':
                DrawElbow(new Vector2(hw, 0f), new Vector2(0f, 0f), new Vector2(0f, -hh));
                break;

            case '┘':
                DrawElbow(new Vector2(-hw, 0f), new Vector2(0f, 0f), new Vector2(0f, -hh));
                break;

            case '╤':
                DrawBar(new Vector2(-hw, -gap), new Vector2(hw, -gap));
                DrawBar(new Vector2(-hw, gap), new Vector2(hw, gap));
                DrawBar(new Vector2(0f, gap), new Vector2(0f, hh));
                break;

            case '╧':
                DrawBar(new Vector2(-hw, -gap), new Vector2(hw, -gap));
                DrawBar(new Vector2(-hw, gap), new Vector2(hw, gap));
                DrawBar(new Vector2(0f, -hh), new Vector2(0f, -gap));
                break;

            case '╬':
                DrawElbow(new Vector2(-hw, -gap), new Vector2(-gap, -gap), new Vector2(-gap, -hh));
                DrawElbow(new Vector2(hw, -gap), new Vector2(gap, -gap), new Vector2(gap, -hh));
                DrawElbow(new Vector2(-hw, gap), new Vector2(-gap, gap), new Vector2(-gap, hh));
                DrawElbow(new Vector2(hw, gap), new Vector2(gap, gap), new Vector2(gap, hh));
                break;

            case '┼':
                DrawBar(new Vector2(-hw, 0f), new Vector2(hw, 0f));
                DrawBar(new Vector2(0f, -hh), new Vector2(0f, hh));
                break;

            case '·':
            {
                float dotR = MathF.Max(1.5f, sizePx * 0.100f);
                if (allowInnerGlow)
                    NAsciiTheatreStage.DrawSmoothGlow(item, offset, dotR * 3.0f, glowCol, 0.36f * alpha);
                DrawHaloBlockRect(new Rect2(offset.X - dotR, offset.Y - dotR, dotR * 2f, dotR * 2f));
                break;
            }

            case '◈':
            {
                float dr = MathF.Max(3.2f, sizePx * 0.34f);
                Cp437DiamondBuf[0] = new Vector2(offset.X, offset.Y - dr);
                Cp437DiamondBuf[1] = new Vector2(offset.X + dr, offset.Y);
                Cp437DiamondBuf[2] = new Vector2(offset.X, offset.Y + dr);
                Cp437DiamondBuf[3] = new Vector2(offset.X - dr, offset.Y);
                Cp437DiamondBuf[4] = new Vector2(offset.X, offset.Y - dr);
                if (atlasHaloPass)
                    item.DrawPolyline(Cp437DiamondBuf, outerAtlasHalo, glowW * 1.25f, true);
                if (!singlePass)
                    item.DrawPolyline(Cp437DiamondBuf, blendedGlow, glowW * 0.85f, true);
                item.DrawPolyline(Cp437DiamondBuf, core, coreW * 0.95f, true);
                float ir = MathF.Max(1.3f, dr * 0.32f);
                item.DrawRect(new Rect2(offset.X - ir, offset.Y - ir, ir * 2f, ir * 2f), core);
                break;
            }

            case '◎':
            {
                float rOut = MathF.Max(3.6f, sizePx * 0.36f);
                int arcSegs = atlasHaloPass ? 20 : (lowPerf ? 12 : 16);
                if (atlasHaloPass)
                    item.DrawArc(offset, rOut, 0f, MathF.Tau, arcSegs, outerAtlasHalo, glowW * 1.25f, true);
                if (!singlePass)
                    item.DrawArc(offset, rOut, 0f, MathF.Tau, arcSegs, blendedGlow, glowW * 0.85f, true);
                item.DrawArc(offset, rOut, 0f, MathF.Tau, arcSegs, core, coreW * 0.92f, true);
                float dotR = MathF.Max(1.4f, rOut * 0.34f);
                item.DrawCircle(offset, dotR, core);
                break;
            }

            case '○':
            {
                float rOut = MathF.Max(3.0f, sizePx * 0.28f);
                int arcSegs = atlasHaloPass ? 18 : (lowPerf ? 12 : 14);
                if (atlasHaloPass)
                    item.DrawArc(offset, rOut, 0f, MathF.Tau, arcSegs, outerAtlasHalo, glowW * 1.20f, true);
                if (!singlePass)
                    item.DrawArc(offset, rOut, 0f, MathF.Tau, arcSegs, blendedGlow, glowW * 0.80f, true);
                item.DrawArc(offset, rOut, 0f, MathF.Tau, arcSegs, core, coreW * 0.92f, true);
                break;
            }

            case '●':
            {
                float rDot = MathF.Max(2.2f, sizePx * 0.23f);
                if (allowInnerGlow)
                    NAsciiTheatreStage.DrawSmoothGlow(item, offset, rDot * 2.5f, glowCol, 0.55f * alpha);
                if (atlasHaloPass)
                {
                    item.DrawCircle(offset, rDot + MathF.Max(2.8f, sizePx * 0.11f), outerAtlasHalo);
                    item.DrawCircle(offset, rDot + MathF.Max(1.4f, sizePx * 0.055f), blendedGlow);
                }
                item.DrawCircle(offset, rDot, core);
                break;
            }

            case '≈':
            {
                for (int wv = -1; wv <= 1; wv += 2)
                {
                    float yOff = offset.Y + wv * gap * 0.9f;
                    Cp437WaveBuf[0] = new Vector2(offset.X - hw, yOff + gap * 0.45f);
                    Cp437WaveBuf[1] = new Vector2(offset.X - hw * 0.34f, yOff - gap * 0.55f);
                    Cp437WaveBuf[2] = new Vector2(offset.X + hw * 0.34f, yOff + gap * 0.55f);
                    Cp437WaveBuf[3] = new Vector2(offset.X + hw, yOff - gap * 0.45f);
                    if (atlasHaloPass)
                        item.DrawPolyline(Cp437WaveBuf, outerAtlasHalo, glowW * 1.20f, true);
                    if (!singlePass)
                        item.DrawPolyline(Cp437WaveBuf, blendedGlow, glowW * 0.80f, true);
                    item.DrawPolyline(Cp437WaveBuf, core, coreW * 0.92f, true);
                }
                break;
            }

            case '»':
            case '«':
            {
                float dir = ch == '»' ? 1f : -1f;
                float chevW = hw * 0.55f;
                float chevH = hh * 0.62f;
                for (int k = 0; k < 2; k++)
                {
                    float xShift = (k - 0.5f) * chevW * 1.15f;
                    DrawElbow(
                        new Vector2(xShift - dir * chevW * 0.5f, -chevH),
                        new Vector2(xShift + dir * chevW * 0.5f, 0f),
                        new Vector2(xShift - dir * chevW * 0.5f, chevH));
                }
                break;
            }
        }
    }

    /// <summary>
    /// Draws a single centered glowing monospace character rotated cleanly at <paramref name="pos"/>
    /// using smooth Gaussian phosphor bloom + razor-sharp core, skipping canvas transforms when axis-aligned.
    /// </summary>
    internal static void DrawRotatedGlyph(
        CanvasItem item,
        Font? font,
        char ch,
        Vector2 pos,
        float rot,
        int fontSize,
        Color glowCol,
        Color coreCol,
        float alpha,
        float scale = 1.0f,
        float haloStrength = 0.14f) =>
        DrawRotatedGlyphCore(item, font, ch, pos, rot, fontSize, glowCol, coreCol, alpha, scale, haloStrength, simplifyBloom: false, lowPerf: ThingsPerfProfile.IsLowPerfEnabled);

    internal static void DrawRotatedGlyphCore(
        CanvasItem item,
        Font? font,
        char ch,
        Vector2 pos,
        float rot,
        int fontSize,
        Color glowCol,
        Color coreCol,
        float alpha,
        float scale,
        float haloStrength,
        bool simplifyBloom) =>
        DrawRotatedGlyphCore(
            item, font, ch, pos, rot, fontSize, glowCol, coreCol, alpha, scale,
            haloStrength, simplifyBloom, ThingsPerfProfile.IsLowPerfEnabled);

    internal static void DrawRotatedGlyphCore(
        CanvasItem item,
        Font? font,
        char ch,
        Vector2 pos,
        float rot,
        int fontSize,
        Color glowCol,
        Color coreCol,
        float alpha,
        float scale,
        float haloStrength,
        bool simplifyBloom,
        bool lowPerf)
    {
        if (alpha <= 0.005f || fontSize < 4 || scale <= 0.05f || ch == ' ')
            return;

        if (AsciiGlyphAtlas.IsReady && AsciiGlyphAtlas.TryGetEntry(ch, out _))
        {
            Rid canvasRid = item.GetCanvasItem();
            Rid atlasRid = AsciiGlyphAtlas.AtlasRid;
            Rid glowTexRid = NAsciiTheatreStage.GetSoftGlowTextureRid();
            if (canvasRid.IsValid && atlasRid.IsValid)
            {
                NRealismTheatreStage.PuffQuadBatch glowScratch = NAsciiTheatreStage.SharedGlowBatch;
                GlyphAtlasBatch glyphScratch = NAsciiTheatreStage.SharedGlyphBatch;
                glowScratch.Clear();
                glyphScratch.Clear();
                AddRotatedGlyph(
                    glyphScratch, glowScratch, canvasRid, atlasRid, glowTexRid,
                    item, font, ch, pos, rot, fontSize, glowCol, coreCol, alpha,
                    scale, haloStrength, simplifyBloom, lowPerf);
                if (glowScratch.HasPending)
                    glowScratch.Flush(canvasRid, glowTexRid);
                if (glyphScratch.HasPending)
                    glyphScratch.Flush(canvasRid, atlasRid);
                return;
            }
        }

        bool needsTransform = MathF.Abs(rot) >= 0.002f || MathF.Abs(scale - 1.0f) >= 0.002f;
        Vector2 drawOrigin = needsTransform ? Vector2.Zero : pos;
        if (needsTransform)
            item.DrawSetTransform(pos, rot, new Vector2(scale, scale));

        float haloAlpha = haloStrength * 0.48f * alpha;
        bool drewHalo = !simplifyBloom && haloStrength > 0.004f && haloAlpha > (lowPerf ? 0.045f : 0.022f);
        if (drewHalo)
        {
            NAsciiTheatreStage.DrawSmoothGlow(item, drawOrigin, fontSize * 0.78f, glowCol, haloAlpha);
        }

        if (IsProceduralCp437(ch))
        {
            DrawProceduralCp437GlyphAt(item, ch, drawOrigin, fontSize, glowCol, coreCol, alpha, suppressInnerGlow: drewHalo, simplifyBloom: simplifyBloom, lowPerf: lowPerf);
        }
        else if (font != null)
        {
            char safeCh = (ch >= 33 && ch <= 126) || NAsciiTheatreStage.GetCachedHasChar(font, ch) ? ch : '+';
            string s = GetCachedCharString(safeCh);
            Vector2 sz = NAsciiTheatreStage.GetCachedStringSize(font, s, fontSize);
            float ascent = NAsciiTheatreStage.GetCachedAscent(font, fontSize);
            Vector2 org = new(drawOrigin.X - sz.X * 0.5f, drawOrigin.Y + ascent * 0.36f);

            bool singleString =
                alpha < 0.25f ||
                (simplifyBloom && haloStrength <= 0.004f) ||
                (lowPerf && (alpha < 0.45f || fontSize <= 12 || simplifyBloom));

            if (!singleString)
            {
                if (!lowPerf && !simplifyBloom && fontSize >= 22 && alpha >= 0.65f && haloStrength >= 0.14f)
                {
                    int outerOutline = Math.Clamp((int)MathF.Round(fontSize * 0.32f), 3, 8);
                    int innerOutline = Math.Clamp((int)MathF.Round(fontSize * 0.15f), 2, 4);
                    item.DrawStringOutline(font, org, s, HorizontalAlignment.Left, -1f, fontSize, outerOutline, WithAlpha(glowCol, 0.34f * alpha));
                    item.DrawStringOutline(font, org, s, HorizontalAlignment.Left, -1f, fontSize, innerOutline, WithAlpha(glowCol.Lerp(coreCol, 0.32f), 0.60f * alpha));
                }
                else
                {
                    int mergedOutline = Math.Clamp((int)MathF.Round(fontSize * 0.24f), 2, 7);
                    item.DrawStringOutline(font, org, s, HorizontalAlignment.Left, -1f, fontSize, mergedOutline, WithAlpha(glowCol.Lerp(coreCol, 0.16f), 0.56f * alpha));
                }
            }
            item.DrawString(font, org, s, HorizontalAlignment.Left, -1f, fontSize, WithAlpha(coreCol, 0.98f * alpha));
        }
        else
        {
            float half = fontSize * 0.32f;
            item.DrawRect(new Rect2(drawOrigin.X - half, drawOrigin.Y - half, half * 2f, half * 2f), WithAlpha(coreCol, 0.92f * alpha));
        }

        if (needsTransform)
            item.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    internal static void AddRotatedGlyph(
        GlyphAtlasBatch glyphBatch,
        NRealismTheatreStage.PuffQuadBatch? glowBatch,
        Rid canvasRid,
        Rid atlasRid,
        Rid glowTexRid,
        CanvasItem fallbackItem,
        Font? font,
        char ch,
        Vector2 pos,
        float rot,
        int fontSize,
        Color glowCol,
        Color coreCol,
        float alpha,
        float scale,
        float haloStrength,
        bool simplifyBloom,
        bool lowPerf)
    {
        if (alpha <= 0.005f || fontSize < 4 || scale <= 0.05f || ch == ' ')
            return;

        if (!AsciiGlyphAtlas.IsReady || !atlasRid.IsValid || !canvasRid.IsValid || !AsciiGlyphAtlas.TryGetEntry(ch, out GlyphAtlasEntry entry))
        {
            if (glowBatch != null && glowBatch.HasPending && glowTexRid.IsValid && canvasRid.IsValid)
                glowBatch.Flush(canvasRid, glowTexRid);
            if (glyphBatch.HasPending && atlasRid.IsValid && canvasRid.IsValid)
                glyphBatch.Flush(canvasRid, atlasRid);
            DrawRotatedGlyphCore(
                fallbackItem, font, ch, pos, rot, fontSize, glowCol, coreCol,
                alpha, scale, haloStrength, simplifyBloom, lowPerf);
            return;
        }

        float haloAlpha = haloStrength * 0.48f * alpha;
        bool drewHalo = !simplifyBloom && haloStrength > 0.004f && haloAlpha > (lowPerf ? 0.045f : 0.022f);
        if (drewHalo && glowBatch != null && glowTexRid.IsValid)
        {
            NAsciiTheatreStage.AddSmoothGlow(glowBatch, canvasRid, glowTexRid, pos, fontSize * 0.78f * scale, glowCol, haloAlpha);
        }

        if (IsProceduralCp437(ch))
        {
            bool singlePass = simplifyBloom || alpha < 0.25f || (lowPerf && fontSize <= 12);
            bool allowInnerGlow = !drewHalo && !simplifyBloom && alpha >= (lowPerf ? 0.42f : 0.24f);
            if (allowInnerGlow && glowBatch != null && glowTexRid.IsValid)
            {
                if (ch is '█' or '▁' or '▂' or '▃' or '▄' or '▅' or '▆' or '▇' or '▀' or '▌' or '▐')
                {
                    float gMul = ch == '█' ? 0.72f : 0.56f;
                    float gA = ch == '█' ? 0.24f : 0.20f;
                    NAsciiTheatreStage.AddSmoothGlow(glowBatch, canvasRid, glowTexRid, pos, fontSize * gMul * scale, glowCol, gA * alpha);
                }
                else if (ch is '▓' or '▒' or '░')
                {
                    float backA = ch == '▓' ? 0.20f : (ch == '▒' ? 0.14f : 0.09f);
                    NAsciiTheatreStage.AddSmoothGlow(glowBatch, canvasRid, glowTexRid, pos, fontSize * 0.65f * scale, glowCol, backA * alpha);
                }
                else if (ch == '·')
                {
                    float dotR = MathF.Max(1.5f, fontSize * 0.100f);
                    NAsciiTheatreStage.AddSmoothGlow(glowBatch, canvasRid, glowTexRid, pos, dotR * 3.0f * scale, glowCol, 0.36f * alpha);
                }
                else if (ch == '●')
                {
                    float rDot = MathF.Max(2.2f, fontSize * 0.23f);
                    NAsciiTheatreStage.AddSmoothGlow(glowBatch, canvasRid, glowTexRid, pos, rDot * 2.5f * scale, glowCol, 0.55f * alpha);
                }
            }

            if (!singlePass)
            {
                Color blendedGlow = WithAlpha(glowCol.Lerp(coreCol, 0.18f), 0.52f * alpha);
                glyphBatch.AddGlyph(canvasRid, atlasRid, in entry, haloPass: true, pos, fontSize, rot, scale, blendedGlow);
            }
            glyphBatch.AddGlyph(canvasRid, atlasRid, in entry, haloPass: false, pos, fontSize, rot, scale, WithAlpha(coreCol, 0.98f * alpha));
            return;
        }

        bool singleString =
            alpha < 0.25f ||
            (simplifyBloom && haloStrength <= 0.004f) ||
            (lowPerf && (alpha < 0.45f || fontSize <= 12 || simplifyBloom));

        if (!singleString)
        {
            bool heavyHalo = !lowPerf && !simplifyBloom && fontSize >= 22 && alpha >= 0.65f && haloStrength >= 0.14f;
            float hAlpha = heavyHalo ? 0.64f * alpha : 0.56f * alpha;
            Color hCol = WithAlpha(glowCol.Lerp(coreCol, heavyHalo ? 0.26f : 0.16f), hAlpha);
            glyphBatch.AddGlyph(canvasRid, atlasRid, in entry, haloPass: true, pos, fontSize, rot, scale, hCol);
        }

        glyphBatch.AddGlyph(canvasRid, atlasRid, in entry, haloPass: false, pos, fontSize, rot, scale, WithAlpha(coreCol, 0.98f * alpha));
    }

    /// <summary>
    /// Draws an upright multi-character luminous monospace label centered at <paramref name="centerPos"/>.
    /// Automatically uses crisp monospace CP437 cell layout when box-drawing/shade glyphs are present.
    /// </summary>
    internal static void DrawGlowingGlyph(
        CanvasItem item,
        Font? font,
        string text,
        Vector2 centerPos,
        int fontSize,
        Color glowCol,
        Color coreCol,
        float alpha,
        float scale = 1.0f,
        float haloStrength = 0.0f) =>
        DrawGlowingGlyphCore(
            item, font, text, centerPos, fontSize, glowCol, coreCol, alpha, scale, haloStrength,
            ThingsPerfProfile.IsLowPerfEnabled);

    private static void DrawGlowingGlyphCore(
        CanvasItem item,
        Font? font,
        string text,
        Vector2 centerPos,
        int fontSize,
        Color glowCol,
        Color coreCol,
        float alpha,
        float scale,
        float haloStrength,
        bool lowPerf)
    {
        if (string.IsNullOrEmpty(text) || alpha <= 0.005f || fontSize < 4 || scale <= 0.05f)
            return;

        if (AsciiGlyphAtlas.IsReady && AsciiGlyphAtlas.SupportsAllChars(text))
        {
            Rid canvasRid = item.GetCanvasItem();
            Rid atlasRid = AsciiGlyphAtlas.AtlasRid;
            Rid glowTexRid = NAsciiTheatreStage.GetSoftGlowTextureRid();
            if (canvasRid.IsValid && atlasRid.IsValid)
            {
                NRealismTheatreStage.PuffQuadBatch glowScratch = NAsciiTheatreStage.SharedGlowBatch;
                GlyphAtlasBatch glyphScratch = NAsciiTheatreStage.SharedGlyphBatch;
                glowScratch.Clear();
                glyphScratch.Clear();
                AddGlowingGlyph(
                    glyphScratch, glowScratch, canvasRid, atlasRid, glowTexRid,
                    item, font, text, centerPos, fontSize, glowCol, coreCol, alpha, scale, haloStrength, lowPerf);
                if (glowScratch.HasPending)
                    glowScratch.Flush(canvasRid, glowTexRid);
                if (glyphScratch.HasPending)
                    glyphScratch.Flush(canvasRid, atlasRid);
                return;
            }
        }

        bool hasCp437 = false;
        for (int i = 0; i < text.Length; i++)
        {
            if (IsProceduralCp437(text[i]))
            {
                hasCp437 = true;
                break;
            }
        }

        if (hasCp437)
        {
            DrawRotatedTextRow(item, font, text, centerPos, 0f, fontSize, fontSize * 0.58f, glowCol, coreCol, alpha, scale, haloStrength);
            return;
        }

        if (font == null)
            return;

        bool needsTransform = MathF.Abs(scale - 1.0f) >= 0.002f;
        Vector2 drawOrigin = needsTransform ? Vector2.Zero : centerPos;
        if (needsTransform)
            item.DrawSetTransform(centerPos, 0f, new Vector2(scale, scale));

        Vector2 sz = NAsciiTheatreStage.GetCachedStringSize(font, text, fontSize);
        float ascent = NAsciiTheatreStage.GetCachedAscent(font, fontSize);
        Vector2 org = new(drawOrigin.X - sz.X * 0.5f, drawOrigin.Y + ascent * 0.36f);

        bool singleString = alpha < 0.25f || (lowPerf && fontSize <= 12);
        if (!singleString)
        {
            if (!lowPerf && fontSize >= 22 && alpha >= 0.70f)
            {
                int outerOutline = Math.Clamp((int)MathF.Round(fontSize * 0.34f), 3, 9);
                int innerOutline = Math.Clamp((int)MathF.Round(fontSize * 0.16f), 2, 4);
                item.DrawStringOutline(font, org, text, HorizontalAlignment.Left, -1f, fontSize, outerOutline, WithAlpha(glowCol, 0.38f * alpha));
                item.DrawStringOutline(font, org, text, HorizontalAlignment.Left, -1f, fontSize, innerOutline, WithAlpha(glowCol.Lerp(coreCol, 0.32f), 0.64f * alpha));
            }
            else
            {
                int mergedOutline = Math.Clamp((int)MathF.Round(fontSize * 0.25f), 2, 7);
                item.DrawStringOutline(font, org, text, HorizontalAlignment.Left, -1f, fontSize, mergedOutline, WithAlpha(glowCol.Lerp(coreCol, 0.18f), 0.60f * alpha));
            }
        }
        item.DrawString(font, org, text, HorizontalAlignment.Left, -1f, fontSize, WithAlpha(coreCol, 0.98f * alpha));

        if (needsTransform)
            item.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    internal static void AddGlowingGlyph(
        GlyphAtlasBatch glyphBatch,
        NRealismTheatreStage.PuffQuadBatch? glowBatch,
        Rid canvasRid,
        Rid atlasRid,
        Rid glowTexRid,
        CanvasItem fallbackItem,
        Font? font,
        string text,
        Vector2 centerPos,
        int fontSize,
        Color glowCol,
        Color coreCol,
        float alpha,
        float scale,
        float haloStrength,
        bool lowPerf)
    {
        if (string.IsNullOrEmpty(text) || alpha <= 0.005f || fontSize < 4 || scale <= 0.05f)
            return;

        if (!AsciiGlyphAtlas.IsReady || !atlasRid.IsValid || !canvasRid.IsValid || !AsciiGlyphAtlas.SupportsAllChars(text))
        {
            if (glowBatch != null && glowBatch.HasPending && glowTexRid.IsValid && canvasRid.IsValid)
                glowBatch.Flush(canvasRid, glowTexRid);
            if (glyphBatch.HasPending && atlasRid.IsValid && canvasRid.IsValid)
                glyphBatch.Flush(canvasRid, atlasRid);
            DrawGlowingGlyphCore(fallbackItem, font, text, centerPos, fontSize, glowCol, coreCol, alpha, scale, haloStrength, lowPerf);
            return;
        }

        bool hasCp437 = false;
        for (int i = 0; i < text.Length; i++)
        {
            if (IsProceduralCp437(text[i]))
            {
                hasCp437 = true;
                break;
            }
        }

        if (hasCp437)
        {
            AddRotatedTextRow(
                glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, fallbackItem,
                font, text, centerPos, 0f, fontSize, fontSize * 0.58f, glowCol, coreCol, alpha, scale, haloStrength, lowPerf);
            return;
        }

        float totalW = 0f;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            totalW += (ch != ' ' && AsciiGlyphAtlas.TryGetEntry(ch, out GlyphAtlasEntry ce))
                ? ce.AdvancePerEm * fontSize * scale
                : fontSize * 0.55f * scale;
        }

        bool singleString = alpha < 0.25f || (lowPerf && fontSize <= 12);
        if (!singleString)
        {
            bool heavyHalo = !lowPerf && fontSize >= 22 && alpha >= 0.70f;
            Color hCol = WithAlpha(glowCol.Lerp(coreCol, heavyHalo ? 0.26f : 0.18f), (heavyHalo ? 0.68f : 0.60f) * alpha);
            float cx = centerPos.X - totalW * 0.5f;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch != ' ' && AsciiGlyphAtlas.TryGetEntry(ch, out GlyphAtlasEntry e))
                {
                    float adv = e.AdvancePerEm * fontSize * scale;
                    glyphBatch.AddGlyph(canvasRid, atlasRid, in e, haloPass: true, new Vector2(cx + adv * 0.5f, centerPos.Y), fontSize, 0f, scale, hCol);
                    cx += adv;
                }
                else
                {
                    cx += fontSize * 0.55f * scale;
                }
            }
        }

        {
            Color cCol = WithAlpha(coreCol, 0.98f * alpha);
            float cx = centerPos.X - totalW * 0.5f;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch != ' ' && AsciiGlyphAtlas.TryGetEntry(ch, out GlyphAtlasEntry e))
                {
                    float adv = e.AdvancePerEm * fontSize * scale;
                    glyphBatch.AddGlyph(canvasRid, atlasRid, in e, haloPass: false, new Vector2(cx + adv * 0.5f, centerPos.Y), fontSize, 0f, scale, cCol);
                    cx += adv;
                }
                else
                {
                    cx += fontSize * 0.55f * scale;
                }
            }
        }
    }

    /// <summary>
    /// Draws a monospace string laid out along a rotated axis centered at <paramref name="centerPos"/>.
    /// </summary>
    internal static void DrawRotatedTextRow(
        CanvasItem item,
        Font? font,
        string text,
        Vector2 centerPos,
        float rot,
        int fontSize,
        float charAdvance,
        Color glowCol,
        Color coreCol,
        float alpha,
        float scale = 1.0f,
        float haloStrength = 0.08f)
    {
        if (string.IsNullOrEmpty(text) || alpha <= 0.005f)
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        if (AsciiGlyphAtlas.IsReady && AsciiGlyphAtlas.SupportsAllChars(text))
        {
            Rid canvasRid = item.GetCanvasItem();
            Rid atlasRid = AsciiGlyphAtlas.AtlasRid;
            Rid glowTexRid = NAsciiTheatreStage.GetSoftGlowTextureRid();
            if (canvasRid.IsValid && atlasRid.IsValid)
            {
                NRealismTheatreStage.PuffQuadBatch glowScratch = NAsciiTheatreStage.SharedGlowBatch;
                GlyphAtlasBatch glyphScratch = NAsciiTheatreStage.SharedGlyphBatch;
                glowScratch.Clear();
                glyphScratch.Clear();
                AddRotatedTextRow(
                    glyphScratch, glowScratch, canvasRid, atlasRid, glowTexRid,
                    item, font, text, centerPos, rot, fontSize, charAdvance,
                    glowCol, coreCol, alpha, scale, haloStrength, lowPerf);
                if (glowScratch.HasPending)
                    glowScratch.Flush(canvasRid, glowTexRid);
                if (glyphScratch.HasPending)
                    glyphScratch.Flush(canvasRid, atlasRid);
                return;
            }
        }

        Vector2 axis = new(MathF.Cos(rot), MathF.Sin(rot));
        float step = charAdvance * scale;
        float halfSpan = (text.Length - 1) * 0.5f * step;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch == ' ')
                continue;

            Vector2 pos = centerPos + axis * (i * step - halfSpan);
            DrawRotatedGlyphCore(item, font, ch, pos, rot, fontSize, glowCol, coreCol, alpha, scale, haloStrength, simplifyBloom: false, lowPerf: lowPerf);
        }
    }

    internal static void AddRotatedTextRow(
        GlyphAtlasBatch glyphBatch,
        NRealismTheatreStage.PuffQuadBatch? glowBatch,
        Rid canvasRid,
        Rid atlasRid,
        Rid glowTexRid,
        CanvasItem fallbackItem,
        Font? font,
        string text,
        Vector2 centerPos,
        float rot,
        int fontSize,
        float charAdvance,
        Color glowCol,
        Color coreCol,
        float alpha,
        float scale,
        float haloStrength,
        bool lowPerf)
    {
        if (string.IsNullOrEmpty(text) || alpha <= 0.005f)
            return;

        Vector2 axis = new(MathF.Cos(rot), MathF.Sin(rot));
        float step = charAdvance * scale;
        float halfSpan = (text.Length - 1) * 0.5f * step;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch == ' ')
                continue;

            Vector2 pos = centerPos + axis * (i * step - halfSpan);
            AddRotatedGlyph(
                glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, fallbackItem,
                font, ch, pos, rot, fontSize, glowCol, coreCol, alpha, scale, haloStrength,
                simplifyBloom: false, lowPerf: lowPerf);
        }
    }

    internal static void AddLuminousLineToTriBatch(
        NRealismTheatreStage.CanvasTriBatch triBatch,
        Rid canvasRid,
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

        triBatch.AddFeatheredSegment(canvasRid, p0, p1, coreWidth * 4.5f, WithAlpha(glowColor, alpha * 0.14f));
        triBatch.AddFeatheredSegment(canvasRid, p0, p1, coreWidth * 2.1f, WithAlpha(midColor, alpha * 0.36f));
        triBatch.AddFeatheredSegment(canvasRid, p0, p1, coreWidth, WithAlpha(coreColor, alpha * 0.92f));
    }

    internal static void DrawBoxCornerRing(
        CanvasItem item,
        Vector2 center,
        float radius,
        float rotation,
        Color glowColor,
        Color coreColor,
        float coreWidth,
        float alpha)
    {
        if (alpha <= 0.004f || radius < 12f)
            return;

        float arm = radius * 0.34f;
        float cosR = MathF.Cos(rotation);
        float sinR = MathF.Sin(rotation);
        Vector2 xAxis = new(cosR, sinR);
        Vector2 yAxis = new(-sinR, cosR);

        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                Vector2 corner = center + xAxis * (sx * radius) + yAxis * (sy * radius);
                Vector2 pX = corner - xAxis * (sx * arm);
                Vector2 pY = corner - yAxis * (sy * arm);
                Cp437ElbowBuf[0] = pX;
                Cp437ElbowBuf[1] = corner;
                Cp437ElbowBuf[2] = pY;
                NMaximalistBeastTheatreProps.DrawLuminousPolyline(item, Cp437ElbowBuf, glowColor, glowColor, coreColor, coreWidth, alpha);

                Vector2 inCorner = center + xAxis * (sx * (radius - 6.5f)) + yAxis * (sy * (radius - 6.5f));
                Vector2 inPx = inCorner - xAxis * (sx * (arm * 0.78f));
                Vector2 inPy = inCorner - yAxis * (sy * (arm * 0.78f));
                Cp437ElbowBuf[0] = inPx;
                Cp437ElbowBuf[1] = inCorner;
                Cp437ElbowBuf[2] = inPy;
                item.DrawPolyline(Cp437ElbowBuf, WithAlpha(coreColor, alpha * 0.65f), MathF.Max(0.9f, coreWidth * 0.65f), true);
            }
        }
    }

    private static Vector2[] _octRingOuterBuf = new Vector2[32];
    private static Vector2[] _octRingInnerBuf = new Vector2[32];

    private static Vector2[] EnsureScratch(ref Vector2[] buf, int requiredLen)
    {
        if (buf.Length < requiredLen)
            buf = new Vector2[requiredLen];
        return buf;
    }

    internal static void DrawConvexOctagonalRing(
        CanvasItem item,
        Vector2 center,
        float outerRadius,
        float innerRadius,
        float rotation,
        int sides,
        Color color)
    {
        if (color.A <= 0.004f || sides < 4)
            return;

        float rOut = MathF.Max(outerRadius, 7.5f);
        float rIn = Godot.Mathf.Clamp(innerRadius, 1.5f, rOut - 5.2f);
        int count = sides + 1;
        Vector2[] outerPts = EnsureScratch(ref _octRingOuterBuf, count);
        Vector2[] innerPts = EnsureScratch(ref _octRingInnerBuf, count);
        for (int i = 0; i <= sides; i++)
        {
            float ang = rotation + (i % sides) * (MathF.Tau / sides);
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            outerPts[i] = center + dir * rOut;
            innerPts[i] = center + dir * rIn;
        }

        Rid canvasRid = item.GetCanvasItem();
        if (canvasRid.IsValid)
        {
            NRealismTheatreStage.CanvasTriBatch triBatch = NAsciiTheatreStage.SharedTriBatch;
            triBatch.Clear();
            triBatch.AddQuadStrip(canvasRid, outerPts, innerPts, sides, color);
            triBatch.Flush(canvasRid);
        }
    }

    internal static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Godot.Mathf.Clamp(a, 0f, 1f));
}

/// <summary>
/// 1. Dual baritone-to-soprano kinetic ASCII sonic wavefront (<c>beat == 0</c> electric cyan-emerald,
/// <c>beat == 1</c> vivid magenta-gold): roaring throat muzzle ring, velocity-streaked harmonic carrier
/// ribbons (<c>~ ≈ ═</c>) with drifting hex frequency ticks, 4 staggered multi-tone sonic crescents
/// (<c>@ # % ░ *</c>), target lock-on bracket snap (<c>┌ ┐ └ ┘</c>) + phosphor shockwave burst, and
/// stylized CP437 terminal lock-on banner <c>╔═[ PULSE::01 ]═╗</c> with live signal meter &amp; oscilloscope trace.
/// </summary>
public partial class NAsciiSonicPulseVfx : Node2D
{
    private const float DurationSec = 0.72f;
    private static readonly char[] LeadCrestGlyphs = ['>', ')', '*', '>'];
    private static readonly char[] MidCrestGlyphs = ['@', '#', '%', '░', '*'];
    private static readonly char[] WakeCrestGlyphs = ['~', '≈', '·', '~'];
    private static readonly char[] SineStreamGlyphs = ['~', '≈', '═', '0', '1', '*', '+'];
    private static readonly string[] HexFreqTicks = ["◈", "≈", "0x1A", "0x7F"];
    private static readonly char[] ImpactCrownGlyphs = ['@', '#', '%', '░', '*', '+', '=', '·'];
    private static readonly char[] ImpactSparkGlyphs = ['@', '#', '%', '░', '*', '0', '1', '◈'];
    private static readonly float[] WaveDelays = [0.00f, 0.055f, 0.11f, 0.165f];
    private static readonly float[] WaveScaleMuls0 = [1.10f, 0.98f, 0.86f, 0.74f];
    private static readonly float[] WaveScaleMuls1 = [1.20f, 1.06f, 0.92f, 0.78f];

    private readonly Vector2[] _ribbonTop = new Vector2[22];
    private readonly Vector2[] _ribbonBot = new Vector2[22];
    private Vector2 _from;
    private Vector2 _to;
    private Vector2 _cachedMouthLocal;
    private int _beat;
    private float _elapsed;
    private float _currentP;
    private int _lastDrawTick = int.MinValue;
    private bool _lastDrawLowPerf;
    private float? _deterministicProgress;
    private NCreature? _sourceBoss;
    private Texture2D? _glyphRamp;

    public NAsciiSonicPulseVfx()
    {
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        SetProcess(false);
    }

    public void BindSourceBoss(NCreature? bossNode)
    {
        _sourceBoss = bossNode;
        if (IsInsideTree())
            _cachedMouthLocal = NStarryBeastVfx.ResolveLiveMouthLocal(this, _sourceBoss, _from);
    }

    public override void _Ready()
    {
        _cachedMouthLocal = NStarryBeastVfx.ResolveLiveMouthLocal(this, _sourceBoss, _from);
        AsciiGlyphAtlas.EnsureBakeStarted(this, NAsciiTheatreStage.GetMonoFont());
        SetProcess(!_deterministicProgress.HasValue);
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Godot.Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        if (_deterministicProgress.HasValue)
        {
            _currentP = _deterministicProgress.Value;
            if (IsInsideTree())
                _cachedMouthLocal = NStarryBeastVfx.ResolveLiveMouthLocal(this, _sourceBoss, _from);
            _lastDrawTick = int.MinValue;
            QueueRedraw();
        }
        else
        {
            _lastDrawTick = int.MinValue;
        }
    }

    public static NAsciiSonicPulseVfx Create(Vector2 fromLocal, Vector2 toLocal, int beat = 0)
    {
        Vector2 delta = toLocal - fromLocal;
        if (delta.LengthSquared() < 16f)
        {
            fromLocal = toLocal + new Vector2(632f, -134f);
        }

        var vfx = new NAsciiSonicPulseVfx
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

    public static NAsciiSonicPulseVfx Create(Vector2 targetLocal, int beat = 0) =>
        Create(targetLocal + new Vector2(632f, -134f), targetLocal, beat);

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
        {
            SetProcess(false);
            return;
        }

        _elapsed += (float)delta;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            this.QueueFreeSafely();
            return;
        }

        _currentP = Godot.Mathf.Clamp(progress, 0f, 1f);
        if (!IsVisibleInTree())
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float targetFps = lowPerf ? (ThingsPerfProfile.IsMobileHardware() ? 15f : 20f) : 30f;
        int tick = (int)MathF.Floor(_elapsed * targetFps);
        if (tick != _lastDrawTick || lowPerf != _lastDrawLowPerf)
        {
            _lastDrawTick = tick;
            _lastDrawLowPerf = lowPerf;
            _cachedMouthLocal = NStarryBeastVfx.ResolveLiveMouthLocal(this, _sourceBoss, _from);
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        float p = _currentP;
        float masterFade = 1.0f - Godot.Mathf.SmoothStep(0.74f, 1.0f, p);
        if (masterFade <= 0.005f)
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        _glyphRamp ??= NAsciiTheatreStage.LoadGlyphRamp();
        Font? font = NAsciiTheatreStage.GetMonoFont();
        if (!AsciiGlyphAtlas.IsReady)
            AsciiGlyphAtlas.EnsureBakeStarted(this, font);

        Vector2 mouthNow = _cachedMouthLocal;
        Vector2 delta = _to - mouthNow;
        float dist = MathF.Max(delta.Length(), 32f);
        Vector2 fwd = delta / dist;
        Vector2 perp = new(-fwd.Y, fwd.X);
        float fwdAngle = MathF.Atan2(fwd.Y, fwd.X);
        float uprightAngle = fwd.X < 0f ? fwdAngle - MathF.PI : fwdAngle;

        Color primary = _beat == 0 ? NAsciiBeastTheatreProps.AnsiCyan : NAsciiBeastTheatreProps.AnsiMagenta;
        Color secondary = _beat == 0 ? NAsciiBeastTheatreProps.AnsiEmerald : NAsciiBeastTheatreProps.AnsiGold;
        Color coreCol = _beat == 0
            ? NAsciiBeastTheatreProps.AnsiWhite
            : NAsciiBeastTheatreProps.AnsiGold.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.62f);

        Rid canvasRid = GetCanvasItem();
        Rid atlasRid = AsciiGlyphAtlas.AtlasRid;
        Rid glowTexRid = NAsciiTheatreStage.GetSoftGlowTextureRid();
        GlyphAtlasBatch glyphBatch = NAsciiTheatreStage.SharedGlyphBatch;
        NRealismTheatreStage.PuffQuadBatch glowBatch = NAsciiTheatreStage.SharedGlowBatch;
        NRealismTheatreStage.CanvasTriBatch triBatch = NAsciiTheatreStage.SharedTriBatch;
        glyphBatch.Clear();
        glowBatch.Clear();
        triBatch.Clear();

        try
        {
            // 1. Roaring Throat Vocal Muzzle Ring inside the open jaws (p = 0.00..0.40)
            if (p <= 0.40f)
            {
                float ip = Godot.Mathf.Clamp(p / 0.38f, 0f, 1f);
                float iEase = 1.0f - MathF.Pow(1.0f - ip, 2.2f);
                float iFade = Godot.Mathf.SmoothStep(0.0f, 0.14f, ip) * (1.0f - Godot.Mathf.SmoothStep(0.54f, 1.0f, ip));
                if (iFade > 0.008f)
                {
                    NAsciiBeastTheatreProps.AddSmoothRadialGlow(
                        glowBatch, canvasRid, glowTexRid, mouthNow, Godot.Mathf.Lerp(34f, 74f, iEase),
                        secondary, primary, coreCol, 0.56f * iFade);
                    if (glowBatch.HasPending)
                        glowBatch.Flush(canvasRid, glowTexRid);

                    float mouthRy = Godot.Mathf.Lerp(26f, 72f, iEase);
                    float mouthRx = mouthRy * 0.30f;
                    NMaximalistBeastTheatreProps.DrawLuminousPerspectiveEllipse(
                        this, mouthNow, fwd, perp, mouthRx, mouthRy, 0f, MathF.Tau, 28,
                        primary, secondary, coreCol, 1.4f * iFade, 0.72f * iFade);

                    const int mGlyphs = 16;
                    for (int i = 0; i < mGlyphs; i++)
                    {
                        float ang = i * (MathF.Tau / mGlyphs) + ip * 2.4f;
                        Vector2 gPos = mouthNow + fwd * (MathF.Cos(ang) * mouthRx) + perp * (MathF.Sin(ang) * mouthRy);
                        char ch = (i % 4) switch
                        {
                            0 => '>',
                            1 => ')',
                            2 => '*',
                            _ => '◈',
                        };
                        float rot = (ch is '>' or ')') ? fwdAngle : ang;
                        NAsciiBeastTheatreProps.AddRotatedGlyph(
                            glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                            this, font, ch, gPos, rot, ch == '◈' ? 14 : 16,
                            (i % 2 == 0) ? primary : secondary, coreCol, 0.92f * iFade, 1.0f, 0.14f,
                            simplifyBloom: false, lowPerf: lowPerf);
                    }
                    if (glowBatch.HasPending)
                        glowBatch.Flush(canvasRid, glowTexRid);
                    if (glyphBatch.HasPending)
                        glyphBatch.Flush(canvasRid, atlasRid);
                }
            }

            // 2. Velocity-Streaked Harmonic Carrier Ribbons (~ ≈ ═) & Drifting Harmonic Accents
            //    Fast lead travel synchronizes wavefront arrival right onto damage contact (~0.10s after fire)!
            float packetLead = ComputeWaveTravel(Godot.Mathf.Clamp(p / 0.24f, 0f, 1f));
            float packetTail = ComputeWaveTravel(Godot.Mathf.Clamp((p - 0.16f) / 0.54f, 0f, 1f));
            float strandFade = Godot.Mathf.SmoothStep(0.0f, 0.08f, p) * (1.0f - Godot.Mathf.SmoothStep(0.62f, 0.94f, p));
            if (strandFade > 0.008f && packetLead - packetTail > 0.03f)
            {
                const int ribbonSteps = 22;
                for (int i = 0; i < ribbonSteps; i++)
                {
                    float s = i / (float)(ribbonSteps - 1);
                    float u = Godot.Mathf.Lerp(packetTail, packetLead, s);
                    float env = MathF.Sin(s * MathF.PI);
                    float amp = Godot.Mathf.Lerp(10f, 40f, u) * env;
                    float phaseArg = u * 18f - p * 34f;
                    Vector2 basePt = mouthNow + fwd * (dist * u);
                    _ribbonTop[i] = basePt + perp * (MathF.Sin(phaseArg) * amp);
                    _ribbonBot[i] = basePt - perp * (MathF.Sin(phaseArg + 2.1f) * amp * 0.92f);
                }
                NMaximalistBeastTheatreProps.DrawLuminousPolyline(this, _ribbonTop, primary, secondary, coreCol, 1.15f, 0.34f * strandFade);
                NMaximalistBeastTheatreProps.DrawLuminousPolyline(this, _ribbonBot, secondary, primary, coreCol, 1.15f, 0.32f * strandFade);

                int step14 = (int)MathF.Floor(p * 14f);
                int streamChars = lowPerf ? 12 : 18;
                for (int st = 0; st < 2; st++)
                {
                    float sign = st == 0 ? 1f : -1f;
                    Color stGlow = st == 0 ? primary : secondary;
                    Color stCore = st == 0 ? coreCol : secondary.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.54f);

                    for (int i = 0; i < streamChars; i++)
                    {
                        float s = (i + 0.5f) / streamChars;
                        float u = Godot.Mathf.Lerp(packetTail, packetLead, s);
                        float env = MathF.Sin(s * MathF.PI);
                        if (env <= 0.12f)
                            continue;

                        float amp = Godot.Mathf.Lerp(11f, 40f, u) * env;
                        float phaseArg = u * (18f + st * 5f) - p * 34f + st * 2.1f;
                        float wave = MathF.Sin(phaseArg) * amp * sign;
                        Vector2 gPos = mouthNow + fwd * (dist * u) + perp * wave;

                        char ch = SineStreamGlyphs[(i + step14 + st * 3) % SineStreamGlyphs.Length];
                        float slope = MathF.Cos(phaseArg) * 0.24f * sign;
                        NAsciiBeastTheatreProps.AddRotatedGlyph(
                            glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                            this, font, ch, gPos, uprightAngle + slope, 14,
                            stGlow, stCore, 0.90f * env * strandFade, 1.0f, 0.10f,
                            simplifyBloom: false, lowPerf: lowPerf);
                    }
                }

                // Drifting harmonic glyph accents flanking the carrier waves
                for (int h = 0; h < HexFreqTicks.Length; h++)
                {
                    float hu = Godot.Mathf.Clamp(packetTail + (packetLead - packetTail) * ((h + 0.65f) / HexFreqTicks.Length), 0.08f, 0.94f);
                    float side = (h % 2 == 0) ? 1f : -1f;
                    float lat = side * (46f + 22f * hu);
                    Vector2 hPos = mouthNow + fwd * (dist * hu) + perp * lat;
                    Color hCol = (h % 2 == 0) ? secondary : primary;
                    NAsciiBeastTheatreProps.AddGlowingGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                        this, font, HexFreqTicks[h], hPos, 11,
                        hCol, hCol.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.58f),
                        0.78f * strandFade, 1.0f, 0.0f, lowPerf);
                }
            }

            // 3. 4 Staggered Dense Multi-Tone Sonic Crescents (@ # % ░ *) racing briskly mouthNow -> target
            float[] waveScaleMuls = _beat == 0 ? WaveScaleMuls0 : WaveScaleMuls1;
            for (int w = 0; w < WaveDelays.Length; w++)
            {
                float wp = (p - WaveDelays[w]) / 0.34f;
                if (wp <= 0.0f || wp >= 1.0f)
                    continue;

                float u = ComputeWaveTravel(wp) * 1.04f;
                float wFade = Godot.Mathf.SmoothStep(0.0f, 0.08f, wp) * (1.0f - Godot.Mathf.SmoothStep(0.68f, 1.0f, wp));
                if (wFade <= 0.008f)
                    continue;

                Vector2 center = mouthNow + fwd * (dist * u);
                float ry = Godot.Mathf.Lerp(34f, 132f, u) * waveScaleMuls[w];
                float rx = ry * 0.31f;

                // Layer C (Trailing wake): ~ ≈ ·
                int wakeSlots = lowPerf ? 6 : 9;
                for (int g = 0; g < wakeSlots; g++)
                {
                    float frac = g / (float)(wakeSlots - 1);
                    float gAng = Godot.Mathf.Lerp(-MathF.PI * 0.44f, MathF.PI * 0.44f, frac);
                    float bell = MathF.Cos(gAng);
                    Vector2 gPos = center - fwd * 24f + fwd * (MathF.Cos(gAng) * rx * 0.85f) + perp * (MathF.Sin(gAng) * ry * 0.92f);
                    char ch = WakeCrestGlyphs[(g + w) % WakeCrestGlyphs.Length];
                    NAsciiBeastTheatreProps.AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                        this, font, ch, gPos, fwdAngle + gAng * 0.32f, 13,
                        secondary, secondary.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.38f),
                        0.72f * bell * wFade, 0.98f, 0.08f, simplifyBloom: false, lowPerf: lowPerf);
                }

                // Layer B (Mid tone): @ # % ░ *
                int midSlots = lowPerf ? 9 : 13;
                for (int g = 0; g < midSlots; g++)
                {
                    float frac = g / (float)(midSlots - 1);
                    float gAng = Godot.Mathf.Lerp(-MathF.PI * 0.48f, MathF.PI * 0.48f, frac);
                    float bell = 0.65f + 0.35f * MathF.Cos(gAng);
                    Vector2 gPos = center - fwd * 8f + fwd * (MathF.Cos(gAng) * rx * 0.96f) + perp * (MathF.Sin(gAng) * ry * 0.98f);
                    char ch = MidCrestGlyphs[(g + w + _beat) % MidCrestGlyphs.Length];
                    Color midGlow = (g % 2 == 0) ? primary : secondary;
                    int fs = w <= 1 ? 18 : 15;
                    NAsciiBeastTheatreProps.AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                        this, font, ch, gPos, fwdAngle + gAng * 0.36f, fs,
                        midGlow, midGlow.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.48f),
                        0.92f * bell * wFade, 1.0f, 0.12f, simplifyBloom: false, lowPerf: lowPerf);
                }

                // Layer A (Leading crest): > ) * >
                int leadSlots = lowPerf ? 10 : 15;
                for (int g = 0; g < leadSlots; g++)
                {
                    float frac = g / (float)(leadSlots - 1);
                    float gAng = Godot.Mathf.Lerp(-MathF.PI * 0.52f, MathF.PI * 0.52f, frac);
                    float bell = 0.62f + 0.38f * MathF.Cos(gAng);
                    Vector2 gPos = center + fwd * (MathF.Cos(gAng) * rx + 8f) + perp * (MathF.Sin(gAng) * ry);
                    char ch = LeadCrestGlyphs[(g + w) % LeadCrestGlyphs.Length];
                    int fs = (int)MathF.Round(Godot.Mathf.Lerp(15f, w == 0 ? 22f : 18f, bell));
                    NAsciiBeastTheatreProps.AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                        this, font, ch, gPos, fwdAngle + gAng * 0.42f, fs,
                        primary, coreCol, 0.98f * bell * wFade, 1.0f, 0.15f,
                        simplifyBloom: false, lowPerf: lowPerf);
                }
            }

            if (glowBatch.HasPending)
                glowBatch.Flush(canvasRid, glowTexRid);
            if (glyphBatch.HasPending)
                glyphBatch.Flush(canvasRid, atlasRid);

            // 4. Target Lock-On Bracket Snap (┌ ┐ └ ┘) + Phosphor Shockwave Burst synced right onto wave impact (p = 0.14..1.00)
            if (p >= 0.14f)
            {
                float ip = Godot.Mathf.Clamp((p - 0.14f) / 0.86f, 0f, 1f);
                float iEase = 1.0f - MathF.Pow(1.0f - ip, 2.3f);
                float iFade = Godot.Mathf.SmoothStep(0.0f, 0.09f, ip) * (1.0f - Godot.Mathf.SmoothStep(0.56f, 1.0f, ip));
                if (iFade > 0.008f)
                {
                    float rOuter = Godot.Mathf.Lerp(44f, _beat == 0 ? 158f : 178f, iEase);

                    // Hollow shockwave ring glow (zero opaque fill!)
                    NMaximalistBeastTheatreProps.DrawLuminousArc(
                        this, _to, rOuter * 0.92f, 0f, MathF.Tau, 40,
                        primary, secondary, coreCol, 1.3f * iFade, 0.42f * iFade);

                    // Expanding circular crown of 28 radially rotated glowing characters (@ # % ░ * + = ·)
                    int crownCount = lowPerf ? 18 : 28;
                    for (int i = 0; i < crownCount; i++)
                    {
                        float ang = i * (MathF.Tau / crownCount) + ip * 0.85f;
                        Vector2 cPos = _to + new Vector2(MathF.Cos(ang) * rOuter, MathF.Sin(ang) * rOuter);
                        float tangentRot = ang + MathF.PI * 0.5f;
                        char ch = ImpactCrownGlyphs[i % ImpactCrownGlyphs.Length];
                        Color glowC = (i % 2 == 0) ? primary : secondary;
                        bool heavy = ch is '@' or '#' or '%' or '░' or '*';
                        int fs = heavy ? 19 : 15;
                        NAsciiBeastTheatreProps.AddRotatedGlyph(
                            glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                            this, font, ch, cPos, tangentRot, fs,
                            glowC, heavy ? coreCol : glowC.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.50f),
                            0.94f * iFade, 1.0f, heavy ? 0.14f : 0.08f,
                            simplifyBloom: false, lowPerf: lowPerf);
                    }

                    // Target lock-on bracket snap (┌ ┐ └ ┘) snapping inward cleanly around the target (ZERO HUD box!)
                    float snapEase = 1.0f - MathF.Pow(1.0f - Godot.Mathf.Clamp(ip / 0.24f, 0f, 1f), 2.5f);
                    float snapR = Godot.Mathf.Lerp(170f, 118f, snapEase);
                    float bBlink = ((int)MathF.Floor(ip * 14f) % 2 == 0) ? 1.0f : 0.72f;
                    NAsciiBeastTheatreProps.AddRotatedGlyph(glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font, '┌', _to + new Vector2(-snapR, -snapR * 0.92f), 0f, 24, primary, coreCol, 0.96f * bBlink * iFade, 1.0f, 0.14f, simplifyBloom: false, lowPerf: lowPerf);
                    NAsciiBeastTheatreProps.AddRotatedGlyph(glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font, '┐', _to + new Vector2(snapR, -snapR * 0.92f), 0f, 24, secondary, coreCol, 0.96f * bBlink * iFade, 1.0f, 0.14f, simplifyBloom: false, lowPerf: lowPerf);
                    NAsciiBeastTheatreProps.AddRotatedGlyph(glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font, '└', _to + new Vector2(-snapR, snapR * 0.92f), 0f, 24, secondary, coreCol, 0.96f * bBlink * iFade, 1.0f, 0.14f, simplifyBloom: false, lowPerf: lowPerf);
                    NAsciiBeastTheatreProps.AddRotatedGlyph(glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font, '┘', _to + new Vector2(snapR, snapR * 0.92f), 0f, 24, primary, coreCol, 0.96f * bBlink * iFade, 1.0f, 0.14f, simplifyBloom: false, lowPerf: lowPerf);

                    // 20 phosphor shockwave burst sparks racing outward with brief trail streaks
                    int sparkCount = lowPerf ? 12 : 20;
                    for (int i = 0; i < sparkCount; i++)
                    {
                        float fi = i;
                        float ang = fi * (MathF.Tau / sparkCount) + (_beat == 0 ? 0.16f : -0.22f);
                        Vector2 sDir = new(MathF.Cos(ang), MathF.Sin(ang));
                        float speed = 108f + (i % 3) * 42f;
                        Vector2 fPos = _to + sDir * (34f + speed * iEase) + new Vector2(0f, ip * ip * 24f);
                        Color sc = (i % 2 == 0) ? primary : secondary;
                        triBatch.AddFeatheredSegment(canvasRid, fPos - sDir * (14f * iFade), fPos, 1.8f, NAsciiBeastTheatreProps.WithAlpha(sc, 0.34f * iFade));
                        char ch = ImpactSparkGlyphs[i % ImpactSparkGlyphs.Length];
                        NAsciiBeastTheatreProps.AddRotatedGlyph(
                            glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                            this, font, ch, fPos, ang * 0.25f, 15,
                            sc, coreCol, 0.94f * iFade, 1.0f, 0.12f,
                            simplifyBloom: false, lowPerf: lowPerf);
                    }

                    triBatch.Flush(canvasRid);
                    if (glowBatch.HasPending)
                        glowBatch.Flush(canvasRid, glowTexRid);
                    if (glyphBatch.HasPending)
                        glyphBatch.Flush(canvasRid, atlasRid);
                }
            }
        }
        finally
        {
            triBatch.Clear();
            glowBatch.Clear();
            glyphBatch.Clear();
        }
    }

    private static float ComputeWaveTravel(float t)
    {
        float clamped = Godot.Mathf.Clamp(t, 0f, 1f);
        return 1.0f - MathF.Pow(1.0f - clamped, 1.65f);
    }
}

/// <summary>
/// 2. Dual-depth (<c>ZAsRelative = true, ZIndex = -1</c> behind-body mandala + <c>ZAsRelative = true, ZIndex = 4</c> foreground perimeter &amp;
/// flanking rune pillars, effective <c>-5</c> inside <c>CombatVfxContainer</c>) 3-tier rotating concentric ASCII octagonal compiler mandala:
///   - Outer Ring (<c>r ~ 318px</c>): 40 tangent-rotated emerald-cyan &amp; gold characters + octagonal perimeter
///   - Mid Ring (<c>r ~ 236px</c>, counter-rotating): binary/hex compiler ring <c>" 01 * [COMPILE::OK] * 10 * 0xFF * "</c>
///   - Inner Starburst (<c>r ~ 148px</c>): 8 radial arms painted out of <c>= = + * # @</c> characters
///   - Foreground (<c>ZAsRelative = true, ZIndex = 4</c>, effective <c>-5</c> inside <c>CombatVfxContainer</c>): crisp perimeter compilation lock frame, dynamic progress banner
///     <c>[ COMPILE :: █████░ 100% ] -&gt; [ OK ]</c> advancing over <c>p</c>, and left/right ascending emerald/gold rune pillars!
/// </summary>
public partial class NAsciiSyntaxCompileBloomVfx : Node2D
{
    private const float DurationSec = 0.96f;
    private const string OuterRingCycle = "╬══░▒▓▒░══";
    private const string MidRingText = " 01 ◈ ══ ░▒▓▒░ ══ ◈ 10 ◈ 0xFF ◈ ══ ░▒▓▒░ ══ ◈ 0x7F ◈ ";
    private static readonly char[] StarburstArmGlyphs = ['=', '=', '+', '*', '#', '@'];
    private static readonly string[] RuneFilaments = ["◈", "◎", "▓", "▒", "░", "╬", "01", "AF"];

    private readonly Vector2[] _octPts = new Vector2[9];
    private float _elapsed;
    private float _currentP;
    private int _lastDrawTick = int.MinValue;
    private bool _lastDrawLowPerf;
    private float? _deterministicProgress;
    private Texture2D? _glyphRamp;
    private NAsciiSyntaxCompileForegroundLayer? _fgLayer;

    public NAsciiSyntaxCompileBloomVfx()
    {
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        SetProcess(false);
    }

    public override void _Ready()
    {
        AsciiGlyphAtlas.EnsureBakeStarted(this, NAsciiTheatreStage.GetMonoFont());
        SetProcess(!_deterministicProgress.HasValue);
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Godot.Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        _lastDrawTick = int.MinValue;
        if (_deterministicProgress.HasValue)
        {
            _currentP = _deterministicProgress.Value;
            if (_fgLayer != null && GodotObject.IsInstanceValid(_fgLayer))
            {
                _fgLayer.SyncProgress(_currentP);
            }
            QueueRedraw();
        }
    }

    public static NAsciiSyntaxCompileBloomVfx Create(Vector2 localPos)
    {
        var vfx = new NAsciiSyntaxCompileBloomVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = -1,
            ProcessMode = ProcessModeEnum.Inherit,
        };
        vfx.QueueRedraw();
        return vfx;
    }

    public void MountForegroundLayer(Node container, Vector2 localPos)
    {
        if (!GodotObject.IsInstanceValid(container))
            return;

        if (_fgLayer != null && GodotObject.IsInstanceValid(_fgLayer))
        {
            _fgLayer.QueueFreeSafely();
        }

        var fg = new NAsciiSyntaxCompileForegroundLayer
        {
            Name = "AsciiCompileForeground",
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 4,
            ProcessMode = ProcessModeEnum.Inherit,
        };
        fg.SyncProgress(_currentP);
        container.AddChild(fg);
        _fgLayer = fg;
    }

    public override void _ExitTree()
    {
        if (_fgLayer != null && GodotObject.IsInstanceValid(_fgLayer))
        {
            _fgLayer.QueueFreeSafely();
            _fgLayer = null;
        }
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
        {
            SetProcess(false);
            return;
        }

        _elapsed += (float)delta;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            if (_fgLayer != null && GodotObject.IsInstanceValid(_fgLayer))
            {
                _fgLayer.QueueFreeSafely();
                _fgLayer = null;
            }
            this.QueueFreeSafely();
            return;
        }

        _currentP = Godot.Mathf.Clamp(progress, 0f, 1f);
        if (!IsVisibleInTree())
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float targetFps = lowPerf ? (ThingsPerfProfile.IsMobileHardware() ? 15f : 20f) : 24f;
        int tick = (int)MathF.Floor(_elapsed * targetFps);
        if (tick != _lastDrawTick || lowPerf != _lastDrawLowPerf)
        {
            _lastDrawTick = tick;
            _lastDrawLowPerf = lowPerf;
            if (_fgLayer != null && GodotObject.IsInstanceValid(_fgLayer))
            {
                _fgLayer.SyncProgress(_currentP);
            }
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        float p = _currentP;
        float a = Godot.Mathf.SmoothStep(0.0f, 0.14f, p) * (1.0f - Godot.Mathf.SmoothStep(0.60f, 1.0f, p));
        if (a <= 0.005f)
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        _glyphRamp ??= NAsciiTheatreStage.LoadGlyphRamp();
        Font? font = NAsciiTheatreStage.GetMonoFont();
        if (!AsciiGlyphAtlas.IsReady)
            AsciiGlyphAtlas.EnsureBakeStarted(this, font);

        float ease = 1.0f - MathF.Pow(1.0f - p, 2.3f);
        float scale = Godot.Mathf.Lerp(0.68f, 1.08f, ease);
        float spin = p * 1.12f;

        float outerR = 318f * scale;
        float midR = 236f * scale;
        float innerCoreR = 148f * scale;

        Rid canvasRid = GetCanvasItem();
        Rid atlasRid = AsciiGlyphAtlas.AtlasRid;
        Rid glowTexRid = NAsciiTheatreStage.GetSoftGlowTextureRid();
        GlyphAtlasBatch glyphBatch = NAsciiTheatreStage.SharedGlyphBatch;
        NRealismTheatreStage.PuffQuadBatch glowBatch = NAsciiTheatreStage.SharedGlowBatch;
        glyphBatch.Clear();
        glowBatch.Clear();

        try
        {
            // 0. Smooth translucent cyan-emerald-gold phosphor compiler glow behind the whale
            NAsciiBeastTheatreProps.AddSmoothRadialGlow(
                glowBatch, canvasRid, glowTexRid, Vector2.Zero, outerR * 1.08f,
                NAsciiBeastTheatreProps.AnsiEmerald.Lerp(NAsciiBeastTheatreProps.AnsiCobalt, 0.40f),
                NAsciiBeastTheatreProps.AnsiCyan,
                NAsciiBeastTheatreProps.AnsiWhite,
                0.30f * a);
            if (glowBatch.HasPending)
                glowBatch.Flush(canvasRid, glowTexRid);

            // 0b. Wide octagonal compile frame framing the entire boss silhouette
            NAsciiBeastTheatreProps.DrawConvexOctagonalRing(
                this, Vector2.Zero, outerR * 1.03f, outerR * 0.96f,
                spin * 0.35f, 8, NAsciiBeastTheatreProps.WithAlpha(NAsciiBeastTheatreProps.AnsiEmerald, 0.14f * a));

            for (int s = 0; s <= 8; s++)
            {
                float ang = spin * 0.35f + (s % 8) * (MathF.Tau / 8f);
                _octPts[s] = new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * (outerR * 1.04f);
                if (s < 8)
                {
                    NAsciiBeastTheatreProps.AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                        this, font, '◈', _octPts[s], ang, 18,
                        (s % 2 == 0) ? NAsciiBeastTheatreProps.AnsiGold : NAsciiBeastTheatreProps.AnsiCyan,
                        NAsciiBeastTheatreProps.AnsiWhite, 0.90f * a, 1.0f, 0.14f,
                        simplifyBloom: false, lowPerf: lowPerf);
                }
            }
            NMaximalistBeastTheatreProps.DrawLuminousPolyline(
                this, _octPts,
                NAsciiBeastTheatreProps.AnsiEmerald,
                NAsciiBeastTheatreProps.AnsiCyan,
                NAsciiBeastTheatreProps.AnsiWhite,
                1.4f, 0.56f * a);

            // 1. Inner Starburst (r ~ 148px): 8 radial arms painted out of = = + * # @ characters
            for (int arm = 0; arm < 8; arm++)
            {
                float ang = arm * (MathF.Tau / 8f) + spin * 0.42f;
                Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                Color armGlow = (arm % 2 == 0) ? NAsciiBeastTheatreProps.AnsiEmerald : NAsciiBeastTheatreProps.AnsiGold;

                for (int step = 0; step < StarburstArmGlyphs.Length; step++)
                {
                    float frac = step / (float)(StarburstArmGlyphs.Length - 1);
                    float dist = Godot.Mathf.Lerp(innerCoreR * 0.56f, innerCoreR * 1.38f, frac);
                    Vector2 gPos = dir * dist;
                    char ch = StarburstArmGlyphs[step];
                    Color gGlow = step >= 4 ? NAsciiBeastTheatreProps.AnsiGold : armGlow;
                    Color gCore = gGlow.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.42f + 0.45f * frac);
                    int fs = 14 + step;
                    NAsciiBeastTheatreProps.AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                        this, font, ch, gPos, ang, fs,
                        gGlow, gCore, (0.72f + 0.26f * frac) * a, 1.0f, 0.10f,
                        simplifyBloom: false, lowPerf: lowPerf);
                }
            }

            // 2. Mid Ring (r ~ 236px, counter-rotating): sculpted ANSI shade & hex rune ring
            int midLen = MidRingText.Length;
            for (int i = 0; i < midLen; i++)
            {
                char ch = MidRingText[i];
                if (ch == ' ')
                    continue;

                float ang = -spin * 0.78f + i * (MathF.Tau / midLen);
                Vector2 pos = new(MathF.Cos(ang) * midR, MathF.Sin(ang) * midR);
                float tangentRot = ang + MathF.PI * 0.5f;

                bool isDiamond = ch == '◈';
                bool isShade = ch is '░' or '▒' or '▓' or '═';
                Color glowCol = isDiamond
                    ? NAsciiBeastTheatreProps.AnsiGold
                    : (isShade ? NAsciiBeastTheatreProps.AnsiEmerald : NAsciiBeastTheatreProps.AnsiCyan);
                Color coreCol = isDiamond
                    ? NAsciiBeastTheatreProps.AnsiWhite
                    : glowCol.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.55f);

                NAsciiBeastTheatreProps.AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                    this, font, ch, pos, tangentRot, isDiamond ? 18 : 15,
                    glowCol, coreCol, (isDiamond ? 0.98f : 0.86f) * a, 1.0f, isDiamond ? 0.16f : 0.08f,
                    simplifyBloom: false, lowPerf: lowPerf);
            }

            // 3. Outer Ring (r ~ 318px, clockwise): 40 tangent-rotated emerald-cyan & gold characters (╬ ═ ═ ░ ▒ ▓ ▒ ░ ═ ═)
            int outerSlots = lowPerf ? 24 : 40;
            int cursorSlot = ((int)MathF.Floor(p * 28f)) % outerSlots;
            for (int i = 0; i < outerSlots; i++)
            {
                float ang = spin * 0.56f + i * (MathF.Tau / outerSlots);
                Vector2 pos = new(MathF.Cos(ang) * outerR, MathF.Sin(ang) * outerR);
                float tangentRot = ang + MathF.PI * 0.5f;

                char ch = OuterRingCycle[i % OuterRingCycle.Length];
                bool isCross = ch == '╬';
                bool isHeavyBlock = ch is '▓' or '▒';
                int lag = (cursorSlot - i + outerSlots) % outerSlots;
                float headBoost = lag <= 3 ? (1.0f - lag / 4.0f) : 0.0f;

                Color glowCol = isCross
                    ? NAsciiBeastTheatreProps.AnsiGold
                    : (isHeavyBlock ? NAsciiBeastTheatreProps.AnsiCyan : NAsciiBeastTheatreProps.AnsiEmerald);
                Color coreCol = glowCol.Lerp(NAsciiBeastTheatreProps.AnsiWhite, isCross ? 0.72f : (0.44f + 0.50f * headBoost));
                int fs = isCross ? 24 : (isHeavyBlock ? 20 : 18);

                NAsciiBeastTheatreProps.AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                    this, font, ch, pos, tangentRot, fs,
                    glowCol, coreCol, (0.86f + 0.14f * headBoost) * a,
                    1.0f + 0.14f * headBoost, isCross ? 0.18f : 0.10f,
                    simplifyBloom: false, lowPerf: lowPerf);
            }

            if (glowBatch.HasPending)
                glowBatch.Flush(canvasRid, glowTexRid);
            if (glyphBatch.HasPending)
                glyphBatch.Flush(canvasRid, atlasRid);
        }
        finally
        {
            glowBatch.Clear();
            glyphBatch.Clear();
        }
    }

    private sealed partial class NAsciiSyntaxCompileForegroundLayer : Node2D
    {
        private float _p;

        public NAsciiSyntaxCompileForegroundLayer()
        {
            TextureFilter = TextureFilterEnum.LinearWithMipmaps;
            SetProcess(false);
        }

        public override void _Ready()
        {
            AsciiGlyphAtlas.EnsureBakeStarted(this, NAsciiTheatreStage.GetMonoFont());
        }

        public void SyncProgress(float p)
        {
            _p = Godot.Mathf.Clamp(p, 0f, 1f);
            QueueRedraw();
        }

        public override void _Draw()
        {
            float p = _p;
            float a = Godot.Mathf.SmoothStep(0.0f, 0.14f, p) * (1.0f - Godot.Mathf.SmoothStep(0.60f, 1.0f, p));
            if (a <= 0.005f)
                return;

            bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
            Font? font = NAsciiTheatreStage.GetMonoFont();
            if (!AsciiGlyphAtlas.IsReady)
                AsciiGlyphAtlas.EnsureBakeStarted(this, font);

            float ease = 1.0f - MathF.Pow(1.0f - p, 2.3f);
            float scale = Godot.Mathf.Lerp(0.68f, 1.08f, ease);
            float outerR = 318f * scale;
            float spin = p * 1.12f;

            Rid canvasRid = GetCanvasItem();
            Rid atlasRid = AsciiGlyphAtlas.AtlasRid;
            Rid glowTexRid = NAsciiTheatreStage.GetSoftGlowTextureRid();
            GlyphAtlasBatch glyphBatch = NAsciiTheatreStage.SharedGlyphBatch;
            NRealismTheatreStage.PuffQuadBatch glowBatch = NAsciiTheatreStage.SharedGlowBatch;
            glyphBatch.Clear();
            glowBatch.Clear();

            try
            {
                // 1. Crisp foreground perimeter compilation lock ring (4 cardinal arc brackets + CP437 corner locks)
                //    framing the boss cleanly without obscuring its center!
                float fgRingR = outerR * 1.02f;
                for (int q = 0; q < 4; q++)
                {
                    float arcCenter = spin * 0.40f + q * (MathF.PI * 0.5f);
                    Color arcCol = (q % 2 == 0) ? NAsciiBeastTheatreProps.AnsiEmerald : NAsciiBeastTheatreProps.AnsiGold;
                    NMaximalistBeastTheatreProps.DrawLuminousArc(
                        this, Vector2.Zero, fgRingR, arcCenter - 0.22f, arcCenter + 0.22f, 14,
                        arcCol, NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiWhite,
                        1.55f, 0.64f * a);
                }

                float lockX = 336f * scale;
                float lockY = 232f * scale;
                NAsciiBeastTheatreProps.AddRotatedTextRow(glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font, "╔═", new Vector2(-lockX, -lockY), 0f, 20, 12.2f, NAsciiBeastTheatreProps.AnsiEmerald, NAsciiBeastTheatreProps.AnsiWhite, 0.88f * a, 1.0f, 0.12f, lowPerf);
                NAsciiBeastTheatreProps.AddRotatedTextRow(glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font, "═╗", new Vector2(lockX, -lockY), 0f, 20, 12.2f, NAsciiBeastTheatreProps.AnsiGold, NAsciiBeastTheatreProps.AnsiWhite, 0.88f * a, 1.0f, 0.12f, lowPerf);
                NAsciiBeastTheatreProps.AddRotatedTextRow(glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font, "╚═", new Vector2(-lockX, lockY), 0f, 20, 12.2f, NAsciiBeastTheatreProps.AnsiGold, NAsciiBeastTheatreProps.AnsiWhite, 0.88f * a, 1.0f, 0.12f, lowPerf);
                NAsciiBeastTheatreProps.AddRotatedTextRow(glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font, "═╝", new Vector2(lockX, lockY), 0f, 20, 12.2f, NAsciiBeastTheatreProps.AnsiEmerald, NAsciiBeastTheatreProps.AnsiWhite, 0.88f * a, 1.0f, 0.12f, lowPerf);

                // 2. Sculptural floating ANSI celestial crest above the mandala (ZERO dark HUD rectangle or LED box!)
                Vector2 crestPos = new(0f, -outerR - 24f);
                bool peak = p >= 0.58f;
                Color crestCol = peak ? NAsciiBeastTheatreProps.AnsiGold : NAsciiBeastTheatreProps.AnsiEmerald;
                NAsciiBeastTheatreProps.AddRotatedTextRow(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                    this, font, "╔══ ◈ ◎ ◈ ══╗", crestPos, 0f, 16, 11.0f,
                    crestCol, NAsciiBeastTheatreProps.AnsiWhite, 0.92f * a, peak ? 1.08f : 1.0f, 0.14f, lowPerf);

                // 3. Ascending phosphor emerald/gold rune pillars flanking Left & Right of the boss
                //    (pure sculptural CP437 glyphs — ZERO fake "[+BLK]"/"[+STR]" HUD stickers!)
                for (int side = -1; side <= 1; side += 2)
                {
                    float pillarX = (side < 0 ? -418f : 356f) * scale;
                    Color railCol = side < 0 ? NAsciiBeastTheatreProps.AnsiEmerald : NAsciiBeastTheatreProps.AnsiGold;
                    NMaximalistBeastTheatreProps.DrawLuminousLine(
                        this,
                        new Vector2(pillarX, 170f * scale),
                        new Vector2(pillarX, -185f * scale),
                        railCol, NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiWhite,
                        1.2f, 0.42f * a);

                    int runesPerPillar = lowPerf ? 5 : 8;
                    for (int r = 0; r < runesPerPillar; r++)
                    {
                        float flow = ((r / (float)runesPerPillar) + p * 0.72f) % 1.0f;
                        float y = Godot.Mathf.Lerp(158f * scale, -172f * scale, flow);
                        float env = MathF.Sin(flow * MathF.PI);
                        if (env <= 0.06f)
                            continue;

                        float swayX = MathF.Sin(p * 6.0f + r * 1.4f + side) * 10f;
                        float colOff = (r % 2 == 0 ? 16f : -16f) * side;
                        Vector2 sp = new(pillarX + colOff + swayX, y);
                        string token = RuneFilaments[(r + (side > 0 ? 2 : 0)) % RuneFilaments.Length];
                        Color sc = (r % 3) switch
                        {
                            0 => NAsciiBeastTheatreProps.AnsiEmerald,
                            1 => NAsciiBeastTheatreProps.AnsiGold,
                            _ => NAsciiBeastTheatreProps.AnsiCyan,
                        };
                        NAsciiBeastTheatreProps.AddGlowingGlyph(
                            glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                            this, font, token, sp, token.Length > 1 ? 13 : 16,
                            sc, sc.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.48f), 0.92f * env * a,
                            1.0f, 0.0f, lowPerf);
                    }
                }

                if (glowBatch.HasPending)
                    glowBatch.Flush(canvasRid, glowTexRid);
                if (glyphBatch.HasPending)
                    glyphBatch.Flush(canvasRid, atlasRid);
            }
            finally
            {
                glowBatch.Clear();
                glyphBatch.Clear();
            }
        }
    }
}

/// <summary>
/// 3. 3-Phase Sovereign ANSI BBS Kinetic Typography Overflow Cannon from live
/// <see cref="NStarryBeastVfx.ResolveMouthOriginGlobal"/>:
///   - Phase 1 (<c>0.00..0.34</c>): Collapsing singularity suction vortex — converging CP437 squeeze brackets
///     (<c>»» [ ◎ ] ««</c>), 24 elongated radial suction streams whipping into the throat, collapsing frequency
///     reticle rings, and shaking <c>[ INHALE :: CRIT ]</c> warning lock (ZERO dark disc cutouts!).
///   - Phase 2 (<c>0.34..0.74</c>): Wide multi-layered ANSI Organ Plasma Beam — blinding white-cyan core
///     (<c>█▓▒</c>), counter-oscillating amber-gold &amp; neon-magenta waveform sheath rails, 6 propagating
///     perspective octagon/glyph shock-gates racing mouth -&gt; target, scorched impact starburst + horizontal
///     CRT blast spikes around Ironclad, and stylized chamfered <c>[ OVERFLOW :: 0xFF EXEC ]</c> HUD readout.
///   - Phase 3 (<c>0.74..1.00</c>): Rich post-blast hex matrix waterfall over target + drifting phosphor cinders + cooling echo.
/// </summary>
public partial class NAsciiTerminalOverflowCannonVfx : Node2D
{
    public const float DurationSec = 1.24f;
    // Phase1End = 0.28f (0.347s): launched at 0.42s of starry_deluge -> beam erupts dead-on at 0.77s..0.78s contact!
    public const float Phase1End = 0.28f;
    public const float Phase2End = 0.74f;

    private static readonly char[] InhaleSpiralGlyphs = ['@', '#', '%', '&', '0', '1', 'A', 'F', '░', '▒', '▓', '~', '*', '+'];
    private const string CoreBeamRight = "██▓▓▒▒░░═══════>>>>>>██▓▓▒▒░░═══════>>>>>>";
    private const string CoreBeamLeft = "██▓▓▒▒░░═══════<<<<<<██▓▓▒▒░░═══════<<<<<<";
    private const string UpperHarmonicRight = "~≈═#%01AF*+~≈═#%01AF*+@";
    private const string UpperHarmonicLeft = "@+*FA10%#═≈~@+*FA10%#═≈~";
    private const string LowerHarmonicRight = ">>>═≈░▒▓#%@01>>>═≈░▒▓#%@01";
    private const string LowerHarmonicLeft = "<<<═≈░▒▓#%@01<<<═≈░▒▓#%@01";
    private static readonly char[] EllipseRingGlyphs = ['@', '#', '▓', '%', '*', '+', '=', ':', '·'];
    private static readonly char[] ImpactOrbitGlyphs = ['@', '#', '▓', '▒', '░', '+', '*'];
    private static readonly char[] AfterglowRainGlyphs = ['0', '1', 'A', 'F', '@', '#', '▓', '▒', '░', '*'];

    private readonly Vector2[] _inhaleCurvePts = new Vector2[5];
    private readonly Vector2[] _goldRail = new Vector2[26];
    private readonly Vector2[] _magRail = new Vector2[26];
    private readonly Vector2[] _octGatePts = new Vector2[9];
    private Vector2 _from;
    private Vector2 _to;
    private Vector2 _cachedMouthLocal;
    private float _elapsed;
    private float _currentP;
    private int _lastDrawTick = int.MinValue;
    private int _lastDrawPhase = -1;
    private bool _lastDrawLowPerf;
    private bool _impactShakeFired;
    private float? _deterministicProgress;
    private NCreature? _sourceBoss;
    private Texture2D? _glyphRamp;

    public NAsciiTerminalOverflowCannonVfx()
    {
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        SetProcess(false);
    }

    public void BindSourceBoss(NCreature? bossNode)
    {
        _sourceBoss = bossNode;
        if (IsInsideTree())
            _cachedMouthLocal = NStarryBeastVfx.ResolveLiveMouthLocal(this, _sourceBoss, _from);
    }

    public override void _Ready()
    {
        _cachedMouthLocal = NStarryBeastVfx.ResolveLiveMouthLocal(this, _sourceBoss, _from);
        AsciiGlyphAtlas.EnsureBakeStarted(this, NAsciiTheatreStage.GetMonoFont());
        SetProcess(!_deterministicProgress.HasValue);
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Godot.Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        _lastDrawTick = int.MinValue;
        _lastDrawPhase = -1;
        if (_deterministicProgress.HasValue)
        {
            _currentP = _deterministicProgress.Value;
            if (IsInsideTree())
                _cachedMouthLocal = NStarryBeastVfx.ResolveLiveMouthLocal(this, _sourceBoss, _from);
            QueueRedraw();
        }
    }

    public static NAsciiTerminalOverflowCannonVfx Create(Vector2 fromLocal, Vector2 toLocal)
    {
        Vector2 delta = toLocal - fromLocal;
        if (delta.LengthSquared() < 16f)
        {
            toLocal = fromLocal + new Vector2(-632f, 134f);
        }

        var vfx = new NAsciiTerminalOverflowCannonVfx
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

        _elapsed += (float)delta;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            this.QueueFreeSafely();
            return;
        }

        if (!_impactShakeFired && progress >= Phase1End)
        {
            _impactShakeFired = true;
            NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
            NAsciiCrtScreenOverlay.TriggerActiveDegauss(0.95f);
        }

        _currentP = Godot.Mathf.Clamp(progress, 0f, 1f);
        if (!IsVisibleInTree())
            return;

        int phase = _currentP < Phase1End ? 0 : (_currentP < Phase2End ? 1 : 2);
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float targetFps = lowPerf ? (ThingsPerfProfile.IsMobileHardware() ? 15f : 20f) : (phase == 1 ? 28f : 24f);
        int tick = (int)MathF.Floor(_elapsed * targetFps);
        if (phase != _lastDrawPhase || tick != _lastDrawTick || lowPerf != _lastDrawLowPerf)
        {
            _lastDrawPhase = phase;
            _lastDrawTick = tick;
            _lastDrawLowPerf = lowPerf;
            _cachedMouthLocal = NStarryBeastVfx.ResolveLiveMouthLocal(this, _sourceBoss, _from);
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        float p = _currentP;
        _glyphRamp ??= NAsciiTheatreStage.LoadGlyphRamp();
        Vector2 mouthNow = _cachedMouthLocal;
        Vector2 delta = _to - mouthNow;
        float dist = MathF.Max(delta.Length(), 48f);
        Vector2 fwd = delta / dist;
        Vector2 perp = new(-fwd.Y, fwd.X);

        if (p < Phase1End)
        {
            DrawPhase1VacuumInhale(p / Phase1End, mouthNow, fwd, perp);
        }
        else if (p < Phase2End)
        {
            float bp = Godot.Mathf.Clamp((p - Phase1End) / (Phase2End - Phase1End), 0f, 1f);
            DrawPhase2OverflowBeam(bp, mouthNow, dist, fwd, perp);
        }
        else
        {
            float ap = Godot.Mathf.Clamp((p - Phase2End) / (1.0f - Phase2End), 0f, 1f);
            DrawPhase3PhosphorAfterglow(ap, mouthNow, dist, fwd, perp);
        }
    }

    private void DrawPhase1VacuumInhale(float cp, Vector2 mouthNow, Vector2 fwd, Vector2 perp)
    {
        float fadeIn = Godot.Mathf.SmoothStep(0.0f, 0.14f, cp);
        if (fadeIn <= 0.005f)
            return;

        Font? font = NAsciiTheatreStage.GetMonoFont();
        if (!AsciiGlyphAtlas.IsReady)
            AsciiGlyphAtlas.EnsureBakeStarted(this, font);

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float accel = cp * cp;
        Rid canvasRid = GetCanvasItem();
        Rid atlasRid = AsciiGlyphAtlas.AtlasRid;
        Rid glowTexRid = NAsciiTheatreStage.GetSoftGlowTextureRid();
        NRealismTheatreStage.PuffQuadBatch glowBatch = NAsciiTheatreStage.SharedGlowBatch;
        GlyphAtlasBatch glyphBatch = NAsciiTheatreStage.SharedGlyphBatch;

        glowBatch.Clear();
        glyphBatch.Clear();
        try
        {
            // 0. Pure smooth Gaussian cyan-magenta-white throat singularity glow (ZERO hard dark disc cutouts!)
            NAsciiBeastTheatreProps.AddSmoothRadialGlow(
                glowBatch, canvasRid, glowTexRid, mouthNow, Godot.Mathf.Lerp(74f, 168f, MathF.Pow(cp, 0.85f)),
                NAsciiBeastTheatreProps.AnsiCobalt.Lerp(NAsciiBeastTheatreProps.AnsiMagenta, 0.45f),
                NAsciiBeastTheatreProps.AnsiCyan,
                NAsciiBeastTheatreProps.AnsiWhite,
                (0.42f + 0.42f * cp) * fadeIn);
            if (glowBatch.HasPending)
                glowBatch.Flush(canvasRid, glowTexRid);

            // 1. 24 elongated radial suction streams whipping into the roaring throat along tightening spiral paths!
            int streamCount = lowPerf ? 14 : 24;
            for (int s = 0; s < streamCount; s++)
            {
                Color armTint = (s % 5) switch
                {
                    0 => NAsciiBeastTheatreProps.AnsiCyan,
                    1 => NAsciiBeastTheatreProps.AnsiMagenta,
                    2 => NAsciiBeastTheatreProps.AnsiGold,
                    3 => NAsciiBeastTheatreProps.AnsiEmerald,
                    _ => NAsciiBeastTheatreProps.AnsiViolet,
                };

                float baseAng = s * (MathF.Tau / streamCount);
                float flow = ((s * 0.217f) + cp * 1.48f) % 1.0f;
                float angHead = baseAng + cp * 2.85f + MathF.Pow(flow, 1.15f) * 1.95f;

                float gAlpha = Godot.Mathf.SmoothStep(0.0f, 0.10f, flow) * (1.0f - Godot.Mathf.SmoothStep(0.92f, 1.0f, flow)) * fadeIn;
                if (gAlpha <= 0.015f)
                    continue;

                float hotness = MathF.Pow(flow, 1.35f);
                Color glowCol = armTint.Lerp(NAsciiBeastTheatreProps.AnsiCyan, hotness * 0.40f);
                Color coreCol = armTint.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.35f + 0.65f * hotness);

                // Smooth 5-point curved logarithmic spiral filament whipping into mouthNow (ZERO straight pickup sticks!)
                for (int k = 0; k < 5; k++)
                {
                    float kf = MathF.Max(0f, flow - k * 0.045f);
                    float kPull = kf * kf;
                    float kRad = Godot.Mathf.Lerp(362f, 22f, kPull) * (1.0f - 0.10f * cp);
                    float kAng = baseAng + cp * 2.85f + MathF.Pow(kf, 1.15f) * 1.95f;
                    _inhaleCurvePts[k] = mouthNow
                        + new Vector2(MathF.Cos(kAng) * kRad, MathF.Sin(kAng) * kRad)
                        + fwd * (16f * (1f - kf) * (1f - cp));
                }
                NMaximalistBeastTheatreProps.DrawLuminousPolyline(
                    this, _inhaleCurvePts,
                    glowCol, glowCol.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.35f), coreCol,
                    Godot.Mathf.Lerp(0.95f, 1.80f, hotness), 0.46f * gAlpha);

                char chLead = InhaleSpiralGlyphs[(s * 5 + (int)(cp * 12f)) % InhaleSpiralGlyphs.Length];
                char chTrail = InhaleSpiralGlyphs[(s * 3 + 5) % InhaleSpiralGlyphs.Length];
                float rot = angHead + MathF.PI * 0.75f;
                NAsciiBeastTheatreProps.AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                    chTrail, _inhaleCurvePts[2], rot, 13,
                    glowCol, coreCol, 0.68f * gAlpha, 0.92f, 0.08f, simplifyBloom: false, lowPerf: lowPerf);
                NAsciiBeastTheatreProps.AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                    chLead, _inhaleCurvePts[0], rot, (int)MathF.Round(Godot.Mathf.Lerp(15f, 22f, MathF.Sin(flow * MathF.PI))),
                    glowCol, coreCol, 0.96f * gAlpha, 1.0f, 0.12f, simplifyBloom: false, lowPerf: lowPerf);
            }

            // 2. Collapsing frequency reticle rings (counter-rotating inward '>' chevrons + '◈' reticle ticks)
            float rArrowsInner = Godot.Mathf.Lerp(244f, 54f, MathF.Pow(cp, 1.22f));
            float rArrowsOuter = rArrowsInner * 1.44f;

            NMaximalistBeastTheatreProps.DrawLuminousArc(
                this, mouthNow, rArrowsInner, 0f, MathF.Tau, 36,
                NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiWhite,
                1.15f, 0.36f * fadeIn);
            NMaximalistBeastTheatreProps.DrawLuminousArc(
                this, mouthNow, rArrowsOuter, 0f, MathF.Tau, 40,
                NAsciiBeastTheatreProps.AnsiMagenta, NAsciiBeastTheatreProps.AnsiGold, NAsciiBeastTheatreProps.AnsiWhite,
                0.95f, 0.24f * fadeIn);

            int innerArrowCount = lowPerf ? 12 : 20;
            for (int i = 0; i < innerArrowCount; i++)
            {
                float ang = i * (MathF.Tau / innerArrowCount) + cp * 1.35f;
                Vector2 pos = mouthNow + new Vector2(MathF.Cos(ang) * rArrowsInner, MathF.Sin(ang) * rArrowsInner);
                float inwardRot = ang + MathF.PI;
                Color ac = (i % 5 == 0) ? NAsciiBeastTheatreProps.AnsiGold : NAsciiBeastTheatreProps.AnsiCyan;
                char ch = (i % 5 == 0) ? '◈' : '>';
                NAsciiBeastTheatreProps.AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                    ch, pos, inwardRot, ch == '◈' ? 16 : 18,
                    ac, NAsciiBeastTheatreProps.AnsiWhite, (0.72f + 0.28f * cp) * fadeIn, 1.0f, 0.12f, simplifyBloom: false, lowPerf: lowPerf);
            }

            int outerArrowCount = lowPerf ? 14 : 24;
            for (int i = 0; i < outerArrowCount; i++)
            {
                float ang = i * (MathF.Tau / outerArrowCount) - cp * 0.95f;
                Vector2 pos = mouthNow + new Vector2(MathF.Cos(ang) * rArrowsOuter, MathF.Sin(ang) * rArrowsOuter);
                float inwardRot = ang + MathF.PI;
                Color ac = (i % 2 == 0) ? NAsciiBeastTheatreProps.AnsiMagenta : NAsciiBeastTheatreProps.AnsiCyan;
                char ch = (i % 6 == 0) ? '│' : '>';
                NAsciiBeastTheatreProps.AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                    ch, pos, ch == '│' ? ang + MathF.PI * 0.5f : inwardRot, 14,
                    ac, ac.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.55f), (0.48f + 0.34f * cp) * fadeIn, 1.0f, 0.08f, simplifyBloom: false, lowPerf: lowPerf);
            }

            // 3. Converging CP437 squeeze brackets (»» [ ◎ ] ««) clamping around blazing singularity core!
            float squeezeOff = Godot.Mathf.Lerp(116f, 48f, MathF.Pow(cp, 1.15f));
            float squeezeScale = Godot.Mathf.Lerp(0.95f, 1.24f, accel);
            NAsciiBeastTheatreProps.AddRotatedTextRow(
                glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                "»»", mouthNow + new Vector2(-squeezeOff, 0f), 0f, 22, 14f,
                NAsciiBeastTheatreProps.AnsiGold, NAsciiBeastTheatreProps.AnsiWhite, 0.96f * fadeIn, squeezeScale, 0.12f, lowPerf);
            NAsciiBeastTheatreProps.AddRotatedTextRow(
                glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                "««", mouthNow + new Vector2(squeezeOff, 0f), 0f, 22, 14f,
                NAsciiBeastTheatreProps.AnsiGold, NAsciiBeastTheatreProps.AnsiWhite, 0.96f * fadeIn, squeezeScale, 0.12f, lowPerf);

            int coreFrame = (int)MathF.Floor(cp * 18f);
            string coreToken = (coreFrame % 3) switch
            {
                0 => "[ ◎ ]",
                1 => "[ @ ]",
                _ => "[ █ ]",
            };
            NAsciiBeastTheatreProps.AddGlowingGlyph(
                glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                coreToken, mouthNow, 23,
                NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiWhite,
                0.98f * fadeIn, Godot.Mathf.Lerp(0.95f, 1.34f, accel), 0.14f, lowPerf);

            // Pre-discharge foreshortened character flare ring right before launch (cp >= 0.68)
            if (cp >= 0.68f)
            {
                float flash = (cp - 0.68f) / 0.32f;
                float rx = 18f + 14f * flash;
                float ry = 56f + 36f * flash;
                DrawPerspectiveCharacterRing(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                    font, mouthNow, fwd, perp, rx, ry,
                    cp * 5.0f, NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiWhite,
                    0.92f * flash, drawBackHalf: true, drawFrontHalf: true, lowPerf: lowPerf);
            }

            if (glowBatch.HasPending)
                glowBatch.Flush(canvasRid, glowTexRid);
            if (glyphBatch.HasPending)
                glyphBatch.Flush(canvasRid, atlasRid);
        }
        finally
        {
            glowBatch.Clear();
            glyphBatch.Clear();
        }
    }

    private void DrawPhase2OverflowBeam(float bp, Vector2 mouthNow, float dist, Vector2 fwd, Vector2 perp)
    {
        float beamEnv = Godot.Mathf.SmoothStep(0.0f, 0.06f, bp) * (1.0f - Godot.Mathf.SmoothStep(0.84f, 1.0f, bp) * 0.35f);
        if (beamEnv <= 0.004f)
            return;

        Font? font = NAsciiTheatreStage.GetMonoFont();
        if (!AsciiGlyphAtlas.IsReady)
            AsciiGlyphAtlas.EnsureBakeStarted(this, font);

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        Rid canvasRid = GetCanvasItem();
        Rid atlasRid = AsciiGlyphAtlas.AtlasRid;
        Rid glowTexRid = NAsciiTheatreStage.GetSoftGlowTextureRid();
        NRealismTheatreStage.PuffQuadBatch glowBatch = NAsciiTheatreStage.SharedGlowBatch;
        GlyphAtlasBatch glyphBatch = NAsciiTheatreStage.SharedGlyphBatch;
        NRealismTheatreStage.CanvasTriBatch triBatch = NAsciiTheatreStage.SharedTriBatch;

        float reach = 1.0f - MathF.Pow(1.0f - Godot.Mathf.Clamp(bp / 0.14f, 0f, 1f), 3.0f);
        float solidLen = (dist + 22f) * reach;
        float featherLen = 148f * reach;
        float totalLen = solidLen + featherLen;
        float pulse = 1.0f + 0.075f * MathF.Sin(bp * 44f);
        float beamAngle = MathF.Atan2(fwd.Y, fwd.X);
        bool firingLeft = fwd.X < 0f;
        float uprightAngle = firingLeft ? beamAngle - MathF.PI : beamAngle;

        glowBatch.Clear();
        glyphBatch.Clear();
        triBatch.Clear();
        try
        {
            // 1. High-impact wide multi-layered ANSI Organ Plasma Beam halo & 148px tapered feathered tail
            NMaximalistBeastTheatreProps.DrawTaperedFeatheredBeam(
                this, mouthNow, fwd, perp, solidLen, featherLen,
                52f * beamEnv * pulse, 96f * beamEnv * pulse,
                NAsciiBeastTheatreProps.AnsiMagenta.Lerp(NAsciiBeastTheatreProps.AnsiCobalt, 0.42f),
                0.15f * beamEnv);
            NMaximalistBeastTheatreProps.DrawTaperedFeatheredBeam(
                this, mouthNow + perp * (22f * beamEnv), fwd, perp, solidLen, featherLen * 0.92f,
                18f * beamEnv, 36f * beamEnv,
                NAsciiBeastTheatreProps.AnsiGold, 0.13f * beamEnv);
            NMaximalistBeastTheatreProps.DrawTaperedFeatheredBeam(
                this, mouthNow - perp * (22f * beamEnv), fwd, perp, solidLen, featherLen * 0.92f,
                18f * beamEnv, 36f * beamEnv,
                NAsciiBeastTheatreProps.AnsiMagenta, 0.13f * beamEnv);
            NMaximalistBeastTheatreProps.DrawTaperedFeatheredBeam(
                this, mouthNow, fwd, perp, solidLen, featherLen * 0.94f,
                26f * beamEnv * pulse, 48f * beamEnv * pulse,
                NAsciiBeastTheatreProps.AnsiCyan, 0.28f * beamEnv);
            NMaximalistBeastTheatreProps.DrawTaperedFeatheredBeam(
                this, mouthNow, fwd, perp, solidLen, featherLen * 0.84f,
                11f * beamEnv * pulse, 19f * beamEnv * pulse,
                NAsciiBeastTheatreProps.AnsiWhite, 0.52f * beamEnv);

            // Counter-oscillating amber-gold & neon-magenta waveform sheath rails along beam flanks
            const int railPtsCount = 26;
            if (totalLen > 32f)
            {
                for (int i = 0; i < railPtsCount; i++)
                {
                    float s = i / (float)(railPtsCount - 1);
                    float d = Godot.Mathf.Lerp(24f, solidLen + featherLen * 0.65f, s);
                    float railFade = Godot.Mathf.SmoothStep(24f, 68f, d) * (1.0f - Godot.Mathf.SmoothStep(solidLen, totalLen, d));
                    float amp = Godot.Mathf.Lerp(18f, 38f, s) * beamEnv;
                    float osc = MathF.Sin(s * 3.8f * MathF.Tau - bp * 36f) * 11f * railFade;
                    Vector2 bPt = mouthNow + fwd * d;
                    _goldRail[i] = bPt - perp * (amp + osc);
                    _magRail[i] = bPt + perp * (amp + osc);
                }
                NMaximalistBeastTheatreProps.DrawLuminousPolyline(
                    this, _goldRail, NAsciiBeastTheatreProps.AnsiGold, NAsciiBeastTheatreProps.AnsiGold, NAsciiBeastTheatreProps.AnsiWhite,
                    1.65f, 0.56f * beamEnv);
                NMaximalistBeastTheatreProps.DrawLuminousPolyline(
                    this, _magRail, NAsciiBeastTheatreProps.AnsiMagenta, NAsciiBeastTheatreProps.AnsiMagenta, NAsciiBeastTheatreProps.AnsiWhite,
                    1.65f, 0.56f * beamEnv);
            }

            // 2. Back Half of propagating perspective octagon & glyph shock-gates racing along the beam
            int ringCount = lowPerf ? 4 : 6;
            for (int r = 0; r < ringCount; r++)
            {
                float u = (bp * 1.42f + r * (1.0f / ringCount)) % 1.04f;
                if (u > reach || u < 0.03f)
                    continue;

                float rFade = Godot.Mathf.SmoothStep(0.03f, 0.12f, u) * (1.0f - Godot.Mathf.SmoothStep(0.78f, 1.02f, u)) * beamEnv;
                if (rFade <= 0.008f)
                    continue;

                Vector2 center = mouthNow + fwd * (totalLen * u);
                float ry = Godot.Mathf.Lerp(44f, 134f, u);
                float rx = ry * 0.28f;
                Color ringTint = (r % 3) switch
                {
                    0 => NAsciiBeastTheatreProps.AnsiCyan,
                    1 => NAsciiBeastTheatreProps.AnsiMagenta,
                    _ => NAsciiBeastTheatreProps.AnsiGold,
                };
                float spinPhase = bp * (r % 2 == 0 ? 4.4f : -4.4f) + r * 0.9f;
                AddPerspectiveOctagonGate(triBatch, canvasRid, center, fwd, perp, rx * 1.06f, ry * 1.06f, spinPhase * 0.5f, ringTint, rFade, backHalf: true);
            }
            triBatch.Flush(canvasRid);

            for (int r = 0; r < ringCount; r++)
            {
                float u = (bp * 1.42f + r * (1.0f / ringCount)) % 1.04f;
                if (u > reach || u < 0.03f)
                    continue;

                float rFade = Godot.Mathf.SmoothStep(0.03f, 0.12f, u) * (1.0f - Godot.Mathf.SmoothStep(0.78f, 1.02f, u)) * beamEnv;
                if (rFade <= 0.008f)
                    continue;

                Vector2 center = mouthNow + fwd * (totalLen * u);
                float ry = Godot.Mathf.Lerp(44f, 134f, u);
                float rx = ry * 0.28f;
                Color ringTint = (r % 3) switch
                {
                    0 => NAsciiBeastTheatreProps.AnsiCyan,
                    1 => NAsciiBeastTheatreProps.AnsiMagenta,
                    _ => NAsciiBeastTheatreProps.AnsiGold,
                };
                float spinPhase = bp * (r % 2 == 0 ? 4.4f : -4.4f) + r * 0.9f;
                DrawPerspectiveCharacterRing(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                    font, center, fwd, perp, rx, ry, spinPhase,
                    ringTint, NAsciiBeastTheatreProps.AnsiWhite, rFade,
                    drawBackHalf: true, drawFrontHalf: false, lowPerf: lowPerf);
            }
            if (glowBatch.HasPending)
                glowBatch.Flush(canvasRid, glowTexRid);
            if (glyphBatch.HasPending)
                glyphBatch.Flush(canvasRid, atlasRid);

            // 3. 3 Parallel High-Speed Scrolling Rows of Bold Luminous Monospace Characters shooting mouth -> target
            string coreText = firingLeft ? CoreBeamLeft : CoreBeamRight;
            string upperText = firingLeft ? UpperHarmonicLeft : UpperHarmonicRight;
            string lowerText = firingLeft ? LowerHarmonicLeft : LowerHarmonicRight;

            DrawScrollingBeamTextRow(
                glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                font, upperText, mouthNow, fwd, perp,
                solidLen, featherLen, beamEnv, uprightAngle,
                lateralBase: -28f * beamEnv, waveAmp: 10f, waveCycles: 3.6f, wavePhase: -bp * 36f,
                stepPx: 15.5f, scrollSpeedChars: 42f, bp: bp, fontSize: 15,
                glowA: NAsciiBeastTheatreProps.AnsiGold, glowB: NAsciiBeastTheatreProps.AnsiCyan,
                coreCol: NAsciiBeastTheatreProps.AnsiGold.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.58f),
                alphaScale: 0.94f, haloStrength: 0.10f, lowPerf: lowPerf);

            DrawScrollingBeamTextRow(
                glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                font, lowerText, mouthNow, fwd, perp,
                solidLen, featherLen, beamEnv, uprightAngle,
                lateralBase: 28f * beamEnv, waveAmp: 10f, waveCycles: 4.2f, wavePhase: -bp * 42f + 2.2f,
                stepPx: 15.5f, scrollSpeedChars: 46f, bp: bp, fontSize: 15,
                glowA: NAsciiBeastTheatreProps.AnsiMagenta, glowB: NAsciiBeastTheatreProps.AnsiEmerald,
                coreCol: NAsciiBeastTheatreProps.AnsiMagenta.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.60f),
                alphaScale: 0.94f, haloStrength: 0.10f, lowPerf: lowPerf);

            DrawScrollingBeamTextRow(
                glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                font, coreText, mouthNow, fwd, perp,
                solidLen, featherLen, beamEnv, uprightAngle,
                lateralBase: 0f, waveAmp: 2.2f, waveCycles: 2.0f, wavePhase: -bp * 50f,
                stepPx: 15.0f, scrollSpeedChars: 56f, bp: bp, fontSize: 20,
                glowA: NAsciiBeastTheatreProps.AnsiCyan, glowB: NAsciiBeastTheatreProps.AnsiGold,
                coreCol: NAsciiBeastTheatreProps.AnsiWhite,
                alphaScale: 1.00f, haloStrength: 0.14f, lowPerf: lowPerf);

            if (glowBatch.HasPending)
                glowBatch.Flush(canvasRid, glowTexRid);
            if (glyphBatch.HasPending)
                glyphBatch.Flush(canvasRid, atlasRid);

            // 4. Front Half of 6 propagating perspective octagon & glyph shock-gates sweeping IN FRONT of beam
            for (int r = 0; r < ringCount; r++)
            {
                float u = (bp * 1.42f + r * (1.0f / ringCount)) % 1.04f;
                if (u > reach || u < 0.03f)
                    continue;

                float rFade = Godot.Mathf.SmoothStep(0.03f, 0.12f, u) * (1.0f - Godot.Mathf.SmoothStep(0.78f, 1.02f, u)) * beamEnv;
                if (rFade <= 0.008f)
                    continue;

                Vector2 center = mouthNow + fwd * (totalLen * u);
                float ry = Godot.Mathf.Lerp(44f, 134f, u);
                float rx = ry * 0.28f;
                Color ringTint = (r % 3) switch
                {
                    0 => NAsciiBeastTheatreProps.AnsiCyan,
                    1 => NAsciiBeastTheatreProps.AnsiMagenta,
                    _ => NAsciiBeastTheatreProps.AnsiGold,
                };
                float spinPhase = bp * (r % 2 == 0 ? 4.4f : -4.4f) + r * 0.9f;
                AddPerspectiveOctagonGate(triBatch, canvasRid, center, fwd, perp, rx * 1.06f, ry * 1.06f, spinPhase * 0.5f, ringTint, rFade, backHalf: false);
            }
            triBatch.Flush(canvasRid);

            for (int r = 0; r < ringCount; r++)
            {
                float u = (bp * 1.42f + r * (1.0f / ringCount)) % 1.04f;
                if (u > reach || u < 0.03f)
                    continue;

                float rFade = Godot.Mathf.SmoothStep(0.03f, 0.12f, u) * (1.0f - Godot.Mathf.SmoothStep(0.78f, 1.02f, u)) * beamEnv;
                if (rFade <= 0.008f)
                    continue;

                Vector2 center = mouthNow + fwd * (totalLen * u);
                float ry = Godot.Mathf.Lerp(44f, 134f, u);
                float rx = ry * 0.28f;
                Color ringTint = (r % 3) switch
                {
                    0 => NAsciiBeastTheatreProps.AnsiCyan,
                    1 => NAsciiBeastTheatreProps.AnsiMagenta,
                    _ => NAsciiBeastTheatreProps.AnsiGold,
                };
                float spinPhase = bp * (r % 2 == 0 ? 4.4f : -4.4f) + r * 0.9f;
                DrawPerspectiveCharacterRing(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                    font, center, fwd, perp, rx, ry, spinPhase,
                    ringTint, NAsciiBeastTheatreProps.AnsiWhite, rFade,
                    drawBackHalf: false, drawFrontHalf: true, lowPerf: lowPerf);
            }
            if (glowBatch.HasPending)
                glowBatch.Flush(canvasRid, glowTexRid);
            if (glyphBatch.HasPending)
                glyphBatch.Flush(canvasRid, atlasRid);

            // 5. Blazing throat muzzle recoil character collar at mouthNow
            float collarEase = 1.0f - MathF.Pow(1.0f - Godot.Mathf.Clamp(bp / 0.42f, 0f, 1f), 2.3f);
            float collarFade = 1.0f - Godot.Mathf.SmoothStep(0.42f, 1.0f, bp) * 0.55f;
            NAsciiBeastTheatreProps.AddSmoothRadialGlow(
                glowBatch, canvasRid, glowTexRid, mouthNow, Godot.Mathf.Lerp(60f, 108f, collarEase),
                NAsciiBeastTheatreProps.AnsiMagenta, NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiWhite,
                0.70f * collarFade);
            float cRy = Godot.Mathf.Lerp(48f, 136f, collarEase);
            DrawPerspectiveCharacterRing(
                glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                font, mouthNow, fwd, perp, cRy * 0.28f, cRy, bp * 5.2f,
                NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiWhite, 0.94f * collarFade,
                drawBackHalf: true, drawFrontHalf: true, lowPerf: lowPerf);
            if (glowBatch.HasPending)
                glowBatch.Flush(canvasRid, glowTexRid);
            if (glyphBatch.HasPending)
                glyphBatch.Flush(canvasRid, atlasRid);

            // 6. Scorched impact starburst + horizontal CRT blast spikes + hollow crown around Ironclad (_to)
            if (bp >= 0.08f)
            {
                float ip = Godot.Mathf.Clamp((bp - 0.08f) / 0.92f, 0f, 1f);
                float iEase = 1.0f - MathF.Pow(1.0f - ip, 2.3f);
                float iFade = Godot.Mathf.SmoothStep(0.0f, 0.10f, ip) * (1.0f - Godot.Mathf.SmoothStep(0.76f, 1.0f, ip) * 0.40f);
                float outerR = Godot.Mathf.Lerp(56f, 198f, iEase);

                // 6a. Horizontal CRT blast spikes slicing across the impact plane
                for (int k = -2; k <= 2; k++)
                {
                    float sy = k * 34f * (0.75f + 0.25f * MathF.Sin(bp * 28f + k));
                    float spikeHalf = Godot.Mathf.Lerp(90f, 240f, iEase) * (1.0f - MathF.Abs(k) * 0.18f);
                    Color spikeCol = (k == 0)
                        ? NAsciiBeastTheatreProps.AnsiWhite
                        : ((k & 1) == 0 ? NAsciiBeastTheatreProps.AnsiCyan : NAsciiBeastTheatreProps.AnsiMagenta);
                    NAsciiBeastTheatreProps.AddLuminousLineToTriBatch(
                        triBatch, canvasRid, _to + new Vector2(-spikeHalf, sy), _to + new Vector2(spikeHalf, sy),
                        spikeCol, NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiWhite,
                        k == 0 ? 2.2f : 1.3f, (k == 0 ? 0.56f : 0.36f) * iFade);
                }

                // 6b. 12 hollow scorched impact starburst rays starting outside Ironclad's center silhouette
                const int rayCount = 12;
                for (int r = 0; r < rayCount; r++)
                {
                    float ang = r * (MathF.Tau / rayCount) + ip * 0.55f;
                    Vector2 rDir = new(MathF.Cos(ang), MathF.Sin(ang));
                    Vector2 p0 = _to + rDir * (outerR * 0.62f);
                    Vector2 p1 = _to + rDir * (outerR * (1.10f + (r % 2) * 0.18f));
                    Color rCol = (r % 3) switch
                    {
                        0 => NAsciiBeastTheatreProps.AnsiCyan,
                        1 => NAsciiBeastTheatreProps.AnsiGold,
                        _ => NAsciiBeastTheatreProps.AnsiMagenta,
                    };
                    NAsciiBeastTheatreProps.AddLuminousLineToTriBatch(triBatch, canvasRid, p0, p1, rCol, rCol, NAsciiBeastTheatreProps.AnsiWhite, 1.4f, 0.58f * iFade);
                }
                triBatch.Flush(canvasRid);

                // 6c. 30 orbiting bold glowing @ # ▓ ▒ ░ + * characters spinning around the hollow aperture
                int orbitCount = lowPerf ? 20 : 30;
                for (int i = 0; i < orbitCount; i++)
                {
                    float ang = i * (MathF.Tau / orbitCount) + ip * 1.45f;
                    Vector2 oPos = _to + new Vector2(MathF.Cos(ang) * outerR, MathF.Sin(ang) * outerR);
                    float tangentRot = ang + MathF.PI * 0.5f;
                    char ch = ImpactOrbitGlyphs[i % ImpactOrbitGlyphs.Length];
                    Color glowC = (i % 3) switch
                    {
                        0 => NAsciiBeastTheatreProps.AnsiCyan,
                        1 => NAsciiBeastTheatreProps.AnsiMagenta,
                        _ => NAsciiBeastTheatreProps.AnsiGold,
                    };
                    bool bold = ch is '@' or '#' or '▓';
                    NAsciiBeastTheatreProps.AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                        ch, oPos, tangentRot, bold ? 21 : 18,
                        glowC, bold ? NAsciiBeastTheatreProps.AnsiWhite : glowC.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.52f),
                        0.96f * iFade, 1.0f, bold ? 0.14f : 0.10f, simplifyBloom: !bold, lowPerf: lowPerf);
                }

                // Secondary inner hollow counter-rotating shimmer ring
                float innerR = outerR * 0.80f;
                int innerCount = lowPerf ? 12 : 20;
                for (int i = 0; i < innerCount; i++)
                {
                    float ang = i * (MathF.Tau / innerCount) - ip * 1.95f;
                    Vector2 oPos = _to + new Vector2(MathF.Cos(ang) * innerR, MathF.Sin(ang) * innerR);
                    char ch = EllipseRingGlyphs[i % EllipseRingGlyphs.Length];
                    Color glowC = (i % 2 == 0) ? NAsciiBeastTheatreProps.AnsiGold : NAsciiBeastTheatreProps.AnsiCyan;
                    NAsciiBeastTheatreProps.AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                        ch, oPos, ang + MathF.PI * 0.5f, 14,
                        glowC, glowC.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.45f), 0.74f * iFade, 1.0f, 0.08f, simplifyBloom: true, lowPerf: lowPerf);
                }

                // 6d. Pure floating calligraphic ANSI impact crest above impact crown (ZERO dark HUD rectangle!)
                Vector2 crestPos = _to + new Vector2(0f, -outerR - 22f);
                NAsciiBeastTheatreProps.AddRotatedTextRow(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                    "«« ═══ ◈ ◎ ◈ ═══ »»", crestPos, 0f, 16, 11.2f,
                    NAsciiBeastTheatreProps.AnsiCyan.Lerp(NAsciiBeastTheatreProps.AnsiMagenta, 0.42f),
                    NAsciiBeastTheatreProps.AnsiWhite, 0.92f * iFade, 1.0f, 0.14f, lowPerf);

                // 20 scattering phosphor impact characters bursting cleanly outward
                int burstCount = lowPerf ? 12 : 20;
                for (int i = 0; i < burstCount; i++)
                {
                    float fi = i;
                    float ang = fi * (MathF.Tau / burstCount) + MathF.Sin(fi * 2.1f) * 0.16f;
                    float distOut = (58f + (i % 4) * 44f) * iEase + 28f;
                    Vector2 sPos = _to + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * distOut + fwd * (24f * iEase);
                    Color sc = (i % 3) switch
                    {
                        0 => NAsciiBeastTheatreProps.AnsiCyan,
                        1 => NAsciiBeastTheatreProps.AnsiMagenta,
                        _ => NAsciiBeastTheatreProps.AnsiGold,
                    };
                    NAsciiBeastTheatreProps.AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                        AfterglowRainGlyphs[i % AfterglowRainGlyphs.Length], sPos, ang * 0.25f, 16,
                        sc, sc.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.45f), 0.92f * iFade, 1.0f, 0.12f, simplifyBloom: false, lowPerf: lowPerf);
                }

                if (glowBatch.HasPending)
                    glowBatch.Flush(canvasRid, glowTexRid);
                if (glyphBatch.HasPending)
                    glyphBatch.Flush(canvasRid, atlasRid);
            }
        }
        finally
        {
            triBatch.Clear();
            glowBatch.Clear();
            glyphBatch.Clear();
        }
    }

    private void AddPerspectiveOctagonGate(
        NRealismTheatreStage.CanvasTriBatch triBatch,
        Rid canvasRid,
        Vector2 center,
        Vector2 fwd,
        Vector2 perp,
        float rx,
        float ry,
        float spinPhase,
        Color tint,
        float alpha,
        bool backHalf)
    {
        if (alpha <= 0.008f)
            return;

        const int sides = 8;
        for (int i = 0; i <= sides; i++)
        {
            float phi = spinPhase + (i % sides) * (MathF.Tau / sides);
            _octGatePts[i] = center + fwd * (MathF.Cos(phi) * rx) + perp * (MathF.Sin(phi) * ry);
        }

        for (int i = 0; i < sides; i++)
        {
            float midPhi = spinPhase + (i + 0.5f) * (MathF.Tau / sides);
            bool isFrontSeg = MathF.Cos(midPhi) >= 0f;
            if ((backHalf && isFrontSeg) || (!backHalf && !isFrontSeg))
                continue;

            float segAlpha = isFrontSeg ? alpha * 0.72f : alpha * 0.36f;
            NAsciiBeastTheatreProps.AddLuminousLineToTriBatch(
                triBatch, canvasRid, _octGatePts[i], _octGatePts[i + 1],
                tint, tint.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.32f), NAsciiBeastTheatreProps.AnsiWhite,
                isFrontSeg ? 1.55f : 1.05f, segAlpha);
        }
    }

    private void DrawScrollingBeamTextRow(
        GlyphAtlasBatch glyphBatch,
        NRealismTheatreStage.PuffQuadBatch glowBatch,
        Rid canvasRid,
        Rid atlasRid,
        Rid glowTexRid,
        Font? font,
        string pattern,
        Vector2 mouthNow,
        Vector2 fwd,
        Vector2 perp,
        float solidLen,
        float featherLen,
        float beamEnv,
        float uprightAngle,
        float lateralBase,
        float waveAmp,
        float waveCycles,
        float wavePhase,
        float stepPx,
        float scrollSpeedChars,
        float bp,
        int fontSize,
        Color glowA,
        Color glowB,
        Color coreCol,
        float alphaScale,
        float haloStrength,
        bool lowPerf)
    {
        float totalLen = solidLen + featherLen * 0.90f;
        if (totalLen < 24f || pattern.Length == 0)
            return;

        float effStepPx = lowPerf ? stepPx * 1.45f : stepPx;
        int count = Math.Clamp((int)MathF.Floor((totalLen - 22f) / effStepPx), 1, lowPerf ? 52 : 76);
        int scrollIdx = (int)MathF.Floor(bp * scrollSpeedChars);
        float subShift = (bp * scrollSpeedChars - scrollIdx) * effStepPx;

        for (int i = 0; i < count; i++)
        {
            float d = 22f + i * effStepPx + subShift;
            if (d >= totalLen)
                break;

            float u = d / MathF.Max(totalLen, 1f);
            float startFade = Godot.Mathf.SmoothStep(18f, 52f, d);
            float tailFade = d <= solidLen
                ? 1.0f
                : MathF.Pow(1.0f - Godot.Mathf.Clamp((d - solidLen) / MathF.Max(featherLen * 0.90f, 1f), 0f, 1f), 1.65f);
            float cAlpha = startFade * tailFade * beamEnv * alphaScale;
            if (cAlpha <= 0.02f)
                continue;

            int patIdx = (i - scrollIdx) % pattern.Length;
            if (patIdx < 0)
                patIdx += pattern.Length;
            char ch = pattern[patIdx];
            if (ch == ' ')
                continue;

            float waveOff = MathF.Sin(u * waveCycles * MathF.Tau + wavePhase) * waveAmp * startFade;
            Vector2 pos = mouthNow + fwd * d + perp * (lateralBase + waveOff);
            Color gCol = ((i + scrollIdx) % 4 < 2) ? glowA : glowB;
            // Plasma beam ribbons already paint continuous outer bloom across the full shaft, so skip per-char outer halo!
            NAsciiBeastTheatreProps.AddRotatedGlyph(
                glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                ch, pos, uprightAngle, fontSize,
                gCol, coreCol, cAlpha, 1.0f, haloStrength, simplifyBloom: true, lowPerf: lowPerf);
        }
    }

    private void DrawPerspectiveCharacterRing(
        GlyphAtlasBatch glyphBatch,
        NRealismTheatreStage.PuffQuadBatch glowBatch,
        Rid canvasRid,
        Rid atlasRid,
        Rid glowTexRid,
        Font? font,
        Vector2 center,
        Vector2 fwd,
        Vector2 perp,
        float rx,
        float ry,
        float spinPhase,
        Color ringTint,
        Color highlightCore,
        float alpha,
        bool drawBackHalf,
        bool drawFrontHalf,
        bool lowPerf)
    {
        if (alpha <= 0.008f)
            return;

        int glyphSlots = lowPerf ? 14 : 22;
        for (int i = 0; i < glyphSlots; i++)
        {
            float phi = i * (MathF.Tau / glyphSlots) + spinPhase;
            float cosP = MathF.Cos(phi);
            float sinP = MathF.Sin(phi);
            bool isFront = cosP >= 0f;
            if ((isFront && !drawFrontHalf) || (!isFront && !drawBackHalf))
                continue;

            Vector2 pos = center + fwd * (cosP * rx) + perp * (sinP * ry);
            Vector2 tangent = fwd * (-sinP * rx) + perp * (cosP * ry);
            float rot = tangent.LengthSquared() > 0.01f ? MathF.Atan2(tangent.Y, tangent.X) : 0f;

            float depth01 = (cosP + 1.0f) * 0.5f;
            float depthScale = Godot.Mathf.Lerp(0.74f, 1.24f, depth01);
            float depthAlpha = Godot.Mathf.Lerp(0.46f, 1.00f, depth01) * alpha;
            Color glowCol = isFront
                ? ringTint
                : ringTint.Lerp(NAsciiBeastTheatreProps.AnsiCobalt, 0.42f);
            Color coreCol = isFront
                ? ringTint.Lerp(highlightCore, 0.50f + 0.48f * cosP)
                : ringTint.Lerp(highlightCore, 0.25f);
            char ch = EllipseRingGlyphs[i % EllipseRingGlyphs.Length];
            int fs = isFront ? 17 : 14;

            NAsciiBeastTheatreProps.AddRotatedGlyph(
                glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                ch, pos, rot, fs,
                glowCol, coreCol, depthAlpha, depthScale, isFront ? 0.12f : 0.0f, simplifyBloom: !isFront, lowPerf: lowPerf);
        }
    }

    private void DrawPhase3PhosphorAfterglow(float ap, Vector2 mouthNow, float dist, Vector2 fwd, Vector2 perp)
    {
        float fade = 1.0f - Godot.Mathf.SmoothStep(0.0f, 1.0f, ap);
        if (fade <= 0.005f)
            return;

        Font? font = NAsciiTheatreStage.GetMonoFont();
        if (!AsciiGlyphAtlas.IsReady)
            AsciiGlyphAtlas.EnsureBakeStarted(this, font);

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float solidLen = dist + 18f;
        float featherLen = 142f;
        float totalLen = solidLen + featherLen;
        Rid canvasRid = GetCanvasItem();
        Rid atlasRid = AsciiGlyphAtlas.AtlasRid;
        Rid glowTexRid = NAsciiTheatreStage.GetSoftGlowTextureRid();
        NRealismTheatreStage.PuffQuadBatch glowBatch = NAsciiTheatreStage.SharedGlowBatch;
        GlyphAtlasBatch glyphBatch = NAsciiTheatreStage.SharedGlyphBatch;

        glowBatch.Clear();
        glyphBatch.Clear();
        try
        {
            // 1. Dissolving phosphor afterglow beam ribbon
            NMaximalistBeastTheatreProps.DrawTaperedFeatheredBeam(
                this, mouthNow, fwd, perp, solidLen, featherLen,
                24f * fade, 50f * fade,
                NAsciiBeastTheatreProps.AnsiCyan.Lerp(NAsciiBeastTheatreProps.AnsiMagenta, ap * 0.55f),
                0.14f * fade);
            NMaximalistBeastTheatreProps.DrawTaperedFeatheredBeam(
                this, mouthNow, fwd, perp, solidLen, featherLen * 0.85f,
                7f * fade, 13f * fade,
                NAsciiBeastTheatreProps.AnsiWhite, 0.24f * fade);

            // 2. Cooling ring echo around _to
            float echoR = Godot.Mathf.Lerp(176f, 266f, ap);
            NMaximalistBeastTheatreProps.DrawLuminousArc(
                this, _to, echoR, 0f, MathF.Tau, 36,
                NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiMagenta, NAsciiBeastTheatreProps.AnsiWhite,
                1.15f * fade, 0.34f * fade);

            int echoSlots = lowPerf ? 14 : 24;
            for (int i = 0; i < echoSlots; i++)
            {
                float ang = i * (MathF.Tau / echoSlots) + ap * 0.9f;
                Vector2 pos = _to + new Vector2(MathF.Cos(ang) * echoR, MathF.Sin(ang) * echoR);
                char ch = AfterglowRainGlyphs[(i + 3) % AfterglowRainGlyphs.Length];
                Color ec = (i % 2 == 0) ? NAsciiBeastTheatreProps.AnsiCyan : NAsciiBeastTheatreProps.AnsiMagenta;
                NAsciiBeastTheatreProps.AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                    ch, pos, ang + MathF.PI * 0.5f, 15,
                    ec, ec.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.35f), 0.68f * fade, 1.0f, 0.08f, simplifyBloom: false, lowPerf: lowPerf);
            }

            NAsciiBeastTheatreProps.AddSmoothRadialGlow(
                glowBatch, canvasRid, glowTexRid, mouthNow, 82f * fade,
                NAsciiBeastTheatreProps.AnsiMagenta, NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiWhite,
                0.38f * fade);

            // 3. Rich post-blast hex matrix waterfall over target _to
            int wfCols = lowPerf ? 6 : 10;
            const int wfRows = 5;
            int flickerStep = (int)MathF.Floor(ap * 14f);
            for (int c = 0; c < wfCols; c++)
            {
                float colX = _to.X + (c - (wfCols - 1) * 0.5f) * 28f;
                float colPhase = ((c * 0.29f + ap * 1.15f) % 1.0f);
                for (int r = 0; r < wfRows; r++)
                {
                    float frac = r / (float)(wfRows - 1);
                    float uy = (colPhase - frac * 0.34f + 1.0f) % 1.0f;
                    float env = MathF.Sin(uy * MathF.PI) * (1.0f - frac * 0.65f);
                    if (env <= 0.05f)
                        continue;

                    float y = _to.Y + Godot.Mathf.Lerp(-180f, 110f, uy);
                    char ch = AfterglowRainGlyphs[(c * 3 + r + flickerStep) % AfterglowRainGlyphs.Length];
                    Color wc = r == 0
                        ? NAsciiBeastTheatreProps.AnsiWhite
                        : ((c % 2 == 0) ? NAsciiBeastTheatreProps.AnsiEmerald : NAsciiBeastTheatreProps.AnsiCyan);
                    NAsciiBeastTheatreProps.AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                        ch, new Vector2(colX, y), 0f, r == 0 ? 15 : 13,
                        wc, wc.Lerp(NAsciiBeastTheatreProps.AnsiWhite, r == 0 ? 0.85f : 0.25f),
                        0.82f * env * fade, 1.0f, r == 0 ? 0.12f : 0.05f, simplifyBloom: false, lowPerf: lowPerf);
                }
            }

            // 4. 36 drifting phosphor cinders along the beam wake & impact zone
            int emberCount = lowPerf ? 20 : 36;
            for (int i = 0; i < emberCount; i++)
            {
                float u = (i + 0.5f) / emberCount;
                float spread = MathF.Sin(i * 2.39996f) * (58f + (i % 3) * 26f);
                float fallSpeed = 48f + (i % 5) * 22f;
                float fallY = ap * fallSpeed + ap * ap * (74f + (i % 4) * 18f);
                Vector2 pos = mouthNow + fwd * (totalLen * u) + perp * spread + new Vector2(MathF.Sin(ap * 4.5f + i) * 5f, fallY);
                float blink = ((i + flickerStep) % 5 == 0) ? 0.45f : 1.0f;
                float sAlpha = fade * blink * (1.0f - u * 0.18f);
                Color sc = (i % 4) switch
                {
                    0 => NAsciiBeastTheatreProps.AnsiCyan,
                    1 => NAsciiBeastTheatreProps.AnsiMagenta,
                    2 => NAsciiBeastTheatreProps.AnsiGold,
                    _ => NAsciiBeastTheatreProps.AnsiEmerald,
                };
                char ch = AfterglowRainGlyphs[(i + (flickerStep / 2)) % AfterglowRainGlyphs.Length];
                int fs = 14 + (i % 3) * 2;
                NAsciiBeastTheatreProps.AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                    ch, pos, 0f, fs,
                    sc, sc.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.38f), 0.92f * sAlpha, 1.0f, 0.10f, simplifyBloom: false, lowPerf: lowPerf);
            }

            if (glowBatch.HasPending)
                glowBatch.Flush(canvasRid, glowTexRid);
            if (glyphBatch.HasPending)
                glyphBatch.Flush(canvasRid, atlasRid);
        }
        finally
        {
            glowBatch.Clear();
            glyphBatch.Clear();
        }
    }
}

/// <summary>
/// 4. Crisp 0.44s Ascii Boss hurt reaction (<see cref="NAsciiBeastTheatreProps.PlayHurtGlitchShatterVfx"/>):
///   - Razor-sharp RGB-offset horizontal CRT scanline tear bars flashing across the whale silhouette
///   - Scrambled RGB-split horizontal ASCII error line bursts (<c>SEGFAULT // 0xDEAD</c>, <c>CRC ERR</c>,
///     <c>░▒▓!?!?!▓▒░</c>, <c>&gt;&gt; MEM_FAULT &lt;&lt;</c>)
///   - Expanding RGB-split circular error character ring + 28 spinning/falling kinetic glyph shrapnel!
/// </summary>
public partial class NAsciiHurtGlitchShatterVfx : Node2D
{
    private const float DurationSec = 0.44f;
    private static readonly string[] ErrorTearLines =
    [
        "▓▒░ ╬═?!═╬ ░▒▓",
        "░▒▓ ◈ 0xFF ◈ ▓▒░",
        "▒░ ~≈!@#≈~ ░▒",
        "▓░ ═╬ 0101 ╬═ ░▓",
    ];
    private static readonly char[] GlitchShards = ['@', '#', '%', '▓', '▒', '░', '?', '!', '0', '1', '*'];

    private float _elapsed;
    private float _currentP;
    private int _lastDrawTick = int.MinValue;
    private bool _lastDrawLowPerf;
    private float? _deterministicProgress;
    private Texture2D? _glyphRamp;

    public NAsciiHurtGlitchShatterVfx()
    {
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        SetProcess(false);
    }

    public override void _Ready()
    {
        AsciiGlyphAtlas.EnsureBakeStarted(this, NAsciiTheatreStage.GetMonoFont());
        SetProcess(!_deterministicProgress.HasValue);
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Godot.Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        SetProcess(!_deterministicProgress.HasValue);
        _lastDrawTick = int.MinValue;
        if (_deterministicProgress.HasValue)
        {
            _currentP = _deterministicProgress.Value;
            QueueRedraw();
        }
    }

    public static NAsciiHurtGlitchShatterVfx Create(Vector2 localPos)
    {
        var vfx = new NAsciiHurtGlitchShatterVfx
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

        _elapsed += (float)delta;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            this.QueueFreeSafely();
            return;
        }

        _currentP = Godot.Mathf.Clamp(progress, 0f, 1f);
        if (!IsVisibleInTree())
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float targetFps = lowPerf ? (ThingsPerfProfile.IsMobileHardware() ? 15f : 20f) : 24f;
        int tick = (int)MathF.Floor(_elapsed * targetFps);
        if (tick != _lastDrawTick || lowPerf != _lastDrawLowPerf)
        {
            _lastDrawTick = tick;
            _lastDrawLowPerf = lowPerf;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        float p = _currentP;
        float alpha = 1.0f - Godot.Mathf.SmoothStep(0.36f, 1.0f, p);
        if (alpha <= 0.008f)
            return;

        Font? font = NAsciiTheatreStage.GetMonoFont();
        if (!AsciiGlyphAtlas.IsReady)
            AsciiGlyphAtlas.EnsureBakeStarted(this, font);

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        _glyphRamp ??= NAsciiTheatreStage.LoadGlyphRamp();
        float ease = 1.0f - MathF.Pow(1.0f - p, 2.3f);

        Rid canvasRid = GetCanvasItem();
        Rid atlasRid = AsciiGlyphAtlas.AtlasRid;
        Rid glowTexRid = NAsciiTheatreStage.GetSoftGlowTextureRid();
        NRealismTheatreStage.PuffQuadBatch glowBatch = NAsciiTheatreStage.SharedGlowBatch;
        GlyphAtlasBatch glyphBatch = NAsciiTheatreStage.SharedGlyphBatch;
        NRealismTheatreStage.CanvasTriBatch triBatch = NAsciiTheatreStage.SharedTriBatch;

        glowBatch.Clear();
        glyphBatch.Clear();
        triBatch.Clear();
        try
        {
            // 1. Razor-sharp RGB-offset horizontal CRT scanline tear bars flashing across the whale silhouette
            float tearFade = 1.0f - Godot.Mathf.SmoothStep(0.24f, 0.80f, p);
            if (tearFade > 0.01f)
            {
                float jitterStep = MathF.Floor(p * 20f);
                for (int s = 0; s < 6; s++)
                {
                    float sy = -114f + s * 42f + MathF.Sin(s * 3.7f + jitterStep * 2.5f) * 8f;
                    float sw = 180f + (s % 3) * 78f;
                    float sx = MathF.Sin(s * 5.3f + jitterStep * 3.1f) * 68f;
                    float rgbSplit = 8.0f + 7.0f * (1.0f - p);

                    Color cyanBar = NAsciiBeastTheatreProps.WithAlpha(NAsciiBeastTheatreProps.AnsiCyan, 0.56f * tearFade);
                    Color magBar = NAsciiBeastTheatreProps.WithAlpha(NAsciiBeastTheatreProps.AnsiMagenta, 0.56f * tearFade);
                    Color whtBar = NAsciiBeastTheatreProps.WithAlpha(NAsciiBeastTheatreProps.AnsiWhite, 0.72f * tearFade);

                    float xC = sx - sw * 0.5f - rgbSplit;
                    float yC = sy - 1.5f;
                    triBatch.AddQuad(canvasRid, new(xC, yC), new(xC + sw, yC), new(xC + sw, yC + 2.6f), new(xC, yC + 2.6f), cyanBar);

                    float xM = sx - sw * 0.5f + rgbSplit;
                    float yM = sy + 1.5f;
                    triBatch.AddQuad(canvasRid, new(xM, yM), new(xM + sw, yM), new(xM + sw, yM + 2.6f), new(xM, yM + 2.6f), magBar);

                    float xW = sx - sw * 0.42f;
                    float yW = sy - 0.6f;
                    float wW = sw * 0.84f;
                    triBatch.AddQuad(canvasRid, new(xW, yW), new(xW + wW, yW), new(xW + wW, yW + 1.2f), new(xW, yW + 1.2f), whtBar);
                }
                triBatch.Flush(canvasRid);

                // Scrambled RGB-split error line bursts
                for (int b = 0; b < ErrorTearLines.Length; b++)
                {
                    float y = -88f + b * 54f + MathF.Sin(b * 4.3f + jitterStep * 2.1f) * 9f;
                    float xCenter = ((b % 2 == 0) ? -1f : 1f) * (22f + 24f * p);
                    float rgbSplit = 6.5f + 5.5f * (1.0f - p);
                    string line = ErrorTearLines[b];

                    NAsciiBeastTheatreProps.AddGlowingGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                        line, new Vector2(xCenter - rgbSplit, y), 17,
                        NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiCyan, 0.72f * tearFade, 1.0f, 0.10f, lowPerf);
                    NAsciiBeastTheatreProps.AddGlowingGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                        line, new Vector2(xCenter + rgbSplit, y), 17,
                        NAsciiBeastTheatreProps.AnsiMagenta, NAsciiBeastTheatreProps.AnsiMagenta, 0.72f * tearFade, 1.0f, 0.10f, lowPerf);
                    NAsciiBeastTheatreProps.AddGlowingGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                        line, new Vector2(xCenter, y), 17,
                        NAsciiBeastTheatreProps.AnsiGold, NAsciiBeastTheatreProps.AnsiWhite, 0.98f * tearFade, 1.0f, 0.10f, lowPerf);
                }
            }

            // 2. Expanding RGB-split circular character error ring (18 tangent-rotated error glyphs)
            float rOut = Godot.Mathf.Lerp(34f, 158f, ease);
            Vector2 rgbOff = new(5.4f * (1.0f - p), 0f);
            int ringGlyphs = lowPerf ? 12 : 18;
            for (int i = 0; i < ringGlyphs; i++)
            {
                float ang = i * (MathF.Tau / ringGlyphs) + p * 0.90f;
                Vector2 pt = new(MathF.Cos(ang) * rOut, MathF.Sin(ang) * rOut);
                float rot = ang + MathF.PI * 0.5f;
                char ch = GlitchShards[i % GlitchShards.Length];
                NAsciiBeastTheatreProps.AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                    ch, pt - rgbOff, rot, 16,
                    NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiCyan, 0.56f * alpha, 1.0f, 0.0f, simplifyBloom: true, lowPerf: lowPerf);
                NAsciiBeastTheatreProps.AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                    ch, pt + rgbOff, rot, 16,
                    NAsciiBeastTheatreProps.AnsiMagenta, NAsciiBeastTheatreProps.AnsiWhite, 0.90f * alpha, 1.0f, 0.10f, simplifyBloom: false, lowPerf: lowPerf);
            }

            // 3. 28 spinning/falling kinetic phosphor glyph shrapnel (@ # % ▓ ▒ ░) with chromatic ghost echoes
            int fragCount = lowPerf ? 16 : 28;
            for (int i = 0; i < fragCount; i++)
            {
                float fi = i;
                float ang = fi * (MathF.Tau / fragCount) + MathF.Sin(fi * 2.9f) * 0.22f;
                float speed = 96f + (i % 5) * 40f;
                Vector2 pos = new(
                    MathF.Cos(ang) * speed * ease,
                    MathF.Sin(ang) * speed * ease + p * p * 74f);
                Color fc = (i % 4) switch
                {
                    0 => NAsciiBeastTheatreProps.AnsiCyan,
                    1 => NAsciiBeastTheatreProps.AnsiMagenta,
                    2 => NAsciiBeastTheatreProps.AnsiGold,
                    _ => NAsciiBeastTheatreProps.AnsiEmerald,
                };
                char ch = GlitchShards[i % GlitchShards.Length];
                int fs = 15 + (i % 3) * 2;
                float rot = p * ((i % 2 == 0) ? 4.8f : -4.8f) + fi * 0.7f;
                Vector2 ghostShift = new(4.0f * (1.0f - p * 0.5f), 0f);

                NAsciiBeastTheatreProps.AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                    ch, pos - ghostShift, rot, fs,
                    NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiCyan, 0.44f * alpha, 1.0f, 0.0f, simplifyBloom: true, lowPerf: lowPerf);
                if (!lowPerf)
                {
                    NAsciiBeastTheatreProps.AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                        ch, pos + ghostShift, rot, fs,
                        NAsciiBeastTheatreProps.AnsiMagenta, NAsciiBeastTheatreProps.AnsiMagenta, 0.44f * alpha, 1.0f, 0.0f, simplifyBloom: true, lowPerf: lowPerf);
                }
                NAsciiBeastTheatreProps.AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font,
                    ch, pos, rot, fs,
                    fc, fc.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.45f), 0.96f * alpha, 1.0f, 0.12f, simplifyBloom: false, lowPerf: lowPerf);
            }

            if (glowBatch.HasPending)
                glowBatch.Flush(canvasRid, glowTexRid);
            if (glyphBatch.HasPending)
                glyphBatch.Flush(canvasRid, atlasRid);
        }
        finally
        {
            triBatch.Clear();
            glowBatch.Clear();
            glyphBatch.Clear();
        }
    }
}
