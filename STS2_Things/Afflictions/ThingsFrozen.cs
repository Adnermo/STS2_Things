using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace STS2_Things.Afflictions;

/// <summary>
/// Native card affliction applied by 月之图腾 (Moon Totem)'s 【永夜寒临】 via 【霜缚】: 【冻结】 (Frozen).
/// Auto-resolves its card overlay to <c>res://scenes/cards/overlays/afflictions/things_frozen.tscn</c>.
/// Blocks playing the afflicted card until <see cref="AfflictionModel.Amount"/> other cards are played,
/// and retains the card in Hand across turns via <see cref="Powers.ThingsFrostBindPower.BeforeFlush"/>.
/// </summary>
public sealed class ThingsFrozen : AfflictionModel
{
    public override bool HasExtraCardText => true;

    public override bool CanAfflictUnplayableCards => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromKeyword(CardKeyword.Retain)];

    public override bool CanAfflictCardType(CardType type) => true;

    public override bool CanAfflict(CardModel card) => base.CanAfflict(card);

    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType)
    {
        if (HasCard && ReferenceEquals(card, Card) && Amount > 0)
            return false;

        return base.ShouldPlay(card, autoPlayType);
    }
}
