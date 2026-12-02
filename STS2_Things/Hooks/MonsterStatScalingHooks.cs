using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using STS2_Things.Config;

namespace STS2_Things.Hooks;

/// <summary>
/// Snapshots per-encounter monster stat scaling once per <see cref="ICombatState"/> and applies
/// HP stat scaling deterministically at enemy creature creation, scaling both post-multiplayer HP
/// and <see cref="Creature.MonsterMaxHpBeforeModification"/> so HP-ratio phase/shell thresholds
/// stay proportional without double-scaling in multiplayer or drifting mid-combat.
/// </summary>
[HarmonyPatch(typeof(CombatState), nameof(CombatState.CreateCreature))]
internal static class MonsterStatScalingHooks
{
    private static readonly ConditionalWeakTable<ICombatState, StrongBox<decimal>> CombatStatMultipliers = new();

    private static readonly Action<Creature, int?>? SetMonsterMaxHpBeforeModification =
        AccessTools.PropertySetter(typeof(Creature), nameof(Creature.MonsterMaxHpBeforeModification))
            ?.CreateDelegate<Action<Creature, int?>>();

    internal static decimal GetCombatStatMultiplier(ICombatState? combatState)
    {
        if (combatState == null)
            return 1m;

        if (CombatStatMultipliers.TryGetValue(combatState, out StrongBox<decimal>? cached))
            return cached.Value;

        if (combatState.Encounter == null)
            return 1m;

        decimal multiplier = ThingsModConfig.HasAnyMonsterStatOverride
            ? EncounterSelectionPolicy.GetStatMultiplier(combatState.Encounter)
            : 1m;
        return CombatStatMultipliers.GetValue(combatState, _ => new StrongBox<decimal>(multiplier)).Value;
    }

    private static void Postfix(CombatState __instance, CombatSide side, Creature? __result)
    {
        if (side != CombatSide.Enemy || __result == null)
            return;

        decimal mult = GetCombatStatMultiplier(__instance);
        if (mult == 1m)
            return;

        int scaledHp = Math.Max(1, (int)Math.Round(__result.MaxHp * mult, MidpointRounding.AwayFromZero));
        __result.SetMaxHpInternal(scaledHp);
        __result.SetCurrentHpInternal(scaledHp);

        if (__result.MonsterMaxHpBeforeModification is int baseHp)
        {
            int scaledBaseHp = Math.Max(1, (int)Math.Round(baseHp * mult, MidpointRounding.AwayFromZero));
            SetMonsterMaxHpBeforeModification?.Invoke(__result, scaledBaseHp);
        }
    }
}
