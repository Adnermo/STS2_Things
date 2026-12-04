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
using STS2_Things.Powers;

namespace STS2_Things.Cards;

/// <summary>
/// 冰镇沿海生蚝 (Coastal Oysters) — 1-cost Coastal-Express Dish token card.
/// Exhaust, Ethereal. Gain 3 temporary Dexterity this turn (via <see cref="ThingsOysterAgilityPower"/>)
/// and lose 1 Dexterity for the rest of combat.
/// </summary>
public sealed class ThingsCoastalOysters : ThingsDiningDishCard
{
    public const int TempDexterityAmount = 3;
    public const int PermanentDexterityLoss = 1;

    protected override IEnumerable<string> ExtraRunAssetPaths => base.ExtraRunAssetPaths.Concat(
    [
        ModelDb.Power<ThingsOysterAgilityPower>().ResolvedBigIconPath,
    ]);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<DexterityPower>(TempDexterityAmount),
        new IntVar("DexterityLoss", PermanentDexterityLoss),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<DexterityPower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!Owner.Creature.IsAlive)
            return;

        // Apply temporary +3 Dexterity first so Artifact naturally blocks the permanent -1 Dexterity debuff.
        await PowerCmd.Apply<ThingsOysterAgilityPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars.Dexterity.BaseValue,
            Owner.Creature,
            this);

        if (Owner.Creature.IsAlive)
        {
            await PowerCmd.Apply<DexterityPower>(
                choiceContext,
                Owner.Creature,
                -DynamicVars["DexterityLoss"].BaseValue,
                Owner.Creature,
                this);
        }
    }
}
