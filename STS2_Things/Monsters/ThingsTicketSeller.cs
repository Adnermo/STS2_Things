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
/// 列车售票员 (Ticket Seller) — Rear-row brass cash-register / ticket-booth automaton partnered with
/// <see cref="ThingsTicketInspector"/> on the Act 3 intact vintage coastal train carriage.
/// - Peaceful Window (Turns 1–2): Rings its brass station bell to shield both automatons on Turn 1,
///   then issues a farewell receipt and escapes on Turn 2 (respecting Inspector's single 150G deduction
///   so players are never double-charged, while safely collecting the 150G fare if Inspector died first).
/// - Duo Provocation: Attacking EITHER the Inspector or the Seller during Turns 1–2 immediately
///   provokes BOTH automatons into blazing crimson hostile stance!
/// - Hostile Support Cycle:
///   <c>STAMP_SURCHARGE_MOVE</c> (+1/+2 Str to all allies + 8/11 Block to Inspector, or self + bonus Str if solo) ->
///   <c>PRINT_SCRAP_TICKETS_MOVE</c> (7/9 dmg + 2 Scrap Tickets to Discard) ->
///   <c>RING_ALARM_BELL_MOVE</c> (8/10 Block to all allies + 1 Vulnerable to players) -> repeat.
/// </summary>
public sealed class ThingsTicketSeller : ThingsSpineMonster
{
    public const string PrepareReceiptMoveId = "PREPARE_RECEIPT_MOVE";
    public const string IssueReceiptEscapeMoveId = "ISSUE_RECEIPT_ESCAPE_MOVE";
    public const string StampSurchargeMoveId = "STAMP_SURCHARGE_MOVE";
    public const string PrintScrapTicketsMoveId = "PRINT_SCRAP_TICKETS_MOVE";
    public const string RingAlarmBellMoveId = "RING_ALARM_BELL_MOVE";

    public const string ScanTrigger = "Scan";
    public const string FleeTrigger = "Flee";
    public const string AlertTrigger = "Alert";

    public const int PrintedScrapTickets = 2;

    private const string BellChimeSfx = "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_buff";
    private const string AlarmBellSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_buff";
    private const string GoldLargeSfx = "event:/sfx/ui/gold/gold_3";
    private const string MalletHitSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";
    private const string TicketPrintSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_dash";

    private bool _isProvoked;
    private bool _fareCollected;
    private bool _performedInitialStampSurcharge;
    private MoveState? _stampSurchargeState;

    public bool IsProvoked => _isProvoked;

    public bool FareCollected => _fareCollected;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 84, 76);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 92, 84);

    public int PeacefulBlockAmount => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 8, 6);

    public int SurchargeStrengthAmount => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 2, 1);

    public int SurchargeAllyBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 11, 8);

    public int PrintAttackDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 9, 7);

    public int AlarmBellBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 10, 8);

    public int AlarmBellVulnerable => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 1, 1);

    public override float HpBarSizeReduction => 76f;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    protected override string AttackSfx => MalletHitSfx;

    protected override string CastSfx => TicketPrintSfx;

    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_hurt";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/fabricator/fabricator_die";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsFareInspectionPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<VulnerablePower>().ResolvedBigIconPath,
        ModelDb.Card<ThingsScrapTicket>().PortraitPath,
    ]);

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _isProvoked = false;
        _fareCollected = false;
        _performedInitialStampSurcharge = false;
        _stampSurchargeState = null;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (Creature != null && Creature.IsAlive && !Creature.HasPower<ThingsFareInspectionPower>())
        {
            await PowerCmd.Apply<ThingsFareInspectionPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                ThingsTicketInspector.PeacefulInspectionTurns,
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
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUp);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtHostile, () => IsProvoked);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtCalm, () => !IsProvoked);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);
        animator.AddAnyState("Summon", summon);
        return animator;
    }

    /// <summary>
    /// Called immediately by <see cref="ThingsFareInspectionPower"/> when a player attacks EITHER
    /// the Inspector or the Seller during Turns 1–2. Switches Seller into crimson hostile mode and
    /// immediately snaps its intent to <c>STAMP_SURCHARGE_MOVE</c>.
    /// </summary>
    public async Task OnProvokedAsync()
    {
        if (_isProvoked || Creature == null || Creature.IsDead || Creature.CurrentHp <= 0)
            return;

        if (CombatState == null || CombatManager.Instance.IsOverOrEnding)
            return;

        _isProvoked = true;
        SfxCmd.Play(AlarmBellSfx);
        await CreatureCmd.TriggerAnim(Creature, AlertTrigger, 0.0f);

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (_stampSurchargeState != null && NextMove?.Id != StampSurchargeMoveId &&
            !ThingsSurrender.TryDeferBehindTransientOverride(this, _stampSurchargeState))
        {
            if (NextMove != null && IsPerformingMove)
            {
                NextMove.FollowUpState = _stampSurchargeState;
            }
            else
            {
                SetMoveImmediate(_stampSurchargeState, forceTransition: true);
            }
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var prepareReceipt = new MoveState(
            PrepareReceiptMoveId,
            PrepareReceiptMove,
            new DefendIntent(),
            new UnknownIntent());

        var issueReceiptEscape = new MoveState(
            IssueReceiptEscapeMoveId,
            IssueReceiptEscapeMove,
            new EscapeIntent());

        // Leave MustPerformOnceBeforeTransitioning false so native overrides (ThingsSurrender, Stun)
        // can interrupt STAMP_SURCHARGE_MOVE both on provocation and on its repeating 3-turn cycle;
        // postStampSurchargeBranch prevents RollMove from skipping the first provoked turn if triggered
        // after Seller acted (e.g. enemy-turn retaliation / BeforeSideTurnStart).
        var stampSurcharge = new MoveState(
            StampSurchargeMoveId,
            StampSurchargeMove,
            new BuffIntent(),
            new DefendIntent());

        var printScrapTickets = new MoveState(
            PrintScrapTicketsMoveId,
            PrintScrapTicketsMove,
            new SingleAttackIntent(PrintAttackDamage),
            new StatusIntent(PrintedScrapTickets));

        var ringAlarmBell = new MoveState(
            RingAlarmBellMoveId,
            RingAlarmBellMove,
            new DefendIntent(),
            new DebuffIntent());

        var postStampSurchargeBranch = new ConditionalBranchState("POST_STAMP_SURCHARGE_BRANCH");
        postStampSurchargeBranch.AddState(stampSurcharge, () => !_performedInitialStampSurcharge);
        postStampSurchargeBranch.AddState(printScrapTickets, () => _performedInitialStampSurcharge);

        _performedInitialStampSurcharge = false;
        _stampSurchargeState = stampSurcharge;

        // Peaceful duo window (Turns 1 -> 2): Bell Shield -> Issue Receipt & Escape
        prepareReceipt.FollowUpState = issueReceiptEscape;
        issueReceiptEscape.FollowUpState = issueReceiptEscape;

        // Hostile support cycle: Buff/Shield -> Attack + Print 2 Scrap Tickets -> Team Block + Vulnerable -> repeat
        stampSurcharge.FollowUpState = postStampSurchargeBranch;
        printScrapTickets.FollowUpState = ringAlarmBell;
        ringAlarmBell.FollowUpState = stampSurcharge;

        return new MonsterMoveStateMachine(
            [prepareReceipt, issueReceiptEscape, stampSurcharge, printScrapTickets, ringAlarmBell, postStampSurchargeBranch],
            prepareReceipt);
    }

    private async Task PrepareReceiptMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead || CombatState == null)
            return;

        SfxCmd.Play(BellChimeSfx);
        await CreatureCmd.TriggerAnim(Creature, ScanTrigger, 0.0f);
        await WaitForCombatBeatAsync(0.42f);

        foreach (Creature ally in CombatState.Enemies.Where(e => e.IsAlive).ToList())
        {
            await CreatureCmd.GainBlock(ally, PeacefulBlockAmount, ValueProp.Move, null);
        }

        ThingsFareInspectionPower? inspection = Creature.GetPower<ThingsFareInspectionPower>();
        if (inspection != null && inspection.Amount > 1)
        {
            await PowerCmd.Decrement(inspection);
        }

        await WaitForCombatBeatAsync(0.30f);
    }

    private async Task IssueReceiptEscapeMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead || CombatState == null)
            return;

        // Inspector acts first and deducts the single 150G fare; Seller only collects as fallback
        // if no Inspector already collected it this combat (never double-charges 300G!).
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
                int fare = Mathf.Min(ThingsTicketInspector.FareGoldCost, player.Gold);
                if (fare > 0)
                {
                    await PlayerCmd.LoseGold(fare, player);
                }
            }
        }
        else
        {
            SfxCmd.Play(BellChimeSfx);
        }

        await CreatureCmd.TriggerAnim(Creature, FleeTrigger, 0.0f);
        await WaitForCombatBeatAsync(1.10f);
        await CreatureCmd.Escape(Creature);
    }

    private async Task StampSurchargeMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead || CombatState == null)
            return;

        _performedInitialStampSurcharge = true;
        SfxCmd.Play(AlarmBellSfx);
        await CreatureCmd.TriggerAnim(Creature, CreatureAnimator.powerUpTrigger, 0.0f);
        await WaitForCombatBeatAsync(0.45f);

        List<Creature> livingAllies = CombatState.Enemies.Where(e => e.IsAlive).ToList();
        Creature? livingInspector = livingAllies.FirstOrDefault(e => e.Monster is ThingsTicketInspector);
        bool soloLastStand = livingInspector == null;

        int strengthGain = soloLastStand ? SurchargeStrengthAmount + 1 : SurchargeStrengthAmount;
        foreach (Creature ally in livingAllies)
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                ally,
                strengthGain,
                Creature,
                null);
        }

        Creature blockTarget = livingInspector ?? Creature;
        await CreatureCmd.GainBlock(blockTarget, SurchargeAllyBlock, ValueProp.Move, null);
        await WaitForCombatBeatAsync(0.25f);
    }

    private async Task PrintScrapTicketsMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await DamageCmd.Attack(PrintAttackDamage)
            .FromMonster(this)
            .WithAttackerAnim(CreatureAnimator.castTrigger, 0.58f)
            .WithAttackerFx(null, TicketPrintSfx)
            .WithHitFx("vfx/vfx_attack_blunt", MalletHitSfx)
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            IReadOnlyList<Creature> living = targets.Where(t => t.IsAlive).ToList();
            if (living.Count > 0)
            {
                await CardPileCmd.AddToCombatAndPreview<ThingsScrapTicket>(
                    living,
                    PileType.Discard,
                    PrintedScrapTickets,
                    null);
            }
        }

        await WaitForCombatBeatAsync(0.22f);
    }

    private async Task RingAlarmBellMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead || CombatState == null)
            return;

        SfxCmd.Play(AlarmBellSfx);
        await CreatureCmd.TriggerAnim(Creature, CreatureAnimator.powerUpTrigger, 0.0f);
        await WaitForCombatBeatAsync(0.45f);

        foreach (Creature ally in CombatState.Enemies.Where(e => e.IsAlive).ToList())
        {
            await CreatureCmd.GainBlock(ally, AlarmBellBlock, ValueProp.Move, null);
        }

        IReadOnlyList<Creature> livingPlayers = targets.Where(t => t.IsAlive).ToList();
        if (livingPlayers.Count > 0)
        {
            await PowerCmd.Apply<VulnerablePower>(
                new ThrowingPlayerChoiceContext(),
                livingPlayers,
                AlarmBellVulnerable,
                Creature,
                null);
        }

        await WaitForCombatBeatAsync(0.25f);
    }
}
