using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using STS2_Things.Relics;

namespace STS2_Things.RestSite;

public sealed class ThingsOverclockFinchRestSiteOption(Player owner) : RestSiteOption(owner)
{
    private RelicModel? _resultRelic;

    public override string OptionId => "THINGS_OVERCLOCK_FINCH";

    public override LocString Description
    {
        get
        {
            ThingsClockworkFinch? finch = Owner.GetRelic<ThingsClockworkFinch>();
            if (finch != null && finch.UpgradeStage < ThingsClockworkFinch.StageDefense)
            {
                var description = new LocString("rest_site_ui", "OPTION_THINGS_OVERCLOCK_FINCH.descriptionStage2");
                description.Add("Block", ThingsClockworkFinch.EndTurnBlock);
                return description;
            }

            return base.Description;
        }
    }

    public override async Task<bool> OnSelect()
    {
        _resultRelic = null;

        ThingsClockworkFinch? finch = Owner.GetRelic<ThingsClockworkFinch>();
        if (finch == null)
            return false;

        if (finch.UpgradeStage < ThingsClockworkFinch.StageDefense)
        {
            finch.UpgradeStage = ThingsClockworkFinch.StageDefense;
            finch.Flash();
            _resultRelic = finch;
            return true;
        }

        RelicModel overclocked = ModelDb.Relic<ThingsClockworkFinchOverclocked>().ToMutable();
        await RelicCmd.Replace(finch, overclocked);
        _resultRelic = overclocked;
        return true;
    }

    public override Task DoRemotePostSelectVfx()
    {
        NRestSiteCharacter? character = NRestSiteRoom.Instance?.Characters
            .FirstOrDefault(c => c.Player == Owner);
        if (character == null || !GodotObject.IsInstanceValid(character))
            return Task.CompletedTask;

        RelicModel relicToFlash = _resultRelic
            ?? (RelicModel?)Owner.GetRelic<ThingsClockworkFinchOverclocked>()
            ?? Owner.GetRelic<ThingsClockworkFinch>()
            ?? ModelDb.Relic<ThingsClockworkFinch>();

        NRelicFlashVfx? vfx = NRelicFlashVfx.Create(relicToFlash);
        if (vfx == null)
            return Task.CompletedTask;

        character.AddChildSafely(vfx);
        vfx.Position = Vector2.Zero;
        return Task.CompletedTask;
    }
}
