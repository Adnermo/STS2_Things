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
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 信号灯守 (Signalman) — Act 3 "征程 / Journey" 海上列车线独行普通遭遇 (Solo Train Regular).
/// A lanky, barnacle-crusted coastal railway phantom striding relentlessly on hinged iron stilt-braces
/// right outside the OpenDeck wrought-iron railing alongside the speeding express train!
///
/// Deterministic 2-turn alternating railway signal loop (all 5 classes fair, zero junk cards):
/// - 🟢 Green Light (绿灯行 / <see cref="ThingsGreenSignalPower"/>, Turn 1 &amp; odd turns):
///     * Base intent <see cref="StallRamMoveId"/>: 27 (A9: 32) dmg + 1 Weak.
///     * Counterplay: dealing 28 (A9: 32, multiplayer-scaled) TOTAL damage (unblocked + blocked;
///       Orbs/Poison/Osty/Forged Blades all count, including enemy-turn-start Poison ticks before action)
///       downgrades his intent live to <see cref="ClearWhistleMoveId"/>: 16 (A9: 19) dmg, NO Weak!
///     * After acting, switches to 🔴 Red Signal (<c>flip_to_red</c>).
/// - 🔴 Red Light (红灯停 / <see cref="ThingsRedSignalPower"/>, Turn 2 &amp; even turns):
///     * Base intent <see cref="RedHornMoveId"/>: 16 (A9: 19) dmg + 14 (A8: 17) Block + 2 Strength.
///     * Skills, Powers, and Orbs are 100% safe! Playing Attack cards stacks
///       <see cref="ThingsSignalViolationPower"/> (+4 / A9: +5 dmg per stack, max 4 stacks -> up to 32/39;
///       multiplayer threshold scales as 1P:1, 2P:2, 3P:2, 4P:3 Attacks per stack), jumping the
///       displayed intent live with a crimson horn warning chirp!
///     * After acting, clears all Violation stacks and switches back to 🟢 Green Signal (<c>flip_to_green</c>).
/// </summary>
public sealed class ThingsFoghornSignalman : ThingsSpineMonster
{
    public const int BaseMinHp = 228;
    public const int BaseMaxHp = 238;
    public const int ToughMinHp = 248;
    public const int ToughMaxHp = 258;

    public const int BaseGreenThreshold = 28;
    public const int DeadlyGreenThreshold = 32;

    public const int BaseStallRamDamage = 27;
    public const int DeadlyStallRamDamage = 32;
    public const int StallRamWeakAmount = 1;

    public const int BaseClearWhistleDamage = 16;
    public const int DeadlyClearWhistleDamage = 19;

    public const int BaseRedHornDamage = 16;
    public const int DeadlyRedHornDamage = 19;
    public const int BaseRedHornBlock = 14;
    public const int ToughRedHornBlock = 17;
    public const int RedHornStrengthGain = 2;

    public const int BaseViolationBonusPerStack = 4;
    public const int DeadlyViolationBonusPerStack = 5;
    public const int MaxViolationStacks = 4;

    public const string StallRamMoveId = "STALL_RAM_MOVE";
    public const string ClearWhistleMoveId = "CLEAR_WHISTLE_MOVE";
    public const string RedHornMoveId = "RED_HORN_MOVE";

    public const string FlipToRedTrigger = "FlipToRed";
    public const string FlipToGreenTrigger = "FlipToGreen";
    public const string AttackRamTrigger = "AttackRam";
    public const string AttackWhistleTrigger = "AttackWhistle";
    public const string AttackHornTrigger = "AttackHorn";
    public const string ViolationChirpTrigger = "ViolationChirp";

    public const float FlipSnapMoment = 0.38f;
    public const float FlipDuration = 0.80f;
    public const float RamContact = 0.48f;
    public const float RamDuration = 1.05f;
    public const float WhistleContact = 0.40f;
    public const float WhistleDuration = 0.88f;
    public const float HornContact = 0.50f;
    public const float HornDuration = 1.12f;

    private const string RamAttackSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_heavy_attack";
    private const string WhistleAttackSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_dash";
    private const string HornBlastSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_buff";
    private const string ViolationChirpSfx = "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_buff";
    private const string SignalFlipSfx = "event:/sfx/characters/regent/regent_guiding_star";

    private bool _isRedSignal;
    private bool _hasClearedGreenThisTurn;
    private MoveState? _stallRamState;
    private MoveState? _clearWhistleState;
    private MoveState? _redHornState;

    protected override string AssetSlug => "foghorn_signalman";
    protected override string AttackSfx => _isRedSignal ? HornBlastSfx : RamAttackSfx;
    protected override string CastSfx => WhistleAttackSfx;
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_hurt";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/fabricator/fabricator_die";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    public bool IsRedSignal => _isRedSignal;
    public bool HasClearedGreenThisTurn => _hasClearedGreenThisTurn;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, ToughMinHp, BaseMinHp);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, ToughMaxHp, BaseMaxHp);

    public int GreenThreshold => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, DeadlyGreenThreshold, BaseGreenThreshold);

    public int StallRamDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, DeadlyStallRamDamage, BaseStallRamDamage);

    public int ClearWhistleDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, DeadlyClearWhistleDamage, BaseClearWhistleDamage);

    public int RedHornBaseDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, DeadlyRedHornDamage, BaseRedHornDamage);

    public int RedHornBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, ToughRedHornBlock, BaseRedHornBlock);

    public int ViolationBonusPerStack => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, DeadlyViolationBonusPerStack, BaseViolationBonusPerStack);

    public int ViolationStacks =>
        IsMutable && Creature != null
            ? Math.Clamp(Creature.GetPowerAmount<ThingsSignalViolationPower>(), 0, MaxViolationStacks)
            : 0;

    /// <summary>Live Red Light foghorn base attack damage (scales immediately as Attack violations accumulate).</summary>
    public int CurrentRedHornDamage => RedHornBaseDamage + ViolationStacks * ViolationBonusPerStack;

    public static int ComputeAttacksPerViolation(int livingPlayerCount)
        => livingPlayerCount <= 1 ? 1 : (livingPlayerCount + 2) / 2;

    public int GetAttacksPerViolation()
    {
        int living = 1;
        if (CombatState is { } cs)
        {
            int count = cs.Players.Count(static p => p.Creature.IsAlive);
            if (count > 0)
                living = count;
        }
        return ComputeAttacksPerViolation(living);
    }

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsGreenSignalPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsRedSignalPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsSignalViolationPower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _isRedSignal = false;
        _hasClearedGreenThisTurn = false;
        _stallRamState = null;
        _clearWhistleState = null;
        _redHornState = null;
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var runGreen = new AnimState("run_green_loop", isLooping: true);
        var runRed = new AnimState("run_red_loop", isLooping: true);

        var flipToRed = new AnimState("flip_to_red") { NextState = runRed };
        var flipToGreen = new AnimState("flip_to_green") { NextState = runGreen };

        var attackRam = new AnimState("attack_ram") { NextState = runGreen };
        var attackWhistle = new AnimState("attack_whistle") { NextState = runGreen };
        var attackHorn = new AnimState("attack_horn") { NextState = runRed };
        var violationChirp = new AnimState("violation_chirp") { NextState = runRed };

        var hurtGreen = new AnimState("hurt_green") { NextState = runGreen };
        var hurtRed = new AnimState("hurt_red") { NextState = runRed };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(runGreen, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, runGreen, () => !_isRedSignal);
        animator.AddAnyState(CreatureAnimator.idleTrigger, runRed, () => _isRedSignal);

        animator.AddAnyState(AttackRamTrigger, attackRam);
        animator.AddAnyState(AttackWhistleTrigger, attackWhistle);
        animator.AddAnyState(AttackHornTrigger, attackHorn);
        animator.AddAnyState(ViolationChirpTrigger, violationChirp);

        animator.AddAnyState(CreatureAnimator.attackTrigger, attackRam, () => !_isRedSignal);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attackHorn, () => _isRedSignal);
        animator.AddAnyState(CreatureAnimator.castTrigger, attackWhistle, () => !_isRedSignal);
        animator.AddAnyState(CreatureAnimator.castTrigger, attackHorn, () => _isRedSignal);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, flipToRed);

        animator.AddAnyState(FlipToRedTrigger, flipToRed);
        animator.AddAnyState(FlipToGreenTrigger, flipToGreen);

        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtGreen, () => !_isRedSignal);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtRed, () => _isRedSignal);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        return animator;
    }

    protected override void OnBeforeAnimPlayedInCompendium(string id)
    {
        if (!IsMutable)
            return;

        if (id is "run_red_loop" or "attack_horn" or "violation_chirp" or "hurt_red" or "flip_to_red")
            _isRedSignal = true;
        else if (id is "run_green_loop" or "idle_loop" or "attack_ram" or "attack_whistle" or "hurt_green" or "flip_to_green")
            _isRedSignal = false;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        TryEnsureRunnerController();
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        TryEnsureRunnerController();
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        _isRedSignal = false;
        _hasClearedGreenThisTurn = false;

        if (!Creature.HasPower<ThingsGreenSignalPower>())
        {
            await PowerCmd.Apply<ThingsGreenSignalPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                GreenThreshold,
                Creature,
                null);
        }

        NFoghornSignalmanRunnerController.Active?.SetSignalRed(false);
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player)
        {
            _hasClearedGreenThisTurn = false;
            Creature.GetPower<ThingsGreenSignalPower>()?.RefreshDisplay();
            Creature.GetPower<ThingsRedSignalPower>()?.RefreshDisplay();
            Creature.GetPower<ThingsSignalViolationPower>()?.RefreshDisplay();
            TryEnsureRunnerController();
        }
        return Task.CompletedTask;
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        _stallRamState = new MoveState(
            StallRamMoveId,
            StallRamMove,
            new SingleAttackIntent(StallRamDamage),
            new DebuffIntent());

        _clearWhistleState = new MoveState(
            ClearWhistleMoveId,
            ClearWhistleMove,
            new SingleAttackIntent(ClearWhistleDamage));

        _redHornState = new MoveState(
            RedHornMoveId,
            RedHornMove,
            new SingleAttackIntent(() => CurrentRedHornDamage),
            new DefendIntent(),
            new BuffIntent());

        _stallRamState.FollowUpState = _redHornState;
        _clearWhistleState.FollowUpState = _redHornState;
        _redHornState.FollowUpState = _stallRamState;

        return new MonsterMoveStateMachine(
            [_stallRamState, _clearWhistleState, _redHornState],
            _stallRamState);
    }

    private async Task StallRamMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(StallRamDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(AttackRamTrigger, "attack_ram", RamContact))
            .WithAttackerFx(null, RamAttackSfx)
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var choiceContext = new ThrowingPlayerChoiceContext();
            foreach (Creature playerCreature in GetLivingPlayerCreatures(targets))
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                if (!playerCreature.IsAlive)
                    continue;
                await PowerCmd.Apply<WeakPower>(choiceContext, playerCreature, StallRamWeakAmount, Creature, null);
            }
        }

        await FinishMotion("attack_ram", RamDuration);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && !_isRedSignal)
        {
            await SwitchSignalAsync(new ThrowingPlayerChoiceContext(), toRed: true);
        }
    }

    private async Task ClearWhistleMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(ClearWhistleDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(AttackWhistleTrigger, "attack_whistle", WhistleContact))
            .WithAttackerFx(null, WhistleAttackSfx)
            .Execute(null);

        await FinishMotion("attack_whistle", WhistleDuration);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && !_isRedSignal)
        {
            await SwitchSignalAsync(new ThrowingPlayerChoiceContext(), toRed: true);
        }
    }

    private async Task RedHornMove(IReadOnlyList<Creature> targets)
    {
        int totalDamage = CurrentRedHornDamage;
        await DamageCmd.Attack(totalDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(AttackHornTrigger, "attack_horn", HornContact))
            .WithAttackerFx(null, HornBlastSfx)
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, RedHornBlock, ValueProp.Move, null);
            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Apply<StrengthPower>(
                    new ThrowingPlayerChoiceContext(),
                    Creature,
                    RedHornStrengthGain,
                    Creature,
                    null);
            }
        }

        await FinishMotion("attack_horn", HornDuration);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            if (Creature.GetPower<ThingsSignalViolationPower>() is { } violation)
                await PowerCmd.Remove(violation);

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && _isRedSignal)
                await SwitchSignalAsync(new ThrowingPlayerChoiceContext(), toRed: false);
        }
    }

    internal async Task DowngradeGreenMoveAsync()
    {
        if (!Creature.IsAlive ||
            CombatManager.Instance.IsOverOrEnding ||
            _isRedSignal ||
            _hasClearedGreenThisTurn ||
            IsPerformingMove)
        {
            return;
        }

        _hasClearedGreenThisTurn = true;
        if (_clearWhistleState != null && NextMove?.Id == StallRamMoveId && NextMove.CanTransitionAway)
        {
            SetMoveImmediate(_clearWhistleState, forceTransition: false);
            if (TestMode.IsOff && CombatState != null && CombatState.IsLiveCombat())
            {
                SfxCmd.Play(SignalFlipSfx);
                RefreshMonsterIntentsUi(Creature);
                NFoghornSignalmanRunnerController.Active?.TriggerGreenClearPulse();
            }
        }
        await Task.CompletedTask;
    }

    internal async Task OnRedViolationTriggeredAsync()
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || !_isRedSignal)
            return;

        Creature.GetPower<ThingsSignalViolationPower>()?.RefreshDisplay();
        if (TestMode.IsOff && CombatState.IsLiveCombat())
        {
            SfxCmd.Play(ViolationChirpSfx);
            RefreshMonsterIntentsUi(Creature);
            NFoghornSignalmanRunnerController.Active?.TriggerRedViolationFlare();
            await CreatureCmd.TriggerAnim(Creature, ViolationChirpTrigger, 0f);
        }
    }

    private async Task SwitchSignalAsync(PlayerChoiceContext choiceContext, bool toRed)
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        _isRedSignal = toRed;
        _hasClearedGreenThisTurn = false;
        string trigger = toRed ? FlipToRedTrigger : FlipToGreenTrigger;
        string clip = toRed ? "flip_to_red" : "flip_to_green";

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            SfxCmd.Play(SignalFlipSfx);

        await BeginMotion(trigger, clip, FlipSnapMoment);
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        NFoghornSignalmanRunnerController.Active?.SetSignalRed(toRed);

        if (toRed)
        {
            if (Creature.GetPower<ThingsGreenSignalPower>() is { } greenPow)
                await PowerCmd.Remove(greenPow);
            if (!Creature.HasPower<ThingsRedSignalPower>())
                await PowerCmd.Apply<ThingsRedSignalPower>(choiceContext, Creature, 1, Creature, null);
        }
        else
        {
            if (Creature.GetPower<ThingsRedSignalPower>() is { } redPow)
                await PowerCmd.Remove(redPow);
            if (Creature.GetPower<ThingsSignalViolationPower>() is { } violation)
                await PowerCmd.Remove(violation);
            if (!Creature.HasPower<ThingsGreenSignalPower>())
                await PowerCmd.Apply<ThingsGreenSignalPower>(choiceContext, Creature, GreenThreshold, Creature, null);
        }

        await FinishMotion(clip, FlipDuration);
    }

    private void TryEnsureRunnerController()
    {
        if (Creature == null || !IsMutable)
            return;

        NFoghornSignalmanRunnerController? ctrl = NFoghornSignalmanRunnerController.EnsureAttached(Creature);
        ctrl?.SetSignalRed(_isRedSignal);
    }

    private List<Creature> GetLivingPlayerCreatures(IReadOnlyList<Creature> targets)
    {
        var seenNetIds = new HashSet<ulong>();
        var living = new List<Creature>();

        foreach (Creature target in targets)
        {
            if (target.IsAlive && target.Player is { } player && seenNetIds.Add(player.NetId))
                living.Add(player.Creature);
        }

        if (CombatState is { } combatState)
        {
            foreach (Player player in combatState.Players)
            {
                if (player.Creature.IsAlive && seenNetIds.Add(player.NetId))
                    living.Add(player.Creature);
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
