using System;
using System.Collections.Generic;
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
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Cards;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Monsters;

public sealed class ThingsRadioJellyfish : ThingsSpineMonster
{
    public const int BasePlaybackDamage = 8;
    public const int AscensionPlaybackDamage = 10;
    public const int BaseTuneBlock = 10;
    public const int AscensionTuneBlock = 14;
    public const int InitialCardLimit = 2;
    public const int TuneCardLimitGain = 1;
    public const int SoloDamagePerAttack = 4;
    public const int BaseSoloBlockPerSkill = 4;

    public const string ReplayMoveId = "REPLAY_MOVE";
    public const string ReplayDefendMoveId = "REPLAY_DEFEND_MOVE";
    public const string ReplaySecondMoveId = "REPLAY_SECOND_MOVE";
    public const string ReplaySecondDefendMoveId = "REPLAY_SECOND_DEFEND_MOVE";
    public const string TuneMoveId = "TUNE_MOVE";
    public const string TuneAttackMoveId = "TUNE_ATTACK_MOVE";

    private MoveState? _replay;
    private MoveState? _replayDefend;
    private MoveState? _replaySecond;
    private MoveState? _replaySecondDefend;
    private MoveState? _tune;
    private MoveState? _tuneAttack;
    private ConditionalBranchState[]? _selectors;

    public RadioTurnCounts? ActiveCounts { get; private set; }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _replay = null;
        _replayDefend = null;
        _replaySecond = null;
        _replaySecondDefend = null;
        _tune = null;
        _tuneAttack = null;
        _selectors = null;
        ActiveCounts = null;
    }

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 152, 136);
    public override int MaxInitialHp => MinInitialHp;
    public override float HpBarSizeReduction => 35f;

    public int CurrentCardLimit => TryGetCreature()?.GetPower<ThingsRadioReceptionPower>()?.CardLimit ?? InitialCardLimit;

    // Fixed base Playback damage (8 A0 / 10 A9+, preserving concurrent Depths nerf) and Tune Block (10 A0 / 14 A8+);
    // Reception stacks scale the per-player per-turn card counting limit instead of adding flat damage/block.
    public int PlaybackBaseDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, AscensionPlaybackDamage, BasePlaybackDamage);
    public int TuneBaseBlock => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, AscensionTuneBlock, BaseTuneBlock);
    public int SoloBlockPerSkill => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 5, BaseSoloBlockPerSkill);

    public RadioTurnCounts CurrentCounts =>
        ActiveCounts ?? TryGetCreature()?.GetPower<ThingsRadioReceptionPower>()?.GetTurnCounts() ?? new RadioTurnCounts(0, 0, 0, 1);

    public int CurrentAttackBonus => CurrentCounts.ComputeAttackBonus(SoloDamagePerAttack);
    public int CurrentSkillBlockBonus => CurrentCounts.ComputeSkillBlockBonus(SoloBlockPerSkill);
    public int CurrentPlaybackDamage => PlaybackBaseDamage + CurrentAttackBonus;
    public int CurrentPlaybackBlock => CurrentSkillBlockBonus;
    public int CurrentTuneAttackDamage => CurrentAttackBonus;
    public int CurrentTuneBlock => TuneBaseBlock + CurrentSkillBlockBonus;

    public bool IsTuningTurn => NextMove.StateId is TuneMoveId or TuneAttackMoveId ||
        (ThingsSurrender.IsTransientOverrideMove(NextMove) &&
         ThingsSurrender.ResolveEffectiveMoveId(this) is TuneMoveId or TuneAttackMoveId or "CHOOSE_TUNE");

    // Safe read-only expression helpers for intentgraph2 live display.
    internal int IgPlaybackBaseDamage => PlaybackBaseDamage;
    internal int IgLivePlaybackDamage => CurrentPlaybackDamage;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Slime;
    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/soul_fysh/soul_fysh_wave";
    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/soul_fysh/soul_fysh_intangible";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/obscura/obscura_die";
    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat([
        ModelDb.Power<ThingsRadioReceptionPower>().ResolvedBigIconPath,
        "res://images/vfx/radio_channel_0.png",
        "res://images/vfx/radio_channel_1.png",
    ]);

    public override async Task BeforeCombatStart()
    {
        await PowerCmd.Apply<ThingsRadioReceptionStatePower>(new ThrowingPlayerChoiceContext(), Creature, 1, Creature, null);
        await PowerCmd.Apply<ThingsRadioReceptionPower>(new ThrowingPlayerChoiceContext(), Creature, InitialCardLimit, Creature, null);
    }

    protected override void AddExtraAnimationStates(CreatureAnimator animator, AnimState idle)
    {
        for (int first = 0; first < 4; first++)
            for (int second = 0; second < 4; second++)
                animator.AddAnyState($"Replay{first}{second}",
                    new AnimState($"playback_{first}_{second}") { NextState = idle });
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        // Encode all three phases in native state IDs so the cycle stays in multiplayer combat state.
        var chooseReplay1 = new ConditionalBranchState("CHOOSE_REPLAY");
        var chooseReplay2 = new ConditionalBranchState("CHOOSE_SECOND_REPLAY");
        var chooseTune = new ConditionalBranchState("CHOOSE_TUNE");

        var replay = new MoveState(ReplayMoveId, Playback, new SingleAttackIntent(() => CurrentPlaybackDamage))
        {
            FollowUpState = chooseReplay2,
        };
        var replayDefend = new MoveState(ReplayDefendMoveId, Playback, new SingleAttackIntent(() => CurrentPlaybackDamage), new DefendIntent())
        {
            FollowUpState = chooseReplay2,
        };
        var replaySecond = new MoveState(ReplaySecondMoveId, Playback, new SingleAttackIntent(() => CurrentPlaybackDamage))
        {
            FollowUpState = chooseTune,
        };
        var replaySecondDefend = new MoveState(ReplaySecondDefendMoveId, Playback, new SingleAttackIntent(() => CurrentPlaybackDamage), new DefendIntent())
        {
            FollowUpState = chooseTune,
        };
        var tune = new MoveState(TuneMoveId, Tune, new BuffIntent(), new DefendIntent())
        {
            FollowUpState = chooseReplay1,
        };
        var tuneAttack = new MoveState(TuneAttackMoveId, Tune, new SingleAttackIntent(() => CurrentTuneAttackDamage), new BuffIntent(), new DefendIntent())
        {
            FollowUpState = chooseReplay1,
        };

        chooseReplay1.AddState(replayDefend, () => CurrentSkillBlockBonus > 0);
        chooseReplay1.AddState(replay, () => true);

        chooseReplay2.AddState(replaySecondDefend, () => CurrentSkillBlockBonus > 0);
        chooseReplay2.AddState(replaySecond, () => true);

        chooseTune.AddState(tuneAttack, () => CurrentAttackBonus > 0);
        chooseTune.AddState(tune, () => true);

        _replay = replay;
        _replayDefend = replayDefend;
        _replaySecond = replaySecond;
        _replaySecondDefend = replaySecondDefend;
        _tune = tune;
        _tuneAttack = tuneAttack;
        _selectors = [chooseReplay1, chooseReplay2, chooseTune];
        ActiveCounts = null;

        return new MonsterMoveStateMachine(
            [replay, replayDefend, replaySecond, replaySecondDefend, tune, tuneAttack, chooseReplay1, chooseReplay2, chooseTune],
            replay);
    }

    private static int CyclePhase(string? stateId) => stateId switch
    {
        "CHOOSE_REPLAY" or "UNSET_MOVE" or ReplayMoveId or ReplayDefendMoveId => 0,
        "CHOOSE_SECOND_REPLAY" or ReplaySecondMoveId or ReplaySecondDefendMoveId => 1,
        "CHOOSE_TUNE" or TuneMoveId or TuneAttackMoveId => 2,
        _ => -1,
    };

    public void RefreshMoveState(RadioTurnCounts counts, bool refreshIntents = false)
    {
        if (_selectors == null || MoveStateMachine == null || !Creature.IsAlive || IsPerformingMove)
            return;

        if (ThingsSurrender.IsTransientOverrideMove(NextMove))
        {
            int resumePhase = CyclePhase(ThingsSurrender.ResolveEffectiveMoveId(this));
            if (resumePhase >= 0)
                NextMove.FollowUpState = _selectors[resumePhase];
            return;
        }

        int phase = CyclePhase(NextMove.StateId);
        if (phase < 0)
            return;

        bool hasBlockBonus = counts.ComputeSkillBlockBonus(SoloBlockPerSkill) > 0;
        bool hasAttackBonus = counts.ComputeAttackBonus(SoloDamagePerAttack) > 0;
        MoveState? desired = phase switch
        {
            0 => hasBlockBonus ? _replayDefend : _replay,
            1 => hasBlockBonus ? _replaySecondDefend : _replaySecond,
            2 => hasAttackBonus ? _tuneAttack : _tune,
            _ => null,
        };
        if (desired == null)
            return;

        if (!ReferenceEquals(NextMove, desired))
            SetMoveImmediate(desired);
        else if (refreshIntents)
            Sts2VersionSeam.RefreshMonsterIntentsUi(Creature);
    }

    private async Task Tune(IReadOnlyList<Creature> targets)
    {
        RadioTurnCounts snapshot = Creature.GetPower<ThingsRadioReceptionPower>()?.GetTurnCounts() ?? new RadioTurnCounts(0, 0, 0, 1);
        ActiveCounts = snapshot;
        int bonusDamage = snapshot.ComputeAttackBonus(SoloDamagePerAttack);
        int totalBlock = TuneBaseBlock + snapshot.ComputeSkillBlockBonus(SoloBlockPerSkill);
        try
        {
            Creature.GetPower<ThingsRadioReceptionPower>()?.ShowReplay();
            await CreatureCmd.TriggerAnim(Creature, CreatureAnimator.powerUpTrigger, 0);
            await WaitForPose("power_up", .50f, .50f);
            if (!CanContinue) return;
            if (bonusDamage > 0)
            {
                await Echo(bonusDamage, finale: false);
                if (!CanContinue) return;
            }
            SfxCmd.Play(CastSfx);
            NRadioWaveVfx.Shield(Creature);
            await CreatureCmd.GainBlock(Creature, totalBlock, ValueProp.Move, null);
            if (!CanContinue) return;
            await PowerCmd.Apply<ThingsRadioReceptionPower>(new ThrowingPlayerChoiceContext(), Creature, TuneCardLimitGain, Creature, null);
            await WaitForPose("power_up", 1.35f, .85f);
        }
        finally
        {
            ActiveCounts = null;
            Creature.GetPower<ThingsRadioReceptionPower>()?.ActionFinished();
        }
    }

    private async Task Playback(IReadOnlyList<Creature> targets)
    {
        RadioTurnCounts snapshot = Creature.GetPower<ThingsRadioReceptionPower>()?.GetTurnCounts() ?? new RadioTurnCounts(0, 0, 0, 1);
        ActiveCounts = snapshot;
        int firstMask = snapshot.AttackMask;
        int secondMask = snapshot.SkillMask;
        string animation = $"playback_{firstMask}_{secondMask}";
        int totalDamage = PlaybackBaseDamage + snapshot.ComputeAttackBonus(SoloDamagePerAttack);
        int bonusBlock = snapshot.ComputeSkillBlockBonus(SoloBlockPerSkill);
        try
        {
            Creature.GetPower<ThingsRadioReceptionPower>()?.ShowReplay();
            await CreatureCmd.TriggerAnim(Creature, $"Replay{firstMask}{secondMask}", 0);
            if (bonusBlock > 0)
            {
                await WaitForPose(animation, .50f, .50f);
                if (!CanContinue) return;
                SfxCmd.Play(CastSfx);
                NRadioWaveVfx.Shield(Creature);
                await CreatureCmd.GainBlock(Creature, bonusBlock, ValueProp.Move, null);
                if (!CanContinue) return;
                await WaitForPose(animation, 1.55f, 1.05f);
            }
            else
            {
                await WaitForPose(animation, 1.55f, 1.00f);
            }
            if (!CanContinue) return;
            await Echo(totalDamage, finale: snapshot.Attacks > 0);
            if (!CanContinue) return;
            await WaitForPose(animation, 2.3f, 0);
        }
        finally
        {
            ActiveCounts = null;
            Creature.GetPower<ThingsRadioReceptionPower>()?.ActionFinished();
        }
    }

    private bool CanContinue => Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding;

    private async Task Echo(int damage, bool finale)
    {
        NRadioWaveVfx.Attack(Creature, finale);
        await DamageCmd.Attack(damage).FromMonster(this).WithNoAttackerAnim()
            .WithAttackerFx(null, AttackSfx).WithHitFx("vfx/vfx_attack_blunt").Execute(null);
    }

    private Task WaitForPose(string animation, float moment, float fallback)
        => WaitForSpineMomentAsync(animation, moment, fallback);
}
