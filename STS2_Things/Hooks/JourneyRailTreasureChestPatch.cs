using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.TreasureRooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Acts;
using STS2_Things.Map.Journey;
using STS2_Things.Visuals;

namespace STS2_Things.Hooks;

public enum JourneyTreasureChestTheme
{
    None = 0,
    Railway = 1,
    Corridor = 2,
}

/// <summary>
/// Pure-presentation dual-route routing &amp; lifecycle helpers for Act 3 <see cref="ThingsJourney"/>
/// exclusive treasure chests:
/// <list type="bullet">
///   <item>Coastal Railway Line (<see cref="JourneyRailwayPlan.IsRailStation"/> with <c>coord.row &gt;= plan.StartRow</c>)
///     mounts 《海风黄铜行李箱》 (<see cref="NJourneyRailChestVisual"/>).</item>
///   <item>Corridor Line (all other Act 3 <see cref="ThingsJourney"/> nodes, including early pre-split rows and
///     fallback when no railway plan is present) mounts 《馆藏星盘画匣》 (<see cref="NJourneyCorridorChestVisual"/>).</item>
///   <item>All non-Journey acts (and standalone calls with no active run state) remain 100% untouched on vanilla chests.</item>
///   <item>Zero reward, relic, gold, RNG, save, or multiplayer synchronization changes.</item>
/// </list>
/// </summary>
public static class JourneyRailTreasureChestPatch
{
    [ThreadStatic]
    internal static string? SuppressedChestOpenSfx;

    /// <summary>
    /// Pure dual-route selection rule mirroring <see cref="JourneyCorridorRestSitePatch.ShouldUseCorridorRestSite(bool, int, int)"/>:
    /// non-Journey acts return <see cref="JourneyTreasureChestTheme.None"/>;
    /// Journey Railway stations at or past <paramref name="railStartRow"/> return <see cref="JourneyTreasureChestTheme.Railway"/>;
    /// all other Journey nodes return <see cref="JourneyTreasureChestTheme.Corridor"/>.
    /// </summary>
    public static JourneyTreasureChestTheme ResolveChestTheme(bool isJourneyAct, bool isRailStation, int coordRow, int railStartRow)
    {
        if (!isJourneyAct)
            return JourneyTreasureChestTheme.None;

        return (isRailStation && coordRow >= railStartRow)
            ? JourneyTreasureChestTheme.Railway
            : JourneyTreasureChestTheme.Corridor;
    }

    /// <summary>
    /// Resolves which Journey route chest theme should mount for the given run state.
    /// Returns <see cref="JourneyTreasureChestTheme.None"/> when no active run, map, or coordinate exists
    /// so standalone callers safely keep the vanilla chest.
    /// </summary>
    public static JourneyTreasureChestTheme ResolveChestTheme(IRunState? state, ActModel? actOverride = null)
    {
        if (state == null || state.CurrentMapCoord is not { } coord || state.Map == null)
            return JourneyTreasureChestTheme.None;

        ActModel? act = actOverride ?? state.Act;
        if (act is not ThingsJourney)
            return JourneyTreasureChestTheme.None;

        JourneyRailwayPlan? plan = JourneyRailwayPlan.Resolve(state, state.Map);
        if (plan == null)
            return JourneyTreasureChestTheme.Corridor;

        return ResolveChestTheme(true, plan.IsRailStation(coord), coord.row, plan.StartRow);
    }

    /// <summary>
    /// Pure route-selection rule: only Journey Railway stations at or past <paramref name="railStartRow"/>
    /// mount the coastal steamer trunk.
    /// </summary>
    public static bool ShouldUseRailTreasureChest(bool isJourneyAct, bool isRailStation, int coordRow, int railStartRow) =>
        ResolveChestTheme(isJourneyAct, isRailStation, coordRow, railStartRow) == JourneyTreasureChestTheme.Railway;

    /// <summary>
    /// Resolves whether the given run state is currently inside a Journey Railway Line treasure room.
    /// </summary>
    public static bool ShouldUseRailTreasureChest(IRunState? state, ActModel? actOverride = null) =>
        ResolveChestTheme(state, actOverride) == JourneyTreasureChestTheme.Railway;

    /// <summary>
    /// Pure route-selection rule: Journey Corridor nodes (and pre-split rows below <paramref name="railStartRow"/>)
    /// mount the square reliquary astrolabe coffer.
    /// </summary>
    public static bool ShouldUseCorridorTreasureChest(bool isJourneyAct, bool isRailStation, int coordRow, int railStartRow) =>
        ResolveChestTheme(isJourneyAct, isRailStation, coordRow, railStartRow) == JourneyTreasureChestTheme.Corridor;

    /// <summary>
    /// Resolves whether the given run state is currently inside a Journey Corridor Line treasure room.
    /// </summary>
    public static bool ShouldUseCorridorTreasureChest(IRunState? state, ActModel? actOverride = null) =>
        ResolveChestTheme(state, actOverride) == JourneyTreasureChestTheme.Corridor;

    public static ulong ComputeVisualHash(IRunState? state)
    {
        if (state == null)
            return 0x5A17C0A5UL;
        return ((ulong)(uint)state.Rng.Seed * 0x9E3779B97F4A7C15UL)
            ^ ((ulong)state.TotalFloor * 2654435761UL)
            ^ ((ulong)state.ActFloor * 2246822519UL);
    }

    public static NJourneyRailChestVisual? GetVisual(NTreasureButton? button)
    {
        if (button == null || !GodotObject.IsInstanceValid(button))
            return null;
        return button.GetNodeOrNull<NJourneyRailChestVisual>(NJourneyRailChestVisual.NodeName);
    }

    public static NJourneyCorridorChestVisual? GetCorridorVisual(NTreasureButton? button)
    {
        if (button == null || !GodotObject.IsInstanceValid(button))
            return null;
        return button.GetNodeOrNull<NJourneyCorridorChestVisual>(NJourneyCorridorChestVisual.NodeName);
    }

    public static IJourneyTreasureChestVisual? GetAnyVisual(NTreasureButton? button)
    {
        if (button == null || !GodotObject.IsInstanceValid(button))
            return null;

        NJourneyRailChestVisual? rail = button.GetNodeOrNull<NJourneyRailChestVisual>(NJourneyRailChestVisual.NodeName);
        if (rail != null && GodotObject.IsInstanceValid(rail))
            return rail;

        NJourneyCorridorChestVisual? corridor = button.GetNodeOrNull<NJourneyCorridorChestVisual>(NJourneyCorridorChestVisual.NodeName);
        if (corridor != null && GodotObject.IsInstanceValid(corridor))
            return corridor;

        return null;
    }

    internal static IRunState? TryGetActiveRunState(Node? node)
    {
        if (node != null && GodotObject.IsInstanceValid(node))
        {
            Node? parent = node.GetParent();
            if (parent is NTreasureRoom room)
            {
                IRunState? fieldState = AccessTools.FieldRefAccess<NTreasureRoom, IRunState?>(room, "_runState");
                if (fieldState != null)
                    return fieldState;
            }
        }

        try
        {
            return RunManager.Instance?.DebugOnlyGetState();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
        catch (NullReferenceException)
        {
            return null;
        }
    }
}

[HarmonyPatch(typeof(NTreasureButton), nameof(NTreasureButton.Setup))]
internal static class JourneyRailChestSetupPatch
{
    [HarmonyPostfix]
    private static void Postfix(NTreasureButton __instance, ActModel act)
    {
        try
        {
            IRunState? state = JourneyRailTreasureChestPatch.TryGetActiveRunState(__instance);
            Node2D? vanillaVisual = __instance.GetNodeOrNull<Node2D>("%ChestVisual");
            NJourneyRailChestVisual? existingRail = JourneyRailTreasureChestPatch.GetVisual(__instance);
            NJourneyCorridorChestVisual? existingCorridor = JourneyRailTreasureChestPatch.GetCorridorVisual(__instance);

            JourneyTreasureChestTheme theme = JourneyRailTreasureChestPatch.ResolveChestTheme(state, act);
            if (theme == JourneyTreasureChestTheme.None)
            {
                existingRail?.QueueFree();
                existingCorridor?.QueueFree();
                if (vanillaVisual != null && GodotObject.IsInstanceValid(vanillaVisual))
                    vanillaVisual.Visible = true;
                return;
            }

            if (vanillaVisual != null && GodotObject.IsInstanceValid(vanillaVisual))
                vanillaVisual.Visible = false;

            int insertIdx = vanillaVisual != null ? vanillaVisual.GetIndex() + 1 : 0;
            IJourneyTreasureChestVisual activeVisual;

            if (theme == JourneyTreasureChestTheme.Railway)
            {
                existingCorridor?.QueueFree();
                if (existingRail == null)
                {
                    existingRail = new NJourneyRailChestVisual();
                    // Insert right behind HotkeyIcon so controller prompt remains clearly readable above the trunk
                    __instance.AddChild(existingRail);
                    __instance.MoveChild(existingRail, insertIdx);
                }
                else
                {
                    existingRail.ResetToClosed();
                }
                activeVisual = existingRail;
            }
            else
            {
                existingRail?.QueueFree();
                if (existingCorridor == null)
                {
                    existingCorridor = new NJourneyCorridorChestVisual();
                    // Insert right behind HotkeyIcon so controller prompt remains clearly readable above the coffer
                    __instance.AddChild(existingCorridor);
                    __instance.MoveChild(existingCorridor, insertIdx);
                }
                else
                {
                    existingCorridor.ResetToClosed();
                }
                activeVisual = existingCorridor;
            }

            activeVisual.ConfigureDeterminism(
                JourneyRailTreasureChestPatch.ComputeVisualHash(state),
                state?.ActFloor ?? 7,
                enableSfx: true);
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things: Journey treasure chest presentation setup failed: {ex.GetType().Name}: {ex.Message}");
        }
    }
}

[HarmonyPatch(typeof(NTreasureButton), nameof(NTreasureButton.UpdateChestSkin))]
internal static class JourneyRailChestHoverPatch
{
    [HarmonyPostfix]
    private static void Postfix(NTreasureButton __instance, bool showOutline)
    {
        JourneyRailTreasureChestPatch.GetAnyVisual(__instance)?.SetHovered(showOutline);
    }
}

[HarmonyPatch(typeof(NTreasureButton), nameof(NTreasureButton.AnimOut))]
internal static class JourneyRailChestAnimOutPatch
{
    [HarmonyPostfix]
    private static void Postfix(NTreasureButton __instance)
    {
        IJourneyTreasureChestVisual? visual = JourneyRailTreasureChestPatch.GetAnyVisual(__instance);
        if (visual == null)
            return;

        // Defensive fallback if AnimOut is triggered directly without OnChestButtonReleased
        if (!visual.IsOpened)
            visual.PlayOpenSequence(playSfx: true);

        visual.SetDimmed(true);
    }
}

[HarmonyPatch(typeof(NTreasureButton), nameof(NTreasureButton.AnimIn))]
internal static class JourneyRailChestAnimInPatch
{
    [HarmonyPostfix]
    private static void Postfix(NTreasureButton __instance)
    {
        JourneyRailTreasureChestPatch.GetAnyVisual(__instance)?.SetDimmed(false);
    }
}

[HarmonyPatch(typeof(NTreasureRoom), "OnChestButtonReleased")]
internal static class JourneyRailChestReleasePatch
{
    [HarmonyPrefix]
    private static void Prefix(NTreasureRoom __instance, out bool __state)
    {
        __state = false;
        NTreasureButton? button = __instance.GetNodeOrNull<NTreasureButton>("%Chest");
        IJourneyTreasureChestVisual? visual = JourneyRailTreasureChestPatch.GetAnyVisual(button);
        if (visual == null)
            return;

        visual.PlayOpenSequence(playSfx: true);
        // OpenChest() runs synchronously through SfxCmd.Play(_runState.Act.ChestOpenSfx) before its first await.
        // Suppress only that single Glory metallic-vault groan so our bespoke Railway/Corridor open SFX plays cleanly.
        IRunState? state = AccessTools.FieldRefAccess<NTreasureRoom, IRunState?>(__instance, "_runState");
        JourneyRailTreasureChestPatch.SuppressedChestOpenSfx = state?.Act?.ChestOpenSfx;
        __state = JourneyRailTreasureChestPatch.SuppressedChestOpenSfx != null;
    }

    [HarmonyFinalizer]
    private static void Finalizer(bool __state)
    {
        if (__state)
            JourneyRailTreasureChestPatch.SuppressedChestOpenSfx = null;
    }
}

[HarmonyPatch(typeof(SfxCmd), nameof(SfxCmd.Play), typeof(string), typeof(float))]
internal static class JourneyRailChestSfxSuppressPatch
{
    [HarmonyPrefix]
    private static bool Prefix(string sfx)
    {
        string? suppressed = JourneyRailTreasureChestPatch.SuppressedChestOpenSfx;
        if (suppressed == null)
            return true;

        if (string.Equals(sfx, suppressed, StringComparison.Ordinal))
        {
            JourneyRailTreasureChestPatch.SuppressedChestOpenSfx = null;
            return false;
        }

        return true;
    }
}
