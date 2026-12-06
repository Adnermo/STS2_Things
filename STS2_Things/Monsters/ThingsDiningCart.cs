using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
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
/// 特快餐车 (Dining Cart) — Front-line destructible brass &amp; mahogany serving trolley standing
/// directly in front of <see cref="ThingsDiningCarWaiter"/> on the intact Vintage Coastal Train.
/// - Starts with <see cref="MinionPower"/> (defeating Waiter ends combat cleanly) and
///   <see cref="ThingsServiceCartPower"/> (餐车供膳).
/// - Each turn executes <c>WARM_PLATTER_MOVE</c>, steaming silver cloches to grant
///   <see cref="WaiterBlock"/> (6/8) Block to every living <see cref="ThingsDiningCarWaiter"/>
///   and <see cref="SelfBlock"/> (5/6) Block to itself.
/// - Destroying the Cart immediately strips Waiter's serving ability and
///   <see cref="ThingsTableMannersPower"/> permanently, inflicts 2 <see cref="VulnerablePower"/>
///   on Waiter, and provokes a single cartless outrage strike (+1 Strength).
/// </summary>
public sealed class ThingsDiningCart : ThingsSpineMonster
{
    public const string WarmPlatterMoveId = "WARM_PLATTER_MOVE";

    public const int BaseWaiterBlock = 6;
    public const int AscensionWaiterBlock = 8;
    public const int BaseSelfBlock = 5;
    public const int AscensionSelfBlock = 6;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 52, 46);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 58, 52);

    public int WaiterBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionWaiterBlock, BaseWaiterBlock);

    public int SelfBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionSelfBlock, BaseSelfBlock);

    public override float HpBarSizeReduction => 68f;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_buff";

    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";

    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_hurt";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/fabricator/fabricator_die";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<MinionPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsServiceCartPower>().ResolvedBigIconPath,
    ]);

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (Creature == null || !Creature.IsAlive)
            return;

        if (!Creature.HasPower<MinionPower>())
        {
            await PowerCmd.Apply<MinionPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }

        if (!Creature.HasPower<ThingsServiceCartPower>())
        {
            await PowerCmd.Apply<ThingsServiceCartPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var idle = new AnimState("idle_loop", isLooping: true);
        var cast = new AnimState("cast") { NextState = idle };
        var attack = new AnimState("attack") { NextState = idle };
        var powerUp = new AnimState("power_up") { NextState = idle };
        var hurt = new AnimState("hurt") { NextState = idle };
        var summon = new AnimState("summon") { NextState = idle };
        var revive = new AnimState("revive") { NextState = idle };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(idle, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idle);
        animator.AddAnyState(CreatureAnimator.castTrigger, cast);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attack);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUp);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurt);
        animator.AddAnyState("Summon", summon);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        return animator;
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var warmPlatter = new MoveState(
            WarmPlatterMoveId,
            WarmPlatterMove,
            new DefendIntent());
        warmPlatter.FollowUpState = warmPlatter;

        return new MonsterMoveStateMachine([warmPlatter], warmPlatter);
    }

    private async Task WarmPlatterMove(IReadOnlyList<Creature> targets)
    {
        _ = targets;
        if (Creature == null || Creature.IsDead || CombatState == null)
            return;

        SfxCmd.Play(CastSfx);
        await CreatureCmd.TriggerAnim(Creature, CreatureAnimator.castTrigger, 0.0f);
        await WaitForCombatBeatAsync(0.48f);

        foreach (Creature ally in CombatState.Enemies
                     .Where(e => e.IsAlive && e.Monster is ThingsDiningCarWaiter)
                     .ToList())
        {
            await CreatureCmd.GainBlock(ally, WaiterBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive)
        {
            await CreatureCmd.GainBlock(Creature, SelfBlock, ValueProp.Move, null);
        }

        await WaitForCombatBeatAsync(0.22f);
    }
}
