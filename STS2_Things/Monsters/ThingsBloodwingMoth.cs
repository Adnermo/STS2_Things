using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Audio;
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
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using STS2_Things.Compatibility;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Monsters;

/// <summary>
/// 血翼悬蛾 (Bloodwing Moth) — Act 1 Overgrowth regular-encounter inverted canopy predator.
/// Starts with innate <see cref="ThingsInvertedSuspendPower"/> (倒悬: halves the first damage
/// received each turn). Opens T1 with <c>SILK_BIND_MOVE</c> (+1 织茧), then draws from a
/// deterministic 3-move no-repeat bag (<c>BITE_MOVE</c>, <c>RAZOR_WING_MOVE</c>, <c>COCOON_MOVE</c>)
/// where every move appears once per bag and T2 can never roll <c>COCOON_MOVE</c>.
/// </summary>
public sealed class ThingsBloodwingMoth : ThingsSpineMonster
{
    public const string SilkBindMoveId = "SILK_BIND_MOVE";
    public const string BiteMoveId = "BITE_MOVE";
    public const string RazorWingMoveId = "RAZOR_WING_MOVE";
    public const string CocoonMoveId = "COCOON_MOVE";

    public const string AttackRazorTrigger = "AttackRazor";

    public const int BaseBiteDamage = 3;
    public const int AscensionBiteDamage = 4;
    public const int BiteHitCount = 3;
    public const int BaseRazorWingDamage = 8;
    public const int AscensionRazorWingDamage = 9;
    public const int RazorWingDebuffAmount = 1;
    public const int CocoonStrengthGain = 2;

    private const string RazorWingSfx = "event:/sfx/enemy/enemy_attacks/owl_magistrate/owl_magistrate_attack_dive";

    protected override string AssetSlug => "bloodwing_moth";

    public override bool CanChangeScale => false;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 48, 44);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 52, 48);

    public int BiteDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionBiteDamage, BaseBiteDamage);

    public int RazorWingDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionRazorWingDamage, BaseRazorWingDamage);

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Insect;

    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/thieving_hopper/thieving_hopper_attack_hover";

    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/workbug_silk/workbug_silk_spit";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/thieving_hopper/thieving_hopper_die";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsInvertedSuspendPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsCocoonWeavePower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<VulnerablePower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
    ]).Distinct();

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (Creature != null && Creature.IsAlive && !Creature.HasPower<ThingsInvertedSuspendPower>())
        {
            await PowerCmd.Apply<ThingsInvertedSuspendPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }
    }

    protected override void AddExtraAnimationStates(CreatureAnimator animator, AnimState idle)
    {
        var attackRazor = new AnimState("attack_razor") { NextState = idle };
        animator.AddAnyState(AttackRazorTrigger, attackRazor);
    }

    public override Task BeforeDeath(Creature creature)
    {
        if (creature == Creature)
        {
            (NCombatRoom.Instance?.GetCreatureNode(Creature)?.Visuals as NHangingCreatureVisuals)
                ?.NotifyDetachingForDeath();
        }

        return Task.CompletedTask;
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var silkBindMove = new MoveState(
            SilkBindMoveId,
            SilkBindMove,
            new BuffIntent());

        var biteMove = new MoveState(
            BiteMoveId,
            BiteMove,
            new MultiAttackIntent(BiteDamage, BiteHitCount));

        var razorWingMove = new MoveState(
            RazorWingMoveId,
            RazorWingMove,
            new SingleAttackIntent(RazorWingDamage),
            new DebuffIntent());

        var cocoonMove = new MoveState(
            CocoonMoveId,
            CocoonMove,
            new BuffIntent());

        var bagBranch = new NoRepeatBagBranchState();
        silkBindMove.FollowUpState = bagBranch;
        biteMove.FollowUpState = bagBranch;
        razorWingMove.FollowUpState = bagBranch;
        cocoonMove.FollowUpState = bagBranch;

        return new MonsterMoveStateMachine(
            [silkBindMove, biteMove, razorWingMove, cocoonMove, bagBranch],
            silkBindMove);
    }

    private async Task SilkBindMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        SfxCmd.Play(CastSfx);
        await CreatureCmd.TriggerAnim(Creature, CreatureAnimator.castTrigger, 0.50f);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<ThingsCocoonWeavePower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }
    }

    private async Task BiteMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await HangingAttackChoreography.ExecuteAttackAsync(
            this,
            targets,
            HangingAttackKind.MothHoverBite,
            CreatureAnimator.attackTrigger,
            AttackSfx,
            async () =>
            {
                if (Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
                    return;

                await DamageCmd.Attack(BiteDamage)
                    .WithHitCount(BiteHitCount)
                    .OnlyPlayAnimOnce()
                    .FromMonster(this)
                    .WithNoAttackerAnim()
                    .WithHitFx("vfx/vfx_bite")
                    .Execute(null);
            },
            branchRecoilStrength: 1.0f);
    }

    private async Task RazorWingMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await HangingAttackChoreography.ExecuteAttackAsync(
            this,
            targets,
            HangingAttackKind.MothRazorSwoop,
            AttackRazorTrigger,
            RazorWingSfx,
            async () =>
            {
                if (Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
                    return;

                await DamageCmd.Attack(RazorWingDamage)
                    .FromMonster(this)
                    .WithNoAttackerAnim()
                    .WithHitFx("vfx/vfx_attack_slash")
                    .Execute(null);

                if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                {
                    await PowerCmd.Apply<VulnerablePower>(
                        new ThrowingPlayerChoiceContext(),
                        targets,
                        RazorWingDebuffAmount,
                        Creature,
                        null);
                }

                if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                {
                    await PowerCmd.Apply<WeakPower>(
                        new ThrowingPlayerChoiceContext(),
                        targets,
                        RazorWingDebuffAmount,
                        Creature,
                        null);
                }
            },
            branchRecoilStrength: 1.15f);
    }

    private async Task CocoonMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        SfxCmd.Play(CastSfx);
        await CreatureCmd.TriggerAnim(Creature, CreatureAnimator.castTrigger, 0.50f);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<ThingsCocoonWeavePower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                CocoonStrengthGain,
                Creature,
                null);
        }
    }

    /// <summary>
    /// Deterministic 3-move no-repeat bag branch backed by <see cref="MonsterMoveStateMachine"/>'s
    /// <see cref="Rng"/> (<c>RunRng.MonsterAi</c>). Uses each of <c>BITE_MOVE</c>,
    /// <c>RAZOR_WING_MOVE</c>, and <c>COCOON_MOVE</c> exactly once per bag before refilling,
    /// prevents T2 from rolling <c>COCOON_MOVE</c> right after T1 <c>SILK_BIND_MOVE</c>, and
    /// avoids repeating the last move across bag refill boundaries.
    /// </summary>
    private sealed class NoRepeatBagBranchState : MonsterState
    {
        private readonly List<string> _remainingBag = new(3);
        private bool _isFirstBagDraw = true;
        private string? _lastMoveId;

        public override string Id => "BAG_BRANCH";

        public override bool ShouldAppearInLogs => false;

        public bool IsEntered { get; private set; }

        public override void OnEnterState() => IsEntered = true;

        public override void OnExitState() => IsEntered = false;

        private bool IsCommittedRoll(Creature? owner, Rng? rng)
        {
            if (!IsEntered || owner?.Monster is not { IsMutable: true } monster)
                return false;

            if (ExternalCombatSimulationGuard.IsActive(owner))
                return false;

            if (monster.RunRng?.MonsterAi is { } liveMonsterAi && !ReferenceEquals(rng, liveMonsterAi))
                return false;

            return true;
        }

        public override string GetNextState(Creature owner, Rng rng)
        {
            if (!IsCommittedRoll(owner, rng))
            {
                var peekBag = new List<string>(_remainingBag);
                if (peekBag.Count == 0)
                {
                    peekBag.Add(BiteMoveId);
                    peekBag.Add(RazorWingMoveId);
                    peekBag.Add(CocoonMoveId);
                }

                List<string> peekEligible = peekBag;
                if (_isFirstBagDraw)
                {
                    peekEligible = peekBag.Where(id => id != CocoonMoveId).ToList();
                }
                else if (peekBag.Count == 3 && _lastMoveId != null)
                {
                    peekEligible = peekBag.Where(id => id != _lastMoveId).ToList();
                }

                Rng? peekRng = rng != null ? new Rng(rng.ToSerializable()) : null;
                int peekIndex = peekRng != null ? peekRng.NextInt(peekEligible.Count) : 0;
                return peekEligible[peekIndex];
            }

            if (_remainingBag.Count == 0)
            {
                _remainingBag.Add(BiteMoveId);
                _remainingBag.Add(RazorWingMoveId);
                _remainingBag.Add(CocoonMoveId);
            }

            List<string> eligible = _remainingBag;
            if (_isFirstBagDraw)
            {
                eligible = _remainingBag.Where(id => id != CocoonMoveId).ToList();
            }
            else if (_remainingBag.Count == 3 && _lastMoveId != null)
            {
                eligible = _remainingBag.Where(id => id != _lastMoveId).ToList();
            }

            string chosen = eligible[rng.NextInt(eligible.Count)];
            _remainingBag.Remove(chosen);
            _isFirstBagDraw = false;
            _lastMoveId = chosen;
            return chosen;
        }

        public override void RegisterStates(Dictionary<string, MonsterState> monsterStates)
        {
            monsterStates.Add(Id, this);
        }
    }
}
