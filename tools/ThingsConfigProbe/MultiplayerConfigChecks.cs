using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Config;

public static class MultiplayerConfigChecks
{
    public static void Run()
    {
        typeof(MessageTypes).GetMethod("Initialize")?.Invoke(null, null);
        MultiplayerConfig.Clear();
        Reset();
        ThingsModConfig.SetValue(ThingsModConfig.FeatureGuaranteedDepthsEnabled, true);
        ThingsModConfig.SetValue(ThingsModConfig.BossOnlyModBosses, true);
        ThingsModConfig.SetValue(ThingsModConfig.BossOriginFogmogWeightPercent, 900);
        ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleStatPercent, 150);
        ThingsModConfig.SetValue(ThingsModConfig.EncounterSoulRoesWeightPercent, 10);
        ThingsModConfig.SetValue(ThingsModConfig.EncounterQuirkyHopperEnabled, false);
        ThingsModConfig.SetValue(ThingsModConfig.EncounterLanternFishWeakEnabled, false);
        ThingsModConfig.SetValue(ThingsModConfig.EventBackroomsEnabled, false);
        ThingsModConfig.SetValue(ThingsModConfig.EventCuttingItCloseWeightPercent, 600);
        ThingsModConfig.SetValue(ThingsModConfig.CardCollisionEnabled, false);
        ThingsModConfig.SetValue(ThingsModConfig.NeowRelicWhiteFlagEnabled, false);
        var (host, hostWire) = ConfigNetworkFake.Host();
        var listener = DispatchProxy.Create<IStartRunLobbyListener, ConfigSilentListener>();
        var ctor = typeof(StartRunLobby).GetConstructors().First();
        var ctorParams = ctor.GetParameters();
        object?[] ctorArgs = ctorParams.Length == 5 && ctorParams[1].ParameterType == typeof(bool)
            ? [GameMode.Standard, false, host, listener, 4]
            : ctorParams.Length == 5
                ? [GameMode.Standard, host, listener, 4, null]
                : [GameMode.Standard, host, listener, 4];
        var lobby = (StartRunLobby)ctor.Invoke(ctorArgs);
        Assert(MultiplayerConfig.IsHost && !MultiplayerConfig.IsLocked, "Host lobby was not attached by its constructor.");
        ThingsModConfig.SetValue(ThingsModConfig.FeatureCustomBgmEnabled, false);
        var preview = (ThingsConfigSnapshotMessage)hostWire.Sent.Last();
        int sentBeforeLobbyMobileToggle = hostWire.Sent.Count;
        ThingsModConfig.SetValue(ThingsModConfig.FeatureMobileModeEnabled, true);
        Assert(ThingsModConfig.IsMobileModeEnabled && hostWire.Sent.Count == sentBeforeLobbyMobileToggle,
            "Host toggling LocalOnly FeatureMobileModeEnabled in lobby must stay local without broadcasting.");
        Assert(MultiplayerConfig.PrepareRun(host), "Host could not prepare run.");
        var final = (ThingsConfigSnapshotMessage)hostWire.Sent.Last();
        Assert(final.Locked && final.IsValid(), "Host did not send a final valid snapshot.");
        Assert(final.Version == ThingsConfigSnapshotMessage.Protocol && final.Version == 3 &&
               final.Values.Length == ThingsModConfig.SyncedEntries.Count && final.Values.Length >= 204 &&
               ThingsModConfig.IsLocalOnly(ThingsModConfig.FeatureMobileModeEnabled) &&
               ThingsModConfig.SyncedEntries.All(entry => entry.Key != ThingsModConfig.FeatureMobileModeEnabled),
            $"Expected Protocol=3 with {ThingsModConfig.SyncedEntries.Count} synced values (excluding LocalOnly), got v{final.Version} len={final.Values.Length}.");
        string hostRooms = Rooms();
        ThingsModConfig.SetValue(ThingsModConfig.BossOnlyModBosses, false);
        Assert(ThingsModConfig.GetBool(ThingsModConfig.BossOnlyModBosses), "Host changed gameplay after start.");
        int sentBeforeLockedMobileToggle = hostWire.Sent.Count;
        Assert(ThingsModConfig.CanEdit(ThingsModConfig.FeatureMobileModeEnabled),
            "Locked host must still be able to edit LocalOnly FeatureMobileModeEnabled.");
        ThingsModConfig.SetValue(ThingsModConfig.FeatureMobileModeEnabled, false);
        Assert(!ThingsModConfig.IsMobileModeEnabled && hostWire.Sent.Count == sentBeforeLockedMobileToggle,
            "Locked host toggling LocalOnly FeatureMobileModeEnabled must not broadcast or alter snapshot.");
        ThingsModConfig.SetValue(ThingsModConfig.FeatureCustomBgmEnabled, true);
        var music = (ThingsConfigSnapshotMessage)hostWire.Sent.Last();
        Assert(music.Revision > final.Revision, "Host music change was not published.");
        lobby.CleanUp(false);
        Assert(MultiplayerConfig.IsActive, "Lobby-to-run transition cleared host configuration.");
        MultiplayerConfig.Clear();

        Reset();
        ThingsModConfig.SetValue(ThingsModConfig.BossOriginFogmogEnabled, false);
        ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleWeightPercent, 0);
        ThingsModConfig.Save();
        string localFile = File.ReadAllText(ThingsModConfig.ConfigPath);
        var local = ThingsModConfig.Entries.ToDictionary(entry => entry.Key, entry => ThingsModConfig.GetValue(entry.Key));
        var (client, clientWire) = ConfigNetworkFake.Peer();
        AttachJoin(client);
        Assert(MultiplayerConfig.IsActive && !MultiplayerConfig.HasSnapshot, "Client was not attached before joining.");
        clientWire.Deliver(RoundTrip(preview), sender: 999);
        Assert(!MultiplayerConfig.HasSnapshot, "A non-host changed client configuration.");
        clientWire.Deliver(RoundTrip(preview));
        Assert(!ThingsModConfig.GetBool(ThingsModConfig.FeatureCustomBgmEnabled), "Lobby snapshot not applied.");
        clientWire.Deliver(RoundTrip(final));
        Assert(MultiplayerConfig.PrepareRun(client), "Client did not accept the final host snapshot.");
        Assert(hostRooms == Rooms(), "Host and client generated different bosses, elites, events or RNG states.");
        Assert(ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleStatPercent) == 150 &&
               ThingsModConfig.HasAnyMonsterStatOverride &&
               !ThingsModConfig.IsEnabled(ThingsModConfig.EncounterLanternFishWeakEnabled) &&
               ThingsModConfig.GetInt(ThingsModConfig.EventCuttingItCloseWeightPercent) == 600,
            "Client did not apply v4 stat scaling, Depths encounter, or event weight snapshot values.");
        ThingsModConfig.SetValue(ThingsModConfig.BossOnlyModBosses, false);
        ThingsModConfig.SetValue(ThingsModConfig.FeatureGuaranteedDepthsEnabled, false);
        ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleStatPercent, 100);
        ThingsModConfig.SetValue(ThingsModConfig.FeatureCustomBgmEnabled, true);
        Assert(ThingsModConfig.GetBool(ThingsModConfig.BossOnlyModBosses) &&
               ThingsModConfig.GuaranteedDepthsEnabled &&
               ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleStatPercent) == 150 &&
               !ThingsModConfig.GetBool(ThingsModConfig.FeatureCustomBgmEnabled), "Client overrode host settings.");
        Assert(ThingsModConfig.CanEdit(ThingsModConfig.FeatureMobileModeEnabled),
            "MP client must be able to edit LocalOnly FeatureMobileModeEnabled.");
        ThingsModConfig.SetValue(ThingsModConfig.FeatureMobileModeEnabled, true);
        Assert(ThingsModConfig.IsMobileModeEnabled &&
               ThingsModConfig.GetBool(ThingsModConfig.FeatureMobileModeEnabled) &&
               Equals(ThingsModConfig.GetValue(ThingsModConfig.FeatureMobileModeEnabled), true),
            "MP client local write to FeatureMobileModeEnabled did not take effect.");
        ThingsModConfig.SetValue(ThingsModConfig.FeatureMobileModeEnabled, false);
        ThingsModConfig.Save();
        ThingsModConfig.Load();
        Assert(File.ReadAllText(ThingsModConfig.ConfigPath) == localFile && hostRooms == Rooms(),
            "Session settings replaced local preferences or local reload replaced host settings.");
        clientWire.Deliver(RoundTrip(music));
        Assert(ThingsModConfig.GetBool(ThingsModConfig.FeatureCustomBgmEnabled), "Host music did not update client.");
        clientWire.Deliver(RoundTrip(final));
        Assert(ThingsModConfig.GetBool(ThingsModConfig.FeatureCustomBgmEnabled), "Stale packet rolled back settings.");
        MultiplayerConfig.Clear();
        Assert(ThingsModConfig.Entries.All(entry => Equals(local[entry.Key], ThingsModConfig.GetValue(entry.Key))),
            "Leaving did not restore every local setting.");

        // Rejoin/load receives the same frozen host snapshot before restoring a run.
        var (rejoin, rejoinWire) = ConfigNetworkFake.Peer();
        AttachJoin(rejoin);
        rejoinWire.Deliver(RoundTrip(music));
        Assert(MultiplayerConfig.PrepareRun(rejoin) && Rooms() == hostRooms, "Rejoin did not restore the active host configuration.");
        var illegal = music with { Revision = music.Revision + 1, Values = (int[])music.Values.Clone() };
        int guaranteedIndex = ThingsModConfig.SyncedEntries.ToList()
            .FindIndex(entry => entry.Key == ThingsModConfig.FeatureGuaranteedDepthsEnabled);
        illegal.Values[guaranteedIndex] = 0;
        rejoinWire.Deliver(RoundTrip(illegal));
        Assert(rejoinWire.DisconnectReason == NetError.ModMismatch && !MultiplayerConfig.IsActive,
            "A gameplay change after start was accepted.");
        var (missing, missingWire) = ConfigNetworkFake.Peer();
        AttachJoin(missing);
        Assert(!MultiplayerConfig.PrepareRun(missing) && missingWire.DisconnectReason == NetError.ModMismatch,
            "Missing host configuration silently fell back to local settings.");
        var (invalid, invalidWire) = ConfigNetworkFake.Peer();
        AttachJoin(invalid);
        invalidWire.Deliver(music with { Version = 999 });
        Assert(invalidWire.DisconnectReason == NetError.ModMismatch, "Incompatible protocol was accepted.");
        Assert(!(music with { SchemaHash = 0 }).IsValid(), "Incompatible schema was accepted.");
        Assert(!(music with { Values = [] }).IsValid(), "Truncated snapshot was accepted.");
        int statIndex = ThingsModConfig.SyncedEntries.ToList()
            .FindIndex(entry => entry.Key == ThingsModConfig.BossScaleBeetleStatPercent);
        int[] outOfRangeStatLow = (int[])music.Values.Clone();
        outOfRangeStatLow[statIndex] = 40;
        Assert(!(music with { Values = outOfRangeStatLow }).IsValid(), "Sub-50 stat percent snapshot was accepted.");
        int[] outOfRangeStatHigh = (int[])music.Values.Clone();
        outOfRangeStatHigh[statIndex] = 350;
        Assert(!(music with { Values = outOfRangeStatHigh }).IsValid(), "Above-300 stat percent snapshot was accepted.");
        MultiplayerConfig.Clear();
        var (loadedHost, loadedHostWire) = ConfigNetworkFake.HostWithTransport();
        // Simulate vanilla LoadRunLobby/StartRunLobby subscribing before MultiplayerConfig and synchronously
        // disconnecting a late peer with RunInProgress inside the ClientConnected multicast chain.
        const ulong rejectedPeerId = 76561198113179780UL;
        const ulong acceptedPeerId = 76561198131494905UL;
        loadedHost.ClientConnected += peerId =>
        {
            if (peerId == rejectedPeerId)
                loadedHost.DisconnectClient(peerId, NetError.RunInProgress);
        };
        MultiplayerConfig.Bind(loadedHost);
        MultiplayerConfig.Bind(loadedHost, lockForLoadedRun: true);
        Assert(MultiplayerConfig.IsLocked, "A reused host service did not lock when resuming a saved run.");
        int sentBeforeRejected = loadedHostWire.SentTargets.Count;
        loadedHostWire.RaiseClientConnected(rejectedPeerId);
        Assert(loadedHostWire.SentTargets.Count == sentBeforeRejected,
            "Host attempted to sync config to a peer already disconnected synchronously inside ClientConnected.");
        loadedHostWire.RaiseClientConnected(acceptedPeerId);
        Assert(loadedHostWire.SentTargets.Skip(sentBeforeRejected).Any(entry =>
                entry.PeerId == acceptedPeerId && entry.Message is ThingsConfigSnapshotMessage),
            "Host failed to sync config snapshot to a still-connected joining peer.");
        MultiplayerConfig.Clear();
        Reset();
        ThingsModConfig.Save();
        GD.Print("Multiplayer config: PASS (authority, packet codec, deterministic rooms, locking, music, rejoin, rejected-peer guard, cleanup, local-file isolation)");
    }

    private static void AttachJoin(INetClientGameService service)
    {
        if (typeof(JoinFlow).GetConstructor([typeof(INetClientGameService)]) is { } constructor)
            constructor.Invoke([service]);
        else
            MultiplayerConfig.Bind(service);
    }

    private static ThingsConfigSnapshotMessage RoundTrip(ThingsConfigSnapshotMessage message)
    {
        var bus = new NetMessageBus(new PacketReader(), new PacketWriter());
        byte[] bytes = bus.SerializeMessage(1, message, out int length)[..length];
        Assert(bus.TryDeserializeMessage(bytes, out var decoded, out var sender) && sender == 1,
            "Native message bus could not round-trip configuration.");
        return (ThingsConfigSnapshotMessage)decoded!;
    }

    public static string Rooms()
    {
        var parts = new List<string>();
        var actRng = new Rng(319);
        parts.AddRange(ActModel.GetRandomList(actRng, UnlockState.all, isMultiplayer: true).Select(act => act.Id.ToString()));
        parts.Add(actRng.NextInt().ToString());
        foreach (ActModel model in new ActModel[] { ModelDb.Act<Overgrowth>(), ModelDb.Act<Underdocks>(), ModelDb.Act<Hive>() })
        {
            ActModel act = model.ToMutable();
            var rng = new Rng(319);
            act.GenerateRooms(rng, UnlockState.all, isMultiplayer: true);
            act.ApplyDiscoveryOrderModifications(UnlockState.all);
            parts.Add(act.BossEncounter.Id.ToString());
            parts.AddRange(act.AllEvents.Select(entry => entry.Id.ToString()));
            for (int i = 0; i < 15; i++)
            {
                parts.Add(act.PullNextEncounter(RoomType.Elite).Id.ToString());
                act.MarkRoomVisited(RoomType.Elite);
            }
            parts.Add(rng.NextInt().ToString());
        }
        parts.AddRange(ModelDb.CardPool<IroncladCardPool>()
            .GetUnlockedCards(UnlockState.all, CardMultiplayerConstraint.MultiplayerOnly)
            .Select(card => card.Id.ToString()));
        return string.Join("|", parts);
    }

    private static void Reset() => ThingsModConfig.SetValues(ThingsModConfig.Entries.ToDictionary(entry => entry.Key, entry => (object?)entry.Default));
    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Multiplayer config probe: " + message);
    }
}
