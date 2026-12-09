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
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Cards;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters.ImaginationForms;

/// <summary>
/// Sixth live painting-style form of 想象之兽 (Beast of Imagination):
/// Gothic Stained-Glass × Illuminated Manuscript × Victorian Wunderkammer Maximalism style (【极繁主义形态】).
///
/// Visual &amp; Mechanical Identity:
///   - Native Spine 4.2 <c>"maximalist"</c> whale skin (burnished antique gold-leaf filigree, ruby-emerald-amethyst
///     stained-glass panels, and rococo Wunderkammer ornaments) + smooth 60 FPS gilded corridor and kaleidoscope
///     rose-window radial morph wave.
///   - ZERO player hand-card afflictions; instead embodies visual and mechanical maximalism by granting
///     <see cref="ThingsMaximalismPower"/> (【极繁主义】) upon entry and piling core enemy-safe hoard Buffs,
///     guaranteed <see cref="SlipperyPower"/> (3, scaling natively in multiplayer), and 3 mutually-exclusive
///     deterministic Wunderkammer monster curiosities (vanilla reactive defense, vanilla escalation/guard,
///     and <c>STS2_Things</c> Act 1–3 cameos) onto the Boss so every visible power icon on its HP bar
///     directly amplifies its Attack damage and Move Block! Remains re-enterable (<see cref="CanEnterForm"/>
///     returns <c>true</c>); upon exiting to another form, <see cref="OnExitFormAsync"/> dissolves all
///     transient hoard and curiosity buffs in one synchronized beat and distills them into permanent Strength.
///
/// Form Cycle (2-move cadence):
///   1. GILDED_MENAGERIE_MOVE    — 2-hit tail_slam attack + gilded pulse VFX + grants exact-scaled Plating, Thorns, Regen, Artifact, Blur(1), Vigor, guaranteed Slippery(3, native MP scaling), and 3 mutually-exclusive RNG monster curiosities + 1 Sloppy Doodle to Discard
///   2. KALEIDOSCOPE_FINALE_MOVE — Heavy starry_deluge single hit + Block (supercharged by Maximalism + Vigor) -&gt; switches form AFTER hit (distilling +1 / A9+: +2 permanent Strength)!
/// </summary>
public sealed class MaximalistImaginationForm : ImaginationBeastFormBase
{
    public const string MaximalistFormId = ImaginationCorridorStyleSpec.MaximalistStyleId;

    public const string GildedMenagerieMoveId = "GILDED_MENAGERIE_MOVE";
    public const string WunderkammerHoardMoveId = "WUNDERKAMMER_HOARD_MOVE";
    public const string KaleidoscopeFinaleMoveId = "KALEIDOSCOPE_FINALE_MOVE";

    public const int GildedSlashHits = 2;

    private const string GildedMenagerieSfx = "event:/sfx/characters/regent/regent_sovereign_blade";
    private const string WunderkammerHoardSfx = "event:/sfx/characters/regent/regent_forge";
    private const string KaleidoscopeFinaleSfx = "event:/sfx/characters/regent/regent_guiding_star";

    public override string FormId => MaximalistFormId;
    public override string DisplayKey => "MAXIMALIST";
    public override bool IsOpeningForm => false;
    public override ImaginationCorridorStyleSpec CorridorStyle => ImaginationCorridorStyleSpec.Maximalist;

    public static int GildedMenagerieDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 8, 7) + (IsDread() ? 1 : 0);

    public static int MenageriePlating => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 4, 3);

    /// <summary>
    /// Vanilla enemy <see cref="PlatingPower"/> decrements by <c>RunState.Players.Count</c> at each enemy turn start,
    /// so floor the exact applied stacks at <c>playersCount + 1</c> to avoid 1-turn evaporation in 3P/4P/8P co-op.
    /// </summary>
    public static int GetEffectiveMenageriePlating(int playerCount) =>
        System.Math.Max(MenageriePlating, System.Math.Max(1, playerCount) + 1);

    public static int MenagerieThorns => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 2);

    public static int MenagerieRegen => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 4, 3);

    public static int MenagerieArtifact => 1;

    public static int MenagerieSlippery => 3;

    public static int CuriosityEnrage => 1;

    public static int CuriosityCurlUp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 12, 10);

    public static int CuriositySkittish => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 10, 8);

    public static int CuriositySuck => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 2, 1);

    public static int CuriosityTerritorial => 1;

    public static int CuriosityHardToKill => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 20, 22);

    public static int CuriosityBoilingShell => 1;

    public static int CuriosityTotalEclipse => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 4, 3);

    public static int CuriosityInvertedSuspend => 1;

    public static int CuriosityScaleUp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 15, 10);

    public static int WunderkammerHoardBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 16, 14) + (IsDread() ? 3 : 0);

    public static int HoardStrength => 1;

    public static int HoardBlur => 1;

    public static int HoardVigor => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 5, 3);

    public static int KaleidoscopeFinaleDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 17, 14) + (IsDread() ? 2 : 0);

    public static int KaleidoscopeFinaleBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 16, 12) + (IsDread() ? 3 : 0);

    public static int HoardDistillStrength => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 2, 1);

    public override bool CanEnterForm(ThingsImaginationBeast boss) => true;

    public override IEnumerable<string> GetAssetPaths() => base.GetAssetPaths().Concat(
    [
        "res://STS2_Things/animations/monsters/imagination_beast/imagination_beast_maximalist.png",
        ModelDb.Power<ThingsMaximalismPower>().ResolvedBigIconPath,
        ModelDb.Power<PlatingPower>().ResolvedBigIconPath,
        ModelDb.Power<ThornsPower>().ResolvedBigIconPath,
        ModelDb.Power<RegenPower>().ResolvedBigIconPath,
        ModelDb.Power<ArtifactPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<BlurPower>().ResolvedBigIconPath,
        ModelDb.Power<VigorPower>().ResolvedBigIconPath,
        ModelDb.Power<SlipperyPower>().ResolvedBigIconPath,
        ModelDb.Power<EnragePower>().ResolvedBigIconPath,
        ModelDb.Power<CurlUpPower>().ResolvedBigIconPath,
        ModelDb.Power<SkittishPower>().ResolvedBigIconPath,
        ModelDb.Power<SuckPower>().ResolvedBigIconPath,
        ModelDb.Power<TerritorialPower>().ResolvedBigIconPath,
        ModelDb.Power<HardToKillPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsBoilingShellPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsTotalEclipsePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsInvertedSuspendPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsScaleUpPower>().ResolvedBigIconPath,
    ]);

    public override async Task OnEnterFormAsync(ImaginationFormTransitionContext context)
    {
        NCreature? bossNode = ResolveBossNode(context.Boss);
        if (bossNode != null)
        {
            NMaximalistBeastTheatreProps.EnsureAttached(bossNode);
            NMaximalistBeastTheatreProps.Find(bossNode)?.PlayHoardBloomVfx();
        }

        // Grant ThingsMaximalismPower immediately on entry so M1 (Gilded Menagerie) already hits
        // with the signature Maximalist power-count amplification!
        if (context.Boss.Creature is { IsAlive: true } creature &&
            !CombatManager.Instance.IsOverOrEnding &&
            !creature.HasPower<ThingsMaximalismPower>())
        {
            await PowerCmd.Apply<ThingsMaximalismPower>(
                new ThrowingPlayerChoiceContext(),
                creature,
                1m,
                creature,
                null);
        }
    }

    public override async Task OnExitFormAsync(ImaginationFormTransitionContext context)
    {
        if (context.Boss.Creature is not { IsAlive: true } creature ||
            CombatManager.Instance.IsOverOrEnding ||
            string.Equals(context.TargetForm.FormId, MaximalistFormId, System.StringComparison.Ordinal))
        {
            return;
        }

        // Synchronized single-beat dissolve of all transient Maximalist hoard & curiosity powers (avoids
        // sequential PowerCmd.Remove wait pauses that froze combat for ~3.0s mid-morph!).
        List<PowerModel> removed = [];
        TryCollectTransientHoardPower<ThingsMaximalismPower>(creature, removed);
        TryCollectTransientHoardPower<RitualPower>(creature, removed);
        TryCollectTransientHoardPower<BlurPower>(creature, removed);
        TryCollectTransientHoardPower<VigorPower>(creature, removed);
        TryCollectTransientHoardPower<PlatingPower>(creature, removed);
        TryCollectTransientHoardPower<ThornsPower>(creature, removed);
        TryCollectTransientHoardPower<RegenPower>(creature, removed);
        TryCollectTransientHoardPower<ArtifactPower>(creature, removed);
        TryCollectTransientHoardPower<SlipperyPower>(creature, removed);
        TryCollectTransientHoardPower<EnragePower>(creature, removed);
        TryCollectTransientHoardPower<CurlUpPower>(creature, removed);
        TryCollectTransientHoardPower<SkittishPower>(creature, removed);
        TryCollectTransientHoardPower<SuckPower>(creature, removed);
        TryCollectTransientHoardPower<TerritorialPower>(creature, removed);
        TryCollectTransientHoardPower<HardToKillPower>(creature, removed);
        TryCollectTransientHoardPower<ThingsBoilingShellPower>(creature, removed);
        TryCollectTransientHoardPower<ThingsTotalEclipsePower>(creature, removed);
        TryCollectTransientHoardPower<ThingsInvertedSuspendPower>(creature, removed);
        TryCollectTransientHoardPower<ThingsScaleUpPower>(creature, removed);

        if (removed.Count > 0)
        {
            foreach (PowerModel power in removed)
            {
                power.RemoveInternal();
            }

            await Cmd.CustomScaledWait(0.12f, 0.22f);

            foreach (PowerModel power in removed)
            {
                await power.AfterRemoved(creature);
            }

            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                creature,
                HoardDistillStrength,
                creature,
                null);
        }
    }

    private static void TryCollectTransientHoardPower<TPower>(Creature creature, List<PowerModel> target) where TPower : PowerModel
    {
        if (creature.GetPower<TPower>() is { } power)
        {
            target.Add(power);
        }
    }

    /// <summary>
    /// Applies a vanilla core hoard power (<see cref="PlatingPower"/>, <see cref="RegenPower"/>,
    /// <see cref="ArtifactPower"/>) at the exact un-multiplied Act 3 Boss value regardless of player count,
    /// preventing STS2's 4P co-op enemy scaling from inflating Plating 7x / Regen 5.2x / Artifact +3!
    /// (Monster-unique curiosities such as <see cref="SlipperyPower"/>, <see cref="CurlUpPower"/>, and
    /// <see cref="SkittishPower"/> intentionally use native <see cref="PowerCmd.Apply{T}"/> multiplayer scaling.)
    /// </summary>
    private static async Task ApplyExactHoardPowerAsync<TPower>(
        PlayerChoiceContext ctx,
        Creature creature,
        int exactAmount) where TPower : PowerModel
    {
        if (exactAmount <= 0 || !creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int before = creature.GetPowerAmount<TPower>();
        TPower? applied = await PowerCmd.Apply<TPower>(ctx, creature, exactAmount, creature, null);
        int desired = before + exactAmount;
        if (applied != null && applied.Amount != desired)
        {
            applied.SetAmount(desired, silent: true);
        }
    }

    public override ImaginationFormMoveSet BuildMoveSet(ThingsImaginationBeast boss)
    {
        var gildedMenagerie = new MoveState(
            GildedMenagerieMoveId,
            targets => ExecuteGildedMenagerieMoveAsync(boss, targets),
            new MultiAttackIntent(GildedMenagerieDamage, GildedSlashHits),
            new BuffIntent(),
            new StatusIntent(1));

        var kaleidoscopeFinale = new MoveState(
            KaleidoscopeFinaleMoveId,
            targets => ExecuteKaleidoscopeFinaleMoveAsync(boss, targets),
            new SingleAttackIntent(KaleidoscopeFinaleDamage),
            new DefendIntent());

        return new ImaginationFormMoveSet(
            FormId,
            cycleMoves: [gildedMenagerie, kaleidoscopeFinale]);
    }

    internal static async Task ExecuteGildedMenagerieMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        NCreature? bossNode = ResolveBossNode(boss);
        NCreature? firstTargetNode = ResolveFirstAliveTargetNode(targets);

        int strike = 0;
        await DamageCmd.Attack(GildedMenagerieDamage)
            .WithHitCount(GildedSlashHits)
            .FromMonster(boss)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                int beat = strike++ % ThingsImaginationBeast.TailSlamContacts.Length;
                if (beat == 0)
                {
                    if (strike > 1)
                    {
                        await boss.FinishMotionAsync("tail_slam", ThingsImaginationBeast.TailSlamDuration);
                    }
                    SfxCmd.Play(GildedMenagerieSfx);
                    await CreatureCmd.TriggerAnim(boss.Creature, ThingsImaginationBeast.TailSlamTrigger, 0f);
                }

                float prev = beat == 0 ? 0f : ThingsImaginationBeast.TailSlamContacts[beat - 1];
                float fallback = beat == 0
                    ? ThingsImaginationBeast.TailSlamContacts[0]
                    : Mathf.Max(0.18f, ThingsImaginationBeast.TailSlamContacts[beat] - prev);
                await boss.WaitForPoseAsync("tail_slam", ThingsImaginationBeast.TailSlamContacts[beat], fallback);

                if (bossNode != null)
                {
                    Vector2 targetPos = NStarryBeastVfx.ResolveTargetCenter(bossNode, firstTargetNode);
                    NMaximalistBeastTheatreProps.EnsureAttached(bossNode);
                    NMaximalistBeastTheatreProps.Find(bossNode)?.PlaySonicPulseVfx(targetPos, beat);
                }

                if (beat == 0)
                {
                    await boss.AdvanceOpeningPaintStageIfNeededAsync(1, surge: 0.50f, fadeSeconds: 1.8f);
                }

                if (beat > 0)
                {
                    SfxCmd.Play(GildedMenagerieSfx);
                }
            })
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            if (bossNode != null)
            {
                NMaximalistBeastTheatreProps.EnsureAttached(bossNode);
                NMaximalistBeastTheatreProps.Find(bossNode)?.PlayHoardBloomVfx();
            }

            var ctx = new ThrowingPlayerChoiceContext();
            if (!boss.Creature.HasPower<ThingsMaximalismPower>())
            {
                await PowerCmd.Apply<ThingsMaximalismPower>(ctx, boss.Creature, 1m, boss.Creature, null);
            }
            int playerCount = boss.Creature.CombatState?.RunState?.Players.Count
                ?? boss.Creature.CombatState?.Players.Count
                ?? 1;
            await ApplyExactHoardPowerAsync<PlatingPower>(ctx, boss.Creature, GetEffectiveMenageriePlating(playerCount));
            await PowerCmd.Apply<ThornsPower>(ctx, boss.Creature, MenagerieThorns, boss.Creature, null);
            await ApplyExactHoardPowerAsync<RegenPower>(ctx, boss.Creature, MenagerieRegen);
            await ApplyExactHoardPowerAsync<ArtifactPower>(ctx, boss.Creature, MenagerieArtifact);
            await PowerCmd.Apply<BlurPower>(ctx, boss.Creature, HoardBlur, boss.Creature, null);
            await PowerCmd.Apply<VigorPower>(ctx, boss.Creature, HoardVigor, boss.Creature, null);
            await PowerCmd.Apply<SlipperyPower>(ctx, boss.Creature, MenagerieSlippery, boss.Creature, null);

            Rng? rng = boss.RunRng?.MonsterAi;
            int slot1 = rng != null ? rng.NextInt(3) : (boss.FormSwitchCount % 3);
            int slot2 = rng != null ? rng.NextInt(3) : (boss.FormSwitchCount % 3);
            int slot3 = rng != null ? rng.NextInt(4) : (boss.FormSwitchCount % 4);

            switch (slot1)
            {
                case 0:
                    await PowerCmd.Apply<EnragePower>(ctx, boss.Creature, CuriosityEnrage, boss.Creature, null);
                    break;
                case 1:
                    await PowerCmd.Apply<CurlUpPower>(ctx, boss.Creature, CuriosityCurlUp, boss.Creature, null);
                    break;
                default:
                    await PowerCmd.Apply<SkittishPower>(ctx, boss.Creature, CuriositySkittish, boss.Creature, null);
                    break;
            }

            switch (slot2)
            {
                case 0:
                    await PowerCmd.Apply<SuckPower>(ctx, boss.Creature, CuriositySuck, boss.Creature, null);
                    break;
                case 1:
                    await PowerCmd.Apply<TerritorialPower>(ctx, boss.Creature, CuriosityTerritorial, boss.Creature, null);
                    break;
                default:
                    await PowerCmd.Apply<HardToKillPower>(ctx, boss.Creature, CuriosityHardToKill, boss.Creature, null);
                    break;
            }

            switch (slot3)
            {
                case 0:
                    await PowerCmd.Apply<ThingsBoilingShellPower>(ctx, boss.Creature, CuriosityBoilingShell, boss.Creature, null);
                    break;
                case 1:
                    await PowerCmd.Apply<ThingsTotalEclipsePower>(ctx, boss.Creature, CuriosityTotalEclipse, boss.Creature, null);
                    break;
                case 2:
                    await PowerCmd.Apply<ThingsInvertedSuspendPower>(ctx, boss.Creature, CuriosityInvertedSuspend, boss.Creature, null);
                    break;
                default:
                    await PowerCmd.Apply<ThingsScaleUpPower>(ctx, boss.Creature, CuriosityScaleUp, boss.Creature, null);
                    break;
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

        await boss.FinishMotionAsync("tail_slam", ThingsImaginationBeast.TailSlamDuration);
    }

    internal static async Task ExecuteWunderkammerHoardMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        ThingsFlowingScribblesPower? scribbles = boss.Creature.GetPower<ThingsFlowingScribblesPower>();
        NCreature? bossNode = ResolveBossNode(boss);

        SfxCmd.Play(WunderkammerHoardSfx);
        await boss.BeginMotionAsync(
            ThingsImaginationBeast.ManicDraftTrigger,
            "manic_draft",
            ThingsImaginationBeast.ManicDraftRelease);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            if (bossNode != null)
            {
                NMaximalistBeastTheatreProps.EnsureAttached(bossNode);
                NMaximalistBeastTheatreProps.Find(bossNode)?.PlayHoardBloomVfx();
            }
            if (!await boss.AdvanceOpeningPaintStageIfNeededAsync(2, surge: 0.72f, fadeSeconds: 1.8f))
            {
                scribbles?.TriggerPaintSurgePulse(surge: 0.80f, decaySeconds: 1.5f);
            }

            var ctx = new ThrowingPlayerChoiceContext();
            if (!boss.Creature.HasPower<ThingsMaximalismPower>())
            {
                await PowerCmd.Apply<ThingsMaximalismPower>(ctx, boss.Creature, 1m, boss.Creature, null);
            }

            await CreatureCmd.GainBlock(boss.Creature, WunderkammerHoardBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(ctx, boss.Creature, HoardStrength, boss.Creature, null);
            await PowerCmd.Apply<BlurPower>(ctx, boss.Creature, HoardBlur, boss.Creature, null);
            await PowerCmd.Apply<VigorPower>(ctx, boss.Creature, HoardVigor, boss.Creature, null);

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

        await boss.FinishMotionAsync("manic_draft", ThingsImaginationBeast.ManicDraftDuration);
    }

    internal static async Task ExecuteKaleidoscopeFinaleMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        NCreature? bossNode = ResolveBossNode(boss);
        NCreature? firstTargetNode = ResolveFirstAliveTargetNode(targets);

        SfxCmd.Play(KaleidoscopeFinaleSfx);
        await boss.BeginMotionAsync(
            ThingsImaginationBeast.StarryDelugeTrigger,
            "starry_deluge",
            ThingsImaginationBeast.StarryDelugeCast);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            if (bossNode != null)
            {
                // Launch the two-phase Throat-Vortex Vacuum Inhale (0.00..0.30 = 0.372s) right at cast (0.42s)
                // so Phase B's Cathedral Pipe-Organ Sonic Cannon erupts dead-on at hit (0.78s)!
                Vector2 targetPos = NStarryBeastVfx.ResolveTargetCenter(bossNode, firstTargetNode);
                NMaximalistBeastTheatreProps.EnsureAttached(bossNode);
                NMaximalistBeastTheatreProps.Find(bossNode)?.PlayOrganSonicCannonVfx(targetPos);
            }
        }

        await boss.WaitForPoseAsync(
            "starry_deluge",
            ThingsImaginationBeast.StarryDelugeContact,
            Mathf.Max(0.18f, ThingsImaginationBeast.StarryDelugeContact - ThingsImaginationBeast.StarryDelugeCast));

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await boss.AdvanceOpeningPaintStageIfNeededAsync(3, surge: 0.90f, fadeSeconds: 0.45f);
            await DamageCmd.Attack(KaleidoscopeFinaleDamage)
                .FromMonster(boss)
                .WithNoAttackerAnim()
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(null);
        }

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(boss.Creature, KaleidoscopeFinaleBlock, ValueProp.Move, null);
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
