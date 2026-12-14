using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Acts;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Platform;

namespace STS2_Things.Hooks;

/// <summary>Settings act at selection, using the original seeded RNG and canonical IDs.</summary>
public static class EncounterSelectionPolicy
{
    private static readonly Action<ICollection<EncounterModel>, GrabBag<EncounterModel>, Rng> VanillaDraw =
        AccessTools.Method(typeof(ActModel), "AddWithoutRepeatingTags")
            .CreateDelegate<Action<ICollection<EncounterModel>, GrabBag<EncounterModel>, Rng>>();

    private static readonly AccessTools.FieldRef<ActModel, RoomSet?>? ActRoomsFieldRef =
        AccessTools.Field(typeof(ActModel), "_rooms") is { } roomsField && roomsField.FieldType == typeof(RoomSet)
            ? AccessTools.FieldRefAccess<ActModel, RoomSet?>("_rooms")
            : null;

    private static readonly AccessTools.FieldRef<RoomSet, EncounterModel?>? RoomSetBossFieldRef =
        AccessTools.Field(typeof(RoomSet), "_boss") is { } bossField && bossField.FieldType == typeof(EncounterModel)
            ? AccessTools.FieldRefAccess<RoomSet, EncounterModel?>("_boss")
            : null;

    public static string? EnabledKey(EncounterModel encounter) => encounter switch
    {
        ThingsOriginFogmogBossEncounter => ThingsModConfig.BossOriginFogmogEnabled,
        ThingsScaleBeetleBossEncounter => ThingsModConfig.BossScaleBeetleEnabled,
        ThingsSnappingJaxtreeBossEncounter => ThingsModConfig.BossSnappingJaxtreeEnabled,
        ThingsGravetideSlugBossEncounter => ThingsModConfig.BossGravetideSlugEnabled,
        ThingsTheLegacyBossEncounter => ThingsModConfig.BossTheLegacyEnabled,
        ThingsBowlbugProgenitorBossEncounter => ThingsModConfig.BossBowlbugProgenitorEnabled,
        ThingsCaveGodBossEncounter => ThingsModConfig.BossCaveGodEnabled,
        ThingsHumanFaceTowerBossEncounter => ThingsModConfig.BossHumanFaceTowerEnabled,
        ThingsAbyssalInkmawBossEncounter => ThingsModConfig.BossAbyssalInkmawEnabled,
        ThingsImaginationBeastBossEncounter => ThingsModConfig.BossImaginationBeastEnabled,
        ThingsSunAndMoonBossEncounter => ThingsModConfig.BossSunAndMoonEnabled,
        ThingsSoulRoesEncounter => ThingsModConfig.EncounterSoulRoesEnabled,
        ThingsQuirkyHopperWeak => ThingsModConfig.EncounterQuirkyHopperEnabled,
        ThingsHangingWormsWeak => ThingsModConfig.EncounterHangingWormsWeakEnabled,
        ThingsHangingCocoonWeak => ThingsModConfig.EncounterHangingCocoonWeakEnabled,
        ThingsBloodwingMothNormal => ThingsModConfig.EncounterBloodwingMothNormalEnabled,
        ThingsLagavulinHatchlingWeak => ThingsModConfig.EncounterLagavulinHatchlingWeakEnabled,
        ThingsLanternFishWeak => ThingsModConfig.EncounterLanternFishWeakEnabled,
        ThingsSanguineLeechWeak => ThingsModConfig.EncounterSanguineLeechWeakEnabled,
        ThingsCaveMawWeak => ThingsModConfig.EncounterCaveMawWeakEnabled,
        ThingsFleetingEchoWeak => ThingsModConfig.EncounterFleetingEchoWeakEnabled,
        ThingsSnailTrioWeak => ThingsModConfig.EncounterSnailTrioWeakEnabled,
        ThingsScalePeelerWeak => ThingsModConfig.EncounterScalePeelerWeakEnabled,
        ThingsLanternFishEncounter => ThingsModConfig.EncounterLanternFishEnabled,
        ThingsSanguineLeechEncounter => ThingsModConfig.EncounterSanguineLeechEnabled,
        ThingsLeechMotherEncounter => ThingsModConfig.EncounterLeechMotherEnabled,
        ThingsSilkMothTrio => ThingsModConfig.EncounterSilkMothTrioEnabled,
        ThingsChromaticSlimeWeak => ThingsModConfig.EncounterChromaticSlimeEnabled,
        ThingsSpongeLeechEncounter => ThingsModConfig.EncounterSpongeLeechEnabled,
        ThingsLanternSpongeEncounter => ThingsModConfig.EncounterLanternSpongeEnabled,
        ThingsSilkSnailEncounter => ThingsModConfig.EncounterSilkSnailEnabled,
        ThingsScalePeelerEncounter => ThingsModConfig.EncounterScalePeelerEnabled,
        ThingsCaveMawLanternEncounter => ThingsModConfig.EncounterCaveMawLanternEnabled,
        ThingsMycorrhizalTwinsElite => ThingsModConfig.EncounterMycorrhizalTwinsEnabled,
        ThingsReverseSalamanderElite => ThingsModConfig.EncounterReverseSalamanderEnabled,
        ThingsRadioJellyfishElite => ThingsModConfig.EncounterRadioJellyfishEnabled,
        ThingsHumanFaceColumnEncounter => ThingsModConfig.EncounterHumanFaceColumnEnabled,
        ThingsTetraConstructWeak => ThingsModConfig.EncounterTetraConstructWeakEnabled,
        ThingsStainedGlassSparrowsWeak => ThingsModConfig.EncounterStainedGlassSparrowsWeakEnabled,
        ThingsMisprintTypeImpsWeak => ThingsModConfig.EncounterMisprintTypeImpsWeakEnabled,
        ThingsArsonistEncounter => ThingsModConfig.EncounterArsonistEnabled,
        ThingsSunMoonTotemsEncounter => ThingsModConfig.EncounterSunMoonTotemsEnabled,
        ThingsLanternSnufferEncounter => ThingsModConfig.EncounterLanternSnufferEnabled,
        ThingsTimewarpPocketwatchEncounter => ThingsModConfig.EncounterTimewarpPocketwatchEnabled,
        ThingsTwinAstrolabeEncounter => ThingsModConfig.EncounterTwinAstrolabeEnabled,
        ThingsCorridorMasonEncounter => ThingsModConfig.EncounterCorridorMasonEnabled,
        ThingsUnframedPortraitEncounter => ThingsModConfig.EncounterUnframedPortraitEnabled,
        ThingsTicketInspectorEncounter => ThingsModConfig.EncounterTicketInspectorEnabled,
        ThingsDiningCarWaiterEncounter => ThingsModConfig.EncounterDiningCarWaiterEnabled,
        ThingsTeapotCrabSeagullEncounter => ThingsModConfig.EncounterTeapotCrabSeagullEnabled,
        ThingsFoghornSignalmanEncounter => ThingsModConfig.EncounterFoghornSignalmanEnabled,
        ThingsBrakeFiendEncounter => ThingsModConfig.EncounterBrakeFiendEnabled,
        ThingsCoalbellyFurnaceEncounter => ThingsModConfig.EncounterCoalbellyFurnaceEnabled,
        ThingsCorsairGalleonEncounter => ThingsModConfig.EncounterCorsairGalleonEnabled,
        ThingsEclipseDevourerEncounter => ThingsModConfig.EncounterEclipseDevourerEnabled,
        ThingsVakuuRemnantElite => ThingsModConfig.EncounterVakuuRemnantEnabled,
        ThingsGreedyTomeElite => ThingsModConfig.EncounterGreedyTomeEnabled,
        _ => null,
    };

    public static string? WeightKey(EncounterModel encounter) => encounter switch
    {
        ThingsOriginFogmogBossEncounter => ThingsModConfig.BossOriginFogmogWeightPercent,
        ThingsScaleBeetleBossEncounter => ThingsModConfig.BossScaleBeetleWeightPercent,
        ThingsSnappingJaxtreeBossEncounter => ThingsModConfig.BossSnappingJaxtreeWeightPercent,
        ThingsGravetideSlugBossEncounter => ThingsModConfig.BossGravetideSlugWeightPercent,
        ThingsTheLegacyBossEncounter => ThingsModConfig.BossTheLegacyWeightPercent,
        ThingsBowlbugProgenitorBossEncounter => ThingsModConfig.BossBowlbugProgenitorWeightPercent,
        ThingsCaveGodBossEncounter => ThingsModConfig.BossCaveGodWeightPercent,
        ThingsHumanFaceTowerBossEncounter => ThingsModConfig.BossHumanFaceTowerWeightPercent,
        ThingsAbyssalInkmawBossEncounter => ThingsModConfig.BossAbyssalInkmawWeightPercent,
        ThingsImaginationBeastBossEncounter => ThingsModConfig.BossImaginationBeastWeightPercent,
        ThingsSunAndMoonBossEncounter => ThingsModConfig.BossSunAndMoonWeightPercent,
        ThingsSoulRoesEncounter => ThingsModConfig.EncounterSoulRoesWeightPercent,
        ThingsQuirkyHopperWeak => ThingsModConfig.EncounterQuirkyHopperWeightPercent,
        ThingsHangingWormsWeak => ThingsModConfig.EncounterHangingWormsWeakWeightPercent,
        ThingsHangingCocoonWeak => ThingsModConfig.EncounterHangingCocoonWeakWeightPercent,
        ThingsBloodwingMothNormal => ThingsModConfig.EncounterBloodwingMothNormalWeightPercent,
        ThingsLagavulinHatchlingWeak => ThingsModConfig.EncounterLagavulinHatchlingWeakWeightPercent,
        ThingsLanternFishWeak => ThingsModConfig.EncounterLanternFishWeakWeightPercent,
        ThingsSanguineLeechWeak => ThingsModConfig.EncounterSanguineLeechWeakWeightPercent,
        ThingsCaveMawWeak => ThingsModConfig.EncounterCaveMawWeakWeightPercent,
        ThingsFleetingEchoWeak => ThingsModConfig.EncounterFleetingEchoWeakWeightPercent,
        ThingsSnailTrioWeak => ThingsModConfig.EncounterSnailTrioWeakWeightPercent,
        ThingsScalePeelerWeak => ThingsModConfig.EncounterScalePeelerWeakWeightPercent,
        ThingsLanternFishEncounter => ThingsModConfig.EncounterLanternFishWeightPercent,
        ThingsSanguineLeechEncounter => ThingsModConfig.EncounterSanguineLeechWeightPercent,
        ThingsLeechMotherEncounter => ThingsModConfig.EncounterLeechMotherWeightPercent,
        ThingsSilkMothTrio => ThingsModConfig.EncounterSilkMothTrioWeightPercent,
        ThingsChromaticSlimeWeak => ThingsModConfig.EncounterChromaticSlimeWeightPercent,
        ThingsSpongeLeechEncounter => ThingsModConfig.EncounterSpongeLeechWeightPercent,
        ThingsLanternSpongeEncounter => ThingsModConfig.EncounterLanternSpongeWeightPercent,
        ThingsSilkSnailEncounter => ThingsModConfig.EncounterSilkSnailWeightPercent,
        ThingsScalePeelerEncounter => ThingsModConfig.EncounterScalePeelerWeightPercent,
        ThingsCaveMawLanternEncounter => ThingsModConfig.EncounterCaveMawLanternWeightPercent,
        ThingsMycorrhizalTwinsElite => ThingsModConfig.EncounterMycorrhizalTwinsWeightPercent,
        ThingsReverseSalamanderElite => ThingsModConfig.EncounterReverseSalamanderWeightPercent,
        ThingsRadioJellyfishElite => ThingsModConfig.EncounterRadioJellyfishWeightPercent,
        ThingsHumanFaceColumnEncounter => ThingsModConfig.EncounterHumanFaceColumnWeightPercent,
        ThingsTetraConstructWeak => ThingsModConfig.EncounterTetraConstructWeakWeightPercent,
        ThingsStainedGlassSparrowsWeak => ThingsModConfig.EncounterStainedGlassSparrowsWeakWeightPercent,
        ThingsMisprintTypeImpsWeak => ThingsModConfig.EncounterMisprintTypeImpsWeakWeightPercent,
        ThingsArsonistEncounter => ThingsModConfig.EncounterArsonistWeightPercent,
        ThingsSunMoonTotemsEncounter => ThingsModConfig.EncounterSunMoonTotemsWeightPercent,
        ThingsLanternSnufferEncounter => ThingsModConfig.EncounterLanternSnufferWeightPercent,
        ThingsTimewarpPocketwatchEncounter => ThingsModConfig.EncounterTimewarpPocketwatchWeightPercent,
        ThingsTwinAstrolabeEncounter => ThingsModConfig.EncounterTwinAstrolabeWeightPercent,
        ThingsCorridorMasonEncounter => ThingsModConfig.EncounterCorridorMasonWeightPercent,
        ThingsUnframedPortraitEncounter => ThingsModConfig.EncounterUnframedPortraitWeightPercent,
        ThingsTicketInspectorEncounter => ThingsModConfig.EncounterTicketInspectorWeightPercent,
        ThingsDiningCarWaiterEncounter => ThingsModConfig.EncounterDiningCarWaiterWeightPercent,
        ThingsTeapotCrabSeagullEncounter => ThingsModConfig.EncounterTeapotCrabSeagullWeightPercent,
        ThingsFoghornSignalmanEncounter => ThingsModConfig.EncounterFoghornSignalmanWeightPercent,
        ThingsBrakeFiendEncounter => ThingsModConfig.EncounterBrakeFiendWeightPercent,
        ThingsCoalbellyFurnaceEncounter => ThingsModConfig.EncounterCoalbellyFurnaceWeightPercent,
        ThingsCorsairGalleonEncounter => ThingsModConfig.EncounterCorsairGalleonWeightPercent,
        ThingsEclipseDevourerEncounter => ThingsModConfig.EncounterEclipseDevourerWeightPercent,
        ThingsVakuuRemnantElite => ThingsModConfig.EncounterVakuuRemnantWeightPercent,
        ThingsGreedyTomeElite => ThingsModConfig.EncounterGreedyTomeWeightPercent,
        _ => null,
    };

    public static string? StatKey(EncounterModel encounter) => encounter switch
    {
        ThingsOriginFogmogBossEncounter => ThingsModConfig.BossOriginFogmogStatPercent,
        ThingsScaleBeetleBossEncounter => ThingsModConfig.BossScaleBeetleStatPercent,
        ThingsSnappingJaxtreeBossEncounter => ThingsModConfig.BossSnappingJaxtreeStatPercent,
        ThingsGravetideSlugBossEncounter => ThingsModConfig.BossGravetideSlugStatPercent,
        ThingsTheLegacyBossEncounter => ThingsModConfig.BossTheLegacyStatPercent,
        ThingsBowlbugProgenitorBossEncounter => ThingsModConfig.BossBowlbugProgenitorStatPercent,
        ThingsCaveGodBossEncounter => ThingsModConfig.BossCaveGodStatPercent,
        ThingsHumanFaceTowerBossEncounter => ThingsModConfig.BossHumanFaceTowerStatPercent,
        ThingsAbyssalInkmawBossEncounter => ThingsModConfig.BossAbyssalInkmawStatPercent,
        ThingsImaginationBeastBossEncounter => ThingsModConfig.BossImaginationBeastStatPercent,
        ThingsSunAndMoonBossEncounter => ThingsModConfig.BossSunAndMoonStatPercent,
        ThingsSoulRoesEncounter => ThingsModConfig.EncounterSoulRoesStatPercent,
        ThingsQuirkyHopperWeak => ThingsModConfig.EncounterQuirkyHopperStatPercent,
        ThingsHangingWormsWeak => ThingsModConfig.EncounterHangingWormsWeakStatPercent,
        ThingsHangingCocoonWeak => ThingsModConfig.EncounterHangingCocoonWeakStatPercent,
        ThingsBloodwingMothNormal => ThingsModConfig.EncounterBloodwingMothNormalStatPercent,
        ThingsLagavulinHatchlingWeak => ThingsModConfig.EncounterLagavulinHatchlingWeakStatPercent,
        ThingsLanternFishWeak => ThingsModConfig.EncounterLanternFishWeakStatPercent,
        ThingsSanguineLeechWeak => ThingsModConfig.EncounterSanguineLeechWeakStatPercent,
        ThingsCaveMawWeak => ThingsModConfig.EncounterCaveMawWeakStatPercent,
        ThingsFleetingEchoWeak => ThingsModConfig.EncounterFleetingEchoWeakStatPercent,
        ThingsSnailTrioWeak => ThingsModConfig.EncounterSnailTrioWeakStatPercent,
        ThingsScalePeelerWeak => ThingsModConfig.EncounterScalePeelerWeakStatPercent,
        ThingsLanternFishEncounter => ThingsModConfig.EncounterLanternFishStatPercent,
        ThingsSanguineLeechEncounter => ThingsModConfig.EncounterSanguineLeechStatPercent,
        ThingsLeechMotherEncounter => ThingsModConfig.EncounterLeechMotherStatPercent,
        ThingsSilkMothTrio => ThingsModConfig.EncounterSilkMothTrioStatPercent,
        ThingsChromaticSlimeWeak => ThingsModConfig.EncounterChromaticSlimeStatPercent,
        ThingsSpongeLeechEncounter => ThingsModConfig.EncounterSpongeLeechStatPercent,
        ThingsLanternSpongeEncounter => ThingsModConfig.EncounterLanternSpongeStatPercent,
        ThingsSilkSnailEncounter => ThingsModConfig.EncounterSilkSnailStatPercent,
        ThingsScalePeelerEncounter => ThingsModConfig.EncounterScalePeelerStatPercent,
        ThingsCaveMawLanternEncounter => ThingsModConfig.EncounterCaveMawLanternStatPercent,
        ThingsMycorrhizalTwinsElite => ThingsModConfig.EncounterMycorrhizalTwinsStatPercent,
        ThingsReverseSalamanderElite => ThingsModConfig.EncounterReverseSalamanderStatPercent,
        ThingsRadioJellyfishElite => ThingsModConfig.EncounterRadioJellyfishStatPercent,
        ThingsHumanFaceColumnEncounter => ThingsModConfig.EncounterHumanFaceColumnStatPercent,
        ThingsTetraConstructWeak => ThingsModConfig.EncounterTetraConstructWeakStatPercent,
        ThingsStainedGlassSparrowsWeak => ThingsModConfig.EncounterStainedGlassSparrowsWeakStatPercent,
        ThingsMisprintTypeImpsWeak => ThingsModConfig.EncounterMisprintTypeImpsWeakStatPercent,
        ThingsArsonistEncounter => ThingsModConfig.EncounterArsonistStatPercent,
        ThingsSunMoonTotemsEncounter => ThingsModConfig.EncounterSunMoonTotemsStatPercent,
        ThingsLanternSnufferEncounter => ThingsModConfig.EncounterLanternSnufferStatPercent,
        ThingsTimewarpPocketwatchEncounter => ThingsModConfig.EncounterTimewarpPocketwatchStatPercent,
        ThingsTwinAstrolabeEncounter => ThingsModConfig.EncounterTwinAstrolabeStatPercent,
        ThingsCorridorMasonEncounter => ThingsModConfig.EncounterCorridorMasonStatPercent,
        ThingsUnframedPortraitEncounter => ThingsModConfig.EncounterUnframedPortraitStatPercent,
        ThingsTicketInspectorEncounter => ThingsModConfig.EncounterTicketInspectorStatPercent,
        ThingsDiningCarWaiterEncounter => ThingsModConfig.EncounterDiningCarWaiterStatPercent,
        ThingsTeapotCrabSeagullEncounter => ThingsModConfig.EncounterTeapotCrabSeagullStatPercent,
        ThingsFoghornSignalmanEncounter => ThingsModConfig.EncounterFoghornSignalmanStatPercent,
        ThingsBrakeFiendEncounter => ThingsModConfig.EncounterBrakeFiendStatPercent,
        ThingsCoalbellyFurnaceEncounter => ThingsModConfig.EncounterCoalbellyFurnaceStatPercent,
        ThingsCorsairGalleonEncounter => ThingsModConfig.EncounterCorsairGalleonStatPercent,
        ThingsEclipseDevourerEncounter => ThingsModConfig.EncounterEclipseDevourerStatPercent,
        ThingsVakuuRemnantElite => ThingsModConfig.EncounterVakuuRemnantStatPercent,
        ThingsGreedyTomeElite => ThingsModConfig.EncounterGreedyTomeStatPercent,
        _ => null,
    };

    public static decimal GetStatMultiplier(EncounterModel? encounter)
    {
        if (encounter is null || StatKey(encounter) is not { } key)
            return 1m;
        return Math.Clamp(ThingsModConfig.GetInt(key), 50, 300) / 100m;
    }

    public static string? ForcedKey(EncounterModel encounter) =>
        IsOwnedBoss(encounter) && EnabledKey(encounter) is { } enabled
            ? enabled[..^"Enabled".Length] + "Forced" : null;

    public static bool IsOwnedBoss(EncounterModel encounter) =>
        encounter is ModBossEncounter && encounter.GetType().Assembly == typeof(EncounterSelectionPolicy).Assembly;

    public static string? Slot(ActModel act) => act switch
    {
        Overgrowth => ThingsModConfig.SlotOvergrowth,
        Underdocks => ThingsModConfig.SlotUnderdocks,
        Hive => ThingsModConfig.SlotHive,
        ThingsDepths => ThingsModConfig.SlotDepths,
        ThingsJourney => ThingsModConfig.SlotJourney,
        _ => null,
    };

    public static bool IsAvailable(EncounterModel encounter)
    {
        string? enabled = EnabledKey(encounter);
        return enabled is null || ThingsModConfig.IsEnabled(enabled) && GetWeight(encounter) > 0;
    }

    public static double GetWeight(EncounterModel encounter)
    {
        if (ForcedKey(encounter) is { } forced && ThingsModConfig.IsForced(forced))
            return 1.0;
        return WeightKey(encounter) is { } key ? ThingsModConfig.GetInt(key) / 100.0 : 1.0;
    }

    public static EncounterModel? ChooseBoss(Rng rng, IEnumerable<EncounterModel> source)
    {
        EncounterModel[] candidates = source.ToArray();
        // Identical settings retain the original RNG operation and consumption.
        if (candidates.All(encounter => GetWeight(encounter) == 1.0))
            return rng.NextItem(candidates);
        var bag = new GrabBag<EncounterModel>();
        foreach (EncounterModel encounter in candidates)
            if (GetWeight(encounter) is var weight && weight > 0)
                bag.Add(encounter, weight);
        return bag.Any() ? bag.Grab(rng) : rng.NextItem(candidates);
    }

    public static bool HasCustomWeights(IReadOnlyList<EncounterModel> candidates)
    {
        for (int i = 0; i < candidates.Count; i++)
        {
            if (GetWeight(candidates[i]) != 1.0)
                return true;
        }
        return false;
    }

    public static EncounterModel? PickWeightedNoRepeat(
        IReadOnlyList<EncounterModel> candidates,
        Rng rng,
        ModelId? lastModelId)
    {
        if (candidates.Count == 0)
            return null;

        var bag = new GrabBag<EncounterModel>();
        for (int i = 0; i < candidates.Count; i++)
        {
            double weight = GetWeight(candidates[i]);
            if (weight > 0.0)
                bag.Add(candidates[i], weight);
        }

        if (!bag.Any())
            return rng.NextItem(candidates);

        return (lastModelId is not null
                ? bag.Grab(rng, encounter => encounter.Id != lastModelId)
                : null)
            ?? bag.Grab(rng);
    }

    public static void AddWeighted(GrabBag<EncounterModel> bag, EncounterModel encounter, double weight)
    {
        if (ThingsJourney.IsTrainExclusiveNonBossEncounter(encounter))
            return;

        double configuredWeight = weight * GetWeight(encounter);
        if (configuredWeight > 0)
            bag.Add(encounter, configuredWeight);
    }

    private static IEnumerable<EncounterModel> GetBucketEncounters(ActModel act, int bucket) => bucket switch
    {
        0 => act.AllWeakEncounters,
        1 => act.AllRegularEncounters,
        2 => act.AllEliteEncounters,
        _ => Array.Empty<EncounterModel>(),
    };

    private static IReadOnlyList<EncounterModel> GetJourneyCorridorFallbackBucket(int bucket) => bucket switch
    {
        0 => ThingsJourney.GetCorridorEncountersForBucket(RoomType.Monster, weakOnly: true),
        1 => ThingsJourney.GetCorridorEncountersForBucket(RoomType.Monster, weakOnly: false),
        2 => ThingsJourney.GetCorridorEncountersForBucket(RoomType.Elite, weakOnly: false),
        _ => Array.Empty<EncounterModel>(),
    };

    public static void DrawEncounter(
        ICollection<EncounterModel> encounters,
        GrabBag<EncounterModel> bag,
        Rng rng,
        ActModel act,
        int bucket)
    {
        if (!bag.Any())
        {
            if (act is ThingsJourney)
            {
                foreach (EncounterModel encounter in GetJourneyCorridorFallbackBucket(bucket))
                {
                    if (!ThingsJourney.IsTrainExclusiveNonBossEncounter(encounter))
                        bag.Add(encounter, 1.0);
                }
            }
            else
            {
                MonsterEncounterCatalog.EnterUnfilteredCatalogScope();
                try
                {
                    foreach (EncounterModel encounter in GetBucketEncounters(act, bucket))
                    {
                        if (!ThingsJourney.IsTrainExclusiveNonBossEncounter(encounter))
                            bag.Add(encounter, 1.0);
                    }
                }
                finally
                {
                    MonsterEncounterCatalog.ExitUnfilteredCatalogScope();
                }
            }
        }

        IEnumerable<EncounterModel> weightCheckBucket = act is ThingsJourney
            ? GetBucketEncounters(act, bucket).Where(e => !ThingsJourney.IsTrainExclusiveNonBossEncounter(e))
            : GetBucketEncounters(act, bucket);

        if (bucket == 0 || !weightCheckBucket.Any(encounter => GetWeight(encounter) != 1.0))
        {
            VanillaDraw(encounters, bag, rng);
            return;
        }

        // With custom frequencies in Regular/Elite buckets, drawing without replacement would
        // merely reorder a cycle and still guarantee every encounter once per bag. Keep the
        // weighted bag and draw with replacement while retaining the native no-consecutive rule.
        EncounterModel? last = encounters.LastOrDefault();
        EncounterModel? selected = bag.Grab(rng, encounter => !encounter.SharesTagsWith(last) && encounter != last)
                                   ?? bag.Grab(rng);
        if (selected is not null)
            encounters.Add(selected);
    }

    /// <summary>
    /// Defense-in-depth scrub guaranteeing no Train-exclusive non-boss encounter can survive in
    /// <see cref="ThingsJourney"/>'s Corridor <see cref="RoomSet"/> lists, even if a third-party
    /// transpiler bypassed <see cref="ConfiguredEncounterDrawPatch"/> or an older v3.0.4.0 save
    /// already serialized polluted rooms. Uses a deterministic <see cref="Rng"/> derived solely
    /// from the room set state so downstream run RNG and multiplayer checksums are never disturbed.
    /// </summary>
    public static void ScrubTrainExclusiveCorridorEncounters(ThingsJourney journey, bool preserveVisitedPrefix)
    {
        RoomSet? rooms = TryGetRoomSet(journey);
        if (rooms is null)
            return;

        int normalStart = preserveVisitedPrefix ? Math.Max(0, rooms.normalEncountersVisited) : 0;
        int eliteStart = preserveVisitedPrefix ? Math.Max(0, rooms.eliteEncountersVisited) : 0;

        bool hasPollutedNormal = HasTrainExclusiveEncounterFrom(rooms.normalEncounters, normalStart);
        bool hasPollutedElite = HasTrainExclusiveEncounterFrom(rooms.eliteEncounters, eliteStart);
        if (!hasPollutedNormal && !hasPollutedElite)
            return;

        ulong seed = ComputeJourneyRoomSetSeed(
            journey,
            rooms,
            preserveVisitedPrefix ? "things_journey_scrub_load" : "things_journey_scrub_gen");
        var scrubRng = new Rng(seed);

        int normalReplaced = hasPollutedNormal
            ? ScrubEncounterList(rooms.normalEncounters, normalStart, RoomType.Monster, scrubRng, useConfigWeights: !preserveVisitedPrefix)
            : 0;
        int eliteReplaced = hasPollutedElite
            ? ScrubEncounterList(rooms.eliteEncounters, eliteStart, RoomType.Elite, scrubRng, useConfigWeights: !preserveVisitedPrefix)
            : 0;

        if (normalReplaced > 0 || eliteReplaced > 0)
        {
            Log.Warn(
                $"STS2_Things: Scrubbed {normalReplaced} normal and {eliteReplaced} elite Train-exclusive " +
                $"encounters from ThingsJourney Corridor RoomSet (preserveVisitedPrefix={preserveVisitedPrefix}).");
        }
    }

    private static bool HasTrainExclusiveEncounterFrom(List<EncounterModel> list, int startIndex)
    {
        for (int i = startIndex; i < list.Count; i++)
        {
            if (ThingsJourney.IsTrainExclusiveNonBossEncounter(list[i]))
                return true;
        }
        return false;
    }

    private static ulong ComputeJourneyRoomSetSeed(ThingsJourney journey, RoomSet rooms, string salt)
    {
        ulong hash = 0xCBF29CE484222325UL;
        static void Mix(ref ulong h, ulong value)
        {
            unchecked
            {
                h ^= value;
                h *= 0x100000001B3UL;
            }
        }

        Mix(ref hash, StringHelper.GetDeterministicHashCode(journey.Id.Entry));
        Mix(ref hash, StringHelper.GetDeterministicHashCode(salt));
        Mix(ref hash, (ulong)(uint)rooms.normalEncountersVisited);
        Mix(ref hash, (ulong)(uint)rooms.eliteEncountersVisited);
        for (int i = 0; i < rooms.normalEncounters.Count; i++)
            Mix(ref hash, StringHelper.GetDeterministicHashCode(rooms.normalEncounters[i].Id.Entry));
        for (int i = 0; i < rooms.eliteEncounters.Count; i++)
            Mix(ref hash, StringHelper.GetDeterministicHashCode(rooms.eliteEncounters[i].Id.Entry));
        return hash == 0UL ? 0x9E3779B97F4A7C15UL : hash;
    }

    private static int ScrubEncounterList(
        List<EncounterModel> list,
        int startIndex,
        RoomType roomType,
        Rng scrubRng,
        bool useConfigWeights)
    {
        int replaced = 0;
        for (int i = startIndex; i < list.Count; i++)
        {
            EncounterModel current = list[i];
            if (!ThingsJourney.IsTrainExclusiveNonBossEncounter(current))
                continue;

            bool weakOnly = roomType == RoomType.Monster && current.IsWeak;
            IReadOnlyList<EncounterModel> bucket = ThingsJourney.GetCorridorEncountersForBucket(roomType, weakOnly);
            if (bucket.Count == 0 && weakOnly)
                bucket = ThingsJourney.GetCorridorEncountersForBucket(roomType, weakOnly: false);
            if (bucket.Count == 0)
                continue;

            var bag = new GrabBag<EncounterModel>();
            if (useConfigWeights)
            {
                for (int k = 0; k < bucket.Count; k++)
                {
                    EncounterModel candidate = bucket[k];
                    if (ThingsJourney.IsTrainExclusiveNonBossEncounter(candidate) || !IsAvailable(candidate))
                        continue;
                    double weight = GetWeight(candidate);
                    if (weight > 0.0)
                        bag.Add(candidate, weight);
                }
            }

            if (!bag.Any())
            {
                for (int k = 0; k < bucket.Count; k++)
                {
                    EncounterModel candidate = bucket[k];
                    if (!ThingsJourney.IsTrainExclusiveNonBossEncounter(candidate))
                        bag.Add(candidate, 1.0);
                }
            }

            if (!bag.Any())
                continue;

            EncounterModel? prev = i > 0 ? list[i - 1] : null;
            EncounterModel? next = i + 1 < list.Count && !ThingsJourney.IsTrainExclusiveNonBossEncounter(list[i + 1])
                ? list[i + 1]
                : null;

            static bool Conflicts(EncounterModel candidate, EncounterModel? neighbor) =>
                neighbor is not null && (candidate.Id == neighbor.Id || candidate.SharesTagsWith(neighbor));

            EncounterModel? replacement =
                bag.Grab(scrubRng, e => !Conflicts(e, prev) && !Conflicts(e, next))
                ?? bag.Grab(scrubRng, e => !Conflicts(e, prev))
                ?? bag.Grab(scrubRng);

            if (replacement is not null)
            {
                list[i] = replacement;
                replaced++;
            }
        }

        return replaced;
    }

    private static RoomSet? TryGetRoomSet(ActModel? act) =>
        act is not null && ActRoomsFieldRef is not null ? ActRoomsFieldRef(act) : null;

    private static EncounterModel? TryGetBoss(RoomSet rooms)
    {
        if (RoomSetBossFieldRef is not null)
            return RoomSetBossFieldRef(rooms);
        try
        {
            return rooms.Boss;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static bool HasNonDefaultBossPolicy(ActModel act, EncounterModel[] candidates, out bool hasStrictFilter)
    {
        hasStrictFilter = (Slot(act) is { } slot && ThingsModConfig.GetForcedBossKeyForSlot(slot) is not null)
            || ThingsModConfig.GetBool(ThingsModConfig.BossOnlyModBosses);
        return hasStrictFilter || candidates.Any(encounter => GetWeight(encounter) != 1.0);
    }

    private static Rng CreateDeterministicFallbackRng(ActModel act, Rng? rng, string salt)
    {
        ulong seed = rng is not null
            ? new Rng(rng.ToSerializable()).NextUnsignedLong()
            : 0x9E3779B97F4A7C15UL;
        unchecked
        {
            seed ^= StringHelper.GetDeterministicHashCode(act.Id.Entry) * 0xBF58476D1CE4E5B9UL;
            seed ^= StringHelper.GetDeterministicHashCode(salt);
        }
        return new Rng(seed == 0UL ? 1337UL : seed);
    }

    /// <summary>
    /// Safe postfix fallback when another mod altered <c>ActModel.GenerateRooms</c> or
    /// <c>ActModel.ValidateRoomsAfterLoad</c> IL so the boss transpiler could not match.
    /// Zero-cost no-op whenever the transpiler matched normally.
    /// </summary>
    public static void ApplyFallbackBossSelection(ActModel act, Rng? rng)
    {
        RoomSet? rooms = TryGetRoomSet(act);
        if (rooms is null)
            return;

        EncounterModel[] candidates = act.AllBossEncounters.Where(e => e is not null).ToArray();
        if (candidates.Length == 0)
            return;

        EncounterModel? currentBoss = TryGetBoss(rooms);
        bool hasNonDefaultPolicy = HasNonDefaultBossPolicy(act, candidates, out bool hasStrictFilter);
        bool excludedByFilter = currentBoss is not null && hasStrictFilter && !candidates.Any(c => c.Id == currentBoss.Id);
        bool needsReselect = currentBoss is null or DeprecatedEncounter
            || !IsAvailable(currentBoss)
            || excludedByFilter
            || hasNonDefaultPolicy;

        if (needsReselect)
        {
            EncounterModel? chosen = ChooseBoss(CreateDeterministicFallbackRng(act, rng, "things_boss_fallback"), candidates);
            if (chosen is not null)
                rooms.Boss = chosen;
        }

        if (rooms.SecondBoss is not null)
            ApplyFallbackSecondBossSelection(act, rng);
    }

    /// <summary>
    /// Safe postfix fallback for Double Boss selection when the <c>RunManager.GenerateRooms</c>
    /// or <c>ActModel.ValidateRoomsAfterLoad</c> transpiler could not match.
    /// </summary>
    public static void ApplyFallbackSecondBossSelection(ActModel act, Rng? rng)
    {
        RoomSet? rooms = TryGetRoomSet(act);
        if (rooms is null || rooms.SecondBoss is null)
            return;

        EncounterModel[] candidates = act.AllBossEncounters.Where(e => e is not null).ToArray();
        if (candidates.Length == 0)
            return;

        EncounterModel? firstBoss = TryGetBoss(rooms);
        EncounterModel currentSecond = rooms.SecondBoss;
        bool hasNonDefaultPolicy = HasNonDefaultBossPolicy(act, candidates, out bool hasStrictFilter);
        EncounterModel[] distinctCandidates = firstBoss is not null
            ? candidates.Where(e => e.Id != firstBoss.Id).ToArray()
            : candidates;
        bool duplicateWhenAlternativesExist = firstBoss is not null
            && currentSecond.Id == firstBoss.Id
            && distinctCandidates.Length > 0;
        bool excludedByFilter = hasStrictFilter && !candidates.Any(c => c.Id == currentSecond.Id);
        bool needsReselect = currentSecond is DeprecatedEncounter
            || !IsAvailable(currentSecond)
            || excludedByFilter
            || duplicateWhenAlternativesExist
            || hasNonDefaultPolicy;

        if (!needsReselect)
            return;

        EncounterModel[] pool = distinctCandidates.Length > 0 ? distinctCandidates : candidates;
        EncounterModel? chosen = ChooseBoss(CreateDeterministicFallbackRng(act, rng, "things_second_boss_fallback"), pool);
        if (chosen is not null)
            rooms.SecondBoss = chosen;
    }
}

[HarmonyPatch]
internal static class ConfiguredEncounterDrawPatch
{
    internal static bool IsActGenerateRoomsBossTranspilerMatched { get; private set; }
    internal static bool IsActGenerateRoomsBagsTranspilerMatched { get; private set; }
    internal static bool IsValidateRoomsBossTranspilerMatched { get; private set; }
    internal static bool IsRunGenerateRoomsSecondBossTranspilerMatched { get; private set; }

    private static IEnumerable<MethodBase> TargetMethods()
    {
#if STS2_V113_1
        yield return AccessTools.Method(typeof(ActModel), nameof(ActModel.GenerateRooms),
            [typeof(Rng), typeof(MegaCrit.Sts2.Core.Unlocks.UnlockState), typeof(bool), typeof(bool)]);
#else
        yield return AccessTools.Method(typeof(ActModel), nameof(ActModel.GenerateRooms),
            [typeof(Rng), typeof(MegaCrit.Sts2.Core.Unlocks.UnlockState), typeof(bool)]);
#endif
        yield return AccessTools.Method(typeof(ActModel), nameof(ActModel.ValidateRoomsAfterLoad));
        yield return AccessTools.Method(typeof(RunManager), nameof(RunManager.GenerateRooms));
    }

    private static bool IsBossNextItemCall(CodeInstruction instruction) =>
        instruction.operand is MethodInfo method
        && method.DeclaringType == typeof(Rng)
        && method.Name == nameof(Rng.NextItem)
        && method.IsGenericMethod
        && method.GetGenericArguments().SequenceEqual([typeof(EncounterModel)]);

    [HarmonyPriority(Priority.Last)]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        bool generation = original.DeclaringType == typeof(ActModel) && original.Name == nameof(ActModel.GenerateRooms);
        bool validateAfterLoad = original.DeclaringType == typeof(ActModel) && original.Name == nameof(ActModel.ValidateRoomsAfterLoad);
        bool runGenerateRooms = original.DeclaringType == typeof(RunManager) && original.Name == nameof(RunManager.GenerateRooms);

        List<CodeInstruction> originalCode = instructions.ToList();
        MethodInfo? add = AccessTools.Method(typeof(GrabBag<EncounterModel>), nameof(GrabBag<EncounterModel>.Add));
        MethodInfo? withoutRepeats = AccessTools.Method(typeof(ActModel), "AddWithoutRepeatingTags");
        MethodInfo chooseBoss = AccessTools.Method(typeof(EncounterSelectionPolicy), nameof(EncounterSelectionPolicy.ChooseBoss));
        MethodInfo addWeighted = AccessTools.Method(typeof(EncounterSelectionPolicy), nameof(EncounterSelectionPolicy.AddWeighted));
        MethodInfo drawEncounter = AccessTools.Method(typeof(EncounterSelectionPolicy), nameof(EncounterSelectionPolicy.DrawEncounter));

        int bossCalls = 0, bagAdds = 0, draws = 0;
        foreach (CodeInstruction instruction in originalCode)
        {
            if (IsBossNextItemCall(instruction))
                bossCalls++;
            else if (generation && add is not null && instruction.Calls(add))
                bagAdds++;
            else if (generation && withoutRepeats is not null && instruction.Calls(withoutRepeats))
                draws++;
        }

        bool applyBoss = bossCalls > 0;
        bool applyEncounterBags = generation && add is not null && withoutRepeats is not null && bagAdds == 3 && draws == 3;

        if (generation)
        {
            IsActGenerateRoomsBossTranspilerMatched = applyBoss;
            IsActGenerateRoomsBagsTranspilerMatched = applyEncounterBags;
        }
        else if (validateAfterLoad)
        {
            IsValidateRoomsBossTranspilerMatched = applyBoss;
        }
        else if (runGenerateRooms)
        {
            IsRunGenerateRoomsSecondBossTranspilerMatched = applyBoss;
        }

        if (!applyBoss || (generation && !applyEncounterBags))
        {
            Log.Warn(
                $"STS2_Things: Encounter selection IL differed on {original.DeclaringType?.Name}.{original.Name} " +
                $"(bosses={bossCalls}, bags={bagAdds}, draws={draws}); " +
                $"applying boss={applyBoss}, bags={applyEncounterBags}, postfixFallback={!applyBoss}.");
        }

        if (!applyBoss && !applyEncounterBags)
            return originalCode;

        var output = new List<CodeInstruction>(originalCode.Count + (applyEncounterBags ? 6 : 0));
        int drawBucket = 0;
        foreach (CodeInstruction instruction in originalCode)
        {
            if (applyBoss && IsBossNextItemCall(instruction))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = chooseBoss;
                output.Add(instruction);
            }
            else if (applyEncounterBags && add is not null && instruction.Calls(add))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = addWeighted;
                output.Add(instruction);
            }
            else if (applyEncounterBags && withoutRepeats is not null && instruction.Calls(withoutRepeats))
            {
                int bucket = drawBucket++;
                var loadAct = new CodeInstruction(OpCodes.Ldarg_0);
                loadAct.labels.AddRange(instruction.labels);
                instruction.labels.Clear();
                output.Add(loadAct);
                output.Add(bucket switch
                {
                    0 => new CodeInstruction(OpCodes.Ldc_I4_0),
                    1 => new CodeInstruction(OpCodes.Ldc_I4_1),
                    2 => new CodeInstruction(OpCodes.Ldc_I4_2),
                    _ => new CodeInstruction(OpCodes.Ldc_I4, bucket),
                });
                instruction.opcode = OpCodes.Call;
                instruction.operand = drawEncounter;
                output.Add(instruction);
            }
            else
            {
                output.Add(instruction);
            }
        }
        return output;
    }

    [HarmonyCleanup]
    private static Exception? Cleanup(MethodBase? original, Exception? exception)
    {
        if (exception is null)
            return null;

        if (original is null)
        {
            IsActGenerateRoomsBossTranspilerMatched = false;
            IsActGenerateRoomsBagsTranspilerMatched = false;
            IsValidateRoomsBossTranspilerMatched = false;
            IsRunGenerateRoomsSecondBossTranspilerMatched = false;
            return exception;
        }

        if (original.DeclaringType == typeof(ActModel) && original.Name == nameof(ActModel.GenerateRooms))
        {
            IsActGenerateRoomsBossTranspilerMatched = false;
            IsActGenerateRoomsBagsTranspilerMatched = false;
        }
        else if (original.DeclaringType == typeof(ActModel) && original.Name == nameof(ActModel.ValidateRoomsAfterLoad))
        {
            IsValidateRoomsBossTranspilerMatched = false;
        }
        else if (original.DeclaringType == typeof(RunManager) && original.Name == nameof(RunManager.GenerateRooms))
        {
            IsRunGenerateRoomsSecondBossTranspilerMatched = false;
        }

        Log.Warn(
            $"STS2_Things: Encounter draw transpiler rolled back on {original.DeclaringType?.Name}.{original.Name} " +
            $"due to external patch conflict (postfix fallback remains active): {exception.Message}");
        return null;
    }
}

[HarmonyPatch]
internal static class ConfiguredActGenerateRoomsBossFallbackPatch
{
    private static MethodBase TargetMethod()
    {
#if STS2_V113_1
        return AccessTools.Method(typeof(ActModel), nameof(ActModel.GenerateRooms),
            [typeof(Rng), typeof(MegaCrit.Sts2.Core.Unlocks.UnlockState), typeof(bool), typeof(bool)]);
#else
        return AccessTools.Method(typeof(ActModel), nameof(ActModel.GenerateRooms),
            [typeof(Rng), typeof(MegaCrit.Sts2.Core.Unlocks.UnlockState), typeof(bool)]);
#endif
    }

    private static void Postfix(ActModel __instance, Rng? rng)
    {
        if (__instance is ThingsJourney journey)
            EncounterSelectionPolicy.ScrubTrainExclusiveCorridorEncounters(journey, preserveVisitedPrefix: false);

        if (ConfiguredEncounterDrawPatch.IsActGenerateRoomsBossTranspilerMatched)
            return;
        EncounterSelectionPolicy.ApplyFallbackBossSelection(__instance, rng);
    }
}

[HarmonyPatch(typeof(ActModel), nameof(ActModel.ValidateRoomsAfterLoad))]
internal static class ConfiguredValidateRoomsBossFallbackPatch
{
    private static void Postfix(ActModel __instance, Rng? rng)
    {
        if (__instance is ThingsJourney journey)
            EncounterSelectionPolicy.ScrubTrainExclusiveCorridorEncounters(journey, preserveVisitedPrefix: true);

        if (ConfiguredEncounterDrawPatch.IsValidateRoomsBossTranspilerMatched)
            return;
        EncounterSelectionPolicy.ApplyFallbackBossSelection(__instance, rng);
    }
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.GenerateRooms))]
internal static class ConfiguredRunGenerateRoomsSecondBossFallbackPatch
{
    private static void Postfix(RunManager __instance)
    {
        if (ConfiguredEncounterDrawPatch.IsRunGenerateRoomsSecondBossTranspilerMatched)
            return;
        if (__instance.DebugOnlyGetState() is not { Acts.Count: > 0 } state)
            return;
        for (int i = 0; i < state.Acts.Count; i++)
        {
            ActModel act = state.Acts[i];
            if (act is not ThingsJourney && act.HasSecondBoss)
                EncounterSelectionPolicy.ApplyFallbackSecondBossSelection(act, state.Rng.UpFront);
        }
    }
}

[HarmonyPatch(typeof(ActModel), nameof(ActModel.SetSecondBossEncounter))]
internal static class ConfiguredSingleBossSecondEncounterPatch
{
    private static void Prefix(ActModel __instance, ref EncounterModel? encounter)
    {
        if (encounter is not null || __instance.BossEncounter is null || EncounterSelectionPolicy.Slot(__instance) is not { } slot)
            return;
        if (__instance is not ThingsDepths and not ThingsJourney &&
            ThingsModConfig.GetForcedBossKeyForSlot(slot) is null &&
            !ThingsModConfig.GetBool(ThingsModConfig.BossOnlyModBosses))
            return;
        if (__instance.AllBossEncounters.Any(candidate => candidate.Id != __instance.BossEncounter.Id))
            return;
        if (RunManager.Instance.DebugOnlyGetState() is { } state &&
            (state.Acts.Count == 0 ||
             (!STS2_Things.Map.Journey.JourneyRailwayPlan.IsRecordingGenerateRoomsFor(state) &&
              !ReferenceEquals(__instance, state.Acts[^1])) ||
             !Sts2VersionSeam.HasDoubleBossAscension(state)))
            return;
        encounter = __instance.BossEncounter;
    }
}
