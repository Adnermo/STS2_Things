using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Platform;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 巡夜熄灯 (Nightwatch) — Signature mechanic tracker on 巡夜熄灯吏 (Lantern Snuffer).
/// Tracks permanent wall-lantern extinguishing (3 -&gt; 2 -&gt; 1 -&gt; 0, never relit), cumulative Night Strength,
/// and triggers Sunrise Dazzle at <see cref="BeforeSideTurnStart"/> (Player side) after Blackout Thrash:
/// shifts corridor sky to <see cref="JourneySkyMood.Daylight"/> (keeping 0 lit lanterns), purges all
/// <see cref="ThingsGloomPower"/> from alive players before draw, strips all accumulated Night Strength,
/// and applies 2 Vulnerable + 2 Weak for the full 2-turn Daylight window.
/// </summary>
public sealed class ThingsNightwatchPower : ThingsPowerModel
{
    public const int InitialLanternCount = 3;
    public const int SunriseDebuffStacks = 2;

    private const string DawnBurstSfx = "event:/sfx/enemy/enemy_attacks/torch_head_amalgam/torch_head_amalgam_beam";

    private int _litLanterns = InitialLanternCount;
    private int _nightBonusStrength;
    private bool _isDaylight;
    private bool _pendingSunrise;
    private JourneySkyMood _currentSkyMood = JourneySkyMood.Dusk;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    public override bool ShouldScaleInMultiplayer => false;

    public int LitLanterns => _litLanterns;

    public int NightBonusStrength => _nightBonusStrength;

    public bool IsDaylight
    {
        get => _isDaylight;
        set
        {
            AssertMutable();
            _isDaylight = value;
            UpdateDynamicVars();
        }
    }

    public bool PendingSunrise => _pendingSunrise;

    public JourneySkyMood CurrentSkyMood => _currentSkyMood;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("LitLanterns", InitialLanternCount),
        new IntVar("NightStrength", 0),
        new IntVar("DawnDebuff", SunriseDebuffStacks),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            if (!IsMutable)
                return
                [
                    HoverTipFactory.FromPower<ThingsGloomPower>(),
                    HoverTipFactory.FromPower<StrengthPower>(),
                ];

            if (_isDaylight)
                return [];

            if (_pendingSunrise)
                return
                [
                    HoverTipFactory.FromPower<ThingsGloomPower>(),
                    HoverTipFactory.FromPower<StrengthPower>(),
                    HoverTipFactory.FromPower<VulnerablePower>(),
                    HoverTipFactory.FromPower<WeakPower>(),
                    HoverTipFactory.Static(StaticHoverTip.Stun),
                ];

            if (_litLanterns <= 0)
                return
                [
                    HoverTipFactory.FromPower<StrengthPower>(),
                    HoverTipFactory.FromPower<VulnerablePower>(),
                    HoverTipFactory.FromPower<WeakPower>(),
                    HoverTipFactory.Static(StaticHoverTip.Stun),
                ];

            return
            [
                HoverTipFactory.FromPower<ThingsGloomPower>(),
                HoverTipFactory.FromPower<StrengthPower>(),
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
                if (_isDaylight)
                    return $"{Id.Entry}.daylightDescription";
                if (_pendingSunrise)
                    return $"{Id.Entry}.sunrisePendingDescription";
                if (_litLanterns <= 0)
                    return $"{Id.Entry}.darknessDescription";
            }

            return base.SmartDescriptionLocKey;
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _litLanterns = InitialLanternCount;
        _nightBonusStrength = 0;
        _isDaylight = false;
        _pendingSunrise = false;
        _currentSkyMood = JourneySkyMood.Dusk;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _litLanterns = InitialLanternCount;
        _nightBonusStrength = 0;
        _isDaylight = false;
        _pendingSunrise = false;
        _currentSkyMood = JourneySkyMood.Dusk;
        UpdateDynamicVars();
        return Task.CompletedTask;
    }

    public void SyncCorridorVisuals(JourneySkyMood mood, bool instant, float fadeSeconds)
    {
        AssertMutable();
        _currentSkyMood = mood;
        if (NCombatRoom.Instance?.Background is NJourneyCorridorBackground bg &&
            GodotObject.IsInstanceValid(bg))
        {
            bg.SetMood(mood, instant, fadeSeconds);
            bg.SetLitLanternGroupCount(_litLanterns);
        }
    }

    public void RecordNightStrengthGain(int delta)
    {
        AssertMutable();
        if (delta <= 0)
            return;

        _nightBonusStrength += delta;
        UpdateDynamicVars();
    }

    public void ExtinguishOneLanternPermanently()
    {
        AssertMutable();
        _litLanterns = Math.Max(0, _litLanterns - 1);
        UpdateDynamicVars();

        if (NCombatRoom.Instance?.Background is NJourneyCorridorBackground bg &&
            GodotObject.IsInstanceValid(bg))
        {
            bg.SetLitLanternGroupCount(_litLanterns);
        }

        Flash();
    }

    public void QueueSunriseAtNextPlayerTurn()
    {
        AssertMutable();
        _pendingSunrise = true;
    }

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Player || !_pendingSunrise || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        AssertMutable();
        _pendingSunrise = false;
        _isDaylight = true;

        Flash();
        SyncCorridorVisuals(JourneySkyMood.Daylight, instant: false, fadeSeconds: 1.8f);

        if (TestMode.IsOff && CombatState.IsLiveCombat())
        {
            SfxCmd.Play(DawnBurstSfx);
        }

        // Purge ALL Gloom from alive players BEFORE AfterPlayerTurnStartLate runs so Sunrise turn cards are tax-free.
        foreach (Player player in combatState.Players)
        {
            if (player.Creature.IsAlive && player.Creature.GetPower<ThingsGloomPower>() is { } gloom)
            {
                await PowerCmd.Remove(gloom);
            }
        }

        // Strip ALL accumulated Night Strength cleanly while leaving unrelated external Strength intact.
        if (_nightBonusStrength > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            int strip = _nightBonusStrength;
            _nightBonusStrength = 0;
            UpdateDynamicVars();
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, -strip, Owner, null);
        }
        else
        {
            UpdateDynamicVars();
        }

        // Apply Sunrise weakening: 2 Vulnerable + 2 Weak (lasts full 2 turns across Dawn Stun + Daylight Defend).
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, Owner, SunriseDebuffStacks, Owner, null);
        }

        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, Owner, SunriseDebuffStacks, Owner, null);
        }

        // Brief dawn-flinch visual animation (guarded cleanly for headless execution).
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            if (Sts2VersionSeam.GetCreatureNode(Owner) != null)
            {
                await CreatureCmd.TriggerAnim(Owner, ThingsLanternSnuffer.StunTrigger, 0f);
            }

            if (TestMode.IsOff && CombatState.IsLiveCombat())
            {
                Sts2VersionSeam.RefreshMonsterIntentsUi(Owner);
            }
        }
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (wasRemovalPrevented || creature != Owner || CombatState is not { } combatState)
            return;

        _pendingSunrise = false;
        if (combatState.Enemies.Any(e => e.IsAlive && e != creature && e.Monster is ThingsLanternSnuffer))
            return;

        foreach (Player player in combatState.Players)
        {
            if (player.Creature.IsAlive && player.Creature.GetPower<ThingsGloomPower>() is { } gloom)
            {
                await PowerCmd.Remove(gloom);
            }
        }
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        DynamicVars["LitLanterns"].BaseValue = _litLanterns;
        DynamicVars["NightStrength"].BaseValue = _nightBonusStrength;
        DynamicVars["DawnDebuff"].BaseValue = SunriseDebuffStacks;
    }
}
