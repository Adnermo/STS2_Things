using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 硕果累累 (Ripe Jaxfruits) — 闪光贾克斯树（ThingsSnappingJaxtree）组合技第 1 回合结实标记。
/// 不可震落：下回合古木必定通过枝干将枝头硕果吸成干瘪并全额吸收汁液，回复生命并获得永久力量。
/// </summary>
public sealed class ThingsRipeJaxfruitPower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("HealAmount", ThingsSnappingJaxtree.BaseCrushHeal),
        new IntVar("StrengthAmount", ThingsSnappingJaxtree.BaseCrushStrength),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
    ];

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        RefreshDisplay();
        return Task.CompletedTask;
    }

    public void RefreshDisplay()
    {
        if (!IsMutable || Owner?.Monster is not ThingsSnappingJaxtree jaxtree)
            return;

        DynamicVars["HealAmount"].BaseValue = jaxtree.CrushHealAmount;
        DynamicVars["StrengthAmount"].BaseValue = jaxtree.CrushStrengthAmount;
        InvokeDisplayAmountChanged();
    }
}
