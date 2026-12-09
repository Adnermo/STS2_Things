using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Cards;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Platform;

namespace STS2_Things.Powers;

/// <summary>
/// Player-side engine controller for the 「我（瓦库之余孽）」 encounter (Scheme 1A).
/// At the start of each new combat round (strictly after all AutoPrePlay hooks such as
/// <c>WhisperingEarring</c>, <c>Imbued</c>, <c>HistoryCourse</c>, and <c>MayhemPower</c> finish on the real deck),
/// automatically stashes the player's real combat piles untouched and swaps in the 36-card Monster Command deck
/// (14 Attacks + 22 unique Skills) for Phase 1 manual play. Enforces mandatory Monster Energy spending
/// (with zero-softlock fallback), computes 2-Attack-quota Instinctive Backlash (hiding unspent-energy penalty
/// while blocked), commits backlash and restores the real piles/energy on exiting Phase 1 into Phase 2
/// (where players pilot their real hand against the Ghost Hands' finalized intents), and skips re-entering
/// Phase 1 on Extra Turns within the same combat round.
/// </summary>
public sealed class ThingsVakuuProxyPower : ThingsPowerModel
{
    public const int BaseMonsterEnergy = 3;
    public const int MonsterDrawCount = 5;
    public const int BacklashAttackQuota = 2;
    public const int BaseUnplayedAttackBacklash = 10;
    public const int AscensionUnplayedAttackBacklash = 12;
    public const int BaseUnspentEnergyBacklash = 6;
    public const int AscensionUnspentEnergyBacklash = 7;

    private sealed class PileSnapshot
    {
        public readonly List<CardModel> Draw = [];
        public readonly List<CardModel> Hand = [];
        public readonly List<CardModel> Discard = [];
        public readonly List<CardModel> Exhaust = [];

        public void Clear()
        {
            Draw.Clear();
            Hand.Clear();
            Discard.Clear();
            Exhaust.Clear();
        }

        public PileSnapshot Clone()
        {
            var copy = new PileSnapshot();
            copy.Draw.AddRange(Draw);
            copy.Hand.AddRange(Hand);
            copy.Discard.AddRange(Discard);
            copy.Exhaust.AddRange(Exhaust);
            return copy;
        }
    }

    private static readonly object CommandEnergyGainLock = new();
    private static readonly Dictionary<ulong, int> CommandEnergyGainRefCounts = new();

    internal readonly struct CommandEnergyGainScope : IDisposable
    {
        private readonly ulong _netId;
        private readonly bool _active;

        internal CommandEnergyGainScope(ulong netId)
        {
            _netId = netId;
            _active = true;
        }

        public void Dispose()
        {
            if (_active)
            {
                EndCommandEnergyGainScope(_netId);
            }
        }
    }

    private PileSnapshot _monsterStash = new();
    private PileSnapshot _playerStash = new();
    private bool _monsterDeckInitialized;
    private bool _isInMonsterPhase;
    private int _lastMonsterPhaseRoundNumber = -1;
    private int _commandAttacksPlayedThisTurn;
    private bool _hasStashedPlayerPiles;
    private int _permanentMonsterEnergyReduction;
    private int _nextTurnMonsterEnergyDelta;
    private int _pendingVakuuBonusEnergy;
    private int _stashedPlayerEnergy;
    private int _turnCount;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    public override bool ShouldScaleInMultiplayer => false;

    public bool IsInMonsterPhase => _isInMonsterPhase;

    public bool HasEnteredMonsterPhaseThisTurn =>
        (CombatState ?? Owner?.CombatState) is { } combatState &&
        _lastMonsterPhaseRoundNumber == combatState.RoundNumber;

    public int CommandAttacksPlayedThisTurn => _commandAttacksPlayedThisTurn;

    public int RemainingBacklashAttackQuota => Math.Max(0, BacklashAttackQuota - _commandAttacksPlayedThisTurn);

    public int EffectiveBaseMonsterEnergy => Math.Max(1, BaseMonsterEnergy - _permanentMonsterEnergyReduction);

    public int NextTurnMonsterEnergy => Math.Max(0, EffectiveBaseMonsterEnergy + _nextTurnMonsterEnergyDelta);

    public int PendingVakuuBonusEnergy => _pendingVakuuBonusEnergy;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("MonsterEnergy", BaseMonsterEnergy),
        new IntVar("VakuuBonusEnergy", 0),
        new IntVar("BacklashQuota", BacklashAttackQuota),
        new IntVar("UnplayedAttackBacklash", BaseUnplayedAttackBacklash),
        new IntVar("UnspentEnergyBacklash", BaseUnspentEnergyBacklash),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
            {
                UpdateDynamicVars();
                if (_isInMonsterPhase)
                    return $"{Id.Entry}.monsterPhaseDescription";
            }

            return base.SmartDescriptionLocKey;
        }
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _monsterStash = _monsterStash.Clone();
        _playerStash = _playerStash.Clone();
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _monsterStash = new PileSnapshot();
        _playerStash = new PileSnapshot();
        _monsterDeckInitialized = false;
        _isInMonsterPhase = false;
        _lastMonsterPhaseRoundNumber = -1;
        _commandAttacksPlayedThisTurn = 0;
        _hasStashedPlayerPiles = false;
        _permanentMonsterEnergyReduction = 0;
        _nextTurnMonsterEnergyDelta = 0;
        _pendingVakuuBonusEnergy = 0;
        _stashedPlayerEnergy = 0;
        _turnCount = 0;
    }

    public static bool IsPlayerInMonsterPhase(Player? player) =>
        player?.Creature.GetPower<ThingsVakuuProxyPower>() is { IsInMonsterPhase: true };

    internal static CommandEnergyGainScope BeginCommandEnergyGainScope(Player? player)
    {
        if (player == null)
            return default;

        ulong netId = player.NetId;
        lock (CommandEnergyGainLock)
        {
            CommandEnergyGainRefCounts.TryGetValue(netId, out int count);
            CommandEnergyGainRefCounts[netId] = count + 1;
        }

        return new CommandEnergyGainScope(netId);
    }

    private static void EndCommandEnergyGainScope(ulong netId)
    {
        lock (CommandEnergyGainLock)
        {
            if (CommandEnergyGainRefCounts.TryGetValue(netId, out int count))
            {
                if (count <= 1)
                    CommandEnergyGainRefCounts.Remove(netId);
                else
                    CommandEnergyGainRefCounts[netId] = count - 1;
            }
        }
    }

    internal static bool IsInCommandEnergyGainScope(Player? player)
    {
        if (player == null)
            return false;

        lock (CommandEnergyGainLock)
        {
            return CommandEnergyGainRefCounts.TryGetValue(player.NetId, out int count) && count > 0;
        }
    }

    internal static void ResetCommandEnergyGainScopes()
    {
        lock (CommandEnergyGainLock)
        {
            CommandEnergyGainRefCounts.Clear();
        }
    }

    internal void AddStashedPlayerEnergy(int amount)
    {
        if (amount > 0)
        {
            _stashedPlayerEnergy = (int)Math.Clamp((long)_stashedPlayerEnergy + amount, 0L, 999999999L);
        }
    }

    public static bool IsVakuuRemnantCombatActive()
    {
        if (!CombatManager.Instance.IsInProgress)
            return false;

        CombatState? combatState = CombatManager.Instance.DebugOnlyGetState();
        if (combatState == null)
            return false;

        return combatState.Players.Any(static p => p.Creature.HasPower<ThingsVakuuProxyPower>()) ||
               combatState.Enemies.Any(static e => e.Monster is ThingsVakuuRemnant);
    }

    public static bool HasControllableHandForPlayer(Player? player)
    {
        if (player == null || player.Creature.IsDead || player.Creature.CombatState is not { } combatState)
            return false;

        ulong netId = player.NetId;
        bool hasBoundLivingHand = false;
        foreach (Creature enemy in combatState.Enemies)
        {
            if (enemy.IsAlive && enemy.Monster is ThingsVakuuRemnant boundHand && boundHand.BoundPlayerNetId == netId)
            {
                hasBoundLivingHand = true;
                if (!boundHand.IsControlSkippedThisTurn)
                    return true;
            }
        }

        if (hasBoundLivingHand)
            return false;

        return combatState.Enemies.Any(static e =>
            e.IsAlive && e.Monster is ThingsVakuuRemnant hand && !hand.IsControlSkippedThisTurn);
    }

    public static bool NeedsMonsterPhaseTransition(Player? player)
    {
        if (player == null || player.Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
            return false;
        if (CombatManager.Instance.IsPlayerReadyToEndTurn(player))
            return false;
        if (player.PlayerCombatState == null)
            return false;
        if (player.Creature.CombatState is not { } combatState)
            return false;
        if (player.Creature.GetPower<ThingsVakuuProxyPower>() is not { } proxy)
            return false;
        if (proxy._isInMonsterPhase || proxy._lastMonsterPhaseRoundNumber == combatState.RoundNumber)
            return false;

        return HasControllableHandForPlayer(player);
    }

    public static bool IsMonsterPhaseBlockingEndTurn(Player? player)
    {
        if (player == null || player.Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
            return false;
        if (CombatManager.Instance.IsPlayerReadyToEndTurn(player))
            return false;
        if (player.PlayerCombatState is not { } pcs)
            return false;
        if (player.Creature.GetPower<ThingsVakuuProxyPower>() is not { IsInMonsterPhase: true })
            return false;
        if (!HasControllableHandForPlayer(player))
            return false;
        if (pcs.Energy <= 0)
            return false;

        return pcs.Hand.Cards.Any(static c => c is ThingsVakuuCommandCard && c.CanPlay());
    }

    /// <summary>
    /// Scales solo Instinctive Backlash per unit across effective party size:
    /// 1P returns solo, 2P-4P uses 1/N rounded away from zero (min 1), and 5P+ uses integer floor (min 1)
    /// so high-player lobbies (e.g. 8P: 12/8 = 1, total 8) do not suffer rounding inflation.
    /// </summary>
    public static int ScaleBacklashForPlayers(int soloValue, int effectivePlayerCount)
    {
        if (soloValue <= 0)
            return 0;
        int effN = Math.Max(1, effectivePlayerCount);
        if (effN <= 1)
            return soloValue;
        if (effN <= 4)
            return ThingsVakuuCommandCard.ScaleInverseForPlayers(soloValue, effN, minValue: 1);
        return Math.Max(1, soloValue / effN);
    }

    public static int GetPerUnplayedAttackBacklash(ICombatState? combatState)
    {
        int solo = AscensionHelper.GetValueIfAscension(
            AscensionLevel.DeadlyEnemies,
            AscensionUnplayedAttackBacklash,
            BaseUnplayedAttackBacklash);
        int effN = combatState != null ? MultiplayerCompat.GetEffectivePlayerCount(combatState) : 1;
        return ScaleBacklashForPlayers(solo, effN);
    }

    public static int GetPerUnspentEnergyBacklash(ICombatState? combatState)
    {
        int solo = AscensionHelper.GetValueIfAscension(
            AscensionLevel.DeadlyEnemies,
            AscensionUnspentEnergyBacklash,
            BaseUnspentEnergyBacklash);
        int effN = combatState != null ? MultiplayerCompat.GetEffectivePlayerCount(combatState) : 1;
        return ScaleBacklashForPlayers(solo, effN);
    }

    public ThingsVakuuRemnant? ResolveBacklashTargetHand()
    {
        ICombatState? combatState = CombatState ?? Owner?.CombatState;
        Player? ownerPlayer = Owner?.Player;
        if (combatState == null || ownerPlayer == null)
            return null;

        ulong ownerNetId = ownerPlayer.NetId;
        ThingsVakuuRemnant? fallback = null;
        foreach (Creature enemy in combatState.Enemies)
        {
            if (!enemy.IsAlive || enemy.Monster is not ThingsVakuuRemnant hand)
                continue;

            if (hand.BoundPlayerNetId == ownerNetId)
                return hand.IsControlSkippedThisTurn ? null : hand;

            if (!hand.IsControlSkippedThisTurn)
                fallback ??= hand;
        }

        return fallback;
    }

    public void RecordCommandAttackPlayed()
    {
        AssertMutable();
        if (_isInMonsterPhase)
        {
            _commandAttacksPlayedThisTurn++;
        }
    }

    public (int CountedAttacks, int CountedEnergy, int RemainingQuota, int Damage) ComputePendingBacklashBreakdown(
        bool includeEnergyWhileBlocked = false)
    {
        if (!_isInMonsterPhase || Owner == null || Owner.IsDead || CombatManager.Instance.IsOverOrEnding)
            return (0, 0, 0, 0);
        if (Owner.Player?.PlayerCombatState is not { } pcs)
            return (0, 0, 0, 0);

        int unplayedAttacks = pcs.Hand.Cards.Count(static c => c is ThingsVakuuCommandCard && c.Type == CardType.Attack);
        int remainingQuota = Math.Max(0, BacklashAttackQuota - _commandAttacksPlayedThisTurn);
        int countedAttacks = Math.Min(unplayedAttacks, remainingQuota);
        bool includeEnergy = includeEnergyWhileBlocked || !IsMonsterPhaseBlockingEndTurn(Owner.Player);
        int countedEnergy = includeEnergy ? Math.Max(0, pcs.Energy) : 0;
        if (countedAttacks <= 0 && countedEnergy <= 0)
            return (0, 0, remainingQuota, 0);

        ICombatState? combatState = CombatState ?? Owner.CombatState;
        int damage = countedAttacks * GetPerUnplayedAttackBacklash(combatState) +
                     countedEnergy * GetPerUnspentEnergyBacklash(combatState);
        return (countedAttacks, countedEnergy, remainingQuota, damage);
    }

    public int ComputePendingBacklashDamage(bool includeEnergyWhileBlocked = false) =>
        ComputePendingBacklashBreakdown(includeEnergyWhileBlocked).Damage;

    public void RefreshBoundOrFallbackHandIntent(ThingsVakuuRemnant? alreadyRefreshedHand = null)
    {
        if (!IsMutable || CombatManager.Instance.IsOverOrEnding)
            return;

        ThingsVakuuRemnant? targetHand = ResolveBacklashTargetHand();
        if (targetHand != null &&
            targetHand != alreadyRefreshedHand &&
            targetHand.Creature.IsAlive &&
            !targetHand.IsControlSkippedThisTurn)
        {
            targetHand.RebuildLiveIntent();
            Sts2VersionSeam.RefreshMonsterIntentsUi(targetHand.Creature);
        }
    }

    public void AddNextTurnMonsterEnergyPenalty(int amount)
    {
        AssertMutable();
        if (amount <= 0)
            return;

        _nextTurnMonsterEnergyDelta -= amount;
        UpdateDynamicVars();
    }

    public void AddNextTurnMonsterEnergyBonus(int amount)
    {
        AssertMutable();
        if (amount <= 0)
            return;

        _nextTurnMonsterEnergyDelta += amount;
        UpdateDynamicVars();
    }

    public void AddPermanentMonsterEnergyReduction(int amount)
    {
        AssertMutable();
        if (amount <= 0)
            return;

        _permanentMonsterEnergyReduction += amount;
        UpdateDynamicVars();
    }

    public void AddPendingVakuuBonusEnergy(int amount)
    {
        AssertMutable();
        if (amount <= 0)
            return;

        _pendingVakuuBonusEnergy += amount;
        UpdateDynamicVars();
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        if (Owner.Player is { } player)
        {
            EnsureMonsterDeckInitialized(player);
        }

        UpdateDynamicVars();
        return Task.CompletedTask;
    }

    public override async Task AfterEnergyReset(Player player)
    {
        if (player != Owner.Player || Owner.IsDead || CombatManager.Instance.IsOverOrEnding)
            return;
        if (_pendingVakuuBonusEnergy <= 0)
            return;

        int bonus = _pendingVakuuBonusEnergy;
        _pendingVakuuBonusEnergy = 0;
        UpdateDynamicVars();
        Flash();
        await PlayerCmd.GainEnergy(bonus, player);
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player && !Owner.IsDead && participants.Contains(Owner))
        {
            // Do NOT clear _lastMonsterPhaseRoundNumber here: Extra Turns (e.g. Pael's Eye)
            // keep the same RoundNumber and must skip re-entering Monster Phase.
            _isInMonsterPhase = false;
            _commandAttacksPlayedThisTurn = 0;
        }

        return Task.CompletedTask;
    }

    public override Task AfterAutoPrePlayPhaseEnteredLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || Owner.IsDead || CombatManager.Instance.IsOverOrEnding)
            return Task.CompletedTask;
        if (player.PlayerCombatState == null)
            return Task.CompletedTask;

        _turnCount++;

        if (_turnCount == 1 && CombatState != null && CombatState.Players.FirstOrDefault() == player)
        {
            Creature? firstHand = CombatState.Enemies.FirstOrDefault(static e => e.IsAlive && e.Monster is ThingsVakuuRemnant);
            if (firstHand != null)
            {
                TalkCmd.Play(new LocString("monsters", "THINGS_VAKUU_REMNANT.vakuuStartLine"), firstHand, VfxColor.Purple);
            }
        }

        if (LocalContext.IsMe(player))
        {
            Sts2VersionSeam.RefreshEndTurnButtonUi();
        }

        return Task.CompletedTask;
    }

    public override Task AfterAutoPostPlayPhaseEntered(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == Owner.Player && _isInMonsterPhase)
        {
            ExitMonsterPhaseAndRestoreVakuuPiles(player);
        }

        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnEndVeryEarly(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && _isInMonsterPhase && Owner.Player is { } player &&
            participants.Contains(Owner))
        {
            ExitMonsterPhaseAndRestoreVakuuPiles(player);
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
            _lastMonsterPhaseRoundNumber = -1;
        }

        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        if (Owner?.Player is { } player && _hasStashedPlayerPiles)
        {
            ExitMonsterPhaseAndRestoreVakuuPiles(player, commitBacklash: false);
        }

        _lastMonsterPhaseRoundNumber = -1;
        _commandAttacksPlayedThisTurn = 0;
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (oldOwner.Player is { } player && _hasStashedPlayerPiles)
        {
            ExitMonsterPhaseAndRestoreVakuuPiles(player, commitBacklash: false);
        }

        _lastMonsterPhaseRoundNumber = -1;
        _commandAttacksPlayedThisTurn = 0;
        return Task.CompletedTask;
    }

    protected override Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature == Owner && creature.Player is { } player && _hasStashedPlayerPiles)
        {
            ExitMonsterPhaseAndRestoreVakuuPiles(player, commitBacklash: false);
        }
        else if (creature.Monster is ThingsVakuuRemnant &&
                 _isInMonsterPhase &&
                 Owner?.Player is { } ownerPlayer &&
                 !Owner.IsDead)
        {
            if (CombatManager.Instance.IsOverOrEnding || !HasControllableHandForPlayer(ownerPlayer))
            {
                ExitMonsterPhaseAndRestoreVakuuPiles(ownerPlayer, commitBacklash: false);
                if (!CombatManager.Instance.IsOverOrEnding)
                {
                    Sts2VersionSeam.ResetEndTurnButtonForPhaseTransition(ownerPlayer);
                }
            }
            else
            {
                RefreshBoundOrFallbackHandIntent();
            }
        }

        return Task.CompletedTask;
    }

    private void EnsureMonsterDeckInitialized(Player player)
    {
        if (_monsterDeckInitialized || CombatState == null)
            return;

        List<ThingsVakuuCommandCard> deck =
        [
            // 14 Attacks (6 unique classes: 3+3+3+2+2+1 = 14 / 36 = 38.9%)
            CombatState.CreateCard<ThingsVakuuCasualSwipe>(player),
            CombatState.CreateCard<ThingsVakuuCasualSwipe>(player),
            CombatState.CreateCard<ThingsVakuuCasualSwipe>(player),
            CombatState.CreateCard<ThingsVakuuCardFlurry>(player),
            CombatState.CreateCard<ThingsVakuuCardFlurry>(player),
            CombatState.CreateCard<ThingsVakuuCardFlurry>(player),
            CombatState.CreateCard<ThingsVakuuDazeCascade>(player),
            CombatState.CreateCard<ThingsVakuuDazeCascade>(player),
            CombatState.CreateCard<ThingsVakuuDazeCascade>(player),
            CombatState.CreateCard<ThingsVakuuGuardedStrike>(player),
            CombatState.CreateCard<ThingsVakuuGuardedStrike>(player),
            CombatState.CreateCard<ThingsVakuuDeckSlam>(player),
            CombatState.CreateCard<ThingsVakuuDeckSlam>(player),
            CombatState.CreateCard<ThingsVakuuCardStorm>(player),
            // 12 Defense / Scaling / Debuff / Status Skills (x1 each)
            CombatState.CreateCard<ThingsVakuuStackedWall>(player),
            CombatState.CreateCard<ThingsVakuuFoldedBulwark>(player),
            CombatState.CreateCard<ThingsVakuuIronboundStack>(player),
            CombatState.CreateCard<ThingsVakuuSiphonVitality>(player),
            CombatState.CreateCard<ThingsVakuuThornedDeck>(player),
            CombatState.CreateCard<ThingsVakuuSealedWard>(player),
            CombatState.CreateCard<ThingsVakuuGildedBinding>(player),
            CombatState.CreateCard<ThingsVakuuDrawPower>(player),
            CombatState.CreateCard<ThingsVakuuForbiddenRitual>(player),
            CombatState.CreateCard<ThingsVakuuDemonWhisper>(player),
            CombatState.CreateCard<ThingsVakuuSlipBurns>(player),
            CombatState.CreateCard<ThingsVakuuInkMire>(player),
            // 10 Sabotage & Short/Long Trade-off Skills (x1 each; 2nd ThrottleFlow removed)
            CombatState.CreateCard<ThingsVakuuThrottleFlow>(player),
            CombatState.CreateCard<ThingsVakuuSlackGrip>(player),
            CombatState.CreateCard<ThingsVakuuExposeFlaw>(player),
            CombatState.CreateCard<ThingsVakuuFeedVakuu>(player),
            CombatState.CreateCard<ThingsVakuuLendEnergy>(player),
            CombatState.CreateCard<ThingsVakuuScorchedSurge>(player),
            CombatState.CreateCard<ThingsVakuuBrittleBastion>(player),
            CombatState.CreateCard<ThingsVakuuOverdrawSurge>(player),
            CombatState.CreateCard<ThingsVakuuCoiledRestraint>(player),
            CombatState.CreateCard<ThingsVakuuShatteredPact>(player),
        ];

        int playerCount = Math.Max(1, MultiplayerCompat.GetEffectivePlayerCount(CombatState));
        foreach (ThingsVakuuCommandCard card in deck)
        {
            card.ApplyCombatScaling(playerCount);
        }

        // Deterministically assign NetCombatCardDb IDs during BeforeCombatStart so multiplayer
        // host and clients agree on exact card IDs regardless of turn-1 player choice ordering.
        if (player.PlayerCombatState is { } pcs)
        {
            CardPile drawPile = pcs.DrawPile;
            foreach (ThingsVakuuCommandCard card in deck)
            {
                drawPile.AddInternal(card, -1, silent: true);
            }

            drawPile.InvokeContentsChanged();

            for (int i = deck.Count - 1; i >= 0; i--)
            {
                drawPile.RemoveInternal(deck[i], silent: true);
            }

            drawPile.InvokeContentsChanged();
        }

        ShuffleDeterministic(deck, player.RunState.Rng.Shuffle);

        _monsterStash.Clear();
        _monsterStash.Draw.AddRange(deck);
        _monsterDeckInitialized = true;
    }

    internal async Task EnterMonsterPhaseAsync(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || Owner.IsDead || CombatManager.Instance.IsOverOrEnding)
            return;
        if (player.PlayerCombatState is not { } pcs)
            return;
        ICombatState? combatState = CombatState ?? player.Creature.CombatState;
        if (combatState == null || !HasControllableHandForPlayer(player))
            return;

        EnsureMonsterDeckInitialized(player);

        if (_isInMonsterPhase || _lastMonsterPhaseRoundNumber == combatState.RoundNumber)
            return;

        Flash();
        _lastMonsterPhaseRoundNumber = combatState.RoundNumber;
        _commandAttacksPlayedThisTurn = 0;
        if (LocalContext.IsMe(player))
        {
            Sts2VersionSeam.CloseOpenCombatCardPileScreen();
        }

        // Stash the player's real combat piles untouched (including unplayed Burn / Ethereal / Retain cards).
        CaptureAndClearCombatPiles(pcs, _playerStash);
        _hasStashedPlayerPiles = true;

        // Swap Monster Command deck piles into PlayerCombatState.
        LoadSnapshotIntoCombatPiles(pcs, _monsterStash);
        _monsterStash.Clear();

        NotifyPileContentsChanged(pcs);

        _stashedPlayerEnergy = pcs.Energy;
        int energyThisTurn = NextTurnMonsterEnergy;
        _nextTurnMonsterEnergyDelta = 0;
        pcs.Energy = energyThisTurn;
        UpdateDynamicVars();

        _isInMonsterPhase = true;
        Sts2VersionSeam.SyncLocalCombatPilesAndHandUi(player);

        // Pass fromHandDraw: true so NoDrawPower (Battle Trance) or Fiddle never blocks Monster Command draw.
        await CardPileCmd.Draw(choiceContext, MonsterDrawCount, player, fromHandDraw: true);

        if (!CombatManager.Instance.IsOverOrEnding && !Owner.IsDead)
        {
            if (_isInMonsterPhase && !HasControllableHandForPlayer(player))
            {
                ExitMonsterPhaseAndRestoreVakuuPiles(player, commitBacklash: false);
            }
            else
            {
                RefreshBoundOrFallbackHandIntent();
            }

            Sts2VersionSeam.SyncLocalCombatPilesAndHandUi(player);
            if (pcs.Phase == PlayerTurnPhase.Play)
            {
                Sts2VersionSeam.ResetEndTurnButtonForPhaseTransition(player);
            }
            else if (LocalContext.IsMe(player))
            {
                Sts2VersionSeam.RefreshEndTurnButtonUi();
            }
        }
    }

    internal void ExitMonsterPhaseAndRestoreVakuuPiles(Player player, bool commitBacklash = true)
    {
        if (!_hasStashedPlayerPiles || player.PlayerCombatState is not { } pcs)
        {
            _isInMonsterPhase = false;
            return;
        }

        if (LocalContext.IsMe(player))
        {
            Sts2VersionSeam.CloseOpenCombatCardPileScreen();
        }

        // Snapshot Instinctive Backlash BEFORE discarding unplayed command cards and restoring player Energy.
        // Always include remaining unspent Energy when committing exit backlash.
        (int CountedAttacks, int CountedEnergy, int RemainingQuota, int Damage) committed = default;
        ThingsVakuuRemnant? backlashTarget = null;
        if (commitBacklash && _isInMonsterPhase && Owner != null && !Owner.IsDead && !CombatManager.Instance.IsOverOrEnding)
        {
            committed = ComputePendingBacklashBreakdown(includeEnergyWhileBlocked: true);
            if (committed.Damage > 0)
            {
                backlashTarget = ResolveBacklashTargetHand();
            }
        }

        // Discard remaining unplayed Monster Command cards into the monster discard pile,
        // and run EndOfTurnCleanup on Monster Command cards only; any non-command real cards
        // generated during Monster Phase (e.g. from card-generating potions) stay in their pile
        // and are routed into _playerStash so real cards are never trapped in _monsterStash.
        foreach (CardModel handCard in pcs.Hand.Cards.ToList())
        {
            if (handCard is ThingsVakuuCommandCard)
            {
                pcs.Hand.RemoveInternal(handCard, silent: true);
                pcs.DiscardPile.AddInternal(handCard, -1, silent: true);
            }
        }

        foreach (CardModel card in pcs.AllCards)
        {
            if (card is ThingsVakuuCommandCard)
            {
                card.EndOfTurnCleanup();
            }
        }

        CaptureAndPartitionCombatPiles(pcs, _monsterStash, _playerStash);
        LoadSnapshotIntoCombatPiles(pcs, _playerStash);
        _playerStash.Clear();

        pcs.Energy = _stashedPlayerEnergy;
        _stashedPlayerEnergy = 0;

        _hasStashedPlayerPiles = false;
        _isInMonsterPhase = false;

        // Commit AFTER _isInMonsterPhase = false so RebuildLiveIntent never double-counts pending preview.
        if (committed.Damage > 0 && backlashTarget != null)
        {
            backlashTarget.QueueInstinctBacklash(committed.Damage, committed.CountedAttacks, committed.CountedEnergy);
            Sts2VersionSeam.RefreshMonsterIntentsUi(backlashTarget.Creature);
        }
        else
        {
            RefreshBoundOrFallbackHandIntent();
        }

        NotifyPileContentsChanged(pcs);
        Sts2VersionSeam.SyncLocalCombatPilesAndHandUi(player);
    }

    private static void CaptureAndClearCombatPiles(PlayerCombatState pcs, PileSnapshot destination)
    {
        destination.Clear();
        MovePileToList(pcs.DrawPile, destination.Draw);
        MovePileToList(pcs.Hand, destination.Hand);
        MovePileToList(pcs.DiscardPile, destination.Discard);
        MovePileToList(pcs.ExhaustPile, destination.Exhaust);
    }

    private static void CaptureAndPartitionCombatPiles(
        PlayerCombatState pcs,
        PileSnapshot monsterDestination,
        PileSnapshot vakuuDestination)
    {
        monsterDestination.Clear();
        PartitionPileToLists(pcs.DrawPile, monsterDestination.Draw, vakuuDestination.Draw);
        PartitionPileToLists(pcs.Hand, monsterDestination.Hand, vakuuDestination.Hand);
        PartitionPileToLists(pcs.DiscardPile, monsterDestination.Discard, vakuuDestination.Discard);
        PartitionPileToLists(pcs.ExhaustPile, monsterDestination.Exhaust, vakuuDestination.Exhaust);
    }

    private static void PartitionPileToLists(
        CardPile pile,
        List<CardModel> monsterTarget,
        List<CardModel> vakuuTarget)
    {
        foreach (CardModel card in pile.Cards.ToList())
        {
            pile.RemoveInternal(card, silent: true);
            if (card is ThingsVakuuCommandCard)
            {
                monsterTarget.Add(card);
            }
            else
            {
                vakuuTarget.Add(card);
            }
        }
    }

    private static void LoadSnapshotIntoCombatPiles(PlayerCombatState pcs, PileSnapshot source)
    {
        AddListToPile(source.Draw, pcs.DrawPile);
        AddListToPile(source.Hand, pcs.Hand);
        AddListToPile(source.Discard, pcs.DiscardPile);
        AddListToPile(source.Exhaust, pcs.ExhaustPile);
    }

    private static void MovePileToList(CardPile pile, List<CardModel> target)
    {
        foreach (CardModel card in pile.Cards.ToList())
        {
            pile.RemoveInternal(card, silent: true);
            target.Add(card);
        }
    }

    private static void AddListToPile(List<CardModel> cards, CardPile pile)
    {
        foreach (CardModel card in cards)
        {
            if (card.HasBeenRemovedFromState)
                continue;
            if (!pile.Cards.Contains(card))
            {
                pile.AddInternal(card, -1, silent: true);
            }
        }
    }

    private static void NotifyPileContentsChanged(PlayerCombatState pcs)
    {
        pcs.DrawPile.InvokeContentsChanged();
        pcs.Hand.InvokeContentsChanged();
        pcs.DiscardPile.InvokeContentsChanged();
        pcs.ExhaustPile.InvokeContentsChanged();
    }

    private static void ShuffleDeterministic<T>(List<T> items, Rng rng)
    {
        for (int i = items.Count - 1; i > 0; i--)
        {
            int j = rng.NextInt(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        DynamicVars["MonsterEnergy"].BaseValue = NextTurnMonsterEnergy;
        DynamicVars["VakuuBonusEnergy"].BaseValue = _pendingVakuuBonusEnergy;
        DynamicVars["BacklashQuota"].BaseValue = BacklashAttackQuota;
        ICombatState? combatState = CombatState ?? Owner?.CombatState;
        DynamicVars["UnplayedAttackBacklash"].BaseValue = GetPerUnplayedAttackBacklash(combatState);
        DynamicVars["UnspentEnergyBacklash"].BaseValue = GetPerUnspentEnergyBacklash(combatState);
        InvokeDisplayAmountChanged();
    }
}
