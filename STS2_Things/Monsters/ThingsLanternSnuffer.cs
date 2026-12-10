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
using MegaCrit.Sts2.Core.Entities.Players;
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
/// 巡夜熄灯吏 (Lantern Snuffer) — Act 3 Normal Enemy for the "Journey" (征程) arched corridor.
/// Permanently extinguishes the corridor's 3 wall-lantern alcove pairs (3 -&gt; 2 -&gt; 1 -&gt; 0, never relit),
/// escalating Night Strength &amp; <see cref="ThingsGloomPower"/> (1 / 2 / 3), then unleashing
/// <c>BLACKOUT_THRASH_MOVE</c> (9x2 / 10x2) before Sunrise breaks:
///   T1 SNUFF_FIRST_MOVE  (Dusk, 3-&gt;2 lanterns, 16/19 dmg, +2/3 Str, 1 Gloom)
///   T2 SNUFF_SECOND_MOVE (Dusk-&gt;StarryNight, 2-&gt;1 lanterns, 18/21 dmg, +2/3 Str, 2 Gloom)
///   T3 SNUFF_FINAL_MOVE  (Blackout 1-&gt;0 lanterns, 15/17 dmg, 12/15 Block, +2/3 Str, 3 Gloom)
///   T4 BLACKOUT_THRASH_MOVE (9x2 / 10x2 dmg [30/38 with Night Str 6/9], queues Sunrise)
///   T5 DAWN_STUN_MOVE    (Sunrise breaks at Player T5 start: Daylight + 0 lanterns + purge Gloom + strip Night Str + 2 Vuln + 2 Weak + Stun)
///   T6 DAYLIGHT_DEFEND_MOVE (Daylight, 12/15 Block + 16/19 dmg)
///   T7 NIGHT_FALL_DARK_MOVE (StarryNight, 0 lanterns, 16/19 dmg, +4/5 Str, 3 Gloom) -&gt; loops to T4 BLACKOUT_THRASH_MOVE!
/// </summary>
public sealed class ThingsLanternSnuffer : ThingsSpineMonster
{
    public const string DarkSwipeTrigger = "DarkSwipe";
    public const string StunTrigger = "Stun";
    public const string DefendTrigger = "Defend";

    public const string SnuffFirstMoveId = "SNUFF_FIRST_MOVE";
    public const string SnuffSecondMoveId = "SNUFF_SECOND_MOVE";
    public const string SnuffFinalMoveId = "SNUFF_FINAL_MOVE";
    public const string BlackoutThrashMoveId = "BLACKOUT_THRASH_MOVE";
    public const string DawnStunMoveId = "DAWN_STUN_MOVE";
    public const string DaylightDefendMoveId = "DAYLIGHT_DEFEND_MOVE";
    public const string NightFallDarkMoveId = "NIGHT_FALL_DARK_MOVE";

    public const float CastRelease = 0.62f;
    public const float CastDuration = 1.45f;
    public const float AttackContact = 0.54f;
    public const float AttackDuration = 1.35f;
    public static readonly float[] DarkSwipeContacts = [0.44f, 0.88f];
    public const float DarkSwipeDuration = 1.45f;
    public const float StunBeat = 0.60f;
    public const float StunDuration = 1.25f;
    public const float DefendRelease = 0.52f;
    public const float DefendDuration = 1.20f;

    private const string SnuffSfx = "event:/sfx/characters/defect/defect_dark_channel";
    private const string PoleBashSfx = "event:/sfx/enemy/enemy_attacks/cultists/cultists_attack";
    private const string BlackoutThrashSfx = "event:/sfx/enemy/enemy_attacks/obscura/obscura_attack";
    private const string DawnStunSfx = "event:/sfx/enemy/enemy_attacks/ceremonial_beast/ceremonial_beast_stun";
    private const string DefendSfx = "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_cast_shield";

    private bool _corridorInitialized;

    protected override string AssetSlug => "lantern_snuffer";
    protected override string CastSfx => SnuffSfx;
    protected override string AttackSfx => PoleBashSfx;
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_hurt";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/cultists/cultists_die_damp";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 216, 200);

    public override int MaxInitialHp => MinInitialHp;

    private int SnuffFirstDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 19, 16);

    private int SnuffSecondDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 21, 18);

    private int SnuffFinalDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 17, 15);

    private int BlackoutThrashDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 10, 9);

    private int DaylightDefendDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 19, 16);

    private int NightFallDarkDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 19, 16);

    private int SnuffFirstStr => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 2);

    private int SnuffSecondStr => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 2);

    private int SnuffFinalStr => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 2);

    private int NightFallDarkStr => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 5, 4);

    private int SnuffFinalBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 15, 12);

    private int DaylightDefendBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 15, 12);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsNightwatchPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsGloomPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<VulnerablePower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _corridorInitialized = false;
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var idle = new AnimState("idle_loop", isLooping: true);
        var cast = new AnimState("cast") { NextState = idle };
        var attack = new AnimState("attack") { NextState = idle };
        var darkSwipe = new AnimState("dark_swipe") { NextState = idle };
        var stun = new AnimState("stun") { NextState = idle };
        var defend = new AnimState("defend") { NextState = idle };
        var hurt = new AnimState("hurt") { NextState = idle };
        var summon = new AnimState("summon") { NextState = idle };
        var revive = new AnimState("revive") { NextState = idle };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(idle, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idle);
        animator.AddAnyState(CreatureAnimator.castTrigger, cast);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attack);
        animator.AddAnyState(DarkSwipeTrigger, darkSwipe);
        animator.AddAnyState(StunTrigger, stun);
        animator.AddAnyState(DefendTrigger, defend);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurt);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        animator.AddAnyState("Summon", summon);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);
        return animator;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        await EnsureNightwatchInitializedAsync();
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await EnsureNightwatchInitializedAsync();
    }

    private async Task EnsureNightwatchInitializedAsync()
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        ThingsNightwatchPower? nightwatch = Creature.GetPower<ThingsNightwatchPower>();
        if (nightwatch == null)
        {
            nightwatch = await PowerCmd.Apply<ThingsNightwatchPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }

        if (!_corridorInitialized && nightwatch != null)
        {
            nightwatch.SyncCorridorVisuals(JourneySkyMood.Dusk, instant: true, fadeSeconds: 0f);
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

        bool anyLivingSnuffer = combatState.Enemies.Any(
            e => e.IsAlive && e != Creature && e.Monster is ThingsLanternSnuffer);
        if (anyLivingSnuffer)
            return;

        foreach (Player player in combatState.Players)
        {
            if (player.Creature.IsAlive && player.Creature.GetPower<ThingsGloomPower>() is { } gloom)
            {
                await PowerCmd.Remove(gloom);
            }
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var snuffFirstMove = new MoveState(
            SnuffFirstMoveId,
            SnuffFirstMove,
            new SingleAttackIntent(SnuffFirstDamage),
            new BuffIntent(),
            new DebuffIntent());

        var snuffSecondMove = new MoveState(
            SnuffSecondMoveId,
            SnuffSecondMove,
            new SingleAttackIntent(SnuffSecondDamage),
            new BuffIntent(),
            new DebuffIntent());

        var snuffFinalMove = new MoveState(
            SnuffFinalMoveId,
            SnuffFinalMove,
            new SingleAttackIntent(SnuffFinalDamage),
            new DefendIntent(),
            new BuffIntent(),
            new DebuffIntent());

        var blackoutThrashMove = new MoveState(
            BlackoutThrashMoveId,
            BlackoutThrashMove,
            new MultiAttackIntent(BlackoutThrashDamage, DarkSwipeContacts.Length));

        var dawnStunMove = new MoveState(
            DawnStunMoveId,
            DawnStunMove,
            new StunIntent())
        {
            MustPerformOnceBeforeTransitioning = true,
        };

        var daylightDefendMove = new MoveState(
            DaylightDefendMoveId,
            DaylightDefendMove,
            new DefendIntent(),
            new SingleAttackIntent(DaylightDefendDamage));

        var nightFallDarkMove = new MoveState(
            NightFallDarkMoveId,
            NightFallDarkMove,
            new SingleAttackIntent(NightFallDarkDamage),
            new BuffIntent(),
            new DebuffIntent());

        snuffFirstMove.FollowUpState = snuffSecondMove;
        snuffSecondMove.FollowUpState = snuffFinalMove;
        snuffFinalMove.FollowUpState = blackoutThrashMove;
        blackoutThrashMove.FollowUpState = dawnStunMove;
        dawnStunMove.FollowUpState = daylightDefendMove;
        daylightDefendMove.FollowUpState = nightFallDarkMove;
        nightFallDarkMove.FollowUpState = blackoutThrashMove;

        return new MonsterMoveStateMachine(
            [
                snuffFirstMove,
                snuffSecondMove,
                snuffFinalMove,
                blackoutThrashMove,
                dawnStunMove,
                daylightDefendMove,
                nightFallDarkMove,
            ],
            snuffFirstMove);
    }

    private async Task SnuffFirstMove(IReadOnlyList<Creature> targets)
    {
        ThingsNightwatchPower? nightwatch = Creature.GetPower<ThingsNightwatchPower>();

        await DamageCmd.Attack(SnuffFirstDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                SfxCmd.Play(SnuffSfx);
                await BeginMotion(CreatureAnimator.castTrigger, "cast", CastRelease);
                if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                {
                    nightwatch?.ExtinguishOneLanternPermanently();
                }
            })
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var choiceContext = new ThrowingPlayerChoiceContext();
            await GrantTrackedNightStrengthAsync(choiceContext, nightwatch, SnuffFirstStr);
            await ApplyGloomToLivingPlayersAsync(choiceContext, targets, 1);
        }

        await FinishMotion("cast", CastDuration);
    }

    private async Task SnuffSecondMove(IReadOnlyList<Creature> targets)
    {
        ThingsNightwatchPower? nightwatch = Creature.GetPower<ThingsNightwatchPower>();

        await DamageCmd.Attack(SnuffSecondDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                SfxCmd.Play(SnuffSfx);
                await BeginMotion(CreatureAnimator.castTrigger, "cast", CastRelease);
                if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && nightwatch != null)
                {
                    nightwatch.ExtinguishOneLanternPermanently();
                    nightwatch.SyncCorridorVisuals(JourneySkyMood.StarryNight, instant: false, fadeSeconds: 1.6f);
                }
            })
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var choiceContext = new ThrowingPlayerChoiceContext();
            await GrantTrackedNightStrengthAsync(choiceContext, nightwatch, SnuffSecondStr);
            await ApplyGloomToLivingPlayersAsync(choiceContext, targets, 2);
        }

        await FinishMotion("cast", CastDuration);
    }

    private async Task SnuffFinalMove(IReadOnlyList<Creature> targets)
    {
        ThingsNightwatchPower? nightwatch = Creature.GetPower<ThingsNightwatchPower>();

        await DamageCmd.Attack(SnuffFinalDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                SfxCmd.Play(SnuffSfx);
                await BeginMotion(CreatureAnimator.castTrigger, "cast", CastRelease);
                if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                {
                    nightwatch?.ExtinguishOneLanternPermanently();
                }
            })
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, SnuffFinalBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var choiceContext = new ThrowingPlayerChoiceContext();
            await GrantTrackedNightStrengthAsync(choiceContext, nightwatch, SnuffFinalStr);
            await ApplyGloomToLivingPlayersAsync(choiceContext, targets, 3);
        }

        await FinishMotion("cast", CastDuration);
    }

    private async Task BlackoutThrashMove(IReadOnlyList<Creature> targets)
    {
        int strike = 0;
        await DamageCmd.Attack(BlackoutThrashDamage)
            .WithHitCount(DarkSwipeContacts.Length)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                int beat = strike++ % DarkSwipeContacts.Length;
                if (beat == 0)
                {
                    if (strike > 1)
                    {
                        await FinishMotion("dark_swipe", DarkSwipeDuration);
                    }

                    SfxCmd.Play(BlackoutThrashSfx);
                    await CreatureCmd.TriggerAnim(Creature, DarkSwipeTrigger, 0f);
                }
                else
                {
                    SfxCmd.Play(BlackoutThrashSfx);
                }

                float previous = beat == 0 ? 0f : DarkSwipeContacts[beat - 1];
                float fallback = beat == 0
                    ? DarkSwipeContacts[0]
                    : Math.Max(0.18f, DarkSwipeContacts[beat] - previous);
                await WaitForPose("dark_swipe", DarkSwipeContacts[beat], fallback);
            })
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        await FinishMotion("dark_swipe", DarkSwipeDuration);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            Creature.GetPower<ThingsNightwatchPower>()?.QueueSunriseAtNextPlayerTurn();
        }
    }

    private async Task DawnStunMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(DawnStunSfx);
        await BeginMotion(StunTrigger, "stun", StunBeat);
        await FinishMotion("stun", StunDuration);
    }

    private async Task DaylightDefendMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(DefendSfx);
        await BeginMotion(DefendTrigger, "defend", DefendRelease);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, DaylightDefendBlock, ValueProp.Move, null);
        }

        await FinishMotion("defend", DefendDuration);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await DamageCmd.Attack(DaylightDefendDamage)
                .FromMonster(this)
                .WithNoAttackerAnim()
                .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", AttackContact))
                .WithAttackerFx(null, PoleBashSfx)
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(null);

            await FinishMotion("attack", AttackDuration);
        }
    }

    private async Task NightFallDarkMove(IReadOnlyList<Creature> targets)
    {
        ThingsNightwatchPower? nightwatch = Creature.GetPower<ThingsNightwatchPower>();

        await DamageCmd.Attack(NightFallDarkDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                if (nightwatch != null)
                {
                    nightwatch.IsDaylight = false;
                    nightwatch.SyncCorridorVisuals(JourneySkyMood.StarryNight, instant: false, fadeSeconds: 1.6f);
                }

                SfxCmd.Play(SnuffSfx);
                await BeginMotion(CreatureAnimator.castTrigger, "cast", CastRelease);
            })
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var choiceContext = new ThrowingPlayerChoiceContext();
            await GrantTrackedNightStrengthAsync(choiceContext, nightwatch, NightFallDarkStr);
            await ApplyGloomToLivingPlayersAsync(choiceContext, targets, 3);
        }

        await FinishMotion("cast", CastDuration);
    }

    private async Task GrantTrackedNightStrengthAsync(
        PlayerChoiceContext choiceContext,
        ThingsNightwatchPower? nightwatch,
        int delta)
    {
        if (delta <= 0 || !Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int before = Creature.GetPowerAmount<StrengthPower>();
        await PowerCmd.Apply<StrengthPower>(choiceContext, Creature, delta, Creature, null);
        int gained = Math.Max(0, Creature.GetPowerAmount<StrengthPower>() - before);
        if (gained > 0)
        {
            nightwatch?.RecordNightStrengthGain(gained);
        }
    }

    private async Task ApplyGloomToLivingPlayersAsync(
        PlayerChoiceContext choiceContext,
        IReadOnlyList<Creature> targets,
        int gloomStacks)
    {
        if (gloomStacks <= 0 || !Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        foreach (Creature playerCreature in GetLivingPlayerCreatures(targets))
        {
            if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            if (!playerCreature.IsAlive)
                continue;

            await PowerCmd.Apply<ThingsGloomPower>(choiceContext, playerCreature, gloomStacks, Creature, null);
        }
    }

    private List<Creature> GetLivingPlayerCreatures(IReadOnlyList<Creature> targets)
    {
        var seenNetIds = new HashSet<ulong>();
        var living = new List<Creature>();

        foreach (Creature target in targets)
        {
            if (target.IsAlive && target.Player is { } player && seenNetIds.Add(player.NetId))
            {
                living.Add(player.Creature);
            }
        }

        if (CombatState is { } combatState)
        {
            foreach (Player player in combatState.Players)
            {
                if (player.Creature.IsAlive && seenNetIds.Add(player.NetId))
                {
                    living.Add(player.Creature);
                }
            }
        }

        return living;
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
