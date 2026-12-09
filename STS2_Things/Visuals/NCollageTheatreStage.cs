using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Living stop-motion Vintage Scrapbook Paper-Theatre animated prop layers + physical torn-paper
/// radial wave-front scrapbook cascade mounted inside <see cref="NJourneyCorridorBackground"/>
/// whenever a stop-motion Collage style is active or transitioning.
///
/// Drives genuinely moving copperplate-engraved Victorian paper cutouts quantized at crisp 7 FPS:
///   - Sky Theatre Layer (strictly behind the 4 Gothic windows):
///       * Giant ticking antique-brass Victorian astrolabe/armillary wheel behind Arch 3's moon
///       * 3 drifting copperplate-engraved layered paper clouds gliding across all 4 arches
///   - Corridor Wall &amp; Arch Layer (upper wall/arch/lantern zone, zero clutter on combat floor or stone niches):
///       * 3 pairs of interlocking engraved brass + wrought-iron clockwork gears crowning the 3 pillars
///       * 4 hanging theatre mobiles: alternating golden crescent-moon medallions &amp; nocturnal moths
///       * 6 pulsing scalloped antique-gold paper-doily lace halos behind the 6 wall lanterns
///       * 9 floating scrapbook clippings (sheet music, crimson wax-seal damask, star chart, moth, stamp)
///   - Live Collage Wave-Front Cascade (<c>CollageWaveFrontProps</c>):
///       * 24 pre-allocated animated clippings &amp; serrated masking-tape strips riding RIGHT ALONG the
///         expanding torn-paper radial transition frontier at 10 FPS stop-motion (0.0ms steady-state cost!).
/// </summary>
public sealed class NCollageTheatreStage
{
    public const string SkyHostName = "CollageSkyTheatreProps";
    public const string WallHostName = "CollageWallTheatreProps";
    public const string WaveFrontHostName = "CollageWaveFrontProps";

    public const string GearLargeTexPath = "res://images/vfx/imagination_beast/collage/collage_gear_large.png";
    public const string GearSmallTexPath = "res://images/vfx/imagination_beast/collage/collage_gear_small.png";
    public const string ArmillaryRingTexPath = "res://images/vfx/imagination_beast/collage/collage_armillary_ring.png";
    public const string PendulumCharmTexPath = "res://images/vfx/imagination_beast/collage/collage_pendulum_charm.png";
    public const string PendulumMothTexPath = "res://images/vfx/imagination_beast/collage/collage_pendulum_moth.png";
    public const string LanternHaloTexPath = "res://images/vfx/imagination_beast/collage/collage_lantern_halo.png";
    public const string CloudStripTexPath = "res://images/vfx/imagination_beast/collage/collage_cloud_strip.png";
    public const string FlutterScrapATexPath = "res://images/vfx/imagination_beast/collage/collage_flutter_scrap_a.png";
    public const string FlutterScrapBTexPath = "res://images/vfx/imagination_beast/collage/collage_flutter_scrap_b.png";
    public const string FlutterScrapCTexPath = "res://images/vfx/imagination_beast/collage/collage_flutter_scrap_c.png";
    public const string MothCutoutTexPath = "res://images/vfx/imagination_beast/collage/collage_moth_cutout.png";
    public const string StampCutoutTexPath = "res://images/vfx/imagination_beast/collage/collage_stamp_cutout.png";
    public const string TapeStripTexPath = "res://images/vfx/imagination_beast/collage/collage_tape_strip.png";
    public const string ScissorBladeTexPath = "res://images/vfx/imagination_beast/collage/collage_scissor_blade.png";

    public static readonly string[] AllTheatreAssetPaths =
    [
        GearLargeTexPath,
        GearSmallTexPath,
        ArmillaryRingTexPath,
        PendulumCharmTexPath,
        PendulumMothTexPath,
        LanternHaloTexPath,
        CloudStripTexPath,
        FlutterScrapATexPath,
        FlutterScrapBTexPath,
        FlutterScrapCTexPath,
        MothCutoutTexPath,
        StampCutoutTexPath,
        TapeStripTexPath,
        ScissorBladeTexPath,
    ];

    private const float StopMotionFps = 7.0f;
    private const float WaveCascadeFps = 11.0f;

    private enum PropKind
    {
        SkyArmillary,
        SkyCloud,
        FullWorldCloud,
        FullWorldArmillary,
        NicheGearLarge,
        NicheGearSmall,
        ArchPendulum,
        LanternHalo,
        FlutterScrap,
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
        public required bool IsTape { get; init; }
        public required float Phase { get; init; }
        public required float ScaleMul { get; init; }
    }

    private Control? _skyHost;
    private Control? _wallHost;
    private Control? _waveFrontHost;
    private NCollageDustMoteLayer? _dustLayer;
    private Control? _boundSegment;
    private TextureRect? _boundInterior;
    private readonly List<AnimatedProp> _props = new();
    private readonly List<WaveRiderProp> _waveRiders = new();
    private bool _built;

    private bool _hasPropSyncCache;
    private float _lastPropQt = float.NaN;
    private Vector2 _lastPropHostSize;
    private bool _lastPropIsFullWorld;
    private bool _lastPropTargetIsCollage;
    private bool _lastPropPrevIsCollage;
    private bool _lastPropWaveActive;
    private float _lastPropPaintProgress = float.NaN;
    private float _lastPropWaveProgress = float.NaN;
    private Vector2 _lastPropWaveOriginUv;
    private bool _lastPropLowPerf;

    private bool _hasWaveSyncCache;
    private float _lastWaveQwt = float.NaN;
    private float _lastWaveProgress = float.NaN;
    private Vector2 _lastWaveOriginUv;
    private Vector2 _lastWaveHostSize;
    private bool _lastWaveEnteringCollage;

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
        _dustLayer = null;
        _boundSegment = null;
        _boundInterior = null;
        _props.Clear();
        _waveRiders.Clear();
        _built = false;
        _hasPropSyncCache = false;
        _lastPropQt = float.NaN;
        _lastPropPaintProgress = float.NaN;
        _lastPropWaveProgress = float.NaN;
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

        // 2. Wall Theatre Host: directly ABOVE CorridorInterior (inside Layer_00, strictly behind combat actors!).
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

        // 3. Wave-Front Cascade Host: rides right atop the advancing torn-paper transition frontier (still behind actors!)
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

        _dustLayer = new NCollageDustMoteLayer
        {
            Name = "CollageDustMoteLayer",
            Position = Vector2.Zero,
            Size = segSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
        };
        _wallHost.AddChild(_dustLayer);

        BuildSkyProps(segSize);
        BuildWallProps(segSize);
        BuildWaveFrontCascade(segSize);
        _built = true;
    }

    private void BuildSkyProps(Vector2 segSize)
    {
        if (_skyHost == null)
            return;

        // Giant ticking Victorian engraved brass astrolabe centered cleanly behind Arch 3's crescent moon
        AddProp(
            _skyHost,
            ArmillaryRingTexPath,
            PropKind.SkyArmillary,
            baseUv: new Vector2(0.628f, 0.215f),
            size: new Vector2(450f, 450f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.90f,
            phase: 0.0f,
            speed: 0.34f,
            amp: 1.0f);

        // 3 drifting copperplate-engraved layered paper clouds stepping smoothly across all 4 Gothic arches!
        AddProp(
            _skyHost,
            CloudStripTexPath,
            PropKind.SkyCloud,
            baseUv: new Vector2(0.16f, 0.275f),
            size: new Vector2(360f, 164f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.88f,
            phase: 0.14f,
            speed: 0.022f,
            amp: 0.0f);
        AddProp(
            _skyHost,
            CloudStripTexPath,
            PropKind.SkyCloud,
            baseUv: new Vector2(0.52f, 0.195f),
            size: new Vector2(305f, 138f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.78f,
            phase: 0.52f,
            speed: 0.017f,
            amp: 0.0f);
        AddProp(
            _skyHost,
            CloudStripTexPath,
            PropKind.SkyCloud,
            baseUv: new Vector2(0.84f, 0.285f),
            size: new Vector2(375f, 170f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.86f,
            phase: 0.83f,
            speed: 0.026f,
            amp: 0.0f);
    }

    private void BuildWallProps(Vector2 segSize)
    {
        if (_wallHost == null)
            return;

        // 0. Full-world-only background paper sky cutouts inside _wallHost (visible above opaque CorridorInterior,
        //    strictly behind gears, pendulums, scraps, and combat actors; hidden in legacy corridor mode!)
        AddProp(
            _wallHost,
            CloudStripTexPath,
            PropKind.FullWorldCloud,
            kindIndex: 0,
            baseUv: new Vector2(0.36f, 0.095f),
            size: new Vector2(256f, 116f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.45f,
            phase: 0.18f,
            speed: 0.015f,
            amp: 4.5f,
            initiallyVisible: false);
        AddProp(
            _wallHost,
            CloudStripTexPath,
            PropKind.FullWorldCloud,
            kindIndex: 1,
            baseUv: new Vector2(0.72f, 0.170f),
            size: new Vector2(224f, 102f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.40f,
            phase: 0.62f,
            speed: 0.011f,
            amp: 3.5f,
            initiallyVisible: false);
        AddProp(
            _wallHost,
            ArmillaryRingTexPath,
            PropKind.FullWorldArmillary,
            kindIndex: 0,
            baseUv: new Vector2(0.185f, 0.215f),
            size: new Vector2(192f, 192f),
            pivotFrac: new Vector2(0.5f, 0.5f),
            alpha: 0.50f,
            phase: 0.0f,
            speed: 0.32f,
            amp: 1.0f,
            initiallyVisible: false);

        // 1. Three interlocking engraved brass + wrought-iron clockwork gear pairs crowning the upper pillar
        //    capitals / flanking the upper shoulder of each armillary niche (NEVER obscuring the stone globe!)
        float[] pillarXs = [0.248f, 0.500f, 0.752f];
        for (int i = 0; i < pillarXs.Length; i++)
        {
            float px = pillarXs[i];
            AddProp(
                _wallHost,
                GearLargeTexPath,
                PropKind.NicheGearLarge,
                kindIndex: i,
                baseUv: new Vector2(px - 0.032f, 0.148f),
                size: new Vector2(114f, 114f),
                pivotFrac: new Vector2(0.5f, 0.5f),
                alpha: 0.90f,
                phase: i * 1.15f,
                speed: 0.58f,
                amp: 1.0f);
            AddProp(
                _wallHost,
                GearSmallTexPath,
                PropKind.NicheGearSmall,
                kindIndex: i,
                baseUv: new Vector2(px + 0.024f, 0.168f),
                size: new Vector2(82f, 82f),
                pivotFrac: new Vector2(0.5f, 0.5f),
                alpha: 0.92f,
                phase: i * 1.15f + 0.35f,
                speed: -0.92f,
                amp: 1.0f);
        }

        // 2. Four hanging Gothic arch theatre mobiles: alternating engraved golden crescent-moon medallions
        //    (Arches 1 & 3) and 19th-century copperplate nocturnal moths (Arches 2 & 4)!
        float[] archXs = [0.118f, 0.376f, 0.624f, 0.882f];
        for (int i = 0; i < archXs.Length; i++)
        {
            bool isMoth = (i % 2) == 1;
            AddProp(
                _wallHost,
                isMoth ? PendulumMothTexPath : PendulumCharmTexPath,
                PropKind.ArchPendulum,
                kindIndex: i,
                baseUv: new Vector2(archXs[i], 0.018f),
                size: isMoth ? new Vector2(116f, 206f) : new Vector2(102f, 204f),
                pivotFrac: new Vector2(0.5f, 0.03f), // pivots cleanly from top masking-tape tab!
                alpha: 0.94f,
                phase: i * 1.48f,
                speed: 1.40f + (i % 2) * 0.24f,
                amp: 0.19f); // +/-11 deg stepped theatre sway
        }

        // 3. Six snapping antique scalloped paper-lace doily halos pulsing behind the 6 wall lanterns!
        float[] lanternXs = [0.206f, 0.290f, 0.460f, 0.540f, 0.710f, 0.794f];
        for (int i = 0; i < lanternXs.Length; i++)
        {
            AddProp(
                _wallHost,
                LanternHaloTexPath,
                PropKind.LanternHalo,
                kindIndex: i,
                baseUv: new Vector2(lanternXs[i], 0.300f),
                size: new Vector2(146f, 146f),
                pivotFrac: new Vector2(0.5f, 0.5f),
                alpha: 0.78f,
                phase: i * 0.92f,
                speed: 1.75f,
                amp: 0.13f);
        }

        // 4. Nine rich illustrated Victorian scrapbook clippings drifting softly in the upper cathedral air
        //    (strictly y <= 0.35 so actors, intent icons, and combat floor stay 100% crisp & readable!)
        (string Tex, Vector2 Uv, Vector2 Size)[] clippings =
        [
            (FlutterScrapATexPath, new(0.068f, 0.145f), new(82f, 64f)),   // sheet music
            (FlutterScrapBTexPath, new(0.205f, 0.088f), new(68f, 70f)),   // crimson wax-seal damask
            (StampCutoutTexPath,   new(0.325f, 0.285f), new(64f, 76f)),   // vintage postage stamp
            (MothCutoutTexPath,    new(0.445f, 0.095f), new(92f, 62f)),   // nocturnal moth
            (FlutterScrapCTexPath, new(0.562f, 0.272f), new(84f, 58f)),   // midnight star chart
            (FlutterScrapATexPath, new(0.692f, 0.098f), new(78f, 60f)),   // sheet music
            (StampCutoutTexPath,   new(0.818f, 0.298f), new(62f, 74f)),   // vintage postage stamp
            (FlutterScrapBTexPath, new(0.935f, 0.158f), new(66f, 68f)),   // crimson wax-seal damask
            (FlutterScrapCTexPath, new(0.158f, 0.330f), new(76f, 54f)),   // midnight star chart
        ];
        for (int i = 0; i < clippings.Length; i++)
        {
            var (tex, uv, sz) = clippings[i];
            AddProp(
                _wallHost,
                tex,
                PropKind.FlutterScrap,
                kindIndex: i,
                baseUv: uv,
                size: sz,
                pivotFrac: new Vector2(0.5f, 0.5f),
                alpha: 0.90f,
                phase: i * 0.87f,
                speed: 0.92f + (i % 3) * 0.26f,
                amp: 22f + (i % 2) * 10f);
        }
    }

    private void BuildWaveFrontCascade(Vector2 segSize)
    {
        if (_waveFrontHost == null)
            return;

        // 24 staggered vintage clippings + translucent serrated masking-tape strips riding the exact radial wave rim!
        string[] riderPaths =
        [
            FlutterScrapATexPath,
            TapeStripTexPath,
            FlutterScrapBTexPath,
            FlutterScrapCTexPath,
            MothCutoutTexPath,
            StampCutoutTexPath,
            TapeStripTexPath,
            FlutterScrapATexPath,
        ];
        const int count = 24;
        for (int i = 0; i < count; i++)
        {
            string path = riderPaths[i % riderPaths.Length];
            Texture2D? tex = LoadTex(path);
            if (tex == null)
                continue;

            bool isTape = path == TapeStripTexPath;
            Vector2 sz = isTape
                ? new Vector2(118f, 42f)
                : (path == MothCutoutTexPath
                    ? new Vector2(124f, 84f)
                    : (path == StampCutoutTexPath ? new Vector2(78f, 94f) : new Vector2(102f, 78f)));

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

            float ang = -MathF.PI + (i + 0.35f * ((i * 7) % 3 - 1)) * (MathF.Tau / count);
            float radialBias = ((i * 5) % 7 - 3) * 0.015f; // staggered slightly ahead & behind the torn rim!
            _waveRiders.Add(new WaveRiderProp
            {
                Node = rect,
                AngleRad = ang,
                RadialBias = radialBias,
                BaseSpin = ((i % 2) == 0 ? 1f : -1f) * (0.45f + (i % 4) * 0.22f),
                IsTape = isTape,
                Phase = i * 0.91f,
                ScaleMul = 0.86f + (i % 3) * 0.14f,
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
        });
    }

    /// <summary>
    /// Updates every cutout prop's 7 FPS stop-motion pose, radial-wave pop-in visibility,
    /// AND the 24-piece physical scrapbook cascade surfing the active torn-paper transition frontier!
    /// </summary>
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

        bool targetIsCollage = ImaginationCorridorStyleSpec.IsCollageMotionMode(targetMotionMode);
        bool prevIsCollage = ImaginationCorridorStyleSpec.IsCollageMotionMode(prevMotionMode);
        bool anyCollageVisible = paintProgress > 0.05f && (targetIsCollage || (waveActive && prevIsCollage));
        bool skyVisible = anyCollageVisible && !isFullWorld;
        bool wallVisible = anyCollageVisible && (!isFullWorld || waveActive || paintProgress > 0.25f);
        if (_skyHost != null && GodotObject.IsInstanceValid(_skyHost) && _skyHost.Visible != skyVisible)
            _skyHost.Visible = skyVisible;
        if (_wallHost != null && GodotObject.IsInstanceValid(_wallHost) && _wallHost.Visible != wallVisible)
            _wallHost.Visible = wallVisible;

        // Collage wave-front cascade owns the wave when entering Collage OR exiting Collage -> Starry Night!
        bool collageWaveRunning = waveActive && (waveSdfMode switch
        {
            1 => prevIsCollage,
            >= 2 => false,
            _ => targetIsCollage || (targetMotionMode < 0.5f && prevIsCollage),
        });
        if (_waveFrontHost != null && GodotObject.IsInstanceValid(_waveFrontHost) && _waveFrontHost.Visible != collageWaveRunning)
            _waveFrontHost.Visible = collageWaveRunning;

        if (!skyVisible && !wallVisible && !collageWaveRunning)
            return;

        // Quantized 7 FPS stop-motion paper-theatre clock!
        float qt = MathF.Floor(timeSeconds * StopMotionFps) / StopMotionFps;
        Vector2 hostSize = _wallHost!.Size;

        float maxDx = MathF.Max(waveOriginUv.X, 1.0f - waveOriginUv.X) * 2.133333f;
        float maxDy = MathF.Max(waveOriginUv.Y, 1.0f - waveOriginUv.Y);
        float maxFront = MathF.Sqrt(maxDx * maxDx + maxDy * maxDy) + 0.24f;
        float targetW = targetIsCollage ? 1.0f : 0.0f;
        float prevW = prevIsCollage ? 1.0f : 0.0f;

        if (skyVisible || wallVisible)
        {
            bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
            bool propsDirty = !_hasPropSyncCache ||
                qt != _lastPropQt ||
                hostSize != _lastPropHostSize ||
                isFullWorld != _lastPropIsFullWorld ||
                targetIsCollage != _lastPropTargetIsCollage ||
                prevIsCollage != _lastPropPrevIsCollage ||
                waveActive != _lastPropWaveActive ||
                lowPerf != _lastPropLowPerf ||
                (waveActive
                    ? (MathF.Abs(waveProgress - _lastPropWaveProgress) > 0.0005f || waveOriginUv != _lastPropWaveOriginUv)
                    : MathF.Abs(paintProgress - _lastPropPaintProgress) > 0.0005f);

            if (propsDirty)
            {
                _hasPropSyncCache = true;
                _lastPropQt = qt;
                _lastPropHostSize = hostSize;
                _lastPropIsFullWorld = isFullWorld;
                _lastPropTargetIsCollage = targetIsCollage;
                _lastPropPrevIsCollage = prevIsCollage;
                _lastPropWaveActive = waveActive;
                _lastPropPaintProgress = paintProgress;
                _lastPropWaveProgress = waveProgress;
                _lastPropWaveOriginUv = waveOriginUv;
                _lastPropLowPerf = lowPerf;

                if (_dustLayer != null && GodotObject.IsInstanceValid(_dustLayer))
                {
                    if (isFullWorld)
                    {
                        float dustPresence = waveActive
                            ? Mathf.Lerp(prevW, targetW, Mathf.SmoothStep(0.10f, 0.85f, waveProgress))
                            : targetW * Mathf.SmoothStep(0.25f, 0.90f, paintProgress);
                        _dustLayer.SyncState(qt, dustPresence, hostSize);
                    }
                    else if (_dustLayer.Visible)
                    {
                        _dustLayer.Visible = false;
                    }
                }

                for (int i = 0; i < _props.Count; i++)
                {
                    AnimatedProp p = _props[i];
                    if (!GodotObject.IsInstanceValid(p.Node))
                        continue;

                    bool isFullWorldOnly = p.Kind is PropKind.FullWorldCloud or PropKind.FullWorldArmillary;
                    if (!isFullWorld && isFullWorldOnly)
                    {
                        if (p.Node.Visible)
                            p.Node.Visible = false;
                        continue;
                    }

                    Vector2 effectiveUv = p.BaseUv;
                    if (isFullWorld)
                    {
                        bool enabledInFullWorld = true;
                        switch (p.Kind)
                        {
                            case PropKind.SkyArmillary:
                            case PropKind.SkyCloud:
                            case PropKind.LanternHalo:
                                enabledInFullWorld = false;
                                break;

                            case PropKind.FullWorldCloud:
                            {
                                const float cloudSpan = 0.86f; // emerges behind left velvet curtain [0.10..0.96]
                                float relU = (p.BaseUv.X - 0.10f + qt * p.Speed) % cloudSpan;
                                if (relU < 0f)
                                    relU += cloudSpan;
                                effectiveUv = new Vector2(0.10f + relU, p.BaseUv.Y);
                                break;
                            }

                            case PropKind.FullWorldArmillary:
                                effectiveUv = p.BaseUv;
                                break;

                            case PropKind.NicheGearLarge:
                                if (p.KindIndex == 0)
                                    effectiveUv = new Vector2(0.440f, 0.095f);
                                else
                                    enabledInFullWorld = false;
                                break;

                            case PropKind.NicheGearSmall:
                                if (p.KindIndex == 0)
                                    effectiveUv = new Vector2(0.402f, 0.165f);
                                else if (p.KindIndex == 1)
                                    effectiveUv = new Vector2(0.878f, 0.072f);
                                else
                                    enabledInFullWorld = false;
                                break;

                            case PropKind.ArchPendulum:
                                if (p.KindIndex == 0)
                                    effectiveUv = new Vector2(0.242f, 0.005f);
                                else if (p.KindIndex == 1)
                                    effectiveUv = new Vector2(0.525f, 0.005f);
                                else
                                    enabledInFullWorld = false;
                                break;

                            case PropKind.FlutterScrap:
                                effectiveUv = p.KindIndex switch
                                {
                                    0 => new Vector2(0.112f, 0.135f), // pulled inward into centered 16:9 window
                                    3 => new Vector2(0.595f, 0.112f), // clear of painted/ticking gear at (0.440, 0.095) & above Boss
                                    4 => new Vector2(0.485f, 0.145f), // clear of Boss silhouette pocket
                                    6 => new Vector2(0.790f, 0.118f), // clear of Boss silhouette pocket
                                    7 => new Vector2(0.885f, 0.175f), // pulled inward into 16:9 & clear of Boss
                                    _ => p.BaseUv,
                                };
                                break;
                        }

                        if (!enabledInFullWorld)
                        {
                            if (p.Node.Visible)
                                p.Node.Visible = false;
                            continue;
                        }
                    }

                    float presence;
                    if (waveActive)
                    {
                        Vector2 rel = new((effectiveUv.X - waveOriginUv.X) * 2.133333f, effectiveUv.Y - waveOriginUv.Y);
                        float dist = rel.Length();
                        float wpLive = Mathf.Lerp(waveProgress, MathF.Floor(waveProgress * 13.0f) / 13.0f, 0.34f);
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
                    // Snappy paper pop-in scale overshoot right as the radial torn-paper wave sweeps over each cutout!
                    float popScale = presence < 0.84f
                        ? Mathf.Lerp(0.22f, 1.15f, presence / 0.84f)
                        : Mathf.Lerp(1.15f, 1.0f, (presence - 0.84f) / 0.16f);

                    Vector2 pivot = p.Node.PivotOffset;
                    Vector2 basePos = new(effectiveUv.X * hostSize.X - pivot.X, effectiveUv.Y * hostSize.Y - pivot.Y);

                    switch (p.Kind)
                    {
                        case PropKind.SkyArmillary:
                        {
                            float ticks = MathF.Floor((qt * p.Speed + p.Phase) * 12.0f) / 12.0f;
                            p.Node.Position = basePos;
                            p.Node.Rotation = ticks * MathF.Tau;
                            float breathe = 1.0f + 0.022f * MathF.Sin(qt * 1.9f);
                            p.Node.Scale = new Vector2(popScale * breathe, popScale * breathe);
                            p.Node.Modulate = new Color(1f, 0.97f, 0.90f, p.BaseAlpha * presence);
                            break;
                        }

                        case PropKind.SkyCloud:
                        {
                            float ux = (p.BaseUv.X + qt * p.Speed) % 1.24f;
                            if (ux < 0f) ux += 1.24f;
                            float worldX = (ux - 0.12f) * hostSize.X - pivot.X;
                            float bobY = MathF.Sin(qt * 1.6f + p.Phase * 6.0f) * 7.0f;
                            p.Node.Position = new Vector2(worldX, basePos.Y + bobY);
                            p.Node.Rotation = MathF.Sin(qt * 1.1f + p.Phase * 4.0f) * 0.020f;
                            p.Node.Scale = new Vector2(popScale, popScale);
                            p.Node.Modulate = new Color(1f, 0.98f, 0.94f, p.BaseAlpha * presence);
                            break;
                        }

                        case PropKind.FullWorldCloud:
                        {
                            float curtainFade = Mathf.SmoothStep(0.10f, 0.20f, effectiveUv.X)
                                              * (1.0f - Mathf.SmoothStep(0.87f, 0.96f, effectiveUv.X));
                            float bobY = MathF.Sin(qt * 1.35f + p.Phase * 6.0f) * p.Amplitude;
                            float sc = waveActive ? popScale : Mathf.Lerp(0.90f, 1.0f, presence);
                            p.Node.Position = new Vector2(basePos.X, basePos.Y + bobY);
                            p.Node.Rotation = MathF.Sin(qt * 0.95f + p.Phase * 4.0f) * 0.016f;
                            p.Node.Scale = new Vector2(sc, sc);
                            p.Node.Modulate = new Color(0.88f, 0.83f, 0.74f, p.BaseAlpha * curtainFade * presence);
                            break;
                        }

                        case PropKind.FullWorldArmillary:
                        {
                            float sc = (waveActive ? popScale : Mathf.Lerp(0.90f, 1.0f, presence))
                                     * (1.0f + 0.014f * MathF.Sin(qt * 1.4f));
                            float pulseA = 0.92f + 0.08f * MathF.Sin(qt * 1.6f);
                            p.Node.Position = basePos;
                            p.Node.Rotation = qt * p.Speed + p.Phase;
                            p.Node.Scale = new Vector2(sc, sc);
                            p.Node.Modulate = new Color(0.92f, 0.84f, 0.68f, p.BaseAlpha * pulseA * presence);
                            break;
                        }

                        case PropKind.NicheGearLarge:
                        case PropKind.NicheGearSmall:
                        {
                            p.Node.Position = basePos;
                            if (isFullWorld)
                            {
                                float baseSc = waveActive ? popScale : Mathf.Lerp(0.88f, 1.0f, presence);
                                float gearScale = p.Kind == PropKind.NicheGearLarge
                                    ? 1.32f
                                    : (p.KindIndex == 0 ? 1.48f : 1.34f);
                                float gearSpeed = p.Kind == PropKind.NicheGearLarge
                                    ? 0.62f
                                    : (p.KindIndex == 0 ? -0.92f : 0.84f);
                                float gearAlpha = p.Kind == PropKind.NicheGearLarge
                                    ? 0.76f
                                    : (p.KindIndex == 0 ? 0.72f : 0.70f);
                                Color brassTint = p.Kind == PropKind.NicheGearLarge
                                    ? new Color(0.92f, 0.82f, 0.64f, gearAlpha * presence)
                                    : new Color(0.98f, 0.86f, 0.64f, gearAlpha * presence);
                                p.Node.Rotation = qt * gearSpeed + p.Phase;
                                p.Node.Scale = new Vector2(baseSc * gearScale, baseSc * gearScale);
                                p.Node.Modulate = brassTint;
                            }
                            else
                            {
                                p.Node.Rotation = qt * p.Speed + p.Phase;
                                p.Node.Scale = new Vector2(popScale, popScale);
                                p.Node.Modulate = new Color(1f, 0.98f, 0.92f, p.BaseAlpha * presence);
                            }
                            break;
                        }

                        case PropKind.ArchPendulum:
                        {
                            p.Node.Position = basePos;
                            if (isFullWorld)
                            {
                                float baseSc = waveActive ? popScale : Mathf.Lerp(0.88f, 1.0f, presence);
                                float mobScale = p.KindIndex == 0 ? 0.66f : 0.68f;
                                p.Node.Rotation = MathF.Sin(qt * p.Speed + p.Phase) * 0.14f; // +/-8 deg stepped sway
                                p.Node.Scale = new Vector2(baseSc * mobScale, baseSc * mobScale);
                                p.Node.Modulate = new Color(0.95f, 0.90f, 0.80f, 0.72f * presence);
                            }
                            else
                            {
                                p.Node.Rotation = MathF.Sin(qt * p.Speed + p.Phase) * p.Amplitude;
                                p.Node.Scale = new Vector2(popScale, popScale);
                                p.Node.Modulate = new Color(1f, 0.98f, 0.93f, p.BaseAlpha * presence);
                            }
                            break;
                        }

                        case PropKind.LanternHalo:
                        {
                            float pulse = 0.93f + 0.12f * (0.5f + 0.5f * MathF.Sin(qt * p.Speed + p.Phase));
                            p.Node.Position = basePos;
                            p.Node.Rotation = qt * 0.48f + p.Phase;
                            p.Node.Scale = new Vector2(popScale * pulse, popScale * pulse);
                            p.Node.Modulate = new Color(1f, 0.95f, 0.82f, p.BaseAlpha * presence * (0.80f + 0.20f * pulse));
                            break;
                        }

                        case PropKind.FlutterScrap:
                        {
                            float ang = qt * p.Speed + p.Phase * 3.1f;
                            float dx = MathF.Sin(ang * 1.15f) * p.Amplitude * 1.25f;
                            float dy = MathF.Cos(ang * 0.85f) * p.Amplitude * 0.82f;
                            float flipY = 0.78f + 0.22f * MathF.Abs(MathF.Cos(ang * 1.35f));
                            float baseSc = isFullWorld
                                ? (waveActive ? popScale : Mathf.Lerp(0.84f, 1.0f, presence)) * 0.88f
                                : popScale;
                            float alphaMul = isFullWorld ? 0.80f : 1.0f;
                            p.Node.Position = basePos + new Vector2(dx, dy);
                            p.Node.Rotation = MathF.Sin(ang * 1.25f) * 0.52f;
                            p.Node.Scale = new Vector2(baseSc, baseSc * flipY);
                            p.Node.Modulate = new Color(1f, 0.98f, 0.94f, p.BaseAlpha * alphaMul * presence);
                            break;
                        }
                    }
                }
            }
        }

        // Update the 24 real physical vintage clippings & masking-tape strips riding the active torn-paper wave rim!
        if (collageWaveRunning)
        {
            float wp = Mathf.Clamp(waveProgress, 0f, 1f);
            float wpLive = Mathf.Lerp(wp, MathF.Floor(wp * 13.0f) / 13.0f, 0.34f);
            float qwt = MathF.Floor(timeSeconds * WaveCascadeFps) / WaveCascadeFps;
            bool enteringCollage = targetIsCollage;
            bool waveDirty = !_hasWaveSyncCache ||
                qwt != _lastWaveQwt ||
                MathF.Abs(wp - _lastWaveProgress) > 0.0005f ||
                waveOriginUv != _lastWaveOriginUv ||
                hostSize != _lastWaveHostSize ||
                enteringCollage != _lastWaveEnteringCollage;

            if (waveDirty)
            {
                _hasWaveSyncCache = true;
                _lastWaveQwt = qwt;
                _lastWaveProgress = wp;
                _lastWaveOriginUv = waveOriginUv;
                _lastWaveHostSize = hostSize;
                _lastWaveEnteringCollage = enteringCollage;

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

                    // Match the exact faceted angular sheet radius of eval_collage_tear_sd() in GLSL!
                    float tabF = (r.AngleRad + MathF.PI) * (12.0f / MathF.Tau);
                    float tabI = MathF.Floor(tabF);
                    float h0 = FracHash(tabI, 3.7f);
                    float h1 = FracHash((tabI + 1f) % 12f, 3.7f);
                    float facet = (Mathf.Lerp(h0, h1, Mathf.Clamp((tabF - tabI) * 1.15f - 0.075f, 0f, 1f)) - 0.5f) * 0.13f;

                    float radius = wpLive * maxFront + facet + r.RadialBias + (enteringCollage ? -0.020f : 0.022f);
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
                    float flutterSway = r.IsTape ? 0f : MathF.Sin(qwt * 7.5f + r.Phase) * 10f;
                    r.Node.Position = new Vector2(uvX * hostSize.X - piv.X + flutterSway, uvY * hostSize.Y - piv.Y);

                    // Masking-tape strips align right across the torn rim radially; clippings tumble crisply!
                    if (r.IsTape)
                    {
                        r.Node.Rotation = r.AngleRad + MathF.Sin(r.Phase * 2.1f) * 0.35f;
                        float slapSc = r.ScaleMul * (0.88f + 0.16f * MathF.Sin(wpLive * MathF.PI));
                        r.Node.Scale = new Vector2(slapSc, slapSc);
                        r.Node.Modulate = new Color(1f, 0.98f, 0.92f, 0.84f * env);
                    }
                    else
                    {
                        r.Node.Rotation = r.AngleRad * 0.35f + qwt * r.BaseSpin * 2.4f + r.Phase;
                        float tumbleY = 0.72f + 0.28f * MathF.Abs(MathF.Cos(qwt * 5.2f + r.Phase));
                        float slapSc = r.ScaleMul * (enteringCollage ? (1.16f - 0.20f * wpLive) : (0.95f + 0.20f * wpLive));
                        r.Node.Scale = new Vector2(slapSc, slapSc * tumbleY);
                        r.Node.Modulate = new Color(1f, 0.98f, 0.94f, 0.94f * env);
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
/// Gentle quantized 7 FPS antique-parchment &amp; warm-brass floating dust motes rendered strictly in
/// full-bleed Collage diorama mode with zero per-frame heap allocations.
/// </summary>
public partial class NCollageDustMoteLayer : Control
{
    private static readonly Color ParchmentDust = new(0.98f, 0.93f, 0.81f, 1.0f);
    private static readonly Color BrassDust = new(0.93f, 0.76f, 0.44f, 1.0f);

    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(1024, 3072);
    private float _qt;
    private float _presence;
    private float _lastDrawQt = float.NaN;
    private float _lastDrawPresence = -1f;
    private bool _lastDrawLowPerf;

    public void SyncState(float quantizedTime, float presence, Vector2 size)
    {
        _qt = quantizedTime;
        _presence = Mathf.Clamp(presence, 0f, 1f);
        bool sizeChanged = Size != size;
        if (sizeChanged)
            Size = size;
        bool wantVisible = _presence > 0.01f;
        if (Visible != wantVisible)
            Visible = wantVisible;
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        if (wantVisible &&
            (sizeChanged || _qt != _lastDrawQt || MathF.Abs(_presence - _lastDrawPresence) > 0.005f || lowPerf != _lastDrawLowPerf))
        {
            _lastDrawQt = _qt;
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

        float w = Size.X;
        float h = Size.Y;
        int moteCount = ThingsPerfProfile.IsLowPerfEnabled ? 17 : 28;
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();
        for (int i = 0; i < moteCount; i++)
        {
            float seed = i * 1.6180339f;
            float speed = 0.024f + (i % 5) * 0.008f;
            float cyc = (_qt * speed + (seed % 1.0f)) % 1.0f;
            if (cyc < 0f)
                cyc += 1.0f;

            float baseU = ((i * 0.381966f + 0.07f) % 0.82f) + 0.09f;
            float xFrac = Mathf.Clamp(baseU + MathF.Sin(_qt * (0.55f + (i % 3) * 0.22f) + seed * 4.1f) * 0.018f, 0.085f, 0.915f);
            float yFrac = Mathf.Lerp(0.53f, 0.05f, cyc);

            float life = MathF.Sin(cyc * MathF.PI);
            float twinkle = 0.64f + 0.36f * MathF.Sin(_qt * (1.8f + (i % 4) * 0.45f) + seed * 6.3f);
            float actorCalm = 1.0f;
            if (yFrac > 0.45f && xFrac > 0.16f && xFrac < 0.84f)
                actorCalm *= Mathf.Lerp(1.0f, 0.48f, Mathf.SmoothStep(0.45f, 0.562f, yFrac));
            if (xFrac >= 0.52f && xFrac <= 0.85f && yFrac >= 0.22f && yFrac <= 0.53f)
                actorCalm *= 0.38f;

            float alpha = life * twinkle * actorCalm * a;
            if (alpha <= 0.02f)
                continue;

            Vector2 pos = new(xFrac * w, yFrac * h);
            float radius = 2.2f + (i % 5) * 0.50f;
            float haloA = (0.11f + (i % 3) * 0.025f) * alpha;
            float coreA = (0.34f + (i % 3) * 0.07f) * alpha;
            Color col = (i % 3 == 0) ? BrassDust : ParchmentDust;
            _triBatch.AddDisc(canvasRid, pos, radius * 2.15f, new Color(col.R, col.G, col.B, haloA), 12);
            _triBatch.AddDisc(canvasRid, pos, radius, new Color(col.R, col.G, col.B, coreA), 10);
        }
        _triBatch.Flush(canvasRid);
    }
}
