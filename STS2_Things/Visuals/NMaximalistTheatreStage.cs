using System;
using System.Collections.Generic;
using Godot;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Living 60 FPS Maximalist Gothic Stained-Glass × Illuminated Manuscript × Sainte-Chapelle cathedral stage
/// + refined 8-fold kaleidoscope rose-window morph wave-front shimmer mounted inside
/// <see cref="NJourneyCorridorBackground"/> whenever Maximalist Form
/// (<see cref="ImaginationCorridorStyleSpec.MotionModeMaximalist"/>) is active or transitioning.
///
/// Composes genuine museum-grade cathedral light, floor caustics &amp; micro-motion with zero sticker clutter:
///   - Sky Layer (<see cref="NMaximalistSkyBackdropProps"/>, strictly behind the 4 Gothic windows):
///       * Delicate softly luminous golden celestial aureole + fine rotating hair-thin astrolabe compass arcs
///         centered on Arch #3's Sainte-Chapelle Rose Window (<c>uv = 0.625, 0.242</c>, subtle translucent
///         <c>alpha &lt;= 0.28</c> so the painted stained-glass rose window stays 100% crisp)
///       * 4 small gossamer jewel butterflies (<c>maximalist_butterfly.png</c>) drifting gently behind the 4 lancets
///   - Cathedral Stained-Glass Light, Projected Floor Caustics &amp; Exact Candlelight Layer
///     (<see cref="NMaximalistStainedLightLayer"/>, behind upper-wall props &amp; actors):
///       * Dreamy softly feathered volumetric stained-glass god-rays streaming from all 4 arches
///         (sapphire-indigo, emerald-teal, warm radiant amber-rose-gold, amethyst-turquoise; <c>alpha 0.045..0.115</c>)
///       * Flat perspective-projected stained-glass rose-window caustic pools on the inlaid marble floor below
///         all 4 Gothic windows (<c>y = 0.54..0.77</c>, strictly convex quads/petal wedges, <c>alpha 0.07..0.15</c>)
///       * Pixel-locked organic candlelight flicker at the exact V2 6 pillar table lanterns
///         (<c>x = [0.205, 0.283, 0.464, 0.536, 0.717, 0.796], y = 0.309</c>) and 4 hanging arch apex lanterns
///         (<c>x = [0.114, 0.371, 0.624, 0.881], y = 0.012</c>) with soft downward amber chandelier cones
///       * 48 illuminated-manuscript drifting gold-leaf dust motes (<c>1.4..3.5px</c>, <c>y = 0.08..0.82</c>)
///   - Upper-Wall Stage Layer (<see cref="NMaximalistStageProps"/>, strictly <c>y = 0.17..0.34</c>):
///       * ONLY 4 delicate gossamer stained-glass butterflies emerging near sunlit upper arch shafts
///         (zero redundant astrolabes/phials/crests overlapping pillar niches or Arch #3's rose window)
///       * Subtle tiny floating gold-leaf filigree glint sparkles
///   - Kaleidoscope Morph Wave-Front Cascade (<c>MaximalistWaveFrontProps</c>):
///       * 22 lightweight gossamer riders (jewel butterflies, gilded scroll slivers &amp; fine filigree crest glints,
///         refined scale <c>0.20..0.34</c>, translucent <c>alpha 0.48..0.72</c>) surging along the 8-fold wave front!
/// </summary>
public sealed class NMaximalistTheatreStage
{
    public const string SkyHostName = "MaximalistSkyTheatreProps";
    public const string WallHostName = "MaximalistWallTheatreProps";
    public const string WaveFrontHostName = "MaximalistWaveFrontProps";

    public const string RoseHaloTexPath = "res://images/vfx/imagination_beast/maximalist/maximalist_rose_halo.png";
    public const string ButterflyTexPath = "res://images/vfx/imagination_beast/maximalist/maximalist_butterfly.png";
    public const string AstrolabeTexPath = "res://images/vfx/imagination_beast/maximalist/maximalist_astrolabe.png";
    public const string AlchemyPhialTexPath = "res://images/vfx/imagination_beast/maximalist/maximalist_alchemy_phial.png";
    public const string GildedSlashTexPath = "res://images/vfx/imagination_beast/maximalist/maximalist_gilded_slash.png";
    public const string IlluminatedCrestTexPath = "res://images/vfx/imagination_beast/maximalist/maximalist_illuminated_crest.png";

    public static readonly string[] AllTheatreAssetPaths =
    [
        RoseHaloTexPath,
        ButterflyTexPath,
        AstrolabeTexPath,
        AlchemyPhialTexPath,
        GildedSlashTexPath,
        IlluminatedCrestTexPath,
    ];

    private enum RiderKind
    {
        Butterfly,
        GildedSlash,
        IlluminatedCrest,
    }

    private sealed class WaveRiderProp
    {
        public required TextureRect Node { get; init; }
        public required RiderKind Kind { get; init; }
        public required float AngleRad { get; init; }
        public required float RadialBias { get; init; }
        public required float BaseSpin { get; init; }
        public required float Phase { get; init; }
        public required float ScaleMul { get; init; }
        public required float BaseAlpha { get; init; }
    }

    private Control? _skyHost;
    private Control? _wallHost;
    private Control? _waveFrontHost;
    private NMaximalistSkyBackdropProps? _skyBackdropProps;
    private NMaximalistStainedLightLayer? _lightLayer;
    private NMaximalistStageProps? _stageProps;
    private Control? _boundSegment;
    private TextureRect? _boundInterior;
    private readonly List<WaveRiderProp> _waveRiders = new();
    private bool _built;

    public bool IsMounted =>
        _built &&
        _wallHost != null &&
        GodotObject.IsInstanceValid(_wallHost);

    public int ActivePropCount =>
        (_skyBackdropProps != null && GodotObject.IsInstanceValid(_skyBackdropProps) ? _skyBackdropProps.PropCount : 0) +
        (_lightLayer != null && GodotObject.IsInstanceValid(_lightLayer) ? _lightLayer.EmitterCount : 0) +
        (_stageProps != null && GodotObject.IsInstanceValid(_stageProps) ? _stageProps.PropCount : 0);

    public int WaveRiderCount => _waveRiders.Count;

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
        _skyBackdropProps = null;
        _lightLayer = null;
        _stageProps = null;
        _boundSegment = null;
        _boundInterior = null;
        _waveRiders.Clear();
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

        // 1. Sky Theatre Host: strictly BEHIND CorridorInterior so the celestial aureole, astrolabe arcs &
        //    gossamer jewel butterflies glide smoothly behind the 4 Gothic lancet panes!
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

        _skyBackdropProps = new NMaximalistSkyBackdropProps
        {
            Name = "MaximalistSkyBackdropProps",
            Position = Vector2.Zero,
            Size = segSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _skyHost.AddChild(_skyBackdropProps);
        _skyBackdropProps.Build(segSize);

        // 2. Wall Theatre Host: directly ABOVE CorridorInterior (strictly behind combat actors!).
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

        // 3. Kaleidoscope Morph Wave-Front Cascade Host: surges cleanly along the 8-fold rose-window frontier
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

        // 4. Stained-Glass Volumetric God-Rays, Projected Floor Caustics, Exact Candlelight & 48 Gold Dust Motes
        //    mounted at index 0 inside _wallHost (behind sunlit wall butterflies & combat actors!)
        _lightLayer = new NMaximalistStainedLightLayer
        {
            Name = "MaximalistStainedLightLayer",
            Position = Vector2.Zero,
            Size = segSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _wallHost.AddChild(_lightLayer);

        // 5. Upper-Wall Sunlit Butterflies & Micro Gold-Leaf Glint Sparkles (zero redundant wall stickers!)
        _stageProps = new NMaximalistStageProps
        {
            Name = "MaximalistStageProps",
            Position = Vector2.Zero,
            Size = segSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _wallHost.AddChild(_stageProps);
        _stageProps.Build(segSize);

        BuildWaveFrontCascade();
        _built = true;
    }

    private void BuildWaveFrontCascade()
    {
        if (_waveFrontHost == null)
            return;

        // 22 lightweight gossamer riders (jewel butterflies, gilded scroll slivers & filigree crest glints)
        // at refined smaller scale (0.20..0.34) and luminous translucency (0.48..0.72) — floating light, never stickers!
        (string Path, RiderKind Kind, Vector2 NativeSize, float BaseScale, float BaseAlpha)[] riderPattern =
        [
            (ButterflyTexPath,        RiderKind.Butterfly,        new(256f, 200f), 0.25f, 0.68f),
            (GildedSlashTexPath,      RiderKind.GildedSlash,      new(320f, 256f), 0.30f, 0.60f),
            (ButterflyTexPath,        RiderKind.Butterfly,        new(256f, 200f), 0.22f, 0.64f),
            (IlluminatedCrestTexPath, RiderKind.IlluminatedCrest, new(256f, 256f), 0.22f, 0.52f),
            (GildedSlashTexPath,      RiderKind.GildedSlash,      new(320f, 256f), 0.27f, 0.56f),
            (ButterflyTexPath,        RiderKind.Butterfly,        new(256f, 200f), 0.28f, 0.70f),
        ];

        const int count = 22;
        for (int i = 0; i < count; i++)
        {
            var (path, kind, nativeSize, baseScale, baseAlpha) = riderPattern[i % riderPattern.Length];
            Texture2D? tex = LoadTex(path);
            if (tex == null)
                continue;

            var rect = new TextureRect
            {
                Texture = tex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Size = nativeSize,
                PivotOffset = nativeSize * 0.5f,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Visible = false,
            };
            _waveFrontHost.AddChild(rect);

            float ang = -MathF.PI + (i + 0.18f * ((i * 5) % 3 - 1)) * (MathF.Tau / count);
            float radialBias = ((i * 7) % 7 - 3) * 0.011f;
            float scaleJitter = ((i % 3) - 1) * 0.022f;
            float alphaJitter = ((i % 4) - 1.5f) * 0.025f;
            _waveRiders.Add(new WaveRiderProp
            {
                Node = rect,
                Kind = kind,
                AngleRad = ang,
                RadialBias = radialBias,
                BaseSpin = ((i % 2) == 0 ? 1f : -1f) * (0.36f + (i % 4) * 0.12f),
                Phase = i * 0.94f,
                ScaleMul = Mathf.Clamp(baseScale + scaleJitter, 0.20f, 0.34f),
                BaseAlpha = Mathf.Clamp(baseAlpha + alphaJitter, 0.48f, 0.72f),
            });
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
        if (!IsMounted)
            return;

        bool targetIsMaximalist = ImaginationCorridorStyleSpec.IsMaximalistMotionMode(targetMotionMode);
        bool prevIsMaximalist = ImaginationCorridorStyleSpec.IsMaximalistMotionMode(prevMotionMode);
        bool anyVisible = paintProgress > 0.05f && (targetIsMaximalist || (waveActive && prevIsMaximalist));
        bool skyVisible = anyVisible && !isFullWorld;
        bool wallVisible = anyVisible && (!isFullWorld || waveActive || paintProgress > 0.25f);
        if (_skyHost != null && GodotObject.IsInstanceValid(_skyHost) && _skyHost.Visible != skyVisible)
            _skyHost.Visible = skyVisible;
        if (_wallHost != null && GodotObject.IsInstanceValid(_wallHost) && _wallHost.Visible != wallVisible)
            _wallHost.Visible = wallVisible;

        // Run kaleidoscope rose-window wave-front cascade whenever Maximalist owns the morph frontier!
        bool maximalistWaveRunning = waveActive && (waveSdfMode switch
        {
            1 => prevIsMaximalist,
            >= 2 => false,
            _ => targetIsMaximalist || (targetMotionMode < 0.5f && prevIsMaximalist),
        });
        if (_waveFrontHost != null && GodotObject.IsInstanceValid(_waveFrontHost) && _waveFrontHost.Visible != maximalistWaveRunning)
            _waveFrontHost.Visible = maximalistWaveRunning;

        if (!skyVisible && _skyBackdropProps != null && GodotObject.IsInstanceValid(_skyBackdropProps))
            _skyBackdropProps.MarkHidden();
        if (!wallVisible)
        {
            if (_lightLayer != null && GodotObject.IsInstanceValid(_lightLayer))
                _lightLayer.MarkHidden();
            if (_stageProps != null && GodotObject.IsInstanceValid(_stageProps))
                _stageProps.MarkHidden();
        }

        if (!skyVisible && !wallVisible && !maximalistWaveRunning)
            return;

        float t = timeSeconds;
        Vector2 hostSize = _wallHost!.Size;

        float maxDx = MathF.Max(waveOriginUv.X, 1.0f - waveOriginUv.X) * 2.133333f;
        float maxDy = MathF.Max(waveOriginUv.Y, 1.0f - waveOriginUv.Y);
        float maxFront = MathF.Sqrt(maxDx * maxDx + maxDy * maxDy) + 0.24f;

        float targetW = targetIsMaximalist ? 1.0f : 0.0f;
        float prevW = prevIsMaximalist ? 1.0f : 0.0f;

        if (skyVisible || wallVisible)
        {
            float layerPresence = waveActive
                ? Mathf.Lerp(prevW, targetW, Mathf.SmoothStep(0.08f, 0.86f, waveProgress))
                : targetW * (isFullWorld
                    ? Mathf.SmoothStep(0.25f, 0.90f, paintProgress)
                    : Mathf.Clamp((paintProgress - 0.08f) / 0.28f, 0f, 1f));

            if (skyVisible && _skyBackdropProps != null && GodotObject.IsInstanceValid(_skyBackdropProps))
            {
                _skyBackdropProps.SyncState(t, layerPresence, hostSize, waveActive, waveProgress, waveOriginUv, maxFront, prevW, targetW, paintProgress);
            }

            if (wallVisible && _lightLayer != null && GodotObject.IsInstanceValid(_lightLayer))
            {
                _lightLayer.SyncState(t, layerPresence, hostSize, isFullWorld);
            }

            if (wallVisible && _stageProps != null && GodotObject.IsInstanceValid(_stageProps))
            {
                _stageProps.SyncState(t, layerPresence, hostSize, waveActive, waveProgress, waveOriginUv, maxFront, prevW, targetW, paintProgress, isFullWorld);
            }
        }

        if (maximalistWaveRunning)
        {
            float wp = Mathf.Clamp(waveProgress, 0f, 1f);
            float env = Mathf.SmoothStep(0.0f, 0.08f, wp) * (1.0f - Mathf.SmoothStep(0.84f, 1.0f, wp));

            for (int i = 0; i < _waveRiders.Count; i++)
            {
                WaveRiderProp r = _waveRiders[i];
                if (!GodotObject.IsInstanceValid(r.Node))
                    continue;

                if (env <= 0.01f)
                {
                    if (r.Node.Visible)
                        r.Node.Visible = false;
                    continue;
                }

                // Track the exact 8-fold scalloped Gothic rose-window radius of eval_corridor_maximalist_kaleidoscope_sd()!
                float swell = EvalMaximalistKaleidoscopeSwell(r.AngleRad, wp);
                float radius = wp * maxFront + swell + r.RadialBias + (targetIsMaximalist ? -0.010f : 0.014f);
                if (radius < 0.03f)
                {
                    if (r.Node.Visible)
                        r.Node.Visible = false;
                    continue;
                }

                (float sinAng, float cosAng) = MathF.SinCos(r.AngleRad);
                float uvX = waveOriginUv.X + (cosAng * radius) / 2.133333f;
                float uvY = waveOriginUv.Y + sinAng * radius;
                if (uvX < -0.08f || uvX > 1.08f || uvY < -0.08f || uvY > 1.08f)
                {
                    if (r.Node.Visible)
                        r.Node.Visible = false;
                    continue;
                }

                if (!r.Node.Visible)
                    r.Node.Visible = true;
                Vector2 piv = r.Node.PivotOffset;
                float driftX = MathF.Sin(t * 2.3f + r.Phase) * 9f;
                float driftY = MathF.Cos(t * 2.0f + r.Phase) * 8f - wp * 10f;
                r.Node.Position = new Vector2(uvX * hostSize.X - piv.X + driftX, uvY * hostSize.Y - piv.Y + driftY);

                float shimmer = 0.88f + 0.12f * MathF.Sin(t * 4.4f + r.Phase);
                float pulseScale = 0.90f + 0.14f * MathF.Sin(wp * MathF.PI);

                switch (r.Kind)
                {
                    case RiderKind.Butterfly:
                    {
                        bool facingLeft = cosAng < 0f;
                        if (r.Node.FlipH != facingLeft)
                            r.Node.FlipH = facingLeft;
                        r.Node.Rotation = MathF.Sin(t * 4.6f + r.Phase) * 0.22f;
                        float wingFlap = 0.74f + 0.26f * MathF.Sin(t * 11.8f + r.Phase);
                        float sc = Mathf.Clamp(r.ScaleMul * pulseScale, 0.20f, 0.34f);
                        r.Node.Scale = new Vector2(sc * (0.93f + 0.07f * wingFlap), sc * wingFlap);
                        float alpha = Mathf.Clamp(r.BaseAlpha * shimmer, 0.48f, 0.72f) * env;
                        r.Node.Modulate = new Color(1.00f, 0.96f, 0.86f, alpha);
                        break;
                    }

                    case RiderKind.GildedSlash:
                    {
                        r.Node.Rotation = r.AngleRad + MathF.PI * 0.5f + MathF.Sin(t * 2.5f + r.Phase) * 0.12f;
                        float sc = Mathf.Clamp(r.ScaleMul * pulseScale, 0.20f, 0.34f);
                        r.Node.Scale = new Vector2(sc, sc * 0.88f);
                        float alpha = Mathf.Clamp(r.BaseAlpha * shimmer, 0.48f, 0.72f) * env;
                        r.Node.Modulate = new Color(1.00f, 0.94f, 0.76f, alpha);
                        break;
                    }

                    default: // IlluminatedCrest filigree glint
                    {
                        r.Node.Rotation = MathF.Sin(t * 2.1f + r.Phase) * 0.18f + t * r.BaseSpin * 0.15f;
                        float sc = Mathf.Clamp(r.ScaleMul * pulseScale, 0.20f, 0.34f);
                        r.Node.Scale = new Vector2(sc, sc);
                        float alpha = Mathf.Clamp(r.BaseAlpha * shimmer, 0.48f, 0.72f) * env;
                        r.Node.Modulate = new Color(1.00f, 0.95f, 0.78f, alpha);
                        break;
                    }
                }
            }
        }
    }

    internal static float EvalMaximalistKaleidoscopeSwell(float ang, float wp)
    {
        float spinAng = ang + wp * 0.58f;
        float rosette = (MathF.Cos(8.0f * spinAng) + 0.45f * MathF.Cos(16.0f * spinAng)) * 0.042f;
        float lancetCusp = MathF.Abs(MathF.Sin(8.0f * spinAng)) * 0.016f;
        return rosette + lancetCusp;
    }

    internal static float EvaluatePropPresence(
        Vector2 baseUv,
        bool waveActive,
        float waveProgress,
        Vector2 waveOriginUv,
        float maxFront,
        float prevW,
        float targetW,
        float paintProgress,
        bool isFullWorld = false)
    {
        if (waveActive)
        {
            Vector2 rel = new((baseUv.X - waveOriginUv.X) * 2.133333f, baseUv.Y - waveOriginUv.Y);
            float dist = rel.Length();
            float ang = MathF.Atan2(rel.Y, rel.X);
            float front = waveProgress * maxFront + EvalMaximalistKaleidoscopeSwell(ang, waveProgress);
            float crossed = Mathf.Clamp((front - dist + 0.06f) / 0.14f, 0f, 1f);
            return Mathf.Lerp(prevW, targetW, crossed);
        }

        return targetW * (isFullWorld
            ? Mathf.SmoothStep(0.25f, 0.90f, paintProgress)
            : Mathf.Clamp((paintProgress - 0.10f) / 0.30f, 0f, 1f));
    }

    internal static Texture2D? LoadTex(string path) =>
        ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
}

/// <summary>
/// Sky backdrop layer mounted strictly behind <c>CorridorInterior</c> (visible through the 4 Gothic lancets):
///   - Delicate softly luminous golden celestial aureole + fine rotating hair-thin astrolabe compass arcs
///     centered on Arch #3's Sainte-Chapelle Rose Window (<c>uv = 0.625, 0.242</c>, subtle translucent
///     <c>alpha &lt;= 0.28</c> so the newly painted rose window stays 100% razor-crisp!)
///   - 4 small gossamer jewel butterflies (<c>maximalist_butterfly.png</c>, refined scale, <c>alpha 0.62..0.80</c>)
///     drifting gently behind the 4 Gothic lancet panes!
/// </summary>
public partial class NMaximalistSkyBackdropProps : Control
{
    private sealed class SkyButterflyEntry
    {
        public required TextureRect Node { get; init; }
        public required Vector2 BaseUv { get; init; }
        public required float BaseScale { get; init; }
        public required float BaseAlpha { get; init; }
        public required float Phase { get; init; }
        public required float Speed { get; init; }
        public required float Amplitude { get; init; }
        public required bool FlipH { get; init; }
    }

    private static readonly Color ChampagneGold = new(1.00f, 0.918f, 0.627f, 1.0f);
    private static readonly Color SunAmber = new(0.98f, 0.72f, 0.28f, 1.0f);
    private static readonly Color AntiqueBrass = new(0.88f, 0.72f, 0.36f, 1.0f);
    private static readonly Color RoseTint = new(0.92f, 0.42f, 0.48f, 1.0f);
    private static readonly Color IvoryHighlight = new(1.00f, 0.98f, 0.88f, 1.0f);

    private readonly List<SkyButterflyEntry> _entries = new();
    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1536, 6144);
    private readonly Vector2[] _tickPts = new Vector2[32];
    private float _t;
    private float _presence;
    private bool _hasDrawnFrame;
    private float _lastDrawnTime;
    private float _lastDrawnPresence;
    private bool _lastWaveActive;
    private float _lastWaveProgress;
    private bool _lastDrawnLowPerf;

    public int PropCount => _entries.Count;

    public override void _Ready()
    {
        // Driven exclusively via SyncState() from NMaximalistTheatreStage.Sync().
        SetProcess(false);
        SetPhysicsProcess(false);
    }

    internal void MarkHidden()
    {
        _presence = 0f;
        _hasDrawnFrame = false;
    }

    public void Build(Vector2 segSize)
    {
        _entries.Clear();
        Size = segSize;

        // 4 small gossamer jewel butterflies drifting gently behind the 4 Gothic lancet panes!
        // Refined scale (0.17..0.21 of native 256x200) & translucent luminous alpha (0.62..0.80).
        (Vector2 Uv, float Scale, float Alpha, float Phase, float Speed, float Amp, bool FlipH)[] specs =
        [
            (new(0.114f, 0.228f), 0.20f, 0.70f, 0.35f,  0.016f, 11.0f, false),
            (new(0.371f, 0.172f), 0.18f, 0.65f, 1.90f,  0.014f,  9.5f, false),
            (new(0.662f, 0.158f), 0.19f, 0.76f, 3.30f,  0.017f,  9.0f, false),
            (new(0.881f, 0.196f), 0.17f, 0.68f, 4.70f, -0.015f, 10.0f, true),
        ];

        Texture2D? tex = NMaximalistTheatreStage.LoadTex(NMaximalistTheatreStage.ButterflyTexPath);
        if (tex == null)
            return;

        Vector2 nativeSize = new(256f, 200f);
        Vector2 piv = nativeSize * 0.5f;

        for (int i = 0; i < specs.Length; i++)
        {
            var (uv, sc, alpha, phase, speed, amp, flipH) = specs[i];
            var rect = new TextureRect
            {
                Texture = tex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Position = new Vector2(uv.X * Size.X - piv.X, uv.Y * Size.Y - piv.Y),
                Size = nativeSize,
                PivotOffset = piv,
                Scale = new Vector2(sc, sc),
                FlipH = flipH,
                MouseFilter = MouseFilterEnum.Ignore,
                Modulate = new Color(1.00f, 0.96f, 0.88f, alpha),
            };
            AddChild(rect);
            _entries.Add(new SkyButterflyEntry
            {
                Node = rect,
                BaseUv = uv,
                BaseScale = sc,
                BaseAlpha = alpha,
                Phase = phase,
                Speed = speed,
                Amplitude = amp,
                FlipH = flipH,
            });
        }
    }

    public void SyncState(
        float t,
        float layerPresence,
        Vector2 hostSize,
        bool waveActive,
        float waveProgress,
        Vector2 waveOriginUv,
        float maxFront,
        float prevW,
        float targetW,
        float paintProgress)
    {
        _t = t;
        _presence = Mathf.Clamp(layerPresence, 0f, 1f);
        bool sizeChanged = Size != hostSize;
        if (sizeChanged)
            Size = hostSize;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        if (lowPerf &&
            _hasDrawnFrame &&
            !sizeChanged &&
            lowPerf == _lastDrawnLowPerf &&
            waveActive == _lastWaveActive &&
            t > 0f &&
            t >= _lastDrawnTime &&
            (t - _lastDrawnTime) < (NRealismTheatreStage.LowPerfRedrawInterval - 0.0005f) &&
            MathF.Abs(_presence - _lastDrawnPresence) <= 0.02f &&
            (!waveActive || MathF.Abs(waveProgress - _lastWaveProgress) <= 0.03f))
        {
            return;
        }

        for (int i = 0; i < _entries.Count; i++)
        {
            SkyButterflyEntry e = _entries[i];
            if (!GodotObject.IsInstanceValid(e.Node))
                continue;

            float presence = NMaximalistTheatreStage.EvaluatePropPresence(
                e.BaseUv, waveActive, waveProgress, waveOriginUv, maxFront, prevW, targetW, paintProgress);
            if (presence <= 0.01f)
            {
                if (e.Node.Visible)
                    e.Node.Visible = false;
                continue;
            }

            if (!e.Node.Visible)
                e.Node.Visible = true;
            float easeScale = e.BaseScale * Mathf.Lerp(0.78f, 1.0f, Mathf.SmoothStep(0f, 1f, presence));
            Vector2 piv = e.Node.PivotOffset;

            float ux = (e.BaseUv.X + t * e.Speed) % 1.24f;
            if (ux < 0f)
                ux += 1.24f;
            float worldX = (ux - 0.12f) * hostSize.X - piv.X;
            float baseY = e.BaseUv.Y * hostSize.Y - piv.Y;
            float flutterY = MathF.Sin(t * 1.75f + e.Phase) * e.Amplitude
                           + MathF.Cos(t * 3.25f + e.Phase * 1.4f) * (e.Amplitude * 0.26f);
            float wingFlap = 0.78f + 0.22f * MathF.Sin(t * 7.6f + e.Phase * 2.1f);
            float dirSign = e.FlipH ? -1f : 1f;
            float pitch = MathF.Cos(t * 1.75f + e.Phase) * 0.10f * dirSign;

            e.Node.Position = new Vector2(worldX, baseY + flutterY);
            e.Node.Rotation = pitch;
            e.Node.Scale = new Vector2(easeScale * (0.94f + 0.06f * wingFlap), easeScale * wingFlap);
            float alpha = Mathf.Clamp(e.BaseAlpha * (0.92f + 0.08f * MathF.Sin(t * 2.8f + e.Phase)), 0.62f, 0.80f) * presence;
            e.Node.Modulate = new Color(1.00f, 0.96f, 0.88f, alpha);
        }

        _hasDrawnFrame = true;
        _lastDrawnTime = t;
        _lastDrawnPresence = _presence;
        _lastWaveActive = waveActive;
        _lastWaveProgress = waveProgress;
        _lastDrawnLowPerf = lowPerf;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float a = _presence;
        if (a <= 0.01f || Size.X < 100f || Size.Y < 100f)
            return;

        // Delicate softly luminous golden celestial aureole + rotating astrolabe compass arcs -> 2 icalls, ZERO allocs!
        Rid canvasRid = GetCanvasItem();
        Vector2 sunPos = new(Size.X * 0.625f, Size.Y * 0.242f);
        float breath = 0.93f + 0.07f * MathF.Sin(_t * 1.35f) + 0.03f * MathF.Cos(_t * 2.35f);

        _triBatch.Clear();
        _triBatch.AddDisc(canvasRid, sunPos, 212f * breath, new Color(RoseTint.R, RoseTint.G, RoseTint.B, 0.042f * a), 40);
        _triBatch.AddDisc(canvasRid, sunPos, 154f * breath, new Color(SunAmber.R, SunAmber.G, SunAmber.B, 0.068f * a), 36);
        _triBatch.AddDisc(canvasRid, sunPos, 98f * breath, new Color(ChampagneGold.R, ChampagneGold.G, ChampagneGold.B, 0.092f * a), 32);
        _triBatch.AddDisc(canvasRid, sunPos, 48f * breath, new Color(IvoryHighlight.R, IvoryHighlight.G, IvoryHighlight.B, 0.095f * a), 24);

        // 8 slender whisper-soft sunlit golden rays radiating subtly behind the rose window (strictly convex quads, zero alloc!)
        for (int i = 0; i < 8; i++)
        {
            bool isMajor = (i % 2) == 0;
            float ang = (isMajor ? _t * 0.055f : -_t * 0.042f) + i * (MathF.PI * 0.125f);
            (float sinA, float cosA) = MathF.SinCos(ang);
            Vector2 axis = new(cosA, sinA);
            Vector2 perp = new(-sinA, cosA);
            float rayLen = (isMajor ? 204f : 148f) * breath;
            float rayW = isMajor ? 5.2f : 3.4f;
            Color rayCol = isMajor ? ChampagneGold : IvoryHighlight;
            _triBatch.AddQuad(
                canvasRid,
                sunPos + axis * rayLen,
                sunPos + perp * rayW,
                sunPos - axis * rayLen,
                sunPos - perp * rayW,
                new Color(rayCol.R, rayCol.G, rayCol.B, (isMajor ? 0.072f : 0.048f) * a));
        }

        // Fine rotating hair-thin astrolabe compass arcs framing the rose window
        float outerRot = _t * 0.075f;
        float midRot = -_t * 0.095f;
        float innerRot = _t * 0.050f;

        Color outerArcCol = new(ChampagneGold.R, ChampagneGold.G, ChampagneGold.B, 0.22f * a);
        Color midArcCol = new(AntiqueBrass.R, AntiqueBrass.G, AntiqueBrass.B, 0.20f * a);
        Color innerArcCol = new(IvoryHighlight.R, IvoryHighlight.G, IvoryHighlight.B, 0.16f * a);
        Color tickCol = new(ChampagneGold.R, ChampagneGold.G, ChampagneGold.B, 0.24f * a);

        float rOuter = 166f * breath;
        float rMid = 132f * breath;
        float rInner = 98f * breath;

        for (int q = 0; q < 4; q++)
        {
            float baseA = q * (MathF.PI * 0.5f);
            _triBatch.AddFeatheredEllipticalArc(canvasRid, sunPos, rOuter, 1.0f, baseA + outerRot + 0.14f, baseA + outerRot + 1.38f, 24, outerArcCol, 1.35f);
            _triBatch.AddFeatheredEllipticalArc(canvasRid, sunPos, rMid, 1.0f, baseA + midRot + 0.22f, baseA + midRot + 1.26f, 20, midArcCol, 1.15f);
            _triBatch.AddFeatheredEllipticalArc(canvasRid, sunPos, rInner, 1.0f, baseA + innerRot + 0.30f, baseA + innerRot + 1.12f, 16, innerArcCol, 1.0f);
        }
        _triBatch.Flush(canvasRid);

        // 16 fine engraved compass degree ticks -> 1 DrawMultiline icall!
        for (int k = 0; k < 16; k++)
        {
            float ta = outerRot + k * (MathF.Tau / 16.0f);
            (float sinT, float cosT) = MathF.SinCos(ta);
            Vector2 dir = new(cosT, sinT);
            float tickLen = (k % 4 == 0) ? 9.5f : 5.0f;
            _tickPts[k * 2] = sunPos + dir * (rOuter - tickLen * 0.45f);
            _tickPts[k * 2 + 1] = sunPos + dir * (rOuter + tickLen * 0.55f);
        }
        DrawMultiline(_tickPts, tickCol, 1.1f, true);
    }
}

/// <summary>
/// Atmospheric 60 FPS Sainte-Chapelle cathedral lighting layer mounted behind upper-wall butterflies &amp; actors:
///   - Dreamy softly feathered volumetric stained-glass god-rays from all 4 arches (<c>alpha 0.045..0.115</c>)
///   - Flat perspective-projected stained-glass rose-window caustic pools on the polished inlaid marble floor
///     below all 4 Gothic windows (<c>y = 0.54..0.77</c>, strictly convex quads/petal wedges, <c>alpha 0.07..0.15</c>)
///   - Pixel-locked organic multi-frequency candlelight flicker at exact V2 measured coordinates:
///       * 6 pillar table lanterns at <c>x = [0.205, 0.283, 0.464, 0.536, 0.717, 0.796], y = 0.309</c>
///       * 4 hanging arch apex lanterns at <c>x = [0.114, 0.371, 0.624, 0.881], y = 0.012</c>
///         with soft warm amber downward chandelier cones (<c>alpha 0.10..0.18</c>)
///   - 48 illuminated-manuscript drifting gold-leaf dust motes (<c>1.4..3.5px</c>, <c>y = 0.08..0.82</c>).
/// All filled polygons are strictly convex quads/octagons (<c>rIn &lt;= rOut - 5f</c>)!
/// </summary>
public partial class NMaximalistStainedLightLayer : Control
{
    // Exact V2 measured coordinates for maximalist_corridor.png
    private static readonly float[] ArchApexXs = [0.114f, 0.371f, 0.624f, 0.881f];
    private const float ArchApexY = 0.012f;

    private static readonly float[] TableLanternXs = [0.205f, 0.283f, 0.464f, 0.536f, 0.717f, 0.796f];
    private const float TableLanternY = 0.309f;

    private static readonly Color SapphireBeam = new(0.28f, 0.52f, 0.96f, 1.0f);
    private static readonly Color IndigoBeam = new(0.36f, 0.34f, 0.86f, 1.0f);
    private static readonly Color EmeraldBeam = new(0.16f, 0.78f, 0.56f, 1.0f);
    private static readonly Color TealBeam = new(0.18f, 0.76f, 0.76f, 1.0f);
    private static readonly Color RoseGoldBeam = new(0.94f, 0.48f, 0.40f, 1.0f);
    private static readonly Color RubyCaustic = new(0.88f, 0.24f, 0.38f, 1.0f);
    private static readonly Color AmethystBeam = new(0.66f, 0.34f, 0.88f, 1.0f);
    private static readonly Color TurquoiseBeam = new(0.22f, 0.80f, 0.82f, 1.0f);
    private static readonly Color ChampagneGold = new(1.00f, 0.918f, 0.627f, 1.0f);
    private static readonly Color AntiqueBrass = new(0.88f, 0.72f, 0.36f, 1.0f);
    private static readonly Color AmberFlame = new(1.00f, 0.69f, 0.22f, 1.0f);
    private static readonly Color CandleIvory = new(1.00f, 0.965f, 0.84f, 1.0f);
    private static readonly Color VelvetStarBlue = new(0.76f, 0.86f, 1.00f, 1.0f);

    // Full-world Baroque Celestial Wunderkammer Rotunda measured feature coordinates (32:15 UV)
    private static readonly Vector2 FullWorldRoseCenterUv = new(0.359f, 0.166f);
    private static readonly Vector2 FullWorldFloorRosetteUv = new(0.455f, 0.625f);

    private static readonly (Vector2 Uv, int PaletteIdx, float Phase, float RadiusMul)[] FullWorldCurioGlowSpecs =
    [
        (new(0.148f, 0.185f), 0, 0.40f, 1.00f), // left emerald specimen jar
        (new(0.175f, 0.345f), 1, 1.95f, 0.92f), // left lower amber-emerald specimen shelf
        (new(0.838f, 0.178f), 2, 3.30f, 1.04f), // right iridescent peacock fan (strictly above Boss y=0.22)
        (new(0.862f, 0.340f), 3, 4.75f, 0.92f), // right warm amber hourglass/specimen jar (strictly right of Boss x=0.85)
    ];

    // 14 crisp stars strictly inside the upper midnight-sapphire velvet dome alcove
    // (x in [0.535, 0.745], y in [0.035, 0.215], clearing curved arch molding & strictly above Boss body y >= 0.22).
    private static readonly Vector2[] FullWorldDomeStarUvs =
    [
        new(0.556f, 0.128f),
        new(0.578f, 0.094f),
        new(0.602f, 0.118f),
        new(0.594f, 0.168f),
        new(0.618f, 0.194f),
        new(0.562f, 0.188f),
        new(0.632f, 0.052f),
        new(0.658f, 0.078f),
        new(0.684f, 0.062f),
        new(0.706f, 0.104f),
        new(0.674f, 0.146f),
        new(0.696f, 0.184f),
        new(0.726f, 0.148f),
        new(0.648f, 0.122f),
    ];

    private static readonly (int A, int B)[] FullWorldConstellationEdges =
    [
        (0, 1), (1, 2), (2, 3), (3, 4),
        (6, 7), (7, 8), (8, 9), (7, 10), (10, 11),
    ];

    private static readonly (Vector2 StartUv, Vector2 EndUv)[] FullWorldMeteorPaths =
    [
        (new(0.604f, 0.058f), new(0.702f, 0.142f)),
        (new(0.692f, 0.066f), new(0.588f, 0.156f)),
        (new(0.578f, 0.102f), new(0.684f, 0.186f)),
    ];

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(4096, 16384);
    private readonly Vector2[] _cardinalTickPts = new Vector2[8];
    private readonly Vector2[] _minorTickPts = new Vector2[16];
    private readonly Vector2[] _constellationPts = new Vector2[18];
    private float _t;
    private float _presence;
    private bool _isFullWorld;
    private bool _hasDrawnFrame;
    private float _lastDrawnTime;
    private float _lastDrawnPresence;
    private bool _lastIsFullWorld;
    private bool _lastDrawnLowPerf;

    // 4 volumetric god-ray arches + 4 projected rose-window floor caustic pools + 6 pillar lanterns + 4 apex lanterns
    public int EmitterCount => ArchApexXs.Length * 3 + TableLanternXs.Length;

    public override void _Ready()
    {
        // Driven exclusively via SyncState() from NMaximalistTheatreStage.Sync().
        SetProcess(false);
        SetPhysicsProcess(false);
    }

    internal void MarkHidden()
    {
        _presence = 0f;
        _hasDrawnFrame = false;
        if (Visible)
            Visible = false;
    }

    public void SyncState(float timeSeconds, float presence, Vector2 size, bool isFullWorld = false)
    {
        _t = timeSeconds;
        _presence = Mathf.Clamp(presence, 0f, 1f);
        _isFullWorld = isFullWorld;
        bool sizeChanged = Size != size;
        if (sizeChanged)
            Size = size;

        bool wantVisible = _presence > 0.01f;
        bool becameVisible = wantVisible && !Visible;
        if (Visible != wantVisible)
            Visible = wantVisible;

        if (!wantVisible)
        {
            _hasDrawnFrame = false;
            return;
        }

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        if (lowPerf &&
            _hasDrawnFrame &&
            !becameVisible &&
            !sizeChanged &&
            isFullWorld == _lastIsFullWorld &&
            lowPerf == _lastDrawnLowPerf &&
            timeSeconds > 0f &&
            timeSeconds >= _lastDrawnTime &&
            (timeSeconds - _lastDrawnTime) < (NRealismTheatreStage.LowPerfRedrawInterval - 0.0005f) &&
            MathF.Abs(_presence - _lastDrawnPresence) <= 0.02f)
        {
            return;
        }

        _hasDrawnFrame = true;
        _lastDrawnTime = timeSeconds;
        _lastDrawnPresence = _presence;
        _lastIsFullWorld = isFullWorld;
        _lastDrawnLowPerf = lowPerf;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float a = _presence;
        if (a <= 0.01f || Size.X < 100f || Size.Y < 100f)
            return;

        float w = Size.X;
        float h = Size.Y;
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        if (_isFullWorld)
        {
            // Baroque Celestial Wunderkammer Rotunda living light suite (100% batched, ZERO per-frame allocations!)
            DrawFullWorldStainedGodRaysAndFloorGlow(canvasRid, w, h, a);
            DrawFullWorldRoseWindowAstrolabe(canvasRid, w, h, a);
            DrawFullWorldCurioGlowAndDomeStars(canvasRid, w, h, a);
            DrawFullWorldGoldDustMotes(canvasRid, w, h, a, lowPerf);
            _triBatch.Flush(canvasRid);
            return;
        }

        DrawVolumetricStainedGodRays(canvasRid, w, h, a);
        DrawProjectedFloorRoseCaustics(canvasRid, w, h, a);
        DrawPillarTableCandlelight(canvasRid, w, h, a);
        DrawHangingArchApexLanterns(canvasRid, w, h, a);
        DrawIlluminatedGoldDustMotes(canvasRid, w, h, a, lowPerf);
        _triBatch.Flush(canvasRid);
    }

    private void DrawFullWorldRoseWindowAstrolabe(Rid canvasRid, float w, float h, float a)
    {
        Vector2 center = new(FullWorldRoseCenterUv.X * w, FullWorldRoseCenterUv.Y * h);
        float breath = 0.94f + 0.06f * MathF.Sin(_t * 1.18f) + 0.025f * MathF.Cos(_t * 2.12f);

        // Warm golden center sun-orb breathe (alpha ~ 0.14..0.22 core, keeping painted armillary crisp!)
        _triBatch.AddDisc(canvasRid, center, h * 0.092f * breath, new Color(AmberFlame.R, AmberFlame.G, AmberFlame.B, 0.072f * breath * a), 36);
        _triBatch.AddDisc(canvasRid, center, h * 0.052f * breath, new Color(ChampagneGold.R, ChampagneGold.G, ChampagneGold.B, 0.148f * breath * a), 28);
        _triBatch.AddDisc(canvasRid, center, h * 0.024f * breath, new Color(CandleIvory.R, CandleIvory.G, CandleIvory.B, Mathf.Clamp(0.195f * breath, 0.14f, 0.22f) * a), 22);

        // 3 counter-rotating hair-thin antique-gold astrolabe compass arc rings (batched AA feathered arcs!)
        float rInner = 0.095f * h;
        float rMid = 0.145f * h;
        float rOuter = 0.188f * h;

        float innerRot = _t * 0.082f;
        float midRot = -_t * 0.064f;
        float outerRot = _t * 0.044f;

        float shimmer = 0.90f + 0.10f * MathF.Sin(_t * 1.65f);
        Color innerCol = new(CandleIvory.R, CandleIvory.G, CandleIvory.B, Mathf.Clamp(0.24f * shimmer, 0.22f, 0.36f) * a);
        Color midCol = new(AntiqueBrass.R, AntiqueBrass.G, AntiqueBrass.B, Mathf.Clamp(0.29f * shimmer, 0.22f, 0.36f) * a);
        Color outerCol = new(ChampagneGold.R, ChampagneGold.G, ChampagneGold.B, Mathf.Clamp(0.32f * shimmer, 0.22f, 0.36f) * a);
        Color tickCol = new(ChampagneGold.R, ChampagneGold.G, ChampagneGold.B, Mathf.Clamp(0.34f * shimmer, 0.22f, 0.36f) * a);

        for (int q = 0; q < 4; q++)
        {
            float baseA = q * (MathF.PI * 0.5f);
            _triBatch.AddFeatheredEllipticalArc(canvasRid, center, rOuter, 1.0f, baseA + outerRot + 0.11f, baseA + outerRot + 1.44f, 28, outerCol, 1.55f);
            _triBatch.AddFeatheredEllipticalArc(canvasRid, center, rMid, 1.0f, baseA + midRot + 0.18f, baseA + midRot + 1.36f, 24, midCol, 1.35f);
            _triBatch.AddFeatheredEllipticalArc(canvasRid, center, rInner, 1.0f, baseA + innerRot + 0.24f, baseA + innerRot + 1.28f, 20, innerCol, 1.15f);
        }

        // Delicate 12 radial compass degree tick marks (batched into 2 native DrawMultiline icalls after flushing batch)
        int cardIdx = 0;
        int minIdx = 0;
        for (int k = 0; k < 12; k++)
        {
            bool isCardinal = (k % 3) == 0;
            float ta = outerRot + k * (MathF.Tau / 12.0f);
            (float sinT, float cosT) = MathF.SinCos(ta);
            Vector2 dir = new(cosT, sinT);
            if (isCardinal)
            {
                _cardinalTickPts[cardIdx * 2] = center + dir * (rOuter - 6.5f);
                _cardinalTickPts[cardIdx * 2 + 1] = center + dir * (rOuter + 8.0f);
                cardIdx++;

                float ma = midRot + k * (MathF.Tau / 12.0f);
                (float sinM, float cosM) = MathF.SinCos(ma);
                _triBatch.AddDisc(canvasRid, center + new Vector2(cosM, sinM) * rMid, 2.2f, tickCol, 8);
            }
            else
            {
                _minorTickPts[minIdx * 2] = center + dir * (rOuter - 3.6f);
                _minorTickPts[minIdx * 2 + 1] = center + dir * (rOuter + 4.2f);
                minIdx++;
            }
        }

        _triBatch.Flush(canvasRid);
        DrawMultiline(_cardinalTickPts, tickCol, 1.45f, true);
        DrawMultiline(_minorTickPts, tickCol, 1.10f, true);
    }

    private void DrawFullWorldStainedGodRaysAndFloorGlow(Rid canvasRid, float w, float h, float a)
    {
        float sway0 = MathF.Sin(_t * 0.38f + 0.4f) * (w * 0.0032f);
        float sway1 = MathF.Cos(_t * 0.32f + 1.9f) * (w * 0.0026f);
        float pulse0 = 0.88f + 0.12f * MathF.Sin(_t * 0.82f + 0.3f);
        float pulse1 = 0.86f + 0.14f * MathF.Sin(_t * 0.74f + 2.1f);

        AddFeatheredRay(
            canvasRid,
            new Vector2(w * 0.308f, h * 0.142f),
            new Vector2(w * 0.392f, h * 0.142f),
            new Vector2(w * 0.494f + sway0, h * 0.588f),
            new Vector2(w * 0.362f + sway0, h * 0.588f),
            EmeraldBeam.Lerp(AmberFlame, 0.48f),
            AmberFlame.Lerp(ChampagneGold, 0.45f),
            ChampagneGold,
            0.030f * pulse0 * a,
            0.044f * pulse0 * a,
            0.036f * pulse0 * a);

        AddFeatheredRay(
            canvasRid,
            new Vector2(w * 0.358f, h * 0.166f),
            new Vector2(w * 0.420f, h * 0.166f),
            new Vector2(w * 0.510f + sway1, h * 0.582f),
            new Vector2(w * 0.410f + sway1, h * 0.582f),
            SapphireBeam.Lerp(RubyCaustic, 0.52f),
            RubyCaustic.Lerp(RoseGoldBeam, 0.50f),
            ChampagneGold.Lerp(RoseGoldBeam, 0.35f),
            0.026f * pulse1 * a,
            0.036f * pulse1 * a,
            0.028f * pulse1 * a);

        const float perspY = 0.27f;
        float rBreath = 0.94f + 0.06f * MathF.Sin(_t * 0.86f + 0.8f);
        float slowTwist = MathF.Sin(_t * 0.20f) * 0.08f;
        Vector2 poolCenter = new(FullWorldFloorRosetteUv.X * w + sway0 * 0.65f, FullWorldFloorRosetteUv.Y * h);
        float outerRx = h * 0.104f * rBreath;
        float outerRy = outerRx * perspY;

        _triBatch.AddOctagon(
            canvasRid, poolCenter, outerRx, outerRy, slowTwist,
            new Color(RoseGoldBeam.R, RoseGoldBeam.G, RoseGoldBeam.B, 0.042f * rBreath * a));

        const int petalCount = 8;
        float rIn = h * 0.030f * rBreath;
        float rOut = h * 0.088f * rBreath;
        for (int p = 0; p < petalCount; p++)
        {
            float aCenter = slowTwist + p * (MathF.Tau / petalCount);
            float petalWave = 0.88f + 0.12f * MathF.Sin(_t * 1.25f + p * 0.90f);
            Color pCol = (p % 4) switch
            {
                0 => RubyCaustic,
                1 => ChampagneGold,
                2 => EmeraldBeam,
                _ => SapphireBeam,
            };
            float pAlpha = Mathf.Clamp(0.088f * petalWave * rBreath, 0.072f, 0.115f) * a;
            AddPerspectiveWedge(
                canvasRid, poolCenter, rIn, rOut, aCenter - 0.26f, aCenter + 0.26f, perspY,
                new Color(pCol.R, pCol.G, pCol.B, pAlpha));
        }

        AddPerspectiveDiamond(
            canvasRid, poolCenter, h * 0.022f * rBreath, h * 0.022f * perspY * rBreath,
            new Color(CandleIvory.R, CandleIvory.G, CandleIvory.B, 0.092f * rBreath * a));
    }

    private void DrawFullWorldCurioGlowAndDomeStars(Rid canvasRid, float w, float h, float a)
    {
        // 1. Soft emerald/amber organic breathing halos on the side Wunderkammer specimen jars & peacock fan
        for (int i = 0; i < FullWorldCurioGlowSpecs.Length; i++)
        {
            var (uv, paletteIdx, phase, radMul) = FullWorldCurioGlowSpecs[i];
            float breath = 0.82f + 0.18f * MathF.Sin(_t * (1.25f + i * 0.19f) + phase)
                         + 0.05f * MathF.Cos(_t * 2.65f - phase * 1.4f);
            breath = Mathf.Clamp(breath, 0.68f, 1.12f);

            Color glowCol = paletteIdx switch
            {
                0 => EmeraldBeam.Lerp(ChampagneGold, 0.24f),
                1 => AmberFlame.Lerp(EmeraldBeam, 0.36f),
                2 => TealBeam.Lerp(EmeraldBeam, 0.56f),
                _ => AmberFlame.Lerp(ChampagneGold, 0.45f),
            };

            Vector2 pos = new(uv.X * w, uv.Y * h);
            float baseR = h * 0.030f * radMul * (0.94f + 0.06f * breath);
            _triBatch.AddDisc(canvasRid, pos, baseR, new Color(glowCol.R, glowCol.G, glowCol.B, 0.062f * breath * a), 26);
            _triBatch.AddDisc(canvasRid, pos, baseR * 0.56f, new Color(glowCol.R, glowCol.G, glowCol.B, Mathf.Clamp(0.125f * breath, 0.095f, 0.175f) * a), 20);
            _triBatch.AddDisc(canvasRid, pos, baseR * 0.22f, new Color(CandleIvory.R, CandleIvory.G, CandleIvory.B, Mathf.Clamp(0.145f * breath, 0.10f, 0.18f) * a), 14);

            if (breath > 0.96f)
            {
                float starEnv = (breath - 0.96f) / 0.16f;
                _triBatch.AddFourPointStar(canvasRid, pos, 4.2f * radMul, _t * 0.28f + phase, new Color(CandleIvory.R, CandleIvory.G, CandleIvory.B, 0.18f * starEnv * a));
            }
        }
        _triBatch.Flush(canvasRid);

        // 2. Whisper-thin antique gold-blue constellation filaments -> 1 DrawMultiline icall!
        float filamentBreath = 0.78f + 0.22f * MathF.Sin(_t * 0.95f + 1.1f);
        Color filamentCol = ChampagneGold.Lerp(VelvetStarBlue, 0.48f);
        filamentCol.A = 0.088f * filamentBreath * a;
        for (int e = 0; e < FullWorldConstellationEdges.Length; e++)
        {
            var (ia, ib) = FullWorldConstellationEdges[e];
            _constellationPts[e * 2] = new Vector2(FullWorldDomeStarUvs[ia].X * w, FullWorldDomeStarUvs[ia].Y * h);
            _constellationPts[e * 2 + 1] = new Vector2(FullWorldDomeStarUvs[ib].X * w, FullWorldDomeStarUvs[ib].Y * h);
        }
        DrawMultiline(_constellationPts, filamentCol, 0.90f, true);

        // 3. 14 crisp twinkling constellation stars strictly inside x in [0.535, 0.745], y in [0.035, 0.215] -> batched!
        for (int s = 0; s < FullWorldDomeStarUvs.Length; s++)
        {
            Vector2 uv = FullWorldDomeStarUvs[s];
            Vector2 pos = new(uv.X * w, uv.Y * h);
            float phase = s * 1.93f + 0.45f;
            float wave = 0.5f + 0.5f * MathF.Sin(_t * (1.75f + (s % 5) * 0.46f) + phase);
            float twinkle = 0.34f + 0.66f * wave * wave;
            bool isMajor = (s % 3 == 0) || s == 7;
            Color starCol = (s % 4) switch
            {
                0 => ChampagneGold,
                1 => VelvetStarBlue,
                2 => CandleIvory,
                _ => ChampagneGold.Lerp(VelvetStarBlue, 0.42f),
            };

            float coreR = (isMajor ? 2.15f : 1.45f) * (0.85f + 0.25f * twinkle);
            _triBatch.AddDisc(canvasRid, pos, coreR * 3.1f, new Color(starCol.R, starCol.G, starCol.B, (isMajor ? 0.13f : 0.085f) * twinkle * a), 12);
            if (isMajor || twinkle > 0.66f)
            {
                float starR = (isMajor ? 5.6f : 3.6f) * (0.76f + 0.30f * twinkle);
                _triBatch.AddFourPointStar(canvasRid, pos, starR, s * 0.38f + _t * 0.14f, new Color(starCol.R, starCol.G, starCol.B, (isMajor ? 0.58f : 0.40f) * twinkle * a));
            }
            _triBatch.AddDisc(canvasRid, pos, coreR, new Color(CandleIvory.R, CandleIvory.G, CandleIvory.B, (isMajor ? 0.84f : 0.64f) * twinkle * a), 8);
        }

        // 4. 1 occasional delicate golden shooting star strictly inside the upper midnight-sapphire velvet dome
        const float meteorPeriod = 11.5f;
        const float meteorFrac = 0.115f;
        float cycRaw = _t / meteorPeriod;
        int cycIdx = Math.Abs((int)MathF.Floor(cycRaw));
        float cycPhase = cycRaw - MathF.Floor(cycRaw);
        if (cycPhase < meteorFrac)
        {
            float u = cycPhase / meteorFrac;
            float env = MathF.Sin(u * MathF.PI);
            var (startUv, endUv) = FullWorldMeteorPaths[cycIdx % FullWorldMeteorPaths.Length];
            float tailU = MathF.Max(0f, u - 0.24f);
            Vector2 head = new(Mathf.Lerp(startUv.X, endUv.X, u) * w, Mathf.Lerp(startUv.Y, endUv.Y, u) * h);
            Vector2 tail = new(Mathf.Lerp(startUv.X, endUv.X, tailU) * w, Mathf.Lerp(startUv.Y, endUv.Y, tailU) * h);
            Vector2 mid = tail.Lerp(head, 0.55f);

            _triBatch.AddFeatheredSegment(canvasRid, tail, head, 2.2f, new Color(AmberFlame.R, AmberFlame.G, AmberFlame.B, 0.26f * env * a));
            _triBatch.AddFeatheredSegment(canvasRid, mid, head, 1.15f, new Color(CandleIvory.R, CandleIvory.G, CandleIvory.B, 0.68f * env * a));
            _triBatch.AddDisc(canvasRid, head, 4.4f, new Color(ChampagneGold.R, ChampagneGold.G, ChampagneGold.B, 0.28f * env * a), 12);
            _triBatch.AddFourPointStar(canvasRid, head, 5.2f * env, u * 1.4f, new Color(CandleIvory.R, CandleIvory.G, CandleIvory.B, 0.78f * env * a));
        }
    }

    private void AddFeatheredRay(
        Rid canvasRid,
        Vector2 tl,
        Vector2 tr,
        Vector2 br,
        Vector2 bl,
        Color outerCol,
        Color midCol,
        Color coreCol,
        float outerAlpha,
        float midAlpha,
        float coreAlpha)
    {
        _triBatch.AddQuad(canvasRid, tl, tr, br, bl, new Color(outerCol.R, outerCol.G, outerCol.B, outerAlpha));
        _triBatch.AddQuad(
            canvasRid,
            tl.Lerp(tr, 0.20f), tl.Lerp(tr, 0.80f), bl.Lerp(br, 0.78f), bl.Lerp(br, 0.22f),
            new Color(midCol.R, midCol.G, midCol.B, midAlpha));
        _triBatch.AddQuad(
            canvasRid,
            tl.Lerp(tr, 0.38f), tl.Lerp(tr, 0.62f), bl.Lerp(br, 0.61f), bl.Lerp(br, 0.39f),
            new Color(coreCol.R, coreCol.G, coreCol.B, coreAlpha));
    }

    private void AddPerspectiveWedge(
        Rid canvasRid,
        Vector2 center,
        float rIn,
        float rOut,
        float a0,
        float a1,
        float yScale,
        Color color)
    {
        if (rOut - rIn < 5.0f || a1 - a0 <= 0.02f || a1 - a0 >= MathF.PI - 0.05f || color.A <= 0.002f)
            return;

        (float s0, float c0) = MathF.SinCos(a0);
        (float s1, float c1) = MathF.SinCos(a1);

        _triBatch.AddQuad(
            canvasRid,
            new Vector2(center.X + c0 * rIn, center.Y + s0 * rIn * yScale),
            new Vector2(center.X + c0 * rOut, center.Y + s0 * rOut * yScale),
            new Vector2(center.X + c1 * rOut, center.Y + s1 * rOut * yScale),
            new Vector2(center.X + c1 * rIn, center.Y + s1 * rIn * yScale),
            color);
    }

    private void AddPerspectiveDiamond(Rid canvasRid, Vector2 center, float rx, float ry, Color color)
    {
        if (rx < 3.0f || ry < 1.5f || color.A <= 0.002f)
            return;

        _triBatch.AddQuad(
            canvasRid,
            new Vector2(center.X - rx, center.Y),
            new Vector2(center.X, center.Y - ry),
            new Vector2(center.X + rx, center.Y),
            new Vector2(center.X, center.Y + ry),
            color);
    }

    private void DrawFullWorldGoldDustMotes(Rid canvasRid, float w, float h, float a, bool lowPerf)
    {
        // 44 (Low-Perf: 26, ~59%) warm golden candle dust motes rising above combat floor -> batched in _triBatch!
        int dustMoteCount = lowPerf ? 26 : 44;
        for (int m = 0; m < dustMoteCount; m++)
        {
            float seed = m * 1.6180339f;
            float speed = 0.030f + (m % 5) * 0.0095f;
            float cyc = (_t * speed + (seed % 1.0f)) % 1.0f;
            if (cyc < 0f)
                cyc += 1.0f;

            float yFrac = Mathf.Lerp(0.58f, 0.05f, cyc);
            float baseU = ((m * 0.381966f + 0.04f) % 0.84f) + 0.08f;
            float xFrac = Mathf.Clamp(
                baseU + MathF.Sin(_t * (0.58f + (m % 4) * 0.16f) + seed * 3.4f) * 0.013f,
                0.06f, 0.94f);

            float lifeFade = MathF.Sin(cyc * MathF.PI);
            float twinkle = 0.56f + 0.44f * MathF.Sin(_t * (2.2f + (m % 5) * 0.50f) + seed * 5.7f);
            float dx = xFrac - 0.5f;
            float effHor = 0.555f + 0.28f * dx * dx;
            float floorCalm = yFrac > effHor - 0.055f
                ? 1.0f - 0.58f * Mathf.SmoothStep(effHor - 0.055f, effHor + 0.025f, yFrac)
                : 1.0f;
            float bossCalm = (xFrac > 0.51f && xFrac < 0.86f && yFrac > 0.21f && yFrac < 0.60f) ? 0.28f : 1.0f;
            float actorCalm = floorCalm * bossCalm;
            float alpha = lifeFade * twinkle * actorCalm * a;
            if (alpha <= 0.02f)
                continue;

            Vector2 pos = new(xFrac * w, yFrac * h);
            float radius = Mathf.Clamp(1.8f + ((m * 17) % 21) * 0.10f, 1.8f, 3.8f);
            Color moteCol = (m % 5 == 0) ? AmberFlame.Lerp(ChampagneGold, 0.55f) : ((m % 3 == 0) ? CandleIvory : ChampagneGold);
            float coreAlpha = (0.40f + (m % 3) * 0.06f) * alpha;

            _triBatch.AddDisc(canvasRid, pos, radius * 2.05f, new Color(moteCol.R, moteCol.G, moteCol.B, 0.12f * alpha), 12);
            _triBatch.AddDisc(canvasRid, pos, radius, new Color(moteCol.R, moteCol.G, moteCol.B, coreAlpha), 10);

            if (m % 4 == 0 && twinkle > 0.72f)
            {
                _triBatch.AddFourPointStar(
                    canvasRid,
                    pos,
                    Mathf.Clamp(radius * 1.20f, 2.2f, 4.1f),
                    _t * 0.42f + seed,
                    new Color(CandleIvory.R, CandleIvory.G, CandleIvory.B, 0.40f * alpha));
            }
        }
    }

    private void DrawVolumetricStainedGodRays(Rid canvasRid, float w, float h, float a)
    {
        for (int i = 0; i < ArchApexXs.Length; i++)
        {
            float ax = ArchApexXs[i] * w;
            bool isSunArch = i == 2;
            float sway = MathF.Sin(_t * 0.42f + i * 1.48f) * 11f;
            float shimmer = 0.86f + 0.14f * MathF.Sin(_t * 0.94f + i * 1.68f)
                          + 0.04f * MathF.Cos(_t * 1.72f - i * 1.15f);

            float topHalfW = w * (isSunArch ? 0.044f : 0.036f);
            float botHalfW = w * (isSunArch ? 0.098f : 0.082f);
            float slantDx = -w * 0.044f + sway;

            Vector2 tl = new(ax - topHalfW, h * 0.095f);
            Vector2 tr = new(ax + topHalfW, h * 0.095f);
            Vector2 br = new(ax + slantDx + botHalfW, h * 0.665f);
            Vector2 bl = new(ax + slantDx - botHalfW, h * 0.665f);

            (Color outerCol, Color midCol, Color coreCol) = i switch
            {
                0 => (IndigoBeam, SapphireBeam, ChampagneGold.Lerp(SapphireBeam, 0.58f)),
                1 => (TealBeam, EmeraldBeam, ChampagneGold.Lerp(EmeraldBeam, 0.55f)),
                2 => (RoseGoldBeam, AmberFlame.Lerp(RoseGoldBeam, 0.42f), ChampagneGold),
                _ => (AmethystBeam, TurquoiseBeam, ChampagneGold.Lerp(TurquoiseBeam, 0.52f)),
            };

            float outerAlpha = Mathf.Clamp((isSunArch ? 0.062f : 0.048f) * shimmer, 0.045f, 0.115f) * a;
            _triBatch.AddQuad(canvasRid, tl, tr, br, bl, new Color(outerCol.R, outerCol.G, outerCol.B, outerAlpha));

            float midAlpha = Mathf.Clamp((isSunArch ? 0.078f : 0.056f) * shimmer, 0.045f, 0.115f) * a;
            _triBatch.AddQuad(
                canvasRid,
                tl.Lerp(tr, 0.18f), tl.Lerp(tr, 0.82f), bl.Lerp(br, 0.80f), bl.Lerp(br, 0.20f),
                new Color(midCol.R, midCol.G, midCol.B, midAlpha));

            float coreAlpha = Mathf.Clamp((isSunArch ? 0.068f : 0.048f) * shimmer, 0.045f, 0.115f) * a;
            _triBatch.AddQuad(
                canvasRid,
                tl.Lerp(tr, 0.36f), tl.Lerp(tr, 0.64f), bl.Lerp(br, 0.63f), bl.Lerp(br, 0.37f),
                new Color(coreCol.R, coreCol.G, coreCol.B, coreAlpha));
        }
    }

    private void DrawProjectedFloorRoseCaustics(Rid canvasRid, float w, float h, float a)
    {
        const float perspY = 0.30f;

        for (int i = 0; i < ArchApexXs.Length; i++)
        {
            bool isSunArch = i == 2;
            float swayX = MathF.Sin(_t * 0.42f + i * 1.48f) * 10f;
            float driftY = MathF.Cos(_t * 0.36f + i * 1.25f) * 3.5f;
            float breath = 0.88f + 0.12f * MathF.Sin(_t * 0.96f + i * 1.55f);
            float slowTwist = MathF.Sin(_t * 0.22f + i * 1.1f) * 0.09f;

            float cx = (ArchApexXs[i] - 0.036f) * w + swayX;
            float cy = Mathf.Clamp((isSunArch ? 0.652f : 0.638f) * h + driftY, h * 0.58f, h * 0.72f);
            Vector2 poolCenter = new(cx, cy);

            if (isSunArch)
            {
                float outerRx = 166f * breath;
                float outerRy = outerRx * perspY;
                _triBatch.AddOctagon(
                    canvasRid, poolCenter, outerRx, outerRy, slowTwist,
                    new Color(RoseGoldBeam.R, RoseGoldBeam.G, RoseGoldBeam.B, Mathf.Clamp(0.078f * breath, 0.07f, 0.15f) * a));

                const int petalCount = 12;
                float rIn = 46f * breath;
                float rOut = 132f * breath;
                for (int p = 0; p < petalCount; p++)
                {
                    float aCenter = slowTwist + p * (MathF.Tau / petalCount);
                    float petalWave = 0.86f + 0.14f * MathF.Sin(_t * 1.45f + p * 0.85f);
                    Color pCol = (p % 5) switch
                    {
                        0 => RubyCaustic,
                        1 => ChampagneGold,
                        2 => EmeraldBeam,
                        3 => SapphireBeam,
                        _ => AmethystBeam,
                    };
                    float pAlpha = Mathf.Clamp(0.118f * petalWave * breath, 0.07f, 0.15f) * a;
                    AddPerspectiveWedge(canvasRid, poolCenter, rIn, rOut, aCenter - 0.20f, aCenter + 0.20f, perspY, new Color(pCol.R, pCol.G, pCol.B, pAlpha));
                }

                const int innerPetals = 6;
                float innerAlpha = Mathf.Clamp(0.125f * breath, 0.07f, 0.15f) * a;
                Color innerCol = new(ChampagneGold.R, ChampagneGold.G, ChampagneGold.B, innerAlpha);
                for (int k = 0; k < innerPetals; k++)
                {
                    float aCenter = -slowTwist * 1.2f + k * (MathF.Tau / innerPetals);
                    AddPerspectiveWedge(canvasRid, poolCenter, 14f * breath, 38f * breath, aCenter - 0.36f, aCenter + 0.36f, perspY, innerCol);
                }

                AddPerspectiveDiamond(
                    canvasRid, poolCenter, 16f * breath, 16f * perspY * breath,
                    new Color(CandleIvory.R, CandleIvory.G, CandleIvory.B, Mathf.Clamp(0.138f * breath, 0.07f, 0.15f) * a));
            }
            else
            {
                (Color primaryCol, Color secondaryCol) = i switch
                {
                    0 => (SapphireBeam, IndigoBeam.Lerp(ChampagneGold, 0.38f)),
                    1 => (EmeraldBeam, TealBeam.Lerp(ChampagneGold, 0.42f)),
                    _ => (AmethystBeam, TurquoiseBeam.Lerp(RoseGoldBeam, 0.34f)),
                };

                float outerRx = 136f * breath;
                float outerRy = outerRx * perspY;
                _triBatch.AddOctagon(
                    canvasRid, poolCenter, outerRx, outerRy, slowTwist,
                    new Color(primaryCol.R, primaryCol.G, primaryCol.B, Mathf.Clamp(0.072f * breath, 0.07f, 0.15f) * a));

                const int petalCount = 8;
                float rIn = 34f * breath;
                float rOut = 104f * breath;
                for (int p = 0; p < petalCount; p++)
                {
                    float aCenter = slowTwist + p * (MathF.Tau / petalCount);
                    float petalWave = 0.85f + 0.15f * MathF.Sin(_t * 1.25f + p * 1.05f + i);
                    Color pCol = (p % 2 == 0) ? primaryCol : secondaryCol;
                    float pAlpha = Mathf.Clamp(0.096f * petalWave * breath, 0.07f, 0.15f) * a;
                    AddPerspectiveWedge(
                        canvasRid, poolCenter, rIn, rOut, aCenter - 0.28f, aCenter + 0.28f, perspY,
                        new Color(pCol.R, pCol.G, pCol.B, pAlpha));
                }

                AddPerspectiveDiamond(
                    canvasRid, poolCenter, 28f * breath, 28f * perspY * breath,
                    new Color(secondaryCol.R, secondaryCol.G, secondaryCol.B, Mathf.Clamp(0.105f * breath, 0.07f, 0.15f) * a));
            }
        }
    }

    private void DrawPillarTableCandlelight(Rid canvasRid, float w, float h, float a)
    {
        for (int i = 0; i < TableLanternXs.Length; i++)
        {
            float f1 = MathF.Sin(_t * 2.65f + i * 1.73f);
            float f2 = MathF.Cos(_t * 5.40f - i * 2.31f);
            float f3 = MathF.Sin(_t * 9.85f + i * 3.17f);
            float flicker = Mathf.Clamp(0.92f + 0.075f * f1 + 0.042f * f2 + 0.022f * f3, 0.80f, 1.12f);

            Vector2 jitter = new(
                MathF.Sin(_t * 6.3f + i * 2.1f) * 0.75f,
                MathF.Cos(_t * 8.1f + i * 1.4f) * 0.55f);
            Vector2 scPos = new Vector2(TableLanternXs[i] * w, h * TableLanternY) + jitter;

            float inwardBiasX = (i % 2 == 0) ? 18f : -18f;
            Vector2 bouncePos = scPos + new Vector2(inwardBiasX, -14f);
            _triBatch.AddDisc(canvasRid, bouncePos, 68f * flicker, new Color(AmberFlame.R, AmberFlame.G, AmberFlame.B, 0.068f * flicker * a), 28);
            _triBatch.AddDisc(canvasRid, scPos, 35f * flicker, new Color(AmberFlame.R, AmberFlame.G, AmberFlame.B, 0.125f * flicker * a), 22);
            _triBatch.AddDisc(canvasRid, scPos, 17f * flicker, new Color(ChampagneGold.R, ChampagneGold.G, ChampagneGold.B, 0.195f * flicker * a), 16);
            _triBatch.AddDisc(canvasRid, scPos, 6.2f * flicker, new Color(CandleIvory.R, CandleIvory.G, CandleIvory.B, 0.34f * flicker * a), 12);
            _triBatch.AddFourPointStar(
                canvasRid,
                scPos + new Vector2(0f, -1.5f),
                5.8f * flicker,
                _t * 0.35f + i * 0.85f,
                new Color(CandleIvory.R, CandleIvory.G, CandleIvory.B, 0.28f * flicker * a));
        }
    }

    private void DrawHangingArchApexLanterns(Rid canvasRid, float w, float h, float a)
    {
        for (int i = 0; i < ArchApexXs.Length; i++)
        {
            float f1 = MathF.Sin(_t * 2.25f + i * 2.05f + 0.5f);
            float f2 = MathF.Cos(_t * 4.75f - i * 1.65f);
            float f3 = MathF.Sin(_t * 8.40f + i * 2.80f);
            float flicker = Mathf.Clamp(0.93f + 0.065f * f1 + 0.036f * f2 + 0.018f * f3, 0.82f, 1.10f);

            float lx = ArchApexXs[i] * w;
            float ly = h * ArchApexY;
            Vector2 apexPos = new(lx, ly);

            float outerConeAlpha = Mathf.Clamp(0.112f * flicker, 0.10f, 0.18f) * a;
            _triBatch.AddQuad(
                canvasRid,
                new Vector2(lx - 24f, ly),
                new Vector2(lx + 24f, ly),
                new Vector2(lx + 108f * flicker, h * 0.125f),
                new Vector2(lx - 108f * flicker, h * 0.125f),
                new Color(AmberFlame.R, AmberFlame.G, AmberFlame.B, outerConeAlpha));

            float innerConeAlpha = Mathf.Clamp(0.152f * flicker, 0.10f, 0.18f) * a;
            _triBatch.AddQuad(
                canvasRid,
                new Vector2(lx - 13f, ly),
                new Vector2(lx + 13f, ly),
                new Vector2(lx + 52f * flicker, h * 0.088f),
                new Vector2(lx - 52f * flicker, h * 0.088f),
                new Color(ChampagneGold.R, ChampagneGold.G, ChampagneGold.B, innerConeAlpha));

            _triBatch.AddDisc(canvasRid, apexPos, 28f * flicker, new Color(AmberFlame.R, AmberFlame.G, AmberFlame.B, 0.115f * flicker * a), 20);
            _triBatch.AddDisc(canvasRid, apexPos, 13.5f * flicker, new Color(ChampagneGold.R, ChampagneGold.G, ChampagneGold.B, 0.175f * flicker * a), 16);
            _triBatch.AddDisc(canvasRid, apexPos, 5.8f * flicker, new Color(CandleIvory.R, CandleIvory.G, CandleIvory.B, 0.28f * flicker * a), 12);
        }
    }

    private void DrawIlluminatedGoldDustMotes(Rid canvasRid, float w, float h, float a, bool lowPerf)
    {
        // 48 (Low-Perf: 29, ~60%) tiny shimmering antique-gold & pale-ivory dust flecks -> batched in _triBatch!
        int dustMoteCount = lowPerf ? 29 : 48;
        for (int m = 0; m < dustMoteCount; m++)
        {
            int archIdx = m % ArchApexXs.Length;
            int localIdx = m / ArchApexXs.Length;
            float seed = m * 1.6180339f + archIdx * 2.7182818f;
            float speed = 0.036f + (localIdx % 5) * 0.011f;
            float cyc = (_t * speed + (seed % 1.0f)) % 1.0f;
            if (cyc < 0f)
                cyc += 1.0f;

            float yFrac = Mathf.Lerp(0.82f, 0.08f, cyc);
            float shaftT = Mathf.Clamp((yFrac - 0.095f) / 0.57f, 0f, 1f);
            float lateralSpread = (((m * 37) % 100) / 99.0f - 0.5f) * (0.070f + shaftT * 0.095f);
            float xFrac = ArchApexXs[archIdx] - shaftT * 0.044f + lateralSpread
                        + MathF.Sin(_t * (0.65f + (m % 4) * 0.18f) + seed * 3.1f) * 0.0085f;
            xFrac = Mathf.Clamp(xFrac, 0.03f, 0.97f);

            float lifeFade = MathF.Sin(cyc * MathF.PI);
            float twinkle = 0.52f + 0.48f * MathF.Sin(_t * (2.4f + (m % 5) * 0.55f) + seed * 5.7f);
            float alpha = lifeFade * twinkle * a;
            if (alpha <= 0.02f)
                continue;

            Vector2 pos = new(xFrac * w, yFrac * h);
            float radius = Mathf.Clamp(1.4f + ((m * 17) % 22) * 0.10f, 1.4f, 3.5f);
            Color moteCol = (m % 3 == 0) ? CandleIvory : ChampagneGold;

            _triBatch.AddDisc(canvasRid, pos, radius * 1.95f, new Color(moteCol.R, moteCol.G, moteCol.B, 0.11f * alpha), 12);
            _triBatch.AddDisc(canvasRid, pos, radius, new Color(moteCol.R, moteCol.G, moteCol.B, 0.42f * alpha), 10);

            if (m % 4 == 0 && twinkle > 0.72f)
            {
                _triBatch.AddFourPointStar(
                    canvasRid,
                    pos,
                    Mathf.Clamp(radius * 1.15f, 1.8f, 3.5f),
                    _t * 0.45f + seed,
                    new Color(CandleIvory.R, CandleIvory.G, CandleIvory.B, 0.36f * alpha));
            }
        }
    }
}

/// <summary>
/// Refined upper-wall sunlit stage layer (<c>y = 0.17..0.34</c>) with ZERO redundant midair stickers:
///   - ONLY 4 delicate, gossamer fluttering stained-glass butterflies (<c>maximalist_butterfly.png</c>,
///     refined smaller scale <c>0.17..0.24</c>, translucent luminous <c>alpha 0.68..0.84</c>) emerging near
///     the sunlit upper arch shafts (strictly clear of painted pillar astrolabes &amp; Arch #3's rose sun!)
///   - Subtle tiny floating gold-leaf filigree glint sparkles breathing along the upper gilded arch spandrels.
/// </summary>
public partial class NMaximalistStageProps : Control
{
    private sealed class ButterflyStageEntry
    {
        public required TextureRect Node { get; init; }
        public required Vector2 BaseUv { get; init; }
        public required float BaseScale { get; init; }
        public required float BaseAlpha { get; init; }
        public required float Phase { get; init; }
        public required float Speed { get; init; }
        public required float Amplitude { get; init; }
    }

    private static readonly Vector2[] GlintSparkleUvs =
    [
        new(0.088f, 0.128f),
        new(0.146f, 0.184f),
        new(0.342f, 0.118f),
        new(0.404f, 0.242f),
        new(0.586f, 0.122f),
        new(0.662f, 0.116f),
        new(0.594f, 0.296f),
        new(0.854f, 0.132f),
        new(0.910f, 0.264f),
        new(0.368f, 0.308f),
    ];

    // Full-world Wunderkammer rotunda butterflies (strictly outside Boss silhouette x in [0.52, 0.85], y in [0.22, 0.60],
    // and cleanly inside centered 16:9 safe band x in [0.083, 0.917]). Native TextureRect = 256x200 -> ~72..84px!
    private static readonly (Vector2 Uv, float Scale, float Alpha, float Phase, float Speed, float Amp)[] FullWorldButterflySpecs =
    [
        (new(0.245f, 0.255f), 0.31f, 0.78f, 0.55f, 0.92f, 13.0f), // near left curio shelves & rose window
        (new(0.448f, 0.135f), 0.28f, 0.76f, 2.15f, 1.04f, 11.5f), // grazing golden rose-window edge
        (new(0.585f, 0.095f), 0.30f, 0.82f, 3.70f, 0.86f, 11.0f), // high in midnight starry velvet dome
        (new(0.842f, 0.185f), 0.33f, 0.80f, 5.05f, 0.96f,  9.5f), // near right iridescent peacock-fan shelf
    ];

    private static readonly Vector2[] FullWorldPrismGlintUvs =
    [
        new(0.115f, 0.145f),
        new(0.142f, 0.312f),
        new(0.218f, 0.108f),
        new(0.296f, 0.258f),
        new(0.368f, 0.388f),
        new(0.432f, 0.124f),
        new(0.498f, 0.274f),
        new(0.562f, 0.102f),
        new(0.570f, 0.125f),
        new(0.694f, 0.186f),
        new(0.715f, 0.145f),
        new(0.824f, 0.118f),
        new(0.888f, 0.264f),
        new(0.888f, 0.162f),
    ];

    private static readonly Color ChampagneGold = new(1.00f, 0.918f, 0.627f, 1.0f);
    private static readonly Color IvorySpark = new(1.00f, 0.98f, 0.88f, 1.0f);
    private static readonly Color PrismSapphire = new(0.56f, 0.78f, 1.00f, 1.0f);
    private static readonly Color PrismEmerald = new(0.48f, 0.95f, 0.78f, 1.0f);
    private static readonly Color PrismRose = new(1.00f, 0.68f, 0.72f, 1.0f);
    private static readonly Color PrismAmethyst = new(0.82f, 0.64f, 1.00f, 1.0f);

    private readonly List<ButterflyStageEntry> _entries = new();
    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(768, 2048);
    private float _t;
    private float _presence;
    private bool _isFullWorld;
    private bool _hasDrawnFrame;
    private float _lastDrawnTime;
    private float _lastDrawnPresence;
    private bool _lastIsFullWorld;
    private bool _lastWaveActive;
    private float _lastWaveProgress;
    private bool _lastDrawnLowPerf;

    public int PropCount => _entries.Count;

    public override void _Ready()
    {
        // Driven exclusively via SyncState() from NMaximalistTheatreStage.Sync().
        SetProcess(false);
        SetPhysicsProcess(false);
    }

    internal void MarkHidden()
    {
        _presence = 0f;
        _hasDrawnFrame = false;
    }

    public void Build(Vector2 segSize)
    {
        _entries.Clear();
        Size = segSize;

        // ONLY 4 delicate gossamer stained-glass butterflies near sunlit upper arch shafts (y = 0.17..0.34),
        // strictly avoiding pillar astrolabe niches (x ~ 0.244/0.500/0.756) & Arch #3's rose sun (0.625, 0.242)!
        (Vector2 Uv, float Scale, float Alpha, float Phase, float Speed, float Amp, bool FlipH)[] butterflySpecs =
        [
            (new(0.108f, 0.285f), 0.21f, 0.76f, 0.65f, 0.88f, 11.5f, false),
            (new(0.362f, 0.195f), 0.18f, 0.72f, 2.35f, 0.96f, 10.0f, true),
            (new(0.590f, 0.326f), 0.23f, 0.80f, 3.85f, 0.84f,  9.5f, false),
            (new(0.888f, 0.222f), 0.19f, 0.74f, 5.15f, 0.92f, 11.0f, true),
        ];

        Texture2D? tex = NMaximalistTheatreStage.LoadTex(NMaximalistTheatreStage.ButterflyTexPath);
        if (tex == null)
            return;

        Vector2 nativeSize = new(256f, 200f);
        Vector2 piv = nativeSize * 0.5f;

        for (int i = 0; i < butterflySpecs.Length; i++)
        {
            var (uv, sc, alpha, phase, speed, amp, flipH) = butterflySpecs[i];
            var rect = new TextureRect
            {
                Texture = tex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Position = new Vector2(uv.X * Size.X - piv.X, uv.Y * Size.Y - piv.Y),
                Size = nativeSize,
                PivotOffset = piv,
                Scale = new Vector2(sc, sc),
                FlipH = flipH,
                MouseFilter = MouseFilterEnum.Ignore,
                Modulate = new Color(1.00f, 0.96f, 0.88f, alpha),
            };
            AddChild(rect);
            _entries.Add(new ButterflyStageEntry
            {
                Node = rect,
                BaseUv = uv,
                BaseScale = sc,
                BaseAlpha = alpha,
                Phase = phase,
                Speed = speed,
                Amplitude = amp,
            });
        }
    }

    public void SyncState(
        float t,
        float layerPresence,
        Vector2 hostSize,
        bool waveActive,
        float waveProgress,
        Vector2 waveOriginUv,
        float maxFront,
        float prevW,
        float targetW,
        float paintProgress,
        bool isFullWorld = false)
    {
        _t = t;
        _presence = Mathf.Clamp(layerPresence, 0f, 1f);
        _isFullWorld = isFullWorld;
        bool sizeChanged = Size != hostSize;
        if (sizeChanged)
            Size = hostSize;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        if (lowPerf &&
            _hasDrawnFrame &&
            !sizeChanged &&
            isFullWorld == _lastIsFullWorld &&
            lowPerf == _lastDrawnLowPerf &&
            waveActive == _lastWaveActive &&
            t > 0f &&
            t >= _lastDrawnTime &&
            (t - _lastDrawnTime) < (NRealismTheatreStage.LowPerfRedrawInterval - 0.0005f) &&
            MathF.Abs(_presence - _lastDrawnPresence) <= 0.02f &&
            (!waveActive || MathF.Abs(waveProgress - _lastWaveProgress) <= 0.03f))
        {
            return;
        }

        for (int i = 0; i < _entries.Count; i++)
        {
            ButterflyStageEntry e = _entries[i];
            if (!GodotObject.IsInstanceValid(e.Node))
                continue;

            if (isFullWorld)
            {
                var (fwUv, fwScale, fwAlpha, fwPhase, fwSpeed, fwAmp) = FullWorldButterflySpecs[i % FullWorldButterflySpecs.Length];
                float fwPresence = NMaximalistTheatreStage.EvaluatePropPresence(
                    fwUv, waveActive, waveProgress, waveOriginUv, maxFront, prevW, targetW, paintProgress, true);
                if (fwPresence <= 0.01f)
                {
                    if (e.Node.Visible)
                        e.Node.Visible = false;
                    continue;
                }

                if (!e.Node.Visible)
                    e.Node.Visible = true;
                float fwEaseScale = fwScale * Mathf.Lerp(0.78f, 1.0f, Mathf.SmoothStep(0f, 1f, fwPresence));
                Vector2 fwPiv = e.Node.PivotOffset;
                Vector2 fwBasePos = new(fwUv.X * hostSize.X - fwPiv.X, fwUv.Y * hostSize.Y - fwPiv.Y);

                // Lively figure-8 wing-flutter & subtle gold-prism scale pulse strictly outside the Boss body
                float fwAng = t * fwSpeed + fwPhase;
                (float fwSin, float fwVx) = MathF.SinCos(fwAng);
                float fwFigX = fwSin * fwAmp * 1.28f;
                float fwFigY = MathF.Sin(fwAng * 2.0f) * fwAmp * 0.52f;
                bool fwFlip = fwVx < 0f;
                if (e.Node.FlipH != fwFlip)
                    e.Node.FlipH = fwFlip;

                float fwWingFlap = 0.72f + 0.28f * MathF.Sin(t * 9.4f + fwPhase * 2.3f);
                float fwPrismPulse = 0.96f + 0.055f * MathF.Sin(t * 2.75f + fwPhase * 1.5f);
                float fwShimmer = 0.5f + 0.5f * MathF.Sin(t * 3.4f + fwPhase);
                e.Node.Position = fwBasePos + new Vector2(fwFigX, fwFigY);
                e.Node.Rotation = MathF.Cos(fwAng * 2.0f) * 0.14f * (fwFlip ? -1f : 1f);
                e.Node.Scale = new Vector2(
                    fwEaseScale * fwPrismPulse * (0.93f + 0.07f * fwWingFlap),
                    fwEaseScale * fwPrismPulse * fwWingFlap);
                float alphaOut = Mathf.Clamp(fwAlpha * (0.93f + 0.07f * fwShimmer), 0.72f, 0.84f) * fwPresence;
                e.Node.Modulate = new Color(1.00f, 0.94f + 0.04f * fwShimmer, 0.80f + 0.12f * fwShimmer, alphaOut);
                continue;
            }

            float presence = NMaximalistTheatreStage.EvaluatePropPresence(
                e.BaseUv, waveActive, waveProgress, waveOriginUv, maxFront, prevW, targetW, paintProgress, isFullWorld);
            if (presence <= 0.01f)
            {
                if (e.Node.Visible)
                    e.Node.Visible = false;
                continue;
            }

            if (!e.Node.Visible)
                e.Node.Visible = true;
            float easeScale = e.BaseScale * Mathf.Lerp(0.76f, 1.0f, Mathf.SmoothStep(0f, 1f, presence));
            Vector2 piv = e.Node.PivotOffset;
            Vector2 basePos = new(e.BaseUv.X * hostSize.X - piv.X, e.BaseUv.Y * hostSize.Y - piv.Y);

            // Organic figure-8 sunlit drift & delicate gossamer wing-scale flutter
            float ang = t * e.Speed + e.Phase;
            (float sinA, float vx) = MathF.SinCos(ang);
            float figX = sinA * e.Amplitude * 1.18f;
            float figY = MathF.Sin(ang * 2.0f) * e.Amplitude * 0.52f;
            bool flip = vx < 0f;
            if (e.Node.FlipH != flip)
                e.Node.FlipH = flip;

            float wingFlap = 0.77f + 0.23f * MathF.Sin(t * 8.4f + e.Phase * 2.2f);
            float glintPulse = 0.92f + 0.08f * MathF.Sin(t * 3.1f + e.Phase);
            e.Node.Position = basePos + new Vector2(figX, figY);
            e.Node.Rotation = MathF.Cos(ang * 2.0f) * 0.12f * (flip ? -1f : 1f);
            e.Node.Scale = new Vector2(easeScale * (0.94f + 0.06f * wingFlap), easeScale * wingFlap);
            float alpha = Mathf.Clamp(e.BaseAlpha * glintPulse, 0.68f, 0.84f) * presence;
            e.Node.Modulate = new Color(1.00f, 0.96f, 0.88f, alpha);
        }

        _hasDrawnFrame = true;
        _lastDrawnTime = t;
        _lastDrawnPresence = _presence;
        _lastIsFullWorld = isFullWorld;
        _lastWaveActive = waveActive;
        _lastWaveProgress = waveProgress;
        _lastDrawnLowPerf = lowPerf;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float a = _presence;
        if (a <= 0.01f || Size.X < 100f || Size.Y < 100f)
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        if (_isFullWorld)
        {
            // Evenly distributed subtle translucent prism glints -> 1 CanvasTriBatch icall (ZERO allocs!)
            for (int i = 0; i < FullWorldPrismGlintUvs.Length; i++)
            {
                if (lowPerf && (i % 7 == 1 || i % 7 == 3 || i % 7 == 5))
                    continue;

                Vector2 uv = FullWorldPrismGlintUvs[i];
                float phase = i * 1.73f;
                float twinkle = 0.5f + 0.5f * MathF.Sin(_t * (1.85f + (i % 4) * 0.42f) + phase);
                float sparkEnv = twinkle * twinkle;
                if (sparkEnv <= 0.10f)
                    continue;

                Vector2 pos = new(
                    uv.X * Size.X + MathF.Sin(_t * 0.65f + phase) * 8.0f,
                    uv.Y * Size.Y + MathF.Cos(_t * 0.78f + phase * 1.3f) * 6.5f);
                float radius = (3.2f + (i % 3) * 1.35f) * (0.65f + 0.35f * sparkEnv);
                Color prismCol = (i % 6) switch
                {
                    0 => ChampagneGold,
                    1 => PrismSapphire,
                    2 => PrismRose,
                    3 => PrismEmerald,
                    4 => PrismAmethyst,
                    _ => IvorySpark,
                };

                _triBatch.AddDisc(canvasRid, pos, radius * 2.6f, new Color(prismCol.R, prismCol.G, prismCol.B, 0.065f * sparkEnv * a), 14);
                _triBatch.AddFourPointStar(canvasRid, pos, radius, _t * 0.32f + phase, new Color(prismCol.R, prismCol.G, prismCol.B, 0.28f * sparkEnv * a));
                _triBatch.AddDisc(canvasRid, pos, radius * 0.36f, new Color(IvorySpark.R, IvorySpark.G, IvorySpark.B, 0.34f * sparkEnv * a), 8);
            }
            _triBatch.Flush(canvasRid);
            return;
        }

        // Subtle tiny floating gold-leaf filigree glint sparkles -> 1 CanvasTriBatch icall (ZERO allocs!)
        for (int i = 0; i < GlintSparkleUvs.Length; i++)
        {
            if (lowPerf && (i % 5 == 1 || i % 5 == 3))
                continue;

            Vector2 uv = GlintSparkleUvs[i];
            float phase = i * 1.87f;
            float twinkle = 0.5f + 0.5f * MathF.Sin(_t * (2.1f + (i % 3) * 0.55f) + phase);
            float sparkEnv = twinkle * twinkle;
            if (sparkEnv <= 0.12f)
                continue;

            Vector2 pos = new(
                uv.X * Size.X + MathF.Sin(_t * 0.75f + phase) * 4.5f,
                uv.Y * Size.Y + MathF.Cos(_t * 0.90f + phase * 1.3f) * 3.8f);
            float radius = (2.8f + (i % 3) * 1.15f) * (0.65f + 0.35f * sparkEnv);
            Color col = (i % 2 == 0) ? ChampagneGold : IvorySpark;
            _triBatch.AddFourPointStar(
                canvasRid,
                pos,
                radius,
                _t * 0.38f + phase,
                new Color(col.R, col.G, col.B, 0.32f * sparkEnv * a));
        }
        _triBatch.Flush(canvasRid);
    }
}
