using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 幼体沉睡 (Juvenile Slumber) — Opening dormancy power on <see cref="ThingsLagavulinHatchling"/>.
/// Mirrors vanilla <see cref="AsleepPower"/> semantics without boss-only casts or boss music transitions:
/// - Sleeps up to <c>Amount</c> (2) turns while curled 100% inside its shell with <see cref="PlatingPower"/>.
/// - Taking unblocked damage (<c>UnblockedDamage &gt; 0</c>) strips <see cref="PlatingPower"/>, immediately
///   awakens the hatchling, and stuns it for 1 turn before transitioning to <c>DROWSY_PINCH_MOVE</c>.
/// - Surviving to natural countdown 0 strips <see cref="PlatingPower"/> in <see cref="BeforeSideTurnEndVeryEarly"/>
///   and wakes it at enemy turn end WITHOUT stun, queueing <c>DROWSY_PINCH_MOVE</c> immediately next turn.
/// </summary>
public sealed class ThingsJuvenileSleepPower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlatingPower>(),
    ];

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (!IsMutable || target != Owner || result.UnblockedDamage <= 0)
            return;

        if (Owner is not { IsAlive: true } owner || CombatManager.Instance.IsOverOrEnding)
            return;

        if (owner.GetPower<PlatingPower>() is { } plating)
        {
            await PowerCmd.Remove(plating);
        }

        if (owner.Monster is ThingsLagavulinHatchling hatchling)
        {
            await hatchling.WakeFromDamageAsync();
            await CreatureCmd.Stun(owner, hatchling.WakeUpMove, ThingsLagavulinHatchling.DrowsyPinchMoveId);
        }

        if (owner.Powers.Contains(this))
        {
            await PowerCmd.Remove(this);
        }
    }

    public override async Task BeforeSideTurnEndVeryEarly(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!IsMutable || Owner is not { IsAlive: true } owner)
            return;

        if (participants.Contains(owner) && Amount <= 1 && owner.GetPower<PlatingPower>() is { } plating)
        {
            await PowerCmd.Remove(plating);
        }
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!IsMutable || Owner is not { IsAlive: true } owner || !participants.Contains(owner))
            return;

        await PowerCmd.Decrement(this);
        if (Amount <= 0 && owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            if (owner.Monster is ThingsLagavulinHatchling hatchling)
            {
                await hatchling.WakeUpMove(Array.Empty<Creature>());
            }
        }
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (IsMutable && oldOwner is { IsAlive: true, Monster: ThingsLagavulinHatchling hatchling } && !hatchling.IsAwake)
        {
            hatchling.StopSleepingVfx();
            hatchling.IsAwake = true;
            hatchling.SyncIdleVisuals();
        }

        return base.AfterRemoved(oldOwner);
    }
}
