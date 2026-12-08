using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 【日灼】 (Solar Scorch) — Player-side signature affliction mechanic for “日与月” ("Sun and Moon") — Sun Phase.
/// Exact Sun/Moon mirror of <see cref="ThingsLunarFrostPower"/>:
///   - Queued on the player by <see cref="ThingsSunCelestial"/>'s 【灼锋烙日】 (SCORCHING_HALO_MOVE).
///   - At the start of the player's next turn (after draw), randomly ignites cards of any type in Hand
///     with <see cref="ThingsAflame"/> (着火, default 3-play per-card countdown stored in <see cref="AfflictionModel.Amount"/>)
///     until at most <c>min(max(0, hand.Count - 3), 2)</c> cards in Hand are Aflame, without resetting existing counts or stealing external Aflame cards.
///   - Playing an owned burning card extinguishes it cleanly; each owned burning card counts down independently only while in Hand
///     and Exhausts when reaching 0. Burning counts persist across turns and Draw/Discard piles without forcing Retain.
///   - Uses <see cref="PowerType.None"/> (matching <see cref="ThingsLunarFrostPower"/> and <see cref="ThingsArsonistEmberPower"/>)
///     so starting Artifact does not trivially invalidate the Boss's signature phase mechanic.
/// </summary>
public sealed class ThingsSolarScorchPower : ThingsPowerModel
{
    public const int DefaultEmberPlays = ThingsAflame.DefaultEmberPlays;
    public const int HandReserveCount = 3;
    public const int MaxAfflictedCardsInHand = 2;

    private bool _pending = true;
    private bool _active;
    private int _pendingEmberPlays = DefaultEmberPlays;
    private HashSet<CardModel> _ignitedCards = [];
    private Dictionary<CardModel, HashSet<CardModel>> _pendingExhaustByPlayed = [];
    private Dictionary<CardModel, CardModel> _justIgnitedBySourceCard = [];
    private Dictionary<CardModel, CardPlay> _justIgnitedByPlay = [];
    private CardPlay? _lastProcessedFirstPlay;
    private bool _isPulsing;

    public override PowerType Type => PowerType.None;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldScaleInMultiplayer => false;

    public bool Pending => _pending;
    public bool Active => _active;
    public int PendingEmberPlays => _pendingEmberPlays;

    public int TicksRemaining
    {
        get
        {
            if (!IsMutable)
                return DefaultEmberPlays;
            if (HasOwnedAflameInHand(out int handMin))
                return handMin;
            if (HasOwnedAflameInCycle(out int cycleMin))
                return cycleMin;
            return _pending ? Math.Max(1, _pendingEmberPlays) : 0;
        }
    }

    public override int DisplayAmount => TicksRemaining;

    public bool OwnsCard(CardModel card) =>
        _active &&
        _ignitedCards.Contains(card) &&
        ThingsAflame.IsInCombatCycle(card) &&
        card.Affliction is ThingsAflame;

    public override Color AmountLabelColor =>
        _active && HasOwnedAflameInHand(out int minHand) && minHand <= 1
            ? _debuffAmountLabelColor
            : _normalAmountLabelColor;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Amount", DefaultEmberPlays),
        new IntVar("Ticks", DefaultEmberPlays),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            IEnumerable<IHoverTip> tips = HoverTipFactory.FromAffliction<ThingsAflame>(DefaultEmberPlays);
            if (IsMutable && _active && HasAnyOwnedAflameInCycle())
            {
                tips = tips.Append(HoverTipFactory.FromKeyword(CardKeyword.Exhaust));
            }
            return tips.DistinctBy(static tip => tip.Id);
        }
    }

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (!IsMutable)
                return base.SmartDescriptionLocKey;

            UpdateDynamicVars();
            bool hasAflame = _active && HasAnyOwnedAflameInCycle();
            if (_pending && hasAflame)
                return "THINGS_SOLAR_SCORCH_POWER.activePendingDescription";
            return hasAflame
                ? "THINGS_SOLAR_SCORCH_POWER.activeDescription"
                : base.SmartDescriptionLocKey;
        }
    }

    public static async Task ApplyOrQueueAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature applier,
        int emberPlays = DefaultEmberPlays)
    {
        int plays = Math.Max(1, emberPlays);
        if (target.GetPower<ThingsSolarScorchPower>() is { } existing)
        {
            existing.QueueScorch(plays);
            return;
        }

        await PowerCmd.Apply<ThingsSolarScorchPower>(choiceContext, target, plays, applier, null);
    }

    public static async Task<bool> IgniteCardNowAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        CardModel card,
        CardModel? sourceCard = null,
        int emberPlays = DefaultEmberPlays,
        CardPlay? sourceCardPlay = null)
    {
        if (!target.IsAlive || CombatManager.Instance.IsOverOrEnding || card.Pile?.Type != PileType.Hand)
            return false;

        AfflictionModel aflameModel = ModelDb.Affliction<ThingsAflame>();
        if (card.Affliction is ThingsAflame || !aflameModel.CanAfflict(card))
            return false;

        int plays = Math.Max(1, emberPlays);
        await CardCmd.AfflictAndPreview<ThingsAflame>([card], plays, CardPreviewStyle.None);
        if (card.Affliction is not ThingsAflame)
            return false;

        if (target.GetPower<ThingsSolarScorchPower>() is { } existing)
        {
            existing.AdoptImmediateIgnitedCard(card, sourceCard, sourceCardPlay);
        }
        else
        {
            await PowerCmd.Apply<ThingsSolarScorchPower>(choiceContext, target, plays, target, sourceCard);
            if (target.GetPower<ThingsSolarScorchPower>() is { } applied)
                applied.ConfigureImmediateActive(card, sourceCard, plays, sourceCardPlay);
        }

        NAflameCardOverlay.RefreshUrgency(card, ThingsAflame.GetUrgency(plays));
        if (TestMode.IsOff && target.CombatState?.IsLiveCombat() == true)
            SfxCmd.Play("event:/sfx/characters/attack_fire");

        return true;
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _ignitedCards = [.. _ignitedCards];
        _pendingExhaustByPlayed = _pendingExhaustByPlayed.ToDictionary(
            static entry => entry.Key,
            static entry => new HashSet<CardModel>(entry.Value));
        _justIgnitedBySourceCard = new Dictionary<CardModel, CardModel>(_justIgnitedBySourceCard);
        _justIgnitedByPlay = new Dictionary<CardModel, CardPlay>(_justIgnitedByPlay);
        _lastProcessedFirstPlay = null;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _pending = true;
        _active = false;
        _pendingEmberPlays = DefaultEmberPlays;
        _ignitedCards = [];
        _pendingExhaustByPlayed = [];
        _justIgnitedBySourceCard = [];
        _justIgnitedByPlay = [];
        _lastProcessedFirstPlay = null;
        _isPulsing = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _pending = true;
        _active = false;
        _pendingEmberPlays = Math.Max(1, Amount > 0 ? Amount : DefaultEmberPlays);
        _ignitedCards.Clear();
        _pendingExhaustByPlayed.Clear();
        _justIgnitedBySourceCard.Clear();
        _justIgnitedByPlay.Clear();
        _lastProcessedFirstPlay = null;
        UpdateDynamicVars();
        SyncWarningPulse();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    private void ConfigureImmediateActive(CardModel card, CardModel? sourceCard, int plays, CardPlay? sourceCardPlay)
    {
        AssertMutable();
        _pending = false;
        _active = true;
        _pendingEmberPlays = Math.Max(1, plays);
        _ignitedCards.Add(card);
        RegisterJustIgnited(card, sourceCard, sourceCardPlay);
        UpdateDynamicVars();
        SyncWarningPulse();
        InvokeDisplayAmountChanged();
    }

    private void AdoptImmediateIgnitedCard(CardModel card, CardModel? sourceCard, CardPlay? sourceCardPlay)
    {
        AssertMutable();
        // Preserve any existing _pending next-turn ignition while immediately tracking this Aflame card!
        _active = true;
        _ignitedCards.Add(card);
        RegisterJustIgnited(card, sourceCard, sourceCardPlay);
        UpdateDynamicVars();
        SyncWarningPulse();
        InvokeDisplayAmountChanged();
        Flash();
    }

    private void RegisterJustIgnited(CardModel card, CardModel? sourceCard, CardPlay? sourceCardPlay)
    {
        if (sourceCardPlay != null)
        {
            // Key by CardPlay reference equality so freshly ignited cards never decrement from their
            // own triggering play even under reversed hook order, and never leave stale CardModel
            // collisions across shuffles or same-turn redraws. Skip recording when this power has
            // already processed PlayIndex == 0 for sourceCardPlay.
            if (!ReferenceEquals(_lastProcessedFirstPlay, sourceCardPlay))
                _justIgnitedByPlay[card] = sourceCardPlay;
            return;
        }

        if (sourceCard != null)
            _justIgnitedBySourceCard[card] = sourceCard;
    }

    private void ClearJustIgnitedBySource(CardModel sourceCard)
    {
        if (_justIgnitedBySourceCard.Count == 0)
            return;
        foreach (KeyValuePair<CardModel, CardModel> entry in _justIgnitedBySourceCard.ToArray())
        {
            if (ReferenceEquals(entry.Value, sourceCard))
                _justIgnitedBySourceCard.Remove(entry.Key);
        }
    }

    private void ClearJustIgnitedByPlay(CardPlay cardPlay)
    {
        if (_justIgnitedByPlay.Count == 0)
            return;
        foreach (KeyValuePair<CardModel, CardPlay> entry in _justIgnitedByPlay.ToArray())
        {
            if (ReferenceEquals(entry.Value, cardPlay))
                _justIgnitedByPlay.Remove(entry.Key);
        }
    }

    private void RemoveFromPendingExhaust(CardModel card)
    {
        if (_pendingExhaustByPlayed.Count == 0)
            return;
        foreach (HashSet<CardModel> pendingSet in _pendingExhaustByPlayed.Values)
            pendingSet.Remove(card);
    }

    public void QueueScorch(int emberPlays = DefaultEmberPlays)
    {
        AssertMutable();
        _pending = true;
        _pendingEmberPlays = Math.Max(1, emberPlays);
        PruneIgnitedCards();
        _active = HasAnyOwnedAflameInCycle();
        int targetAmount = Math.Max(1, TicksRemaining);
        if (Amount != targetAmount)
            SetAmount(targetAmount, silent: true);
        UpdateDynamicVars();
        SyncWarningPulse();
        InvokeDisplayAmountChanged();
        Flash();
    }

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || !_pending || CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return;

        int emberPlays = Math.Max(1, _pendingEmberPlays);
        _pending = false;
        _pendingExhaustByPlayed.Clear();
        PruneIgnitedCards();

        AfflictionModel aflameModel = ModelDb.Affliction<ThingsAflame>();
        IReadOnlyList<CardModel> handCards = player.PlayerCombatState?.Hand.Cards ?? [];

        int targetTotal = Math.Min(Math.Max(0, handCards.Count - HandReserveCount), MaxAfflictedCardsInHand);
        int alreadyAflame = handCards.Count(static c => c.Affliction is ThingsAflame);
        int need = Math.Max(0, targetTotal - alreadyAflame);

        List<CardModel> candidates = handCards
            .Where(card => card.Affliction == null && aflameModel.CanAfflict(card))
            .ToList();

        List<CardModel> chosen = SampleDistinct(candidates, need, player.RunState.Rng.CombatCardSelection);

        if (chosen.Count > 0)
        {
            await CardCmd.AfflictAndPreview<ThingsAflame>(chosen, emberPlays, CardPreviewStyle.None);
            foreach (CardModel card in chosen)
            {
                if (card.Affliction is ThingsAflame)
                {
                    _ignitedCards.Add(card);
                    NAflameCardOverlay.RefreshUrgency(card, ThingsAflame.GetUrgency(emberPlays));
                }
            }
        }

        if (!HasAnyOwnedAflameInCycle())
        {
            _active = false;
            _ignitedCards.Clear();
            UpdateDynamicVars();
            SyncWarningPulse();
            InvokeDisplayAmountChanged();
            if (!_pending && Owner.Powers.Contains(this))
                await PowerCmd.Remove(this);
            return;
        }

        _active = true;
        UpdateDynamicVars();
        SyncWarningPulse();
        InvokeDisplayAmountChanged();
        Flash();
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        _justIgnitedByPlay.Clear();
        _lastProcessedFirstPlay = null;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return;
        if (GetCardPlayActor(cardPlay) != Owner.Player)
            return;

        CardModel card = cardPlay.Card;
        bool isFirstPlay = cardPlay.PlayIndex == 0;
        if (isFirstPlay)
            _lastProcessedFirstPlay = cardPlay;

        if (!_active)
            return;

        bool isLastPlay = cardPlay.PlayIndex >= cardPlay.PlayCount - 1 ||
            ThingsGreedyTome.HasPendingTransformAfterPlay(card);

        if (isLastPlay)
        {
            _justIgnitedBySourceCard.Remove(card);
            _justIgnitedByPlay.Remove(card);
            if (_ignitedCards.Remove(card) && card.Affliction is ThingsAflame)
            {
                NAflameCardOverlay.PlayExtinguish(card);
                CardCmd.ClearAffliction(card);
            }
        }

        PlayerCombatState? pcs = Owner.Player?.PlayerCombatState;
        List<CardModel> toExhaustNow = [];

        if (isFirstPlay && pcs != null)
        {
            foreach (CardModel burning in pcs.Hand.Cards.ToArray())
            {
                if (ReferenceEquals(burning, card) || !_ignitedCards.Contains(burning))
                    continue;
                if (burning.Affliction is not ThingsAflame aflame)
                    continue;
                if (_justIgnitedByPlay.TryGetValue(burning, out CardPlay? sourcePlay))
                {
                    _justIgnitedByPlay.Remove(burning);
                    if (ReferenceEquals(sourcePlay, cardPlay))
                        continue;
                }
                if (_justIgnitedBySourceCard.TryGetValue(burning, out CardModel? src) && ReferenceEquals(src, card))
                    continue;

                int next = Math.Max(0, aflame.Amount - 1);
                if (next > 0)
                {
                    aflame.Amount = next;
                    NAflameCardOverlay.RefreshUrgency(burning, ThingsAflame.GetUrgency(next));
                }
                else if (isLastPlay)
                {
                    toExhaustNow.Add(burning);
                }
                else
                {
                    // Keep Amount at 1 while a repeated play resolves so card text does not flash 0 mid-repeat.
                    if (aflame.Amount != 1)
                        aflame.Amount = 1;
                    NAflameCardOverlay.RefreshUrgency(burning, ThingsAflame.GetUrgency(1));
                    if (!_pendingExhaustByPlayed.TryGetValue(card, out HashSet<CardModel>? pendingSet))
                    {
                        pendingSet = [];
                        _pendingExhaustByPlayed[card] = pendingSet;
                    }
                    pendingSet.Add(burning);
                }
            }
        }
        else if (!isFirstPlay && isLastPlay && _pendingExhaustByPlayed.Remove(card, out HashSet<CardModel>? queued) && pcs != null)
        {
            foreach (CardModel burning in pcs.Hand.Cards.ToArray())
            {
                if (queued.Contains(burning) &&
                    _ignitedCards.Contains(burning) &&
                    burning.Affliction is ThingsAflame)
                {
                    toExhaustNow.Add(burning);
                }
            }
        }

        if (isLastPlay)
        {
            _pendingExhaustByPlayed.Remove(card);
            ClearJustIgnitedBySource(card);
            ClearJustIgnitedByPlay(cardPlay);
        }

        if (toExhaustNow.Count > 0)
        {
            Flash();
            if (TestMode.IsOff && CombatState.IsLiveCombat())
            {
                SfxCmd.Play(ThingsArsonist.FlamethrowerSfx);
                NCombatRoom.Instance?.CombatVfxContainer.AddChildSafely(NFireBurstVfx.Create(Owner, 0.75f));
            }

            foreach (CardModel burningCard in toExhaustNow)
            {
                if (CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
                    break;

                _ignitedCards.Remove(burningCard);
                if (burningCard.Pile?.Type != PileType.Hand || burningCard.Affliction is not ThingsAflame)
                    continue;

                NAflameCardOverlay.PlayBurnUp(burningCard);
                CardCmd.ClearAffliction(burningCard);
                await CardCmd.Exhaust(choiceContext, burningCard);
            }
        }

        PruneIgnitedCards();
        if (isLastPlay)
        {
            _active = HasAnyOwnedAflameInCycle();
            if (!_active)
                _ignitedCards.Clear();

            UpdateDynamicVars();
            SyncWarningPulse();
            InvokeDisplayAmountChanged();

            if (!_pending && !_active && Owner.Powers.Contains(this))
                await PowerCmd.Remove(this);
            return;
        }

        UpdateDynamicVars();
        SyncWarningPulse();
        InvokeDisplayAmountChanged();
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Owner != Owner.Player)
            return;

        if (card.Pile?.Type == PileType.Hand && _ignitedCards.Contains(card) && card.Affliction is ThingsAflame aflame)
        {
            NAflameCardOverlay.RefreshUrgency(card, ThingsAflame.GetUrgency(aflame.Amount));
        }
        else if (!ThingsAflame.IsInCombatCycle(card))
        {
            _justIgnitedBySourceCard.Remove(card);
            _justIgnitedByPlay.Remove(card);
            RemoveFromPendingExhaust(card);
            if (_ignitedCards.Remove(card) && card.Affliction is ThingsAflame)
                CardCmd.ClearAffliction(card);
        }

        PruneIgnitedCards();

        if (_active && !CombatManager.Instance.IsOverOrEnding && !Owner.IsDead && !HasAnyOwnedAflameInCycle())
        {
            _active = false;
            _ignitedCards.Clear();
            _pendingExhaustByPlayed.Clear();
            UpdateDynamicVars();
            SyncWarningPulse();
            InvokeDisplayAmountChanged();
            if (!_pending && Owner.Powers.Contains(this))
                await PowerCmd.Remove(this);
            return;
        }

        if (IsMutable)
        {
            UpdateDynamicVars();
            SyncWarningPulse();
            InvokeDisplayAmountChanged();
        }
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (wasRemovalPrevented)
            return;

        if (creature == Owner)
        {
            ClearOwnedAflameCards(playExtinguish: false);
            _pending = false;
            _active = false;
            _lastProcessedFirstPlay = null;
            SyncWarningPulse();
            return;
        }

        if (CombatState is not { } combatState)
            return;

        bool combatHeldOpen = combatState.Enemies.Any(e => e.Powers.Any(p => p.ShouldStopCombatFromEnding()));
        bool combatEnding = CombatManager.Instance.IsOverOrEnding ||
            (!combatHeldOpen && !combatState.Enemies.Any(e => e.IsAlive && e != creature));

        bool isSunOrEclipse = creature.Monster is ThingsSunCelestial or ThingsEclipseCelestial;
        bool hasOtherSunOrEclipse = combatState.Enemies.Any(e =>
            e.IsAlive && e != creature && e.Monster is ThingsSunCelestial or ThingsEclipseCelestial);

        if (combatEnding || (isSunOrEclipse && !hasOtherSunOrEclipse))
        {
            ClearOwnedAflameCards(playExtinguish: !combatEnding);
            _pending = false;
            _active = false;
            _lastProcessedFirstPlay = null;
            SyncWarningPulse();
            if (Owner.Powers.Contains(this))
                await PowerCmd.Remove(this);
        }
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        ClearOwnedAflameCards(playExtinguish: false);
        _pending = false;
        _active = false;
        _lastProcessedFirstPlay = null;
        StopPulseIfNeeded();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ClearOwnedAflameCards(playExtinguish: false);
        _pending = false;
        _active = false;
        _lastProcessedFirstPlay = null;
        StopPulseIfNeeded();
        return Task.CompletedTask;
    }

    private static List<CardModel> SampleDistinct(List<CardModel> pool, int count, Rng rng)
    {
        int take = Math.Min(Math.Max(0, count), pool.Count);
        if (take == 0)
            return [];
        if (take == pool.Count)
            return [.. pool];

        List<CardModel> working = [.. pool];
        List<CardModel> chosen = new(take);
        for (int i = 0; i < take; i++)
        {
            int idx = rng.NextInt(working.Count);
            chosen.Add(working[idx]);
            working.RemoveAt(idx);
        }
        return chosen;
    }

    private void PruneIgnitedCards()
    {
        _ignitedCards.RemoveWhere(static c =>
            !ThingsAflame.IsInCombatCycle(c) || c.Affliction is not ThingsAflame);
    }

    private bool HasOwnedAflameInHand(out int minRemaining)
    {
        minRemaining = int.MaxValue;
        if (!IsMutable || _ignitedCards.Count == 0)
        {
            minRemaining = 0;
            return false;
        }

        bool found = false;
        foreach (CardModel card in _ignitedCards)
        {
            if (card.Pile?.Type == PileType.Hand && card.Affliction is ThingsAflame aflame)
            {
                found = true;
                if (aflame.Amount < minRemaining)
                    minRemaining = aflame.Amount;
            }
        }

        minRemaining = found ? Math.Max(0, minRemaining) : 0;
        return found;
    }

    private bool HasOwnedAflameInCycle(out int minRemaining)
    {
        minRemaining = int.MaxValue;
        if (!IsMutable || _ignitedCards.Count == 0)
        {
            minRemaining = 0;
            return false;
        }

        bool found = false;
        foreach (CardModel card in _ignitedCards)
        {
            if (ThingsAflame.IsInCombatCycle(card) && card.Affliction is ThingsAflame aflame)
            {
                found = true;
                if (aflame.Amount < minRemaining)
                    minRemaining = aflame.Amount;
            }
        }

        minRemaining = found ? Math.Max(0, minRemaining) : 0;
        return found;
    }

    private bool HasAnyOwnedAflameInCycle() => HasOwnedAflameInCycle(out _);

    private void ClearOwnedAflameCards(bool playExtinguish)
    {
        if (_ignitedCards.Count > 0)
        {
            foreach (CardModel card in _ignitedCards.ToArray())
            {
                if (card.Affliction is not ThingsAflame)
                    continue;
                if (playExtinguish && card.Pile?.Type == PileType.Hand)
                    NAflameCardOverlay.PlayExtinguish(card);
                CardCmd.ClearAffliction(card);
            }
        }

        _ignitedCards.Clear();
        _pendingExhaustByPlayed.Clear();
        _justIgnitedBySourceCard.Clear();
        _justIgnitedByPlay.Clear();
    }

    private void StopPulseIfNeeded()
    {
        if (_isPulsing)
        {
            _isPulsing = false;
            StopPulsing();
        }
    }

    private void SyncWarningPulse()
    {
        bool shouldPulse = IsMutable && Owner.IsAlive && _active && HasOwnedAflameInHand(out int minHand) && minHand <= 1;
        if (shouldPulse && !_isPulsing)
        {
            _isPulsing = true;
            StartPulsing();
        }
        else if (!shouldPulse && _isPulsing)
        {
            _isPulsing = false;
            StopPulsing();
        }

        if (IsMutable && Owner.Player?.PlayerCombatState is { } pcs && _ignitedCards.Count > 0)
        {
            foreach (CardModel card in pcs.Hand.Cards)
            {
                if (_ignitedCards.Contains(card) && card.Affliction is ThingsAflame aflame)
                    NAflameCardOverlay.RefreshUrgency(card, ThingsAflame.GetUrgency(aflame.Amount));
            }
        }
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;
        DynamicVars["Amount"].BaseValue = DisplayAmount;
        DynamicVars["Ticks"].BaseValue = Math.Max(1, _pendingEmberPlays);
    }
}
