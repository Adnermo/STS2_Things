using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Game.PeerInput;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Config;

namespace STS2_Things.Hooks.DefensiveGuards;

/// <summary>
/// Defensive lifecycle guard for <see cref="NMapScreen"/> and <see cref="PeerInputSynchronizer"/>
/// during multiplayer reload / QuickSL teardown:
/// 1. Detaches <c>OnMapChanged</c> from <c>RunManager.MapChanged</c> and clears any dangling
///    <c>_cursorTranslator</c> override when an <see cref="NMapScreen"/> exits the tree or is freed.
/// 2. Short-circuits <see cref="NMapScreen.SetMap"/> when invoked on a disposed/queued-for-deletion
///    <see cref="NMapScreen"/> or one whose <c>_points</c>/<c>_pathsContainer</c> children are invalid.
/// 3. Sanitizes <see cref="PeerInputSynchronizer"/>'s <c>_cursorTranslator</c> before translating
///    mouse/controller cursor coordinates so disposed map screens cleanly fall back to <c>NetCursorHelper</c>.
/// </summary>
internal static class MapScreenLifecycleGuard
{
    private static bool IsActive => ThingsModConfig.IsEnabled(ThingsModConfig.FeatureDefensiveEngineGuardsEnabled);

    private static readonly FieldInfo? MapChangedEventField =
        AccessTools.Field(typeof(RunManager), "MapChanged");

    private static readonly Action<RunManager, Action<bool>>? RemoveMapChangedDelegate =
        BuildRemoveMapChangedDelegate();

    private static readonly MethodInfo? OnMapChangedMethod =
        AccessTools.Method(typeof(NMapScreen), "OnMapChanged", [typeof(bool)]);

    private static readonly AccessTools.FieldRef<NMapScreen, Control?>? PointsRef =
        AccessTools.Field(typeof(NMapScreen), "_points") is { } pointsField && pointsField.FieldType == typeof(Control)
            ? AccessTools.FieldRefAccess<NMapScreen, Control?>("_points")
            : null;

    private static readonly AccessTools.FieldRef<NMapScreen, Control?>? PathsContainerRef =
        AccessTools.Field(typeof(NMapScreen), "_pathsContainer") is { } pathsField && pathsField.FieldType == typeof(Control)
            ? AccessTools.FieldRefAccess<NMapScreen, Control?>("_pathsContainer")
            : null;

    private static readonly AccessTools.FieldRef<NMapScreen, NMapBg?>? MapBgContainerRef =
        AccessTools.Field(typeof(NMapScreen), "_mapBgContainer") is { } bgField && bgField.FieldType == typeof(NMapBg)
            ? AccessTools.FieldRefAccess<NMapScreen, NMapBg?>("_mapBgContainer")
            : null;

    private static readonly AccessTools.FieldRef<PeerInputSynchronizer, INetCursorPositionTranslator?>? CursorTranslatorRef =
        AccessTools.Field(typeof(PeerInputSynchronizer), "_cursorTranslator") is { } translatorField &&
        translatorField.FieldType == typeof(INetCursorPositionTranslator)
            ? AccessTools.FieldRefAccess<PeerInputSynchronizer, INetCursorPositionTranslator?>("_cursorTranslator")
            : null;

    private static Action<RunManager, Action<bool>>? BuildRemoveMapChangedDelegate()
    {
        MethodInfo? removeMethod = typeof(RunManager)
            .GetEvent("MapChanged", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?.GetRemoveMethod(nonPublic: true);
        if (removeMethod == null)
            return null;

        ParameterInfo[] parameters = removeMethod.GetParameters();
        if (parameters.Length != 1 || parameters[0].ParameterType != typeof(Action<bool>))
            return null;

        return removeMethod.CreateDelegate<Action<RunManager, Action<bool>>>();
    }

    internal static void DetachMapChangedHandler(NMapScreen mapScreen)
    {
        RunManager? runManager = RunManager.Instance;
        if (runManager == null || RemoveMapChangedDelegate == null)
            return;

        if (MapChangedEventField != null)
        {
            if (MapChangedEventField.GetValue(runManager) is Delegate current)
            {
                foreach (Delegate candidate in current.GetInvocationList())
                {
                    if (ReferenceEquals(candidate.Target, mapScreen) && candidate is Action<bool> action)
                        RemoveMapChangedDelegate(runManager, action);
                }
            }
            return;
        }

        if (OnMapChangedMethod != null)
        {
            try
            {
                if (Delegate.CreateDelegate(
                        typeof(Action<bool>),
                        mapScreen,
                        OnMapChangedMethod,
                        throwOnBindFailure: false) is Action<bool> handler)
                {
                    RemoveMapChangedDelegate(runManager, handler);
                }
            }
            catch (Exception ex)
            {
                Log.Debug($"[STS2_Things] NMapScreen MapChanged detach skipped: {ex.Message}");
            }
        }
    }

    internal static void ClearCursorTranslatorIfMatches(NMapScreen mapScreen)
    {
        PeerInputSynchronizer? inputSync = RunManager.Instance?.InputSynchronizer;
        if (inputSync == null || CursorTranslatorRef == null)
            return;

        if (ReferenceEquals(CursorTranslatorRef(inputSync), mapScreen))
            inputSync.StopOverridingCursorPositioning();
    }

    private static bool IsScreenAliveForSetMap(NMapScreen screen)
    {
        if (!GodotObject.IsInstanceValid(screen) || screen.IsQueuedForDeletion())
            return false;

        if (PointsRef != null)
        {
            Control? points = PointsRef(screen);
            if (points == null || !GodotObject.IsInstanceValid(points) || points.IsQueuedForDeletion())
                return false;
        }

        if (PathsContainerRef != null)
        {
            Control? pathsContainer = PathsContainerRef(screen);
            if (pathsContainer == null || !GodotObject.IsInstanceValid(pathsContainer) || pathsContainer.IsQueuedForDeletion())
                return false;
        }

        return true;
    }

    private static bool IsMapBgValid(NMapScreen mapScreen)
    {
        if (!GodotObject.IsInstanceValid(mapScreen) || mapScreen.IsQueuedForDeletion())
            return false;

        if (MapBgContainerRef == null)
            return true;

        NMapBg? bg = MapBgContainerRef(mapScreen);
        return bg != null && GodotObject.IsInstanceValid(bg) && !bg.IsQueuedForDeletion() && bg.IsInsideTree();
    }

    private static bool IsTranslatorInvalid(INetCursorPositionTranslator? translator)
    {
        if (translator == null)
            return false;

        if (translator is GodotObject obj &&
            (!GodotObject.IsInstanceValid(obj) || (obj is Node node && node.IsQueuedForDeletion())))
        {
            return true;
        }

        return translator is NMapScreen mapScreen && !IsMapBgValid(mapScreen);
    }

    private static void SanitizeCursorTranslator(PeerInputSynchronizer sync)
    {
        if (CursorTranslatorRef == null)
            return;

        INetCursorPositionTranslator? translator = CursorTranslatorRef(sync);
        if (IsTranslatorInvalid(translator))
            sync.StopOverridingCursorPositioning();
    }

    [HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen._Notification), [typeof(int)])]
    private static class MapScreenNotificationCleanupPatch
    {
        private static void Postfix(NMapScreen __instance, int what)
        {
            if (!IsActive)
                return;
            if (what != (int)GodotObject.NotificationPredelete && what != (int)Node.NotificationExitTree)
                return;

            DetachMapChangedHandler(__instance);
            ClearCursorTranslatorIfMatches(__instance);
        }
    }

    [HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen.SetMap))]
    private static class MapScreenSetMapGuardPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(NMapScreen __instance)
        {
            if (!IsActive)
                return true;

            if (IsScreenAliveForSetMap(__instance))
                return true;

            DetachMapChangedHandler(__instance);
            ClearCursorTranslatorIfMatches(__instance);
            Log.Debug("[STS2_Things] Skipped NMapScreen.SetMap on disposed/zombie NMapScreen instance.");
            return false;
        }
    }

    [HarmonyPatch]
    private static class PeerInputCursorTranslatorGuardPatch
    {
        private static bool Prepare() => TargetMethods().Any();

        private static IEnumerable<MethodBase> TargetMethods()
        {
            string[] methodNames =
            [
                nameof(PeerInputSynchronizer.SyncLocalMousePos),
                nameof(PeerInputSynchronizer.SyncLocalControllerFocus),
                nameof(PeerInputSynchronizer.GetControlSpaceFocusPosition),
            ];

            foreach (string name in methodNames)
            {
                MethodInfo? method = AccessTools.Method(typeof(PeerInputSynchronizer), name);
                if (method != null)
                    yield return method;
            }
        }

        private static void Prefix(PeerInputSynchronizer __instance)
        {
            if (!IsActive)
                return;

            SanitizeCursorTranslator(__instance);
        }
    }

    [HarmonyPatch]
    private static class PeerInputStartOverrideGuardPatch
    {
        private static MethodBase? ResolveTarget() =>
            AccessTools.Method(typeof(PeerInputSynchronizer), nameof(PeerInputSynchronizer.StartOverridingCursorPositioning));

        private static bool Prepare() => ResolveTarget() != null;

        private static MethodBase TargetMethod() => ResolveTarget()!;

        private static bool Prefix(PeerInputSynchronizer __instance, INetCursorPositionTranslator? positionTranslator)
        {
            if (!IsActive || !IsTranslatorInvalid(positionTranslator))
                return true;

            __instance.StopOverridingCursorPositioning();
            return false;
        }
    }
}
