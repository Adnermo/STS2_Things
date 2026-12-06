using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using STS2_Things.Modifiers;
using STS2_Things.Platform;
using STS2_Things.Potions;

namespace STS2_Things.Hooks;

/// <summary>
/// Target restrictions, v111.1 popup usability enforcement, safe aiming/cancellation,
/// green sale-price styling, and VFX preloading for <see cref="ThingsMerchantsRebate"/>.
/// </summary>
internal static class MerchantRebatePatches
{
    [ThreadStatic]
    private static bool _targetingMerchantsRebate;

    private static readonly FieldInfo? SlotCostLabelField =
        AccessTools.Field(typeof(NMerchantSlot), "_costLabel");

    private static readonly FieldInfo? PopupUseButtonField =
        AccessTools.Field(typeof(NPotionPopup), "_useButton");

    private static readonly PropertyInfo? PopupPotionProperty =
        AccessTools.Property(typeof(NPotionPopup), "Potion");

    [HarmonyPatch(typeof(PotionModel), nameof(PotionModel.IsValidTarget))]
    private static class MerchantRebateValidTargetPatch
    {
        private static void Postfix(PotionModel __instance, Creature? target, ref bool __result)
        {
            if (__instance is ThingsMerchantsRebate rebate &&
                (!__result || target != null || !ThingsMerchantsRebate.CanThrowAtMerchantRoom(rebate)))
            {
                __result = false;
            }
        }
    }

#if !STS2_V113_1
    [HarmonyPatch(typeof(NPotionPopup), "RefreshButtons")]
    private static class MerchantRebatePopupRefreshV111Patch
    {
        private static void Postfix(NPotionPopup __instance)
        {
            if (PopupPotionProperty?.GetValue(__instance) is ThingsMerchantsRebate rebate &&
                !rebate.PassesCustomUsabilityCheck &&
                PopupUseButtonField?.GetValue(__instance) is NPopupYesNoButton useButton)
            {
                useButton.Disable();
            }
        }
    }
#endif

    [HarmonyPatch(typeof(NPotionHolder), "TargetNode")]
    private static class MerchantRebateTargetNodePatch
    {
        private static void Prefix(NPotionHolder __instance, out bool __state)
        {
            __state = _targetingMerchantsRebate;
            _targetingMerchantsRebate = __instance.Potion?.Model is ThingsMerchantsRebate;
        }

        private static void Postfix(NPotionHolder __instance, bool __state, ref Task __result)
        {
            _targetingMerchantsRebate = __state;
            if (__instance.Potion?.Model is not ThingsMerchantsRebate)
                return;

            if (NControllerManager.Instance?.IsUsingDirectionalNavigation != true)
                return;

            (NMerchantButton? merchantButton, Control? screenContext) = Sts2VersionSeam.GetMerchantButtonAndContext();
            if (merchantButton == null || !GodotObject.IsInstanceValid(merchantButton))
                return;

            Control.FocusBehaviorRecursiveEnum? savedFocusBehavior = null;
            if (screenContext != null && GodotObject.IsInstanceValid(screenContext))
            {
                savedFocusBehavior = screenContext.FocusBehaviorRecursive;
                screenContext.FocusBehaviorRecursive = Sts2VersionSeam.MerchantTargetingFocusBehavior;
            }

            bool buttonWasDisabled = !merchantButton.IsEnabled;
            if (buttonWasDisabled)
                merchantButton.Enable();

            merchantButton.FocusMode = Control.FocusModeEnum.All;
            merchantButton.GrabFocus();

            __result = RestoreControllerFocusAfterTargetingAsync(
                __result,
                merchantButton,
                buttonWasDisabled,
                screenContext,
                savedFocusBehavior);
        }

        [HarmonyFinalizer]
        private static void Finalizer(bool __state)
        {
            _targetingMerchantsRebate = __state;
        }

        private static async Task RestoreControllerFocusAfterTargetingAsync(
            Task originalTask,
            NMerchantButton merchantButton,
            bool buttonWasDisabled,
            Control? screenContext,
            Control.FocusBehaviorRecursiveEnum? savedFocusBehavior)
        {
            try
            {
                await originalTask;
            }
            finally
            {
                if (GodotObject.IsInstanceValid(merchantButton))
                {
                    merchantButton.FocusMode = Control.FocusModeEnum.None;
                    if (buttonWasDisabled)
                        merchantButton.Disable();
                }

                if (screenContext != null && savedFocusBehavior.HasValue && GodotObject.IsInstanceValid(screenContext))
                    screenContext.FocusBehaviorRecursive = savedFocusBehavior.Value;
            }
        }
    }

    [HarmonyPatch(typeof(NTargetManager), nameof(NTargetManager.StartTargeting), typeof(TargetType), typeof(Vector2), typeof(TargetMode), typeof(Func<bool>), typeof(Func<Node, bool>))]
    private static class MerchantRebateNodeFilterPatch
    {
        private static void Prefix(ref Func<Node, bool>? nodeFilter)
        {
            if (!_targetingMerchantsRebate)
                return;

            Func<Node, bool>? prevFilter = nodeFilter;
            nodeFilter = node =>
                (prevFilter == null || prevFilter(node)) &&
                node is NMerchantButton btn &&
                GodotObject.IsInstanceValid(btn) &&
                ReferenceEquals(btn, Sts2VersionSeam.GetMerchantButtonAndContext().Button);
        }
    }

    [HarmonyPatch(typeof(NPotionHolder), "ShouldCancelTargeting")]
    private static class MerchantRebateShouldCancelPatch
    {
        private static void Postfix(NPotionHolder __instance, ref bool __result)
        {
            if (__result || __instance.Potion?.Model is not ThingsMerchantsRebate rebate)
                return;

            bool screenBlocking =
                NOverlayStack.Instance?.ScreenCount > 0 ||
                NCapstoneContainer.Instance?.InUse == true ||
                NMapScreen.Instance?.IsOpen == true;
            if (screenBlocking || CombatManager.Instance.IsInProgress || !rebate.PassesCustomUsabilityCheck)
                __result = true;
        }
    }

    private static void ApplyGreenDiscountLabelIfEligible(NMerchantSlot slot)
    {
        if (!GodotObject.IsInstanceValid(slot) ||
            SlotCostLabelField?.GetValue(slot) is not Control costLabel ||
            !GodotObject.IsInstanceValid(costLabel))
        {
            return;
        }

        if (slot.Entry is { EnoughGold: true } entry && ThingsMerchantRebatePricePolicy.IsEntryDiscounted(entry))
            costLabel.Modulate = StsColors.green;
    }

    [HarmonyPatch(typeof(NMerchantCard), "UpdateVisual")]
    private static class MerchantCardDiscountColorPatch
    {
        private static void Postfix(NMerchantCard __instance) => ApplyGreenDiscountLabelIfEligible(__instance);
    }

    [HarmonyPatch(typeof(NMerchantRelic), "UpdateVisual")]
    private static class MerchantRelicDiscountColorPatch
    {
        private static void Postfix(NMerchantRelic __instance) => ApplyGreenDiscountLabelIfEligible(__instance);
    }

    [HarmonyPatch(typeof(NMerchantPotion), "UpdateVisual")]
    private static class MerchantPotionDiscountColorPatch
    {
        private static void Postfix(NMerchantPotion __instance) => ApplyGreenDiscountLabelIfEligible(__instance);
    }

    [HarmonyPatch(typeof(NMerchantCardRemoval), "UpdateVisual")]
    private static class MerchantRemovalDiscountColorPatch
    {
        private static void Postfix(NMerchantCardRemoval __instance) => ApplyGreenDiscountLabelIfEligible(__instance);
    }

#if STS2_V113_1
    [HarmonyPatch(typeof(NStandardMerchantRoom), nameof(NStandardMerchantRoom.AssetPaths), MethodType.Getter)]
#else
    [HarmonyPatch(typeof(NMerchantRoom), nameof(NMerchantRoom.AssetPaths), MethodType.Getter)]
#endif
    private static class MerchantRebateAssetPreloadPatch
    {
        private static void Postfix(ref IEnumerable<string> __result)
        {
            __result = __result
                .Append(NGaseousImpactVfx.scenePath)
                .Distinct(StringComparer.Ordinal);
        }
    }
}
