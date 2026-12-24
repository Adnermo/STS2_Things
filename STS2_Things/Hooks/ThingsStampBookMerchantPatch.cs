using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Random;
using STS2_Things.Cards;
using STS2_Things.Relics;

namespace STS2_Things.Hooks;

internal static class ThingsStampBookMerchantHelpers
{
    internal static readonly MethodInfo? GetDefaultRelicEntriesMethod =
        AccessTools.Method(typeof(MerchantInventory), "GetDefaultRelicEntries", [typeof(Player)]);

    internal static readonly MethodInfo? PopulateRelicEntriesMethod =
        AccessTools.Method(typeof(MerchantInventory), "PopulateRelicEntries", Type.EmptyTypes);

    private static readonly MethodInfo? AddRelicEntryMethod =
        AccessTools.Method(typeof(MerchantInventory), "AddRelicEntry", [typeof(MerchantRelicEntry)]);

    private static readonly MethodInfo? RollRarityWithRngMethod =
        AccessTools.Method(typeof(RelicFactory), nameof(RelicFactory.RollRarity), [typeof(Rng)]);

    private static readonly MethodInfo? RollRarityWithPlayerMethod =
        AccessTools.Method(typeof(RelicFactory), nameof(RelicFactory.RollRarity), [typeof(Player)]);

    internal static readonly FieldInfo? MerchantEntryCostField =
        AccessTools.Field(typeof(MerchantEntry), "_cost");

    internal static readonly FieldInfo? RelicInventoryNodesField =
        AccessTools.Field(typeof(NRelicInventory), "_relicNodes");

    internal static RelicRarity RollShopRelicRarity(Player player)
    {
        if (RollRarityWithRngMethod != null)
            return (RelicRarity)RollRarityWithRngMethod.Invoke(null, [player.PlayerRng.Shops])!;

        if (RollRarityWithPlayerMethod != null)
            return (RelicRarity)RollRarityWithPlayerMethod.Invoke(null, [player])!;

        return RelicRarity.Common;
    }

    internal static List<MerchantRelicEntry> BuildRelicEntriesWithShopStamp(Player player)
    {
        RelicRarity firstRarity = RollShopRelicRarity(player);
        RelicRarity secondRarity = RollShopRelicRarity(player);
        RelicModel stampRelic = ModelDb.Relic<ThingsShopStamp>().ToMutable();

        return
        [
            new MerchantRelicEntry(firstRarity, player),
            new MerchantRelicEntry(secondRarity, player),
            new MerchantRelicEntry(stampRelic, player),
        ];
    }

    internal static bool TryAddRelicEntry(MerchantInventory inventory, MerchantRelicEntry entry)
    {
        if (AddRelicEntryMethod == null)
            return false;

        AddRelicEntryMethod.Invoke(inventory, [entry]);
        return true;
    }
}

/// <summary>
/// v0.115+ shop relic slot guarantee for <see cref="ThingsStampBookQuest"/>: when the player holds
/// an incomplete Stamp Book needing the Shop Stamp, slot 3 (Shop rarity slot) is generated directly
/// as <see cref="ThingsShopStamp"/> without pulling/wasting a real Shop relic from the grab bag.
/// </summary>
[HarmonyPatch]
internal static class ThingsStampBookV115RelicEntriesPatch
{
    [HarmonyPrepare]
    private static bool Prepare() =>
        ThingsStampBookMerchantHelpers.GetDefaultRelicEntriesMethod != null;

    [HarmonyTargetMethod]
    private static MethodBase TargetMethod() =>
        ThingsStampBookMerchantHelpers.GetDefaultRelicEntriesMethod!;

    [HarmonyPrefix]
    private static bool Prefix(Player player, ref List<MerchantRelicEntry> __result)
    {
        if (!ThingsStampBookQuest.NeedsShopStamp(player))
            return true;

        __result = ThingsStampBookMerchantHelpers.BuildRelicEntriesWithShopStamp(player);
        return false;
    }
}

/// <summary>
/// v0.111.1 shop relic slot guarantee for <see cref="ThingsStampBookQuest"/>: replaces slot 3
/// with <see cref="ThingsShopStamp"/> before pulling a vanilla Shop relic from the grab bag.
/// </summary>
[HarmonyPatch]
internal static class ThingsStampBookV111RelicEntriesPatch
{
    [HarmonyPrepare]
    private static bool Prepare() =>
        ThingsStampBookMerchantHelpers.PopulateRelicEntriesMethod != null;

    [HarmonyTargetMethod]
    private static MethodBase TargetMethod() =>
        ThingsStampBookMerchantHelpers.PopulateRelicEntriesMethod!;

    [HarmonyPrefix]
    private static bool Prefix(MerchantInventory __instance)
    {
        Player player = __instance.Player;
        if (!ThingsStampBookQuest.NeedsShopStamp(player))
            return true;

        List<MerchantRelicEntry> entries = ThingsStampBookMerchantHelpers.BuildRelicEntriesWithShopStamp(player);
        foreach (MerchantRelicEntry entry in entries)
        {
            if (!ThingsStampBookMerchantHelpers.TryAddRelicEntry(__instance, entry))
                return true;
        }

        return false;
    }
}

/// <summary>
/// Pins the base merchant cost of <see cref="ThingsShopStamp"/> to exact <see cref="ThingsShopStamp.ShopStampCost"/>
/// (150 Gold) without the +/-15% random shop relic variance while still allowing standard <c>ModifyMerchantPrice</c>
/// shop discounts (Membership Card, The Courier, etc.) to apply naturally.
/// </summary>
[HarmonyPatch(typeof(MerchantRelicEntry), nameof(MerchantRelicEntry.CalcCost))]
internal static class ThingsShopStampCalcCostPatch
{
    [HarmonyPrefix]
    private static bool Prefix(MerchantRelicEntry __instance)
    {
        if (__instance.Model is not ThingsShopStamp || ThingsStampBookMerchantHelpers.MerchantEntryCostField == null)
            return true;

        ThingsStampBookMerchantHelpers.MerchantEntryCostField.SetValue(__instance, ThingsShopStamp.ShopStampCost);
        return false;
    }
}

/// <summary>
/// Guards <see cref="NRelicInventory.AnimateRelic"/> against relics that are consumed and removed
/// immediately inside <see cref="RelicModel.AfterObtained"/> (such as <see cref="ThingsShopStamp"/>),
/// preventing <see cref="InvalidOperationException"/> in <c>NMerchantRelic.OnSuccessfulPurchase</c>.
/// </summary>
[HarmonyPatch(
    typeof(NRelicInventory),
    nameof(NRelicInventory.AnimateRelic),
    typeof(RelicModel),
    typeof(Vector2?),
    typeof(Vector2?))]
internal static class ThingsConsumedRelicAnimateGuardPatch
{
    [HarmonyPrefix]
    private static bool Prefix(NRelicInventory __instance, RelicModel? relic)
    {
        if (relic == null)
            return false;

        if (ThingsStampBookMerchantHelpers.RelicInventoryNodesField?.GetValue(__instance)
            is IEnumerable<NRelicInventoryHolder> holders)
        {
            if (!holders.Any(h => h?.Relic?.Model == relic))
                return false;
        }
        else if (relic is ThingsShopStamp)
        {
            return false;
        }

        return true;
    }
}
