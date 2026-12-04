using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Platform;
using STS2_Things.Visuals;

namespace STS2_Things.Hooks;

/// <summary>
/// Custom character placement, bespoke Slay the Spire 2 open-air coastal railway station actor presentation,
/// live animated Necrobinder + Osty blue soul-fire shaders, dual-layer grounded contact shadows,
/// directional campfire/lantern bounce lighting, Y-depth sorting, and serene moonlit twilight extinguish
/// handling for Act 3 "The Journey" (<c>things_journey_rest_site.tscn</c>).
///
/// Exact role mapping (1920x1080 viewport coordinates converted to <c>BgContainer</c> local space):
/// - Ironclad: relaxed seated on the waiting-platform wooden &amp; wrought-iron bench under the canopy.
/// - Silent: standing &amp; leaning casually against Pillar 3's carved stone pedestal &amp; iron column.
/// - Defect: seated upright on the flat upper-left blue-slate platform strictly inside the brass curb,
///   facing straight left watching the railway &amp; twilight sea.
/// - Necrobinder (+ Osty): seated on the lower open sandy beach clear of the driftwood, both featuring
///   live animated vanilla-style stepped dark-core blue soul-fire + drifting spectral wisps + dual sand shadows.
/// - Regent: seated imperiously on his monolithic dark-stone gothic throne on the mid blue-slate platform.
/// - Duplicate vanilla characters &amp; third-party modded characters receive clean non-overlapping slots
///   and full extended-party (5–32P) support without modifying any non-Journey rest site.
/// </summary>
[HarmonyPatch(typeof(NRestSiteRoom), nameof(NRestSiteRoom._Ready))]
public static class JourneyRestSiteLayoutPatch
{
    private const string JourneyBgNodeName = "ThingsJourneyRestSite";
    private const string CorridorBgNodeName = JourneyCorridorRestSitePatch.CorridorBgNodeName;
    private const string LayoutMarkerName = "JourneyRestSiteLayoutApplied";
    private const string CustomActorRootName = "JourneyCustomActor";
    private const string CustomActorSpriteName = "ActorSprite";
    private const string OstyRootName = "OstyRoot";
    private const string OstySpriteName = "OstySprite";
    private const string NecroFireName = "NecroSoulFire";
    private const string OstyFireName = "OstySoulFire";

    private const string ActorShaderPath = "res://shaders/backgrounds/journey_rest_site_actor.gdshader";
    private const string SoulFireShaderPath = "res://shaders/backgrounds/journey_rest_site_soulfire.gdshader";
    private const string OstyTexturePath = "res://images/rooms/journey_rest_site/char_osty.png";
    private const string CorridorOstyTexturePath = "res://images/rooms/journey_corridor_rest_site/char_osty.png";
    private const string NecroFireShapePath = "res://images/vfx/characters/necro_fire_shape.png";
    private const string OstyFireShapePath = "res://images/vfx/characters/osty_rest_fire_tex.png";
    private const string FireNoise1Path = "res://images/vfx/fire/triangle_noise_tile.png";
    private const string FireNoise2Path = "res://images/vfx/fire/basic_fire_noise.png";
    private const string FireDistortPath = "res://images/vfx/fire/zigzag_fire_distortion.png";
    private const string DotParticlePath = "res://images/vfx/dot.png";

    // BgContainer sits at (26, 74) inside 1920x1080 RestSiteRoom (anchors_preset = 8, offset = (-934, -466)).
    private static readonly Vector2 BgContainerViewportOrigin = new(26f, 74f);

    private enum JourneyActorArchetype
    {
        Ironclad,
        Silent,
        Defect,
        Necrobinder,
        Regent,
        OtherModded,
    }

    private readonly record struct ActorSlotSpec(
        Vector2 ViewportAnchor,
        float TargetHeightPx,
        float ShadowRadiusX,
        float ShadowRadiusY,
        float ShadowAlpha,
        float ShadowOffsetX,
        float ShadowOffsetY,
        float BreathAmp,
        float BreezeAmp,
        Vector2 RimDir,
        Color RimTint,
        float RimStrength,
        Color BounceTint,
        float BounceStrength,
        string? TexturePath,
        bool ModdedFaceLeft);

    private static Shader? _cachedActorShader;
    private static Shader? _cachedSoulFireShader;
    private static GradientTexture2D? _cachedWideShadowTexture;
    private static GradientTexture2D? _cachedCoreShadowTexture;
    private static GradientTexture2D? _cachedSoulAuraTexture;
    private static ImageTexture? _cachedWallContactAoTexture;
    private static readonly Dictionary<string, Texture2D?> TextureCache = new(StringComparer.Ordinal);

    // Exact 1-point perspective slots aligned to the open-air coastal railway platform (horizon y≈252, 4 stone plinth pillars)
    private static readonly ActorSlotSpec[] IroncladSlots =
    [
        // Primary: relaxed seated on the 3-seater waiting-station bench right under the open canopy (warm campfire bounce from lower-left!)
        new(new(1656f, 926f), 274f, 82f, 22f, 0.72f, -26f, -6f, 0.0040f, 0.0020f,
            new(-1.0f, 0.35f), new(1.0f, 0.64f, 0.28f, 1f), 0.24f, new(1.0f, 0.56f, 0.20f, 1f), 0.13f,
            "res://images/rooms/journey_rest_site/char_ironclad.png", true),
        // Duplicate #2: seated cleanly on the upper-left end of the same 3-seater bench (zero overlap with #1 or front armrest!)
        new(new(1572f, 862f), 246f, 72f, 19f, 0.68f, -22f, -6f, 0.0040f, 0.0020f,
            new(-1.0f, 0.45f), new(1.0f, 0.64f, 0.28f, 1f), 0.22f, new(1.0f, 0.56f, 0.20f, 1f), 0.12f,
            "res://images/rooms/journey_rest_site/char_ironclad.png", true),
        // Duplicate #3+: seated on open foreground platform deck right of hearth
        new(new(1548f, 1024f), 282f, 82f, 22f, 0.72f, -24f, -6f, 0.0040f, 0.0020f,
            new(-1.0f, -0.15f), new(1.0f, 0.64f, 0.28f, 1f), 0.24f, new(1.0f, 0.56f, 0.20f, 1f), 0.13f,
            "res://images/rooms/journey_rest_site/char_ironclad.png", true),
    ];

    private static readonly ActorSlotSpec[] SilentSlots =
    [
        // Primary: feet planted solidly ON flat blue-slate platform floor leaning right against Pillar 3's stone plinth & iron column
        new(new(1584f, 726f), 248f, 54f, 16f, 0.78f, 6f, -4f, 0.0036f, 0.0046f,
            new(0.88f, -0.45f), new(1.0f, 0.76f, 0.38f, 1f), 0.22f, new(1.0f, 0.70f, 0.32f, 1f), 0.09f,
            "res://images/rooms/journey_rest_site/char_silent.png", false),
        // Duplicate #2: leaning solidly against Pillar 2's stone plinth right beneath the far amber lantern
        new(new(1426f, 608f), 204f, 44f, 13f, 0.72f, 4f, -4f, 0.0036f, 0.0044f,
            new(0.35f, -0.92f), new(1.0f, 0.76f, 0.38f, 1f), 0.22f, new(1.0f, 0.70f, 0.32f, 1f), 0.09f,
            "res://images/rooms/journey_rest_site/char_silent.png", false),
        // Duplicate #3+: leaning solidly against Pillar 1's stone plinth near the railway semaphore
        new(new(1296f, 520f), 168f, 38f, 11f, 0.68f, 4f, -3f, 0.0036f, 0.0042f,
            new(0.82f, -0.55f), new(1.0f, 0.76f, 0.38f, 1f), 0.18f, new(1.0f, 0.70f, 0.32f, 1f), 0.07f,
            "res://images/rooms/journey_rest_site/char_silent.png", false),
    ];

    private static readonly ActorSlotSpec[] DefectSlots =
    [
        // Primary: upright 1-point platform perspective sitting flat on blue-slate tiles strictly inside the brass curb!
        // Rigid mechanical chassis stays steady (tiny body breeze_amp) while dedicated cape_wind_strength drives fluid teal cloth waves.
        new(new(1278f, 636f), 198f, 82f, 26f, 0.78f, -44f, -32f, 0.0030f, 0.0008f,
            new(0.45f, 0.88f), new(1.0f, 0.66f, 0.30f, 1f), 0.18f, new(0.96f, 0.58f, 0.24f, 1f), 0.08f,
            "res://images/rooms/journey_rest_site/char_defect.png", true),
        // Duplicate #2: further back along the spacious upper-left blue-slate platform (well clear of #1's head!)
        new(new(1158f, 496f), 136f, 56f, 17f, 0.68f, -30f, -22f, 0.0030f, 0.0008f,
            new(0.55f, 0.82f), new(0.62f, 0.84f, 1.0f, 1f), 0.16f, new(0.88f, 0.62f, 0.34f, 1f), 0.06f,
            "res://images/rooms/journey_rest_site/char_defect.png", true),
        // Duplicate #3+: mid sandy beach watching the waves
        new(new(548f, 742f), 206f, 84f, 24f, 0.66f, -46f, -32f, 0.0030f, 0.0008f,
            new(-0.85f, -0.50f), new(0.48f, 0.82f, 1.0f, 1f), 0.18f, new(0.38f, 0.70f, 0.94f, 1f), 0.06f,
            "res://images/rooms/journey_rest_site/char_defect.png", true),
    ];

    private static readonly ActorSlotSpec[] NecrobinderSlots =
    [
        // Primary: lower open dry beach sand clear above the driftwood log, paired with live animated Osty + blue soul-fire!
        new(new(410f, 904f), 216f, 76f, 19f, 0.74f, -6f, -12f, 0.0042f, 0.0054f,
            new(0.25f, -0.96f), new(0.28f, 0.74f, 1.0f, 1f), 0.20f, new(0.24f, 0.62f, 0.98f, 1f), 0.08f,
            "res://images/rooms/journey_rest_site/char_necrobinder.png", true),
        // Duplicate #2: mid beach watching the twilight sea
        new(new(524f, 748f), 178f, 64f, 16f, 0.66f, -5f, -10f, 0.0042f, 0.0052f,
            new(0.25f, -0.96f), new(0.28f, 0.74f, 1.0f, 1f), 0.18f, new(0.24f, 0.62f, 0.98f, 1f), 0.07f,
            "res://images/rooms/journey_rest_site/char_necrobinder.png", true),
        // Duplicate #3+: lower-left dry beach sand
        new(new(290f, 1024f), 228f, 80f, 20f, 0.70f, -6f, -12f, 0.0042f, 0.0054f,
            new(0.25f, -0.96f), new(0.28f, 0.74f, 1.0f, 1f), 0.20f, new(0.24f, 0.62f, 0.98f, 1f), 0.08f,
            "res://images/rooms/journey_rest_site/char_necrobinder.png", true),
    ];

    private static readonly ActorSlotSpec[] RegentSlots =
    [
        // Primary: monolithic dark-stone gothic throne solidly grounded on the mid blue-slate platform (warm campfire bounce!)
        new(new(1460f, 794f), 348f, 98f, 28f, 0.80f, 2f, -8f, 0.0032f, 0.0030f,
            new(-0.52f, 0.85f), new(1.0f, 0.64f, 0.28f, 1f), 0.22f, new(1.0f, 0.56f, 0.20f, 1f), 0.11f,
            "res://images/rooms/journey_rest_site/char_regent.png", true),
        // Duplicate #2: open foreground platform between hearth & bench
        new(new(1500f, 1028f), 388f, 108f, 30f, 0.78f, 2f, -8f, 0.0032f, 0.0030f,
            new(-0.85f, -0.50f), new(1.0f, 0.64f, 0.28f, 1f), 0.22f, new(1.0f, 0.56f, 0.20f, 1f), 0.11f,
            "res://images/rooms/journey_rest_site/char_regent.png", true),
        // Duplicate #3+: upper platform bay
        new(new(1348f, 578f), 258f, 72f, 20f, 0.72f, 2f, -6f, 0.0032f, 0.0028f,
            new(-0.25f, 0.96f), new(1.0f, 0.68f, 0.34f, 1f), 0.18f, new(0.95f, 0.60f, 0.26f, 1f), 0.08f,
            "res://images/rooms/journey_rest_site/char_regent.png", true),
    ];

    // Fallback seats for custom third-party modded characters (keep their native Spine rig visible!)
    private static readonly ActorSlotSpec[] ModdedFallbackSlots =
    [
        new(new(1510f, 822f), 240f, 68f, 20f, 0.55f, 0f, 0f, 0f, 0f, Vector2.Left, Colors.White, 0f, Colors.White, 0f, null, true),
        new(new(1315f, 680f), 232f, 66f, 20f, 0.55f, 0f, 0f, 0f, 0f, Vector2.Left, Colors.White, 0f, Colors.White, 0f, null, true),
        new(new(520f, 720f), 228f, 66f, 20f, 0.55f, 0f, 0f, 0f, 0f, Vector2.Left, Colors.White, 0f, Colors.White, 0f, null, true),
        new(new(405f, 875f), 240f, 68f, 20f, 0.55f, 0f, 0f, 0f, 0f, Vector2.Left, Colors.White, 0f, Colors.White, 0f, null, true),
    ];

    // =========================================================================
    // Act 3 Journey — Corridor Rest Site ("The Broken Sky-Bridge Overlook") slots
    // =========================================================================
    private static readonly ActorSlotSpec[] CorridorIroncladSlots =
    [
        // Primary: seated cross-legged directly on the bare cracked blue-slate floor right of the campfire
        new(new(1446f, 944f), 208f, 92f, 27f, 0.80f, -2f, -18f, 0.0040f, 0.0018f,
            new(-1.0f, 0.18f), new(1.0f, 0.64f, 0.28f, 1f), 0.25f, new(1.0f, 0.56f, 0.20f, 1f), 0.14f,
            "res://images/rooms/journey_corridor_rest_site/char_ironclad.png", true),
        // Duplicate #2: seated cross-legged on the open foreground-right slate deck
        new(new(1642f, 1004f), 218f, 96f, 28f, 0.78f, -2f, -18f, 0.0040f, 0.0018f,
            new(-1.0f, -0.15f), new(1.0f, 0.64f, 0.28f, 1f), 0.23f, new(1.0f, 0.56f, 0.20f, 1f), 0.12f,
            "res://images/rooms/journey_corridor_rest_site/char_ironclad.png", true),
        // Duplicate #3+: seated cross-legged further left on the mid-back slate deck
        new(new(1134f, 696f), 162f, 72f, 21f, 0.72f, -2f, -14f, 0.0040f, 0.0018f,
            new(0.25f, 0.96f), new(1.0f, 0.64f, 0.28f, 1f), 0.20f, new(1.0f, 0.56f, 0.20f, 1f), 0.10f,
            "res://images/rooms/journey_corridor_rest_site/char_ironclad.png", true),
    ];

    private static readonly ActorSlotSpec[] CorridorSilentSlots =
    [
        // Primary: leaning left (-6.5 deg around standing foot) squarely onto Pillar 3's shaded flat vertical
        // limestone return face (x=1522..1600), with left shoulder hugging the stone corner and propped-back left
        // bare foot braced flat on the lower pedestal over the bare blue-slate floor (bench removed)!
        new(new(1570f, 718f), 224f, 40f, 11f, 0.82f, 4f, -4f, 0.0036f, 0.0040f,
            new(-0.82f, 0.56f), new(1.0f, 0.72f, 0.36f, 1f), 0.16f, new(1.0f, 0.66f, 0.30f, 1f), 0.07f,
            "res://images/rooms/journey_corridor_rest_site/char_silent.png", true),
        // Duplicate #2: leaning left (-6.5 deg) flush against Pillar 2's shaded vertical return face (x=1288..1336)
        new(new(1322f, 610f), 180f, 33f, 9f, 0.76f, 3f, -3f, 0.0036f, 0.0038f,
            new(-0.35f, -0.92f), new(1.0f, 0.76f, 0.38f, 1f), 0.18f, new(1.0f, 0.70f, 0.32f, 1f), 0.07f,
            "res://images/rooms/journey_corridor_rest_site/char_silent.png", true),
        // Duplicate #3+: standing shaded beside the near stained-glass bay
        new(new(1724f, 718f), 224f, 40f, 11f, 0.76f, 4f, -4f, 0.0036f, 0.0040f,
            new(-0.90f, 0.35f), new(1.0f, 0.74f, 0.38f, 1f), 0.16f, new(1.0f, 0.68f, 0.32f, 1f), 0.07f,
            "res://images/rooms/journey_corridor_rest_site/char_silent.png", true),
    ];

    private static readonly ActorSlotSpec[] CorridorDefectSlots =
    [
        // Primary: true vanilla squat/broad 3/4 rear view (684x610) standing on the broken overhanging stone balcony
        // looking AWAY toward the distant upper-left cloud sea, 3-tailed tattered teal cape billowing right!
        new(new(530f, 804f), 224f, 78f, 18f, 0.80f, -36f, -14f, 0.0028f, 0.0006f,
            new(-0.88f, -0.45f), new(0.86f, 0.78f, 0.96f, 1f), 0.16f, new(0.96f, 0.68f, 0.44f, 1f), 0.07f,
            "res://images/rooms/journey_corridor_rest_site/char_defect.png", true),
        // Duplicate #2: standing slightly further back-right on the inner edge of the overhanging stone balcony
        new(new(674f, 728f), 186f, 64f, 15f, 0.74f, -30f, -11f, 0.0028f, 0.0006f,
            new(-0.88f, -0.45f), new(0.86f, 0.78f, 0.96f, 1f), 0.14f, new(0.96f, 0.68f, 0.44f, 1f), 0.06f,
            "res://images/rooms/journey_corridor_rest_site/char_defect.png", true),
        // Duplicate #3+: standing near the upper-left broken parapet overlook gazing out left
        new(new(974f, 654f), 166f, 58f, 13f, 0.72f, -27f, -10f, 0.0028f, 0.0006f,
            new(0.75f, 0.65f), new(1.0f, 0.68f, 0.34f, 1f), 0.16f, new(0.96f, 0.58f, 0.24f, 1f), 0.06f,
            "res://images/rooms/journey_corridor_rest_site/char_defect.png", true),
    ];

    private static readonly ActorSlotSpec[] CorridorNecrobinderSlots =
    [
        // Primary: standing right beside the crackling campfire warming both outstretched bony hands toward the flames,
        // accompanied by Osty resting behind-left on the slate deck & live transparent-to-deepening skull soul-fire!
        new(new(1038f, 902f), 242f, 52f, 16f, 0.80f, -10f, -6f, 0.0040f, 0.0044f,
            new(0.96f, 0.24f), new(1.0f, 0.66f, 0.28f, 1f), 0.26f, new(1.0f, 0.56f, 0.20f, 1f), 0.13f,
            "res://images/rooms/journey_corridor_rest_site/char_necrobinder.png", false),
        // Duplicate #2: standing slightly back-left warming by the fire
        new(new(992f, 774f), 206f, 44f, 13f, 0.74f, -8f, -5f, 0.0040f, 0.0042f,
            new(0.88f, 0.46f), new(1.0f, 0.66f, 0.28f, 1f), 0.22f, new(1.0f, 0.56f, 0.20f, 1f), 0.10f,
            "res://images/rooms/journey_corridor_rest_site/char_necrobinder.png", false),
        // Duplicate #3+: standing on the foreground-left slate deck
        new(new(854f, 982f), 252f, 54f, 17f, 0.76f, -10f, -6f, 0.0040f, 0.0044f,
            new(0.96f, -0.22f), new(1.0f, 0.66f, 0.28f, 1f), 0.22f, new(1.0f, 0.56f, 0.20f, 1f), 0.11f,
            "res://images/rooms/journey_corridor_rest_site/char_necrobinder.png", false),
    ];

    private static readonly ActorSlotSpec[] CorridorRegentSlots =
    [
        // Primary: relaxed lounging on his low-pitch corridor-aligned dark-slate monolith throne + sleeping terracotta minion
        new(new(1292f, 744f), 296f, 88f, 20f, 0.80f, -2f, -8f, 0.0032f, 0.0028f,
            new(-0.32f, 0.94f), new(1.0f, 0.64f, 0.28f, 1f), 0.22f, new(1.0f, 0.56f, 0.20f, 1f), 0.11f,
            "res://images/rooms/journey_corridor_rest_site/char_regent.png", true),
        // Duplicate #2: open foreground-right slate deck
        new(new(1658f, 994f), 322f, 102f, 28f, 0.78f, 10f, -8f, 0.0032f, 0.0028f,
            new(-0.88f, -0.45f), new(1.0f, 0.64f, 0.28f, 1f), 0.22f, new(1.0f, 0.56f, 0.20f, 1f), 0.11f,
            "res://images/rooms/journey_corridor_rest_site/char_regent.png", true),
        // Duplicate #3+: mid-far open corridor deck
        new(new(1148f, 628f), 224f, 70f, 19f, 0.72f, 8f, -6f, 0.0032f, 0.0026f,
            new(0.15f, 0.98f), new(1.0f, 0.68f, 0.34f, 1f), 0.18f, new(0.95f, 0.60f, 0.26f, 1f), 0.08f,
            "res://images/rooms/journey_corridor_rest_site/char_regent.png", true),
    ];

    private static readonly ActorSlotSpec[] CorridorModdedFallbackSlots =
    [
        new(new(1372f, 822f), 240f, 68f, 20f, 0.55f, 0f, 0f, 0f, 0f, Vector2.Left, Colors.White, 0f, Colors.White, 0f, null, true),
        new(new(1020f, 742f), 232f, 66f, 20f, 0.55f, 0f, 0f, 0f, 0f, Vector2.Left, Colors.White, 0f, Colors.White, 0f, null, false),
        new(new(540f, 796f), 224f, 64f, 20f, 0.55f, 0f, 0f, 0f, 0f, Vector2.Left, Colors.White, 0f, Colors.White, 0f, null, false),
        new(new(1612f, 920f), 240f, 68f, 20f, 0.55f, 0f, 0f, 0f, 0f, Vector2.Left, Colors.White, 0f, Colors.White, 0f, null, true),
    ];

    [HarmonyPostfix]
    [HarmonyPriority(Priority.Low)]
    private static void Postfix(NRestSiteRoom __instance)
    {
        ApplyJourneyRestSiteLayout(__instance);
    }

    private static bool TryFindJourneyBg(
        NRestSiteRoom? room,
        out Control? bgContainer,
        out Control? journeyBg,
        out bool isCorridor)
    {
        bgContainer = null;
        journeyBg = null;
        isCorridor = false;
        if (room == null || !GodotObject.IsInstanceValid(room))
            return false;

        bgContainer = room.GetNodeOrNull<Control>("BgContainer");
        if (bgContainer == null || !GodotObject.IsInstanceValid(bgContainer))
            return false;

        Control? corridor = bgContainer.GetNodeOrNull<Control>(CorridorBgNodeName);
        if (corridor != null && GodotObject.IsInstanceValid(corridor))
        {
            journeyBg = corridor;
            isCorridor = true;
            return true;
        }

        Control? station = bgContainer.GetNodeOrNull<Control>(JourneyBgNodeName);
        if (station != null && GodotObject.IsInstanceValid(station))
        {
            journeyBg = station;
            isCorridor = false;
            return true;
        }

        return false;
    }

    public static void ApplyJourneyRestSiteLayout(NRestSiteRoom? room)
    {
        if (!TryFindJourneyBg(room, out Control? bgContainer, out Control? journeyBg, out bool isCorridor) ||
            room == null || bgContainer == null || journeyBg == null)
        {
            return;
        }

        if (journeyBg.GetNodeOrNull(LayoutMarkerName) != null)
            return;

        journeyBg.AddChild(new Node { Name = LayoutMarkerName });

        JourneySkyMood activeMood = JourneySkyMood.Dusk;
        if (isCorridor)
        {
            activeMood = journeyBg.HasMeta("journey_corridor_mood")
                ? (JourneySkyMood)(int)journeyBg.GetMeta("journey_corridor_mood")
                : JourneyCorridorRestSitePatch.PickDeterministicCorridorMoodFromActiveRun();
            JourneyCorridorRestSitePatch.ApplyCorridorSkyMood(journeyBg, activeMood);
        }

        var archetypeCounts = new Dictionary<JourneyActorArchetype, int>();
        var depthOrder = new List<(Node MoveTarget, float SortY, int Order)>();

        for (int i = 0; i < room.Characters.Count; i++)
        {
            NRestSiteCharacter ch = room.Characters[i];
            if (ch == null || !GodotObject.IsInstanceValid(ch))
                continue;

            JourneyActorArchetype archetype = ClassifyCharacter(ch.Player?.Character);
            int rank = archetypeCounts.TryGetValue(archetype, out int existing) ? existing : 0;
            archetypeCounts[archetype] = rank + 1;

            ActorSlotSpec slot = ResolveSlot(archetype, rank, isCorridor);
            Vector2 bgLocalAnchor = slot.ViewportAnchor - BgContainerViewportOrigin;

            Node? parent = ch.GetParent();
            bool sharesParentWithOther = parent != null && room.Characters.Any(other =>
                other != ch && GodotObject.IsInstanceValid(other) && other.GetParent() == parent);

            if (parent is Control parentCtrl && parentCtrl.GetParent() == bgContainer && !sharesParentWithOther)
            {
                parentCtrl.Position = bgLocalAnchor;
                ch.Position = Vector2.Zero;
                depthOrder.Add((parentCtrl, slot.ViewportAnchor.Y, i));
            }
            else
            {
                ch.Position = ConvertBgLocalToParentLocal(bgContainer, parent, bgLocalAnchor);
                depthOrder.Add((parent is Control p && p.GetParent() == bgContainer ? p : ch, slot.ViewportAnchor.Y, i));
            }

            if (!string.IsNullOrEmpty(slot.TexturePath))
            {
                ApplyBespokeActorVisual(ch, archetype, slot, phaseOffset: i * 1.15f, isCorridor: isCorridor);
            }
            else
            {
                if (IsCharacterFlipped(ch) != slot.ModdedFaceLeft)
                    ch.FlipX();
            }
        }

        if (isCorridor)
        {
            SyncJourneyCorridorMoodMeta(journeyBg, room, activeMood);
        }

        // Depth-sort character containers back-to-front by Y coordinate right after ThingsJourneyRestSite
        int bgIndex = journeyBg.GetIndex();
        var uniqueTopNodes = depthOrder
            .GroupBy(e => e.MoveTarget)
            .Select(g => (Node: g.Key, SortY: g.Max(x => x.SortY), Order: g.Min(x => x.Order)))
            .Where(x => x.Node.GetParent() == bgContainer)
            .OrderBy(x => x.SortY)
            .ThenBy(x => x.Order)
            .ToList();

        for (int idx = 0; idx < uniqueTopNodes.Count; idx++)
        {
            bgContainer.MoveChild(uniqueTopNodes[idx].Node, bgIndex + 1 + idx);
        }

        foreach (IGrouping<Node?, NRestSiteCharacter> group in room.Characters
                     .Where(GodotObject.IsInstanceValid)
                     .GroupBy(c => c.GetParent()))
        {
            if (group.Key == null || group.Count() <= 1)
                continue;

            List<NRestSiteCharacter> sorted = group.OrderBy(c => c.Position.Y).ThenBy(c => c.Position.X).ToList();
            for (int idx = 0; idx < sorted.Count; idx++)
                group.Key.MoveChild(sorted[idx], idx);
        }
    }

    internal static void SyncJourneyCorridorMoodMeta(Control corridorBg, NRestSiteRoom room, JourneySkyMood mood)
    {
        bool lit = corridorBg.GetNodeOrNull<Control>("%RestSiteLighting") is not { } lighting || lighting.Visible;
        Color propMoodTint = GetCorridorPropTint(mood, lit);
        if (corridorBg.GetNodeOrNull<Sprite2D>("CorridorHearth") is { } hearth)
            hearth.Modulate = propMoodTint;

        Color actorMoodTint = mood switch
        {
            JourneySkyMood.Daylight => new Color(1.04f, 1.03f, 1.01f, 1.0f),
            JourneySkyMood.StarryNight => new Color(0.76f, 0.82f, 0.96f, 1.0f),
            _ => new Color(0.95f, 0.93f, 0.97f, 1.0f),
        };

        foreach (NRestSiteCharacter ch in room.Characters)
        {
            if (ch == null || !GodotObject.IsInstanceValid(ch))
                continue;
            if (ch.GetNodeOrNull<Node2D>(CustomActorRootName) is not { } actorRoot)
                continue;
            JourneyActorArchetype archetype = ClassifyCharacter(ch.Player?.Character);
            Color baseMod = archetype == JourneyActorArchetype.Silent
                ? new Color(0.76f, 0.80f, 0.86f, 1.0f)
                : Colors.White;
            if (actorRoot.GetNodeOrNull<Sprite2D>(CustomActorSpriteName) is { } sp)
                sp.Modulate = baseMod * actorMoodTint;
            if (actorRoot.GetNodeOrNull<Node2D>(OstyRootName)?.GetNodeOrNull<Sprite2D>(OstySpriteName) is { } osp)
                osp.Modulate = actorMoodTint;
        }
    }

    private static Color GetCorridorPropTint(JourneySkyMood mood, bool lit)
    {
        Color moodBase = mood switch
        {
            JourneySkyMood.Daylight => new Color(1.05f, 1.04f, 1.03f, 1.0f),
            JourneySkyMood.StarryNight => new Color(0.74f, 0.80f, 0.94f, 1.0f),
            _ => new Color(0.94f, 0.92f, 0.96f, 1.0f),
        };
        return lit ? moodBase : moodBase * new Color(0.68f, 0.76f, 0.90f, 1.0f);
    }

    /// <summary>
    /// Updates custom actor lighting uniforms, live Necrobinder/Osty soul-fire state, station/corridor grade,
    /// props tint, and ocean/sky dimming whenever rest-site lighting toggles between Lit &amp; Lights-Out.
    /// </summary>
    public static void SyncJourneyLightingState(NRestSiteRoom? room, bool lit)
    {
        if (!TryFindJourneyBg(room, out Control? bgContainer, out Control? journeyBg, out bool isCorridor) ||
            room == null || bgContainer == null || journeyBg == null)
        {
            return;
        }

        float lightsOut = lit ? 0.0f : 1.0f;
        if (isCorridor)
        {
            foreach (string childName in new[]
                     {
                         "CorridorSkybridgeBg",
                         "CorridorSkyCloudsOverlay",
                         "CorridorLightShaftsOverlay",
                         "DistantSpireBeacon",
                     })
            {
                if (journeyBg.GetNodeOrNull<CanvasItem>(childName)?.Material is ShaderMaterial cMat)
                    cMat.SetShaderParameter("lights_out", lightsOut);
            }

            JourneySkyMood mood = journeyBg.HasMeta("journey_corridor_mood")
                ? (JourneySkyMood)(int)journeyBg.GetMeta("journey_corridor_mood")
                : JourneySkyMood.Dusk;
            Color corridorPropTint = GetCorridorPropTint(mood, lit);
            if (journeyBg.GetNodeOrNull<Sprite2D>("CorridorHearth") is { } cHearth)
                cHearth.Modulate = corridorPropTint;
        }
        else
        {
            if (journeyBg.GetNodeOrNull<TextureRect>("CoastalStationBg")?.Material is ShaderMaterial bgMat)
                bgMat.SetShaderParameter("lights_out", lightsOut);
            if (journeyBg.GetNodeOrNull<TextureRect>("OceanWaterOverlay")?.Material is ShaderMaterial seaMat)
                seaMat.SetShaderParameter("lights_out_dim", lit ? 0.0f : 0.60f);
            if (journeyBg.GetNodeOrNull<TextureRect>("CoastalAtmosphereOverlay")?.Material is ShaderMaterial atmoMat)
                atmoMat.SetShaderParameter("lights_out", lightsOut);
            if (journeyBg.GetNodeOrNull<TextureRect>("DistantSeaBeacon")?.Material is ShaderMaterial distBeaconMat)
                distBeaconMat.SetShaderParameter("lights_out", lightsOut);
            if (journeyBg.GetNodeOrNull<TextureRect>("SemaphoreSignalLamp")?.Material is ShaderMaterial semLampMat)
                semLampMat.SetShaderParameter("lights_out", lightsOut);

            Color propTint = lit ? Colors.White : new Color(0.66f, 0.74f, 0.88f, 1.0f);
            if (journeyBg.GetNodeOrNull<Sprite2D>("StationHearth") is { } hearth)
                hearth.Modulate = propTint;
            if (journeyBg.GetNodeOrNull<Sprite2D>("StationBench") is { } bench)
                bench.Modulate = propTint;
        }

        float lightActive = lit ? 1.0f : 0.0f;
        foreach (NRestSiteCharacter ch in room.Characters)
        {
            if (ch == null || !GodotObject.IsInstanceValid(ch))
                continue;

            if (ch.GetNodeOrNull<Node2D>(CustomActorRootName) is { } actorRoot)
            {
                if (actorRoot.GetNodeOrNull<Sprite2D>(CustomActorSpriteName)?.Material is ShaderMaterial actorMat)
                    actorMat.SetShaderParameter("light_active", lightActive);
                if (actorRoot.GetNodeOrNull<Sprite2D>(NecroFireName)?.Material is ShaderMaterial necroFireMat)
                    necroFireMat.SetShaderParameter("light_active", lightActive);

                if (actorRoot.GetNodeOrNull<Node2D>(OstyRootName) is { } ostyRoot)
                {
                    if (ostyRoot.GetNodeOrNull<Sprite2D>(OstySpriteName)?.Material is ShaderMaterial ostyMat)
                        ostyMat.SetShaderParameter("light_active", lightActive);
                    if (ostyRoot.GetNodeOrNull<Sprite2D>(OstyFireName)?.Material is ShaderMaterial ostyFireMat)
                        ostyFireMat.SetShaderParameter("light_active", lightActive);
                }

                // Soften vanilla's harsh flat DarkGray crush on the character container so our bespoke
                // shader twilight tint & living soul-fire stay cohesive with the moonlit station backdrop.
                if (ch.GetParent() is Control parentCtrl && parentCtrl.GetParent() == bgContainer)
                {
                    parentCtrl.Modulate = lit ? Colors.White : new Color(0.92f, 0.95f, 1.0f, 1.0f);
                }
            }
        }
    }

    /// <summary>
    /// Sets deterministic animation time on the sea shader, flickering firelight pools, all character idle shaders,
    /// and live Necrobinder/Osty blue soul-fire shaders for reproducible native probe captures &amp; seamless 4.0s GIFs.
    /// </summary>
    public static void SetDeterministicPreviewTime(NRestSiteRoom? room, float timeSec)
    {
        if (!TryFindJourneyBg(room, out _, out Control? journeyBg, out bool isCorridor) ||
            room == null || journeyBg == null)
        {
            return;
        }

        string[] bgChildNames = isCorridor
            ? ["CorridorSkybridgeBg", "CorridorSkyCloudsOverlay", "CorridorLightShaftsOverlay", "DistantSpireBeacon"]
            : ["CoastalStationBg", "OceanWaterOverlay", "CoastalAtmosphereOverlay", "DistantSeaBeacon", "SemaphoreSignalLamp"];
        foreach (string bgChildName in bgChildNames)
        {
            if (journeyBg.GetNodeOrNull<CanvasItem>(bgChildName)?.Material is ShaderMaterial bgShaderMat)
            {
                bgShaderMat.SetShaderParameter("time_sec", timeSec);
            }
        }

        if (journeyBg?.GetNodeOrNull<Control>("%RestSiteLighting") is { } lighting)
        {
            foreach (Node child in lighting.GetChildren())
            {
                if (child is CanvasItem ci && ci.Material is ShaderMaterial glowMat)
                {
                    glowMat.SetShaderParameter("time_sec", timeSec);
                }
            }
        }

        foreach (NRestSiteCharacter ch in room.Characters)
        {
            if (ch?.GetNodeOrNull<Node2D>(CustomActorRootName) is not { } actorRoot)
                continue;

            if (actorRoot.GetNodeOrNull<Sprite2D>(CustomActorSpriteName)?.Material is ShaderMaterial mat)
                mat.SetShaderParameter("time_sec", timeSec);
            if (actorRoot.GetNodeOrNull<Sprite2D>(NecroFireName)?.Material is ShaderMaterial nfMat)
                nfMat.SetShaderParameter("time_sec", timeSec);

            if (actorRoot.GetNodeOrNull<Node2D>(OstyRootName) is { } ostyRoot)
            {
                if (ostyRoot.GetNodeOrNull<Sprite2D>(OstySpriteName)?.Material is ShaderMaterial om)
                    om.SetShaderParameter("time_sec", timeSec);
                if (ostyRoot.GetNodeOrNull<Sprite2D>(OstyFireName)?.Material is ShaderMaterial ofMat)
                    ofMat.SetShaderParameter("time_sec", timeSec);
            }
        }
    }

    private static void ApplyBespokeActorVisual(
        NRestSiteCharacter ch,
        JourneyActorArchetype archetype,
        ActorSlotSpec slot,
        float phaseOffset,
        bool isCorridor)
    {
        Texture2D? tex = LoadTexture(slot.TexturePath!);
        if (tex == null)
            return;

        // 1. Hide vanilla SpineSprite children & helpers without freeing them so vanilla HideFlameGlow() stays safe.
        foreach (Node child in ch.GetChildren())
        {
            if (child is Node2D n2d &&
                (string.Equals(n2d.GetClass(), "SpineSprite", StringComparison.Ordinal) ||
                 n2d.Name == "OstyRightAnchor"))
            {
                n2d.Visible = false;
            }
            else if (child is Sprite2D sp)
            {
                sp.Visible = false;
            }
        }

        // 2. Compute effective scale from NRestSiteCharacter local space to viewport pixels
        float parentScaleY = ch.GetParent() is Control pc && MathF.Abs(pc.Scale.Y) > 0.001f ? MathF.Abs(pc.Scale.Y) : 0.5f;
        float charScaleY = MathF.Abs(ch.Scale.Y) > 0.001f ? MathF.Abs(ch.Scale.Y) : 0.760006f;
        float combinedScale = parentScaleY * charScaleY;
        float invScale = 1.0f / MathF.Max(combinedScale, 0.05f);

        float texW = MathF.Max(1f, tex.GetWidth());
        float texH = MathF.Max(1f, tex.GetHeight());
        float spriteScale = (slot.TargetHeightPx / texH) * invScale;
        float localW = texW * spriteScale;
        float localH = texH * spriteScale;

        // 3. Build bespoke actor container at child index 0 (behind ControlRoot / ThoughtBubbles / SelectionReticle)
        var actorRoot = new Node2D
        {
            Name = CustomActorRootName,
            Position = Vector2.Zero,
        };

        // Dual-layer grounded contact shadow (soft ambient penumbra + crisp dark contact core!)
        AddDualContactShadow(
            actorRoot,
            "ContactShadow",
            new Vector2(slot.ShadowOffsetX * invScale, slot.ShadowOffsetY * invScale),
            slot.ShadowRadiusX * invScale,
            slot.ShadowRadiusY * invScale,
            slot.ShadowAlpha,
            rotationRad: (archetype == JourneyActorArchetype.Defect && !isCorridor) ? -0.26f : 0f);

        // Secondary grounded contact shadow under Defect's draped/billowing teal cloak
        if (archetype == JourneyActorArchetype.Defect)
        {
            float dr = slot.TargetHeightPx / (isCorridor ? 224f : 198f);
            if (isCorridor)
            {
                // Soft faint airborne breeze shadow on the flat balcony below the horizontal streaming cape
                AddDualContactShadow(
                    actorRoot,
                    "DefectCapeShadow",
                    new Vector2(46f * dr * invScale, -16f * dr * invScale),
                    52f * dr * invScale,
                    11f * dr * invScale,
                    0.22f,
                    rotationRad: 0.0f);
            }
            else
            {
                AddDualContactShadow(
                    actorRoot,
                    "DefectCapeShadow",
                    new Vector2(46f * dr * invScale, -46f * dr * invScale),
                    50f * dr * invScale,
                    14f * dr * invScale,
                    0.56f,
                    rotationRad: 0.14f);
            }
        }

        // Soft vertical stone-corner ambient occlusion behind Corridor Silent so her left shoulder, back cloak,
        // and propped-back left bare foot weld physically onto the shaded limestone pillar return face.
        if (isCorridor && archetype == JourneyActorArchetype.Silent)
        {
            AddSilentPillarContactAo(actorRoot, slot, invScale);
        }

        // Extra tight shadow directly beneath Regent's curled terracotta minion in front-right of the stone throne!
        if (archetype == JourneyActorArchetype.Regent)
        {
            float mr = isCorridor ? (slot.TargetHeightPx / 302f) : 1.0f;
            AddDualContactShadow(
                actorRoot,
                "MinionShadow",
                new Vector2((isCorridor ? 62f * mr : 44f) * invScale, (isCorridor ? -6f * mr : -4f) * invScale),
                (isCorridor ? 28f * mr : 32f) * invScale,
                (isCorridor ? 9f * mr : 11f) * invScale,
                0.78f);
        }

        // Osty floating skeletal hand + wrist soul-fire sits slightly behind Necrobinder's cloak hem
        if (archetype == JourneyActorArchetype.Necrobinder)
        {
            AttachOstyBehindNecrobinder(actorRoot, slot, invScale, phaseOffset, isCorridor);
        }

        ShaderMaterial? actorMat = CreateActorShaderMaterial(
            slot,
            phaseOffset,
            capeWindStrength: archetype == JourneyActorArchetype.Defect ? (isCorridor ? 1.15f : 1.05f) : 0.0f);
        if (actorMat != null && isCorridor && archetype == JourneyActorArchetype.Defect)
        {
            // Calibrated to broad/squat 3/4 rear-view Corridor char_defect.png (684x610): right outward brass arm
            // and 3-prong claw end at u=0.724, v>=0.451; free-flying 3-tail teal cape streams right across
            // u=[0.57..0.947] (upper cowl above v=0.426) with 0.0px bending on the rigid brass arm & claw!
            actorMat.SetShaderParameter("cape_start_u", 0.57f);
            actorMat.SetShaderParameter("cape_body_u0", 0.728f);
            actorMat.SetShaderParameter("cape_body_u1", 0.758f);
            actorMat.SetShaderParameter("cape_cowl_v0", 0.426f);
            actorMat.SetShaderParameter("cape_cowl_v1", 0.366f);
            actorMat.SetShaderParameter("cape_spine_abc", new Vector3(0.37f, 0.14f, 0.04f));
        }
        bool leanSilentOnPillar = isCorridor && archetype == JourneyActorArchetype.Silent;
        var sprite = new Sprite2D
        {
            Name = CustomActorSpriteName,
            Texture = tex,
            Centered = true,
            // Pivot Corridor Silent around her standing foot (0, 0) so -6.5 deg tilts her upper shoulder LEFT into the stone pillar!
            Position = leanSilentOnPillar ? Vector2.Zero : new Vector2(0f, -localH * 0.5f),
            Offset = leanSilentOnPillar ? new Vector2(0f, -texH * 0.5f) : Vector2.Zero,
            RotationDegrees = leanSilentOnPillar ? -6.5f : 0f,
            Scale = new Vector2(spriteScale, spriteScale),
            // Settle Silent slightly deeper into the cool shaded pillar alcove so she harmonizes with the twilight shelter.
            Modulate = archetype == JourneyActorArchetype.Silent
                ? new Color(isCorridor ? 0.76f : 0.78f, isCorridor ? 0.80f : 0.81f, isCorridor ? 0.86f : 0.87f, 1.0f)
                : Colors.White,
            Material = actorMat,
        };
        actorRoot.AddChild(sprite);

        // Necrobinder's live skull soul-fire crowns the TOP of her cranium — strictly ABOVE ActorSprite!
        if (archetype == JourneyActorArchetype.Necrobinder)
        {
            AttachNecrobinderHeadSoulFireAndWisps(actorRoot, slot, spriteScale, invScale, phaseOffset, isCorridor);
        }

        ch.AddChild(actorRoot);
        ch.MoveChild(actorRoot, 0);

        // 4. Normalize ControlRoot & align Hitbox / SelectionReticle / ThoughtBubbles tightly around actor
        if (ch.GetNodeOrNull<Control>("ControlRoot") is { } controlRoot)
        {
            controlRoot.Position = Vector2.Zero;
            controlRoot.Scale = new Vector2(
                MathF.Abs(controlRoot.Scale.X) > 0.001f ? MathF.Abs(controlRoot.Scale.X) : 1f,
                MathF.Abs(controlRoot.Scale.Y) > 0.001f ? MathF.Abs(controlRoot.Scale.Y) : 1f);

            float leftExtra = (archetype == JourneyActorArchetype.Necrobinder && isCorridor) ? 132f * invScale : 0f;
            float rightExtra = (archetype == JourneyActorArchetype.Necrobinder && !isCorridor) ? 148f * invScale : 0f;
            float halfW = localW * 0.46f;
            float padTop = localH * (archetype == JourneyActorArchetype.Necrobinder ? 1.24f : 0.98f);
            float padBot = localH * 0.04f;

            if (controlRoot.GetNodeOrNull<Control>("Hitbox") is { } hitbox)
            {
                hitbox.OffsetLeft = -halfW - leftExtra;
                hitbox.OffsetRight = halfW + rightExtra;
                hitbox.OffsetTop = -padTop;
                hitbox.OffsetBottom = padBot;
            }

            if (controlRoot.GetNodeOrNull<Control>("SelectionReticle") is { } reticle)
            {
                reticle.OffsetLeft = (-halfW - leftExtra) * 1.06f;
                reticle.OffsetRight = (halfW + rightExtra) * 1.06f;
                reticle.OffsetTop = -padTop * 1.04f;
                reticle.OffsetBottom = padBot * 1.15f;
            }

            float bubbleY = -localH * 0.96f;
            if (controlRoot.GetNodeOrNull<Control>("ThoughtBubbleLeft") is { } leftBubble)
            {
                leftBubble.OffsetLeft = -halfW * 0.72f;
                leftBubble.OffsetRight = -halfW * 0.72f;
                leftBubble.OffsetTop = bubbleY;
                leftBubble.OffsetBottom = bubbleY;
            }

            if (controlRoot.GetNodeOrNull<Control>("ThoughtBubbleRight") is { } rightBubble)
            {
                rightBubble.OffsetLeft = halfW * 0.72f + rightExtra * 0.45f;
                rightBubble.OffsetRight = halfW * 0.72f + rightExtra * 0.45f;
                rightBubble.OffsetTop = bubbleY;
                rightBubble.OffsetBottom = bubbleY;
            }
        }
    }

    private static void AttachOstyBehindNecrobinder(
        Node2D actorRoot,
        ActorSlotSpec slot,
        float invScale,
        float phaseOffset,
        bool isCorridor)
    {
        float heightRatio = slot.TargetHeightPx / (isCorridor ? 242f : 216f);

        // Osty chunky skeletal hand + dedicated drop shadow + LIVE animated wrist soul-fire!
        Texture2D? ostyTex = LoadTexture(isCorridor ? CorridorOstyTexturePath : OstyTexturePath);
        if (ostyTex == null)
            return;

        float ostyTargetH = (isCorridor ? 74f : 88f) * heightRatio;
        float ostyScale = (ostyTargetH / MathF.Max(1f, ostyTex.GetHeight())) * invScale;
        float ostyLocalH = ostyTex.GetHeight() * ostyScale;
        // On Corridor, Osty rests cozy behind-left of standing Necrobinder warming beside the campfire
        Vector2 ostyAnchor = isCorridor
            ? new Vector2(-102f * heightRatio * invScale, -24f * heightRatio * invScale)
            : new Vector2(102f * heightRatio * invScale, -62f * heightRatio * invScale);

        // Soft drop shadow directly underneath Osty's bone hand
        AddDualContactShadow(
            actorRoot,
            "OstyShadow",
            ostyAnchor + new Vector2(0f, (isCorridor ? 2f : 6f) * heightRatio * invScale),
            (isCorridor ? 48f : 56f) * heightRatio * invScale,
            (isCorridor ? 14f : 16f) * heightRatio * invScale,
            isCorridor ? 0.72f : 0.64f);

        var ostyRoot = new Node2D
        {
            Name = OstyRootName,
            Position = ostyAnchor,
        };

        // For Corridor char_osty.png (340x295), dark void-navy wrist cuff opens upper-left at px (83.5, 56.4)
        Vector2 ostyFirePos = isCorridor
            ? new Vector2(-62f * ostyScale, -290f * ostyScale)
            : new Vector2(25f * ostyScale, -ostyLocalH * 1.08f);

        var ostyAura = new Sprite2D
        {
            Name = "OstySoulAura",
            Texture = GetSoulAuraTexture(),
            Position = ostyFirePos,
            Scale = new Vector2(0.80f * heightRatio * invScale, 0.68f * heightRatio * invScale),
            Modulate = new Color(0.20f, 0.72f, 1.0f, 0.30f),
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        ostyRoot.AddChild(ostyAura);

        Texture2D? ostyFireShape = LoadTexture(OstyFireShapePath);
        if (ostyFireShape != null)
        {
            ShaderMaterial? ofMat = CreateSoulFireShaderMaterial(
                phaseOffset + 1.45f,
                breezeLean: isCorridor ? 0.16f : 0.14f,
                intensity: 1.08f,
                baseFadeBot: isCorridor ? 0.80f : 0.96f,
                baseFadeTop: isCorridor ? 0.56f : 0.80f,
                coreMaskTop: 0.34f,
                coreMaskBot: 0.86f);
            float oFireScale = ((isCorridor ? 160f : 148f) * heightRatio / MathF.Max(1f, ostyFireShape.GetHeight())) * invScale;
            var ostyFire = new Sprite2D
            {
                Name = OstyFireName,
                Texture = ostyFireShape,
                Centered = true,
                Position = ostyFirePos,
                Rotation = isCorridor ? 0.14f : 0.06f,
                Scale = new Vector2(oFireScale * 0.90f, oFireScale * 1.08f),
                Material = ofMat,
            };
            ostyRoot.AddChild(ostyFire);
        }

        ActorSlotSpec ostySlot = slot with
        {
            BreathAmp = 0.0115f, // Gentle hovering float bob for Osty!
            BreezeAmp = 0.0038f,
            RimDir = new Vector2(0.15f, -0.98f),
            RimStrength = 0.24f,
            BounceStrength = 0.10f,
        };
        var ostySprite = new Sprite2D
        {
            Name = OstySpriteName,
            Texture = ostyTex,
            Centered = true,
            Position = new Vector2(0f, -ostyLocalH * 0.5f),
            Scale = new Vector2(ostyScale, ostyScale),
            Material = CreateActorShaderMaterial(ostySlot, phaseOffset + 1.8f, anchorBottomY: 1.0f),
        };
        ostyRoot.AddChild(ostySprite);

        actorRoot.AddChild(ostyRoot);
    }

    private static void AttachNecrobinderHeadSoulFireAndWisps(
        Node2D actorRoot,
        ActorSlotSpec slot,
        float necroSpriteScale,
        float invScale,
        float phaseOffset,
        bool isCorridor)
    {
        float heightRatio = slot.TargetHeightPx / (isCorridor ? 242f : 216f);

        // 1. Live animated vanilla `vfx_stepped_shader_fire_dark` soul-fire crowning Necrobinder's head,
        //    strictly ABOVE ActorSprite with a gradual transparent-to-deepening upward fade across her skull:
        //    lower bone cranium remains clearly readable -> smoothly darkens upward into mottled midnight-black
        //    & vibrant cobalt/electric-blue flames (`OuterColor = (0.17, 0.613, 1.0)`) rising tall into the breeze!
        //    `necro_fire_shape.png` (500x500) teardrop sits +25px right of canvas center -> compensated via Offset.X = -24.
        //    Standing Corridor char_necrobinder.png (295x600): skull center at px (104.5, 68.3) -> local (-43, -524) * scale.
        Vector2 skullCrownAnchor = isCorridor
            ? new Vector2(-43f * necroSpriteScale, -524f * necroSpriteScale)
            : new Vector2(12f * necroSpriteScale, -226f * necroSpriteScale);
        var necroAura = new Sprite2D
        {
            Name = "NecroSoulAura",
            Texture = GetSoulAuraTexture(),
            Position = skullCrownAnchor + new Vector2(12f * necroSpriteScale, (isCorridor ? -105f : -56f) * necroSpriteScale),
            Scale = new Vector2(0.88f * heightRatio * invScale, 0.82f * heightRatio * invScale),
            Modulate = new Color(0.17f, 0.61f, 1.0f, 0.22f),
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        actorRoot.AddChild(necroAura);

        Texture2D? necroFireShape = LoadTexture(NecroFireShapePath);
        if (necroFireShape != null)
        {
            ShaderMaterial? nfMat = CreateSoulFireShaderMaterial(
                phaseOffset,
                breezeLean: 0.20f,
                intensity: 1.08f,
                baseFadeBot: 0.83f,
                baseFadeTop: 0.54f,
                coreMaskTop: 0.38f,
                coreMaskBot: 0.84f);
            float fireScale = ((isCorridor ? 204f : 224f) * heightRatio / MathF.Max(1f, necroFireShape.GetHeight())) * invScale;
            var necroFire = new Sprite2D
            {
                Name = NecroFireName,
                Texture = necroFireShape,
                Centered = true,
                Position = skullCrownAnchor,
                Offset = new Vector2(-24f, -necroFireShape.GetHeight() * 0.29f),
                Rotation = isCorridor ? 0.20f : 0.24f,
                Scale = new Vector2(fireScale * 0.80f, fireScale * 1.14f),
                Material = nfMat,
            };
            actorRoot.AddChild(necroFire);
        }

        // 2. Subtle rising spectral cyan soul-wisps drifting off Necrobinder & Osty in the coastal breeze
        Texture2D? dotTex = LoadTexture(DotParticlePath);
        if (dotTex != null)
        {
            var ramp = new Gradient
            {
                Offsets = [0.0f, 0.28f, 0.78f, 1.0f],
                Colors =
                [
                    new Color(0.24f, 0.76f, 1.0f, 0.0f),
                    new Color(0.32f, 0.82f, 1.0f, 0.85f),
                    new Color(0.12f, 0.44f, 0.92f, 0.45f),
                    new Color(0.06f, 0.20f, 0.55f, 0.0f),
                ],
            };
            var wisps = new CpuParticles2D
            {
                Name = "SoulFireWisps",
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                Position = new Vector2((isCorridor ? -46f : 46f) * heightRatio * invScale, (isCorridor ? -212f : -196f) * heightRatio * invScale),
                Amount = 16,
                Texture = dotTex,
                Lifetime = 2.6,
                Preprocess = 2.0,
                LocalCoords = true,
                EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
                EmissionRectExtents = new Vector2(64f * heightRatio * invScale, 28f * heightRatio * invScale),
                Direction = new Vector2(0.45f, -1.0f),
                Spread = 28.0f,
                Gravity = new Vector2(18f * invScale, -22f * invScale),
                InitialVelocityMin = 14f * invScale,
                InitialVelocityMax = 34f * invScale,
                ScaleAmountMin = 0.022f * invScale,
                ScaleAmountMax = 0.052f * invScale,
                ColorRamp = ramp,
            };
            actorRoot.AddChild(wisps);
        }
    }

    private static void AddDualContactShadow(
        Node2D parent,
        string baseName,
        Vector2 position,
        float radiusX,
        float radiusY,
        float alpha,
        float rotationRad = 0f)
    {
        var wide = new Sprite2D
        {
            Name = baseName + "Wide",
            Texture = GetWideShadowTexture(),
            Position = position,
            Rotation = rotationRad,
            Scale = new Vector2((radiusX * 2.15f) / 256f, (radiusY * 2.15f) / 128f),
            Modulate = new Color(1f, 1f, 1f, alpha * 0.72f),
        };
        parent.AddChild(wide);

        var core = new Sprite2D
        {
            Name = baseName + "Core",
            Texture = GetCoreShadowTexture(),
            Position = position + new Vector2(0f, -radiusY * 0.06f),
            Rotation = rotationRad,
            Scale = new Vector2((radiusX * 1.48f) / 128f, (radiusY * 1.38f) / 64f),
            Modulate = new Color(1f, 1f, 1f, MathF.Min(0.95f, alpha * 0.94f)),
        };
        parent.AddChild(core);
    }

    private static void AddSilentPillarContactAo(Node2D parent, ActorSlotSpec slot, float invScale)
    {
        float hr = slot.TargetHeightPx / 224f;
        float aoW = 42f * hr * invScale;
        float aoH = 178f * hr * invScale;
        // Left edge of the AO strip aligns right on Pillar 3's vertical stone corner (x=1522 -> dx=-48px at h=224),
        // stopping strictly at the bevel so shadow falls ONLY on the shaded perpendicular limestone return wall!
        var wallAo = new Sprite2D
        {
            Name = "PillarContactAo",
            Texture = GetWallContactAoTexture(),
            Centered = false,
            Position = new Vector2(-47f * hr * invScale, -186f * hr * invScale),
            Scale = new Vector2(aoW / 64f, aoH / 192f),
            Modulate = new Color(1f, 1f, 1f, 0.54f),
        };
        parent.AddChild(wallAo);

        // Tighter secondary contact patch right behind her propped-back left bare foot on the stone pedestal
        var footWallAo = new Sprite2D
        {
            Name = "PillarFootContactAo",
            Texture = GetCoreShadowTexture(),
            Position = new Vector2(-34f * hr * invScale, -56f * hr * invScale),
            Scale = new Vector2((24f * hr * invScale) / 128f, (42f * hr * invScale) / 64f),
            Modulate = new Color(1f, 1f, 1f, 0.42f),
        };
        parent.AddChild(footWallAo);
    }

    private static ImageTexture GetWallContactAoTexture()
    {
        if (_cachedWallContactAoTexture != null && GodotObject.IsInstanceValid(_cachedWallContactAoTexture))
            return _cachedWallContactAoTexture;

        const int w = 64;
        const int h = 192;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            // Smooth vertical envelope fading out cleanly above her shoulder and just above the floor baseboard
            float vTop = Math.Clamp(v / 0.16f, 0f, 1f);
            float vBot = Math.Clamp((1f - v) / 0.14f, 0f, 1f);
            float vy = (vTop * vTop * (3f - 2f * vTop)) * (vBot * vBot * (3f - 2f * vBot));
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                // Crisp 2-3px soft bevel along the vertical stone corner (u=0), wide gentle decay rightward onto the wall
                float leftEdge = Math.Clamp(u / 0.08f, 0f, 1f);
                leftEdge = leftEdge * leftEdge * (3f - 2f * leftEdge);
                float rightFalloff = MathF.Pow(Math.Clamp(1f - u, 0f, 1f), 1.65f);
                float alpha = leftEdge * rightFalloff * vy;
                img.SetPixel(x, y, new Color(0.05f, 0.06f, 0.10f, alpha));
            }
        }

        _cachedWallContactAoTexture = ImageTexture.CreateFromImage(img);
        return _cachedWallContactAoTexture;
    }

    private static ShaderMaterial? CreateActorShaderMaterial(
        ActorSlotSpec slot,
        float phaseOffset,
        float anchorBottomY = 0.92f,
        float capeWindStrength = 0.0f)
    {
        _cachedActorShader ??= ResourceLoader.Exists(ActorShaderPath)
            ? ResourceLoader.Load<Shader>(ActorShaderPath, null, ResourceLoader.CacheMode.Reuse)
            : null;
        if (_cachedActorShader == null || !GodotObject.IsInstanceValid(_cachedActorShader))
            return null;

        var mat = new ShaderMaterial { Shader = _cachedActorShader };
        mat.SetShaderParameter("time_sec", -1.0f);
        mat.SetShaderParameter("phase_offset", phaseOffset);
        mat.SetShaderParameter("breath_amp", slot.BreathAmp);
        mat.SetShaderParameter("breath_speed", 1.5707963f); // Exact 4.0s loop harmonic
        mat.SetShaderParameter("breeze_amp", slot.BreezeAmp);
        mat.SetShaderParameter("breeze_speed", 1.5707963f);
        mat.SetShaderParameter("anchor_bottom_y", anchorBottomY);
        mat.SetShaderParameter("light_active", 1.0f);
        mat.SetShaderParameter("cape_wind_strength", capeWindStrength);
        mat.SetShaderParameter("rim_dir", slot.RimDir);
        mat.SetShaderParameter("rim_tint", slot.RimTint);
        mat.SetShaderParameter("rim_strength", slot.RimStrength);
        mat.SetShaderParameter("bounce_tint", slot.BounceTint);
        mat.SetShaderParameter("bounce_strength", slot.BounceStrength);
        return mat;
    }

    private static ShaderMaterial? CreateSoulFireShaderMaterial(
        float phaseOffset,
        float breezeLean,
        float intensity,
        float baseFadeBot = 0.90f,
        float baseFadeTop = 0.56f,
        float coreMaskTop = 0.36f,
        float coreMaskBot = 0.88f)
    {
        _cachedSoulFireShader ??= ResourceLoader.Exists(SoulFireShaderPath)
            ? ResourceLoader.Load<Shader>(SoulFireShaderPath, null, ResourceLoader.CacheMode.Reuse)
            : null;
        if (_cachedSoulFireShader == null || !GodotObject.IsInstanceValid(_cachedSoulFireShader))
            return null;

        var mat = new ShaderMaterial { Shader = _cachedSoulFireShader };
        if (LoadTexture(FireNoise1Path) is { } n1)
            mat.SetShaderParameter("noise_tex_1", n1);
        if (LoadTexture(FireNoise2Path) is { } n2)
            mat.SetShaderParameter("noise_tex_2", n2);
        if (LoadTexture(FireDistortPath) is { } dt)
            mat.SetShaderParameter("distort_tex", dt);

        mat.SetShaderParameter("time_sec", -1.0f);
        mat.SetShaderParameter("phase_offset", phaseOffset);
        // Exact vanilla `necrobinder_rest_site.tscn` OuterColor & InnerColor
        mat.SetShaderParameter("outer_color", new Color(0.17f, 0.6127f, 1.0f, 1.0f));
        mat.SetShaderParameter("inner_color", new Color(0.0f, 0.0373f, 0.08f, 1.0f));
        mat.SetShaderParameter("breeze_lean", breezeLean);
        mat.SetShaderParameter("flame_intensity", intensity);
        mat.SetShaderParameter("light_active", 1.0f);
        mat.SetShaderParameter("base_fade_bot", baseFadeBot);
        mat.SetShaderParameter("base_fade_top", baseFadeTop);
        mat.SetShaderParameter("core_mask_top", coreMaskTop);
        mat.SetShaderParameter("core_mask_bot", coreMaskBot);
        return mat;
    }

    private static Texture2D? LoadTexture(string path)
    {
        if (TextureCache.TryGetValue(path, out Texture2D? cached) && cached != null && GodotObject.IsInstanceValid(cached))
            return cached;

        if (!ResourceLoader.Exists(path))
            return null;

        Texture2D? loaded = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        if (loaded != null && GodotObject.IsInstanceValid(loaded))
            TextureCache[path] = loaded;
        return loaded;
    }

    private static GradientTexture2D GetWideShadowTexture()
    {
        if (_cachedWideShadowTexture != null && GodotObject.IsInstanceValid(_cachedWideShadowTexture))
            return _cachedWideShadowTexture;

        var grad = new Gradient
        {
            Offsets = [0.0f, 0.55f, 1.0f],
            Colors = [new Color(0.02f, 0.04f, 0.08f, 0.72f), new Color(0.02f, 0.04f, 0.08f, 0.28f), new Color(0.02f, 0.04f, 0.08f, 0f)],
        };
        _cachedWideShadowTexture = new GradientTexture2D
        {
            Gradient = grad,
            Width = 256,
            Height = 128,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0.0f),
        };
        return _cachedWideShadowTexture;
    }

    private static GradientTexture2D GetCoreShadowTexture()
    {
        if (_cachedCoreShadowTexture != null && GodotObject.IsInstanceValid(_cachedCoreShadowTexture))
            return _cachedCoreShadowTexture;

        var grad = new Gradient
        {
            Offsets = [0.0f, 0.45f, 1.0f],
            Colors = [new Color(0.01f, 0.02f, 0.05f, 0.88f), new Color(0.01f, 0.02f, 0.05f, 0.40f), new Color(0.01f, 0.02f, 0.05f, 0f)],
        };
        _cachedCoreShadowTexture = new GradientTexture2D
        {
            Gradient = grad,
            Width = 128,
            Height = 64,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0.0f),
        };
        return _cachedCoreShadowTexture;
    }

    private static GradientTexture2D GetSoulAuraTexture()
    {
        if (_cachedSoulAuraTexture != null && GodotObject.IsInstanceValid(_cachedSoulAuraTexture))
            return _cachedSoulAuraTexture;

        var grad = new Gradient
        {
            Offsets = [0.0f, 0.45f, 0.90f, 1.0f],
            Colors =
            [
                new Color(0.28f, 0.78f, 1.0f, 0.85f),
                new Color(0.14f, 0.52f, 0.95f, 0.34f),
                new Color(0.06f, 0.28f, 0.72f, 0.0f),
                new Color(0.0f, 0.0f, 0.0f, 0.0f),
            ],
        };
        _cachedSoulAuraTexture = new GradientTexture2D
        {
            Gradient = grad,
            Width = 128,
            Height = 128,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0.0f),
        };
        return _cachedSoulAuraTexture;
    }

    private static JourneyActorArchetype ClassifyCharacter(CharacterModel? model) => model switch
    {
        Ironclad => JourneyActorArchetype.Ironclad,
        Silent => JourneyActorArchetype.Silent,
        Defect => JourneyActorArchetype.Defect,
        Necrobinder => JourneyActorArchetype.Necrobinder,
        Regent => JourneyActorArchetype.Regent,
        _ => JourneyActorArchetype.OtherModded,
    };

    private static ActorSlotSpec ResolveSlot(JourneyActorArchetype archetype, int rank, bool isCorridor)
    {
        ActorSlotSpec[] table = isCorridor
            ? archetype switch
            {
                JourneyActorArchetype.Ironclad => CorridorIroncladSlots,
                JourneyActorArchetype.Silent => CorridorSilentSlots,
                JourneyActorArchetype.Defect => CorridorDefectSlots,
                JourneyActorArchetype.Necrobinder => CorridorNecrobinderSlots,
                JourneyActorArchetype.Regent => CorridorRegentSlots,
                _ => CorridorModdedFallbackSlots,
            }
            : archetype switch
            {
                JourneyActorArchetype.Ironclad => IroncladSlots,
                JourneyActorArchetype.Silent => SilentSlots,
                JourneyActorArchetype.Defect => DefectSlots,
                JourneyActorArchetype.Necrobinder => NecrobinderSlots,
                JourneyActorArchetype.Regent => RegentSlots,
                _ => ModdedFallbackSlots,
            };

        if (rank < table.Length)
            return table[rank];

        int overflow = rank - table.Length;
        ActorSlotSpec baseSpec = table[overflow % table.Length];
        float dx = ((overflow % 2) == 0 ? -1f : 1f) * (58f + (overflow / 2) * 34f);
        float dy = -26f - (overflow / 2) * 22f;
        float clampedX = Math.Clamp(baseSpec.ViewportAnchor.X + dx, 180f, 1810f);
        float clampedY = Math.Clamp(baseSpec.ViewportAnchor.Y + dy, 480f, 1020f);
        float scaleMul = Math.Clamp(1.0f - (overflow + 1) * 0.06f, 0.72f, 0.95f);
        return baseSpec with
        {
            ViewportAnchor = new Vector2(clampedX, clampedY),
            TargetHeightPx = baseSpec.TargetHeightPx * scaleMul,
        };
    }

    private static Vector2 ConvertBgLocalToParentLocal(Control bgContainer, Node? parent, Vector2 bgLocalPos)
    {
        if (parent == null || parent == bgContainer)
            return bgLocalPos;

        var chain = new List<Node>();
        Node? cursor = parent;
        while (cursor != null && cursor != bgContainer)
        {
            chain.Add(cursor);
            cursor = cursor.GetParent();
        }

        Vector2 local = bgLocalPos;
        for (int i = chain.Count - 1; i >= 0; i--)
        {
            if (chain[i] is Control ctrl)
            {
                float sx = MathF.Abs(ctrl.Scale.X) > 0.0001f ? ctrl.Scale.X : 1f;
                float sy = MathF.Abs(ctrl.Scale.Y) > 0.0001f ? ctrl.Scale.Y : 1f;
                local = new Vector2((local.X - ctrl.Position.X) / sx, (local.Y - ctrl.Position.Y) / sy);
            }
            else if (chain[i] is Node2D n2d)
            {
                float sx = MathF.Abs(n2d.Scale.X) > 0.0001f ? n2d.Scale.X : 1f;
                float sy = MathF.Abs(n2d.Scale.Y) > 0.0001f ? n2d.Scale.Y : 1f;
                local = new Vector2((local.X - n2d.Position.X) / sx, (local.Y - n2d.Position.Y) / sy);
            }
        }

        return local;
    }

    private static bool IsCharacterFlipped(NRestSiteCharacter ch)
    {
        if (ch.GetNodeOrNull<Control>("ControlRoot") is { } controlRoot)
            return controlRoot.Scale.X < 0f;

        foreach (Node child in ch.GetChildren())
        {
            if (child is Node2D n2d && string.Equals(n2d.GetClass(), "SpineSprite", StringComparison.Ordinal))
                return n2d.Scale.X < 0f;
        }

        return false;
    }
}

[HarmonyPatch(typeof(NRestSiteRoom), "ExtinguishFireIfAble")]
internal static class JourneyRestSiteExtinguishPatch
{
    private static readonly AccessTools.FieldRef<NRestSiteRoom, Control?> RestSiteLightingRef =
        AccessTools.FieldRefAccess<NRestSiteRoom, Control?>("_restSiteLighting");

    private static void Postfix(NRestSiteRoom __instance)
    {
        Control? lighting = RestSiteLightingRef(__instance);
        bool lit = lighting == null || lighting.Visible;
        JourneyRestSiteLayoutPatch.SyncJourneyLightingState(__instance, lit);
    }
}
