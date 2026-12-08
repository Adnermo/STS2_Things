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
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 【月霜】 (Lunar Frost) — Hand freeze controller applied by “日与月” ("Sun and Moon")'s 【寒月霜寂】.
/// Uses <see cref="PowerType.None"/> so Artifact never blocks or wastes charges.
/// At the player's next turn start after drawing (<see cref="AfterPlayerTurnStartLate"/>), randomly afflicts cards
/// of any type in Hand with native <see cref="ThingsFrozen"/> (requiring 2 other card plays in Hand to shatter)
/// until at most <c>min(max(0, hand.Count - 3), 2)</c> cards in Hand are Frozen, without resetting existing Frozen counts.
/// Frozen counts persist across turns and Draw/Discard piles without forcing Retain, and only decrement while in Hand.
/// Anti-softlock guarantee: always leaves at least 1 likely-playable card unfrozen in Hand whenever one exists.
/// </summary>
public sealed class ThingsLunarFrostPower : ThingsPowerModel
{
    public const int DefaultThawPlays = 2;
    public const int HandReserveCount = 3;
    public const int MaxAfflictedCardsInHand = 2;

    private bool _pending = true;
    private bool _active;
    private int _pendingThawPlays = DefaultThawPlays;
    private HashSet<CardModel> _frozenCards = [];
    private Dictionary<CardModel, CardModel> _justFrozenBySourceCard = [];
    private Dictionary<CardModel, CardPlay> _justFrozenByPlay = [];
    private CardPlay? _lastProcessedFirstPlay;
    private bool _isPulsing;

    public override PowerType Type => PowerType.None;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldScaleInMultiplayer => false;

    public bool Pending => _pending;
    public bool Active => _active;
    public int PendingThawPlays => _pendingThawPlays;

    private int MaxFrozenRemainingInHand
    {
        get
        {
            if (!IsMutable)
                return 0;
            PlayerCombatState? pcs = Owner.Player?.PlayerCombatState;
            if (pcs == null)
                return 0;
            int max = 0;
            foreach (CardModel card in pcs.Hand.Cards)
            {
                if (card.Affliction is ThingsFrozen frozen && frozen.Amount > max)
                    max = frozen.Amount;
            }
            return max;
        }
    }

    public int MaxFrozenRemainingInCycle
    {
        get
        {
            if (!IsMutable)
                return 0;
            PlayerCombatState? pcs = Owner.Player?.PlayerCombatState;
            if (pcs == null)
                return 0;
            int max = 0;
            foreach (CardModel card in pcs.AllCards)
            {
                if (ThingsFrozen.IsInCombatCycle(card) && card.Affliction is ThingsFrozen frozen && frozen.Amount > max)
                    max = frozen.Amount;
            }
            return max;
        }
    }

    public int MaxFrozenRemaining
    {
        get
        {
            int inHand = MaxFrozenRemainingInHand;
            return inHand > 0 ? inHand : MaxFrozenRemainingInCycle;
        }
    }

    public override int DisplayAmount
    {
        get
        {
            if (!IsMutable)
                return DefaultThawPlays;
            int maxFrozen = MaxFrozenRemaining;
            if (maxFrozen > 0)
                return maxFrozen;
            return _pending ? Math.Max(1, _pendingThawPlays) : 0;
        }
    }

    public override Color AmountLabelColor =>
        MaxFrozenRemainingInHand > 0 ? StsColors.blue : _normalAmountLabelColor;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Amount", DefaultThawPlays),
        new IntVar("ThawPlays", DefaultThawPlays),
        new IntVar("FrozenCount", 0),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsFrozen>(DefaultThawPlays)
            .DistinctBy(static tip => tip.Id);

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (!IsMutable)
                return base.SmartDescriptionLocKey;

            UpdateDynamicVars();
            bool hasFrozen = CountFrozenCardsInCycle() > 0;
            if (_pending && hasFrozen)
                return "THINGS_LUNAR_FROST_POWER.activePendingDescription";
            if (_pending)
                return base.SmartDescriptionLocKey;
            return "THINGS_LUNAR_FROST_POWER.activeDescription";
        }
    }

    public static async Task ApplyOrQueueAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature applier,
        int thawPlays = DefaultThawPlays)
    {
        int normalizedThaw = Math.Max(1, thawPlays);
        if (target.GetPower<ThingsLunarFrostPower>() is { } existing)
        {
            existing.QueueSkillFreeze(normalizedThaw);
            return;
        }

        await PowerCmd.Apply<ThingsLunarFrostPower>(choiceContext, target, normalizedThaw, applier, null);
        if (target.GetPower<ThingsLunarFrostPower>() is { } applied)
            applied.ConfigurePending(normalizedThaw);
    }

    public static async Task<bool> FreezeCardNowAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        CardModel card,
        CardModel? sourceCard = null,
        int thawPlays = DefaultThawPlays,
        CardPlay? sourceCardPlay = null)
    {
        if (!target.IsAlive || CombatManager.Instance.IsOverOrEnding || card.Pile?.Type != PileType.Hand)
            return false;

        AfflictionModel frozenModel = ModelDb.Affliction<ThingsFrozen>();
        if (card.Affliction is ThingsFrozen || !frozenModel.CanAfflict(card))
            return false;

        int normalizedThaw = Math.Max(1, thawPlays);
        await CardCmd.AfflictAndPreview<ThingsFrozen>([card], normalizedThaw, CardPreviewStyle.None);
        if (card.Affliction is not ThingsFrozen)
            return false;

        if (target.GetPower<ThingsLunarFrostPower>() is { } existing)
        {
            existing.AdoptImmediateFrozenCard(card, sourceCard, sourceCardPlay);
        }
        else
        {
            await PowerCmd.Apply<ThingsLunarFrostPower>(choiceContext, target, normalizedThaw, target, sourceCard);
            if (target.GetPower<ThingsLunarFrostPower>() is { } applied)
                applied.ConfigureImmediateActive(card, sourceCard, normalizedThaw, sourceCardPlay);
        }

        NFrozenCardOverlay.RefreshBadge(card);
        if (TestMode.IsOff && target.CombatState?.IsLiveCombat() == true)
            SfxCmd.Play("event:/sfx/characters/defect/defect_frost_channel");

        return true;
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _frozenCards = [.. _frozenCards];
        _justFrozenBySourceCard = new Dictionary<CardModel, CardModel>(_justFrozenBySourceCard);
        _justFrozenByPlay = new Dictionary<CardModel, CardPlay>(_justFrozenByPlay);
        _lastProcessedFirstPlay = null;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _pending = true;
        _active = false;
        _pendingThawPlays = DefaultThawPlays;
        _frozenCards = [];
        _justFrozenBySourceCard = [];
        _justFrozenByPlay = [];
        _lastProcessedFirstPlay = null;
        _isPulsing = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _pending = true;
        _active = false;
        _pendingThawPlays = Math.Max(1, Amount > 0 ? Amount : DefaultThawPlays);
        _frozenCards.Clear();
        _justFrozenBySourceCard.Clear();
        _justFrozenByPlay.Clear();
        _lastProcessedFirstPlay = null;
        UpdateDynamicVars();
        SyncPulse();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public void QueueSkillFreeze(int thawPlays = DefaultThawPlays)
    {
        AssertMutable();
        int normalized = Math.Max(1, thawPlays);
        _pendingThawPlays = _pending ? Math.Max(_pendingThawPlays, normalized) : normalized;
        _pending = true;
        PruneFrozenCards();
        if (Amount != _pendingThawPlays)
            SetAmount(_pendingThawPlays, silent: true);
        UpdateDynamicVars();
        SyncPulse();
        InvokeDisplayAmountChanged();
        Flash();
    }

    private void ConfigurePending(int thawPlays)
    {
        AssertMutable();
        _pending = true;
        _pendingThawPlays = Math.Max(1, thawPlays);
        if (Amount != _pendingThawPlays)
            SetAmount(_pendingThawPlays, silent: true);
        UpdateDynamicVars();
        SyncPulse();
        InvokeDisplayAmountChanged();
    }

    private void ConfigureImmediateActive(CardModel card, CardModel? sourceCard, int thawPlays, CardPlay? sourceCardPlay)
    {
        AssertMutable();
        _pending = false;
        _active = true;
        _pendingThawPlays = Math.Max(1, thawPlays);
        _frozenCards.Add(card);
        RegisterJustFrozen(card, sourceCard, sourceCardPlay);
        UpdateDynamicVars();
        SyncPulse();
        InvokeDisplayAmountChanged();
    }

    private void AdoptImmediateFrozenCard(CardModel card, CardModel? sourceCard, CardPlay? sourceCardPlay)
    {
        AssertMutable();
        // Preserve any existing _pending next-turn freeze while immediately tracking this frozen card!
        _active = true;
        _frozenCards.Add(card);
        RegisterJustFrozen(card, sourceCard, sourceCardPlay);
        UpdateDynamicVars();
        SyncPulse();
        InvokeDisplayAmountChanged();
        Flash();
    }

    private void RegisterJustFrozen(CardModel card, CardModel? sourceCard, CardPlay? sourceCardPlay)
    {
        if (sourceCardPlay != null)
        {
            // Key by CardPlay reference equality so freshly frozen cards never decrement from their
            // own triggering play even under reversed hook order, and never leave stale CardModel
            // collisions across shuffles or same-turn redraws. Skip recording when this power has
            // already processed PlayIndex == 0 for sourceCardPlay.
            if (!ReferenceEquals(_lastProcessedFirstPlay, sourceCardPlay))
                _justFrozenByPlay[card] = sourceCardPlay;
            return;
        }

        if (sourceCard != null)
            _justFrozenBySourceCard[card] = sourceCard;
    }

    internal bool IsTrackedFrozenCard(CardModel card) => _frozenCards.Contains(card);

    internal bool ConsumeJustFrozenBySource(CardModel card, CardModel sourceCard)
    {
        if (_justFrozenBySourceCard.TryGetValue(card, out CardModel? registeredSource) &&
            ReferenceEquals(registeredSource, sourceCard))
        {
            _justFrozenBySourceCard.Remove(card);
            return true;
        }
        return false;
    }

    internal void ClearJustFrozenBySource(CardModel sourceCard)
    {
        if (_justFrozenBySourceCard.Count == 0)
            return;
        foreach (KeyValuePair<CardModel, CardModel> entry in _justFrozenBySourceCard.ToArray())
        {
            if (ReferenceEquals(entry.Value, sourceCard))
                _justFrozenBySourceCard.Remove(entry.Key);
        }
    }

    private void ClearJustFrozenByPlay(CardPlay cardPlay)
    {
        if (_justFrozenByPlay.Count == 0)
            return;
        foreach (KeyValuePair<CardModel, CardPlay> entry in _justFrozenByPlay.ToArray())
        {
            if (ReferenceEquals(entry.Value, cardPlay))
                _justFrozenByPlay.Remove(entry.Key);
        }
    }

    private static bool IsLikelyPlayable(CardModel card) =>
        card.Type is not (CardType.Curse or CardType.Status) &&
        !card.Keywords.Contains(CardKeyword.Unplayable);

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

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || !_pending || CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return;

        int thawPlays = Math.Max(1, _pendingThawPlays);
        _pending = false;
        _active = true;
        PruneFrozenCards();

        AfflictionModel frozenModel = ModelDb.Affliction<ThingsFrozen>();
        IReadOnlyList<CardModel> hand = player.PlayerCombatState?.Hand.Cards ?? [];

        int targetTotal = Math.Min(Math.Max(0, hand.Count - HandReserveCount), MaxAfflictedCardsInHand);
        int alreadyFrozen = hand.Count(static c => c.Affliction is ThingsFrozen);
        int need = Math.Max(0, targetTotal - alreadyFrozen);

        List<CardModel> candidates = hand
            .Where(card => card.Affliction == null && frozenModel.CanAfflict(card))
            .ToList();

        Rng rng = player.RunState.Rng.CombatCardSelection;
        List<CardModel> toFreeze = SampleDistinct(candidates, need, rng);

        // Anti-softlock safeguard: if sampling would leave ZERO likely-playable cards unfrozen in Hand,
        // spare 1 deterministically chosen likely-playable card and swap in an unpicked non-playable candidate if available.
        if (toFreeze.Count > 0)
        {
            bool hasRemainingPlayable = hand.Any(card =>
                card.Affliction is not ThingsFrozen &&
                !toFreeze.Any(picked => ReferenceEquals(picked, card)) &&
                IsLikelyPlayable(card));

            if (!hasRemainingPlayable)
            {
                List<CardModel> playableInToFreeze = toFreeze.Where(IsLikelyPlayable).ToList();
                if (playableInToFreeze.Count > 0)
                {
                    CardModel spared = playableInToFreeze[rng.NextInt(playableInToFreeze.Count)];
                    toFreeze.Remove(spared);

                    List<CardModel> unpickedNonPlayable = candidates
                        .Where(card =>
                            !ReferenceEquals(card, spared) &&
                            !toFreeze.Any(picked => ReferenceEquals(picked, card)) &&
                            !IsLikelyPlayable(card))
                        .ToList();
                    if (unpickedNonPlayable.Count > 0)
                    {
                        CardModel replacement = unpickedNonPlayable[rng.NextInt(unpickedNonPlayable.Count)];
                        toFreeze.Add(replacement);
                    }
                }
            }
        }

        if (toFreeze.Count > 0)
        {
            await CardCmd.AfflictAndPreview<ThingsFrozen>(toFreeze, thawPlays, CardPreviewStyle.None);
            var frozenNow = new List<CardModel>(toFreeze.Count);
            foreach (CardModel card in toFreeze)
            {
                if (card.Affliction is ThingsFrozen)
                {
                    _frozenCards.Add(card);
                    frozenNow.Add(card);
                    NFrozenCardOverlay.RefreshBadge(card);
                }
            }
            if (TestMode.IsOff && CombatState.IsLiveCombat())
            {
                if (frozenNow.Count > 0)
                    NSunAndMoonCelestialVfx.SpawnFrostWindToCards(frozenNow);
                SfxCmd.Play("event:/sfx/characters/defect/defect_frost_channel");
            }
        }

        if (CountFrozenCardsInCycle() == 0)
        {
            _active = false;
            UpdateDynamicVars();
            SyncPulse();
            InvokeDisplayAmountChanged();
            if (!_pending && Owner.Powers.Contains(this))
                await PowerCmd.Remove(this);
            return;
        }

        UpdateDynamicVars();
        SyncPulse();
        InvokeDisplayAmountChanged();
        Flash();
    }

    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType)
    {
        if (card.Owner.Creature == Owner &&
            card.Affliction is ThingsFrozen { Amount: > 0 } &&
            !ThingsFrozen.IsPlayOrderLockoutCard(card))
        {
            return false;
        }
        return true;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        _justFrozenByPlay.Clear();
        _lastProcessedFirstPlay = null;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return;

        if (GetCardPlayActor(cardPlay) != Owner.Player)
            return;

        if (cardPlay.PlayIndex == 0)
            _lastProcessedFirstPlay = cardPlay;

        if (!_active)
            return;

        bool isLastPlay = cardPlay.PlayIndex >= cardPlay.PlayCount - 1 ||
            ThingsGreedyTome.HasPendingTransformAfterPlay(cardPlay.Card);

        if (cardPlay.PlayIndex != 0)
        {
            if (isLastPlay)
            {
                ClearJustFrozenBySource(cardPlay.Card);
                ClearJustFrozenByPlay(cardPlay);
            }
            return;
        }

        // Avoid double-decrement if Moon Totem's ThingsFrostBindPower is actively running on the same player.
        // Leave _justFrozenBySourceCard intact on PlayIndex == 0 so ThingsFrostBindPower.AfterCardPlayed can
        // skip cards newly frozen by this play regardless of hook order (it clears them afterward).
        if (Owner.GetPower<ThingsFrostBindPower>() is { Active: true })
            return;

        PlayerCombatState? pcs = Owner.Player?.PlayerCombatState;
        CardModel[] frozenCards = pcs?.Hand.Cards
            .Where(c => !ReferenceEquals(c, cardPlay.Card) && c.Affliction is ThingsFrozen)
            .ToArray() ?? [];

        if (frozenCards.Length == 0)
        {
            if (isLastPlay)
            {
                ClearJustFrozenBySource(cardPlay.Card);
                ClearJustFrozenByPlay(cardPlay);
            }
            PruneFrozenCards();
            if (CountFrozenCardsInCycle() == 0)
            {
                _active = false;
                UpdateDynamicVars();
                SyncPulse();
                InvokeDisplayAmountChanged();
                if (!_pending && Owner.Powers.Contains(this))
                    await PowerCmd.Remove(this);
            }
            else
            {
                UpdateDynamicVars();
                SyncPulse();
                InvokeDisplayAmountChanged();
            }
            return;
        }

        bool anyShattered = false;
        foreach (CardModel frozenCard in frozenCards)
        {
            if (_justFrozenByPlay.TryGetValue(frozenCard, out CardPlay? sourcePlay))
            {
                _justFrozenByPlay.Remove(frozenCard);
                if (ReferenceEquals(sourcePlay, cardPlay))
                    continue;
            }
            if (_justFrozenBySourceCard.TryGetValue(frozenCard, out CardModel? sourceCard) &&
                ReferenceEquals(sourceCard, cardPlay.Card))
            {
                // The card play that just applied Frozen (e.g. Tidal Drench) must not count toward thawing itself!
                _justFrozenBySourceCard.Remove(frozenCard);
                continue;
            }
            if (frozenCard.Affliction is not ThingsFrozen frozen)
                continue;
            int remaining = frozen.Amount - 1;
            if (remaining > 0)
            {
                frozen.Amount = remaining;
                NFrozenCardOverlay.PlayCrack(frozenCard);
                NFrozenCardOverlay.RefreshBadge(frozenCard);
            }
            else
            {
                anyShattered = true;
                _frozenCards.Remove(frozenCard);
                _justFrozenBySourceCard.Remove(frozenCard);
                _justFrozenByPlay.Remove(frozenCard);
                NFrozenCardOverlay.PlayShatter(frozenCard);
                CardCmd.ClearAffliction(frozenCard);
            }
        }

        if (isLastPlay)
        {
            ClearJustFrozenBySource(cardPlay.Card);
            ClearJustFrozenByPlay(cardPlay);
        }

        if (anyShattered && TestMode.IsOff && CombatState.IsLiveCombat())
            SfxCmd.Play(ThingsMoonTotem.ShatterSfx);

        PruneFrozenCards();
        UpdateDynamicVars();
        SyncPulse();
        InvokeDisplayAmountChanged();

        if (CountFrozenCardsInCycle() == 0)
        {
            _active = false;
            UpdateDynamicVars();
            SyncPulse();
            InvokeDisplayAmountChanged();
            if (!_pending && Owner.Powers.Contains(this))
                await PowerCmd.Remove(this);
        }
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Owner != Owner.Player)
            return;

        if (card.Pile?.Type == PileType.Hand && card.Affliction is ThingsFrozen)
        {
            NFrozenCardOverlay.RefreshBadge(card);
        }
        else if (!ThingsFrozen.IsInCombatCycle(card))
        {
            _justFrozenBySourceCard.Remove(card);
            _justFrozenByPlay.Remove(card);
            if (_frozenCards.Remove(card) && card.Affliction is ThingsFrozen)
                CardCmd.ClearAffliction(card);
        }

        PruneFrozenCards();

        if (_active && !CombatManager.Instance.IsOverOrEnding && !Owner.IsDead && CountFrozenCardsInCycle() == 0)
        {
            _active = false;
            UpdateDynamicVars();
            SyncPulse();
            InvokeDisplayAmountChanged();
            if (!_pending && Owner.Powers.Contains(this))
                await PowerCmd.Remove(this);
        }
        else if (IsMutable)
        {
            UpdateDynamicVars();
            SyncPulse();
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
            ClearAllFrozenCards(playShatter: false);
            _pending = false;
            _active = false;
            _lastProcessedFirstPlay = null;
            SyncPulse();
            return;
        }

        if (CombatState is not { } combatState)
            return;

        bool combatHeldOpen = combatState.Enemies.Any(e => e.Powers.Any(p => p.ShouldStopCombatFromEnding()));
        bool combatEnding = CombatManager.Instance.IsOverOrEnding ||
            (!combatHeldOpen && !combatState.Enemies.Any(e => e.IsAlive && e != creature));

        bool isMoonOrEclipse = creature.Monster is ThingsMoonCelestial or ThingsEclipseCelestial;
        bool hasOtherMoonOrEclipse = combatState.Enemies.Any(e =>
            e.IsAlive && e != creature && e.Monster is ThingsMoonCelestial or ThingsEclipseCelestial);

        if (combatEnding || (isMoonOrEclipse && !hasOtherMoonOrEclipse))
        {
            ClearAllFrozenCards(playShatter: !combatEnding);
            _pending = false;
            _active = false;
            _lastProcessedFirstPlay = null;
            SyncPulse();
            if (Owner.Powers.Contains(this))
                await PowerCmd.Remove(this);
        }
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        ClearAllFrozenCards(playShatter: false);
        _pending = false;
        _active = false;
        _lastProcessedFirstPlay = null;
        ClearPulse();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ClearAllFrozenCards(playShatter: false);
        _pending = false;
        _active = false;
        _lastProcessedFirstPlay = null;
        ClearPulse();
        return Task.CompletedTask;
    }

    private void PruneFrozenCards()
    {
        _frozenCards.RemoveWhere(static c =>
            !ThingsFrozen.IsInCombatCycle(c) || c.Affliction is not ThingsFrozen);
    }

    public int CountFrozenCardsInCycle()
    {
        if (!IsMutable)
            return 0;
        PlayerCombatState? pcs = Owner.Player?.PlayerCombatState;
        if (pcs == null)
            return 0;
        int count = 0;
        foreach (CardModel card in pcs.AllCards)
        {
            if (ThingsFrozen.IsInCombatCycle(card) && card.Affliction is ThingsFrozen)
                count++;
        }
        return count;
    }

    private void ClearAllFrozenCards(bool playShatter)
    {
        if (_frozenCards.Count > 0)
        {
            foreach (CardModel card in _frozenCards.ToArray())
            {
                if (card.Affliction is not ThingsFrozen)
                    continue;
                if (playShatter && card.Pile?.Type == PileType.Hand)
                    NFrozenCardOverlay.PlayShatter(card);
                CardCmd.ClearAffliction(card);
            }
        }

        _frozenCards.Clear();
        _justFrozenBySourceCard.Clear();
        _justFrozenByPlay.Clear();
    }

    private void SyncPulse()
    {
        bool shouldPulse = MaxFrozenRemainingInHand > 0 && Owner.IsAlive;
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
    }

    private void ClearPulse()
    {
        if (_isPulsing)
        {
            _isPulsing = false;
            StopPulsing();
        }
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;
        DynamicVars["Amount"].BaseValue = DisplayAmount;
        DynamicVars["ThawPlays"].BaseValue = _pendingThawPlays;
        DynamicVars["FrozenCount"].BaseValue = CountFrozenCardsInCycle();
    }
}
