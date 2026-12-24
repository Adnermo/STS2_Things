using System;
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
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Cards;
using STS2_Things.Compatibility;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 越框肖像画 (Unframed Portrait) — Act 3 "Journey" (征程) Corridor Regular Duo primary enemy.
/// An eerie matte-gouache oil-painting portrait stepping half-out of its gilded frame with a palette knife,
/// anchored in reality by its partner <see cref="ThingsStillLifeFrame"/>:
/// - Innate <see cref="ThingsCanvasRetreatPower"/> (遁入画境): while Still-Life Frame lives, losing 55 HP
///   (multiplayer-scaled via <see cref="Creature.ScaleHpForMultiplayer"/>: 55/132/198/264 in Act 3) during a Player Turn immediately pulls Portrait back into
///   the canvas with native <see cref="IntangiblePower"/> until it bursts out via <c>FRAME_BREACH</c> next turn.
/// - Destroying the last <see cref="ThingsStillLifeFrame"/> permanently strips Canvas Retreat, immediately
///   wrenches a hidden Portrait out of its painting, strips <see cref="IntangiblePower"/>, and applies 1 Vulnerable!
/// - Move cycle:
///   - T1 <c>PALETTE_CLEAVE</c> (调色刀横劈): 15 (A9+: 18) dmg + 1 Weak
///   - T2 <c>PIGMENT_DRIP</c> (流彩双斩): 7x2 (A9+: 8x2) dmg + 7 (A8+: 9) Block
///   - T3 (Still-Life alive) <c>CANVAS_WITHDRAW</c> (敛影入画): 11 (A9+: 13) dmg + retreat into canvas (Intangible 2 -> 1 across next Player Turn)
///   - T3 (Still-Life dead)  <c>UNBOUND_FRENZY</c> (脱框狂挥): 10x2 (A9+: 12x2) dmg + 2 Strength
///   - Whenever inside frame: <c>FRAME_BREACH</c> (破框挥刀): 22 (A9+: 26) dmg, bursts out &amp; immediately strips Intangible
/// </summary>
public sealed class ThingsUnframedPortrait : ThingsSpineMonster
{
    public const string RetreatTrigger = "Retreat";
    public const string EmergeAttackTrigger = "EmergeAttack";
    public const string EmergeStaggerTrigger = "EmergeStagger";
    public const string SlashDoubleTrigger = "SlashDouble";

    public const string PaletteCleaveMoveId = "PALETTE_CLEAVE";
    public const string PigmentDripMoveId = "PIGMENT_DRIP";
    public const string CanvasWithdrawMoveId = "CANVAS_WITHDRAW";
    public const string UnboundFrenzyMoveId = "UNBOUND_FRENZY";
    public const string FrameBreachMoveId = "FRAME_BREACH";
    public const string Turn3BranchId = "TURN3_BRANCH";
    public const string PostWithdrawBranchId = "POST_WITHDRAW_BRANCH";

    public const float AttackContact = 0.48f;
    public const float AttackDuration = 1.10f;
    public const float DoubleHit1 = 0.42f;
    public const float DoubleHit2 = 0.78f;
    public const float DoubleDuration = 1.30f;
    public const float RetreatSnapMoment = 0.36f;
    public const float RetreatDuration = 0.72f;
    public const float EmergeAttackContact = 0.50f;
    public const float EmergeAttackDuration = 1.18f;
    public const float EmergeStaggerSnap = 0.34f;
    public const float EmergeStaggerDuration = 0.68f;

    public const int PaletteCleaveWeakStacks = 1;
    public const int PigmentDripHits = 2;
    public const int UnboundFrenzyHits = 2;
    public const int UnboundFrenzyStrength = 2;
    public const int StillLifeShatterVulnerableStacks = 1;

    private const string RetreatSfx = "event:/sfx/enemy/enemy_attacks/soul_fysh/soul_fysh_intangible";
    private const string ReappearSfx = "event:/sfx/enemy/enemy_attacks/soul_fysh/soul_fysh_reappear";
    private const string BreachSfx = "event:/sfx/enemy/enemy_attacks/vantom/vantom_dismember";
    private const string DoubleSlashSfx = "event:/sfx/enemy/enemy_attacks/scroll_of_biting/scroll_of_biting_bite_double";
    private const string FrameShatterSfx = "event:/sfx/enemy/enemy_attacks/workbug_rock/workbug_rock_stun";

    private bool _isInsideFrame;
    private bool _grantedIntangibleWhileFramed;

    private MoveState? _paletteCleaveState;
    private MoveState? _pigmentDripState;
    private MoveState? _canvasWithdrawState;
    private MoveState? _unboundFrenzyState;
    private MoveState? _frameBreachState;

    protected override string AssetSlug => "unframed_portrait";

    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/vantom/vantom_inky_lance";
    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/vantom/vantom_buff";
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/soul_fysh/soul_fysh_hurt";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/scroll_of_biting/scroll_of_biting_die";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Magic;

    public bool IsInsideFrame => _isInsideFrame;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 182, 166);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 190, 174);

    public override float HpBarSizeReduction => 36f;

    public int PaletteCleaveDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 18, 15);

    public int PigmentDripDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 8, 7);

    public int PigmentDripBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 9, 7);

    public int CanvasWithdrawDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 13, 11);

    public int UnboundFrenzyDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 12, 10);

    public int FrameBreachDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 26, 22);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsCanvasRetreatPower>().ResolvedBigIconPath,
        ModelDb.Power<IntangiblePower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<VulnerablePower>().ResolvedBigIconPath,
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _isInsideFrame = false;
        _grantedIntangibleWhileFramed = false;
        _paletteCleaveState = null;
        _pigmentDripState = null;
        _canvasWithdrawState = null;
        _unboundFrenzyState = null;
        _frameBreachState = null;
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var idleLoop = new AnimState("idle_loop", isLooping: true);
        var idleFramed = new AnimState("idle_framed", isLooping: true);

        var retreat = new AnimState("retreat") { NextState = idleFramed };
        var emergeAttack = new AnimState("emerge_attack") { NextState = idleLoop };
        var emergeStagger = new AnimState("emerge_stagger") { NextState = idleLoop };
        var attack = new AnimState("attack") { NextState = idleLoop };
        var slashDouble = new AnimState("slash_double") { NextState = idleLoop };
        var hurt = new AnimState("hurt") { NextState = idleLoop };
        var hurtFramed = new AnimState("hurt_framed") { NextState = idleFramed };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(_isInsideFrame ? idleFramed : idleLoop, controller);

        animator.AddAnyState(CreatureAnimator.idleTrigger, idleLoop, () => !_isInsideFrame);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idleFramed, () => _isInsideFrame);

        animator.AddAnyState(CreatureAnimator.attackTrigger, attack);
        animator.AddAnyState(CreatureAnimator.castTrigger, attack);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, retreat);

        animator.AddAnyState(CreatureAnimator.hitTrigger, hurt, () => !_isInsideFrame);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtFramed, () => _isInsideFrame);

        animator.AddAnyState(CreatureAnimator.deathTrigger, die);

        animator.AddAnyState(RetreatTrigger, retreat);
        animator.AddAnyState(EmergeAttackTrigger, emergeAttack);
        animator.AddAnyState(EmergeStaggerTrigger, emergeStagger);
        animator.AddAnyState(SlashDoubleTrigger, slashDouble);

        return animator;
    }

    protected override void OnBeforeAnimPlayedInCompendium(string id)
    {
        if (!IsMutable)
            return;

        _isInsideFrame = id is "idle_framed" or "hurt_framed" or "retreat";
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        _isInsideFrame = false;
        _grantedIntangibleWhileFramed = false;

        if (HasLivingStillLifePartner() && !Creature.HasPower<ThingsCanvasRetreatPower>())
        {
            int threshold = ThingsCanvasRetreatPower.ComputeTurnThreshold(CombatState);
            await PowerCmd.Apply<ThingsCanvasRetreatPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                threshold,
                Creature,
                null);
        }
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Enemy ||
            !Creature.IsAlive ||
            CombatManager.Instance.IsOverOrEnding ||
            ExternalCombatSimulationGuard.IsActive(Creature))
        {
            return;
        }

        if (_isInsideFrame)
        {
            // Safety invariant: while hidden inside the canvas, Portrait keeps Intangible across
            // the upcoming Player Turn until it emerges via FRAME_BREACH or Still-Life shatters.
            if (!Creature.HasPower<IntangiblePower>())
            {
                await PowerCmd.Apply<IntangiblePower>(choiceContext, Creature, 1m, Creature, null);
                _grantedIntangibleWhileFramed = true;
            }
        }
        else if (_grantedIntangibleWhileFramed)
        {
            await StripFramedIntangibleAsync();
        }
    }

    public bool HasLivingStillLifePartner()
    {
        var self = TryGetCreature();
        return self?.CombatState?.Enemies.Any(e =>
            e != self &&
            e.IsAlive &&
            e.Monster is ThingsStillLifeFrame) == true;
    }

    internal async Task EnterFrameFromDamageAsync(PlayerChoiceContext choiceContext)
    {
        if (!Creature.IsAlive ||
            CombatManager.Instance.IsOverOrEnding ||
            _isInsideFrame ||
            !HasLivingStillLifePartner())
        {
            return;
        }

        _isInsideFrame = true;
        SfxCmd.Play(RetreatSfx);
        NPaintSplashVfx.PlayCanvasRetreat(Creature);
        await BeginMotion(RetreatTrigger, "retreat", RetreatSnapMoment);

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || !_isInsideFrame)
            return;

        // Player-turn retreat grants 1 native Intangible for the remainder of this Player Turn;
        // FRAME_BREACH immediately strips it on the upcoming Enemy Turn as Portrait bursts out.
        if (Creature.GetPowerAmount<IntangiblePower>() < 1)
        {
            await PowerCmd.Apply<IntangiblePower>(choiceContext, Creature, 1m, Creature, null);
        }
        _grantedIntangibleWhileFramed = true;

        if (_frameBreachState != null &&
            !ThingsSurrender.TryDeferBehindTransientOverride(this, _frameBreachState))
        {
            SetMoveImmediate(_frameBreachState, forceTransition: true);
            if (TestMode.IsOff && CombatState?.IsLiveCombat() == true)
                RefreshMonsterIntentsUi(Creature);
        }

        Creature.GetPower<ThingsCanvasRetreatPower>()?.RefreshDisplay();
        await FinishMotion("retreat", RetreatDuration);
    }

    private async Task EnterFrameFromMoveAsync(PlayerChoiceContext choiceContext)
    {
        if (!Creature.IsAlive ||
            CombatManager.Instance.IsOverOrEnding ||
            _isInsideFrame ||
            !HasLivingStillLifePartner())
        {
            return;
        }

        _isInsideFrame = true;
        SfxCmd.Play(RetreatSfx);
        NPaintSplashVfx.PlayCanvasRetreat(Creature);
        await BeginMotion(RetreatTrigger, "retreat", RetreatSnapMoment);

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || !_isInsideFrame)
            return;

        // Enemy-turn withdraw grants 2 native Intangible stacks: AfterSideTurnEnd(Enemy) decrements
        // 2 -> 1 so Intangible (1) protects Portrait across the entire next Player Turn until FRAME_BREACH.
        int needed = Math.Max(0, 2 - Creature.GetPowerAmount<IntangiblePower>());
        if (needed > 0)
        {
            await PowerCmd.Apply<IntangiblePower>(choiceContext, Creature, needed, Creature, null);
        }
        _grantedIntangibleWhileFramed = true;

        Creature.GetPower<ThingsCanvasRetreatPower>()?.RefreshDisplay();
        await FinishMotion("retreat", RetreatDuration);
    }

    internal async Task OnStillLifeDestroyedAsync(PlayerChoiceContext choiceContext)
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        bool wasInsideFrame = _isInsideFrame;

        if (Creature.GetPower<ThingsCanvasRetreatPower>() is { } retreatPower)
            await PowerCmd.Remove(retreatPower);

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (wasInsideFrame)
        {
            _isInsideFrame = false;
            _grantedIntangibleWhileFramed = false;

            if (Creature.GetPower<IntangiblePower>() is { } intangible)
                await PowerCmd.Remove(intangible);

            SfxCmd.Play(FrameShatterSfx);
            SfxCmd.Play(ReappearSfx);
            NPaintSplashVfx.PlayFrameShatter(Creature);
            await BeginMotion(EmergeStaggerTrigger, "emerge_stagger", EmergeStaggerSnap);

            if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                return;

            bool hadVulnerable = Creature.HasPower<VulnerablePower>();
            bool duringEnemyTurn = CombatState?.CurrentSide == CombatSide.Enemy;
            VulnerablePower? selfVuln = await PowerCmd.Apply<VulnerablePower>(
                choiceContext,
                Creature,
                StillLifeShatterVulnerableStacks,
                Creature,
                null);
            if (duringEnemyTurn && !hadVulnerable && selfVuln != null)
            {
                selfVuln.SkipNextDurationTick = true;
            }

            if (_paletteCleaveState != null && NextMove?.Id == FrameBreachMoveId)
            {
                SetMoveImmediate(_paletteCleaveState, forceTransition: true);
                if (TestMode.IsOff && CombatState?.IsLiveCombat() == true)
                    RefreshMonsterIntentsUi(Creature);
            }
            else if (_paletteCleaveState != null &&
                     NextMove != null &&
                     ThingsSurrender.IsTransientOverrideMove(NextMove))
            {
                // Redirect both DEBUFF_WEAK and STUNNED (including FollowUpStateId-only instances
                // and already-performed overrides awaiting RollMove) out of stale FRAME_BREACH.
                NextMove.FollowUpState = _paletteCleaveState;
            }

            await FinishMotion("emerge_stagger", EmergeStaggerDuration);
        }
        else if (_unboundFrenzyState != null && NextMove?.Id == CanvasWithdrawMoveId)
        {
            SetMoveImmediate(_unboundFrenzyState, forceTransition: true);
            if (TestMode.IsOff && CombatState?.IsLiveCombat() == true)
                RefreshMonsterIntentsUi(Creature);
        }
        else if (NextMove != null && ThingsSurrender.IsTransientOverrideMove(NextMove))
        {
            string? effectiveId = ThingsSurrender.ResolveEffectiveMoveId(this);
            if (effectiveId == FrameBreachMoveId && _paletteCleaveState != null)
            {
                NextMove.FollowUpState = _paletteCleaveState;
            }
            else if (effectiveId == CanvasWithdrawMoveId && _unboundFrenzyState != null)
            {
                NextMove.FollowUpState = _unboundFrenzyState;
            }
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        _paletteCleaveState = new MoveState(
            PaletteCleaveMoveId,
            PaletteCleaveMove,
            new SingleAttackIntent(PaletteCleaveDamage),
            new DebuffIntent());

        _pigmentDripState = new MoveState(
            PigmentDripMoveId,
            PigmentDripMove,
            new MultiAttackIntent(PigmentDripDamage, PigmentDripHits),
            new DefendIntent());

        _canvasWithdrawState = new MoveState(
            CanvasWithdrawMoveId,
            CanvasWithdrawMove,
            new SingleAttackIntent(CanvasWithdrawDamage),
            new BuffIntent());

        _unboundFrenzyState = new MoveState(
            UnboundFrenzyMoveId,
            UnboundFrenzyMove,
            new MultiAttackIntent(UnboundFrenzyDamage, UnboundFrenzyHits),
            new BuffIntent());

        _frameBreachState = new MoveState(
            FrameBreachMoveId,
            FrameBreachMove,
            new SingleAttackIntent(FrameBreachDamage));

        var turn3Branch = new ConditionalBranchState(Turn3BranchId);
        turn3Branch.AddState(_frameBreachState, () => _isInsideFrame);
        turn3Branch.AddState(_canvasWithdrawState, () => !_isInsideFrame && HasLivingStillLifePartner());
        turn3Branch.AddState(_unboundFrenzyState, () => !_isInsideFrame && !HasLivingStillLifePartner());

        var postWithdrawBranch = new ConditionalBranchState(PostWithdrawBranchId);
        postWithdrawBranch.AddState(_frameBreachState, () => _isInsideFrame);
        postWithdrawBranch.AddState(_paletteCleaveState, () => !_isInsideFrame);

        _paletteCleaveState.FollowUpState = _pigmentDripState;
        _pigmentDripState.FollowUpState = turn3Branch;
        _canvasWithdrawState.FollowUpState = postWithdrawBranch;
        _unboundFrenzyState.FollowUpState = _paletteCleaveState;
        _frameBreachState.FollowUpState = _paletteCleaveState;

        return new MonsterMoveStateMachine(
            [
                _paletteCleaveState,
                _pigmentDripState,
                _canvasWithdrawState,
                _unboundFrenzyState,
                _frameBreachState,
                turn3Branch,
                postWithdrawBranch,
            ],
            _paletteCleaveState);
    }

    private async Task PaletteCleaveMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(PaletteCleaveDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", AttackContact))
            .WithAttackerFx(null, AttackSfx)
            .WithHitFx("vfx/vfx_attack_slash")
            .WithHitVfxNode(static target => NPaintSplashVfx.CreatePigmentSplash(target))
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            IReadOnlyList<Creature> living = targets.Where(t => t.IsAlive).ToList();
            if (living.Count > 0)
            {
                await PowerCmd.Apply<WeakPower>(
                    new ThrowingPlayerChoiceContext(),
                    living,
                    PaletteCleaveWeakStacks,
                    Creature,
                    null);
            }
        }

        await FinishMotion("attack", AttackDuration);
    }

    private async Task PigmentDripMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(PigmentDripDamage)
            .WithHitCount(PigmentDripHits)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(SlashDoubleTrigger, "slash_double", DoubleHit1))
            .OnlyPlayAnimOnce()
            .WithAttackerFx(null, DoubleSlashSfx)
            .WithHitFx("vfx/vfx_attack_slash")
            .WithHitVfxNode(static target => NPaintSplashVfx.CreatePigmentSplash(target))
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, PigmentDripBlock, ValueProp.Move, null);
        }

        await FinishMotion("slash_double", DoubleDuration);
    }

    private async Task CanvasWithdrawMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(CanvasWithdrawDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", AttackContact))
            .WithAttackerFx(null, AttackSfx)
            .WithHitFx("vfx/vfx_attack_slash")
            .WithHitVfxNode(static target => NPaintSplashVfx.CreatePigmentSplash(target))
            .Execute(null);

        await FinishMotion("attack", AttackDuration);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && HasLivingStillLifePartner())
        {
            await EnterFrameFromMoveAsync(new ThrowingPlayerChoiceContext());
        }
    }

    private async Task UnboundFrenzyMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(UnboundFrenzyDamage)
            .WithHitCount(UnboundFrenzyHits)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(SlashDoubleTrigger, "slash_double", DoubleHit1))
            .OnlyPlayAnimOnce()
            .WithAttackerFx(null, DoubleSlashSfx)
            .WithHitFx("vfx/vfx_attack_slash")
            .WithHitVfxNode(static target => NPaintSplashVfx.CreatePigmentSplash(target))
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                UnboundFrenzyStrength,
                Creature,
                null);
        }

        await FinishMotion("slash_double", DoubleDuration);
    }

    private async Task FrameBreachMove(IReadOnlyList<Creature> targets)
    {
        _isInsideFrame = false;

        await DamageCmd.Attack(FrameBreachDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                await BeginMotion(EmergeAttackTrigger, "emerge_attack", EmergeAttackContact);
                SfxCmd.Play(ReappearSfx);
            })
            .WithAttackerFx(null, BreachSfx)
            .WithHitFx("vfx/vfx_giant_horizontal_slash")
            .WithHitVfxNode(static target => NPaintSplashVfx.CreateCanvasBreach(target))
            .Execute(null);

        await StripFramedIntangibleAsync();
        await FinishMotion("emerge_attack", EmergeAttackDuration);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await RearmCanvasRetreatPowerAsync();
        }
    }

    private async Task StripFramedIntangibleAsync()
    {
        if (!_grantedIntangibleWhileFramed)
            return;

        _grantedIntangibleWhileFramed = false;
        if (Creature.GetPower<IntangiblePower>() is { } intangible)
            await PowerCmd.Remove(intangible);
    }

    private async Task RearmCanvasRetreatPowerAsync()
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (!HasLivingStillLifePartner())
        {
            if (Creature.GetPower<ThingsCanvasRetreatPower>() is { } stale)
                await PowerCmd.Remove(stale);
            return;
        }

        int threshold = ThingsCanvasRetreatPower.ComputeTurnThreshold(CombatState);
        if (Creature.GetPower<ThingsCanvasRetreatPower>() is { } existing)
        {
            existing.ResetTurnCounter(threshold);
        }
        else
        {
            await PowerCmd.Apply<ThingsCanvasRetreatPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                threshold,
                Creature,
                null);
        }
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
