using System;
using System.Collections.Generic;
using Godot;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Living 60 FPS Song-Yuan ink-wash scroll gallery stage + capillary Xuan-paper ink-bleed wave-front
/// cascade mounted inside <see cref="NJourneyCorridorBackground"/> whenever InkWash Form
/// (<see cref="ImaginationCorridorStyleSpec.MotionModeInkWash"/>) is active or transitioning.
///
/// Composes serene, fluid 60 FPS museum-scroll atmospheric staging with zero combat-floor clutter:
///   - Sky Layer (strictly behind the 4 Gothic windows):
///       * Breathing Zen Enso ink-mist halo framing softly behind Arch 3's vermilion sun
///       * 4 graceful red-crowned cranes gliding across the 4 Gothic lancet arches
///   - Wall Atmospheric Layer (<see cref="NInkWashScrollLightLayer"/>, behind wall props &amp; combat actors):
///       * Translucent drifting horizontal Song-Yuan mountain-mist bands (<c>y = 0.36..0.52</c>)
///       * Soft misty light shafts slanting from the 4 Gothic arches (delicate cinnabar tint on Arch 3)
///       * 6 pixel-locked warm cinnabar-amber radial lantern halos on all corridor sconces
///       * Delicate hanging silk-scroll vermilion tassel cords framing the upper arch corners
///   - Wall Props Layer (strictly <c>y &lt;= 0.34</c>, never obscuring niches or combat floor):
///       * 2 gnarled Song-Yuan cliff pine boughs framing the upper-left and upper-right arch corners
///       * 3 antique carved cinnabar square seals hovering meditatively near the 3 pillar capitals
///       * 6 drifting ink-cloud swirls &amp; small gliding cranes in upper gallery air
///   - Capillary Wave-Front Cascade (<c>InkWashWaveFrontProps</c>):
///       * 24 pre-allocated ink-cloud swirls, flying cranes, feibai brush slashes &amp; cinnabar seals
///         sweeping smoothly right along the capillary ink-bleed frontier during InkWash transitions!
/// </summary>
public sealed class NInkWashTheatreStage
{
    public const string SkyHostName = "InkWashSkyTheatreProps";
    public const string WallHostName = "InkWashWallTheatreProps";
    public const string WaveFrontHostName = "InkWashWaveFrontProps";

    public const string EnsoHaloTexPath = "res://images/vfx/imagination_beast/inkwash/inkwash_enso_halo.png";
    public const string CraneTexPath = "res://images/vfx/imagination_beast/inkwash/inkwash_crane.png";
    public const string PineBranchTexPath = "res://images/vfx/imagination_beast/inkwash/inkwash_pine_branch.png";
    public const string VermilionSealTexPath = "res://images/vfx/imagination_beast/inkwash/inkwash_vermilion_seal.png";
    public const string BrushSlashTexPath = "res://images/vfx/imagination_beast/inkwash/inkwash_brush_slash.png";
    public const string InkLotusTexPath = "res://images/vfx/imagination_beast/inkwash/inkwash_ink_lotus.png";

    public static readonly string[] AllTheatreAssetPaths =
    [
        EnsoHaloTexPath,
        CraneTexPath,
        PineBranchTexPath,
        VermilionSealTexPath,
        BrushSlashTexPath,
        InkLotusTexPath,
    ];

    private enum PropKind
    {
        SkyEnso,
        SkyCrane,
        FullWorldEnso,
        FullWorldCrane,
        PineBranch,
        PillarSeal,
        FloatMist,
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
        public required bool FlipH { get; init; }
        public required bool IsCrane { get; init; }
    }

    private enum RiderKind
    {
        CloudSwirl,
        Crane,
        BrushSlash,
        VermilionSeal,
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
    private NInkWashScrollLightLayer? _lightLayer;
    private Control? _boundSegment;
    private TextureRect? _boundInterior;
    private readonly List<AnimatedProp> _props = new();
    private readonly List<WaveRiderProp> _waveRiders = new();
    private bool _built;

    private bool _hasStageSyncCache;
    private float _lastStageT = float.NaN;
    private Vector2 _lastStageHostSize;
    private bool _lastStageIsFullWorld;
    private bool _lastStageTargetIsInkWash;
    private bool _lastStagePrevIsInkWash;
    private bool _lastStageWaveActive;
    private float _lastStagePaintProgress = float.NaN;
    private float _lastStageWaveProgress = float.NaN;
    private Vector2 _lastStageWaveOriginUv;
    private bool _lastStageLowPerf;

    private bool _hasWaveSyncCache;
    private float _lastWaveT = float.NaN;
    private float _lastWaveProgress = float.NaN;
    private Vector2 _lastWaveOriginUv;
    private Vector2 _lastWaveHostSize;
    private bool _lastWaveTargetIsInkWash;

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

        // 1. Sky Theatre Host: strictly BEHIND CorridorInterior so cranes & Enso mist frame through the 4 Gothic windows!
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

        // 3. Capillary Wave-Front Cascade Host: glides atop the expanding ink-bleed frontier (behind actors!)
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

        // 4. Atmospheric Song-Yuan Mountain-Mist, Arch Light-Shafts, Cinnabar Sconce Halos & Scroll Tassel Layer
        //    mounted at index 0 inside _wallHost (behind pine boughs, seals, and combat actors!)
        _lightLayer = new NInkWashScrollLightLayer
        {
            Name = "InkWashScrollLightLayer",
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

        // Subtle breathing Zen Enso ink-mist ring framing softly behind Arch 3's vermilion sun
        AddProp(
            _skyHost,
            EnsoHaloTexPath,
            PropKind.SkyEnso,
            baseUv: new Vector2(0.626f, 0.210f),
            size: new Vector2(390f, 390f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.40f,
            phase: 0.0f,
            speed: 0.09f,
            amp: 1.0f);

        // 4 graceful red-crowned cranes soaring smoothly across the 4 Gothic lancet arches!
        AddProp(
            _skyHost,
            CraneTexPath,
            PropKind.SkyCrane,
            baseUv: new Vector2(0.11f, 0.232f),
            size: new Vector2(146f, 118f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.90f,
            phase: 0.15f,
            speed: 0.024f,
            amp: 12.0f,
            flipH: false,
            isCrane: true);
        AddProp(
            _skyHost,
            CraneTexPath,
            PropKind.SkyCrane,
            baseUv: new Vector2(0.41f, 0.160f),
            size: new Vector2(118f, 96f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.80f,
            phase: 1.45f,
            speed: 0.019f,
            amp: 9.5f,
            flipH: false,
            isCrane: true);
        AddProp(
            _skyHost,
            CraneTexPath,
            PropKind.SkyCrane,
            baseUv: new Vector2(0.74f, 0.262f),
            size: new Vector2(154f, 124f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.88f,
            phase: 2.85f,
            speed: 0.028f,
            amp: 13.0f,
            flipH: false,
            isCrane: true);
        AddProp(
            _skyHost,
            CraneTexPath,
            PropKind.SkyCrane,
            baseUv: new Vector2(0.88f, 0.188f),
            size: new Vector2(106f, 86f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.72f,
            phase: 4.10f,
            speed: -0.017f,
            amp: 8.5f,
            flipH: true,
            isCrane: true);
    }

    private void BuildWallProps()
    {
        if (_wallHost == null)
            return;

        // 0. Full-world-only Enso ring & soaring red-crowned crane echelon inside _wallHost
        //    (visible above opaque CorridorInterior, after _lightLayer, strictly behind combat actors; hidden when !isFullWorld!)
        AddProp(
            _wallHost,
            EnsoHaloTexPath,
            PropKind.FullWorldEnso,
            baseUv: new Vector2(0.434f, 0.101f), // centered directly on painted cinnabar setting sun
            size: new Vector2(148f, 148f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.20f,
            phase: 0.0f,
            speed: 0.05f,
            amp: 1.0f,
            kindIndex: 0,
            initiallyVisible: false);
        AddProp(
            _wallHost,
            CraneTexPath,
            PropKind.FullWorldCrane,
            baseUv: new Vector2(0.58f, 0.118f), // lead crane
            size: new Vector2(106f, 86f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.86f,
            phase: 0.20f,
            speed: 0.024f,
            amp: 8.5f,
            flipH: false,
            isCrane: true,
            kindIndex: 0,
            initiallyVisible: false);
        AddProp(
            _wallHost,
            CraneTexPath,
            PropKind.FullWorldCrane,
            baseUv: new Vector2(0.48f, 0.156f), // wingman crane (strictly above Boss zone y < 0.22)
            size: new Vector2(90f, 73f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.82f,
            phase: 1.65f,
            speed: 0.022f,
            amp: 7.5f,
            flipH: false,
            isCrane: true,
            kindIndex: 1,
            initiallyVisible: false);
        AddProp(
            _wallHost,
            CraneTexPath,
            PropKind.FullWorldCrane,
            baseUv: new Vector2(0.37f, 0.096f), // trailing distant crane
            size: new Vector2(78f, 64f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.77f,
            phase: 3.15f,
            speed: 0.020f,
            amp: 6.5f,
            flipH: false,
            isCrane: true,
            kindIndex: 2,
            initiallyVisible: false);

        // 1. Two gnarled Song-Yuan cliff pine boughs framing the upper-left and upper-right arch corners
        AddProp(
            _wallHost,
            PineBranchTexPath,
            PropKind.PineBranch,
            baseUv: new Vector2(0.012f, 0.094f),
            size: new Vector2(310f, 248f),
            pivotFrac: new Vector2(0.08f, 0.42f),
            alpha: 0.92f,
            phase: 0.0f,
            speed: 0.68f,
            amp: 0.036f,
            flipH: false);
        AddProp(
            _wallHost,
            PineBranchTexPath,
            PropKind.PineBranch,
            baseUv: new Vector2(0.988f, 0.094f),
            size: new Vector2(310f, 248f),
            pivotFrac: new Vector2(0.92f, 0.42f),
            alpha: 0.92f,
            phase: 1.85f,
            speed: 0.62f,
            amp: 0.036f,
            flipH: true);

        // 2. Three antique carved cinnabar square seals hovering subtly near the 3 upper pillar capitals
        float[] pillarXs = [0.248f, 0.500f, 0.752f];
        for (int i = 0; i < pillarXs.Length; i++)
        {
            AddProp(
                _wallHost,
                VermilionSealTexPath,
                PropKind.PillarSeal,
                baseUv: new Vector2(pillarXs[i], 0.125f),
                size: new Vector2(68f, 68f),
                pivotFrac: new Vector2(0.5f, 0.5f),
                alpha: 0.74f,
                phase: i * 1.38f,
                speed: 0.85f + (i % 2) * 0.12f,
                amp: 5.0f);
        }

        // 3. Six graceful drifting ink-cloud swirls & small gliding cranes in upper gallery air (strictly y <= 0.32!)
        (string Tex, Vector2 Uv, Vector2 Size, bool IsCrane, bool FlipH)[] upperMotifs =
        [
            (InkLotusTexPath, new(0.145f, 0.258f), new(118f, 92f), false, false),
            (CraneTexPath,    new(0.326f, 0.118f), new(92f,  74f), true,  false),
            (InkLotusTexPath, new(0.424f, 0.282f), new(112f, 88f), false, true),
            (InkLotusTexPath, new(0.586f, 0.278f), new(116f, 90f), false, false),
            (CraneTexPath,    new(0.684f, 0.116f), new(90f,  72f), true,  true),
            (InkLotusTexPath, new(0.848f, 0.260f), new(114f, 88f), false, true),
        ];
        for (int i = 0; i < upperMotifs.Length; i++)
        {
            var (tex, uv, sz, isCrane, flipH) = upperMotifs[i];
            AddProp(
                _wallHost,
                tex,
                PropKind.FloatMist,
                baseUv: uv,
                size: sz,
                pivotFrac: new Vector2(0.5f, 0.5f),
                alpha: isCrane ? 0.84f : 0.78f,
                phase: i * 1.12f,
                speed: 0.62f + (i % 3) * 0.14f,
                amp: isCrane ? 16f : 20f,
                flipH: flipH,
                isCrane: isCrane,
                kindIndex: i);
        }
    }

    private void BuildWaveFrontCascade()
    {
        if (_waveFrontHost == null)
            return;

        // 24 ink-cloud swirls, flying cranes, feibai brush slashes & cinnabar seals riding the capillary ink-bleed rim!
        (string Path, RiderKind Kind, Vector2 Size)[] riderSpecs =
        [
            (InkLotusTexPath,      RiderKind.CloudSwirl,    new(124f, 98f)),
            (BrushSlashTexPath,    RiderKind.BrushSlash,    new(118f, 118f)),
            (CraneTexPath,         RiderKind.Crane,         new(118f, 96f)),
            (InkLotusTexPath,      RiderKind.CloudSwirl,    new(114f, 90f)),
            (VermilionSealTexPath, RiderKind.VermilionSeal, new(76f,  76f)),
            (BrushSlashTexPath,    RiderKind.BrushSlash,    new(112f, 112f)),
            (CraneTexPath,         RiderKind.Crane,         new(110f, 90f)),
            (InkLotusTexPath,      RiderKind.CloudSwirl,    new(120f, 94f)),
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

            float ang = -MathF.PI + (i + 0.28f * ((i * 5) % 3 - 1)) * (MathF.Tau / count);
            float radialBias = ((i * 7) % 7 - 3) * 0.015f;
            _waveRiders.Add(new WaveRiderProp
            {
                Node = rect,
                Kind = kind,
                AngleRad = ang,
                RadialBias = radialBias,
                BaseSpin = ((i % 2) == 0 ? 1f : -1f) * (0.35f + (i % 4) * 0.16f),
                Phase = i * 0.92f,
                ScaleMul = 0.80f + (i % 3) * 0.14f,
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
        bool flipH = false,
        bool isCrane = false,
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
            FlipH = flipH,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = new Color(1f, 0.99f, 0.96f, alpha),
            Visible = initiallyVisible,
        };
        host.AddChild(rect);

        _props.Add(new AnimatedProp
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
            FlipH = flipH,
            IsCrane = isCrane,
        });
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

        bool targetIsInkWash = ImaginationCorridorStyleSpec.IsInkWashMotionMode(targetMotionMode);
        bool prevIsInkWash = ImaginationCorridorStyleSpec.IsInkWashMotionMode(prevMotionMode);
        bool anyInkWashVisible = paintProgress > 0.05f && (targetIsInkWash || (waveActive && prevIsInkWash));
        bool skyVisible = anyInkWashVisible && !isFullWorld;
        bool wallVisible = anyInkWashVisible && (!isFullWorld || waveActive || paintProgress > 0.25f);
        if (_skyHost != null && GodotObject.IsInstanceValid(_skyHost) && _skyHost.Visible != skyVisible)
            _skyHost.Visible = skyVisible;
        if (_wallHost != null && GodotObject.IsInstanceValid(_wallHost) && _wallHost.Visible != wallVisible)
            _wallHost.Visible = wallVisible;

        // Run capillary ink-bleed wave-front cascade whenever InkWash owns the wave frontier!
        bool inkWashWaveRunning = waveActive && (waveSdfMode switch
        {
            1 => prevIsInkWash,
            >= 2 => false,
            _ => targetIsInkWash || (targetMotionMode < 0.5f && prevIsInkWash),
        });
        if (_waveFrontHost != null && GodotObject.IsInstanceValid(_waveFrontHost) && _waveFrontHost.Visible != inkWashWaveRunning)
            _waveFrontHost.Visible = inkWashWaveRunning;

        if (!skyVisible && !wallVisible && _lightLayer != null && GodotObject.IsInstanceValid(_lightLayer))
            _lightLayer.MarkHidden();

        if (!skyVisible && !wallVisible && !inkWashWaveRunning)
        {
            _hasStageSyncCache = false;
            return;
        }

        // Smooth 60 FPS continuous Song-Yuan scroll motion in Normal mode; throttled to 30 FPS in LowPerf mode.
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        float t = lowPerf ? MathF.Floor(timeSeconds * 30.0f) / 30.0f : timeSeconds;
        Vector2 hostSize = _wallHost!.Size;

        float maxDx = MathF.Max(waveOriginUv.X, 1.0f - waveOriginUv.X) * 2.133333f;
        float maxDy = MathF.Max(waveOriginUv.Y, 1.0f - waveOriginUv.Y);
        float maxFront = MathF.Sqrt(maxDx * maxDx + maxDy * maxDy) + 0.24f;

        float targetW = targetIsInkWash ? 1.0f : 0.0f;
        float prevW = prevIsInkWash ? 1.0f : 0.0f;

        if (skyVisible || wallVisible)
        {
            bool stageDirty = !_hasStageSyncCache ||
                t != _lastStageT ||
                hostSize != _lastStageHostSize ||
                isFullWorld != _lastStageIsFullWorld ||
                targetIsInkWash != _lastStageTargetIsInkWash ||
                prevIsInkWash != _lastStagePrevIsInkWash ||
                waveActive != _lastStageWaveActive ||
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
                _lastStageTargetIsInkWash = targetIsInkWash;
                _lastStagePrevIsInkWash = prevIsInkWash;
                _lastStageWaveActive = waveActive;
                _lastStagePaintProgress = paintProgress;
                _lastStageWaveProgress = waveProgress;
                _lastStageWaveOriginUv = waveOriginUv;
                _lastStageLowPerf = lowPerf;

                if (_lightLayer != null && GodotObject.IsInstanceValid(_lightLayer))
                {
                    float layerPresence = waveActive
                        ? Mathf.Lerp(prevW, targetW, Mathf.SmoothStep(0.08f, 0.86f, waveProgress))
                        : targetW * (isFullWorld
                            ? Mathf.SmoothStep(0.25f, 0.90f, paintProgress)
                            : Mathf.Clamp((paintProgress - 0.08f) / 0.28f, 0f, 1f));
                    _lightLayer.SyncState(t, layerPresence, hostSize, isFullWorld);
                }

                for (int i = 0; i < _props.Count; i++)
                {
                    AnimatedProp p = _props[i];
                    if (!GodotObject.IsInstanceValid(p.Node))
                        continue;

                    bool isFullWorldOnly = p.Kind is PropKind.FullWorldEnso or PropKind.FullWorldCrane;
                    if (!isFullWorld && isFullWorldOnly)
                    {
                        if (p.Node.Visible)
                            p.Node.Visible = false;
                        continue;
                    }

                    // In full-bleed InkWash world, hide behind-window corridor sky props, corner arch pine boughs,
                    // pillar seals, and in-place stationary crane wiggles (replaced by 3 true soaring cranes!).
                    if (isFullWorld && (
                        (p.Kind != PropKind.FloatMist && !isFullWorldOnly) ||
                        (p.Kind == PropKind.FloatMist && p.IsCrane)))
                    {
                        if (p.Node.Visible)
                            p.Node.Visible = false;
                        continue;
                    }

                    Vector2 effectiveUv = p.BaseUv;
                    if (isFullWorld)
                    {
                        if (p.Kind == PropKind.FullWorldCrane)
                        {
                            const float craneMinX = 0.24f;
                            const float craneSpan = 0.72f; // wraps across open Xuan paper sky [0.24..0.96]
                            float relU = (p.BaseUv.X - craneMinX + t * p.Speed) % craneSpan;
                            if (relU < 0f)
                                relU += craneSpan;
                            effectiveUv = new Vector2(craneMinX + relU, p.BaseUv.Y);
                        }
                        else if (p.Kind == PropKind.FloatMist)
                        {
                            effectiveUv = p.KindIndex switch
                            {
                                3 => new Vector2(0.490f, 0.155f), // relocated off Boss silhouette zone
                                5 => new Vector2(0.865f, 0.140f), // relocated off Boss silhouette zone
                                _ => p.BaseUv,
                            };
                        }
                    }

                    float presence;
                    if (waveActive)
                    {
                        Vector2 rel = new((effectiveUv.X - waveOriginUv.X) * 2.133333f, effectiveUv.Y - waveOriginUv.Y);
                        float dist = rel.Length();
                        float ang = MathF.Atan2(rel.Y, rel.X);
                        float bloom = MathF.Sin(ang * 5.0f + waveProgress * 3.6f) * 0.056f
                                    + MathF.Cos(ang * 3.0f - waveProgress * 2.4f + 1.15f) * 0.036f;
                        float front = waveProgress * maxFront + bloom;
                        float crossed = Mathf.Clamp((front - dist + 0.06f) / 0.14f, 0f, 1f);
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
                    float easeScale = Mathf.Lerp(0.76f, 1.0f, Mathf.SmoothStep(0f, 1f, presence));

                    Vector2 pivot = p.Node.PivotOffset;
                    Vector2 basePos = new(effectiveUv.X * hostSize.X - pivot.X, effectiveUv.Y * hostSize.Y - pivot.Y);

                    switch (p.Kind)
                    {
                        case PropKind.SkyEnso:
                        {
                            float breathe = 1.0f + 0.035f * MathF.Sin(t * 1.15f);
                            p.Node.Position = basePos;
                            p.Node.Rotation = t * p.Speed + p.Phase;
                            p.Node.Scale = new Vector2(easeScale * breathe, easeScale * breathe);
                            p.Node.Modulate = new Color(0.98f, 0.96f, 0.90f, p.BaseAlpha * (0.85f + 0.15f * MathF.Sin(t * 1.4f)) * presence);
                            break;
                        }

                        case PropKind.SkyCrane:
                        {
                            float ux = (p.BaseUv.X + t * p.Speed) % 1.24f;
                            if (ux < 0f) ux += 1.24f;
                            float worldX = (ux - 0.12f) * hostSize.X - pivot.X;
                            float altWave = MathF.Sin(t * 1.35f + p.Phase) * p.Amplitude
                                          + MathF.Cos(t * 0.72f + p.Phase * 1.7f) * (p.Amplitude * 0.35f);
                            // Gentle rhythmic crane wing-glide modulation (serene slow flap!)
                            float wingGlide = 0.88f + 0.12f * MathF.Sin(t * 3.1f + p.Phase * 2.2f);
                            float pitchDir = p.FlipH ? -1f : 1f;
                            float pitch = MathF.Cos(t * 1.35f + p.Phase) * 0.065f * pitchDir;
                            p.Node.Position = new Vector2(worldX, basePos.Y + altWave);
                            p.Node.Rotation = pitch;
                            p.Node.Scale = new Vector2(easeScale, easeScale * wingGlide);
                            p.Node.Modulate = new Color(1f, 0.99f, 0.96f, p.BaseAlpha * presence);
                            break;
                        }

                        case PropKind.FullWorldEnso:
                        {
                            float breathe = 1.0f + 0.030f * MathF.Sin(t * 0.90f);
                            float alphaPulse = 0.82f + 0.18f * MathF.Sin(t * 1.05f);
                            p.Node.Position = basePos;
                            p.Node.Rotation = t * p.Speed + p.Phase;
                            p.Node.Scale = new Vector2(easeScale * breathe, easeScale * breathe);
                            // Warm cinnabar-sumi glaze seating delicately around the painted red setting sun (alpha ~ 0.16..0.24)
                            p.Node.Modulate = new Color(0.88f, 0.44f, 0.34f, p.BaseAlpha * alphaPulse * presence);
                            break;
                        }

                        case PropKind.FullWorldCrane:
                        {
                            float edgeFade = Mathf.SmoothStep(0.24f, 0.36f, effectiveUv.X)
                                           * (1.0f - Mathf.SmoothStep(0.88f, 0.96f, effectiveUv.X));
                            float altWave = MathF.Sin(t * 1.25f + p.Phase) * p.Amplitude
                                          + MathF.Cos(t * 0.65f + p.Phase * 1.6f) * (p.Amplitude * 0.30f);
                            float clampedY = Mathf.Clamp(basePos.Y + altWave, 0.085f * hostSize.Y - pivot.Y, 0.195f * hostSize.Y - pivot.Y);
                            float wingGlide = 0.86f + 0.14f * MathF.Sin(t * 3.0f + p.Phase * 2.1f);
                            float pitch = MathF.Cos(t * 1.25f + p.Phase) * 0.055f;
                            p.Node.Position = new Vector2(basePos.X, clampedY);
                            p.Node.Rotation = pitch;
                            p.Node.Scale = new Vector2(easeScale, easeScale * wingGlide);
                            p.Node.Modulate = new Color(0.99f, 0.98f, 0.95f, p.BaseAlpha * edgeFade * presence);
                            break;
                        }

                        case PropKind.PineBranch:
                        {
                            float windSway = MathF.Sin(t * p.Speed + p.Phase) * p.Amplitude
                                           + MathF.Sin(t * p.Speed * 1.85f + p.Phase * 0.6f) * (p.Amplitude * 0.32f);
                            p.Node.Position = basePos;
                            p.Node.Rotation = p.FlipH ? -windSway : windSway;
                            p.Node.Scale = new Vector2(easeScale, easeScale);
                            p.Node.Modulate = new Color(1f, 0.99f, 0.96f, p.BaseAlpha * presence);
                            break;
                        }

                        case PropKind.PillarSeal:
                        {
                            float hoverY = MathF.Sin(t * p.Speed + p.Phase) * p.Amplitude;
                            float breathe = 0.97f + 0.03f * MathF.Sin(t * 1.65f + p.Phase);
                            p.Node.Position = basePos + new Vector2(0f, hoverY);
                            p.Node.Rotation = MathF.Sin(t * 0.55f + p.Phase) * 0.045f;
                            p.Node.Scale = new Vector2(easeScale * breathe, easeScale * breathe);
                            p.Node.Modulate = new Color(1f, 0.98f, 0.95f, p.BaseAlpha * presence);
                            break;
                        }

                        case PropKind.FloatMist:
                        {
                            float ang = t * p.Speed + p.Phase * 1.9f;
                            float dx = MathF.Sin(ang * 0.85f) * p.Amplitude * 1.35f;
                            float dy = MathF.Cos(ang * 0.68f) * p.Amplitude * 0.55f;
                            float scaleY = p.IsCrane
                                ? (0.88f + 0.12f * MathF.Sin(t * 3.4f + p.Phase * 2.0f))
                                : (0.94f + 0.06f * MathF.Sin(ang * 1.2f));
                            float baseSc = isFullWorld ? easeScale * 0.80f : easeScale;
                            float alphaMul = isFullWorld ? 0.54f : 1.0f;
                            p.Node.Position = basePos + new Vector2(dx, dy);
                            p.Node.Rotation = p.IsCrane
                                ? MathF.Sin(ang * 0.95f) * 0.09f
                                : MathF.Sin(ang * 0.72f) * 0.06f;
                            p.Node.Scale = new Vector2(baseSc, baseSc * scaleY);
                            p.Node.Modulate = new Color(1f, 0.99f, 0.96f, p.BaseAlpha * alphaMul * (0.86f + 0.14f * MathF.Sin(ang)) * presence);
                            break;
                        }
                    }
                }
            }
        }

        if (inkWashWaveRunning)
        {
            float wp = Mathf.Clamp(waveProgress, 0f, 1f);
            bool waveDirty = !_hasWaveSyncCache ||
                t != _lastWaveT ||
                (!lowPerf && MathF.Abs(wp - _lastWaveProgress) > 0.0001f) ||
                (lowPerf && MathF.Abs(wp - _lastWaveProgress) > 0.01f) ||
                waveOriginUv != _lastWaveOriginUv ||
                hostSize != _lastWaveHostSize ||
                targetIsInkWash != _lastWaveTargetIsInkWash;

            if (waveDirty)
            {
                _hasWaveSyncCache = true;
                _lastWaveT = t;
                _lastWaveProgress = wp;
                _lastWaveOriginUv = waveOriginUv;
                _lastWaveHostSize = hostSize;
                _lastWaveTargetIsInkWash = targetIsInkWash;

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

                    // Track the exact 5-lobe capillary cloud bloom radius of eval_inkwash_bleed_sd() in GLSL!
                    float bloom = MathF.Sin(r.AngleRad * 5.0f + wp * 3.6f) * 0.056f
                                + MathF.Cos(r.AngleRad * 3.0f - wp * 2.4f + 1.15f) * 0.036f;
                    float radius = wp * maxFront + bloom + r.RadialBias + (targetIsInkWash ? -0.016f : 0.020f);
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
                    float driftX = MathF.Sin(t * 2.4f + r.Phase) * 9f;
                    float driftY = MathF.Cos(t * 2.1f + r.Phase) * 6f;
                    r.Node.Position = new Vector2(uvX * hostSize.X - piv.X + driftX, uvY * hostSize.Y - piv.Y + driftY);

                    switch (r.Kind)
                    {
                        case RiderKind.BrushSlash:
                        {
                            r.Node.Rotation = r.AngleRad + MathF.PI * 0.5f + MathF.Sin(t * 2.2f + r.Phase) * 0.14f;
                            float sc = r.ScaleMul * (0.88f + 0.22f * MathF.Sin(wp * MathF.PI));
                            r.Node.Scale = new Vector2(sc, sc);
                            r.Node.Modulate = new Color(1f, 0.99f, 0.95f, 0.88f * env);
                            break;
                        }

                        case RiderKind.Crane:
                        {
                            bool facingLeft = MathF.Cos(r.AngleRad) < 0f;
                            if (r.Node.FlipH != facingLeft)
                                r.Node.FlipH = facingLeft;
                            r.Node.Rotation = MathF.Sin(t * 2.6f + r.Phase) * 0.12f;
                            float flap = 0.84f + 0.16f * MathF.Sin(t * 5.2f + r.Phase);
                            float sc = r.ScaleMul * (0.90f + 0.14f * MathF.Sin(wp * MathF.PI));
                            r.Node.Scale = new Vector2(sc, sc * flap);
                            r.Node.Modulate = new Color(1f, 0.99f, 0.96f, 0.92f * env);
                            break;
                        }

                        case RiderKind.VermilionSeal:
                        {
                            r.Node.Rotation = MathF.Sin(t * 1.4f + r.Phase) * 0.12f;
                            float sc = r.ScaleMul * (0.86f + 0.16f * MathF.Sin(wp * MathF.PI));
                            r.Node.Scale = new Vector2(sc, sc);
                            r.Node.Modulate = new Color(1f, 0.97f, 0.94f, 0.90f * env);
                            break;
                        }

                        default: // CloudSwirl
                        {
                            r.Node.Rotation = r.AngleRad * 0.18f + MathF.Sin(t * 1.6f + r.Phase) * 0.22f;
                            float breathe = 0.92f + 0.08f * MathF.Sin(t * 2.8f + r.Phase);
                            float sc = r.ScaleMul * (targetIsInkWash ? (1.12f - 0.16f * wp) : (0.94f + 0.16f * wp));
                            r.Node.Scale = new Vector2(sc * breathe, sc * (0.90f + 0.10f * breathe));
                            r.Node.Modulate = new Color(1f, 0.99f, 0.96f, 0.84f * env);
                            break;
                        }
                    }
                }
            }
        }
    }

    private static Texture2D? LoadTex(string path) =>
        ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
}

/// <summary>
/// Atmospheric 60 FPS Song-Yuan scroll lighting layer drawn cleanly behind wall props and combat actors:
///   - Translucent drifting horizontal Song-Yuan mountain-mist bands (<c>y = 0.36..0.52</c>)
///   - Soft misty light shafts slanting gently from the 4 Gothic arches (delicate cinnabar glow on Arch 3)
///   - 6 pixel-locked warm cinnabar-amber soft radial lantern halos on all corridor sconces
///   - Delicate hanging silk-scroll calligraphy plumb / vermilion tassel cords framing top arch corners
/// All filled polygons are strictly convex quads/triangles!
/// </summary>
public partial class NInkWashScrollLightLayer : Control
{
    private static readonly float[] ArchXs = [0.118f, 0.376f, 0.624f, 0.882f];
    private static readonly float[] SconceXs = [0.204f, 0.288f, 0.464f, 0.537f, 0.714f, 0.797f];
    private static readonly float[] TasselXs = [0.068f, 0.312f, 0.688f, 0.932f];

    private static readonly Color XuanIvory = new(0.953f, 0.925f, 0.867f, 1.0f);   // #F3ECDD
    private static readonly Color MistWarm = new(0.925f, 0.894f, 0.824f, 1.0f);
    private static readonly Color CinnabarSun = new(0.84f, 0.28f, 0.19f, 1.0f);
    private static readonly Color LanternAmber = new(0.96f, 0.56f, 0.24f, 1.0f);
    private static readonly Color LanternRed = new(0.84f, 0.24f, 0.15f, 1.0f);
    private static readonly Color SumiSilk = new(0.11f, 0.12f, 0.14f, 1.0f);
    private static readonly Color VermilionTassel = new(0.78f, 0.19f, 0.14f, 1.0f);

    private static readonly Color PineInkFleck = new(0.18f, 0.23f, 0.21f, 1.0f);
    private static readonly Color MistJadeSlate = new(0.68f, 0.73f, 0.72f, 1.0f);
    private static readonly Color WaterRippleJade = new(0.14f, 0.22f, 0.21f, 1.0f);
    private static readonly Color JadeInkDroplet = new(0.36f, 0.45f, 0.43f, 1.0f);

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 4096);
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

        // 1. Soft misty light shafts slanting gently from the 4 Gothic lancet arches (corridor mode only)
        if (!_isFullWorld)
        {
            for (int i = 0; i < ArchXs.Length; i++)
            {
                float ax = ArchXs[i] * w;
                bool isSunArch = i == 2;
                float sway = MathF.Sin(_t * 0.52f + i * 1.45f) * 16f;
                float breath = 0.78f + 0.22f * MathF.Sin(_t * 0.95f + i * 1.80f);
                float topHalfW = w * 0.040f;
                float botHalfW = w * 0.088f;
                float slantDx = -w * 0.068f + sway;

                Vector2 tl = new(ax - topHalfW, h * 0.14f);
                Vector2 tr = new(ax + topHalfW, h * 0.14f);
                Vector2 br = new(ax + slantDx + botHalfW, h * 0.62f);
                Vector2 bl = new(ax + slantDx - botHalfW, h * 0.62f);

                Color outerCol = isSunArch ? XuanIvory.Lerp(CinnabarSun, 0.34f) : XuanIvory;
                _triBatch.AddQuad(
                    canvasRid, tl, tr, br, bl,
                    new Color(outerCol.R, outerCol.G, outerCol.B, (isSunArch ? 0.072f : 0.056f) * breath * a));

                Color innerCol = isSunArch ? XuanIvory.Lerp(CinnabarSun, 0.18f) : MistWarm;
                _triBatch.AddQuad(
                    canvasRid,
                    tl.Lerp(tr, 0.28f),
                    tl.Lerp(tr, 0.72f),
                    bl.Lerp(br, 0.70f),
                    bl.Lerp(br, 0.30f),
                    new Color(innerCol.R, innerCol.G, innerCol.B, 0.048f * breath * a));
            }
        }

        if (_isFullWorld)
        {
            DrawFullWorldValleyMist(canvasRid, w, h, a);
            DrawFullWorldBoatRipples(canvasRid, w, h, a);
            DrawFullWorldBambooPineFlecks(canvasRid, w, h, a);
            _triBatch.Flush(canvasRid);
            return;
        }

        // 2. Translucent drifting horizontal Song-Yuan mountain-mist bands along the corridor horizon
        //    Built exclusively from overlapping soft convex tapered quads/triangles using reusable scratch buffers.
        int mistBandCount = ThingsPerfProfile.IsLowPerfEnabled ? 4 : 7;
        for (int i = 0; i < mistBandCount; i++)
        {
            float fi = i;
            float speed = 0.014f + (i % 3) * 0.006f;
            float uCenter = ((fi * 0.19f + _t * speed) % 1.32f) - 0.16f;
            float cx = uCenter * w;
            float yFrac = 0.375f + (i % 4) * 0.036f + MathF.Sin(_t * 0.45f + fi * 1.3f) * 0.008f;
            float cy = yFrac * h;
            float halfW = w * (0.14f + (i % 3) * 0.055f);
            float halfH = h * (0.018f + (i % 2) * 0.011f);
            float alpha = (0.042f + (i % 3) * 0.012f) * (0.78f + 0.22f * MathF.Sin(_t * 0.75f + fi * 2.1f)) * a;

            // Core convex mist ribbon quad
            Vector2 q0 = new(cx - halfW * 0.72f, cy - halfH * 0.78f);
            Vector2 q1 = new(cx + halfW * 0.78f, cy - halfH * 0.62f);
            Vector2 q2 = new(cx + halfW * 0.88f, cy + halfH * 0.74f);
            Vector2 q3 = new(cx - halfW * 0.82f, cy + halfH * 0.68f);
            _triBatch.AddQuad(canvasRid, q0, q1, q2, q3, new Color(XuanIvory.R, XuanIvory.G, XuanIvory.B, alpha));

            // Tapered leading & trailing soft mist wisps (convex triangles)
            _triBatch.AddTriangle(
                canvasRid, q0, q3, new Vector2(cx - halfW * 1.18f, cy + halfH * 0.08f),
                new Color(XuanIvory.R, XuanIvory.G, XuanIvory.B, alpha * 0.62f));
            _triBatch.AddTriangle(
                canvasRid, q1, new Vector2(cx + halfW * 1.20f, cy - halfH * 0.05f), q2,
                new Color(XuanIvory.R, XuanIvory.G, XuanIvory.B, alpha * 0.62f));
        }

        // 3. Six pixel-locked warm cinnabar-amber soft radial lantern halos on all corridor sconces (NO octagons!)
        for (int i = 0; i < SconceXs.Length; i++)
        {
            Vector2 scPos = new(SconceXs[i] * w, h * 0.313f);
            float breath = 0.88f + 0.12f * MathF.Sin(_t * 2.1f + i * 1.65f)
                         + 0.04f * MathF.Cos(_t * 3.8f - i * 2.1f);
            _triBatch.AddDisc(canvasRid, scPos, 54f * breath, new Color(LanternRed.R, LanternRed.G, LanternRed.B, 0.085f * breath * a));
            _triBatch.AddDisc(canvasRid, scPos, 34f * breath, new Color(LanternAmber.R, LanternAmber.G, LanternAmber.B, 0.145f * breath * a));
            _triBatch.AddDisc(canvasRid, scPos, 17f * breath, new Color(XuanIvory.R, XuanIvory.G, XuanIvory.B, 0.21f * breath * a));
        }

        // 4. Delicate hanging silk-scroll calligraphy plumb / vermilion tassel cords framing upper arch corners
        for (int i = 0; i < TasselXs.Length; i++)
        {
            float tx = TasselXs[i] * w;
            float cordLen = h * ((i == 0 || i == 3) ? 0.128f : 0.098f);
            float sway = MathF.Sin(_t * 0.92f + i * 1.75f) * 7.5f;
            Vector2 top = new(tx, h * 0.002f);
            Vector2 knot = new(tx + sway, cordLen);
            Vector2 tip = new(tx + sway * 1.32f, cordLen + 28f);

            _triBatch.AddFeatheredSegment(canvasRid, top, knot, 1.8f, new Color(SumiSilk.R, SumiSilk.G, SumiSilk.B, 0.56f * a));
            _triBatch.AddDisc(canvasRid, knot, 3.6f, new Color(VermilionTassel.R, VermilionTassel.G, VermilionTassel.B, 0.84f * a), 10);

            Vector2 tDir = (tip - knot).Normalized();
            Vector2 tPerp = new(-tDir.Y, tDir.X);
            _triBatch.AddQuad(
                canvasRid,
                knot - tPerp * 2.2f,
                knot + tPerp * 2.2f,
                tip + tPerp * 5.2f,
                tip - tPerp * 5.2f,
                new Color(VermilionTassel.R, VermilionTassel.G, VermilionTassel.B, 0.74f * a));
            _triBatch.AddFeatheredSegment(canvasRid, knot, tip, 1.0f, new Color(XuanIvory.R, XuanIvory.G, XuanIvory.B, 0.26f * a));
        }

        _triBatch.Flush(canvasRid);
    }

    private void DrawFullWorldValleyMist(Rid canvasRid, float w, float h, float a)
    {
        // Contrasting tonal Song-Yuan valley cloud-sea washes spanning y = 0.468..0.552 (aligned to eff_hor = 0.530, mist_center = 0.515).
        // Zero allocations: batched directly into _triBatch as convex quads & tapered tip triangles.
        int mistBandCount = ThingsPerfProfile.IsLowPerfEnabled ? 5 : 8;
        const float wrapSpan = 1.36f;
        for (int i = 0; i < mistBandCount; i++)
        {
            float fi = i;
            float speed = 0.014f + (i % 4) * 0.0065f;
            float uWrap = (fi * 0.175f + _t * speed) % wrapSpan;
            if (uWrap < 0f)
                uWrap += wrapSpan;
            float cx = (uWrap - 0.18f) * w;
            float yFrac = 0.468f + (i % 4) * 0.028f + MathF.Sin(_t * 0.42f + fi * 1.35f) * 0.005f;
            float cy = yFrac * h;
            float halfW = w * (0.145f + (i % 3) * 0.052f);
            float halfH = h * (0.019f + (i % 2) * 0.009f);
            float breath = 0.86f + 0.14f * MathF.Sin(_t * 0.72f + fi * 1.9f);

            // Soft cool jade-slate mist underside (reads cleanly against warm #F0E9D8 Xuan paper!)
            float underAlpha = (0.148f + (i % 3) * 0.025f) * breath * a;
            float uy = cy + halfH * 0.34f;
            float uHalfH = halfH * 0.82f;
            Vector2 u0 = new(cx - halfW * 0.76f, uy - uHalfH * 0.72f);
            Vector2 u1 = new(cx + halfW * 0.80f, uy - uHalfH * 0.60f);
            Vector2 u2 = new(cx + halfW * 0.90f, uy + uHalfH * 0.76f);
            Vector2 u3 = new(cx - halfW * 0.86f, uy + uHalfH * 0.70f);
            Color underCol = new(MistJadeSlate.R, MistJadeSlate.G, MistJadeSlate.B, underAlpha);
            Color underTipCol = new(MistJadeSlate.R, MistJadeSlate.G, MistJadeSlate.B, underAlpha * 0.58f);
            _triBatch.AddQuad(canvasRid, u0, u1, u2, u3, underCol);
            _triBatch.AddTriangle(canvasRid, u0, u3, new Vector2(cx - halfW * 1.22f, uy + uHalfH * 0.10f), underTipCol);
            _triBatch.AddTriangle(canvasRid, u1, new Vector2(cx + halfW * 1.24f, uy - uHalfH * 0.04f), u2, underTipCol);

            // Paired pale warm Xuan mist crest gliding slightly offset above the jade underside
            float crestAlpha = (0.135f + (i % 3) * 0.022f) * breath * a;
            float py = cy - halfH * 0.24f;
            float pHalfH = halfH * 0.68f;
            float px = cx + halfW * 0.06f;
            Vector2 c0 = new(px - halfW * 0.68f, py - pHalfH * 0.78f);
            Vector2 c1 = new(px + halfW * 0.72f, py - pHalfH * 0.64f);
            Vector2 c2 = new(px + halfW * 0.82f, py + pHalfH * 0.70f);
            Vector2 c3 = new(px - halfW * 0.76f, py + pHalfH * 0.66f);
            Color crestCol = new(XuanIvory.R, XuanIvory.G, XuanIvory.B, crestAlpha);
            Color crestTipCol = new(XuanIvory.R, XuanIvory.G, XuanIvory.B, crestAlpha * 0.56f);
            _triBatch.AddQuad(canvasRid, c0, c1, c2, c3, crestCol);
            _triBatch.AddTriangle(canvasRid, c0, c3, new Vector2(px - halfW * 1.12f, py + pHalfH * 0.08f), crestTipCol);
            _triBatch.AddTriangle(canvasRid, c1, new Vector2(px + halfW * 1.14f, py - pHalfH * 0.05f), c2, crestTipCol);
        }
    }

    private void DrawFullWorldBoatRipples(Rid canvasRid, float w, float h, float a)
    {
        // Delicate foreshortened concentric ink water ripples expanding gently around the painted lone sampan boat
        // at (0.247, 0.681); zero allocations and zero DrawSetTransform overhead via AddFeatheredEllipticalArc!
        Vector2 boatPos = new(0.247f * w, 0.681f * h);
        const int ringCount = 3;
        int ringSegs = ThingsPerfProfile.IsLowPerfEnabled ? 20 : 32;
        for (int i = 0; i < ringCount; i++)
        {
            float cyc = (_t * 0.26f + i * (1.0f / ringCount)) % 1.0f;
            if (cyc < 0f)
                cyc += 1.0f;

            float r = Mathf.Lerp(26f, 68f, cyc);
            float env = Mathf.SmoothStep(0.0f, 0.18f, cyc) * (1.0f - Mathf.SmoothStep(0.62f, 1.0f, cyc));
            float rippleAlpha = Mathf.Lerp(0.27f, 0.16f, cyc) * env * a;
            if (rippleAlpha <= 0.01f)
                continue;

            float strokeW = Mathf.Lerp(4.0f, 2.4f, cyc);
            _triBatch.AddFeatheredEllipticalArc(
                canvasRid,
                boatPos,
                r,
                0.22f,
                0f,
                MathF.Tau,
                ringSegs,
                new Color(WaterRippleJade.R, WaterRippleJade.G, WaterRippleJade.B, rippleAlpha),
                strokeW);
        }
    }

    private void DrawFullWorldBambooPineFlecks(Rid canvasRid, float w, float h, float a)
    {
        // 24 crisp Song-Yuan dark sumi pine-needle slivers, pale jade-slate ink droplets & vermilion seal-petal flecks
        // drifting gently downward-right from the painted cliff pine (x ~ 0.10..0.26, y <= 0.48; zero allocations!).
        int fleckCount = ThingsPerfProfile.IsLowPerfEnabled ? 14 : 24;
        for (int i = 0; i < fleckCount; i++)
        {
            float seed = i * 1.6180339f;
            float speed = 0.032f + (i % 4) * 0.0085f;
            float cyc = (_t * speed + (seed % 1.0f)) % 1.0f;
            if (cyc < 0f)
                cyc += 1.0f;

            float startX = 0.10f + ((i * 0.073f) % 0.16f);
            float startY = 0.06f + ((i * 0.097f) % 0.20f);
            float driftSpanX = 0.28f + (i % 4) * 0.12f;
            float driftSpanY = 0.14f + (i % 3) * 0.06f;

            float xFrac = startX + cyc * driftSpanX + MathF.Cos(_t * (0.58f + (i % 3) * 0.16f) + seed * 2.9f) * 0.010f;
            float yFrac = startY + cyc * driftSpanY + MathF.Sin(_t * (0.85f + (i % 3) * 0.22f) + seed * 3.7f) * 0.018f;
            if (yFrac > 0.48f || xFrac > 0.915f)
                continue;

            float fade = MathF.Sin(cyc * MathF.PI) * (1.0f - Mathf.SmoothStep(0.41f, 0.48f, yFrac));
            if (fade <= 0.02f)
                continue;

            float bossCalm = (xFrac >= 0.52f && xFrac <= 0.85f && yFrac >= 0.22f) ? 0.38f : 1.0f;
            float env = fade * bossCalm * a;
            if (env <= 0.015f)
                continue;

            Vector2 pos = new(xFrac * w, yFrac * h);
            int mod = i % 6;
            if (mod == 0)
            {
                // Occasional vermilion seal-petal fleck (alpha ~ 0.38..0.51)
                int vIdx = (i / 6) % 3;
                float rot = 0.36f + MathF.Sin(_t * 1.15f + seed * 3.5f) * 0.55f;
                Vector2 dir = new(MathF.Cos(rot), MathF.Sin(rot));
                Vector2 perp = new(-dir.Y, dir.X);
                float halfLen = 2.6f + vIdx * 0.48f;
                float halfWid = 1.35f + vIdx * 0.22f;
                float petalAlpha = (0.38f + vIdx * 0.065f) * env;
                _triBatch.AddQuad(
                    canvasRid,
                    pos + dir * halfLen,
                    pos + perp * halfWid,
                    pos - dir * halfLen,
                    pos - perp * halfWid,
                    new Color(CinnabarSun.R, CinnabarSun.G, CinnabarSun.B, petalAlpha));
            }
            else if (mod == 3)
            {
                // Pale jade-slate ink droplet (contrasts cleanly over cream Xuan paper)
                int jIdx = (i / 6) % 2;
                float rad = 2.5f + jIdx * 0.85f;
                float dropAlpha = (0.34f + jIdx * 0.08f) * env;
                _triBatch.AddDisc(canvasRid, pos, rad * 1.65f, new Color(JadeInkDroplet.R, JadeInkDroplet.G, JadeInkDroplet.B, dropAlpha * 0.28f), 10);
                _triBatch.AddDisc(canvasRid, pos, rad, new Color(JadeInkDroplet.R, JadeInkDroplet.G, JadeInkDroplet.B, dropAlpha), 10);
            }
            else
            {
                // Crisp dark sumi pine-needle sliver (total len = 8.0..15.0px, total wid = 1.9..2.59px, alpha = 0.36..0.54)
                float rot = 0.34f + MathF.Sin(_t * (1.25f + (i % 3) * 0.32f) + seed * 4.2f) * 0.44f;
                Vector2 dir = new(MathF.Cos(rot), MathF.Sin(rot));
                Vector2 perp = new(-dir.Y, dir.X);
                float halfLen = (8.0f + (i % 5) * 1.75f) * 0.5f;
                float halfWid = (1.9f + (i % 4) * 0.23f) * 0.5f;
                Color leafCol = (i % 2 == 0) ? PineInkFleck : SumiSilk;
                float needleAlpha = (0.36f + (i % 4) * 0.06f) * env;
                _triBatch.AddQuad(
                    canvasRid,
                    pos + dir * halfLen,
                    pos + perp * halfWid,
                    pos - dir * halfLen,
                    pos - perp * halfWid,
                    new Color(leafCol.R, leafCol.G, leafCol.B, needleAlpha));
            }
        }
    }
}
