using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Hooks;
using STS2_Things.Powers;

namespace STS2_Things.Hooks;

internal struct PurityTurnEndScopeState
{
    public bool Entered;
    public bool Wrapped;
}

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
    private static void Prefix(out PurityTurnEndScopeState __state)
    {
        ThingsPurityPower.EnterTurnEndScope();
        __state = new PurityTurnEndScopeState { Entered = true, Wrapped = false };
    }

    [HarmonyPostfix]
    private static void Postfix(ref Task __result, ref PurityTurnEndScopeState __state)
    {
        if (!__state.Entered || __state.Wrapped)
            return;

        __state.Wrapped = true;
        __result = ThingsPurityPower.ExitTurnEndScopeWhenCompleted(__result);
    }

    [HarmonyFinalizer]
    private static void Finalizer(PurityTurnEndScopeState __state)
    {
        if (__state.Entered && !__state.Wrapped)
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
    private static void Prefix(out PurityTurnEndScopeState __state)
    {
        ThingsPurityPower.EnterTurnEndScope();
        __state = new PurityTurnEndScopeState { Entered = true, Wrapped = false };
    }

    [HarmonyPostfix]
    private static void Postfix(ref Task __result, ref PurityTurnEndScopeState __state)
    {
        if (!__state.Entered || __state.Wrapped)
            return;

        __state.Wrapped = true;
        __result = ThingsPurityPower.ExitTurnEndScopeWhenCompleted(__result);
    }

    [HarmonyFinalizer]
    private static void Finalizer(PurityTurnEndScopeState __state)
    {
        if (__state.Entered && !__state.Wrapped)
            ThingsPurityPower.ForceExitTurnEndScope();
    }
}

/// <summary>
/// Clears any leaked <see cref="ThingsPurityPower"/> turn-end scope depth whenever combat resets.
/// </summary>
[HarmonyPatch(typeof(CombatManager), nameof(CombatManager.Reset))]
internal static class PurityCombatManagerResetPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        ThingsPurityPower.ResetTurnEndScope();
    }
}
