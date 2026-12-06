using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 凝岩（Stone Regrowth，保留旧内部 ID THINGS_CAVE_GOD_AGING_POWER 以兼容旧存档）：
/// 击倒手臂使本体倒地并获得「磐岩护体」；该臂复原时，按当前最大生命值复利提高 20% 最大生命值。
/// 同时负责在本体存活时保留自身能力并阻止击倒手臂触发 Fatal。
/// </summary>
public sealed class ThingsCaveGodAgingPower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ThingsCaveGodAncientCorePower>()
    ];

    public override bool ShouldPowerBeRemovedAfterOwnerDeath() =>
        Owner?.Monster is not ThingsCaveGodHand { Body.IsDefeated: false };

    public override bool ShouldOwnerDeathTriggerFatal() =>
        Owner?.Monster is not ThingsCaveGodHand { Body.IsDefeated: false };

    public Task OnArmDowned()
    {
        if (Owner?.Monster is ThingsCaveGodHand { Body.IsDefeated: false })
            Flash();
        return Task.CompletedTask;
    }

    public void OnArmRecovered()
    {
        if (Owner?.Monster is ThingsCaveGodHand { Body.IsDefeated: false })
            Flash();
    }
}
