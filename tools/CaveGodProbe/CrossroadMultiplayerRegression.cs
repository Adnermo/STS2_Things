using System.Diagnostics;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Actions;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game.Sync;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Encounters;
using STS2_Things.Map;
using STS2_Things.Modifiers;

public partial class CaveGodProbeNode
{
    private readonly record struct RecordedCrossroadToast(
        string Message,
        CrossroadToastTone Tone,
        CrossroadRejectReason Reason,
        ulong ActorNetId);

    private readonly record struct WireEnvelope(
        ulong OriginalSenderId,
        ulong? TargetPeerId,
        byte[] Bytes,
        int BitLength,
        Type MessageType);

    private static readonly PropertyInfo ConnectedPeerIdsOverrideProp =
        typeof(Crossroads).GetProperty("ConnectedPeerIdsOverride", BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo CanEnqueueNowOverrideProp =
        typeof(Crossroads).GetProperty("CanEnqueueNowOverride", BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo FakeMerchantFightOverrideProp =
        typeof(Crossroads).GetProperty("FakeMerchantFightOverride", BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo HasBufferedRewardsOverrideProp =
        typeof(Crossroads).GetProperty("HasBufferedRewardsOverride", BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo RewardWaitTimeoutMsProp =
        typeof(Crossroads).GetProperty("RewardWaitTimeoutMs", BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo RewardWaitPollMsProp =
        typeof(Crossroads).GetProperty("RewardWaitPollMs", BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly MethodInfo ResetTestOverridesMethod =
        typeof(Crossroads).GetMethod("ResetTestOverrides", BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly MethodInfo CanEnqueueNowWithSyncMethod =
        typeof(Crossroads).GetMethod(
            "CanEnqueueNow",
            BindingFlags.Static | BindingFlags.NonPublic,
            binder: null,
            [typeof(IRunState), typeof(CrossroadRejectReason).MakeByRefType(), typeof(ActionQueueSynchronizer)],
            modifiers: null)!;
    private static readonly PropertyInfo LocalShopBusyOverrideProp =
        typeof(CrossroadMultiplayerSync).GetProperty("LocalShopBusyOverride", BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo RunManagerStateProp =
        typeof(RunManager).GetProperty("State", BindingFlags.Instance | BindingFlags.NonPublic)!;
#if STS2_V113_1
    private static readonly PropertyInfo RunManagerIsChangingRoomsProp =
        typeof(RunManager).GetProperty(nameof(RunManager.IsChangingRooms), BindingFlags.Instance | BindingFlags.Public)!;
#endif

    private static void ResetCrossroadTestHooks()
    {
        ResetTestOverridesMethod.Invoke(null, null);
        LocalShopBusyOverrideProp.SetValue(null, null);
    }

    private static bool CallCanEnqueueNow(IRunState? run, ActionQueueSynchronizer? sync, out CrossroadRejectReason reason)
    {
        object?[] args = [run, CrossroadRejectReason.None, sync];
        bool ok = (bool)CanEnqueueNowWithSyncMethod.Invoke(null, args)!;
        reason = (CrossroadRejectReason)args[1]!;
        return ok;
    }

    private static (byte[] Bytes, int BitLength) SerializeWireMessage(INetMessage message)
    {
        var writer = new PacketWriter();
        int msgId = message.ToId();
        Assert(msgId >= 0, $"Unregistered INetMessage type {message.GetType().Name}");
        writer.WriteUShort((ushort)msgId);
        message.Serialize(writer);
        var copy = new byte[writer.BytePosition];
        Array.Copy(writer.Buffer, copy, copy.Length);
        return (copy, writer.BitPosition);
    }

    private static INetMessage DeserializeWireMessage(byte[] bytes, int expectedBits)
    {
        var reader = new PacketReader();
        reader.Reset(bytes);
        int msgId = reader.ReadUShort();
        Assert(MessageTypes.TryGetMessageType(msgId, out Type? type) && type != null,
            $"Wire packet referenced unknown MessageTypes id {msgId}");
        var message = (INetMessage)Activator.CreateInstance(type!)!;
        message.Deserialize(reader);
        Assert(reader.BitPosition == expectedBits,
            $"Wire bit length mismatch for {type!.Name}: wrote {expectedBits}, read {reader.BitPosition}");
        return message;
    }

    public class CrossroadSilentTransportHandler : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            method!.ReturnType == typeof(void) || !method.ReturnType.IsValueType
                ? null
                : Activator.CreateInstance(method.ReturnType);
    }

    public sealed class CrossroadFakeClientTransport(INetClientHandler handler, ulong localId, ulong hostId) : NetClient(handler)
    {
        public bool ConnectedFlag = true;
        public override bool IsConnected => ConnectedFlag;
        public override ulong NetId => localId;
        public override ulong HostNetId => hostId;
        public override void Update() { }
        public override void SendMessageToHost(byte[] bytes, int length, NetTransferMode mode, int channel = 0) { }
        public override void DisconnectFromHost(NetError reason, bool now = false) => ConnectedFlag = false;
        public override string? GetRawLobbyIdentifier() => $"crossroad-probe-client-{localId}";
    }

    public sealed class CrossroadFakeHostTransport(INetHostHandler handler, ulong hostId) : NetHost(handler)
    {
        public readonly HashSet<ulong> Peers = [];
        public bool ConnectedFlag = true;
        public override IEnumerable<ulong> ConnectedPeerIds => Peers;
        public override bool IsConnected => ConnectedFlag;
        public override ulong NetId => hostId;
        public override void Update() { }
        public override void SetHostIsClosed(bool isClosed) { }
        public override void SendMessageToClient(ulong peerId, byte[] bytes, int length, NetTransferMode mode, int channel = 0)
        {
            if (!Peers.Contains(peerId))
                throw new InvalidOperationException($"Host transport missing peer {peerId}");
        }
        public override void SendMessageToAll(byte[] bytes, int length, NetTransferMode mode, int channel = 0) { }
#if STS2_V113_1
        public override void DisconnectClient(ulong peerId, NetError reason, bool now = false, string? debugReason = null) =>
            Peers.Remove(peerId);
#else
        public override void DisconnectClient(ulong peerId, NetError reason, bool now = false) =>
            Peers.Remove(peerId);
#endif
        public override void StopHost(NetError reason, bool now = false)
        {
            ConnectedFlag = false;
            Peers.Clear();
        }
        public override string? GetRawLobbyIdentifier() => "crossroad-probe-host";
    }

    public class CrossroadNetServiceProxy : DispatchProxy
    {
        public NetGameType Kind;
        public ulong Id;
        public bool Connected = true;
        public Action<ulong, INetMessage, ulong?>? OnSend;
        public NetClient? ClientTransport;
        public NetHost? HostTransport;
        private readonly Dictionary<Type, Delegate> _handlers = [];
        private readonly Dictionary<string, Delegate?> _events = [];

        public static (INetHostGameService Service, CrossroadNetServiceProxy Proxy, CrossroadFakeHostTransport Transport) CreateHost(
            ulong hostId,
            Action<ulong, INetMessage, ulong?> onSend)
        {
            INetHostGameService service = Create<INetHostGameService, CrossroadNetServiceProxy>();
            var proxy = (CrossroadNetServiceProxy)(object)service;
            proxy.Kind = NetGameType.Host;
            proxy.Id = hostId;
            proxy.OnSend = onSend;
            var transport = new CrossroadFakeHostTransport(
                Create<INetHostHandler, CrossroadSilentTransportHandler>(),
                hostId);
            proxy.HostTransport = transport;
            return (service, proxy, transport);
        }

        public static (INetClientGameService Service, CrossroadNetServiceProxy Proxy, CrossroadFakeClientTransport Transport) CreateClient(
            ulong clientId,
            ulong hostId,
            Action<ulong, INetMessage, ulong?> onSend)
        {
            INetClientGameService service = Create<INetClientGameService, CrossroadNetServiceProxy>();
            var proxy = (CrossroadNetServiceProxy)(object)service;
            proxy.Kind = NetGameType.Client;
            proxy.Id = clientId;
            proxy.OnSend = onSend;
            var transport = new CrossroadFakeClientTransport(
                Create<INetClientHandler, CrossroadSilentTransportHandler>(),
                clientId,
                hostId);
            proxy.ClientTransport = transport;
            return (service, proxy, transport);
        }

        public void Deliver(INetMessage message, ulong senderId)
        {
            if (_handlers.TryGetValue(message.GetType(), out Delegate? handler))
                handler.DynamicInvoke(message, senderId);
        }

        public void RaiseDisconnected(NetErrorInfo info)
        {
            Connected = false;
            if (_events.TryGetValue("Disconnected", out Delegate? handler) && handler is Action<NetErrorInfo> action)
                action(info);
        }

        public void RaiseClientDisconnected(ulong peerId, NetErrorInfo info)
        {
            if (_events.TryGetValue("ClientDisconnected", out Delegate? handler) && handler is Action<ulong, NetErrorInfo> action)
                action(peerId, info);
        }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            args ??= [];
            string name = method!.Name;
            if (name == "get_Type") return Kind;
            if (name == "get_NetId") return Id;
            if (name == "get_IsConnected") return Connected;
            if (name == "get_NetClient") return ClientTransport;
            if (name == "get_NetHost") return HostTransport;
            if (name == "get_ConnectedPeers") return new List<NetClientData>();
            if (name == "SendMessage")
            {
                var msg = (INetMessage)args[0]!;
                ulong? targetPeerId = args.Length >= 2 && args[1] is ulong peer ? peer : null;
                OnSend?.Invoke(Id, msg, targetPeerId);
                return null;
            }
            if (name == "RegisterMessageHandler")
            {
                Type type = method.GetGenericArguments()[0];
                _handlers[type] = Delegate.Combine(_handlers.GetValueOrDefault(type), (Delegate)args[0]!)!;
                return null;
            }
            if (name == "UnregisterMessageHandler")
            {
                Type type = method.GetGenericArguments()[0];
                Delegate? remaining = Delegate.Remove(_handlers.GetValueOrDefault(type), (Delegate)args[0]!);
                if (remaining == null)
                    _handlers.Remove(type);
                else
                    _handlers[type] = remaining;
                return null;
            }
            if (name.StartsWith("add_", StringComparison.Ordinal))
            {
                string evtName = name[4..];
                _events[evtName] = Delegate.Combine(_events.GetValueOrDefault(evtName), (Delegate?)args[0]);
                return null;
            }
            if (name.StartsWith("remove_", StringComparison.Ordinal))
            {
                string evtName = name[7..];
                _events[evtName] = Delegate.Remove(_events.GetValueOrDefault(evtName), (Delegate?)args[0]);
                return null;
            }
            if (name == "Disconnect")
            {
                Connected = false;
                return null;
            }
            return method.ReturnType == typeof(void) || !method.ReturnType.IsValueType
                ? null
                : Activator.CreateInstance(method.ReturnType);
        }
    }

    private sealed class TestCrossroadSessionHost(CrossroadFifoCluster cluster, ulong hostNetId) : ICrossroadSessionHost
    {
        public ActionQueueSynchronizer? ActionSync { get; set; }
        public bool IsShopBusy { get; set; }
        public CrossroadRejectReason? CanEnqueueOverride { get; set; }
        public Action<ThingsUnlockCrossroadAction>? BeforeEnqueueUnlockAction { get; set; }
        public CrossroadProposalViewState? LatestView { get; private set; }
        public int PulseCount { get; private set; }
        public int DismissPopupCount { get; private set; }
        public List<RecordedCrossroadToast> Toasts { get; } = [];

        public ulong? ExpectedHostNetId => hostNetId;
        public double GetTimeSeconds() => cluster.NowSeconds;

        public ulong[] GetConnectedPayerIds(IRunState run, INetGameService netService) =>
            Crossroads.CanonicalizePayerIds(run, cluster.ConnectedPeerIds);

        public bool IsLocalShopBusy(IRunState? run, ulong localPlayerId) =>
            IsShopBusy || CrossroadMultiplayerSync.IsLocalShopBusy(run, localPlayerId);

        public bool CanEnqueueNow(IRunState? run, ActionQueueSynchronizer? synchronizer, out CrossroadRejectReason reason)
        {
            if (CanEnqueueOverride is { } forced)
            {
                reason = forced;
                return forced == CrossroadRejectReason.None;
            }
            return CallCanEnqueueNow(run, synchronizer ?? ActionSync, out reason);
        }

        public void EnqueueUnlockAction(ThingsUnlockCrossroadAction action)
        {
            BeforeEnqueueUnlockAction?.Invoke(action);
            ActionSync!.RequestEnqueue(action);
        }

        public string FormatPlayerName(IRunState? run, ulong netId) => $"P{netId}";

        public void OnProposalViewChanged(CrossroadProposalViewState? view) => LatestView = view;

        public void OnProposalPulseRequested() => PulseCount++;

        public void OnToast(string message, CrossroadToastTone tone, CrossroadRejectReason reason, ulong actorNetId) =>
            Toasts.Add(new RecordedCrossroadToast(message, tone, reason, actorNetId));

        public void OnDismissLocalConfirmPopup() => DismissPopupCount++;
    }

    private sealed class CrossroadPeerNode : IDisposable
    {
        public required ulong NetId { get; init; }
        public required RunState Run { get; init; }
        public required CrossroadFixtureMap Map { get; init; }
        public required ThingsCrossroads Ledger { get; init; }
        public required CrossroadActPlan Plan { get; init; }
        public required INetGameService NetService { get; init; }
        public required CrossroadNetServiceProxy NetProxy { get; init; }
        public CrossroadFakeHostTransport? HostTransport { get; init; }
        public CrossroadFakeClientTransport? ClientTransport { get; init; }
        public required RunLocationTargetedMessageBuffer Buffer { get; init; }
        public required ActionQueueSet Queue { get; init; }
        public required ActionExecutor Executor { get; init; }
        public required ActionQueueSynchronizer ActionSync { get; init; }
        public required TestCrossroadSessionHost SessionHost { get; init; }
        public required CrossroadMultiplayerSession Session { get; init; }
        public required MessageHandlerDelegate<GoldLostMessage> GoldHandler { get; init; }

        public Player LocalPlayer => Run.GetPlayer(NetId)!;
        public List<RecordedCrossroadToast> Toasts => SessionHost.Toasts;

        public CrossroadRecord GetRoad(MapCoord from, MapCoord to) =>
            Plan.Roads.First(r => r.Touches(from) && r.Other(from) == to);

        public void ClearToasts() => SessionHost.Toasts.Clear();

        public void SimulateLocalShopPurchase(int cost, RunLocation location)
        {
            Player me = LocalPlayer;
            me.Gold = Math.Max(0, me.Gold - cost);
            NetService.SendMessage(new GoldLostMessage
            {
                goldLost = cost,
                location = location,
            });
        }

        public void Dispose()
        {
            Buffer.UnregisterMessageHandler(GoldHandler);
            Session.Dispose();
            ActionSync.Dispose();
            Executor.Cancel();
        }
    }

    private sealed class CrossroadFifoCluster : IDisposable
    {
        public const ulong HostNetId = 1UL;

        public double NowSeconds { get; set; } = 1000.0;
        public int ActIndex { get; }
        public RunLocation CurrentLocation { get; private set; }
        public HashSet<ulong> ConnectedPeerIds { get; } = [];
        public Dictionary<ulong, CrossroadPeerNode> Peers { get; } = [];
        public List<(ulong SenderId, ulong? TargetPeerId, INetMessage Message)> ObservedHostSends { get; } = [];
        public List<(ulong SenderId, INetMessage Message)> ObservedClientSends { get; } = [];

        private readonly Dictionary<ulong, Queue<WireEnvelope>> _clientToHost = [];
        private readonly Dictionary<ulong, Queue<WireEnvelope>> _hostToClient = [];
        private readonly List<ulong> _clientIds = [];
        private bool _disposed;

        public CrossroadPeerNode Host => Peers[HostNetId];
        public CrossroadPeerNode Peer(ulong id) => Peers[id];

        public CrossroadFifoCluster(
            int playerCount,
            Func<RunState, AbstractRoom> roomFactory,
            string seed,
            int initialGold = 120,
            int actIndex = 0,
            int roadIndex = 0)
        {
            ActIndex = actIndex;
            for (int peerNum = 1; peerNum <= playerCount; peerNum++)
            {
                ulong localId = (ulong)peerNum;
                ConnectedPeerIds.Add(localId);
                Player[] players = Enumerable.Range(1, playerCount)
                    .Select(CreateRosterPlayer)
                    .ToArray();
                RunState run = RunState.CreateForTest(players, seed: seed);
                run.CurrentActIndex = actIndex;
                var map = new CrossroadFixtureMap();
                run.Map = map;
                ThingsCrossroads ledger = Crossroads.Ledger(run)
                    ?? throw new InvalidOperationException("CrossroadRunPatch did not attach ThingsCrossroads ledger");
                CrossroadActPlan plan = ledger.EnsurePlan(run, map, actIndex)!;
                Assert(plan.Roads.Count >= 3, "CrossroadFixtureMap must yield at least 3 roads");
                CrossroadRecord road = plan.Roads[roadIndex];
                run.AddVisitedMapCoord(map.StartingMapPoint.coord);
                run.AddVisitedMapCoord(road.A);
                run.PushRoom(roomFactory(run));
                foreach (Player p in players)
                    p.Gold = initialGold;

                var location = new RunLocation(actIndex, road.A, 0);
                CurrentLocation = location;

                INetGameService netService;
                CrossroadNetServiceProxy netProxy;
                CrossroadFakeHostTransport? hostTransport = null;
                CrossroadFakeClientTransport? clientTransport = null;
                if (localId == HostNetId)
                {
                    (INetHostGameService hostSvc, netProxy, hostTransport) =
                        CrossroadNetServiceProxy.CreateHost(HostNetId, HandleSend);
                    netService = hostSvc;
                }
                else
                {
                    (INetClientGameService clientSvc, netProxy, clientTransport) =
                        CrossroadNetServiceProxy.CreateClient(localId, HostNetId, HandleSend);
                    netService = clientSvc;
                    _clientIds.Add(localId);
                    _clientToHost[localId] = new Queue<WireEnvelope>();
                    _hostToClient[localId] = new Queue<WireEnvelope>();
                }

                var buffer = new RunLocationTargetedMessageBuffer(netService);
                buffer.OnLocationChanged(location);
                MessageHandlerDelegate<GoldLostMessage> goldHandler = (msg, senderId) =>
                {
                    Player? sender = run.GetPlayer(senderId);
                    if (sender != null)
                        sender.Gold = Math.Max(0, sender.Gold - msg.goldLost);
                };
                buffer.RegisterMessageHandler(goldHandler);

                var queue = new ActionQueueSet(run.Players);
                var executor = new ActionExecutor(queue);
                executor.Unpause();
                queue.UnpauseAllPlayerQueues();
                var actionSync = new ActionQueueSynchronizer(run, queue, buffer, netService);
                var sessionHost = new TestCrossroadSessionHost(this, HostNetId) { ActionSync = actionSync };
                CrossroadMultiplayerSession session = CrossroadMultiplayerSync.CreateTestSession(
                    buffer,
                    netService,
                    run,
                    localId,
                    sessionHost,
                    registerForRunRouting: true);

                Peers[localId] = new CrossroadPeerNode
                {
                    NetId = localId,
                    Run = run,
                    Map = map,
                    Ledger = ledger,
                    Plan = plan,
                    NetService = netService,
                    NetProxy = netProxy,
                    HostTransport = hostTransport,
                    ClientTransport = clientTransport,
                    Buffer = buffer,
                    Queue = queue,
                    Executor = executor,
                    ActionSync = actionSync,
                    SessionHost = sessionHost,
                    Session = session,
                    GoldHandler = goldHandler,
                };
            }

            foreach (ulong cid in _clientIds)
                Host.HostTransport!.Peers.Add(cid);
        }

        private static Player CreateRosterPlayer(int index) => index switch
        {
            2 => Player.CreateForNewRun<Silent>(UnlockState.all, (ulong)index),
            3 => Player.CreateForNewRun<Defect>(UnlockState.all, (ulong)index),
            4 => Player.CreateForNewRun<Regent>(UnlockState.all, (ulong)index),
            _ => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)index),
        };

        public CrossroadRecord Road(int index = 0) => Host.Plan.Roads[index];
        public ulong Fingerprint => Host.Plan.Fingerprint;

        public void SetGoldOnAllPeers(params (ulong PlayerId, int Gold)[] values)
        {
            foreach (CrossroadPeerNode peer in Peers.Values)
            {
                foreach (var (playerId, gold) in values)
                    peer.Run.GetPlayer(playerId)!.Gold = gold;
            }
        }

        public void ClearAllToasts()
        {
            foreach (CrossroadPeerNode peer in Peers.Values)
                peer.ClearToasts();
        }

        public void ClearObservedTraffic()
        {
            ObservedHostSends.Clear();
            ObservedClientSends.Clear();
        }

        public Type[] PeekClientToHostTypes(ulong clientId) => _clientToHost[clientId].Select(e => e.MessageType).ToArray();
        public Type[] PeekHostToClientTypes(ulong clientId) => _hostToClient[clientId].Select(e => e.MessageType).ToArray();
        public void DropClientToHost(ulong clientId) => _clientToHost[clientId].Clear();

        public void MovePeerToRoad(ulong peerId, MapCoord coord, AbstractRoom room, RunLocation newLocation, bool invokeBufferLocationChanged = true)
        {
            CrossroadPeerNode peer = Peers[peerId];
            peer.Run.AddVisitedMapCoord(coord);
            peer.Run.PushRoom(room);
            if (invokeBufferLocationChanged)
                peer.Buffer.OnLocationChanged(newLocation);
        }

        public void MoveAllConnectedToRoad(MapCoord coord, Func<RunState, AbstractRoom> roomFactory, RunLocation newLocation)
        {
            CurrentLocation = newLocation;
            foreach (ulong id in ConnectedPeerIds.OrderBy(static x => x))
                MovePeerToRoad(id, coord, roomFactory(Peers[id].Run), newLocation);
        }

        private void HandleSend(ulong senderId, INetMessage message, ulong? targetPeerId)
        {
            (byte[] bytes, int bits) = SerializeWireMessage(message);
            if (senderId == HostNetId)
            {
                ObservedHostSends.Add((HostNetId, targetPeerId, DeserializeWireMessage(bytes, bits)));
                if (targetPeerId.HasValue)
                {
                    if (ConnectedPeerIds.Contains(targetPeerId.Value) && _hostToClient.TryGetValue(targetPeerId.Value, out var q))
                        q.Enqueue(new WireEnvelope(HostNetId, targetPeerId, bytes, bits, message.GetType()));
                }
                else
                {
                    foreach (ulong cid in _clientIds)
                    {
                        if (ConnectedPeerIds.Contains(cid))
                            _hostToClient[cid].Enqueue(new WireEnvelope(HostNetId, null, bytes, bits, message.GetType()));
                    }
                }
            }
            else
            {
                ObservedClientSends.Add((senderId, DeserializeWireMessage(bytes, bits)));
                if (ConnectedPeerIds.Contains(senderId))
                    _clientToHost[senderId].Enqueue(new WireEnvelope(senderId, null, bytes, bits, message.GetType()));
            }
        }

        // Mirrors NetHostGameService.OnPacketReceived (lines 157-165):
        // relay ShouldBroadcast messages to all OTHER connected clients BEFORE invoking local host handlers.
        public bool DeliverOneClientToHost(ulong clientId)
        {
            Queue<WireEnvelope> q = _clientToHost[clientId];
            if (q.Count == 0)
                return false;

            WireEnvelope env = q.Dequeue();
            if (!ConnectedPeerIds.Contains(clientId))
                return true;

            INetMessage message = DeserializeWireMessage(env.Bytes, env.BitLength);
            if (message.ShouldBroadcast)
            {
                (byte[] relayBytes, int relayBits) = SerializeWireMessage(message);
                foreach (ulong otherId in _clientIds)
                {
                    if (otherId != clientId && ConnectedPeerIds.Contains(otherId))
                    {
                        _hostToClient[otherId].Enqueue(new WireEnvelope(
                            clientId,
                            otherId,
                            relayBytes,
                            relayBits,
                            message.GetType()));
                    }
                }
            }

            Host.NetProxy.Deliver(message, clientId);
            return true;
        }

        public bool DeliverOneHostToClient(ulong clientId)
        {
            Queue<WireEnvelope> q = _hostToClient[clientId];
            if (q.Count == 0)
                return false;

            WireEnvelope env = q.Dequeue();
            if (!ConnectedPeerIds.Contains(clientId))
                return true;

            INetMessage message = DeserializeWireMessage(env.Bytes, env.BitLength);
            Peers[clientId].NetProxy.Deliver(message, env.OriginalSenderId);
            return true;
        }

        public void DrainClientToHost(ulong clientId)
        {
            while (DeliverOneClientToHost(clientId)) { }
        }

        public void DrainHostToClient(ulong clientId)
        {
            while (DeliverOneHostToClient(clientId)) { }
        }

        public async Task DrainAllAsync()
        {
            for (int round = 0; round < 256; round++)
            {
                bool didWork = false;
                foreach (ulong cid in _clientIds)
                {
                    while (DeliverOneClientToHost(cid))
                        didWork = true;
                }
                foreach (ulong cid in _clientIds)
                {
                    while (DeliverOneHostToClient(cid))
                        didWork = true;
                }
                foreach (CrossroadPeerNode peer in Peers.Values)
                {
                    if (peer.Executor.IsRunning)
                    {
                        await peer.Executor.FinishedExecutingActions();
                        didWork = true;
                    }
                }
                if (!didWork)
                    return;
            }
            throw new InvalidOperationException("CrossroadFifoCluster did not reach quiescence within 256 FIFO rounds");
        }

        public void DisconnectClient(ulong clientId, bool notifyHostEvent = true)
        {
            ConnectedPeerIds.Remove(clientId);
            Host.HostTransport!.Peers.Remove(clientId);
            _hostToClient[clientId].Clear();
            CrossroadPeerNode client = Peers[clientId];
            if (client.ClientTransport != null)
                client.ClientTransport.ConnectedFlag = false;
            var err = new NetErrorInfo(NetError.Timeout, selfInitiated: false);
            client.NetProxy.RaiseDisconnected(err);
            if (notifyHostEvent)
                Host.NetProxy.RaiseClientDisconnected(clientId, err);
        }

        public void AssertConsensus(
            IEnumerable<ulong> peerIds,
            MapCoord from,
            MapCoord to,
            bool expectOpen,
            params (ulong PlayerId, int ExpectedGold)[] expectedGold)
        {
            foreach (ulong pid in peerIds)
            {
                CrossroadPeerNode peer = Peers[pid];
                CrossroadRecord road = peer.GetRoad(from, to);
                Assert(road.IsOpen == expectOpen,
                    $"Peer {pid} road {from}->{to} IsOpen={road.IsOpen}, expected {expectOpen}");
                MapPoint src = peer.Map.GetPoint(from)!;
                MapPoint dst = peer.Map.GetPoint(to)!;
                Assert(src.Children.Contains(dst) == expectOpen,
                    $"Peer {pid} map edge {from}->{to} present={src.Children.Contains(dst)}, expected {expectOpen}");
                Assert(!dst.Children.Contains(src),
                    $"Peer {pid} has reverse edge {to}->{from}");
                AssertAcyclic(peer.Map);
                foreach (var (playerId, gold) in expectedGold)
                {
                    int actual = peer.Run.GetPlayer(playerId)!.Gold;
                    Assert(actual == gold,
                        $"Peer {pid} gold desync for player {playerId}: expected {gold}, got {actual}");
                }
            }
        }

        public void AssertAllUnlocked(IEnumerable<ulong> peerIds)
        {
            foreach (ulong pid in peerIds)
            {
                CrossroadPeerNode peer = Peers[pid];
                Assert(!peer.Session.IsLocalShopLocked && !peer.Session.HasPendingProposeLock && peer.Session.LockedProposalId == 0,
                    $"Peer {pid} remained shop-locked (pending={peer.Session.HasPendingProposeLock}, lockedId={peer.Session.LockedProposalId})");
                Assert(!peer.Session.HasActiveProposal && peer.Session.ActiveProposalId == 0,
                    $"Peer {pid} retained stale active proposal {peer.Session.ActiveProposalId}");
            }
        }

        public void AssertToastEmitted(ulong peerId, CrossroadRejectReason expectedReason, CrossroadToastTone? expectedTone = null)
        {
            CrossroadPeerNode peer = Peers[peerId];
            bool found = peer.Toasts.Any(t =>
                t.Reason == expectedReason &&
                !string.IsNullOrWhiteSpace(t.Message) &&
                (!expectedTone.HasValue || t.Tone == expectedTone.Value));
            Assert(found,
                $"Peer {peerId} missing expected toast (reason={expectedReason}, tone={expectedTone}); got [{string.Join(", ", peer.Toasts.Select(t => $"{t.Reason}/{t.Tone}:'{t.Message}'"))}]");
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            foreach (CrossroadPeerNode peer in Peers.Values)
                peer.Dispose();
            ResetCrossroadTestHooks();
        }
    }

    private static void VerifyCrossroadNetRegistrationAndPackets()
    {
        MessageTypes.Initialize();
        ActionTypes.Initialize();

        static void AssertMessageRegistered<T>(T sample) where T : struct, INetMessage, IRunLocationTargetedMessage
        {
            int id = MessageTypes.TypeToId<T>();
            Assert(id >= 0, $"MessageTypes failed to register {typeof(T).Name}");
            Assert(sample.ToId() == id, $"ToId() mismatch for {typeof(T).Name}");
            Assert(MessageTypes.TryGetMessageType(id, out Type? resolved) && resolved == typeof(T),
                $"TryGetMessageType({id}) resolved {resolved?.Name}, expected {typeof(T).Name}");
            Assert(!sample.ShouldBroadcast, $"{typeof(T).Name} must have ShouldBroadcast == false");
            Assert(sample.Mode == NetTransferMode.Reliable, $"{typeof(T).Name} must be Reliable");
            Assert(sample.ShouldBuffer, $"{typeof(T).Name} must have ShouldBuffer == true");
        }

        AssertMessageRegistered(new ThingsCrossroadProposeMessage());
        AssertMessageRegistered(new ThingsCrossroadProposalStateMessage());
        AssertMessageRegistered(new ThingsCrossroadVoteMessage());
        AssertMessageRegistered(new ThingsCrossroadProposalCancelMessage());

        int actionId = ActionTypes.TypeToId<ThingsNetUnlockCrossroadAction>();
        Assert(actionId >= 0, "ActionTypes failed to register ThingsNetUnlockCrossroadAction");
        Assert(ActionTypes.TryGetActionType(actionId, out Type? resolvedAction) &&
               resolvedAction == typeof(ThingsNetUnlockCrossroadAction),
            $"ActionTypes.TryGetActionType({actionId}) mismatch: {resolvedAction?.Name}");

        var dummyPlayer = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
        var dummyAction = new ThingsUnlockCrossroadAction(dummyPlayer, 0, 123UL, new MapCoord(0, 3), new MapCoord(2, 3), 50);
        Assert(dummyAction.ActionType == GameActionType.NonCombat,
            $"ThingsUnlockCrossroadAction.ActionType MUST stay GameActionType.NonCombat (got {dummyAction.ActionType})");

        var loc = new RunLocation(1, new MapCoord(2, 7), 0);
        var from = new MapCoord(2, 7);
        var to = new MapCoord(4, 7);

        // 1. ProposeMessage roundtrip
        {
            var src = new ThingsCrossroadProposeMessage
            {
                Location = loc,
                ActIndex = 1,
                MapFingerprint = 0xCAFE_BABE_1234_5678UL,
                From = from,
                To = to,
                Price = 75,
                LocalGold = 180,
            };
            (byte[] bytes, int bits) = SerializeWireMessage(src);
            var dst = (ThingsCrossroadProposeMessage)DeserializeWireMessage(bytes, bits);
            Assert(dst.Location == src.Location && dst.ActIndex == 1 && dst.MapFingerprint == src.MapFingerprint &&
                   dst.From == from && dst.To == to && dst.Price == 75 && dst.LocalGold == 180,
                "ThingsCrossroadProposeMessage roundtrip mismatch");
        }

        // 2. VoteMessage roundtrip (both Agree & Decline)
        foreach (bool agree in new[] { true, false })
        {
            var src = new ThingsCrossroadVoteMessage
            {
                Location = loc,
                ProposalId = 19U,
                Agree = agree,
                LocalGold = 92,
                DeclineReason = agree ? CrossroadRejectReason.None : CrossroadRejectReason.Declined,
            };
            (byte[] bytes, int bits) = SerializeWireMessage(src);
            var dst = (ThingsCrossroadVoteMessage)DeserializeWireMessage(bytes, bits);
            Assert(dst.Location == loc && dst.ProposalId == 19U && dst.Agree == agree &&
                   dst.LocalGold == 92 && dst.DeclineReason == src.DeclineReason,
                $"ThingsCrossroadVoteMessage roundtrip mismatch (agree={agree})");
        }

        // 3. ProposalCancelMessage roundtrip (ProposalId == 0 targeted feedback & > 0 active cancel)
        foreach (uint pid in new[] { 0U, 42U })
        {
            var src = new ThingsCrossroadProposalCancelMessage
            {
                Location = loc,
                ProposalId = pid,
                Reason = pid == 0 ? CrossroadRejectReason.Transitioning : CrossroadRejectReason.GoldChanged,
                ActorNetId = 76561198000000002UL,
            };
            (byte[] bytes, int bits) = SerializeWireMessage(src);
            var dst = (ThingsCrossroadProposalCancelMessage)DeserializeWireMessage(bytes, bits);
            Assert(dst.Location == loc && dst.ProposalId == pid && dst.Reason == src.Reason &&
                   dst.ActorNetId == src.ActorNetId,
                $"ThingsCrossroadProposalCancelMessage roundtrip mismatch (pid={pid})");
        }

        // 4. ProposalStateMessage: 2P bitset, 32P bitset (< 1024 bytes!), non-subset & out-of-order literal fallback, empty
        {
            var state2p = new ThingsCrossroadProposalStateMessage
            {
                Location = loc,
                ProposalId = 5U,
                ProposerNetId = 2UL,
                ActIndex = 1,
                MapFingerprint = 0x1122_3344_5566_7788UL,
                From = from,
                To = to,
                Price = 75,
                RequiredPayerIds = [1UL, 2UL],
                AgreedPayerIds = [2UL],
                RemainingSeconds = 23.4f,
            };
            (byte[] b2, int bits2) = SerializeWireMessage(state2p);
            var d2 = (ThingsCrossroadProposalStateMessage)DeserializeWireMessage(b2, bits2);
            Assert(d2.Location == loc && d2.ProposalId == 5U && d2.ProposerNetId == 2UL &&
                   d2.ActIndex == 1 && d2.MapFingerprint == state2p.MapFingerprint &&
                   d2.From == from && d2.To == to && d2.Price == 75 &&
                   MathF.Abs(d2.RemainingSeconds - 23.4f) < 0.01f &&
                   d2.RequiredPayerIds!.SequenceEqual([1UL, 2UL]) &&
                   d2.AgreedPayerIds!.SequenceEqual([2UL]),
                "2P ThingsCrossroadProposalStateMessage roundtrip mismatch");

            ulong[] req32 = Enumerable.Range(1, 32).Select(i => 76561198000000000UL + (ulong)i).ToArray();
            ulong[] agreed32 = req32.Where((_, idx) => idx % 2 == 0).ToArray();
            var state32p = new ThingsCrossroadProposalStateMessage
            {
                Location = loc,
                ProposalId = 32U,
                ProposerNetId = req32[0],
                ActIndex = 2,
                MapFingerprint = 0xDEAD_BEEF_F00D_CAFEUL,
                From = from,
                To = to,
                Price = 100,
                RequiredPayerIds = req32,
                AgreedPayerIds = agreed32,
                RemainingSeconds = 29.9f,
            };
            var writer32 = new PacketWriter();
            state32p.Serialize(writer32);
            Assert(writer32.BytePosition < 1024 && writer32.Buffer.Length == 1024,
                $"32P ThingsCrossroadProposalStateMessage exceeded 1024-byte PacketWriter buffer ({writer32.BytePosition} bytes, buf={writer32.Buffer.Length})");
            var reader32 = new PacketReader();
            byte[] copy32 = new byte[writer32.BytePosition];
            Array.Copy(writer32.Buffer, copy32, copy32.Length);
            reader32.Reset(copy32);
            var d32 = new ThingsCrossroadProposalStateMessage();
            d32.Deserialize(reader32);
            Assert(reader32.BitPosition == writer32.BitPosition &&
                   d32.RequiredPayerIds!.SequenceEqual(req32) &&
                   d32.AgreedPayerIds!.SequenceEqual(agreed32) &&
                   MathF.Abs(d32.RemainingSeconds - 29.9f) < 0.01f,
                "32P ThingsCrossroadProposalStateMessage roundtrip mismatch");

            // Non-subset literal fallback (id 99 not in RequiredPayerIds)
            var nonSubset = new ThingsCrossroadProposalStateMessage
            {
                Location = loc,
                ProposalId = 9U,
                ProposerNetId = 10UL,
                ActIndex = 0,
                MapFingerprint = 77UL,
                From = from,
                To = to,
                Price = 50,
                RequiredPayerIds = [10UL, 20UL, 30UL],
                AgreedPayerIds = [10UL, 99UL],
                RemainingSeconds = 12.0f,
            };
            (byte[] bNs, int bitsNs) = SerializeWireMessage(nonSubset);
            var dNs = (ThingsCrossroadProposalStateMessage)DeserializeWireMessage(bNs, bitsNs);
            Assert(dNs.RequiredPayerIds!.SequenceEqual([10UL, 20UL, 30UL]) &&
                   dNs.AgreedPayerIds!.SequenceEqual([10UL, 99UL]),
                "Non-subset AgreedPayerIds literal fallback failed roundtrip");

            // Out-of-order subset literal fallback (preserves exact order)
            var outOfOrder = nonSubset;
            outOfOrder.AgreedPayerIds = [30UL, 10UL];
            (byte[] bOo, int bitsOo) = SerializeWireMessage(outOfOrder);
            var dOo = (ThingsCrossroadProposalStateMessage)DeserializeWireMessage(bOo, bitsOo);
            Assert(dOo.AgreedPayerIds!.SequenceEqual([30UL, 10UL]),
                "Out-of-order AgreedPayerIds literal fallback did not preserve exact order");

            // Empty required & agreed
            var emptyState = nonSubset;
            emptyState.RequiredPayerIds = [];
            emptyState.AgreedPayerIds = [];
            (byte[] bEm, int bitsEm) = SerializeWireMessage(emptyState);
            var dEm = (ThingsCrossroadProposalStateMessage)DeserializeWireMessage(bEm, bitsEm);
            Assert(dEm.RequiredPayerIds!.Length == 0 && dEm.AgreedPayerIds!.Length == 0,
                "Empty RequiredPayerIds/AgreedPayerIds roundtrip mismatch");
        }

        // 5. ThingsNetUnlockCrossroadAction roundtrips (implicit, 2P, 32P < 1024, explicit empty 0 payers)
        {
            static ThingsNetUnlockCrossroadAction RoundtripAction(ThingsNetUnlockCrossroadAction src, out int byteLen, out int bufLen)
            {
                var w = new PacketWriter();
                src.Serialize(w);
                byteLen = w.BytePosition;
                bufLen = w.Buffer.Length;
                byte[] copy = new byte[w.BytePosition];
                Array.Copy(w.Buffer, copy, copy.Length);
                var r = new PacketReader();
                r.Reset(copy);
                var dst = new ThingsNetUnlockCrossroadAction();
                dst.Deserialize(r);
                Assert(r.BitPosition == w.BitPosition, "ThingsNetUnlockCrossroadAction bit length mismatch");
                return dst;
            }

            var implicitAct = RoundtripAction(new ThingsNetUnlockCrossroadAction
            {
                Act = 0,
                Fingerprint = 99UL,
                From = from,
                To = to,
                Price = 50,
                HasExplicitPayerIds = false,
                PayerIds = null,
                AllowInMultiplayerShop = false,
                ProposalId = 0U,
            }, out _, out _);
            Assert(!implicitAct.HasExplicitPayerIds && implicitAct.PayerIds == null &&
                   !implicitAct.AllowInMultiplayerShop && implicitAct.ProposalId == 0U,
                "Implicit ThingsNetUnlockCrossroadAction roundtrip mismatch");

            var shop2p = RoundtripAction(new ThingsNetUnlockCrossroadAction
            {
                Act = 1,
                Fingerprint = 0xABCDUL,
                From = from,
                To = to,
                Price = 75,
                HasExplicitPayerIds = true,
                PayerIds = [1UL, 2UL],
                AllowInMultiplayerShop = true,
                ProposalId = 7U,
            }, out _, out _);
            Assert(shop2p.HasExplicitPayerIds && shop2p.PayerIds!.SequenceEqual([1UL, 2UL]) &&
                   shop2p.AllowInMultiplayerShop && shop2p.ProposalId == 7U,
                "2P explicit shop ThingsNetUnlockCrossroadAction roundtrip mismatch");

            ulong[] payers32 = Enumerable.Range(1, 32).Select(i => 76561198000000100UL + (ulong)i).ToArray();
            var shop32p = RoundtripAction(new ThingsNetUnlockCrossroadAction
            {
                Act = 2,
                Fingerprint = 0x9999UL,
                From = from,
                To = to,
                Price = 100,
                HasExplicitPayerIds = true,
                PayerIds = payers32,
                AllowInMultiplayerShop = true,
                ProposalId = 88U,
            }, out int actBytes32, out int actBuf32);
            Assert(actBytes32 < 1024 && actBuf32 == 1024 && shop32p.PayerIds!.SequenceEqual(payers32),
                $"32P ThingsNetUnlockCrossroadAction exceeded buffer or drifted ({actBytes32} bytes)");

            // Explicit empty payer list (0 payers) must preserve HasExplicitPayerIds == true and []!
            var emptyExplicit = RoundtripAction(new ThingsNetUnlockCrossroadAction
            {
                Act = 0,
                Fingerprint = 555UL,
                From = from,
                To = to,
                Price = 50,
                HasExplicitPayerIds = true,
                PayerIds = [],
                AllowInMultiplayerShop = true,
                ProposalId = 12U,
            }, out _, out _);
            Assert(emptyExplicit.HasExplicitPayerIds && emptyExplicit.PayerIds != null && emptyExplicit.PayerIds.Length == 0,
                "HasExplicitPayerIds=true with empty PayerIds did not preserve 0-payer list");
            var emptyGameAction = (ThingsUnlockCrossroadAction)emptyExplicit.ToGameAction(dummyPlayer);
            Assert(emptyGameAction.HasExplicitPayerIds && emptyGameAction.PayerIds != null && emptyGameAction.PayerIds.Length == 0,
                "ToGameAction lost explicit empty 0-payer list");

            // Also verify ActionEnqueuedMessage & RequestEnqueueActionMessage wire framing
            var enq = new ActionEnqueuedMessage { playerId = 1UL, location = loc, action = shop2p };
            (byte[] eb, int eBits) = SerializeWireMessage(enq);
            var enqDecoded = (ActionEnqueuedMessage)DeserializeWireMessage(eb, eBits);
            Assert(enqDecoded.playerId == 1UL && enqDecoded.location == loc &&
                   enqDecoded.action is ThingsNetUnlockCrossroadAction { AllowInMultiplayerShop: true, ProposalId: 7U },
                "ActionEnqueuedMessage framing for ThingsNetUnlockCrossroadAction failed");

            var req = new RequestEnqueueActionMessage { location = loc, action = implicitAct };
            (byte[] rb, int rBits) = SerializeWireMessage(req);
            var reqDecoded = (RequestEnqueueActionMessage)DeserializeWireMessage(rb, rBits);
            Assert(reqDecoded.location == loc && reqDecoded.action is ThingsNetUnlockCrossroadAction { Price: 50 },
                "RequestEnqueueActionMessage framing for ThingsNetUnlockCrossroadAction failed");
        }

        // Verify explicit empty PayerIds (0 payers) rejects cleanly with Stale and charges nobody.
        {
            var p1 = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
            var p2 = Player.CreateForNewRun<Silent>(UnlockState.all, 2);
            var run = RunState.CreateForTest([p1, p2], seed: "explicit-empty-payers");
            var map = new CrossroadFixtureMap();
            run.Map = map;
            var plan = Crossroads.Ledger(run)!.EnsurePlan(run, map, 0)!;
            var road = plan.Roads[0];
            run.AddVisitedMapCoord(map.StartingMapPoint.coord);
            run.AddVisitedMapCoord(road.A);
            p1.Gold = 100;
            p2.Gold = 100;
            CrossroadPurchaseResult res = Crossroads.Purchase(
                p1, 0, plan.Fingerprint, road.A, road.B, 50,
                payerIds: [], allowInMultiplayerShop: true, hasExplicitPayerIds: true).GetAwaiter().GetResult();
            Assert(res == CrossroadPurchaseResult.Stale && !road.IsOpen && p1.Gold == 100 && p2.Gold == 100,
                $"Explicit 0-payer purchase must return Stale without charging (got {res})");
        }
    }

    private static async Task VerifyMpShopHappyPathsAsync()
    {
        // (a) 2P & 3P MerchantRoom full 2PC happy path
        foreach (int playerCount in new[] { 2, 3 })
        {
            using var cluster = new CrossroadFifoCluster(
                playerCount,
                _ => new MerchantRoom(),
                $"mp-shop-happy-{playerCount}p",
                initialGold: 120);

            CrossroadRecord road = cluster.Road(0);
            CrossroadPeerNode p2 = cluster.Peer(2);
            Assert(Crossroads.RequiresMultiplayerShopVote(cluster.Host.Run), "MerchantRoom MP run must require shop vote");

            // Client P2 proposes -> HasPendingProposeLock == true immediately before wire drain.
            bool started = p2.Session.TryStartLocalProposal(0, cluster.Fingerprint, road.A, road.B, 50, out CrossroadRejectReason startReason);
            Assert(started && startReason == CrossroadRejectReason.None, $"{playerCount}P client propose failed: {startReason}");
            Assert(p2.Session.HasPendingProposeLock && p2.Session.IsLocalShopLocked,
                $"{playerCount}P client must hold HasPendingProposeLock immediately on propose");

            // Duplicate propose while pending must fail with ProposalAlreadyActive and pulse card.
            Assert(!p2.Session.TryStartLocalProposal(0, cluster.Fingerprint, road.A, road.B, 50, out CrossroadRejectReason dupReason) &&
                   dupReason == CrossroadRejectReason.ProposalAlreadyActive &&
                   p2.SessionHost.PulseCount == 1,
                $"{playerCount}P duplicate local propose must reject with ProposalAlreadyActive & pulse HUD");

            // Drain Propose -> Host broadcasts ProposalState -> clients receive it.
            cluster.DrainClientToHost(2);
            Assert(cluster.Host.Session.HasActiveProposal && !cluster.Host.Session.IsLocalShopLocked,
                $"{playerCount}P host should hold active proposal unlocked until host agrees");
            uint proposalId = cluster.Host.Session.ActiveProposalId;
            Assert(proposalId > 0, "ProposalId must be nonzero");

            await cluster.DrainAllAsync();
            Assert(!p2.Session.HasPendingProposeLock && p2.Session.LockedProposalId == proposalId && p2.Session.IsLocalShopLocked,
                $"{playerCount}P proposer lock must promote from pending to proposalId={proposalId}");

            // Security check: non-host spoofed CancelMessage from peer 3 (or 99) must be ignored by P2!
            p2.NetProxy.Deliver(new ThingsCrossroadProposalCancelMessage
            {
                Location = cluster.CurrentLocation,
                ProposalId = proposalId,
                Reason = CrossroadRejectReason.Declined,
                ActorNetId = 99UL,
            }, senderId: 99UL);
            Assert(p2.Session.ActiveProposalId == proposalId && p2.Session.IsLocalShopLocked,
                "Client accepted ProposalCancelMessage from non-host sender!");

            if (playerCount == 3)
            {
                CrossroadPeerNode p3 = cluster.Peer(3);
                Assert(p3.Session.ActiveProposalId == proposalId && !p3.Session.IsLocalShopLocked,
                    "3P peer 3 should see active proposal unlocked before agreeing");
                Assert(p3.Session.TryVoteLocal(agree: true, out CrossroadRejectReason v3) && v3 == CrossroadRejectReason.None,
                    $"3P peer 3 agree failed: {v3}");
                Assert(p3.Session.IsLocalShopLocked, "3P peer 3 must lock shop immediately on Vote(Agree)");
                await cluster.DrainAllAsync();
                Assert(cluster.Host.Session.BuildCurrentViewState()!.AgreedPayerIds.SequenceEqual([2UL, 3UL]),
                    "3P host should track agreed payers [2, 3] before host votes");
            }

            cluster.ClearAllToasts();
            cluster.ClearObservedTraffic();

            // Host agrees -> commits & broadcasts ActionEnqueuedMessage with canonical PayerIds!
            Assert(cluster.Host.Session.TryVoteLocal(agree: true, out CrossroadRejectReason vh) && vh == CrossroadRejectReason.None,
                $"{playerCount}P host agree failed: {vh}");

            ActionEnqueuedMessage enqueued = cluster.ObservedHostSends
                .Select(static s => s.Message)
                .OfType<ActionEnqueuedMessage>()
                .Single();
            var netAct = (ThingsNetUnlockCrossroadAction)enqueued.action;
            ulong[] expectedPayers = Enumerable.Range(1, playerCount).Select(static i => (ulong)i).ToArray();
            Assert(netAct.AllowInMultiplayerShop && netAct.ProposalId == proposalId &&
                   netAct.HasExplicitPayerIds && netAct.PayerIds!.SequenceEqual(expectedPayers),
                $"{playerCount}P ActionEnqueuedMessage missing AllowInMultiplayerShop/canonical PayerIds/ProposalId");

            await cluster.DrainAllAsync();

            (ulong, int)[] expectedGold = expectedPayers.Select(id => (id, 70)).ToArray();
            cluster.AssertConsensus(expectedPayers, road.A, road.B, expectOpen: true, expectedGold);
            cluster.AssertAllUnlocked(expectedPayers);
            foreach (ulong pid in expectedPayers)
                cluster.AssertToastEmitted(pid, CrossroadRejectReason.None, CrossroadToastTone.Success);
        }
    }

    private static async Task VerifyFakeMerchantShopAndFightCancelAsync()
    {
        bool fightStarted = false;
        FakeMerchantFightOverrideProp.SetValue(null, (Func<IRunState, bool>)(_ => fightStarted));
        using var cluster = new CrossroadFifoCluster(
            2,
            _ => new EventRoom(ModelDb.Event<FakeMerchant>()),
            "mp-fake-merchant",
            initialGold: 150);

        Assert(Crossroads.RequiresMultiplayerShopVote(cluster.Host.Run) && Crossroads.CanPurchase(cluster.Host.Run),
            "FakeMerchant before fight must allow 2PC crossroad vote");

        // Happy path when !StartedFight
        CrossroadRecord road0 = cluster.Road(0);
        Assert(cluster.Peer(2).Session.TryStartLocalProposal(0, cluster.Fingerprint, road0.A, road0.B, 50, out _),
            "FakeMerchant client propose should succeed before fight");
        await cluster.DrainAllAsync();
        Assert(cluster.Host.Session.TryVoteLocal(agree: true, out _), "FakeMerchant host agree should succeed");
        await cluster.DrainAllAsync();
        cluster.AssertConsensus([1UL, 2UL], road0.A, road0.B, expectOpen: true, (1UL, 100), (2UL, 100));
        cluster.AssertAllUnlocked([1UL, 2UL]);

        // StartedFight cancels active proposal on Host & broadcasts unlock to clients
        CrossroadRecord road1 = cluster.Road(1);
        var loc1 = new RunLocation(0, road1.A, 0);
        cluster.MoveAllConnectedToRoad(road1.A, _ => new EventRoom(ModelDb.Event<FakeMerchant>()), loc1);
        cluster.ClearAllToasts();

        Assert(cluster.Peer(2).Session.TryStartLocalProposal(0, cluster.Fingerprint, road1.A, road1.B, 50, out _),
            "FakeMerchant second propose should succeed before fight");
        await cluster.DrainAllAsync();
        Assert(cluster.Host.Session.HasActiveProposal && cluster.Peer(2).Session.IsLocalShopLocked,
            "FakeMerchant second proposal should be active and lock proposer");

        fightStarted = true;
        Assert(Crossroads.IsFakeMerchantFightStarted(cluster.Host.Run) && !Crossroads.CanPurchase(cluster.Host.Run),
            "FakeMerchant fight override must disable CanPurchase");
        cluster.Host.Session.Tick();
        await cluster.DrainAllAsync();

        cluster.AssertConsensus([1UL, 2UL], road1.A, road1.B, expectOpen: false, (1UL, 100), (2UL, 100));
        cluster.AssertAllUnlocked([1UL, 2UL]);
        cluster.AssertToastEmitted(1UL, CrossroadRejectReason.CombatStarted, CrossroadToastTone.Warning);
        cluster.AssertToastEmitted(2UL, CrossroadRejectReason.CombatStarted, CrossroadToastTone.Warning);

        // Client independent tick safety net if StartedFight flips before Host cancel arrives
        fightStarted = false;
        CrossroadRecord road2 = cluster.Road(2);
        var loc2 = new RunLocation(0, road2.A, 0);
        cluster.MoveAllConnectedToRoad(road2.A, _ => new EventRoom(ModelDb.Event<FakeMerchant>()), loc2);
        Assert(cluster.Peer(2).Session.TryStartLocalProposal(0, cluster.Fingerprint, road2.A, road2.B, 50, out _),
            "FakeMerchant third propose should succeed");
        await cluster.DrainAllAsync();
        cluster.ClearAllToasts();

        fightStarted = true;
        cluster.Peer(2).Session.Tick();
        Assert(!cluster.Peer(2).Session.IsLocalShopLocked && !cluster.Peer(2).Session.HasActiveProposal,
            "Client tick must immediately unlock local shop when FakeMerchant fight starts");
        cluster.AssertToastEmitted(2UL, CrossroadRejectReason.CombatStarted, CrossroadToastTone.Warning);
        cluster.Host.Session.Tick();
        await cluster.DrainAllAsync();
        cluster.AssertAllUnlocked([1UL, 2UL]);
    }

    private static async Task VerifyInFlightShopPurchaseFifoOrderingAsync()
    {
        // (c1) 3P in-flight purchase (-20G) BEFORE Vote(Agree): postPurchaseGold (60) >= price (50) -> commits identically!
        {
            using var cluster = new CrossroadFifoCluster(3, _ => new MerchantRoom(), "mp-fifo-commit");
            cluster.SetGoldOnAllPeers((1UL, 100), (2UL, 80), (3UL, 120));
            CrossroadRecord road = cluster.Road(0);

            Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road.A, road.B, 50, out _),
                "Host propose failed in FIFO commit scenario");
            await cluster.DrainAllAsync();
            Assert(cluster.Peer(3).Session.TryVoteLocal(agree: true, out _), "P3 agree failed");
            await cluster.DrainAllAsync();

            cluster.ClearAllToasts();
            CrossroadPeerNode p2 = cluster.Peer(2);
            // P2 buys 20G item (reliable ShouldBroadcast = true) and immediately agrees with post-purchase 60G!
            p2.SimulateLocalShopPurchase(20, cluster.CurrentLocation);
            Assert(p2.LocalPlayer.Gold == 60, "P2 local gold should be 60 after 20G purchase");
            Assert(p2.Session.TryVoteLocal(agree: true, out _), "P2 agree with 60G failed");

            Type[] queuedC2 = cluster.PeekClientToHostTypes(2);
            Assert(queuedC2.Length == 2 &&
                   queuedC2[0] == typeof(GoldLostMessage) &&
                   queuedC2[1] == typeof(ThingsCrossroadVoteMessage),
                $"Expected [GoldLostMessage, Vote] in C2->Host FIFO, got [{string.Join(", ", queuedC2.Select(t => t.Name))}]");

            // Step 1: Host receives GoldLostMessage -> MUST relay to P3 BEFORE Vote/ActionEnqueued!
            Assert(cluster.DeliverOneClientToHost(2), "Expected GoldLostMessage delivery");
            Assert(cluster.Host.Run.GetPlayer(2)!.Gold == 60, "Host did not apply P2's -20G GoldLostMessage");
            Assert(cluster.PeekHostToClientTypes(3).SequenceEqual([typeof(GoldLostMessage)]),
                "Host did not relay ShouldBroadcast GoldLostMessage to P3 before local/subsequent dispatch");

            // Step 2: Host receives Vote(Agree, 60) -> commits -> ActionEnqueuedMessage queued AFTER relayed GoldLostMessage!
            Assert(cluster.DeliverOneClientToHost(2), "Expected Vote delivery");
            Type[] queuedH3 = cluster.PeekHostToClientTypes(3);
            Assert(queuedH3.Length == 2 &&
                   queuedH3[0] == typeof(GoldLostMessage) &&
                   queuedH3[1] == typeof(ActionEnqueuedMessage),
                $"P3 downlink FIFO violated relay-before-commit ordering: [{string.Join(", ", queuedH3.Select(t => t.Name))}]");

            await cluster.DrainAllAsync();
            cluster.AssertConsensus([1UL, 2UL, 3UL], road.A, road.B, expectOpen: true,
                (1UL, 50), (2UL, 10), (3UL, 70));
            cluster.AssertAllUnlocked([1UL, 2UL, 3UL]);
            foreach (ulong pid in new[] { 1UL, 2UL, 3UL })
                cluster.AssertToastEmitted(pid, CrossroadRejectReason.None, CrossroadToastTone.Success);
        }

        // (c2) 3P in-flight purchase (-20G) BEFORE Vote(Agree): postPurchaseGold (45) < price (50) -> rejects InsufficientGold!
        {
            using var cluster = new CrossroadFifoCluster(3, _ => new MerchantRoom(), "mp-fifo-reject");
            cluster.SetGoldOnAllPeers((1UL, 100), (2UL, 65), (3UL, 120));
            CrossroadRecord road = cluster.Road(0);

            Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road.A, road.B, 50, out _),
                "Host propose failed in FIFO reject scenario");
            await cluster.DrainAllAsync();
            uint pid = cluster.Host.Session.ActiveProposalId;

            CrossroadPeerNode p2 = cluster.Peer(2);
            p2.SimulateLocalShopPurchase(20, cluster.CurrentLocation);
            Assert(p2.LocalPlayer.Gold == 45, "P2 local gold should be 45");

            // Local UI check also blocks voting when below price.
            Assert(!p2.Session.TryVoteLocal(agree: true, out CrossroadRejectReason localPoor) &&
                   localPoor == CrossroadRejectReason.InsufficientGold,
                $"Expected local InsufficientGold guard, got {localPoor}");

            // Now send raw wire Vote(Agree, 45) behind GoldLostMessage(-20) to verify Host FIFO rejection.
            cluster.ClearAllToasts();
            p2.NetService.SendMessage(new ThingsCrossroadVoteMessage
            {
                Location = cluster.CurrentLocation,
                ProposalId = pid,
                Agree = true,
                LocalGold = 45,
                DeclineReason = CrossroadRejectReason.None,
            });

            await cluster.DrainAllAsync();
            cluster.AssertConsensus([1UL, 2UL, 3UL], road.A, road.B, expectOpen: false,
                (1UL, 100), (2UL, 45), (3UL, 120));
            cluster.AssertAllUnlocked([1UL, 2UL, 3UL]);
            foreach (ulong id in new[] { 1UL, 2UL, 3UL })
                cluster.AssertToastEmitted(id, CrossroadRejectReason.InsufficientGold, CrossroadToastTone.Error);
        }
    }

    private static async Task VerifyGoldMismatchRejectionAsync()
    {
        using var cluster = new CrossroadFifoCluster(2, _ => new MerchantRoom(), "mp-gold-mismatch", initialGold: 120);
        CrossroadRecord road = cluster.Road(0);

        // (d1) Stale gold on Vote(Agree)
        Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road.A, road.B, 50, out _),
            "Host propose failed");
        await cluster.DrainAllAsync();
        uint pid = cluster.Host.Session.ActiveProposalId;
        cluster.ClearAllToasts();

        cluster.Peer(2).NetService.SendMessage(new ThingsCrossroadVoteMessage
        {
            Location = cluster.CurrentLocation,
            ProposalId = pid,
            Agree = true,
            LocalGold = 95, // Host sees 120!
            DeclineReason = CrossroadRejectReason.None,
        });
        await cluster.DrainAllAsync();
        cluster.AssertConsensus([1UL, 2UL], road.A, road.B, expectOpen: false, (1UL, 120), (2UL, 120));
        cluster.AssertAllUnlocked([1UL, 2UL]);
        cluster.AssertToastEmitted(1UL, CrossroadRejectReason.GoldChanged, CrossroadToastTone.Warning);
        cluster.AssertToastEmitted(2UL, CrossroadRejectReason.GoldChanged, CrossroadToastTone.Warning);

        // (d2) Stale gold on Propose -> targeted ProposalId==0 cancel clears pending propose lock!
        cluster.ClearAllToasts();
        cluster.Peer(2).Run.GetPlayer(2)!.Gold = 105; // Desynced vs Host's 120
        Assert(cluster.Peer(2).Session.TryStartLocalProposal(0, cluster.Fingerprint, road.A, road.B, 50, out _),
            "P2 local propose should transmit");
        Assert(cluster.Peer(2).Session.HasPendingProposeLock, "P2 should hold pending lock");
        await cluster.DrainAllAsync();
        cluster.AssertAllUnlocked([1UL, 2UL]);
        cluster.AssertToastEmitted(2UL, CrossroadRejectReason.GoldChanged, CrossroadToastTone.Warning);
    }

    private static async Task VerifyBusyShopBlocksProposeAndVoteAsync()
    {
        using var cluster = new CrossroadFifoCluster(2, _ => new MerchantRoom(), "mp-shop-busy", initialGold: 120);
        CrossroadRecord road = cluster.Road(0);
        CrossroadPeerNode p2 = cluster.Peer(2);

        p2.SessionHost.IsShopBusy = true;
        cluster.ClearObservedTraffic();
        Assert(!p2.Session.TryStartLocalProposal(0, cluster.Fingerprint, road.A, road.B, 50, out CrossroadRejectReason r1) &&
               r1 == CrossroadRejectReason.LocalBusy,
            $"Busy propose should fail with LocalBusy, got {r1}");
        Assert(!p2.Session.HasPendingProposeLock && !p2.Session.IsLocalShopLocked && cluster.ObservedClientSends.Count == 0,
            "Busy propose must not lock shop or send packets");
        cluster.AssertToastEmitted(2UL, CrossroadRejectReason.LocalBusy, CrossroadToastTone.Warning);

        // Host proposes; busy P2 cannot agree without unlocking/sending anything.
        Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road.A, road.B, 50, out _),
            "Host propose failed");
        await cluster.DrainAllAsync();
        p2.ClearToasts();
        cluster.ClearObservedTraffic();

        Assert(!p2.Session.TryVoteLocal(agree: true, out CrossroadRejectReason r2) &&
               r2 == CrossroadRejectReason.LocalBusy,
            $"Busy vote should fail with LocalBusy, got {r2}");
        Assert(!p2.Session.IsLocalShopLocked && cluster.ObservedClientSends.Count == 0,
            "Busy vote must not lock shop or send packets");
        cluster.AssertToastEmitted(2UL, CrossroadRejectReason.LocalBusy, CrossroadToastTone.Warning);

        // Also verify CrossroadMultiplayerSync.LocalShopBusyOverride integration directly.
        p2.SessionHost.IsShopBusy = false;
        LocalShopBusyOverrideProp.SetValue(null, (Func<IRunState?, ulong, bool>)((_, id) => id == 2UL));
        Assert(CrossroadMultiplayerSync.IsLocalShopBusy(p2.Run, 2UL), "LocalShopBusyOverride did not take effect");
        Assert(!p2.Session.TryVoteLocal(agree: true, out CrossroadRejectReason r3) && r3 == CrossroadRejectReason.LocalBusy,
            $"LocalShopBusyOverride should block TryVoteLocal, got {r3}");
        LocalShopBusyOverrideProp.SetValue(null, null);
    }

    private static async Task VerifyCancelAfterAgreeRaceSafetyAsync()
    {
        using var cluster = new CrossroadFifoCluster(3, _ => new MerchantRoom(), "mp-cancel-after-agree", initialGold: 120);
        CrossroadRecord road0 = cluster.Road(0);
        CrossroadPeerNode p2 = cluster.Peer(2);
        CrossroadPeerNode p3 = cluster.Peer(3);

        // Subcase 1: Cancel wins race; P2 lock MUST stay held until Host Cancel arrives!
        Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road0.A, road0.B, 50, out _), "Propose failed");
        await cluster.DrainAllAsync();
        Assert(p2.Session.TryVoteLocal(agree: true, out _), "P2 agree failed");
        await cluster.DrainAllAsync();
        Assert(p2.Session.IsLocalShopLocked, "P2 must be locked after agree");

        cluster.ClearAllToasts();
        Assert(p2.Session.TryCancelLocal(out _), "P2 cancel-after-agree should send cancel request");
        Assert(p2.Session.IsLocalShopLocked, "CRITICAL: P2 unlocked shop BEFORE Host confirmed cancel!");
        Assert(p2.Session.BuildCurrentViewState()!.IsLocalCancelPending, "View should show IsLocalCancelPending while awaiting Host");

        // Even after Host receives P2's cancel, P2's lock stays held until P2 actually receives Host's Cancel message!
        cluster.DrainClientToHost(2);
        Assert(!cluster.Host.Session.HasActiveProposal && p2.Session.IsLocalShopLocked,
            "P2 lock must remain held until Host's ProposalCancelMessage arrives at P2");

        await cluster.DrainAllAsync();
        cluster.AssertAllUnlocked([1UL, 2UL, 3UL]);
        cluster.AssertConsensus([1UL, 2UL, 3UL], road0.A, road0.B, expectOpen: false,
            (1UL, 120), (2UL, 120), (3UL, 120));
        cluster.AssertToastEmitted(2UL, CrossroadRejectReason.Declined, CrossroadToastTone.Warning);

        // Subcase 2: Commit wins race (P3's Agree hits Host before P2's Cancel)!
        Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road0.A, road0.B, 50, out _), "Second propose failed");
        await cluster.DrainAllAsync();
        Assert(p2.Session.TryVoteLocal(agree: true, out _), "P2 second agree failed");
        await cluster.DrainAllAsync();

        cluster.ClearAllToasts();
        // P2 clicks Cancel (stays queued in C2->Host), P3 clicks Agree (arrives at Host FIRST!)
        Assert(p2.Session.TryCancelLocal(out _), "P2 cancel failed");
        Assert(p2.Session.IsLocalShopLocked, "P2 lock must remain held while cancel is in flight");
        Assert(p3.Session.TryVoteLocal(agree: true, out _), "P3 agree failed");

        cluster.DrainClientToHost(3); // Commit wins on Host!
        cluster.DrainClientToHost(2); // Stale cancel arrives after commit -> ignored cleanly!
        Assert(p2.Session.IsLocalShopLocked, "P2 must remain locked until ActionEnqueuedMessage executes locally");

        await cluster.DrainAllAsync();
        cluster.AssertConsensus([1UL, 2UL, 3UL], road0.A, road0.B, expectOpen: true,
            (1UL, 70), (2UL, 70), (3UL, 70));
        cluster.AssertAllUnlocked([1UL, 2UL, 3UL]);
        foreach (ulong id in new[] { 1UL, 2UL, 3UL })
            cluster.AssertToastEmitted(id, CrossroadRejectReason.None, CrossroadToastTone.Success);
    }

    private static async Task VerifyCancellationsTimeoutsAndLocationChangesAsync()
    {
        using var cluster = new CrossroadFifoCluster(3, _ => new MerchantRoom(), "mp-cancel-timeout-loc", initialGold: 150);
        CrossroadRecord road0 = cluster.Road(0);

        // 1. Peer decline
        Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road0.A, road0.B, 50, out _), "Propose failed");
        await cluster.DrainAllAsync();
        cluster.ClearAllToasts();
        Assert(cluster.Peer(2).Session.TryVoteLocal(agree: false, out _), "Decline failed");
        await cluster.DrainAllAsync();
        cluster.AssertAllUnlocked([1UL, 2UL, 3UL]);
        foreach (ulong id in new[] { 1UL, 2UL, 3UL })
            cluster.AssertToastEmitted(id, CrossroadRejectReason.Declined, CrossroadToastTone.Warning);

        // 2. Client proposer cancel
        Assert(cluster.Peer(2).Session.TryStartLocalProposal(0, cluster.Fingerprint, road0.A, road0.B, 50, out _), "P2 propose failed");
        await cluster.DrainAllAsync();
        cluster.ClearAllToasts();
        Assert(cluster.Peer(2).Session.TryCancelLocal(out _), "P2 proposer cancel failed");
        Assert(cluster.Peer(2).Session.IsLocalShopLocked, "Proposer lock must wait for Host cancel ack");
        await cluster.DrainAllAsync();
        cluster.AssertAllUnlocked([1UL, 2UL, 3UL]);
        foreach (ulong id in new[] { 1UL, 2UL, 3UL })
            cluster.AssertToastEmitted(id, CrossroadRejectReason.ProposerCancelled, CrossroadToastTone.Info);

        // 3. 30s Host timeout
        cluster.NowSeconds = 2000.0;
        Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road0.A, road0.B, 50, out _), "Timeout propose failed");
        await cluster.DrainAllAsync();
        cluster.ClearAllToasts();
        cluster.NowSeconds = 2029.5;
        cluster.Host.Session.Tick();
        Assert(cluster.Host.Session.HasActiveProposal, "Host must not time out before 30s");
        cluster.NowSeconds = 2030.1;
        cluster.Host.Session.Tick();
        await cluster.DrainAllAsync();
        cluster.AssertAllUnlocked([1UL, 2UL, 3UL]);
        foreach (ulong id in new[] { 1UL, 2UL, 3UL })
            cluster.AssertToastEmitted(id, CrossroadRejectReason.TimedOut, CrossroadToastTone.Warning);

        // 4. 35s Client lock watchdog (Host stalls / drops packet)
        cluster.NowSeconds = 3000.0;
        Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road0.A, road0.B, 50, out _), "Watchdog propose failed");
        await cluster.DrainAllAsync();
        Assert(cluster.Peer(2).Session.TryVoteLocal(agree: true, out _), "P2 agree failed");
        cluster.DropClientToHost(2); // Simulate stalled network where Host never replies
        cluster.ClearAllToasts();
        cluster.NowSeconds = 3034.5;
        cluster.Peer(2).Session.Tick();
        Assert(cluster.Peer(2).Session.IsLocalShopLocked, "Client lock watchdog fired too early (< 35s)");
        cluster.NowSeconds = 3035.1;
        cluster.Peer(2).Session.Tick();
        Assert(!cluster.Peer(2).Session.IsLocalShopLocked && !cluster.Peer(2).Session.HasActiveProposal,
            "Client lock watchdog did not release lock after 35s");
        cluster.AssertToastEmitted(2UL, CrossroadRejectReason.TimedOut, CrossroadToastTone.Warning);
        // Clean up host & P3 proposal via host timeout
        cluster.Host.Session.Tick();
        await cluster.DrainAllAsync();
        cluster.AssertAllUnlocked([1UL, 2UL, 3UL]);

        // 5. 12s Client pending-propose watchdog
        cluster.NowSeconds = 4000.0;
        cluster.ClearAllToasts();
        Assert(cluster.Peer(2).Session.TryStartLocalProposal(0, cluster.Fingerprint, road0.A, road0.B, 50, out _), "Pending watchdog propose failed");
        cluster.DropClientToHost(2);
        cluster.NowSeconds = 4011.5;
        cluster.Peer(2).Session.Tick();
        Assert(cluster.Peer(2).Session.HasPendingProposeLock, "Pending propose watchdog fired too early (< 12s)");
        cluster.NowSeconds = 4012.1;
        cluster.Peer(2).Session.Tick();
        Assert(!cluster.Peer(2).Session.HasPendingProposeLock && !cluster.Peer(2).Session.IsLocalShopLocked,
            "Pending propose watchdog did not clear after 12s");
        cluster.AssertToastEmitted(2UL, CrossroadRejectReason.TimedOut, CrossroadToastTone.Warning);

        // 6. Mid-vote room exit via real RunLocationTargetedMessageBuffer.OnLocationChanged Harmony prefix
        cluster.NowSeconds = 5000.0;
        Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road0.A, road0.B, 50, out _), "Room exit propose failed");
        await cluster.DrainAllAsync();
        Assert(cluster.Peer(2).Session.TryVoteLocal(agree: true, out _), "P2 agree failed");
        await cluster.DrainAllAsync();
        cluster.ClearAllToasts();

        CrossroadRecord road1 = cluster.Road(1);
        var loc1 = new RunLocation(0, road1.A, 0);
        cluster.MovePeerToRoad(1UL, road1.A, new MerchantRoom(), loc1, invokeBufferLocationChanged: true);
        await cluster.DrainAllAsync();
        cluster.AssertAllUnlocked([1UL, 2UL, 3UL]);
        foreach (ulong id in new[] { 1UL, 2UL, 3UL })
            cluster.AssertToastEmitted(id, CrossroadRejectReason.RoomChanged, CrossroadToastTone.Info);

        // 7. OnLocationChanged on a NEW location flushes buffered proposal destined for that new shop WITHOUT wiping it!
        // Host is already at loc1; P2 & P3 are still loading at loc0. Host opens a proposal at loc1!
        cluster.ClearAllToasts();
        Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road1.A, road1.B, 50, out _),
            "Host propose at new shop loc1 failed");
        uint newProposalId = cluster.Host.Session.ActiveProposalId;
        cluster.DrainHostToClient(2);
        cluster.DrainHostToClient(3);
        Assert(!cluster.Peer(2).Session.HasActiveProposal, "Proposal for unvisited loc1 must remain buffered on P2");

        // Now P2 enters loc1 -> OnLocationChanged prefix runs BEFORE flush -> buffered proposal MUST activate intact!
        cluster.MovePeerToRoad(2UL, road1.A, new MerchantRoom(), loc1, invokeBufferLocationChanged: true);
        Assert(cluster.Peer(2).Session.HasActiveProposal && cluster.Peer(2).Session.ActiveProposalId == newProposalId,
            $"OnLocationChanged wiped buffered proposal {newProposalId} for new shop location!");

        cluster.MovePeerToRoad(3UL, road1.A, new MerchantRoom(), loc1, invokeBufferLocationChanged: true);
        Assert(cluster.Peer(3).Session.ActiveProposalId == newProposalId, "P3 lost buffered proposal on OnLocationChanged");

        // Clean finish: cancel via Host so loc1 ends cleanly, then verify stale-loc0 + buffered-loc2 combo!
        cluster.Host.Session.TryCancelLocal(out _);
        await cluster.DrainAllAsync();

        // P2 still holds active proposal at loc1 when Host moves straight to loc2 and proposes;
        // withhold Cancel(loc1) from P2 so P2 has BOTH an active loc1 proposal AND a buffered loc2 ProposalState!
        Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road1.A, road1.B, 50, out _), "loc1 propose failed");
        await cluster.DrainAllAsync();
        Assert(cluster.Peer(2).Session.TryVoteLocal(agree: true, out _), "P2 agree on loc1 failed");
        await cluster.DrainAllAsync();
        Assert(cluster.Peer(2).Session.IsLocalShopLocked, "P2 should be locked on loc1 before room transition");
        uint oldId = cluster.Host.Session.ActiveProposalId;
        CrossroadRecord road2 = cluster.Road(2);
        var loc2 = new RunLocation(0, road2.A, 0);
        cluster.MovePeerToRoad(1UL, road2.A, new MerchantRoom(), loc2, invokeBufferLocationChanged: true);
        cluster.MovePeerToRoad(3UL, road2.A, new MerchantRoom(), loc2, invokeBufferLocationChanged: true);
        // Deliver loc2 proposal state to P2 while P2 still holds locked oldId at loc1.
        Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road2.A, road2.B, 50, out _), "loc2 propose failed");
        uint loc2Id = cluster.Host.Session.ActiveProposalId;
        Assert(loc2Id > oldId, "loc2 proposal id must increase");
        cluster.Peer(2).ClearToasts();
        cluster.Peer(2).NetProxy.Deliver(new ThingsCrossroadProposalStateMessage
        {
            Location = loc2,
            ProposalId = loc2Id,
            ProposerNetId = 1UL,
            ActIndex = 0,
            MapFingerprint = cluster.Fingerprint,
            From = road2.A,
            To = road2.B,
            Price = 50,
            RequiredPayerIds = [1UL, 2UL, 3UL],
            AgreedPayerIds = [1UL],
            RemainingSeconds = 28f,
        }, senderId: 1UL);
        Assert(cluster.Peer(2).Session.ActiveProposalId == oldId && cluster.Peer(2).Session.IsLocalShopLocked,
            "P2 should still hold locked loc1 proposal until transition");
        cluster.MovePeerToRoad(2UL, road2.A, new MerchantRoom(), loc2, invokeBufferLocationChanged: true);
        Assert(cluster.Peer(2).Session.ActiveProposalId == loc2Id && !cluster.Peer(2).Session.IsLocalShopLocked,
            $"Expected P2 to clear loc1 lock and mount buffered loc2 proposal {loc2Id}, got pid={cluster.Peer(2).Session.ActiveProposalId}, locked={cluster.Peer(2).Session.IsLocalShopLocked}");
        cluster.AssertToastEmitted(2UL, CrossroadRejectReason.RoomChanged, CrossroadToastTone.Info);
    }

    private static async Task VerifyDisconnectedTeammateExemptionsAsync()
    {
        // (h1) Pre-vote 3P where P3 is disconnected with 0G -> P1 & P2 pay 50G, P3 keeps 0G identically!
        {
            using var cluster = new CrossroadFifoCluster(3, _ => new MerchantRoom(), "mp-dc-prevote");
            cluster.SetGoldOnAllPeers((1UL, 100), (2UL, 100), (3UL, 0));
            CrossroadRecord road = cluster.Road(0);

            // Also verify Crossroads.ResolveConnectedPayerIds honors ConnectedPeerIdsOverride in canonical slot order.
            ConnectedPeerIdsOverrideProp.SetValue(null, (Func<IRunState, IEnumerable<ulong>?>)(_ => [2UL, 1UL, 2UL]));
            ulong[] resolved = Crossroads.ResolveConnectedPayerIds(cluster.Host.Run);
            Assert(resolved.SequenceEqual([1UL, 2UL]), $"Expected canonical [1, 2], got [{string.Join(", ", resolved)}]");
            ConnectedPeerIdsOverrideProp.SetValue(null, null);

            cluster.DisconnectClient(3UL);
            Assert(cluster.Peer(3).Session.IsLocalDisconnected, "P3 should mark local disconnected");

            Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road.A, road.B, 50, out _),
                "Host propose with 0G disconnected P3 must succeed");
            CrossroadProposalViewState hostView = cluster.Host.Session.BuildCurrentViewState()!;
            Assert(hostView.RequiredPayerIds.SequenceEqual([1UL, 2UL]) && hostView.ExemptedDisconnectedCount == 1,
                $"Expected Required=[1,2] and Exempt=1, got [{string.Join(",", hostView.RequiredPayerIds)}] exempt={hostView.ExemptedDisconnectedCount}");

            await cluster.DrainAllAsync();
            cluster.ClearObservedTraffic();
            Assert(cluster.Peer(2).Session.TryVoteLocal(agree: true, out _), "P2 agree failed");
            await cluster.DrainAllAsync();

            ActionEnqueuedMessage enq = cluster.ObservedHostSends.Select(s => s.Message).OfType<ActionEnqueuedMessage>().Single();
            var netAct = (ThingsNetUnlockCrossroadAction)enq.action;
            Assert(netAct.HasExplicitPayerIds && netAct.PayerIds!.SequenceEqual([1UL, 2UL]),
                "Host must stamp authoritative PayerIds=[1, 2]");

            // Replay same ActionEnqueuedMessage on P3's snapshot to prove 100% deterministic execution across all 3 peers!
            GameAction replayOnP3 = netAct.ToGameAction(cluster.Peer(3).Run.GetPlayer(1UL)!);
            replayOnP3.OnEnqueued(_ => { }, 1);
            await replayOnP3.Execute();

            cluster.AssertConsensus([1UL, 2UL, 3UL], road.A, road.B, expectOpen: true,
                (1UL, 50), (2UL, 50), (3UL, 0));
            cluster.AssertAllUnlocked([1UL, 2UL]);
        }

        // (h2) Solo-connected (2P where P2 is disconnected with 0G) -> Host commits immediately!
        {
            using var cluster = new CrossroadFifoCluster(2, _ => new MerchantRoom(), "mp-dc-solo");
            cluster.SetGoldOnAllPeers((1UL, 100), (2UL, 0));
            CrossroadRecord road = cluster.Road(0);
            cluster.DisconnectClient(2UL);
            cluster.ClearObservedTraffic();
            cluster.ClearAllToasts();

            Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road.A, road.B, 50, out _),
                "Solo-connected Host propose must commit immediately");
            Assert(!cluster.ObservedHostSends.Any(s => s.Message is ThingsCrossroadProposalStateMessage),
                "Solo-connected commit must not broadcast waiting ProposalState");
            await cluster.DrainAllAsync();
            cluster.AssertConsensus([1UL], road.A, road.B, expectOpen: true, (1UL, 50), (2UL, 0));
            cluster.AssertAllUnlocked([1UL]);
            cluster.AssertToastEmitted(1UL, CrossroadRejectReason.None, CrossroadToastTone.Success);
        }

        // (h3) Mid-vote disconnect of non-proposer P3 when P1 & P2 already agreed -> prunes P3 & immediately commits!
        {
            using var cluster = new CrossroadFifoCluster(3, _ => new MerchantRoom(), "mp-dc-midvote-commit", initialGold: 100);
            CrossroadRecord road = cluster.Road(0);
            Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road.A, road.B, 50, out _), "Propose failed");
            await cluster.DrainAllAsync();
            Assert(cluster.Peer(2).Session.TryVoteLocal(agree: true, out _), "P2 agree failed");
            await cluster.DrainAllAsync();
            Assert(cluster.Host.Session.HasActiveProposal && !road.IsOpen, "Should wait on P3 before disconnect");

            cluster.ClearAllToasts();
            cluster.DisconnectClient(3UL, notifyHostEvent: true);
            await cluster.DrainAllAsync();

            cluster.AssertConsensus([1UL, 2UL], road.A, road.B, expectOpen: true,
                (1UL, 50), (2UL, 50), (3UL, 100));
            cluster.AssertAllUnlocked([1UL, 2UL]);
            cluster.AssertToastEmitted(1UL, CrossroadRejectReason.None, CrossroadToastTone.Success);
            cluster.AssertToastEmitted(2UL, CrossroadRejectReason.None, CrossroadToastTone.Success);
        }

        // (h4) Mid-vote disconnect of proposer P2 -> Host cancels (ProposerCancelled) & unlocks remaining peers!
        {
            using var cluster = new CrossroadFifoCluster(3, _ => new MerchantRoom(), "mp-dc-proposer", initialGold: 100);
            CrossroadRecord road = cluster.Road(0);
            Assert(cluster.Peer(2).Session.TryStartLocalProposal(0, cluster.Fingerprint, road.A, road.B, 50, out _), "P2 propose failed");
            await cluster.DrainAllAsync();
            Assert(cluster.Peer(3).Session.TryVoteLocal(agree: true, out _), "P3 agree failed");
            await cluster.DrainAllAsync();

            cluster.ClearAllToasts();
            cluster.DisconnectClient(2UL, notifyHostEvent: true);
            await cluster.DrainAllAsync();

            cluster.AssertConsensus([1UL, 3UL], road.A, road.B, expectOpen: false,
                (1UL, 100), (2UL, 100), (3UL, 100));
            cluster.AssertAllUnlocked([1UL, 3UL]);
            cluster.AssertToastEmitted(1UL, CrossroadRejectReason.ProposerCancelled, CrossroadToastTone.Info);
            cluster.AssertToastEmitted(3UL, CrossroadRejectReason.ProposerCancelled, CrossroadToastTone.Info);
        }

        // (h5) Mid-vote PlayerRejoined -> Host cancels (PlayerRejoined) & unlocks peers!
        {
            using var cluster = new CrossroadFifoCluster(3, _ => new MerchantRoom(), "mp-rejoin-cancel", initialGold: 100);
            CrossroadRecord road = cluster.Road(0);
            cluster.DisconnectClient(3UL, notifyHostEvent: true);
            Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road.A, road.B, 50, out _), "Propose failed");
            await cluster.DrainAllAsync();

            cluster.ClearAllToasts();
            cluster.Host.Session.NotifyPlayerRejoined(3UL);
            await cluster.DrainAllAsync();

            cluster.AssertConsensus([1UL, 2UL], road.A, road.B, expectOpen: false,
                (1UL, 100), (2UL, 100), (3UL, 100));
            cluster.AssertAllUnlocked([1UL, 2UL]);
            cluster.AssertToastEmitted(1UL, CrossroadRejectReason.PlayerRejoined, CrossroadToastTone.Info);
            cluster.AssertToastEmitted(2UL, CrossroadRejectReason.PlayerRejoined, CrossroadToastTone.Info);
        }
    }

    private static async Task VerifySpoofStripAndUnvotedShopRejectionAsync()
    {
        // (i1) MP MerchantRoom: unvoted AllowInMultiplayerShop=false AND spoofed AllowInMultiplayerShop=true!
        foreach (bool spoofFlags in new[] { false, true })
        {
            using var cluster = new CrossroadFifoCluster(
                2,
                _ => new MerchantRoom(),
                $"mp-shop-spoof-{spoofFlags}",
                initialGold: 120);
            CrossroadRecord road = cluster.Road(0);
            CrossroadPeerNode p2 = cluster.Peer(2);
            cluster.ClearObservedTraffic();
            cluster.ClearAllToasts();

            var unvoted = new ThingsUnlockCrossroadAction(
                p2.LocalPlayer,
                0,
                cluster.Fingerprint,
                road.A,
                road.B,
                50,
                payerIds: spoofFlags ? [1UL] : null,
                allowInMultiplayerShop: spoofFlags,
                proposalId: spoofFlags ? 777U : 0U,
                hasExplicitPayerIds: spoofFlags);
            p2.ActionSync.RequestEnqueue(unvoted);
            await cluster.DrainAllAsync();

            ActionEnqueuedMessage enq = cluster.ObservedHostSends.Select(s => s.Message).OfType<ActionEnqueuedMessage>().Single();
            var stamped = (ThingsNetUnlockCrossroadAction)enq.action;
            Assert(!stamped.AllowInMultiplayerShop && stamped.ProposalId == 0U,
                $"Host failed to strip spoofed shop flags (allow={stamped.AllowInMultiplayerShop}, pid={stamped.ProposalId})");
            Assert(stamped.HasExplicitPayerIds && stamped.PayerIds!.SequenceEqual([1UL, 2UL]),
                "Host failed to stamp authoritative connected payers [1, 2]");

            cluster.AssertConsensus([1UL, 2UL], road.A, road.B, expectOpen: false, (1UL, 120), (2UL, 120));
            cluster.AssertToastEmitted(1UL, CrossroadRejectReason.ShopVoteRequired, CrossroadToastTone.Warning);
            cluster.AssertToastEmitted(2UL, CrossroadRejectReason.ShopVoteRequired, CrossroadToastTone.Warning);
        }

        // (i2) Normal room (RestSiteRoom): client spoofs PayerIds=[1], AllowInMultiplayerShop=true, ProposalId=888
        // -> Host strips shop flags AND stamps [1, 2] so P2 cannot dodge paying!
        {
            using var cluster = new CrossroadFifoCluster(2, _ => new RestSiteRoom(), "mp-normal-spoof", initialGold: 120);
            CrossroadRecord road = cluster.Road(0);
            CrossroadPeerNode p2 = cluster.Peer(2);
            cluster.ClearObservedTraffic();

            var spoofed = new ThingsUnlockCrossroadAction(
                p2.LocalPlayer,
                0,
                cluster.Fingerprint,
                road.A,
                road.B,
                50,
                payerIds: [1UL],
                allowInMultiplayerShop: true,
                proposalId: 888U,
                hasExplicitPayerIds: true);
            p2.ActionSync.RequestEnqueue(spoofed);
            await cluster.DrainAllAsync();

            ActionEnqueuedMessage enq = cluster.ObservedHostSends.Select(s => s.Message).OfType<ActionEnqueuedMessage>().Single();
            var stamped = (ThingsNetUnlockCrossroadAction)enq.action;
            Assert(!stamped.AllowInMultiplayerShop && stamped.ProposalId == 0U &&
                   stamped.HasExplicitPayerIds && stamped.PayerIds!.SequenceEqual([1UL, 2UL]),
                "Host failed to strip spoofed flags or overwrite spoofed PayerIds in normal room");

            cluster.AssertConsensus([1UL, 2UL], road.A, road.B, expectOpen: true, (1UL, 70), (2UL, 70));
        }
    }

    private static async Task VerifyCanEnqueueNowGuardsAsync()
    {
        using var cluster = new CrossroadFifoCluster(3, _ => new MerchantRoom(), "mp-can-enqueue-guard", initialGold: 120);
        CrossroadRecord road0 = cluster.Road(0);
        CrossroadRecord road1 = cluster.Road(1);

        // Start an unrelated active proposal on road0 (P1 proposes -> all 3 peers see it).
        Assert(cluster.Host.Session.TryStartLocalProposal(0, cluster.Fingerprint, road0.A, road0.B, 50, out _), "Propose failed");
        await cluster.DrainAllAsync();
        uint activeId = cluster.Host.Session.ActiveProposalId;

        cluster.ClearObservedTraffic();
        cluster.ClearAllToasts();

        // Host enters Transitioning (e.g. room transition / combat-end deferral window).
        // P3 sends an unvoted action request -> Host MUST refuse BEFORE ActionEnqueuedMessage,
        // send targeted ProposalCancelMessage(ProposalId == 0) ONLY to P3, and PRESERVE activeId!
        cluster.Host.SessionHost.CanEnqueueOverride = CrossroadRejectReason.Transitioning;
        var blockedAction = new ThingsUnlockCrossroadAction(
            cluster.Peer(3).LocalPlayer, 0, cluster.Fingerprint, road1.A, road1.B, 50);
        cluster.Peer(3).ActionSync.RequestEnqueue(blockedAction);
        await cluster.DrainAllAsync();

        Assert(!cluster.ObservedHostSends.Any(s => s.Message is ActionEnqueuedMessage),
            "Host emitted ActionEnqueuedMessage despite CanEnqueueNow == false!");
        var targeted = cluster.ObservedHostSends
            .Where(s => s.Message is ThingsCrossroadProposalCancelMessage)
            .ToArray();
        Assert(targeted.Length == 1 && targeted[0].TargetPeerId == 3UL,
            $"Expected single targeted cancel to peer 3, got count={targeted.Length}");
        var cancelMsg = (ThingsCrossroadProposalCancelMessage)targeted[0].Message;
        Assert(cancelMsg.ProposalId == 0U && cancelMsg.Reason == CrossroadRejectReason.Transitioning,
            $"Expected ProposalId=0 & Transitioning, got pid={cancelMsg.ProposalId}, reason={cancelMsg.Reason}");
        cluster.AssertToastEmitted(3UL, CrossroadRejectReason.Transitioning, CrossroadToastTone.Warning);
        Assert(cluster.Peer(2).Toasts.Count == 0, "Peer 2 should not receive peer 3's targeted rejection toast");
        Assert(cluster.Host.Session.ActiveProposalId == activeId &&
               cluster.Peer(2).Session.ActiveProposalId == activeId &&
               cluster.Peer(3).Session.ActiveProposalId == activeId,
            "Targeted ProposalId==0 rejection cleared an unrelated active proposal!");

        // Authorized shop commit hitting Transitioning right inside PrepareHostActionEnqueue cancels cleanly with zero ActionEnqueuedMessage.
        cluster.Host.SessionHost.CanEnqueueOverride = null;
        cluster.ClearObservedTraffic();
        cluster.ClearAllToasts();
        Assert(cluster.Peer(2).Session.TryVoteLocal(agree: true, out _), "P2 agree failed");
        await cluster.DrainAllAsync();
        cluster.Host.SessionHost.BeforeEnqueueUnlockAction = _ =>
            cluster.Host.SessionHost.CanEnqueueOverride = CrossroadRejectReason.Transitioning;
        Assert(cluster.Peer(3).Session.TryVoteLocal(agree: true, out _), "P3 agree failed");
        await cluster.DrainAllAsync();
        cluster.Host.SessionHost.BeforeEnqueueUnlockAction = null;
        cluster.Host.SessionHost.CanEnqueueOverride = null;

        Assert(!cluster.ObservedHostSends.Any(s => s.Message is ActionEnqueuedMessage),
            "Host emitted ActionEnqueuedMessage when CanEnqueueNow flipped false at commit time");
        cluster.AssertAllUnlocked([1UL, 2UL, 3UL]);
        foreach (ulong id in new[] { 1UL, 2UL, 3UL })
            cluster.AssertToastEmitted(id, CrossroadRejectReason.Transitioning, CrossroadToastTone.Warning);

        // Real Crossroads.CanEnqueueNow checks: CombatState deferral window, override, and v0.114.0 IsChangingRooms.
        cluster.Host.ActionSync.SetCombatState(ActionSynchronizerCombatState.PlayPhase);
        Assert(!CallCanEnqueueNow(cluster.Host.Run, cluster.Host.ActionSync, out CrossroadRejectReason combatReason) &&
               combatReason == CrossroadRejectReason.CombatInProgress,
            $"Expected CombatInProgress while ActionQueueSynchronizer is in PlayPhase, got {combatReason}");
        cluster.Host.ActionSync.SetCombatState(ActionSynchronizerCombatState.NotInCombat);
        Assert(CallCanEnqueueNow(cluster.Host.Run, cluster.Host.ActionSync, out _),
            "CanEnqueueNow must recover once CombatState returns to NotInCombat");

        CanEnqueueNowOverrideProp.SetValue(null, (Func<IRunState, CrossroadRejectReason?>)(_ => CrossroadRejectReason.Transitioning));
        Assert(!CallCanEnqueueNow(cluster.Host.Run, cluster.Host.ActionSync, out CrossroadRejectReason ovReason) &&
               ovReason == CrossroadRejectReason.Transitioning,
            $"CanEnqueueNowOverride failed (got {ovReason})");
        CanEnqueueNowOverrideProp.SetValue(null, null);

#if STS2_V113_1
        bool prevChanging = RunManager.Instance.IsChangingRooms;
        try
        {
            RunManagerIsChangingRoomsProp.SetValue(RunManager.Instance, true);
            Assert(!CallCanEnqueueNow(cluster.Host.Run, cluster.Host.ActionSync, out CrossroadRejectReason chgReason) &&
                   chgReason == CrossroadRejectReason.Transitioning,
                $"v0.114.0 IsChangingRooms guard failed (got {chgReason})");
        }
        finally
        {
            RunManagerIsChangingRoomsProp.SetValue(RunManager.Instance, prevChanging);
        }
#endif
    }

    private static async Task VerifyBufferedRewardsWaitAsync()
    {
        object? previousRunState = RunManagerStateProp.GetValue(RunManager.Instance);
        try
        {
            // (k1) Gold starts below price while buffered rewards are pending, then rises after ~100ms -> unlocks!
            {
                using var cluster = new CrossroadFifoCluster(
                    2,
                    run => new CombatRoom(ModelDb.Encounter<ThingsCaveGodBossEncounter>().ToMutable(), run),
                    "mp-buffered-rewards-ok");
                CrossroadPeerNode host = cluster.Host;
                CrossroadRecord road = cluster.Road(0);
                host.Run.GetPlayer(1UL)!.Gold = 100;
                host.Run.GetPlayer(2UL)!.Gold = 25;
                RunManagerStateProp.SetValue(RunManager.Instance, host.Run);

                bool buffered = true;
                RewardWaitTimeoutMsProp.SetValue(null, 2000);
                RewardWaitPollMsProp.SetValue(null, 20);
                HasBufferedRewardsOverrideProp.SetValue(
                    null,
                    (Func<IRunState, IReadOnlyList<Player>, bool>)((_, shortPayers) =>
                        buffered && shortPayers.Any(p => p.NetId == 2UL)));

                var action = new ThingsUnlockCrossroadAction(
                    host.LocalPlayer, 0, cluster.Fingerprint, road.A, road.B, 50,
                    payerIds: [1UL, 2UL], allowInMultiplayerShop: false, proposalId: 0U, hasExplicitPayerIds: true);
                action.OnEnqueued(_ => { }, 1);
                Task execTask = action.Execute();
                Assert(!execTask.IsCompleted, "ExecuteAction should suspend while teammate has buffered combat rewards");

                await Task.Delay(110);
                Assert(!execTask.IsCompleted, "ExecuteAction returned before buffered rewards cleared");
                host.Run.GetPlayer(2UL)!.Gold = 75;
                buffered = false;
                await execTask;

                Assert(action.Exception == null && road.IsOpen,
                    $"ExecuteAction failed after buffered rewards arrived: {action.Exception}");
                Assert(host.Run.GetPlayer(1UL)!.Gold == 50 && host.Run.GetPlayer(2UL)!.Gold == 25,
                    $"Unexpected post-reward gold: p1={host.Run.GetPlayer(1UL)!.Gold}, p2={host.Run.GetPlayer(2UL)!.Gold}");
                cluster.AssertToastEmitted(1UL, CrossroadRejectReason.None, CrossroadToastTone.Success);
            }

            // (k2) Short timeout when gold never rises -> cleanly fails with InsufficientGold & zero gold spent!
            {
                using var cluster = new CrossroadFifoCluster(
                    2,
                    run => new CombatRoom(ModelDb.Encounter<ThingsCaveGodBossEncounter>().ToMutable(), run),
                    "mp-buffered-rewards-timeout");
                CrossroadPeerNode host = cluster.Host;
                CrossroadRecord road = cluster.Road(0);
                host.Run.GetPlayer(1UL)!.Gold = 100;
                host.Run.GetPlayer(2UL)!.Gold = 25;
                RunManagerStateProp.SetValue(RunManager.Instance, host.Run);

                RewardWaitTimeoutMsProp.SetValue(null, 120);
                RewardWaitPollMsProp.SetValue(null, 20);
                HasBufferedRewardsOverrideProp.SetValue(
                    null,
                    (Func<IRunState, IReadOnlyList<Player>, bool>)((_, _) => true));

                var action = new ThingsUnlockCrossroadAction(
                    host.LocalPlayer, 0, cluster.Fingerprint, road.A, road.B, 50,
                    payerIds: [1UL, 2UL], allowInMultiplayerShop: false, proposalId: 0U, hasExplicitPayerIds: true);
                action.OnEnqueued(_ => { }, 1);
                var sw = Stopwatch.StartNew();
                await action.Execute();
                sw.Stop();

                Assert(action.Exception == null && !road.IsOpen,
                    "Buffered-reward timeout must reject cleanly without opening road or throwing");
                Assert(host.Run.GetPlayer(1UL)!.Gold == 100 && host.Run.GetPlayer(2UL)!.Gold == 25,
                    "Buffered-reward timeout mutated player gold");
                Assert(sw.ElapsedMilliseconds >= 80 && sw.ElapsedMilliseconds < 2000,
                    $"Unexpected buffered-reward timeout duration: {sw.ElapsedMilliseconds}ms");
                Assert(host.Toasts.Any(t => t.Reason == CrossroadRejectReason.InsufficientGold && t.ActorNetId == 2UL),
                    "Buffered-reward timeout did not emit InsufficientGold toast attributed to peer 2");
            }
        }
        finally
        {
            RunManagerStateProp.SetValue(RunManager.Instance, previousRunState);
            ResetCrossroadTestHooks();
        }
    }

    private static async Task VerifyCrossroadMultiplayerAsync()
    {
        var mpHarmony = new Harmony("Things.Crossroads.MultiplayerProbe");
        try
        {
            // Verify target-specific merchant lock patch classes exist on both v0.114.0 and v0.111.1.
#if STS2_V113_1
            Assert(ImplementationAssembly.GetType("STS2_Things.Map.CrossroadMerchantPurchaseLockPatch") != null,
                "Missing v0.114.0 CrossroadMerchantPurchaseLockPatch");
#else
            Assert(ImplementationAssembly.GetType("STS2_Things.Map.CrossroadMerchantEntryLockPatch") != null,
                "Missing v0.111.1 CrossroadMerchantEntryLockPatch");
            Assert(ImplementationAssembly.GetType("STS2_Things.Map.CrossroadMerchantCardRemovalLockPatch") != null,
                "Missing v0.111.1 CrossroadMerchantCardRemovalLockPatch");
#endif
            foreach (string patchName in new[]
            {
                "CrossroadSyncLocationChangedPatch",
                "CrossroadActionEnqueueStampPatch",
                "CrossroadRequestEnqueueGuardPatch",
            })
            {
                mpHarmony.CreateClassProcessor(
                    ImplementationAssembly.GetType("STS2_Things.Map." + patchName, throwOnError: true)!).Patch();
            }

            VerifyCrossroadNetRegistrationAndPackets();
            await VerifyMpShopHappyPathsAsync();
            await VerifyFakeMerchantShopAndFightCancelAsync();
            await VerifyInFlightShopPurchaseFifoOrderingAsync();
            await VerifyGoldMismatchRejectionAsync();
            await VerifyBusyShopBlocksProposeAndVoteAsync();
            await VerifyCancelAfterAgreeRaceSafetyAsync();
            await VerifyCancellationsTimeoutsAndLocationChangesAsync();
            await VerifyDisconnectedTeammateExemptionsAsync();
            await VerifySpoofStripAndUnvotedShopRejectionAsync();
            await VerifyCanEnqueueNowGuardsAsync();
            await VerifyBufferedRewardsWaitAsync();
        }
        finally
        {
            ResetCrossroadTestHooks();
            mpHarmony.UnpatchAll(mpHarmony.Id);
        }
    }
}
