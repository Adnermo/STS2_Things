using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Features.MerchantBargain;
using STS2_Things.Platform;

namespace STS2_Things.Map;

public enum CrossroadToastTone : byte
{
    Info = 0,
    Success = 1,
    Warning = 2,
    Error = 3,
}

/// <summary>
/// Client -> Host request to initiate a 2-phase commit crossroad unlock vote inside a multiplayer shop.
/// </summary>
public struct ThingsCrossroadProposeMessage : INetMessage, IRunLocationTargetedMessage
{
    public RunLocation Location { get; set; }
    public int ActIndex;
    public ulong MapFingerprint;
    public MapCoord From;
    public MapCoord To;
    public int Price;
    public int LocalGold;

    public bool ShouldBroadcast => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.Write(Location);
        writer.WriteInt(ActIndex);
        writer.WriteULong(MapFingerprint);
        writer.Write(From);
        writer.Write(To);
        writer.WriteInt(Price);
        writer.WriteInt(LocalGold);
    }

    public void Deserialize(PacketReader reader)
    {
        Location = reader.Read<RunLocation>();
        ActIndex = reader.ReadInt();
        MapFingerprint = reader.ReadULong();
        From = reader.Read<MapCoord>();
        To = reader.Read<MapCoord>();
        Price = reader.ReadInt();
        LocalGold = reader.ReadInt();
    }
}

/// <summary>
/// Host -> Clients snapshot of the currently active multiplayer shop crossroad vote.
/// Encodes <see cref="AgreedPayerIds"/> as a compact bitset over <see cref="RequiredPayerIds"/> when it is a subset
/// (keeping 32P packets ~285 bytes, well under the 1024-byte PacketWriter growth warning, while supporting >64P).
/// </summary>
public struct ThingsCrossroadProposalStateMessage : INetMessage, IRunLocationTargetedMessage
{
    public const int MaxSerializedPayers = ThingsNetUnlockCrossroadAction.MaxSerializedPayers;

    public RunLocation Location { get; set; }
    public uint ProposalId;
    public ulong ProposerNetId;
    public int ActIndex;
    public ulong MapFingerprint;
    public MapCoord From;
    public MapCoord To;
    public int Price;
    public ulong[]? RequiredPayerIds;
    public ulong[]? AgreedPayerIds;
    public float RemainingSeconds;

    public bool ShouldBroadcast => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.Write(Location);
        writer.WriteUInt(ProposalId);
        writer.WriteULong(ProposerNetId);
        writer.WriteInt(ActIndex);
        writer.WriteULong(MapFingerprint);
        writer.Write(From);
        writer.Write(To);
        writer.WriteInt(Price);

        ushort tenths = (ushort)Math.Clamp((int)MathF.Round(MathF.Max(0f, RemainingSeconds) * 10f), 0, 6000);
        writer.WriteUShort(tenths);

        ulong[] required = RequiredPayerIds ?? [];
        if (required.Length > MaxSerializedPayers)
        {
            throw new InvalidOperationException(
                $"ThingsCrossroadProposalStateMessage required payer count {required.Length} exceeds limit {MaxSerializedPayers}.");
        }

        writer.WriteUShort((ushort)required.Length);
        for (int i = 0; i < required.Length; i++)
            writer.WriteULong(required[i]);

        ulong[] agreed = AgreedPayerIds ?? [];
        if (agreed.Length > MaxSerializedPayers)
        {
            throw new InvalidOperationException(
                $"ThingsCrossroadProposalStateMessage agreed payer count {agreed.Length} exceeds limit {MaxSerializedPayers}.");
        }

        if (TryBuildAgreedBitset(required, agreed, out byte[] bitset))
        {
            writer.WriteBool(true);
            if (bitset.Length > 0)
                writer.WriteBytes(bitset, bitset.Length);
        }
        else
        {
            writer.WriteBool(false);
            writer.WriteUShort((ushort)agreed.Length);
            for (int i = 0; i < agreed.Length; i++)
                writer.WriteULong(agreed[i]);
        }
    }

    public void Deserialize(PacketReader reader)
    {
        Location = reader.Read<RunLocation>();
        ProposalId = reader.ReadUInt();
        ProposerNetId = reader.ReadULong();
        ActIndex = reader.ReadInt();
        MapFingerprint = reader.ReadULong();
        From = reader.Read<MapCoord>();
        To = reader.Read<MapCoord>();
        Price = reader.ReadInt();
        RemainingSeconds = reader.ReadUShort() / 10f;

        int reqCount = reader.ReadUShort();
        if (reqCount > MaxSerializedPayers)
        {
            throw new InvalidOperationException(
                $"ThingsCrossroadProposalStateMessage deserialized required payer count {reqCount} exceeds limit {MaxSerializedPayers}.");
        }

        var required = new ulong[reqCount];
        for (int i = 0; i < reqCount; i++)
            required[i] = reader.ReadULong();
        RequiredPayerIds = required;

        bool isBitset = reader.ReadBool();
        if (isBitset)
        {
            int byteCount = (reqCount + 7) >> 3;
            if (byteCount == 0)
            {
                AgreedPayerIds = [];
                return;
            }

            var bitset = new byte[byteCount];
            reader.ReadBytes(bitset, byteCount);
            var agreedList = new List<ulong>(reqCount);
            for (int i = 0; i < reqCount; i++)
            {
                if ((bitset[i >> 3] & (1 << (i & 7))) != 0)
                    agreedList.Add(required[i]);
            }
            AgreedPayerIds = agreedList.ToArray();
        }
        else
        {
            int agreedCount = reader.ReadUShort();
            if (agreedCount > MaxSerializedPayers)
            {
                throw new InvalidOperationException(
                    $"ThingsCrossroadProposalStateMessage deserialized agreed payer count {agreedCount} exceeds limit {MaxSerializedPayers}.");
            }

            var agreed = new ulong[agreedCount];
            for (int i = 0; i < agreedCount; i++)
                agreed[i] = reader.ReadULong();
            AgreedPayerIds = agreed;
        }
    }

    private static bool TryBuildAgreedBitset(ulong[] required, ulong[] agreed, out byte[] bitset)
    {
        int byteCount = (required.Length + 7) >> 3;
        if (agreed.Length == 0)
        {
            bitset = byteCount == 0 ? [] : new byte[byteCount];
            return true;
        }

        if (required.Length == 0)
        {
            bitset = [];
            return false;
        }

        var indexById = new Dictionary<ulong, int>(required.Length);
        for (int i = 0; i < required.Length; i++)
        {
            if (!indexById.TryAdd(required[i], i))
            {
                bitset = [];
                return false;
            }
        }

        var bits = new byte[byteCount];
        int lastIdx = -1;
        for (int i = 0; i < agreed.Length; i++)
        {
            if (!indexById.TryGetValue(agreed[i], out int idx))
            {
                bitset = [];
                return false;
            }
            // Keep canonical order / deduplication strictly lossless when caller expects exact order.
            if (idx <= lastIdx)
            {
                bitset = [];
                return false;
            }
            lastIdx = idx;
            bits[idx >> 3] |= (byte)(1 << (idx & 7));
        }

        bitset = bits;
        return true;
    }
}

/// <summary>
/// Client -> Host vote response (Agree with verified post-lock gold, or Decline / Cancel).
/// </summary>
public struct ThingsCrossroadVoteMessage : INetMessage, IRunLocationTargetedMessage
{
    public RunLocation Location { get; set; }
    public uint ProposalId;
    public bool Agree;
    public int LocalGold;
    public CrossroadRejectReason DeclineReason;

    public bool ShouldBroadcast => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.Write(Location);
        writer.WriteUInt(ProposalId);
        writer.WriteBool(Agree);
        writer.WriteInt(LocalGold);
        writer.WriteByte((byte)DeclineReason);
    }

    public void Deserialize(PacketReader reader)
    {
        Location = reader.Read<RunLocation>();
        ProposalId = reader.ReadUInt();
        Agree = reader.ReadBool();
        LocalGold = reader.ReadInt();
        DeclineReason = (CrossroadRejectReason)reader.ReadByte();
    }
}

/// <summary>
/// Host -> Clients cancellation of an active shop vote (<see cref="ProposalId"/> &gt; 0)
/// or targeted rejection feedback for a pending propose / non-shop enqueue (<see cref="ProposalId"/> == 0).
/// </summary>
public struct ThingsCrossroadProposalCancelMessage : INetMessage, IRunLocationTargetedMessage
{
    public RunLocation Location { get; set; }
    public uint ProposalId;
    public CrossroadRejectReason Reason;
    public ulong ActorNetId;

    public bool ShouldBroadcast => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.Write(Location);
        writer.WriteUInt(ProposalId);
        writer.WriteByte((byte)Reason);
        writer.WriteULong(ActorNetId);
    }

    public void Deserialize(PacketReader reader)
    {
        Location = reader.Read<RunLocation>();
        ProposalId = reader.ReadUInt();
        Reason = (CrossroadRejectReason)reader.ReadByte();
        ActorNetId = reader.ReadULong();
    }
}

public sealed record CrossroadProposalViewState(
    uint ProposalId,
    ulong ProposerNetId,
    string ProposerName,
    int ActIndex,
    MapCoord From,
    MapCoord To,
    MapPointType DestinationRoomType,
    string DestinationRoomName,
    int Price,
    ulong[] RequiredPayerIds,
    ulong[] AgreedPayerIds,
    int TotalRunPlayerCount,
    int ExemptedDisconnectedCount,
    float RemainingSeconds,
    float TotalTimeoutSeconds,
    bool IsLocalProposer,
    bool IsLocalRequiredPayer,
    bool HasLocalAgreed,
    bool IsLocalCancelPending,
    bool IsCommitting,
    bool IsLocalShopBusy,
    int LocalGold);

public interface ICrossroadSessionHost
{
    ulong? ExpectedHostNetId { get; }
    double GetTimeSeconds();
    ulong[] GetConnectedPayerIds(IRunState run, INetGameService netService);
    bool IsLocalShopBusy(IRunState? run, ulong localPlayerId);
    bool CanEnqueueNow(IRunState? run, ActionQueueSynchronizer? synchronizer, out CrossroadRejectReason reason);
    void EnqueueUnlockAction(ThingsUnlockCrossroadAction action);
    string FormatPlayerName(IRunState? run, ulong netId);
    void OnProposalViewChanged(CrossroadProposalViewState? view);
    void OnProposalPulseRequested();
    void OnToast(string message, CrossroadToastTone tone, CrossroadRejectReason reason, ulong actorNetId);
    void OnDismissLocalConfirmPopup();
}

internal sealed class LiveCrossroadSessionHost : ICrossroadSessionHost
{
    public static readonly LiveCrossroadSessionHost Instance = new();

    public ulong? ExpectedHostNetId => null;

    public double GetTimeSeconds() => System.Environment.TickCount64 / 1000.0;

    public ulong[] GetConnectedPayerIds(IRunState run, INetGameService netService) =>
        Crossroads.ResolveConnectedPayerIds(run, netService);

    public bool IsLocalShopBusy(IRunState? run, ulong localPlayerId) =>
        CrossroadMultiplayerSync.IsLocalShopBusy(run, localPlayerId);

    public bool CanEnqueueNow(IRunState? run, ActionQueueSynchronizer? synchronizer, out CrossroadRejectReason reason) =>
        Crossroads.CanEnqueueNow(run, out reason, synchronizer);

    public void EnqueueUnlockAction(ThingsUnlockCrossroadAction action)
    {
        RunManager.Instance?.ActionQueueSynchronizer?.RequestEnqueue(action);
    }

    public string FormatPlayerName(IRunState? run, ulong netId) =>
        Crossroads.ResolvePlayerDisplayName(run, netId);

    public void OnProposalViewChanged(CrossroadProposalViewState? view) =>
        NCrossroadProposalHud.UpdateProposalState(view);

    public void OnProposalPulseRequested() =>
        NCrossroadProposalHud.PulseActiveCard();

    public void OnToast(string message, CrossroadToastTone tone, CrossroadRejectReason reason, ulong actorNetId) =>
        NCrossroadProposalHud.ShowToast(message, tone);

    public void OnDismissLocalConfirmPopup() =>
        CrossroadMultiplayerSync.RequestDismissLocalConfirmPopups();
}

public sealed class CrossroadMultiplayerSession : IDisposable
{
    public const float HostTimeoutSeconds = 30f;
    public const float ClientLockWatchdogSeconds = 35f;
    public const float PendingProposeWatchdogSeconds = 12f;
    public const float HostCommitWatchdogSeconds = 35f;

    private sealed class HostProposal
    {
        public required uint ProposalId { get; init; }
        public required ulong ProposerNetId { get; init; }
        public required RunLocation Location { get; init; }
        public required int ActIndex { get; init; }
        public required ulong MapFingerprint { get; init; }
        public required MapCoord From { get; init; }
        public required MapCoord To { get; init; }
        public required int Price { get; init; }
        public required List<ulong> RequiredPayerIds { get; init; }
        public required Dictionary<ulong, int> AgreedGoldByPeer { get; init; }
        public required double ExpiresAt { get; init; }
        public bool IsCommitting { get; set; }
        public double CommitAt { get; set; }
    }

    private sealed class ClientProposal
    {
        public required uint ProposalId { get; init; }
        public required ulong ProposerNetId { get; init; }
        public required RunLocation Location { get; init; }
        public required int ActIndex { get; init; }
        public required ulong MapFingerprint { get; init; }
        public required MapCoord From { get; init; }
        public required MapCoord To { get; init; }
        public required int Price { get; init; }
        public required ulong[] RequiredPayerIds { get; init; }
        public required ulong[] AgreedPayerIds { get; init; }
        public required double LocalExpiresAt { get; init; }
    }

    private readonly record struct PendingHostCommit(
        uint ProposalId,
        ulong OwnerNetId,
        int ActIndex,
        ulong MapFingerprint,
        MapCoord From,
        MapCoord To,
        int Price,
        ulong[] PayerIds);

    private readonly RunLocationTargetedMessageBuffer _buffer;
    private readonly INetGameService _gameService;
    private readonly IPlayerCollection _playerCollection;
    private readonly ulong _localPlayerId;
    private readonly ICrossroadSessionHost _host;
    private readonly bool _registeredForRunRouting;

    private RunLobby? _subscribedRunLobby;
    private uint _nextProposalId;
    private uint _highestCompletedProposalId;
    private HostProposal? _hostProposal;
    private ClientProposal? _clientProposal;
    private PendingHostCommit? _pendingHostCommit;

    private bool _pendingProposeLock;
    private double _pendingProposeDeadline;
    private uint _lockedProposalId;
    private double _lockedDeadline;
    private uint _localVoteSentProposalId;
    private uint _localCancelRequestedProposalId;
    private bool _localDisconnected;
    private bool _disposed;

    public RunLocationTargetedMessageBuffer Buffer => _buffer;
    public INetGameService GameService => _gameService;
    public ulong LocalPlayerId => _localPlayerId;
    public bool IsHost => _gameService.Type == NetGameType.Host;
    public bool IsClient => _gameService.Type == NetGameType.Client;
    public bool IsLocalDisconnected => _localDisconnected;
    public bool HasPendingProposeLock => _pendingProposeLock;
    public uint LockedProposalId => _lockedProposalId;
    public bool IsLocalShopLocked => _pendingProposeLock || _lockedProposalId != 0;
    public uint ActiveProposalId => _hostProposal?.ProposalId ?? _clientProposal?.ProposalId ?? 0U;
    public bool HasActiveProposal => _hostProposal != null || _clientProposal != null;
    public bool IsHostCommitting => _hostProposal?.IsCommitting == true;

    public CrossroadMultiplayerSession(
        RunLocationTargetedMessageBuffer buffer,
        INetGameService gameService,
        IPlayerCollection playerCollection,
        ulong localPlayerId,
        ICrossroadSessionHost? host = null,
        bool registerForRunRouting = true)
    {
        _buffer = buffer;
        _gameService = gameService;
        _playerCollection = playerCollection;
        _localPlayerId = localPlayerId;
        _host = host ?? LiveCrossroadSessionHost.Instance;
        _registeredForRunRouting = registerForRunRouting;

        _buffer.RegisterMessageHandler<ThingsCrossroadProposeMessage>(HandleProposeMessage);
        _buffer.RegisterMessageHandler<ThingsCrossroadProposalStateMessage>(HandleProposalStateMessage);
        _buffer.RegisterMessageHandler<ThingsCrossroadVoteMessage>(HandleVoteMessage);
        _buffer.RegisterMessageHandler<ThingsCrossroadProposalCancelMessage>(HandleProposalCancelMessage);

        _gameService.Disconnected += HandleLocalDisconnected;
        if (_gameService is INetHostGameService hostService)
            hostService.ClientDisconnected += HandleHostClientDisconnected;

        if (_host is LiveCrossroadSessionHost)
            EnsureRunLobbySubscribed();

        if (_registeredForRunRouting && ResolveRunState() is { } run)
            CrossroadMultiplayerSync.RegisterSessionForRun(run, this);
    }

    public void EnsureRunLobbySubscribed()
    {
        if (_disposed || _host is not LiveCrossroadSessionHost)
            return;

        RunLobby? lobby = RunManager.Instance?.RunLobby;
        if (lobby == null || ReferenceEquals(_subscribedRunLobby, lobby))
            return;

        if (_subscribedRunLobby != null)
        {
            _subscribedRunLobby.RemotePlayerDisconnected -= NotifyPeerDisconnected;
            _subscribedRunLobby.PlayerRejoined -= HandleRunLobbyPlayerRejoined;
        }

        _subscribedRunLobby = lobby;
        lobby.RemotePlayerDisconnected += NotifyPeerDisconnected;
        lobby.PlayerRejoined += HandleRunLobbyPlayerRejoined;
    }

    public IRunState? ResolveRunState() =>
        _playerCollection as IRunState
        ?? (_host is LiveCrossroadSessionHost ? RunManager.Instance?.DebugOnlyGetState() : null);

    private bool IsFromSessionHost(ulong senderId)
    {
        if (_gameService is INetClientGameService client && client.NetClient is { } netClient)
            return netClient.HostNetId == senderId;
        if (_host.ExpectedHostNetId is { } expectedHost)
            return expectedHost == senderId;
        return _host is not LiveCrossroadSessionHost;
    }

    public bool IsRoadActiveProposal(int actIndex, MapCoord a, MapCoord b)
    {
        if (_hostProposal is { } hp)
            return hp.ActIndex == actIndex && MatchesEdge(hp.From, hp.To, a, b);
        if (_clientProposal is { } cp)
            return cp.ActIndex == actIndex && MatchesEdge(cp.From, cp.To, a, b);
        return false;
    }

    private static bool MatchesEdge(MapCoord from, MapCoord to, MapCoord a, MapCoord b) =>
        (from == a && to == b) || (from == b && to == a);

    public bool TryStartLocalProposal(
        int actIndex,
        ulong fingerprint,
        MapCoord from,
        MapCoord to,
        int price,
        out CrossroadRejectReason rejectReason)
    {
        EnsureRunLobbySubscribed();
        IRunState? run = ResolveRunState();
        if (_disposed || _localDisconnected || !_gameService.IsConnected)
        {
            rejectReason = CrossroadRejectReason.Disconnected;
            EmitRejectToast(rejectReason, run, 0UL);
            return false;
        }

        if (run == null || Sts2VersionSeam.IsBlitz(run))
        {
            rejectReason = CrossroadRejectReason.Stale;
            EmitRejectToast(rejectReason, run, 0UL);
            return false;
        }

        if (!_host.CanEnqueueNow(run, null, out rejectReason))
        {
            EmitRejectToast(rejectReason, run, 0UL);
            return false;
        }

        if (!Crossroads.RequiresMultiplayerShopVote(run))
        {
            rejectReason = CrossroadRejectReason.RoomChanged;
            EmitRejectToast(rejectReason, run, 0UL);
            return false;
        }

        if (_pendingProposeLock || _hostProposal != null || _clientProposal != null)
        {
            rejectReason = CrossroadRejectReason.ProposalAlreadyActive;
            _host.OnProposalPulseRequested();
            EmitRejectToast(rejectReason, run, 0UL);
            return false;
        }

        if (_host.IsLocalShopBusy(run, _localPlayerId))
        {
            rejectReason = CrossroadRejectReason.LocalBusy;
            EmitRejectToast(rejectReason, run, _localPlayerId);
            return false;
        }

        if (!ValidateRoadStillUnlockable(run, actIndex, fingerprint, from, to, price, out rejectReason))
        {
            EmitRejectToast(rejectReason, run, 0UL);
            return false;
        }

        Player? localPlayer = run.GetPlayer(_localPlayerId);
        if (localPlayer == null)
        {
            rejectReason = CrossroadRejectReason.Stale;
            EmitRejectToast(rejectReason, run, 0UL);
            return false;
        }

        if (localPlayer.Gold < price)
        {
            rejectReason = CrossroadRejectReason.InsufficientGold;
            EmitRejectToast(rejectReason, run, _localPlayerId);
            return false;
        }

        double now = _host.GetTimeSeconds();
        if (IsHost)
        {
            // Lock locally before running host validation so no concurrent purchase can interleave.
            _pendingProposeLock = true;
            _pendingProposeDeadline = now + PendingProposeWatchdogSeconds;
            bool accepted = HostAcceptProposal(
                _localPlayerId,
                _buffer.CurrentLocation,
                actIndex,
                fingerprint,
                from,
                to,
                price,
                localPlayer.Gold,
                out rejectReason,
                out ulong rejectActor);
            if (!accepted)
            {
                _pendingProposeLock = false;
                EmitRejectToast(rejectReason, run, rejectActor);
                return false;
            }

            return true;
        }

        if (IsClient)
        {
            // Lock local shop BEFORE transmitting Propose so Reliable FIFO guarantees no purchase
            // message can follow Propose until Host responds with Cancel or ActionEnqueued settlement.
            _pendingProposeLock = true;
            _pendingProposeDeadline = now + PendingProposeWatchdogSeconds;
            _gameService.SendMessage(new ThingsCrossroadProposeMessage
            {
                Location = _buffer.CurrentLocation,
                ActIndex = actIndex,
                MapFingerprint = fingerprint,
                From = from,
                To = to,
                Price = price,
                LocalGold = localPlayer.Gold,
            });
            rejectReason = CrossroadRejectReason.None;
            return true;
        }

        rejectReason = CrossroadRejectReason.Stale;
        return false;
    }

    public bool TryVoteLocal(bool agree, out CrossroadRejectReason rejectReason)
    {
        EnsureRunLobbySubscribed();
        IRunState? run = ResolveRunState();
        if (_disposed || _localDisconnected || !_gameService.IsConnected)
        {
            rejectReason = CrossroadRejectReason.Disconnected;
            EmitRejectToast(rejectReason, run, 0UL);
            return false;
        }

        uint proposalId = ActiveProposalId;
        if (proposalId == 0 || run == null)
        {
            rejectReason = CrossroadRejectReason.Stale;
            return false;
        }

        if (!agree)
            return TryCancelOrDeclineLocal(CrossroadRejectReason.Declined, out rejectReason);

        if (_hostProposal is { } hp)
        {
            if (hp.IsCommitting || hp.AgreedGoldByPeer.ContainsKey(_localPlayerId))
            {
                rejectReason = CrossroadRejectReason.None;
                return false;
            }
            if (!hp.RequiredPayerIds.Contains(_localPlayerId))
            {
                rejectReason = CrossroadRejectReason.NotRequiredPayer;
                EmitRejectToast(rejectReason, run, _localPlayerId);
                return false;
            }
            if (_host.IsLocalShopBusy(run, _localPlayerId))
            {
                rejectReason = CrossroadRejectReason.LocalBusy;
                EmitRejectToast(rejectReason, run, _localPlayerId);
                return false;
            }
            Player? hostPlayer = run.GetPlayer(_localPlayerId);
            if (hostPlayer == null || hostPlayer.Gold < hp.Price)
            {
                rejectReason = CrossroadRejectReason.InsufficientGold;
                EmitRejectToast(rejectReason, run, _localPlayerId);
                return false;
            }

            _lockedProposalId = hp.ProposalId;
            _lockedDeadline = _host.GetTimeSeconds() + ClientLockWatchdogSeconds;
            _localVoteSentProposalId = hp.ProposalId;
            HostApplyVote(_localPlayerId, hp.ProposalId, agree: true, hostPlayer.Gold, CrossroadRejectReason.None);
            rejectReason = CrossroadRejectReason.None;
            return true;
        }

        if (_clientProposal is { } cp)
        {
            if (_localVoteSentProposalId == cp.ProposalId || Array.IndexOf(cp.AgreedPayerIds, _localPlayerId) >= 0)
            {
                rejectReason = CrossroadRejectReason.None;
                return false;
            }
            if (Array.IndexOf(cp.RequiredPayerIds, _localPlayerId) < 0)
            {
                rejectReason = CrossroadRejectReason.NotRequiredPayer;
                EmitRejectToast(rejectReason, run, _localPlayerId);
                return false;
            }
            if (_host.IsLocalShopBusy(run, _localPlayerId))
            {
                rejectReason = CrossroadRejectReason.LocalBusy;
                EmitRejectToast(rejectReason, run, _localPlayerId);
                return false;
            }
            Player? localPlayer = run.GetPlayer(_localPlayerId);
            if (localPlayer == null || localPlayer.Gold < cp.Price)
            {
                rejectReason = CrossroadRejectReason.InsufficientGold;
                EmitRejectToast(rejectReason, run, _localPlayerId);
                return false;
            }

            // Lock local shop BEFORE transmitting Vote(Agree) so no subsequent purchase can race ahead
            // of or after Host's ActionEnqueuedMessage.
            _lockedProposalId = cp.ProposalId;
            _lockedDeadline = _host.GetTimeSeconds() + ClientLockWatchdogSeconds;
            _localVoteSentProposalId = cp.ProposalId;
            _gameService.SendMessage(new ThingsCrossroadVoteMessage
            {
                Location = cp.Location,
                ProposalId = cp.ProposalId,
                Agree = true,
                LocalGold = localPlayer.Gold,
                DeclineReason = CrossroadRejectReason.None,
            });
            PublishView();
            rejectReason = CrossroadRejectReason.None;
            return true;
        }

        rejectReason = CrossroadRejectReason.Stale;
        return false;
    }

    public bool TryCancelLocal(out CrossroadRejectReason rejectReason) =>
        TryCancelOrDeclineLocal(CrossroadRejectReason.ProposerCancelled, out rejectReason);

    private bool TryCancelOrDeclineLocal(CrossroadRejectReason preferredReason, out CrossroadRejectReason rejectReason)
    {
        IRunState? run = ResolveRunState();
        if (_disposed || _localDisconnected || !_gameService.IsConnected)
        {
            rejectReason = CrossroadRejectReason.Disconnected;
            return false;
        }

        if (_hostProposal is { } hp)
        {
            if (hp.IsCommitting)
            {
                rejectReason = CrossroadRejectReason.None;
                return false;
            }
            CrossroadRejectReason reason = _localPlayerId == hp.ProposerNetId
                ? CrossroadRejectReason.ProposerCancelled
                : CrossroadRejectReason.Declined;
            HostCancelProposal(reason, _localPlayerId);
            rejectReason = CrossroadRejectReason.None;
            return true;
        }

        if (_clientProposal is { } cp)
        {
            if (_localCancelRequestedProposalId == cp.ProposalId)
            {
                rejectReason = CrossroadRejectReason.None;
                return false;
            }

            // CRITICAL: If this client already voted Agree (_lockedProposalId == cp.ProposalId),
            // do NOT unlock the local shop yet! Host may already have enqueued ActionEnqueuedMessage
            // before receiving our cancel vote; wait for ProposalCancelMessage or ExecuteAction settlement.
            _localCancelRequestedProposalId = cp.ProposalId;
            CrossroadRejectReason reason = _localPlayerId == cp.ProposerNetId
                ? CrossroadRejectReason.ProposerCancelled
                : (preferredReason == CrossroadRejectReason.ProposerCancelled
                    ? CrossroadRejectReason.Declined
                    : preferredReason);
            int localGold = run?.GetPlayer(_localPlayerId)?.Gold ?? 0;
            _gameService.SendMessage(new ThingsCrossroadVoteMessage
            {
                Location = cp.Location,
                ProposalId = cp.ProposalId,
                Agree = false,
                LocalGold = localGold,
                DeclineReason = reason,
            });
            PublishView();
            rejectReason = CrossroadRejectReason.None;
            return true;
        }

        rejectReason = CrossroadRejectReason.Stale;
        return false;
    }

    private void HandleProposeMessage(ThingsCrossroadProposeMessage message, ulong senderId)
    {
        if (_disposed || _localDisconnected || !IsHost)
            return;

        EnsureRunLobbySubscribed();
        if (message.Location != _buffer.CurrentLocation)
        {
            SendTargetedCancel(senderId, message.Location, 0U, CrossroadRejectReason.RoomChanged, senderId);
            return;
        }

        if (!HostAcceptProposal(
                senderId,
                message.Location,
                message.ActIndex,
                message.MapFingerprint,
                message.From,
                message.To,
                message.Price,
                message.LocalGold,
                out CrossroadRejectReason reason,
                out ulong actorNetId))
        {
            SendTargetedCancel(senderId, _buffer.CurrentLocation, 0U, reason, actorNetId);
        }
    }

    private bool HostAcceptProposal(
        ulong proposerNetId,
        RunLocation location,
        int actIndex,
        ulong fingerprint,
        MapCoord from,
        MapCoord to,
        int price,
        int reportedProposerGold,
        out CrossroadRejectReason rejectReason,
        out ulong rejectActorNetId)
    {
        rejectActorNetId = 0UL;
        IRunState? run = ResolveRunState();
        if (run == null || Sts2VersionSeam.IsBlitz(run))
        {
            rejectReason = CrossroadRejectReason.Stale;
            return false;
        }

        if (!_host.CanEnqueueNow(run, null, out rejectReason))
            return false;

        if (!Crossroads.RequiresMultiplayerShopVote(run))
        {
            rejectReason = CrossroadRejectReason.RoomChanged;
            return false;
        }

        if (_hostProposal != null)
        {
            rejectReason = CrossroadRejectReason.ProposalAlreadyActive;
            return false;
        }

        if (!ValidateRoadStillUnlockable(run, actIndex, fingerprint, from, to, price, out rejectReason))
            return false;

        ulong[] required = _host.GetConnectedPayerIds(run, _gameService);
        if (required.Length == 0)
        {
            rejectReason = CrossroadRejectReason.NoPlayers;
            return false;
        }

        if (Array.IndexOf(required, proposerNetId) < 0)
        {
            rejectReason = CrossroadRejectReason.NotRequiredPayer;
            rejectActorNetId = proposerNetId;
            return false;
        }

        Player? proposer = run.GetPlayer(proposerNetId);
        if (proposer == null)
        {
            rejectReason = CrossroadRejectReason.Stale;
            return false;
        }

        if (proposer.Gold != reportedProposerGold)
        {
            rejectReason = CrossroadRejectReason.GoldChanged;
            rejectActorNetId = proposerNetId;
            return false;
        }

        for (int i = 0; i < required.Length; i++)
        {
            Player? member = run.GetPlayer(required[i]);
            if (member == null)
            {
                rejectReason = CrossroadRejectReason.Stale;
                return false;
            }
            if (member.Gold < price)
            {
                rejectReason = CrossroadRejectReason.InsufficientGold;
                rejectActorNetId = member.NetId;
                return false;
            }
        }

        double now = _host.GetTimeSeconds();
        uint proposalId = ++_nextProposalId;
        if (proposalId == 0)
            proposalId = ++_nextProposalId;

        var proposal = new HostProposal
        {
            ProposalId = proposalId,
            ProposerNetId = proposerNetId,
            Location = location,
            ActIndex = actIndex,
            MapFingerprint = fingerprint,
            From = from,
            To = to,
            Price = price,
            RequiredPayerIds = [.. required],
            AgreedGoldByPeer = new Dictionary<ulong, int>(required.Length)
            {
                [proposerNetId] = reportedProposerGold,
            },
            ExpiresAt = now + HostTimeoutSeconds,
        };

        _hostProposal = proposal;
        _localCancelRequestedProposalId = 0;

        if (proposerNetId == _localPlayerId)
        {
            _pendingProposeLock = false;
            _lockedProposalId = proposalId;
            _lockedDeadline = now + ClientLockWatchdogSeconds;
            _localVoteSentProposalId = proposalId;
        }
        else
        {
            _localVoteSentProposalId = 0;
            _host.OnDismissLocalConfirmPopup();
        }

        if (proposal.RequiredPayerIds.Count == 1)
        {
            // Solo-connected in a multiplayer run: commit immediately through ActionQueueSynchronizer.
            HostTryCommitProposal();
        }
        else
        {
            HostBroadcastProposalState(proposal, now);
            PublishView();
        }

        rejectReason = CrossroadRejectReason.None;
        return true;
    }

    private void HandleVoteMessage(ThingsCrossroadVoteMessage message, ulong senderId)
    {
        if (_disposed || _localDisconnected || !IsHost)
            return;

        EnsureRunLobbySubscribed();
        HostApplyVote(senderId, message.ProposalId, message.Agree, message.LocalGold, message.DeclineReason);
    }

    private void HostApplyVote(
        ulong voterNetId,
        uint proposalId,
        bool agree,
        int reportedLocalGold,
        CrossroadRejectReason declineReason)
    {
        if (_hostProposal is not { } proposal ||
            proposal.ProposalId != proposalId ||
            proposal.IsCommitting)
        {
            return;
        }

        if (!proposal.RequiredPayerIds.Contains(voterNetId))
            return;

        if (!agree)
        {
            CrossroadRejectReason reason = voterNetId == proposal.ProposerNetId
                ? CrossroadRejectReason.ProposerCancelled
                : (declineReason == CrossroadRejectReason.None
                    ? CrossroadRejectReason.Declined
                    : declineReason);
            HostCancelProposal(reason, voterNetId);
            return;
        }

        IRunState? run = ResolveRunState();
        if (!ValidateHostProposalContext(run, proposal, out CrossroadRejectReason invalidReason))
        {
            HostCancelProposal(invalidReason, 0UL);
            return;
        }

        Player? voter = run!.GetPlayer(voterNetId);
        if (voter == null)
        {
            HostCancelProposal(CrossroadRejectReason.Stale, voterNetId);
            return;
        }

        if (voter.Gold != reportedLocalGold)
        {
            HostCancelProposal(CrossroadRejectReason.GoldChanged, voterNetId);
            return;
        }

        if (voter.Gold < proposal.Price)
        {
            HostCancelProposal(CrossroadRejectReason.InsufficientGold, voterNetId);
            return;
        }

        proposal.AgreedGoldByPeer[voterNetId] = reportedLocalGold;

        if (!VerifyHostProposalGold(run, proposal, out CrossroadRejectReason goldReason, out ulong goldActor))
        {
            HostCancelProposal(goldReason, goldActor);
            return;
        }

        if (HaveAllRequiredAgreed(proposal))
        {
            HostTryCommitProposal();
        }
        else
        {
            HostBroadcastProposalState(proposal, _host.GetTimeSeconds());
            PublishView();
        }
    }

    private void HostTryCommitProposal()
    {
        if (_hostProposal is not { } proposal || proposal.IsCommitting)
            return;

        IRunState? run = ResolveRunState();
        if (!ValidateHostProposalContext(run, proposal, out CrossroadRejectReason invalidReason))
        {
            HostCancelProposal(invalidReason, 0UL);
            return;
        }

        // Cross-check live connectivity right before committing in case a disconnect occurred
        // at the transport layer before RemotePlayerDisconnected propagated.
        HashSet<ulong> liveConnected = [.. _host.GetConnectedPayerIds(run!, _gameService)];
        for (int i = proposal.RequiredPayerIds.Count - 1; i >= 0; i--)
        {
            ulong id = proposal.RequiredPayerIds[i];
            if (!liveConnected.Contains(id))
            {
                proposal.RequiredPayerIds.RemoveAt(i);
                proposal.AgreedGoldByPeer.Remove(id);
                if (proposal.RequiredPayerIds.Count == 0)
                {
                    HostCancelProposal(CrossroadRejectReason.NoPlayers, id);
                    return;
                }
                if (id == proposal.ProposerNetId)
                {
                    HostCancelProposal(CrossroadRejectReason.ProposerCancelled, id);
                    return;
                }
            }
        }

        if (!HaveAllRequiredAgreed(proposal))
        {
            HostBroadcastProposalState(proposal, _host.GetTimeSeconds());
            PublishView();
            return;
        }

        if (!VerifyHostProposalGold(run!, proposal, out CrossroadRejectReason goldReason, out ulong goldActor))
        {
            HostCancelProposal(goldReason, goldActor);
            return;
        }

        ulong[] canonicalPayers = Crossroads.CanonicalizePayerIds(run!, proposal.RequiredPayerIds);
        if (canonicalPayers.Length == 0)
        {
            HostCancelProposal(CrossroadRejectReason.NoPlayers, 0UL);
            return;
        }

        // ActionQueueSynchronizer.RequestEnqueue on Host tags ActionEnqueuedMessage.playerId with
        // Host's NetId, so construct the action owned by Host for matching player queue slots on all peers.
        Player? ownerPlayer = run!.GetPlayer(_localPlayerId) ?? run.GetPlayer(canonicalPayers[0]);
        if (ownerPlayer == null)
        {
            HostCancelProposal(CrossroadRejectReason.Stale, 0UL);
            return;
        }

        double now = _host.GetTimeSeconds();
        proposal.IsCommitting = true;
        proposal.CommitAt = now;
        _pendingHostCommit = new PendingHostCommit(
            proposal.ProposalId,
            ownerPlayer.NetId,
            proposal.ActIndex,
            proposal.MapFingerprint,
            proposal.From,
            proposal.To,
            proposal.Price,
            canonicalPayers);

        var action = new ThingsUnlockCrossroadAction(
            ownerPlayer,
            proposal.ActIndex,
            proposal.MapFingerprint,
            proposal.From,
            proposal.To,
            proposal.Price,
            canonicalPayers,
            allowInMultiplayerShop: true,
            proposalId: proposal.ProposalId,
            hasExplicitPayerIds: true);

        PublishView();

        try
        {
            _host.EnqueueUnlockAction(action);
        }
        catch (Exception ex)
        {
            Log.Error($"STS2_Things: failed to enqueue committed crossroad shop proposal {proposal.ProposalId}: {ex}");
            if (_hostProposal?.ProposalId == proposal.ProposalId)
                HostCancelProposal(CrossroadRejectReason.Stale, 0UL);
        }
        finally
        {
            _pendingHostCommit = null;
        }
    }

    private void HostCancelProposal(CrossroadRejectReason reason, ulong actorNetId, bool showLocalToast = true)
    {
        if (_hostProposal is not { } proposal)
            return;

        uint proposalId = proposal.ProposalId;
        RunLocation location = proposal.Location;
        _hostProposal = null;
        _pendingHostCommit = null;
        if (proposalId > _highestCompletedProposalId)
            _highestCompletedProposalId = proposalId;

        if (_lockedProposalId == proposalId)
            _lockedProposalId = 0;
        if (_localVoteSentProposalId == proposalId)
            _localVoteSentProposalId = 0;
        if (_localCancelRequestedProposalId == proposalId)
            _localCancelRequestedProposalId = 0;
        _pendingProposeLock = false;

        if (_gameService.IsConnected && !_localDisconnected)
        {
            _gameService.SendMessage(new ThingsCrossroadProposalCancelMessage
            {
                Location = location,
                ProposalId = proposalId,
                Reason = reason,
                ActorNetId = actorNetId,
            });
        }

        PublishView();
        if (showLocalToast && reason != CrossroadRejectReason.None)
            EmitRejectToast(reason, ResolveRunState(), actorNetId);
    }

    private void HostBroadcastProposalState(HostProposal proposal, double now)
    {
        if (!_gameService.IsConnected || _localDisconnected)
            return;

        float remaining = MathF.Max(0f, (float)(proposal.ExpiresAt - now));
        ulong[] required = proposal.RequiredPayerIds.ToArray();
        var agreed = new List<ulong>(proposal.AgreedGoldByPeer.Count);
        for (int i = 0; i < required.Length; i++)
        {
            if (proposal.AgreedGoldByPeer.ContainsKey(required[i]))
                agreed.Add(required[i]);
        }

        _gameService.SendMessage(new ThingsCrossroadProposalStateMessage
        {
            Location = proposal.Location,
            ProposalId = proposal.ProposalId,
            ProposerNetId = proposal.ProposerNetId,
            ActIndex = proposal.ActIndex,
            MapFingerprint = proposal.MapFingerprint,
            From = proposal.From,
            To = proposal.To,
            Price = proposal.Price,
            RequiredPayerIds = required,
            AgreedPayerIds = agreed.ToArray(),
            RemainingSeconds = remaining,
        });
    }

    private void SendTargetedCancel(
        ulong recipientNetId,
        RunLocation location,
        uint proposalId,
        CrossroadRejectReason reason,
        ulong actorNetId)
    {
        if (!_gameService.IsConnected || _localDisconnected || recipientNetId == _localPlayerId)
            return;

        _gameService.SendMessage(new ThingsCrossroadProposalCancelMessage
        {
            Location = location,
            ProposalId = proposalId,
            Reason = reason,
            ActorNetId = actorNetId,
        }, recipientNetId);
    }

    private void HandleProposalStateMessage(ThingsCrossroadProposalStateMessage message, ulong senderId)
    {
        if (_disposed || _localDisconnected || !IsClient || !IsFromSessionHost(senderId))
            return;

        if (message.ProposalId == 0 || message.ProposalId <= _highestCompletedProposalId)
            return;

        if (message.Location != _buffer.CurrentLocation)
            return;

        double now = _host.GetTimeSeconds();
        bool isNewProposal = _clientProposal == null || _clientProposal.ProposalId != message.ProposalId;
        ulong[] required = message.RequiredPayerIds != null ? (ulong[])message.RequiredPayerIds.Clone() : [];
        ulong[] agreed = message.AgreedPayerIds != null ? (ulong[])message.AgreedPayerIds.Clone() : [];

        _clientProposal = new ClientProposal
        {
            ProposalId = message.ProposalId,
            ProposerNetId = message.ProposerNetId,
            Location = message.Location,
            ActIndex = message.ActIndex,
            MapFingerprint = message.MapFingerprint,
            From = message.From,
            To = message.To,
            Price = message.Price,
            RequiredPayerIds = required,
            AgreedPayerIds = agreed,
            LocalExpiresAt = now + MathF.Max(0f, message.RemainingSeconds),
        };

        if (message.ProposerNetId == _localPlayerId)
        {
            // Promote client's pre-transmit propose lock into the authoritative proposal lock.
            _pendingProposeLock = false;
            _lockedProposalId = message.ProposalId;
            _lockedDeadline = now + ClientLockWatchdogSeconds;
            _localVoteSentProposalId = message.ProposalId;
        }
        else if (isNewProposal)
        {
            _localCancelRequestedProposalId = 0;
            _host.OnDismissLocalConfirmPopup();
        }

        if (Array.IndexOf(agreed, _localPlayerId) >= 0)
        {
            _lockedProposalId = message.ProposalId;
            _lockedDeadline = Math.Max(_lockedDeadline, now + ClientLockWatchdogSeconds);
            _localVoteSentProposalId = message.ProposalId;
        }

        PublishView();
    }

    private void HandleProposalCancelMessage(ThingsCrossroadProposalCancelMessage message, ulong senderId)
    {
        if (_disposed || _localDisconnected || !IsClient || !IsFromSessionHost(senderId))
            return;

        IRunState? run = ResolveRunState();
        if (message.ProposalId == 0)
        {
            // Targeted rejection for our pending Propose OR a rejected non-shop enqueue request.
            // Never clears an unrelated active proposal proposed by another teammate.
            _pendingProposeLock = false;
            if (message.Reason != CrossroadRejectReason.None)
                EmitRejectToast(message.Reason, run, message.ActorNetId);
            PublishView();
            return;
        }

        if (message.ProposalId > _highestCompletedProposalId)
            _highestCompletedProposalId = message.ProposalId;

        bool matched = false;
        if (_clientProposal is { } cp && cp.ProposalId == message.ProposalId)
        {
            _clientProposal = null;
            matched = true;
        }

        if (_lockedProposalId == message.ProposalId)
        {
            _lockedProposalId = 0;
            matched = true;
        }

        if (_localVoteSentProposalId == message.ProposalId)
            _localVoteSentProposalId = 0;
        if (_localCancelRequestedProposalId == message.ProposalId)
            _localCancelRequestedProposalId = 0;

        if (matched)
        {
            PublishView();
            if (message.Reason != CrossroadRejectReason.None)
                EmitRejectToast(message.Reason, run, message.ActorNetId);
        }
    }

    public bool PrepareHostActionEnqueue(
        ActionQueueSynchronizer? synchronizer,
        ThingsUnlockCrossroadAction action,
        ulong actionOwnerId)
    {
        if (!IsHost)
            return true;

        IRunState? run = action.Player.RunState ?? ResolveRunState();
        bool isAuthorizedShopCommit = false;
        if (_pendingHostCommit is { } pending &&
            action.AllowInMultiplayerShop &&
            action.ProposalId == pending.ProposalId &&
            actionOwnerId == pending.OwnerNetId &&
            action.Act == pending.ActIndex &&
            action.Fingerprint == pending.MapFingerprint &&
            action.From == pending.From &&
            action.To == pending.To &&
            action.Price == pending.Price &&
            action.HasExplicitPayerIds &&
            action.PayerIds != null &&
            action.PayerIds.AsSpan().SequenceEqual(pending.PayerIds))
        {
            isAuthorizedShopCommit = true;
            _pendingHostCommit = null;
        }
        else
        {
            // Strip any unverified shop flags / ProposalId and authoritatively stamp connected payers.
            action.ClearShopAuthorization();
            if (run != null)
            {
                ulong[] connectedPayers = _host.GetConnectedPayerIds(run, _gameService);
                action.StampHostPayers(connectedPayers);
            }
        }

        if (!_host.CanEnqueueNow(run, synchronizer, out CrossroadRejectReason blockReason))
        {
            if (isAuthorizedShopCommit && _hostProposal?.ProposalId == action.ProposalId)
            {
                HostCancelProposal(blockReason, 0UL);
            }
            else if (actionOwnerId == _localPlayerId)
            {
                EmitRejectToast(blockReason, run, actionOwnerId);
            }
            else
            {
                SendTargetedCancel(actionOwnerId, _buffer.CurrentLocation, 0U, blockReason, actionOwnerId);
            }
            return false;
        }

        // For multiplayer shop rooms without an authorized 2PC commit, AllowInMultiplayerShop remains false
        // so ExecuteAction deterministically rejects with DisabledInMultiplayerShop (ShopVoteRequired).
        return true;
    }

    public void NotifyCommitSettled(
        uint proposalId,
        CrossroadPurchaseResult result,
        ulong shortPlayerNetId,
        MapCoord to,
        int price)
    {
        if (proposalId == 0)
            return;

        if (proposalId > _highestCompletedProposalId)
            _highestCompletedProposalId = proposalId;

        if (_hostProposal is { } hp && hp.ProposalId == proposalId)
            _hostProposal = null;
        if (_clientProposal is { } cp && cp.ProposalId == proposalId)
            _clientProposal = null;
        if (_pendingHostCommit is { } pending && pending.ProposalId == proposalId)
            _pendingHostCommit = null;

        if (_lockedProposalId == proposalId)
            _lockedProposalId = 0;
        if (_localVoteSentProposalId == proposalId)
            _localVoteSentProposalId = 0;
        if (_localCancelRequestedProposalId == proposalId)
            _localCancelRequestedProposalId = 0;
        _pendingProposeLock = false;

        PublishView();
        NotifyActionOutcomeToast(result, shortPlayerNetId, ResolveRunState(), to, price);
    }

    public void NotifyCommitCancelled(uint proposalId)
    {
        if (proposalId == 0)
            return;

        if (proposalId > _highestCompletedProposalId)
            _highestCompletedProposalId = proposalId;

        bool wasActive = false;
        if (_hostProposal is { } hp && hp.ProposalId == proposalId)
        {
            _hostProposal = null;
            wasActive = true;
        }
        if (_clientProposal is { } cp && cp.ProposalId == proposalId)
        {
            _clientProposal = null;
            wasActive = true;
        }
        if (_pendingHostCommit is { } pending && pending.ProposalId == proposalId)
            _pendingHostCommit = null;

        if (_lockedProposalId == proposalId)
        {
            _lockedProposalId = 0;
            wasActive = true;
        }
        if (_localVoteSentProposalId == proposalId)
            _localVoteSentProposalId = 0;
        if (_localCancelRequestedProposalId == proposalId)
            _localCancelRequestedProposalId = 0;
        _pendingProposeLock = false;

        if (wasActive)
        {
            PublishView();
            EmitRejectToast(CrossroadRejectReason.RoomChanged, ResolveRunState(), 0UL);
        }
    }

    internal void NotifyActionOutcomeToast(
        CrossroadPurchaseResult result,
        ulong shortPlayerNetId,
        IRunState? run,
        MapCoord to,
        int price)
    {
        if (result == CrossroadPurchaseResult.Purchased)
        {
            MapPointType pointType = run?.Map?.GetPoint(to)?.PointType ?? MapPointType.Unassigned;
            string roomName = CrossroadMultiplayerSync.FormatRoomName(pointType);
            string msg = CrossroadMultiplayerSync.FormatLoc(
                "THINGS_CROSSROAD_TOAST_UNLOCKED",
                $"已开通前往「{roomName}」的横路（每人 {price} 金币）",
                ("Room", roomName),
                ("Price", price));
            _host.OnToast(msg, CrossroadToastTone.Success, CrossroadRejectReason.None, 0UL);
            return;
        }

        EmitRejectToast(Crossroads.ToRejectReason(result), run, shortPlayerNetId);
    }

    public void NotifyPeerDisconnected(ulong peerId)
    {
        if (_disposed || _localDisconnected || !IsHost)
            return;

        if (_hostProposal is not { } proposal || proposal.IsCommitting)
            return;

        if (!proposal.RequiredPayerIds.Remove(peerId))
            return;

        proposal.AgreedGoldByPeer.Remove(peerId);

        if (proposal.RequiredPayerIds.Count == 0)
        {
            HostCancelProposal(CrossroadRejectReason.NoPlayers, peerId);
            return;
        }

        if (peerId == proposal.ProposerNetId)
        {
            HostCancelProposal(CrossroadRejectReason.ProposerCancelled, peerId);
            return;
        }

        if (HaveAllRequiredAgreed(proposal))
        {
            HostTryCommitProposal();
        }
        else
        {
            HostBroadcastProposalState(proposal, _host.GetTimeSeconds());
            PublishView();
        }
    }

    public void NotifyPlayerRejoined(ulong peerId)
    {
        if (_disposed || _localDisconnected || !IsHost)
            return;

        if (_hostProposal is { IsCommitting: false })
            HostCancelProposal(CrossroadRejectReason.PlayerRejoined, peerId);
    }

    public void NotifyRoomTransition(CrossroadRejectReason reason, RunLocation? incomingLocation = null)
    {
        if (_disposed)
            return;

        if (_hostProposal is { } hp)
        {
            if (incomingLocation.HasValue && incomingLocation.Value == hp.Location)
                return;

            if (!hp.IsCommitting)
            {
                HostCancelProposal(reason, 0UL, showLocalToast: true);
            }
            else
            {
                _hostProposal = null;
                _pendingHostCommit = null;
                ClearAllLocalLocksAndViews();
                EmitRejectToast(reason, ResolveRunState(), 0UL);
            }
            _host.OnDismissLocalConfirmPopup();
            return;
        }

        bool hadClientState = _clientProposal != null || IsLocalShopLocked;
        if (_clientProposal is { } cp && incomingLocation.HasValue && incomingLocation.Value == cp.Location)
            return;

        if (hadClientState)
        {
            ClearAllLocalLocksAndViews();
            EmitRejectToast(reason, ResolveRunState(), 0UL);
        }
        _host.OnDismissLocalConfirmPopup();
    }

    public void Tick(double? nowSecondsOverride = null)
    {
        if (_disposed || _localDisconnected)
            return;

        EnsureRunLobbySubscribed();
        double now = nowSecondsOverride ?? _host.GetTimeSeconds();
        IRunState? run = ResolveRunState();

        if (_hostProposal is { } hp)
        {
            if (hp.IsCommitting)
            {
                if (now >= hp.CommitAt + HostCommitWatchdogSeconds)
                    HostCancelProposal(CrossroadRejectReason.TimedOut, 0UL);
                return;
            }

            if (!ValidateHostProposalContext(run, hp, out CrossroadRejectReason invalidReason))
            {
                HostCancelProposal(invalidReason, 0UL);
                return;
            }

            if (now >= hp.ExpiresAt)
            {
                HostCancelProposal(CrossroadRejectReason.TimedOut, 0UL);
                return;
            }

            if (!VerifyHostProposalGold(run!, hp, out CrossroadRejectReason goldReason, out ulong goldActor))
            {
                HostCancelProposal(goldReason, goldActor);
                return;
            }

            return;
        }

        if (IsClient)
        {
            if (_clientProposal is { } cp)
            {
                if (run == null ||
                    cp.Location != _buffer.CurrentLocation ||
                    !Crossroads.RequiresMultiplayerShopVote(run) ||
                    Crossroads.IsFakeMerchantFightStarted(run) ||
                    (CombatManager.Instance is { } combat && (combat.IsInProgress || combat.IsStarting)))
                {
                    CrossroadRejectReason reason =
                        (Crossroads.IsFakeMerchantFightStarted(run) ||
                         CombatManager.Instance is { } cm && (cm.IsInProgress || cm.IsStarting))
                            ? CrossroadRejectReason.CombatStarted
                            : CrossroadRejectReason.RoomChanged;
                    ClearAllLocalLocksAndViews();
                    EmitRejectToast(reason, run, 0UL);
                    return;
                }

                if (_lockedProposalId == 0 && now >= cp.LocalExpiresAt + 5.0)
                {
                    _clientProposal = null;
                    PublishView();
                    EmitRejectToast(CrossroadRejectReason.TimedOut, run, 0UL);
                    return;
                }
            }

            if (_pendingProposeLock && now >= _pendingProposeDeadline)
            {
                _pendingProposeLock = false;
                PublishView();
                EmitRejectToast(CrossroadRejectReason.TimedOut, run, 0UL);
            }

            if (_lockedProposalId != 0 && now >= _lockedDeadline)
            {
                ClearAllLocalLocksAndViews();
                EmitRejectToast(CrossroadRejectReason.TimedOut, run, 0UL);
            }
        }
    }

    public CrossroadProposalViewState? BuildCurrentViewState(double? nowSecondsOverride = null)
    {
        if (_disposed || _localDisconnected)
            return null;

        double now = nowSecondsOverride ?? _host.GetTimeSeconds();
        IRunState? run = ResolveRunState();
        int totalPlayers = run?.Players.Count ?? 0;
        int localGold = run?.GetPlayer(_localPlayerId)?.Gold ?? 0;
        bool busy = _host.IsLocalShopBusy(run, _localPlayerId);

        if (_hostProposal is { } hp)
        {
            ulong[] required = hp.RequiredPayerIds.ToArray();
            var agreed = new List<ulong>(hp.AgreedGoldByPeer.Count);
            for (int i = 0; i < required.Length; i++)
            {
                if (hp.AgreedGoldByPeer.ContainsKey(required[i]))
                    agreed.Add(required[i]);
            }
            MapPointType pointType = run?.Map?.GetPoint(hp.To)?.PointType ?? MapPointType.Unassigned;
            return new CrossroadProposalViewState(
                hp.ProposalId,
                hp.ProposerNetId,
                _host.FormatPlayerName(run, hp.ProposerNetId),
                hp.ActIndex,
                hp.From,
                hp.To,
                pointType,
                CrossroadMultiplayerSync.FormatRoomName(pointType),
                hp.Price,
                required,
                agreed.ToArray(),
                Math.Max(totalPlayers, required.Length),
                Math.Max(0, totalPlayers - required.Length),
                MathF.Max(0f, (float)(hp.ExpiresAt - now)),
                HostTimeoutSeconds,
                hp.ProposerNetId == _localPlayerId,
                Array.IndexOf(required, _localPlayerId) >= 0,
                hp.AgreedGoldByPeer.ContainsKey(_localPlayerId),
                _localCancelRequestedProposalId == hp.ProposalId,
                hp.IsCommitting,
                busy,
                localGold);
        }

        if (_clientProposal is { } cp)
        {
            bool hasAgreed = _localVoteSentProposalId == cp.ProposalId
                || Array.IndexOf(cp.AgreedPayerIds, _localPlayerId) >= 0;
            ulong[] agreed = cp.AgreedPayerIds;
            if (hasAgreed && Array.IndexOf(agreed, _localPlayerId) < 0)
                agreed = [.. agreed, _localPlayerId];
            MapPointType pointType = run?.Map?.GetPoint(cp.To)?.PointType ?? MapPointType.Unassigned;
            return new CrossroadProposalViewState(
                cp.ProposalId,
                cp.ProposerNetId,
                _host.FormatPlayerName(run, cp.ProposerNetId),
                cp.ActIndex,
                cp.From,
                cp.To,
                pointType,
                CrossroadMultiplayerSync.FormatRoomName(pointType),
                cp.Price,
                (ulong[])cp.RequiredPayerIds.Clone(),
                agreed,
                Math.Max(totalPlayers, cp.RequiredPayerIds.Length),
                Math.Max(0, totalPlayers - cp.RequiredPayerIds.Length),
                MathF.Max(0f, (float)(cp.LocalExpiresAt - now)),
                HostTimeoutSeconds,
                cp.ProposerNetId == _localPlayerId,
                Array.IndexOf(cp.RequiredPayerIds, _localPlayerId) >= 0,
                hasAgreed,
                _localCancelRequestedProposalId == cp.ProposalId,
                IsCommitting: false,
                busy,
                localGold);
        }

        return null;
    }

    private bool ValidateHostProposalContext(IRunState? run, HostProposal proposal, out CrossroadRejectReason reason)
    {
        if (run == null || Sts2VersionSeam.IsBlitz(run))
        {
            reason = CrossroadRejectReason.Stale;
            return false;
        }

        if (CombatManager.Instance is { } combat && (combat.IsInProgress || combat.IsStarting))
        {
            reason = CrossroadRejectReason.CombatStarted;
            return false;
        }

        if (Crossroads.IsFakeMerchantFightStarted(run))
        {
            reason = CrossroadRejectReason.CombatStarted;
            return false;
        }

        if (!_host.CanEnqueueNow(run, null, out CrossroadRejectReason enqueueReason))
        {
            reason = enqueueReason == CrossroadRejectReason.CombatInProgress
                ? CrossroadRejectReason.CombatStarted
                : CrossroadRejectReason.RoomChanged;
            return false;
        }

        if (proposal.Location != _buffer.CurrentLocation || !Crossroads.RequiresMultiplayerShopVote(run))
        {
            reason = CrossroadRejectReason.RoomChanged;
            return false;
        }

        return ValidateRoadStillUnlockable(
            run,
            proposal.ActIndex,
            proposal.MapFingerprint,
            proposal.From,
            proposal.To,
            proposal.Price,
            out reason);
    }

    private static bool ValidateRoadStillUnlockable(
        IRunState run,
        int actIndex,
        ulong fingerprint,
        MapCoord from,
        MapCoord to,
        int price,
        out CrossroadRejectReason reason)
    {
        int expectedPrice = CrossroadPlan.PriceForAct(actIndex);
        if (run.CurrentActIndex != actIndex || price != expectedPrice || run.Map == null ||
            CrossroadPlan.Fingerprint(run.Map) != fingerprint)
        {
            reason = CrossroadRejectReason.Stale;
            return false;
        }

        RunState? runState = run as RunState;
        if (run.CurrentMapCoord != from || (runState != null && runState.VisitedMapCoords.Contains(to)))
        {
            reason = CrossroadRejectReason.NotAtRoad;
            return false;
        }

        var plan = runState != null
            ? Crossroads.Ledger(runState)?.EnsurePlan(runState, run.Map, actIndex)
            : null;
        var road = plan?.Roads.FirstOrDefault(r => r.Touches(from) && r.Other(from) == to);
        if (road == null)
        {
            reason = CrossroadRejectReason.Stale;
            return false;
        }
        if (road.IsOpen)
        {
            reason = CrossroadRejectReason.AlreadyOpen;
            return false;
        }
        if (run.Map.GetPoint(from) is not { } source || run.Map.GetPoint(to) is not { } destination ||
            source.Children.Contains(destination) || destination.Children.Contains(source))
        {
            reason = CrossroadRejectReason.Stale;
            return false;
        }

        reason = CrossroadRejectReason.None;
        return true;
    }

    private static bool VerifyHostProposalGold(
        IRunState run,
        HostProposal proposal,
        out CrossroadRejectReason reason,
        out ulong actorNetId)
    {
        for (int i = 0; i < proposal.RequiredPayerIds.Count; i++)
        {
            ulong id = proposal.RequiredPayerIds[i];
            Player? member = run.GetPlayer(id);
            if (member == null)
            {
                reason = CrossroadRejectReason.Stale;
                actorNetId = id;
                return false;
            }
            if (proposal.AgreedGoldByPeer.TryGetValue(id, out int agreedGold) && member.Gold != agreedGold)
            {
                reason = CrossroadRejectReason.GoldChanged;
                actorNetId = id;
                return false;
            }
            if (member.Gold < proposal.Price)
            {
                reason = CrossroadRejectReason.InsufficientGold;
                actorNetId = id;
                return false;
            }
        }

        reason = CrossroadRejectReason.None;
        actorNetId = 0UL;
        return true;
    }

    private static bool HaveAllRequiredAgreed(HostProposal proposal)
    {
        if (proposal.RequiredPayerIds.Count == 0 ||
            proposal.AgreedGoldByPeer.Count < proposal.RequiredPayerIds.Count)
        {
            return false;
        }

        for (int i = 0; i < proposal.RequiredPayerIds.Count; i++)
        {
            if (!proposal.AgreedGoldByPeer.ContainsKey(proposal.RequiredPayerIds[i]))
                return false;
        }

        return true;
    }

    private void ClearAllLocalLocksAndViews()
    {
        _clientProposal = null;
        _pendingProposeLock = false;
        _lockedProposalId = 0;
        _localVoteSentProposalId = 0;
        _localCancelRequestedProposalId = 0;
        PublishView();
    }

    private void PublishView()
    {
        _host.OnProposalViewChanged(BuildCurrentViewState());
    }

    private void EmitRejectToast(CrossroadRejectReason reason, IRunState? run, ulong actorNetId)
    {
        if (reason == CrossroadRejectReason.None)
            return;

        string actorName = actorNetId != 0 ? _host.FormatPlayerName(run, actorNetId) : string.Empty;
        (string text, CrossroadToastTone tone) = CrossroadMultiplayerSync.FormatRejectToast(reason, actorName);
        _host.OnToast(text, tone, reason, actorNetId);
    }

    private void HandleLocalDisconnected(NetErrorInfo _)
    {
        _localDisconnected = true;
        _hostProposal = null;
        _pendingHostCommit = null;
        ClearAllLocalLocksAndViews();
    }

    private void HandleHostClientDisconnected(ulong peerId, NetErrorInfo _)
    {
        NotifyPeerDisconnected(peerId);
    }

    private void HandleRunLobbyPlayerRejoined(RunLobbyPlayer player)
    {
        NotifyPlayerRejoined(player.id);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        _buffer.UnregisterMessageHandler<ThingsCrossroadProposeMessage>(HandleProposeMessage);
        _buffer.UnregisterMessageHandler<ThingsCrossroadProposalStateMessage>(HandleProposalStateMessage);
        _buffer.UnregisterMessageHandler<ThingsCrossroadVoteMessage>(HandleVoteMessage);
        _buffer.UnregisterMessageHandler<ThingsCrossroadProposalCancelMessage>(HandleProposalCancelMessage);

        _gameService.Disconnected -= HandleLocalDisconnected;
        if (_gameService is INetHostGameService hostService)
            hostService.ClientDisconnected -= HandleHostClientDisconnected;

        if (_subscribedRunLobby != null)
        {
            _subscribedRunLobby.RemotePlayerDisconnected -= NotifyPeerDisconnected;
            _subscribedRunLobby.PlayerRejoined -= HandleRunLobbyPlayerRejoined;
            _subscribedRunLobby = null;
        }

        if (_registeredForRunRouting && _playerCollection is IRunState run)
            CrossroadMultiplayerSync.UnregisterSessionForRun(run, this);

        _hostProposal = null;
        _pendingHostCommit = null;
        ClearAllLocalLocksAndViews();
    }
}

public static class CrossroadMultiplayerSync
{
    private static readonly ConditionalWeakTable<OneOffSynchronizer, CrossroadMultiplayerSession> SessionsBySync = new();
    private static readonly ConditionalWeakTable<IRunState, CrossroadMultiplayerSession> SessionsByRun = new();
    private static readonly ConditionalWeakTable<RunLocationTargetedMessageBuffer, CrossroadMultiplayerSession> SessionsByBuffer = new();

    private static CrossroadMultiplayerSession? _activeSession;

    private static int _localPurchasesInFlight;
    private static int _purchaseGeneration;

    // Cached reflection into MerchantBargainManager (owned read-only outside Map/).
    private static readonly FieldInfo? BargainInventoryStatesField =
        AccessTools.Field(typeof(MerchantBargainManager), "InventoryStates");
    private static MethodInfo? _bargainTryGetValueMethod;
    private static PropertyInfo? _bargainSessionProp;
    private static PropertyInfo? _bargainFightInProgressProp;
    private static bool _bargainReflectionResolved;

    // Internal testability hook for simulating overlay/bargain/purchase busyness in headless probes.
    internal static Func<IRunState?, ulong, bool>? LocalShopBusyOverride { get; set; }

    public static event Action? DismissLocalConfirmPopupsRequested;

    public static CrossroadMultiplayerSession? ActiveSession => _activeSession;

    public static int LocalPurchasesInFlight => Volatile.Read(ref _localPurchasesInFlight);

    public static bool IsLocalShopLocked => _activeSession?.IsLocalShopLocked == true;

    public static bool HasActiveProposal => _activeSession?.HasActiveProposal == true;

    internal static void RegisterSessionForRun(IRunState run, CrossroadMultiplayerSession session)
    {
        SessionsByRun.Remove(run);
        SessionsByRun.Add(run, session);
        SessionsByBuffer.Remove(session.Buffer);
        SessionsByBuffer.Add(session.Buffer, session);
    }

    internal static void UnregisterSessionForRun(IRunState run, CrossroadMultiplayerSession session)
    {
        if (SessionsByRun.TryGetValue(run, out var current) && ReferenceEquals(current, session))
            SessionsByRun.Remove(run);
        if (SessionsByBuffer.TryGetValue(session.Buffer, out var byBuf) && ReferenceEquals(byBuf, session))
            SessionsByBuffer.Remove(session.Buffer);
    }

    /// <summary>
    /// Creates an isolated <see cref="CrossroadMultiplayerSession"/> for headless multi-peer / FIFO
    /// protocol tests without touching global <see cref="RunManager"/> or Godot scene nodes.
    /// </summary>
    public static CrossroadMultiplayerSession CreateTestSession(
        RunLocationTargetedMessageBuffer buffer,
        INetGameService gameService,
        IPlayerCollection playerCollection,
        ulong localPlayerId,
        ICrossroadSessionHost host,
        bool registerForRunRouting = true) =>
        new(buffer, gameService, playerCollection, localPlayerId, host, registerForRunRouting);

    internal static void Bind(
        OneOffSynchronizer synchronizer,
        RunLocationTargetedMessageBuffer messageBuffer,
        INetGameService gameService,
        IPlayerCollection playerCollection,
        ulong localPlayerId)
    {
        Unbind(synchronizer);
        var session = new CrossroadMultiplayerSession(
            messageBuffer,
            gameService,
            playerCollection,
            localPlayerId,
            LiveCrossroadSessionHost.Instance,
            registerForRunRouting: true);
        SessionsBySync.Add(synchronizer, session);
        _activeSession = session;
    }

    internal static void Unbind(OneOffSynchronizer synchronizer)
    {
        if (!SessionsBySync.TryGetValue(synchronizer, out CrossroadMultiplayerSession? session))
            return;

        SessionsBySync.Remove(synchronizer);
        if (ReferenceEquals(_activeSession, session))
            _activeSession = null;
        session.Dispose();
    }

    internal static void OnRunCleanUp(RunManager runManager)
    {
        OneOffSynchronizer? sync = runManager.OneOffSynchronizer;
        if (sync != null)
            Unbind(sync);

        if (_activeSession != null)
        {
            CrossroadMultiplayerSession lingering = _activeSession;
            _activeSession = null;
            lingering.Dispose();
        }

        ResetLocalPurchaseCounter();
        NCrossroadProposalHud.ResetAndDetach();
    }

    internal static void ResetLocalPurchaseCounter()
    {
        Interlocked.Increment(ref _purchaseGeneration);
        Volatile.Write(ref _localPurchasesInFlight, 0);
    }

    internal static void RequestDismissLocalConfirmPopups() =>
        DismissLocalConfirmPopupsRequested?.Invoke();

    public static bool TryStartLocalProposal(
        int actIndex,
        ulong fingerprint,
        MapCoord from,
        MapCoord to,
        int price) =>
        TryStartLocalProposal(actIndex, fingerprint, from, to, price, out _);

    public static bool TryStartLocalProposal(
        int actIndex,
        ulong fingerprint,
        MapCoord from,
        MapCoord to,
        int price,
        out CrossroadRejectReason rejectReason)
    {
        NCrossroadProposalHud.EnsureMounted();
        if (_activeSession is { } session)
            return session.TryStartLocalProposal(actIndex, fingerprint, from, to, price, out rejectReason);

        rejectReason = CrossroadRejectReason.Disconnected;
        ShowRejectToast(rejectReason, RunManager.Instance?.DebugOnlyGetState(), 0UL);
        return false;
    }

    public static bool TryVoteLocal(bool agree)
    {
        if (_activeSession is { } session)
            return session.TryVoteLocal(agree, out _);
        return false;
    }

    public static bool TryCancelLocal()
    {
        if (_activeSession is { } session)
            return session.TryCancelLocal(out _);
        return false;
    }

    public static bool IsRoadActiveProposal(int actIndex, MapCoord a, MapCoord b) =>
        _activeSession?.IsRoadActiveProposal(actIndex, a, b) == true;

    public static void TickActiveSession() =>
        _activeSession?.Tick();

    public static CrossroadProposalViewState? GetActiveViewState() =>
        _activeSession?.BuildCurrentViewState();

    internal static void OnRoomTransitionStarting(CrossroadRejectReason reason) =>
        _activeSession?.NotifyRoomTransition(reason);

    internal static void OnBufferLocationChanged(RunLocationTargetedMessageBuffer buffer, RunLocation incomingLocation)
    {
        if (buffer.CurrentLocation == incomingLocation)
            return;

        if (SessionsByBuffer.TryGetValue(buffer, out CrossroadMultiplayerSession? session))
            session.NotifyRoomTransition(CrossroadRejectReason.RoomChanged, incomingLocation);
    }

    internal static void OnCombatTransitionStarting(ActionQueueSynchronizer synchronizer, ActionSynchronizerCombatState combatState)
    {
        if (combatState == ActionSynchronizerCombatState.NotInCombat)
            return;

        if (_activeSession != null &&
            (RunManager.Instance?.ActionQueueSynchronizer == null ||
             ReferenceEquals(RunManager.Instance.ActionQueueSynchronizer, synchronizer)))
        {
            _activeSession.NotifyRoomTransition(CrossroadRejectReason.CombatStarted);
        }
    }

    internal static bool PrepareHostActionEnqueue(
        ActionQueueSynchronizer synchronizer,
        INetGameService netService,
        ThingsUnlockCrossroadAction action,
        ulong actionOwnerId)
    {
        if (netService.Type != NetGameType.Host)
            return true;

        IRunState? run = action.Player.RunState;
        CrossroadMultiplayerSession? session = null;
        if (run != null)
            SessionsByRun.TryGetValue(run, out session);
        session ??= _activeSession;

        if (session != null && ReferenceEquals(session.GameService, netService))
            return session.PrepareHostActionEnqueue(synchronizer, action, actionOwnerId);

        // Standalone host ActionQueueSynchronizer (e.g. direct unit test without OneOffSynchronizer binding).
        if (actionOwnerId != netService.NetId)
            action.ClearShopAuthorization();
        if (!action.HasExplicitPayerIds && run != null)
            action.StampHostPayers(Crossroads.ResolveConnectedPayerIds(run, netService));
        if (Crossroads.RequiresMultiplayerShopVote(run) && !action.AllowInMultiplayerShop)
            action.ClearShopAuthorization();

        if (!Crossroads.CanEnqueueNow(run, out CrossroadRejectReason blockReason, synchronizer))
        {
            if (actionOwnerId == netService.NetId)
                ShowRejectToast(blockReason, run, actionOwnerId);
            return false;
        }

        return true;
    }

    internal static void NotifyCommitSettled(
        uint proposalId,
        CrossroadPurchaseResult result,
        ulong shortPlayerNetId,
        IRunState? run,
        MapCoord to,
        int price)
    {
        if (run != null && SessionsByRun.TryGetValue(run, out CrossroadMultiplayerSession? session))
        {
            session.NotifyCommitSettled(proposalId, result, shortPlayerNetId, to, price);
            return;
        }

        if (_activeSession != null)
        {
            _activeSession.NotifyCommitSettled(proposalId, result, shortPlayerNetId, to, price);
            return;
        }

        NotifyActionSettled(result, shortPlayerNetId, run, to, price);
    }

    internal static void NotifyCommitCancelled(uint proposalId, IRunState? run)
    {
        if (run != null && SessionsByRun.TryGetValue(run, out CrossroadMultiplayerSession? session))
        {
            session.NotifyCommitCancelled(proposalId);
            return;
        }

        _activeSession?.NotifyCommitCancelled(proposalId);
    }

    internal static void NotifyActionSettled(
        CrossroadPurchaseResult result,
        ulong shortPlayerNetId,
        IRunState? run,
        MapCoord to,
        int price)
    {
        if (run != null && SessionsByRun.TryGetValue(run, out CrossroadMultiplayerSession? session))
        {
            session.NotifyActionOutcomeToast(result, shortPlayerNetId, run, to, price);
            return;
        }

        if (result == CrossroadPurchaseResult.Purchased)
        {
            MapPointType pointType = run?.Map?.GetPoint(to)?.PointType ?? MapPointType.Unassigned;
            string roomName = FormatRoomName(pointType);
            string msg = FormatLoc(
                "THINGS_CROSSROAD_TOAST_UNLOCKED",
                $"已开通前往「{roomName}」的横路（每人 {price} 金币）",
                ("Room", roomName),
                ("Price", price));
            NCrossroadProposalHud.ShowToast(msg, CrossroadToastTone.Success);
        }
        else
        {
            ShowRejectToast(Crossroads.ToRejectReason(result), run, shortPlayerNetId);
        }
    }

    public static bool IsLocalShopBusy()
    {
        IRunState? run = _activeSession?.ResolveRunState() ?? RunManager.Instance?.DebugOnlyGetState();
        ulong localId = _activeSession?.LocalPlayerId ?? LocalContext.NetId ?? 0UL;
        return IsLocalShopBusy(run, localId);
    }

    public static bool IsLocalShopBusy(IRunState? run, ulong localPlayerId)
    {
        if (LocalShopBusyOverride is { } overrideFn)
            return overrideFn(run, localPlayerId);

        if (Volatile.Read(ref _localPurchasesInFlight) > 0)
            return true;

        if (Crossroads.IsFakeMerchantFightStarted(run))
            return true;

        Player? localPlayer = run?.GetPlayer(localPlayerId)
            ?? (LocalContext.NetId is { } ctxId ? run?.GetPlayer(ctxId) : null);

        if (Sts2VersionSeam.IsMerchantPurchaseInFlight(localPlayer, run?.CurrentRoom as MerchantRoom))
            return true;

        if (Sts2VersionSeam.HasActiveLordsParasolPurchase(localPlayer))
            return true;

        if (IsMerchantBargainFightInProgress(localPlayer, run))
            return true;

        if (NOverlayStack.Instance is { } overlayStack &&
            GodotObject.IsInstanceValid(overlayStack) &&
            overlayStack.ScreenCount > 0)
        {
            return true;
        }

        return false;
    }

    private static bool IsMerchantBargainFightInProgress(Player? localPlayer, IRunState? run)
    {
        if (BargainInventoryStatesField?.GetValue(null) is not { } table)
            return false;

        if (!_bargainReflectionResolved)
        {
            _bargainTryGetValueMethod = table.GetType().GetMethod("TryGetValue");
            Type? stateType = BargainInventoryStatesField.FieldType.GenericTypeArguments.Length == 2
                ? BargainInventoryStatesField.FieldType.GenericTypeArguments[1]
                : null;
            _bargainSessionProp = stateType?.GetProperty("Session", BindingFlags.Public | BindingFlags.Instance);
            _bargainFightInProgressProp = _bargainSessionProp?.PropertyType.GetProperty("FightInProgress", BindingFlags.Public | BindingFlags.Instance);
            _bargainReflectionResolved = true;
        }

        if (_bargainTryGetValueMethod is not { } tryGetValueMethod ||
            _bargainSessionProp is not { } sessionProp ||
            _bargainFightInProgressProp is not { } fightInProgressProp)
        {
            return false;
        }

        bool CheckInventory(MerchantInventory? inventory)
        {
            if (inventory == null)
                return false;
            object?[] args = [inventory, null];
            if (tryGetValueMethod.Invoke(table, args) is not true || args[1] is null)
                return false;
            object? session = sessionProp.GetValue(args[1]);
            return session != null && fightInProgressProp.GetValue(session) is true;
        }

        MerchantInventory? roomInventory = Sts2VersionSeam.GetMerchantInventoryFor(localPlayer, run?.CurrentRoom as MerchantRoom);
        if (CheckInventory(roomInventory))
            return true;

        if (NMerchantRoom.Instance is { } roomNode &&
            GodotObject.IsInstanceValid(roomNode) &&
            roomNode.Inventory?.Inventory is { } uiInventory &&
            !ReferenceEquals(uiInventory, roomInventory) &&
            CheckInventory(uiInventory))
        {
            return true;
        }

        return false;
    }

    internal static bool ShouldBlockLocalMerchantPurchase(bool isLocal, bool ignoreCost)
    {
        if (!isLocal || ignoreCost || !IsLocalShopLocked)
            return false;

        ShowShopLockedToast();
        return true;
    }

    internal static int BeginLocalPurchase()
    {
        int generation = Volatile.Read(ref _purchaseGeneration) & int.MaxValue;
        Interlocked.Increment(ref _localPurchasesInFlight);
        return generation;
    }

    internal static void EndLocalPurchaseNow(int generation)
    {
        if ((Volatile.Read(ref _purchaseGeneration) & int.MaxValue) != generation)
            return;

        int next = Interlocked.Decrement(ref _localPurchasesInFlight);
        if (next < 0)
            Interlocked.CompareExchange(ref _localPurchasesInFlight, 0, next);
    }

    internal static Task<bool> EndLocalPurchaseWhenCompleted(Task<bool>? task, int generation)
    {
        if (task == null)
        {
            EndLocalPurchaseNow(generation);
            return Task.FromResult(false);
        }

        if (task.IsCompleted)
        {
            EndLocalPurchaseNow(generation);
            return task;
        }

        return AwaitAndDecrementAsync(task, generation);
    }

    private static async Task<bool> AwaitAndDecrementAsync(Task<bool> task, int generation)
    {
        try
        {
            return await task;
        }
        finally
        {
            EndLocalPurchaseNow(generation);
        }
    }

    public static void ShowShopLockedToast()
    {
        string text = FormatLoc(
            "THINGS_CROSSROAD_TOAST_SHOP_LOCKED",
            "已暂锁商店购买与药水使用，等待队友确认开通横路");
        NCrossroadProposalHud.ShowToast(text, CrossroadToastTone.Warning);
    }

    public static void ShowRejectToast(CrossroadRejectReason reason, IRunState? run, ulong actorNetId)
    {
        if (reason == CrossroadRejectReason.None)
            return;

        string actorName = actorNetId != 0 ? Crossroads.ResolvePlayerDisplayName(run, actorNetId) : string.Empty;
        (string text, CrossroadToastTone tone) = FormatRejectToast(reason, actorName);
        NCrossroadProposalHud.ShowToast(text, tone);
    }

    internal static (string Text, CrossroadToastTone Tone) FormatRejectToast(CrossroadRejectReason reason, string actorName)
    {
        bool hasActor = !string.IsNullOrWhiteSpace(actorName);
        return reason switch
        {
            CrossroadRejectReason.ProposalAlreadyActive => (
                FormatLoc("THINGS_CROSSROAD_TOAST_PROPOSAL_ACTIVE", "当前已有待确认的横路提议"),
                CrossroadToastTone.Info),
            CrossroadRejectReason.Declined => hasActor
                ? (FormatLoc("THINGS_CROSSROAD_TOAST_DECLINED_BY", $"{actorName} 拒绝了横路提议", ("Player", actorName)), CrossroadToastTone.Warning)
                : (FormatLoc("THINGS_CROSSROAD_TOAST_DECLINED", "队友拒绝了横路提议"), CrossroadToastTone.Warning),
            CrossroadRejectReason.ProposerCancelled => hasActor
                ? (FormatLoc("THINGS_CROSSROAD_TOAST_CANCELLED_BY", $"{actorName} 取消了横路提议", ("Player", actorName)), CrossroadToastTone.Info)
                : (FormatLoc("THINGS_CROSSROAD_TOAST_CANCELLED", "横路提议已取消"), CrossroadToastTone.Info),
            CrossroadRejectReason.InsufficientGold => hasActor
                ? (FormatLoc("THINGS_CROSSROAD_TOAST_POOR_PLAYER", $"无法开通横路：{actorName} 金币不足", ("Player", actorName)), CrossroadToastTone.Error)
                : (FormatLoc("THINGS_CROSSROAD_TOAST_POOR", "无法开通横路：有在线队友金币不足"), CrossroadToastTone.Error),
            CrossroadRejectReason.GoldChanged => hasActor
                ? (FormatLoc("THINGS_CROSSROAD_TOAST_GOLD_CHANGED_BY", $"{actorName} 的金币发生变动，已取消横路提议", ("Player", actorName)), CrossroadToastTone.Warning)
                : (FormatLoc("THINGS_CROSSROAD_TOAST_GOLD_CHANGED", "队伍金币发生变动，已取消横路提议"), CrossroadToastTone.Warning),
            CrossroadRejectReason.TimedOut => (
                FormatLoc("THINGS_CROSSROAD_TOAST_TIMEOUT", "横路提议已超时取消"),
                CrossroadToastTone.Warning),
            CrossroadRejectReason.RoomChanged => (
                FormatLoc("THINGS_CROSSROAD_TOAST_ROOM_CHANGED", "房间已切换，已取消横路提议"),
                CrossroadToastTone.Info),
            CrossroadRejectReason.CombatStarted => (
                FormatLoc("THINGS_CROSSROAD_TOAST_COMBAT_STARTED", "战斗已开始，已取消横路提议"),
                CrossroadToastTone.Warning),
            CrossroadRejectReason.CombatInProgress => (
                FormatLoc("THINGS_CROSSROAD_TOAST_TRANSITIONING", "战斗结算或切房尚未完成，请稍后再试"),
                CrossroadToastTone.Warning),
            CrossroadRejectReason.Transitioning => (
                FormatLoc("THINGS_CROSSROAD_TOAST_TRANSITIONING", "战斗结算或切房尚未完成，请稍后再试"),
                CrossroadToastTone.Warning),
            CrossroadRejectReason.PlayerRejoined => hasActor
                ? (FormatLoc("THINGS_CROSSROAD_TOAST_REJOINED_BY", $"{actorName} 重新连线，已取消横路提议", ("Player", actorName)), CrossroadToastTone.Info)
                : (FormatLoc("THINGS_CROSSROAD_TOAST_REJOINED", "有队友重新连线，已取消横路提议"), CrossroadToastTone.Info),
            CrossroadRejectReason.AlreadyOpen => (
                FormatLoc("THINGS_CROSSROAD_TOAST_ALREADY_OPEN", "这条横路已经开通"),
                CrossroadToastTone.Info),
            CrossroadRejectReason.NotAtRoad => (
                FormatLoc("THINGS_CROSSROAD_TOAST_NOT_AT_ROAD", "当前不在该横路入口或对面已访问"),
                CrossroadToastTone.Warning),
            CrossroadRejectReason.ShopVoteRequired => (
                FormatLoc("THINGS_CROSSROAD_TOAST_SHOP_VOTE_REQUIRED", "多人商店中需由在线队友投票确认后方可开通横路"),
                CrossroadToastTone.Warning),
            CrossroadRejectReason.LocalBusy => (
                FormatLoc("THINGS_CROSSROAD_TOAST_LOCAL_BUSY", "请先完成当前商店购买或选牌界面"),
                CrossroadToastTone.Warning),
            CrossroadRejectReason.NoPlayers => (
                FormatLoc("THINGS_CROSSROAD_TOAST_STALE", "横路请求已失效，请重新尝试"),
                CrossroadToastTone.Warning),
            CrossroadRejectReason.NotRequiredPayer => (
                FormatLoc("THINGS_CROSSROAD_TOAST_STALE", "横路请求已失效，请重新尝试"),
                CrossroadToastTone.Warning),
            CrossroadRejectReason.Disconnected => (
                FormatLoc("THINGS_CROSSROAD_TOAST_DISCONNECTED", "当前未连接到联机房间"),
                CrossroadToastTone.Error),
            _ => (
                FormatLoc("THINGS_CROSSROAD_TOAST_STALE", "横路请求已失效，请重新尝试"),
                CrossroadToastTone.Warning),
        };
    }

    internal static string FormatRoomName(MapPointType type)
    {
        string key = "THINGS_CROSSROAD_ROOM_" + type.ToString().ToUpperInvariant();
        return FormatLoc(key, type.ToString());
    }

    internal static string FormatLoc(string key, string fallback, params (string Name, object Value)[] vars)
    {
        try
        {
            if (LocManager.Instance == null || !LocString.Exists("settings_ui", key))
                return fallback;

            var loc = new LocString("settings_ui", key);
            for (int i = 0; i < vars.Length; i++)
            {
                (string name, object value) = vars[i];
                switch (value)
                {
                    case int intVal:
                        loc.Add(name, intVal);
                        break;
                    case string strVal:
                        loc.Add(name, strVal);
                        break;
                    default:
                        loc.Add(name, value.ToString() ?? string.Empty);
                        break;
                }
            }

            string formatted = loc.GetFormattedText();
            return string.IsNullOrWhiteSpace(formatted) || string.Equals(formatted, key, StringComparison.Ordinal)
                ? fallback
                : formatted;
        }
        catch (Exception ex) when (ex is LocException or KeyNotFoundException or InvalidOperationException or NullReferenceException or FormatException)
        {
            return fallback;
        }
    }
}
