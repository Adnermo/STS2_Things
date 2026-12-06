using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Platform;

namespace STS2_Things.Powers;

/// <summary>
/// 频蚀 (Static Taint) — 玩家在收音水母在场时打出能力牌后获得的持久个人减益。
/// 对标原版感染棱柱的 <c>TaintedPower</c> 与本模组 <see cref="ThingsLeechTaintPower"/>，
/// 但不会在敌方回合结束时清除：持有者每次受到任意存活 <see cref="ThingsRadioJellyfish"/>
/// 的受加成攻击时，额外受到等于层数的伤害，直至场上所有收音水母死亡或离场。
/// </summary>
public sealed class ThingsRadioStaticPower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override decimal OnModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target != Owner || !props.IsPoweredAttack())
            return 0m;
        if (dealer?.Monster is not ThingsRadioJellyfish || !dealer.IsAlive)
            return 0m;

        return Amount;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        RefreshJellyfishIntents();
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (ReferenceEquals(power, this))
            RefreshJellyfishIntents();
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        RefreshJellyfishIntents(oldOwner.CombatState);
        return Task.CompletedTask;
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (wasRemovalPrevented || creature.IsAlive || creature.Monster is not ThingsRadioJellyfish)
            return;

        if (Owner?.CombatState is not { } combatState || !Owner.IsAlive)
            return;

        if (!combatState.Enemies.Any(e => e != creature && e.IsAlive && e.Monster is ThingsRadioJellyfish) &&
            Owner.GetPower<ThingsRadioStaticPower>() == this)
        {
            await PowerCmd.Remove(this);
        }
    }

    private void RefreshJellyfishIntents(ICombatState? stateOverride = null)
    {
        ICombatState? combatState = stateOverride ?? Owner?.CombatState;
        if (combatState == null || CombatManager.Instance.IsOverOrEnding)
            return;

        foreach (Creature enemy in combatState.Enemies)
        {
            if (enemy.IsAlive && enemy.Monster is ThingsRadioJellyfish)
                Sts2VersionSeam.RefreshMonsterIntentsUi(enemy);
        }
    }
}
