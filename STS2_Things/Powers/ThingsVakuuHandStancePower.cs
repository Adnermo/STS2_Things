using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// Multiplayer stance passive for each Ghost Hand of 「我（瓦库之余孽）」:
/// Claw (+2 prepared damage), Bastion (+3 prepared Block/Heal/Plating),
/// or Hex (+1 prepared Strength/Thorns/Ritual/debuff/Status card).
/// </summary>
public sealed class ThingsVakuuHandStancePower : ThingsPowerModel
{
    public const int ClawDamageBonus = 2;
    public const int BastionBlockBonus = 3;
    public const int HexStackBonus = 1;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    public override bool ShouldScaleInMultiplayer => false;

    private ThingsVakuuRemnant? OwnerHand =>
        IsMutable ? Owner?.Monster as ThingsVakuuRemnant : null;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Bonus", 0),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            return OwnerHand?.Stance switch
            {
                VakuuHandStance.Bastion =>
                [
                    HoverTipFactory.Static(StaticHoverTip.Block),
                    HoverTipFactory.FromPower<PlatingPower>(),
                ],
                VakuuHandStance.Hex =>
                [
                    HoverTipFactory.FromPower<StrengthPower>(),
                    HoverTipFactory.FromPower<ThornsPower>(),
                    HoverTipFactory.FromPower<RitualPower>(),
                ],
                _ => [],
            };
        }
    }

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (!IsMutable || OwnerHand is not { } hand)
                return base.SmartDescriptionLocKey;

            switch (hand.Stance)
            {
                case VakuuHandStance.Claw:
                    DynamicVars["Bonus"].BaseValue = ClawDamageBonus;
                    return "THINGS_VAKUU_HAND_STANCE_POWER.clawDescription";
                case VakuuHandStance.Bastion:
                    DynamicVars["Bonus"].BaseValue = BastionBlockBonus;
                    return "THINGS_VAKUU_HAND_STANCE_POWER.bastionDescription";
                case VakuuHandStance.Hex:
                    DynamicVars["Bonus"].BaseValue = HexStackBonus;
                    return "THINGS_VAKUU_HAND_STANCE_POWER.hexDescription";
                default:
                    return base.SmartDescriptionLocKey;
            }
        }
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        if (OwnerHand is { } hand)
        {
            DynamicVars["Bonus"].BaseValue = hand.Stance switch
            {
                VakuuHandStance.Claw => ClawDamageBonus,
                VakuuHandStance.Bastion => BastionBlockBonus,
                VakuuHandStance.Hex => HexStackBonus,
                _ => 0,
            };
            InvokeDisplayAmountChanged();
        }

        return Task.CompletedTask;
    }
}
