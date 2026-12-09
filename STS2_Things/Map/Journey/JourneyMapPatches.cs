using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Modifiers;
using MegaCrit.Sts2.Core.Models.Relics;
#if STS2_V113_1
using MegaCrit.Sts2.Core.Nodes;
#endif
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
#if !STS2_V113_1
using MegaCrit.Sts2.Core.Nodes.HoverTips;
#endif
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.sts2.Core.Nodes.TopBar;
using STS2_Things.Acts;
using STS2_Things.Platform;

namespace STS2_Things.Map.Journey;

[HarmonyPatch(typeof(ActModel), nameof(ActModel.CreateMap), [typeof(RunState), typeof(bool)])]
internal static class JourneyActCreateMapPatch
{
    private static bool Prefix(ActModel __instance, RunState runState, bool replaceTreasureWithElites, ref ActMap __result)
    {
        if (__instance is not ThingsJourney journey || Sts2VersionSeam.IsBlitz(runState))
            return true;

        journey.EnsureDualBossesAssigned(runState.Rng.UpFront);
        __result = ThingsJourneyActMap.CreateFor(runState, replaceTreasureWithElites);
        return false;
    }
}

[HarmonyPatch(typeof(BigGameHunter), nameof(BigGameHunter.ModifyGeneratedMap), [typeof(IRunState), typeof(ActMap), typeof(int)])]
internal static class JourneyBigGameHunterPatch
{
    private static bool Prefix(IRunState runState, ActMap map, int actIndex, ref ActMap __result)
    {
        if (Sts2VersionSeam.IsBlitz(runState) ||
            map is not ThingsJourneyActMap journeyMap ||
            actIndex < 0 ||
            actIndex >= runState.Acts.Count ||
            runState.Acts[actIndex] is not ThingsJourney)
        {
            return true;
        }

        MapPointTypeCounts countsOverride = new MapPointTypeCounts(journeyMap)
        {
            NumOfElites = (int)Math.Round(journeyMap.GetAllMapPoints().Count(p => p.PointType == MapPointType.Elite) * 2.5f),
            PointTypesThatIgnoreRules = new HashSet<MapPointType> { MapPointType.Elite }
        };

        __result = new ThingsJourneyActMap(
            new Rng(runState.Rng.Seed, $"act_{actIndex + 1}_map"),
            runState.Acts[actIndex],
            runState.Players.Count > 1,
            journeyMap.ShouldReplaceTreasureWithElites,
            countsOverride);
        return false;
    }
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.GenerateRooms))]
internal static class JourneyGenerateRoomsDoubleBossCapturePatch
{
    [HarmonyPriority(Priority.First)]
    private static void Prefix(RunManager __instance, out RunState? __state)
    {
        __state = __instance.DebugOnlyGetState();
        JourneyRailwayPlan.BeginGenerateRoomsCapture(__state);
    }

    [HarmonyPriority(Priority.First)]
    private static void Postfix(RunState? __state)
    {
        JourneyRailwayPlan.EndGenerateRoomsCapture(__state);
    }

    private static void Finalizer(RunState? __state)
    {
        JourneyRailwayPlan.EndGenerateRoomsCapture(__state);
    }
}

[HarmonyPatch(typeof(ActModel), nameof(ActModel.SetSecondBossEncounter))]
internal static class JourneySetSecondBossCapturePatch
{
    [HarmonyPriority(Priority.First)]
    private static void Prefix(ActModel __instance)
    {
        JourneyRailwayPlan.RecordGenerateRoomsSecondBossTarget(__instance);
    }
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.GenerateRooms))]
internal static class JourneyGenerateRoomsPatch
{
    [HarmonyPriority(Priority.Low)]
    private static void Postfix(RunManager __instance)
    {
        RunState? state = __instance.DebugOnlyGetState();
        if (state == null || Sts2VersionSeam.IsBlitz(state))
            return;

        foreach (ActModel act in state.Acts)
        {
            if (act is ThingsJourney journey)
            {
                journey.ReassignDualBosses(state.Rng.UpFront);
            }
        }
    }
}

[HarmonyPatch(typeof(ActModel), nameof(ActModel.PullNextEncounter), [typeof(RoomType)])]
internal static class JourneyPullNextEncounterPatch
{
    private static bool Prefix(ActModel __instance, RoomType roomType, ref EncounterModel __result)
    {
        if (__instance is ThingsJourney journey &&
            JourneyEncounterRouter.TrySelectEncounter(journey, roomType, out EncounterModel? selected) &&
            selected != null)
        {
            __result = selected;
            return false;
        }

        return true;
    }
}

[HarmonyPatch(typeof(ActModel), nameof(ActModel.MarkRoomVisited), [typeof(RoomType)])]
internal static class JourneyMarkRoomVisitedPatch
{
    private static bool Prefix(ActModel __instance, RoomType roomType)
    {
        if (__instance is ThingsJourney journey &&
            JourneyEncounterRouter.ShouldSkipCursorAdvance(journey, roomType))
        {
            return false;
        }

        return true;
    }
}

[HarmonyPatch(typeof(ActModel), nameof(ActModel.PullNextEvent), [typeof(RunState)])]
internal static class JourneyPullNextEventPatch
{
    private static bool Prefix(ActModel __instance, RunState runState, ref EventModel __result)
    {
        if (__instance is ThingsJourney journey &&
            JourneyEncounterRouter.TrySelectTrainEvent(journey, runState, out EventModel? selected) &&
            selected != null)
        {
            __result = selected;
            return false;
        }

        return true;
    }
}

[HarmonyPatch(typeof(NMapScreen), "RecalculateTravelability")]
internal static class JourneyMapTravelabilityPatch
{
    private static readonly AccessTools.FieldRef<NMapScreen, RunState?> RunStateRef =
        AccessTools.FieldRefAccess<NMapScreen, RunState?>("_runState");
    private static readonly AccessTools.FieldRef<NMapScreen, ActMap?> MapRef =
        AccessTools.FieldRefAccess<NMapScreen, ActMap?>("_map");
    private static readonly AccessTools.FieldRef<NMapScreen, Dictionary<MapCoord, NMapPoint>> PointDictRef =
        AccessTools.FieldRefAccess<NMapScreen, Dictionary<MapCoord, NMapPoint>>("_mapPointDictionary");
    private static readonly AccessTools.FieldRef<NMapScreen, NBossMapPoint?> BossNodeRef =
        AccessTools.FieldRefAccess<NMapScreen, NBossMapPoint?>("_bossPointNode");
    private static readonly AccessTools.FieldRef<NMapScreen, NBossMapPoint?> SecondBossNodeRef =
        AccessTools.FieldRefAccess<NMapScreen, NBossMapPoint?>("_secondBossPointNode");

    private static bool Prefix(NMapScreen __instance)
    {
        RunState? runState = RunStateRef(__instance);
        ActMap? map = MapRef(__instance);
        if (runState == null || map == null || !JourneyRailwayPlan.IsJourneyDualBossMap(runState, map))
            return true;

        IReadOnlyList<MapCoord> visited = runState.VisitedMapCoords;
        if (visited.Count == 0)
            return true;

        MapCoord lastCoord = visited[visited.Count - 1];
        int topRow = map.GetRowCount() - 1;
        bool onTopRow = lastCoord.row == topRow;
        bool onBoss = lastCoord == map.BossMapPoint.coord ||
                      (map.SecondBossMapPoint != null && lastCoord == map.SecondBossMapPoint.coord);

        // Earlier rows defer to vanilla MapTravel.GetTravelablePointsFrom (and Crossroad patches).
        if (!onTopRow && !onBoss)
            return true;

        Dictionary<MapCoord, NMapPoint> pointDict = PointDictRef(__instance);
        foreach (NMapPoint node in pointDict.Values)
            node.State = MapPointState.Untravelable;

        foreach (MapCoord visitedCoord in visited)
        {
            if (pointDict.TryGetValue(visitedCoord, out NMapPoint? visitedNode))
                visitedNode.State = MapPointState.Traveled;
        }

        if (onTopRow)
        {
            if (Hook.ShouldAllowFreeTravel(runState))
            {
                if (BossNodeRef(__instance) is { } bossNode)
                    bossNode.State = MapPointState.Travelable;
                if (SecondBossNodeRef(__instance) is { } secondBossNode)
                    secondBossNode.State = MapPointState.Travelable;
            }
            else if (pointDict.TryGetValue(lastCoord, out NMapPoint? currentNode))
            {
                foreach (MapPoint child in currentNode.Point.Children)
                {
                    if (pointDict.TryGetValue(child.coord, out NMapPoint? childNode))
                        childNode.State = MapPointState.Travelable;
                }
            }

            return false;
        }

        // On Boss #1 or Boss #2: A10 unlocks the other unvisited boss after Boss #1;
        // A0-A9 (or A10 after Boss #2) leaves neither boss travelable.
        if (JourneyRailwayPlan.IsDualBossA10Active(runState) &&
            JourneyRailwayPlan.GetBossesDefeatedInCurrentAct(runState) <= 1)
        {
            MapPoint? otherBoss = JourneyRailwayPlan.GetOtherBossPoint(map, lastCoord);
            if (otherBoss != null &&
                !visited.Contains(otherBoss.coord) &&
                pointDict.TryGetValue(otherBoss.coord, out NMapPoint? otherNode))
            {
                otherNode.State = MapPointState.Travelable;
            }
        }

        return false;
    }
}

/// <summary>
/// Preserves travelability along free same-row horizontal railway tracks when
/// <see cref="Hook.ShouldAllowFreeTravel"/> (e.g. Wing Boots / Flight) replaces
/// <c>currentPoint.Children</c> with <c>GetPointsInRow(row + 1)</c>, and defensively
/// guards against revisiting an already-visited same-row station.
/// </summary>
[HarmonyPatch(typeof(MapTravel), nameof(MapTravel.GetTravelablePointsFrom))]
internal static class JourneyHorizontalRailTravelPatch
{
    private static void Postfix(IRunState runState, MapPoint currentPoint, ref IEnumerable<MapPoint> __result)
    {
        if (runState == null ||
            currentPoint == null ||
            !JourneyRailwayPlan.IsJourneyDualBossMap(runState, runState.Map))
        {
            return;
        }

        JourneyRailwayPlan? plan = JourneyRailwayPlan.Resolve(runState, runState.Map);
        if (plan == null)
            return;

        IReadOnlyList<MapCoord>? visited = runState is RunState concrete ? concrete.VisitedMapCoords : null;

        // Keep MapTravel.GetTravelablePointsFrom consistent with JourneyMapTravelabilityPatch
        // when standing on either terminal Journey boss node (no static Boss <-> SecondBoss DAG edge).
        ActMap map = runState.Map;
        bool onBoss = currentPoint.coord == map.BossMapPoint.coord ||
                      (map.SecondBossMapPoint != null && currentPoint.coord == map.SecondBossMapPoint.coord);
        if (onBoss)
        {
            if (JourneyRailwayPlan.IsDualBossA10Active(runState) &&
                JourneyRailwayPlan.GetBossesDefeatedInCurrentAct(runState) <= 1 &&
                JourneyRailwayPlan.GetOtherBossPoint(map, currentPoint.coord) is { } otherBoss &&
                (visited == null || !visited.Contains(otherBoss.coord)))
            {
                __result = [otherBoss];
            }
            else
            {
                __result = [];
            }

            return;
        }

        if (Hook.ShouldAllowFreeTravel(runState))
        {
            List<MapPoint>? horizontalRailChildren = null;
            foreach (MapPoint child in currentPoint.Children)
            {
                if (child.coord.row != currentPoint.coord.row)
                    continue;
                if (!plan.IsRailEdge(currentPoint.coord, child.coord))
                    continue;
                if (visited != null && visited.Contains(child.coord))
                    continue;

                horizontalRailChildren ??= [];
                horizontalRailChildren.Add(child);
            }

            if (horizontalRailChildren != null)
            {
                __result = __result.Concat(horizontalRailChildren).Distinct();
            }
        }
        else if (visited != null && visited.Count > 0)
        {
            __result = __result.Where(p => p.coord.row != currentPoint.coord.row || !visited.Contains(p.coord));
        }
    }
}

[HarmonyPatch(typeof(NRewardsScreen), "OnProceedButtonPressed", [typeof(NButton)])]
internal static class JourneyRewardsProceedPatch
{
    private static readonly AccessTools.FieldRef<NRewardsScreen, IRunState?> RunStateRef =
        AccessTools.FieldRefAccess<NRewardsScreen, IRunState?>("_runState");
    private static readonly AccessTools.FieldRef<NRewardsScreen, bool> IsTerminalRef =
        AccessTools.FieldRefAccess<NRewardsScreen, bool>("_isTerminal");
    private static readonly AccessTools.FieldRef<NRewardsScreen, NProceedButton> ProceedButtonRef =
        AccessTools.FieldRefAccess<NRewardsScreen, NProceedButton>("_proceedButton");
    private static readonly AccessTools.FieldRef<NRewardsScreen, bool> DisableProceedForeverRef =
        AccessTools.FieldRefAccess<NRewardsScreen, bool>("_disableProceedForever");
    private static readonly AccessTools.FieldRef<NRewardsScreen, Control> WaitingOverlayRef =
        AccessTools.FieldRefAccess<NRewardsScreen, Control>("_waitingForOtherPlayersOverlay");

    private static bool Prefix(NRewardsScreen __instance)
    {
        if (RunManager.Instance.debugAfterCombatRewardsOverride != null || !IsTerminalRef(__instance))
            return true;

        IRunState? runState = RunStateRef(__instance);
        if (runState == null ||
            runState.CurrentRoom == null ||
            !JourneyRailwayPlan.IsJourneyDualBossMap(runState, runState.Map))
        {
            return true;
        }

        bool isBossOrVictory = runState.CurrentRoom.RoomType == RoomType.Boss ||
                               runState.CurrentRoom.IsVictoryRoom;
        if (!isBossOrVictory)
            return true;

        bool shouldProceedToSecondBoss = !runState.CurrentRoom.IsVictoryRoom &&
                                         JourneyRailwayPlan.IsDualBossA10Active(runState) &&
                                         JourneyRailwayPlan.GetBossesDefeatedInCurrentAct(runState) < 2;

        if (shouldProceedToSecondBoss)
        {
#if STS2_V113_1
            RunManager.Instance.ProceedFromTerminalRewardsScreen();
#else
            TaskHelper.RunSafely(RunManager.Instance.ProceedFromTerminalRewardsScreen());
#endif
        }
        else
        {
            ProceedButtonRef(__instance).Disable();
            DisableProceedForeverRef(__instance) = true;
            if (RunManager.Instance.ActChangeSynchronizer.IsWaitingForOtherPlayers())
            {
                WaitingOverlayRef(__instance).Visible = true;
            }
            RunManager.Instance.ActChangeSynchronizer.SetLocalPlayerReady();
        }

        return false;
    }
}

/// <summary>
/// Fixes <see cref="RunManager.WinTime"/> for dual side-by-side Journey bosses right after
/// vanilla's WinTime check inside <c>CombatManager.EndCombatInternal</c> and immediately before
/// <c>SaveManager.Instance.SaveRun(room)</c>.
/// </summary>
[HarmonyPatch(typeof(CombatRoom), nameof(CombatRoom.MarkPreFinished))]
internal static class JourneyBossWinTimePatch
{
    private static void Postfix(CombatRoom __instance)
    {
        if (__instance.RoomType != RoomType.Boss)
            return;

        RunManager? runManager = RunManager.Instance;
        RunState? runState = runManager?.DebugOnlyGetState();
        if (runManager == null || runState == null)
            return;

        // Only adjust during live combat victory, never when restoring a pre-finished save.
        if (!ReferenceEquals(runState.CurrentRoom, __instance))
            return;
        if (runState.CurrentActIndex != runState.Acts.Count - 1)
            return;
        if (!JourneyRailwayPlan.IsJourneyDualBossMap(runState, runState.Map))
            return;

        bool isFinalBoss = !JourneyRailwayPlan.IsDualBossA10Active(runState) ||
                           JourneyRailwayPlan.GetBossesDefeatedInCurrentAct(runState) >= 2;
        if (isFinalBoss)
        {
            runManager.WinTime = runManager.RunTime;
        }
        else if (runManager.WinTime > 0)
        {
            // A10 Boss #1 when SecondBossMapPoint (Rail Boss) was fought first:
            // vanilla prematurely stamped WinTime because CurrentMapCoord == SecondBossMapPoint.coord.
            runManager.WinTime = 0;
        }
    }
}

internal static class JourneyTopBarBossIconHelpers
{
    internal static readonly AccessTools.FieldRef<NTopBarBossIcon, IRunState?> RunStateRef =
        AccessTools.FieldRefAccess<NTopBarBossIcon, IRunState?>("_runState");
    internal static readonly AccessTools.FieldRef<NTopBarBossIcon, TextureRect?> BossIconRef =
        AccessTools.FieldRefAccess<NTopBarBossIcon, TextureRect?>("_bossIcon");
    internal static readonly AccessTools.FieldRef<NTopBarBossIcon, TextureRect?> BossIconOutlineRef =
        AccessTools.FieldRefAccess<NTopBarBossIcon, TextureRect?>("_bossIconOutline");
    internal static readonly AccessTools.FieldRef<NTopBarBossIcon, TextureRect?> SecondBossIconRef =
        AccessTools.FieldRefAccess<NTopBarBossIcon, TextureRect?>("_secondBossIcon");
    internal static readonly AccessTools.FieldRef<NTopBarBossIcon, TextureRect?> SecondBossIconOutlineRef =
        AccessTools.FieldRefAccess<NTopBarBossIcon, TextureRect?>("_secondBossIconOutline");
#if STS2_V113_1
    internal static readonly AccessTools.FieldRef<NTopBarBossIcon, List<IHoverTip>> HoverTipsRef =
        AccessTools.FieldRefAccess<NTopBarBossIcon, List<IHoverTip>>("_hoverTips");
#endif

    internal static bool IsInFirstBossA10(IRunState runState)
    {
        return runState.BaseRoom?.RoomType == RoomType.Boss &&
               JourneyRailwayPlan.IsDualBossA10Active(runState) &&
               JourneyRailwayPlan.GetBossesDefeatedInCurrentAct(runState) <= 1;
    }

    internal static EncounterModel GetRemainingBossInA10FirstFight(IRunState runState)
    {
        if (runState.Map.SecondBossMapPoint != null &&
            runState.CurrentMapCoord == runState.Map.SecondBossMapPoint.coord)
        {
            return runState.Act.BossEncounter;
        }

        return runState.Act.SecondBossEncounter ?? runState.Act.BossEncounter;
    }

    internal static HoverTip BuildSingleBossHoverTip(EncounterModel boss)
    {
        LocString title = new LocString("static_hover_tips", "BOSS.title");
        LocString description = new LocString("static_hover_tips", "BOSS.description");
        title.Add("BossName", boss.Title);
        description.Add("BossName", boss.Title);
        return new HoverTip(title, description);
    }

    internal static HoverTip BuildDualBossHoverTip(IRunState runState, EncounterModel corridorBoss, EncounterModel railBoss)
    {
        string prefix = JourneyRailwayPlan.IsDualBossA10Active(runState)
            ? "THINGS_JOURNEY.topbar_dual_boss_a10"
            : "THINGS_JOURNEY.topbar_dual_boss";

        LocString? title = LocString.GetIfExists("acts", prefix + ".title");
        LocString? description = LocString.GetIfExists("acts", prefix + ".description");
        if (title == null || description == null)
        {
            title = new LocString("static_hover_tips", "DOUBLE_BOSS.title");
            description = new LocString("static_hover_tips", "DOUBLE_BOSS.description");
        }

        PopulateDualBossVars(title, corridorBoss, railBoss);
        PopulateDualBossVars(description, corridorBoss, railBoss);
        return new HoverTip(title, description);
    }

    private static void PopulateDualBossVars(LocString loc, EncounterModel corridorBoss, EncounterModel railBoss)
    {
        loc.Add("BossName1", corridorBoss.Title);
        loc.Add("BossName2", railBoss.Title);
        loc.Add("CorridorBoss", corridorBoss.Title);
        loc.Add("RailBoss", railBoss.Title);
    }
}

[HarmonyPatch(typeof(NTopBarBossIcon), nameof(NTopBarBossIcon.RefreshBossIcon))]
internal static class JourneyTopBarRefreshBossIconPatch
{
    private static void Postfix(NTopBarBossIcon __instance)
    {
        IRunState? runState = JourneyTopBarBossIconHelpers.RunStateRef(__instance);
        if (runState == null || !JourneyRailwayPlan.IsJourneyDualBossMap(runState, runState.Map))
            return;

        TextureRect? bossIcon = JourneyTopBarBossIconHelpers.BossIconRef(__instance);
        TextureRect? bossIconOutline = JourneyTopBarBossIconHelpers.BossIconOutlineRef(__instance);
        TextureRect? secondBossIcon = JourneyTopBarBossIconHelpers.SecondBossIconRef(__instance);
        TextureRect? secondBossIconOutline = JourneyTopBarBossIconHelpers.SecondBossIconOutlineRef(__instance);
        if (bossIcon == null || bossIconOutline == null)
            return;

        EncounterModel corridorBoss = runState.Act.BossEncounter;
        EncounterModel? railBoss = runState.Act.SecondBossEncounter;
        bool inFirstBossA10 = JourneyTopBarBossIconHelpers.IsInFirstBossA10(runState);

        if (inFirstBossA10)
        {
            EncounterModel remainingBoss = JourneyTopBarBossIconHelpers.GetRemainingBossInA10FirstFight(runState);
            string? iconPath = ImageHelper.GetRoomIconPath(MapPointType.Boss, RoomType.Boss, remainingBoss.Id);
            string? outlinePath = ImageHelper.GetRoomIconOutlinePath(MapPointType.Boss, RoomType.Boss, remainingBoss.Id);
            if (!string.IsNullOrEmpty(iconPath))
                bossIcon.Texture = PreloadManager.Cache.GetTexture2D(iconPath);
            if (!string.IsNullOrEmpty(outlinePath))
                bossIconOutline.Texture = PreloadManager.Cache.GetTexture2D(outlinePath);
            secondBossIcon?.SetVisible(false);
            secondBossIconOutline?.SetVisible(false);
        }
        else if (railBoss != null)
        {
            secondBossIcon?.SetVisible(true);
            secondBossIconOutline?.SetVisible(true);
        }

#if STS2_V113_1
        List<IHoverTip> hoverTips = JourneyTopBarBossIconHelpers.HoverTipsRef(__instance);
        hoverTips.Clear();
        if (inFirstBossA10)
        {
            EncounterModel remainingBoss = JourneyTopBarBossIconHelpers.GetRemainingBossInA10FirstFight(runState);
            hoverTips.Add(JourneyTopBarBossIconHelpers.BuildSingleBossHoverTip(remainingBoss));
        }
        else if (railBoss != null)
        {
            hoverTips.Add(JourneyTopBarBossIconHelpers.BuildDualBossHoverTip(runState, corridorBoss, railBoss));
        }
        else
        {
            hoverTips.Add(JourneyTopBarBossIconHelpers.BuildSingleBossHoverTip(corridorBoss));
        }

        if (runState.GameMode == GameMode.Dread && runState.Dominion is { } dominion)
        {
            LocString dreadTitle = new LocString("ascension", "DREAD.title");
            EncounterModel dominionBoss = railBoss ?? corridorBoss;
            dreadTitle.Add("BossName", dominionBoss.Title);
            hoverTips.Add(new HoverTip(dreadTitle, dominion.Description));
            hoverTips.AddRange(dominion.ExtraHoverTips);
        }
#endif
    }
}

[HarmonyPatch(typeof(NTopBarBossIcon), "OnRoomEntered")]
internal static class JourneyTopBarRoomEnteredPatch
{
    private static void Postfix(NTopBarBossIcon __instance)
    {
        IRunState? runState = JourneyTopBarBossIconHelpers.RunStateRef(__instance);
        if (runState == null ||
            runState.CurrentRoom == null ||
            runState.BaseRoom == null ||
            !JourneyRailwayPlan.IsJourneyDualBossMap(runState, runState.Map))
        {
            return;
        }

        if (runState.CurrentRoom.IsVictoryRoom)
            return;

        bool shouldBeVisible;
        if (runState.BaseRoom.RoomType != RoomType.Boss)
        {
            shouldBeVisible = true;
        }
        else
        {
            shouldBeVisible = JourneyTopBarBossIconHelpers.IsInFirstBossA10(runState);
        }

        __instance.Visible = shouldBeVisible;
        __instance.FocusMode = shouldBeVisible ? Control.FocusModeEnum.All : Control.FocusModeEnum.None;
        if (shouldBeVisible)
        {
            __instance.RefreshBossIcon();
        }
#if STS2_V113_1
        NRun.Instance?.GlobalUi.TopBar.UpdateNavigation();
#endif
    }
}

#if !STS2_V113_1
[HarmonyPatch(typeof(NTopBarBossIcon), "OnFocus")]
internal static class JourneyTopBarBossIconFocusV111Patch
{
    private static bool Prefix(NTopBarBossIcon __instance)
    {
        IRunState? runState = JourneyTopBarBossIconHelpers.RunStateRef(__instance);
        TextureRect? bossIcon = JourneyTopBarBossIconHelpers.BossIconRef(__instance);
        if (runState == null || bossIcon == null || !JourneyRailwayPlan.IsJourneyDualBossMap(runState, runState.Map))
            return true;

        HoverTip tip;
        if (JourneyTopBarBossIconHelpers.IsInFirstBossA10(runState))
        {
            tip = JourneyTopBarBossIconHelpers.BuildSingleBossHoverTip(
                JourneyTopBarBossIconHelpers.GetRemainingBossInA10FirstFight(runState));
        }
        else if (runState.Act.SecondBossEncounter is { } railBoss)
        {
            tip = JourneyTopBarBossIconHelpers.BuildDualBossHoverTip(runState, runState.Act.BossEncounter, railBoss);
        }
        else
        {
            tip = JourneyTopBarBossIconHelpers.BuildSingleBossHoverTip(runState.Act.BossEncounter);
        }

        NHoverTipSet.CreateAndShow(__instance, tip)
            ?.SetGlobalPosition(bossIcon.GlobalPosition + new Vector2(0f, __instance.Size.Y + 20f));
        return false;
    }
}
#endif

[HarmonyPatch(typeof(Pantograph), nameof(Pantograph.AfterRoomEntered), [typeof(AbstractRoom)])]
internal static class JourneyPantographPreBossPatch
{
    private static void Postfix(Pantograph __instance)
    {
        if (__instance.Owner?.Creature.IsDead != false)
            return;

        IRunState runState = __instance.Owner.RunState;
        if (!JourneyRailwayPlan.IsJourneyDualBossMap(runState, runState.Map))
            return;

        MapPoint? currentPoint = runState.CurrentMapPoint;
        if (currentPoint == null)
            return;

        bool beforeRailBoss = runState.Map.SecondBossMapPoint?.parents.Contains(currentPoint) == true;
        bool beforeSecondBossA10 = JourneyTopBarBossIconHelpers.IsInFirstBossA10(runState);
        if (beforeRailBoss || beforeSecondBossA10)
        {
            __instance.Status = RelicStatus.Active;
        }
    }
}

/// <summary>
/// Prevents <see cref="WingedBoots"/> from consuming a charge when traveling across the
/// dynamic A10 dual-boss bridge between <c>BossMapPoint</c> and <c>SecondBossMapPoint</c>
/// (which intentionally have no static edge in the Journey DAG).
/// </summary>
[HarmonyPatch(typeof(WingedBoots), nameof(WingedBoots.AfterRoomEntered), [typeof(AbstractRoom)])]
internal static class JourneyWingedBootsDualBossPatch
{
    private static bool Prefix(WingedBoots __instance, ref System.Threading.Tasks.Task __result)
    {
        if (__instance.IsUsedUp || __instance.Owner?.RunState is not RunState runState)
            return true;
        if (runState.CurrentRoomCount > 1 || runState.VisitedMapCoords.Count <= 1)
            return true;
        if (!JourneyRailwayPlan.IsJourneyDualBossMap(runState, runState.Map) ||
            !JourneyRailwayPlan.IsDualBossA10Active(runState))
        {
            return true;
        }

        IReadOnlyList<MapCoord> visited = runState.VisitedMapCoords;
        MapCoord prevCoord = visited[visited.Count - 2];
        MapCoord currCoord = visited[visited.Count - 1];
        MapPoint? other = JourneyRailwayPlan.GetOtherBossPoint(runState.Map, prevCoord);
        if (other != null && other.coord == currCoord)
        {
            __result = System.Threading.Tasks.Task.CompletedTask;
            return false;
        }

        return true;
    }
}

#if STS2_V114_0
[HarmonyPatch(typeof(BathRobes), nameof(BathRobes.AfterRoomEntered), [typeof(AbstractRoom)])]
internal static class JourneyBathRobesPreBossPatch
{
    private static void Postfix(BathRobes __instance)
    {
        if (__instance.WasUsed || __instance.Owner?.Creature.IsDead != false)
            return;

        IRunState runState = __instance.Owner.RunState;
        if (!JourneyRailwayPlan.IsJourneyDualBossMap(runState, runState.Map))
            return;

        MapPoint? currentPoint = runState.CurrentMapPoint;
        if (currentPoint == null)
            return;

        bool beforeRailBoss = runState.Map.SecondBossMapPoint?.parents.Contains(currentPoint) == true;
        bool beforeSecondBossA10 = JourneyTopBarBossIconHelpers.IsInFirstBossA10(runState);
        if (beforeRailBoss || beforeSecondBossA10)
        {
            __instance.Status = RelicStatus.Active;
        }
    }
}
#endif
