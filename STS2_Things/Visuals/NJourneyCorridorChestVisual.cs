using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using STS2_Things.Audio;

namespace STS2_Things.Visuals;

/// <summary>
/// Pure-presentation visual &amp; opening choreography controller for Act 3 Journey
/// Corridor Line's exclusive square treasure chest: 《馆藏星盘画匣》 (Corridor Reliquary Astrolabe Coffer).
/// Attached as a child of native <c>NTreasureButton</c> (%Chest) so native focus,
/// hitbox, hotkey, gold coins, singleplayer relic, and multiplayer shared relic voting
/// stay 100% untouched. Zero run-RNG usage; zero per-frame allocations inside <c>_Draw</c>.
/// </summary>
public partial class NJourneyCorridorChestVisual : Node2D, IJourneyTreasureChestVisual
{
    public const string NodeName = "JourneyCorridorChestVisual";
    public const string AssetDir = "res://images/rooms/journey_corridor_treasure/";
    public const string ShaderPath = "res://shaders/vfx/journey_corridor_chest.gdshader";

    // Texture-space landmarks matching tools/JourneyTreasureBuilder/build_corridor_chest_assets.py (1218x804)
    private const float CofferScale = 0.94f;
    private const float PoolScale = CofferScale; // exact 1:1 co-registration with 3D floor-plane homography

    // NTreasureButton (%Chest) on 1920x1080 sits at screen (602, 367)..(1402, 867).
    // Screen center (960, 540) == local (358, 173); GoldExplosionCollider y=842 == local y=475.
    // TexCenterBottom.X = 587.0f centers coffer_closed [170..1005] squarely on screen X = 960;
    // TexCenterBottom.Y = 653.4f places B_FR (y=723.0) right on GoldExplosionCollider y=844.
    private static readonly Vector2 BaseAnchorLocal = new(358f, 412f);
    private static readonly Vector2 TexCenterBottom = new(587.0f, 653.4f);
    // Exact co-registered pool center (601.5, 628.5 in 1218x804 coords) mapped onto local frame:
    private static readonly Vector2 PoolCenterLocal = BaseAnchorLocal + (new Vector2(601.5f, 628.5f) - TexCenterBottom) * CofferScale;

    private static readonly Vector2 TexPfl = new(195.0f, 420.7f);
    private static readonly Vector2 TexPfr = new(772.5f, 514.5f);
    private static readonly Vector2 TexPrr = new(984.0f, 420.1f);
    private static readonly Vector2 TexPrl = new(477.1f, 362.3f);
    private static readonly Vector2 TexHingeMid = new(730.5f, 391.2f);
    private const float HingeAngleRad = 0.11358f; // exact rear hinge axis slope P_RL -> P_RR (+6.51 deg)

    // Front Sun-and-Moon sculpted bronze astrolabe lock dial (fits snugly inside outer bronze medallion collar)
    private static readonly Vector2 TexDialCenter = new(457.5f, 526.0f);
    private static readonly Vector2 DialTexPivot = new(109.0f, 109.5f);
    private static readonly Vector2 DialAxisX = new Vector2(55.35f, 9.71f).Normalized() * (46.5f / 104.5f);
    private static readonly Vector2 DialAxisY = new Vector2(-0.52f, 44.38f).Normalized() * (46.5f / 104.5f);

    // Opening choreography timeline (seconds) — distinct horological unlock + heavy flat-slab lift rhythm
    private const float SpinEnd = 0.145f;      // Beat 1: dial spins + concentric gilded rune ring + solid squash
    private const float CrackEnd = 0.235f;     // Beat 2: heavy flat limestone cornice cracks open with prism gleam
    private const float FlipMid = 0.295f;      // Exact closed -> 3D flat-slab open lid handoff
    private const float LidPeak = 0.415f;      // Beat 3: overshoot peak revealing midnight-indigo starry velvet
    private const float BurstFadeEnd = 1.52f;  // Beat 4: twilight mist, prism stars & settled gallery keepsakes

    // Fixed preallocated particle pools (zero GC in _Process / _Draw)
    private const int DustCount = 22;
    private const int MistCount = 8;
    private const int CloudPuffCount = 14;
    private const int StarSparkCount = 32;
    private const int KeepsakeCount = 9;

    private struct DustMote
    {
        public Vector2 BasePos;
        public float SpeedY;
        public float DriftAmp;
        public float Phase;
        public float Size;
        public float Alpha;
        public int PaletteKind; // 0 = champagne gold, 1 = rose-gold, 2 = twilight starlight
    }

    private struct MistWisp
    {
        public Vector2 BasePos;
        public float SpeedX;
        public float Width;
        public float Height;
        public float Phase;
        public float Alpha;
        public bool RoseTint;
    }

    private struct CloudPuff
    {
        public Vector2 StartPos;
        public Vector2 Vel;
        public float Delay;
        public float Life;
        public float BaseRadius;
        public float GrowRate;
        public float Rot;
        public float RotSpeed;
        public float PeakAlpha;
        public int TintKind; // 0 = warm twilight pearl, 1 = dusty rose-violet, 2 = starlight sapphire
    }

    private struct CelestialSpark
    {
        public Vector2 StartPos;
        public Vector2 Vel;
        public float Gravity;
        public float Delay;
        public float Life;
        public float Size;
        public float Spin;
        public bool IsDialTick;
        public bool IsStar;
        public int ColorKind; // 0 = champagne gold, 1 = rose quartz, 2 = sapphire ice
    }

    private struct GalleryKeepsake
    {
        public int Kind; // 0 = amber leaded prism, 1 = sapphire rose pane, 2 = silk-tasseled gallery bookmark
        public Vector2 StartPos;
        public Vector2 Vel;
        public float Gravity;
        public float Delay;
        public float FlutterFreq;
        public float FlutterAmp;
        public float TumbleSpeed;
        public float TumblePhase;
        public float BaseRot;
        public float RotSpeed;
        public float Scale;
        public bool SettlesOnFloor;
        public Vector2 FloorPos;
        public float FloorRot;
        public Vector2 FloorAxisX; // unit floor tangent along front cornice (VP_L)
        public Vector2 FloorAxisZ; // foreshortened floor tangent toward camera (-VP_R)
        public float SettleTime;
    }

    private readonly DustMote[] _dust = new DustMote[DustCount];
    private readonly MistWisp[] _mist = new MistWisp[MistCount];
    private readonly CloudPuff[] _clouds = new CloudPuff[CloudPuffCount];
    private readonly CelestialSpark[] _sparks = new CelestialSpark[StarSparkCount];
    private readonly GalleryKeepsake[] _keepsakes = new GalleryKeepsake[KeepsakeCount];

    // Cached runtime textures
    private Texture2D? _texPool;
    private Texture2D? _texClosed;
    private Texture2D? _texStroke;
    private Texture2D? _texBase;
    private Texture2D? _texCavity;
    private Texture2D? _texLidClosed;
    private Texture2D? _texLidOpen;
    private Texture2D? _texShine;
    private Texture2D? _texDial;
    private readonly Texture2D?[] _texKeepsakeKinds = new Texture2D?[3];
    private GradientTexture2D? _softGlowTex;
    private GradientTexture2D? _softMistTex;

    private static GradientTexture2D? _sharedGlowTex;
    private static GradientTexture2D? _sharedMistTex;
    private static Shader? _sharedCorridorShader;

    private static readonly StringName ParamGlintPos = new("glint_pos");
    private static readonly StringName ParamGlintWidth = new("glint_width");
    private static readonly StringName ParamGlintStrength = new("glint_strength");
    private static readonly StringName ParamGlassPulse = new("glass_pulse");
    private static readonly StringName ParamHoverWarmth = new("hover_warmth");
    private static readonly StringName ParamHitFlash = new("hit_flash");

    // Child scene tree nodes
    private Node2D? _bodyPivot;
    private Sprite2D? _poolSprite;
    private Sprite2D? _strokeSprite;
    private Sprite2D? _closedSprite;
    private Node2D? _lidOpenHingePivot;
    private Sprite2D? _lidOpenSprite;
    private Sprite2D? _cavitySprite;
    private Sprite2D? _shineSprite;
    private Sprite2D? _baseSprite;
    private Node2D? _dialLayer;
    private Node2D? _lidClosedHingePivot;
    private Sprite2D? _lidClosedSprite;
    private Node2D? _seamGlowLayer;
    private Node2D? _shadowLayer;
    private Node2D? _vfxFrontLayer;
    private ShaderMaterial? _cofferMat;

    private float _lastGlintPos = float.NaN;
    private float _lastGlintStrength = float.NaN;
    private float _lastGlassPulse = float.NaN;
    private float _lastHoverWarmth = float.NaN;
    private float _lastHitFlash = float.NaN;
    private bool _seamGlowHadContent;
    private float _shadowRedrawAccum;
    private float _vfxRedrawAccum;

    // Reusable vector buffers for _Draw polygons (zero GC)
    private readonly Vector2[] _rayPts = new Vector2[6];
    private readonly Vector2[] _diamondPts = new Vector2[4];

    // Runtime state
    private float _time;
    private bool _isHovered;
    private float _hoverBlend;
    private bool _isOpened;
    private float _openTime;
    private bool _isDimmed;
    private float _dimBlend;
    private float _dimDelay;
    private bool _shakeFired;
    private bool _sfxEnabled = true;

    // Antique-bronze gallery lantern sweep state
    private float _glintTimer = 1.4f;
    private float _glintPos = -1.2f;

    // Sun-and-Moon front astrolabe lock dial rotation (radians, in front-face local 3D plane)
    private float _dialAngle;
    private float _dialSpinStartAngle;
    private float _dialGlow;

    // Deterministic visual seed (never touches run RNG)
    private ulong _visualHash = 0xC0441D04UL;
    private int _actFloor = 7;

    public bool IsOpened => _isOpened;
    public bool IsHovered => _isHovered;
    public bool IsDimmed => _isDimmed;
    public float OpenElapsed => _openTime;
    public float DialAngleDeg => _dialAngle * (180f / Mathf.Pi);
    public bool HasAllTexturesLoaded =>
        _texPool != null && _texClosed != null && _texStroke != null && _texBase != null
        && _texCavity != null && _texLidClosed != null && _texLidOpen != null
        && _texShine != null && _texDial != null
        && _texKeepsakeKinds[0] != null && _texKeepsakeKinds[1] != null && _texKeepsakeKinds[2] != null;

    public static readonly string[] RequiredTexturePaths =
    [
        AssetDir + "corridor_floor_pool.png",
        AssetDir + "coffer_closed.png",
        AssetDir + "coffer_stroke.png",
        AssetDir + "coffer_base.png",
        AssetDir + "coffer_interior_cavity.png",
        AssetDir + "coffer_lid_closed.png",
        AssetDir + "coffer_lid_open.png",
        AssetDir + "coffer_shine.png",
        AssetDir + "astrolabe_dial.png",
        AssetDir + "prop_amber_prism.png",
        AssetDir + "prop_sapphire_pane.png",
        AssetDir + "prop_gallery_bookmark.png",
    ];

    public void ConfigureDeterminism(ulong seedHash, int actFloor, bool enableSfx = true)
    {
        _visualHash = seedHash == 0 ? 0xC0441D04UL : seedHash;
        _actFloor = Math.Max(1, actFloor);
        _sfxEnabled = enableSfx;
        InitParticlePools();
        _dialLayer?.QueueRedraw();
    }

    public override void _Ready()
    {
        Name = NodeName;
        ZIndex = 0;
        LoadTextures();
        InitParticlePools();
        BuildNodeHierarchy();
        ApplyVisualState();
    }

    public override void _Process(double delta)
    {
        Step((float)Math.Clamp(delta, 0.0, 0.05));
    }

    /// <summary>
    /// Advances animation state deterministically by <paramref name="dt"/> seconds.
    /// Used both by <see cref="_Process"/> and headless Vulkan probes.
    /// </summary>
    public void Step(float dt)
    {
        _time += dt;

        // Smooth hover blend
        float targetHover = (_isHovered && !_isOpened) ? 1f : 0f;
        float hoverRate = targetHover > _hoverBlend ? 11.0f : 8.0f;
        _hoverBlend = Mathf.MoveToward(_hoverBlend, targetHover, hoverRate * dt);

        // Smooth dim blend (vanilla AnimOut dims to halfTransparentWhite over ~0.40s; AnimIn restores in 0.30s)
        if (_isDimmed)
        {
            if (_dimDelay > 0f)
                _dimDelay = Math.Max(0f, _dimDelay - dt);
            else
                _dimBlend = Mathf.MoveToward(_dimBlend, 1f, dt / 0.40f);
        }
        else
        {
            _dimDelay = 0f;
            _dimBlend = Mathf.MoveToward(_dimBlend, 0f, dt / 0.30f);
        }

        // Periodic antique-bronze diagonal lantern sheen sweep
        if (_glintPos > -1.0f && _glintPos < 2.2f)
        {
            _glintPos += dt * (_isHovered ? 1.75f : 1.05f);
        }
        else
        {
            _glintTimer -= dt;
            if (_glintTimer <= 0f)
            {
                _glintPos = -0.35f;
                _glintTimer = _isOpened ? 6.6f : 5.2f;
            }
        }

        // Horological Sun-and-Moon astrolabe dial rotation & opening timeline
        if (!_isOpened)
        {
            // Subtle idle breath + tactile +24 deg detent click on hover
            float hoverEase = 1f - MathF.Pow(1f - _hoverBlend, 3f);
            float targetDial = hoverEase * Mathf.DegToRad(24.0f) + 0.012f * Mathf.Sin(_time * 1.25f);
            _dialAngle = Mathf.Lerp(_dialAngle, targetDial, MathF.Min(1f, dt * 15f));
            _dialGlow = hoverEase * (0.58f + 0.14f * Mathf.Sin(_time * 3.8f));
        }
        else
        {
            float prev = _openTime;
            _openTime += dt;

            // Fire subtle heavy stone/bronze unlatch shake as flat cornice cracks open
            if (!_shakeFired && _openTime >= SpinEnd + 0.015f)
            {
                _shakeFired = true;
                if (_sfxEnabled)
                {
                    try
                    {
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                    }
                    catch (InvalidOperationException)
                    {
                        // Safe in standalone scenes where NGame is absent
                    }
                }
            }

            if (prev < CrackEnd && _openTime >= CrackEnd)
            {
                _glintPos = -0.22f;
            }

            // Dial accelerates across Beat 1 (0 -> SpinEnd) to +156 deg with slight horological overshoot & lock click!
            float targetUnlocked = Mathf.DegToRad(156.0f);
            if (_openTime <= SpinEnd)
            {
                float p = _openTime / SpinEnd;
                float spinEase = p < 0.5f
                    ? 2f * p * p
                    : 1f - MathF.Pow(-2f * p + 2f, 2f) * 0.5f;
                _dialAngle = Mathf.Lerp(_dialSpinStartAngle, targetUnlocked + Mathf.DegToRad(8.0f), spinEase);
                _dialGlow = MathF.Sin(p * Mathf.Pi * 0.5f);
            }
            else
            {
                float post = _openTime - SpinEnd;
                float detentEnv = MathF.Exp(-post * 18.0f);
                _dialAngle = targetUnlocked + Mathf.DegToRad(8.0f) * detentEnv * MathF.Cos(post * 32.0f);
                _dialGlow = MathF.Max(0f, 1f - post / 0.34f);
            }
        }

        ApplyVisualState(forceRedrawLayers: false, stepDt: dt);
    }

    public void SetHovered(bool hovered)
    {
        if (_isOpened)
            hovered = false;

        bool rising = !_isHovered && hovered;
        _isHovered = hovered;
        if (rising)
        {
            _glintPos = -0.24f;
            if (_sfxEnabled)
                ThingsSfx.PlayUi(ThingsSfx.CorridorChestHover, volumeDb: 2.0f);
        }
    }

    public void PlayOpenSequence(bool playSfx = true)
    {
        if (_isOpened)
            return;

        _isOpened = true;
        _isHovered = false;
        _openTime = 0f;
        _shakeFired = false;
        _dialSpinStartAngle = _dialAngle;

        if (playSfx && _sfxEnabled)
            ThingsSfx.PlayUi(ThingsSfx.CorridorChestOpen, volumeDb: 4.5f);
    }

    public void SetDimmed(bool dimmed)
    {
        _isDimmed = dimmed;
        if (dimmed)
        {
            // Keep brief horological unlock pop bright before gently yielding focus to floating relics
            _dimDelay = _isOpened && _openTime < 0.24f ? (0.24f - _openTime) : 0f;
        }
        else
        {
            _dimDelay = 0f;
        }
    }

    public void ResetToClosed()
    {
        _isOpened = false;
        _isHovered = false;
        _hoverBlend = 0f;
        _openTime = 0f;
        _isDimmed = false;
        _dimBlend = 0f;
        _dimDelay = 0f;
        _shakeFired = false;
        _dialAngle = 0f;
        _dialSpinStartAngle = 0f;
        _dialGlow = 0f;
        ApplyVisualState();
    }

    /// <summary>
    /// Deterministic snapshot setter used by automated native Vulkan probes.
    /// </summary>
    public void SetStateForProbe(float idleTime, bool hovered, bool opened, float openElapsed, bool dimmed, float dimBlendOverride = -1f)
    {
        ResetToClosed();
        _sfxEnabled = false;
        _time = Math.Max(0f, idleTime);
        _isHovered = hovered && !opened;
        _hoverBlend = _isHovered ? 1f : 0f;
        _glintPos = hovered ? 0.56f : (opened ? -1.1f : 0.44f);

        if (opened)
        {
            _dialAngle = Mathf.DegToRad(24.0f);
            PlayOpenSequence(playSfx: false);
            const float stepDt = 1f / 120f;
            float target = Math.Max(0f, openElapsed);
            int steps = (int)MathF.Ceiling(target / stepDt);
            float actualDt = steps > 0 ? target / steps : 0f;
            for (int i = 0; i < steps; i++)
                Step(actualDt);
        }
        else
        {
            _dialAngle = _isHovered ? Mathf.DegToRad(24.0f) : 0.012f * Mathf.Sin(_time * 1.25f);
            _dialGlow = _isHovered ? 0.65f : 0f;
        }

        _isDimmed = dimmed;
        _dimDelay = 0f;
        _dimBlend = dimBlendOverride >= 0f ? Mathf.Clamp(dimBlendOverride, 0f, 1f) : (dimmed ? 1f : 0f);
        ApplyVisualState();
    }

    private void LoadTextures()
    {
        _texPool = LoadTex("corridor_floor_pool.png");
        _texClosed = LoadTex("coffer_closed.png");
        _texStroke = LoadTex("coffer_stroke.png");
        _texBase = LoadTex("coffer_base.png");
        _texCavity = LoadTex("coffer_interior_cavity.png");
        _texLidClosed = LoadTex("coffer_lid_closed.png");
        _texLidOpen = LoadTex("coffer_lid_open.png");
        _texShine = LoadTex("coffer_shine.png");
        _texDial = LoadTex("astrolabe_dial.png");
        _texKeepsakeKinds[0] = LoadTex("prop_amber_prism.png");
        _texKeepsakeKinds[1] = LoadTex("prop_sapphire_pane.png");
        _texKeepsakeKinds[2] = LoadTex("prop_gallery_bookmark.png");

        // Smooth Gaussian-like radial texture for feather-soft contact shadows, stained-glass floor glow,
        // dial halo, twilight cloud-sea wisps, and zero-hard-edge mouth flashes.
        if (_sharedGlowTex == null || !GodotObject.IsInstanceValid(_sharedGlowTex))
        {
            var glowGrad = new Gradient();
            glowGrad.SetOffsets([0.0f, 0.25f, 0.55f, 0.82f, 1.0f]);
            glowGrad.SetColors([
                new Color(1f, 1f, 1f, 1.0f),
                new Color(1f, 1f, 1f, 0.68f),
                new Color(1f, 1f, 1f, 0.28f),
                new Color(1f, 1f, 1f, 0.06f),
                new Color(1f, 1f, 1f, 0.0f),
            ]);
            _sharedGlowTex = new GradientTexture2D
            {
                Gradient = glowGrad,
                Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(0.5f, 0.5f),
                FillTo = new Vector2(1.0f, 0.5f),
                Width = 128,
                Height = 128,
            };
        }
        _softGlowTex = _sharedGlowTex;

        if (_sharedMistTex == null || !GodotObject.IsInstanceValid(_sharedMistTex))
        {
            var mistGrad = new Gradient();
            mistGrad.SetOffsets([0.0f, 0.42f, 0.74f, 1.0f]);
            mistGrad.SetColors([
                new Color(1f, 1f, 1f, 0.92f),
                new Color(1f, 1f, 1f, 0.68f),
                new Color(1f, 1f, 1f, 0.22f),
                new Color(1f, 1f, 1f, 0.0f),
            ]);
            _sharedMistTex = new GradientTexture2D
            {
                Gradient = mistGrad,
                Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(0.5f, 0.5f),
                FillTo = new Vector2(1.0f, 0.5f),
                Width = 96,
                Height = 96,
            };
        }
        _softMistTex = _sharedMistTex;

        if ((_sharedCorridorShader == null || !GodotObject.IsInstanceValid(_sharedCorridorShader)) && ResourceLoader.Exists(ShaderPath))
        {
            _sharedCorridorShader = ResourceLoader.Load<Shader>(ShaderPath, null, ResourceLoader.CacheMode.Reuse);
            if (_sharedCorridorShader == null || !GodotObject.IsInstanceValid(_sharedCorridorShader))
                _sharedCorridorShader = ResourceLoader.Load<Shader>(ShaderPath, null, ResourceLoader.CacheMode.Ignore);
        }
        if (_sharedCorridorShader != null && GodotObject.IsInstanceValid(_sharedCorridorShader))
        {
            _cofferMat = new ShaderMaterial { Shader = _sharedCorridorShader };
            _cofferMat.SetShaderParameter(ParamGlintPos, -1.2f);
            _cofferMat.SetShaderParameter(ParamGlintWidth, 0.085f);
            _cofferMat.SetShaderParameter(ParamGlintStrength, 0.54f);
            _cofferMat.SetShaderParameter(ParamGlassPulse, 0.25f);
            _cofferMat.SetShaderParameter(ParamHoverWarmth, 0.0f);
            _cofferMat.SetShaderParameter(ParamHitFlash, 0.0f);
            _lastGlintPos = -1.2f;
            _lastGlintStrength = 0.54f;
            _lastGlassPulse = 0.25f;
            _lastHoverWarmth = 0.0f;
            _lastHitFlash = 0.0f;
        }
    }

    private static Texture2D? LoadTex(string filename)
    {
        string path = AssetDir + filename;
        if (!ResourceLoader.Exists(path))
            return null;

        Texture2D? loaded = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        if (loaded == null || !GodotObject.IsInstanceValid(loaded))
            loaded = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Ignore);

        return loaded != null && GodotObject.IsInstanceValid(loaded) ? loaded : null;
    }

    private void BuildNodeHierarchy()
    {
        // 1. Weathered Corridor blue-slate flagstones with stained-glass projection over #000000 void
        _poolSprite = new Sprite2D
        {
            Name = "CorridorFloorPool",
            Texture = _texPool,
            Centered = true,
            Position = PoolCenterLocal,
            Scale = new Vector2(PoolScale, PoolScale),
        };
        AddChild(_poolSprite);

        // 2. Dynamic ground contact shadow + twilight stained-glass lantern glow + cloud-sea wisps
        _shadowLayer = new DrawProxyNode(DrawGroundLayer) { Name = "GroundShadowAndMist" };
        AddChild(_shadowLayer);

        // 3. Body pivot anchored at lower front base center (for crisp stone-weight squash & stretch)
        _bodyPivot = new Node2D
        {
            Name = "CofferBodyPivot",
            Position = BaseAnchorLocal,
            Scale = new Vector2(CofferScale, CofferScale),
        };
        AddChild(_bodyPivot);

        Vector2 unifiedOffset = -TexCenterBottom;

        // 3a. Pure white die-cut hover silhouette stroke (closed coffer ONLY, matching vanilla act3_stroke)
        _strokeSprite = new Sprite2D
        {
            Name = "HoverStroke",
            Texture = _texStroke,
            Centered = false,
            Position = unifiedOffset,
            Modulate = new Color(1f, 1f, 1f, 0f),
            Visible = false,
        };
        _bodyPivot.AddChild(_strokeSprite);

        // 3b. Intact closed square limestone & bronze reliquary coffer
        _closedSprite = new Sprite2D
        {
            Name = "CofferClosed",
            Texture = _texClosed,
            Centered = false,
            Position = unifiedOffset,
            Material = _cofferMat,
        };
        _bodyPivot.AddChild(_closedSprite);

        // 3c. Flipped-open 3D flat stepped slab lid (midnight-indigo starry astrolabe velvet) locked on sloped hinge axis
        _lidOpenHingePivot = new Node2D
        {
            Name = "CofferLidOpenHingePivot",
            Position = TexHingeMid + unifiedOffset,
            Rotation = HingeAngleRad,
            Visible = false,
        };
        _bodyPivot.AddChild(_lidOpenHingePivot);

        _lidOpenSprite = new Sprite2D
        {
            Name = "CofferLidOpen",
            Texture = _texLidOpen,
            Centered = false,
            Rotation = -HingeAngleRad,
            Offset = -TexHingeMid,
            Material = _cofferMat,
        };
        _lidOpenHingePivot.AddChild(_lidOpenSprite);

        // 3d. Recessed 2-wall midnight-indigo quilted velvet square interior trough
        _cavitySprite = new Sprite2D
        {
            Name = "CofferInteriorCavity",
            Texture = _texCavity,
            Centered = false,
            Position = unifiedOffset,
            Visible = false,
        };
        _bodyPivot.AddChild(_cavitySprite);

        // 3e. Champagne-starlight & rose/sapphire prism treasure shine pouring upward from square mouth
        var shineMat = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _shineSprite = new Sprite2D
        {
            Name = "CofferShine",
            Texture = _texShine,
            Centered = false,
            Position = new Vector2(606f, 446f) + unifiedOffset,
            Offset = new Vector2(-520f, -622f),
            Material = shineMat,
            Modulate = new Color(1f, 0.94f, 0.82f, 0f),
            Visible = false,
        };
        _bodyPivot.AddChild(_shineSprite);

        // 3f. Pixel-locked lower square stone-and-walnut box (stained-glass lancets + recessed dial bezel)
        _baseSprite = new Sprite2D
        {
            Name = "CofferBase",
            Texture = _texBase,
            Centered = false,
            Position = unifiedOffset,
            Material = _cofferMat,
            Visible = false,
        };
        _bodyPivot.AddChild(_baseSprite);

        // 3g. Spinning 3D front-face perspective bronze Sun-and-Moon astrolabe dial + expanding gilded rune ring
        _dialLayer = new DrawProxyNode(DrawAstrolabeDial)
        {
            Name = "AstrolabeDialLayer",
            Position = unifiedOffset,
        };
        _bodyPivot.AddChild(_dialLayer);

        // 3h. Closed flat stepped stone lid anchored on the EXACT same sloped rear hinge axis P_RL -> P_RR
        _lidClosedHingePivot = new Node2D
        {
            Name = "CofferLidClosedHingePivot",
            Position = TexHingeMid + unifiedOffset,
            Rotation = HingeAngleRad,
            Visible = false,
        };
        _bodyPivot.AddChild(_lidClosedHingePivot);

        _lidClosedSprite = new Sprite2D
        {
            Name = "CofferLidClosed",
            Texture = _texLidClosed,
            Centered = false,
            Rotation = -HingeAngleRad,
            Offset = -TexHingeMid,
            Material = _cofferMat,
        };
        _lidClosedHingePivot.AddChild(_lidClosedSprite);

        // 3i. Champagne-gold + rose/sapphire stained-glass seam peek glow & mouth flash across FlipMid
        _seamGlowLayer = new DrawProxyNode(DrawSeamGlow)
        {
            Name = "SeamGlow",
            Position = unifiedOffset,
        };
        _bodyPivot.AddChild(_seamGlowLayer);

        // 4. Foreground atmospheric VFX: stained-glass prism rays, gilded celestial arc, twilight cloud-sea mist,
        //    4-point celestial stars, fluttering & floor-settled gallery keepsakes, and warm dust motes.
        _vfxFrontLayer = new DrawProxyNode(DrawForegroundVfx) { Name = "ForegroundVfx" };
        AddChild(_vfxFrontLayer);
    }

    private void InitParticlePools()
    {
        ulong s = _visualHash;

        // Soft drifting twilight gallery dust & starlight motes
        for (int i = 0; i < DustCount; i++)
        {
            float r = NextFloat(ref s);
            _dust[i] = new DustMote
            {
                BasePos = new Vector2(
                    Mathf.Lerp(-120f, 840f, NextFloat(ref s)),
                    Mathf.Lerp(-40f, 520f, NextFloat(ref s))),
                SpeedY = Mathf.Lerp(8f, 21f, NextFloat(ref s)),
                DriftAmp = Mathf.Lerp(10f, 26f, NextFloat(ref s)),
                Phase = NextFloat(ref s) * Mathf.Tau,
                Size = Mathf.Lerp(1.5f, 3.6f, NextFloat(ref s)),
                Alpha = Mathf.Lerp(0.18f, 0.46f, NextFloat(ref s)),
                PaletteKind = r < 0.56f ? 0 : (r < 0.78f ? 1 : 2),
            };
        }

        // Subtle twilight cloud-sea mist wisps hugging the blue-slate flagstones
        for (int i = 0; i < MistCount; i++)
        {
            _mist[i] = new MistWisp
            {
                BasePos = new Vector2(
                    Mathf.Lerp(-140f, 860f, NextFloat(ref s)),
                    Mathf.Lerp(408f, 525f, NextFloat(ref s))),
                SpeedX = Mathf.Lerp(6f, 15f, NextFloat(ref s)),
                Width = Mathf.Lerp(130f, 240f, NextFloat(ref s)),
                Height = Mathf.Lerp(22f, 44f, NextFloat(ref s)),
                Phase = NextFloat(ref s) * Mathf.Tau,
                Alpha = Mathf.Lerp(0.032f, 0.068f, NextFloat(ref s)),
                RoseTint = (i % 3) == 0,
            };
        }

        // Luminous twilight cloud-sea mist puffs billowing out when the flat lid lifts
        Vector2 mouth = TexToLocal(new Vector2(605f, 428f));
        for (int i = 0; i < CloudPuffCount; i++)
        {
            float spread = Mathf.Lerp(-250f, 250f, (i + NextFloat(ref s) * 0.65f) / CloudPuffCount);
            _clouds[i] = new CloudPuff
            {
                StartPos = mouth + new Vector2(spread * 0.76f, spread * 0.09f + Mathf.Lerp(-12f, 14f, NextFloat(ref s))),
                Vel = new Vector2(spread * Mathf.Lerp(0.42f, 0.88f, NextFloat(ref s)), -Mathf.Lerp(85f, 195f, NextFloat(ref s))),
                Delay = CrackEnd + Mathf.Lerp(-0.02f, 0.14f, NextFloat(ref s)),
                Life = Mathf.Lerp(0.62f, 1.12f, NextFloat(ref s)),
                BaseRadius = Mathf.Lerp(18f, 36f, NextFloat(ref s)),
                GrowRate = Mathf.Lerp(1.60f, 2.45f, NextFloat(ref s)),
                Rot = NextFloat(ref s) * Mathf.Tau,
                RotSpeed = Mathf.Lerp(-0.9f, 0.9f, NextFloat(ref s)),
                PeakAlpha = Mathf.Lerp(0.16f, 0.30f, NextFloat(ref s)),
                TintKind = i % 3,
            };
        }

        // Horological dial-unlock sparks (first 10) + twinkling 4-point celestial stars & prism motes (remaining 22)
        Vector2 dialLocal = TexToLocal(TexDialCenter);
        for (int i = 0; i < StarSparkCount; i++)
        {
            if (i < 10)
            {
                float ang = (i / 10f) * Mathf.Tau + NextFloat(ref s) * 0.35f;
                float spd = Mathf.Lerp(115f, 230f, NextFloat(ref s));
                Vector2 rimOffset = new(Mathf.Cos(ang) * 34f, Mathf.Sin(ang) * 34f);
                _sparks[i] = new CelestialSpark
                {
                    StartPos = dialLocal + rimOffset,
                    Vel = new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd - 35f),
                    Gravity = 310f,
                    Delay = 0.035f + i * 0.010f,
                    Life = Mathf.Lerp(0.24f, 0.42f, NextFloat(ref s)),
                    Size = Mathf.Lerp(4.0f, 7.6f, NextFloat(ref s)),
                    Spin = Mathf.Lerp(-7f, 7f, NextFloat(ref s)),
                    IsDialTick = true,
                    IsStar = true,
                    ColorKind = 0,
                };
            }
            else
            {
                float fx = Mathf.Lerp(-265f, 265f, NextFloat(ref s));
                _sparks[i] = new CelestialSpark
                {
                    StartPos = mouth + new Vector2(fx, fx * 0.09f),
                    Vel = new Vector2(fx * Mathf.Lerp(0.50f, 1.28f, NextFloat(ref s)), -Mathf.Lerp(165f, 415f, NextFloat(ref s))),
                    Gravity = Mathf.Lerp(95f, 215f, NextFloat(ref s)),
                    Delay = CrackEnd + NextFloat(ref s) * 0.18f,
                    Life = Mathf.Lerp(0.58f, 1.22f, NextFloat(ref s)),
                    Size = Mathf.Lerp(4.4f, 12.0f, NextFloat(ref s)),
                    Spin = Mathf.Lerp(-3.5f, 3.5f, NextFloat(ref s)),
                    IsDialTick = false,
                    IsStar = (i % 3) != 0,
                    ColorKind = (i % 5) switch
                    {
                        0 or 1 or 2 => 0, // champagne gold
                        3 => 1,           // dusty stained-glass rose
                        _ => 2,           // sapphire twilight starlight
                    },
                };
            }
        }

        // Fluttering gallery keepsakes (3 hero tokens settle flat onto exact 3D Corridor flagstone ground plane!)
        // Exact tangent vectors from corridor_chest_layout.json FLOOR_PROPS (ux toward VP_L, -uz*0.55 toward camera)
        Vector2[] floorSpots =
        [
            TexToLocal(new Vector2(182f, 646f)), // front-left flagstone (amber leaded glass prism)
            TexToLocal(new Vector2(512f, 722f)), // front-right flagstone (sapphire gothic rose pane)
            TexToLocal(new Vector2(314f, 686f)), // front-center flagstone (ivory/rose silk-tasseled bookmark)
        ];
        Vector2[] floorAxisX =
        [
            new(0.9629f, 0.2700f),
            new(0.9641f, 0.2656f),
            new(0.9618f, 0.2739f),
        ];
        Vector2[] floorAxisZ =
        [
            new(-0.5201f, 0.1788f),
            new(-0.4916f, 0.2467f),
            new(-0.5097f, 0.2067f),
        ];
        float[] floorRots = [-0.34f, 0.22f, 0.44f];

        for (int i = 0; i < KeepsakeCount; i++)
        {
            bool settles = i < 3;
            int kind = i % 3;
            float sideBias = settles
                ? (i == 0 ? -198f : (i == 1 ? 155f : -82f))
                : Mathf.Lerp(-305f, 310f, (i - 3 + 0.35f) / (KeepsakeCount - 3f));

            // Keep tall bookmark (140x280) proportional to compact stained-glass shards (180x220 / 170x220)
            float baseScale = kind == 2
                ? (settles ? 0.285f : Mathf.Lerp(0.22f, 0.29f, NextFloat(ref s)))
                : (settles ? 0.305f : Mathf.Lerp(0.24f, 0.32f, NextFloat(ref s)));

            _keepsakes[i] = new GalleryKeepsake
            {
                Kind = kind,
                StartPos = mouth + new Vector2(sideBias * 0.48f, Mathf.Lerp(-16f, 8f, NextFloat(ref s))),
                Vel = new Vector2(
                    sideBias * (settles ? 0.88f : Mathf.Lerp(1.00f, 1.48f, NextFloat(ref s))),
                    -Mathf.Lerp(settles ? 300f : 255f, settles ? 410f : 480f, NextFloat(ref s))),
                Gravity = settles ? 405f : 275f,
                Delay = CrackEnd + 0.025f + i * 0.028f,
                FlutterFreq = Mathf.Lerp(4.4f, 7.0f, NextFloat(ref s)),
                FlutterAmp = Mathf.Lerp(16f, 30f, NextFloat(ref s)),
                TumbleSpeed = Mathf.Lerp(4.8f, 8.2f, NextFloat(ref s)),
                TumblePhase = NextFloat(ref s) * Mathf.Tau,
                BaseRot = Mathf.Lerp(-0.65f, 0.65f, NextFloat(ref s)),
                RotSpeed = Mathf.Lerp(-3.1f, 3.1f, NextFloat(ref s)),
                Scale = baseScale,
                SettlesOnFloor = settles,
                FloorPos = settles ? floorSpots[i] : Vector2.Zero,
                FloorRot = settles ? floorRots[i] : 0f,
                FloorAxisX = settles ? floorAxisX[i] : Vector2.Right,
                FloorAxisZ = settles ? floorAxisZ[i] : new Vector2(0f, 0.5f),
                SettleTime = settles ? (1.20f + i * 0.14f) : 1.40f,
            };
        }
    }

    private void ApplyVisualState(bool forceRedrawLayers = true, float stepDt = 0f)
    {
        if (_bodyPivot == null || _poolSprite == null || _strokeSprite == null || _closedSprite == null
            || _lidOpenHingePivot == null || _lidOpenSprite == null || _cavitySprite == null || _shineSprite == null
            || _baseSprite == null || _lidClosedHingePivot == null || _lidClosedSprite == null)
        {
            return;
        }

        // Smooth InOutSine RGB dim matching vanilla NTreasureButton.AnimOut (StsColors.halfTransparentWhite = 0.5).
        // Pure RGB attenuation (alpha = 1.0) over pure #000000 prevents layered child bleed-through!
        float dimEase = 0.5f - 0.5f * Mathf.Cos(_dimBlend * Mathf.Pi);
        float bodyLum = Mathf.Lerp(1.0f, 0.50f, dimEase);
        float poolLum = Mathf.Lerp(1.0f, 0.52f, dimEase);

        _poolSprite.Modulate = new Color(poolLum, poolLum, poolLum, 1f);
        _bodyPivot.Modulate = new Color(bodyLum, bodyLum, bodyLum, 1f);

        // Hover smooth lift (subtle museum-grade poise)
        float hoverEase = 1f - MathF.Pow(1f - _hoverBlend, 3f);
        float sx = 1f + hoverEase * 0.015f;
        float sy = 1f + hoverEase * 0.017f;
        float offsetX = 0f;
        float offsetY = -hoverEase * 2.2f;
        float hitFlash = 0f;

        if (!_isOpened)
        {
            _strokeSprite.Visible = _hoverBlend > 0.005f;
            _strokeSprite.Modulate = new Color(1f, 1f, 1f, hoverEase * 0.96f);
            _closedSprite.Visible = true;
            _baseSprite.Visible = false;
            _cavitySprite.Visible = false;
            _lidClosedHingePivot.Visible = false;
            _lidOpenHingePivot.Visible = false;
            _shineSprite.Visible = false;
        }
        else
        {
            _strokeSprite.Visible = false;
            float t = _openTime;

            if (t < SpinEnd)
            {
                // Beat 1: horological Sun-and-Moon dial spins to unlock + weighted stone compression
                float p = t / SpinEnd;
                float sq = Mathf.Sin(p * Mathf.Pi * 0.5f);
                sx = Mathf.Lerp(1f, 1.036f, sq);
                sy = Mathf.Lerp(1f, 0.942f, sq);
                if (p > 0.52f)
                    offsetX = Mathf.Sin(t * 155f) * 1.9f * ((p - 0.52f) / 0.48f);
                hitFlash = Mathf.Pow(p, 2.0f) * 0.24f;

                _closedSprite.Visible = true;
                _baseSprite.Visible = false;
                _cavitySprite.Visible = false;
                _lidClosedHingePivot.Visible = false;
                _lidOpenHingePivot.Visible = false;
                _shineSprite.Visible = false;
            }
            else if (t < FlipMid)
            {
                // Beat 2 + Beat 3a: flat stepped cornice cracks & lifts strictly off sloped rear hinge axis!
                float p = (t - SpinEnd) / (FlipMid - SpinEnd);
                float recoil = MathF.Min(1f, p * 1.45f);
                float recEase = 1f - MathF.Pow(1f - recoil, 3f);
                sx = Mathf.Lerp(1.036f, 0.980f, recEase);
                sy = Mathf.Lerp(0.942f, 1.026f, recEase);

                float crackPhase = p < 0.58f
                    ? (p / 0.58f) * 0.22f
                    : 0.22f + MathF.Pow((p - 0.58f) / 0.42f, 1.6f) * 0.78f;

                _closedSprite.Visible = false;
                _baseSprite.Visible = true;
                _cavitySprite.Visible = true;

                // Scaling strictly perpendicular to sloped hinge axis P_RL->P_RR keeps both hinge pins 0.00px locked!
                _lidClosedHingePivot.Visible = true;
                _lidClosedHingePivot.Scale = new Vector2(1f, Mathf.Lerp(1.0f, 0.14f, crackPhase));
                _lidClosedHingePivot.Rotation = HingeAngleRad + Mathf.Lerp(0f, -0.022f, crackPhase);
                _lidOpenHingePivot.Visible = false;

                float shineP = MathF.Max(0f, (p - 0.18f) / 0.82f);
                _shineSprite.Visible = shineP > 0.01f;
                _shineSprite.Scale = new Vector2(Mathf.Lerp(0.76f, 0.96f, shineP), Mathf.Lerp(0.18f, 0.74f, shineP));
                _shineSprite.Modulate = new Color(1f, 0.95f, 0.84f, shineP * 0.74f);

                hitFlash = p > 0.52f ? Mathf.Sin(((p - 0.52f) / 0.48f) * Mathf.Pi * 0.5f) * 0.52f : 0.14f * (1f - p);
            }
            else
            {
                // Beat 3b + Beat 4: 3D flat stepped limestone slab lid swings back on sloped hinge & settles with solid weight!
                float post = t - FlipMid;
                float unfoldDur = LidPeak - FlipMid;
                float lidScaleY;
                float lidRotDelta;
                if (post < unfoldDur)
                {
                    float u = post / unfoldDur;
                    float ue = 1f - MathF.Pow(1f - u, 2.35f);
                    lidScaleY = Mathf.Lerp(0.16f, 1.105f, ue);
                    lidRotDelta = Mathf.Lerp(0.026f, -0.014f, ue);
                }
                else
                {
                    float bt = post - unfoldDur;
                    float env = MathF.Exp(-bt * 7.4f);
                    lidScaleY = 1.0f + 0.105f * env * MathF.Cos(bt * 23.0f);
                    lidRotDelta = -0.014f * env * MathF.Cos(bt * 23.0f);
                }

                float bodyEnv = MathF.Exp(-post * 8.6f);
                float stoneThud = MathF.Exp(-MathF.Pow((post - 0.18f) / 0.062f, 2f)) * 0.016f;
                sx = 1.0f - 0.022f * bodyEnv * MathF.Cos(post * 17.5f) + stoneThud;
                sy = 1.0f + 0.028f * bodyEnv * MathF.Cos(post * 17.5f) - stoneThud * 1.25f;

                _closedSprite.Visible = false;
                _baseSprite.Visible = true;
                _cavitySprite.Visible = true;
                _lidClosedHingePivot.Visible = false;
                _lidOpenHingePivot.Visible = true;
                _lidOpenHingePivot.Scale = new Vector2(1f, lidScaleY);
                _lidOpenHingePivot.Rotation = HingeAngleRad + lidRotDelta;

                // Champagne-starlight prism shine peaks cleanly then settles into serene twilight glow
                float peakRise = Mathf.Clamp(post / 0.11f, 0f, 1f);
                float settleFade = Mathf.Clamp((post - 0.28f) / 0.80f, 0f, 1f);
                float settleEase = 0.5f - 0.5f * Mathf.Cos(settleFade * Mathf.Pi);
                float calmBreath = 0.35f + 0.055f * Mathf.Sin(_time * 1.65f);
                float baseShineA = Mathf.Lerp(Mathf.Lerp(0.74f, 0.94f, peakRise), calmBreath, settleEase);
                float finalShineA = baseShineA * Mathf.Lerp(1.0f, 0.58f, dimEase);
                float shineScaleY = Mathf.Lerp(0.74f, 1.04f, peakRise) - settleEase * 0.13f + 0.024f * Mathf.Sin(_time * 1.65f);
                _shineSprite.Visible = finalShineA > 0.01f;
                _shineSprite.Scale = new Vector2(Mathf.Lerp(0.96f, 1.04f, peakRise), shineScaleY);
                _shineSprite.Modulate = new Color(1f, 0.94f, 0.82f, finalShineA);

                hitFlash = post < 0.16f ? 0.52f * MathF.Pow(1f - post / 0.16f, 2f) : 0f;
            }
        }

        _bodyPivot.Position = BaseAnchorLocal + new Vector2(offsetX, offsetY);
        _bodyPivot.Scale = new Vector2(CofferScale * sx, CofferScale * sy);

        // Update antique-bronze glint & breathing gothic stained-glass shader uniforms
        if (_cofferMat != null)
        {
            float glintStrength = _isHovered ? 0.76f : 0.54f;
            float glassPulse = (0.24f + 0.18f * Mathf.Sin(_time * 1.45f)) + hoverEase * 0.48f + (_isOpened ? 0.22f : 0f);
            if (float.IsNaN(_lastGlintPos) || MathF.Abs(_glintPos - _lastGlintPos) > 1e-4f)
            {
                _lastGlintPos = _glintPos;
                _cofferMat.SetShaderParameter(ParamGlintPos, _glintPos);
            }
            if (float.IsNaN(_lastGlintStrength) || MathF.Abs(glintStrength - _lastGlintStrength) > 1e-4f)
            {
                _lastGlintStrength = glintStrength;
                _cofferMat.SetShaderParameter(ParamGlintStrength, glintStrength);
            }
            if (float.IsNaN(_lastGlassPulse) || MathF.Abs(glassPulse - _lastGlassPulse) > 1e-3f)
            {
                _lastGlassPulse = glassPulse;
                _cofferMat.SetShaderParameter(ParamGlassPulse, glassPulse);
            }
            if (float.IsNaN(_lastHoverWarmth) || MathF.Abs(hoverEase - _lastHoverWarmth) > 1e-4f)
            {
                _lastHoverWarmth = hoverEase;
                _cofferMat.SetShaderParameter(ParamHoverWarmth, hoverEase);
            }
            if (float.IsNaN(_lastHitFlash) || MathF.Abs(hitFlash - _lastHitFlash) > 1e-4f)
            {
                _lastHitFlash = hitFlash;
                _cofferMat.SetShaderParameter(ParamHitFlash, hitFlash);
            }
        }

        // Queue redraws only when actively animating or on calm ambient cadence
        float targetDim = _isDimmed ? 1f : 0f;
        bool dimMoving = MathF.Abs(_dimBlend - targetDim) > 0.002f;
        float targetHover = (_isHovered && !_isOpened) ? 1f : 0f;
        bool hoverMoving = MathF.Abs(_hoverBlend - targetHover) > 0.002f;

        if (forceRedrawLayers || hoverMoving || (_isOpened && _openTime <= 0.75f) || stepDt > 0f)
        {
            _dialLayer?.QueueRedraw();
        }

        bool seamActive = (!_isOpened && _hoverBlend > 0.01f) || (_isOpened && _openTime < FlipMid + 0.15f);
        if (seamActive || _seamGlowHadContent)
        {
            _seamGlowLayer?.QueueRedraw();
            _seamGlowHadContent = seamActive;
        }

        if (forceRedrawLayers || dimMoving || (_isOpened && _openTime <= 1.45f))
        {
            _shadowRedrawAccum = 0f;
            _shadowLayer?.QueueRedraw();
        }
        else if (stepDt > 0f)
        {
            _shadowRedrawAccum += stepDt;
            if (_shadowRedrawAccum >= 0.05f)
            {
                _shadowRedrawAccum = 0f;
                _shadowLayer?.QueueRedraw();
            }
        }

        if (forceRedrawLayers || dimMoving || hoverMoving || (_isOpened && _openTime <= 2.30f))
        {
            _vfxRedrawAccum = 0f;
            _vfxFrontLayer?.QueueRedraw();
        }
        else if (stepDt > 0f)
        {
            _vfxRedrawAccum += stepDt;
            if (_vfxRedrawAccum >= 0.033f)
            {
                _vfxRedrawAccum = 0f;
                _vfxFrontLayer?.QueueRedraw();
            }
        }
    }

    private void DrawGroundLayer(Node2D canvas)
    {
        float dimEase = 0.5f - 0.5f * Mathf.Cos(_dimBlend * Mathf.Pi);
        float alphaMul = Mathf.Lerp(1.0f, 0.52f, dimEase);

        // Soft Gaussian-feathered grounded contact shadow aligned along coffer's exact flagstone footprint (+10.5 deg)
        float squashWiden = (_isOpened && _openTime < SpinEnd)
            ? 1f + 0.045f * Mathf.Sin((_openTime / SpinEnd) * Mathf.Pi * 0.5f)
            : 1f;
        Vector2 shadowCenter = new(364f, 404f);
        canvas.DrawSetTransform(shadowCenter, 0.185f, Vector2.One);
        DrawSoftEllipse(canvas, Vector2.Zero, 445f * squashWiden, 104f, new Color(0f, 0f, 0f, 0.76f * alphaMul));
        DrawSoftEllipse(canvas, new Vector2(10f, 10f), 345f * squashWiden, 60f, new Color(0f, 0f, 0f, 0.66f * alphaMul));

        // Feather-soft stained-glass & champagne-gold lantern spill cast across the weathered blue-slate flagstones
        if (_isOpened && _openTime > SpinEnd)
        {
            float p = Mathf.Clamp((_openTime - SpinEnd) / 0.26f, 0f, 1f);
            float calm = Mathf.Lerp(0.30f, 0.13f, Mathf.Clamp((_openTime - 0.48f) / 0.85f, 0f, 1f));
            canvas.DrawSetTransform(new Vector2(342f, 452f), 0.195f, Vector2.One);
            DrawSoftEllipse(canvas, Vector2.Zero, 495f, 128f, new Color(1.0f, 0.84f, 0.48f, p * calm * alphaMul));
            DrawSoftEllipse(canvas, new Vector2(-150f, -12f), 210f, 68f, new Color(0.92f, 0.48f, 0.60f, p * calm * 0.42f * alphaMul));
            DrawSoftEllipse(canvas, new Vector2(155f, 8f), 210f, 68f, new Color(0.45f, 0.72f, 0.96f, p * calm * 0.38f * alphaMul));
        }
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // Ultra-subtle twilight cloud-sea mist wisps hugging the lower Corridor flagstones
        for (int i = 0; i < MistCount; i++)
        {
            ref readonly MistWisp m = ref _mist[i];
            float wrappedX = -160f + Mathf.PosMod(m.BasePos.X + _time * m.SpeedX + 160f, 1080f);
            float edgeFade = Mathf.Clamp((wrappedX + 160f) / 180f, 0f, 1f)
                * Mathf.Clamp((920f - wrappedX) / 180f, 0f, 1f);
            float breath = 0.72f + 0.28f * Mathf.Sin(_time * 0.72f + m.Phase);
            float a = m.Alpha * edgeFade * breath * alphaMul;
            if (a > 0.002f)
            {
                Color c = m.RoseTint
                    ? new Color(0.84f, 0.70f, 0.82f, a)
                    : new Color(0.68f, 0.77f, 0.94f, a);
                DrawSoftEllipse(
                    canvas,
                    new Vector2(wrappedX, m.BasePos.Y + Mathf.Sin(_time * 0.42f + m.Phase) * 4f),
                    m.Width * 0.5f,
                    m.Height * 0.5f,
                    c);
            }
        }
    }

    private void DrawAstrolabeDial(Node2D canvas)
    {
        if (_texDial == null)
            return;

        // Subtle warm golden recessed bezel glow behind the rotating Sun-and-Moon dial on hover/unlock
        if (_dialGlow > 0.01f)
        {
            DrawSoftEllipse(canvas, TexDialCenter, 66f, 64f, new Color(1.0f, 0.84f, 0.42f, _dialGlow * 0.42f));
        }

        // Expanding gilded concentric astrolabe unlock rings strictly during Beat 1 dial spin & lock release!
        if (_isOpened && _openTime <= 0.42f)
        {
            float u = Mathf.Clamp(_openTime / 0.42f, 0f, 1f);
            float ringEnv = Mathf.Clamp(u / 0.14f, 0f, 1f) * MathF.Pow(1f - u, 1.35f);
            if (ringEnv > 0.01f)
            {
                float rOuter = Mathf.Lerp(46f, 132f, 1f - MathF.Pow(1f - u, 2.0f));
                float rInner = Mathf.Lerp(34f, 94f, 1f - MathF.Pow(1f - u, 1.8f));
                DrawProjectedEllipseRing(canvas, TexDialCenter, rOuter, new Color(1.0f, 0.90f, 0.56f, ringEnv * 0.84f), 2.8f, _dialAngle);
                DrawProjectedEllipseRing(canvas, TexDialCenter, rInner, new Color(0.95f, 0.72f, 0.80f, ringEnv * 0.56f), 1.8f, -_dialAngle * 0.6f);
            }
        }

        // True 3D front-face perspective Transform2D so the circular bronze dial spins FLAT on the coffer's angled face!
        float c = Mathf.Cos(_dialAngle);
        float sn = Mathf.Sin(_dialAngle);
        Vector2 bx = DialAxisX * c + DialAxisY * sn;
        Vector2 by = -DialAxisX * sn + DialAxisY * c;

        // Crisp recessed dark rim shadow behind rotating bronze disk
        canvas.DrawSetTransformMatrix(new Transform2D(bx * 1.035f, by * 1.035f, TexDialCenter + new Vector2(1.5f, 2.5f)));
        canvas.DrawTexture(_texDial, -DialTexPivot, new Color(0.05f, 0.04f, 0.06f, 0.48f));

        // Main sculpted Sun-and-Moon astrolabe dial (brightens warmly during hover & unlock spin)
        float warmBoost = 0.88f + _dialGlow * 0.16f;
        canvas.DrawSetTransformMatrix(new Transform2D(bx, by, TexDialCenter));
        canvas.DrawTexture(_texDial, -DialTexPivot, new Color(warmBoost, warmBoost * 0.985f, warmBoost * 0.945f, 1.0f));

        // Reset transform cleanly
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private static void DrawProjectedEllipseRing(Node2D canvas, Vector2 center, float radiusPx, Color col, float width, float tickPhase)
    {
        const int segs = 32;
        Vector2 ux = DialAxisX.Normalized();
        Vector2 uy = DialAxisY.Normalized();
        float scaleFactor = radiusPx;
        Vector2 prev = center + ux * scaleFactor;
        for (int i = 1; i <= segs; i++)
        {
            float a = (i / (float)segs) * Mathf.Tau;
            Vector2 next = center + (ux * Mathf.Cos(a) + uy * Mathf.Sin(a)) * scaleFactor;
            canvas.DrawLine(prev, next, col, width, true);
            prev = next;
        }
        // 8 crisp cardinal astrolabe compass ticks along the expanding ring
        for (int k = 0; k < 8; k++)
        {
            float a = tickPhase + k * (Mathf.Tau / 8f);
            Vector2 dir = ux * Mathf.Cos(a) + uy * Mathf.Sin(a);
            float tickLen = (k % 2 == 0) ? 11f : 6f;
            canvas.DrawLine(center + dir * (scaleFactor - tickLen * 0.5f), center + dir * (scaleFactor + tickLen * 0.5f), col, width * 0.85f, true);
        }
    }

    private void DrawSeamGlow(Node2D canvas)
    {
        float seamGlow = 0f;

        if (!_isOpened && _hoverBlend > 0.01f)
        {
            float pulse = 0.78f + 0.22f * Mathf.Sin(_time * 3.8f);
            seamGlow = _hoverBlend * 0.36f * pulse;
        }
        else if (_isOpened && _openTime < FlipMid + 0.15f)
        {
            if (_openTime < SpinEnd)
            {
                float p = _openTime / SpinEnd;
                seamGlow = p * 0.62f;
            }
            else if (_openTime < FlipMid)
            {
                float p = (_openTime - SpinEnd) / (FlipMid - SpinEnd);
                seamGlow = Mathf.Lerp(0.62f, 1.0f, p);
            }
            else
            {
                float p = (_openTime - FlipMid) / 0.15f;
                seamGlow = (1f - p) * 0.90f;
            }
        }

        if (seamGlow > 0.005f)
        {
            float outerW = Mathf.Lerp(6f, 25f, seamGlow);
            float coreW = Mathf.Lerp(2f, 8.5f, seamGlow);
            Color outerCol = new(1.0f, 0.80f, 0.42f, seamGlow * 0.46f);
            Color coreCol = new(1.0f, 0.96f, 0.84f, seamGlow * 0.88f);
            canvas.DrawLine(TexPfl + new Vector2(8f, 0f), TexPfr, outerCol, outerW, true);
            canvas.DrawLine(TexPfr, TexPrr + new Vector2(-6f, 2f), outerCol, outerW * 0.82f, true);
            canvas.DrawLine(TexPfl + new Vector2(10f, 0f), TexPfr, coreCol, coreW, true);
            canvas.DrawLine(TexPfr, TexPrr + new Vector2(-8f, 2f), coreCol, coreW * 0.80f, true);
        }

        // Feather-soft peak unlatch champagne-prism glow masking exact FlipMid closed -> open slab handoff
        if (_isOpened && _openTime >= CrackEnd && _openTime <= FlipMid + 0.15f)
        {
            float dist = MathF.Abs(_openTime - FlipMid) / 0.11f;
            float flashA = MathF.Max(0f, 1f - dist * dist);
            Vector2 mouthMid = (TexPfl + TexPfr + TexPrr + TexPrl) * 0.25f;
            DrawSoftEllipse(canvas, mouthMid, 490f, 132f + flashA * 72f, new Color(1.0f, 0.86f, 0.56f, flashA * 0.54f));
            DrawSoftEllipse(canvas, mouthMid + new Vector2(-140f, 8f), 220f, 70f, new Color(0.95f, 0.56f, 0.68f, flashA * 0.30f));
            DrawSoftEllipse(canvas, mouthMid + new Vector2(140f, -6f), 220f, 70f, new Color(0.54f, 0.80f, 1.0f, flashA * 0.28f));
            DrawSoftEllipse(canvas, mouthMid, 355f, 56f + flashA * 38f, new Color(1.0f, 0.98f, 0.88f, flashA * 0.72f));
        }
    }

    private void DrawForegroundVfx(Node2D canvas)
    {
        float dimEase = 0.5f - 0.5f * Mathf.Cos(_dimBlend * Mathf.Pi);
        float settledAlpha = Mathf.Lerp(1.0f, 0.56f, dimEase);

        // 1. Ambient drifting twilight gallery dust & starlight motes
        for (int i = 0; i < DustCount; i++)
        {
            ref readonly DustMote d = ref _dust[i];
            float ySpan = 560f;
            float y = 510f - Mathf.PosMod((510f - d.BasePos.Y) + _time * d.SpeedY, ySpan);
            float x = d.BasePos.X + Mathf.Sin(_time * 0.88f + d.Phase) * d.DriftAmp;
            float lifeFade = Mathf.Clamp((510f - y) / 90f, 0f, 1f) * Mathf.Clamp((y + 50f) / 110f, 0f, 1f);
            float twinkle = 0.58f + 0.42f * Mathf.Sin(_time * 2.5f + d.Phase * 2.2f);
            float openBoost = _isOpened ? 1.30f : 1.0f;
            float a = d.Alpha * lifeFade * twinkle * openBoost * Mathf.Lerp(1.0f, 0.48f, dimEase);
            if (a > 0.01f)
            {
                Color c = d.PaletteKind switch
                {
                    0 => new Color(1.0f, 0.90f, 0.64f, a),
                    1 => new Color(0.96f, 0.72f, 0.78f, a * 0.86f),
                    _ => new Color(0.76f, 0.88f, 1.0f, a * 0.82f),
                };
                canvas.DrawCircle(new Vector2(x, y), d.Size * 1.9f, new Color(c.R, c.G, c.B, c.A * 0.24f));
                canvas.DrawCircle(new Vector2(x, y), d.Size, c);
            }
        }

        if (!_isOpened)
            return;

        float t = _openTime;

        // 2. Stylized hand-painted stained-glass prism rays (champagne gold, dusty rose, sapphire twilight)
        //    + thin expanding celestial astrolabe arc right across FlipMid!
        if (t >= CrackEnd + 0.005f && t <= CrackEnd + 0.27f)
        {
            float p = (t - (CrackEnd + 0.005f)) / 0.265f;
            float a = MathF.Sin(p * Mathf.Pi) * (1f - p * 0.28f) * 0.84f;
            Vector2 burstCenter = TexToLocal(new Vector2(605f, 412f));

            Color colGold = new(1.0f, 0.94f, 0.78f, a);
            Color colRose = new(0.98f, 0.74f, 0.80f, a * 0.88f);
            Color colSapp = new(0.72f, 0.88f, 1.0f, a * 0.86f);

            DrawPrismStreak(canvas, burstCenter, -2.52f, 220f + p * 235f, 94f * (1f - p * 0.44f), 6.0f * (1f - p * 0.55f), colRose);
            DrawPrismStreak(canvas, burstCenter, -2.14f, 244f + p * 265f, 122f * (1f - p * 0.40f), 7.8f * (1f - p * 0.52f), colGold);
            DrawPrismStreak(canvas, burstCenter, -1.78f, 256f + p * 285f, 108f * (1f - p * 0.44f), 6.8f * (1f - p * 0.55f), colRose);
            DrawPrismStreak(canvas, burstCenter, -1.48f, 258f + p * 290f, 134f * (1f - p * 0.38f), 8.4f * (1f - p * 0.52f), colGold);
            DrawPrismStreak(canvas, burstCenter, -1.14f, 246f + p * 270f, 110f * (1f - p * 0.44f), 6.8f * (1f - p * 0.55f), colSapp);
            DrawPrismStreak(canvas, burstCenter, -0.68f, 224f + p * 240f, 92f * (1f - p * 0.45f), 6.0f * (1f - p * 0.55f), colSapp);

            // Delicate expanding celestial meridian arc crowning the open slab lid
            float arcRadius = 250f + p * 215f;
            canvas.DrawArc(burstCenter, arcRadius, -Mathf.Pi * 0.84f, -Mathf.Pi * 0.16f, 36, new Color(1.0f, 0.92f, 0.70f, a * 0.52f), 2.4f * (1f - p * 0.45f), true);
            canvas.DrawArc(burstCenter, arcRadius * 0.82f, -Mathf.Pi * 0.78f, -Mathf.Pi * 0.22f, 28, new Color(0.96f, 0.78f, 0.86f, a * 0.34f), 1.5f * (1f - p * 0.45f), true);
        }

        // 3. Soft luminous twilight cloud-sea mist puffs curling out of the coffer
        if (t >= CrackEnd && t <= BurstFadeEnd && _softMistTex != null)
        {
            for (int i = 0; i < CloudPuffCount; i++)
            {
                ref readonly CloudPuff cp = ref _clouds[i];
                float age = t - cp.Delay;
                if (age <= 0f || age >= cp.Life)
                    continue;
                float u = age / cp.Life;
                float drag = 1f - MathF.Exp(-u * 2.1f);
                Vector2 pos = cp.StartPos + cp.Vel * (drag * 0.60f) + new Vector2(Mathf.Sin(u * 4.2f + cp.Rot) * 15f, -u * 28f);
                float rad = cp.BaseRadius * Mathf.Lerp(0.65f, cp.GrowRate * 1.12f, 1f - MathF.Pow(1f - u, 1.75f));
                float alphaEnv = Mathf.Clamp(u / 0.16f, 0f, 1f) * MathF.Pow(1f - u, 1.65f);
                float a = cp.PeakAlpha * alphaEnv * Mathf.Lerp(1.0f, 0.55f, dimEase);
                Color cloudCol = cp.TintKind switch
                {
                    0 => new Color(0.98f, 0.94f, 0.86f, a),
                    1 => new Color(0.92f, 0.78f, 0.86f, a * 0.92f),
                    _ => new Color(0.78f, 0.86f, 0.98f, a * 0.92f),
                };
                DrawSoftPuff(canvas, pos, rad, cloudCol);
                float rot = cp.Rot + cp.RotSpeed * age;
                DrawSoftPuff(canvas, pos + new Vector2(Mathf.Cos(rot), Mathf.Sin(rot)) * (rad * 0.44f), rad * 0.74f, new Color(cloudCol, a * 0.76f));
                DrawSoftPuff(canvas, pos + new Vector2(-Mathf.Sin(rot), Mathf.Cos(rot)) * (rad * 0.36f), rad * 0.64f, new Color(cloudCol, a * 0.62f));
            }
        }

        // 4. Horological dial-unlock sparks & 4-point celestial starlight bursts
        if (t <= BurstFadeEnd + 0.18f)
        {
            for (int i = 0; i < StarSparkCount; i++)
            {
                ref readonly CelestialSpark sk = ref _sparks[i];
                float age = t - sk.Delay;
                if (age <= 0f || age >= sk.Life)
                    continue;
                float u = age / sk.Life;
                Vector2 pos = sk.StartPos + sk.Vel * age + new Vector2(0f, 0.5f * sk.Gravity * age * age);
                float a = Mathf.Clamp(u / 0.10f, 0f, 1f) * MathF.Pow(1f - u, 1.38f);
                float sz = sk.Size * (1f - u * 0.42f);
                Color col = sk.IsDialTick
                    ? new Color(1.0f, 0.92f, 0.60f, a * 0.96f)
                    : sk.ColorKind switch
                    {
                        0 => new Color(1.0f, 0.96f, 0.78f, a * 0.90f),
                        1 => new Color(0.98f, 0.72f, 0.80f, a * 0.86f),
                        _ => new Color(0.74f, 0.90f, 1.0f, a * 0.86f),
                    };
                if (sk.IsStar)
                    DrawFourPointStar(canvas, pos, sz, sk.Spin * age, col);
                else
                    canvas.DrawCircle(pos, sz * 0.52f, col);
            }
        }

        // 5. Fluttering gallery keepsakes (+ 3 hero tokens resting flat on exact 3D Corridor flagstones!)
        for (int i = 0; i < KeepsakeCount; i++)
        {
            ref readonly GalleryKeepsake ks = ref _keepsakes[i];
            Texture2D? tex = _texKeepsakeKinds[ks.Kind];
            if (tex == null)
                continue;
            float age = t - ks.Delay;
            if (age <= 0f)
                continue;

            Vector2 pos;
            float rot;
            float sx;
            float sy = ks.Scale;
            float alpha;

            if (ks.SettlesOnFloor && age >= ks.SettleTime)
            {
                // Resting flat on the exact 3D Corridor blue-slate flagstone plane!
                float c = Mathf.Cos(ks.FloorRot);
                float sn = Mathf.Sin(ks.FloorRot);
                Vector2 basisX = (ks.FloorAxisX * c + ks.FloorAxisZ * sn) * ks.Scale;
                Vector2 basisY = (-ks.FloorAxisX * sn * 0.48f + ks.FloorAxisZ * c) * ks.Scale;
                alpha = settledAlpha * 0.92f;

                canvas.DrawSetTransformMatrix(new Transform2D(basisX * 1.04f, basisY * 1.04f, ks.FloorPos + new Vector2(3f, 4f)));
                canvas.DrawTexture(tex, -tex.GetSize() * 0.5f, new Color(0f, 0f, 0f, alpha * 0.46f));
                canvas.DrawSetTransformMatrix(new Transform2D(basisX, basisY, ks.FloorPos));
                canvas.DrawTexture(tex, -tex.GetSize() * 0.5f, new Color(0.84f, 0.83f, 0.82f, alpha));
                continue;
            }

            if (!ks.SettlesOnFloor && age >= ks.SettleTime)
                continue;

            float u = age / ks.SettleTime;
            if (ks.SettlesOnFloor)
            {
                float launchArc = MathF.Sin(u * Mathf.Pi);
                Vector2 direct = ks.StartPos.Lerp(ks.FloorPos, 1f - MathF.Pow(1f - u, 1.35f));
                float apexLift = (255f + i * 30f) * MathF.Pow(launchArc, 0.92f);
                float flutterX = Mathf.Sin(age * ks.FlutterFreq + ks.TumblePhase) * ks.FlutterAmp * launchArc;
                pos = direct + new Vector2(flutterX, -apexLift);
                rot = Mathf.Lerp(ks.BaseRot + ks.RotSpeed * age * 0.62f, ks.FloorRot, MathF.Pow(u, 2.4f));
                float tumble = Mathf.Cos(age * ks.TumbleSpeed + ks.TumblePhase);
                float flipX = Mathf.Lerp(Mathf.Sign(tumble == 0f ? 1f : tumble) * Mathf.Max(0.24f, Mathf.Abs(tumble)), 1.0f, MathF.Pow(u, 2.2f));
                alpha = Mathf.Clamp(u / 0.08f, 0f, 1f) * Mathf.Lerp(1.0f, settledAlpha * 0.92f, MathF.Pow(u, 1.8f));

                if (alpha > 0.01f)
                {
                    float landT = MathF.Pow(Mathf.Clamp((u - 0.58f) / 0.42f, 0f, 1f), 1.6f);
                    float cAir = Mathf.Cos(rot);
                    float sAir = Mathf.Sin(rot);
                    Vector2 airX = new Vector2(cAir, sAir) * (ks.Scale * flipX);
                    Vector2 airY = new Vector2(-sAir, cAir) * ks.Scale;

                    float cFlr = Mathf.Cos(ks.FloorRot);
                    float sFlr = Mathf.Sin(ks.FloorRot);
                    Vector2 flrX = (ks.FloorAxisX * cFlr + ks.FloorAxisZ * sFlr) * ks.Scale;
                    Vector2 flrY = (-ks.FloorAxisX * sFlr * 0.48f + ks.FloorAxisZ * cFlr) * ks.Scale;

                    Vector2 bx = airX.Lerp(flrX, landT);
                    Vector2 by = airY.Lerp(flrY, landT);
                    canvas.DrawSetTransformMatrix(new Transform2D(bx, by, pos));
                    canvas.DrawTexture(tex, -tex.GetSize() * 0.5f, new Color(
                        Mathf.Lerp(0.96f, 0.84f, landT),
                        Mathf.Lerp(0.94f, 0.83f, landT),
                        Mathf.Lerp(0.92f, 0.82f, landT),
                        alpha));
                }
                continue;
            }
            else
            {
                float drag = 1f - MathF.Exp(-age * 1.45f);
                pos = ks.StartPos
                    + new Vector2(ks.Vel.X * drag * 0.76f + Mathf.Sin(age * ks.FlutterFreq + ks.TumblePhase) * ks.FlutterAmp,
                        ks.Vel.Y * age * 0.72f + 0.5f * ks.Gravity * age * age);
                rot = ks.BaseRot + ks.RotSpeed * age;
                float tumble = Mathf.Cos(age * ks.TumbleSpeed + ks.TumblePhase);
                sx = ks.Scale * Mathf.Sign(tumble == 0f ? 1f : tumble) * Mathf.Max(0.18f, Mathf.Abs(tumble));
                alpha = Mathf.Clamp(u / 0.08f, 0f, 1f) * MathF.Pow(1f - u, 1.45f) * Mathf.Lerp(1.0f, 0.72f, dimEase);
            }

            if (alpha > 0.01f)
            {
                canvas.DrawSetTransform(pos, rot, new Vector2(sx, sy));
                canvas.DrawTexture(tex, -tex.GetSize() * 0.5f, new Color(0.96f, 0.94f, 0.90f, alpha));
            }
        }

        // Reset canvas transform cleanly after keepsake sprites
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawPrismStreak(Node2D canvas, Vector2 origin, float angle, float dist, float length, float halfWidth, Color col)
    {
        if (col.A <= 0.005f || length <= 1f)
            return;
        Vector2 dir = new(Mathf.Cos(angle), Mathf.Sin(angle));
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 tip = origin + dir * (dist + length * 0.58f);
        Vector2 shoulder = origin + dir * (dist + length * 0.24f);
        Vector2 waist = origin + dir * (dist - length * 0.14f);
        Vector2 tail = origin + dir * (dist - length * 0.52f);
        _rayPts[0] = tip;
        _rayPts[1] = shoulder + perp * halfWidth;
        _rayPts[2] = waist + perp * (halfWidth * 0.42f);
        _rayPts[3] = tail;
        _rayPts[4] = waist - perp * (halfWidth * 0.42f);
        _rayPts[5] = shoulder - perp * halfWidth;
        canvas.DrawColoredPolygon(_rayPts, col);
    }

    private void DrawFourPointStar(Node2D canvas, Vector2 center, float radius, float rot, Color col)
    {
        float inner = radius * 0.28f;
        Vector2 dx = new(Mathf.Cos(rot), Mathf.Sin(rot));
        Vector2 dy = new(-dx.Y, dx.X);
        _diamondPts[0] = center + dx * radius;
        _diamondPts[1] = center + dy * inner;
        _diamondPts[2] = center - dx * radius;
        _diamondPts[3] = center - dy * inner;
        canvas.DrawColoredPolygon(_diamondPts, col);

        _diamondPts[0] = center + dy * radius;
        _diamondPts[1] = center - dx * inner;
        _diamondPts[2] = center - dy * radius;
        _diamondPts[3] = center + dx * inner;
        canvas.DrawColoredPolygon(_diamondPts, col);
    }

    private void DrawSoftEllipse(Node2D canvas, Vector2 center, float rx, float ry, Color col)
    {
        if (_softGlowTex == null || col.A <= 0.001f)
            return;
        canvas.DrawTextureRect(_softGlowTex, new Rect2(center.X - rx, center.Y - ry, rx * 2f, ry * 2f), false, col);
    }

    private void DrawSoftPuff(Node2D canvas, Vector2 center, float radius, Color col)
    {
        if (_softMistTex == null || col.A <= 0.001f)
            return;
        canvas.DrawTextureRect(
            _softMistTex,
            new Rect2(center.X - radius, center.Y - radius, radius * 2f, radius * 2f),
            false,
            col);
    }

    private static Vector2 TexToLocal(Vector2 texCoord) =>
        BaseAnchorLocal + (texCoord - TexCenterBottom) * CofferScale;

    private static float NextFloat(ref ulong state)
    {
        state += 0x9E3779B97F4A7C15UL;
        ulong z = state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (z >> 40) / 16777216.0f;
    }

    internal sealed partial class DrawProxyNode : Node2D
    {
        private readonly Action<Node2D>? _drawCallback;

        public DrawProxyNode()
        {
        }

        public DrawProxyNode(Action<Node2D> drawCallback)
        {
            _drawCallback = drawCallback;
        }

        public override void _Draw()
        {
            _drawCallback?.Invoke(this);
        }
    }
}
