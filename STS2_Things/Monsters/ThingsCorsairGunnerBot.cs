using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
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
using STS2_Things.Visuals;

namespace STS2_Things.Monsters;

/// <summary>
/// 铳炮手水手机兵 (Gunner Bot) — Blunderbuss suppressor dispatched by <see cref="ThingsCorsairGalleon"/>.
/// Alternates <c>BLUNDERBUSS</c> (<c>11 / A9+ 13</c> dmg + <c>1 Weak</c>) and <c>PACK_POWDER</c>
/// (<c>9 / A8+ 11</c> Block + <c>2 Strength</c> self).
/// </summary>
public sealed class ThingsCorsairGunnerBot : ThingsCorsairBotBase
{
    public const string BlunderbussMoveId = "BLUNDERBUSS";
    public const string PackPowderMoveId = "PACK_POWDER";

    public const int BaseMinInitialHp = 30;
    public const int AscensionMinInitialHp = 34;
    public const int BaseMaxInitialHp = 34;
    public const int AscensionMaxInitialHp = 38;

    public const int BaseBlunderbussDamage = 11;
    public const int AscensionBlunderbussDamage = 13;
    public const int BlunderbussWeakStacks = 1;

    public const int BasePackPowderBlock = 9;
    public const int AscensionPackPowderBlock = 11;
    public const int PackPowderStrengthGain = 2;

    private const float AttackContact = 0.38f;
    private const float AttackDuration = 1.06f;
    private const float CastCue = 0.38f;
    private const float CastDuration = 0.96f;

    private const string BlunderbussShotSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_heavy_attack";
    private const string PackPowderBuffSfx = "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_buff";

    protected override string AssetSlug => "corsair_gunner_bot";

    protected override string AttackSfx => BlunderbussShotSfx;

    protected override string CastSfx => PackPowderBuffSfx;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMinInitialHp, BaseMinInitialHp);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMaxInitialHp, BaseMaxInitialHp);

    public int BlunderbussDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionBlunderbussDamage, BaseBlunderbussDamage);

    public int PackPowderBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionPackPowderBlock, BasePackPowderBlock);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
    ]).Distinct();

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var blunderbuss = new MoveState(
            BlunderbussMoveId,
            BlunderbussMove,
            new SingleAttackIntent(BlunderbussDamage),
            new DebuffIntent());

        var packPowder = new MoveState(
            PackPowderMoveId,
            PackPowderMove,
            new DefendIntent(),
            new BuffIntent());

        blunderbuss.FollowUpState = packPowder;
        packPowder.FollowUpState = blunderbuss;

        return new MonsterMoveStateMachine([blunderbuss, packPowder], blunderbuss);
    }

    private async Task BlunderbussMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await DamageCmd.Attack(BlunderbussDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", AttackContact))
            .WithAttackerFx(null, BlunderbussShotSfx)
            .WithHitFx("vfx/vfx_attack_blunt", BlunderbussShotSfx)
            .WithHitVfxNode(static target => NCorsairBattleVfx.CreateCannonImpact(target))
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var choice = new ThrowingPlayerChoiceContext();
            foreach (Creature target in targets.Where(t => t.IsAlive && t.IsPlayer).ToList())
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                await PowerCmd.Apply<WeakPower>(choice, target, BlunderbussWeakStacks, Creature, null);
            }
        }

        await FinishMotion("attack", AttackDuration);
    }

    private async Task PackPowderMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        SfxCmd.Play(PackPowderBuffSfx);
        await BeginMotion(CreatureAnimator.castTrigger, "cast", CastCue);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, PackPowderBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                PackPowderStrengthGain,
                Creature,
                null);
        }

        await FinishMotion("cast", CastDuration);
    }
}
