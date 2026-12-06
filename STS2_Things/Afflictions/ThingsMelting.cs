using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Powers;

namespace STS2_Things.Afflictions;

/// <summary>
/// Native card affliction applied by Phase 3 Solar Eclipse (日蚀天体)'s 【日蚀熔蚀】 (Syzygy Corona):
/// 【即将融化】 (Melting).
/// Auto-resolves its card overlay to <c>res://scenes/cards/overlays/afflictions/things_melting.tscn</c>.
/// Warns the player with blazing molten-gold / obsidian-violet dripping wax and an on-card warning pill
/// that the card will liquefy and Exhaust at end of turn if left unplayed in Hand.
/// </summary>
public sealed class ThingsMelting : AfflictionModel
{
    public override bool HasExtraCardText => true;

    public override bool CanAfflictUnplayableCards => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HoverTipFactory.FromPower<ThingsSyzygyCoronaPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
    ];

    public override bool CanAfflictCardType(CardType type) => true;

    public override bool CanAfflict(CardModel card) => base.CanAfflict(card);
}
