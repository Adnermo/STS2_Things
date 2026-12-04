using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace STS2_Things.Cards;

/// <summary>
/// 焦糖布丁 (Caramel Custard) — 1-cost Coastal-Express Dish token card.
/// Exhaust, Ethereal. Gain 10 Block and gain 1 Weak.
/// </summary>
public sealed class ThingsCaramelCustard : ThingsDiningDishCard
{
    public const int BlockAmount = 10;
    public const int WeakStacks = 1;

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(BlockAmount, ValueProp.Move),
        new PowerVar<WeakPower>(WeakStacks),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<WeakPower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (Owner.Creature.IsAlive)
        {
            await PowerCmd.Apply<WeakPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars.Weak.BaseValue,
                Owner.Creature,
                this);
        }
    }
}
