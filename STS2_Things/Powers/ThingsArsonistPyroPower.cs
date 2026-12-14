using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// Telegraph buff on 纵火者 (Arsonist): 【纵火狂】 (Pyromania).
/// Applied before each Ignite Hand turn (at combat start for Turn 1 and at the end of Turn 4's Flame Burst)
/// and removed once Ignite Hand executes.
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
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Exhaust))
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
