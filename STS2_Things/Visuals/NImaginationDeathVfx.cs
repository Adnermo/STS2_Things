using System;
using Godot;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Deterministic frame snapshot passed from <c>NImaginationDeathController</c> to both
/// <see cref="NImaginationDeathBackHaloVfx"/> (behind the Boss sprite) and
/// <see cref="NImaginationDeathVfx"/> (foreground VFX container + floating title banner)
/// during the 4.40s 8-form flashback death symphony ("大梦初醒 · 史诗渐快倒叙八态交响").
/// </summary>
public readonly struct ImaginationDeathVfxState
{
    public float ElapsedNorm { get; init; }          // 0..1 across full sequence
    public float CanonicalTimeSec { get; init; }     // 0..4.40f canonical time (independent of FastMode scale)
    public int ActIndex { get; init; }               // 1=Hitstop, 2=Flashback, 3=PrismClimax, 4=AwakeningDissolve
    public int BeatIndex { get; init; }              // 0 during Act I, 1..N during Act II
    public float BeatLocal01 { get; init; }          // 0..1 within current beat
    public float BeatPulse { get; init; }            // sharp 1->0 pulse on hitstop/each beat cut
    public float ClimaxConverge01 { get; init; }     // 0..1 across Act III (2.52..3.00s)
    public float Dissolve01 { get; init; }           // 0..1 across Act IV (3.00..4.05s)
    public float Awakening01 { get; init; }          // 0..1 across Act IV (2.98..4.40s)
    public string ActiveStyleId { get; init; }       // e.g. "realism", "ascii", "starry_night"
    public string PreviousStyleId { get; init; }     // previous form id
    public Color ActiveCrestColor { get; init; }
    public Color ActiveGlowColor { get; init; }
    public Color TitleAccentColor { get; init; }
    public Color TitleOutlineColor { get; init; }
    public string DisplayTitleText { get; init; }    // already glitched or resolved string
    public float TitleAlpha { get; init; }           // 0..1
    public float TitleLiftPx { get; init; }          // upward float offset in Act IV
    public Vector2 WhaleCenterGlobal { get; init; }  // global pos of spine_chest
    public Vector2 TitleAnchorGlobal { get; init; }  // initial nameplate center global pos
    public float VignetteAlpha { get; init; }        // 0..0.42 gentle framing
    public float FlashAlpha { get; init; }           // 0..0.20 ocular-safe pulse
    public string? TitleLockFromText { get; init; }
    public string? TitleLockToText { get; init; }
    public float HeroSafeMaxXGlobal { get; init; }
}

/// <summary>
/// Shared canonical 8-form palettes, deterministic hashes, and one-time cached feathered
/// radial <see cref="ImageTexture"/> assets so per-frame <c>_Draw()</c> allocates zero bytes.
/// </summary>
internal static class ImaginationDeathVfxAssets
{
    public const int FormCount = 8;
    public const int StyleStarryNight = 0;
    public const int StyleCollage = 1;
    public const int StylePicasso = 2;
    public const int StyleInkWash = 3;
    public const int StyleAero = 4;
    public const int StyleMaximalist = 5;
    public const int StyleAscii = 6;
    public const int StyleRealism = 7;

    public const float Tau = MathF.PI * 2f;

    public static readonly Color PearlIvory = new(1.00f, 0.975f, 0.905f, 1.0f);
    public static readonly Color WarmGold = new(1.00f, 0.88f, 0.50f, 1.0f);
    public static readonly Color DeepCobalt = new(0.18f, 0.42f, 0.90f, 1.0f);
    public static readonly Color PaperNewsprint = new(0.94f, 0.88f, 0.74f, 1.0f);
    public static readonly Color PaperShadow = new(0.10f, 0.08f, 0.06f, 0.55f);
    public static readonly Color CollageCrimson = new(0.78f, 0.21f, 0.19f, 1.0f);
    public static readonly Color CubistTerracotta = new(0.86f, 0.36f, 0.20f, 1.0f);
    public static readonly Color CubistSlate = new(0.24f, 0.46f, 0.56f, 1.0f);
    public static readonly Color CharcoalInk = new(0.09f, 0.10f, 0.13f, 1.0f);
    public static readonly Color SumiInk = new(0.08f, 0.085f, 0.10f, 1.0f);
    public static readonly Color VermilionSeal = new(0.82f, 0.22f, 0.16f, 1.0f);
    public static readonly Color AeroMint = new(0.42f, 0.98f, 0.86f, 1.0f);
    public static readonly Color AeroLavender = new(0.78f, 0.74f, 1.00f, 1.0f);
    public static readonly Color GoldLeaf = new(1.00f, 0.918f, 0.627f, 1.0f);
    public static readonly Color BronzeInk = new(0.32f, 0.21f, 0.07f, 0.90f);
    public static readonly Color AsciiMint = new(0.28f, 1.00f, 0.72f, 1.0f);
    public static readonly Color AsciiMagenta = new(1.00f, 0.36f, 0.84f, 1.0f);
    public static readonly Color RealismSlate = new(0.62f, 0.72f, 0.80f, 1.0f);

    // Exact 8 canonical form hues in flashback symmetry order
    public static readonly Color[] EightFormHues =
    [
        new(1.000f, 0.847f, 0.420f, 1.0f), // starry_night  #FFD86B
        new(0.961f, 0.910f, 0.761f, 1.0f), // collage       #F5E8C2
        new(0.949f, 0.659f, 0.231f, 1.0f), // picasso       #F2A83B
        new(0.820f, 0.220f, 0.161f, 1.0f), // inkwash       #D13829
        new(0.188f, 0.839f, 0.961f, 1.0f), // aero          #30D6F5
        new(1.000f, 0.361f, 0.541f, 1.0f), // maximalist    #FF5C8A
        new(0.102f, 0.941f, 1.000f, 1.0f), // ascii         #1AF0FF
        new(0.863f, 0.910f, 0.941f, 1.0f), // realism       #DCE8F0
    ];

    private static ImageTexture? _radialGlowTex;
    private static ImageTexture? _softRingTex;
    private static ImageTexture? _vignetteTex;
    private static ImageTexture? _starFlareTex;

    public static int StyleIdToIndex(string? styleId)
    {
        if (string.IsNullOrEmpty(styleId))
            return StyleStarryNight;
        if (string.Equals(styleId, ImaginationCorridorStyleSpec.StarryNightStyleId, StringComparison.OrdinalIgnoreCase))
            return StyleStarryNight;
        if (string.Equals(styleId, ImaginationCorridorStyleSpec.CollageStyleId, StringComparison.OrdinalIgnoreCase))
            return StyleCollage;
        if (string.Equals(styleId, ImaginationCorridorStyleSpec.PicassoStyleId, StringComparison.OrdinalIgnoreCase))
            return StylePicasso;
        if (string.Equals(styleId, ImaginationCorridorStyleSpec.InkWashStyleId, StringComparison.OrdinalIgnoreCase))
            return StyleInkWash;
        if (string.Equals(styleId, ImaginationCorridorStyleSpec.AeroStyleId, StringComparison.OrdinalIgnoreCase))
            return StyleAero;
        if (string.Equals(styleId, ImaginationCorridorStyleSpec.MaximalistStyleId, StringComparison.OrdinalIgnoreCase))
            return StyleMaximalist;
        if (string.Equals(styleId, ImaginationCorridorStyleSpec.AsciiStyleId, StringComparison.OrdinalIgnoreCase))
            return StyleAscii;
        if (string.Equals(styleId, ImaginationCorridorStyleSpec.RealismStyleId, StringComparison.OrdinalIgnoreCase))
            return StyleRealism;
        return StyleStarryNight;
    }

    public static Color SampleEightHue(float phase)
    {
        float wrapped = phase - MathF.Floor(phase);
        float scaled = wrapped * FormCount;
        int idx0 = (int)MathF.Floor(scaled) % FormCount;
        if (idx0 < 0)
            idx0 += FormCount;
        int idx1 = (idx0 + 1) % FormCount;
        float t = scaled - MathF.Floor(scaled);
        return EightFormHues[idx0].Lerp(EightFormHues[idx1], t);
    }

    public static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Clamp01(a));

    public static float Clamp01(float v) => v <= 0f ? 0f : (v >= 1f ? 1f : v);

    public static float SmoothStep(float edge0, float edge1, float x)
    {
        if (edge1 <= edge0)
            return x >= edge1 ? 1f : 0f;
        float t = Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    public static float Hash01(int seed)
    {
        unchecked
        {
            uint h = (uint)seed * 747796405U + 2891336453U;
            h = ((h >> (int)((h >> 28) + 4U)) ^ h) * 277803737U;
            h ^= h >> 22;
            return (h & 0x00FFFFFFU) / 16777215f;
        }
    }

    private static byte ToAlphaByte(float a)
    {
        if (a <= 0f)
            return 0;
        if (a >= 1f)
            return 255;
        return (byte)(a * 255f + 0.5f);
    }

    public static void PrewarmAll()
    {
        _ = GetRadialGlowTexture();
        _ = GetSoftRingTexture();
        _ = GetVignetteTexture();
        _ = GetStarFlareTexture();
    }

    public static ImageTexture GetRadialGlowTexture()
    {
        if (_radialGlowTex != null && GodotObject.IsInstanceValid(_radialGlowTex))
            return _radialGlowTex;

        const int sz = 128;
        byte[] bytes = new byte[sz * sz * 4];
        float half = (sz - 1) * 0.5f;
        int p = 0;
        for (int y = 0; y < sz; y++)
        {
            float dy = (y - half) / half;
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half;
                float r2 = dx * dx + dy * dy;
                float a = 0f;
                if (r2 < 1.0f)
                {
                    float r = MathF.Sqrt(r2);
                    float edge = 1.0f - r;
                    float s = edge * edge * (3.0f - 2.0f * edge);
                    a = s * MathF.Exp(-r2 * 2.15f);
                }
                bytes[p++] = 255;
                bytes[p++] = 255;
                bytes[p++] = 255;
                bytes[p++] = ToAlphaByte(a);
            }
        }

        using Image img = Image.CreateFromData(sz, sz, false, Image.Format.Rgba8, bytes);
        _radialGlowTex = ImageTexture.CreateFromImage(img);
        return _radialGlowTex;
    }

    public static ImageTexture GetSoftRingTexture()
    {
        if (_softRingTex != null && GodotObject.IsInstanceValid(_softRingTex))
            return _softRingTex;

        const int sz = 128;
        byte[] bytes = new byte[sz * sz * 4];
        float half = (sz - 1) * 0.5f;
        int p = 0;
        for (int y = 0; y < sz; y++)
        {
            float dy = (y - half) / half;
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half;
                float r2 = dx * dx + dy * dy;
                float a = 0f;
                if (r2 < 1.0f)
                {
                    float r = MathF.Sqrt(r2);
                    float d = (r - 0.74f) / 0.14f;
                    float fadeOuter = SmoothStep(0.0f, 0.12f, 1.0f - r);
                    a = MathF.Exp(-d * d) * fadeOuter;
                }
                bytes[p++] = 255;
                bytes[p++] = 255;
                bytes[p++] = 255;
                bytes[p++] = ToAlphaByte(a);
            }
        }

        using Image img = Image.CreateFromData(sz, sz, false, Image.Format.Rgba8, bytes);
        _softRingTex = ImageTexture.CreateFromImage(img);
        return _softRingTex;
    }

    public static ImageTexture GetVignetteTexture()
    {
        if (_vignetteTex != null && GodotObject.IsInstanceValid(_vignetteTex))
            return _vignetteTex;

        const int w = 128;
        const int h = 72;
        byte[] bytes = new byte[w * h * 4];
        float hw = (w - 1) * 0.5f;
        float hh = (h - 1) * 0.5f;
        int p = 0;
        for (int y = 0; y < h; y++)
        {
            float dy = (y - hh) / hh;
            for (int x = 0; x < w; x++)
            {
                float dx = (x - hw) / hw;
                // Gentle elliptical safe frame so center & Boss silhouette stay completely unclouded
                float r = MathF.Sqrt(dx * dx * 0.78f + dy * dy * 0.92f);
                float vig = SmoothStep(0.54f, 1.24f, r);
                float a = vig * vig * 0.92f + vig * 0.08f;
                bytes[p++] = 255;
                bytes[p++] = 255;
                bytes[p++] = 255;
                bytes[p++] = ToAlphaByte(a);
            }
        }

        using Image img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, bytes);
        _vignetteTex = ImageTexture.CreateFromImage(img);
        return _vignetteTex;
    }

    public static ImageTexture GetStarFlareTexture()
    {
        if (_starFlareTex != null && GodotObject.IsInstanceValid(_starFlareTex))
            return _starFlareTex;

        const int sz = 96;
        byte[] bytes = new byte[sz * sz * 4];
        float half = (sz - 1) * 0.5f;
        int p = 0;
        for (int y = 0; y < sz; y++)
        {
            float dy = (y - half) / half;
            float ay = MathF.Abs(dy);
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half;
                float ax = MathF.Abs(dx);
                float r2 = dx * dx + dy * dy;
                float a = 0f;
                if (r2 < 1.0f)
                {
                    float r = MathF.Sqrt(r2);
                    float edge = SmoothStep(0.0f, 0.25f, 1.0f - r);
                    float core = MathF.Exp(-r2 * 14.0f);
                    float hRay = MathF.Exp(-ay * 18.0f) * MathF.Exp(-ax * 2.8f) * 0.72f;
                    float vRay = MathF.Exp(-ax * 18.0f) * MathF.Exp(-ay * 2.8f) * 0.72f;
                    a = (core + hRay + vRay) * edge;
                }
                bytes[p++] = 255;
                bytes[p++] = 255;
                bytes[p++] = 255;
                bytes[p++] = ToAlphaByte(a);
            }
        }

        using Image img = Image.CreateFromData(sz, sz, false, Image.Format.Rgba8, bytes);
        _starFlareTex = ImageTexture.CreateFromImage(img);
        return _starFlareTex;
    }
}

/// <summary>
/// Per-node reusable scratch arrays, cached frame texture handles, and batched primitive helpers
/// guaranteeing strictly zero managed heap allocations inside <see cref="CanvasItem._Draw"/>.
/// </summary>
internal sealed class ImaginationDeathDrawScratch
{
    private const int MaxBatchVerts = 6144;
    private const int MaxBatchIndices = 24576;
    private const int MaxPolylinePts = 96;
    private const int MaxMultilineSegs = 48;

    public readonly Vector2[] TriPts = new Vector2[3];
    public readonly Color[] TriCols = new Color[3];
    public readonly Vector2[] QuadPts = new Vector2[4];
    public readonly Color[] QuadCols = new Color[4];
    public readonly Vector2[] OctPts = new Vector2[8];
    public readonly Color[] OctCols = new Color[8];

    // Pre-allocated closed-loop buffers for Act IV wave ring (48-seg rainbow + 56-seg inner hairline)
    public readonly Vector2[] WaveRingPts = new Vector2[49];
    public readonly Color[] WaveRingCols = new Color[49];
    public readonly Vector2[] InnerWaveRingPts = new Vector2[57];
    public readonly Color[] InnerWaveRingCols = new Color[57];

    // Pre-allocated triangle-array batch buffers (zero Geometry2D::triangulate_polygon!)
    private readonly Vector2[] _batchPts = new Vector2[MaxBatchVerts];
    private readonly Color[] _batchCols = new Color[MaxBatchVerts];
    private readonly int[] _batchIndices = new int[MaxBatchIndices];
    private int _batchVertCount;
    private int _batchIndexCount;
    private bool _batchActive;

    // Zero-alloc textured quad batcher for soft radial glow quads (Pass 1 of keepsake embers)
    private readonly NRealismTheatreStage.PuffQuadBatch _glowBatch = new(256);

    // Pre-allocated polyline / multiline scratch buffers
    private readonly Vector2[] _polyPts = new Vector2[MaxPolylinePts];
    private readonly Vector2[] _multiPts = new Vector2[MaxMultilineSegs * 2];
    private readonly Color[] _multiCols = new Color[MaxMultilineSegs];

    // Cached per-frame texture refs (1 IsInstanceValid check per texture per frame instead of 100+)
    private Rid _frameCanvasRid;
    private Rid _softGlowRid;
    private ImageTexture? _frameRadialGlowTex;
    private ImageTexture? _frameSoftRingTex;
    private ImageTexture? _frameStarFlareTex;
    private ImageTexture? _frameVignetteTex;

    public int FrameIcalls { get; private set; }

    public ImageTexture VignetteTex => _frameVignetteTex ?? ImaginationDeathVfxAssets.GetVignetteTexture();

    public void BeginFrame(CanvasItem canvas, bool includeVignette)
    {
        _frameCanvasRid = canvas.GetCanvasItem();
        _frameRadialGlowTex = ImaginationDeathVfxAssets.GetRadialGlowTexture();
        _softGlowRid = _frameRadialGlowTex.GetRid();
        _frameSoftRingTex = ImaginationDeathVfxAssets.GetSoftRingTexture();
        _frameStarFlareTex = ImaginationDeathVfxAssets.GetStarFlareTexture();
        _frameVignetteTex = includeVignette ? ImaginationDeathVfxAssets.GetVignetteTexture() : null;
        FrameIcalls = 0;
        _batchActive = false;
        _batchVertCount = 0;
        _batchIndexCount = 0;
        _glowBatch.Clear();
    }

    public void RecordIcall(int count = 1) => FrameIcalls += count;

    public void BeginGlowBatch()
    {
        _glowBatch.Clear();
    }

    public void AddGlowQuad(CanvasItem canvas, Vector2 center, float rx, float ry, Color color)
    {
        if (color.A <= 0.002f || rx <= 0.5f || ry <= 0.5f)
            return;

        Rid canvasRid = _frameCanvasRid.IsValid ? _frameCanvasRid : canvas.GetCanvasItem();
        Rid texRid = _softGlowRid.IsValid
            ? _softGlowRid
            : (_frameRadialGlowTex ?? ImaginationDeathVfxAssets.GetRadialGlowTexture()).GetRid();
        _glowBatch.Add(canvasRid, texRid, center, rx, ry, 0f, color);
    }

    public void FlushGlowBatch(CanvasItem canvas)
    {
        if (!_glowBatch.HasPending)
            return;

        Rid canvasRid = _frameCanvasRid.IsValid ? _frameCanvasRid : canvas.GetCanvasItem();
        Rid texRid = _softGlowRid.IsValid
            ? _softGlowRid
            : (_frameRadialGlowTex ?? ImaginationDeathVfxAssets.GetRadialGlowTexture()).GetRid();
        _glowBatch.Flush(canvasRid, texRid);
        FrameIcalls++;
    }

    public void BeginRibbonBatch()
    {
        _batchActive = true;
        _batchVertCount = 0;
        _batchIndexCount = 0;
    }

    public void FlushRibbonBatch(CanvasItem canvas)
    {
        FlushBatchInternal(canvas);
        _batchActive = false;
    }

    private void EnsureBatchCapacity(CanvasItem canvas, int needVerts, int needIndices)
    {
        if (_batchVertCount + needVerts > MaxBatchVerts || _batchIndexCount + needIndices > MaxBatchIndices)
            FlushBatchInternal(canvas);
    }

    private void FlushBatchInternal(CanvasItem canvas)
    {
        if (_batchIndexCount >= 3 && _batchVertCount >= 3)
        {
            Rid rid = _frameCanvasRid.IsValid ? _frameCanvasRid : canvas.GetCanvasItem();
            RenderingServer.CanvasItemAddTriangleArray(
                rid,
                _batchIndices.AsSpan(0, _batchIndexCount),
                _batchPts.AsSpan(0, _batchVertCount),
                _batchCols.AsSpan(0, _batchVertCount),
                ReadOnlySpan<Vector2>.Empty,
                ReadOnlySpan<int>.Empty,
                ReadOnlySpan<float>.Empty,
                default,
                -1);
            FrameIcalls++;
        }

        _batchVertCount = 0;
        _batchIndexCount = 0;
    }

    public void DrawSoftGlow(CanvasItem canvas, Vector2 center, float rx, float ry, Color color)
    {
        if (color.A <= 0.002f || rx <= 0.5f || ry <= 0.5f)
            return;
        ImageTexture tex = _frameRadialGlowTex ?? ImaginationDeathVfxAssets.GetRadialGlowTexture();
        canvas.DrawTextureRect(tex, new Rect2(center.X - rx, center.Y - ry, rx * 2f, ry * 2f), false, color);
        FrameIcalls++;
    }

    public void DrawSoftRing(CanvasItem canvas, Vector2 center, float rx, float ry, Color color)
    {
        if (color.A <= 0.002f || rx <= 0.5f || ry <= 0.5f)
            return;
        ImageTexture tex = _frameSoftRingTex ?? ImaginationDeathVfxAssets.GetSoftRingTexture();
        float scaleX = rx / 0.74f;
        float scaleY = ry / 0.74f;
        canvas.DrawTextureRect(tex, new Rect2(center.X - scaleX, center.Y - scaleY, scaleX * 2f, scaleY * 2f), false, color);
        FrameIcalls++;
    }

    public void DrawStarFlare(CanvasItem canvas, Vector2 center, float rx, float ry, Color color)
    {
        if (color.A <= 0.002f || rx <= 0.5f || ry <= 0.5f)
            return;
        ImageTexture tex = _frameStarFlareTex ?? ImaginationDeathVfxAssets.GetStarFlareTexture();
        canvas.DrawTextureRect(tex, new Rect2(center.X - rx, center.Y - ry, rx * 2f, ry * 2f), false, color);
        FrameIcalls++;
    }

    /// <summary>
    /// Draws a tapered, curved brush-arc ribbon as an indexed triangle strip via
    /// <see cref="RenderingServer.CanvasItemAddTriangleArray"/> (zero triangulation overhead,
    /// zero concave failures, zero bowtie triangles). When called between
    /// <see cref="BeginRibbonBatch"/> and <see cref="FlushRibbonBatch"/>, all ribbons coalesce
    /// into a single native draw call preserving strict painter's order.
    /// </summary>
    public void DrawTaperedArcRibbon(
        CanvasItem canvas,
        Vector2 center,
        float startRadius,
        float endRadius,
        float startAngle,
        float endAngle,
        float maxHalfWidth,
        int segments,
        Color startColor,
        Color endColor,
        float aspectX = 1.0f,
        float aspectY = 1.0f,
        bool taperBothEnds = true,
        float deckleJitter = 0f,
        int deckleSeed = 0)
    {
        if (segments < 2 || maxHalfWidth <= 0.1f)
            return;
        if (startColor.A <= 0.002f && endColor.A <= 0.002f)
            return;
        if (aspectX <= 0.001f || aspectY <= 0.001f)
            return;
        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y) ||
            !float.IsFinite(startRadius) || !float.IsFinite(endRadius) ||
            !float.IsFinite(startAngle) || !float.IsFinite(endAngle) ||
            !float.IsFinite(maxHalfWidth) || !float.IsFinite(aspectX) || !float.IsFinite(aspectY))
        {
            return;
        }

        int segs = Math.Min(segments, (MaxBatchVerts / 2) - 1);
        float stepAng = MathF.Abs(endAngle - startAngle) / segs;
        if (stepAng < 1e-4f || stepAng >= MathF.PI * 0.95f)
            return;

        int needVerts = (segs + 1) * 2;
        int needIndices = segs * 6;
        if (_batchActive)
            EnsureBatchCapacity(canvas, needVerts, needIndices);
        else
        {
            _batchVertCount = 0;
            _batchIndexCount = 0;
        }

        int baseVert = _batchVertCount;
        int writeVert = baseVert;
        int writeIdx = _batchIndexCount;
        Color prevCol = Colors.Transparent;
        Vector2 prevIn = Vector2.Zero;
        Vector2 prevOut = Vector2.Zero;

        for (int i = 0; i <= segs; i++)
        {
            float u = i / (float)segs;
            float ang = startAngle + (endAngle - startAngle) * u;
            float r = startRadius + (endRadius - startRadius) * u;
            float taper = taperBothEnds
                ? MathF.Sin(u * MathF.PI)
                : MathF.Sin(ImaginationDeathVfxAssets.Clamp01(u * 0.92f + 0.08f) * MathF.PI * 0.85f) * (1f - u * 0.78f);
            taper = MathF.Max(0.02f, taper);
            if (taperBothEnds)
                taper = MathF.Sqrt(taper) * (0.25f + 0.75f * taper);

            float jOut = 0f;
            float jIn = 0f;
            if (deckleJitter > 0.01f)
            {
                float scaledJitter = deckleJitter * taper;
                jOut = (ImaginationDeathVfxAssets.Hash01(deckleSeed + i * 31) - 0.5f) * scaledJitter;
                jIn = (ImaginationDeathVfxAssets.Hash01(deckleSeed + i * 53 + 17) - 0.5f) * scaledJitter;
            }

            float hw = MathF.Max(0.45f, maxHalfWidth * taper);
            float rIn = MathF.Max(2f, r - hw + jIn);
            float rOut = r + hw + jOut;
            if (rOut < rIn + 0.90f)
            {
                float rMid = 0.5f * (rIn + rOut);
                rIn = MathF.Max(2f, rMid - 0.45f);
                rOut = rIn + 0.90f;
            }

            float ca = MathF.Cos(ang);
            float sa = MathF.Sin(ang);
            float curInX = center.X + ca * rIn * aspectX;
            float curInY = center.Y + sa * rIn * aspectY;
            float curOutX = center.X + ca * rOut * aspectX;
            float curOutY = center.Y + sa * rOut * aspectY;
            if (!float.IsFinite(curInX) || !float.IsFinite(curInY) ||
                !float.IsFinite(curOutX) || !float.IsFinite(curOutY))
            {
                return;
            }

            Vector2 curIn = new(curInX, curInY);
            Vector2 curOut = new(curOutX, curOutY);

            float endFade = taperBothEnds
                ? ImaginationDeathVfxAssets.SmoothStep(0f, 0.14f, u) * (1f - ImaginationDeathVfxAssets.SmoothStep(0.84f, 1f, u))
                : ImaginationDeathVfxAssets.SmoothStep(0f, 0.08f, u) * (1f - ImaginationDeathVfxAssets.SmoothStep(0.76f, 1f, u));
            Color c = startColor.Lerp(endColor, u);
            Color curCol = new(c.R, c.G, c.B, ImaginationDeathVfxAssets.Clamp01(c.A * endFade));

            _batchPts[writeVert] = curIn;
            _batchCols[writeVert] = curCol;
            _batchPts[writeVert + 1] = curOut;
            _batchCols[writeVert + 1] = curCol;
            writeVert += 2;

            if (i > 0 && (prevCol.A > 0.002f || curCol.A > 0.002f))
            {
                // Quad vertices: v0=in_{s}, v1=out_{s}, v2=out_{s+1}, v3=in_{s+1}
                float e01x = prevOut.X - prevIn.X;
                float e01y = prevOut.Y - prevIn.Y;
                float e02x = curOut.X - prevIn.X;
                float e02y = curOut.Y - prevIn.Y;
                float e03x = curIn.X - prevIn.X;
                float e03y = curIn.Y - prevIn.Y;
                float crossA = e01x * e02y - e01y * e02x;
                float crossB = e02x * e03y - e02y * e03x;
                const float minCross = 0.06f;
                if ((crossA > minCross && crossB > minCross) || (crossA < -minCross && crossB < -minCross))
                {
                    int s = i - 1;
                    int v0 = baseVert + s * 2;
                    int v1 = v0 + 1;
                    int v2 = v0 + 3;
                    int v3 = v0 + 2;
                    _batchIndices[writeIdx++] = v0;
                    _batchIndices[writeIdx++] = v1;
                    _batchIndices[writeIdx++] = v2;
                    _batchIndices[writeIdx++] = v0;
                    _batchIndices[writeIdx++] = v2;
                    _batchIndices[writeIdx++] = v3;
                }
            }

            prevIn = curIn;
            prevOut = curOut;
            prevCol = curCol;
        }

        if (writeIdx > _batchIndexCount)
        {
            _batchVertCount = writeVert;
            _batchIndexCount = writeIdx;
        }

        if (!_batchActive)
            FlushBatchInternal(canvas);
    }

    public void DrawTaperedRay(
        CanvasItem canvas,
        Vector2 origin,
        float angle,
        float innerR,
        float outerR,
        float innerHalfW,
        float outerHalfW,
        Color innerColor,
        Color outerColor)
    {
        if (innerColor.A <= 0.002f && outerColor.A <= 0.002f)
            return;

        float ca = MathF.Cos(angle);
        float sa = MathF.Sin(angle);
        float px = -sa;
        float py = ca;

        Vector2 p0 = new(origin.X + ca * innerR - px * innerHalfW, origin.Y + sa * innerR - py * innerHalfW);
        Vector2 p1 = new(origin.X + ca * innerR + px * innerHalfW, origin.Y + sa * innerR + py * innerHalfW);
        Vector2 p2 = new(origin.X + ca * outerR + px * outerHalfW, origin.Y + sa * outerR + py * outerHalfW);
        Vector2 p3 = new(origin.X + ca * outerR - px * outerHalfW, origin.Y + sa * outerR - py * outerHalfW);
        TryEmitSafeQuad(canvas, p0, p1, p2, p3, innerColor, innerColor, outerColor, outerColor);
    }

    /// <summary>
    /// Appends a tapered gradient line segment as a quad into the active ribbon batch
    /// (or emits immediately if no batch is active).
    /// </summary>
    public void DrawTaperedSegment(
        CanvasItem canvas,
        Vector2 a,
        Vector2 b,
        float halfWidthA,
        float halfWidthB,
        Color colorA,
        Color colorB)
    {
        if (colorA.A <= 0.002f && colorB.A <= 0.002f)
            return;
        float dx = b.X - a.X;
        float dy = b.Y - a.Y;
        float lenSq = dx * dx + dy * dy;
        if (lenSq < 0.25f || !float.IsFinite(lenSq))
            return;
        float invLen = 1f / MathF.Sqrt(lenSq);
        float px = -dy * invLen;
        float py = dx * invLen;
        Vector2 p0 = new(a.X - px * halfWidthA, a.Y - py * halfWidthA);
        Vector2 p1 = new(a.X + px * halfWidthA, a.Y + py * halfWidthA);
        Vector2 p2 = new(b.X + px * halfWidthB, b.Y + py * halfWidthB);
        Vector2 p3 = new(b.X - px * halfWidthB, b.Y - py * halfWidthB);
        TryEmitSafeQuad(canvas, p0, p1, p2, p3, colorA, colorA, colorB, colorB);
    }

    /// <summary>
    /// Appends a softly feathered horizontal anamorphic optical flare band (11 verts, 12 tris)
    /// whose entire outer perimeter fades strictly to alpha 0.
    /// </summary>
    public void AppendOpticalGlintBand(
        CanvasItem canvas,
        Vector2 center,
        float halfLen,
        float halfH,
        Color centerColor,
        Color midColor)
    {
        if (centerColor.A <= 0.002f || halfLen <= 1f || halfH <= 0.2f)
            return;
        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y) ||
            !float.IsFinite(halfLen) || !float.IsFinite(halfH))
        {
            return;
        }

        if (_batchActive)
            EnsureBatchCapacity(canvas, 11, 36);
        else
        {
            _batchVertCount = 0;
            _batchIndexCount = 0;
        }

        float cx = center.X;
        float cy = center.Y;
        float midX = halfLen * 0.42f;
        float midH = halfH * 0.56f;
        Color centerZero = new(centerColor.R, centerColor.G, centerColor.B, 0f);
        Color midZero = new(midColor.R, midColor.G, midColor.B, 0f);

        int b = _batchVertCount;
        _batchPts[b + 0] = new Vector2(cx - halfLen, cy);           _batchCols[b + 0] = midZero;
        _batchPts[b + 1] = new Vector2(cx + halfLen, cy);           _batchCols[b + 1] = midZero;
        _batchPts[b + 2] = new Vector2(cx, cy - halfH);             _batchCols[b + 2] = centerZero;
        _batchPts[b + 3] = new Vector2(cx, cy + halfH);             _batchCols[b + 3] = centerZero;
        _batchPts[b + 4] = new Vector2(cx - midX, cy);              _batchCols[b + 4] = midColor;
        _batchPts[b + 5] = new Vector2(cx + midX, cy);              _batchCols[b + 5] = midColor;
        _batchPts[b + 6] = new Vector2(cx, cy);                     _batchCols[b + 6] = centerColor;
        _batchPts[b + 7] = new Vector2(cx - midX, cy - midH);       _batchCols[b + 7] = midZero;
        _batchPts[b + 8] = new Vector2(cx - midX, cy + midH);       _batchCols[b + 8] = midZero;
        _batchPts[b + 9] = new Vector2(cx + midX, cy - midH);       _batchCols[b + 9] = midZero;
        _batchPts[b + 10] = new Vector2(cx + midX, cy + midH);      _batchCols[b + 10] = midZero;
        _batchVertCount = b + 11;

        int ix = _batchIndexCount;
        // Left tip fan
        _batchIndices[ix++] = b + 0; _batchIndices[ix++] = b + 7; _batchIndices[ix++] = b + 4;
        _batchIndices[ix++] = b + 0; _batchIndices[ix++] = b + 4; _batchIndices[ix++] = b + 8;
        // Center-left upper & lower quads
        _batchIndices[ix++] = b + 4; _batchIndices[ix++] = b + 7; _batchIndices[ix++] = b + 2;
        _batchIndices[ix++] = b + 4; _batchIndices[ix++] = b + 2; _batchIndices[ix++] = b + 6;
        _batchIndices[ix++] = b + 4; _batchIndices[ix++] = b + 6; _batchIndices[ix++] = b + 3;
        _batchIndices[ix++] = b + 4; _batchIndices[ix++] = b + 3; _batchIndices[ix++] = b + 8;
        // Center-right upper & lower quads
        _batchIndices[ix++] = b + 6; _batchIndices[ix++] = b + 2; _batchIndices[ix++] = b + 9;
        _batchIndices[ix++] = b + 6; _batchIndices[ix++] = b + 9; _batchIndices[ix++] = b + 5;
        _batchIndices[ix++] = b + 6; _batchIndices[ix++] = b + 5; _batchIndices[ix++] = b + 10;
        _batchIndices[ix++] = b + 6; _batchIndices[ix++] = b + 10; _batchIndices[ix++] = b + 3;
        // Right tip fan
        _batchIndices[ix++] = b + 5; _batchIndices[ix++] = b + 9; _batchIndices[ix++] = b + 1;
        _batchIndices[ix++] = b + 5; _batchIndices[ix++] = b + 1; _batchIndices[ix++] = b + 10;
        _batchIndexCount = ix;

        if (!_batchActive)
            FlushBatchInternal(canvas);
    }

    private void TryEmitSafeQuad(
        CanvasItem canvas,
        Vector2 p0,
        Vector2 p1,
        Vector2 p2,
        Vector2 p3,
        Color c0,
        Color c1,
        Color c2,
        Color c3)
    {
        if (!float.IsFinite(p0.X) || !float.IsFinite(p0.Y) ||
            !float.IsFinite(p1.X) || !float.IsFinite(p1.Y) ||
            !float.IsFinite(p2.X) || !float.IsFinite(p2.Y) ||
            !float.IsFinite(p3.X) || !float.IsFinite(p3.Y))
        {
            return;
        }

        if (p0.DistanceSquaredTo(p1) < 0.04f ||
            p1.DistanceSquaredTo(p2) < 0.04f ||
            p2.DistanceSquaredTo(p3) < 0.04f ||
            p3.DistanceSquaredTo(p0) < 0.04f)
        {
            return;
        }

        float cr0 = (p1 - p0).Cross(p2 - p1);
        float cr1 = (p2 - p1).Cross(p3 - p2);
        float cr2 = (p3 - p2).Cross(p0 - p3);
        float cr3 = (p0 - p3).Cross(p1 - p0);
        const float minCross = 0.06f;
        bool allPos = cr0 > minCross && cr1 > minCross && cr2 > minCross && cr3 > minCross;
        bool allNeg = cr0 < -minCross && cr1 < -minCross && cr2 < -minCross && cr3 < -minCross;
        if (!allPos && !allNeg)
            return;

        if (_batchActive)
        {
            EnsureBatchCapacity(canvas, 4, 6);
            int v = _batchVertCount;
            _batchPts[v] = p0;     _batchCols[v] = c0;
            _batchPts[v + 1] = p1; _batchCols[v + 1] = c1;
            _batchPts[v + 2] = p2; _batchCols[v + 2] = c2;
            _batchPts[v + 3] = p3; _batchCols[v + 3] = c3;
            _batchVertCount = v + 4;
            int ix = _batchIndexCount;
            _batchIndices[ix++] = v;
            _batchIndices[ix++] = v + 1;
            _batchIndices[ix++] = v + 2;
            _batchIndices[ix++] = v;
            _batchIndices[ix++] = v + 2;
            _batchIndices[ix++] = v + 3;
            _batchIndexCount = ix;
            return;
        }

        QuadPts[0] = p0;
        QuadPts[1] = p1;
        QuadPts[2] = p2;
        QuadPts[3] = p3;
        QuadCols[0] = c0;
        QuadCols[1] = c1;
        QuadCols[2] = c2;
        QuadCols[3] = c3;
        canvas.DrawPolygon(QuadPts, QuadCols);
        FrameIcalls++;
    }

    public void DrawEllipseArc(
        CanvasItem canvas,
        Vector2 center,
        float rx,
        float ry,
        float startAngle,
        float endAngle,
        int segments,
        Color color,
        float width,
        bool antialiased = true)
    {
        if (color.A <= 0.002f || rx <= 0.25f || ry <= 0.25f || segments < 2)
            return;
        int segs = Math.Clamp(segments, 2, MaxPolylinePts - 1);
        float span = endAngle - startAngle;
        bool closed = MathF.Abs(MathF.Abs(span) - ImaginationDeathVfxAssets.Tau) < 0.001f;
        for (int i = 0; i <= segs; i++)
        {
            if (closed && i == segs)
            {
                _polyPts[i] = _polyPts[0];
                break;
            }
            float a = startAngle + span * (i / (float)segs);
            _polyPts[i] = new Vector2(center.X + MathF.Cos(a) * rx, center.Y + MathF.Sin(a) * ry);
        }

        canvas.DrawPolyline(_polyPts.AsSpan(0, segs + 1), color, width, antialiased);
        FrameIcalls++;
    }

    public void BeginMultiline(out Vector2[] pts, out Color[] cols)
    {
        pts = _multiPts;
        cols = _multiCols;
    }

    public void FlushMultiline(CanvasItem canvas, int segmentCount, Color color, float width, bool antialiased = true)
    {
        if (segmentCount < 1 || color.A <= 0.002f)
            return;
        int count = Math.Min(segmentCount, MaxMultilineSegs);
        canvas.DrawMultiline(_multiPts.AsSpan(0, count * 2), color, width, antialiased);
        FrameIcalls++;
    }

    public void FlushMultilineColors(CanvasItem canvas, int segmentCount, float width, bool antialiased = false)
    {
        if (segmentCount < 1)
            return;
        int count = Math.Min(segmentCount, MaxMultilineSegs);
        canvas.DrawMultilineColors(_multiPts.AsSpan(0, count * 2), _multiCols.AsSpan(0, count), width, antialiased);
        FrameIcalls++;
    }

    public void AddTriangle(CanvasItem canvas, Vector2 p0, Vector2 p1, Vector2 p2, Color c0, Color c1, Color c2)
    {
        if (c0.A <= 0.002f && c1.A <= 0.002f && c2.A <= 0.002f)
            return;
        if (!float.IsFinite(p0.X) || !float.IsFinite(p0.Y) ||
            !float.IsFinite(p1.X) || !float.IsFinite(p1.Y) ||
            !float.IsFinite(p2.X) || !float.IsFinite(p2.Y))
        {
            return;
        }
        if (MathF.Abs((p1 - p0).Cross(p2 - p0)) < 0.05f)
            return;

        if (_batchActive)
            EnsureBatchCapacity(canvas, 3, 3);
        else
        {
            _batchVertCount = 0;
            _batchIndexCount = 0;
        }

        int vb = _batchVertCount;
        _batchPts[vb] = p0;     _batchCols[vb] = c0;
        _batchPts[vb + 1] = p1; _batchCols[vb + 1] = c1;
        _batchPts[vb + 2] = p2; _batchCols[vb + 2] = c2;
        _batchVertCount = vb + 3;

        int ix = _batchIndexCount;
        _batchIndices[ix++] = vb;
        _batchIndices[ix++] = vb + 1;
        _batchIndices[ix++] = vb + 2;
        _batchIndexCount = ix;

        if (!_batchActive)
            FlushBatchInternal(canvas);
    }

    public void AddDisc(CanvasItem canvas, Vector2 center, float radius, Color color, int segments = 12)
    {
        if (radius <= 0.20f || color.A <= 0.002f || !float.IsFinite(center.X) || !float.IsFinite(center.Y))
            return;

        int segs = Math.Clamp(segments, 4, 40);
        if (_batchActive)
            EnsureBatchCapacity(canvas, segs + 1, segs * 3);
        else
        {
            _batchVertCount = 0;
            _batchIndexCount = 0;
        }

        int vb = _batchVertCount;
        _batchPts[vb] = center;
        _batchCols[vb] = color;

        (float stepS, float stepC) = MathF.SinCos(ImaginationDeathVfxAssets.Tau / segs);
        float rx = radius;
        float ry = 0f;
        float cx = center.X;
        float cy = center.Y;
        for (int i = 0; i < segs; i++)
        {
            _batchPts[vb + 1 + i] = new Vector2(cx + rx, cy + ry);
            _batchCols[vb + 1 + i] = color;
            float nx = rx * stepC - ry * stepS;
            ry = rx * stepS + ry * stepC;
            rx = nx;
        }
        _batchVertCount = vb + segs + 1;

        int ix = _batchIndexCount;
        for (int i = 0; i < segs; i++)
        {
            _batchIndices[ix++] = vb;
            _batchIndices[ix++] = vb + 1 + i;
            _batchIndices[ix++] = vb + 1 + (i + 1 < segs ? i + 1 : 0);
        }
        _batchIndexCount = ix;

        if (!_batchActive)
            FlushBatchInternal(canvas);
    }

    public void AddConvexOctagon(CanvasItem canvas, ReadOnlySpan<Vector2> pts, Color color)
    {
        if (pts.Length < 8 || color.A <= 0.002f)
            return;
        for (int i = 0; i < 8; i++)
        {
            if (!float.IsFinite(pts[i].X) || !float.IsFinite(pts[i].Y))
                return;
        }

        if (_batchActive)
            EnsureBatchCapacity(canvas, 8, 18);
        else
        {
            _batchVertCount = 0;
            _batchIndexCount = 0;
        }

        int vb = _batchVertCount;
        for (int i = 0; i < 8; i++)
        {
            _batchPts[vb + i] = pts[i];
            _batchCols[vb + i] = color;
        }
        _batchVertCount = vb + 8;

        int ix = _batchIndexCount;
        for (int i = 1; i <= 6; i++)
        {
            _batchIndices[ix++] = vb;
            _batchIndices[ix++] = vb + i;
            _batchIndices[ix++] = vb + i + 1;
        }
        _batchIndexCount = ix;

        if (!_batchActive)
            FlushBatchInternal(canvas);
    }

    public void AddFeatheredSegment(CanvasItem canvas, Vector2 p0, Vector2 p1, float width, Color color)
    {
        if (width <= 0.05f || color.A <= 0.002f ||
            !float.IsFinite(p0.X) || !float.IsFinite(p0.Y) ||
            !float.IsFinite(p1.X) || !float.IsFinite(p1.Y))
        {
            return;
        }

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

        if (_batchActive)
            EnsureBatchCapacity(canvas, 8, 18);
        else
        {
            _batchVertCount = 0;
            _batchIndexCount = 0;
        }

        int vb = _batchVertCount;
        _batchPts[vb] = new Vector2(p0.X - nx * outerOff, p0.Y - ny * outerOff);
        _batchPts[vb + 1] = new Vector2(p0.X - nx * coreHalf, p0.Y - ny * coreHalf);
        _batchPts[vb + 2] = new Vector2(p0.X + nx * coreHalf, p0.Y + ny * coreHalf);
        _batchPts[vb + 3] = new Vector2(p0.X + nx * outerOff, p0.Y + ny * outerOff);
        _batchPts[vb + 4] = new Vector2(p1.X - nx * outerOff, p1.Y - ny * outerOff);
        _batchPts[vb + 5] = new Vector2(p1.X - nx * coreHalf, p1.Y - ny * coreHalf);
        _batchPts[vb + 6] = new Vector2(p1.X + nx * coreHalf, p1.Y + ny * coreHalf);
        _batchPts[vb + 7] = new Vector2(p1.X + nx * outerOff, p1.Y + ny * outerOff);

        _batchCols[vb] = zeroCol;
        _batchCols[vb + 1] = coreCol;
        _batchCols[vb + 2] = coreCol;
        _batchCols[vb + 3] = zeroCol;
        _batchCols[vb + 4] = zeroCol;
        _batchCols[vb + 5] = coreCol;
        _batchCols[vb + 6] = coreCol;
        _batchCols[vb + 7] = zeroCol;
        _batchVertCount = vb + 8;

        EmitBatchFeatheredQuadBand(vb, vb + 4);

        if (!_batchActive)
            FlushBatchInternal(canvas);
    }

    public void AddFeatheredArc(
        CanvasItem canvas,
        Vector2 center,
        float radius,
        float startAng,
        float endAng,
        int segments,
        Color color,
        float strokeW)
    {
        if (segments < 2 || radius <= 0.5f || strokeW <= 0.05f || color.A <= 0.002f ||
            !float.IsFinite(center.X) || !float.IsFinite(center.Y))
        {
            return;
        }

        int maxSegs = Math.Min((MaxBatchVerts / 4) - 1, MaxBatchIndices / 18);
        int segs = Math.Min(segments, maxSegs);
        int rings = segs + 1;

        if (_batchActive)
            EnsureBatchCapacity(canvas, rings * 4, segs * 18);
        else
        {
            _batchVertCount = 0;
            _batchIndexCount = 0;
        }

        const float feather = 0.78f;
        float coreHalf;
        float peakA;
        if (strokeW >= feather)
        {
            coreHalf = (strokeW - feather) * 0.5f;
            peakA = color.A;
        }
        else
        {
            coreHalf = 0f;
            peakA = color.A * (strokeW / feather);
        }

        float outerOff = coreHalf + feather;
        Color zeroCol = new(color.R, color.G, color.B, 0f);
        Color coreCol = new(color.R, color.G, color.B, peakA);

        float cx = center.X;
        float cy = center.Y;
        float stepAng = (endAng - startAng) / segs;
        (float stepS, float stepC) = MathF.SinCos(stepAng);
        (float sa, float ca) = MathF.SinCos(startAng);

        int vb = _batchVertCount;
        for (int i = 0; i < rings; i++)
        {
            float px = cx + ca * radius;
            float py = cy + sa * radius;

            int rBase = vb + i * 4;
            _batchPts[rBase] = new Vector2(px - ca * outerOff, py - sa * outerOff);
            _batchPts[rBase + 1] = new Vector2(px - ca * coreHalf, py - sa * coreHalf);
            _batchPts[rBase + 2] = new Vector2(px + ca * coreHalf, py + sa * coreHalf);
            _batchPts[rBase + 3] = new Vector2(px + ca * outerOff, py + sa * outerOff);
            _batchCols[rBase] = zeroCol;
            _batchCols[rBase + 1] = coreCol;
            _batchCols[rBase + 2] = coreCol;
            _batchCols[rBase + 3] = zeroCol;

            float nCa = ca * stepC - sa * stepS;
            sa = ca * stepS + sa * stepC;
            ca = nCa;
        }
        _batchVertCount = vb + rings * 4;

        for (int i = 0; i < segs; i++)
            EmitBatchFeatheredQuadBand(vb + i * 4, vb + (i + 1) * 4);

        if (!_batchActive)
            FlushBatchInternal(canvas);
    }

    private void EmitBatchFeatheredQuadBand(int r0, int r1)
    {
        int ix = _batchIndexCount;
        _batchIndices[ix++] = r0;
        _batchIndices[ix++] = r0 + 1;
        _batchIndices[ix++] = r1 + 1;
        _batchIndices[ix++] = r0;
        _batchIndices[ix++] = r1 + 1;
        _batchIndices[ix++] = r1;

        _batchIndices[ix++] = r0 + 1;
        _batchIndices[ix++] = r0 + 2;
        _batchIndices[ix++] = r1 + 2;
        _batchIndices[ix++] = r0 + 1;
        _batchIndices[ix++] = r1 + 2;
        _batchIndices[ix++] = r1 + 1;

        _batchIndices[ix++] = r0 + 2;
        _batchIndices[ix++] = r0 + 3;
        _batchIndices[ix++] = r1 + 3;
        _batchIndices[ix++] = r0 + 2;
        _batchIndices[ix++] = r1 + 3;
        _batchIndices[ix++] = r1 + 2;
        _batchIndexCount = ix;
    }

    public void DrawDiamond(CanvasItem canvas, Vector2 center, float rx, float ry, float rot, Color color, Color outlineColor, float outlineWidth = 0f)
    {
        float ca = MathF.Cos(rot);
        float sa = MathF.Sin(rot);
        Vector2 p0 = new(center.X + ca * rx, center.Y + sa * rx);
        Vector2 p1 = new(center.X - sa * ry, center.Y + ca * ry);
        Vector2 p2 = new(center.X - ca * rx, center.Y - sa * rx);
        Vector2 p3 = new(center.X + sa * ry, center.Y - ca * ry);
        bool hasOutline = outlineWidth > 0.05f && outlineColor.A > 0.004f;
        if (_batchActive)
        {
            TryEmitSafeQuad(canvas, p0, p1, p2, p3, color, color, color, color);
            if (hasOutline)
            {
                AddFeatheredSegment(canvas, p0, p1, outlineWidth, outlineColor);
                AddFeatheredSegment(canvas, p1, p2, outlineWidth, outlineColor);
                AddFeatheredSegment(canvas, p2, p3, outlineWidth, outlineColor);
                AddFeatheredSegment(canvas, p3, p0, outlineWidth, outlineColor);
            }
            return;
        }

        QuadPts[0] = p0;
        QuadPts[1] = p1;
        QuadPts[2] = p2;
        QuadPts[3] = p3;
        QuadCols[0] = color;
        QuadCols[1] = color;
        QuadCols[2] = color;
        QuadCols[3] = color;
        canvas.DrawPolygon(QuadPts, QuadCols);
        FrameIcalls++;

        if (hasOutline)
        {
            _polyPts[0] = p0;
            _polyPts[1] = p1;
            _polyPts[2] = p2;
            _polyPts[3] = p3;
            _polyPts[4] = p0;
            canvas.DrawPolyline(_polyPts.AsSpan(0, 5), outlineColor, outlineWidth, true);
            FrameIcalls++;
        }
    }

    public void DrawFourPointStar(CanvasItem canvas, Vector2 center, float outerR, float waistRatio, float rot, Color color, Color coreColor)
    {
        float w = outerR * waistRatio;
        DrawDiamond(canvas, center, outerR, w, rot, color, Colors.Transparent);
        DrawDiamond(canvas, center, outerR * 0.92f, w, rot + MathF.PI * 0.5f, color, Colors.Transparent);
        if (coreColor.A > 0.004f && outerR > 3f)
            DrawDiamond(canvas, center, outerR * 0.36f, outerR * 0.36f, rot, coreColor, Colors.Transparent);
    }

    public void DrawRotatedRect(CanvasItem canvas, Vector2 center, float hw, float hh, float rot, Color fill, Color border, float borderW = 0f)
    {
        float ca = MathF.Cos(rot);
        float sa = MathF.Sin(rot);
        float ux = ca * hw, uy = sa * hw;
        float vx = -sa * hh, vy = ca * hh;
        Vector2 p0 = new(center.X - ux - vx, center.Y - uy - vy);
        Vector2 p1 = new(center.X + ux - vx, center.Y + uy - vy);
        Vector2 p2 = new(center.X + ux + vx, center.Y + uy + vy);
        Vector2 p3 = new(center.X - ux + vx, center.Y - uy + vy);
        bool hasBorder = borderW > 0.05f && border.A > 0.004f;
        if (_batchActive)
        {
            TryEmitSafeQuad(canvas, p0, p1, p2, p3, fill, fill, fill, fill);
            if (hasBorder)
            {
                AddFeatheredSegment(canvas, p0, p1, borderW, border);
                AddFeatheredSegment(canvas, p1, p2, borderW, border);
                AddFeatheredSegment(canvas, p2, p3, borderW, border);
                AddFeatheredSegment(canvas, p3, p0, borderW, border);
            }
            return;
        }

        QuadPts[0] = p0;
        QuadPts[1] = p1;
        QuadPts[2] = p2;
        QuadPts[3] = p3;
        QuadCols[0] = fill;
        QuadCols[1] = fill;
        QuadCols[2] = fill;
        QuadCols[3] = fill;
        canvas.DrawPolygon(QuadPts, QuadCols);
        FrameIcalls++;

        if (hasBorder)
        {
            _polyPts[0] = p0;
            _polyPts[1] = p1;
            _polyPts[2] = p2;
            _polyPts[3] = p3;
            _polyPts[4] = p0;
            canvas.DrawPolyline(_polyPts.AsSpan(0, 5), border, borderW, true);
            FrameIcalls++;
        }
    }

    public void DrawInkTeardrop(CanvasItem canvas, Vector2 center, float length, float width, float rot, Color color)
    {
        // Strictly convex 8-vertex teardrop: blunt rounded nose at +X, tapered tail at -X
        float ca = MathF.Cos(rot);
        float sa = MathF.Sin(rot);
        SetRotPt(0, center, ca, sa, length * 0.55f, 0f);
        SetRotPt(1, center, ca, sa, length * 0.38f, width * 0.44f);
        SetRotPt(2, center, ca, sa, length * 0.06f, width * 0.52f);
        SetRotPt(3, center, ca, sa, -length * 0.30f, width * 0.28f);
        SetRotPt(4, center, ca, sa, -length * 0.72f, 0f);
        SetRotPt(5, center, ca, sa, -length * 0.30f, -width * 0.28f);
        SetRotPt(6, center, ca, sa, length * 0.06f, -width * 0.52f);
        SetRotPt(7, center, ca, sa, length * 0.38f, -width * 0.44f);
        if (_batchActive)
        {
            AddConvexOctagon(canvas, OctPts, color);
            return;
        }
        for (int i = 0; i < 8; i++)
            OctCols[i] = color;
        canvas.DrawPolygon(OctPts, OctCols);
        FrameIcalls++;
    }

    public void DrawPolygonOutline(CanvasItem canvas, Vector2 center, float rx, float ry, int sides, float rot, Color color, float width, float jitterAmp = 0f, int seed = 0)
    {
        if (sides < 3 || color.A <= 0.002f)
            return;

        int clampedSides = Math.Min(sides, MaxPolylinePts - 1);
        for (int i = 0; i < clampedSides; i++)
        {
            float a = rot + (i / (float)clampedSides) * ImaginationDeathVfxAssets.Tau;
            float jr = jitterAmp > 0.001f ? 1f + (ImaginationDeathVfxAssets.Hash01(seed + i * 29) - 0.5f) * jitterAmp : 1f;
            _polyPts[i] = new Vector2(center.X + MathF.Cos(a) * rx * jr, center.Y + MathF.Sin(a) * ry * jr);
        }
        _polyPts[clampedSides] = _polyPts[0];
        canvas.DrawPolyline(_polyPts.AsSpan(0, clampedSides + 1), color, width, true);
        FrameIcalls++;
    }

    public void AddFormMotifGlow(CanvasItem canvas, int styleIndex, int variant, Vector2 pos, float size, float alpha, Color accentTint)
    {
        if (alpha <= 0.004f || size <= 0.5f)
            return;

        switch (styleIndex)
        {
            case ImaginationDeathVfxAssets.StyleStarryNight:
                if ((variant & 1) == 0)
                {
                    Color gold = ImaginationDeathVfxAssets.EightFormHues[0].Lerp(accentTint, 0.25f);
                    AddGlowQuad(canvas, pos, size * 2.25f, size * 2.25f, ImaginationDeathVfxAssets.WithAlpha(gold, alpha * 0.36f));
                }
                break;
            case ImaginationDeathVfxAssets.StyleInkWash:
                if (variant % 3 != 0)
                {
                    AddGlowQuad(canvas, pos, size * 1.45f, size * 1.45f,
                        ImaginationDeathVfxAssets.WithAlpha(new Color(0.90f, 0.87f, 0.80f), alpha * 0.20f));
                }
                break;
            case ImaginationDeathVfxAssets.StyleMaximalist:
                if ((variant & 1) == 0)
                {
                    AddGlowQuad(canvas, pos, size * 1.9f, size * 1.9f,
                        ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.GoldLeaf, alpha * 0.26f));
                }
                else
                {
                    AddGlowQuad(canvas, pos, size * 2.35f, size * 2.35f,
                        ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.EightFormHues[5], alpha * 0.38f));
                }
                break;
            case ImaginationDeathVfxAssets.StyleAscii:
            {
                Color phosphor = (variant % 5) switch
                {
                    0 or 1 => ImaginationDeathVfxAssets.EightFormHues[6],
                    2 or 3 => ImaginationDeathVfxAssets.AsciiMint,
                    _ => ImaginationDeathVfxAssets.AsciiMagenta,
                };
                AddGlowQuad(canvas, pos, size * 1.95f, size * 1.95f,
                    ImaginationDeathVfxAssets.WithAlpha(phosphor, alpha * 0.26f));
                break;
            }
            case ImaginationDeathVfxAssets.StyleRealism:
                AddGlowQuad(canvas, pos, size * 1.65f, size * 1.65f,
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.RealismSlate, alpha * 0.22f));
                break;
        }
    }

    /// <summary>
    /// Draws a crisp bespoke miniature motif representing one of the 8 imagination forms.
    /// Zero font calls, zero heap allocations.
    /// </summary>
    public void DrawFormMotif(CanvasItem canvas, int styleIndex, int variant, Vector2 pos, float size, float rot, float alpha, Color accentTint, bool emitGlow = true)
    {
        if (alpha <= 0.004f || size <= 0.5f)
            return;

        switch (styleIndex)
        {
            case ImaginationDeathVfxAssets.StyleStarryNight:
            {
                if ((variant & 1) == 0)
                {
                    Color gold = ImaginationDeathVfxAssets.EightFormHues[0].Lerp(accentTint, 0.25f);
                    if (emitGlow)
                        DrawSoftGlow(canvas, pos, size * 2.25f, size * 2.25f, ImaginationDeathVfxAssets.WithAlpha(gold, alpha * 0.36f));
                    DrawFourPointStar(
                        canvas,
                        pos,
                        size * 1.15f,
                        0.28f,
                        rot,
                        ImaginationDeathVfxAssets.WithAlpha(gold, alpha),
                        ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, alpha * 0.92f));
                }
                else
                {
                    // Van Gogh curved cobalt-cerulean oil swirl stroke with golden highlight crest
                    Color cobalt = ImaginationDeathVfxAssets.DeepCobalt.Lerp(new Color(0.38f, 0.74f, 1.0f), 0.35f);
                    DrawTaperedArcRibbon(
                        canvas,
                        pos,
                        size * 0.85f,
                        size * 1.18f,
                        rot,
                        rot + 2.05f,
                        MathF.Max(1.2f, size * 0.26f),
                        5,
                        ImaginationDeathVfxAssets.WithAlpha(cobalt, alpha * 0.90f),
                        ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.WarmGold, alpha * 0.85f));
                }
                break;
            }
            case ImaginationDeathVfxAssets.StyleCollage:
            {
                float hw = size * (0.95f + (variant % 3) * 0.14f);
                float hh = size * (0.68f + ((variant + 1) % 3) * 0.10f);
                // Soft paper drop shadow
                DrawRotatedRect(canvas, pos + new Vector2(1.8f, 2.4f), hw, hh, rot,
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PaperShadow, alpha * 0.42f), Colors.Transparent);
                // Cream aged-newsprint card swatch
                Color paper = (variant % 3 == 0)
                    ? ImaginationDeathVfxAssets.EightFormHues[1]
                    : ImaginationDeathVfxAssets.PaperNewsprint;
                DrawRotatedRect(canvas, pos, hw, hh, rot,
                    ImaginationDeathVfxAssets.WithAlpha(paper, alpha * 0.96f),
                    ImaginationDeathVfxAssets.WithAlpha(new Color(0.56f, 0.47f, 0.34f), alpha * 0.65f),
                    MathF.Max(0.8f, size * 0.09f));
                // Slight crimson corner accent triangle
                float ca = MathF.Cos(rot);
                float sa = MathF.Sin(rot);
                float ux = ca * hw, uy = sa * hw;
                float vx = -sa * hh, vy = ca * hh;
                Vector2 t0 = new(pos.X + ux - vx, pos.Y + uy - vy);
                Vector2 t1 = new(pos.X + ux * 0.32f - vx, pos.Y + uy * 0.32f - vy);
                Vector2 t2 = new(pos.X + ux - vx * 0.22f, pos.Y + uy - vy * 0.22f);
                Color crim = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.CollageCrimson, alpha * 0.88f);
                if (_batchActive)
                {
                    AddTriangle(canvas, t0, t1, t2, crim, crim, crim);
                }
                else
                {
                    TriPts[0] = t0; TriPts[1] = t1; TriPts[2] = t2;
                    TriCols[0] = crim; TriCols[1] = crim; TriCols[2] = crim;
                    canvas.DrawPolygon(TriPts, TriCols);
                    FrameIcalls++;
                }
                // Tiny newsprint ink line
                if (size >= 5.5f)
                {
                    Color ink = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.CharcoalInk, alpha * 0.42f);
                    Vector2 l0 = new(pos.X - ux * 0.62f + vx * 0.25f, pos.Y - uy * 0.62f + vy * 0.25f);
                    Vector2 l1 = new(pos.X + ux * 0.48f + vx * 0.25f, pos.Y + uy * 0.48f + vy * 0.25f);
                    if (_batchActive)
                    {
                        AddFeatheredSegment(canvas, l0, l1, 1.0f, ink);
                    }
                    else
                    {
                        canvas.DrawLine(l0, l1, ink, 1.0f, true);
                        FrameIcalls++;
                    }
                }
                break;
            }
            case ImaginationDeathVfxAssets.StylePicasso:
            {
                Color facet = (variant % 3) switch
                {
                    0 => ImaginationDeathVfxAssets.EightFormHues[2],
                    1 => ImaginationDeathVfxAssets.CubistTerracotta,
                    _ => ImaginationDeathVfxAssets.CubistSlate,
                };
                float a0 = rot;
                float a1 = rot + 2.15f + (variant % 3) * 0.14f;
                float a2 = rot + 4.05f - (variant % 2) * 0.22f;
                float r0 = size * 1.28f;
                float r1 = size * 0.94f;
                float r2 = size * 0.78f;
                Vector2 p0 = new(pos.X + MathF.Cos(a0) * r0, pos.Y + MathF.Sin(a0) * r0);
                Vector2 p1 = new(pos.X + MathF.Cos(a1) * r1, pos.Y + MathF.Sin(a1) * r1);
                Vector2 p2 = new(pos.X + MathF.Cos(a2) * r2, pos.Y + MathF.Sin(a2) * r2);
                Color cMain = ImaginationDeathVfxAssets.WithAlpha(facet, alpha * 0.94f);
                Color cLit = ImaginationDeathVfxAssets.WithAlpha(facet.Lerp(ImaginationDeathVfxAssets.PearlIvory, 0.28f), alpha * 0.94f);
                Color edge = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.CharcoalInk, alpha * 0.92f);
                float ew = MathF.Max(1.1f, size * 0.14f);
                if (_batchActive)
                {
                    AddTriangle(canvas, p0, p1, p2, cLit, cMain, cMain);
                    AddFeatheredSegment(canvas, p0, p1, ew, edge);
                    AddFeatheredSegment(canvas, p1, p2, ew, edge);
                    AddFeatheredSegment(canvas, p2, p0, ew, edge);
                }
                else
                {
                    TriPts[0] = p0; TriPts[1] = p1; TriPts[2] = p2;
                    TriCols[0] = cLit; TriCols[1] = cMain; TriCols[2] = cMain;
                    canvas.DrawPolygon(TriPts, TriCols);
                    FrameIcalls++;
                    _polyPts[0] = p0;
                    _polyPts[1] = p1;
                    _polyPts[2] = p2;
                    _polyPts[3] = p0;
                    canvas.DrawPolyline(_polyPts.AsSpan(0, 4), edge, ew, true);
                    FrameIcalls++;
                }
                break;
            }
            case ImaginationDeathVfxAssets.StyleInkWash:
            {
                if (variant % 3 == 0)
                {
                    // Tiny crisp vermilion artist seal stamp square with inner ivory mark
                    float hs = size * 0.72f;
                    Color red = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.VermilionSeal, alpha * 0.95f);
                    Color ivory = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, alpha * 0.78f);
                    DrawRotatedRect(canvas, pos, hs, hs, rot * 0.35f, red, ivory, MathF.Max(0.8f, size * 0.10f));
                    if (size >= 5f)
                    {
                        Vector2 l0 = pos + new Vector2(-hs * 0.42f, 0f);
                        Vector2 l1 = pos + new Vector2(hs * 0.42f, 0f);
                        if (_batchActive)
                        {
                            AddFeatheredSegment(canvas, l0, l1, 1.0f, ivory);
                        }
                        else
                        {
                            canvas.DrawLine(l0, l1, ivory, 1.0f, true);
                            FrameIcalls++;
                        }
                    }
                }
                else
                {
                    // Soft Xuan-paper halo behind deep sumi ink teardrop
                    if (emitGlow)
                    {
                        DrawSoftGlow(canvas, pos, size * 1.45f, size * 1.45f,
                            ImaginationDeathVfxAssets.WithAlpha(new Color(0.90f, 0.87f, 0.80f), alpha * 0.20f));
                    }
                    DrawInkTeardrop(canvas, pos, size * 1.65f, size * 0.96f, rot,
                        ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.SumiInk, alpha * 0.90f));
                    if (variant % 4 == 1)
                    {
                        // Tiny paired vermilion fleck beside ink drop
                        Vector2 fleck = pos + new Vector2(MathF.Cos(rot + 1.1f) * size * 0.68f, MathF.Sin(rot + 1.1f) * size * 0.68f);
                        float fleckR = MathF.Max(1.2f, size * 0.18f);
                        Color fleckCol = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.VermilionSeal, alpha * 0.88f);
                        if (_batchActive)
                        {
                            AddDisc(canvas, fleck, fleckR, fleckCol, 8);
                        }
                        else
                        {
                            canvas.DrawCircle(fleck, fleckR, fleckCol);
                            FrameIcalls++;
                        }
                    }
                }
                break;
            }
            case ImaginationDeathVfxAssets.StyleAero:
            {
                float r = size * (0.85f + (variant % 3) * 0.14f);
                Color rimA = (variant % 2 == 0)
                    ? ImaginationDeathVfxAssets.EightFormHues[4]
                    : ImaginationDeathVfxAssets.AeroMint;
                Color rimB = ImaginationDeathVfxAssets.AeroLavender;
                Color fillCol = ImaginationDeathVfxAssets.WithAlpha(rimA.Lerp(Colors.White, 0.35f), alpha * 0.22f);
                Color rimBCol = ImaginationDeathVfxAssets.WithAlpha(rimB, alpha * 0.82f);
                Color rimACol = ImaginationDeathVfxAssets.WithAlpha(rimA, alpha * 0.92f);
                Color hiCol = ImaginationDeathVfxAssets.WithAlpha(Colors.White, alpha * 0.92f);
                Color dotCol = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.AeroMint, alpha * 0.68f);
                if (_batchActive)
                {
                    AddDisc(canvas, pos, r, fillCol, 12);
                    AddFeatheredArc(canvas, pos, r, 0.2f, MathF.PI + 0.35f, 12, rimBCol, MathF.Max(1.0f, r * 0.15f));
                    AddFeatheredArc(canvas, pos, r, MathF.PI + 0.15f, ImaginationDeathVfxAssets.Tau + 0.35f, 12, rimACol, MathF.Max(1.1f, r * 0.16f));
                    AddFeatheredArc(canvas, pos, r * 0.66f, MathF.PI * 1.06f, MathF.PI * 1.48f, 6, hiCol, MathF.Max(1.0f, r * 0.17f));
                    AddDisc(canvas, pos + new Vector2(r * 0.36f, r * 0.34f), MathF.Max(0.8f, r * 0.12f), dotCol, 8);
                }
                else
                {
                    // Translucent iridescent glass fill
                    canvas.DrawCircle(pos, r, fillCol);
                    // Dual-hue thin-film bubble rim
                    canvas.DrawArc(pos, r, 0.2f, MathF.PI + 0.35f, 12, rimBCol, MathF.Max(1.0f, r * 0.15f), true);
                    canvas.DrawArc(pos, r, MathF.PI + 0.15f, ImaginationDeathVfxAssets.Tau + 0.35f, 12, rimACol, MathF.Max(1.1f, r * 0.16f), true);
                    // Crisp glossy top-left white crescent highlight
                    canvas.DrawArc(pos, r * 0.66f, MathF.PI * 1.06f, MathF.PI * 1.48f, 6, hiCol, MathF.Max(1.0f, r * 0.17f), true);
                    canvas.DrawCircle(pos + new Vector2(r * 0.36f, r * 0.34f), MathF.Max(0.8f, r * 0.12f), dotCol);
                    FrameIcalls += 5;
                }
                break;
            }
            case ImaginationDeathVfxAssets.StyleMaximalist:
            {
                if ((variant & 1) == 0)
                {
                    // Gilded gold-leaf diamond petal (#FFEAA0) with dark bronze hairline
                    if (emitGlow)
                    {
                        DrawSoftGlow(canvas, pos, size * 1.9f, size * 1.9f,
                            ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.GoldLeaf, alpha * 0.26f));
                    }
                    DrawDiamond(
                        canvas,
                        pos,
                        size * 1.18f,
                        size * 0.56f,
                        rot,
                        ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.GoldLeaf, alpha * 0.96f),
                        ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.BronzeInk, alpha * 0.72f),
                        MathF.Max(0.9f, size * 0.10f));
                }
                else
                {
                    // Ruby-magenta stained-glass jewel sparkle
                    Color jewel = ImaginationDeathVfxAssets.EightFormHues[5];
                    if (emitGlow)
                    {
                        DrawSoftGlow(canvas, pos, size * 2.35f, size * 2.35f,
                            ImaginationDeathVfxAssets.WithAlpha(jewel, alpha * 0.38f));
                    }
                    DrawFourPointStar(
                        canvas,
                        pos,
                        size * 1.08f,
                        0.32f,
                        rot * 0.5f,
                        ImaginationDeathVfxAssets.WithAlpha(jewel, alpha * 0.96f),
                        ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.GoldLeaf, alpha * 0.95f));
                }
                break;
            }
            case ImaginationDeathVfxAssets.StyleAscii:
            {
                Color phosphor = (variant % 5) switch
                {
                    0 or 1 => ImaginationDeathVfxAssets.EightFormHues[6],
                    2 or 3 => ImaginationDeathVfxAssets.AsciiMint,
                    _ => ImaginationDeathVfxAssets.AsciiMagenta,
                };
                if (emitGlow)
                {
                    DrawSoftGlow(canvas, pos, size * 1.95f, size * 1.95f,
                        ImaginationDeathVfxAssets.WithAlpha(phosphor, alpha * 0.26f));
                }
                DrawVectorAsciiGlyph(canvas, variant % 6, pos, size * 0.86f,
                    ImaginationDeathVfxAssets.WithAlpha(phosphor, alpha * 0.96f),
                    MathF.Max(1.25f, size * 0.17f));
                break;
            }
            default:
            {
                // Realism: backlit cool silver North Atlantic rain/mist droplet with bright pearl glint
                float dropTilt = -0.32f + ((variant % 3) - 1) * 0.08f;
                Color silver = ImaginationDeathVfxAssets.EightFormHues[7];
                if (emitGlow)
                {
                    DrawSoftGlow(canvas, pos, size * 1.65f, size * 1.65f,
                        ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.RealismSlate, alpha * 0.22f));
                }
                DrawInkTeardrop(canvas, pos, size * 1.48f, size * 0.64f, MathF.PI * 0.5f + dropTilt,
                    ImaginationDeathVfxAssets.WithAlpha(silver, alpha * 0.86f));
                Vector2 glintPos = pos + new Vector2(-size * 0.12f, size * 0.14f);
                float glintR = MathF.Max(1.0f, size * 0.18f);
                Color glintCol = ImaginationDeathVfxAssets.WithAlpha(Colors.White, alpha * 0.92f);
                if (_batchActive)
                {
                    AddDisc(canvas, glintPos, glintR, glintCol, 8);
                }
                else
                {
                    canvas.DrawCircle(glintPos, glintR, glintCol);
                    FrameIcalls++;
                }
                break;
            }
        }
    }

    /// <summary>
    /// Draws crisp tiny terminal glyphs (<c>*</c>, <c>+</c>, <c>~</c>, <c>0</c>, <c>1</c>, <c>#</c>)
    /// purely via batched vector polyline/multiline/rect calls (or triangle-array feathered segments when batched).
    /// </summary>
    public void DrawVectorAsciiGlyph(CanvasItem canvas, int glyphKind, Vector2 c, float s, Color col, float w)
    {
        switch (glyphKind)
        {
            case 0: // *
            {
                float d = s * 0.68f;
                if (_batchActive)
                {
                    AddFeatheredSegment(canvas, new Vector2(c.X, c.Y - s), new Vector2(c.X, c.Y + s), w, col);
                    AddFeatheredSegment(canvas, new Vector2(c.X - s, c.Y), new Vector2(c.X + s, c.Y), w, col);
                    AddFeatheredSegment(canvas, new Vector2(c.X - d, c.Y - d), new Vector2(c.X + d, c.Y + d), w, col);
                    AddFeatheredSegment(canvas, new Vector2(c.X - d, c.Y + d), new Vector2(c.X + d, c.Y - d), w, col);
                }
                else
                {
                    _multiPts[0] = new Vector2(c.X, c.Y - s);     _multiPts[1] = new Vector2(c.X, c.Y + s);
                    _multiPts[2] = new Vector2(c.X - s, c.Y);     _multiPts[3] = new Vector2(c.X + s, c.Y);
                    _multiPts[4] = new Vector2(c.X - d, c.Y - d); _multiPts[5] = new Vector2(c.X + d, c.Y + d);
                    _multiPts[6] = new Vector2(c.X - d, c.Y + d); _multiPts[7] = new Vector2(c.X + d, c.Y - d);
                    canvas.DrawMultiline(_multiPts.AsSpan(0, 8), col, w, false);
                    FrameIcalls++;
                }
                break;
            }
            case 1: // +
            {
                if (_batchActive)
                {
                    AddFeatheredSegment(canvas, new Vector2(c.X, c.Y - s), new Vector2(c.X, c.Y + s), w, col);
                    AddFeatheredSegment(canvas, new Vector2(c.X - s, c.Y), new Vector2(c.X + s, c.Y), w, col);
                }
                else
                {
                    _multiPts[0] = new Vector2(c.X, c.Y - s); _multiPts[1] = new Vector2(c.X, c.Y + s);
                    _multiPts[2] = new Vector2(c.X - s, c.Y); _multiPts[3] = new Vector2(c.X + s, c.Y);
                    canvas.DrawMultiline(_multiPts.AsSpan(0, 4), col, w, false);
                    FrameIcalls++;
                }
                break;
            }
            case 2: // ~
            {
                float q = s * 0.42f;
                Vector2 p0 = new(c.X - s, c.Y + q * 0.6f);
                Vector2 p1 = new(c.X - s * 0.34f, c.Y - q);
                Vector2 p2 = new(c.X + s * 0.34f, c.Y + q);
                Vector2 p3 = new(c.X + s, c.Y - q * 0.6f);
                if (_batchActive)
                {
                    AddFeatheredSegment(canvas, p0, p1, w, col);
                    AddFeatheredSegment(canvas, p1, p2, w, col);
                    AddFeatheredSegment(canvas, p2, p3, w, col);
                }
                else
                {
                    _polyPts[0] = p0;
                    _polyPts[1] = p1;
                    _polyPts[2] = p2;
                    _polyPts[3] = p3;
                    canvas.DrawPolyline(_polyPts.AsSpan(0, 4), col, w, true);
                    FrameIcalls++;
                }
                break;
            }
            case 3: // 0
            {
                float hw = s * 0.68f;
                float hh = s * 0.94f;
                if (_batchActive)
                {
                    Vector2 tl = new(c.X - hw, c.Y - hh);
                    Vector2 tr = new(c.X + hw, c.Y - hh);
                    Vector2 br = new(c.X + hw, c.Y + hh);
                    Vector2 bl = new(c.X - hw, c.Y + hh);
                    AddFeatheredSegment(canvas, tl, tr, w, col);
                    AddFeatheredSegment(canvas, tr, br, w, col);
                    AddFeatheredSegment(canvas, br, bl, w, col);
                    AddFeatheredSegment(canvas, bl, tl, w, col);
                    AddFeatheredSegment(canvas, new Vector2(c.X - hw * 0.65f, c.Y + hh * 0.60f), new Vector2(c.X + hw * 0.65f, c.Y - hh * 0.60f), MathF.Max(1f, w * 0.8f), col);
                }
                else
                {
                    canvas.DrawRect(new Rect2(c.X - hw, c.Y - hh, hw * 2f, hh * 2f), col, false, w, false);
                    canvas.DrawLine(new Vector2(c.X - hw * 0.65f, c.Y + hh * 0.60f), new Vector2(c.X + hw * 0.65f, c.Y - hh * 0.60f), col, MathF.Max(1f, w * 0.8f), false);
                    FrameIcalls += 2;
                }
                break;
            }
            case 4: // 1
            {
                float hh = s * 0.96f;
                if (_batchActive)
                {
                    AddFeatheredSegment(canvas, new Vector2(c.X, c.Y - hh), new Vector2(c.X, c.Y + hh), w, col);
                    AddFeatheredSegment(canvas, new Vector2(c.X - s * 0.45f, c.Y - hh * 0.52f), new Vector2(c.X, c.Y - hh), w, col);
                    AddFeatheredSegment(canvas, new Vector2(c.X - s * 0.52f, c.Y + hh), new Vector2(c.X + s * 0.52f, c.Y + hh), w, col);
                }
                else
                {
                    _multiPts[0] = new Vector2(c.X, c.Y - hh);                _multiPts[1] = new Vector2(c.X, c.Y + hh);
                    _multiPts[2] = new Vector2(c.X - s * 0.45f, c.Y - hh * 0.52f); _multiPts[3] = new Vector2(c.X, c.Y - hh);
                    _multiPts[4] = new Vector2(c.X - s * 0.52f, c.Y + hh);    _multiPts[5] = new Vector2(c.X + s * 0.52f, c.Y + hh);
                    canvas.DrawMultiline(_multiPts.AsSpan(0, 6), col, w, false);
                    FrameIcalls++;
                }
                break;
            }
            default: // #
            {
                float o = s * 0.38f;
                if (_batchActive)
                {
                    AddFeatheredSegment(canvas, new Vector2(c.X - o, c.Y - s), new Vector2(c.X - o, c.Y + s), w, col);
                    AddFeatheredSegment(canvas, new Vector2(c.X + o, c.Y - s), new Vector2(c.X + o, c.Y + s), w, col);
                    AddFeatheredSegment(canvas, new Vector2(c.X - s, c.Y - o), new Vector2(c.X + s, c.Y - o), w, col);
                    AddFeatheredSegment(canvas, new Vector2(c.X - s, c.Y + o), new Vector2(c.X + s, c.Y + o), w, col);
                }
                else
                {
                    _multiPts[0] = new Vector2(c.X - o, c.Y - s); _multiPts[1] = new Vector2(c.X - o, c.Y + s);
                    _multiPts[2] = new Vector2(c.X + o, c.Y - s); _multiPts[3] = new Vector2(c.X + o, c.Y + s);
                    _multiPts[4] = new Vector2(c.X - s, c.Y - o); _multiPts[5] = new Vector2(c.X + s, c.Y - o);
                    _multiPts[6] = new Vector2(c.X - s, c.Y + o); _multiPts[7] = new Vector2(c.X + s, c.Y + o);
                    canvas.DrawMultiline(_multiPts.AsSpan(0, 8), col, w, false);
                    FrameIcalls++;
                }
                break;
            }
        }
    }

    private void SetRotPt(int idx, Vector2 center, float ca, float sa, float lx, float ly)
    {
        OctPts[idx] = new Vector2(center.X + ca * lx - sa * ly, center.Y + sa * lx + ca * ly);
    }
}

/// <summary>
/// Rear procedural halo VFX mounted behind the Boss sprite (<c>ZIndex = -1</c>):
/// <list type="bullet">
///   <item>Act I (0.00–0.30s): contracting pale-gold impact aura + 2 inward shock-echo arcs.</item>
///   <item>Act II (0.30–2.52s): feathered per-form ambient backlight + dual silhouette rings styled per form for all 8 forms.</item>
///   <item>Act III (2.52–3.00s): 8-hue concentric Prism Iris / Painter's Wheel corona + 16 rotating starlight rays + pearl-gold core bloom.</item>
///   <item>Act IV (3.00–4.40s): expanding golden-white awakening bloom ring + warm residual stardust halo fading strictly to 0 by 4.15s.</item>
/// </list>
/// </summary>
public sealed partial class NImaginationDeathBackHaloVfx : Node2D
{
    private const int MaxBeatRecords = 10;
    private const float LowPerfRedrawIntervalSec = 1f / 30f;

    private struct BeatEchoRecord
    {
        public bool Active;
        public int BeatIndex;
        public int StyleIndex;
        public Color Crest;
        public Color Glow;
        public float TriggerTimeSec;
    }

    private readonly BeatEchoRecord[] _beatEchoes = new BeatEchoRecord[MaxBeatRecords];
    private readonly ImaginationDeathDrawScratch _scratch = new();

    private ImaginationDeathVfxState _state;
    private Vector2 _whaleCenterLocal;
    private bool _hasState;
    private float _lastRedrawCanonicalTime = float.NegativeInfinity;
    private int _lastRedrawBeatIndex = -1;
    private int _lastRedrawActIndex = -1;
    private bool _forceNextRedraw = true;

    public int LastDrawIcalls { get; private set; }

    public NImaginationDeathBackHaloVfx()
    {
        ZAsRelative = true;
        ZIndex = -1;
    }

    public void ApplyState(in ImaginationDeathVfxState state, Vector2 whaleCenterLocal, bool forceImmediate = false)
    {
        _state = state;
        _whaleCenterLocal = whaleCenterLocal;
        _hasState = true;

        if (!forceImmediate &&
            ThingsPerfProfile.IsLowPerfEnabled &&
            !_forceNextRedraw &&
            state.BeatIndex == _lastRedrawBeatIndex &&
            state.ActIndex == _lastRedrawActIndex &&
            state.CanonicalTimeSec >= _lastRedrawCanonicalTime &&
            (state.CanonicalTimeSec - _lastRedrawCanonicalTime) < LowPerfRedrawIntervalSec - 0.0005f)
        {
            return;
        }

        _lastRedrawCanonicalTime = state.CanonicalTimeSec;
        _lastRedrawBeatIndex = state.BeatIndex;
        _lastRedrawActIndex = state.ActIndex;
        _forceNextRedraw = false;
        QueueRedraw();
    }

    public void ClearBeatRecords()
    {
        Array.Clear(_beatEchoes);
        _lastRedrawCanonicalTime = float.NegativeInfinity;
        _lastRedrawBeatIndex = -1;
        _lastRedrawActIndex = -1;
        _forceNextRedraw = true;
        QueueRedraw();
    }

    public void NotifyBeatTransition(int beatIndex, string styleId, Color crest, Color glow, float canonicalTimeSec)
    {
        int styleIdx = ImaginationDeathVfxAssets.StyleIdToIndex(styleId);
        int slot = FindOrAllocateBeatSlot(beatIndex);
        _beatEchoes[slot] = new BeatEchoRecord
        {
            Active = true,
            BeatIndex = beatIndex,
            StyleIndex = styleIdx,
            Crest = crest,
            Glow = glow,
            TriggerTimeSec = canonicalTimeSec,
        };
        _forceNextRedraw = true;
        QueueRedraw();
    }

    private int FindOrAllocateBeatSlot(int beatIndex)
    {
        int empty = -1;
        int oldest = 0;
        float oldestTime = float.MaxValue;

        for (int i = 0; i < MaxBeatRecords; i++)
        {
            if (_beatEchoes[i].Active && _beatEchoes[i].BeatIndex == beatIndex)
                return i;
            if (!_beatEchoes[i].Active && empty < 0)
                empty = i;
            if (_beatEchoes[i].Active && _beatEchoes[i].TriggerTimeSec < oldestTime)
            {
                oldestTime = _beatEchoes[i].TriggerTimeSec;
                oldest = i;
            }
        }

        return empty >= 0 ? empty : oldest;
    }

    public override void _Draw()
    {
        if (!_hasState)
        {
            LastDrawIcalls = 0;
            return;
        }

        _scratch.BeginFrame(this, includeVignette: false);
        float t = _state.CanonicalTimeSec;
        Vector2 c = _whaleCenterLocal;

        // Act I (0.00–0.30s with soft overlap out to 0.36s): contracting pale-gold impact aura
        if (_state.ActIndex == 1 || t < 0.36f)
            DrawActOneImpactHalo(c, t);

        // Act II (0.30–2.52s with smooth fade-in/out): feathered per-form backlight & styled dual rings
        if (_state.ActIndex == 2 || (t >= 0.24f && t <= 2.66f))
            DrawActTwoFlashbackHalo(c, t);

        // Act III (2.52–3.00s showstopper, gentle blend tail to 3.22s): 8-hue Prism Iris Corona
        if (_state.ActIndex == 3 || _state.ClimaxConverge01 > 0.001f || (t >= 2.46f && t <= 3.22f))
            DrawActThreePrismCorona(c, t);

        // Act IV (3.00–4.40s, strictly faded to 0 by t = 4.15s): awakening bloom ring & residual stardust halo
        if (_state.ActIndex == 4 || _state.Awakening01 > 0.001f || (t >= 2.96f && t <= 4.16f))
            DrawActFourAwakeningHalo(c, t);

        LastDrawIcalls = _scratch.FrameIcalls;
    }

    private void DrawActOneImpactHalo(Vector2 center, float t)
    {
        float u = ImaginationDeathVfxAssets.Clamp01(t / 0.30f);
        float ease = 1f - (1f - u) * (1f - u);
        float env = (0.45f + 0.55f * ImaginationDeathVfxAssets.SmoothStep(0f, 0.04f, t))
            * (1f - ImaginationDeathVfxAssets.SmoothStep(0.26f, 0.36f, t));
        if (env <= 0.002f)
            return;

        // Subtly echo the lethal form's accent hue alongside pale gold
        int lethalStyleIdx = ImaginationDeathVfxAssets.StyleIdToIndex(_state.ActiveStyleId);
        Color lethalAccent = _state.ActiveCrestColor.A > 0.01f
            ? _state.ActiveCrestColor
            : ImaginationDeathVfxAssets.EightFormHues[lethalStyleIdx];
        Color lethalGlow = _state.ActiveGlowColor.A > 0.01f
            ? _state.ActiveGlowColor
            : lethalAccent;
        for (int i = 0; i < MaxBeatRecords; i++)
        {
            if (_beatEchoes[i].Active && _beatEchoes[i].BeatIndex == 0)
            {
                lethalStyleIdx = _beatEchoes[i].StyleIndex;
                lethalAccent = _beatEchoes[i].Crest.A > 0.01f
                    ? _beatEchoes[i].Crest
                    : ImaginationDeathVfxAssets.EightFormHues[lethalStyleIdx];
                lethalGlow = _beatEchoes[i].Glow.A > 0.01f
                    ? _beatEchoes[i].Glow
                    : lethalAccent;
                break;
            }
        }

        Color outerHue = ImaginationDeathVfxAssets.WarmGold.Lerp(lethalGlow, 0.30f);
        Color innerHue = ImaginationDeathVfxAssets.PearlIvory.Lerp(lethalAccent, 0.22f);

        float pulseBoost = 1f + _state.BeatPulse * 0.22f;
        float rOuter = Mathf.Lerp(390f, 205f, ease) * pulseBoost;
        float rInner = Mathf.Lerp(210f, 128f, ease);

        _scratch.DrawSoftGlow(this, center, rOuter * 1.18f, rOuter * 0.86f,
            ImaginationDeathVfxAssets.WithAlpha(outerHue, 0.32f * env));
        _scratch.DrawSoftGlow(this, center, rInner * 1.15f, rInner * 0.90f,
            ImaginationDeathVfxAssets.WithAlpha(innerHue, 0.26f * env));

        // 2 thin inward shock-echo arcs pulling toward spine_chest (batched into 1 triangle array)
        const float ax = 1.16f;
        const float ay = 0.86f;
        float arcR1 = Mathf.Lerp(352f, 152f, ease);
        float arcR2 = Mathf.Lerp(298f, 124f, ease);
        float rotBase = -0.35f + ease * 0.42f;
        Color arcGold = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.WarmGold.Lerp(lethalAccent, 0.26f), 0.62f * env);
        Color arcPearl = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, 0.78f * env);

        _scratch.BeginRibbonBatch();
        _scratch.DrawTaperedArcRibbon(this, center, arcR1, arcR1 * 0.96f, rotBase, rotBase + 2.10f,
            5.2f * (1f - u * 0.35f), 16, arcGold, arcPearl, ax, ay);
        _scratch.DrawTaperedArcRibbon(this, center, arcR2, arcR2 * 0.97f, rotBase + MathF.PI, rotBase + MathF.PI + 2.02f,
            4.2f * (1f - u * 0.35f), 16, arcPearl, arcGold, ax, ay);
        _scratch.FlushRibbonBatch(this);

        // Elliptical hairlines matching ribbon (1.16, 0.86) aspect exactly
        _scratch.DrawEllipseArc(this, center, arcR1 * 0.98f * ax, arcR1 * 0.98f * ay, rotBase + 0.18f, rotBase + 1.92f, 18,
            ImaginationDeathVfxAssets.WithAlpha(innerHue, 0.48f * env), 1.4f, true);
        _scratch.DrawEllipseArc(this, center, arcR2 * 0.98f * ax, arcR2 * 0.98f * ay, rotBase + MathF.PI + 0.18f, rotBase + MathF.PI + 1.84f, 18,
            ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, 0.42f * env), 1.2f, true);
    }

    private void DrawActTwoFlashbackHalo(Vector2 center, float t)
    {
        float env = ImaginationDeathVfxAssets.SmoothStep(0.24f, 0.33f, t) * (1f - ImaginationDeathVfxAssets.SmoothStep(2.48f, 2.64f, t));
        if (env <= 0.02f)
            return;

        int styleIdx = ImaginationDeathVfxAssets.StyleIdToIndex(_state.ActiveStyleId);
        Color glow = _state.ActiveGlowColor.A > 0.01f ? _state.ActiveGlowColor : ImaginationDeathVfxAssets.EightFormHues[styleIdx];
        Color crest = _state.ActiveCrestColor.A > 0.01f ? _state.ActiveCrestColor : ImaginationDeathVfxAssets.EightFormHues[styleIdx];

        float pulse = ImaginationDeathVfxAssets.Clamp01(_state.BeatPulse);
        float local01 = ImaginationDeathVfxAssets.Clamp01(_state.BeatLocal01);

        // Soft feathered elliptical per-form ambient backlight matching whale proportions
        float backRx = 425f + pulse * 52f + MathF.Sin(t * 4.5f) * 12f;
        float backRy = 278f + pulse * 36f;
        _scratch.DrawSoftGlow(this, center, backRx, backRy, ImaginationDeathVfxAssets.WithAlpha(glow, (0.34f + pulse * 0.16f) * env));
        _scratch.DrawSoftGlow(this, center, backRx * 0.56f, backRy * 0.58f,
            ImaginationDeathVfxAssets.WithAlpha(crest.Lerp(ImaginationDeathVfxAssets.PearlIvory, 0.32f), (0.20f + pulse * 0.14f) * env));

        // Lingering expanding echo rings from previous beat cuts (musical overtone stack)
        for (int i = 0; i < MaxBeatRecords; i++)
        {
            ref readonly BeatEchoRecord rec = ref _beatEchoes[i];
            if (!rec.Active)
                continue;
            float age = t - rec.TriggerTimeSec;
            if (age <= 0.001f || age > 0.46f)
                continue;
            float au = age / 0.46f;
            float ease = 1f - (1f - au) * (1f - au);
            float echoAlpha = (1f - au) * (1f - au) * 0.34f * env;
            if (echoAlpha <= 0.004f)
                continue;
            float er = Mathf.Lerp(170f, 395f, ease);
            Color ringGlow = rec.Glow.A > 0.01f ? rec.Glow : ImaginationDeathVfxAssets.EightFormHues[rec.StyleIndex];
            Color ringCrest = rec.Crest.A > 0.01f ? rec.Crest : ImaginationDeathVfxAssets.EightFormHues[rec.StyleIndex];
            _scratch.DrawSoftRing(this, center, er * 1.18f, er * 0.85f, ImaginationDeathVfxAssets.WithAlpha(ringGlow, echoAlpha * 0.58f));
            _scratch.DrawEllipseArc(this, center, er * 1.18f, er * 0.85f, 0f, ImaginationDeathVfxAssets.Tau, 40,
                ImaginationDeathVfxAssets.WithAlpha(ringCrest, echoAlpha * 0.72f), 1.4f, true);
        }

        // Expanding / contracting dual form-styled silhouette ring pair
        float rOuter = Mathf.Lerp(218f, 292f, 1f - (1f - local01) * (1f - local01)) + pulse * 18f;
        float rInner = Mathf.Lerp(248f, 178f, local01) - pulse * 8f;
        float ringAlpha = (0.56f + pulse * 0.32f) * env;

        DrawFormStyledRing(center, styleIdx, rOuter, rInner, t, pulse, crest, glow, ringAlpha);
    }

    private void DrawFormStyledRing(
        Vector2 center,
        int styleIdx,
        float rOuter,
        float rInner,
        float t,
        float pulse,
        Color crest,
        Color glow,
        float alpha)
    {
        const float ax = 1.16f;
        const float ay = 0.86f;

        switch (styleIdx)
        {
            case ImaginationDeathVfxAssets.StyleRealism:
            {
                // 6-sided hexagonal SLR camera aperture ring + crisp angled inner shutter blade ticks
                float rot = t * 0.28f + pulse * 0.14f;
                Color silver = ImaginationDeathVfxAssets.WithAlpha(crest.Lerp(ImaginationDeathVfxAssets.EightFormHues[7], 0.5f), alpha * 0.90f);
                Color slate = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.RealismSlate, alpha * 0.55f);
                _scratch.DrawSoftRing(this, center, rOuter * ax, rOuter * ay, slate * new Color(1, 1, 1, 0.45f));
                _scratch.DrawPolygonOutline(this, center, rOuter * ax, rOuter * ay, 6, rot, silver, 2.4f);
                _scratch.DrawPolygonOutline(this, center, rInner * ax, rInner * ay, 6, rot + 0.18f, slate, 1.5f);
                _scratch.BeginMultiline(out Vector2[] mPts, out _);
                for (int i = 0; i < 6; i++)
                {
                    float a = rot + i * (ImaginationDeathVfxAssets.Tau / 6f);
                    float aNext = a + 0.42f;
                    mPts[i * 2] = new Vector2(center.X + MathF.Cos(a) * rOuter * ax, center.Y + MathF.Sin(a) * rOuter * ay);
                    mPts[i * 2 + 1] = new Vector2(center.X + MathF.Cos(aNext) * rInner * ax, center.Y + MathF.Sin(aNext) * rInner * ay);
                }
                _scratch.FlushMultiline(this, 6, ImaginationDeathVfxAssets.WithAlpha(Colors.White, alpha * 0.55f), 1.3f, true);
                break;
            }
            case ImaginationDeathVfxAssets.StyleAscii:
            {
                // Stepped 24-segment dashed digital ring + 12 inner dashes + 4 crosshair ticks (40 segs -> 1 DrawMultilineColors!)
                float steppedT = MathF.Floor(t * 14f) / 14f;
                float rot = steppedT * 0.65f;
                Color cyanHi = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.EightFormHues[6], alpha * 0.94f);
                Color cyanLo = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.EightFormHues[6], alpha * 0.70f);
                Color mintHi = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.AsciiMint, alpha * 0.80f);
                Color mintLo = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.AsciiMint, alpha * 0.58f);
                const int dashes = 24;
                float step = ImaginationDeathVfxAssets.Tau / dashes;
                _scratch.BeginMultiline(out Vector2[] mPts, out Color[] mCols);
                int seg = 0;
                for (int i = 0; i < dashes; i++)
                {
                    float a0 = rot + i * step;
                    float a1 = a0 + step * 0.58f;
                    mPts[seg * 2] = new Vector2(center.X + MathF.Cos(a0) * rOuter * ax, center.Y + MathF.Sin(a0) * rOuter * ay);
                    mPts[seg * 2 + 1] = new Vector2(center.X + MathF.Cos(a1) * rOuter * ax, center.Y + MathF.Sin(a1) * rOuter * ay);
                    mCols[seg] = (i % 3 == 0) ? ((i % 2 == 0) ? mintHi : mintLo) : ((i % 2 == 0) ? cyanHi : cyanLo);
                    seg++;

                    if (i % 2 == 0)
                    {
                        float b0 = -rot * 1.2f + i * step;
                        float b1 = b0 + step * 0.44f;
                        mPts[seg * 2] = new Vector2(center.X + MathF.Cos(b0) * rInner * ax, center.Y + MathF.Sin(b0) * rInner * ay);
                        mPts[seg * 2 + 1] = new Vector2(center.X + MathF.Cos(b1) * rInner * ax, center.Y + MathF.Sin(b1) * rInner * ay);
                        mCols[seg] = mintLo;
                        seg++;
                    }
                }
                // 4 crisp terminal crosshair ticks
                for (int k = 0; k < 4; k++)
                {
                    float ka = k * MathF.PI * 0.5f;
                    mPts[seg * 2] = new Vector2(center.X + MathF.Cos(ka) * (rOuter + 8f) * ax, center.Y + MathF.Sin(ka) * (rOuter + 8f) * ay);
                    mPts[seg * 2 + 1] = new Vector2(center.X + MathF.Cos(ka) * (rOuter + 26f) * ax, center.Y + MathF.Sin(ka) * (rOuter + 26f) * ay);
                    mCols[seg] = cyanHi;
                    seg++;
                }
                _scratch.FlushMultilineColors(this, seg, 2.0f, false);
                break;
            }
            case ImaginationDeathVfxAssets.StyleMaximalist:
            {
                // 8-petal Gothic rose-window filigree arcs + golden keystone gems (batched into 1 AA triangle array!)
                float rot = t * 0.24f;
                Color gold = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.GoldLeaf, alpha * 0.90f);
                Color ruby = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.EightFormHues[5], alpha * 0.65f);
                _scratch.DrawSoftRing(this, center, rOuter * 0.98f, rOuter * 0.98f, ruby * new Color(1, 1, 1, 0.45f));

                _scratch.BeginRibbonBatch();
                _scratch.AddFeatheredArc(this, center, rInner, 0f, ImaginationDeathVfxAssets.Tau, 44, gold, 2.0f);
                _scratch.AddFeatheredArc(this, center, rOuter * 1.04f, 0f, ImaginationDeathVfxAssets.Tau, 48,
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.GoldLeaf, alpha * 0.52f), 1.3f);

                const int petals = 8;
                float sector = ImaginationDeathVfxAssets.Tau / petals;
                float petalR = (rOuter - rInner) * 0.92f + 22f;
                float midR = (rInner + rOuter) * 0.50f;
                for (int i = 0; i < petals; i++)
                {
                    float a = rot + i * sector;
                    Vector2 lobeC = new(center.X + MathF.Cos(a) * midR, center.Y + MathF.Sin(a) * midR);
                    _scratch.AddFeatheredArc(this, lobeC, petalR * 0.72f, a - 1.25f, a + 1.25f, 10, gold, 1.9f);
                    _scratch.AddFeatheredArc(this, lobeC, petalR * 0.52f, a - 1.05f, a + 1.05f, 8, ruby, 1.4f);
                }

                for (int i = 0; i < petals; i++)
                {
                    float a = rot + i * sector;
                    Vector2 tip = new(center.X + MathF.Cos(a) * (rOuter + 14f), center.Y + MathF.Sin(a) * (rOuter + 14f));
                    _scratch.DrawDiamond(this, tip, 7.5f, 4.2f, a, gold, Colors.Transparent);
                }
                _scratch.FlushRibbonBatch(this);
                break;
            }
            case ImaginationDeathVfxAssets.StyleAero:
            {
                // Pearlescent double soap-bubble ring + specular top-left gloss crescent
                Color cyan = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.EightFormHues[4], alpha * 0.86f);
                Color mint = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.AeroMint, alpha * 0.78f);
                Color lav = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.AeroLavender, alpha * 0.72f);
                _scratch.DrawSoftRing(this, center, rOuter * 1.08f, rOuter * 0.92f, cyan * new Color(1, 1, 1, 0.48f));
                _scratch.DrawEllipseArc(this, center, rInner * 1.08f, rInner * 0.92f, 0f, ImaginationDeathVfxAssets.Tau, 40,
                    ImaginationDeathVfxAssets.WithAlpha(mint, alpha * 0.62f), 1.7f, true);
                _scratch.BeginRibbonBatch();
                _scratch.DrawTaperedArcRibbon(this, center, rOuter, rOuter, 0f, MathF.PI * 1.15f, 3.6f, 16, cyan, lav, 1.08f, 0.92f);
                _scratch.DrawTaperedArcRibbon(this, center, rOuter, rOuter, MathF.PI * 0.95f, ImaginationDeathVfxAssets.Tau + 0.15f, 3.6f, 16, lav, mint, 1.08f, 0.92f);
                // Top-left glossy highlight arc
                _scratch.DrawTaperedArcRibbon(this, center, rOuter * 0.93f, rOuter * 0.93f, MathF.PI * 1.08f, MathF.PI * 1.46f,
                    5.8f, 12,
                    ImaginationDeathVfxAssets.WithAlpha(Colors.White, alpha * 0.76f),
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.AeroMint, alpha * 0.45f), 1.08f, 0.92f);
                _scratch.FlushRibbonBatch(this);
                break;
            }
            case ImaginationDeathVfxAssets.StyleInkWash:
            {
                // Tapering sumi-ink brush circle (ensō) with split dry-brush gap + tiny vermilion seal mark
                float rot = -0.82f + t * 0.14f;
                Color sumi = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.SumiInk, alpha * 0.76f);
                Color wash = ImaginationDeathVfxAssets.WithAlpha(new Color(0.22f, 0.24f, 0.28f), alpha * 0.34f);
                Color paperGlow = ImaginationDeathVfxAssets.WithAlpha(new Color(0.95f, 0.92f, 0.85f), alpha * 0.32f);
                _scratch.DrawSoftGlow(this, center, rOuter * 1.12f, rOuter * 0.92f, paperGlow);
                _scratch.BeginRibbonBatch();
                // Soft capillary ink bleed outer ribbon
                _scratch.DrawTaperedArcRibbon(this, center, rOuter, rOuter * 0.95f, rot, rot + 5.55f,
                    15.5f, 24, wash, ImaginationDeathVfxAssets.WithAlpha(wash, wash.A * 0.18f), 1.08f, 0.92f,
                    taperBothEnds: false, deckleJitter: 5.5f, deckleSeed: 101);
                // Bold wet sumi main ensō stroke
                _scratch.DrawTaperedArcRibbon(this, center, rOuter, rOuter * 0.96f, rot, rot + 5.42f,
                    9.4f, 24, sumi, ImaginationDeathVfxAssets.WithAlpha(sumi, sumi.A * 0.24f), 1.08f, 0.92f,
                    taperBothEnds: false, deckleJitter: 3.2f, deckleSeed: 211);
                // Dry-brush trailing bristle hair
                _scratch.DrawTaperedArcRibbon(this, center, rOuter * 0.93f, rOuter * 0.90f, rot + 4.35f, rot + 5.72f,
                    2.6f, 10, sumi * new Color(1, 1, 1, 0.55f), Colors.Transparent, 1.08f, 0.92f, taperBothEnds: true);
                _scratch.FlushRibbonBatch(this);
                // Tiny vermilion seal square beside opening gap
                float sealAng = rot + 5.88f;
                Vector2 sealPos = new(center.X + MathF.Cos(sealAng) * rOuter * 1.08f, center.Y + MathF.Sin(sealAng) * rOuter * 0.92f);
                _scratch.DrawRotatedRect(this, sealPos, 8.5f, 8.5f, 0.08f,
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.VermilionSeal, alpha * 0.92f),
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, alpha * 0.62f), 1.2f);
                break;
            }
            case ImaginationDeathVfxAssets.StylePicasso:
            {
                // 9-sided angular Synthetic Cubism halo + offset inner facet polygon & corner wedges
                float steppedT = MathF.Floor(t * 9f) / 9f;
                float rot = steppedT * 0.40f;
                Color ochre = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.EightFormHues[2], alpha * 0.90f);
                Color terra = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.CubistTerracotta, alpha * 0.72f);
                Color ink = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.CharcoalInk, alpha * 0.84f);
                _scratch.DrawPolygonOutline(this, center, rOuter * ax, rOuter * ay, 9, rot, ink, 4.2f, 0.16f, 37);
                _scratch.DrawPolygonOutline(this, center, rOuter * ax, rOuter * ay, 9, rot, ochre, 2.2f, 0.16f, 37);
                _scratch.DrawPolygonOutline(this, center + new Vector2(8f, -6f), rInner * ax, rInner * ay, 9, -rot * 0.7f + 0.35f, terra, 2.0f, 0.18f, 73);
                _scratch.BeginMultiline(out Vector2[] mPts, out _);
                int seg = 0;
                for (int i = 0; i < 9; i += 3)
                {
                    float a = rot + (i / 9f) * ImaginationDeathVfxAssets.Tau;
                    mPts[seg * 2] = new Vector2(center.X + MathF.Cos(a) * rOuter * ax, center.Y + MathF.Sin(a) * rOuter * ay);
                    mPts[seg * 2 + 1] = new Vector2(center.X + MathF.Cos(a + 0.26f) * rInner * ax, center.Y + MathF.Sin(a + 0.26f) * rInner * ay);
                    seg++;
                }
                _scratch.FlushMultiline(this, seg, ink, 2.0f, true);
                break;
            }
            case ImaginationDeathVfxAssets.StyleCollage:
            {
                // Layered torn-edge paper-swatch arcs with drop shadow & masking-tape bridge tabs (batched into 1 call!)
                float steppedT = MathF.Floor(t * 7f) / 7f;
                float rot = steppedT * 0.30f;
                Color cream = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.EightFormHues[1], alpha * 0.88f);
                Color news = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PaperNewsprint, alpha * 0.78f);
                Color shadow = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PaperShadow, alpha * 0.42f);
                _scratch.BeginRibbonBatch();
                for (int k = 0; k < 3; k++)
                {
                    float a0 = rot + k * (ImaginationDeathVfxAssets.Tau / 3f) + 0.12f;
                    float a1 = a0 + 1.62f;
                    float rBand = (k % 2 == 0) ? rOuter : rInner * 1.12f;
                    _scratch.DrawTaperedArcRibbon(this, center + new Vector2(4f, 6f), rBand, rBand, a0, a1,
                        10.5f, 12, shadow, shadow, ax, ay, taperBothEnds: true, deckleJitter: 5.5f, deckleSeed: 400 + k * 77);
                    _scratch.DrawTaperedArcRibbon(this, center, rBand, rBand, a0, a1,
                        9.8f, 12, k == 0 ? cream : news, cream, ax, ay, taperBothEnds: true, deckleJitter: 5.5f, deckleSeed: 400 + k * 77);
                    // Small masking-tape / crimson corner tab bridging the seam
                    float tabA = a0 + 0.25f;
                    Vector2 tabP = new(center.X + MathF.Cos(tabA) * rBand * ax, center.Y + MathF.Sin(tabA) * rBand * ay);
                    Color tabCol = (k == 1)
                        ? ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.CollageCrimson, alpha * 0.82f)
                        : ImaginationDeathVfxAssets.WithAlpha(new Color(0.89f, 0.82f, 0.60f), alpha * 0.74f);
                    _scratch.DrawRotatedRect(this, tabP, 12f, 4.5f, tabA + 0.35f, tabCol, Colors.Transparent);
                }
                _scratch.FlushRibbonBatch(this);
                break;
            }
            default:
            {
                // Starry Night: counter-rotating dashed Van Gogh impasto swirl rings (122 quads -> 1 call!)
                Color gold = ImaginationDeathVfxAssets.WithAlpha(crest.Lerp(ImaginationDeathVfxAssets.EightFormHues[0], 0.55f), alpha * 0.92f);
                Color cobalt = ImaginationDeathVfxAssets.WithAlpha(glow.Lerp(ImaginationDeathVfxAssets.DeepCobalt, 0.55f), alpha * 0.72f);
                Color pearl = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, alpha * 0.76f);
                _scratch.BeginRibbonBatch();
                const int outerDashes = 12;
                float stepOut = ImaginationDeathVfxAssets.Tau / outerDashes;
                for (int i = 0; i < outerDashes; i++)
                {
                    float a0 = t * 0.55f + i * stepOut;
                    float a1 = a0 + stepOut * 0.66f;
                    _scratch.DrawTaperedArcRibbon(this, center, rOuter, rOuter + 6f, a0, a1,
                        4.8f, 6, cobalt, gold, ax, ay);
                }
                const int innerDashes = 10;
                float stepIn = ImaginationDeathVfxAssets.Tau / innerDashes;
                for (int i = 0; i < innerDashes; i++)
                {
                    float a0 = -t * 0.42f + i * stepIn;
                    float a1 = a0 + stepIn * 0.60f;
                    _scratch.DrawTaperedArcRibbon(this, center, rInner, rInner - 5f, a0, a1,
                        3.6f, 5, gold, pearl, ax, ay);
                }
                _scratch.FlushRibbonBatch(this);
                break;
            }
        }
    }

    private void DrawActThreePrismCorona(Vector2 center, float t)
    {
        // Determine climax normalized parameter c in [0, 1] across Act III (2.52..3.00s)
        float c = _state.ClimaxConverge01 > 0.001f
            ? ImaginationDeathVfxAssets.Clamp01(_state.ClimaxConverge01)
            : ImaginationDeathVfxAssets.Clamp01((t - 2.52f) / 0.48f);

        float envIn = ImaginationDeathVfxAssets.SmoothStep(2.46f, 2.58f, t);
        float envOut = 1f - ImaginationDeathVfxAssets.SmoothStep(2.96f, 3.22f, t);
        float env = envIn * envOut;
        if (env <= 0.02f)
            return;

        // Soft spectral backdrop bloom expanding into warm gold at convergence (c = 0.72 -> t ≈ 2.866s)
        float convergePeak = 1f - ImaginationDeathVfxAssets.Clamp01(MathF.Abs(c - 0.72f) / 0.34f);
        convergePeak = convergePeak * convergePeak * (3f - 2f * convergePeak);

        _scratch.DrawSoftGlow(this, center, 445f, 345f,
            ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.WarmGold, (0.20f + convergePeak * 0.24f) * env));

        // Batch all 16 radial cathedral rays (64 verts) + all 8-hue 3-pass prism corona ribbons
        // (352 quads = 752 verts) into ONE single CanvasItemAddTriangleArray icall in strict painter's order!
        _scratch.BeginRibbonBatch();

        const int rayCount = 16;
        float rayRot = t * 0.42f + c * 0.58f;
        for (int i = 0; i < rayCount; i++)
        {
            float a = rayRot + (i / (float)rayCount) * ImaginationDeathVfxAssets.Tau;
            bool isPrimary = (i & 1) == 0;
            float hueIdx = (i % ImaginationDeathVfxAssets.FormCount) / (float)ImaginationDeathVfxAssets.FormCount;
            Color rayHue = ImaginationDeathVfxAssets.SampleEightHue(hueIdx + t * 0.16f)
                .Lerp(ImaginationDeathVfxAssets.PearlIvory, 0.50f + convergePeak * 0.30f);
            float baseLen = isPrimary ? 445f : 298f;
            float outerR = baseLen * (0.72f + 0.38f * convergePeak) + (c > 0.72f ? (c - 0.72f) * 260f : 0f);
            float innerW = isPrimary ? 4.2f : 2.2f;
            float outerW = isPrimary ? 15.5f : 8.5f;
            float rayA = (isPrimary ? 0.24f : 0.15f) * (0.55f + 0.65f * convergePeak) * env;
            _scratch.DrawTaperedRay(
                this,
                center,
                a,
                34f,
                outerR,
                innerW,
                outerW,
                ImaginationDeathVfxAssets.WithAlpha(rayHue, rayA),
                ImaginationDeathVfxAssets.WithAlpha(rayHue, 0f));
        }

        // 8-Hue Concentric Prism Iris / Painter's Wheel Corona:
        // Spirals inward r = 420 -> 192 (framing the whale silhouette cleanly instead of hiding behind the belly!)
        // as c goes 0 -> 0.72, then springs gently outward in luminous pearl-gold release.
        float baseRadius;
        float pearlRelease = 0f;
        if (c <= 0.72f)
        {
            float u = c / 0.72f;
            float easeIn = 1f - MathF.Pow(1f - u, 2.25f);
            baseRadius = Mathf.Lerp(420f, 192f, easeIn);
        }
        else
        {
            float u = (c - 0.72f) / 0.28f;
            float springOut = 1f - (1f - u) * (1f - u);
            baseRadius = Mathf.Lerp(192f, 268f, springOut);
            pearlRelease = springOut;
        }

        float wheelTwist = c * 2.55f + t * 0.55f;
        const float aspectX = 1.24f;
        const float aspectY = 0.88f;

        for (int i = 0; i < ImaginationDeathVfxAssets.FormCount; i++)
        {
            Color formHue = ImaginationDeathVfxAssets.EightFormHues[i];
            Color nextHue = ImaginationDeathVfxAssets.EightFormHues[(i + 1) % ImaginationDeathVfxAssets.FormCount];

            // Layered concentric offset so all 8 signature hues remain unmistakably readable around the whale
            float layerOffset = ((i % 2 == 0) ? 1f : -1f) * (24f * (1f - convergePeak * 0.42f))
                              + (i - 3.5f) * (6.8f * (1f - convergePeak * 0.35f));
            float rStart = MathF.Max(148f, baseRadius + layerOffset + 34f * (1f - c * 0.55f));
            float rEnd = MathF.Max(136f, baseRadius + layerOffset - 16f * (1f - pearlRelease));

            float startAng = wheelTwist + (i / (float)ImaginationDeathVfxAssets.FormCount) * ImaginationDeathVfxAssets.Tau;
            float sweepLen = Mathf.Lerp(1.68f, 2.15f, convergePeak) - pearlRelease * 0.20f;
            float endAng = startAng + sweepLen;

            Color cStart = formHue.Lerp(ImaginationDeathVfxAssets.PearlIvory, pearlRelease * 0.44f);
            Color cEnd = formHue.Lerp(nextHue, 0.32f).Lerp(ImaginationDeathVfxAssets.WarmGold, 0.16f + pearlRelease * 0.48f);

            float ribbonHalfW = Mathf.Lerp(13.0f, 17.5f, convergePeak) * (1f - pearlRelease * 0.24f);
            float ribbonAlpha = ImaginationDeathVfxAssets.Clamp01((0.86f + convergePeak * 0.14f) * (1f - pearlRelease * 0.20f) * env);

            // Pass 1: wide soft outer spectral bloom ribbon
            _scratch.DrawTaperedArcRibbon(
                this,
                center,
                rStart,
                rEnd,
                startAng,
                endAng,
                ribbonHalfW * 2.25f,
                16,
                ImaginationDeathVfxAssets.WithAlpha(cStart, ribbonAlpha * 0.30f),
                ImaginationDeathVfxAssets.WithAlpha(cEnd, ribbonAlpha * 0.28f),
                aspectX,
                aspectY);

            // Pass 2: crisp luminous satin brush-arc ribbon
            _scratch.DrawTaperedArcRibbon(
                this,
                center,
                rStart,
                rEnd,
                startAng,
                endAng,
                ribbonHalfW,
                16,
                ImaginationDeathVfxAssets.WithAlpha(cStart, ribbonAlpha * 0.88f),
                ImaginationDeathVfxAssets.WithAlpha(cEnd, ribbonAlpha * 0.92f),
                aspectX,
                aspectY);

            // Pass 3: fine luminous ivory-gold center filament
            _scratch.DrawTaperedArcRibbon(
                this,
                center,
                rStart,
                rEnd,
                startAng + 0.14f,
                endAng - 0.14f,
                ribbonHalfW * 0.28f,
                12,
                ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, ribbonAlpha * 0.68f),
                ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.WarmGold, ribbonAlpha * 0.62f),
                aspectX,
                aspectY);
        }

        _scratch.FlushRibbonBatch(this);

        // Layered feathered warm pearl-gold core bloom peaking at convergence (c ≈ 0.72)
        float bloomEnv = (0.28f + 0.72f * convergePeak) * env;
        float coreScale = 0.85f + 0.42f * convergePeak + pearlRelease * 0.35f;
        _scratch.DrawSoftGlow(this, center, 275f * coreScale, 215f * coreScale,
            ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.WarmGold, 0.36f * bloomEnv));
        _scratch.DrawSoftGlow(this, center, 168f * coreScale, 138f * coreScale,
            ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, 0.44f * bloomEnv));
        _scratch.DrawSoftRing(this, center, baseRadius * aspectX, baseRadius * aspectY,
            ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, 0.34f * convergePeak * env));
    }

    private void DrawActFourAwakeningHalo(Vector2 center, float t)
    {
        if (t >= 4.15f)
            return;

        float fadeEnd = 1f - ImaginationDeathVfxAssets.SmoothStep(3.55f, 4.15f, t);
        float fadeStart = ImaginationDeathVfxAssets.SmoothStep(2.96f, 3.08f, t);
        if (fadeEnd <= 0.002f || fadeStart <= 0.002f)
            return;

        // Expanding golden-white awakening bloom ring (2.98..4.08s), ellipse-matched (1.15, 0.90)
        float ringU = ImaginationDeathVfxAssets.Clamp01((t - 2.98f) / 1.08f);
        if (ringU > 0f && ringU < 1f)
        {
            float ease = 1f - MathF.Pow(1f - ringU, 2.8f);
            float r = Mathf.Lerp(118f, 590f, ease);
            float ringA = (1f - ringU) * (1f - ringU) * fadeStart * fadeEnd;
            _scratch.DrawSoftRing(this, center, r * 1.15f, r * 0.90f,
                ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.WarmGold, ringA * 0.46f));
            _scratch.DrawEllipseArc(this, center, r * 1.15f, r * 0.90f, 0f, ImaginationDeathVfxAssets.Tau, 48,
                ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, ringA * 0.42f), 1.6f, true);
        }

        // Warm residual stardust halo gently cradling the dissolving whale
        float dissolveStay = 1f - ImaginationDeathVfxAssets.Clamp01(_state.Dissolve01) * 0.65f;
        float haloA = fadeStart * fadeEnd * dissolveStay;
        float breathe = 1f + MathF.Sin((t - 3.0f) * 3.2f) * 0.05f;
        _scratch.DrawSoftGlow(this, center, 340f * breathe, 235f * breathe,
            ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.WarmGold, 0.28f * haloA));
        _scratch.DrawSoftGlow(this, center + new Vector2(-28f, -18f), 175f * breathe, 130f * breathe,
            ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, 0.22f * haloA));
    }
}

/// <summary>
/// Foreground procedural VFX layer &amp; floating glitch-scrolling death title banner mounted in
/// <c>CombatVfxContainer</c> (<c>ZAsRelative = true, ZIndex = 6</c>, above creatures and below
/// CRT overlay &amp; <c>NCombatUi</c>).
///
/// Every particle trajectory is evaluated analytically as a pure deterministic function of
/// <see cref="ImaginationDeathVfxState.CanonicalTimeSec"/> so live playback and random-access
/// preview captures render bit-consistent frames with zero heap allocation in <see cref="_Draw"/>.
/// </summary>
public sealed partial class NImaginationDeathVfx : Node2D
{
    private const int MaxBeatRecords = 10;
    private const int BurstMotifsPerBeat = 14;
    private const float BurstLifetimeSec = 0.56f;
    private const int ConvergenceStreakCount = 24;
    private const int KeepsakeEmberCount = 68;

    private const float DefaultBannerWidth = 196f;
    private const float DefaultBannerHeight = 40f;
    private const int DefaultTitleFontSize = 26;
    private const float LowPerfRedrawIntervalSec = 1f / 30f;

    private readonly struct KeepsakeDrawItem
    {
        public readonly int StyleIndex;
        public readonly int Variant;
        public readonly Vector2 Pos;
        public readonly float Size;
        public readonly float Rot;
        public readonly float Alpha;
        public readonly float U;
        public readonly Color Accent;

        public KeepsakeDrawItem(int styleIndex, int variant, Vector2 pos, float size, float rot, float alpha, float u, Color accent)
        {
            StyleIndex = styleIndex;
            Variant = variant;
            Pos = pos;
            Size = size;
            Rot = rot;
            Alpha = alpha;
            U = u;
            Accent = accent;
        }
    }

    private struct BeatBurstRecord
    {
        public bool Active;
        public int BeatIndex;
        public int StyleIndex;
        public Color Crest;
        public Color Glow;
        public float TriggerTimeSec;
    }

    private readonly struct ConvergenceStreak
    {
        public readonly int StyleIndex;
        public readonly float StartAngle;
        public readonly float StartRadius;
        public readonly float CurlRad;
        public readonly float Delay01;
        public readonly float Duration01;
        public readonly float TailFraction;
        public readonly float Width;

        public ConvergenceStreak(int styleIndex, float startAngle, float startRadius, float curlRad, float delay01, float duration01, float tailFraction, float width)
        {
            StyleIndex = styleIndex;
            StartAngle = startAngle;
            StartRadius = startRadius;
            CurlRad = curlRad;
            Delay01 = delay01;
            Duration01 = duration01;
            TailFraction = tailFraction;
            Width = width;
        }
    }

    private readonly struct KeepsakeEmber
    {
        public readonly int StyleIndex;
        public readonly int Variant;
        public readonly Vector2 OffsetFromWhale;
        public readonly float SpawnTimeSec;
        public readonly float LifetimeSec;
        public readonly float VyPxPerSec;     // -55 .. -145 px/s upward buoyant rise
        public readonly float DriftXPxPerSec;
        public readonly float BreezeAmp;
        public readonly float BreezeFreq;
        public readonly float BreezePhase;
        public readonly float BaseSize;
        public readonly float BaseRot;
        public readonly float SpinRate;
        public readonly float PeakAlpha;

        public KeepsakeEmber(
            int styleIndex,
            int variant,
            Vector2 offsetFromWhale,
            float spawnTimeSec,
            float lifetimeSec,
            float vyPxPerSec,
            float driftXPxPerSec,
            float breezeAmp,
            float breezeFreq,
            float breezePhase,
            float baseSize,
            float baseRot,
            float spinRate,
            float peakAlpha)
        {
            StyleIndex = styleIndex;
            Variant = variant;
            OffsetFromWhale = offsetFromWhale;
            SpawnTimeSec = spawnTimeSec;
            LifetimeSec = lifetimeSec;
            VyPxPerSec = vyPxPerSec;
            DriftXPxPerSec = driftXPxPerSec;
            BreezeAmp = breezeAmp;
            BreezeFreq = breezeFreq;
            BreezePhase = breezePhase;
            BaseSize = baseSize;
            BaseRot = baseRot;
            SpinRate = spinRate;
            PeakAlpha = peakAlpha;
        }
    }

    private static readonly StringName ThemePanel = "panel";
    private static readonly StringName ThemeFont = "font";
    private static readonly StringName ThemeFontSize = "font_size";
    private static readonly StringName ThemeFontColor = "font_color";
    private static readonly StringName ThemeFontOutlineColor = "font_outline_color";
    private static readonly StringName ThemeFontShadowColor = "font_shadow_color";
    private static readonly StringName ThemeOutlineSize = "outline_size";
    private static readonly StringName ThemeShadowOffsetX = "shadow_offset_x";
    private static readonly StringName ThemeShadowOffsetY = "shadow_offset_y";

    private static readonly ConvergenceStreak[] SharedConvergenceStreaks = BuildConvergenceStreaks();
    private static readonly KeepsakeEmber[] SharedKeepsakeEmbers = BuildKeepsakeEmbers();

    private readonly BeatBurstRecord[] _beatBursts = new BeatBurstRecord[MaxBeatRecords];
    private readonly KeepsakeDrawItem[] _keepsakeDrawScratch = new KeepsakeDrawItem[KeepsakeEmberCount];
    private readonly ImaginationDeathDrawScratch _scratch = new();

    private ImaginationDeathVfxState _state;
    private Vector2 _initialWhaleCenterGlobal;
    private Vector2 _initialTitleAnchorGlobal;
    private bool _initialized;
    private bool _hasState;
    private float _lastRedrawCanonicalTime = float.NegativeInfinity;
    private int _lastRedrawBeatIndex = -1;
    private int _lastRedrawActIndex = -1;
    private bool _forceNextRedraw = true;

    // Reusable frameless floating title label created once in Initialize() — zero allocation in _Draw()
    private PanelContainer? _titlePanel;
    private StyleBoxEmpty? _titleStyleBox;
    private Label? _titleLabel;
    private Font? _customTitleFont;
    private int _titleFontSize = DefaultTitleFontSize;
    private string _lastTitleText = string.Empty;

    // Dirty-check caches for UpdateTitleBanner (avoids redundant theme/layout mutations)
    private bool _bannerStateInitialized;
    private bool _lastBannerVisible;
    private Color _lastTextCol;
    private Color _lastOutlineCol;
    private Color _lastFontShadowCol;
    private int _lastOutlineSize = -1;
    private float _lastBannerW = -1f;
    private float _lastBannerH = -1f;
    private Vector2 _lastPanelPos = new(float.NaN, float.NaN);
    private float _lastPanelScale = float.NaN;
    private float _lastPanelAlpha = float.NaN;

    // Locked-width text measurement cache (eliminates per-frame GetMinimumSize() & glitch jitter)
    private string? _lastMeasureKeyA;
    private string? _lastMeasureKeyB;
    private Font? _lastMeasureFont;
    private int _lastMeasureFontSize = -1;
    private float _cachedBannerW = DefaultBannerWidth;
    private float _cachedBannerH = DefaultBannerHeight;

    // Cached visible viewport rect in local space keyed by (vpRect, canvasTransform, globalTransform)
    private bool _hasCachedViewportRect;
    private Rect2 _cachedVpRect;
    private Transform2D _cachedCanvasTransform;
    private Transform2D _cachedGlobalTransform;
    private Rect2 _cachedViewportRectLocal;

    public int LastDrawIcalls { get; private set; }

    public NImaginationDeathVfx()
    {
        ZAsRelative = true;
        ZIndex = 6;
    }

    /// <summary>
    /// Pre-builds and caches all 4 procedural <see cref="ImageTexture"/> assets via bulk
    /// <see cref="Image.CreateFromData"/> so lethal-hit frame 0 incurs zero generation stall.
    /// </summary>
    public static void PrewarmTextures()
    {
        ImaginationDeathVfxAssets.PrewarmAll();
    }

    public void Initialize(Vector2 initialWhaleCenterGlobal, Vector2 initialTitleAnchorGlobal)
    {
        _initialWhaleCenterGlobal = initialWhaleCenterGlobal;
        _initialTitleAnchorGlobal = initialTitleAnchorGlobal;
        _initialized = true;

        EnsureTitleBanner();
        if (_titlePanel != null && GodotObject.IsInstanceValid(_titlePanel))
        {
            Vector2 localAnchor = GlobalToLocalSafe(initialTitleAnchorGlobal);
            PositionTitleBanner(localAnchor, DefaultBannerWidth, DefaultBannerHeight);
            _titlePanel.Visible = false;
            _lastBannerVisible = false;
        }

        // Warm procedural textures up front so the first death frame stays hitch-free
        PrewarmTextures();
    }

    public void SetTitleFont(Font? font, int fontSize = 26)
    {
        _customTitleFont = font;
        _titleFontSize = Math.Clamp(Math.Max(fontSize + 5, DefaultTitleFontSize), 24, 38);
        ApplyTitleFontOverrides();
    }

    public void ApplyState(in ImaginationDeathVfxState state, bool forceImmediate = false)
    {
        _state = state;
        _hasState = true;

        if (!_initialized)
        {
            _initialWhaleCenterGlobal = state.WhaleCenterGlobal;
            _initialTitleAnchorGlobal = state.TitleAnchorGlobal;
            _initialized = true;
        }

        if (!forceImmediate &&
            ThingsPerfProfile.IsLowPerfEnabled &&
            !_forceNextRedraw &&
            state.BeatIndex == _lastRedrawBeatIndex &&
            state.ActIndex == _lastRedrawActIndex &&
            state.CanonicalTimeSec >= _lastRedrawCanonicalTime &&
            (state.CanonicalTimeSec - _lastRedrawCanonicalTime) < LowPerfRedrawIntervalSec - 0.0005f)
        {
            return;
        }

        _lastRedrawCanonicalTime = state.CanonicalTimeSec;
        _lastRedrawBeatIndex = state.BeatIndex;
        _lastRedrawActIndex = state.ActIndex;
        _forceNextRedraw = false;

        EnsureTitleBanner();
        UpdateTitleBanner(state);
        QueueRedraw();
    }

    public void ClearBeatRecords()
    {
        Array.Clear(_beatBursts);
        _lastRedrawCanonicalTime = float.NegativeInfinity;
        _lastRedrawBeatIndex = -1;
        _lastRedrawActIndex = -1;
        _forceNextRedraw = true;
        QueueRedraw();
    }

    public void NotifyBeatTransition(int beatIndex, string styleId, Color crest, Color glow, float canonicalTimeSec)
    {
        int styleIdx = ImaginationDeathVfxAssets.StyleIdToIndex(styleId);
        int slot = FindOrAllocateBeatSlot(beatIndex);
        _beatBursts[slot] = new BeatBurstRecord
        {
            Active = true,
            BeatIndex = beatIndex,
            StyleIndex = styleIdx,
            Crest = crest,
            Glow = glow,
            TriggerTimeSec = canonicalTimeSec,
        };
        _forceNextRedraw = true;
        QueueRedraw();
    }

    private int FindOrAllocateBeatSlot(int beatIndex)
    {
        int empty = -1;
        int oldest = 0;
        float oldestTime = float.MaxValue;

        for (int i = 0; i < MaxBeatRecords; i++)
        {
            if (_beatBursts[i].Active && _beatBursts[i].BeatIndex == beatIndex)
                return i;
            if (!_beatBursts[i].Active && empty < 0)
                empty = i;
            if (_beatBursts[i].Active && _beatBursts[i].TriggerTimeSec < oldestTime)
            {
                oldestTime = _beatBursts[i].TriggerTimeSec;
                oldest = i;
            }
        }

        return empty >= 0 ? empty : oldest;
    }

    private void EnsureTitleBanner()
    {
        if (_titlePanel != null && GodotObject.IsInstanceValid(_titlePanel))
            return;

        _titleStyleBox = new StyleBoxEmpty
        {
            ContentMarginLeft = 8f,
            ContentMarginRight = 8f,
            ContentMarginTop = 2f,
            ContentMarginBottom = 2f,
        };

        _titlePanel = new PanelContainer
        {
            Name = "DeathTitleBanner",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(DefaultBannerWidth, DefaultBannerHeight),
            Size = new Vector2(DefaultBannerWidth, DefaultBannerHeight),
            Visible = false,
            ZAsRelative = true,
            ZIndex = 2,
        };
        _titlePanel.AddThemeStyleboxOverride(ThemePanel, _titleStyleBox);

        _titleLabel = new Label
        {
            Name = "DeathTitleLabel",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Off,
            ClipText = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        _titleLabel.AddThemeConstantOverride(ThemeOutlineSize, 7);
        _titleLabel.AddThemeConstantOverride(ThemeShadowOffsetX, 0);
        _titleLabel.AddThemeConstantOverride(ThemeShadowOffsetY, 2);
        _titleLabel.AddThemeColorOverride(ThemeFontShadowColor, new Color(0.0f, 0.0f, 0.02f, 0.78f));
        _titleLabel.AddThemeColorOverride(ThemeFontColor, ImaginationDeathVfxAssets.PearlIvory);
        _titleLabel.AddThemeColorOverride(ThemeFontOutlineColor, new Color(0.03f, 0.04f, 0.09f, 0.96f));

        // Reset dirty-check caches so the first ApplyState writes deterministic values
        _bannerStateInitialized = false;
        _lastBannerVisible = false;
        _lastOutlineSize = 7;
        _lastBannerW = -1f;
        _lastBannerH = -1f;
        _lastPanelPos = new Vector2(float.NaN, float.NaN);
        _lastPanelScale = float.NaN;
        _lastPanelAlpha = float.NaN;
        _lastMeasureFontSize = -1;
        _lastTitleText = string.Empty;

        ApplyTitleFontOverrides();
        _titlePanel.AddChild(_titleLabel);
        AddChild(_titlePanel);
    }

    private void ApplyTitleFontOverrides()
    {
        _lastMeasureFontSize = -1;
        if (_titleLabel == null || !GodotObject.IsInstanceValid(_titleLabel))
            return;

        if (_customTitleFont != null && GodotObject.IsInstanceValid(_customTitleFont))
            _titleLabel.AddThemeFontOverride(ThemeFont, _customTitleFont);
        else
            _titleLabel.RemoveThemeFontOverride(ThemeFont);

        _titleLabel.AddThemeFontSizeOverride(ThemeFontSize, _titleFontSize);
    }

    private static bool ColorChanged(Color a, Color b, float eps = 0.002f) =>
        MathF.Abs(a.R - b.R) > eps ||
        MathF.Abs(a.G - b.G) > eps ||
        MathF.Abs(a.B - b.B) > eps ||
        MathF.Abs(a.A - b.A) > eps;

    private static bool TransformEquals(in Transform2D a, in Transform2D b) =>
        a.X == b.X && a.Y == b.Y && a.Origin == b.Origin;

    private void ResolveBannerDimensions(string displayText, string? lockFrom, string? lockTo, out float bannerW, out float bannerH)
    {
        bool hasLockPair = !string.IsNullOrEmpty(lockFrom) || !string.IsNullOrEmpty(lockTo);
        string keyA = hasLockPair ? (lockFrom ?? string.Empty) : displayText;
        string? keyB = hasLockPair ? (lockTo ?? string.Empty) : null;

        if (_lastMeasureFontSize == _titleFontSize &&
            ReferenceEquals(_lastMeasureFont, _customTitleFont) &&
            string.Equals(_lastMeasureKeyA, keyA, StringComparison.Ordinal) &&
            string.Equals(_lastMeasureKeyB, keyB, StringComparison.Ordinal))
        {
            bannerW = _cachedBannerW;
            bannerH = _cachedBannerH;
            return;
        }

        _lastMeasureKeyA = keyA;
        _lastMeasureKeyB = keyB;
        _lastMeasureFont = _customTitleFont;
        _lastMeasureFontSize = _titleFontSize;

        if (hasLockPair && _titleLabel != null)
        {
            Font? resolvedFont = (_customTitleFont != null && GodotObject.IsInstanceValid(_customTitleFont))
                ? _customTitleFont
                : _titleLabel.GetThemeFont(ThemeFont);
            if (resolvedFont != null && GodotObject.IsInstanceValid(resolvedFont))
            {
                Vector2 szA = keyA.Length > 0
                    ? resolvedFont.GetStringSize(keyA, HorizontalAlignment.Center, -1f, _titleFontSize)
                    : Vector2.Zero;
                Vector2 szB = !string.IsNullOrEmpty(keyB)
                    ? resolvedFont.GetStringSize(keyB, HorizontalAlignment.Center, -1f, _titleFontSize)
                    : Vector2.Zero;
                float maxW = MathF.Max(szA.X, szB.X);
                float maxH = MathF.Max(szA.Y, szB.Y);
                if (maxW > 1f)
                {
                    _cachedBannerW = Mathf.Clamp(MathF.Max(DefaultBannerWidth, maxW + 62f), DefaultBannerWidth, 540f);
                    _cachedBannerH = MathF.Max(DefaultBannerHeight, maxH + 12f);
                    bannerW = _cachedBannerW;
                    bannerH = _cachedBannerH;
                    return;
                }
            }
        }

        Vector2 labelMin = _titleLabel != null ? _titleLabel.GetMinimumSize() : Vector2.Zero;
        _cachedBannerW = Mathf.Clamp(MathF.Max(DefaultBannerWidth, labelMin.X + 58f), DefaultBannerWidth, 540f);
        _cachedBannerH = MathF.Max(DefaultBannerHeight, labelMin.Y + 12f);
        bannerW = _cachedBannerW;
        bannerH = _cachedBannerH;
    }

    private void UpdateTitleBanner(in ImaginationDeathVfxState state)
    {
        if (_titlePanel == null || !GodotObject.IsInstanceValid(_titlePanel) ||
            _titleLabel == null || !GodotObject.IsInstanceValid(_titleLabel) ||
            _titleStyleBox == null)
        {
            return;
        }

        string text = state.DisplayTitleText ?? string.Empty;
        float alpha = ImaginationDeathVfxAssets.Clamp01(state.TitleAlpha);
        if (alpha <= 0.004f || text.Length == 0)
        {
            if (!_bannerStateInitialized || _lastBannerVisible)
            {
                _titlePanel.Visible = false;
                _lastBannerVisible = false;
            }
            return;
        }

        if (!_bannerStateInitialized || !_lastBannerVisible)
        {
            _titlePanel.Visible = true;
            _lastBannerVisible = true;
        }

        if (!string.Equals(_lastTitleText, text, StringComparison.Ordinal))
        {
            _lastTitleText = text;
            _titleLabel.Text = text;
        }

        float t = state.CanonicalTimeSec;
        Color accent = state.TitleAccentColor.A > 0.01f ? state.TitleAccentColor : ImaginationDeathVfxAssets.PearlIvory;
        Color outlineBase = state.TitleOutlineColor.A > 0.01f ? state.TitleOutlineColor : new Color(0.03f, 0.04f, 0.09f, 0.94f);
        float pulse = ImaginationDeathVfxAssets.Clamp01(state.BeatPulse);

        // Smooth climax envelope across t = 3.00s (Act III -> Act IV) eliminating all single-frame snaps
        float climaxGlow = state.ActIndex == 3
            ? ImaginationDeathVfxAssets.Clamp01(state.ClimaxConverge01)
            : (state.ActIndex == 4 ? 1f - ImaginationDeathVfxAssets.SmoothStep(3.00f, 3.46f, t) : 0f);
        float dawnWarmth = state.ActIndex == 4
            ? ImaginationDeathVfxAssets.SmoothStep(3.02f, 3.46f, t)
            : 0f;

        // Frameless floating typography across all 4 acts — strong crisp outline + soft drop shadow
        // ensures effortless legibility over both bright Xuan-paper (inkwash) and dark Starry Night/ASCII
        float textPearlMix = MathF.Max(climaxGlow * 0.45f, dawnWarmth * 0.36f);
        Color textCol = state.ActIndex == 2
            ? accent.Lerp(Colors.White, pulse * 0.36f)
            : accent.Lerp(ImaginationDeathVfxAssets.PearlIvory, textPearlMix);

        Color warmDarkOutline = new(0.11f, 0.07f, 0.04f, 0.97f);
        Color outline = outlineBase.Lerp(warmDarkOutline, dawnWarmth * 0.72f);
        outline.A = MathF.Max(outline.A, 0.96f);
        Color fontShadowCol = new Color(0.0f, 0.0f, 0.02f, 0.78f).Lerp(new Color(0.14f, 0.08f, 0.03f, 0.76f), dawnWarmth);
        const int outlineSize = 7;

        if (!_bannerStateInitialized || ColorChanged(_lastTextCol, textCol))
        {
            _lastTextCol = textCol;
            _titleLabel.AddThemeColorOverride(ThemeFontColor, textCol);
        }
        if (!_bannerStateInitialized || ColorChanged(_lastOutlineCol, outline))
        {
            _lastOutlineCol = outline;
            _titleLabel.AddThemeColorOverride(ThemeFontOutlineColor, outline);
        }
        if (!_bannerStateInitialized || ColorChanged(_lastFontShadowCol, fontShadowCol))
        {
            _lastFontShadowCol = fontShadowCol;
            _titleLabel.AddThemeColorOverride(ThemeFontShadowColor, fontShadowCol);
        }
        if (_lastOutlineSize != outlineSize)
        {
            _lastOutlineSize = outlineSize;
            _titleLabel.AddThemeConstantOverride(ThemeOutlineSize, outlineSize);
        }

        ResolveBannerDimensions(text, state.TitleLockFromText, state.TitleLockToText, out float bannerW, out float bannerH);

        Vector2 anchorGlobal = state.TitleAnchorGlobal != Vector2.Zero ? state.TitleAnchorGlobal : _initialTitleAnchorGlobal;
        Vector2 localAnchor = GlobalToLocalSafe(anchorGlobal);

        // Subtle deterministic horizontal snap micro-jitter only during sharp Act II flashback cuts
        float jitterX = 0f;
        if (state.ActIndex == 2 && pulse > 0.32f)
        {
            int tick = (int)MathF.Floor(t * 28f);
            jitterX = MathF.Sin(tick * 17.31f) * 1.8f * ((pulse - 0.32f) / 0.68f);
        }

        localAnchor.X += jitterX;
        localAnchor.Y -= state.TitleLiftPx;
        PositionTitleBanner(localAnchor, bannerW, bannerH);

        float pulseScale = state.ActIndex == 2 ? pulse * 0.036f : 0f;
        float scaleBoost = 1f + pulseScale + climaxGlow * 0.045f;
        if (!float.IsFinite(_lastPanelScale) || MathF.Abs(scaleBoost - _lastPanelScale) > 0.0005f)
        {
            _lastPanelScale = scaleBoost;
            _titlePanel.Scale = new Vector2(scaleBoost, scaleBoost);
        }

        if (!float.IsFinite(_lastPanelAlpha) || MathF.Abs(alpha - _lastPanelAlpha) > 0.002f)
        {
            _lastPanelAlpha = alpha;
            _titlePanel.Modulate = new Color(1f, 1f, 1f, alpha);
        }

        _bannerStateInitialized = true;
    }

    private void PositionTitleBanner(Vector2 centerLocal, float width, float height)
    {
        if (_titlePanel == null)
            return;

        if (MathF.Abs(width - _lastBannerW) > 0.25f || MathF.Abs(height - _lastBannerH) > 0.25f)
        {
            _lastBannerW = width;
            _lastBannerH = height;
            var sz = new Vector2(width, height);
            _titlePanel.CustomMinimumSize = sz;
            _titlePanel.Size = sz;
            _titlePanel.PivotOffset = new Vector2(width * 0.5f, height * 0.5f);
        }

        var pos = new Vector2(centerLocal.X - _lastBannerW * 0.5f, centerLocal.Y - _lastBannerH * 0.5f);
        if (!float.IsFinite(_lastPanelPos.X) ||
            MathF.Abs(pos.X - _lastPanelPos.X) > 0.05f ||
            MathF.Abs(pos.Y - _lastPanelPos.Y) > 0.05f)
        {
            _lastPanelPos = pos;
            _titlePanel.Position = pos;
        }
    }

    private Vector2 GlobalToLocalSafe(Vector2 globalPos)
    {
        if (IsInsideTree())
            return ToLocal(globalPos);
        return globalPos - Position;
    }

    private Rect2 ComputeVisibleViewportRectLocal()
    {
        if (!IsInsideTree())
            return new Rect2(0f, 0f, 1920f, 1080f);

        Rect2 vp = GetViewportRect();
        if (vp.Size.X <= 1f || vp.Size.Y <= 1f)
            return new Rect2(0f, 0f, 1920f, 1080f);

        Transform2D canvasXform = GetCanvasTransform();
        Transform2D globalXform = GetGlobalTransform();
        if (_hasCachedViewportRect &&
            vp == _cachedVpRect &&
            TransformEquals(in canvasXform, in _cachedCanvasTransform) &&
            TransformEquals(in globalXform, in _cachedGlobalTransform))
        {
            return _cachedViewportRectLocal;
        }

        Transform2D invCanvas = canvasXform.AffineInverse();
        Vector2 p0 = ToLocal(invCanvas * vp.Position);
        Vector2 p1 = ToLocal(invCanvas * new Vector2(vp.End.X, vp.Position.Y));
        Vector2 p2 = ToLocal(invCanvas * vp.End);
        Vector2 p3 = ToLocal(invCanvas * new Vector2(vp.Position.X, vp.End.Y));

        float minX = MathF.Min(MathF.Min(p0.X, p1.X), MathF.Min(p2.X, p3.X));
        float minY = MathF.Min(MathF.Min(p0.Y, p1.Y), MathF.Min(p2.Y, p3.Y));
        float maxX = MathF.Max(MathF.Max(p0.X, p1.X), MathF.Max(p2.X, p3.X));
        float maxY = MathF.Max(MathF.Max(p0.Y, p1.Y), MathF.Max(p2.Y, p3.Y));

        _hasCachedViewportRect = true;
        _cachedVpRect = vp;
        _cachedCanvasTransform = canvasXform;
        _cachedGlobalTransform = globalXform;
        _cachedViewportRectLocal = new Rect2(minX, minY, maxX - minX, maxY - minY);
        return _cachedViewportRectLocal;
    }

    public override void _Draw()
    {
        if (!_hasState)
        {
            LastDrawIcalls = 0;
            return;
        }

        _scratch.BeginFrame(this, includeVignette: true);
        float t = _state.CanonicalTimeSec;
        Vector2 whaleGlobal = _state.WhaleCenterGlobal != Vector2.Zero ? _state.WhaleCenterGlobal : _initialWhaleCenterGlobal;
        Vector2 whaleLocal = GlobalToLocalSafe(whaleGlobal);
        float heroSafeMaxXGlobal = _state.HeroSafeMaxXGlobal > 1f ? _state.HeroSafeMaxXGlobal : 700f;
        float heroSafeMaxXLocal = GlobalToLocalSafe(new Vector2(heroSafeMaxXGlobal, whaleGlobal.Y)).X;

        // 1. Soft cinematic corner/edge vignette (single source of truth from state.VignetteAlpha, capped <= 0.36)
        float vigAlpha = Mathf.Clamp(_state.VignetteAlpha, 0f, 0.36f);
        if (vigAlpha > 0.002f)
        {
            Rect2 screenLocal = ComputeVisibleViewportRectLocal();
            DrawTextureRect(
                _scratch.VignetteTex,
                screenLocal,
                false,
                new Color(0.014f, 0.018f, 0.045f, vigAlpha));
            _scratch.RecordIcall();
        }

        // 2. Act I lethal impact signature (beatIndex == 0) + Act II per-form signature radial bursts
        DrawBeatBursts(whaleLocal, t);

        // 3. Act III convergence spark streams + delicate 4-point cross-flare + horizontal anamorphic star-glint
        if (t >= 2.50f && t <= 3.06f)
            DrawActThreeConvergence(whaleLocal, t, heroSafeMaxXLocal);

        // 4. Act IV serene awakening expanding wave ring (t >= 2.98s, ellipse-matched & 4P HP-bar safe)
        if (t >= 2.98f && t <= 4.18f)
            DrawActFourAwakeningWaveRing(whaleLocal, t, heroSafeMaxXLocal);

        // 5. Act IV · 68 typed 8-form keepsake embers ("大梦初醒", t in [2.92, 4.38s])
        if (t >= 2.92f && t <= 4.40f)
            DrawActFourKeepsakeEmbers(whaleLocal, t);

        // 6. Ocular-safe soft radial beat pulse flash centered on whale (NEVER full-screen flat white!)
        float flash = Mathf.Clamp(_state.FlashAlpha, 0f, 0.22f);
        if (flash > 0.002f)
        {
            Color tint = (_state.ActiveCrestColor.A > 0.01f ? _state.ActiveCrestColor : ImaginationDeathVfxAssets.WarmGold)
                .Lerp(ImaginationDeathVfxAssets.PearlIvory, 0.68f);
            // Secondary subtle wide atmosphere wash (strictly <= 0.08 edge alpha)
            _scratch.DrawSoftGlow(this, whaleLocal, 1120f, 760f,
                ImaginationDeathVfxAssets.WithAlpha(tint, MathF.Min(0.08f, flash * 0.36f)));
            // Primary soft radial pulse centered over spine_chest (strictly <= 0.22 peak)
            _scratch.DrawSoftGlow(this, whaleLocal, 620f, 440f,
                ImaginationDeathVfxAssets.WithAlpha(tint, flash));
        }

        LastDrawIcalls = _scratch.FrameIcalls;
    }

    private void DrawActOneImpactSignature(Vector2 whaleLocal, in BeatBurstRecord rec, float age)
    {
        const float impactLifetime = 0.34f;
        if (age < 0f || age > impactLifetime)
            return;

        float u = age / impactLifetime;
        float fadeIn = 0.58f + 0.42f * ImaginationDeathVfxAssets.SmoothStep(0f, 0.032f, age);
        float fadeOut = 1f - ImaginationDeathVfxAssets.SmoothStep(0.16f, impactLifetime, age);
        float env = fadeIn * fadeOut;
        if (env <= 0.004f)
            return;

        // Crisp contract-then-release optical envelope matching lethal hitstop snap
        float radius;
        float twist;
        if (u <= 0.38f)
        {
            float cu = u / 0.38f;
            float snapIn = 1f - (1f - cu) * (1f - cu);
            radius = Mathf.Lerp(292f, 138f, snapIn);
            twist = Mathf.Lerp(-0.24f, 0.08f, snapIn);
        }
        else
        {
            float ru = (u - 0.38f) / 0.62f;
            float releaseOut = 1f - (1f - ru) * (1f - ru);
            radius = Mathf.Lerp(138f, 256f, releaseOut);
            twist = Mathf.Lerp(0.08f, 0.34f, releaseOut);
        }

        const float ax = 1.16f;
        const float ay = 0.86f;
        Color crest = rec.Crest.A > 0.01f ? rec.Crest : ImaginationDeathVfxAssets.EightFormHues[rec.StyleIndex];
        Color glow = rec.Glow.A > 0.01f ? rec.Glow : crest;

        _scratch.DrawSoftRing(this, whaleLocal, radius * ax, radius * ay,
            ImaginationDeathVfxAssets.WithAlpha(glow, env * 0.36f));

        if (rec.StyleIndex == ImaginationDeathVfxAssets.StyleRealism)
        {
            // Snapping 6-blade hexagonal SLR camera aperture ring contracting then releasing
            Color rimWhite = ImaginationDeathVfxAssets.WithAlpha(Colors.White, env * 0.82f);
            Color bladeSilver = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.EightFormHues[7], env * 0.66f);
            Color innerSlate = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.RealismSlate, env * 0.52f);

            _scratch.DrawPolygonOutline(this, whaleLocal, radius * ax, radius * ay, 6, twist, rimWhite, 2.6f);
            _scratch.DrawPolygonOutline(this, whaleLocal, radius * 0.78f * ax, radius * 0.78f * ay, 6, twist + 0.14f, bladeSilver, 1.5f);
            _scratch.DrawPolygonOutline(this, whaleLocal, radius * 0.58f * ax, radius * 0.58f * ay, 6, twist + 0.28f, innerSlate, 1.1f);

            _scratch.BeginMultiline(out Vector2[] mPts, out _);
            for (int k = 0; k < 6; k++)
            {
                float ka = twist + k * (ImaginationDeathVfxAssets.Tau / 6f);
                mPts[k * 2] = new Vector2(whaleLocal.X + MathF.Cos(ka) * radius * ax, whaleLocal.Y + MathF.Sin(ka) * radius * ay);
                mPts[k * 2 + 1] = new Vector2(whaleLocal.X + MathF.Cos(ka + 0.54f) * radius * 0.58f * ax, whaleLocal.Y + MathF.Sin(ka + 0.54f) * radius * 0.58f * ay);
            }
            _scratch.FlushMultiline(this, 6, bladeSilver, 1.45f, true);

            // 8 subtle cool silver mist beads drifting cleanly off the aperture rim
            float driftEase = 1f - (1f - u) * (1f - u);
            for (int m = 0; m < 8; m++)
            {
                int seed = 701 + m * 41;
                float hA = ImaginationDeathVfxAssets.Hash01(seed + 1);
                float hR = ImaginationDeathVfxAssets.Hash01(seed + 2);
                float hS = ImaginationDeathVfxAssets.Hash01(seed + 3);
                float ang = (m / 8f) * ImaginationDeathVfxAssets.Tau + (hA - 0.5f) * 0.34f + 0.22f;
                float beadR = Mathf.Lerp(118f, 240f + hR * 68f, driftEase);
                Vector2 bp = new(
                    whaleLocal.X + MathF.Cos(ang) * beadR * ax,
                    whaleLocal.Y + MathF.Sin(ang) * beadR * ay + 18f * u * u);
                float br = Mathf.Lerp(2.1f, 3.8f, hS) * (0.75f + 0.25f * MathF.Sin(u * MathF.PI));
                _scratch.DrawSoftGlow(this, bp, br * 3.4f, br * 3.4f,
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.RealismSlate, env * 0.26f));
                DrawCircle(bp, br, ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.EightFormHues[7], env * 0.78f));
                DrawCircle(bp + new Vector2(-br * 0.25f, -br * 0.25f), MathF.Max(0.8f, br * 0.38f),
                    ImaginationDeathVfxAssets.WithAlpha(Colors.White, env * 0.88f));
                _scratch.RecordIcall(2);
            }
            return;
        }

        // Tasteful matching impact signature ring for any other lethal form
        if (rec.StyleIndex == ImaginationDeathVfxAssets.StylePicasso)
        {
            _scratch.DrawPolygonOutline(this, whaleLocal, radius * ax, radius * ay, 9, twist,
                ImaginationDeathVfxAssets.WithAlpha(crest, env * 0.82f), 2.3f, 0.14f, 19);
            _scratch.DrawPolygonOutline(this, whaleLocal, radius * 0.78f * ax, radius * 0.78f * ay, 9, -twist + 0.24f,
                ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, env * 0.54f), 1.4f, 0.12f, 53);
        }
        else if (rec.StyleIndex == ImaginationDeathVfxAssets.StyleAscii)
        {
            const int segs = 16;
            float step = ImaginationDeathVfxAssets.Tau / segs;
            float steppedRot = MathF.Floor(u * 6f) * 0.10f;
            _scratch.BeginMultiline(out Vector2[] mPts, out _);
            for (int s = 0; s < segs; s++)
            {
                float a0 = s * step + steppedRot;
                float a1 = a0 + step * 0.56f;
                mPts[s * 2] = new Vector2(whaleLocal.X + MathF.Cos(a0) * radius * ax, whaleLocal.Y + MathF.Sin(a0) * radius * ay);
                mPts[s * 2 + 1] = new Vector2(whaleLocal.X + MathF.Cos(a1) * radius * ax, whaleLocal.Y + MathF.Sin(a1) * radius * ay);
            }
            _scratch.FlushMultiline(this, segs, ImaginationDeathVfxAssets.WithAlpha(crest, env * 0.84f), 2.1f, false);
        }
        else
        {
            _scratch.DrawEllipseArc(this, whaleLocal, radius * ax, radius * ay, 0f, ImaginationDeathVfxAssets.Tau, 44,
                ImaginationDeathVfxAssets.WithAlpha(crest.Lerp(ImaginationDeathVfxAssets.PearlIvory, 0.35f), env * 0.78f), 2.1f, true);
            _scratch.DrawEllipseArc(this, whaleLocal, radius * 0.80f * ax, radius * 0.80f * ay, twist, twist + 4.45f, 32,
                ImaginationDeathVfxAssets.WithAlpha(glow, env * 0.52f), 1.3f, true);
        }

        // 6 understated signature motifs echoing the lethal form cleanly
        float motifEase = 1f - (1f - u) * (1f - u);
        for (int m = 0; m < 6; m++)
        {
            int seed = 313 + rec.StyleIndex * 59 + m * 29;
            float hA = ImaginationDeathVfxAssets.Hash01(seed + 1);
            float hR = ImaginationDeathVfxAssets.Hash01(seed + 2);
            float ang = (m / 6f) * ImaginationDeathVfxAssets.Tau + (hA - 0.5f) * 0.36f;
            float mr = Mathf.Lerp(122f, 232f + hR * 52f, motifEase);
            Vector2 pos = new(whaleLocal.X + MathF.Cos(ang) * mr * ax, whaleLocal.Y + MathF.Sin(ang) * mr * ay);
            _scratch.DrawFormMotif(this, rec.StyleIndex, m, pos, Mathf.Lerp(5.8f, 8.8f, hR), ang + twist, env * 0.68f, crest);
        }
    }

    private void DrawBeatBursts(Vector2 whaleLocal, float t)
    {
        for (int b = 0; b < MaxBeatRecords; b++)
        {
            ref readonly BeatBurstRecord rec = ref _beatBursts[b];
            if (!rec.Active)
                continue;

            float age = t - rec.TriggerTimeSec;
            if (age < 0f)
                continue;

            if (rec.BeatIndex == 0)
            {
                DrawActOneImpactSignature(whaleLocal, in rec, age);
                continue;
            }

            if (age > BurstLifetimeSec)
                continue;

            float u = age / BurstLifetimeSec;
            float dragU = 1f - MathF.Pow(1f - u, 2.35f);
            float fadeIn = ImaginationDeathVfxAssets.SmoothStep(0f, 0.055f, age);
            float fadeOut = 1f - ImaginationDeathVfxAssets.SmoothStep(0.28f, BurstLifetimeSec, age);
            float env = fadeIn * fadeOut;
            if (env <= 0.002f)
                continue;

            Color crest = rec.Crest.A > 0.01f ? rec.Crest : ImaginationDeathVfxAssets.EightFormHues[rec.StyleIndex];
            Color glow = rec.Glow.A > 0.01f ? rec.Glow : crest;

            // Delicate form-styled echo ring + soft feathered cut bloom
            float ringR = Mathf.Lerp(96f, 342f, dragU);
            float ringA = (1f - u) * (1f - u) * 0.48f;
            if (ringA > 0.004f)
            {
                _scratch.DrawSoftRing(this, whaleLocal, ringR * 1.10f, ringR * 0.86f,
                    ImaginationDeathVfxAssets.WithAlpha(glow, ringA * 0.32f));
                if (rec.StyleIndex == ImaginationDeathVfxAssets.StyleRealism)
                {
                    // Crisp 6-blade hexagonal SLR camera aperture iris outline flash!
                    float irisEnv = 1f - ImaginationDeathVfxAssets.SmoothStep(0.04f, 0.36f, age);
                    if (irisEnv > 0.004f)
                    {
                        float irisR = Mathf.Lerp(110f, 295f, 1f - (1f - irisEnv) * (1f - irisEnv));
                        float irisRot = -0.18f + age * 1.15f;
                        Color irisCol = ImaginationDeathVfxAssets.WithAlpha(Colors.White, irisEnv * 0.68f);
                        Color bladeCol = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.EightFormHues[7], irisEnv * 0.52f);
                        _scratch.DrawPolygonOutline(this, whaleLocal, irisR * 1.12f, irisR * 0.90f, 6, irisRot, irisCol, 2.4f);
                        _scratch.DrawPolygonOutline(this, whaleLocal, irisR * 0.86f, irisR * 0.70f, 6, irisRot + 0.16f, bladeCol, 1.4f);
                        _scratch.BeginMultiline(out Vector2[] mPts, out _);
                        for (int k = 0; k < 6; k++)
                        {
                            float ka = irisRot + k * (ImaginationDeathVfxAssets.Tau / 6f);
                            mPts[k * 2] = new Vector2(whaleLocal.X + MathF.Cos(ka) * irisR * 1.12f, whaleLocal.Y + MathF.Sin(ka) * irisR * 0.90f);
                            mPts[k * 2 + 1] = new Vector2(whaleLocal.X + MathF.Cos(ka + 0.52f) * irisR * 0.68f, whaleLocal.Y + MathF.Sin(ka + 0.52f) * irisR * 0.56f);
                        }
                        _scratch.FlushMultiline(this, 6, bladeCol, 1.3f, true);
                    }
                }
                else if (rec.StyleIndex == ImaginationDeathVfxAssets.StylePicasso)
                {
                    _scratch.DrawPolygonOutline(this, whaleLocal, ringR * 1.12f, ringR * 0.84f, 9, rec.BeatIndex * 0.4f + u * 0.35f,
                        ImaginationDeathVfxAssets.WithAlpha(crest, ringA * 0.72f), 1.9f, 0.12f, rec.BeatIndex * 19);
                }
                else if (rec.StyleIndex == ImaginationDeathVfxAssets.StyleAscii)
                {
                    const int segs = 16;
                    float step = ImaginationDeathVfxAssets.Tau / segs;
                    float stepOff = MathF.Floor(u * 8f) * 0.08f;
                    _scratch.BeginMultiline(out Vector2[] mPts, out _);
                    for (int s = 0; s < segs; s++)
                    {
                        float a0 = s * step + stepOff;
                        float a1 = a0 + step * 0.52f;
                        mPts[s * 2] = new Vector2(whaleLocal.X + MathF.Cos(a0) * ringR * 1.12f, whaleLocal.Y + MathF.Sin(a0) * ringR * 0.84f);
                        mPts[s * 2 + 1] = new Vector2(whaleLocal.X + MathF.Cos(a1) * ringR * 1.12f, whaleLocal.Y + MathF.Sin(a1) * ringR * 0.84f);
                    }
                    _scratch.FlushMultiline(this, segs, ImaginationDeathVfxAssets.WithAlpha(crest, ringA * 0.78f), 1.8f, false);
                }
                else
                {
                    // Ellipse-matched echo hairline (1.10, 0.86) matching DrawSoftRing above
                    _scratch.DrawEllipseArc(this, whaleLocal, ringR * 1.10f, ringR * 0.86f, 0f, ImaginationDeathVfxAssets.Tau, 40,
                        ImaginationDeathVfxAssets.WithAlpha(crest, ringA * 0.62f), 1.5f, true);
                }
            }

            // 14 typed signature motifs radiating ballistically from the whale's ellipse
            int baseSeed = rec.BeatIndex * 997 + rec.StyleIndex * 131 + 17;
            for (int m = 0; m < BurstMotifsPerBeat; m++)
            {
                int seed = baseSeed + m * 37;
                float hAng = ImaginationDeathVfxAssets.Hash01(seed + 1);
                float hDist = ImaginationDeathVfxAssets.Hash01(seed + 2);
                float hSize = ImaginationDeathVfxAssets.Hash01(seed + 3);
                float hSpin = ImaginationDeathVfxAssets.Hash01(seed + 4);
                float hLift = ImaginationDeathVfxAssets.Hash01(seed + 5);

                float ang = ((m + (hAng - 0.5f) * 0.68f) / BurstMotifsPerBeat) * ImaginationDeathVfxAssets.Tau + rec.BeatIndex * 0.37f;
                float ca = MathF.Cos(ang);
                float sa = MathF.Sin(ang);

                float spawnX = ca * (102f + hDist * 38f);
                float spawnY = sa * (60f + hDist * 26f);
                float travel = Mathf.Lerp(165f, 345f, hDist) * dragU;
                float gravityOrLift = rec.StyleIndex == ImaginationDeathVfxAssets.StyleAero
                    ? -48f * u * u
                    : (rec.StyleIndex == ImaginationDeathVfxAssets.StyleRealism ? 56f * u * u : (hLift - 0.55f) * 32f * u * u);

                Vector2 pos = new(
                    whaleLocal.X + spawnX + ca * travel * 1.14f,
                    whaleLocal.Y + spawnY + sa * travel * 0.86f + gravityOrLift);

                float baseSize = Mathf.Lerp(6.8f, 13.8f, hSize) * (0.72f + 0.34f * MathF.Sin(u * MathF.PI));
                float rot = rec.StyleIndex == ImaginationDeathVfxAssets.StyleInkWash
                    ? ang
                    : (hAng * ImaginationDeathVfxAssets.Tau + (hSpin - 0.5f) * 7.2f * age);

                float motifAlpha = env * (0.76f + 0.24f * hSize);
                _scratch.DrawFormMotif(this, rec.StyleIndex, m + rec.BeatIndex, pos, baseSize, rot, motifAlpha, crest);
            }
        }
    }

    private void DrawActThreeConvergence(Vector2 whaleLocal, float t, float heroSafeMaxXLocal)
    {
        // 24 fine 8-hue light streaks pulled inward from screen mid-field into spine_chest (2.52..2.88s)
        // Batched into 1 CanvasItemAddTriangleArray icall + spark head glows, safely attenuated left of heroes/4P HP bars.
        float streamU = (t - 2.52f) / 0.36f;
        if (streamU >= 0f && streamU <= 1.18f)
        {
            float safeMinX = heroSafeMaxXLocal - 180f;
            float safeMaxX = heroSafeMaxXLocal + 60f;

            _scratch.BeginRibbonBatch();
            for (int i = 0; i < ConvergenceStreakCount; i++)
            {
                ref readonly ConvergenceStreak s = ref SharedConvergenceStreaks[i];
                float local = (streamU - s.Delay01) / s.Duration01;
                if (local <= 0f || local >= 1f)
                    continue;

                float tailLocal = MathF.Max(0f, local - s.TailFraction);
                float headR = Mathf.Lerp(s.StartRadius, 14f, local * local * (0.35f + 0.65f * local));
                float tailR = Mathf.Lerp(s.StartRadius, 14f, tailLocal * tailLocal * (0.35f + 0.65f * tailLocal));
                float headAng = s.StartAngle + s.CurlRad * local * local;
                float tailAng = s.StartAngle + s.CurlRad * tailLocal * tailLocal;

                Vector2 head = new(whaleLocal.X + MathF.Cos(headAng) * headR * 1.18f, whaleLocal.Y + MathF.Sin(headAng) * headR * 0.78f);
                Vector2 tail = new(whaleLocal.X + MathF.Cos(tailAng) * tailR * 1.18f, whaleLocal.Y + MathF.Sin(tailAng) * tailR * 0.78f);
                Vector2 mid = (head + tail) * 0.5f;

                float baseFade = ImaginationDeathVfxAssets.SmoothStep(0f, 0.16f, local) * (1f - ImaginationDeathVfxAssets.SmoothStep(0.84f, 1f, local));
                float midSafe = ImaginationDeathVfxAssets.SmoothStep(safeMinX, safeMaxX, mid.X);
                if (baseFade * midSafe <= 0.004f)
                    continue;

                float tailSafe = MathF.Min(midSafe, ImaginationDeathVfxAssets.SmoothStep(safeMinX, safeMaxX, tail.X));
                float headSafe = MathF.Min(midSafe, ImaginationDeathVfxAssets.SmoothStep(safeMinX, safeMaxX, head.X));
                float fadeTail = baseFade * tailSafe;
                float fadeMid = baseFade * midSafe;
                float fadeHead = baseFade * headSafe;

                Color hue = ImaginationDeathVfxAssets.EightFormHues[s.StyleIndex];
                Color tipCol = hue.Lerp(ImaginationDeathVfxAssets.PearlIvory, 0.68f);

                // Outer soft spectral trail (faded to 0 at tail)
                _scratch.DrawTaperedSegment(
                    this,
                    tail,
                    head,
                    s.Width * 0.85f,
                    s.Width * 1.30f,
                    ImaginationDeathVfxAssets.WithAlpha(hue, 0.10f * fadeTail),
                    ImaginationDeathVfxAssets.WithAlpha(hue, 0.34f * fadeHead));
                // Crisp luminous inner tail & head segments
                float innerHw = MathF.Max(0.85f, s.Width * 0.52f);
                _scratch.DrawTaperedSegment(
                    this,
                    tail,
                    mid,
                    innerHw * 0.45f,
                    innerHw * 0.78f,
                    ImaginationDeathVfxAssets.WithAlpha(hue, 0.14f * fadeTail),
                    ImaginationDeathVfxAssets.WithAlpha(hue, 0.56f * fadeMid));
                _scratch.DrawTaperedSegment(
                    this,
                    mid,
                    head,
                    innerHw * 0.78f,
                    innerHw,
                    ImaginationDeathVfxAssets.WithAlpha(hue.Lerp(tipCol, 0.5f), 0.68f * fadeMid),
                    ImaginationDeathVfxAssets.WithAlpha(tipCol, 0.88f * fadeHead));
            }
            _scratch.FlushRibbonBatch(this);

            // Tiny glowing spark heads
            for (int i = 0; i < ConvergenceStreakCount; i++)
            {
                ref readonly ConvergenceStreak s = ref SharedConvergenceStreaks[i];
                float local = (streamU - s.Delay01) / s.Duration01;
                if (local <= 0f || local >= 1f)
                    continue;

                float tailLocal = MathF.Max(0f, local - s.TailFraction);
                float headR = Mathf.Lerp(s.StartRadius, 14f, local * local * (0.35f + 0.65f * local));
                float tailR = Mathf.Lerp(s.StartRadius, 14f, tailLocal * tailLocal * (0.35f + 0.65f * tailLocal));
                float headAng = s.StartAngle + s.CurlRad * local * local;
                float tailAng = s.StartAngle + s.CurlRad * tailLocal * tailLocal;

                Vector2 head = new(whaleLocal.X + MathF.Cos(headAng) * headR * 1.18f, whaleLocal.Y + MathF.Sin(headAng) * headR * 0.78f);
                float midX = 0.5f * (head.X + whaleLocal.X + MathF.Cos(tailAng) * tailR * 1.18f);
                float baseFade = ImaginationDeathVfxAssets.SmoothStep(0f, 0.16f, local) * (1f - ImaginationDeathVfxAssets.SmoothStep(0.84f, 1f, local));
                float safe = MathF.Min(
                    ImaginationDeathVfxAssets.SmoothStep(safeMinX, safeMaxX, midX),
                    ImaginationDeathVfxAssets.SmoothStep(safeMinX, safeMaxX, head.X));
                float sparkAlpha = 0.55f * baseFade * safe;
                if (sparkAlpha <= 0.004f)
                    continue;

                Color tipCol = ImaginationDeathVfxAssets.EightFormHues[s.StyleIndex].Lerp(ImaginationDeathVfxAssets.PearlIvory, 0.68f);
                _scratch.DrawSoftGlow(this, head, s.Width * 4.2f, s.Width * 4.2f,
                    ImaginationDeathVfxAssets.WithAlpha(tipCol, sparkAlpha));
            }
        }

        // Modest, tasteful 4-point pearl-gold star cross-flare + restrained horizontal anamorphic star-glint
        float flareDist = MathF.Abs(t - 2.86f);
        bool hasCrossFlare = flareDist < 0.17f;
        bool hasAnamorphicGlint = t >= 2.66f && t <= 3.02f;

        if (hasCrossFlare)
        {
            float f = 1f - flareDist / 0.17f;
            float env = f * f * (3f - 2f * f);
            float scale = 0.76f + 0.34f * env;

            _scratch.DrawSoftGlow(this, whaleLocal, 128f * scale, 102f * scale,
                ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.WarmGold, 0.34f * env));
            _scratch.DrawStarFlare(this, whaleLocal, 178f * scale, 118f * scale,
                ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, 0.62f * env));
        }

        if (hasCrossFlare || hasAnamorphicGlint)
        {
            _scratch.BeginRibbonBatch();

            if (hasAnamorphicGlint)
            {
                // Peaking at t = 2.86s across [2.66, 3.02s]: ±235px, core half-height 3.2px, peak alpha 0.50
                float glintU = t <= 2.86f
                    ? (t - 2.66f) / 0.20f
                    : (3.02f - t) / 0.16f;
                glintU = ImaginationDeathVfxAssets.Clamp01(glintU);
                float glintEnv = glintU * glintU * (3f - 2f * glintU);
                float halfLen = 235f * (0.76f + 0.24f * glintEnv);
                float coreHalfH = 3.2f * (0.80f + 0.20f * glintEnv);
                float peakA = 0.50f * glintEnv;

                // Soft outer warm-gold anamorphic halo
                _scratch.AppendOpticalGlintBand(
                    this,
                    whaleLocal,
                    halfLen * 1.04f,
                    coreHalfH * 2.15f,
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.WarmGold, peakA * 0.24f),
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.WarmGold, peakA * 0.08f));
                // Whisper of chromatic cyan (upper-left) & rose (lower-right) optical edge tint
                Color cyanTint = new(0.56f, 0.92f, 1.00f, 1.0f);
                Color roseTint = new(1.00f, 0.66f, 0.78f, 1.0f);
                _scratch.AppendOpticalGlintBand(
                    this,
                    whaleLocal + new Vector2(-12f, -0.85f),
                    halfLen * 0.96f,
                    coreHalfH * 1.15f,
                    ImaginationDeathVfxAssets.WithAlpha(cyanTint, peakA * 0.18f),
                    ImaginationDeathVfxAssets.WithAlpha(cyanTint, peakA * 0.09f));
                _scratch.AppendOpticalGlintBand(
                    this,
                    whaleLocal + new Vector2(12f, 0.85f),
                    halfLen * 0.96f,
                    coreHalfH * 1.15f,
                    ImaginationDeathVfxAssets.WithAlpha(roseTint, peakA * 0.18f),
                    ImaginationDeathVfxAssets.WithAlpha(roseTint, peakA * 0.09f));
                // Warm pearl-gold horizontal core needle (center half-height 3.2px, peak alpha 0.50)
                _scratch.AppendOpticalGlintBand(
                    this,
                    whaleLocal,
                    halfLen,
                    coreHalfH,
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, peakA),
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.WarmGold, peakA * 0.42f));
            }

            if (hasCrossFlare)
            {
                float f = 1f - flareDist / 0.17f;
                float env = f * f * (3f - 2f * f);
                float scale = 0.76f + 0.34f * env;

                // Razor-delicate crossed pearl-gold diamond needles
                _scratch.DrawDiamond(this, whaleLocal, 166f * scale, 4.6f * scale, 0f,
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, 0.58f * env), Colors.Transparent);
                _scratch.DrawDiamond(this, whaleLocal, 106f * scale, 3.8f * scale, MathF.PI * 0.5f,
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.WarmGold, 0.54f * env), Colors.Transparent);
                _scratch.DrawDiamond(this, whaleLocal, 62f * scale, 2.2f * scale, MathF.PI * 0.25f,
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, 0.34f * env), Colors.Transparent);
                _scratch.DrawDiamond(this, whaleLocal, 62f * scale, 2.2f * scale, -MathF.PI * 0.25f,
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, 0.34f * env), Colors.Transparent);
            }

            _scratch.FlushRibbonBatch(this);
        }
    }

    private void DrawActFourAwakeningWaveRing(Vector2 whaleLocal, float t, float heroSafeMaxXLocal)
    {
        float u = ImaginationDeathVfxAssets.Clamp01((t - 2.98f) / 1.16f);
        if (u <= 0f || u >= 1f)
            return;

        float ease = 1f - MathF.Pow(1f - u, 3.1f);
        float radius = Mathf.Lerp(40f, 980f, ease);
        float env = ImaginationDeathVfxAssets.SmoothStep(0f, 0.05f, u) * MathF.Pow(1f - u, 1.75f);
        if (env <= 0.002f)
            return;

        const float ax = 1.08f;
        const float ay = 0.94f;
        float hpBarY = whaleLocal.Y + 140f;

        // Soft warm champagne-gold atmospheric band
        _scratch.DrawSoftRing(this, whaleLocal, radius * ax, radius * ay,
            ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.WarmGold, 0.24f * env));

        // Subtle 8-hue rainbow-iridescent hair-thin wave ring (48 segments -> 1 DrawPolylineColors, closed loop!)
        const int segs = 48;
        float step = ImaginationDeathVfxAssets.Tau / segs;
        float phaseOff = t * 0.22f;
        Vector2[] pts = _scratch.WaveRingPts;
        Color[] cols = _scratch.WaveRingCols;
        for (int i = 0; i < segs; i++)
        {
            float a = i * step;
            Vector2 pt = new(whaleLocal.X + MathF.Cos(a) * radius * ax, whaleLocal.Y + MathF.Sin(a) * radius * ay);
            float inLeftX = 1f - ImaginationDeathVfxAssets.SmoothStep(heroSafeMaxXLocal - 40f, heroSafeMaxXLocal + 60f, pt.X);
            float inLowY = ImaginationDeathVfxAssets.SmoothStep(hpBarY - 36f, hpBarY + 28f, pt.Y);
            float hpHygiene = Mathf.Lerp(1.0f, 0.35f, inLeftX * inLowY);
            Color spec = ImaginationDeathVfxAssets.SampleEightHue(i / (float)segs + phaseOff)
                .Lerp(ImaginationDeathVfxAssets.WarmGold, 0.42f);
            pts[i] = pt;
            cols[i] = ImaginationDeathVfxAssets.WithAlpha(spec, 0.42f * env * hpHygiene);
        }
        pts[segs] = pts[0];
        cols[segs] = cols[0];
        DrawPolylineColors(pts, cols, 1.6f, true);
        _scratch.RecordIcall();

        // Serene inner pearl-gold hairline, ellipse-matched (1.08, 0.94) + 4P HP-bar hygiene (1 DrawPolylineColors!)
        float innerR = MathF.Max(12f, radius - 5.5f);
        const int innerSegs = 56;
        float innerStep = ImaginationDeathVfxAssets.Tau / innerSegs;
        Vector2[] iPts = _scratch.InnerWaveRingPts;
        Color[] iCols = _scratch.InnerWaveRingCols;
        for (int i = 0; i < innerSegs; i++)
        {
            float a = i * innerStep;
            Vector2 pt = new(whaleLocal.X + MathF.Cos(a) * innerR * ax, whaleLocal.Y + MathF.Sin(a) * innerR * ay);
            float inLeftX = 1f - ImaginationDeathVfxAssets.SmoothStep(heroSafeMaxXLocal - 40f, heroSafeMaxXLocal + 60f, pt.X);
            float inLowY = ImaginationDeathVfxAssets.SmoothStep(hpBarY - 36f, hpBarY + 28f, pt.Y);
            float hpHygiene = Mathf.Lerp(1.0f, 0.35f, inLeftX * inLowY);
            iPts[i] = pt;
            iCols[i] = ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.PearlIvory, 0.36f * env * hpHygiene);
        }
        iPts[innerSegs] = iPts[0];
        iCols[innerSegs] = iCols[0];
        DrawPolylineColors(iPts, iCols, 1.15f, true);
        _scratch.RecordIcall();
    }

    private void DrawActFourKeepsakeEmbers(Vector2 whaleLocal, float t)
    {
        int activeCount = 0;
        for (int i = 0; i < KeepsakeEmberCount; i++)
        {
            ref readonly KeepsakeEmber e = ref SharedKeepsakeEmbers[i];
            float age = t - e.SpawnTimeSec;
            if (age <= 0f || age >= e.LifetimeSec)
                continue;

            float u = age / e.LifetimeSec;
            // Smooth 0 -> peak -> 0 envelope with gentle release shimmer
            float fadeIn = ImaginationDeathVfxAssets.SmoothStep(0f, 0.14f, u);
            float fadeOut = 1f - ImaginationDeathVfxAssets.SmoothStep(0.58f, 1.0f, u);
            float alpha = e.PeakAlpha * fadeIn * fadeOut;
            if (alpha <= 0.004f)
                continue;

            // Tender buoyant upward rise (starts gently as motif unhooks from dissolving body)
            float buoyantAge = age * (0.68f + 0.44f * ImaginationDeathVfxAssets.SmoothStep(0f, 0.55f, u));
            float breezeEnv = ImaginationDeathVfxAssets.SmoothStep(0f, 0.30f, age);
            float dx = e.DriftXPxPerSec * age + MathF.Sin(age * e.BreezeFreq + e.BreezePhase) * e.BreezeAmp * breezeEnv;
            float dy = e.VyPxPerSec * buoyantAge;

            Vector2 pos = new(whaleLocal.X + e.OffsetFromWhale.X + dx, whaleLocal.Y + e.OffsetFromWhale.Y + dy);

            float breath = 1f + 0.14f * MathF.Sin(age * (3.6f + (i % 4) * 0.7f) + e.BreezePhase);
            float size = e.BaseSize * 1.22f * breath * (0.78f + 0.22f * fadeIn) * (1f - 0.20f * ImaginationDeathVfxAssets.SmoothStep(0.74f, 1f, u));
            float rot = e.BaseRot + e.SpinRate * age;

            Color accent = ImaginationDeathVfxAssets.EightFormHues[e.StyleIndex];
            _keepsakeDrawScratch[activeCount++] = new KeepsakeDrawItem(
                e.StyleIndex,
                e.Variant,
                pos,
                size,
                rot,
                alpha,
                u,
                accent);
        }

        if (activeCount == 0)
            return;

        // Pass 1: Collect all soft radial glows (ambient ember aura, lift spark & motif backdrop glow) into 1 PuffQuadBatch!
        _scratch.BeginGlowBatch();
        for (int i = 0; i < activeCount; i++)
        {
            ref readonly KeepsakeDrawItem item = ref _keepsakeDrawScratch[i];
            _scratch.AddGlowQuad(this, item.Pos, item.Size * 1.95f, item.Size * 1.95f,
                ImaginationDeathVfxAssets.WithAlpha(item.Accent, item.Alpha * 0.24f));

            if (item.U < 0.22f)
            {
                float liftSpark = MathF.Sin((item.U / 0.22f) * MathF.PI);
                _scratch.AddGlowQuad(this, item.Pos, item.Size * 2.5f, item.Size * 2.5f,
                    ImaginationDeathVfxAssets.WithAlpha(ImaginationDeathVfxAssets.WarmGold, liftSpark * 0.48f));
            }

            _scratch.AddFormMotifGlow(this, item.StyleIndex, item.Variant, item.Pos, item.Size, item.Alpha, item.Accent);
        }
        _scratch.FlushGlowBatch(this);

        // Pass 2: Batch all keepsake motif silhouettes into 1 CanvasItemAddTriangleArray!
        _scratch.BeginRibbonBatch();
        for (int i = 0; i < activeCount; i++)
        {
            ref readonly KeepsakeDrawItem item = ref _keepsakeDrawScratch[i];
            _scratch.DrawFormMotif(
                this,
                item.StyleIndex,
                item.Variant,
                item.Pos,
                item.Size,
                item.Rot,
                item.Alpha,
                item.Accent,
                emitGlow: false);
        }
        _scratch.FlushRibbonBatch(this);
    }

    private static ConvergenceStreak[] BuildConvergenceStreaks()
    {
        var arr = new ConvergenceStreak[ConvergenceStreakCount];
        for (int i = 0; i < ConvergenceStreakCount; i++)
        {
            int styleIdx = i % ImaginationDeathVfxAssets.FormCount;
            int seed = 5101 + i * 67;
            float hAng = ImaginationDeathVfxAssets.Hash01(seed + 1);
            float hRad = ImaginationDeathVfxAssets.Hash01(seed + 2);
            float hDelay = ImaginationDeathVfxAssets.Hash01(seed + 3);
            float hDur = ImaginationDeathVfxAssets.Hash01(seed + 4);
            float hWidth = ImaginationDeathVfxAssets.Hash01(seed + 5);

            float angle = (i / (float)ConvergenceStreakCount) * ImaginationDeathVfxAssets.Tau + (hAng - 0.5f) * 0.22f;
            float radius = Mathf.Lerp(515f, 815f, hRad);
            float curl = ((i & 1) == 0 ? 1f : -1f) * Mathf.Lerp(0.42f, 0.86f, hAng);
            float delay = Mathf.Lerp(0.0f, 0.30f, hDelay);
            float maxDur = MathF.Max(0.45f, 1.0f - delay);
            float duration = Mathf.Lerp(0.52f, maxDur, hDur);
            float tail = Mathf.Lerp(0.18f, 0.30f, hRad);
            float width = Mathf.Lerp(1.6f, 2.9f, hWidth);

            arr[i] = new ConvergenceStreak(styleIdx, angle, radius, curl, delay, duration, tail, width);
        }

        return arr;
    }

    private static KeepsakeEmber[] BuildKeepsakeEmbers()
    {
        const float goldenAngle = 2.39996323f;
        const float whaleRx = 320f;
        const float whaleRy = 175f;

        var arr = new KeepsakeEmber[KeepsakeEmberCount];
        for (int i = 0; i < KeepsakeEmberCount; i++)
        {
            // Strict balanced distribution across all 8 forms (4 forms x 9 + 4 forms x 8 = 68 embers)
            int styleIdx = i % ImaginationDeathVfxAssets.FormCount;
            int seed = 8209 + i * 97;

            float hJitA = ImaginationDeathVfxAssets.Hash01(seed + 1);
            float hJitR = ImaginationDeathVfxAssets.Hash01(seed + 2);
            float hVy = ImaginationDeathVfxAssets.Hash01(seed + 3);
            float hDrift = ImaginationDeathVfxAssets.Hash01(seed + 4);
            float hBreeze = ImaginationDeathVfxAssets.Hash01(seed + 5);
            float hSize = ImaginationDeathVfxAssets.Hash01(seed + 6);
            float hRot = ImaginationDeathVfxAssets.Hash01(seed + 7);
            float hLife = ImaginationDeathVfxAssets.Hash01(seed + 8);
            float hSpawn = ImaginationDeathVfxAssets.Hash01(seed + 9);

            float rNorm = ImaginationDeathVfxAssets.Clamp01(MathF.Sqrt((i + 0.45f) / KeepsakeEmberCount) + (hJitR - 0.5f) * 0.14f);
            float theta = i * goldenAngle + (hJitA - 0.5f) * 0.38f;
            float ox = MathF.Cos(theta) * rNorm * whaleRx;
            float oy = MathF.Sin(theta) * rNorm * whaleRy;

            // Match shader's outer-to-inner + slight lower-right-first erosion order:
            // outer tail/belly lift off ~2.94..3.25s, core/head/eye lift off ~3.30..3.68s!
            float lrBias = Mathf.Clamp((ox / whaleRx) * 0.52f + (oy / whaleRy) * 0.85f, -1f, 1f);
            float erodeOrder = ImaginationDeathVfxAssets.Clamp01((1f - rNorm) * 0.72f + (0.5f - lrBias * 0.5f) * 0.20f + hSpawn * 0.08f);
            float spawnTime = Mathf.Lerp(2.94f, 3.68f, erodeOrder);

            // Guarantee every single ember smoothly extinguishes strictly by t = 4.38s
            float desiredLife = Mathf.Lerp(0.76f, 1.12f, hLife);
            float maxLife = MathF.Max(0.60f, 4.38f - spawnTime);
            float lifetime = MathF.Min(desiredLife, maxLife);

            float vy = -Mathf.Lerp(55f, 145f, hVy);
            float driftX = (hDrift - 0.5f) * 44f - 8f; // subtle leftward drift toward upper rafters
            float breezeAmp = Mathf.Lerp(8f, 24f, hBreeze);
            float breezeFreq = Mathf.Lerp(2.2f, 4.6f, hJitR);
            float breezePhase = hRot * ImaginationDeathVfxAssets.Tau;
            float baseSize = Mathf.Lerp(5.4f, 11.4f, hSize);
            float baseRot = hRot * ImaginationDeathVfxAssets.Tau;
            float spinRate = (hDrift - 0.5f) * 3.1f;
            float peakAlpha = Mathf.Lerp(0.74f, 0.98f, hSize * 0.55f + 0.45f * hLife);

            arr[i] = new KeepsakeEmber(
                styleIdx,
                i / ImaginationDeathVfxAssets.FormCount,
                new Vector2(ox, oy),
                spawnTime,
                lifetime,
                vy,
                driftX,
                breezeAmp,
                breezeFreq,
                breezePhase,
                baseSize,
                baseRot,
                spinRate,
                peakAlpha);
        }

        return arr;
    }
}
