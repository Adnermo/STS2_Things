using System;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

/// <summary>
/// 纯净 (Purity) — permanent Boss buff granted by 想象之兽 (Beast of Imagination)
/// during its Frutiger Aero form.
/// All duration-based powers on the Boss that automatically decrease by 1 at end of turn
/// (inside <c>Hook.BeforeSideTurnEnd</c> or <c>Hook.AfterSideTurnEnd</c>) decrease by 3 instead.
/// </summary>
public sealed class ThingsPurityPower : ThingsPowerModel
{
    public const int TurnEndDecrementAmount = 3;

    private static int _turnEndHookDepth;
    private static int _turnEndScopeGeneration;

    public static bool IsInTurnEndHook => _turnEndHookDepth > 0;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    internal static void EnterTurnEndScope() => _turnEndHookDepth++;

    internal static void ForceExitTurnEndScope()
    {
        _turnEndHookDepth = Math.Max(0, _turnEndHookDepth - 1);
    }

    internal static void ResetTurnEndScope()
    {
        _turnEndHookDepth = 0;
        _turnEndScopeGeneration++;
    }

    internal static async Task ExitTurnEndScopeWhenCompleted(Task? task)
    {
        int generation = _turnEndScopeGeneration;
        try
        {
            if (task != null)
                await task;
        }
        finally
        {
            if (_turnEndScopeGeneration == generation)
                ForceExitTurnEndScope();
        }
    }

    public override bool TryModifyPowerAmountReceived(
        PowerModel canonicalPower,
        Creature target,
        decimal amount,
        Creature? applier,
        out decimal modifiedAmount)
    {
        if (!IsInTurnEndHook ||
            Owner == null ||
            target != Owner ||
            amount != -1m ||
            applier != null ||
            canonicalPower == null ||
            canonicalPower.Id == Id ||
            ReferenceEquals(canonicalPower, this))
        {
            modifiedAmount = amount;
            return false;
        }

        PowerModel live = canonicalPower.IsMutable
            ? canonicalPower
            : (target.GetPower(canonicalPower.Id) ?? canonicalPower);
        if (live.Amount <= 1)
        {
            modifiedAmount = amount;
            return false;
        }

        int decrement = Math.Min(live.Amount, TurnEndDecrementAmount);
        modifiedAmount = -decrement;
        return true;
    }

    public override Task AfterModifyingPowerAmountReceived(PowerModel power)
    {
        Flash();
        return Task.CompletedTask;
    }
}
