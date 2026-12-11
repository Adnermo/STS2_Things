using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Cards;

/// <summary>
/// 灵魂掠夺 (Soul Plunder) — Necrobinder Uncommon Attack.
/// 2费。造成 8（升级：11）点伤害，召唤等量于所造成伤害的数值（对标原版《拳斗》：TotalDamage + OverkillDamage）。
/// </summary>
public sealed class ThingsSoulPlunder : ThingsCardModel
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.SummonStatic),
    ];

    public ThingsSoulPlunder()
        : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        AttackCommand attackCommand = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
        decimal summonAmount = attackCommand.Results
            .SelectMany(r => r)
            .Sum(r => r.TotalDamage + r.OverkillDamage);
        if (summonAmount > 0m && Owner.Creature.IsAlive)
        {
            await CreatureCmd.TriggerAnim(
                Owner.Creature,
                Necrobinder.GetSummonAnimIfApplicable(Owner.Character),
                Necrobinder.GetSummonDelayIfApplicable(Owner.Character));
            await OstyCmd.Summon(choiceContext, Owner, summonAmount, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
