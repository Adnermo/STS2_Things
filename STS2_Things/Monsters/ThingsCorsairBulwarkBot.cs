using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Visuals;

namespace STS2_Things.Monsters;

/// <summary>
/// 铁盾修船机兵 (Bulwark Bot) — Armored hull-repair automaton dispatched by <see cref="ThingsCorsairGalleon"/>.
/// Alternates <c>HULL_PATCH</c> (<c>11 / A8+ 14</c> Block to live <see cref="ThingsCorsairGalleon"/> +
/// <c>11 / A8+ 14</c> Block to lowest-HP other living <see cref="ThingsCorsairBotBase"/> — never
/// <see cref="ThingsCorsairZipline"/> anchors; if no other bot is alive, only shields the ship) and
/// <c>SHIELD_BASH</c> (<c>10 / A9+ 12</c> dmg).
/// </summary>
public sealed class ThingsCorsairBulwarkBot : ThingsCorsairBotBase
{
    public const string HullPatchMoveId = "HULL_PATCH";
    public const string ShieldBashMoveId = "SHIELD_BASH";

    public const int BaseMinInitialHp = 38;
    public const int AscensionMinInitialHp = 42;
    public const int BaseMaxInitialHp = 42;
    public const int AscensionMaxInitialHp = 46;

    public const int BaseHullPatchBlock = 11;
    public const int AscensionHullPatchBlock = 14;

    public const int BaseShieldBashDamage = 10;
    public const int AscensionShieldBashDamage = 12;

    private const float CastCue = 0.38f;
    private const float CastDuration = 1.12f;
    private const float AttackContact = 0.44f;
    private const float AttackDuration = 1.02f;

    private const string RepairWardSfx = "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_buff";
    private const string ShieldBashSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_heavy_attack";

    protected override string AssetSlug => "corsair_bulwark_bot";

    protected override string AttackSfx => ShieldBashSfx;

    protected override string CastSfx => RepairWardSfx;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMinInitialHp, BaseMinInitialHp);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMaxInitialHp, BaseMaxInitialHp);

    public int HullPatchBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionHullPatchBlock, BaseHullPatchBlock);

    public int ShieldBashDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionShieldBashDamage, BaseShieldBashDamage);

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var hullPatch = new MoveState(
            HullPatchMoveId,
            HullPatchMove,
            new DefendIntent());

        var shieldBash = new MoveState(
            ShieldBashMoveId,
            ShieldBashMove,
            new SingleAttackIntent(ShieldBashDamage));

        hullPatch.FollowUpState = shieldBash;
        shieldBash.FollowUpState = hullPatch;

        return new MonsterMoveStateMachine([hullPatch, shieldBash], hullPatch);
    }

    private async Task HullPatchMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        SfxCmd.Play(RepairWardSfx);
        await BeginMotion(CreatureAnimator.castTrigger, "cast", CastCue);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            Creature? ship = FindLivingShipCreature();
            int blockAmount = HullPatchBlock;

            if (ship != null && ship.IsAlive)
            {
                NCorsairBattleVfx.PlayHullPatchPulse(Creature, ship);
                await CreatureCmd.GainBlock(ship, blockAmount, ValueProp.Move, null);
            }

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                Creature? secondaryTarget = SelectLowestHpOtherBot();
                if (secondaryTarget != null && secondaryTarget.IsAlive)
                {
                    await CreatureCmd.GainBlock(secondaryTarget, blockAmount, ValueProp.Move, null);
                }
            }
        }

        await FinishMotion("cast", CastDuration);
    }

    private async Task ShieldBashMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await DamageCmd.Attack(ShieldBashDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", AttackContact))
            .WithAttackerFx(null, ShieldBashSfx)
            .WithHitFx("vfx/vfx_attack_blunt", ShieldBashSfx)
            .Execute(null);

        await FinishMotion("attack", AttackDuration);
    }

    private Creature? SelectLowestHpOtherBot()
    {
        Creature? best = null;
        if (CombatState != null)
        {
            foreach (Creature enemy in CombatState.Enemies)
            {
                if (!enemy.IsAlive || enemy == Creature || enemy.Monster is not ThingsCorsairBotBase)
                    continue;
                if (best == null || enemy.CurrentHp < best.CurrentHp)
                    best = enemy;
            }
        }

        return best;
    }
}
