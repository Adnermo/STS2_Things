// Compile stand-in so MerchantBargainRules.cs can be built without sts2.dll.
// MerchantBargainSession only reads MerchantBargainRules.TriggerAttempt.
// EvaluateRound is not called. These ordinals are not evidence of the game enum.

namespace MegaCrit.Sts2.Core.Entities.TreasureRelicPicking;

public enum RelicPickingFightMove
{
    Rock,
    Paper,
    Scissors
}
