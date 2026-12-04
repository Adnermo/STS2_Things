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
/// Burning cards retain in Hand across turns via <see cref="BeforeFlush"/> with their remaining tick countdown intact.
/// </summary>
public sealed class ThingsArsonistEmberPower : ThingsPowerModel
{
    private bool _pending = true;
    private bool _active;
    private int _ticksRemaining = ThingsArsonist.EmberTickCount;
    private int _pendingIgniteCardLimit;
    private HashSet<CardModel> _ignitedCards = [];
    private HashSet<CardModel> _pendingExhaustCards = [];
    private bool _isPulsing;

    public override PowerType Type => PowerType.None;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => false;

    public bool Pending => _pending;

    public bool Active => _active;

    public int TicksRemaining => _ticksRemaining;

    public int PendingIgniteCardLimit => _pendingIgniteCardLimit;

    public override int DisplayAmount => _ticksRemaining;

    public override Color AmountLabelColor =>
        Active && !Pending && TicksRemaining <= 1
            ? _debuffAmountLabelColor
            : _normalAmountLabelColor;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Amount", ThingsArsonist.EmberTickCount),
        new IntVar("Ticks", ThingsArsonist.EmberTickCount),
        new IntVar("CardLimit", 0),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsAflame>()
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Exhaust))
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Retain))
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

            if (_pending)
            {
                return _pendingIgniteCardLimit > 0
                    ? "THINGS_ARSONIST_EMBER_POWER.pendingLimitedDescription"
                    : base.SmartDescriptionLocKey;
            }

            return "THINGS_ARSONIST_EMBER_POWER.activeDescription";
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
        _pendingExhaustCards = [.. _pendingExhaustCards];
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _pending = true;
        _active = false;
        _ticksRemaining = ThingsArsonist.EmberTickCount;
        _pendingIgniteCardLimit = 0;
        _ignitedCards = [];
        _pendingExhaustCards = [];
        _isPulsing = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _pending = true;
        _active = false;
        _ticksRemaining = ThingsArsonist.EmberTickCount;
        _pendingIgniteCardLimit = 0;
        _ignitedCards.Clear();
        _pendingExhaustCards.Clear();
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

        _ticksRemaining = ThingsArsonist.EmberTickCount;
        _pendingExhaustCards.Clear();
        PruneTrackedAflameCards();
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
        _active = true;
        _ticksRemaining = ThingsArsonist.EmberTickCount;
        _pendingExhaustCards.Clear();
        PruneTrackedAflameCards();
        UpdateDynamicVars();
        SyncWarningPulse();
        InvokeDisplayAmountChanged();

        AfflictionModel aflameModel = ModelDb.Affliction<ThingsAflame>();
        List<CardModel> ignitable = player.PlayerCombatState?.Hand.Cards
            .Where(card => aflameModel.CanAfflict(card))
            .ToList() ?? [];

        List<CardModel> chosen = igniteLimit > 0 && ignitable.Count > igniteLimit
            ? PickRandomCards(ignitable, igniteLimit, player.RunState.Rng.CombatCardSelection)
            : ignitable;

        if (chosen.Count > 0)
        {
            await CardCmd.AfflictAndPreview<ThingsAflame>(chosen, 1, CardPreviewStyle.None);
            foreach (CardModel card in chosen)
            {
                if (card.Affliction is ThingsAflame)
                {
                    _ignitedCards.Add(card);
                }
            }
        }

        if (!HasTrackedAflameInHand())
        {
            _active = false;
            _ignitedCards.Clear();
            SyncWarningPulse();
            if (Owner.Powers.Contains(this))
            {
                await PowerCmd.Remove(this);
            }
            return;
        }

        SyncWarningPulse();
        Flash();
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_active || _pending || CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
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

        bool shouldExhaustNow = false;
        if (isFirstPlay)
        {
            _ticksRemaining = Math.Max(0, _ticksRemaining - 1);
            UpdateDynamicVars();
            SyncWarningPulse();
            InvokeDisplayAmountChanged();

            if (_ticksRemaining <= 0)
            {
                if (isLastPlay)
                {
                    shouldExhaustNow = true;
                }
                else
                {
                    _pendingExhaustCards.Add(card);
                }
            }
        }
        else if (isLastPlay && (_pendingExhaustCards.Remove(card) || _ticksRemaining <= 0))
        {
            shouldExhaustNow = true;
        }

        if (shouldExhaustNow)
        {
            _active = false;
            _pendingExhaustCards.Clear();
            SyncWarningPulse();

            CardModel[] burningCards = _ignitedCards
                .Where(static c => c.Pile?.Type == PileType.Hand && c.Affliction is ThingsAflame)
                .ToArray();
            _ignitedCards.Clear();

            if (burningCards.Length > 0)
            {
                Flash();
                if (TestMode.IsOff && CombatState.IsLiveCombat())
                {
                    SfxCmd.Play(ThingsArsonist.FlamethrowerSfx);
                    NCombatRoom.Instance?.CombatVfxContainer.AddChildSafely(NFireBurstVfx.Create(Owner, 0.75f));
                }

                foreach (CardModel burningCard in burningCards)
                {
                    if (CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
                        break;
                    if (burningCard.Pile?.Type != PileType.Hand || burningCard.Affliction is not ThingsAflame)
                        continue;

                    NAflameCardOverlay.PlayBurnUp(burningCard);
                    CardCmd.ClearAffliction(burningCard);
                    await CardCmd.Exhaust(choiceContext, burningCard);
                }
            }

            if (Owner.Powers.Contains(this))
            {
                await PowerCmd.Remove(this);
            }
            return;
        }

        if (_ticksRemaining > 0 && isLastPlay)
        {
            PruneTrackedAflameCards();
            if (!HasTrackedAflameInHand())
            {
                _active = false;
                _pendingExhaustCards.Clear();
                _ignitedCards.Clear();
                SyncWarningPulse();
                if (Owner.Powers.Contains(this))
                {
                    await PowerCmd.Remove(this);
                }
            }
        }
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Owner != Owner.Player)
            return;

        if (_ignitedCards.Contains(card) &&
            card.Pile?.Type is not (PileType.Hand or PileType.Play))
        {
            _ignitedCards.Remove(card);
            if (card.Affliction is ThingsAflame)
            {
                CardCmd.ClearAffliction(card);
            }
        }

        if (_active && !_pending && !CombatManager.Instance.IsOverOrEnding && !Owner.IsDead)
        {
            PruneTrackedAflameCards();
            if (!HasTrackedAflameInHand() && !HasTrackedAflameInPlay())
            {
                _active = false;
                _pendingExhaustCards.Clear();
                _ignitedCards.Clear();
                SyncWarningPulse();
                if (Owner.Powers.Contains(this))
                {
                    await PowerCmd.Remove(this);
                }
            }
        }
    }

    public override Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (!_active || player.Creature != Owner || CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return Task.CompletedTask;

        foreach (CardModel card in _ignitedCards.ToArray())
        {
            if (card.Owner != player)
                continue;

            if (card.Pile?.Type == PileType.Hand && card.Affliction is ThingsAflame)
            {
                card.GiveSingleTurnRetain();
            }
            else if (card.Pile?.Type is not (PileType.Hand or PileType.Play))
            {
                _ignitedCards.Remove(card);
            }
        }

        return Task.CompletedTask;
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
            _pendingExhaustCards.Clear();
            SyncWarningPulse();
            return;
        }

        if (CombatState is not { } combatState)
            return;

        bool combatEnding = CombatManager.Instance.IsOverOrEnding ||
            !combatState.Enemies.Any(e => e.IsAlive && e != creature);

        if (combatEnding)
        {
            ClearTrackedAflameCards(playExtinguish: false);
            _pending = false;
            _active = false;
            _pendingIgniteCardLimit = 0;
            _pendingExhaustCards.Clear();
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

            if (!_active || !HasTrackedAflameInHand())
            {
                _active = false;
                _pendingExhaustCards.Clear();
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
        _pendingExhaustCards.Clear();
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
        _pendingExhaustCards.Clear();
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
            c.Pile?.Type is not (PileType.Hand or PileType.Play) ||
            c.Affliction is not ThingsAflame);
    }

    private bool HasTrackedAflameInHand() =>
        _ignitedCards.Any(static c => c.Pile?.Type == PileType.Hand && c.Affliction is ThingsAflame);

    private bool HasTrackedAflameInPlay() =>
        _ignitedCards.Any(static c => c.Pile?.Type == PileType.Play && c.Affliction is ThingsAflame);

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
        bool shouldPulse = Active && !Pending && TicksRemaining == 1;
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
            float urgency = Active && !Pending
                ? TicksRemaining <= 1 ? 1.0f : (TicksRemaining == 2 ? 0.45f : 0.0f)
                : 0.0f;
            foreach (CardModel card in _ignitedCards)
            {
                if (card.Pile?.Type == PileType.Hand && card.Affliction is ThingsAflame)
                    NAflameCardOverlay.RefreshUrgency(card, urgency);
            }
        }
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        DynamicVars["Amount"].BaseValue = _ticksRemaining;
        DynamicVars["Ticks"].BaseValue = ThingsArsonist.EmberTickCount;
        DynamicVars["CardLimit"].BaseValue = _pendingIgniteCardLimit;
    }
}
