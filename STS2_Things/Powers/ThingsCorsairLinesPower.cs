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
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 登船索道 (Boarding Lines) — Innate counter power on <see cref="ThingsCorsairGalleon"/> (铁帆海盗船).
/// Tracks surviving zip-line anchor count (<c>2 -> 1 -> 0</c>) without ever auto-removing at <c>0</c>
/// by keeping internal <see cref="PowerModel.Amount"/> clamped to <c>&gt;= 1</c>.
/// - While <c>CurrentLines &gt; 0</c>, each surviving anchor dispatches one distinct pirate automaton per boarding wave.
/// - When the last anchor is permanently severed (<c>0</c>), the galleon loses all Block, takes 2 stacks of
///   native <see cref="VulnerablePower"/>, immediately interrupts into <c>ADRIFT_REEL</c>, and pulses in Fury mode.
/// </summary>
public sealed class ThingsCorsairLinesPower : ThingsPowerModel
{
    private static readonly Color StunnedAmountLabelColor = new("8CA8C8");

    private int _lines = ThingsCorsairGalleon.InitialLineCount;
    private bool _isPulsing;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool AllowNegative => false;

    public override bool ShouldScaleInMultiplayer => false;

    public int CurrentLines => IsMutable ? _lines : ThingsCorsairGalleon.InitialLineCount;

    public bool IsReelingStunned =>
        IsMutable && Owner?.Monster is ThingsCorsairGalleon { IsReelingStunned: true };

    public override int DisplayAmount => CurrentLines;

    public override Color AmountLabelColor =>
        IsMutable
            ? (IsReelingStunned
                ? StunnedAmountLabelColor
                : (CurrentLines <= 0 ? _debuffAmountLabelColor : _normalAmountLabelColor))
            : _normalAmountLabelColor;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Lines", ThingsCorsairGalleon.InitialLineCount),
        new IntVar("Vulnerable", ThingsCorsairGalleon.AllLinesSeveredVulnerable),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            if (IsMutable)
            {
                if (Owner?.Monster is ThingsCorsairGalleon { IsReelingStunned: true })
                {
                    return
                    [
                        HoverTipFactory.FromPower<VulnerablePower>(),
                        HoverTipFactory.Static(StaticHoverTip.Stun),
                    ];
                }

                if (CurrentLines <= 0)
                    return [];
            }

            return
            [
                HoverTipFactory.Static(StaticHoverTip.Block),
                HoverTipFactory.FromPower<VulnerablePower>(),
                HoverTipFactory.Static(StaticHoverTip.Stun),
            ];
        }
    }

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
            {
                UpdateDynamicVars();
                if (Owner?.Monster is ThingsCorsairGalleon { IsReelingStunned: true })
                    return $"{Id.Entry}.stunnedDescription";
                if (CurrentLines <= 0)
                    return $"{Id.Entry}.furyDescription";
            }

            return base.SmartDescriptionLocKey;
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _lines = ThingsCorsairGalleon.InitialLineCount;
        _isPulsing = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _lines = Math.Clamp(Amount, 0, ThingsCorsairGalleon.InitialLineCount);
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

    /// <summary>
    /// Updates tracked surviving boarding lines (<c>0..2</c>) while keeping internal
    /// <see cref="PowerModel.Amount"/> at <c>&gt;= 1</c> so the counter never auto-removes at <c>0</c>.
    /// </summary>
    public async Task SyncLinesAsync(PlayerChoiceContext choiceContext, int liveLineCount)
    {
        AssertMutable();
        if (Owner == null || Owner.IsDead)
            return;

        int clamped = Math.Clamp(liveLineCount, 0, ThingsCorsairGalleon.InitialLineCount);
        bool changed = clamped != _lines;
        _lines = clamped;

        int internalTarget = Math.Max(1, _lines);
        int amountDelta = internalTarget - Amount;
        if (amountDelta != 0 && Owner.IsAlive && Owner.Powers.Contains(this))
        {
            await PowerCmd.ModifyAmount(choiceContext, this, amountDelta, Owner, null, silent: true);
        }

        SyncPulseAndVars();
        if (changed)
        {
            Flash();
        }
    }

    public void RefreshDisplay()
    {
        if (!IsMutable)
            return;

        SyncPulseAndVars();
    }

    private void SyncPulseAndVars()
    {
        bool shouldPulse = CurrentLines == 0;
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

        DynamicVars["Lines"].BaseValue = _lines;
        DynamicVars["Vulnerable"].BaseValue = ThingsCorsairGalleon.AllLinesSeveredVulnerable;
    }
}
