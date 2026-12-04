using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

public sealed class ThingsClockworkFinchOverclocked : ThingsRelicModel
{
    public const int EndTurnDamage = 12;
    public const int EndTurnBlock = 8;
    public const int FirstTurnDraw = 1;

    public override RelicRarity Rarity => RelicRarity.Event;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(EndTurnDamage, ValueProp.Unpowered),
        new BlockVar(EndTurnBlock, ValueProp.Unpowered),
        new CardsVar(FirstTurnDraw),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.Static(StaticHoverTip.Block)];

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (player != Owner)
            return count;

        if (Owner.PlayerCombatState == null || Owner.PlayerCombatState.TurnNumber > 1)
            return count;

        return count + DynamicVars.Cards.BaseValue;
    }

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player || !participants.Contains(Owner.Creature) || Owner.Creature.IsDead)
            return;

        ICombatState? combatState = Owner.Creature.CombatState;
        if (combatState == null)
            return;

        Flash();

        Creature? target = Owner.RunState.Rng.CombatTargets.NextItem(combatState.HittableEnemies);
        if (target != null && target.IsAlive)
        {
            await CreatureCmd.Damage(choiceContext, target, DynamicVars.Damage, Owner.Creature);
        }

        if (!Owner.Creature.IsDead)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
        }
    }
}
