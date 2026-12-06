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
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Visuals;

namespace STS2_Things.Monsters;

/// <summary>
/// 倒挂绒虫 (Hanging Worm) — Act 1 Overgrowth weak-encounter hanging canopy larva.
/// Cycles between a multi-hit <c>BITE_MOVE</c> (2×2 A0 / 2×3 A9) and defensive scaling
/// <c>CURL_MOVE</c> (+4/5 Block and +1 Strength). Encounter spawns two staggered worms,
/// with the right worm using the <c>moss</c> Spine skin and opening with <c>CURL_MOVE</c>.
/// </summary>
public sealed class ThingsHangingWorm : ThingsSpineMonster
{
    public const string BiteMoveId = "BITE_MOVE";
    public const string CurlMoveId = "CURL_MOVE";

    public const int BiteDamage = 2;
    public const int BaseBiteHitCount = 2;
    public const int AscensionBiteHitCount = 3;
    public const int BaseCurlBlock = 4;
    public const int AscensionCurlBlock = 5;
    public const int CurlStrength = 1;

    private bool _startWithCurl;
    private bool _useMossSkin;

    public override bool CanChangeScale => false;

    public bool StartWithCurl
    {
        get => _startWithCurl;
        set
        {
            AssertMutable();
            _startWithCurl = value;
        }
    }

    public bool UseMossSkin
    {
        get => _useMossSkin;
        set
        {
            AssertMutable();
            _useMossSkin = value;
        }
    }

    protected override string AssetSlug => "hanging_worm";

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 22, 20);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 25, 23);

    public int BiteHitCount => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionBiteHitCount, BaseBiteHitCount);

    public int CurlBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionCurlBlock, BaseCurlBlock);

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Insect;

    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/workbug_egg/workbug_egg_attack";

    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/workbug_silk/workbug_silk_spit";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/workbug_silk/workbug_silk_die";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _startWithCurl = false;
        _useMossSkin = false;
    }

    public override void SetupSkins(MegaSprite spine, MegaSkeleton skeleton)
    {
        if (!UseMossSkin)
            return;

        MegaSkeletonDataResource? data = skeleton.GetData();
        MegaSkin? mossSkin = data?.FindSkin("moss");
        if (mossSkin != null)
        {
            skeleton.SetSkin(mossSkin);
            skeleton.SetSlotsToSetupPose();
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
        var biteMove = new MoveState(
            BiteMoveId,
            BiteMove,
            new MultiAttackIntent(BiteDamage, BiteHitCount));

        var curlMove = new MoveState(
            CurlMoveId,
            CurlMove,
            new DefendIntent(),
            new BuffIntent());

        biteMove.FollowUpState = curlMove;
        curlMove.FollowUpState = biteMove;

        MoveState initialState = StartWithCurl ? curlMove : biteMove;
        return new MonsterMoveStateMachine([biteMove, curlMove], initialState);
    }

    private async Task BiteMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await HangingAttackChoreography.ExecuteAttackAsync(
            this,
            targets,
            HangingAttackKind.WormSilkBite,
            CreatureAnimator.attackTrigger,
            AttackSfx,
            async () =>
            {
                if (Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
                    return;

                await DamageCmd.Attack(BiteDamage)
                    .WithHitCount(BiteHitCount)
                    .OnlyPlayAnimOnce()
                    .FromMonster(this)
                    .WithNoAttackerAnim()
                    .WithHitFx("vfx/vfx_bite")
                    .Execute(null);
            },
            branchRecoilStrength: 0.85f);
    }

    private async Task CurlMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        SfxCmd.Play(CastSfx);
        await CreatureCmd.TriggerAnim(Creature, CreatureAnimator.castTrigger, 0.45f);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, CurlBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                CurlStrength,
                Creature,
                null);
        }
    }
}
