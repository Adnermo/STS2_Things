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
using STS2_Things.Core.Models;

namespace STS2_Things.Potions;

/// <summary>
/// Silent rare potion: Choose 1 card in Hand, add Sly to it for the rest of combat, and immediately discard it.
/// </summary>
public sealed class ThingsSleightInk : ThingsPotionModel
{
    private static readonly Color SplashTint = new("328a7a");

    public override PotionRarity Rarity => PotionRarity.Rare;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AnyPlayer;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1),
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
        var prompt = SelectionScreenPrompt;
        DynamicVars.AddTo(prompt);
        CardSelectorPrefs prefs = new(prompt, DynamicVars.Cards.IntValue);
        // Intentionally allows cards that already have Sly (or single-turn Sly): matching localization,
        // selecting them upgrades temporary Sly to combat-long Sly and immediately discards them to trigger Sly.
        List<CardModel> selected = (await CardSelectCmd.FromHand(
            choiceContext,
            targetPlayer,
            prefs,
            static card => !card.Keywords.Contains(CardKeyword.Unplayable),
            this)).ToList();
        if (selected.Count == 0)
            return;

        foreach (CardModel card in selected)
        {
            CardCmd.ApplyKeyword(card, CardKeyword.Sly);
        }

        await CardCmd.Discard(choiceContext, selected);
    }
}
