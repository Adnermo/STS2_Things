using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Config;
using STS2_Things.Hooks;

namespace STS2_Things.Visuals;

/// <summary>
/// Viewport-wide retro Trinitron CRT post-processing overlay (gentle barrel curvature + 5-tap phosphor
/// halation bloom + rounded bezel + subtle edge chromatic fringing + transition power-surge &amp; impact
/// degauss pulse) built on Godot's <see cref="BackBufferCopy"/> with <c>TopLevel = true</c>.
///   - In live combat (including room teardown while <c>NGame.Instance</c> is alive, or when mounted under
///     a <c>-10</c>-layered <c>SceneContainer</c> with parent effective <c>ZIndex &lt;= -5</c>), sits at
///     absolute <c>ZIndex = -2</c>, strictly wrapping <c>SceneContainer</c> (<c>-10</c>) and
///     <c>CombatVfxContainer</c> (<c>-9</c>) while staying cleanly BELOW <c>NCombatUi</c> (<c>0</c>) so
///     hand cards, TopBar, End Turn, Pause, and mouse hitboxes are NEVER warped or clipped!
///   - In flat standalone headless <see cref="SubViewport"/> previews (<c>NGame.Instance == null</c>,
///     <c>Ui == null</c>, parent effective <c>ZIndex &gt; -5</c>), sits at <c>ZIndex = 20</c> so the full
///     preview composition renders cleanly through the CRT glass.
/// </summary>
[GlobalClass]
public partial class NAsciiCrtScreenOverlay : BackBufferCopy
{
    public const string NodeName = "AsciiCrtScreenOverlay";
    public const string ShaderPath = "res://shaders/vfx/ascii_crt_screen_postfx.gdshader";

    private static readonly StringName ParamCrtIntensity = "crt_intensity";
    private static readonly StringName ParamTimeSec = "time_sec";
    private static readonly StringName ParamPowerSurge = "power_surge";
    private static readonly StringName ParamDegaussPulse = "degauss_pulse";

    private static Shader? _cachedShader;

    private ColorRect? _rect;
    private ShaderMaterial? _material;
    private Vector2 _lastViewportSize = Vector2.Zero;
    private ulong _lastLayoutSyncFrame = ulong.MaxValue;
    private float _elapsed;
    private float? _deterministicTime;
    private float _degaussPulse;
    private float? _deterministicDegauss;
    private bool _initialized;
    private bool _wasActive;
    private float _lastAppliedIntensity = -1f;
    private float _lastAppliedSurge = -1f;
    private float _lastAppliedDegauss = -1f;
    private float _lastAppliedTime = float.NaN;

    public float CrtIntensity { get; private set; }

    public float PowerSurge { get; private set; }

    public float DegaussPulse => _deterministicDegauss ?? _degaussPulse;

    public NAsciiCrtScreenOverlay()
    {
        Name = NodeName;
        CopyMode = CopyModeEnum.Disabled;
        TopLevel = true;
        ZAsRelative = false;
        ZIndex = -2;
        Visible = false;
        SetProcess(false);
    }

    public static void TriggerActiveDegauss(float strength = 1.0f)
    {
        if (NCombatRoom.Instance?.Background is NJourneyCorridorBackground bg &&
            GodotObject.IsInstanceValid(bg) &&
            bg.AsciiCrtOverlay is { } overlay &&
            GodotObject.IsInstanceValid(overlay) &&
            overlay.CrtIntensity > 0.05f)
        {
            overlay.TriggerDegaussPulse(strength);
        }
        NAsciiCrtLowPerfFrameOverlay.TriggerActiveDegauss(strength);
    }

    public override void _Ready()
    {
        EnsureInitialized();
        if (Visible || _wasActive || CrtIntensity > 0.01f || PowerSurge > 0.01f)
        {
            SyncViewportLayout(force: true);
        }
        ApplyUniforms();
        SyncProcessState();
    }

    public override void _ExitTree()
    {
        CrtIntensity = 0f;
        PowerSurge = 0f;
        _degaussPulse = 0f;
        _deterministicDegauss = null;
        _wasActive = false;
        _lastViewportSize = Vector2.Zero;
        _lastLayoutSyncFrame = ulong.MaxValue;
        _lastAppliedIntensity = -1f;
        _lastAppliedSurge = -1f;
        _lastAppliedDegauss = -1f;
        _lastAppliedTime = float.NaN;
        if (CopyMode != CopyModeEnum.Disabled)
            CopyMode = CopyModeEnum.Disabled;
        if (Visible)
            Visible = false;
        if (_rect != null && GodotObject.IsInstanceValid(_rect) && _rect.Visible)
        {
            _rect.Visible = false;
        }
        if (_material != null && GodotObject.IsInstanceValid(_material))
        {
            _material.SetShaderParameter(ParamCrtIntensity, 0f);
            _material.SetShaderParameter(ParamPowerSurge, 0f);
            _material.SetShaderParameter(ParamDegaussPulse, 0f);
        }
        SetProcess(false);
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        if (!Visible || _deterministicTime.HasValue)
        {
            SyncProcessState();
            return;
        }

        SyncViewportLayout(force: false);

        float dt = (float)delta;
        _elapsed += dt;
        if (_degaussPulse > 0f)
        {
            _degaussPulse = MathF.Max(0f, _degaussPulse - dt * 2.65f);
            if (_degaussPulse <= 0.0001f)
                _degaussPulse = 0f;
        }

        if (_material != null && GodotObject.IsInstanceValid(_material))
        {
            if (float.IsNaN(_lastAppliedTime) || MathF.Abs(_lastAppliedTime - _elapsed) > 1e-4f)
            {
                _lastAppliedTime = _elapsed;
                _material.SetShaderParameter(ParamTimeSec, _lastAppliedTime);
            }

            float degauss = DegaussPulse;
            if (MathF.Abs(_lastAppliedDegauss - degauss) > 1e-4f)
            {
                _lastAppliedDegauss = degauss;
                _material.SetShaderParameter(ParamDegaussPulse, degauss);
            }
        }

        if (CrtIntensity <= 0.001f && PowerSurge <= 0.001f && _degaussPulse <= 0.001f)
        {
            SyncProcessState();
        }
    }

    public void TriggerDegaussPulse(float strength = 1.0f)
    {
        _degaussPulse = MathF.Max(_degaussPulse, Godot.Mathf.Clamp(strength, 0f, 1f));
        if (_material != null && GodotObject.IsInstanceValid(_material))
        {
            float degauss = DegaussPulse;
            if (MathF.Abs(_lastAppliedDegauss - degauss) > 1e-4f)
            {
                _lastAppliedDegauss = degauss;
                _material.SetShaderParameter(ParamDegaussPulse, degauss);
            }
        }
        SyncProcessState();
    }

    public void SetDeterministicDegauss(float? pulse01)
    {
        _deterministicDegauss = pulse01.HasValue ? Godot.Mathf.Clamp(pulse01.Value, 0f, 1f) : null;
        if (_material != null && GodotObject.IsInstanceValid(_material))
        {
            float degauss = DegaussPulse;
            if (MathF.Abs(_lastAppliedDegauss - degauss) > 1e-4f)
            {
                _lastAppliedDegauss = degauss;
                _material.SetShaderParameter(ParamDegaussPulse, degauss);
            }
        }
        SyncProcessState();
    }

    public void SetIntensity(float intensity, float powerSurge = 0f)
    {
        EnsureInitialized();

        float clampedIntensity = Godot.Mathf.Clamp(intensity, 0f, 1f);
        float clampedSurge = Godot.Mathf.Clamp(powerSurge, 0f, 1f);
        CrtIntensity = clampedIntensity;
        PowerSurge = clampedSurge;

        bool hasShader = _cachedShader != null && GodotObject.IsInstanceValid(_cachedShader);
        bool active = hasShader && (clampedIntensity > 0.01f || clampedSurge > 0.01f);
        bool wasActive = _wasActive;
        _wasActive = active;

        CopyModeEnum desiredCopyMode = active ? CopyModeEnum.Viewport : CopyModeEnum.Disabled;
        if (CopyMode != desiredCopyMode)
            CopyMode = desiredCopyMode;

        if (active)
        {
            SyncViewportLayout(force: !wasActive);
        }
        if (Visible != active)
            Visible = active;
        if (_rect != null && GodotObject.IsInstanceValid(_rect) && _rect.Visible != active)
            _rect.Visible = active;

        SyncProcessState();

        if (!active && !wasActive)
            return;

        ApplyUniforms();
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        if (_deterministicTime == timeSeconds)
            return;

        _deterministicTime = timeSeconds;
        SyncProcessState();
        if (!Visible && !_wasActive)
            return;

        float targetTime = _deterministicTime ?? _elapsed;
        if (_material != null && GodotObject.IsInstanceValid(_material) &&
            (float.IsNaN(_lastAppliedTime) || MathF.Abs(_lastAppliedTime - targetTime) > 1e-4f))
        {
            _lastAppliedTime = targetTime;
            _material.SetShaderParameter(ParamTimeSec, targetTime);
        }
    }

    private void SyncProcessState()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        bool shouldProcess = Visible &&
            !_deterministicTime.HasValue &&
            (CrtIntensity > 0.001f || PowerSurge > 0.001f || _degaussPulse > 0.001f);
        if (IsProcessing() != shouldProcess)
            SetProcess(shouldProcess);
    }

    private void SyncViewportLayout(bool force = false)
    {
        if (!IsInsideTree())
            return;

        ulong frame = Engine.GetProcessFrames();
        if (!force && frame == _lastLayoutSyncFrame && _lastViewportSize != Vector2.Zero)
            return;
        _lastLayoutSyncFrame = frame;

        // Live combat mounts NCombatUi at ZIndex = 0 above SceneContainer (-10) and CombatVfxContainer (-9).
        // Keeping NGame.Instance in the check prevents a teardown Z-flip from -2 to +20 after NCombatRoom/Ui
        // is freed, and checking parent effective Z <= -5 honors -10-layered headless death preview probes.
        // Flat standalone headless previews (NGame.Instance == null, Ui == null, parent effective Z > -5 —
        // including Harmony-patched Z = 0 CaveGodProbeRoom captures) render actors/VFX at ZIndex 0..6 and stay at 20.
        NCombatRoom? room = NCombatRoom.Instance;
        bool hasLiveUi = room != null && GodotObject.IsInstanceValid(room) &&
            room.Ui != null && GodotObject.IsInstanceValid(room.Ui);
        bool inLayeredCombat =
            hasLiveUi ||
            (NGame.Instance != null && GodotObject.IsInstanceValid(NGame.Instance)) ||
            (GetParent() is CanvasItem parentCanvas && BossStateDisplayLayerPatch.ComputeEffectiveZIndex(parentCanvas) <= -5);
        int desiredZ = inLayeredCombat ? -2 : 20;
        if (ZIndex != desiredZ)
            ZIndex = desiredZ;

        Vector2 vpSize = GetViewportRect().Size;
        if (vpSize.X < 64f || vpSize.Y < 64f)
            return;

        if (_lastViewportSize != vpSize || force)
        {
            if (Position != Vector2.Zero)
                Position = Vector2.Zero;
            if (Scale != Vector2.One)
                Scale = Vector2.One;
            if (Rotation != 0f)
                Rotation = 0f;

            if (_rect != null && GodotObject.IsInstanceValid(_rect) && _lastViewportSize != vpSize)
            {
                _lastViewportSize = vpSize;
                _rect.Position = Vector2.Zero;
                _rect.Size = vpSize;
            }
        }
    }

    private void EnsureInitialized()
    {
        if (_initialized &&
            _rect != null && GodotObject.IsInstanceValid(_rect) &&
            _material != null && GodotObject.IsInstanceValid(_material))
        {
            return;
        }

        if (_cachedShader == null || !GodotObject.IsInstanceValid(_cachedShader))
        {
            _cachedShader = ResourceLoader.Exists(ShaderPath) ? GD.Load<Shader>(ShaderPath) : null;
        }

        // Guard against null-shader whiteout: never expose an unshaded white ColorRect!
        if (_cachedShader == null || !GodotObject.IsInstanceValid(_cachedShader))
        {
            if (CopyMode != CopyModeEnum.Disabled)
                CopyMode = CopyModeEnum.Disabled;
            if (Visible)
                Visible = false;
            if (_rect != null && GodotObject.IsInstanceValid(_rect) && _rect.Visible)
                _rect.Visible = false;
            SetProcess(false);
            return;
        }

        _material = new ShaderMaterial
        {
            Shader = _cachedShader,
            ResourceLocalToScene = true,
        };

        _rect = GetNodeOrNull<ColorRect>("AsciiCrtScreenRect");
        if (_rect == null || !GodotObject.IsInstanceValid(_rect))
        {
            _rect = new ColorRect
            {
                Name = "AsciiCrtScreenRect",
                Color = Colors.White,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = Vector2.Zero,
                Size = new Vector2(1920f, 1080f),
                Visible = false,
            };
            AddChild(_rect);
        }

        _rect.Material = _material;
        _rect.MouseFilter = Control.MouseFilterEnum.Ignore;
        _lastViewportSize = Vector2.Zero;
        _lastLayoutSyncFrame = ulong.MaxValue;
        _lastAppliedIntensity = -1f;
        _lastAppliedSurge = -1f;
        _lastAppliedDegauss = -1f;
        _lastAppliedTime = float.NaN;
        _initialized = true;
    }

    private void ApplyUniforms()
    {
        if (_material == null || !GodotObject.IsInstanceValid(_material))
            return;

        if (MathF.Abs(_lastAppliedIntensity - CrtIntensity) > 1e-4f)
        {
            _lastAppliedIntensity = CrtIntensity;
            _material.SetShaderParameter(ParamCrtIntensity, CrtIntensity);
        }
        if (MathF.Abs(_lastAppliedSurge - PowerSurge) > 1e-4f)
        {
            _lastAppliedSurge = PowerSurge;
            _material.SetShaderParameter(ParamPowerSurge, PowerSurge);
        }
        float degauss = DegaussPulse;
        if (MathF.Abs(_lastAppliedDegauss - degauss) > 1e-4f)
        {
            _lastAppliedDegauss = degauss;
            _material.SetShaderParameter(ParamDegaussPulse, degauss);
        }
        float timeVal = _deterministicTime ?? _elapsed;
        if (float.IsNaN(_lastAppliedTime) || MathF.Abs(_lastAppliedTime - timeVal) > 1e-4f)
        {
            _lastAppliedTime = timeVal;
            _material.SetShaderParameter(ParamTimeSec, timeVal);
        }
    }
}

/// <summary>
/// Ambient Multi-Color ANSI BBS Retro Terminal cathedral stage mounted inside
/// <see cref="NJourneyCorridorBackground"/> whenever Ascii Form
/// (<see cref="ImaginationCorridorStyleSpec.MotionModeAscii"/>) is active or transitioning:
///   - Behind-window layer (<see cref="NAsciiBehindWindowLayer"/>, strictly behind the 4 Gothic windows):
///       * 32 multi-depth living Matrix / ANSI BBS vertical cascading character streams with blazing 12 FPS
///         ivory-white cycling heads (<c>@ # % &amp; 0 1 A F * +</c>) and smooth 8-glyph trailing tails
///         decaying from emerald/cyan/magenta into deep indigo
///       * Graceful slowly rotating 12-ray typographic Sun-Orb halo centered on Arch #3 (<c>0.625, 0.255</c>)
///         built from crisp monospace characters (<c>* + : · ═ / \</c>)
///   - Front ambient layer (<see cref="NAsciiFrontAmbientLayer"/>, over corridor, strictly below actors):
///       * Flickering 10 FPS typographic candlelight flames (<c>^ * + :</c>) pixel-accurately anchored at the
///         6 wall sconces (<c>x = [0.205, 0.283, 0.464, 0.536, 0.717, 0.796], y = 0.309</c>) and
///         4 hanging lamps (<c>x = [0.114, 0.371, 0.624, 0.881], y = 0.015</c>)
///       * Subtle flat floor perspective ripple pulses (<c>─ ┼ ~</c>) gliding down the hall floor lines
///       * Delicate depth-parallax drifting typographic dust glyphs (<c>· + ~ 0 1 * :</c>)
///   - Pure kinetic-typography wave-front curtain (<see cref="NAsciiWaveFrontLayer"/>):
///       * 72 multi-scale glowing monospace character &amp; terminal token riders
///         (<c>@ # ▓ ▒ ░ ╬ ═ ~ ≈ 0xFF &gt;&gt; [OK] :: SYNTAX TTY</c>) cascading in a 3-band phosphor
///         compilation curtain along the expanding radial wave arc (ZERO flat colored squares!).
/// </summary>
public sealed class NAsciiTheatreStage
{
    public const string SkyHostName = "AsciiSkyTheatreProps";
    public const string WallHostName = "AsciiWallTheatreProps";
    public const string WaveFrontHostName = "AsciiWaveFrontProps";
    public const string GlyphRampTexPath = "res://images/vfx/imagination_beast/ascii/ascii_glyph_ramp.png";
    public const int AsciiRampCols = 10;

    public static readonly string[] AllTheatreAssetPaths =
    [
        GlyphRampTexPath,
    ];

    internal static readonly Color AnsiCyan = new(0.086f, 0.933f, 1.000f, 1.0f);     // #16EEFF
    internal static readonly Color AnsiMagenta = new(1.000f, 0.267f, 0.800f, 1.0f);  // #FF44CC
    internal static readonly Color AnsiGold = new(1.000f, 0.831f, 0.278f, 1.0f);     // #FFD447
    internal static readonly Color AnsiEmerald = new(0.141f, 1.000f, 0.620f, 1.0f);  // #24FF9E
    internal static readonly Color AnsiCobalt = new(0.302f, 0.494f, 1.000f, 1.0f);   // #4D7EFF
    internal static readonly Color AnsiIndigo = new(0.165f, 0.255f, 0.620f, 1.0f);   // #2A419E
    internal static readonly Color AnsiWhite = new(0.949f, 0.996f, 1.000f, 1.0f);    // #F2FEFF

    private const int MaxFontMetricCacheEntries = 4096;

    private static Font? _cachedMonoFont;
    private static ulong _cachedMonoFontKey;
    private static ImageTexture? _softGlowTexture;
    private static readonly Dictionary<(ulong FontRidId, int FontSize, string Text), Vector2> StringSizeCache = new(256);
    private static readonly Dictionary<(ulong FontRidId, int FontSize), float> AscentCache = new(64);
    private static readonly Dictionary<(ulong FontRidId, char Ch), bool> HasCharCache = new(64);

    private Control? _skyHost;
    private Control? _wallHost;
    private Control? _waveFrontHost;
    private NAsciiBehindWindowLayer? _behindWindowLayer;
    private NAsciiFrontAmbientLayer? _frontAmbientLayer;
    private NAsciiWaveFrontLayer? _waveFrontLayer;
    private Control? _boundSegment;
    private TextureRect? _boundInterior;
    private bool _built;

    private float _stageWeight;
    private float _lastTimeSec;
    private float? _deterministicTime;
    private bool _waveActive;
    private bool _waveEntering = true;
    private float _waveProgress;
    private Vector2 _waveOriginUv = new(0.65f, 0.50f);
    private bool _isFullWorld;
    private float _lastDetTime = float.NaN;
    private float _lastDetWeight = -1f;
    private float _lastDetWaveProgress = -1f;
    private bool _lastDetWaveActive;
    private bool _lastDetFullWorld;

    public bool IsMounted =>
        _built &&
        _wallHost != null &&
        GodotObject.IsInstanceValid(_wallHost);

    public bool IsActive => _stageWeight > 0.01f;

    public float AsciiStageWeight => _stageWeight;

    public int ActivePropCount =>
        (_behindWindowLayer != null && GodotObject.IsInstanceValid(_behindWindowLayer) ? _behindWindowLayer.EmitterCount : 0) +
        (_frontAmbientLayer != null && GodotObject.IsInstanceValid(_frontAmbientLayer) ? _frontAmbientLayer.EmitterCount : 0);

    public int WaveRiderCount =>
        _waveFrontLayer != null && GodotObject.IsInstanceValid(_waveFrontLayer) ? _waveFrontLayer.RiderCount : 0;

    public void Reset()
    {
        if (_skyHost != null && GodotObject.IsInstanceValid(_skyHost))
            _skyHost.QueueFree();
        if (_wallHost != null && GodotObject.IsInstanceValid(_wallHost))
            _wallHost.QueueFree();
        if (_waveFrontHost != null && GodotObject.IsInstanceValid(_waveFrontHost))
            _waveFrontHost.QueueFree();

        _skyHost = null;
        _wallHost = null;
        _waveFrontHost = null;
        _behindWindowLayer = null;
        _frontAmbientLayer = null;
        _waveFrontLayer = null;
        _boundSegment = null;
        _boundInterior = null;
        _stageWeight = 0f;
        _waveActive = false;
        _isFullWorld = false;
        _lastDetTime = float.NaN;
        _lastDetWeight = -1f;
        _lastDetWaveProgress = -1f;
        _lastDetWaveActive = false;
        _lastDetFullWorld = false;
        _built = false;
    }

    public void EnsureMounted(Control corridorSegment, TextureRect interiorRect)
    {
        if (!GodotObject.IsInstanceValid(corridorSegment) || !GodotObject.IsInstanceValid(interiorRect))
            return;

        if (_built &&
            ReferenceEquals(_boundSegment, corridorSegment) &&
            ReferenceEquals(_boundInterior, interiorRect) &&
            _wallHost != null &&
            GodotObject.IsInstanceValid(_wallHost))
        {
            return;
        }

        Reset();
        _boundSegment = corridorSegment;
        _boundInterior = interiorRect;

        Vector2 segPos = interiorRect.Position;
        Vector2 segSize = interiorRect.Size.X > 100f && interiorRect.Size.Y > 100f
            ? interiorRect.Size
            : new Vector2(NJourneyCorridorBackground.SegmentNominalWidth, NJourneyCorridorBackground.SegmentNominalHeight);

        int interiorIdx = interiorRect.GetIndex();

        // 1. Behind-window layer: strictly BEHIND CorridorInterior so Matrix glyph streams & Arch #3 ASCII Sun halo
        //    appear cleanly framed through the 4 Gothic arched windows!
        _skyHost = new Control
        {
            Name = SkyHostName,
            Position = segPos,
            Size = segSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
            ClipContents = true,
        };
        corridorSegment.AddChild(_skyHost);
        corridorSegment.MoveChild(_skyHost, Math.Max(0, interiorIdx));

        _behindWindowLayer = new NAsciiBehindWindowLayer
        {
            Name = "AsciiBehindWindowLayer",
            Position = Vector2.Zero,
            Size = segSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _skyHost.AddChild(_behindWindowLayer);

        // 2. Front ambient layer: cleanly ABOVE CorridorInterior, strictly BELOW combat actors!
        _wallHost = new Control
        {
            Name = WallHostName,
            Position = segPos,
            Size = segSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
            ClipContents = true,
        };
        corridorSegment.AddChild(_wallHost);
        corridorSegment.MoveChild(_wallHost, Math.Min(corridorSegment.GetChildCount() - 1, interiorRect.GetIndex() + 1));

        _frontAmbientLayer = new NAsciiFrontAmbientLayer
        {
            Name = "AsciiFrontAmbientLayer",
            Position = Vector2.Zero,
            Size = segSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _wallHost.AddChild(_frontAmbientLayer);

        // 3. Kinetic-typography wave-front riders host
        _waveFrontHost = new Control
        {
            Name = WaveFrontHostName,
            Position = segPos,
            Size = segSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
            ClipContents = true,
        };
        corridorSegment.AddChild(_waveFrontHost);
        corridorSegment.MoveChild(_waveFrontHost, Math.Min(corridorSegment.GetChildCount() - 1, _wallHost.GetIndex() + 1));

        _waveFrontLayer = new NAsciiWaveFrontLayer
        {
            Name = "AsciiWaveFrontLayer",
            Position = Vector2.Zero,
            Size = segSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _waveFrontHost.AddChild(_waveFrontLayer);

        _built = true;
        PushCurrentState();
    }

    public void SetAsciiStageWeight(float weight)
    {
        _stageWeight = Godot.Mathf.Clamp(weight, 0f, 1f);
        PushCurrentState(forceRedraw: _deterministicTime.HasValue);
    }

    public void SetMorphWave(float progress, Vector2 originUv, bool active, bool entering)
    {
        _waveProgress = Godot.Mathf.Clamp(progress, 0f, 1f);
        _waveOriginUv = originUv;
        _waveActive = active;
        _waveEntering = entering;
        PushCurrentState(forceRedraw: true);
    }

    public void SetDeterministicTime(float? timeSeconds, bool push = true)
    {
        if (_deterministicTime == timeSeconds)
            return;

        _deterministicTime = timeSeconds;
        if (timeSeconds.HasValue)
        {
            _lastTimeSec = timeSeconds.Value;
        }
        else
        {
            _lastDetTime = float.NaN;
            _lastDetWeight = -1f;
            _lastDetWaveProgress = -1f;
        }
        if (push)
        {
            PushCurrentState(forceRedraw: timeSeconds.HasValue);
        }
    }

    public void Sync(
        float timeSeconds,
        float targetMotionMode,
        float prevMotionMode,
        float paintProgress,
        bool waveActive,
        float waveProgress,
        Vector2 waveOriginUv,
        bool isFullWorld = false,
        int waveSdfMode = 0)
    {
        _lastTimeSec = _deterministicTime ?? timeSeconds;
        _isFullWorld = isFullWorld;

        bool targetIsAscii = ImaginationCorridorStyleSpec.IsAsciiMotionMode(targetMotionMode);
        bool prevIsAscii = ImaginationCorridorStyleSpec.IsAsciiMotionMode(prevMotionMode);
        bool anyVisible = paintProgress > 0.05f && (targetIsAscii || (waveActive && prevIsAscii));

        float targetW = targetIsAscii ? 1.0f : 0.0f;
        float prevW = prevIsAscii ? 1.0f : 0.0f;
        _stageWeight = anyVisible
            ? (waveActive
                ? Godot.Mathf.Lerp(prevW, targetW, Godot.Mathf.SmoothStep(0.08f, 0.86f, waveProgress))
                : targetW * (isFullWorld
                    ? Godot.Mathf.SmoothStep(0.25f, 0.90f, paintProgress)
                    : Godot.Mathf.Clamp((paintProgress - 0.08f) / 0.28f, 0f, 1f)))
            : 0f;

        bool asciiWaveRunning = waveActive && (waveSdfMode switch
        {
            1 => prevIsAscii,
            >= 2 => false,
            _ => targetIsAscii || (targetMotionMode < 0.5f && prevIsAscii),
        });
        _waveActive = asciiWaveRunning;
        _waveEntering = targetIsAscii;
        _waveProgress = Godot.Mathf.Clamp(waveProgress, 0f, 1f);
        _waveOriginUv = waveOriginUv;

        PushCurrentState();
    }

    private void PushCurrentState(bool forceRedraw = false)
    {
        if (!IsMounted)
            return;

        bool showStage = _stageWeight > 0.01f;
        bool showSky = showStage && !_isFullWorld;
        if (_skyHost != null && GodotObject.IsInstanceValid(_skyHost) && _skyHost.Visible != showSky)
            _skyHost.Visible = showSky;
        if (_wallHost != null && GodotObject.IsInstanceValid(_wallHost) && _wallHost.Visible != showStage)
            _wallHost.Visible = showStage;
        if (_waveFrontHost != null && GodotObject.IsInstanceValid(_waveFrontHost) && _waveFrontHost.Visible != _waveActive)
            _waveFrontHost.Visible = _waveActive;

        float t = _deterministicTime ?? _lastTimeSec;
        if (_deterministicTime.HasValue)
        {
            bool detChanged =
                float.IsNaN(_lastDetTime) ||
                MathF.Abs(_lastDetTime - t) > 1e-5f ||
                MathF.Abs(_lastDetWeight - _stageWeight) > 1e-4f ||
                MathF.Abs(_lastDetWaveProgress - _waveProgress) > 1e-4f ||
                _lastDetWaveActive != _waveActive ||
                _lastDetFullWorld != _isFullWorld;
            if (detChanged)
            {
                _lastDetTime = t;
                _lastDetWeight = _stageWeight;
                _lastDetWaveProgress = _waveProgress;
                _lastDetWaveActive = _waveActive;
                _lastDetFullWorld = _isFullWorld;
                forceRedraw = true;
            }
        }

        Vector2 hostSize = _wallHost!.Size;

        if (showSky && _behindWindowLayer != null && GodotObject.IsInstanceValid(_behindWindowLayer))
        {
            _behindWindowLayer.SyncState(t, _stageWeight, hostSize, forceRedraw);
        }
        else if (_behindWindowLayer != null && GodotObject.IsInstanceValid(_behindWindowLayer))
        {
            _behindWindowLayer.Deactivate();
        }

        if (showStage && _frontAmbientLayer != null && GodotObject.IsInstanceValid(_frontAmbientLayer))
        {
            _frontAmbientLayer.SyncState(t, _stageWeight, hostSize, _isFullWorld, forceRedraw);
        }
        else if (_frontAmbientLayer != null && GodotObject.IsInstanceValid(_frontAmbientLayer))
        {
            _frontAmbientLayer.Deactivate();
        }

        if (_waveActive && _waveFrontLayer != null && GodotObject.IsInstanceValid(_waveFrontLayer))
        {
            _waveFrontLayer.SyncState(t, _waveProgress, _waveOriginUv, _waveEntering, hostSize, forceRedraw);
        }
        else if (_waveFrontLayer != null && GodotObject.IsInstanceValid(_waveFrontLayer))
        {
            _waveFrontLayer.Deactivate();
        }
    }

    internal static Texture2D? LoadGlyphRamp() =>
        ResourceLoader.Exists(GlyphRampTexPath) ? GD.Load<Texture2D>(GlyphRampTexPath) : null;

    internal static Font? GetMonoFont()
    {
        if (_cachedMonoFont != null && GodotObject.IsInstanceValid(_cachedMonoFont))
            return _cachedMonoFont;

        _cachedMonoFontKey = 0;
        var sysFont = new SystemFont
        {
            FontNames =
            [
                "Consolas",
                "Cascadia Mono",
                "DejaVu Sans Mono",
                "Liberation Mono",
                "Lucida Console",
                "Courier New",
                "monospace",
                "Microsoft YaHei UI",
                "Microsoft YaHei",
                "SimHei",
                "PingFang SC",
                "Noto Sans CJK SC",
            ],
            FontWeight = 700,
        };
        if (sysFont.HasChar('A') && sysFont.HasChar('@'))
        {
            _cachedMonoFont = sysFont;
            Rid rid = sysFont.GetRid();
            _cachedMonoFontKey = rid.IsValid ? rid.Id : sysFont.GetInstanceId();
            return _cachedMonoFont;
        }

        return ThemeDB.FallbackFont;
    }

    private static ulong ResolveFontCacheKey(Font font)
    {
        if (ReferenceEquals(font, _cachedMonoFont) && _cachedMonoFontKey != 0)
            return _cachedMonoFontKey;

        Rid rid = font.GetRid();
        ulong key = rid.IsValid ? rid.Id : font.GetInstanceId();
        if (ReferenceEquals(font, _cachedMonoFont))
            _cachedMonoFontKey = key;
        return key;
    }

    internal static Vector2 GetCachedStringSize(Font font, string text, int fontSize)
    {
        ulong fontKey = ResolveFontCacheKey(font);
        var key = (fontKey, fontSize, text);
        if (StringSizeCache.TryGetValue(key, out Vector2 cached))
            return cached;

        if (StringSizeCache.Count >= MaxFontMetricCacheEntries)
            StringSizeCache.Clear();

        Vector2 sz = font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize);
        StringSizeCache[key] = sz;
        return sz;
    }

    internal static float GetCachedAscent(Font font, int fontSize)
    {
        ulong fontKey = ResolveFontCacheKey(font);
        var key = (fontKey, fontSize);
        if (AscentCache.TryGetValue(key, out float cached))
            return cached;

        if (AscentCache.Count >= MaxFontMetricCacheEntries)
            AscentCache.Clear();

        float ascent = font.GetAscent(fontSize);
        AscentCache[key] = ascent;
        return ascent;
    }

    internal static bool GetCachedHasChar(Font font, char ch)
    {
        ulong fontKey = ResolveFontCacheKey(font);
        var key = (fontKey, ch);
        if (HasCharCache.TryGetValue(key, out bool cached))
            return cached;

        if (HasCharCache.Count >= MaxFontMetricCacheEntries)
            HasCharCache.Clear();

        bool has = font.HasChar(ch);
        HasCharCache[key] = has;
        return has;
    }

    internal static ImageTexture GetSoftGlowTexture()
    {
        if (_softGlowTexture != null && GodotObject.IsInstanceValid(_softGlowTexture))
            return _softGlowTexture;

        const int sz = 128;
        byte[] bytes = new byte[sz * sz * 4];
        int p = 0;
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            float dy = (y - half) / half;
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half;
                float r2 = dx * dx + dy * dy;
                float a = 0f;
                if (r2 < 1f)
                {
                    float r = MathF.Sqrt(r2);
                    float edge = 1f - r;
                    a = edge * edge * (0.42f + 0.58f * edge) * MathF.Exp(-r2 * 2.4f);
                }
                bytes[p++] = 255;
                bytes[p++] = 255;
                bytes[p++] = 255;
                bytes[p++] = (byte)Math.Clamp((int)MathF.Round(Godot.Mathf.Clamp(a, 0f, 1f) * 255f), 0, 255);
            }
        }

        using Image img = Image.CreateFromData(sz, sz, false, Image.Format.Rgba8, bytes);
        _softGlowTexture = ImageTexture.CreateFromImage(img);
        return _softGlowTexture;
    }

    internal static void DrawSmoothGlow(CanvasItem item, Vector2 center, float radius, Color color, float alpha)
    {
        if (alpha <= 0.004f || radius < 2f)
            return;

        ImageTexture tex = GetSoftGlowTexture();
        var rect = new Rect2(center.X - radius, center.Y - radius, radius * 2f, radius * 2f);
        item.DrawTextureRect(tex, rect, false, WithAlpha(color, alpha));
    }

    internal static string[] ResolveSafeGlyphTable(Font? font, (string Preferred, string Fallback)[] pairs)
    {
        var resolved = new string[pairs.Length];
        for (int i = 0; i < pairs.Length; i++)
        {
            string preferred = pairs[i].Preferred;
            bool allSupported = font != null;
            if (font != null)
            {
                for (int c = 0; c < preferred.Length; c++)
                {
                    if (!GetCachedHasChar(font, preferred[c]))
                    {
                        allSupported = false;
                        break;
                    }
                }
            }
            resolved[i] = allSupported ? preferred : pairs[i].Fallback;
        }
        return resolved;
    }

    internal static void DrawPhosphorString(
        CanvasItem item,
        Font? font,
        Texture2D? rampTex,
        string text,
        Vector2 center,
        int fontSize,
        Color coreColor,
        Color bloomColor,
        float bloomStrength = 0.34f,
        int fallbackRampIdx = 6)
    {
        if (coreColor.A <= 0.004f || fontSize < 6 || string.IsNullOrEmpty(text))
            return;

        if (text.Length == 1 && NAsciiBeastTheatreProps.IsProceduralCp437(text[0]))
        {
            NAsciiBeastTheatreProps.DrawRotatedGlyph(
                item, font, text[0], center, 0f, fontSize,
                bloomColor, coreColor, coreColor.A, 1.0f, bloomStrength * 0.28f);
            return;
        }

        // If a multi-character string contains any procedural CP437 box/shade/astrolabe glyphs,
        // render cell-by-cell so CP437 glyphs never fall back to missing-font tofu!
        if (text.Length > 1)
        {
            bool hasCp437 = false;
            for (int i = 0; i < text.Length; i++)
            {
                if (NAsciiBeastTheatreProps.IsProceduralCp437(text[i]))
                {
                    hasCp437 = true;
                    break;
                }
            }
            if (hasCp437)
            {
                float step = fontSize * 0.62f;
                float startX = center.X - (text.Length - 1) * step * 0.5f;
                for (int i = 0; i < text.Length; i++)
                {
                    char ch = text[i];
                    if (ch == ' ')
                        continue;
                    NAsciiBeastTheatreProps.DrawRotatedGlyph(
                        item, font, ch, new Vector2(startX + i * step, center.Y), 0f, fontSize,
                        bloomColor, coreColor, coreColor.A, 1.0f, bloomStrength * 0.24f);
                }
                return;
            }
        }

        if (font != null)
        {
            Vector2 sz = GetCachedStringSize(font, text, fontSize);
            float ascent = GetCachedAscent(font, fontSize);
            float ox = sz.X > 1f ? -sz.X * 0.5f : -text.Length * fontSize * 0.305f;
            float oy = ascent > 1f ? ascent * 0.35f : fontSize * 0.35f;
            Vector2 basePos = new(center.X + ox, center.Y + oy);

            // Pass 1: Single soft CRT phosphor outline halo (replaces 4 offset DrawString calls; ZERO blocky boxes!)
            if (bloomStrength > 0.01f)
            {
                bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
                bool emitOutline = lowPerf
                    ? (bloomStrength >= 0.26f && coreColor.A >= 0.26f)
                    : (coreColor.A >= 0.14f);
                if (emitOutline)
                {
                    bool strong = bloomStrength >= 0.24f;
                    float boost = strong ? 1.15f : 1.05f;
                    float maxA = strong ? 0.72f : 0.58f;
                    float bAlpha = Godot.Mathf.Clamp(coreColor.A * bloomStrength * boost, 0f, maxA);
                    int outlineSize = strong
                        ? Math.Clamp((int)MathF.Round(fontSize * 0.22f), 2, 6)
                        : Math.Clamp((int)MathF.Round(fontSize * 0.14f), 1, 4);
                    item.DrawStringOutline(font, basePos, text, HorizontalAlignment.Left, -1f, fontSize, outlineSize, WithAlpha(bloomColor, bAlpha));
                }
            }

            // Pass 2: Razor-sharp luminous monospace character core
            item.DrawString(font, basePos, text, HorizontalAlignment.Left, -1f, fontSize, coreColor);
            return;
        }

        DrawRampGlyph(item, rampTex, fallbackRampIdx, center, fontSize, coreColor);
    }

    internal static void DrawRampGlyph(CanvasItem item, Texture2D? rampTex, int glyphIdx, Vector2 center, float sizePx, Color color)
    {
        if (color.A <= 0.004f || sizePx < 2f)
            return;

        int clamped = Math.Clamp(glyphIdx, 1, 9);
        if (rampTex != null && GodotObject.IsInstanceValid(rampTex))
        {
            var src = new Rect2(clamped * 32f, 0f, 32f, 32f);
            var dst = new Rect2(center.X - sizePx * 0.5f, center.Y - sizePx * 0.5f, sizePx, sizePx);
            item.DrawTextureRectRegion(rampTex, dst, src, color);
            return;
        }

        Font? font = GetMonoFont();
        if (font != null)
        {
            string ch = clamped switch
            {
                1 => ".",
                2 => ":",
                3 => "-",
                4 => "=",
                5 => "+",
                6 => "*",
                7 => "#",
                8 => "%",
                _ => "@",
            };
            int fontSize = Math.Max(8, (int)MathF.Round(sizePx));
            item.DrawString(font, center + new Vector2(-sizePx * 0.35f, sizePx * 0.35f), ch, HorizontalAlignment.Left, -1f, fontSize, color);
        }
    }

    internal static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Godot.Mathf.Clamp(a, 0f, 1f));
}

/// <summary>
/// Behind-window ANSI BBS cathedral backdrop layer mounted strictly behind <c>CorridorInterior</c>:
///   - 32 multi-depth living Matrix / ANSI BBS vertical cascading character streams through the 4 Gothic windows:
///     blazing 12 FPS ivory-white cycling head glyphs (<c>@ # % &amp; 0 1 A F * +</c>) + smooth 8-glyph trailing
///     tails decaying from phosphor emerald / electric cyan / vivid magenta into deep indigo
///   - Graceful slowly rotating 12-ray typographic Sun-Orb halo centered on Arch #3 (<c>0.625, 0.255</c>)
///     drawn from real crisp monospace characters (<c>* + : · ═ / \</c>).
/// </summary>
public partial class NAsciiBehindWindowLayer : Control
{
    private static readonly float[] WindowCenterXs = [0.114f, 0.371f, 0.625f, 0.881f];
    private static readonly string[] HeadGlyphs = ["@", "#", "%", "&", "0", "1", "A", "F", "*", "+"];
    private static readonly string[] TailGlyphs = ["0", "1", "A", "F", ":", "+", "~", "*", "#", "%", "=", "-"];

    private static readonly (string Preferred, string Fallback)[] SunHaloPairs =
    [
        ("*", "*"),
        ("+", "+"),
        (":", ":"),
        ("·", "."),
        ("═", "="),
        ("/", "/"),
        ("\\", "\\"),
        ("◎", "O"),
        ("◈", "*"),
    ];

    private Texture2D? _glyphRamp;
    private Font? _resolvedFont;
    private string[]? _sunHaloGlyphs;
    private float _t;
    private float _presence;
    private int _lastDrawTick = int.MinValue;
    private float _lastDrawPresence = -1f;
    private bool _lastDrawLowPerf;

    public NAsciiBehindWindowLayer()
    {
        SetProcess(false);
    }

    public int EmitterCount => WindowCenterXs.Length * 10 + 16;

    internal void Deactivate()
    {
        _lastDrawTick = int.MinValue;
        _lastDrawPresence = -1f;
        if (Visible)
            Visible = false;
    }

    public void SyncState(float timeSeconds, float presence, Vector2 hostSize, bool forceRedraw = false)
    {
        _t = timeSeconds;
        _presence = Godot.Mathf.Clamp(presence, 0f, 1f);
        bool sizeChanged = Size != hostSize;
        if (sizeChanged)
            Size = hostSize;
        bool wantVisible = _presence > 0.01f;
        bool becameVisible = wantVisible && !Visible;
        if (Visible != wantVisible)
            Visible = wantVisible;
        if (!wantVisible)
        {
            _lastDrawTick = int.MinValue;
            _lastDrawPresence = -1f;
            return;
        }
        if (!forceRedraw && !IsVisibleInTree())
            return;

        _glyphRamp ??= NAsciiTheatreStage.LoadGlyphRamp();
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float tickFps = lowPerf ? (ThingsPerfProfile.IsMobileHardware() ? 12f : 16f) : 24f;
        int tick = (int)MathF.Floor(_t * tickFps);
        if (forceRedraw || becameVisible || sizeChanged || lowPerf != _lastDrawLowPerf || tick != _lastDrawTick || MathF.Abs(_presence - _lastDrawPresence) > 0.005f)
        {
            _lastDrawTick = tick;
            _lastDrawPresence = _presence;
            _lastDrawLowPerf = lowPerf;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        float a = _presence;
        if (a <= 0.01f || Size.X < 100f || Size.Y < 100f)
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float w = Size.X;
        float h = Size.Y;
        float rainFps = lowPerf ? (ThingsPerfProfile.IsMobileHardware() ? 12f : 16f) : 24f;
        float qt24 = MathF.Floor(_t * rainFps) / rainFps;
        float qt12 = MathF.Floor(_t * 12f) / 12f;
        int tick12 = (int)MathF.Floor(_t * 12f);

        Font? font = NAsciiTheatreStage.GetMonoFont();
        if (!ReferenceEquals(_resolvedFont, font) || _sunHaloGlyphs == null)
        {
            _resolvedFont = font;
            _sunHaloGlyphs = NAsciiTheatreStage.ResolveSafeGlyphTable(font, SunHaloPairs);
        }

        // Exact Arch #3 stained-glass rose-astrolabe center matching build_ascii_assets.py & sky shader
        Vector2 sunPos = new(w * 0.6253f, h * 0.2267f);

        // 1. Multi-layer emerald/cyan phosphor matrix waterfalls with trailing gradient tails across the 4 Gothic windows
        int colsPerWin = lowPerf ? 7 : 10;
        int streamLen = lowPerf ? 10 : 12; // 1 blazing ivory head + smoothly decaying trailing tail glyphs (~58% density in LowPerf)
        for (int win = 0; win < WindowCenterXs.Length; win++)
        {
            float winCx = WindowCenterXs[win] * w;
            float spanW = w * 0.108f;

            for (int c = 0; c < colsPerWin; c++)
            {
                int colKey = win * 23 + c * 11 + 5;
                int depthTier = (win + c) % 3; // 0 = near bold, 1 = mid, 2 = far parallax
                float uCol = (c + 0.5f) / colsPerWin - 0.5f;
                float x = winCx + uCol * spanW;

                float speed = depthTier switch
                {
                    0 => 0.086f + (colKey % 3) * 0.013f,
                    1 => 0.060f + (colKey % 4) * 0.010f,
                    _ => 0.040f + (colKey % 3) * 0.008f,
                };
                int fontSize = depthTier switch
                {
                    0 => 15,
                    1 => 13,
                    _ => 10,
                };
                float depthAlpha = depthTier switch
                {
                    0 => 0.96f,
                    1 => 0.70f,
                    _ => 0.44f,
                };
                float rowSpacing = depthTier switch
                {
                    0 => 0.030f,
                    1 => 0.026f,
                    _ => 0.021f,
                };

                float phase = ((colKey * 0.371f) % 1.0f);
                float headNorm = (qt24 * speed + phase) % 1.0f;

                Color streamTint = ((win * 3 + c) % 4) switch
                {
                    0 or 1 => NAsciiTheatreStage.AnsiEmerald,
                    2 => NAsciiTheatreStage.AnsiCyan,
                    _ => NAsciiTheatreStage.AnsiEmerald.Lerp(NAsciiTheatreStage.AnsiCyan, 0.52f),
                };

                for (int r = 0; r < streamLen; r++)
                {
                    float trailNorm = headNorm - r * rowSpacing;
                    if (trailNorm < 0f)
                        trailNorm += 1.0f;

                    float yNorm = 0.040f + trailNorm * 0.375f;
                    float edgeFade = Godot.Mathf.SmoothStep(0.040f, 0.095f, yNorm)
                                   * (1.0f - Godot.Mathf.SmoothStep(0.355f, 0.415f, yNorm));
                    if (edgeFade <= 0.01f)
                        continue;

                    Vector2 pos = new(x, yNorm * h);

                    // Keep Arch #3's celestial astrolabe ring clean & unobstructed behind stained glass
                    float sunClear = 1.0f;
                    if (win == 2)
                    {
                        float dSunSq = pos.DistanceSquaredTo(sunPos);
                        if (dSunSq < 114f * 114f)
                        {
                            if (dSunSq <= 56f * 56f)
                                continue;
                            sunClear = Godot.Mathf.SmoothStep(56f, 114f, MathF.Sqrt(dSunSq));
                            if (sunClear <= 0.02f)
                                continue;
                        }
                    }

                    if (r == 0)
                    {
                        float alpha = 0.84f * depthAlpha * edgeFade * sunClear * a;
                        if (alpha <= 0.015f)
                            continue;

                        int hIdx = Math.Abs(colKey * 7 + tick12 + (win * 3)) % HeadGlyphs.Length;
                        Color headCore = NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiWhite, alpha);
                        NAsciiTheatreStage.DrawPhosphorString(
                            this, font, _glyphRamp, HeadGlyphs[hIdx], pos, fontSize,
                            headCore, streamTint, depthTier == 0 ? 0.40f : 0.26f, 9);
                    }
                    else
                    {
                        float frac = r / (float)(streamLen - 1);
                        float inv = 1.0f - frac;
                        float decay = inv * inv * 0.72f + inv * 0.28f;
                        float alpha = 0.54f * decay * depthAlpha * edgeFade * sunClear * a;
                        if (alpha <= 0.015f)
                            continue;

                        Color tailHue = frac < 0.45f
                            ? streamTint.Lerp(NAsciiTheatreStage.AnsiCyan, frac * 1.1f)
                            : NAsciiTheatreStage.AnsiCyan.Lerp(NAsciiTheatreStage.AnsiIndigo, Godot.Mathf.Clamp((frac - 0.45f) * 1.65f, 0f, 0.94f));
                        int tTick = tick12 / 3 + (r % 2 == 0 ? 0 : 1);
                        int tIdx = Math.Abs(colKey * 5 + r * 7 + tTick) % TailGlyphs.Length;
                        float bloom = r <= 3 ? 0.24f : 0.0f;
                        NAsciiTheatreStage.DrawPhosphorString(
                            this, font, _glyphRamp, TailGlyphs[tIdx], pos, fontSize,
                            NAsciiTheatreStage.WithAlpha(tailHue, alpha), streamTint, bloom, Math.Max(1, 8 - r));
                    }
                }
            }
        }

        // 2. Subtle Arch #3 counter-rotating celestial astrolabe ring halos (◎, ◈, ·) calibrated gently
        //    to sit cleanly behind stained glass without competing with the foreground whale!
        float breath = 0.96f + 0.04f * MathF.Sin(_t * 1.35f);
        NAsciiTheatreStage.DrawSmoothGlow(this, sunPos, 114f * breath, NAsciiTheatreStage.AnsiGold, 0.052f * a);
        NAsciiTheatreStage.DrawSmoothGlow(this, sunPos, 74f * breath, NAsciiTheatreStage.AnsiWhite, 0.044f * a);

        string gStar = _sunHaloGlyphs[0];
        string gPlus = _sunHaloGlyphs[1];
        string gColon = _sunHaloGlyphs[2];
        string gDot = _sunHaloGlyphs[3];
        string gEq = _sunHaloGlyphs[4];
        string gSlash = _sunHaloGlyphs[5];
        string gBack = _sunHaloGlyphs[6];

        float rotOuter = _t * 0.11f;
        float rotInner = -_t * 0.16f;

        // 8 subtle radial astrolabe spokes confined cleanly within the Arch #3 glass pane
        const int rayCount = 8;
        for (int k = 0; k < rayCount; k++)
        {
            float ang = rotOuter + k * (MathF.Tau / rayCount);
            float cosA = MathF.Cos(ang);
            float sinA = MathF.Sin(ang);
            Vector2 dir = new(cosA, sinA);

            float rayPulse = 0.78f + 0.22f * MathF.Sin(qt12 * 2.4f - k * 0.75f);
            float absCos = MathF.Abs(cosA);
            float absSin = MathF.Abs(sinA);
            string rayGlyph = absCos > 0.82f
                ? gEq
                : (absSin > 0.82f ? gPlus : (cosA * sinA < 0f ? gSlash : gBack));

            Color cRay = NAsciiTheatreStage.AnsiGold.Lerp(NAsciiTheatreStage.AnsiWhite, 0.28f * rayPulse);
            NAsciiTheatreStage.DrawPhosphorString(
                this, font, _glyphRamp, rayGlyph, sunPos + dir * (56f * breath), 13,
                NAsciiTheatreStage.WithAlpha(cRay, 0.36f * rayPulse * a),
                NAsciiTheatreStage.AnsiGold, 0.22f, 4);

            NAsciiTheatreStage.DrawPhosphorString(
                this, font, _glyphRamp, (k % 2 == 0) ? gColon : gDot, sunPos + dir * (88f * breath), 12,
                NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiCyan, 0.28f * rayPulse * a),
                NAsciiTheatreStage.AnsiCyan, 0.16f, 2);
        }

        // Outer counter-clockwise astrolabe ring (◎, ◈, ·)
        int outerAstrolabeCount = lowPerf ? 12 : 16;
        float rAstroOuter = 102f * breath;
        for (int m = 0; m < outerAstrolabeCount; m++)
        {
            float ang = rotInner + m * (MathF.Tau / outerAstrolabeCount);
            Vector2 gp = sunPos + new Vector2(MathF.Cos(ang) * rAstroOuter, MathF.Sin(ang) * rAstroOuter);
            float twinkle = 0.76f + 0.24f * MathF.Sin(qt12 * 3.2f + m * 0.95f);

            char sym = (m % 4) switch
            {
                0 => '◎',
                2 => '◈',
                _ => '·',
            };
            Color col = (m % 4 == 0)
                ? NAsciiTheatreStage.AnsiGold
                : (m % 2 == 0 ? NAsciiTheatreStage.AnsiCyan : NAsciiTheatreStage.AnsiCobalt);
            int fs = sym == '·' ? 12 : 14;
            NAsciiBeastTheatreProps.DrawRotatedGlyph(
                this, font, sym, gp, ang + MathF.PI * 0.5f, fs,
                col, col.Lerp(NAsciiTheatreStage.AnsiWhite, 0.36f),
                0.34f * twinkle * a, 1.0f, 0.08f);
        }

        // Inner clockwise astrolabe ring (◈, *, ·)
        int innerAstrolabeCount = lowPerf ? 8 : 12;
        float rAstroInner = 70f * breath;
        for (int m = 0; m < innerAstrolabeCount; m++)
        {
            float ang = rotOuter * 1.4f + m * (MathF.Tau / innerAstrolabeCount);
            Vector2 gp = sunPos + new Vector2(MathF.Cos(ang) * rAstroInner, MathF.Sin(ang) * rAstroInner);
            float twinkle = 0.76f + 0.24f * MathF.Sin(qt12 * 3.8f - m * 1.15f);

            if (m % 3 == 0)
            {
                NAsciiBeastTheatreProps.DrawRotatedGlyph(
                    this, font, '◈', gp, ang + MathF.PI * 0.5f, 13,
                    NAsciiTheatreStage.AnsiGold, NAsciiTheatreStage.AnsiWhite,
                    0.42f * twinkle * a, 1.0f, 0.10f);
            }
            else
            {
                string g = (m % 2 == 0) ? gStar : gDot;
                Color col = (m % 2 == 0) ? NAsciiTheatreStage.AnsiGold : NAsciiTheatreStage.AnsiCyan;
                NAsciiTheatreStage.DrawPhosphorString(
                    this, font, _glyphRamp, g, gp, 11,
                    NAsciiTheatreStage.WithAlpha(col, 0.34f * twinkle * a),
                    col, 0.16f, 5);
            }
        }
    }
}

/// <summary>
/// Front ambient ANSI BBS cathedral layer mounted over <c>CorridorInterior</c> and strictly below actors:
///   - Flickering 10 FPS typographic candlelight flames (<c>^ * + :</c>) pixel-accurately anchored at
///     6 wall sconces &amp; 4 hanging arch lamps
///   - Subtle flat floor perspective ripple pulses (<c>─ ┼ ~</c>) gliding down the hall floor lines
///   - Delicate drifting typographic dust glyphs (<c>· + ~ 0 1 * :</c>) floating lazily in slow depth-parallax currents.
/// </summary>
public partial class NAsciiFrontAmbientLayer : Control
{
    private static readonly float[] HangingLampXs = [0.114f, 0.371f, 0.624f, 0.881f];
    private const float HangingLampY = 0.015f;

    private static readonly float[] WallSconceXs = [0.205f, 0.283f, 0.464f, 0.536f, 0.717f, 0.796f];
    private const float WallSconceY = 0.309f;

    private static readonly float[] FullWorldFloorLaneRelXs = [-0.36f, -0.12f, 0.12f, 0.36f];
    private static readonly string[] CosmosRainHeadGlyphs = ["@", "#", "%", "0", "1", "A", "F", "*", "+"];
    private static readonly string[] CosmosRainTailGlyphs = ["0", "1", "A", "F", ":", "+", "~", "*", "=", "-"];

    // Monolith-weighted 32:15 UV rain columns: crisp dense skyline cascades over the left (0.085..0.375)
    // and far-right (0.875..0.935) server monoliths, with light ambient mid-sky columns cut out around Boss/Dyson.
    private static readonly float[] FullWorldRainColXs =
    [
        0.074f, 0.094f, 0.116f, 0.142f, 0.168f, 0.196f, 0.224f, 0.252f, 0.280f, 0.308f, 0.336f, 0.364f,
        0.412f, 0.468f, 0.548f, 0.642f, 0.742f, 0.822f,
        0.876f, 0.888f, 0.900f, 0.912f, 0.924f, 0.935f,
    ];

    private static readonly Vector2 FullWorldDysonCoreUv = new(0.637f, 0.259f);

    private static readonly (string Preferred, string Fallback)[] DysonTelemetryPairs =
    [
        ("*", "*"),
        ("+", "+"),
        (":", ":"),
        ("·", "."),
        ("o", "o"),
    ];

    // 5 measured server-monolith rooftop antenna peaks (strictly inside centered 16:9 safe band & clear of Boss)
    private static readonly Vector2[] FullWorldBeaconUvs =
    [
        new(0.095f, 0.185f),
        new(0.200f, 0.110f),
        new(0.310f, 0.143f),
        new(0.381f, 0.166f),
        new(0.912f, 0.105f),
    ];

    private static readonly string[] FlameTips = ["^", "*", "+", ":"];
    private static readonly string[] FlameCores = ["*", "+", "^", "*"];
    private static readonly string[] CoronaGlyphs = ["*", "+", "·", "░"];

    private static readonly (string Preferred, string Fallback)[] FloorRipplePairs =
    [
        ("─", "-"),
        ("┼", "+"),
        ("═", "="),
        ("~", "~"),
        ("·", "."),
    ];

    private static readonly (string Preferred, string Fallback)[] DustPairs =
    [
        ("·", "."),
        ("+", "+"),
        ("~", "~"),
        ("0", "0"),
        ("1", "1"),
        ("*", "*"),
        (":", ":"),
    ];

    private Texture2D? _glyphRamp;
    private Font? _resolvedFont;
    private string[]? _floorGlyphs;
    private string[]? _dustGlyphs;
    private string[]? _dysonGlyphs;
    private float _t;
    private float _presence;
    private bool _isFullWorld;
    private int _lastDrawTick = int.MinValue;
    private float _lastDrawPresence = -1f;
    private bool _lastDrawFullWorld;
    private bool _lastDrawLowPerf;

    public NAsciiFrontAmbientLayer()
    {
        SetProcess(false);
    }

    public int EmitterCount => HangingLampXs.Length * 2 + WallSconceXs.Length * 2 + 28;

    internal void Deactivate()
    {
        _lastDrawTick = int.MinValue;
        _lastDrawPresence = -1f;
        if (Visible)
            Visible = false;
    }

    public void SyncState(float timeSeconds, float presence, Vector2 hostSize, bool isFullWorld = false, bool forceRedraw = false)
    {
        _t = timeSeconds;
        _presence = Godot.Mathf.Clamp(presence, 0f, 1f);
        bool fullWorldChanged = _isFullWorld != isFullWorld || _lastDrawFullWorld != isFullWorld;
        _isFullWorld = isFullWorld;
        bool sizeChanged = Size != hostSize;
        if (sizeChanged)
            Size = hostSize;
        bool wantVisible = _presence > 0.01f;
        bool becameVisible = wantVisible && !Visible;
        if (Visible != wantVisible)
            Visible = wantVisible;
        if (!wantVisible)
        {
            _lastDrawTick = int.MinValue;
            _lastDrawPresence = -1f;
            return;
        }
        if (!forceRedraw && !IsVisibleInTree())
            return;

        _glyphRamp ??= NAsciiTheatreStage.LoadGlyphRamp();
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float tickFps = lowPerf ? (ThingsPerfProfile.IsMobileHardware() ? 12f : 16f) : 24f;
        int tick = (int)MathF.Floor(_t * tickFps);
        if (forceRedraw || becameVisible || sizeChanged || fullWorldChanged || lowPerf != _lastDrawLowPerf || tick != _lastDrawTick || MathF.Abs(_presence - _lastDrawPresence) > 0.005f)
        {
            _lastDrawTick = tick;
            _lastDrawPresence = _presence;
            _lastDrawFullWorld = _isFullWorld;
            _lastDrawLowPerf = lowPerf;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        float a = _presence;
        if (a <= 0.01f || Size.X < 100f || Size.Y < 100f)
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        bool isMobile = lowPerf && ThingsPerfProfile.IsMobileHardware();
        float w = Size.X;
        float h = Size.Y;
        float qt10 = MathF.Floor(_t * 10f) / 10f;
        int step10 = (int)MathF.Floor(_t * 10f);
        float qt12 = MathF.Floor(_t * 12f) / 12f;
        int tick12 = (int)MathF.Floor(_t * 12f);
        float rainFps = lowPerf ? (isMobile ? 12f : 16f) : 24f;
        float qt24 = isMobile ? qt12 : (MathF.Floor(_t * rainFps) / rainFps);

        Font? font = NAsciiTheatreStage.GetMonoFont();
        if (!ReferenceEquals(_resolvedFont, font) || _floorGlyphs == null || _dustGlyphs == null || _dysonGlyphs == null)
        {
            _resolvedFont = font;
            _floorGlyphs = NAsciiTheatreStage.ResolveSafeGlyphTable(font, FloorRipplePairs);
            _dustGlyphs = NAsciiTheatreStage.ResolveSafeGlyphTable(font, DustPairs);
            _dysonGlyphs = NAsciiTheatreStage.ResolveSafeGlyphTable(font, DysonTelemetryPairs);
        }

        if (_isFullWorld)
        {
            // Full-bleed orbital mainframe abyss: hide ALL HangingLampXs & WallSconceXs corridor fixtures;
            // render monolith-weighted code rain with Boss/Dyson cutout, counter-rotating Dyson telemetry nodes,
            // and 12 FPS asynchronous server-monolith rooftop beacon ticks (100% zero-alloc!).
            DrawFullWorldCosmosCodeRain(font, w, h, a, qt24, tick12, lowPerf);
            DrawFullWorldDysonTelemetryNodes(font, w, h, a, qt12, tick12, lowPerf);
            DrawFullWorldServerBeacons(font, w, h, a, qt12);
        }
        else
        {
            // 1. Hanging chandelier lamps (y = 0.015) with breathing ASCII corona flares (* + · ░) & swaying micro-sparks
            for (int i = 0; i < HangingLampXs.Length; i++)
            {
                Vector2 pos = new(HangingLampXs[i] * w, HangingLampY * h + 16f);
                float pulse = 0.85f + 0.15f * MathF.Sin(qt10 * 3.8f + i * 1.65f);
                float sway = MathF.Sin(qt10 * 5.2f + i * 2.1f) * 2.2f;

                NAsciiTheatreStage.DrawSmoothGlow(this, pos + new Vector2(0f, 10f), 54f * pulse, NAsciiTheatreStage.AnsiGold, 0.095f * a);
                NAsciiTheatreStage.DrawSmoothGlow(this, pos + new Vector2(0f, 6f), 24f * pulse, NAsciiTheatreStage.AnsiWhite, 0.090f * a);

                int coreIdx = Math.Abs(step10 + i * 3) % FlameCores.Length;
                int tipIdx = Math.Abs(step10 + i * 5 + 1) % FlameTips.Length;
                Color warmCore = NAsciiTheatreStage.AnsiGold.Lerp(NAsciiTheatreStage.AnsiWhite, 0.45f * pulse);
                NAsciiTheatreStage.DrawPhosphorString(
                    this, font, _glyphRamp, FlameCores[coreIdx], pos + new Vector2(sway * 0.4f, 4f), 15,
                    NAsciiTheatreStage.WithAlpha(warmCore, 0.82f * pulse * a),
                    NAsciiTheatreStage.AnsiGold, 0.36f, 6);
                NAsciiTheatreStage.DrawPhosphorString(
                    this, font, _glyphRamp, FlameTips[tipIdx], pos + new Vector2(-sway, 16f), 13,
                    NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiGold, 0.56f * pulse * a),
                    NAsciiTheatreStage.AnsiGold, 0.24f, 5);

                // Breathing ASCII corona flare wings (* + · ░) & swaying micro-spark
                if (!isMobile)
                {
                    float wingDist = 14f + 4f * pulse;
                    float wingBloom = lowPerf ? 0.12f : 0.18f;
                    string wingGlyph = CoronaGlyphs[(step10 / 2 + i) % CoronaGlyphs.Length];
                    NAsciiTheatreStage.DrawPhosphorString(
                        this, font, _glyphRamp, wingGlyph, pos + new Vector2(-wingDist, 8f), 11,
                        NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiGold, 0.38f * pulse * a),
                        NAsciiTheatreStage.AnsiGold, wingBloom, 3);
                    NAsciiTheatreStage.DrawPhosphorString(
                        this, font, _glyphRamp, wingGlyph, pos + new Vector2(wingDist, 8f), 11,
                        NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiGold, 0.38f * pulse * a),
                        NAsciiTheatreStage.AnsiGold, wingBloom, 3);
                }

                float sparkCycle = ((_t * 0.55f + i * 0.31f) % 1.0f);
                float sparkFade = MathF.Sin(sparkCycle * MathF.PI);
                if (sparkFade > 0.08f && (!lowPerf || (i & 1) == 0))
                {
                    Vector2 sparkPos = pos + new Vector2(sway * 1.4f, 22f + sparkCycle * 12f);
                    NAsciiTheatreStage.DrawPhosphorString(
                        this, font, _glyphRamp, "·", sparkPos, 11,
                        NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiGold, 0.40f * sparkFade * a),
                        NAsciiTheatreStage.AnsiGold, 0.18f, 2);
                }
            }

            // 2. Wall sconces (y = 0.309) with breathing ASCII corona flares (* + · ░) & swaying micro-sparks
            for (int i = 0; i < WallSconceXs.Length; i++)
            {
                Vector2 pos = new(WallSconceXs[i] * w, WallSconceY * h);
                float pulse = 0.84f + 0.12f * MathF.Sin(qt10 * 4.6f + i * 1.37f) + 0.06f * MathF.Cos(qt10 * 8.4f - i * 0.9f);
                float sway = MathF.Sin(qt10 * 6.4f + i * 1.9f) * 2.0f;
                float emberCycle = ((_t * 0.65f + i * 0.27f) % 1.0f);
                float emberFade = MathF.Sin(emberCycle * MathF.PI);

                NAsciiTheatreStage.DrawSmoothGlow(this, pos, 48f * pulse, NAsciiTheatreStage.AnsiGold, 0.092f * a);
                NAsciiTheatreStage.DrawSmoothGlow(this, pos + new Vector2(0f, -4f), 20f * pulse, NAsciiTheatreStage.AnsiWhite, 0.095f * a);

                int coreIdx = Math.Abs(step10 + i * 2) % FlameCores.Length;
                int tipIdx = Math.Abs(step10 + i * 3 + 1) % FlameTips.Length;
                Color wickCore = NAsciiTheatreStage.AnsiGold.Lerp(NAsciiTheatreStage.AnsiWhite, 0.55f * pulse);

                NAsciiTheatreStage.DrawPhosphorString(
                    this, font, _glyphRamp, FlameCores[coreIdx], pos + new Vector2(0f, -2f), 15,
                    NAsciiTheatreStage.WithAlpha(wickCore, 0.86f * pulse * a),
                    NAsciiTheatreStage.AnsiGold, 0.38f, 6);

                NAsciiTheatreStage.DrawPhosphorString(
                    this, font, _glyphRamp, FlameTips[tipIdx], pos + new Vector2(sway, -13f), 14,
                    NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiGold, 0.70f * pulse * a),
                    NAsciiTheatreStage.AnsiGold, 0.28f, 5);

                // Subtle breathing lateral corona petals (* + · ░)
                if (!isMobile)
                {
                    float cSpan = 13f + 4f * pulse;
                    float petalBloom = lowPerf ? 0.10f : 0.16f;
                    string petal = CoronaGlyphs[(step10 / 3 + i) % CoronaGlyphs.Length];
                    NAsciiTheatreStage.DrawPhosphorString(
                        this, font, _glyphRamp, petal, pos + new Vector2(-cSpan, -5f), 11,
                        NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiGold, 0.36f * pulse * a),
                        NAsciiTheatreStage.AnsiGold, petalBloom, 3);
                    NAsciiTheatreStage.DrawPhosphorString(
                        this, font, _glyphRamp, petal, pos + new Vector2(cSpan, -5f), 11,
                        NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiGold, 0.36f * pulse * a),
                        NAsciiTheatreStage.AnsiGold, petalBloom, 3);
                }

                if (emberFade > 0.06f && (!lowPerf || (i & 1) == 0))
                {
                    Vector2 emberPos = pos + new Vector2(sway * 1.45f, -22f - emberCycle * 15f);
                    NAsciiTheatreStage.DrawPhosphorString(
                        this, font, _glyphRamp, (i % 2 == 0) ? ":" : "·", emberPos, 11,
                        NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiGold, 0.44f * emberFade * a),
                        NAsciiTheatreStage.AnsiGold, 0.18f, 2);
                }

                // 2b. Subtle wall sconce ASCII ground pool reflection shimmering quietly near the baseboard
                if (!isMobile)
                {
                    float poolPulse = 0.76f + 0.24f * MathF.Sin(qt10 * 3.4f + i * 1.5f);
                    Vector2 poolPos = new(WallSconceXs[i] * w, h * (0.456f + (i % 2) * 0.011f));
                    string poolText = ((step10 / 4 + i) % 2 == 0) ? "· ~ ░ ~ ·" : "· ░ ~ ░ ·";
                    NAsciiTheatreStage.DrawPhosphorString(
                        this, font, _glyphRamp, poolText, poolPos, 11,
                        NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiGold.Lerp(NAsciiTheatreStage.AnsiCyan, 0.22f), 0.19f * poolPulse * a),
                        NAsciiTheatreStage.AnsiGold, lowPerf ? 0.08f : 0.14f, 3);
                }
            }
        }

        // 3. Animated perspective floor data-packet pulses aligned with the perspective floor grid
        //    (corridor horizon = 0.4375f, full-world horizon = 0.4875f; cleanly attenuated near hero/boss HP bars!)
        float horizonY = _isFullWorld ? 0.4875f : 0.4375f;
        float floorSpanY = 1.0f - horizonY;
        int laneCount = _isFullWorld ? FullWorldFloorLaneRelXs.Length : HangingLampXs.Length;
        float baseFloorAlpha = _isFullWorld ? 0.31f : 0.26f;
        int pulseRows = lowPerf ? 3 : 5;
        for (int i = 0; i < laneCount; i++)
        {
            float baseRelX = _isFullWorld ? FullWorldFloorLaneRelXs[i] : (HangingLampXs[i] - 0.5f);
            Color aisleCol = i switch
            {
                0 => NAsciiTheatreStage.AnsiCyan,
                1 => NAsciiTheatreStage.AnsiEmerald,
                2 => NAsciiTheatreStage.AnsiGold,
                _ => NAsciiTheatreStage.AnsiCyan.Lerp(NAsciiTheatreStage.AnsiGold, 0.40f),
            };

            for (int r = 0; r < pulseRows; r++)
            {
                float progress = ((qt24 * 0.22f + i * 0.19f + r / (float)pulseRows) % 1.0f);
                // Uniform motion in world depth -> true perspective screen-space acceleration
                float depthInv = Godot.Mathf.Lerp(0.32f, 1.08f, progress);
                float fy = _isFullWorld
                    ? Godot.Mathf.Clamp((depthInv - 0.295f) / 1.45f, 0.015f, 0.54f)
                    : Godot.Mathf.Clamp((depthInv - 0.20f) / 1.25f, 0.08f, 0.72f);
                float uy = horizonY + fy * floorSpanY;

                float alpha;
                float perspExpand;
                float halfSpan;
                int gSize;
                if (_isFullWorld)
                {
                    if (uy >= 0.76f)
                        continue;
                    // Bright crisp data-bus packets in y in [0.495, 0.67], smoothly fading to 0 across y = 0.67..0.76
                    float env = Godot.Mathf.SmoothStep(0.492f, 0.514f, uy)
                              * (1.0f - Godot.Mathf.SmoothStep(0.67f, 0.76f, uy));
                    alpha = baseFloorAlpha * env * a;
                    if (alpha <= 0.015f)
                        continue;
                    perspExpand = (0.19f + fy * 1.28f) / 0.82f;
                    halfSpan = w * (0.010f + fy * 0.032f);
                    gSize = (int)MathF.Round(Godot.Mathf.Lerp(9f, 14f, fy / 0.54f));
                }
                else
                {
                    float env = Godot.Mathf.SmoothStep(0.05f, 0.22f, progress)
                              * (1.0f - Godot.Mathf.SmoothStep(0.68f, 0.98f, progress));
                    float hpCalm = uy > 0.68f ? 0.50f : 1.0f;
                    alpha = baseFloorAlpha * env * hpCalm * a;
                    if (alpha <= 0.015f)
                        continue;
                    perspExpand = 0.78f + fy * 0.74f;
                    halfSpan = w * (0.022f + fy * 0.052f);
                    gSize = (int)MathF.Round(Godot.Mathf.Lerp(10f, 15f, fy));
                }

                float rowX = (0.5f + baseRelX * perspExpand) * w;
                float rowY = uy * h;
                bool isLeadPacket = r == 0;

                Color gCol = NAsciiTheatreStage.WithAlpha(aisleCol, alpha);
                NAsciiTheatreStage.DrawPhosphorString(
                    this, font, _glyphRamp, isLeadPacket ? _floorGlyphs[2] : _floorGlyphs[0],
                    new Vector2(rowX - halfSpan, rowY), gSize,
                    gCol, aisleCol, 0.20f, 3);
                NAsciiTheatreStage.DrawPhosphorString(
                    this, font, _glyphRamp, _floorGlyphs[1], new Vector2(rowX, rowY), gSize,
                    NAsciiTheatreStage.WithAlpha(aisleCol.Lerp(NAsciiTheatreStage.AnsiWhite, isLeadPacket ? 0.42f : 0.26f), alpha * (isLeadPacket ? 1.32f : 1.12f)),
                    aisleCol, 0.26f, 5);
                NAsciiTheatreStage.DrawPhosphorString(
                    this, font, _glyphRamp, isLeadPacket ? _floorGlyphs[2] : _floorGlyphs[3],
                    new Vector2(rowX + halfSpan, rowY), gSize,
                    gCol, aisleCol, 0.20f, 3);
            }
        }

        // 4. Delicate drifting typographic dust glyphs (· + ~ 0 1 * :) floating lazily in slow depth-parallax currents
        int dustCount = lowPerf ? 14 : 24;
        float actorCalmTop = _isFullWorld ? 0.4875f : 0.44f;
        for (int i = 0; i < dustCount; i++)
        {
            float seed = i * 1.6180339f;
            int tier = i % 3;
            float speed = tier switch
            {
                0 => 0.036f + (i % 4) * 0.006f,
                1 => 0.025f + (i % 3) * 0.005f,
                _ => 0.016f + (i % 3) * 0.004f,
            };
            float cycle = (_t * speed + (seed % 1.0f)) % 1.0f;
            float fade = MathF.Sin(cycle * MathF.PI);
            float twinkle = 0.64f + 0.36f * MathF.Sin(qt12 * (3.2f + (i % 4) * 0.9f) + seed * 7.5f);

            float ux = _isFullWorld
                ? 0.085f + (((i * 0.173f + MathF.Sin(_t * (0.22f + tier * 0.08f) + seed * 3.1f) * 0.020f) % 0.83f + 0.83f) % 0.83f)
                : 0.05f + (((i * 0.173f + MathF.Sin(_t * (0.22f + tier * 0.08f) + seed * 3.1f) * 0.024f) % 0.90f + 0.90f) % 0.90f);
            float uy = _isFullWorld
                ? 0.62f - cycle * 0.54f
                : 0.78f - cycle * 0.68f;

            float actorCalm = (uy > actorCalmTop && uy < 0.74f && ux > 0.22f && ux < 0.78f) ? 0.60f : 1.0f;
            if (_isFullWorld && ux > 0.51f && ux < 0.86f && uy > 0.21f && uy < 0.60f)
                actorCalm *= 0.24f;
            float tierAlpha = tier switch
            {
                0 => 0.40f,
                1 => 0.30f,
                _ => 0.20f,
            };
            float alpha = tierAlpha * fade * twinkle * actorCalm * a;
            if (alpha <= 0.015f)
                continue;

            Vector2 sp = new(ux * w, uy * h);
            Color col = (i % 4) switch
            {
                0 => NAsciiTheatreStage.AnsiCyan,
                1 => NAsciiTheatreStage.AnsiGold,
                2 => NAsciiTheatreStage.AnsiEmerald,
                _ => NAsciiTheatreStage.AnsiMagenta,
            };
            int gSize = tier switch
            {
                0 => 14,
                1 => 12,
                _ => 10,
            };
            string dustGlyph = _dustGlyphs[Math.Abs(i + (int)MathF.Floor(qt10 * 0.8f)) % _dustGlyphs.Length];
            NAsciiTheatreStage.DrawPhosphorString(
                this, font, _glyphRamp, dustGlyph, sp, gSize,
                NAsciiTheatreStage.WithAlpha(col.Lerp(NAsciiTheatreStage.AnsiWhite, tier == 0 ? 0.25f : 0.10f), alpha),
                col, tier == 0 ? 0.28f : 0.16f, 5);
        }
    }

    private void DrawFullWorldCosmosCodeRain(Font? font, float w, float h, float a, float qt24, int tick12, bool lowPerf)
    {
        // Monolith-weighted Matrix code rain (crisp emerald/cyan phosphor on left [0.085, 0.375] &
        // far-right [0.875, 0.935] server monolith skylines) with smooth Boss/Dyson oval cutout &
        // left Dyson ring tip exclusion so rain never slashes across the Dyson astrolabe or ASCII whale!
        int colCount = FullWorldRainColXs.Length;
        int streamLen = lowPerf ? 7 : 8; // LowPerf: 16/24 cols * 7/8 len = 58.3% glyph density
        for (int c = 0; c < colCount; c++)
        {
            if (lowPerf && (c % 3) == 2)
                continue;
            int colKey = c * 19 + 7;
            int depthTier = c % 3;
            float jitter = (((c * 13) % 5) - 2) * 0.0022f;
            float xFrac = Godot.Mathf.Clamp(FullWorldRainColXs[c] + jitter, 0.068f, 0.938f);
            float x = xFrac * w;
            bool isMonolith = (xFrac >= 0.085f && xFrac <= 0.375f) || (xFrac >= 0.875f && xFrac <= 0.935f);

            float speed = depthTier switch
            {
                0 => 0.074f + (colKey % 3) * 0.011f,
                1 => 0.052f + (colKey % 4) * 0.009f,
                _ => 0.036f + (colKey % 3) * 0.007f,
            };
            int fontSize = depthTier switch
            {
                0 => isMonolith ? 14 : 12,
                1 => isMonolith ? 12 : 10,
                _ => 9,
            };
            float depthAlpha = depthTier switch
            {
                0 => 1.00f,
                1 => isMonolith ? 0.88f : 0.66f,
                _ => isMonolith ? 0.72f : 0.44f,
            };
            float rowSpacing = depthTier switch
            {
                0 => 0.031f,
                1 => 0.026f,
                _ => 0.022f,
            };

            float phase = (colKey * 0.371f) % 1.0f;
            float headNorm = (qt24 * speed + phase) % 1.0f;
            if (headNorm < 0f)
                headNorm += 1.0f;

            Color streamTint = (c % 4) switch
            {
                0 or 1 => NAsciiTheatreStage.AnsiEmerald,
                2 => NAsciiTheatreStage.AnsiCyan,
                _ => NAsciiTheatreStage.AnsiEmerald.Lerp(NAsciiTheatreStage.AnsiCyan, 0.52f),
            };

            float headBase = isMonolith ? (0.60f + (c % 3) * 0.035f) : 0.38f;
            float tailBase = isMonolith ? (0.32f + (c % 3) * 0.035f) : 0.21f;

            for (int r = 0; r < streamLen; r++)
            {
                float trailNorm = headNorm - r * rowSpacing;
                if (trailNorm < 0f)
                    trailNorm += 1.0f;

                float yNorm = 0.028f + trailNorm * 0.438f; // 0.028..0.466, clearing 0.4875f horizon cleanly
                // Strictly exclude the left Dyson ring tip & upper Dyson dome (x in (0.372, 0.860), y < 0.255),
                // leaving the far-right server monolith skyline (x in [0.875, 0.935]) lush from top to horizon!
                if (xFrac > 0.372f && xFrac < 0.860f && yNorm < 0.255f)
                    continue;

                float edgeFade = Godot.Mathf.SmoothStep(0.028f, 0.088f, yNorm)
                               * (1.0f - Godot.Mathf.SmoothStep(0.388f, 0.466f, yNorm));
                if (edgeFade <= 0.01f)
                    continue;

                // Smooth feather outside left Dyson ring tip edge
                float tipClear = 1.0f;
                if (xFrac > 0.352f && xFrac < 0.860f && yNorm < 0.278f)
                {
                    float tx = Godot.Mathf.SmoothStep(0.352f, 0.372f, xFrac);
                    float ty = 1.0f - Godot.Mathf.SmoothStep(0.255f, 0.278f, yNorm);
                    tipClear = 1.0f - tx * ty;
                }

                // Smooth Boss / Dyson clear oval (x in [0.49, 0.85], y in [0.19, 0.48]) attenuated down to 0.12x
                float ox = (xFrac - 0.670f) / 0.180f;
                float oy = (yNorm - 0.335f) / 0.145f;
                float ovalDistSq = ox * ox + oy * oy;
                float ovalClear = ovalDistSq >= 1.16f * 1.16f
                    ? 1.0f
                    : Godot.Mathf.Lerp(0.12f, 1.0f, Godot.Mathf.SmoothStep(0.76f, 1.16f, MathF.Sqrt(ovalDistSq)));

                float clearMask = tipClear * ovalClear;
                float minAlpha = clearMask < 0.99f ? 0.04f : 0.015f;

                Vector2 pos = new(x, yNorm * h);
                if (r == 0)
                {
                    float alpha = headBase * depthAlpha * edgeFade * clearMask * a;
                    if (alpha < minAlpha)
                        continue;

                    int hIdx = Math.Abs(colKey * 7 + tick12) % CosmosRainHeadGlyphs.Length;
                    Color headCore = NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiWhite, alpha);
                    NAsciiTheatreStage.DrawPhosphorString(
                        this, font, _glyphRamp, CosmosRainHeadGlyphs[hIdx], pos, fontSize,
                        headCore, streamTint, isMonolith && depthTier == 0 ? 0.36f : 0.22f, 9);
                }
                else
                {
                    float frac = r / (float)(streamLen - 1);
                    float inv = 1.0f - frac;
                    float decay = inv * inv * 0.70f + inv * 0.30f;
                    float alpha = tailBase * decay * depthAlpha * edgeFade * clearMask * a;
                    if (alpha < minAlpha)
                        continue;

                    Color tailHue = frac < 0.45f
                        ? streamTint.Lerp(NAsciiTheatreStage.AnsiCyan, frac * 1.1f)
                        : NAsciiTheatreStage.AnsiCyan.Lerp(NAsciiTheatreStage.AnsiIndigo, Godot.Mathf.Clamp((frac - 0.45f) * 1.65f, 0f, 0.92f));
                    int tTick = tick12 / 3 + (r % 2 == 0 ? 0 : 1);
                    int tIdx = Math.Abs(colKey * 5 + r * 7 + tTick) % CosmosRainTailGlyphs.Length;
                    float bloom = r <= 2 ? (isMonolith ? 0.22f : 0.16f) : 0.0f;
                    NAsciiTheatreStage.DrawPhosphorString(
                        this, font, _glyphRamp, CosmosRainTailGlyphs[tIdx], pos, fontSize,
                        NAsciiTheatreStage.WithAlpha(tailHue, alpha), streamTint, bloom, Math.Max(1, 8 - r));
                }
            }
        }
    }

    private void DrawFullWorldDysonTelemetryNodes(Font? font, float w, float h, float a, float qt12, int tick12, bool lowPerf)
    {
        if (_dysonGlyphs == null)
            return;

        Vector2 core = new(FullWorldDysonCoreUv.X * w, FullWorldDysonCoreUv.Y * h);
        // 12 crisp cyan/emerald/gold typographic telemetry packets along two counter-rotating tilted ellipses
        // centered on the measured Dyson core (0.637, 0.259): 7 on outer wide ring + 5 on inner orbital ring.
        DrawDysonOrbitRing(
            font, core, w, h, a, qt12, tick12,
            rx: w * 0.248f, ry: h * 0.106f, tiltRad: 0.22f,
            angularSpeed: 0.13f, count: lowPerf ? 5 : 7, seedOffset: 0, fontSize: 13);
        DrawDysonOrbitRing(
            font, core, w, h, a, qt12, tick12,
            rx: h * 0.186f, ry: h * 0.198f, tiltRad: -0.14f,
            angularSpeed: -0.21f, count: lowPerf ? 4 : 5, seedOffset: 17, fontSize: 12);
    }

    private void DrawDysonOrbitRing(
        Font? font,
        Vector2 core,
        float w,
        float h,
        float a,
        float qt12,
        int tick12,
        float rx,
        float ry,
        float tiltRad,
        float angularSpeed,
        int count,
        int seedOffset,
        int fontSize)
    {
        float cosT = MathF.Cos(tiltRad);
        float sinT = MathF.Sin(tiltRad);
        float dirSign = angularSpeed >= 0f ? 1f : -1f;

        for (int i = 0; i < count; i++)
        {
            float ang = qt12 * angularSpeed + i * (MathF.Tau / count) + seedOffset * 0.41f;
            float ex = MathF.Cos(ang) * rx;
            float ey = MathF.Sin(ang) * ry;
            Vector2 pos = new(core.X + ex * cosT - ey * sinT, core.Y + ex * sinT + ey * cosT);

            float ux = pos.X / w;
            float uy = pos.Y / h;
            if (ux < 0.04f || ux > 0.96f || uy < 0.022f || uy > 0.462f)
                continue;

            float skyEnv = Godot.Mathf.SmoothStep(0.022f, 0.055f, uy)
                         * (1.0f - Godot.Mathf.SmoothStep(0.415f, 0.462f, uy));
            // Smoothly dim the orbital segment passing behind the Boss whale body (x in [0.54, 0.80], y in [0.24, 0.48])
            float bx = (ux - 0.670f) / 0.130f;
            float by = (uy - 0.360f) / 0.120f;
            float bossDist = MathF.Sqrt(bx * bx + by * by);
            float bossMask = Godot.Mathf.Lerp(0.14f, 1.0f, Godot.Mathf.SmoothStep(0.74f, 1.18f, bossDist));

            float pulse = 0.72f + 0.28f * MathF.Sin(qt12 * 3.6f + i * 1.67f + seedOffset);
            float alpha = 0.62f * pulse * skyEnv * bossMask * a;
            if (alpha < 0.04f)
                continue;

            Color tint = ((i + seedOffset) % 3) switch
            {
                0 => NAsciiTheatreStage.AnsiCyan,
                1 => NAsciiTheatreStage.AnsiEmerald,
                _ => NAsciiTheatreStage.AnsiGold,
            };

            // Subtle trailing orbital wake dot 1 step behind along the ellipse
            float wakeAng = ang - dirSign * 0.068f;
            float wx = MathF.Cos(wakeAng) * rx;
            float wy = MathF.Sin(wakeAng) * ry;
            Vector2 wakePos = new(core.X + wx * cosT - wy * sinT, core.Y + wx * sinT + wy * cosT);
            DrawCircle(wakePos, 1.65f, NAsciiTheatreStage.WithAlpha(tint, alpha * 0.48f));

            DrawCircle(pos, 2.2f, NAsciiTheatreStage.WithAlpha(tint, alpha * 0.34f));
            string glyph = _dysonGlyphs![Math.Abs(i * 3 + seedOffset + tick12 / 6) % _dysonGlyphs.Length];
            Color coreCol = NAsciiTheatreStage.WithAlpha(tint.Lerp(NAsciiTheatreStage.AnsiWhite, 0.42f * pulse), alpha);
            NAsciiTheatreStage.DrawPhosphorString(
                this, font, _glyphRamp, glyph, pos, fontSize,
                coreCol, tint, 0.26f, 5);
        }
    }

    private void DrawFullWorldServerBeacons(Font? font, float w, float h, float a, float qt12)
    {
        // 5 asynchronous 12 FPS rooftop telemetry beacons on the measured server-monolith peaks
        for (int i = 0; i < FullWorldBeaconUvs.Length; i++)
        {
            Vector2 uv = FullWorldBeaconUvs[i];
            Vector2 pos = new(uv.X * w, uv.Y * h);
            float period = 1.65f + i * 0.41f;
            float phase = ((qt12 / period + i * 0.37f) % 1.0f + 1.0f) % 1.0f;
            bool isPeak = phase < 0.19f;
            float blink = isPeak
                ? 0.55f + 0.45f * MathF.Sin((phase / 0.19f) * MathF.PI)
                : 0.22f + 0.14f * MathF.Sin(qt12 * 2.2f + i * 1.9f);

            Color col = (i % 2 == 0) ? NAsciiTheatreStage.AnsiGold : NAsciiTheatreStage.AnsiEmerald;
            float glowAlpha = (isPeak ? 0.22f : 0.085f) * blink * a;
            float glyphAlpha = (isPeak ? 0.80f : 0.42f) * blink * a;
            if (glyphAlpha <= 0.02f)
                continue;

            NAsciiTheatreStage.DrawSmoothGlow(this, pos, isPeak ? 17.0f : 10.5f, col, glowAlpha);
            DrawCircle(pos, isPeak ? 2.2f : 1.5f, NAsciiTheatreStage.WithAlpha(col.Lerp(NAsciiTheatreStage.AnsiWhite, isPeak ? 0.65f : 0.30f), glyphAlpha));
            NAsciiTheatreStage.DrawPhosphorString(
                this, font, _glyphRamp, isPeak ? "+" : "·", pos, isPeak ? 12 : 10,
                NAsciiTheatreStage.WithAlpha(col.Lerp(NAsciiTheatreStage.AnsiWhite, isPeak ? 0.55f : 0.25f), glyphAlpha),
                col, isPeak ? 0.30f : 0.16f, isPeak ? 5 : 2);
        }
    }
}

/// <summary>
/// Pure kinetic-typography 3-band wave-front compilation curtain mounted during transitions into/out of Ascii Form:
///   - ZERO flat colored squares or dark rectangular pill boxes!
///   - 72 crisp, multi-scale glowing monospace character &amp; terminal token riders:
///       * Lead frontier: sharp stepped CP437 frontier blocks (<c>█ ▓ ▒ ░ ╬ ═</c>) &amp; blazing <c>@ # &gt;&gt;</c>
///       * Mid band: glowing hex opcodes (<c>0xFF 0x7F MOV JMP [OK] SYNC TTY</c>)
///       * Wake band: drifting phosphor ember tail (<c>▒ ░ ~ ≈ · 0 1 *</c>)
/// </summary>
public partial class NAsciiWaveFrontLayer : Control
{
    private static readonly (string Preferred, string Fallback)[] LeadGlyphPairs =
    [
        ("█", "#"),
        ("▓", "#"),
        ("▒", "%"),
        ("░", ":"),
        ("╬", "+"),
        ("═", "="),
        ("@", "@"),
        ("#", "#"),
        (">>", ">>"),
    ];

    private static readonly (string Preferred, string Fallback)[] TokenPairs =
    [
        ("0xFF", "0xFF"),
        ("0x7F", "0x7F"),
        ("◈", "*"),
        ("◎", "O"),
        ("<<", "<<"),
        ("::", "::"),
        ("01", "01"),
        ("AF", "AF"),
        (">>", ">>"),
        ("▓", "#"),
        ("╬", "+"),
        ("═", "="),
    ];

    private static readonly (string Preferred, string Fallback)[] WakeGlyphPairs =
    [
        ("▒", "%"),
        ("░", ":"),
        ("~", "~"),
        ("≈", "~"),
        ("·", "."),
        ("::", "::"),
        ("*", "*"),
        ("0", "0"),
        ("1", "1"),
    ];

    private Texture2D? _glyphRamp;
    private Font? _resolvedFont;
    private string[]? _leadGlyphs;
    private string[]? _tokenGlyphs;
    private string[]? _wakeGlyphs;

    private float _t;
    private float _waveProgress;
    private Vector2 _originUv = new(0.65f, 0.50f);
    private bool _entering = true;
    private int _lastDrawTick = int.MinValue;
    private float _lastDrawProgress = -1f;
    private float _lastSyncTime = float.NaN;
    private Vector2 _lastDrawOriginUv = new(-1f, -1f);
    private bool _lastDrawEntering = true;
    private bool _lastDrawLowPerf;

    public NAsciiWaveFrontLayer()
    {
        SetProcess(false);
    }

    public int RiderCount => 72;

    internal void Deactivate()
    {
        _lastDrawTick = int.MinValue;
        _lastDrawProgress = -1f;
        _lastSyncTime = float.NaN;
        if (Visible)
            Visible = false;
    }

    public void SyncState(float timeSeconds, float waveProgress, Vector2 originUv, bool entering, Vector2 hostSize, bool forceRedraw = false)
    {
        bool timeHeldConstant = !float.IsNaN(_lastSyncTime) && MathF.Abs(timeSeconds - _lastSyncTime) <= 1e-6f;
        _lastSyncTime = timeSeconds;
        _t = timeSeconds;
        _waveProgress = Godot.Mathf.Clamp(waveProgress, 0f, 1f);
        _originUv = originUv;
        _entering = entering;

        bool sizeChanged = Size != hostSize;
        if (sizeChanged)
            Size = hostSize;

        bool becameVisible = !Visible;
        if (!Visible)
            Visible = true;
        if (!forceRedraw && !IsVisibleInTree())
            return;

        _glyphRamp ??= NAsciiTheatreStage.LoadGlyphRamp();
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float tickFps = lowPerf ? 12f : 16f;
        int tick = (int)MathF.Floor(_t * tickFps);
        bool boundaryChanged =
            (_lastDrawProgress < 0f) ||
            (_waveProgress <= 0.01f) != (_lastDrawProgress <= 0.01f) ||
            (_waveProgress >= 0.99f) != (_lastDrawProgress >= 0.99f);
        bool fixedTimeStep = timeHeldConstant && MathF.Abs(_waveProgress - _lastDrawProgress) > 0.004f;

        if (forceRedraw ||
            becameVisible ||
            sizeChanged ||
            boundaryChanged ||
            fixedTimeStep ||
            tick != _lastDrawTick ||
            entering != _lastDrawEntering ||
            lowPerf != _lastDrawLowPerf ||
            _originUv.DistanceSquaredTo(_lastDrawOriginUv) > 1e-5f)
        {
            _lastDrawTick = tick;
            _lastDrawProgress = _waveProgress;
            _lastDrawOriginUv = _originUv;
            _lastDrawEntering = entering;
            _lastDrawLowPerf = lowPerf;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (Size.X < 100f || Size.Y < 100f)
            return;

        float wp = _waveProgress;
        float env = Godot.Mathf.SmoothStep(0.0f, 0.07f, wp) * (1.0f - Godot.Mathf.SmoothStep(0.86f, 1.0f, wp));
        if (env <= 0.01f)
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float wpLive = Godot.Mathf.Lerp(wp, MathF.Floor(wp * 24f) / 24f, 0.34f);
        float maxDx = MathF.Max(_originUv.X, 1.0f - _originUv.X) * 2.133333f;
        float maxDy = MathF.Max(_originUv.Y, 1.0f - _originUv.Y);
        float maxFront = MathF.Sqrt(maxDx * maxDx + maxDy * maxDy) + 0.24f;
        float baseFront = wpLive * maxFront;

        float stepFps = lowPerf ? 12f : 16f;
        int step16 = (int)MathF.Floor(_t * stepFps);
        float qt16 = step16 / stepFps;

        Font? font = NAsciiTheatreStage.GetMonoFont();
        if (!ReferenceEquals(_resolvedFont, font) || _leadGlyphs == null || _tokenGlyphs == null || _wakeGlyphs == null)
        {
            _resolvedFont = font;
            _leadGlyphs = NAsciiTheatreStage.ResolveSafeGlyphTable(font, LeadGlyphPairs);
            _tokenGlyphs = NAsciiTheatreStage.ResolveSafeGlyphTable(font, TokenPairs);
            _wakeGlyphs = NAsciiTheatreStage.ResolveSafeGlyphTable(font, WakeGlyphPairs);
        }

        float dirSign = _entering ? 1.0f : -1.0f;

        // 3-band sparkling typographic compilation curtain (26 lead + 24 mid hex opcodes + 22 wake = 72 riders; 44 in LowPerf ~61%)
        DrawBand(
            font, _wakeGlyphs, count: lowPerf ? 13 : 22, seedOffset: 103,
            baseFront, dirSign, minRadOff: -0.078f, maxRadOff: -0.022f,
            minFontSize: 12, maxFontSize: 16, baseAlpha: 0.72f, bloomStrength: 0.28f,
            bandKind: 2, env, qt16, step16);

        DrawBand(
            font, _tokenGlyphs, count: lowPerf ? 15 : 24, seedOffset: 47,
            baseFront, dirSign, minRadOff: -0.024f, maxRadOff: 0.008f,
            minFontSize: 14, maxFontSize: 18, baseAlpha: 0.92f, bloomStrength: 0.40f,
            bandKind: 1, env, qt16, step16);

        DrawBand(
            font, _leadGlyphs, count: lowPerf ? 16 : 26, seedOffset: 11,
            baseFront, dirSign, minRadOff: 0.002f, maxRadOff: 0.026f,
            minFontSize: 17, maxFontSize: 23, baseAlpha: 0.98f, bloomStrength: 0.46f,
            bandKind: 0, env, qt16, step16);
    }

    private void DrawBand(
        Font? font,
        string[] glyphTable,
        int count,
        int seedOffset,
        float baseFront,
        float dirSign,
        float minRadOff,
        float maxRadOff,
        int minFontSize,
        int maxFontSize,
        float baseAlpha,
        float bloomStrength,
        int bandKind,
        float env,
        float qt16,
        int step16)
    {
        for (int i = 0; i < count; i++)
        {
            float h1 = HashUnit(i * 17 + seedOffset);
            float h2 = HashUnit(i * 31 + seedOffset * 3 + 7);
            float h3 = HashUnit(i * 53 + seedOffset * 5 + 13);

            float ang = -MathF.PI + (i + (h1 - 0.5f) * 0.68f) * (MathF.Tau / count);
            float radOff = Godot.Mathf.Lerp(minRadOff, maxRadOff, h2) * dirSign;
            float radius = baseFront + radOff;
            if (radius < 0.032f)
                continue;

            float rawUvX = _originUv.X + (MathF.Cos(ang) * radius) / 2.133333f;
            float rawUvY = _originUv.Y + MathF.Sin(ang) * radius;
            if (rawUvX < -0.03f || rawUvX > 1.03f || rawUvY < -0.03f || rawUvY > 1.03f)
                continue;

            // Align cleanly onto the cathedral's native 256x80 character cell grid
            float qUvX = (MathF.Floor(rawUvX * 256f) + 0.5f) / 256f;
            float qUvY = (MathF.Floor(rawUvY * 80f) + 0.5f) / 80f;
            Vector2 pos = new(qUvX * Size.X, qUvY * Size.Y);

            float shimmer = 0.74f + 0.26f * MathF.Sin(qt16 * 14f + i * 2.17f + seedOffset);
            float alpha = Godot.Mathf.Clamp(baseAlpha * shimmer * env, 0f, 1f);
            if (alpha <= 0.02f)
                continue;

            int fontSize = minFontSize + (int)MathF.Floor(h3 * (maxFontSize - minFontSize + 0.99f));
            int cycleRate = bandKind == 0 ? 1 : (bandKind == 1 ? 2 : 3);
            int gIdx = Math.Abs(i * 5 + seedOffset + (step16 / cycleRate)) % glyphTable.Length;
            string token = glyphTable[gIdx];

            if (token.Length >= 4 && fontSize > 16)
                fontSize = 15 + (i % 2);

            Color coreCol;
            Color bloomCol;
            if (bandKind == 0)
            {
                coreCol = NAsciiTheatreStage.AnsiWhite;
                bloomCol = (i % 3 == 0)
                    ? NAsciiTheatreStage.AnsiGold
                    : ((i % 3 == 1) ? NAsciiTheatreStage.AnsiEmerald : NAsciiTheatreStage.AnsiCyan);
            }
            else if (bandKind == 1)
            {
                Color midHue = (i % 3) switch
                {
                    0 => NAsciiTheatreStage.AnsiCyan,
                    1 => NAsciiTheatreStage.AnsiMagenta,
                    _ => NAsciiTheatreStage.AnsiGold,
                };
                coreCol = midHue.Lerp(NAsciiTheatreStage.AnsiWhite, 0.36f);
                bloomCol = midHue;
            }
            else
            {
                Color wakeHue = (i % 3) switch
                {
                    0 => NAsciiTheatreStage.AnsiMagenta,
                    1 => NAsciiTheatreStage.AnsiGold,
                    _ => NAsciiTheatreStage.AnsiEmerald,
                };
                coreCol = wakeHue;
                bloomCol = (i % 2 == 0) ? NAsciiTheatreStage.AnsiCyan : wakeHue;
            }

            NAsciiTheatreStage.DrawPhosphorString(
                this, font, _glyphRamp, token, pos, fontSize,
                NAsciiTheatreStage.WithAlpha(coreCol, alpha),
                bloomCol, bloomStrength, 9 - bandKind * 2);

            // Stepped CP437 companion frontier block on Band 0 leads
            if (bandKind == 0 && (i & 1) == 0)
            {
                char blockCh = (i % 4 == 0) ? '▓' : '░';
                float stepOffX = (Size.X / 256f) * (MathF.Cos(ang) >= 0f ? -1f : 1f);
                NAsciiBeastTheatreProps.DrawRotatedGlyph(
                    this, font, blockCh, pos + new Vector2(stepOffX, 0f), 0f, fontSize - 2,
                    bloomCol, bloomCol.Lerp(NAsciiTheatreStage.AnsiWhite, 0.40f),
                    alpha * 0.85f, 1.0f, 0.14f);
            }
        }
    }

    private static float HashUnit(int n)
    {
        float v = MathF.Sin(n * 12.9898f + 78.233f) * 43758.5453f;
        return v - MathF.Floor(v);
    }
}
