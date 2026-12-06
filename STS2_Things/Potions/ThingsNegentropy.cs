using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;

namespace STS2_Things.Potions;

/// <summary>
/// Rare shared potion: Transform all cards in your Hand into random class cards
/// (across all unlocked character pools) or Upgraded random class cards (50% per card).
/// </summary>
public sealed class ThingsNegentropy : ThingsPotionModel
{
    private static readonly Color SplashTint = new("66b8ff");

    public override PotionRarity Rarity => PotionRarity.Rare;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AnyPlayer;

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Transform),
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

        // Exclude structural ThingsDeconstructed fragments: CardCmd.Transform does not trigger
        // AfterCardChangedPiles for replaced cards, which would strand the original card outside combat.
        List<CardModel> handCards = PileType.Hand
            .GetPile(targetPlayer)
            .Cards
            .Where(static card => card is { IsTransformable: true } && card.Affliction is not ThingsDeconstructed)
            .ToList();
        if (handCards.Count == 0)
            return;

        List<CardModel> unlockedClassCards = targetPlayer.UnlockState.CharacterCardPools
            .SelectMany(pool => pool.GetUnlockedCards(
                targetPlayer.UnlockState,
                targetPlayer.RunState.CardMultiplayerConstraint))
            .ToList();
        List<CardModel> combatClassCards = CardFactory.FilterForCombat(unlockedClassCards).ToList();
        if (combatClassCards.Count == 0)
            return;

        Rng rng = targetPlayer.RunState.Rng.CombatCardGeneration;
        List<CardTransformation> transformations = new(handCards.Count);
        foreach (CardModel original in handCards)
        {
            List<CardModel> candidates = combatClassCards
                .Where(card => card.Id != original.Id)
                .ToList();
            if (candidates.Count == 0)
                candidates = combatClassCards;

            CardModel? replacement = CardFactory
                .GetForCombat(targetPlayer, candidates, 1, rng)
                .FirstOrDefault();
            if (replacement is null)
                continue;

            if (rng.NextBool() && replacement.IsUpgradable)
            {
                CardCmd.Upgrade(replacement);
            }

            transformations.Add(new CardTransformation(original, replacement));
        }

        if (transformations.Count > 0)
        {
            await CardCmd.Transform(transformations, null);
        }
    }
}
