using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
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

    public override bool PassesCustomUsabilityCheck
    {
        get
        {
            if (!IsMutable)
                return true;

            Player? owner = Owner;
            if (owner is null)
                return true;

            // In multiplayer the potion can be thrown at an ally whose Hand may hold Status/Curse cards.
            if (owner.RunState?.Players.Count > 1)
                return true;

            if (!CombatManager.Instance.IsInProgress || owner.PlayerCombatState is null)
                return false;

            return PileType.Hand.GetPile(owner).Cards.Any(IsEligibleStatusOrCurse);
        }
    }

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

    /// <summary>
    /// Matches canonical Status/Curse cards as well as third-party modded cards that identify as
    /// Status/Curse via <see cref="CardModel.Rarity"/> or Status/Curse card pools even when
    /// <see cref="CardModel.Type"/> was left as another value.
    /// </summary>
    public static bool IsEligibleStatusOrCurse(CardModel? card)
    {
        if (card is null)
            return false;

        if (card.Type is CardType.Status or CardType.Curse)
            return true;

        if (card.Rarity is CardRarity.Status or CardRarity.Curse)
            return true;

        if (ModelDb.CardPool<StatusCardPool>().AllCardIds.Contains(card.Id) ||
            ModelDb.CardPool<CurseCardPool>().AllCardIds.Contains(card.Id))
        {
            return true;
        }

        try
        {
            return card.VisualCardPool is StatusCardPool or CurseCardPool;
        }
        catch (Exception)
        {
            return false;
        }
    }

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        if (target.Player is not { } targetPlayer)
            return;

        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);
        var prompt = SelectionScreenPrompt;
        DynamicVars.AddTo(prompt);
        CardSelectorPrefs prefs = new(prompt, 0, DynamicVars.Cards.IntValue);
        List<CardModel> selected = (await CardSelectCmd.FromHand(
            choiceContext,
            targetPlayer,
            prefs,
            IsEligibleStatusOrCurse,
            this)).ToList();

        foreach (CardModel card in selected)
        {
            if (CombatManager.Instance.IsOverOrEnding || !target.IsAlive)
                break;

            if (card.Pile?.Type != PileType.Hand)
                continue;

            CardPileAddResult? result = await CardCmd.Exhaust(choiceContext, card);
            bool exhausted = result is { success: true }
                || card.Pile?.Type == PileType.Exhaust
                || card.HasBeenRemovedFromState
                || card.Pile?.Type != PileType.Hand;

            if (exhausted && target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await CreatureCmd.GainBlock(target, DynamicVars.Block, null);
            }
        }
    }
}
