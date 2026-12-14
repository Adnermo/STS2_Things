using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace STS2_Things.Events;

internal static class ThingsEventHelpers
{
    private static readonly PropertyInfo? RunManagerCardSelectorStackProp =
        AccessTools.Property(typeof(RunManager), "CardSelectorStack");

    private static readonly MethodInfo? CardSelectorStackGetSelectorMethod =
        RunManagerCardSelectorStackProp != null
            ? AccessTools.Method(RunManagerCardSelectorStackProp.PropertyType, "GetSelector", [typeof(Player)])
            : null;

    private static readonly PropertyInfo? CardSelectorStackLocalSelectorProp =
        RunManagerCardSelectorStackProp != null
            ? AccessTools.Property(RunManagerCardSelectorStackProp.PropertyType, "LocalSelector")
            : null;

    private static readonly PropertyInfo? LegacyCardSelectSelectorProp =
        AccessTools.Property(typeof(CardSelectCmd), "Selector");

    private static readonly PropertyInfo? LegacyCardSelectLocalSelectorProp =
        AccessTools.Property(typeof(CardSelectCmd), "LocalSelector");

    private static readonly MethodInfo? LogChoiceMethod =
        AccessTools.Method(typeof(CardSelectCmd), "LogChoice", [typeof(Player), typeof(IEnumerable<CardModel>)]);

    public static bool HasGrabBagRelic(Player player, RelicRarity rarity) =>
        ModelDb.AllRelics.Any(relic =>
            relic.Rarity == rarity
            && relic.IsAllowed(player.RunState)
            && player.RelicGrabBag.Contains(relic)
            && player.Relics.All(owned => owned.Id != relic.Id));

    public static async Task ObtainGrabBagRelicAsync(Player player, RelicRarity rarity)
    {
        RelicModel relic = RelicFactory.PullNextRelicFromFront(
            player,
            rarity,
            candidate => player.Relics.All(owned => owned.Id != candidate.Id));
        await RelicCmd.Obtain(relic.ToMutable(), player);
    }

    public static bool CanReceivePotion(Player player, PotionModel? potion) =>
        potion != null
        && player.HasOpenPotionSlots
        && Hook.ShouldProcurePotion(player.RunState, player.Creature.CombatState, potion.ToMutable(), player);

    public static bool HasUnlockedPotions(Player? player)
    {
        if (player == null)
            return false;

        try
        {
            return PotionFactory.GetPotionOptions(player).Any(static potion => potion != null);
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>
    /// Safely rolls a single canonical out-of-combat potion without throwing when a content-filter
    /// mod (e.g. Sts2CardGuard) bans all potions or reduces the eligible pool/rarity to zero entries.
    /// Uses <see cref="PotionFactory.CreateRandomPotionsOutOfCombat"/> directly so RNG consumption
    /// is identical to <see cref="PotionFactory.CreateRandomPotionOutOfCombat"/> when pools are normal.
    /// </summary>
    public static PotionModel? TryCreateRandomPotionOutOfCombat(
        Player player,
        Rng rng,
        IEnumerable<PotionModel>? blacklist = null)
    {
        try
        {
            foreach (PotionModel? candidate in PotionFactory.CreateRandomPotionsOutOfCombat(player, 1, rng, blacklist))
            {
                if (candidate != null)
                    return candidate;
            }
        }
        catch (InvalidOperationException)
        {
            // Pool emptied or short-circuited by an upstream potion filter mod.
        }

        return null;
    }

    public static Task DealUnblockableDamageAsync(Player player, decimal amount) =>
        CreatureCmd.Damage(
            new ThrowingPlayerChoiceContext(),
            player.Creature,
            amount,
            ValueProp.Unblockable | ValueProp.Unpowered,
            null,
            null);

    public static async Task<CardModel?> SelectCardForEnchantmentAsync<TEnchantment>(
        Player player,
        CardSelectorPrefs prefs,
        Func<CardModel?, bool>? filter = null,
        int amount = 1) where TEnchantment : EnchantmentModel
    {
        EnchantmentModel canonical = ModelDb.Enchantment<TEnchantment>();
        CardSelectorPrefs effectivePrefs = prefs.Cancelable && !prefs.RequireManualConfirmation
            ? prefs with { RequireManualConfirmation = true }
            : prefs;
        return (await CardSelectCmd.FromDeckForEnchantment(
            player,
            canonical,
            amount,
            card => card != null && (filter?.Invoke(card) ?? canonical.CanEnchant(card)),
            effectivePrefs)).FirstOrDefault();
    }

    private static MegaCrit.Sts2.Core.TestSupport.ICardSelector? GetAutomatedSelector(Player player)
    {
        if (RunManagerCardSelectorStackProp != null && CardSelectorStackGetSelectorMethod != null)
        {
            object? stack = RunManagerCardSelectorStackProp.GetValue(RunManager.Instance);
            return stack != null
                ? CardSelectorStackGetSelectorMethod.Invoke(stack, [player]) as MegaCrit.Sts2.Core.TestSupport.ICardSelector
                : null;
        }

        return LegacyCardSelectSelectorProp?.GetValue(null) as MegaCrit.Sts2.Core.TestSupport.ICardSelector;
    }

    private static MegaCrit.Sts2.Core.TestSupport.ICardSelector? GetAutomatedLocalSelector()
    {
        if (RunManagerCardSelectorStackProp != null && CardSelectorStackLocalSelectorProp != null)
        {
            object? stack = RunManagerCardSelectorStackProp.GetValue(RunManager.Instance);
            return stack != null
                ? CardSelectorStackLocalSelectorProp.GetValue(stack) as MegaCrit.Sts2.Core.TestSupport.ICardSelector
                : null;
        }

        return LegacyCardSelectLocalSelectorProp?.GetValue(null) as MegaCrit.Sts2.Core.TestSupport.ICardSelector;
    }

    private static async Task<IEnumerable<CardModel>> FromDeckForEnchantmentWithManualConfirmationAsync(
        IReadOnlyList<CardModel> cards,
        EnchantmentModel enchantment,
        int amount,
        CardSelectorPrefs prefs)
    {
        if (cards.Any(c => c.Pile?.Type != PileType.Deck || !enchantment.CanEnchant(c)))
            throw new ArgumentException("All cards must be in the player's deck and enchantable.");

        Player owner = cards[0].Owner;
        Dictionary<CardModel, int> indexMap = PileType.Deck.GetPile(owner).Cards
            .Select((card, index) => (card, index))
            .ToDictionary(static x => x.card, static x => x.index);
        List<CardModel> ordered = cards.OrderBy(c => indexMap[c]).ToList();

        IEnumerable<CardModel> selected;
        MegaCrit.Sts2.Core.TestSupport.ICardSelector? selector = GetAutomatedSelector(owner);
        if (selector != null)
        {
            selected = await selector.GetSelectedCards(ordered, prefs.MinSelect, prefs.MaxSelect);
        }
        else
        {
            if (owner.Creature.IsDead)
                return Array.Empty<CardModel>();

            uint choiceId = RunManager.Instance.PlayerChoiceSynchronizer.ReserveChoiceId(owner);
            if (LocalContext.IsMe(owner) && RunManager.Instance.NetService.Type != NetGameType.Replay)
            {
                MegaCrit.Sts2.Core.TestSupport.ICardSelector? localSelector = GetAutomatedLocalSelector();
                if (localSelector != null)
                {
                    selected = await localSelector.GetSelectedCards(ordered, prefs.MinSelect, prefs.MaxSelect);
                }
                else
                {
                    NDeckEnchantSelectScreen screen = NDeckEnchantSelectScreen.ShowScreen(ordered, enchantment, amount, prefs);
                    selected = await screen.CardsSelected();
                    RunManager.Instance.PlayerChoiceSynchronizer.SyncLocalChoice(
                        owner,
                        choiceId,
                        PlayerChoiceResult.FromMutableDeckCards(selected));
                }
            }
            else
            {
                selected = (await RunManager.Instance.PlayerChoiceSynchronizer.WaitForRemoteChoice(owner, choiceId))
                    .AsDeckCards();
            }
        }

        LogChoiceMethod?.Invoke(null, [owner, selected]);
        return selected;
    }

    /// <summary>
    /// Vanilla <see cref="CardSelectCmd.FromDeckForEnchantment(IReadOnlyList{CardModel}, EnchantmentModel, int, CardSelectorPrefs)"/>
    /// omits the <c>!prefs.RequireManualConfirmation</c> guard that all sibling deck selectors honor, causing
    /// 1-card eligible decks to auto-confirm without showing the preview or allowing cancel. Honoring
    /// <c>RequireManualConfirmation</c> here lets callers keep <c>(MinSelect: 1, MaxSelect: 1)</c> intact so
    /// <see cref="NDeckEnchantSelectScreen"/> never enables Confirm with 0 selected cards.
    /// </summary>
    [HarmonyPatch(
        typeof(CardSelectCmd),
        nameof(CardSelectCmd.FromDeckForEnchantment),
        typeof(IReadOnlyList<CardModel>),
        typeof(EnchantmentModel),
        typeof(int),
        typeof(CardSelectorPrefs))]
    private static class ManualConfirmationEnchantSelectPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(
            IReadOnlyList<CardModel> cards,
            EnchantmentModel enchantment,
            int amount,
            CardSelectorPrefs prefs,
            ref Task<IEnumerable<CardModel>> __result)
        {
            if (!prefs.RequireManualConfirmation || cards.Count == 0 || cards.Count != prefs.MinSelect)
                return true;

            __result = FromDeckForEnchantmentWithManualConfirmationAsync(cards, enchantment, amount, prefs);
            return false;
        }
    }

    private static void HidePreviewContainer(object? containerObj)
    {
        if (containerObj is Control container && GodotObject.IsInstanceValid(container))
        {
            container.Visible = false;
            container.MouseFilter = Control.MouseFilterEnum.Ignore;
        }
    }

    private static void DisableButton(object? buttonObj)
    {
        if (buttonObj is NClickableControl button && GodotObject.IsInstanceValid(button))
            button.Disable();
    }

    private static void EnableButton(object? buttonObj)
    {
        if (buttonObj is NClickableControl button && GodotObject.IsInstanceValid(button))
            button.Enable();
    }

    private static void ClearPreviewChildren(object? containerObj)
    {
        if (containerObj is Node container && GodotObject.IsInstanceValid(container))
        {
            for (int i = 0; i < container.GetChildCount(); i++)
                container.GetChild(i).QueueFreeSafely();
        }
    }

    private static void RestoreGridAndCloseButton(object? gridObj, object? closeButtonObj, CardSelectorPrefs prefs)
    {
        if (gridObj is NCardGrid grid && GodotObject.IsInstanceValid(grid))
        {
            grid.FocusBehaviorRecursive = Control.FocusBehaviorRecursiveEnum.Inherited;
            grid.SetCanScroll(true);
        }

        if (prefs.Cancelable)
            EnableButton(closeButtonObj);
    }

    /// <summary>
    /// Vanilla <see cref="NDeckCardSelectScreen"/> calls <c>_selectedCards.Last()</c> in <c>CancelSelection</c>
    /// without guarding for an empty selection (which throws <see cref="InvalidOperationException"/> on
    /// <c>MinSelect == 0</c> preview cancel or duplicate cancel presses), and clears <c>_selectedCards</c>
    /// without refreshing <c>_confirmButton</c>.
    /// </summary>
    [HarmonyPatch(typeof(NDeckCardSelectScreen), "CancelSelection")]
    private static class DeckCardSelectCancelRefreshPatch
    {
        private static readonly FieldInfo? SelectedCardsField =
            AccessTools.Field(typeof(NDeckCardSelectScreen), "_selectedCards");

        private static readonly FieldInfo? PrefsField =
            AccessTools.Field(typeof(NDeckCardSelectScreen), "_prefs");

        private static readonly FieldInfo? GridField =
            AccessTools.Field(typeof(NDeckCardSelectScreen), "_grid");

        private static readonly FieldInfo? CloseButtonField =
            AccessTools.Field(typeof(NDeckCardSelectScreen), "_closeButton");

        private static readonly FieldInfo? PreviewContainerField =
            AccessTools.Field(typeof(NDeckCardSelectScreen), "_previewContainer");

        private static readonly FieldInfo? PreviewCancelButtonField =
            AccessTools.Field(typeof(NDeckCardSelectScreen), "_previewCancelButton");

        private static readonly FieldInfo? PreviewConfirmButtonField =
            AccessTools.Field(typeof(NDeckCardSelectScreen), "_previewConfirmButton");

        private static readonly FieldInfo? PreviewCardsField =
            AccessTools.Field(typeof(NDeckCardSelectScreen), "_previewCards");

        private static readonly MethodInfo? RefreshConfirmMethod =
            AccessTools.Method(typeof(NDeckCardSelectScreen), "RefreshConfirmButtonVisibility");

        [HarmonyPrefix]
        private static bool Prefix(NDeckCardSelectScreen __instance)
        {
            if (SelectedCardsField?.GetValue(__instance) is not IReadOnlyCollection<CardModel> selectedCards
                || selectedCards.Count > 0)
            {
                return true;
            }

            HidePreviewContainer(PreviewContainerField?.GetValue(__instance));
            DisableButton(PreviewCancelButtonField?.GetValue(__instance));
            DisableButton(PreviewConfirmButtonField?.GetValue(__instance));
            ClearPreviewChildren(PreviewCardsField?.GetValue(__instance));
            if (PrefsField?.GetValue(__instance) is CardSelectorPrefs prefs)
                RestoreGridAndCloseButton(GridField?.GetValue(__instance), CloseButtonField?.GetValue(__instance), prefs);
            return false;
        }

        [HarmonyPostfix]
        private static void Postfix(NDeckCardSelectScreen __instance)
        {
            RefreshConfirmMethod?.Invoke(__instance, null);
        }
    }

    /// <summary>
    /// Vanilla <see cref="NDeckEnchantSelectScreen"/> calls <c>_selectedCards.Last()</c> in <c>CancelSelection</c>
    /// without guarding for an empty selection (which throws <see cref="InvalidOperationException"/> on duplicate
    /// cancel or empty preview cancel), and clears <c>_selectedCards</c> without refreshing <c>_confirmButton</c>.
    /// </summary>
    [HarmonyPatch(typeof(NDeckEnchantSelectScreen), "CancelSelection")]
    private static class DeckEnchantSelectCancelRefreshPatch
    {
        private static readonly FieldInfo? SelectedCardsField =
            AccessTools.Field(typeof(NDeckEnchantSelectScreen), "_selectedCards");

        private static readonly FieldInfo? PrefsField =
            AccessTools.Field(typeof(NDeckEnchantSelectScreen), "_prefs");

        private static readonly FieldInfo? GridField =
            AccessTools.Field(typeof(NDeckEnchantSelectScreen), "_grid");

        private static readonly FieldInfo? CloseButtonField =
            AccessTools.Field(typeof(NDeckEnchantSelectScreen), "_closeButton");

        private static readonly PropertyInfo? UseSingleSelectionProp =
            AccessTools.Property(typeof(NDeckEnchantSelectScreen), "UseSingleSelection");

        private static readonly FieldInfo? SinglePreviewContainerField =
            AccessTools.Field(typeof(NDeckEnchantSelectScreen), "_enchantSinglePreviewContainer");

        private static readonly FieldInfo? SinglePreviewCancelButtonField =
            AccessTools.Field(typeof(NDeckEnchantSelectScreen), "_singlePreviewCancelButton");

        private static readonly FieldInfo? SinglePreviewConfirmButtonField =
            AccessTools.Field(typeof(NDeckEnchantSelectScreen), "_singlePreviewConfirmButton");

        private static readonly FieldInfo? MultiPreviewContainerField =
            AccessTools.Field(typeof(NDeckEnchantSelectScreen), "_enchantMultiPreviewContainer");

        private static readonly FieldInfo? MultiPreviewField =
            AccessTools.Field(typeof(NDeckEnchantSelectScreen), "_multiPreview");

        private static readonly FieldInfo? MultiPreviewCancelButtonField =
            AccessTools.Field(typeof(NDeckEnchantSelectScreen), "_multiPreviewCancelButton");

        private static readonly FieldInfo? MultiPreviewConfirmButtonField =
            AccessTools.Field(typeof(NDeckEnchantSelectScreen), "_multiPreviewConfirmButton");

        private static readonly MethodInfo? RefreshConfirmMethod =
            AccessTools.Method(typeof(NDeckEnchantSelectScreen), "RefreshConfirmButtonVisibility");

        [HarmonyPrefix]
        private static bool Prefix(NDeckEnchantSelectScreen __instance)
        {
            if (SelectedCardsField?.GetValue(__instance) is not IReadOnlyCollection<CardModel> selectedCards
                || selectedCards.Count > 0)
            {
                return true;
            }

            if (UseSingleSelectionProp?.GetValue(__instance) as bool? ?? false)
            {
                DisableButton(SinglePreviewCancelButtonField?.GetValue(__instance));
                DisableButton(SinglePreviewConfirmButtonField?.GetValue(__instance));
                HidePreviewContainer(SinglePreviewContainerField?.GetValue(__instance));
            }
            else
            {
                DisableButton(MultiPreviewCancelButtonField?.GetValue(__instance));
                DisableButton(MultiPreviewConfirmButtonField?.GetValue(__instance));
                HidePreviewContainer(MultiPreviewContainerField?.GetValue(__instance));
                ClearPreviewChildren(MultiPreviewField?.GetValue(__instance));
            }

            if (PrefsField?.GetValue(__instance) is CardSelectorPrefs prefs)
                RestoreGridAndCloseButton(GridField?.GetValue(__instance), CloseButtonField?.GetValue(__instance), prefs);
            return false;
        }

        [HarmonyPostfix]
        private static void Postfix(NDeckEnchantSelectScreen __instance)
        {
            RefreshConfirmMethod?.Invoke(__instance, null);
        }
    }

    /// <summary>
    /// Defensive guard on parameterless <see cref="NDeckEnchantSelectScreen"/>.<c>PreviewSelection()</c>
    /// (called directly and by <c>PreviewSelection(NButton)</c>) so an empty/under-selected preview can never
    /// open and subsequently throw <see cref="InvalidOperationException"/> in single-preview init or <c>CancelSelection</c>.
    /// </summary>
    [HarmonyPatch(typeof(NDeckEnchantSelectScreen), "PreviewSelection", new Type[0])]
    private static class DeckEnchantSelectPreviewGuardPatch
    {
        private static readonly FieldInfo? SelectedCardsField =
            AccessTools.Field(typeof(NDeckEnchantSelectScreen), "_selectedCards");

        private static readonly FieldInfo? PrefsField =
            AccessTools.Field(typeof(NDeckEnchantSelectScreen), "_prefs");

        private static readonly MethodInfo? RefreshConfirmMethod =
            AccessTools.Method(typeof(NDeckEnchantSelectScreen), "RefreshConfirmButtonVisibility");

        [HarmonyPrefix]
        private static bool Prefix(NDeckEnchantSelectScreen __instance)
        {
            if (SelectedCardsField?.GetValue(__instance) is IReadOnlyCollection<CardModel> selectedCards
                && PrefsField?.GetValue(__instance) is CardSelectorPrefs prefs
                && (selectedCards.Count == 0 || selectedCards.Count < prefs.MinSelect))
            {
                RefreshConfirmMethod?.Invoke(__instance, null);
                return false;
            }

            return true;
        }
    }

    /// <summary>
    /// Vanilla <see cref="NDeckTransformSelectScreen"/> calls <c>_selectedCards.Last()</c> in <c>CancelSelection</c>
    /// without guarding for an empty selection and clears <c>_selectedCards</c> without refreshing <c>_confirmButton</c>.
    /// </summary>
    [HarmonyPatch(typeof(NDeckTransformSelectScreen), "CancelSelection")]
    private static class DeckTransformSelectCancelRefreshPatch
    {
        private static readonly FieldInfo? SelectedCardsField =
            AccessTools.Field(typeof(NDeckTransformSelectScreen), "_selectedCards");

        private static readonly FieldInfo? PrefsField =
            AccessTools.Field(typeof(NDeckTransformSelectScreen), "_prefs");

        private static readonly FieldInfo? GridField =
            AccessTools.Field(typeof(NDeckTransformSelectScreen), "_grid");

        private static readonly FieldInfo? CloseButtonField =
            AccessTools.Field(typeof(NDeckTransformSelectScreen), "_closeButton");

        private static readonly FieldInfo? PreviewContainerField =
            AccessTools.Field(typeof(NDeckTransformSelectScreen), "_previewContainer");

        private static readonly FieldInfo? TransformPreviewField =
            AccessTools.Field(typeof(NDeckTransformSelectScreen), "_transformPreview");

        private static readonly MethodInfo? TransformPreviewUninitializeMethod =
            TransformPreviewField != null
                ? AccessTools.Method(TransformPreviewField.FieldType, "Uninitialize")
                : null;

        private static readonly FieldInfo? PreviewCancelButtonField =
            AccessTools.Field(typeof(NDeckTransformSelectScreen), "_previewCancelButton");

        private static readonly FieldInfo? PreviewConfirmButtonField =
            AccessTools.Field(typeof(NDeckTransformSelectScreen), "_previewConfirmButton");

        private static readonly MethodInfo? RefreshConfirmMethod =
            AccessTools.Method(typeof(NDeckTransformSelectScreen), "RefreshConfirmButtonVisibility");

        [HarmonyPrefix]
        private static bool Prefix(NDeckTransformSelectScreen __instance)
        {
            if (SelectedCardsField?.GetValue(__instance) is not IReadOnlyCollection<CardModel> selectedCards
                || selectedCards.Count > 0)
            {
                return true;
            }

            HidePreviewContainer(PreviewContainerField?.GetValue(__instance));
            if (TransformPreviewField?.GetValue(__instance) is GodotObject transformPreview
                && GodotObject.IsInstanceValid(transformPreview))
            {
                TransformPreviewUninitializeMethod?.Invoke(transformPreview, null);
            }

            DisableButton(PreviewCancelButtonField?.GetValue(__instance));
            DisableButton(PreviewConfirmButtonField?.GetValue(__instance));
            if (PrefsField?.GetValue(__instance) is CardSelectorPrefs prefs)
                RestoreGridAndCloseButton(GridField?.GetValue(__instance), CloseButtonField?.GetValue(__instance), prefs);
            return false;
        }

        [HarmonyPostfix]
        private static void Postfix(NDeckTransformSelectScreen __instance)
        {
            RefreshConfirmMethod?.Invoke(__instance, null);
        }
    }

    /// <summary>
    /// Vanilla <see cref="NDeckUpgradeSelectScreen"/> calls <c>_selectedCards.Last()</c> in <c>CancelSelection</c>
    /// without guarding for an empty selection (which throws <see cref="InvalidOperationException"/> on duplicate
    /// cancel presses).
    /// </summary>
    [HarmonyPatch(typeof(NDeckUpgradeSelectScreen), "CancelSelection")]
    private static class DeckUpgradeSelectCancelGuardPatch
    {
        private static readonly FieldInfo? SelectedCardsField =
            AccessTools.Field(typeof(NDeckUpgradeSelectScreen), "_selectedCards");

        private static readonly FieldInfo? PrefsField =
            AccessTools.Field(typeof(NDeckUpgradeSelectScreen), "_prefs");

        private static readonly FieldInfo? GridField =
            AccessTools.Field(typeof(NDeckUpgradeSelectScreen), "_grid");

        private static readonly FieldInfo? CloseButtonField =
            AccessTools.Field(typeof(NDeckUpgradeSelectScreen), "_closeButton");

        private static readonly PropertyInfo? UseSingleSelectionProp =
            AccessTools.Property(typeof(NDeckUpgradeSelectScreen), "UseSingleSelection");

        private static readonly FieldInfo? SinglePreviewContainerField =
            AccessTools.Field(typeof(NDeckUpgradeSelectScreen), "_upgradeSinglePreviewContainer");

        private static readonly FieldInfo? SinglePreviewCancelButtonField =
            AccessTools.Field(typeof(NDeckUpgradeSelectScreen), "_singlePreviewCancelButton");

        private static readonly FieldInfo? SinglePreviewConfirmButtonField =
            AccessTools.Field(typeof(NDeckUpgradeSelectScreen), "_singlePreviewConfirmButton");

        private static readonly FieldInfo? MultiPreviewContainerField =
            AccessTools.Field(typeof(NDeckUpgradeSelectScreen), "_upgradeMultiPreviewContainer");

        private static readonly FieldInfo? MultiPreviewField =
            AccessTools.Field(typeof(NDeckUpgradeSelectScreen), "_multiPreview");

        private static readonly FieldInfo? MultiPreviewCancelButtonField =
            AccessTools.Field(typeof(NDeckUpgradeSelectScreen), "_multiPreviewCancelButton");

        private static readonly FieldInfo? MultiPreviewConfirmButtonField =
            AccessTools.Field(typeof(NDeckUpgradeSelectScreen), "_multiPreviewConfirmButton");

        [HarmonyPrefix]
        private static bool Prefix(NDeckUpgradeSelectScreen __instance)
        {
            if (SelectedCardsField?.GetValue(__instance) is not IReadOnlyCollection<CardModel> selectedCards
                || selectedCards.Count > 0)
            {
                return true;
            }

            if (UseSingleSelectionProp?.GetValue(__instance) as bool? ?? false)
            {
                HidePreviewContainer(SinglePreviewContainerField?.GetValue(__instance));
                DisableButton(SinglePreviewCancelButtonField?.GetValue(__instance));
                DisableButton(SinglePreviewConfirmButtonField?.GetValue(__instance));
            }
            else
            {
                HidePreviewContainer(MultiPreviewContainerField?.GetValue(__instance));
                ClearPreviewChildren(MultiPreviewField?.GetValue(__instance));
                DisableButton(MultiPreviewCancelButtonField?.GetValue(__instance));
                DisableButton(MultiPreviewConfirmButtonField?.GetValue(__instance));
            }

            if (PrefsField?.GetValue(__instance) is CardSelectorPrefs prefs)
                RestoreGridAndCloseButton(GridField?.GetValue(__instance), CloseButtonField?.GetValue(__instance), prefs);
            return false;
        }
    }
}
