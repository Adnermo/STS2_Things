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
/// Burning-hand 3-tick countdown power applied by 纵火者 (Arsonist) and 日之图腾 (Sun Totem):
/// 【余烬倒数】 (Ember Countdown).
/// Uses <see cref="PowerType.None"/> (matching <see cref="ThingsGreedyCountPower"/> and vanilla ImpaledPower)
/// so starting Artifact neither blocks nor wastes charges.
/// Supports igniting all ignitable Hand cards (<see cref="PendingIgniteCardLimit"/> == 0, Arsonist)
/// or up to N random ignitable Hand cards (<see cref="PendingIgniteCardLimit"/> &gt; 0, e.g. 2 for Sun Totem).
/// Each burning card tracks its own independent <see cref="ThingsAflame"/> play countdown in <see cref="AfflictionModel.Amount"/>,
/// decrements only while in Hand, and persists across turns and Draw/Discard piles without forcing Retain.
/// </summary>
public sealed class ThingsArsonistEmberPower : ThingsPowerModel
{
    private bool _pending = true;
    private bool _active;
    private int _pendingIgniteCardLimit;
    private HashSet<CardModel> _ignitedCards = [];
    private Dictionary<CardModel, HashSet<CardModel>> _pendingExhaustByPlayed = [];
    private bool _isPulsing;

    public override PowerType Type => PowerType.None;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => false;

    public bool Pending => _pending;

    public bool Active => _active;

    public int TicksRemaining
    {
        get
        {
            if (!IsMutable)
                return ThingsArsonist.EmberTickCount;

            if (TryGetMinTrackedAmountInHand(out int handMin))
                return handMin;

            if (TryGetMinTrackedAmountInCycle(out int cycleMin))
                return cycleMin;

            return _pending
                ? ThingsArsonist.EmberTickCount
                : 0;
        }
    }

    public int PendingIgniteCardLimit => _pendingIgniteCardLimit;

    public override int DisplayAmount => TicksRemaining;

    public bool OwnsCard(CardModel card) =>
        _active &&
        _ignitedCards.Contains(card) &&
        card.Affliction is ThingsAflame &&
        ThingsAflame.IsInCombatCycle(card);

    public override Color AmountLabelColor =>
        IsMutable && _active && HasUrgentTrackedAflameInHand()
            ? _debuffAmountLabelColor
            : _normalAmountLabelColor;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Amount", ThingsArsonist.EmberTickCount),
        new IntVar("Ticks", ThingsArsonist.EmberTickCount),
        new IntVar("CardLimit", 0),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsAflame>(ThingsArsonist.EmberTickCount)
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Exhaust))
            .DistinctBy(static tip => tip.Id);

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
            {
                UpdateDynamicVars();
            }

            if (!IsMutable)
            {
                return base.SmartDescriptionLocKey;
            }

            bool hasTracked = HasTrackedAflameInCycle();
            if (_pending && !hasTracked)
            {
                return _pendingIgniteCardLimit > 0
                    ? "THINGS_ARSONIST_EMBER_POWER.pendingLimitedDescription"
                    : base.SmartDescriptionLocKey;
            }

            return hasTracked
                ? "THINGS_ARSONIST_EMBER_POWER.activeDescription"
                : base.SmartDescriptionLocKey;
        }
    }

    public static async Task ApplyOrQueueAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature applier,
        int igniteCardLimit = 0)
    {
        int normalizedLimit = Math.Max(0, igniteCardLimit);
        if (target.GetPower<ThingsArsonistEmberPower>() is { } existing)
        {
            existing.QueueIgnition(normalizedLimit);
            return;
        }

        await PowerCmd.Apply<ThingsArsonistEmberPower>(
            choiceContext, target, ThingsArsonist.EmberTickCount, applier, null);
        if (target.GetPower<ThingsArsonistEmberPower>() is { } applied)
        {
            applied.SetPendingIgniteCardLimit(normalizedLimit);
        }
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _ignitedCards = [.. _ignitedCards];
        _pendingExhaustByPlayed = _pendingExhaustByPlayed.ToDictionary(
            static kv => kv.Key,
            static kv => new HashSet<CardModel>(kv.Value));
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _pending = true;
        _active = false;
        _pendingIgniteCardLimit = 0;
        _ignitedCards = [];
        _pendingExhaustByPlayed = [];
        _isPulsing = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _pending = true;
        _active = false;
        _pendingIgniteCardLimit = 0;
        _ignitedCards.Clear();
        _pendingExhaustByPlayed.Clear();
        UpdateDynamicVars();
        SyncWarningPulse();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (ReferenceEquals(power, this) && amount > 0m && Amount > ThingsArsonist.EmberTickCount)
        {
            QueueIgnition(0);
        }
        return Task.CompletedTask;
    }

    public void RefreshForNextTurn() => QueueIgnition(0);

    public void QueueIgnition(int igniteCardLimit)
    {
        AssertMutable();
        int normalizedLimit = Math.Max(0, igniteCardLimit);

        if (_pending)
        {
            _pendingIgniteCardLimit = _pendingIgniteCardLimit == 0 || normalizedLimit == 0
                ? 0
                : Math.Max(_pendingIgniteCardLimit, normalizedLimit);
        }
        else
        {
            _pending = true;
            _pendingIgniteCardLimit = normalizedLimit;
        }

        PruneTrackedAflameCards();
        _active = HasTrackedAflameInCycle();
        if (Amount != ThingsArsonist.EmberTickCount)
        {
            SetAmount(ThingsArsonist.EmberTickCount, silent: true);
        }
        UpdateDynamicVars();
        SyncWarningPulse();
        InvokeDisplayAmountChanged();
        Flash();
    }

    internal void SetPendingIgniteCardLimit(int igniteCardLimit)
    {
        AssertMutable();
        _pendingIgniteCardLimit = Math.Max(0, igniteCardLimit);
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
    }

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || !_pending || CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return;

        int igniteLimit = _pendingIgniteCardLimit;
        _pending = false;
        _pendingIgniteCardLimit = 0;
        _pendingExhaustByPlayed.Clear();
        PruneTrackedAflameCards();

        AfflictionModel aflameModel = ModelDb.Affliction<ThingsAflame>();
        List<CardModel> ignitable = player.PlayerCombatState?.Hand.Cards
            .Where(card => aflameModel.CanAfflict(card))
            .ToList() ?? [];

        List<CardModel> chosen = igniteLimit > 0 && ignitable.Count > igniteLimit
            ? PickRandomCards(ignitable, igniteLimit, player.RunState.Rng.CombatCardSelection)
            : ignitable;

        if (chosen.Count > 0)
        {
            await CardCmd.AfflictAndPreview<ThingsAflame>(chosen, ThingsArsonist.EmberTickCount, CardPreviewStyle.None);
            foreach (CardModel card in chosen)
            {
                if (card.Affliction is ThingsAflame)
                {
                    _ignitedCards.Add(card);
                    NAflameCardOverlay.RefreshUrgency(card, ThingsAflame.GetUrgency(ThingsArsonist.EmberTickCount));
                }
            }
        }

        PruneTrackedAflameCards();
        _active = HasTrackedAflameInCycle();

        if (!_active && !_pending)
        {
            _ignitedCards.Clear();
            UpdateDynamicVars();
            SyncWarningPulse();
            InvokeDisplayAmountChanged();
            if (Owner.Powers.Contains(this))
            {
                await PowerCmd.Remove(this);
            }
            return;
        }

        UpdateDynamicVars();
        SyncWarningPulse();
        InvokeDisplayAmountChanged();
        Flash();
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_active || CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return;

        if (GetCardPlayActor(cardPlay) != Owner.Player)
            return;

        CardModel card = cardPlay.Card;
        bool isFirstPlay = cardPlay.PlayIndex == 0;
        bool isLastPlay = cardPlay.PlayIndex >= cardPlay.PlayCount - 1
            || ThingsGreedyTome.HasPendingTransformAfterPlay(card);

        if (isLastPlay && _ignitedCards.Remove(card) && card.Affliction is ThingsAflame)
        {
            NAflameCardOverlay.PlayExtinguish(card);
            CardCmd.ClearAffliction(card);
        }

        PlayerCombatState? pcs = Owner.Player?.PlayerCombatState;
        List<CardModel> toExhaustNow = [];
        if (isFirstPlay)
        {
            PruneTrackedAflameCards();
            if (pcs != null)
            {
                foreach (CardModel burningCard in pcs.Hand.Cards.ToArray())
                {
                    if (ReferenceEquals(burningCard, card) ||
                        !_ignitedCards.Contains(burningCard) ||
                        burningCard.Affliction is not ThingsAflame aflame)
                    {
                        continue;
                    }

                    int next = Math.Max(0, aflame.Amount - 1);
                    if (next > 0)
                    {
                        aflame.Amount = next;
                        NAflameCardOverlay.RefreshUrgency(burningCard, ThingsAflame.GetUrgency(next));
                    }
                    else if (isLastPlay)
                    {
                        toExhaustNow.Add(burningCard);
                    }
                    else
                    {
                        aflame.Amount = 1;
                        NAflameCardOverlay.RefreshUrgency(burningCard, ThingsAflame.GetUrgency(1));
                        if (!_pendingExhaustByPlayed.TryGetValue(card, out HashSet<CardModel>? queued))
                        {
                            queued = [];
                            _pendingExhaustByPlayed[card] = queued;
                        }
                        queued.Add(burningCard);
                    }
                }
            }
        }
        else if (isLastPlay && _pendingExhaustByPlayed.Remove(card, out HashSet<CardModel>? deferred) && pcs != null)
        {
            foreach (CardModel burningCard in pcs.Hand.Cards.ToArray())
            {
                if (deferred.Contains(burningCard) &&
                    _ignitedCards.Contains(burningCard) &&
                    burningCard.Affliction is ThingsAflame)
                {
                    toExhaustNow.Add(burningCard);
                }
            }
        }

        if (isLastPlay)
        {
            _pendingExhaustByPlayed.Remove(card);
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
                _ignitedCards.Remove(burningCard);
                if (CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
                    break;
                if (burningCard.Pile?.Type != PileType.Hand || burningCard.Affliction is not ThingsAflame)
                    continue;

                NAflameCardOverlay.PlayBurnUp(burningCard);
                CardCmd.ClearAffliction(burningCard);
                await CardCmd.Exhaust(choiceContext, burningCard);
            }
        }

        if (isLastPlay)
        {
            PruneTrackedAflameCards();
            _active = HasTrackedAflameInCycle();
            if (!_active && !_pending)
            {
                _pendingExhaustByPlayed.Clear();
                SyncWarningPulse();
                if (Owner.Powers.Contains(this))
                {
                    await PowerCmd.Remove(this);
                }
                return;
            }
        }

        if (IsMutable && Owner.Powers.Contains(this))
        {
            UpdateDynamicVars();
            SyncWarningPulse();
            InvokeDisplayAmountChanged();
        }
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Owner != Owner.Player)
            return;

        if (_ignitedCards.Contains(card))
        {
            if (card.Pile?.Type == PileType.Hand && card.Affliction is ThingsAflame aflame)
            {
                NAflameCardOverlay.RefreshUrgency(card, ThingsAflame.GetUrgency(aflame.Amount));
            }
            else if (!ThingsAflame.IsInCombatCycle(card))
            {
                _ignitedCards.Remove(card);
                if (card.Affliction is ThingsAflame)
                {
                    CardCmd.ClearAffliction(card);
                }
            }
        }

        if (_active && !CombatManager.Instance.IsOverOrEnding && !Owner.IsDead)
        {
            PruneTrackedAflameCards();
            _active = HasTrackedAflameInCycle();
            if (!_active && !_pending)
            {
                _pendingExhaustByPlayed.Clear();
                _ignitedCards.Clear();
                SyncWarningPulse();
                if (Owner.Powers.Contains(this))
                {
                    await PowerCmd.Remove(this);
                }
                return;
            }
        }

        if (IsMutable && Owner.Powers.Contains(this))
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
            ClearTrackedAflameCards(playExtinguish: false);
            _pending = false;
            _active = false;
            _pendingIgniteCardLimit = 0;
            _pendingExhaustByPlayed.Clear();
            SyncWarningPulse();
            return;
        }

        if (CombatState is not { } combatState)
            return;

        bool combatHeldOpen = combatState.Enemies.Any(e => e.Powers.Any(p => p.ShouldStopCombatFromEnding()));
        bool combatEnding = CombatManager.Instance.IsOverOrEnding ||
            (!combatHeldOpen && !combatState.Enemies.Any(e => e.IsAlive && e != creature));

        if (combatEnding)
        {
            ClearTrackedAflameCards(playExtinguish: false);
            _pending = false;
            _active = false;
            _pendingIgniteCardLimit = 0;
            _pendingExhaustByPlayed.Clear();
            SyncWarningPulse();
            if (Owner.Powers.Contains(this))
            {
                await PowerCmd.Remove(this);
            }
            return;
        }

        if (creature.Monster is ThingsArsonist or ThingsSunTotem &&
            _pending &&
            !combatState.Enemies.Any(e => e.IsAlive && e != creature && e.Monster is ThingsArsonist or ThingsSunTotem))
        {
            _pending = false;
            _pendingIgniteCardLimit = 0;
            PruneTrackedAflameCards();
            _active = HasTrackedAflameInCycle();

            if (!_active)
            {
                _pendingExhaustByPlayed.Clear();
                _ignitedCards.Clear();
                SyncWarningPulse();
                if (Owner.Powers.Contains(this))
                {
                    await PowerCmd.Remove(this);
                }
            }
            else
            {
                UpdateDynamicVars();
                SyncWarningPulse();
                InvokeDisplayAmountChanged();
            }
        }
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        _ = oldOwner;
        ClearTrackedAflameCards(playExtinguish: false);
        _pending = false;
        _active = false;
        _pendingIgniteCardLimit = 0;
        _pendingExhaustByPlayed.Clear();
        if (_isPulsing)
        {
            _isPulsing = false;
            StopPulsing();
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ClearTrackedAflameCards(playExtinguish: false);
        _pending = false;
        _active = false;
        _pendingIgniteCardLimit = 0;
        _pendingExhaustByPlayed.Clear();
        if (_isPulsing)
        {
            _isPulsing = false;
            StopPulsing();
        }
        return Task.CompletedTask;
    }

    private static List<CardModel> PickRandomCards(List<CardModel> pool, int count, Rng rng)
    {
        if (count <= 0 || pool.Count <= count)
            return pool;

        List<CardModel> working = [.. pool];
        List<CardModel> chosen = new(count);
        for (int i = 0; i < count && working.Count > 0; i++)
        {
            int idx = rng.NextInt(working.Count);
            chosen.Add(working[idx]);
            working.RemoveAt(idx);
        }
        return chosen;
    }

    private void PruneTrackedAflameCards()
    {
        _ignitedCards.RemoveWhere(static c =>
            !ThingsAflame.IsInCombatCycle(c) ||
            c.Affliction is not ThingsAflame);
    }

    private bool HasTrackedAflameInCycle() =>
        _ignitedCards.Any(static c =>
            ThingsAflame.IsInCombatCycle(c) &&
            c.Affliction is ThingsAflame);

    private bool HasUrgentTrackedAflameInHand() =>
        _ignitedCards.Any(static c =>
            c.Pile?.Type == PileType.Hand &&
            c.Affliction is ThingsAflame { Amount: <= 1 });

    private bool TryGetMinTrackedAmountInHand(out int minAmount)
    {
        int min = int.MaxValue;
        foreach (CardModel card in _ignitedCards)
        {
            if (card.Pile?.Type == PileType.Hand && card.Affliction is ThingsAflame aflame && aflame.Amount < min)
            {
                min = aflame.Amount;
            }
        }
        if (min == int.MaxValue)
        {
            minAmount = 0;
            return false;
        }
        minAmount = Math.Max(0, min);
        return true;
    }

    private bool TryGetMinTrackedAmountInCycle(out int minAmount)
    {
        int min = int.MaxValue;
        foreach (CardModel card in _ignitedCards)
        {
            if (ThingsAflame.IsInCombatCycle(card) && card.Affliction is ThingsAflame aflame && aflame.Amount < min)
            {
                min = aflame.Amount;
            }
        }
        if (min == int.MaxValue)
        {
            minAmount = 0;
            return false;
        }
        minAmount = Math.Max(0, min);
        return true;
    }

    private void ClearTrackedAflameCards(bool playExtinguish)
    {
        foreach (CardModel card in _ignitedCards.ToArray())
        {
            if (card.Affliction is not ThingsAflame)
                continue;

            if (playExtinguish && card.Pile?.Type == PileType.Hand)
            {
                NAflameCardOverlay.PlayExtinguish(card);
            }

            CardCmd.ClearAffliction(card);
        }
        _ignitedCards.Clear();
    }

    private void SyncWarningPulse()
    {
        bool shouldPulse = IsMutable && _active && Owner.IsAlive && HasUrgentTrackedAflameInHand();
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

        if (_ignitedCards.Count > 0)
        {
            foreach (CardModel card in _ignitedCards)
            {
                if (card.Pile?.Type == PileType.Hand && card.Affliction is ThingsAflame aflame)
                {
                    float urgency = _active ? ThingsAflame.GetUrgency(aflame.Amount) : 0.0f;
                    NAflameCardOverlay.RefreshUrgency(card, urgency);
                }
            }
        }
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        DynamicVars["Amount"].BaseValue = TicksRemaining;
        DynamicVars["Ticks"].BaseValue = ThingsArsonist.EmberTickCount;
        DynamicVars["CardLimit"].BaseValue = _pendingIgniteCardLimit;
    }
}
