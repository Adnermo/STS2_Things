using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Cards;
using STS2_Things.Platform;
using STS2_Things.Powers;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

public sealed class ThingsSanguineLeech : ThingsSpineMonster
{
    public const float BiteContact = .46f;
    public const float ParasiteRelease = .62f;
    public const float CurlContact = .38f;
    public static int CurlBlock => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 8, 6);
    public const int MaxExtendedParasiteFeedsPerRound = 4;
    public const string ReinfestMoveId = "REINFEST_MOVE";
    private int _openingPhase;
    private MoveState[]? _cycle;
    private MoveState? _reinfest;
    private ConditionalBranchState? _reinfestGate;
    private MonsterState? _resumeState;
    private bool _reinfestPending;
    private bool _reinfestFollowUpPending;
    private int _lastPerformedReinfestLogCount = -1;
    private int _parasiteFeedRound = -1;
    private int _parasiteEndTurnTriggersThisRound;
    private HashSet<ulong> _openingParasitePlayers = [];
    public int OpeningPhase => _openingPhase;
    public void SuppressOpeningParasites(IEnumerable<Player> players)
    {
        AssertMutable();
        foreach (var player in players) _openingParasitePlayers.Add(player.NetId);
    }
    public void SetOpeningPhase(int phase) { AssertMutable(); _openingPhase = Math.Clamp(phase, 0, 3); }

    internal bool TryConsumeParasiteFeedThisRound(int roundNumber)
    {
        AssertMutable();
        if (_parasiteFeedRound != roundNumber)
        {
            _parasiteFeedRound = roundNumber;
            _parasiteEndTurnTriggersThisRound = 0;
        }

        if (_parasiteEndTurnTriggersThisRound >= MaxExtendedParasiteFeedsPerRound)
            return false;

        _parasiteEndTurnTriggersThisRound++;
        return true;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _openingPhase = 0;
        _cycle = null;
        _reinfest = null;
        _reinfestGate = null;
        _resumeState = null;
        _reinfestPending = false;
        _reinfestFollowUpPending = false;
        _lastPerformedReinfestLogCount = -1;
        _parasiteFeedRound = -1;
        _parasiteEndTurnTriggersThisRound = 0;
        _openingParasitePlayers.Clear();
    }
    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 38, 34);
    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 42, 38);
    public override float HpBarSizeReduction => 130f;
    private int BiteDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 12, 10);
    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/gravetide_slug/gravetide_slug_attack_light";
    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/gravetide_slug/gravetide_slug_devour";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/gravetide_slug/gravetide_slug_die";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Magic;
    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat([
        ModelDb.Card<ThingsLeechParasite>().PortraitPath,
        ModelDb.Power<ThingsLeechTaintPower>().ResolvedBigIconPath]);

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _openingParasitePlayers = [.. _openingParasitePlayers];
    }

    public override async Task BeforeCombatStart()
    {
        if (!Creature.IsAlive) return;
        await PowerCmd.Apply<ThingsLeechInfestationPower>(new ThrowingPlayerChoiceContext(), Creature, 1, Creature, null);
    }

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (!Creature.IsAlive || !player.Creature.IsAlive || player.PlayerCombatState?.TurnNumber != 1 ||
            !ReferenceEquals(combatState, CombatState) || !_openingParasitePlayers.Add(player.NetId)) return;
        // Toolbox uses the same native hook and generation command. Hand ownership,
        // visual holders, notifications, overflow and indices stay in one lifecycle.
        var card = combatState.CreateCard<ThingsLeechParasite>(player);
        card.BindOwnerLeech(Creature);
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
    }

    private bool IsAwaitingUnperformedReinfest
        => _reinfest != null
            && ReferenceEquals(NextMove, _reinfest)
            && MoveStateMachine is { } stateMachine
            && stateMachine.StateLog.Count != _lastPerformedReinfestLogCount;

    private bool ShouldTransitionToReinfest()
        => IsAwaitingUnperformedReinfest ? _reinfestFollowUpPending : _reinfestPending;

    private MonsterState? NextCycleState(MonsterState? state)
    {
        if (_cycle == null || _cycle.Length == 0) return null;
        for (int i = 0; i < _cycle.Length; i++)
        {
            if (ReferenceEquals(state, _cycle[i]))
                return _cycle[(i + 1) % _cycle.Length];
        }
        return _cycle[(_openingPhase + 1) % _cycle.Length];
    }

    // Phase-preserving preview: while REINFEST_MOVE is advertised but not yet performed,
    // it consumes _resumeState's cycle slot so the following turn resumes the next beat.
    private MonsterState? EffectiveResumeState
        => IsAwaitingUnperformedReinfest ? NextCycleState(_resumeState) : _resumeState;

    public void RequestReinfestation()
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
        // Keep the already advertised action. Consume the request only when
        // executing REINFEST_MOVE, and defer clearances arriving while REINFEST_MOVE
        // is already advertised to the following turn.
        if (IsAwaitingUnperformedReinfest)
            _reinfestFollowUpPending = true;
        else
            _reinfestPending = true;
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy && participants.Contains(Creature)) PrepareReinfestation();
        return Task.CompletedTask;
    }

    private void UpdateResumeStateFromCurrentCycleMove()
    {
        if (_cycle == null || NextMove == null) return;
        for (int i = 0; i < _cycle.Length; i++)
        {
            if (ReferenceEquals(NextMove, _cycle[i]))
            {
                _resumeState = _cycle[(i + 1) % _cycle.Length];
                return;
            }
        }
    }

    private void PrepareReinfestation()
    {
        if (!Creature.IsAlive || IsPerformingMove || NextMove == null ||
            NextMove.Id == "UNSET_MOVE" || !NextMove.CanTransitionAway ||
            CombatManager.Instance.IsOverOrEnding) return;

        if (!SpawnedThisTurn)
            UpdateResumeStateFromCurrentCycleMove();

        if (!_reinfestPending || _reinfest == null || _reinfestGate == null) return;
        if (MoveStateMachine is not { } stateMachine || stateMachine.States.ContainsKey(NextMove.Id)) return;

        // Transient overrides (e.g., native Stun or ThingsSurrender's DEBUFF_WEAK) are not registered
        // in MoveStateMachine.States and bypass our cycle branches via FollowUpStateId. Once the override
        // has executed (CanTransitionAway == true), preserve its resume target and route its follow-up
        // through _reinfestGate so the next RollMove naturally enters REINFEST_MOVE.
        MonsterState? followUp = NextMove.FollowUpState
            ?? (!string.IsNullOrEmpty(NextMove.FollowUpStateId) && stateMachine.States.TryGetValue(NextMove.FollowUpStateId, out MonsterState? resolved)
                ? resolved
                : null);
        if (followUp is MoveState resumeMove && resumeMove != _reinfest)
            _resumeState = resumeMove;
        _reinfestFollowUpPending = false;
        NextMove.FollowUpState = _reinfestGate;
    }

    protected override void AddExtraAnimationStates(CreatureAnimator animator, AnimState idle)
    {
        animator.AddAnyState("Curl", new AnimState("curl") { NextState = idle });
        animator.AddAnyState("Feed", new AnimState("feed") { NextState = idle });
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        MoveState[] cycle = [
            new("SIP_MOVE", Sip, new SingleAttackIntent(BiteDamage)),
            new("INFEST_MOVE", Infest, new StatusIntent(1)),
            new("SIP_AGAIN_MOVE", Sip, new SingleAttackIntent(BiteDamage)),
            new("CURL_MOVE", Curl, new DefendIntent())];
        _cycle = cycle;
        _reinfestPending = false;
        _reinfestFollowUpPending = false;
        _lastPerformedReinfestLogCount = -1;
        _resumeState = cycle[(_openingPhase + 1) % cycle.Length];
        // Leave MustPerformOnceBeforeTransitioning false so native overrides (ThingsSurrender, Whistle/Stun)
        // can interrupt REINFEST_MOVE during the player turn and resume it cleanly next turn.
        _reinfest = new MoveState(ReinfestMoveId, Reinfest, new StatusIntent(1));
        _reinfestGate = new ConditionalBranchState("REINFEST_GATE");
        // Predicates MUST stay strictly read-only: client-local preview mods (e.g. intentgraph2,
        // RandomForeseer, AlphaDefectAdvisor) can call GetNextState() out-of-band on one peer in multiplayer.
        _reinfestGate.AddState(_reinfest, ShouldTransitionToReinfest);
        foreach (MoveState state in cycle)
        {
            MoveState captured = state;
            _reinfestGate.AddState(captured, () => ReferenceEquals(EffectiveResumeState, captured));
        }
        _reinfestGate.AddState(cycle[_openingPhase], () => true);
        _reinfest.FollowUpState = _reinfestGate;

        List<MonsterState> states = [.. cycle, _reinfest, _reinfestGate];
        for (int i = 0; i < cycle.Length; i++)
        {
            MoveState nextNormal = cycle[(i + 1) % cycle.Length];
            var branch = new ConditionalBranchState($"AFTER_{cycle[i].Id}");
            branch.AddState(_reinfest, ShouldTransitionToReinfest);
            branch.AddState(nextNormal, () => true);
            cycle[i].FollowUpState = branch;
            states.Add(branch);
        }
        return new MonsterMoveStateMachine(states, cycle[_openingPhase]);
    }

    private Task WaitForPose(string animation, float moment, float fallback)
        => WaitForSpineMomentAsync(animation, moment, fallback);

    private async Task Begin(string trigger, string animation, float contact)
    {
        await CreatureCmd.TriggerAnim(Creature, trigger, 0f);
        await WaitForPose(animation, contact, contact);
    }

    private async Task Sip(IReadOnlyList<Creature> targets)
    {
        UpdateResumeStateFromCurrentCycleMove();
        var attack = await DamageCmd.Attack(BiteDamage).FromMonster(this).WithNoAttackerAnim()
            .AfterAttackerAnim(() => Begin("Attack", "attack", BiteContact))
            .WithAttackerFx(null, AttackSfx).WithHitFx("vfx/vfx_bite").Execute(null);
        await WaitForPose("attack", 1.12f, 0);
        int stolen = attack.Results.SelectMany(hit => hit).Sum(hit => Math.Max(0, hit.UnblockedDamage - hit.OverkillDamage));
        if (Creature.IsAlive && Creature.CurrentHp < Creature.MaxHp && stolen > 0)
        {
            await Begin("Feed", "feed", .30f);
            await CreatureCmd.Heal(Creature, stolen);
            await WaitForPose("feed", .85f, 0);
        }
    }

    private async Task Reinfest(IReadOnlyList<Creature> targets)
    {
        _lastPerformedReinfestLogCount = MoveStateMachine?.StateLog.Count ?? -1;
        _reinfestPending = _reinfestFollowUpPending;
        _reinfestFollowUpPending = false;
        _resumeState = NextCycleState(_resumeState);
        await Infest(targets);
    }

    private async Task Infest(IReadOnlyList<Creature> targets)
    {
        UpdateResumeStateFromCurrentCycleMove();
        SfxCmd.Play(CastSfx);
        await Begin("Cast", "cast", ParasiteRelease);
        HashSet<ulong> deliveredPlayers = [];
        foreach (Creature target in targets.Where(c => c.IsAlive))
        {
            if (!CombatState.IsLiveCombat() || CombatManager.Instance.IsOverOrEnding) return;
            Player? player = target.Player ?? target.PetOwner;
            if (player == null || player.Creature.IsDead || !deliveredPlayers.Add(player.NetId)) continue;
            ICombatState? combatState = target.CombatState;
            if (combatState != null)
            {
                var card = combatState.CreateCard<ThingsLeechParasite>(player);
                card.BindOwnerLeech(Creature);
                await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, null);
            }
            if (LocalContext.IsMe(player))
                await Cmd.Wait(0.1f);
        }
        if (MultiplayerCompat.IsExtendedParty(CombatState))
        {
            _reinfestPending = false;
            _reinfestFollowUpPending = false;
            Creature.GetPower<ThingsLeechInfestationPower>()?.ResetExtendedExhaustTracking();
        }
        await WaitForPose("cast", 1.45f, 0);
    }

    private async Task Curl(IReadOnlyList<Creature> targets)
    {
        UpdateResumeStateFromCurrentCycleMove();
        await Begin("Curl", "curl", CurlContact);
        await CreatureCmd.GainBlock(Creature, CurlBlock, ValueProp.Move, null);
        await WaitForPose("curl", 1.1f, 0);
    }
}
