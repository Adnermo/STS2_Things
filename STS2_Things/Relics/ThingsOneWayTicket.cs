using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

/// <summary>
/// Event relic from 无主货箱 (Unclaimed Freight):
/// Upon pickup, duplicate up to 2 distinct random non-Basic cards in your Deck
/// (falling back to non-Curse, non-Quest cards if fewer than 2 non-Basic cards exist).
/// You can no longer remove cards at the Merchant.
/// </summary>
public sealed class ThingsOneWayTicket : ThingsRelicModel
{
    public const int DuplicateCount = 2;

    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool HasUponPickupEffect => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CardsVar(DuplicateCount)];

    public override async Task AfterObtained()
    {
        int targetCount = DynamicVars.Cards.IntValue;
        if (targetCount <= 0)
            return;

        List<CardModel> preferred = Owner.Deck.Cards
            .Where(static c => c.Rarity != CardRarity.Basic && c.Type != CardType.Curse && c.Type != CardType.Quest)
            .ToList();

        List<CardModel> picked;
        if (preferred.Count >= targetCount)
        {
            picked = preferred
                .StableShuffle(Owner.PlayerRng.Rewards)
                .Take(targetCount)
                .ToList();
        }
        else
        {
            picked = [.. preferred];
            int remaining = targetCount - picked.Count;
            if (remaining > 0)
            {
                List<CardModel> fallback = Owner.Deck.Cards
                    .Where(static c => c.Rarity == CardRarity.Basic && c.Type != CardType.Curse && c.Type != CardType.Quest)
                    .ToList();
                picked.AddRange(fallback
                    .StableShuffle(Owner.PlayerRng.Rewards)
                    .Take(remaining));
            }
        }

        if (picked.Count == 0)
            return;

        Flash();
        foreach (CardModel card in picked)
        {
            CardModel clone = Owner.RunState.CloneCard(card);
            CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(clone, PileType.Deck));
        }
    }

    public override bool ShouldAllowMerchantCardRemoval(Player player) => player != Owner;
}
