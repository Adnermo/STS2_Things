using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using STS2_Things.Core.Models;
using STS2_Things.Relics;
using STS2_Things.RestSite;

namespace STS2_Things.Cards;

public sealed class ThingsStarBlankQuest : ThingsCardModel
{
    public ThingsStarBlankQuest()
        : base(-1, CardType.Quest, CardRarity.Quest, TargetType.None)
    {
    }

    public override int MaxUpgradeLevel => 0;

    public override bool CanBeGeneratedInCombat => false;

    public override CardPoolModel Pool => ModelDb.CardPool<QuestCardPool>();

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        IHoverTip.RemoveDupes(
            HoverTipFactory.FromRelic<ThingsStarBlade>()
                .Concat(HoverTipFactory.FromRelic<ThingsStarAegis>())
                .Concat(HoverTipFactory.FromRelic<ThingsStarMirror>()));

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (Pile?.Type != PileType.Deck || player != Owner || options.Any(o => o is ThingsForgeStarBlankRestSiteOption))
            return false;

        options.Add(new ThingsForgeStarBlankRestSiteOption(player));
        return true;
    }
}
