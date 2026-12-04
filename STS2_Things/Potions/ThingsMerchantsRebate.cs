using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Core.Models;
using STS2_Things.Modifiers;
using STS2_Things.Platform;

namespace STS2_Things.Potions;

/// <summary>
/// Uncommon shared potion: Can ONLY be thrown at a real Merchant outside combat.
/// Discounts all remaining items in that Merchant's shop by 50% until your next successful purchase
/// (or until you leave that shop).
/// </summary>
public sealed class ThingsMerchantsRebate : ThingsPotionModel
{
    public const string DiscountKey = "Discount";

    public override PotionRarity Rarity => PotionRarity.Uncommon;

    public override PotionUsage Usage => PotionUsage.AnyTime;

    public override TargetType TargetType => TargetType.TargetedNoCreature;

    public override bool CanBeGeneratedInCombat => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(DiscountKey, 50m),
    ];

    public override bool PassesCustomUsabilityCheck
    {
        get
        {
            if (!IsMutable)
                return false;

            return CanThrowAtMerchantRoom(this) && Sts2VersionSeam.HasClosedMerchantTarget();
        }
    }

    public static bool CanThrowAtMerchantRoom(ThingsMerchantsRebate? potion)
    {
        if (potion is not { IsMutable: true } || potion.Owner is not { RunState: { } runState } owner)
            return false;
        if (CombatManager.Instance.IsInProgress)
            return false;
        if (runState.CurrentRoom is not MerchantRoom)
            return false;
        if (Sts2VersionSeam.IsBlitz(runState))
            return false;
        if (ThingsMerchantRebatePricePolicy.HasActiveDiscount(runState, owner))
            return false;

        return true;
    }

    protected override Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (Owner?.RunState is not { } runState || runState.CurrentRoom is not MerchantRoom merchantRoom)
            return Task.CompletedTask;

        ThingsMerchantRebatePricePolicy.ActivateDiscount(runState, merchantRoom, Owner);
        Sts2VersionSeam.PlayMerchantRebateFeedbackAndRefresh(Owner, merchantRoom);
        return Task.CompletedTask;
    }
}
