using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace STS2_Things.Cards;

/// <summary>
/// 列车陈酿 (Express Vintage) — 1-cost Coastal-Express Dish token card.
/// Exhaust, Ethereal. Gain 1 Energy, then discard 1 random other card from your Hand.
/// </summary>
public sealed class ThingsExpressVintage : ThingsDiningDishCard
{
    public const int EnergyGain = 1;
    public const int DiscardCount = 1;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(EnergyGain),
        new CardsVar(DiscardCount),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [EnergyHoverTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);

        int toDiscardCount = DynamicVars.Cards.IntValue;
        if (toDiscardCount <= 0)
            return;

        List<CardModel> candidates = PileType.Hand.GetPile(Owner).Cards
            .Where(c => c != this)
            .ToList();
        if (candidates.Count == 0)
            return;

        List<CardModel> picked = [];
        while (picked.Count < toDiscardCount && candidates.Count > 0)
        {
            CardModel? next = Owner.RunState.Rng.CombatCardSelection.NextItem(candidates);
            if (next == null)
                break;

            candidates.Remove(next);
            picked.Add(next);
        }

        if (picked.Count > 0)
        {
            await CardCmd.Discard(choiceContext, picked);
        }
    }
}
