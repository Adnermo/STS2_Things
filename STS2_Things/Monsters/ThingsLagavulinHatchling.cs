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
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Platform;
using STS2_Things.Powers;

namespace STS2_Things.Monsters;

/// <summary>
/// 乐加维林幼体 (Lagavulin Hatchling) — Act 1B Underdocks (暗港) Weak encounter monster.
/// Opens 100% tucked inside its weathered barnacle-bone shell sleeping (<see cref="PlatingPower"/> 6/7 +
/// <see cref="ThingsJuvenileSleepPower"/> 2 + floating <see cref="NSleepingVfx"/>):
/// - Dealing unblocked damage wakes it immediately, strips Plating, and Stuns it for 1 turn;
///   otherwise it wakes naturally after 2 turns WITHOUT stun.
/// - Deterministic 4-turn awake tactical cycle tuned for Act 1 starter-deck decision-making:
///   T1 <c>DROWSY_PINCH_MOVE</c> (8/9 dmg + 1 <see cref="ThingsJuvenileSiphonPower"/> [-1 temp Str &amp; Dex]) ->
///   T2 <c>TIMID_SNIP_MOVE</c> (5/6 dmg — exact 1-point breakpoint against -1 Dex Defend!) ->
///   T3 <c>SHELL_RETREAT_MOVE</c> (10/12 Block + <see cref="ThingsShellMoltingPower"/> [+2/3 Str if unbroken!]) ->
///   T4 <c>FRANTIC_CLAW_MOVE</c> (4x2 / 5x2 multi-attack — punishes failure to crack T3 shell!) -> loop to T1.
/// </summary>
public sealed class ThingsLagavulinHatchling : ThingsSpineMonster
{
    public const string SleepMoveId = "SLEEP_MOVE";
    public const string SleepBranchId = "SLEEP_BRANCH";
    public const string DrowsyPinchMoveId = "DROWSY_PINCH_MOVE";
    public const string TimidSnipMoveId = "TIMID_SNIP_MOVE";
    public const string ShellRetreatMoveId = "SHELL_RETREAT_MOVE";
    public const string FranticClawMoveId = "FRANTIC_CLAW_MOVE";

    public const string SleepTrigger = "Sleep";
    public const string WakeTrigger = "Wake";
    public const string AttackSiphonTrigger = "AttackSiphon";
    public const string AttackSnipTrigger = "AttackSnip";
    public const string ShellTuckTrigger = "ShellTuck";
    public const string AttackDoubleTrigger = "AttackDouble";

    public const int BaseInitialPlating = 6;
    public const int AscensionInitialPlating = 7;
    public const int SleepTurns = 2;

    public const int BaseDrowsyPinchDamage = 8;
    public const int AscensionDrowsyPinchDamage = 9;
    public const int DrowsyPinchSiphonStacks = 1;

    public const int BaseTimidSnipDamage = 5;
    public const int AscensionTimidSnipDamage = 6;

    public const int BaseShellRetreatBlock = 10;
    public const int AscensionShellRetreatBlock = 12;
    public const int BaseShellMoltingStrength = 2;
    public const int AscensionShellMoltingStrength = 3;

    public const int BaseFranticClawDamage = 4;
    public const int AscensionFranticClawDamage = 5;
    public const int FranticClawHits = 2;

    private const string AwakenSfx = "event:/sfx/enemy/enemy_attacks/lagavulin_matriarch/lagavulin_matriarch_awaken";
    private const string SlamSfx = "event:/sfx/enemy/enemy_attacks/lagavulin_matriarch/lagavulin_matriarch_slam";
    private const string StabSfx = "event:/sfx/enemy/enemy_attacks/lagavulin_matriarch/lagavulin_matriarch_attack_stab";
    private const string CastSfxPath = "event:/sfx/enemy/enemy_attacks/lagavulin_matriarch/lagavulin_matriarch_cast";
    private const string DeathSfxPath = "event:/sfx/enemy/enemy_attacks/lagavulin_matriarch/lagavulin_matriarch_die";

    private bool _isAwake;
    private bool _isPlayingMoveAnim;
    private bool _lastMoltingIdleVisual;
    private NSleepingVfx? _sleepingVfx;

    public bool IsAwake
    {
        get => _isAwake;
        set
        {
            AssertMutable();
            _isAwake = value;
        }
    }

    public bool IsMolting =>
        IsAwake && Creature is { IsAlive: true, Block: > 0 } && Creature.HasPower<ThingsShellMoltingPower>();

    protected override string AssetSlug => "lagavulin_hatchling";

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 46, 42);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 50, 46);

    public int InitialPlating => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionInitialPlating, BaseInitialPlating);

    public int DrowsyPinchDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionDrowsyPinchDamage, BaseDrowsyPinchDamage);

    public int TimidSnipDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionTimidSnipDamage, BaseTimidSnipDamage);

    public int ShellRetreatBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionShellRetreatBlock, BaseShellRetreatBlock);

    public int ShellMoltingStrength => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionShellMoltingStrength, BaseShellMoltingStrength);

    public int FranticClawDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionFranticClawDamage, BaseFranticClawDamage);

    public override float HpBarSizeReduction => 32f;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.ArmorBig;

    protected override string AttackSfx => SlamSfx;

    protected override string CastSfx => CastSfxPath;

    public override string DeathSfx => DeathSfxPath;

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        SceneHelper.GetScenePath("vfx/vfx_sleeping"),
        ModelDb.Power<PlatingPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsJuvenileSleepPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsJuvenileSiphonPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsShellMoltingPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<DexterityPower>().ResolvedBigIconPath,
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _isAwake = false;
        _isPlayingMoveAnim = false;
        _lastMoltingIdleVisual = false;
        _sleepingVfx = null;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        await EnterSleepAsync();
    }

    private async Task EnterSleepAsync()
    {
        IsAwake = false;
        _lastMoltingIdleVisual = false;
        if (Creature == null || !Creature.IsAlive)
            return;

        await CreatureCmd.TriggerAnim(Creature, SleepTrigger, 0f);
        var context = new ThrowingPlayerChoiceContext();
        if (!Creature.HasPower<PlatingPower>())
        {
            await PowerCmd.Apply<PlatingPower>(context, Creature, InitialPlating, Creature, null);
        }

        if (!Creature.HasPower<ThingsJuvenileSleepPower>())
        {
            await PowerCmd.Apply<ThingsJuvenileSleepPower>(context, Creature, SleepTurns, Creature, null);
        }

        SpawnSleepingVfx();
    }

    private void SpawnSleepingVfx()
    {
        StopSleepingVfx();
        if (Creature == null || !Creature.IsAlive)
            return;

        Marker2D? marker = (Sts2VersionSeam.GetCreatureNode(Creature) ?? Creature.GetCreatureNode())
            ?.GetSpecialNode<Marker2D>("%SleepVfxPos");
        if (marker == null)
            return;

        _sleepingVfx = NSleepingVfx.Create(marker.GlobalPosition);
        if (_sleepingVfx != null)
        {
            marker.AddChildSafely(_sleepingVfx);
            _sleepingVfx.Position = Vector2.Zero;
        }
    }

    public void StopSleepingVfx()
    {
        _sleepingVfx?.Stop();
        _sleepingVfx = null;
    }

    /// <summary>
    /// Called immediately by <see cref="ThingsJuvenileSleepPower"/> when unblocked damage breaks the
    /// hatchling's dormancy (before the 1-turn Stun queues <see cref="WakeUpMove"/>).
    /// </summary>
    public async Task WakeFromDamageAsync()
    {
        if (_isAwake || Creature == null || Creature.IsDead)
            return;

        StopSleepingVfx();
        SfxCmd.Play(AwakenSfx);
        await CreatureCmd.TriggerAnim(Creature, WakeTrigger, 0.55f);
        IsAwake = true;
        _lastMoltingIdleVisual = false;
    }

    /// <summary>
    /// Stun callback when woken by damage (no-op if already visually awake), OR full wake sequence
    /// when waking naturally at countdown 0 after 2 sleeping turns.
    /// </summary>
    public async Task WakeUpMove(IReadOnlyList<Creature> _)
    {
        StopSleepingVfx();
        if (_isAwake || Creature == null || Creature.IsDead)
            return;

        SfxCmd.Play(AwakenSfx);
        await CreatureCmd.TriggerAnim(Creature, WakeTrigger, 0.55f);
        IsAwake = true;
        _lastMoltingIdleVisual = false;
    }

    public void SyncIdleVisuals()
    {
        if (Creature == null || Creature.IsDead || _isPlayingMoveAnim)
            return;

        if (!CombatManager.Instance.IsInProgress || CombatManager.Instance.IsOverOrEnding)
            return;

        bool moltingNow = IsMolting;
        if (moltingNow == _lastMoltingIdleVisual && IsAwake)
            return;

        _lastMoltingIdleVisual = moltingNow;
        TaskHelper.RunSafely(CreatureCmd.TriggerAnim(Creature, CreatureAnimator.idleTrigger, 0f));
    }

    protected override Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature == Creature)
        {
            StopSleepingVfx();
        }

        return base.OnCreatureDeathAsync(choiceContext, creature, source, wasRemovalPrevented, deathAnimLength);
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var sleepIdle = new AnimState("sleep_loop", isLooping: true);
        var hurtSleeping = new AnimState("hurt_sleeping") { NextState = sleepIdle };
        var idle = new AnimState("idle_loop", isLooping: true);
        var moltingIdle = new AnimState("molting_idle_loop", isLooping: true);

        var wakeUp = new AnimState("wake_up") { NextState = idle };
        var attackSiphon = new AnimState("attack_siphon") { NextState = idle };
        var attackSnip = new AnimState("attack_snip") { NextState = idle };
        var shellTuck = new AnimState("shell_tuck") { NextState = moltingIdle };
        var attackDouble = new AnimState("attack_double") { NextState = idle };
        var hurt = new AnimState("hurt") { NextState = idle };
        var hurtMolting = new AnimState("hurt") { NextState = moltingIdle };
        var summon = new AnimState("summon") { NextState = idle };
        var revive = new AnimState("revive") { NextState = idle };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(idle, controller);
        animator.AddAnyState(SleepTrigger, sleepIdle);
        animator.AddAnyState(WakeTrigger, wakeUp, () => !IsAwake);
        animator.AddAnyState(CreatureAnimator.idleTrigger, sleepIdle, () => !IsAwake);
        animator.AddAnyState(CreatureAnimator.idleTrigger, moltingIdle, () => IsMolting);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idle, () => IsAwake && !IsMolting);

        animator.AddAnyState(AttackSiphonTrigger, attackSiphon);
        animator.AddAnyState(AttackSnipTrigger, attackSnip);
        animator.AddAnyState(ShellTuckTrigger, shellTuck);
        animator.AddAnyState(AttackDoubleTrigger, attackDouble);

        animator.AddAnyState(CreatureAnimator.attackTrigger, attackSnip);
        animator.AddAnyState(CreatureAnimator.castTrigger, shellTuck);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, shellTuck);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtSleeping, () => !IsAwake);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtMolting, () => IsMolting);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurt, () => IsAwake && !IsMolting);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);
        animator.AddAnyState("Summon", summon);
        return animator;
    }

    protected override bool ShouldShowMoveInBestiary(string moveStateId) =>
        moveStateId != SleepMoveId && base.ShouldShowMoveInBestiary(moveStateId);

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var sleepMove = new MoveState(
            SleepMoveId,
            SleepMove,
            new SleepIntent());

        var sleepBranch = new ConditionalBranchState(SleepBranchId);

        var drowsyPinch = new MoveState(
            DrowsyPinchMoveId,
            DrowsyPinchMove,
            new SingleAttackIntent(DrowsyPinchDamage),
            new DebuffIntent());

        var timidSnip = new MoveState(
            TimidSnipMoveId,
            TimidSnipMove,
            new SingleAttackIntent(TimidSnipDamage));

        var shellRetreat = new MoveState(
            ShellRetreatMoveId,
            ShellRetreatMove,
            new DefendIntent(),
            new BuffIntent());

        var franticClaw = new MoveState(
            FranticClawMoveId,
            FranticClawMove,
            new MultiAttackIntent(FranticClawDamage, FranticClawHits));

        sleepMove.FollowUpState = sleepBranch;
        sleepBranch.AddState(sleepMove, () => Creature.HasPower<ThingsJuvenileSleepPower>());
        sleepBranch.AddState(drowsyPinch, () => !Creature.HasPower<ThingsJuvenileSleepPower>());

        drowsyPinch.FollowUpState = timidSnip;
        timidSnip.FollowUpState = shellRetreat;
        shellRetreat.FollowUpState = franticClaw;
        franticClaw.FollowUpState = drowsyPinch;

        return new MonsterMoveStateMachine(
            [sleepMove, sleepBranch, drowsyPinch, timidSnip, shellRetreat, franticClaw],
            sleepMove);
    }

    private Task SleepMove(IReadOnlyList<Creature> targets) => Task.CompletedTask;

    private async Task DrowsyPinchMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        StopSleepingVfx();
        IsAwake = true;
        _isPlayingMoveAnim = true;
        try
        {
            await DamageCmd.Attack(DrowsyPinchDamage)
                .FromMonster(this)
                .WithAttackerAnim(AttackSiphonTrigger, 0.44f)
                .WithAttackerFx(null, SlamSfx)
                .WithHitFx("vfx/vfx_attack_slash", CastSfxPath)
                .Execute(null);

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                List<Creature> livingTargets = targets.Where(t => t.IsAlive).ToList();
                if (livingTargets.Count > 0)
                {
                    await PowerCmd.Apply<ThingsJuvenileSiphonPower>(
                        new ThrowingPlayerChoiceContext(),
                        livingTargets,
                        DrowsyPinchSiphonStacks,
                        Creature,
                        null);
                }
            }

            await WaitForCombatBeatAsync(0.24f);
        }
        finally
        {
            _isPlayingMoveAnim = false;
            SyncIdleVisuals();
        }
    }

    private async Task TimidSnipMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        StopSleepingVfx();
        IsAwake = true;
        _isPlayingMoveAnim = true;
        try
        {
            await DamageCmd.Attack(TimidSnipDamage)
                .FromMonster(this)
                .WithAttackerAnim(AttackSnipTrigger, 0.34f)
                .WithAttackerFx(null, StabSfx)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(null);

            await WaitForCombatBeatAsync(0.20f);
        }
        finally
        {
            _isPlayingMoveAnim = false;
            SyncIdleVisuals();
        }
    }

    private async Task ShellRetreatMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        StopSleepingVfx();
        IsAwake = true;
        _isPlayingMoveAnim = true;
        try
        {
            SfxCmd.Play(CastSfxPath);
            await CreatureCmd.TriggerAnim(Creature, ShellTuckTrigger, 0.56f);

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await CreatureCmd.GainBlock(Creature, ShellRetreatBlock, ValueProp.Move, null);
            }

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Apply<ThingsShellMoltingPower>(
                    new ThrowingPlayerChoiceContext(),
                    Creature,
                    ShellMoltingStrength,
                    Creature,
                    null);
            }

            await WaitForCombatBeatAsync(0.22f);
        }
        finally
        {
            _isPlayingMoveAnim = false;
            _lastMoltingIdleVisual = IsMolting;
        }
    }

    private async Task FranticClawMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        StopSleepingVfx();
        IsAwake = true;
        _isPlayingMoveAnim = true;
        try
        {
            await DamageCmd.Attack(FranticClawDamage)
                .WithHitCount(FranticClawHits)
                .FromMonster(this)
                .WithAttackerAnim(AttackDoubleTrigger, 0.36f)
                .OnlyPlayAnimOnce()
                .WithAttackerFx(null, StabSfx)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(null);

            await WaitForCombatBeatAsync(0.22f);
        }
        finally
        {
            _isPlayingMoveAnim = false;
            SyncIdleVisuals();
        }
    }
}
