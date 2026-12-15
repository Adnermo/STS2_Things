using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Events;
using STS2_Things.Hooks;
using STS2_Things.Platform;

namespace STS2_Things.Acts;

/// <summary>
/// A complete alternate third act ("征程 / The Journey"), featuring a dual-route Corridor + Coastal Railway
/// map layout, extensible Corridor/Train encounter pools, and dual terminal bosses (Corridor Boss + Rail Boss),
/// selected and saved through native ActModel rules.
/// </summary>
public sealed class ThingsJourney : ActModel
{
    public static readonly Color JourneyMapBgColor = new("CEBFA0");
    public static readonly Color JourneyMapTraveledColor = new("241D2A");
    public static readonly Color JourneyMapUntraveledColor = new("6D5E52");

    public override int Index => 2;
    public override bool IsDefault => false;
    public override bool IsUnlocked(UnlockState unlockState) => true;
    protected override int NumberOfWeakEncounters => 2;
    protected override int BaseNumberOfRooms => 14;

    public override Color MapTraveledColor => JourneyMapTraveledColor;
    public override Color MapUntraveledColor => JourneyMapUntraveledColor;
    public override Color MapBgColor => JourneyMapBgColor;

    public override string[] BgMusicOptions => ModelDb.Act<Glory>().BgMusicOptions;
    public override string[] MusicBankPaths => ModelDb.Act<Glory>().MusicBankPaths;
    public override string AmbientSfx => ModelDb.Act<Glory>().AmbientSfx;
    public override string ChestOpenSfx => ModelDb.Act<Glory>().ChestOpenSfx;
    public override string ChestSpineResourcePath => ModelDb.Act<Glory>().ChestSpineResourcePath;
    public override string ChestSpineSkinNameNormal => ModelDb.Act<Glory>().ChestSpineSkinNameNormal;
    public override string ChestSpineSkinNameStroke => ModelDb.Act<Glory>().ChestSpineSkinNameStroke;

    internal RoomSet Rooms => _rooms;

    // Keep the established Act 3 ancient rules, and prefer Journey-authored events
    // while falling back to native Glory events if every custom event is disabled.
    public override IEnumerable<AncientEventModel> AllAncients => ModelDb.Act<Glory>().AllAncients;

    public override IEnumerable<EventModel> AllEvents
    {
        get
        {
            EventModel[] gloryEvents = ModelDb.Act<Glory>().AllEvents.ToArray();
            EventModel[] thirdPartyEvents = gloryEvents.Where(e =>
                e.GetType().Assembly != typeof(ActModel).Assembly
                && e.GetType().Assembly != typeof(ThingsJourney).Assembly).ToArray();
            EventModel[] customEvents = ThingsEventCatalog.AddJourneyEvents(thirdPartyEvents).ToArray();
            return customEvents.Length > 0
                ? customEvents
                : gloryEvents.Where(e => e.GetType().Assembly == typeof(ActModel).Assembly);
        }
    }

    public override IEnumerable<AncientEventModel> GetUnlockedAncients(UnlockState state) =>
        ModelDb.Act<Glory>().GetUnlockedAncients(state);

    public override MapPointTypeCounts GetMapPointTypes(Rng mapRng)
    {
        int restCount = mapRng.NextInt(14, 18);
        int unknownCount = MapPointTypeCounts.StandardRandomUnknownCount(mapRng) + 16;
        bool swarmingElites = AscensionHelper.HasAscension(AscensionLevel.SwarmingElites);
        int eliteCount = (int)Math.Round(6 * (swarmingElites ? 1.6m : 1m));
        var counts = new MapPointTypeCounts(unknownCount, restCount)
        {
            NumOfElites = eliteCount,
        };
        Sts2VersionSeam.SetMapPointShopCount(counts, 4);
        return counts;
    }

    protected override void ApplyActDiscoveryOrderModifications(UnlockState unlockState) { }

    public override IEnumerable<EncounterModel> BossDiscoveryOrder
    {
        get
        {
            bool beastForced = ThingsModConfig.IsForced(ThingsModConfig.BossImaginationBeastForced);
            bool sunMoonForced = ThingsModConfig.IsForced(ThingsModConfig.BossSunAndMoonForced);
            if (beastForced)
                return [ModelDb.Encounter<ThingsImaginationBeastBossEncounter>()];
            if (sunMoonForced)
                return [ModelDb.Encounter<ThingsSunAndMoonBossEncounter>()];
            if (ThingsModConfig.GetInt(ThingsModConfig.BossImaginationBeastWeightPercent) != 100 ||
                ThingsModConfig.GetInt(ThingsModConfig.BossSunAndMoonWeightPercent) != 100)
                return [];

            return AllCorridorBossEncounters
                .Concat(AllRailBossEncounters)
                .Where(EncounterSelectionPolicy.IsAvailable)
                .ToArray();
        }
    }

    private static EncounterModel[]? _corridorWeakEncounters;
    private static EncounterModel[]? _corridorRegularEncounters;
    private static readonly EncounterModel[] EmptyTrainWeakEncounters = [];
    private static EncounterModel[]? _trainRegularEncounters;
    private static EncounterModel[]? _corridorEliteEncounters;
    private static EncounterModel[]? _trainEliteEncounters;
    private static EncounterModel[]? _corridorBossEncounters;
    private static EncounterModel[]? _railBossEncounters;
    private static EventModel[]? _trainEvents;
    private static HashSet<ModelId>? _trainExclusiveNonBossIds;

    public static IReadOnlyList<EncounterModel> AllCorridorWeakEncounters =>
        _corridorWeakEncounters ??=
        [
            ModelDb.Encounter<ThingsTetraConstructWeak>(),
            ModelDb.Encounter<ThingsStainedGlassSparrowsWeak>(),
            ModelDb.Encounter<ThingsMisprintTypeImpsWeak>(),
        ];

    public static IReadOnlyList<EncounterModel> AllCorridorRegularEncounters =>
        _corridorRegularEncounters ??=
        [
            ModelDb.Encounter<ThingsArsonistEncounter>(),
            ModelDb.Encounter<ThingsSunMoonTotemsEncounter>(),
            ModelDb.Encounter<ThingsLanternSnufferEncounter>(),
            ModelDb.Encounter<ThingsTimewarpPocketwatchEncounter>(),
            ModelDb.Encounter<ThingsTwinAstrolabeEncounter>(),
            ModelDb.Encounter<ThingsCorridorMasonEncounter>(),
            ModelDb.Encounter<ThingsUnframedPortraitEncounter>(),
        ];

    public static IReadOnlyList<EncounterModel> AllTrainWeakEncounters => EmptyTrainWeakEncounters;

    public static IReadOnlyList<EncounterModel> AllTrainRegularEncounters =>
        _trainRegularEncounters ??=
        [
            ModelDb.Encounter<ThingsTicketInspectorEncounter>(),
            ModelDb.Encounter<ThingsDiningCarWaiterEncounter>(),
            ModelDb.Encounter<ThingsTeapotCrabSeagullEncounter>(),
            ModelDb.Encounter<ThingsFoghornSignalmanEncounter>(),
        ];

    public static IReadOnlyList<EncounterModel> AllCorridorEliteEncounters =>
        _corridorEliteEncounters ??=
        [
            ModelDb.Encounter<ThingsEclipseDevourerEncounter>(),
            ModelDb.Encounter<ThingsVakuuRemnantElite>(),
            ModelDb.Encounter<ThingsGreedyTomeElite>(),
        ];

    public static IReadOnlyList<EncounterModel> AllTrainEliteEncounters =>
        _trainEliteEncounters ??=
        [
            ModelDb.Encounter<ThingsBrakeFiendEncounter>(),
            ModelDb.Encounter<ThingsCoalbellyFurnaceEncounter>(),
            ModelDb.Encounter<ThingsCorsairGalleonEncounter>(),
        ];

    public static IReadOnlyList<EncounterModel> AllCorridorBossEncounters =>
        _corridorBossEncounters ??=
        [
            ModelDb.Encounter<ThingsImaginationBeastBossEncounter>(),
        ];

    public static IReadOnlyList<EncounterModel> AllRailBossEncounters =>
        _railBossEncounters ??=
        [
            ModelDb.Encounter<ThingsSunAndMoonBossEncounter>(),
        ];

    public static IReadOnlyList<EventModel> AllTrainEvents =>
        _trainEvents ??=
        [
            ModelDb.Event<ThingsLuggageRack>(),
            ModelDb.Event<ThingsAfterHoursGalley>(),
            ModelDb.Event<ThingsCoalTender>(),
            ModelDb.Event<ThingsOpenSeaWindow>(),
            ModelDb.Event<ThingsUnclaimedFreight>(),
            ModelDb.Event<ThingsRegisteredMail>(),
            ModelDb.Event<ThingsStarlightBarCar>(),
            ModelDb.Event<ThingsSeaSignalSwitchbox>(),
            ModelDb.Event<ThingsSunkenPostbox>(),
            ModelDb.Event<ThingsTrainAuction>(),
        ];

    private static IReadOnlyList<EncounterModel> FilterEnabled(IReadOnlyList<EncounterModel> source)
    {
        if (source.Count == 0)
            return Array.Empty<EncounterModel>();

        var enabled = new List<EncounterModel>(source.Count);
        for (int i = 0; i < source.Count; i++)
        {
            EncounterModel encounter = source[i];
            if (EncounterSelectionPolicy.IsAvailable(encounter))
                enabled.Add(encounter);
        }

        return enabled;
    }

    public static IReadOnlyList<EncounterModel> GetEnabledTrainRegularEncounters() =>
        FilterEnabled(AllTrainRegularEncounters);

    public static IReadOnlyList<EncounterModel> GetEnabledTrainEliteEncounters() =>
        FilterEnabled(AllTrainEliteEncounters);

    public static IReadOnlyList<EncounterModel> GetEnabledCorridorBossEncounters() =>
        FilterEnabled(AllCorridorBossEncounters);

    public static IReadOnlyList<EncounterModel> GetEnabledRailBossEncounters() =>
        FilterEnabled(AllRailBossEncounters);

    private static HashSet<ModelId> GetTrainExclusiveNonBossIds()
    {
        if (_trainExclusiveNonBossIds is not null)
            return _trainExclusiveNonBossIds;

        var ids = new HashSet<ModelId>();
        for (int i = 0; i < AllTrainWeakEncounters.Count; i++)
            ids.Add(AllTrainWeakEncounters[i].Id);
        for (int i = 0; i < AllTrainRegularEncounters.Count; i++)
            ids.Add(AllTrainRegularEncounters[i].Id);
        for (int i = 0; i < AllTrainEliteEncounters.Count; i++)
            ids.Add(AllTrainEliteEncounters[i].Id);

        _trainExclusiveNonBossIds = ids;
        return ids;
    }

    public static bool IsTrainExclusiveNonBossEncounter(EncounterModel? encounter) =>
        encounter is not null && GetTrainExclusiveNonBossIds().Contains(encounter.Id);

    internal static IReadOnlyList<EncounterModel> GetCorridorEncountersForBucket(RoomType roomType, bool weakOnly = false) =>
        roomType switch
        {
            RoomType.Monster => weakOnly ? AllCorridorWeakEncounters : AllCorridorRegularEncounters,
            RoomType.Elite => AllCorridorEliteEncounters,
            _ => Array.Empty<EncounterModel>(),
        };

    public static IReadOnlyList<EventModel> GetEnabledTrainEvents()
    {
        IReadOnlyList<EventModel> source = AllTrainEvents;
        if (source.Count == 0)
            return Array.Empty<EventModel>();

        var enabled = new List<EventModel>(source.Count);
        for (int i = 0; i < source.Count; i++)
        {
            EventModel ev = source[i];
            if (EventSelectionPolicy.IsAvailable(ev))
                enabled.Add(ev);
        }

        return enabled;
    }

    private static bool IsBossForced(EncounterModel encounter) =>
        EncounterSelectionPolicy.ForcedKey(encounter) is { } forcedKey && ThingsModConfig.IsForced(forcedKey);

    private static readonly AccessTools.FieldRef<RoomSet, EncounterModel?> RoomSetBossRef =
        AccessTools.FieldRefAccess<RoomSet, EncounterModel?>("_boss");

    private static bool HasPopulatedDualBosses(RoomSet rooms) =>
        RoomSetBossRef(rooms) is not null and not DeprecatedEncounter
        && rooms.SecondBoss is not null and not DeprecatedEncounter;

    /// <summary>
    /// Ensures both Journey terminal bosses are assigned cleanly on a mutable <see cref="ThingsJourney"/>:
    /// <see cref="RoomSet.Boss"/> receives the Corridor Boss and <see cref="RoomSet.SecondBoss"/> receives
    /// the Rail Boss, respecting <see cref="EncounterSelectionPolicy"/> availability, weights, and forced rules.
    /// Idempotent once both slots hold non-deprecated encounters (skips re-rolling and RNG consumption on
    /// repeated <c>CreateMap</c> / <c>GoldenCompass</c> / save-load calls).
    /// </summary>
    internal void EnsureDualBossesAssigned(Rng rng) => AssignDualBossesCore(rng, forceReassign: false);

    /// <summary>
    /// Unconditionally normalizes both Journey terminal bosses right after <c>RunManager.GenerateRooms</c>
    /// so vanilla A0-A9 single-boss or A10+ swapped double-boss picks are corrected once per run.
    /// </summary>
    internal void ReassignDualBosses(Rng rng) => AssignDualBossesCore(rng, forceReassign: true);

    private static bool ContainsEncounter(IReadOnlyList<EncounterModel> bucket, EncounterModel? encounter) =>
        encounter is not null && bucket.Any(e => e.Id == encounter.Id);

    private void NormalizeSwappedDualBosses(RoomSet rooms)
    {
        EncounterModel? boss = RoomSetBossRef(rooms);
        EncounterModel? second = rooms.SecondBoss;
        if (boss is null || second is null)
            return;

        bool bossIsRailOnly = ContainsEncounter(AllRailBossEncounters, boss) &&
                              !ContainsEncounter(AllCorridorBossEncounters, boss);
        bool secondIsCorridorOnly = ContainsEncounter(AllCorridorBossEncounters, second) &&
                                    !ContainsEncounter(AllRailBossEncounters, second);
        if (bossIsRailOnly && secondIsCorridorOnly)
        {
            SetBossEncounter(second);
            SetSecondBossEncounter(boss);
        }
    }

    private void AssignDualBossesCore(Rng rng, bool forceReassign)
    {
        AssertMutable();
        if (_rooms is null)
            return;
        if (!forceReassign && HasPopulatedDualBosses(_rooms))
        {
            // Normalize ActLikeIt2 A10 Act 3 Fork swaps in place without consuming RNG.
            NormalizeSwappedDualBosses(_rooms);
            return;
        }

        Rng drawRng = rng ?? new Rng(1337UL);
        EncounterModel[] allJourneyBosses = AllCorridorBossEncounters
            .Concat(AllRailBossEncounters)
            .Distinct()
            .ToArray();
        EncounterModel[] enabledJourneyBosses = allJourneyBosses
            .Where(EncounterSelectionPolicy.IsAvailable)
            .ToArray();

        // 1. Corridor Boss -> _rooms.Boss
        EncounterModel? forcedCorridor = AllCorridorBossEncounters.FirstOrDefault(IsBossForced);
        EncounterModel corridorBoss;
        if (forcedCorridor is not null)
        {
            corridorBoss = forcedCorridor;
        }
        else
        {
            IReadOnlyList<EncounterModel> enabledCorridor = GetEnabledCorridorBossEncounters();
            if (enabledCorridor.Count > 0)
            {
                corridorBoss = EncounterSelectionPolicy.ChooseBoss(drawRng, enabledCorridor)
                    ?? enabledCorridor[0];
            }
            else if (enabledJourneyBosses.Length > 0)
            {
                corridorBoss = EncounterSelectionPolicy.ChooseBoss(drawRng, enabledJourneyBosses)
                    ?? enabledJourneyBosses[0];
            }
            else
            {
                corridorBoss = ModelDb.Encounter<QueenBoss>();
            }
        }

        SetBossEncounter(corridorBoss);

        // 2. Rail Boss -> _rooms.SecondBoss
        EncounterModel? forcedRail = AllRailBossEncounters.FirstOrDefault(IsBossForced);
        EncounterModel railBoss;
        if (forcedRail is not null)
        {
            railBoss = forcedRail;
        }
        else
        {
            IReadOnlyList<EncounterModel> enabledRail = GetEnabledRailBossEncounters();
            if (enabledRail.Count > 0)
            {
                railBoss = EncounterSelectionPolicy.ChooseBoss(drawRng, enabledRail)
                    ?? enabledRail[0];
            }
            else
            {
                EncounterModel[] distinctEnabled = enabledJourneyBosses
                    .Where(boss => boss.Id != corridorBoss.Id)
                    .ToArray();
                if (distinctEnabled.Length > 0)
                {
                    railBoss = EncounterSelectionPolicy.ChooseBoss(drawRng, distinctEnabled)
                        ?? distinctEnabled[0];
                }
                else if (enabledJourneyBosses.Length > 0)
                {
                    railBoss = EncounterSelectionPolicy.ChooseBoss(drawRng, enabledJourneyBosses)
                        ?? enabledJourneyBosses[0];
                }
                else
                {
                    EncounterModel fallbackRail = ModelDb.Encounter<TestSubjectBoss>();
                    railBoss = fallbackRail.Id != corridorBoss.Id
                        ? fallbackRail
                        : corridorBoss;
                }
            }
        }

        SetSecondBossEncounter(railBoss);
    }

    private static IEnumerable<EncounterModel> YieldBucket(IReadOnlyList<EncounterModel> bucket, bool unfiltered)
    {
        if (bucket.Count == 0)
            yield break;

        if (unfiltered)
        {
            for (int i = 0; i < bucket.Count; i++)
                yield return bucket[i];
            yield break;
        }

        bool yieldedAny = false;
        for (int i = 0; i < bucket.Count; i++)
        {
            EncounterModel encounter = bucket[i];
            if (EncounterSelectionPolicy.IsAvailable(encounter))
            {
                yieldedAny = true;
                yield return encounter;
            }
        }

        // Critical fallback: never leave a RoomSet encounter bucket empty.
        if (!yieldedAny)
        {
            for (int i = 0; i < bucket.Count; i++)
                yield return bucket[i];
        }
    }

    private static IEnumerable<EncounterModel> YieldTrainBucket(IReadOnlyList<EncounterModel> bucket, bool unfiltered)
    {
        if (bucket.Count == 0)
            yield break;

        for (int i = 0; i < bucket.Count; i++)
        {
            EncounterModel encounter = bucket[i];
            if (unfiltered || EncounterSelectionPolicy.IsAvailable(encounter))
                yield return encounter;
        }
    }

    /// <summary>
    /// Yields Journey's encounter catalog:
    /// - Under <see cref="MonsterEncounterCatalog.IsUnfilteredCatalogScope"/> (Bestiary, Progress, Run History):
    ///   yields ALL 22 Journey encounters including disabled and Train-exclusive regular/elite encounters.
    /// - During <see cref="ActModel.GenerateRooms"/> (<see cref="MonsterEncounterCatalog.IsJourneyCorridorRoomGenScope"/>):
    ///   excludes Train-exclusive weak/regular/elite encounters so Corridor <see cref="RoomSet"/> lists never roll
    ///   railway-only enemies (which are drawn strictly by <c>JourneyEncounterRouter</c> on railway nodes),
    ///   while keeping both Corridor and Rail bosses available in <see cref="ActModel.AllBossEncounters"/>.
    /// - During all other runtime queries (<see cref="ActModel.AllEncounters"/>, <see cref="ModelDb.AllEncounters"/>,
    ///   <see cref="UnlockState.all"/>, and third-party mods): yields all enabled Journey encounters including
    ///   Train-exclusive regular/elite encounters so railway combats are recognized as valid Journey act encounters
    ///   rather than orphaned event combats.
    /// </summary>
    public override IEnumerable<EncounterModel> GenerateAllEncounters() => GenerateOwnEncountersLive();

    /// <summary>
    /// Live unpatched generator invoked directly by <see cref="ThingsJourneyEncounterPoolPatch"/>'s deferred
    /// wrapper so <see cref="MonsterEncounterCatalog.IsUnfilteredCatalogScope"/>,
    /// <see cref="MonsterEncounterCatalog.IsJourneyCorridorRoomGenScope"/>, and <see cref="ThingsModConfig"/>
    /// are re-evaluated dynamically even when third-party act-content patchers eagerly materialize
    /// <see cref="GenerateAllEncounters"/> at startup.
    /// </summary>
    internal IEnumerable<EncounterModel> GenerateOwnEncountersLive()
    {
        bool unfiltered = MonsterEncounterCatalog.IsUnfilteredCatalogScope;
        bool includeTrainEncounters = unfiltered || !MonsterEncounterCatalog.IsJourneyCorridorRoomGenScope;

        // Corridor Weak encounters (3)
        foreach (EncounterModel encounter in YieldBucket(AllCorridorWeakEncounters, unfiltered))
            yield return encounter;

        // Train Weak encounters (0 currently)
        if (includeTrainEncounters)
        {
            foreach (EncounterModel encounter in YieldTrainBucket(AllTrainWeakEncounters, unfiltered))
                yield return encounter;
        }

        // Corridor Regular encounters (7)
        foreach (EncounterModel encounter in YieldBucket(AllCorridorRegularEncounters, unfiltered))
            yield return encounter;

        // Train-exclusive Regular encounters (4): exposed during normal runtime & unfiltered catalog
        // scopes, and excluded only during ActModel.GenerateRooms corridor RoomSet generation.
        if (includeTrainEncounters)
        {
            foreach (EncounterModel encounter in YieldTrainBucket(AllTrainRegularEncounters, unfiltered))
                yield return encounter;
        }

        // Corridor Elite encounters (3)
        foreach (EncounterModel encounter in YieldBucket(AllCorridorEliteEncounters, unfiltered))
            yield return encounter;

        // Train Elite encounters (3): same runtime visibility & corridor-generation isolation as Train Regulars.
        if (includeTrainEncounters)
        {
            foreach (EncounterModel encounter in YieldTrainBucket(AllTrainEliteEncounters, unfiltered))
                yield return encounter;
        }

        // Boss encounters (2: Corridor Boss + Rail Boss)
        EncounterModel[] allBosses = AllCorridorBossEncounters
            .Concat(AllRailBossEncounters)
            .Distinct()
            .ToArray();

        if (unfiltered)
        {
            foreach (EncounterModel boss in allBosses)
                yield return boss;
            yield break;
        }

        EncounterModel? forcedBoss = allBosses.FirstOrDefault(IsBossForced);
        if (forcedBoss is not null)
        {
            yield return forcedBoss;
            yield break;
        }

        bool yieldedBoss = false;
        foreach (EncounterModel boss in allBosses)
        {
            if (EncounterSelectionPolicy.IsAvailable(boss))
            {
                yieldedBoss = true;
                yield return boss;
            }
        }

        if (!yieldedBoss)
        {
            yield return ModelDb.Encounter<QueenBoss>();
        }
    }
}
