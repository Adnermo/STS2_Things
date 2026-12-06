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
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 疾驰车速 (Express Velocity) — Innate 0–5 gear speedometer power on <see cref="ThingsBrakeFiend"/> (司闸鬼).
/// - Starts at Gear 1 (0..5 range).
/// - Every <c>3 * livingPlayers</c> cards played during player turns (3 in 1P, 6 in 2P, 9 in 3P, 12 in 4P) raises Gear by +1.
/// - Gear 3–5 (High Speed): all living players draw +1 extra card at turn start (<see cref="ModifyHandDraw"/>),
///   while Brake Fiend's <c>CHAIN_WHIP_MOVE</c> accelerates live from 2 hits to 3 hits.
/// - Gear 5 (Redline): immediately triggers Redline Lurch — flings up to 1 random remaining unplayed card from the
///   triggering player's Hand to Discard, flashes cabin crimson alarm lights, and snaps Brake Fiend's intent LIVE
///   to <c>EMERGENCY_BRAKE_MOVE</c>.
/// - Live Visual Coupling: every gear change sweeps Brake Fiend's physical chest speedometer needle (Spine Track 1)
///   and dynamically adjusts <see cref="NJourneyTrainBackground"/>'s ocean/pole scroll speed &amp; alarm lamps.
/// </summary>
public sealed class ThingsTrainSpeedPower : ThingsPowerModel
{
    private int _gear = ThingsBrakeFiend.InitialGear;
    private int _cardsTowardNextGear;
    private bool _isPulsing;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool AllowNegative => false;

    public override bool ShouldScaleInMultiplayer => false;

    public int CurrentGear => IsMutable ? _gear : ThingsBrakeFiend.InitialGear;

    public int CardsTowardNextGear => IsMutable ? _cardsTowardNextGear : 0;

    public bool IsHighSpeed => CurrentGear >= ThingsBrakeFiend.HighSpeedGearThreshold;

    public bool IsRedline => CurrentGear >= ThingsBrakeFiend.MaxGear;

    public override int DisplayAmount => CurrentGear;

    public override Color AmountLabelColor =>
        IsMutable && IsRedline ? _debuffAmountLabelColor : _normalAmountLabelColor;

    public static int ComputeCardsPerGear(int livingPlayerCount)
        => 3 * Math.Max(1, livingPlayerCount);

    public int GetCardsPerGear()
    {
        int livingPlayers = IsMutable && Owner != null
            ? (CombatState?.Players.Count(p => p.Creature.IsAlive) ?? 1)
            : 1;
        return ComputeCardsPerGear(livingPlayers);
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Gear", ThingsBrakeFiend.InitialGear),
        new IntVar("MaxGear", ThingsBrakeFiend.MaxGear),
        new IntVar("CardsPerGear", ComputeCardsPerGear(1)),
        new IntVar("CardsRemaining", ComputeCardsPerGear(1)),
        new IntVar("BrakeDamage", ThingsBrakeFiend.BaseEmergencyBrakeDamage + ThingsBrakeFiend.InitialGear * ThingsBrakeFiend.BasePerGearBrakeDamage),
        new IntVar("ChainHits", ThingsBrakeFiend.BaseChainWhipHits),
        new IntVar("RedlineDiscard", ThingsBrakeFiend.RedlineInertiaDiscardCount),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        IsMutable && _gear == 0
            ? []
            : [HoverTipFactory.FromPower<VulnerablePower>()];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
            {
                UpdateDynamicVars();
                if (_gear >= ThingsBrakeFiend.MaxGear)
                    return $"{Id.Entry}.redlineDescription";
                if (_gear >= ThingsBrakeFiend.HighSpeedGearThreshold)
                    return $"{Id.Entry}.highSpeedDescription";
                if (_gear == 0)
                    return $"{Id.Entry}.haltedDescription";
            }

            return base.SmartDescriptionLocKey;
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _gear = ThingsBrakeFiend.InitialGear;
        _cardsTowardNextGear = 0;
        _isPulsing = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _gear = Math.Clamp(Amount, 0, ThingsBrakeFiend.MaxGear);
        _cardsTowardNextGear = 0;
        SyncPulseAndVars();
        if (Owner?.Monster is ThingsBrakeFiend fiend)
        {
            fiend.SyncGearVisuals(_gear);
        }
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (_isPulsing)
        {
            _isPulsing = false;
            StopPulsing();
        }

        NJourneyTrainBackground.FindActiveBackground()?.ClearSpeedAndBrakeOverrides();
        return Task.CompletedTask;
    }

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (!IsMutable || Owner == null || Owner.IsDead || !player.Creature.IsAlive)
            return count;

        return _gear >= ThingsBrakeFiend.HighSpeedGearThreshold ? count + 1m : count;
    }

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Player || Owner == null || Owner.IsDead)
            return;

        UpdateDynamicVars();
        if (Owner.Monster is ThingsBrakeFiend fiend)
        {
            fiend.SyncGearVisuals(_gear);
            if (_gear >= ThingsBrakeFiend.MaxGear)
            {
                await fiend.SyncRedlineStanceOnTurnStartAsync();
            }
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatManager.Instance.IsOverOrEnding || Owner == null || Owner.IsDead)
            return;

        if (CombatState == null || CombatState.CurrentSide != CombatSide.Player || !cardPlay.IsFirstInSeries)
            return;

        if (_gear >= ThingsBrakeFiend.MaxGear)
        {
            UpdateDynamicVars();
            return;
        }

        int threshold = GetCardsPerGear();
        _cardsTowardNextGear++;
        if (_cardsTowardNextGear < threshold)
        {
            UpdateDynamicVars();
            return;
        }

        _cardsTowardNextGear = 0;
        await AdjustGearAsync(choiceContext, +1, triggeringPlayer: GetCardPlayActor(cardPlay), playedCard: cardPlay.Card);
    }

    /// <summary>
    /// Advances or lowers train speed within <c>0..5</c>, syncing native counter amount (clamped &gt;= 1 internally so
    /// STS2 never auto-removes this innate power at Gear 0), live Spine chest needle, moving train background,
    /// dynamic intent numbers, and Gear 5 Redline Lurch!
    /// </summary>
    public async Task AdjustGearAsync(
        PlayerChoiceContext choiceContext,
        int delta,
        Player? triggeringPlayer = null,
        CardModel? playedCard = null)
    {
        AssertMutable();
        if (Owner == null || Owner.IsDead || CombatManager.Instance.IsOverOrEnding)
            return;

        int oldGear = _gear;
        int nextGear = Math.Clamp(_gear + delta, 0, ThingsBrakeFiend.MaxGear);
        if (nextGear == oldGear)
        {
            UpdateDynamicVars();
            return;
        }

        _gear = nextGear;
        if (_gear == 0 || _gear >= ThingsBrakeFiend.MaxGear)
            _cardsTowardNextGear = 0;

        await SyncInternalAmountAsync(choiceContext);
        SyncPulseAndVars();
        Flash();

        if (Owner.Monster is ThingsBrakeFiend fiend)
        {
            await fiend.OnGearChangedAsync(oldGear, _gear, triggeringPlayer, playedCard, choiceContext);
        }
    }

    /// <summary>
    /// Sets train speed directly to a target gear (e.g. 0 after Emergency Brake, or 2 after Repressurize)
    /// without triggering Redline player-turn hand discard.
    /// </summary>
    public async Task SetGearDirectAsync(PlayerChoiceContext choiceContext, int targetGear, bool triggerEmergencyFx = false)
    {
        AssertMutable();
        if (Owner == null || Owner.IsDead)
            return;

        int oldGear = _gear;
        _gear = Math.Clamp(targetGear, 0, ThingsBrakeFiend.MaxGear);
        _cardsTowardNextGear = 0;

        await SyncInternalAmountAsync(choiceContext);
        SyncPulseAndVars();

        if (Owner.Monster is ThingsBrakeFiend fiend)
        {
            fiend.SyncGearVisuals(_gear, triggerEmergencyBrakeFx: triggerEmergencyFx);
            fiend.RefreshDynamicIntents();
            if (oldGear != _gear && _gear >= ThingsBrakeFiend.MaxGear)
            {
                await fiend.OnGearReachedRedlineFromEnemyAsync();
            }
        }
    }

    private async Task SyncInternalAmountAsync(PlayerChoiceContext choiceContext)
    {
        // Keep internal PowerModel.Amount >= 1 so STS2 does not auto-remove this counter power at Gear 0.
        int internalTarget = Math.Max(1, _gear);
        int amountDelta = internalTarget - Amount;
        if (amountDelta != 0 && Owner != null && Owner.IsAlive && Owner.Powers.Contains(this))
        {
            await PowerCmd.ModifyAmount(choiceContext, this, amountDelta, Owner, null, silent: true);
        }
    }

    private void SyncPulseAndVars()
    {
        if (IsRedline && !_isPulsing)
        {
            _isPulsing = true;
            StartPulsing();
        }
        else if (!IsRedline && _isPulsing)
        {
            _isPulsing = false;
            StopPulsing();
        }

        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        ThingsBrakeFiend? fiend = Owner?.Monster as ThingsBrakeFiend;
        int cardsPerGear = GetCardsPerGear();
        int remaining = _gear >= ThingsBrakeFiend.MaxGear ? 0 : Math.Max(1, cardsPerGear - _cardsTowardNextGear);
        DynamicVars["Gear"].BaseValue = _gear;
        DynamicVars["MaxGear"].BaseValue = ThingsBrakeFiend.MaxGear;
        DynamicVars["CardsPerGear"].BaseValue = cardsPerGear;
        DynamicVars["CardsRemaining"].BaseValue = remaining;
        DynamicVars["BrakeDamage"].BaseValue = fiend?.ComputeEmergencyBrakeDamage(_gear)
            ?? (ThingsBrakeFiend.BaseEmergencyBrakeDamage + _gear * ThingsBrakeFiend.BasePerGearBrakeDamage);
        DynamicVars["ChainHits"].BaseValue = fiend?.ComputeChainWhipHits(_gear)
            ?? (_gear >= ThingsBrakeFiend.HighSpeedGearThreshold ? ThingsBrakeFiend.HighSpeedChainWhipHits : ThingsBrakeFiend.BaseChainWhipHits);
        DynamicVars["RedlineDiscard"].BaseValue = ThingsBrakeFiend.RedlineInertiaDiscardCount;
    }
}
