using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Cards;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 餐桌礼仪 (Table Manners) — Innate countdown power on <see cref="ThingsDiningCarWaiter"/>.
/// Starts at <see cref="ThingsDiningCarWaiter.GetTabThreshold"/> (<c>calm * 3 + 1</c>, where
/// <c>calm = ceil(livingPlayers / 2)</c>: 1P/2P: 4, 3P/4P: 7, 5P/6P: 10, 7P/8P: 13)
/// and counts down each time any player plays a <see cref="ThingsDiningDishCard"/>:
/// - Tasting at least <see cref="RequiredDishesToCalm"/> dishes (1 in 1P/2P, <c>ceil(livingPlayers / 2)</c>
///   in 3P+) during a player turn immediately calms an outraged Waiter, bowing and downgrading its
///   telegraphed <c>SCALDING_OUTRAGE_MOVE</c> live into a polite course move.
/// - Finishing the full tab triggers <c>BillPending</c>, pulsing red at 0 and snapping the Waiter's
///   intent immediately to <c>PRESENT_THE_BILL_MOVE</c>; executing the Bill resets the countdown.
/// </summary>
public sealed class ThingsTableMannersPower : ThingsPowerModel
{
    private int _dishesEatenThisTurn;
    private bool _billPending;
    private bool _isPulsing;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool AllowNegative => false;

    public override bool ShouldScaleInMultiplayer => false;

    public int DishesEatenThisTurn => _dishesEatenThisTurn;

    public bool BillPending => _billPending;

    public int RemainingDishesUntilBill =>
        IsMutable ? (_billPending ? 0 : Math.Max(0, Amount)) : ThingsDiningCarWaiter.BaseTabThreshold;

    public override int DisplayAmount => RemainingDishesUntilBill;

    public override Color AmountLabelColor =>
        IsMutable && _billPending ? _debuffAmountLabelColor : _normalAmountLabelColor;

    public int RequiredDishesToCalm
    {
        get
        {
            if (!IsMutable || Owner == null || CombatState == null)
                return 1;
            int livingPlayers = Math.Max(1, CombatState.Players.Count(p => p.Creature.IsAlive));
            return ThingsDiningCarWaiter.ComputeRequiredDishesToCalm(livingPlayers);
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Threshold", ThingsDiningCarWaiter.BaseTabThreshold),
        new IntVar("OutrageDamage", ThingsDiningCarWaiter.BaseOutrageDamage),
        new IntVar("BillDamage", ThingsDiningCarWaiter.BaseBillDamage),
        new IntVar("BillBlock", ThingsDiningCarWaiter.BaseBillBlock),
        new IntVar("Remaining", ThingsDiningCarWaiter.BaseTabThreshold),
        new IntVar("EatenThisTurn", 0),
        new IntVar("CalmRequired", 1),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<StrengthPower>(),
    ];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
            {
                UpdateDynamicVars();
                if (_billPending)
                    return $"{Id.Entry}.billReadyDescription";
                if (_dishesEatenThisTurn >= RequiredDishesToCalm)
                    return $"{Id.Entry}.tastedDescription";
            }

            return base.SmartDescriptionLocKey;
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _dishesEatenThisTurn = 0;
        _billPending = false;
        _isPulsing = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (_isPulsing)
        {
            _isPulsing = false;
            StopPulsing();
        }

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
            _dishesEatenThisTurn = 0;
            UpdateDynamicVars();
        }

        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Player)
            return;

        _dishesEatenThisTurn = 0;
        UpdateDynamicVars();

        if (Owner != null && Owner.IsAlive && Owner.Monster is ThingsDiningCarWaiter waiter && waiter.CanServeDishes && waiter.IsOutraged)
        {
            await waiter.SyncOutrageStanceOnTurnStartAsync();
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatManager.Instance.IsOverOrEnding || Owner == null || Owner.IsDead)
            return;

        if (cardPlay.Card is not ThingsDiningDishCard || !cardPlay.IsFirstInSeries)
            return;

        if (Owner.Monster is not ThingsDiningCarWaiter waiter || !waiter.CanServeDishes)
            return;

        _dishesEatenThisTurn++;

        if (_billPending)
        {
            UpdateDynamicVars();
            return;
        }

        if (Amount > 1)
        {
            await PowerCmd.ModifyAmount(choiceContext, this, -1m, Owner, cardPlay.Card);
            UpdateDynamicVars();

            if (waiter.IsOutraged && _dishesEatenThisTurn >= RequiredDishesToCalm)
            {
                await waiter.OnDishTastedAsync();
            }
        }
        else
        {
            // Reaching the full dining tab keeps internal Amount at 1 so STS2 does not auto-remove
            // this counter power, while DisplayAmount drops to pulsing red 0 until Present the Bill resolves.
            _billPending = true;
            Flash();
            UpdateDynamicVars();
            SyncBillPulse();
            InvokeDisplayAmountChanged();
            await waiter.OnBillReadyAsync();
        }
    }

    /// <summary>
    /// Resets the dining tab back to full <paramref name="newThreshold"/> after
    /// <see cref="ThingsDiningCarWaiter"/> executes <c>PRESENT_THE_BILL_MOVE</c>.
    /// </summary>
    public async Task ResetTabAfterBillAsync(int newThreshold)
    {
        AssertMutable();
        _billPending = false;
        SyncBillPulse();

        int target = Math.Max(1, newThreshold);
        int delta = target - Amount;
        if (delta != 0 && Owner != null && Owner.IsAlive && Owner.Powers.Contains(this))
        {
            await PowerCmd.ModifyAmount(
                new ThrowingPlayerChoiceContext(),
                this,
                delta,
                Owner,
                null,
                silent: true);
        }

        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
    }

    private void SyncBillPulse()
    {
        if (_billPending && !_isPulsing)
        {
            _isPulsing = true;
            StartPulsing();
        }
        else if (!_billPending && _isPulsing)
        {
            _isPulsing = false;
            StopPulsing();
        }
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        ThingsDiningCarWaiter? waiter = Owner?.Monster as ThingsDiningCarWaiter;
        int threshold = waiter?.GetTabThreshold() ?? ThingsDiningCarWaiter.BaseTabThreshold;
        DynamicVars["Threshold"].BaseValue = threshold;
        DynamicVars["OutrageDamage"].BaseValue = waiter?.OutrageDamage ?? ThingsDiningCarWaiter.BaseOutrageDamage;
        DynamicVars["BillDamage"].BaseValue = waiter?.BillDamage ?? ThingsDiningCarWaiter.BaseBillDamage;
        DynamicVars["BillBlock"].BaseValue = waiter?.BillBlock ?? ThingsDiningCarWaiter.BaseBillBlock;
        DynamicVars["Remaining"].BaseValue = RemainingDishesUntilBill;
        DynamicVars["EatenThisTurn"].BaseValue = _dishesEatenThisTurn;
        DynamicVars["CalmRequired"].BaseValue = RequiredDishesToCalm;
    }
}
