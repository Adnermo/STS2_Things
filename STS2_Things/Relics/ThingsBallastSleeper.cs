using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

/// <summary>
/// Event relic from 无主货箱 (Unclaimed Freight):
/// Upon pickup, gain 250 Gold. At the start of Turn 1 of each combat, lose 1 Energy.
/// </summary>
public sealed class ThingsBallastSleeper : ThingsRelicModel
{
    public const int PickupGold = 250;
    public const int TurnOneEnergyLoss = 1;
    private const string LoseEnergyKey = "LoseEnergy";

    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool HasUponPickupEffect => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar(PickupGold),
        new EnergyVar(LoseEnergyKey, TurnOneEnergyLoss),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.ForEnergy(this)];

    public override async Task AfterObtained()
    {
        await PlayerCmd.GainGold(DynamicVars.Gold.BaseValue, Owner);
    }

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Player
            || !participants.Contains(Owner.Creature)
            || Owner.PlayerCombatState?.TurnNumber != 1
            || CombatManager.Instance.IsOverOrEnding
            || !Owner.Creature.IsAlive)
        {
            return;
        }

        Flash();
        await PlayerCmd.LoseEnergy(DynamicVars[LoseEnergyKey].BaseValue, Owner);
    }
}
