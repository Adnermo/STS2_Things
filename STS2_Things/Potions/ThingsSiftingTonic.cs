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
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Potions;

/// <summary>
/// Common shared potion: Choose up to 3 Status or Curse cards in your Hand and Exhaust them.
/// Gain 5 Block for each card Exhausted.
/// </summary>
public sealed class ThingsSiftingTonic : ThingsPotionModel
{
    private static readonly Color SplashTint = new("56d8a2");

    public override PotionRarity Rarity => PotionRarity.Common;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AnyPlayer;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3),
        new BlockVar(5m, ValueProp.Unpowered),
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HoverTipFactory.Static(StaticHoverTip.Block),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        if (target.Player is not { } targetPlayer)
            return;

        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);
        CardSelectorPrefs prefs = new(SelectionScreenPrompt, 0, DynamicVars.Cards.IntValue);
        List<CardModel> selected = (await CardSelectCmd.FromHand(
            choiceContext,
            targetPlayer,
            prefs,
            static card => card.Type is CardType.Status or CardType.Curse,
            this)).ToList();

        int exhaustedCount = 0;
        foreach (CardModel card in selected)
        {
            if (card.Pile?.Type != PileType.Hand)
                continue;

            if (await CardCmd.Exhaust(choiceContext, card) is { success: true })
                exhaustedCount++;
        }

        if (exhaustedCount > 0 && target.IsAlive)
        {
            await CreatureCmd.GainBlock(
                target,
                exhaustedCount * DynamicVars.Block.BaseValue,
                DynamicVars.Block.Props,
                null);
        }
    }
}
