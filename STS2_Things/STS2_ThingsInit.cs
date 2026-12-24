using System;
using System.Reflection;
using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.PotionPools;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Audio;
using STS2_Things.Cards;
using STS2_Things.Compatibility;
using STS2_Things.Config;
using STS2_Things.Diagnostics;
using STS2_Things.Hooks;
using STS2_Things.Modifiers;
using STS2_Things.Platform;
using STS2_Things.Potions;
using STS2_Things.Relics;

[ModInitializer(nameof(Initialize))]
public static class STS2_ThingsInit
{
    public const string HarmonyId = "Adnermo.STS2_Things";
    public const string ModVersion = "3.4.0";
    private static bool _initialized;
    private static AbstractModel[]? _quirkyHopperPolicy;
    private static AbstractModel[]? _spentEmberPolicy;
    private static AbstractModel[]? _monsterStatScalingPolicy;

    public static void Initialize()
    {
        if (_initialized)
        {
            Log.Warn("STS2_Things - duplicate initialization ignored.");
            return;
        }

        try
        {
            var assembly = Assembly.GetExecutingAssembly();
            ScriptManagerBridge.LookupScriptsInAssembly(assembly);
            Sts2VersionSeam.InitializeBeforeModelDatabase();
            PckIntegrityGuard.TryPinModPck();

            ThingsModConfig.Load();
            ModCompatibility.Initialize();
            MultiplayerConfig.Initialize();
            ModMusicPolicy.Initialize();
            LibraryIntegration.Initialize();
            BugRunRecorder.Initialize();

            // ---- Card & Relic Pool Registration ----
            ModHelper.AddModelToPool<IroncladCardPool, ThingsCollision>();
            ModHelper.AddModelToPool<DefectCardPool, ThingsReuse>();
            ModHelper.AddModelToPool<DefectCardPool, ThingsGeneReprogramming>();
            ModHelper.AddModelToPool<DefectCardPool, ThingsComputeReallocation>();
            ModHelper.AddModelToPool<EventCardPool, ThingsSurrender>();
            ModHelper.AddModelToPool<EventCardPool, ThingsDaylight>();
            ModHelper.AddModelToPool<EventCardPool, ThingsNightfall>();
            ModHelper.AddModelToPool<EventCardPool, ThingsBoundFolio>();
            ModHelper.AddModelToPool<EventCardPool, ThingsPhilosopherStoneCard>();
            ModHelper.AddModelToPool<SilentCardPool, ThingsSoulfyshDisease>();
            ModHelper.AddModelToPool<SilentCardPool, ThingsPackUp>();
            ModHelper.AddModelToPool<SilentCardPool, ThingsDestroyEvidence>();
            ModHelper.AddModelToPool<NecrobinderCardPool, ThingsPamper>();
            ModHelper.AddModelToPool<NecrobinderCardPool, ThingsSoulPlunder>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsLeechParasite>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsSnailCrystalChip>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsCaveGodBrokenBladeTrial>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsCaveGodShatteredShieldTrial>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsStickyBeeswax>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsScrapTicket>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsSlagCoal>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsSeaSaltBisque>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsExpressVintage>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsCaramelCustard>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsCoalFiredSkewer>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsEspressoShot>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsIcedCitrusFizz>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsCoastalOysters>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsFlambeCrepe>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsConductorsBento>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsLamentTear>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsDoodleCard>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsTidalDrenchCard>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsSunstrokeCard>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuCasualSwipe>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuCardFlurry>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuGuardedStrike>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuDeckSlam>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuStackedWall>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuDrawPower>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuDemonWhisper>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuSlipBurns>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuCardStorm>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuSiphonVitality>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuThornedDeck>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuSealedWard>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuGildedBinding>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuForbiddenRitual>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuInkMire>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuDazeCascade>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuThrottleFlow>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuSlackGrip>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuExposeFlaw>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuFeedVakuu>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuFoldedBulwark>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuIronboundStack>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuScorchedSurge>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuBrittleBastion>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuOverdrawSurge>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuCoiledRestraint>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuShatteredPact>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsVakuuLendEnergy>();
            ModHelper.AddModelToPool<QuestCardPool, ThingsBountyNotice>();
            ModHelper.AddModelToPool<QuestCardPool, ThingsExpressMail>();
            ModHelper.AddModelToPool<QuestCardPool, ThingsStarBlankQuest>();
            ModHelper.AddModelToPool<QuestCardPool, ThingsBrokenFinchQuest>();
            ModHelper.AddModelToPool<QuestCardPool, ThingsStampBookQuest>();

            ModHelper.AddModelToPool<EventRelicPool, ThingsWhiteFlag>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsCurseRemover>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsMagicGlove>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsAlmondWater>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsMedusaHair>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsShadowClaimTicket>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsBottledEcho>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsMycelialDeposit>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsBorrowedEmber>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsAnestheticChart>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsReturnReceipt>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsNarrowViewfinder>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsHotWaxParcel>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsChilledWaxParcel>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsAmberCombCore>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsEccentricRing>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsWetOilPaint>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsEmberLampOil>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsEverlitWick>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsEclipseGnomon>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsBlurSundial>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsSolarMark>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsLunarMark>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsFullMoonDial>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsSilverCloche>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsStuffedStomach>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsBallastSleeper>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsWhistleBrass>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsOneWayTicket>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsStarBlade>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsStarAegis>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsStarMirror>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsClockworkFinch>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsClockworkFinchOverclocked>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsGildedPass>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsShopStamp>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsOverrunTicket>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsStarRailTimetable>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsLingeringStopper>();

            // ---- Potion Pool Registration ----
            ModHelper.AddModelToPool<SharedPotionPool, ThingsSealingWax>();
            ModHelper.AddModelToPool<SharedPotionPool, ThingsPorcelainSeal>();
            ModHelper.AddModelToPool<SharedPotionPool, ThingsPrismPhial>();
            ModHelper.AddModelToPool<SharedPotionPool, ThingsHearthsideBrew>();
            ModHelper.AddModelToPool<SharedPotionPool, ThingsCinderJar>();
            ModHelper.AddModelToPool<SharedPotionPool, ThingsSiftingTonic>();
            ModHelper.AddModelToPool<SharedPotionPool, ThingsQuicksilverDrop>();
            ModHelper.AddModelToPool<SharedPotionPool, ThingsSharedKettle>();
            ModHelper.AddModelToPool<SharedPotionPool, ThingsNegentropy>();
            ModHelper.AddModelToPool<SharedPotionPool, ThingsClarifyingTonic>();
            ModHelper.AddModelToPool<SharedPotionPool, ThingsMerchantsRebate>();
            ModHelper.AddModelToPool<IroncladPotionPool, ThingsScaldingDraught>();
            ModHelper.AddModelToPool<IroncladPotionPool, ThingsLancetVinegar>();
            ModHelper.AddModelToPool<SilentPotionPool, ThingsSlickOil>();
            ModHelper.AddModelToPool<SilentPotionPool, ThingsMiasmaSac>();
            ModHelper.AddModelToPool<SilentPotionPool, ThingsSleightInk>();
            ModHelper.AddModelToPool<SilentPotionPool, ThingsVenomCatalyst>();
            ModHelper.AddModelToPool<DefectPotionPool, ThingsVitreousSerum>();
            ModHelper.AddModelToPool<DefectPotionPool, ThingsSupercoolant>();
            ModHelper.AddModelToPool<DefectPotionPool, ThingsTetraCorePlasma>();
            ModHelper.AddModelToPool<NecrobinderPotionPool, ThingsKnellOil>();
            ModHelper.AddModelToPool<NecrobinderPotionPool, ThingsTollAsh>();
            ModHelper.AddModelToPool<RegentPotionPool, ThingsSovereignPolish>();
            ModHelper.AddModelToPool<RegentPotionPool, ThingsStarlightQuench>();
            ModHelper.AddModelToPool<RegentPotionPool, ThingsStarforgeGrit>();
            ModHelper.AddModelToPool<EventPotionPool, ThingsSignalSmokePotion>();
            ModHelper.AddModelToPool<EventPotionPool, ThingsCocktailRumChili>();
            ModHelper.AddModelToPool<EventPotionPool, ThingsCocktailRumIce>();
            ModHelper.AddModelToPool<EventPotionPool, ThingsCocktailRumSugar>();
            ModHelper.AddModelToPool<EventPotionPool, ThingsCocktailRumHoney>();
            ModHelper.AddModelToPool<EventPotionPool, ThingsCocktailGinChili>();
            ModHelper.AddModelToPool<EventPotionPool, ThingsCocktailGinIce>();
            ModHelper.AddModelToPool<EventPotionPool, ThingsCocktailGinSugar>();
            ModHelper.AddModelToPool<EventPotionPool, ThingsCocktailGinHoney>();
            ModHelper.AddModelToPool<EventPotionPool, ThingsCocktailAbsintheChili>();
            ModHelper.AddModelToPool<EventPotionPool, ThingsCocktailAbsintheIce>();
            ModHelper.AddModelToPool<EventPotionPool, ThingsCocktailAbsintheSugar>();
            ModHelper.AddModelToPool<EventPotionPool, ThingsCocktailAbsintheHoney>();

            // ---- Deterministic RunState Hook Policies ----
            ModHelper.SubscribeForRunStateHooks(
                "Adnermo.STS2_Things.QuirkyHopperRewardPolicy",
                static runState => runState.CurrentRoom is CombatRoom { Encounter: STS2_Things.Encounters.ThingsQuirkyHopperWeak }
                    ? _quirkyHopperPolicy ??= [ModelDb.Modifier<ThingsQuirkyHopperRewardPolicy>()]
                    : Array.Empty<AbstractModel>());
            ModHelper.SubscribeForRunStateHooks(
                "Adnermo.STS2_Things.SpentEmberRestPolicy",
                static runState => runState.CurrentRoom is RestSiteRoom
                    ? _spentEmberPolicy ??= [ModelDb.Modifier<ThingsSpentEmberRestPolicy>()]
                    : Array.Empty<AbstractModel>());
            ThingsMerchantBargainPricePolicy.EnsureSubscribed();
            ThingsMerchantRebatePricePolicy.EnsureSubscribed();

            // ---- Deterministic CombatState Hook Policies ----
            ModHelper.SubscribeForCombatStateHooks(
                "Adnermo.STS2_Things.MonsterStatScaling",
                static combatState => MonsterStatScalingHooks.GetCombatStatMultiplier(combatState) != 1m
                    ? _monsterStatScalingPolicy ??= [ModelDb.Modifier<ThingsMonsterStatScalingPolicy>()]
                    : Array.Empty<AbstractModel>());

            // ---- Harmony Patch Installation & Legacy ID Migration ----
            var harmony = new Harmony(HarmonyId);
            int failedPatchClasses = InstallHarmonyPatchesIsolated(harmony, assembly);
            if (failedPatchClasses > 0)
            {
                Log.Warn(
                    $"STS2_Things - {failedPatchClasses} Harmony patch class(es) failed to install due to " +
                    "an external patch conflict; remaining patches and startup hooks continued normally.");
            }
            DepthsActCatalogPatch.InvalidateActsByIndexCache();
            LegacyIdMigrator.ActivateIfModelDbReady();

            _initialized = true;
            Log.Info($"STS2_Things v{ModVersion} ({Sts2VersionSeam.TargetTag}) - 加载成功!");
        }
        catch (Exception e)
        {
            Log.Error("STS2_Things - 加载失败");
            Log.Error(e.ToString());
            throw;
        }
    }

    internal static int InstallHarmonyPatchesIsolated(Harmony harmony, Assembly assembly) =>
        InstallHarmonyPatchesIsolated(harmony, AccessTools.GetTypesFromAssembly(assembly));

    internal static int InstallHarmonyPatchesIsolated(
        Harmony harmony,
        IEnumerable<Type> candidateTypes,
        Action<Type, Exception>? onError = null)
    {
        int failedClasses = 0;
        foreach (Type type in candidateTypes)
        {
            try
            {
                if (!type.HasHarmonyAttribute())
                    continue;

                harmony.CreateClassProcessor(type).Patch();
            }
            catch (Exception ex)
            {
                failedClasses++;
                if (onError != null)
                {
                    onError(type, ex);
                }
                else
                {
                    Log.Error(
                        $"STS2_Things - Harmony patch class '{type.FullName ?? type.Name}' failed to install " +
                        $"(skipping and continuing with remaining patches): {ex}");
                }
            }
        }

        return failedClasses;
    }
}
