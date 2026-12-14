using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2_Things.Monsters;
using STS2_Things.Platform;

namespace STS2_Things.Cards;

/// <summary>
/// 铁路奶油焗饭 (Conductor's Bento) — 1-cost Coastal-Express Dish token card.
/// Exhaust, Ethereal. Heal 5 HP and heal the Dining Car Waiter for 20 HP (+50% per extra effective player in multiplayer).
/// </summary>
public sealed class ThingsConductorsBento : ThingsDiningDishCard
{
    public const int PlayerHealAmount = 5;
    public const int WaiterHealAmount = 20;

    public static decimal ComputeScaledWaiterHeal(decimal baseHeal, int effectivePlayerCount)
    {
        int effPlayers = Math.Max(1, effectivePlayerCount);
        if (effPlayers <= 1)
            return baseHeal;

        return Math.Round(
            baseHeal * (1.0m + 0.5m * Math.Max(0, effPlayers - 1)),
            MidpointRounding.AwayFromZero);
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HealVar(PlayerHealAmount),
        new IntVar("WaiterHeal", WaiterHealAmount),
    ];

    public int CurrentWaiterHeal
    {
        get
        {
            ICombatState? combatState = CombatState ?? (CombatManager.Instance.IsInProgress ? Owner?.Creature?.CombatState : null);
            int effPlayers = combatState != null ? Math.Max(1, MultiplayerCompat.GetEffectivePlayerCount(combatState)) : 1;
            return (int)ComputeScaledWaiterHeal(WaiterHealAmount, effPlayers);
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        SyncWaiterHealVar();
    }

    protected override void AddExtraArgsToDescription(LocString description)
    {
        int current = CurrentWaiterHeal;
        if (IsMutable)
        {
            SyncWaiterHealVar();
        }
        if (DynamicVars["WaiterHeal"].BaseValue != current)
        {
            description.Add(new IntVar("WaiterHeal", current));
        }
    }

    private void SyncWaiterHealVar()
    {
        if (!IsMutable)
            return;

        int current = CurrentWaiterHeal;
        if (DynamicVars["WaiterHeal"].BaseValue != current)
        {
            DynamicVars["WaiterHeal"].BaseValue = current;
        }
    }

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
            int effPlayers = Math.Max(1, MultiplayerCompat.GetEffectivePlayerCount(CombatState));
            decimal scaledHeal = ComputeScaledWaiterHeal(WaiterHealAmount, effPlayers);
            foreach (Creature waiter in livingWaiters)
            {
                await CreatureCmd.Heal(waiter, scaledHeal);
            }
        }
    }
}
