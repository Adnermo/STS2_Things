using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Platform;
using STS2_Things.Powers;

namespace STS2_Things.Monsters;

/// <summary>
/// 盛碗虫族母 — Hive Act Boss
/// 状态机循环：召唤 → 干扰 → 激励 → 重击 → 休息 → 召唤...
/// 护巢本能：累计受到>=20%最大HP未格挡伤害时召唤盛碗虫（固定顺序：卵→蜜→岩→丝循环）
/// 视觉：原生 Spine 4.2 网格骨骼（animations/monsters/bowlbug_progenitor），产卵播放 summon，
/// 重击播放 attack，其余招式播放 cast / power_up。
/// </summary>
public sealed class ThingsBowlbugProgenitor : ThingsSpineMonster
{
    private const int SiphonVigorPerBug = 4;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 280, 260) + (Sts2VersionSeam.IsDread() ? 30 : 0);
    public override int MaxInitialHp => MinInitialHp;

    private int HeavySlamDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 16, 14);
    private int CarapaceBlockPerBug => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 8, 6) + (Sts2VersionSeam.IsDread() ? 2 : 0);

    internal static bool IsBowlbugMonster(MonsterModel? monster) =>
        monster is (BowlbugSilk or BowlbugRock or BowlbugNectar or BowlbugEgg);

    internal static bool IsBowlbugMinion(Creature c) =>
        c.IsAlive && IsBowlbugMonster(c.Monster);

    public static int CountLiveBowlbugs(ICombatState? state) =>
        state?.Enemies.Count(IsBowlbugMinion) ?? 0;

    // 战斗中按序召唤四种原版盛碗虫；在进入房间前预加载完整动态候选集与全部可见自定义能力大图标。
    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        .. ModelDb.Monster<BowlbugEgg>().AssetPaths,
        .. ModelDb.Monster<BowlbugNectar>().AssetPaths,
        .. ModelDb.Monster<BowlbugRock>().AssetPaths,
        .. ModelDb.Monster<BowlbugSilk>().AssetPaths,
        ModelDb.Power<ThingsBowlbugProgenitorPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsProtectTheMasterPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsBowlbugSiphonPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsBowlbugVigorPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsBowlbugCarapacePower>().ResolvedBigIconPath,
        ModelDb.Power<MinionPower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath
    ]).Distinct();

    // 复用原版产卵母虫的有机攻击、产卵和死亡音效。
    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/egg_layer/egg_layer_attack";
    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/egg_layer/egg_layer_lay";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/egg_layer/egg_layer_die";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Insect;
    public override float HpBarSizeReduction => 90f;
    public override Vector2 ExtraDeathVfxPadding => new(1.35f, 1.8f);

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        // 隐藏 Power 保存下一只召唤物索引，使序列进入多人 checksum/full-state。
        await PowerCmd.Apply<ThingsBowlbugSequencePower>(
            new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
        // 护巢本能：计数=20%最大HP，玩家造成未格挡伤害即计数减1，归零召唤2只并重置
        await PowerCmd.Apply<ThingsBowlbugProgenitorPower>(
            new ThrowingPlayerChoiceContext(), Creature, Creature.MaxHp * 0.2m, Creature, null);
        // 护主：场上有盛碗虫存活时，玩家对族母攻击伤害降低 25%
        await PowerCmd.Apply<ThingsProtectTheMasterPower>(
            new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
    }

    // ========== 状态机 ==========

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var states = new List<MonsterState>();

        // 1. 召唤：召唤1只盛碗虫 + 获得基础20格挡（ValueProp.Move 负责多人缩放）
        var summon = new MoveState("SUMMON_MOVE", SummonMove,
            new SummonIntent(), new DefendIntent());

        // 2. 干扰：获得基础16格挡（ValueProp.Move 负责多人缩放）+ 给所有玩家2层虚弱
        var disrupt = new MoveState("DISRUPT_MOVE", DisruptMove,
            new DefendIntent(), new DebuffIntent());

        // 3. 激励：召唤1只盛碗虫 + 全体怪物+3力量 + 族母获得汲取(4)
        var rally = new MoveState("RALLY_MOVE", RallyMove,
            new SummonIntent(), new BuffIntent());

        // 4. 重击：单体攻击(14/16 + 虫群活力) + 获得1回合虫群护甲并立即按存活盛碗虫数起甲
        var heavySlam = new MoveState("HEAVY_SLAM_MOVE", HeavySlamMove,
            new SingleAttackIntent(HeavySlamDamage), new BuffIntent(), new DefendIntent());

        // 5. 休息：回复(玩家数*10)生命
        var rest = new MoveState("REST_MOVE", RestMove,
            new HealIntent());

        // 固定循环：召唤 → 干扰 → 激励 → 重击 → 休息 → 召唤...
        summon.FollowUpState = disrupt;
        disrupt.FollowUpState = rally;
        rally.FollowUpState = heavySlam;
        heavySlam.FollowUpState = rest;
        rest.FollowUpState = summon;

        states.Add(summon);
        states.Add(disrupt);
        states.Add(rally);
        states.Add(heavySlam);
        states.Add(rest);

        return new MonsterMoveStateMachine(states, summon);
    }

    // ========== 招式实现 ==========

    private int PlayerCount => MultiplayerCompat.GetEffectivePlayerCount(CombatState);

    private int LiveBowlbugCount => CountLiveBowlbugs(CombatState);

    private bool HasBowlbugEncounterSlots =>
        CombatState.Encounter?.Slots.Any(slot =>
            slot.StartsWith("bowlbug_", StringComparison.Ordinal) &&
            !string.Equals(slot, "bowlbug_progenitor", StringComparison.Ordinal)) == true;

    private bool TryResolveSpawnSlot(out string? validSlot)
    {
        if (!HasBowlbugEncounterSlots)
        {
            validSlot = null;
            return LiveBowlbugCount < 16;
        }

        string? slot = CombatState.Encounter?.Slots.FirstOrDefault(
            candidate => candidate.StartsWith("bowlbug_", StringComparison.Ordinal) &&
                !string.Equals(candidate, "bowlbug_progenitor", StringComparison.Ordinal) &&
                CombatState.Enemies.All(
                    enemy => !enemy.IsAlive || enemy.SlotName != candidate),
            string.Empty);
        if (string.IsNullOrEmpty(slot))
        {
            validSlot = null;
            return false;
        }

        validSlot = CombatState.Encounter?.Slots.Contains(slot) == true ? slot : null;
        return validSlot != null;
    }

    /// <summary>
    /// 受到伤害阈值触发的响应召唤：单次播放产卵动画，批量生成盛碗虫，并透传合法的 choiceContext。
    /// 杜绝重复等待1.5秒动画及 ThrowingPlayerChoiceContext 导致的联机选牌软锁。
    /// </summary>
    internal async Task SummonFromDamage(PlayerChoiceContext choiceContext, int count = 2)
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || !CombatState.IsLiveCombat()) return;
        if (LiveBowlbugCount >= 16 || !TryResolveSpawnSlot(out _)) return;

        SfxCmd.Play(CastSfx);
        // 产卵动画：卵囊蠕动挤压，0.70s 处“啵”地产出，随后召唤物登场。
        await CreatureCmd.TriggerAnim(Creature, "Summon", 0.75f);

        for (int i = 0; i < count; i++)
        {
            if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            await SpawnSingleBowlbug(choiceContext, 0.5m);
        }

        var power = Creature.Powers.OfType<ThingsBowlbugProgenitorPower>().FirstOrDefault();
        if (power != null)
            power.RefreshDescription();
    }

    /// <summary>按固定顺序召唤1只盛碗虫（卵→蜜→岩→丝循环），场上盛碗虫达到16只时取消</summary>
    internal async Task<bool> SummonNextBowlbug(PlayerChoiceContext choiceContext, decimal maxHpMultiplier)
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || !CombatState.IsLiveCombat()) return false;
        if (LiveBowlbugCount >= 16 || !TryResolveSpawnSlot(out _)) return false;

        SfxCmd.Play(CastSfx);
        await CreatureCmd.TriggerAnim(Creature, "Summon", 0.75f);

        bool spawned = await SpawnSingleBowlbug(choiceContext, maxHpMultiplier);

        var power = Creature.Powers.OfType<ThingsBowlbugProgenitorPower>().FirstOrDefault();
        if (power != null)
            power.RefreshDescription();

        return spawned;
    }

    /// <summary>
    /// 生成单只盛碗虫底层实现：
    /// 敌方回合主动召唤依赖原版 SpawnedThisTurn 跳过当前敌方回合；
    /// 玩家回合内（含回合结束自动结算期）由护巢本能生成的盛碗虫会在阵营切换时被 OnSideSwitch 清空 SpawnedThisTurn，
    /// 故须在此主动调用原生 CreatureCmd.Stun 令其跳过紧接着的敌方回合，下回合再按原版首招循环行动。
    /// </summary>
    private async Task<bool> SpawnSingleBowlbug(PlayerChoiceContext choiceContext, decimal maxHpMultiplier)
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || !CombatState.IsLiveCombat()) return false;
        if (LiveBowlbugCount >= 16) return false;
        if (!TryResolveSpawnSlot(out string? validSlot)) return false;

        // 固定顺序：0=卵, 1=蜜, 2=岩, 3=丝
        var sequence = Creature.GetPower<ThingsBowlbugSequencePower>();
        int nextIndex = sequence?.NextIndex ?? 0;
        Creature creature = nextIndex switch
        {
            0 => await CreatureCmd.Add<BowlbugEgg>(CombatState, validSlot),
            1 => await CreatureCmd.Add<BowlbugNectar>(CombatState, validSlot),
            2 => await CreatureCmd.Add<BowlbugRock>(CombatState, validSlot),
            _ => await CreatureCmd.Add<BowlbugSilk>(CombatState, validSlot)
        };
        if (validSlot != null)
            CombatState.SortEnemiesBySlotName();
        sequence?.Advance();

        // 爪牙属性：透传有效 choiceContext，不使用 ThrowingPlayerChoiceContext 避免联机深层 Hook 异常
        await PowerCmd.Apply<MinionPower>(choiceContext, creature, 1m, Creature, null);
        int newMaxHp = Math.Max(1, (int)(creature.MaxHp * maxHpMultiplier));
        await CreatureCmd.SetMaxAndCurrentHp(creature, newMaxHp);
        if (Sts2VersionSeam.IsDread())
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, creature, 1m, Creature, null);
        }

        if (CombatState.CurrentSide != CombatSide.Enemy && creature.IsAlive)
        {
            await CreatureCmd.Stun(creature);
        }

        return true;
    }

    /// <summary>1. 召唤：召唤1只盛碗虫 + 获得基础20格挡，由 ValueProp.Move 负责多人缩放</summary>
    private async Task SummonMove(IReadOnlyList<Creature> targets)
    {
        bool summoned = await SummonNextBowlbug(new ThrowingPlayerChoiceContext(), 0.7m);
        if (!summoned)
            await CreatureCmd.TriggerAnim(Creature, "PowerUp", 0.45f);
        await CreatureCmd.GainBlock(Creature, 20, ValueProp.Move, null, fast: true);
    }

    /// <summary>2. 干扰：获得基础16格挡，由 ValueProp.Move 负责多人缩放，并给所有玩家2层虚弱</summary>
    private async Task DisruptMove(IReadOnlyList<Creature> targets)
    {
        await CreatureCmd.TriggerAnim(Creature, "Cast", 0.5f);
        await CreatureCmd.GainBlock(Creature, 16, ValueProp.Move, null, fast: true);
        await PowerCmd.Apply<WeakPower>(new ThrowingPlayerChoiceContext(),
            CombatState.Players.Select(p => p.Creature).Where(c => c.IsAlive).ToArray(), 2m, Creature, null);
    }

    /// <summary>3. 激励：召唤1只盛碗虫 + 全体怪物+3力量 + 族母获得汲取(4)</summary>
    private async Task RallyMove(IReadOnlyList<Creature> targets)
    {
        bool summoned = await SummonNextBowlbug(new ThrowingPlayerChoiceContext(), 0.7m);
        if (!summoned)
            await CreatureCmd.TriggerAnim(Creature, "PowerUp", 0.45f);
        // 全体怪物获得+3力量
        foreach (var enemy in CombatState.Enemies.Where(e => e.IsAlive).ToArray())
        {
            if (!enemy.IsAlive || CombatManager.Instance.IsOverOrEnding)
                continue;
            await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(),
                enemy, 3m, Creature, null);
        }
        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<ThingsBowlbugSiphonPower>(new ThrowingPlayerChoiceContext(),
                Creature, SiphonVigorPerBug, Creature, null);
        }
    }

    /// <summary>4. 重击：单体猛砸（0.45s 对应 attack 骨骼前冲峰值帧），随后施加1回合虫群护甲并按虫群数量起甲</summary>
    private async Task HeavySlamMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(HeavySlamDamage)
            .FromMonster(this)
            .WithAttackerAnim("Attack", 0.45f)
            .WithAttackerFx(null, AttackSfx)
            .AfterAttackerAnim(static () =>
            {
                NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
                return Task.CompletedTask;
            })
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<ThingsBowlbugCarapacePower>(new ThrowingPlayerChoiceContext(),
                Creature, CarapaceBlockPerBug, Creature, null);
        }
    }

    /// <summary>5. 休息：回复(玩家数*10)生命</summary>
    private async Task RestMove(IReadOnlyList<Creature> targets)
    {
        await CreatureCmd.TriggerAnim(Creature, "PowerUp", 0.55f);
        await CreatureCmd.Heal(Creature, PlayerCount * 10);
    }
}
