using System;
using System.Collections.Generic;
using Godot;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Living 9 FPS Synthetic Cubism animated gallery-theatre prop layers + radial prismatic shard
/// wave-front cascade mounted inside <see cref="NJourneyCorridorBackground"/> whenever Picasso
/// Form (<see cref="ImaginationCorridorStyleSpec.MotionModePicasso"/>) is active or transitioning.
///
/// Drives animated Synthetic Cubism cutouts quantized at crisp 9 FPS:
///   - Sky Theatre Layer (strictly behind the 4 Gothic windows):
///       * Rotating prismatic Cubist Eye halo behind Arch 3's double-perspective Sun-Moon face
///       * 3 geometric Cubist doves gliding in angular planes across the 4 Gothic arches
///   - Corridor Wall &amp; Arch Layer (upper wall/arch zone, zero clutter on combat floor):
///       * 4 hanging gallery mobiles: alternating Sun-Moon Medallions &amp; Fractured Cubist Guitars
///       * 3 faceted prism clusters crowning the upper pillar capitals
///       * 8 drifting geometric prism shards &amp; doves hovering in upper cathedral air (<c>y &lt;= 0.34</c>)
///   - Live Prismatic Wave-Front Cascade (<c>PicassoWaveFrontProps</c>):
///       * 24 pre-allocated angular shards, crescent prism blades &amp; doves riding right along the
///         expanding 11-sided geometric fracture rim during Picasso style transitions!
/// </summary>
public sealed class NPicassoTheatreStage
{
    public const string SkyHostName = "PicassoSkyTheatreProps";
    public const string WallHostName = "PicassoWallTheatreProps";
    public const string WaveFrontHostName = "PicassoWaveFrontProps";

    public const string SunMoonMedallionTexPath = "res://images/vfx/imagination_beast/picasso/picasso_sun_moon_medallion.png";
    public const string GuitarCutoutTexPath = "res://images/vfx/imagination_beast/picasso/picasso_guitar_cutout.png";
    public const string HaloRingTexPath = "res://images/vfx/imagination_beast/picasso/picasso_halo_ring.png";
    public const string PrismShardTexPath = "res://images/vfx/imagination_beast/picasso/picasso_prism_shard.png";
    public const string DoveWingTexPath = "res://images/vfx/imagination_beast/picasso/picasso_dove_wing.png";
    public const string CleaveBladeTexPath = "res://images/vfx/imagination_beast/picasso/picasso_cleave_blade.png";

    public static readonly string[] AllTheatreAssetPaths =
    [
        SunMoonMedallionTexPath,
        GuitarCutoutTexPath,
        HaloRingTexPath,
        PrismShardTexPath,
        DoveWingTexPath,
        CleaveBladeTexPath,
    ];

    private const float CubismFps = 9.0f;
    private const float WaveCascadeFps = 11.0f;

    private enum PropKind
    {
        SkyHalo,
        SkyDove,
        FullWorldDove,
        PillarPrism,
        ArchMobile,
        FloatFacet,
    }

    private sealed class AnimatedProp
    {
        public required Control Node { get; init; }
        public required PropKind Kind { get; init; }
        public required int KindIndex { get; init; }
        public required Vector2 BaseUv { get; init; }
        public required Vector2 BaseSize { get; init; }
        public required float BaseAlpha { get; init; }
        public required float Phase { get; init; }
        public required float Speed { get; init; }
        public required float Amplitude { get; init; }
    }

    private sealed class WaveRiderProp
    {
        public required Control Node { get; init; }
        public required float AngleRad { get; init; }
        public required float RadialBias { get; init; }
        public required float BaseSpin { get; init; }
        public required bool IsBlade { get; init; }
        public required float Phase { get; init; }
        public required float ScaleMul { get; init; }
    }

    private Control? _skyHost;
    private Control? _wallHost;
    private Control? _waveFrontHost;
    private NPicassoCubistLightLayer? _lightLayer;
    private Control? _boundSegment;
    private TextureRect? _boundInterior;
    private readonly List<AnimatedProp> _props = new();
    private readonly List<AnimatedProp> _fullWorldDoves = new();
    private readonly List<WaveRiderProp> _waveRiders = new();
    private bool _built;

    private bool _hasPropSyncCache;
    private float _lastPropQt = float.NaN;
    private Vector2 _lastPropHostSize;
    private bool _lastPropIsFullWorld;
    private bool _lastPropTargetIsPicasso;
    private bool _lastPropPrevIsPicasso;
    private bool _lastPropWaveActive;
    private float _lastPropPaintProgress = float.NaN;
    private float _lastPropWaveProgress = float.NaN;
    private Vector2 _lastPropWaveOriginUv;
    private bool _lastPropLowPerf;

    private bool _hasDoveSyncCache;
    private float _lastDoveTime = float.NaN;

    private bool _hasWaveSyncCache;
    private float _lastWaveQwt = float.NaN;
    private float _lastWaveProgress = float.NaN;
    private Vector2 _lastWaveOriginUv;
    private Vector2 _lastWaveHostSize;
    private bool _lastWaveTargetIsPicasso;

    public bool IsMounted =>
        _built &&
        _wallHost != null &&
        GodotObject.IsInstanceValid(_wallHost);

    public int ActivePropCount => _props.Count;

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
        _lightLayer = null;
        _boundSegment = null;
        _boundInterior = null;
        _props.Clear();
        _fullWorldDoves.Clear();
        _waveRiders.Clear();
        _built = false;
        _hasPropSyncCache = false;
        _lastPropQt = float.NaN;
        _lastPropPaintProgress = float.NaN;
        _lastPropWaveProgress = float.NaN;
        _hasDoveSyncCache = false;
        _lastDoveTime = float.NaN;
        _hasWaveSyncCache = false;
        _lastWaveQwt = float.NaN;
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

        // 1. Sky Theatre Host: strictly BEHIND CorridorInterior so cutouts show cleanly through the 4 Gothic windows!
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

        // 3. Wave-Front Prismatic Cascade Host: rides atop the expanding geometric fracture frontier (behind actors!)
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

        // 4. Atmospheric Cubist Light-Shaft, Sconce Halo, Suspension-Wire & Drafting-Geometry Layer
        //    mounted inside _wallHost at index 0 (strictly behind hanging mobiles & combat actors!)
        _lightLayer = new NPicassoCubistLightLayer
        {
            Name = "PicassoCubistLightLayer",
            Position = Vector2.Zero,
            Size = segSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _wallHost.AddChild(_lightLayer);

        BuildSkyProps();
        BuildWallProps();
        BuildWaveFrontCascade();
        _built = true;
    }

    private void BuildSkyProps()
    {
        if (_skyHost == null)
            return;

        // Rotating Cubist Eye prismatic ring framing behind Arch 3's Sun-Moon dual face
        AddProp(
            _skyHost,
            HaloRingTexPath,
            PropKind.SkyHalo,
            baseUv: new Vector2(0.626f, 0.210f),
            size: new Vector2(400f, 400f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.78f,
            phase: 0.0f,
            speed: 0.28f,
            amp: 1.0f);

        // 3 geometric Picasso doves soaring smoothly across the 4 Gothic lancet arches
        AddProp(
            _skyHost,
            DoveWingTexPath,
            PropKind.SkyDove,
            baseUv: new Vector2(0.14f, 0.240f),
            size: new Vector2(158f, 134f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.90f,
            phase: 0.12f,
            speed: 0.036f,
            amp: 1.0f);
        AddProp(
            _skyHost,
            DoveWingTexPath,
            PropKind.SkyDove,
            baseUv: new Vector2(0.49f, 0.168f),
            size: new Vector2(132f, 112f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.82f,
            phase: 0.54f,
            speed: 0.028f,
            amp: 1.0f);
        AddProp(
            _skyHost,
            DoveWingTexPath,
            PropKind.SkyDove,
            baseUv: new Vector2(0.84f, 0.265f),
            size: new Vector2(166f, 140f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.88f,
            phase: 0.86f,
            speed: 0.042f,
            amp: 1.0f);
    }

    private void BuildWallProps()
    {
        if (_wallHost == null)
            return;

        // 1. Three crystalline Cubist prism clusters crowning the upper pillar capitals (never obscuring niches!)
        float[] pillarXs = [0.248f, 0.500f, 0.752f];
        for (int i = 0; i < pillarXs.Length; i++)
        {
            float px = pillarXs[i];
            AddProp(
                _wallHost,
                PrismShardTexPath,
                PropKind.PillarPrism,
                baseUv: new Vector2(px, 0.146f),
                size: new Vector2(118f, 128f),
                pivotFrac: new Vector2(0.5f, 0.5f),
                alpha: 0.92f,
                phase: i * 1.25f,
                speed: 0.95f,
                amp: 0.14f);
        }

        // 2. Four hanging Synthetic Cubism gallery mobiles under the 4 Gothic arch crowns:
        //    alternating Double-Perspective Sun-Moon Medallions (Arches 1 & 3) and Fractured Guitars (Arches 2 & 4)!
        float[] archXs = [0.118f, 0.376f, 0.624f, 0.882f];
        for (int i = 0; i < archXs.Length; i++)
        {
            bool isGuitar = (i % 2) == 1;
            AddProp(
                _wallHost,
                isGuitar ? GuitarCutoutTexPath : SunMoonMedallionTexPath,
                PropKind.ArchMobile,
                baseUv: new Vector2(archXs[i], 0.032f),
                size: isGuitar ? new Vector2(138f, 152f) : new Vector2(134f, 146f),
                pivotFrac: new Vector2(0.5f, 0.06f),
                alpha: 0.94f,
                phase: i * 1.42f,
                speed: 1.55f + (i % 2) * 0.25f,
                amp: 0.17f);
        }

        // 2b. Three full-world soaring Cubist doves mounted inside _wallHost (in front of opaque CorridorInterior,
        //     above _lightLayer, strictly behind combat actors; hidden when !isFullWorld!)
        AddProp(
            _wallHost,
            DoveWingTexPath,
            PropKind.FullWorldDove,
            kindIndex: 0,
            baseUv: new Vector2(0.42f, 0.082f),
            size: new Vector2(96f, 82f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.84f,
            phase: 0.15f,
            speed: 0.032f,
            amp: 7.5f,
            initiallyVisible: false);
        AddProp(
            _wallHost,
            DoveWingTexPath,
            PropKind.FullWorldDove,
            kindIndex: 1,
            baseUv: new Vector2(0.64f, 0.156f),
            size: new Vector2(110f, 94f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.86f,
            phase: 1.85f,
            speed: 0.038f,
            amp: 8.0f,
            initiallyVisible: false);
        AddProp(
            _wallHost,
            DoveWingTexPath,
            PropKind.FullWorldDove,
            kindIndex: 2,
            baseUv: new Vector2(0.83f, 0.118f),
            size: new Vector2(86f, 74f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.76f,
            phase: 3.55f,
            speed: 0.025f,
            amp: 6.5f,
            initiallyVisible: false);

        // 3. Eight angular geometric facets & doves hovering in upper cathedral air (strictly y <= 0.34!)
        (string Tex, Vector2 Uv, Vector2 Size)[] facets =
        [
            (PrismShardTexPath,  new(0.064f, 0.185f), new(74f, 82f)),
            (CleaveBladeTexPath, new(0.194f, 0.102f), new(72f, 82f)),
            (DoveWingTexPath,    new(0.322f, 0.292f), new(88f, 76f)),
            (PrismShardTexPath,  new(0.442f, 0.100f), new(70f, 78f)),
            (CleaveBladeTexPath, new(0.564f, 0.280f), new(74f, 84f)),
            (DoveWingTexPath,    new(0.690f, 0.104f), new(86f, 74f)),
            (PrismShardTexPath,  new(0.822f, 0.296f), new(72f, 80f)),
            (CleaveBladeTexPath, new(0.934f, 0.182f), new(72f, 82f)),
        ];
        for (int i = 0; i < facets.Length; i++)
        {
            var (tex, uv, sz) = facets[i];
            AddProp(
                _wallHost,
                tex,
                PropKind.FloatFacet,
                kindIndex: i,
                baseUv: uv,
                size: sz,
                pivotFrac: new Vector2(0.5f, 0.5f),
                alpha: 0.88f,
                phase: i * 0.95f,
                speed: 1.05f + (i % 3) * 0.24f,
                amp: 18f + (i % 2) * 8f);
        }
    }

    private void BuildWaveFrontCascade()
    {
        if (_waveFrontHost == null)
            return;

        // 24 staggered Cubist geometric prisms, crescent cleave blades, doves & sun-moon shards riding the fracture rim!
        string[] riderPaths =
        [
            PrismShardTexPath,
            CleaveBladeTexPath,
            DoveWingTexPath,
            PrismShardTexPath,
            GuitarCutoutTexPath,
            SunMoonMedallionTexPath,
            CleaveBladeTexPath,
            PrismShardTexPath,
        ];
        const int count = 24;
        for (int i = 0; i < count; i++)
        {
            string path = riderPaths[i % riderPaths.Length];
            Texture2D? tex = LoadTex(path);
            if (tex == null)
                continue;

            bool isBlade = path == CleaveBladeTexPath;
            Vector2 sz = isBlade
                ? new Vector2(106f, 118f)
                : (path == DoveWingTexPath
                    ? new Vector2(114f, 96f)
                    : (path == GuitarCutoutTexPath ? new Vector2(102f, 114f) : new Vector2(96f, 104f)));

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

            float ang = -MathF.PI + (i + 0.30f * ((i * 5) % 3 - 1)) * (MathF.Tau / count);
            float radialBias = ((i * 7) % 7 - 3) * 0.014f;
            _waveRiders.Add(new WaveRiderProp
            {
                Node = rect,
                AngleRad = ang,
                RadialBias = radialBias,
                BaseSpin = ((i % 2) == 0 ? 1f : -1f) * (0.55f + (i % 4) * 0.24f),
                IsBlade = isBlade,
                Phase = i * 0.88f,
                ScaleMul = 0.82f + (i % 3) * 0.14f,
            });
        }
    }

    private void AddProp(
        Control host,
        string texPath,
        PropKind kind,
        Vector2 baseUv,
        Vector2 size,
        Vector2 pivotFrac,
        float alpha,
        float phase,
        float speed,
        float amp,
        int kindIndex = 0,
        bool initiallyVisible = true)
    {
        Texture2D? tex = LoadTex(texPath);
        if (tex == null)
            return;

        Vector2 hostSize = host.Size;
        Vector2 pivotPx = size * pivotFrac;
        Vector2 basePos = new(baseUv.X * hostSize.X - pivotPx.X, baseUv.Y * hostSize.Y - pivotPx.Y);

        var rect = new TextureRect
        {
            Texture = tex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = basePos,
            Size = size,
            PivotOffset = pivotPx,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = new Color(1f, 1f, 1f, alpha),
            Visible = initiallyVisible,
        };
        host.AddChild(rect);

        var prop = new AnimatedProp
        {
            Node = rect,
            Kind = kind,
            KindIndex = kindIndex,
            BaseUv = baseUv,
            BaseSize = size,
            BaseAlpha = alpha,
            Phase = phase,
            Speed = speed,
            Amplitude = amp,
        };
        _props.Add(prop);
        if (kind == PropKind.FullWorldDove)
            _fullWorldDoves.Add(prop);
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

        bool targetIsPicasso = ImaginationCorridorStyleSpec.IsPicassoMotionMode(targetMotionMode);
        bool prevIsPicasso = ImaginationCorridorStyleSpec.IsPicassoMotionMode(prevMotionMode);
        bool anyPicassoVisible = paintProgress > 0.05f && (targetIsPicasso || (waveActive && prevIsPicasso));
        bool skyVisible = anyPicassoVisible && !isFullWorld;
        bool wallVisible = anyPicassoVisible && (!isFullWorld || waveActive || paintProgress > 0.25f);
        if (_skyHost != null && GodotObject.IsInstanceValid(_skyHost) && _skyHost.Visible != skyVisible)
            _skyHost.Visible = skyVisible;
        if (_wallHost != null && GodotObject.IsInstanceValid(_wallHost) && _wallHost.Visible != wallVisible)
            _wallHost.Visible = wallVisible;

        // Run prismatic wave-front shard riders whenever Picasso owns the wave frontier!
        bool picassoWaveRunning = waveActive && (waveSdfMode switch
        {
            1 => prevIsPicasso,
            >= 2 => false,
            _ => targetIsPicasso || (targetMotionMode < 0.5f && prevIsPicasso),
        });
        if (_waveFrontHost != null && GodotObject.IsInstanceValid(_waveFrontHost) && _waveFrontHost.Visible != picassoWaveRunning)
            _waveFrontHost.Visible = picassoWaveRunning;

        if (!skyVisible && !wallVisible && !picassoWaveRunning)
            return;

        float qt = MathF.Floor(timeSeconds * CubismFps) / CubismFps;
        Vector2 hostSize = _wallHost!.Size;

        float maxDx = MathF.Max(waveOriginUv.X, 1.0f - waveOriginUv.X) * 2.133333f;
        float maxDy = MathF.Max(waveOriginUv.Y, 1.0f - waveOriginUv.Y);
        float maxFront = MathF.Sqrt(maxDx * maxDx + maxDy * maxDy) + 0.24f;

        float targetW = targetIsPicasso ? 1.0f : 0.0f;
        float prevW = prevIsPicasso ? 1.0f : 0.0f;

        if (skyVisible || wallVisible)
        {
            bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
            bool stopMotionDirty = !_hasPropSyncCache ||
                qt != _lastPropQt ||
                hostSize != _lastPropHostSize ||
                isFullWorld != _lastPropIsFullWorld ||
                targetIsPicasso != _lastPropTargetIsPicasso ||
                prevIsPicasso != _lastPropPrevIsPicasso ||
                waveActive != _lastPropWaveActive ||
                lowPerf != _lastPropLowPerf ||
                (waveActive
                    ? (MathF.Abs(waveProgress - _lastPropWaveProgress) > 0.0005f || waveOriginUv != _lastPropWaveOriginUv)
                    : MathF.Abs(paintProgress - _lastPropPaintProgress) > 0.0005f);

            if (stopMotionDirty)
            {
                _hasPropSyncCache = true;
                _lastPropQt = qt;
                _lastPropHostSize = hostSize;
                _lastPropIsFullWorld = isFullWorld;
                _lastPropTargetIsPicasso = targetIsPicasso;
                _lastPropPrevIsPicasso = prevIsPicasso;
                _lastPropWaveActive = waveActive;
                _lastPropPaintProgress = paintProgress;
                _lastPropWaveProgress = waveProgress;
                _lastPropWaveOriginUv = waveOriginUv;
                _lastPropLowPerf = lowPerf;

                if (_lightLayer != null && GodotObject.IsInstanceValid(_lightLayer))
                {
                    float layerPresence = waveActive
                        ? Mathf.Lerp(prevW, targetW, Mathf.SmoothStep(0.10f, 0.85f, waveProgress))
                        : targetW * (isFullWorld
                            ? Mathf.SmoothStep(0.25f, 0.90f, paintProgress)
                            : Mathf.Clamp((paintProgress - 0.08f) / 0.28f, 0f, 1f));
                    _lightLayer.SyncState(qt, layerPresence, hostSize, isFullWorld);
                }

                for (int i = 0; i < _props.Count; i++)
                {
                    AnimatedProp p = _props[i];
                    if (p.Kind == PropKind.FullWorldDove)
                    {
                        if (!isFullWorld && GodotObject.IsInstanceValid(p.Node) && p.Node.Visible)
                            p.Node.Visible = false;
                        continue;
                    }

                    if (!GodotObject.IsInstanceValid(p.Node))
                        continue;

                    // In full-bleed Cubist world, hide behind-window Arch #3 halo/doves and legacy pillar/arch fixtures;
                    // drive wall-mounted soaring cross-sky doves & relocated floating geometric facets!
                    if (isFullWorld && p.Kind != PropKind.FloatFacet)
                    {
                        if (p.Node.Visible)
                            p.Node.Visible = false;
                        continue;
                    }

                    Vector2 effectiveUv = p.BaseUv;
                    if (isFullWorld && p.Kind == PropKind.FloatFacet)
                    {
                        effectiveUv = p.KindIndex switch
                        {
                            0 => new Vector2(0.112f, 0.168f), // pulled inward into centered 16:9 window
                            4 => new Vector2(0.510f, 0.115f), // relocated off Boss silhouette zone
                            6 => new Vector2(0.805f, 0.108f), // relocated off Boss silhouette zone
                            7 => new Vector2(0.888f, 0.155f), // pulled inward into 16:9 & clear of Boss
                            _ => p.BaseUv,
                        };
                    }

                    float presence;
                    if (waveActive)
                    {
                        Vector2 rel = new((effectiveUv.X - waveOriginUv.X) * 2.133333f, effectiveUv.Y - waveOriginUv.Y);
                        float dist = rel.Length();
                        float wpLive = Mathf.Lerp(waveProgress, MathF.Floor(waveProgress * 11.0f) / 11.0f, 0.36f);
                        float front = wpLive * maxFront;
                        float crossed = Mathf.Clamp((front - dist + 0.05f) / 0.10f, 0f, 1f);
                        presence = Mathf.Lerp(prevW, targetW, crossed);
                    }
                    else
                    {
                        presence = targetW * (isFullWorld
                            ? Mathf.SmoothStep(0.25f, 0.90f, paintProgress)
                            : Mathf.Clamp((paintProgress - 0.10f) / 0.30f, 0f, 1f));
                    }

                    if (presence <= 0.01f)
                    {
                        if (p.Node.Visible)
                            p.Node.Visible = false;
                        continue;
                    }

                    if (!p.Node.Visible)
                        p.Node.Visible = true;
                    float popScale = presence < 0.82f
                        ? Mathf.Lerp(0.18f, 1.14f, presence / 0.82f)
                        : Mathf.Lerp(1.14f, 1.0f, (presence - 0.82f) / 0.18f);

                    Vector2 pivot = p.Node.PivotOffset;
                    Vector2 basePos = new(effectiveUv.X * hostSize.X - pivot.X, effectiveUv.Y * hostSize.Y - pivot.Y);

                    switch (p.Kind)
                    {
                        case PropKind.SkyHalo:
                        {
                            float stepRot = MathF.Floor((qt * p.Speed + p.Phase) * 16.0f) / 16.0f;
                            p.Node.Position = basePos;
                            p.Node.Rotation = stepRot * MathF.Tau;
                            float breathe = 1.0f + 0.03f * MathF.Sin(qt * 2.1f);
                            p.Node.Scale = new Vector2(popScale * breathe, popScale * breathe);
                            p.Node.Modulate = new Color(1f, 0.99f, 0.96f, p.BaseAlpha * presence);
                            break;
                        }

                        case PropKind.SkyDove:
                        {
                            float ux = (p.BaseUv.X + qt * p.Speed) % 1.20f;
                            if (ux < 0f) ux += 1.20f;
                            float worldX = (ux - 0.10f) * hostSize.X - pivot.X;
                            float bobY = MathF.Sin(qt * 2.8f + p.Phase * 6.0f) * 11.0f;
                            float wingFlap = 0.86f + 0.14f * MathF.Sin(qt * 6.4f + p.Phase * 5.0f);
                            p.Node.Position = new Vector2(worldX, basePos.Y + bobY);
                            p.Node.Rotation = MathF.Sin(qt * 2.0f + p.Phase * 4.0f) * 0.08f;
                            p.Node.Scale = new Vector2(popScale, popScale * wingFlap);
                            p.Node.Modulate = new Color(1f, 0.99f, 0.96f, p.BaseAlpha * presence);
                            break;
                        }

                        case PropKind.PillarPrism:
                        {
                            float pulse = 0.94f + 0.08f * MathF.Sin(qt * 2.4f + p.Phase);
                            p.Node.Position = basePos + new Vector2(0f, MathF.Sin(qt * 1.8f + p.Phase) * 4f);
                            p.Node.Rotation = MathF.Sin(qt * p.Speed + p.Phase) * p.Amplitude;
                            p.Node.Scale = new Vector2(popScale * pulse, popScale * pulse);
                            p.Node.Modulate = new Color(1f, 0.99f, 0.96f, p.BaseAlpha * presence);
                            break;
                        }

                        case PropKind.ArchMobile:
                        {
                            p.Node.Position = basePos;
                            p.Node.Rotation = MathF.Sin(qt * p.Speed + p.Phase) * p.Amplitude;
                            p.Node.Scale = new Vector2(popScale, popScale);
                            p.Node.Modulate = new Color(1f, 0.99f, 0.96f, p.BaseAlpha * presence);
                            break;
                        }

                        case PropKind.FloatFacet:
                        {
                            float ang = qt * p.Speed + p.Phase * 2.7f;
                            float dx = MathF.Sin(ang * 1.1f) * p.Amplitude * 1.2f;
                            float dy = MathF.Cos(ang * 0.9f) * p.Amplitude * 0.78f;
                            float planeTilt = 0.80f + 0.20f * MathF.Abs(MathF.Cos(ang * 1.4f));
                            float baseSc = isFullWorld
                                ? (waveActive ? popScale : Mathf.Lerp(0.84f, 1.0f, presence)) * 0.86f
                                : popScale;
                            float alphaMul = isFullWorld ? 0.78f : 1.0f;
                            p.Node.Position = basePos + new Vector2(dx, dy);
                            p.Node.Rotation = MathF.Sin(ang * 1.15f) * 0.44f;
                            p.Node.Scale = new Vector2(baseSc, baseSc * planeTilt);
                            p.Node.Modulate = new Color(1f, 0.99f, 0.96f, p.BaseAlpha * alphaMul * presence);
                            break;
                        }
                    }
                }
            }

            // Keep the 3 FullWorldDove cutouts gliding smoothly (native framerate in Normal, 30 FPS in LowPerf)!
            if (isFullWorld)
            {
                float doveTime = lowPerf ? MathF.Floor(timeSeconds * 30.0f) / 30.0f : timeSeconds;
                if (stopMotionDirty || !_hasDoveSyncCache || doveTime != _lastDoveTime)
                {
                    _hasDoveSyncCache = true;
                    _lastDoveTime = doveTime;

                    const float skyMinX = 0.34f;
                    const float skySpan = 0.60f; // wraps cleanly across open slate-cobalt sky [0.34..0.94]
                    float steadyPresence = targetW * Mathf.SmoothStep(0.25f, 0.90f, paintProgress);
                    float wpLive = waveActive
                        ? Mathf.Lerp(waveProgress, MathF.Floor(waveProgress * 11.0f) / 11.0f, 0.36f)
                        : 0f;
                    float front = wpLive * maxFront;

                    for (int i = 0; i < _fullWorldDoves.Count; i++)
                    {
                        AnimatedProp p = _fullWorldDoves[i];
                        if (!GodotObject.IsInstanceValid(p.Node))
                            continue;

                        float relU = (p.BaseUv.X - skyMinX + doveTime * p.Speed) % skySpan;
                        if (relU < 0f)
                            relU += skySpan;
                        Vector2 effectiveUv = new(skyMinX + relU, p.BaseUv.Y);

                        float presence;
                        if (waveActive)
                        {
                            Vector2 rel = new((effectiveUv.X - waveOriginUv.X) * 2.133333f, effectiveUv.Y - waveOriginUv.Y);
                            float dist = rel.Length();
                            float crossed = Mathf.Clamp((front - dist + 0.05f) / 0.10f, 0f, 1f);
                            presence = Mathf.Lerp(prevW, targetW, crossed);
                        }
                        else
                        {
                            presence = steadyPresence;
                        }

                        if (presence <= 0.01f)
                        {
                            if (p.Node.Visible)
                                p.Node.Visible = false;
                            continue;
                        }

                        if (!p.Node.Visible)
                            p.Node.Visible = true;

                        float popScale = presence < 0.82f
                            ? Mathf.Lerp(0.18f, 1.14f, presence / 0.82f)
                            : Mathf.Lerp(1.14f, 1.0f, (presence - 0.82f) / 0.18f);

                        Vector2 pivot = p.Node.PivotOffset;
                        Vector2 basePos = new(effectiveUv.X * hostSize.X - pivot.X, effectiveUv.Y * hostSize.Y - pivot.Y);
                        float edgeFade = Mathf.SmoothStep(0.34f, 0.40f, effectiveUv.X)
                                       * (1.0f - Mathf.SmoothStep(0.88f, 0.94f, effectiveUv.X));
                        float bobY = MathF.Sin(doveTime * 2.1f + p.Phase) * p.Amplitude;
                        float clampedY = Mathf.Clamp(basePos.Y + bobY, 0.068f * hostSize.Y - pivot.Y, 0.185f * hostSize.Y - pivot.Y);
                        p.Node.Position = new Vector2(basePos.X, clampedY);
                        p.Node.Modulate = new Color(1f, 0.98f, 0.94f, p.BaseAlpha * edgeFade * presence);
                        if (stopMotionDirty || waveActive)
                        {
                            float wingFlap = 0.78f + 0.22f * MathF.Sin(qt * 7.2f + p.Phase * 4.0f);
                            float baseSc = waveActive ? popScale : Mathf.Lerp(0.86f, 1.0f, presence);
                            p.Node.Rotation = MathF.Sin(qt * 2.4f + p.Phase * 3.0f) * 0.09f;
                            p.Node.Scale = new Vector2(baseSc, baseSc * wingFlap);
                        }
                    }
                }
            }
            else
            {
                _hasDoveSyncCache = false;
            }
        }

        if (picassoWaveRunning)
        {
            float wp = Mathf.Clamp(waveProgress, 0f, 1f);
            float wpLive = Mathf.Lerp(wp, MathF.Floor(wp * 11.0f) / 11.0f, 0.36f);
            float qwt = MathF.Floor(timeSeconds * WaveCascadeFps) / WaveCascadeFps;
            bool waveDirty = !_hasWaveSyncCache ||
                qwt != _lastWaveQwt ||
                MathF.Abs(wp - _lastWaveProgress) > 0.0005f ||
                waveOriginUv != _lastWaveOriginUv ||
                hostSize != _lastWaveHostSize ||
                targetIsPicasso != _lastWaveTargetIsPicasso;

            if (waveDirty)
            {
                _hasWaveSyncCache = true;
                _lastWaveQwt = qwt;
                _lastWaveProgress = wp;
                _lastWaveOriginUv = waveOriginUv;
                _lastWaveHostSize = hostSize;
                _lastWaveTargetIsPicasso = targetIsPicasso;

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

                    // Match the exact 11-sided polygonal peak radius of eval_picasso_prism_sd() in GLSL!
                    float secF = (r.AngleRad + MathF.PI) * (11.0f / MathF.Tau);
                    float secI = MathF.Floor(secF);
                    float h0 = FracHash(secI, 12.7f);
                    float h1 = FracHash((secI + 1f) % 11f, 12.7f);
                    float polyRidge = (Mathf.Lerp(h0, h1, secF - secI) - 0.5f) * 0.145f;

                    float radius = wpLive * maxFront + polyRidge + r.RadialBias + (targetIsPicasso ? -0.018f : 0.020f);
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
                    float sway = MathF.Sin(qwt * 8.0f + r.Phase) * 8f;
                    r.Node.Position = new Vector2(uvX * hostSize.X - piv.X + sway, uvY * hostSize.Y - piv.Y);

                    if (r.IsBlade)
                    {
                        r.Node.Rotation = r.AngleRad + MathF.PI * 0.5f;
                        float sc = r.ScaleMul * (0.90f + 0.18f * MathF.Sin(wpLive * MathF.PI));
                        r.Node.Scale = new Vector2(sc, sc);
                        r.Node.Modulate = new Color(1f, 0.99f, 0.95f, 0.92f * env);
                    }
                    else
                    {
                        r.Node.Rotation = r.AngleRad * 0.35f + qwt * r.BaseSpin * 2.6f + r.Phase;
                        float planeScale = 0.74f + 0.26f * MathF.Abs(MathF.Cos(qwt * 5.6f + r.Phase));
                        float sc = r.ScaleMul * (targetIsPicasso ? (1.14f - 0.18f * wpLive) : (0.94f + 0.18f * wpLive));
                        r.Node.Scale = new Vector2(sc, sc * planeScale);
                        r.Node.Modulate = new Color(1f, 0.99f, 0.96f, 0.94f * env);
                    }
                }
            }
        }
    }

    private static float FracHash(float x, float y)
    {
        float p = MathF.Sin(x * 123.34f + y * 456.21f) * 43758.5453f;
        return p - MathF.Floor(p);
    }

    private static Texture2D? LoadTex(string path) =>
        ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
}

/// <summary>
/// Atmospheric Synthetic Cubism gallery lighting, diagonal stained-glass sunbeams, flickering octagonal
/// sconce halos, museum mobile wire cords, geometric floor light pools, and animated charcoal perspective
/// drafting lines drawn cleanly behind combat actors at crisp 9–10 FPS.
/// </summary>
public partial class NPicassoCubistLightLayer : Control
{
    private static readonly float[] ArchXs = [0.118f, 0.376f, 0.624f, 0.882f];
    private static readonly float[] SconceXs = [0.204f, 0.288f, 0.464f, 0.537f, 0.714f, 0.797f];

    private static readonly Color BeamGold = new(0.99f, 0.84f, 0.34f, 1.0f);
    private static readonly Color BeamTerracotta = new(0.92f, 0.40f, 0.20f, 1.0f);
    private static readonly Color BeamCobalt = new(0.28f, 0.60f, 0.96f, 1.0f);
    private static readonly Color BeamIvory = new(1.00f, 0.96f, 0.84f, 1.0f);
    private static readonly Color DraftInk = new(0.08f, 0.09f, 0.12f, 1.0f);
    private static readonly Color MoonPaleGold = new(0.98f, 0.90f, 0.60f, 1.0f);
    private static readonly Color MoonSlateCyan = new(0.52f, 0.72f, 0.78f, 1.0f);

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(2048, 8192);
    private readonly Vector2[] _facetBuf = new Vector2[4];
    private readonly Vector2[] _poly5Buf = new Vector2[5];
    private readonly Vector2[] _octFillBuf = new Vector2[8];
    private readonly Vector2[] _octLineBuf = new Vector2[9];
    private float _qt;
    private float _presence;
    private bool _isFullWorld;
    private float _lastDrawQt = float.NaN;
    private float _lastDrawPresence = -1f;
    private bool _lastDrawFullWorld;
    private bool _lastDrawLowPerf;

    public void SyncState(float quantizedTime, float presence, Vector2 size, bool isFullWorld = false)
    {
        _qt = quantizedTime;
        _presence = Mathf.Clamp(presence, 0f, 1f);
        _isFullWorld = isFullWorld;
        bool sizeChanged = Size != size;
        if (sizeChanged)
            Size = size;
        bool wantVisible = _presence > 0.01f;
        if (Visible != wantVisible)
            Visible = wantVisible;
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        if (wantVisible &&
            (sizeChanged || _qt != _lastDrawQt || _isFullWorld != _lastDrawFullWorld || lowPerf != _lastDrawLowPerf || MathF.Abs(_presence - _lastDrawPresence) > 0.005f))
        {
            _lastDrawQt = _qt;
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

        float w = Size.X;
        float h = Size.Y;
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();

        if (_isFullWorld)
        {
            DrawFullWorldMoonlightPrisms(canvasRid, w, h, a);
            DrawFullWorldCubistDustMotes(canvasRid, w, h, a);
            _triBatch.Flush(canvasRid);
            return;
        }

        // 1. Diagonal stained-glass prismatic sunbeams slanting from the 4 Gothic lancet arches across the floor
        for (int i = 0; i < ArchXs.Length; i++)
        {
            float ax = ArchXs[i] * w;
            float shift = MathF.Sin(_qt * 1.45f + i * 1.55f) * 14f;
            float shimmer = 0.72f + 0.28f * MathF.Sin(_qt * 2.9f + i * 1.9f);
            float topHalfW = w * 0.036f;
            float botHalfW = w * 0.074f;
            float slantDx = -w * 0.082f + shift;

            Vector2 tl = new(ax - topHalfW, h * 0.14f);
            Vector2 tr = new(ax + topHalfW, h * 0.14f);
            Vector2 br = new(ax + slantDx + botHalfW, h * 0.84f);
            Vector2 bl = new(ax + slantDx - botHalfW, h * 0.84f);

            Color beamCol = (i % 3) switch
            {
                0 => BeamGold,
                1 => BeamCobalt,
                _ => BeamTerracotta,
            };

            // Outer translucent stained-glass light wedge + crisp inner warm facet + thin Cubist drafting edge
            _triBatch.AddQuad(canvasRid, tl, tr, br, bl, new Color(beamCol.R, beamCol.G, beamCol.B, 0.095f * shimmer * a));

            _triBatch.AddQuad(
                canvasRid,
                tl.Lerp(tr, 0.26f),
                tl.Lerp(tr, 0.72f),
                bl.Lerp(br, 0.68f),
                bl.Lerp(br, 0.30f),
                new Color(BeamIvory.R, BeamIvory.G, BeamIvory.B, 0.068f * shimmer * a));
            _triBatch.AddFeatheredSegment(canvasRid, tl, bl, 1.6f, new Color(BeamGold.R, BeamGold.G, BeamGold.B, 0.16f * shimmer * a));
            _triBatch.AddFeatheredSegment(canvasRid, tr, br, 1.4f, new Color(DraftInk.R, DraftInk.G, DraftInk.B, 0.18f * a));

            // Geometric stained-glass reflection diamond resting cleanly on the faceted gallery floor
            Vector2 poolCenter = new(ax + slantDx * 0.78f, h * 0.69f);
            float pw = w * 0.056f;
            float ph = h * 0.044f;
            Vector2[] floorDiamond = _facetBuf;
            floorDiamond[0] = poolCenter + new Vector2(-pw * 0.65f, -ph);
            floorDiamond[1] = poolCenter + new Vector2(pw * 0.85f, -ph * 0.45f);
            floorDiamond[2] = poolCenter + new Vector2(pw * 0.55f, ph);
            floorDiamond[3] = poolCenter + new Vector2(-pw * 0.90f, ph * 0.40f);
            _triBatch.AddQuad(canvasRid, floorDiamond[0], floorDiamond[1], floorDiamond[2], floorDiamond[3], new Color(beamCol.R, beamCol.G, beamCol.B, 0.11f * shimmer * a));
            _poly5Buf[0] = floorDiamond[0]; _poly5Buf[1] = floorDiamond[1]; _poly5Buf[2] = floorDiamond[2]; _poly5Buf[3] = floorDiamond[3]; _poly5Buf[4] = floorDiamond[0];
            _triBatch.AddFeatheredPolyline(
                canvasRid,
                _poly5Buf,
                5,
                1.5f,
                new Color(BeamIvory.R, BeamIvory.G, BeamIvory.B, 0.16f * shimmer * a),
                closed: true);

            // Museum wire cord suspending the hanging Sun-Moon / Guitar mobile from the Gothic arch apex
            float swing = MathF.Sin(_qt * (1.55f + (i % 2) * 0.25f) + i * 1.42f) * 10f;
            Vector2 anchor = new(ax, h * 0.004f);
            Vector2 hanger = new(ax + swing * 0.35f, h * 0.052f);
            _triBatch.AddFeatheredSegment(canvasRid, anchor, hanger, 2.4f, new Color(DraftInk.R, DraftInk.G, DraftInk.B, 0.78f * a));
            _triBatch.AddDisc(canvasRid, anchor, 4.0f, new Color(BeamGold.R, BeamGold.G, BeamGold.B, 0.80f * a), 12);
        }

        // 2. Six flickering angular octagonal Cubist halos locked dead-center onto all 6 corridor sconces!
        for (int i = 0; i < SconceXs.Length; i++)
        {
            Vector2 scPos = new(SconceXs[i] * w, h * 0.313f);
            float flicker = 0.84f + 0.16f * MathF.Sin(_qt * 5.4f + i * 1.75f);
            float rOuter = 44f * flicker;
            float rInner = 24f * flicker;

            AddOctagonBatched(canvasRid, scPos, rOuter, _qt * 0.35f + i * 0.4f, new Color(BeamGold.R, BeamGold.G, BeamGold.B, 0.15f * flicker * a), filled: true);
            AddOctagonBatched(canvasRid, scPos, rInner, -_qt * 0.50f + i * 0.4f, new Color(BeamIvory.R, BeamIvory.G, BeamIvory.B, 0.22f * flicker * a), filled: true);
            AddOctagonBatched(canvasRid, scPos, rOuter * 0.82f, _qt * 0.35f + i * 0.4f, new Color(BeamGold.R, BeamGold.G, BeamGold.B, 0.34f * flicker * a), filled: false);

            // Crisp 4-axis Cubist lantern catchlight rays
            for (int r = 0; r < 4; r++)
            {
                float ang = r * (MathF.PI * 0.5f) + 0.38f + MathF.Sin(_qt * 2.2f + i) * 0.08f;
                Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                _triBatch.AddFeatheredSegment(canvasRid, scPos + dir * 14f, scPos + dir * (34f * flicker), 1.6f, new Color(BeamIvory.R, BeamIvory.G, BeamIvory.B, 0.32f * flicker * a));
            }
        }

        // 3. Delicate animated Picasso charcoal drafting diagonals & golden diamond catchlights in upper gallery air
        for (int i = 0; i < 3; i++)
        {
            float px = (0.248f + i * 0.252f) * w;
            float py = h * 0.146f;
            float rot = MathF.Sin(_qt * 1.15f + i * 1.4f) * 0.22f;
            float len = 84f + (i % 2) * 18f;
            Vector2 dirA = new(MathF.Cos(rot + 0.55f), MathF.Sin(rot + 0.55f));
            Vector2 dirB = new(MathF.Cos(rot - 0.72f), MathF.Sin(rot - 0.72f));
            _triBatch.AddFeatheredSegment(
                canvasRid,
                new Vector2(px, py) - dirA * len,
                new Vector2(px, py) + dirA * len,
                1.6f,
                new Color(DraftInk.R, DraftInk.G, DraftInk.B, 0.24f * a));
            _triBatch.AddFeatheredSegment(
                canvasRid,
                new Vector2(px, py) - dirB * (len * 0.75f),
                new Vector2(px, py) + dirB * (len * 0.75f),
                1.5f,
                new Color(BeamGold.R, BeamGold.G, BeamGold.B, 0.30f * a));
        }

        _triBatch.Flush(canvasRid);
    }

    private void DrawFullWorldMoonlightPrisms(Rid canvasRid, float w, float h, float a)
    {
        // Anchored to painted Cubist crescent moon at (0.399, 0.036); strictly zero heap allocations.
        float moonX = 0.399f * w;
        float moonY = 0.036f * h;

        float shiftA = MathF.Sin(_qt * 1.15f) * (w * 0.014f);
        float shimmerA = 0.78f + 0.22f * MathF.Sin(_qt * 2.10f);
        float shiftB = MathF.Cos(_qt * 0.92f + 1.4f) * (w * 0.016f);
        float shimmerB = 0.78f + 0.22f * MathF.Sin(_qt * 1.85f + 2.2f);

        // 1. Warm pale-gold diagonal moonlight prism wedge fanning down-right & fading smoothly to 0 before floor/Boss
        float goldTopA = 0.124f * shimmerA * a;
        _triBatch.AddQuadColors(
            canvasRid,
            new Vector2(moonX - 0.017f * w, moonY - 0.004f * h),
            new Vector2(moonX + 0.019f * w, moonY - 0.004f * h),
            new Vector2(0.562f * w + shiftA, 0.465f * h),
            new Vector2(0.452f * w + shiftA, 0.465f * h),
            new Color(MoonPaleGold.R, MoonPaleGold.G, MoonPaleGold.B, goldTopA),
            new Color(MoonPaleGold.R, MoonPaleGold.G, MoonPaleGold.B, goldTopA * 0.88f),
            new Color(MoonPaleGold.R, MoonPaleGold.G, MoonPaleGold.B, 0.0f),
            new Color(MoonPaleGold.R, MoonPaleGold.G, MoonPaleGold.B, 0.0f));

        // 2. Cool slate-cyan diagonal prism wedge sweeping wider across upper sky (fades cleanly above Boss body)
        float cyanTopA = 0.114f * shimmerB * a;
        _triBatch.AddQuadColors(
            canvasRid,
            new Vector2(moonX + 0.013f * w, moonY - 0.004f * h),
            new Vector2(moonX + 0.050f * w, moonY - 0.004f * h),
            new Vector2(0.790f * w + shiftB, 0.395f * h),
            new Vector2(0.605f * w + shiftB, 0.395f * h),
            new Color(MoonSlateCyan.R, MoonSlateCyan.G, MoonSlateCyan.B, cyanTopA),
            new Color(MoonSlateCyan.R, MoonSlateCyan.G, MoonSlateCyan.B, cyanTopA * 0.84f),
            new Color(MoonSlateCyan.R, MoonSlateCyan.G, MoonSlateCyan.B, 0.0f),
            new Color(MoonSlateCyan.R, MoonSlateCyan.G, MoonSlateCyan.B, 0.0f));

        // 3. Four subtle animated charcoal & antique-gold perspective drafting lines snapping at 9 FPS
        //    strictly across upper angular sky vertices (x = 0.40..0.88, y = 0.04..0.215, above Boss!)
        float j0 = MathF.Sin(_qt * 1.45f) * 0.010f;
        float j1 = MathF.Cos(_qt * 1.25f + 1.1f) * 0.011f;
        float j2 = MathF.Sin(_qt * 1.65f + 2.3f) * 0.009f;
        float j3 = MathF.Cos(_qt * 1.10f + 3.4f) * 0.010f;

        Vector2 v0a = new(0.404f * w, 0.042f * h);
        Vector2 v0b = new((0.585f + j0) * w, (0.195f - j0 * 0.4f) * h);
        _triBatch.AddFeatheredSegment(canvasRid, v0a, v0b, 1.6f, new Color(BeamGold.R, BeamGold.G, BeamGold.B, 0.27f * shimmerA * a));

        Vector2 v1a = new((0.535f - j1) * w, 0.040f * h);
        Vector2 v1b = new((0.735f + j1) * w, 0.210f * h);
        _triBatch.AddFeatheredSegment(canvasRid, v1a, v1b, 1.8f, new Color(DraftInk.R, DraftInk.G, DraftInk.B, 0.25f * a));

        Vector2 v2a = new((0.618f + j2) * w, 0.142f * h);
        Vector2 v2b = new(0.865f * w, (0.048f + j2 * 0.6f) * h);
        _triBatch.AddFeatheredSegment(canvasRid, v2a, v2b, 1.5f, new Color(BeamGold.R, BeamGold.G, BeamGold.B, 0.24f * shimmerB * a));

        Vector2 v3a = new(0.758f * w, (0.052f - j3 * 0.4f) * h);
        Vector2 v3b = new((0.878f - j3) * w, 0.205f * h);
        _triBatch.AddFeatheredSegment(canvasRid, v3a, v3b, 1.6f, new Color(DraftInk.R, DraftInk.G, DraftInk.B, 0.22f * a));

        // Subtle antique-gold drafting vertex pins
        _triBatch.AddDisc(canvasRid, v0b, 2.6f, new Color(BeamGold.R, BeamGold.G, BeamGold.B, 0.28f * shimmerA * a), 10);
        _triBatch.AddDisc(canvasRid, v2a, 2.4f, new Color(BeamGold.R, BeamGold.G, BeamGold.B, 0.24f * shimmerB * a), 10);
    }

    private void DrawFullWorldCubistDustMotes(Rid canvasRid, float w, float h, float a)
    {
        // 24 crisp 9 FPS floating angular facet shards & dust motes clamped strictly above eff_hor (zero allocations!)
        int moteCount = ThingsPerfProfile.IsLowPerfEnabled ? 15 : 24;
        for (int i = 0; i < moteCount; i++)
        {
            float seed = i * 1.6180339f;
            float speed = 0.026f + (i % 5) * 0.008f;
            float cyc = (_qt * speed + (seed % 1.0f)) % 1.0f;
            if (cyc < 0f)
                cyc += 1.0f;

            float baseU = ((i * 0.381966f + 0.11f) % 0.82f) + 0.09f;
            float xFrac = Mathf.Clamp(baseU + MathF.Sin(_qt * (0.62f + (i % 3) * 0.24f) + seed * 3.9f) * 0.018f, 0.085f, 0.915f);
            float yFrac = Mathf.Lerp(0.50f, 0.05f, cyc);

            float life = MathF.Sin(cyc * MathF.PI);
            float shimmer = 0.64f + 0.36f * MathF.Sin(_qt * (2.1f + (i % 4) * 0.55f) + seed * 5.3f);
            float actorCalm = 1.0f;
            if (yFrac > 0.42f && xFrac > 0.16f && xFrac < 0.84f)
                actorCalm *= Mathf.Lerp(1.0f, 0.48f, Mathf.SmoothStep(0.42f, 0.525f, yFrac));
            if (xFrac >= 0.52f && xFrac <= 0.85f && yFrac >= 0.22f && yFrac <= 0.50f)
                actorCalm *= 0.38f;

            float alpha = life * shimmer * actorCalm * a;
            if (alpha <= 0.02f)
                continue;

            Vector2 pos = new(xFrac * w, yFrac * h);
            Color baseCol = (i % 4) switch
            {
                0 => BeamGold,
                1 => BeamIvory,
                2 => BeamCobalt,
                _ => BeamTerracotta,
            };

            float rot = _qt * ((i % 2 == 0) ? 0.65f : -0.58f) + seed * 2.4f;
            float cosR = MathF.Cos(rot);
            float sinR = MathF.Sin(rot);
            Vector2 axis = new(cosR, sinR);
            Vector2 perp = new(-sinR, cosR);

            int shape = i % 3;
            if (shape == 0)
            {
                // Crisp tilted Cubist diamond facet (r = 5.0..8.75px)
                float rx = 5.0f + (i % 4) * 1.25f;
                float ry = rx * 0.62f;
                float shardA = (0.33f + ((i / 3) % 3) * 0.06f) * alpha;
                _triBatch.AddQuad(
                    canvasRid,
                    pos + axis * rx,
                    pos + perp * ry,
                    pos - axis * rx,
                    pos - perp * ry,
                    new Color(baseCol.R, baseCol.G, baseCol.B, shardA));
            }
            else if (shape == 1)
            {
                // Crisp angular triangular shard fleck (r = 4.6..8.65px)
                float r = 4.6f + (i % 4) * 1.35f;
                float shardA = (0.31f + ((i / 3) % 3) * 0.065f) * alpha;
                _triBatch.AddTriangle(
                    canvasRid,
                    pos + axis * r,
                    pos - axis * (r * 0.55f) + perp * (r * 0.78f),
                    pos - axis * (r * 0.55f) - perp * (r * 0.72f),
                    new Color(baseCol.R, baseCol.G, baseCol.B, shardA));
            }
            else
            {
                // Soft miniature gallery dust mote
                float rad = 2.4f + ((i / 3) % 3) * 0.75f;
                _triBatch.AddDisc(canvasRid, pos, rad * 1.95f, new Color(baseCol.R, baseCol.G, baseCol.B, 0.12f * alpha), 12);
                _triBatch.AddDisc(canvasRid, pos, rad, new Color(baseCol.R, baseCol.G, baseCol.B, 0.38f * alpha), 10);
            }
        }
    }

    private void AddOctagonBatched(Rid canvasRid, Vector2 center, float radius, float rotation, Color color, bool filled)
    {
        if (radius < 1f || color.A <= 0.003f)
            return;

        const int sides = 8;
        Vector2[] pts = filled ? _octFillBuf : _octLineBuf;
        for (int i = 0; i < sides; i++)
        {
            float ang = rotation + i * (MathF.Tau / sides);
            pts[i] = center + new Vector2(MathF.Cos(ang) * radius, MathF.Sin(ang) * radius);
        }

        if (filled)
        {
            _triBatch.AddPolygonFan(canvasRid, center, pts, sides, color);
        }
        else
        {
            pts[sides] = pts[0];
            _triBatch.AddFeatheredPolyline(canvasRid, pts, sides + 1, 1.5f, color, closed: true);
        }
    }
}
