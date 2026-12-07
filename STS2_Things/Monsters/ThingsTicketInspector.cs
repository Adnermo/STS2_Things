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
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Cards;
using STS2_Things.Powers;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 列车检票员 (Ticket Inspector) — Act 3 "Journey" Vintage Coastal Train clockwork automaton.
/// - Peaceful Window (Turns 1–2): If the player never attacks it during Turn 1 or Turn 2,
///   it scans calmly on Turn 1 (+Block) and collects 150 Gold as a fare surcharge on Turn 2,
///   tipping its conductor cap and escaping to end combat immediately.
/// - Hostile Enforcement (Triggered immediately if attacked during Turn 1 or Turn 2):
///   Flares blazing crimson red and switches intent right away to <c>FARE_EVASION_MOVE</c>
///   (13/15 dmg + stuffs 2 <see cref="ThingsScrapTicket"/> cards directly into Hand),
///   then cycles enforcement strikes:
///   <c>PUNCH_CLIP_MOVE</c> (7x2 / 8x2 + Frail) -> <c>CONDUCTOR_FINING_MOVE</c>
///   (11/13 dmg + 9/12 Block + 1/2 Strength + 2 Scrap Tickets to Discard) ->
///   <c>EMERGENCY_BRAKE_SLAM_MOVE</c> (16/20 dmg) -> repeat.
/// </summary>
public sealed class ThingsTicketInspector : ThingsSpineMonster
{
    public const string TicketCheckMoveId = "TICKET_CHECK_MOVE";
    public const string CollectFareMoveId = "COLLECT_FARE_MOVE";
    public const string FareEvasionMoveId = "FARE_EVASION_MOVE";
    public const string PunchClipMoveId = "PUNCH_CLIP_MOVE";
    public const string ConductorFiningMoveId = "CONDUCTOR_FINING_MOVE";
    public const string EmergencyBrakeSlamMoveId = "EMERGENCY_BRAKE_SLAM_MOVE";

    public const string ScanTrigger = "Scan";
    public const string FleeTrigger = "Flee";
    public const string AlertTrigger = "Alert";
    public const string MultiAttackTrigger = "MultiAttack";

    public const int PeacefulInspectionTurns = 2;
    public const int FareGoldCost = 150;
    public const int InitialScrapTickets = 2;
    public const int RepeatScrapTickets = 2;
    public const int PunchClipHits = 2;
    public const int PunchClipFrailStacks = 1;

    private const string AlarmSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_buff";
    private const string ScanSfx = "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_buff";
    private const string GoldLargeSfx = "event:/sfx/ui/gold/gold_3";
    private const string SingleHitSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";
    private const string DoubleHitSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_double";
    private const string HeavySlamSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_heavy_attack";
    private const string TicketBurstSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_dash";

    private bool _isProvoked;
    private bool _fareCollected;
    private bool _performedFareEvasion;
    private MoveState? _fareEvasionState;

    public bool IsProvoked => _isProvoked;

    public bool FareCollected => _fareCollected;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 154, 142);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 162, 150);

    public int CheckBlockAmount => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 11, 8);

    public int FareEvasionDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 15, 13);

    public int PunchClipDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 8, 7);

    public int ConductorFiningDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 13, 11);

    public int ConductorFiningBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 12, 9);

    public int ConductorFiningStrength => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 2, 1);

    public int EmergencyBrakeDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 20, 16);

    public override float HpBarSizeReduction => 96f;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    protected override string AttackSfx => SingleHitSfx;

    protected override string CastSfx => TicketBurstSfx;

    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_hurt";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_die";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsFareInspectionPower>().ResolvedBigIconPath,
        ModelDb.Power<FrailPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Card<ThingsScrapTicket>().PortraitPath,
    ]);

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _isProvoked = false;
        _fareCollected = false;
        _performedFareEvasion = false;
        _fareEvasionState = null;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (Creature != null && Creature.IsAlive && !Creature.HasPower<ThingsFareInspectionPower>())
        {
            await PowerCmd.Apply<ThingsFareInspectionPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                PeacefulInspectionTurns,
                Creature,
                null);
        }
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var calmIdle = new AnimState("idle_loop", isLooping: true);
        var hostileIdle = new AnimState("hostile_idle_loop", isLooping: true);

        var scan = new AnimState("scan") { NextState = calmIdle };
        var flee = new AnimState("flee");
        var alert = new AnimState("alert") { NextState = hostileIdle };
        var cast = new AnimState("cast") { NextState = hostileIdle };
        var attack = new AnimState("attack") { NextState = hostileIdle };
        var multiAttack = new AnimState("multi_attack") { NextState = hostileIdle };
        var powerUp = new AnimState("power_up") { NextState = hostileIdle };
        var hurtCalm = new AnimState("hurt") { NextState = calmIdle };
        var hurtHostile = new AnimState("hurt_hostile") { NextState = hostileIdle };
        var summon = new AnimState("summon") { NextState = calmIdle };
        var revive = new AnimState("revive") { NextState = calmIdle };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(calmIdle, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, hostileIdle, () => IsProvoked);
        animator.AddAnyState(CreatureAnimator.idleTrigger, calmIdle, () => !IsProvoked);
        animator.AddAnyState(ScanTrigger, scan);
        animator.AddAnyState(FleeTrigger, flee);
        animator.AddAnyState(AlertTrigger, alert);
        animator.AddAnyState(CreatureAnimator.castTrigger, cast);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attack);
        animator.AddAnyState(MultiAttackTrigger, multiAttack);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUp);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtHostile, () => IsProvoked);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtCalm, () => !IsProvoked);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);
        animator.AddAnyState("Summon", summon);
        return animator;
    }

    /// <summary>
    /// Called immediately by <see cref="ThingsFareInspectionPower"/> when a player attacks the Inspector
    /// during Turn 1 or Turn 2. Switches to crimson hostile stance and flips intent straight to
    /// <c>FARE_EVASION_MOVE</c> (13/15 dmg + 2 Scrap Tickets into Hand).
    /// </summary>
    public async Task OnProvokedAsync()
    {
        if (_isProvoked || Creature == null || Creature.IsDead || Creature.CurrentHp <= 0)
            return;

        if (CombatState == null || CombatManager.Instance.IsOverOrEnding)
            return;

        _isProvoked = true;
        SfxCmd.Play(AlarmSfx);
        await CreatureCmd.TriggerAnim(Creature, AlertTrigger, 0.0f);

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (_fareEvasionState != null && NextMove?.Id != FareEvasionMoveId &&
            !ThingsSurrender.TryDeferBehindTransientOverride(this, _fareEvasionState))
        {
            if (NextMove != null && IsPerformingMove)
            {
                NextMove.FollowUpState = _fareEvasionState;
            }
            else
            {
                SetMoveImmediate(_fareEvasionState, forceTransition: true);
            }
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var ticketCheck = new MoveState(
            TicketCheckMoveId,
            TicketCheckMove,
            new DefendIntent(),
            new UnknownIntent());

        var collectFare = new MoveState(
            CollectFareMoveId,
            CollectFareMove,
            new EscapeIntent());

        // Leave MustPerformOnceBeforeTransitioning false so native overrides (ThingsSurrender, Stun)
        // can interrupt FARE_EVASION_MOVE; postFareEvasionBranch prevents RollMove from skipping it
        // if provoked after Inspector acted (e.g. enemy-turn retaliation / BeforeSideTurnStart).
        var fareEvasion = new MoveState(
            FareEvasionMoveId,
            FareEvasionMove,
            new SingleAttackIntent(FareEvasionDamage),
            new StatusIntent(InitialScrapTickets));

        var punchClip = new MoveState(
            PunchClipMoveId,
            PunchClipMove,
            new MultiAttackIntent(PunchClipDamage, PunchClipHits),
            new DebuffIntent());

        var conductorFining = new MoveState(
            ConductorFiningMoveId,
            ConductorFiningMove,
            new SingleAttackIntent(ConductorFiningDamage),
            new DefendIntent(),
            new BuffIntent(),
            new StatusIntent(RepeatScrapTickets));

        var emergencyBrakeSlam = new MoveState(
            EmergencyBrakeSlamMoveId,
            EmergencyBrakeSlamMove,
            new SingleAttackIntent(EmergencyBrakeDamage));

        var postFareEvasionBranch = new ConditionalBranchState("POST_FARE_EVASION_BRANCH");
        postFareEvasionBranch.AddState(fareEvasion, () => !_performedFareEvasion);
        postFareEvasionBranch.AddState(punchClip, () => _performedFareEvasion);

        _performedFareEvasion = false;
        _fareEvasionState = fareEvasion;

        // Peaceful branch (Turns 1 -> 2): Scan -> Collect 150G Fare & Escape
        ticketCheck.FollowUpState = collectFare;
        collectFare.FollowUpState = collectFare;

        // Hostile enforcement cycle (13 / 7x2 / 11 / 16 A0 base damage)
        fareEvasion.FollowUpState = postFareEvasionBranch;
        punchClip.FollowUpState = conductorFining;
        conductorFining.FollowUpState = emergencyBrakeSlam;
        emergencyBrakeSlam.FollowUpState = punchClip;

        return new MonsterMoveStateMachine(
            [ticketCheck, collectFare, fareEvasion, punchClip, conductorFining, emergencyBrakeSlam, postFareEvasionBranch],
            ticketCheck);
    }

    private async Task TicketCheckMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        SfxCmd.Play(ScanSfx);
        await CreatureCmd.TriggerAnim(Creature, ScanTrigger, 0.0f);
        await WaitForCombatBeatAsync(0.50f);
        await CreatureCmd.GainBlock(Creature, CheckBlockAmount, ValueProp.Move, null);

        ThingsFareInspectionPower? inspection = Creature.GetPower<ThingsFareInspectionPower>();
        if (inspection != null && inspection.Amount > 1)
        {
            await PowerCmd.Decrement(inspection);
        }

        await WaitForCombatBeatAsync(0.35f);
    }

    private async Task CollectFareMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead || CombatState == null)
            return;

        // Deduct 150 Gold fare surcharge from every living player once per combat (clamped at 0);
        // skip if Seller (including escaped) already collected the fare while Inspector was stunned.
        bool alreadyCollected = CombatState.Enemies
            .Concat(CombatState.EscapedCreatures)
            .Any(c => (c.Monster is ThingsTicketInspector inspector && inspector.FareCollected)
                   || (c.Monster is ThingsTicketSeller seller && seller.FareCollected));

        if (!alreadyCollected)
        {
            _fareCollected = true;
            List<Player> livingPlayers = CombatState.Players
                .Where(p => p.Creature.IsAlive)
                .ToList();

            SfxCmd.Play(GoldLargeSfx);
            foreach (Player player in livingPlayers)
            {
                int fare = Mathf.Min(FareGoldCost, player.Gold);
                if (fare > 0)
                {
                    await PlayerCmd.LoseGold(fare, player);
                }
            }
        }
        else
        {
            SfxCmd.Play(ScanSfx);
        }

        await CreatureCmd.TriggerAnim(Creature, FleeTrigger, 0.0f);
        await WaitForCombatBeatAsync(1.15f);
        await CreatureCmd.Escape(Creature);
    }

    private async Task FareEvasionMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _performedFareEvasion = true;
        await DamageCmd.Attack(FareEvasionDamage)
            .FromMonster(this)
            .WithAttackerAnim(CreatureAnimator.castTrigger, 0.62f)
            .WithAttackerFx(null, TicketBurstSfx)
            .WithHitFx("vfx/vfx_attack_blunt", SingleHitSfx)
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            IReadOnlyList<Creature> living = targets.Where(t => t.IsAlive).ToList();
            if (living.Count > 0)
            {
                await CardPileCmd.AddToCombatAndPreview<ThingsScrapTicket>(
                    living,
                    PileType.Hand,
                    InitialScrapTickets,
                    null);
            }
        }

        await WaitForCombatBeatAsync(0.25f);
    }

    private async Task PunchClipMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await DamageCmd.Attack(PunchClipDamage)
            .WithHitCount(PunchClipHits)
            .FromMonster(this)
            .WithAttackerAnim(MultiAttackTrigger, 0.36f)
            .WithAttackerFx(null, DoubleHitSfx)
            .WithHitFx("vfx/vfx_attack_slash", SingleHitSfx)
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            IReadOnlyList<Creature> living = targets.Where(t => t.IsAlive).ToList();
            if (living.Count > 0)
            {
                await PowerCmd.Apply<FrailPower>(
                    new ThrowingPlayerChoiceContext(),
                    living,
                    PunchClipFrailStacks,
                    Creature,
                    null);
            }
        }

        await WaitForCombatBeatAsync(0.20f);
    }

    private async Task ConductorFiningMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await DamageCmd.Attack(ConductorFiningDamage)
            .FromMonster(this)
            .WithAttackerAnim(CreatureAnimator.attackTrigger, 0.48f)
            .WithAttackerFx(null, SingleHitSfx)
            .WithHitFx("vfx/vfx_attack_blunt", SingleHitSfx)
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, ConductorFiningBlock, ValueProp.Move, null);
            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Apply<StrengthPower>(
                    new ThrowingPlayerChoiceContext(),
                    Creature,
                    ConductorFiningStrength,
                    Creature,
                    null);
            }

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                IReadOnlyList<Creature> living = targets.Where(t => t.IsAlive).ToList();
                if (living.Count > 0)
                {
                    await CardPileCmd.AddToCombatAndPreview<ThingsScrapTicket>(
                        living,
                        PileType.Discard,
                        RepeatScrapTickets,
                        null);
                }
            }
        }

        await WaitForCombatBeatAsync(0.20f);
    }

    private async Task EmergencyBrakeSlamMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await DamageCmd.Attack(EmergencyBrakeDamage)
            .FromMonster(this)
            .WithAttackerAnim(CreatureAnimator.attackTrigger, 0.48f)
            .WithAttackerFx(null, HeavySlamSfx)
            .WithHitFx("vfx/vfx_attack_blunt", HeavySlamSfx)
            .Execute(null);

        await WaitForCombatBeatAsync(0.25f);
    }
}
