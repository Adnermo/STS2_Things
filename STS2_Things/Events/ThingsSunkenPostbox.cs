using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Underdocks &amp; Act 3 Journey Railway dual-pool shared event: 「漂流邮筒 / The Sunken Postbox」.
/// Pure vanilla 2-option design:
/// - Multiplayer (&gt;= 2 players):
///   - EXCHANGE_BOTTLES: Every alive player with an eligible card picks 1 card; once all participants submit
///     via native PlayerChoiceSynchronizer, cards pass clockwise around the table, auto-upgrading cross-class cards.
///   - TAKE_SATCHEL: Everyone gains 50 Gold + 1 random out-of-combat potion (+35 Gold if potion procurement blocked).
/// - Single-player:
///   - SWAP_BOTTLE: Remove 1 chosen non-basic card to claim a concrete pre-rolled Upgraded cross-class Rare card.
///   - TAKE_SATCHEL: Gain 50 Gold + 1 random out-of-combat potion.
/// </summary>
public sealed class ThingsSunkenPostbox : ThingsEventModel
{
    public const int SatchelGold = 50;
    public const int PotionBlockedGoldFallback = 35;

    private static readonly ConditionalWeakTable<IRunState, PostboxRoomCoordinator> RoomCoordinators = new();

    private CardModel? _soloBottleCard;
    private bool _soloRolled;
    private bool _settling;
    private ExchangeRound? _activeRound;

    public override bool IsShared => true;

    public CardModel? SoloBottleCard => _soloBottleCard;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _activeRound = null;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _soloBottleCard = null;
        _soloRolled = false;
        _settling = false;
        _activeRound = null;
    }

    protected override void OnEventFinished()
    {
        base.OnEventFinished();
        if (!IsFinished)
            _activeRound?.AbortAndDetach();
        _activeRound = null;
    }

    internal static void OnRunCleanUp(RunManager runManager)
    {
        if (runManager.DebugOnlyGetState() is { } state &&
            RoomCoordinators.TryGetValue(state, out PostboxRoomCoordinator? coordinator))
        {
            coordinator.AbortActiveRound();
            RoomCoordinators.Remove(state);
        }
    }

    private static bool IsRunTearingDown(IRunState runState) =>
        RunManager.Instance is { } rm &&
        (rm.IsCleaningUp || !rm.IsInProgress || (rm.DebugOnlyGetState() is { } active && !ReferenceEquals(active, runState)));

    private static bool IsPeerInLobby(RunLobby lobby, ulong peerId)
    {
        foreach (RunLobbyPlayer connected in lobby.Players)
        {
            if (connected.id == peerId)
                return true;
        }

        return false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("SatchelGold", SatchelGold),
        new GoldVar("PotionFallbackGold", PotionBlockedGoldFallback),
        new StringVar("BottleCard"),
        new StringVar("ReceivedCard"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "SWAP_BOTTLE", "TAKE_SATCHEL");

    private static bool CanDonateMultiplayer(CardModel card) =>
        card.IsRemovable
        && card.Type is CardType.Attack or CardType.Skill or CardType.Power;

    private static bool CanSwapSinglePlayer(CardModel card) =>
        card.IsRemovable
        && card.Rarity != CardRarity.Basic
        && card.Type is CardType.Attack or CardType.Skill or CardType.Power;

    private static List<Player> GetMultiplayerEligiblePlayers(IRunState runState) =>
        runState.Players
            .Where(static p => !p.Creature.IsDead && p.Deck.Cards.Any(CanDonateMultiplayer))
            .ToList();

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        if (!isPreFinished)
            EnsureSoloOfferRolled();
        return Task.CompletedTask;
    }

    public override void CalculateVars()
    {
        if (Owner == null)
            return;
        EnsureSoloOfferRolled();
    }

    private void EnsureSoloOfferRolled()
    {
        if (Owner == null || EventOwner.RunState.Players.Count > 1)
            return;

        if (!_soloRolled)
        {
            _soloRolled = true;
            List<CardModel> candidates = [];
            foreach (CharacterModel character in ModelDb.AllCharacters)
            {
                if (character.Id == EventOwner.Character.Id)
                    continue;
                foreach (CardModel card in character.CardPool.GetUnlockedCards(
                             EventOwner.UnlockState,
                             EventOwner.RunState.CardMultiplayerConstraint))
                {
                    if (card.Rarity == CardRarity.Rare
                        && card.Type is CardType.Attack or CardType.Skill or CardType.Power)
                    {
                        candidates.Add(card);
                    }
                }
            }

            if (candidates.Count > 0 && Rng.NextItem(candidates) is { } picked)
            {
                CardModel created = EventOwner.RunState.CreateCard(picked, EventOwner);
                if (created.IsUpgradable)
                    CardCmd.Upgrade(created);
                _soloBottleCard = created;
            }
        }

        ((StringVar)DynamicVars["BottleCard"]).StringValue = _soloBottleCard?.Title ?? string.Empty;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool isMultiplayer = EventOwner.RunState.Players.Count > 1;
        EventOption takeSatchel = new(this, TakeSatchelAsync, InitialOptionKey("TAKE_SATCHEL"));

        if (isMultiplayer)
        {
            // Shared option lock state must be 100% identical across all peers.
            bool canExchange = GetMultiplayerEligiblePlayers(EventOwner.RunState).Count >= 2;
            EventOption exchange = new(
                this,
                canExchange ? ExchangeBottlesMultiplayerAsync : null,
                InitialOptionKey(canExchange ? "EXCHANGE_BOTTLES" : "EXCHANGE_BOTTLES_LOCKED"));
            return [exchange, takeSatchel];
        }

        EnsureSoloOfferRolled();
        bool canSwap = _soloBottleCard != null && EventOwner.Deck.Cards.Any(CanSwapSinglePlayer);
        IHoverTip[] cardTips = _soloBottleCard != null
            ? [HoverTipFactory.FromCard(_soloBottleCard)]
            : Array.Empty<IHoverTip>();
        EventOption swap = new(
            this,
            canSwap ? SwapBottleSoloAsync : null,
            InitialOptionKey(canSwap ? "SWAP_BOTTLE" : "SWAP_BOTTLE_LOCKED"),
            cardTips);
        return [swap, takeSatchel];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private async Task SwapBottleSoloAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (_soloBottleCard == null || !player.Deck.Cards.Any(CanSwapSinglePlayer))
        {
            _settling = false;
            SetEventState(InitialDescription, GenerateInitialOptions());
            return;
        }

        CardModel? removed = (await CardSelectCmd.FromDeckForRemoval(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.selectionPrompt"), 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            },
            CanSwapSinglePlayer)).FirstOrDefault();

        if (removed == null || player.Creature.IsDead || !player.Deck.Cards.Contains(removed))
        {
            _settling = false;
            if (player.Creature.IsDead)
                Finish("ABORTED");
            else
                SetEventState(InitialDescription, GenerateInitialOptions());
            return;
        }

        await CardPileCmd.RemoveFromDeck(removed);
        CardPileAddResult added = await CardPileCmd.Add(_soloBottleCard, PileType.Deck);
        CardCmd.PreviewCardPileAdd(added, 1.3f, CardPreviewStyle.EventLayout);
        ((StringVar)DynamicVars["ReceivedCard"]).StringValue = _soloBottleCard.Title;
        Finish("SWAP_BOTTLE");
    }

    private async Task ExchangeBottlesMultiplayerAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        IRunState runState = player.RunState;
        List<Player> eligible = GetMultiplayerEligiblePlayers(runState);
        int myIndex = eligible.IndexOf(player);
        if (eligible.Count < 2 || myIndex < 0)
        {
            Finish("EXCHANGE_SKIP");
            return;
        }

        PostboxRoomCoordinator coordinator = RoomCoordinators.GetValue(runState, static _ => new PostboxRoomCoordinator());
        ExchangeRound round = coordinator.GetOrCreateRound(runState.TotalFloor, eligible, player.NetId, this);
        _activeRound = round;

        CardModel? donated = null;
        bool submitted = false;
        bool roundAborted = false;
        try
        {
            (CardModel? picked, bool peerDisconnected, bool localAborted) = await SelectCardForExchangeAsync(player, round);
            if (localAborted || IsRunTearingDown(runState))
            {
                round.AbortAndDetach();
                submitted = true;
                return;
            }

            if (!peerDisconnected)
                donated = picked;

            PostboxSubmission? submission = donated != null
                ? new PostboxSubmission(player, donated, donated.CanonicalInstance, donated.CurrentUpgradeLevel)
                : null;
            Task<bool> waitTask = round.SubmitAndAwaitAllAsync(player.NetId, submission);
            submitted = true;
            roundAborted = !await waitTask;
        }
        catch (OperationCanceledException ex)
        {
            Log.Debug($"STS2_Things: Sunken Postbox card selection canceled for player {player.NetId}: {ex.Message}");
            if (IsRunTearingDown(runState))
            {
                round.AbortAndDetach();
                submitted = true;
                return;
            }

            Task<bool> waitTask = round.SubmitAndAwaitAllAsync(player.NetId, null);
            submitted = true;
            roundAborted = !await waitTask;
        }
        finally
        {
            if (!submitted)
            {
                // Release teammates waiting on the barrier if card selection throws unexpectedly.
                round.SubmitWithoutWaiting(player.NetId, null);
            }
        }

        await EnsureMainThreadAsync();
        if (IsRunTearingDown(runState))
            return;
        if (roundAborted)
        {
            _settling = false;
            _activeRound = null;
            if (!IsFinished && IsActiveInEventSynchronizer())
                SetEventState(InitialDescription, GenerateInitialOptions());
            return;
        }

        if (player.Creature.IsDead)
        {
            Finish("EXCHANGE_SKIP");
            return;
        }

        PostboxSubmission? incoming = round.ResolveIncomingFor(player.NetId);
        if (incoming != null)
        {
            if (donated != null && player.Deck.Cards.Contains(donated))
                await CardPileCmd.RemoveFromDeck(donated);

            CardModel received = runState.CreateCard(incoming.CanonicalCard, player);
            int targetUpgrades = incoming.UpgradeLevel;
            if (incoming.Donor.Character.Id != player.Character.Id)
                targetUpgrades = Math.Max(targetUpgrades, 1);

            for (int u = 0; u < targetUpgrades && received.IsUpgradable; u++)
                CardCmd.Upgrade(received);

            CardPileAddResult added = await CardPileCmd.Add(received, PileType.Deck);
            CardCmd.PreviewCardPileAdd(added, 1.3f, CardPreviewStyle.EventLayout);
            ((StringVar)DynamicVars["ReceivedCard"]).StringValue = received.Title;
            Finish("EXCHANGE_BOTTLES");
        }
        else
        {
            Finish("EXCHANGE_SKIP");
        }
    }

    private async Task<(CardModel? Card, bool PeerDisconnected, bool LocalAborted)> SelectCardForExchangeAsync(
        Player player,
        ExchangeRound round)
    {
        RunManager? runManager = RunManager.Instance;
        if (runManager != null && (runManager.IsCleaningUp || !runManager.IsInProgress))
            return (null, false, true);

        INetGameService? netService = runManager?.NetService;
        bool isLiveMultiplayer = netService != null && netService.Type.IsMultiplayer();
        bool isLocalPlayer = LocalContext.IsMe(player);

        if (isLiveMultiplayer)
        {
            if (!netService!.IsConnected)
                return (null, false, true);

            RunLobby? lobby = runManager?.RunLobby;
            if (lobby != null)
            {
                if (lobby.Players.Count == 0)
                    return (null, false, true);

                if (!isLocalPlayer && !IsPeerInLobby(lobby, player.NetId))
                    return (null, true, false);
            }
        }

        var prefs = new CardSelectorPrefs(L10NLookup($"{Id.Entry}.selectionPrompt"), 1)
        {
            Cancelable = false,
            RequireManualConfirmation = true,
        };
        Task<IEnumerable<CardModel>> selectTask = CardSelectCmd.FromDeckForRemoval(player, prefs, CanDonateMultiplayer);
        if (selectTask.IsCompleted)
        {
            IEnumerable<CardModel> immediate = await selectTask;
            return (immediate.FirstOrDefault(), false, false);
        }

        if (!isLiveMultiplayer)
        {
            Task abortTask = round.AbortedTask;
            Task winner = await Task.WhenAny(selectTask, abortTask);
            if (ReferenceEquals(winner, abortTask))
            {
                ObserveAbandonedSelection(selectTask, player.NetId);
                return (null, false, true);
            }

            IEnumerable<CardModel> completed = await selectTask;
            return (completed.FirstOrDefault(), false, false);
        }

        // For remote peers, race WaitForRemoteChoice against that peer disconnecting or local disconnect/teardown.
        // For the local player, NEVER abort on a remote peer disconnect so NDeckCardSelectScreen closes normally
        // without leaving a stale non-cancelable overlay on NOverlayStack.
        var cancelSource = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        RunLobby? liveLobby = runManager?.RunLobby;
        INetHostGameService? hostService = netService as INetHostGameService;
        ulong targetNetId = player.NetId;

        void OnLocalDisconnected(NetErrorInfo _) => cancelSource.TrySetResult(true);
        void OnLobbyLocalDisconnected() => cancelSource.TrySetResult(true);
        void OnRemoteDisconnected(ulong peerId)
        {
            if (peerId == targetNetId)
                cancelSource.TrySetResult(false);
        }
        void OnHostClientDisconnected(ulong peerId, NetErrorInfo _)
        {
            if (peerId == targetNetId)
                cancelSource.TrySetResult(false);
        }

        netService!.Disconnected += OnLocalDisconnected;
        if (!isLocalPlayer && hostService != null)
            hostService.ClientDisconnected += OnHostClientDisconnected;
        if (liveLobby != null)
        {
            liveLobby.LocalPlayerDisconnected += OnLobbyLocalDisconnected;
            if (!isLocalPlayer)
                liveLobby.RemotePlayerDisconnected += OnRemoteDisconnected;
        }

        try
        {
            if (IsRunTearingDown(player.RunState) || !netService.IsConnected || (liveLobby != null && liveLobby.Players.Count == 0))
            {
                cancelSource.TrySetResult(true);
            }
            else if (!isLocalPlayer && liveLobby != null && !IsPeerInLobby(liveLobby, targetNetId))
            {
                cancelSource.TrySetResult(false);
            }

            Task abortTask = round.AbortedTask;
            Task winner = await Task.WhenAny(selectTask, cancelSource.Task, abortTask);
            if (ReferenceEquals(winner, selectTask))
            {
                IEnumerable<CardModel> picked = await selectTask;
                return (picked.FirstOrDefault(), false, false);
            }

            ObserveAbandonedSelection(selectTask, targetNetId);
            bool isLocalAbort = ReferenceEquals(winner, abortTask) || await cancelSource.Task;
            return (null, !isLocalAbort, isLocalAbort);
        }
        finally
        {
            netService.Disconnected -= OnLocalDisconnected;
            if (!isLocalPlayer && hostService != null)
                hostService.ClientDisconnected -= OnHostClientDisconnected;
            if (liveLobby != null)
            {
                liveLobby.LocalPlayerDisconnected -= OnLobbyLocalDisconnected;
                if (!isLocalPlayer)
                    liveLobby.RemotePlayerDisconnected -= OnRemoteDisconnected;
            }
        }
    }

    private static void ObserveAbandonedSelection(Task<IEnumerable<CardModel>> task, ulong playerNetId)
    {
        _ = task.ContinueWith(
            t =>
            {
                if (t.Exception != null)
                {
                    Log.Debug(
                        $"STS2_Things: Suppressed exception from abandoned Sunken Postbox selection for player {playerNetId}: " +
                        $"{t.Exception.GetBaseException().Message}");
                }
            },
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
    }

    private async Task TakeSatchelAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        await PlayerCmd.GainGold(SatchelGold, player);
        PotionModel? potion = ThingsEventHelpers.TryCreateRandomPotionOutOfCombat(player, Rng)?.ToMutable();
        if (potion == null || !Hook.ShouldProcurePotion(player.RunState, player.Creature.CombatState, potion, player))
        {
            await PlayerCmd.GainGold(PotionBlockedGoldFallback, player);
        }
        else if (player.HasOpenPotionSlots)
        {
            await PotionCmd.TryToProcure(potion, player);
        }
        else
        {
            await RewardsCmd.OfferCustom(player, [new PotionReward(potion, player)]);
        }

        Finish("TAKE_SATCHEL");
    }

    private void Finish(string pageKey)
    {
        if (IsFinished)
            return;
        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }

    private sealed record PostboxSubmission(Player Donor, CardModel OriginalCard, CardModel CanonicalCard, int UpgradeLevel);

    private sealed class PostboxRoomCoordinator
    {
        private readonly object _gate = new();
        private int _floor = int.MinValue;
        private ExchangeRound? _round;

        public ExchangeRound GetOrCreateRound(
            int floor,
            IReadOnlyList<Player> eligible,
            ulong ownerNetId,
            ThingsSunkenPostbox eventInstance)
        {
            ExchangeRound? stale = null;
            ExchangeRound current;
            lock (_gate)
            {
                if (_round == null || _floor != floor || _round.IsCompleted || _round.HasDifferentEventInstance(ownerNetId, eventInstance))
                {
                    if (_round != null && !_round.IsCompleted)
                        stale = _round;
                    _floor = floor;
                    _round = new ExchangeRound(eligible.Select(static p => p.NetId).ToArray());
                }

                _round.BindEventInstance(ownerNetId, eventInstance);
                current = _round;
            }

            stale?.AbortAndDetach();
            return current;
        }

        public void AbortActiveRound()
        {
            ExchangeRound? active;
            lock (_gate)
            {
                active = _round;
                _round = null;
            }

            active?.AbortAndDetach();
        }
    }

    private sealed class ExchangeRound
    {
        private readonly object _gate = new();
        private readonly ulong[] _order;
        private readonly HashSet<ulong> _waitingParticipants;
        private readonly Dictionary<ulong, WeakReference<ThingsSunkenPostbox>> _boundEvents = new();
        private readonly Dictionary<ulong, PostboxSubmission?> _submissions = new();
        private readonly TaskCompletionSource<bool> _allSubmitted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _abortedSignal =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        private bool _completed;
        private bool _hooksAttached;
        private RunLobby? _runLobby;
        private INetGameService? _netService;
        private INetHostGameService? _hostService;

        public ExchangeRound(ulong[] participantOrder)
        {
            _order = participantOrder;
            _waitingParticipants = new HashSet<ulong>(participantOrder);
        }

        public bool HasDifferentEventInstance(ulong ownerNetId, ThingsSunkenPostbox instance)
        {
            return _boundEvents.TryGetValue(ownerNetId, out WeakReference<ThingsSunkenPostbox>? existing)
                && existing.TryGetTarget(out ThingsSunkenPostbox? target)
                && !ReferenceEquals(target, instance);
        }

        public void BindEventInstance(ulong ownerNetId, ThingsSunkenPostbox instance)
        {
            _boundEvents[ownerNetId] = new WeakReference<ThingsSunkenPostbox>(instance);
        }

        public bool IsCompleted => _allSubmitted.Task.IsCompleted;

        public Task AbortedTask => _abortedSignal.Task;

        public Task<bool> SubmitAndAwaitAllAsync(ulong playerNetId, PostboxSubmission? submission)
        {
            bool completed = false;
            RunLobby? lobbyToDetach = null;
            INetGameService? netToDetach = null;
            INetHostGameService? hostToDetach = null;
            bool needHooks = false;

            lock (_gate)
            {
                if (_completed)
                    return _allSubmitted.Task;

                _submissions[playerNetId] = submission;
                completed = TryCompleteLocked(out lobbyToDetach, out netToDetach, out hostToDetach);
                if (!completed)
                    needHooks = !_hooksAttached;
            }

            if (completed)
            {
                DetachHooks(lobbyToDetach, netToDetach, hostToDetach);
                _allSubmitted.TrySetResult(true);
            }
            else if (needHooks)
            {
                EnsureHooksAttached();
            }

            return _allSubmitted.Task;
        }

        public void SubmitWithoutWaiting(ulong playerNetId, PostboxSubmission? submission)
        {
            bool completed = false;
            RunLobby? lobbyToDetach = null;
            INetGameService? netToDetach = null;
            INetHostGameService? hostToDetach = null;

            lock (_gate)
            {
                if (_completed)
                    return;

                _submissions[playerNetId] = submission;
                completed = TryCompleteLocked(out lobbyToDetach, out netToDetach, out hostToDetach);
            }

            if (completed)
            {
                DetachHooks(lobbyToDetach, netToDetach, hostToDetach);
                _allSubmitted.TrySetResult(true);
            }
        }

        public void AbortAndDetach()
        {
            RunLobby? lobbyToDetach;
            INetGameService? netToDetach;
            INetHostGameService? hostToDetach;
            bool didAbort;

            lock (_gate)
            {
                didAbort = AbortLocked(out lobbyToDetach, out netToDetach, out hostToDetach);
            }

            if (didAbort)
            {
                DetachHooks(lobbyToDetach, netToDetach, hostToDetach);
                _abortedSignal.TrySetResult(true);
                _allSubmitted.TrySetResult(false);
            }
        }

        public PostboxSubmission? ResolveIncomingFor(ulong receiverNetId)
        {
            lock (_gate)
            {
                List<ulong> active = _order
                    .Where(id => _submissions.TryGetValue(id, out PostboxSubmission? sub) && sub != null)
                    .ToList();
                int idx = active.IndexOf(receiverNetId);
                if (idx < 0 || active.Count < 2)
                    return null;
                ulong donorId = active[(idx - 1 + active.Count) % active.Count];
                return _submissions[donorId];
            }
        }

        private void EnsureHooksAttached()
        {
            RunLobby? lobbyToAttach = null;
            INetGameService? netToAttach = null;
            INetHostGameService? hostToAttach = null;
            bool abortedBeforeAttach = false;

            lock (_gate)
            {
                if (_completed || _hooksAttached)
                    return;

                RunManager? runManager = RunManager.Instance;
                if (runManager != null && (runManager.IsCleaningUp || !runManager.IsInProgress))
                {
                    abortedBeforeAttach = AbortLocked(out _, out _, out _);
                }
                else
                {
                    INetGameService? netService = runManager?.NetService;
                    if (netService == null || !netService.Type.IsMultiplayer())
                        return;

                    if (!netService.IsConnected)
                    {
                        abortedBeforeAttach = AbortLocked(out _, out _, out _);
                    }
                    else
                    {
                        _hooksAttached = true;
                        _netService = netService;
                        netToAttach = netService;
                        if (netService is INetHostGameService hostService)
                        {
                            _hostService = hostService;
                            hostToAttach = hostService;
                        }

                        if (runManager?.RunLobby is { } lobby)
                        {
                            _runLobby = lobby;
                            lobbyToAttach = lobby;
                        }
                    }
                }
            }

            if (abortedBeforeAttach)
            {
                _abortedSignal.TrySetResult(true);
                _allSubmitted.TrySetResult(false);
                return;
            }

            if (netToAttach != null)
                netToAttach.Disconnected += OnLocalDisconnected;
            if (hostToAttach != null)
                hostToAttach.ClientDisconnected += OnHostClientDisconnected;
            if (lobbyToAttach != null)
            {
                lobbyToAttach.RemotePlayerDisconnected += OnRemotePlayerDisconnected;
                lobbyToAttach.LocalPlayerDisconnected += OnLobbyLocalDisconnected;
            }

            // Re-verify live connection and already-disconnected peers after subscribing so no disconnect is missed.
            bool completed = false;
            bool didAbort = false;
            bool detachJustAttached = false;
            RunLobby? lobbyToDetach = null;
            INetGameService? netToDetach = null;
            INetHostGameService? hostToDetach = null;

            lock (_gate)
            {
                if (_completed)
                {
                    detachJustAttached = true;
                }
                else if (netToAttach != null && !netToAttach.IsConnected)
                {
                    didAbort = AbortLocked(out lobbyToDetach, out netToDetach, out hostToDetach);
                }
                else if (lobbyToAttach != null)
                {
                    if (lobbyToAttach.Players.Count == 0)
                    {
                        didAbort = AbortLocked(out lobbyToDetach, out netToDetach, out hostToDetach);
                    }
                    else
                    {
                        HashSet<ulong> connectedIds = [];
                        foreach (RunLobbyPlayer connected in lobbyToAttach.Players)
                            connectedIds.Add(connected.id);

                        _waitingParticipants.RemoveWhere(id => !connectedIds.Contains(id));
                        completed = TryCompleteLocked(out lobbyToDetach, out netToDetach, out hostToDetach);
                    }
                }
            }

            if (detachJustAttached)
            {
                DetachHooks(lobbyToAttach, netToAttach, hostToAttach);
            }
            else if (didAbort)
            {
                DetachHooks(lobbyToDetach, netToDetach, hostToDetach);
                _abortedSignal.TrySetResult(true);
                _allSubmitted.TrySetResult(false);
            }
            else if (completed)
            {
                DetachHooks(lobbyToDetach, netToDetach, hostToDetach);
                _allSubmitted.TrySetResult(true);
            }
        }

        private void OnRemotePlayerDisconnected(ulong peerId) => HandlePeerDisconnected(peerId);

        private void OnHostClientDisconnected(ulong peerId, NetErrorInfo _) => HandlePeerDisconnected(peerId);

        private void OnLocalDisconnected(NetErrorInfo _) => AbortAndDetach();

        private void OnLobbyLocalDisconnected() => AbortAndDetach();

        private void HandlePeerDisconnected(ulong peerId)
        {
            bool completed = false;
            RunLobby? lobbyToDetach = null;
            INetGameService? netToDetach = null;
            INetHostGameService? hostToDetach = null;

            lock (_gate)
            {
                if (_completed || !_waitingParticipants.Remove(peerId))
                    return;

                completed = TryCompleteLocked(out lobbyToDetach, out netToDetach, out hostToDetach);
            }

            if (completed)
            {
                DetachHooks(lobbyToDetach, netToDetach, hostToDetach);
                _allSubmitted.TrySetResult(true);
            }
        }

        private bool TryCompleteLocked(
            out RunLobby? lobbyToDetach,
            out INetGameService? netToDetach,
            out INetHostGameService? hostToDetach)
        {
            if (_completed || _submissions.Count == 0 || !_waitingParticipants.All(_submissions.ContainsKey))
            {
                lobbyToDetach = null;
                netToDetach = null;
                hostToDetach = null;
                return false;
            }

            _completed = true;
            TakeHooksLocked(out lobbyToDetach, out netToDetach, out hostToDetach);
            return true;
        }

        private bool AbortLocked(
            out RunLobby? lobbyToDetach,
            out INetGameService? netToDetach,
            out INetHostGameService? hostToDetach)
        {
            if (_completed)
            {
                lobbyToDetach = null;
                netToDetach = null;
                hostToDetach = null;
                return false;
            }

            _completed = true;
            TakeHooksLocked(out lobbyToDetach, out netToDetach, out hostToDetach);
            return true;
        }

        private void TakeHooksLocked(
            out RunLobby? lobbyToDetach,
            out INetGameService? netToDetach,
            out INetHostGameService? hostToDetach)
        {
            lobbyToDetach = _runLobby;
            netToDetach = _netService;
            hostToDetach = _hostService;
            _runLobby = null;
            _netService = null;
            _hostService = null;
        }

        private void DetachHooks(RunLobby? lobby, INetGameService? netService, INetHostGameService? hostService)
        {
            if (lobby != null)
            {
                lobby.RemotePlayerDisconnected -= OnRemotePlayerDisconnected;
                lobby.LocalPlayerDisconnected -= OnLobbyLocalDisconnected;
            }

            if (hostService != null)
                hostService.ClientDisconnected -= OnHostClientDisconnected;

            if (netService != null)
                netService.Disconnected -= OnLocalDisconnected;
        }
    }
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.CleanUp))]
internal static class ThingsSunkenPostboxRunCleanUpPatch
{
    private static void Prefix(RunManager __instance)
        => ThingsSunkenPostbox.OnRunCleanUp(__instance);
}
