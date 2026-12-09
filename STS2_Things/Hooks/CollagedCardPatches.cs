using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards;
using STS2_Things.Afflictions;
using STS2_Things.Platform;
using STS2_Things.Visuals;

namespace STS2_Things.Hooks;

/// <summary>
/// Universal <see cref="CardModel.OnPlayWrapper"/> transpiler for <see cref="ThingsCollaged"/>:
/// intercepts the virtual <c>CardModel.OnPlay</c> dispatch inside <c>OnPlayWrapper</c>'s async state
/// machine so ANY vanilla or modded card pasted with a Collage scrap temporarily executes the pasted
/// scrap's effect instead of its original <c>OnPlay</c>.
/// </summary>
[HarmonyPatch]
[HarmonyPriority(Priority.Last)]
internal static class CollagedCardOnPlayPatch
{
    private delegate Task CardOnPlayInvoker(CardModel card, PlayerChoiceContext choiceContext, CardPlay cardPlay);

    private static CardOnPlayInvoker? _wrappedExternalOnPlay;

    private static readonly CardOnPlayInvoker InvokeNativeOnPlay =
        (AccessTools.DeclaredMethod(
             typeof(CardModel),
             "OnPlay",
             [typeof(PlayerChoiceContext), typeof(CardPlay)])
         ?? throw new MissingMethodException(typeof(CardModel).FullName, "OnPlay"))
        .CreateDelegate<CardOnPlayInvoker>();

    private static MethodBase TargetMethod() => AccessTools.AsyncMoveNext(
        AccessTools.DeclaredMethod(typeof(CardModel), nameof(CardModel.OnPlayWrapper)));

    private static bool IsExternalOnPlayWrapper(MethodInfo mi)
    {
        if (!mi.IsStatic ||
            mi.DeclaringType == null ||
            mi.DeclaringType == typeof(CollagedCardOnPlayPatch) ||
            mi.DeclaringType.Assembly == typeof(CardModel).Assembly ||
            mi.ReturnType != typeof(Task) ||
            mi.Name.IndexOf("OnPlay", StringComparison.Ordinal) < 0)
        {
            return false;
        }

        ParameterInfo[] parameters = mi.GetParameters();
        return parameters.Length == 3 &&
               parameters[0].ParameterType == typeof(CardModel) &&
               parameters[1].ParameterType == typeof(PlayerChoiceContext) &&
               parameters[2].ParameterType == typeof(CardPlay);
    }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        List<CodeInstruction> code = instructions.ToList();
        MethodInfo? nativeOnPlay = AccessTools.DeclaredMethod(
            typeof(CardModel),
            "OnPlay",
            [typeof(PlayerChoiceContext), typeof(CardPlay)]);

        if (nativeOnPlay == null)
        {
            Log.Warn("STS2_Things: CardModel.OnPlay not found; Collaged card execution override unavailable.");
            return code;
        }

        MethodInfo nativeReplacement = AccessTools.DeclaredMethod(
            typeof(CollagedCardOnPlayPatch),
            nameof(InvokeOnPlayOrCollage))!;
        MethodInfo wrappedReplacement = AccessTools.DeclaredMethod(
            typeof(CollagedCardOnPlayPatch),
            nameof(InvokeWrappedOnPlayOrCollage))!;

        int patched = 0;
        for (int i = 0; i < code.Count; i++)
        {
            if ((code[i].opcode != OpCodes.Callvirt && code[i].opcode != OpCodes.Call) ||
                code[i].operand is not MethodInfo mi)
            {
                continue;
            }

            if (mi == nativeOnPlay)
            {
                code[i].opcode = OpCodes.Call;
                code[i].operand = nativeReplacement;
                patched++;
            }
            else if (IsExternalOnPlayWrapper(mi))
            {
                _wrappedExternalOnPlay = (CardOnPlayInvoker)Delegate.CreateDelegate(typeof(CardOnPlayInvoker), mi);
                code[i].opcode = OpCodes.Call;
                code[i].operand = wrappedReplacement;
                patched++;
            }
        }

        if (patched != 1)
        {
            Log.Warn($"STS2_Things: Expected 1 CardModel.OnPlay call in OnPlayWrapper, patched {patched}.");
        }

        return code;
    }

    private static bool TryExecuteAfflictedOnPlay(
        CardModel card,
        PlayerChoiceContext choiceContext,
        CardPlay cardPlay,
        out Task overrideTask)
    {
        if (card.Affliction is ThingsDeconstructed { IsInitialized: true })
        {
            NDeconstructedCardOverlay.PlayAssembleHalfVfx(card);
            overrideTask = Task.CompletedTask;
            return true;
        }

        if (card.Affliction is ThingsCollaged { IsInitialized: true } collaged)
        {
            overrideTask = collaged.ExecuteCollageEffectAsync(card, choiceContext, cardPlay);
            return true;
        }

        if (card.Affliction is ThingsBlankSpace { IsInitialized: true } blankSpace)
        {
            overrideTask = blankSpace.ExecuteBlankSpaceEffectAsync(card, choiceContext, cardPlay);
            return true;
        }

        overrideTask = Task.CompletedTask;
        return false;
    }

    private static Task InvokeOnPlayOrCollage(CardModel card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (TryExecuteAfflictedOnPlay(card, choiceContext, cardPlay, out Task overrideTask))
            return overrideTask;

        return InvokeNativeOnPlay(card, choiceContext, cardPlay);
    }

    private static Task InvokeWrappedOnPlayOrCollage(CardModel card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (TryExecuteAfflictedOnPlay(card, choiceContext, cardPlay, out Task overrideTask))
            return overrideTask;

        return _wrappedExternalOnPlay is { } hook
            ? hook(card, choiceContext, cardPlay)
            : InvokeNativeOnPlay(card, choiceContext, cardPlay);
    }
}

/// <summary>
/// Overrides <see cref="CardModel.TargetType"/> while a card is pasted with <see cref="ThingsCollaged"/>
/// or split into a <see cref="ThingsDeconstructed"/> fragment so cards target seamlessly without requiring
/// mismatched enemy targeting arrows.
/// </summary>
[HarmonyPatch]
internal static class CollagedCardTargetTypePatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        var methods = new List<MethodBase>();
        AddGetter(typeof(CardModel));
        AddGetter(typeof(MadScience));
        AddGetter(typeof(Malaise));
        AddGetter(typeof(Shiv));
        AddGetter(typeof(SovereignBlade));
        return methods;

        void AddGetter(Type type)
        {
            MethodInfo? getter = AccessTools.DeclaredPropertyGetter(type, nameof(CardModel.TargetType));
            if (getter != null && !methods.Contains(getter))
            {
                methods.Add(getter);
            }
        }
    }

    private static void Postfix(CardModel __instance, ref TargetType __result)
    {
        if (__instance.Affliction is ThingsDeconstructed { IsInitialized: true } deconstructed)
        {
            __result = deconstructed.TargetType;
            return;
        }

        if (__instance.Affliction is ThingsCollaged { IsInitialized: true } collaged)
        {
            __result = collaged.TargetType;
            return;
        }

        if (__instance.Affliction is ThingsBlankSpace { IsInitialized: true } blankSpace)
        {
            __result = blankSpace.TargetType;
        }
    }
}

/// <summary>
/// Ensures <see cref="ThingsDeconstructed"/> 1-cost no-effect fragments are always playable even if the
/// original card had conditional playability (e.g. Clash, Grand Finale, High Five).
/// </summary>
[HarmonyPatch]
internal static class DeconstructedCardPlayablePatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        var methods = new List<MethodBase>();
        AddGetter(typeof(CardModel));
        AddGetter(typeof(Clash));
        AddGetter(typeof(GrandFinale));
        Type? highFive = AccessTools.TypeByName("MegaCrit.Sts2.Core.Models.Cards.HighFive");
        if (highFive != null)
            AddGetter(highFive);
        return methods;

        void AddGetter(Type type)
        {
            MethodInfo? getter = AccessTools.DeclaredPropertyGetter(type, "IsPlayable");
            if (getter != null && !methods.Contains(getter))
            {
                methods.Add(getter);
            }
        }
    }

    private static void Postfix(CardModel __instance, ref bool __result)
    {
        if (__instance.Affliction is ThingsDeconstructed { IsInitialized: true } or ThingsBlankSpace { IsInitialized: true })
        {
            __result = true;
        }
    }
}

/// <summary>
/// Overrides <see cref="CardModel.GetDescriptionForPile"/> while a card is pasted with <see cref="ThingsCollaged"/>
/// or washed with <see cref="ThingsBlankSpace"/> so descriptions in hand, inspect views, and combat logs match verbatim.
/// </summary>
[HarmonyPatch(
    typeof(CardModel),
    nameof(CardModel.GetDescriptionForPile),
    typeof(PileType),
    typeof(Creature))]
internal static class CollagedCardDescriptionPatch
{
    private static bool Prefix(CardModel __instance, Creature? target, ref string __result)
    {
        if (__instance.Affliction is ThingsCollaged { IsInitialized: true } collaged)
        {
            __result = collaged.GetFormattedScrapDescription(__instance, darkInkStyle: false, target: target);
            return false;
        }

        if (__instance.Affliction is ThingsBlankSpace { IsInitialized: true } blankSpace)
        {
            __result = blankSpace.GetFormattedBlankSpaceDescription(__instance, darkInkStyle: false, target: target);
            return false;
        }

        return true;
    }
}

/// <summary>
/// Keeps <see cref="NCollagedCardOverlay"/> synced with the card's live dynamic scrap description,
/// energy cost cutout, and underlying <see cref="NCard"/> label visibility, cleanly restoring
/// everything when the collage paper peels off or when pooled <see cref="NCard"/> nodes are reused.
/// </summary>
[HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals), typeof(PileType), typeof(CardPreviewMode))]
internal static class CollagedCardVisualsPatch
{
    private static readonly AccessTools.FieldRef<NCard, MegaRichTextLabel?>? DescriptionLabelRef =
        TryCreateFieldRef<NCard, MegaRichTextLabel?>("_descriptionLabel");
    private static readonly AccessTools.FieldRef<NCard, TextureRect?>? EnergyIconRef =
        TryCreateFieldRef<NCard, TextureRect?>("_energyIcon");
    private static readonly AccessTools.FieldRef<NCard, MegaLabel?>? EnergyLabelRef =
        TryCreateFieldRef<NCard, MegaLabel?>("_energyLabel");
    private static readonly AccessTools.FieldRef<NCard, Creature?>? PreviewTargetRef =
        TryCreateFieldRef<NCard, Creature?>("_previewTarget");
    private static readonly ConditionalWeakTable<NCard, object> TouchedCards = new();
    private static readonly object TouchedSentinel = new();

    private static AccessTools.FieldRef<TOwner, TField>? TryCreateFieldRef<TOwner, TField>(string fieldName) =>
        AccessTools.Field(typeof(TOwner), fieldName) != null
            ? AccessTools.FieldRefAccess<TOwner, TField>(fieldName)
            : null;

    private static void Prefix(NCard __instance, CardPreviewMode previewMode)
    {
        if (!__instance.IsNodeReady() || __instance.Model == null)
            return;

        if (previewMode == CardPreviewMode.Upgrade && __instance.Model.Pile == null)
        {
            if (__instance.Model.Affliction is ThingsCollaged { IsInitialized: true } upgradeCollaged)
            {
                upgradeCollaged.RestoreForDetachedPreview(__instance.Model);
            }
            else if (__instance.Model.Affliction is ThingsBlankSpace { IsInitialized: true } upgradeBlankSpace)
            {
                upgradeBlankSpace.RestoreForDetachedPreview(__instance.Model);
            }
        }
    }

    private static void Postfix(NCard __instance, CardPreviewMode previewMode)
    {
        if (!__instance.IsNodeReady() || __instance.Model == null)
            return;

        bool hasTrackedAffliction = __instance.Model.Affliction is ThingsCollaged or ThingsDeconstructed or ThingsBlankSpace;
        bool wasTouched = TouchedCards.TryGetValue(__instance, out _);
        if (!hasTrackedAffliction && !wasTouched)
            return;

        if (hasTrackedAffliction && !wasTouched)
            TouchedCards.AddOrUpdate(__instance, TouchedSentinel);

        var (portraitRef, ancientPortraitRef, descLabelRef) = EngineAccess.GetCardVisualParts(__instance);
        MegaRichTextLabel? descLabel = descLabelRef
            ?? (DescriptionLabelRef != null ? DescriptionLabelRef(__instance) : null)
            ?? __instance.GetNodeOrNull<MegaRichTextLabel>("%DescriptionLabel");
        TextureRect? portrait = portraitRef ?? __instance.GetNodeOrNull<TextureRect>("%Portrait");
        TextureRect? ancientPortrait = ancientPortraitRef ?? __instance.GetNodeOrNull<TextureRect>("%AncientPortrait");
        TextureRect? energyIcon = (EnergyIconRef != null ? EnergyIconRef(__instance) : null)
            ?? __instance.GetNodeOrNull<TextureRect>("%EnergyIcon");
        MegaLabel? energyLabel = (EnergyLabelRef != null ? EnergyLabelRef(__instance) : null)
            ?? __instance.GetNodeOrNull<MegaLabel>("%EnergyLabel");
        Creature? previewTarget = (PreviewTargetRef != null ? PreviewTargetRef(__instance) : null)
            ?? __instance.Model.CurrentTarget;

        bool activeCollage = previewMode != CardPreviewMode.Upgrade &&
            __instance.Model.Affliction is ThingsCollaged { IsInitialized: true };
        bool activeDeconstructed = previewMode != CardPreviewMode.Upgrade &&
            __instance.Model.Affliction is ThingsDeconstructed { IsInitialized: true };
        bool activeBlankSpace = previewMode != CardPreviewMode.Upgrade &&
            __instance.Model.Affliction is ThingsBlankSpace { IsInitialized: true };

        FindTrackedOverlays(
            __instance,
            out NCollagedCardOverlay? collageOverlay,
            out NDeconstructedCardOverlay? deconstructedOverlay,
            out NBlankSpaceCardOverlay? blankSpaceOverlay);

        if (activeCollage && __instance.Model.Affliction is ThingsCollaged collaged)
        {
            if (deconstructedOverlay != null)
                deconstructedOverlay.Visible = false;
            if (blankSpaceOverlay != null)
                blankSpaceOverlay.Visible = false;

            if (collageOverlay != null)
            {
                collageOverlay.Visible = true;
                collageOverlay.SyncFromCard(__instance, __instance.Model, collaged, descLabel, energyIcon, energyLabel, previewTarget);
            }

            if (descLabel != null && GodotObject.IsInstanceValid(descLabel))
                descLabel.Modulate = new Color(1f, 1f, 1f, 0f);
            if (portrait != null && GodotObject.IsInstanceValid(portrait))
                portrait.Modulate = Colors.White;
            if (ancientPortrait != null && GodotObject.IsInstanceValid(ancientPortrait))
                ancientPortrait.Modulate = Colors.White;
        }
        else if (activeDeconstructed && __instance.Model.Affliction is ThingsDeconstructed deconstructed)
        {
            if (collageOverlay != null)
                collageOverlay.Visible = false;
            if (blankSpaceOverlay != null)
                blankSpaceOverlay.Visible = false;

            if (deconstructedOverlay != null)
            {
                deconstructedOverlay.Visible = true;
                deconstructedOverlay.SyncFromCard(
                    __instance,
                    __instance.Model,
                    deconstructed,
                    descLabel,
                    portrait,
                    ancientPortrait,
                    energyIcon,
                    energyLabel);
            }

            if (deconstructed.FragmentKind == DeconstructedFragmentKind.Portrait)
            {
                // Portrait Half: keep Portrait artwork visible, hide Description text underneath Cubist blank canvas!
                if (descLabel != null && GodotObject.IsInstanceValid(descLabel))
                    descLabel.Modulate = new Color(1f, 1f, 1f, 0f);
                if (portrait != null && GodotObject.IsInstanceValid(portrait))
                    portrait.Modulate = Colors.White;
                if (ancientPortrait != null && GodotObject.IsInstanceValid(ancientPortrait))
                    ancientPortrait.Modulate = Colors.White;
            }
            else
            {
                // Description Half: keep Description text visible (including Retain!), hide Portrait artwork underneath Cubist blank easel!
                if (descLabel != null && GodotObject.IsInstanceValid(descLabel))
                    descLabel.Modulate = Colors.White;
                if (portrait != null && GodotObject.IsInstanceValid(portrait))
                    portrait.Modulate = new Color(1f, 1f, 1f, 0f);
                if (ancientPortrait != null && GodotObject.IsInstanceValid(ancientPortrait))
                    ancientPortrait.Modulate = new Color(1f, 1f, 1f, 0f);
            }
        }
        else if (activeBlankSpace && __instance.Model.Affliction is ThingsBlankSpace blankSpace)
        {
            if (collageOverlay != null)
                collageOverlay.Visible = false;
            if (deconstructedOverlay != null)
                deconstructedOverlay.Visible = false;

            if (blankSpaceOverlay != null)
            {
                blankSpaceOverlay.Visible = true;
                blankSpaceOverlay.SyncFromCard(__instance, __instance.Model, blankSpace, descLabel, previewTarget);
            }

            // Hide underlying card text behind Xuan rice-paper wash while keeping portrait & energy orb 100% crisp!
            if (descLabel != null && GodotObject.IsInstanceValid(descLabel))
                descLabel.Modulate = new Color(1f, 1f, 1f, 0f);
            if (portrait != null && GodotObject.IsInstanceValid(portrait))
                portrait.Modulate = Colors.White;
            if (ancientPortrait != null && GodotObject.IsInstanceValid(ancientPortrait))
                ancientPortrait.Modulate = Colors.White;
        }
        else
        {
            if (collageOverlay != null && collageOverlay.Visible)
                collageOverlay.Visible = false;
            if (deconstructedOverlay != null && deconstructedOverlay.Visible)
                deconstructedOverlay.Visible = false;
            if (blankSpaceOverlay != null && blankSpaceOverlay.Visible)
                blankSpaceOverlay.Visible = false;

            if (descLabel != null && GodotObject.IsInstanceValid(descLabel) && descLabel.Modulate != Colors.White)
                descLabel.Modulate = Colors.White;
            if (portrait != null && GodotObject.IsInstanceValid(portrait) && portrait.Modulate != Colors.White)
                portrait.Modulate = Colors.White;
            if (ancientPortrait != null && GodotObject.IsInstanceValid(ancientPortrait) && ancientPortrait.Modulate != Colors.White)
                ancientPortrait.Modulate = Colors.White;

            if (!hasTrackedAffliction)
                TouchedCards.Remove(__instance);
        }
    }

    private static void FindTrackedOverlays(
        NCard cardNode,
        out NCollagedCardOverlay? collageOverlay,
        out NDeconstructedCardOverlay? deconstructedOverlay,
        out NBlankSpaceCardOverlay? blankSpaceOverlay)
    {
        collageOverlay = null;
        deconstructedOverlay = null;
        blankSpaceOverlay = null;

        Node? container = cardNode.OverlayContainer;
        if (container == null || !GodotObject.IsInstanceValid(container))
            return;

        int count = container.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            Node child = container.GetChild(i);
            if (!GodotObject.IsInstanceValid(child))
                continue;

            if (collageOverlay == null && child is NCollagedCardOverlay collage)
            {
                collageOverlay = collage;
            }
            else if (deconstructedOverlay == null && child is NDeconstructedCardOverlay deconstructed)
            {
                deconstructedOverlay = deconstructed;
            }
            else if (blankSpaceOverlay == null && child is NBlankSpaceCardOverlay blankSpace)
            {
                blankSpaceOverlay = blankSpace;
            }
        }
    }

    internal static NCollagedCardOverlay? FindCollageOverlay(NCard cardNode)
    {
        Node? container = cardNode.OverlayContainer;
        if (container == null || !GodotObject.IsInstanceValid(container))
            return null;

        int count = container.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            if (container.GetChild(i) is NCollagedCardOverlay overlay && GodotObject.IsInstanceValid(overlay))
                return overlay;
        }

        return null;
    }

    internal static NDeconstructedCardOverlay? FindDeconstructedOverlay(NCard cardNode)
    {
        Node? container = cardNode.OverlayContainer;
        if (container == null || !GodotObject.IsInstanceValid(container))
            return null;

        int count = container.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            if (container.GetChild(i) is NDeconstructedCardOverlay overlay && GodotObject.IsInstanceValid(overlay))
                return overlay;
        }

        return null;
    }

    internal static NBlankSpaceCardOverlay? FindBlankSpaceOverlay(NCard cardNode)
    {
        Node? container = cardNode.OverlayContainer;
        if (container == null || !GodotObject.IsInstanceValid(container))
            return null;

        int count = container.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            if (container.GetChild(i) is NBlankSpaceCardOverlay overlay && GodotObject.IsInstanceValid(overlay))
                return overlay;
        }

        return null;
    }
}

/// <summary>
/// Clears detached-preview Collage / BlankSpace state before <see cref="CardModel.UpgradeInternal"/> runs so
/// upgrade previews never inherit temporary Collage or BlankSpace overrides.
/// </summary>
[HarmonyPatch]
internal static class CollagedCardUpgradePreviewPatch
{
    private static MethodBase TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(CardModel), nameof(CardModel.UpgradeInternal))!;

    private static void Prefix(CardModel __instance)
    {
        if (__instance.Pile != null)
            return;

        if (__instance.Affliction is ThingsCollaged { IsInitialized: true } collaged)
        {
            collaged.RestoreForDetachedPreview(__instance);
        }
        else if (__instance.Affliction is ThingsBlankSpace { IsInitialized: true } blankSpace)
        {
            blankSpace.RestoreForDetachedPreview(__instance);
        }
    }
}

/// <summary>
/// Clears detached-preview Collage / BlankSpace state before <see cref="CardModel.DowngradeInternal"/> runs.
/// </summary>
[HarmonyPatch]
internal static class CollagedCardDowngradePreviewPatch
{
    private static MethodBase TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(CardModel), nameof(CardModel.DowngradeInternal))!;

    private static void Prefix(CardModel __instance)
    {
        if (__instance.Pile != null)
            return;

        if (__instance.Affliction is ThingsCollaged { IsInitialized: true } collaged)
        {
            collaged.RestoreForDetachedPreview(__instance);
        }
        else if (__instance.Affliction is ThingsBlankSpace { IsInitialized: true } blankSpace)
        {
            blankSpace.RestoreForDetachedPreview(__instance);
        }
    }
}
