using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Audio;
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
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Visuals;

namespace STS2_Things.Monsters;

/// <summary>
/// 倒悬茧 (Hanging Cocoon) — Act 1 Overgrowth weak-encounter heavy silken chrysalis.
/// Starts combat with vanilla <see cref="PlatingPower"/> (5 A0 / 6 A8, naturally decaying)
/// and alternates heavy <c>SLAM_MOVE</c> (9 A0 / 10 A9) with <c>HARDEN_MOVE</c>
/// (+5/6 single-turn Block and +2 Strength).
/// </summary>
public sealed class ThingsHangingCocoon : ThingsSpineMonster
{
    public const string SlamMoveId = "SLAM_MOVE";
    public const string HardenMoveId = "HARDEN_MOVE";

    public const int BaseInitialPlating = 5;
    public const int AscensionInitialPlating = 6;
    public const int BaseSlamDamage = 9;
    public const int AscensionSlamDamage = 10;
    public const int BaseHardenBlock = 5;
    public const int AscensionHardenBlock = 6;
    public const int HardenStrength = 2;

    protected override string AssetSlug => "hanging_cocoon";

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 28, 26);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 31, 29);

    public int InitialPlating => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionInitialPlating, BaseInitialPlating);

    public int SlamDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionSlamDamage, BaseSlamDamage);

    public int HardenBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionHardenBlock, BaseHardenBlock);

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/workbug_rock/workbug_rock_attack";

    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/workbug_silk/workbug_silk_spit";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/tough_egg/tough_egg_die";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<PlatingPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
    ]).Distinct();

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (Creature != null && Creature.IsAlive)
        {
            await PowerCmd.Apply<PlatingPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                InitialPlating,
                Creature,
                null);
        }
    }

    public override Task BeforeDeath(Creature creature)
    {
        if (creature == Creature)
        {
            (NCombatRoom.Instance?.GetCreatureNode(Creature)?.Visuals as NHangingCreatureVisuals)
                ?.NotifyDetachingForDeath();
        }

        return Task.CompletedTask;
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var slamMove = new MoveState(
            SlamMoveId,
            SlamMove,
            new SingleAttackIntent(SlamDamage));

        var hardenMove = new MoveState(
            HardenMoveId,
            HardenMove,
            new DefendIntent(),
            new BuffIntent());

        slamMove.FollowUpState = hardenMove;
        hardenMove.FollowUpState = slamMove;

        return new MonsterMoveStateMachine([slamMove, hardenMove], slamMove);
    }

    private async Task SlamMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await HangingAttackChoreography.ExecuteAttackAsync(
            this,
            targets,
            HangingAttackKind.CocoonBungeeSlam,
            CreatureAnimator.attackTrigger,
            AttackSfx,
            async () =>
            {
                if (Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
                    return;

                await DamageCmd.Attack(SlamDamage)
                    .FromMonster(this)
                    .WithNoAttackerAnim()
                    .WithHitFx("vfx/vfx_attack_blunt")
                    .Execute(null);
            },
            branchRecoilStrength: 1.35f);
    }

    private async Task HardenMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        SfxCmd.Play(CastSfx);
        await CreatureCmd.TriggerAnim(Creature, CreatureAnimator.castTrigger, 0.45f);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, HardenBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                HardenStrength,
                Creature,
                null);
        }
    }
}
