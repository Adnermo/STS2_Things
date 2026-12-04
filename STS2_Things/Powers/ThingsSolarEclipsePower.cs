using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 蚕食天日 (Solar Devour) — Signature eclipse-progression tracker on 衔日食影兽 (Eclipse Devourer).
/// Tracks the 4-stage Solar Eclipse cycle (0: Daylight 0% -> 1: Partial Bite 38% -> 2: Crimson Crescent 74% ->
/// 3: Total Solar Eclipse 100%) and syncs <see cref="NJourneyCorridorBackground"/> sky moods and eclipse ring.
/// While Charging (<see cref="IsCharging"/> == true, stages 0..2), the owner takes 1.5x incoming powered Attack
/// damage; breaking its Block does NOT interrupt Charging.
/// </summary>
public sealed class ThingsSolarEclipsePower : ThingsPowerModel
{
    public const int MaxEclipseStage = 3;
    public const decimal ChargingDamageMultiplier = 1.5m;
    public const int ChargingBonusDamagePercent = 50;

    private int _eclipseStage;
    private bool _isCharging = true;
    private int _eclipseBonusStrength;
    private float _currentEclipseProgress;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    public override bool ShouldScaleInMultiplayer => false;

    public int EclipseStage => _eclipseStage;

    public bool IsCharging => _isCharging;

    public int EclipseBonusStrength => _eclipseBonusStrength;

    public float CurrentEclipseProgress => _currentEclipseProgress;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Stage", 0),
        new IntVar("ChargePct", 0),
        new IntVar("DamagePct", ChargingBonusDamagePercent),
        new IntVar("EclipseStrength", 0),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ThingsTotalEclipsePower>(),
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
    ];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
            {
                UpdateDynamicVars();
                return _isCharging
                    ? base.SmartDescriptionLocKey
                    : "THINGS_SOLAR_ECLIPSE_POWER.totalityDescription";
            }

            return base.SmartDescriptionLocKey;
        }
    }

    public static float GetStageProgress(int stage) => Math.Clamp(stage, 0, MaxEclipseStage) switch
    {
        0 => 0.00f,
        1 => 0.38f,
        2 => 0.74f,
        _ => 1.00f,
    };

    public static (Vector3 Weights, JourneySkyMood LogicalMood) GetStageSkyMood(int stage) =>
        Math.Clamp(stage, 0, MaxEclipseStage) switch
        {
            0 => (new Vector3(1.00f, 0.00f, 0.00f), JourneySkyMood.Daylight),
            1 => (new Vector3(0.20f, 0.80f, 0.00f), JourneySkyMood.Dusk),
            2 => (new Vector3(0.00f, 0.55f, 0.45f), JourneySkyMood.Dusk),
            _ => (new Vector3(0.00f, 0.08f, 0.92f), JourneySkyMood.StarryNight),
        };

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _eclipseStage = 0;
        _isCharging = true;
        _eclipseBonusStrength = 0;
        _currentEclipseProgress = 0f;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _eclipseStage = 0;
        _isCharging = true;
        _eclipseBonusStrength = 0;
        _currentEclipseProgress = 0f;
        UpdateDynamicVars();
        return Task.CompletedTask;
    }

    protected override decimal OnModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target != Owner || !_isCharging || !props.IsPoweredAttack())
            return 1m;

        return ChargingDamageMultiplier;
    }

    public void SetEclipseStage(int stage, bool instant, float fadeSeconds)
    {
        AssertMutable();
        int clamped = Math.Clamp(stage, 0, MaxEclipseStage);
        _eclipseStage = clamped;
        _isCharging = clamped < MaxEclipseStage;
        _currentEclipseProgress = GetStageProgress(clamped);
        UpdateDynamicVars();

        if (NCombatRoom.Instance?.Background is NJourneyCorridorBackground bg &&
            GodotObject.IsInstanceValid(bg))
        {
            var (weights, logicalMood) = GetStageSkyMood(clamped);
            bg.SetMoodWeights(weights, logicalMood, instant, fadeSeconds);
            bg.SetSolarEclipse(true, _currentEclipseProgress, instant, fadeSeconds);
        }

        if (!instant)
        {
            Flash();
        }
    }

    public void RecordEclipseStrengthGain(int delta)
    {
        AssertMutable();
        if (delta <= 0)
            return;

        _eclipseBonusStrength += delta;
        UpdateDynamicVars();
    }

    public int ConsumeTrackedEclipseStrength()
    {
        AssertMutable();
        int tracked = _eclipseBonusStrength;
        _eclipseBonusStrength = 0;
        UpdateDynamicVars();
        return tracked;
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        DynamicVars["Stage"].BaseValue = _eclipseStage;
        DynamicVars["ChargePct"].BaseValue = (int)MathF.Round(_currentEclipseProgress * 100f);
        DynamicVars["DamagePct"].BaseValue = _isCharging ? ChargingBonusDamagePercent : 0;
        DynamicVars["EclipseStrength"].BaseValue = _eclipseBonusStrength;
    }
}
