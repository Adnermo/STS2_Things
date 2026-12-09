using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Config;
using STS2_Things.Events;

namespace STS2_Things.Hooks;

/// <summary>Event availability and weighted shuffle policy using canonical IDs and seeded RNG.</summary>
public static class EventSelectionPolicy
{
    private static readonly AccessTools.FieldRef<ActModel, RoomSet?>? ActRoomsFieldRef =
        AccessTools.Field(typeof(ActModel), "_rooms") is { } roomsField && roomsField.FieldType == typeof(RoomSet)
            ? AccessTools.FieldRefAccess<ActModel, RoomSet?>("_rooms")
            : null;
    public static string? EnabledKey(EventModel ev) => ev switch
    {
        ThingsRobberyFakeMerchant => ThingsModConfig.EventRobberyFakeMerchantEnabled,
        ThingsBackrooms => ThingsModConfig.EventBackroomsEnabled,
        ThingsMedusa => ThingsModConfig.EventMedusaEnabled,
        ThingsCuttingItClose => ThingsModConfig.EventCuttingItCloseEnabled,
        ThingsRealityAlignedHouses => ThingsModConfig.EventRealityAlignedHousesEnabled,
        ThingsShadowCloakroom => ThingsModConfig.EventShadowCloakroomEnabled,
        ThingsEchoingWell => ThingsModConfig.EventEchoingWellEnabled,
        ThingsPoliteMaw => ThingsModConfig.EventPoliteMawEnabled,
        ThingsMycelialBank => ThingsModConfig.EventMycelialBankEnabled,
        ThingsUnlitFire => ThingsModConfig.EventUnlitFireEnabled,
        ThingsRelicWorkshop => ThingsModConfig.EventRelicWorkshopEnabled,
        ThingsPotionTasting => ThingsModConfig.EventPotionTastingEnabled,
        ThingsNarrowGate => ThingsModConfig.EventNarrowGateEnabled,
        ThingsBitingChest => ThingsModConfig.EventBitingChestEnabled,
        ThingsCrowdedWard => ThingsModConfig.EventCrowdedWardEnabled,
        ThingsReturnsCounter => ThingsModConfig.EventReturnsCounterEnabled,
        ThingsHotWaxBox => ThingsModConfig.EventHotWaxBoxEnabled,
        ThingsWarmRoyalCell => ThingsModConfig.EventWarmRoyalCellEnabled,
        ThingsSpliceBooth => ThingsModConfig.EventSpliceBoothEnabled,
        ThingsGildedPress => ThingsModConfig.EventGildedPressEnabled,
        ThingsCrookedCounterweight => ThingsModConfig.EventCrookedCounterweightEnabled,
        ThingsAntSortingTable => ThingsModConfig.EventAntSortingTableEnabled,
        ThingsGrudgeVendingMachine => ThingsModConfig.EventGrudgeVendingMachineEnabled,
        ThingsBlindCrabInkwell => ThingsModConfig.EventBlindCrabInkwellEnabled,
        ThingsChronometerRig => ThingsModConfig.EventChronometerRigEnabled,
        ThingsSilveredGallery => ThingsModConfig.EventSilveredGalleryEnabled,
        ThingsCrackedBrazier => ThingsModConfig.EventCrackedBrazierEnabled,
        ThingsSiltWinch => ThingsModConfig.EventSiltWinchEnabled,
        ThingsBilgeMines => ThingsModConfig.EventBilgeMinesEnabled,
        ThingsMossRuneLoom => ThingsModConfig.EventMossRuneLoomEnabled,
        ThingsClamClaw => ThingsModConfig.EventClamClawEnabled,
        ThingsForestPlinko => ThingsModConfig.EventForestPlinkoEnabled,
        ThingsBronzeCauldron => ThingsModConfig.EventBronzeCauldronEnabled,
        ThingsLendingVine => ThingsModConfig.EventLendingVineEnabled,
        ThingsOverstuffedBrood => ThingsModConfig.EventOverstuffedBroodEnabled,
        ThingsScalesOfVanity => ThingsModConfig.EventScalesOfVanityEnabled,
        ThingsWallCrackLedger => ThingsModConfig.EventWallCrackLedgerEnabled,
        ThingsSpikedDoor => ThingsModConfig.EventSpikedDoorEnabled,
        ThingsAbruptDeck => ThingsModConfig.EventAbruptDeckEnabled,
        ThingsCrackedArmillary => ThingsModConfig.EventCrackedArmillaryEnabled,
        ThingsFadedMilestone => ThingsModConfig.EventFadedMilestoneEnabled,
        ThingsHalfStarryNight => ThingsModConfig.EventHalfStarryNightEnabled,
        ThingsCorridorLantern => ThingsModConfig.EventCorridorLanternEnabled,
        ThingsDraftyWindow => ThingsModConfig.EventDraftyWindowEnabled,
        ThingsEclipsedSundial => ThingsModConfig.EventEclipsedSundialEnabled,
        ThingsMisfiledCatalog => ThingsModConfig.EventMisfiledCatalogEnabled,
        ThingsAstrolabeFork => ThingsModConfig.EventAstrolabeForkEnabled,
        ThingsDawnDuskLine => ThingsModConfig.EventDawnDuskLineEnabled,
        ThingsMoonphaseWell => ThingsModConfig.EventMoonphaseWellEnabled,
        ThingsTwinLecterns => ThingsModConfig.EventTwinLecternsEnabled,
        ThingsSunDriedMoonlight => ThingsModConfig.EventSunDriedMoonlightEnabled,
        ThingsLuggageRack => ThingsModConfig.EventLuggageRackEnabled,
        ThingsAfterHoursGalley => ThingsModConfig.EventAfterHoursGalleyEnabled,
        ThingsCoalTender => ThingsModConfig.EventCoalTenderEnabled,
        ThingsOpenSeaWindow => ThingsModConfig.EventOpenSeaWindowEnabled,
        ThingsUnclaimedFreight => ThingsModConfig.EventUnclaimedFreightEnabled,
        ThingsBackwardClock => ThingsModConfig.EventBackwardClockEnabled,
        ThingsBountyPoster => ThingsModConfig.EventBountyPosterEnabled,
        ThingsRegisteredMail => ThingsModConfig.EventRegisteredMailEnabled,
        ThingsStarBlank => ThingsModConfig.EventStarBlankEnabled,
        ThingsClockworkFinchEvent => ThingsModConfig.EventClockworkFinchEventEnabled,
        ThingsStampBookEvent => ThingsModConfig.EventStampBookEventEnabled,
        ThingsRotatingBindery => ThingsModConfig.EventRotatingBinderyEnabled,
        ThingsStarlightBarCar => ThingsModConfig.EventStarlightBarCarEnabled,
        ThingsSeaSignalSwitchbox => ThingsModConfig.EventSeaSignalSwitchboxEnabled,
        ThingsDivingBell => ThingsModConfig.EventDivingBellEnabled,
        ThingsOneItemCurio => ThingsModConfig.EventOneItemCurioEnabled,
        ThingsSunkenPostbox => ThingsModConfig.EventSunkenPostboxEnabled,
        ThingsWeightlessScale => ThingsModConfig.EventWeightlessScaleEnabled,
        ThingsTrainAuction => ThingsModConfig.EventTrainAuctionEnabled,
        ThingsCorridorAuction => ThingsModConfig.EventCorridorAuctionEnabled,
        ThingsTidalSmugglerTunnel => ThingsModConfig.EventTidalSmugglerTunnelEnabled,
        ThingsThreeLyingCrows => ThingsModConfig.EventThreeLyingCrowsEnabled,
        ThingsSilentBanquet => ThingsModConfig.EventSilentBanquetEnabled,
        ThingsBitterQuarrel => ThingsModConfig.EventBitterQuarrelEnabled,
        ThingsStackedDeck => ThingsModConfig.EventStackedDeckEnabled,
        ThingsRoadNotTaken => ThingsModConfig.EventRoadNotTakenEnabled,
        ThingsPhilosopherStoneEvent => ThingsModConfig.EventPhilosopherStoneEventEnabled,
        ThingsGildedScarabEvent => ThingsModConfig.EventGildedScarabEventEnabled,
        ThingsLingeringAlembic => ThingsModConfig.EventLingeringAlembicEnabled,
        ThingsVolunteersBurden => ThingsModConfig.EventVolunteersBurdenEnabled,
        _ => null,
    };

    public static string? WeightKey(EventModel ev) => ev switch
    {
        ThingsRobberyFakeMerchant => ThingsModConfig.EventRobberyFakeMerchantWeightPercent,
        ThingsBackrooms => ThingsModConfig.EventBackroomsWeightPercent,
        ThingsMedusa => ThingsModConfig.EventMedusaWeightPercent,
        ThingsCuttingItClose => ThingsModConfig.EventCuttingItCloseWeightPercent,
        ThingsRealityAlignedHouses => ThingsModConfig.EventRealityAlignedHousesWeightPercent,
        ThingsShadowCloakroom => ThingsModConfig.EventShadowCloakroomWeightPercent,
        ThingsEchoingWell => ThingsModConfig.EventEchoingWellWeightPercent,
        ThingsPoliteMaw => ThingsModConfig.EventPoliteMawWeightPercent,
        ThingsMycelialBank => ThingsModConfig.EventMycelialBankWeightPercent,
        ThingsUnlitFire => ThingsModConfig.EventUnlitFireWeightPercent,
        ThingsRelicWorkshop => ThingsModConfig.EventRelicWorkshopWeightPercent,
        ThingsPotionTasting => ThingsModConfig.EventPotionTastingWeightPercent,
        ThingsNarrowGate => ThingsModConfig.EventNarrowGateWeightPercent,
        ThingsBitingChest => ThingsModConfig.EventBitingChestWeightPercent,
        ThingsCrowdedWard => ThingsModConfig.EventCrowdedWardWeightPercent,
        ThingsReturnsCounter => ThingsModConfig.EventReturnsCounterWeightPercent,
        ThingsHotWaxBox => ThingsModConfig.EventHotWaxBoxWeightPercent,
        ThingsWarmRoyalCell => ThingsModConfig.EventWarmRoyalCellWeightPercent,
        ThingsSpliceBooth => ThingsModConfig.EventSpliceBoothWeightPercent,
        ThingsGildedPress => ThingsModConfig.EventGildedPressWeightPercent,
        ThingsCrookedCounterweight => ThingsModConfig.EventCrookedCounterweightWeightPercent,
        ThingsAntSortingTable => ThingsModConfig.EventAntSortingTableWeightPercent,
        ThingsGrudgeVendingMachine => ThingsModConfig.EventGrudgeVendingMachineWeightPercent,
        ThingsBlindCrabInkwell => ThingsModConfig.EventBlindCrabInkwellWeightPercent,
        ThingsChronometerRig => ThingsModConfig.EventChronometerRigWeightPercent,
        ThingsSilveredGallery => ThingsModConfig.EventSilveredGalleryWeightPercent,
        ThingsCrackedBrazier => ThingsModConfig.EventCrackedBrazierWeightPercent,
        ThingsSiltWinch => ThingsModConfig.EventSiltWinchWeightPercent,
        ThingsBilgeMines => ThingsModConfig.EventBilgeMinesWeightPercent,
        ThingsMossRuneLoom => ThingsModConfig.EventMossRuneLoomWeightPercent,
        ThingsClamClaw => ThingsModConfig.EventClamClawWeightPercent,
        ThingsForestPlinko => ThingsModConfig.EventForestPlinkoWeightPercent,
        ThingsBronzeCauldron => ThingsModConfig.EventBronzeCauldronWeightPercent,
        ThingsLendingVine => ThingsModConfig.EventLendingVineWeightPercent,
        ThingsOverstuffedBrood => ThingsModConfig.EventOverstuffedBroodWeightPercent,
        ThingsScalesOfVanity => ThingsModConfig.EventScalesOfVanityWeightPercent,
        ThingsWallCrackLedger => ThingsModConfig.EventWallCrackLedgerWeightPercent,
        ThingsSpikedDoor => ThingsModConfig.EventSpikedDoorWeightPercent,
        ThingsAbruptDeck => ThingsModConfig.EventAbruptDeckWeightPercent,
        ThingsCrackedArmillary => ThingsModConfig.EventCrackedArmillaryWeightPercent,
        ThingsFadedMilestone => ThingsModConfig.EventFadedMilestoneWeightPercent,
        ThingsHalfStarryNight => ThingsModConfig.EventHalfStarryNightWeightPercent,
        ThingsCorridorLantern => ThingsModConfig.EventCorridorLanternWeightPercent,
        ThingsDraftyWindow => ThingsModConfig.EventDraftyWindowWeightPercent,
        ThingsEclipsedSundial => ThingsModConfig.EventEclipsedSundialWeightPercent,
        ThingsMisfiledCatalog => ThingsModConfig.EventMisfiledCatalogWeightPercent,
        ThingsAstrolabeFork => ThingsModConfig.EventAstrolabeForkWeightPercent,
        ThingsDawnDuskLine => ThingsModConfig.EventDawnDuskLineWeightPercent,
        ThingsMoonphaseWell => ThingsModConfig.EventMoonphaseWellWeightPercent,
        ThingsTwinLecterns => ThingsModConfig.EventTwinLecternsWeightPercent,
        ThingsSunDriedMoonlight => ThingsModConfig.EventSunDriedMoonlightWeightPercent,
        ThingsLuggageRack => ThingsModConfig.EventLuggageRackWeightPercent,
        ThingsAfterHoursGalley => ThingsModConfig.EventAfterHoursGalleyWeightPercent,
        ThingsCoalTender => ThingsModConfig.EventCoalTenderWeightPercent,
        ThingsOpenSeaWindow => ThingsModConfig.EventOpenSeaWindowWeightPercent,
        ThingsUnclaimedFreight => ThingsModConfig.EventUnclaimedFreightWeightPercent,
        ThingsBackwardClock => ThingsModConfig.EventBackwardClockWeightPercent,
        ThingsBountyPoster => ThingsModConfig.EventBountyPosterWeightPercent,
        ThingsRegisteredMail => ThingsModConfig.EventRegisteredMailWeightPercent,
        ThingsStarBlank => ThingsModConfig.EventStarBlankWeightPercent,
        ThingsClockworkFinchEvent => ThingsModConfig.EventClockworkFinchEventWeightPercent,
        ThingsStampBookEvent => ThingsModConfig.EventStampBookEventWeightPercent,
        ThingsRotatingBindery => ThingsModConfig.EventRotatingBinderyWeightPercent,
        ThingsStarlightBarCar => ThingsModConfig.EventStarlightBarCarWeightPercent,
        ThingsSeaSignalSwitchbox => ThingsModConfig.EventSeaSignalSwitchboxWeightPercent,
        ThingsDivingBell => ThingsModConfig.EventDivingBellWeightPercent,
        ThingsOneItemCurio => ThingsModConfig.EventOneItemCurioWeightPercent,
        ThingsSunkenPostbox => ThingsModConfig.EventSunkenPostboxWeightPercent,
        ThingsWeightlessScale => ThingsModConfig.EventWeightlessScaleWeightPercent,
        ThingsTrainAuction => ThingsModConfig.EventTrainAuctionWeightPercent,
        ThingsCorridorAuction => ThingsModConfig.EventCorridorAuctionWeightPercent,
        ThingsTidalSmugglerTunnel => ThingsModConfig.EventTidalSmugglerTunnelWeightPercent,
        ThingsThreeLyingCrows => ThingsModConfig.EventThreeLyingCrowsWeightPercent,
        ThingsSilentBanquet => ThingsModConfig.EventSilentBanquetWeightPercent,
        ThingsBitterQuarrel => ThingsModConfig.EventBitterQuarrelWeightPercent,
        ThingsStackedDeck => ThingsModConfig.EventStackedDeckWeightPercent,
        ThingsRoadNotTaken => ThingsModConfig.EventRoadNotTakenWeightPercent,
        ThingsPhilosopherStoneEvent => ThingsModConfig.EventPhilosopherStoneEventWeightPercent,
        ThingsGildedScarabEvent => ThingsModConfig.EventGildedScarabEventWeightPercent,
        ThingsLingeringAlembic => ThingsModConfig.EventLingeringAlembicWeightPercent,
        ThingsVolunteersBurden => ThingsModConfig.EventVolunteersBurdenWeightPercent,
        _ => null,
    };

    public static double GetWeight(EventModel ev) =>
        WeightKey(ev) is { } key ? ThingsModConfig.GetInt(key) / 100.0 : 1.0;

    public static bool IsAvailable(EventModel ev) =>
        EnabledKey(ev) is not { } key || (ThingsModConfig.IsEnabled(key) && GetWeight(ev) > 0);

    public static List<EventModel> WeightedShuffleEvents(List<EventModel> list, Rng rng)
    {
        if (list.Count <= 1 || list.All(ev => GetWeight(ev) == 1.0))
            return list.UnstableShuffle(rng);

#if STS2_V113_1
        // Consume exactly 1 draw from the parent RNG (matching v114 ListExtensions.UnstableShuffle)
        // so downstream encounter/boss/ancient draws stay aligned when event weights change.
        Rng childRng = new(rng.NextUnsignedLong());
#else
        // Match v111.1 ListExtensions.UnstableShuffle exact draw count (list.Count - 1 PRNG steps
        // and counter increments) so downstream encounter/boss/ancient draws stay aligned.
        ulong derivedSeed = 0x9E3779B97F4A7C15UL;
        for (int i = 1; i < list.Count; i++)
        {
            derivedSeed = (derivedSeed ^ rng.NextUnsignedLong()) * 0xBF58476D1CE4E5B9UL;
            derivedSeed ^= derivedSeed >> 27;
        }
        Rng childRng = new(derivedSeed);
#endif
        EventModel[] ordered = DeterministicContentOrder.SortBaseThenMods(list).ToArray();
        var bag = new GrabBag<EventModel>();
        foreach (EventModel ev in ordered)
        {
            // Use exact integer percent weights inside GrabBag to avoid cumulative double subtraction drift.
            int weightPercent = WeightKey(ev) is { } key ? ThingsModConfig.GetInt(key) : 100;
            if (weightPercent > 0)
                bag.Add(ev, weightPercent);
        }

        bool allZeroFallback = !bag.Any();
        if (allZeroFallback)
        {
            foreach (EventModel ev in ordered)
                bag.Add(ev, 1.0);
        }

        list.Clear();
        while (bag.Any())
        {
            EventModel? picked = bag.GrabAndRemove(childRng);
            if (picked is null)
            {
                foreach (EventModel ev in ordered)
                {
                    if (!list.Contains(ev) && (allZeroFallback || GetWeight(ev) > 0))
                        list.Add(ev);
                }
                break;
            }
            list.Add(picked);
        }

        return list;
    }

    private static Rng CreateDeterministicFallbackRng(ActModel act, Rng? rng)
    {
        ulong seed = rng is not null
            ? new Rng(rng.ToSerializable()).NextUnsignedLong()
            : 0x9E3779B97F4A7C15UL;
        unchecked
        {
            seed ^= StringHelper.GetDeterministicHashCode(act.Id.Entry) * 0xBF58476D1CE4E5B9UL;
            seed ^= StringHelper.GetDeterministicHashCode("things_event_fallback");
        }
        return new Rng(seed == 0UL ? 1337UL : seed);
    }

    /// <summary>
    /// Safe postfix fallback when another mod altered <c>ActModel.GenerateRooms</c> IL so
    /// <c>ConfiguredEventShufflePatch</c> could not replace <c>UnstableShuffle</c>.
    /// Zero-cost no-op whenever the transpiler matched normally.
    /// </summary>
    public static void ApplyFallbackEventSelection(ActModel act, Rng? rng)
    {
        if (act is null || ActRoomsFieldRef is null)
            return;

        RoomSet? rooms = ActRoomsFieldRef(act);
        if (rooms is null || rooms.events.Count == 0)
            return;

        List<EventModel> events = rooms.events;
        if (events.Any(ev => !IsAvailable(ev)))
        {
            List<EventModel> allowed = events.Where(IsAvailable).ToList();
            if (allowed.Count > 0)
            {
                events.Clear();
                events.AddRange(allowed);
            }
        }

        if (events.Count <= 1 || events.All(ev => GetWeight(ev) == 1.0))
            return;

        WeightedShuffleEvents(events, CreateDeterministicFallbackRng(act, rng));
    }
}

[HarmonyPatch]
internal static class ConfiguredEventShufflePatch
{
    internal static bool IsEventShuffleTranspilerMatched { get; private set; }

    private static MethodBase TargetMethod()
    {
#if STS2_V113_1
        return AccessTools.Method(typeof(ActModel), nameof(ActModel.GenerateRooms),
            [typeof(Rng), typeof(UnlockState), typeof(bool), typeof(bool)]);
#else
        return AccessTools.Method(typeof(ActModel), nameof(ActModel.GenerateRooms),
            [typeof(Rng), typeof(UnlockState), typeof(bool)]);
#endif
    }

    private static bool IsEventUnstableShuffleCall(CodeInstruction instruction) =>
        instruction.operand is MethodInfo method
        && method.DeclaringType == typeof(ListExtensions)
        && method.Name == nameof(ListExtensions.UnstableShuffle)
        && method.IsGenericMethod
        && method.GetGenericArguments().SequenceEqual([typeof(EventModel)]);

    [HarmonyPriority(Priority.Last)]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        List<CodeInstruction> code = instructions.ToList();
        MethodInfo replacement = AccessTools.Method(
            typeof(EventSelectionPolicy),
            nameof(EventSelectionPolicy.WeightedShuffleEvents),
            [typeof(List<EventModel>), typeof(Rng)]);

        List<CodeInstruction> matches = code.Where(IsEventUnstableShuffleCall).ToList();
        if (matches.Count == 1)
        {
            matches[0].opcode = OpCodes.Call;
            matches[0].operand = replacement;
            IsEventShuffleTranspilerMatched = true;
            return code;
        }

        IsEventShuffleTranspilerMatched = false;
        Log.Warn(
            $"STS2_Things: Event shuffle IL differed on ActModel.GenerateRooms " +
            $"(UnstableShuffle<EventModel> calls={matches.Count}); keeping original IL and enabling postfix fallback.");
        return code;
    }

    private static void Postfix(ActModel __instance, Rng? rng)
    {
        if (IsEventShuffleTranspilerMatched)
            return;
        EventSelectionPolicy.ApplyFallbackEventSelection(__instance, rng);
    }

    [HarmonyCleanup]
    private static Exception? Cleanup(Exception? exception)
    {
        if (exception is not null)
            IsEventShuffleTranspilerMatched = false;
        return exception;
    }
}
