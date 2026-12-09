using System;
using System.Collections.Generic;
using Godot;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Living 60 FPS Frutiger Aero eco-glass gallery stage + iridescent soap-bubble wave-front cascade
/// mounted inside <see cref="NJourneyCorridorBackground"/> whenever Frutiger Aero Form
/// (<see cref="ImaginationCorridorStyleSpec.MotionModeAero"/>) is active or transitioning.
///
/// Composes luminous 60 FPS sunlit crystal-glass &amp; aquatic atmospheric staging with zero combat-floor clutter:
///   - Sky Layer (<see cref="NAeroSkyBackdropProps"/>, strictly behind the 4 Gothic windows):
///       * Radiant soft sunlit bubble sun-corona pulse + rotating iridescent bubble halo behind Arch #3
///       * 4 glossy tropical glass fish swimming gracefully across the sunlit sky arches
///   - Corridor Atmospheric Light Layer (<see cref="NAeroGlassLightLayer"/>, behind wall props &amp; combat actors):
///       * Convex-quad sunlit aqua-lime caustic light shafts streaming diagonally through the 4 Gothic lancets
///       * 6 pixel-locked glossy cyan-aqua droplet sconce halos on all corridor sconces
///       * Delicate horizontal water-caustic reflection glints shimmering gently across the reflective water floor
///   - Upper Wall Floating Props Layer (<see cref="NAeroStageProps"/>, strictly <c>y &lt;= 0.34</c>):
///       * 3 hovering crystal eco-orbs framing the 3 upper pillar capitals
///       * 4 sweeping translucent Vista/XMB aurora ribbon curls framing the upper arch gallery
///       * 6 gently bobbing iridescent soap bubbles drifting in upper Gothic air
///   - Iridescent Soap-Bubble Wave-Front Cascade (<c>AeroWaveFrontProps</c>):
///       * 24 pre-allocated soap bubbles, tropical fish, aurora ribbons, eco-orbs &amp; crystal water crescents
///         surging radially along the exact soap-bubble frontier during Aero transitions!
/// </summary>
public sealed class NAeroTheatreStage
{
    public const string SkyHostName = "AeroSkyTheatreProps";
    public const string WallHostName = "AeroWallTheatreProps";
    public const string WaveFrontHostName = "AeroWaveFrontProps";

    public const string BubbleHaloTexPath = "res://images/vfx/imagination_beast/aero/aero_bubble_halo.png";
    public const string TropicalFishTexPath = "res://images/vfx/imagination_beast/aero/aero_tropical_fish.png";
    public const string GlassOrbTexPath = "res://images/vfx/imagination_beast/aero/aero_glass_orb.png";
    public const string SoapBubbleTexPath = "res://images/vfx/imagination_beast/aero/aero_soap_bubble.png";
    public const string WaterSlashTexPath = "res://images/vfx/imagination_beast/aero/aero_water_slash.png";
    public const string AuroraRibbonTexPath = "res://images/vfx/imagination_beast/aero/aero_aurora_ribbon.png";

    public static readonly string[] AllTheatreAssetPaths =
    [
        BubbleHaloTexPath,
        TropicalFishTexPath,
        GlassOrbTexPath,
        SoapBubbleTexPath,
        WaterSlashTexPath,
        AuroraRibbonTexPath,
    ];

    private enum RiderKind
    {
        SoapBubble,
        TropicalFish,
        AuroraRibbon,
        GlassOrb,
        WaterSlash,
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
    }

    private Control? _skyHost;
    private Control? _wallHost;
    private Control? _waveFrontHost;
    private NAeroSkyBackdropProps? _skyBackdropProps;
    private NAeroGlassLightLayer? _lightLayer;
    private NAeroStageProps? _stageProps;
    private Control? _boundSegment;
    private TextureRect? _boundInterior;
    private readonly List<WaveRiderProp> _waveRiders = new();
    private bool _built;

    private bool _hasStageSyncCache;
    private float _lastStageT = float.NaN;
    private Vector2 _lastStageHostSize;
    private bool _lastStageIsFullWorld;
    private bool _lastStageTargetIsAero;
    private bool _lastStagePrevIsAero;
    private bool _lastStageWaveActive;
    private bool _lastStageSkyVisible;
    private bool _lastStageWallVisible;
    private float _lastStagePaintProgress = float.NaN;
    private float _lastStageWaveProgress = float.NaN;
    private Vector2 _lastStageWaveOriginUv;
    private bool _lastStageLowPerf;

    private bool _hasWaveSyncCache;
    private float _lastWaveT = float.NaN;
    private float _lastWaveProgress = float.NaN;
    private Vector2 _lastWaveOriginUv;
    private Vector2 _lastWaveHostSize;
    private bool _lastWaveTargetIsAero;

    public bool IsMounted =>
        _built &&
        _wallHost != null &&
        GodotObject.IsInstanceValid(_wallHost);

    public int ActivePropCount =>
        (_skyBackdropProps != null && GodotObject.IsInstanceValid(_skyBackdropProps) ? _skyBackdropProps.PropCount : 0) +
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
        _hasStageSyncCache = false;
        _lastStageT = float.NaN;
        _lastStagePaintProgress = float.NaN;
        _lastStageWaveProgress = float.NaN;
        _hasWaveSyncCache = false;
        _lastWaveT = float.NaN;
        _lastWaveProgress = float.NaN;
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

        // 1. Sky Theatre Host: strictly BEHIND CorridorInterior so bubble sun-corona & tropical fish glide behind the 4 Gothic windows!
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

        _skyBackdropProps = new NAeroSkyBackdropProps
        {
            Name = "AeroSkyBackdropProps",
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

        // 3. Iridescent Soap-Bubble Wave-Front Cascade Host: surges along the morph frontier (behind combat actors!)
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

        // 4. Atmospheric Sunlit Caustic Light Shafts, Droplet Sconce Halos & Subtle Floor Water Glints
        //    mounted at index 0 inside _wallHost (behind upper wall props & combat actors!)
        _lightLayer = new NAeroGlassLightLayer
        {
            Name = "AeroGlassLightLayer",
            Position = Vector2.Zero,
            Size = segSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _wallHost.AddChild(_lightLayer);

        // 5. Upper Wall Floating Eco-Orbs, Aurora Ribbon Curls & Iridescent Soap Bubbles (strictly y <= 0.34!)
        _stageProps = new NAeroStageProps
        {
            Name = "AeroStageProps",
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

        // 24 soap bubbles, glossy tropical fish, aurora ribbons, eco-orbs & water slashes riding the radial bubble wave!
        (string Path, RiderKind Kind, Vector2 Size)[] riderSpecs =
        [
            (SoapBubbleTexPath,   RiderKind.SoapBubble,   new(104f, 104f)),
            (AuroraRibbonTexPath, RiderKind.AuroraRibbon, new(138f,  98f)),
            (TropicalFishTexPath, RiderKind.TropicalFish, new(118f,  92f)),
            (SoapBubbleTexPath,   RiderKind.SoapBubble,   new( 82f,  82f)),
            (WaterSlashTexPath,   RiderKind.WaterSlash,   new(124f, 100f)),
            (GlassOrbTexPath,     RiderKind.GlassOrb,     new( 88f,  88f)),
            (TropicalFishTexPath, RiderKind.TropicalFish, new(108f,  84f)),
            (AuroraRibbonTexPath, RiderKind.AuroraRibbon, new(126f,  90f)),
        ];

        const int count = 24;
        for (int i = 0; i < count; i++)
        {
            var (path, kind, sz) = riderSpecs[i % riderSpecs.Length];
            Texture2D? tex = LoadTex(path);
            if (tex == null)
                continue;

            var rect = new TextureRect
            {
                Texture = tex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Size = sz,
                PivotOffset = sz * 0.5f,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Visible = false,
            };
            _waveFrontHost.AddChild(rect);

            float ang = -MathF.PI + (i + 0.26f * ((i * 5) % 3 - 1)) * (MathF.Tau / count);
            float radialBias = ((i * 7) % 7 - 3) * 0.015f;
            _waveRiders.Add(new WaveRiderProp
            {
                Node = rect,
                Kind = kind,
                AngleRad = ang,
                RadialBias = radialBias,
                BaseSpin = ((i % 2) == 0 ? 1f : -1f) * (0.38f + (i % 4) * 0.16f),
                Phase = i * 0.88f,
                ScaleMul = 0.82f + (i % 3) * 0.14f,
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

        bool targetIsAero = ImaginationCorridorStyleSpec.IsAeroMotionMode(targetMotionMode);
        bool prevIsAero = ImaginationCorridorStyleSpec.IsAeroMotionMode(prevMotionMode);
        bool anyAeroVisible = paintProgress > 0.05f && (targetIsAero || (waveActive && prevIsAero));
        bool skyVisible = anyAeroVisible && !isFullWorld;
        bool wallVisible = anyAeroVisible && (!isFullWorld || waveActive || paintProgress > 0.25f);
        if (_skyHost != null && GodotObject.IsInstanceValid(_skyHost) && _skyHost.Visible != skyVisible)
            _skyHost.Visible = skyVisible;
        if (_wallHost != null && GodotObject.IsInstanceValid(_wallHost) && _wallHost.Visible != wallVisible)
            _wallHost.Visible = wallVisible;

        // Run iridescent soap-bubble wave-front cascade whenever Aero owns the wave frontier!
        bool aeroWaveRunning = waveActive && (waveSdfMode switch
        {
            1 => prevIsAero,
            >= 2 => false,
            _ => targetIsAero || (targetMotionMode < 0.5f && prevIsAero),
        });
        if (_waveFrontHost != null && GodotObject.IsInstanceValid(_waveFrontHost) && _waveFrontHost.Visible != aeroWaveRunning)
            _waveFrontHost.Visible = aeroWaveRunning;

        if (!skyVisible && _skyBackdropProps != null && GodotObject.IsInstanceValid(_skyBackdropProps))
            _skyBackdropProps.MarkHidden();
        if (!wallVisible && _lightLayer != null && GodotObject.IsInstanceValid(_lightLayer))
            _lightLayer.MarkHidden();

        if (!skyVisible && !wallVisible && !aeroWaveRunning)
        {
            _hasStageSyncCache = false;
            return;
        }

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float t = lowPerf ? MathF.Floor(timeSeconds * 30.0f) / 30.0f : timeSeconds;
        Vector2 hostSize = _wallHost!.Size;

        float maxDx = MathF.Max(waveOriginUv.X, 1.0f - waveOriginUv.X) * 2.133333f;
        float maxDy = MathF.Max(waveOriginUv.Y, 1.0f - waveOriginUv.Y);
        float maxFront = MathF.Sqrt(maxDx * maxDx + maxDy * maxDy) + 0.24f;

        float targetW = targetIsAero ? 1.0f : 0.0f;
        float prevW = prevIsAero ? 1.0f : 0.0f;

        if (skyVisible || wallVisible)
        {
            bool stageDirty = !_hasStageSyncCache ||
                t != _lastStageT ||
                hostSize != _lastStageHostSize ||
                isFullWorld != _lastStageIsFullWorld ||
                targetIsAero != _lastStageTargetIsAero ||
                prevIsAero != _lastStagePrevIsAero ||
                waveActive != _lastStageWaveActive ||
                skyVisible != _lastStageSkyVisible ||
                wallVisible != _lastStageWallVisible ||
                lowPerf != _lastStageLowPerf ||
                (waveActive
                    ? (MathF.Abs(waveProgress - _lastStageWaveProgress) > 0.0005f || waveOriginUv != _lastStageWaveOriginUv)
                    : MathF.Abs(paintProgress - _lastStagePaintProgress) > 0.0005f);

            if (stageDirty)
            {
                _hasStageSyncCache = true;
                _lastStageT = t;
                _lastStageHostSize = hostSize;
                _lastStageIsFullWorld = isFullWorld;
                _lastStageTargetIsAero = targetIsAero;
                _lastStagePrevIsAero = prevIsAero;
                _lastStageWaveActive = waveActive;
                _lastStageSkyVisible = skyVisible;
                _lastStageWallVisible = wallVisible;
                _lastStagePaintProgress = paintProgress;
                _lastStageWaveProgress = waveProgress;
                _lastStageWaveOriginUv = waveOriginUv;
                _lastStageLowPerf = lowPerf;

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
                    _stageProps.SyncState(t, hostSize, waveActive, waveProgress, waveOriginUv, maxFront, prevW, targetW, paintProgress, isFullWorld);
                }
            }
        }

        if (aeroWaveRunning)
        {
            float wp = Mathf.Clamp(waveProgress, 0f, 1f);
            bool waveDirty = !_hasWaveSyncCache ||
                t != _lastWaveT ||
                (!lowPerf && MathF.Abs(wp - _lastWaveProgress) > 0.0001f) ||
                (lowPerf && MathF.Abs(wp - _lastWaveProgress) > 0.01f) ||
                waveOriginUv != _lastWaveOriginUv ||
                hostSize != _lastWaveHostSize ||
                targetIsAero != _lastWaveTargetIsAero;

            if (waveDirty)
            {
                _hasWaveSyncCache = true;
                _lastWaveT = t;
                _lastWaveProgress = wp;
                _lastWaveOriginUv = waveOriginUv;
                _lastWaveHostSize = hostSize;
                _lastWaveTargetIsAero = targetIsAero;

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

                    // Track the exact 6-lobe soap-bubble swell radius of eval_corr_aero_bubble_sd() in GLSL!
                    float swell = EvalAeroBubbleSwell(r.AngleRad, wp);
                    float radius = wp * maxFront + swell + r.RadialBias + (targetIsAero ? -0.015f : 0.018f);
                    if (radius < 0.03f)
                    {
                        if (r.Node.Visible)
                            r.Node.Visible = false;
                        continue;
                    }

                    float uvX = waveOriginUv.X + (MathF.Cos(r.AngleRad) * radius) / 2.133333f;
                    float uvY = waveOriginUv.Y + MathF.Sin(r.AngleRad) * radius;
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
                    float driftY = MathF.Cos(t * 2.0f + r.Phase) * 7f - wp * 10f;
                    r.Node.Position = new Vector2(uvX * hostSize.X - piv.X + driftX, uvY * hostSize.Y - piv.Y + driftY);

                    switch (r.Kind)
                    {
                        case RiderKind.TropicalFish:
                        {
                            bool facingLeft = MathF.Cos(r.AngleRad) < 0f;
                            if (r.Node.FlipH != facingLeft)
                                r.Node.FlipH = facingLeft;
                            r.Node.Rotation = MathF.Sin(t * 3.2f + r.Phase) * 0.14f;
                            float swimFlex = 0.90f + 0.10f * MathF.Sin(t * 6.4f + r.Phase);
                            float sc = r.ScaleMul * (0.90f + 0.16f * MathF.Sin(wp * MathF.PI));
                            r.Node.Scale = new Vector2(sc, sc * swimFlex);
                            r.Node.Modulate = new Color(0.96f, 1.00f, 1.00f, 0.92f * env);
                            break;
                        }

                        case RiderKind.WaterSlash:
                        {
                            r.Node.Rotation = r.AngleRad + MathF.PI * 0.5f + MathF.Sin(t * 2.4f + r.Phase) * 0.16f;
                            float sc = r.ScaleMul * (0.88f + 0.22f * MathF.Sin(wp * MathF.PI));
                            r.Node.Scale = new Vector2(sc, sc);
                            r.Node.Modulate = new Color(0.92f, 0.99f, 1.00f, 0.88f * env);
                            break;
                        }

                        case RiderKind.AuroraRibbon:
                        {
                            r.Node.Rotation = r.AngleRad * 0.35f + MathF.Sin(t * 1.9f + r.Phase) * 0.22f;
                            float stretch = 0.92f + 0.10f * MathF.Sin(t * 3.1f + r.Phase);
                            float sc = r.ScaleMul * (0.90f + 0.18f * MathF.Sin(wp * MathF.PI));
                            r.Node.Scale = new Vector2(sc * stretch, sc / stretch);
                            r.Node.Modulate = new Color(0.96f, 1.00f, 1.00f, 0.86f * env);
                            break;
                        }

                        case RiderKind.GlassOrb:
                        {
                            r.Node.Rotation = MathF.Sin(t * 1.5f + r.Phase) * 0.15f;
                            float sc = r.ScaleMul * (0.86f + 0.16f * MathF.Sin(wp * MathF.PI));
                            r.Node.Scale = new Vector2(sc, sc);
                            r.Node.Modulate = new Color(0.96f, 1.00f, 1.00f, 0.90f * env);
                            break;
                        }

                        default: // SoapBubble
                        {
                            r.Node.Rotation = t * r.BaseSpin * 0.35f + r.Phase;
                            float wobble = 0.94f + 0.06f * MathF.Sin(t * 4.2f + r.Phase);
                            float sc = r.ScaleMul * (targetIsAero ? (1.10f - 0.14f * wp) : (0.94f + 0.18f * wp));
                            r.Node.Scale = new Vector2(sc * wobble, sc * (2.0f - wobble));
                            r.Node.Modulate = new Color(0.96f, 1.00f, 1.00f, 0.88f * env);
                            break;
                        }
                    }
                }
            }
        }
    }

    internal static float EvalAeroBubbleSwell(float ang, float wp) =>
        MathF.Sin(ang * 6.0f + wp * 4.2f) * 0.044f
        + MathF.Cos(ang * 4.0f - wp * 3.1f + 0.85f) * 0.028f
        + MathF.Sin(ang * 9.0f + wp * 5.8f - 1.20f) * 0.014f;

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
            float front = waveProgress * maxFront + EvalAeroBubbleSwell(ang, waveProgress);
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
///   - Radiant soft sunlit bubble sun-corona pulse in Arch #3 (<c>uv = 0.626, 0.208</c>)
///   - Slowly rotating iridescent hollow bubble halo framing the sun-flare
///   - 4 glossy tropical glass fish swimming smoothly at 60 FPS across the sunlit cerulean sky arches!
/// </summary>
public partial class NAeroSkyBackdropProps : Control
{
    private sealed class SkyPropEntry
    {
        public required TextureRect Node { get; init; }
        public required bool IsFish { get; init; }
        public required Vector2 BaseUv { get; init; }
        public required float BaseAlpha { get; init; }
        public required float Phase { get; init; }
        public required float Speed { get; init; }
        public required float Amplitude { get; init; }
        public required bool FlipH { get; init; }
    }

    private static readonly Color CyanCorona = new(0.36f, 0.94f, 1.00f, 1.0f);
    private static readonly Color AquaMint = new(0.42f, 1.00f, 0.86f, 1.0f);
    private static readonly Color SpringLime = new(0.68f, 0.98f, 0.60f, 1.0f);
    private static readonly Color PearlRose = new(0.98f, 0.78f, 0.95f, 1.0f);
    private static readonly Color SunWhite = new(0.95f, 1.00f, 1.00f, 1.0f);

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(256, 768);
    private readonly List<SkyPropEntry> _entries = new();
    private float _t;
    private float _presence;
    private bool _hasDrawnFrame;
    private float _lastDrawnTime;
    private float _lastDrawnPresence;
    private bool _lastDrawnLowPerf;

    internal void MarkHidden()
    {
        _hasDrawnFrame = false;
    }

    public int PropCount => _entries.Count;

    public void Build(Vector2 segSize)
    {
        _entries.Clear();
        Size = segSize;

        // Rotating iridescent hollow bubble halo framing Arch #3's sunlit bubble flare!
        AddSkyProp(
            NAeroTheatreStage.BubbleHaloTexPath,
            isFish: false,
            baseUv: new Vector2(0.626f, 0.208f),
            size: new Vector2(368f, 368f),
            alpha: 0.42f,
            phase: 0.0f,
            speed: 0.14f,
            amp: 1.0f,
            flipH: false);

        // 4 gliding glossy tropical glass fish swimming gracefully across the 4 sunlit sky arches!
        AddSkyProp(
            NAeroTheatreStage.TropicalFishTexPath,
            isFish: true,
            baseUv: new Vector2(0.12f, 0.236f),
            size: new Vector2(138f, 108f),
            alpha: 0.92f,
            phase: 0.25f,
            speed: 0.024f,
            amp: 11.5f,
            flipH: false);
        AddSkyProp(
            NAeroTheatreStage.TropicalFishTexPath,
            isFish: true,
            baseUv: new Vector2(0.40f, 0.162f),
            size: new Vector2(114f, 89f),
            alpha: 0.84f,
            phase: 1.65f,
            speed: 0.019f,
            amp: 9.0f,
            flipH: false);
        AddSkyProp(
            NAeroTheatreStage.TropicalFishTexPath,
            isFish: true,
            baseUv: new Vector2(0.73f, 0.264f),
            size: new Vector2(146f, 114f),
            alpha: 0.90f,
            phase: 3.10f,
            speed: 0.027f,
            amp: 12.5f,
            flipH: false);
        AddSkyProp(
            NAeroTheatreStage.TropicalFishTexPath,
            isFish: true,
            baseUv: new Vector2(0.89f, 0.184f),
            size: new Vector2(104f, 81f),
            alpha: 0.78f,
            phase: 4.45f,
            speed: -0.018f,
            amp: 8.5f,
            flipH: true);
    }

    private void AddSkyProp(
        string texPath,
        bool isFish,
        Vector2 baseUv,
        Vector2 size,
        float alpha,
        float phase,
        float speed,
        float amp,
        bool flipH)
    {
        Texture2D? tex = NAeroTheatreStage.LoadTex(texPath);
        if (tex == null)
            return;

        Vector2 piv = size * 0.5f;
        var rect = new TextureRect
        {
            Texture = tex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = new Vector2(baseUv.X * Size.X - piv.X, baseUv.Y * Size.Y - piv.Y),
            Size = size,
            PivotOffset = piv,
            FlipH = flipH,
            MouseFilter = MouseFilterEnum.Ignore,
            Modulate = new Color(0.98f, 1.00f, 1.00f, alpha),
        };
        AddChild(rect);
        _entries.Add(new SkyPropEntry
        {
            Node = rect,
            IsFish = isFish,
            BaseUv = baseUv,
            BaseAlpha = alpha,
            Phase = phase,
            Speed = speed,
            Amplitude = amp,
            FlipH = flipH,
        });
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

        for (int i = 0; i < _entries.Count; i++)
        {
            SkyPropEntry e = _entries[i];
            if (!GodotObject.IsInstanceValid(e.Node))
                continue;

            float presence = NAeroTheatreStage.EvaluatePropPresence(
                e.BaseUv, waveActive, waveProgress, waveOriginUv, maxFront, prevW, targetW, paintProgress);
            if (presence <= 0.01f)
            {
                if (e.Node.Visible)
                    e.Node.Visible = false;
                continue;
            }

            if (!e.Node.Visible)
                e.Node.Visible = true;
            float easeScale = Mathf.Lerp(0.76f, 1.0f, Mathf.SmoothStep(0f, 1f, presence));
            Vector2 piv = e.Node.PivotOffset;

            if (!e.IsFish)
            {
                float breathe = 1.0f + 0.042f * MathF.Sin(t * 1.40f);
                e.Node.Position = new Vector2(e.BaseUv.X * hostSize.X - piv.X, e.BaseUv.Y * hostSize.Y - piv.Y);
                e.Node.Rotation = t * e.Speed;
                e.Node.Scale = new Vector2(easeScale * breathe, easeScale * breathe);
                e.Node.Modulate = new Color(0.96f, 1.00f, 1.00f, e.BaseAlpha * (0.84f + 0.16f * MathF.Sin(t * 1.75f)) * presence);
            }
            else
            {
                float ux = (e.BaseUv.X + t * e.Speed) % 1.24f;
                if (ux < 0f)
                    ux += 1.24f;
                float worldX = (ux - 0.12f) * hostSize.X - piv.X;
                float baseY = e.BaseUv.Y * hostSize.Y - piv.Y;
                float swimY = MathF.Sin(t * 1.55f + e.Phase) * e.Amplitude
                            + MathF.Cos(t * 0.84f + e.Phase * 1.6f) * (e.Amplitude * 0.35f);
                float tailSway = 0.93f + 0.07f * MathF.Sin(t * 4.4f + e.Phase * 2.1f);
                float dirSign = e.FlipH ? -1f : 1f;
                float pitch = MathF.Cos(t * 1.55f + e.Phase) * 0.075f * dirSign;

                e.Node.Position = new Vector2(worldX, baseY + swimY);
                e.Node.Rotation = pitch;
                e.Node.Scale = new Vector2(easeScale, easeScale * tailSway);
                e.Node.Modulate = new Color(0.98f, 1.00f, 1.00f, e.BaseAlpha * presence);
            }
        }

        if (_presence <= 0.01f)
        {
            _hasDrawnFrame = false;
            return;
        }

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float minTimeStep = lowPerf ? NRealismTheatreStage.LowPerfRedrawInterval * 0.99f : 0.0001f;
        if (!sizeChanged &&
            _hasDrawnFrame &&
            lowPerf == _lastDrawnLowPerf &&
            MathF.Abs(_presence - _lastDrawnPresence) <= 0.004f &&
            MathF.Abs(t - _lastDrawnTime) < minTimeStep)
        {
            return;
        }

        _hasDrawnFrame = true;
        _lastDrawnTime = t;
        _lastDrawnPresence = _presence;
        _lastDrawnLowPerf = lowPerf;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float a = _presence;
        if (a <= 0.01f || Size.X < 100f || Size.Y < 100f)
            return;

        // Radiant soft sunlit bubble sun-corona pulse centered cleanly inside Arch #3 (0.626, 0.208)!
        Vector2 sunPos = new(Size.X * 0.626f, Size.Y * 0.208f);
        float breath = 0.90f + 0.10f * MathF.Sin(_t * 1.65f) + 0.04f * MathF.Cos(_t * 2.95f);
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        _triBatch.AddDisc(canvasRid, sunPos, 235f * breath, new Color(CyanCorona.R, CyanCorona.G, CyanCorona.B, 0.075f * a), 40);
        _triBatch.AddDisc(canvasRid, sunPos, 165f * breath, new Color(AquaMint.R, AquaMint.G, AquaMint.B, 0.105f * a), 36);
        _triBatch.AddDisc(canvasRid, sunPos, 108f * breath, new Color(SunWhite.R, SunWhite.G, SunWhite.B, 0.145f * a), 32);

        // Delicate rotating iridescent bubble sun-corona lens flare rays (strictly convex quads!)
        for (int i = 0; i < 4; i++)
        {
            float ang = _t * 0.11f + i * (MathF.PI * 0.25f);
            Vector2 axis = new(MathF.Cos(ang), MathF.Sin(ang));
            Vector2 perp = new(-axis.Y, axis.X);
            float rayLen = (i % 2 == 0 ? 225f : 158f) * breath;
            float rayW = (i % 2 == 0 ? 9.0f : 6.2f);
            Color rayCol = (i % 3) switch
            {
                0 => SunWhite,
                1 => SpringLime,
                _ => PearlRose,
            };
            _triBatch.AddQuad(
                canvasRid,
                sunPos + axis * rayLen,
                sunPos + perp * rayW,
                sunPos - axis * rayLen,
                sunPos - perp * rayW,
                new Color(rayCol.R, rayCol.G, rayCol.B, (i % 2 == 0 ? 0.12f : 0.085f) * a));
        }
        _triBatch.Flush(canvasRid);
    }
}

/// <summary>
/// Atmospheric 60 FPS Frutiger Aero corridor lighting layer mounted behind upper wall props &amp; combat actors:
///   - Convex-quad sunlit aqua-lime caustic light shafts streaming diagonally through the 4 Gothic lancets
///   - 6 pixel-locked glossy cyan-aqua droplet sconce halos at <c>x = [0.204, 0.288, 0.464, 0.537, 0.714, 0.797], y = 0.313</c>
///   - Delicate horizontal water-caustic reflection glints shimmering gently across the reflective water floor!
/// All filled polygons are strictly convex quads/triangles!
/// </summary>
public partial class NAeroGlassLightLayer : Control
{
    private static readonly float[] ArchXs = [0.118f, 0.376f, 0.624f, 0.882f];
    private static readonly float[] SconceXs = [0.204f, 0.288f, 0.464f, 0.537f, 0.714f, 0.797f];

    private static readonly Color AquaBeam = new(0.46f, 0.94f, 1.00f, 1.0f);
    private static readonly Color LimeBeam = new(0.56f, 0.98f, 0.74f, 1.0f);
    private static readonly Color PearlWhite = new(0.92f, 0.99f, 1.00f, 1.0f);
    private static readonly Color DropletTeal = new(0.18f, 0.82f, 0.96f, 1.0f);
    private static readonly Color DropletMint = new(0.42f, 0.98f, 0.88f, 1.0f);
    private static readonly Color CausticCyan = new(0.74f, 0.99f, 1.00f, 1.0f);

    private static readonly Color BokehRose = new(0.96f, 0.80f, 0.96f, 1.0f);

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 4096);
    private readonly Vector2[] _hexBuf = new Vector2[6];
    private float _t;
    private float _presence;
    private bool _isFullWorld;
    private bool _hasDrawnFrame;
    private float _lastDrawnTime;
    private float _lastDrawnPresence;
    private bool _lastDrawnFullWorld;
    private bool _lastDrawnLowPerf;

    internal void MarkHidden()
    {
        _hasDrawnFrame = false;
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
        if (Visible != wantVisible)
            Visible = wantVisible;
        if (!wantVisible)
        {
            _hasDrawnFrame = false;
            return;
        }

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float minTimeStep = lowPerf ? NRealismTheatreStage.LowPerfRedrawInterval * 0.99f : 0.0001f;
        if (!sizeChanged &&
            _hasDrawnFrame &&
            _isFullWorld == _lastDrawnFullWorld &&
            lowPerf == _lastDrawnLowPerf &&
            MathF.Abs(_presence - _lastDrawnPresence) <= 0.004f &&
            MathF.Abs(_t - _lastDrawnTime) < minTimeStep)
        {
            return;
        }

        _hasDrawnFrame = true;
        _lastDrawnTime = _t;
        _lastDrawnPresence = _presence;
        _lastDrawnFullWorld = _isFullWorld;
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
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        if (_isFullWorld)
        {
            DrawFullWorldSkyAtmosphere(canvasRid, w, h, a);
            _triBatch.Flush(canvasRid);
            return;
        }

        // 1. Convex-quad sunlit aqua-lime caustic light shafts streaming diagonally through the 4 Gothic lancets
        for (int i = 0; i < ArchXs.Length; i++)
        {
            float ax = ArchXs[i] * w;
            bool isSunArch = i == 2;
            float sway = MathF.Sin(_t * 0.62f + i * 1.35f) * 14f;
            float breath = 0.80f + 0.20f * MathF.Sin(_t * 1.15f + i * 1.72f);
            float topHalfW = w * (isSunArch ? 0.044f : 0.038f);
            float botHalfW = w * (isSunArch ? 0.094f : 0.082f);
            float slantDx = -w * 0.064f + sway;

            Vector2 tl = new(ax - topHalfW, h * 0.135f);
            Vector2 tr = new(ax + topHalfW, h * 0.135f);
            Vector2 br = new(ax + slantDx + botHalfW, h * 0.62f);
            Vector2 bl = new(ax + slantDx - botHalfW, h * 0.62f);

            Color outerCol = isSunArch ? AquaBeam.Lerp(PearlWhite, 0.25f) : AquaBeam;
            _triBatch.AddQuad(
                canvasRid, tl, tr, br, bl,
                new Color(outerCol.R, outerCol.G, outerCol.B, (isSunArch ? 0.082f : 0.056f) * breath * a));

            Color innerCol = isSunArch ? PearlWhite.Lerp(LimeBeam, 0.35f) : LimeBeam;
            _triBatch.AddQuad(
                canvasRid,
                tl.Lerp(tr, 0.26f),
                tl.Lerp(tr, 0.74f),
                bl.Lerp(br, 0.72f),
                bl.Lerp(br, 0.28f),
                new Color(innerCol.R, innerCol.G, innerCol.B, (isSunArch ? 0.064f : 0.046f) * breath * a));
        }

        // 2. Six pixel-locked glossy cyan-aqua droplet sconce halos at x = [0.204, 0.288, 0.464, 0.537, 0.714, 0.797], y = 0.313
        for (int i = 0; i < SconceXs.Length; i++)
        {
            Vector2 scPos = new(SconceXs[i] * w, h * 0.313f);
            float breath = 0.88f + 0.12f * MathF.Sin(_t * 2.25f + i * 1.55f)
                         + 0.04f * MathF.Cos(_t * 3.90f - i * 1.95f);

            _triBatch.AddDisc(canvasRid, scPos, 52f * breath, new Color(DropletTeal.R, DropletTeal.G, DropletTeal.B, 0.088f * breath * a));
            _triBatch.AddDisc(canvasRid, scPos, 32f * breath, new Color(DropletMint.R, DropletMint.G, DropletMint.B, 0.145f * breath * a));
            _triBatch.AddDisc(canvasRid, scPos, 15f * breath, new Color(PearlWhite.R, PearlWhite.G, PearlWhite.B, 0.220f * breath * a));
            _triBatch.AddFourPointStar(
                canvasRid,
                scPos + new Vector2(-2f, -3f),
                9.5f * breath,
                _t * 0.65f + i * 0.8f,
                new Color(PearlWhite.R, PearlWhite.G, PearlWhite.B, 0.36f * breath * a));
        }

        // 3. Delicate horizontal water-caustic reflection glints shimmering gently across the reflective water floor!
        //    Strictly low-alpha translucent slender convex quads + fine water glints (ZERO floor clutter!)
        int glintBandCount = ThingsPerfProfile.IsLowPerfEnabled ? 7 : 12;
        for (int i = 0; i < glintBandCount; i++)
        {
            float fi = i;
            float rowT = (i % 4) / 3.0f;
            float yFrac = 0.468f + rowT * 0.275f + MathF.Sin(_t * 0.95f + fi * 1.7f) * 0.004f;
            float driftSpeed = 0.014f + (i % 3) * 0.006f;
            float uCenter = 0.08f + ((fi * 0.173f + _t * driftSpeed) % 0.84f);
            float cx = uCenter * w;
            float cy = yFrac * h;

            float shimmer = 0.45f + 0.55f * MathF.Sin(_t * (1.85f + (i % 3) * 0.55f) + fi * 2.3f);
            float halfW = w * (0.026f + rowT * 0.024f) * (0.80f + 0.20f * shimmer);
            float halfH = MathF.Max(2.6f, h * (0.0024f + rowT * 0.0018f));
            float edgeCalm = 1.0f - Mathf.SmoothStep(0.66f, 0.96f, MathF.Abs(uCenter - 0.5f) * 2.0f) * 0.55f;
            float depthCalm = 1.0f - rowT * 0.38f;
            float alpha = (0.068f + 0.056f * shimmer) * edgeCalm * depthCalm * a;

            Color cCol = (i % 3 == 0) ? LimeBeam.Lerp(PearlWhite, 0.55f) : CausticCyan;
            // Strictly convex diamond-ribbon quad
            _triBatch.AddQuad(
                canvasRid,
                new Vector2(cx - halfW, cy),
                new Vector2(cx, cy - halfH),
                new Vector2(cx + halfW, cy),
                new Vector2(cx, cy + halfH),
                new Color(cCol.R, cCol.G, cCol.B, alpha));

            if (i % 3 == 0 && shimmer > 0.62f)
            {
                AddStarBatched(
                    canvasRid,
                    new Vector2(cx, cy),
                    (6.5f + rowT * 3.5f) * shimmer,
                    0f,
                    new Color(PearlWhite.R, PearlWhite.G, PearlWhite.B, 0.24f * shimmer * depthCalm * a));
            }
        }

        _triBatch.Flush(canvasRid);
    }

    private void AddStarBatched(Rid canvasRid, Vector2 center, float radius, float rotRad, Color color)
    {
        float thin = radius * 0.20f;
        float ca = MathF.Cos(rotRad);
        float sa = MathF.Sin(rotRad);
        Vector2 axX = new(ca, sa);
        Vector2 axY = new(-sa, ca);

        _triBatch.AddQuad(
            canvasRid,
            center - axX * radius,
            center + axY * thin,
            center + axX * radius,
            center - axY * thin,
            color);

        _triBatch.AddQuad(
            canvasRid,
            center - axY * radius,
            center + axX * thin,
            center + axY * radius,
            center - axX * thin,
            color);
    }

    private void AddHexBokehBatched(Rid canvasRid, Vector2 center, float radius, float rotRad, Color color)
    {
        for (int k = 0; k < 6; k++)
        {
            float ang = rotRad + k * (MathF.Tau / 6f);
            _hexBuf[k] = new Vector2(center.X + MathF.Cos(ang) * radius, center.Y + MathF.Sin(ang) * radius);
        }
        _triBatch.AddPolygonFan(canvasRid, center, _hexBuf, 6, color);
    }

    private void DrawFullWorldSkyAtmosphere(Rid canvasRid, float w, float h, float a)
    {
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        // 1. 18 rising iridescent bokeh discs & soft soap-bubble rings strictly in upper sky (y < 0.52, zero allocs, Boss-calmed!)
        int bokehCount = lowPerf ? 11 : 18;
        int arcPts = lowPerf ? 12 : 18;
        for (int i = 0; i < bokehCount; i++)
        {
            float seed = i * 1.6180339f;
            float riseSpeed = 0.024f + (i % 5) * 0.007f;
            float cyc = (_t * riseSpeed + (seed % 1.0f)) % 1.0f;
            if (cyc < 0f)
                cyc += 1.0f;

            float baseU = ((i * 0.381966f + 0.09f) % 0.82f) + 0.09f;
            float xFrac = Mathf.Clamp(baseU + MathF.Sin(_t * (0.65f + (i % 3) * 0.22f) + seed * 3.8f) * 0.018f, 0.08f, 0.92f);
            float yFrac = Mathf.Lerp(0.49f, 0.04f, cyc);

            // Softly attenuate bokeh behind the translucent cyan Boss whale (x = 0.52..0.85, y = 0.22..0.56)
            float inBossX = Mathf.SmoothStep(0.48f, 0.55f, xFrac) * (1.0f - Mathf.SmoothStep(0.82f, 0.88f, xFrac));
            float inBossY = Mathf.SmoothStep(0.18f, 0.26f, yFrac);
            float bossCalm = 1.0f - 0.72f * inBossX * inBossY;

            float life = MathF.Sin(cyc * MathF.PI);
            float shimmer = 0.68f + 0.32f * MathF.Sin(_t * (1.8f + (i % 4) * 0.45f) + seed * 5.2f);
            float alpha = life * shimmer * bossCalm * a;
            if (alpha <= 0.02f)
                continue;

            Vector2 pos = new(xFrac * w, yFrac * h);
            float rad = 5.5f + (i % 5) * 3.4f;
            Color tint = (i % 4) switch
            {
                0 => AquaBeam,
                1 => LimeBeam,
                2 => PearlWhite,
                _ => BokehRose,
            };

            _triBatch.AddDisc(canvasRid, pos, rad, new Color(tint.R, tint.G, tint.B, 0.125f * alpha), arcPts);
            if (i % 2 == 0)
            {
                _triBatch.AddFeatheredEllipticalArc(canvasRid, pos, rad, 1.0f, 0f, MathF.Tau, arcPts, new Color(PearlWhite.R, PearlWhite.G, PearlWhite.B, 0.28f * alpha), 1.35f);
                _triBatch.AddDisc(canvasRid, pos + new Vector2(-rad * 0.32f, -rad * 0.30f), rad * 0.22f, new Color(PearlWhite.R, PearlWhite.G, PearlWhite.B, 0.38f * alpha), 10);
            }
        }

        // 2. Soft diagonal hexagonal sunburst lens-flare bokeh radiating from Eco-Earth sun burst (0.369, 0.148),
        //    kept strictly left of x = 0.52 so lens flares never cross the Boss whale's face!
        Vector2 sunOrigin = new(0.369f * w, 0.148f * h);
        Vector2 flareDir = new(0.145f * w, 0.205f * h);
        float swayFlare = MathF.Sin(_t * 0.55f) * 0.032f;
        int flareArcPts = lowPerf ? 16 : 24;
        for (int i = 0; i < 4; i++)
        {
            float stepT = 0.30f + i * 0.24f + swayFlare * (i + 1) * 0.35f;
            Vector2 fPos = sunOrigin + flareDir * stepT;
            float fRad = (15f + (i % 3) * 11f) * (0.94f + 0.06f * MathF.Sin(_t * 1.35f + i * 1.4f));
            float fAlpha = (0.115f - i * 0.016f) * (0.78f + 0.22f * MathF.Sin(_t * 1.6f + i * 2.1f)) * a;
            if (fAlpha <= 0.01f)
                continue;

            Color fCol = (i % 3) switch
            {
                0 => PearlWhite,
                1 => AquaBeam.Lerp(PearlWhite, 0.48f),
                _ => LimeBeam.Lerp(PearlWhite, 0.52f),
            };
            if (i % 2 == 0)
            {
                AddHexBokehBatched(canvasRid, fPos, fRad, 0.26f + i * 0.12f, new Color(fCol.R, fCol.G, fCol.B, fAlpha));
            }
            else
            {
                _triBatch.AddDisc(canvasRid, fPos, fRad, new Color(fCol.R, fCol.G, fCol.B, fAlpha * 0.90f), flareArcPts);
                _triBatch.AddFeatheredEllipticalArc(canvasRid, fPos, fRad, 1.0f, 0f, MathF.Tau, flareArcPts, new Color(BokehRose.R, BokehRose.G, BokehRose.B, fAlpha * 1.55f), 1.6f);
            }
        }

        // 3. Zero-alloc four-point sunlight sparkles across waterfall mist spray (x=0.25..0.33, y=0.53) & sunlit horizon lagoon (y=0.548..0.648, clear of HP bars!)
        int glintCount = lowPerf ? 6 : 10;
        for (int i = 0; i < glintCount; i++)
        {
            float fi = i;
            float phase = fi * 1.91f + 0.35f;
            float tw = MathF.Max(0f, MathF.Sin(_t * (1.75f + (i % 3) * 0.48f) + phase));
            tw *= tw;
            if (tw <= 0.08f)
                continue;

            float gx = (i < 3)
                ? (0.258f + i * 0.036f + MathF.Sin(_t * 1.4f + fi) * 0.008f) // eco-city waterfall spray glints
                : (0.12f + ((fi * 0.163f + 0.07f) % 0.78f) + MathF.Sin(_t * 0.42f + fi) * 0.014f);
            float gy = (i < 3)
                ? (0.524f + (i % 2) * 0.018f)
                : (0.550f + (i % 4) * 0.029f); // 0.550..0.637 — safely above white HP bars!
            float sz = (6.5f + (i % 3) * 3.2f) * (0.55f + 0.45f * tw);
            AddStarBatched(
                canvasRid,
                new Vector2(gx * w, gy * h),
                sz,
                MathF.Sin(_t * 0.6f + phase) * 0.16f,
                new Color(PearlWhite.R, PearlWhite.G, PearlWhite.B, 0.52f * tw * a));
        }
    }
}

/// <summary>
/// Upper-wall floating Frutiger Aero stage props strictly confined to <c>y &lt;= 0.34</c>
/// (ZERO combat-floor clutter, never obscuring wall niches!):
///   - 3 hovering crystal eco-orbs (<c>aero_glass_orb.png</c>) above the 3 pillar capitals (corridor mode)
///   - 4 sweeping Vista/XMB aurora ribbon curls (<c>aero_aurora_ribbon.png</c>) framing the upper arch corners &amp; spandrels (corridor mode)
///   - 6 gently bobbing / rising iridescent soap bubbles (<c>aero_soap_bubble.png</c>) across upper air
///   - 3 glossy tropical glass fish (<c>aero_tropical_fish.png</c>) gliding serenely along the upper sky in full-world mode!
/// </summary>
public partial class NAeroStageProps : Control
{
    private enum StagePropKind
    {
        EcoOrb,
        AuroraRibbon,
        SoapBubble,
        SkyFish,
    }

    private sealed class StagePropEntry
    {
        public required TextureRect Node { get; init; }
        public required StagePropKind Kind { get; init; }
        public required Vector2 BaseUv { get; init; }
        public required float BaseAlpha { get; init; }
        public required float Phase { get; init; }
        public required float Speed { get; init; }
        public required float Amplitude { get; init; }
        public required bool FlipH { get; init; }
    }

    private readonly List<StagePropEntry> _entries = new();

    public int PropCount => _entries.Count;

    public void Build(Vector2 segSize)
    {
        _entries.Clear();
        Size = segSize;

        // 1. Three hovering crystal eco-orbs framed gently near the 3 upper pillar capitals (y = 0.116, clear of wall niches!)
        float[] pillarXs = [0.248f, 0.500f, 0.752f];
        for (int i = 0; i < pillarXs.Length; i++)
        {
            AddStageProp(
                NAeroTheatreStage.GlassOrbTexPath,
                StagePropKind.EcoOrb,
                baseUv: new Vector2(pillarXs[i], 0.116f),
                size: new Vector2(78f, 78f),
                alpha: 0.84f,
                phase: i * 1.45f,
                speed: 0.92f + (i % 2) * 0.14f,
                amp: 6.5f,
                flipH: false);
        }

        // 2. Sweeping Vista/XMB aurora ribbon curls framing upper arch corners & spandrels (strictly y <= 0.14!)
        AddStageProp(
            NAeroTheatreStage.AuroraRibbonTexPath,
            StagePropKind.AuroraRibbon,
            baseUv: new Vector2(0.048f, 0.105f),
            size: new Vector2(215f, 152f),
            alpha: 0.84f,
            phase: 0.2f,
            speed: 0.72f,
            amp: 0.055f,
            flipH: false);
        AddStageProp(
            NAeroTheatreStage.AuroraRibbonTexPath,
            StagePropKind.AuroraRibbon,
            baseUv: new Vector2(0.952f, 0.105f),
            size: new Vector2(215f, 152f),
            alpha: 0.84f,
            phase: 1.9f,
            speed: 0.68f,
            amp: 0.055f,
            flipH: true);
        AddStageProp(
            NAeroTheatreStage.AuroraRibbonTexPath,
            StagePropKind.AuroraRibbon,
            baseUv: new Vector2(0.376f, 0.088f),
            size: new Vector2(154f, 108f),
            alpha: 0.68f,
            phase: 2.8f,
            speed: 0.82f,
            amp: 0.048f,
            flipH: false);
        AddStageProp(
            NAeroTheatreStage.AuroraRibbonTexPath,
            StagePropKind.AuroraRibbon,
            baseUv: new Vector2(0.624f, 0.088f),
            size: new Vector2(154f, 108f),
            alpha: 0.68f,
            phase: 4.1f,
            speed: 0.78f,
            amp: 0.048f,
            flipH: true);

        // 3. Six gently bobbing iridescent soap bubbles framed across upper Gothic arches (strictly y <= 0.31!)
        (Vector2 Uv, Vector2 Size, float Alpha)[] bubbleSpecs =
        [
            (new(0.155f, 0.268f), new(82f, 82f), 0.84f),
            (new(0.322f, 0.155f), new(64f, 64f), 0.78f),
            (new(0.428f, 0.295f), new(74f, 74f), 0.80f),
            (new(0.578f, 0.285f), new(78f, 78f), 0.82f),
            (new(0.686f, 0.148f), new(62f, 62f), 0.78f),
            (new(0.844f, 0.262f), new(80f, 80f), 0.84f),
        ];
        for (int i = 0; i < bubbleSpecs.Length; i++)
        {
            var (uv, sz, alpha) = bubbleSpecs[i];
            AddStageProp(
                NAeroTheatreStage.SoapBubbleTexPath,
                StagePropKind.SoapBubble,
                baseUv: uv,
                size: sz,
                alpha: alpha,
                phase: i * 1.18f,
                speed: 0.76f + (i % 3) * 0.16f,
                amp: 13f + (i % 2) * 5f,
                flipH: (i % 2) == 1);
        }

        // 4. Four glossy tropical glass fish gliding across the upper open aurora sky (full-world mode only, y = 0.065..0.195, readable in 12fps GIFs!)
        (Vector2 Uv, Vector2 Size, float Alpha, float Speed, bool GoingLeft)[] skyFishSpecs =
        [
            (new(0.47f, 0.105f), new(84f, 66f), 0.84f, 0.018f, false),
            (new(0.75f, 0.082f), new(70f, 55f), 0.76f, 0.015f, true),
            (new(0.16f, 0.172f), new(74f, 58f), 0.78f, 0.016f, false),
            (new(0.61f, 0.158f), new(64f, 50f), 0.72f, 0.013f, true),
        ];
        for (int i = 0; i < skyFishSpecs.Length; i++)
        {
            var (uv, sz, alpha, speed, goingLeft) = skyFishSpecs[i];
            AddStageProp(
                NAeroTheatreStage.TropicalFishTexPath,
                StagePropKind.SkyFish,
                baseUv: uv,
                size: sz,
                alpha: alpha,
                phase: i * 2.05f + 0.6f,
                speed: speed,
                amp: 0.014f + (i % 2) * 0.005f,
                flipH: goingLeft);
        }
    }

    private void AddStageProp(
        string texPath,
        StagePropKind kind,
        Vector2 baseUv,
        Vector2 size,
        float alpha,
        float phase,
        float speed,
        float amp,
        bool flipH)
    {
        Texture2D? tex = NAeroTheatreStage.LoadTex(texPath);
        if (tex == null)
            return;

        Vector2 piv = size * 0.5f;
        var rect = new TextureRect
        {
            Texture = tex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = new Vector2(baseUv.X * Size.X - piv.X, baseUv.Y * Size.Y - piv.Y),
            Size = size,
            PivotOffset = piv,
            FlipH = flipH,
            MouseFilter = MouseFilterEnum.Ignore,
            Modulate = new Color(0.98f, 1.00f, 1.00f, alpha),
        };
        AddChild(rect);
        _entries.Add(new StagePropEntry
        {
            Node = rect,
            Kind = kind,
            BaseUv = baseUv,
            BaseAlpha = alpha,
            Phase = phase,
            Speed = speed,
            Amplitude = amp,
            FlipH = flipH,
        });
    }

    public void SyncState(
        float t,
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
        if (Size != hostSize)
            Size = hostSize;

        for (int i = 0; i < _entries.Count; i++)
        {
            StagePropEntry e = _entries[i];
            if (!GodotObject.IsInstanceValid(e.Node))
                continue;

            // In full-bleed Aero world, hide corridor pillar EcoOrbs and Gothic arch/spandrel AuroraRibbons;
            // keep rising iridescent soap bubbles & serene upper-sky glossy tropical glass fish!
            if (isFullWorld && e.Kind != StagePropKind.SoapBubble && e.Kind != StagePropKind.SkyFish)
            {
                if (e.Node.Visible)
                    e.Node.Visible = false;
                continue;
            }
            if (!isFullWorld && e.Kind == StagePropKind.SkyFish)
            {
                if (e.Node.Visible)
                    e.Node.Visible = false;
                continue;
            }

            float presence = NAeroTheatreStage.EvaluatePropPresence(
                e.BaseUv, waveActive, waveProgress, waveOriginUv, maxFront, prevW, targetW, paintProgress, isFullWorld);
            if (presence <= 0.01f)
            {
                if (e.Node.Visible)
                    e.Node.Visible = false;
                continue;
            }

            if (!e.Node.Visible)
                e.Node.Visible = true;
            float easeScale = Mathf.Lerp(0.74f, 1.0f, Mathf.SmoothStep(0f, 1f, presence));
            Vector2 piv = e.Node.PivotOffset;
            Vector2 basePos = new(e.BaseUv.X * hostSize.X - piv.X, e.BaseUv.Y * hostSize.Y - piv.Y);

            switch (e.Kind)
            {
                case StagePropKind.EcoOrb:
                {
                    float bobY = MathF.Sin(t * e.Speed + e.Phase) * e.Amplitude;
                    float breathe = 0.96f + 0.04f * MathF.Sin(t * 1.75f + e.Phase);
                    e.Node.Position = basePos + new Vector2(0f, bobY);
                    e.Node.Rotation = MathF.Sin(t * 0.62f + e.Phase) * 0.06f;
                    e.Node.Scale = new Vector2(easeScale * breathe, easeScale * breathe);
                    e.Node.Modulate = new Color(0.96f, 1.00f, 1.00f, e.BaseAlpha * presence);
                    break;
                }

                case StagePropKind.AuroraRibbon:
                {
                    float sway = MathF.Sin(t * e.Speed + e.Phase) * e.Amplitude
                               + MathF.Sin(t * e.Speed * 1.75f + e.Phase * 0.6f) * (e.Amplitude * 0.35f);
                    float driftX = MathF.Cos(t * e.Speed * 0.8f + e.Phase) * 8f;
                    float driftY = MathF.Sin(t * e.Speed * 1.1f + e.Phase) * 6f;
                    float pulse = 0.96f + 0.04f * MathF.Sin(t * 1.5f + e.Phase);
                    e.Node.Position = basePos + new Vector2(driftX, driftY);
                    e.Node.Rotation = e.FlipH ? -sway : sway;
                    e.Node.Scale = new Vector2(easeScale * pulse, easeScale * (2.0f - pulse));
                    e.Node.Modulate = new Color(0.96f, 1.00f, 1.00f, e.BaseAlpha * (0.86f + 0.14f * MathF.Sin(t * 1.3f + e.Phase)) * presence);
                    break;
                }

                case StagePropKind.SoapBubble:
                {
                    float ang = t * e.Speed + e.Phase * 1.8f;
                    float wobble = 0.95f + 0.05f * MathF.Sin(t * 2.8f + e.Phase);
                    if (isFullWorld)
                    {
                        // Route full-world rising bubble lanes cleanly around the Boss whale (left towers, waterfall mist, center gap & far-right edge!)
                        float laneU = (i % 6) switch
                        {
                            0 => 0.145f,
                            1 => 0.278f,
                            2 => 0.332f,
                            3 => 0.448f,
                            4 => 0.502f,
                            _ => 0.878f,
                        };
                        float riseSpeed = 0.034f + (i % 3) * 0.008f;
                        float riseCyc = (t * riseSpeed + ((e.Phase * 0.27f) % 1.0f)) % 1.0f;
                        if (riseCyc < 0f)
                            riseCyc += 1.0f;
                        float yFrac = Mathf.Lerp(0.50f, 0.06f, riseCyc);
                        float swayX = MathF.Sin(ang * 0.85f) * e.Amplitude * 1.45f;
                        float riseFade = MathF.Sin(riseCyc * MathF.PI);
                        float sc = easeScale * 0.88f;
                        e.Node.Position = new Vector2(laneU * hostSize.X - piv.X + swayX, yFrac * hostSize.Y - piv.Y);
                        e.Node.Rotation = MathF.Sin(ang * 0.65f) * 0.12f;
                        e.Node.Scale = new Vector2(sc * wobble, sc * (2.0f - wobble));
                        e.Node.Modulate = new Color(0.98f, 1.00f, 1.00f, e.BaseAlpha * 0.84f * riseFade * presence);
                    }
                    else
                    {
                        float dx = MathF.Sin(ang * 0.85f) * e.Amplitude * 1.15f;
                        float dy = MathF.Cos(ang * 0.72f) * e.Amplitude * 0.70f;
                        e.Node.Position = basePos + new Vector2(dx, dy);
                        e.Node.Rotation = MathF.Sin(ang * 0.65f) * 0.12f;
                        e.Node.Scale = new Vector2(easeScale * wobble, easeScale * (2.0f - wobble));
                        e.Node.Modulate = new Color(0.97f, 1.00f, 1.00f, e.BaseAlpha * (0.86f + 0.14f * MathF.Sin(ang)) * presence);
                    }
                    break;
                }

                case StagePropKind.SkyFish:
                {
                    float dirSign = e.FlipH ? -1f : 1f;
                    float span = 1.14f;
                    float ux = (e.BaseUv.X + t * e.Speed * dirSign) % span;
                    if (ux < 0f)
                        ux += span;
                    float xFrac = ux - 0.07f;
                    float yFrac = e.BaseUv.Y + MathF.Sin(t * 1.38f + e.Phase) * e.Amplitude;
                    float edgeFade = Mathf.SmoothStep(-0.04f, 0.09f, xFrac) * (1.0f - Mathf.SmoothStep(0.91f, 1.04f, xFrac));
                    float fishAlpha = e.BaseAlpha * edgeFade * presence;
                    if (fishAlpha <= 0.01f)
                    {
                        if (e.Node.Visible)
                            e.Node.Visible = false;
                        break;
                    }
                    float pitch = MathF.Cos(t * 1.38f + e.Phase) * 0.11f * dirSign;
                    float finPulse = 0.96f + 0.04f * MathF.Sin(t * 4.4f + e.Phase);
                    e.Node.Position = new Vector2(xFrac * hostSize.X - piv.X, yFrac * hostSize.Y - piv.Y);
                    e.Node.Rotation = pitch;
                    e.Node.Scale = new Vector2(easeScale * finPulse, easeScale * (2.0f - finPulse));
                    e.Node.Modulate = new Color(1.00f, 1.00f, 1.00f, fishAlpha);
                    break;
                }
            }
        }
    }
}
