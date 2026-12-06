using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Platform;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 时光回表 (Timewarp Clock) — Signature 24-hour celestial dial power on 时间扭曲之怀表
/// (<see cref="ThingsTimewarpPocketwatch"/>).
/// Combat opens at Midnight (<c>00:00</c>). Every card played advances the clock by 1 hour
/// (<c>00:00</c>..`<c>23:00</c>), smoothly gliding the Journey corridor's 24-hour Sun-Moon sky
/// and ticking the pocketwatch's physical clock hands forward.
/// On the 24th card (<c>23:00</c> -&gt; <c>00:00</c>), triggers <b>Midnight Strike</b> without
/// ending the player's turn: attenuates debuffs on self first (halving stacked counter debuffs
/// toward zero, removing if 0, removing non-stacking debuffs, while leaving <see cref="DoomPower"/>
/// completely untouched), gains permanent Strength (+4 A0 / +5 A9+), gains 26 (A0) / 34 (A8+) Block,
/// and shuffles 2 <see cref="Dazed"/> into every alive player's Discard Pile.
/// </summary>
public sealed class ThingsTimewarpClockPower : ThingsPowerModel, IThingsCustomBadgeTextPower
{
    public const int HoursPerDay = 24;
    public const int MidnightStrengthA0 = 4;
    public const int MidnightStrengthA9 = 5;
    public const int MidnightBlockA0 = 26;
    public const int MidnightBlockA8 = 34;
    public const int MidnightStatusCount = 2;

    private const string TickSfx = "event:/sfx/enemy/enemy_attacks/axebot/axebot_buff";
    private const string MidnightBeamSfx = "event:/sfx/enemy/enemy_attacks/torch_head_amalgam/torch_head_amalgam_beam";
    private const string MidnightChimeSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_buff";

    private int _currentHour;
    private int _daysCompleted;
    private int _totalHoursAdvanced;
    private int _cardTicksInCurrentHour;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => false;

    public int CurrentHour => _currentHour;

    public int DaysCompleted => _daysCompleted;

    public int DayCount => _daysCompleted + 1;

    public int TotalHoursAdvanced => _totalHoursAdvanced;

    public int CardsPerHour => !IsMutable || Owner == null || CombatState == null
        ? 1
        : Math.Max(1, CombatState.Players.Count(static p => p.Creature.IsAlive));

    public int CardTicksInCurrentHour => _cardTicksInCurrentHour;

    public int HoursRemaining => HoursPerDay - _currentHour;

    public int CardsRemaining => Math.Max(1, HoursRemaining * CardsPerHour - _cardTicksInCurrentHour);

    public int MidnightStrengthGain => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, MidnightStrengthA9, MidnightStrengthA0);

    public int MidnightBlockGain => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, MidnightBlockA8, MidnightBlockA0);

    public override int DisplayAmount => _currentHour;

    public string CustomBadgeText => $"{_currentHour:D2}:00";

    public override Color AmountLabelColor =>
        _currentHour >= 21
            ? _debuffAmountLabelColor
            : (_currentHour >= 18 ? StsColors.gold : _normalAmountLabelColor);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new StringVar("ClockTime", "00:00"),
        new IntVar("DayCount", 1),
        new IntVar("HoursRemaining", HoursPerDay),
        new IntVar("CardsPerHour", 1),
        new IntVar("StrengthGain", MidnightStrengthA0),
        new IntVar("BlockGain", MidnightBlockA0),
        new IntVar("StatusCount", MidnightStatusCount),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromCard<Dazed>(),
    ];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
                UpdateDynamicVars();
            return base.SmartDescriptionLocKey;
        }
    }

    /// <summary>
    /// Maps 24-hour clock hour (<c>0..23</c>) to <see cref="NJourneyCorridorBackground"/> celestial phase:
    /// <c>00:00 -&gt; 0.75</c> (Midnight Moon), <c>06:00 -&gt; 0.00</c> (Dawn),
    /// <c>12:00 -&gt; 0.25</c> (Noon), <c>18:00 -&gt; 0.50</c> (Dusk).
    /// </summary>
    public static float HourToCelestialPhase(int hour)
    {
        int normalized = ((hour % HoursPerDay) + HoursPerDay) % HoursPerDay;
        return ((normalized + 18) % HoursPerDay) / (float)HoursPerDay;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _currentHour = 0;
        _daysCompleted = 0;
        _totalHoursAdvanced = 0;
        _cardTicksInCurrentHour = 0;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _currentHour = 0;
        _daysCompleted = 0;
        _totalHoursAdvanced = 0;
        _cardTicksInCurrentHour = 0;
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public void SyncEnvironmentAndClockVisuals(bool instant, float fadeSeconds = 0.55f)
    {
        if (NCombatRoom.Instance?.Background is NJourneyCorridorBackground bg &&
            GodotObject.IsInstanceValid(bg))
        {
            bg.SetSolarEclipse(false, 0f, instant: true);
            bg.SetLitLanternGroupCount(3);
            bg.SetCelestialPhaseSmooth(
                HourToCelestialPhase(_currentHour),
                instant ? 0f : fadeSeconds,
                forceForward: true);
        }

        if (!IsMutable)
            return;

        NCreature? creatureNode = Sts2VersionSeam.GetCreatureNode(Owner) ?? Owner.GetCreatureNode();
        if (creatureNode != null &&
            GodotObject.IsInstanceValid(creatureNode) &&
            creatureNode.Visuals != null &&
            GodotObject.IsInstanceValid(creatureNode.Visuals))
        {
            NTimewarpPocketwatchClockSync? clockSync =
                creatureNode.Visuals.GetNodeOrNull<NTimewarpPocketwatchClockSync>("ClockSync")
                ?? creatureNode.Visuals.FindChild("ClockSync", recursive: true, owned: false) as NTimewarpPocketwatchClockSync;
            if (clockSync != null && GodotObject.IsInstanceValid(clockSync))
            {
                if (instant)
                    clockSync.SetHourImmediate(_totalHoursAdvanced);
                else
                    clockSync.SetTargetHours(_totalHoursAdvanced);
            }
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!IsMutable || Owner == null || !Owner.IsAlive ||
            CombatManager.Instance.IsOverOrEnding ||
            ExternalCombatSimulationGuard.IsActive(Owner))
            return;

        if (cardPlay?.Card?.Owner == null)
            return;

        if (!cardPlay.IsFirstInSeries)
            return;

        int cardsPerHour = CardsPerHour;
        _cardTicksInCurrentHour++;
        if (_cardTicksInCurrentHour < cardsPerHour)
        {
            UpdateDynamicVars();
            return;
        }
        _cardTicksInCurrentHour = 0;

        _totalHoursAdvanced++;
        _currentHour++;

        if (_currentHour < HoursPerDay)
        {
            UpdateDynamicVars();
            InvokeDisplayAmountChanged();
            Flash();
            SyncEnvironmentAndClockVisuals(instant: false, fadeSeconds: 0.55f);

            if (TestMode.IsOff && CombatState.IsLiveCombat())
            {
                SfxCmd.Play(TickSfx);
            }
            return;
        }

        // Full 24-hour cycle completed (23:00 -> 00:00): Midnight Strike!
        // Intentionally does NOT force-end the player's turn.
        _currentHour = 0;
        _daysCompleted++;
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
        Flash();
        SyncEnvironmentAndClockVisuals(instant: false, fadeSeconds: 0.75f);

        if (TestMode.IsOff && CombatState.IsLiveCombat())
        {
            SfxCmd.Play(MidnightBeamSfx);
            SfxCmd.Play(MidnightChimeSfx);
        }

        NCreature? liveNode = Sts2VersionSeam.GetCreatureNode(Owner) ?? Owner.GetCreatureNode();
        if (liveNode != null && GodotObject.IsInstanceValid(liveNode))
        {
            await CreatureCmd.TriggerAnim(Owner, ThingsTimewarpPocketwatch.MidnightChimeTrigger, 0f);
        }

        // 1. Attenuate Debuffs on self FIRST (halve stacked counter debuffs toward 0, remove at 0,
        //    remove non-stacking debuffs, and NEVER remove or halve DoomPower) before applying permanent Strength.
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await AttenuateDebuffsAtMidnightAsync(Owner);
        }

        // 2. Permanent Strength (+4 A0 / +5 A9+).
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, MidnightStrengthGain, Owner, null);
        }

        // 3. Midnight Block (26 A0 / 34 A8+, native Move scaling so multiplayer matches the scaled 24*P cadence).
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Owner, MidnightBlockGain, ValueProp.Move, null);
        }

        // 4. Shuffle 2 Dazed into every alive player's Discard Pile.
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var addedResults = new List<CardPileAddResult>();
            foreach (Player player in CombatState.Players.ToList())
            {
                if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                if (!player.Creature.IsAlive)
                    continue;

                for (int i = 0; i < MidnightStatusCount; i++)
                {
                    if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding || !player.Creature.IsAlive)
                        break;
                    CardModel dazed = CombatState.CreateCard<Dazed>(player);
                    addedResults.Add(await CardPileCmd.AddGeneratedCardToCombat(dazed, PileType.Discard, null));
                }
            }

            if (addedResults.Count > 0 && TestMode.IsOff && CombatState.IsLiveCombat())
            {
                CardCmd.PreviewCardPileAdd(addedResults, 1.2f);
            }
        }

        // 5. Refresh monster intents UI immediately so multi-hit attack damage updates with new Strength.
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            Sts2VersionSeam.RefreshMonsterIntentsUi(Owner);
        }
    }

    public void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        if (DynamicVars["ClockTime"] is StringVar clockVar)
            clockVar.StringValue = CustomBadgeText;

        DynamicVars["DayCount"].BaseValue = DayCount;
        DynamicVars["HoursRemaining"].BaseValue = HoursRemaining;
        DynamicVars["CardsPerHour"].BaseValue = CardsPerHour;
        DynamicVars["StrengthGain"].BaseValue = MidnightStrengthGain;
        DynamicVars["BlockGain"].BaseValue = MidnightBlockGain;
        DynamicVars["StatusCount"].BaseValue = MidnightStatusCount;
    }

    private static async Task AttenuateDebuffsAtMidnightAsync(Creature target)
    {
        await AttenuateTemporaryStatGroupAsync<TemporaryStrengthPower, StrengthPower>(target);
        await AttenuateTemporaryStatGroupAsync<TemporaryDexterityPower, DexterityPower>(target);
        await AttenuateTemporaryStatGroupAsync<TemporaryFocusPower, FocusPower>(target);

        foreach (PowerModel debuff in target.Powers
                     .Where(p => p.TypeForCurrentAmount == PowerType.Debuff)
                     .ToList())
        {
            if (!target.Powers.Contains(debuff))
                continue;

            // Doom (灾厄) is completely exempt from Midnight attenuation — never remove or halve it.
            if (debuff is DoomPower
                or TemporaryStrengthPower or StrengthPower
                or TemporaryDexterityPower or DexterityPower
                or TemporaryFocusPower or FocusPower)
            {
                continue;
            }

            if (debuff.StackType == PowerStackType.Counter)
            {
                int newAmount = debuff.Amount / 2;
                if (newAmount == 0)
                    await PowerCmd.Remove(debuff);
                else
                    debuff.SetAmount(newAmount, silent: false);
            }
            else
            {
                await PowerCmd.Remove(debuff);
            }
        }
    }

    private static async Task AttenuateTemporaryStatGroupAsync<TTempPower, TStatPower>(Creature target)
        where TTempPower : PowerModel, ITemporaryPower
        where TStatPower : PowerModel
    {
        ModelId statPowerId = ModelDb.Power<TStatPower>().Id;
        List<TTempPower> tempDebuffs = target.Powers
            .OfType<TTempPower>()
            .Where(static p => p.TypeForCurrentAmount == PowerType.Debuff)
            .ToList();

        // Separate permanent stat from active temporary-power contributions so
        // temporary stat debuffs are never double-halved and positive permanent stats are preserved.
        int totalNegTempBefore = tempDebuffs.Sum(static p => p.Amount);
        int totalPosTemp = target.Powers
            .Where(p => p.TypeForCurrentAmount == PowerType.Buff &&
                        (p is TTempPower || (p is ITemporaryPower temp && temp.InternallyAppliedPower.Id == statPowerId)))
            .Sum(static p => p.Amount);
        int currentStat = target.GetPowerAmount<TStatPower>();
        int permanentStat = currentStat + totalNegTempBefore - totalPosTemp;

        if (tempDebuffs.Count == 0 && permanentStat >= 0)
            return;

        int totalNegTempAfter = 0;
        foreach (TTempPower temporary in tempDebuffs)
        {
            if (!target.Powers.Contains(temporary))
                continue;

            int newAmount = temporary.StackType == PowerStackType.Counter
                ? temporary.Amount / 2
                : 0;
            if (newAmount == 0)
            {
                temporary.SetAmount(0, silent: true);
                if (target.Powers.Contains(temporary))
                    await PowerCmd.Remove(temporary);
            }
            else
            {
                temporary.SetAmount(newAmount, silent: false);
                totalNegTempAfter += newAmount;
            }
        }

        int newPermanentStat = permanentStat < 0
            ? permanentStat / 2
            : permanentStat;
        int targetStat = newPermanentStat + totalPosTemp - totalNegTempAfter;
        int statDelta = targetStat - target.GetPowerAmount<TStatPower>();
        if (statDelta != 0)
        {
            await PowerCmd.Apply<TStatPower>(
                new ThrowingPlayerChoiceContext(),
                target,
                statDelta,
                target,
                null,
                silent: true);
        }
    }
}
