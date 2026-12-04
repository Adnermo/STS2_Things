using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Core.Models;

namespace STS2_Things.Cards;

/// <summary>
/// 整顿 — Silent Uncommon Skill
/// 1费，抽1张牌，从抽牌堆选择1张牌丢弃；若丢弃的牌带有奇巧则触发其奇巧；消耗。
/// 强化：去掉消耗。
/// </summary>
public sealed class ThingsPackUp : ThingsCardModel
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Exhaust];

    protected override List<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Sly)
    ];

    public ThingsPackUp()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 抽1张牌
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);

        // 从抽牌堆选择牌丢弃；原生 CardCmd.Discard 仅对来自手牌的奇巧牌触发自动打出，
        // 这里记录来自非手牌且本回合带有奇巧的牌，在丢弃结算后按原生 AutoPlayType.SlyDiscard 触发奇巧。
        var drawPile = PileType.Draw.GetPile(Owner);
        if (drawPile.Cards.Count == 0)
        {
            return;
        }

        List<CardModel> selectedCards = (await CardSelectCmd.FromCombatPile(
            prefs: new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, DynamicVars.Cards.IntValue),
            context: choiceContext,
            pile: drawPile,
            player: Owner)).ToList();

        if (selectedCards.Count == 0)
        {
            return;
        }

        List<CardModel> slyCards = selectedCards
            .Where(card => card.Pile?.Type != PileType.Hand && card.IsSlyThisTurn)
            .ToList();

        await CardCmd.Discard(choiceContext, selectedCards);

        foreach (CardModel slyCard in slyCards)
        {
            if (CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead)
            {
                break;
            }

            if (!slyCard.HasBeenRemovedFromState && slyCard.Pile?.Type != PileType.Exhaust)
            {
                await CardCmd.AutoPlay(choiceContext, slyCard, null, AutoPlayType.SlyDiscard);
            }
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}
