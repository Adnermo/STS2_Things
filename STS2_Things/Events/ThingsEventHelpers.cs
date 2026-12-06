using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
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
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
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

    /// <summary>
    /// Vanilla <see cref="NDeckCardSelectScreen"/> clears <c>_selectedCards</c> on preview cancel without
    /// refreshing <c>_confirmButton</c>. For variable-count selections (e.g. 1..2 upgrades), refresh the
    /// confirm button so cancelling preview cannot leave Confirm enabled with 0 selected cards.
    /// </summary>
    [HarmonyPatch(typeof(NDeckCardSelectScreen), "CancelSelection")]
    private static class DeckCardSelectCancelRefreshPatch
    {
        private static readonly MethodInfo? RefreshConfirmMethod =
            AccessTools.Method(typeof(NDeckCardSelectScreen), "RefreshConfirmButtonVisibility");

        [HarmonyPostfix]
        private static void Postfix(NDeckCardSelectScreen __instance)
        {
            RefreshConfirmMethod?.Invoke(__instance, null);
        }
    }

    /// <summary>
    /// Vanilla <see cref="NDeckEnchantSelectScreen"/> clears <c>_selectedCards</c> on preview cancel without
    /// refreshing <c>_confirmButton</c>. Refresh visibility after cancel so Confirm cannot stay enabled with
    /// fewer than <c>_prefs.MinSelect</c> cards selected.
    /// </summary>
    [HarmonyPatch(typeof(NDeckEnchantSelectScreen), "CancelSelection")]
    private static class DeckEnchantSelectCancelRefreshPatch
    {
        private static readonly MethodInfo? RefreshConfirmMethod =
            AccessTools.Method(typeof(NDeckEnchantSelectScreen), "RefreshConfirmButtonVisibility");

        [HarmonyPostfix]
        private static void Postfix(NDeckEnchantSelectScreen __instance)
        {
            RefreshConfirmMethod?.Invoke(__instance, null);
        }
    }

    /// <summary>
    /// Defensive guard on parameterless <see cref="NDeckEnchantSelectScreen"/>.<c>PreviewSelection()</c>
    /// (called directly and by <c>PreviewSelection(NButton)</c>) so an empty/under-selected preview can never
    /// open and subsequently throw <see cref="InvalidOperationException"/> in <c>CancelSelection</c>.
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
                && selectedCards.Count < prefs.MinSelect)
            {
                RefreshConfirmMethod?.Invoke(__instance, null);
                return false;
            }

            return true;
        }
    }

    /// <summary>
    /// Vanilla <see cref="NDeckTransformSelectScreen"/> clears <c>_selectedCards</c> on preview cancel without
    /// refreshing <c>_confirmButton</c>. Refresh visibility after cancel so Confirm cannot stay falsely enabled.
    /// </summary>
    [HarmonyPatch(typeof(NDeckTransformSelectScreen), "CancelSelection")]
    private static class DeckTransformSelectCancelRefreshPatch
    {
        private static readonly MethodInfo? RefreshConfirmMethod =
            AccessTools.Method(typeof(NDeckTransformSelectScreen), "RefreshConfirmButtonVisibility");

        [HarmonyPostfix]
        private static void Postfix(NDeckTransformSelectScreen __instance)
        {
            RefreshConfirmMethod?.Invoke(__instance, null);
        }
    }
}
