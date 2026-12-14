using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace STS2_Things.Enchantments;

/// <summary>
/// Weighted: permanently increases a card's energy cost by 1 while doubling
/// its damage (powered attacks plus supported unpowered damage skills such as
/// <c>GOD_BYRD</c> and <c>CAPTURE_SPIRIT</c>) and gained block.
/// </summary>
public sealed class ThingsWeighted : EnchantmentModel
{
    private const string GodByrdCardEntry = "GOD_BYRD";
    private const string GodByrdPowerEntry = "GOD_BYRD_POWER";
    private const string CaptureSpiritCardEntry = "CAPTURE_SPIRIT";

    public const int CostIncrease = 1;
    public const decimal EffectMultiplier = 2m;

    public override bool HasExtraCardText => false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.Static(StaticHoverTip.Block)];

    public override bool CanEnchantCardType(CardType cardType) =>
        cardType is CardType.Attack or CardType.Skill;

    public override bool CanEnchant(CardModel card) =>
        base.CanEnchant(card)
        && !card.EnergyCost.CostsX
        && !card.Keywords.Contains(CardKeyword.Unplayable)
        && (card.GainsBlock || HasPoweredDamageVar(card) || IsSupportedUnpoweredDamageCard(card));

    protected override void OnEnchant()
    {
        Card.EnergyCost.UpgradeBy(CostIncrease);
    }

    public override decimal EnchantDamageMultiplicative(decimal originalDamage, ValueProp props) =>
        props.IsPoweredAttack() || (HasCard && IsSupportedUnpoweredDamageCard(Card))
            ? EffectMultiplier
            : 1m;

    public override decimal EnchantBlockMultiplicative(decimal originalBlock) =>
        EffectMultiplier;

    public override decimal ModifyPowerAmountGivenMultiplicative(
        PowerModel power,
        Creature giver,
        decimal amount,
        Creature? target,
        CardModel? cardSource) =>
        HasCard
        && cardSource == Card
        && Card.Id.Entry == GodByrdCardEntry
        && power.Id.Entry == GodByrdPowerEntry
            ? EffectMultiplier
            : 1m;

    private static bool IsSupportedUnpoweredDamageCard(CardModel card) =>
        card.Id.Entry is GodByrdCardEntry or CaptureSpiritCardEntry;

    private static bool HasPoweredDamageVar(CardModel card) =>
        card.DynamicVars.Values.Any(static v => v switch
        {
            DamageVar dv => dv.Props.IsPoweredAttack(),
            CalculatedDamageVar cdv => cdv.Props.IsPoweredAttack(),
            OstyDamageVar odv => odv.Props.IsPoweredAttack(),
            _ => false,
        });
}
