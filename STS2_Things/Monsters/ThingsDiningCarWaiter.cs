using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Cards;
using STS2_Things.Platform;
using STS2_Things.Powers;

namespace STS2_Things.Monsters;

/// <summary>
/// 餐车侍者 (Dining Car Waiter) — Act 3 "Journey" Vintage Coastal Train automaton.
/// Stands behind a destructible <see cref="ThingsDiningCart"/> (特快餐车) that shields Waiter and
/// supplies two distinct one-cost Coastal-Express Dish cards into every living player's Hand each turn
/// while tracking <see cref="ThingsTableMannersPower"/> (餐桌礼仪):
/// - Turn 1 (<c>OPENING_SERVICE_MOVE</c>): 15/18 dmg + 9/12 Block + serves 2 distinct Dishes ->
///   rolls <c>SCALDING_OUTRAGE_MOVE</c> for Turn 2 so the outrage threat is 100% telegraphed upfront.
/// - Turn 2+ Default (<c>SCALDING_OUTRAGE_MOVE</c>): 24/28 dmg + 2 Weak + +2 Strength + 2 fresh Dishes.
/// - Live Etiquette Downgrade: Playing at least <c>ceil(livingPlayers / 2)</c> Dish cards during your turn
///   immediately calms Waiter (bows and swaps intent live to polite <c>SERVE_NEXT_COURSE_MOVE</c>
///   15/18 + 8/10 Block on even cycles, or <c>TEA_REFILL_MOVE</c> 11x2 / 12x2 on odd cycles).
/// - Bill Threshold (<c>PRESENT_THE_BILL_MOVE</c>): Finishing the dining tab
///   (<c>calm * 3 + 1</c> where <c>calm = ceil(livingPlayers / 2)</c>: 1P/2P: 4, 3P/4P: 7, 5P/6P: 10, 7P/8P: 13)
///   snaps intent immediately to 28/33 dmg + 12/15 Block, resetting the tab.
/// - Cart Destroyed: The instant the front-line <see cref="ThingsDiningCart"/> is destroyed, Waiter
///   permanently loses its serving ability and <see cref="ThingsTableMannersPower"/>, self-applies
///   2 <see cref="VulnerablePower"/> (with <c>SkipNextDurationTick</c> if triggered during enemy turn),
///   snaps once into <c>CART_SHATTERED_MOVE</c> (23/27 dmg + 2 Weak + +1 Str, 0 dishes), and then alternates
///   cleanly between <c>CARTLESS_TEA_WHIP_MOVE</c> (11x2 / 12x2) and <c>CARTLESS_PLATTER_SLAM_MOVE</c>
///   (19/22 dmg + 8/10 Block) with zero dishes served.
/// </summary>
public sealed class ThingsDiningCarWaiter : ThingsSpineMonster
{
    public const string OpeningServiceMoveId = "OPENING_SERVICE_MOVE";
    public const string ScaldingOutrageMoveId = "SCALDING_OUTRAGE_MOVE";
    public const string ServeNextCourseMoveId = "SERVE_NEXT_COURSE_MOVE";
    public const string TeaRefillMoveId = "TEA_REFILL_MOVE";
    public const string PresentTheBillMoveId = "PRESENT_THE_BILL_MOVE";
    public const string CartShatteredMoveId = "CART_SHATTERED_MOVE";
    public const string CartlessTeaWhipMoveId = "CARTLESS_TEA_WHIP_MOVE";
    public const string CartlessPlatterSlamMoveId = "CARTLESS_PLATTER_SLAM_MOVE";

    public const string ServeTrigger = "Serve";
    public const string BowTrigger = "Bow";
    public const string AlertTrigger = "Alert";
    public const string MultiAttackTrigger = "MultiAttack";

    public const int BaseTabThreshold = 4;
    public const int ServedDishCount = 2;
    public const int BaseOpeningDamage = 15;
    public const int AscensionOpeningDamage = 18;
    public const int BaseOpeningBlock = 9;
    public const int AscensionOpeningBlock = 12;
    public const int BaseOutrageDamage = 24;
    public const int AscensionOutrageDamage = 28;
    public const int OutrageWeakStacks = 2;
    public const int OutrageStrengthGain = 2;
    public const int BaseCartShatteredDamage = 23;
    public const int AscensionCartShatteredDamage = 27;
    public const int CartShatteredStrengthGain = 1;
    public const int CartDestroyedVulnerableStacks = 2;
    public const int BaseNextCourseDamage = 15;
    public const int AscensionNextCourseDamage = 18;
    public const int BaseNextCourseBlock = 8;
    public const int AscensionNextCourseBlock = 10;
    public const int BaseTeaRefillDamage = 11;
    public const int AscensionTeaRefillDamage = 12;
    public const int TeaRefillHits = 2;
    public const int BaseBillDamage = 28;
    public const int AscensionBillDamage = 33;
    public const int BaseBillBlock = 12;
    public const int AscensionBillBlock = 15;
    public const int BaseCartlessSlamDamage = 19;
    public const int AscensionCartlessSlamDamage = 22;
    public const int BaseCartlessSlamBlock = 8;
    public const int AscensionCartlessSlamBlock = 10;

    private const string ServeChimeSfx = "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_buff";
    private const string OutrageAlarmSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_buff";
    private const string BillReadySfx = "event:/sfx/ui/gold/gold_3";
    private const string TrayStrikeSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";
    private const string TeaDoubleSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_double";
    private const string BillSlamSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_heavy_attack";
    private const string TeaSplashSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_dash";

    private int _politeCycleCount;
    private bool _hasAlertedOutrage;
    private bool _cartDestroyed;
    private bool _performedCartShattered;
    private MoveState? _serveNextCourseState;
    private MoveState? _teaRefillState;
    private MoveState? _presentTheBillState;
    private MoveState? _cartShatteredState;

    public bool CartDestroyed => _cartDestroyed;

    public bool HasLivingDiningCart =>
        CombatState?.Enemies.Any(e => e.IsAlive && e.Monster is ThingsDiningCart && e.CurrentHp > 0) ?? false;

    public bool CanServeDishes => !_cartDestroyed && HasLivingDiningCart;

    public bool IsOutraged => NextMove?.Id is ScaldingOutrageMoveId or CartShatteredMoveId;

    public int PoliteCycleCount => _politeCycleCount;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 196, 180);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 206, 190);

    public int OpeningDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionOpeningDamage, BaseOpeningDamage);

    public int OpeningBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionOpeningBlock, BaseOpeningBlock);

    public int OutrageDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionOutrageDamage, BaseOutrageDamage);

    public int CartShatteredDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionCartShatteredDamage, BaseCartShatteredDamage);

    public int NextCourseDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionNextCourseDamage, BaseNextCourseDamage);

    public int NextCourseBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionNextCourseBlock, BaseNextCourseBlock);

    public int TeaRefillDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionTeaRefillDamage, BaseTeaRefillDamage);

    public int BillDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionBillDamage, BaseBillDamage);

    public int BillBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionBillBlock, BaseBillBlock);

    public int CartlessSlamDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionCartlessSlamDamage, BaseCartlessSlamDamage);

    public int CartlessSlamBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionCartlessSlamBlock, BaseCartlessSlamBlock);

    public override float HpBarSizeReduction => 84f;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    protected override string AttackSfx => BillSlamSfx;

    protected override string CastSfx => TeaSplashSfx;

    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_hurt";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/fabricator/fabricator_die";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsTableMannersPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsSkewerSpicePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsOysterAgilityPower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
        ModelDb.Power<VulnerablePower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<DexterityPower>().ResolvedBigIconPath,
        ModelDb.Power<ArtifactPower>().ResolvedBigIconPath,
        ModelDb.Power<NoDrawPower>().ResolvedBigIconPath,
        ModelDb.Card<ThingsSeaSaltBisque>().PortraitPath,
        ModelDb.Card<ThingsExpressVintage>().PortraitPath,
        ModelDb.Card<ThingsCaramelCustard>().PortraitPath,
        ModelDb.Card<ThingsCoalFiredSkewer>().PortraitPath,
        ModelDb.Card<ThingsEspressoShot>().PortraitPath,
        ModelDb.Card<ThingsIcedCitrusFizz>().PortraitPath,
        ModelDb.Card<ThingsCoastalOysters>().PortraitPath,
        ModelDb.Card<ThingsFlambeCrepe>().PortraitPath,
        ModelDb.Card<ThingsConductorsBento>().PortraitPath,
        ModelDb.Card<MegaCrit.Sts2.Core.Models.Cards.Burn>().PortraitPath,
    ]);

    public static int ComputeRequiredDishesToCalm(int livingPlayerCount)
    {
        int clamped = Math.Max(1, livingPlayerCount);
        return Math.Max(1, (clamped + 1) / 2);
    }

    public static int ComputeTabThreshold(int livingPlayerCount)
        => ComputeRequiredDishesToCalm(livingPlayerCount) * 3 + 1;

    public int GetTabThreshold()
    {
        int livingPlayers = CombatState?.Players.Count(p => p.Creature.IsAlive) ?? 1;
        return ComputeTabThreshold(livingPlayers);
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _politeCycleCount = 0;
        _hasAlertedOutrage = false;
        _cartDestroyed = false;
        _performedCartShattered = false;
        _serveNextCourseState = null;
        _teaRefillState = null;
        _presentTheBillState = null;
        _cartShatteredState = null;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (Creature != null && Creature.IsAlive && !Creature.HasPower<ThingsTableMannersPower>())
        {
            await PowerCmd.Apply<ThingsTableMannersPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                GetTabThreshold(),
                Creature,
                null);
        }
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var calmIdle = new AnimState("idle_loop", isLooping: true);
        var outragedIdle = new AnimState("outraged_idle_loop", isLooping: true);

        var serve = new AnimState("serve") { NextState = calmIdle };
        var bow = new AnimState("bow") { NextState = calmIdle };
        var alert = new AnimState("alert") { NextState = outragedIdle };
        var cast = new AnimState("cast") { NextState = outragedIdle };
        var attack = new AnimState("attack") { NextState = calmIdle };
        var multiAttack = new AnimState("multi_attack") { NextState = calmIdle };
        var powerUp = new AnimState("power_up") { NextState = calmIdle };
        var hurtCalm = new AnimState("hurt") { NextState = calmIdle };
        var hurtOutraged = new AnimState("hurt_outraged") { NextState = outragedIdle };
        var summon = new AnimState("summon") { NextState = calmIdle };
        var revive = new AnimState("revive") { NextState = calmIdle };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(calmIdle, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, outragedIdle, () => IsOutraged);
        animator.AddAnyState(CreatureAnimator.idleTrigger, calmIdle, () => !IsOutraged);
        animator.AddAnyState(ServeTrigger, serve);
        animator.AddAnyState(BowTrigger, bow);
        animator.AddAnyState(AlertTrigger, alert);
        animator.AddAnyState(CreatureAnimator.castTrigger, cast);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attack);
        animator.AddAnyState(MultiAttackTrigger, multiAttack);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUp);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtOutraged, () => IsOutraged);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtCalm, () => !IsOutraged);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);
        animator.AddAnyState("Summon", summon);
        return animator;
    }

    /// <summary>
    /// Pops Waiter's cloche in outrage (<c>alert</c> -> <c>outraged_idle_loop</c>) when a player turn
    /// begins with <c>SCALDING_OUTRAGE_MOVE</c> newly telegraphed.
    /// </summary>
    public async Task SyncOutrageStanceOnTurnStartAsync()
    {
        if (Creature == null || Creature.IsDead || !IsOutraged || _hasAlertedOutrage)
            return;

        if (CombatState == null || CombatManager.Instance.IsOverOrEnding)
            return;

        _hasAlertedOutrage = true;
        SfxCmd.Play(OutrageAlarmSfx);
        await CreatureCmd.TriggerAnim(Creature, AlertTrigger, 0.0f);
    }

    /// <summary>
    /// Called immediately by <see cref="ThingsTableMannersPower"/> when a dish is tasted while
    /// Waiter is telegraphing <c>SCALDING_OUTRAGE_MOVE</c>. Bows courteously and downgrades the
    /// intent live to <c>SERVE_NEXT_COURSE_MOVE</c> (even cycles) or <c>TEA_REFILL_MOVE</c> (odd cycles).
    /// </summary>
    public async Task OnDishTastedAsync()
    {
        if (!CanServeDishes)
            return;

        if (Creature == null || Creature.IsDead || !IsOutraged)
            return;

        if (CombatState == null || CombatManager.Instance.IsOverOrEnding)
            return;

        MoveState? politeState = (_politeCycleCount % 2 == 0)
            ? _serveNextCourseState
            : _teaRefillState;
        if (politeState == null)
            return;

        _hasAlertedOutrage = false;
        SetMoveImmediate(politeState, forceTransition: true);
        Sts2VersionSeam.RefreshMonsterIntentsUi(Creature);

        SfxCmd.Play(ServeChimeSfx);
        await CreatureCmd.TriggerAnim(Creature, BowTrigger, 0.0f);
    }

    /// <summary>
    /// Called immediately by <see cref="ThingsTableMannersPower"/> when the dining tab hits threshold.
    /// Snaps intent straight to <c>PRESENT_THE_BILL_MOVE</c> and triggers the stately bill stance.
    /// </summary>
    public async Task OnBillReadyAsync()
    {
        if (!CanServeDishes)
            return;

        if (Creature == null || Creature.IsDead || _presentTheBillState == null)
            return;

        if (CombatState == null || CombatManager.Instance.IsOverOrEnding)
            return;

        _hasAlertedOutrage = false;
        if (NextMove?.Id != PresentTheBillMoveId &&
            !ThingsSurrender.TryDeferBehindTransientOverride(this, _presentTheBillState) &&
            !IsPerformingMove)
        {
            SetMoveImmediate(_presentTheBillState, forceTransition: true);
            Sts2VersionSeam.RefreshMonsterIntentsUi(Creature);
        }

        SfxCmd.Play(BillReadySfx);
        await CreatureCmd.TriggerAnim(Creature, CreatureAnimator.powerUpTrigger, 0.0f);
    }

    /// <summary>
    /// Called immediately by <see cref="ThingsServiceCartPower"/> the instant the front-line
    /// <see cref="ThingsDiningCart"/> is destroyed. Permanently revokes serving ability, removes
    /// <see cref="ThingsTableMannersPower"/>, self-applies 2 <see cref="VulnerablePower"/>
    /// (preserving duration via <c>SkipNextDurationTick</c> if triggered during enemy turn),
    /// snaps intent once to <c>CART_SHATTERED_MOVE</c> (zero dishes served, +1 Strength),
    /// and pops Waiter's cloche in outrage.
    /// </summary>
    public async Task OnDiningCartDestroyedAsync(PlayerChoiceContext? choiceContext = null)
    {
        if (Creature == null || Creature.IsDead || CombatState == null || CombatManager.Instance.IsOverOrEnding)
            return;

        if (_cartDestroyed || HasLivingDiningCart)
            return;

        _cartDestroyed = true;

        if (Creature.GetPower<ThingsTableMannersPower>() is { } manners)
        {
            await PowerCmd.Remove(manners);
        }

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        bool hadVulnerable = Creature.HasPower<VulnerablePower>();
        bool duringEnemyTurn = CombatState.CurrentSide == CombatSide.Enemy;
        VulnerablePower? selfVuln = await PowerCmd.Apply<VulnerablePower>(
            choiceContext ?? new ThrowingPlayerChoiceContext(),
            Creature,
            CartDestroyedVulnerableStacks,
            Creature,
            null);
        if (duringEnemyTurn && !hadVulnerable && selfVuln != null)
        {
            selfVuln.SkipNextDurationTick = true;
        }

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        _hasAlertedOutrage = true;

        if (_cartShatteredState != null && NextMove?.Id != CartShatteredMoveId &&
            !ThingsSurrender.TryDeferBehindTransientOverride(this, _cartShatteredState))
        {
            if (NextMove != null && IsPerformingMove)
            {
                NextMove.FollowUpState = _cartShatteredState;
            }
            else
            {
                SetMoveImmediate(_cartShatteredState, forceTransition: true);
                Sts2VersionSeam.RefreshMonsterIntentsUi(Creature);
            }
        }

        SfxCmd.Play(OutrageAlarmSfx);
        await CreatureCmd.TriggerAnim(Creature, AlertTrigger, 0.0f);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var openingService = new MoveState(
            OpeningServiceMoveId,
            OpeningServiceMove,
            new SingleAttackIntent(OpeningDamage),
            new DefendIntent(),
            new StatusIntent(ServedDishCount));

        var scaldingOutrage = new MoveState(
            ScaldingOutrageMoveId,
            ScaldingOutrageMove,
            new SingleAttackIntent(OutrageDamage),
            new DebuffIntent(),
            new BuffIntent(),
            new StatusIntent(ServedDishCount));

        var serveNextCourse = new MoveState(
            ServeNextCourseMoveId,
            ServeNextCourseMove,
            new SingleAttackIntent(NextCourseDamage),
            new DefendIntent(),
            new StatusIntent(ServedDishCount));

        var teaRefill = new MoveState(
            TeaRefillMoveId,
            TeaRefillMove,
            new MultiAttackIntent(TeaRefillDamage, TeaRefillHits),
            new StatusIntent(ServedDishCount));

        var presentTheBill = new MoveState(
            PresentTheBillMoveId,
            PresentTheBillMove,
            new SingleAttackIntent(BillDamage),
            new DefendIntent(),
            new StatusIntent(ServedDishCount));

        // Leave MustPerformOnceBeforeTransitioning false so native overrides (ThingsSurrender, Stun)
        // can interrupt CART_SHATTERED_MOVE; postCartShatteredBranch prevents RollMove from skipping it
        // if the Cart dies after Waiter acted (e.g. enemy-turn retaliation / BeforeSideTurnStart).
        var cartShattered = new MoveState(
            CartShatteredMoveId,
            CartShatteredMove,
            new SingleAttackIntent(CartShatteredDamage),
            new DebuffIntent(),
            new BuffIntent());

        var cartlessTeaWhip = new MoveState(
            CartlessTeaWhipMoveId,
            CartlessTeaWhipMove,
            new MultiAttackIntent(TeaRefillDamage, TeaRefillHits));

        var cartlessPlatterSlam = new MoveState(
            CartlessPlatterSlamMoveId,
            CartlessPlatterSlamMove,
            new SingleAttackIntent(CartlessSlamDamage),
            new DefendIntent());

        var postCartShatteredBranch = new ConditionalBranchState("POST_CART_SHATTERED_BRANCH");
        postCartShatteredBranch.AddState(cartShattered, () => !_performedCartShattered);
        postCartShatteredBranch.AddState(cartlessTeaWhip, () => _performedCartShattered);

        _performedCartShattered = false;
        _serveNextCourseState = serveNextCourse;
        _teaRefillState = teaRefill;
        _presentTheBillState = presentTheBill;
        _cartShatteredState = cartShattered;

        // Turn 1 Opening Service -> Turn 2+ defaults to Scalding Outrage until calmed by a Dish
        openingService.FollowUpState = scaldingOutrage;
        scaldingOutrage.FollowUpState = scaldingOutrage;
        serveNextCourse.FollowUpState = scaldingOutrage;
        teaRefill.FollowUpState = scaldingOutrage;
        presentTheBill.FollowUpState = scaldingOutrage;

        // Cartless brawl cycle after Dining Cart destruction (0 dishes served)
        cartShattered.FollowUpState = postCartShatteredBranch;
        cartlessTeaWhip.FollowUpState = cartlessPlatterSlam;
        cartlessPlatterSlam.FollowUpState = cartlessTeaWhip;

        return new MonsterMoveStateMachine(
            [
                openingService,
                scaldingOutrage,
                serveNextCourse,
                teaRefill,
                presentTheBill,
                cartShattered,
                cartlessTeaWhip,
                cartlessPlatterSlam,
                postCartShatteredBranch,
            ],
            openingService);
    }

    private async Task OpeningServiceMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _hasAlertedOutrage = false;
        await DamageCmd.Attack(OpeningDamage)
            .FromMonster(this)
            .WithAttackerAnim(ServeTrigger, 0.54f)
            .WithAttackerFx(null, ServeChimeSfx)
            .WithHitFx("vfx/vfx_attack_blunt", TrayStrikeSfx)
            .Execute(null);

        if (Creature.IsAlive)
        {
            await CreatureCmd.GainBlock(Creature, OpeningBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive)
        {
            await ServeTwoDistinctDishesAsync(targets);
        }

        await WaitForCombatBeatAsync(0.22f);
    }

    private async Task ScaldingOutrageMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _hasAlertedOutrage = true;
        await DamageCmd.Attack(OutrageDamage)
            .FromMonster(this)
            .WithAttackerAnim(CreatureAnimator.castTrigger, 0.58f)
            .WithAttackerFx(null, TeaSplashSfx)
            .WithHitFx("vfx/vfx_attack_blunt", OutrageAlarmSfx)
            .Execute(null);

        IReadOnlyList<Creature> livingPlayers = targets.Where(t => t.IsAlive).ToList();
        if (Creature.IsAlive && livingPlayers.Count > 0)
        {
            await PowerCmd.Apply<WeakPower>(
                new ThrowingPlayerChoiceContext(),
                livingPlayers,
                OutrageWeakStacks,
                Creature,
                null);
        }

        if (Creature.IsAlive)
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                OutrageStrengthGain,
                Creature,
                null);
        }

        if (Creature.IsAlive)
        {
            await ServeTwoDistinctDishesAsync(targets);
        }

        await WaitForCombatBeatAsync(0.24f);
    }

    private async Task ServeNextCourseMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _politeCycleCount++;
        _hasAlertedOutrage = false;

        await DamageCmd.Attack(NextCourseDamage)
            .FromMonster(this)
            .WithAttackerAnim(ServeTrigger, 0.54f)
            .WithAttackerFx(null, ServeChimeSfx)
            .WithHitFx("vfx/vfx_attack_blunt", TrayStrikeSfx)
            .Execute(null);

        if (Creature.IsAlive)
        {
            await CreatureCmd.GainBlock(Creature, NextCourseBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive)
        {
            await ServeTwoDistinctDishesAsync(targets);
        }

        await WaitForCombatBeatAsync(0.22f);
    }

    private async Task TeaRefillMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _politeCycleCount++;
        _hasAlertedOutrage = false;

        await DamageCmd.Attack(TeaRefillDamage)
            .WithHitCount(TeaRefillHits)
            .FromMonster(this)
            .WithAttackerAnim(MultiAttackTrigger, 0.36f)
            .WithAttackerFx(null, TeaDoubleSfx)
            .WithHitFx("vfx/vfx_attack_slash", TrayStrikeSfx)
            .Execute(null);

        if (Creature.IsAlive)
        {
            await ServeTwoDistinctDishesAsync(targets);
        }

        await WaitForCombatBeatAsync(0.22f);
    }

    private async Task PresentTheBillMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _hasAlertedOutrage = false;

        await DamageCmd.Attack(BillDamage)
            .FromMonster(this)
            .WithAttackerAnim(CreatureAnimator.attackTrigger, 0.52f)
            .WithAttackerFx(null, BillReadySfx)
            .WithHitFx("vfx/vfx_attack_blunt", BillSlamSfx)
            .Execute(null);

        if (Creature.IsAlive)
        {
            await CreatureCmd.GainBlock(Creature, BillBlock, ValueProp.Move, null);

            if (CanServeDishes)
            {
                int nextThreshold = GetTabThreshold();
                ThingsTableMannersPower? manners = Creature.GetPower<ThingsTableMannersPower>();
                if (manners != null)
                {
                    await manners.ResetTabAfterBillAsync(nextThreshold);
                }
                else
                {
                    await PowerCmd.Apply<ThingsTableMannersPower>(
                        new ThrowingPlayerChoiceContext(),
                        Creature,
                        nextThreshold,
                        Creature,
                        null);
                }

                await ServeTwoDistinctDishesAsync(targets);
            }
        }

        await WaitForCombatBeatAsync(0.24f);
    }

    private async Task CartShatteredMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _performedCartShattered = true;
        _hasAlertedOutrage = false;
        await DamageCmd.Attack(CartShatteredDamage)
            .FromMonster(this)
            .WithAttackerAnim(CreatureAnimator.castTrigger, 0.58f)
            .WithAttackerFx(null, TeaSplashSfx)
            .WithHitFx("vfx/vfx_attack_blunt", OutrageAlarmSfx)
            .Execute(null);

        IReadOnlyList<Creature> livingPlayers = targets.Where(t => t.IsAlive).ToList();
        if (Creature.IsAlive && livingPlayers.Count > 0)
        {
            await PowerCmd.Apply<WeakPower>(
                new ThrowingPlayerChoiceContext(),
                livingPlayers,
                OutrageWeakStacks,
                Creature,
                null);
        }

        if (Creature.IsAlive)
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                CartShatteredStrengthGain,
                Creature,
                null);
        }

        await WaitForCombatBeatAsync(0.24f);
    }

    private async Task CartlessTeaWhipMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _hasAlertedOutrage = false;
        await DamageCmd.Attack(TeaRefillDamage)
            .WithHitCount(TeaRefillHits)
            .FromMonster(this)
            .WithAttackerAnim(MultiAttackTrigger, 0.36f)
            .WithAttackerFx(null, TeaDoubleSfx)
            .WithHitFx("vfx/vfx_attack_slash", TrayStrikeSfx)
            .Execute(null);

        await WaitForCombatBeatAsync(0.22f);
    }

    private async Task CartlessPlatterSlamMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _hasAlertedOutrage = false;
        await DamageCmd.Attack(CartlessSlamDamage)
            .FromMonster(this)
            .WithAttackerAnim(CreatureAnimator.attackTrigger, 0.52f)
            .WithAttackerFx(null, TrayStrikeSfx)
            .WithHitFx("vfx/vfx_attack_blunt", BillSlamSfx)
            .Execute(null);

        if (Creature.IsAlive)
        {
            await CreatureCmd.GainBlock(Creature, CartlessSlamBlock, ValueProp.Move, null);
        }

        await WaitForCombatBeatAsync(0.22f);
    }

    public const int DishMenuCount = 9;

    private async Task ServeTwoDistinctDishesAsync(IReadOnlyList<Creature> targets)
    {
        if (!CanServeDishes)
            return;

        if (CombatState == null)
            return;

        List<Creature> livingPlayers = targets
            .Where(t => t.IsAlive && t.IsPlayer && t.Player != null)
            .GroupBy(t => t.Player!.NetId)
            .Select(g => g.First())
            .ToList();
        if (livingPlayers.Count == 0)
            return;

        // Deterministic multiplayer-safe RNG: deal 2 DISTINCT coastal-express dishes from the 9-dish menu to every living player.
        foreach (Creature target in livingPlayers)
        {
            int first = CombatState.RunState.Rng.CombatCardGeneration.NextInt(DishMenuCount);
            int offset = CombatState.RunState.Rng.CombatCardGeneration.NextInt(DishMenuCount - 1);
            int second = (first + 1 + offset) % DishMenuCount;

            await AddDishByIndexAsync(target, first);
            await AddDishByIndexAsync(target, second);
        }
    }

    private static Task AddDishByIndexAsync(Creature target, int dishIndex)
    {
        return dishIndex switch
        {
            0 => CardPileCmd.AddToCombatAndPreview<ThingsSeaSaltBisque>(target, PileType.Hand, 1, null),
            1 => CardPileCmd.AddToCombatAndPreview<ThingsExpressVintage>(target, PileType.Hand, 1, null),
            2 => CardPileCmd.AddToCombatAndPreview<ThingsCaramelCustard>(target, PileType.Hand, 1, null),
            3 => CardPileCmd.AddToCombatAndPreview<ThingsCoalFiredSkewer>(target, PileType.Hand, 1, null),
            4 => CardPileCmd.AddToCombatAndPreview<ThingsEspressoShot>(target, PileType.Hand, 1, null),
            5 => CardPileCmd.AddToCombatAndPreview<ThingsIcedCitrusFizz>(target, PileType.Hand, 1, null),
            6 => CardPileCmd.AddToCombatAndPreview<ThingsCoastalOysters>(target, PileType.Hand, 1, null),
            7 => CardPileCmd.AddToCombatAndPreview<ThingsFlambeCrepe>(target, PileType.Hand, 1, null),
            _ => CardPileCmd.AddToCombatAndPreview<ThingsConductorsBento>(target, PileType.Hand, 1, null),
        };
    }
}
