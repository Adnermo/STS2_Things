using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Compatibility;
using STS2_Things.Platform;
using STS2_Things.Potions;

namespace STS2_Things.Hooks;

/// <summary>
/// Intercepts live <see cref="CreatureCmd.Damage"/> executions immediately after
/// <see cref="Hook.ModifyDamage"/> (via <see cref="Hook.AfterModifyingDamageAmount"/>, which runs
/// before <c>GetDamageResults</c> on v114.0 and before <c>DamageBlockInternal</c> on v111.1) so
/// <see cref="ThingsPorcelainSeal"/> can shatter when an enemy hit breaks the player's Block and
/// grant 16 Block in time to continue absorbing the remaining damage of that exact same hit.
/// </summary>
internal static class PorcelainSealDamageCoordinator
{
    internal sealed class PendingHitInfo(
        Creature target,
        Creature? dealer,
        decimal modifiedAmount,
        ValueProp props,
        CardModel? cardSource)
    {
        public Creature Target { get; } = target;
        public Creature? Dealer { get; } = dealer;
        public decimal ModifiedAmount { get; } = modifiedAmount;
        public ValueProp Props { get; } = props;
        public CardModel? CardSource { get; } = cardSource;
    }

    internal sealed class DamageHitScope(PlayerChoiceContext choiceContext)
    {
        public PlayerChoiceContext ChoiceContext { get; } = choiceContext;
        public PendingHitInfo? PendingHit { get; set; }
        public bool IsTriggering { get; set; }
    }

    private static readonly AsyncLocal<DamageHitScope?> ActiveScope = new();
    private static readonly AsyncLocal<int> SuppressPreviewDepth = new();

    internal static DamageHitScope? EnterLiveDamageCommand(PlayerChoiceContext choiceContext)
    {
        DamageHitScope? previous = ActiveScope.Value;
        ActiveScope.Value = new DamageHitScope(choiceContext);
        return previous;
    }

    internal static void ExitLiveDamageCommand(DamageHitScope? previous)
    {
        ActiveScope.Value = previous;
    }

    internal static int EnterSuppressedPreview()
    {
        int previous = SuppressPreviewDepth.Value;
        SuppressPreviewDepth.Value = previous + 1;
        return previous;
    }

    internal static void ExitSuppressedPreview(int previous)
    {
        SuppressPreviewDepth.Value = previous;
    }

    internal static void StagePendingHit(
        Creature? target,
        Creature? dealer,
        decimal modifiedAmount,
        ValueProp props,
        CardModel? cardSource,
        CardPreviewMode previewMode)
    {
        DamageHitScope? scope = ActiveScope.Value;
        if (scope is null || scope.IsTriggering)
            return;

        if (SuppressPreviewDepth.Value > 0 || previewMode != CardPreviewMode.None)
            return;

        // Always clear any stale entry from an earlier target before evaluating this target.
        scope.PendingHit = null;

        if (target is not { IsPlayer: true, IsAlive: true, Block: > 0, Player: { } owner } ||
            dealer is not { IsAlive: true } ||
            dealer.Side == target.Side ||
            props.HasFlag(ValueProp.Unblockable) ||
            modifiedAmount <= 0m ||
            ExternalCombatSimulationGuard.IsActive(target))
        {
            return;
        }

        if (FindActiveSeal(owner) is null)
            return;

        scope.PendingHit = new PendingHitInfo(target, dealer, modifiedAmount, props, cardSource);
    }

    internal static bool TryPopPendingHit(out DamageHitScope? scope, out PendingHitInfo? pending)
    {
        DamageHitScope? active = ActiveScope.Value;
        if (active?.PendingHit is not { } hit)
        {
            scope = null;
            pending = null;
            return false;
        }

        // Clear synchronously BEFORE awaiting so nested Damage calls (e.g. Juggernaut on Block gain)
        // never observe or re-trigger this pending hit.
        active.PendingHit = null;
        scope = active;
        pending = hit;
        return true;
    }

    internal static async Task WrapAfterModifyingDamageAsync(
        Task originalTask,
        DamageHitScope scope,
        IRunState runState,
        ICombatState? combatState,
        PendingHitInfo pending)
    {
        await originalTask;

        Creature target = pending.Target;
        if (!target.IsAlive || target.Player is not { } owner)
            return;

        bool wasTriggering = scope.IsTriggering;
        scope.IsTriggering = true;
        try
        {
            int guard = 0;
            while (guard++ < 16 && target.IsAlive && target.Block > 0)
            {
                decimal effectiveDamage = Sts2VersionSeam.GetEffectiveDamageHittingBlock(
                    runState,
                    combatState,
                    target,
                    pending.ModifiedAmount,
                    pending.Props,
                    pending.Dealer,
                    pending.CardSource);
                if (effectiveDamage < target.Block)
                    break;

                ThingsPorcelainSeal? seal = FindActiveSeal(owner);
                if (seal is null)
                    break;

                await seal.TriggerOnBlockBrokenAsync(scope.ChoiceContext, target, pending.Dealer);
            }
        }
        finally
        {
            scope.IsTriggering = wasTriggering;
        }
    }

    private static ThingsPorcelainSeal? FindActiveSeal(Player owner)
    {
        if (!owner.IsActiveForHooks)
            return null;
        return owner.Potions.OfType<ThingsPorcelainSeal>()
            .FirstOrDefault(static seal => !seal.HasBeenRemovedFromState);
    }
}

[HarmonyPatch]
internal static class PorcelainSealCreatureCmdDamageScopePatch
{
    private static MethodBase TargetMethod()
    {
        MethodInfo? v113Core = typeof(CreatureCmd)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m =>
            {
                if (m.Name != nameof(CreatureCmd.Damage))
                    return false;
                ParameterInfo[] parameters = m.GetParameters();
                return parameters.Length == 8 &&
                    parameters[0].ParameterType == typeof(PlayerChoiceContext) &&
                    parameters[1].ParameterType.IsGenericType &&
                    parameters[1].ParameterType.GetGenericTypeDefinition() == typeof(IEnumerable<>) &&
                    parameters[1].ParameterType.GetGenericArguments()[0].Name == "DamageTargetData";
            });
        if (v113Core is not null)
            return v113Core;

        MethodInfo? v111Core = AccessTools.Method(
            typeof(CreatureCmd),
            nameof(CreatureCmd.Damage),
            [
                typeof(PlayerChoiceContext),
                typeof(IEnumerable<Creature>),
                typeof(decimal),
                typeof(ValueProp),
                typeof(Creature),
                typeof(CardModel),
                typeof(CardPlay),
            ]);
        return v111Core ?? throw new MissingMethodException(typeof(CreatureCmd).FullName, nameof(CreatureCmd.Damage));
    }

    [HarmonyPrefix]
    private static void Prefix(PlayerChoiceContext choiceContext, out PorcelainSealDamageCoordinator.DamageHitScope? __state)
    {
        __state = PorcelainSealDamageCoordinator.EnterLiveDamageCommand(choiceContext);
    }

    [HarmonyFinalizer]
    private static void Finalizer(PorcelainSealDamageCoordinator.DamageHitScope? __state)
    {
        PorcelainSealDamageCoordinator.ExitLiveDamageCommand(__state);
    }
}

[HarmonyPatch(typeof(PoisonPower), nameof(PoisonPower.CalculateTotalDamageNextTurn))]
internal static class PorcelainSealPoisonPreviewScopePatch
{
    [HarmonyPrefix]
    private static void Prefix(out int? __state)
    {
        __state = PorcelainSealDamageCoordinator.EnterSuppressedPreview();
    }

    [HarmonyFinalizer]
    private static void Finalizer(int? __state)
    {
        if (__state.HasValue)
            PorcelainSealDamageCoordinator.ExitSuppressedPreview(__state.Value);
    }
}

[HarmonyPatch(typeof(AttackIntent), nameof(AttackIntent.GetSingleDamage))]
internal static class PorcelainSealAttackIntentPreviewScopePatch
{
    [HarmonyPrefix]
    private static void Prefix(out int? __state)
    {
        __state = PorcelainSealDamageCoordinator.EnterSuppressedPreview();
    }

    [HarmonyFinalizer]
    private static void Finalizer(int? __state)
    {
        if (__state.HasValue)
            PorcelainSealDamageCoordinator.ExitSuppressedPreview(__state.Value);
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyDamage))]
internal static class PorcelainSealModifyDamagePatch
{
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(
        Creature? target,
        Creature? dealer,
        ValueProp props,
        CardModel? cardSource,
        CardPreviewMode previewMode,
        decimal __result)
    {
        PorcelainSealDamageCoordinator.StagePendingHit(target, dealer, __result, props, cardSource, previewMode);
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterModifyingDamageAmount))]
internal static class PorcelainSealAfterModifyingDamagePatch
{
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(
        IRunState runState,
        ICombatState? combatState,
        ref Task __result)
    {
        if (!PorcelainSealDamageCoordinator.TryPopPendingHit(out var scope, out var pending) ||
            scope is null ||
            pending is null)
        {
            return;
        }

        __result = PorcelainSealDamageCoordinator.WrapAfterModifyingDamageAsync(
            __result,
            scope,
            runState,
            combatState,
            pending);
    }
}
