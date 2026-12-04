using System;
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
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Platform;

namespace STS2_Things.Potions;

/// <summary>
/// Common shared potion: Clear removable Afflictions from your Hand (preserving structural
/// <see cref="ThingsDeconstructed"/> fragments so original cards never strand outside combat),
/// reduce Weak, Frail, and Vulnerable by 2 each, and draw 1 card.
/// </summary>
public sealed class ThingsClarifyingTonic : ThingsPotionModel
{
    private const string DebuffReduceKey = "ReduceDebuff";
    private static readonly Color SplashTint = new("5de3dc");

    public override PotionRarity Rarity => PotionRarity.Common;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AnyPlayer;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(DebuffReduceKey, 2m),
        new CardsVar(1),
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<FrailPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        if (target.Player is not { } targetPlayer)
            return;

        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);
        ClearHandAfflictions(targetPlayer);

        decimal reduceAmount = DynamicVars[DebuffReduceKey].BaseValue;
        await ReduceDebuffIfPresent<WeakPower>(choiceContext, target, reduceAmount);
        await ReduceDebuffIfPresent<FrailPower>(choiceContext, target, reduceAmount);
        await ReduceDebuffIfPresent<VulnerablePower>(choiceContext, target, reduceAmount);

        if (CombatManager.Instance.IsOverOrEnding || !target.IsAlive)
            return;

        await Sts2VersionSeam.DrawWithoutBlockingOnOtherPlayers(
            choiceContext,
            DynamicVars.Cards.BaseValue,
            targetPlayer,
            this);
    }

    private static void ClearHandAfflictions(Player player)
    {
        List<CardModel> handCards = PileType.Hand.GetPile(player).Cards.ToList();
        bool hadAsciiEncoded = false;
        List<CardModel> clearedCards = [];

        foreach (CardModel card in handCards)
        {
            if (card.Affliction is not { } affliction)
                continue;

            // Deconstructed cards are live two-fragment splits holding the original card outside combat;
            // stripping the affliction marker would strand the original card permanently.
            if (affliction is ThingsDeconstructed)
                continue;

            if (affliction is ThingsAsciiEncoded)
                hadAsciiEncoded = true;

            CardCmd.ClearAffliction(card);
            clearedCards.Add(card);
        }

        if (hadAsciiEncoded || PileType.Hand.GetPile(player).Cards.Any(c => c.Affliction is ThingsAsciiEncoded))
            ThingsAsciiEncoded.SyncHandScaling(player, refreshVisuals: false);

        IEnumerable<CardModel> cardsToRefresh = hadAsciiEncoded
            ? PileType.Hand.GetPile(player).Cards
            : clearedCards;
        foreach (CardModel card in cardsToRefresh)
        {
            card.InvokeEnergyCostChanged();
            Sts2VersionSeam.InvokeCardKeywordsChanged(card);
            if (NCard.FindOnTable(card) is { } cardNode && GodotObject.IsInstanceValid(cardNode))
                cardNode.UpdateVisuals(cardNode.DisplayingPile, CardPreviewMode.Normal);
        }
    }

    private static async Task ReduceDebuffIfPresent<TPower>(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal reduceAmount)
        where TPower : PowerModel
    {
        if (CombatManager.Instance.IsOverOrEnding || !target.IsAlive || reduceAmount <= 0m)
            return;

        if (target.GetPower<TPower>() is not { Amount: > 0 } power)
            return;

        decimal clampedDelta = -Math.Min(reduceAmount, power.Amount);
        await PowerCmd.ModifyAmount(choiceContext, power, clampedDelta, null, null);
    }
}
