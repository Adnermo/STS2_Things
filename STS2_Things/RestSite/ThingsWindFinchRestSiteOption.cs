using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using STS2_Things.Cards;
using STS2_Things.Relics;

namespace STS2_Things.RestSite;

public sealed class ThingsWindFinchRestSiteOption(Player owner) : RestSiteOption(owner)
{
    public override string OptionId => "THINGS_WIND_FINCH";

    public override async Task<bool> OnSelect()
    {
        ThingsBrokenFinchQuest? quest = Owner.Deck.Cards.OfType<ThingsBrokenFinchQuest>().FirstOrDefault();
        if (quest == null)
            return false;

        // Obtain the reward relic before RemoveFromDeck so a broken third-party card-art mod
        // throwing inside NCard.UpdateVisuals during the removal preview cannot consume the quest without reward.
        await RelicCmd.Obtain<ThingsClockworkFinch>(Owner);
        PlayerCmd.CompleteQuest(quest);
        await CardPileCmd.RemoveFromDeck(quest);
        return true;
    }
}
