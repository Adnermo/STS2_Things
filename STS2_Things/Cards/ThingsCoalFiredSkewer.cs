using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Platform;
using STS2_Things.Powers;

namespace STS2_Things.Cards;

/// <summary>
/// 炭烤铁签 (Coal-Fired Skewer) — 1-cost Coastal-Express Dish token card.
/// Exhaust, Ethereal. Gain 3 temporary Strength this turn (via <see cref="ThingsSkewerSpicePower"/>)
/// and lose 3 HP.
/// </summary>
public sealed class ThingsCoalFiredSkewer : ThingsDiningDishCard
{
    public const int TempStrengthAmount = 3;
    public const int SelfHpLoss = 3;

    protected override IEnumerable<string> ExtraRunAssetPaths => base.ExtraRunAssetPaths.Concat(
    [
        ModelDb.Power<ThingsSkewerSpicePower>().ResolvedBigIconPath,
    ]);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(TempStrengthAmount),
        new HpLossVar(SelfHpLoss),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<StrengthPower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ThingsSkewerSpicePower>(
            choiceContext,
            Owner.Creature,
            DynamicVars.Strength.BaseValue,
            Owner.Creature,
            this);

        if (Owner.Creature.IsAlive)
        {
            await Sts2VersionSeam.LoseUnblockableHpFromCardAsync(
                choiceContext,
                Owner.Creature,
                DynamicVars.HpLoss.BaseValue,
                this,
                cardPlay);
        }
    }
}
