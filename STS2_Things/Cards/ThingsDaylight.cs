using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Platform;

namespace STS2_Things.Cards;

/// <summary>
/// Event Colorless Attack from 日月双讲台 (Twin Celestial Lecterns): 「白昼 / Daylight」.
/// 1E: Deal 12 (16+) damage. If the previous card you played this turn was a Skill, gain 1 Energy and draw 1 card.
/// </summary>
public sealed class ThingsDaylight : ThingsCardModel
{
    public const int BaseDamage = 12;
    public const int UpgradeDamage = 4;
    public const int BonusEnergy = 1;
    public const int BonusDraw = 1;

    private bool _triggeredForCurrentPlaySequence;

    public ThingsDaylight()
        : base(1, CardType.Attack, CardRarity.Event, TargetType.AnyEnemy)
    {
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _triggeredForCurrentPlaySequence = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(BaseDamage, ValueProp.Move),
        new EnergyVar(BonusEnergy),
        new CardsVar(BonusDraw),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [EnergyHoverTip];

    private bool PreviousCardWasSkill
    {
        get
        {
            if (CombatState == null)
                return false;

            CardPlayFinishedEntry? last = CombatManager.Instance.History.CardPlaysFinished
                .LastOrDefault(e => e.HappenedThisTurn(CombatState) && Sts2VersionSeam.GetCardPlayActor(e.CardPlay) == Owner);
            return last?.CardPlay.Card.Type == CardType.Skill;
        }
    }

    protected override bool ShouldGlowGoldInternal => PreviousCardWasSkill;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        if (cardPlay.PlayIndex == 0)
        {
            _triggeredForCurrentPlaySequence = PreviousCardWasSkill;
        }

        bool triggered = _triggeredForCurrentPlaySequence;

        await AttackFromCard(DynamicVars.Damage.BaseValue, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (triggered)
        {
            await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(UpgradeDamage);
    }
}
