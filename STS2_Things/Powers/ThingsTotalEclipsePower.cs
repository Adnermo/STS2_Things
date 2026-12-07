using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

/// <summary>
/// 日全食冕 (Total Eclipse) — Reactive solar-corona guard granted to 衔日食影兽 (Eclipse Devourer)
/// during Total Solar Eclipse. Grants Block equal to its stacks (5 A0 / 6 A8+) on every powered
/// Attack hit received (including hits absorbed by Block), rewarding heavy single hits over chip spam
/// without modifying player Block.
/// </summary>
public sealed class ThingsTotalEclipsePower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
    ];

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != Owner || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;
        if (Amount <= 0 || !props.IsPoweredAttack())
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}
