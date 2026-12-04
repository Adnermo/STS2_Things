using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2_Things.Monsters;

namespace STS2_Things.Cards;

/// <summary>
/// 铁路奶油焗饭 (Conductor's Bento) — 1-cost Coastal-Express Dish token card.
/// Exhaust, Ethereal. Heal 5 HP and heal the Dining Car Waiter for 30 HP.
/// </summary>
public sealed class ThingsConductorsBento : ThingsDiningDishCard
{
    public const int PlayerHealAmount = 5;
    public const int WaiterHealAmount = 30;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HealVar(PlayerHealAmount),
        new IntVar("WaiterHeal", WaiterHealAmount),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.IsAlive)
        {
            await CreatureCmd.Heal(Owner.Creature, DynamicVars.Heal.BaseValue);
        }

        if (CombatState != null)
        {
            List<Creature> livingWaiters = CombatState.Enemies
                .Where(e => e.IsAlive && e.Monster is ThingsDiningCarWaiter)
                .ToList();
            foreach (Creature waiter in livingWaiters)
            {
                await CreatureCmd.Heal(waiter, DynamicVars["WaiterHeal"].BaseValue);
            }
        }
    }
}
