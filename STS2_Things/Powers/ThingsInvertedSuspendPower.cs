using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

/// <summary>
/// 倒悬 (Inverted Suspend) — innate Bloodwing Moth buff.
/// Each turn, the first damage this creature receives is reduced by 50%.
/// Resets at the start of each player turn so card hover previews reflect the
/// active 50% reduction until the first incoming hit consumes it for the turn.
/// </summary>
public sealed class ThingsInvertedSuspendPower : ThingsPowerModel
{
    public const decimal DamageMultiplier = 0.5m;

    private bool _triggeredThisTurn;
    private bool _reducedCurrentHit;

    public bool HasTriggeredThisTurn => _triggeredThisTurn;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _triggeredThisTurn = false;
        _reducedCurrentHit = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _triggeredThisTurn = false;
        _reducedCurrentHit = false;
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
            _triggeredThisTurn = false;
            _reducedCurrentHit = false;
        }
        return Task.CompletedTask;
    }

    protected override decimal OnModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (!_triggeredThisTurn && target == Owner && amount > 0m)
        {
            return DamageMultiplier;
        }

        return 1m;
    }

    public override Task BeforeDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target == Owner)
        {
            _reducedCurrentHit = !_triggeredThisTurn && amount > 0m;
        }
        return Task.CompletedTask;
    }

    public override Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != Owner)
            return Task.CompletedTask;

        bool wasReduced = _reducedCurrentHit;
        _reducedCurrentHit = false;

        if (!_triggeredThisTurn &&
            (result.TotalDamage > 0 || result.BlockedDamage > 0 || result.OverkillDamage > 0 || wasReduced))
        {
            _triggeredThisTurn = true;
            Flash();
        }

        return Task.CompletedTask;
    }
}
