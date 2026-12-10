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
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 时间扭曲之怀表 (Timewarp Pocketwatch) — Standalone Act 3 Journey corridor monster.
/// Opens combat at Midnight (<c>00:00</c>) with <see cref="ThingsTimewarpClockPower"/>; every card
/// played advances the dial by 1 hour and glides the corridor's 24-hour celestial sky forward,
/// triggering Midnight Strike every 24 cards without ending the player's turn.
/// Deterministic 3-turn rotating moveset:
///   T1 <c>REVERBERATE_MOVE</c>   — 6x3 (A0) / 7x3 (A9+) multi-hit attack.
///   T2 <c>TIME_RIPPLE_MOVE</c>   — 17 (A0) / 21 (A8+) Block + 1 Weak + 1 Vulnerable (+ 1 Frail on A9+).
///   T3 <c>PENDULUM_SLAM_MOVE</c> — 22 (A0) / 26 (A9+) heavy strike + 1 <see cref="Dazed"/> into Discard Pile.
/// </summary>
public sealed class ThingsTimewarpPocketwatch : ThingsSpineMonster
{
    public const string ReverberateTrigger = "Reverberate";
    public const string RippleTrigger = "Ripple";
    public const string PendulumSlamTrigger = "PendulumSlam";
    public const string MidnightChimeTrigger = "MidnightChime";

    public const string ReverberateMoveId = "REVERBERATE_MOVE";
    public const string TimeRippleMoveId = "TIME_RIPPLE_MOVE";
    public const string PendulumSlamMoveId = "PENDULUM_SLAM_MOVE";

    public static readonly float[] ReverberateContacts = [0.36f, 0.68f, 1.00f];
    public const float ReverberateDuration = 1.45f;
    public const float RippleRelease = 0.56f;
    public const float RippleDuration = 1.35f;
    public const float PendulumSlamContact = 0.58f;
    public const float PendulumSlamDuration = 1.40f;
    public const float MidnightChimeRelease = 0.52f;
    public const float MidnightChimeDuration = 1.50f;

    public const int PendulumSlamDazedCount = 1;

    private const string ReverberateSfx = "event:/sfx/enemy/enemy_attacks/axebot/axebot_attack_spin";
    private const string RippleSfx = "event:/sfx/enemy/enemy_attacks/obscura/obscura_attack";
    private const string SlamSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";
    private const string ChimeSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_buff";

    private bool _corridorInitialized;

    protected override string AssetSlug => "timewarp_pocketwatch";
    protected override string AttackSfx => SlamSfx;
    protected override string CastSfx => RippleSfx;
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_hurt";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/axebot/axebot_die";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 252, 232);

    public override int MaxInitialHp => MinInitialHp;

    private int ReverberateDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 7, 6);

    private int TimeRippleBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 21, 17);

    private int PendulumSlamDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 26, 22);

    private static bool AppliesFrailOnRipple =>
        AscensionHelper.HasAscension(AscensionLevel.DeadlyEnemies);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsTimewarpClockPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
        ModelDb.Power<VulnerablePower>().ResolvedBigIconPath,
        ModelDb.Power<FrailPower>().ResolvedBigIconPath,
        ModelDb.Card<Dazed>().PortraitPath,
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _corridorInitialized = false;
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var idle = new AnimState("idle_loop", isLooping: true);
        var reverberate = new AnimState("reverberate") { NextState = idle };
        var ripple = new AnimState("ripple") { NextState = idle };
        var pendulumSlam = new AnimState("pendulum_slam") { NextState = idle };
        var midnightChime = new AnimState("midnight_chime") { NextState = idle };
        var hurt = new AnimState("hurt") { NextState = idle };
        var summon = new AnimState("summon") { NextState = idle };
        var revive = new AnimState("revive") { NextState = idle };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(idle, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idle);
        animator.AddAnyState(ReverberateTrigger, reverberate);
        animator.AddAnyState(RippleTrigger, ripple);
        animator.AddAnyState(PendulumSlamTrigger, pendulumSlam);
        animator.AddAnyState(MidnightChimeTrigger, midnightChime);
        animator.AddAnyState(CreatureAnimator.attackTrigger, pendulumSlam);
        animator.AddAnyState(CreatureAnimator.castTrigger, ripple);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, midnightChime);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurt);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        animator.AddAnyState("Summon", summon);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);
        return animator;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        await EnsureClockInitializedAsync();
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await EnsureClockInitializedAsync();
    }

    private async Task EnsureClockInitializedAsync()
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        ThingsTimewarpClockPower? clock = Creature.GetPower<ThingsTimewarpClockPower>();
        if (clock == null)
        {
            clock = await PowerCmd.Apply<ThingsTimewarpClockPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }

        if (!_corridorInitialized && clock != null)
        {
            clock.UpdateDynamicVars();
            clock.SyncEnvironmentAndClockVisuals(instant: true, fadeSeconds: 0f);
            ResolveClockSync()?.SetStopped(false);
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
        if (creature == Creature && !wasRemovalPrevented)
        {
            ResolveClockSync()?.SetStopped(true);
        }
    }

    public override async Task AfterPreventingDeath(Creature creature)
    {
        await base.AfterPreventingDeath(creature);
        if (creature == Creature && Creature.IsAlive)
        {
            ResolveClockSync()?.SetStopped(false);
        }
    }

    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        await base.AfterCurrentHpChanged(creature, delta);
        if (creature == Creature && delta > 0m && Creature.IsAlive)
        {
            NTimewarpPocketwatchClockSync? clockSync = ResolveClockSync();
            if (clockSync is { IsStopped: true })
            {
                clockSync.SetStopped(false);
            }
        }
    }

    private NTimewarpPocketwatchClockSync? ResolveClockSync()
    {
        if (!IsMutable)
            return null;

        NCreature? creatureNode = Sts2VersionSeam.GetCreatureNode(Creature)
            ?? Creature.GetCreatureNode()
            ?? NCombatRoom.Instance?.RemovingCreatureNodes.FirstOrDefault(c => c.Entity == Creature);
        if (creatureNode == null ||
            !GodotObject.IsInstanceValid(creatureNode) ||
            creatureNode.Visuals == null ||
            !GodotObject.IsInstanceValid(creatureNode.Visuals))
        {
            return null;
        }

        NTimewarpPocketwatchClockSync? clockSync =
            creatureNode.Visuals.GetNodeOrNull<NTimewarpPocketwatchClockSync>("ClockSync")
            ?? creatureNode.Visuals.FindChild("ClockSync", recursive: true, owned: false) as NTimewarpPocketwatchClockSync;
        return clockSync != null && GodotObject.IsInstanceValid(clockSync) ? clockSync : null;
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var reverberateMove = new MoveState(
            ReverberateMoveId,
            ReverberateMove,
            new MultiAttackIntent(ReverberateDamage, ReverberateContacts.Length));

        var timeRippleMove = new MoveState(
            TimeRippleMoveId,
            TimeRippleMove,
            new DefendIntent(),
            new DebuffIntent());

        var pendulumSlamMove = new MoveState(
            PendulumSlamMoveId,
            PendulumSlamMove,
            new SingleAttackIntent(PendulumSlamDamage),
            new StatusIntent(PendulumSlamDazedCount));

        reverberateMove.FollowUpState = timeRippleMove;
        timeRippleMove.FollowUpState = pendulumSlamMove;
        pendulumSlamMove.FollowUpState = reverberateMove;

        return new MonsterMoveStateMachine(
            [
                reverberateMove,
                timeRippleMove,
                pendulumSlamMove,
            ],
            reverberateMove);
    }

    private async Task ReverberateMove(IReadOnlyList<Creature> targets)
    {
        int strike = 0;
        await DamageCmd.Attack(ReverberateDamage)
            .WithHitCount(ReverberateContacts.Length)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                int beat = strike++ % ReverberateContacts.Length;
                if (beat == 0)
                {
                    if (strike > 1)
                    {
                        await FinishMotion("reverberate", ReverberateDuration);
                    }

                    SfxCmd.Play(ReverberateSfx);
                    await CreatureCmd.TriggerAnim(Creature, ReverberateTrigger, 0f);
                }
                else
                {
                    SfxCmd.Play(ReverberateSfx);
                }

                float previous = beat == 0 ? 0f : ReverberateContacts[beat - 1];
                float fallback = beat == 0
                    ? ReverberateContacts[0]
                    : MathF.Max(0.18f, ReverberateContacts[beat] - previous);
                await WaitForPose("reverberate", ReverberateContacts[beat], fallback);
            })
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        await FinishMotion("reverberate", ReverberateDuration);
    }

    private async Task TimeRippleMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(RippleSfx);
        await BeginMotion(RippleTrigger, "ripple", RippleRelease);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            SfxCmd.Play(ChimeSfx);
            await CreatureCmd.GainBlock(Creature, TimeRippleBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            List<Creature> livingTargets = targets.Where(static c => c.IsAlive && c.IsPlayer).ToList();
            if (livingTargets.Count > 0)
            {
                var choiceContext = new ThrowingPlayerChoiceContext();
                await PowerCmd.Apply<WeakPower>(choiceContext, livingTargets, 1m, Creature, null);
                if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                {
                    await PowerCmd.Apply<VulnerablePower>(choiceContext, livingTargets, 1m, Creature, null);
                }
                if (AppliesFrailOnRipple && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                {
                    await PowerCmd.Apply<FrailPower>(choiceContext, livingTargets, 1m, Creature, null);
                }
            }
        }

        await FinishMotion("ripple", RippleDuration);
    }

    private async Task PendulumSlamMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(PendulumSlamDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                SfxCmd.Play(SlamSfx);
                await BeginMotion(PendulumSlamTrigger, "pendulum_slam", PendulumSlamContact);
            })
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await AddDazedToLivingPlayersAsync(targets, PendulumSlamDazedCount);
        }

        await FinishMotion("pendulum_slam", PendulumSlamDuration);
    }

    private async Task AddDazedToLivingPlayersAsync(IReadOnlyList<Creature> targets, int count)
    {
        var seenNetIds = new HashSet<ulong>();
        var livingPlayers = new List<Player>();

        foreach (Creature target in targets)
        {
            Player? player = target.Player ?? target.PetOwner;
            if (player != null && player.Creature.IsAlive && seenNetIds.Add(player.NetId))
            {
                livingPlayers.Add(player);
            }
        }

        if (livingPlayers.Count == 0 && CombatState is { } combatState)
        {
            foreach (Player player in combatState.Players)
            {
                if (player.Creature.IsAlive && seenNetIds.Add(player.NetId))
                {
                    livingPlayers.Add(player);
                }
            }
        }

        if (livingPlayers.Count == 0)
            return;

        var addedResults = new List<CardPileAddResult>();
        foreach (Player player in livingPlayers)
        {
            for (int i = 0; i < count; i++)
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || !player.Creature.IsAlive)
                    break;
                CardModel dazed = CombatState.CreateCard<Dazed>(player);
                addedResults.Add(await CardPileCmd.AddGeneratedCardToCombat(dazed, PileType.Discard, null));
            }
        }

        if (addedResults.Count > 0 && TestMode.IsOff && CombatState.IsLiveCombat())
        {
            CardCmd.PreviewCardPileAdd(addedResults, 1.2f);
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
