using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 【日冕积热】 (Solar Corona) — Permanent passive on “日与月” ("Sun and Moon") — Sun Phase.
/// Mirror of <see cref="ThingsLunarTidePower"/>: tracks solar heat buildup (1..3 stacks).
/// Each stack increases 【正午极昼】 (Zenith Blaze) damage by <see cref="ActiveDamagePerCoronaStack"/>
/// (<see cref="DamagePerCoronaStack"/> A0 / <see cref="ThingsSunCelestial.AscensionZenithBlazeDamagePerCorona"/> A9+) per hit
/// and visibly intensifies the colossal Sun's ambient corona radiance!
/// </summary>
public sealed class ThingsSolarCoronaPower : ThingsPowerModel
{
    public const int DamagePerCoronaStack = ThingsSunCelestial.ZenithBlazeDamagePerCorona;
    public const int MaxCoronaStacks = ThingsSunCelestial.MaxCoronaStacks;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("DamagePerStack", DamagePerCoronaStack),
        new IntVar("BonusDamage", DamagePerCoronaStack),
    ];

    public int ActiveDamagePerCoronaStack => ThingsSunCelestial.GetZenithBlazeDamagePerCorona();

    public int CurrentBonusDamage => Math.Max(0, Amount) * ActiveDamagePerCoronaStack;

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
                SyncDynamicVars();
            return base.SmartDescriptionLocKey;
        }
    }

    protected override decimal OnModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer != Owner || !props.IsPoweredAttack())
            return 0m;
        if (Owner.Monster is ThingsSunCelestial sun && sun.IsZenithBlazeIntentOrActive)
            return CurrentBonusDamage;
        return 0m;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        ClampAndSync();
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (ReferenceEquals(power, this))
            ClampAndSync();
        return Task.CompletedTask;
    }

    public void SetCoronaStacks(int targetStacks, bool flash = true)
    {
        AssertMutable();
        int clamped = Math.Clamp(targetStacks, 1, MaxCoronaStacks);
        if (Amount != clamped)
            SetAmount(clamped, silent: true);
        SyncDynamicVarsAndBackdrop();
        if (flash)
            Flash();
    }

    private void ClampAndSync()
    {
        if (!IsMutable)
            return;
        if (Amount > MaxCoronaStacks)
            SetAmount(MaxCoronaStacks, silent: true);
        else if (Amount < 1)
            SetAmount(1, silent: true);
        SyncDynamicVarsAndBackdrop();
    }

    private void SyncDynamicVars()
    {
        if (!IsMutable)
            return;
        DynamicVars["DamagePerStack"].BaseValue = ActiveDamagePerCoronaStack;
        DynamicVars["BonusDamage"].BaseValue = CurrentBonusDamage;
    }

    private void SyncDynamicVarsAndBackdrop()
    {
        if (!IsMutable)
            return;
        SyncDynamicVars();
        InvokeDisplayAmountChanged();
        NSunAndMoonBossBackground.Current?.SetSolarCoronaStacks(Amount);
    }
}
