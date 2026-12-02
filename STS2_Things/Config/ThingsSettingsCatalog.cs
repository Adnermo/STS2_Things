using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using STS2_Things.Acts;
using STS2_Things.Cards;
using STS2_Things.Encounters;
using STS2_Things.Events;
using STS2_Things.Potions;
using STS2_Things.Relics;

namespace STS2_Things.Config;

public sealed record BossConfigItem(
    string Id,
    string ActGroupKey,
    string EnabledKey,
    string ForcedKey,
    string WeightKey,
    string StatKey,
    Func<EncounterModel> GetEncounter);

public sealed record EncounterConfigItem(
    string Id,
    string GroupKey,
    string RoleKey,
    string EnabledKey,
    string WeightKey,
    string StatKey,
    Func<EncounterModel> GetEncounter);

public sealed record RelicConfigItem(
    string Id,
    string EnabledKey,
    Func<RelicModel> GetRelic);

public sealed record PotionConfigItem(
    string Id,
    string PoolGroupKey,
    string EnabledKey,
    Func<PotionModel> GetPotion);

public sealed record CardConfigItem(
    string Id,
    string EnabledKey,
    Func<CardModel> GetCard);

public sealed record EventConfigItem(
    string Id,
    string GroupKey,
    string EnabledKey,
    string WeightKey,
    string[] ActScopeKeys,
    bool IsMinigame,
    bool IsCoopOnly,
    Func<EventModel> GetEvent,
    string? FallbackBannerPath = null);

/// <summary>
/// Single-source-of-truth metadata catalog for UI settings panels and launchers.
/// Model getters remain lazy so <see cref="ModelDb"/> is never queried during static initialization.
/// </summary>
public static class ThingsSettingsCatalog
{
    private const string DefaultEventFallbackBannerPath = "res://images/rooms/merchant_room/shop_rug.png";

    private static Dictionary<ModelId, EventConfigItem>? _eventsByModelId;

    public static readonly IReadOnlyList<BossConfigItem> Bosses =
    [
        new(
            "origin_fogmog",
            "THINGS_CFG_ACT_OVERGROWTH",
            ThingsModConfig.BossOriginFogmogEnabled,
            ThingsModConfig.BossOriginFogmogForced,
            ThingsModConfig.BossOriginFogmogWeightPercent,
            ThingsModConfig.BossOriginFogmogStatPercent,
            static () => ModelDb.Encounter<ThingsOriginFogmogBossEncounter>()),
        new(
            "scale_beetle",
            "THINGS_CFG_ACT_OVERGROWTH",
            ThingsModConfig.BossScaleBeetleEnabled,
            ThingsModConfig.BossScaleBeetleForced,
            ThingsModConfig.BossScaleBeetleWeightPercent,
            ThingsModConfig.BossScaleBeetleStatPercent,
            static () => ModelDb.Encounter<ThingsScaleBeetleBossEncounter>()),
        new(
            "gravetide_slug",
            "THINGS_CFG_ACT_UNDERDOCKS",
            ThingsModConfig.BossGravetideSlugEnabled,
            ThingsModConfig.BossGravetideSlugForced,
            ThingsModConfig.BossGravetideSlugWeightPercent,
            ThingsModConfig.BossGravetideSlugStatPercent,
            static () => ModelDb.Encounter<ThingsGravetideSlugBossEncounter>()),
        new(
            "the_legacy",
            "THINGS_CFG_ACT_UNDERDOCKS",
            ThingsModConfig.BossTheLegacyEnabled,
            ThingsModConfig.BossTheLegacyForced,
            ThingsModConfig.BossTheLegacyWeightPercent,
            ThingsModConfig.BossTheLegacyStatPercent,
            static () => ModelDb.Encounter<ThingsTheLegacyBossEncounter>()),
        new(
            "bowlbug_progenitor",
            "THINGS_CFG_ACT_HIVE",
            ThingsModConfig.BossBowlbugProgenitorEnabled,
            ThingsModConfig.BossBowlbugProgenitorForced,
            ThingsModConfig.BossBowlbugProgenitorWeightPercent,
            ThingsModConfig.BossBowlbugProgenitorStatPercent,
            static () => ModelDb.Encounter<ThingsBowlbugProgenitorBossEncounter>()),
        new(
            "cave_god",
            "THINGS_CFG_ACT_HIVE",
            ThingsModConfig.BossCaveGodEnabled,
            ThingsModConfig.BossCaveGodForced,
            ThingsModConfig.BossCaveGodWeightPercent,
            ThingsModConfig.BossCaveGodStatPercent,
            static () => ModelDb.Encounter<ThingsCaveGodBossEncounter>()),
        new(
            "human_face_tower",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.BossHumanFaceTowerEnabled,
            ThingsModConfig.BossHumanFaceTowerForced,
            ThingsModConfig.BossHumanFaceTowerWeightPercent,
            ThingsModConfig.BossHumanFaceTowerStatPercent,
            static () => ModelDb.Encounter<ThingsHumanFaceTowerBossEncounter>()),
        new(
            "abyssal_inkmaw",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.BossAbyssalInkmawEnabled,
            ThingsModConfig.BossAbyssalInkmawForced,
            ThingsModConfig.BossAbyssalInkmawWeightPercent,
            ThingsModConfig.BossAbyssalInkmawStatPercent,
            static () => ModelDb.Encounter<ThingsAbyssalInkmawBossEncounter>()),
    ];

    public static readonly IReadOnlyList<EncounterConfigItem> Encounters =
    [
        // Vanilla act additions (2)
        new(
            "soul_roes",
            "THINGS_CFG_SEC_VANILLA_ENCOUNTERS",
            "THINGS_CFG_ROLE_ELITE",
            ThingsModConfig.EncounterSoulRoesEnabled,
            ThingsModConfig.EncounterSoulRoesWeightPercent,
            ThingsModConfig.EncounterSoulRoesStatPercent,
            static () => ModelDb.Encounter<ThingsSoulRoesEncounter>()),
        new(
            "quirky_hopper",
            "THINGS_CFG_SEC_VANILLA_ENCOUNTERS",
            "THINGS_CFG_ROLE_WEAK",
            ThingsModConfig.EncounterQuirkyHopperEnabled,
            ThingsModConfig.EncounterQuirkyHopperWeightPercent,
            ThingsModConfig.EncounterQuirkyHopperStatPercent,
            static () => ModelDb.Encounter<ThingsQuirkyHopperWeak>()),

        // Depths weak encounters (6)
        new(
            "lantern_fish_weak",
            "THINGS_CFG_SEC_DEPTHS_WEAK",
            "THINGS_CFG_ROLE_WEAK",
            ThingsModConfig.EncounterLanternFishWeakEnabled,
            ThingsModConfig.EncounterLanternFishWeakWeightPercent,
            ThingsModConfig.EncounterLanternFishWeakStatPercent,
            static () => ModelDb.Encounter<ThingsLanternFishWeak>()),
        new(
            "sanguine_leech_weak",
            "THINGS_CFG_SEC_DEPTHS_WEAK",
            "THINGS_CFG_ROLE_WEAK",
            ThingsModConfig.EncounterSanguineLeechWeakEnabled,
            ThingsModConfig.EncounterSanguineLeechWeakWeightPercent,
            ThingsModConfig.EncounterSanguineLeechWeakStatPercent,
            static () => ModelDb.Encounter<ThingsSanguineLeechWeak>()),
        new(
            "cave_maw_weak",
            "THINGS_CFG_SEC_DEPTHS_WEAK",
            "THINGS_CFG_ROLE_WEAK",
            ThingsModConfig.EncounterCaveMawWeakEnabled,
            ThingsModConfig.EncounterCaveMawWeakWeightPercent,
            ThingsModConfig.EncounterCaveMawWeakStatPercent,
            static () => ModelDb.Encounter<ThingsCaveMawWeak>()),
        new(
            "fleeting_echo_weak",
            "THINGS_CFG_SEC_DEPTHS_WEAK",
            "THINGS_CFG_ROLE_WEAK",
            ThingsModConfig.EncounterFleetingEchoWeakEnabled,
            ThingsModConfig.EncounterFleetingEchoWeakWeightPercent,
            ThingsModConfig.EncounterFleetingEchoWeakStatPercent,
            static () => ModelDb.Encounter<ThingsFleetingEchoWeak>()),
        new(
            "snail_trio_weak",
            "THINGS_CFG_SEC_DEPTHS_WEAK",
            "THINGS_CFG_ROLE_WEAK",
            ThingsModConfig.EncounterSnailTrioWeakEnabled,
            ThingsModConfig.EncounterSnailTrioWeakWeightPercent,
            ThingsModConfig.EncounterSnailTrioWeakStatPercent,
            static () => ModelDb.Encounter<ThingsSnailTrioWeak>()),
        new(
            "scale_peeler_weak",
            "THINGS_CFG_SEC_DEPTHS_WEAK",
            "THINGS_CFG_ROLE_WEAK",
            ThingsModConfig.EncounterScalePeelerWeakEnabled,
            ThingsModConfig.EncounterScalePeelerWeakWeightPercent,
            ThingsModConfig.EncounterScalePeelerWeakStatPercent,
            static () => ModelDb.Encounter<ThingsScalePeelerWeak>()),

        // Depths regular encounters (10)
        new(
            "lantern_fish",
            "THINGS_CFG_SEC_DEPTHS_REGULAR",
            "THINGS_CFG_ROLE_REGULAR",
            ThingsModConfig.EncounterLanternFishEnabled,
            ThingsModConfig.EncounterLanternFishWeightPercent,
            ThingsModConfig.EncounterLanternFishStatPercent,
            static () => ModelDb.Encounter<ThingsLanternFishEncounter>()),
        new(
            "sanguine_leech",
            "THINGS_CFG_SEC_DEPTHS_REGULAR",
            "THINGS_CFG_ROLE_REGULAR",
            ThingsModConfig.EncounterSanguineLeechEnabled,
            ThingsModConfig.EncounterSanguineLeechWeightPercent,
            ThingsModConfig.EncounterSanguineLeechStatPercent,
            static () => ModelDb.Encounter<ThingsSanguineLeechEncounter>()),
        new(
            "leech_mother",
            "THINGS_CFG_SEC_DEPTHS_REGULAR",
            "THINGS_CFG_ROLE_REGULAR",
            ThingsModConfig.EncounterLeechMotherEnabled,
            ThingsModConfig.EncounterLeechMotherWeightPercent,
            ThingsModConfig.EncounterLeechMotherStatPercent,
            static () => ModelDb.Encounter<ThingsLeechMotherEncounter>()),
        new(
            "silk_moth_trio",
            "THINGS_CFG_SEC_DEPTHS_REGULAR",
            "THINGS_CFG_ROLE_REGULAR",
            ThingsModConfig.EncounterSilkMothTrioEnabled,
            ThingsModConfig.EncounterSilkMothTrioWeightPercent,
            ThingsModConfig.EncounterSilkMothTrioStatPercent,
            static () => ModelDb.Encounter<ThingsSilkMothTrio>()),
        new(
            "chromatic_slime",
            "THINGS_CFG_SEC_DEPTHS_REGULAR",
            "THINGS_CFG_ROLE_REGULAR",
            ThingsModConfig.EncounterChromaticSlimeEnabled,
            ThingsModConfig.EncounterChromaticSlimeWeightPercent,
            ThingsModConfig.EncounterChromaticSlimeStatPercent,
            static () => ModelDb.Encounter<ThingsChromaticSlimeWeak>()),
        new(
            "sponge_leech",
            "THINGS_CFG_SEC_DEPTHS_REGULAR",
            "THINGS_CFG_ROLE_REGULAR",
            ThingsModConfig.EncounterSpongeLeechEnabled,
            ThingsModConfig.EncounterSpongeLeechWeightPercent,
            ThingsModConfig.EncounterSpongeLeechStatPercent,
            static () => ModelDb.Encounter<ThingsSpongeLeechEncounter>()),
        new(
            "lantern_sponge",
            "THINGS_CFG_SEC_DEPTHS_REGULAR",
            "THINGS_CFG_ROLE_REGULAR",
            ThingsModConfig.EncounterLanternSpongeEnabled,
            ThingsModConfig.EncounterLanternSpongeWeightPercent,
            ThingsModConfig.EncounterLanternSpongeStatPercent,
            static () => ModelDb.Encounter<ThingsLanternSpongeEncounter>()),
        new(
            "silk_snail",
            "THINGS_CFG_SEC_DEPTHS_REGULAR",
            "THINGS_CFG_ROLE_REGULAR",
            ThingsModConfig.EncounterSilkSnailEnabled,
            ThingsModConfig.EncounterSilkSnailWeightPercent,
            ThingsModConfig.EncounterSilkSnailStatPercent,
            static () => ModelDb.Encounter<ThingsSilkSnailEncounter>()),
        new(
            "scale_peeler",
            "THINGS_CFG_SEC_DEPTHS_REGULAR",
            "THINGS_CFG_ROLE_REGULAR",
            ThingsModConfig.EncounterScalePeelerEnabled,
            ThingsModConfig.EncounterScalePeelerWeightPercent,
            ThingsModConfig.EncounterScalePeelerStatPercent,
            static () => ModelDb.Encounter<ThingsScalePeelerEncounter>()),
        new(
            "cave_maw_lantern",
            "THINGS_CFG_SEC_DEPTHS_REGULAR",
            "THINGS_CFG_ROLE_REGULAR",
            ThingsModConfig.EncounterCaveMawLanternEnabled,
            ThingsModConfig.EncounterCaveMawLanternWeightPercent,
            ThingsModConfig.EncounterCaveMawLanternStatPercent,
            static () => ModelDb.Encounter<ThingsCaveMawLanternEncounter>()),

        // Depths elite encounters (4)
        new(
            "mycorrhizal_twins",
            "THINGS_CFG_SEC_DEPTHS_ELITE",
            "THINGS_CFG_ROLE_ELITE",
            ThingsModConfig.EncounterMycorrhizalTwinsEnabled,
            ThingsModConfig.EncounterMycorrhizalTwinsWeightPercent,
            ThingsModConfig.EncounterMycorrhizalTwinsStatPercent,
            static () => ModelDb.Encounter<ThingsMycorrhizalTwinsElite>()),
        new(
            "reverse_salamander",
            "THINGS_CFG_SEC_DEPTHS_ELITE",
            "THINGS_CFG_ROLE_ELITE",
            ThingsModConfig.EncounterReverseSalamanderEnabled,
            ThingsModConfig.EncounterReverseSalamanderWeightPercent,
            ThingsModConfig.EncounterReverseSalamanderStatPercent,
            static () => ModelDb.Encounter<ThingsReverseSalamanderElite>()),
        new(
            "radio_jellyfish",
            "THINGS_CFG_SEC_DEPTHS_ELITE",
            "THINGS_CFG_ROLE_ELITE",
            ThingsModConfig.EncounterRadioJellyfishEnabled,
            ThingsModConfig.EncounterRadioJellyfishWeightPercent,
            ThingsModConfig.EncounterRadioJellyfishStatPercent,
            static () => ModelDb.Encounter<ThingsRadioJellyfishElite>()),
        new(
            "human_face_column",
            "THINGS_CFG_SEC_DEPTHS_ELITE",
            "THINGS_CFG_ROLE_ELITE",
            ThingsModConfig.EncounterHumanFaceColumnEnabled,
            ThingsModConfig.EncounterHumanFaceColumnWeightPercent,
            ThingsModConfig.EncounterHumanFaceColumnStatPercent,
            static () => ModelDb.Encounter<ThingsHumanFaceColumnEncounter>()),
    ];

    public static readonly IReadOnlyList<RelicConfigItem> Relics =
    [
        new("curse_remover", ThingsModConfig.NeowRelicCurseRemoverEnabled, static () => ModelDb.Relic<ThingsCurseRemover>()),
        new("white_flag", ThingsModConfig.NeowRelicWhiteFlagEnabled, static () => ModelDb.Relic<ThingsWhiteFlag>()),
        new("magic_glove", ThingsModConfig.NeowRelicMagicGloveEnabled, static () => ModelDb.Relic<ThingsMagicGlove>()),
    ];

    public static readonly IReadOnlyList<PotionConfigItem> Potions =
    [
        // Shared pool (9)
        new("sealing_wax", "shared", ThingsModConfig.PotionSealingWaxEnabled, static () => ModelDb.Potion<ThingsSealingWax>()),
        new("porcelain_seal", "shared", ThingsModConfig.PotionPorcelainSealEnabled, static () => ModelDb.Potion<ThingsPorcelainSeal>()),
        new("prism_phial", "shared", ThingsModConfig.PotionPrismPhialEnabled, static () => ModelDb.Potion<ThingsPrismPhial>()),
        new("hearthside_brew", "shared", ThingsModConfig.PotionHearthsideBrewEnabled, static () => ModelDb.Potion<ThingsHearthsideBrew>()),
        new("cinder_jar", "shared", ThingsModConfig.PotionCinderJarEnabled, static () => ModelDb.Potion<ThingsCinderJar>()),
        new("sifting_tonic", "shared", ThingsModConfig.PotionSiftingTonicEnabled, static () => ModelDb.Potion<ThingsSiftingTonic>()),
        new("quicksilver_drop", "shared", ThingsModConfig.PotionQuicksilverDropEnabled, static () => ModelDb.Potion<ThingsQuicksilverDrop>()),
        new("shared_kettle", "shared", ThingsModConfig.PotionSharedKettleEnabled, static () => ModelDb.Potion<ThingsSharedKettle>()),
        new("negentropy", "shared", ThingsModConfig.PotionNegentropyEnabled, static () => ModelDb.Potion<ThingsNegentropy>()),

        // Character pools (12)
        new("scalding_draught", "ironclad", ThingsModConfig.PotionScaldingDraughtEnabled, static () => ModelDb.Potion<ThingsScaldingDraught>()),
        new("lancet_vinegar", "ironclad", ThingsModConfig.PotionLancetVinegarEnabled, static () => ModelDb.Potion<ThingsLancetVinegar>()),
        new("slick_oil", "silent", ThingsModConfig.PotionSlickOilEnabled, static () => ModelDb.Potion<ThingsSlickOil>()),
        new("miasma_sac", "silent", ThingsModConfig.PotionMiasmaSacEnabled, static () => ModelDb.Potion<ThingsMiasmaSac>()),
        new("sleight_ink", "silent", ThingsModConfig.PotionSleightInkEnabled, static () => ModelDb.Potion<ThingsSleightInk>()),
        new("vitreous_serum", "defect", ThingsModConfig.PotionVitreousSerumEnabled, static () => ModelDb.Potion<ThingsVitreousSerum>()),
        new("supercoolant", "defect", ThingsModConfig.PotionSupercoolantEnabled, static () => ModelDb.Potion<ThingsSupercoolant>()),
        new("knell_oil", "necrobinder", ThingsModConfig.PotionKnellOilEnabled, static () => ModelDb.Potion<ThingsKnellOil>()),
        new("toll_ash", "necrobinder", ThingsModConfig.PotionTollAshEnabled, static () => ModelDb.Potion<ThingsTollAsh>()),
        new("sovereign_polish", "regent", ThingsModConfig.PotionSovereignPolishEnabled, static () => ModelDb.Potion<ThingsSovereignPolish>()),
        new("starlight_quench", "regent", ThingsModConfig.PotionStarlightQuenchEnabled, static () => ModelDb.Potion<ThingsStarlightQuench>()),
        new("starforge_grit", "regent", ThingsModConfig.PotionStarforgeGritEnabled, static () => ModelDb.Potion<ThingsStarforgeGrit>()),
    ];

    public static readonly IReadOnlyList<CardConfigItem> Cards =
    [
        new("collision", ThingsModConfig.CardCollisionEnabled, static () => ModelDb.Card<ThingsCollision>()),
        new("reuse", ThingsModConfig.CardReuseEnabled, static () => ModelDb.Card<ThingsReuse>()),
        new("soulfysh_disease", ThingsModConfig.CardSoulfyshDiseaseEnabled, static () => ModelDb.Card<ThingsSoulfyshDisease>()),
        new("recall", ThingsModConfig.CardRecallEnabled, static () => ModelDb.Card<ThingsRecall>()),
        new("pack_up", ThingsModConfig.CardPackUpEnabled, static () => ModelDb.Card<ThingsPackUp>()),
    ];

    public static readonly IReadOnlyList<EventConfigItem> Events =
    [
        // Act 1 shared (4)
        new(
            "robbery_fake_merchant",
            "THINGS_CFG_ACT_ACT1_SHARED",
            ThingsModConfig.EventRobberyFakeMerchantEnabled,
            ThingsModConfig.EventRobberyFakeMerchantWeightPercent,
            ["overgrowth", "underdocks"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsRobberyFakeMerchant>(),
            FallbackBannerPath: DefaultEventFallbackBannerPath),
        new(
            "backrooms",
            "THINGS_CFG_ACT_ACT1_SHARED",
            ThingsModConfig.EventBackroomsEnabled,
            ThingsModConfig.EventBackroomsWeightPercent,
            ["overgrowth", "underdocks"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsBackrooms>()),
        new(
            "cutting_it_close",
            "THINGS_CFG_ACT_ACT1_SHARED",
            ThingsModConfig.EventCuttingItCloseEnabled,
            ThingsModConfig.EventCuttingItCloseWeightPercent,
            ["overgrowth", "underdocks"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsCuttingItClose>()),
        new(
            "blind_crab_inkwell",
            "THINGS_CFG_ACT_ACT1_SHARED",
            ThingsModConfig.EventBlindCrabInkwellEnabled,
            ThingsModConfig.EventBlindCrabInkwellWeightPercent,
            ["overgrowth", "underdocks"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsBlindCrabInkwell>()),

        // Overgrowth (3)
        new(
            "moss_rune_loom",
            "THINGS_CFG_ACT_OVERGROWTH",
            ThingsModConfig.EventMossRuneLoomEnabled,
            ThingsModConfig.EventMossRuneLoomWeightPercent,
            ["overgrowth"],
            IsMinigame: true,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsMossRuneLoom>()),
        new(
            "forest_plinko",
            "THINGS_CFG_ACT_OVERGROWTH",
            ThingsModConfig.EventForestPlinkoEnabled,
            ThingsModConfig.EventForestPlinkoWeightPercent,
            ["overgrowth"],
            IsMinigame: true,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsForestPlinko>()),
        new(
            "lending_vine",
            "THINGS_CFG_ACT_OVERGROWTH",
            ThingsModConfig.EventLendingVineEnabled,
            ThingsModConfig.EventLendingVineWeightPercent,
            ["overgrowth"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsLendingVine>()),

        // Underdocks (2)
        new(
            "bilge_mines",
            "THINGS_CFG_ACT_UNDERDOCKS",
            ThingsModConfig.EventBilgeMinesEnabled,
            ThingsModConfig.EventBilgeMinesWeightPercent,
            ["underdocks"],
            IsMinigame: true,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsBilgeMines>()),
        new(
            "clam_claw",
            "THINGS_CFG_ACT_UNDERDOCKS",
            ThingsModConfig.EventClamClawEnabled,
            ThingsModConfig.EventClamClawWeightPercent,
            ["underdocks"],
            IsMinigame: true,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsClamClaw>()),

        // Hive (4)
        new(
            "medusa",
            "THINGS_CFG_ACT_HIVE",
            ThingsModConfig.EventMedusaEnabled,
            ThingsModConfig.EventMedusaWeightPercent,
            ["hive"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsMedusa>()),
        new(
            "warm_royal_cell",
            "THINGS_CFG_ACT_HIVE",
            ThingsModConfig.EventWarmRoyalCellEnabled,
            ThingsModConfig.EventWarmRoyalCellWeightPercent,
            ["hive"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsWarmRoyalCell>()),
        new(
            "ant_sorting_table",
            "THINGS_CFG_ACT_HIVE",
            ThingsModConfig.EventAntSortingTableEnabled,
            ThingsModConfig.EventAntSortingTableWeightPercent,
            ["hive"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsAntSortingTable>()),
        new(
            "overstuffed_brood",
            "THINGS_CFG_ACT_HIVE",
            ThingsModConfig.EventOverstuffedBroodEnabled,
            ThingsModConfig.EventOverstuffedBroodWeightPercent,
            ["hive"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsOverstuffedBrood>()),

        // Depths (21)
        new(
            "reality_aligned_houses",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventRealityAlignedHousesEnabled,
            ThingsModConfig.EventRealityAlignedHousesWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsRealityAlignedHouses>()),
        new(
            "shadow_cloakroom",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventShadowCloakroomEnabled,
            ThingsModConfig.EventShadowCloakroomWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsShadowCloakroom>()),
        new(
            "echoing_well",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventEchoingWellEnabled,
            ThingsModConfig.EventEchoingWellWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsEchoingWell>()),
        new(
            "polite_maw",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventPoliteMawEnabled,
            ThingsModConfig.EventPoliteMawWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsPoliteMaw>()),
        new(
            "mycelial_bank",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventMycelialBankEnabled,
            ThingsModConfig.EventMycelialBankWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsMycelialBank>()),
        new(
            "unlit_fire",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventUnlitFireEnabled,
            ThingsModConfig.EventUnlitFireWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsUnlitFire>()),
        new(
            "relic_workshop",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventRelicWorkshopEnabled,
            ThingsModConfig.EventRelicWorkshopWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsRelicWorkshop>()),
        new(
            "potion_tasting",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventPotionTastingEnabled,
            ThingsModConfig.EventPotionTastingWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsPotionTasting>()),
        new(
            "narrow_gate",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventNarrowGateEnabled,
            ThingsModConfig.EventNarrowGateWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsNarrowGate>()),
        new(
            "biting_chest",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventBitingChestEnabled,
            ThingsModConfig.EventBitingChestWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsBitingChest>()),
        new(
            "crowded_ward",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventCrowdedWardEnabled,
            ThingsModConfig.EventCrowdedWardWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsCrowdedWard>()),
        new(
            "returns_counter",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventReturnsCounterEnabled,
            ThingsModConfig.EventReturnsCounterWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsReturnsCounter>()),
        new(
            "hot_wax_box",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventHotWaxBoxEnabled,
            ThingsModConfig.EventHotWaxBoxWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsHotWaxBox>()),
        new(
            "splice_booth",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventSpliceBoothEnabled,
            ThingsModConfig.EventSpliceBoothWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsSpliceBooth>()),
        new(
            "gilded_press",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventGildedPressEnabled,
            ThingsModConfig.EventGildedPressWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsGildedPress>()),
        new(
            "crooked_counterweight",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventCrookedCounterweightEnabled,
            ThingsModConfig.EventCrookedCounterweightWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsCrookedCounterweight>()),
        new(
            "grudge_vending_machine",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventGrudgeVendingMachineEnabled,
            ThingsModConfig.EventGrudgeVendingMachineWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsGrudgeVendingMachine>()),
        new(
            "cracked_brazier",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventCrackedBrazierEnabled,
            ThingsModConfig.EventCrackedBrazierWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsCrackedBrazier>()),
        new(
            "silt_winch",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventSiltWinchEnabled,
            ThingsModConfig.EventSiltWinchWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsSiltWinch>()),
        new(
            "bronze_cauldron",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventBronzeCauldronEnabled,
            ThingsModConfig.EventBronzeCauldronWeightPercent,
            ["depths"],
            IsMinigame: true,
            IsCoopOnly: true,
            static () => ModelDb.Event<ThingsBronzeCauldron>()),
        new(
            "wall_crack_ledger",
            "THINGS_CFG_ACT_DEPTHS",
            ThingsModConfig.EventWallCrackLedgerEnabled,
            ThingsModConfig.EventWallCrackLedgerWeightPercent,
            ["depths"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsWallCrackLedger>()),

        // Co-op shared across Hive / Depths / Glory (1)
        new(
            "spiked_door",
            "THINGS_CFG_ACT_COOP_SHARED",
            ThingsModConfig.EventSpikedDoorEnabled,
            ThingsModConfig.EventSpikedDoorWeightPercent,
            ["hive", "depths", "glory"],
            IsMinigame: false,
            IsCoopOnly: true,
            static () => ModelDb.Event<ThingsSpikedDoor>()),

        // Glory (3)
        new(
            "chronometer_rig",
            "THINGS_CFG_ACT_GLORY",
            ThingsModConfig.EventChronometerRigEnabled,
            ThingsModConfig.EventChronometerRigWeightPercent,
            ["glory"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsChronometerRig>()),
        new(
            "silvered_gallery",
            "THINGS_CFG_ACT_GLORY",
            ThingsModConfig.EventSilveredGalleryEnabled,
            ThingsModConfig.EventSilveredGalleryWeightPercent,
            ["glory"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsSilveredGallery>()),
        new(
            "scales_of_vanity",
            "THINGS_CFG_ACT_GLORY",
            ThingsModConfig.EventScalesOfVanityEnabled,
            ThingsModConfig.EventScalesOfVanityWeightPercent,
            ["glory"],
            IsMinigame: false,
            IsCoopOnly: false,
            static () => ModelDb.Event<ThingsScalesOfVanity>()),
    ];

    public static string? ResolveEventBannerPath(EventConfigItem item)
    {
        if (item is null)
            return null;

        EventModel ev = item.GetEvent();
        string primaryPath = $"res://images/events/{ev.Id.Entry.ToLowerInvariant()}.png";
        if (ResourceLoader.Exists(primaryPath))
            return primaryPath;

        if (!string.IsNullOrEmpty(item.FallbackBannerPath) && ResourceLoader.Exists(item.FallbackBannerPath))
            return item.FallbackBannerPath;

        return ResourceLoader.Exists(DefaultEventFallbackBannerPath)
            ? DefaultEventFallbackBannerPath
            : null;
    }

    public static double EstimateEventSharePercent(EventConfigItem item, string? actScopeKey = null)
    {
        if (item is null || !ThingsModConfig.IsEnabled(item.EnabledKey))
            return 0.0;

        int itemWeight = ThingsModConfig.GetInt(item.WeightKey);
        if (itemWeight <= 0)
            return 0.0;

        string? targetActKey = actScopeKey ?? (item.ActScopeKeys.Length > 0 ? item.ActScopeKeys[0] : null);
        if (string.IsNullOrEmpty(targetActKey))
            return 0.0;

        string normalizedActKey = targetActKey.ToLowerInvariant();
        ActModel? act = ResolveActModel(normalizedActKey);
        if (act is null)
            return 0.0;

        Dictionary<ModelId, EventConfigItem> eventsById = GetEventsByModelId();
        IEnumerable<EventModel> pool = normalizedActKey == "depths"
            ? act.AllEvents
            : act.AllEvents.Concat(ModelDb.AllSharedEvents).Distinct();

        double totalWeight = 0.0;
        foreach (EventModel ev in pool)
        {
            if (eventsById.TryGetValue(ev.Id, out EventConfigItem? modItem))
            {
                if (ThingsModConfig.IsEnabled(modItem.EnabledKey))
                {
                    int weight = ThingsModConfig.GetInt(modItem.WeightKey);
                    if (weight > 0)
                        totalWeight += weight;
                }
            }
            else
            {
                totalWeight += 100.0;
            }
        }

        return totalWeight > 0.0 ? itemWeight * 100.0 / totalWeight : 0.0;
    }

    public static IReadOnlyList<(string ActScopeKey, double SharePercent)> EstimateEventSharesByAct(EventConfigItem item)
    {
        if (item is null || item.ActScopeKeys.Length == 0)
            return Array.Empty<(string, double)>();

        var shares = new (string ActScopeKey, double SharePercent)[item.ActScopeKeys.Length];
        for (int i = 0; i < item.ActScopeKeys.Length; i++)
        {
            string scope = item.ActScopeKeys[i];
            shares[i] = (scope, EstimateEventSharePercent(item, scope));
        }

        return shares;
    }

    public static string BuildSummaryText(bool chinese)
    {
        int enabledBosses = Bosses.Count(item =>
            ThingsModConfig.IsEnabled(item.EnabledKey) &&
            (ThingsModConfig.IsForced(item.ForcedKey) || ThingsModConfig.GetInt(item.WeightKey) > 0));
        int enabledEncounters = Encounters.Count(item =>
            ThingsModConfig.IsEnabled(item.EnabledKey) && ThingsModConfig.GetInt(item.WeightKey) > 0);
        int enabledPotions = ThingsModConfig.IsEnabled(ThingsModConfig.PotionsEnabled)
            ? Potions.Count(item => ThingsModConfig.IsEnabled(item.EnabledKey))
            : 0;
        int enabledRelics = Relics.Count(item => ThingsModConfig.IsEnabled(item.EnabledKey));
        int enabledEvents = Events.Count(item =>
            ThingsModConfig.IsEnabled(item.EnabledKey) && ThingsModConfig.GetInt(item.WeightKey) > 0);
        int enabledCards = ThingsModConfig.IsEnabled(ThingsModConfig.CardsEnabled)
            ? Cards.Count(item => ThingsModConfig.IsEnabled(item.EnabledKey))
            : 0;

        return chinese
            ? $"Boss {enabledBosses}/{Bosses.Count} · 遭遇 {enabledEncounters}/{Encounters.Count} · 药水 {enabledPotions}/{Potions.Count} · 遗物 {enabledRelics}/{Relics.Count} · 事件 {enabledEvents}/{Events.Count} · 卡牌 {enabledCards}/{Cards.Count}"
            : $"Bosses {enabledBosses}/{Bosses.Count} · Encounters {enabledEncounters}/{Encounters.Count} · Potions {enabledPotions}/{Potions.Count} · Relics {enabledRelics}/{Relics.Count} · Events {enabledEvents}/{Events.Count} · Cards {enabledCards}/{Cards.Count}";
    }

    private static ActModel? ResolveActModel(string actScopeKey) =>
        actScopeKey switch
        {
            "overgrowth" => ModelDb.Act<Overgrowth>(),
            "underdocks" => ModelDb.Act<Underdocks>(),
            "hive" => ModelDb.Act<Hive>(),
            "depths" => ModelDb.Act<ThingsDepths>(),
            "glory" => ModelDb.Act<Glory>(),
            _ => null,
        };

    private static Dictionary<ModelId, EventConfigItem> GetEventsByModelId()
    {
        if (_eventsByModelId is not null)
            return _eventsByModelId;

        var map = new Dictionary<ModelId, EventConfigItem>(Events.Count);
        foreach (EventConfigItem item in Events)
            map[item.GetEvent().Id] = item;
        _eventsByModelId = map;
        return map;
    }
}
