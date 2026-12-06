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
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Cards;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters.ImaginationForms;

/// <summary>
/// Eighth live painting-style form of 想象之兽 (Beast of Imagination):
/// Documentary Realism / Disenchanted Cold-Sea style (【现实形态 / 现实之兽】).
///
/// Visual &amp; Mechanical Identity:
///   - Climax form triggered on the next player turn start once Boss HP drops to ≤50%
///     (or drawn as the deferred Round-1 finale if Boss stays above 50% HP through all other worlds),
///     and thereafter rotates normally in Round 2+.
///   - On entry, snaps the documentary shutter and grants <see cref="ThingsDisenchantedPower"/> (【祛魅】),
///     non-destructively neutralizing Strength, Dexterity, Focus, Vigor, Vulnerable, Weak, and Frail
///     on ALL creatures for a bare-numbers Act 3 brawl; cleanly lifts <see cref="ThingsDisenchantedPower"/>
///     upon exiting to another form so every original stack resumes immediately.
///
/// Form Cycle (3-move bare-numbers physical cadence):
///   1. REALITY_CRUSH_MOVE  — Heavy tail_slam single hit (18/20 +2 Dread) + Defend (16/20 +3 Dread)
///   2. COLD_TIDE_MOVE      — Twin-cleave 2-hit attack (9/10 ×2 +1 Dread/hit) + 1 Sloppy Doodle to Discard
///   3. ABYSSAL_BREACH_MOVE — Heavy starry_deluge breach hit (22/25 +3 Dread) + Defend (20/24 +4 Dread) -&gt; switches form AFTER hit!
/// </summary>
public sealed class RealismImaginationForm : ImaginationBeastFormBase
{
    public const string RealismFormId = ImaginationCorridorStyleSpec.RealismStyleId;

    public const string RealityCrushMoveId = "REALITY_CRUSH_MOVE";
    public const string ColdTideMoveId = "COLD_TIDE_MOVE";
    public const string AbyssalBreachMoveId = "ABYSSAL_BREACH_MOVE";

    public const int ColdTideHits = 2;

    // All 4 FMOD event paths verified in both v114.0 and v111.1 shipped banks (unique to Realism).
    private const string ShutterLockSfx = "event:/sfx/enemy/enemy_attacks/crossbow_ruby_raider/crossbow_ruby_raider_reload";
    private const string RealityCrushSfx = "event:/sfx/enemy/enemy_attacks/lagavulin_matriarch/lagavulin_matriarch_slam";
    private const string ColdTideSfx = "event:/sfx/enemy/enemy_attacks/waterfall_giant/waterfall_giant_attack_stomp";
    private const string AbyssalBreachSfx = "event:/sfx/enemy/enemy_attacks/the_insatiable/the_insatiable_finisher";

    public override string FormId => RealismFormId;
    public override string DisplayKey => "REALISM";
    public override bool IsOpeningForm => false;
    public override ImaginationCorridorStyleSpec CorridorStyle => ImaginationCorridorStyleSpec.Realism;

    public static int RealityCrushDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 20, 18) + (IsDread() ? 2 : 0);

    public static int RealityCrushBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 20, 16) + (IsDread() ? 3 : 0);

    public static int ColdTideDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 10, 9) + (IsDread() ? 1 : 0);

    public static int AbyssalBreachDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 25, 22) + (IsDread() ? 3 : 0);

    public static int AbyssalBreachBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 24, 20) + (IsDread() ? 4 : 0);

    /// <summary>
    /// Deferred until the ≤50% HP climax trigger (or Round-1 fallback when no other form remains in the bag);
    /// once triggered, rotates normally alongside all other forms in Round 2+.
    /// </summary>
    public override bool CanEnterForm(ThingsImaginationBeast boss) => boss.HasTriggeredRealism;

    public override IEnumerable<string> GetAssetPaths() => base.GetAssetPaths().Concat(
    [
        ModelDb.Power<ThingsDisenchantedPower>().ResolvedBigIconPath,
    ]);

    public override async Task OnEnterFormAsync(ImaginationFormTransitionContext context)
    {
        context.Boss.MarkRealismTriggered();

        if (context.Boss.Creature is { IsAlive: true } creature &&
            !CombatManager.Instance.IsOverOrEnding)
        {
            SfxCmd.Play(ShutterLockSfx);
            NRealismBeastTheatreProps.PlayShutterLockVfx(creature);

            if (!creature.HasPower<ThingsDisenchantedPower>())
            {
                await PowerCmd.Apply<ThingsDisenchantedPower>(
                    new ThrowingPlayerChoiceContext(),
                    creature,
                    1m,
                    creature,
                    null);
            }
        }
    }

    public override void OnEnterFormSync(ThingsImaginationBeast boss, ThingsFlowingScribblesPower? scribblesPower)
    {
        boss.MarkRealismTriggered();
    }

    public override async Task OnExitFormAsync(ImaginationFormTransitionContext context)
    {
        if (context.Boss.Creature is not { IsAlive: true } creature ||
            CombatManager.Instance.IsOverOrEnding ||
            string.Equals(context.TargetForm.FormId, RealismFormId, StringComparison.Ordinal))
        {
            return;
        }

        if (creature.GetPower<ThingsDisenchantedPower>() is { } disenchanted)
        {
            await PowerCmd.Remove(disenchanted);
        }
    }

    public override ImaginationFormMoveSet BuildMoveSet(ThingsImaginationBeast boss)
    {
        var realityCrush = new MoveState(
            RealityCrushMoveId,
            targets => ExecuteRealityCrushMoveAsync(boss, targets),
            new SingleAttackIntent(RealityCrushDamage),
            new DefendIntent());

        var coldTide = new MoveState(
            ColdTideMoveId,
            targets => ExecuteColdTideMoveAsync(boss, targets),
            new MultiAttackIntent(ColdTideDamage, ColdTideHits),
            new StatusIntent(1));

        var abyssalBreach = new MoveState(
            AbyssalBreachMoveId,
            targets => ExecuteAbyssalBreachMoveAsync(boss, targets),
            new SingleAttackIntent(AbyssalBreachDamage),
            new DefendIntent());

        return new ImaginationFormMoveSet(
            FormId,
            cycleMoves: [realityCrush, coldTide, abyssalBreach]);
    }

    internal static async Task ExecuteRealityCrushMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        List<Node2D> targetNodes = ResolveTargetVisualNodes(targets);

        await DamageCmd.Attack(RealityCrushDamage)
            .FromMonster(boss)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                SfxCmd.Play(RealityCrushSfx);
                await boss.BeginMotionAsync(
                    ThingsImaginationBeast.TailSlamTrigger,
                    "tail_slam",
                    ThingsImaginationBeast.TailSlamContacts[0]);
                NRealismBeastTheatreProps.PlayRealismSlamVfx(boss.Creature, targetNodes, isFinaleBreach: false);
                await boss.AdvanceOpeningPaintStageIfNeededAsync(1, surge: 0.50f, fadeSeconds: 1.8f);
            })
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(null);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(boss.Creature, RealityCrushBlock, ValueProp.Move, null);
        }

        await boss.FinishMotionAsync("tail_slam", ThingsImaginationBeast.TailSlamDuration);
    }

    internal static async Task ExecuteColdTideMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        List<Node2D> targetNodes = ResolveTargetVisualNodes(targets);

        int strike = 0;
        await DamageCmd.Attack(ColdTideDamage)
            .WithHitCount(ColdTideHits)
            .FromMonster(boss)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                int beat = strike++ % ThingsImaginationBeast.TailSlamContacts.Length;
                if (beat == 0)
                {
                    if (strike > 1)
                    {
                        await boss.FinishMotionAsync("twin_cleave", ThingsImaginationBeast.TailSlamDuration);
                    }
                    SfxCmd.Play(ColdTideSfx);
                    await CreatureCmd.TriggerAnim(boss.Creature, ThingsImaginationBeast.TwinCleaveTrigger, 0f);
                }

                float prev = beat == 0 ? 0f : ThingsImaginationBeast.TailSlamContacts[beat - 1];
                float fallback = beat == 0
                    ? ThingsImaginationBeast.TailSlamContacts[0]
                    : Mathf.Max(0.18f, ThingsImaginationBeast.TailSlamContacts[beat] - prev);
                await boss.WaitForPoseAsync("twin_cleave", ThingsImaginationBeast.TailSlamContacts[beat], fallback);

                NRealismBeastTheatreProps.PlayRealismTideVfx(boss.Creature, targetNodes, beat);

                if (beat == 0)
                {
                    await boss.AdvanceOpeningPaintStageIfNeededAsync(2, surge: 0.72f, fadeSeconds: 1.8f);
                }

                if (beat > 0)
                {
                    SfxCmd.Play(ColdTideSfx);
                }
            })
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            Creature[] aliveTargets = targets.Where(static c => c.IsAlive).ToArray();
            if (aliveTargets.Length > 0)
            {
                await CardPileCmd.AddToCombatAndPreview<ThingsDoodleCard>(
                    aliveTargets,
                    PileType.Discard,
                    1,
                    null,
                    CardPilePosition.Random);
            }
        }

        await boss.FinishMotionAsync("twin_cleave", ThingsImaginationBeast.TailSlamDuration);
    }

    internal static async Task ExecuteAbyssalBreachMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        List<Node2D> targetNodes = ResolveTargetVisualNodes(targets);

        SfxCmd.Play(AbyssalBreachSfx);
        await boss.BeginMotionAsync(
            ThingsImaginationBeast.StarryDelugeTrigger,
            "starry_deluge",
            ThingsImaginationBeast.StarryDelugeCast);

        await boss.WaitForPoseAsync(
            "starry_deluge",
            ThingsImaginationBeast.StarryDelugeContact,
            Mathf.Max(0.18f, ThingsImaginationBeast.StarryDelugeContact - ThingsImaginationBeast.StarryDelugeCast));

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await boss.AdvanceOpeningPaintStageIfNeededAsync(3, surge: 0.90f, fadeSeconds: 0.45f);
            NRealismBeastTheatreProps.PlayRealismSlamVfx(boss.Creature, targetNodes, isFinaleBreach: true);
            await DamageCmd.Attack(AbyssalBreachDamage)
                .FromMonster(boss)
                .WithNoAttackerAnim()
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(null);
        }

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(boss.Creature, AbyssalBreachBlock, ValueProp.Move, null);
            await boss.WaitForPoseAsync("starry_deluge", 1.16f, 0.38f);
            await boss.CompleteCurrentFormCycleAsync(singleFormSurge: 0.88f);
        }

        await boss.FinishMotionAsync("starry_deluge", ThingsImaginationBeast.StarryDelugeDuration);
    }

    private static List<Node2D> ResolveTargetVisualNodes(IReadOnlyList<Creature> targets)
    {
        List<NCreature> creatureNodes = ThingsImaginationBeast.ResolveAllAliveTargetNodes(targets);
        var result = new List<Node2D>(creatureNodes.Count);
        for (int i = 0; i < creatureNodes.Count; i++)
        {
            Node2D? visualNode = creatureNodes[i].Visuals;
            if (visualNode != null && GodotObject.IsInstanceValid(visualNode))
            {
                result.Add(visualNode);
            }
        }

        return result;
    }
}
