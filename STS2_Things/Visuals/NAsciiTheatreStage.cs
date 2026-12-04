using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace STS2_Things.Visuals;

/// <summary>
/// Viewport-wide retro Trinitron CRT post-processing overlay (gentle barrel curvature + 5-tap phosphor
/// halation bloom + rounded bezel + subtle edge chromatic fringing + transition power-surge &amp; impact
/// degauss pulse) built on Godot's <see cref="BackBufferCopy"/> with <c>TopLevel = true</c>.
///   - In live combat (<c>NCombatRoom.Instance?.Ui != null</c>), sits at absolute <c>ZIndex = -2</c>,
///     strictly wrapping <c>SceneContainer</c> (<c>-10</c>) and <c>CombatVfxContainer</c> (<c>-9</c>)
///     while staying cleanly BELOW <c>NCombatUi</c> (<c>0</c>) so hand cards, TopBar, End Turn, Pause,
///     and mouse hitboxes are NEVER warped or clipped!
///   - In standalone headless <see cref="SubViewport"/> previews (<c>Ui == null</c>), sits at
///     <c>ZIndex = 20</c> so the full preview composition renders cleanly through the CRT glass.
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
    private float _elapsed;
    private float? _deterministicTime;
    private float _degaussPulse;
    private float? _deterministicDegauss;
    private bool _initialized;

    public float CrtIntensity { get; private set; }

    public float PowerSurge { get; private set; }

    public float DegaussPulse => _deterministicDegauss ?? _degaussPulse;

    public NAsciiCrtScreenOverlay()
    {
        Name = NodeName;
        CopyMode = CopyModeEnum.Viewport;
        TopLevel = true;
        ZAsRelative = false;
        ZIndex = -2;
        Visible = false;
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
    }

    public override void _Ready()
    {
        EnsureInitialized();
        SyncViewportLayout();
        ApplyUniforms();
    }

    public override void _ExitTree()
    {
        CrtIntensity = 0f;
        PowerSurge = 0f;
        _degaussPulse = 0f;
        _deterministicDegauss = null;
        Visible = false;
        if (_rect != null && GodotObject.IsInstanceValid(_rect))
        {
            _rect.Visible = false;
        }
        if (_material != null && GodotObject.IsInstanceValid(_material))
        {
            _material.SetShaderParameter(ParamCrtIntensity, 0f);
            _material.SetShaderParameter(ParamPowerSurge, 0f);
            _material.SetShaderParameter(ParamDegaussPulse, 0f);
        }
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        if (!Visible)
            return;

        SyncViewportLayout();

        if (_deterministicTime.HasValue)
            return;

        float dt = (float)delta;
        _elapsed += dt;
        if (_degaussPulse > 0f)
        {
            _degaussPulse = MathF.Max(0f, _degaussPulse - dt * 2.65f);
        }

        if (_material != null && GodotObject.IsInstanceValid(_material))
        {
            _material.SetShaderParameter(ParamTimeSec, _elapsed);
            _material.SetShaderParameter(ParamDegaussPulse, DegaussPulse);
        }
    }

    public void TriggerDegaussPulse(float strength = 1.0f)
    {
        _degaussPulse = MathF.Max(_degaussPulse, Godot.Mathf.Clamp(strength, 0f, 1f));
        if (_material != null && GodotObject.IsInstanceValid(_material))
        {
            _material.SetShaderParameter(ParamDegaussPulse, DegaussPulse);
        }
    }

    public void SetDeterministicDegauss(float? pulse01)
    {
        _deterministicDegauss = pulse01.HasValue ? Godot.Mathf.Clamp(pulse01.Value, 0f, 1f) : null;
        if (_material != null && GodotObject.IsInstanceValid(_material))
        {
            _material.SetShaderParameter(ParamDegaussPulse, DegaussPulse);
        }
    }

    public void SetIntensity(float intensity, float powerSurge = 0f)
    {
        EnsureInitialized();

        float clampedIntensity = Godot.Mathf.Clamp(intensity, 0f, 1f);
        float clampedSurge = Godot.Mathf.Clamp(powerSurge, 0f, 1f);
        CrtIntensity = clampedIntensity;
        PowerSurge = clampedSurge;

        bool hasShader = _cachedShader != null && GodotObject.IsInstanceValid(_cachedShader);
        bool active = hasShader && (clampedIntensity > 0.001f || clampedSurge > 0.001f);
        if (active)
        {
            SyncViewportLayout();
        }
        if (Visible != active)
            Visible = active;
        if (_rect != null && GodotObject.IsInstanceValid(_rect) && _rect.Visible != active)
            _rect.Visible = active;

        ApplyUniforms();
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTime = timeSeconds;
        if (_material != null && GodotObject.IsInstanceValid(_material))
        {
            _material.SetShaderParameter(ParamTimeSec, _deterministicTime ?? _elapsed);
        }
    }

    private void SyncViewportLayout()
    {
        // Live combat mounts NCombatUi at ZIndex = 0 above SceneContainer (-10) and CombatVfxContainer (-9).
        // Standalone headless previews have no NCombatUi and render actors/VFX at ZIndex 0..10.
        bool hasLiveUi = NCombatRoom.Instance?.Ui != null && GodotObject.IsInstanceValid(NCombatRoom.Instance.Ui);
        int desiredZ = hasLiveUi ? -2 : 20;
        if (ZIndex != desiredZ)
            ZIndex = desiredZ;

        if (!IsInsideTree())
            return;

        Vector2 vpSize = GetViewportRect().Size;
        if (vpSize.X < 64f || vpSize.Y < 64f)
            return;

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
            Visible = false;
            if (_rect != null && GodotObject.IsInstanceValid(_rect))
                _rect.Visible = false;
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
        _initialized = true;
    }

    private void ApplyUniforms()
    {
        if (_material == null || !GodotObject.IsInstanceValid(_material))
            return;

        _material.SetShaderParameter(ParamCrtIntensity, CrtIntensity);
        _material.SetShaderParameter(ParamPowerSurge, PowerSurge);
        _material.SetShaderParameter(ParamDegaussPulse, DegaussPulse);
        _material.SetShaderParameter(ParamTimeSec, _deterministicTime ?? _elapsed);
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

    private static Font? _cachedMonoFont;
    private static ImageTexture? _softGlowTexture;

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
        PushCurrentState();
    }

    public void SetMorphWave(float progress, Vector2 originUv, bool active, bool entering)
    {
        _waveProgress = Godot.Mathf.Clamp(progress, 0f, 1f);
        _waveOriginUv = originUv;
        _waveActive = active;
        _waveEntering = entering;
        PushCurrentState();
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTime = timeSeconds;
        if (timeSeconds.HasValue)
        {
            _lastTimeSec = timeSeconds.Value;
        }
        PushCurrentState();
    }

    public void Sync(
        float timeSeconds,
        float targetMotionMode,
        float prevMotionMode,
        float paintProgress,
        bool waveActive,
        float waveProgress,
        Vector2 waveOriginUv)
    {
        _lastTimeSec = _deterministicTime ?? timeSeconds;

        bool targetIsAscii = ImaginationCorridorStyleSpec.IsAsciiMotionMode(targetMotionMode);
        bool prevIsAscii = ImaginationCorridorStyleSpec.IsAsciiMotionMode(prevMotionMode);
        bool anyVisible = paintProgress > 0.05f && (targetIsAscii || (waveActive && prevIsAscii));

        float targetW = targetIsAscii ? 1.0f : 0.0f;
        float prevW = prevIsAscii ? 1.0f : 0.0f;
        _stageWeight = anyVisible
            ? (waveActive
                ? Godot.Mathf.Lerp(prevW, targetW, Godot.Mathf.SmoothStep(0.08f, 0.86f, waveProgress))
                : targetW * Godot.Mathf.Clamp((paintProgress - 0.08f) / 0.28f, 0f, 1f))
            : 0f;

        bool asciiWaveRunning = waveActive && (targetIsAscii || (targetMotionMode < 0.5f && prevIsAscii));
        _waveActive = asciiWaveRunning;
        _waveEntering = targetIsAscii;
        _waveProgress = Godot.Mathf.Clamp(waveProgress, 0f, 1f);
        _waveOriginUv = waveOriginUv;

        PushCurrentState();
    }

    private void PushCurrentState()
    {
        if (!IsMounted)
            return;

        bool showStage = _stageWeight > 0.01f;
        if (_skyHost != null && GodotObject.IsInstanceValid(_skyHost))
            _skyHost.Visible = showStage;
        if (_wallHost != null && GodotObject.IsInstanceValid(_wallHost))
            _wallHost.Visible = showStage;
        if (_waveFrontHost != null && GodotObject.IsInstanceValid(_waveFrontHost))
            _waveFrontHost.Visible = _waveActive;

        float t = _deterministicTime ?? _lastTimeSec;
        Vector2 hostSize = _wallHost!.Size;

        if (showStage)
        {
            if (_behindWindowLayer != null && GodotObject.IsInstanceValid(_behindWindowLayer))
                _behindWindowLayer.SyncState(t, _stageWeight, hostSize);
            if (_frontAmbientLayer != null && GodotObject.IsInstanceValid(_frontAmbientLayer))
                _frontAmbientLayer.SyncState(t, _stageWeight, hostSize);
        }

        if (_waveActive && _waveFrontLayer != null && GodotObject.IsInstanceValid(_waveFrontLayer))
        {
            _waveFrontLayer.SyncState(t, _waveProgress, _waveOriginUv, _waveEntering, hostSize);
        }
    }

    internal static Texture2D? LoadGlyphRamp() =>
        ResourceLoader.Exists(GlyphRampTexPath) ? GD.Load<Texture2D>(GlyphRampTexPath) : null;

    internal static Font? GetMonoFont()
    {
        if (_cachedMonoFont != null && GodotObject.IsInstanceValid(_cachedMonoFont))
            return _cachedMonoFont;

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
            return _cachedMonoFont;
        }

        return ThemeDB.FallbackFont;
    }

    internal static ImageTexture GetSoftGlowTexture()
    {
        if (_softGlowTexture != null && GodotObject.IsInstanceValid(_softGlowTexture))
            return _softGlowTexture;

        const int sz = 128;
        var img = Image.CreateEmpty(sz, sz, false, Image.Format.Rgba8);
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r2 = dx * dx + dy * dy;
                float a = 0f;
                if (r2 < 1f)
                {
                    float r = MathF.Sqrt(r2);
                    float edge = 1f - r;
                    a = edge * edge * (0.42f + 0.58f * edge) * MathF.Exp(-r2 * 2.4f);
                }
                img.SetPixel(x, y, new Color(1f, 1f, 1f, Godot.Mathf.Clamp(a, 0f, 1f)));
            }
        }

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
                    if (!font.HasChar(preferred[c]))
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
            Vector2 sz = font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize);
            float ascent = font.GetAscent(fontSize);
            float ox = sz.X > 1f ? -sz.X * 0.5f : -text.Length * fontSize * 0.305f;
            float oy = ascent > 1f ? ascent * 0.35f : fontSize * 0.35f;
            Vector2 basePos = new(center.X + ox, center.Y + oy);

            // Pass 1: Soft 2-pass CRT phosphor bloom halo (ZERO rectangular pills or blocky boxes!)
            if (bloomStrength > 0.01f)
            {
                float bAlpha = Godot.Mathf.Clamp(coreColor.A * bloomStrength, 0f, 0.72f);
                Color bCol = WithAlpha(bloomColor, bAlpha);
                float spread = MathF.Max(1.15f, fontSize * 0.090f);
                item.DrawString(font, basePos + new Vector2(-spread, 0f), text, HorizontalAlignment.Left, -1f, fontSize, bCol);
                item.DrawString(font, basePos + new Vector2(spread, 0f), text, HorizontalAlignment.Left, -1f, fontSize, bCol);
                if (bloomStrength >= 0.24f)
                {
                    Color vCol = WithAlpha(bloomColor, bAlpha * 0.74f);
                    item.DrawString(font, basePos + new Vector2(0f, -spread * 0.85f), text, HorizontalAlignment.Left, -1f, fontSize, vCol);
                    item.DrawString(font, basePos + new Vector2(0f, spread * 0.85f), text, HorizontalAlignment.Left, -1f, fontSize, vCol);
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

    public int EmitterCount => WindowCenterXs.Length * 10 + 16;

    public void SyncState(float timeSeconds, float presence, Vector2 hostSize)
    {
        _t = timeSeconds;
        _presence = Godot.Mathf.Clamp(presence, 0f, 1f);
        bool sizeChanged = Size != hostSize;
        if (sizeChanged)
            Size = hostSize;
        Visible = _presence > 0.01f;
        if (Visible)
        {
            _glyphRamp ??= NAsciiTheatreStage.LoadGlyphRamp();
            int tick24 = (int)MathF.Floor(_t * 24f);
            if (sizeChanged || tick24 != _lastDrawTick || MathF.Abs(_presence - _lastDrawPresence) > 0.005f)
            {
                _lastDrawTick = tick24;
                _lastDrawPresence = _presence;
                QueueRedraw();
            }
        }
    }

    public override void _Draw()
    {
        float a = _presence;
        if (a <= 0.01f || Size.X < 100f || Size.Y < 100f)
            return;

        float w = Size.X;
        float h = Size.Y;
        float qt24 = MathF.Floor(_t * 24f) / 24f;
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
        const int colsPerWin = 10;
        const int streamLen = 12; // 1 blazing ivory head + 11 smoothly decaying trailing tail glyphs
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
                        float dSun = pos.DistanceTo(sunPos);
                        sunClear = Godot.Mathf.SmoothStep(56f, 114f, dSun);
                        if (sunClear <= 0.02f)
                            continue;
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
        const int outerAstrolabeCount = 16;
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
        const int innerAstrolabeCount = 12;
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
    private float _t;
    private float _presence;
    private int _lastDrawTick = int.MinValue;
    private float _lastDrawPresence = -1f;

    public int EmitterCount => HangingLampXs.Length * 2 + WallSconceXs.Length * 2 + 28;

    public void SyncState(float timeSeconds, float presence, Vector2 hostSize)
    {
        _t = timeSeconds;
        _presence = Godot.Mathf.Clamp(presence, 0f, 1f);
        bool sizeChanged = Size != hostSize;
        if (sizeChanged)
            Size = hostSize;
        Visible = _presence > 0.01f;
        if (Visible)
        {
            _glyphRamp ??= NAsciiTheatreStage.LoadGlyphRamp();
            int tick24 = (int)MathF.Floor(_t * 24f);
            if (sizeChanged || tick24 != _lastDrawTick || MathF.Abs(_presence - _lastDrawPresence) > 0.005f)
            {
                _lastDrawTick = tick24;
                _lastDrawPresence = _presence;
                QueueRedraw();
            }
        }
    }

    public override void _Draw()
    {
        float a = _presence;
        if (a <= 0.01f || Size.X < 100f || Size.Y < 100f)
            return;

        float w = Size.X;
        float h = Size.Y;
        float qt10 = MathF.Floor(_t * 10f) / 10f;
        int step10 = (int)MathF.Floor(_t * 10f);
        float qt12 = MathF.Floor(_t * 12f) / 12f;
        float qt24 = MathF.Floor(_t * 24f) / 24f;

        Font? font = NAsciiTheatreStage.GetMonoFont();
        if (!ReferenceEquals(_resolvedFont, font) || _floorGlyphs == null || _dustGlyphs == null)
        {
            _resolvedFont = font;
            _floorGlyphs = NAsciiTheatreStage.ResolveSafeGlyphTable(font, FloorRipplePairs);
            _dustGlyphs = NAsciiTheatreStage.ResolveSafeGlyphTable(font, DustPairs);
        }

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
            float wingDist = 14f + 4f * pulse;
            string wingGlyph = CoronaGlyphs[(step10 / 2 + i) % CoronaGlyphs.Length];
            NAsciiTheatreStage.DrawPhosphorString(
                this, font, _glyphRamp, wingGlyph, pos + new Vector2(-wingDist, 8f), 11,
                NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiGold, 0.38f * pulse * a),
                NAsciiTheatreStage.AnsiGold, 0.18f, 3);
            NAsciiTheatreStage.DrawPhosphorString(
                this, font, _glyphRamp, wingGlyph, pos + new Vector2(wingDist, 8f), 11,
                NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiGold, 0.38f * pulse * a),
                NAsciiTheatreStage.AnsiGold, 0.18f, 3);

            float sparkCycle = ((_t * 0.55f + i * 0.31f) % 1.0f);
            float sparkFade = MathF.Sin(sparkCycle * MathF.PI);
            if (sparkFade > 0.08f)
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
            float cSpan = 13f + 4f * pulse;
            string petal = CoronaGlyphs[(step10 / 3 + i) % CoronaGlyphs.Length];
            NAsciiTheatreStage.DrawPhosphorString(
                this, font, _glyphRamp, petal, pos + new Vector2(-cSpan, -5f), 11,
                NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiGold, 0.36f * pulse * a),
                NAsciiTheatreStage.AnsiGold, 0.16f, 3);
            NAsciiTheatreStage.DrawPhosphorString(
                this, font, _glyphRamp, petal, pos + new Vector2(cSpan, -5f), 11,
                NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiGold, 0.36f * pulse * a),
                NAsciiTheatreStage.AnsiGold, 0.16f, 3);

            if (emberFade > 0.06f)
            {
                Vector2 emberPos = pos + new Vector2(sway * 1.45f, -22f - emberCycle * 15f);
                NAsciiTheatreStage.DrawPhosphorString(
                    this, font, _glyphRamp, (i % 2 == 0) ? ":" : "·", emberPos, 11,
                    NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiGold, 0.44f * emberFade * a),
                    NAsciiTheatreStage.AnsiGold, 0.18f, 2);
            }

            // 2b. Subtle wall sconce ASCII ground pool reflection shimmering quietly near the baseboard
            float poolPulse = 0.76f + 0.24f * MathF.Sin(qt10 * 3.4f + i * 1.5f);
            Vector2 poolPos = new(WallSconceXs[i] * w, h * (0.456f + (i % 2) * 0.011f));
            string poolText = ((step10 / 4 + i) % 2 == 0) ? "· ~ ░ ~ ·" : "· ░ ~ ░ ·";
            NAsciiTheatreStage.DrawPhosphorString(
                this, font, _glyphRamp, poolText, poolPos, 11,
                NAsciiTheatreStage.WithAlpha(NAsciiTheatreStage.AnsiGold.Lerp(NAsciiTheatreStage.AnsiCyan, 0.22f), 0.19f * poolPulse * a),
                NAsciiTheatreStage.AnsiGold, 0.14f, 3);
        }

        // 3. Animated perspective floor data-packet pulses aligned 1:1 with the cathedral perspective grid
        //    (horizon = 0.4375, perspScale = 0.20 + fy * 1.25; cleanly attenuated near hero/boss HP bars!)
        for (int i = 0; i < HangingLampXs.Length; i++)
        {
            float baseRelX = HangingLampXs[i] - 0.5f;
            Color aisleCol = i switch
            {
                0 => NAsciiTheatreStage.AnsiCyan,
                1 => NAsciiTheatreStage.AnsiEmerald,
                2 => NAsciiTheatreStage.AnsiGold,
                _ => NAsciiTheatreStage.AnsiCyan.Lerp(NAsciiTheatreStage.AnsiGold, 0.40f),
            };

            const int pulseRows = 5;
            for (int r = 0; r < pulseRows; r++)
            {
                float progress = ((qt24 * 0.22f + i * 0.19f + r / (float)pulseRows) % 1.0f);
                // Uniform motion in world depth -> true perspective screen-space acceleration
                float depthInv = Godot.Mathf.Lerp(0.32f, 1.08f, progress);
                float fy = Godot.Mathf.Clamp((depthInv - 0.20f) / 1.25f, 0.08f, 0.72f);
                float uy = 0.4375f + fy * 0.5625f;
                float env = Godot.Mathf.SmoothStep(0.05f, 0.22f, progress)
                          * (1.0f - Godot.Mathf.SmoothStep(0.68f, 0.98f, progress));
                // Keep lower foreground hero/boss HP bars extra calm
                float hpCalm = uy > 0.68f ? 0.50f : 1.0f;
                float alpha = 0.26f * env * hpCalm * a;
                if (alpha <= 0.015f)
                    continue;

                float perspExpand = 0.78f + fy * 0.74f;
                float rowX = (0.5f + baseRelX * perspExpand) * w;
                float halfSpan = w * (0.022f + fy * 0.052f);
                float rowY = uy * h;
                int gSize = (int)MathF.Round(Godot.Mathf.Lerp(10f, 15f, fy));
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
        const int dustCount = 24;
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

            float ux = 0.05f + (((i * 0.173f + MathF.Sin(_t * (0.22f + tier * 0.08f) + seed * 3.1f) * 0.024f) % 0.90f + 0.90f) % 0.90f);
            float uy = 0.78f - cycle * 0.68f;

            float actorCalm = (uy > 0.44f && uy < 0.74f && ux > 0.22f && ux < 0.78f) ? 0.60f : 1.0f;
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

    public int RiderCount => 72;

    public void SyncState(float timeSeconds, float waveProgress, Vector2 originUv, bool entering, Vector2 hostSize)
    {
        _t = timeSeconds;
        _waveProgress = Godot.Mathf.Clamp(waveProgress, 0f, 1f);
        _originUv = originUv;
        _entering = entering;
        if (Size != hostSize)
            Size = hostSize;
        _glyphRamp ??= NAsciiTheatreStage.LoadGlyphRamp();
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Size.X < 100f || Size.Y < 100f)
            return;

        float wp = _waveProgress;
        float env = Godot.Mathf.SmoothStep(0.0f, 0.07f, wp) * (1.0f - Godot.Mathf.SmoothStep(0.86f, 1.0f, wp));
        if (env <= 0.01f)
            return;

        float wpLive = Godot.Mathf.Lerp(wp, MathF.Floor(wp * 24f) / 24f, 0.34f);
        float maxDx = MathF.Max(_originUv.X, 1.0f - _originUv.X) * 2.133333f;
        float maxDy = MathF.Max(_originUv.Y, 1.0f - _originUv.Y);
        float maxFront = MathF.Sqrt(maxDx * maxDx + maxDy * maxDy) + 0.24f;
        float baseFront = wpLive * maxFront;

        float qt16 = MathF.Floor(_t * 16f) / 16f;
        int step16 = (int)MathF.Floor(_t * 16f);

        Font? font = NAsciiTheatreStage.GetMonoFont();
        if (!ReferenceEquals(_resolvedFont, font) || _leadGlyphs == null || _tokenGlyphs == null || _wakeGlyphs == null)
        {
            _resolvedFont = font;
            _leadGlyphs = NAsciiTheatreStage.ResolveSafeGlyphTable(font, LeadGlyphPairs);
            _tokenGlyphs = NAsciiTheatreStage.ResolveSafeGlyphTable(font, TokenPairs);
            _wakeGlyphs = NAsciiTheatreStage.ResolveSafeGlyphTable(font, WakeGlyphPairs);
        }

        float dirSign = _entering ? 1.0f : -1.0f;

        // 3-band sparkling typographic compilation curtain (26 lead + 24 mid hex opcodes + 22 wake = 72 riders!)
        DrawBand(
            font, _wakeGlyphs, count: 22, seedOffset: 103,
            baseFront, dirSign, minRadOff: -0.078f, maxRadOff: -0.022f,
            minFontSize: 12, maxFontSize: 16, baseAlpha: 0.72f, bloomStrength: 0.28f,
            bandKind: 2, env, qt16, step16);

        DrawBand(
            font, _tokenGlyphs, count: 24, seedOffset: 47,
            baseFront, dirSign, minRadOff: -0.024f, maxRadOff: 0.008f,
            minFontSize: 14, maxFontSize: 18, baseAlpha: 0.92f, bloomStrength: 0.40f,
            bandKind: 1, env, qt16, step16);

        DrawBand(
            font, _leadGlyphs, count: 26, seedOffset: 11,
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
