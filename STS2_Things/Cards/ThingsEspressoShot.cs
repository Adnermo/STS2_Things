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
/// 黑椒浓缩咖啡 (Espresso Shot) — 1-cost Coastal-Express Dish token card.
/// Exhaust, Ethereal. Gain 2 Energy; you cannot draw additional cards this turn.
/// </summary>
public sealed class ThingsEspressoShot : ThingsDiningDishCard
{
    public const int EnergyGain = 2;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(EnergyGain),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [EnergyHoverTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
        if (Owner.Creature.IsAlive)
        {
            await PowerCmd.Apply<NoDrawPower>(
                choiceContext,
                Owner.Creature,
                1m,
                Owner.Creature,
                this);
        }
    }
}
