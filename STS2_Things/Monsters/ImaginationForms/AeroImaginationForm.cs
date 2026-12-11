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
using MegaCrit.Sts2.Core.Models.Powers;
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
/// Fifth live painting-style form of 想象之兽 (Beast of Imagination):
/// Frutiger Aero / Millennium Glossy-Glass Utopia style (【千禧梦核 / Frutiger Aero 形态】).
///
/// Visual &amp; Mechanical Identity:
///   - Native Spine 4.2 <c>"aero"</c> whale skin (glossy turquoise-cyan translucent gel body,
///     sunlit aqua water caustics, lime-aurora fins, and floating iridescent soap bubbles) +
///     smooth 60 FPS Frutiger Aero daylight corridor and soap-bubble radial morph wave.
///   - Grants the Boss the permanent buff <see cref="ThingsPurityPower"/> (【纯净】), causing all
///     duration-based powers on the Boss that automatically decrease by 1 at end of turn to decrease
///     by 3 instead. Remains re-enterable (<see cref="CanEnterForm"/> returns <c>true</c>); on revisits
///     when Purity is already held, Aqua Ripple grants <see cref="VigorPower"/> so its <see cref="BuffIntent"/>
///     is 100% truthful on every visit!
///
/// Form Cycle (2-move cadence):
///   1. AQUA_RIPPLE_MOVE    — 3-hit impasto_tide attack + escalating aqua slash VFX + grants Purity (or Vigor on revisit) with aurora bloom VFX + 1 Sloppy Doodle to Discard
///   2. BUBBLE_CASCADE_MOVE — Heavy starry_deluge single hit + Block + Strength (+ Purity safeguard) + tidal prism VFX + switches form AFTER hit!
/// </summary>
public sealed class AeroImaginationForm : ImaginationBeastFormBase
{
    public const string AeroFormId = ImaginationCorridorStyleSpec.AeroStyleId;

    public const string AquaRippleMoveId = "AQUA_RIPPLE_MOVE";
    public const string GlassAuroraMoveId = "GLASS_AURORA_MOVE";
    public const string BubbleCascadeMoveId = "BUBBLE_CASCADE_MOVE";

    private const string AquaRippleSfx = "event:/sfx/enemy/enemy_attacks/soul_fysh/soul_fysh_wave";
    private const string GlassAuroraSfx = "event:/sfx/characters/defect/defect_glass_channel";
    private const string BubbleCascadeSfx = "event:/sfx/characters/defect/defect_frost_channel";

    public override string FormId => AeroFormId;
    public override string DisplayKey => "AERO";
    public override bool IsOpeningForm => false;
    public override ImaginationCorridorStyleSpec CorridorStyle => ImaginationCorridorStyleSpec.Aero;

    public static int AquaRippleDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 7, 6) + (IsDread() ? 1 : 0);

    public static int AquaRippleRevisitVigor => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 5, 2) + (IsDread() ? 1 : 0);

    public static int GlassAuroraBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 32, 28) + (IsDread() ? 4 : 0);

    public static int GlassAuroraStrength => 1;

    public static int BubbleCascadeDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 25, 22) + (IsDread() ? 2 : 0);

    public static int BubbleCascadeBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 32, 28) + (IsDread() ? 4 : 0);

    public override bool CanEnterForm(ThingsImaginationBeast boss) => true;

    public override IEnumerable<string> GetAssetPaths() => base.GetAssetPaths().Concat(
    [
        "res://STS2_Things/animations/monsters/imagination_beast/imagination_beast_aero.png",
        ModelDb.Power<ThingsPurityPower>().ResolvedBigIconPath,
    ]);

    public override Task OnEnterFormAsync(ImaginationFormTransitionContext context)
    {
        context.Boss.RecordAeroFormEntryPurity(
            context.Boss.TryGetCreature()?.HasPower<ThingsPurityPower>() == true);

        NCreature? bossNode = ResolveBossNode(context.Boss);
        if (bossNode != null)
        {
            NAeroBeastTheatreProps.EnsureAttached(bossNode);
            NAeroBeastTheatreProps.Find(bossNode)?.PlayAuroraBloomVfx();
        }

        return Task.CompletedTask;
    }

    public override void OnEnterFormSync(ThingsImaginationBeast boss, ThingsFlowingScribblesPower? scribblesPower)
    {
        boss.RecordAeroFormEntryPurity(
            boss.TryGetCreature()?.HasPower<ThingsPurityPower>() == true);
    }

    public override Task OnExitFormAsync(ImaginationFormTransitionContext context)
    {
        context.Boss.ClearAeroFormEntryPurity();
        return Task.CompletedTask;
    }

    public override ImaginationFormMoveSet BuildMoveSet(ThingsImaginationBeast boss)
    {
        var aquaRipple = new MoveState(
            AquaRippleMoveId,
            targets => ExecuteAquaRippleMoveAsync(boss, targets),
            new MultiAttackIntent(AquaRippleDamage, ThingsImaginationBeast.ImpastoTideContacts.Length),
            new BuffIntent(),
            new StatusIntent(1));

        var bubbleCascade = new MoveState(
            BubbleCascadeMoveId,
            targets => ExecuteBubbleCascadeMoveAsync(boss, targets),
            new SingleAttackIntent(BubbleCascadeDamage),
            new DefendIntent(),
            new BuffIntent());

        return new ImaginationFormMoveSet(
            FormId,
            cycleMoves: [aquaRipple, bubbleCascade]);
    }

    internal static async Task ExecuteAquaRippleMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        NCreature? bossNode = ResolveBossNode(boss);
        NCreature? firstTargetNode = ResolveFirstAliveTargetNode(targets);

        int strike = 0;
        await DamageCmd.Attack(AquaRippleDamage)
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
                    SfxCmd.Play(AquaRippleSfx);
                    await CreatureCmd.TriggerAnim(boss.Creature, ThingsImaginationBeast.ImpastoTideTrigger, 0f);
                }

                float prev = beat == 0 ? 0f : ThingsImaginationBeast.ImpastoTideContacts[beat - 1];
                float fallback = beat == 0
                    ? ThingsImaginationBeast.ImpastoTideContacts[0]
                    : Mathf.Max(0.16f, ThingsImaginationBeast.ImpastoTideContacts[beat] - prev);
                await boss.WaitForPoseAsync("impasto_tide", ThingsImaginationBeast.ImpastoTideContacts[beat], fallback);

                if (bossNode != null)
                {
                    NAeroBeastTheatreProps.EnsureAttached(bossNode);
                    NAeroBeastTheatreProps.Find(bossNode)?.PlayAquaSlashVfx(beat);
                    NStarryBeastVfx.PlaySonicWaveVfx(bossNode, firstTargetNode, styleMode: 4, beat: beat, isFinaleCannon: false);
                }

                if (beat == 0)
                {
                    await boss.AdvanceOpeningPaintStageIfNeededAsync(1, surge: 0.50f, fadeSeconds: 1.8f);
                }

                if (beat > 0)
                {
                    SfxCmd.Play(AquaRippleSfx);
                }
            })
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            if (bossNode != null)
            {
                NAeroBeastTheatreProps.EnsureAttached(bossNode);
                NAeroBeastTheatreProps.Find(bossNode)?.PlayAuroraBloomVfx();
            }

            if (!boss.Creature.HasPower<ThingsPurityPower>())
            {
                await PowerCmd.Apply<ThingsPurityPower>(
                    new ThrowingPlayerChoiceContext(),
                    boss.Creature,
                    1m,
                    boss.Creature,
                    null);
            }
            else
            {
                // Truthful BuffIntent on revisits: supercharge next attack with Vigor instead of stealth Block!
                await PowerCmd.Apply<VigorPower>(
                    new ThrowingPlayerChoiceContext(),
                    boss.Creature,
                    AquaRippleRevisitVigor,
                    boss.Creature,
                    null);
            }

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

        await boss.FinishMotionAsync("impasto_tide", ThingsImaginationBeast.ImpastoTideDuration);
    }

    internal static async Task ExecuteGlassAuroraMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        ThingsFlowingScribblesPower? scribbles = boss.Creature.GetPower<ThingsFlowingScribblesPower>();
        NCreature? bossNode = ResolveBossNode(boss);

        SfxCmd.Play(GlassAuroraSfx);
        await boss.BeginMotionAsync(
            ThingsImaginationBeast.RewriteSurgeTrigger,
            "rewrite_surge",
            ThingsImaginationBeast.RewriteSurgeRelease);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            if (bossNode != null)
            {
                NAeroBeastTheatreProps.EnsureAttached(bossNode);
                NAeroBeastTheatreProps.Find(bossNode)?.PlayAuroraBloomVfx();
            }
            if (!await boss.AdvanceOpeningPaintStageIfNeededAsync(2, surge: 0.72f, fadeSeconds: 1.8f))
            {
                scribbles?.TriggerPaintSurgePulse(surge: 0.80f, decaySeconds: 1.5f);
            }

            await CreatureCmd.GainBlock(boss.Creature, GlassAuroraBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                boss.Creature,
                GlassAuroraStrength,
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

            if (!boss.Creature.HasPower<ThingsPurityPower>())
            {
                await PowerCmd.Apply<ThingsPurityPower>(
                    new ThrowingPlayerChoiceContext(),
                    boss.Creature,
                    1m,
                    boss.Creature,
                    null);
            }
        }

        await boss.FinishMotionAsync("rewrite_surge", ThingsImaginationBeast.RewriteSurgeDuration);
    }

    internal static async Task ExecuteBubbleCascadeMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        NCreature? bossNode = ResolveBossNode(boss);
        NCreature? firstTargetNode = ResolveFirstAliveTargetNode(targets);

        SfxCmd.Play(BubbleCascadeSfx);
        await boss.BeginMotionAsync(
            ThingsImaginationBeast.StarryDelugeTrigger,
            "starry_deluge",
            ThingsImaginationBeast.StarryDelugeCast);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            if (bossNode != null)
            {
                NAeroBeastTheatreProps.EnsureAttached(bossNode);
                NAeroBeastTheatreProps.Find(bossNode)?.PlayAuroraBloomVfx();
                // Fire finale sonic inhale at cast (0.42s) so the wave erupts dead-on at contact (0.78s)!
                NStarryBeastVfx.PlaySonicWaveVfx(bossNode, firstTargetNode, styleMode: 4, beat: 0, isFinaleCannon: true);
            }
        }

        await boss.WaitForPoseAsync(
            "starry_deluge",
            ThingsImaginationBeast.StarryDelugeContact,
            Mathf.Max(0.18f, ThingsImaginationBeast.StarryDelugeContact - ThingsImaginationBeast.StarryDelugeCast));

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await boss.AdvanceOpeningPaintStageIfNeededAsync(3, surge: 0.90f, fadeSeconds: 0.45f);
            if (bossNode != null)
            {
                Vector2 targetPos = NStarryBeastVfx.ResolveTargetCenter(bossNode, firstTargetNode);
                NAeroBeastTheatreProps.EnsureAttached(bossNode);
                NAeroBeastTheatreProps.Find(bossNode)?.PlayTidalPrismVfx(targetPos);
            }
            await DamageCmd.Attack(BubbleCascadeDamage)
                .FromMonster(boss)
                .WithNoAttackerAnim()
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(null);
        }

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(boss.Creature, BubbleCascadeBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                boss.Creature,
                GlassAuroraStrength,
                boss.Creature,
                null);
            if (!boss.Creature.HasPower<ThingsPurityPower>())
            {
                await PowerCmd.Apply<ThingsPurityPower>(
                    new ThrowingPlayerChoiceContext(),
                    boss.Creature,
                    1m,
                    boss.Creature,
                    null);
            }
            if (bossNode != null)
            {
                NAeroBeastTheatreProps.Find(bossNode)?.PlayAuroraBloomVfx();
            }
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
