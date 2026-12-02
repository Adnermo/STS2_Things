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
    public const string ModVersion = "2.1.2";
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
            ModCompatibility.Initialize();
            PckIntegrityGuard.TryPinModPck();

            ThingsModConfig.Load();
            MultiplayerConfig.Initialize();
            ModMusicPolicy.Initialize();
            LibraryIntegration.Initialize();
            BugRunRecorder.Initialize();

            // ---- Card & Relic Pool Registration ----
            ModHelper.AddModelToPool<IroncladCardPool, ThingsCollision>();
            ModHelper.AddModelToPool<DefectCardPool, ThingsReuse>();
            ModHelper.AddModelToPool<EventCardPool, ThingsSurrender>();
            ModHelper.AddModelToPool<SilentCardPool, ThingsSoulfyshDisease>();
            ModHelper.AddModelToPool<SilentCardPool, ThingsRecall>();
            ModHelper.AddModelToPool<SilentCardPool, ThingsPackUp>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsLeechParasite>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsSnailCrystalChip>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsCaveGodBrokenBladeTrial>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsCaveGodShatteredShieldTrial>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsStickyBeeswax>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsLamentTear>();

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
            ModHelper.AddModelToPool<IroncladPotionPool, ThingsScaldingDraught>();
            ModHelper.AddModelToPool<IroncladPotionPool, ThingsLancetVinegar>();
            ModHelper.AddModelToPool<SilentPotionPool, ThingsSlickOil>();
            ModHelper.AddModelToPool<SilentPotionPool, ThingsMiasmaSac>();
            ModHelper.AddModelToPool<SilentPotionPool, ThingsSleightInk>();
            ModHelper.AddModelToPool<DefectPotionPool, ThingsVitreousSerum>();
            ModHelper.AddModelToPool<DefectPotionPool, ThingsSupercoolant>();
            ModHelper.AddModelToPool<NecrobinderPotionPool, ThingsKnellOil>();
            ModHelper.AddModelToPool<NecrobinderPotionPool, ThingsTollAsh>();
            ModHelper.AddModelToPool<RegentPotionPool, ThingsSovereignPolish>();
            ModHelper.AddModelToPool<RegentPotionPool, ThingsStarlightQuench>();
            ModHelper.AddModelToPool<RegentPotionPool, ThingsStarforgeGrit>();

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

            // ---- Deterministic CombatState Hook Policies ----
            ModHelper.SubscribeForCombatStateHooks(
                "Adnermo.STS2_Things.MonsterStatScaling",
                static combatState => MonsterStatScalingHooks.GetCombatStatMultiplier(combatState) != 1m
                    ? _monsterStatScalingPolicy ??= [ModelDb.Modifier<ThingsMonsterStatScalingPolicy>()]
                    : Array.Empty<AbstractModel>());

            // ---- Harmony Patch Installation & Legacy ID Migration ----
            var harmony = new Harmony(HarmonyId);
            harmony.PatchAll(assembly);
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
}
