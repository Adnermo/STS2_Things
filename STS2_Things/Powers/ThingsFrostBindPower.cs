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
/// Frost-binding hand freeze controller applied by 月之图腾 (Moon Totem): 【霜缚】 (Frostbind).
/// Uses <see cref="PowerType.None"/> so Artifact never blocks or wastes charges.
/// On next turn after drawing, deterministically freezes up to <see cref="PendingFreezeCardLimit"/>
/// non-afflicted cards in Hand with <see cref="ThingsFrozen"/> (requiring <see cref="PendingThawPlays"/>
/// other card plays while in Hand to shatter). Frozen cards persist across turns and Draw/Discard piles
/// without forcing Retain.
/// </summary>
public sealed class ThingsFrostBindPower : ThingsPowerModel
{
    private bool _pending = true;
    private bool _active;
    private int _pendingFreezeCardLimit = ThingsMoonTotem.FreezeCardLimit;
    private int _pendingThawPlays = ThingsMoonTotem.FrozenThawPlays;
    private bool _isPulsing;

    public override PowerType Type => PowerType.None;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => false;

    public bool Pending => _pending;

    public bool Active => _active;

    public int PendingFreezeCardLimit => _pendingFreezeCardLimit;

    public int PendingThawPlays => _pendingThawPlays;

    public int MaxFrozenRemainingInHand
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
                {
                    max = frozen.Amount;
                }
            }
            return max;
        }
    }

    public int MaxFrozenRemaining
    {
        get
        {
            if (!IsMutable)
                return 0;

            int handMax = MaxFrozenRemainingInHand;
            if (handMax > 0)
                return handMax;

            PlayerCombatState? pcs = Owner.Player?.PlayerCombatState;
            if (pcs == null)
                return 0;

            int max = 0;
            foreach (CardModel card in pcs.AllCards)
            {
                if (ThingsFrozen.IsInCombatCycle(card) && card.Affliction is ThingsFrozen frozen && frozen.Amount > max)
                {
                    max = frozen.Amount;
                }
            }
            return max;
        }
    }

    public override int DisplayAmount
    {
        get
        {
            if (!IsMutable)
                return ThingsMoonTotem.FrozenThawPlays;

            int maxFrozen = MaxFrozenRemaining;
            if (maxFrozen > 0)
                return maxFrozen;

            return _pending
                ? Math.Max(1, _pendingThawPlays)
                : 0;
        }
    }

    public override Color AmountLabelColor =>
        MaxFrozenRemainingInHand > 0
            ? StsColors.blue
            : _normalAmountLabelColor;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Amount", ThingsMoonTotem.FrozenThawPlays),
        new IntVar("CardLimit", ThingsMoonTotem.FreezeCardLimit),
        new IntVar("ThawPlays", ThingsMoonTotem.FrozenThawPlays),
        new IntVar("FrozenCount", 0),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsFrozen>(ThingsMoonTotem.FrozenThawPlays)
            .DistinctBy(static tip => tip.Id);

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
            {
                UpdateDynamicVars();
            }

            if (IsMutable && (!_pending || CountFrozenCardsInCycle() > 0))
            {
                return "THINGS_FROST_BIND_POWER.activeDescription";
            }

            return base.SmartDescriptionLocKey;
        }
    }

    public static async Task ApplyOrQueueAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature applier,
        int cardLimit = ThingsMoonTotem.FreezeCardLimit,
        int thawPlays = ThingsMoonTotem.FrozenThawPlays)
    {
        int normalizedLimit = Math.Max(1, cardLimit);
        int normalizedThaw = Math.Max(1, thawPlays);

        if (target.GetPower<ThingsFrostBindPower>() is { } existing)
        {
            existing.QueueFreeze(normalizedLimit, normalizedThaw);
            return;
        }

        await PowerCmd.Apply<ThingsFrostBindPower>(
            choiceContext, target, normalizedThaw, applier, null);
        if (target.GetPower<ThingsFrostBindPower>() is { } applied)
        {
            applied.ConfigurePending(normalizedLimit, normalizedThaw);
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _pending = true;
        _active = false;
        _pendingFreezeCardLimit = ThingsMoonTotem.FreezeCardLimit;
        _pendingThawPlays = ThingsMoonTotem.FrozenThawPlays;
        _isPulsing = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _pending = true;
        _active = false;
        _pendingFreezeCardLimit = ThingsMoonTotem.FreezeCardLimit;
        _pendingThawPlays = Math.Max(1, Amount > 0 ? Amount : ThingsMoonTotem.FrozenThawPlays);
        UpdateDynamicVars();
        SyncPulse();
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
        if (ReferenceEquals(power, this) && amount > 0m && Amount > ThingsMoonTotem.FrozenThawPlays)
        {
            QueueFreeze(ThingsMoonTotem.FreezeCardLimit, ThingsMoonTotem.FrozenThawPlays);
        }
        return Task.CompletedTask;
    }

    public void QueueFreeze(
        int cardLimit = ThingsMoonTotem.FreezeCardLimit,
        int thawPlays = ThingsMoonTotem.FrozenThawPlays)
    {
        AssertMutable();
        int normalizedLimit = Math.Max(1, cardLimit);
        int normalizedThaw = Math.Max(1, thawPlays);

        if (_pending)
        {
            _pendingFreezeCardLimit = Math.Max(_pendingFreezeCardLimit, normalizedLimit);
            _pendingThawPlays = Math.Max(_pendingThawPlays, normalizedThaw);
        }
        else
        {
            _pending = true;
            _pendingFreezeCardLimit = normalizedLimit;
            _pendingThawPlays = normalizedThaw;
        }

        if (Amount != _pendingThawPlays)
        {
            SetAmount(_pendingThawPlays, silent: true);
        }

        UpdateDynamicVars();
        SyncPulse();
        InvokeDisplayAmountChanged();
        Flash();
    }

    private void ConfigurePending(int cardLimit, int thawPlays)
    {
        AssertMutable();
        _pendingFreezeCardLimit = Math.Max(1, cardLimit);
        _pendingThawPlays = Math.Max(1, thawPlays);
        if (Amount != _pendingThawPlays)
        {
            SetAmount(_pendingThawPlays, silent: true);
        }
        UpdateDynamicVars();
        SyncPulse();
        InvokeDisplayAmountChanged();
    }

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || !_pending || CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return;

        int cardLimit = Math.Max(1, _pendingFreezeCardLimit);
        int thawPlays = Math.Max(1, _pendingThawPlays);
        _pending = false;
        _active = true;

        AfflictionModel frozenModel = ModelDb.Affliction<ThingsFrozen>();
        List<CardModel> candidates = player.PlayerCombatState?.Hand.Cards
            .Where(card => frozenModel.CanAfflict(card))
            .ToList() ?? [];

        List<CardModel> chosen = PickRandomCards(
            candidates,
            cardLimit,
            player.RunState.Rng.CombatCardSelection);

        if (chosen.Count > 0)
        {
            await CardCmd.AfflictAndPreview<ThingsFrozen>(chosen, thawPlays, CardPreviewStyle.None);
            foreach (CardModel card in chosen)
            {
                if (card.Affliction is ThingsFrozen)
                {
                    NFrozenCardOverlay.RefreshBadge(card);
                }
            }
        }

        if (CountFrozenCardsInCycle() == 0)
        {
            _active = false;
            UpdateDynamicVars();
            SyncPulse();
            InvokeDisplayAmountChanged();
            if (!_pending && Owner.Powers.Contains(this))
            {
                await PowerCmd.Remove(this);
            }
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

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_active || CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return;

        if (GetCardPlayActor(cardPlay) != Owner.Player || cardPlay.PlayIndex != 0)
            return;

        ThingsLunarFrostPower? lunarFrost = Owner.GetPower<ThingsLunarFrostPower>();
        bool isLastPlay = cardPlay.PlayIndex >= cardPlay.PlayCount - 1 ||
            ThingsGreedyTome.HasPendingTransformAfterPlay(cardPlay.Card);

        PlayerCombatState? pcs = Owner.Player?.PlayerCombatState;
        CardModel[] frozenCards = pcs?.Hand.Cards
            .Where(c => !ReferenceEquals(c, cardPlay.Card) && c.Affliction is ThingsFrozen)
            .ToArray() ?? [];

        if (frozenCards.Length == 0)
        {
            if (isLastPlay)
                lunarFrost?.ClearJustFrozenBySource(cardPlay.Card);
            if (!_pending && CountFrozenCardsInCycle() == 0)
            {
                _active = false;
                SyncPulse();
                if (Owner.Powers.Contains(this))
                {
                    await PowerCmd.Remove(this);
                }
            }
            return;
        }

        bool anyShattered = false;
        foreach (CardModel frozenCard in frozenCards)
        {
            if (lunarFrost?.ConsumeJustFrozenBySource(frozenCard, cardPlay.Card) == true)
                continue;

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
                NFrozenCardOverlay.PlayShatter(frozenCard);
                CardCmd.ClearAffliction(frozenCard);
            }
        }

        if (isLastPlay)
            lunarFrost?.ClearJustFrozenBySource(cardPlay.Card);

        if (anyShattered && TestMode.IsOff && CombatState.IsLiveCombat())
        {
            SfxCmd.Play(ThingsMoonTotem.ShatterSfx);
        }

        UpdateDynamicVars();
        SyncPulse();
        InvokeDisplayAmountChanged();

        if (!_pending && CountFrozenCardsInCycle() == 0)
        {
            _active = false;
            SyncPulse();
            if (Owner.Powers.Contains(this))
            {
                await PowerCmd.Remove(this);
            }
        }
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Owner != Owner.Player)
            return;

        if (card.Affliction is ThingsFrozen)
        {
            if (card.Pile?.Type == PileType.Hand)
            {
                NFrozenCardOverlay.RefreshBadge(card);
            }
            else if (!ThingsFrozen.IsInCombatCycle(card))
            {
                CardCmd.ClearAffliction(card);
            }
        }

        if (!_pending &&
            _active &&
            !CombatManager.Instance.IsOverOrEnding &&
            !Owner.IsDead &&
            CountFrozenCardsInCycle() == 0)
        {
            _active = false;
            SyncPulse();
            if (Owner.Powers.Contains(this))
            {
                await PowerCmd.Remove(this);
            }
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
            SyncPulse();
            return;
        }

        if (CombatState is not { } combatState)
            return;

        bool combatHeldOpen = combatState.Enemies.Any(e => e.Powers.Any(p => p.ShouldStopCombatFromEnding()));
        bool combatEnding = CombatManager.Instance.IsOverOrEnding ||
            (!combatHeldOpen && !combatState.Enemies.Any(e => e.IsAlive && e != creature));

        if (combatEnding)
        {
            ClearAllFrozenCards(playShatter: false);
            _pending = false;
            _active = false;
            SyncPulse();
            if (Owner.Powers.Contains(this))
            {
                await PowerCmd.Remove(this);
            }
            return;
        }

        if (creature.Monster is ThingsMoonTotem &&
            _pending &&
            !combatState.Enemies.Any(e => e.IsAlive && e != creature && e.Monster is ThingsMoonTotem))
        {
            _pending = false;
            if (CountFrozenCardsInCycle() == 0)
            {
                _active = false;
                SyncPulse();
                if (Owner.Powers.Contains(this))
                {
                    await PowerCmd.Remove(this);
                }
            }
            else
            {
                UpdateDynamicVars();
                SyncPulse();
                InvokeDisplayAmountChanged();
            }
        }
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        ClearAllFrozenCards(oldOwner, playShatter: false, preserveLunarFrost: true);
        _pending = false;
        _active = false;
        ClearPulse();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ClearAllFrozenCards(playShatter: false);
        _pending = false;
        _active = false;
        ClearPulse();
        return Task.CompletedTask;
    }

    private int CountFrozenCardsInCycle()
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
        => ClearAllFrozenCards(Owner, playShatter);

    private static void ClearAllFrozenCards(Creature? owner, bool playShatter, bool preserveLunarFrost = false)
    {
        PlayerCombatState? pcs = owner?.Player?.PlayerCombatState;
        if (pcs == null)
            return;

        ThingsLunarFrostPower? activeLunarFrost = preserveLunarFrost
            ? owner?.GetPower<ThingsLunarFrostPower>()
            : null;
        if (activeLunarFrost is not { Active: true })
            activeLunarFrost = null;

        foreach (CardModel card in pcs.AllCards.ToArray())
        {
            if (card.Affliction is not ThingsFrozen)
                continue;
            if (activeLunarFrost != null && activeLunarFrost.IsTrackedFrozenCard(card))
                continue;

            if (playShatter && card.Pile?.Type == PileType.Hand)
            {
                NFrozenCardOverlay.PlayShatter(card);
            }

            CardCmd.ClearAffliction(card);
        }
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
        DynamicVars["CardLimit"].BaseValue = _pendingFreezeCardLimit;
        DynamicVars["ThawPlays"].BaseValue = _pendingThawPlays;
        DynamicVars["FrozenCount"].BaseValue = CountFrozenCardsInCycle();
    }
}
