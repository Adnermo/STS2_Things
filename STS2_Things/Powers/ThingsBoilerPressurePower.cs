using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Cards;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Platform;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 锅炉气压 (Boiler Pressure) — Innate 0-to-<see cref="MaxPressure"/> pressure gauge power on
/// <see cref="ThingsCoalbellyFurnace"/> (燃煤胃炉).
/// - Starts at <see cref="ThingsCoalbellyFurnace.InitialPressure"/> (1); never self-removes at 0.
/// - <see cref="MaxPressure"/> scales cleanly by party size: <c>2 + 2 * max(1, playerCount)</c>
///   (1P = 4, 2P = 6, 3P = 8, 4P = 10, 8P = 18).
/// - At <c>MaxPressure - 1</c> (High Pressure / Redline), all 3 attacks are empowered:
///   <c>STOKER_SHOVEL</c> and <c>WHISTLE_CANNON</c> gain +6 (A9+: +8) damage, and <c>CINDER_RAKE</c>
///   escalates live from 2 hits to 3 hits.
/// - Monster self-stoking clamps at <c>MaxPressure - 1</c> (<c>allowBlowout: false</c>), leaving the furnace
///   on redline so players decide when to shovel a <see cref="ThingsSlagCoal"/> (<c>allowBlowout: true</c>)
///   to trigger an immediate Overpressure Blowout (strip all Block, apply 1 Vulnerable, stun into <c>PRESSURE_VENT</c>).
/// - When a teammate dies while closed and <see cref="MaxPressure"/> shrinks, pressure clamps to <c>MaxPressure - 1</c>
///   so the gauge never displays an un-triggered overflow (e.g. <c>8/8</c> or <c>8/6</c>).
/// </summary>
public sealed class ThingsBoilerPressurePower : ThingsPowerModel
{
    private static readonly Color OpenAmountLabelColor = new("8CA8C8");

    private int _pressure = ThingsCoalbellyFurnace.InitialPressure;
    private bool _isPulsing;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool AllowNegative => false;

    public override bool ShouldScaleInMultiplayer => false;

    public static int ComputeEffectiveLivingPlayerCount(ICombatState? combatState)
    {
        if (combatState == null)
            return 1;
        int living = combatState.Players.Count(static p => p.Creature.IsAlive);
        int rawCount = living > 0 ? living : combatState.Players.Count;
        return Math.Max(1, MultiplayerCompat.GetEffectivePlayerCount(rawCount));
    }

    public static int ComputeMaxPressure(int playerCount)
        => 2 + 2 * Math.Max(1, playerCount);

    public static int ComputeMaxPressure(ICombatState? combatState)
        => ComputeMaxPressure(ComputeEffectiveLivingPlayerCount(combatState));

    public int MaxPressure => ComputeMaxPressure(IsMutable && Owner != null ? CombatState : null);

    public int CurrentPressure => IsMutable ? _pressure : ThingsCoalbellyFurnace.InitialPressure;

    public bool IsDoorBlownOpen =>
        IsMutable && Owner?.Monster is ThingsCoalbellyFurnace { IsDoorBlownOpen: true };

    public bool IsHighPressure => !IsDoorBlownOpen && CurrentPressure >= MaxPressure - 1;

    public override int DisplayAmount => CurrentPressure;

    public override Color AmountLabelColor =>
        IsMutable
            ? (IsDoorBlownOpen
                ? OpenAmountLabelColor
                : (IsHighPressure ? _debuffAmountLabelColor : _normalAmountLabelColor))
            : _normalAmountLabelColor;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Pressure", ThingsCoalbellyFurnace.InitialPressure),
        new IntVar("MaxPressure", ComputeMaxPressure(1)),
        new IntVar("RedlineThreshold", ComputeMaxPressure(1) - 1),
        new IntVar("Remaining", ComputeMaxPressure(1) - ThingsCoalbellyFurnace.InitialPressure),
        new IntVar("Vulnerable", ThingsCoalbellyFurnace.BlowoutVulnerableStacks),
        new IntVar("RakeHits", ThingsCoalbellyFurnace.BaseCinderRakeHits),
        new IntVar("HighPressureBonus", ThingsCoalbellyFurnace.BaseHighPressureAttackBonus),
        new IntVar("RakePressureGain", 1),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        IsMutable && IsDoorBlownOpen
            ? [HoverTipFactory.Static(StaticHoverTip.Stun)]
            :
            [
                HoverTipFactory.Static(StaticHoverTip.Block),
                HoverTipFactory.FromPower<VulnerablePower>(),
                HoverTipFactory.Static(StaticHoverTip.Stun),
                HoverTipFactory.FromCard<ThingsSlagCoal>(),
            ];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
            {
                UpdateDynamicVars();
                if (IsDoorBlownOpen)
                    return $"{Id.Entry}.openDescription";
                if (IsHighPressure)
                    return $"{Id.Entry}.highDescription";
            }

            return base.SmartDescriptionLocKey;
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _pressure = ThingsCoalbellyFurnace.InitialPressure;
        _isPulsing = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _pressure = Math.Clamp(Amount, 0, MaxPressure);
        SyncPulseAndVars();
        if (Owner?.Monster is ThingsCoalbellyFurnace furnace)
        {
            furnace.SyncEnvironmentVisuals(_pressure, MaxPressure, furnace.IsDoorBlownOpen);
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

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (wasRemovalPrevented || !creature.IsPlayer || Owner == null || Owner.IsDead)
            return;

        await ClampPressureToCurrentMaxAsync(choiceContext);
    }

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Player || Owner == null || Owner.IsDead)
            return;

        await ClampPressureToCurrentMaxAsync(new ThrowingPlayerChoiceContext());
    }

    /// <summary>
    /// Re-clamps pressure against the current living-player <see cref="MaxPressure"/> (holding closed doors
    /// at <c>MaxPressure - 1</c> Redline) and refreshes pulsing, dynamic vars, visuals, and live attack intents.
    /// </summary>
    public async Task ClampPressureToCurrentMaxAsync(PlayerChoiceContext choiceContext)
    {
        AssertMutable();
        if (Owner == null || Owner.IsDead)
            return;

        int max = MaxPressure;
        int cap = IsDoorBlownOpen ? max : Math.Max(0, max - 1);
        if (_pressure > cap)
        {
            _pressure = cap;
            await SyncInternalAmountAsync(choiceContext);
        }

        SyncPulseAndVars();
        if (Owner.Monster is ThingsCoalbellyFurnace furnace)
        {
            furnace.SyncEnvironmentVisuals(_pressure, max, furnace.IsDoorBlownOpen);
            furnace.RefreshDynamicIntents();
        }
    }

    /// <summary>
    /// Adjusts Boiler Pressure within <c>0..MaxPressure</c> without ever letting the power auto-remove at 0.
    /// Monster self-stoking passes <paramref name="allowBlowout"/> as <c>false</c> to clamp at
    /// <c>MaxPressure - 1</c> (redline warning); player <see cref="ThingsSlagCoal"/> feeds pass <c>true</c>
    /// to trigger Overpressure Blowout upon reaching <see cref="MaxPressure"/>.
    /// </summary>
    public async Task AdjustPressureAsync(PlayerChoiceContext choiceContext, int delta, bool allowBlowout)
    {
        AssertMutable();
        if (Owner == null || Owner.IsDead || CombatManager.Instance.IsOverOrEnding)
            return;

        if (IsDoorBlownOpen && delta > 0)
        {
            UpdateDynamicVars();
            return;
        }

        int max = MaxPressure;
        int redlineCap = Math.Max(0, max - 1);
        int oldPressure = _pressure;
        int clampedOld = IsDoorBlownOpen
            ? Math.Clamp(oldPressure, 0, max)
            : Math.Clamp(oldPressure, 0, redlineCap);

        int nextPressure = delta > 0
            ? (allowBlowout
                ? Math.Min(max, clampedOld + delta)
                : Math.Min(redlineCap, clampedOld + delta))
            : Math.Max(0, clampedOld + delta);

        bool hitBlowout = allowBlowout && !IsDoorBlownOpen && nextPressure >= max && delta > 0;
        bool enteredRedline = !hitBlowout && !IsDoorBlownOpen && nextPressure >= redlineCap && oldPressure < redlineCap;

        if (nextPressure == oldPressure && !hitBlowout)
        {
            UpdateDynamicVars();
            return;
        }

        _pressure = nextPressure;
        await SyncInternalAmountAsync(choiceContext);
        SyncPulseAndVars();
        Flash();

        if (Owner.Monster is ThingsCoalbellyFurnace furnace)
        {
            if (hitBlowout)
            {
                await furnace.TriggerOverpressureBlowoutAsync(choiceContext);
            }
            else
            {
                furnace.OnPressureChanged(oldPressure, _pressure, max, enteredRedline);
            }
        }
    }

    /// <summary>
    /// Resets pressure cleanly to 0 after <c>PRESSURE_VENT</c> finishes reclosing the boiler door.
    /// </summary>
    public async Task ResetAfterVentAsync(PlayerChoiceContext? choiceContext = null)
    {
        AssertMutable();
        if (Owner == null || Owner.IsDead)
            return;

        _pressure = 0;
        await SyncInternalAmountAsync(choiceContext ?? new ThrowingPlayerChoiceContext());
        SyncPulseAndVars();
    }

    /// <summary>
    /// Deterministic test/probe helper to set pressure directly without executing blowout triggers.
    /// </summary>
    public void SetPressureDirectForTest(int value)
    {
        AssertMutable();
        _pressure = Math.Clamp(value, 0, MaxPressure);
        SyncPulseAndVars();
        if (Owner?.Monster is ThingsCoalbellyFurnace furnace)
        {
            furnace.SyncEnvironmentVisuals(_pressure, MaxPressure, furnace.IsDoorBlownOpen);
            furnace.RefreshDynamicIntents();
        }
    }

    public void RefreshDisplay()
    {
        if (!IsMutable)
            return;

        SyncPulseAndVars();
    }

    private async Task SyncInternalAmountAsync(PlayerChoiceContext choiceContext)
    {
        // Keep internal PowerModel.Amount >= 1 so STS2 never auto-removes this counter power at 0 pressure.
        int internalTarget = Math.Max(1, _pressure);
        int amountDelta = internalTarget - Amount;
        if (amountDelta != 0 && Owner != null && Owner.IsAlive && Owner.Powers.Contains(this))
        {
            await PowerCmd.ModifyAmount(choiceContext, this, amountDelta, Owner, null, silent: true);
        }
    }

    private void SyncPulseAndVars()
    {
        bool shouldPulse = IsHighPressure;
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

        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        int max = MaxPressure;
        int redline = Math.Max(0, max - 1);
        int remaining = IsDoorBlownOpen ? 0 : Math.Max(0, max - _pressure);
        int effectivePlayers = ComputeEffectiveLivingPlayerCount(Owner != null ? CombatState : null);
        DynamicVars["Pressure"].BaseValue = _pressure;
        DynamicVars["MaxPressure"].BaseValue = max;
        DynamicVars["RedlineThreshold"].BaseValue = redline;
        DynamicVars["Remaining"].BaseValue = remaining;
        DynamicVars["Vulnerable"].BaseValue = ThingsCoalbellyFurnace.BlowoutVulnerableStacks;
        DynamicVars["RakeHits"].BaseValue = IsHighPressure
            ? ThingsCoalbellyFurnace.HighPressureCinderRakeHits
            : ThingsCoalbellyFurnace.BaseCinderRakeHits;
        DynamicVars["HighPressureBonus"].BaseValue = ThingsCoalbellyFurnace.GetHighPressureAttackBonus();
        DynamicVars["RakePressureGain"].BaseValue = effectivePlayers;
    }
}
