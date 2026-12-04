using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace STS2_Things.Afflictions;

/// <summary>
/// Native card affliction applied by 纵火者 (Arsonist)'s 【余烬倒数】: 【着火】 (Aflame).
/// Auto-resolves its card overlay to <c>res://scenes/cards/overlays/afflictions/things_aflame.tscn</c>.
/// Can afflict every card type in Hand (Attack, Skill, Power, Status, Curse), including unplayable cards.
/// </summary>
public sealed class ThingsAflame : AfflictionModel
{
    public override bool HasExtraCardText => true;

    public override bool CanAfflictUnplayableCards => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromKeyword(CardKeyword.Exhaust)];

    public override bool CanAfflictCardType(CardType type) => true;

    public override bool CanAfflict(CardModel card) => base.CanAfflict(card);
}
