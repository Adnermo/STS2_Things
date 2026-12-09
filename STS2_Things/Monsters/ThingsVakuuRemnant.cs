using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Cards;
using STS2_Things.Platform;
using STS2_Things.Powers;

namespace STS2_Things.Monsters;

public enum VakuuHandStance
{
    None = 0,
    Claw = 1,
    Bastion = 2,
    Hex = 3,
}

/// <summary>
/// Act 3 Elite: 「我（瓦库之余孽）」 (Me (Remnant of Vakuu)) (Scheme 1A).
/// Two-phase player turn: each new combat round human players automatically pilot Monster Command cards
/// in Phase 1 to compose each Ghost Hand's live intent in real time, then exit into Phase 2 to play
/// their own real deck against the finalized intents. Extra Turns within the same combat round preserve
/// already-composed intents until the Enemy Turn executes them.
/// </summary>
public sealed class ThingsVakuuRemnant : ThingsSpineMonster
{
    public const string WaitingMoveId = "WAITING_MOVE";
    public const string ComposedMoveId = "COMPOSED_MOVE";
    public const string FumbleMoveId = "FUMBLE_MOVE";
    public const string FumbleTrigger = "Fumble";
    public const string PlanCardTrigger = "PlanCard";

    private const float AttackContactSeconds = 0.56f;
    private const float AttackDurationSeconds = 1.35f;
    private const float PowerUpContactSeconds = 0.56f;
    private const float PowerUpDurationSeconds = 1.35f;
    private const float CastContactSeconds = 0.60f;
    private const float CastDurationSeconds = 1.45f;
    private const float FumbleMomentSeconds = 1.30f;
    private const float FumbleFallbackSeconds = 1.05f;

    private static readonly AsyncLocal<Creature?> _activeUnscaledBacklashDealer = new();

    internal static bool IsActiveUnscaledBacklashDealer(Creature? dealer) =>
        dealer != null && ReferenceEquals(_activeUnscaledBacklashDealer.Value, dealer);

    private static IDisposable BeginUnscaledBacklashScope(Creature dealer)
    {
        Creature? previous = _activeUnscaledBacklashDealer.Value;
        _activeUnscaledBacklashDealer.Value = dealer;
        return new UnscaledBacklashScope(previous);
    }

    private sealed class UnscaledBacklashScope : IDisposable
    {
        private readonly Creature? _previous;
        private bool _disposed;

        public UnscaledBacklashScope(Creature? previous)
        {
            _previous = previous;
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _activeUnscaledBacklashDealer.Value = _previous;
        }
    }

    private int _partyCountForHpSplit = 1;
    private ulong? _boundPlayerNetId;
    private int _boundPlayerIndex;
    private VakuuHandStance _stance = VakuuHandStance.None;
    private int _lastResetRoundNumber = -1;

    private MoveState? _waitingMove;
    private MoveState? _fumbleMove;

    private List<(int BaseDamage, int HitCount)> _queuedAttacks = [];
    private int _queuedInstinctBacklash;
    private int _queuedBacklashAttacks;
    private int _queuedBacklashEnergy;
    private int _queuedBlock;
    private int _queuedBlur;
    private int _queuedHeal;
    private int _queuedStrength;
    private int _queuedStrengthLoss;
    private int _queuedBurnoutCount;
    private int _queuedBurnoutStrLoss;
    private int _queuedBurnoutIdleStrGain;
    private int _queuedThorns;
    private int _queuedArtifact;
    private int _queuedPlating;
    private int _queuedRitual;
    private int _queuedWeak;
    private int _queuedVulnerable;
    private int _queuedFrail;
    private int _queuedBurns;
    private int _queuedSlimed;
    private int _queuedDazed;
    private bool _wasSabotageTouched;

    public static int BaseSoloHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 300, 280);

    public int PartyCountForHpSplit
    {
        get => _partyCountForHpSplit;
        set
        {
            AssertMutable();
            _partyCountForHpSplit = Math.Max(1, value);
        }
    }

    public ulong? BoundPlayerNetId
    {
        get => _boundPlayerNetId;
        set
        {
            AssertMutable();
            _boundPlayerNetId = value;
        }
    }

    public int BoundPlayerIndex
    {
        get => _boundPlayerIndex;
        set
        {
            AssertMutable();
            _boundPlayerIndex = Math.Max(0, value);
        }
    }

    public VakuuHandStance Stance
    {
        get => _stance;
        set
        {
            AssertMutable();
            _stance = value;
        }
    }

    public bool IsControlSkippedThisTurn => ThingsSurrender.HasPendingTransientOverride(this);

    public override int MinInitialHp => _partyCountForHpSplit <= 1
        ? BaseSoloHp
        : (int)Math.Round(BaseSoloHp / (decimal)_partyCountForHpSplit, MidpointRounding.AwayFromZero);

    public override int MaxInitialHp => MinInitialHp;

    public override float HpBarSizeReduction => 40f;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Magic;

    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/soul_fysh/soul_fysh_wave";

    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/soul_fysh/soul_fysh_wave";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/soul_fysh/soul_fysh_intangible";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsVakuuProxyPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsVakuuHandStancePower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<ThornsPower>().ResolvedBigIconPath,
        ModelDb.Power<ArtifactPower>().ResolvedBigIconPath,
        ModelDb.Power<PlatingPower>().ResolvedBigIconPath,
        ModelDb.Power<RitualPower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
        ModelDb.Power<VulnerablePower>().ResolvedBigIconPath,
        ModelDb.Power<FrailPower>().ResolvedBigIconPath,
        ModelDb.Power<ShacklingPotionPower>().ResolvedBigIconPath,
        ModelDb.Power<FlexPotionPower>().ResolvedBigIconPath,
        ModelDb.Power<BlurPower>().ResolvedBigIconPath,
        ModelDb.Card<Burn>().PortraitPath,
        ModelDb.Card<Slimed>().PortraitPath,
        ModelDb.Card<Dazed>().PortraitPath,
        ModelDb.Card<ThingsVakuuCasualSwipe>().PortraitPath,
        ModelDb.Card<ThingsVakuuCardFlurry>().PortraitPath,
        ModelDb.Card<ThingsVakuuGuardedStrike>().PortraitPath,
        ModelDb.Card<ThingsVakuuDeckSlam>().PortraitPath,
        ModelDb.Card<ThingsVakuuStackedWall>().PortraitPath,
        ModelDb.Card<ThingsVakuuDrawPower>().PortraitPath,
        ModelDb.Card<ThingsVakuuDemonWhisper>().PortraitPath,
        ModelDb.Card<ThingsVakuuSlipBurns>().PortraitPath,
        ModelDb.Card<ThingsVakuuCardStorm>().PortraitPath,
        ModelDb.Card<ThingsVakuuSiphonVitality>().PortraitPath,
        ModelDb.Card<ThingsVakuuThornedDeck>().PortraitPath,
        ModelDb.Card<ThingsVakuuSealedWard>().PortraitPath,
        ModelDb.Card<ThingsVakuuGildedBinding>().PortraitPath,
        ModelDb.Card<ThingsVakuuForbiddenRitual>().PortraitPath,
        ModelDb.Card<ThingsVakuuInkMire>().PortraitPath,
        ModelDb.Card<ThingsVakuuDazeCascade>().PortraitPath,
        ModelDb.Card<ThingsVakuuThrottleFlow>().PortraitPath,
        ModelDb.Card<ThingsVakuuSlackGrip>().PortraitPath,
        ModelDb.Card<ThingsVakuuExposeFlaw>().PortraitPath,
        ModelDb.Card<ThingsVakuuFeedVakuu>().PortraitPath,
        ModelDb.Card<ThingsVakuuFoldedBulwark>().PortraitPath,
        ModelDb.Card<ThingsVakuuIronboundStack>().PortraitPath,
        ModelDb.Card<ThingsVakuuScorchedSurge>().PortraitPath,
        ModelDb.Card<ThingsVakuuBrittleBastion>().PortraitPath,
        ModelDb.Card<ThingsVakuuOverdrawSurge>().PortraitPath,
        ModelDb.Card<ThingsVakuuCoiledRestraint>().PortraitPath,
        ModelDb.Card<ThingsVakuuShatteredPact>().PortraitPath,
        ModelDb.Card<ThingsVakuuLendEnergy>().PortraitPath,
    ]);

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _queuedAttacks = [.. _queuedAttacks];
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _partyCountForHpSplit = 1;
        _boundPlayerNetId = null;
        _boundPlayerIndex = 0;
        _stance = VakuuHandStance.None;
        _lastResetRoundNumber = -1;
        _waitingMove = null;
        _fumbleMove = null;
        _queuedAttacks = [];
        _queuedInstinctBacklash = 0;
        _queuedBacklashAttacks = 0;
        _queuedBacklashEnergy = 0;
        _queuedBlock = 0;
        _queuedBlur = 0;
        _queuedHeal = 0;
        _queuedStrength = 0;
        _queuedStrengthLoss = 0;
        _queuedBurnoutCount = 0;
        _queuedBurnoutStrLoss = 0;
        _queuedBurnoutIdleStrGain = 0;
        _queuedThorns = 0;
        _queuedArtifact = 0;
        _queuedPlating = 0;
        _queuedRitual = 0;
        _queuedWeak = 0;
        _queuedVulnerable = 0;
        _queuedFrail = 0;
        _queuedBurns = 0;
        _queuedSlimed = 0;
        _queuedDazed = 0;
        _wasSabotageTouched = false;
    }

    protected override void AddExtraAnimationStates(CreatureAnimator animator, AnimState idle)
    {
        animator.AddAnyState(FumbleTrigger, new AnimState("fumble") { NextState = idle });
        animator.AddAnyState(PlanCardTrigger, new AnimState("plan_card") { NextState = idle });
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        _waitingMove = new MoveState(WaitingMoveId, FumbleMoveAsync, new UnknownIntent());
        _fumbleMove = new MoveState(FumbleMoveId, FumbleMoveAsync, new StunIntent());
        var composedTemplate = new MoveState(
            ComposedMoveId,
            ExecuteComposedTurnAsync,
            new SingleAttackIntent(10),
            new DefendIntent(),
            new HealIntent(),
            new BuffIntent(),
            new DebuffIntent(),
            new StatusIntent(2));

        _waitingMove.FollowUpState = _waitingMove;
        _fumbleMove.FollowUpState = _waitingMove;
        composedTemplate.FollowUpState = _waitingMove;

        return new MonsterMoveStateMachine([_waitingMove, composedTemplate, _fumbleMove], _waitingMove);
    }

    public override async Task BeforeCombatStart()
    {
        if (!Creature.IsAlive)
            return;

        if (!_boundPlayerNetId.HasValue && CombatState.Players.Count > _boundPlayerIndex)
        {
            _boundPlayerNetId = CombatState.Players[_boundPlayerIndex].NetId;
        }

        var choiceContext = new ThrowingPlayerChoiceContext();

        if (_stance != VakuuHandStance.None && !Creature.HasPower<ThingsVakuuHandStancePower>())
        {
            await PowerCmd.Apply<ThingsVakuuHandStancePower>(choiceContext, Creature, 1m, Creature, null);
        }

        foreach (Player player in CombatState.Players)
        {
            if (player.Creature.IsAlive && !player.Creature.HasPower<ThingsVakuuProxyPower>())
            {
                await PowerCmd.Apply<ThingsVakuuProxyPower>(choiceContext, player.Creature, 1m, Creature, null);
            }
        }
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            // Preserve already-composed intents across Extra Turns (e.g. Pael's Eye) where RoundNumber is unchanged.
            if (combatState.RoundNumber != _lastResetRoundNumber)
            {
                _lastResetRoundNumber = combatState.RoundNumber;
                ResetForPlayerTurn();
            }
        }

        return Task.CompletedTask;
    }

    public override Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy && !CombatManager.Instance.IsOverOrEnding)
        {
            _lastResetRoundNumber = -1;
            if (Creature.IsAlive)
            {
                ClearQueue();
                if (_waitingMove != null && MoveStateMachine != null && NextMove.Id != WaitingMoveId && !IsControlSkippedThisTurn)
                {
                    SetMoveImmediate(_waitingMove, forceTransition: true);
                }
            }
        }

        return Task.CompletedTask;
    }

    internal void OnTransientOverrideApplied()
    {
        if (!IsMutable)
            return;

        ClearQueue();

        if (_waitingMove != null)
        {
            ThingsSurrender.TryDeferBehindTransientOverride(this, _waitingMove);
        }

        ICombatState? combatState = Creature?.CombatState;
        if (combatState == null || CombatManager.Instance.IsOverOrEnding)
            return;

        foreach (Player player in combatState.Players)
        {
            if (player.Creature.GetPower<ThingsVakuuProxyPower>() is not { IsInMonsterPhase: true } proxy)
                continue;

            if (!ThingsVakuuProxyPower.HasControllableHandForPlayer(player))
            {
                proxy.ExitMonsterPhaseAndRestoreVakuuPiles(player, commitBacklash: false);
            }
            else
            {
                proxy.RefreshBoundOrFallbackHandIntent();
            }
        }

        Sts2VersionSeam.RefreshEndTurnButtonUi();
    }

    public void QueueAttack(int baseDamage, int hits = 1)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        int adjustedDamage = Math.Max(0, baseDamage);
        if (_stance == VakuuHandStance.Claw)
        {
            adjustedDamage += ThingsVakuuHandStancePower.ClawDamageBonus;
        }

        _queuedAttacks.Add((adjustedDamage, Math.Max(1, hits)));
        RebuildLiveIntent();
    }

    public int QueuedInstinctBacklash => _queuedInstinctBacklash;

    public void QueueInstinctBacklash(int damage, int countedAttacks = 0, int countedEnergy = 0)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        int adjustedDamage = Math.Max(0, damage);
        if (adjustedDamage <= 0)
            return;

        // Instinctive Backlash is unpowered and never receives Claw stance or Strength bonuses.
        _queuedInstinctBacklash += adjustedDamage;
        _queuedBacklashAttacks += Math.Max(0, countedAttacks);
        _queuedBacklashEnergy += Math.Max(0, countedEnergy);
        RebuildLiveIntent();
    }

    public void QueueBlock(int block)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        int adjustedBlock = Math.Max(0, block);
        if (_stance == VakuuHandStance.Bastion && adjustedBlock > 0)
        {
            adjustedBlock += ThingsVakuuHandStancePower.BastionBlockBonus;
        }

        _queuedBlock += adjustedBlock;
        RebuildLiveIntent();
    }

    public void QueueBlur(int amount)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        // Blur stays 1 stack cleanly without Bastion stance inflation.
        _queuedBlur += Math.Max(0, amount);
        RebuildLiveIntent();
    }

    public void QueueHeal(int heal)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        int adjustedHeal = Math.Max(0, heal);
        if (_stance == VakuuHandStance.Bastion && adjustedHeal > 0)
        {
            adjustedHeal += ThingsVakuuHandStancePower.BastionBlockBonus;
        }

        _queuedHeal += adjustedHeal;
        RebuildLiveIntent();
    }

    public void QueueStrength(int amount)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        // Strength does not scale with Hex stance to prevent 4P Strength snowballing.
        _queuedStrength += Math.Max(0, amount);
        RebuildLiveIntent();
    }

    public void QueueStrengthLoss(int amount)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        // Long-term self-weakening applied after this turn's attacks so temporary Strength spikes remain exact.
        _queuedStrengthLoss += Math.Max(0, amount);
        _wasSabotageTouched = true;
        RebuildLiveIntent();
    }

    public void QueueBurnout(int strengthLossIfAttacked, int idleStrengthGain = 1)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        // ScorchedSurge (Burnout): loses permanent Strength after acting ONLY if >=1 card attack
        // was queued this turn; otherwise grants permanent Strength instead to prevent 0-attack cheese.
        _queuedBurnoutCount++;
        _queuedBurnoutStrLoss += Math.Max(0, strengthLossIfAttacked);
        _queuedBurnoutIdleStrGain += Math.Max(0, idleStrengthGain);
        RebuildLiveIntent();
    }

    public void QueueThorns(int amount)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        int adjustedAmount = Math.Max(0, amount);
        if (_stance == VakuuHandStance.Hex && adjustedAmount > 0)
        {
            adjustedAmount += ThingsVakuuHandStancePower.HexStackBonus;
        }

        _queuedThorns += adjustedAmount;
        RebuildLiveIntent();
    }

    public void QueueArtifact(int amount)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        // Artifact does not scale with Stance so 1 Artifact stays 1 cleanly.
        _queuedArtifact += Math.Max(0, amount);
        RebuildLiveIntent();
    }

    public void QueuePlating(int amount)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        int adjustedAmount = Math.Max(0, amount);
        if (_stance == VakuuHandStance.Bastion && adjustedAmount > 0)
        {
            adjustedAmount += ThingsVakuuHandStancePower.BastionBlockBonus;
        }

        _queuedPlating += adjustedAmount;
        RebuildLiveIntent();
    }

    public void QueueRitual(int amount)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        // Ritual does not scale with Hex stance to prevent 4P Strength snowballing.
        _queuedRitual += Math.Max(0, amount);
        RebuildLiveIntent();
    }

    public void QueueDebuffPlayers(int weak, int vulnerable, int frail = 0)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        int adjustedWeak = Math.Max(0, weak);
        int adjustedVulnerable = Math.Max(0, vulnerable);
        int adjustedFrail = Math.Max(0, frail);
        if (_stance == VakuuHandStance.Hex)
        {
            if (adjustedWeak > 0)
                adjustedWeak += ThingsVakuuHandStancePower.HexStackBonus;
            if (adjustedVulnerable > 0)
                adjustedVulnerable += ThingsVakuuHandStancePower.HexStackBonus;
            if (adjustedFrail > 0)
                adjustedFrail += ThingsVakuuHandStancePower.HexStackBonus;
        }

        _queuedWeak += adjustedWeak;
        _queuedVulnerable += adjustedVulnerable;
        _queuedFrail += adjustedFrail;
        RebuildLiveIntent();
    }

    public void QueueBurnsToVakuu(int count)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        int adjustedCount = Math.Max(0, count);
        if (_stance == VakuuHandStance.Hex && adjustedCount > 0)
        {
            adjustedCount += ThingsVakuuHandStancePower.HexStackBonus;
        }

        _queuedBurns += adjustedCount;
        RebuildLiveIntent();
    }

    public void QueueSlimedToVakuu(int count)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        int adjustedCount = Math.Max(0, count);
        if (_stance == VakuuHandStance.Hex && adjustedCount > 0)
        {
            adjustedCount += ThingsVakuuHandStancePower.HexStackBonus;
        }

        _queuedSlimed += adjustedCount;
        RebuildLiveIntent();
    }

    public void QueueDazedToVakuu(int count)
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        int adjustedCount = Math.Max(0, count);
        if (_stance == VakuuHandStance.Hex && adjustedCount > 0)
        {
            adjustedCount += ThingsVakuuHandStancePower.HexStackBonus;
        }

        _queuedDazed += adjustedCount;
        RebuildLiveIntent();
    }

    public void MarkSabotageTouched()
    {
        AssertMutable();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || IsControlSkippedThisTurn)
            return;

        _wasSabotageTouched = true;
        RebuildLiveIntent();
    }

    public void ResetForPlayerTurn()
    {
        AssertMutable();
        ClearQueue();
        if (Creature.IsAlive && MoveStateMachine != null && !IsControlSkippedThisTurn && _waitingMove != null)
        {
            SetMoveImmediate(_waitingMove, forceTransition: true);
        }
    }

    public void RebuildLiveIntent()
    {
        AssertMutable();
        if (!Creature.IsAlive || MoveStateMachine == null || CombatManager.Instance.IsOverOrEnding)
            return;
        if (Creature.IsStunned || IsControlSkippedThisTurn)
            return;

        MoveState waitingMove = _waitingMove ??= new MoveState(WaitingMoveId, FumbleMoveAsync, new UnknownIntent());
        waitingMove.FollowUpState = waitingMove;

        var pending = ComputeLivePendingBacklashForThisHand();
        int totalBacklash = _queuedInstinctBacklash + pending.Damage;
        bool hasBurnoutIdleBuff = _queuedBurnoutCount > 0 && _queuedAttacks.Count == 0 && _queuedBurnoutIdleStrGain > 0;

        bool hasQueuedAction =
            _queuedAttacks.Count > 0 ||
            totalBacklash > 0 ||
            _queuedBlock > 0 ||
            _queuedBlur > 0 ||
            _queuedHeal > 0 ||
            _queuedStrength > 0 ||
            _queuedStrengthLoss > 0 ||
            _queuedBurnoutCount > 0 ||
            _queuedThorns > 0 ||
            _queuedArtifact > 0 ||
            _queuedPlating > 0 ||
            _queuedRitual > 0 ||
            _queuedWeak > 0 ||
            _queuedVulnerable > 0 ||
            _queuedFrail > 0 ||
            _queuedBurns > 0 ||
            _queuedSlimed > 0 ||
            _queuedDazed > 0;

        if (!hasQueuedAction)
        {
            MoveState idleMove = _wasSabotageTouched
                ? (_fumbleMove ??= new MoveState(FumbleMoveId, FumbleMoveAsync, new StunIntent()) { FollowUpState = waitingMove })
                : waitingMove;
            idleMove.FollowUpState = waitingMove;
            SetMoveImmediate(idleMove, forceTransition: true);
            return;
        }

        List<AbstractIntent> intents = [];

        // Group identical base-damage attacks into a single MultiAttackIntent while preserving distinct brackets.
        List<(int BaseDamage, int TotalHits)> groupedAttacks = [];
        foreach (var (baseDamage, hitCount) in _queuedAttacks)
        {
            int existingIdx = groupedAttacks.FindIndex(entry => entry.BaseDamage == baseDamage);
            if (existingIdx >= 0)
            {
                groupedAttacks[existingIdx] = (baseDamage, groupedAttacks[existingIdx].TotalHits + hitCount);
            }
            else
            {
                groupedAttacks.Add((baseDamage, hitCount));
            }
        }

        foreach (var (baseDamage, totalHits) in groupedAttacks)
        {
            if (totalHits > 1)
            {
                intents.Add(new MultiAttackIntent(baseDamage, totalHits));
            }
            else
            {
                intents.Add(new SingleAttackIntent(baseDamage));
            }
        }

        if (totalBacklash > 0)
        {
            bool isPendingPreview = pending.Damage > 0;
            int totalAttacks = _queuedBacklashAttacks + pending.CountedAttacks;
            int totalEnergy = _queuedBacklashEnergy + pending.CountedEnergy;
            int remainingQuota = isPendingPreview ? pending.RemainingQuota : 0;
            intents.Add(new InstinctiveBacklashIntent(
                totalBacklash,
                isPendingPreview,
                totalAttacks,
                totalEnergy,
                remainingQuota));
        }

        if (_queuedBlock > 0)
            intents.Add(new DefendIntent());
        if (_queuedHeal > 0)
            intents.Add(new HealIntent());
        if (_queuedStrength > 0 || hasBurnoutIdleBuff || _queuedBlur > 0 || _queuedThorns > 0 || _queuedArtifact > 0 || _queuedPlating > 0 || _queuedRitual > 0)
            intents.Add(new BuffIntent());
        if (_queuedWeak > 0 || _queuedVulnerable > 0 || _queuedFrail > 0)
            intents.Add(new DebuffIntent());
        int totalStatuses = _queuedBurns + _queuedSlimed + _queuedDazed;
        if (totalStatuses > 0)
            intents.Add(new StatusIntent(totalStatuses));
        // If ONLY self-decay (_queuedStrengthLoss / 0-idle burnout) was queued without monster attacks/blocks/buffs, show StunIntent.
        if (intents.Count == 0 && (_queuedStrengthLoss > 0 || _queuedBurnoutCount > 0))
            intents.Add(new StunIntent());

        MoveState composedMove = new(ComposedMoveId, ExecuteComposedTurnAsync, [.. intents])
        {
            FollowUpState = waitingMove,
        };
        SetMoveImmediate(composedMove, forceTransition: true);
    }

    private (int CountedAttacks, int CountedEnergy, int RemainingQuota, int Damage) ComputeLivePendingBacklashForThisHand()
    {
        if (CombatState == null || !Creature.IsAlive || IsControlSkippedThisTurn || CombatManager.Instance.IsOverOrEnding)
            return (0, 0, 0, 0);

        int countedAttacks = 0;
        int countedEnergy = 0;
        int remainingQuota = 0;
        int damage = 0;
        foreach (Player player in CombatState.Players)
        {
            if (player.Creature.IsDead)
                continue;
            if (player.Creature.GetPower<ThingsVakuuProxyPower>() is not { IsInMonsterPhase: true } proxy)
                continue;
            if (proxy.ResolveBacklashTargetHand() != this)
                continue;

            var breakdown = proxy.ComputePendingBacklashBreakdown(includeEnergyWhileBlocked: false);
            countedAttacks += breakdown.CountedAttacks;
            countedEnergy += breakdown.CountedEnergy;
            remainingQuota += breakdown.RemainingQuota;
            damage += breakdown.Damage;
        }

        return (countedAttacks, countedEnergy, remainingQuota, damage);
    }

    private void ClearQueue()
    {
        _queuedAttacks.Clear();
        _queuedInstinctBacklash = 0;
        _queuedBacklashAttacks = 0;
        _queuedBacklashEnergy = 0;
        _queuedBlock = 0;
        _queuedBlur = 0;
        _queuedHeal = 0;
        _queuedStrength = 0;
        _queuedStrengthLoss = 0;
        _queuedBurnoutCount = 0;
        _queuedBurnoutStrLoss = 0;
        _queuedBurnoutIdleStrGain = 0;
        _queuedThorns = 0;
        _queuedArtifact = 0;
        _queuedPlating = 0;
        _queuedRitual = 0;
        _queuedWeak = 0;
        _queuedVulnerable = 0;
        _queuedFrail = 0;
        _queuedBurns = 0;
        _queuedSlimed = 0;
        _queuedDazed = 0;
        _wasSabotageTouched = false;
    }

    private async Task FumbleMoveAsync(IReadOnlyList<Creature> targets)
    {
        _ = targets;
        ClearQueue();
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CreatureCmd.TriggerAnim(Creature, FumbleTrigger, 0f);
        await WaitForSpineMomentAsync("fumble", FumbleMomentSeconds, FumbleFallbackSeconds);
    }

    private async Task ExecuteComposedTurnAsync(IReadOnlyList<Creature> targets)
    {
        List<(int BaseDamage, int HitCount)> attacks = [.. _queuedAttacks];
        int instinctBacklash = _queuedInstinctBacklash;
        int block = _queuedBlock;
        int blur = _queuedBlur;
        int heal = _queuedHeal;
        int strength = _queuedStrength;
        int strengthLoss = _queuedStrengthLoss;
        int burnoutCount = _queuedBurnoutCount;
        int burnoutStrLoss = _queuedBurnoutStrLoss;
        int burnoutIdleStrGain = _queuedBurnoutIdleStrGain;
        int thorns = _queuedThorns;
        int artifact = _queuedArtifact;
        int plating = _queuedPlating;
        int ritual = _queuedRitual;
        int weak = _queuedWeak;
        int vulnerable = _queuedVulnerable;
        int frail = _queuedFrail;
        int burns = _queuedBurns;
        int slimed = _queuedSlimed;
        int dazed = _queuedDazed;
        ClearQueue();

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (burnoutCount > 0)
        {
            if (attacks.Count > 0)
            {
                strengthLoss += burnoutStrLoss;
            }
            else
            {
                strength += burnoutIdleStrGain;
            }
        }

        bool executedAnything =
            attacks.Count > 0 ||
            instinctBacklash > 0 ||
            block > 0 ||
            blur > 0 ||
            heal > 0 ||
            strength > 0 ||
            strengthLoss > 0 ||
            thorns > 0 ||
            artifact > 0 ||
            plating > 0 ||
            ritual > 0 ||
            weak > 0 ||
            vulnerable > 0 ||
            frail > 0 ||
            burns > 0 ||
            slimed > 0 ||
            dazed > 0;
        if (!executedAnything)
        {
            await FumbleMoveAsync(targets);
            return;
        }

        foreach (var (baseDamage, hitCount) in attacks)
        {
            if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                return;

            await DamageCmd.Attack(baseDamage)
                .WithHitCount(hitCount)
                .FromMonster(this)
                .WithAttackerAnim(CreatureAnimator.attackTrigger, AttackContactSeconds)
                .WithAttackerFx(null, AttackSfx)
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(null);
            await WaitForCombatBeatAsync(AttackDurationSeconds - AttackContactSeconds);
        }

        if (instinctBacklash > 0 && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            using (BeginUnscaledBacklashScope(Creature))
            {
                await DamageCmd.Attack(instinctBacklash)
                    .FromMonster(this)
                    .WithAttackerAnim(CreatureAnimator.attackTrigger, AttackContactSeconds)
                    .WithAttackerFx(null, AttackSfx)
                    .WithHitFx("vfx/vfx_attack_blunt")
                    .Execute(null);
            }

            await WaitForCombatBeatAsync(AttackDurationSeconds - AttackContactSeconds);
        }

        bool hasSelfAction =
            block > 0 ||
            blur > 0 ||
            heal > 0 ||
            strength > 0 ||
            thorns > 0 ||
            artifact > 0 ||
            plating > 0 ||
            ritual > 0;
        if (hasSelfAction && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.TriggerAnim(Creature, CreatureAnimator.powerUpTrigger, 0f);
            await WaitForCombatBeatAsync(PowerUpContactSeconds);

            var choiceContext = new ThrowingPlayerChoiceContext();

            if (heal > 0 && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await CreatureCmd.Heal(Creature, heal);
            }

            if (block > 0 && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                // Unpowered prevents vanilla MultiplayerScalingModel from multiplying each hand's Block by
                // N * 1.2 on top of already spawning N independent Ghost Hands (avoiding N^2 Block scaling).
                await CreatureCmd.GainBlock(Creature, block, ValueProp.Unpowered, null);
            }

            if (blur > 0 && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Apply<BlurPower>(choiceContext, Creature, blur, Creature, null);
            }

            if (strength > 0 && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Apply<StrengthPower>(choiceContext, Creature, strength, Creature, null);
            }

            if (thorns > 0 && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Apply<ThornsPower>(choiceContext, Creature, thorns, Creature, null);
            }

            if (artifact > 0 && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                int before = Creature.GetPowerAmount<ArtifactPower>();
                ArtifactPower? applied = await PowerCmd.Apply<ArtifactPower>(choiceContext, Creature, artifact, Creature, null);
                if (applied != null && applied.Amount != before + artifact)
                {
                    applied.SetAmount(before + artifact, silent: true);
                }
            }

            if (plating > 0 && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                int before = Creature.GetPowerAmount<PlatingPower>();
                PlatingPower? applied = await PowerCmd.Apply<PlatingPower>(choiceContext, Creature, plating, Creature, null);
                if (applied != null)
                {
                    if (applied.Amount != before + plating)
                    {
                        applied.SetAmount(before + plating, silent: true);
                    }

                    // Each Ghost Hand intentionally retains exact un-multiplied Plating rather than
                    // vanilla's (2N - 1)x multiplayer scaling, so normalize enemy per-turn decay back
                    // to 1 instead of -Players.Count (preventing instant evaporation in 3P/4P/8P).
                    if (applied.DynamicVars.TryGetValue("Decrement", out var decrementVar) &&
                        decrementVar.BaseValue != 1m)
                    {
                        decrementVar.BaseValue = 1m;
                    }
                }
            }

            if (ritual > 0 && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Apply<RitualPower>(choiceContext, Creature, ritual, Creature, null);
            }

            await WaitForCombatBeatAsync(PowerUpDurationSeconds - PowerUpContactSeconds);
        }

        if (strengthLoss > 0 && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var choiceContext = new ThrowingPlayerChoiceContext();
            await PowerCmd.Apply<StrengthPower>(choiceContext, Creature, -strengthLoss, Creature, null);
            if (!hasSelfAction && attacks.Count == 0 && instinctBacklash == 0 && weak == 0 && vulnerable == 0 && frail == 0 && burns == 0 && slimed == 0 && dazed == 0)
            {
                await CreatureCmd.TriggerAnim(Creature, FumbleTrigger, 0f);
                await WaitForSpineMomentAsync("fumble", FumbleMomentSeconds, FumbleFallbackSeconds);
            }
        }

        bool hasCastAction =
            weak > 0 ||
            vulnerable > 0 ||
            frail > 0 ||
            burns > 0 ||
            slimed > 0 ||
            dazed > 0;
        if (hasCastAction && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            SfxCmd.Play(CastSfx);
            await CreatureCmd.TriggerAnim(Creature, CreatureAnimator.castTrigger, 0f);
            await WaitForCombatBeatAsync(CastContactSeconds);

            List<Creature> livingPlayers = targets
                .Where(static c => c.IsAlive && c.IsPlayer)
                .ToList();

            var choiceContext = new ThrowingPlayerChoiceContext();

            if (weak > 0 && livingPlayers.Count > 0 && !CombatManager.Instance.IsOverOrEnding)
            {
                foreach (Creature target in livingPlayers)
                {
                    if (CombatManager.Instance.IsOverOrEnding)
                        break;
                    if (!target.IsAlive)
                        continue;
                    await PowerCmd.Apply<WeakPower>(choiceContext, target, weak, Creature, null);
                }
            }

            if (vulnerable > 0 && livingPlayers.Count > 0 && !CombatManager.Instance.IsOverOrEnding)
            {
                foreach (Creature target in livingPlayers)
                {
                    if (CombatManager.Instance.IsOverOrEnding)
                        break;
                    if (!target.IsAlive)
                        continue;
                    await PowerCmd.Apply<VulnerablePower>(choiceContext, target, vulnerable, Creature, null);
                }
            }

            if (frail > 0 && livingPlayers.Count > 0 && !CombatManager.Instance.IsOverOrEnding)
            {
                foreach (Creature target in livingPlayers)
                {
                    if (CombatManager.Instance.IsOverOrEnding)
                        break;
                    if (!target.IsAlive)
                        continue;
                    await PowerCmd.Apply<FrailPower>(choiceContext, target, frail, Creature, null);
                }
            }

            if ((burns > 0 || slimed > 0 || dazed > 0) && !CombatManager.Instance.IsOverOrEnding)
            {
                HashSet<ulong> delivered = [];
                foreach (Creature target in livingPlayers)
                {
                    if (CombatManager.Instance.IsOverOrEnding)
                        break;
                    if (!target.IsAlive)
                        continue;

                    Player? player = target.Player;
                    if (player == null || player.Creature.IsDead || !delivered.Add(player.NetId))
                        continue;

                    List<CardPileAddResult> previewResults = [];

                    if (burns > 0 && !CombatManager.Instance.IsOverOrEnding)
                    {
                        List<CardModel> createdBurns = new(burns);
                        for (int i = 0; i < burns; i++)
                        {
                            createdBurns.Add(CombatState.CreateCard<Burn>(player));
                        }

                        previewResults.AddRange(
                            await CardPileCmd.AddGeneratedCardsToCombat(createdBurns, PileType.Discard, null));
                    }

                    if (slimed > 0 && !CombatManager.Instance.IsOverOrEnding)
                    {
                        List<CardModel> createdSlimed = new(slimed);
                        for (int i = 0; i < slimed; i++)
                        {
                            createdSlimed.Add(CombatState.CreateCard<Slimed>(player));
                        }

                        previewResults.AddRange(
                            await CardPileCmd.AddGeneratedCardsToCombat(createdSlimed, PileType.Discard, null));
                    }

                    if (dazed > 0 && !CombatManager.Instance.IsOverOrEnding)
                    {
                        List<CardModel> createdDazed = new(dazed);
                        for (int i = 0; i < dazed; i++)
                        {
                            createdDazed.Add(CombatState.CreateCard<Dazed>(player));
                        }

                        previewResults.AddRange(
                            await CardPileCmd.AddGeneratedCardsToCombat(
                                createdDazed,
                                PileType.Draw,
                                null,
                                CardPilePosition.Random));
                    }

                    if (LocalContext.IsMe(player) && previewResults.Count > 0)
                    {
                        CardCmd.PreviewCardPileAdd(previewResults, 1.0f);
                    }
                }
            }

            await WaitForCombatBeatAsync(CastDurationSeconds - CastContactSeconds);
        }
    }

    /// <summary>
    /// Distinct Instinctive Backlash attack intent (pending preview during Phase 1 Command Hand,
    /// committed attack during Phase 2 Real Hand). Evaluates unscaled damage under
    /// <see cref="ValueProp.Move"/> with <see cref="ModifyDamageHookType.Cap"/> only:
    /// ignores Strength, Weak, and Vulnerable while preserving powered-attack interception
    /// semantics (Osty, Thorns, Flame Barrier, etc.) and honoring caps such as Intangible.
    /// </summary>
    internal sealed class InstinctiveBacklashIntent : SingleAttackIntent
    {
        private readonly int _damage;

        public bool IsPendingPreview { get; }
        public int CountedAttacks { get; }
        public int CountedEnergy { get; }
        public int RemainingQuota { get; }

        public InstinctiveBacklashIntent(
            int damage,
            bool isPendingPreview,
            int countedAttacks = 0,
            int countedEnergy = 0,
            int remainingQuota = 0) : base(damage)
        {
            _damage = Math.Max(0, damage);
            IsPendingPreview = isPendingPreview;
            CountedAttacks = Math.Max(0, countedAttacks);
            CountedEnergy = Math.Max(0, countedEnergy);
            RemainingQuota = Math.Max(0, remainingQuota);
        }

        protected override string IntentPrefix =>
            IsPendingPreview ? "THINGS_VAKUU_BACKLASH_PENDING" : "THINGS_VAKUU_BACKLASH";

        protected override LocString IntentLabelFormat
        {
            get
            {
                string key = IntentPrefix + ".label";
                if (LocManager.Instance != null && LocString.Exists("intents", key))
                {
                    return new LocString("intents", key);
                }

                return base.IntentLabelFormat;
            }
        }

        public override string GetAnimation(IEnumerable<Creature> targets, Creature owner)
        {
            int totalDamage = GetTotalDamage(targets, owner);
            if (totalDamage < 5)
                return "attack_1";
            if (totalDamage < 10)
                return "attack_2";
            if (totalDamage < 20)
                return "attack_3";
            if (totalDamage < 40)
                return "attack_4";
            return "attack_5";
        }

        public override int GetTotalDamage(IEnumerable<Creature> targets, Creature owner)
        {
            return GetUnpoweredSingleDamage(owner);
        }

        protected override LocString GetIntentDescription(IEnumerable<Creature> targets, Creature owner)
        {
            LocString desc = new("intents", IntentPrefix + ".description");
            ICombatState? combatState = owner.CombatState;
            desc.Add("IsMultiplayer", combatState != null && combatState.RunState.Players.Count > 1);
            desc.Add("Damage", GetUnpoweredSingleDamage(owner));
            desc.Add("UnplayedAttacks", CountedAttacks);
            desc.Add("UnspentEnergy", CountedEnergy);
            desc.Add("RemainingQuota", RemainingQuota);
            desc.Add("Repeat", Repeats);
            return desc;
        }

        private int GetUnpoweredSingleDamage(Creature owner)
        {
            decimal damage = _damage;
            Player? me = owner.CombatState != null ? LocalContext.GetMe(owner.CombatState) : null;
            if (me != null)
            {
                damage = Hook.ModifyDamage(
                    me.RunState,
                    me.Creature.CombatState,
                    me.Creature,
                    owner,
                    _damage,
                    ValueProp.Move,
                    null,
                    null,
                    ModifyDamageHookType.Cap,
                    CardPreviewMode.None,
                    out _);
            }

            return Math.Max(0, (int)damage);
        }
    }
}
