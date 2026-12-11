using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Audio;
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
/// Second live painting-style form of 想象之兽 (Beast of Imagination):
/// Dark Vintage Scrapbook Collage / Stop-Motion Paper-Theatre style (【拼贴形态】).
///
/// Visual &amp; Mechanical Identity:
///   - Native Spine 4.2 <c>"collage"</c> whale skin + 7 FPS stop-motion paper-theatre corridor, sky,
///     rotating gears, swinging arch pendulums, pulsing lantern halos, and snipping tailor's scissors!
///   - Pastes torn antique paper scraps (<see cref="ThingsCollaged"/>) onto cards in Hand, temporarily
///     overwriting their playable text &amp; energy cost (0..2); upon play, the paper scraps loosen and
///     flutter downward off the card!
///
/// Form Cycle (2-move cadence):
///   1. SCISSOR_SNIP_MOVE  — 2-hit twin_cleave attack + 1 Sloppy Doodle + vintage cutout scissors snip VFX + queues 2 (A9+: 3) Collage patches
///   2. CUTOUT_REBIND_MOVE — crisp single brush_sweep scissor lunge + Block + Strength + scrap burst VFX + switches form AFTER hit!
/// </summary>
public sealed class CollageImaginationForm : ImaginationBeastFormBase
{
    public const string CollageFormId = ImaginationCorridorStyleSpec.CollageStyleId;

    public const string ScissorSnipMoveId = "SCISSOR_SNIP_MOVE";
    public const string ScrapPatchworkMoveId = "SCRAP_PATCHWORK_MOVE";
    public const string CutoutRebindMoveId = "CUTOUT_REBIND_MOVE";

    private const string ScissorSnipSfx = "event:/sfx/enemy/enemy_attacks/kaiser_crab/kaiser_crab_left_attack_scissor";
    private const string ScrapPatchworkSfx = "event:/sfx/enemy/enemy_attacks/scroll_of_biting/scroll_of_biting_buff";
    private const string CutoutRebindSfx = "event:/sfx/enemy/enemy_attacks/scroll_of_biting/scroll_of_biting_bite_double";

    public override string FormId => CollageFormId;
    public override string DisplayKey => "COLLAGE";
    public override bool IsOpeningForm => false;
    public override ImaginationCorridorStyleSpec CorridorStyle => ImaginationCorridorStyleSpec.Collage;

    public static int ScissorSnipDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 11, 10) + (IsDread() ? 1 : 0);

    public static int ScrapPatchworkBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 28, 24) + (IsDread() ? 4 : 0);

    public static int ScrapPatchworkStrength => 1;

    public static int CutoutRebindDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 26, 22) + (IsDread() ? 2 : 0);

    public static int CutoutRebindBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 30, 26) + (IsDread() ? 4 : 0);

    public override IEnumerable<string> GetAssetPaths() => base.GetAssetPaths().Concat(
    [
        "res://STS2_Things/animations/monsters/imagination_beast/imagination_beast_collage.png",
        ModelDb.Affliction<ThingsCollaged>().OverlayPath,
        NCollagedCardOverlay.EffectScenePath,
        NCollagedCardOverlay.DescPatchAPath,
        NCollagedCardOverlay.DescPatchBPath,
        NCollagedCardOverlay.CostPatchPath,
        NCollagedCardOverlay.CornerScrapPath,
    ]).Concat(NCollageTheatreStage.AllTheatreAssetPaths);

    public override Task OnEnterFormAsync(ImaginationFormTransitionContext context)
    {
        NCreature? bossNode = ResolveBossNode(context.Boss);
        if (bossNode != null)
        {
            NCollageBeastTheatreProps.PlayScrapBurstVfx(bossNode, count: 14);
        }

        return Task.CompletedTask;
    }

    public override ImaginationFormMoveSet BuildMoveSet(ThingsImaginationBeast boss)
    {
        var scissorSnip = new MoveState(
            ScissorSnipMoveId,
            targets => ExecuteScissorSnipMoveAsync(boss, targets),
            new MultiAttackIntent(ScissorSnipDamage, ThingsImaginationBeast.TailSlamContacts.Length),
            new StatusIntent(1),
            new DebuffIntent());

        var cutoutRebind = new MoveState(
            CutoutRebindMoveId,
            targets => ExecuteCutoutRebindMoveAsync(boss, targets),
            new SingleAttackIntent(CutoutRebindDamage),
            new DefendIntent(),
            new BuffIntent());

        return new ImaginationFormMoveSet(
            FormId,
            cycleMoves: [scissorSnip, cutoutRebind]);
    }

    internal static async Task ExecuteScissorSnipMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        ThingsFlowingScribblesPower? scribbles = boss.Creature.GetPower<ThingsFlowingScribblesPower>();
        NCreature? bossNode = ResolveBossNode(boss);
        NCreature? firstTargetNode = ResolveFirstAliveTargetNode(targets);

        int strike = 0;
        await DamageCmd.Attack(ScissorSnipDamage)
            .WithHitCount(ThingsImaginationBeast.TailSlamContacts.Length)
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
                    SfxCmd.Play(ScissorSnipSfx);
                    await CreatureCmd.TriggerAnim(boss.Creature, ThingsImaginationBeast.TwinCleaveTrigger, 0f);
                }

                float prev = beat == 0 ? 0f : ThingsImaginationBeast.TailSlamContacts[beat - 1];
                float fallback = beat == 0
                    ? ThingsImaginationBeast.TailSlamContacts[0]
                    : System.MathF.Max(0.18f, ThingsImaginationBeast.TailSlamContacts[beat] - prev);
                await boss.WaitForPoseAsync("twin_cleave", ThingsImaginationBeast.TailSlamContacts[beat], fallback);

                NCollageBeastTheatreProps.PlayScissorSnipVfx(bossNode, firstTargetNode, beat);
                NStarryBeastVfx.PlaySonicWaveVfx(bossNode, firstTargetNode, styleMode: 1, beat: beat, isFinaleCannon: false);
                bossNode?.GetNodeOrNull<NCollageBeastTheatreProps>(NCollageBeastTheatreProps.NodeName)
                    ?.TriggerPulse(beat == 0 ? 0.95f : 1.25f);
                if (beat == 0)
                {
                    await boss.AdvanceOpeningPaintStageIfNeededAsync(1, surge: 0.50f, fadeSeconds: 1.8f);
                }
                if (beat > 0)
                {
                    SfxCmd.Play(ScissorSnipSfx);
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
            scribbles?.QueuePendingCollagesForAllLivingPlayers(boss.HeavyScribbleCount);
        }

        await boss.FinishMotionAsync("twin_cleave", ThingsImaginationBeast.TailSlamDuration);
    }

    internal static async Task ExecuteScrapPatchworkMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        ThingsFlowingScribblesPower? scribbles = boss.Creature.GetPower<ThingsFlowingScribblesPower>();
        NCreature? bossNode = ResolveBossNode(boss);

        SfxCmd.Play(ScrapPatchworkSfx);
        await boss.BeginMotionAsync(
            ThingsImaginationBeast.ManicDraftTrigger,
            "manic_draft",
            ThingsImaginationBeast.ManicDraftRelease);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            bossNode?.GetNodeOrNull<NCollageBeastTheatreProps>(NCollageBeastTheatreProps.NodeName)
                ?.TriggerPulse(1.30f);
            NCollageBeastTheatreProps.PlayScrapBurstVfx(bossNode, count: 14);
            if (!await boss.AdvanceOpeningPaintStageIfNeededAsync(2, surge: 0.72f, fadeSeconds: 1.8f))
            {
                scribbles?.TriggerPaintSurgePulse(surge: 0.78f, decaySeconds: 1.5f);
            }

            await CreatureCmd.GainBlock(boss.Creature, ScrapPatchworkBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                boss.Creature,
                ScrapPatchworkStrength,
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

            scribbles?.QueuePendingCollagesForAllLivingPlayers(boss.HeavyScribbleCount);
        }

        await boss.FinishMotionAsync("manic_draft", ThingsImaginationBeast.ManicDraftDuration);
    }

    internal static async Task ExecuteCutoutRebindMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        NCreature? bossNode = ResolveBossNode(boss);
        NCreature? firstTargetNode = ResolveFirstAliveTargetNode(targets);

        await DamageCmd.Attack(CutoutRebindDamage)
            .FromMonster(boss)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                SfxCmd.Play(CutoutRebindSfx);
                await boss.BeginMotionAsync(
                    ThingsImaginationBeast.BrushSweepTrigger,
                    "brush_sweep",
                    ThingsImaginationBeast.BrushSweepContact);

                if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                {
                    bossNode?.GetNodeOrNull<NCollageBeastTheatreProps>(NCollageBeastTheatreProps.NodeName)
                        ?.TriggerPulse(1.40f);
                    NCollageBeastTheatreProps.PlayCutoutRebindWaveVfx(bossNode, firstTargetNode);
                    NStarryBeastVfx.PlaySonicWaveVfx(bossNode, firstTargetNode, styleMode: 1, beat: 1, isFinaleCannon: false);
                    await boss.AdvanceOpeningPaintStageIfNeededAsync(3, surge: 0.90f, fadeSeconds: 0.45f);
                }
            })
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(null);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(boss.Creature, CutoutRebindBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                boss.Creature,
                ScrapPatchworkStrength,
                boss.Creature,
                null);
            NCollageBeastTheatreProps.PlayScrapBurstVfx(bossNode, count: 16);
            await boss.WaitForPoseAsync("brush_sweep", 0.94f, 0.36f);
            await boss.CompleteCurrentFormCycleAsync(singleFormSurge: 0.85f);
        }

        await boss.FinishMotionAsync("brush_sweep", ThingsImaginationBeast.BrushSweepDuration);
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
