using System;
using Godot;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Living 60 FPS 35mm documentary North Atlantic stormy basalt coast stage + 6-blade optical
/// shutter-aperture wave-front cascade mounted inside <see cref="NJourneyCorridorBackground"/>
/// whenever Realism Form (<see cref="ImaginationCorridorStyleSpec.MotionModeRealism"/>) is active
/// or transitioning.
///
/// Built 100% from zero-allocation procedural documentary canvas layers (ZERO fantasy sparkles,
/// ZERO cartoon shapes, ZERO overlap with the Boss silhouette box <c>x in [0.52, 0.85], y in [0.22, 0.60]</c>):
///   - Atmospheric Wall Layer (<see cref="NRealismAtmosphereLayer"/>, strictly behind combat actors):
///       * 8 organic wave-coupled radial sea-mist clusters (continuous <c>C∞</c> ambient sway + wave-coupled
///         drifting spray-mist puffs fading strictly to <c>0.0</c> at <c>u = 0</c> and <c>u = 1</c>)
///       * 4 distant storm-tossed North Atlantic seabirds (2-segment swept-wing gull/petrel kinematics)
///       * 4 staggered ballistic cliff-breaker spray geysers synced to the exact GLSL groundswell clock
///         (<c>SwellPeriod = 4.20s</c>, <c>ObliqueK = 0.52</c>, primary <c>WavePhaseA</c> + 0.58x <c>WavePhaseB</c>)
///         with cool slate shadowed undersides, shredded <c>128×128</c> spray plumes &amp; windblown spindrift wisps
///       * 6 staggered basalt-shelf edge slap splashes + lacy rim mist wisps along <c>y = 0.5406</c>
///       * 32 flat perspective-foreshortened dual-ring raindrop impact ripples + early pin-jet bounce crowns (<c>y in [0.59, 0.88]</c>)
///       * 3 broad diagonal squall-veil rain curtains + 138 multi-depth 4-tier slanting rain streaks with
///         dual-sided <c>7.5s</c> rotating Fresnel lighthouse tungsten warm-tinting
///       * 12 ultra-subtle outer-edge 16:9 corner rainwater lens micro-beads (35mm camera intrusion touch)
///       * Faint documentary 35mm viewfinder corner brackets &amp; film-gate framing ticks (<c>alpha ~ 0.16</c>)
///   - Optical Shutter Wave-Front Layer (<see cref="NRealismWaveFrontLayer"/>):
///       * Expanding 6-blade hexagonal optical aperture lens-ring + corner blade glints + 28 sea-spray droplets
///         riding pixel-locked along the camera shutter focus-pull frontier!
/// </summary>
public sealed class NRealismTheatreStage
{
    public const string SkyHostName = "RealismSkyTheatreProps";
    public const string WallHostName = "RealismWallTheatreProps";
    public const string WaveFrontHostName = "RealismWaveFrontProps";

    // Locked shared North Atlantic ocean & lighthouse phase clock (matches sample_realism_corridor() in GLSL to the exact millisecond!)
    internal const float OceanTopY = 0.3726f;
    internal const float ShelfY = 0.5406f;
    internal const float SwellPeriod = 4.20f;
    internal const float ObliqueK = 0.52f;
    internal static readonly Vector2 LighthousePos = new(0.2907f, 0.1120f);
    internal const float LighthousePeriod = 7.5f;

    public static readonly string[] AllTheatreAssetPaths = [];

    internal static readonly Color StormSilver = new(0.82f, 0.86f, 0.89f, 1.0f);
    internal static readonly Color RainSlate = new(0.74f, 0.80f, 0.84f, 1.0f);
    internal static readonly Color SeaMistGrey = new(0.79f, 0.84f, 0.87f, 1.0f);
    internal static readonly Color SeaMistSilver = new(0.75f, 0.80f, 0.84f, 1.0f);
    internal static readonly Color SeaSprayBright = new(0.86f, 0.90f, 0.92f, 1.0f);
    internal static readonly Color SprayDropletWhite = new(0.90f, 0.93f, 0.95f, 1.0f);
    internal static readonly Color SprayShadowSlate = new(0.26f, 0.33f, 0.38f, 1.0f);
    internal static readonly Color BasaltRippleSilver = new(0.77f, 0.83f, 0.87f, 1.0f);
    internal static readonly Color RippleTroughDark = new(0.08f, 0.12f, 0.16f, 1.0f);
    internal static readonly Color LighthouseTungsten = new(1.00f, 0.83f, 0.50f, 1.0f);
    internal static readonly Color GullSlateDark = new(0.18f, 0.23f, 0.27f, 1.0f);
    internal static readonly Color GullBellyPale = new(0.73f, 0.78f, 0.81f, 1.0f);
    internal static readonly Color LensBeadRimDark = new(0.10f, 0.14f, 0.18f, 1.0f);
    internal static readonly Color LensBeadSkyHighlight = new(0.91f, 0.94f, 0.97f, 1.0f);
    internal static readonly Color ViewfinderHairline = new(0.85f, 0.88f, 0.91f, 1.0f);
    internal static readonly Color OpticalFlashWhite = new(0.95f, 0.98f, 1.00f, 1.0f);
    internal static readonly Color ShutterDarkSlate = new(0.11f, 0.14f, 0.18f, 1.0f);

    // Shared 30 FPS redraw interval used in Low-Perf mode (mobile / tile GPUs / user toggle)
    internal const float LowPerfRedrawInterval = 1.0f / 30.0f;

    // One-time statically cached procedural feathered radial textures -> ZERO per-frame _Draw() GC allocations!
    private static ImageTexture? _softMistTex;
    private static Rid _softMistTexRid;
    private static ImageTexture? _sprayPlumeTex;
    private static Rid _sprayPlumeTexRid;

    private Control? _skyHost;
    private Control? _wallHost;
    private Control? _waveFrontHost;
    private NRealismAtmosphereLayer? _atmosphereLayer;
    private NRealismWaveFrontLayer? _waveFrontLayer;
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

    public float RealismStageWeight => _stageWeight;

    public int ActivePropCount =>
        _atmosphereLayer != null && GodotObject.IsInstanceValid(_atmosphereLayer)
            ? _atmosphereLayer.EmitterCount
            : 0;

    public int WaveRiderCount =>
        _waveFrontLayer != null && GodotObject.IsInstanceValid(_waveFrontLayer)
            ? _waveFrontLayer.RiderCount
            : 0;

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
        _atmosphereLayer = null;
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

        // 1. Sky host (reserved for uniform stage hierarchy; hidden in full-world mode)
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

        // 2. Wall / Atmospheric documentary host: directly ABOVE CorridorInterior, strictly BEHIND combat actors!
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

        _atmosphereLayer = new NRealismAtmosphereLayer
        {
            Name = "RealismAtmosphereLayer",
            Position = Vector2.Zero,
            Size = segSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _wallHost.AddChild(_atmosphereLayer);

        // 3. Optical Shutter Aperture Wave-Front Host: glides atop the expanding shutter frontier (behind actors!)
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

        _waveFrontLayer = new NRealismWaveFrontLayer
        {
            Name = "RealismWaveFrontLayer",
            Position = Vector2.Zero,
            Size = segSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _waveFrontHost.AddChild(_waveFrontLayer);

        EnsureProceduralTextures();
        _built = true;
        PushCurrentState();
    }

    public void SetDeterministicTime(float? timeSeconds, bool push = true)
    {
        if (_deterministicTime == timeSeconds)
            return;

        _deterministicTime = timeSeconds;
        if (timeSeconds.HasValue)
        {
            _lastTimeSec = timeSeconds.Value;
        }
        if (push)
        {
            PushCurrentState();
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
        bool isFullWorld = true,
        int waveSdfMode = 0)
    {
        _lastTimeSec = _deterministicTime ?? timeSeconds;

        bool targetIsRealism = ImaginationCorridorStyleSpec.IsRealismMotionMode(targetMotionMode);
        bool prevIsRealism = ImaginationCorridorStyleSpec.IsRealismMotionMode(prevMotionMode);
        bool anyVisible = paintProgress > 0.05f && (targetIsRealism || (waveActive && prevIsRealism));

        float targetW = targetIsRealism ? 1.0f : 0.0f;
        float prevW = prevIsRealism ? 1.0f : 0.0f;
        _stageWeight = anyVisible
            ? (waveActive
                ? Godot.Mathf.Lerp(prevW, targetW, Godot.Mathf.SmoothStep(0.08f, 0.86f, waveProgress))
                : targetW * (isFullWorld
                    ? Godot.Mathf.SmoothStep(0.25f, 0.90f, paintProgress)
                    : Godot.Mathf.Clamp((paintProgress - 0.08f) / 0.28f, 0f, 1f)))
            : 0f;

        bool realismWaveRunning = waveActive && (waveSdfMode switch
        {
            1 => prevIsRealism,
            >= 2 => false,
            _ => targetIsRealism || (targetMotionMode < 0.5f && prevIsRealism),
        });
        _waveActive = realismWaveRunning;
        _waveEntering = targetIsRealism;
        _waveProgress = Godot.Mathf.Clamp(waveProgress, 0f, 1f);
        _waveOriginUv = waveOriginUv;

        PushCurrentState();
    }

    private void PushCurrentState()
    {
        if (!IsMounted)
            return;

        bool showStage = _stageWeight > 0.01f;
        if (_skyHost != null && GodotObject.IsInstanceValid(_skyHost) && _skyHost.Visible)
            _skyHost.Visible = false;
        if (_wallHost != null && GodotObject.IsInstanceValid(_wallHost) && _wallHost.Visible != showStage)
            _wallHost.Visible = showStage;
        if (_waveFrontHost != null && GodotObject.IsInstanceValid(_waveFrontHost) && _waveFrontHost.Visible != _waveActive)
            _waveFrontHost.Visible = _waveActive;

        if (!showStage)
        {
            if (_atmosphereLayer != null && GodotObject.IsInstanceValid(_atmosphereLayer))
                _atmosphereLayer.MarkHidden();
        }
        if (!_waveActive)
        {
            if (_waveFrontLayer != null && GodotObject.IsInstanceValid(_waveFrontLayer))
                _waveFrontLayer.MarkHidden();
        }
        if (!showStage && !_waveActive)
            return;

        bool forceImmediate = _deterministicTime.HasValue;
        float t = _deterministicTime ?? _lastTimeSec;
        Vector2 hostSize = _wallHost!.Size;

        if (showStage && _atmosphereLayer != null && GodotObject.IsInstanceValid(_atmosphereLayer))
        {
            _atmosphereLayer.SyncState(t, _stageWeight, hostSize, forceImmediate);
        }

        if (_waveActive && _waveFrontLayer != null && GodotObject.IsInstanceValid(_waveFrontLayer))
        {
            _waveFrontLayer.SyncState(t, _waveProgress, _waveOriginUv, _waveEntering, hostSize, forceImmediate);
        }
    }

    /// <summary>
    /// Evaluates the exact polar radius of the 6-blade hexagonal optical aperture iris matching
    /// <c>eval_corridor_realism_aperture_sd()</c> in GLSL so C# wave riders stay 100% pixel-locked!
    /// </summary>
    internal static float EvalApertureRadiusAtAngle(float angleRad, float wp, float baseFront)
    {
        float rotAng = angleRad + wp * 0.52f;
        const float sectorSpan = MathF.PI / 3.0f;
        const float halfSector = sectorSpan * 0.5f;
        float folded = ((rotAng + MathF.PI) % sectorSpan + sectorSpan) % sectorSpan - halfSector;
        float cosScale = Godot.Mathf.Lerp(1.0f, MathF.Cos(folded), 0.74f);
        float bladeU = (folded + halfSector) / sectorSpan;
        float activeEnv = Godot.Mathf.SmoothStep(0.0f, 0.07f, wp) * (1.0f - Godot.Mathf.SmoothStep(0.92f, 1.0f, wp));
        float bladeStep = (bladeU - 0.5f) * 0.010f * activeEnv;
        return MathF.Max(0.001f, (baseFront - bladeStep) / MathF.Max(cosScale, 0.70f));
    }

    internal static float Wrap01(float v) => v - MathF.Floor(v);

    internal static float WavePhaseA(float xNorm, float t) =>
        Wrap01(t / SwellPeriod - (1.0f - xNorm) * ObliqueK);

    internal static float WavePhaseB(float xNorm, float t) =>
        Wrap01(t / SwellPeriod + 0.50f - (1.0f - xNorm) * 0.44f + 0.08f * MathF.Sin(xNorm * 7.5f));

    /// <summary>
    /// Precomputed per-frame trigonometric parameters for the rotating dual-sided Fresnel lighthouse beam
    /// so <see cref="EvaluateLighthouseBeamWarmth(float, float, in LighthouseBeamFrameParams)"/> avoids
    /// recomputing <c>Sin</c>/<c>Cos</c>/<c>SmoothStep</c> ~145x per frame.
    /// </summary>
    internal readonly struct LighthouseBeamFrameParams
    {
        public readonly float SideVis;
        public readonly float DirSign;
        public readonly float ReachRate;
        public readonly float ReachRateSec;
        public readonly float CoreScatterGain;
        public readonly bool HasSideBeam;

        public LighthouseBeamFrameParams(float t)
        {
            float theta = t * (MathF.Tau / LighthousePeriod);
            (float sx, float cz) = MathF.SinCos(theta);
            float absSx = MathF.Abs(sx);
            SideVis = Godot.Mathf.SmoothStep(0.10f, 0.52f, absSx);
            HasSideBeam = SideVis > 0.004f;
            DirSign = sx >= 0.0f ? 1.0f : -1.0f;
            ReachRate = 1.24f / MathF.Max(absSx, 0.36f);
            ReachRateSec = ReachRate * 1.12f;
            float facingFlare = Godot.Mathf.SmoothStep(-0.18f, 0.96f, MathF.Abs(cz));
            CoreScatterGain = (0.42f + 0.58f * facingFlare) * 0.85f;
        }
    }

    /// <summary>
    /// Evaluates subtle warm tungsten illumination [0..1] inside the rotating dual-sided Fresnel
    /// lighthouse beam cone (<c>LighthousePeriod = 7.5s</c>, <c>LighthousePos = (0.2907, 0.1120)</c>)
    /// matching <c>sample_realism_corridor()</c> in GLSL so rain streaks catch the sweeping beam.
    /// </summary>
    internal static float EvaluateLighthouseBeamWarmth(float ux, float uy, float t) =>
        EvaluateLighthouseBeamWarmth(ux, uy, new LighthouseBeamFrameParams(t));

    /// <summary>
    /// Mathematically identical overload reusing hoisted <see cref="LighthouseBeamFrameParams"/>.
    /// </summary>
    internal static float EvaluateLighthouseBeamWarmth(float ux, float uy, in LighthouseBeamFrameParams bp)
    {
        if (uy >= ShelfY + 0.015f)
            return 0.0f;

        float dx = (ux - LighthousePos.X) * 2.133333f;
        float dy = uy - LighthousePos.Y;

        float beam = 0.0f;
        if (bp.HasSideBeam)
        {
            const float tiltY = 0.082f;
            const float invLen = 0.996655f; // 1 / sqrt(1 + 0.082^2)
            float dirSign = bp.DirSign;
            float sideVis = bp.SideVis;

            // Primary forward Fresnel lobe
            float alongP = (dx * dirSign + dy * tiltY) * invLen;
            if (alongP > 0.010f)
            {
                float perpP = MathF.Abs((-dx * tiltY + dy * dirSign) * invLen);
                float coneW = 0.018f + alongP * 0.182f;
                float wu = perpP / coneW;
                float prof = MathF.Exp(-(wu * wu) * 1.38f);
                float reach = MathF.Exp(-alongP * bp.ReachRate) * FastSmoothStep(0.010f, 0.050f, alongP);
                beam = MathF.Max(beam, prof * reach * sideVis);
            }

            // Opposed 180-degree secondary dual-sided Fresnel lobe
            float alongS = (-dx * dirSign + dy * tiltY) * invLen;
            if (alongS > 0.010f)
            {
                float perpS = MathF.Abs((dx * tiltY + dy * dirSign) * invLen);
                float coneW = 0.018f + alongS * 0.182f;
                float wu = perpS / coneW;
                float prof = MathF.Exp(-(wu * wu) * 1.42f);
                float reach = MathF.Exp(-alongS * bp.ReachRateSec) * FastSmoothStep(0.010f, 0.050f, alongS);
                beam = MathF.Max(beam, prof * reach * sideVis * 0.64f);
            }
        }

        // Soft warm tungsten scatter directly around the glass lantern room
        float r2 = dx * dx + dy * dy;
        if (r2 < 0.052f)
        {
            float r = MathF.Sqrt(r2);
            float coreScatter = MathF.Exp(-r * 13.0f) * bp.CoreScatterGain;
            beam = MathF.Max(beam, coreScatter);
        }

        float aboveShelf = 1.0f - FastSmoothStep(ShelfY - 0.025f, ShelfY + 0.015f, uy);
        float res = beam * aboveShelf;
        return res <= 0f ? 0f : (res >= 1f ? 1f : res);
    }

    private static float FastSmoothStep(float edge0, float edge1, float x)
    {
        float t = (x - edge0) / (edge1 - edge0);
        if (t <= 0f)
            return 0f;
        if (t >= 1f)
            return 1f;
        return t * t * (3.0f - 2.0f * t);
    }

    internal static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, a <= 0f ? 0f : (a >= 1f ? 1f : a));

    internal static float HashUnit(int n)
    {
        float v = MathF.Sin(n * 12.9898f + 78.233f) * 43758.5453f;
        return v - MathF.Floor(v);
    }

    // Fast uniform xxHash32-style integer 2D lattice hash (ZERO MathF.Sin / MathF.Floor!)
    private static float Hash2D(int ix, int iy, int seed)
    {
        unchecked
        {
            uint h = (uint)ix * 374761393u + (uint)iy * 668265263u + (uint)seed * 1442695041u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0x00FFFFFFu) * (1.0f / 16777216.0f);
        }
    }

    private static float ValueNoise2D(float x, float y, int seed)
    {
        int ix = (int)x;
        if (x < ix)
            ix--;
        int iy = (int)y;
        if (y < iy)
            iy--;
        float fx = x - ix;
        float fy = y - iy;
        float ux = fx * fx * (3.0f - 2.0f * fx);
        float uy = fy * fy * (3.0f - 2.0f * fy);
        float a = Hash2D(ix, iy, seed);
        float b = Hash2D(ix + 1, iy, seed);
        float c = Hash2D(ix, iy + 1, seed);
        float d = Hash2D(ix + 1, iy + 1, seed);
        float ab = a + (b - a) * ux;
        float cd = c + (d - c) * ux;
        return ab + (cd - ab) * uy;
    }

    internal static void EnsureProceduralTextures()
    {
        _ = GetSoftMistTexture();
        _ = GetSprayPlumeTexture();
    }

    private static byte ToChannelByte(float value)
    {
        if (value <= 0f)
            return 0;
        if (value >= 1f)
            return 255;
        return (byte)(int)(value * 255f + 0.5f);
    }

    internal static ImageTexture GetSoftMistTexture()
    {
        if (_softMistTex != null && GodotObject.IsInstanceValid(_softMistTex))
            return _softMistTex;

        // 4-way quadrant symmetry over 96x96 -> 4x fewer Sqrt/Exp evaluations, 100% bit-identical soft Gaussian mist!
        const int sz = 96;
        const int halfSz = sz / 2;
        byte[] bytes = new byte[sz * sz * 4];
        const float half = (sz - 1) * 0.5f;
        const float invHalf = 1.0f / half;

        for (int y = 0; y < halfSz; y++)
        {
            float dy = (y - half) * invHalf;
            float dy2 = dy * dy;
            int rowTop = y * sz * 4;
            int rowBot = (sz - 1 - y) * sz * 4;

            for (int x = 0; x < halfSz; x++)
            {
                float dx = (x - half) * invHalf;
                float r2 = dx * dx + dy2;
                byte ab = 0;
                if (r2 < 1.0f)
                {
                    float r = MathF.Sqrt(r2);
                    float edge = 1.0f - r;
                    float smooth = edge * edge * (3.0f - 2.0f * edge);
                    ab = ToChannelByte(smooth * smooth * MathF.Exp(-r2 * 0.85f));
                }

                int offL = x * 4;
                int offR = (sz - 1 - x) * 4;
                int p0 = rowTop + offL;
                int p1 = rowTop + offR;
                int p2 = rowBot + offL;
                int p3 = rowBot + offR;
                bytes[p0] = 255; bytes[p0 + 1] = 255; bytes[p0 + 2] = 255; bytes[p0 + 3] = ab;
                bytes[p1] = 255; bytes[p1 + 1] = 255; bytes[p1 + 2] = 255; bytes[p1 + 3] = ab;
                bytes[p2] = 255; bytes[p2 + 1] = 255; bytes[p2 + 2] = 255; bytes[p2 + 3] = ab;
                bytes[p3] = 255; bytes[p3 + 1] = 255; bytes[p3 + 2] = 255; bytes[p3 + 3] = ab;
            }
        }

        using Image img = Image.CreateFromData(sz, sz, false, Image.Format.Rgba8, bytes);
        _softMistTex = ImageTexture.CreateFromImage(img);
        _softMistTexRid = _softMistTex.GetRid();
        return _softMistTex;
    }

    internal static Rid GetSoftMistTextureRid()
    {
        if (_softMistTex == null || !GodotObject.IsInstanceValid(_softMistTex) || !_softMistTexRid.IsValid)
            _ = GetSoftMistTexture();
        return _softMistTexRid;
    }

    internal static ImageTexture GetSprayPlumeTexture()
    {
        if (_sprayPlumeTex != null && GodotObject.IsInstanceValid(_sprayPlumeTex))
            return _sprayPlumeTex;

        // Sharp 128x128 organic rotated 4-octave fBM + 2-octave domain warp + shredded vertical filaments.
        // Uses fast integer lattice hashing (0 MathF.Sin calls, down from ~379,520!) + cached across all fights.
        const int sz = 128;
        byte[] bytes = new byte[sz * sz * 4];
        int p = 0;
        const float half = (sz - 1) * 0.5f;
        const float invHalf = 1.0f / half;
        const float invSzM1 = 1.0f / (sz - 1);

        // Exact 3-4-5 orthogonal rotation matrix eliminates axis-aligned value-noise grid banding
        const float rotC = 0.8f;
        const float rotS = 0.6f;

        for (int y = 0; y < sz; y++)
        {
            float dy = (y - half) * invHalf;
            float dy2 = dy * dy;
            float ny = y * invSzM1;
            float nyWarpA = ny * 3.6f + 4.2f;
            float nyWarpB = ny * 6.8f + 2.5f;
            float dyShade = dy * 0.025f;

            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) * invHalf;
                float r2 = dx * dx + dy2;
                if (r2 >= 0.9216f) // r >= 0.96 hard zero cutoff
                {
                    bytes[p++] = 255;
                    bytes[p++] = 255;
                    bytes[p++] = 255;
                    bytes[p++] = 0;
                    continue;
                }

                float r = MathF.Sqrt(r2);
                float nx = x * invSzM1;

                // 2-octave organic domain warp breaks circular contour into ragged documentary spray
                float warpA = ValueNoise2D(nx * 3.6f + 1.7f, nyWarpA, 13) - 0.5f;
                float warpB = ValueNoise2D(nx * 7.4f + 6.1f, nyWarpB, 19) - 0.5f;
                float wx = nx + warpA * 0.16f + warpB * 0.07f;
                float wy = ny + warpB * 0.14f - warpA * 0.06f;

                float rWarped = r + (warpA * 0.36f + warpB * 0.20f) * (r > 0.18f ? r : 0.18f);
                if (rWarped < 0f) rWarped = 0f;
                else if (rWarped > 1f) rWarped = 1f;
                float edge = 1.0f - rWarped;
                float radialEnv = edge * edge * (3.0f - 2.0f * edge);
                // Hard outer safety feather strictly to 0.0 at r = 0.96 (zero square border clipping!)
                float borderFade = 1.0f - FastSmoothStep(0.66f, 0.96f, r);

                // 4-octave rotated value noise (fBM)
                float ox = wx * 4.0f + 2.1f;
                float oy = wy * 4.0f + 0.9f;
                float n1 = ValueNoise2D(ox, oy, 29);

                float rx2 = (ox * rotC - oy * rotS) * 2.05f + 5.4f;
                float ry2 = (ox * rotS + oy * rotC) * 2.05f + 3.3f;
                float n2 = ValueNoise2D(rx2, ry2, 53);

                float rx3 = (rx2 * rotC - ry2 * rotS) * 2.04f + 0.8f;
                float ry3 = (rx2 * rotS + ry2 * rotC) * 2.04f + 7.6f;
                float n3 = ValueNoise2D(rx3, ry3, 89);

                float rx4 = (rx3 * rotC - ry3 * rotS) * 2.02f + 4.3f;
                float ry4 = (rx3 * rotS + ry3 * rotC) * 2.02f + 1.9f;
                float n4 = ValueNoise2D(rx4, ry4, 113);

                float fbm = n1 * 0.44f + n2 * 0.28f + n3 * 0.17f + n4 * 0.11f;

                // Shredded vertical/anisotropic filament breakup (crisp torn spray tendrils, zero cotton balls!)
                float filCoarse = ValueNoise2D(wx * 12.2f + 3.1f, wy * 3.8f + 1.4f, 131);
                float filFine = ValueNoise2D(wx * 24.5f + 8.7f, wy * 7.2f + 5.2f, 173);
                float filRaw = filCoarse * 0.62f + filFine * 0.38f;
                float filamentMask = 0.22f + 0.78f * FastSmoothStep(0.20f, 0.82f, filRaw);

                float frothMask = 0.18f + 0.82f * FastSmoothStep(0.24f, 0.80f, fbm);
                // Lower solid radial core (~0.28f) lets ragged rotated fBM + filaments dominate the plume body
                float alpha = radialEnv * radialEnv * 0.28f + radialEnv * frothMask * filamentMask * 0.82f;
                alpha *= borderFade * MathF.Exp(-r2 * 0.50f);

                // Subtle sky-lit top bias + frothy micro-relief without flat cartoonish shading
                float shade = 0.86f + 0.12f * fbm + 0.03f * filFine - dyShade;
                if (shade < 0.80f) shade = 0.80f;
                else if (shade > 1.0f) shade = 1.0f;
                byte shadeByte = ToChannelByte(shade);
                bytes[p++] = shadeByte;
                bytes[p++] = shadeByte;
                bytes[p++] = ToChannelByte(shade * 1.012f);
                bytes[p++] = ToChannelByte(alpha);
            }
        }

        using Image img = Image.CreateFromData(sz, sz, false, Image.Format.Rgba8, bytes);
        _sprayPlumeTex = ImageTexture.CreateFromImage(img);
        _sprayPlumeTexRid = _sprayPlumeTex.GetRid();
        return _sprayPlumeTex;
    }

    internal static Rid GetSprayPlumeTextureRid()
    {
        if (_sprayPlumeTex == null || !GodotObject.IsInstanceValid(_sprayPlumeTex) || !_sprayPlumeTexRid.IsValid)
            _ = GetSprayPlumeTexture();
        return _sprayPlumeTexRid;
    }

    /// <summary>
    /// Zero-allocation reusable rotated textured-quad batcher backed by
    /// <see cref="RenderingServer.CanvasItemAddTriangleArray"/>. UVs and quad indices are populated once
    /// at construction so each rotated puff costs only 4 vertex writes + 4 color writes and ZERO
    /// <c>DrawSetTransform</c> state breaks!
    /// </summary>
    internal sealed class PuffQuadBatch
    {
        private readonly Vector2[] _pts;
        private readonly Vector2[] _uvs;
        private readonly Color[] _cols;
        private readonly int[] _indices;
        private readonly int _maxQuads;
        private int _quadCount;

        public PuffQuadBatch(int maxQuads = 128)
        {
            _maxQuads = Math.Max(8, maxQuads);
            _pts = new Vector2[_maxQuads * 4];
            _uvs = new Vector2[_maxQuads * 4];
            _cols = new Color[_maxQuads * 4];
            _indices = new int[_maxQuads * 6];
            for (int i = 0; i < _maxQuads; i++)
            {
                int vb = i * 4;
                _uvs[vb] = new Vector2(0f, 0f);
                _uvs[vb + 1] = new Vector2(1f, 0f);
                _uvs[vb + 2] = new Vector2(1f, 1f);
                _uvs[vb + 3] = new Vector2(0f, 1f);

                int ib = i * 6;
                _indices[ib] = vb;
                _indices[ib + 1] = vb + 1;
                _indices[ib + 2] = vb + 2;
                _indices[ib + 3] = vb;
                _indices[ib + 4] = vb + 2;
                _indices[ib + 5] = vb + 3;
            }
        }

        public bool HasPending => _quadCount > 0;

        public void Clear() => _quadCount = 0;

        public void Add(Rid canvasRid, Rid texRid, Vector2 center, float rx, float ry, float rotRad, Color color)
        {
            if (color.A <= 0.004f || rx < 0.5f || ry < 0.5f)
                return;

            if (_quadCount >= _maxQuads)
                Flush(canvasRid, texRid);

            float axX, axY, ayX, ayY;
            if (rotRad == 0f)
            {
                axX = rx;
                axY = 0f;
                ayX = 0f;
                ayY = ry;
            }
            else
            {
                (float sinR, float cosR) = MathF.SinCos(rotRad);
                axX = cosR * rx;
                axY = sinR * rx;
                ayX = -sinR * ry;
                ayY = cosR * ry;
            }

            float cx = center.X;
            float cy = center.Y;
            int vb = _quadCount * 4;
            _pts[vb] = new Vector2(cx - axX - ayX, cy - axY - ayY);
            _pts[vb + 1] = new Vector2(cx + axX - ayX, cy + axY - ayY);
            _pts[vb + 2] = new Vector2(cx + axX + ayX, cy + axY + ayY);
            _pts[vb + 3] = new Vector2(cx - axX + ayX, cy - axY + ayY);
            _cols[vb] = color;
            _cols[vb + 1] = color;
            _cols[vb + 2] = color;
            _cols[vb + 3] = color;
            _quadCount++;
        }

        public void Flush(Rid canvasRid, Rid texRid)
        {
            if (_quadCount > 0 && canvasRid.IsValid && texRid.IsValid)
            {
                RenderingServer.CanvasItemAddTriangleArray(
                    canvasRid,
                    _indices.AsSpan(0, _quadCount * 6),
                    _pts.AsSpan(0, _quadCount * 4),
                    _cols.AsSpan(0, _quadCount * 4),
                    _uvs.AsSpan(0, _quadCount * 4),
                    ReadOnlySpan<int>.Empty,
                    ReadOnlySpan<float>.Empty,
                    texRid,
                    -1);
            }

            _quadCount = 0;
        }
    }

    /// <summary>
    /// Zero-allocation reusable untextured triangle batcher backed by
    /// <see cref="RenderingServer.CanvasItemAddTriangleArray"/> for quads, discs, octagons, 4-point stars,
    /// quad strips, and energy-conserving AA-feathered elliptical arcs / tapered polyline ribbons.
    /// Shared across Worlds 5 &amp; 7 stage and creature prop renderers in strict painter's order.
    /// </summary>
    internal sealed class CanvasTriBatch
    {
        private readonly Vector2[] _pts;
        private readonly Color[] _cols;
        private readonly int[] _indices;
        private Vector2[] _normScratch = new Vector2[128];
        private readonly int _maxVerts;
        private readonly int _maxIndices;
        private int _vertCount;
        private int _idxCount;

        public CanvasTriBatch(int maxVerts = 4096, int maxIndices = 18432)
        {
            _maxVerts = Math.Max(64, maxVerts);
            _maxIndices = Math.Max(192, maxIndices);
            _pts = new Vector2[_maxVerts];
            _cols = new Color[_maxVerts];
            _indices = new int[_maxIndices];
        }

        public void Clear()
        {
            _vertCount = 0;
            _idxCount = 0;
        }

        private void EnsureCapacity(Rid canvasRid, int needVerts, int needIndices)
        {
            if (_vertCount + needVerts > _maxVerts || _idxCount + needIndices > _maxIndices)
                Flush(canvasRid);
        }

        public void Flush(Rid canvasRid)
        {
            if (_idxCount >= 3 && _vertCount >= 3 && canvasRid.IsValid)
            {
                RenderingServer.CanvasItemAddTriangleArray(
                    canvasRid,
                    _indices.AsSpan(0, _idxCount),
                    _pts.AsSpan(0, _vertCount),
                    _cols.AsSpan(0, _vertCount),
                    ReadOnlySpan<Vector2>.Empty,
                    ReadOnlySpan<int>.Empty,
                    ReadOnlySpan<float>.Empty,
                    default,
                    -1);
            }

            _vertCount = 0;
            _idxCount = 0;
        }

        public void AddTriangle(Rid canvasRid, Vector2 p0, Vector2 p1, Vector2 p2, Color color)
        {
            if (color.A <= 0.002f)
                return;

            EnsureCapacity(canvasRid, 3, 3);
            int vb = _vertCount;
            _pts[vb] = p0;
            _pts[vb + 1] = p1;
            _pts[vb + 2] = p2;
            _cols[vb] = color;
            _cols[vb + 1] = color;
            _cols[vb + 2] = color;
            _vertCount = vb + 3;

            int ib = _idxCount;
            _indices[ib] = vb;
            _indices[ib + 1] = vb + 1;
            _indices[ib + 2] = vb + 2;
            _idxCount = ib + 3;
        }

        public void AddQuad(Rid canvasRid, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Color color)
        {
            if (color.A <= 0.002f)
                return;

            EnsureCapacity(canvasRid, 4, 6);
            int vb = _vertCount;
            _pts[vb] = p0;
            _pts[vb + 1] = p1;
            _pts[vb + 2] = p2;
            _pts[vb + 3] = p3;
            _cols[vb] = color;
            _cols[vb + 1] = color;
            _cols[vb + 2] = color;
            _cols[vb + 3] = color;
            _vertCount = vb + 4;

            int ib = _idxCount;
            _indices[ib] = vb;
            _indices[ib + 1] = vb + 1;
            _indices[ib + 2] = vb + 2;
            _indices[ib + 3] = vb;
            _indices[ib + 4] = vb + 2;
            _indices[ib + 5] = vb + 3;
            _idxCount = ib + 6;
        }

        public void AddQuadColors(
            Rid canvasRid,
            Vector2 p0,
            Vector2 p1,
            Vector2 p2,
            Vector2 p3,
            Color c0,
            Color c1,
            Color c2,
            Color c3)
        {
            if (c0.A <= 0.002f && c1.A <= 0.002f && c2.A <= 0.002f && c3.A <= 0.002f)
                return;

            EnsureCapacity(canvasRid, 4, 6);
            int vb = _vertCount;
            _pts[vb] = p0;
            _pts[vb + 1] = p1;
            _pts[vb + 2] = p2;
            _pts[vb + 3] = p3;
            _cols[vb] = c0;
            _cols[vb + 1] = c1;
            _cols[vb + 2] = c2;
            _cols[vb + 3] = c3;
            _vertCount = vb + 4;

            int ib = _idxCount;
            _indices[ib] = vb;
            _indices[ib + 1] = vb + 1;
            _indices[ib + 2] = vb + 2;
            _indices[ib + 3] = vb;
            _indices[ib + 4] = vb + 2;
            _indices[ib + 5] = vb + 3;
            _idxCount = ib + 6;
        }

        public void AddPolygon(Rid canvasRid, ReadOnlySpan<Vector2> pts, int count, Color color)
        {
            if (count < 3 || color.A <= 0.002f)
                return;

            int maxVerts = Math.Min(_maxVerts, (_maxIndices / 3) + 2);
            int n = Math.Min(count, maxVerts);
            EnsureCapacity(canvasRid, n, (n - 2) * 3);
            int vb = _vertCount;
            for (int i = 0; i < n; i++)
            {
                _pts[vb + i] = pts[i];
                _cols[vb + i] = color;
            }
            _vertCount = vb + n;

            int ib = _idxCount;
            for (int i = 1; i < n - 1; i++)
            {
                _indices[ib++] = vb;
                _indices[ib++] = vb + i;
                _indices[ib++] = vb + i + 1;
            }
            _idxCount = ib;
        }

        public void AddPolygonFan(Rid canvasRid, Vector2 center, ReadOnlySpan<Vector2> ringPts, int uniqueRingCount, Color color)
        {
            if (uniqueRingCount < 3 || color.A <= 0.002f)
                return;

            int maxSegs = Math.Min(_maxVerts - 1, _maxIndices / 3);
            int segs = Math.Min(uniqueRingCount, maxSegs);
            EnsureCapacity(canvasRid, segs + 1, segs * 3);
            int vb = _vertCount;
            _pts[vb] = center;
            _cols[vb] = color;
            for (int i = 0; i < segs; i++)
            {
                _pts[vb + 1 + i] = ringPts[i];
                _cols[vb + 1 + i] = color;
            }
            _vertCount = vb + segs + 1;

            int ib = _idxCount;
            for (int i = 0; i < segs; i++)
            {
                _indices[ib++] = vb;
                _indices[ib++] = vb + 1 + i;
                _indices[ib++] = vb + 1 + (i + 1 < segs ? i + 1 : 0);
            }
            _idxCount = ib;
        }

        public void AddEllipseFilled(Rid canvasRid, Vector2 center, float rx, float ry, Color color, int segments)
        {
            if (rx < 1f || ry < 1f || color.A <= 0.002f)
                return;

            int maxSegs = Math.Min(_maxVerts - 1, _maxIndices / 3);
            int segs = Math.Min(segments, maxSegs);
            if (segs < 4)
                return;

            EnsureCapacity(canvasRid, segs + 1, segs * 3);
            int vb = _vertCount;
            _pts[vb] = center;
            _cols[vb] = color;

            (float stepS, float stepC) = MathF.SinCos(MathF.Tau / segs);
            float cosA = 1f;
            float sinA = 0f;
            float cx = center.X;
            float cy = center.Y;
            for (int i = 0; i < segs; i++)
            {
                _pts[vb + 1 + i] = new Vector2(cx + cosA * rx, cy + sinA * ry);
                _cols[vb + 1 + i] = color;
                float nCos = cosA * stepC - sinA * stepS;
                sinA = cosA * stepS + sinA * stepC;
                cosA = nCos;
            }
            _vertCount = vb + segs + 1;

            int ib = _idxCount;
            for (int i = 0; i < segs; i++)
            {
                _indices[ib++] = vb;
                _indices[ib++] = vb + 1 + i;
                _indices[ib++] = vb + 1 + (i + 1 < segs ? i + 1 : 0);
            }
            _idxCount = ib;
        }

        public void AddFourPointStar(Rid canvasRid, Vector2 center, float radius, float rotation, Color color)
        {
            if (radius < 1f || color.A <= 0.004f)
                return;

            (float sinR, float cosR) = MathF.SinCos(rotation);
            float xrX = cosR * radius;
            float xrY = sinR * radius;
            float yrX = -sinR * radius;
            float yrY = cosR * radius;
            float sw = radius * 0.28f;
            float xwX = cosR * sw;
            float xwY = sinR * sw;
            float ywX = -sinR * sw;
            float ywY = cosR * sw;

            float cx = center.X;
            float cy = center.Y;
            EnsureCapacity(canvasRid, 8, 12);
            int vb = _vertCount;
            _pts[vb] = new Vector2(cx + xrX, cy + xrY);
            _pts[vb + 1] = new Vector2(cx + ywX, cy + ywY);
            _pts[vb + 2] = new Vector2(cx - xrX, cy - xrY);
            _pts[vb + 3] = new Vector2(cx - ywX, cy - ywY);
            _pts[vb + 4] = new Vector2(cx + yrX, cy + yrY);
            _pts[vb + 5] = new Vector2(cx - xwX, cy - xwY);
            _pts[vb + 6] = new Vector2(cx - yrX, cy - yrY);
            _pts[vb + 7] = new Vector2(cx + xwX, cy + xwY);
            for (int k = 0; k < 8; k++)
                _cols[vb + k] = color;
            _vertCount = vb + 8;

            int ib = _idxCount;
            _indices[ib] = vb;
            _indices[ib + 1] = vb + 1;
            _indices[ib + 2] = vb + 2;
            _indices[ib + 3] = vb;
            _indices[ib + 4] = vb + 2;
            _indices[ib + 5] = vb + 3;
            _indices[ib + 6] = vb + 4;
            _indices[ib + 7] = vb + 5;
            _indices[ib + 8] = vb + 6;
            _indices[ib + 9] = vb + 4;
            _indices[ib + 10] = vb + 6;
            _indices[ib + 11] = vb + 7;
            _idxCount = ib + 12;
        }

        public void AddDisc(Rid canvasRid, Vector2 center, float radius, Color color, int segments = 0)
        {
            if (radius <= 0.20f || color.A <= 0.002f)
                return;

            int segs = segments > 0
                ? segments
                : (radius <= 2.5f ? 8 : (radius <= 7.5f ? 12 : (radius <= 20f ? 18 : (radius <= 60f ? 28 : 40))));
            int maxSegs = Math.Min(_maxVerts - 1, _maxIndices / 3);
            if (segs > maxSegs)
                segs = maxSegs;
            if (segs < 4)
                return;

            EnsureCapacity(canvasRid, segs + 1, segs * 3);
            int vb = _vertCount;
            _pts[vb] = center;
            _cols[vb] = color;

            (float stepS, float stepC) = MathF.SinCos(MathF.Tau / segs);
            float rx = radius;
            float ry = 0f;
            float cx = center.X;
            float cy = center.Y;
            for (int i = 0; i < segs; i++)
            {
                _pts[vb + 1 + i] = new Vector2(cx + rx, cy + ry);
                _cols[vb + 1 + i] = color;
                float nx = rx * stepC - ry * stepS;
                ry = rx * stepS + ry * stepC;
                rx = nx;
            }
            _vertCount = vb + segs + 1;

            int ib = _idxCount;
            for (int i = 0; i < segs; i++)
            {
                _indices[ib++] = vb;
                _indices[ib++] = vb + 1 + i;
                _indices[ib++] = vb + 1 + (i + 1 < segs ? i + 1 : 0);
            }
            _idxCount = ib;
        }

        public void AddOctagon(Rid canvasRid, Vector2 center, float rx, float ry, float rotRad, Color color)
        {
            if (rx < 5.0f || ry < 2.0f || color.A <= 0.002f)
                return;

            const int segs = 8;
            EnsureCapacity(canvasRid, segs + 1, segs * 3);
            int vb = _vertCount;
            _pts[vb] = center;
            _cols[vb] = color;

            (float stepS, float stepC) = MathF.SinCos(MathF.Tau / segs);
            (float sinA, float cosA) = MathF.SinCos(rotRad);
            float cx = center.X;
            float cy = center.Y;
            for (int i = 0; i < segs; i++)
            {
                _pts[vb + 1 + i] = new Vector2(cx + cosA * rx, cy + sinA * ry);
                _cols[vb + 1 + i] = color;
                float nCos = cosA * stepC - sinA * stepS;
                sinA = cosA * stepS + sinA * stepC;
                cosA = nCos;
            }
            _vertCount = vb + segs + 1;

            int ib = _idxCount;
            for (int i = 0; i < segs; i++)
            {
                _indices[ib++] = vb;
                _indices[ib++] = vb + 1 + i;
                _indices[ib++] = vb + 1 + (i + 1 < segs ? i + 1 : 0);
            }
            _idxCount = ib;
        }

        public void AddQuadStrip(Rid canvasRid, ReadOnlySpan<Vector2> outerPts, ReadOnlySpan<Vector2> innerPts, int segments, Color color)
        {
            if (segments < 1 || color.A <= 0.002f)
                return;

            int maxSegs = Math.Min((_maxVerts / 2) - 1, _maxIndices / 6);
            int start = 0;
            while (start < segments)
            {
                int chunk = Math.Min(segments - start, maxSegs);
                int rings = chunk + 1;
                EnsureCapacity(canvasRid, rings * 2, chunk * 6);
                int vb = _vertCount;
                for (int i = 0; i < rings; i++)
                {
                    int v = vb + i * 2;
                    _pts[v] = outerPts[start + i];
                    _pts[v + 1] = innerPts[start + i];
                    _cols[v] = color;
                    _cols[v + 1] = color;
                }
                _vertCount = vb + rings * 2;

                int ib = _idxCount;
                for (int i = 0; i < chunk; i++)
                {
                    int v0 = vb + i * 2;
                    int v1 = v0 + 2;
                    _indices[ib++] = v0;
                    _indices[ib++] = v1;
                    _indices[ib++] = v1 + 1;
                    _indices[ib++] = v0;
                    _indices[ib++] = v1 + 1;
                    _indices[ib++] = v0 + 1;
                }
                _idxCount = ib;
                start += chunk;
            }
        }

        public void AddFeatheredSegment(Rid canvasRid, Vector2 p0, Vector2 p1, float width, Color color)
        {
            if (width <= 0.05f || color.A <= 0.002f)
                return;

            float dx = p1.X - p0.X;
            float dy = p1.Y - p0.Y;
            float lenSq = dx * dx + dy * dy;
            if (lenSq < 1e-6f)
                return;

            float invLen = 1.0f / MathF.Sqrt(lenSq);
            float nx = -dy * invLen;
            float ny = dx * invLen;

            const float feather = 0.78f;
            float coreHalf;
            float peakA;
            if (width >= feather)
            {
                coreHalf = (width - feather) * 0.5f;
                peakA = color.A;
            }
            else
            {
                coreHalf = 0f;
                peakA = color.A * (width / feather);
            }

            float outerOff = coreHalf + feather;
            Color zeroCol = new(color.R, color.G, color.B, 0f);
            Color coreCol = new(color.R, color.G, color.B, peakA);

            EnsureCapacity(canvasRid, 8, 18);
            int vb = _vertCount;
            _pts[vb] = new Vector2(p0.X - nx * outerOff, p0.Y - ny * outerOff);
            _pts[vb + 1] = new Vector2(p0.X - nx * coreHalf, p0.Y - ny * coreHalf);
            _pts[vb + 2] = new Vector2(p0.X + nx * coreHalf, p0.Y + ny * coreHalf);
            _pts[vb + 3] = new Vector2(p0.X + nx * outerOff, p0.Y + ny * outerOff);
            _pts[vb + 4] = new Vector2(p1.X - nx * outerOff, p1.Y - ny * outerOff);
            _pts[vb + 5] = new Vector2(p1.X - nx * coreHalf, p1.Y - ny * coreHalf);
            _pts[vb + 6] = new Vector2(p1.X + nx * coreHalf, p1.Y + ny * coreHalf);
            _pts[vb + 7] = new Vector2(p1.X + nx * outerOff, p1.Y + ny * outerOff);

            _cols[vb] = zeroCol;
            _cols[vb + 1] = coreCol;
            _cols[vb + 2] = coreCol;
            _cols[vb + 3] = zeroCol;
            _cols[vb + 4] = zeroCol;
            _cols[vb + 5] = coreCol;
            _cols[vb + 6] = coreCol;
            _cols[vb + 7] = zeroCol;
            _vertCount = vb + 8;

            EmitFeatheredQuadBand(vb, vb + 4);
        }

        public void AddFeatheredEllipticalArc(
            Rid canvasRid,
            Vector2 center,
            float radius,
            float squashY,
            float startAng,
            float endAng,
            int segments,
            Color color,
            float strokeW)
        {
            if (segments < 2 || radius <= 0.5f || squashY <= 0.01f || strokeW <= 0.05f || color.A <= 0.002f)
                return;

            int maxSegs = Math.Min((_maxVerts / 4) - 1, _maxIndices / 18);
            int segs = Math.Min(segments, maxSegs);
            int rings = segs + 1;
            EnsureCapacity(canvasRid, rings * 4, segs * 18);

            const float feather = 0.78f;
            float hw = strokeW * 0.5f;
            float cx = center.X;
            float cy = center.Y;
            float span = endAng - startAng;
            float stepAng = span / segs;
            (float stepS, float stepC) = MathF.SinCos(stepAng);
            (float sa, float ca) = MathF.SinCos(startAng);
            Color zeroCol = new(color.R, color.G, color.B, 0f);

            int vb = _vertCount;
            for (int i = 0; i < rings; i++)
            {
                float px = cx + ca * radius;
                float py = cy + sa * radius * squashY;

                float nx = ca * squashY;
                float ny = sa;
                float nLen = MathF.Sqrt(nx * nx + ny * ny);
                float invN = nLen > 1e-5f ? 1.0f / nLen : 1.0f;
                nx *= invN;
                ny *= invN;

                // Match anisotropic vertical stroke foreshortening of DrawSetTransform(scale=(1, squashY)) + DrawArc
                float radX = ca * hw;
                float radY = sa * hw * squashY;
                float thick = 2.0f * MathF.Abs(radX * nx + radY * ny);
                float coreHalf;
                float peakA;
                if (thick >= feather)
                {
                    coreHalf = (thick - feather) * 0.5f;
                    peakA = color.A;
                }
                else
                {
                    coreHalf = 0f;
                    peakA = color.A * (thick / feather);
                }

                float outerOff = coreHalf + feather;
                Color coreCol = new(color.R, color.G, color.B, peakA);

                int rBase = vb + i * 4;
                _pts[rBase] = new Vector2(px - nx * outerOff, py - ny * outerOff);
                _pts[rBase + 1] = new Vector2(px - nx * coreHalf, py - ny * coreHalf);
                _pts[rBase + 2] = new Vector2(px + nx * coreHalf, py + ny * coreHalf);
                _pts[rBase + 3] = new Vector2(px + nx * outerOff, py + ny * outerOff);
                _cols[rBase] = zeroCol;
                _cols[rBase + 1] = coreCol;
                _cols[rBase + 2] = coreCol;
                _cols[rBase + 3] = zeroCol;

                float nCa = ca * stepC - sa * stepS;
                sa = ca * stepS + sa * stepC;
                ca = nCa;
            }
            _vertCount = vb + rings * 4;

            for (int i = 0; i < segs; i++)
                EmitFeatheredQuadBand(vb + i * 4, vb + (i + 1) * 4);
        }

        public static void ComputePolylineNormals(ReadOnlySpan<Vector2> pts, Span<Vector2> normals, int count)
        {
            if (count < 2)
                return;

            Vector2 lastNormal = Vector2.Up;
            for (int k = 0; k < count; k++)
            {
                float tx = 0f;
                float ty = 0f;
                if (k > 0)
                {
                    float dx = pts[k].X - pts[k - 1].X;
                    float dy = pts[k].Y - pts[k - 1].Y;
                    float lSq = dx * dx + dy * dy;
                    if (lSq > 1e-8f)
                    {
                        float inv = 1.0f / MathF.Sqrt(lSq);
                        tx += dx * inv;
                        ty += dy * inv;
                    }
                }
                if (k + 1 < count)
                {
                    float dx = pts[k + 1].X - pts[k].X;
                    float dy = pts[k + 1].Y - pts[k].Y;
                    float lSq = dx * dx + dy * dy;
                    if (lSq > 1e-8f)
                    {
                        float inv = 1.0f / MathF.Sqrt(lSq);
                        tx += dx * inv;
                        ty += dy * inv;
                    }
                }

                float tSq = tx * tx + ty * ty;
                if (tSq > 1e-8f)
                {
                    float invT = 1.0f / MathF.Sqrt(tSq);
                    lastNormal = new Vector2(-ty * invT, tx * invT);
                }

                normals[k] = lastNormal;
            }
        }

        public void AddFeatheredPolylineRibbon(
            Rid canvasRid,
            ReadOnlySpan<Vector2> pts,
            ReadOnlySpan<Vector2> normals,
            ReadOnlySpan<float> widths,
            ReadOnlySpan<Color> colors,
            int count)
        {
            if (count < 2)
                return;

            int segs = count - 1;
            int maxSegs = Math.Min((_maxVerts / 4) - 1, _maxIndices / 18);
            const float feather = 0.80f;

            int start = 0;
            while (start < segs)
            {
                int chunk = Math.Min(segs - start, maxSegs);
                int rings = chunk + 1;
                EnsureCapacity(canvasRid, rings * 4, chunk * 18);

                int vb = _vertCount;
                for (int i = 0; i < rings; i++)
                {
                    int k = start + i;
                    float w = widths[k];
                    Color col = colors[k];
                    float coreHalf;
                    float peakA;
                    if (w >= feather)
                    {
                        coreHalf = (w - feather) * 0.5f;
                        peakA = col.A;
                    }
                    else
                    {
                        coreHalf = 0f;
                        peakA = w > 0f ? col.A * (w / feather) : 0f;
                    }

                    float outerOff = coreHalf + feather;
                    Vector2 p = pts[k];
                    Vector2 n = normals[k];
                    Color zeroCol = new(col.R, col.G, col.B, 0f);
                    Color coreCol = new(col.R, col.G, col.B, peakA);

                    int rBase = vb + i * 4;
                    _pts[rBase] = new Vector2(p.X - n.X * outerOff, p.Y - n.Y * outerOff);
                    _pts[rBase + 1] = new Vector2(p.X - n.X * coreHalf, p.Y - n.Y * coreHalf);
                    _pts[rBase + 2] = new Vector2(p.X + n.X * coreHalf, p.Y + n.Y * coreHalf);
                    _pts[rBase + 3] = new Vector2(p.X + n.X * outerOff, p.Y + n.Y * outerOff);
                    _cols[rBase] = zeroCol;
                    _cols[rBase + 1] = coreCol;
                    _cols[rBase + 2] = coreCol;
                    _cols[rBase + 3] = zeroCol;
                }
                _vertCount = vb + rings * 4;

                for (int i = 0; i < chunk; i++)
                    EmitFeatheredQuadBand(vb + i * 4, vb + (i + 1) * 4);

                start += chunk;
            }
        }

        public static void ComputeMiteredPolylineNormals(ReadOnlySpan<Vector2> pts, Span<Vector2> normals, int count, bool closed = false)
        {
            if (count < 2)
                return;

            bool isClosedLoop = closed && count >= 3 && pts[0].DistanceSquaredTo(pts[count - 1]) < 1e-4f;
            int limit = isClosedLoop ? count - 1 : count;
            Vector2 lastNormal = Vector2.Up;

            for (int k = 0; k < limit; k++)
            {
                bool hasIn = isClosedLoop || k > 0;
                bool hasOut = isClosedLoop || k + 1 < limit;

                float nInX = 0f, nInY = 0f;
                bool validIn = false;
                if (hasIn)
                {
                    int prev = k == 0 ? limit - 1 : k - 1;
                    float dx = pts[k].X - pts[prev].X;
                    float dy = pts[k].Y - pts[prev].Y;
                    float lSq = dx * dx + dy * dy;
                    if (lSq > 1e-8f)
                    {
                        float inv = 1.0f / MathF.Sqrt(lSq);
                        nInX = -dy * inv;
                        nInY = dx * inv;
                        validIn = true;
                    }
                }

                float nOutX = 0f, nOutY = 0f;
                bool validOut = false;
                if (hasOut)
                {
                    int next = k + 1 < limit ? k + 1 : 0;
                    float dx = pts[next].X - pts[k].X;
                    float dy = pts[next].Y - pts[k].Y;
                    float lSq = dx * dx + dy * dy;
                    if (lSq > 1e-8f)
                    {
                        float inv = 1.0f / MathF.Sqrt(lSq);
                        nOutX = -dy * inv;
                        nOutY = dx * inv;
                        validOut = true;
                    }
                }

                if (validIn && validOut)
                {
                    float ax = nInX + nOutX;
                    float ay = nInY + nOutY;
                    float aSq = ax * ax + ay * ay;
                    if (aSq > 1e-8f)
                    {
                        float invA = 1.0f / MathF.Sqrt(aSq);
                        float nx = ax * invA;
                        float ny = ay * invA;
                        float dot = MathF.Max(nx * nInX + ny * nInY, 0.55f);
                        lastNormal = new Vector2(nx / dot, ny / dot);
                    }
                    else
                    {
                        lastNormal = new Vector2(nInX, nInY);
                    }
                }
                else if (validIn)
                {
                    lastNormal = new Vector2(nInX, nInY);
                }
                else if (validOut)
                {
                    lastNormal = new Vector2(nOutX, nOutY);
                }

                normals[k] = lastNormal;
            }

            if (isClosedLoop)
                normals[count - 1] = normals[0];
        }

        public void AddFeatheredPolyline(
            Rid canvasRid,
            ReadOnlySpan<Vector2> pts,
            int count,
            float width,
            Color color,
            bool closed = false)
        {
            if (count < 2 || width <= 0.05f || color.A <= 0.002f)
                return;

            if (_normScratch.Length < count)
                _normScratch = new Vector2[Math.Max(count, _normScratch.Length * 2)];

            Span<Vector2> normals = _normScratch.AsSpan(0, count);
            ComputeMiteredPolylineNormals(pts, normals, count, closed);
            AddFeatheredPolylineUniform(canvasRid, pts, normals, count, width, color);
        }

        public void AddFeatheredPolylineUniform(
            Rid canvasRid,
            ReadOnlySpan<Vector2> pts,
            ReadOnlySpan<Vector2> normals,
            int count,
            float width,
            Color color)
        {
            if (count < 2 || width <= 0.05f || color.A <= 0.002f)
                return;

            int segs = count - 1;
            int maxSegs = Math.Min((_maxVerts / 4) - 1, _maxIndices / 18);
            const float feather = 0.78f;
            float coreHalf;
            float peakA;
            if (width >= feather)
            {
                coreHalf = (width - feather) * 0.5f;
                peakA = color.A;
            }
            else
            {
                coreHalf = 0f;
                peakA = color.A * (width / feather);
            }

            float outerOff = coreHalf + feather;
            Color zeroCol = new(color.R, color.G, color.B, 0f);
            Color coreCol = new(color.R, color.G, color.B, peakA);

            int start = 0;
            while (start < segs)
            {
                int chunk = Math.Min(segs - start, maxSegs);
                int rings = chunk + 1;
                EnsureCapacity(canvasRid, rings * 4, chunk * 18);
                int vb = _vertCount;
                for (int i = 0; i < rings; i++)
                {
                    int k = start + i;
                    Vector2 p = pts[k];
                    Vector2 n = normals[k];
                    int rBase = vb + i * 4;
                    _pts[rBase] = new Vector2(p.X - n.X * outerOff, p.Y - n.Y * outerOff);
                    _pts[rBase + 1] = new Vector2(p.X - n.X * coreHalf, p.Y - n.Y * coreHalf);
                    _pts[rBase + 2] = new Vector2(p.X + n.X * coreHalf, p.Y + n.Y * coreHalf);
                    _pts[rBase + 3] = new Vector2(p.X + n.X * outerOff, p.Y + n.Y * outerOff);
                    _cols[rBase] = zeroCol;
                    _cols[rBase + 1] = coreCol;
                    _cols[rBase + 2] = coreCol;
                    _cols[rBase + 3] = zeroCol;
                }
                _vertCount = vb + rings * 4;

                for (int i = 0; i < chunk; i++)
                    EmitFeatheredQuadBand(vb + i * 4, vb + (i + 1) * 4);

                start += chunk;
            }
        }

        private void EmitFeatheredQuadBand(int r0, int r1)
        {
            int ib = _idxCount;
            // Inner AA fringe (0-1)
            _indices[ib++] = r0;
            _indices[ib++] = r0 + 1;
            _indices[ib++] = r1 + 1;
            _indices[ib++] = r0;
            _indices[ib++] = r1 + 1;
            _indices[ib++] = r1;
            // Core (1-2)
            _indices[ib++] = r0 + 1;
            _indices[ib++] = r0 + 2;
            _indices[ib++] = r1 + 2;
            _indices[ib++] = r0 + 1;
            _indices[ib++] = r1 + 2;
            _indices[ib++] = r1 + 1;
            // Outer AA fringe (2-3)
            _indices[ib++] = r0 + 2;
            _indices[ib++] = r0 + 3;
            _indices[ib++] = r1 + 3;
            _indices[ib++] = r0 + 2;
            _indices[ib++] = r1 + 3;
            _indices[ib++] = r1 + 2;
            _idxCount = ib;
        }
    }
}

/// <summary>
/// 60 FPS North Atlantic 35mm documentary atmospheric layer mounted inside <c>RealismWallTheatreProps</c>
/// (strictly behind combat actors, ZERO per-frame heap allocations!):
///   1. 8 organic radial coastal sea-mist clusters (continuous <c>C∞</c> ambient sway + wave-coupled drifting puffs)
///   2. 4 distant storm-tossed North Atlantic seabirds (2-segment swept-wing gull/petrel kinematics)
///   3. 4 staggered ballistic cliff-breaker spray geysers synced to <c>WavePhaseA</c> &amp; <c>WavePhaseB</c>
///      with cool slate shadowed undersides, shredded <c>128×128</c> spray plumes &amp; windblown spindrift wisps
///   4. 6 staggered basalt-shelf edge slap splashes + lacy rim mist wisps along <c>y = 0.5406</c>
///   5. 32 subtle wet basalt dual-ring raindrop ripples + early vertical pin-jet bounce crowns (<c>y in [0.59, 0.88]</c>)
///   6. 3 broad diagonal squall-veil rain curtains + 138 multi-depth 4-tier slanting rain streaks with
///      dual-sided <c>7.5s</c> rotating Fresnel lighthouse tungsten warm-tinting
///   7. 12 ultra-subtle outer-edge 16:9 corner rainwater lens micro-beads (35mm camera intrusion touch)
///   8. Faint distant 35mm viewfinder corner brackets &amp; focus-lock hairline reticle (<c>alpha ~ 0.16</c>).
/// Strictly avoids cluttering the Boss silhouette box (<c>x in [0.52, 0.85], y in [0.22, 0.60]</c>).
/// </summary>
public partial class NRealismAtmosphereLayer : Control
{
    private readonly struct PlumeSample
    {
        public readonly float Px;
        public readonly float Py;
        public readonly float Rad;
        public readonly float Rx;
        public readonly float Ry;
        public readonly float Rot;
        public readonly float U;
        public readonly float CoreAlpha;
        public readonly float H1;
        public readonly float H2;
        public readonly float H3;

        public PlumeSample(
            float px,
            float py,
            float rad,
            float rx,
            float ry,
            float rot,
            float u,
            float coreAlpha,
            float h1,
            float h2,
            float h3)
        {
            Px = px;
            Py = py;
            Rad = rad;
            Rx = rx;
            Ry = ry;
            Rot = rot;
            U = u;
            CoreAlpha = coreAlpha;
            H1 = h1;
            H2 = h2;
            H3 = h3;
        }
    }

    private readonly struct SquallCurtainSpec
    {
        public readonly float UxStart;
        public readonly float UxEnd;
        public readonly float Uy;
        public readonly float RxPx;
        public readonly float RyPx;
        public readonly float BaseAlpha;
        public readonly float PhaseOff;

        public SquallCurtainSpec(
            float uxStart,
            float uxEnd,
            float uy,
            float rxPx,
            float ryPx,
            float baseAlpha,
            float phaseOff)
        {
            UxStart = uxStart;
            UxEnd = uxEnd;
            Uy = uy;
            RxPx = rxPx;
            RyPx = ryPx;
            BaseAlpha = baseAlpha;
            PhaseOff = phaseOff;
        }
    }

    private readonly struct GullSpec
    {
        public readonly float UxStart;
        public readonly float UxEnd;
        public readonly float UyBase;
        public readonly float UyAmp;
        public readonly float WingspanPx;
        public readonly float BaseAlpha;
        public readonly float PhaseOff;
        public readonly int Seed;

        public GullSpec(
            float uxStart,
            float uxEnd,
            float uyBase,
            float uyAmp,
            float wingspanPx,
            float baseAlpha,
            float phaseOff,
            int seed)
        {
            UxStart = uxStart;
            UxEnd = uxEnd;
            UyBase = uyBase;
            UyAmp = uyAmp;
            WingspanPx = wingspanPx;
            BaseAlpha = baseAlpha;
            PhaseOff = phaseOff;
            Seed = seed;
        }
    }

    private readonly struct LensBeadSpec
    {
        public readonly float Ux;
        public readonly float Uy;
        public readonly float RadiusPx;
        public readonly float CreepPx;
        public readonly float BaseAlpha;
        public readonly float PhaseOff;
        public readonly int Seed;

        public LensBeadSpec(
            float ux,
            float uy,
            float radiusPx,
            float creepPx,
            float baseAlpha,
            float phaseOff,
            int seed)
        {
            Ux = ux;
            Uy = uy;
            RadiusPx = radiusPx;
            CreepPx = creepPx;
            BaseAlpha = baseAlpha;
            PhaseOff = phaseOff;
            Seed = seed;
        }
    }

    private readonly struct GeyserSpec
    {
        public readonly float Ux;
        public readonly float Uy;
        public readonly float PeakHeightPx;
        public readonly float BaseSpreadPx;
        public readonly float WindDriftPx;
        public readonly int PlumeCount;
        public readonly int DropletCount;
        public readonly float BaseAlpha;
        public readonly int Seed;

        public GeyserSpec(
            float ux,
            float uy,
            float peakHeightPx,
            float baseSpreadPx,
            float windDriftPx,
            int plumeCount,
            int dropletCount,
            float baseAlpha,
            int seed)
        {
            Ux = ux;
            Uy = uy;
            PeakHeightPx = peakHeightPx;
            BaseSpreadPx = baseSpreadPx;
            WindDriftPx = windDriftPx;
            PlumeCount = plumeCount;
            DropletCount = dropletCount;
            BaseAlpha = baseAlpha;
            Seed = seed;
        }
    }

    private readonly struct ShelfSplashSpec
    {
        public readonly float Ux;
        public readonly float PeakHeightPx;
        public readonly float SpreadPx;
        public readonly int PuffCount;
        public readonly int DropletCount;
        public readonly float BaseAlpha;
        public readonly bool UnderBoss;
        public readonly int Seed;

        public ShelfSplashSpec(
            float ux,
            float peakHeightPx,
            float spreadPx,
            int puffCount,
            int dropletCount,
            float baseAlpha,
            bool underBoss,
            int seed)
        {
            Ux = ux;
            PeakHeightPx = peakHeightPx;
            SpreadPx = spreadPx;
            PuffCount = puffCount;
            DropletCount = dropletCount;
            BaseAlpha = baseAlpha;
            UnderBoss = underBoss;
            Seed = seed;
        }
    }

    private readonly struct MistClusterSpec
    {
        public readonly float Ux;
        public readonly float Uy;
        public readonly float RadiusPx;
        public readonly float DriftPx;
        public readonly float LiftPx;
        public readonly float BaseAlpha;
        public readonly bool IsFarRight;
        public readonly int Seed;

        public MistClusterSpec(
            float ux,
            float uy,
            float radiusPx,
            float driftPx,
            float liftPx,
            float baseAlpha,
            bool isFarRight,
            int seed)
        {
            Ux = ux;
            Uy = uy;
            RadiusPx = radiusPx;
            DriftPx = driftPx;
            LiftPx = liftPx;
            BaseAlpha = baseAlpha;
            IsFarRight = isFarRight;
            Seed = seed;
        }
    }

    private const int RainCount = 138;
    private const int LowPerfRainCount = 76; // ~55% rain density in Low-Perf mode
    private const int RainBucketCount = 6;   // tier0, tier1, tier2-tail, tier2-head, tier3-tail, tier3-head
    private const int RainBucketCap = 48;    // max per tier bucket <= 42
    private const int RippleCount = 32;
    private const int LowPerfRippleCount = 18; // ~56% ripple density in Low-Perf mode
    private const int ViewfinderBracketCount = 4;
    private const int RimWispSegmentCount = 14;
    private const int MaxDropletBatchSegs = 80;

    private readonly struct RainDropStatic
    {
        public readonly int Tier;
        public readonly float H1;
        public readonly float H2;
        public readonly float Speed;
        public readonly float StreakLenBase;
        public readonly float TierAlpha;

        public RainDropStatic(int i)
        {
            int bucket = i % 10;
            Tier = bucket <= 2 ? 0 : (bucket <= 5 ? 1 : (bucket <= 8 ? 2 : 3));
            H1 = NRealismTheatreStage.HashUnit(i * 23 + 13);
            H2 = NRealismTheatreStage.HashUnit(i * 41 + 29);
            float h3 = NRealismTheatreStage.HashUnit(i * 67 + 5);
            int cycles = Tier switch
            {
                0 => h3 < 0.55f ? 3 : 4,
                1 => h3 < 0.50f ? 4 : 5,
                2 => h3 < 0.50f ? 5 : 6,
                _ => h3 < 0.45f ? 6 : 7,
            };
            Speed = cycles / NRealismTheatreStage.SwellPeriod;
            StreakLenBase = Tier switch
            {
                0 => 16f + h3 * 9f,
                1 => 26f + h3 * 12f,
                2 => 38f + h3 * 15f,
                _ => 54f + h3 * 19f,
            };
            TierAlpha = Tier switch
            {
                0 => 0.095f,
                1 => 0.145f,
                2 => 0.195f,
                _ => 0.255f,
            };
        }
    }

    private readonly struct RippleStatic
    {
        public readonly float H1;
        public readonly float H2;
        public readonly int CyclesPerLoop;
        public readonly float Speed;

        public RippleStatic(int i)
        {
            H1 = NRealismTheatreStage.HashUnit(i * 31 + 11);
            H2 = NRealismTheatreStage.HashUnit(i * 47 + 23);
            CyclesPerLoop = (i % 3 == 0) ? 3 : 2;
            Speed = CyclesPerLoop / NRealismTheatreStage.SwellPeriod;
        }
    }

    private readonly struct PinJetSample
    {
        public readonly float Cx;
        public readonly float Cy;
        public readonly float Jc;
        public readonly float Depth01;
        public readonly float PerspScale;
        public readonly float BaseSilver;
        public readonly float HpCalm;
        public readonly float H2;
        public readonly int DropIdx;
        public readonly int RippleIdx;

        public PinJetSample(float cx, float cy, float jc, float depth01, float perspScale, float baseSilver, float hpCalm, float h2, int dropIdx, int rippleIdx)
        {
            Cx = cx;
            Cy = cy;
            Jc = jc;
            Depth01 = depth01;
            PerspScale = perspScale;
            BaseSilver = baseSilver;
            HpCalm = hpCalm;
            H2 = h2;
            DropIdx = dropIdx;
            RippleIdx = rippleIdx;
        }
    }

    private readonly struct LensBeadSample
    {
        public readonly float Cx;
        public readonly float Cy;
        public readonly float R;
        public readonly float Alpha;

        public LensBeadSample(float cx, float cy, float r, float alpha)
        {
            Cx = cx;
            Cy = cy;
            R = r;
            Alpha = alpha;
        }
    }

    private static readonly RainDropStatic[] RainDrops = BuildRainDrops();
    private static readonly RippleStatic[] Ripples = BuildRipples();

    private static RainDropStatic[] BuildRainDrops()
    {
        var arr = new RainDropStatic[RainCount];
        for (int i = 0; i < RainCount; i++)
            arr[i] = new RainDropStatic(i);
        return arr;
    }

    private static RippleStatic[] BuildRipples()
    {
        var arr = new RippleStatic[RippleCount];
        for (int i = 0; i < RippleCount; i++)
            arr[i] = new RippleStatic(i);
        return arr;
    }

    // 3 broad drifting diagonal squall-veil rain curtains aligned with wind slant (0.37, 0.93),
    // strictly above ShelfY (0.5406) and clear of the Boss silhouette box x in [0.52, 0.85], y in [0.22, 0.60].
    private static readonly SquallCurtainSpec[] SquallCurtains =
    [
        new(0.075f, 0.345f, 0.245f, 112f, 230f, 0.048f, 0.10f), // Left outer Atlantic squall veil
        new(0.155f, 0.405f, 0.270f,  92f, 212f, 0.056f, 0.46f), // Mid-headland drifting rain sheet
        new(0.912f, 0.955f, 0.268f,  64f, 178f, 0.042f, 0.78f), // Far-right open-sea squall veil (x > 0.85)
    ];

    // 4 distant storm-tossed North Atlantic seabirds (gulls / petrels) over open pale overcast sky,
    // strictly inside 16:9 visible ux in [0.095, 0.465], uy in [0.075, 0.325], clear of lantern (0.2907, 0.1120) & Boss (x >= 0.52).
    private static readonly GullSpec[] StormGulls =
    [
        new(0.104f, 0.244f, 0.130f, 0.017f, 10.6f, 0.39f, 0.06f, 3101), // Left-sky gliding gull
        new(0.238f, 0.110f, 0.090f, 0.011f,  8.5f, 0.32f, 0.31f, 3209), // High distant upwind petrel
        new(0.338f, 0.458f, 0.198f, 0.025f, 13.8f, 0.48f, 0.56f, 3313), // Mid-distance cove gull right of lighthouse
        new(0.455f, 0.340f, 0.284f, 0.021f, 11.6f, 0.42f, 0.81f, 3433), // Lower banking shearwater over outer bay
    ];

    // 12 ultra-subtle refractive rainwater micro-beads strictly tucked into the 4 outer 16:9 vignette corners
    // (ux in [0.088, 0.158] & [0.842, 0.912], uy in [0.04, 0.23] & [0.80, 0.94] even at full gravity creep).
    private static readonly LensBeadSpec[] LensMicroBeads =
    [
        // Top-left 16:9 vignette corner
        new(0.096f, 0.074f, 5.4f, 14f, 0.082f, 0.10f, 4111),
        new(0.128f, 0.134f, 3.1f,  6f, 0.062f, 0.45f, 4157),
        new(0.104f, 0.194f, 6.8f, 18f, 0.092f, 0.78f, 4211),
        // Top-right 16:9 vignette corner
        new(0.902f, 0.076f, 4.8f, 12f, 0.078f, 0.22f, 4273),
        new(0.868f, 0.148f, 2.8f,  5f, 0.054f, 0.58f, 4337),
        new(0.893f, 0.204f, 7.1f, 16f, 0.096f, 0.88f, 4391),
        // Bottom-left 16:9 vignette corner
        new(0.094f, 0.822f, 6.2f, 15f, 0.088f, 0.16f, 4447),
        new(0.140f, 0.868f, 3.6f,  7f, 0.064f, 0.52f, 4507),
        new(0.108f, 0.912f, 4.9f, 10f, 0.076f, 0.84f, 4561),
        // Bottom-right 16:9 vignette corner
        new(0.904f, 0.818f, 5.8f, 14f, 0.086f, 0.30f, 4621),
        new(0.858f, 0.874f, 3.0f,  6f, 0.056f, 0.66f, 4679),
        new(0.888f, 0.914f, 7.3f, 10f, 0.102f, 0.94f, 4733),
    ];

    // 4 staggered cliff-breaker ballistic spray geysers anchored along the real jagged left basalt headland crags
    // (all strictly clear of Boss silhouette box x in [0.52, 0.85], y in [0.22, 0.60]).
    private static readonly GeyserSpec[] CliffGeysers =
    [
        new(0.135f, 0.495f,  55f, 28f, 38f, 5, 16, 0.30f, 101), // Far-left crag rock splash
        new(0.225f, 0.478f,  78f, 38f, 56f, 6, 18, 0.34f, 211), // Under-cliff inner shelf crash
        new(0.325f, 0.435f, 128f, 56f, 96f, 7, 20, 0.42f, 307), // PRIMARY heroic lighthouse cove plume
        new(0.415f, 0.452f,  98f, 44f, 70f, 6, 18, 0.36f, 409), // Outer basalt headland point crash
    ];

    // 6 staggered basalt-shelf edge slap splashes along y = 0.5406f
    // (22..46px on open left/right, compact 12..24px under the Boss whale x in [0.52, 0.85]).
    private static readonly ShelfSplashSpec[] ShelfSplashes =
    [
        new(0.09f, 30f, 26f, 4,  9, 0.32f, false, 503),
        new(0.24f, 38f, 32f, 4, 11, 0.35f, false, 607),
        new(0.39f, 44f, 38f, 4, 12, 0.38f, false, 709),
        new(0.55f, 19f, 22f, 3,  8, 0.23f, true,  811), // Compact under whale chin/belly
        new(0.72f, 16f, 20f, 3,  7, 0.21f, true,  919), // Compact under whale tail arc
        new(0.89f, 38f, 34f, 4, 11, 0.36f, false, 997),
    ];

    // 8 organic wave-coupled radial mist puff clusters (zero flat horizontal bars or banding!)
    private static readonly MistClusterSpec[] OrganicMistClusters =
    [
        new(0.118f, 0.492f, 44f, 32f, 18f, 0.105f, false, 1213),
        new(0.192f, 0.468f, 52f, 40f, 24f, 0.115f, false, 1327),
        new(0.268f, 0.448f, 58f, 48f, 30f, 0.125f, false, 1439),
        new(0.336f, 0.412f, 70f, 62f, 42f, 0.145f, false, 1553),
        new(0.395f, 0.446f, 58f, 48f, 28f, 0.125f, false, 1667),
        new(0.448f, 0.486f, 48f, 30f, 18f, 0.100f, false, 1783),
        new(0.882f, 0.506f, 50f, 34f, 18f, 0.095f, true,  1889),
        new(0.938f, 0.482f, 46f, 32f, 16f, 0.085f, true,  1999),
    ];

    // Preallocated scratch & batch buffers -> ZERO per-frame GC allocations in _Draw()!
    private readonly Vector2[] _wispBuf = new Vector2[5];
    private readonly Vector2[] _gullBuf = new Vector2[7];
    private readonly Vector2[] _gullNormBuf = new Vector2[7];
    private readonly PlumeSample[] _plumeBuf = new PlumeSample[8];
    private readonly PinJetSample[] _pinJetBuf = new PinJetSample[RippleCount];
    private readonly LensBeadSample[] _lensBeadBuf = new LensBeadSample[12];
    private readonly Vector2[] _rainPts = new Vector2[RainBucketCount * RainBucketCap * 2];
    private readonly Color[] _rainCols = new Color[RainBucketCount * RainBucketCap];
    private readonly int[] _rainCounts = new int[RainBucketCount];
    private readonly Vector2[] _dropPtsThin = new Vector2[MaxDropletBatchSegs * 2];
    private readonly Color[] _dropColsThin = new Color[MaxDropletBatchSegs];
    private readonly Vector2[] _dropPtsMed = new Vector2[MaxDropletBatchSegs * 2];
    private readonly Color[] _dropColsMed = new Color[MaxDropletBatchSegs];
    private readonly Vector2[] _rimLinePts = new Vector2[RimWispSegmentCount * 4 * 2];
    private readonly Color[] _rimLineCols = new Color[RimWispSegmentCount * 4];
    private readonly Vector2[] _vfBracketPts = new Vector2[16];
    private readonly Vector2[] _vfTickPts = new Vector2[6];
    private readonly NRealismTheatreStage.PuffQuadBatch _softMistBatch = new(96);
    private readonly NRealismTheatreStage.PuffQuadBatch _sprayPlumeBatch = new(128);
    private readonly NRealismTheatreStage.PuffQuadBatch _sprayShadowBatch = new(64);
    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(4096, 18432);

    private float _t;
    private float _presence;
    private bool _hasDrawnFrame;
    private float _lastDrawnTime;
    private float _lastDrawnPresence;
    private bool _lastDrawnLowPerf;

    public int EmitterCount =>
        RainCount +
        SquallCurtains.Length +
        OrganicMistClusters.Length +
        CliffGeysers.Length +
        ShelfSplashes.Length +
        RippleCount +
        StormGulls.Length +
        LensMicroBeads.Length +
        ViewfinderBracketCount;

    public override void _Ready()
    {
        // Driven exclusively via SyncState() from NRealismTheatreStage.PushCurrentState().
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

    public void SyncState(float timeSeconds, float presence, Vector2 size) =>
        SyncState(timeSeconds, presence, size, forceImmediate: true);

    internal void SyncState(float timeSeconds, float presence, Vector2 size, bool forceImmediate)
    {
        _t = timeSeconds;
        _presence = Godot.Mathf.Clamp(presence, 0f, 1f);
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
        if (!forceImmediate &&
            lowPerf &&
            _hasDrawnFrame &&
            !becameVisible &&
            !sizeChanged &&
            lowPerf == _lastDrawnLowPerf &&
            timeSeconds >= _lastDrawnTime &&
            (timeSeconds - _lastDrawnTime) < (NRealismTheatreStage.LowPerfRedrawInterval - 0.0005f) &&
            MathF.Abs(_presence - _lastDrawnPresence) <= 0.02f)
        {
            return;
        }

        _hasDrawnFrame = true;
        _lastDrawnTime = timeSeconds;
        _lastDrawnPresence = _presence;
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
        // Normalizes 1920x1080 screen-pixel height budgets onto the 2764.8x1296 nominal corridor segment
        float pxScale = h / 1080.0f;
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        Rid canvasRid = GetCanvasItem();

        Rid softMistRid = NRealismTheatreStage.GetSoftMistTextureRid();
        Rid sprayPlumeRid = NRealismTheatreStage.GetSprayPlumeTextureRid();
        var beamParams = new NRealismTheatreStage.LighthouseBeamFrameParams(_t);

        DrawOrganicWaveImpactMist(canvasRid, w, h, a, pxScale, lowPerf, softMistRid, sprayPlumeRid);
        DrawStormSeabirds(canvasRid, w, h, a, pxScale, in beamParams);
        DrawCliffBreakerGeysers(canvasRid, w, h, a, pxScale, lowPerf, softMistRid, sprayPlumeRid);
        DrawBasaltShelfSlapSplashes(canvasRid, w, h, a, pxScale, lowPerf, softMistRid, sprayPlumeRid);
        DrawBasaltRainRipples(canvasRid, w, h, a, pxScale, lowPerf);
        DrawSquallRainCurtains(canvasRid, w, h, a, pxScale, softMistRid, in beamParams);
        DrawSlantingAtlanticRain(w, h, a, pxScale, lowPerf, in beamParams);
        DrawLensRainMicroBeads(canvasRid, w, h, a, pxScale, lowPerf, softMistRid);
        DrawViewfinderHairlines(w, h, a, pxScale);
    }

    private static void AddPuff(
        NRealismTheatreStage.PuffQuadBatch batch,
        Rid canvasRid,
        Rid texRid,
        Vector2 center,
        float rx,
        float ry,
        float rotRad,
        Color color)
    {
        if (color.A <= 0.004f || rx < 1.5f || ry < 1.5f)
            return;

        batch.Add(canvasRid, texRid, center, rx, ry, rotRad, color);
    }

    /// <summary>
    /// Returns 0.0 strictly inside the Boss silhouette exclusion zone (<c>x in [0.52, 0.85], y in [0.22, 0.60]</c>)
    /// and feathers smoothly to 1.0 outside so the photorealistic humpback whale stays 100% razor-clean!
    /// </summary>
    private static float EvaluateBossClearMask(float ux, float uy)
    {
        if (ux >= 0.52f && ux <= 0.85f && uy >= 0.22f && uy <= 0.60f)
            return 0.0f;

        float dx = ux < 0.52f ? (0.52f - ux) : (ux > 0.85f ? (ux - 0.85f) : 0.0f);
        float dy = uy < 0.22f ? (0.22f - uy) : (uy > 0.60f ? (uy - 0.60f) : 0.0f);
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        return Godot.Mathf.SmoothStep(0.0f, 0.045f, dist);
    }

    /// <summary>
    /// Guards left-fan cliff spray plumes &amp; mist cleanly clear of the white stone lighthouse tower
    /// (<c>x &lt; 0.318, y &lt; 0.33</c>) with a smooth outer feather so puffs never hard-clip or wash out stonework.
    /// </summary>
    private static float EvaluateLighthouseTowerGuard(float ux, float uy)
    {
        if (ux <= 0.318f && uy <= 0.33f)
            return 0.0f;

        float dx = ux < 0.318f ? 0.0f : (ux - 0.318f);
        float dy = uy < 0.33f ? 0.0f : (uy - 0.33f);
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        return Godot.Mathf.SmoothStep(0.0f, 0.024f, dist);
    }

    private static float EvaluateRectBoxAttenuation(
        float ux,
        float uy,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float feather,
        float minFactor)
    {
        float inX = Godot.Mathf.SmoothStep(minX - feather, minX + feather * 0.35f, ux)
                  * (1.0f - Godot.Mathf.SmoothStep(maxX - feather * 0.35f, maxX + feather, ux));
        float inY = Godot.Mathf.SmoothStep(minY - feather, minY + feather * 0.35f, uy)
                  * (1.0f - Godot.Mathf.SmoothStep(maxY - feather * 0.35f, maxY + feather, uy));
        return Godot.Mathf.Lerp(1.0f, minFactor, inX * inY);
    }

    /// <summary>
    /// Smoothly peaked wave-slap impulse over <c>p in [0.03, 0.34]</c>, peaking sharply at <c>p ~= 0.13</c>.
    /// </summary>
    private static float EvaluateSlapImpulse(float p)
    {
        if (p <= 0.03f || p >= 0.34f)
            return 0.0f;

        float rise = Godot.Mathf.SmoothStep(0.03f, 0.125f, p);
        float fall = 1.0f - Godot.Mathf.SmoothStep(0.135f, 0.34f, p);
        return rise * fall;
    }

    private void DrawOrganicWaveImpactMist(
        Rid canvasRid,
        float w,
        float h,
        float a,
        float pxScale,
        bool lowPerf,
        Rid softMistRid,
        Rid sprayPlumeRid)
    {
        // Strictly C∞ wrap-safe two-layer mist architecture (ZERO 30-62px backward jump teleports!):
        //   (1) Continuous ambient cliff mist driven solely by smooth periodic sin/cos(TAU * _t / SwellPeriod) sway
        //   (2) Wave-coupled drifting spray-mist puffs whose alpha strictly reaches 0.0f at BOTH u = 0 and u = 1.
        // Batched into 2 single CanvasItemAddTriangleArray calls (softMist + sprayPlume), ZERO DrawSetTransform!
        float omega = MathF.Tau * (_t / NRealismTheatreStage.SwellPeriod);
        _softMistBatch.Clear();
        _sprayPlumeBatch.Clear();

        for (int i = 0; i < OrganicMistClusters.Length; i++)
        {
            MistClusterSpec m = OrganicMistClusters[i];
            float anchorUy = Godot.Mathf.Clamp(m.Uy, NRealismTheatreStage.OceanTopY - 0.01f, NRealismTheatreStage.ShelfY - 0.01f);

            // (1) Continuous ambient headland haze (never resets via fract()!)
            {
                float hA1 = NRealismTheatreStage.HashUnit(m.Seed + 5);
                float hA2 = NRealismTheatreStage.HashUnit(m.Seed + 13);
                float hA3 = NRealismTheatreStage.HashUnit(m.Seed + 29);
                float phaseX = hA1 * MathF.Tau - (1.0f - m.Ux) * NRealismTheatreStage.ObliqueK * MathF.Tau;
                float phaseY = hA2 * MathF.Tau + 1.15f;

                float swayX = MathF.Sin(omega + phaseX) * m.DriftPx * 0.20f;
                float swayY = MathF.Cos(omega + phaseY) * m.LiftPx * 0.16f;
                float breathe = 0.5f + 0.5f * MathF.Sin(omega + phaseX - 0.55f);

                float cx = m.Ux * w + ((hA1 - 0.5f) * 0.32f * m.RadiusPx + swayX) * pxScale;
                float cy = anchorUy * h + ((hA2 - 0.5f) * 0.28f * m.RadiusPx + swayY) * pxScale;
                float ux = cx / w;
                float uy = cy / h;

                float clearMask = EvaluateBossClearMask(ux, uy) * EvaluateLighthouseTowerGuard(ux, uy);
                if (!m.IsFarRight)
                    clearMask *= 1.0f - Godot.Mathf.SmoothStep(0.465f, 0.512f, ux);

                if (clearMask > 0.01f)
                {
                    float rBase = m.RadiusPx * (0.94f + 0.14f * breathe + 0.10f * hA3) * pxScale;
                    float rx = rBase * (1.16f + 0.22f * hA1);
                    float ry = rBase * (0.80f + 0.16f * hA2);
                    float rot = -0.14f + 0.34f * hA3 + 0.07f * MathF.Sin(omega + phaseY);
                    float ambAlpha = m.BaseAlpha * (0.20f + 0.08f * breathe) * clearMask * a;
                    AddPuff(_softMistBatch, canvasRid, softMistRid, new Vector2(cx, cy), rx, ry, rot,
                        NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaMistSilver, ambAlpha));
                }
            }

            // (2) Wave-coupled drifting spray-mist puffs (strict zero-alpha boundary at u = 0 and u = 1!)
            float pA = NRealismTheatreStage.WavePhaseA(m.Ux, _t);
            float pB = NRealismTheatreStage.WavePhaseB(m.Ux, _t);

            for (int k = 0; k < 3; k++)
            {
                // Low-Perf: ~56% total mist puffs while preserving ambient haze + drifting silhouettes across all clusters
                if (lowPerf && !((k == 0 && (i % 3 != 2)) || (k == 1 && (i & 1) == 0)))
                    continue;

                bool isSecondary = k == 2;
                float p = isSecondary ? pB : pA;
                float pStart = isSecondary ? 0.04f : (0.04f + k * 0.055f);
                float pSpan = isSecondary ? 0.74f : (0.78f - k * 0.04f);
                float u = (p - pStart) / pSpan;
                if (u <= 0.0f || u >= 1.0f)
                    continue;

                // Strictly 0.0f (with zero slope) at both u = 0 and u = 1 -> zero teleport on phase wrap!
                float env = Godot.Mathf.SmoothStep(0.0f, 0.20f, u) * (1.0f - Godot.Mathf.SmoothStep(0.30f, 1.0f, u));
                if (env <= 0.004f)
                    continue;

                int sid = m.Seed + k * 37;
                float h1 = NRealismTheatreStage.HashUnit(sid + 3);
                float h2 = NRealismTheatreStage.HashUnit(sid + 11);
                float h3 = NRealismTheatreStage.HashUnit(sid + 23);

                float offsetX = ((k - 1) * 0.42f + (h1 - 0.5f) * 0.40f) * m.RadiusPx + m.DriftPx * u * (0.65f + 0.50f * h2);
                float offsetY = ((h2 - 0.5f) * 0.38f) * m.RadiusPx - m.LiftPx * MathF.Sin(u * MathF.PI * 0.84f);

                float cx = m.Ux * w + offsetX * pxScale;
                float cy = anchorUy * h + offsetY * pxScale;
                float ux = cx / w;
                float uy = cy / h;

                float clearMask = EvaluateBossClearMask(ux, uy) * EvaluateLighthouseTowerGuard(ux, uy);
                if (!m.IsFarRight)
                    clearMask *= 1.0f - Godot.Mathf.SmoothStep(0.465f, 0.512f, ux);
                if (clearMask <= 0.01f)
                    continue;

                float expand = 0.74f + 0.54f * u + 0.16f * h3;
                float rBase = m.RadiusPx * expand * pxScale;
                float rx = rBase * (1.10f + 0.24f * h1);
                float ry = rBase * (0.76f + 0.20f * h2);
                float rot = -0.18f + 0.42f * h3 + 0.16f * u;

                float layerGain = k == 0 ? 0.68f : (k == 1 ? 0.64f : 0.42f);
                float alpha = m.BaseAlpha * layerGain * env * clearMask * a;
                Color tint = k == 1
                    ? NRealismTheatreStage.SeaMistGrey.Lerp(NRealismTheatreStage.SeaSprayBright, 0.36f * env)
                    : NRealismTheatreStage.SeaMistSilver;

                if (k == 1)
                    AddPuff(_sprayPlumeBatch, canvasRid, sprayPlumeRid, new Vector2(cx, cy), rx, ry, rot, NRealismTheatreStage.WithAlpha(tint, alpha));
                else
                    AddPuff(_softMistBatch, canvasRid, softMistRid, new Vector2(cx, cy), rx, ry, rot, NRealismTheatreStage.WithAlpha(tint, alpha));
            }
        }

        _softMistBatch.Flush(canvasRid, softMistRid);
        _sprayPlumeBatch.Flush(canvasRid, sprayPlumeRid);
    }

    private void DrawStormSeabirds(
        Rid canvasRid,
        float w,
        float h,
        float a,
        float pxScale,
        in NRealismTheatreStage.LighthouseBeamFrameParams beamParams)
    {
        // 4 distant storm-tossed North Atlantic seabirds (gulls / petrels) using real 2-segment
        // swept-back gull-wing kinematics (batched into 1 AA triangle-array icall!).
        _triBatch.Clear();

        for (int i = 0; i < StormGulls.Length; i++)
        {
            GullSpec g = StormGulls[i];
            float u = NRealismTheatreStage.Wrap01(_t / NRealismTheatreStage.SwellPeriod + g.PhaseOff);
            float pathFade = Godot.Mathf.SmoothStep(0.0f, 0.16f, u) * (1.0f - Godot.Mathf.SmoothStep(0.84f, 1.0f, u));
            if (pathFade <= 0.01f)
                continue;

            float h1 = NRealismTheatreStage.HashUnit(g.Seed + 7);
            float h2 = NRealismTheatreStage.HashUnit(g.Seed + 19);

            float ux = Godot.Mathf.Lerp(g.UxStart, g.UxEnd, u);
            float dipPhase = u * MathF.Tau + h1 * 2.4f;
            float uy = g.UyBase + MathF.Sin(dipPhase) * g.UyAmp + MathF.Cos(dipPhase * 2.0f) * (g.UyAmp * 0.22f);

            // Safety guards: stay strictly inside 16:9 [0.095, 0.465] x [0.075, 0.325], clear of Boss & lighthouse lantern
            if (ux < 0.095f || ux > 0.465f || uy < 0.075f || uy > 0.325f)
                continue;

            float dlx = (ux - NRealismTheatreStage.LighthousePos.X) * 2.133333f;
            float dly = uy - NRealismTheatreStage.LighthousePos.Y;
            float lanternClear = Godot.Mathf.SmoothStep(0.032f, 0.068f, MathF.Sqrt(dlx * dlx + dly * dly));
            float bossClear = EvaluateBossClearMask(ux, uy);
            float alpha = g.BaseAlpha * pathFade * lanternClear * bossClear * a;
            if (alpha <= 0.015f)
                continue;

            float cx = ux * w;
            float cy = uy * h;
            float flightSign = g.UxEnd >= g.UxStart ? 1.0f : -1.0f;
            float halfSpan = g.WingspanPx * 0.5f * pxScale;
            float size01 = Godot.Mathf.Clamp((g.WingspanPx - 8.0f) / 6.0f, 0f, 1f);

            // Asymmetric flap-then-soar cycle (integer 2 cycles across path -> seamless 4.20s wrap!)
            float beatCycle = NRealismTheatreStage.Wrap01(u * 2.0f + h2);
            float flapWindow = Godot.Mathf.SmoothStep(0.0f, 0.08f, beatCycle) * (1.0f - Godot.Mathf.SmoothStep(0.38f, 0.48f, beatCycle));
            float flapTheta = beatCycle * MathF.Tau * 5.0f;
            float asymStroke = MathF.Sin(flapTheta) + 0.24f * MathF.Sin(2.0f * flapTheta - 0.50f);
            float wristLag = MathF.Sin(flapTheta - 0.85f);

            // Inner humerus rises in shallow soaring dihedral; outer primary wingtips bend downward & sweep back
            float innerAng = -0.30f + asymStroke * 0.44f * flapWindow;
            float outerAng = innerAng + (0.58f + wristLag * 0.40f * flapWindow);

            float armLen = halfSpan * 0.52f;
            float tipLen = halfSpan * 0.54f;

            float bank = MathF.Sin(dipPhase + 0.65f) * 0.65f;
            float leftScale = 1.0f - 0.24f * bank;
            float rightScale = 1.0f + 0.24f * bank;
            float slopePitch = MathF.Cos(dipPhase) * 0.16f * flightSign;
            float rollRad = bank * 0.30f + slopePitch;
            (float sinR, float cosR) = MathF.SinCos(rollRad);
            (float sinIn, float cosIn) = MathF.SinCos(innerAng);
            (float sinOut, float cosOut) = MathF.SinCos(outerAng);

            float lxWrist = -cosIn * armLen * leftScale;
            float lyWrist = sinIn * armLen;
            float lxTip = lxWrist - cosOut * tipLen * leftScale;
            float lyTip = lyWrist + sinOut * tipLen;
            float lxMid = Godot.Mathf.Lerp(lxWrist, lxTip, 0.52f);
            float lyMid = Godot.Mathf.Lerp(lyWrist, lyTip, 0.52f) - halfSpan * 0.06f * (1.0f - 0.5f * flapWindow);

            float rxWrist = cosIn * armLen * rightScale;
            float ryWrist = sinIn * armLen;
            float rxTip = rxWrist + cosOut * tipLen * rightScale;
            float ryTip = ryWrist + sinOut * tipLen;
            float rxMid = Godot.Mathf.Lerp(rxWrist, rxTip, 0.52f);
            float ryMid = Godot.Mathf.Lerp(ryWrist, ryTip, 0.52f) - halfSpan * 0.06f * (1.0f - 0.5f * flapWindow);

            // Slight shoulder sweep back away from head direction
            float sweepY = halfSpan * 0.04f;
            _gullBuf[0] = new Vector2(cx + lxTip * cosR - lyTip * sinR, cy + lxTip * sinR + lyTip * cosR);
            _gullBuf[1] = new Vector2(cx + lxMid * cosR - lyMid * sinR, cy + lxMid * sinR + lyMid * cosR);
            _gullBuf[2] = new Vector2(cx + lxWrist * cosR - lyWrist * sinR, cy + lxWrist * sinR + lyWrist * cosR);
            _gullBuf[3] = new Vector2(cx - sweepY * sinR, cy + sweepY * cosR);
            _gullBuf[4] = new Vector2(cx + rxWrist * cosR - ryWrist * sinR, cy + rxWrist * sinR + ryWrist * cosR);
            _gullBuf[5] = new Vector2(cx + rxMid * cosR - ryMid * sinR, cy + rxMid * sinR + ryMid * cosR);
            _gullBuf[6] = new Vector2(cx + rxTip * cosR - ryTip * sinR, cy + rxTip * sinR + ryTip * cosR);

            // Muted atmospheric perspective (farther smaller gulls blend slightly closer to overcast sea haze)
            Color wingCol = NRealismTheatreStage.GullSlateDark.Lerp(NRealismTheatreStage.SeaMistSilver, (1.0f - size01) * 0.34f);
            float beamWarm = NRealismTheatreStage.EvaluateLighthouseBeamWarmth(ux, uy, in beamParams);
            if (beamWarm > 0.02f)
                wingCol = wingCol.Lerp(NRealismTheatreStage.LighthouseTungsten, beamWarm * 0.28f);

            float tipStroke = (1.05f + 0.32f * size01) * pxScale;
            float armStroke = (1.50f + 0.45f * size01) * pxScale;

            // Subtle pale-belly underside catchlight right under torso
            Vector2 bodyDir = new(flightSign * cosR, flightSign * sinR);
            float bodyHalf = halfSpan * 0.24f;
            Vector2 bellyShift = new(0f, (0.78f + 0.25f * size01) * pxScale);
            _triBatch.AddFeatheredSegment(
                canvasRid,
                _gullBuf[3] - bodyDir * (bodyHalf * 0.75f) + bellyShift,
                _gullBuf[3] + bodyDir * (bodyHalf * 0.85f) + bellyShift,
                (0.95f + 0.25f * size01) * pxScale,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.GullBellyPale, alpha * 0.48f));

            // Tapered 2-segment swept gull wings + denser inner arm + tiny fuselage silhouette
            Color drawWing = NRealismTheatreStage.WithAlpha(wingCol, alpha);
            NRealismTheatreStage.CanvasTriBatch.ComputePolylineNormals(_gullBuf, _gullNormBuf, 7);
            _triBatch.AddFeatheredPolylineUniform(canvasRid, _gullBuf, _gullNormBuf, 7, tipStroke, drawWing);
            _triBatch.AddFeatheredSegment(canvasRid, _gullBuf[2], _gullBuf[3], armStroke, drawWing);
            _triBatch.AddFeatheredSegment(canvasRid, _gullBuf[3], _gullBuf[4], armStroke, drawWing);
            _triBatch.AddFeatheredSegment(
                canvasRid,
                _gullBuf[3] - bodyDir * bodyHalf,
                _gullBuf[3] + bodyDir * (bodyHalf * 1.15f),
                armStroke * 0.96f,
                NRealismTheatreStage.WithAlpha(wingCol, alpha * 1.05f));
        }

        _triBatch.Flush(canvasRid);
    }

    private void DrawCliffBreakerGeysers(
        Rid canvasRid,
        float w,
        float h,
        float a,
        float pxScale,
        bool lowPerf,
        Rid softMistRid,
        Rid sprayPlumeRid)
    {
        // Pass 1: all secondary lighter breakers (WavePhaseB, 0.58x scale) batched strictly behind primary slams
        DrawGeyserPhaseBatch(canvasRid, isSecondary: true, 0.58f, 0.72f, 1009, w, h, a, pxScale, lowPerf, softMistRid, sprayPlumeRid);
        // Pass 2: all primary heavy North Atlantic breakers (WavePhaseA, 1.00x scale)
        DrawGeyserPhaseBatch(canvasRid, isSecondary: false, 1.00f, 1.00f, 0, w, h, a, pxScale, lowPerf, softMistRid, sprayPlumeRid);
    }

    private void DrawGeyserPhaseBatch(
        Rid canvasRid,
        bool isSecondary,
        float scale,
        float alphaMul,
        int seedOffset,
        float w,
        float h,
        float a,
        float pxScale,
        bool lowPerf,
        Rid softMistRid,
        Rid sprayPlumeRid)
    {
        _sprayShadowBatch.Clear();
        _softMistBatch.Clear();
        _sprayPlumeBatch.Clear();
        _triBatch.Clear();
        int thinCount = 0;
        int medCount = 0;

        for (int i = 0; i < CliffGeysers.Length; i++)
        {
            ref readonly GeyserSpec g = ref CliffGeysers[i];
            float p = isSecondary
                ? NRealismTheatreStage.WavePhaseB(g.Ux, _t)
                : NRealismTheatreStage.WavePhaseA(g.Ux, _t);
            CollectGeyserEruption(
                canvasRid, in g, p, scale, alphaMul, seedOffset, w, h, a, pxScale, lowPerf,
                softMistRid, sprayPlumeRid, ref thinCount, ref medCount);
        }

        // Strict painter's order across all 4 geysers in this phase:
        // (1+2a) rock slaps & slate undersides -> (2b) backlit soft mist veil -> (2b+2c) bright crests & spindrift -> (3) droplets
        _sprayShadowBatch.Flush(canvasRid, sprayPlumeRid);
        _softMistBatch.Flush(canvasRid, softMistRid);
        _sprayPlumeBatch.Flush(canvasRid, sprayPlumeRid);
        if (thinCount > 0)
            DrawMultilineColors(_dropPtsThin.AsSpan(0, thinCount * 2), _dropColsThin.AsSpan(0, thinCount), 0.98f * pxScale, true);
        if (medCount > 0)
            DrawMultilineColors(_dropPtsMed.AsSpan(0, medCount * 2), _dropColsMed.AsSpan(0, medCount), 1.24f * pxScale, true);
        _triBatch.Flush(canvasRid);
    }

    private void CollectGeyserEruption(
        Rid canvasRid,
        in GeyserSpec g,
        float p,
        float scale,
        float alphaMul,
        int seedOffset,
        float w,
        float h,
        float a,
        float pxScale,
        bool lowPerf,
        Rid softMistRid,
        Rid sprayPlumeRid,
        ref int thinCount,
        ref int medCount)
    {
        // Active eruption spans p in [0.03, 0.78] so wrap 0.999 -> 0.000 is 100% continuous (zero pop!)
        if (p <= 0.025f || p >= 0.79f)
            return;

        float baseX = g.Ux * w;
        float baseY = g.Uy * h;
        int seedBase = g.Seed + seedOffset;

        // 1. Sharp rock-impact whitewater burst synchronized to p in [0.03, 0.34] (peaking sharply at p ~= 0.13)
        float slapEnv = EvaluateSlapImpulse(p);
        if (slapEnv > 0.006f)
        {
            float slapProg = Godot.Mathf.Clamp((p - 0.03f) / 0.31f, 0f, 1f);
            for (int b = 0; b < 3; b++)
            {
                float h1 = NRealismTheatreStage.HashUnit(seedBase + b * 41 + 7);
                float h2 = NRealismTheatreStage.HashUnit(seedBase + b * 59 + 19);
                float fan = (b - 1) * g.BaseSpreadPx * 0.40f * scale * (0.55f + 0.65f * slapProg);
                float lift = (10.0f + g.PeakHeightPx * (0.20f + 0.12f * h2) * slapProg) * scale;
                float drift = g.WindDriftPx * 0.18f * slapProg * scale;

                float bx = baseX + (fan + drift) * pxScale;
                float by = baseY - lift * pxScale;
                float bux = bx / w;
                float buy = by / h;
                float clear = EvaluateBossClearMask(bux, buy)
                            * (1.0f - Godot.Mathf.SmoothStep(0.470f, 0.515f, bux))
                            * EvaluateLighthouseTowerGuard(bux, buy);
                if (clear <= 0.01f)
                    continue;

                float rx = (13.0f + g.BaseSpreadPx * 0.34f + h1 * 6.0f) * scale * (0.72f + 0.45f * slapProg) * pxScale;
                float ry = rx * (0.86f + 0.34f * h2);
                float rot = (b - 1) * 0.24f + 0.18f * slapProg + (h1 - 0.5f) * 0.45f;
                float burstAlpha = Godot.Mathf.Clamp(g.BaseAlpha * (b == 1 ? 1.12f : 0.86f), 0.18f, 0.48f) * alphaMul * slapEnv * clear * a;

                // Subtle cool slate shadowed base beneath bright whitewater impact core
                AddPuff(_sprayShadowBatch, canvasRid, sprayPlumeRid, new Vector2(bx - rx * 0.06f, by + ry * 0.22f), rx * 1.04f, ry * 0.86f, rot,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SprayShadowSlate, burstAlpha * 0.38f));
                AddPuff(_sprayShadowBatch, canvasRid, sprayPlumeRid, new Vector2(bx, by), rx, ry, rot,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaSprayBright, burstAlpha));
            }
        }

        // 2. Ballistic billowing mist-plume fan (5..7 overlapping shredded spray plumes; ~55% in Low-Perf)
        int sampleCount = 0;
        int rawPlumeLimit = lowPerf ? Math.Max(3, (g.PlumeCount * 55 + 50) / 100) : g.PlumeCount;
        int plumeLimit = Math.Min(rawPlumeLimit, _plumeBuf.Length);
        for (int j = 0; j < plumeLimit; j++)
        {
            int pid = seedBase + j * 73 + 31;
            float h1 = NRealismTheatreStage.HashUnit(pid + 5);
            float h2 = NRealismTheatreStage.HashUnit(pid + 17);
            float h3 = NRealismTheatreStage.HashUnit(pid + 37);

            float p0 = 0.032f + j * 0.015f + h1 * 0.012f;
            float dur = 0.48f + h2 * 0.13f;
            float u = (p - p0) / dur;
            if (u <= 0.0f || u >= 1.0f)
                continue;

            float fanFrac = plumeLimit > 1 ? (float)j / (plumeLimit - 1) : 0.5f;
            float centerBias = 1.0f - 0.34f * MathF.Abs(fanFrac * 2.0f - 1.0f);

            float apexH = g.PeakHeightPx * scale * (0.60f + 0.28f * h2) * centerBias;
            float uApex = 0.52f + h3 * 0.11f;
            float grav = 2.0f * apexH / (uApex * uApex);
            float vy = grav * uApex;
            float rawRise = vy * u - 0.5f * grav * u * u;
            float risePx = MathF.Max(-4.0f * scale, rawRise + 0.14f * apexH * u * u);

            float heightRatio = Godot.Mathf.Clamp(risePx / MathF.Max(1.0f, g.PeakHeightPx * scale), 0f, 1.2f);
            float fanSpread = (fanFrac - 0.5f) * g.BaseSpreadPx * scale * (0.46f + 1.05f * u) + (h1 - 0.5f) * 12.0f * scale;
            float windVx = g.WindDriftPx * scale * (0.76f + 0.44f * h3) * (0.52f + 0.58f * heightRatio);
            float windDisp = windVx * (0.34f * u + 0.66f * u * u);

            float px = baseX + (fanSpread + windDisp) * pxScale;
            float py = baseY - risePx * pxScale;
            float ux = px / w;
            float uy = py / h;

            float growT = MathF.Pow(u, 0.66f);
            float rStart = (9.5f + g.PeakHeightPx * 0.068f + h1 * 3.5f) * scale * pxScale;
            float rEnd = (21.0f + g.PeakHeightPx * 0.195f + h3 * 8.5f) * scale * pxScale;
            float rad = Godot.Mathf.Lerp(rStart, rEnd, growT);

            float rx = rad * Godot.Mathf.Lerp(0.90f, 1.46f, u);
            float ry = rad * Godot.Mathf.Lerp(1.16f, 0.78f, u);
            float rot = 0.16f + 0.36f * u + (fanFrac - 0.5f) * 0.42f + (h1 - 0.5f) * 0.90f;

            float marginX = MathF.Min(0.016f, (rx / w) * 0.45f);
            float marginY = MathF.Min(0.016f, (ry / h) * 0.45f);
            float towerClear = MathF.Min(
                EvaluateLighthouseTowerGuard(ux, uy),
                EvaluateLighthouseTowerGuard(ux - marginX, uy - marginY));

            float clear = EvaluateBossClearMask(ux, uy)
                        * (1.0f - Godot.Mathf.SmoothStep(0.468f, 0.514f, ux))
                        * towerClear;
            if (clear <= 0.01f)
                continue;

            float riseEnv = Godot.Mathf.SmoothStep(0.0f, 0.13f, u);
            float decayEnv = MathF.Pow(1.0f - Godot.Mathf.SmoothStep(0.16f, 1.0f, u), 1.32f);
            float puffEnv = riseEnv * decayEnv;

            float coreAlpha = Godot.Mathf.Clamp(g.BaseAlpha * (0.80f + 0.30f * centerBias), 0.19f, 0.47f)
                * alphaMul * puffEnv * clear * a;
            if (coreAlpha <= 0.005f)
                continue;

            _plumeBuf[sampleCount++] = new PlumeSample(px, py, rad, rx, ry, rot, u, coreAlpha, h1, h2, h3);
        }

        // (2a) Cool dark-slate shadowed underside layer beneath bright crests
        for (int s = 0; s < sampleCount; s++)
        {
            ref readonly PlumeSample ps = ref _plumeBuf[s];
            float shadeAlpha = ps.CoreAlpha * 0.44f * (1.0f - 0.52f * ps.U);
            if (shadeAlpha <= 0.004f)
                continue;

            AddPuff(_sprayShadowBatch, canvasRid, sprayPlumeRid,
                new Vector2(ps.Px - ps.Rx * 0.07f, ps.Py + ps.Ry * 0.25f),
                ps.Rx * 1.05f, ps.Ry * 0.90f, ps.Rot * 0.85f,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SprayShadowSlate, shadeAlpha));
        }

        // (2b) Soft backlit outer mist veil + bright sky-lit shredded spray crest puffs
        for (int s = 0; s < sampleCount; s++)
        {
            ref readonly PlumeSample ps = ref _plumeBuf[s];
            Color sprayTint = NRealismTheatreStage.SeaSprayBright.Lerp(
                NRealismTheatreStage.SeaMistSilver,
                Godot.Mathf.SmoothStep(0.18f, 0.84f, ps.U));

            AddPuff(_softMistBatch, canvasRid, softMistRid,
                new Vector2(ps.Px, ps.Py),
                ps.Rx * 1.24f, ps.Ry * 1.18f, ps.Rot * 0.55f,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaMistGrey, ps.CoreAlpha * 0.26f));
            AddPuff(_sprayPlumeBatch, canvasRid, sprayPlumeRid,
                new Vector2(ps.Px + ps.Rx * 0.03f, ps.Py - ps.Ry * 0.05f),
                ps.Rx, ps.Ry, ps.Rot,
                NRealismTheatreStage.WithAlpha(sprayTint, ps.CoreAlpha * 1.08f));
        }

        // (2c) Torn rightward horizontal windblown spindrift wisps (rx/ry ~ 2.4) shearing off plumes over u in [0.28, 0.90]
        for (int s = 0; s < sampleCount; s++)
        {
            ref readonly PlumeSample ps = ref _plumeBuf[s];
            if (ps.U <= 0.28f || ps.U >= 0.90f)
                continue;

            float wispU = (ps.U - 0.28f) / 0.62f;
            float wispEnv = Godot.Mathf.SmoothStep(0.0f, 0.24f, wispU) * (1.0f - Godot.Mathf.SmoothStep(0.45f, 1.0f, wispU));
            if (wispEnv <= 0.01f)
                continue;

            float wx = ps.Px + ps.Rx * (0.62f + 0.96f * wispU);
            float wy = ps.Py - ps.Ry * (0.14f - 0.20f * ps.H2) + wispU * 5.0f * scale * pxScale;
            float wux = wx / w;
            float wuy = wy / h;

            float wClear = EvaluateBossClearMask(wux, wuy)
                         * (1.0f - Godot.Mathf.SmoothStep(0.465f, 0.512f, wux))
                         * EvaluateLighthouseTowerGuard(wux, wuy);
            if (wClear <= 0.01f)
                continue;

            float wispRy = ps.Rad * Godot.Mathf.Lerp(0.35f, 0.46f, wispU);
            float wispRx = wispRy * (2.25f + 0.35f * ps.H1);
            float wispRot = 0.05f + 0.11f * wispU + (ps.H3 - 0.5f) * 0.08f;
            float wispAlpha = ps.CoreAlpha * 0.54f * wispEnv * wClear;
            Color wispTint = NRealismTheatreStage.SeaSprayBright.Lerp(NRealismTheatreStage.SeaMistSilver, 0.52f);

            AddPuff(_sprayPlumeBatch, canvasRid, sprayPlumeRid, new Vector2(wx, wy), wispRx, wispRy, wispRot,
                NRealismTheatreStage.WithAlpha(wispTint, wispAlpha));
        }

        // 3. 16..20 crisp tiny ballistic water droplets arcing up and raining back down into the surf (~55% in Low-Perf)
        int dropLimit = lowPerf ? Math.Max(6, (g.DropletCount * 55 + 50) / 100) : g.DropletCount;
        for (int d = 0; d < dropLimit; d++)
        {
            int did = seedBase + d * 97 + 211;
            float h1 = NRealismTheatreStage.HashUnit(did + 3);
            float h2 = NRealismTheatreStage.HashUnit(did + 13);
            float h3 = NRealismTheatreStage.HashUnit(did + 29);

            float p0 = 0.036f + (d % 5) * 0.015f + h1 * 0.022f;
            float dur = 0.34f + h2 * 0.21f;
            float u = (p - p0) / dur;
            if (u <= 0.0f || u >= 1.0f)
                continue;

            float apexH = g.PeakHeightPx * scale * (0.48f + 0.68f * h2);
            float uApex = 0.39f + h3 * 0.09f;
            float grav = 2.0f * apexH / (uApex * uApex);
            float vy = grav * uApex;
            float yDisp = vy * u - 0.5f * grav * u * u;
            if (yDisp < -14.0f * scale)
                continue;

            float fanVx = (h1 - 0.44f) * (g.BaseSpreadPx * 2.15f) * scale;
            float windVx = g.WindDriftPx * (0.60f + 0.74f * h3) * scale;
            float windAx = g.WindDriftPx * 0.56f * scale;
            float xDisp = (fanVx + windVx) * u + 0.5f * windAx * u * u;

            float dx = baseX + ((h1 - 0.5f) * g.BaseSpreadPx * 0.45f * scale + xDisp) * pxScale;
            float dy = baseY - yDisp * pxScale;
            float ux = dx / w;
            float uy = dy / h;

            float clear = EvaluateBossClearMask(ux, uy)
                        * (1.0f - Godot.Mathf.SmoothStep(0.470f, 0.514f, ux))
                        * EvaluateLighthouseTowerGuard(ux, uy);
            if (clear <= 0.02f)
                continue;

            float dropEnv = Godot.Mathf.SmoothStep(0.0f, 0.07f, u) * (1.0f - Godot.Mathf.SmoothStep(0.74f, 1.0f, u));
            float dropAlpha = (0.34f + 0.30f * h3) * alphaMul * dropEnv * clear * a;
            if (dropAlpha <= 0.015f)
                continue;

            float vxInst = fanVx + windVx + windAx * u;
            float vyInst = -(vy - grav * u);
            float vLen = MathF.Sqrt(vxInst * vxInst + vyInst * vyInst);
            Vector2 pos = new(dx, dy);
            Color dropCol = NRealismTheatreStage.SprayDropletWhite.Lerp(NRealismTheatreStage.SeaMistGrey, u * 0.45f);

            if (vLen > 1.0f)
            {
                float invV = 1.0f / vLen;
                float streakLen = (2.4f + 4.4f * h3) * MathF.Max(0.65f, scale) * pxScale;
                Vector2 tail = new(dx - vxInst * invV * streakLen, dy - vyInst * invV * streakLen);
                Color streakCol = NRealismTheatreStage.WithAlpha(dropCol, dropAlpha * 0.62f);
                if (h3 < 0.5f)
                {
                    if (thinCount < MaxDropletBatchSegs)
                    {
                        _dropPtsThin[thinCount * 2] = tail;
                        _dropPtsThin[thinCount * 2 + 1] = pos;
                        _dropColsThin[thinCount++] = streakCol;
                    }
                }
                else if (medCount < MaxDropletBatchSegs)
                {
                    _dropPtsMed[medCount * 2] = tail;
                    _dropPtsMed[medCount * 2 + 1] = pos;
                    _dropColsMed[medCount++] = streakCol;
                }
            }

            float beadR = (0.95f + 1.15f * h3) * MathF.Max(0.68f, scale) * pxScale;
            _triBatch.AddDisc(canvasRid, pos, beadR, NRealismTheatreStage.WithAlpha(dropCol, dropAlpha), 8);
        }
    }

    private void DrawBasaltShelfSlapSplashes(
        Rid canvasRid,
        float w,
        float h,
        float a,
        float pxScale,
        bool lowPerf,
        Rid softMistRid,
        Rid sprayPlumeRid)
    {
        float shelfY = NRealismTheatreStage.ShelfY * h;
        _sprayPlumeBatch.Clear();

        // 1. Subtle thin translucent lacy horizontal mist wisps hugging the surging wave rim along y = 0.5406f
        for (int s = 0; s < RimWispSegmentCount; s++)
        {
            if (lowPerf && (s % 5 == 1 || s % 5 == 3))
                continue;

            float frac = (s + 0.5f) / RimWispSegmentCount;
            float ux = Godot.Mathf.Lerp(0.065f, 0.935f, frac);
            float pA = NRealismTheatreStage.WavePhaseA(ux, _t);
            float pB = NRealismTheatreStage.WavePhaseB(ux, _t);

            float rimA = pA > 0.02f && pA < 0.48f
                ? Godot.Mathf.SmoothStep(0.02f, 0.13f, pA) * (1.0f - Godot.Mathf.SmoothStep(0.16f, 0.48f, pA))
                : 0.0f;
            float rimB = pB > 0.02f && pB < 0.44f
                ? Godot.Mathf.SmoothStep(0.02f, 0.13f, pB) * (1.0f - Godot.Mathf.SmoothStep(0.16f, 0.44f, pB))
                : 0.0f;
            float rimEnergy = MathF.Min(1.15f, rimA + 0.52f * rimB);
            if (rimEnergy <= 0.015f)
                continue;

            bool underBoss = ux >= 0.51f && ux <= 0.85f;
            float bossAtten = underBoss ? 0.54f : 1.0f;
            float h1 = NRealismTheatreStage.HashUnit(s * 53 + 17);
            float h2 = NRealismTheatreStage.HashUnit(s * 83 + 41);

            float cx = ux * w + (rimA * 10.0f + (h1 - 0.5f) * 18.0f) * pxScale;
            float cy = shelfY - (2.2f + rimEnergy * (underBoss ? 3.5f : 6.2f)) * pxScale;
            float rx = (48.0f + 26.0f * h2) * pxScale;
            float ry = (4.2f + (underBoss ? 2.6f : 5.2f) * rimEnergy) * pxScale;
            float rot = (h1 - 0.5f) * 0.045f;
            float wispAlpha = (0.14f + 0.10f * h2) * rimEnergy * bossAtten * a;

            AddPuff(_sprayPlumeBatch, canvasRid, sprayPlumeRid, new Vector2(cx, cy), rx, ry, rot,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaSprayBright, wispAlpha));
        }
        _sprayPlumeBatch.Flush(canvasRid, sprayPlumeRid);

        // Fine broken lacy surf-rim polyline highlights -> 1 DrawMultilineColors call!
        int rimSegCount = 0;
        for (int s = 0; s < RimWispSegmentCount; s++)
        {
            if (lowPerf && (s % 5 == 1 || s % 5 == 3))
                continue;

            float frac = (s + 0.5f) / RimWispSegmentCount;
            float ux = Godot.Mathf.Lerp(0.07f, 0.93f, frac);
            float pA = NRealismTheatreStage.WavePhaseA(ux, _t);
            if (pA <= 0.03f || pA >= 0.38f)
                continue;

            float crestEnv = Godot.Mathf.SmoothStep(0.03f, 0.125f, pA) * (1.0f - Godot.Mathf.SmoothStep(0.145f, 0.38f, pA));
            if (crestEnv <= 0.02f)
                continue;

            bool underBoss = ux >= 0.51f && ux <= 0.85f;
            float spanPx = (34.0f + 22.0f * NRealismTheatreStage.HashUnit(s * 67 + 9)) * pxScale;
            float liftMax = (underBoss ? 4.5f : 8.5f) * crestEnv * pxScale;
            float cx = ux * w;
            for (int k = 0; k < 5; k++)
            {
                float kf = k * 0.25f;
                float arch = MathF.Sin(kf * MathF.PI);
                float jitter = (NRealismTheatreStage.HashUnit(s * 131 + k * 29 + 5) - 0.5f) * 2.4f * pxScale;
                _wispBuf[k] = new Vector2(cx + (kf - 0.5f) * spanPx, shelfY - arch * liftMax + jitter);
            }
            Color lineCol = NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaSprayBright, (underBoss ? 0.13f : 0.24f) * crestEnv * a);
            for (int k = 0; k < 4; k++)
            {
                _rimLinePts[rimSegCount * 2] = _wispBuf[k];
                _rimLinePts[rimSegCount * 2 + 1] = _wispBuf[k + 1];
                _rimLineCols[rimSegCount++] = lineCol;
            }
        }
        if (rimSegCount > 0)
            DrawMultilineColors(_rimLinePts.AsSpan(0, rimSegCount * 2), _rimLineCols.AsSpan(0, rimSegCount), 1.20f * pxScale, true);

        // 2. 6 staggered ballistic basalt-shelf edge slap splashes batched per phase (WavePhaseB behind WavePhaseA)
        DrawShelfSplashPhaseBatch(canvasRid, isSecondary: true, 0.60f, 0.66f, 2027, w, shelfY, a, pxScale, lowPerf, softMistRid, sprayPlumeRid);
        DrawShelfSplashPhaseBatch(canvasRid, isSecondary: false, 1.00f, 1.00f, 0, w, shelfY, a, pxScale, lowPerf, softMistRid, sprayPlumeRid);
    }

    private void DrawShelfSplashPhaseBatch(
        Rid canvasRid,
        bool isSecondary,
        float scale,
        float alphaMul,
        int seedOffset,
        float w,
        float shelfY,
        float a,
        float pxScale,
        bool lowPerf,
        Rid softMistRid,
        Rid sprayPlumeRid)
    {
        _softMistBatch.Clear();
        _sprayPlumeBatch.Clear();
        _triBatch.Clear();
        int thinCount = 0;
        int medCount = 0;

        for (int i = 0; i < ShelfSplashes.Length; i++)
        {
            ref readonly ShelfSplashSpec sp = ref ShelfSplashes[i];
            float p = isSecondary
                ? NRealismTheatreStage.WavePhaseB(sp.Ux, _t)
                : NRealismTheatreStage.WavePhaseA(sp.Ux, _t);
            CollectShelfSplashBurst(
                canvasRid, in sp, p, scale, alphaMul, seedOffset, w, shelfY, a, pxScale, lowPerf,
                softMistRid, sprayPlumeRid, ref thinCount, ref medCount);
        }

        _softMistBatch.Flush(canvasRid, softMistRid);
        _sprayPlumeBatch.Flush(canvasRid, sprayPlumeRid);
        if (thinCount > 0)
            DrawMultilineColors(_dropPtsThin.AsSpan(0, thinCount * 2), _dropColsThin.AsSpan(0, thinCount), 0.89f * pxScale, true);
        if (medCount > 0)
            DrawMultilineColors(_dropPtsMed.AsSpan(0, medCount * 2), _dropColsMed.AsSpan(0, medCount), 1.07f * pxScale, true);
        _triBatch.Flush(canvasRid);
    }

    private void CollectShelfSplashBurst(
        Rid canvasRid,
        in ShelfSplashSpec sp,
        float p,
        float scale,
        float alphaMul,
        int seedOffset,
        float w,
        float shelfY,
        float a,
        float pxScale,
        bool lowPerf,
        Rid softMistRid,
        Rid sprayPlumeRid,
        ref int thinCount,
        ref int medCount)
    {
        if (p <= 0.02f || p >= 0.46f)
            return;

        float baseX = sp.Ux * w;
        int seedBase = sp.Seed + seedOffset;
        float uNorm = (p - 0.02f) / 0.44f;

        float slapRise = Godot.Mathf.SmoothStep(0.02f, 0.125f, p);
        float slapFall = 1.0f - Godot.Mathf.SmoothStep(0.14f, 0.46f, p);
        float burstEnv = slapRise * slapFall;

        if (burstEnv > 0.008f)
        {
            float baseRx = sp.SpreadPx * scale * (0.78f + 0.58f * uNorm) * pxScale;
            float baseRy = (5.0f + sp.PeakHeightPx * 0.22f * burstEnv) * scale * pxScale;
            AddPuff(_softMistBatch, canvasRid, softMistRid,
                new Vector2(baseX + uNorm * 14.0f * scale * pxScale, shelfY - baseRy * 0.45f),
                baseRx * 1.25f, baseRy * 1.15f, 0.04f,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaMistGrey, sp.BaseAlpha * 0.40f * alphaMul * burstEnv * a));
        }

        int puffLimit = lowPerf ? Math.Max(2, (sp.PuffCount * 55 + 50) / 100) : sp.PuffCount;
        for (int j = 0; j < puffLimit; j++)
        {
            int pid = seedBase + j * 43 + 11;
            float h1 = NRealismTheatreStage.HashUnit(pid + 3);
            float h2 = NRealismTheatreStage.HashUnit(pid + 17);
            float h3 = NRealismTheatreStage.HashUnit(pid + 31);

            float p0 = 0.022f + j * 0.014f;
            float dur = 0.34f + h2 * 0.075f;
            float u = (p - p0) / dur;
            if (u <= 0.0f || u >= 1.0f)
                continue;

            float fanFrac = puffLimit > 1 ? (float)j / (puffLimit - 1) : 0.5f;
            float archBias = 1.0f - 0.32f * MathF.Abs(fanFrac * 2.0f - 1.0f);
            float apexH = sp.PeakHeightPx * scale * (0.58f + 0.30f * h2) * archBias;
            float uApex = 0.40f + h3 * 0.08f;
            float grav = 2.0f * apexH / (uApex * uApex);
            float vy = grav * uApex;
            float risePx = MathF.Max(0.0f, vy * u - 0.5f * grav * u * u);

            float spreadX = (fanFrac - 0.5f) * sp.SpreadPx * scale * (0.62f + 0.92f * u) + (h1 - 0.5f) * 6.0f * scale;
            float windX = (sp.UnderBoss ? 12.0f : 22.0f) * scale * (0.35f * u + 0.65f * u * u);

            float px = baseX + (spreadX + windX) * pxScale;
            float py = shelfY - risePx * pxScale;

            float rad = Godot.Mathf.Lerp(
                (6.5f + sp.PeakHeightPx * 0.14f),
                (13.5f + sp.PeakHeightPx * 0.32f),
                MathF.Pow(u, 0.68f)) * scale * pxScale;
            float rx = rad * Godot.Mathf.Lerp(0.95f, 1.48f, u);
            float ry = rad * Godot.Mathf.Lerp(0.92f, 0.58f, u);
            float rot = 0.10f + 0.24f * u + (fanFrac - 0.5f) * 0.45f;

            float puffEnv = Godot.Mathf.SmoothStep(0.0f, 0.14f, u) * MathF.Pow(1.0f - Godot.Mathf.SmoothStep(0.18f, 1.0f, u), 1.28f);
            float puffAlpha = sp.BaseAlpha * (0.76f + 0.28f * archBias) * alphaMul * puffEnv * a;
            Color tint = NRealismTheatreStage.SeaSprayBright.Lerp(NRealismTheatreStage.SeaMistSilver, u * 0.72f);

            AddPuff(_sprayPlumeBatch, canvasRid, sprayPlumeRid, new Vector2(px, py), rx, ry, rot, NRealismTheatreStage.WithAlpha(tint, puffAlpha));
        }

        int dropLimit = lowPerf ? Math.Max(4, (sp.DropletCount * 55 + 50) / 100) : sp.DropletCount;
        for (int d = 0; d < dropLimit; d++)
        {
            int did = seedBase + d * 79 + 157;
            float h1 = NRealismTheatreStage.HashUnit(did + 5);
            float h2 = NRealismTheatreStage.HashUnit(did + 19);
            float h3 = NRealismTheatreStage.HashUnit(did + 37);

            float p0 = 0.025f + (d % 4) * 0.015f + h1 * 0.018f;
            float dur = 0.27f + h2 * 0.11f;
            float u = (p - p0) / dur;
            if (u <= 0.0f || u >= 1.0f)
                continue;

            float apexH = sp.PeakHeightPx * scale * (0.52f + 0.52f * h2);
            float uApex = 0.41f + h3 * 0.08f;
            float grav = 2.0f * apexH / (uApex * uApex);
            float vy = grav * uApex;
            float yDisp = vy * u - 0.5f * grav * u * u;
            if (yDisp < -3.0f * scale)
                continue;

            float fanVx = (h1 - 0.46f) * sp.SpreadPx * 1.75f * scale;
            float windVx = (sp.UnderBoss ? 14.0f : 26.0f) * (0.60f + 0.65f * h3) * scale;
            float xDisp = (fanVx + windVx) * u;

            float dx = baseX + ((h1 - 0.5f) * sp.SpreadPx * 0.52f * scale + xDisp) * pxScale;
            float dy = shelfY - yDisp * pxScale;

            float dropEnv = Godot.Mathf.SmoothStep(0.0f, 0.08f, u) * (1.0f - Godot.Mathf.SmoothStep(0.72f, 1.0f, u));
            float dropAlpha = (sp.UnderBoss ? 0.24f : 0.40f + 0.22f * h3) * alphaMul * dropEnv * a;
            if (dropAlpha <= 0.015f)
                continue;

            float vxInst = fanVx + windVx;
            float vyInst = -(vy - grav * u);
            float vLen = MathF.Sqrt(vxInst * vxInst + vyInst * vyInst);
            Vector2 pos = new(dx, dy);
            Color dropCol = NRealismTheatreStage.SprayDropletWhite.Lerp(NRealismTheatreStage.SeaMistGrey, u * 0.40f);

            if (vLen > 1.0f)
            {
                float invV = 1.0f / vLen;
                float streakLen = (sp.UnderBoss ? 1.8f : 2.2f + 2.8f * h3) * MathF.Max(0.65f, scale) * pxScale;
                Vector2 tail = new(dx - vxInst * invV * streakLen, dy - vyInst * invV * streakLen);
                Color streakCol = NRealismTheatreStage.WithAlpha(dropCol, dropAlpha * 0.58f);
                if (h3 < 0.5f)
                {
                    if (thinCount < MaxDropletBatchSegs)
                    {
                        _dropPtsThin[thinCount * 2] = tail;
                        _dropPtsThin[thinCount * 2 + 1] = pos;
                        _dropColsThin[thinCount++] = streakCol;
                    }
                }
                else if (medCount < MaxDropletBatchSegs)
                {
                    _dropPtsMed[medCount * 2] = tail;
                    _dropPtsMed[medCount * 2 + 1] = pos;
                    _dropColsMed[medCount++] = streakCol;
                }
            }

            float beadR = (sp.UnderBoss ? 0.85f + 0.55f * h3 : 0.95f + 0.85f * h3) * MathF.Max(0.68f, scale) * pxScale;
            _triBatch.AddDisc(canvasRid, pos, beadR, NRealismTheatreStage.WithAlpha(dropCol, dropAlpha), 8);
        }
    }

    private void DrawBasaltRainRipples(Rid canvasRid, float w, float h, float a, float pxScale, bool lowPerf)
    {
        // 32 (Low-Perf: 18) flat perspective dual-ring ripples + dark trough shadow rings + early pin-jet bounce crowns,
        // batched into AA-feathered elliptical triangle strips (ZERO DrawSetTransform pipeline breaks!).
        int count = lowPerf ? LowPerfRippleCount : RippleCount;
        int pinJetCount = 0;
        _triBatch.Clear();

        for (int i = 0; i < count; i++)
        {
            ref readonly RippleStatic rs = ref Ripples[i];
            float phase = _t * rs.Speed + rs.H1 * 4.7f;
            int rawIdx = (int)MathF.Floor(phase);
            float cyc = phase - rawIdx;
            int dropIdx = ((rawIdx % rs.CyclesPerLoop) + rs.CyclesPerLoop) % rs.CyclesPerLoop;

            float ux = 0.085f + NRealismTheatreStage.HashUnit(dropIdx * 73 + i * 17 + 3) * 0.830f;
            float uy = 0.590f + NRealismTheatreStage.HashUnit(dropIdx * 97 + i * 29 + 9) * 0.292f;

            float depth01 = Godot.Mathf.Clamp((uy - NRealismTheatreStage.ShelfY) / (1.0f - NRealismTheatreStage.ShelfY), 0f, 1f);
            float heroHpCalm = EvaluateRectBoxAttenuation(ux, uy, 0.14f, 0.48f, 0.68f, 0.82f, 0.025f, 0.38f);
            float bossHpCalm = EvaluateRectBoxAttenuation(ux, uy, 0.47f, 0.89f, 0.68f, 0.78f, 0.025f, 0.38f);
            float hpCalm = MathF.Min(heroHpCalm, bossHpCalm);
            float baseSilver = Godot.Mathf.Lerp(0.21f, 0.31f, depth01 * 0.72f + rs.H2 * 0.28f);
            float cx = ux * w;
            float cy = uy * h;

            if (cyc < 0.22f && cyc > 0.002f)
            {
                _pinJetBuf[pinJetCount++] = new PinJetSample(
                    cx, cy, cyc / 0.22f, depth01,
                    Godot.Mathf.Lerp(0.64f, 1.24f, depth01),
                    baseSilver, hpCalm, rs.H2, dropIdx, i);
            }

            float env = Godot.Mathf.SmoothStep(0.0f, 0.08f, cyc) * (1.0f - Godot.Mathf.SmoothStep(0.44f, 1.0f, cyc));
            float rippleAlpha = baseSilver * env * hpCalm * a;
            if (rippleAlpha <= 0.008f)
                continue;

            float perspScale = Godot.Mathf.Lerp(0.62f, 1.26f, depth01);
            float expandEase = 1.0f - (1.0f - cyc) * (1.0f - cyc);
            float radius = Godot.Mathf.Lerp(3.6f, 22.0f + rs.H2 * 6.5f, expandEase) * perspScale * pxScale;
            float squashY = Godot.Mathf.Lerp(0.19f, 0.27f, depth01);
            float strokeW = Godot.Mathf.Lerp(1.65f, 0.85f, cyc) * pxScale;
            Vector2 center = new(cx, cy);

            // Faint dark trough shadow ring tucked just inside the raised specular water crest
            float troughAlpha = 0.11f * (0.80f + 0.26f * depth01) * env * hpCalm * a;
            if (radius > 3.0f * pxScale)
            {
                _triBatch.AddFeatheredEllipticalArc(
                    canvasRid, center, radius * 0.89f, squashY, 0f, MathF.Tau, 20,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.RippleTroughDark, troughAlpha),
                    MathF.Max(0.85f * pxScale, strokeW * 1.28f));
            }

            // Crisp outer concentric cool-silver ripple ring + slightly brighter sky-facing back-rim arc
            _triBatch.AddFeatheredEllipticalArc(
                canvasRid, center, radius, squashY, 0f, MathF.Tau, 22,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.BasaltRippleSilver, rippleAlpha * 0.76f),
                strokeW);
            _triBatch.AddFeatheredEllipticalArc(
                canvasRid, center, radius, squashY, MathF.PI * 1.06f, MathF.PI * 1.94f, 14,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SprayDropletWhite, rippleAlpha),
                strokeW * 1.05f);

            // Crisp secondary inner concentric splash ring
            if (cyc > 0.06f && cyc < 0.72f && radius > 6.0f * pxScale)
            {
                float innerT = (cyc - 0.06f) / 0.66f;
                float innerAlpha = rippleAlpha * (1.0f - innerT) * 0.62f;
                _triBatch.AddFeatheredEllipticalArc(
                    canvasRid, center, radius * 0.56f, squashY, 0f, MathF.Tau, 18,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.StormSilver, innerAlpha),
                    Godot.Mathf.Lerp(1.25f, 0.70f, innerT) * pxScale);
            }
        }

        // Pass 2 (unsquashed canvas pixel space): cached early pin-jets & 2-3 micro-droplet bounce crowns
        for (int p = 0; p < pinJetCount; p++)
        {
            ref readonly PinJetSample pj = ref _pinJetBuf[p];

            float jetEnv = MathF.Sin(pj.Jc * MathF.PI);
            float jetAlpha = pj.BaseSilver * 1.18f * jetEnv * pj.HpCalm * a;
            if (jetAlpha > 0.01f)
            {
                float jetH = (4.6f + pj.H2 * 4.4f) * pj.PerspScale * pxScale * MathF.Sin(MathF.Min(1.0f, pj.Jc * 1.12f) * MathF.PI);
                Vector2 tip = new(pj.Cx, pj.Cy - jetH);
                _triBatch.AddFeatheredSegment(
                    canvasRid,
                    new Vector2(pj.Cx, pj.Cy),
                    tip,
                    (1.00f + 0.35f * pj.Depth01) * pxScale,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SprayDropletWhite, jetAlpha));
                _triBatch.AddDisc(
                    canvasRid,
                    tip,
                    (0.85f + 0.28f * pj.Depth01) * pj.PerspScale * pxScale,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SprayDropletWhite, jetAlpha * 1.05f),
                    8);
            }

            int crownN = (pj.RippleIdx & 1) == 0 ? 3 : 2;
            float crownEnv = Godot.Mathf.SmoothStep(0.0f, 0.16f, pj.Jc) * (1.0f - Godot.Mathf.SmoothStep(0.62f, 1.0f, pj.Jc));
            float crownAlpha = pj.BaseSilver * 1.06f * crownEnv * pj.HpCalm * a;
            if (crownAlpha <= 0.01f)
                continue;

            Color crownCol = NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SprayDropletWhite, crownAlpha);
            for (int c = 0; c < crownN; c++)
            {
                float side = crownN == 2 ? (c == 0 ? -1.0f : 1.0f) : (c - 1.0f);
                float ch = NRealismTheatreStage.HashUnit(pj.DropIdx * 41 + pj.RippleIdx * 23 + c * 13);
                float bx = pj.Cx + (side * (2.4f + 6.4f * pj.Jc) + (ch - 0.5f) * 2.2f * pj.Jc) * pj.PerspScale * pxScale;
                float peakY = (c == 1 && crownN == 3 ? 8.2f : 5.0f) + ch * 3.0f;
                float by = pj.Cy - (4.0f * pj.Jc * (1.0f - pj.Jc) * peakY) * pj.PerspScale * pxScale;
                float beadR = (0.72f + 0.36f * pj.Depth01) * (1.0f - 0.32f * pj.Jc) * pj.PerspScale * pxScale;
                _triBatch.AddDisc(canvasRid, new Vector2(bx, by), beadR, crownCol, 8);
            }
        }

        _triBatch.Flush(canvasRid);
    }

    private void DrawSquallRainCurtains(
        Rid canvasRid,
        float w,
        float h,
        float a,
        float pxScale,
        Rid softMistRid,
        in NRealismTheatreStage.LighthouseBeamFrameParams beamParams)
    {
        // 3 broad, soft drifting diagonal squall-veil rain curtains aligned with wind slant (0.37, 0.93) -> 1 batch!
        const float windRotRad = -0.3786f;
        _softMistBatch.Clear();

        for (int i = 0; i < SquallCurtains.Length; i++)
        {
            ref readonly SquallCurtainSpec sc = ref SquallCurtains[i];
            float u = NRealismTheatreStage.Wrap01(_t / NRealismTheatreStage.SwellPeriod + sc.PhaseOff);
            float env = Godot.Mathf.SmoothStep(0.0f, 0.28f, u) * (1.0f - Godot.Mathf.SmoothStep(0.68f, 1.0f, u));
            if (env <= 0.008f)
                continue;

            float ux = Godot.Mathf.Lerp(sc.UxStart, sc.UxEnd, u);
            float uy = sc.Uy + MathF.Sin(u * MathF.Tau + i * 1.7f) * 0.008f;

            float bossClear = EvaluateBossClearMask(ux, uy);
            if (bossClear <= 0.02f)
                continue;
            float lhCalm = Godot.Mathf.Lerp(0.55f, 1.0f, EvaluateLighthouseTowerGuard(ux, uy));

            float alpha = sc.BaseAlpha * env * bossClear * lhCalm * a;
            if (alpha <= 0.003f)
                continue;

            Color tint = NRealismTheatreStage.SeaMistSilver;
            float beamWarm = NRealismTheatreStage.EvaluateLighthouseBeamWarmth(ux, uy, in beamParams);
            if (beamWarm > 0.01f)
                tint = tint.Lerp(NRealismTheatreStage.LighthouseTungsten, beamWarm * 0.26f);

            AddPuff(_softMistBatch, canvasRid, softMistRid,
                new Vector2(ux * w, uy * h),
                sc.RxPx * pxScale,
                sc.RyPx * pxScale,
                windRotRad,
                NRealismTheatreStage.WithAlpha(tint, alpha));
        }

        _softMistBatch.Flush(canvasRid, softMistRid);
    }

    private void DrawSlantingAtlanticRain(
        float w,
        float h,
        float a,
        float pxScale,
        bool lowPerf,
        in NRealismTheatreStage.LighthouseBeamFrameParams beamParams)
    {
        // 138 (Low-Perf: 76) cool-silver slanting North Atlantic rain streaks across 4 parallax tiers,
        // batched by exact stroke width into up to 6 native DrawMultilineColors(..., antialiased: true) icalls!
        const float windSlopeX = 0.40f;
        float invW = 1.0f / w;
        float invH = 1.0f / h;
        Array.Clear(_rainCounts, 0, RainBucketCount);

        int count = lowPerf ? LowPerfRainCount : RainCount;
        for (int i = 0; i < count; i++)
        {
            ref readonly RainDropStatic rd = ref RainDrops[i];
            int tier = rd.Tier;
            float cyc = NRealismTheatreStage.Wrap01(_t * rd.Speed + rd.H1 * 3.7f);

            float baseU = (rd.H2 * 1.28f - 0.18f) + cyc * (windSlopeX * 0.44f);
            float uy = -0.04f + 0.92f * cyc;
            float ux = NRealismTheatreStage.Wrap01(baseU);

            float streakLenPx = rd.StreakLenBase * pxScale;
            float dxPx = streakLenPx * 0.37f;
            float dyPx = streakLenPx * 0.93f;

            float endUx = ux + dxPx * invW;
            float endUy = uy + dyPx * invH;
            float midUx = 0.5f * (ux + endUx);
            float midUy = 0.5f * (uy + endUy);

            // Strictly skip/attenuate rain intersecting the Boss silhouette box [0.52..0.85, 0.22..0.60]
            float bossClear = MathF.Min(
                EvaluateBossClearMask(midUx, midUy),
                MathF.Min(EvaluateBossClearMask(ux, uy), EvaluateBossClearMask(endUx, endUy)));
            if (bossClear <= 0.02f)
                continue;

            float topFade = Godot.Mathf.SmoothStep(-0.02f, 0.06f, uy);
            float bottomFade = 1.0f - Godot.Mathf.SmoothStep(0.76f, 0.88f, uy);
            float horizEdgeFade = Godot.Mathf.SmoothStep(0.0f, 0.045f, ux) * (1.0f - Godot.Mathf.SmoothStep(0.955f, 1.0f, ux));
            float uiCalm = 1.0f - Godot.Mathf.SmoothStep(0.66f, 0.86f, midUy) * 0.62f;

            float alpha = rd.TierAlpha * topFade * bottomFade * horizEdgeFade * uiCalm * bossClear * a;
            if (alpha <= 0.009f)
                continue;

            Color col = tier >= 2 ? NRealismTheatreStage.StormSilver : NRealismTheatreStage.RainSlate;
            // Warm tungsten amber tint + subtle backlit lift via hoisted LighthouseBeamFrameParams
            float beamWarm = NRealismTheatreStage.EvaluateLighthouseBeamWarmth(midUx, midUy, in beamParams);
            if (beamWarm > 0.01f)
            {
                col = col.Lerp(NRealismTheatreStage.LighthouseTungsten, MathF.Min(0.68f, beamWarm * 0.68f));
                alpha = MathF.Min(0.42f, alpha * (1.0f + beamWarm * 0.48f));
            }

            Vector2 p0 = new(ux * w, uy * h);
            Vector2 p1 = new(p0.X + dxPx, p0.Y + dyPx);

            if (tier >= 2)
            {
                // Soft-tail -> crisp-head 2-segment documentary shutter motion-blur taper on near rain drops
                Vector2 pMid = new(p0.X + dxPx * 0.56f, p0.Y + dyPx * 0.56f);
                int tailBucket = tier == 2 ? 2 : 4;
                int headBucket = tailBucket + 1;
                int tc = _rainCounts[tailBucket];
                if (tc < RainBucketCap)
                {
                    int cIdx = tailBucket * RainBucketCap + tc;
                    _rainPts[cIdx * 2] = p0;
                    _rainPts[cIdx * 2 + 1] = pMid;
                    _rainCols[cIdx] = NRealismTheatreStage.WithAlpha(col, alpha * 0.44f);
                    _rainCounts[tailBucket] = tc + 1;
                }
                int hc = _rainCounts[headBucket];
                if (hc < RainBucketCap)
                {
                    int cIdx = headBucket * RainBucketCap + hc;
                    _rainPts[cIdx * 2] = pMid;
                    _rainPts[cIdx * 2 + 1] = p1;
                    _rainCols[cIdx] = NRealismTheatreStage.WithAlpha(col, alpha);
                    _rainCounts[headBucket] = hc + 1;
                }
            }
            else
            {
                int bc = _rainCounts[tier];
                if (bc < RainBucketCap)
                {
                    int cIdx = tier * RainBucketCap + bc;
                    _rainPts[cIdx * 2] = p0;
                    _rainPts[cIdx * 2 + 1] = p1;
                    _rainCols[cIdx] = NRealismTheatreStage.WithAlpha(col, alpha);
                    _rainCounts[tier] = bc + 1;
                }
            }
        }

        FlushRainBucket(0, 0.78f * pxScale);
        FlushRainBucket(1, 1.06f * pxScale);
        FlushRainBucket(2, 1.32f * 0.68f * pxScale);
        FlushRainBucket(3, 1.32f * pxScale);
        FlushRainBucket(4, 1.66f * 0.68f * pxScale);
        FlushRainBucket(5, 1.66f * pxScale);
    }

    private void FlushRainBucket(int bucket, float width)
    {
        int count = _rainCounts[bucket];
        if (count <= 0)
            return;
        int baseSeg = bucket * RainBucketCap;
        DrawMultilineColors(
            _rainPts.AsSpan(baseSeg * 2, count * 2),
            _rainCols.AsSpan(baseSeg, count),
            width,
            true);
    }

    private void DrawLensRainMicroBeads(
        Rid canvasRid,
        float w,
        float h,
        float a,
        float pxScale,
        bool lowPerf,
        Rid softMistRid)
    {
        // 12 (Low-Perf: 8) ultra-subtle translucent rainwater lens micro-beads in outer 16:9 vignette corners
        // -> 1 softMist puff batch + 1 untextured meniscus/catchlight triangle batch!
        _softMistBatch.Clear();
        int activeCount = 0;

        for (int i = 0; i < LensMicroBeads.Length; i++)
        {
            if (lowPerf && (i % 3 == 1))
                continue;

            ref readonly LensBeadSpec b = ref LensMicroBeads[i];
            float u = NRealismTheatreStage.Wrap01(_t / NRealismTheatreStage.SwellPeriod + b.PhaseOff);
            float env = Godot.Mathf.SmoothStep(0.0f, 0.15f, u) * (1.0f - Godot.Mathf.SmoothStep(0.84f, 1.0f, u));
            float beadAlpha = b.BaseAlpha * env * a;
            if (beadAlpha <= 0.004f)
                continue;

            float slip = Godot.Mathf.SmoothStep(0.55f, 0.92f, u);
            float slipVel = Godot.Mathf.SmoothStep(0.55f, 0.72f, u) * (1.0f - Godot.Mathf.SmoothStep(0.75f, 0.92f, u));
            float wobbleX = MathF.Sin(slip * MathF.Tau + NRealismTheatreStage.HashUnit(b.Seed + 3) * 6.0f) * 1.1f * slipVel;

            float cx = b.Ux * w + wobbleX * pxScale;
            float cy = b.Uy * h + slip * b.CreepPx * pxScale;
            float r = b.RadiusPx * pxScale;
            float rx = r * (1.00f - 0.05f * slipVel);
            float ry = r * (1.04f + 0.12f * slipVel);

            AddPuff(_softMistBatch, canvasRid, softMistRid, new Vector2(cx, cy - r * 0.08f), rx * 1.24f, ry * 1.24f, 0f,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.LensBeadRimDark, beadAlpha * 0.34f));
            AddPuff(_softMistBatch, canvasRid, softMistRid, new Vector2(cx, cy), rx * 1.02f, ry * 1.02f, 0f,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaMistSilver, beadAlpha * 0.62f));

            _lensBeadBuf[activeCount++] = new LensBeadSample(cx, cy, r, beadAlpha);
        }
        _softMistBatch.Flush(canvasRid, softMistRid);

        if (activeCount <= 0)
            return;

        // Pass 2: subtle dark top meniscus rim + crisp pale bottom inverted-sky highlight crescent + catchlight dot
        _triBatch.Clear();
        for (int i = 0; i < activeCount; i++)
        {
            ref readonly LensBeadSample bs = ref _lensBeadBuf[i];
            Vector2 center = new(bs.Cx, bs.Cy);
            float r = bs.R;
            float stroke = MathF.Max(0.75f, r * 0.20f);

            _triBatch.AddFeatheredEllipticalArc(
                canvasRid, center, r * 0.86f, 1.0f, MathF.PI * 1.14f, MathF.PI * 1.86f, 10,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.LensBeadRimDark, bs.Alpha * 0.85f),
                stroke);
            _triBatch.AddFeatheredEllipticalArc(
                canvasRid, center, r * 0.78f, 1.0f, MathF.PI * 0.16f, MathF.PI * 0.84f, 10,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.LensBeadSkyHighlight, bs.Alpha * 1.22f),
                stroke * 1.12f);

            if (r >= 3.2f * pxScale)
            {
                _triBatch.AddDisc(
                    canvasRid,
                    center + new Vector2(-r * 0.20f, r * 0.42f),
                    r * 0.19f,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.LensBeadSkyHighlight, bs.Alpha * 1.10f),
                    8);
            }
        }
        _triBatch.Flush(canvasRid);
    }

    private void DrawViewfinderHairlines(float w, float h, float a, float pxScale)
    {
        // Ultra-subtle, tasteful 35mm documentary viewfinder film-gate corner crop brackets (alpha ~ 0.16)
        // Batched into 2 native DrawMultiline icalls (down from 7!).
        float alpha = 0.16f * a;
        if (alpha <= 0.008f)
            return;

        Color lineCol = NRealismTheatreStage.WithAlpha(NRealismTheatreStage.ViewfinderHairline, alpha);
        Color tickCol = NRealismTheatreStage.WithAlpha(NRealismTheatreStage.ViewfinderHairline, alpha * 0.72f);

        float leftX = w * 0.108f;
        float rightX = w * 0.892f;
        float topY = h * 0.058f;
        float botY = h * 0.942f;
        float armX = w * 0.017f;
        float armY = h * 0.028f;
        float strokeW = 1.45f * pxScale;

        // Top-left ┌
        _vfBracketPts[0] = new Vector2(leftX, topY + armY);
        _vfBracketPts[1] = new Vector2(leftX, topY);
        _vfBracketPts[2] = new Vector2(leftX, topY);
        _vfBracketPts[3] = new Vector2(leftX + armX, topY);
        // Top-right ┐
        _vfBracketPts[4] = new Vector2(rightX - armX, topY);
        _vfBracketPts[5] = new Vector2(rightX, topY);
        _vfBracketPts[6] = new Vector2(rightX, topY);
        _vfBracketPts[7] = new Vector2(rightX, topY + armY);
        // Bottom-left └
        _vfBracketPts[8] = new Vector2(leftX, botY - armY);
        _vfBracketPts[9] = new Vector2(leftX, botY);
        _vfBracketPts[10] = new Vector2(leftX, botY);
        _vfBracketPts[11] = new Vector2(leftX + armX, botY);
        // Bottom-right ┘
        _vfBracketPts[12] = new Vector2(rightX - armX, botY);
        _vfBracketPts[13] = new Vector2(rightX, botY);
        _vfBracketPts[14] = new Vector2(rightX, botY);
        _vfBracketPts[15] = new Vector2(rightX, botY - armY);
        DrawMultiline(_vfBracketPts, lineCol, strokeW, true);

        float midX = w * 0.50f;
        float midY = h * 0.50f;
        float tickLen = 11f * pxScale;
        float tickW = 1.15f * pxScale;
        _vfTickPts[0] = new Vector2(midX - tickLen, topY);
        _vfTickPts[1] = new Vector2(midX + tickLen, topY);
        _vfTickPts[2] = new Vector2(leftX, midY - tickLen);
        _vfTickPts[3] = new Vector2(leftX, midY + tickLen);
        _vfTickPts[4] = new Vector2(rightX, midY - tickLen);
        _vfTickPts[5] = new Vector2(rightX, midY + tickLen);
        DrawMultiline(_vfTickPts, tickCol, tickW, true);
    }
}

/// <summary>
/// 60 FPS Optical Shutter Aperture Wave-Front Layer mounted inside <c>RealismWaveFrontProps</c>:
///   - Crisp expanding 6-blade hexagonal SLR camera aperture iris ring + inner lens-focus hairline
///   - 6 shutter-blade corner leaf glint ticks matching <c>eval_corridor_realism_aperture_sd()</c>
///   - 28 ballistic cool silver-white Atlantic sea-spray droplets riding along the expanding shutter front!
/// Strictly ZERO per-frame heap allocations in <c>_Draw()</c>.
/// </summary>
public partial class NRealismWaveFrontLayer : Control
{
    private const int IrisSegs = 48;
    private const int SprayCount = 28;
    private const int BladeCount = 6;

    // Preallocated polyline & batch scratch buffers -> ZERO per-frame GC allocations!
    private readonly Vector2[] _outerIrisPts = new Vector2[IrisSegs + 1];
    private readonly Vector2[] _innerIrisPts = new Vector2[IrisSegs + 1];
    private readonly Vector2[] _linePts = new Vector2[(BladeCount + SprayCount) * 2];
    private readonly Color[] _lineCols = new Color[BladeCount + SprayCount];
    private readonly NRealismTheatreStage.CanvasTriBatch _triBatch = new(768, 2048);

    private float _t;
    private float _waveProgress;
    private Vector2 _originUv = new(0.65f, 0.50f);
    private bool _entering = true;
    private bool _hasDrawnFrame;
    private float _lastDrawnTime;
    private float _lastWaveProgress;
    private bool _lastDrawnLowPerf;

    public int RiderCount => SprayCount + BladeCount;

    public override void _Ready()
    {
        // Driven exclusively via SyncState() from NRealismTheatreStage.PushCurrentState().
        SetProcess(false);
        SetPhysicsProcess(false);
    }

    internal void MarkHidden()
    {
        _hasDrawnFrame = false;
    }

    public void SyncState(float timeSeconds, float waveProgress, Vector2 originUv, bool entering, Vector2 hostSize) =>
        SyncState(timeSeconds, waveProgress, originUv, entering, hostSize, forceImmediate: true);

    internal void SyncState(float timeSeconds, float waveProgress, Vector2 originUv, bool entering, Vector2 hostSize, bool forceImmediate)
    {
        _t = timeSeconds;
        float clampedWp = Godot.Mathf.Clamp(waveProgress, 0f, 1f);
        bool enteringChanged = _entering != entering;
        _waveProgress = clampedWp;
        _originUv = originUv;
        _entering = entering;
        bool sizeChanged = Size != hostSize;
        if (sizeChanged)
            Size = hostSize;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        if (!forceImmediate &&
            lowPerf &&
            _hasDrawnFrame &&
            !sizeChanged &&
            !enteringChanged &&
            lowPerf == _lastDrawnLowPerf &&
            timeSeconds >= _lastDrawnTime &&
            (timeSeconds - _lastDrawnTime) < (NRealismTheatreStage.LowPerfRedrawInterval - 0.0005f) &&
            MathF.Abs(clampedWp - _lastWaveProgress) <= 0.03f)
        {
            return;
        }

        _hasDrawnFrame = true;
        _lastDrawnTime = timeSeconds;
        _lastWaveProgress = clampedWp;
        _lastDrawnLowPerf = lowPerf;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Size.X < 100f || Size.Y < 100f)
            return;

        float wp = _waveProgress;
        float env = Godot.Mathf.SmoothStep(0.0f, 0.06f, wp) * (1.0f - Godot.Mathf.SmoothStep(0.86f, 1.0f, wp));
        if (env <= 0.01f)
            return;

        float w = Size.X;
        float h = Size.Y;
        float maxDx = MathF.Max(_originUv.X, 1.0f - _originUv.X) * 2.133333f;
        float maxDy = MathF.Max(_originUv.Y, 1.0f - _originUv.Y);
        float maxFront = MathF.Sqrt(maxDx * maxDx + maxDy * maxDy) + 0.24f;
        float baseFront = wp * maxFront;
        if (baseFront < 0.025f)
            return;

        // 1. Pixel-locked 6-blade hexagonal optical shutter aperture contour + crisp inner focus hairline
        for (int i = 0; i <= IrisSegs; i++)
        {
            float ang = -MathF.PI + i * (MathF.Tau / IrisSegs);
            float rad = NRealismTheatreStage.EvalApertureRadiusAtAngle(ang, wp, baseFront);
            (float sinA, float cosA) = MathF.SinCos(ang);

            float uvX = _originUv.X + (cosA * rad) / 2.133333f;
            float uvY = _originUv.Y + sinA * rad;
            _outerIrisPts[i] = new Vector2(uvX * w, uvY * h);

            float innerRad = MathF.Max(0.008f, rad - 0.024f);
            float inUvX = _originUv.X + (cosA * innerRad) / 2.133333f;
            float inUvY = _originUv.Y + sinA * innerRad;
            _innerIrisPts[i] = new Vector2(inUvX * w, inUvY * h);
        }

        DrawPolyline(_outerIrisPts, NRealismTheatreStage.WithAlpha(NRealismTheatreStage.ShutterDarkSlate, 0.42f * env), 5.2f, true);
        DrawPolyline(_outerIrisPts, NRealismTheatreStage.WithAlpha(NRealismTheatreStage.StormSilver, 0.62f * env), 2.4f, true);
        DrawPolyline(_outerIrisPts, NRealismTheatreStage.WithAlpha(NRealismTheatreStage.OpticalFlashWhite, 0.82f * env), 1.25f, true);
        DrawPolyline(_innerIrisPts, NRealismTheatreStage.WithAlpha(NRealismTheatreStage.StormSilver, 0.34f * env), 1.15f, true);

        // 2. Six mechanical SLR aperture blade-hinge ticks + 3. 28 Atlantic sea-spray riders
        //    (all width 1.65f streaks batched into 1 DrawMultilineColors + all beads into 1 CanvasTriBatch!)
        Rid canvasRid = GetCanvasItem();
        _triBatch.Clear();
        int lineCount = 0;

        float rotBase = -wp * 0.52f;
        Color bladeLineCol = NRealismTheatreStage.WithAlpha(NRealismTheatreStage.OpticalFlashWhite, 0.68f * env);
        Color bladeDotCol = NRealismTheatreStage.WithAlpha(NRealismTheatreStage.OpticalFlashWhite, 0.78f * env);
        for (int b = 0; b < BladeCount; b++)
        {
            float cornerAng = rotBase + b * (MathF.Tau / BladeCount) + MathF.PI / 6.0f;
            float rad = NRealismTheatreStage.EvalApertureRadiusAtAngle(cornerAng, wp, baseFront);
            (float sinA, float cosA) = MathF.SinCos(cornerAng);
            Vector2 cornerPt = new(
                (_originUv.X + (cosA * rad) / 2.133333f) * w,
                (_originUv.Y + sinA * rad) * h);
            if (cornerPt.X < -40f || cornerPt.X > w + 40f || cornerPt.Y < -40f || cornerPt.Y > h + 40f)
                continue;

            Vector2 tangent = new(-sinA, cosA);
            Vector2 radial = new(cosA, sinA);
            _linePts[lineCount * 2] = cornerPt - tangent * 18f;
            _linePts[lineCount * 2 + 1] = cornerPt + tangent * 26f + radial * 7f;
            _lineCols[lineCount++] = bladeLineCol;
            _triBatch.AddDisc(canvasRid, cornerPt, 2.8f, bladeDotCol, 10);
        }

        float dirSign = _entering ? 1.0f : -1.0f;
        for (int i = 0; i < SprayCount; i++)
        {
            float h1 = NRealismTheatreStage.HashUnit(i * 19 + 7);
            float h2 = NRealismTheatreStage.HashUnit(i * 37 + 17);
            float h3 = NRealismTheatreStage.HashUnit(i * 59 + 3);

            float ang = -MathF.PI + (i + (h1 - 0.5f) * 0.64f) * (MathF.Tau / SprayCount);
            float radBase = NRealismTheatreStage.EvalApertureRadiusAtAngle(ang, wp, baseFront);
            float rad = radBase + ((h2 - 0.45f) * 0.044f) * dirSign;
            if (rad < 0.025f)
                continue;

            (float sinA, float cosA) = MathF.SinCos(ang);
            float uvX = _originUv.X + (cosA * rad) / 2.133333f;
            float uvY = _originUv.Y + sinA * rad;
            if (uvX < -0.02f || uvX > 1.02f || uvY < -0.02f || uvY > 1.02f)
                continue;

            Vector2 pos = new(uvX * w, uvY * h);
            Vector2 dir = new(cosA, sinA);
            float shimmer = 0.70f + 0.30f * MathF.Sin(_t * 8.5f + i * 2.1f);
            float alpha = (0.48f + 0.30f * h3) * shimmer * env;

            if ((i & 1) == 0)
            {
                float len = (10f + h3 * 16f) * env;
                _linePts[lineCount * 2] = pos - dir * len;
                _linePts[lineCount * 2 + 1] = pos;
                _lineCols[lineCount++] = NRealismTheatreStage.WithAlpha(NRealismTheatreStage.StormSilver, alpha * 0.76f);
                _triBatch.AddDisc(canvasRid, pos, 2.0f + h3 * 1.8f, NRealismTheatreStage.WithAlpha(NRealismTheatreStage.OpticalFlashWhite, alpha), 10);
            }
            else
            {
                float rBead = (3.2f + h3 * 3.8f) * env;
                _triBatch.AddDisc(canvasRid, pos, rBead * 1.9f, NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaMistGrey, alpha * 0.24f), 12);
                _triBatch.AddDisc(canvasRid, pos, rBead, NRealismTheatreStage.WithAlpha(NRealismTheatreStage.StormSilver, alpha * 0.72f), 10);
            }
        }

        if (lineCount > 0)
            DrawMultilineColors(_linePts.AsSpan(0, lineCount * 2), _lineCols.AsSpan(0, lineCount), 1.65f, true);
        _triBatch.Flush(canvasRid);
    }
}
