using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Cards;
using STS2_Things.Relics;

namespace STS2_Things.RestSite;

public sealed class ThingsForgeStarBlankRestSiteOption(Player owner) : RestSiteOption(owner)
{
    public override string OptionId => "THINGS_FORGE_STAR";

    public override async Task<bool> OnSelect()
    {
        ThingsStarBlankQuest? quest = Owner.Deck.Cards.OfType<ThingsStarBlankQuest>().FirstOrDefault();
        if (quest == null)
            return false;

        IReadOnlyList<RelicModel> candidates =
        [
            ModelDb.Relic<ThingsStarBlade>().ToMutable(),
            ModelDb.Relic<ThingsStarAegis>().ToMutable(),
            ModelDb.Relic<ThingsStarMirror>().ToMutable(),
        ];

        RelicModel? chosen = await RelicSelectCmd.FromChooseARelicScreen(Owner, candidates);
        if (chosen == null)
            return false;

        // Obtain the chosen relic before RemoveFromDeck so a broken third-party card-art mod
        // throwing inside NCard.UpdateVisuals during the removal preview cannot consume the quest without reward.
        await RelicCmd.Obtain(chosen, Owner);

        quest = Owner.Deck.Cards.OfType<ThingsStarBlankQuest>().FirstOrDefault();
        if (quest != null)
        {
            PlayerCmd.CompleteQuest(quest);
            await CardPileCmd.RemoveFromDeck(quest);
        }

        return true;
    }
}
