using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace STS2_Things.Afflictions;

/// <summary>
/// Native card affliction 【冻结】 (Frozen).
/// Auto-resolves its card overlay to <c>res://scenes/cards/overlays/afflictions/things_frozen.tscn</c>.
/// Blocks playing the afflicted card until <see cref="AfflictionModel.Amount"/> other cards are played while it is in Hand.
/// Persists with its remaining <see cref="AfflictionModel.Amount"/> across turns and Draw/Discard piles (does not force Retain);
/// clears only when thawed to 0, Exhausted, combat ends, or its owning enemy leaves combat.
/// </summary>
public sealed class ThingsFrozen : AfflictionModel
{
    public const int DefaultThawPlays = 2;

    public override bool HasExtraCardText => true;

    public override bool CanAfflictUnplayableCards => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [];

    public static bool IsInCombatCycle(CardModel card) =>
        card.Pile?.Type is PileType.Hand or PileType.Draw or PileType.Discard or PileType.Play;

    /// <summary>
    /// Cards such as vanilla <see cref="Enthralled"/> forbid playing any other card while in Hand.
    /// Freezing them would create a permanent lockout (neither the card nor other cards to thaw it could be played).
    /// </summary>
    public static bool IsPlayOrderLockoutCard(CardModel? card) => card is Enthralled;

    public override bool CanAfflictCardType(CardType type) => true;

    public override bool CanAfflict(CardModel card) =>
        !IsPlayOrderLockoutCard(card) && base.CanAfflict(card);

    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType)
    {
        if (HasCard && ReferenceEquals(card, Card) && Amount > 0 && !IsPlayOrderLockoutCard(card))
            return false;

        return base.ShouldPlay(card, autoPlayType);
    }
}
