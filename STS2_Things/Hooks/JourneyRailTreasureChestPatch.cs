using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.TreasureRooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Acts;
using STS2_Things.Map.Journey;
using STS2_Things.Visuals;

namespace STS2_Things.Hooks;

/// <summary>
/// Pure-presentation routing & lifecycle helpers for Act 3 Journey Coastal Railway Line's
/// exclusive treasure chest: 《海风黄铜行李箱》 (<see cref="NJourneyRailChestVisual"/>).
/// <list type="bullet">
///   <item>Applies strictly to Act 3 <see cref="ThingsJourney"/> nodes where
///     <see cref="JourneyRailwayPlan.IsRailStation"/> is true and <c>coord.row &gt;= plan.StartRow</c>
///     (covers both mid-act Treasure stations and Railway <c>?</c> rooms rolling <c>TreasureRoom</c>).</item>
///   <item>Corridor nodes and all non-Journey acts remain 100% untouched on vanilla chests.</item>
///   <item>Zero reward, relic, gold, RNG, save, or multiplayer synchronization changes.</item>
/// </list>
/// </summary>
public static class JourneyRailTreasureChestPatch
{
    [ThreadStatic]
    internal static string? SuppressedChestOpenSfx;

    /// <summary>
    /// Pure route-selection rule mirroring <see cref="JourneyCorridorRestSitePatch.ShouldUseCorridorRestSite(bool, int, int)"/>:
    /// only Journey Railway stations at or past <paramref name="railStartRow"/> mount the coastal steamer trunk.
    /// </summary>
    public static bool ShouldUseRailTreasureChest(bool isJourneyAct, bool isRailStation, int coordRow, int railStartRow) =>
        isJourneyAct && isRailStation && coordRow >= railStartRow;

    /// <summary>
    /// Resolves whether the given run state is currently inside a Journey Railway Line treasure room.
    /// Returns <see langword="false"/> when no active run, map, or coordinate exists so standalone callers
    /// safely fall back to the vanilla chest.
    /// </summary>
    public static bool ShouldUseRailTreasureChest(IRunState? state, ActModel? actOverride = null)
    {
        if (state == null || state.CurrentMapCoord is not { } coord || state.Map == null)
            return false;

        ActModel? act = actOverride ?? state.Act;
        if (act is not ThingsJourney)
            return false;

        JourneyRailwayPlan? plan = JourneyRailwayPlan.Resolve(state, state.Map);
        if (plan == null)
            return false;

        return ShouldUseRailTreasureChest(true, plan.IsRailStation(coord), coord.row, plan.StartRow);
    }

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
        IRunState? state = JourneyRailTreasureChestPatch.TryGetActiveRunState(__instance);
        Node2D? vanillaVisual = __instance.GetNodeOrNull<Node2D>("%ChestVisual");
        NJourneyRailChestVisual? existing = JourneyRailTreasureChestPatch.GetVisual(__instance);

        if (!JourneyRailTreasureChestPatch.ShouldUseRailTreasureChest(state, act))
        {
            existing?.QueueFree();
            if (vanillaVisual != null && GodotObject.IsInstanceValid(vanillaVisual))
                vanillaVisual.Visible = true;
            return;
        }

        if (vanillaVisual != null && GodotObject.IsInstanceValid(vanillaVisual))
            vanillaVisual.Visible = false;

        if (existing == null)
        {
            existing = new NJourneyRailChestVisual();
            // Insert right behind HotkeyIcon so controller prompt remains clearly readable above the trunk
            int insertIdx = vanillaVisual != null ? vanillaVisual.GetIndex() + 1 : 0;
            __instance.AddChild(existing);
            __instance.MoveChild(existing, insertIdx);
        }
        else
        {
            existing.ResetToClosed();
        }

        existing.ConfigureDeterminism(
            JourneyRailTreasureChestPatch.ComputeVisualHash(state),
            state?.ActFloor ?? 7,
            enableSfx: true);
    }
}

[HarmonyPatch(typeof(NTreasureButton), nameof(NTreasureButton.UpdateChestSkin))]
internal static class JourneyRailChestHoverPatch
{
    [HarmonyPostfix]
    private static void Postfix(NTreasureButton __instance, bool showOutline)
    {
        JourneyRailTreasureChestPatch.GetVisual(__instance)?.SetHovered(showOutline);
    }
}

[HarmonyPatch(typeof(NTreasureButton), nameof(NTreasureButton.AnimOut))]
internal static class JourneyRailChestAnimOutPatch
{
    [HarmonyPostfix]
    private static void Postfix(NTreasureButton __instance)
    {
        NJourneyRailChestVisual? visual = JourneyRailTreasureChestPatch.GetVisual(__instance);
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
        JourneyRailTreasureChestPatch.GetVisual(__instance)?.SetDimmed(false);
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
        NJourneyRailChestVisual? visual = JourneyRailTreasureChestPatch.GetVisual(button);
        if (visual == null)
            return;

        visual.PlayOpenSequence(playSfx: true);
        // OpenChest() runs synchronously through SfxCmd.Play(_runState.Act.ChestOpenSfx) before its first await.
        // Suppress only that single Glory metallic-vault groan so our bespoke steamer-trunk latch/steam/chime plays cleanly.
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
