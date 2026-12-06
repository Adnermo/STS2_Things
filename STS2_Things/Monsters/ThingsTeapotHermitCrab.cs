using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Powers;

namespace STS2_Things.Monsters;

/// <summary>
/// 茶壶寄居蟹 (Teapot Hermit Crab) — Act 3 "Journey" Vintage Coastal Train regular encounter monster.
/// Shelters inside a riveted brass dining-car teapot and carries innate <see cref="ThingsBoilingShellPower"/>
/// paired with vanilla <see cref="BarricadePower"/>:
/// - Its <c>Block</c> persists across turns via <see cref="BarricadePower"/> unless the player cracks it.
/// - At the start of Enemy Turn (<c>BeforeSideTurnStart</c>), if any <c>Block &gt; 0</c> remains,
///   its kettle boils over and grants <c>+1</c> <see cref="StrengthPower"/> (both A0 and A9+ <c>DeadlyEnemies</c>).
/// - Visually rattles and steams in <c>boiling_idle_loop</c> whenever <c>Block &gt; 0</c>, and cools
///   back to <c>idle_loop</c> as soon as its Block is broken.
/// - Act 3 weak-pool aligned fixed 3-move Attack+Defend cycle:
///   <c>BREW_SHELL_MOVE</c> (5/6 dmg + 5/6 self Block + 2/3 ally Block) ->
///   <c>SCALDING_POUR_MOVE</c> (4x2 / 4x2 dmg + 4/5 Block + 1 Weak) ->
///   <c>CLAW_PINCH_MOVE</c> (6/8 dmg + 5/6 Block) -> repeat.
///   Front crab (<see cref="StartsWithBrew"/> = <c>true</c>) opens with <c>BREW_SHELL_MOVE</c>;
///   rear crab (<see cref="StartsWithBrew"/> = <c>false</c>) opens with <c>CLAW_PINCH_MOVE</c>.
/// </summary>
public sealed class ThingsTeapotHermitCrab : ThingsSpineMonster
{
    public const string BrewShellMoveId = "BREW_SHELL_MOVE";
    public const string ScaldingPourMoveId = "SCALDING_POUR_MOVE";
    public const string ClawPinchMoveId = "CLAW_PINCH_MOVE";

    public const string MultiAttackTrigger = "MultiAttack";

    public const int BaseBoilingShellStrength = 1;
    public const int AscensionBoilingShellStrength = 1;

    public const int BaseBrewShellDamage = 5;
    public const int AscensionBrewShellDamage = 6;
    public const int BaseBrewSelfBlock = 5;
    public const int AscensionBrewSelfBlock = 6;
    public const int BaseBrewAllyBlock = 2;
    public const int AscensionBrewAllyBlock = 3;

    public const int BaseScaldingPourDamage = 4;
    public const int AscensionScaldingPourDamage = 4;
    public const int ScaldingPourHits = 2;
    public const int BaseScaldingPourBlock = 4;
    public const int AscensionScaldingPourBlock = 5;
    public const int ScaldingPourWeakStacks = 1;

    public const int BaseClawPinchDamage = 6;
    public const int AscensionClawPinchDamage = 8;
    public const int BaseClawPinchBlock = 5;
    public const int AscensionClawPinchBlock = 6;

    private const string KettleSteamSfx = "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_buff";
    private const string ScaldingPourSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_double";
    private const string SteamJetSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_dash";
    private const string ClawPinchSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";

    private bool _startsWithBrew;
    private bool _isPlayingMoveAnim;
    private bool _lastBoilingIdleVisual;

    public bool StartsWithBrew
    {
        get => _startsWithBrew;
        set
        {
            AssertMutable();
            _startsWithBrew = value;
        }
    }

    public bool IsBoiling => Creature is { IsAlive: true, Block: > 0 };

    protected override string AssetSlug => "teapot_hermit_crab";

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 54, 48);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 60, 54);

    public int BoilingShellStrength => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionBoilingShellStrength, BaseBoilingShellStrength);

    public int BrewShellDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionBrewShellDamage, BaseBrewShellDamage);

    public int BrewSelfBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionBrewSelfBlock, BaseBrewSelfBlock);

    public int BrewAllyBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionBrewAllyBlock, BaseBrewAllyBlock);

    public int ScaldingPourDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionScaldingPourDamage, BaseScaldingPourDamage);

    public int ScaldingPourBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionScaldingPourBlock, BaseScaldingPourBlock);

    public int ClawPinchDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionClawPinchDamage, BaseClawPinchDamage);

    public int ClawPinchBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionClawPinchBlock, BaseClawPinchBlock);

    public override float HpBarSizeReduction => 36f;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    protected override string AttackSfx => ClawPinchSfx;

    protected override string CastSfx => KettleSteamSfx;

    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_hurt";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/fabricator/fabricator_die";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsBoilingShellPower>().ResolvedBigIconPath,
        ModelDb.Power<BarricadePower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _startsWithBrew = false;
        _isPlayingMoveAnim = false;
        _lastBoilingIdleVisual = false;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (Creature != null && Creature.IsAlive)
        {
            if (!Creature.HasPower<ThingsBoilingShellPower>())
            {
                await PowerCmd.Apply<ThingsBoilingShellPower>(
                    new ThrowingPlayerChoiceContext(),
                    Creature,
                    BoilingShellStrength,
                    Creature,
                    null);
            }

            if (!Creature.HasPower<BarricadePower>())
            {
                await PowerCmd.Apply<BarricadePower>(
                    new ThrowingPlayerChoiceContext(),
                    Creature,
                    1m,
                    Creature,
                    null);
            }
        }

        _lastBoilingIdleVisual = IsBoiling;
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var calmIdle = new AnimState("idle_loop", isLooping: true);
        var boilingIdle = new AnimState("boiling_idle_loop", isLooping: true);

        var attackCalm = new AnimState("attack") { NextState = calmIdle };
        var attackBoiling = new AnimState("attack") { NextState = boilingIdle };
        var multiAttackCalm = new AnimState("multi_attack") { NextState = calmIdle };
        var multiAttackBoiling = new AnimState("multi_attack") { NextState = boilingIdle };
        var castCalm = new AnimState("cast") { NextState = calmIdle };
        var castBoiling = new AnimState("cast") { NextState = boilingIdle };
        var powerUpCalm = new AnimState("power_up") { NextState = calmIdle };
        var powerUpBoiling = new AnimState("power_up") { NextState = boilingIdle };
        var hurtCalm = new AnimState("hurt") { NextState = calmIdle };
        var hurtBoiling = new AnimState("hurt") { NextState = boilingIdle };
        var summon = new AnimState("summon") { NextState = calmIdle };
        var revive = new AnimState("revive") { NextState = calmIdle };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(calmIdle, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, boilingIdle, () => IsBoiling);
        animator.AddAnyState(CreatureAnimator.idleTrigger, calmIdle, () => !IsBoiling);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attackBoiling, () => IsBoiling);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attackCalm, () => !IsBoiling);
        animator.AddAnyState(MultiAttackTrigger, multiAttackBoiling, () => IsBoiling);
        animator.AddAnyState(MultiAttackTrigger, multiAttackCalm, () => !IsBoiling);
        animator.AddAnyState(CreatureAnimator.castTrigger, castBoiling, () => IsBoiling);
        animator.AddAnyState(CreatureAnimator.castTrigger, castCalm, () => !IsBoiling);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUpBoiling, () => IsBoiling);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUpCalm, () => !IsBoiling);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtBoiling, () => IsBoiling);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtCalm, () => !IsBoiling);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);
        animator.AddAnyState("Summon", summon);
        return animator;
    }

    /// <summary>
    /// Synchronizes idle animation between <c>boiling_idle_loop</c> (when <c>Block &gt; 0</c>) and
    /// <c>idle_loop</c> (when <c>Block == 0</c>) without interrupting an active move animation.
    /// </summary>
    public void SyncBoilingIdleVisuals()
    {
        if (Creature == null || Creature.IsDead || _isPlayingMoveAnim)
            return;

        if (!CombatManager.Instance.IsInProgress || CombatManager.Instance.IsOverOrEnding)
            return;

        bool boilingNow = IsBoiling;
        if (boilingNow == _lastBoilingIdleVisual)
            return;

        _lastBoilingIdleVisual = boilingNow;
        TaskHelper.RunSafely(CreatureCmd.TriggerAnim(Creature, CreatureAnimator.idleTrigger, 0.0f));
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var brewShell = new MoveState(
            BrewShellMoveId,
            BrewShellMove,
            new SingleAttackIntent(BrewShellDamage),
            new DefendIntent());

        var scaldingPour = new MoveState(
            ScaldingPourMoveId,
            ScaldingPourMove,
            new MultiAttackIntent(ScaldingPourDamage, ScaldingPourHits),
            new DefendIntent(),
            new DebuffIntent());

        var clawPinch = new MoveState(
            ClawPinchMoveId,
            ClawPinchMove,
            new SingleAttackIntent(ClawPinchDamage),
            new DefendIntent());

        brewShell.FollowUpState = scaldingPour;
        scaldingPour.FollowUpState = clawPinch;
        clawPinch.FollowUpState = brewShell;

        MoveState initialState = StartsWithBrew ? brewShell : clawPinch;
        return new MonsterMoveStateMachine([brewShell, scaldingPour, clawPinch], initialState);
    }

    private async Task BrewShellMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _isPlayingMoveAnim = true;
        try
        {
            await DamageCmd.Attack(BrewShellDamage)
                .FromMonster(this)
                .WithAttackerAnim(CreatureAnimator.powerUpTrigger, 0.42f)
                .WithAttackerFx(null, KettleSteamSfx)
                .WithHitFx("vfx/vfx_attack_blunt", ClawPinchSfx)
                .Execute(null);

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await CreatureCmd.GainBlock(Creature, BrewSelfBlock, ValueProp.Move, null);
            }

            if (Creature.IsAlive && CombatState != null && !CombatManager.Instance.IsOverOrEnding)
            {
                List<Creature> otherAllies = CombatState.Enemies
                    .Where(e => e != Creature && e.IsAlive)
                    .ToList();
                foreach (Creature ally in otherAllies)
                {
                    if (ally.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                    {
                        await CreatureCmd.GainBlock(ally, BrewAllyBlock, ValueProp.Move, null);
                    }
                }
            }

            await WaitForCombatBeatAsync(0.24f);
        }
        finally
        {
            _isPlayingMoveAnim = false;
            SyncBoilingIdleVisuals();
        }
    }

    private async Task ScaldingPourMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _isPlayingMoveAnim = true;
        try
        {
            await DamageCmd.Attack(ScaldingPourDamage)
                .WithHitCount(ScaldingPourHits)
                .FromMonster(this)
                .WithAttackerAnim(MultiAttackTrigger, 0.36f)
                .WithAttackerFx(null, ScaldingPourSfx)
                .WithHitFx("vfx/vfx_attack_blunt", SteamJetSfx)
                .Execute(null);

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await CreatureCmd.GainBlock(Creature, ScaldingPourBlock, ValueProp.Move, null);
            }

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                List<Creature> livingTargets = targets.Where(t => t.IsAlive).ToList();
                if (livingTargets.Count > 0)
                {
                    await PowerCmd.Apply<WeakPower>(
                        new ThrowingPlayerChoiceContext(),
                        livingTargets,
                        ScaldingPourWeakStacks,
                        Creature,
                        null);
                }
            }

            await WaitForCombatBeatAsync(0.22f);
        }
        finally
        {
            _isPlayingMoveAnim = false;
            SyncBoilingIdleVisuals();
        }
    }

    private async Task ClawPinchMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _isPlayingMoveAnim = true;
        try
        {
            await DamageCmd.Attack(ClawPinchDamage)
                .FromMonster(this)
                .WithAttackerAnim(CreatureAnimator.attackTrigger, 0.40f)
                .WithAttackerFx(null, ClawPinchSfx)
                .WithHitFx("vfx/vfx_attack_blunt", ClawPinchSfx)
                .Execute(null);

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await CreatureCmd.GainBlock(Creature, ClawPinchBlock, ValueProp.Move, null);
            }

            await WaitForCombatBeatAsync(0.20f);
        }
        finally
        {
            _isPlayingMoveAnim = false;
            SyncBoilingIdleVisuals();
        }
    }
}
