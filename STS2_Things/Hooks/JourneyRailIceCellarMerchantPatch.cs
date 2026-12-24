using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Acts;
using STS2_Things.Audio;
using STS2_Things.Map.Journey;
using STS2_Things.Visuals;

namespace STS2_Things.Hooks;

public enum JourneyMerchantShopSkin
{
    Vanilla = 0,
    RailwayIceCellar = 1,
    CorridorSkybridge = 2,
}

/// <summary>
/// Pure-presentation skin routing &amp; lifecycle controller for Act 3 Journey Railway Line's
/// exclusive Ice-Carriage / Ice-Cellar merchant shop skin:
/// <list type="bullet">
///   <item>Applies strictly to Act 3 <see cref="ThingsJourney"/> Railway stations where
///     <see cref="JourneyRailwayPlan.IsRailStation"/> is true and <c>coord.row &gt;= plan.StartRow</c>.</item>
///   <item>Merchant room background displays the Refrigerated Railway Ice-Carriage interior
///     (<see cref="NJourneyRailIceCellarRoomVisual"/>); opening the inventory reveals the subterranean
///     Ice Cellar hold backdrop + Frost-Wool Ice-Cellar Shop Rug (<see cref="NJourneyRailIceCellarShopVisual"/>).</item>
///   <item>Strictly zero modifications to <c>%MerchantButton</c>, <c>%MerchantVisual</c> Spine,
///     <c>NMerchantHand</c>, or <c>NMerchantCharacter</c> so third-party merchant skin mods remain 100% compatible.</item>
///   <item>Zero price, stock, RNG, save, or multiplayer synchronization changes.</item>
/// </list>
/// </summary>
public static class JourneyRailIceCellarMerchantPatch
{
    public static readonly string[] PreloadAssetPaths =
    [
        NJourneyRailIceCellarRoomVisual.BgTexturePath,
        NJourneyRailIceCellarShopVisual.ShopRugPath,
        .. NJourneyRailFrozenSlotVisual.AllVeilTexturePaths,
        .. NJourneyRailIceCellarRoomVisual.WindowSnowTexturePaths,
        NJourneyRailIceCellarRoomVisual.BgShaderPath,
        NJourneyRailIceCellarRoomVisual.WindowSnowShaderPath,
        NJourneyRailIceCellarShopVisual.RugShaderPath,
        .. ThingsSfx.JourneyRailIceCellarSfxAssetPaths,
    ];

    public static readonly string[] CorridorPreloadAssetPaths =
    [
        NJourneyCorridorShopRoomVisual.BgTexturePath,
        NJourneyCorridorShopRoomVisual.SkyMaskTexturePath,
        NJourneyCorridorShopRoomVisual.CloudTileTexturePath,
        NJourneyCorridorShopVisual.ShopRugPath,
        NJourneyCorridorShopRoomVisual.BgShaderPath,
        NJourneyCorridorShopRoomVisual.SkyShaderPath,
        NJourneyCorridorShopVisual.RugShaderPath,
        .. ThingsSfx.JourneyCorridorShopSfxAssetPaths,
    ];

    public static readonly string[] AllPreloadAssetPaths =
    [
        .. PreloadAssetPaths,
        .. CorridorPreloadAssetPaths,
    ];

    /// <summary>
    /// Dual-route merchant shop skin selector mirroring
    /// <see cref="JourneyRailTreasureChestPatch.ResolveChestTheme(bool, bool, int, int)"/> and
    /// <see cref="JourneyCorridorRestSitePatch.ShouldUseCorridorRestSite(bool, int, int)"/>:
    /// non-Journey acts stay <see cref="JourneyMerchantShopSkin.Vanilla"/>; Journey Railway stations
    /// at or past <paramref name="railStartRow"/> mount <see cref="JourneyMerchantShopSkin.RailwayIceCellar"/>;
    /// all other Journey nodes mount <see cref="JourneyMerchantShopSkin.CorridorSkybridge"/>.
    /// </summary>
    public static JourneyMerchantShopSkin ResolveMerchantSkin(bool isJourneyAct, bool isRailStation, int coordRow, int railStartRow)
    {
        if (!isJourneyAct)
            return JourneyMerchantShopSkin.Vanilla;

        return (isRailStation && coordRow >= railStartRow)
            ? JourneyMerchantShopSkin.RailwayIceCellar
            : JourneyMerchantShopSkin.CorridorSkybridge;
    }

    /// <summary>
    /// Resolves which Act 3 Journey dual-route merchant shop skin applies to the active run state.
    /// Returns <see cref="JourneyMerchantShopSkin.Vanilla"/> when no active run, map, or coordinate exists
    /// or outside <see cref="ThingsJourney"/>.
    /// </summary>
    public static JourneyMerchantShopSkin ResolveMerchantSkin(IRunState? state)
    {
        if (state == null || state.CurrentMapCoord is not { } coord || state.Map == null)
            return JourneyMerchantShopSkin.Vanilla;

        if (state.Act is not ThingsJourney)
            return JourneyMerchantShopSkin.Vanilla;

        JourneyRailwayPlan? plan = JourneyRailwayPlan.Resolve(state, state.Map);
        if (plan == null)
            return JourneyMerchantShopSkin.CorridorSkybridge;

        return ResolveMerchantSkin(true, plan.IsRailStation(coord), coord.row, plan.StartRow);
    }

    public static bool ShouldUseRailIceCellarSkin(bool isJourneyAct, bool isRailStation, int coordRow, int railStartRow) =>
        ResolveMerchantSkin(isJourneyAct, isRailStation, coordRow, railStartRow) == JourneyMerchantShopSkin.RailwayIceCellar;

    public static bool ShouldUseRailIceCellarSkin(IRunState? state) =>
        ResolveMerchantSkin(state) == JourneyMerchantShopSkin.RailwayIceCellar;

    public static bool ShouldUseCorridorSkybridgeSkin(bool isJourneyAct, bool isRailStation, int coordRow, int railStartRow) =>
        ResolveMerchantSkin(isJourneyAct, isRailStation, coordRow, railStartRow) == JourneyMerchantShopSkin.CorridorSkybridge;

    public static bool ShouldUseCorridorSkybridgeSkin(IRunState? state) =>
        ResolveMerchantSkin(state) == JourneyMerchantShopSkin.CorridorSkybridge;

    public static NJourneyRailIceCellarShopVisual? GetShopVisual(NMerchantInventory? inventory)
    {
        if (inventory == null || !GodotObject.IsInstanceValid(inventory))
            return null;
        return inventory.GetNodeOrNull<NJourneyRailIceCellarShopVisual>(NJourneyRailIceCellarShopVisual.NodeName);
    }

    public static NJourneyCorridorShopVisual? GetCorridorShopVisual(NMerchantInventory? inventory)
    {
        if (inventory == null || !GodotObject.IsInstanceValid(inventory))
            return null;
        return inventory.GetNodeOrNull<NJourneyCorridorShopVisual>(NJourneyCorridorShopVisual.NodeName);
    }

    internal static IRunState? TryGetActiveRunState(NMerchantRoom? room)
    {
        if (room != null && GodotObject.IsInstanceValid(room))
        {
            try
            {
                List<Player>? players = AccessTools.FieldRefAccess<NMerchantRoom, List<Player>>(room, "_players");
                IRunState? fromPlayer = players?.FirstOrDefault()?.RunState;
                if (fromPlayer != null)
                    return fromPlayer;
            }
            catch (Exception)
            {
                // Fall back to RunManager below if field access ever differs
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

    internal static void ApplyIceCellarSkinIfEligible(NMerchantRoom room)
    {
        IRunState? state = TryGetActiveRunState(room);
        JourneyMerchantShopSkin skin = ResolveMerchantSkin(state);
        if (skin == JourneyMerchantShopSkin.Vanilla)
            return;

        Control? sceneContainer = room.GetNodeOrNull<Control>("SceneContainer");
        Control? bgContainer = sceneContainer?.GetNodeOrNull<Control>("BgContainer");
        if (sceneContainer == null || bgContainer == null)
            return;

        ulong visualHash = JourneyRailTreasureChestPatch.ComputeVisualHash(state);

        // 1. Non-destructively hide vanilla warm tent Spine & fire/candle nodes inside BgContainer
        foreach (Node child in bgContainer.GetChildren())
        {
            if (child.Name == NJourneyRailIceCellarRoomVisual.NodeName
                || child.Name == NJourneyCorridorShopRoomVisual.NodeName)
                continue;
            if (child is CanvasItem ci)
                ci.Visible = false;
        }

        // Non-destructively hide vanilla warm red/purple ambient glows & orange dust inside SceneContainer
        // (never touching %CharacterContainer, %MerchantButton, %MerchantVisual, or %ProceedButton!)
        foreach (string vanillaAmbientName in new[] { "light_small5", "light_small6", "stars" })
        {
            if (sceneContainer.GetNodeOrNull<CanvasItem>(vanillaAmbientName) is { } ambient)
                ambient.Visible = false;
        }

        NMerchantInventory? inventory = room.Inventory ?? room.GetNodeOrNull<NMerchantInventory>("%Inventory");

        if (skin == JourneyMerchantShopSkin.RailwayIceCellar)
        {
            NJourneyRailIceCellarRoomVisual? roomVisual = bgContainer.GetNodeOrNull<NJourneyRailIceCellarRoomVisual>(NJourneyRailIceCellarRoomVisual.NodeName);
            if (roomVisual == null)
            {
                roomVisual = new NJourneyRailIceCellarRoomVisual();
                bgContainer.AddChild(roomVisual);
            }
            roomVisual.ConfigureDeterminism(visualHash, enableAudio: true);

            if (inventory == null || !GodotObject.IsInstanceValid(inventory))
                return;

            ColorRect? backstop = inventory.GetNodeOrNull<ColorRect>("Backstop");
            TextureRect? slotsRug = inventory.GetNodeOrNull<TextureRect>("%SlotsContainer");
            NJourneyRailIceCellarShopVisual? shopVisual = GetShopVisual(inventory);
            if (shopVisual == null)
            {
                shopVisual = new NJourneyRailIceCellarShopVisual();
                inventory.AddChild(shopVisual);
                int targetIdx = backstop != null ? backstop.GetIndex() + 1 : 0;
                inventory.MoveChild(shopVisual, targetIdx);
            }
            shopVisual.BindInventoryNodes(backstop, slotsRug, roomVisual, visualHash, enableSfx: true, inventory: inventory);
        }
        else if (skin == JourneyMerchantShopSkin.CorridorSkybridge)
        {
            JourneySkyMood mood = JourneyCorridorRestSitePatch.PickDeterministicCorridorMood(state);

            NJourneyCorridorShopRoomVisual? corridorRoom = bgContainer.GetNodeOrNull<NJourneyCorridorShopRoomVisual>(NJourneyCorridorShopRoomVisual.NodeName);
            if (corridorRoom == null)
            {
                corridorRoom = new NJourneyCorridorShopRoomVisual();
                bgContainer.AddChild(corridorRoom);
            }
            corridorRoom.ConfigureDeterminism(visualHash, mood, enableAudio: true);

            if (inventory == null || !GodotObject.IsInstanceValid(inventory))
                return;

            ColorRect? backstop = inventory.GetNodeOrNull<ColorRect>("Backstop");
            TextureRect? slotsRug = inventory.GetNodeOrNull<TextureRect>("%SlotsContainer");
            NJourneyCorridorShopVisual? corridorShop = GetCorridorShopVisual(inventory);
            if (corridorShop == null)
            {
                corridorShop = new NJourneyCorridorShopVisual();
                inventory.AddChild(corridorShop);
                int targetIdx = backstop != null ? backstop.GetIndex() + 1 : 0;
                inventory.MoveChild(corridorShop, targetIdx);
            }
            corridorShop.BindInventoryNodes(backstop, slotsRug, corridorRoom, visualHash, mood, enableSfx: true);
        }
    }
}

#if STS2_V113_1
[HarmonyPatch(typeof(NStandardMerchantRoom), nameof(NStandardMerchantRoom._Ready))]
#else
[HarmonyPatch(typeof(NMerchantRoom), nameof(NMerchantRoom._Ready))]
#endif
internal static class JourneyRailIceCellarRoomReadyPatch
{
    [HarmonyPostfix]
    private static void Postfix(NMerchantRoom __instance)
    {
        try
        {
            JourneyRailIceCellarMerchantPatch.ApplyIceCellarSkinIfEligible(__instance);
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things: Journey merchant room presentation setup failed: {ex.GetType().Name}: {ex.Message}");
        }
    }
}

#if STS2_V113_1
[HarmonyPatch(typeof(NStandardMerchantRoom), nameof(NStandardMerchantRoom.AssetPaths), MethodType.Getter)]
#else
[HarmonyPatch(typeof(NMerchantRoom), nameof(NMerchantRoom.AssetPaths), MethodType.Getter)]
#endif
internal static class JourneyRailIceCellarAssetPreloadPatch
{
    [HarmonyPostfix]
    private static void Postfix(ref IEnumerable<string> __result)
    {
        __result = __result
            .Concat(JourneyRailIceCellarMerchantPatch.AllPreloadAssetPaths)
            .Distinct(StringComparer.Ordinal);
    }
}

[HarmonyPatch(typeof(NMerchantInventory), nameof(NMerchantInventory.Open))]
internal static class JourneyRailIceCellarInventoryOpenPatch
{
    [HarmonyPostfix]
    private static void Postfix(NMerchantInventory __instance)
    {
        try
        {
            JourneyRailIceCellarMerchantPatch.GetShopVisual(__instance)?.OnInventoryOpened();
            JourneyRailIceCellarMerchantPatch.GetCorridorShopVisual(__instance)?.OnInventoryOpened();
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things: Journey merchant inventory open visual failed: {ex.GetType().Name}: {ex.Message}");
        }
    }
}

[HarmonyPatch(typeof(NMerchantInventory), "Close")]
internal static class JourneyRailIceCellarInventoryClosePatch
{
    [HarmonyPostfix]
    private static void Postfix(NMerchantInventory __instance)
    {
        try
        {
            JourneyRailIceCellarMerchantPatch.GetShopVisual(__instance)?.OnInventoryClosed();
            JourneyRailIceCellarMerchantPatch.GetCorridorShopVisual(__instance)?.OnInventoryClosed();
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things: Journey merchant inventory close visual failed: {ex.GetType().Name}: {ex.Message}");
        }
    }
}

[HarmonyPatch(typeof(NMerchantInventory), "OnPurchaseCompleted")]
internal static class JourneyRailIceCellarPurchasePatch
{
    [HarmonyPostfix]
    private static void Postfix(NMerchantInventory __instance, PurchaseStatus status, MerchantEntry entry)
    {
        try
        {
            JourneyRailIceCellarMerchantPatch.GetShopVisual(__instance)?.OnSlotPurchased(__instance, status, entry);
            JourneyRailIceCellarMerchantPatch.GetCorridorShopVisual(__instance)?.OnSlotPurchased(__instance, status, entry);
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things: Journey merchant purchase visual failed: {ex.GetType().Name}: {ex.Message}");
        }
    }
}

[HarmonyPatch(typeof(NMerchantCard), "OnSuccessfulPurchase")]
internal static class JourneyRailIceCellarCardPurchasePatch
{
    private static readonly AccessTools.FieldRef<NMerchantCard, NCard?> CardNodeRef =
        AccessTools.FieldRefAccess<NMerchantCard, NCard?>("_cardNode");

    private static readonly MethodInfo? TriggerHandMethod =
        AccessTools.Method(typeof(NMerchantSlot), "TriggerMerchantHandToPointHere");

    private static readonly MethodInfo? UpdateVisualMethod =
        AccessTools.Method(typeof(NMerchantCard), "UpdateVisual");

    [HarmonyPrefix]
    private static bool Prefix(NMerchantCard __instance)
    {
        NMerchantInventory? inventory = FindOwningInventory(__instance);
        NJourneyRailIceCellarShopVisual? shopVisual = JourneyRailIceCellarMerchantPatch.GetShopVisual(inventory);
        if (shopVisual == null)
            return true;

        NCard? cardNode = CardNodeRef(__instance);
        if (cardNode == null || !GodotObject.IsInstanceValid(cardNode))
            return true;

        var globalUi = NRun.Instance?.GlobalUi;
        if (globalUi == null || !GodotObject.IsInstanceValid(globalUi))
            return true;

        MerchantEntry? entry = __instance.Entry;
        try
        {
            TriggerHandMethod?.Invoke(__instance, null);
            globalUi.ReparentCard(cardNode);
            CardNodeRef(__instance) = null;
            UpdateVisualMethod?.Invoke(__instance, null);
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things: Ice-Cellar card purchase handoff failed; falling back to vanilla: {ex.GetType().Name}: {ex.Message}");
            return CardNodeRef(__instance) != null;
        }

        try
        {
            shopVisual.HandleCardPurchasedWithIceBreak(__instance, cardNode, entry);
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things: Ice-Cellar card purchase ice-break visual failed: {ex.GetType().Name}: {ex.Message}");
            if (GodotObject.IsInstanceValid(cardNode))
                cardNode.QueueFree();
        }
        return false;
    }

    private static NMerchantInventory? FindOwningInventory(Node? node)
    {
        Node? cur = node?.GetParent();
        while (cur != null)
        {
            if (cur is NMerchantInventory inv)
                return inv;
            cur = cur.GetParent();
        }
        return null;
    }
}
