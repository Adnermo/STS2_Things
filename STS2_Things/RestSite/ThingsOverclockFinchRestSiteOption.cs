using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Relics;

namespace STS2_Things.RestSite;

public sealed class ThingsOverclockFinchRestSiteOption(Player owner) : RestSiteOption(owner)
{
    public override string OptionId => "THINGS_OVERCLOCK_FINCH";

    public override async Task<bool> OnSelect()
    {
        ThingsClockworkFinch? finch = Owner.GetRelic<ThingsClockworkFinch>();
        if (finch == null)
            return false;

        await RelicCmd.Replace(finch, ModelDb.Relic<ThingsClockworkFinchOverclocked>().ToMutable());
        return true;
    }
}
