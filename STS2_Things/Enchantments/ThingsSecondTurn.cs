using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;

namespace STS2_Things.Enchantments;

/// <summary>
/// Sleeved (暗藏): native <see cref="EnchantmentModel"/> combining <see cref="ModifyShuffleOrder"/>
/// (places this card at the bottom of the initial shuffle so it avoids your Turn-1 opening hand)
/// with <see cref="BeforeHandDraw"/> on Turn 2 (places this card directly on top of your Draw Pile,
/// lifting from Discard if needed, so you draw it at the start of Turn 2).
/// Granted by 「老千的洗牌台 / The Stacked Deck」 (<see cref="Events.ThingsStackedDeck"/>).
/// </summary>
public sealed class ThingsSecondTurn : EnchantmentModel
{
    public const int TargetTurn = 2;

    private ICombatState? _pulledCombat;

    public override bool HasExtraCardText => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar("Turn", TargetTurn)];

    public override bool CanEnchant(CardModel card) =>
        base.CanEnchant(card) && !card.Keywords.Contains(CardKeyword.Innate);

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _pulledCombat = null;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _pulledCombat = null;
        return Task.CompletedTask;
    }

    public override void ModifyShuffleOrder(Player player, List<CardModel> cards, bool isInitialShuffle)
    {
        if (isInitialShuffle && HasCard && cards.Contains(Card))
        {
            cards.Remove(Card);
            cards.Add(Card);
        }
    }

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (!HasCard || Card.IsCanonical || player != Card.Owner || player.Creature.IsDead)
            return;

        int turn = player.PlayerCombatState?.TurnNumber ?? combatState.RoundNumber;
        if (turn != TargetTurn || ReferenceEquals(combatState, _pulledCombat))
            return;

        _pulledCombat = combatState;

        if (PileType.Hand.GetPile(player).Cards.Contains(Card))
            return;

        CardPile drawPile = PileType.Draw.GetPile(player);
        if (drawPile.Cards.Contains(Card))
        {
            drawPile.MoveToTopInternal(Card);
            drawPile.InvokeContentsChanged();
            return;
        }

        CardPile discardPile = PileType.Discard.GetPile(player);
        if (discardPile.Cards.Contains(Card))
            await CardPileCmd.Add(Card, drawPile, CardPilePosition.Top, skipVisuals: true);
    }
}
