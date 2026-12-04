using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace STS2_Things.Cards;

/// <summary>
/// 海盐浓汤 (Sea-Salt Bisque) — 1-cost Coastal-Express Dish token card.
/// Exhaust, Ethereal. Draw 2 cards and gain 1 Vulnerable.
/// </summary>
public sealed class ThingsSeaSaltBisque : ThingsDiningDishCard
{
    public const int DrawCount = 2;
    public const int VulnerableStacks = 1;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(DrawCount),
        new PowerVar<VulnerablePower>(VulnerableStacks),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<VulnerablePower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (Owner.Creature.IsAlive)
        {
            await PowerCmd.Apply<VulnerablePower>(
                choiceContext,
                Owner.Creature,
                DynamicVars.Vulnerable.BaseValue,
                Owner.Creature,
                this);
        }
    }
}
