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
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Compatibility;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 错印活字偶 (Misprint Type-Imp) — Act 3 "Journey" (征程) Library Weak Duo monster.
/// A mischievous lead-type printing gremlin bearing a reversible vermilion/cobalt movable-type head stamp
/// that flips at the end of every enemy turn between:
/// - <see cref="ThingsBladeTypeStampPower"/> (刃字印 / Blade Glyph): taking powered Attack damage grants temporary Strength.
/// - <see cref="ThingsShieldTypeStampPower"/> (盾字印 / Shield Glyph): playing a Skill grants unpowered Block.
/// Deterministic 3-turn cycle (staggered between front phase 0 and rear phase 1):
///   - Type Slam   (铅字撞印): Single Attack 13 (A9+: 15)
///   - Proof Press (错版校对): Single Attack 7 (A9+: 8) + 8 (A7+: 10) Block
///   - Ink Roller  (墨辊连拍): Multi Attack 5x2 (A9+: 6x2)
/// </summary>
public sealed class ThingsMisprintTypeImp : ThingsSpineMonster
{
    public const string RollerTrigger = "Roller";
    public const string PressTrigger = "Press";
    public const string SwapToShieldTrigger = "SwapToShield";
    public const string SwapToBladeTrigger = "SwapToBlade";

    public const string TypeSlamMoveId = "TYPE_SLAM";
    public const string InkRollerMoveId = "INK_ROLLER";
    public const string ProofPressMoveId = "PROOF_PRESS";

    public const float TypeSlamContact = 0.48f;
    public const float TypeSlamDuration = 1.10f;
    public const float RollerFirstContact = 0.42f;
    public const float RollerSecondContact = 0.78f;
    public const float RollerDuration = 1.32f;
    public const float ProofPressContact = 0.52f;
    public const float ProofPressDuration = 1.22f;
    public const float SwapSnapMoment = 0.36f;
    public const float SwapDuration = 0.78f;

    public const string RollerSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_double";
    public const string SwapSfx = "event:/sfx/enemy/enemy_attacks/workbug_rock/workbug_rock_attack";
    public const string GlyphTriggerSfx = "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_cast_shield";

    public const int InkRollerHits = 2;

    private int _openingPhase;
    private bool _startsWithBladeStamp = true;
    private bool _isShieldStamp;

    protected override string AssetSlug => "misprint_type_imp";

    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";
    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_buff";
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_hurt";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/axebot/axebot_die";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    public int OpeningPhase => _openingPhase;
    public bool IsShieldStamp => _isShieldStamp;
    public bool IsBladeStamp => !_isShieldStamp;

    public void ConfigureInstance(bool startsWithBladeStamp, int openingPhase)
    {
        AssertMutable();
        _startsWithBladeStamp = startsWithBladeStamp;
        _isShieldStamp = !startsWithBladeStamp;
        _openingPhase = Math.Clamp(openingPhase, 0, 1);
    }

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 96, 88);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 102, 94);

    public override float HpBarSizeReduction => 75f;

    public int TypeSlamDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 15, 13);

    public int InkRollerDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 6, 5);

    public int ProofPressDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 8, 7);

    public int ProofPressBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 10, 8);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsBladeTypeStampPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsShieldTypeStampPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsMisprintTempStrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _openingPhase = 0;
        _startsWithBladeStamp = true;
        _isShieldStamp = false;
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var idleBlade = new AnimState("idle_loop", isLooping: true);
        var idleShield = new AnimState("idle_shield", isLooping: true);

        var attackBlade = new AnimState("attack") { NextState = idleBlade };
        var attackShield = new AnimState("attack_shield") { NextState = idleShield };

        var rollerBlade = new AnimState("roller") { NextState = idleBlade };
        var rollerShield = new AnimState("roller_shield") { NextState = idleShield };

        var pressBlade = new AnimState("press") { NextState = idleBlade };
        var pressShield = new AnimState("press_shield") { NextState = idleShield };

        var swapToShield = new AnimState("swap_to_shield") { NextState = idleShield };
        var swapToBlade = new AnimState("swap_to_blade") { NextState = idleBlade };

        var hurtBlade = new AnimState("hurt") { NextState = idleBlade };
        var hurtShield = new AnimState("hurt_shield") { NextState = idleShield };

        var dieBlade = new AnimState("die");
        var dieShield = new AnimState("die_shield");

        var powerUpBlade = new AnimState("press") { NextState = idleBlade };
        var powerUpShield = new AnimState("press_shield") { NextState = idleShield };

        var animator = new CreatureAnimator(_isShieldStamp ? idleShield : idleBlade, controller);

        animator.AddAnyState(CreatureAnimator.idleTrigger, idleBlade, () => !_isShieldStamp);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idleShield, () => _isShieldStamp);

        animator.AddAnyState(CreatureAnimator.attackTrigger, attackBlade, () => !_isShieldStamp);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attackShield, () => _isShieldStamp);

        animator.AddAnyState(CreatureAnimator.castTrigger, pressBlade, () => !_isShieldStamp);
        animator.AddAnyState(CreatureAnimator.castTrigger, pressShield, () => _isShieldStamp);

        animator.AddAnyState(RollerTrigger, rollerBlade, () => !_isShieldStamp);
        animator.AddAnyState(RollerTrigger, rollerShield, () => _isShieldStamp);

        animator.AddAnyState(PressTrigger, pressBlade, () => !_isShieldStamp);
        animator.AddAnyState(PressTrigger, pressShield, () => _isShieldStamp);

        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtBlade, () => !_isShieldStamp);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtShield, () => _isShieldStamp);

        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUpBlade, () => !_isShieldStamp);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUpShield, () => _isShieldStamp);

        animator.AddAnyState(CreatureAnimator.deathTrigger, dieBlade, () => !_isShieldStamp);
        animator.AddAnyState(CreatureAnimator.deathTrigger, dieShield, () => _isShieldStamp);

        animator.AddAnyState(SwapToShieldTrigger, swapToShield);
        animator.AddAnyState(SwapToBladeTrigger, swapToBlade);

        return animator;
    }

    protected override void OnBeforeAnimPlayedInCompendium(string id)
    {
        if (!IsMutable)
            return;

        _isShieldStamp = id.EndsWith("_shield", StringComparison.Ordinal) ||
                         id == "swap_to_shield";
    }

    public override void SetupSkins(MegaSprite spine, MegaSkeleton skeleton)
    {
        base.SetupSkins(spine, skeleton);

        if (spine.BoundObject is Node2D spineNode && GodotObject.IsInstanceValid(spineNode))
        {
            if (_openingPhase == 0)
            {
                spineNode.Scale = new Vector2(0.295f, 0.295f);
                spineNode.Modulate = Colors.White;
            }
            else
            {
                spineNode.Scale = new Vector2(0.278f, 0.278f);
                spineNode.Modulate = new Color(0.94f, 0.96f, 1.03f, 1f);
            }
        }
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();

        var sprite = (Sts2VersionSeam.GetCreatureNode(Creature) ?? Creature.GetCreatureNode())?.Visuals?.SpineBody;
        if (sprite != null && GodotObject.IsInstanceValid(sprite.BoundObject))
        {
            MegaAnimationState? animState = sprite.TryGetAnimationState();
            if (_isShieldStamp)
            {
                animState?.SetAnimation("idle_shield", loop: true, trackId: 0);
            }

            string expectedIdle = _isShieldStamp ? "idle_shield" : "idle_loop";
            using (TrackEntryScope(animState?.GetCurrent(0), out MegaTrackEntry? track))
            {
                if (track != null && track.GetAnimationName() == expectedIdle)
                {
                    track.SetTrackTime(_openingPhase * 0.72f);
                    sprite.BoundObject.Call("update_skeleton", 0f);
                }
            }
        }
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        _isShieldStamp = !_startsWithBladeStamp;
        var choiceContext = new ThrowingPlayerChoiceContext();

        if (_isShieldStamp)
        {
            if (!Creature.HasPower<ThingsShieldTypeStampPower>())
            {
                await PowerCmd.Apply<ThingsShieldTypeStampPower>(
                    choiceContext,
                    Creature,
                    ThingsShieldTypeStampPower.BlockGainPerSkill,
                    Creature,
                    null);
            }
        }
        else
        {
            if (!Creature.HasPower<ThingsBladeTypeStampPower>())
            {
                await PowerCmd.Apply<ThingsBladeTypeStampPower>(
                    choiceContext,
                    Creature,
                    ThingsBladeTypeStampPower.StrengthGainPerHit,
                    Creature,
                    null);
            }
        }
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy &&
            participants.Contains(Creature) &&
            Creature.IsAlive &&
            !CombatManager.Instance.IsOverOrEnding &&
            !ExternalCombatSimulationGuard.IsActive(Creature))
        {
            await FlipStampAsync(choiceContext);
        }
    }

    public async Task FlipStampAsync(PlayerChoiceContext choiceContext)
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        bool nextIsShield = !_isShieldStamp;

        if (nextIsShield)
        {
            if (Creature.GetPower<ThingsBladeTypeStampPower>() is { } bladePower)
                await PowerCmd.Remove(bladePower);
        }
        else
        {
            if (Creature.GetPower<ThingsShieldTypeStampPower>() is { } shieldPower)
                await PowerCmd.Remove(shieldPower);
        }

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        _isShieldStamp = nextIsShield;
        string trigger = nextIsShield ? SwapToShieldTrigger : SwapToBladeTrigger;
        string clip = nextIsShield ? "swap_to_shield" : "swap_to_blade";

        SfxCmd.Play(SwapSfx);
        NMisprintStampVfx.PlayStampSwap(Creature, toBlade: !nextIsShield);
        await BeginMotion(trigger, clip, SwapSnapMoment);

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (nextIsShield)
        {
            if (!Creature.HasPower<ThingsShieldTypeStampPower>())
            {
                await PowerCmd.Apply<ThingsShieldTypeStampPower>(
                    choiceContext,
                    Creature,
                    ThingsShieldTypeStampPower.BlockGainPerSkill,
                    Creature,
                    null);
            }
        }
        else
        {
            if (!Creature.HasPower<ThingsBladeTypeStampPower>())
            {
                await PowerCmd.Apply<ThingsBladeTypeStampPower>(
                    choiceContext,
                    Creature,
                    ThingsBladeTypeStampPower.StrengthGainPerHit,
                    Creature,
                    null);
            }
        }

        await FinishMotion(clip, SwapDuration);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var typeSlam = new MoveState(
            TypeSlamMoveId,
            TypeSlamMove,
            new SingleAttackIntent(TypeSlamDamage));

        var proofPress = new MoveState(
            ProofPressMoveId,
            ProofPressMove,
            new SingleAttackIntent(ProofPressDamage),
            new DefendIntent());

        var inkRoller = new MoveState(
            InkRollerMoveId,
            InkRollerMove,
            new MultiAttackIntent(InkRollerDamage, InkRollerHits));

        typeSlam.FollowUpState = proofPress;
        proofPress.FollowUpState = inkRoller;
        inkRoller.FollowUpState = typeSlam;

        MoveState[] cycle = [typeSlam, proofPress, inkRoller];
        return new MonsterMoveStateMachine(cycle, _openingPhase == 1 ? proofPress : typeSlam);
    }

    private async Task TypeSlamMove(IReadOnlyList<Creature> targets)
    {
        string clip = _isShieldStamp ? "attack_shield" : "attack";
        bool isBlade = IsBladeStamp;

        await DamageCmd.Attack(TypeSlamDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, clip, TypeSlamContact))
            .WithAttackerFx(null, AttackSfx)
            .WithHitFx("vfx/vfx_attack_blunt")
            .WithHitVfxNode(target => NMisprintStampVfx.CreateStampImpact(target, isBlade))
            .Execute(null);

        await FinishMotion(clip, TypeSlamDuration);
    }

    private async Task InkRollerMove(IReadOnlyList<Creature> targets)
    {
        string clip = _isShieldStamp ? "roller_shield" : "roller";

        await DamageCmd.Attack(InkRollerDamage)
            .WithHitCount(InkRollerHits)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(RollerTrigger, clip, RollerFirstContact))
            .OnlyPlayAnimOnce()
            .WithAttackerFx(null, RollerSfx)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(null);

        await FinishMotion(clip, RollerDuration);
    }

    private async Task ProofPressMove(IReadOnlyList<Creature> targets)
    {
        string clip = _isShieldStamp ? "press_shield" : "press";

        await DamageCmd.Attack(ProofPressDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(PressTrigger, clip, ProofPressContact))
            .WithAttackerFx(null, CastSfx)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, ProofPressBlock, ValueProp.Move, null);
        }

        await FinishMotion(clip, ProofPressDuration);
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
