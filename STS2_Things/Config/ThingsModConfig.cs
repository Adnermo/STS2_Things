using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Godot;

namespace STS2_Things.Config;

/// <summary>
/// 单一配置源。文件为 <c>user://mod_configs/STS2_Things.cfg</c>（JSON），与 BaseLib 桥
/// 写入的路径、文件名与键名完全一致；RitsuLib 互操作提供器也读写同一文件。
/// </summary>
public static class ThingsModConfig
{
    public enum Category
    {
        Act,
        Boss,
        Encounter,
        Event,
        Card,
        Potion,
        Feature,
        NeowRelic,
        Audio,
        Stability,
    }

    public const string CurrentSchemaVersion = "5";
    private const int LowPerfDefaultOnSchemaVersion = 5;

    /// <summary>Boss 槽位（冲突分组）。同一槽位只能有一个强制 Boss。</summary>
    public const string SlotOvergrowth = "overgrowth";
    public const string SlotUnderdocks = "underdocks";
    public const string SlotHive = "hive";
    public const string SlotDepths = "depths";
    public const string SlotJourney = "journey";

    public sealed record Entry(
        string Key,
        Category Category,
        object Default,
        string? Slot = null,
        int Min = 0,
        int Max = 1000,
        bool LocalOnly = false);

    // ===== 键常量（单一来源：BaseLib 桥属性名、RitsuLib schema 与门控代码都引用这里）=====
    public const string SchemaVersion = "SchemaVersion";
    public const string FeatureCustomBgmEnabled = "FeatureCustomBgmEnabled";
    public const string ActDepthsEnabled = "ActDepthsEnabled";
    public const string FeatureGuaranteedDepthsEnabled = "FeatureGuaranteedDepthsEnabled";
    public const string ActJourneyEnabled = "ActJourneyEnabled";
    public const string FeatureGuaranteedJourneyEnabled = "FeatureGuaranteedJourneyEnabled";
    public const string FeatureCrossroadsEnabled = "FeatureCrossroadsEnabled";
    public const string FeatureJourneyCombatPropsEnabled = "FeatureJourneyCombatPropsEnabled";
    public const string FeatureDefensiveEngineGuardsEnabled = "FeatureDefensiveEngineGuardsEnabled";
    public const string FeatureMobileModeEnabled = "FeatureMobileModeEnabled";
    public const string FeatureLowPerfModeEnabled = "FeatureLowPerfModeEnabled";
    public const string BossOnlyModBosses = "BossOnlyModBosses";
    public const string BossOriginFogmogWeightPercent = "BossOriginFogmogWeightPercent";
    public const string BossOriginFogmogStatPercent = "BossOriginFogmogStatPercent";
    public const string BossScaleBeetleWeightPercent = "BossScaleBeetleWeightPercent";
    public const string BossScaleBeetleStatPercent = "BossScaleBeetleStatPercent";
    public const string BossSnappingJaxtreeWeightPercent = "BossSnappingJaxtreeWeightPercent";
    public const string BossSnappingJaxtreeStatPercent = "BossSnappingJaxtreeStatPercent";
    public const string BossGravetideSlugWeightPercent = "BossGravetideSlugWeightPercent";
    public const string BossGravetideSlugStatPercent = "BossGravetideSlugStatPercent";
    public const string BossTheLegacyWeightPercent = "BossTheLegacyWeightPercent";
    public const string BossTheLegacyStatPercent = "BossTheLegacyStatPercent";
    public const string BossBowlbugProgenitorWeightPercent = "BossBowlbugProgenitorWeightPercent";
    public const string BossBowlbugProgenitorStatPercent = "BossBowlbugProgenitorStatPercent";
    public const string BossCaveGodWeightPercent = "BossCaveGodWeightPercent";
    public const string BossCaveGodStatPercent = "BossCaveGodStatPercent";
    public const string BossHumanFaceTowerWeightPercent = "BossHumanFaceTowerWeightPercent";
    public const string BossHumanFaceTowerStatPercent = "BossHumanFaceTowerStatPercent";
    public const string BossAbyssalInkmawWeightPercent = "BossAbyssalInkmawWeightPercent";
    public const string BossAbyssalInkmawStatPercent = "BossAbyssalInkmawStatPercent";
    public const string BossImaginationBeastWeightPercent = "BossImaginationBeastWeightPercent";
    public const string BossImaginationBeastStatPercent = "BossImaginationBeastStatPercent";
    public const string BossSunAndMoonWeightPercent = "BossSunAndMoonWeightPercent";
    public const string BossSunAndMoonStatPercent = "BossSunAndMoonStatPercent";
    public const string EncounterSoulRoesWeightPercent = "EncounterSoulRoesWeightPercent";
    public const string EncounterSoulRoesStatPercent = "EncounterSoulRoesStatPercent";

    // ---- 遭遇战：Boss ----
    public const string BossOriginFogmogEnabled = "BossOriginFogmogEnabled";
    public const string BossOriginFogmogForced = "BossOriginFogmogForced";
    public const string BossScaleBeetleEnabled = "BossScaleBeetleEnabled";
    public const string BossScaleBeetleForced = "BossScaleBeetleForced";
    public const string BossSnappingJaxtreeEnabled = "BossSnappingJaxtreeEnabled";
    public const string BossSnappingJaxtreeForced = "BossSnappingJaxtreeForced";
    public const string BossGravetideSlugEnabled = "BossGravetideSlugEnabled";
    public const string BossGravetideSlugForced = "BossGravetideSlugForced";
    public const string BossTheLegacyEnabled = "BossTheLegacyEnabled";
    public const string BossTheLegacyForced = "BossTheLegacyForced";
    public const string BossBowlbugProgenitorEnabled = "BossBowlbugProgenitorEnabled";
    public const string BossBowlbugProgenitorForced = "BossBowlbugProgenitorForced";
    public const string BossCaveGodEnabled = "BossCaveGodEnabled";
    public const string BossCaveGodForced = "BossCaveGodForced";
    public const string BossHumanFaceTowerEnabled = "BossHumanFaceTowerEnabled";
    public const string BossHumanFaceTowerForced = "BossHumanFaceTowerForced";
    public const string BossAbyssalInkmawEnabled = "BossAbyssalInkmawEnabled";
    public const string BossAbyssalInkmawForced = "BossAbyssalInkmawForced";
    public const string BossImaginationBeastEnabled = "BossImaginationBeastEnabled";
    public const string BossImaginationBeastForced = "BossImaginationBeastForced";
    public const string BossSunAndMoonEnabled = "BossSunAndMoonEnabled";
    public const string BossSunAndMoonForced = "BossSunAndMoonForced";

    // ---- 遭遇战：非 Boss ----
    public const string EncounterSoulRoesEnabled = "EncounterSoulRoesEnabled";
    public const string EncounterQuirkyHopperEnabled = "EncounterQuirkyHopperEnabled";
    public const string EncounterQuirkyHopperWeightPercent = "EncounterQuirkyHopperWeightPercent";
    public const string EncounterQuirkyHopperStatPercent = "EncounterQuirkyHopperStatPercent";
    public const string EncounterHangingWormsWeakEnabled = "EncounterHangingWormsWeakEnabled";
    public const string EncounterHangingWormsWeakWeightPercent = "EncounterHangingWormsWeakWeightPercent";
    public const string EncounterHangingWormsWeakStatPercent = "EncounterHangingWormsWeakStatPercent";
    public const string EncounterHangingCocoonWeakEnabled = "EncounterHangingCocoonWeakEnabled";
    public const string EncounterHangingCocoonWeakWeightPercent = "EncounterHangingCocoonWeakWeightPercent";
    public const string EncounterHangingCocoonWeakStatPercent = "EncounterHangingCocoonWeakStatPercent";
    public const string EncounterBloodwingMothNormalEnabled = "EncounterBloodwingMothNormalEnabled";
    public const string EncounterBloodwingMothNormalWeightPercent = "EncounterBloodwingMothNormalWeightPercent";
    public const string EncounterBloodwingMothNormalStatPercent = "EncounterBloodwingMothNormalStatPercent";
    public const string EncounterLagavulinHatchlingWeakEnabled = "EncounterLagavulinHatchlingWeakEnabled";
    public const string EncounterLagavulinHatchlingWeakWeightPercent = "EncounterLagavulinHatchlingWeakWeightPercent";
    public const string EncounterLagavulinHatchlingWeakStatPercent = "EncounterLagavulinHatchlingWeakStatPercent";

    // ---- 遭遇战：深处（普通/弱怪/精英）----
    public const string EncounterLanternFishWeakEnabled = "EncounterLanternFishWeakEnabled";
    public const string EncounterLanternFishWeakWeightPercent = "EncounterLanternFishWeakWeightPercent";
    public const string EncounterLanternFishWeakStatPercent = "EncounterLanternFishWeakStatPercent";
    public const string EncounterSanguineLeechWeakEnabled = "EncounterSanguineLeechWeakEnabled";
    public const string EncounterSanguineLeechWeakWeightPercent = "EncounterSanguineLeechWeakWeightPercent";
    public const string EncounterSanguineLeechWeakStatPercent = "EncounterSanguineLeechWeakStatPercent";
    public const string EncounterCaveMawWeakEnabled = "EncounterCaveMawWeakEnabled";
    public const string EncounterCaveMawWeakWeightPercent = "EncounterCaveMawWeakWeightPercent";
    public const string EncounterCaveMawWeakStatPercent = "EncounterCaveMawWeakStatPercent";
    public const string EncounterFleetingEchoWeakEnabled = "EncounterFleetingEchoWeakEnabled";
    public const string EncounterFleetingEchoWeakWeightPercent = "EncounterFleetingEchoWeakWeightPercent";
    public const string EncounterFleetingEchoWeakStatPercent = "EncounterFleetingEchoWeakStatPercent";
    public const string EncounterSnailTrioWeakEnabled = "EncounterSnailTrioWeakEnabled";
    public const string EncounterSnailTrioWeakWeightPercent = "EncounterSnailTrioWeakWeightPercent";
    public const string EncounterSnailTrioWeakStatPercent = "EncounterSnailTrioWeakStatPercent";
    public const string EncounterScalePeelerWeakEnabled = "EncounterScalePeelerWeakEnabled";
    public const string EncounterScalePeelerWeakWeightPercent = "EncounterScalePeelerWeakWeightPercent";
    public const string EncounterScalePeelerWeakStatPercent = "EncounterScalePeelerWeakStatPercent";
    public const string EncounterLanternFishEnabled = "EncounterLanternFishEnabled";
    public const string EncounterLanternFishWeightPercent = "EncounterLanternFishWeightPercent";
    public const string EncounterLanternFishStatPercent = "EncounterLanternFishStatPercent";
    public const string EncounterSanguineLeechEnabled = "EncounterSanguineLeechEnabled";
    public const string EncounterSanguineLeechWeightPercent = "EncounterSanguineLeechWeightPercent";
    public const string EncounterSanguineLeechStatPercent = "EncounterSanguineLeechStatPercent";
    public const string EncounterLeechMotherEnabled = "EncounterLeechMotherEnabled";
    public const string EncounterLeechMotherWeightPercent = "EncounterLeechMotherWeightPercent";
    public const string EncounterLeechMotherStatPercent = "EncounterLeechMotherStatPercent";
    public const string EncounterSilkMothTrioEnabled = "EncounterSilkMothTrioEnabled";
    public const string EncounterSilkMothTrioWeightPercent = "EncounterSilkMothTrioWeightPercent";
    public const string EncounterSilkMothTrioStatPercent = "EncounterSilkMothTrioStatPercent";
    public const string EncounterChromaticSlimeEnabled = "EncounterChromaticSlimeEnabled";
    public const string EncounterChromaticSlimeWeightPercent = "EncounterChromaticSlimeWeightPercent";
    public const string EncounterChromaticSlimeStatPercent = "EncounterChromaticSlimeStatPercent";
    public const string EncounterSpongeLeechEnabled = "EncounterSpongeLeechEnabled";
    public const string EncounterSpongeLeechWeightPercent = "EncounterSpongeLeechWeightPercent";
    public const string EncounterSpongeLeechStatPercent = "EncounterSpongeLeechStatPercent";
    public const string EncounterLanternSpongeEnabled = "EncounterLanternSpongeEnabled";
    public const string EncounterLanternSpongeWeightPercent = "EncounterLanternSpongeWeightPercent";
    public const string EncounterLanternSpongeStatPercent = "EncounterLanternSpongeStatPercent";
    public const string EncounterSilkSnailEnabled = "EncounterSilkSnailEnabled";
    public const string EncounterSilkSnailWeightPercent = "EncounterSilkSnailWeightPercent";
    public const string EncounterSilkSnailStatPercent = "EncounterSilkSnailStatPercent";
    public const string EncounterScalePeelerEnabled = "EncounterScalePeelerEnabled";
    public const string EncounterScalePeelerWeightPercent = "EncounterScalePeelerWeightPercent";
    public const string EncounterScalePeelerStatPercent = "EncounterScalePeelerStatPercent";
    public const string EncounterCaveMawLanternEnabled = "EncounterCaveMawLanternEnabled";
    public const string EncounterCaveMawLanternWeightPercent = "EncounterCaveMawLanternWeightPercent";
    public const string EncounterCaveMawLanternStatPercent = "EncounterCaveMawLanternStatPercent";
    public const string EncounterMycorrhizalTwinsEnabled = "EncounterMycorrhizalTwinsEnabled";
    public const string EncounterMycorrhizalTwinsWeightPercent = "EncounterMycorrhizalTwinsWeightPercent";
    public const string EncounterMycorrhizalTwinsStatPercent = "EncounterMycorrhizalTwinsStatPercent";
    public const string EncounterReverseSalamanderEnabled = "EncounterReverseSalamanderEnabled";
    public const string EncounterReverseSalamanderWeightPercent = "EncounterReverseSalamanderWeightPercent";
    public const string EncounterReverseSalamanderStatPercent = "EncounterReverseSalamanderStatPercent";
    public const string EncounterRadioJellyfishEnabled = "EncounterRadioJellyfishEnabled";
    public const string EncounterRadioJellyfishWeightPercent = "EncounterRadioJellyfishWeightPercent";
    public const string EncounterRadioJellyfishStatPercent = "EncounterRadioJellyfishStatPercent";
    public const string EncounterHumanFaceColumnEnabled = "EncounterHumanFaceColumnEnabled";
    public const string EncounterHumanFaceColumnWeightPercent = "EncounterHumanFaceColumnWeightPercent";
    public const string EncounterHumanFaceColumnStatPercent = "EncounterHumanFaceColumnStatPercent";

    // ---- 遭遇战：征程（弱怪/长廊常规/列车专属/精英）----
    public const string EncounterTetraConstructWeakEnabled = "EncounterTetraConstructWeakEnabled";
    public const string EncounterTetraConstructWeakWeightPercent = "EncounterTetraConstructWeakWeightPercent";
    public const string EncounterTetraConstructWeakStatPercent = "EncounterTetraConstructWeakStatPercent";
    public const string EncounterStainedGlassSparrowsWeakEnabled = "EncounterStainedGlassSparrowsWeakEnabled";
    public const string EncounterStainedGlassSparrowsWeakWeightPercent = "EncounterStainedGlassSparrowsWeakWeightPercent";
    public const string EncounterStainedGlassSparrowsWeakStatPercent = "EncounterStainedGlassSparrowsWeakStatPercent";
    public const string EncounterMisprintTypeImpsWeakEnabled = "EncounterMisprintTypeImpsWeakEnabled";
    public const string EncounterMisprintTypeImpsWeakWeightPercent = "EncounterMisprintTypeImpsWeakWeightPercent";
    public const string EncounterMisprintTypeImpsWeakStatPercent = "EncounterMisprintTypeImpsWeakStatPercent";
    public const string EncounterArsonistEnabled = "EncounterArsonistEnabled";
    public const string EncounterArsonistWeightPercent = "EncounterArsonistWeightPercent";
    public const string EncounterArsonistStatPercent = "EncounterArsonistStatPercent";
    public const string EncounterSunMoonTotemsEnabled = "EncounterSunMoonTotemsEnabled";
    public const string EncounterSunMoonTotemsWeightPercent = "EncounterSunMoonTotemsWeightPercent";
    public const string EncounterSunMoonTotemsStatPercent = "EncounterSunMoonTotemsStatPercent";
    public const string EncounterLanternSnufferEnabled = "EncounterLanternSnufferEnabled";
    public const string EncounterLanternSnufferWeightPercent = "EncounterLanternSnufferWeightPercent";
    public const string EncounterLanternSnufferStatPercent = "EncounterLanternSnufferStatPercent";
    public const string EncounterTimewarpPocketwatchEnabled = "EncounterTimewarpPocketwatchEnabled";
    public const string EncounterTimewarpPocketwatchWeightPercent = "EncounterTimewarpPocketwatchWeightPercent";
    public const string EncounterTimewarpPocketwatchStatPercent = "EncounterTimewarpPocketwatchStatPercent";
    public const string EncounterTwinAstrolabeEnabled = "EncounterTwinAstrolabeEnabled";
    public const string EncounterTwinAstrolabeWeightPercent = "EncounterTwinAstrolabeWeightPercent";
    public const string EncounterTwinAstrolabeStatPercent = "EncounterTwinAstrolabeStatPercent";
    public const string EncounterCorridorMasonEnabled = "EncounterCorridorMasonEnabled";
    public const string EncounterCorridorMasonWeightPercent = "EncounterCorridorMasonWeightPercent";
    public const string EncounterCorridorMasonStatPercent = "EncounterCorridorMasonStatPercent";
    public const string EncounterUnframedPortraitEnabled = "EncounterUnframedPortraitEnabled";
    public const string EncounterUnframedPortraitWeightPercent = "EncounterUnframedPortraitWeightPercent";
    public const string EncounterUnframedPortraitStatPercent = "EncounterUnframedPortraitStatPercent";
    public const string EncounterTicketInspectorEnabled = "EncounterTicketInspectorEnabled";
    public const string EncounterTicketInspectorWeightPercent = "EncounterTicketInspectorWeightPercent";
    public const string EncounterTicketInspectorStatPercent = "EncounterTicketInspectorStatPercent";
    public const string EncounterDiningCarWaiterEnabled = "EncounterDiningCarWaiterEnabled";
    public const string EncounterDiningCarWaiterWeightPercent = "EncounterDiningCarWaiterWeightPercent";
    public const string EncounterDiningCarWaiterStatPercent = "EncounterDiningCarWaiterStatPercent";
    public const string EncounterTeapotCrabSeagullEnabled = "EncounterTeapotCrabSeagullEnabled";
    public const string EncounterTeapotCrabSeagullWeightPercent = "EncounterTeapotCrabSeagullWeightPercent";
    public const string EncounterTeapotCrabSeagullStatPercent = "EncounterTeapotCrabSeagullStatPercent";
    public const string EncounterFoghornSignalmanEnabled = "EncounterFoghornSignalmanEnabled";
    public const string EncounterFoghornSignalmanWeightPercent = "EncounterFoghornSignalmanWeightPercent";
    public const string EncounterFoghornSignalmanStatPercent = "EncounterFoghornSignalmanStatPercent";
    public const string EncounterBrakeFiendEnabled = "EncounterBrakeFiendEnabled";
    public const string EncounterBrakeFiendWeightPercent = "EncounterBrakeFiendWeightPercent";
    public const string EncounterBrakeFiendStatPercent = "EncounterBrakeFiendStatPercent";
    public const string EncounterCoalbellyFurnaceEnabled = "EncounterCoalbellyFurnaceEnabled";
    public const string EncounterCoalbellyFurnaceWeightPercent = "EncounterCoalbellyFurnaceWeightPercent";
    public const string EncounterCoalbellyFurnaceStatPercent = "EncounterCoalbellyFurnaceStatPercent";
    public const string EncounterCorsairGalleonEnabled = "EncounterCorsairGalleonEnabled";
    public const string EncounterCorsairGalleonWeightPercent = "EncounterCorsairGalleonWeightPercent";
    public const string EncounterCorsairGalleonStatPercent = "EncounterCorsairGalleonStatPercent";
    public const string EncounterEclipseDevourerEnabled = "EncounterEclipseDevourerEnabled";
    public const string EncounterEclipseDevourerWeightPercent = "EncounterEclipseDevourerWeightPercent";
    public const string EncounterEclipseDevourerStatPercent = "EncounterEclipseDevourerStatPercent";
    public const string EncounterVakuuRemnantEnabled = "EncounterVakuuRemnantEnabled";
    public const string EncounterVakuuRemnantWeightPercent = "EncounterVakuuRemnantWeightPercent";
    public const string EncounterVakuuRemnantStatPercent = "EncounterVakuuRemnantStatPercent";
    public const string EncounterGreedyTomeEnabled = "EncounterGreedyTomeEnabled";
    public const string EncounterGreedyTomeWeightPercent = "EncounterGreedyTomeWeightPercent";
    public const string EncounterGreedyTomeStatPercent = "EncounterGreedyTomeStatPercent";

    // ---- 事件 ----
    public const string EventRobberyFakeMerchantEnabled = "EventRobberyFakeMerchantEnabled";
    public const string EventRobberyFakeMerchantWeightPercent = "EventRobberyFakeMerchantWeightPercent";
    public const string EventBackroomsEnabled = "EventBackroomsEnabled";
    public const string EventBackroomsWeightPercent = "EventBackroomsWeightPercent";
    public const string EventMedusaEnabled = "EventMedusaEnabled";
    public const string EventMedusaWeightPercent = "EventMedusaWeightPercent";
    public const string EventCuttingItCloseEnabled = "EventCuttingItCloseEnabled";
    public const string EventCuttingItCloseWeightPercent = "EventCuttingItCloseWeightPercent";
    public const string EventRealityAlignedHousesEnabled = "EventRealityAlignedHousesEnabled";
    public const string EventRealityAlignedHousesWeightPercent = "EventRealityAlignedHousesWeightPercent";
    public const string EventShadowCloakroomEnabled = "EventShadowCloakroomEnabled";
    public const string EventShadowCloakroomWeightPercent = "EventShadowCloakroomWeightPercent";
    public const string EventEchoingWellEnabled = "EventEchoingWellEnabled";
    public const string EventEchoingWellWeightPercent = "EventEchoingWellWeightPercent";
    public const string EventPoliteMawEnabled = "EventPoliteMawEnabled";
    public const string EventPoliteMawWeightPercent = "EventPoliteMawWeightPercent";
    public const string EventMycelialBankEnabled = "EventMycelialBankEnabled";
    public const string EventMycelialBankWeightPercent = "EventMycelialBankWeightPercent";
    public const string EventUnlitFireEnabled = "EventUnlitFireEnabled";
    public const string EventUnlitFireWeightPercent = "EventUnlitFireWeightPercent";
    public const string EventRelicWorkshopEnabled = "EventRelicWorkshopEnabled";
    public const string EventRelicWorkshopWeightPercent = "EventRelicWorkshopWeightPercent";
    public const string EventPotionTastingEnabled = "EventPotionTastingEnabled";
    public const string EventPotionTastingWeightPercent = "EventPotionTastingWeightPercent";
    public const string EventNarrowGateEnabled = "EventNarrowGateEnabled";
    public const string EventNarrowGateWeightPercent = "EventNarrowGateWeightPercent";
    public const string EventBitingChestEnabled = "EventBitingChestEnabled";
    public const string EventBitingChestWeightPercent = "EventBitingChestWeightPercent";
    public const string EventCrowdedWardEnabled = "EventCrowdedWardEnabled";
    public const string EventCrowdedWardWeightPercent = "EventCrowdedWardWeightPercent";
    public const string EventReturnsCounterEnabled = "EventReturnsCounterEnabled";
    public const string EventReturnsCounterWeightPercent = "EventReturnsCounterWeightPercent";
    public const string EventHotWaxBoxEnabled = "EventHotWaxBoxEnabled";
    public const string EventHotWaxBoxWeightPercent = "EventHotWaxBoxWeightPercent";
    public const string EventWarmRoyalCellEnabled = "EventWarmRoyalCellEnabled";
    public const string EventWarmRoyalCellWeightPercent = "EventWarmRoyalCellWeightPercent";
    public const string EventSpliceBoothEnabled = "EventSpliceBoothEnabled";
    public const string EventSpliceBoothWeightPercent = "EventSpliceBoothWeightPercent";
    public const string EventGildedPressEnabled = "EventGildedPressEnabled";
    public const string EventGildedPressWeightPercent = "EventGildedPressWeightPercent";
    public const string EventCrookedCounterweightEnabled = "EventCrookedCounterweightEnabled";
    public const string EventCrookedCounterweightWeightPercent = "EventCrookedCounterweightWeightPercent";
    public const string EventAntSortingTableEnabled = "EventAntSortingTableEnabled";
    public const string EventAntSortingTableWeightPercent = "EventAntSortingTableWeightPercent";
    public const string EventGrudgeVendingMachineEnabled = "EventGrudgeVendingMachineEnabled";
    public const string EventGrudgeVendingMachineWeightPercent = "EventGrudgeVendingMachineWeightPercent";
    public const string EventBlindCrabInkwellEnabled = "EventBlindCrabInkwellEnabled";
    public const string EventBlindCrabInkwellWeightPercent = "EventBlindCrabInkwellWeightPercent";
    public const string EventChronometerRigEnabled = "EventChronometerRigEnabled";
    public const string EventChronometerRigWeightPercent = "EventChronometerRigWeightPercent";
    public const string EventSilveredGalleryEnabled = "EventSilveredGalleryEnabled";
    public const string EventSilveredGalleryWeightPercent = "EventSilveredGalleryWeightPercent";
    public const string EventCrackedBrazierEnabled = "EventCrackedBrazierEnabled";
    public const string EventCrackedBrazierWeightPercent = "EventCrackedBrazierWeightPercent";
    public const string EventSiltWinchEnabled = "EventSiltWinchEnabled";
    public const string EventSiltWinchWeightPercent = "EventSiltWinchWeightPercent";
    public const string EventBilgeMinesEnabled = "EventBilgeMinesEnabled";
    public const string EventBilgeMinesWeightPercent = "EventBilgeMinesWeightPercent";
    public const string EventMossRuneLoomEnabled = "EventMossRuneLoomEnabled";
    public const string EventMossRuneLoomWeightPercent = "EventMossRuneLoomWeightPercent";
    public const string EventClamClawEnabled = "EventClamClawEnabled";
    public const string EventClamClawWeightPercent = "EventClamClawWeightPercent";
    public const string EventForestPlinkoEnabled = "EventForestPlinkoEnabled";
    public const string EventForestPlinkoWeightPercent = "EventForestPlinkoWeightPercent";
    public const string EventBronzeCauldronEnabled = "EventBronzeCauldronEnabled";
    public const string EventBronzeCauldronWeightPercent = "EventBronzeCauldronWeightPercent";
    public const string EventLendingVineEnabled = "EventLendingVineEnabled";
    public const string EventLendingVineWeightPercent = "EventLendingVineWeightPercent";
    public const string EventOverstuffedBroodEnabled = "EventOverstuffedBroodEnabled";
    public const string EventOverstuffedBroodWeightPercent = "EventOverstuffedBroodWeightPercent";
    public const string EventScalesOfVanityEnabled = "EventScalesOfVanityEnabled";
    public const string EventScalesOfVanityWeightPercent = "EventScalesOfVanityWeightPercent";
    public const string EventWallCrackLedgerEnabled = "EventWallCrackLedgerEnabled";
    public const string EventWallCrackLedgerWeightPercent = "EventWallCrackLedgerWeightPercent";
    public const string EventSpikedDoorEnabled = "EventSpikedDoorEnabled";
    public const string EventSpikedDoorWeightPercent = "EventSpikedDoorWeightPercent";
    public const string EventAbruptDeckEnabled = "EventAbruptDeckEnabled";
    public const string EventAbruptDeckWeightPercent = "EventAbruptDeckWeightPercent";
    public const string EventCrackedArmillaryEnabled = "EventCrackedArmillaryEnabled";
    public const string EventCrackedArmillaryWeightPercent = "EventCrackedArmillaryWeightPercent";
    public const string EventFadedMilestoneEnabled = "EventFadedMilestoneEnabled";
    public const string EventFadedMilestoneWeightPercent = "EventFadedMilestoneWeightPercent";
    public const string EventHalfStarryNightEnabled = "EventHalfStarryNightEnabled";
    public const string EventHalfStarryNightWeightPercent = "EventHalfStarryNightWeightPercent";
    public const string EventCorridorLanternEnabled = "EventCorridorLanternEnabled";
    public const string EventCorridorLanternWeightPercent = "EventCorridorLanternWeightPercent";
    public const string EventDraftyWindowEnabled = "EventDraftyWindowEnabled";
    public const string EventDraftyWindowWeightPercent = "EventDraftyWindowWeightPercent";
    public const string EventEclipsedSundialEnabled = "EventEclipsedSundialEnabled";
    public const string EventEclipsedSundialWeightPercent = "EventEclipsedSundialWeightPercent";
    public const string EventMisfiledCatalogEnabled = "EventMisfiledCatalogEnabled";
    public const string EventMisfiledCatalogWeightPercent = "EventMisfiledCatalogWeightPercent";
    public const string EventAstrolabeForkEnabled = "EventAstrolabeForkEnabled";
    public const string EventAstrolabeForkWeightPercent = "EventAstrolabeForkWeightPercent";
    public const string EventDawnDuskLineEnabled = "EventDawnDuskLineEnabled";
    public const string EventDawnDuskLineWeightPercent = "EventDawnDuskLineWeightPercent";
    public const string EventMoonphaseWellEnabled = "EventMoonphaseWellEnabled";
    public const string EventMoonphaseWellWeightPercent = "EventMoonphaseWellWeightPercent";
    public const string EventTwinLecternsEnabled = "EventTwinLecternsEnabled";
    public const string EventTwinLecternsWeightPercent = "EventTwinLecternsWeightPercent";
    public const string EventSunDriedMoonlightEnabled = "EventSunDriedMoonlightEnabled";
    public const string EventSunDriedMoonlightWeightPercent = "EventSunDriedMoonlightWeightPercent";
    public const string EventLuggageRackEnabled = "EventLuggageRackEnabled";
    public const string EventLuggageRackWeightPercent = "EventLuggageRackWeightPercent";
    public const string EventAfterHoursGalleyEnabled = "EventAfterHoursGalleyEnabled";
    public const string EventAfterHoursGalleyWeightPercent = "EventAfterHoursGalleyWeightPercent";
    public const string EventCoalTenderEnabled = "EventCoalTenderEnabled";
    public const string EventCoalTenderWeightPercent = "EventCoalTenderWeightPercent";
    public const string EventOpenSeaWindowEnabled = "EventOpenSeaWindowEnabled";
    public const string EventOpenSeaWindowWeightPercent = "EventOpenSeaWindowWeightPercent";
    public const string EventUnclaimedFreightEnabled = "EventUnclaimedFreightEnabled";
    public const string EventUnclaimedFreightWeightPercent = "EventUnclaimedFreightWeightPercent";
    public const string EventBackwardClockEnabled = "EventBackwardClockEnabled";
    public const string EventBackwardClockWeightPercent = "EventBackwardClockWeightPercent";
    public const string EventBountyPosterEnabled = "EventBountyPosterEnabled";
    public const string EventBountyPosterWeightPercent = "EventBountyPosterWeightPercent";
    public const string EventRegisteredMailEnabled = "EventRegisteredMailEnabled";
    public const string EventRegisteredMailWeightPercent = "EventRegisteredMailWeightPercent";
    public const string EventStarBlankEnabled = "EventStarBlankEnabled";
    public const string EventStarBlankWeightPercent = "EventStarBlankWeightPercent";
    public const string EventClockworkFinchEventEnabled = "EventClockworkFinchEventEnabled";
    public const string EventClockworkFinchEventWeightPercent = "EventClockworkFinchEventWeightPercent";
    public const string EventStampBookEventEnabled = "EventStampBookEventEnabled";
    public const string EventStampBookEventWeightPercent = "EventStampBookEventWeightPercent";
    public const string EventRotatingBinderyEnabled = "EventRotatingBinderyEnabled";
    public const string EventRotatingBinderyWeightPercent = "EventRotatingBinderyWeightPercent";
    public const string EventStarlightBarCarEnabled = "EventStarlightBarCarEnabled";
    public const string EventStarlightBarCarWeightPercent = "EventStarlightBarCarWeightPercent";
    public const string EventSeaSignalSwitchboxEnabled = "EventSeaSignalSwitchboxEnabled";
    public const string EventSeaSignalSwitchboxWeightPercent = "EventSeaSignalSwitchboxWeightPercent";
    public const string EventDivingBellEnabled = "EventDivingBellEnabled";
    public const string EventDivingBellWeightPercent = "EventDivingBellWeightPercent";
    public const string EventOneItemCurioEnabled = "EventOneItemCurioEnabled";
    public const string EventOneItemCurioWeightPercent = "EventOneItemCurioWeightPercent";
    public const string EventSunkenPostboxEnabled = "EventSunkenPostboxEnabled";
    public const string EventSunkenPostboxWeightPercent = "EventSunkenPostboxWeightPercent";
    public const string EventWeightlessScaleEnabled = "EventWeightlessScaleEnabled";
    public const string EventWeightlessScaleWeightPercent = "EventWeightlessScaleWeightPercent";
    public const string EventTrainAuctionEnabled = "EventTrainAuctionEnabled";
    public const string EventTrainAuctionWeightPercent = "EventTrainAuctionWeightPercent";
    public const string EventCorridorAuctionEnabled = "EventCorridorAuctionEnabled";
    public const string EventCorridorAuctionWeightPercent = "EventCorridorAuctionWeightPercent";
    public const string EventTidalSmugglerTunnelEnabled = "EventTidalSmugglerTunnelEnabled";
    public const string EventTidalSmugglerTunnelWeightPercent = "EventTidalSmugglerTunnelWeightPercent";
    public const string EventThreeLyingCrowsEnabled = "EventThreeLyingCrowsEnabled";
    public const string EventThreeLyingCrowsWeightPercent = "EventThreeLyingCrowsWeightPercent";
    public const string EventSilentBanquetEnabled = "EventSilentBanquetEnabled";
    public const string EventSilentBanquetWeightPercent = "EventSilentBanquetWeightPercent";
    public const string EventBitterQuarrelEnabled = "EventBitterQuarrelEnabled";
    public const string EventBitterQuarrelWeightPercent = "EventBitterQuarrelWeightPercent";
    public const string EventStackedDeckEnabled = "EventStackedDeckEnabled";
    public const string EventStackedDeckWeightPercent = "EventStackedDeckWeightPercent";
    public const string EventRoadNotTakenEnabled = "EventRoadNotTakenEnabled";
    public const string EventRoadNotTakenWeightPercent = "EventRoadNotTakenWeightPercent";
    public const string EventPhilosopherStoneEventEnabled = "EventPhilosopherStoneEventEnabled";
    public const string EventPhilosopherStoneEventWeightPercent = "EventPhilosopherStoneEventWeightPercent";
    public const string EventGildedScarabEventEnabled = "EventGildedScarabEventEnabled";
    public const string EventGildedScarabEventWeightPercent = "EventGildedScarabEventWeightPercent";
    public const string EventLingeringAlembicEnabled = "EventLingeringAlembicEnabled";
    public const string EventLingeringAlembicWeightPercent = "EventLingeringAlembicWeightPercent";
    public const string EventVolunteersBurdenEnabled = "EventVolunteersBurdenEnabled";
    public const string EventVolunteersBurdenWeightPercent = "EventVolunteersBurdenWeightPercent";

    // ---- 卡牌 ----
    public const string CardsEnabled = "CardsEnabled";
    public const string CardCollisionEnabled = "CardCollisionEnabled";
    public const string CardReuseEnabled = "CardReuseEnabled";
    public const string CardSoulfyshDiseaseEnabled = "CardSoulfyshDiseaseEnabled";
    public const string CardPackUpEnabled = "CardPackUpEnabled";
    public const string CardDestroyEvidenceEnabled = "CardDestroyEvidenceEnabled";
    public const string CardGeneReprogrammingEnabled = "CardGeneReprogrammingEnabled";
    public const string CardComputeReallocationEnabled = "CardComputeReallocationEnabled";
    public const string CardPamperEnabled = "CardPamperEnabled";
    public const string CardSoulPlunderEnabled = "CardSoulPlunderEnabled";

    // ---- 药水 ----
    public const string PotionsEnabled = "PotionsEnabled";
    public const string PotionSealingWaxEnabled = "PotionSealingWaxEnabled";
    public const string PotionPorcelainSealEnabled = "PotionPorcelainSealEnabled";
    public const string PotionPrismPhialEnabled = "PotionPrismPhialEnabled";
    public const string PotionHearthsideBrewEnabled = "PotionHearthsideBrewEnabled";
    public const string PotionCinderJarEnabled = "PotionCinderJarEnabled";
    public const string PotionSiftingTonicEnabled = "PotionSiftingTonicEnabled";
    public const string PotionQuicksilverDropEnabled = "PotionQuicksilverDropEnabled";
    public const string PotionSharedKettleEnabled = "PotionSharedKettleEnabled";
    public const string PotionNegentropyEnabled = "PotionNegentropyEnabled";
    public const string PotionScaldingDraughtEnabled = "PotionScaldingDraughtEnabled";
    public const string PotionLancetVinegarEnabled = "PotionLancetVinegarEnabled";
    public const string PotionSlickOilEnabled = "PotionSlickOilEnabled";
    public const string PotionMiasmaSacEnabled = "PotionMiasmaSacEnabled";
    public const string PotionSleightInkEnabled = "PotionSleightInkEnabled";
    public const string PotionVitreousSerumEnabled = "PotionVitreousSerumEnabled";
    public const string PotionSupercoolantEnabled = "PotionSupercoolantEnabled";
    public const string PotionKnellOilEnabled = "PotionKnellOilEnabled";
    public const string PotionTollAshEnabled = "PotionTollAshEnabled";
    public const string PotionSovereignPolishEnabled = "PotionSovereignPolishEnabled";
    public const string PotionStarlightQuenchEnabled = "PotionStarlightQuenchEnabled";
    public const string PotionStarforgeGritEnabled = "PotionStarforgeGritEnabled";
    public const string PotionTetraCorePlasmaEnabled = "PotionTetraCorePlasmaEnabled";
    public const string PotionClarifyingTonicEnabled = "PotionClarifyingTonicEnabled";
    public const string PotionVenomCatalystEnabled = "PotionVenomCatalystEnabled";
    public const string PotionMerchantsRebateEnabled = "PotionMerchantsRebateEnabled";

    // ---- 商人猜拳 ----
    public const string FeatureMerchantBargainEnabled = "FeatureMerchantBargainEnabled";

    // ---- 涅奥起始遗物 ----
    public const string NeowRelicCurseRemoverEnabled = "NeowRelicCurseRemoverEnabled";
    public const string NeowRelicWhiteFlagEnabled = "NeowRelicWhiteFlagEnabled";
    public const string NeowRelicMagicGloveEnabled = "NeowRelicMagicGloveEnabled";

    // Legacy v1.x key aliases supported during one-time migration to SchemaVersion 5.
    private static readonly IReadOnlyDictionary<string, string[]> LegacyKeyAliases =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [FeatureCustomBgmEnabled] = ["CustomBgmEnabled", "EnableCustomBgm"],
            [FeatureMerchantBargainEnabled] = ["MerchantBargainEnabled", "EnableMerchantBargain"],
            [FeatureDefensiveEngineGuardsEnabled] = ["DefensiveEngineGuardsEnabled"],
        };

    /// <summary>规范顺序即冲突裁决顺序：同槽位第一个强制项生效。</summary>
    public static readonly IReadOnlyList<Entry> Entries =
    [
        new(FeatureCustomBgmEnabled, Category.Audio, Default: true),
        new(ActDepthsEnabled, Category.Act, Default: true),
        new(FeatureGuaranteedDepthsEnabled, Category.Act, Default: false),
        new(ActJourneyEnabled, Category.Act, Default: true),
        new(FeatureGuaranteedJourneyEnabled, Category.Act, Default: false),
        new(BossOnlyModBosses, Category.Boss, Default: false),
        new(BossOriginFogmogEnabled, Category.Boss, Default: true, Slot: SlotOvergrowth),
        new(BossOriginFogmogForced, Category.Boss, Default: false, Slot: SlotOvergrowth),
        new(BossOriginFogmogWeightPercent, Category.Boss, Default: 100, Slot: SlotOvergrowth),
        new(BossOriginFogmogStatPercent, Category.Boss, Default: 100, Slot: SlotOvergrowth, Min: 50, Max: 300),
        new(BossScaleBeetleEnabled, Category.Boss, Default: true, Slot: SlotOvergrowth),
        new(BossScaleBeetleForced, Category.Boss, Default: false, Slot: SlotOvergrowth),
        new(BossScaleBeetleWeightPercent, Category.Boss, Default: 100, Slot: SlotOvergrowth),
        new(BossScaleBeetleStatPercent, Category.Boss, Default: 100, Slot: SlotOvergrowth, Min: 50, Max: 300),
        new(BossSnappingJaxtreeEnabled, Category.Boss, Default: true, Slot: SlotOvergrowth),
        new(BossSnappingJaxtreeForced, Category.Boss, Default: false, Slot: SlotOvergrowth),
        new(BossSnappingJaxtreeWeightPercent, Category.Boss, Default: 100, Slot: SlotOvergrowth),
        new(BossSnappingJaxtreeStatPercent, Category.Boss, Default: 100, Slot: SlotOvergrowth, Min: 50, Max: 300),
        new(BossGravetideSlugEnabled, Category.Boss, Default: true, Slot: SlotUnderdocks),
        new(BossGravetideSlugForced, Category.Boss, Default: false, Slot: SlotUnderdocks),
        new(BossGravetideSlugWeightPercent, Category.Boss, Default: 100, Slot: SlotUnderdocks),
        new(BossGravetideSlugStatPercent, Category.Boss, Default: 100, Slot: SlotUnderdocks, Min: 50, Max: 300),
        new(BossTheLegacyEnabled, Category.Boss, Default: true, Slot: SlotUnderdocks),
        new(BossTheLegacyForced, Category.Boss, Default: false, Slot: SlotUnderdocks),
        new(BossTheLegacyWeightPercent, Category.Boss, Default: 100, Slot: SlotUnderdocks),
        new(BossTheLegacyStatPercent, Category.Boss, Default: 100, Slot: SlotUnderdocks, Min: 50, Max: 300),
        new(BossBowlbugProgenitorEnabled, Category.Boss, Default: true, Slot: SlotHive),
        new(BossBowlbugProgenitorForced, Category.Boss, Default: false, Slot: SlotHive),
        new(BossBowlbugProgenitorWeightPercent, Category.Boss, Default: 100, Slot: SlotHive),
        new(BossBowlbugProgenitorStatPercent, Category.Boss, Default: 100, Slot: SlotHive, Min: 50, Max: 300),
        new(BossCaveGodEnabled, Category.Boss, Default: true, Slot: SlotHive),
        new(BossCaveGodForced, Category.Boss, Default: false, Slot: SlotHive),
        new(BossCaveGodWeightPercent, Category.Boss, Default: 100, Slot: SlotHive),
        new(BossCaveGodStatPercent, Category.Boss, Default: 100, Slot: SlotHive, Min: 50, Max: 300),
        new(BossHumanFaceTowerEnabled, Category.Boss, Default: true, Slot: SlotDepths),
        new(BossHumanFaceTowerForced, Category.Boss, Default: false, Slot: SlotDepths),
        new(BossHumanFaceTowerWeightPercent, Category.Boss, Default: 100, Slot: SlotDepths),
        new(BossHumanFaceTowerStatPercent, Category.Boss, Default: 100, Slot: SlotDepths, Min: 50, Max: 300),
        new(BossAbyssalInkmawEnabled, Category.Boss, Default: true, Slot: SlotDepths),
        new(BossAbyssalInkmawForced, Category.Boss, Default: false, Slot: SlotDepths),
        new(BossAbyssalInkmawWeightPercent, Category.Boss, Default: 100, Slot: SlotDepths),
        new(BossAbyssalInkmawStatPercent, Category.Boss, Default: 100, Slot: SlotDepths, Min: 50, Max: 300),
        new(BossImaginationBeastEnabled, Category.Boss, Default: true, Slot: SlotJourney),
        new(BossImaginationBeastForced, Category.Boss, Default: false, Slot: SlotJourney),
        new(BossImaginationBeastWeightPercent, Category.Boss, Default: 100, Slot: SlotJourney),
        new(BossImaginationBeastStatPercent, Category.Boss, Default: 100, Slot: SlotJourney, Min: 50, Max: 300),
        new(BossSunAndMoonEnabled, Category.Boss, Default: true, Slot: SlotJourney),
        new(BossSunAndMoonForced, Category.Boss, Default: false, Slot: SlotJourney),
        new(BossSunAndMoonWeightPercent, Category.Boss, Default: 100, Slot: SlotJourney),
        new(BossSunAndMoonStatPercent, Category.Boss, Default: 100, Slot: SlotJourney, Min: 50, Max: 300),
        new(EncounterSoulRoesEnabled, Category.Encounter, Default: true),
        new(EncounterSoulRoesWeightPercent, Category.Encounter, Default: 100),
        new(EncounterSoulRoesStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterQuirkyHopperEnabled, Category.Encounter, Default: true),
        new(EncounterQuirkyHopperWeightPercent, Category.Encounter, Default: 100),
        new(EncounterQuirkyHopperStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterHangingWormsWeakEnabled, Category.Encounter, Default: true),
        new(EncounterHangingWormsWeakWeightPercent, Category.Encounter, Default: 100),
        new(EncounterHangingWormsWeakStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterHangingCocoonWeakEnabled, Category.Encounter, Default: true),
        new(EncounterHangingCocoonWeakWeightPercent, Category.Encounter, Default: 100),
        new(EncounterHangingCocoonWeakStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterBloodwingMothNormalEnabled, Category.Encounter, Default: true),
        new(EncounterBloodwingMothNormalWeightPercent, Category.Encounter, Default: 100),
        new(EncounterBloodwingMothNormalStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterLagavulinHatchlingWeakEnabled, Category.Encounter, Default: true),
        new(EncounterLagavulinHatchlingWeakWeightPercent, Category.Encounter, Default: 100),
        new(EncounterLagavulinHatchlingWeakStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterLanternFishWeakEnabled, Category.Encounter, Default: true),
        new(EncounterLanternFishWeakWeightPercent, Category.Encounter, Default: 100),
        new(EncounterLanternFishWeakStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterSanguineLeechWeakEnabled, Category.Encounter, Default: true),
        new(EncounterSanguineLeechWeakWeightPercent, Category.Encounter, Default: 100),
        new(EncounterSanguineLeechWeakStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterCaveMawWeakEnabled, Category.Encounter, Default: true),
        new(EncounterCaveMawWeakWeightPercent, Category.Encounter, Default: 100),
        new(EncounterCaveMawWeakStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterFleetingEchoWeakEnabled, Category.Encounter, Default: true),
        new(EncounterFleetingEchoWeakWeightPercent, Category.Encounter, Default: 100),
        new(EncounterFleetingEchoWeakStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterSnailTrioWeakEnabled, Category.Encounter, Default: true),
        new(EncounterSnailTrioWeakWeightPercent, Category.Encounter, Default: 100),
        new(EncounterSnailTrioWeakStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterScalePeelerWeakEnabled, Category.Encounter, Default: true),
        new(EncounterScalePeelerWeakWeightPercent, Category.Encounter, Default: 100),
        new(EncounterScalePeelerWeakStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterLanternFishEnabled, Category.Encounter, Default: true),
        new(EncounterLanternFishWeightPercent, Category.Encounter, Default: 100),
        new(EncounterLanternFishStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterSanguineLeechEnabled, Category.Encounter, Default: true),
        new(EncounterSanguineLeechWeightPercent, Category.Encounter, Default: 100),
        new(EncounterSanguineLeechStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterLeechMotherEnabled, Category.Encounter, Default: true),
        new(EncounterLeechMotherWeightPercent, Category.Encounter, Default: 100),
        new(EncounterLeechMotherStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterSilkMothTrioEnabled, Category.Encounter, Default: true),
        new(EncounterSilkMothTrioWeightPercent, Category.Encounter, Default: 100),
        new(EncounterSilkMothTrioStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterChromaticSlimeEnabled, Category.Encounter, Default: true),
        new(EncounterChromaticSlimeWeightPercent, Category.Encounter, Default: 100),
        new(EncounterChromaticSlimeStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterSpongeLeechEnabled, Category.Encounter, Default: true),
        new(EncounterSpongeLeechWeightPercent, Category.Encounter, Default: 100),
        new(EncounterSpongeLeechStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterLanternSpongeEnabled, Category.Encounter, Default: true),
        new(EncounterLanternSpongeWeightPercent, Category.Encounter, Default: 100),
        new(EncounterLanternSpongeStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterSilkSnailEnabled, Category.Encounter, Default: true),
        new(EncounterSilkSnailWeightPercent, Category.Encounter, Default: 100),
        new(EncounterSilkSnailStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterScalePeelerEnabled, Category.Encounter, Default: true),
        new(EncounterScalePeelerWeightPercent, Category.Encounter, Default: 100),
        new(EncounterScalePeelerStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterCaveMawLanternEnabled, Category.Encounter, Default: true),
        new(EncounterCaveMawLanternWeightPercent, Category.Encounter, Default: 100),
        new(EncounterCaveMawLanternStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterMycorrhizalTwinsEnabled, Category.Encounter, Default: true),
        new(EncounterMycorrhizalTwinsWeightPercent, Category.Encounter, Default: 100),
        new(EncounterMycorrhizalTwinsStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterReverseSalamanderEnabled, Category.Encounter, Default: true),
        new(EncounterReverseSalamanderWeightPercent, Category.Encounter, Default: 100),
        new(EncounterReverseSalamanderStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterRadioJellyfishEnabled, Category.Encounter, Default: true),
        new(EncounterRadioJellyfishWeightPercent, Category.Encounter, Default: 100),
        new(EncounterRadioJellyfishStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterHumanFaceColumnEnabled, Category.Encounter, Default: true),
        new(EncounterHumanFaceColumnWeightPercent, Category.Encounter, Default: 100),
        new(EncounterHumanFaceColumnStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterTetraConstructWeakEnabled, Category.Encounter, Default: true),
        new(EncounterTetraConstructWeakWeightPercent, Category.Encounter, Default: 100),
        new(EncounterTetraConstructWeakStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterStainedGlassSparrowsWeakEnabled, Category.Encounter, Default: true),
        new(EncounterStainedGlassSparrowsWeakWeightPercent, Category.Encounter, Default: 100),
        new(EncounterStainedGlassSparrowsWeakStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterMisprintTypeImpsWeakEnabled, Category.Encounter, Default: true),
        new(EncounterMisprintTypeImpsWeakWeightPercent, Category.Encounter, Default: 100),
        new(EncounterMisprintTypeImpsWeakStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterArsonistEnabled, Category.Encounter, Default: true),
        new(EncounterArsonistWeightPercent, Category.Encounter, Default: 100),
        new(EncounterArsonistStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterSunMoonTotemsEnabled, Category.Encounter, Default: true),
        new(EncounterSunMoonTotemsWeightPercent, Category.Encounter, Default: 100),
        new(EncounterSunMoonTotemsStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterLanternSnufferEnabled, Category.Encounter, Default: true),
        new(EncounterLanternSnufferWeightPercent, Category.Encounter, Default: 100),
        new(EncounterLanternSnufferStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterTimewarpPocketwatchEnabled, Category.Encounter, Default: true),
        new(EncounterTimewarpPocketwatchWeightPercent, Category.Encounter, Default: 100),
        new(EncounterTimewarpPocketwatchStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterTwinAstrolabeEnabled, Category.Encounter, Default: true),
        new(EncounterTwinAstrolabeWeightPercent, Category.Encounter, Default: 100),
        new(EncounterTwinAstrolabeStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterCorridorMasonEnabled, Category.Encounter, Default: true),
        new(EncounterCorridorMasonWeightPercent, Category.Encounter, Default: 100),
        new(EncounterCorridorMasonStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterUnframedPortraitEnabled, Category.Encounter, Default: true),
        new(EncounterUnframedPortraitWeightPercent, Category.Encounter, Default: 100),
        new(EncounterUnframedPortraitStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterTicketInspectorEnabled, Category.Encounter, Default: true),
        new(EncounterTicketInspectorWeightPercent, Category.Encounter, Default: 100),
        new(EncounterTicketInspectorStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterDiningCarWaiterEnabled, Category.Encounter, Default: true),
        new(EncounterDiningCarWaiterWeightPercent, Category.Encounter, Default: 100),
        new(EncounterDiningCarWaiterStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterTeapotCrabSeagullEnabled, Category.Encounter, Default: true),
        new(EncounterTeapotCrabSeagullWeightPercent, Category.Encounter, Default: 100),
        new(EncounterTeapotCrabSeagullStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterFoghornSignalmanEnabled, Category.Encounter, Default: true),
        new(EncounterFoghornSignalmanWeightPercent, Category.Encounter, Default: 100),
        new(EncounterFoghornSignalmanStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterBrakeFiendEnabled, Category.Encounter, Default: true),
        new(EncounterBrakeFiendWeightPercent, Category.Encounter, Default: 100),
        new(EncounterBrakeFiendStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterCoalbellyFurnaceEnabled, Category.Encounter, Default: true),
        new(EncounterCoalbellyFurnaceWeightPercent, Category.Encounter, Default: 100),
        new(EncounterCoalbellyFurnaceStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterCorsairGalleonEnabled, Category.Encounter, Default: true),
        new(EncounterCorsairGalleonWeightPercent, Category.Encounter, Default: 100),
        new(EncounterCorsairGalleonStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterEclipseDevourerEnabled, Category.Encounter, Default: true),
        new(EncounterEclipseDevourerWeightPercent, Category.Encounter, Default: 100),
        new(EncounterEclipseDevourerStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterVakuuRemnantEnabled, Category.Encounter, Default: true),
        new(EncounterVakuuRemnantWeightPercent, Category.Encounter, Default: 100),
        new(EncounterVakuuRemnantStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EncounterGreedyTomeEnabled, Category.Encounter, Default: true),
        new(EncounterGreedyTomeWeightPercent, Category.Encounter, Default: 100),
        new(EncounterGreedyTomeStatPercent, Category.Encounter, Default: 100, Min: 50, Max: 300),
        new(EventRobberyFakeMerchantEnabled, Category.Event, Default: true),
        new(EventRobberyFakeMerchantWeightPercent, Category.Event, Default: 100),
        new(EventBackroomsEnabled, Category.Event, Default: true),
        new(EventBackroomsWeightPercent, Category.Event, Default: 100),
        new(EventMedusaEnabled, Category.Event, Default: true),
        new(EventMedusaWeightPercent, Category.Event, Default: 100),
        new(EventCuttingItCloseEnabled, Category.Event, Default: true),
        new(EventCuttingItCloseWeightPercent, Category.Event, Default: 100),
        new(EventRealityAlignedHousesEnabled, Category.Event, Default: true),
        new(EventRealityAlignedHousesWeightPercent, Category.Event, Default: 100),
        new(EventShadowCloakroomEnabled, Category.Event, Default: true),
        new(EventShadowCloakroomWeightPercent, Category.Event, Default: 100),
        new(EventEchoingWellEnabled, Category.Event, Default: true),
        new(EventEchoingWellWeightPercent, Category.Event, Default: 100),
        new(EventPoliteMawEnabled, Category.Event, Default: true),
        new(EventPoliteMawWeightPercent, Category.Event, Default: 100),
        new(EventMycelialBankEnabled, Category.Event, Default: true),
        new(EventMycelialBankWeightPercent, Category.Event, Default: 100),
        new(EventUnlitFireEnabled, Category.Event, Default: true),
        new(EventUnlitFireWeightPercent, Category.Event, Default: 100),
        new(EventRelicWorkshopEnabled, Category.Event, Default: true),
        new(EventRelicWorkshopWeightPercent, Category.Event, Default: 100),
        new(EventPotionTastingEnabled, Category.Event, Default: true),
        new(EventPotionTastingWeightPercent, Category.Event, Default: 100),
        new(EventNarrowGateEnabled, Category.Event, Default: true),
        new(EventNarrowGateWeightPercent, Category.Event, Default: 100),
        new(EventBitingChestEnabled, Category.Event, Default: true),
        new(EventBitingChestWeightPercent, Category.Event, Default: 100),
        new(EventCrowdedWardEnabled, Category.Event, Default: true),
        new(EventCrowdedWardWeightPercent, Category.Event, Default: 100),
        new(EventReturnsCounterEnabled, Category.Event, Default: true),
        new(EventReturnsCounterWeightPercent, Category.Event, Default: 100),
        new(EventHotWaxBoxEnabled, Category.Event, Default: true),
        new(EventHotWaxBoxWeightPercent, Category.Event, Default: 100),
        new(EventWarmRoyalCellEnabled, Category.Event, Default: true),
        new(EventWarmRoyalCellWeightPercent, Category.Event, Default: 100),
        new(EventSpliceBoothEnabled, Category.Event, Default: true),
        new(EventSpliceBoothWeightPercent, Category.Event, Default: 100),
        new(EventGildedPressEnabled, Category.Event, Default: true),
        new(EventGildedPressWeightPercent, Category.Event, Default: 100),
        new(EventCrookedCounterweightEnabled, Category.Event, Default: true),
        new(EventCrookedCounterweightWeightPercent, Category.Event, Default: 100),
        new(EventAntSortingTableEnabled, Category.Event, Default: true),
        new(EventAntSortingTableWeightPercent, Category.Event, Default: 100),
        new(EventGrudgeVendingMachineEnabled, Category.Event, Default: true),
        new(EventGrudgeVendingMachineWeightPercent, Category.Event, Default: 100),
        new(EventBlindCrabInkwellEnabled, Category.Event, Default: true),
        new(EventBlindCrabInkwellWeightPercent, Category.Event, Default: 100),
        new(EventChronometerRigEnabled, Category.Event, Default: true),
        new(EventChronometerRigWeightPercent, Category.Event, Default: 100),
        new(EventSilveredGalleryEnabled, Category.Event, Default: true),
        new(EventSilveredGalleryWeightPercent, Category.Event, Default: 100),
        new(EventCrackedBrazierEnabled, Category.Event, Default: true),
        new(EventCrackedBrazierWeightPercent, Category.Event, Default: 100),
        new(EventSiltWinchEnabled, Category.Event, Default: true),
        new(EventSiltWinchWeightPercent, Category.Event, Default: 100),
        new(EventBilgeMinesEnabled, Category.Event, Default: true),
        new(EventBilgeMinesWeightPercent, Category.Event, Default: 100),
        new(EventMossRuneLoomEnabled, Category.Event, Default: true),
        new(EventMossRuneLoomWeightPercent, Category.Event, Default: 100),
        new(EventClamClawEnabled, Category.Event, Default: true),
        new(EventClamClawWeightPercent, Category.Event, Default: 100),
        new(EventForestPlinkoEnabled, Category.Event, Default: true),
        new(EventForestPlinkoWeightPercent, Category.Event, Default: 100),
        new(EventBronzeCauldronEnabled, Category.Event, Default: true),
        new(EventBronzeCauldronWeightPercent, Category.Event, Default: 100),
        new(EventLendingVineEnabled, Category.Event, Default: true),
        new(EventLendingVineWeightPercent, Category.Event, Default: 100),
        new(EventOverstuffedBroodEnabled, Category.Event, Default: true),
        new(EventOverstuffedBroodWeightPercent, Category.Event, Default: 100),
        new(EventScalesOfVanityEnabled, Category.Event, Default: true),
        new(EventScalesOfVanityWeightPercent, Category.Event, Default: 100),
        new(EventWallCrackLedgerEnabled, Category.Event, Default: true),
        new(EventWallCrackLedgerWeightPercent, Category.Event, Default: 100),
        new(EventSpikedDoorEnabled, Category.Event, Default: true),
        new(EventSpikedDoorWeightPercent, Category.Event, Default: 100),
        new(EventAbruptDeckEnabled, Category.Event, Default: true),
        new(EventAbruptDeckWeightPercent, Category.Event, Default: 100),
        new(EventCrackedArmillaryEnabled, Category.Event, Default: true),
        new(EventCrackedArmillaryWeightPercent, Category.Event, Default: 100),
        new(EventFadedMilestoneEnabled, Category.Event, Default: true),
        new(EventFadedMilestoneWeightPercent, Category.Event, Default: 100),
        new(EventHalfStarryNightEnabled, Category.Event, Default: true),
        new(EventHalfStarryNightWeightPercent, Category.Event, Default: 100),
        new(EventCorridorLanternEnabled, Category.Event, Default: true),
        new(EventCorridorLanternWeightPercent, Category.Event, Default: 100),
        new(EventDraftyWindowEnabled, Category.Event, Default: true),
        new(EventDraftyWindowWeightPercent, Category.Event, Default: 100),
        new(EventEclipsedSundialEnabled, Category.Event, Default: true),
        new(EventEclipsedSundialWeightPercent, Category.Event, Default: 100),
        new(EventMisfiledCatalogEnabled, Category.Event, Default: true),
        new(EventMisfiledCatalogWeightPercent, Category.Event, Default: 100),
        new(EventAstrolabeForkEnabled, Category.Event, Default: true),
        new(EventAstrolabeForkWeightPercent, Category.Event, Default: 100),
        new(EventDawnDuskLineEnabled, Category.Event, Default: true),
        new(EventDawnDuskLineWeightPercent, Category.Event, Default: 100),
        new(EventMoonphaseWellEnabled, Category.Event, Default: true),
        new(EventMoonphaseWellWeightPercent, Category.Event, Default: 100),
        new(EventTwinLecternsEnabled, Category.Event, Default: true),
        new(EventTwinLecternsWeightPercent, Category.Event, Default: 100),
        new(EventSunDriedMoonlightEnabled, Category.Event, Default: true),
        new(EventSunDriedMoonlightWeightPercent, Category.Event, Default: 100),
        new(EventLuggageRackEnabled, Category.Event, Default: true),
        new(EventLuggageRackWeightPercent, Category.Event, Default: 100),
        new(EventAfterHoursGalleyEnabled, Category.Event, Default: true),
        new(EventAfterHoursGalleyWeightPercent, Category.Event, Default: 100),
        new(EventCoalTenderEnabled, Category.Event, Default: true),
        new(EventCoalTenderWeightPercent, Category.Event, Default: 100),
        new(EventOpenSeaWindowEnabled, Category.Event, Default: true),
        new(EventOpenSeaWindowWeightPercent, Category.Event, Default: 100),
        new(EventUnclaimedFreightEnabled, Category.Event, Default: true),
        new(EventUnclaimedFreightWeightPercent, Category.Event, Default: 100),
        new(EventBackwardClockEnabled, Category.Event, Default: true),
        new(EventBackwardClockWeightPercent, Category.Event, Default: 100),
        new(EventBountyPosterEnabled, Category.Event, Default: true),
        new(EventBountyPosterWeightPercent, Category.Event, Default: 100),
        new(EventRegisteredMailEnabled, Category.Event, Default: true),
        new(EventRegisteredMailWeightPercent, Category.Event, Default: 100),
        new(EventStarBlankEnabled, Category.Event, Default: true),
        new(EventStarBlankWeightPercent, Category.Event, Default: 100),
        new(EventClockworkFinchEventEnabled, Category.Event, Default: true),
        new(EventClockworkFinchEventWeightPercent, Category.Event, Default: 100),
        new(EventStampBookEventEnabled, Category.Event, Default: true),
        new(EventStampBookEventWeightPercent, Category.Event, Default: 100),
        new(EventRotatingBinderyEnabled, Category.Event, Default: true),
        new(EventRotatingBinderyWeightPercent, Category.Event, Default: 100),
        new(EventStarlightBarCarEnabled, Category.Event, Default: true),
        new(EventStarlightBarCarWeightPercent, Category.Event, Default: 100),
        new(EventSeaSignalSwitchboxEnabled, Category.Event, Default: true),
        new(EventSeaSignalSwitchboxWeightPercent, Category.Event, Default: 100),
        new(EventDivingBellEnabled, Category.Event, Default: true),
        new(EventDivingBellWeightPercent, Category.Event, Default: 100),
        new(EventOneItemCurioEnabled, Category.Event, Default: true),
        new(EventOneItemCurioWeightPercent, Category.Event, Default: 100),
        new(EventSunkenPostboxEnabled, Category.Event, Default: true),
        new(EventSunkenPostboxWeightPercent, Category.Event, Default: 100),
        new(EventWeightlessScaleEnabled, Category.Event, Default: true),
        new(EventWeightlessScaleWeightPercent, Category.Event, Default: 100),
        new(EventTrainAuctionEnabled, Category.Event, Default: true),
        new(EventTrainAuctionWeightPercent, Category.Event, Default: 100),
        new(EventCorridorAuctionEnabled, Category.Event, Default: true),
        new(EventCorridorAuctionWeightPercent, Category.Event, Default: 100),
        new(EventTidalSmugglerTunnelEnabled, Category.Event, Default: true),
        new(EventTidalSmugglerTunnelWeightPercent, Category.Event, Default: 100),
        new(EventThreeLyingCrowsEnabled, Category.Event, Default: true),
        new(EventThreeLyingCrowsWeightPercent, Category.Event, Default: 100),
        new(EventSilentBanquetEnabled, Category.Event, Default: true),
        new(EventSilentBanquetWeightPercent, Category.Event, Default: 100),
        new(EventBitterQuarrelEnabled, Category.Event, Default: true),
        new(EventBitterQuarrelWeightPercent, Category.Event, Default: 100),
        new(EventStackedDeckEnabled, Category.Event, Default: true),
        new(EventStackedDeckWeightPercent, Category.Event, Default: 100),
        new(EventRoadNotTakenEnabled, Category.Event, Default: true),
        new(EventRoadNotTakenWeightPercent, Category.Event, Default: 100),
        new(EventPhilosopherStoneEventEnabled, Category.Event, Default: true),
        new(EventPhilosopherStoneEventWeightPercent, Category.Event, Default: 100),
        new(EventGildedScarabEventEnabled, Category.Event, Default: true),
        new(EventGildedScarabEventWeightPercent, Category.Event, Default: 100),
        new(EventLingeringAlembicEnabled, Category.Event, Default: true),
        new(EventLingeringAlembicWeightPercent, Category.Event, Default: 100),
        new(EventVolunteersBurdenEnabled, Category.Event, Default: true),
        new(EventVolunteersBurdenWeightPercent, Category.Event, Default: 100),
        new(CardsEnabled, Category.Card, Default: true),
        new(CardCollisionEnabled, Category.Card, Default: true),
        new(CardReuseEnabled, Category.Card, Default: true),
        new(CardSoulfyshDiseaseEnabled, Category.Card, Default: true),
        new(CardPackUpEnabled, Category.Card, Default: true),
        new(CardDestroyEvidenceEnabled, Category.Card, Default: true),
        new(CardGeneReprogrammingEnabled, Category.Card, Default: true),
        new(CardComputeReallocationEnabled, Category.Card, Default: true),
        new(CardPamperEnabled, Category.Card, Default: true),
        new(CardSoulPlunderEnabled, Category.Card, Default: true),
        new(PotionsEnabled, Category.Potion, Default: true),
        new(PotionSealingWaxEnabled, Category.Potion, Default: true),
        new(PotionPorcelainSealEnabled, Category.Potion, Default: true),
        new(PotionPrismPhialEnabled, Category.Potion, Default: true),
        new(PotionHearthsideBrewEnabled, Category.Potion, Default: true),
        new(PotionCinderJarEnabled, Category.Potion, Default: true),
        new(PotionSiftingTonicEnabled, Category.Potion, Default: true),
        new(PotionQuicksilverDropEnabled, Category.Potion, Default: true),
        new(PotionSharedKettleEnabled, Category.Potion, Default: true),
        new(PotionNegentropyEnabled, Category.Potion, Default: true),
        new(PotionScaldingDraughtEnabled, Category.Potion, Default: true),
        new(PotionLancetVinegarEnabled, Category.Potion, Default: true),
        new(PotionSlickOilEnabled, Category.Potion, Default: true),
        new(PotionMiasmaSacEnabled, Category.Potion, Default: true),
        new(PotionSleightInkEnabled, Category.Potion, Default: true),
        new(PotionVitreousSerumEnabled, Category.Potion, Default: true),
        new(PotionSupercoolantEnabled, Category.Potion, Default: true),
        new(PotionKnellOilEnabled, Category.Potion, Default: true),
        new(PotionTollAshEnabled, Category.Potion, Default: true),
        new(PotionSovereignPolishEnabled, Category.Potion, Default: true),
        new(PotionStarlightQuenchEnabled, Category.Potion, Default: true),
        new(PotionStarforgeGritEnabled, Category.Potion, Default: true),
        new(PotionTetraCorePlasmaEnabled, Category.Potion, Default: true),
        new(PotionClarifyingTonicEnabled, Category.Potion, Default: true),
        new(PotionVenomCatalystEnabled, Category.Potion, Default: true),
        new(PotionMerchantsRebateEnabled, Category.Potion, Default: true),
        new(FeatureMerchantBargainEnabled, Category.Feature, Default: true),
        new(FeatureCrossroadsEnabled, Category.Feature, Default: true),
        new(FeatureJourneyCombatPropsEnabled, Category.Feature, Default: true),
        new(NeowRelicCurseRemoverEnabled, Category.NeowRelic, Default: true),
        new(NeowRelicWhiteFlagEnabled, Category.NeowRelic, Default: true),
        new(NeowRelicMagicGloveEnabled, Category.NeowRelic, Default: true),
        new(FeatureDefensiveEngineGuardsEnabled, Category.Stability, Default: true),
        new(FeatureMobileModeEnabled, Category.Feature, Default: false, LocalOnly: true),
        new(FeatureLowPerfModeEnabled, Category.Feature, Default: true, LocalOnly: true),
    ];

    public static IReadOnlyList<Entry> SyncedEntries { get; } =
        Entries.Where(entry => !entry.LocalOnly).ToArray();

    private static readonly Dictionary<string, Entry> EntriesByKey =
        Entries.ToDictionary(entry => entry.Key, StringComparer.Ordinal);

    private static readonly Entry[] StatPercentEntries =
        Entries.Where(entry => entry.Key.EndsWith("StatPercent", StringComparison.Ordinal)).ToArray();

    private static readonly Entry[] AllContentToggleEntries =
        Entries.Where(IsAllContentToggleEntry).ToArray();

    private static readonly string[] DisableContentCascadeKeys =
    [
        BossOnlyModBosses,
        FeatureGuaranteedDepthsEnabled,
        FeatureGuaranteedJourneyEnabled,
        .. Entries
            .Where(entry => entry.Key.EndsWith("Forced", StringComparison.Ordinal))
            .Select(entry => entry.Key),
    ];

    private static readonly Dictionary<string, string> LegacyAliasToCanonicalKey = BuildLegacyAliasMap();

    private static readonly Dictionary<string, object> Values =
        Entries.ToDictionary(entry => entry.Key, entry => entry.Default, StringComparer.Ordinal);

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private static int _version;
    private static volatile bool _defensiveEngineGuardsEnabled = true;
    private static volatile bool _allCustomCardsEnabled = true;
    private static volatile bool _allCustomPotionsEnabled = true;
    private static volatile bool _customBgmEnabled = true;
    private static volatile bool _actDepthsEnabled = true;
    private static volatile bool _guaranteedDepthsEnabled;
    private static volatile bool _actJourneyEnabled = true;
    private static volatile bool _guaranteedJourneyEnabled;
    private static volatile bool _crossroadsEnabled = true;
    private static volatile bool _journeyCombatPropsEnabled = true;
    private static volatile bool _bossOnlyModBosses;
    private static volatile bool _merchantBargainEnabled = true;
    private static volatile bool _cardsEnabled = true;
    private static volatile bool _potionsEnabled = true;
    private static volatile bool _hasAnyMonsterStatOverride;
    private static volatile bool _mobileModeEnabled;
    private static volatile bool _lowPerfModeEnabled = true;

    public static int Version => Volatile.Read(ref _version);

    public static bool DefensiveEngineGuardsEnabled => _defensiveEngineGuardsEnabled;

    public static bool AllCustomCardsEnabled => _allCustomCardsEnabled;

    public static bool AllCustomPotionsEnabled => _allCustomPotionsEnabled;

    public static bool CustomBgmEnabled => _customBgmEnabled;

    public static bool IsActDepthsEnabled => _actDepthsEnabled;

    public static bool GuaranteedDepthsEnabled => _guaranteedDepthsEnabled;

    public static bool IsActJourneyEnabled => _actJourneyEnabled;

    public static bool GuaranteedJourneyEnabled => _guaranteedJourneyEnabled;

    public static bool CrossroadsEnabled => _crossroadsEnabled;

    public static bool JourneyCombatPropsEnabled => _journeyCombatPropsEnabled;

    public static bool BossOnlyModBossesEnabled => _bossOnlyModBosses;

    public static bool MerchantBargainEnabled => _merchantBargainEnabled;

    public static bool HasAnyMonsterStatOverride => _hasAnyMonsterStatOverride;

    public static bool IsMobileModeEnabled => _mobileModeEnabled;

    public static bool IsLowPerfModeEnabled => _lowPerfModeEnabled;

    public static Entry? GetEntry(string key) => EntriesByKey.GetValueOrDefault(key);

    public static bool IsLocalOnly(string key) =>
        EntriesByKey.TryGetValue(key, out Entry? entry) && entry.LocalOnly;

    /// <summary>配置发生变化（含强制冲突裁决后的降级）时触发。</summary>
    public static event Action? Changed;

    internal static event Action? LocalChanged;

    public static bool IsUsingSession => MultiplayerConfig.IsActive;

    public static bool CanEdit(string key) => IsLocalOnly(key) || MultiplayerConfig.CanEdit(key);

    internal static bool CanEditGameplayConfig() =>
        !MultiplayerConfig.IsActive || (MultiplayerConfig.IsHost && !MultiplayerConfig.IsLocked);

    public static (int EnabledCount, int TotalCount) GetAllModContentToggleState()
    {
        int enabledCount = 0;
        for (int i = 0; i < AllContentToggleEntries.Length; i++)
        {
            if (GetBool(AllContentToggleEntries[i].Key))
                enabledCount++;
        }

        return (enabledCount, AllContentToggleEntries.Length);
    }

    public static bool SetAllModContentEnabled(bool enabled)
    {
        if (!CanEditGameplayConfig())
            return false;

        int capacity = enabled
            ? AllContentToggleEntries.Length
            : AllContentToggleEntries.Length + DisableContentCascadeKeys.Length;
        var batch = new Dictionary<string, object?>(capacity, StringComparer.Ordinal);
        for (int i = 0; i < AllContentToggleEntries.Length; i++)
            batch[AllContentToggleEntries[i].Key] = enabled;

        if (!enabled)
        {
            for (int i = 0; i < DisableContentCascadeKeys.Length; i++)
                batch[DisableContentCascadeKeys[i]] = false;
        }

        bool changed = ApplyValues(batch);
        if (changed)
            Save();
        return changed;
    }

    public static int? GetUniformEncounterStatPercent(out int minPercent, out int maxPercent)
    {
        if (StatPercentEntries.Length == 0)
        {
            minPercent = 100;
            maxPercent = 100;
            return 100;
        }

        int min = int.MaxValue;
        int max = int.MinValue;
        for (int i = 0; i < StatPercentEntries.Length; i++)
        {
            int value = GetInt(StatPercentEntries[i].Key);
            if (value < min)
                min = value;
            if (value > max)
                max = value;
        }

        minPercent = min;
        maxPercent = max;
        return min == max ? min : null;
    }

    public static bool SetAllEncounterStatPercent(int percent, bool save = true)
    {
        if (!CanEditGameplayConfig())
            return false;

        var batch = new Dictionary<string, object?>(StatPercentEntries.Length, StringComparer.Ordinal);
        for (int i = 0; i < StatPercentEntries.Length; i++)
        {
            Entry entry = StatPercentEntries[i];
            batch[entry.Key] = Math.Clamp(percent, entry.Min, entry.Max);
        }

        bool changed = ApplyValues(batch);
        if (save && changed)
            Save();
        return changed;
    }

    internal static void NotifyEffectiveChanged()
    {
        RefreshHotCaches();
        Interlocked.Increment(ref _version);
        Changed?.Invoke();
    }

    internal static object? GetLocalValue(string key) => Values.GetValueOrDefault(key);

    public static string ConfigPath =>
        Path.Combine(OS.GetUserDataDir(), "mod_configs", "STS2_Things.cfg");

    public static bool IsEnabled(string key) => GetBool(key);

    public static bool IsForced(string key) => GetBool(key);

    public static bool IsIndividualCardKey(string key) =>
        key is CardCollisionEnabled
            or CardReuseEnabled
            or CardSoulfyshDiseaseEnabled
            or CardPackUpEnabled
            or CardDestroyEvidenceEnabled
            or CardGeneReprogrammingEnabled
            or CardComputeReallocationEnabled
            or CardPamperEnabled
            or CardSoulPlunderEnabled;

    public static bool IsCustomCardEnabled(string key) =>
        _cardsEnabled && GetBool(key);

    public static bool IsIndividualPotionKey(string key) =>
        key is PotionSealingWaxEnabled
            or PotionPorcelainSealEnabled
            or PotionPrismPhialEnabled
            or PotionHearthsideBrewEnabled
            or PotionCinderJarEnabled
            or PotionSiftingTonicEnabled
            or PotionQuicksilverDropEnabled
            or PotionSharedKettleEnabled
            or PotionNegentropyEnabled
            or PotionScaldingDraughtEnabled
            or PotionLancetVinegarEnabled
            or PotionSlickOilEnabled
            or PotionMiasmaSacEnabled
            or PotionSleightInkEnabled
            or PotionVitreousSerumEnabled
            or PotionSupercoolantEnabled
            or PotionKnellOilEnabled
            or PotionTollAshEnabled
            or PotionSovereignPolishEnabled
            or PotionStarlightQuenchEnabled
            or PotionStarforgeGritEnabled
            or PotionTetraCorePlasmaEnabled
            or PotionClarifyingTonicEnabled
            or PotionVenomCatalystEnabled
            or PotionMerchantsRebateEnabled;

    public static bool IsCustomPotionEnabled(string key) =>
        _potionsEnabled && GetBool(key);

    /// <summary>读取任意布尔键（含 Forced 键）。</summary>
    public static bool GetBool(string key)
    {
        if (ReferenceEquals(key, FeatureDefensiveEngineGuardsEnabled))
            return _defensiveEngineGuardsEnabled;
        if (ReferenceEquals(key, FeatureCustomBgmEnabled))
            return _customBgmEnabled;
        if (ReferenceEquals(key, ActDepthsEnabled))
            return _actDepthsEnabled;
        if (ReferenceEquals(key, FeatureGuaranteedDepthsEnabled))
            return _guaranteedDepthsEnabled;
        if (ReferenceEquals(key, ActJourneyEnabled))
            return _actJourneyEnabled;
        if (ReferenceEquals(key, FeatureGuaranteedJourneyEnabled))
            return _guaranteedJourneyEnabled;
        if (ReferenceEquals(key, FeatureCrossroadsEnabled))
            return _crossroadsEnabled;
        if (ReferenceEquals(key, FeatureJourneyCombatPropsEnabled))
            return _journeyCombatPropsEnabled;
        if (ReferenceEquals(key, BossOnlyModBosses))
            return _bossOnlyModBosses;
        if (ReferenceEquals(key, FeatureMerchantBargainEnabled))
            return _merchantBargainEnabled;
        if (ReferenceEquals(key, CardsEnabled))
            return _cardsEnabled;
        if (ReferenceEquals(key, PotionsEnabled))
            return _potionsEnabled;
        if (ReferenceEquals(key, FeatureMobileModeEnabled))
            return _mobileModeEnabled;
        if (ReferenceEquals(key, FeatureLowPerfModeEnabled))
            return _lowPerfModeEnabled;
        return GetBoolCore(key);
    }

    private static bool GetBoolCore(string key) =>
        !IsLocalOnly(key) && MultiplayerConfig.TryGetBoolOverride(key, out bool overridden)
            ? overridden
            : GetLocalValue(key) is true;

    public static int GetInt(string key) => GetIntCore(key);

    private static int GetIntCore(string key) =>
        !IsLocalOnly(key) && MultiplayerConfig.TryGetIntOverride(key, out int overridden)
            ? overridden
            : GetLocalValue(key) is int integer ? integer : 0;

    private static void RefreshHotCaches()
    {
        _defensiveEngineGuardsEnabled = GetBoolCore(FeatureDefensiveEngineGuardsEnabled);
        _customBgmEnabled = GetBoolCore(FeatureCustomBgmEnabled);
        _actDepthsEnabled = GetBoolCore(ActDepthsEnabled);
        _guaranteedDepthsEnabled = GetBoolCore(FeatureGuaranteedDepthsEnabled);
        _actJourneyEnabled = GetBoolCore(ActJourneyEnabled);
        _guaranteedJourneyEnabled = GetBoolCore(FeatureGuaranteedJourneyEnabled);
        _crossroadsEnabled = GetBoolCore(FeatureCrossroadsEnabled);
        _journeyCombatPropsEnabled = GetBoolCore(FeatureJourneyCombatPropsEnabled);
        _bossOnlyModBosses = GetBoolCore(BossOnlyModBosses);
        _merchantBargainEnabled = GetBoolCore(FeatureMerchantBargainEnabled);
        _mobileModeEnabled = GetLocalValue(FeatureMobileModeEnabled) is true;
        _lowPerfModeEnabled = GetLocalValue(FeatureLowPerfModeEnabled) is true;
        bool cardsEnabled = GetBoolCore(CardsEnabled);
        _cardsEnabled = cardsEnabled;
        _allCustomCardsEnabled = cardsEnabled
            && GetBoolCore(CardCollisionEnabled)
            && GetBoolCore(CardReuseEnabled)
            && GetBoolCore(CardSoulfyshDiseaseEnabled)
            && GetBoolCore(CardPackUpEnabled)
            && GetBoolCore(CardDestroyEvidenceEnabled)
            && GetBoolCore(CardGeneReprogrammingEnabled)
            && GetBoolCore(CardComputeReallocationEnabled)
            && GetBoolCore(CardPamperEnabled)
            && GetBoolCore(CardSoulPlunderEnabled);
        bool potionsEnabled = GetBoolCore(PotionsEnabled);
        _potionsEnabled = potionsEnabled;
        _allCustomPotionsEnabled = potionsEnabled
            && GetBoolCore(PotionSealingWaxEnabled)
            && GetBoolCore(PotionPorcelainSealEnabled)
            && GetBoolCore(PotionPrismPhialEnabled)
            && GetBoolCore(PotionHearthsideBrewEnabled)
            && GetBoolCore(PotionCinderJarEnabled)
            && GetBoolCore(PotionSiftingTonicEnabled)
            && GetBoolCore(PotionQuicksilverDropEnabled)
            && GetBoolCore(PotionSharedKettleEnabled)
            && GetBoolCore(PotionNegentropyEnabled)
            && GetBoolCore(PotionScaldingDraughtEnabled)
            && GetBoolCore(PotionLancetVinegarEnabled)
            && GetBoolCore(PotionSlickOilEnabled)
            && GetBoolCore(PotionMiasmaSacEnabled)
            && GetBoolCore(PotionSleightInkEnabled)
            && GetBoolCore(PotionVitreousSerumEnabled)
            && GetBoolCore(PotionSupercoolantEnabled)
            && GetBoolCore(PotionKnellOilEnabled)
            && GetBoolCore(PotionTollAshEnabled)
            && GetBoolCore(PotionSovereignPolishEnabled)
            && GetBoolCore(PotionStarlightQuenchEnabled)
            && GetBoolCore(PotionStarforgeGritEnabled)
            && GetBoolCore(PotionTetraCorePlasmaEnabled)
            && GetBoolCore(PotionClarifyingTonicEnabled)
            && GetBoolCore(PotionVenomCatalystEnabled)
            && GetBoolCore(PotionMerchantsRebateEnabled);
        bool hasAnyStatOverride = false;
        for (int i = 0; i < StatPercentEntries.Length; i++)
        {
            if (GetIntCore(StatPercentEntries[i].Key) != 100)
            {
                hasAnyStatOverride = true;
                break;
            }
        }
        _hasAnyMonsterStatOverride = hasAnyStatOverride;
    }

    public static bool HasBossWeightOverrides(string slot) =>
        Entries.Any(entry =>
            entry.Slot == slot &&
            entry.Key.EndsWith("WeightPercent", StringComparison.Ordinal) &&
            entry.Default is int defaultWeight &&
            GetInt(entry.Key) != defaultWeight);

    public static string? GetForcedBossKeyForSlot(string slot)
    {
        foreach (Entry entry in Entries)
        {
            if (entry.Slot != slot || !entry.Key.EndsWith("Forced", StringComparison.Ordinal))
                continue;
            if (IsForced(entry.Key))
                return entry.Key;
        }

        return null;
    }

    public static bool CanForce(string forcedKey)
    {
        if (!EntriesByKey.TryGetValue(forcedKey, out Entry? entry) || entry.Slot is not { } slot)
            return false;
        string? current = GetForcedBossKeyForSlot(slot);
        return current is null || current == forcedKey;
    }

    public static void Load()
    {
        Dictionary<string, object> previous = new(Values);
        Values.Clear();
        foreach (Entry entry in Entries)
            Values[entry.Key] = entry.Default;

        string path = ConfigPath;
        bool needsSave = !File.Exists(path);
        bool readFailed = false;
        if (File.Exists(path))
        {
            string? rawJson = null;
            try
            {
                rawJson = File.ReadAllText(path);
            }
            catch (Exception ioEx) when (ioEx is IOException or UnauthorizedAccessException)
            {
                // Transient lock or permission error: fall back to defaults in memory without overwriting disk.
                readFailed = true;
                MegaCrit.Sts2.Core.Logging.Log.Warn(
                    $"STS2_Things config '{path}' could not be read ({ioEx.Message}); using defaults in memory without overwriting file.");
            }

            if (rawJson != null)
            {
                try
                {
                    using JsonDocument document = JsonDocument.Parse(rawJson);
                    if (document.RootElement.ValueKind != JsonValueKind.Object)
                        throw new JsonException("Configuration root must be an object.");

                    needsSave |= document.RootElement.EnumerateObject().Any(property => property.Value.ValueKind != JsonValueKind.String);
                    if (!document.RootElement.TryGetProperty(SchemaVersion, out JsonElement schemaElem) ||
                        schemaElem.ValueKind != JsonValueKind.String ||
                        schemaElem.GetString() != CurrentSchemaVersion)
                    {
                        needsSave = true;
                    }

                    int loadedSchemaVersion = ReadSchemaVersionNumber(document.RootElement);

                    foreach (Entry entry in Entries)
                    {
                        if (TryReadEntryElement(document.RootElement, entry.Key, out JsonElement element, out bool usedAlias) &&
                            TryNormalize(entry, element, out object normalized))
                        {
                            Values[entry.Key] = normalized;
                            needsSave |= usedAlias;
                        }
                        else
                        {
                            needsSave = true;
                        }
                    }

                    // One-time schema < 5 migration (v3.0.0–v3.0.3 saved "False" under schema "4"):
                    // switch FeatureLowPerfModeEnabled to true once and persist under SchemaVersion "5".
                    // Once saved under schema >= 5, preserve explicit "False" / "True" strictly.
                    if (loadedSchemaVersion < LowPerfDefaultOnSchemaVersion)
                    {
                        Values[FeatureLowPerfModeEnabled] = true;
                        needsSave = true;
                    }
                }
                catch (Exception exception)
                {
                    needsSave = true;
                    foreach (Entry entry in Entries)
                        Values[entry.Key] = entry.Default;
                    MegaCrit.Sts2.Core.Logging.Log.Warn(
                        $"STS2_Things config '{path}' is unreadable ({exception.Message}); backing it up and using defaults.");
                    try
                    {
                        File.Copy(path, path + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss"), overwrite: true);
                    }
                    catch (Exception copyEx)
                    {
                        MegaCrit.Sts2.Core.Logging.Log.Debug($"STS2_Things corrupt config backup skipped: {copyEx.Message}");
                    }
                }
            }
        }
        needsSave |= ResolveConflicts(logWarnings: true);
        if (needsSave && !readFailed)
            Save();
        bool anyChanged = Values.Any(pair => !previous.TryGetValue(pair.Key, out object? old) || !Equals(old, pair.Value));
        if (anyChanged)
            LocalChanged?.Invoke();
        RefreshHotCaches();
        Interlocked.Increment(ref _version);
        if (anyChanged)
            Changed?.Invoke();
    }

    private static readonly object SaveLock = new();

    public static void Save()
    {
        lock (SaveLock)
        {
            string? temporary = null;
            try
            {
                string path = ConfigPath;
                string directory = Path.GetDirectoryName(path)!;
                Directory.CreateDirectory(directory);
                var payload = new Dictionary<string, string>(Entries.Count + 1, StringComparer.Ordinal)
                {
                    [SchemaVersion] = CurrentSchemaVersion,
                };
                foreach (Entry entry in Entries)
                {
                    object val = Values.TryGetValue(entry.Key, out object? current) ? current : entry.Default;
                    payload[entry.Key] = Convert.ToString(val, CultureInfo.InvariantCulture)!;
                }
                temporary = $"{path}.{Guid.NewGuid():N}.tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(payload, JsonOptions));
                File.Move(temporary, path, overwrite: true);
                temporary = null;
            }
            catch (Exception ex)
            {
                MegaCrit.Sts2.Core.Logging.Log.Warn(
                    $"STS2_Things config could not be saved: {ex.Message}");
            }
            finally
            {
                if (temporary != null)
                {
                    try
                    {
                        if (File.Exists(temporary))
                            File.Delete(temporary);
                    }
                    catch (Exception ex)
                    {
                        MegaCrit.Sts2.Core.Logging.Log.Debug(
                            $"STS2_Things config temp cleanup skipped: {ex.Message}");
                    }
                }
            }
        }
    }

    public static object? GetValue(string key)
    {
        return IsLocalOnly(key)
            ? GetLocalValue(key)
            : MultiplayerConfig.GetOverride(key) ?? GetLocalValue(key);
    }

    public static void SetValue(string key, object? value)
    {
        SetValues(new Dictionary<string, object?> { [key] = value });
    }

    public static void SetValues(IDictionary<string, object?> changes)
    {
        ApplyValues(changes);
    }

    internal static bool ApplyValues(IDictionary<string, object?> changes)
    {
        bool changed = false;
        foreach ((string key, object? value) in changes)
        {
            if (!EntriesByKey.TryGetValue(key, out Entry? entry) || !CanEdit(key) || !TryNormalize(entry, value, out object normalized) || Equals(Values[key], normalized))
                continue;
            Values[key] = normalized;
            changed = true;
        }
        if (!changed)
            return false;

        // Disabling an act clears its Guaranteed toggle unless the same batch also explicitly forced it on.
        if (changes.ContainsKey(ActDepthsEnabled) &&
            !changes.ContainsKey(FeatureGuaranteedDepthsEnabled) &&
            Values[ActDepthsEnabled] is false &&
            Values[FeatureGuaranteedDepthsEnabled] is true)
        {
            Values[FeatureGuaranteedDepthsEnabled] = false;
        }
        if (changes.ContainsKey(ActJourneyEnabled) &&
            !changes.ContainsKey(FeatureGuaranteedJourneyEnabled) &&
            Values[ActJourneyEnabled] is false &&
            Values[FeatureGuaranteedJourneyEnabled] is true)
        {
            Values[FeatureGuaranteedJourneyEnabled] = false;
        }

        ResolveConflicts(logWarnings: true);
        LocalChanged?.Invoke();
        RefreshHotCaches();
        Interlocked.Increment(ref _version);
        Changed?.Invoke();
        return true;
    }

    public static void ResetAllToDefaults()
    {
        var changes = new Dictionary<string, object?>(Entries.Count, StringComparer.Ordinal);
        foreach (Entry entry in Entries)
        {
            if (CanEdit(entry.Key))
                changes[entry.Key] = entry.Default;
        }

        if (changes.Count == 0)
            return;
        SetValues(changes);
        Save();
    }

    public static void ResetKeysToDefaults(params string[] keys)
    {
        if (keys is null || keys.Length == 0)
            return;
        var changes = new Dictionary<string, object?>(keys.Length, StringComparer.Ordinal);
        foreach (string key in keys)
        {
            if (key is not null && EntriesByKey.TryGetValue(key, out Entry? entry) && CanEdit(key))
                changes[key] = entry.Default;
        }

        if (changes.Count == 0)
            return;
        SetValues(changes);
        Save();
    }

    private static int ReadSchemaVersionNumber(JsonElement root)
    {
        if (!root.TryGetProperty(SchemaVersion, out JsonElement schemaElem))
            return 0;
        if (schemaElem.ValueKind == JsonValueKind.String &&
            int.TryParse(schemaElem.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int fromString))
        {
            return fromString;
        }
        if (schemaElem.ValueKind == JsonValueKind.Number && schemaElem.TryGetInt32(out int fromNumber))
            return fromNumber;
        return 0;
    }

    private static bool TryReadEntryElement(
        JsonElement root,
        string canonicalKey,
        out JsonElement element,
        out bool usedAlias)
    {
        usedAlias = false;
        if (root.TryGetProperty(canonicalKey, out element))
            return true;
        if (LegacyKeyAliases.TryGetValue(canonicalKey, out string[]? aliases))
        {
            foreach (string alias in aliases)
            {
                if (root.TryGetProperty(alias, out element))
                {
                    usedAlias = true;
                    return true;
                }
            }
        }
        element = default;
        return false;
    }

    internal static bool TryResolveSyncedEntry(string key, out Entry entry)
    {
        if (EntriesByKey.TryGetValue(key, out Entry? found) && !found.LocalOnly)
        {
            entry = found;
            return true;
        }

        if (LegacyAliasToCanonicalKey.TryGetValue(key, out string? canonicalKey) &&
            EntriesByKey.TryGetValue(canonicalKey, out found) &&
            !found.LocalOnly)
        {
            entry = found;
            return true;
        }

        entry = null!;
        return false;
    }

    internal static bool TryNormalizeForExternal(string key, object? value, out object normalized)
    {
        if (!EntriesByKey.TryGetValue(key, out Entry? entry))
        {
            normalized = null!;
            return false;
        }

        return TryNormalize(entry, value, out normalized);
    }

    private static bool IsAllContentToggleEntry(Entry entry) =>
        !entry.LocalOnly &&
        entry.Default is bool &&
        entry.Category switch
        {
            Category.Act => entry.Key is ActDepthsEnabled or ActJourneyEnabled,
            Category.Boss => entry.Key.EndsWith("Enabled", StringComparison.Ordinal),
            Category.Encounter => entry.Key.EndsWith("Enabled", StringComparison.Ordinal),
            Category.Event => entry.Key.EndsWith("Enabled", StringComparison.Ordinal),
            Category.Card => true,
            Category.Potion => true,
            Category.NeowRelic => entry.Key.EndsWith("Enabled", StringComparison.Ordinal),
            Category.Feature => true,
            Category.Audio => entry.Key == FeatureCustomBgmEnabled,
            Category.Stability => false,
            _ => false,
        };

    private static Dictionary<string, string> BuildLegacyAliasMap()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string canonicalKey, string[] aliases) in LegacyKeyAliases)
        {
            foreach (string alias in aliases)
                map[alias] = canonicalKey;
        }

        return map;
    }

    private static bool TryNormalize(Entry entry, object? value, out object normalized)
    {
        normalized = entry.Default;
        if (value is JsonElement element)
        {
            value = element.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.String => element.GetString(),
                JsonValueKind.Number when element.TryGetDouble(out double number) => number,
                _ => null,
            };
        }
        if (entry.Default is bool)
        {
            if (value is bool boolean)
                normalized = boolean;
            else if (value is string text && bool.TryParse(text, out boolean))
                normalized = boolean;
            else
                return false;
            return true;
        }
        if (value is not (byte or short or int or long or float or double or decimal or string))
            return false;
        if (!double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture),
                NumberStyles.Float, CultureInfo.InvariantCulture, out double numeric) || !double.IsFinite(numeric))
            return false;
        normalized = (int)Math.Round(Math.Clamp(numeric, entry.Min, entry.Max), MidpointRounding.AwayFromZero);
        return true;
    }

    private static bool ResolveConflicts(bool logWarnings)
    {
        bool changed = false;

        // First demote duplicate Forced entries within the same slot so a demoted second boss
        // does not have its Enabled=false state unnecessarily flipped to true below.
        foreach (string slot in new[] { SlotOvergrowth, SlotUnderdocks, SlotHive, SlotDepths, SlotJourney })
        {
            string? first = null;
            foreach (Entry entry in Entries)
            {
                if (entry.Slot != slot || !entry.Key.EndsWith("Forced", StringComparison.Ordinal))
                    continue;
                if (Values[entry.Key] is not true)
                    continue;
                if (first is null)
                {
                    first = entry.Key;
                    continue;
                }

                Values[entry.Key] = false;
                changed = true;
                if (logWarnings)
                {
                    MegaCrit.Sts2.Core.Logging.Log.Warn(
                        $"STS2_Things config: '{entry.Key}' was demoted because '{first}' is already " +
                        $"forced for the same act boss slot ({slot}).");
                }
            }
        }

        foreach (Entry entry in Entries)
        {
            if (entry.Key.EndsWith("Enabled", StringComparison.Ordinal) &&
                entry.Slot is { } slot && Values.GetValueOrDefault(ForcedKeyFor(slot, entry.Key)) is true && Values[entry.Key] is false)
            {
                Values[entry.Key] = true;
                changed = true;
            }
        }

        if (Values[FeatureGuaranteedDepthsEnabled] is true && Values[ActDepthsEnabled] is false)
        {
            Values[ActDepthsEnabled] = true;
            changed = true;
        }
        if (Values[FeatureGuaranteedJourneyEnabled] is true && Values[ActJourneyEnabled] is false)
        {
            Values[ActJourneyEnabled] = true;
            changed = true;
        }

        return changed;
    }

    private static string ForcedKeyFor(string slot, string enabledKey)
    {
        _ = slot;
        string prefix = enabledKey[..^"Enabled".Length];
        return prefix + "Forced";
    }
}
