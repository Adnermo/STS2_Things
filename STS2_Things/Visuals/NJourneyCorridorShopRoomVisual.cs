using System;
using Godot;
using STS2_Things.Audio;

namespace STS2_Things.Visuals;

/// <summary>
/// Pure-presentation dynamic atmosphere &amp; 3-mood sky-bridge background controller for Act 3 Journey
/// Corridor Line's Horizontal Open-Air Sky-Bridge Curio Pavilion Merchant Room
/// (《高塔天桥 · 横向露天廊桥古玩亭》).
/// Mounted inside <c>SceneContainer/BgContainer</c> with inverse vanilla scale/offset so
/// <c>%MerchantButton</c> (and any third-party merchant skin mod), <c>%CharacterContainer</c> (1P–4P heroes),
/// and <c>%ProceedButton</c> stay 100% untouched in their exact native coordinates.
/// Automatically synchronizes <see cref="JourneySkyMood"/> (<c>Daylight</c> / <c>Dusk</c> / <c>StarryNight</c>)
/// with <c>JourneyCorridorRestSitePatch.PickDeterministicCorridorMood</c>.
/// Zero run-RNG usage; zero per-frame allocations inside <c>_Draw</c>.
/// </summary>
public partial class NJourneyCorridorShopRoomVisual : Node2D
{
    public const string NodeName = "JourneyCorridorShopRoomVisual";
    public const string AssetDir = "res://images/rooms/journey_corridor_skybridge/";
    public const string BgTexturePath = AssetDir + "corridor_shop_room_bg.png";
    public const string SkyMaskTexturePath = AssetDir + "corridor_shop_sky_mask.png";
    public const string CloudTileTexturePath = "res://images/rooms/journey_corridor_rest_site/cloud_billow_tile.png";
    public const string BgShaderPath = "res://shaders/vfx/journey_corridor_shop_bg.gdshader";
    public const string SkyShaderPath = "res://shaders/vfx/journey_corridor_shop_sky.gdshader";

    private const float ParentBgScale = 1.01f;
    private static readonly Vector2 CanvasCoreOffset = new(320f, 48f);

    // Exact auto-detected 1920x1080 screen coordinates (from source_assets/merchant/corridor_skybridge/corridor_shop_layout.json)
    private static readonly Vector2 PierLantern = new(816.1f, 457.7f);
    private static readonly Vector2 CanopyLanternLeft = new(1134.3f, 378.2f);
    private static readonly Vector2 CanopyLanternRight = new(1512.4f, 358.8f);
    private static readonly Vector2 ObservatoryBeacon = new(363.5f, 336.5f);
    private static readonly Vector2 RugWarmPoolCenter = new(1334.0f, 750.0f);

    private const int ParapetMistCount = 14;
    private const int SkyMoteCount = 34;

    private struct CloudMistWisp
    {
        public Vector2 BasePos;
        public float SpeedX;
        public float Width;
        public float Height;
        public float Phase;
        public float Alpha;
    }

    private struct SkyMote
    {
        public Vector2 BasePos;
        public float SpeedX;
        public float SpeedY;
        public float DriftAmp;
        public float Phase;
        public float Size;
        public float Alpha;
        public bool WarmLanternTint;
    }

    private readonly CloudMistWisp[] _parapetMist = new CloudMistWisp[ParapetMistCount];
    private readonly SkyMote[] _skyMotes = new SkyMote[SkyMoteCount];

    private static GradientTexture2D? _sharedGlowTex;
    private static Shader? _sharedBgShader;
    private static Shader? _sharedSkyShader;

    private static readonly StringName ParamTimeSec = new("time_sec");
    private static readonly StringName ParamMoodWeights = new("mood_weights");
    private static readonly StringName ParamSkyMaskTex = new("sky_mask_tex");
    private static readonly StringName ParamCloudTileTex = new("cloud_tile_tex");

    private Texture2D? _bgTex;
    private Texture2D? _skyMaskTex;
    private Texture2D? _cloudTileTex;
    private GradientTexture2D? _softGlowTex;
    private ShaderMaterial? _bgMat;
    private ShaderMaterial? _skyMat;
    private Sprite2D? _bgSprite;
    private Sprite2D? _skyOverlaySprite;
    private Node2D? _vfxLayer;
    private AudioStreamPlayer? _ambiencePlayer;

    private float _time;
    private float _redrawAccum;
    private float _ambienceFade;
    private bool _ambienceEnabled = true;
    private bool _inventoryOpen;
    private ulong _visualHash = 0xC0441D07UL;
    private JourneySkyMood _mood = JourneySkyMood.Dusk;

    public bool HasAllAssetsLoaded =>
        _bgTex != null
        && _skyMaskTex != null
        && _cloudTileTex != null
        && _bgMat != null
        && _skyMat != null;

    public JourneySkyMood CurrentMood => _mood;

    public static Vector3 MoodToWeights(JourneySkyMood mood) => mood switch
    {
        JourneySkyMood.Daylight => new Vector3(1f, 0f, 0f),
        JourneySkyMood.StarryNight => new Vector3(0f, 0f, 1f),
        _ => new Vector3(0f, 1f, 0f),
    };

    public void ConfigureDeterminism(ulong seedHash, JourneySkyMood mood = JourneySkyMood.Dusk, bool enableAudio = true)
    {
        _visualHash = seedHash == 0 ? 0xC0441D07UL : seedHash;
        _mood = mood;
        _ambienceEnabled = enableAudio;
        InitParticles();
        ApplyVisualState(forceRedraw: true, dt: 0f);
        if (!enableAudio && _ambiencePlayer != null && IsInstanceValid(_ambiencePlayer))
            _ambiencePlayer.Stop();
    }

    public void SetMood(JourneySkyMood mood)
    {
        _mood = mood;
        ApplyVisualState(forceRedraw: true, dt: 0f);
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
            _ambiencePlayer.Stop();
    }

    public override void _Process(double delta)
    {
        Step((float)Math.Clamp(delta, 0.0, 0.05));
    }

    public void Step(float dt)
    {
        _time += dt;

        if (_ambienceEnabled && _ambiencePlayer != null && IsInstanceValid(_ambiencePlayer))
        {
            if (!_ambiencePlayer.Playing && _ambiencePlayer.Stream != null)
                _ambiencePlayer.Play();

            _ambienceFade = Mathf.MoveToward(_ambienceFade, 1f, dt / 0.90f);
            float baseDb = _inventoryOpen ? -16.5f : -20.5f;
            _ambiencePlayer.VolumeDb = Mathf.Lerp(-44f, baseDb, _ambienceFade);
        }

        ApplyVisualState(forceRedraw: false, dt: dt);
    }

    public void SetStateForProbe(float timeSec, JourneySkyMood mood)
    {
        _ambienceEnabled = false;
        if (_ambiencePlayer != null && IsInstanceValid(_ambiencePlayer))
            _ambiencePlayer.Stop();
        _time = Math.Max(0f, timeSec);
        _mood = mood;
        ApplyVisualState(forceRedraw: true, dt: 0f);
    }

    private void LoadResources()
    {
        if (ResourceLoader.Exists(BgTexturePath))
            _bgTex = ResourceLoader.Load<Texture2D>(BgTexturePath, null, ResourceLoader.CacheMode.Reuse);
        if (ResourceLoader.Exists(SkyMaskTexturePath))
            _skyMaskTex = ResourceLoader.Load<Texture2D>(SkyMaskTexturePath, null, ResourceLoader.CacheMode.Reuse);
        if (ResourceLoader.Exists(CloudTileTexturePath))
            _cloudTileTex = ResourceLoader.Load<Texture2D>(CloudTileTexturePath, null, ResourceLoader.CacheMode.Reuse);

        if ((_sharedBgShader == null || !GodotObject.IsInstanceValid(_sharedBgShader)) && ResourceLoader.Exists(BgShaderPath))
            _sharedBgShader = ResourceLoader.Load<Shader>(BgShaderPath, null, ResourceLoader.CacheMode.Reuse);

        if (_sharedBgShader != null && GodotObject.IsInstanceValid(_sharedBgShader))
        {
            _bgMat = new ShaderMaterial { Shader = _sharedBgShader };
            _bgMat.SetShaderParameter(ParamTimeSec, 0f);
            _bgMat.SetShaderParameter(ParamMoodWeights, MoodToWeights(_mood));
            if (_skyMaskTex != null) _bgMat.SetShaderParameter(ParamSkyMaskTex, _skyMaskTex);
        }

        if ((_sharedSkyShader == null || !GodotObject.IsInstanceValid(_sharedSkyShader)) && ResourceLoader.Exists(SkyShaderPath))
            _sharedSkyShader = ResourceLoader.Load<Shader>(SkyShaderPath, null, ResourceLoader.CacheMode.Reuse);

        if (_sharedSkyShader != null && GodotObject.IsInstanceValid(_sharedSkyShader))
        {
            _skyMat = new ShaderMaterial { Shader = _sharedSkyShader };
            _skyMat.SetShaderParameter(ParamTimeSec, 0f);
            _skyMat.SetShaderParameter(ParamMoodWeights, MoodToWeights(_mood));
            if (_skyMaskTex != null) _skyMat.SetShaderParameter(ParamSkyMaskTex, _skyMaskTex);
            if (_cloudTileTex != null) _skyMat.SetShaderParameter(ParamCloudTileTex, _cloudTileTex);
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
        _bgSprite = new Sprite2D
        {
            Name = "CorridorViaductBg",
            Texture = _bgTex,
            Centered = false,
            Position = -CanvasCoreOffset,
            Material = _bgMat,
        };
        AddChild(_bgSprite);

        _skyOverlaySprite = new Sprite2D
        {
            Name = "CorridorSkyCloudOverlay",
            Texture = _bgTex,
            Centered = false,
            Position = -CanvasCoreOffset,
            Material = _skyMat,
        };
        AddChild(_skyOverlaySprite);

        _vfxLayer = new DrawProxyNode(DrawSkybridgeAtmosphere)
        {
            Name = "CorridorSkybridgeAtmosphereVfx",
            Position = Vector2.Zero,
        };
        AddChild(_vfxLayer);

        if (_ambienceEnabled && ResourceLoader.Exists(ThingsSfx.CorridorShopAmbience))
        {
            AudioStream? stream = ResourceLoader.Load<AudioStream>(ThingsSfx.CorridorShopAmbience, null, ResourceLoader.CacheMode.Reuse);
            if (stream != null)
            {
                _ambiencePlayer = new AudioStreamPlayer
                {
                    Name = "CorridorShopAmbiencePlayer",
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

        // Soft cloud-sea mist wisps curling gently across the broken stone parapet notches & lower bridge edges
        for (int i = 0; i < ParapetMistCount; i++)
        {
            bool lowerEdge = i >= 9;
            _parapetMist[i] = new CloudMistWisp
            {
                BasePos = new Vector2(
                    Mathf.Lerp(-120f, 2040f, (i + NextFloat(ref s) * 0.7f) / ParapetMistCount),
                    lowerEdge ? Mathf.Lerp(910f, 1055f, NextFloat(ref s)) : Mathf.Lerp(538f, 646f, NextFloat(ref s))),
                SpeedX = Mathf.Lerp(14f, 34f, NextFloat(ref s)),
                Width = Mathf.Lerp(260f, 480f, NextFloat(ref s)),
                Height = Mathf.Lerp(62f, 118f, NextFloat(ref s)),
                Phase = NextFloat(ref s) * Mathf.Tau,
                Alpha = lowerEdge ? Mathf.Lerp(0.055f, 0.095f, NextFloat(ref s)) : Mathf.Lerp(0.065f, 0.115f, NextFloat(ref s)),
            };
        }

        // Calm high-altitude sky-bridge dust motes & warm lantern-lit embers drifting peacefully left-to-right
        for (int i = 0; i < SkyMoteCount; i++)
        {
            bool nearPavilion = i % 3 == 0;
            _skyMotes[i] = new SkyMote
            {
                BasePos = nearPavilion
                    ? new Vector2(Mathf.Lerp(700f, 1780f, NextFloat(ref s)), Mathf.Lerp(260f, 760f, NextFloat(ref s)))
                    : new Vector2(Mathf.Lerp(60f, 1860f, NextFloat(ref s)), Mathf.Lerp(160f, 820f, NextFloat(ref s))),
                SpeedX = Mathf.Lerp(11f, 26f, NextFloat(ref s)),
                SpeedY = Mathf.Lerp(-8f, 5f, NextFloat(ref s)),
                DriftAmp = Mathf.Lerp(8f, 22f, NextFloat(ref s)),
                Phase = NextFloat(ref s) * Mathf.Tau,
                Size = Mathf.Lerp(2.0f, 4.4f, NextFloat(ref s)),
                Alpha = Mathf.Lerp(0.18f, 0.42f, NextFloat(ref s)),
                WarmLanternTint = nearPavilion,
            };
        }
    }

    private void ApplyVisualState(bool forceRedraw, float dt)
    {
        Vector3 mw = MoodToWeights(_mood);
        if (_bgMat != null)
        {
            _bgMat.SetShaderParameter(ParamTimeSec, _time);
            _bgMat.SetShaderParameter(ParamMoodWeights, mw);
        }
        if (_skyMat != null)
        {
            _skyMat.SetShaderParameter(ParamTimeSec, _time);
            _skyMat.SetShaderParameter(ParamMoodWeights, mw);
        }

        _redrawAccum += dt;
        if (forceRedraw || _redrawAccum >= 1f / 30f)
        {
            _redrawAccum = 0f;
            _vfxLayer?.QueueRedraw();
        }
    }

    private void DrawSkybridgeAtmosphere(Node2D canvas)
    {
        if (_softGlowTex == null)
            return;

        float lanternScale = _mood switch
        {
            JourneySkyMood.Daylight => 0.62f,
            JourneySkyMood.StarryNight => 1.24f,
            _ => 1.00f,
        };

        // 1. Warm cozy brass lantern halos (Pier lantern + 2 hanging pavilion lanterns)
        DrawLanternHalo(canvas, PierLantern, 108f, 0.24f * lanternScale, _time * 4.3f + 0.4f);
        DrawLanternHalo(canvas, CanopyLanternLeft, 128f, 0.27f * lanternScale, _time * 4.8f + 1.9f);
        DrawLanternHalo(canvas, CanopyLanternRight, 118f, 0.25f * lanternScale, _time * 4.5f + 3.4f);

        // Soft warm pool spilled gently across the woven curio carpet beneath the canopy lanterns
        float rugBreath = 0.88f + 0.12f * MathF.Sin(_time * 2.1f + 0.7f);
        DrawGlow(canvas, RugWarmPoolCenter, 390f, 130f, new Color(1.0f, 0.72f, 0.36f, 0.085f * lanternScale * rugBreath));

        // 2. Distant Shattered Sky-Observatory Dome warm beacon pulse (serene lighthouse in the cloud sea!)
        float beaconGain = _mood switch
        {
            JourneySkyMood.Daylight => 0.22f,
            JourneySkyMood.StarryNight => 1.15f,
            _ => 0.78f,
        };
        float beaconPulse = 0.78f + 0.22f * MathF.Sin(_time * 1.6f + 1.2f);
        DrawGlow(canvas, ObservatoryBeacon, 96f, 112f, new Color(1.0f, 0.78f, 0.40f, 0.16f * beaconGain * beaconPulse));
        DrawGlow(canvas, ObservatoryBeacon, 34f, 44f, new Color(1.0f, 0.92f, 0.68f, 0.24f * beaconGain * beaconPulse));

        // 3. Soft living cloud-sea mist wisps curling lazily across the broken parapet notches & bridge edges
        Color mistColor = _mood switch
        {
            JourneySkyMood.Daylight => new Color(0.95f, 0.96f, 0.99f, 1f),
            JourneySkyMood.StarryNight => new Color(0.32f, 0.42f, 0.68f, 1f),
            _ => new Color(0.74f, 0.70f, 0.84f, 1f),
        };
        for (int i = 0; i < ParapetMistCount; i++)
        {
            ref readonly CloudMistWisp w = ref _parapetMist[i];
            float x = PositiveMod(w.BasePos.X + _time * w.SpeedX + 260f, 2440f) - 260f;
            float y = w.BasePos.Y + MathF.Sin(_time * 0.52f + w.Phase) * 9f;
            float env = 0.72f + 0.28f * MathF.Sin(_time * 0.45f + w.Phase * 1.3f);
            DrawGlow(canvas, new Vector2(x, y), w.Width, w.Height, new Color(mistColor.R, mistColor.G, mistColor.B, w.Alpha * env));
        }

        // 4. High-altitude sky-bridge atmospheric motes drifting peacefully left-to-right
        Color ambientMote = _mood switch
        {
            JourneySkyMood.Daylight => new Color(1.00f, 0.96f, 0.84f, 1f),
            JourneySkyMood.StarryNight => new Color(0.72f, 0.86f, 1.00f, 1f),
            _ => new Color(1.00f, 0.84f, 0.66f, 1f),
        };
        Color warmMote = new(1.00f, 0.86f, 0.50f, 1f);
        for (int i = 0; i < SkyMoteCount; i++)
        {
            ref readonly SkyMote m = ref _skyMotes[i];
            float x = PositiveMod(m.BasePos.X + _time * m.SpeedX, 1980f) - 30f;
            float y = PositiveMod(m.BasePos.Y + _time * m.SpeedY + MathF.Sin(_time * 0.95f + m.Phase) * m.DriftAmp, 840f) + 90f;
            float twinkle = 0.42f + 0.58f * MathF.Sin(_time * 2.2f + m.Phase * 2.1f);
            Color c = m.WarmLanternTint ? warmMote : ambientMote;
            float a = m.Alpha * twinkle;
            DrawGlow(canvas, new Vector2(x, y), m.Size * 5.2f, m.Size * 5.2f, new Color(c.R, c.G, c.B, a * 0.34f));
            canvas.DrawCircle(new Vector2(x, y), m.Size * 0.58f, new Color(c.R, c.G, c.B, a * 0.88f));
        }
    }

    private void DrawLanternHalo(Node2D canvas, Vector2 pos, float radius, float alpha, float phase)
    {
        float flick = 0.88f + 0.08f * MathF.Sin(phase) + 0.04f * MathF.Sin(phase * 1.9f);
        DrawGlow(canvas, pos, radius * 2.4f, radius * 2.1f, new Color(1.0f, 0.68f, 0.28f, alpha * 0.42f * flick));
        DrawGlow(canvas, pos, radius * 1.05f, radius * 1.05f, new Color(1.0f, 0.86f, 0.50f, alpha * 0.72f * flick));
    }

    private void DrawGlow(Node2D canvas, Vector2 center, float w, float h, Color tint)
    {
        if (_softGlowTex == null || tint.A <= 0.002f)
            return;
        canvas.DrawTextureRect(_softGlowTex, new Rect2(center.X - w * 0.5f, center.Y - h * 0.5f, w, h), false, tint);
    }

    private static float PositiveMod(float value, float period)
    {
        float r = value % period;
        return r < 0f ? r + period : r;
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
