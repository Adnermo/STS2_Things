using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Shared All-Act event (<c>TotalFloor &gt;= 6</c>): 「旧货回收井 / The Road Not Taken」.
/// Directly reads the real <see cref="IRunState.MapPointHistory"/> of the current run:
/// - RECOVER_SKIPPED: Surface up to 3 distinct cards you previously skipped in card choices
///   (cleanly filled with random unlocked class cards if fewer than 3 skipped), pick 1 to add Upgraded to Deck.
/// - CASH_UNKNOWNS: Gain 15 Gold per Unknown (?) room visited this run (minimum 1 room = 15 Gold).
/// - UNDO_LATEST: Preview and Remove the most recently added removable card in your Deck.
/// </summary>
public sealed class ThingsRoadNotTaken : ThingsEventModel
{
    public const int MinFloor = 6;
    public const int RecoveryChoiceCount = 3;
    public const int GoldPerUnknownRoom = 15;

    private List<CardModel> _recoveryPreviews = [];
    private int _skippedFoundCount;
    private int _unknownRoomCount;
    private CardModel? _latestRemovableCard;
    private bool _rolled;
    private bool _settling;

    public override bool IsShared => false;

    public IReadOnlyList<CardModel> RecoveryPreviews => _recoveryPreviews;

    public int SkippedFoundCount => _skippedFoundCount;

    public int UnknownRoomCount => _unknownRoomCount;

    public int UnknownGoldReward => Math.Max(1, _unknownRoomCount) * GoldPerUnknownRoom;

    public CardModel? LatestRemovableCard => _latestRemovableCard;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _recoveryPreviews = [];
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _recoveryPreviews = [];
        _skippedFoundCount = 0;
        _unknownRoomCount = 0;
        _latestRemovableCard = null;
        _rolled = false;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("ChoiceCount", RecoveryChoiceCount),
        new IntVar("GoldPerUnknown", GoldPerUnknownRoom),
        new IntVar("UnknownCount", 1),
        new GoldVar("UnknownGold", GoldPerUnknownRoom),
        new StringVar("LatestCard"),
        new StringVar("RecoveredCard"),
        new StringVar("SkippedSummary"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.TotalFloor >= MinFloor
        && runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "RECOVER_SKIPPED", "CASH_UNKNOWNS", "UNDO_LATEST");

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        if (!isPreFinished)
            EnsureHistoryInspected();
        return Task.CompletedTask;
    }

    public override void CalculateVars()
    {
        if (Owner == null)
            return;
        EnsureHistoryInspected();
    }

    private void EnsureHistoryInspected()
    {
        if (Owner == null)
            return;

        Player player = EventOwner;
        IRunState runState = player.RunState;

        if (!_rolled)
        {
            _rolled = true;
            _recoveryPreviews.Clear();

            // 1. Collect distinct skipped non-curse/non-status cards from MapPointHistory.
            HashSet<ModelId> seenIds = [];
            List<CardModel> skippedPool = [];
            int unknowns = 0;

            for (int actIdx = 0; actIdx < runState.MapPointHistory.Count; actIdx++)
            {
                IReadOnlyList<MapPointHistoryEntry> actEntries = runState.MapPointHistory[actIdx];
                for (int i = 0; i < actEntries.Count; i++)
                {
                    MapPointHistoryEntry entry = actEntries[i];
                    if (entry.MapPointType == MapPointType.Unknown)
                        unknowns++;

                    PlayerMapPointHistoryEntry? pStats = entry.PlayerStats
                        .FirstOrDefault(s => s.PlayerId == player.NetId);
                    if (pStats == null)
                        continue;

                    foreach (CardChoiceHistoryEntry choice in pStats.CardChoices)
                    {
                        if (choice.wasPicked || choice.Card?.Id == null)
                            continue;
                        if (!seenIds.Add(choice.Card.Id))
                            continue;

                        CardModel? reconstructed = TryCreateUpgradedPreview(choice.Card, player);
                        if (reconstructed != null)
                            skippedPool.Add(reconstructed);
                    }
                }
            }

            _unknownRoomCount = Math.Max(1, unknowns);
            _skippedFoundCount = skippedPool.Count;

            // Deterministically sample up to 3 from skipped cards.
            while (_recoveryPreviews.Count < RecoveryChoiceCount && skippedPool.Count > 0)
            {
                int pickIdx = Rng.NextInt(skippedPool.Count);
                _recoveryPreviews.Add(skippedPool[pickIdx]);
                skippedPool.RemoveAt(pickIdx);
            }

            // Fill any shortfall up to 3 with random unlocked character class cards so the well is never empty.
            if (_recoveryPreviews.Count < RecoveryChoiceCount)
            {
                List<CardModel> fallbackPool = player.Character.CardPool
                    .GetUnlockedCards(player.UnlockState, runState.CardMultiplayerConstraint)
                    .Where(c => !seenIds.Contains(c.Id)
                                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
                                && c.Type is CardType.Attack or CardType.Skill or CardType.Power)
                    .OrderBy(static c => c.Id.Entry)
                    .ToList();

                while (_recoveryPreviews.Count < RecoveryChoiceCount && fallbackPool.Count > 0)
                {
                    int idx = Rng.NextInt(fallbackPool.Count);
                    CardModel canonical = fallbackPool[idx];
                    fallbackPool.RemoveAt(idx);
                    seenIds.Add(canonical.Id);
                    CardModel preview = (CardModel)canonical.ToMutable();
                    preview.Owner = player;
                    if (preview.IsUpgradable)
                    {
                        preview.UpgradeInternal();
                        preview.FinalizeUpgradeInternal();
                    }
                    _recoveryPreviews.Add(preview);
                }
            }

            // 2. Locate most recently added removable card in Deck (scan MapPointHistory backwards first).
            _latestRemovableCard = FindMostRecentlyAddedRemovableCard(player, runState);
        }

        DynamicVars["UnknownCount"].BaseValue = _unknownRoomCount;
        DynamicVars["UnknownGold"].BaseValue = UnknownGoldReward;
        ((StringVar)DynamicVars["LatestCard"]).StringValue = _latestRemovableCard?.Title ?? string.Empty;
        string summarySeparator = (LocManager.Instance?.Language ?? "eng").StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? "、"
            : ", ";
        ((StringVar)DynamicVars["SkippedSummary"]).StringValue = _recoveryPreviews.Count > 0
            ? string.Join(summarySeparator, _recoveryPreviews.Select(static c => c.Title))
            : "—";
    }

    private static CardModel? TryCreateUpgradedPreview(SerializableCard serialized, Player player)
    {
        try
        {
            CardModel card = CardModel.FromSerializable(serialized);
            if (card is DeprecatedCard || card.Type is not (CardType.Attack or CardType.Skill or CardType.Power))
                return null;
            card.Owner = player;
            if (card.IsUpgradable)
            {
                card.UpgradeInternal();
                card.FinalizeUpgradeInternal();
            }
            return card;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static CardModel? FindMostRecentlyAddedRemovableCard(Player player, IRunState runState)
    {
        List<CardModel> removableDeck = player.Deck.Cards.Where(static c => c.IsRemovable).ToList();
        if (removableDeck.Count == 0)
            return null;

        for (int actIdx = runState.MapPointHistory.Count - 1; actIdx >= 0; actIdx--)
        {
            IReadOnlyList<MapPointHistoryEntry> actEntries = runState.MapPointHistory[actIdx];
            for (int i = actEntries.Count - 1; i >= 0; i--)
            {
                PlayerMapPointHistoryEntry? pStats = actEntries[i].PlayerStats
                    .FirstOrDefault(s => s.PlayerId == player.NetId);
                if (pStats == null)
                    continue;

                for (int g = pStats.CardsGained.Count - 1; g >= 0; g--)
                {
                    SerializableCard gained = pStats.CardsGained[g];
                    CardModel? match = removableDeck.LastOrDefault(
                        c => c.Id == gained.Id && c.CurrentUpgradeLevel == gained.CurrentUpgradeLevel)
                        ?? removableDeck.LastOrDefault(c => c.Id == gained.Id);
                    if (match != null)
                        return match;
                }

                for (int ch = pStats.CardChoices.Count - 1; ch >= 0; ch--)
                {
                    CardChoiceHistoryEntry choice = pStats.CardChoices[ch];
                    if (!choice.wasPicked || choice.Card == null)
                        continue;
                    CardModel? match = removableDeck.LastOrDefault(c => c.Id == choice.Card.Id);
                    if (match != null)
                        return match;
                }
            }
        }

        // Deck maintains insertion order; the last removable entry is the newest fallback.
        return removableDeck[^1];
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        EnsureHistoryInspected();

        List<IHoverTip> recoverTips = [];
        foreach (CardModel preview in _recoveryPreviews)
            recoverTips.Add(HoverTipFactory.FromCard(preview));

        bool canRecover = _recoveryPreviews.Count > 0;
        string recoverKey = _skippedFoundCount > 0 ? "RECOVER_SKIPPED" : "RECOVER_SKIPPED_FALLBACK";
        EventOption recoverOption = new(
            this,
            canRecover ? RecoverSkippedAsync : null,
            InitialOptionKey(recoverKey),
            recoverTips);

        EventOption cashOption = new(
            this,
            CashUnknownsAsync,
            InitialOptionKey("CASH_UNKNOWNS"));

        bool canUndo = _latestRemovableCard != null
                       && EventOwner.Deck.Cards.Contains(_latestRemovableCard)
                       && _latestRemovableCard.IsRemovable;
        List<IHoverTip> undoTips = canUndo && _latestRemovableCard != null
            ? [HoverTipFactory.FromCard(_latestRemovableCard)]
            : [];
        EventOption undoOption = new(
            this,
            canUndo ? UndoLatestAsync : null,
            InitialOptionKey(canUndo ? "UNDO_LATEST" : "UNDO_LATEST_LOCKED"),
            undoTips);

        return [recoverOption, cashOption, undoOption];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private void CancelToInitial()
    {
        _settling = false;
        LocString desc = InitialDescription;
        DynamicVars.AddTo(desc);
        SetEventState(desc, GenerateInitialOptions());
    }

    private async Task RecoverSkippedAsync()
    {
        if (!BeginSettlement())
            return;

        EnsureHistoryInspected();
        if (_recoveryPreviews.Count == 0)
        {
            CancelToInitial();
            return;
        }

        // Native 3-card horizontal selection screen (supports single-click pick + real Skip button to cancel back).
        // NSimpleCardSelectScreen ignores CardSelectorPrefs.Cancelable completely.
        IReadOnlyList<CardModel> choices = _recoveryPreviews.Count <= RecoveryChoiceCount
            ? _recoveryPreviews
            : _recoveryPreviews.Take(RecoveryChoiceCount).ToList();
        CardModel? picked = await CardSelectCmd.FromChooseACardScreen(
            new BlockingPlayerChoiceContext(),
            choices,
            EventOwner,
            canSkip: true);
        if (picked == null || EventOwner.Creature.IsDead)
        {
            CancelToInitial();
            return;
        }

        await ApplyRecoveryChoiceAsync(picked);
    }

    public async Task ApplyRecoveryChoiceAsync(CardModel pickedPreview)
    {
        Player player = EventOwner;
        CardModel granted = player.RunState.CreateCard(pickedPreview.CanonicalInstance, player);
        if (pickedPreview.Enchantment != null)
        {
            SerializableEnchantment savedEnchant = pickedPreview.Enchantment.ToSerializable();
            granted.EnchantInternal(EnchantmentModel.FromSerializable(savedEnchant), savedEnchant.Amount);
            granted.Enchantment?.ModifyCard();
            granted.FinalizeUpgradeInternal();
        }
        while (granted.CurrentUpgradeLevel < pickedPreview.CurrentUpgradeLevel && granted.IsUpgradable)
        {
            granted.UpgradeInternal();
            granted.FinalizeUpgradeInternal();
        }
        if (granted.IsUpgradable && !granted.IsUpgraded)
        {
            granted.UpgradeInternal();
            granted.FinalizeUpgradeInternal();
        }

        CardPileAddResult result = await CardPileCmd.Add(granted, PileType.Deck);
        CardCmd.PreviewCardPileAdd(result);
        ((StringVar)DynamicVars["RecoveredCard"]).StringValue = granted.Title;
        Finish("RECOVER_SKIPPED");
    }

    private async Task CashUnknownsAsync()
    {
        if (!BeginSettlement())
            return;

        EnsureHistoryInspected();
        await PlayerCmd.GainGold(UnknownGoldReward, EventOwner);
        Finish("CASH_UNKNOWNS");
    }

    private async Task UndoLatestAsync()
    {
        if (!BeginSettlement())
            return;

        EnsureHistoryInspected();
        if (_latestRemovableCard == null
            || !EventOwner.Deck.Cards.Contains(_latestRemovableCard)
            || !_latestRemovableCard.IsRemovable)
        {
            CancelToInitial();
            return;
        }

        await CardPileCmd.RemoveFromDeck(_latestRemovableCard);
        Finish("UNDO_LATEST");
    }

    private void Finish(string pageKey)
    {
        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }
}
