using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Monsters;

/// <summary>
/// 火药桶爆破机兵 (Powderkeg Bot) — High-leverage tactical demolition unit carrying
/// <see cref="ThingsVolatileKegPower"/>.
/// - T1 <c>LIGHT_FUSE</c>: gains <c>7 / A8+ 9</c> Block, ignites its fuse (<c>cast -&gt; idle_lit</c>),
///   and pulses <see cref="ThingsVolatileKegPower"/> red-hot.
/// - T2 <c>KEG_DETONATE</c>: deals <c>20 / A9+ 24</c> dmg and self-destructs WITHOUT back-blast.
/// - Slain before self-detonating: hurls its burning keg back into <see cref="ThingsCorsairGalleon"/>
///   for party-scaled unpowered damage (<c>18 / 43 / 65 / 86</c> in 1P–4P, <c>round(18 * effP * 1.2)</c> in MP)
///   and splashes party-scaled unpowered damage (<c>6 / 14 / 22 / 29</c> in 1P–4P) onto every other living
///   enemy (supporting safe chain detonations via <c>_backblastHandled</c>).
/// </summary>
public sealed class ThingsCorsairPowderBot : ThingsCorsairBotBase
{
    public const string LightFuseMoveId = "LIGHT_FUSE";
    public const string KegDetonateMoveId = "KEG_DETONATE";

    public const int BaseMinInitialHp = 28;
    public const int AscensionMinInitialHp = 32;
    public const int BaseMaxInitialHp = 32;
    public const int AscensionMaxInitialHp = 36;

    public const int BaseLightFuseBlock = 7;
    public const int AscensionLightFuseBlock = 9;

    public const int BaseKegDetonateDamage = 20;
    public const int AscensionKegDetonateDamage = 24;

    private const float CastCue = 0.34f;
    private const float CastDuration = 0.88f;
    private const float AttackContact = 0.44f;
    private const float AttackDuration = 0.98f;

    private const string LightFuseSfx = "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_buff";
    private const string ExplosionBlastSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_flamethrower";
    private const string ExplosionImpactSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_heavy_attack";

    private bool _isFuseLit;
    private bool _selfDetonated;
    private bool _backblastHandled;

    protected override string AssetSlug => "corsair_powderkeg_bot";

    public bool IsFuseLit => _isFuseLit;

    /// <summary>
    /// Set to <c>true</c> by <see cref="ThingsCorsairGalleon"/> when the ship sinks so victory cleanup
    /// never triggers post-mortem back-blast chains.
    /// </summary>
    public bool SuppressBackblast { get; set; }

    protected override string AttackSfx => ExplosionBlastSfx;

    protected override string CastSfx => LightFuseSfx;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMinInitialHp, BaseMinInitialHp);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMaxInitialHp, BaseMaxInitialHp);

    public int LightFuseBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionLightFuseBlock, BaseLightFuseBlock);

    public int KegDetonateDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionKegDetonateDamage, BaseKegDetonateDamage);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsVolatileKegPower>().ResolvedBigIconPath,
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _isFuseLit = false;
        _selfDetonated = false;
        _backblastHandled = false;
        SuppressBackblast = false;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (Creature != null && Creature.IsAlive && !Creature.HasPower<ThingsVolatileKegPower>())
        {
            await PowerCmd.Apply<ThingsVolatileKegPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var idleLoop = new AnimState("idle_loop", isLooping: true);
        var idleLit = new AnimState("idle_lit", isLooping: true);

        var attackNormal = new AnimState("attack") { NextState = idleLoop };
        var attackLit = new AnimState("attack") { NextState = idleLit };
        var castNormal = new AnimState("cast") { NextState = idleLoop };
        var castLit = new AnimState("cast") { NextState = idleLit };
        var hurtNormal = new AnimState("hurt") { NextState = idleLoop };
        var hurtLit = new AnimState("hurt") { NextState = idleLit };
        var summon = new AnimState("summon") { NextState = idleLoop };
        var powerUp = new AnimState("power_up") { NextState = idleLit };
        var revive = new AnimState("revive") { NextState = idleLoop };
        var die = new AnimState("die");

        var slide = new AnimState("zipline_slide", isLooping: true);
        var landNormal = new AnimState("zipline_land") { NextState = idleLoop };
        var landLit = new AnimState("zipline_land") { NextState = idleLit };

        var animator = new CreatureAnimator(_isFuseLit ? idleLit : idleLoop, controller);

        animator.AddAnyState(CreatureAnimator.idleTrigger, idleLoop, () => !_isFuseLit);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idleLit, () => _isFuseLit);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attackNormal, () => !_isFuseLit);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attackLit, () => _isFuseLit);
        animator.AddAnyState(CreatureAnimator.castTrigger, castNormal, () => !_isFuseLit);
        animator.AddAnyState(CreatureAnimator.castTrigger, castLit, () => _isFuseLit);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtNormal, () => !_isFuseLit);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtLit, () => _isFuseLit);
        animator.AddAnyState("Summon", summon);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUp);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        animator.AddAnyState(ZiplineSlideTrigger, slide);
        animator.AddAnyState(ZiplineLandTrigger, landNormal, () => !_isFuseLit);
        animator.AddAnyState(ZiplineLandTrigger, landLit, () => _isFuseLit);

        return animator;
    }

    protected override void OnBeforeAnimPlayedInCompendium(string id)
    {
        if (!IsMutable)
            return;

        _isFuseLit = id is "idle_lit";
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var lightFuse = new MoveState(
            LightFuseMoveId,
            LightFuseMove,
            new DefendIntent(),
            new BuffIntent());

        var detonate = new MoveState(
            KegDetonateMoveId,
            KegDetonateMove,
            new SingleAttackIntent(KegDetonateDamage));

        lightFuse.FollowUpState = detonate;
        detonate.FollowUpState = detonate;

        return new MonsterMoveStateMachine([lightFuse, detonate], lightFuse);
    }

    private async Task LightFuseMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _isFuseLit = true;
        Creature.GetPower<ThingsVolatileKegPower>()?.RefreshDisplay();
        SfxCmd.Play(LightFuseSfx);
        await BeginMotion(CreatureAnimator.castTrigger, "cast", CastCue);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, LightFuseBlock, ValueProp.Move, null);
        }

        await FinishMotion("cast", CastDuration);
    }

    private async Task KegDetonateMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        // Mark self-detonating before contact so player Thorns killing it mid-explosion
        // never triggers a contradictory back-blast onto the galleon.
        _selfDetonated = true;

        await DamageCmd.Attack(KegDetonateDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", AttackContact))
            .WithAttackerFx(null, ExplosionBlastSfx)
            .WithHitFx("vfx/vfx_attack_blunt", ExplosionImpactSfx)
            .WithHitVfxNode(static target => NCorsairBattleVfx.CreateCannonImpact(target))
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await FinishMotion("attack", AttackDuration);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.Kill(Creature, force: true);
        }
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        await BaseAfterDeathAsync(choiceContext, creature, source, wasRemovalPrevented, deathAnimLength);
        if (creature != Creature ||
            wasRemovalPrevented ||
            creature.IsAlive ||
            _selfDetonated ||
            SuppressBackblast ||
            _backblastHandled ||
            CombatState == null ||
            CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _backblastHandled = true;

        Creature? ship = FindLivingShipCreature();
        int shipDamage = ThingsVolatileKegPower.ComputeShipBackblastDamage(CombatState);
        List<Creature> otherLivingEnemies = CombatState.Enemies
            .Where(e => e.IsAlive && e != Creature && e != ship)
            .ToList();

        SfxCmd.Play(ExplosionBlastSfx);
        SfxCmd.Play(ExplosionImpactSfx);
        if (TestMode.IsOff)
        {
            NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
        }

        if (ship != null && ship.IsAlive)
        {
            NCorsairBattleVfx.PlayPowderkegBackblast(Creature, ship);
            await CreatureCmd.Damage(
                choiceContext,
                ship,
                shipDamage,
                ValueProp.Unpowered,
                null,
                null);
        }
        else
        {
            NCorsairBattleVfx.PlayCannonImpact(Creature);
        }

        if (CombatManager.Instance.IsOverOrEnding)
            return;

        foreach (Creature other in otherLivingEnemies)
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            if (!other.IsAlive)
                continue;

            NCorsairBattleVfx.PlayCannonImpact(other);
            await CreatureCmd.Damage(
                choiceContext,
                other,
                ThingsVolatileKegPower.ComputeSplashDamage(CombatState),
                ValueProp.Unpowered,
                null,
                null);
        }
    }
}
