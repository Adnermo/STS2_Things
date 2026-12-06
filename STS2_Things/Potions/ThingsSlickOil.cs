using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Core.Models;

namespace STS2_Things.Potions;

/// <summary>
/// Silent uncommon potion: Give up to 2 cards in hand Sly this turn, then discard up to 2 cards and draw that many.
/// </summary>
public sealed class ThingsSlickOil : ThingsPotionModel
{
    private static readonly Color SplashTint = new("28a885");

    public override PotionRarity Rarity => PotionRarity.Uncommon;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AnyPlayer;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2),
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Sly),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        if (target.Player is not { } targetPlayer)
            return;

        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);
        int maxCount = DynamicVars.Cards.IntValue;

        var slyPrompt = SelectionScreenPrompt;
        DynamicVars.AddTo(slyPrompt);
        var slyPrefs = new CardSelectorPrefs(slyPrompt, 0, maxCount);
        IEnumerable<CardModel> slyChosen = await CardSelectCmd.FromHand(
            choiceContext,
            targetPlayer,
            slyPrefs,
            static card => !card.IsSlyThisTurn && !card.Keywords.Contains(CardKeyword.Unplayable),
            this);
        foreach (CardModel card in slyChosen)
        {
            CardCmd.ApplySingleTurnSly(card);
        }

        // Finalize Step 1's hand selection before opening Step 2 so NPlayerHand returns
        // SelectedHandCardContainer cards to CardHolderContainer and unsubscribes Step 1's listener.
        InvokeExecutionFinished();

        var discardPrompt = new LocString("potions", Id.Entry + ".discardSelectionPrompt");
        DynamicVars.AddTo(discardPrompt);
        var discardPrefs = new CardSelectorPrefs(discardPrompt, 0, maxCount);
        List<CardModel> toDiscard = (await CardSelectCmd.FromHandForDiscard(
            choiceContext,
            targetPlayer,
            discardPrefs,
            null,
            this)).ToList();
        if (toDiscard.Count > 0)
        {
            await CardCmd.DiscardAndDraw(choiceContext, toDiscard, toDiscard.Count);
        }
    }
}
