using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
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
/// Thread-local description formatting scope active strictly while
/// <see cref="CardModel.GetDescriptionForPile"/> formats a card afflicted with
/// <see cref="ThingsScribbled"/>. Ensures only that card's own reduced
/// <see cref="DynamicVar"/> placeholders emit <c>[things_sc_old]</c> + <c>[things_sc_new]</c>
/// BBCode, leaving tooltips, logs, upgrade previews, and non-scribbled cards untouched.
/// </summary>
internal sealed class ScribbledDescriptionScope
{
    [ThreadStatic]
    private static Stack<ScribbledDescriptionScope>? _stack;

    public CardModel Card { get; }
    public ThingsScribbled Scribble { get; }
    public int NextSlot { get; set; }

    private ScribbledDescriptionScope(CardModel card, ThingsScribbled scribble)
    {
        Card = card;
        Scribble = scribble;
    }

    public static ScribbledDescriptionScope? Current =>
        _stack is { Count: > 0 } ? _stack.Peek() : null;

    public static bool EnterIfApplicable(CardModel card)
    {
        if (card.Affliction is not ThingsScribbled scribble || !scribble.HasAnySlashedNumbers)
            return false;

        _stack ??= new Stack<ScribbledDescriptionScope>();
        _stack.Push(new ScribbledDescriptionScope(card, scribble));
        return true;
    }

    public static void Exit()
    {
        if (_stack is { Count: > 0 })
            _stack.Pop();
    }

    public static bool TryFormatDynamicVar(DynamicVar dv, ref string result)
    {
        ScribbledDescriptionScope? scope = Current;
        if (scope == null)
            return false;

        if (!scope.Card.DynamicVars.TryGetValue(dv.Name, out DynamicVar? owned) || !ReferenceEquals(owned, dv))
            return false;

        if (!scope.Scribble.TryGetDisplayPair(dv.Name, out int origValue, out int newValue))
            return false;

        int slot = scope.NextSlot++;
        result = $"[things_sc_old slot={slot}]{origValue}[/things_sc_old] [things_sc_new slot={slot}]{newValue}[/things_sc_new]";
        return true;
    }
}

/// <summary>
/// Post-multiplicative, pre-Cap final-value reduction for Damage on <see cref="ThingsScribbled"/> cards.
/// Applies deterministically after all vanilla Additive + Multiplicative (+ MultiplicativeLate on v114)
/// hooks and strictly BEFORE <see cref="ModifyDamageHookType.Cap"/> (Intangible, Prism Refraction,
/// Tower Pivot, etc.), while excluding self-HP-loss (<c>HpLossVar</c> on <c>cardSource.Owner.Creature</c>)
/// so displayed and dealt damage match identically across v111.1 &amp; v114.0.
/// </summary>
[HarmonyPatch]
internal static class ScribbledDamageHookPatch
{
    private readonly record struct ScribbledDamageState(bool Active, decimal Ratio, bool DeferredCap);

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
        out ScribbledDamageState __state)
    {
        if (!modifyDamageHookType.HasFlag(ModifyDamageHookType.Multiplicative) ||
            cardSource?.Affliction is not ThingsScribbled scribble ||
            scribble.SuppressHooks ||
            !scribble.IsInitialized ||
            !scribble.TryGetDamageRatio(cardSource, damage, props, target, out decimal ratio))
        {
            __state = default;
            return;
        }

        bool deferredCap = modifyDamageHookType.HasFlag(ModifyDamageHookType.Cap);
        if (deferredCap)
        {
            modifyDamageHookType &= ~ModifyDamageHookType.Cap;
        }

        __state = new ScribbledDamageState(Active: true, Ratio: ratio, DeferredCap: deferredCap);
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
        ScribbledDamageState __state,
        ref decimal __result)
    {
        if (!__state.Active)
            return;

        int pre = (int)Math.Max(0m, __result);
        if (pre > 1)
        {
            __result = ThingsScribbled.ComputeScribbledValue(pre, __state.Ratio);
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
/// Post-hook final-value reduction for Block on <see cref="ThingsScribbled"/> cards (after Dexterity / Frail / etc.).
/// </summary>
[HarmonyPatch]
internal static class ScribbledBlockHookPatch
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
        ]);

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(
        decimal block,
        CardModel? cardSource,
        ref decimal __result)
    {
        if (cardSource?.Affliction is not ThingsScribbled scribble || scribble.SuppressHooks || !scribble.IsInitialized)
            return;

        int pre = (int)Math.Max(0m, __result);
        if (pre <= 1)
            return;

        if (scribble.TryGetBlockRatio(cardSource, block, out decimal ratio))
        {
            __result = ThingsScribbled.ComputeScribbledValue(pre, ratio);
        }
    }
}

/// <summary>
/// Post-hook final-value reduction for positive Power stack amounts applied by <see cref="ThingsScribbled"/> cards.
/// </summary>
[HarmonyPatch]
internal static class ScribbledPowerAmountHookPatch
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
        ]);

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(
        PowerModel power,
        decimal amount,
        CardModel? cardSource,
        ref decimal __result)
    {
        if (amount <= 0m)
            return;
        if (cardSource?.Affliction is not ThingsScribbled scribble || scribble.SuppressHooks || !scribble.IsInitialized)
            return;

        int pre = (int)Math.Max(0m, __result);
        if (pre <= 1)
            return;

        if (scribble.TryGetPowerRatio(cardSource, power, out decimal ratio))
        {
            __result = ThingsScribbled.ComputeScribbledValue(pre, ratio);
        }
    }
}

/// <summary>
/// Two-phase preview synchronizer on <see cref="CardModel.UpdateDynamicVarPreview"/>:
/// Lets vanilla compute the exact unscribbled post-modifier preview (Strength, Dexterity, Vulnerable,
/// Weak, Frail, Enchantments, CalculatedDamage, multi-target AOE, etc.) in a single pass with
/// <see cref="ThingsScribbled.SuppressHooks"/> enabled, then writes the exact scribbled preview values
/// and records every <c>(original, scribbled)</c> display pair for the card's text renderer.
/// </summary>
[HarmonyPatch(
    typeof(CardModel),
    nameof(CardModel.UpdateDynamicVarPreview),
    typeof(CardPreviewMode),
    typeof(Creature),
    typeof(DynamicVarSet))]
internal static class ScribbledCardPreviewPatch
{
    private static void Prefix(
        CardModel __instance,
        CardPreviewMode previewMode,
        DynamicVarSet dynamicVarSet,
        out ThingsScribbled? __state)
    {
        __state = null;
        if (__instance.Affliction is ThingsScribbled scribble &&
            scribble.IsInitialized &&
            ReferenceEquals(dynamicVarSet, __instance.DynamicVars))
        {
            if (previewMode == CardPreviewMode.Upgrade && __instance.Pile == null)
            {
                scribble.RestoreUnscribbledStateForPreview(__instance);
            }

            scribble.SuppressHooks = true;
            __state = scribble;
        }
    }

    private static void Finalizer(
        CardModel __instance,
        CardPreviewMode previewMode,
        Creature? target,
        DynamicVarSet dynamicVarSet,
        ThingsScribbled? __state,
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
/// Opens <see cref="ScribbledDescriptionScope"/> while <see cref="CardModel.GetDescriptionForPile"/>
/// formats a scribbled card's normal combat description.
/// </summary>
[HarmonyPatch(
    typeof(CardModel),
    nameof(CardModel.GetDescriptionForPile),
    typeof(PileType),
    typeof(Creature))]
internal static class ScribbledCardDescriptionScopePatch
{
    private static void Prefix(CardModel __instance, out bool __state)
    {
        __state = ScribbledDescriptionScope.EnterIfApplicable(__instance);
    }

    private static void Finalizer(bool __state)
    {
        if (__state)
            ScribbledDescriptionScope.Exit();
    }
}

/// <summary>
/// Formats <c>{Var:diff()}</c> / <c>{Var:inverseDiff()}</c> placeholders on scribbled cards as
/// <c>[things_sc_old slot=N]orig[/things_sc_old] [things_sc_new slot=N]new[/things_sc_new]</c>.
/// </summary>
[HarmonyPatch(typeof(DynamicVar), nameof(DynamicVar.ToHighlightedString), typeof(bool))]
internal static class ScribbledDynamicVarHighlightedPatch
{
    private static void Postfix(DynamicVar __instance, ref string __result)
    {
        ScribbledDescriptionScope.TryFormatDynamicVar(__instance, ref __result);
    }
}

/// <summary>
/// Formats bare <c>{Var}</c> placeholders (without <c>:diff()</c>) on scribbled cards identically.
/// </summary>
[HarmonyPatch(typeof(DynamicVar), nameof(DynamicVar.ToString), new Type[0])]
internal static class ScribbledDynamicVarToStringPatch
{
    private static void Postfix(DynamicVar __instance, ref string __result)
    {
        ScribbledDescriptionScope.TryFormatDynamicVar(__instance, ref __result);
    }
}

/// <summary>
/// Ensures <see cref="NScribbleSlashLayer"/> and its per-card custom <see cref="RichTextEffect"/>s
/// are attached to <see cref="NCard"/>'s description label before text parsing, and cleanly cleared
/// when the affliction washes off or the pooled <see cref="NCard"/> is reused.
/// </summary>
[HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals), typeof(PileType), typeof(CardPreviewMode))]
internal static class ScribbledCardVisualsPatch
{
    private static readonly FieldInfo? DescriptionLabelField =
        AccessTools.Field(typeof(NCard), "_descriptionLabel");
    private static readonly ConditionalWeakTable<NCard, object> TouchedCards = new();
    private static readonly object TouchedSentinel = new();

    private static MegaRichTextLabel? GetDescriptionLabel(NCard cardNode)
    {
        if (DescriptionLabelField?.GetValue(cardNode) is MegaRichTextLabel label && GodotObject.IsInstanceValid(label))
            return label;
        return cardNode.GetNodeOrNull<MegaRichTextLabel>("%DescriptionLabel");
    }

    private static void Prefix(NCard __instance, CardPreviewMode previewMode)
    {
        if (!__instance.IsNodeReady() || __instance.Model == null)
            return;

        if (__instance.Model.Affliction is not ThingsScribbled scribble || !scribble.IsInitialized)
            return;

        if (previewMode == CardPreviewMode.Upgrade)
        {
            if (__instance.Model.Pile == null)
                scribble.RestoreUnscribbledStateForPreview(__instance.Model);
            return;
        }

        MegaRichTextLabel? label = GetDescriptionLabel(__instance);
        if (label == null)
            return;

        NScribbleSlashLayer? layer = NScribbleSlashLayer.GetOrAttach(__instance, label);
        if (layer != null)
        {
            if (!TouchedCards.TryGetValue(__instance, out _))
                TouchedCards.AddOrUpdate(__instance, TouchedSentinel);
            if (label.CustomEffects.Count > 0)
            {
                layer.EnsureEffectsInstalled(label);
            }
        }
    }

    private static void Postfix(NCard __instance, CardPreviewMode previewMode)
    {
        if (!__instance.IsNodeReady() || __instance.Model == null)
            return;

        bool hasScribbledAffliction = __instance.Model.Affliction is ThingsScribbled;
        bool wasTouched = TouchedCards.TryGetValue(__instance, out _);
        if (!hasScribbledAffliction && !wasTouched)
            return;

        MegaRichTextLabel? label = GetDescriptionLabel(__instance);
        if (label == null)
        {
            if (!hasScribbledAffliction)
                TouchedCards.Remove(__instance);
            return;
        }

        if (previewMode != CardPreviewMode.Upgrade &&
            __instance.Model.Affliction is ThingsScribbled scribble &&
            scribble.HasAnySlashedNumbers)
        {
            NScribbleSlashLayer? layer = NScribbleSlashLayer.GetOrAttach(__instance, label);
            if (layer == null)
                return;

            if (!wasTouched)
                TouchedCards.AddOrUpdate(__instance, TouchedSentinel);
            bool needsReparse = !layer.AreEffectsInstalled(label);
            layer.EnsureEffectsInstalled(label);
            layer.SyncAffliction(scribble);
            if (needsReparse)
            {
                label.ParseBbcode(label.Text);
            }
        }
        else
        {
            if (label.GetNodeOrNull<NScribbleSlashLayer>(NScribbleSlashLayer.NodeName) is { } existing &&
                GodotObject.IsInstanceValid(existing))
            {
                existing.ClearSlashes();
            }

            if (!hasScribbledAffliction)
                TouchedCards.Remove(__instance);
        }
    }
}

/// <summary>
/// Restores un-scribbled <c>DirectValue</c> base values and scrambled energy cost BEFORE
/// <see cref="CardModel.UpgradeInternal"/> runs on detached upgrade-preview clones
/// (<c>NInspectCardScreen</c>, <c>NUpgradePreview</c>, <c>NGridCardHolder</c>,
/// <c>NDeckUpgradeSelectScreen</c>), so upgrade previews never inherit Scribbled deltas or
/// scrambled costs. Live combat cards (<c>Pile != null</c>) are untouched.
/// </summary>
[HarmonyPatch]
internal static class ScribbledCardUpgradePreviewPatch
{
    private static MethodBase TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(CardModel), nameof(CardModel.UpgradeInternal))!;

    private static void Prefix(CardModel __instance)
    {
        if (__instance.Pile == null &&
            __instance.Affliction is ThingsScribbled scribble &&
            scribble.IsInitialized)
        {
            scribble.RestoreUnscribbledStateForPreview(__instance);
        }
    }
}

/// <summary>
/// Clears Scribbled preview state on detached clones downgraded in <c>NInspectCardScreen</c>
/// (un-ticking "Show Upgrade" on an already-upgraded Scribbled card) so canonical vars reset
/// by <see cref="CardModel.DowngradeInternal"/> never pair with stale Scribbled deltas or cost.
/// </summary>
[HarmonyPatch]
internal static class ScribbledCardDowngradePreviewPatch
{
    private static MethodBase TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(CardModel), nameof(CardModel.DowngradeInternal))!;

    private static void Prefix(CardModel __instance)
    {
        if (__instance.Pile == null &&
            __instance.Affliction is ThingsScribbled scribble &&
            scribble.IsInitialized)
        {
            scribble.DisableForDetachedPreview(__instance);
        }
    }
}
