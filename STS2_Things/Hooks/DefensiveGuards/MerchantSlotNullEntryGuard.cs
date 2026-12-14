using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using STS2_Things.Config;

namespace STS2_Things.Hooks.DefensiveGuards;

/// <summary>
/// Defensive guard for <see cref="NMerchantInventory"/> when third-party content-filter mods
/// (e.g. Sts2CardGuard) reduce a merchant's potion/relic/card stock below the scene's fixed slot count
/// (such as 0, 1, or 2 potions instead of 3).
///
/// On v0.114+/v0.115+, <see cref="NMerchantInventory.Initialize"/> only calls <c>FillSlot</c> for
/// entries that exist and leaves remaining <see cref="NMerchantSlot"/> children with <c>Entry == null</c>
/// and local <c>Visible == true</c>. Immediately afterward, <c>UpdateNavigation()</c> calls
/// <c>GetWrappedStockedSlotInRow</c> and <c>GetClosestStockedSlot</c>, both of which dereference
/// <c>slot.Entry.IsStocked</c> without null checks and throw <see cref="NullReferenceException"/>,
/// aborting <c>NStandardMerchantRoom._Ready()</c>.
///
/// This guard:
/// 1. Hides unfilled <see cref="NMerchantSlot"/> children (<c>Entry == null</c>) before navigation updates;
/// 2. Strips null-<c>Entry</c> slots from <see cref="NMerchantInventory.GetAllSlots"/> when present
///    (zero allocations in normal full-stock shops);
/// 3. Null-safely guards <c>GetWrappedStockedSlotInRow</c> and <c>GetClosestStockedSlot</c> when
///    present on the running game version (discovered via reflection with zero <c>#if</c>).
/// </summary>
internal static class MerchantSlotNullEntryGuard
{
    private static bool IsActive => ThingsModConfig.IsEnabled(ThingsModConfig.FeatureDefensiveEngineGuardsEnabled);

    private static readonly FieldInfo?[] SlotContainerFields =
    [
        AccessTools.Field(typeof(NMerchantInventory), "_potionContainer"),
        AccessTools.Field(typeof(NMerchantInventory), "_relicContainer"),
        AccessTools.Field(typeof(NMerchantInventory), "_characterCardContainer"),
        AccessTools.Field(typeof(NMerchantInventory), "_colorlessCardContainer"),
        AccessTools.Field(typeof(NMerchantInventory), "_blitzContainer"),
    ];

    internal static int HideUnfilledSlots(NMerchantInventory? inventory)
    {
        if (inventory == null || !GodotObject.IsInstanceValid(inventory) || inventory.Inventory == null)
            return 0;

        int hiddenCount = 0;
        foreach (FieldInfo? field in SlotContainerFields)
        {
            if (field?.GetValue(inventory) is not Control container || !GodotObject.IsInstanceValid(container))
                continue;

            int childCount = container.GetChildCount();
            for (int i = 0; i < childCount; i++)
            {
                if (container.GetChild(i) is NMerchantSlot slot
                    && GodotObject.IsInstanceValid(slot)
                    && slot.Entry == null
                    && slot.Visible)
                {
                    slot.Visible = false;
                    hiddenCount++;
                }
            }
        }

        return hiddenCount;
    }

    internal static IEnumerable<NMerchantSlot> FilterNullEntrySlots(IEnumerable<NMerchantSlot> slots)
    {
        if (slots is IList<NMerchantSlot> list)
        {
            bool hasNullEntry = false;
            for (int i = 0; i < list.Count; i++)
            {
                NMerchantSlot? slot = list[i];
                if (slot == null || slot.Entry == null)
                {
                    hasNullEntry = true;
                    break;
                }
            }

            if (!hasNullEntry)
                return slots;

            List<NMerchantSlot> filtered = new(list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                NMerchantSlot? slot = list[i];
                if (slot != null && slot.Entry != null)
                    filtered.Add(slot);
            }

            return filtered;
        }

        List<NMerchantSlot> materialized = slots.ToList();
        if (materialized.All(static s => s != null && s.Entry != null))
            return materialized;

        return materialized.Where(static s => s != null && s.Entry != null).ToList();
    }

    internal static bool HasNullOrUnfilledSlot(List<NMerchantSlot>? row)
    {
        if (row == null)
            return true;

        for (int i = 0; i < row.Count; i++)
        {
            NMerchantSlot? slot = row[i];
            if (slot == null || slot.Entry == null)
                return true;
        }

        return false;
    }

    internal static NMerchantSlot? SafeGetWrappedStockedSlotInRow(List<NMerchantSlot> row, int idx, int dir)
    {
        if (row.Count == 0)
            return null;

        int clampedIdx = Math.Clamp(idx, 0, row.Count - 1);
        for (int i = 1; i < row.Count; i++)
        {
            NMerchantSlot? candidate = row[Mathf.PosMod(clampedIdx + dir * i, row.Count)];
            if (candidate?.Entry?.IsStocked == true)
                return candidate;
        }

        return row[clampedIdx];
    }

    internal static Control? SafeGetClosestStockedSlot(int idx, List<NMerchantSlot> row)
    {
        if (row.Count == 0)
            return null;

        int clampedIdx = Math.Clamp(idx, 0, row.Count - 1);
        NMerchantSlot? current = row[clampedIdx];
        if (current?.Entry?.IsStocked == true)
            return current;

        int left = clampedIdx - 1;
        int right = clampedIdx + 1;
        while (left >= 0 || right < row.Count)
        {
            if (left >= 0)
            {
                if (row[left]?.Entry?.IsStocked == true)
                    return row[left];
                left--;
            }

            if (right < row.Count)
            {
                if (row[right]?.Entry?.IsStocked == true)
                    return row[right];
                right++;
            }
        }

        return null;
    }

    [HarmonyPatch(typeof(NMerchantInventory), "UpdateNavigation")]
    private static class UpdateNavigationHideUnfilledSlotsPatch
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static void Prefix(NMerchantInventory __instance)
        {
            if (!IsActive)
                return;

            HideUnfilledSlots(__instance);
        }
    }

    [HarmonyPatch(typeof(NMerchantInventory), nameof(NMerchantInventory.GetAllSlots))]
    private static class GetAllSlotsFilterUnfilledPatch
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(NMerchantInventory __instance, ref IEnumerable<NMerchantSlot> __result)
        {
            if (!IsActive || __instance == null || __instance.Inventory == null || __result == null)
                return;

            __result = FilterNullEntrySlots(__result);
        }
    }

    [HarmonyPatch]
    private static class GetWrappedStockedSlotInRowGuardPatch
    {
        private static MethodBase? ResolveTarget() =>
            AccessTools.Method(
                typeof(NMerchantInventory),
                "GetWrappedStockedSlotInRow",
                [typeof(List<NMerchantSlot>), typeof(int), typeof(int)]);

        internal static bool Prepare() => ResolveTarget() != null;

        private static MethodBase TargetMethod() => ResolveTarget()!;

        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(List<NMerchantSlot>? row, int idx, int dir, ref NMerchantSlot? __result)
        {
            if (!IsActive || (row != null && row.Count > 0 && !HasNullOrUnfilledSlot(row)))
                return true;

            __result = row != null ? SafeGetWrappedStockedSlotInRow(row, idx, dir) : null;
            return false;
        }
    }

    [HarmonyPatch]
    private static class GetClosestStockedSlotGuardPatch
    {
        private static MethodBase? ResolveTarget() =>
            AccessTools.Method(
                typeof(NMerchantInventory),
                "GetClosestStockedSlot",
                [typeof(int), typeof(List<NMerchantSlot>)]);

        internal static bool Prepare() => ResolveTarget() != null;

        private static MethodBase TargetMethod() => ResolveTarget()!;

        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(int idx, List<NMerchantSlot>? row, ref Control? __result)
        {
            if (!IsActive || (row != null && row.Count > 0 && !HasNullOrUnfilledSlot(row)))
                return true;

            __result = row != null ? SafeGetClosestStockedSlot(idx, row) : null;
            return false;
        }
    }
}
