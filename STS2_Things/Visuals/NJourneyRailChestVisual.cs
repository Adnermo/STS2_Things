using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using STS2_Things.Audio;

namespace STS2_Things.Visuals;

/// <summary>
/// Pure-presentation visual & opening choreography controller for Act 3 Journey
/// Coastal Railway Line's exclusive treasure chest: 《海风黄铜行李箱》 (Coastal Steamer Trunk).
/// Attached as a child of native <c>NTreasureButton</c> (%Chest) so native focus,
/// hitbox, hotkey, gold coins, singleplayer relic, and multiplayer shared relic voting
/// stay 100% untouched. Zero run-RNG usage; zero per-frame allocations inside <c>_Draw</c>.
/// </summary>
public partial class NJourneyRailChestVisual : Node2D, IJourneyTreasureChestVisual
{
    public const string NodeName = "JourneyRailChestVisual";
    public const string AssetDir = "res://images/rooms/journey_rail_treasure/";
    public const string ShaderPath = "res://shaders/vfx/journey_rail_chest.gdshader";

    // Texture-space landmarks matching tools/JourneyTreasureBuilder/build_rail_chest_assets.py (v2 perspective-unified, 1218x804)
    private const float TrunkScale = 0.94f;
    private const float PoolScale = TrunkScale; // exact 1:1 co-registration with 3D floor-plane homography

    // NTreasureButton (%Chest) on 1920x1080 sits at screen (602, 367)..(1402, 867).
    // Screen center (960, 540) == local (358, 173).
    // GoldExplosion (937, 512) == local (335, 145); GoldExplosionCollider y=842 == local y=475.
    private static readonly Vector2 BaseAnchorLocal = new(358f, 412f);
    private static readonly Vector2 TexCenterBottom = new(567.0f, 676.9f);
    // Exact co-registered pool center (576.0, 648.8 in 1218x804 coords) mapped onto local frame:
    private static readonly Vector2 PoolCenterLocal = BaseAnchorLocal + (new Vector2(576.0f, 648.8f) - TexCenterBottom) * TrunkScale;

    private static readonly Vector2 TexPfl = new(135.8f, 435.0f);
    private static readonly Vector2 TexPfr = new(798.0f, 503.2f);
    private static readonly Vector2 TexPrr = new(997.5f, 448.2f);
    private static readonly Vector2 TexPrl = new(394.9f, 400.9f);
    private static readonly Vector2 TexHingeMid = new(696.2f, 424.6f);
    private const float HingeAngleRad = 0.07834f; // exact rear hinge axis slope P_RL -> P_RR
    private static readonly Vector2 TexHandle = new(909.0f, 598.1f);
    private static readonly Vector2 TexLeftStrapTopLeft = new(230.2f, 465.0f);
    private static readonly Vector2 TexRightStrapTopLeft = new(595.5f, 501.0f);
    private static readonly Vector2 TexKeyholeCenter = new(443.5f, 503.9f);

    // Hanging luggage tag pivot (top inner apex of twine loop in 145x300 sprite)
    private static readonly Vector2 TagPivotPx = new(76.5f, 16.0f);
    private const float TagScale = 0.35f;

    // Opening choreography timeline (seconds)
    private const float SquashEnd = 0.11f;
    private const float CrackEnd = 0.21f;
    private const float FlipMid = 0.275f;
    private const float LidPeak = 0.39f;
    private const float BurstFadeEnd = 1.45f;

    // Fixed preallocated particle pools (zero GC in _Process / _Draw)
    private const int DustCount = 20;
    private const int MistCount = 8;
    private const int SteamCount = 16;
    private const int SparkCount = 28;
    private const int TicketCount = 9;
    private const int PostmarkMax = 2;

    private struct DustMote
    {
        public Vector2 BasePos;
        public float SpeedY;
        public float DriftAmp;
        public float Phase;
        public float Size;
        public float Alpha;
        public bool WarmGold;
    }

    private struct MistWisp
    {
        public Vector2 BasePos;
        public float SpeedX;
        public float Width;
        public float Height;
        public float Phase;
        public float Alpha;
    }

    private struct SteamPuff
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
    }

    private struct BrassSpark
    {
        public Vector2 StartPos;
        public Vector2 Vel;
        public float Gravity;
        public float Delay;
        public float Life;
        public float Size;
        public float Spin;
        public bool IsLatchPop;
        public bool IsDiamond;
    }

    private struct FlyingTicket
    {
        public int Kind; // 0 = ochre wheel, 1 = coral moon stamp, 2 = teal wave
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
        public Vector2 FloorAxisX; // unit floor tangent along rail (VP_L)
        public Vector2 FloorAxisZ; // foreshortened floor tangent along slabs (VP_R)
        public float SettleTime;
    }

    private struct PostmarkStamp
    {
        public Vector2 TexPos;
        public float Radius;
        public float Rot;
        public Color Tint;
    }

    private readonly DustMote[] _dust = new DustMote[DustCount];
    private readonly MistWisp[] _mist = new MistWisp[MistCount];
    private readonly SteamPuff[] _steam = new SteamPuff[SteamCount];
    private readonly BrassSpark[] _sparks = new BrassSpark[SparkCount];
    private readonly FlyingTicket[] _tickets = new FlyingTicket[TicketCount];
    private readonly PostmarkStamp[] _postmarks = new PostmarkStamp[PostmarkMax];
    private int _postmarkCount;

    // Cached runtime textures
    private Texture2D? _texPool;
    private Texture2D? _texClosed;
    private Texture2D? _texStroke;
    private Texture2D? _texBase;
    private Texture2D? _texBaseOpen;
    private Texture2D? _texCavity;
    private Texture2D? _texLidClosed;
    private Texture2D? _texLidOpen;
    private Texture2D? _texStrapLeft;
    private Texture2D? _texStrapRight;
    private Texture2D? _texShine;
    private Texture2D? _texTag;
    private readonly Texture2D?[] _texTicketKinds = new Texture2D?[3];
    private GradientTexture2D? _softGlowTex;
    private GradientTexture2D? _softSteamTex;

    private static GradientTexture2D? _sharedGlowTex;
    private static GradientTexture2D? _sharedSteamTex;
    private static Shader? _sharedBrassShader;

    private static readonly StringName ParamGlintPos = new("glint_pos");
    private static readonly StringName ParamGlintWidth = new("glint_width");
    private static readonly StringName ParamGlintStrength = new("glint_strength");
    private static readonly StringName ParamHoverWarmth = new("hover_warmth");
    private static readonly StringName ParamHitFlash = new("hit_flash");

    // Child scene tree nodes (structured so brass shader applies strictly to trunk hardware)
    private Node2D? _bodyPivot;
    private Sprite2D? _poolSprite;
    private Sprite2D? _strokeSprite;
    private Sprite2D? _closedSprite;
    private Node2D? _lidOpenHingePivot;
    private Sprite2D? _lidOpenSprite;
    private Sprite2D? _cavitySprite;
    private Sprite2D? _shineSprite;
    private Sprite2D? _baseSprite;
    private Node2D? _lidClosedHingePivot;
    private Sprite2D? _lidClosedSprite;
    private Sprite2D? _strapLeftSprite;
    private Sprite2D? _strapRightSprite;
    private Sprite2D? _tagShadowSprite;
    private Sprite2D? _tagSprite;
    private Node2D? _shadowLayer;
    private Node2D? _seamGlowLayer;
    private Node2D? _stampLayer;
    private Node2D? _vfxFrontLayer;
    private ShaderMaterial? _brassMat;
    private float _lastBrassGlintPos = float.NaN;
    private float _lastBrassGlintStrength = float.NaN;
    private float _lastBrassHoverWarmth = float.NaN;
    private float _lastBrassHitFlash = float.NaN;
    private bool _seamGlowHadContent;
    private float _shadowRedrawAccum;
    private float _vfxRedrawAccum;

    // Reusable vector buffers for _Draw polygons (zero GC)
    private readonly Vector2[] _arcPts = new Vector2[6];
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

    // Glint sweep state
    private float _glintTimer = 1.6f;
    private float _glintPos = -1.2f;

    // Damped pendulum for hanging luggage tag
    private float _tagAngle = 0.03f;
    private float _tagAngVel;

    // Damped hinge angles for left/right unbuckled lower leather straps
    private float _strapLAngle;
    private float _strapLAngVel;
    private float _strapRAngle;
    private float _strapRAngVel;

    // Deterministic visual seed (never touches run RNG)
    private ulong _visualHash = 0x5A17C0A5UL;
    private int _actFloor = 7;

    public bool IsOpened => _isOpened;
    public bool IsHovered => _isHovered;
    public bool IsDimmed => _isDimmed;
    public float OpenElapsed => _openTime;
    public int PostmarkCount => _postmarkCount;
    public bool HasAllTexturesLoaded =>
        _texPool != null && _texClosed != null && _texStroke != null && _texBase != null
        && _texBaseOpen != null && _texCavity != null && _texLidClosed != null
        && _texLidOpen != null && _texStrapLeft != null && _texStrapRight != null
        && _texShine != null && _texTag != null
        && _texTicketKinds[0] != null && _texTicketKinds[1] != null && _texTicketKinds[2] != null;

    public static readonly string[] RequiredTexturePaths =
    [
        AssetDir + "platform_pool.png",
        AssetDir + "trunk_closed.png",
        AssetDir + "trunk_stroke.png",
        AssetDir + "trunk_base.png",
        AssetDir + "trunk_base_open.png",
        AssetDir + "trunk_interior_cavity.png",
        AssetDir + "trunk_lid_closed.png",
        AssetDir + "trunk_lid_open.png",
        AssetDir + "trunk_strap_left.png",
        AssetDir + "trunk_strap_right.png",
        AssetDir + "chest_shine.png",
        AssetDir + "ticket_tag_hanging.png",
        AssetDir + "ticket_burst_ochre.png",
        AssetDir + "ticket_burst_coral.png",
        AssetDir + "ticket_burst_teal.png",
    ];

    public void ConfigureDeterminism(ulong seedHash, int actFloor, bool enableSfx = true)
    {
        _visualHash = seedHash == 0 ? 0x5A17C0A5UL : seedHash;
        _actFloor = Math.Max(1, actFloor);
        _sfxEnabled = enableSfx;
        InitParticlePools();
        if (_stampLayer != null && IsInstanceValid(_stampLayer))
            _stampLayer.QueueRedraw();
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
        float hoverRate = targetHover > _hoverBlend ? 11.5f : 8.5f;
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

        // Periodic antique-brass diagonal lantern glint sweep
        if (_glintPos > -1.0f && _glintPos < 2.2f)
        {
            _glintPos += dt * (_isHovered ? 1.85f : 1.15f);
        }
        else
        {
            _glintTimer -= dt;
            if (_glintTimer <= 0f)
            {
                _glintPos = -0.35f;
                _glintTimer = _isOpened ? 6.8f : 5.4f;
            }
        }

        // Opening timeline progression
        if (_isOpened)
        {
            float prev = _openTime;
            _openTime += dt;

            // Fire subtle unlatch screen shake right as latches crack open
            if (!_shakeFired && _openTime >= SquashEnd + 0.015f)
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

            // Strap pop impulse when latches release at SquashEnd
            if (prev < SquashEnd && _openTime >= SquashEnd)
            {
                _strapLAngVel = -7.6f;
                _strapRAngVel = 7.4f;
                _tagAngVel += 3.2f;
            }

            // Big excited luggage tag whip when barrel lid swings back
            if (prev < CrackEnd && _openTime >= CrackEnd)
            {
                _tagAngVel += 8.4f;
                _glintPos = -0.25f;
            }

            // Step damped spring-gravity on unbuckled lower leather straps
            if (_openTime >= SquashEnd)
            {
                const float strapLRest = -0.25f; // ~-14.3 deg curled outward-left
                const float strapRRest = 0.23f;  // ~+13.2 deg curled outward-right
                const float strapK = 54.0f;
                const float strapDamp = 6.2f;
                _strapLAngVel += ((strapLRest - _strapLAngle) * strapK - _strapLAngVel * strapDamp) * dt;
                _strapLAngle += _strapLAngVel * dt;
                _strapRAngVel += ((strapRRest - _strapRAngle) * strapK - _strapRAngVel * strapDamp) * dt;
                _strapRAngle += _strapRAngVel * dt;
            }
        }

        // Gentle coastal sea-breeze + subtle distant express train rumble driving luggage tag pendulum
        float rumble = ComputeTrainRumble(_time);
        float breezeTarget =
            0.052f * Mathf.Sin(_time * 1.38f + 0.4f)
            + 0.028f * Mathf.Sin(_time * 2.71f - 1.1f)
            + 0.014f * Mathf.Cos(_time * 0.63f)
            + rumble * 0.06f;
        const float tagOmega = 5.4f;
        const float tagZeta = 0.26f;
        float tagAcc = tagOmega * tagOmega * (breezeTarget - _tagAngle) - 2f * tagZeta * tagOmega * _tagAngVel;
        _tagAngVel += tagAcc * dt;
        _tagAngle = Mathf.Clamp(_tagAngle + _tagAngVel * dt, -0.78f, 0.78f);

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
            _tagAngVel += 2.65f;
            _glintPos = -0.22f;
            if (_sfxEnabled)
                ThingsSfx.PlayUi(ThingsSfx.RailChestHover, volumeDb: 2.2f);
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
        _strapLAngle = 0f;
        _strapLAngVel = 0f;
        _strapRAngle = 0f;
        _strapRAngVel = 0f;
        _tagAngVel -= 1.8f;

        if (playSfx && _sfxEnabled)
            ThingsSfx.PlayUi(ThingsSfx.RailChestOpen, volumeDb: 4.6f);
    }

    public void SetDimmed(bool dimmed)
    {
        _isDimmed = dimmed;
        if (dimmed)
        {
            // Keep brief opening unlatch pop bright before gently yielding focus to floating relics
            _dimDelay = _isOpened && _openTime < 0.22f ? (0.22f - _openTime) : 0f;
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
        _strapLAngle = 0f;
        _strapLAngVel = 0f;
        _strapRAngle = 0f;
        _strapRAngVel = 0f;
        _tagAngle = 0.03f;
        _tagAngVel = 0f;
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
        _glintPos = hovered ? 0.56f : (opened ? -1.1f : 0.42f);

        if (opened)
        {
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
            _tagAngle = 0.055f * Mathf.Sin(_time * 1.38f + 0.4f) + (hovered ? 0.09f : 0f);
        }

        _isDimmed = dimmed;
        _dimDelay = 0f;
        _dimBlend = dimBlendOverride >= 0f ? Mathf.Clamp(dimBlendOverride, 0f, 1f) : (dimmed ? 1f : 0f);
        ApplyVisualState();
    }

    private void LoadTextures()
    {
        _texPool = LoadTex("platform_pool.png");
        _texClosed = LoadTex("trunk_closed.png");
        _texStroke = LoadTex("trunk_stroke.png");
        _texBase = LoadTex("trunk_base.png");
        _texBaseOpen = LoadTex("trunk_base_open.png");
        _texCavity = LoadTex("trunk_interior_cavity.png");
        _texLidClosed = LoadTex("trunk_lid_closed.png");
        _texLidOpen = LoadTex("trunk_lid_open.png");
        _texStrapLeft = LoadTex("trunk_strap_left.png");
        _texStrapRight = LoadTex("trunk_strap_right.png");
        _texShine = LoadTex("chest_shine.png");
        _texTag = LoadTex("ticket_tag_hanging.png");
        _texTicketKinds[0] = LoadTex("ticket_burst_ochre.png");
        _texTicketKinds[1] = LoadTex("ticket_burst_coral.png");
        _texTicketKinds[2] = LoadTex("ticket_burst_teal.png");

        // Smooth Gaussian-like radial texture for feather-soft contact shadows, golden lantern spills,
        // coastal night mist, keyhole halos, and zero-hard-edge mouth flashes.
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

        if (_sharedSteamTex == null || !GodotObject.IsInstanceValid(_sharedSteamTex))
        {
            var steamGrad = new Gradient();
            steamGrad.SetOffsets([0.0f, 0.45f, 0.76f, 1.0f]);
            steamGrad.SetColors([
                new Color(1f, 1f, 1f, 0.95f),
                new Color(1f, 1f, 1f, 0.72f),
                new Color(1f, 1f, 1f, 0.24f),
                new Color(1f, 1f, 1f, 0.0f),
            ]);
            _sharedSteamTex = new GradientTexture2D
            {
                Gradient = steamGrad,
                Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(0.5f, 0.5f),
                FillTo = new Vector2(1.0f, 0.5f),
                Width = 96,
                Height = 96,
            };
        }
        _softSteamTex = _sharedSteamTex;

        if ((_sharedBrassShader == null || !GodotObject.IsInstanceValid(_sharedBrassShader)) && ResourceLoader.Exists(ShaderPath))
        {
            _sharedBrassShader = ResourceLoader.Load<Shader>(ShaderPath, null, ResourceLoader.CacheMode.Reuse);
            if (_sharedBrassShader == null || !GodotObject.IsInstanceValid(_sharedBrassShader))
                _sharedBrassShader = ResourceLoader.Load<Shader>(ShaderPath, null, ResourceLoader.CacheMode.Ignore);
        }
        if (_sharedBrassShader != null && GodotObject.IsInstanceValid(_sharedBrassShader))
        {
            _brassMat = new ShaderMaterial { Shader = _sharedBrassShader };
            _brassMat.SetShaderParameter(ParamGlintPos, -1.2f);
            _brassMat.SetShaderParameter(ParamGlintWidth, 0.085f);
            _brassMat.SetShaderParameter(ParamGlintStrength, 0.58f);
            _brassMat.SetShaderParameter(ParamHoverWarmth, 0.0f);
            _brassMat.SetShaderParameter(ParamHitFlash, 0.0f);
            _lastBrassGlintPos = -1.2f;
            _lastBrassGlintStrength = 0.58f;
            _lastBrassHoverWarmth = 0.0f;
            _lastBrassHitFlash = 0.0f;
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
        // 1. Weathered coastal station stone & rail ground pool over #000000 void
        _poolSprite = new Sprite2D
        {
            Name = "PlatformPool",
            Texture = _texPool,
            Centered = true,
            Position = PoolCenterLocal,
            Scale = new Vector2(PoolScale, PoolScale),
        };
        AddChild(_poolSprite);

        // 2. Dynamic ground contact shadow + subtle rail mist + settled floor lantern reflection
        _shadowLayer = new DrawProxyNode(DrawGroundLayer) { Name = "GroundShadowAndMist" };
        AddChild(_shadowLayer);

        // 3. Body pivot anchored right at front-bottom center of the steamer trunk (for squash & stretch)
        _bodyPivot = new Node2D
        {
            Name = "TrunkBodyPivot",
            Position = BaseAnchorLocal,
            Scale = new Vector2(TrunkScale, TrunkScale),
        };
        AddChild(_bodyPivot);

        Vector2 unifiedOffset = -TexCenterBottom;

        // 3a. Pure white die-cut hover silhouette stroke (closed trunk ONLY, matching vanilla act3_stroke)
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

        // 3b. Intact closed trunk (pixel-perfect idle & hover state)
        _closedSprite = new Sprite2D
        {
            Name = "TrunkClosed",
            Texture = _texClosed,
            Centered = false,
            Position = unifiedOffset,
            Material = _brassMat,
        };
        _bodyPivot.AddChild(_closedSprite);

        // 3c. Flipped-open quilted burgundy velvet barrel lid anchored strictly on the sloped rear hinge axis P_RL -> P_RR
        _lidOpenHingePivot = new Node2D
        {
            Name = "TrunkLidOpenHingePivot",
            Position = TexHingeMid + unifiedOffset,
            Rotation = HingeAngleRad,
            Visible = false,
        };
        _bodyPivot.AddChild(_lidOpenHingePivot);

        _lidOpenSprite = new Sprite2D
        {
            Name = "TrunkLidOpen",
            Texture = _texLidOpen,
            Centered = false,
            Rotation = -HingeAngleRad,
            Offset = -TexHingeMid,
            Material = _brassMat,
        };
        _lidOpenHingePivot.AddChild(_lidOpenSprite);

        // 3d. Recessed dark antique-brass & burgundy velvet interior trough (2 distinct 3D interior walls)
        _cavitySprite = new Sprite2D
        {
            Name = "TrunkInteriorCavity",
            Texture = _texCavity,
            Centered = false,
            Position = unifiedOffset,
            Visible = false,
        };
        _bodyPivot.AddChild(_cavitySprite);

        // 3e. Painterly golden trapezoidal treasure shine pouring upward from box mouth
        var shineMat = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _shineSprite = new Sprite2D
        {
            Name = "ChestShine",
            Texture = _texShine,
            Centered = false,
            // Pivot bottom edge centered right inside the exact 3D box opening
            Position = new Vector2(582f, 470f) + unifiedOffset,
            Offset = new Vector2(-520f, -622f),
            Material = shineMat,
            Modulate = new Color(1f, 0.94f, 0.78f, 0f),
            Visible = false,
        };
        _bodyPivot.AddChild(_shineSprite);

        // 3f. Pixel-locked lower trunk box (switches cleanly to trunk_base_open once straps pop!)
        _baseSprite = new Sprite2D
        {
            Name = "TrunkBase",
            Texture = _texBase,
            Centered = false,
            Position = unifiedOffset,
            Material = _brassMat,
            Visible = false,
        };
        _bodyPivot.AddChild(_baseSprite);

        // 3g. Subtle deterministic extra coastal postmark ink decals stamped onto canvas panel
        _stampLayer = new DrawProxyNode(DrawPostmarks)
        {
            Name = "StationPostmarks",
            Position = unifiedOffset,
        };
        _bodyPivot.AddChild(_stampLayer);

        // 3h. Unbuckled animated lower leather buckle + pointed strap flaps (zero double-buckle ghost!)
        Vector2 strapLPivot = new(34f, 16f);
        _strapLeftSprite = new Sprite2D
        {
            Name = "StrapLeftFlap",
            Texture = _texStrapLeft,
            Centered = false,
            Position = TexLeftStrapTopLeft + strapLPivot + unifiedOffset,
            Offset = -strapLPivot,
            Visible = false,
        };
        _bodyPivot.AddChild(_strapLeftSprite);

        Vector2 strapRPivot = new(38f, 18f);
        _strapRightSprite = new Sprite2D
        {
            Name = "StrapRightFlap",
            Texture = _texStrapRight,
            Centered = false,
            Position = TexRightStrapTopLeft + strapRPivot + unifiedOffset,
            Offset = -strapRPivot,
            Visible = false,
        };
        _bodyPivot.AddChild(_strapRightSprite);

        // 3i. Closed exterior barrel lid anchored on the EXACT same sloped rear hinge axis P_RL -> P_RR
        _lidClosedHingePivot = new Node2D
        {
            Name = "TrunkLidClosedHingePivot",
            Position = TexHingeMid + unifiedOffset,
            Rotation = HingeAngleRad,
            Visible = false,
        };
        _bodyPivot.AddChild(_lidClosedHingePivot);

        _lidClosedSprite = new Sprite2D
        {
            Name = "TrunkLidClosed",
            Texture = _texLidClosed,
            Centered = false,
            Rotation = -HingeAngleRad,
            Offset = -TexHingeMid,
            Material = _brassMat,
        };
        _lidClosedHingePivot.AddChild(_lidClosedSprite);

        // 3j. Golden brass-seam peek glow & keyhole flash (hover & anticipation / crack phase)
        _seamGlowLayer = new DrawProxyNode(DrawSeamGlow)
        {
            Name = "SeamGlow",
            Position = unifiedOffset,
        };
        _bodyPivot.AddChild(_seamGlowLayer);

        // 3k. Hanging aged-cream compass+wave luggage tag on right-side brass ring handle
        Vector2 tagHook = TexHandle + unifiedOffset + new Vector2(0f, -4f);
        _tagShadowSprite = new Sprite2D
        {
            Name = "LuggageTagShadow",
            Texture = _texTag,
            Centered = false,
            Position = tagHook + new Vector2(5f, 7f),
            Offset = -TagPivotPx,
            Scale = new Vector2(TagScale * 1.02f, TagScale * 1.02f),
            Modulate = new Color(0.03f, 0.04f, 0.06f, 0.42f),
        };
        _bodyPivot.AddChild(_tagShadowSprite);

        _tagSprite = new Sprite2D
        {
            Name = "LuggageTag",
            Texture = _texTag,
            Centered = false,
            Position = tagHook,
            Offset = -TagPivotPx,
            Scale = new Vector2(TagScale, TagScale),
            Modulate = new Color(0.84f, 0.82f, 0.78f, 1f),
        };
        _bodyPivot.AddChild(_tagSprite);

        // 4. Foreground atmospheric VFX: gouache open arc-streaks, steam puffs, brass sparkles,
        //    fluttering & settled punched railway tickets, and drifting golden lantern dust motes.
        _vfxFrontLayer = new DrawProxyNode(DrawForegroundVfx) { Name = "ForegroundVfx" };
        AddChild(_vfxFrontLayer);
    }

    private void InitParticlePools()
    {
        ulong s = _visualHash;

        // Subtle deterministic faded coastal postmark ink decals tucked cleanly onto empty canvas patches
        _postmarkCount = _actFloor >= 9 ? 2 : 1;
        _postmarks[0] = new PostmarkStamp
        {
            TexPos = new Vector2(548f, 526f),
            Radius = 15f,
            Rot = -0.18f + (NextFloat(ref s) - 0.5f) * 0.20f,
            Tint = new Color(0.78f, 0.70f, 0.56f, 0.12f),
        };
        _postmarks[1] = new PostmarkStamp
        {
            TexPos = new Vector2(896f, 528f),
            Radius = 14f,
            Rot = 0.22f + (NextFloat(ref s) - 0.5f) * 0.20f,
            Tint = new Color(0.76f, 0.62f, 0.52f, 0.11f),
        };

        // Soft drifting station lantern dust motes
        for (int i = 0; i < DustCount; i++)
        {
            _dust[i] = new DustMote
            {
                BasePos = new Vector2(
                    Mathf.Lerp(-120f, 840f, NextFloat(ref s)),
                    Mathf.Lerp(-40f, 520f, NextFloat(ref s))),
                SpeedY = Mathf.Lerp(9f, 24f, NextFloat(ref s)),
                DriftAmp = Mathf.Lerp(10f, 28f, NextFloat(ref s)),
                Phase = NextFloat(ref s) * Mathf.Tau,
                Size = Mathf.Lerp(1.6f, 3.8f, NextFloat(ref s)),
                Alpha = Mathf.Lerp(0.18f, 0.48f, NextFloat(ref s)),
                WarmGold = NextFloat(ref s) > 0.28f,
            };
        }

        // Cool coastal night-mist wisps hugging the foreground rail ballast
        for (int i = 0; i < MistCount; i++)
        {
            _mist[i] = new MistWisp
            {
                BasePos = new Vector2(
                    Mathf.Lerp(-140f, 860f, NextFloat(ref s)),
                    Mathf.Lerp(405f, 525f, NextFloat(ref s))),
                SpeedX = Mathf.Lerp(8f, 18f, NextFloat(ref s)),
                Width = Mathf.Lerp(120f, 230f, NextFloat(ref s)),
                Height = Mathf.Lerp(22f, 44f, NextFloat(ref s)),
                Phase = NextFloat(ref s) * Mathf.Tau,
                Alpha = Mathf.Lerp(0.032f, 0.068f, NextFloat(ref s)),
            };
        }

        // Warm locomotive-valve steam puffs escaping when barrel lid flips open
        Vector2 mouth = TexToLocal(new Vector2(545f, 435f));
        for (int i = 0; i < SteamCount; i++)
        {
            float spread = Mathf.Lerp(-260f, 255f, (i + NextFloat(ref s) * 0.65f) / SteamCount);
            _steam[i] = new SteamPuff
            {
                StartPos = mouth + new Vector2(spread * 0.78f, spread * 0.08f + Mathf.Lerp(-12f, 16f, NextFloat(ref s))),
                Vel = new Vector2(spread * Mathf.Lerp(0.45f, 0.95f, NextFloat(ref s)), -Mathf.Lerp(95f, 210f, NextFloat(ref s))),
                Delay = CrackEnd + Mathf.Lerp(-0.02f, 0.14f, NextFloat(ref s)),
                Life = Mathf.Lerp(0.58f, 1.08f, NextFloat(ref s)),
                BaseRadius = Mathf.Lerp(18f, 36f, NextFloat(ref s)),
                GrowRate = Mathf.Lerp(1.65f, 2.55f, NextFloat(ref s)),
                Rot = NextFloat(ref s) * Mathf.Tau,
                RotSpeed = Mathf.Lerp(-1.1f, 1.1f, NextFloat(ref s)),
                PeakAlpha = Mathf.Lerp(0.18f, 0.34f, NextFloat(ref s)),
            };
        }

        // Twin latch-pop sparks + golden treasure mouth sparkles
        Vector2 buckleL = TexToLocal(TexLeftStrapTopLeft + new Vector2(34f, 26f));
        Vector2 buckleR = TexToLocal(TexRightStrapTopLeft + new Vector2(38f, 30f));
        for (int i = 0; i < SparkCount; i++)
        {
            if (i < 10)
            {
                bool isLeft = i < 5;
                Vector2 bOrigin = isLeft ? buckleL : buckleR;
                float ang = Mathf.Lerp(-Mathf.Pi * 0.92f, -0.08f, ((i % 5) + 0.3f) / 5f);
                float spd = Mathf.Lerp(130f, 270f, NextFloat(ref s));
                _sparks[i] = new BrassSpark
                {
                    StartPos = bOrigin,
                    Vel = new Vector2(Mathf.Cos(ang) * spd + (isLeft ? -35f : 35f), Mathf.Sin(ang) * spd - 30f),
                    Gravity = 460f,
                    Delay = 0.06f + NextFloat(ref s) * 0.045f,
                    Life = Mathf.Lerp(0.24f, 0.42f, NextFloat(ref s)),
                    Size = Mathf.Lerp(4.0f, 7.8f, NextFloat(ref s)),
                    Spin = Mathf.Lerp(-8f, 8f, NextFloat(ref s)),
                    IsLatchPop = true,
                    IsDiamond = true,
                };
            }
            else
            {
                float fx = Mathf.Lerp(-260f, 260f, NextFloat(ref s));
                _sparks[i] = new BrassSpark
                {
                    StartPos = mouth + new Vector2(fx, fx * 0.08f),
                    Vel = new Vector2(fx * Mathf.Lerp(0.55f, 1.35f, NextFloat(ref s)), -Mathf.Lerp(180f, 440f, NextFloat(ref s))),
                    Gravity = Mathf.Lerp(110f, 250f, NextFloat(ref s)),
                    Delay = CrackEnd + NextFloat(ref s) * 0.16f,
                    Life = Mathf.Lerp(0.55f, 1.15f, NextFloat(ref s)),
                    Size = Mathf.Lerp(4.2f, 11.5f, NextFloat(ref s)),
                    Spin = Mathf.Lerp(-4f, 4f, NextFloat(ref s)),
                    IsLatchPop = false,
                    IsDiamond = (i % 2) == 0,
                };
            }
        }

        // Fluttering punched railway tickets & stamps (3 hero tickets settle flat onto the 3D stone platform plane!)
        // Exact floor-plane positions & perspective tangent vectors exported by build_rail_chest_assets.py:
        Vector2[] floorSpots =
        [
            TexToLocal(new Vector2(180f, 668f)), // front-left stone slab (ochre wheel ticket)
            TexToLocal(new Vector2(545f, 732f)), // front-right stone slab (coral moon stamp)
            TexToLocal(new Vector2(330f, 700f)), // front-center stone slab (sea-teal wave ticket)
        ];
        // Floor X axis along rail (toward VP_L), Floor Z axis perpendicular along slabs (toward VP_R, foreshortened)
        Vector2[] floorAxisX =
        [
            new(0.980f, 0.199f),
            new(0.981f, 0.197f),
            new(0.980f, 0.201f),
        ];
        Vector2[] floorAxisZ =
        [
            new(-0.485f, 0.165f),
            new(-0.455f, 0.210f),
            new(-0.470f, 0.185f),
        ];
        float[] floorRots = [-0.28f, 0.24f, 0.14f];

        for (int i = 0; i < TicketCount; i++)
        {
            bool settles = i < 3;
            float sideBias = settles
                ? (i == 0 ? -195f : (i == 1 ? 185f : -78f))
                : Mathf.Lerp(-310f, 320f, (i - 3 + 0.35f) / (TicketCount - 3f));

            _tickets[i] = new FlyingTicket
            {
                Kind = i % 3,
                StartPos = mouth + new Vector2(sideBias * 0.52f, Mathf.Lerp(-16f, 8f, NextFloat(ref s))),
                Vel = new Vector2(
                    sideBias * (settles ? 0.92f : Mathf.Lerp(1.05f, 1.55f, NextFloat(ref s))),
                    -Mathf.Lerp(settles ? 310f : 260f, settles ? 420f : 500f, NextFloat(ref s))),
                Gravity = settles ? 420f : 290f,
                Delay = CrackEnd + 0.02f + i * 0.026f,
                FlutterFreq = Mathf.Lerp(4.8f, 7.6f, NextFloat(ref s)),
                FlutterAmp = Mathf.Lerp(18f, 34f, NextFloat(ref s)),
                TumbleSpeed = Mathf.Lerp(5.4f, 9.2f, NextFloat(ref s)),
                TumblePhase = NextFloat(ref s) * Mathf.Tau,
                BaseRot = Mathf.Lerp(-0.7f, 0.7f, NextFloat(ref s)),
                RotSpeed = Mathf.Lerp(-3.4f, 3.4f, NextFloat(ref s)),
                Scale = settles ? Mathf.Lerp(0.30f, 0.34f, NextFloat(ref s)) : Mathf.Lerp(0.24f, 0.34f, NextFloat(ref s)),
                SettlesOnFloor = settles,
                FloorPos = settles ? floorSpots[i] : Vector2.Zero,
                FloorRot = settles ? floorRots[i] : 0f,
                FloorAxisX = settles ? floorAxisX[i] : Vector2.Right,
                FloorAxisZ = settles ? floorAxisZ[i] : new Vector2(0f, 0.5f),
                SettleTime = settles ? (1.18f + i * 0.14f) : 1.38f,
            };
        }
    }

    private void ApplyVisualState(bool forceRedrawLayers = true, float stepDt = 0f)
    {
        if (_bodyPivot == null || _poolSprite == null || _strokeSprite == null || _closedSprite == null
            || _lidOpenHingePivot == null || _lidOpenSprite == null || _cavitySprite == null || _shineSprite == null
            || _baseSprite == null || _lidClosedHingePivot == null || _lidClosedSprite == null
            || _strapLeftSprite == null || _strapRightSprite == null || _tagSprite == null || _tagShadowSprite == null)
        {
            return;
        }

        // Smooth InOutSine RGB dim matching vanilla NTreasureButton.AnimOut (StsColors.halfTransparentWhite = 0.5).
        // Using RGB attenuation (alpha = 1.0) over the pure #000000 treasure void gives identical 0.50x brightness
        // WITHOUT causing layered child sprites (cavity / platform planks) to bleed semi-transparently through the trunk!
        float dimEase = 0.5f - 0.5f * Mathf.Cos(_dimBlend * Mathf.Pi);
        float bodyLum = Mathf.Lerp(1.0f, 0.50f, dimEase);
        float poolLum = Mathf.Lerp(1.0f, 0.52f, dimEase);
        Color bodyTint = new(bodyLum, bodyLum, bodyLum, 1f);

        _poolSprite.Modulate = new Color(poolLum, poolLum, poolLum, 1f);
        _bodyPivot.Modulate = bodyTint;

        // Subtle distant coastal express rumble (~every 8.6s for 0.6s, strictly paused while dimmed)
        float rumble = (!_isDimmed) ? ComputeTrainRumble(_time) : 0f;
        float rumbleX = rumble * Mathf.Sin(_time * 48f) * 1.1f;

        // Hover smooth scale lift
        float hoverEase = 1f - MathF.Pow(1f - _hoverBlend, 3f);
        float sx = 1f + hoverEase * 0.017f;
        float sy = 1f + hoverEase * 0.019f;
        float offsetY = -hoverEase * 2.5f;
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
            _strapLeftSprite.Visible = false;
            _strapRightSprite.Visible = false;
            _shineSprite.Visible = false;
        }
        else
        {
            _strokeSprite.Visible = false;
            float t = _openTime;

            if (t < SquashEnd)
            {
                // Beat 1: heavy anticipation squash before brass latches pop!
                float p = t / SquashEnd;
                float sq = Mathf.Sin(p * Mathf.Pi * 0.5f);
                sx = Mathf.Lerp(1f, 1.046f, sq);
                sy = Mathf.Lerp(1f, 0.922f, sq);
                if (p > 0.55f)
                    rumbleX += Mathf.Sin(t * 140f) * 2.2f * ((p - 0.55f) / 0.45f);
                hitFlash = Mathf.Pow(p, 2.2f) * 0.22f;

                _closedSprite.Visible = true;
                _baseSprite.Visible = false;
                _cavitySprite.Visible = false;
                _lidClosedHingePivot.Visible = false;
                _lidOpenHingePivot.Visible = false;
                _strapLeftSprite.Visible = false;
                _strapRightSprite.Visible = false;
                _shineSprite.Visible = false;
            }
            else if (t < FlipMid)
            {
                // Beat 2 + Beat 3a: straps release, crack opens, exterior lid pivots strictly along sloped hinge axis!
                float p = (t - SquashEnd) / (FlipMid - SquashEnd);
                float recoil = MathF.Min(1f, p * 1.45f);
                float recEase = 1f - MathF.Pow(1f - recoil, 3f);
                sx = Mathf.Lerp(1.046f, 0.974f, recEase);
                sy = Mathf.Lerp(0.922f, 1.032f, recEase);

                float crackPhase = p < 0.60f
                    ? (p / 0.60f) * 0.24f
                    : 0.24f + MathF.Pow((p - 0.60f) / 0.40f, 1.6f) * 0.76f;

                _closedSprite.Visible = false;
                _baseSprite.Visible = true;
                _baseSprite.Texture = _texBaseOpen;
                _cavitySprite.Visible = true;
                _strapLeftSprite.Visible = true;
                _strapRightSprite.Visible = true;

                // Scaling strictly perpendicular to sloped hinge axis P_RL->P_RR keeps both hinge pins 0.00px locked!
                _lidClosedHingePivot.Visible = true;
                _lidClosedHingePivot.Scale = new Vector2(1f, Mathf.Lerp(1.0f, 0.14f, crackPhase));
                _lidClosedHingePivot.Rotation = HingeAngleRad + Mathf.Lerp(0f, -0.025f, crackPhase);
                _lidOpenHingePivot.Visible = false;

                float shineP = MathF.Max(0f, (p - 0.20f) / 0.80f);
                _shineSprite.Visible = shineP > 0.01f;
                _shineSprite.Scale = new Vector2(Mathf.Lerp(0.76f, 0.95f, shineP), Mathf.Lerp(0.18f, 0.72f, shineP));
                _shineSprite.Modulate = new Color(1f, 0.95f, 0.78f, shineP * 0.72f);

                hitFlash = p > 0.55f ? Mathf.Sin(((p - 0.55f) / 0.45f) * Mathf.Pi * 0.5f) * 0.55f : 0.12f * (1f - p);
            }
            else
            {
                // Beat 3b + Beat 4: 3D-projected barrel lid unfolds strictly off sloped rear hinge axis, bounces, settles!
                float post = t - FlipMid;
                float unfoldDur = LidPeak - FlipMid;
                float lidScaleY;
                float lidRotDelta;
                if (post < unfoldDur)
                {
                    float u = post / unfoldDur;
                    float ue = 1f - MathF.Pow(1f - u, 2.4f);
                    lidScaleY = Mathf.Lerp(0.16f, 1.125f, ue);
                    lidRotDelta = Mathf.Lerp(0.03f, -0.016f, ue);
                }
                else
                {
                    float bt = post - unfoldDur;
                    float env = MathF.Exp(-bt * 6.8f);
                    lidScaleY = 1.0f + 0.125f * env * MathF.Cos(bt * 24.5f);
                    lidRotDelta = -0.016f * env * MathF.Cos(bt * 24.5f);
                }

                float bodyEnv = MathF.Exp(-post * 8.2f);
                float hingeThump = MathF.Exp(-MathF.Pow((post - 0.17f) / 0.065f, 2f)) * 0.018f;
                sx = 1.0f - 0.026f * bodyEnv * MathF.Cos(post * 18f) + hingeThump;
                sy = 1.0f + 0.032f * bodyEnv * MathF.Cos(post * 18f) - hingeThump * 1.25f;

                _closedSprite.Visible = false;
                _baseSprite.Visible = true;
                _baseSprite.Texture = _texBaseOpen;
                _cavitySprite.Visible = true;
                _strapLeftSprite.Visible = true;
                _strapRightSprite.Visible = true;
                _lidClosedHingePivot.Visible = false;
                _lidOpenHingePivot.Visible = true;
                _lidOpenHingePivot.Scale = new Vector2(1f, lidScaleY);
                _lidOpenHingePivot.Rotation = HingeAngleRad + lidRotDelta;

                // Golden shine peaks brightly right after unfold, then eases into calm warm lantern breath
                // (mirrors vanilla `shine_fade` animation during relic picking!)
                float peakRise = Mathf.Clamp(post / 0.11f, 0f, 1f);
                float settleFade = Mathf.Clamp((post - 0.26f) / 0.78f, 0f, 1f);
                float settleEase = 0.5f - 0.5f * Mathf.Cos(settleFade * Mathf.Pi);
                float calmBreath = 0.36f + 0.055f * Mathf.Sin(_time * 1.9f);
                float baseShineA = Mathf.Lerp(Mathf.Lerp(0.72f, 0.94f, peakRise), calmBreath, settleEase);
                float finalShineA = baseShineA * Mathf.Lerp(1.0f, 0.58f, dimEase);
                float shineScaleY = Mathf.Lerp(0.72f, 1.05f, peakRise) - settleEase * 0.14f + 0.025f * Mathf.Sin(_time * 1.9f);
                _shineSprite.Visible = finalShineA > 0.01f;
                _shineSprite.Scale = new Vector2(Mathf.Lerp(0.95f, 1.03f, peakRise), shineScaleY);
                _shineSprite.Modulate = new Color(1f, 0.93f, 0.74f, finalShineA);

                hitFlash = post < 0.16f ? 0.55f * MathF.Pow(1f - post / 0.16f, 2f) : 0f;
            }

            // Apply damped spring-flop to unbuckled leather buckle straps
            if (_strapLeftSprite.Visible)
            {
                float dropL = Mathf.Clamp((_openTime - SquashEnd) / 0.16f, 0f, 1f);
                float dropEase = 1f - MathF.Pow(1f - dropL, 2.2f);
                Vector2 strapLPivot = new(34f, 16f);
                Vector2 strapRPivot = new(38f, 18f);
                _strapLeftSprite.Position = TexLeftStrapTopLeft + strapLPivot - TexCenterBottom + new Vector2(-4f * dropEase, 14f * dropEase);
                _strapLeftSprite.Rotation = _strapLAngle;
                _strapLeftSprite.Scale = new Vector2(1f, 1f + 0.05f * Mathf.Sin(dropEase * Mathf.Pi));

                _strapRightSprite.Position = TexRightStrapTopLeft + strapRPivot - TexCenterBottom + new Vector2(4f * dropEase, 14f * dropEase);
                _strapRightSprite.Rotation = _strapRAngle;
                _strapRightSprite.Scale = new Vector2(1f, 1f + 0.05f * Mathf.Sin(dropEase * Mathf.Pi));
            }
        }

        _bodyPivot.Position = BaseAnchorLocal + new Vector2(rumbleX, offsetY);
        _bodyPivot.Scale = new Vector2(TrunkScale * sx, TrunkScale * sy);

        // Hanging luggage tag rotates strictly from top inner twine apex on the right brass ring handle
        _tagSprite.Rotation = _tagAngle;
        _tagShadowSprite.Rotation = _tagAngle * 0.94f;
        float tagWarm = _isOpened ? 0.94f : Mathf.Lerp(0.84f, 0.93f, hoverEase);
        _tagSprite.Modulate = new Color(tagWarm, tagWarm * 0.975f, tagWarm * 0.925f, 1f);

        // Update antique-brass glint shader uniforms (cached StringName keys + dirty value checks)
        if (_brassMat != null)
        {
            float glintStrength = _isHovered ? 0.78f : 0.56f;
            if (float.IsNaN(_lastBrassGlintPos) || MathF.Abs(_glintPos - _lastBrassGlintPos) > 1e-4f)
            {
                _lastBrassGlintPos = _glintPos;
                _brassMat.SetShaderParameter(ParamGlintPos, _glintPos);
            }
            if (float.IsNaN(_lastBrassGlintStrength) || MathF.Abs(glintStrength - _lastBrassGlintStrength) > 1e-4f)
            {
                _lastBrassGlintStrength = glintStrength;
                _brassMat.SetShaderParameter(ParamGlintStrength, glintStrength);
            }
            if (float.IsNaN(_lastBrassHoverWarmth) || MathF.Abs(hoverEase - _lastBrassHoverWarmth) > 1e-4f)
            {
                _lastBrassHoverWarmth = hoverEase;
                _brassMat.SetShaderParameter(ParamHoverWarmth, hoverEase);
            }
            if (float.IsNaN(_lastBrassHitFlash) || MathF.Abs(hitFlash - _lastBrassHitFlash) > 1e-4f)
            {
                _lastBrassHitFlash = hitFlash;
                _brassMat.SetShaderParameter(ParamHitFlash, hitFlash);
            }
        }

        float targetDim = _isDimmed ? 1f : 0f;
        bool dimMoving = MathF.Abs(_dimBlend - targetDim) > 0.002f;
        float targetHover = (_isHovered && !_isOpened) ? 1f : 0f;
        bool hoverMoving = MathF.Abs(_hoverBlend - targetHover) > 0.002f;

        bool seamActive = (!_isOpened && _hoverBlend > 0.01f) || (_isOpened && _openTime < FlipMid + 0.14f);
        if (seamActive || _seamGlowHadContent)
        {
            _seamGlowLayer?.QueueRedraw();
            _seamGlowHadContent = seamActive;
        }

        if (forceRedrawLayers || dimMoving || (_isOpened && _openTime <= 1.38f))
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

        if (forceRedrawLayers || dimMoving || hoverMoving || (_isOpened && _openTime <= 2.25f))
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

        // Soft Gaussian-feathered grounded contact shadow aligned along trunk's exact floor footprint angle (+9.5 deg)
        float squashWiden = (_isOpened && _openTime < SquashEnd)
            ? 1f + 0.055f * Mathf.Sin((_openTime / SquashEnd) * Mathf.Pi * 0.5f)
            : 1f;
        Vector2 shadowCenter = new(346f, 404f);
        canvas.DrawSetTransform(shadowCenter, 0.155f, Vector2.One);
        DrawSoftEllipse(canvas, Vector2.Zero, 465f * squashWiden, 108f, new Color(0f, 0f, 0f, 0.74f * alphaMul));
        DrawSoftEllipse(canvas, new Vector2(8f, 8f), 365f * squashWiden, 62f, new Color(0f, 0f, 0f, 0.64f * alphaMul));

        // Feather-soft warm golden lantern spill cast along the stone platform plane in front of the trunk
        if (_isOpened && _openTime > SquashEnd)
        {
            float p = Mathf.Clamp((_openTime - SquashEnd) / 0.25f, 0f, 1f);
            float calm = Mathf.Lerp(0.32f, 0.14f, Mathf.Clamp((_openTime - 0.45f) / 0.85f, 0f, 1f));
            canvas.DrawSetTransform(new Vector2(342f, 456f), 0.165f, Vector2.One);
            DrawSoftEllipse(
                canvas,
                Vector2.Zero,
                510f,
                134f,
                new Color(1.0f, 0.78f, 0.36f, p * calm * alphaMul));
        }
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // Ultra-subtle coastal night mist wisps drifting over foreground gravel ballast & rail
        for (int i = 0; i < MistCount; i++)
        {
            ref readonly MistWisp m = ref _mist[i];
            float wrappedX = -160f + Mathf.PosMod(m.BasePos.X + _time * m.SpeedX + 160f, 1080f);
            float edgeFade = Mathf.Clamp((wrappedX + 160f) / 180f, 0f, 1f)
                * Mathf.Clamp((920f - wrappedX) / 180f, 0f, 1f);
            float breath = 0.72f + 0.28f * Mathf.Sin(_time * 0.75f + m.Phase);
            float a = m.Alpha * edgeFade * breath * alphaMul;
            if (a > 0.002f)
            {
                DrawSoftEllipse(
                    canvas,
                    new Vector2(wrappedX, m.BasePos.Y + Mathf.Sin(_time * 0.45f + m.Phase) * 4f),
                    m.Width * 0.5f,
                    m.Height * 0.5f,
                    new Color(0.68f, 0.79f, 0.90f, a));
            }
        }
    }

    private void DrawPostmarks(Node2D canvas)
    {
        for (int i = 0; i < _postmarkCount; i++)
        {
            ref readonly PostmarkStamp pm = ref _postmarks[i];
            canvas.DrawArc(pm.TexPos, pm.Radius, 0f, Mathf.Tau, 24, pm.Tint, 2.0f, true);
            canvas.DrawArc(pm.TexPos, pm.Radius * 0.72f, 0f, Mathf.Tau, 20, new Color(pm.Tint, pm.Tint.A * 0.7f), 1.2f, true);
            // Tiny triple wavy railway cancellation dashes next to postmark ring (zero text!)
            Vector2 dir = new(Mathf.Cos(pm.Rot), Mathf.Sin(pm.Rot));
            Vector2 perp = new(-dir.Y, dir.X);
            for (int l = -1; l <= 1; l++)
            {
                Vector2 p0 = pm.TexPos + dir * (pm.Radius * 0.85f) + perp * (l * 4.5f);
                Vector2 p1 = p0 + dir * 18f + perp * ((l % 2 == 0) ? 2.0f : -1.8f);
                canvas.DrawLine(p0, p1, new Color(pm.Tint, pm.Tint.A * 0.78f), 1.3f, true);
            }
        }
    }

    private void DrawSeamGlow(Node2D canvas)
    {
        float seamGlow = 0f;
        float keyholeGlow = 0f;

        if (!_isOpened && _hoverBlend > 0.01f)
        {
            float pulse = 0.76f + 0.24f * Mathf.Sin(_time * 4.2f);
            seamGlow = _hoverBlend * 0.38f * pulse;
            keyholeGlow = _hoverBlend * 0.48f * pulse;
        }
        else if (_isOpened && _openTime < FlipMid + 0.14f)
        {
            if (_openTime < SquashEnd)
            {
                float p = _openTime / SquashEnd;
                seamGlow = p * 0.65f;
                keyholeGlow = p * 0.95f;
            }
            else if (_openTime < FlipMid)
            {
                float p = (_openTime - SquashEnd) / (FlipMid - SquashEnd);
                seamGlow = Mathf.Lerp(0.65f, 1.0f, p);
                keyholeGlow = (1f - p) * 0.8f;
            }
            else
            {
                float p = (_openTime - FlipMid) / 0.14f;
                seamGlow = (1f - p) * 0.9f;
            }
        }

        if (seamGlow > 0.005f)
        {
            float outerW = Mathf.Lerp(6f, 26f, seamGlow);
            float coreW = Mathf.Lerp(2f, 9f, seamGlow);
            Color outerCol = new(1.0f, 0.78f, 0.30f, seamGlow * 0.44f);
            Color coreCol = new(1.0f, 0.96f, 0.78f, seamGlow * 0.88f);
            canvas.DrawLine(TexPfl + new Vector2(8f, 0f), TexPfr, outerCol, outerW, true);
            canvas.DrawLine(TexPfr, TexPrr + new Vector2(-6f, 2f), outerCol, outerW * 0.82f, true);
            canvas.DrawLine(TexPfl + new Vector2(10f, 0f), TexPfr, coreCol, coreW, true);
            canvas.DrawLine(TexPfr, TexPrr + new Vector2(-8f, 2f), coreCol, coreW * 0.80f, true);
        }

        if (keyholeGlow > 0.005f)
        {
            DrawSoftEllipse(canvas, TexKeyholeCenter, 36f, 36f, new Color(1.0f, 0.80f, 0.32f, keyholeGlow * 0.48f));
            DrawSoftEllipse(canvas, TexKeyholeCenter, 14f, 16f, new Color(1.0f, 0.96f, 0.76f, keyholeGlow * 0.82f));
        }

        // Feather-soft peak unlatch champagne-gold glow masking exact FlipMid closed->open lid handoff
        if (_isOpened && _openTime >= CrackEnd && _openTime <= FlipMid + 0.14f)
        {
            float dist = MathF.Abs(_openTime - FlipMid) / 0.105f;
            float flashA = MathF.Max(0f, 1f - dist * dist);
            Vector2 mouthMid = (TexPfl + TexPfr + TexPrr + TexPrl) * 0.25f;
            DrawSoftEllipse(canvas, mouthMid, 490f, 130f + flashA * 72f, new Color(1.0f, 0.86f, 0.48f, flashA * 0.56f));
            DrawSoftEllipse(canvas, mouthMid, 360f, 58f + flashA * 38f, new Color(1.0f, 0.97f, 0.84f, flashA * 0.74f));
        }
    }

    private void DrawForegroundVfx(Node2D canvas)
    {
        float dimEase = 0.5f - 0.5f * Mathf.Cos(_dimBlend * Mathf.Pi);
        float settledAlpha = Mathf.Lerp(1.0f, 0.56f, dimEase);

        // 1. Ambient drifting station lantern dust motes
        for (int i = 0; i < DustCount; i++)
        {
            ref readonly DustMote d = ref _dust[i];
            float ySpan = 560f;
            float y = 510f - Mathf.PosMod((510f - d.BasePos.Y) + _time * d.SpeedY, ySpan);
            float x = d.BasePos.X + Mathf.Sin(_time * 0.92f + d.Phase) * d.DriftAmp;
            float lifeFade = Mathf.Clamp((510f - y) / 90f, 0f, 1f) * Mathf.Clamp((y + 50f) / 110f, 0f, 1f);
            float twinkle = 0.62f + 0.38f * Mathf.Sin(_time * 2.6f + d.Phase * 2.1f);
            float openBoost = _isOpened ? 1.28f : 1.0f;
            float a = d.Alpha * lifeFade * twinkle * openBoost * Mathf.Lerp(1.0f, 0.48f, dimEase);
            if (a > 0.01f)
            {
                Color c = d.WarmGold
                    ? new Color(1.0f, 0.88f, 0.58f, a)
                    : new Color(0.84f, 0.91f, 0.98f, a * 0.78f);
                canvas.DrawCircle(new Vector2(x, y), d.Size * 1.9f, new Color(c.R, c.G, c.B, c.A * 0.25f));
                canvas.DrawCircle(new Vector2(x, y), d.Size, c);
            }
        }

        if (!_isOpened)
            return;

        float t = _openTime;

        // 2. Stylized hand-painted matte cream-gold gouache `open_vfx` motion streaks
        //    (echoing vanilla STS2's punchy comic-gouache chest open burst right across FlipMid!)
        if (t >= CrackEnd + 0.01f && t <= CrackEnd + 0.25f)
        {
            float p = (t - (CrackEnd + 0.01f)) / 0.24f;
            float a = MathF.Sin(p * Mathf.Pi) * (1f - p * 0.32f) * 0.82f;
            Vector2 burstCenter = TexToLocal(new Vector2(548f, 412f));
            DrawGouacheArcStreak(canvas, burstCenter, -2.56f, 225f + p * 245f, 92f * (1f - p * 0.45f), 6.2f * (1f - p * 0.55f), a * 0.86f);
            DrawGouacheArcStreak(canvas, burstCenter, -2.18f, 245f + p * 270f, 118f * (1f - p * 0.42f), 7.8f * (1f - p * 0.55f), a * 0.95f);
            DrawGouacheArcStreak(canvas, burstCenter, -1.86f, 255f + p * 285f, 84f * (1f - p * 0.48f), 5.4f * (1f - p * 0.60f), a * 0.72f);
            DrawGouacheArcStreak(canvas, burstCenter, -1.56f, 260f + p * 295f, 132f * (1f - p * 0.40f), 8.6f * (1f - p * 0.55f), a);
            DrawGouacheArcStreak(canvas, burstCenter, -1.26f, 252f + p * 280f, 82f * (1f - p * 0.48f), 5.4f * (1f - p * 0.60f), a * 0.72f);
            DrawGouacheArcStreak(canvas, burstCenter, -0.96f, 242f + p * 265f, 114f * (1f - p * 0.42f), 7.5f * (1f - p * 0.55f), a * 0.92f);
            DrawGouacheArcStreak(canvas, burstCenter, -0.58f, 222f + p * 238f, 88f * (1f - p * 0.45f), 6.0f * (1f - p * 0.55f), a * 0.82f);
        }

        // 3. Soft warm-white coastal locomotive steam clouds curling out of the trunk
        if (t >= CrackEnd && t <= BurstFadeEnd && _softSteamTex != null)
        {
            for (int i = 0; i < SteamCount; i++)
            {
                ref readonly SteamPuff sp = ref _steam[i];
                float age = t - sp.Delay;
                if (age <= 0f || age >= sp.Life)
                    continue;
                float u = age / sp.Life;
                float drag = 1f - MathF.Exp(-u * 2.2f);
                Vector2 pos = sp.StartPos + sp.Vel * (drag * 0.62f) + new Vector2(Mathf.Sin(u * 4.5f + sp.Rot) * 16f, -u * 30f);
                float rad = sp.BaseRadius * Mathf.Lerp(0.65f, sp.GrowRate * 1.15f, 1f - MathF.Pow(1f - u, 1.75f));
                float alphaEnv = Mathf.Clamp(u / 0.16f, 0f, 1f) * MathF.Pow(1f - u, 1.65f);
                float a = sp.PeakAlpha * alphaEnv * Mathf.Lerp(1.0f, 0.55f, dimEase);
                Color steamCol = new(0.99f, 0.94f, 0.84f, a);
                DrawSoftPuff(canvas, pos, rad, steamCol);
                float rot = sp.Rot + sp.RotSpeed * age;
                DrawSoftPuff(canvas, pos + new Vector2(Mathf.Cos(rot), Mathf.Sin(rot)) * (rad * 0.45f), rad * 0.76f, new Color(steamCol, a * 0.78f));
                DrawSoftPuff(canvas, pos + new Vector2(-Mathf.Sin(rot), Mathf.Cos(rot)) * (rad * 0.38f), rad * 0.66f, new Color(steamCol, a * 0.64f));
            }
        }

        // 4. Antique-brass latch-pop sparks & 4-point compass-star treasure sparkles
        if (t <= BurstFadeEnd + 0.15f)
        {
            for (int i = 0; i < SparkCount; i++)
            {
                ref readonly BrassSpark sk = ref _sparks[i];
                float age = t - sk.Delay;
                if (age <= 0f || age >= sk.Life)
                    continue;
                float u = age / sk.Life;
                Vector2 pos = sk.StartPos + sk.Vel * age + new Vector2(0f, 0.5f * sk.Gravity * age * age);
                float a = Mathf.Clamp(u / 0.10f, 0f, 1f) * MathF.Pow(1f - u, 1.4f);
                float sz = sk.Size * (1f - u * 0.45f);
                Color col = sk.IsLatchPop
                    ? new Color(1.0f, 0.90f, 0.56f, a * 0.96f)
                    : new Color(1.0f, 0.95f, 0.74f, a * 0.88f);
                if (sk.IsDiamond)
                    DrawFourPointStar(canvas, pos, sz, sk.Spin * age, col);
                else
                    canvas.DrawCircle(pos, sz * 0.55f, col);
            }
        }

        // 5. Fluttering punched railway tickets & vintage stamps (+ 3 hero tickets settled on platform slabs!)
        for (int i = 0; i < TicketCount; i++)
        {
            ref readonly FlyingTicket tk = ref _tickets[i];
            Texture2D? tex = _texTicketKinds[tk.Kind];
            if (tex == null)
                continue;
            float age = t - tk.Delay;
            if (age <= 0f)
                continue;

            Vector2 pos;
            float rot;
            float sx;
            float sy = tk.Scale;
            float alpha;

            if (tk.SettlesOnFloor && age >= tk.SettleTime)
            {
                // Resting flat on the exact 3D stone platform ground plane (affine tangent basis aligned to VP_L & VP_R!)
                float c = Mathf.Cos(tk.FloorRot);
                float sn = Mathf.Sin(tk.FloorRot);
                Vector2 basisX = (tk.FloorAxisX * c + tk.FloorAxisZ * sn) * tk.Scale;
                Vector2 basisY = (-tk.FloorAxisX * sn * 0.48f + tk.FloorAxisZ * c) * tk.Scale;
                alpha = settledAlpha * 0.92f;
                // Soft contact shadow directly under the flat ground-plane ticket
                canvas.DrawSetTransformMatrix(new Transform2D(basisX * 1.04f, basisY * 1.04f, tk.FloorPos + new Vector2(3f, 4f)));
                canvas.DrawTexture(tex, -tex.GetSize() * 0.5f, new Color(0f, 0f, 0f, alpha * 0.44f));
                canvas.DrawSetTransformMatrix(new Transform2D(basisX, basisY, tk.FloorPos));
                canvas.DrawTexture(tex, -tex.GetSize() * 0.5f, new Color(0.82f, 0.80f, 0.77f, alpha));
                continue;
            }

            if (!tk.SettlesOnFloor && age >= tk.SettleTime)
                continue;

            float u = age / tk.SettleTime;
            if (tk.SettlesOnFloor)
            {
                // Smooth ballistic rise transitioning gracefully into sinusoidal leaf-flutter & exact 3D floor basis!
                float launchArc = MathF.Sin(u * Mathf.Pi);
                Vector2 direct = tk.StartPos.Lerp(tk.FloorPos, 1f - MathF.Pow(1f - u, 1.35f));
                float apexLift = (260f + i * 32f) * MathF.Pow(launchArc, 0.92f);
                float flutterX = Mathf.Sin(age * tk.FlutterFreq + tk.TumblePhase) * tk.FlutterAmp * launchArc;
                pos = direct + new Vector2(flutterX, -apexLift);
                rot = Mathf.Lerp(tk.BaseRot + tk.RotSpeed * age * 0.65f, tk.FloorRot, MathF.Pow(u, 2.4f));
                float tumble = Mathf.Cos(age * tk.TumbleSpeed + tk.TumblePhase);
                float flipX = Mathf.Lerp(Mathf.Sign(tumble == 0f ? 1f : tumble) * Mathf.Max(0.24f, Mathf.Abs(tumble)), 1.0f, MathF.Pow(u, 2.2f));
                alpha = Mathf.Clamp(u / 0.08f, 0f, 1f) * Mathf.Lerp(1.0f, settledAlpha * 0.92f, MathF.Pow(u, 1.8f));

                if (alpha > 0.01f)
                {
                    float landT = MathF.Pow(Mathf.Clamp((u - 0.58f) / 0.42f, 0f, 1f), 1.6f);
                    float cAir = Mathf.Cos(rot);
                    float sAir = Mathf.Sin(rot);
                    Vector2 airX = new Vector2(cAir, sAir) * (tk.Scale * flipX);
                    Vector2 airY = new Vector2(-sAir, cAir) * tk.Scale;

                    float cFlr = Mathf.Cos(tk.FloorRot);
                    float sFlr = Mathf.Sin(tk.FloorRot);
                    Vector2 flrX = (tk.FloorAxisX * cFlr + tk.FloorAxisZ * sFlr) * tk.Scale;
                    Vector2 flrY = (-tk.FloorAxisX * sFlr * 0.48f + tk.FloorAxisZ * cFlr) * tk.Scale;

                    Vector2 bx = airX.Lerp(flrX, landT);
                    Vector2 by = airY.Lerp(flrY, landT);
                    canvas.DrawSetTransformMatrix(new Transform2D(bx, by, pos));
                    canvas.DrawTexture(tex, -tex.GetSize() * 0.5f, new Color(
                        Mathf.Lerp(0.96f, 0.82f, landT),
                        Mathf.Lerp(0.93f, 0.80f, landT),
                        Mathf.Lerp(0.87f, 0.77f, landT),
                        alpha));
                }
                continue;
            }
            else
            {
                float drag = 1f - MathF.Exp(-age * 1.45f);
                pos = tk.StartPos
                    + new Vector2(tk.Vel.X * drag * 0.76f + Mathf.Sin(age * tk.FlutterFreq + tk.TumblePhase) * tk.FlutterAmp,
                        tk.Vel.Y * age * 0.72f + 0.5f * tk.Gravity * age * age);
                rot = tk.BaseRot + tk.RotSpeed * age;
                float tumble = Mathf.Cos(age * tk.TumbleSpeed + tk.TumblePhase);
                sx = tk.Scale * Mathf.Sign(tumble == 0f ? 1f : tumble) * Mathf.Max(0.18f, Mathf.Abs(tumble));
                alpha = Mathf.Clamp(u / 0.08f, 0f, 1f) * MathF.Pow(1f - u, 1.45f) * Mathf.Lerp(1.0f, 0.72f, dimEase);
            }

            if (alpha > 0.01f)
            {
                canvas.DrawSetTransform(pos, rot, new Vector2(sx, sy));
                canvas.DrawTexture(tex, -tex.GetSize() * 0.5f, new Color(0.96f, 0.93f, 0.87f, alpha));
            }
        }

        // Reset canvas transform cleanly after ticket sprites
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawGouacheArcStreak(Node2D canvas, Vector2 origin, float angle, float dist, float length, float halfWidth, float alpha)
    {
        if (alpha <= 0.005f || length <= 1f)
            return;
        Vector2 dir = new(Mathf.Cos(angle), Mathf.Sin(angle));
        Vector2 perp = new(-dir.Y, dir.X);
        // Sleek tapered brushstroke teardrop (wide near leading head, fine whiplashed tail)
        Vector2 tip = origin + dir * (dist + length * 0.58f);
        Vector2 shoulder = origin + dir * (dist + length * 0.24f);
        Vector2 waist = origin + dir * (dist - length * 0.14f);
        Vector2 tail = origin + dir * (dist - length * 0.52f);
        _arcPts[0] = tip;
        _arcPts[1] = shoulder + perp * halfWidth;
        _arcPts[2] = waist + perp * (halfWidth * 0.42f);
        _arcPts[3] = tail;
        _arcPts[4] = waist - perp * (halfWidth * 0.42f);
        _arcPts[5] = shoulder - perp * halfWidth;
        canvas.DrawColoredPolygon(_arcPts, new Color(1.0f, 0.94f, 0.78f, alpha));
    }

    private void DrawFourPointStar(Node2D canvas, Vector2 center, float radius, float rot, Color col)
    {
        float inner = radius * 0.30f;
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
        if (_softSteamTex == null || col.A <= 0.001f)
            return;
        canvas.DrawTextureRect(
            _softSteamTex,
            new Rect2(center.X - radius, center.Y - radius, radius * 2f, radius * 2f),
            false,
            col);
    }

    private static Vector2 TexToLocal(Vector2 texPt) =>
        BaseAnchorLocal + (texPt - TexCenterBottom) * TrunkScale;

    private static float ComputeTrainRumble(float t)
    {
        float cycle = Mathf.PosMod(t, 8.6f);
        if (cycle < 4.1f || cycle > 4.75f)
            return 0f;
        float u = (cycle - 4.1f) / 0.65f;
        return Mathf.Sin(u * Mathf.Pi);
    }

    private static float NextFloat(ref ulong state)
    {
        // SplitMix64 deterministic visual-only PRNG (never touches STS2 run/combat RNG)
        state += 0x9E3779B97F4A7C15UL;
        ulong z = state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (z >> 40) / 16777216f;
    }

    internal sealed partial class DrawProxyNode : Node2D
    {
        private readonly Action<Node2D>? _drawAction;

        public DrawProxyNode()
        {
        }

        public DrawProxyNode(Action<Node2D> drawAction)
        {
            _drawAction = drawAction;
        }

        public override void _Draw()
        {
            _drawAction?.Invoke(this);
        }
    }
}
