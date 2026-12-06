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
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Platform;

namespace STS2_Things.Cards;

/// <summary>
/// Event Colorless Skill from 日月双讲台 (Twin Celestial Lecterns): 「长夜 / Nightfall」.
/// 1E: Gain 10 (14+) Block. If the previous card you played this turn was an Attack, draw 1 card and gain 1 Blur.
/// </summary>
public sealed class ThingsNightfall : ThingsCardModel
{
    public const int BaseBlock = 10;
    public const int UpgradeBlock = 4;
    public const int BonusDraw = 1;
    public const int BonusBlur = 1;

    private bool _triggeredForCurrentPlaySequence;

    public ThingsNightfall()
        : base(1, CardType.Skill, CardRarity.Event, TargetType.Self)
    {
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _triggeredForCurrentPlaySequence = false;
    }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(BaseBlock, ValueProp.Move),
        new CardsVar(BonusDraw),
        new PowerVar<BlurPower>(BonusBlur),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<BlurPower>()];

    private bool PreviousCardWasAttack
    {
        get
        {
            if (CombatState == null)
                return false;

            CardPlayFinishedEntry? last = CombatManager.Instance.History.CardPlaysFinished
                .LastOrDefault(e => e.HappenedThisTurn(CombatState) && Sts2VersionSeam.GetCardPlayActor(e.CardPlay) == Owner);
            return last?.CardPlay.Card.Type == CardType.Attack;
        }
    }

    protected override bool ShouldGlowGoldInternal => PreviousCardWasAttack;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.PlayIndex == 0)
        {
            _triggeredForCurrentPlaySequence = PreviousCardWasAttack;
        }

        bool triggered = _triggeredForCurrentPlaySequence;

        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (triggered)
        {
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
            await PowerCmd.Apply<BlurPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars["BlurPower"].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(UpgradeBlock);
    }
}
