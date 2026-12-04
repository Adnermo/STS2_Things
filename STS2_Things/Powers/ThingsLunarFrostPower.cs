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
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 【寒月冰封】 (Lunar Permafrost) — Skill-card hand freeze controller applied by “日与月” ("Sun and Moon")'s 【寒月霜寂】.
/// Uses <see cref="PowerType.None"/> so Artifact never blocks or wastes charges.
/// At the player's next turn start after drawing (<see cref="AfterPlayerTurnStartLate"/>), freezes ALL Skill cards
/// (<see cref="CardType.Skill"/>) in Hand with native <see cref="ThingsFrozen"/> (requiring 2 other card plays to shatter,
/// retaining across turns via <see cref="BeforeFlush"/>).
/// Anti-softlock guarantee: if EVERY playable card in Hand is a Skill, deterministically leaves 1 Skill unfrozen so
/// the player can always play cards to crack and shatter the ice!
/// </summary>
public sealed class ThingsLunarFrostPower : ThingsPowerModel
{
    public const int DefaultThawPlays = 2;

    private bool _pending = true;
    private bool _active;
    private int _pendingThawPlays = DefaultThawPlays;
    private HashSet<CardModel> _frozenCards = [];
    private bool _isPulsing;

    public override PowerType Type => PowerType.None;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldScaleInMultiplayer => false;

    public bool Pending => _pending;
    public bool Active => _active;
    public int PendingThawPlays => _pendingThawPlays;

    public int MaxFrozenRemaining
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
        MaxFrozenRemaining > 0 ? StsColors.blue : _normalAmountLabelColor;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Amount", DefaultThawPlays),
        new IntVar("ThawPlays", DefaultThawPlays),
        new IntVar("FrozenCount", 0),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsFrozen>()
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Retain))
            .DistinctBy(static tip => tip.Id);

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
                UpdateDynamicVars();
            if (!IsMutable || (_pending && CountFrozenCardsInHand() == 0))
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

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _frozenCards = [.. _frozenCards];
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _pending = true;
        _active = false;
        _pendingThawPlays = DefaultThawPlays;
        _frozenCards = [];
        _isPulsing = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _pending = true;
        _active = false;
        _pendingThawPlays = Math.Max(1, Amount > 0 ? Amount : DefaultThawPlays);
        _frozenCards.Clear();
        UpdateDynamicVars();
        SyncPulse();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public void QueueSkillFreeze(int thawPlays = DefaultThawPlays)
    {
        AssertMutable();
        int normalized = Math.Max(1, thawPlays);
        _pending = true;
        _pendingThawPlays = Math.Max(_pendingThawPlays, normalized);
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

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || !_pending || CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return;

        int thawPlays = Math.Max(1, _pendingThawPlays);
        _pending = false;
        _active = true;

        AfflictionModel frozenModel = ModelDb.Affliction<ThingsFrozen>();
        IReadOnlyList<CardModel> hand = player.PlayerCombatState?.Hand.Cards ?? [];

        List<CardModel> skillCandidates = hand
            .Where(card => card.Type == CardType.Skill && frozenModel.CanAfflict(card))
            .ToList();

        // Anti-softlock safeguard: if the player has ZERO non-Skill playable cards in Hand (every card is a Skill or unplayable),
        // deterministically leave 1 Skill unfrozen so the player can ALWAYS play cards to crack & thaw the rest!
        bool hasAnyNonSkillPlayable = hand.Any(card =>
            card.Type != CardType.Skill &&
            card.Type is not (CardType.Curse or CardType.Status) &&
            !card.Keywords.Contains(CardKeyword.Unplayable) &&
            card.Affliction is not ThingsFrozen);

        List<CardModel> toFreeze = [.. skillCandidates];
        if (!hasAnyNonSkillPlayable && toFreeze.Count > 0)
        {
            int sparedIdx = player.RunState.Rng.CombatCardSelection.NextInt(toFreeze.Count);
            toFreeze.RemoveAt(sparedIdx);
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

        if (CountFrozenCardsInHand() == 0)
        {
            _active = false;
            SyncPulse();
            if (Owner.Powers.Contains(this))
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
        if (card.Owner.Creature == Owner && card.Affliction is ThingsFrozen { Amount: > 0 })
            return false;
        return true;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_pending || !_active || CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return;

        if (GetCardPlayActor(cardPlay) != Owner.Player || cardPlay.PlayIndex != 0)
            return;

        // Avoid double-decrement if Moon Totem's ThingsFrostBindPower is also active on the same player.
        if (Owner.HasPower<ThingsFrostBindPower>())
            return;

        PlayerCombatState? pcs = Owner.Player?.PlayerCombatState;
        CardModel[] frozenCards = pcs?.Hand.Cards
            .Where(c => !ReferenceEquals(c, cardPlay.Card) && c.Affliction is ThingsFrozen)
            .ToArray() ?? [];

        if (frozenCards.Length == 0)
        {
            if (!_pending && _active)
            {
                _active = false;
                SyncPulse();
                if (Owner.Powers.Contains(this))
                    await PowerCmd.Remove(this);
            }
            return;
        }

        bool anyShattered = false;
        foreach (CardModel frozenCard in frozenCards)
        {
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
                NFrozenCardOverlay.PlayShatter(frozenCard);
                CardCmd.ClearAffliction(frozenCard);
            }
        }

        if (anyShattered && TestMode.IsOff && CombatState.IsLiveCombat())
            SfxCmd.Play(ThingsMoonTotem.ShatterSfx);

        UpdateDynamicVars();
        SyncPulse();
        InvokeDisplayAmountChanged();

        if (!_pending && CountFrozenCardsInHand() == 0)
        {
            _active = false;
            SyncPulse();
            if (Owner.Powers.Contains(this))
                await PowerCmd.Remove(this);
        }
    }

    public override Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return Task.CompletedTask;

        PlayerCombatState? pcs = player.PlayerCombatState;
        if (pcs == null)
            return Task.CompletedTask;

        foreach (CardModel card in pcs.Hand.Cards)
        {
            if (card.Affliction is ThingsFrozen)
                card.GiveSingleTurnRetain();
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Owner != Owner.Player)
            return;

        if (card.Affliction is ThingsFrozen && card.Pile?.Type is not (PileType.Hand or PileType.Play) && _frozenCards.Remove(card))
            CardCmd.ClearAffliction(card);

        if (!_pending && _active && !CombatManager.Instance.IsOverOrEnding && !Owner.IsDead && CountFrozenCardsInHand() == 0)
        {
            _active = false;
            SyncPulse();
            if (Owner.Powers.Contains(this))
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
            SyncPulse();
            return;
        }

        if (CombatState is not { } combatState)
            return;

        bool combatHeldOpen = combatState.Enemies.Any(e => e.Powers.Any(p => p.ShouldStopCombatFromEnding()));
        bool combatEnding = CombatManager.Instance.IsOverOrEnding ||
            (!combatHeldOpen && !combatState.Enemies.Any(e => e.IsAlive && e != creature));

        if (combatEnding || (creature.Monster is ThingsMoonCelestial && !combatState.Enemies.Any(e => e.IsAlive && e != creature && e.Monster is ThingsMoonCelestial)))
        {
            ClearAllFrozenCards(playShatter: !combatEnding);
            _pending = false;
            _active = false;
            SyncPulse();
            if (Owner.Powers.Contains(this))
                await PowerCmd.Remove(this);
        }
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        ClearAllFrozenCards(oldOwner, playShatter: false);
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

    private int CountFrozenCardsInHand()
    {
        if (!IsMutable)
            return 0;
        PlayerCombatState? pcs = Owner.Player?.PlayerCombatState;
        if (pcs == null)
            return 0;
        int count = 0;
        foreach (CardModel card in pcs.Hand.Cards)
        {
            if (card.Affliction is ThingsFrozen)
                count++;
        }
        return count;
    }

    private void ClearAllFrozenCards(bool playShatter) => ClearAllFrozenCards(Owner, playShatter);

    private void ClearAllFrozenCards(Creature? owner, bool playShatter)
    {
        if (_frozenCards.Count == 0)
            return;

        foreach (CardModel card in _frozenCards.ToArray())
        {
            if (card.Affliction is not ThingsFrozen)
                continue;
            if (playShatter && card.Pile?.Type == PileType.Hand)
                NFrozenCardOverlay.PlayShatter(card);
            CardCmd.ClearAffliction(card);
        }

        _frozenCards.Clear();
    }

    private void SyncPulse()
    {
        bool shouldPulse = MaxFrozenRemaining > 0 && Owner.IsAlive;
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
        DynamicVars["FrozenCount"].BaseValue = CountFrozenCardsInHand();
    }
}
