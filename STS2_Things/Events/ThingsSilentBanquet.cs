using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// All-Act multiplayer-exclusive secret Prisoner's Dilemma event: 「沉默分饼桌 / The Silent Banquet」.
/// Uses <c>IsShared =&gt; false</c> so teammates NEVER see each other's live selection icons.
/// Every alive player's choice arrives on all peers via native <c>OptionIndexChosenMessage</c>;
/// a room-scoped barrier holds early choosers on a suspenseful waiting page (with 1 locked option
/// so <see cref="EventModel.IsFinished"/> remains false) until every alive player has chosen,
/// then simultaneously settles and reveals the full table ledger deterministically on every peer:
/// - 0 betrayers (Harmony): every player gains 1 Uncommon Relic (fallback +100g) + 60 Gold.
/// - 1 betrayer (Solo Betrayal): the lone betrayer steals 1 Rare Relic (fallback +150g) + 150 Gold;
///   honest players receive 15 Gold consolation.
/// - >= 2 betrayers (Table Flipped): every betrayer receives 0 Gold + vanilla <see cref="Shame"/> curse;
///   honest players steadily claim 90 Gold.
/// </summary>
public sealed class ThingsSilentBanquet : ThingsEventModel
{
    public const int HarmonyGold = 60;
    public const int SoloBetrayerGold = 150;
    public const int VictimGold = 15;
    public const int ClashHonestGold = 90;
    public const int UncommonFallbackGold = 100;
    public const int RareFallbackGold = 150;

    public enum BanquetChoice
    {
        Cooperate,
        Betray,
    }

    private static readonly ConditionalWeakTable<IRunState, BanquetRoomCoordinator> RoomCoordinators = new();

    private bool _settling;
    private BanquetChoice? _localChoice;
    private string _resolvedOutcomeKey = string.Empty;
    private BanquetRound? _activeRound;

    public override bool IsShared => false;

    public BanquetChoice? ChosenAction => _localChoice;

    public string ResolvedOutcomeKey => _resolvedOutcomeKey;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _activeRound = null;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
        _localChoice = null;
        _resolvedOutcomeKey = string.Empty;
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
            RoomCoordinators.TryGetValue(state, out BanquetRoomCoordinator? coordinator))
        {
            coordinator.AbortActiveRound();
            RoomCoordinators.Remove(state);
        }
    }

    private static bool IsRunTearingDown(IRunState runState) =>
        RunManager.Instance is { } rm &&
        (rm.IsCleaningUp || !rm.IsInProgress || (rm.DebugOnlyGetState() is { } active && !ReferenceEquals(active, runState)));

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("HarmonyGold", HarmonyGold),
        new GoldVar("BetrayGold", SoloBetrayerGold),
        new GoldVar("VictimGold", VictimGold),
        new GoldVar("HonestGold", ClashHonestGold),
        new StringVar("Ledger"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Count > 1
        && runState.Players.Count(static player => !player.Creature.IsDead) >= 2;

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "COOPERATE", "BETRAY");

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        new EventOption(this, () => SubmitChoiceAsync(BanquetChoice.Cooperate), InitialOptionKey("COOPERATE")),
        new EventOption(
            this,
            () => SubmitChoiceAsync(BanquetChoice.Betray),
            InitialOptionKey("BETRAY"),
            HoverTipFactory.FromCardWithCardHoverTips<Shame>()),
    ];

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private async Task SubmitChoiceAsync(BanquetChoice choice)
    {
        if (!BeginSettlement())
            return;

        _localChoice = choice;
        Player player = EventOwner;
        IRunState runState = player.RunState;
        List<Player> alivePlayers = runState.Players
            .Where(static p => !p.Creature.IsDead)
            .ToList();

        if (alivePlayers.Count < 2)
        {
            await PlayerCmd.GainGold(HarmonyGold, player);
            _resolvedOutcomeKey = "REVEAL_HARMONY";
            ((StringVar)DynamicVars["Ledger"]).StringValue = FormatSingleEntry(player, FindSlotIndex(player, runState.Players), runState.Players, choice);
            Finish(_resolvedOutcomeKey);
            return;
        }

        BanquetRoomCoordinator coordinator = RoomCoordinators.GetOrCreateValue(runState);
        int roomKey = runState.CurrentActIndex * 10000 + runState.TotalFloor;
        BanquetRound round = coordinator.GetOrCreateRound(roomKey, alivePlayers, player.NetId, this);
        _activeRound = round;

        Task<BanquetRoundResult> waitTask = round.SubmitAndAwaitAllAsync(player.NetId, choice);
        if (!waitTask.IsCompleted)
        {
            // Keep IsFinished == false by presenting 1 locked suspense option while teammates pick secretly.
            LocString waitingDesc = L10NLookup($"{Id.Entry}.pages.WAITING.description");
            DynamicVars.AddTo(waitingDesc);
            SetEventState(
                waitingDesc,
                [new EventOption(this, null, $"{Id.Entry}.pages.WAITING.options.WAIT_LOCKED")]);
        }

        BanquetRoundResult roundResult = await waitTask;
        await EnsureMainThreadAsync();
        if (IsRunTearingDown(runState))
            return;
        if (roundResult.IsAborted)
        {
            _settling = false;
            _localChoice = null;
            _activeRound = null;
            if (!IsFinished && IsActiveInEventSynchronizer())
            {
                LocString desc = InitialDescription;
                DynamicVars.AddTo(desc);
                SetEventState(desc, GenerateInitialOptions());
            }
            return;
        }

        IReadOnlyDictionary<ulong, BanquetChoice> allChoices = roundResult.Choices;
        int betrayerCount = allChoices.Values.Count(static c => c == BanquetChoice.Betray);
        ((StringVar)DynamicVars["Ledger"]).StringValue = BuildLedger(alivePlayers, runState.Players, allChoices);

        if (betrayerCount == 0)
        {
            await GrantRelicOrGoldAsync(player, RelicRarity.Uncommon, UncommonFallbackGold);
            await PlayerCmd.GainGold(HarmonyGold, player);
            _resolvedOutcomeKey = "REVEAL_HARMONY";
        }
        else if (betrayerCount == 1)
        {
            if (choice == BanquetChoice.Betray)
            {
                await GrantRelicOrGoldAsync(player, RelicRarity.Rare, RareFallbackGold);
                await PlayerCmd.GainGold(SoloBetrayerGold, player);
                _resolvedOutcomeKey = "REVEAL_BETRAYER_WIN";
            }
            else
            {
                await PlayerCmd.GainGold(VictimGold, player);
                _resolvedOutcomeKey = "REVEAL_VICTIM";
            }
        }
        else
        {
            if (choice == BanquetChoice.Betray)
            {
                await CardPileCmd.AddCurseToDeck<Shame>(player);
                _resolvedOutcomeKey = "REVEAL_CLASH_BETRAYER";
            }
            else
            {
                await PlayerCmd.GainGold(ClashHonestGold, player);
                _resolvedOutcomeKey = "REVEAL_CLASH_HONEST";
            }
        }

        Finish(_resolvedOutcomeKey);
    }

    private static async Task GrantRelicOrGoldAsync(Player player, RelicRarity rarity, int fallbackGold)
    {
        RelicModel pulled = RelicFactory.PullNextRelicFromFront(
            player,
            rarity,
            candidate => player.Relics.All(owned => owned.Id != candidate.Id));
        if (pulled is Circlet)
            await PlayerCmd.GainGold(fallbackGold, player);
        else
            await RelicCmd.Obtain(pulled.ToMutable(), player);
    }

    private string BuildLedger(
        IReadOnlyList<Player> alivePlayers,
        IReadOnlyList<Player> allPlayers,
        IReadOnlyDictionary<ulong, BanquetChoice> choices)
    {
        string separator = L10NLookup($"{Id.Entry}.ledger.SEPARATOR").GetFormattedText();
        List<string> lines = [];
        for (int i = 0; i < alivePlayers.Count; i++)
        {
            Player p = alivePlayers[i];
            if (!choices.TryGetValue(p.NetId, out BanquetChoice recorded))
                continue;

            int slotIndex = FindSlotIndex(p, allPlayers);
            lines.Add(FormatSingleEntry(p, slotIndex, allPlayers, recorded));
        }

        return string.Join(separator, lines);
    }

    private static int FindSlotIndex(Player player, IReadOnlyList<Player> allPlayers)
    {
        for (int s = 0; s < allPlayers.Count; s++)
        {
            if (allPlayers[s].NetId == player.NetId)
                return s;
        }

        return 0;
    }

    private string FormatSingleEntry(Player player, int slotIndex, IReadOnlyList<Player> allPlayers, BanquetChoice choice)
    {
        string charName = player.Character.Title.GetFormattedText();
        bool duplicateClass = allPlayers.Count(p => p.Character.Id == player.Character.Id) > 1;
        string displayName = duplicateClass ? $"{charName} #{slotIndex + 1}" : charName;

        string choiceKey = choice == BanquetChoice.Cooperate ? "COOPERATE" : "BETRAY";
        LocString entry = L10NLookup($"{Id.Entry}.ledger.{choiceKey}");
        entry.Add(new StringVar("Player", displayName));
        return entry.GetFormattedText();
    }

    private void Finish(string pageKey)
    {
        if (IsFinished)
            return;
        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }

    private readonly record struct BanquetRoundResult(bool IsAborted, IReadOnlyDictionary<ulong, BanquetChoice> Choices);

    private sealed class BanquetRoomCoordinator
    {
        private readonly object _gate = new();
        private int _roomKey = int.MinValue;
        private BanquetRound? _round;

        public BanquetRound GetOrCreateRound(
            int roomKey,
            IReadOnlyList<Player> alivePlayers,
            ulong ownerNetId,
            ThingsSilentBanquet eventInstance)
        {
            BanquetRound? stale = null;
            BanquetRound current;
            lock (_gate)
            {
                if (_round == null || _roomKey != roomKey || _round.IsCompleted || _round.HasDifferentEventInstance(ownerNetId, eventInstance))
                {
                    if (_round != null && !_round.IsCompleted)
                        stale = _round;
                    _roomKey = roomKey;
                    _round = new BanquetRound(alivePlayers.Select(static p => p.NetId).ToArray());
                }

                _round.BindEventInstance(ownerNetId, eventInstance);
                current = _round;
            }

            stale?.AbortAndDetach();
            return current;
        }

        public void AbortActiveRound()
        {
            BanquetRound? active;
            lock (_gate)
            {
                active = _round;
                _round = null;
            }

            active?.AbortAndDetach();
        }
    }

    private sealed class BanquetRound
    {
        private static readonly IReadOnlyDictionary<ulong, BanquetChoice> EmptyChoices = new Dictionary<ulong, BanquetChoice>();

        private readonly object _gate = new();
        private readonly HashSet<ulong> _waitingParticipants;
        private readonly Dictionary<ulong, WeakReference<ThingsSilentBanquet>> _boundEvents = new();
        private readonly Dictionary<ulong, BanquetChoice> _choices = new();
        private readonly TaskCompletionSource<BanquetRoundResult> _allSubmitted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        private bool _completed;
        private bool _hooksAttached;
        private RunLobby? _runLobby;
        private INetGameService? _netService;
        private INetHostGameService? _hostService;

        public BanquetRound(ulong[] participants)
        {
            _waitingParticipants = new HashSet<ulong>(participants);
        }

        public bool HasDifferentEventInstance(ulong ownerNetId, ThingsSilentBanquet instance)
        {
            return _boundEvents.TryGetValue(ownerNetId, out WeakReference<ThingsSilentBanquet>? existing)
                && existing.TryGetTarget(out ThingsSilentBanquet? target)
                && !ReferenceEquals(target, instance);
        }

        public void BindEventInstance(ulong ownerNetId, ThingsSilentBanquet instance)
        {
            _boundEvents[ownerNetId] = new WeakReference<ThingsSilentBanquet>(instance);
        }

        public bool IsCompleted => _allSubmitted.Task.IsCompleted;

        public Task<BanquetRoundResult> SubmitAndAwaitAllAsync(ulong netId, BanquetChoice choice)
        {
            Dictionary<ulong, BanquetChoice>? snapshot = null;
            RunLobby? lobbyToDetach = null;
            INetGameService? netToDetach = null;
            INetHostGameService? hostToDetach = null;
            bool needHooks = false;

            lock (_gate)
            {
                if (_completed)
                    return _allSubmitted.Task;

                _choices[netId] = choice;
                if (!TryCompleteLocked(out snapshot, out lobbyToDetach, out netToDetach, out hostToDetach))
                    needHooks = !_hooksAttached;
            }

            if (snapshot != null)
            {
                DetachHooks(lobbyToDetach, netToDetach, hostToDetach);
                _allSubmitted.TrySetResult(new BanquetRoundResult(false, snapshot));
            }
            else if (needHooks)
            {
                EnsureHooksAttached();
            }

            return _allSubmitted.Task;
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
                _allSubmitted.TrySetResult(new BanquetRoundResult(true, EmptyChoices));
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
                _allSubmitted.TrySetResult(new BanquetRoundResult(true, EmptyChoices));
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
            Dictionary<ulong, BanquetChoice>? snapshot = null;
            RunLobby? lobbyToDetach = null;
            INetGameService? netToDetach = null;
            INetHostGameService? hostToDetach = null;
            bool didAbort = false;
            bool detachJustAttached = false;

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
                        TryCompleteLocked(out snapshot, out lobbyToDetach, out netToDetach, out hostToDetach);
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
                _allSubmitted.TrySetResult(new BanquetRoundResult(true, EmptyChoices));
            }
            else if (snapshot != null)
            {
                DetachHooks(lobbyToDetach, netToDetach, hostToDetach);
                _allSubmitted.TrySetResult(new BanquetRoundResult(false, snapshot));
            }
        }

        private void OnRemotePlayerDisconnected(ulong peerId) => HandlePeerDisconnected(peerId);

        private void OnHostClientDisconnected(ulong peerId, NetErrorInfo _) => HandlePeerDisconnected(peerId);

        private void OnLocalDisconnected(NetErrorInfo _) => AbortAndDetach();

        private void OnLobbyLocalDisconnected() => AbortAndDetach();

        private void HandlePeerDisconnected(ulong peerId)
        {
            Dictionary<ulong, BanquetChoice>? snapshot = null;
            RunLobby? lobbyToDetach = null;
            INetGameService? netToDetach = null;
            INetHostGameService? hostToDetach = null;

            lock (_gate)
            {
                if (_completed || !_waitingParticipants.Remove(peerId))
                    return;

                TryCompleteLocked(out snapshot, out lobbyToDetach, out netToDetach, out hostToDetach);
            }

            if (snapshot != null)
            {
                DetachHooks(lobbyToDetach, netToDetach, hostToDetach);
                _allSubmitted.TrySetResult(new BanquetRoundResult(false, snapshot));
            }
        }

        private bool TryCompleteLocked(
            out Dictionary<ulong, BanquetChoice>? snapshot,
            out RunLobby? lobbyToDetach,
            out INetGameService? netToDetach,
            out INetHostGameService? hostToDetach)
        {
            if (_completed || _choices.Count == 0 || !_waitingParticipants.All(_choices.ContainsKey))
            {
                snapshot = null;
                lobbyToDetach = null;
                netToDetach = null;
                hostToDetach = null;
                return false;
            }

            _completed = true;
            snapshot = new Dictionary<ulong, BanquetChoice>(_choices);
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
internal static class ThingsSilentBanquetRunCleanUpPatch
{
    private static void Prefix(RunManager __instance)
        => ThingsSilentBanquet.OnRunCleanUp(__instance);
}
