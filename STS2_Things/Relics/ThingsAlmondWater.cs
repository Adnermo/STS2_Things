using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

public sealed class ThingsAlmondWater : ThingsRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Event;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("NormalRegen", 1),
        new IntVar("EliteRegen", 2),
        new IntVar("BossRegen", 3)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<RegenPower>()
    ];

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Player
            || !participants.Contains(Owner.Creature)
            || Owner.PlayerCombatState?.TurnNumber != 1
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        int regenAmount = combatState.Encounter?.RoomType switch
        {
            RoomType.Boss => (int)DynamicVars["BossRegen"].BaseValue,
            RoomType.Elite => (int)DynamicVars["EliteRegen"].BaseValue,
            _ => (int)DynamicVars["NormalRegen"].BaseValue
        };
        await PowerCmd.Apply<RegenPower>(
            new ThrowingPlayerChoiceContext(),
            Owner.Creature,
            regenAmount,
            Owner.Creature,
            null
        );
    }
}
