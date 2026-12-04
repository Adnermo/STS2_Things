using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Act 1A Overgrowth-exclusive shared deductive puzzle event: 「三只说谎的乌鸦 / Three Lying Crows」.
/// Procedurally generates a mathematically verified "EXACTLY ONE crow tells the truth" 3-bowl riddle
/// across 18 canonical templates x 6 bowl permutations x 6 speaker orders (= 648 distinct puzzles).
/// - Relic bowl: each alive player obtains 1 Rare Relic (fallback +150 Gold).
/// - Gold bowl: each alive player gains 110 Gold.
/// - Trap bowl: triggers a shared Overgrowth ambush combat (<see cref="NibbitsNormal"/>).
/// - SHOO_CROWS: safe 30 Gold exit without guessing.
/// </summary>
public sealed class ThingsThreeLyingCrows : ThingsEventModel
{
    public const int GoldBowlReward = 110;
    public const int ShooGoldReward = 30;
    public const int RelicFallbackGold = 150;

    public enum BowlItem
    {
        Relic = 0,
        Gold = 1,
        Trap = 2,
    }

    public readonly record struct CrowStatement(int BowlIndex, BowlItem Item, bool IsNegated)
    {
        public bool Evaluate(BowlItem[] assignment) =>
            IsNegated ? assignment[BowlIndex] != Item : assignment[BowlIndex] == Item;
    }

    private readonly record struct CanonicalClue(int CanonicalBowl, BowlItem Item, bool IsNegated);

    // Every triple below has been exhaustively verified over all 3! = 6 permutations to yield
    // (Relic@0, Gold@1, Trap@2) as the UNIQUE assignment where EXACTLY 1 statement is true.
    private static readonly CanonicalClue[][] VerifiedTemplates =
    [
        // 6 ultra-crisp single-NOT templates
        [new(0, BowlItem.Gold, false), new(0, BowlItem.Trap, true), new(1, BowlItem.Trap, false)],
        [new(0, BowlItem.Gold, false), new(2, BowlItem.Relic, false), new(2, BowlItem.Gold, true)],
        [new(0, BowlItem.Gold, true), new(0, BowlItem.Trap, false), new(2, BowlItem.Gold, false)],
        [new(0, BowlItem.Trap, false), new(1, BowlItem.Relic, false), new(1, BowlItem.Trap, true)],
        [new(1, BowlItem.Relic, false), new(2, BowlItem.Relic, true), new(2, BowlItem.Gold, false)],
        [new(1, BowlItem.Relic, true), new(1, BowlItem.Trap, false), new(2, BowlItem.Relic, false)],
        // 12 double-NOT templates for high variety across runs
        [new(0, BowlItem.Relic, true), new(0, BowlItem.Gold, false), new(1, BowlItem.Trap, true)],
        [new(0, BowlItem.Relic, true), new(0, BowlItem.Trap, false), new(2, BowlItem.Gold, true)],
        [new(0, BowlItem.Relic, true), new(1, BowlItem.Relic, false), new(2, BowlItem.Gold, true)],
        [new(0, BowlItem.Relic, true), new(1, BowlItem.Trap, true), new(2, BowlItem.Relic, false)],
        [new(0, BowlItem.Gold, false), new(1, BowlItem.Gold, true), new(2, BowlItem.Relic, true)],
        [new(0, BowlItem.Gold, true), new(1, BowlItem.Trap, false), new(2, BowlItem.Trap, true)],
        [new(0, BowlItem.Gold, true), new(2, BowlItem.Relic, false), new(2, BowlItem.Trap, true)],
        [new(0, BowlItem.Trap, false), new(1, BowlItem.Relic, true), new(2, BowlItem.Trap, true)],
        [new(0, BowlItem.Trap, true), new(1, BowlItem.Relic, false), new(1, BowlItem.Gold, true)],
        [new(0, BowlItem.Trap, true), new(1, BowlItem.Gold, true), new(2, BowlItem.Gold, false)],
        [new(1, BowlItem.Relic, true), new(2, BowlItem.Gold, false), new(2, BowlItem.Trap, true)],
        [new(1, BowlItem.Gold, true), new(1, BowlItem.Trap, false), new(2, BowlItem.Relic, true)],
    ];

    private static readonly int[][] Permutations3 =
    [
        [0, 1, 2],
        [0, 2, 1],
        [1, 0, 2],
        [1, 2, 0],
        [2, 0, 1],
        [2, 1, 0],
    ];

    private BowlItem[] _bowls = [BowlItem.Relic, BowlItem.Gold, BowlItem.Trap];
    private CrowStatement[] _statements = [];
    private int _truthfulCrowIndex;
    private bool _puzzleGenerated;
    private bool _settling;

    public override bool IsShared => true;

    public int RelicBowlIndex => Array.IndexOf(_bowls, BowlItem.Relic);

    public int GoldBowlIndex => Array.IndexOf(_bowls, BowlItem.Gold);

    public int TrapBowlIndex => Array.IndexOf(_bowls, BowlItem.Trap);

    public int TruthfulCrowIndex => _truthfulCrowIndex;

    public IReadOnlyList<CrowStatement> Statements => _statements;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _bowls = [BowlItem.Relic, BowlItem.Gold, BowlItem.Trap];
        _statements = [];
        _truthfulCrowIndex = 0;
        _puzzleGenerated = false;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("GoldReward", GoldBowlReward),
        new GoldVar("ShooGold", ShooGoldReward),
        new StringVar("Crow1Line"),
        new StringVar("Crow2Line"),
        new StringVar("Crow3Line"),
        new StringVar("ChosenBowl"),
        new StringVar("TruthfulCrow"),
        new StringVar("RelicBowl"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Act is Overgrowth
        && runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "LIFT_GOLD", "LIFT_SILVER", "LIFT_COPPER", "SHOO_CROWS");

    public override void OnRoomEnter()
    {
        base.OnRoomEnter();
        if (Node?.GetNodeOrNull<Control>("%EventDescription") is { } description)
            description.CustomMinimumSize = new Vector2(description.CustomMinimumSize.X, 176f);
    }

    public static (BowlItem[] Bowls, CrowStatement[] Statements, int TruthfulCrow) GeneratePuzzle(ulong seed, int salt)
    {
        Rng rng = new(seed, $"three_lying_crows_{salt}");
        int[] bowlMap = Permutations3[rng.NextInt(Permutations3.Length)];
        int templateIdx = rng.NextInt(VerifiedTemplates.Length);
        int[] speakerPerm = Permutations3[rng.NextInt(Permutations3.Length)];

        // bowlMap[canonicalIndex] -> physical bowl index (0=Gold, 1=Silver, 2=Copper)
        BowlItem[] bowls = new BowlItem[3];
        bowls[bowlMap[0]] = BowlItem.Relic;
        bowls[bowlMap[1]] = BowlItem.Gold;
        bowls[bowlMap[2]] = BowlItem.Trap;

        CanonicalClue[] template = VerifiedTemplates[templateIdx];
        CrowStatement[] statements = new CrowStatement[3];
        int truthfulCrow = 0;
        for (int crow = 0; crow < 3; crow++)
        {
            CanonicalClue clue = template[speakerPerm[crow]];
            CrowStatement st = new(bowlMap[clue.CanonicalBowl], clue.Item, clue.IsNegated);
            statements[crow] = st;
            if (st.Evaluate(bowls))
                truthfulCrow = crow;
        }

        return (bowls, statements, truthfulCrow);
    }

    /// <summary>
    /// Exhaustively checks all 6 bowl assignments and returns how many satisfy "exactly 1 crow tells the truth".
    /// Used by automated regression probes to guarantee 100% unique solvability.
    /// </summary>
    public static int CountValidSolutions(IReadOnlyList<CrowStatement> statements, out BowlItem[]? uniqueSolution)
    {
        int count = 0;
        uniqueSolution = null;
        BowlItem[] items = [BowlItem.Relic, BowlItem.Gold, BowlItem.Trap];
        foreach (int[] perm in Permutations3)
        {
            BowlItem[] candidate = [items[perm[0]], items[perm[1]], items[perm[2]]];
            int truths = 0;
            for (int i = 0; i < statements.Count; i++)
            {
                if (statements[i].Evaluate(candidate))
                    truths++;
            }

            if (truths == 1)
            {
                count++;
                uniqueSolution = candidate;
            }
        }

        return count;
    }

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        if (!isPreFinished)
            EnsurePuzzleGenerated();
        return Task.CompletedTask;
    }

    public override void CalculateVars()
    {
        if (Owner == null)
            return;
        EnsurePuzzleGenerated();
    }

    private void EnsurePuzzleGenerated()
    {
        if (Owner == null)
            return;

        if (!_puzzleGenerated)
        {
            _puzzleGenerated = true;
            IRunState runState = EventOwner.RunState;
            int row = runState.CurrentMapCoord?.row ?? 0;
            int col = runState.CurrentMapCoord?.col ?? 0;
            int salt = runState.CurrentActIndex * 10000 + runState.TotalFloor * 100 + row * 10 + col;
            (_bowls, _statements, _truthfulCrowIndex) = GeneratePuzzle(runState.Rng.Seed, salt);
        }

        SyncVars();
    }

    private string GetBowlName(int bowlIndex)
    {
        string key = bowlIndex switch
        {
            0 => "GOLD",
            1 => "SILVER",
            _ => "COPPER",
        };
        return L10NLookup($"{Id.Entry}.bowls.{key}").GetFormattedText();
    }

    private string GetCrowName(int crowIndex)
    {
        string key = crowIndex switch
        {
            0 => "LEFT",
            1 => "CENTER",
            _ => "RIGHT",
        };
        return L10NLookup($"{Id.Entry}.crows.{key}").GetFormattedText();
    }

    private string FormatStatement(CrowStatement st)
    {
        string itemKey = st.Item switch
        {
            BowlItem.Relic => "RELIC",
            BowlItem.Gold => "GOLD",
            _ => "TRAP",
        };
        string form = st.IsNegated ? "NOT" : "IS";
        LocString loc = L10NLookup($"{Id.Entry}.clues.{itemKey}_{form}");
        loc.Add(new StringVar("Bowl", GetBowlName(st.BowlIndex)));
        return loc.GetFormattedText();
    }

    private void SyncVars()
    {
        if (_statements.Length == 3)
        {
            ((StringVar)DynamicVars["Crow1Line"]).StringValue = FormatStatement(_statements[0]);
            ((StringVar)DynamicVars["Crow2Line"]).StringValue = FormatStatement(_statements[1]);
            ((StringVar)DynamicVars["Crow3Line"]).StringValue = FormatStatement(_statements[2]);
        }

        ((StringVar)DynamicVars["TruthfulCrow"]).StringValue = GetCrowName(_truthfulCrowIndex);
        ((StringVar)DynamicVars["RelicBowl"]).StringValue = GetBowlName(RelicBowlIndex);
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        EnsurePuzzleGenerated();
        return
        [
            new EventOption(this, () => LiftBowlAsync(0), InitialOptionKey("LIFT_GOLD")),
            new EventOption(this, () => LiftBowlAsync(1), InitialOptionKey("LIFT_SILVER")),
            new EventOption(this, () => LiftBowlAsync(2), InitialOptionKey("LIFT_COPPER")),
            new EventOption(this, ShooCrowsAsync, InitialOptionKey("SHOO_CROWS")),
        ];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling)
            return false;
        _settling = true;
        return true;
    }

    private async Task LiftBowlAsync(int bowlIndex)
    {
        if (!BeginSettlement())
            return;

        EnsurePuzzleGenerated();
        ((StringVar)DynamicVars["ChosenBowl"]).StringValue = GetBowlName(bowlIndex);

        BowlItem item = _bowls[bowlIndex];
        switch (item)
        {
            case BowlItem.Relic:
                if (!EventOwner.Creature.IsDead)
                {
                    RelicModel pulled = RelicFactory.PullNextRelicFromFront(
                        EventOwner,
                        RelicRarity.Rare,
                        candidate => EventOwner.Relics.All(owned => owned.Id != candidate.Id));
                    if (pulled is Circlet)
                        await PlayerCmd.GainGold(RelicFallbackGold, EventOwner);
                    else
                        await RelicCmd.Obtain(pulled.ToMutable(), EventOwner);
                }
                Finish("FOUND_RELIC");
                break;

            case BowlItem.Gold:
                if (!EventOwner.Creature.IsDead)
                    await PlayerCmd.GainGold(GoldBowlReward, EventOwner);
                Finish("FOUND_GOLD");
                break;

            default:
                // Trap bowl: pause cleanly on a shared ambush reveal page before entering combat
                // so players see which crow told the truth and why the trap sprang!
                _settling = false;
                LocString trapDesc = L10NLookup($"{Id.Entry}.pages.FOUND_TRAP.description");
                DynamicVars.AddTo(trapDesc);
                SetEventState(
                    trapDesc,
                    [new EventOption(this, StartAmbushCombatAsync, $"{Id.Entry}.pages.FOUND_TRAP.options.FIGHT")]);
                break;
        }
    }

    private Task StartAmbushCombatAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;

        EnterCombatWithoutExitingEvent<NibbitsNormal>(Array.Empty<Reward>(), shouldResumeAfterCombat: false);
        return Task.CompletedTask;
    }

    private async Task ShooCrowsAsync()
    {
        if (!BeginSettlement())
            return;

        if (!EventOwner.Creature.IsDead)
            await PlayerCmd.GainGold(ShooGoldReward, EventOwner);

        Finish("SHOO_CROWS");
    }

    private void Finish(string pageKey)
    {
        SyncVars();
        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }
}
