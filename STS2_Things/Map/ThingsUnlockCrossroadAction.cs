using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Actions;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Things.Config;
using STS2_Things.Modifiers;
using STS2_Things.Platform;

namespace STS2_Things.Map;

public enum CrossroadPurchaseResult
{
    Purchased,
    AlreadyOpen,
    Stale,
    NotAtRoad,
    InsufficientGold,
    DisabledInMultiplayerShop,
}

public enum CrossroadRejectReason : byte
{
    None = 0,
    AlreadyOpen = 1,
    Stale = 2,
    NotAtRoad = 3,
    InsufficientGold = 4,
    GoldChanged = 5,
    ShopVoteRequired = 6,
    ProposalAlreadyActive = 7,
    Declined = 8,
    ProposerCancelled = 9,
    TimedOut = 10,
    RoomChanged = 11,
    CombatStarted = 12,
    CombatInProgress = 13,
    Transitioning = 14,
    PlayerRejoined = 15,
    NoPlayers = 16,
    LocalBusy = 17,
    NotRequiredPayer = 18,
    Disconnected = 19,
}

public static class Crossroads
{
    private static readonly ConditionalWeakTable<RunState, ThingsCrossroads> Ledgers = new();
    private static readonly ConditionalWeakTable<SerializableRun, SerializableModifier> SerializedLedgers = new();

    private static readonly FieldInfo? RewardStatesField =
        AccessTools.Field(typeof(RewardsSetSynchronizer), "_rewardStates");

    private static FieldInfo? _bufferedMessagesField;
    private static bool _bufferedMessagesFieldResolved;

    // Internal testability hooks for headless multi-peer / race probes.
    internal static Func<IRunState, IEnumerable<ulong>?>? ConnectedPeerIdsOverride { get; set; }
    internal static Func<IRunState, CrossroadRejectReason?>? CanEnqueueNowOverride { get; set; }
    internal static Func<IRunState, bool>? FakeMerchantFightOverride { get; set; }
    internal static Func<IRunState, IReadOnlyList<Player>, bool>? HasBufferedRewardsOverride { get; set; }
    internal static int RewardWaitTimeoutMs { get; set; } = 3000;
    internal static int RewardWaitPollMs { get; set; } = 50;

    public static event Action<IRunState>? Changed;

    internal static void ResetTestOverrides()
    {
        ConnectedPeerIdsOverride = null;
        CanEnqueueNowOverride = null;
        FakeMerchantFightOverride = null;
        HasBufferedRewardsOverride = null;
        RewardWaitTimeoutMs = 3000;
        RewardWaitPollMs = 50;
    }

    public static ThingsCrossroads? Ledger(IRunState run) =>
        run is RunState state && Ledgers.TryGetValue(state, out var attached)
            ? attached
            : run.Modifiers.OfType<ThingsCrossroads>().FirstOrDefault();

    internal static void Attach(RunState run, ThingsCrossroads ledger)
    {
        ledger.Bind(run);
        Ledgers.AddOrUpdate(run, ledger);
    }

    internal static bool IsLedgerId(ModelId? id) =>
        id != null &&
        string.Equals(id.Category, "MODIFIER", StringComparison.Ordinal) &&
        string.Equals(id.Entry, "THINGS_CROSSROADS", StringComparison.Ordinal);

    internal static void SetSerializedLedger(SerializableRun save, SerializableModifier ledger) =>
        SerializedLedgers.AddOrUpdate(save, ledger);

    internal static bool TryGetSerializedLedger(SerializableRun save, out SerializableModifier? ledger) =>
        SerializedLedgers.TryGetValue(save, out ledger);

    internal static SerializableModifier? ExtractSerializedLedger(SerializableRun? save)
    {
        if (save?.Modifiers == null) return null;
        SerializableModifier? extracted = save.Modifiers.FirstOrDefault(m => IsLedgerId(m.Id));
        if (extracted != null)
        {
            SerializedLedgers.AddOrUpdate(save, extracted);
            save.Modifiers.RemoveAll(m => IsLedgerId(m.Id));
            return extracted;
        }

        return SerializedLedgers.TryGetValue(save, out var existing) ? existing : null;
    }

    internal static SerializableModifier AnonymizeSerializedLedger(SerializableModifier ledger)
    {
        if (ledger.Props?.strings is not { Count: > 0 } strings)
            return ledger;

        List<SavedProperties.SavedProperty<string>>? updated = null;
        for (int i = 0; i < strings.Count; i++)
        {
            var entry = strings[i];
            if (!string.Equals(entry.name, nameof(ThingsCrossroads.Data), StringComparison.Ordinal) ||
                string.IsNullOrEmpty(entry.value))
                continue;

            string rewritten = Regex.Replace(
                entry.value,
                "\"Payer\":(\\d+)",
                static m => ulong.TryParse(m.Groups[1].Value, CultureInfo.InvariantCulture, out ulong payer) && payer != 0
                    ? "\"Payer\":" + IdAnonymizer.Anonymize(payer).ToString(CultureInfo.InvariantCulture)
                    : m.Value);
            if (!string.Equals(rewritten, entry.value, StringComparison.Ordinal))
            {
                updated ??= [.. strings];
                updated[i] = new SavedProperties.SavedProperty<string>(entry.name, rewritten);
            }
        }

        if (updated == null)
            return ledger;

        return new SerializableModifier
        {
            Id = ledger.Id,
            Props = new SavedProperties
            {
                ints = ledger.Props.ints,
                bools = ledger.Props.bools,
                strings = updated,
                intArrays = ledger.Props.intArrays,
                modelIds = ledger.Props.modelIds,
                cards = ledger.Props.cards,
                cardArrays = ledger.Props.cardArrays,
            },
        };
    }

    public static bool TryResolveHistoryIndex(IRunState run, MapLocation location, out int historyIndex)
    {
        if (location.coord is not { } coord || location.actIndex < 0)
        {
            historyIndex = -1;
            return false;
        }

        int? ledgerIndex = Ledger(run)?.HistoryIndex(location);
        if (ledgerIndex.HasValue)
        {
            historyIndex = ledgerIndex.Value;
            return true;
        }

        if (location.actIndex == run.CurrentActIndex && run is RunState runState)
        {
            IReadOnlyList<MapCoord> visited = runState.VisitedMapCoords;
            for (int i = 0; i < visited.Count; i++)
            {
                if (visited[i] == coord)
                {
                    historyIndex = i;
                    return true;
                }
            }
        }

        historyIndex = -1;
        return false;
    }

    public static bool TryComputeFloorNumber(IRunState run, MapLocation location, out int floorNumber)
    {
        if (TryResolveHistoryIndex(run, location, out int historyIndex))
        {
            int priorFloors = 0;
            int priorActCount = Math.Min(location.actIndex, run.MapPointHistory.Count);
            for (int i = 0; i < priorActCount; i++)
                priorFloors += run.MapPointHistory[i].Count;
            floorNumber = priorFloors + historyIndex + 1;
            return true;
        }

        floorNumber = 0;
        return false;
    }

    public static bool IsMerchantRoom(AbstractRoom? room) =>
        room is MerchantRoom or EventRoom { CanonicalEvent: FakeMerchant };

    public static bool IsFakeMerchantFightStarted(IRunState? run)
    {
        if (run == null || run.CurrentRoom is not EventRoom { CanonicalEvent: FakeMerchant })
            return false;

        if (FakeMerchantFightOverride is { } overrideFn)
            return overrideFn(run);

        EventSynchronizer? eventSync = RunManager.Instance?.EventSynchronizer;
        if (eventSync?.Events == null)
            return false;

        foreach (EventModel evt in eventSync.Events)
        {
            if (evt is FakeMerchant { StartedFight: true })
                return true;
        }

        return false;
    }

    /// <summary>
    /// True when the party is in a multiplayer shop (<see cref="MerchantRoom"/> or <see cref="FakeMerchant"/>),
    /// where crossroad unlocks must go through the Host-coordinated 2-phase commit vote protocol so local
    /// merchant purchases cannot race with <c>ActionQueueSynchronizer</c>.
    /// </summary>
    public static bool RequiresMultiplayerShopVote(IRunState? run) =>
        run is { Players.Count: > 1 } && IsMerchantRoom(run.CurrentRoom);

    /// <summary>
    /// True when a direct, unvoted crossroad purchase is disallowed in the current room.
    /// Multiplayer shops require a verified 2-phase commit vote (<see cref="RequiresMultiplayerShopVote"/>).
    /// </summary>
    public static bool IsPurchaseBlockedInCurrentRoom(IRunState? run) =>
        RequiresMultiplayerShopVote(run);

    /// <summary>
    /// True when the local player may initiate a crossroad unlock (instant in solo/non-shop rooms,
    /// or via 2-phase commit vote in multiplayer non-Blitz shops without an active FakeMerchant fight).
    /// </summary>
    public static bool CanPurchase(IRunState? run) =>
        run != null && !Sts2VersionSeam.IsBlitz(run) && !IsFakeMerchantFightStarted(run);

    public static bool CanEnqueueNow(IRunState? run, out CrossroadRejectReason reason) =>
        CanEnqueueNow(run, out reason, synchronizer: null);

    internal static bool CanEnqueueNow(
        IRunState? run,
        out CrossroadRejectReason reason,
        ActionQueueSynchronizer? synchronizer)
    {
        if (run == null || Sts2VersionSeam.IsBlitz(run))
        {
            reason = CrossroadRejectReason.Stale;
            return false;
        }

        if (CanEnqueueNowOverride is { } overrideFn && overrideFn(run) is { } forcedReason)
        {
            reason = forcedReason;
            return forcedReason == CrossroadRejectReason.None;
        }

        if (CombatManager.Instance is { } combat && (combat.IsInProgress || combat.IsStarting))
        {
            reason = CrossroadRejectReason.CombatInProgress;
            return false;
        }

        if (IsFakeMerchantFightStarted(run))
        {
            reason = CrossroadRejectReason.CombatStarted;
            return false;
        }

        RunManager? runManager = RunManager.Instance;
        if (runManager != null)
        {
            if (runManager.IsCleaningUp)
            {
                reason = CrossroadRejectReason.RoomChanged;
                return false;
            }

            if (Sts2VersionSeam.IsChangingRooms(runManager) || Sts2VersionSeam.IsPotionUseLocked(runManager))
            {
                reason = CrossroadRejectReason.Transitioning;
                return false;
            }
        }

        ActionQueueSynchronizer? activeSync = synchronizer ?? runManager?.ActionQueueSynchronizer;
        if (activeSync != null && activeSync.CombatState != ActionSynchronizerCombatState.NotInCombat)
        {
            // Prevents the v0.114.0 EnqueueOrHoldUntilCombatEnd window between SetTravelEnabled(true)
            // and SetCombatState(NotInCombat), as well as any in-combat/setup state.
            reason = CrossroadRejectReason.CombatInProgress;
            return false;
        }

        reason = CrossroadRejectReason.None;
        return true;
    }

    public static CrossroadRejectReason ToRejectReason(CrossroadPurchaseResult result) => result switch
    {
        CrossroadPurchaseResult.Purchased => CrossroadRejectReason.None,
        CrossroadPurchaseResult.AlreadyOpen => CrossroadRejectReason.AlreadyOpen,
        CrossroadPurchaseResult.NotAtRoad => CrossroadRejectReason.NotAtRoad,
        CrossroadPurchaseResult.InsufficientGold => CrossroadRejectReason.InsufficientGold,
        CrossroadPurchaseResult.DisabledInMultiplayerShop => CrossroadRejectReason.ShopVoteRequired,
        _ => CrossroadRejectReason.Stale,
    };

    public static ulong[] CanonicalizePayerIds(IRunState run, IEnumerable<ulong>? candidateIds)
    {
        if (candidateIds == null)
            return [];

        HashSet<ulong> present = [];
        foreach (ulong id in candidateIds)
            present.Add(id);

        if (present.Count == 0)
            return [];

        var canonical = new List<ulong>(Math.Min(present.Count, run.Players.Count));
        foreach (Player player in run.Players)
        {
            if (present.Contains(player.NetId))
                canonical.Add(player.NetId);
        }

        return canonical.ToArray();
    }

    public static ulong[] ResolveConnectedPayerIds(IRunState run, INetGameService? netService = null)
    {
        if (run.Players.Count <= 1)
            return run.Players.Select(static p => p.NetId).ToArray();

        if (ConnectedPeerIdsOverride is { } overrideFn)
        {
            IEnumerable<ulong>? injected = overrideFn(run);
            if (injected != null)
                return CanonicalizePayerIds(run, injected);
        }

        RunLobby? lobby = RunManager.Instance?.RunLobby;
        if (lobby == null)
            return run.Players.Select(static p => p.NetId).ToArray();

        INetHostGameService? hostService = netService as INetHostGameService
            ?? RunManager.Instance?.NetService as INetHostGameService;

        var connected = new List<ulong>(lobby.Players.Count);
        foreach (ulong id in lobby.PlayerIds)
        {
            if (hostService != null &&
                id != hostService.NetId &&
                !MultiplayerConfig.IsPeerStillConnected(hostService, id))
            {
                continue;
            }
            connected.Add(id);
        }

        return CanonicalizePayerIds(run, connected);
    }

    public static List<Player> ResolveConnectedPayers(IRunState run, INetGameService? netService = null)
    {
        ulong[] ids = ResolveConnectedPayerIds(run, netService);
        var set = new HashSet<ulong>(ids);
        var result = new List<Player>(ids.Length);
        foreach (Player player in run.Players)
        {
            if (set.Contains(player.NetId))
                result.Add(player);
        }
        return result;
    }

    internal static bool TryResolveExplicitPayers(
        IRunState run,
        ulong[]? payerIds,
        bool hasExplicitPayerIds,
        out List<Player> payers)
    {
        payers = [];
        if (!hasExplicitPayerIds)
        {
            payers.AddRange(run.Players);
            return payers.Count > 0;
        }

        if (payerIds == null || payerIds.Length == 0)
            return false;

        var validRunIds = new HashSet<ulong>(run.Players.Count);
        foreach (Player player in run.Players)
            validRunIds.Add(player.NetId);

        var requested = new HashSet<ulong>(payerIds.Length);
        for (int i = 0; i < payerIds.Length; i++)
        {
            ulong id = payerIds[i];
            if (!validRunIds.Contains(id))
                return false;
            requested.Add(id);
        }

        if (requested.Count == 0)
            return false;

        // Always emit in canonical run slot order for deterministic gold loss ordering across peers.
        foreach (Player player in run.Players)
        {
            if (requested.Contains(player.NetId))
                payers.Add(player);
        }

        return payers.Count > 0;
    }

    internal static bool HasPendingBufferedRewards(
        RewardsSetSynchronizer? sync,
        IRunState run,
        IReadOnlyList<Player> shortPayers)
    {
        if (shortPayers.Count == 0)
            return false;

        if (HasBufferedRewardsOverride is { } overrideFn)
            return overrideFn(run, shortPayers);

        if (sync == null || RewardStatesField == null)
            return false;

        if (RewardStatesField.GetValue(sync) is not IList states || states.Count == 0)
            return false;

        for (int i = 0; i < shortPayers.Count; i++)
        {
            int slot = run.GetPlayerSlotIndex(shortPayers[i]);
            if (slot < 0 || slot >= states.Count)
                continue;

            object? rewardState = states[slot];
            if (rewardState == null)
                continue;

            if (!_bufferedMessagesFieldResolved)
            {
                _bufferedMessagesField = AccessTools.Field(rewardState.GetType(), "bufferedMessages");
                _bufferedMessagesFieldResolved = true;
            }

            if (_bufferedMessagesField == null)
                return false;

            if (_bufferedMessagesField.GetValue(rewardState) is ICollection { Count: > 0 })
                return true;
        }

        return false;
    }

    internal static async Task WaitForBufferedRewardsGoldAsync(
        RunState run,
        IReadOnlyList<Player> payers,
        int price,
        int act,
        ulong fingerprint,
        MapCoord from,
        MapCoord to,
        Func<bool>? isCanceled = null)
    {
        if (run.Players.Count <= 1 || run.CurrentRoom is not CombatRoom || IsMerchantRoom(run.CurrentRoom))
            return;

        if (run.CurrentActIndex != act || run.Map == null || CrossroadPlan.Fingerprint(run.Map) != fingerprint ||
            run.CurrentMapCoord != from || run.VisitedMapCoords.Contains(to))
        {
            return;
        }

        var road = Ledger(run)?.EnsurePlan(run, run.Map, act)?.Roads
            .FirstOrDefault(r => r.Touches(from) && r.Other(from) == to);
        if (road == null || road.IsOpen)
            return;

        int timeoutMs = Math.Clamp(RewardWaitTimeoutMs, 0, 10000);
        int pollMs = Math.Clamp(RewardWaitPollMs, 5, 250);
        var shortPayers = new List<Player>(payers.Count);

        void CollectShortPayers()
        {
            shortPayers.Clear();
            for (int i = 0; i < payers.Count; i++)
            {
                if (payers[i].Gold < price)
                    shortPayers.Add(payers[i]);
            }
        }

        CollectShortPayers();
        RewardsSetSynchronizer? rewardSync = RunManager.Instance?.RewardsSetSynchronizer;
        if (shortPayers.Count == 0 || !HasPendingBufferedRewards(rewardSync, run, shortPayers) || timeoutMs <= 0)
            return;

        long deadline = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < deadline)
        {
            if (isCanceled?.Invoke() == true)
                return;
            if (RunManager.Instance is { } rm && (rm.IsCleaningUp || !rm.IsInProgress))
                return;
            if (run.CurrentActIndex != act || run.CurrentMapCoord != from ||
                run.CurrentRoom is not CombatRoom || road.IsOpen)
            {
                return;
            }
            if (CombatManager.Instance is { } combat && (combat.IsInProgress || combat.IsStarting))
                return;

            await Task.Delay(pollMs);

            CollectShortPayers();
            if (shortPayers.Count == 0)
                return;

            rewardSync = RunManager.Instance?.RewardsSetSynchronizer;
            if (!HasPendingBufferedRewards(rewardSync, run, shortPayers))
                return;
        }
    }

    public static string ResolvePlayerDisplayName(IRunState? run, ulong netId)
    {
        if (netId == 0)
            return string.Empty;

        string? name = null;
        if (RunManager.Instance?.NetService is { Platform: var platform } && platform != PlatformType.None)
            name = PlatformUtil.GetPlayerName(platform, netId);

        if (string.IsNullOrWhiteSpace(name) && run?.GetPlayer(netId) is { Character.Title: { } title })
            name = title.GetFormattedText();

        return string.IsNullOrWhiteSpace(name)
            ? $"#{netId}"
            : name;
    }

    public static Task<CrossroadPurchaseResult> Purchase(
        Player payer,
        int act,
        ulong fingerprint,
        MapCoord from,
        MapCoord to,
        int quotedPrice) =>
        Purchase(payer, act, fingerprint, from, to, quotedPrice, payerIds: null, allowInMultiplayerShop: false, hasExplicitPayerIds: false);

    public static async Task<CrossroadPurchaseResult> Purchase(
        Player payer,
        int act,
        ulong fingerprint,
        MapCoord from,
        MapCoord to,
        int quotedPrice,
        ulong[]? payerIds,
        bool allowInMultiplayerShop = false,
        bool hasExplicitPayerIds = false)
    {
        var (result, _) = await PurchaseWithDetailsAsync(
            payer, act, fingerprint, from, to, quotedPrice,
            payerIds, hasExplicitPayerIds || payerIds != null, allowInMultiplayerShop);
        return result;
    }

    internal static async Task<(CrossroadPurchaseResult Result, ulong ShortPlayerNetId)> PurchaseWithDetailsAsync(
        Player payer,
        int act,
        ulong fingerprint,
        MapCoord from,
        MapCoord to,
        int quotedPrice,
        ulong[]? payerIds,
        bool hasExplicitPayerIds,
        bool allowInMultiplayerShop)
    {
        if (payer.RunState is not RunState run || !run.Players.Contains(payer))
            return (CrossroadPurchaseResult.Stale, 0UL);
        if (Sts2VersionSeam.IsBlitz(run))
            return (CrossroadPurchaseResult.Stale, 0UL);

        int price = CrossroadPlan.PriceForAct(act);
        if (run.CurrentActIndex != act || quotedPrice != price || run.Map == null ||
            CrossroadPlan.Fingerprint(run.Map) != fingerprint)
        {
            return (CrossroadPurchaseResult.Stale, 0UL);
        }

        if (run.CurrentMapCoord != from || run.VisitedMapCoords.Contains(to))
            return (CrossroadPurchaseResult.NotAtRoad, 0UL);

        var ledger = Ledger(run);
        var plan = ledger?.EnsurePlan(run, run.Map, act);
        var road = plan?.Roads.FirstOrDefault(r => r.Touches(from) && r.Other(from) == to);
        if (road == null)
            return (CrossroadPurchaseResult.Stale, 0UL);
        if (road.IsOpen)
            return (CrossroadPurchaseResult.AlreadyOpen, 0UL);
        if (RequiresMultiplayerShopVote(run) && !allowInMultiplayerShop)
            return (CrossroadPurchaseResult.DisabledInMultiplayerShop, 0UL);
        if (run.Map.GetPoint(from) is not { } source || run.Map.GetPoint(to) is not { } destination ||
            source.Children.Contains(destination) || destination.Children.Contains(source))
        {
            return (CrossroadPurchaseResult.Stale, 0UL);
        }

        if (!TryResolveExplicitPayers(run, payerIds, hasExplicitPayerIds, out List<Player> payers))
            return (CrossroadPurchaseResult.Stale, 0UL);

        for (int i = 0; i < payers.Count; i++)
        {
            if (payers[i].Gold < price)
                return (CrossroadPurchaseResult.InsufficientGold, payers[i].NetId);
        }

        // Native gold spending is synchronous. Reserve before yielding so two
        // confirmed requests cannot charge twice or open a reverse cycle.
        road.FromColumn = from.col;
        road.Payer = payer.NetId;
        for (int i = 0; i < payers.Count; i++)
            await PlayerCmd.LoseGold(price, payers[i], GoldLossType.Spent);
        source.AddChildPoint(destination);
        ledger!.Commit();
        Changed?.Invoke(run);
        return (CrossroadPurchaseResult.Purchased, 0UL);
    }
}

public sealed class ThingsUnlockCrossroadAction : GameAction
{
    public Player Player { get; }
    public int Act { get; }
    public ulong Fingerprint { get; }
    public MapCoord From { get; }
    public MapCoord To { get; }
    public int Price { get; }
    public ulong[]? PayerIds { get; private set; }
    public bool HasExplicitPayerIds { get; private set; }
    public bool AllowInMultiplayerShop { get; private set; }
    public uint ProposalId { get; private set; }

    public ThingsUnlockCrossroadAction(
        Player player,
        int act,
        ulong fingerprint,
        MapCoord from,
        MapCoord to,
        int price)
        : this(player, act, fingerprint, from, to, price, payerIds: null, allowInMultiplayerShop: false, proposalId: 0, hasExplicitPayerIds: false)
    {
    }

    public ThingsUnlockCrossroadAction(
        Player player,
        int act,
        ulong fingerprint,
        MapCoord from,
        MapCoord to,
        int price,
        ulong[]? payerIds,
        bool allowInMultiplayerShop = false,
        uint proposalId = 0,
        bool hasExplicitPayerIds = false)
    {
        Player = player;
        Act = act;
        Fingerprint = fingerprint;
        From = from;
        To = to;
        Price = price;
        HasExplicitPayerIds = hasExplicitPayerIds || payerIds != null;
        PayerIds = HasExplicitPayerIds ? (payerIds != null ? (ulong[])payerIds.Clone() : []) : null;
        AllowInMultiplayerShop = allowInMultiplayerShop;
        ProposalId = proposalId;
    }

    public override ulong OwnerId => Player.NetId;

    // CRITICAL: Must stay GameActionType.NonCombat! Changing this to Any would cause
    // RunManager.SendPostActionChecksum to emit a combat checksum during combat transitions
    // even when rejected, shifting ChecksumTracker.NextId and disconnecting peers.
    public override GameActionType ActionType => GameActionType.NonCombat;

    internal void StampHostPayers(ulong[] canonicalPayerIds)
    {
        PayerIds = (ulong[])canonicalPayerIds.Clone();
        HasExplicitPayerIds = true;
    }

    internal void ClearShopAuthorization()
    {
        AllowInMultiplayerShop = false;
        ProposalId = 0;
    }

    protected override async Task ExecuteAction()
    {
        CrossroadPurchaseResult result = CrossroadPurchaseResult.Stale;
        ulong shortPlayerNetId = 0UL;
        bool settled = false;
        try
        {
            if (Player.RunState is RunState run &&
                run.Players.Count > 1 &&
                run.CurrentRoom is CombatRoom &&
                Crossroads.TryResolveExplicitPayers(run, PayerIds, HasExplicitPayerIds, out List<Player> payers))
            {
                await Crossroads.WaitForBufferedRewardsGoldAsync(
                    run,
                    payers,
                    CrossroadPlan.PriceForAct(Act),
                    Act,
                    Fingerprint,
                    From,
                    To,
                    () => State == GameActionState.Canceled);
            }

            (result, shortPlayerNetId) = await Crossroads.PurchaseWithDetailsAsync(
                Player,
                Act,
                Fingerprint,
                From,
                To,
                Price,
                PayerIds,
                HasExplicitPayerIds,
                AllowInMultiplayerShop);
            settled = true;

            if (result != CrossroadPurchaseResult.Purchased && Player.RunState.Players.Count > 1)
            {
                Log.Warn(
                    $"STS2_Things: crossroad unlock rejected in multiplayer: result={result}, " +
                    $"payer={Player.NetId}, shortPlayer={shortPlayerNetId}, proposalId={ProposalId}, " +
                    $"act={Act}, from={From}, to={To}, price={Price}, explicitPayers={(HasExplicitPayerIds ? PayerIds?.Length ?? 0 : -1)}");
            }
        }
        finally
        {
            if (ProposalId != 0)
            {
                CrossroadMultiplayerSync.NotifyCommitSettled(
                    ProposalId,
                    settled ? result : CrossroadPurchaseResult.Stale,
                    shortPlayerNetId,
                    Player.RunState,
                    To,
                    Price);
            }
            else if (settled && Player.RunState.Players.Count > 1)
            {
                CrossroadMultiplayerSync.NotifyActionSettled(
                    result,
                    shortPlayerNetId,
                    Player.RunState,
                    To,
                    Price);
            }
        }
    }

    protected override void CancelAction()
    {
        if (ProposalId != 0)
            CrossroadMultiplayerSync.NotifyCommitCancelled(ProposalId, Player.RunState);
    }

    public override INetAction ToNetAction() => new ThingsNetUnlockCrossroadAction
    {
        Act = Act,
        Fingerprint = Fingerprint,
        From = From,
        To = To,
        Price = Price,
        PayerIds = PayerIds != null ? (ulong[])PayerIds.Clone() : null,
        HasExplicitPayerIds = HasExplicitPayerIds,
        AllowInMultiplayerShop = AllowInMultiplayerShop,
        ProposalId = ProposalId,
    };
}

public struct ThingsNetUnlockCrossroadAction : INetAction, IPacketSerializable
{
    public const int MaxSerializedPayers = 4096;

    public int Act;
    public ulong Fingerprint;
    public MapCoord From;
    public MapCoord To;
    public int Price;
    public ulong[]? PayerIds;
    public bool HasExplicitPayerIds;
    public bool AllowInMultiplayerShop;
    public uint ProposalId;

    public GameAction ToGameAction(Player player) => new ThingsUnlockCrossroadAction(
        player,
        Act,
        Fingerprint,
        From,
        To,
        Price,
        PayerIds,
        AllowInMultiplayerShop,
        ProposalId,
        HasExplicitPayerIds);

    public void Serialize(PacketWriter writer)
    {
        writer.WriteInt(Act);
        writer.WriteULong(Fingerprint);
        writer.Write(From);
        writer.Write(To);
        writer.WriteInt(Price);
        writer.WriteBool(AllowInMultiplayerShop);
        writer.WriteBool(ProposalId != 0);
        if (ProposalId != 0)
            writer.WriteUInt(ProposalId);

        bool hasExplicit = HasExplicitPayerIds || PayerIds != null;
        writer.WriteBool(hasExplicit);
        if (!hasExplicit)
            return;

        int count = PayerIds?.Length ?? 0;
        if (count > MaxSerializedPayers)
        {
            throw new InvalidOperationException(
                $"ThingsNetUnlockCrossroadAction payer count {count} exceeds limit {MaxSerializedPayers}.");
        }

        writer.WriteUShort((ushort)count);
        for (int i = 0; i < count; i++)
            writer.WriteULong(PayerIds![i]);
    }

    public void Deserialize(PacketReader reader)
    {
        Act = reader.ReadInt();
        Fingerprint = reader.ReadULong();
        From = reader.Read<MapCoord>();
        To = reader.Read<MapCoord>();
        Price = reader.ReadInt();
        AllowInMultiplayerShop = reader.ReadBool();
        ProposalId = reader.ReadBool() ? reader.ReadUInt() : 0U;

        HasExplicitPayerIds = reader.ReadBool();
        if (!HasExplicitPayerIds)
        {
            PayerIds = null;
            return;
        }

        int count = reader.ReadUShort();
        if (count > MaxSerializedPayers)
        {
            throw new InvalidOperationException(
                $"ThingsNetUnlockCrossroadAction deserialized payer count {count} exceeds limit {MaxSerializedPayers}.");
        }

        var ids = new ulong[count];
        for (int i = 0; i < count; i++)
            ids[i] = reader.ReadULong();
        PayerIds = ids;
    }
}
