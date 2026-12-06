using System;
using Godot;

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

    // One-time statically cached procedural feathered radial textures -> ZERO per-frame _Draw() GC allocations!
    private static ImageTexture? _softMistTex;
    private static ImageTexture? _sprayPlumeTex;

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

        float t = _deterministicTime ?? _lastTimeSec;
        Vector2 hostSize = _wallHost!.Size;

        if (showStage && _atmosphereLayer != null && GodotObject.IsInstanceValid(_atmosphereLayer))
        {
            _atmosphereLayer.SyncState(t, _stageWeight, hostSize);
        }

        if (_waveActive && _waveFrontLayer != null && GodotObject.IsInstanceValid(_waveFrontLayer))
        {
            _waveFrontLayer.SyncState(t, _waveProgress, _waveOriginUv, _waveEntering, hostSize);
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
    /// Evaluates subtle warm tungsten illumination [0..1] inside the rotating dual-sided Fresnel
    /// lighthouse beam cone (<c>LighthousePeriod = 7.5s</c>, <c>LighthousePos = (0.2907, 0.1120)</c>)
    /// matching <c>sample_realism_corridor()</c> in GLSL so rain streaks catch the sweeping beam.
    /// </summary>
    internal static float EvaluateLighthouseBeamWarmth(float ux, float uy, float t)
    {
        if (uy >= ShelfY + 0.015f)
            return 0.0f;

        float dx = (ux - LighthousePos.X) * 2.133333f;
        float dy = uy - LighthousePos.Y;

        float theta = t * (MathF.Tau / LighthousePeriod);
        float sx = MathF.Sin(theta);
        float absSx = MathF.Abs(sx);
        float cz = MathF.Cos(theta);

        float beam = 0.0f;
        float sideVis = Godot.Mathf.SmoothStep(0.10f, 0.52f, absSx);
        if (sideVis > 0.004f)
        {
            const float tiltY = 0.082f;
            const float invLen = 0.996655f; // 1 / sqrt(1 + 0.082^2)
            float dirSign = sx >= 0.0f ? 1.0f : -1.0f;
            float reachRate = 1.24f / MathF.Max(absSx, 0.36f);

            // Primary forward Fresnel lobe
            float alongP = (dx * dirSign + dy * tiltY) * invLen;
            if (alongP > 0.010f)
            {
                float perpP = MathF.Abs((-dx * tiltY + dy * dirSign) * invLen);
                float coneW = 0.018f + alongP * 0.182f;
                float wu = perpP / coneW;
                float prof = MathF.Exp(-(wu * wu) * 1.38f);
                float reach = MathF.Exp(-alongP * reachRate) * Godot.Mathf.SmoothStep(0.010f, 0.050f, alongP);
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
                float reach = MathF.Exp(-alongS * (reachRate * 1.12f)) * Godot.Mathf.SmoothStep(0.010f, 0.050f, alongS);
                beam = MathF.Max(beam, prof * reach * sideVis * 0.64f);
            }
        }

        // Soft warm tungsten scatter directly around the glass lantern room
        float r2 = dx * dx + dy * dy;
        if (r2 < 0.052f)
        {
            float r = MathF.Sqrt(r2);
            float facingFlare = Godot.Mathf.SmoothStep(-0.18f, 0.96f, MathF.Abs(cz));
            float coreScatter = MathF.Exp(-r * 13.0f) * (0.42f + 0.58f * facingFlare) * 0.85f;
            beam = MathF.Max(beam, coreScatter);
        }

        float aboveShelf = 1.0f - Godot.Mathf.SmoothStep(ShelfY - 0.025f, ShelfY + 0.015f, uy);
        return Godot.Mathf.Clamp(beam * aboveShelf, 0.0f, 1.0f);
    }

    internal static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Godot.Mathf.Clamp(a, 0f, 1f));

    internal static float HashUnit(int n)
    {
        float v = MathF.Sin(n * 12.9898f + 78.233f) * 43758.5453f;
        return v - MathF.Floor(v);
    }

    private static float Hash2D(int ix, int iy, int seed)
    {
        float v = MathF.Sin(ix * 127.1f + iy * 311.7f + seed * 74.7f) * 43758.5453123f;
        return v - MathF.Floor(v);
    }

    private static float ValueNoise2D(float x, float y, int seed)
    {
        int ix = (int)MathF.Floor(x);
        int iy = (int)MathF.Floor(y);
        float fx = x - ix;
        float fy = y - iy;
        float ux = fx * fx * (3.0f - 2.0f * fx);
        float uy = fy * fy * (3.0f - 2.0f * fy);
        float a = Hash2D(ix, iy, seed);
        float b = Hash2D(ix + 1, iy, seed);
        float c = Hash2D(ix, iy + 1, seed);
        float d = Hash2D(ix + 1, iy + 1, seed);
        return Godot.Mathf.Lerp(Godot.Mathf.Lerp(a, b, ux), Godot.Mathf.Lerp(c, d, ux), uy);
    }

    internal static void EnsureProceduralTextures()
    {
        _ = GetSoftMistTexture();
        _ = GetSprayPlumeTexture();
    }

    private static byte ToChannelByte(float value) =>
        (byte)Math.Clamp((int)MathF.Round(Godot.Mathf.Clamp(value, 0f, 1f) * 255f), 0, 255);

    internal static ImageTexture GetSoftMistTexture()
    {
        if (_softMistTex != null && GodotObject.IsInstanceValid(_softMistTex))
            return _softMistTex;

        const int sz = 96;
        byte[] bytes = new byte[sz * sz * 4];
        int p = 0;
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            float dy = (y - half) / half;
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half;
                float r2 = dx * dx + dy * dy;
                float alpha = 0f;
                if (r2 < 1.0f)
                {
                    float r = MathF.Sqrt(r2);
                    float edge = 1.0f - r;
                    float smooth = edge * edge * (3.0f - 2.0f * edge);
                    alpha = smooth * smooth * MathF.Exp(-r2 * 0.85f);
                }
                bytes[p++] = 255;
                bytes[p++] = 255;
                bytes[p++] = 255;
                bytes[p++] = ToChannelByte(alpha);
            }
        }

        using Image img = Image.CreateFromData(sz, sz, false, Image.Format.Rgba8, bytes);
        _softMistTex = ImageTexture.CreateFromImage(img);
        return _softMistTex;
    }

    internal static ImageTexture GetSprayPlumeTexture()
    {
        if (_sprayPlumeTex != null && GodotObject.IsInstanceValid(_sprayPlumeTex))
            return _sprayPlumeTex;

        const int sz = 128;
        byte[] bytes = new byte[sz * sz * 4];
        int p = 0;
        float half = (sz - 1) * 0.5f;

        // Exact 3-4-5 orthogonal rotation matrix eliminates axis-aligned value-noise grid banding
        const float rotC = 0.8f;
        const float rotS = 0.6f;

        for (int y = 0; y < sz; y++)
        {
            float dy = (y - half) / half;
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half;
                float r2 = dx * dx + dy * dy;
                if (r2 >= 0.9216f) // r >= 0.96 hard zero cutoff
                {
                    bytes[p++] = 255;
                    bytes[p++] = 255;
                    bytes[p++] = 255;
                    bytes[p++] = 0;
                    continue;
                }

                float r = MathF.Sqrt(r2);
                float nx = (dx + 1.0f) * 0.5f;
                float ny = (dy + 1.0f) * 0.5f;

                // 2-octave organic domain warp breaks circular contour into ragged documentary spray
                float warpA = ValueNoise2D(nx * 3.6f + 1.7f, ny * 3.6f + 4.2f, 13) - 0.5f;
                float warpB = ValueNoise2D(nx * 7.4f + 6.1f, ny * 6.8f + 2.5f, 19) - 0.5f;
                float wx = nx + warpA * 0.16f + warpB * 0.07f;
                float wy = ny + warpB * 0.14f - warpA * 0.06f;

                float rWarped = Godot.Mathf.Clamp(r + (warpA * 0.36f + warpB * 0.20f) * MathF.Max(0.18f, r), 0f, 1f);
                float edge = 1.0f - rWarped;
                float radialEnv = edge * edge * (3.0f - 2.0f * edge);
                // Hard outer safety feather strictly to 0.0 at r = 0.96 (zero square border clipping!)
                float borderFade = 1.0f - Godot.Mathf.SmoothStep(0.66f, 0.96f, r);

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
                float filamentMask = 0.22f + 0.78f * Godot.Mathf.SmoothStep(0.20f, 0.82f, filRaw);

                float frothMask = 0.18f + 0.82f * Godot.Mathf.SmoothStep(0.24f, 0.80f, fbm);
                // Lower solid radial core (~0.28f) lets ragged rotated fBM + filaments dominate the plume body
                float alpha = radialEnv * radialEnv * 0.28f + radialEnv * frothMask * filamentMask * 0.82f;
                alpha *= borderFade * MathF.Exp(-r2 * 0.50f);

                // Subtle sky-lit top bias + frothy micro-relief without flat cartoonish shading
                float shade = Godot.Mathf.Clamp(0.86f + 0.12f * fbm + 0.03f * filFine - dy * 0.025f, 0.80f, 1.0f);
                byte shadeByte = ToChannelByte(shade);
                bytes[p++] = shadeByte;
                bytes[p++] = shadeByte;
                bytes[p++] = ToChannelByte(MathF.Min(1.0f, shade * 1.012f));
                bytes[p++] = ToChannelByte(alpha);
            }
        }

        using Image img = Image.CreateFromData(sz, sz, false, Image.Format.Rgba8, bytes);
        _sprayPlumeTex = ImageTexture.CreateFromImage(img);
        return _sprayPlumeTex;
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
    private const int RippleCount = 32;
    private const int ViewfinderBracketCount = 4;
    private const int RimWispSegmentCount = 14;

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

    // Preallocated scratch buffers -> ZERO per-frame GC allocations in _Draw()!
    private readonly Vector2[] _cornerBuf = new Vector2[3];
    private readonly Vector2[] _wispBuf = new Vector2[5];
    private readonly Vector2[] _gullBuf = new Vector2[7];
    private readonly PlumeSample[] _plumeBuf = new PlumeSample[8];

    private float _t;
    private float _presence;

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

    public void SyncState(float timeSeconds, float presence, Vector2 size)
    {
        _t = timeSeconds;
        _presence = Godot.Mathf.Clamp(presence, 0f, 1f);
        if (Size != size)
            Size = size;
        Visible = _presence > 0.01f;
        if (Visible)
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

        ImageTexture softMistTex = NRealismTheatreStage.GetSoftMistTexture();
        ImageTexture sprayPlumeTex = NRealismTheatreStage.GetSprayPlumeTexture();

        DrawOrganicWaveImpactMist(w, h, a, pxScale, softMistTex, sprayPlumeTex);
        DrawStormSeabirds(w, h, a, pxScale);
        DrawCliffBreakerGeysers(w, h, a, pxScale, softMistTex, sprayPlumeTex);
        DrawBasaltShelfSlapSplashes(w, h, a, pxScale, softMistTex, sprayPlumeTex);
        DrawBasaltRainRipples(w, h, a, pxScale);
        DrawSquallRainCurtains(w, h, a, pxScale, softMistTex);
        DrawSlantingAtlanticRain(w, h, a, pxScale);
        DrawLensRainMicroBeads(w, h, a, pxScale, softMistTex);
        DrawViewfinderHairlines(w, h, a, pxScale);
    }

    private void DrawPuff(ImageTexture tex, Vector2 center, float rx, float ry, float rotRad, Color color)
    {
        if (color.A <= 0.004f || rx < 1.5f || ry < 1.5f)
            return;

        DrawSetTransform(center, rotRad, Vector2.One);
        DrawTextureRect(tex, new Rect2(-rx, -ry, rx * 2.0f, ry * 2.0f), false, color);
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
        float w,
        float h,
        float a,
        float pxScale,
        ImageTexture softMistTex,
        ImageTexture sprayPlumeTex)
    {
        // Strictly C∞ wrap-safe two-layer mist architecture (ZERO 30-62px backward jump teleports!):
        //   (1) Continuous ambient cliff mist driven solely by smooth periodic sin/cos(TAU * _t / SwellPeriod) sway
        //   (2) Wave-coupled drifting spray-mist puffs whose alpha strictly reaches 0.0f at BOTH u = 0 and u = 1.
        float omega = MathF.Tau * (_t / NRealismTheatreStage.SwellPeriod);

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
                    DrawPuff(softMistTex, new Vector2(cx, cy), rx, ry, rot,
                        NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaMistSilver, ambAlpha));
                }
            }

            // (2) Wave-coupled drifting spray-mist puffs (strict zero-alpha boundary at u = 0 and u = 1!)
            float pA = NRealismTheatreStage.WavePhaseA(m.Ux, _t);
            float pB = NRealismTheatreStage.WavePhaseB(m.Ux, _t);

            for (int k = 0; k < 3; k++)
            {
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

                DrawPuff(k == 1 ? sprayPlumeTex : softMistTex, new Vector2(cx, cy), rx, ry, rot,
                    NRealismTheatreStage.WithAlpha(tint, alpha));
            }
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawStormSeabirds(float w, float h, float a, float pxScale)
    {
        // 4 distant storm-tossed North Atlantic seabirds (gulls / petrels) using real 2-segment
        // swept-back gull-wing kinematics (raised inner dihedral arm + bent drooping primary wingtips,
        // asymmetric flap-then-soar cadence, subtle banking roll — strictly ZERO cartoon V-shapes!).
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
            float cosR = MathF.Cos(rollRad);
            float sinR = MathF.Sin(rollRad);

            float lxWrist = -MathF.Cos(innerAng) * armLen * leftScale;
            float lyWrist = MathF.Sin(innerAng) * armLen;
            float lxTip = lxWrist - MathF.Cos(outerAng) * tipLen * leftScale;
            float lyTip = lyWrist + MathF.Sin(outerAng) * tipLen;
            float lxMid = Godot.Mathf.Lerp(lxWrist, lxTip, 0.52f);
            float lyMid = Godot.Mathf.Lerp(lyWrist, lyTip, 0.52f) - halfSpan * 0.06f * (1.0f - 0.5f * flapWindow);

            float rxWrist = MathF.Cos(innerAng) * armLen * rightScale;
            float ryWrist = MathF.Sin(innerAng) * armLen;
            float rxTip = rxWrist + MathF.Cos(outerAng) * tipLen * rightScale;
            float ryTip = ryWrist + MathF.Sin(outerAng) * tipLen;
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
            float beamWarm = NRealismTheatreStage.EvaluateLighthouseBeamWarmth(ux, uy, _t);
            if (beamWarm > 0.02f)
                wingCol = wingCol.Lerp(NRealismTheatreStage.LighthouseTungsten, beamWarm * 0.28f);

            float tipStroke = (1.05f + 0.32f * size01) * pxScale;
            float armStroke = (1.50f + 0.45f * size01) * pxScale;

            // Subtle pale-belly underside catchlight right under torso
            Vector2 bodyDir = new Vector2(flightSign * cosR, flightSign * sinR);
            float bodyHalf = halfSpan * 0.24f;
            Vector2 bellyShift = new(0f, (0.78f + 0.25f * size01) * pxScale);
            DrawLine(
                _gullBuf[3] - bodyDir * (bodyHalf * 0.75f) + bellyShift,
                _gullBuf[3] + bodyDir * (bodyHalf * 0.85f) + bellyShift,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.GullBellyPale, alpha * 0.48f),
                (0.95f + 0.25f * size01) * pxScale,
                true);

            // Tapered 2-segment swept gull wings + denser inner arm + tiny fuselage silhouette
            Color drawWing = NRealismTheatreStage.WithAlpha(wingCol, alpha);
            DrawPolyline(_gullBuf, drawWing, tipStroke, true);
            DrawLine(_gullBuf[2], _gullBuf[3], drawWing, armStroke, true);
            DrawLine(_gullBuf[3], _gullBuf[4], drawWing, armStroke, true);
            DrawLine(
                _gullBuf[3] - bodyDir * bodyHalf,
                _gullBuf[3] + bodyDir * (bodyHalf * 1.15f),
                NRealismTheatreStage.WithAlpha(wingCol, alpha * 1.05f),
                armStroke * 0.96f,
                true);
        }
    }

    private void DrawCliffBreakerGeysers(
        float w,
        float h,
        float a,
        float pxScale,
        ImageTexture softMistTex,
        ImageTexture sprayPlumeTex)
    {
        for (int i = 0; i < CliffGeysers.Length; i++)
        {
            GeyserSpec g = CliffGeysers[i];
            float pA = NRealismTheatreStage.WavePhaseA(g.Ux, _t);
            float pB = NRealismTheatreStage.WavePhaseB(g.Ux, _t);

            // Secondary lighter breaker (WavePhaseB, 0.58x scale) rendered behind primary heroic slam
            DrawGeyserEruption(g, pB, 0.58f, 0.72f, 1009, w, h, a, pxScale, softMistTex, sprayPlumeTex);
            // Primary heavy North Atlantic breaker (WavePhaseA, 1.00x scale)
            DrawGeyserEruption(g, pA, 1.00f, 1.00f, 0, w, h, a, pxScale, softMistTex, sprayPlumeTex);
        }
    }

    private void DrawGeyserEruption(
        in GeyserSpec g,
        float p,
        float scale,
        float alphaMul,
        int seedOffset,
        float w,
        float h,
        float a,
        float pxScale,
        ImageTexture softMistTex,
        ImageTexture sprayPlumeTex)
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
                DrawPuff(sprayPlumeTex, new Vector2(bx - rx * 0.06f, by + ry * 0.22f), rx * 1.04f, ry * 0.86f, rot,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SprayShadowSlate, burstAlpha * 0.38f));
                DrawPuff(sprayPlumeTex, new Vector2(bx, by), rx, ry, rot,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaSprayBright, burstAlpha));
            }
        }

        // 2. Ballistic billowing mist-plume fan (5..7 overlapping shredded spray plumes)
        //    Launching upward with decelerating gravity (vy*u - 0.5*g*u^2), shearing rightward on storm wind (+vx*u).
        //    Collected into preallocated _plumeBuf (zero GC) so ALL cool slate undersides paint strictly behind sky-lit crests!
        int sampleCount = 0;
        int plumeLimit = Math.Min(g.PlumeCount, _plumeBuf.Length);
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

            float fanFrac = g.PlumeCount > 1 ? (float)j / (g.PlumeCount - 1) : 0.5f;
            float centerBias = 1.0f - 0.34f * MathF.Abs(fanFrac * 2.0f - 1.0f);

            float apexH = g.PeakHeightPx * scale * (0.60f + 0.28f * h2) * centerBias;
            float uApex = 0.52f + h3 * 0.11f;
            float grav = 2.0f * apexH / (uApex * uApex);
            float vy = grav * uApex;
            float rawRise = vy * u - 0.5f * grav * u * u;
            // Subtle updraft buoyancy keeps aerosolized sea-spray drifting just above the surf as it shears downwind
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

            // Wind-sheared anisotropic billow (taller during initial jet, elongated downwind as it evaporates)
            float rx = rad * Godot.Mathf.Lerp(0.90f, 1.46f, u);
            float ry = rad * Godot.Mathf.Lerp(1.16f, 0.78f, u);
            float rot = 0.16f + 0.36f * u + (fanFrac - 0.5f) * 0.42f + (h1 - 0.5f) * 0.90f;

            // Guard left-fan plume body & feathered margin cleanly clear of white stone lighthouse tower (x < 0.318, y < 0.33)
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

        // (2a) Cool dark-slate shadowed underside layer beneath bright crests for genuine 3D documentary volume
        for (int s = 0; s < sampleCount; s++)
        {
            ref readonly PlumeSample ps = ref _plumeBuf[s];
            float shadeAlpha = ps.CoreAlpha * 0.44f * (1.0f - 0.52f * ps.U);
            if (shadeAlpha <= 0.004f)
                continue;

            DrawPuff(sprayPlumeTex,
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

            DrawPuff(softMistTex,
                new Vector2(ps.Px, ps.Py),
                ps.Rx * 1.24f, ps.Ry * 1.18f, ps.Rot * 0.55f,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaMistGrey, ps.CoreAlpha * 0.26f));
            DrawPuff(sprayPlumeTex,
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
            float wispRx = wispRy * (2.25f + 0.35f * ps.H1); // rx / ry ~= 2.4
            float wispRot = 0.05f + 0.11f * wispU + (ps.H3 - 0.5f) * 0.08f;
            float wispAlpha = ps.CoreAlpha * 0.54f * wispEnv * wClear;
            Color wispTint = NRealismTheatreStage.SeaSprayBright.Lerp(NRealismTheatreStage.SeaMistSilver, 0.52f);

            DrawPuff(sprayPlumeTex, new Vector2(wx, wy), wispRx, wispRy, wispRot,
                NRealismTheatreStage.WithAlpha(wispTint, wispAlpha));
        }

        // Reset transform back to canvas pixel space before drawing ballistic water droplets!
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // 3. 16..20 crisp tiny ballistic water droplets arcing up and raining back down into the surf
        for (int d = 0; d < g.DropletCount; d++)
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

            // Motion-blurred tangent along instantaneous parabolic trajectory (35mm 1/250s shutter look)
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
                DrawLine(tail, pos, NRealismTheatreStage.WithAlpha(dropCol, dropAlpha * 0.62f), (0.85f + 0.50f * h3) * pxScale, true);
            }

            float beadR = (0.95f + 1.15f * h3) * MathF.Max(0.68f, scale) * pxScale;
            DrawCircle(pos, beadR, NRealismTheatreStage.WithAlpha(dropCol, dropAlpha));
        }
    }

    private void DrawBasaltShelfSlapSplashes(
        float w,
        float h,
        float a,
        float pxScale,
        ImageTexture softMistTex,
        ImageTexture sprayPlumeTex)
    {
        float shelfY = NRealismTheatreStage.ShelfY * h;

        // 1. Subtle thin translucent lacy horizontal mist wisps hugging the surging wave rim along y = 0.5406f
        for (int s = 0; s < RimWispSegmentCount; s++)
        {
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

            DrawPuff(sprayPlumeTex, new Vector2(cx, cy), rx, ry, rot,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaSprayBright, wispAlpha));
        }

        // Reset transform before drawing fine broken lacy surf-rim polyline highlights
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        for (int s = 0; s < RimWispSegmentCount; s++)
        {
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
                float kf = (float)k / 4.0f;
                float arch = MathF.Sin(kf * MathF.PI);
                float jitter = (NRealismTheatreStage.HashUnit(s * 131 + k * 29 + 5) - 0.5f) * 2.4f * pxScale;
                _wispBuf[k] = new Vector2(cx + (kf - 0.5f) * spanPx, shelfY - arch * liftMax + jitter);
            }
            float lineAlpha = (underBoss ? 0.13f : 0.24f) * crestEnv * a;
            DrawPolyline(_wispBuf, NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaSprayBright, lineAlpha), 1.20f * pxScale, true);
        }

        // 2. 6 staggered ballistic basalt-shelf edge slap splashes (0.09, 0.24, 0.39, 0.55, 0.72, 0.89)
        for (int i = 0; i < ShelfSplashes.Length; i++)
        {
            ShelfSplashSpec sp = ShelfSplashes[i];
            float pA = NRealismTheatreStage.WavePhaseA(sp.Ux, _t);
            float pB = NRealismTheatreStage.WavePhaseB(sp.Ux, _t);

            DrawShelfSplashBurst(sp, pB, 0.60f, 0.66f, 2027, w, shelfY, a, pxScale, softMistTex, sprayPlumeTex);
            DrawShelfSplashBurst(sp, pA, 1.00f, 1.00f, 0, w, shelfY, a, pxScale, softMistTex, sprayPlumeTex);
        }
    }

    private void DrawShelfSplashBurst(
        in ShelfSplashSpec sp,
        float p,
        float scale,
        float alphaMul,
        int seedOffset,
        float w,
        float shelfY,
        float a,
        float pxScale,
        ImageTexture softMistTex,
        ImageTexture sprayPlumeTex)
    {
        if (p <= 0.02f || p >= 0.46f)
            return;

        float baseX = sp.Ux * w;
        int seedBase = sp.Seed + seedOffset;
        float uNorm = (p - 0.02f) / 0.44f;

        // Compact white-silver spray arc kicking up off the dark basalt edge (peaking sharply near p ~= 0.13)
        float slapRise = Godot.Mathf.SmoothStep(0.02f, 0.125f, p);
        float slapFall = 1.0f - Godot.Mathf.SmoothStep(0.14f, 0.46f, p);
        float burstEnv = slapRise * slapFall;

        if (burstEnv > 0.008f)
        {
            float baseRx = sp.SpreadPx * scale * (0.78f + 0.58f * uNorm) * pxScale;
            float baseRy = (5.0f + sp.PeakHeightPx * 0.22f * burstEnv) * scale * pxScale;
            DrawPuff(softMistTex,
                new Vector2(baseX + uNorm * 14.0f * scale * pxScale, shelfY - baseRy * 0.45f),
                baseRx * 1.25f, baseRy * 1.15f, 0.04f,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaMistGrey, sp.BaseAlpha * 0.40f * alphaMul * burstEnv * a));
        }

        for (int j = 0; j < sp.PuffCount; j++)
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

            float fanFrac = sp.PuffCount > 1 ? (float)j / (sp.PuffCount - 1) : 0.5f;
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

            DrawPuff(sprayPlumeTex, new Vector2(px, py), rx, ry, rot, NRealismTheatreStage.WithAlpha(tint, puffAlpha));
        }

        // Reset transform back to canvas pixel space before drawing leaping shelf droplets!
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        for (int d = 0; d < sp.DropletCount; d++)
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
                DrawLine(tail, pos, NRealismTheatreStage.WithAlpha(dropCol, dropAlpha * 0.58f), (0.80f + 0.35f * h3) * pxScale, true);
            }

            float beadR = (sp.UnderBoss ? 0.85f + 0.55f * h3 : 0.95f + 0.85f * h3) * MathF.Max(0.68f, scale) * pxScale;
            DrawCircle(pos, beadR, NRealismTheatreStage.WithAlpha(dropCol, dropAlpha));
        }
    }

    private void DrawBasaltRainRipples(float w, float h, float a, float pxScale)
    {
        // 32 flat perspective dual-ring ripples + dark trough shadow rings + early vertical pin-jet bounce crowns
        // across the wet basalt shelf (ux in [0.085, 0.915], uy in [0.590, 0.882]), strictly scaled by pxScale.
        // Integer cycles over SwellPeriod (4.20s) keep 4.20s showcase loops 100% seamless with zero pop!
        for (int i = 0; i < RippleCount; i++)
        {
            float h1 = NRealismTheatreStage.HashUnit(i * 31 + 11);
            float h2 = NRealismTheatreStage.HashUnit(i * 47 + 23);

            int cyclesPerLoop = (i % 3 == 0) ? 3 : 2; // 0.476 Hz / 0.714 Hz organic rainfall cadence
            float speed = cyclesPerLoop / NRealismTheatreStage.SwellPeriod;
            float phase = _t * speed + h1 * 4.7f;
            int rawIdx = (int)MathF.Floor(phase);
            float cyc = phase - rawIdx;
            int dropIdx = ((rawIdx % cyclesPerLoop) + cyclesPerLoop) % cyclesPerLoop;

            float ux = 0.085f + NRealismTheatreStage.HashUnit(dropIdx * 73 + i * 17 + 3) * 0.830f;
            float uy = 0.590f + NRealismTheatreStage.HashUnit(dropIdx * 97 + i * 29 + 9) * 0.292f;

            float depth01 = Godot.Mathf.Clamp((uy - NRealismTheatreStage.ShelfY) / (1.0f - NRealismTheatreStage.ShelfY), 0f, 1f);
            float heroHpCalm = EvaluateRectBoxAttenuation(ux, uy, 0.14f, 0.48f, 0.68f, 0.82f, 0.025f, 0.38f);
            float bossHpCalm = EvaluateRectBoxAttenuation(ux, uy, 0.47f, 0.89f, 0.68f, 0.78f, 0.025f, 0.38f);
            float hpCalm = MathF.Min(heroHpCalm, bossHpCalm);

            float env = Godot.Mathf.SmoothStep(0.0f, 0.08f, cyc) * (1.0f - Godot.Mathf.SmoothStep(0.44f, 1.0f, cyc));
            float baseSilver = Godot.Mathf.Lerp(0.21f, 0.31f, depth01 * 0.72f + h2 * 0.28f);
            float rippleAlpha = baseSilver * env * hpCalm * a;
            if (rippleAlpha <= 0.008f)
                continue;

            float perspScale = Godot.Mathf.Lerp(0.62f, 1.26f, depth01);
            float expandEase = 1.0f - (1.0f - cyc) * (1.0f - cyc);
            float radius = Godot.Mathf.Lerp(3.6f, 22.0f + h2 * 6.5f, expandEase) * perspScale * pxScale;
            float squashY = Godot.Mathf.Lerp(0.19f, 0.27f, depth01);
            float strokeW = Godot.Mathf.Lerp(1.65f, 0.85f, cyc) * pxScale;

            DrawSetTransform(new Vector2(ux * w, uy * h), 0f, new Vector2(1.0f, squashY));

            // Faint dark trough shadow ring tucked just inside the raised specular water crest
            float troughAlpha = 0.11f * (0.80f + 0.26f * depth01) * env * hpCalm * a;
            if (radius > 3.0f * pxScale)
            {
                DrawArc(
                    Vector2.Zero,
                    radius * 0.89f,
                    0f,
                    MathF.Tau,
                    20,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.RippleTroughDark, troughAlpha),
                    MathF.Max(0.85f * pxScale, strokeW * 1.28f),
                    true);
            }

            // Crisp outer concentric cool-silver ripple ring + slightly brighter sky-facing back-rim arc
            DrawArc(
                Vector2.Zero,
                radius,
                0f,
                MathF.Tau,
                22,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.BasaltRippleSilver, rippleAlpha * 0.76f),
                strokeW,
                true);
            DrawArc(
                Vector2.Zero,
                radius,
                MathF.PI * 1.06f,
                MathF.PI * 1.94f,
                14,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SprayDropletWhite, rippleAlpha),
                strokeW * 1.05f,
                true);

            // Crisp secondary inner concentric splash ring
            if (cyc > 0.06f && cyc < 0.72f && radius > 6.0f * pxScale)
            {
                float innerT = (cyc - 0.06f) / 0.66f;
                float innerAlpha = rippleAlpha * (1.0f - innerT) * 0.62f;
                DrawArc(
                    Vector2.Zero,
                    radius * 0.56f,
                    0f,
                    MathF.Tau,
                    18,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.StormSilver, innerAlpha),
                    Godot.Mathf.Lerp(1.25f, 0.70f, innerT) * pxScale,
                    true);
            }
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // Pass 2 (unsquashed canvas pixel space): tiny vertical impact pin-jet & 2-3 micro-droplet bounce crown during cyc < 0.22
        for (int i = 0; i < RippleCount; i++)
        {
            float h1 = NRealismTheatreStage.HashUnit(i * 31 + 11);
            int cyclesPerLoop = (i % 3 == 0) ? 3 : 2;
            float speed = cyclesPerLoop / NRealismTheatreStage.SwellPeriod;
            float phase = _t * speed + h1 * 4.7f;
            int rawIdx = (int)MathF.Floor(phase);
            float cyc = phase - rawIdx;
            if (cyc >= 0.22f || cyc <= 0.002f)
                continue;

            int dropIdx = ((rawIdx % cyclesPerLoop) + cyclesPerLoop) % cyclesPerLoop;
            float h2 = NRealismTheatreStage.HashUnit(i * 47 + 23);
            float ux = 0.085f + NRealismTheatreStage.HashUnit(dropIdx * 73 + i * 17 + 3) * 0.830f;
            float uy = 0.590f + NRealismTheatreStage.HashUnit(dropIdx * 97 + i * 29 + 9) * 0.292f;

            float depth01 = Godot.Mathf.Clamp((uy - NRealismTheatreStage.ShelfY) / (1.0f - NRealismTheatreStage.ShelfY), 0f, 1f);
            float heroHpCalm = EvaluateRectBoxAttenuation(ux, uy, 0.14f, 0.48f, 0.68f, 0.82f, 0.025f, 0.38f);
            float bossHpCalm = EvaluateRectBoxAttenuation(ux, uy, 0.47f, 0.89f, 0.68f, 0.78f, 0.025f, 0.38f);
            float hpCalm = MathF.Min(heroHpCalm, bossHpCalm);

            float jc = cyc / 0.22f;
            float perspScale = Godot.Mathf.Lerp(0.64f, 1.24f, depth01);
            float baseSilver = Godot.Mathf.Lerp(0.21f, 0.31f, depth01 * 0.72f + h2 * 0.28f);
            float cx = ux * w;
            float cy = uy * h;

            // Vertical Worthington impact pin-jet rising and collapsing cleanly
            float jetEnv = MathF.Sin(jc * MathF.PI);
            float jetAlpha = baseSilver * 1.18f * jetEnv * hpCalm * a;
            if (jetAlpha > 0.01f)
            {
                float jetH = (4.6f + h2 * 4.4f) * perspScale * pxScale * MathF.Sin(MathF.Min(1.0f, jc * 1.12f) * MathF.PI);
                Vector2 tip = new(cx, cy - jetH);
                DrawLine(
                    new Vector2(cx, cy),
                    tip,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SprayDropletWhite, jetAlpha),
                    (1.00f + 0.35f * depth01) * pxScale,
                    true);
                DrawCircle(tip, (0.85f + 0.28f * depth01) * perspScale * pxScale,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SprayDropletWhite, jetAlpha * 1.05f));
            }

            // 2-3 arcing micro-droplet bounce crown beads
            int crownN = (i & 1) == 0 ? 3 : 2;
            float crownEnv = Godot.Mathf.SmoothStep(0.0f, 0.16f, jc) * (1.0f - Godot.Mathf.SmoothStep(0.62f, 1.0f, jc));
            float crownAlpha = baseSilver * 1.06f * crownEnv * hpCalm * a;
            if (crownAlpha <= 0.01f)
                continue;

            for (int c = 0; c < crownN; c++)
            {
                float side = crownN == 2 ? (c == 0 ? -1.0f : 1.0f) : (c - 1.0f);
                float ch = NRealismTheatreStage.HashUnit(dropIdx * 41 + i * 23 + c * 13);
                float bx = cx + (side * (2.4f + 6.4f * jc) + (ch - 0.5f) * 2.2f * jc) * perspScale * pxScale;
                float peakY = (c == 1 && crownN == 3 ? 8.2f : 5.0f) + ch * 3.0f;
                float by = cy - (4.0f * jc * (1.0f - jc) * peakY) * perspScale * pxScale;
                float beadR = (0.72f + 0.36f * depth01) * (1.0f - 0.32f * jc) * perspScale * pxScale;
                DrawCircle(new Vector2(bx, by), beadR,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SprayDropletWhite, crownAlpha));
            }
        }
    }

    private void DrawSquallRainCurtains(float w, float h, float a, float pxScale, ImageTexture softMistTex)
    {
        // 3 broad, soft drifting diagonal squall-veil rain curtains aligned with wind slant (0.37, 0.93),
        // strictly above ShelfY (0.5406) and clear of Boss silhouette box x in [0.52, 0.85], y in [0.22, 0.60].
        // Local +Y rotated by -atan2(0.37, 0.93) maps cleanly onto (+0.37, +0.93) down-and-right in Godot 2D.
        const float windRotRad = -0.3786f;
        for (int i = 0; i < SquallCurtains.Length; i++)
        {
            SquallCurtainSpec sc = SquallCurtains[i];
            float u = NRealismTheatreStage.Wrap01(_t / NRealismTheatreStage.SwellPeriod + sc.PhaseOff);
            float env = Godot.Mathf.SmoothStep(0.0f, 0.28f, u) * (1.0f - Godot.Mathf.SmoothStep(0.68f, 1.0f, u));
            if (env <= 0.008f)
                continue;

            float ux = Godot.Mathf.Lerp(sc.UxStart, sc.UxEnd, u);
            float uy = sc.Uy + MathF.Sin(u * MathF.Tau + i * 1.7f) * 0.008f;

            // Keep curtain strictly clear of Boss silhouette box and softly tempered over lighthouse tower stonework
            float bossClear = EvaluateBossClearMask(ux, uy);
            if (bossClear <= 0.02f)
                continue;
            float lhCalm = Godot.Mathf.Lerp(0.55f, 1.0f, EvaluateLighthouseTowerGuard(ux, uy));

            float alpha = sc.BaseAlpha * env * bossClear * lhCalm * a;
            if (alpha <= 0.003f)
                continue;

            Color tint = NRealismTheatreStage.SeaMistSilver;
            float beamWarm = NRealismTheatreStage.EvaluateLighthouseBeamWarmth(ux, uy, _t);
            if (beamWarm > 0.01f)
                tint = tint.Lerp(NRealismTheatreStage.LighthouseTungsten, beamWarm * 0.26f);

            DrawPuff(softMistTex,
                new Vector2(ux * w, uy * h),
                sc.RxPx * pxScale,
                sc.RyPx * pxScale,
                windRotRad,
                NRealismTheatreStage.WithAlpha(tint, alpha));
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawSlantingAtlanticRain(float w, float h, float a, float pxScale)
    {
        // 138 cool-silver slanting North Atlantic rain streaks across 4 parallax tiers (scaled by pxScale),
        // with soft-tail -> crisp-head 2-segment taper on near drops, smooth top/bottom/horizontal-wrap fades
        // (zero pop-in/out!), and subtle warm tungsten tinting through the rotating 7.5s dual-sided Fresnel beam.
        const float windSlopeX = 0.40f;
        for (int i = 0; i < RainCount; i++)
        {
            int bucket = i % 10;
            int tier = bucket <= 2 ? 0 : (bucket <= 5 ? 1 : (bucket <= 8 ? 2 : 3));
            float h1 = NRealismTheatreStage.HashUnit(i * 23 + 13);
            float h2 = NRealismTheatreStage.HashUnit(i * 41 + 29);
            float h3 = NRealismTheatreStage.HashUnit(i * 67 + 5);

            // Integer loop cycle counts over SwellPeriod (4.20s) keep 4.20s GIF wrap seamless across 5 parallax speeds
            int cycles = tier switch
            {
                0 => h3 < 0.55f ? 3 : 4, // 0.714 / 0.952 Hz (far fine drizzle)
                1 => h3 < 0.50f ? 4 : 5, // 0.952 / 1.190 Hz (mid-far storm rain)
                2 => h3 < 0.50f ? 5 : 6, // 1.190 / 1.429 Hz (mid-near rain)
                _ => h3 < 0.45f ? 6 : 7, // 1.429 / 1.667 Hz (near fast camera rain)
            };
            float speed = cycles / NRealismTheatreStage.SwellPeriod;

            float cyc = NRealismTheatreStage.Wrap01(_t * speed + h1 * 3.7f);

            // Rain falls diagonally from upper-left to lower-right across full coastal canvas
            float baseU = (h2 * 1.28f - 0.18f) + cyc * (windSlopeX * 0.44f);
            float uy = Godot.Mathf.Lerp(-0.04f, 0.88f, cyc);
            float ux = NRealismTheatreStage.Wrap01(baseU);

            float streakLenPx = (tier switch
            {
                0 => 16f + h3 * 9f,
                1 => 26f + h3 * 12f,
                2 => 38f + h3 * 15f,
                _ => 54f + h3 * 19f,
            }) * pxScale;
            float dxPx = streakLenPx * 0.37f;
            float dyPx = streakLenPx * 0.93f;

            float endUx = ux + dxPx / w;
            float endUy = uy + dyPx / h;
            float midUx = 0.5f * (ux + endUx);
            float midUy = 0.5f * (uy + endUy);

            // Strictly skip/attenuate rain intersecting the Boss silhouette box [0.52..0.85, 0.22..0.60]
            float bossClear = MathF.Min(
                EvaluateBossClearMask(midUx, midUy),
                MathF.Min(EvaluateBossClearMask(ux, uy), EvaluateBossClearMask(endUx, endUy)));
            if (bossClear <= 0.02f)
                continue;

            // Smooth top, bottom (0.76 -> 0.88), and horizontal wrap edge fades so streaks NEVER pop in/out!
            float topFade = Godot.Mathf.SmoothStep(-0.02f, 0.06f, uy);
            float bottomFade = 1.0f - Godot.Mathf.SmoothStep(0.76f, 0.88f, uy);
            float horizEdgeFade = Godot.Mathf.SmoothStep(0.0f, 0.045f, ux) * (1.0f - Godot.Mathf.SmoothStep(0.955f, 1.0f, ux));
            float uiCalm = 1.0f - Godot.Mathf.SmoothStep(0.66f, 0.86f, midUy) * 0.62f;

            float tierAlpha = tier switch
            {
                0 => 0.095f,
                1 => 0.145f,
                2 => 0.195f,
                _ => 0.255f,
            };
            float alpha = tierAlpha * topFade * bottomFade * horizEdgeFade * uiCalm * bossClear * a;
            if (alpha <= 0.009f)
                continue;

            Color col = tier >= 2 ? NRealismTheatreStage.StormSilver : NRealismTheatreStage.RainSlate;
            // Warm tungsten amber tint + subtle backlit lift when cutting through the rotating 7.5s Fresnel beam
            float beamWarm = NRealismTheatreStage.EvaluateLighthouseBeamWarmth(midUx, midUy, _t);
            if (beamWarm > 0.01f)
            {
                col = col.Lerp(NRealismTheatreStage.LighthouseTungsten, Godot.Mathf.Clamp(beamWarm * 0.68f, 0f, 0.68f));
                alpha = MathF.Min(0.42f, alpha * (1.0f + beamWarm * 0.48f));
            }

            float lineW = (tier switch
            {
                0 => 0.78f,
                1 => 1.06f,
                2 => 1.32f,
                _ => 1.66f,
            }) * pxScale;

            Vector2 p0 = new(ux * w, uy * h);
            Vector2 p1 = new(p0.X + dxPx, p0.Y + dyPx);

            if (tier >= 2)
            {
                // Soft-tail -> crisp-head 2-segment documentary shutter motion-blur taper on near rain drops
                Vector2 pMid = new(p0.X + dxPx * 0.56f, p0.Y + dyPx * 0.56f);
                DrawLine(p0, pMid, NRealismTheatreStage.WithAlpha(col, alpha * 0.44f), lineW * 0.68f, true);
                DrawLine(pMid, p1, NRealismTheatreStage.WithAlpha(col, alpha), lineW, true);
            }
            else
            {
                DrawLine(p0, p1, NRealismTheatreStage.WithAlpha(col, alpha), lineW, true);
            }
        }
    }

    private void DrawLensRainMicroBeads(float w, float h, float a, float pxScale, ImageTexture softMistTex)
    {
        // 12 ultra-subtle translucent rainwater lens micro-beads strictly tucked into the 4 outer 16:9 vignette corners
        // (ux in [0.088, 0.158] & [0.842, 0.912], uy in [0.04, 0.23] & [0.80, 0.94]) — zero HUD/Boss/4P overlap!
        // Pass 1: soft out-of-focus refractive bokeh discs (DrawSetTransform via DrawPuff)
        for (int i = 0; i < LensMicroBeads.Length; i++)
        {
            LensBeadSpec b = LensMicroBeads[i];
            float u = NRealismTheatreStage.Wrap01(_t / NRealismTheatreStage.SwellPeriod + b.PhaseOff);
            float env = Godot.Mathf.SmoothStep(0.0f, 0.15f, u) * (1.0f - Godot.Mathf.SmoothStep(0.84f, 1.0f, u));
            float beadAlpha = b.BaseAlpha * env * a;
            if (beadAlpha <= 0.004f)
                continue;

            // Stick-slip surface tension creep: adheres still until u = 0.55, then gently creeps downward
            float slip = Godot.Mathf.SmoothStep(0.55f, 0.92f, u);
            float slipVel = Godot.Mathf.SmoothStep(0.55f, 0.72f, u) * (1.0f - Godot.Mathf.SmoothStep(0.75f, 0.92f, u));
            float wobbleX = MathF.Sin(slip * MathF.Tau + NRealismTheatreStage.HashUnit(b.Seed + 3) * 6.0f) * 1.1f * slipVel;

            float cx = b.Ux * w + wobbleX * pxScale;
            float cy = b.Uy * h + slip * b.CreepPx * pxScale;
            float r = b.RadiusPx * pxScale;
            float rx = r * (1.00f - 0.05f * slipVel);
            float ry = r * (1.04f + 0.12f * slipVel);

            DrawPuff(softMistTex, new Vector2(cx, cy - r * 0.08f), rx * 1.24f, ry * 1.24f, 0f,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.LensBeadRimDark, beadAlpha * 0.34f));
            DrawPuff(softMistTex, new Vector2(cx, cy), rx * 1.02f, ry * 1.02f, 0f,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaMistSilver, beadAlpha * 0.62f));
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // Pass 2: subtle dark top meniscus rim + crisp pale bottom inverted-sky highlight crescent
        for (int i = 0; i < LensMicroBeads.Length; i++)
        {
            LensBeadSpec b = LensMicroBeads[i];
            float u = NRealismTheatreStage.Wrap01(_t / NRealismTheatreStage.SwellPeriod + b.PhaseOff);
            float env = Godot.Mathf.SmoothStep(0.0f, 0.15f, u) * (1.0f - Godot.Mathf.SmoothStep(0.84f, 1.0f, u));
            float beadAlpha = b.BaseAlpha * env * a;
            if (beadAlpha <= 0.004f)
                continue;

            float slip = Godot.Mathf.SmoothStep(0.55f, 0.92f, u);
            float slipVel = Godot.Mathf.SmoothStep(0.55f, 0.72f, u) * (1.0f - Godot.Mathf.SmoothStep(0.75f, 0.92f, u));
            float wobbleX = MathF.Sin(slip * MathF.Tau + NRealismTheatreStage.HashUnit(b.Seed + 3) * 6.0f) * 1.1f * slipVel;

            Vector2 center = new(b.Ux * w + wobbleX * pxScale, b.Uy * h + slip * b.CreepPx * pxScale);
            float r = b.RadiusPx * pxScale;
            float stroke = MathF.Max(0.75f, r * 0.20f);

            // Inverted ground shadow along top meniscus
            DrawArc(
                center,
                r * 0.86f,
                MathF.PI * 1.14f,
                MathF.PI * 1.86f,
                10,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.LensBeadRimDark, beadAlpha * 0.85f),
                stroke,
                true);

            // Crisp pale inverted overcast-sky highlight crescent concentrated along bottom meniscus
            DrawArc(
                center,
                r * 0.78f,
                MathF.PI * 0.16f,
                MathF.PI * 0.84f,
                10,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.LensBeadSkyHighlight, beadAlpha * 1.22f),
                stroke * 1.12f,
                true);

            // Tiny lower-left refractive specular catchlight dot
            if (r >= 3.2f * pxScale)
            {
                DrawCircle(
                    center + new Vector2(-r * 0.20f, r * 0.42f),
                    r * 0.19f,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.LensBeadSkyHighlight, beadAlpha * 1.10f));
            }
        }
    }

    private void DrawViewfinderHairlines(float w, float h, float a, float pxScale)
    {
        // Ultra-subtle, tasteful 35mm documentary viewfinder film-gate corner crop brackets (alpha ~ 0.16)
        // placed cleanly near the outer 16:9 safe frame margins (x in [0.108, 0.892], y in [0.058, 0.942])
        // so they never collide with combat HUD, TopBar, hand cards, or the Boss silhouette!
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

        // Top-left bracket ┌
        _cornerBuf[0] = new Vector2(leftX, topY + armY);
        _cornerBuf[1] = new Vector2(leftX, topY);
        _cornerBuf[2] = new Vector2(leftX + armX, topY);
        DrawPolyline(_cornerBuf, lineCol, strokeW, true);

        // Top-right bracket ┐
        _cornerBuf[0] = new Vector2(rightX - armX, topY);
        _cornerBuf[1] = new Vector2(rightX, topY);
        _cornerBuf[2] = new Vector2(rightX, topY + armY);
        DrawPolyline(_cornerBuf, lineCol, strokeW, true);

        // Bottom-left bracket └
        _cornerBuf[0] = new Vector2(leftX, botY - armY);
        _cornerBuf[1] = new Vector2(leftX, botY);
        _cornerBuf[2] = new Vector2(leftX + armX, botY);
        DrawPolyline(_cornerBuf, lineCol, strokeW, true);

        // Bottom-right bracket ┘
        _cornerBuf[0] = new Vector2(rightX - armX, botY);
        _cornerBuf[1] = new Vector2(rightX, botY);
        _cornerBuf[2] = new Vector2(rightX, botY - armY);
        DrawPolyline(_cornerBuf, lineCol, strokeW, true);

        // Minimalist center-edge 35mm film-gate calibration hairline ticks (outside combat play area)
        float midX = w * 0.50f;
        float midY = h * 0.50f;
        float tickLen = 11f * pxScale;
        float tickW = 1.15f * pxScale;
        DrawLine(new Vector2(midX - tickLen, topY), new Vector2(midX + tickLen, topY), tickCol, tickW, true);
        DrawLine(new Vector2(leftX, midY - tickLen), new Vector2(leftX, midY + tickLen), tickCol, tickW, true);
        DrawLine(new Vector2(rightX, midY - tickLen), new Vector2(rightX, midY + tickLen), tickCol, tickW, true);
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

    // Preallocated polyline scratch buffers -> ZERO per-frame GC allocations!
    private readonly Vector2[] _outerIrisPts = new Vector2[IrisSegs + 1];
    private readonly Vector2[] _innerIrisPts = new Vector2[IrisSegs + 1];

    private float _t;
    private float _waveProgress;
    private Vector2 _originUv = new(0.65f, 0.50f);
    private bool _entering = true;

    public int RiderCount => SprayCount + BladeCount;

    public void SyncState(float timeSeconds, float waveProgress, Vector2 originUv, bool entering, Vector2 hostSize)
    {
        _t = timeSeconds;
        _waveProgress = Godot.Mathf.Clamp(waveProgress, 0f, 1f);
        _originUv = originUv;
        _entering = entering;
        if (Size != hostSize)
            Size = hostSize;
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
            float cosA = MathF.Cos(ang);
            float sinA = MathF.Sin(ang);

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

        // 2. Six mechanical SLR aperture blade-hinge ticks gliding along the 6 iris vertices
        float rotBase = -wp * 0.52f;
        for (int b = 0; b < BladeCount; b++)
        {
            float cornerAng = rotBase + b * (MathF.Tau / BladeCount) + MathF.PI / 6.0f;
            float rad = NRealismTheatreStage.EvalApertureRadiusAtAngle(cornerAng, wp, baseFront);
            float cosA = MathF.Cos(cornerAng);
            float sinA = MathF.Sin(cornerAng);
            Vector2 cornerPt = new(
                (_originUv.X + (cosA * rad) / 2.133333f) * w,
                (_originUv.Y + sinA * rad) * h);
            if (cornerPt.X < -40f || cornerPt.X > w + 40f || cornerPt.Y < -40f || cornerPt.Y > h + 40f)
                continue;

            Vector2 tangent = new(-sinA, cosA);
            Vector2 radial = new(cosA, sinA);
            // Crisp mechanical iris-blade overlap seam line
            DrawLine(
                cornerPt - tangent * 18f,
                cornerPt + tangent * 26f + radial * 7f,
                NRealismTheatreStage.WithAlpha(NRealismTheatreStage.OpticalFlashWhite, 0.68f * env),
                1.65f,
                true);
            DrawCircle(cornerPt, 2.8f, NRealismTheatreStage.WithAlpha(NRealismTheatreStage.OpticalFlashWhite, 0.78f * env));
        }

        // 3. 28 crisp cold Atlantic sea-spray droplets & fine rain streaks riding along the optical shutter front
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

            float uvX = _originUv.X + (MathF.Cos(ang) * rad) / 2.133333f;
            float uvY = _originUv.Y + MathF.Sin(ang) * rad;
            if (uvX < -0.02f || uvX > 1.02f || uvY < -0.02f || uvY > 1.02f)
                continue;

            Vector2 pos = new(uvX * w, uvY * h);
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            float shimmer = 0.70f + 0.30f * MathF.Sin(_t * 8.5f + i * 2.1f);
            float alpha = (0.48f + 0.30f * h3) * shimmer * env;

            if ((i & 1) == 0)
            {
                // Ballistic saltwater spray droplet streak
                float len = (10f + h3 * 16f) * env;
                DrawLine(
                    pos - dir * len,
                    pos,
                    NRealismTheatreStage.WithAlpha(NRealismTheatreStage.StormSilver, alpha * 0.76f),
                    1.65f,
                    true);
                DrawCircle(pos, 2.0f + h3 * 1.8f, NRealismTheatreStage.WithAlpha(NRealismTheatreStage.OpticalFlashWhite, alpha));
            }
            else
            {
                // Fine sea-spray mist bead
                float rBead = (3.2f + h3 * 3.8f) * env;
                DrawCircle(pos, rBead * 1.9f, NRealismTheatreStage.WithAlpha(NRealismTheatreStage.SeaMistGrey, alpha * 0.24f));
                DrawCircle(pos, rBead, NRealismTheatreStage.WithAlpha(NRealismTheatreStage.StormSilver, alpha * 0.72f));
            }
        }
    }
}
