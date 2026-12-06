using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// Innate trait on 纵火者 (Arsonist): 【纵火引燃】 (Pyromania).
/// Communicates the 3-tick Aflame hand-ignition rule and Burn discard-pile pressure.
/// </summary>
public sealed class ThingsArsonistPyroPower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.None;

    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Ticks", ThingsArsonist.EmberTickCount),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsAflame>(ThingsArsonist.EmberTickCount)
            .Append(HoverTipFactory.FromPower<ThingsArsonistEmberPower>())
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Exhaust))
            .Append(HoverTipFactory.FromCard<Burn>())
            .DistinctBy(static tip => tip.Id);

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

    public void ShowIgnite()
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
        DynamicVars["Ticks"].BaseValue = ThingsArsonist.EmberTickCount;
    }
}
