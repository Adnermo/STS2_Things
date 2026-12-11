using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using STS2_Things.Cards;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

public sealed class ThingsWhiteFlag : ThingsRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Ancient;

    public override bool HasUponPickupEffect => true;

    private static CardModel CreateEternalShamePreview()
    {
        CardModel preview = ModelDb.Card<Shame>().ToMutable();
        preview.AddKeyword(CardKeyword.Eternal);
        return preview;
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            CardModel previewShame = CreateEternalShamePreview();
            return IHoverTip.RemoveDupes(
                HoverTipFactory.FromCardWithCardHoverTips<ThingsSurrender>()
                    .Append(HoverTipFactory.FromCard(previewShame))
                    .Concat(previewShame.HoverTips));
        }
    }

    public override async Task AfterObtained()
    {
        CardModel surrender = Owner.RunState.CreateCard<ThingsSurrender>(Owner);
        CardModel shame = Owner.RunState.CreateCard<Shame>(Owner);
        shame.AddKeyword(CardKeyword.Eternal);

        var surrenderResult = await CardPileCmd.Add(surrender, PileType.Deck);
        var shameResult = await CardPileCmd.Add(shame, PileType.Deck);

        CardCmd.PreviewCardPileAdd(
            new List<CardPileAddResult> { surrenderResult, shameResult },
            2.5f
        );
    }
}
