using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 烈性火药桶 (Volatile Keg) — Innate back-blast counter power on <see cref="ThingsCorsairPowderBot"/>.
/// If slain before self-detonating, hurls its burning powder keg straight back into
/// <see cref="ThingsCorsairGalleon"/> for party-scaled unpowered damage (<c>18 / 43 / 65 / 86</c> in 1P–4P,
/// <c>round(18 * effP * 1.2)</c> in MP) and splashes party-scaled <see cref="SplashDamage"/>
/// (<c>6 / 14 / 22 / 29</c> in 1P–4P, <c>round(6 * effP * 1.2)</c> in MP) unpowered damage onto every other
/// living enemy, enabling chain detonations across multiple keg bots.
/// </summary>
public sealed class ThingsVolatileKegPower : ThingsPowerModel
{
    public const int BaseShipBackblastDamage = 18;
    public const int SplashDamage = 6;

    private bool _isPulsing;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool AllowNegative => false;

    public override bool ShouldScaleInMultiplayer => false;

    public static int ComputeShipBackblastDamage(int playerCount)
    {
        int p = Math.Max(1, playerCount);
        return p <= 1
            ? BaseShipBackblastDamage
            : (int)Math.Round(BaseShipBackblastDamage * p * 1.2m, MidpointRounding.AwayFromZero);
    }

    public static int ComputeShipBackblastDamage(ICombatState? combatState)
        => ComputeShipBackblastDamage(combatState == null
            ? 1
            : STS2_Things.Platform.MultiplayerCompat.GetEffectivePlayerCount(combatState));

    public static int ComputeSplashDamage(int playerCount)
    {
        int p = Math.Max(1, playerCount);
        return p <= 1
            ? SplashDamage
            : (int)Math.Round(SplashDamage * p * 1.2m, MidpointRounding.AwayFromZero);
    }

    public static int ComputeSplashDamage(ICombatState? combatState)
        => ComputeSplashDamage(combatState == null
            ? 1
            : STS2_Things.Platform.MultiplayerCompat.GetEffectivePlayerCount(combatState));

    public bool IsFuseLit =>
        IsMutable && Owner?.Monster is ThingsCorsairPowderBot { IsFuseLit: true };

    public override int DisplayAmount =>
        IsMutable && Owner != null
            ? ComputeShipBackblastDamage(CombatState)
            : BaseShipBackblastDamage;

    public override Color AmountLabelColor =>
        IsFuseLit ? _debuffAmountLabelColor : _normalAmountLabelColor;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("ShipDamage", BaseShipBackblastDamage),
        new IntVar("SplashDamage", SplashDamage),
    ];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
            {
                UpdateDynamicVars();
                if (Owner?.Monster is ThingsCorsairPowderBot { IsFuseLit: true })
                    return $"{Id.Entry}.litDescription";
            }

            return base.SmartDescriptionLocKey;
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _isPulsing = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        SyncPulseAndVars();
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (_isPulsing)
        {
            _isPulsing = false;
            StopPulsing();
        }

        return Task.CompletedTask;
    }

    public override Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (Owner == null || Owner.IsDead)
            return Task.CompletedTask;

        SyncPulseAndVars();
        return Task.CompletedTask;
    }

    public void RefreshDisplay()
    {
        if (!IsMutable)
            return;

        SyncPulseAndVars();
    }

    private void SyncPulseAndVars()
    {
        bool shouldPulse = IsFuseLit;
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

        ICombatState? combatState = Owner != null ? CombatState : null;
        DynamicVars["ShipDamage"].BaseValue = ComputeShipBackblastDamage(combatState);
        DynamicVars["SplashDamage"].BaseValue = ComputeSplashDamage(combatState);
    }
}
