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
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using STS2_Things.Platform;
using STS2_Things.Powers;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 闪光贾克斯树 (Snapping Jaxtree) — Act 1A Overgrowth（繁茂丛林）单体 Boss。
///
/// 无脸远古盘根巨树横踞战场右侧、茂密深绿枝叶覆满右上方，自粗壮盘根树干生出的巨型鞭藤可高举破空后轰然砸击玩家脚前石板。
/// 开局被动（<see cref="BeforeCombatStart"/>）：战斗开始时向所有存活玩家施加 1 层脆弱（精准覆盖玩家 T1 应对巨藤砸地，于敌方 T1 结束时自然消散）。
/// 确定性 4 回合循环（核心 3 回合连招，果实不可震落）：
/// - T1 <see cref="VineSweepMoveId"/>（巨藤砸地）：14（A9: 16）伤害 + 1 层虚弱（高举藤鞭猛砸地面，压制玩家 T2 结实窗口的输出爆发）。
/// - T2 <see cref="FruitBloomMoveId"/>（丰硕结实 · 组合第 1 回合）：仅增益自身意图，枝头长出 4 枚丰硕发光贾克斯果并获得不可震落的「硕果累累」。
/// - T3 <see cref="CrushAbsorbMoveId"/>（吸果枯萎 · 组合第 2 回合）：治疗 + 增益意图，古木通过枝干将枝头四颗硕果吸成干瘪并全额吸收汁液，回复 24（A8: 28）× 有效玩家数 生命并获得 +3（A9: +4）永久力量，进入赤汁充能态。
/// - T4 <see cref="OverdriveSlamMoveId"/>（赤藤崩砸 · 组合第 3 回合）：25（A9: 28）基础重击（叠加 T3 力量后首轮即达 28/32 伤害，恐惧模式开局额外 +1 力量首轮达 33），随后消耗视觉充能回到常态并重新循环 T1→T4。
/// </summary>
public sealed class ThingsSnappingJaxtree : ThingsSpineMonster
{
    public enum JaxtreeComboPhase
    {
        Normal = 0,
        Fruited = 1,
        Overcharged = 2,
    }

    public const int BaseHp = 225;
    public const int ToughHp = 240;
    public const int DreadBonusHp = 25;
    public const int DreadStartStrength = 1;
    public const int OpeningFrailAmount = 1;

    public const int BaseVineSweepDamage = 14;
    public const int DeadlyVineSweepDamage = 16;
    public const int VineSweepWeakAmount = 1;

    public const int BaseCrushHeal = 24;
    public const int ToughCrushHeal = 28;
    public const int BaseCrushStrength = 3;
    public const int DeadlyCrushStrength = 4;

    public const int BaseOverdriveSlamDamage = 25;
    public const int DeadlyOverdriveSlamDamage = 28;

    public const string VineSweepMoveId = "VINE_SWEEP_MOVE";
    public const string FruitBloomMoveId = "FRUIT_BLOOM_MOVE";
    public const string CrushAbsorbMoveId = "CRUSH_ABSORB_MOVE";
    public const string OverdriveSlamMoveId = "OVERDRIVE_SLAM_MOVE";

    public const string AttackVineTrigger = "AttackVine";
    public const string FruitBloomTrigger = "FruitBloom";
    public const string CrushAbsorbTrigger = "CrushAbsorb";
    public const string AttackHeavySlamTrigger = "AttackHeavySlam";

    public const float VineSweepContact = 0.62f;
    public const float VineSweepDuration = 1.35f;
    public const float FruitBloomMoment = 0.56f;
    public const float FruitBloomDuration = 1.30f;
    public const float CrushPluckMoment = 0.48f;
    public const float CrushSplashMoment = 1.04f;
    public const float CrushAbsorbMoment = 1.56f;
    public const float CrushAbsorbDuration = 2.10f;
    public const float HeavySlamBurrowMoment = 0.48f;
    public const float HeavySlamContact = 0.82f;
    public const float HeavySlamDuration = 1.70f;

    private const string VineSweepSfx = "event:/sfx/enemy/enemy_attacks/lagavulin_matriarch/lagavulin_matriarch_slam";
    private const string VineCastSfx = "event:/sfx/enemy/enemy_attacks/slithering_strangler/slithering_strangler_cast";
    private const string VineSlamSfx = "event:/sfx/enemy/enemy_attacks/waterfall_giant/waterfall_giant_attack_stomp";
    private const string VineAmbushEruptSfx = "event:/sfx/enemy/enemy_attacks/vine_shambler/vine_shambler_chomp";
    private const string SapSiphonSfx = "event:/sfx/enemy/enemy_attacks/slithering_strangler/slithering_strangler_cast";
    private const string JaxOrbSfx = "event:/sfx/enemy/enemy_attacks/workbug_silk/workbug_silk_spit";
    private const string VineHitVfxPath = "vfx/vfx_attack_blunt";

    private JaxtreeComboPhase _comboPhase = JaxtreeComboPhase.Normal;

    protected override string AssetSlug => "snapping_jaxtree";
    protected override string AttackSfx => VineSweepSfx;
    protected override string CastSfx => VineCastSfx;
    public override string DeathSfx => VineSlamSfx;
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Plant;
    public override float HpBarSizeReduction => 105f;
    public override Vector2 ExtraDeathVfxPadding => new(2.4f, 2.2f);

    public JaxtreeComboPhase ComboPhase => _comboPhase;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, ToughHp, BaseHp) + (IsDread() ? DreadBonusHp : 0);

    public override int MaxInitialHp => MinInitialHp;

    public int VineSweepDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, DeadlyVineSweepDamage, BaseVineSweepDamage);

    public int BaseCrushHealPerPlayer => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, ToughCrushHeal, BaseCrushHeal);

    public int CrushHealAmount
    {
        get
        {
            int playerCount = MultiplayerCompat.GetEffectivePlayerCount(CombatState);
            return BaseCrushHealPerPlayer * playerCount;
        }
    }

    public int CrushStrengthAmount => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, DeadlyCrushStrength, BaseCrushStrength);

    public int OverdriveSlamDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, DeadlyOverdriveSlamDamage, BaseOverdriveSlamDamage);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsRipeJaxfruitPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
        ModelDb.Power<FrailPower>().ResolvedBigIconPath,
    ]).Distinct();

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (IsDread())
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                DreadStartStrength,
                Creature,
                null);
        }
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        if (!Creature.IsAlive || CombatState == null)
            return;

        var choiceContext = new ThrowingPlayerChoiceContext();
        foreach (Creature playerCreature in CombatState.PlayerCreatures.Where(static c => c.IsAlive))
        {
            if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            bool hadFrail = playerCreature.HasPower<FrailPower>();
            PowerModel? applied = await PowerCmd.Apply<FrailPower>(
                choiceContext, playerCreature, OpeningFrailAmount, Creature, null);
            if (applied != null && !hadFrail)
                applied.SkipNextDurationTick = false;
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _comboPhase = JaxtreeComboPhase.Normal;
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var idleNormal = new AnimState("idle_loop", isLooping: true);
        var idleFruited = new AnimState("idle_fruited_loop", isLooping: true);
        var idleOvercharged = new AnimState("idle_overcharged_loop", isLooping: true);

        var attackVine = new AnimState("attack_vine") { NextState = idleNormal };
        var fruitBloom = new AnimState("fruit_bloom") { NextState = idleFruited };
        var crushAbsorb = new AnimState("crush_absorb") { NextState = idleOvercharged };
        var attackHeavySlam = new AnimState("attack_heavy_slam") { NextState = idleNormal };

        var hurtNormal = new AnimState("hurt") { NextState = idleNormal };
        var hurtFruited = new AnimState("hurt_fruited") { NextState = idleFruited };
        var hurtOvercharged = new AnimState("hurt_overcharged") { NextState = idleOvercharged };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(idleNormal, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idleNormal, () => _comboPhase == JaxtreeComboPhase.Normal);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idleFruited, () => _comboPhase == JaxtreeComboPhase.Fruited);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idleOvercharged, () => _comboPhase == JaxtreeComboPhase.Overcharged);

        animator.AddAnyState(AttackVineTrigger, attackVine);
        animator.AddAnyState(FruitBloomTrigger, fruitBloom);
        animator.AddAnyState(CrushAbsorbTrigger, crushAbsorb);
        animator.AddAnyState(AttackHeavySlamTrigger, attackHeavySlam);

        // Standard trigger fallbacks (Compendium / external callers)
        animator.AddAnyState(CreatureAnimator.attackTrigger, attackVine, () => _comboPhase != JaxtreeComboPhase.Overcharged);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attackHeavySlam, () => _comboPhase == JaxtreeComboPhase.Overcharged);
        animator.AddAnyState(CreatureAnimator.castTrigger, fruitBloom);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, fruitBloom);
        animator.AddAnyState("Summon", crushAbsorb);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, idleNormal);

        // State-aware hurt reactions preserve hanging fruits & overcharged crimson veins!
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtNormal, () => _comboPhase == JaxtreeComboPhase.Normal);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtFruited, () => _comboPhase == JaxtreeComboPhase.Fruited);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtOvercharged, () => _comboPhase == JaxtreeComboPhase.Overcharged);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        return animator;
    }

    protected override void OnBeforeAnimPlayedInCompendium(string id)
    {
        if (!IsMutable)
            return;

        if (id is "idle_fruited_loop" or "fruit_bloom" or "hurt_fruited")
            _comboPhase = JaxtreeComboPhase.Fruited;
        else if (id is "idle_overcharged_loop" or "crush_absorb" or "hurt_overcharged")
            _comboPhase = JaxtreeComboPhase.Overcharged;
        else if (id is "idle_loop" or "attack_vine" or "attack_heavy_slam" or "hurt")
            _comboPhase = JaxtreeComboPhase.Normal;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player)
            Creature.GetPower<ThingsRipeJaxfruitPower>()?.RefreshDisplay();

        return Task.CompletedTask;
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var vineSweepMove = new MoveState(
            VineSweepMoveId,
            VineSweepMove,
            new SingleAttackIntent(VineSweepDamage),
            new DebuffIntent());

        // 组合第 1 回合（T2）：仅显示增益自身意图，枝头长出丰硕的贾克斯果
        var fruitBloomMove = new MoveState(
            FruitBloomMoveId,
            FruitBloomMove,
            new BuffIntent());

        // 组合第 2 回合（T3）：古木通过枝干将枝头四颗硕果吸成干瘪，回复生命并加永久力量
        var crushAbsorbMove = new MoveState(
            CrushAbsorbMoveId,
            CrushAbsorbMove,
            new HealIntent(),
            new BuffIntent());

        // 组合第 3 回合（T4）：赤汁充能后的高额重击
        var overdriveSlamMove = new MoveState(
            OverdriveSlamMoveId,
            OverdriveSlamMove,
            new SingleAttackIntent(OverdriveSlamDamage));

        vineSweepMove.FollowUpState = fruitBloomMove;
        fruitBloomMove.FollowUpState = crushAbsorbMove;
        crushAbsorbMove.FollowUpState = overdriveSlamMove;
        overdriveSlamMove.FollowUpState = vineSweepMove;

        return new MonsterMoveStateMachine(
            [vineSweepMove, fruitBloomMove, crushAbsorbMove, overdriveSlamMove],
            vineSweepMove);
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
        var sprite = Creature.GetCreatureNode()?.Visuals?.SpineBody;
        float end = fallbackEnd;
        using (TrackEntryScope(sprite?.TryGetAnimationState()?.GetCurrent(0), out MegaTrackEntry? track))
        {
            if (track == null || track.GetAnimationName() != animation)
                return;
            end = track.GetAnimationEnd();
        }
        await WaitForPose(animation, end, 0f);
    }

    private static IEnumerable<Creature> GetLivingPlayerCreatures(IReadOnlyList<Creature> targets)
        => targets
            .Select(static t => t.PetOwner?.Creature ?? t)
            .Distinct()
            .Where(static c => c.IsAlive);

    private async Task TriggerVineGroundSlamAsync(
        string trigger,
        string animation,
        float contact,
        IReadOnlyList<Creature> targets,
        ShakeDuration shakeDuration)
    {
        await BeginMotion(trigger, animation, contact);
        NGame.Instance?.ScreenShake(ShakeStrength.Strong, shakeDuration);
        if (NCombatRoom.Instance != null)
        {
            List<Creature> hitTargets = targets.Where(static c => c.IsAlive).ToList();
            if (hitTargets.Count > 0)
            {
                VfxCmd.PlayOnCreatureCenters(hitTargets, "vfx/vfx_rock_shatter");
            }
        }
    }

    private async Task VineSweepMove(IReadOnlyList<Creature> targets)
    {
        _comboPhase = JaxtreeComboPhase.Normal;
        await DamageCmd.Attack(VineSweepDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => TriggerVineGroundSlamAsync(
                AttackVineTrigger, "attack_vine", VineSweepContact, targets, ShakeDuration.Short))
            .WithAttackerFx(null, VineSweepSfx)
            .WithHitFx(VineHitVfxPath, null, "heavy_attack.mp3")
            .WithHitVfxSpawnedAtBase()
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var choiceContext = new ThrowingPlayerChoiceContext();
            foreach (Creature playerCreature in GetLivingPlayerCreatures(targets))
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                await PowerCmd.Apply<WeakPower>(choiceContext, playerCreature, VineSweepWeakAmount, Creature, null);
            }
        }

        await FinishMotion("attack_vine", VineSweepDuration);
    }

    private async Task FruitBloomMove(IReadOnlyList<Creature> targets)
    {
        _comboPhase = JaxtreeComboPhase.Fruited;
        SfxCmd.Play(VineCastSfx);
        await BeginMotion(FruitBloomTrigger, "fruit_bloom", FruitBloomMoment);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<ThingsRipeJaxfruitPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
            Creature.GetPower<ThingsRipeJaxfruitPower>()?.RefreshDisplay();
        }

        await FinishMotion("fruit_bloom", FruitBloomDuration);
    }

    private async Task CrushAbsorbMove(IReadOnlyList<Creature> targets)
    {
        await CreatureCmd.TriggerAnim(Creature, CrushAbsorbTrigger, 0f);

        // Beat 1 (t=0.48s): Grounded tree stays still as crimson siphon streams awaken along the bough and begin draining the 4 fruits
        SfxCmd.Play(VineCastSfx);
        await WaitForPose("crush_absorb", CrushPluckMoment, CrushPluckMoment);

        // Beat 2 (t=1.04s): All 4 Jaxfruits are sucked dry into shriveled husks; RipeJaxfruitPower expires
        await WaitForPose("crush_absorb", CrushSplashMoment, CrushSplashMoment - CrushPluckMoment);
        SfxCmd.Play(SapSiphonSfx);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            ThingsRipeJaxfruitPower? ripe = Creature.GetPower<ThingsRipeJaxfruitPower>();
            if (ripe != null)
                await PowerCmd.Remove(ripe);
        }

        // Beat 3 (t=1.56s): Trunk veins drink the last sap drops cleanly and empty husks shed -> heal + permanent Strength + overcharged loop!
        await WaitForPose("crush_absorb", CrushAbsorbMoment, CrushAbsorbMoment - CrushSplashMoment);
        SfxCmd.Play(JaxOrbSfx);
        _comboPhase = JaxtreeComboPhase.Overcharged;

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.Heal(Creature, CrushHealAmount);
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                CrushStrengthAmount,
                Creature,
                null);
        }

        await FinishMotion("crush_absorb", CrushAbsorbDuration);
    }

    private async Task TriggerVineSubterraneanAmbushAsync(IReadOnlyList<Creature> targets)
    {
        await CreatureCmd.TriggerAnim(Creature, AttackHeavySlamTrigger, 0f);
        Visuals.NThingsJaxtreeSubterraneanAmbushVfx.PlayOnTargets(Creature, targets);

        // Beat 1 (t=0.48s): Hero vine plunges straight vertically into the soil clearing
        await WaitForPose("attack_heavy_slam", HeavySlamBurrowMoment, HeavySlamBurrowMoment);
        SfxCmd.Play(VineSlamSfx);
        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);

        // Beat 2 (t=0.82s): Branching fissure reaches targets & X-crossed thorny spears erupt straight upward!
        await WaitForPose("attack_heavy_slam", HeavySlamContact, HeavySlamContact - HeavySlamBurrowMoment);
        SfxCmd.Play(VineAmbushEruptSfx);
        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
        if (NCombatRoom.Instance != null)
        {
            List<Creature> hitTargets = targets.Where(static c => c.IsAlive).ToList();
            if (hitTargets.Count > 0)
            {
                VfxCmd.PlayOnCreatureCenters(hitTargets, "vfx/vfx_rock_shatter");
            }
        }
    }

    private async Task OverdriveSlamMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(OverdriveSlamDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => TriggerVineSubterraneanAmbushAsync(targets))
            .WithHitFx(null, null, "heavy_attack.mp3")
            .WithHitVfxSpawnedAtBase()
            .Execute(null);

        _comboPhase = JaxtreeComboPhase.Normal;
        await FinishMotion("attack_heavy_slam", HeavySlamDuration);
    }
}
