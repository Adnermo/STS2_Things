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
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 静物陪框 (Still-Life Frame) — Frontline companion painting guarding <see cref="ThingsUnframedPortrait"/>
/// in the Act 3 "Journey" (征程) corridor duo encounter.
/// - Innate <see cref="ThingsCompositionAnchorPower"/> (构图锚点): anchors the Portrait's Canvas Retreat;
///   destroying this frame permanently removes Canvas Retreat and immediately wrenches a hidden Portrait
///   out of its canvas (stripping Intangible and applying 1 Vulnerable).
/// - Deterministic 3-turn cycle:
///   - T1 <c>GILDED_GLAZE</c> (鎏金罩染): 12 (A7+: 15) Block + 1 Strength to Portrait (or self if solo)
///   - T2 <c>ROTTEN_STILL_LIFE</c> (腐果泼彩): 8 (A9+: 10) dmg + 1 Weak + 1 Frail
///   - T3 <c>VARNISH_COAT</c> (上光护漆): 8 (A7+: 10) Block to ALL living enemies + 7 (A9+: 9) dmg
/// </summary>
public sealed class ThingsStillLifeFrame : ThingsSpineMonster
{
    public const string GildedGlazeMoveId = "GILDED_GLAZE";
    public const string RottenStillLifeMoveId = "ROTTEN_STILL_LIFE";
    public const string VarnishCoatMoveId = "VARNISH_COAT";

    public const float AttackContact = 0.46f;
    public const float AttackDuration = 1.05f;
    public const float CastContact = 0.48f;
    public const float CastDuration = 1.10f;

    public const int GildedGlazeStrength = 1;
    public const int RottenWeakStacks = 1;
    public const int RottenFrailStacks = 1;

    protected override string AssetSlug => "still_life_frame";

    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/scroll_of_biting/scroll_of_biting_bite";
    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_cast_shield";
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_hurt";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/workbug_rock/workbug_rock_die";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 66, 58);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 70, 62);

    public override float HpBarSizeReduction => 68f;

    public int GildedGlazeBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 15, 12);

    public int RottenStillLifeDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 10, 8);

    public int VarnishCoatBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 10, 8);

    public int VarnishCoatDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 9, 7);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsCompositionAnchorPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
        ModelDb.Power<FrailPower>().ResolvedBigIconPath,
        ModelDb.Power<VulnerablePower>().ResolvedBigIconPath,
    ]).Distinct();

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        if (!Creature.HasPower<ThingsCompositionAnchorPower>())
        {
            await PowerCmd.Apply<ThingsCompositionAnchorPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var gildedGlaze = new MoveState(
            GildedGlazeMoveId,
            GildedGlazeMove,
            new DefendIntent(),
            new BuffIntent());

        var rottenStillLife = new MoveState(
            RottenStillLifeMoveId,
            RottenStillLifeMove,
            new SingleAttackIntent(RottenStillLifeDamage),
            new DebuffIntent());

        var varnishCoat = new MoveState(
            VarnishCoatMoveId,
            VarnishCoatMove,
            new SingleAttackIntent(VarnishCoatDamage),
            new DefendIntent());

        gildedGlaze.FollowUpState = rottenStillLife;
        rottenStillLife.FollowUpState = varnishCoat;
        varnishCoat.FollowUpState = gildedGlaze;

        return new MonsterMoveStateMachine(
            [gildedGlaze, rottenStillLife, varnishCoat],
            gildedGlaze);
    }

    private Creature? FindLivingPortrait()
    {
        return CombatState?.Enemies.FirstOrDefault(e =>
            e != Creature &&
            e.IsAlive &&
            e.Monster is ThingsUnframedPortrait);
    }

    private async Task GildedGlazeMove(IReadOnlyList<Creature> _)
    {
        SfxCmd.Play(CastSfx);
        await BeginMotion(CreatureAnimator.castTrigger, "cast", CastContact);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            Creature recipient = FindLivingPortrait() ?? Creature;
            NPaintSplashVfx.PlayGildedGlaze(recipient);
            await CreatureCmd.GainBlock(recipient, GildedGlazeBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                recipient,
                GildedGlazeStrength,
                Creature,
                null);
        }

        await FinishMotion("cast", CastDuration);
    }

    private async Task RottenStillLifeMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(RottenStillLifeDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", AttackContact))
            .WithAttackerFx(null, AttackSfx)
            .WithHitFx("vfx/vfx_attack_blunt")
            .WithHitVfxNode(static target => NPaintSplashVfx.CreatePigmentSplash(target))
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            IReadOnlyList<Creature> living = targets.Where(t => t.IsAlive).ToList();
            if (living.Count > 0)
            {
                var choiceContext = new ThrowingPlayerChoiceContext();
                await PowerCmd.Apply<WeakPower>(choiceContext, living, RottenWeakStacks, Creature, null);
                await PowerCmd.Apply<FrailPower>(choiceContext, living, RottenFrailStacks, Creature, null);
            }
        }

        await FinishMotion("attack", AttackDuration);
    }

    private async Task VarnishCoatMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(VarnishCoatDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.castTrigger, "cast", CastContact))
            .WithAttackerFx(null, CastSfx)
            .WithHitFx("vfx/vfx_attack_blunt")
            .WithHitVfxNode(static target => NPaintSplashVfx.CreatePigmentSplash(target))
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && CombatState != null)
        {
            List<Creature> livingAllies = CombatState.Enemies.Where(e => e.IsAlive).ToList();
            foreach (Creature ally in livingAllies)
            {
                if (!ally.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    continue;
                NPaintSplashVfx.PlayGildedGlaze(ally);
                await CreatureCmd.GainBlock(ally, VarnishCoatBlock, ValueProp.Move, null);
            }
        }

        await FinishMotion("cast", CastDuration);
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
        var sprite = (Sts2VersionSeam.GetCreatureNode(Creature) ?? Creature.GetCreatureNode())?.Visuals?.SpineBody;
        float end = fallbackEnd;
        if (sprite != null && GodotObject.IsInstanceValid(sprite.BoundObject))
        {
            using (TrackEntryScope(sprite.TryGetAnimationState()?.GetCurrent(0), out MegaTrackEntry? track))
            {
                if (track == null || track.GetAnimationName() != animation)
                    return;
                end = track.GetAnimationEnd();
            }
        }

        await WaitForPose(animation, end, 0f);
    }
}
