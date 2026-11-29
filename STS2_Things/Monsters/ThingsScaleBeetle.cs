using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
///     放缩巨甲虫 — Overgrowth Boss
///     开局: 重构（全员 15 层缩小 + 自身 15 层放大）+ 常驻 ThingsScaleBeetlePower
///     循环: 撕咬 → 触角鞭打 → 汲缩（全员固定 -10 层缩小，自身固定 +2 力量）→ 撕咬 → 触角鞭打 → 蜕壳（14 格挡 + 15 层放大 + 全员 10 层缩小）→ 循环
///     ThingsScaleBeetlePower: 对玩家造成未被抵挡的伤害时，该玩家获得 5 层缩小
/// </summary>
public sealed class ThingsScaleBeetle : ThingsSpineMonster
{
    private const int MoltBlock = 14;
    private const decimal MoltScaleUpAmount = 15m;
    private const decimal MoltScaleDownAmount = 10m;
    private const decimal SiphonShrinkAmount = 10m;
    private const decimal SiphonStrengthAmount = 2m;
    public const float BiteContact = 0.68f;
    public const float ReconstructRelease = 0.76f;
    public const float MoltRelease = 0.80f;
    public const float SiphonRelease = 1.12f;
    public static readonly float[] WhipContacts = [0.60f, 1.12f, 1.68f];

    private bool _nextUtilityIsSiphon = true;

    private bool NextUtilityIsSiphon
    {
        get => _nextUtilityIsSiphon;
        set
        {
            AssertMutable();
            _nextUtilityIsSiphon = value;
        }
    }

    // Match the creature's beetle body and scale-changing cast to its vanilla kin.
    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/shrinker_beetle/shrinker_beetle_attack";
    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/shrinker_beetle/shrinker_beetle_cast";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/shrinker_beetle/shrinker_beetle_die";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Insect;
    public override float HpBarSizeReduction => 110f;
    public override Vector2 ExtraDeathVfxPadding => new(2.3f, 2.1f);

    public override bool CanChangeScale => true;

    protected override void AddExtraAnimationStates(CreatureAnimator animator, AnimState idle)
    {
        animator.AddAnyState("Whip", new AnimState("whip") { NextState = idle });
        animator.AddAnyState("Molt", new AnimState("molt") { NextState = idle });
    }

    private Task WaitForPose(string animation, float moment, float fallback)
        => WaitForSpineMomentAsync(animation, moment, fallback);

    private async Task BeginMotion(string trigger, string animation, float contact)
    {
        await CreatureCmd.TriggerAnim(Creature, trigger, 0f);
        await WaitForPose(animation, contact, contact);
    }

    private async Task FinishMotion(string animation)
    {
        var sprite = Creature.GetCreatureNode()?.Visuals?.SpineBody;
        float end;
        using (TrackEntryScope(sprite?.TryGetAnimationState()?.GetCurrent(0), out MegaTrackEntry? track))
        {
            if (track == null || track.GetAnimationName() != animation) return;
            end = track.GetAnimationEnd();
        }
        await WaitForPose(animation, end, 0f);
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _nextUtilityIsSiphon = true;
    }

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsScaleBeetlePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsScaleUpPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsScaleDownPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath
    ]).Distinct();

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        // 常驻buff：对玩家造成未被抵挡伤害时施加缩小
        await PowerCmd.Apply<ThingsScaleBeetlePower>(new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
        if (IsDread())
        {
            await PowerCmd.Apply<ThingsScaleUpPower>(new ThrowingPlayerChoiceContext(), Creature, 10m, Creature, null);
        }
    }

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 210, 200) + (IsDread() ? 25 : 0);

    public override int MaxInitialHp => MinInitialHp;

    private int BiteDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 14, 12);

    private int WhipDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 5, 4);

    // ========== 状态机 ==========

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        List<MonsterState> list = new();

        // 重构: 开局仅一次
        var reconstructMove = new MoveState("RECONSTRUCT_MOVE", ReconstructMove,
            new DebuffIntent(), new BuffIntent());

        // 撕咬
        var biteMove = new MoveState("BITE_MOVE", BiteMove,
            new SingleAttackIntent(BiteDamage));

        // 触角鞭打 ×3
        var whipMove = new MoveState("WHIP_MOVE", WhipMove,
            new MultiAttackIntent(WhipDamage, 3));

        // 汲缩: 全员固定 -10% 缩小，自身固定 +2 力量
        var siphonMove = new MoveState("SIPHON_MOVE", SiphonMove,
            new BuffIntent());

        // 蜕壳: 14 防御 + 15 层放大 + 全员 10 层缩小
        var moltMove = new MoveState("MOLT_MOVE", MoltMove,
            new DefendIntent(), new BuffIntent(), new DebuffIntent());

        var utilityBranch = new ConditionalBranchState("UTILITY_BRANCH");
        utilityBranch.AddState(siphonMove, () => NextUtilityIsSiphon);
        utilityBranch.AddState(moltMove, () => !NextUtilityIsSiphon);

        // 连线: 重构(仅一次) → 撕咬 → 鞭打 → 汲缩 → 撕咬 → 鞭打 → 蜕壳 → 撕咬...
        reconstructMove.FollowUpState = biteMove;
        biteMove.FollowUpState = whipMove;
        whipMove.FollowUpState = utilityBranch;
        siphonMove.FollowUpState = biteMove;
        moltMove.FollowUpState = biteMove;

        list.Add(reconstructMove);
        list.Add(biteMove);
        list.Add(whipMove);
        list.Add(utilityBranch);
        list.Add(siphonMove);
        list.Add(moltMove);

        return new MonsterMoveStateMachine(list, reconstructMove);
    }

    // ========== 招式 ==========

    private async Task ReconstructMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(CastSfx);
        await BeginMotion("Cast", "cast", ReconstructRelease);

        decimal reconstructStacks = 15m + (IsDread() ? 2m : 0m);
        await PowerCmd.Apply<ThingsScaleDownPower>(new ThrowingPlayerChoiceContext(),
            targets, reconstructStacks, Creature, null);
        await PowerCmd.Apply<ThingsScaleUpPower>(new ThrowingPlayerChoiceContext(),
            Creature, reconstructStacks, Creature, null);
        await FinishMotion("cast");
    }

    private async Task BiteMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(BiteDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion("Attack", "attack", BiteContact))
            .WithAttackerFx(null, AttackSfx)
            .Execute(null);
        await FinishMotion("attack");
    }

    private async Task WhipMove(IReadOnlyList<Creature> targets)
    {
        int strike = 0;
        var motion = Creature.GetCreatureNode()?.Visuals?.GetNodeOrNull<NThingsScaleBeetleMotion>("Visuals/MotionTiming");
        try
        {
            await DamageCmd.Attack(WhipDamage)
                .FromMonster(this)
                .WithHitCount(3)
                .WithNoAttackerAnim()
                .AfterAttackerAnim(async () =>
                {
                    int beat = strike++ % WhipContacts.Length;
                    if (beat == 0)
                    {
                        if (strike > 1)
                        {
                            motion?.FinishCombo();
                            await FinishMotion("whip");
                        }
                        await CreatureCmd.TriggerAnim(Creature, "Whip", 0f);
                    }
                    motion?.AllowBeat(beat + 1);
                    float previous = beat == 0 ? 0 : WhipContacts[beat - 1];
                    await WaitForPose("whip", WhipContacts[beat], WhipContacts[beat] - previous);
                })
                .WithAttackerFx(null, AttackSfx)
                .Execute(null);
        }
        finally
        {
            motion?.FinishCombo();
        }
        await FinishMotion("whip");
    }

    private async Task SiphonMove(IReadOnlyList<Creature> targets)
    {
        NextUtilityIsSiphon = false;
        SfxCmd.Play(CastSfx);
        await BeginMotion(CreatureAnimator.powerUpTrigger, "power_up", SiphonRelease);

        var choiceContext = new ThrowingPlayerChoiceContext();
        foreach (Creature target in targets)
        {
            if (!target.IsAlive)
                continue;

            ThingsScaleDownPower? scaleDown = target.GetPower<ThingsScaleDownPower>();
            if (scaleDown == null || scaleDown.Amount <= 0)
                continue;

            decimal reduction = Math.Min(scaleDown.Amount, SiphonShrinkAmount);
            await PowerCmd.ModifyAmount(choiceContext, scaleDown, -reduction, Creature, null);
        }

        await PowerCmd.Apply<StrengthPower>(choiceContext, Creature, SiphonStrengthAmount, Creature, null);
        await FinishMotion("power_up");
    }

    private async Task MoltMove(IReadOnlyList<Creature> targets)
    {
        NextUtilityIsSiphon = true;
        SfxCmd.Play(CastSfx);
        await BeginMotion("Molt", "molt", MoltRelease);

        var choiceContext = new ThrowingPlayerChoiceContext();
        await CreatureCmd.GainBlock(Creature, MoltBlock, ValueProp.Move, null);
        await PowerCmd.Apply<ThingsScaleUpPower>(choiceContext, Creature, MoltScaleUpAmount, Creature, null);
        await PowerCmd.Apply<ThingsScaleDownPower>(choiceContext, targets, MoltScaleDownAmount, Creature, null);
        await FinishMotion("molt");
    }
}
