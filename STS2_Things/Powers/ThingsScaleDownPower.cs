using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

/// <summary>
///     缩小 — 玩家 Debuff，每层缩 1%，伤害减 1%
///     模仿 ShrinkPower，支持层数叠加
/// </summary>
public sealed class ThingsScaleDownPower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new[] { new DynamicVar("PercentPerStack", 1m) };

    public float VisualScaleFactor =>
        Amount <= 0
            ? 1f
            : (float)Math.Pow(1.0 - (double)DynamicVars["PercentPerStack"].BaseValue / 100.0, Amount);

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        ApplyScale();
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power == this) ApplyScale();
        return Task.CompletedTask;
    }

    public override Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        // 每回合开始时重新应用缩放，确保视觉与层数同步
        ApplyScale();
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        SafeScale(oldOwner, ThingsScaleUpPower.ComputeCombinedVisualScale(oldOwner));
        return Task.CompletedTask;
    }

    private void ApplyScale()
    {
        SafeScale(Owner, ThingsScaleUpPower.ComputeCombinedVisualScale(Owner));
    }

    private static void SafeScale(Creature creature, float target)
    {
        try
        {
            if (creature.IsMonster && creature.Monster is { CanChangeScale: false })
                return;

            var combatRoom = NCombatRoom.Instance;
            combatRoom?.GetCreatureNode(creature)?.ScaleTo(target, 0.75);
        }
        catch (ObjectDisposedException)
        {
            Log.Warn("[ThingsScaleDownPower] 尝试缩放已释放的战斗节点，忽略。");
        }
        catch (NullReferenceException)
        {
            // NCombatRoom 或节点可能已被释放，忽略。
        }
    }

    protected override decimal OnModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (Owner != dealer || !props.IsPoweredAttack())
            return 1m;
        return Math.Max(0m,
            (100m - DynamicVars["PercentPerStack"].BaseValue * Amount) / 100m);
    }
}
