using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.Rewards;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rewards;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

public sealed class ThingsReturnReceipt : ThingsRelicModel
{
    public const int RewardGold = 20;
    public const int RewardHeal = 3;
    public const string ReturnOptionId = "THINGS_RETURN";

    private static readonly AccessTools.FieldRef<CardReward, bool>? HasBeenRerolledFieldRef =
        AccessTools.Field(typeof(CardReward), "_hasBeenRerolled") is { } field && field.FieldType == typeof(bool)
            ? AccessTools.FieldRefAccess<CardReward, bool>("_hasBeenRerolled")
            : null;

    public override RelicRarity Rarity => RelicRarity.Event;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new GoldVar(RewardGold), new HealVar(RewardHeal)];

    private static bool HasBeenRerolled(CardReward cardReward) =>
        HasBeenRerolledFieldRef != null && HasBeenRerolledFieldRef(cardReward);

    public override bool TryModifyCardRewardAlternatives(
        Player player,
        CardReward cardReward,
        List<CardRewardAlternative> alternatives)
    {
        if (player != Owner)
            return false;
        // Vanilla CardReward.OnSelect() caches CardRewardAlternative.Generate(this) once before
        // its selection loop, whereas CardReward.Reroll() sets CanReroll=false, _hasBeenRerolled=true,
        // and calls Populate() -> RefreshOptions() with a fresh Generate() call. Backing off for
        // rerollable and post-reroll rewards prevents index mismatch (where clicking THINGS_RETURN
        // at index 1 dispatches into stale cardRewardOption[1] == REROLL in an infinite loop).
        if (cardReward != null && (cardReward.CanReroll || HasBeenRerolled(cardReward)))
            return false;
        // CardRewardAlternative throws if more than 2 alternatives exist (e.g. Reroll + PaelsWing).
        if (alternatives.Count >= 2
            || alternatives.Any(existing => existing.OptionId == ReturnOptionId)
            || Owner.Relics.OfType<PaelsWing>().Any())
        {
            return false;
        }

        alternatives.Add(new CardRewardAlternative(
            ReturnOptionId,
            CollectReturnAsync,
            PostAlternateCardRewardAction.EndSelectionAndCompleteReward));
        return true;
    }

    private async Task CollectReturnAsync()
    {
        Flash();
        await PlayerCmd.GainGold(RewardGold, Owner);
        await CreatureCmd.Heal(Owner.Creature, RewardHeal);
    }
}
