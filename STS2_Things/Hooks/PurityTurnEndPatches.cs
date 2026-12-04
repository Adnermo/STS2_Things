using System;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Hooks;
using STS2_Things.Powers;

namespace STS2_Things.Hooks;

/// <summary>
/// Tracks active execution of <see cref="Hook.BeforeSideTurnEnd"/> across async continuations
/// so <see cref="ThingsPurityPower"/> accelerates only genuine end-of-turn <c>-1</c> power
/// decrements (excluding mid-turn decrements, <c>AfterSideTurnStart</c> ticks such as Poison,
/// and player hand turn-end card resolution between <c>BeforeSideTurnEnd</c> and <c>AfterSideTurnEnd</c>).
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeSideTurnEnd))]
internal static class PurityBeforeSideTurnEndScopePatch
{
    [HarmonyPrefix]
    private static void Prefix()
    {
        ThingsPurityPower.EnterTurnEndScope();
    }

    [HarmonyPostfix]
    private static void Postfix(ref Task __result)
    {
        __result = ThingsPurityPower.ExitTurnEndScopeWhenCompleted(__result);
    }

    [HarmonyFinalizer]
    private static void Finalizer(Exception? __exception)
    {
        if (__exception != null)
            ThingsPurityPower.ForceExitTurnEndScope();
    }
}

/// <summary>
/// Tracks active execution of <see cref="Hook.AfterSideTurnEnd"/> across async continuations
/// for <see cref="ThingsPurityPower"/>'s strict end-of-turn duration acceleration scope.
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterSideTurnEnd))]
internal static class PurityAfterSideTurnEndScopePatch
{
    [HarmonyPrefix]
    private static void Prefix()
    {
        ThingsPurityPower.EnterTurnEndScope();
    }

    [HarmonyPostfix]
    private static void Postfix(ref Task __result)
    {
        __result = ThingsPurityPower.ExitTurnEndScopeWhenCompleted(__result);
    }

    [HarmonyFinalizer]
    private static void Finalizer(Exception? __exception)
    {
        if (__exception != null)
            ThingsPurityPower.ForceExitTurnEndScope();
    }
}
