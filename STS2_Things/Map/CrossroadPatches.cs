using HarmonyLib;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization.Metadata;
using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Things.Config;
using STS2_Things.Modifiers;
using STS2_Things.Platform;

namespace STS2_Things.Map;

[HarmonyPatch(typeof(RunState), "CreateShared")]
internal static class CrossroadRunPatch
{
    private static void Prefix(ref IReadOnlyList<ModifierModel> modifiers, out ThingsCrossroads? __state)
    {
        __state = modifiers.OfType<ThingsCrossroads>().FirstOrDefault();
        if (modifiers.Any(m => m is ThingsCrossroads))
            modifiers = modifiers.Where(m => m is not ThingsCrossroads).ToArray();
    }

    private static void Postfix(RunState __result, ThingsCrossroads? __state)
    {
        if (Sts2VersionSeam.IsBlitz(__result))
            return;
        if (__state is null && !ThingsModConfig.CrossroadsEnabled)
            return;

        Crossroads.Attach(__result, __state ?? (ThingsCrossroads)ModelDb.Modifier<ThingsCrossroads>().ToMutable());
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterMapGenerated))]
internal static class CrossroadMapGeneratedHookPatch
{
    private static void Postfix(IRunState runState, ActMap map, int actIndex, ref Task __result)
    {
        if (Sts2VersionSeam.IsBlitz(runState))
            return;

        if (runState is RunState run)
            __result = EnsurePlanAfterHooksAsync(__result, run, map, actIndex);
    }

    private static async Task EnsurePlanAfterHooksAsync(Task pending, RunState run, ActMap map, int actIndex)
    {
        await pending;
        Crossroads.Ledger(run)?.EnsurePlan(run, map, actIndex);
    }
}

[HarmonyPatch(typeof(RunState), nameof(RunState.FromSerializable))]
internal static class CrossroadFromSerializablePatch
{
    private static void Prefix(SerializableRun save) =>
        Crossroads.ExtractSerializedLedger(save);

    private static void Postfix(SerializableRun save, RunState __result)
    {
        if (Sts2VersionSeam.IsBlitz(__result))
            return;

        if (Crossroads.TryGetSerializedLedger(save, out var savedMod) && savedMod != null)
        {
            var restored = (ThingsCrossroads)ModifierModel.FromSerializable(savedMod);
            Crossroads.Attach(__result, restored);
        }

        CrossroadSaveLoadPatches.CaptureCanonicalizedLedger(__result);
    }
}

[HarmonyPatch]
internal static class CrossroadSaveLoadPatches
{
    [ThreadStatic]
    private static int _canonicalizingDepth;

    [ThreadStatic]
    private static SerializableModifier? _canonicalizedLedger;

    private static bool IsBlitzSave(SerializableRun? save) =>
#if STS2_V113_1
        save is { GameMode: GameMode.Blitz };
#else
        false;
#endif

    internal static void CaptureCanonicalizedLedger(RunState run)
    {
        if (Sts2VersionSeam.IsBlitz(run))
            return;

        if (_canonicalizingDepth > 0 && Crossroads.Ledger(run) is { } ledger)
            _canonicalizedLedger = ledger.ToSerializable();
    }

    [HarmonyPatch(typeof(RunSaveManager), nameof(RunSaveManager.LoadRunSave))]
    [HarmonyPostfix]
    private static void AfterLoadRunSave(ReadSaveResult<SerializableRun>? __result)
    {
        if (__result is { Success: true, SaveData: { } save })
            Crossroads.ExtractSerializedLedger(save);
    }

    [HarmonyPatch(typeof(RunSaveManager), nameof(RunSaveManager.LoadMultiplayerRunSave))]
    [HarmonyPostfix]
    private static void AfterLoadMultiplayerRunSave(ReadSaveResult<SerializableRun>? __result)
    {
        if (__result is { Success: true, SaveData: { } save })
            Crossroads.ExtractSerializedLedger(save);
    }

    [HarmonyPatch(typeof(SerializableRun), nameof(SerializableRun.Deserialize))]
    [HarmonyPostfix]
    private static void AfterDeserializePacket(SerializableRun __instance) =>
        Crossroads.ExtractSerializedLedger(__instance);

    [HarmonyPatch(typeof(SerializableRun), nameof(SerializableRun.Anonymized))]
    [HarmonyPostfix]
    private static void AfterAnonymized(SerializableRun __instance, SerializableRun __result)
    {
        if (ReferenceEquals(__result.Modifiers, __instance.Modifiers))
            __result.Modifiers = [.. __instance.Modifiers];
        if (IsBlitzSave(__result))
            return;
        if (Crossroads.TryGetSerializedLedger(__instance, out var mod) && mod != null)
            Crossroads.SetSerializedLedger(__result, Crossroads.AnonymizeSerializedLedger(mod));
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.ToSave), [typeof(AbstractRoom)])]
    [HarmonyPostfix]
    private static void AfterToSave(RunManager __instance, SerializableRun __result)
    {
        if (IsBlitzSave(__result))
            return;
        if (__instance.DebugOnlyGetState() is { } state &&
            !Sts2VersionSeam.IsBlitz(state) &&
            Crossroads.Ledger(state) is { } ledger)
            Crossroads.SetSerializedLedger(__result, ledger.ToSerializable());
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.CanonicalizeSave))]
    [HarmonyPrefix]
    private static void BeforeCanonicalizeSave(SerializableRun save)
    {
        Crossroads.ExtractSerializedLedger(save);
        _canonicalizingDepth++;
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.CanonicalizeSave))]
    [HarmonyPostfix]
    private static void AfterCanonicalizeSave(SerializableRun __result)
    {
        if (IsBlitzSave(__result))
            return;
        if (_canonicalizedLedger != null)
            Crossroads.SetSerializedLedger(__result, _canonicalizedLedger);
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.CanonicalizeSave))]
    [HarmonyFinalizer]
    private static void FinalizeCanonicalizeSave()
    {
        _canonicalizingDepth--;
        if (_canonicalizingDepth <= 0)
        {
            _canonicalizingDepth = 0;
            _canonicalizedLedger = null;
        }
    }

    [HarmonyPatch(typeof(SerializableRun), nameof(SerializableRun.Serialize), [typeof(PacketWriter)])]
    [HarmonyPrefix]
    private static void BeforeSerializePacket(SerializableRun __instance, out SerializableModifier? __state)
    {
        __state = null;
        if (IsBlitzSave(__instance))
        {
            __instance.Modifiers.RemoveAll(m => Crossroads.IsLedgerId(m.Id));
            return;
        }
        if (!Crossroads.TryGetSerializedLedger(__instance, out var mod) &&
            _canonicalizingDepth > 0 && _canonicalizedLedger != null)
        {
            mod = _canonicalizedLedger;
            Crossroads.SetSerializedLedger(__instance, mod);
        }

        if (mod != null && !__instance.Modifiers.Any(m => Crossroads.IsLedgerId(m.Id)))
        {
            __instance.Modifiers.Add(mod);
            __state = mod;
        }
    }

    [HarmonyPatch(typeof(SerializableRun), nameof(SerializableRun.Serialize), [typeof(PacketWriter)])]
    [HarmonyFinalizer]
    private static void FinalizeSerializePacket(SerializableRun __instance, SerializableModifier? __state)
    {
        if (__state != null)
            __instance.Modifiers.Remove(__state);
    }

    [HarmonyPatch(typeof(RunSaveManager), nameof(RunSaveManager.SaveRun), [typeof(SerializableRun), typeof(bool)])]
    [HarmonyPrefix]
    private static void BeforeSaveRun(SerializableRun save, out SerializableModifier? __state)
    {
        __state = null;
        if (IsBlitzSave(save))
        {
            save.Modifiers.RemoveAll(m => Crossroads.IsLedgerId(m.Id));
            return;
        }
        if (Crossroads.TryGetSerializedLedger(save, out var mod) &&
            mod != null &&
            !save.Modifiers.Any(m => Crossroads.IsLedgerId(m.Id)))
        {
            save.Modifiers.Add(mod);
            __state = mod;
        }
    }

    [HarmonyPatch(typeof(RunSaveManager), nameof(RunSaveManager.SaveRun), [typeof(SerializableRun), typeof(bool)])]
    [HarmonyPostfix]
    private static void AfterSaveRun(SerializableRun save, SerializableModifier? __state, ref Task __result)
    {
        if (__state != null)
            __result = RemoveInjectedLedgerAfterSaveAsync(__result, save, __state);
    }

    [HarmonyPatch(typeof(RunSaveManager), nameof(RunSaveManager.SaveRun), [typeof(SerializableRun), typeof(bool)])]
    [HarmonyFinalizer]
    private static void FinalizeSaveRun(Exception? __exception, SerializableRun save, SerializableModifier? __state)
    {
        if (__exception != null && __state != null)
            save.Modifiers.Remove(__state);
    }

    [HarmonyPatch(typeof(JsonSerializationUtility), nameof(JsonSerializationUtility.AlphabetizeProperties))]
    [HarmonyPostfix]
    private static void AfterAlphabetizeProperties(JsonTypeInfo info)
    {
        if (info.Type != typeof(SerializableRun) || info.Kind != JsonTypeInfoKind.Object || info.IsReadOnly)
            return;

        JsonPropertyInfo? modifiersProp = info.Properties.FirstOrDefault(
            p => string.Equals(p.Name, "modifiers", StringComparison.Ordinal));
        if (modifiersProp?.Get is { } baseGetter)
        {
            modifiersProp.Get = obj =>
            {
                object? raw = baseGetter(obj);
                if (obj is not SerializableRun run || raw is not List<SerializableModifier> list)
                    return raw;

                if (IsBlitzSave(run))
                {
                    return list.Any(m => Crossroads.IsLedgerId(m.Id))
                        ? list.Where(m => !Crossroads.IsLedgerId(m.Id)).ToList()
                        : list;
                }

                if (list.Any(m => Crossroads.IsLedgerId(m.Id)))
                    return list;

                if (!Crossroads.TryGetSerializedLedger(run, out var mod) &&
                    _canonicalizingDepth > 0 && _canonicalizedLedger != null)
                {
                    mod = _canonicalizedLedger;
                }

                if (mod == null)
                    return list;

                var augmented = new List<SerializableModifier>(list.Count + 1);
                augmented.AddRange(list);
                augmented.Add(mod);
                return augmented;
            };
        }

        Action<object>? baseOnDeserialized = info.OnDeserialized;
        info.OnDeserialized = obj =>
        {
            baseOnDeserialized?.Invoke(obj);
            if (obj is SerializableRun run)
                Crossroads.ExtractSerializedLedger(run);
        };
    }

    private static async Task RemoveInjectedLedgerAfterSaveAsync(Task pending, SerializableRun save, SerializableModifier injected)
    {
        try
        {
            await pending;
        }
        finally
        {
            save.Modifiers.Remove(injected);
        }
    }
}

[HarmonyPatch(typeof(RunState), nameof(RunState.AddVisitedMapCoord))]
internal static class CrossroadHistoryRecordPatch
{
    private static void Postfix(RunState __instance, bool __result)
    {
        if (__result && !Sts2VersionSeam.IsBlitz(__instance))
            Crossroads.Ledger(__instance)?.RecordHistory(__instance);
    }
}

// Native histories normally use row as their index. A side room adds another
// history entry on the same row, so use the saved visit order for these runs.
[HarmonyPatch(typeof(RunState), nameof(RunState.GetHistoryEntryFor))]
internal static class CrossroadHistoryLookupPatch
{
    private static bool Prefix(RunState __instance, MapLocation location, ref MapPointHistoryEntry? __result)
    {
        if (Sts2VersionSeam.IsBlitz(__instance)) return true;
        if (!location.coord.HasValue || location.actIndex < 0 || location.actIndex >= __instance.MapPointHistory.Count)
            return true;

        var history = __instance.MapPointHistory[location.actIndex];
        if (Crossroads.TryResolveHistoryIndex(__instance, location, out int index))
        {
            __result = index >= 0 && index < history.Count ? history[index] : null;
            return false;
        }

        if (location.actIndex == __instance.CurrentActIndex)
        {
            // Never fall back to vanilla coord.row indexing for an unvisited node in the
            // current act (e.g. during NMapPoint.OnSelected() before AddVisitedMapCoord runs).
            __result = null;
            return false;
        }

        if (location.actIndex < __instance.CurrentActIndex &&
            Crossroads.Ledger(__instance)?.HasHistoryForAct(location.actIndex) == true)
        {
            __result = null;
            return false;
        }

        return true;
    }
}

// Vanilla NNormalMapPoint.UpdateIcon indexes MapPointHistory[CurrentActIndex] by
// Point.coord.row directly, flashing the previous same-row room icon on click and
// displaying the wrong revealed ? icon on every subsequent row after a crossroad.
[HarmonyPatch(typeof(NNormalMapPoint), "UpdateIcon")]
internal static class CrossroadUnknownIconPatch
{
    private static readonly AccessTools.FieldRef<NMapPoint, IRunState?> RunStateRef =
        AccessTools.FieldRefAccess<NMapPoint, IRunState?>("_runState");
    private static readonly AccessTools.FieldRef<NNormalMapPoint, TextureRect?> IconRef =
        AccessTools.FieldRefAccess<NNormalMapPoint, TextureRect?>("_icon");
    private static readonly AccessTools.FieldRef<NNormalMapPoint, TextureRect?> OutlineRef =
        AccessTools.FieldRefAccess<NNormalMapPoint, TextureRect?>("_outline");

    // Static helpers are public on v113.1 and private on v111.1; delegate binding works on both.
    private static readonly Func<MapPointType, string> GetIconName =
        (Func<MapPointType, string>)Delegate.CreateDelegate(
            typeof(Func<MapPointType, string>),
            AccessTools.Method(typeof(NNormalMapPoint), "IconName", [typeof(MapPointType)])!);
    private static readonly Func<string, string> GetIconPath =
        (Func<string, string>)Delegate.CreateDelegate(
            typeof(Func<string, string>),
            AccessTools.Method(typeof(NNormalMapPoint), "IconPath", [typeof(string)])!);
    private static readonly Func<string, string> GetOutlinePath =
        (Func<string, string>)Delegate.CreateDelegate(
            typeof(Func<string, string>),
            AccessTools.Method(typeof(NNormalMapPoint), "OutlinePath", [typeof(string)])!);
    private static readonly Func<RoomType, string> GetUnknownIconPath =
        (Func<RoomType, string>)Delegate.CreateDelegate(
            typeof(Func<RoomType, string>),
            AccessTools.Method(typeof(NNormalMapPoint), "UnknownIconPath", [typeof(RoomType)])!);
    private static readonly Func<RoomType, string> GetUnknownOutlinePath =
        (Func<RoomType, string>)Delegate.CreateDelegate(
            typeof(Func<RoomType, string>),
            AccessTools.Method(typeof(NNormalMapPoint), "UnknownOutlinePath", [typeof(RoomType)])!);

    private static bool Prefix(NNormalMapPoint __instance)
    {
        if (__instance.Point == null ||
            __instance.Point.PointType != MapPointType.Unknown ||
            __instance.State != MapPointState.Traveled)
            return true;

        IRunState? runState = RunStateRef(__instance);
        if (runState == null || Sts2VersionSeam.IsBlitz(runState))
            return true;

        TextureRect? icon = IconRef(__instance);
        TextureRect? outline = OutlineRef(__instance);
        if (icon == null || outline == null)
            return true;

        MapPointHistoryEntry? entry = runState.GetHistoryEntryFor(
            new MapLocation(__instance.Point.coord, runState.CurrentActIndex));
        string iconPath;
        string outlinePath;
        if (entry != null && entry.Rooms.Count > 0)
        {
            RoomType roomType = entry.Rooms[0].RoomType;
            iconPath = GetUnknownIconPath(roomType);
            outlinePath = GetUnknownOutlinePath(roomType);
        }
        else
        {
            string unknownName = GetIconName(MapPointType.Unknown);
            iconPath = GetIconPath(unknownName);
            outlinePath = GetOutlinePath(unknownName);
        }

        icon.Texture = ResourceLoader.Load<Texture2D>(iconPath, null, ResourceLoader.CacheMode.Reuse);
        outline.Texture = ResourceLoader.Load<Texture2D>(outlinePath, null, ResourceLoader.CacheMode.Reuse);
        return false;
    }
}

// Map point hover tips compute floor from coord.row + 1; override with true visit-order floor.
[HarmonyPatch(typeof(NMapPoint), "OnFocus")]
internal static class CrossroadMapPointHoverFloorPatch
{
    private static readonly AccessTools.FieldRef<NMapPoint, IRunState?> RunStateRef =
        AccessTools.FieldRefAccess<NMapPoint, IRunState?>("_runState");

    [ThreadStatic]
    private static int? _hoverFloorOverride;

    internal static int? ActiveFloorOverride => _hoverFloorOverride;

    private static void Prefix(NMapPoint __instance, out int? __state)
    {
        __state = _hoverFloorOverride;
        if (__instance.Point == null) return;
        IRunState? runState = RunStateRef(__instance);
        if (runState == null || Sts2VersionSeam.IsBlitz(runState)) return;
        if (Crossroads.TryComputeFloorNumber(
                runState,
                new MapLocation(__instance.Point.coord, runState.CurrentActIndex),
                out int floorNumber))
        {
            _hoverFloorOverride = floorNumber;
        }
    }

    private static void Finalizer(int? __state)
    {
        _hoverFloorOverride = __state;
    }
}

[HarmonyPatch(typeof(NMapPointHistoryHoverTip), nameof(NMapPointHistoryHoverTip.Create))]
internal static class CrossroadHistoryHoverTipCreatePatch
{
    private static void Prefix(ref int floorNum)
    {
        if (CrossroadMapPointHoverFloorPatch.ActiveFloorOverride is { } overrideFloor)
            floorNum = overrideFloor;
    }
}

[HarmonyPatch(typeof(MapTravel), nameof(MapTravel.GetTravelablePointsFrom))]
internal static class CrossroadFreeTravelPatch
{
    private static void Postfix(IRunState runState, MapPoint currentPoint, ref IEnumerable<MapPoint> __result)
    {
        if (runState is not RunState run || Sts2VersionSeam.IsBlitz(run)) return;
        // Free-travel relics replace Children with the next row. Retain a paid
        // horizontal option, while never making a visited room reachable again.
        var plan = Crossroads.Ledger(runState)?.EnsurePlan(run, runState.Map, runState.CurrentActIndex);
        var destinations = plan?.Roads.Where(r => r.IsOpen && r.From == currentPoint.coord && !run.VisitedMapCoords.Contains(r.To))
            .Select(r => runState.Map.GetPoint(r.To)).OfType<MapPoint>() ?? [];
        __result = __result.Concat(destinations).Distinct();
    }
}

[HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen.SetMap))]
internal static class CrossroadMapDisplayPatch
{
    internal static readonly ConditionalWeakTable<NMapScreen, RunState> Owners = new();
    private static void Postfix(NMapScreen __instance, ActMap map)
    {
        if (!GodotObject.IsInstanceValid(__instance) || __instance.IsQueuedForDeletion()) return;
        if (Owners.TryGetValue(__instance, out var run)) NCrossroadLayer.Attach(__instance, run, map);
    }
}

[HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen.Initialize))]
internal static class CrossroadMapOwnerPatch
{
    private static void Postfix(NMapScreen __instance, IRunState __0)
    {
        if (__0 is not RunState run) return;
        CrossroadMapDisplayPatch.Owners.Remove(__instance);
        CrossroadMapDisplayPatch.Owners.Add(__instance, run);
        NCrossroadProposalHud.EnsureMounted();
    }
}

[HarmonyPatch(typeof(OneOffSynchronizer), MethodType.Constructor,
    [typeof(RunLocationTargetedMessageBuffer), typeof(INetGameService), typeof(IPlayerCollection), typeof(ulong)])]
internal static class CrossroadSyncBindPatch
{
    private static void Postfix(
        OneOffSynchronizer __instance,
        RunLocationTargetedMessageBuffer messageBuffer,
        INetGameService gameService,
        IPlayerCollection playerCollection,
        ulong localPlayerId) =>
        CrossroadMultiplayerSync.Bind(__instance, messageBuffer, gameService, playerCollection, localPlayerId);
}

[HarmonyPatch(typeof(OneOffSynchronizer), nameof(OneOffSynchronizer.Dispose))]
internal static class CrossroadSyncUnbindPatch
{
    private static void Prefix(OneOffSynchronizer __instance) =>
        CrossroadMultiplayerSync.Unbind(__instance);
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.CleanUp))]
internal static class CrossroadSyncRunCleanUpPatch
{
    private static void Prefix(RunManager __instance) =>
        CrossroadMultiplayerSync.OnRunCleanUp(__instance);
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.EnterMapPointInternal),
    [typeof(int), typeof(MapPointType), typeof(AbstractRoom), typeof(bool)])]
internal static class CrossroadSyncEnterMapPointPatch
{
    private static void Prefix() =>
        CrossroadMultiplayerSync.OnRoomTransitionStarting(CrossroadRejectReason.RoomChanged);
}

[HarmonyPatch(typeof(RunLocationTargetedMessageBuffer), nameof(RunLocationTargetedMessageBuffer.OnLocationChanged),
    [typeof(RunLocation)])]
internal static class CrossroadSyncLocationChangedPatch
{
    private static void Prefix(RunLocationTargetedMessageBuffer __instance, RunLocation location) =>
        CrossroadMultiplayerSync.OnBufferLocationChanged(__instance, location);
}

[HarmonyPatch(typeof(ActionQueueSynchronizer), nameof(ActionQueueSynchronizer.SetCombatState),
    [typeof(ActionSynchronizerCombatState)])]
internal static class CrossroadSyncCombatStatePatch
{
    private static void Prefix(ActionQueueSynchronizer __instance, ActionSynchronizerCombatState combatState) =>
        CrossroadMultiplayerSync.OnCombatTransitionStarting(__instance, combatState);
}

[HarmonyPatch(typeof(FakeMerchant), nameof(FakeMerchant.FoulPotionThrown), [typeof(FoulPotion)])]
internal static class CrossroadSyncFakeMerchantFightPatch
{
    private static void Prefix() =>
        CrossroadMultiplayerSync.OnRoomTransitionStarting(CrossroadRejectReason.CombatStarted);
}

[HarmonyPatch(typeof(ActionQueueSynchronizer), "EnqueueAction", [typeof(GameAction), typeof(ulong)])]
internal static class CrossroadActionEnqueueStampPatch
{
    private static readonly AccessTools.FieldRef<ActionQueueSynchronizer, INetGameService> NetServiceRef =
        AccessTools.FieldRefAccess<ActionQueueSynchronizer, INetGameService>("_netService");

    private static bool Prefix(ActionQueueSynchronizer __instance, GameAction action, ulong actionOwnerId)
    {
        if (action is not ThingsUnlockCrossroadAction crossroadAction)
            return true;

        INetGameService netService = NetServiceRef(__instance);
        // Clients also invoke EnqueueAction inside HandleActionEnqueuedMessage — NEVER overwrite Host's stamp.
        if (netService.Type != NetGameType.Host)
            return true;

        return CrossroadMultiplayerSync.PrepareHostActionEnqueue(__instance, netService, crossroadAction, actionOwnerId);
    }
}

[HarmonyPatch(typeof(ActionQueueSynchronizer), nameof(ActionQueueSynchronizer.RequestEnqueue), [typeof(GameAction)])]
internal static class CrossroadRequestEnqueueGuardPatch
{
    private static readonly AccessTools.FieldRef<ActionQueueSynchronizer, INetGameService> NetServiceRef =
        AccessTools.FieldRefAccess<ActionQueueSynchronizer, INetGameService>("_netService");

    [HarmonyPriority(Priority.First)]
    private static bool Prefix(ActionQueueSynchronizer __instance, GameAction action)
    {
        // Prevent local FoulPotion / potion use from drifting gold while locked in a shop 2PC crossroad vote.
        if (action is UsePotionAction && CrossroadMultiplayerSync.IsLocalShopLocked)
        {
            CrossroadMultiplayerSync.ShowShopLockedToast();
            return false;
        }

        if (action is ThingsUnlockCrossroadAction crossroadAction &&
            NetServiceRef(__instance).Type != NetGameType.Host &&
            crossroadAction.ProposalId == 0 &&
            !Crossroads.CanEnqueueNow(crossroadAction.Player.RunState, out CrossroadRejectReason reason, __instance))
        {
            CrossroadMultiplayerSync.ShowRejectToast(reason, crossroadAction.Player.RunState, crossroadAction.OwnerId);
            return false;
        }

        return true;
    }
}

#if STS2_V113_1
[HarmonyPatch(typeof(MerchantSynchronizer), nameof(MerchantSynchronizer.PurchaseLocalEntry), [typeof(MerchantEntry)])]
internal static class CrossroadMerchantPurchaseLockPatch
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(MerchantEntry entry, ref Task<bool> __result, out int __state)
    {
        __state = -1;
        bool isLocal = entry?.Player == null || LocalContext.IsMe(entry.Player);
        if (CrossroadMultiplayerSync.ShouldBlockLocalMerchantPurchase(isLocal, ignoreCost: false))
        {
            __result = Task.FromResult(false);
            return false;
        }

        if (isLocal)
            __state = CrossroadMultiplayerSync.BeginLocalPurchase();
        return true;
    }

    private static void Postfix(ref Task<bool> __result, ref int __state)
    {
        if (__state < 0)
            return;
        int generation = __state;
        __state = -1;
        __result = CrossroadMultiplayerSync.EndLocalPurchaseWhenCompleted(__result, generation);
    }

    private static void Finalizer(Exception? __exception, int __state)
    {
        _ = __exception;
        if (__state >= 0)
            CrossroadMultiplayerSync.EndLocalPurchaseNow(__state);
    }
}
#else
internal static class CrossroadV111MerchantLockHelper
{
    private static readonly AccessTools.FieldRef<MerchantEntry, Player> EntryPlayerRef =
        AccessTools.FieldRefAccess<MerchantEntry, Player>("_player");

    public static bool Prefix(MerchantEntry entry, bool ignoreCost, ref Task<bool> result, out int state)
    {
        state = -1;
        Player? owner = EntryPlayerRef(entry);
        bool isLocal = owner != null && LocalContext.IsMe(owner);
        if (CrossroadMultiplayerSync.ShouldBlockLocalMerchantPurchase(isLocal, ignoreCost))
        {
            result = Task.FromResult(false);
            return false;
        }

        if (isLocal)
            state = CrossroadMultiplayerSync.BeginLocalPurchase();
        return true;
    }

    public static void Postfix(ref Task<bool> result, ref int state)
    {
        if (state < 0)
            return;
        int generation = state;
        state = -1;
        result = CrossroadMultiplayerSync.EndLocalPurchaseWhenCompleted(result, generation);
    }

    public static void Finalizer(Exception? exception, int state)
    {
        _ = exception;
        if (state >= 0)
            CrossroadMultiplayerSync.EndLocalPurchaseNow(state);
    }
}

[HarmonyPatch(typeof(MerchantEntry), nameof(MerchantEntry.OnTryPurchaseWrapper), [typeof(MerchantInventory), typeof(bool)])]
internal static class CrossroadMerchantEntryLockPatch
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(MerchantEntry __instance, bool ignoreCost, ref Task<bool> __result, out int __state) =>
        CrossroadV111MerchantLockHelper.Prefix(__instance, ignoreCost, ref __result, out __state);

    private static void Postfix(ref Task<bool> __result, ref int __state) =>
        CrossroadV111MerchantLockHelper.Postfix(ref __result, ref __state);

    private static void Finalizer(Exception? __exception, int __state) =>
        CrossroadV111MerchantLockHelper.Finalizer(__exception, __state);
}

// Critical: MerchantCardRemovalEntry shadows MerchantEntry.OnTryPurchaseWrapper with a 3-arg overload on v0.111.1.
[HarmonyPatch(typeof(MerchantCardRemovalEntry), nameof(MerchantCardRemovalEntry.OnTryPurchaseWrapper),
    [typeof(MerchantInventory), typeof(bool), typeof(bool)])]
internal static class CrossroadMerchantCardRemovalLockPatch
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(MerchantCardRemovalEntry __instance, bool ignoreCost, ref Task<bool> __result, out int __state) =>
        CrossroadV111MerchantLockHelper.Prefix(__instance, ignoreCost, ref __result, out __state);

    private static void Postfix(ref Task<bool> __result, ref int __state) =>
        CrossroadV111MerchantLockHelper.Postfix(ref __result, ref __state);

    private static void Finalizer(Exception? __exception, int __state) =>
        CrossroadV111MerchantLockHelper.Finalizer(__exception, __state);
}
#endif
