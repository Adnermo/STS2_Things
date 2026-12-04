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
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 【烈阳灼锋】 (Solar Scorch) — Player-side signature affliction mechanic for “日与月” ("Sun and Moon") — Sun Phase.
/// Exact Sun/Moon mirror of <see cref="ThingsLunarFrostPower"/> (which freezes all Skill cards):
///   - Queued on the player by <see cref="ThingsSunCelestial"/>'s 【灼锋烙日】 (SCORCHING_HALO_MOVE).
///   - At the start of the player's next turn (after draw), ignites ALL <see cref="CardType.Attack"/> cards in Hand
///     with <see cref="ThingsAflame"/> (着火), starting a 3-play ember countdown.
///   - Playing a burning Attack extinguishes it cleanly; after 3 card plays, any still-burning Attack cards in Hand
///     burn up and Exhaust! Burning cards retain across turns with their countdown intact.
///   - Uses <see cref="PowerType.None"/> (matching <see cref="ThingsLunarFrostPower"/> and <see cref="ThingsArsonistEmberPower"/>)
///     so starting Artifact does not trivially invalidate the Boss's signature phase mechanic.
/// </summary>
public sealed class ThingsSolarScorchPower : ThingsPowerModel
{
    public const int DefaultEmberPlays = 3;

    private bool _pending = true;
    private bool _active;
    private int _ticksRemaining = DefaultEmberPlays;
    private HashSet<CardModel> _ignitedCards = [];
    private HashSet<CardModel> _pendingExhaustCards = [];
    private bool _isPulsing;

    public override PowerType Type => PowerType.None;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldScaleInMultiplayer => false;

    public bool Pending => _pending;
    public bool Active => _active;
    public int TicksRemaining => _ticksRemaining;
    public override int DisplayAmount => _ticksRemaining;
    public bool OwnsCard(CardModel card) => _active && !_pending && _ignitedCards.Contains(card);

    public override Color AmountLabelColor =>
        Active && !Pending && TicksRemaining <= 1
            ? _debuffAmountLabelColor
            : _normalAmountLabelColor;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Amount", DefaultEmberPlays),
        new IntVar("Ticks", DefaultEmberPlays),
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
                UpdateDynamicVars();
            if (!IsMutable)
                return base.SmartDescriptionLocKey;

            return _pending
                ? base.SmartDescriptionLocKey
                : "THINGS_SOLAR_SCORCH_POWER.activeDescription";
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
        _ticksRemaining = DefaultEmberPlays;
        _ignitedCards = [];
        _pendingExhaustCards = [];
        _isPulsing = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _pending = true;
        _active = false;
        _ticksRemaining = Math.Max(1, Amount > 0 ? Amount : DefaultEmberPlays);
        _ignitedCards.Clear();
        _pendingExhaustCards.Clear();
        UpdateDynamicVars();
        SyncWarningPulse();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public void QueueScorch(int emberPlays = DefaultEmberPlays)
    {
        AssertMutable();
        int plays = Math.Max(1, emberPlays);
        _pending = true;
        _ticksRemaining = plays;
        _pendingExhaustCards.Clear();
        PruneIgnitedCards(includePlayPile: true);
        if (Amount != plays)
            SetAmount(plays, silent: true);
        UpdateDynamicVars();
        SyncWarningPulse();
        InvokeDisplayAmountChanged();
        Flash();
    }

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || !_pending || CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return;

        _pending = false;
        _active = true;
        _ticksRemaining = Math.Max(1, _ticksRemaining > 0 ? _ticksRemaining : DefaultEmberPlays);
        _pendingExhaustCards.Clear();
        PruneIgnitedCards(includePlayPile: false);
        UpdateDynamicVars();
        SyncWarningPulse();
        InvokeDisplayAmountChanged();

        AfflictionModel aflameModel = ModelDb.Affliction<ThingsAflame>();
        IReadOnlyList<CardModel> handCards = player.PlayerCombatState?.Hand.Cards ?? [];
        List<CardModel> attacks = handCards
            .Where(card => card.Type == CardType.Attack && aflameModel.CanAfflict(card))
            .ToList();

        if (attacks.Count > 0)
        {
            await CardCmd.AfflictAndPreview<ThingsAflame>(attacks, 1, CardPreviewStyle.None);
            foreach (CardModel card in attacks)
            {
                if (card.Affliction is ThingsAflame)
                    _ignitedCards.Add(card);
            }
        }

        // Adopt Attack cards already ignited on draw by ThingsSunscorched/ThingsSolarMark so they share this countdown
        foreach (CardModel card in handCards)
        {
            if (card.Type == CardType.Attack && card.Affliction is ThingsAflame)
                _ignitedCards.Add(card);
        }

        if (!HasAnyOwnedAflameCard(player.PlayerCombatState, includePlayPile: false))
        {
            _active = false;
            _ignitedCards.Clear();
            SyncWarningPulse();
            if (Owner.Powers.Contains(this))
                await PowerCmd.Remove(this);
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
        bool isLastPlay = cardPlay.PlayIndex >= cardPlay.PlayCount - 1 ||
            ThingsGreedyTome.HasPendingTransformAfterPlay(card);

        if (isLastPlay)
        {
            _ignitedCards.Remove(card);
            if (card.Affliction is ThingsAflame)
            {
                NAflameCardOverlay.PlayExtinguish(card);
                CardCmd.ClearAffliction(card);
            }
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
                    shouldExhaustNow = true;
                else
                    _pendingExhaustCards.Add(card);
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

            PlayerCombatState? pcs = Owner.Player?.PlayerCombatState;
            CardModel[] burningCards = pcs?.Hand.Cards
                .Where(c => c.Affliction is ThingsAflame && _ignitedCards.Contains(c))
                .ToArray() ?? [];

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

                    _ignitedCards.Remove(burningCard);
                    if (burningCard.Pile?.Type != PileType.Hand || burningCard.Affliction is not ThingsAflame)
                        continue;

                    NAflameCardOverlay.PlayBurnUp(burningCard);
                    CardCmd.ClearAffliction(burningCard);
                    await CardCmd.Exhaust(choiceContext, burningCard);
                }
            }

            if (Owner.Powers.Contains(this))
                await PowerCmd.Remove(this);
            return;
        }

        if (_ticksRemaining > 0 && isLastPlay)
        {
            if (!HasAnyOwnedAflameCard(Owner.Player?.PlayerCombatState, includePlayPile: false))
            {
                _active = false;
                _ignitedCards.Clear();
                _pendingExhaustCards.Clear();
                SyncWarningPulse();
                if (Owner.Powers.Contains(this))
                    await PowerCmd.Remove(this);
            }
        }
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Owner != Owner.Player)
            return;

        if (card.Pile?.Type is not (PileType.Hand or PileType.Play) && _ignitedCards.Remove(card))
        {
            if (card.Affliction is ThingsAflame)
                CardCmd.ClearAffliction(card);
        }

        if (_active && !_pending && !CombatManager.Instance.IsOverOrEnding && !Owner.IsDead)
        {
            if (!HasAnyOwnedAflameCard(Owner.Player?.PlayerCombatState, includePlayPile: true))
            {
                _active = false;
                _ignitedCards.Clear();
                _pendingExhaustCards.Clear();
                SyncWarningPulse();
                if (Owner.Powers.Contains(this))
                    await PowerCmd.Remove(this);
            }
        }
    }

    public override Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (!_active || player.Creature != Owner || CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return Task.CompletedTask;

        PlayerCombatState? pcs = player.PlayerCombatState;
        if (pcs == null)
            return Task.CompletedTask;

        PruneIgnitedCards(includePlayPile: false);
        foreach (CardModel card in pcs.Hand.Cards)
        {
            if (_ignitedCards.Contains(card) && card.Affliction is ThingsAflame)
                card.GiveSingleTurnRetain();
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
            ClearOwnedAflameCards(playExtinguish: false);
            _pending = false;
            _active = false;
            _pendingExhaustCards.Clear();
            SyncWarningPulse();
            return;
        }

        if (CombatState is not { } combatState)
            return;

        bool combatHeldOpen = combatState.Enemies.Any(e => e.Powers.Any(p => p.ShouldStopCombatFromEnding()));
        bool combatEnding = CombatManager.Instance.IsOverOrEnding ||
            (!combatHeldOpen && !combatState.Enemies.Any(e => e.IsAlive && e != creature));

        if (combatEnding || (creature.Monster is ThingsSunCelestial && !combatState.Enemies.Any(e => e.IsAlive && e != creature && e.Monster is ThingsSunCelestial)))
        {
            ClearOwnedAflameCards(playExtinguish: !combatEnding);
            _pending = false;
            _active = false;
            _pendingExhaustCards.Clear();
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
        _pendingExhaustCards.Clear();
        StopPulseIfNeeded();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ClearOwnedAflameCards(playExtinguish: false);
        _pending = false;
        _active = false;
        _pendingExhaustCards.Clear();
        StopPulseIfNeeded();
        return Task.CompletedTask;
    }

    private void PruneIgnitedCards(bool includePlayPile)
    {
        _ignitedCards.RemoveWhere(c =>
            c.Affliction is not ThingsAflame ||
            (includePlayPile
                ? c.Pile?.Type is not (PileType.Hand or PileType.Play)
                : c.Pile?.Type != PileType.Hand));
    }

    private bool HasAnyOwnedAflameCard(PlayerCombatState? pcs, bool includePlayPile)
    {
        if (pcs == null || _ignitedCards.Count == 0)
            return false;

        PruneIgnitedCards(includePlayPile);
        if (_ignitedCards.Count == 0)
            return false;

        if (pcs.Hand.Cards.Any(c => c.Affliction is ThingsAflame && _ignitedCards.Contains(c)))
            return true;

        return includePlayPile &&
            pcs.PlayPile.Cards.Any(c => c.Affliction is ThingsAflame && _ignitedCards.Contains(c));
    }

    private void ClearOwnedAflameCards(bool playExtinguish)
    {
        if (_ignitedCards.Count == 0)
            return;

        foreach (CardModel card in _ignitedCards.ToArray())
        {
            if (card.Affliction is not ThingsAflame)
                continue;
            if (playExtinguish && card.Pile?.Type == PileType.Hand)
                NAflameCardOverlay.PlayExtinguish(card);
            CardCmd.ClearAffliction(card);
        }

        _ignitedCards.Clear();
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

        if (Owner?.Player?.PlayerCombatState is { } pcs && _ignitedCards.Count > 0)
        {
            float urgency = Active && !Pending
                ? TicksRemaining <= 1 ? 1.0f : (TicksRemaining == 2 ? 0.45f : 0.0f)
                : 0.0f;
            foreach (CardModel card in pcs.Hand.Cards)
            {
                if (_ignitedCards.Contains(card) && card.Affliction is ThingsAflame)
                    NAflameCardOverlay.RefreshUrgency(card, urgency);
            }
        }
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;
        DynamicVars["Amount"].BaseValue = _ticksRemaining;
        DynamicVars["Ticks"].BaseValue = DefaultEmberPlays;
    }
}
