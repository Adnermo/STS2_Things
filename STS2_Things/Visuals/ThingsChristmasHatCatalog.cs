using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Things.Monsters;

namespace STS2_Things.Visuals;

/// <summary>
/// Authoritative seasonal gate (Dec 20 – Jan 5) and per-monster Santa hat placement catalog
/// covering every currently pooled <c>STS2_Things</c> encounter monster and boss (strictly excluding
/// unpooled Act 1 Construct Factory WIP monsters and Journey destructible background props).
/// </summary>
internal static class ThingsChristmasHatCatalog
{
    internal const string ForceEnvVar = "STS2_THINGS_FORCE_SANTA_HAT";

    /// <summary>
    /// Probe-only override used by <c>ChristmasHatProbe</c> to deterministically verify both in-season
    /// and out-of-season behavior regardless of host clock. Normal gameplay leaves this <c>null</c>.
    /// </summary>
    internal static bool? DebugForceEnabledOverride { get; set; }

    public static bool IsDateInChristmasSeason(DateTime localDate) =>
        (localDate.Month == 12 && localDate.Day >= 20) ||
        (localDate.Month == 1 && localDate.Day <= 5);

    public static bool IsSeasonActive()
    {
        if (DebugForceEnabledOverride.HasValue)
            return DebugForceEnabledOverride.Value;

        string? env = System.Environment.GetEnvironmentVariable(ForceEnvVar);
        if (!string.IsNullOrEmpty(env))
        {
            if (env == "1" || env.Equals("true", StringComparison.OrdinalIgnoreCase))
                return true;
            if (env == "0" || env.Equals("false", StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return IsDateInChristmasSeason(DateTime.Now);
    }

    /// <summary>
    /// Returns the Santa hat spec(s) for all standard creature-visual pooled monsters.
    /// Background-driven monumental bosses (<see cref="ThingsCaveGodBody"/>,
    /// <see cref="ThingsAbyssalInkmaw"/>, <see cref="ThingsHumanFaceTowerFace"/>,
    /// <see cref="ThingsSunCelestial"/> / <see cref="ThingsMoonCelestial"/> / <see cref="ThingsEclipseCelestial"/>)
    /// mount their hats directly on their dedicated boss background &amp; Bestiary layout renderers.
    /// </summary>
    public static bool TryGetCreatureSpecs(MonsterModel monster, out ThingsChristmasHatSpec[] specs)
    {
        if (CreatureSpecsByType.TryGetValue(monster.GetType(), out specs!))
            return specs.Length > 0;

        specs = [];
        return false;
    }

    public static bool AttachToCreatureVisuals(MonsterModel monster, NCreatureVisuals visuals)
    {
        if (!IsSeasonActive())
            return false;
        if (!GodotObject.IsInstanceValid(visuals))
            return false;
        if (!TryGetCreatureSpecs(monster, out ThingsChristmasHatSpec[] specs))
            return false;

        // Avoid duplicate attachment if visuals are reused
        if (visuals.GetNodeOrNull<NThingsChristmasHat>("ThingsChristmasHat_0") != null ||
            visuals.GetNodeOrNull<NThingsChristmasHat>("ThingsChristmasHatStatic_0") != null)
        {
            return true;
        }

        Node2D? visualNode = visuals.GetNodeOrNull<Node2D>("%Visuals") ?? visuals.GetNodeOrNull<Node2D>("Visuals");
        if (visualNode == null || !GodotObject.IsInstanceValid(visualNode))
            return false;

        bool attachedAny = false;
        MegaSprite? megaSprite = visuals.SpineBody;
        if ((megaSprite == null || !GodotObject.IsInstanceValid(megaSprite.BoundObject)) &&
            visualNode.IsClass("SpineSprite"))
        {
            megaSprite = new MegaSprite(visualNode);
        }

        for (int i = 0; i < specs.Length; i++)
        {
            ThingsChristmasHatSpec spec = specs[i];
            NThingsChristmasHat? hat;
            if (spec.BoneName == "@static" || megaSprite == null || !GodotObject.IsInstanceValid(megaSprite.BoundObject))
            {
                hat = NThingsChristmasHat.CreateStatic(visuals, visualNode, spec, i);
            }
            else
            {
                hat = NThingsChristmasHat.CreateForSpine(visuals, visualNode, megaSprite, spec, i);
            }

            if (hat != null)
                attachedAny = true;
        }

        return attachedAny;
    }

    // -------------------------------------------------------------------------
    // Authoritative placement catalog for ALL pooled standard creature visuals
    // Calibrated from pooled_rigs_analysis.json and fine-tuned via Vulkan audit
    // -------------------------------------------------------------------------
    private static readonly Dictionary<Type, ThingsChristmasHatSpec[]> CreatureSpecsByType = new()
    {
        // ==================== Act 1 · Overgrowth & Underdocks ====================
        [typeof(ThingsHangingWorm)] =
        [
            new("head", -20f, -26f, 74f, -12f, ThingsChristmasHatVariant.PerkyTall, FallbackBoneName: "curl_body"),
        ],
        [typeof(ThingsHangingCocoon)] =
        [
            new("shell_core", -28f, -12f, 92f, -8f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsBloodwingMoth)] =
        [
            new("head_lower", -4f, -34f, 78f, -6f, ThingsChristmasHatVariant.PerkyTall, FallbackBoneName: "cloak_body"),
        ],
        [typeof(ThingsOriginFogmog)] =
        [
            new("head_pivot", 14f, -116f, 214f, -6f, ThingsChristmasHatVariant.ClassicLeft, RotationFollow: 0.65f, FallbackBoneName: "head"),
        ],
        [typeof(ThingsOriginEyeWithTeeth)] =
        [
            new("eyeball", 0f, -72f, 106f, -8f, ThingsChristmasHatVariant.PerkyTall, RotationFollow: 0.35f, FallbackBoneName: "hover"),
        ],
        [typeof(ThingsScaleBeetle)] =
        [
            new("head", -22f, -94f, 124f, -14f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsSnappingJaxtree)] =
        [
            // Colossal Act 1 Boss Tree: giant festive Santa hat perched squarely on the visible upper crown bough!
            new("trunk_upper", -80f, -280f, 340f, -10f, ThingsChristmasHatVariant.ClassicLeft, RotationFollow: 0.35f, MaxBoneRotDeg: 20f, FallbackBoneName: "bough_center"),
        ],
        [typeof(ThingsLagavulinHatchling)] =
        [
            new("shell_root", 2f, -46f, 108f, -6f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsGravetideSlug)] =
        [
            new("top", -56f, -174f, 138f, -12f, ThingsChristmasHatVariant.ClassicLeft, RotationFollow: 0.70f, FallbackBoneName: "body_upper3"),
        ],
        [typeof(ThingsGravetideCorpseSlug)] =
        [
            new("top", -14f, -38f, 78f, -8f, ThingsChristmasHatVariant.PerkyTall, RotationFollow: 0.70f, FallbackBoneName: "body_upper3"),
        ],
        [typeof(ThingsGravetideSlugCorpse)] =
        [
            new("@static", -14f, -72f, 80f, -12f, ThingsChristmasHatVariant.ClassicRight),
        ],
        [typeof(ThingsSoulRoes)] =
        [
            new("brood_0", 4f, -34f, 88f, -8f, ThingsChristmasHatVariant.ClassicLeft, FallbackBoneName: "cluster_hub"),
        ],
        [typeof(ThingsSoulRoe)] =
        [
            new("main_center", 0f, -26f, 56f, -8f, ThingsChristmasHatVariant.PerkyTall),
        ],
        [typeof(ThingsTheLegacy)] =
        [
            new("purple_top", -10f, -48f, 152f, -6f, ThingsChristmasHatVariant.ClassicRight, RotationFollow: 0.65f, FallbackBoneName: "bulb"),
        ],

        // ==================== Act 2 · Hive ====================
        [typeof(ThingsQuirkyHopper)] =
        [
            new("head", -14f, -34f, 74f, -12f, ThingsChristmasHatVariant.PerkyTall),
        ],
        [typeof(ThingsGildedScarab)] =
        [
            new("head", -4f, -34f, 84f, -10f, ThingsChristmasHatVariant.PerkyTall, FallbackBoneName: "top"),
        ],
        [typeof(ThingsBowlbugProgenitor)] =
        [
            new("head", -18f, -145f, 146f, -10f, ThingsChristmasHatVariant.ClassicLeft),
        ],

        // ==================== Act 2 · Depths (深处) ====================
        [typeof(ThingsCaveMaw)] =
        [
            new("back_3", 8f, -20f, 128f, -5f, ThingsChristmasHatVariant.ClassicLeft, RotationFollow: 0.55f, FallbackBoneName: "back_base"),
        ],
        [typeof(ThingsChromaticSlimeLarge)] =
        [
            new("hump_amber", 0f, -42f, 146f, -6f, ThingsChristmasHatVariant.ClassicLeft, RotationFollow: 0.55f, FallbackBoneName: "mid_torus"),
        ],
        [typeof(ThingsChromaticSlimeMediumAmber)] =
        [
            new("crown", 0f, -16f, 92f, -6f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsChromaticSlimeMediumAzure)] =
        [
            new("crown", 0f, -16f, 92f, 6f, ThingsChristmasHatVariant.ClassicRight),
        ],
        [typeof(ThingsChromaticSlimeMediumCrimson)] =
        [
            new("crown", 0f, -6f, 82f, -4f, ThingsChristmasHatVariant.PerkyTall),
        ],
        [typeof(ThingsChromaticSlimeSmallAmber)] =
        [
            new("crown", 0f, -10f, 62f, -8f, ThingsChristmasHatVariant.PerkyTall),
        ],
        [typeof(ThingsChromaticSlimeSmallAzure)] =
        [
            new("crown", 0f, -14f, 66f, 8f, ThingsChristmasHatVariant.ClassicRight),
        ],
        [typeof(ThingsChromaticSlimeSmallCrimson)] =
        [
            new("crown", 0f, -14f, 66f, -6f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsCrystalSnail)] =
        [
            new("head", 14f, -20f, 52f, -6f, ThingsChristmasHatVariant.PerkyTall, FallbackBoneName: "shell"),
        ],
        [typeof(ThingsRockSnail)] =
        [
            new("head", 14f, -20f, 52f, -6f, ThingsChristmasHatVariant.ClassicLeft, FallbackBoneName: "shell"),
        ],
        [typeof(ThingsSlimeSnail)] =
        [
            new("head", 14f, -30f, 52f, -6f, ThingsChristmasHatVariant.ClassicRight, FallbackBoneName: "shell"),
        ],
        [typeof(ThingsLanternFish)] =
        [
            new("head", -14f, -66f, 96f, -8f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsWaterSponge)] =
        [
            new("crown_mid", 0f, -4f, 80f, -4f, ThingsChristmasHatVariant.PerkyTall, FallbackBoneName: "body"),
        ],
        [typeof(ThingsSanguineLeech)] =
        [
            new("head", 10f, -30f, 76f, -10f, ThingsChristmasHatVariant.PerkyTall),
        ],
        [typeof(ThingsLeechMother)] =
        [
            new("head", -10f, -44f, 92f, -12f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsScalePeeler)] =
        [
            new("head", -4f, -32f, 86f, -12f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsSilkMoth)] =
        [
            new("head", -2f, -18f, 56f, -10f, ThingsChristmasHatVariant.PerkyTall),
        ],
        [typeof(ThingsGreatSilkMoth)] =
        [
            new("head", -4f, -20f, 76f, -10f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsMycorrhizalBulwark)] =
        [
            new("cap", 2f, -88f, 134f, -6f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsMycorrhizalVanguard)] =
        [
            new("cap", 0f, -78f, 114f, 6f, ThingsChristmasHatVariant.ClassicRight),
        ],
        [typeof(ThingsRadioJellyfish)] =
        [
            new("dome", 0f, -10f, 112f, -4f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsReverseSalamander)] =
        [
            new("head", -4f, -56f, 116f, -10f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsTeapotHermitCrab)] =
        [
            new("teapot_lid", 0f, -22f, 76f, -6f, ThingsChristmasHatVariant.PerkyTall, FallbackBoneName: "shell_root"),
        ],
        [typeof(ThingsSootSeagull)] =
        [
            new("head", -4f, -24f, 54f, -10f, ThingsChristmasHatVariant.PerkyTall),
        ],
        [typeof(ThingsFleetingEcho)] =
        [
            new("core_top", 0f, -24f, 92f, -6f, ThingsChristmasHatVariant.ClassicLeft, FallbackBoneName: "torso"),
        ],
        [typeof(ThingsHumanFaceColumn)] =
        [
            new("stone", 0f, -296f, 168f, -4f, ThingsChristmasHatVariant.ClassicLeft, RotationFollow: 0.35f),
        ],

        // ==================== Act 3 · Journey Corridor (征程长廊) ====================
        [typeof(ThingsArsonist)] =
        [
            new("neck", 0f, -54f, 102f, -8f, ThingsChristmasHatVariant.ClassicLeft, FallbackBoneName: "torso"),
        ],
        [typeof(ThingsCorridorMason)] =
        [
            new("head", -4f, -74f, 102f, -8f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsCrumblingPillar)] =
        [
            new("drum_top_capital", 45f, -138f, 158f, -5f, ThingsChristmasHatVariant.ClassicLeft, RotationFollow: 0.55f),
        ],
        [typeof(ThingsEclipseDevourer)] =
        [
            new("head_upper", -28f, -30f, 106f, -12f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsGreedyTome)] =
        [
            new("spine_top", -24f, -24f, 106f, 10f, ThingsChristmasHatVariant.ClassicRight, RotationFollow: 0.65f, FallbackBoneName: "tome_body"),
        ],
        [typeof(ThingsLanternSnuffer)] =
        [
            new("gooseneck_mid", 4f, -4f, 84f, -8f, ThingsChristmasHatVariant.PerkyTall, FallbackBoneName: "body_cage"),
        ],
        [typeof(ThingsMisprintTypeImp)] =
        [
            new("head", 8f, -122f, 118f, -6f, ThingsChristmasHatVariant.PerkyTall),
        ],
        [typeof(ThingsMoonTotem)] =
        [
            new("horned_mask", 0f, -56f, 82f, 6f, ThingsChristmasHatVariant.PerkyTall, FallbackBoneName: "hover_core"),
        ],
        [typeof(ThingsSunTotem)] =
        [
            new("sun_crown", 0f, -40f, 114f, -6f, ThingsChristmasHatVariant.ClassicLeft, FallbackBoneName: "hover_core"),
        ],
        [typeof(ThingsStainedGlassSparrow)] =
        [
            new("head", -6f, -22f, 54f, -10f, ThingsChristmasHatVariant.PerkyTall),
        ],
        [typeof(ThingsStillLifeFrame)] =
        [
            new("skull", 4f, -22f, 56f, -8f, ThingsChristmasHatVariant.PerkyTall, FallbackBoneName: "frame_body"),
        ],
        [typeof(ThingsTetraConstruct)] =
        [
            new("body_hub", 0f, -108f, 92f, -6f, ThingsChristmasHatVariant.PerkyTall, RotationFollow: 0.35f),
        ],
        [typeof(ThingsTimewarpPocketwatch)] =
        [
            new("crown_root", 8f, -28f, 96f, 10f, ThingsChristmasHatVariant.ClassicRight, FallbackBoneName: "body_root"),
        ],
        [typeof(ThingsTwinAstrolabe)] =
        [
            new("planet_sphere_b", 0f, -72f, 108f, -6f, ThingsChristmasHatVariant.ClassicLeft, RotationFollow: 0.25f, FallbackBoneName: "hover_core"),
        ],
        [typeof(ThingsUnframedPortrait)] =
        [
            new("head_emerged", -2f, -30f, 66f, -8f, ThingsChristmasHatVariant.PerkyTall, FallbackBoneName: "frame_tilt"),
        ],
        [typeof(ThingsVakuuRemnant)] =
        [
            new("eye_lid_upper", 10f, -46f, 68f, 12f, ThingsChristmasHatVariant.ClassicRight, FallbackBoneName: "deck_top"),
        ],
        [typeof(ThingsImaginationBeast)] =
        [
            // Giant cosmic whale boss — works seamlessly across ALL 9 art styles (Doodle/Starry/InkWash/Picasso/Collage/Aero/Maximalist/Ascii/Realism)!
            new("spine_head", -12f, -98f, 186f, -10f, ThingsChristmasHatVariant.ClassicLeft, RotationFollow: 0.70f, FallbackBoneName: "body_root"),
        ],

        // ==================== Act 3 · Journey Railway & Corsair Train (征程列车) ====================
        [typeof(ThingsBrakeFiend)] =
        [
            new("head", -8f, -94f, 118f, -8f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsCoalbellyFurnace)] =
        [
            new("hull_crown", -38f, -118f, 192f, -6f, ThingsChristmasHatVariant.ClassicLeft, RotationFollow: 0.55f),
        ],
        [typeof(ThingsDiningCarWaiter)] =
        [
            new("head_cloche", 0f, -60f, 118f, -6f, ThingsChristmasHatVariant.ClassicLeft, FallbackBoneName: "head"),
        ],
        [typeof(ThingsDiningCart)] =
        [
            new("cloche_front", -14f, -34f, 84f, -6f, ThingsChristmasHatVariant.PerkyTall, FallbackBoneName: "chassis"),
        ],
        [typeof(ThingsFoghornSignalman)] =
        [
            new("traffic_light", 0f, -52f, 116f, -6f, ThingsChristmasHatVariant.ClassicLeft, FallbackBoneName: "signal_post_b"),
        ],
        [typeof(ThingsTicketInspector)] =
        [
            new("cap", -20f, -44f, 116f, -8f, ThingsChristmasHatVariant.ClassicLeft, FallbackBoneName: "head"),
        ],
        [typeof(ThingsTicketSeller)] =
        [
            new("cap", -6f, -40f, 108f, -8f, ThingsChristmasHatVariant.ClassicRight, FallbackBoneName: "head"),
        ],
        [typeof(ThingsCorsairGalleon)] =
        [
            new("funnel_lip", 6f, -22f, 108f, 6f, ThingsChristmasHatVariant.ClassicRight, RotationFollow: 0.50f, FallbackBoneName: "hull_master"),
        ],
        [typeof(ThingsCorsairBosunBot)] =
        [
            new("bosun_cap", -3f, -9f, 62f, -8f, ThingsChristmasHatVariant.PerkyTall, FallbackBoneName: "horn_head"),
        ],
        [typeof(ThingsCorsairBulwarkBot)] =
        [
            new("head_dome", 2f, -32f, 66f, -6f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsCorsairCutlassBot)] =
        [
            new("hat_tricorne", 0f, -24f, 70f, -8f, ThingsChristmasHatVariant.ClassicRight, FallbackBoneName: "head_cyl"),
        ],
        [typeof(ThingsCorsairGunnerBot)] =
        [
            new("dome_body", 2f, -104f, 92f, -6f, ThingsChristmasHatVariant.ClassicLeft),
        ],
        [typeof(ThingsCorsairPowderBot)] =
        [
            new("hoop_top", 8f, -40f, 84f, -4f, ThingsChristmasHatVariant.PerkyTall, FallbackBoneName: "barrel_body"),
        ],
        [typeof(ThingsCorsairZipline)] =
        [
            new("signal_bulb", 0f, -6f, 44f, -8f, ThingsChristmasHatVariant.PerkyTall, FallbackBoneName: "pedestal_body"),
        ],
    };

    /// <summary>
    /// Diagnostic list of all standard creature monster types registered in the catalog (used by probe).
    /// </summary>
    internal static IReadOnlyCollection<Type> RegisteredCreatureTypes => CreatureSpecsByType.Keys;

    // -------------------------------------------------------------------------
    // Monumental Background Boss Hat Specs (shared by Combat Backgrounds & Bestiary Layouts)
    // -------------------------------------------------------------------------
    public static ThingsChristmasHatSpec CaveGodHeadSpec => new(
        BoneName: "head",
        VisualOffsetX: -12f,
        VisualOffsetY: -170f,
        HatWidthPx: 290f,
        BaseTiltDeg: -6f,
        Variant: ThingsChristmasHatVariant.ClassicLeft,
        RotationFollow: 0.70f,
        MaxBoneRotDeg: 28f);

    public static ThingsChristmasHatSpec AbyssalInkmawHeadSpec => new(
        BoneName: "crown_tip",
        VisualOffsetX: 4f,
        VisualOffsetY: -18f,
        HatWidthPx: 305f,
        BaseTiltDeg: -6f,
        Variant: ThingsChristmasHatVariant.ClassicLeft,
        RotationFollow: 0.65f,
        MaxBoneRotDeg: 28f,
        FallbackBoneName: "crown_mid");

    public static ThingsChristmasHatSpec AbyssalMajorTentacleSpec(bool isLeft) => new(
        BoneName: "tentacle_12",
        VisualOffsetX: 0f,
        VisualOffsetY: -24f,
        HatWidthPx: 92f,
        BaseTiltDeg: isLeft ? -14f : 14f,
        Variant: isLeft ? ThingsChristmasHatVariant.PerkyTall : ThingsChristmasHatVariant.ClassicRight,
        RotationFollow: 0.70f,
        MaxBoneRotDeg: 35f,
        FallbackBoneName: "tentacle_10");

    public static ThingsChristmasHatSpec AbyssalSmallTentacleSpec(bool isLeft) => new(
        BoneName: "small_spike_8",
        VisualOffsetX: 0f,
        VisualOffsetY: -18f,
        HatWidthPx: 68f,
        BaseTiltDeg: isLeft ? -12f : 12f,
        Variant: ThingsChristmasHatVariant.PerkyTall,
        RotationFollow: 0.70f,
        MaxBoneRotDeg: 35f,
        FallbackBoneName: "small_spike_6");

    public static ThingsChristmasHatSpec HumanFaceTowerFaceSpec(int slotIndex) => new(
        BoneName: $"f{Math.Clamp(slotIndex, 0, 3)}_lat_4_0",
        VisualOffsetX: 0f,
        VisualOffsetY: -14f,
        HatWidthPx: 260f,
        BaseTiltDeg: slotIndex switch { 1 => 6f, 2 => -4f, 3 => 8f, _ => -6f },
        Variant: (slotIndex % 3) switch
        {
            1 => ThingsChristmasHatVariant.ClassicRight,
            2 => ThingsChristmasHatVariant.PerkyTall,
            _ => ThingsChristmasHatVariant.ClassicLeft,
        },
        RotationFollow: 0.45f,
        MaxBoneRotDeg: 24f);
}
