using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Act 1A Overgrowth &amp; Act 2A Hive dual-pool shared tactical combat event: 「鹬蚌相争 / The Bitter Quarrel」.
/// Players stumble upon two wild beasts brawling and choose how to intervene:
/// - WAIT_VICTOR: Wait until one kills the other -> fight the lone surviving victor at 60% HP with +2/+3 Strength
///   for double loot (bonus Uncommon Relic [fallback +110g] + 60/80 Gold).
/// - BACK_UNDERDOG: Strike mid-brawl -> fight the battered pair (front 50% HP + 3 Vulnerable, back 65% HP)
///   for bonus Potion [fallback +45g] + 35/50 Gold.
/// - LOOT_AND_SLIP: Grab 55/75 Gold immediately; 70% clean getaway, 30% deterministic shared twig-snap
///   into a 70% HP battered-pair ambush (keeping the stolen gold).
/// </summary>
public sealed class ThingsBitterQuarrel : ThingsEventModel
{
    public const int MinFloor = 4;
    public const int VictorHpPercent = 60;
    public const int UnderdogFrontHpPercent = 50;
    public const int UnderdogBackHpPercent = 65;
    public const int UnderdogVulnerableAmount = 3;
    public const int AmbushHpPercent = 70;
    public const int TwigSnapChancePercent = 30;

    public const int OvergrowthVictorStrength = 2;
    public const int HiveVictorStrength = 3;
    public const int OvergrowthVictorBonusGold = 60;
    public const int HiveVictorBonusGold = 80;
    public const int OvergrowthUnderdogBonusGold = 35;
    public const int HiveUnderdogBonusGold = 50;
    public const int OvergrowthSlipGold = 55;
    public const int HiveSlipGold = 75;
    public const int UncommonRelicFallbackGold = 110;
    public const int PotionBlockedFallbackGold = 45;

    public enum QuarrelCombatMode
    {
        Victor,
        BackUnderdog,
        TwigAmbush,
    }

    public sealed class QuarrelCombatModifier
    {
        public required ModelId EncounterId { get; init; }
        public required QuarrelCombatMode Mode { get; init; }
        public required int VictorStrength { get; init; }
        public bool HpApplied { get; set; }
        public bool PowersApplied { get; set; }
    }

    private static readonly ConditionalWeakTable<IRunState, QuarrelCombatModifier> PendingModifiers = new();
    private static readonly object HookGate = new();
    private static bool _hooksInstalled;

    private bool _settling;

    public override bool IsShared => true;

    public bool IsHiveAct => Owner?.RunState.Act is Hive;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("VictorHpPct", VictorHpPercent),
        new IntVar("VictorStr", OvergrowthVictorStrength),
        new GoldVar("VictorGold", OvergrowthVictorBonusGold),
        new IntVar("FrontHpPct", UnderdogFrontHpPercent),
        new IntVar("BackHpPct", UnderdogBackHpPercent),
        new IntVar("VulnAmt", UnderdogVulnerableAmount),
        new GoldVar("UnderdogGold", OvergrowthUnderdogBonusGold),
        new GoldVar("SlipGold", OvergrowthSlipGold),
        new IntVar("AmbushChance", TwigSnapChancePercent),
        new IntVar("AmbushHpPct", AmbushHpPercent),
    ];

    public override bool IsAllowed(IRunState runState) =>
        (runState.Act is Overgrowth || runState.Act is Hive)
        && runState.TotalFloor >= MinFloor
        && runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "WAIT_VICTOR", "BACK_UNDERDOG", "LOOT_AND_SLIP");

    public override void CalculateVars()
    {
        if (Owner == null)
            return;

        bool isHive = IsHiveAct;
        ((IntVar)DynamicVars["VictorStr"]).BaseValue = isHive ? HiveVictorStrength : OvergrowthVictorStrength;
        ((GoldVar)DynamicVars["VictorGold"]).BaseValue = isHive ? HiveVictorBonusGold : OvergrowthVictorBonusGold;
        ((GoldVar)DynamicVars["UnderdogGold"]).BaseValue = isHive ? HiveUnderdogBonusGold : OvergrowthUnderdogBonusGold;
        ((GoldVar)DynamicVars["SlipGold"]).BaseValue = isHive ? HiveSlipGold : OvergrowthSlipGold;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        CalculateVars();
        return
        [
            new EventOption(
                this,
                WaitForVictorAsync,
                InitialOptionKey("WAIT_VICTOR"),
                HoverTipFactory.FromPower<StrengthPower>()),
            new EventOption(
                this,
                BackUnderdogAsync,
                InitialOptionKey("BACK_UNDERDOG"),
                HoverTipFactory.FromPower<VulnerablePower>()),
            new EventOption(
                this,
                LootAndSlipAsync,
                InitialOptionKey("LOOT_AND_SLIP")),
        ];
    }

    public static bool RollTwigSnap(IRunState runState)
    {
        int row = runState.CurrentMapCoord?.row ?? 0;
        int col = runState.CurrentMapCoord?.col ?? 0;
        Rng sharedRng = new(runState.Rng.Seed, $"bitter_quarrel_slip_{runState.CurrentActIndex}_{runState.TotalFloor}_{row}_{col}");
        return sharedRng.NextInt(100) < TwigSnapChancePercent;
    }

    public static EncounterModel GetVictorEncounter(IRunState runState) =>
        runState.Act is Hive
            ? ModelDb.Encounter<SpinyToadNormal>()
            : ModelDb.Encounter<MawlerNormal>();

    public static EncounterModel GetPairEncounter(IRunState runState) =>
        runState.Act is Hive
            ? ModelDb.Encounter<ChompersNormal>()
            : ModelDb.Encounter<NibbitsNormal>();

    public static void ArmCombatModifier(IRunState runState, ModelId encounterId, QuarrelCombatMode mode, bool isHive)
    {
        EnsureHooksInstalled();
        PendingModifiers.Remove(runState);
        PendingModifiers.Add(runState, new QuarrelCombatModifier
        {
            EncounterId = encounterId,
            Mode = mode,
            VictorStrength = isHive ? HiveVictorStrength : OvergrowthVictorStrength,
        });
    }

    public static bool TryGetPendingModifier(IRunState runState, out QuarrelCombatModifier? modifier) =>
        PendingModifiers.TryGetValue(runState, out modifier);

    public static void ClearPendingModifier(IRunState runState) =>
        PendingModifiers.Remove(runState);

    private static void EnsureHooksInstalled()
    {
        lock (HookGate)
        {
            if (_hooksInstalled)
                return;
            _hooksInstalled = true;
            CombatManager.Instance.CombatSetUp += OnCombatSetUp;
            CombatManager.Instance.CombatBegan += OnCombatBegan;
        }
    }

    private static void OnCombatSetUp(CombatState state)
    {
        if (!PendingModifiers.TryGetValue(state.RunState, out QuarrelCombatModifier? mod))
            return;

        if (state.Encounter?.Id != mod.EncounterId)
        {
            PendingModifiers.Remove(state.RunState);
            return;
        }

        if (mod.HpApplied)
            return;

        ApplyBatteredHp(state, mod);
        mod.HpApplied = true;
        if (mod.Mode == QuarrelCombatMode.TwigAmbush)
            PendingModifiers.Remove(state.RunState);
    }

    private static void OnCombatBegan(CombatState state)
    {
        if (!PendingModifiers.TryGetValue(state.RunState, out QuarrelCombatModifier? mod))
            return;

        PendingModifiers.Remove(state.RunState);
        if (state.Encounter?.Id != mod.EncounterId || mod.PowersApplied)
            return;

        mod.PowersApplied = true;
        TaskHelper.RunSafely(ApplyStartingPowersAsync(state, mod));
    }

    public static void ApplyBatteredHp(CombatState state, QuarrelCombatModifier mod)
    {
        IReadOnlyList<Creature> enemies = state.Enemies;
        if (enemies.Count == 0)
            return;

        switch (mod.Mode)
        {
            case QuarrelCombatMode.Victor:
                foreach (Creature enemy in enemies)
                    SetScaledHp(enemy, VictorHpPercent);
                break;

            case QuarrelCombatMode.BackUnderdog:
                SetScaledHp(enemies[0], UnderdogFrontHpPercent);
                for (int i = 1; i < enemies.Count; i++)
                    SetScaledHp(enemies[i], UnderdogBackHpPercent);
                break;

            case QuarrelCombatMode.TwigAmbush:
                foreach (Creature enemy in enemies)
                    SetScaledHp(enemy, AmbushHpPercent);
                break;
        }
    }

    public static async Task ApplyStartingPowersAsync(CombatState state, QuarrelCombatModifier mod)
    {
        List<Creature> aliveEnemies = state.Enemies.Where(static e => e.IsAlive).ToList();
        if (aliveEnemies.Count == 0)
            return;

        ThrowingPlayerChoiceContext ctx = new();
        switch (mod.Mode)
        {
            case QuarrelCombatMode.Victor:
                await PowerCmd.Apply<StrengthPower>(ctx, aliveEnemies, mod.VictorStrength, null, null);
                break;

            case QuarrelCombatMode.BackUnderdog:
                await PowerCmd.Apply<VulnerablePower>(ctx, aliveEnemies[0], UnderdogVulnerableAmount, null, null);
                break;
        }
    }

    private static void SetScaledHp(Creature creature, int percent)
    {
        int scaled = Math.Max(1, (int)Math.Round(creature.MaxHp * (percent / 100.0), MidpointRounding.AwayFromZero));
        creature.SetCurrentHpInternal(Math.Min(creature.MaxHp, scaled));
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling)
            return false;
        _settling = true;
        return true;
    }

    private Task WaitForVictorAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;

        Player player = EventOwner;
        IRunState runState = player.RunState;
        bool isHive = IsHiveAct;
        EncounterModel encounter = GetVictorEncounter(runState);
        ArmCombatModifier(runState, encounter.Id, QuarrelCombatMode.Victor, isHive);

        List<Reward> extraRewards = [];
        if (!player.Creature.IsDead)
        {
            int bonusGold = isHive ? HiveVictorBonusGold : OvergrowthVictorBonusGold;
            extraRewards.Add(new GoldReward(bonusGold, bonusGold, player));

            RelicModel pulled = RelicFactory.PullNextRelicFromFront(
                player,
                RelicRarity.Uncommon,
                candidate => player.Relics.All(owned => owned.Id != candidate.Id));
            if (pulled is Circlet)
                extraRewards.Add(new GoldReward(UncommonRelicFallbackGold, UncommonRelicFallbackGold, player));
            else
                extraRewards.Add(new RelicReward(pulled.ToMutable(), player));
        }

        EnterCombatWithoutExitingEvent(encounter, extraRewards, shouldResumeAfterCombat: false);
        return Task.CompletedTask;
    }

    private Task BackUnderdogAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;

        Player player = EventOwner;
        IRunState runState = player.RunState;
        bool isHive = IsHiveAct;
        EncounterModel encounter = GetPairEncounter(runState);
        ArmCombatModifier(runState, encounter.Id, QuarrelCombatMode.BackUnderdog, isHive);

        List<Reward> extraRewards = [];
        if (!player.Creature.IsDead)
        {
            int bonusGold = isHive ? HiveUnderdogBonusGold : OvergrowthUnderdogBonusGold;
            extraRewards.Add(new GoldReward(bonusGold, bonusGold, player));

            PotionModel potion = PotionFactory.CreateRandomPotionOutOfCombat(player, Rng).ToMutable();
            if (Hook.ShouldProcurePotion(runState, player.Creature.CombatState, potion, player))
                extraRewards.Add(new PotionReward(potion, player));
            else
                extraRewards.Add(new GoldReward(PotionBlockedFallbackGold, PotionBlockedFallbackGold, player));
        }

        EnterCombatWithoutExitingEvent(encounter, extraRewards, shouldResumeAfterCombat: false);
        return Task.CompletedTask;
    }

    private async Task LootAndSlipAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        IRunState runState = player.RunState;
        int slipGold = IsHiveAct ? HiveSlipGold : OvergrowthSlipGold;
        if (!player.Creature.IsDead)
            await PlayerCmd.GainGold(slipGold, player);

        if (!RollTwigSnap(runState))
        {
            LocString cleanDesc = L10NLookup($"{Id.Entry}.pages.SLIP_CLEAN.description");
            DynamicVars.AddTo(cleanDesc);
            SetEventFinished(cleanDesc);
            return;
        }

        _settling = false;
        LocString ambushDesc = L10NLookup($"{Id.Entry}.pages.SLIP_AMBUSH.description");
        DynamicVars.AddTo(ambushDesc);
        SetEventState(
            ambushDesc,
            [new EventOption(this, StartTwigAmbushAsync, $"{Id.Entry}.pages.SLIP_AMBUSH.options.FIGHT")]);
    }

    private Task StartTwigAmbushAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;

        IRunState runState = EventOwner.RunState;
        EncounterModel encounter = GetPairEncounter(runState);
        ArmCombatModifier(runState, encounter.Id, QuarrelCombatMode.TwigAmbush, IsHiveAct);
        EnterCombatWithoutExitingEvent(encounter, Array.Empty<Reward>(), shouldResumeAfterCombat: false);
        return Task.CompletedTask;
    }
}
