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
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Cards;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 燃煤胃炉 (Coalbelly Furnace) — Act 3 "Journey" (征程) Train-exclusive Elite encounter set in the
/// ruined parallel-forest train carriage.
/// Coupled directly to <see cref="ThingsBoilerPressurePower"/> (锅炉气压), a physical Spine Track 1
/// pressure-gauge overlay (<c>gauge_0</c>..<c>gauge_5</c>), and <see cref="NJourneyTrainBackground"/>'s
/// adjacent parallel steam train choreography:
/// - Deterministic 3-turn cycle:
///   * T1 <c>STOKER_SHOVEL</c> (喷渣): 18 (A9+: 21) dmg (+6 / A9+: +8 while <see cref="IsHighPressure"/>) + 18 (A8+: 22) Block + shuffles 2 <see cref="ThingsSlagCoal"/> into each living player's Draw Pile.
///   * T2 <c>CINDER_RAKE</c> (溅火星): 10 (A9+: 12) × 2 hits (or × 3 hits while <see cref="IsHighPressure"/>) + raises pressure by <see cref="ComputeCinderRakePressureGain"/> (clamped at <c>MaxPressure - 1</c>).
///   * T3 <c>WHISTLE_CANNON</c> (汽笛炮): 28 (A9+: 32) dmg (+6 / A9+: +8 while <see cref="IsHighPressure"/>) + 3 (A9+: 4) Strength + shuffles 2 <see cref="ThingsSlagCoal"/> into each living player's Draw Pile.
/// - Cursor-preserving Overpressure Blowout interrupt:
///   * Feeding <see cref="ThingsSlagCoal"/> to hit <see cref="MaxPressure"/> immediately blows open the firebox door
///     (<c>blowout -&gt; idle_open</c>), strips ALL Block, applies 1 stack of native <see cref="VulnerablePower"/>,
///     and swaps overhead intent live to <c>PRESSURE_VENT</c> (泄压, <see cref="StunIntent"/>).
///   * Executing <c>PRESSURE_VENT</c> (泄压) vents relief steam, slams the door shut (<c>reclose -&gt; idle_loop</c>),
///     resets pressure to 0, and resumes the exact interrupted cycle move.
/// </summary>
public sealed class ThingsCoalbellyFurnace : ThingsSpineMonster
{
    public const string StokerShovelMoveId = "STOKER_SHOVEL";
    public const string CinderRakeMoveId = "CINDER_RAKE";
    public const string WhistleCannonMoveId = "WHISTLE_CANNON";
    public const string PressureVentMoveId = "PRESSURE_VENT";
    public const string PostVentBranchId = "POST_VENT_BRANCH";

    public const string RakeDoubleTrigger = "RakeDouble";
    public const string RakeTripleTrigger = "RakeTriple";
    public const string WhistleCannonTrigger = "WhistleCannon";
    public const string BlowoutTrigger = "Blowout";
    public const string RecloseTrigger = "Reclose";

    // Exact Spine clip timing contract matching tools/CoalbellyFurnaceRig
    public const float AttackContact = 0.48f;
    public const float AttackDuration = 1.12f;
    public const float RakeDoubleHit1 = 0.40f;
    public const float RakeDoubleHit2 = 0.78f;
    public const float RakeDoubleDuration = 1.32f;
    public const float RakeTripleHit1 = 0.36f;
    public const float RakeTripleHit2 = 0.68f;
    public const float RakeTripleHit3 = 1.00f;
    public const float RakeTripleDuration = 1.56f;
    public const float WhistleContact = 0.62f;
    public const float WhistleDuration = 1.36f;
    public const float BlowoutSnap = 0.32f;
    public const float BlowoutDuration = 0.84f;
    public const float RecloseSnap = 0.42f;
    public const float RecloseDuration = 0.80f;

    public const int InitialPressure = 1;
    public const int GaugeOverlayTrackId = 1;
    public const int MaxGaugeBucket = 5;

    public const int BaseMinInitialHp = 300;
    public const int AscensionMinInitialHp = 324;
    public const int BaseMaxInitialHp = 316;
    public const int AscensionMaxInitialHp = 340;

    public const int BaseHighPressureAttackBonus = 6;
    public const int AscensionHighPressureAttackBonus = 8;

    public const int BaseStokerShovelDamage = 18;
    public const int AscensionStokerShovelDamage = 21;
    public const int BaseStokerShovelBlock = 18;
    public const int AscensionStokerShovelBlock = 22;
    public const int StokerShovelCoalCount = 2;

    public const int BaseCinderRakeDamage = 10;
    public const int AscensionCinderRakeDamage = 12;
    public const int BaseCinderRakeHits = 2;
    public const int HighPressureCinderRakeHits = 3;

    public const int BaseWhistleCannonDamage = 28;
    public const int AscensionWhistleCannonDamage = 32;
    public const int BaseWhistleCannonStrengthGain = 3;
    public const int AscensionWhistleCannonStrengthGain = 4;
    public const int WhistleCannonCoalCount = 2;

    public const int BlowoutVulnerableStacks = 1;

    // Verified vanilla FMOD event paths
    private const string ShovelSteamSfx = "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_buff";
    private const string WhistleSirenSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_buff";
    private const string WhistleBlastSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_flamethrower";
    private const string HeavySlamSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_heavy_attack";
    private const string RakeSingleSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";
    private const string RakeMultiSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_double";
    private const string BlowoutStunSfx = "event:/sfx/enemy/enemy_attacks/workbug_rock/workbug_rock_stun";

    private bool _isDoorBlownOpen;
    private int _lastGaugeBucket = -1;
    private string _resumeAfterVentMoveId = StokerShovelMoveId;

    private MoveState? _stokerShovelState;
    private MoveState? _cinderRakeState;
    private MoveState? _whistleCannonState;
    private MoveState? _pressureVentState;

    protected override string AssetSlug => "coalbelly_furnace";

    public bool IsDoorBlownOpen => _isDoorBlownOpen;

    public string ResumeAfterVentMoveId => _resumeAfterVentMoveId;

    // Safe read-only expression helper for intentgraph2 live blown-open graph (0 = Slag Belch, 1 = Cinder Spray, 2 = Whistle Cannon).
    internal int IgResumeAfterVentIndex => _resumeAfterVentMoveId switch
    {
        CinderRakeMoveId => 1,
        WhistleCannonMoveId => 2,
        _ => 0,
    };

    public int CurrentPressure =>
        TryGetCreature()?.GetPower<ThingsBoilerPressurePower>()?.CurrentPressure ?? InitialPressure;

    public int MaxPressure =>
        TryGetCreature()?.GetPower<ThingsBoilerPressurePower>()?.MaxPressure
        ?? ThingsBoilerPressurePower.ComputeMaxPressure(TryGetCombatState());

    public bool IsHighPressure => !_isDoorBlownOpen && CurrentPressure >= MaxPressure - 1;

    public static int GetHighPressureAttackBonus() => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionHighPressureAttackBonus, BaseHighPressureAttackBonus);

    public static int ComputeCinderRakePressureGain(ICombatState? combatState)
        => ThingsBoilerPressurePower.ComputeEffectiveLivingPlayerCount(combatState);

    public int HighPressureAttackBonus => GetHighPressureAttackBonus();

    public int CurrentStokerShovelDamage =>
        StokerShovelDamage + (IsHighPressure ? HighPressureAttackBonus : 0);

    public int CurrentCinderRakeHits => IsHighPressure ? HighPressureCinderRakeHits : BaseCinderRakeHits;

    public int CurrentCinderRakePressureGain => ComputeCinderRakePressureGain(TryGetCombatState());

    public int CurrentWhistleCannonDamage =>
        WhistleCannonDamage + (IsHighPressure ? HighPressureAttackBonus : 0);

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMinInitialHp, BaseMinInitialHp);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMaxInitialHp, BaseMaxInitialHp);

    public int StokerShovelDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionStokerShovelDamage, BaseStokerShovelDamage);

    public int StokerShovelBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionStokerShovelBlock, BaseStokerShovelBlock);

    public int CinderRakeDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionCinderRakeDamage, BaseCinderRakeDamage);

    public int WhistleCannonDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionWhistleCannonDamage, BaseWhistleCannonDamage);

    public int WhistleCannonStrengthGain => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionWhistleCannonStrengthGain, BaseWhistleCannonStrengthGain);

    public override bool CanChangeScale => false;

    public override float HpBarSizeReduction => 10f;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    protected override string AttackSfx => HeavySlamSfx;

    protected override string CastSfx => WhistleSirenSfx;

    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_hurt";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_die";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsBoilerPressurePower>().ResolvedBigIconPath,
        ModelDb.Card<ThingsSlagCoal>().PortraitPath,
        ModelDb.Power<VulnerablePower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _isDoorBlownOpen = false;
        _lastGaugeBucket = -1;
        _resumeAfterVentMoveId = StokerShovelMoveId;
        _stokerShovelState = null;
        _cinderRakeState = null;
        _whistleCannonState = null;
        _pressureVentState = null;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (Creature != null && Creature.IsAlive && !Creature.HasPower<ThingsBoilerPressurePower>())
        {
            await PowerCmd.Apply<ThingsBoilerPressurePower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                InitialPressure,
                Creature,
                null);
        }

        SyncEnvironmentVisuals(CurrentPressure, MaxPressure, _isDoorBlownOpen);
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var idleLoop = new AnimState("idle_loop", isLooping: true);
        var idleOpen = new AnimState("idle_open", isLooping: true);

        var attack = new AnimState("attack") { NextState = idleLoop };
        var rakeDouble = new AnimState("rake_double") { NextState = idleLoop };
        var rakeTriple = new AnimState("rake_triple") { NextState = idleLoop };
        var whistleCannon = new AnimState("whistle_cannon") { NextState = idleLoop };
        var blowout = new AnimState("blowout") { NextState = idleOpen };
        var reclose = new AnimState("reclose") { NextState = idleLoop };
        var hurt = new AnimState("hurt") { NextState = idleLoop };
        var hurtOpen = new AnimState("hurt_open") { NextState = idleOpen };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(_isDoorBlownOpen ? idleOpen : idleLoop, controller);

        animator.AddAnyState(CreatureAnimator.idleTrigger, idleLoop, () => !_isDoorBlownOpen);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idleOpen, () => _isDoorBlownOpen);

        animator.AddAnyState(CreatureAnimator.attackTrigger, attack);
        animator.AddAnyState(CreatureAnimator.castTrigger, whistleCannon);
        animator.AddAnyState(RakeDoubleTrigger, rakeDouble);
        animator.AddAnyState(RakeTripleTrigger, rakeTriple);
        animator.AddAnyState(WhistleCannonTrigger, whistleCannon);
        animator.AddAnyState(BlowoutTrigger, blowout);
        animator.AddAnyState(RecloseTrigger, reclose);

        animator.AddAnyState(CreatureAnimator.hitTrigger, hurt, () => !_isDoorBlownOpen);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtOpen, () => _isDoorBlownOpen);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);

        int bucket = ComputeGaugeBucket(CurrentPressure, MaxPressure, _isDoorBlownOpen);
        ApplyGaugeOverlayToSprite(controller, bucket);
        _lastGaugeBucket = bucket;
        return animator;
    }

    protected override void OnBeforeAnimPlayedInCompendium(string id)
    {
        if (!IsMutable)
            return;

        _isDoorBlownOpen = id is "idle_open" or "hurt_open" or "blowout";
    }

    public static int ComputeGaugeBucket(int currentPressure, int maxPressure, bool isDoorBlownOpen)
        => isDoorBlownOpen
            ? 0
            : Math.Clamp((int)Math.Round(5.0 * currentPressure / Math.Max(1, maxPressure)), 0, MaxGaugeBucket);

    public static bool ApplyGaugeOverlayToSprite(MegaSprite? sprite, int bucket)
    {
        if (sprite == null || !GodotObject.IsInstanceValid(sprite.BoundObject))
            return false;

        string animName = $"gauge_{Math.Clamp(bucket, 0, MaxGaugeBucket)}";
        if (!sprite.HasAnimation(animName))
            return false;

        MegaAnimationState? state = sprite.TryGetAnimationState();
        if (state == null)
            return false;

        state.SetAnimation(animName, loop: true, trackId: GaugeOverlayTrackId);
        return true;
    }

    /// <summary>
    /// Syncs the physical Spine Track 1 pressure gauge needle (<c>gauge_0</c>..<c>gauge_5</c>)
    /// and drives <see cref="NJourneyTrainBackground"/>'s adjacent parallel forest steam train
    /// speed gear and carriage alignment based on current Boiler Pressure.
    /// </summary>
    public void SyncEnvironmentVisuals(
        int pressure,
        int maxPressure,
        bool isBlownOpen,
        bool triggerBlowoutFx = false,
        bool triggerRedlineFx = false)
    {
        int safeMax = Math.Max(1, maxPressure);
        int bucket = ComputeGaugeBucket(pressure, safeMax, isBlownOpen);
        if (_lastGaugeBucket != bucket && Creature != null)
        {
            var creatureNode = GetCreatureNode(Creature)
                ?? (TestMode.IsOff ? Creature.GetCreatureNode() : null);
            MegaSprite? spineBody = creatureNode?.Visuals?.SpineBody;
            if (ApplyGaugeOverlayToSprite(spineBody, bucket))
            {
                _lastGaugeBucket = bucket;
            }
        }

        NJourneyTrainBackground? bg = NJourneyTrainBackground.FindActiveBackground();
        if (bg == null)
            return;

        // Keep speed gear & warning/brake FX responsive, but never slide the parallel train consist
        // while JourneyProps combat session owns the active armed interior carriage hitbox & intent.
        bool canDriveParallelTrain = !bg.IsParallelTrainCombatControlled;
        if (canDriveParallelTrain)
            bg.SetParallelAutoChoreography(false);

        if (isBlownOpen || triggerBlowoutFx)
        {
            bg.SetTrainSpeedGear(0);
            if (triggerBlowoutFx)
                bg.TriggerEmergencyBrakeFx();
            if (canDriveParallelTrain)
            {
                bg.SetParallelTrainState(NJourneyTrainBackground.ParallelTrainMotionState.Accelerating);
                bg.SetParallelTargetCar(NJourneyTrainBackground.ParallelTrainCarKind.Locomotive);
            }
        }
        else if (pressure <= 0)
        {
            bg.SetTrainSpeedGear(0);
            if (canDriveParallelTrain)
            {
                bg.SetParallelTrainState(NJourneyTrainBackground.ParallelTrainMotionState.Accelerating);
                bg.SetParallelTargetCar(NJourneyTrainBackground.ParallelTrainCarKind.Locomotive);
            }
        }
        else if (pressure == 1)
        {
            bg.SetTrainSpeedGear(1);
            if (canDriveParallelTrain)
            {
                bg.SetParallelTrainState(NJourneyTrainBackground.ParallelTrainMotionState.Matching);
                bg.SetParallelTargetCar(NJourneyTrainBackground.ParallelTrainCarKind.GrandPassenger);
            }
        }
        else if (pressure >= safeMax - 1)
        {
            bg.SetTrainSpeedGear(4);
            if (triggerRedlineFx)
                bg.TriggerRedlineWarningFx();
            if (canDriveParallelTrain)
            {
                bg.SetParallelTrainState(NJourneyTrainBackground.ParallelTrainMotionState.Decelerating);
                bg.SetParallelTargetCar(NJourneyTrainBackground.ParallelTrainCarKind.ObservationCaboose);
            }
        }
        else
        {
            bg.SetTrainSpeedGear(pressure >= safeMax - 2 ? 3 : 2);
            if (canDriveParallelTrain)
            {
                bg.SetParallelTrainState(NJourneyTrainBackground.ParallelTrainMotionState.Decelerating);
                bg.SetParallelTargetCar(NJourneyTrainBackground.ParallelTrainCarKind.DiningSalon);
            }
        }
    }

    public void RefreshDynamicIntents()
    {
        if (Creature != null && Creature.IsAlive && TestMode.IsOff)
        {
            RefreshMonsterIntentsUi(Creature);
        }
    }

    /// <summary>
    /// Called by <see cref="ThingsSlagCoal"/> when a player shovels coal into the firebox.
    /// Raises Boiler Pressure by <paramref name="pressureDelta"/> (<c>allowBlowout: true</c>),
    /// triggering <see cref="TriggerOverpressureBlowoutAsync"/> upon hitting <see cref="MaxPressure"/>.
    /// </summary>
    public async Task FeedSlagCoalAsync(
        PlayerChoiceContext choiceContext,
        Creature? feeder,
        int pressureDelta = ThingsSlagCoal.PressureGain)
    {
        if (Creature == null || Creature.IsDead || CombatState == null || CombatManager.Instance.IsOverOrEnding)
            return;

        NBoilerSteamVfx.PlayCoalFeed(Creature);
        SfxCmd.Play(ShovelSteamSfx);

        if (Creature.GetPower<ThingsBoilerPressurePower>() is { } boiler)
        {
            await boiler.AdjustPressureAsync(choiceContext, pressureDelta, allowBlowout: true);
        }
    }

    internal void OnPressureChanged(int oldPressure, int newPressure, int maxPressure, bool enteredRedline)
    {
        if (Creature == null || Creature.IsDead)
            return;

        SyncEnvironmentVisuals(newPressure, maxPressure, _isDoorBlownOpen, triggerRedlineFx: enteredRedline);
        RefreshDynamicIntents();
        if (enteredRedline)
        {
            SfxCmd.Play(WhistleSirenSfx);
        }
    }

    /// <summary>
    /// Immediately interrupts the furnace upon hitting <see cref="MaxPressure"/> from player-fed coal:
    /// preserves the exact interrupted cycle move, blows open the firebox door, strips all Block,
    /// applies 1 stack of native <see cref="VulnerablePower"/>, and flips intent live to <c>PRESSURE_VENT</c>.
    /// </summary>
    public async Task TriggerOverpressureBlowoutAsync(PlayerChoiceContext choiceContext)
    {
        if (Creature == null ||
            Creature.IsDead ||
            CombatState == null ||
            CombatManager.Instance.IsOverOrEnding ||
            _isDoorBlownOpen)
        {
            return;
        }

        string? effectiveId = ThingsSurrender.ResolveEffectiveMoveId(this);
        if (effectiveId is StokerShovelMoveId or CinderRakeMoveId or WhistleCannonMoveId)
        {
            _resumeAfterVentMoveId = effectiveId;
        }

        _isDoorBlownOpen = true;

        if (Creature.Block > 0)
        {
            await LoseBlock(choiceContext, Creature, Creature.Block, Creature);
        }

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        bool hadVulnerable = Creature.HasPower<VulnerablePower>();
        bool duringEnemyTurn = CombatState.CurrentSide == CombatSide.Enemy;
        VulnerablePower? selfVuln = await PowerCmd.Apply<VulnerablePower>(
            choiceContext,
            Creature,
            BlowoutVulnerableStacks,
            Creature,
            null);
        if (duringEnemyTurn && !hadVulnerable && selfVuln != null)
        {
            selfVuln.SkipNextDurationTick = true;
        }

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        SyncEnvironmentVisuals(CurrentPressure, MaxPressure, isBlownOpen: true, triggerBlowoutFx: true);
        SfxCmd.Play(BlowoutStunSfx);
        SfxCmd.Play(WhistleSirenSfx);
        NBoilerSteamVfx.PlayBlowout(Creature);

        await BeginMotion(BlowoutTrigger, "blowout", BlowoutSnap);

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (_pressureVentState != null)
        {
            SetMoveImmediate(_pressureVentState, forceTransition: true);
            RefreshDynamicIntents();
        }

        Creature.GetPower<ThingsBoilerPressurePower>()?.RefreshDisplay();
        await FinishMotion("blowout", BlowoutDuration);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        _stokerShovelState = new MoveState(
            StokerShovelMoveId,
            StokerShovelMove,
            new SingleAttackIntent(() => CurrentStokerShovelDamage),
            new DefendIntent(),
            new StatusIntent(StokerShovelCoalCount));

        _cinderRakeState = new MoveState(
            CinderRakeMoveId,
            CinderRakeMove,
            new MultiAttackIntent(CinderRakeDamage, () => CurrentCinderRakeHits),
            new BuffIntent());

        _whistleCannonState = new MoveState(
            WhistleCannonMoveId,
            WhistleCannonMove,
            new SingleAttackIntent(() => CurrentWhistleCannonDamage),
            new BuffIntent(),
            new StatusIntent(WhistleCannonCoalCount));

        _pressureVentState = new MoveState(
            PressureVentMoveId,
            PressureVentMove,
            new StunIntent())
        {
            MustPerformOnceBeforeTransitioning = true,
        };

        var postVentBranch = new ConditionalBranchState(PostVentBranchId);
        postVentBranch.AddState(_cinderRakeState, () => _resumeAfterVentMoveId == CinderRakeMoveId);
        postVentBranch.AddState(_whistleCannonState, () => _resumeAfterVentMoveId == WhistleCannonMoveId);
        postVentBranch.AddState(
            _stokerShovelState,
            () => _resumeAfterVentMoveId != CinderRakeMoveId && _resumeAfterVentMoveId != WhistleCannonMoveId);

        _stokerShovelState.FollowUpState = _cinderRakeState;
        _cinderRakeState.FollowUpState = _whistleCannonState;
        _whistleCannonState.FollowUpState = _stokerShovelState;
        _pressureVentState.FollowUpState = postVentBranch;

        return new MonsterMoveStateMachine(
            [
                _stokerShovelState,
                _cinderRakeState,
                _whistleCannonState,
                _pressureVentState,
                postVentBranch,
            ],
            _stokerShovelState);
    }

    private async Task StokerShovelMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await DamageCmd.Attack(CurrentStokerShovelDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", AttackContact))
            .WithAttackerFx(null, ShovelSteamSfx)
            .WithHitFx("vfx/vfx_attack_blunt", HeavySlamSfx)
            .WithHitVfxNode(static target => NBoilerSteamVfx.CreateShovelSlam(target))
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, StokerShovelBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await AddSlagCoalToDrawPilesAsync(targets, StokerShovelCoalCount);
        }

        await FinishMotion("attack", AttackDuration);
    }

    private async Task CinderRakeMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        bool triple = IsHighPressure;
        int hits = triple ? HighPressureCinderRakeHits : BaseCinderRakeHits;
        string trigger = triple ? RakeTripleTrigger : RakeDoubleTrigger;
        string anim = triple ? "rake_triple" : "rake_double";
        float firstHit = triple ? RakeTripleHit1 : RakeDoubleHit1;
        float duration = triple ? RakeTripleDuration : RakeDoubleDuration;

        await DamageCmd.Attack(CinderRakeDamage)
            .WithHitCount(hits)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(trigger, anim, firstHit))
            .OnlyPlayAnimOnce()
            .WithAttackerFx(null, RakeMultiSfx)
            .WithHitFx("vfx/vfx_attack_slash", RakeSingleSfx)
            .WithHitVfxNode(static target => NBoilerSteamVfx.CreateShovelSlam(target))
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding &&
            Creature.GetPower<ThingsBoilerPressurePower>() is { } boiler)
        {
            // Self-stoking scales with effective living players and stops at MaxPressure - 1
            // so players own the final coal blowout trigger.
            int pressureGain = ComputeCinderRakePressureGain(CombatState);
            await boiler.AdjustPressureAsync(
                new ThrowingPlayerChoiceContext(),
                pressureGain,
                allowBlowout: false);
        }

        await FinishMotion(anim, duration);
    }

    private async Task WhistleCannonMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await DamageCmd.Attack(CurrentWhistleCannonDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(WhistleCannonTrigger, "whistle_cannon", WhistleContact))
            .WithAttackerFx(null, WhistleSirenSfx)
            .WithHitFx("vfx/vfx_attack_blunt", WhistleBlastSfx)
            .WithHitVfxNode(static target => NBoilerSteamVfx.CreateWhistleBlast(target))
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                WhistleCannonStrengthGain,
                Creature,
                null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await AddSlagCoalToDrawPilesAsync(targets, WhistleCannonCoalCount);
        }

        await FinishMotion("whistle_cannon", WhistleDuration);
    }

    private async Task PressureVentMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        NBoilerSteamVfx.PlaySteamVent(Creature);
        SfxCmd.Play(ShovelSteamSfx);

        await BeginMotion(RecloseTrigger, "reclose", RecloseSnap);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            _isDoorBlownOpen = false;
            if (Creature.GetPower<ThingsBoilerPressurePower>() is { } boiler)
            {
                await boiler.ResetAfterVentAsync(new ThrowingPlayerChoiceContext());
            }

            SyncEnvironmentVisuals(0, MaxPressure, isBlownOpen: false);
            RefreshDynamicIntents();
        }

        await FinishMotion("reclose", RecloseDuration);
        await WaitForCombatBeatAsync(0.18f);
    }

    private static async Task AddSlagCoalToDrawPilesAsync(IReadOnlyList<Creature> targets, int count)
    {
        IReadOnlyList<Creature> living = targets.Where(t => t.IsAlive && t.IsPlayer).ToList();
        if (living.Count == 0 || count <= 0)
            return;

        await CardPileCmd.AddToCombatAndPreview<ThingsSlagCoal>(
            living,
            PileType.Draw,
            count,
            null,
            CardPilePosition.Random);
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
        MegaSprite? sprite = (GetCreatureNode(Creature) ?? Creature.GetCreatureNode())?.Visuals?.SpineBody;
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
