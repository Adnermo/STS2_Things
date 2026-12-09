using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Cards;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Monsters;

/// <summary>
/// 司闸鬼 (Brake Fiend) — Act 3 "Journey" Vintage Coastal Train-exclusive Elite monster.
/// Coupled directly to <see cref="NJourneyTrainBackground"/> speed, crimson alarm lighting, and a physical
/// Spine Track 1 chest speedometer needle (<c>gauge_0</c>..<c>gauge_5</c>):
/// - Innate <see cref="ThingsTrainSpeedPower"/> (疾驰车速, Gears 0–5, starts at Gear 1).
/// - Every <c>3 * livingPlayers</c> cards played raises Train Speed by +1 Gear.
/// - Gear 3–5 (High Speed): all living players draw +1 extra card at turn start, while <c>CHAIN_WHIP_MOVE</c>
///   scales live from 2 hits to 3 hits.
/// - Gear 5 (Redline): immediately triggers Redline Lurch — flings up to 1 random remaining unplayed card in the
///   triggering player's Hand to Discard, flashes the carriage red, and snaps intent LIVE to
///   <c>EMERGENCY_BRAKE_MOVE</c> (紧急急刹).
/// - <c>EMERGENCY_BRAKE_MOVE</c>: yanks the crimson brake lever, slams the coastal train to a screeching halt
///   with flashing red alarm lights, deals Gear-scaled inertia damage (<c>14 + 5×Gear</c> / A9+ <c>16 + 6×Gear</c>),
///   flings any Retained cards in players' Hands to Discard, resets Speed to Gear 0, vents pressure
///   (applying 1 full player turn of <see cref="VulnerablePower"/> to itself!), and gains <c>+1</c> permanent
///   <see cref="StrengthPower"/> after dealing damage.
/// - Turn Cycle:
///   * Turn 1: <c>THROTTLE_SURGE_MOVE</c> (19/22 dmg + 14/18 Block + Speed +1)
///   * Turn 2: <c>CHAIN_WHIP_MOVE</c> (9/10 × 2 hits, or × 3 hits at Gear >= 3)
///   * Turn 3 Branch: Gear >= 3 -> <c>EMERGENCY_BRAKE_MOVE</c>; Gear &lt;= 2 -> <c>PRESSURE_STROKE_MOVE</c> (21/25 dmg + +3/+4 Str + Speed +1)
///   * After Emergency Brake (Gear 0): <c>REPRESSURIZE_MOVE</c> (14/17 dmg + 16/20 Block + sets Speed to Gear 2) -> back to <c>CHAIN_WHIP_MOVE</c>.
/// </summary>
public sealed class ThingsBrakeFiend : ThingsSpineMonster
{
    public const string ThrottleSurgeMoveId = "THROTTLE_SURGE_MOVE";
    public const string ChainWhipMoveId = "CHAIN_WHIP_MOVE";
    public const string PressureStrokeMoveId = "PRESSURE_STROKE_MOVE";
    public const string EmergencyBrakeMoveId = "EMERGENCY_BRAKE_MOVE";
    public const string RepressurizeMoveId = "REPRESSURIZE_MOVE";

    public const string AlertTrigger = "Alert";
    public const string MultiAttackTrigger = "MultiAttack";
    public const string PullBrakeTrigger = "PullBrake";
    public const string RepressurizeTrigger = "Repressurize";

    public const int InitialGear = 1;
    public const int HighSpeedGearThreshold = 3;
    public const int MaxGear = 5;
    public const int RedlineInertiaDiscardCount = 1;
    public const int EmergencyBrakeSelfVulnerable = 1;
    public const int EmergencyBrakeStrengthGain = 1;

    public const int BaseThrottleDamage = 19;
    public const int AscensionThrottleDamage = 22;
    public const int BaseThrottleBlock = 14;
    public const int AscensionThrottleBlock = 18;

    public const int BaseChainWhipDamage = 9;
    public const int AscensionChainWhipDamage = 10;
    public const int BaseChainWhipHits = 2;
    public const int HighSpeedChainWhipHits = 3;

    public const int BasePressureStrokeDamage = 21;
    public const int AscensionPressureStrokeDamage = 25;
    public const int BasePressureStrokeStrengthGain = 3;
    public const int AscensionPressureStrokeStrengthGain = 4;

    public const int BaseEmergencyBrakeDamage = 14;
    public const int AscensionEmergencyBrakeDamage = 16;
    public const int BasePerGearBrakeDamage = 5;
    public const int AscensionPerGearBrakeDamage = 6;

    public const int BaseRepressurizeDamage = 14;
    public const int AscensionRepressurizeDamage = 17;
    public const int BaseRepressurizeBlock = 16;
    public const int AscensionRepressurizeBlock = 20;
    public const int RepressurizeTargetGear = 2;

    private const string ThrottleSteamSfx = "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_buff";
    private const string AlarmSirenSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_buff";
    private const string BrakeSlamSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_heavy_attack";
    private const string BrakeDashSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_dash";
    private const string ChainSingleSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";
    private const string ChainMultiSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_double";

    private const int GaugeOverlayTrackId = 1;

    private bool _hasAlertedRedline;
    private int _lastGaugeVisual = -1;
    private MoveState? _emergencyBrakeState;

    public int CurrentGear => TryGetCreature()?.GetPower<ThingsTrainSpeedPower>()?.CurrentGear ?? InitialGear;

    public bool IsHighSpeed => CurrentGear >= HighSpeedGearThreshold;

    public bool IsRedline => CurrentGear >= MaxGear || NextMove?.Id == EmergencyBrakeMoveId;

    protected override string AssetSlug => "brake_fiend";

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 314, 292);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 330, 308);

    public int ThrottleDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionThrottleDamage, BaseThrottleDamage);

    public int ThrottleBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionThrottleBlock, BaseThrottleBlock);

    public int ChainWhipDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionChainWhipDamage, BaseChainWhipDamage);

    public int PressureStrokeDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionPressureStrokeDamage, BasePressureStrokeDamage);

    public int PressureStrokeStrengthGain => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionPressureStrokeStrengthGain, BasePressureStrokeStrengthGain);

    public int EmergencyBrakeBaseDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionEmergencyBrakeDamage, BaseEmergencyBrakeDamage);

    public int EmergencyBrakePerGearDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionPerGearBrakeDamage, BasePerGearBrakeDamage);

    public int RepressurizeDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionRepressurizeDamage, BaseRepressurizeDamage);

    public int RepressurizeBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionRepressurizeBlock, BaseRepressurizeBlock);

    public int ComputeChainWhipHits(int gear)
        => gear >= HighSpeedGearThreshold ? HighSpeedChainWhipHits : BaseChainWhipHits;

    public int CurrentChainWhipHits => ComputeChainWhipHits(CurrentGear);

    public int ComputeEmergencyBrakeDamage(int gear)
        => EmergencyBrakeBaseDamage + Math.Clamp(gear, 0, MaxGear) * EmergencyBrakePerGearDamage;

    public int CurrentEmergencyBrakeDamage => ComputeEmergencyBrakeDamage(CurrentGear);

    public override float HpBarSizeReduction => 72f;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    protected override string AttackSfx => BrakeSlamSfx;

    protected override string CastSfx => AlarmSirenSfx;

    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_hurt";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/fabricator/fabricator_die";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsTrainSpeedPower>().ResolvedBigIconPath,
        ModelDb.Power<VulnerablePower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _hasAlertedRedline = false;
        _lastGaugeVisual = -1;
        _emergencyBrakeState = null;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (Creature != null && Creature.IsAlive && !Creature.HasPower<ThingsTrainSpeedPower>())
        {
            await PowerCmd.Apply<ThingsTrainSpeedPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                InitialGear,
                Creature,
                null);
        }

        SyncGearVisuals(CurrentGear);
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var calmIdle = new AnimState("idle_loop", isLooping: true);
        var highSpeedIdle = new AnimState("high_speed_idle_loop", isLooping: true);
        var redlineIdle = new AnimState("redline_idle_loop", isLooping: true);

        var alert = new AnimState("alert") { NextState = redlineIdle };
        var attack = new AnimState("attack") { NextState = calmIdle };
        var multiAttack = new AnimState("multi_attack") { NextState = highSpeedIdle };
        var pullBrake = new AnimState("pull_brake") { NextState = calmIdle };
        var repressurize = new AnimState("repressurize") { NextState = calmIdle };
        var hurtCalm = new AnimState("hurt") { NextState = calmIdle };
        var hurtRedline = new AnimState("hurt_redline") { NextState = redlineIdle };
        var summon = new AnimState("summon") { NextState = calmIdle };
        var revive = new AnimState("revive") { NextState = calmIdle };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(calmIdle, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, redlineIdle, () => IsRedline);
        animator.AddAnyState(CreatureAnimator.idleTrigger, highSpeedIdle, () => !IsRedline && IsHighSpeed);
        animator.AddAnyState(CreatureAnimator.idleTrigger, calmIdle, () => !IsRedline && !IsHighSpeed);
        animator.AddAnyState(AlertTrigger, alert);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attack);
        animator.AddAnyState(MultiAttackTrigger, multiAttack);
        animator.AddAnyState(PullBrakeTrigger, pullBrake);
        animator.AddAnyState(RepressurizeTrigger, repressurize);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtRedline, () => IsRedline);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtCalm, () => !IsRedline);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);
        animator.AddAnyState("Summon", summon);

        // Immediately lock Track 1 speedometer needle to current gear on animator build.
        ApplyGaugeOverlayToSprite(controller, CurrentGear);
        return animator;
    }

    public static void ApplyGaugeOverlayToSprite(MegaSprite? sprite, int gear)
    {
        if (sprite == null || !Godot.GodotObject.IsInstanceValid(sprite.BoundObject))
            return;

        MegaAnimationState? state = sprite.TryGetAnimationState();
        if (state == null)
            return;

        string animName = $"gauge_{Math.Clamp(gear, 0, MaxGear)}";
        state.SetAnimation(animName, loop: true, trackId: GaugeOverlayTrackId);
    }

    /// <summary>
    /// Syncs Brake Fiend's physical chest speedometer needle (Spine Track 1) and the live
    /// <see cref="NJourneyTrainBackground"/> coastal scenery speed / crimson alarm lamps.
    /// </summary>
    public void SyncGearVisuals(int gear, bool triggerRedlineWarningFx = false, bool triggerEmergencyBrakeFx = false)
    {
        int clamped = Math.Clamp(gear, 0, MaxGear);
        if (_lastGaugeVisual != clamped && Creature != null)
        {
            _lastGaugeVisual = clamped;
            if (NCombatRoom.Instance?.GetCreatureNode(Creature)?.Visuals?.SpineBody is { } spineBody)
            {
                ApplyGaugeOverlayToSprite(spineBody, clamped);
            }
        }

        if (NJourneyTrainBackground.FindActiveBackground() is { } trainBg)
        {
            if (triggerEmergencyBrakeFx)
            {
                trainBg.TriggerEmergencyBrakeFx();
            }
            else
            {
                trainBg.SetTrainSpeedGear(clamped);
                if (triggerRedlineWarningFx)
                    trainBg.TriggerRedlineWarningFx();
            }
        }
    }

    public void RefreshDynamicIntents()
    {
        if (Creature != null && Creature.IsAlive)
        {
            Sts2VersionSeam.RefreshMonsterIntentsUi(Creature);
        }
    }

    public async Task SyncRedlineStanceOnTurnStartAsync()
    {
        if (Creature == null || Creature.IsDead || !IsRedline || _hasAlertedRedline)
            return;
        if (CombatState == null || CombatManager.Instance.IsOverOrEnding)
            return;

        _hasAlertedRedline = true;
        SyncGearVisuals(CurrentGear, triggerRedlineWarningFx: true);
        SfxCmd.Play(AlarmSirenSfx);
        await CreatureCmd.TriggerAnim(Creature, AlertTrigger, 0.0f);
    }

    public Task OnGearReachedRedlineFromEnemyAsync()
    {
        if (Creature == null || Creature.IsDead || CombatState == null || CombatManager.Instance.IsOverOrEnding)
            return Task.CompletedTask;

        SyncGearVisuals(MaxGear, triggerRedlineWarningFx: true);
        if (_emergencyBrakeState != null && NextMove?.Id != EmergencyBrakeMoveId &&
            !ThingsSurrender.TryDeferBehindTransientOverride(this, _emergencyBrakeState))
        {
            if (!IsPerformingMove)
            {
                SetMoveImmediate(_emergencyBrakeState, forceTransition: true);
                RefreshDynamicIntents();
            }
            else if (NextMove != null && ThingsSurrender.IsTransientOverrideMove(NextMove))
            {
                NextMove.FollowUpState = _emergencyBrakeState;
            }
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// Invoked immediately by <see cref="ThingsTrainSpeedPower"/> whenever Train Speed advances.
    /// Updates live intents, sweeps the Spine Track 1 chest speedometer needle, speeds up the train backdrop,
    /// and on hitting Gear 5 (Redline) during a player turn triggers Redline Lurch (discards up to 1 random
    /// remaining unplayed card from that player's Hand and snaps intent LIVE to <c>EMERGENCY_BRAKE_MOVE</c>).
    /// </summary>
    public async Task OnGearChangedAsync(
        int oldGear,
        int newGear,
        Player? triggeringPlayer,
        CardModel? playedCard,
        PlayerChoiceContext choiceContext)
    {
        if (Creature == null || Creature.IsDead || CombatState == null || CombatManager.Instance.IsOverOrEnding)
            return;

        bool hitRedline = newGear >= MaxGear && oldGear < MaxGear;
        SyncGearVisuals(newGear, triggerRedlineWarningFx: hitRedline);

        if (hitRedline)
        {
            _hasAlertedRedline = true;
            if (_emergencyBrakeState != null && NextMove?.Id != EmergencyBrakeMoveId &&
                !ThingsSurrender.TryDeferBehindTransientOverride(this, _emergencyBrakeState))
            {
                if (!IsPerformingMove)
                {
                    SetMoveImmediate(_emergencyBrakeState, forceTransition: true);
                }
                else if (NextMove != null && ThingsSurrender.IsTransientOverrideMove(NextMove))
                {
                    NextMove.FollowUpState = _emergencyBrakeState;
                }
            }

            RefreshDynamicIntents();
            SfxCmd.Play(AlarmSirenSfx);
            await CreatureCmd.TriggerAnim(Creature, AlertTrigger, 0.0f);

            // Redline Inertia Hand-Fling: violent overspeed lurch flings up to 1 random unplayed card in Hand!
            if (triggeringPlayer != null && triggeringPlayer.Creature.IsAlive)
            {
                List<CardModel> candidates = PileType.Hand.GetPile(triggeringPlayer).Cards
                    .Where(c => c != playedCard)
                    .ToList();
                List<CardModel> flung = [];
                while (flung.Count < RedlineInertiaDiscardCount && candidates.Count > 0)
                {
                    CardModel? picked = triggeringPlayer.RunState.Rng.CombatCardSelection.NextItem(candidates);
                    if (picked == null)
                        break;
                    candidates.Remove(picked);
                    flung.Add(picked);
                }

                if (flung.Count > 0)
                {
                    if (CombatState?.CurrentSide != CombatSide.Player)
                    {
                        await CardPileCmd.Add(flung, PileType.Discard);
                    }
                    else
                    {
                        PlayerChoiceContext discardContext = choiceContext is ThrowingPlayerChoiceContext
                            ? new BlockingPlayerChoiceContext()
                            : choiceContext;
                        await CardCmd.Discard(discardContext, flung);
                    }
                }
            }
        }
        else
        {
            // Refresh dynamic hit count (Chain Whip 2->3 at Gear 3) or brake damage live!
            RefreshDynamicIntents();
            if (newGear == HighSpeedGearThreshold && oldGear < HighSpeedGearThreshold)
            {
                SfxCmd.Play(ThrottleSteamSfx);
                await CreatureCmd.TriggerAnim(Creature, CreatureAnimator.idleTrigger, 0.0f);
            }
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var throttleSurge = new MoveState(
            ThrottleSurgeMoveId,
            ThrottleSurgeMove,
            new SingleAttackIntent(ThrottleDamage),
            new DefendIntent(),
            new BuffIntent());

        var chainWhip = new MoveState(
            ChainWhipMoveId,
            ChainWhipMove,
            new MultiAttackIntent(ChainWhipDamage, () => CurrentChainWhipHits));

        var pressureStroke = new MoveState(
            PressureStrokeMoveId,
            PressureStrokeMove,
            new SingleAttackIntent(PressureStrokeDamage),
            new BuffIntent());

        // Leave MustPerformOnceBeforeTransitioning false so native overrides (ThingsSurrender, Stun)
        // can interrupt EMERGENCY_BRAKE_MOVE; postEmergencyBrakeBranch prevents RollMove from skipping it
        // if redline is reached before PrepareForNextTurn (EmergencyBrakeMove resets Gear to 0).
        var emergencyBrake = new MoveState(
            EmergencyBrakeMoveId,
            EmergencyBrakeMove,
            new SingleAttackIntent(() => CurrentEmergencyBrakeDamage),
            new DebuffIntent(),
            new BuffIntent());

        var repressurize = new MoveState(
            RepressurizeMoveId,
            RepressurizeMove,
            new SingleAttackIntent(RepressurizeDamage),
            new DefendIntent(),
            new BuffIntent());

        var speedBranch = new ConditionalBranchState("SPEED_BRANCH");
        speedBranch.AddState(emergencyBrake, () => CurrentGear >= HighSpeedGearThreshold);
        speedBranch.AddState(pressureStroke, () => CurrentGear < HighSpeedGearThreshold);

        var postThrottleBranch = new ConditionalBranchState("POST_THROTTLE_BRANCH");
        postThrottleBranch.AddState(emergencyBrake, () => CurrentGear >= MaxGear);
        postThrottleBranch.AddState(chainWhip, () => CurrentGear < MaxGear);

        var postEmergencyBrakeBranch = new ConditionalBranchState("POST_EMERGENCY_BRAKE_BRANCH");
        postEmergencyBrakeBranch.AddState(emergencyBrake, () => CurrentGear >= MaxGear);
        postEmergencyBrakeBranch.AddState(repressurize, () => CurrentGear < MaxGear);

        _emergencyBrakeState = emergencyBrake;

        throttleSurge.FollowUpState = postThrottleBranch;
        chainWhip.FollowUpState = speedBranch;
        pressureStroke.FollowUpState = postThrottleBranch;
        emergencyBrake.FollowUpState = postEmergencyBrakeBranch;
        repressurize.FollowUpState = postThrottleBranch;

        return new MonsterMoveStateMachine(
            [
                throttleSurge,
                chainWhip,
                pressureStroke,
                emergencyBrake,
                repressurize,
                speedBranch,
                postThrottleBranch,
                postEmergencyBrakeBranch,
            ],
            throttleSurge);
    }

    private async Task ThrottleSurgeMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _hasAlertedRedline = false;
        await DamageCmd.Attack(ThrottleDamage)
            .FromMonster(this)
            .WithAttackerAnim(CreatureAnimator.attackTrigger, 0.50f)
            .WithAttackerFx(null, ThrottleSteamSfx)
            .WithHitFx("vfx/vfx_attack_blunt", ChainSingleSfx)
            .Execute(null);

        if (Creature.IsAlive)
        {
            await CreatureCmd.GainBlock(Creature, ThrottleBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive && Creature.GetPower<ThingsTrainSpeedPower>() is { } speed)
        {
            await speed.AdjustGearAsync(new ThrowingPlayerChoiceContext(), +1);
        }

        await WaitForCombatBeatAsync(0.22f);
    }

    private async Task ChainWhipMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        int hits = CurrentChainWhipHits;
        await DamageCmd.Attack(ChainWhipDamage)
            .WithHitCount(hits)
            .FromMonster(this)
            .WithAttackerAnim(MultiAttackTrigger, 0.34f)
            .WithAttackerFx(null, ChainMultiSfx)
            .WithHitFx("vfx/vfx_attack_slash", ChainSingleSfx)
            .Execute(null);

        await WaitForCombatBeatAsync(0.22f);
    }

    private async Task PressureStrokeMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await DamageCmd.Attack(PressureStrokeDamage)
            .FromMonster(this)
            .WithAttackerAnim(CreatureAnimator.attackTrigger, 0.52f)
            .WithAttackerFx(null, BrakeDashSfx)
            .WithHitFx("vfx/vfx_attack_blunt", BrakeSlamSfx)
            .Execute(null);

        if (Creature.IsAlive)
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                PressureStrokeStrengthGain,
                Creature,
                null);
        }

        if (Creature.IsAlive && Creature.GetPower<ThingsTrainSpeedPower>() is { } speed)
        {
            await speed.AdjustGearAsync(new ThrowingPlayerChoiceContext(), +1);
        }

        await WaitForCombatBeatAsync(0.24f);
    }

    private async Task EmergencyBrakeMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        int gearAtBrake = CurrentGear;
        int brakeDamage = ComputeEmergencyBrakeDamage(gearAtBrake);
        _hasAlertedRedline = false;

        // Slam the train background into screeching crimson halt right as the lever slams down!
        SyncGearVisuals(0, triggerEmergencyBrakeFx: true);

        await DamageCmd.Attack(brakeDamage)
            .FromMonster(this)
            .WithAttackerAnim(PullBrakeTrigger, 0.54f)
            .WithAttackerFx(null, AlarmSirenSfx)
            .WithHitFx("vfx/vfx_attack_blunt", BrakeSlamSfx)
            .Execute(null);

        // Inertia flings any remaining unplayed/Retained cards still held in living players' Hands into Discard!
        // Matches vanilla CombatManager.FlushPlayerHand so enemy-turn flush never triggers Sly auto-play
        // or ThrowingPlayerChoiceContext.SignalPlayerChoiceBegun (F2 8b251f91).
        if (Creature.IsAlive && CombatState != null && !CombatManager.Instance.IsOverOrEnding)
        {
            foreach (Player player in CombatState.Players)
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                if (!player.Creature.IsAlive)
                    continue;

                List<CardModel> remainingInHand = PileType.Hand.GetPile(player).Cards.ToList();
                if (remainingInHand.Count > 0)
                {
                    await CardPileCmd.Add(remainingInHand, PileType.Discard);
                }
            }
        }

        // Depressurize: reset Train Speed to Gear 0, expose Brake Fiend to 1 full player turn of Vulnerable,
        // and grant +1 permanent Strength so card-spamming never permanently shuts down scaling.
        if (Creature.IsAlive)
        {
            if (Creature.GetPower<ThingsTrainSpeedPower>() is { } speed)
            {
                await speed.SetGearDirectAsync(new ThrowingPlayerChoiceContext(), 0, triggerEmergencyFx: true);
            }

            bool hadVulnerable = Creature.HasPower<VulnerablePower>();
            VulnerablePower? selfVuln = await PowerCmd.Apply<VulnerablePower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                EmergencyBrakeSelfVulnerable,
                Creature,
                null);
            if (!hadVulnerable && selfVuln != null)
            {
                // Preserve exact 1 full player turn of Vulnerable across this enemy turn's end-of-turn tick.
                selfVuln.SkipNextDurationTick = true;
            }

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Apply<StrengthPower>(
                    new ThrowingPlayerChoiceContext(),
                    Creature,
                    EmergencyBrakeStrengthGain,
                    Creature,
                    null);
            }
        }

        await WaitForCombatBeatAsync(0.28f);
    }

    private async Task RepressurizeMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _hasAlertedRedline = false;
        await DamageCmd.Attack(RepressurizeDamage)
            .FromMonster(this)
            .WithAttackerAnim(RepressurizeTrigger, 0.52f)
            .WithAttackerFx(null, ThrottleSteamSfx)
            .WithHitFx("vfx/vfx_attack_blunt", ChainSingleSfx)
            .Execute(null);

        if (Creature.IsAlive)
        {
            await CreatureCmd.GainBlock(Creature, RepressurizeBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive && Creature.GetPower<ThingsTrainSpeedPower>() is { } speed)
        {
            await speed.SetGearDirectAsync(new ThrowingPlayerChoiceContext(), RepressurizeTargetGear);
        }

        await WaitForCombatBeatAsync(0.22f);
    }
}
