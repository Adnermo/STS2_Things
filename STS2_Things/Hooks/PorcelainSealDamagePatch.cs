using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Compatibility;
using STS2_Things.Platform;
using STS2_Things.Potions;

namespace STS2_Things.Hooks;

/// <summary>
/// Intercepts live <see cref="CreatureCmd.Damage"/> executions directly inside the
/// <c>CreatureCmd.&lt;Damage&gt;d__*.MoveNext</c> async state machine immediately after
/// <see cref="Hook.AfterModifyingDamageAmount"/> (which runs before <c>GetDamageResults</c> on v114.0
/// and before <c>DamageBlockInternal</c> on v111.1), reading target/dealer/amount/props straight from
/// state-machine-local fields so <see cref="ThingsPorcelainSeal"/> shatters pre-damage deterministically
/// regardless of interleaved <see cref="Hook.ModifyDamage"/> previews, third-party hooks, or
/// <c>ExecutionContext</c> changes across multiplayer peers.
/// </summary>
internal static class PorcelainSealDamageCoordinator
{
    private static readonly HashSet<Creature> ActiveTriggeringTargets = new(ReferenceEqualityComparer.Instance);

    internal static Task AfterModifyingDamageInLiveCommandAsync(
        Task originalTask,
        IRunState runState,
        ICombatState? combatState,
        PlayerChoiceContext choiceContext,
        Creature? target,
        Creature? dealer,
        decimal modifiedAmount,
        ValueProp props,
        CardModel? cardSource)
    {
        if (target is not { IsPlayer: true, IsAlive: true, Block: > 0, Player: { } owner } ||
            dealer is not { IsAlive: true } ||
            dealer.Side == target.Side ||
            props.HasFlag(ValueProp.Unblockable) ||
            modifiedAmount <= 0m ||
            ExternalCombatSimulationGuard.IsActive(target) ||
            IsTargetTriggering(target) ||
            FindActiveSeal(owner) is null)
        {
            return originalTask;
        }

        return WrapAfterModifyingDamageAsync(
            originalTask,
            runState,
            combatState,
            choiceContext,
            target,
            dealer,
            modifiedAmount,
            props,
            cardSource);
    }

    private static async Task WrapAfterModifyingDamageAsync(
        Task originalTask,
        IRunState runState,
        ICombatState? combatState,
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature dealer,
        decimal modifiedAmount,
        ValueProp props,
        CardModel? cardSource)
    {
        await originalTask;

        if (!target.IsAlive || target.Block <= 0 || target.Player is not { } owner)
            return;

        if (!TryEnterTriggering(target))
            return;

        try
        {
            int guard = 0;
            while (guard++ < 16 && target.IsAlive && target.Block > 0)
            {
                decimal effectiveDamage = Sts2VersionSeam.GetEffectiveDamageHittingBlock(
                    runState,
                    combatState,
                    target,
                    modifiedAmount,
                    props,
                    dealer,
                    cardSource);
                if (effectiveDamage < target.Block)
                    break;

                ThingsPorcelainSeal? seal = FindActiveSeal(owner);
                if (seal is null)
                    break;

                await seal.TriggerOnBlockBrokenAsync(choiceContext, target, dealer);
            }
        }
        finally
        {
            ExitTriggering(target);
        }
    }

    private static bool IsTargetTriggering(Creature target)
    {
        lock (ActiveTriggeringTargets)
            return ActiveTriggeringTargets.Contains(target);
    }

    private static bool TryEnterTriggering(Creature target)
    {
        lock (ActiveTriggeringTargets)
            return ActiveTriggeringTargets.Add(target);
    }

    private static void ExitTriggering(Creature target)
    {
        lock (ActiveTriggeringTargets)
            ActiveTriggeringTargets.Remove(target);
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
internal static class PorcelainSealCreatureCmdDamageMoveNextPatch
{
    private const BindingFlags InstanceFieldFlags =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly MethodInfo AfterModifyingDamageAmountMethod =
        AccessTools.Method(
            typeof(Hook),
            nameof(Hook.AfterModifyingDamageAmount),
            [
                typeof(IRunState),
                typeof(ICombatState),
                typeof(CardModel),
                typeof(IEnumerable<AbstractModel>),
            ])
        ?? throw new MissingMethodException(typeof(Hook).FullName, nameof(Hook.AfterModifyingDamageAmount));

    private static readonly MethodInfo BeforeDamageReceivedMethod =
        AccessTools.Method(
            typeof(Hook),
            nameof(Hook.BeforeDamageReceived),
            [
                typeof(PlayerChoiceContext),
                typeof(IRunState),
                typeof(ICombatState),
                typeof(Creature),
                typeof(decimal),
                typeof(ValueProp),
                typeof(Creature),
                typeof(CardModel),
            ])
        ?? throw new MissingMethodException(typeof(Hook).FullName, nameof(Hook.BeforeDamageReceived));

    private static readonly MethodInfo CoordinatorHookMethod =
        AccessTools.Method(
            typeof(PorcelainSealDamageCoordinator),
            nameof(PorcelainSealDamageCoordinator.AfterModifyingDamageInLiveCommandAsync))
        ?? throw new MissingMethodException(
            typeof(PorcelainSealDamageCoordinator).FullName,
            nameof(PorcelainSealDamageCoordinator.AfterModifyingDamageInLiveCommandAsync));

    internal static bool IsTranspilerInstalled { get; private set; }
    internal static string MatchedAnchorName { get; private set; } = "none";

    private static MethodInfo ResolveCoreDamageMethod()
    {
        MethodInfo? v113Core = typeof(CreatureCmd)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(static m =>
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

    private static MethodBase TargetMethod()
    {
        MethodInfo coreDamageMethod = ResolveCoreDamageMethod();
        AsyncStateMachineAttribute? attr = coreDamageMethod.GetCustomAttribute<AsyncStateMachineAttribute>();
        if (attr?.StateMachineType is not { } stateMachineType)
        {
            throw new InvalidOperationException(
                $"Expected [AsyncStateMachine] on {coreDamageMethod.DeclaringType?.FullName}.{coreDamageMethod.Name}.");
        }

        return AccessTools.DeclaredMethod(stateMachineType, nameof(IAsyncStateMachine.MoveNext))
            ?? throw new MissingMethodException(stateMachineType.FullName, nameof(IAsyncStateMachine.MoveNext));
    }

    [HarmonyTranspiler]
    [HarmonyPriority(Priority.Last)]
    private static IEnumerable<CodeInstruction> Transpiler(
        IEnumerable<CodeInstruction> instructions,
        MethodBase original)
    {
        IsTranspilerInstalled = false;
        MatchedAnchorName = "none";

        List<CodeInstruction> input = instructions.ToList();
        Type stateMachineType = original.DeclaringType
            ?? throw new InvalidOperationException("CreatureCmd.Damage MoveNext has no declaring type.");

        FieldInfo[] fields = stateMachineType.GetFields(InstanceFieldFlags);
        FieldInfo runStateField = RequireSingleField(
            stateMachineType,
            fields,
            static f => f.FieldType == typeof(IRunState),
            "IRunState");
        FieldInfo combatStateField = RequireSingleField(
            stateMachineType,
            fields,
            static f => f.FieldType == typeof(ICombatState),
            "ICombatState");
        FieldInfo choiceContextField = RequireNamedField(
            stateMachineType,
            "choiceContext",
            typeof(PlayerChoiceContext));
        FieldInfo originalTargetField = RequireSingleField(
            stateMachineType,
            fields,
            static f => f.Name.StartsWith("<originalTarget>", StringComparison.Ordinal) &&
                        f.FieldType == typeof(Creature),
            "<originalTarget> (Creature)");
        FieldInfo dealerField = RequireNamedField(
            stateMachineType,
            "dealer",
            typeof(Creature));
        FieldInfo modifiedAmountField = RequireSingleField(
            stateMachineType,
            fields,
            static f => f.Name.StartsWith("<modifiedAmount>", StringComparison.Ordinal) &&
                        f.FieldType == typeof(decimal),
            "<modifiedAmount> (decimal)");
        FieldInfo cardSourceField = RequireNamedField(
            stateMachineType,
            "cardSource",
            typeof(CardModel));

        // On both v114.0/v115.0 (<Damage>d__13) and v111.1 (<Damage>d__12), MoveNext copies this.props into
        // <>8__1.props at entry and reads <>8__1.props at Hook.ModifyDamage / GetDamageResults /
        // DamageBlockInternal. Prefer the exact same <>8__1.props closure slot, with direct this.props fallback.
        FieldInfo? displayClassField = fields.FirstOrDefault(static f =>
            f.Name.StartsWith("<>8__", StringComparison.Ordinal) &&
            AccessTools.Field(f.FieldType, "props")?.FieldType == typeof(ValueProp));
        FieldInfo? displayClassPropsField = displayClassField is not null
            ? AccessTools.Field(displayClassField.FieldType, "props")
            : null;
        FieldInfo? directPropsField = displayClassPropsField is null
            ? RequireNamedField(stateMachineType, "props", typeof(ValueProp))
            : null;

        // Primary anchor: Hook.AfterModifyingDamageAmount (keeps exact pre-VFX timing on vanilla IL).
        // Secondary anchor: Hook.BeforeDamageReceived (still pre-GetDamageResults/ApplyDamageResults on v115.0
        // and pre-DamageBlockInternal on v111.1) when an earlier Priority.Normal transpiler (such as figure_Saya)
        // replaced Hook.AfterModifyingDamageAmount before our Priority.Last pass ran.
        MethodInfo? anchorMethod = null;
        string anchorName = "none";
        if (CountCalls(input, AfterModifyingDamageAmountMethod) == 1)
        {
            anchorMethod = AfterModifyingDamageAmountMethod;
            anchorName = nameof(Hook.AfterModifyingDamageAmount);
        }
        else if (CountCalls(input, BeforeDamageReceivedMethod) == 1)
        {
            anchorMethod = BeforeDamageReceivedMethod;
            anchorName = nameof(Hook.BeforeDamageReceived);
        }
        else
        {
            Log.Warn(
                $"PorcelainSealCreatureCmdDamageMoveNextPatch found neither unique Hook.AfterModifyingDamageAmount " +
                $"nor Hook.BeforeDamageReceived call in {stateMachineType.FullName}.MoveNext; falling back to " +
                $"Hook.BeforeDamageReceived postfix.");
            return input;
        }

        var output = new List<CodeInstruction>(input.Count + 16);
        foreach (CodeInstruction instruction in input)
        {
            output.Add(instruction);

            if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                instruction.operand is MethodInfo called &&
                called == anchorMethod)
            {
                // Task returned by the anchor Hook method is already on top of the evaluation stack.
                output.Add(new CodeInstruction(OpCodes.Ldarg_0));
                output.Add(new CodeInstruction(OpCodes.Ldfld, runStateField));

                output.Add(new CodeInstruction(OpCodes.Ldarg_0));
                output.Add(new CodeInstruction(OpCodes.Ldfld, combatStateField));

                output.Add(new CodeInstruction(OpCodes.Ldarg_0));
                output.Add(new CodeInstruction(OpCodes.Ldfld, choiceContextField));

                output.Add(new CodeInstruction(OpCodes.Ldarg_0));
                output.Add(new CodeInstruction(OpCodes.Ldfld, originalTargetField));

                output.Add(new CodeInstruction(OpCodes.Ldarg_0));
                output.Add(new CodeInstruction(OpCodes.Ldfld, dealerField));

                output.Add(new CodeInstruction(OpCodes.Ldarg_0));
                output.Add(new CodeInstruction(OpCodes.Ldfld, modifiedAmountField));

                if (displayClassField is not null && displayClassPropsField is not null)
                {
                    output.Add(new CodeInstruction(OpCodes.Ldarg_0));
                    output.Add(new CodeInstruction(OpCodes.Ldfld, displayClassField));
                    output.Add(new CodeInstruction(OpCodes.Ldfld, displayClassPropsField));
                }
                else
                {
                    output.Add(new CodeInstruction(OpCodes.Ldarg_0));
                    output.Add(new CodeInstruction(OpCodes.Ldfld, directPropsField!));
                }

                output.Add(new CodeInstruction(OpCodes.Ldarg_0));
                output.Add(new CodeInstruction(OpCodes.Ldfld, cardSourceField));

                output.Add(new CodeInstruction(OpCodes.Call, CoordinatorHookMethod));
            }
        }

        IsTranspilerInstalled = true;
        MatchedAnchorName = anchorName;
        return output;
    }

    private static int CountCalls(List<CodeInstruction> instructions, MethodInfo target)
    {
        int count = 0;
        for (int i = 0; i < instructions.Count; i++)
        {
            CodeInstruction instruction = instructions[i];
            if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                instruction.operand is MethodInfo called &&
                called == target)
            {
                count++;
            }
        }
        return count;
    }

    private static FieldInfo RequireSingleField(
        Type declaringType,
        FieldInfo[] fields,
        Func<FieldInfo, bool> predicate,
        string description)
    {
        FieldInfo[] matches = fields.Where(predicate).ToArray();
        if (matches.Length != 1)
        {
            throw new InvalidOperationException(
                $"Expected exactly 1 {description} field on {declaringType.FullName}, found {matches.Length}.");
        }

        return matches[0];
    }

    private static FieldInfo RequireNamedField(Type declaringType, string name, Type expectedType)
    {
        FieldInfo? field = AccessTools.Field(declaringType, name);
        if (field is null || field.FieldType != expectedType)
        {
            throw new InvalidOperationException(
                $"Expected field '{name}' of type {expectedType.FullName} on {declaringType.FullName}.");
        }

        return field;
    }
}

/// <summary>
/// Tertiary fallback for <see cref="PorcelainSealCreatureCmdDamageMoveNextPatch"/> when an external mod
/// completely replaces both <c>Hook.AfterModifyingDamageAmount</c> and <c>Hook.BeforeDamageReceived</c> inside
/// <c>CreatureCmd.&lt;Damage&gt;d__*.MoveNext</c>. Acts as an O(1) no-op whenever the transpiler is installed.
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeDamageReceived))]
internal static class PorcelainSealBeforeDamageReceivedFallbackPatch
{
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(
        PlayerChoiceContext choiceContext,
        IRunState runState,
        ICombatState? combatState,
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        ref Task __result)
    {
        if (PorcelainSealCreatureCmdDamageMoveNextPatch.IsTranspilerInstalled)
            return;

        __result = PorcelainSealDamageCoordinator.AfterModifyingDamageInLiveCommandAsync(
            __result,
            runState,
            combatState,
            choiceContext,
            target,
            dealer,
            amount,
            props,
            cardSource);
    }
}
