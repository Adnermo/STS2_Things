using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace STS2_Things.Afflictions;

/// <summary>
/// Native card affliction 【着火】 (Aflame).
/// Auto-resolves its card overlay to <c>res://scenes/cards/overlays/afflictions/things_aflame.tscn</c>.
/// Stores each card's independent play countdown in <see cref="AfflictionModel.Amount"/> (default 3).
/// Counts down only while in Hand and Exhausts when reaching 0; persists across turns and Draw/Discard piles
/// without forcing Retain. Clears when played, Exhausted, combat ends, or its owning enemy leaves combat.
/// </summary>
public sealed class ThingsAflame : AfflictionModel
{
    public const int DefaultEmberPlays = 3;

    public override bool HasExtraCardText => true;

    public override bool CanAfflictUnplayableCards => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromKeyword(CardKeyword.Exhaust)];

    public static bool IsInCombatCycle(CardModel card) =>
        card.Pile?.Type is PileType.Hand or PileType.Draw or PileType.Discard or PileType.Play;

    public static float GetUrgency(int remainingAmount) =>
        remainingAmount <= 1 ? 1.0f : (remainingAmount == 2 ? 0.45f : 0.0f);

    public override bool CanAfflictCardType(CardType type) => true;

    public override bool CanAfflict(CardModel card) => base.CanAfflict(card);
}
