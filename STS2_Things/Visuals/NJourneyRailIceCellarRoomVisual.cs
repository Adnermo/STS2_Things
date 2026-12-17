using System;
using Godot;
using STS2_Things.Audio;

namespace STS2_Things.Visuals;

/// <summary>
/// Pure-presentation dynamic atmosphere &amp; background controller for Act 3 Journey Railway Line's
/// Refrigerated Ice-Carriage Merchant Room with an open square floor ice-cellar pit (《铁道冷藏车厢 · 地板冰窖》).
/// Mounted inside <c>SceneContainer/BgContainer</c> so vanilla <c>%MerchantButton</c> (and any
/// third-party merchant character skin mod), <c>%CharacterContainer</c> (1P–4P heroes), and
/// <c>%ProceedButton</c> remain 100% untouched in their exact native coordinates.
/// Zero run-RNG usage; zero per-frame allocations inside <c>_Draw</c>.
/// </summary>
public partial class NJourneyRailIceCellarRoomVisual : Node2D
{
    public const string NodeName = "JourneyRailIceCellarRoomVisual";
    public const string AssetDir = "res://images/rooms/journey_rail_ice_cellar/";
    public const string BgTexturePath = AssetDir + "ice_cellar_carriage_bg.png";
    public const string BgShaderPath = "res://shaders/vfx/journey_rail_ice_cellar_bg.gdshader";
    public const string WindowSnowShaderPath = "res://shaders/vfx/journey_rail_ice_cellar_window_snow.gdshader";

    // Bespoke, non-repeating 3072x384 winter alpine panorama strips created exclusively for the Refrigerated Ice-Carriage
    // (Far: glacial peaks, mirror frozen fjord, stone viaduct, frozen waterfall & warm-lit alpine village lighthouse;
    //  Near: intentionally sparse 70%-open trackside spruces, glowing wooden signal cabin & wayside lantern post)
    public const string WindowVistaFarPath = AssetDir + "window_vista_far.png";
    public const string WindowVistaNearPath = AssetDir + "window_vista_near.png";

    public static readonly string[] WindowSnowTexturePaths =
    [
        WindowVistaFarPath,
        WindowVistaNearPath,
    ];

    // Exact same train travel velocity as NJourneyTrainBackground.BaseTravelUnitsPerSecond
    public const float BaseTravelUnitsPerSecond = NJourneyTrainBackground.BaseTravelUnitsPerSecond;

    // 5-window backdrop band strictly BEHIND IceCarriageBg covering all 5 arched windows (305..1613, 247..441) with safe opaque overlap
    private static readonly Rect2 WindowBackdropRect = new(280f, 232f, 1360f, 224f);

    // Vanilla BgContainer sits at (-10, +20) with Scale = (1.01, 1.01).
    // Applying inverse 1/1.01 scale & offset aligns our 1920x1080 core (at canvas 320,48..2240,1128)
    // to EXACT screen (0,0)..(1920,1080), while extending seamlessly to 2560x1200 for ultrawide!
    private const float ParentBgScale = 1.01f;
    private static readonly Vector2 CanvasCoreOffset = new(320f, 48f);

    // Exact auto-detected warm amber sconces, trunk lantern & open floor ice-pit glow center on 1920x1080
    // (from source_assets/merchant/rail_ice_cellar/ice_cellar_layout.json)
    private static readonly Vector2[] WallSconces =
    [
        new(513.7f, 298.5f),
        new(806.8f, 298.6f),
        new(1110.8f, 298.7f),
        new(1404.2f, 298.7f),
    ];
    private static readonly Vector2 TrunkLantern = new(1628.3f, 520.5f);
    private static readonly Vector2 FloorPitCenter = new(1243.8f, 779.5f);

    // 5 frosted arched window centers & horizontal span (in 1920x1080 screen coords) for dynamic moving
    // moonlit floor shafts & subtle warm sconce reflections kissing the frosted glass!
    private static readonly Vector2[] WindowCenters =
    [
        new(381f, 344f),
        new(669f, 344f),
        new(959f, 344f),
        new(1249f, 344f),
        new(1538f, 344f),
    ];

    // Overhead antique brass refrigeration pipe elbow/joints where sinking cold condensation drifts downward
    private static readonly Vector2[] ColdPipeJoints =
    [
        new(548f, 204f),
        new(1008f, 184f),
        new(1468f, 184f),
    ];

    // Exact corner highlights of the glowing glacier ice blocks inside the open square floor ice-cellar pit
    private static readonly Vector2[] FloorPitSparkles =
    [
        new(1134f, 760f),
        new(1188f, 798f),
        new(1244f, 748f),
        new(1296f, 792f),
        new(1352f, 766f),
    ];

    private const int PitMistCount = 14;
    private const int PipeVaporCount = 9;
    private const int CryoMistCount = 10;
    private const int IceDustCount = 36;

    private struct PipeVaporPuff
    {
        public int JointIdx;
        public float OffsetX;
        public float SinkSpeed;
        public float DriftAmp;
        public float Radius;
        public float Phase;
        public float Alpha;
    }

    private struct PitMistPuff
    {
        public float OffsetX;
        public float RiseSpeed;
        public float DriftAmp;
        public float Radius;
        public float Phase;
        public float Alpha;
    }

    private struct CryoMistWisp
    {
        public Vector2 BasePos;
        public float SpeedX;
        public float Width;
        public float Height;
        public float Phase;
        public float Alpha;
    }

    private struct IceDustMote
    {
        public Vector2 BasePos;
        public float SpeedY;
        public float DriftAmp;
        public float Phase;
        public float Size;
        public float Alpha;
        public bool WarmAmber;
    }

    private readonly PitMistPuff[] _pitMist = new PitMistPuff[PitMistCount];
    private readonly PipeVaporPuff[] _pipeVapor = new PipeVaporPuff[PipeVaporCount];
    private readonly CryoMistWisp[] _cryoMist = new CryoMistWisp[CryoMistCount];
    private readonly IceDustMote[] _iceDust = new IceDustMote[IceDustCount];
    private readonly Vector2[] _shaftQuadScratch = new Vector2[4];
    private readonly Color[] _shaftColsScratch = new Color[4];

    private static GradientTexture2D? _sharedGlowTex;
    private static Shader? _sharedBgShader;
    private static Shader? _sharedWindowSnowShader;
    private static readonly StringName ParamTimeSec = new("time_sec");
    private static readonly StringName ParamIcePulse = new("ice_pulse_strength");
    private static readonly StringName ParamLanternFlicker = new("lantern_flicker_strength");
    private static readonly StringName ParamShimmerPos = new("shimmer_pos");
    private static readonly StringName ParamTravelOffset = new("travel_offset");
    private static readonly StringName ParamMotionDirection = new("motion_direction");
    private static readonly StringName ParamPoleSpacing = new("pole_spacing");
    private static readonly StringName ParamPoleOpacity = new("pole_opacity");
    private static readonly StringName ParamFarVistaTex = new("far_vista_tex");
    private static readonly StringName ParamNearVistaTex = new("near_vista_tex");

    private Texture2D? _bgTex;
    private Texture2D? _vistaFarTex;
    private Texture2D? _vistaNearTex;
    private GradientTexture2D? _softGlowTex;
    private ShaderMaterial? _bgMat;
    private ShaderMaterial? _windowSnowMat;
    private ColorRect? _windowSnowBackdrop;
    private Sprite2D? _bgSprite;
    private Node2D? _vfxLayer;
    private AudioStreamPlayer? _ambiencePlayer;

    private float _time;
    private float _initialTravelOffset;
    private float _shimmerTimer = 2.2f;
    private float _shimmerPos = -1.2f;
    private float _redrawAccum;
    private float _ambienceFade;
    private bool _ambienceEnabled = true;
    private bool _inventoryOpen;
    private ulong _visualHash = 0x1CE0CA44UL;

    public bool HasAllAssetsLoaded =>
        _bgTex != null
        && _bgMat != null
        && _windowSnowMat != null
        && _vistaFarTex != null
        && _vistaNearTex != null;

    public float CurrentTravelOffset => _initialTravelOffset + _time * BaseTravelUnitsPerSecond;

    public void ConfigureDeterminism(ulong seedHash, bool enableAudio = true)
    {
        _visualHash = seedHash == 0 ? 0x1CE0CA44UL : seedHash;
        _ambienceEnabled = enableAudio;
        ulong travelSeed = _visualHash ^ 0x517CC1B727220A95UL;
        _initialTravelOffset = NextFloat(ref travelSeed) * 18.0f;
        InitParticles();
        ApplyVisualState(forceRedraw: true, dt: 0f);
        if (!enableAudio && _ambiencePlayer != null && IsInstanceValid(_ambiencePlayer))
        {
            _ambiencePlayer.Stop();
        }
    }

    public void SetInventoryOpenState(bool isOpen)
    {
        _inventoryOpen = isOpen;
    }

    public override void _Ready()
    {
        Name = NodeName;
        ZIndex = 0;

        bool insideVanillaBgContainer = GetParent() is Control parent && MathF.Abs(parent.Scale.X - ParentBgScale) < 0.05f;
        if (insideVanillaBgContainer)
        {
            Position = new Vector2(10f / ParentBgScale, -20f / ParentBgScale);
            Scale = new Vector2(1f / ParentBgScale, 1f / ParentBgScale);
        }
        else
        {
            Position = Vector2.Zero;
            Scale = Vector2.One;
        }

        LoadResources();
        InitParticles();
        BuildNodes();
        ApplyVisualState(forceRedraw: true, dt: 0f);
    }

    public override void _ExitTree()
    {
        if (_ambiencePlayer != null && IsInstanceValid(_ambiencePlayer))
        {
            _ambiencePlayer.Stop();
        }
    }

    public override void _Process(double delta)
    {
        Step((float)Math.Clamp(delta, 0.0, 0.05));
    }

    public void Step(float dt)
    {
        _time += dt;

        if (_shimmerPos > -1.0f && _shimmerPos < 2.2f)
        {
            _shimmerPos += dt * 0.72f;
        }
        else
        {
            _shimmerTimer -= dt;
            if (_shimmerTimer <= 0f)
            {
                _shimmerPos = -0.35f;
                _shimmerTimer = 6.0f;
            }
        }

        if (_ambienceEnabled && _ambiencePlayer != null && IsInstanceValid(_ambiencePlayer))
        {
            if (!_ambiencePlayer.Playing && _ambiencePlayer.Stream != null)
                _ambiencePlayer.Play();

            _ambienceFade = Mathf.MoveToward(_ambienceFade, 1f, dt / 0.85f);
            float baseDb = _inventoryOpen ? -15.5f : -19.5f;
            _ambiencePlayer.VolumeDb = Mathf.Lerp(-44f, baseDb, _ambienceFade);
        }

        ApplyVisualState(forceRedraw: false, dt: dt);
    }

    public void SetStateForProbe(float timeSec)
    {
        _ambienceEnabled = false;
        if (_ambiencePlayer != null && IsInstanceValid(_ambiencePlayer))
            _ambiencePlayer.Stop();
        _time = Math.Max(0f, timeSec);
        _shimmerPos = 0.48f;
        ApplyVisualState(forceRedraw: true, dt: 0f);
    }

    private static Texture2D? LoadValidTexture(string path)
    {
        if (!ResourceLoader.Exists(path))
            return null;

        Texture2D? loaded = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        if (loaded == null || !GodotObject.IsInstanceValid(loaded))
            loaded = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Ignore);

        return loaded != null && GodotObject.IsInstanceValid(loaded) ? loaded : null;
    }

    private static Shader? LoadValidShader(ref Shader? slot, string path)
    {
        if (slot != null && GodotObject.IsInstanceValid(slot))
            return slot;

        slot = null;
        if (!ResourceLoader.Exists(path))
            return null;

        Shader? loaded = ResourceLoader.Load<Shader>(path, null, ResourceLoader.CacheMode.Reuse);
        if (loaded == null || !GodotObject.IsInstanceValid(loaded))
            loaded = ResourceLoader.Load<Shader>(path, null, ResourceLoader.CacheMode.Ignore);

        slot = loaded != null && GodotObject.IsInstanceValid(loaded) ? loaded : null;
        return slot;
    }

    private void LoadResources()
    {
        _bgTex = LoadValidTexture(BgTexturePath);
        _vistaFarTex = LoadValidTexture(WindowVistaFarPath);
        _vistaNearTex = LoadValidTexture(WindowVistaNearPath);

        if (LoadValidShader(ref _sharedBgShader, BgShaderPath) is { } bgShader)
        {
            _bgMat = new ShaderMaterial { Shader = bgShader };
            _bgMat.SetShaderParameter(ParamTimeSec, 0f);
            _bgMat.SetShaderParameter(ParamIcePulse, 0.34f);
            _bgMat.SetShaderParameter(ParamLanternFlicker, 0.26f);
            _bgMat.SetShaderParameter(ParamShimmerPos, -1.2f);
        }

        if (LoadValidShader(ref _sharedWindowSnowShader, WindowSnowShaderPath) is { } windowSnowShader)
        {
            _windowSnowMat = new ShaderMaterial { Shader = windowSnowShader };
            _windowSnowMat.SetShaderParameter(ParamTimeSec, 0f);
            _windowSnowMat.SetShaderParameter(ParamTravelOffset, _initialTravelOffset);
            _windowSnowMat.SetShaderParameter(ParamMotionDirection, 1.0f);
            _windowSnowMat.SetShaderParameter(ParamPoleSpacing, 1.12f);
            _windowSnowMat.SetShaderParameter(ParamPoleOpacity, 0.56f);
            if (_vistaFarTex != null) _windowSnowMat.SetShaderParameter(ParamFarVistaTex, _vistaFarTex);
            if (_vistaNearTex != null) _windowSnowMat.SetShaderParameter(ParamNearVistaTex, _vistaNearTex);
        }

        if (_sharedGlowTex == null || !GodotObject.IsInstanceValid(_sharedGlowTex))
        {
            var grad = new Gradient();
            grad.SetOffsets([0.0f, 0.28f, 0.58f, 0.84f, 1.0f]);
            grad.SetColors([
                new Color(1f, 1f, 1f, 1.0f),
                new Color(1f, 1f, 1f, 0.62f),
                new Color(1f, 1f, 1f, 0.24f),
                new Color(1f, 1f, 1f, 0.05f),
                new Color(1f, 1f, 1f, 0.0f),
            ]);
            _sharedGlowTex = new GradientTexture2D
            {
                Gradient = grad,
                Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(0.5f, 0.5f),
                FillTo = new Vector2(1.0f, 0.5f),
                Width = 128,
                Height = 128,
            };
        }
        _softGlowTex = _sharedGlowTex;
    }

    private void BuildNodes()
    {
        // Strictly behind IceCarriageBg (child index 0): continuous 5-layer snowy alpine parallax outside the 5 arched windows.
        // Color MUST stay Colors.White so Godot's ColorRect vertex COLOR (v_modulate) never darkens shader output!
        _windowSnowBackdrop = new ColorRect
        {
            Name = "WindowSnowBackdrop",
            Position = WindowBackdropRect.Position,
            Size = WindowBackdropRect.Size,
            Color = Colors.White,
            Material = _windowSnowMat,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        AddChild(_windowSnowBackdrop);

        _bgSprite = new Sprite2D
        {
            Name = "IceCarriageBg",
            Texture = _bgTex,
            Centered = false,
            Position = -CanvasCoreOffset,
            Material = _bgMat,
        };
        AddChild(_bgSprite);

        _vfxLayer = new DrawProxyNode(DrawCarriageAtmosphere)
        {
            Name = "CarriageAtmosphereVfx",
            Position = Vector2.Zero,
        };
        AddChild(_vfxLayer);

        if (_ambienceEnabled && ResourceLoader.Exists(ThingsSfx.IceCellarAmbience))
        {
            AudioStream? stream = ResourceLoader.Load<AudioStream>(ThingsSfx.IceCellarAmbience, null, ResourceLoader.CacheMode.Reuse);
            if (stream != null)
            {
                _ambiencePlayer = new AudioStreamPlayer
                {
                    Name = "IceCellarAmbiencePlayer",
                    Stream = stream,
                    VolumeDb = -44f,
                };
                AddChild(_ambiencePlayer);
            }
        }
    }

    private void InitParticles()
    {
        ulong s = _visualHash;

        // Cool translucent cryo-mist curls rising directly out of the open square floor ice-cellar pit
        for (int i = 0; i < PitMistCount; i++)
        {
            _pitMist[i] = new PitMistPuff
            {
                OffsetX = Mathf.Lerp(-142f, 142f, (i + NextFloat(ref s) * 0.6f) / PitMistCount),
                RiseSpeed = Mathf.Lerp(14f, 28f, NextFloat(ref s)),
                DriftAmp = Mathf.Lerp(14f, 32f, NextFloat(ref s)),
                Radius = Mathf.Lerp(44f, 90f, NextFloat(ref s)),
                Phase = NextFloat(ref s) * Mathf.Tau,
                Alpha = Mathf.Lerp(0.058f, 0.120f, NextFloat(ref s)),
            };
        }

        // Sinking cryo-condensation vapor drifting softly downward from the overhead antique brass cold pipes
        for (int i = 0; i < PipeVaporCount; i++)
        {
            _pipeVapor[i] = new PipeVaporPuff
            {
                JointIdx = i % ColdPipeJoints.Length,
                OffsetX = Mathf.Lerp(-26f, 26f, NextFloat(ref s)),
                SinkSpeed = Mathf.Lerp(12f, 22f, NextFloat(ref s)),
                DriftAmp = Mathf.Lerp(8f, 18f, NextFloat(ref s)),
                Radius = Mathf.Lerp(26f, 52f, NextFloat(ref s)),
                Phase = NextFloat(ref s) * Mathf.Tau,
                Alpha = Mathf.Lerp(0.028f, 0.056f, NextFloat(ref s)),
            };
        }

        // Low rolling cryo-mist hugging the side ice-storage racks & dark carriage floorboards
        for (int i = 0; i < CryoMistCount; i++)
        {
            _cryoMist[i] = new CryoMistWisp
            {
                BasePos = new Vector2(
                    Mathf.Lerp(-80f, 2000f, NextFloat(ref s)),
                    Mathf.Lerp(565f, 895f, NextFloat(ref s))),
                SpeedX = Mathf.Lerp(10f, 22f, NextFloat(ref s)) * ((i % 2 == 0) ? 1f : -0.7f),
                Width = Mathf.Lerp(210f, 410f, NextFloat(ref s)),
                Height = Mathf.Lerp(36f, 74f, NextFloat(ref s)),
                Phase = NextFloat(ref s) * Mathf.Tau,
                Alpha = Mathf.Lerp(0.032f, 0.068f, NextFloat(ref s)),
            };
        }

        // Drifting diamond-dust frost crystals & warm lantern dust motes across the carriage air
        for (int i = 0; i < IceDustCount; i++)
        {
            _iceDust[i] = new IceDustMote
            {
                BasePos = new Vector2(
                    Mathf.Lerp(60f, 1860f, NextFloat(ref s)),
                    Mathf.Lerp(90f, 940f, NextFloat(ref s))),
                SpeedY = Mathf.Lerp(8f, 22f, NextFloat(ref s)),
                DriftAmp = Mathf.Lerp(10f, 26f, NextFloat(ref s)),
                Phase = NextFloat(ref s) * Mathf.Tau,
                Size = Mathf.Lerp(1.4f, 3.2f, NextFloat(ref s)),
                Alpha = Mathf.Lerp(0.18f, 0.46f, NextFloat(ref s)),
                WarmAmber = NextFloat(ref s) > 0.72f,
            };
        }
    }

    private void ApplyVisualState(bool forceRedraw, float dt)
    {
        if (_bgMat != null)
        {
            _bgMat.SetShaderParameter(ParamTimeSec, _time);
            _bgMat.SetShaderParameter(ParamShimmerPos, _shimmerPos);
        }

        if (_windowSnowMat != null)
        {
            _windowSnowMat.SetShaderParameter(ParamTimeSec, _time);
            _windowSnowMat.SetShaderParameter(ParamTravelOffset, CurrentTravelOffset);
        }

        if (forceRedraw)
        {
            _redrawAccum = 0f;
            _vfxLayer?.QueueRedraw();
        }
        else if (dt > 0f)
        {
            _redrawAccum += dt;
            if (_redrawAccum >= 0.033f)
            {
                _redrawAccum = 0f;
                _vfxLayer?.QueueRedraw();
            }
        }
    }

    private void DrawCarriageAtmosphere(Node2D canvas)
    {
        float travel = CurrentTravelOffset;

        // 0. Dynamic moonlit diagonal light-shafts & floor patches pouring from all 5 frosted arched windows,
        //    subtly modulated in real time by passing wide-spaced telegraph poles & trackside silhouettes!
        for (int i = 0; i < WindowCenters.Length; i++)
        {
            Vector2 wc = WindowCenters[i];
            float winU = (wc.X - WindowBackdropRect.Position.X) / WindowBackdropRect.Size.X;
            float poleCell = Mathf.PosMod((winU + travel * 0.68f) / 1.12f, 1.0f);
            float poleDist = MathF.Abs(poleCell - 0.5f) * 1.12f;
            float poleShadow = 1.0f - 0.30f * (1.0f - Mathf.SmoothStep(0.01f, 0.11f, poleDist));
            float canopyWave = 0.85f + 0.15f * Mathf.Sin((winU * 0.78f + travel * 0.163f) * Mathf.Tau * 2.0f + i * 0.7f);
            float shaftEnergy = poleShadow * canopyWave;

            // Soft diagonal cool-blue volumetric moonlight shaft cascading downward onto wainscoting & floorboards
            float topA = 0.058f * shaftEnergy;
            float midA = 0.022f * shaftEnergy;
            _shaftQuadScratch[0] = new Vector2(wc.X - 66f, 434f);
            _shaftQuadScratch[1] = new Vector2(wc.X + 66f, 434f);
            _shaftQuadScratch[2] = new Vector2(wc.X + 122f, 675f);
            _shaftQuadScratch[3] = new Vector2(wc.X - 42f, 675f);
            _shaftColsScratch[0] = new Color(0.62f, 0.80f, 1.0f, topA);
            _shaftColsScratch[1] = new Color(0.62f, 0.80f, 1.0f, topA);
            _shaftColsScratch[2] = new Color(0.46f, 0.68f, 0.96f, midA * 0.25f);
            _shaftColsScratch[3] = new Color(0.46f, 0.68f, 0.96f, midA * 0.25f);
            canvas.DrawPolygon(_shaftQuadScratch, _shaftColsScratch);

            // Subtle moonlit pool grazing the sill & upper carriage floorboards right beneath each window
            DrawSoftEllipse(canvas, new Vector2(wc.X + 18f, 622f), 92f, 34f, new Color(0.56f, 0.76f, 0.98f, 0.042f * shaftEnergy));

            // Whisper-warm reflection of adjacent amber wall sconces softly kissing the outer edges of each frosted glass pane
            DrawSoftEllipse(canvas, new Vector2(wc.X - 60f, 326f), 26f, 46f, new Color(1.0f, 0.72f, 0.30f, 0.042f));
            DrawSoftEllipse(canvas, new Vector2(wc.X + 60f, 326f), 26f, 46f, new Color(1.0f, 0.72f, 0.30f, 0.042f));
        }

        // 0b. Whisper-delicate cold condensation vapor sinking gently off the overhead brass refrigeration pipes
        for (int i = 0; i < PipeVaporCount; i++)
        {
            ref readonly PipeVaporPuff pv = ref _pipeVapor[i];
            Vector2 joint = ColdPipeJoints[pv.JointIdx];
            float u = Mathf.PosMod(_time * (pv.SinkSpeed / 120f) + pv.Phase / Mathf.Tau, 1f);
            float vx = joint.X + pv.OffsetX + Mathf.Sin(_time * 0.75f + pv.Phase) * pv.DriftAmp;
            float vy = joint.Y + u * 96f;
            float env = Mathf.Sin(u * Mathf.Pi);
            float rx = pv.Radius * Mathf.Lerp(0.70f, 1.30f, u);
            DrawSoftEllipse(canvas, new Vector2(vx, vy), rx, rx * 0.56f, new Color(0.74f, 0.90f, 1.0f, pv.Alpha * env));
        }

        // 1. Cool glacier-cyan glow radiating softly out of the open square floor ice-cellar pit
        float iceBreath = 0.80f + 0.20f * Mathf.Sin(_time * 1.35f);
        DrawSoftEllipse(canvas, FloorPitCenter, 248f, 120f, new Color(0.45f, 0.88f, 1.0f, 0.17f * iceBreath));
        DrawSoftEllipse(canvas, FloorPitCenter + new Vector2(0f, -34f), 178f, 88f, new Color(0.68f, 0.94f, 1.0f, 0.11f * iceBreath));
        // Subtle reflected cold blue rim bounce on the folded wooden trapdoor lid right behind the open floor pit
        DrawSoftEllipse(canvas, new Vector2(1248f, 634f), 172f, 36f, new Color(0.56f, 0.86f, 1.0f, 0.075f * iceBreath));

        // 1b. Crisp 4-point diamond-ice star glints twinkling sporadically on the ice cubes inside the open floor pit
        for (int i = 0; i < FloorPitSparkles.Length; i++)
        {
            float cyc = Mathf.PosMod(_time * 0.58f + i * 0.21f, 1f);
            float spark = Mathf.Pow(MathF.Max(0f, Mathf.Sin(cyc * Mathf.Pi)), 5f);
            if (spark > 0.05f)
            {
                DrawCrystalStar(canvas, FloorPitSparkles[i], 6.5f + spark * 4.5f, new Color(0.90f, 0.98f, 1.0f, 0.72f * spark));
            }
        }

        // 3. Soft curling cryo-mist rising gently out of the open square floor ice-cellar pit
        for (int i = 0; i < PitMistCount; i++)
        {
            ref readonly PitMistPuff pm = ref _pitMist[i];
            float u = Mathf.PosMod(_time * (pm.RiseSpeed / 140f) + pm.Phase / Mathf.Tau, 1f);
            float px = FloorPitCenter.X + pm.OffsetX + Mathf.Sin(_time * 0.9f + pm.Phase) * pm.DriftAmp;
            float py = FloorPitCenter.Y + 25f - u * 155f;
            float env = Mathf.Sin(u * Mathf.Pi);
            float rx = pm.Radius * Mathf.Lerp(0.85f, 1.35f, u);
            float ry = rx * 0.54f;
            DrawSoftEllipse(canvas, new Vector2(px, py), rx, ry, new Color(0.76f, 0.93f, 1.0f, pm.Alpha * env));
        }

        // 4. Cozy warm amber flickering railway wall sconces (4) + right-side brass trunk hand-lantern
        for (int i = 0; i < WallSconces.Length; i++)
        {
            Vector2 sc = WallSconces[i];
            float flick = 0.88f + 0.08f * Mathf.Sin(_time * 5.2f + i * 1.7f) + 0.04f * Mathf.Sin(_time * 9.6f - i * 2.3f);
            DrawSoftEllipse(canvas, sc, 128f * flick, 128f * flick, new Color(1.0f, 0.66f, 0.24f, 0.16f * flick));
            DrawSoftEllipse(canvas, sc, 44f * flick, 48f * flick, new Color(1.0f, 0.88f, 0.56f, 0.27f * flick));
            // Soft warm vertical light wash grazing the walnut timber pilaster below each sconce
            DrawSoftEllipse(canvas, sc + new Vector2(0f, 152f), 58f, 120f, new Color(1.0f, 0.64f, 0.22f, 0.055f * flick));
        }
        float lanFlick = 0.90f + 0.07f * Mathf.Sin(_time * 4.4f + 0.9f) + 0.03f * Mathf.Sin(_time * 10.1f);
        DrawSoftEllipse(canvas, TrunkLantern + new Vector2(0f, 18f), 240f * lanFlick, 146f * lanFlick, new Color(1.0f, 0.64f, 0.22f, 0.17f * lanFlick));
        DrawSoftEllipse(canvas, TrunkLantern, 72f * lanFlick, 72f * lanFlick, new Color(1.0f, 0.88f, 0.54f, 0.30f * lanFlick));

        // 5. Low drifting sub-zero cryo-mist rolling softly across the carriage floorboards
        for (int i = 0; i < CryoMistCount; i++)
        {
            ref readonly CryoMistWisp m = ref _cryoMist[i];
            float wx = -220f + Mathf.PosMod(m.BasePos.X + _time * m.SpeedX + 220f, 2360f);
            float wy = m.BasePos.Y + Mathf.Sin(_time * 0.55f + m.Phase) * 6f;
            float breath = 0.72f + 0.28f * Mathf.Sin(_time * 0.85f + m.Phase);
            DrawSoftEllipse(canvas, new Vector2(wx, wy), m.Width * 0.5f, m.Height * 0.5f, new Color(0.68f, 0.88f, 0.98f, m.Alpha * breath));
        }

        // 6. Gentle floating ice-crystal diamond dust & warm amber lantern motes
        for (int i = 0; i < IceDustCount; i++)
        {
            ref readonly IceDustMote d = ref _iceDust[i];
            float y = 90f + Mathf.PosMod(d.BasePos.Y - 90f + _time * d.SpeedY, 850f);
            float x = d.BasePos.X + Mathf.Sin(_time * 0.82f + d.Phase) * d.DriftAmp;
            float edgeFade = Mathf.Clamp((y - 90f) / 100f, 0f, 1f) * Mathf.Clamp((940f - y) / 120f, 0f, 1f);
            float twinkle = 0.52f + 0.48f * Mathf.Sin(_time * 2.9f + d.Phase * 2.0f);
            float a = d.Alpha * edgeFade * twinkle;
            if (a > 0.015f)
            {
                Color c = d.WarmAmber
                    ? new Color(1.0f, 0.86f, 0.54f, a * 0.85f)
                    : new Color(0.74f, 0.93f, 1.0f, a);
                canvas.DrawCircle(new Vector2(x, y), d.Size * 1.8f, new Color(c.R, c.G, c.B, c.A * 0.24f));
                canvas.DrawCircle(new Vector2(x, y), d.Size, c);
            }
        }
    }

    private void DrawSoftEllipse(Node2D canvas, Vector2 center, float rx, float ry, Color col)
    {
        if (_softGlowTex == null || col.A <= 0.001f)
            return;
        canvas.DrawTextureRect(_softGlowTex, new Rect2(center.X - rx, center.Y - ry, rx * 2f, ry * 2f), false, col);
    }

    private void DrawCrystalStar(Node2D canvas, Vector2 center, float radius, Color col)
    {
        DrawSoftEllipse(canvas, center, radius * 1.6f, radius * 1.6f, new Color(0.68f, 0.92f, 1.0f, col.A * 0.34f));
        canvas.DrawLine(center + new Vector2(-radius, 0f), center + new Vector2(radius, 0f), col, 1.7f, true);
        canvas.DrawLine(center + new Vector2(0f, -radius), center + new Vector2(0f, radius), col, 1.7f, true);
        float d = radius * 0.48f;
        Color diagCol = new(col.R, col.G, col.B, col.A * 0.65f);
        canvas.DrawLine(center + new Vector2(-d, -d), center + new Vector2(d, d), diagCol, 1.2f, true);
        canvas.DrawLine(center + new Vector2(-d, d), center + new Vector2(d, -d), diagCol, 1.2f, true);
    }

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
