using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Hooks;

namespace STS2_Things.Modifiers;

/// <summary>
/// Combat-state hook subscriber that applies per-encounter monster damage and block
/// stat scaling natively through <see cref="AbstractModel.ModifyDamageMultiplicative"/>
/// and <see cref="AbstractModel.ModifyBlockMultiplicative"/>.
/// </summary>
public sealed class ThingsMonsterStatScalingPolicy : ThingsModifierModel
{
    public override bool ShouldReceiveCombatHooks => true;

    public override LocString Title => new("settings_ui", "THINGS_CFG_STAT_SCALING_POLICY");

    public override LocString Description => new("settings_ui", "THINGS_CFG_STAT_SCALING_POLICY");

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer != null && dealer.Side == CombatSide.Enemy && props.IsPoweredAttack())
            return MonsterStatScalingHooks.GetCombatStatMultiplier(dealer.CombatState);

        return 1m;
    }

    public override decimal ModifyBlockMultiplicative(
        Creature target,
        decimal block,
        ValueProp props,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target != null &&
            (target.IsPrimaryEnemy || target.IsSecondaryEnemy) &&
            props.IsPoweredCardOrMonsterMoveBlock())
        {
            return MonsterStatScalingHooks.GetCombatStatMultiplier(target.CombatState);
        }

        return 1m;
    }
}
