using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 闯红灯 (Signal Violation) — Escalating red-light penalty stacked on <see cref="ThingsFoghornSignalman"/>
/// whenever players play Attack cards during <see cref="ThingsRedSignalPower"/>.
/// Caps at <see cref="ThingsFoghornSignalman.MaxViolationStacks"/> (4 stacks); each stack adds
/// +4 (A9: +5) damage to his upcoming <c>RED_HORN_MOVE</c>, then clears cleanly after he blasts!
/// </summary>
public sealed class ThingsSignalViolationPower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override int DisplayAmount =>
        IsMutable ? Math.Clamp(Amount, 0, ThingsFoghornSignalman.MaxViolationStacks) : 1;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("TotalBonus", ThingsFoghornSignalman.BaseViolationBonusPerStack),
        new IntVar("MaxStacks", ThingsFoghornSignalman.MaxViolationStacks),
    ];

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    internal void RefreshDisplay()
    {
        if (!IsMutable)
            return;

        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        ThingsFoghornSignalman? signalman = Owner?.Monster as ThingsFoghornSignalman;
        int perStack = signalman?.ViolationBonusPerStack ?? ThingsFoghornSignalman.BaseViolationBonusPerStack;
        int clamped = Math.Clamp(Amount, 0, ThingsFoghornSignalman.MaxViolationStacks);
        DynamicVars["TotalBonus"].BaseValue = clamped * perStack;
        DynamicVars["MaxStacks"].BaseValue = ThingsFoghornSignalman.MaxViolationStacks;
    }
}
