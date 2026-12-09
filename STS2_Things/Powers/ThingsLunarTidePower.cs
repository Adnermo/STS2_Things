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
/// 【潮汐盈月】 (Lunar Tide) — Permanent passive on “日与月” ("Sun and Moon") — Moon Phase.
/// Tracks the waxing tide level (1..3 stacks). Each stack increases 【血月高悬】 (Blood Moon) damage by
/// <see cref="ActiveDamagePerTideStack"/> (<see cref="DamagePerTideStack"/> A0 / <see cref="ThingsMoonCelestial.AscensionBloodMoonDamagePerTide"/> A9+)
/// per hit and visibly elevates the background ocean swell and moonpath!
/// </summary>
public sealed class ThingsLunarTidePower : ThingsPowerModel
{
    public const int DamagePerTideStack = ThingsMoonCelestial.BloodMoonDamagePerTide;
    public const int MaxTideStacks = ThingsMoonCelestial.MaxTideStacks;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("DamagePerStack", DamagePerTideStack),
        new IntVar("BonusDamage", DamagePerTideStack),
    ];

    public int ActiveDamagePerTideStack => ThingsMoonCelestial.GetBloodMoonDamagePerTide();

    public int CurrentBonusDamage => Math.Max(0, Amount) * ActiveDamagePerTideStack;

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
        if (Owner.Monster is ThingsMoonCelestial moon && moon.IsBloodMoonIntentOrActive)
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

    public void SetTideStacks(int targetStacks, bool flash = true)
    {
        AssertMutable();
        int clamped = Math.Clamp(targetStacks, 1, MaxTideStacks);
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
        if (Amount > MaxTideStacks)
            SetAmount(MaxTideStacks, silent: true);
        else if (Amount < 1)
            SetAmount(1, silent: true);
        SyncDynamicVarsAndBackdrop();
    }

    private void SyncDynamicVars()
    {
        if (!IsMutable)
            return;
        DynamicVars["DamagePerStack"].BaseValue = ActiveDamagePerTideStack;
        DynamicVars["BonusDamage"].BaseValue = CurrentBonusDamage;
    }

    private void SyncDynamicVarsAndBackdrop()
    {
        if (!IsMutable)
            return;
        SyncDynamicVars();
        InvokeDisplayAmountChanged();
        NSunAndMoonBossBackground.Current?.SetTideStacks(Amount);
    }
}
