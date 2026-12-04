using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// Home-field aura on 月之图腾 (Moon Totem): 【月轮主宰】 (Lunar Dominion).
/// Active during <see cref="JourneySkyMood.StarryNight"/>, granting additive powered-attack damage
/// equal to its stacks (default +3); dormant during <see cref="JourneySkyMood.Daylight"/>.
/// </summary>
public sealed class ThingsLunarDominionPower : ThingsPowerModel
{
    public const int DominionBonusDamage = 3;

    private static readonly Color DormantAmountLabelColor = new("8C96A8");

    private bool _isPulsing;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => false;

    public bool IsActive =>
        IsMutable && ThingsTotemSkyState.GetMood(CombatState) == JourneySkyMood.StarryNight;

    public override int DisplayAmount =>
        IsMutable ? (IsActive ? Amount : 0) : DominionBonusDamage;

    public override Color AmountLabelColor =>
        IsActive ? _normalAmountLabelColor : DormantAmountLabelColor;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Amount", DominionBonusDamage),
        new IntVar("Bonus", DominionBonusDamage),
    ];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
            {
                UpdateDynamicVars();
                return IsActive
                    ? "THINGS_LUNAR_DOMINION_POWER.activeDescription"
                    : "THINGS_LUNAR_DOMINION_POWER.dormantDescription";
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
        NotifySkyChanged();
        return Task.CompletedTask;
    }

    public void NotifySkyChanged()
    {
        if (!IsMutable)
            return;

        UpdateDynamicVars();
        SyncPulse();
        InvokeDisplayAmountChanged();
    }

    protected override decimal OnModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        return dealer == Owner && props.IsPoweredAttack() && IsActive
            ? Amount
            : 0m;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        ClearPulse();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ClearPulse();
        return Task.CompletedTask;
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        DynamicVars["Amount"].BaseValue = DisplayAmount;
        DynamicVars["Bonus"].BaseValue = Amount;
    }

    private void SyncPulse()
    {
        bool shouldPulse = IsActive && Owner.IsAlive;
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
}
