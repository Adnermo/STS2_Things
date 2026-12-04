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
/// Innate boss trait on 贪婪巨著 (Greedy Tome): 【贪噬书页】.
/// Communicates the Colorless-card attack delivery and every-13th-card combat-only devour rule.
/// </summary>
public sealed class ThingsGreedyTomePower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.None;

    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Threshold", ThingsGreedyTome.DevourCardThreshold),
        new IntVar("StrengthGain", ThingsGreedyTome.BaseDevourStrengthGain),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<StrengthPower>()];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
            {
                RefreshDynamicVars();
            }
            return base.SmartDescriptionLocKey;
        }
    }

    public void ShowDevour()
    {
        if (IsMutable)
        {
            RefreshDynamicVars();
        }
        Flash();
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        RefreshDynamicVars();
        return Task.CompletedTask;
    }

    private void RefreshDynamicVars()
    {
        DynamicVars["Threshold"].BaseValue = ThingsGreedyTome.DevourCardThreshold;
        DynamicVars["StrengthGain"].BaseValue = ThingsGreedyTome.DevourStrengthGain;
    }
}
