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
using STS2_Things.Visuals;

namespace STS2_Things.Monsters;

/// <summary>
/// 雾号水手长机兵 (Bosun Bot) — Boarding rally commander dispatched by <see cref="ThingsCorsairGalleon"/>.
/// Alternates <c>FOGHORN_RALLY</c> (<c>+2 / A9+ +2 Strength</c> to all living <see cref="ThingsCorsairBotBase"/>
/// allies including self — never the ship or anchors) and <c>BELL_TOLL</c>
/// (<c>9 / A9+ 11</c> dmg + <c>1 Vulnerable</c>).
/// </summary>
public sealed class ThingsCorsairBosunBot : ThingsCorsairBotBase
{
    public const string FoghornRallyMoveId = "FOGHORN_RALLY";
    public const string BellTollMoveId = "BELL_TOLL";

    public const int BaseMinInitialHp = 34;
    public const int AscensionMinInitialHp = 38;
    public const int BaseMaxInitialHp = 38;
    public const int AscensionMaxInitialHp = 42;

    public const int BaseRallyStrength = 2;
    public const int AscensionRallyStrength = 2;

    public const int BaseBellTollDamage = 9;
    public const int AscensionBellTollDamage = 11;
    public const int BellTollVulnerableStacks = 1;

    private const float CastCue = 0.48f;
    private const float CastDuration = 1.22f;
    private const float AttackContact = 0.42f;
    private const float AttackDuration = 1.00f;

    private const string FoghornSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_buff";
    private const string BellStrikeSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";

    protected override string AssetSlug => "corsair_bosun_bot";

    protected override string AttackSfx => BellStrikeSfx;

    protected override string CastSfx => FoghornSfx;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMinInitialHp, BaseMinInitialHp);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMaxInitialHp, BaseMaxInitialHp);

    public int RallyStrength => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionRallyStrength, BaseRallyStrength);

    public int BellTollDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionBellTollDamage, BaseBellTollDamage);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<VulnerablePower>().ResolvedBigIconPath,
    ]).Distinct();

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var foghornRally = new MoveState(
            FoghornRallyMoveId,
            FoghornRallyMove,
            new BuffIntent());

        var bellToll = new MoveState(
            BellTollMoveId,
            BellTollMove,
            new SingleAttackIntent(BellTollDamage),
            new DebuffIntent());

        foghornRally.FollowUpState = bellToll;
        bellToll.FollowUpState = foghornRally;

        return new MonsterMoveStateMachine([foghornRally, bellToll], foghornRally);
    }

    private async Task FoghornRallyMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        SfxCmd.Play(FoghornSfx);
        NCorsairBattleVfx.PlayFoghornRallyWave(Creature);
        await BeginMotion(CreatureAnimator.castTrigger, "cast", CastCue);

        if (Creature.IsAlive && CombatState != null && !CombatManager.Instance.IsOverOrEnding)
        {
            int strGain = RallyStrength;
            var choice = new ThrowingPlayerChoiceContext();
            List<Creature> livingBots = CombatState.Enemies
                .Where(e => e.IsAlive && e.Monster is ThingsCorsairBotBase)
                .ToList();

            foreach (Creature bot in livingBots)
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                if (!bot.IsAlive)
                    continue;

                await PowerCmd.Apply<StrengthPower>(choice, bot, strGain, Creature, null);
            }
        }

        await FinishMotion("cast", CastDuration);
    }

    private async Task BellTollMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await DamageCmd.Attack(BellTollDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", AttackContact))
            .WithAttackerFx(null, BellStrikeSfx)
            .WithHitFx("vfx/vfx_attack_blunt", BellStrikeSfx)
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var choice = new ThrowingPlayerChoiceContext();
            foreach (Creature target in targets.Where(t => t.IsAlive && t.IsPlayer).ToList())
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                await PowerCmd.Apply<VulnerablePower>(choice, target, BellTollVulnerableStacks, Creature, null);
            }
        }

        await FinishMotion("attack", AttackDuration);
    }
}
