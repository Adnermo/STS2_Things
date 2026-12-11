using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 绿灯行 (Green Signal) — Active signal stance on <see cref="ThingsFoghornSignalman"/> on Green turns.
/// Tracks TOTAL damage dealt to the Signalman before he acts (unblocked + blocked;
/// Orbs, Poison ticks at enemy turn start, Osty, and Forged Blades all count!). Reaching <see cref="PowerModel.Amount"/>
/// (multiplayer-scaled natively via <see cref="ShouldScaleInMultiplayer"/>) immediately downgrades
/// his heavy ram (<c>27/32 + Weak</c>) to a lighter passing whistle (<c>16/19</c>, no Weak)!
/// </summary>
public sealed class ThingsGreenSignalPower : ThingsPowerModel
{
    private static readonly Color ClearedAmountLabelColor = new("7AE6B0");

    private int _damageDealtThisTurn;
    private bool _clearedThisTurn;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => true;

    public bool IsClearedThisTurn => _clearedThisTurn;

    public int DamageDealtThisTurn => _damageDealtThisTurn;

    public override int DisplayAmount =>
        IsMutable ? Math.Max(0, Amount - _damageDealtThisTurn) : ThingsFoghornSignalman.BaseGreenThreshold;

    public override Color AmountLabelColor =>
        _clearedThisTurn ? ClearedAmountLabelColor : _normalAmountLabelColor;

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
                UpdateDynamicVars();
            return _clearedThisTurn
                ? "THINGS_GREEN_SIGNAL_POWER.clearedDescription"
                : base.SmartDescriptionLocKey;
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Remaining", ThingsFoghornSignalman.BaseGreenThreshold),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        new IHoverTip[]
        {
            HoverTipFactory.FromPower<WeakPower>(),
            HoverTipFactory.FromPower<ThingsRedSignalPower>(),
        }.DistinctBy(static tip => tip.Id);

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _damageDealtThisTurn = 0;
        _clearedThisTurn = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _damageDealtThisTurn = 0;
        _clearedThisTurn = false;
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player)
        {
            _damageDealtThisTurn = 0;
            _clearedThisTurn = false;
            UpdateDynamicVars();
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != Owner || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding || ExternalCombatSimulationGuard.IsActive(Owner))
            return;

        if (_clearedThisTurn)
            return;

        if (Owner.Monster is not ThingsFoghornSignalman signalman || signalman.IsPerformingMove || signalman.IsRedSignal)
            return;

        int totalDealt = Math.Max(0, result.UnblockedDamage) + Math.Max(0, result.BlockedDamage);
        if (totalDealt <= 0)
            return;

        _damageDealtThisTurn += totalDealt;
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();

        if (_damageDealtThisTurn >= Amount)
        {
            _clearedThisTurn = true;
            UpdateDynamicVars();
            InvokeDisplayAmountChanged();
            Flash();
            await signalman.DowngradeGreenMoveAsync();
        }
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

        DynamicVars["Remaining"].BaseValue = DisplayAmount;
    }
}
