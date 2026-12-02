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
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Core.Models;

namespace STS2_Things.Potions;

/// <summary>
/// Uncommon shared potion: Choose a card in your Exhaust pile and put it into your Hand.
/// </summary>
public sealed class ThingsCinderJar : ThingsPotionModel
{
    private static readonly Color SplashTint = new("e89248");

    public override PotionRarity Rarity => PotionRarity.Uncommon;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AnyPlayer;

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        if (target.Player is not { } targetPlayer)
            return;

        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);
        CardModel? card = (await CardSelectCmd.FromCombatPile(
            choiceContext,
            PileType.Exhaust.GetPile(targetPlayer),
            targetPlayer,
            new CardSelectorPrefs(SelectionScreenPrompt, 1))).FirstOrDefault();
        if (card is not null)
        {
            await CardPileCmd.Add(card, PileType.Hand);
        }
    }
}
