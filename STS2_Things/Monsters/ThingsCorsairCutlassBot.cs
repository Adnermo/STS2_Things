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
/// 弯刀水手机兵 (Cutlass Bot) — Fast boarding skirmisher dispatched by <see cref="ThingsCorsairGalleon"/>.
/// Alternates <c>DOUBLE_SLASH</c> (<c>6x2 / A9+ 7x2</c>) and <c>LUNGE_PARRY</c>
/// (<c>12 / A9+ 14</c> dmg + <c>7 / A8+ 9</c> Block).
/// </summary>
public sealed class ThingsCorsairCutlassBot : ThingsCorsairBotBase
{
    public const string DoubleSlashMoveId = "DOUBLE_SLASH";
    public const string LungeParryMoveId = "LUNGE_PARRY";

    public const int BaseMinInitialHp = 34;
    public const int AscensionMinInitialHp = 38;
    public const int BaseMaxInitialHp = 38;
    public const int AscensionMaxInitialHp = 42;

    public const int BaseDoubleSlashDamage = 6;
    public const int AscensionDoubleSlashDamage = 7;
    public const int DoubleSlashHits = 2;

    public const int BaseLungeParryDamage = 12;
    public const int AscensionLungeParryDamage = 14;
    public const int BaseLungeParryBlock = 7;
    public const int AscensionLungeParryBlock = 9;

    private const float AttackContact = 0.34f;
    private const float AttackDuration = 1.12f;
    private const float CastContact = 0.36f;
    private const float CastDuration = 1.00f;

    private const string SlashSingleSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";
    private const string SlashDoubleSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_double";
    private const string ParryBlockSfx = "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_buff";

    protected override string AssetSlug => "corsair_cutlass_bot";

    protected override string AttackSfx => SlashDoubleSfx;

    protected override string CastSfx => SlashSingleSfx;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMinInitialHp, BaseMinInitialHp);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMaxInitialHp, BaseMaxInitialHp);

    public int DoubleSlashDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionDoubleSlashDamage, BaseDoubleSlashDamage);

    public int LungeParryDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionLungeParryDamage, BaseLungeParryDamage);

    public int LungeParryBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionLungeParryBlock, BaseLungeParryBlock);

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var doubleSlash = new MoveState(
            DoubleSlashMoveId,
            DoubleSlashMove,
            new MultiAttackIntent(DoubleSlashDamage, DoubleSlashHits));

        var lungeParry = new MoveState(
            LungeParryMoveId,
            LungeParryMove,
            new SingleAttackIntent(LungeParryDamage),
            new DefendIntent());

        doubleSlash.FollowUpState = lungeParry;
        lungeParry.FollowUpState = doubleSlash;

        return new MonsterMoveStateMachine([doubleSlash, lungeParry], doubleSlash);
    }

    private async Task DoubleSlashMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await DamageCmd.Attack(DoubleSlashDamage)
            .WithHitCount(DoubleSlashHits)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", AttackContact))
            .OnlyPlayAnimOnce()
            .WithAttackerFx(null, SlashDoubleSfx)
            .WithHitFx("vfx/vfx_attack_slash", SlashSingleSfx)
            .WithHitVfxNode(static target => NCorsairBattleVfx.CreateCutlassSlash(target))
            .Execute(null);

        await FinishMotion("attack", AttackDuration);
    }

    private async Task LungeParryMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await DamageCmd.Attack(LungeParryDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.castTrigger, "cast", CastContact))
            .WithAttackerFx(null, SlashSingleSfx)
            .WithHitFx("vfx/vfx_attack_slash", SlashSingleSfx)
            .WithHitVfxNode(static target => NCorsairBattleVfx.CreateCutlassSlash(target))
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            SfxCmd.Play(ParryBlockSfx);
            await CreatureCmd.GainBlock(Creature, LungeParryBlock, ValueProp.Move, null);
        }

        await FinishMotion("cast", CastDuration);
    }
}
