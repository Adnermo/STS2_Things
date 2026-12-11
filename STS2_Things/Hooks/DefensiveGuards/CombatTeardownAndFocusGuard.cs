using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Config;

namespace STS2_Things.Hooks.DefensiveGuards;

/// <summary>
/// Defensive combat teardown &amp; controller focus guard:
/// 1. Prevents <c>NullReferenceException</c> / disposed-object crashes in <see cref="NControllerCardPlay.OnCancelPlayCard"/>
///    when combat tears down while a card targeting play is active.
/// 2. Keeps non-interactable creatures (<c>!IsInteractable</c>, such as submerged/protected boss parts) out of
///    controller focus order in <see cref="NCombatRoom.EnableControllerNavigation"/> and <c>NCombatRoom.UpdateCreatureNavigation</c>.
/// 3. Short-circuits <see cref="NCombatUi.Enable"/> and <see cref="NCombatUi.Disable"/> when invoked on an unactivated
///    (<c>_state == null</c>) or invalid/disposing <see cref="NCombatUi"/> instance.
/// 4. Guarantees <see cref="CombatManager.Reset"/> clears any stranded <see cref="CombatManager.IsInProgress"/> state
///    if <see cref="RunManager.CleanUp"/> exits early or throws during UI teardown.
/// </summary>
internal static class CombatTeardownAndFocusGuard
{
    private static bool IsActive => ThingsModConfig.IsEnabled(ThingsModConfig.FeatureDefensiveEngineGuardsEnabled);

    private static readonly FieldInfo? CombatUiStateField =
        AccessTools.Field(typeof(NCombatUi), "_state");

    private static readonly FieldInfo? CombatUiPilesContainerField =
        AccessTools.Field(typeof(NCombatUi), "_combatPilesContainer");

    private static readonly PropertyInfo? CombatUiPingButtonProperty =
        AccessTools.Property(typeof(NCombatUi), "PingButton");

    private static bool IsNodeValid([NotNullWhen(true)] GodotObject? node) =>
        node != null && GodotObject.IsInstanceValid(node) && !(node is Node n && n.IsQueuedForDeletion());

    private static bool IsCombatUiReady(NCombatUi? ui)
    {
        if (!IsNodeValid(ui))
            return false;

        if (CombatUiStateField != null && CombatUiStateField.GetValue(ui) == null)
            return false;

        if (CombatUiPilesContainerField != null &&
            !IsNodeValid(CombatUiPilesContainerField.GetValue(ui) as GodotObject))
        {
            return false;
        }

        NPlayerHand? hand = ui.Hand;
        if (!IsNodeValid(hand) || !IsNodeValid(hand.PeekButton))
            return false;

        if (!IsNodeValid(ui.EndTurnButton))
            return false;

        if (CombatUiPingButtonProperty != null &&
            !IsNodeValid(CombatUiPingButtonProperty.GetValue(ui) as GodotObject))
        {
            return false;
        }

        return true;
    }

    [HarmonyPatch(typeof(NControllerCardPlay), "OnCancelPlayCard")]
    private static class SafeCancelControllerCardPlayPatch
    {
        private static bool Prefix(NControllerCardPlay __instance)
        {
            if (!IsActive)
                return true;

            NCombatRoom? room = NCombatRoom.Instance;
            if (room == null || !GodotObject.IsInstanceValid(room) || !room.IsInsideTree())
                return false;

            if (!GodotObject.IsInstanceValid(__instance) ||
                __instance.Holder == null ||
                !GodotObject.IsInstanceValid(__instance.Holder) ||
                !__instance.Holder.IsInsideTree())
            {
                room.EnableControllerNavigation();
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(NCombatRoom), nameof(NCombatRoom.EnableControllerNavigation))]
    private static class NonInteractableCreatureFocusGuardPatch
    {
        private static void Postfix(NCombatRoom __instance)
        {
            if (!IsActive || !GodotObject.IsInstanceValid(__instance) || !__instance.IsInsideTree())
                return;

            foreach (NCreature creatureNode in __instance.CreatureNodes)
            {
                if (GodotObject.IsInstanceValid(creatureNode) &&
                    !creatureNode.Entity.IsDead &&
                    !creatureNode.IsInteractable &&
                    creatureNode.Hitbox != null &&
                    GodotObject.IsInstanceValid(creatureNode.Hitbox))
                {
                    creatureNode.Hitbox.FocusMode = Control.FocusModeEnum.None;
                }
            }
        }
    }

    [HarmonyPatch(typeof(NCombatRoom), "UpdateCreatureNavigation")]
    private static class FirstInteractableTopNeighborGuardPatch
    {
        private static void Postfix(NCombatRoom __instance)
        {
            if (!IsActive || !GodotObject.IsInstanceValid(__instance) || !__instance.IsInsideTree())
                return;

            Control? holderContainer = __instance.Ui?.Hand?.CardHolderContainer;
            if (holderContainer == null || !GodotObject.IsInstanceValid(holderContainer))
                return;

            NCreature? firstInteractable = __instance.CreatureNodes
                .Where(static n => GodotObject.IsInstanceValid(n) && n.IsInteractable && n.Hitbox != null && GodotObject.IsInstanceValid(n.Hitbox))
                .OrderBy(static n => n.GlobalPosition.X)
                .FirstOrDefault();

            holderContainer.FocusNeighborTop = firstInteractable?.Hitbox.GetPath() ?? new NodePath();
        }
    }

    [HarmonyPatch(typeof(NCombatUi), nameof(NCombatUi.Enable))]
    private static class CombatUiEnableGuardPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(NCombatUi __instance)
        {
            if (!IsActive || IsCombatUiReady(__instance))
                return true;

            Log.Debug("[STS2_Things] Skipped NCombatUi.Enable on unactivated or invalid NCombatUi instance.");
            return false;
        }
    }

    [HarmonyPatch(typeof(NCombatUi), nameof(NCombatUi.Disable))]
    private static class CombatUiDisableGuardPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(NCombatUi __instance)
        {
            if (!IsActive || IsCombatUiReady(__instance))
                return true;

            Log.Debug("[STS2_Things] Skipped NCombatUi.Disable on unactivated or invalid NCombatUi instance.");
            return false;
        }
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.CleanUp), [typeof(bool)])]
    private static class RunCleanUpCombatResetFinalizerPatch
    {
        private static Exception? Finalizer(Exception? __exception, bool graceful)
        {
            if (!IsActive || !CombatManager.Instance.IsInProgress)
                return __exception;

            Log.Warn(
                $"[STS2_Things] RunManager.CleanUp(graceful={graceful}) exited while CombatManager.IsInProgress was still true" +
                (__exception != null ? $" (after {__exception.GetType().Name}: {__exception.Message})" : string.Empty) +
                "; forcing CombatManager.Reset to prevent stranded combat state.");

            try
            {
                CombatManager.Instance.Reset(graceful);
            }
            catch (Exception resetEx)
            {
                Log.Warn($"[STS2_Things] CombatManager.Reset(graceful={graceful}) fallback failed: {resetEx.GetType().Name}: {resetEx.Message}");
            }

            if (graceful && CombatManager.Instance.IsInProgress)
            {
                try
                {
                    CombatManager.Instance.Reset(graceful: false);
                }
                catch (Exception forceResetEx)
                {
                    Log.Warn($"[STS2_Things] Non-graceful CombatManager.Reset fallback failed: {forceResetEx.GetType().Name}: {forceResetEx.Message}");
                }
            }

            return __exception;
        }
    }
}
