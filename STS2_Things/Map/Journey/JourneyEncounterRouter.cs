using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using STS2_Things.Acts;
using STS2_Things.Hooks;

namespace STS2_Things.Map.Journey;

/// <summary>
/// Deterministic, save-safe, multiplayer-safe encounter and event router for <see cref="ThingsJourney"/>.
/// Routes Rail Boss vs Corridor Boss by exact map coordinate, and selects independent seeded Train
/// encounters on Railway stations without disturbing the Corridor <see cref="RoomSet"/> cursors.
/// </summary>
public static class JourneyEncounterRouter
{
    [ThreadStatic]
    private static bool _skipNextNormalCursorAdvance;

    [ThreadStatic]
    private static bool _skipNextEliteCursorAdvance;

    [ThreadStatic]
    private static bool _skipNextEventCursorAdvance;

    public static bool TrySelectEncounter(
        ThingsJourney act,
        RoomType roomType,
        out EncounterModel? encounter)
    {
        encounter = null;
        ClearSkipFlagFor(roomType);

        RunState? runState = RunManager.Instance?.DebugOnlyGetState();
        if (runState == null || runState.Map == null || !JourneyRailwayPlan.IsJourneyDualBossMap(runState, runState.Map))
            return false;

        if (roomType == RoomType.Boss)
        {
            if (act.SecondBossEncounter == null)
                act.EnsureDualBossesAssigned(runState.Rng.UpFront);

            MapCoord? currentCoord = runState.CurrentMapCoord;
            if (currentCoord.HasValue &&
                runState.Map.SecondBossMapPoint != null &&
                currentCoord.Value == runState.Map.SecondBossMapPoint.coord)
            {
                encounter = act.SecondBossEncounter ?? act.BossEncounter;
            }
            else
            {
                encounter = act.BossEncounter;
            }

            return encounter != null;
        }

        JourneyRailwayPlan? plan = JourneyRailwayPlan.Resolve(runState, runState.Map);
        if (plan == null ||
            runState.CurrentMapCoord is not { } coord ||
            !plan.IsRailStation(coord) ||
            coord.row < plan.StartRow)
        {
            return false;
        }

        if (roomType == RoomType.Monster)
        {
            IReadOnlyList<EncounterModel> pool = ThingsJourney.GetEnabledTrainRegularEncounters();
            if (pool.Count == 0)
                return false;

            int priorCount = CountPriorTrainEncounters(
                runState,
                coord,
                RoomType.Monster,
                ThingsJourney.AllTrainRegularEncounters);

            Rng rng = new Rng(runState.Rng.Seed, $"act_{runState.CurrentActIndex + 1}_journey_train_normal");
            encounter = PickFromSeededCycle(pool, rng, priorCount);
            if (encounter != null)
            {
                _skipNextNormalCursorAdvance = true;
                return true;
            }

            return false;
        }

        if (roomType == RoomType.Elite)
        {
            if (HasPendingForcedEliteChoice(runState, coord))
                return false;

            IReadOnlyList<EncounterModel> pool = ThingsJourney.GetEnabledTrainEliteEncounters();
            if (pool.Count == 0)
                return false;

            int priorCount = CountPriorTrainEncounters(
                runState,
                coord,
                RoomType.Elite,
                ThingsJourney.AllTrainEliteEncounters);

            Rng rng = new Rng(runState.Rng.Seed, $"act_{runState.CurrentActIndex + 1}_journey_train_elite");
            encounter = PickFromSeededCycle(pool, rng, priorCount);
            if (encounter != null)
            {
                _skipNextEliteCursorAdvance = true;
                return true;
            }

            return false;
        }

        return false;
    }

    public static bool TrySelectTrainEvent(
        ThingsJourney act,
        RunState runState,
        out EventModel? ev)
    {
        _ = act;
        _skipNextEventCursorAdvance = false;
        ev = null;

        IReadOnlyList<EventModel> enabledTrainEvents = ThingsJourney.GetEnabledTrainEvents();
        if (enabledTrainEvents.Count == 0)
            return false;

        if (!JourneyRailwayPlan.IsJourneyDualBossMap(runState, runState.Map))
            return false;

        JourneyRailwayPlan? plan = JourneyRailwayPlan.Resolve(runState, runState.Map);
        if (plan == null ||
            runState.CurrentMapCoord is not { } coord ||
            !plan.IsRailStation(coord) ||
            coord.row < plan.StartRow)
        {
            return false;
        }

        List<EventModel> available = enabledTrainEvents
            .Where(e => e.IsAllowed(runState) && !runState.VisitedEventIds.Contains(e.Id))
            .OrderBy(e => e.Id.Entry, StringComparer.Ordinal)
            .ToList();

        if (available.Count == 0)
            return false;

        Rng rng = new Rng(runState.Rng.Seed, $"act_{runState.CurrentActIndex + 1}_journey_train_event");
        EventSelectionPolicy.WeightedShuffleEvents(available, rng);

        EventModel selected = Hook.ModifyNextEvent(runState, available[0]);
        runState.AddVisitedEvent(selected);
        _skipNextEventCursorAdvance = true;
        ev = selected;
        return true;
    }

    public static bool ShouldSkipCursorAdvance(ThingsJourney act, RoomType roomType)
    {
        _ = act;
        switch (roomType)
        {
            case RoomType.Monster:
                if (_skipNextNormalCursorAdvance)
                {
                    _skipNextNormalCursorAdvance = false;
                    return true;
                }
                return IsCurrentRoomATrainContent(RoomType.Monster);

            case RoomType.Elite:
                if (_skipNextEliteCursorAdvance)
                {
                    _skipNextEliteCursorAdvance = false;
                    return true;
                }
                return IsCurrentRoomATrainContent(RoomType.Elite);

            case RoomType.Event:
                if (_skipNextEventCursorAdvance)
                {
                    _skipNextEventCursorAdvance = false;
                    return true;
                }
                return IsCurrentRoomATrainContent(RoomType.Event);

            default:
                return false;
        }
    }

    private static void ClearSkipFlagFor(RoomType roomType)
    {
        switch (roomType)
        {
            case RoomType.Monster:
                _skipNextNormalCursorAdvance = false;
                break;
            case RoomType.Elite:
                _skipNextEliteCursorAdvance = false;
                break;
            case RoomType.Event:
                _skipNextEventCursorAdvance = false;
                break;
        }
    }

    private static bool IsCurrentRoomATrainContent(RoomType roomType)
    {
        RunState? runState = RunManager.Instance?.DebugOnlyGetState();
        if (runState == null || runState.Map == null || !JourneyRailwayPlan.IsJourneyDualBossMap(runState, runState.Map))
            return false;

        JourneyRailwayPlan? plan = JourneyRailwayPlan.Resolve(runState, runState.Map);
        if (plan == null ||
            runState.CurrentMapCoord is not { } coord ||
            !plan.IsRailStation(coord) ||
            coord.row < plan.StartRow)
        {
            return false;
        }

        if (roomType == RoomType.Monster && runState.CurrentRoom is CombatRoom monsterRoom)
        {
            ModelId? id = monsterRoom.Encounter?.Id;
            return id != null && ThingsJourney.AllTrainRegularEncounters.Any(e => e.Id == id);
        }

        if (roomType == RoomType.Elite && runState.CurrentRoom is CombatRoom eliteRoom)
        {
            ModelId? id = eliteRoom.Encounter?.Id;
            return id != null && ThingsJourney.AllTrainEliteEncounters.Any(e => e.Id == id);
        }

        if (roomType == RoomType.Event && runState.CurrentRoom is EventRoom eventRoom)
        {
            ModelId? id = eventRoom.CanonicalEvent?.Id;
            return id != null && ThingsJourney.AllTrainEvents.Any(e => e.Id == id);
        }

        return false;
    }

    private static int CountPriorTrainEncounters(
        RunState runState,
        MapCoord currentCoord,
        RoomType roomType,
        IReadOnlyList<EncounterModel> allTrainPool)
    {
        if (allTrainPool.Count == 0 ||
            runState.CurrentActIndex < 0 ||
            runState.CurrentActIndex >= runState.MapPointHistory.Count)
        {
            return 0;
        }

        HashSet<ModelId> trainIds = new HashSet<ModelId>(allTrainPool.Select(e => e.Id));
        MapPointHistoryEntry? currentEntry = runState.GetHistoryEntryFor(
            new MapLocation(currentCoord, runState.CurrentActIndex));

        int count = 0;
        IReadOnlyList<MapPointHistoryEntry> actHistory = runState.MapPointHistory[runState.CurrentActIndex];
        for (int i = 0; i < actHistory.Count; i++)
        {
            MapPointHistoryEntry entry = actHistory[i];
            if (ReferenceEquals(entry, currentEntry))
                continue;

            for (int r = 0; r < entry.Rooms.Count; r++)
            {
                MapPointRoomHistoryEntry room = entry.Rooms[r];
                if (room.RoomType == roomType && room.ModelId != null && trainIds.Contains(room.ModelId))
                {
                    count++;
                    break;
                }
            }
        }

        return count;
    }

    private static bool HasPendingForcedEliteChoice(RunState runState, MapCoord currentCoord)
    {
        if (runState.CurrentActIndex < 0 || runState.CurrentActIndex >= runState.MapPointHistory.Count)
            return false;

        MapPointHistoryEntry? currentEntry = runState.GetHistoryEntryFor(
            new MapLocation(currentCoord, runState.CurrentActIndex));
        IReadOnlyList<MapPointHistoryEntry> actHistory = runState.MapPointHistory[runState.CurrentActIndex];

        for (int i = actHistory.Count - 1; i >= 0; i--)
        {
            MapPointHistoryEntry entry = actHistory[i];
            if (ReferenceEquals(entry, currentEntry))
                continue;

            for (int r = 0; r < entry.Rooms.Count; r++)
            {
                if (entry.Rooms[r].RoomType == RoomType.Elite)
                    return false;
            }

            for (int p = 0; p < entry.PlayerStats.Count; p++)
            {
                IReadOnlyList<EventOptionHistoryEntry> choices = entry.PlayerStats[p].EventChoices;
                for (int c = 0; c < choices.Count; c++)
                {
                    string? key = choices[c].Title?.LocEntryKey;
                    if (string.Equals(key, "THINGS_ABRUPT_DECK.pages.INITIAL.options.PICK_UNCOMMON.title", StringComparison.Ordinal) ||
                        string.Equals(key, "THINGS_ECLIPSED_SUNDIAL.pages.INITIAL.options.FACE_ECLIPSE.title", StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static EncounterModel? PickFromSeededCycle(
        IReadOnlyList<EncounterModel> pool,
        Rng rng,
        int targetIndex)
    {
        if (pool.Count == 0)
            return null;

        EncounterModel[] canonicalOrder = pool
            .OrderBy(e => e.Id.Entry, StringComparer.Ordinal)
            .ToArray();

        if (canonicalOrder.Length == 1)
            return canonicalOrder[0];

        int index = Math.Max(0, targetIndex);
        ModelId? lastModelId = null;

        if (EncounterSelectionPolicy.HasCustomWeights(canonicalOrder))
        {
            // Match EncounterSelectionPolicy.DrawEncounter for Regular/Elite custom weights:
            // draw with replacement by WeightPercent while avoiding immediate consecutive repeats.
            for (int step = 0; step <= index; step++)
            {
                EncounterModel? pick = EncounterSelectionPolicy.PickWeightedNoRepeat(canonicalOrder, rng, lastModelId);
                if (pick is null)
                    return canonicalOrder[0];
                if (step == index)
                    return pick;
                lastModelId = pick.Id;
            }
        }

        int produced = 0;

        while (true)
        {
            List<EncounterModel> deck = new List<EncounterModel>(canonicalOrder);
            deck.UnstableShuffle(rng);

            if (lastModelId != null && deck[0].Id == lastModelId)
            {
                (deck[0], deck[1]) = (deck[1], deck[0]);
            }

            for (int i = 0; i < deck.Count; i++)
            {
                EncounterModel candidate = deck[i];
                if (produced == index)
                    return candidate;

                lastModelId = candidate.Id;
                produced++;
            }
        }
    }
}
