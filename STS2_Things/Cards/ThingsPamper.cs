using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Core.Models;

namespace STS2_Things.Cards;

/// <summary>
/// 呵护 (Pamper) — Necrobinder Common Skill.
/// 1费。给予自身 2 层灾厄，召唤 7（升级：8）。
/// </summary>
public sealed class ThingsPamper : ThingsCardModel
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<DoomPower>(2m),
        new SummonVar(7m),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<DoomPower>(),
        HoverTipFactory.Static(StaticHoverTip.SummonDynamic, DynamicVars.Summon),
    ];

    public ThingsPamper()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(
            Owner.Creature,
            Necrobinder.GetSummonAnimIfApplicable(Owner.Character),
            Necrobinder.GetSummonDelayIfApplicable(Owner.Character));
        await PowerCmd.Apply<DoomPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars.Doom.BaseValue,
            Owner.Creature,
            this);
        await OstyCmd.Summon(choiceContext, Owner, DynamicVars.Summon.BaseValue, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Summon.UpgradeValueBy(1m);
    }
}
