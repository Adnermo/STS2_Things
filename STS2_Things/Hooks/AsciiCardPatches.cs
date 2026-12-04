using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Visuals;

namespace STS2_Things.Hooks;

/// <summary>
/// Captures whether a <see cref="ThingsAsciiEncoded"/> card was played from the leftmost (<c>×2</c>)
/// or trailing (<c>÷2</c>) slot BEFORE <see cref="CardModel.OnPlayWrapper"/> removes the card from
/// <see cref="PileType.Hand"/> into <see cref="PileType.Play"/> (so Energy/Star cost, Damage, Block,
/// Powers, and DirectValues all execute cleanly under the exact hand position at play time across
/// both v114.0 and v111.1).
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.OnPlayWrapper))]
internal static class AsciiCardOnPlaySnapshotPatch
{
    private static void Prefix(CardModel __instance)
    {
        if (__instance?.Affliction is ThingsAsciiEncoded encoded &&
            __instance.Pile?.Type == PileType.Hand)
        {
            encoded.SnapshotModeForPlay(__instance);
        }
    }
}

/// <summary>
/// Post-multiplicative, pre-Cap final-value scaling (<c>×2</c> leftmost / <c>÷2</c> trailing) for Damage
/// on <see cref="ThingsAsciiEncoded"/> cards. Runs after all vanilla Additive + Multiplicative hooks and
/// strictly BEFORE <see cref="ModifyDamageHookType.Cap"/> (Intangible, Prism Refraction, Tower Pivot, etc.).
/// </summary>
[HarmonyPatch]
internal static class AsciiDamageHookPatch
{
    private readonly record struct AsciiDamageState(bool Active, AsciiScaleMode Mode, bool DeferredCap);

    private delegate decimal ModifyDamageInternalDelegate(
        IRunState runState,
        ICombatState? combatState,
        Creature? target,
        Creature? dealer,
        decimal damage,
        ValueProp props,
        CardModel? cardSource,
        CardPlay? cardPlay,
        ModifyDamageHookType modifyDamageHookType,
        out List<AbstractModel> modifiers);

    private static readonly MethodInfo ModifyDamageInternalMethod = AccessTools.DeclaredMethod(
        typeof(Hook),
        "ModifyDamageInternal",
        [
            typeof(IRunState),
            typeof(ICombatState),
            typeof(Creature),
            typeof(Creature),
            typeof(decimal),
            typeof(ValueProp),
            typeof(CardModel),
            typeof(CardPlay),
            typeof(ModifyDamageHookType),
            typeof(List<AbstractModel>).MakeByRefType(),
        ])!;

    private static ModifyDamageInternalDelegate? _invokeModifyDamageInternal;

    internal static bool IsInstalled { get; private set; }

    private static ModifyDamageInternalDelegate InvokeModifyDamageInternal =>
        _invokeModifyDamageInternal ??= (ModifyDamageInternalDelegate)Delegate.CreateDelegate(
            typeof(ModifyDamageInternalDelegate),
            ModifyDamageInternalMethod);

    private static MethodBase TargetMethod()
    {
        IsInstalled = true;
        return ModifyDamageInternalMethod;
    }

    private static void Prefix(
        Creature? target,
        decimal damage,
        ValueProp props,
        CardModel? cardSource,
        ref ModifyDamageHookType modifyDamageHookType,
        out AsciiDamageState __state)
    {
        if (!modifyDamageHookType.HasFlag(ModifyDamageHookType.Multiplicative) ||
            cardSource?.Affliction is not ThingsAsciiEncoded encoded ||
            encoded.SuppressHooks ||
            !encoded.IsInitialized ||
            !encoded.TryGetDamageMode(cardSource, damage, props, target, out AsciiScaleMode mode))
        {
            __state = default;
            return;
        }

        bool deferredCap = modifyDamageHookType.HasFlag(ModifyDamageHookType.Cap);
        if (deferredCap)
        {
            modifyDamageHookType &= ~ModifyDamageHookType.Cap;
        }

        __state = new AsciiDamageState(Active: true, Mode: mode, DeferredCap: deferredCap);
    }

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(
        IRunState runState,
        ICombatState? combatState,
        Creature? target,
        Creature? dealer,
        ValueProp props,
        CardModel? cardSource,
        CardPlay? cardPlay,
        ref List<AbstractModel> modifiers,
        AsciiDamageState __state,
        ref decimal __result)
    {
        if (!__state.Active)
            return;

        int pre = (int)Math.Max(0m, __result);
        if (pre > 0)
        {
            __result = ThingsAsciiEncoded.ComputeScaledValue(pre, __state.Mode);
        }

        if (__state.DeferredCap)
        {
            decimal capped = InvokeModifyDamageInternal(
                runState,
                combatState,
                target,
                dealer,
                __result,
                props,
                cardSource,
                cardPlay,
                ModifyDamageHookType.Cap,
                out List<AbstractModel> capModifiers);
            __result = capped;
            if (capModifiers.Count > 0)
            {
                modifiers.AddRange(capModifiers);
            }
        }
    }
}

/// <summary>
/// Post-hook final-value scaling (<c>×2</c> leftmost / <c>÷2</c> trailing) for Block on
/// <see cref="ThingsAsciiEncoded"/> cards (after Dexterity / Frail / etc.).
/// </summary>
[HarmonyPatch]
internal static class AsciiBlockHookPatch
{
    private static MethodBase TargetMethod() => AccessTools.DeclaredMethod(
        typeof(Hook),
        nameof(Hook.ModifyBlock),
        [
            typeof(ICombatState),
            typeof(Creature),
            typeof(decimal),
            typeof(ValueProp),
            typeof(CardModel),
            typeof(CardPlay),
            typeof(IEnumerable<AbstractModel>).MakeByRefType(),
        ])!;

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(
        CardModel? cardSource,
        ref decimal __result)
    {
        if (cardSource?.Affliction is not ThingsAsciiEncoded encoded ||
            encoded.SuppressHooks ||
            !encoded.IsInitialized)
            return;

        int pre = (int)Math.Max(0m, __result);
        if (pre <= 0)
            return;

        if (encoded.TryGetBlockMode(cardSource, out AsciiScaleMode mode))
        {
            __result = ThingsAsciiEncoded.ComputeScaledValue(pre, mode);
        }
    }
}

/// <summary>
/// Post-hook final-value scaling (<c>×2</c> leftmost / <c>÷2</c> trailing, minimum 1) for positive
/// Power stack amounts applied by <see cref="ThingsAsciiEncoded"/> cards.
/// </summary>
[HarmonyPatch]
internal static class AsciiPowerAmountHookPatch
{
    private static MethodBase TargetMethod() => AccessTools.DeclaredMethod(
        typeof(Hook),
        nameof(Hook.ModifyPowerAmountGiven),
        [
            typeof(ICombatState),
            typeof(PowerModel),
            typeof(Creature),
            typeof(decimal),
            typeof(Creature),
            typeof(CardModel),
            typeof(IEnumerable<AbstractModel>).MakeByRefType(),
        ])!;

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(
        PowerModel power,
        decimal amount,
        CardModel? cardSource,
        ref decimal __result)
    {
        if (amount <= 0m)
            return;
        if (cardSource?.Affliction is not ThingsAsciiEncoded encoded ||
            encoded.SuppressHooks ||
            !encoded.IsInitialized)
            return;

        int pre = (int)Math.Max(0m, __result);
        if (pre <= 0)
            return;

        if (encoded.TryGetPowerMode(cardSource, power, out AsciiScaleMode mode))
        {
            __result = ThingsAsciiEncoded.ComputeScaledValue(pre, mode);
        }
    }
}

/// <summary>
/// Two-phase preview synchronizer on <see cref="CardModel.UpdateDynamicVarPreview"/> for
/// <see cref="ThingsAsciiEncoded"/> cards: keeps vanilla modifier math exact and preserves
/// <see cref="DynamicVar.EnchantedValue"/> at original base so doubled values highlight green
/// and halved values highlight red natively.
/// </summary>
[HarmonyPatch(
    typeof(CardModel),
    nameof(CardModel.UpdateDynamicVarPreview),
    typeof(CardPreviewMode),
    typeof(Creature),
    typeof(DynamicVarSet))]
internal static class AsciiCardPreviewPatch
{
    private static void Prefix(
        CardModel __instance,
        CardPreviewMode previewMode,
        DynamicVarSet dynamicVarSet,
        out ThingsAsciiEncoded? __state)
    {
        __state = null;
        if (__instance.Affliction is ThingsAsciiEncoded encoded &&
            encoded.IsInitialized &&
            ReferenceEquals(dynamicVarSet, __instance.DynamicVars))
        {
            if (previewMode == CardPreviewMode.Upgrade && __instance.Pile == null)
            {
                encoded.RestoreUnscaledStateForPreview(__instance);
            }

            encoded.SuppressHooks = true;
            __state = encoded;
        }
    }

    private static void Finalizer(
        CardModel __instance,
        CardPreviewMode previewMode,
        Creature? target,
        DynamicVarSet dynamicVarSet,
        ThingsAsciiEncoded? __state,
        Exception? __exception)
    {
        if (__state == null)
            return;

        __state.SuppressHooks = false;
        if (__exception == null && previewMode != CardPreviewMode.Upgrade)
        {
            __state.ApplyPreviewPassResults(__instance, previewMode, target, dynamicVarSet);
        }
    }
}

/// <summary>
/// Ensures detached upgrade-preview clones never inherit active ASCII DirectValue scaling deltas.
/// </summary>
[HarmonyPatch]
internal static class AsciiCardUpgradePreviewPatch
{
    private static MethodBase TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(CardModel), nameof(CardModel.UpgradeInternal))!;

    private static void Prefix(CardModel __instance)
    {
        if (__instance.Pile == null &&
            __instance.Affliction is ThingsAsciiEncoded encoded &&
            encoded.IsInitialized)
        {
            encoded.RestoreUnscaledStateForPreview(__instance);
        }
    }
}

[HarmonyPatch]
internal static class AsciiCardDowngradePreviewPatch
{
    private static MethodBase TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(CardModel), nameof(CardModel.DowngradeInternal))!;

    private static void Prefix(CardModel __instance)
    {
        if (__instance.Pile == null &&
            __instance.Affliction is ThingsAsciiEncoded encoded &&
            encoded.IsInitialized)
        {
            encoded.DisableForDetachedPreview(__instance);
        }
    }
}

/// <summary>
/// Keeps <see cref="NAsciiCardOverlay"/> synced with the card's live position scaling mode
/// (<c>[首位 ×2]</c> vs <c>[其余 ÷2]</c>) while leaving the card's original portrait and title intact.
/// Hides cleanly on upgrade previews or once the affliction clears.
/// </summary>
[HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals), typeof(PileType), typeof(CardPreviewMode))]
internal static class AsciiCardVisualsPatch
{
    private static readonly ConditionalWeakTable<NCard, object> TouchedCards = new();
    private static readonly object TouchedSentinel = new();

    private static void Postfix(NCard __instance, CardPreviewMode previewMode)
    {
        if (!__instance.IsNodeReady() || __instance.Model == null)
            return;

        bool hasAsciiAffliction = __instance.Model.Affliction is ThingsAsciiEncoded;
        bool wasTouched = TouchedCards.TryGetValue(__instance, out _);
        if (!hasAsciiAffliction && !wasTouched)
            return;

        if (hasAsciiAffliction && !wasTouched)
            TouchedCards.AddOrUpdate(__instance, TouchedSentinel);

        if (previewMode == CardPreviewMode.Upgrade &&
            __instance.Model.Pile == null &&
            __instance.Model.Affliction is ThingsAsciiEncoded upgradeEncoded &&
            upgradeEncoded.IsInitialized)
        {
            upgradeEncoded.RestoreUnscaledStateForPreview(__instance.Model);
        }

        NAsciiCardOverlay? overlay = NAsciiCardOverlay.FindOverlay(__instance);
        if (overlay == null)
        {
            if (!hasAsciiAffliction)
                TouchedCards.Remove(__instance);
            return;
        }

        if (hasAsciiAffliction &&
            previewMode != CardPreviewMode.Upgrade)
        {
            overlay.Visible = true;
            overlay.SyncFromCard(__instance, __instance.Model, previewMode);
        }
        else
        {
            overlay.Visible = false;
            if (!hasAsciiAffliction)
                TouchedCards.Remove(__instance);
        }
    }
}
