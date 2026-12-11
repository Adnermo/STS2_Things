using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Cards;

public sealed class ThingsSurrender : ThingsCardModel
{
    public const string SurrenderMoveId = "DEBUFF_WEAK";

    public ThingsSurrender() : base(1, CardType.Skill, CardRarity.Ancient, TargetType.AnyEnemy)
    {
    }

    public static bool IsTransientOverrideMove(MoveState? move)
        => move != null && (move.StateId == MonsterModel.stunnedMoveId || move.StateId == SurrenderMoveId);

    public static bool HasPendingSurrender(MonsterModel? monster)
        => monster?.NextMove is { StateId: SurrenderMoveId, CanTransitionAway: false };

    public static bool HasPendingTransientOverride(MonsterModel? monster)
        => monster?.NextMove is { CanTransitionAway: false } move && IsTransientOverrideMove(move);

    public static string? ResolveEffectiveMoveId(MonsterModel? monster)
    {
        MoveState? move = monster?.NextMove;
        if (move == null)
            return null;

        return IsTransientOverrideMove(move)
            ? move.FollowUpState?.Id ?? move.FollowUpStateId
            : move.StateId;
    }

    public static bool TryDeferBehindTransientOverride(MonsterModel? monster, MonsterState? followUp)
    {
        if (monster?.NextMove is not { CanTransitionAway: false } move || !IsTransientOverrideMove(move))
            return false;

        if (followUp != null)
            move.FollowUpState = followUp;

        return true;
    }

    public static bool CanOverrideMove(MoveState? move)
    {
        if (move == null || !move.CanTransitionAway || move.Intents.Count == 0)
            return false;

        for (int i = 0; i < move.Intents.Count; i++)
        {
            if (move.Intents[i] is not (HiddenIntent or StunIntent))
                return true;
        }

        return false;
    }

    public static bool ShouldAllowOverrideTransition(MonsterModel? monster, MoveState? incoming)
    {
        if (monster == null || incoming == null || !HasPendingSurrender(monster))
            return false;

        if (incoming.StateId == MonsterModel.stunnedMoveId)
            return true;

        if (monster.Creature.IsDead)
            return true;

        return incoming.StateId is "REVIVE_MOVE" or "DEAD_MOVE" or "REATTACH_MOVE" or "RESPAWN_MOVE";
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        new[] { CardKeyword.Exhaust };

    protected override List<DynamicVar> CanonicalVars =>
    [
        new HealVar(3),
        new PowerVar<WeakPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        await CreatureCmd.Heal(Owner.Creature, DynamicVars.Heal.BaseValue); //回血

        var target = cardPlay.Target;
        var monster = target?.Monster;
        if (target == null || target.IsDead || monster == null) return;
        if (!CanOverrideMove(monster.NextMove)) return;
        var moveStateMachine = monster.MoveStateMachine;
        if (moveStateMachine == null) return;
        var originalStateId = ResolveOriginalStateId(monster, moveStateMachine);
        if (string.IsNullOrEmpty(originalStateId)) return;
        var weakAmount = DynamicVars.Weak.BaseValue;
        var applyWeak = new MoveState(
            SurrenderMoveId,
            async targets =>
            {
                if (target.IsDead || !target.IsAlive) return;
                foreach (var t in targets)
                {
                    if (!t.IsDead)
                    {
                        await PowerCmd.Apply<WeakPower>(
                            new ThrowingPlayerChoiceContext(),
                            t,
                            weakAmount,
                            target,
                            null);
                    }
                }
            },
            new DebuffIntent()
        )
        {
            FollowUpStateId = originalStateId,
            MustPerformOnceBeforeTransitioning = true
        };
        monster.SetMoveImmediate(applyWeak, forceTransition: false);
    }

    private static string? ResolveOriginalStateId(MonsterModel monster, MonsterMoveStateMachine moveStateMachine)
    {
        if (monster is ThingsHumanFaceTowerFace &&
            moveStateMachine.States.ContainsKey(ThingsHumanFaceTowerFace.MoveRouterId))
        {
            return ThingsHumanFaceTowerFace.MoveRouterId;
        }

        if (monster is ThingsVakuuRemnant &&
            moveStateMachine.States.ContainsKey(ThingsVakuuRemnant.WaitingMoveId))
        {
            return ThingsVakuuRemnant.WaitingMoveId;
        }

        if (monster.NextMove is { } liveMove)
        {
            if (liveMove.FollowUpState is ConditionalBranchState guardBranch &&
                IsSelfReevaluatingGuardBranch(monster.GetType().Name, liveMove.StateId, guardBranch.Id) &&
                moveStateMachine.States.ContainsKey(guardBranch.Id))
            {
                return guardBranch.Id;
            }

            if (!string.IsNullOrEmpty(liveMove.StateId) && moveStateMachine.States.ContainsKey(liveMove.StateId))
                return liveMove.StateId;

            if (liveMove.FollowUpState is { } follow &&
                !string.IsNullOrEmpty(follow.Id) &&
                moveStateMachine.States.ContainsKey(follow.Id))
                return follow.Id;

            if (!string.IsNullOrEmpty(liveMove.FollowUpStateId) &&
                moveStateMachine.States.ContainsKey(liveMove.FollowUpStateId))
                return liveMove.FollowUpStateId;
        }

        IReadOnlyList<MonsterState> stateLog = moveStateMachine.StateLog;
        for (int i = stateLog.Count - 1; i >= 0; i--)
        {
            string loggedId = stateLog[i].Id;
            if (!string.IsNullOrEmpty(loggedId) && moveStateMachine.States.ContainsKey(loggedId))
                return loggedId;
        }

        return null;
    }

    private static bool IsSelfReevaluatingGuardBranch(string monsterTypeName, string moveId, string branchId)
        => (monsterTypeName, moveId, branchId) is
            ("LagavulinMatriarch", "SLEEP_MOVE", "SLEEP_BRANCH") or
            ("SlumberingBeetle", "SNORE_MOVE", "SNORE_NEXT") or
            ("Queen", "BURN_BRIGHT_FOR_ME_MOVE", "BURN_BRIGHT_FOR_ME_BRANCH") or
            ("LivingShield", "SHIELD_SLAM_MOVE", "SHIELD_SLAM_BRANCH");

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
