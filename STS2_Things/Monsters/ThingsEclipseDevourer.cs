using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 衔日食影兽 (Eclipse Devourer) — Act 3 Elite for the "Journey" (征程) arched corridor.
/// Deterministic 5-turn Solar Eclipse cycle:
///   T1 SOLAR_PECK_ONE_MOVE  (Charging 1.5x vuln, 0->1 [38% Dusk], 21/24 dmg, 15/19 Block)
///   T2 SOLAR_PECK_TWO_MOVE  (Charging 1.5x vuln, 1->2 [74% Crimson], 22/26 dmg, 17/21 Block)
///   T3 ECLIPSE_DESCENT_MOVE (18/21 dmg BEFORE Str, then 2->3 [100% Total Eclipse], 18/22 Block, +5/6 Str, TotalEclipse 5/6)
///   T4 ECLIPSE_REND_MOVE    (Total Eclipse T1: 14x2 / 16x2 [38/44 with Str], 15/19 Block)
///   T5 SOLAR_EXHALE_MOVE    (Total Eclipse T2: 29/34 [34/40 with Str], strips TotalEclipse &amp; Eclipse Str, grants +2 permanent Str, resets 3->0 Daylight!)
/// Breaking Block during Charging never interrupts the eclipse.
/// </summary>
public sealed class ThingsEclipseDevourer : ThingsSpineMonster
{
    public const string SolarBiteTrigger = "SolarBite";
    public const string EclipseAscendTrigger = "EclipseAscend";
    public const string EclipseRendTrigger = "EclipseRend";
    public const string SolarExhaleTrigger = "SolarExhale";

    public const string SolarPeckOneMoveId = "SOLAR_PECK_ONE_MOVE";
    public const string SolarPeckTwoMoveId = "SOLAR_PECK_TWO_MOVE";
    public const string EclipseDescentMoveId = "ECLIPSE_DESCENT_MOVE";
    public const string EclipseRendMoveId = "ECLIPSE_REND_MOVE";
    public const string SolarExhaleMoveId = "SOLAR_EXHALE_MOVE";

    public const float SolarBiteRelease = 0.58f;
    public const float SolarBiteDuration = 1.45f;
    public const float EclipseAscendRelease = 0.68f;
    public const float EclipseAscendDuration = 1.60f;
    public const float AttackContact = 0.52f;
    public const float AttackDuration = 1.35f;
    public static readonly float[] EclipseRendContacts = [0.44f, 0.88f];
    public const float EclipseRendDuration = 1.55f;
    public const float SolarExhaleContact = 0.54f;
    public const float SolarExhaleRelease = 0.96f;
    public const float SolarExhaleDuration = 1.55f;

    private const string SolarPeckSfx = "event:/sfx/enemy/enemy_attacks/owl_magistrate/owl_magistrate_attack_peck";
    private const string EclipseAscendSfx = "event:/sfx/enemy/enemy_attacks/owl_magistrate/owl_magistrate_take_off";
    private const string EclipseBurstSfx = "event:/sfx/enemy/enemy_attacks/torch_head_amalgam/torch_head_amalgam_beam";
    private const string EclipseRendSfx = "event:/sfx/enemy/enemy_attacks/obscura/obscura_attack";
    private const string SolarExhaleDiveSfx = "event:/sfx/enemy/enemy_attacks/owl_magistrate/owl_magistrate_attack_dive";

    private bool _corridorInitialized;

    protected override string AssetSlug => "eclipse_devourer";
    protected override string AttackSfx => SolarPeckSfx;
    protected override string CastSfx => EclipseAscendSfx;
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/owl_magistrate/owl_magistrate_hurt_flying";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/owl_magistrate/owl_magistrate_die_flying";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Magic;

    public const int SolarExhalePermanentStrengthGain = 2;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 368, 340);

    public override int MaxInitialHp => MinInitialHp;

    private int SolarPeckOneDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 24, 21);

    private int SolarPeckOneBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 19, 15);

    private int SolarPeckTwoDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 26, 22);

    private int SolarPeckTwoBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 21, 17);

    private int EclipseDescentDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 21, 18);

    private int EclipseDescentBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 22, 18);

    private int EclipseStrengthGain => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 6, 5);

    private int TotalEclipseCoronaBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 6, 5);

    private int EclipseRendDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 16, 14);

    private int EclipseRendBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 19, 15);

    private int SolarExhaleDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 34, 29);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsSolarEclipsePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsTotalEclipsePower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _corridorInitialized = false;
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var idle = new AnimState("idle_loop", isLooping: true);
        var solarBite = new AnimState("solar_bite") { NextState = idle };
        var eclipseAscend = new AnimState("eclipse_ascend") { NextState = idle };
        var attack = new AnimState("attack") { NextState = idle };
        var eclipseRend = new AnimState("eclipse_rend") { NextState = idle };
        var solarExhale = new AnimState("solar_exhale") { NextState = idle };
        var hurt = new AnimState("hurt") { NextState = idle };
        var summon = new AnimState("summon") { NextState = idle };
        var revive = new AnimState("revive") { NextState = idle };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(idle, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idle);
        animator.AddAnyState(SolarBiteTrigger, solarBite);
        animator.AddAnyState(EclipseAscendTrigger, eclipseAscend);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attack);
        animator.AddAnyState(EclipseRendTrigger, eclipseRend);
        animator.AddAnyState(SolarExhaleTrigger, solarExhale);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurt);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        animator.AddAnyState("Summon", summon);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);
        return animator;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        await EnsureEclipseInitializedAsync();
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await EnsureEclipseInitializedAsync();
    }

    private async Task EnsureEclipseInitializedAsync()
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        ThingsSolarEclipsePower? eclipse = Creature.GetPower<ThingsSolarEclipsePower>();
        if (eclipse == null)
        {
            eclipse = await PowerCmd.Apply<ThingsSolarEclipsePower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }

        if (!_corridorInitialized && eclipse != null)
        {
            eclipse.SetEclipseStage(0, instant: true, fadeSeconds: 0f);
            if (NCombatRoom.Instance?.Background is NJourneyCorridorBackground)
            {
                _corridorInitialized = true;
            }
        }
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        await BaseAfterDeathAsync(choiceContext, creature, source, wasRemovalPrevented, deathAnimLength);
        if (creature != Creature || wasRemovalPrevented || CombatState is not { } combatState)
            return;

        bool anyLivingDevourer = combatState.Enemies.Any(
            e => e.IsAlive && e != Creature && e.Monster is ThingsEclipseDevourer);
        if (anyLivingDevourer)
            return;

        if (NCombatRoom.Instance?.Background is NJourneyCorridorBackground bg &&
            GodotObject.IsInstanceValid(bg))
        {
            var (weights, mood) = ThingsSolarEclipsePower.GetStageSkyMood(0);
            bg.SetMoodWeights(weights, mood, instant: false, fadeSeconds: 1.8f);
            bg.SetSolarEclipse(true, 0.0f, instant: false, fadeSeconds: 1.8f);
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var solarPeckOneMove = new MoveState(
            SolarPeckOneMoveId,
            SolarPeckOneMove,
            new SingleAttackIntent(SolarPeckOneDamage),
            new DefendIntent(),
            new BuffIntent());

        var solarPeckTwoMove = new MoveState(
            SolarPeckTwoMoveId,
            SolarPeckTwoMove,
            new SingleAttackIntent(SolarPeckTwoDamage),
            new DefendIntent(),
            new BuffIntent());

        var eclipseDescentMove = new MoveState(
            EclipseDescentMoveId,
            EclipseDescentMove,
            new SingleAttackIntent(EclipseDescentDamage),
            new DefendIntent(),
            new BuffIntent());

        var eclipseRendMove = new MoveState(
            EclipseRendMoveId,
            EclipseRendMove,
            new MultiAttackIntent(EclipseRendDamage, EclipseRendContacts.Length),
            new DefendIntent());

        var solarExhaleMove = new MoveState(
            SolarExhaleMoveId,
            SolarExhaleMove,
            new SingleAttackIntent(SolarExhaleDamage),
            new BuffIntent());

        solarPeckOneMove.FollowUpState = solarPeckTwoMove;
        solarPeckTwoMove.FollowUpState = eclipseDescentMove;
        eclipseDescentMove.FollowUpState = eclipseRendMove;
        eclipseRendMove.FollowUpState = solarExhaleMove;
        solarExhaleMove.FollowUpState = solarPeckOneMove;

        return new MonsterMoveStateMachine(
            [
                solarPeckOneMove,
                solarPeckTwoMove,
                eclipseDescentMove,
                eclipseRendMove,
                solarExhaleMove,
            ],
            solarPeckOneMove);
    }

    private async Task SolarPeckOneMove(IReadOnlyList<Creature> targets)
    {
        ThingsSolarEclipsePower? eclipse = Creature.GetPower<ThingsSolarEclipsePower>();

        await DamageCmd.Attack(SolarPeckOneDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                SfxCmd.Play(SolarPeckSfx);
                await BeginMotion(SolarBiteTrigger, "solar_bite", SolarBiteRelease);
                if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                {
                    eclipse?.SetEclipseStage(1, instant: false, fadeSeconds: 1.6f);
                }
            })
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, SolarPeckOneBlock, ValueProp.Move, null);
        }

        await FinishMotion("solar_bite", SolarBiteDuration);
    }

    private async Task SolarPeckTwoMove(IReadOnlyList<Creature> targets)
    {
        ThingsSolarEclipsePower? eclipse = Creature.GetPower<ThingsSolarEclipsePower>();

        await DamageCmd.Attack(SolarPeckTwoDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                SfxCmd.Play(SolarPeckSfx);
                await BeginMotion(SolarBiteTrigger, "solar_bite", SolarBiteRelease);
                if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                {
                    eclipse?.SetEclipseStage(2, instant: false, fadeSeconds: 1.6f);
                }
            })
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, SolarPeckTwoBlock, ValueProp.Move, null);
        }

        await FinishMotion("solar_bite", SolarBiteDuration);
    }

    private async Task EclipseDescentMove(IReadOnlyList<Creature> targets)
    {
        ThingsSolarEclipsePower? eclipse = Creature.GetPower<ThingsSolarEclipsePower>();

        // Damage executes BEFORE Eclipse Strength is granted so advertised intent matches actual damage.
        await DamageCmd.Attack(EclipseDescentDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                SfxCmd.Play(EclipseAscendSfx);
                await BeginMotion(EclipseAscendTrigger, "eclipse_ascend", EclipseAscendRelease);
                if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                {
                    SfxCmd.Play(EclipseBurstSfx);
                    eclipse?.SetEclipseStage(3, instant: false, fadeSeconds: 1.6f);
                }
            })
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, EclipseDescentBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var choiceContext = new ThrowingPlayerChoiceContext();
            await GrantTrackedEclipseStrengthAsync(choiceContext, eclipse, EclipseStrengthGain);
            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Apply<ThingsTotalEclipsePower>(
                    choiceContext,
                    Creature,
                    TotalEclipseCoronaBlock,
                    Creature,
                    null);
            }
        }

        await FinishMotion("eclipse_ascend", EclipseAscendDuration);
    }

    private async Task EclipseRendMove(IReadOnlyList<Creature> targets)
    {
        int strike = 0;
        await DamageCmd.Attack(EclipseRendDamage)
            .WithHitCount(EclipseRendContacts.Length)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                int beat = strike++ % EclipseRendContacts.Length;
                if (beat == 0)
                {
                    if (strike > 1)
                    {
                        await FinishMotion("eclipse_rend", EclipseRendDuration);
                    }

                    SfxCmd.Play(EclipseRendSfx);
                    await CreatureCmd.TriggerAnim(Creature, EclipseRendTrigger, 0f);
                }
                else
                {
                    SfxCmd.Play(EclipseRendSfx);
                }

                float previous = beat == 0 ? 0f : EclipseRendContacts[beat - 1];
                float fallback = beat == 0
                    ? EclipseRendContacts[0]
                    : Math.Max(0.18f, EclipseRendContacts[beat] - previous);
                await WaitForPose("eclipse_rend", EclipseRendContacts[beat], fallback);
            })
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, EclipseRendBlock, ValueProp.Move, null);
        }

        await FinishMotion("eclipse_rend", EclipseRendDuration);
    }

    private async Task SolarExhaleMove(IReadOnlyList<Creature> targets)
    {
        ThingsSolarEclipsePower? eclipse = Creature.GetPower<ThingsSolarEclipsePower>();

        await DamageCmd.Attack(SolarExhaleDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                SfxCmd.Play(SolarExhaleDiveSfx);
                await BeginMotion(SolarExhaleTrigger, "solar_exhale", SolarExhaleContact);
            })
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            float releaseFallback = MathF.Max(0f, SolarExhaleRelease - SolarExhaleContact);
            await WaitForPose("solar_exhale", SolarExhaleRelease, releaseFallback);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            SfxCmd.Play(EclipseBurstSfx);
            var choiceContext = new ThrowingPlayerChoiceContext();

            if (Creature.GetPower<ThingsTotalEclipsePower>() is { } totalEclipse)
            {
                await PowerCmd.Remove(totalEclipse);
            }

            int strip = eclipse?.ConsumeTrackedEclipseStrength() ?? 0;
            if (strip > 0 && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Apply<StrengthPower>(choiceContext, Creature, -strip, Creature, null);
            }

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                // Grant permanent post-cycle Strength (untracked by ThingsSolarEclipsePower) so stalling past T5 escalates.
                await PowerCmd.Apply<StrengthPower>(choiceContext, Creature, SolarExhalePermanentStrengthGain, Creature, null);
            }

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                eclipse?.SetEclipseStage(0, instant: false, fadeSeconds: 1.8f);
            }
        }

        await FinishMotion("solar_exhale", SolarExhaleDuration);
    }

    private async Task GrantTrackedEclipseStrengthAsync(
        PlayerChoiceContext choiceContext,
        ThingsSolarEclipsePower? eclipse,
        int delta)
    {
        if (delta <= 0 || !Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int before = Creature.GetPowerAmount<StrengthPower>();
        await PowerCmd.Apply<StrengthPower>(choiceContext, Creature, delta, Creature, null);
        int gained = Math.Max(0, Creature.GetPowerAmount<StrengthPower>() - before);
        if (gained > 0)
        {
            eclipse?.RecordEclipseStrengthGain(gained);
        }
    }

    private Task WaitForPose(string animation, float moment, float fallback)
        => WaitForSpineMomentAsync(animation, moment, fallback);

    private async Task BeginMotion(string trigger, string animation, float contact)
    {
        await CreatureCmd.TriggerAnim(Creature, trigger, 0f);
        await WaitForPose(animation, contact, contact);
    }

    private async Task FinishMotion(string animation, float fallbackEnd)
    {
        var sprite = (Sts2VersionSeam.GetCreatureNode(Creature) ?? Creature.GetCreatureNode())?.Visuals?.SpineBody;
        float end = fallbackEnd;
        if (sprite != null && GodotObject.IsInstanceValid(sprite.BoundObject))
        {
            using (TrackEntryScope(sprite.TryGetAnimationState()?.GetCurrent(0), out MegaTrackEntry? track))
            {
                if (track == null || track.GetAnimationName() != animation)
                    return;
                end = track.GetAnimationEnd();
            }
        }

        await WaitForPose(animation, end, 0f);
    }
}
