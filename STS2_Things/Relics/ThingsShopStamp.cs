using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Cards;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

public sealed class ThingsShopStamp : ThingsRelicModel
{
    public const int ShopStampCost = 150;

    public override RelicRarity Rarity => RelicRarity.Event;

    public override int MerchantCost => ShopStampCost;

    public override bool IsAllowedInShops => false;

    public override bool IsStackable => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromRelic<ThingsGildedPass>();

    public override async Task AfterObtained()
    {
        Player? owner = Owner;
        if (owner == null)
            return;

        await ThingsStampBookQuest.MarkShopStampAsync(owner);

        // Consume immediately after stamping so it does not occupy a permanent relic bar slot.
        if (owner.Relics.Contains(this))
            await RelicCmd.Remove(this);
    }
}
