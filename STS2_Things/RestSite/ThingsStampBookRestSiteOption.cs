using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using STS2_Things.Cards;
using STS2_Things.Relics;

namespace STS2_Things.RestSite;

public sealed class ThingsStampBookRestSiteOption(Player owner) : RestSiteOption(owner)
{
    private bool _completedGildedPass;

    public override string OptionId => "THINGS_STAMP_BOOK";

    public override async Task<bool> OnSelect()
    {
        _completedGildedPass = false;

        (bool stamped, bool completedGildedPass) = await ThingsStampBookQuest.MarkRestStampAsync(Owner);
        if (!stamped)
            return false;

        _completedGildedPass = completedGildedPass;
        return true;
    }

    public override Task DoRemotePostSelectVfx()
    {
        if (!_completedGildedPass)
            return Task.CompletedTask;

        NRestSiteCharacter? character = NRestSiteRoom.Instance?.Characters.FirstOrDefault(c => c.Player == Owner);
        if (character == null)
            return Task.CompletedTask;

        NRelicFlashVfx? vfx = NRelicFlashVfx.Create(ModelDb.Relic<ThingsGildedPass>());
        if (vfx == null)
            return Task.CompletedTask;

        character.AddChildSafely(vfx);
        vfx.Position = Vector2.Zero;
        return Task.CompletedTask;
    }
}
