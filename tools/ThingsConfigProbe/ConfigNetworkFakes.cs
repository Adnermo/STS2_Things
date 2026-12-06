using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

public class ConfigNetworkFake : DispatchProxy
{
    public NetGameType Kind;
    public ulong Id;
    public bool Connected = true;
    public NetClient? Client;
    public ConfigFakeHostTransport? HostTransport;
    public readonly List<INetMessage> Sent = [];
    public readonly List<(INetMessage Message, ulong? PeerId)> SentTargets = [];
    public readonly Dictionary<Type, Delegate> Handlers = [];
    public NetError? DisconnectReason;
    private readonly Dictionary<string, Delegate?> _events = [];

    public static (INetHostGameService Service, ConfigNetworkFake Fake) Host()
    {
        INetHostGameService service = Create<INetHostGameService, ConfigNetworkFake>();
        var fake = (ConfigNetworkFake)(object)service;
        fake.Kind = NetGameType.Host;
        fake.Id = 1;
        return (service, fake);
    }

    public static (INetHostGameService Service, ConfigNetworkFake Fake) HostWithTransport()
    {
        (INetHostGameService service, ConfigNetworkFake fake) = Host();
        fake.HostTransport = new ConfigFakeHostTransport(
            service as INetHostHandler ?? Create<INetHostHandler, ConfigSilentListener>());
        return (service, fake);
    }

    public void RaiseClientConnected(ulong peerId)
    {
        HostTransport?.Peers.Add(peerId);
        if (_events.TryGetValue("ClientConnected", out Delegate? handler) && handler is Action<ulong> action)
            action(peerId);
    }

    public static (INetClientGameService Service, ConfigNetworkFake Fake) Peer()
    {
        INetClientGameService service = Create<INetClientGameService, ConfigNetworkFake>();
        var fake = (ConfigNetworkFake)(object)service;
        fake.Kind = NetGameType.Client;
        fake.Id = 2;
        fake.Client = new ConfigFakeTransport(service as INetClientHandler ?? Create<INetClientHandler, ConfigSilentListener>());
        return (service, fake);
    }

    public void Deliver(INetMessage message, ulong sender = 1) => Handlers[message.GetType()].DynamicInvoke(message, sender);

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        args ??= [];
        string name = method!.Name;
        if (name == "get_Type") return Kind;
        if (name == "get_NetId") return Id;
        if (name == "get_NetClient") return Client;
        if (name == "get_NetHost") return HostTransport;
        if (name == "get_IsConnected") return Connected;
        if (name == "get_ConnectedPeers") return new List<NetClientData>();
        if (name == "DisconnectClient")
        {
            ulong peerId = (ulong)args[0]!;
            HostTransport?.Peers.Remove(peerId);
            return null;
        }
        if (name == "SendMessage")
        {
            var msg = (INetMessage)args[0]!;
            ulong? peerId = args.Length >= 2 && args[1] is ulong target ? target : null;
            if (peerId.HasValue && HostTransport != null && peerId.Value != Id && !HostTransport.Peers.Contains(peerId.Value))
                throw new InvalidOperationException($"Could not find connection for peer {peerId.Value}!");
            Sent.Add(msg);
            SentTargets.Add((msg, peerId));
            return null;
        }
        if (name == "RegisterMessageHandler")
        {
            Type type = method.GetGenericArguments()[0];
            Handlers[type] = Delegate.Combine(Handlers.GetValueOrDefault(type), (Delegate)args[0]!)!;
            return null;
        }
        if (name == "UnregisterMessageHandler")
        {
            Type type = method.GetGenericArguments()[0];
            Delegate? remaining = Delegate.Remove(Handlers.GetValueOrDefault(type), (Delegate)args[0]!);
            if (remaining is null) Handlers.Remove(type); else Handlers[type] = remaining;
            return null;
        }
        if (name.StartsWith("add_"))
        {
            _events[name[4..]] = Delegate.Combine(_events.GetValueOrDefault(name[4..]), (Delegate?)args[0]);
            return null;
        }
        if (name.StartsWith("remove_"))
        {
            _events[name[7..]] = Delegate.Remove(_events.GetValueOrDefault(name[7..]), (Delegate?)args[0]);
            return null;
        }
        if (name == "Disconnect")
        {
            DisconnectReason = (NetError)args[0]!;
            Connected = false;
            return null;
        }
        return method.ReturnType == typeof(void) || !method.ReturnType.IsValueType
            ? null : Activator.CreateInstance(method.ReturnType);
    }
}

public class ConfigSilentListener : DispatchProxy
{
    protected override object? Invoke(MethodInfo? method, object?[]? args) =>
        method!.ReturnType == typeof(void) || !method.ReturnType.IsValueType
            ? null : Activator.CreateInstance(method.ReturnType);
}

public sealed class ConfigFakeTransport(INetClientHandler handler) : NetClient(handler)
{
    public override bool IsConnected => true;
    public override ulong NetId => 2;
    public override ulong HostNetId => 1;
    public override void Update() { }
    public override void SendMessageToHost(byte[] bytes, int length, NetTransferMode mode, int channel = 0) { }
    public override void DisconnectFromHost(NetError reason, bool now = false) { }
    public override string? GetRawLobbyIdentifier() => "config-probe";
}

public sealed class ConfigFakeHostTransport(INetHostHandler handler) : NetHost(handler)
{
    public readonly HashSet<ulong> Peers = [];
    public override IEnumerable<ulong> ConnectedPeerIds => Peers;
    public override bool IsConnected => true;
    public override ulong NetId => 1;
    public override void Update() { }
    public override void SetHostIsClosed(bool isClosed) { }
    public override void SendMessageToClient(ulong peerId, byte[] bytes, int length, NetTransferMode mode, int channel = 0)
    {
        if (!Peers.Contains(peerId))
            throw new InvalidOperationException($"Could not find connection for peer {peerId}!");
    }
    public override void SendMessageToAll(byte[] bytes, int length, NetTransferMode mode, int channel = 0) { }
#if STS2_V113_1
    public override void DisconnectClient(ulong peerId, NetError reason, bool now = false, string? debugReason = null) => Peers.Remove(peerId);
#else
    public override void DisconnectClient(ulong peerId, NetError reason, bool now = false) => Peers.Remove(peerId);
#endif
    public override void StopHost(NetError reason, bool now = false) => Peers.Clear();
    public override string? GetRawLobbyIdentifier() => "config-probe-host";
}
