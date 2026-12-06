using System;
using System.Collections.Generic;
using Godot;

namespace STS2_Things.Visuals;

/// <summary>
/// Declarative visual and atmospheric profile for a single painting-style form of
/// 想象之兽 (Beast of Imagination) rendered across <see cref="NJourneyCorridorBackground"/>
/// and the Boss creature visuals.
/// Adding a new painting style (e.g. Ink Wash, Crayon Sketch, Ukiyo-e, Etching, Cubism)
/// requires only supplying its texture/flow paths and palette/wave colors here.
/// </summary>
public sealed record ImaginationCorridorStyleSpec
{
    public const string StarryNightStyleId = "starry_night";
    public const string CollageStyleId = "collage";
    public const string PicassoStyleId = "picasso";
    public const string InkWashStyleId = "inkwash";
    public const string AeroStyleId = "aero";
    public const string MaximalistStyleId = "maximalist";
    public const string AsciiStyleId = "ascii";
    public const string RealismStyleId = "realism";

    public const float MotionModeStarryNight = 0.0f;
    public const float MotionModeCollage = 1.0f;
    public const float MotionModePicasso = 2.0f;
    public const float MotionModeInkWash = 3.0f;
    public const float MotionModeAero = 4.0f;
    public const float MotionModeMaximalist = 5.0f;
    public const float MotionModeAscii = 6.0f;
    public const float MotionModeRealism = 7.0f;

    public static bool IsCollageMotionMode(float mode) => mode > 0.5f && mode < 1.5f;

    public static bool IsPicassoMotionMode(float mode) => mode >= 1.5f && mode < 2.5f;

    public static bool IsInkWashMotionMode(float mode) => mode >= 2.5f && mode < 3.5f;

    public static bool IsAeroMotionMode(float mode) => mode >= 3.5f && mode < 4.5f;

    public static bool IsMaximalistMotionMode(float mode) => mode >= 4.5f && mode < 5.5f;

    public static bool IsAsciiMotionMode(float mode) => mode >= 5.5f && mode < 6.5f;

    public static bool IsRealismMotionMode(float mode) => mode >= 6.5f;

    public required string StyleId { get; init; }
    public required string SkyPanoramaTexPath { get; init; }
    public required string SkyFlowTexPath { get; init; }
    public required string CorridorTexPath { get; init; }
    public required string CorridorFlowTexPath { get; init; }

    public Color CorridorTint { get; init; } = Colors.White;
    public Color SkyTint { get; init; } = Colors.White;
    public Color WaveCrestColor { get; init; } = new(1.00f, 0.86f, 0.42f, 1.0f);
    public Color WaveGlowColor { get; init; } = new(0.26f, 0.62f, 1.00f, 1.0f);
    public Color BeamTintA { get; init; } = new(0.42f, 0.70f, 1.00f, 1.0f);
    public Color BeamTintB { get; init; } = new(1.00f, 0.84f, 0.36f, 1.0f);
    public Color ActorShadowTint { get; init; } = new(0.48f, 0.60f, 0.88f, 1.0f);
    public Color ActorKeyTint { get; init; } = new(1.10f, 1.04f, 0.86f, 1.0f);
    public Color ActorRimTint { get; init; } = new(0.22f, 0.17f, 0.05f, 1.0f);
    public Color FloorShadowTint { get; init; } = new(0.015f, 0.035f, 0.11f, 1.0f);
    public Color MoteTint { get; init; } = new(0.92f, 0.86f, 0.54f, 0.54f);

    public Vector3 FullMoodWeights { get; init; } = new(0.00f, 0.06f, 0.94f);
    public JourneySkyMood FullLogicalMood { get; init; } = JourneySkyMood.StarryNight;

    /// <summary>
    /// Shader motion cadence:
    /// 0.0 = smooth fluid oil advection (Starry Night),
    /// 1.0 = 7 FPS stop-motion paper-theatre cutout boil &amp; animated stage props (Collage),
    /// 2.0 = 9 FPS Synthetic Cubism planar prism shimmer &amp; faceted geometric wave (Picasso),
    /// 3.0 = smooth 60 FPS Song-Yuan splash-ink mist advection &amp; capillary Xuan-paper ink-bleed wave (InkWash),
    /// 4.0 = smooth 60 FPS Frutiger Aero water-caustic glass shimmer &amp; iridescent soap-bubble wave (Aero),
    /// 5.0 = smooth 60 FPS Gothic Stained-Glass × Illuminated Manuscript gilded filigree shimmer &amp; kaleidoscope rose-window wave (Maximalist),
    /// 6.0 = stepped ANSI BBS CRT phosphor shimmer, horizontal scanline sweep &amp; quantized character-cell compile wave (Ascii),
    /// 7.0 = smooth 60 FPS 35mm documentary stormy North Atlantic atmosphere &amp; 6-blade optical shutter-aperture wave (Realism).
    /// </summary>
    public float MotionMode { get; init; } = MotionModeStarryNight;
    /// <summary>
    /// When true, <see cref="CorridorTexPath"/> is an independent full-bleed 32:15 world backdrop
    /// covering the entire frame (<c>alpha = 1.0</c>, ignoring the base stone corridor's 4 Gothic arch window cutouts)
    /// and suppressing legacy hallway lanterns, window-mask Tyndall shafts, and pillar/arch overlay fixtures.
    /// </summary>
    public bool IsFullWorld { get; init; }
    public float FlowSpeedScale { get; init; } = 1.0f;
    public string? SpineSkinName { get; init; } = "default";
    public string? SpineSkinTexPath { get; init; }
    public Color MonsterStyleTint { get; init; } = Colors.White;
    public float MonsterFlowSpeed { get; init; } = 1.0f;

    public static ImaginationCorridorStyleSpec StarryNight { get; } = new()
    {
        StyleId = StarryNightStyleId,
        SkyPanoramaTexPath = "res://images/rooms/imagination_beast/van_gogh_starry_panorama.png",
        SkyFlowTexPath = "res://images/rooms/imagination_beast/van_gogh_starry_flow.png",
        CorridorTexPath = "res://images/rooms/imagination_beast/van_gogh_oil_corridor.png",
        CorridorFlowTexPath = "res://images/rooms/imagination_beast/van_gogh_corridor_flow.png",
        CorridorTint = Colors.White,
        SkyTint = Colors.White,
        WaveCrestColor = new Color(1.00f, 0.86f, 0.42f, 1.0f),
        WaveGlowColor = new Color(0.26f, 0.62f, 1.00f, 1.0f),
        BeamTintA = new Color(0.42f, 0.70f, 1.00f, 1.0f),
        BeamTintB = new Color(1.00f, 0.84f, 0.36f, 1.0f),
        ActorShadowTint = new Color(0.48f, 0.60f, 0.88f, 1.0f),
        ActorKeyTint = new Color(1.10f, 1.04f, 0.86f, 1.0f),
        ActorRimTint = new Color(0.22f, 0.17f, 0.05f, 1.0f),
        FloorShadowTint = new Color(0.015f, 0.035f, 0.11f, 1.0f),
        MoteTint = new Color(0.92f, 0.86f, 0.54f, 0.54f),
        FullMoodWeights = new Vector3(0.00f, 0.06f, 0.94f),
        FullLogicalMood = JourneySkyMood.StarryNight,
        MotionMode = 0.0f,
        FlowSpeedScale = 1.0f,
        SpineSkinName = "default",
        SpineSkinTexPath = "res://STS2_Things/animations/monsters/imagination_beast/imagination_beast.png",
        MonsterStyleTint = Colors.White,
        MonsterFlowSpeed = 1.0f,
    };

    public static ImaginationCorridorStyleSpec Collage { get; } = new()
    {
        StyleId = CollageStyleId,
        SkyPanoramaTexPath = "res://images/rooms/imagination_beast/collage_corridor.png",
        SkyFlowTexPath = "res://images/rooms/imagination_beast/collage_sky_flow.png",
        CorridorTexPath = "res://images/rooms/imagination_beast/collage_corridor.png",
        CorridorFlowTexPath = "res://images/rooms/imagination_beast/collage_corridor_flow.png",
        CorridorTint = Colors.White,
        SkyTint = Colors.White,
        // Torn ivory paper deckle crest + antique crimson-sepia wake
        WaveCrestColor = new Color(0.96f, 0.91f, 0.76f, 1.0f),
        WaveGlowColor = new Color(0.76f, 0.28f, 0.24f, 1.0f),
        BeamTintA = new Color(0.86f, 0.76f, 0.56f, 1.0f),
        BeamTintB = new Color(0.78f, 0.44f, 0.34f, 1.0f),
        ActorShadowTint = new Color(0.56f, 0.52f, 0.58f, 1.0f),
        ActorKeyTint = new Color(1.08f, 1.01f, 0.88f, 1.0f),
        ActorRimTint = new Color(0.24f, 0.18f, 0.11f, 1.0f),
        FloorShadowTint = new Color(0.045f, 0.032f, 0.030f, 1.0f),
        MoteTint = new Color(0.94f, 0.86f, 0.68f, 0.58f),
        FullMoodWeights = new Vector3(0.00f, 0.32f, 0.68f),
        FullLogicalMood = JourneySkyMood.Dusk,
        MotionMode = MotionModeCollage,
        IsFullWorld = true,
        FlowSpeedScale = 1.0f,
        SpineSkinName = "collage",
        SpineSkinTexPath = "res://STS2_Things/animations/monsters/imagination_beast/imagination_beast_collage.png",
        MonsterStyleTint = Colors.White,
        MonsterFlowSpeed = 1.0f,
    };

    public static ImaginationCorridorStyleSpec Picasso { get; } = new()
    {
        StyleId = PicassoStyleId,
        SkyPanoramaTexPath = "res://images/rooms/imagination_beast/picasso_corridor.png",
        SkyFlowTexPath = "res://images/rooms/imagination_beast/picasso_sky_flow.png",
        CorridorTexPath = "res://images/rooms/imagination_beast/picasso_corridor.png",
        CorridorFlowTexPath = "res://images/rooms/imagination_beast/picasso_corridor_flow.png",
        CorridorTint = Colors.White,
        SkyTint = Colors.White,
        // Synthetic Cubism high-contrast gallery palette: cadmium yellow prism crest + terracotta vermilion wake
        WaveCrestColor = new Color(0.95f, 0.78f, 0.24f, 1.0f),
        WaveGlowColor = new Color(0.84f, 0.30f, 0.18f, 1.0f),
        BeamTintA = new Color(0.94f, 0.76f, 0.34f, 1.0f),
        BeamTintB = new Color(0.24f, 0.56f, 0.88f, 1.0f),
        ActorShadowTint = new Color(0.46f, 0.52f, 0.72f, 1.0f),
        ActorKeyTint = new Color(1.10f, 1.02f, 0.88f, 1.0f),
        ActorRimTint = new Color(0.28f, 0.18f, 0.08f, 1.0f),
        FloorShadowTint = new Color(0.032f, 0.028f, 0.044f, 1.0f),
        MoteTint = new Color(0.96f, 0.82f, 0.36f, 0.62f),
        FullMoodWeights = new Vector3(0.18f, 0.48f, 0.34f),
        FullLogicalMood = JourneySkyMood.Dusk,
        MotionMode = MotionModePicasso,
        IsFullWorld = true,
        FlowSpeedScale = 1.0f,
        SpineSkinName = "picasso",
        SpineSkinTexPath = "res://STS2_Things/animations/monsters/imagination_beast/imagination_beast_picasso.png",
        MonsterStyleTint = Colors.White,
        MonsterFlowSpeed = 1.0f,
    };

    public static ImaginationCorridorStyleSpec InkWash { get; } = new()
    {
        StyleId = InkWashStyleId,
        SkyPanoramaTexPath = "res://images/rooms/imagination_beast/inkwash_corridor.png",
        SkyFlowTexPath = "res://images/rooms/imagination_beast/inkwash_sky_flow.png",
        CorridorTexPath = "res://images/rooms/imagination_beast/inkwash_corridor.png",
        CorridorFlowTexPath = "res://images/rooms/imagination_beast/inkwash_corridor_flow.png",
        CorridorTint = Colors.White,
        SkyTint = Colors.White,
        // Song-Yuan splash-ink palette: warm Xuan rice-paper feibai crest + cinnabar vermilion accent!
        WaveCrestColor = new Color(0.95f, 0.91f, 0.82f, 1.0f),
        WaveGlowColor = new Color(0.82f, 0.22f, 0.16f, 1.0f),
        BeamTintA = new Color(0.94f, 0.90f, 0.80f, 1.0f),
        BeamTintB = new Color(0.84f, 0.28f, 0.20f, 1.0f),
        ActorShadowTint = new Color(0.56f, 0.56f, 0.58f, 1.0f),
        ActorKeyTint = new Color(1.06f, 1.03f, 0.96f, 1.0f),
        ActorRimTint = new Color(0.24f, 0.10f, 0.08f, 1.0f),
        FloorShadowTint = new Color(0.055f, 0.055f, 0.060f, 1.0f),
        MoteTint = new Color(0.22f, 0.23f, 0.26f, 0.42f),
        FullMoodWeights = new Vector3(0.74f, 0.16f, 0.10f),
        FullLogicalMood = JourneySkyMood.Daylight,
        MotionMode = MotionModeInkWash,
        IsFullWorld = true,
        FlowSpeedScale = 1.0f,
        SpineSkinName = "inkwash",
        SpineSkinTexPath = "res://STS2_Things/animations/monsters/imagination_beast/imagination_beast_inkwash.png",
        MonsterStyleTint = Colors.White,
        MonsterFlowSpeed = 1.0f,
    };

    public static ImaginationCorridorStyleSpec Aero { get; } = new()
    {
        StyleId = AeroStyleId,
        SkyPanoramaTexPath = "res://images/rooms/imagination_beast/aero_corridor.png",
        SkyFlowTexPath = "res://images/rooms/imagination_beast/aero_sky_flow.png",
        CorridorTexPath = "res://images/rooms/imagination_beast/aero_corridor.png",
        CorridorFlowTexPath = "res://images/rooms/imagination_beast/aero_corridor_flow.png",
        CorridorTint = Colors.White,
        SkyTint = Colors.White,
        // Frutiger Aero palette: iridescent soap-bubble cyan-white crest + sunlit turquoise-lime aurora wake!
        WaveCrestColor = new Color(0.86f, 0.98f, 1.00f, 1.0f),
        WaveGlowColor = new Color(0.18f, 0.84f, 0.96f, 1.0f),
        BeamTintA = new Color(0.62f, 0.94f, 1.00f, 1.0f),
        BeamTintB = new Color(0.56f, 0.96f, 0.72f, 1.0f),
        ActorShadowTint = new Color(0.36f, 0.64f, 0.84f, 1.0f),
        ActorKeyTint = new Color(1.06f, 1.08f, 1.08f, 1.0f),
        ActorRimTint = new Color(0.10f, 0.24f, 0.30f, 1.0f),
        FloorShadowTint = new Color(0.025f, 0.14f, 0.22f, 1.0f),
        MoteTint = new Color(0.84f, 0.98f, 1.00f, 0.62f),
        FullMoodWeights = new Vector3(0.92f, 0.06f, 0.02f),
        FullLogicalMood = JourneySkyMood.Daylight,
        MotionMode = MotionModeAero,
        IsFullWorld = true,
        FlowSpeedScale = 1.0f,
        SpineSkinName = "aero",
        SpineSkinTexPath = "res://STS2_Things/animations/monsters/imagination_beast/imagination_beast_aero.png",
        MonsterStyleTint = Colors.White,
        MonsterFlowSpeed = 1.0f,
    };

    public static ImaginationCorridorStyleSpec Maximalist { get; } = new()
    {
        StyleId = MaximalistStyleId,
        SkyPanoramaTexPath = "res://images/rooms/imagination_beast/maximalist_corridor.png",
        SkyFlowTexPath = "res://images/rooms/imagination_beast/maximalist_sky_flow.png",
        CorridorTexPath = "res://images/rooms/imagination_beast/maximalist_corridor.png",
        CorridorFlowTexPath = "res://images/rooms/imagination_beast/maximalist_corridor_flow.png",
        CorridorTint = Colors.White,
        SkyTint = Colors.White,
        // Gothic Stained-Glass × Illuminated Manuscript × Victorian Wunderkammer palette:
        // burnished antique gold-leaf crest + ruby-amethyst stained-glass kaleidoscope wake!
        WaveCrestColor = new Color(1.00f, 0.85f, 0.36f, 1.0f),
        WaveGlowColor = new Color(0.84f, 0.22f, 0.44f, 1.0f),
        BeamTintA = new Color(1.00f, 0.78f, 0.32f, 1.0f),
        BeamTintB = new Color(0.24f, 0.78f, 0.68f, 1.0f),
        ActorShadowTint = new Color(0.54f, 0.40f, 0.56f, 1.0f),
        ActorKeyTint = new Color(1.10f, 1.01f, 0.84f, 1.0f),
        ActorRimTint = new Color(0.28f, 0.18f, 0.06f, 1.0f),
        FloorShadowTint = new Color(0.036f, 0.018f, 0.044f, 1.0f),
        MoteTint = new Color(1.00f, 0.86f, 0.46f, 0.64f),
        FullMoodWeights = new Vector3(0.08f, 0.58f, 0.34f),
        FullLogicalMood = JourneySkyMood.Dusk,
        MotionMode = MotionModeMaximalist,
        IsFullWorld = true,
        FlowSpeedScale = 1.0f,
        SpineSkinName = "maximalist",
        SpineSkinTexPath = "res://STS2_Things/animations/monsters/imagination_beast/imagination_beast_maximalist.png",
        MonsterStyleTint = Colors.White,
        MonsterFlowSpeed = 1.0f,
    };

    public static ImaginationCorridorStyleSpec Ascii { get; } = new()
    {
        StyleId = AsciiStyleId,
        SkyPanoramaTexPath = "res://images/rooms/imagination_beast/ascii_corridor.png",
        SkyFlowTexPath = "res://images/rooms/imagination_beast/ascii_sky_flow.png",
        CorridorTexPath = "res://images/rooms/imagination_beast/ascii_corridor.png",
        CorridorFlowTexPath = "res://images/rooms/imagination_beast/ascii_corridor_flow.png",
        CorridorTint = Colors.White,
        SkyTint = Colors.White,
        // Multi-Color ANSI BBS Retro Terminal palette:
        // electric cyan phosphor crest + vivid BBS magenta/gold scan wake!
        WaveCrestColor = new Color(0.10f, 0.94f, 1.00f, 1.0f),
        WaveGlowColor = new Color(1.00f, 0.28f, 0.80f, 1.0f),
        BeamTintA = new Color(0.12f, 0.92f, 1.00f, 1.0f),
        BeamTintB = new Color(1.00f, 0.82f, 0.30f, 1.0f),
        ActorShadowTint = new Color(0.32f, 0.56f, 0.82f, 1.0f),
        ActorKeyTint = new Color(1.02f, 1.08f, 1.08f, 1.0f),
        ActorRimTint = new Color(0.08f, 0.26f, 0.32f, 1.0f),
        FloorShadowTint = new Color(0.015f, 0.025f, 0.065f, 1.0f),
        MoteTint = new Color(0.16f, 0.94f, 1.00f, 0.66f),
        FullMoodWeights = new Vector3(0.00f, 0.04f, 0.96f),
        FullLogicalMood = JourneySkyMood.StarryNight,
        MotionMode = MotionModeAscii,
        IsFullWorld = true,
        FlowSpeedScale = 1.0f,
        SpineSkinName = "ascii",
        SpineSkinTexPath = "res://STS2_Things/animations/monsters/imagination_beast/imagination_beast_ascii.png",
        MonsterStyleTint = Colors.White,
        MonsterFlowSpeed = 1.0f,
    };

    public static ImaginationCorridorStyleSpec Realism { get; } = new()
    {
        StyleId = RealismStyleId,
        SkyPanoramaTexPath = "res://images/rooms/imagination_beast/realism_corridor.png",
        SkyFlowTexPath = "res://images/rooms/imagination_beast/realism_sky_flow.png",
        CorridorTexPath = "res://images/rooms/imagination_beast/realism_corridor.png",
        CorridorFlowTexPath = "res://images/rooms/imagination_beast/realism_corridor_flow.png",
        CorridorTint = Colors.White,
        SkyTint = Colors.White,
        // 35mm stormy North Atlantic documentary palette:
        // crisp optical silver-white shutter flash crest + cool desaturated camera-lens slate wake + cold tungsten lighthouse accent!
        WaveCrestColor = new Color(0.93f, 0.96f, 0.98f, 1.0f),
        WaveGlowColor = new Color(0.36f, 0.44f, 0.50f, 1.0f),
        BeamTintA = new Color(0.70f, 0.77f, 0.82f, 1.0f),
        BeamTintB = new Color(0.88f, 0.72f, 0.44f, 1.0f),
        ActorShadowTint = new Color(0.64f, 0.68f, 0.73f, 1.0f),
        ActorKeyTint = new Color(1.04f, 1.06f, 1.08f, 1.0f),
        ActorRimTint = new Color(0.20f, 0.23f, 0.26f, 1.0f),
        FloorShadowTint = new Color(0.022f, 0.028f, 0.035f, 1.0f),
        MoteTint = new Color(0.76f, 0.82f, 0.86f, 0.0f),
        FullMoodWeights = new Vector3(0.78f, 0.06f, 0.16f),
        FullLogicalMood = JourneySkyMood.Daylight,
        MotionMode = MotionModeRealism,
        IsFullWorld = true,
        FlowSpeedScale = 1.0f,
        SpineSkinName = "realism",
        SpineSkinTexPath = "res://STS2_Things/animations/monsters/imagination_beast/imagination_beast_realism.png",
        MonsterStyleTint = Colors.White,
        MonsterFlowSpeed = 1.0f,
    };

    public IEnumerable<string> GetAssetPaths()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(SkyPanoramaTexPath) && seen.Add(SkyPanoramaTexPath))
            yield return SkyPanoramaTexPath;
        if (!IsFullWorld && !string.IsNullOrWhiteSpace(SkyFlowTexPath) && seen.Add(SkyFlowTexPath))
            yield return SkyFlowTexPath;
        if (!string.IsNullOrWhiteSpace(CorridorTexPath) && seen.Add(CorridorTexPath))
            yield return CorridorTexPath;
        if (!string.IsNullOrWhiteSpace(CorridorFlowTexPath) && seen.Add(CorridorFlowTexPath))
            yield return CorridorFlowTexPath;
        if (!string.IsNullOrWhiteSpace(SpineSkinTexPath) && seen.Add(SpineSkinTexPath))
            yield return SpineSkinTexPath;
    }

    public static Vector3 ColorToVec3(Color c) => new(c.R, c.G, c.B);

    public bool HasValidTextures =>
        !string.IsNullOrWhiteSpace(SkyPanoramaTexPath) &&
        (IsFullWorld || !string.IsNullOrWhiteSpace(SkyFlowTexPath)) &&
        !string.IsNullOrWhiteSpace(CorridorTexPath) &&
        !string.IsNullOrWhiteSpace(CorridorFlowTexPath);
}
