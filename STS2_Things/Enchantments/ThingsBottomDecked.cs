using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace STS2_Things.Enchantments;

/// <summary>
/// Lead-Clipped (沉铅): native mirror of vanilla <see cref="MegaCrit.Sts2.Core.Models.Enchantments.PerfectFit"/>.
/// On each combat's initial deck shuffle, places this card at the bottom of your Draw Pile.
/// Granted by 「老千的洗牌台 / The Stacked Deck」 (<see cref="Events.ThingsStackedDeck"/>).
/// </summary>
public sealed class ThingsBottomDecked : EnchantmentModel
{
    public override bool HasExtraCardText => true;

    public override bool CanEnchant(CardModel card) =>
        base.CanEnchant(card) && !card.Keywords.Contains(CardKeyword.Innate);

    public override void ModifyShuffleOrder(Player player, List<CardModel> cards, bool isInitialShuffle)
    {
        if (isInitialShuffle && HasCard && cards.Contains(Card))
        {
            cards.Remove(Card);
            cards.Add(Card);
        }
    }
}
