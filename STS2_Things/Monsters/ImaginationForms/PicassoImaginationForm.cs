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
/// Third live painting-style form of 想象之兽 (Beast of Imagination):
/// Pablo Picasso Synthetic Cubism style (【立体主义形态】).
///
/// Visual &amp; Mechanical Identity:
///   - Native Spine 4.2 <c>"picasso"</c> whale skin (high-contrast terracotta vermilion, cadmium yellow,
///     cobalt blue, viridian teal, ivory planes &amp; bold charcoal contours with simultaneous frontal+profile
///     facial geometry) + 9 FPS animated Synthetic Cubism gallery corridor, double-perspective Sun-Moon sky,
///     prismatic Cubist Eye halo, and geometric prism-shatter inside-out morph wave!
///   - Splits playable cards in Hand via <see cref="ThingsDeconstructed"/> (【解构】) into paired 1-cost
///     Retain fragments: Portrait Half (art only, empty geometric canvas description) + Description Half
///     (text only, empty geometric easel portrait). Both produce NO effect when played; once both halves
///     have been played, the exact original card snaps back together directly into Hand!
///
/// Form Cycle (2-move cadence):
///   1. PERSPECTIVE_CLEAVE_MOVE — 3-hit impasto_tide attack + 1 Sloppy Doodle + crossed Cubist cleave prism VFX + queues 1 (A9+: 2) Deconstruction
///   2. PRISM_REFRACT_MOVE      — Heavy starry_deluge single hit + Block + Strength + prism burst VFX + switches form AFTER hit!
/// </summary>
public sealed class PicassoImaginationForm : ImaginationBeastFormBase
{
    public const string PicassoFormId = ImaginationCorridorStyleSpec.PicassoStyleId;

    public const string PerspectiveCleaveMoveId = "PERSPECTIVE_CLEAVE_MOVE";
    public const string CubistFacetMoveId = "CUBIST_FACET_MOVE";
    public const string PrismRefractMoveId = "PRISM_REFRACT_MOVE";

    private const string CubistFacetSfx = "event:/sfx/enemy/enemy_attacks/infested_prisms/infested_prisms_buff";
    private const string PerspectiveCleaveSfx = "event:/sfx/enemy/enemy_attacks/infested_prisms/infested_prisms_attack_spin";
    private const string PrismRefractSfx = "event:/sfx/enemy/enemy_attacks/infested_prisms/infested_prisms_attack";

    public override string FormId => PicassoFormId;
    public override string DisplayKey => "PICASSO";
    public override bool IsOpeningForm => false;
    public override ImaginationCorridorStyleSpec CorridorStyle => ImaginationCorridorStyleSpec.Picasso;

    public static int PerspectiveCleaveDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 7, 6) + (IsDread() ? 1 : 0);

    public static int CubistFacetBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 28, 24) + (IsDread() ? 4 : 0);

    public static int CubistFacetStrength => 1;

    public static int CubistFacetDeconstructCount => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 2, 1);

    public static int PrismRefractDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 23, 20) + (IsDread() ? 2 : 0);

    public static int PrismRefractBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 28, 24) + (IsDread() ? 4 : 0);

    public override IEnumerable<string> GetAssetPaths() => base.GetAssetPaths().Concat(
    [
        "res://STS2_Things/animations/monsters/imagination_beast/imagination_beast_picasso.png",
        ModelDb.Affliction<ThingsDeconstructed>().OverlayPath,
        NDeconstructedCardOverlay.EffectScenePath,
        NDeconstructedCardOverlay.DescVoidPath,
        NDeconstructedCardOverlay.PortraitVoidPath,
        NDeconstructedCardOverlay.CostBadgePath,
        NDeconstructedCardOverlay.CornerShardPath,
    ]).Concat(NPicassoTheatreStage.AllTheatreAssetPaths);

    public override Task OnEnterFormAsync(ImaginationFormTransitionContext context)
    {
        NCreature? bossNode = ResolveBossNode(context.Boss);
        if (bossNode != null)
        {
            NPicassoBeastTheatreProps.PlayPrismBurstVfx(bossNode, count: 14);
        }

        return Task.CompletedTask;
    }

    public override ImaginationFormMoveSet BuildMoveSet(ThingsImaginationBeast boss)
    {
        var perspectiveCleave = new MoveState(
            PerspectiveCleaveMoveId,
            targets => ExecutePerspectiveCleaveMoveAsync(boss, targets),
            new MultiAttackIntent(PerspectiveCleaveDamage, ThingsImaginationBeast.ImpastoTideContacts.Length),
            new StatusIntent(1),
            new DebuffIntent());

        var prismRefract = new MoveState(
            PrismRefractMoveId,
            targets => ExecutePrismRefractMoveAsync(boss, targets),
            new SingleAttackIntent(PrismRefractDamage),
            new DefendIntent(),
            new BuffIntent());

        return new ImaginationFormMoveSet(
            FormId,
            cycleMoves: [perspectiveCleave, prismRefract]);
    }

    internal static async Task ExecutePerspectiveCleaveMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        ThingsFlowingScribblesPower? scribbles = boss.Creature.GetPower<ThingsFlowingScribblesPower>();
        NCreature? bossNode = ResolveBossNode(boss);
        NCreature? firstTargetNode = ResolveFirstAliveTargetNode(targets);

        int strike = 0;
        await DamageCmd.Attack(PerspectiveCleaveDamage)
            .WithHitCount(ThingsImaginationBeast.ImpastoTideContacts.Length)
            .FromMonster(boss)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                int beat = strike++ % ThingsImaginationBeast.ImpastoTideContacts.Length;
                if (beat == 0)
                {
                    if (strike > 1)
                    {
                        await boss.FinishMotionAsync("impasto_tide", ThingsImaginationBeast.ImpastoTideDuration);
                    }
                    SfxCmd.Play(PerspectiveCleaveSfx);
                    await CreatureCmd.TriggerAnim(boss.Creature, ThingsImaginationBeast.ImpastoTideTrigger, 0f);
                }

                float prev = beat == 0 ? 0f : ThingsImaginationBeast.ImpastoTideContacts[beat - 1];
                float fallback = beat == 0
                    ? ThingsImaginationBeast.ImpastoTideContacts[0]
                    : System.MathF.Max(0.16f, ThingsImaginationBeast.ImpastoTideContacts[beat] - prev);
                await boss.WaitForPoseAsync("impasto_tide", ThingsImaginationBeast.ImpastoTideContacts[beat], fallback);

                NPicassoBeastTheatreProps.PlayPerspectiveCleaveVfx(bossNode, firstTargetNode, beat);
                NStarryBeastVfx.PlaySonicWaveVfx(bossNode, firstTargetNode, styleMode: 2, beat: beat, isFinaleCannon: false);
                bossNode?.GetNodeOrNull<NPicassoBeastTheatreProps>(NPicassoBeastTheatreProps.NodeName)
                    ?.TriggerPulse(beat == 0 ? 0.95f : (beat == 1 ? 1.15f : 1.35f));
                if (beat == 0)
                {
                    await boss.AdvanceOpeningPaintStageIfNeededAsync(1, surge: 0.50f, fadeSeconds: 1.8f);
                }
                if (beat > 0)
                {
                    SfxCmd.Play(PerspectiveCleaveSfx);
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
            scribbles?.QueuePendingDeconstructionsForAllLivingPlayers(CubistFacetDeconstructCount);
        }

        await boss.FinishMotionAsync("impasto_tide", ThingsImaginationBeast.ImpastoTideDuration);
    }

    internal static async Task ExecuteCubistFacetMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        ThingsFlowingScribblesPower? scribbles = boss.Creature.GetPower<ThingsFlowingScribblesPower>();
        NCreature? bossNode = ResolveBossNode(boss);

        SfxCmd.Play(CubistFacetSfx);
        await boss.BeginMotionAsync(
            ThingsImaginationBeast.RewriteSurgeTrigger,
            "rewrite_surge",
            ThingsImaginationBeast.RewriteSurgeRelease);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            bossNode?.GetNodeOrNull<NPicassoBeastTheatreProps>(NPicassoBeastTheatreProps.NodeName)
                ?.TriggerPulse(1.35f);
            NPicassoBeastTheatreProps.PlayPrismBurstVfx(bossNode, count: 14);
            if (!await boss.AdvanceOpeningPaintStageIfNeededAsync(1, surge: 0.50f, fadeSeconds: 1.8f))
            {
                scribbles?.TriggerPaintSurgePulse(surge: 0.80f, decaySeconds: 1.5f);
            }

            await CreatureCmd.GainBlock(boss.Creature, CubistFacetBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                boss.Creature,
                CubistFacetStrength,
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

            scribbles?.QueuePendingDeconstructionsForAllLivingPlayers(CubistFacetDeconstructCount);
        }

        await boss.FinishMotionAsync("rewrite_surge", ThingsImaginationBeast.RewriteSurgeDuration);
    }

    internal static async Task ExecutePrismRefractMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        NCreature? bossNode = ResolveBossNode(boss);
        NCreature? firstTargetNode = ResolveFirstAliveTargetNode(targets);

        SfxCmd.Play(PrismRefractSfx);
        await boss.BeginMotionAsync(
            ThingsImaginationBeast.StarryDelugeTrigger,
            "starry_deluge",
            ThingsImaginationBeast.StarryDelugeCast);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            bossNode?.GetNodeOrNull<NPicassoBeastTheatreProps>(NPicassoBeastTheatreProps.NodeName)
                ?.TriggerPulse(1.45f);
            NPicassoBeastTheatreProps.PlayPrismBurstVfx(bossNode, count: 16);
            // Fire finale sonic inhale at cast (0.42s) so the beam erupts right on contact (0.78s)!
            NStarryBeastVfx.PlaySonicWaveVfx(bossNode, firstTargetNode, styleMode: 2, beat: 0, isFinaleCannon: true);
        }

        await boss.WaitForPoseAsync(
            "starry_deluge",
            ThingsImaginationBeast.StarryDelugeContact,
            System.MathF.Max(0.18f, ThingsImaginationBeast.StarryDelugeContact - ThingsImaginationBeast.StarryDelugeCast));

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await boss.AdvanceOpeningPaintStageIfNeededAsync(3, surge: 0.90f, fadeSeconds: 0.45f);
            NPicassoBeastTheatreProps.PlayPrismRefractLanceVfx(bossNode, firstTargetNode);
            await DamageCmd.Attack(PrismRefractDamage)
                .FromMonster(boss)
                .WithNoAttackerAnim()
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(null);
        }

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(boss.Creature, PrismRefractBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                boss.Creature,
                CubistFacetStrength,
                boss.Creature,
                null);
            await boss.WaitForPoseAsync("starry_deluge", 1.14f, 0.36f);
            await boss.CompleteCurrentFormCycleAsync(singleFormSurge: 0.88f);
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
