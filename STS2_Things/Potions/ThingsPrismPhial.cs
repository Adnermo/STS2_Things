using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;

namespace STS2_Things.Potions;

/// <summary>
/// Rare shared potion: Choose a card in your Hand and add 2 copies of it with Exhaust and Ethereal into your Hand.
/// </summary>
public sealed class ThingsPrismPhial : ThingsPotionModel
{
    private static readonly Color SplashTint = new("b582ff");

    public override PotionRarity Rarity => PotionRarity.Rare;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AnyPlayer;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2),
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HoverTipFactory.FromKeyword(CardKeyword.Ethereal),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        if (target.Player is not { } targetPlayer ||
            CombatManager.Instance.IsOverOrEnding ||
            !CombatManager.Instance.IsInProgress)
        {
            return;
        }

        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);
        // Exclude structural ThingsDeconstructed fragments so cloning never creates orphaned dead fragments.
        // CardSelectCmd.FromHand returns empty (and still balances SignalPlayerChoiceBegun/Ended) when no cards match.
        CardModel? selected = (await CardSelectCmd.FromHand(
            choiceContext,
            targetPlayer,
            new CardSelectorPrefs(SelectionScreenPrompt, 1),
            filter: static card => card.Affliction is not ThingsDeconstructed,
            source: this)).FirstOrDefault();
        if (selected is null ||
            CombatManager.Instance.IsOverOrEnding ||
            !CombatManager.Instance.IsInProgress)
        {
            return;
        }

        int copyCount = DynamicVars.Cards.IntValue;
        if (copyCount <= 0)
            return;

        List<CardModel> clones = new(copyCount);
        for (int i = 0; i < copyCount; i++)
        {
            CardModel clone = selected.CreateClone();
            CardCmd.ApplyKeyword(clone, CardKeyword.Exhaust, CardKeyword.Ethereal);
            clones.Add(clone);
        }

        await CardPileCmd.AddGeneratedCardsToCombat(clones, PileType.Hand, Owner);
    }
}
