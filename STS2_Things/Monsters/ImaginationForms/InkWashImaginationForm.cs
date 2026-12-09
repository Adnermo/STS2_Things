using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Cards;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters.ImaginationForms;

/// <summary>
/// Fourth live painting-style form of 想象之兽 (Beast of Imagination):
/// Song-Yuan Freehand Splash-Ink style (【宋元写意泼墨形态】).
///
/// Visual &amp; Mechanical Identity:
///   - Native Spine 4.2 <c>"inkwash"</c> whale skin (charcoal sumi-e ink strokes, flying-white feibai
///     ribs, pale mist washes, and cinnabar artist seal accents) + smooth 60 FPS Song-Yuan mountain-mist
///     corridor, drifting Xuan rice-paper clouds, and capillary ink-bleed radial morph wave.
///   - Washes eligible Attack &amp; Skill cards in Hand via <see cref="ThingsBlankSpace"/> (【留白】),
///     stripping all secondary text, buffs/debuffs, AoE/multi-hit clauses, and suppressing Exhaust
///     so only pure single-target Damage or pure Block remains. Persists across turns until played once!
///
/// Form Cycle (2-move cadence):
///   1. INK_CALLIGRAPHY_MOVE — 1 single master brush_sweep strike + 1 Sloppy Doodle + climax ink sweep VFX + queues 2 (A9+: 3) BlankSpace
///   2. WATERFALL_INK_MOVE   — Heavy starry_deluge single hit + Block + Strength + sumi torrent VFX + switches form AFTER hit!
/// </summary>
public sealed class InkWashImaginationForm : ImaginationBeastFormBase
{
    public const string InkWashFormId = ImaginationCorridorStyleSpec.InkWashStyleId;

    public const string InkCalligraphyMoveId = "INK_CALLIGRAPHY_MOVE";
    public const string CloudBlankMoveId = "CLOUD_BLANK_MOVE";
    public const string WaterfallInkMoveId = "WATERFALL_INK_MOVE";

    private const string InkCalligraphySfx = "event:/sfx/enemy/enemy_attacks/vantom/vantom_inky_lance";
    private const string WaterfallInkSfx = "event:/sfx/enemy/enemy_attacks/waterfall_giant/waterfall_giant_eruption";
    private const string CloudBlankSfx = "event:/sfx/enemy/enemy_attacks/soul_fysh/soul_fysh_intangible";

    public override string FormId => InkWashFormId;
    public override string DisplayKey => "INKWASH";
    public override bool IsOpeningForm => false;
    public override ImaginationCorridorStyleSpec CorridorStyle => ImaginationCorridorStyleSpec.InkWash;

    public static int InkCalligraphyDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 22, 19) + (IsDread() ? 2 : 0);

    public static int InkCalligraphyBlankCount => CloudBlankBlankCount;

    public static int CloudBlankBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 30, 26) + (IsDread() ? 4 : 0);

    public static int CloudBlankStrength => 1;

    public static int CloudBlankBlankCount => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 2);

    public static int WaterfallInkDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 26, 22) + (IsDread() ? 2 : 0);

    public static int WaterfallInkBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 28, 24) + (IsDread() ? 4 : 0);

    public override IEnumerable<string> GetAssetPaths() => base.GetAssetPaths().Concat(
    [
        "res://STS2_Things/animations/monsters/imagination_beast/imagination_beast_inkwash.png",
        ModelDb.Affliction<ThingsBlankSpace>().OverlayPath,
        NBlankSpaceCardOverlay.EffectScenePath,
        NBlankSpaceCardOverlay.WashPanelPath,
        NBlankSpaceCardOverlay.SealZhsPath,
        NBlankSpaceCardOverlay.SealEngPath,
        NBlankSpaceCardOverlay.InkWispPath,
    ]).Concat(NInkWashTheatreStage.AllTheatreAssetPaths);

    public override Task OnEnterFormAsync(ImaginationFormTransitionContext context)
    {
        NCreature? bossNode = ResolveBossNode(context.Boss);
        if (bossNode != null)
        {
            NInkWashBeastTheatreProps.PlayBlankMistVfx(bossNode, count: 14);
        }

        return Task.CompletedTask;
    }

    public override ImaginationFormMoveSet BuildMoveSet(ThingsImaginationBeast boss)
    {
        var inkCalligraphy = new MoveState(
            InkCalligraphyMoveId,
            targets => ExecuteInkCalligraphyMoveAsync(boss, targets),
            new SingleAttackIntent(InkCalligraphyDamage),
            new StatusIntent(1),
            new DebuffIntent());

        var waterfallInk = new MoveState(
            WaterfallInkMoveId,
            targets => ExecuteWaterfallInkMoveAsync(boss, targets),
            new SingleAttackIntent(WaterfallInkDamage),
            new DefendIntent(),
            new BuffIntent());

        return new ImaginationFormMoveSet(
            FormId,
            cycleMoves: [inkCalligraphy, waterfallInk]);
    }

    internal static async Task ExecuteInkCalligraphyMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        ThingsFlowingScribblesPower? scribbles = boss.Creature.GetPower<ThingsFlowingScribblesPower>();
        NCreature? bossNode = ResolveBossNode(boss);
        NCreature? firstTargetNode = ResolveFirstAliveTargetNode(targets);

        await DamageCmd.Attack(InkCalligraphyDamage)
            .FromMonster(boss)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                SfxCmd.Play(InkCalligraphySfx);
                await boss.BeginMotionAsync(
                    ThingsImaginationBeast.BrushSweepTrigger,
                    "brush_sweep",
                    ThingsImaginationBeast.BrushSweepContact);

                NInkWashBeastTheatreProps.PlayInkSweepVfx(bossNode, firstTargetNode, 1);
                NStarryBeastVfx.PlaySonicWaveVfx(bossNode, firstTargetNode, styleMode: 3, beat: 1, isFinaleCannon: false);
                bossNode?.GetNodeOrNull<NInkWashBeastTheatreProps>(NInkWashBeastTheatreProps.NodeName)
                    ?.TriggerPulse(1.28f);
                await boss.AdvanceOpeningPaintStageIfNeededAsync(1, surge: 0.50f, fadeSeconds: 1.8f);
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
            scribbles?.QueuePendingBlankSpacesForAllLivingPlayers(InkCalligraphyBlankCount);
        }

        await boss.FinishMotionAsync("brush_sweep", ThingsImaginationBeast.BrushSweepDuration);
    }

    internal static async Task ExecuteCloudBlankMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        ThingsFlowingScribblesPower? scribbles = boss.Creature.GetPower<ThingsFlowingScribblesPower>();
        NCreature? bossNode = ResolveBossNode(boss);

        SfxCmd.Play(CloudBlankSfx);
        await boss.BeginMotionAsync(
            ThingsImaginationBeast.ManicDraftTrigger,
            "manic_draft",
            ThingsImaginationBeast.ManicDraftRelease);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            bossNode?.GetNodeOrNull<NInkWashBeastTheatreProps>(NInkWashBeastTheatreProps.NodeName)
                ?.TriggerPulse(1.35f);
            if (!await boss.AdvanceOpeningPaintStageIfNeededAsync(3, surge: 0.90f, fadeSeconds: 0.45f))
            {
                scribbles?.TriggerPaintSurgePulse(surge: 0.80f, decaySeconds: 1.5f);
            }

            await CreatureCmd.GainBlock(boss.Creature, CloudBlankBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                boss.Creature,
                CloudBlankStrength,
                boss.Creature,
                null);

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

            NInkWashBeastTheatreProps.PlayBlankMistVfx(bossNode, count: 16);
            await boss.WaitForPoseAsync("manic_draft", 0.96f, 0.36f);
            await boss.CompleteCurrentFormCycleAsync(singleFormSurge: 0.88f);
        }

        await boss.FinishMotionAsync("manic_draft", ThingsImaginationBeast.ManicDraftDuration);
    }

    internal static async Task ExecuteWaterfallInkMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        ThingsFlowingScribblesPower? scribbles = boss.Creature.GetPower<ThingsFlowingScribblesPower>();
        NCreature? bossNode = ResolveBossNode(boss);
        NCreature? firstTargetNode = ResolveFirstAliveTargetNode(targets);

        SfxCmd.Play(WaterfallInkSfx);
        await boss.BeginMotionAsync(
            ThingsImaginationBeast.StarryDelugeTrigger,
            "starry_deluge",
            ThingsImaginationBeast.StarryDelugeCast);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            bossNode?.GetNodeOrNull<NInkWashBeastTheatreProps>(NInkWashBeastTheatreProps.NodeName)
                ?.TriggerPulse(1.45f);
            NInkWashBeastTheatreProps.PlayBlankMistVfx(bossNode, count: 16);
            // Fire finale sonic inhale at cast (0.42s) so the wave erupts dead-on at contact (0.78s)!
            NStarryBeastVfx.PlaySonicWaveVfx(bossNode, firstTargetNode, styleMode: 3, beat: 0, isFinaleCannon: true);
        }

        await boss.WaitForPoseAsync(
            "starry_deluge",
            ThingsImaginationBeast.StarryDelugeContact,
            System.MathF.Max(0.18f, ThingsImaginationBeast.StarryDelugeContact - ThingsImaginationBeast.StarryDelugeCast));

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            if (!await boss.AdvanceOpeningPaintStageIfNeededAsync(3, surge: 0.90f, fadeSeconds: 0.45f))
            {
                scribbles?.TriggerPaintSurgePulse(surge: 0.80f, decaySeconds: 1.5f);
            }
            NInkWashBeastTheatreProps.PlaySumiTorrentVfx(bossNode, firstTargetNode);
            await DamageCmd.Attack(WaterfallInkDamage)
                .FromMonster(boss)
                .WithNoAttackerAnim()
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(null);
        }

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(boss.Creature, WaterfallInkBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                boss.Creature,
                CloudBlankStrength,
                boss.Creature,
                null);
            await boss.WaitForPoseAsync("starry_deluge", 1.45f, 0.34f);
            await boss.CompleteCurrentFormCycleAsync(singleFormSurge: 0.80f);
        }

        await boss.FinishMotionAsync("starry_deluge", ThingsImaginationBeast.StarryDelugeDuration);
    }

    private static NCreature? ResolveBossNode(ThingsImaginationBeast boss)
    {
        if (boss.Creature == null)
            return null;
        return Sts2VersionSeam.GetCreatureNode(boss.Creature) ?? boss.Creature.GetCreatureNode();
    }

    private static NCreature? ResolveFirstAliveTargetNode(IReadOnlyList<Creature> targets)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i].IsAlive)
            {
                return Sts2VersionSeam.GetCreatureNode(targets[i]) ?? targets[i].GetCreatureNode();
            }
        }

        return null;
    }
}
