using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;
using STS2_Things.Hooks;

namespace STS2_Things.Relics;

public sealed class ThingsNarrowViewfinder : ThingsRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Event;

    public override bool TryModifyCardRewardOptions(
        Player player,
        List<CardCreationResult> cardRewards,
        CardCreationOptions options)
    {
        if (player != Owner)
            return false;
        if (!options.Flags.HasFlag(CardCreationFlags.IsCardReward)
            || options.Flags.HasFlag(CardCreationFlags.NoCardModelModifications))
        {
            return false;
        }
        if (NarrowViewfinderRareOddsContext.IsInsideCreateForRewardCountScope)
        {
            return NarrowViewfinderRareOddsContext.WasCardCountReducedInScope;
        }

        int baseCount = 0;
        int lastBaseIndex = -1;
        for (int i = 0; i < cardRewards.Count; i++)
        {
            if (!IsRelicAddedBonusCard(cardRewards[i]))
            {
                baseCount++;
                lastBaseIndex = i;
            }
        }
        if (baseCount <= 1 || lastBaseIndex < 0)
            return false;

        cardRewards.RemoveAt(lastBaseIndex);
        return true;
    }

    private static bool IsRelicAddedBonusCard(CardCreationResult r) =>
        r.ModifyingRelics.Any(static m => m is LastingCandy)
        || (r.HasBeenModified && ReferenceEquals(r.Card, r.originalCard) && r.ModifyingRelics.Any());

    public override bool TryModifyCardRewardOptionsLate(
        Player player,
        List<CardCreationResult> cardRewards,
        CardCreationOptions options)
    {
        if (player != Owner)
            return false;
        if (!options.Flags.HasFlag(CardCreationFlags.IsCardReward)
            || options.Flags.HasFlag(CardCreationFlags.NoHookUpgrades))
        {
            return false;
        }

        bool modified = false;
        foreach (CardCreationResult result in cardRewards)
        {
            if (!result.Card.IsUpgradable)
                continue;
            CardModel upgraded = Owner.RunState.CloneCard(result.Card);
            CardCmd.Upgrade(upgraded);
            result.ModifyCard(upgraded, this);
            modified = true;
        }
        return modified;
    }
}
