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
using STS2_Things.Afflictions;
using STS2_Things.Cards;
using STS2_Things.Config;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters.ImaginationForms;

/// <summary>
/// Seventh live painting-style form of 想象之兽 (Beast of Imagination):
/// Multi-Color ANSI BBS Retro Terminal Art style (【纯字符形态】).
///
/// Visual &amp; Mechanical Identity:
///   - Native Spine 4.2 <c>"ascii"</c> whale skin rendered through live quantized multi-color ANSI
///     character shaders + full-screen curved retro CRT monitor post-FX (leaving Player, Cards, and UI
///     100% crisp and readable!).
///   - At player turn start while active, afflicts 2 (A9+: 3) random playable cards in Hand (plus any
///     queued bonus stacks from <see cref="AsciiPulseMoveId"/>) with <see cref="ThingsAsciiEncoded"/>
///     (【字符化】), enforcing left-to-right compile order (<c>[01 · OK]</c> -&gt; <c>[02 · WAIT]</c>):
///     playing out of order halves Attack damage &amp; Block gain and grants 想象之兽 Block!
///   - Regular cyclable form (<see cref="CanEnterForm"/> always returns <c>true</c>).
///
/// Form Cycle (2-move cadence):
///   1. ASCII_PULSE_MOVE       — 2-hit sonic pulse attack + ANSI glyph pulse VFX + 1 Sloppy Doodle to Discard
///   2. TERMINAL_OVERFLOW_MOVE — 3-phase throat-vortex inhale -&gt; ANSI organ cannon heavy hit + Block + Strength -&gt; switches form!
/// </summary>
public sealed class AsciiImaginationForm : ImaginationBeastFormBase
{
    public const string AsciiFormId = ImaginationCorridorStyleSpec.AsciiStyleId;

    public const string AsciiPulseMoveId = "ASCII_PULSE_MOVE";
    public const string SyntaxCompileMoveId = "SYNTAX_COMPILE_MOVE";
    public const string TerminalOverflowMoveId = "TERMINAL_OVERFLOW_MOVE";

    public const int AsciiPulseHits = 2;

    private const string AsciiPulseSfx = "event:/sfx/characters/defect/defect_lightning_evoke";
    private const string SyntaxCompileSfx = "event:/sfx/characters/defect/defect_plasma_channel";
    private const string TerminalOverflowSfx = "event:/sfx/characters/defect/defect_hyperbeam";

    public override string FormId => AsciiFormId;
    public override string DisplayKey => "ASCII";
    public override bool IsOpeningForm => false;
    public override ImaginationCorridorStyleSpec CorridorStyle => ImaginationCorridorStyleSpec.Ascii;
    public ImaginationCorridorStyleSpec VisualStyle => CorridorStyle;

    public static int AsciiPulseDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 11, 10) + (IsDread() ? 1 : 0);

    public static int SyntaxCompileBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 28, 24) + (IsDread() ? 4 : 0);

    public static int SyntaxCompileStrength => 1;

    public static int TerminalOverflowDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 26, 23) + (IsDread() ? 2 : 0);

    public static int TerminalOverflowBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 30, 26) + (IsDread() ? 4 : 0);

    public override bool CanEnterForm(ThingsImaginationBeast boss) => true;

    public override IEnumerable<string> GetAssetPaths() => base.GetAssetPaths().Concat(
    [
        ModelDb.Affliction<ThingsAsciiEncoded>().OverlayPath,
        ThingsPerfProfile.IsLowPerfEnabled
            ? NAsciiCrtLowPerfFrameOverlay.ShaderPath
            : NAsciiCrtScreenOverlay.ShaderPath,
    ]).Concat(NAsciiTheatreStage.AllTheatreAssetPaths);

    public override async Task OnEnterFormAsync(ImaginationFormTransitionContext context)
    {
        if (context.Boss.Creature != null)
        {
            // Attach persistent ANSI celestial aura cleanly without firing SyntaxCompileBloomVfx
            // on top of the radial NImaginationMorphBurstVfx ignition!
            NAsciiBeastTheatreProps.EnsureAttached(context.Boss.Creature);
        }

        ThingsFlowingScribblesPower? scribbles = context.Boss.Creature?.GetPower<ThingsFlowingScribblesPower>();
        if (scribbles != null && context.Boss.CombatState?.Players is { } players)
        {
            foreach (var player in players)
            {
                if (!player.Creature.IsDead)
                {
                    await scribbles.ApplyAsciiEncodingToWholeHandAsync(player);
                }
            }
        }
    }

    public override ImaginationFormMoveSet BuildMoveSet(ThingsImaginationBeast boss)
    {
        var asciiPulse = new MoveState(
            AsciiPulseMoveId,
            targets => ExecuteAsciiPulseMoveAsync(boss, targets),
            new MultiAttackIntent(AsciiPulseDamage, AsciiPulseHits),
            new StatusIntent(1));

        var terminalOverflow = new MoveState(
            TerminalOverflowMoveId,
            targets => ExecuteTerminalOverflowMoveAsync(boss, targets),
            new SingleAttackIntent(TerminalOverflowDamage),
            new DefendIntent(),
            new BuffIntent());

        return new ImaginationFormMoveSet(
            FormId,
            cycleMoves: [asciiPulse, terminalOverflow]);
    }

    internal static async Task ExecuteAsciiPulseMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        NCreature? bossNode = ResolveBossNode(boss);
        List<NCreature> aliveTargetNodes = ThingsImaginationBeast.ResolveAllAliveTargetNodes(targets);

        int strike = 0;
        await DamageCmd.Attack(AsciiPulseDamage)
            .WithHitCount(AsciiPulseHits)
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
                    SfxCmd.Play(AsciiPulseSfx);
                    await CreatureCmd.TriggerAnim(boss.Creature, ThingsImaginationBeast.TwinCleaveTrigger, 0f);
                }

                float prev = beat == 0 ? 0f : ThingsImaginationBeast.TailSlamContacts[beat - 1];
                float fallback = beat == 0
                    ? ThingsImaginationBeast.TailSlamContacts[0]
                    : Mathf.Max(0.18f, ThingsImaginationBeast.TailSlamContacts[beat] - prev);
                await boss.WaitForPoseAsync("twin_cleave", ThingsImaginationBeast.TailSlamContacts[beat], fallback);

                if (bossNode != null)
                {
                    NAsciiBeastTheatreProps? props = NAsciiBeastTheatreProps.EnsureAttached(boss.Creature);
                    if (aliveTargetNodes.Count > 0)
                    {
                        for (int i = 0; i < aliveTargetNodes.Count; i++)
                        {
                            Vector2 targetPos = NStarryBeastVfx.ResolveTargetCenter(bossNode, aliveTargetNodes[i]);
                            props?.PlayAsciiSonicPulseVfx(targetPos, beat);
                        }
                    }
                    else
                    {
                        Vector2 targetPos = NStarryBeastVfx.ResolveTargetCenter(bossNode, null);
                        props?.PlayAsciiSonicPulseVfx(targetPos, beat);
                    }
                }

                if (beat == 0)
                {
                    await boss.AdvanceOpeningPaintStageIfNeededAsync(1, surge: 0.50f, fadeSeconds: 1.8f);
                }

                if (beat > 0)
                {
                    SfxCmd.Play(AsciiPulseSfx);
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

    internal static async Task ExecuteSyntaxCompileMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        ThingsFlowingScribblesPower? scribbles = boss.Creature.GetPower<ThingsFlowingScribblesPower>();

        SfxCmd.Play(SyntaxCompileSfx);
        await boss.BeginMotionAsync(
            ThingsImaginationBeast.RewriteSurgeTrigger,
            "rewrite_surge",
            ThingsImaginationBeast.RewriteSurgeRelease);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            NAsciiBeastTheatreProps.EnsureAttached(boss.Creature)?.PlaySyntaxCompileBloomVfx();
            if (!await boss.AdvanceOpeningPaintStageIfNeededAsync(2, surge: 0.72f, fadeSeconds: 1.8f))
            {
                scribbles?.TriggerPaintSurgePulse(surge: 0.80f, decaySeconds: 1.5f);
            }

            await CreatureCmd.GainBlock(boss.Creature, SyntaxCompileBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                boss.Creature,
                SyntaxCompileStrength,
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
        }

        await boss.FinishMotionAsync("rewrite_surge", ThingsImaginationBeast.RewriteSurgeDuration);
    }

    internal static async Task ExecuteTerminalOverflowMoveAsync(ThingsImaginationBeast boss, IReadOnlyList<Creature> targets)
    {
        NCreature? bossNode = ResolveBossNode(boss);
        List<NCreature> aliveTargetNodes = ThingsImaginationBeast.ResolveAllAliveTargetNodes(targets);

        SfxCmd.Play(TerminalOverflowSfx);
        await boss.BeginMotionAsync(
            ThingsImaginationBeast.StarryDelugeTrigger,
            "starry_deluge",
            ThingsImaginationBeast.StarryDelugeCast);

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            if (bossNode != null)
            {
                NAsciiBeastTheatreProps? props = NAsciiBeastTheatreProps.EnsureAttached(boss.Creature);
                if (aliveTargetNodes.Count > 0)
                {
                    for (int i = 0; i < aliveTargetNodes.Count; i++)
                    {
                        Vector2 targetPos = NStarryBeastVfx.ResolveTargetCenter(bossNode, aliveTargetNodes[i]);
                        props?.PlayTerminalOverflowCannonVfx(targetPos);
                    }
                }
                else
                {
                    Vector2 targetPos = NStarryBeastVfx.ResolveTargetCenter(bossNode, null);
                    props?.PlayTerminalOverflowCannonVfx(targetPos);
                }
            }
        }

        await boss.WaitForPoseAsync(
            "starry_deluge",
            ThingsImaginationBeast.StarryDelugeContact,
            Mathf.Max(0.18f, ThingsImaginationBeast.StarryDelugeContact - ThingsImaginationBeast.StarryDelugeCast));

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await boss.AdvanceOpeningPaintStageIfNeededAsync(3, surge: 0.90f, fadeSeconds: 0.45f);
            await DamageCmd.Attack(TerminalOverflowDamage)
                .FromMonster(boss)
                .WithNoAttackerAnim()
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(null);
        }

        if (boss.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(boss.Creature, TerminalOverflowBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                boss.Creature,
                SyntaxCompileStrength,
                boss.Creature,
                null);
            // Let Phase 2 Overflow Beam & CRT degauss pulse shine before turning CRT off via radial morph!
            await boss.WaitForPoseAsync("starry_deluge", 1.16f, 0.38f);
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
}
