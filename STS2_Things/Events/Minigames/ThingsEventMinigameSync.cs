using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Platform;

namespace STS2_Things.Events.Minigames;

/// <summary>
/// Reliable multiplayer message synchronizing the local player's Underdocks Bilge Grate
/// minesweeper outcome to remote peers so damage, rewards, and event completion stay in lockstep.
/// Compatible with both v111.1 and v113.1 via native OneOffSynchronizer.
/// </summary>
public struct ThingsBilgeSweepResultMessage : INetMessage, IRunLocationTargetedMessage
{
    public RunLocation Location { get; set; }
    public bool HitMine;
    public int GoldAmount;
    public int PotionCount;
    public int CardCount;
    public int CommonRelicCount;
    public int ProbesUsed;
    public bool CashedOut;

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.Write(Location);
        writer.WriteBool(HitMine);
        writer.WriteInt(GoldAmount);
        writer.WriteInt(PotionCount);
        writer.WriteInt(CardCount);
        writer.WriteInt(CommonRelicCount);
        writer.WriteInt(ProbesUsed);
        writer.WriteBool(CashedOut);
    }

    public void Deserialize(PacketReader reader)
    {
        Location = reader.Read<RunLocation>();
        HitMine = reader.ReadBool();
        GoldAmount = reader.ReadInt();
        PotionCount = reader.ReadInt();
        CardCount = reader.ReadInt();
        CommonRelicCount = reader.ReadInt();
        ProbesUsed = reader.ReadInt();
        CashedOut = reader.ReadBool();
    }

    public ThingsBilgeSweepOutcome ToSanitizedOutcome() => new(
        HitMine,
        Math.Clamp(GoldAmount, 0, 200),
        Math.Clamp(PotionCount, 0, 2),
        Math.Clamp(CardCount, 0, 2),
        Math.Clamp(CommonRelicCount, 0, 1),
        Math.Clamp(ProbesUsed, 0, 12),
        CashedOut);
}

/// <summary>
/// Reliable multiplayer message synchronizing the local player's Overgrowth Rune Loom
/// traced path outcome (including clean cancellation back to initial options) to remote peers.
/// </summary>
public struct ThingsRuneLoomResultMessage : INetMessage, IRunLocationTargetedMessage
{
    public RunLocation Location { get; set; }
    public bool Cancelled;
    public int DeckCardIndex;
    public bool UpgradeCard;
    public byte EnchantmentKind;
    public int EnchantmentAmount;
    public int HealAmount;
    public int GoldGain;
    public int MaxHpGain;
    public int DamageAmount;
    public int GoldLoss;
    public int MaxHpLoss;
    public int CurseCount;

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.Write(Location);
        writer.WriteBool(Cancelled);
        writer.WriteInt(DeckCardIndex);
        writer.WriteBool(UpgradeCard);
        writer.WriteByte(EnchantmentKind);
        writer.WriteInt(EnchantmentAmount);
        writer.WriteInt(HealAmount);
        writer.WriteInt(GoldGain);
        writer.WriteInt(MaxHpGain);
        writer.WriteInt(DamageAmount);
        writer.WriteInt(GoldLoss);
        writer.WriteInt(MaxHpLoss);
        writer.WriteInt(CurseCount);
    }

    public void Deserialize(PacketReader reader)
    {
        Location = reader.Read<RunLocation>();
        Cancelled = reader.ReadBool();
        DeckCardIndex = reader.ReadInt();
        UpgradeCard = reader.ReadBool();
        EnchantmentKind = reader.ReadByte();
        EnchantmentAmount = reader.ReadInt();
        HealAmount = reader.ReadInt();
        GoldGain = reader.ReadInt();
        MaxHpGain = reader.ReadInt();
        DamageAmount = reader.ReadInt();
        GoldLoss = reader.ReadInt();
        MaxHpLoss = reader.ReadInt();
        CurseCount = reader.ReadInt();
    }

    public ThingsRuneLoomOutcome ToSanitizedOutcome()
    {
        RuneLoomEnchantmentKind kind = Enum.IsDefined(typeof(RuneLoomEnchantmentKind), EnchantmentKind)
            ? (RuneLoomEnchantmentKind)EnchantmentKind
            : RuneLoomEnchantmentKind.None;

        return new ThingsRuneLoomOutcome(
            Cancelled,
            DeckCardIndex,
            UpgradeCard,
            kind,
            Math.Clamp(EnchantmentAmount, 0, 10),
            Math.Clamp(HealAmount, 0, 40),
            Math.Clamp(GoldGain, 0, 120),
            Math.Clamp(MaxHpGain, 0, 12),
            Math.Clamp(DamageAmount, 0, 40),
            Math.Clamp(GoldLoss, 0, 120),
            Math.Clamp(MaxHpLoss, 0, 16),
            Math.Clamp(CurseCount, 0, 2));
    }
}

/// <summary>
/// Reliable multiplayer message synchronizing the local player's Underdocks Sewer Clam Claw Machine
/// outcome to remote peers so loot rewards and event completion stay in lockstep.
/// </summary>
public struct ThingsClamClawResultMessage : INetMessage, IRunLocationTargetedMessage
{
    public RunLocation Location { get; set; }
    public int GoldAmount;
    public int PotionCount;
    public int CardCount;
    public int CommonRelicCount;
    public int RareRelicCount;
    public int GrabsUsed;
    public int SlippedCount;

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.Write(Location);
        writer.WriteInt(GoldAmount);
        writer.WriteInt(PotionCount);
        writer.WriteInt(CardCount);
        writer.WriteInt(CommonRelicCount);
        writer.WriteInt(RareRelicCount);
        writer.WriteInt(GrabsUsed);
        writer.WriteInt(SlippedCount);
    }

    public void Deserialize(PacketReader reader)
    {
        Location = reader.Read<RunLocation>();
        GoldAmount = reader.ReadInt();
        PotionCount = reader.ReadInt();
        CardCount = reader.ReadInt();
        CommonRelicCount = reader.ReadInt();
        RareRelicCount = reader.ReadInt();
        GrabsUsed = reader.ReadInt();
        SlippedCount = reader.ReadInt();
    }

    public ThingsClamClawOutcome ToSanitizedOutcome() => new(
        Math.Clamp(GoldAmount, 0, 300),
        Math.Clamp(PotionCount, 0, 6),
        Math.Clamp(CardCount, 0, 6),
        Math.Clamp(CommonRelicCount, 0, 1),
        Math.Clamp(RareRelicCount, 0, 1),
        Math.Clamp(GrabsUsed, 0, 6),
        Math.Clamp(SlippedCount, 0, 6));
}

/// <summary>
/// Reliable multiplayer message synchronizing the local player's Overgrowth Briar Plinko
/// outcome to remote peers so heals, upgrades, max HP, rewards, and completion stay in lockstep.
/// </summary>
public struct ThingsForestPlinkoResultMessage : INetMessage, IRunLocationTargetedMessage
{
    public RunLocation Location { get; set; }
    public int GoldAmount;
    public int HealAmount;
    public int MaxHpGain;
    public int PotionCount;
    public int CardCount;
    public int CommonRelicCount;
    public int RareRelicCount;
    public int UpgradeCount;
    public int DropsUsed;

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.Write(Location);
        writer.WriteInt(GoldAmount);
        writer.WriteInt(HealAmount);
        writer.WriteInt(MaxHpGain);
        writer.WriteInt(PotionCount);
        writer.WriteInt(CardCount);
        writer.WriteInt(CommonRelicCount);
        writer.WriteInt(RareRelicCount);
        writer.WriteInt(UpgradeCount);
        writer.WriteInt(DropsUsed);
    }

    public void Deserialize(PacketReader reader)
    {
        Location = reader.Read<RunLocation>();
        GoldAmount = reader.ReadInt();
        HealAmount = reader.ReadInt();
        MaxHpGain = reader.ReadInt();
        PotionCount = reader.ReadInt();
        CardCount = reader.ReadInt();
        CommonRelicCount = reader.ReadInt();
        RareRelicCount = reader.ReadInt();
        UpgradeCount = reader.ReadInt();
        DropsUsed = reader.ReadInt();
    }

    public ThingsForestPlinkoOutcome ToSanitizedOutcome() => new(
        Math.Clamp(GoldAmount, 0, 200),
        Math.Clamp(HealAmount, 0, 20),
        Math.Clamp(MaxHpGain, 0, 12),
        Math.Clamp(PotionCount, 0, 3),
        Math.Clamp(CardCount, 0, 3),
        Math.Clamp(CommonRelicCount, 0, 1),
        Math.Clamp(RareRelicCount, 0, 1),
        Math.Clamp(UpgradeCount, 0, 1),
        Math.Clamp(DropsUsed, 0, 3));
}

/// <summary>
/// Unreliable 20Hz cursor/hand sync during Depths Bronze Tripod Scramble so teammates see each
/// other's open hands hovering over the cauldron in real time.
/// </summary>
public struct ThingsCauldronHandMessage : INetMessage, IRunLocationTargetedMessage
{
    public RunLocation Location { get; set; }
    public float HandX;
    public float HandY;
    public bool IsClenched;

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Unreliable;
    public LogLevel LogLevel => LogLevel.VeryDebug;
    public bool ShouldBuffer => false;

    public void Serialize(PacketWriter writer)
    {
        writer.Write(Location);
        writer.WriteFloat(HandX);
        writer.WriteFloat(HandY);
        writer.WriteBool(IsClenched);
    }

    public void Deserialize(PacketReader reader)
    {
        Location = reader.Read<RunLocation>();
        HandX = reader.ReadFloat();
        HandY = reader.ReadFloat();
        IsClenched = reader.ReadBool();
    }
}

/// <summary>
/// Client-to-Host reliable grab request during Depths Bronze Tripod Scramble.
/// Not broadcast by the host (non-host peers ignore it; host broadcasts the authoritative ack).
/// </summary>
public struct ThingsCauldronGrabRequestMessage : INetMessage, IRunLocationTargetedMessage
{
    public RunLocation Location { get; set; }
    public float GrabX;
    public float GrabY;

    public bool ShouldBroadcast => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.Write(Location);
        writer.WriteFloat(GrabX);
        writer.WriteFloat(GrabY);
    }

    public void Deserialize(PacketReader reader)
    {
        Location = reader.Read<RunLocation>();
        GrabX = reader.ReadFloat();
        GrabY = reader.ReadFloat();
    }
}

/// <summary>
/// Host-authoritative reliable grab acknowledgement broadcasting which exact item indices (0..255)
/// a player claimed. Uses an explicit byte array loop (no 64-item bitmask ceiling and no 3-bit WriteList).
/// </summary>
public struct ThingsCauldronGrabAckMessage : INetMessage, IRunLocationTargetedMessage
{
    public const int MaxClaimedIndicesPerGrab = 64;

    public RunLocation Location { get; set; }
    public ulong GrabberNetId;
    public float GrabX;
    public float GrabY;
    public byte[]? ClaimedIndices;
    public int GrabsRemaining;

    /// <summary>
    /// Compatibility 64-bit bitmask projection over <see cref="ClaimedIndices"/> for indices 0..63.
    /// </summary>
    public ulong ClaimedBitmask
    {
        readonly get
        {
            ulong mask = 0UL;
            if (ClaimedIndices != null)
            {
                for (int i = 0; i < ClaimedIndices.Length; i++)
                {
                    byte idx = ClaimedIndices[i];
                    if (idx < 64)
                        mask |= 1UL << idx;
                }
            }
            return mask;
        }
        set
        {
            if (value == 0UL)
            {
                ClaimedIndices = [];
                return;
            }
            var list = new List<byte>(8);
            for (int bit = 0; bit < 64; bit++)
            {
                if ((value & (1UL << bit)) != 0UL)
                    list.Add((byte)bit);
            }
            ClaimedIndices = list.ToArray();
        }
    }

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.Write(Location);
        writer.WriteULong(GrabberNetId);
        writer.WriteFloat(GrabX);
        writer.WriteFloat(GrabY);
        int count = Math.Clamp(ClaimedIndices?.Length ?? 0, 0, MaxClaimedIndicesPerGrab);
        writer.WriteByte((byte)count);
        for (int i = 0; i < count; i++)
            writer.WriteByte(ClaimedIndices![i]);
        writer.WriteInt(GrabsRemaining);
    }

    public void Deserialize(PacketReader reader)
    {
        Location = reader.Read<RunLocation>();
        GrabberNetId = reader.ReadULong();
        GrabX = reader.ReadFloat();
        GrabY = reader.ReadFloat();
        int count = Math.Clamp((int)reader.ReadByte(), 0, MaxClaimedIndicesPerGrab);
        var indices = new byte[count];
        for (int i = 0; i < count; i++)
            indices[i] = reader.ReadByte();
        ClaimedIndices = indices;
        GrabsRemaining = reader.ReadInt();
    }
}

/// <summary>
/// Host-authoritative reliable final outcome table for every player in the Bronze Tripod Scramble
/// so all peers award identical rewards and pass room-exit checksums cleanly.
/// Bit-packed at 14 bytes/player (32 players ≈ 456 bytes, comfortably below PacketWriter's 1024-byte default).
/// </summary>
public struct ThingsCauldronFinalOutcomeMessage : INetMessage, IRunLocationTargetedMessage
{
    public RunLocation Location { get; set; }
    public int PlayerCount;
    public ulong[] NetIds;
    public int[] GoldAmounts;
    public int[] MaxHpGains;
    public int[] UpgradeCounts;
    public int[] PotionCounts;
    public int[] CardCounts;
    public int[] CommonRelicCounts;
    public int[] UncommonRelicCounts;
    public int[] RareRelicCounts;
    public int[] ItemsGrabbedCounts;

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.Write(Location);
        int count = Math.Clamp(PlayerCount, 0, MultiplayerCompat.MaxProtocolPlayers);
        if (NetIds == null || GoldAmounts == null || MaxHpGains == null || UpgradeCounts == null ||
            PotionCounts == null || CardCounts == null || CommonRelicCounts == null ||
            UncommonRelicCounts == null || RareRelicCounts == null || ItemsGrabbedCounts == null)
        {
            count = 0;
        }
        else
        {
            count = Math.Min(count, NetIds.Length);
        }

        writer.WriteByte((byte)count);
        for (int i = 0; i < count; i++)
        {
            writer.WriteULong(NetIds![i]);
            writer.WriteInt(Math.Clamp(GoldAmounts![i], 0, 2000), 11);
            writer.WriteInt(Math.Clamp(MaxHpGains![i], 0, 31), 5);
            writer.WriteInt(Math.Clamp(UpgradeCounts![i], 0, 15), 4);
            writer.WriteInt(Math.Clamp(PotionCounts![i], 0, 15), 4);
            writer.WriteInt(Math.Clamp(CardCounts![i], 0, 15), 4);
            writer.WriteInt(Math.Clamp(CommonRelicCounts![i], 0, 15), 4);
            writer.WriteInt(Math.Clamp(UncommonRelicCounts![i], 0, 15), 4);
            writer.WriteInt(Math.Clamp(RareRelicCounts![i], 0, 15), 4);
            writer.WriteInt(Math.Clamp(ItemsGrabbedCounts![i], 0, 255), 8);
        }
    }

    public void Deserialize(PacketReader reader)
    {
        Location = reader.Read<RunLocation>();
        int count = Math.Clamp((int)reader.ReadByte(), 0, MultiplayerCompat.MaxProtocolPlayers);
        PlayerCount = count;
        NetIds = new ulong[count];
        GoldAmounts = new int[count];
        MaxHpGains = new int[count];
        UpgradeCounts = new int[count];
        PotionCounts = new int[count];
        CardCounts = new int[count];
        CommonRelicCounts = new int[count];
        UncommonRelicCounts = new int[count];
        RareRelicCounts = new int[count];
        ItemsGrabbedCounts = new int[count];
        for (int i = 0; i < count; i++)
        {
            NetIds[i] = reader.ReadULong();
            GoldAmounts[i] = reader.ReadInt(11);
            MaxHpGains[i] = reader.ReadInt(5);
            UpgradeCounts[i] = reader.ReadInt(4);
            PotionCounts[i] = reader.ReadInt(4);
            CardCounts[i] = reader.ReadInt(4);
            CommonRelicCounts[i] = reader.ReadInt(4);
            UncommonRelicCounts[i] = reader.ReadInt(4);
            RareRelicCounts[i] = reader.ReadInt(4);
            ItemsGrabbedCounts[i] = reader.ReadInt(8);
        }
    }

    public List<ThingsBronzeCauldronPlayerOutcome> ToSanitizedOutcomes()
    {
        int count = NetIds == null ? 0 : Math.Clamp(PlayerCount, 0, NetIds.Length);
        var list = new List<ThingsBronzeCauldronPlayerOutcome>(count);
        for (int i = 0; i < count; i++)
        {
            list.Add(ThingsEventMinigameSync.SanitizeCauldronOutcome(new ThingsBronzeCauldronPlayerOutcome(
                NetIds![i],
                GoldAmounts[i],
                MaxHpGains[i],
                UpgradeCounts[i],
                PotionCounts[i],
                CardCounts[i],
                CommonRelicCounts[i],
                UncommonRelicCounts[i],
                RareRelicCounts[i],
                ItemsGrabbedCounts[i])));
        }
        return list;
    }

    public static ThingsCauldronFinalOutcomeMessage FromOutcomes(
        RunLocation location,
        IReadOnlyList<ThingsBronzeCauldronPlayerOutcome> outcomes)
    {
        int n = Math.Min(outcomes.Count, MultiplayerCompat.MaxProtocolPlayers);
        var msg = new ThingsCauldronFinalOutcomeMessage
        {
            Location = location,
            PlayerCount = n,
            NetIds = new ulong[n],
            GoldAmounts = new int[n],
            MaxHpGains = new int[n],
            UpgradeCounts = new int[n],
            PotionCounts = new int[n],
            CardCounts = new int[n],
            CommonRelicCounts = new int[n],
            UncommonRelicCounts = new int[n],
            RareRelicCounts = new int[n],
            ItemsGrabbedCounts = new int[n],
        };
        for (int i = 0; i < n; i++)
        {
            ThingsBronzeCauldronPlayerOutcome o = ThingsEventMinigameSync.SanitizeCauldronOutcome(outcomes[i]);
            msg.NetIds[i] = o.PlayerNetId;
            msg.GoldAmounts[i] = o.GoldAmount;
            msg.MaxHpGains[i] = o.MaxHpGain;
            msg.UpgradeCounts[i] = o.UpgradeCount;
            msg.PotionCounts[i] = o.PotionCount;
            msg.CardCounts[i] = o.CardCount;
            msg.CommonRelicCounts[i] = o.CommonRelicCount;
            msg.UncommonRelicCounts[i] = o.UncommonRelicCount;
            msg.RareRelicCounts[i] = o.RareRelicCount;
            msg.ItemsGrabbedCounts[i] = o.ItemsGrabbed;
        }
        return msg;
    }
}

public static class ThingsEventMinigameSync
{
    /// <summary>
    /// Unified Bronze Tripod Scramble outcome sanitizer applied on BOTH host finalization
    /// and client packet decode so every peer awards bit-for-bit identical outcomes.
    /// </summary>
    public static ThingsBronzeCauldronPlayerOutcome SanitizeCauldronOutcome(ThingsBronzeCauldronPlayerOutcome outcome) => new(
        outcome.PlayerNetId,
        Math.Clamp(outcome.GoldAmount, 0, 1500),
        Math.Clamp(outcome.MaxHpGain, 0, 24),
        Math.Clamp(outcome.UpgradeCount, 0, 8),
        Math.Clamp(outcome.PotionCount, 0, 8),
        Math.Clamp(outcome.CardCount, 0, 8),
        Math.Clamp(outcome.CommonRelicCount, 0, 8),
        Math.Clamp(outcome.UncommonRelicCount, 0, 6),
        Math.Clamp(outcome.RareRelicCount, 0, 8),
        Math.Clamp(outcome.ItemsGrabbed, 0, 128));

    private static volatile bool _isRunCleaningUp;

    internal static bool IsRunActive =>
        !_isRunCleaningUp && RunManager.Instance is { IsInProgress: true, IsCleaningUp: false };

    internal static void BeginRunCleanUp() => _isRunCleaningUp = true;

    internal static void EndRunCleanUp() => _isRunCleaningUp = false;

    private static readonly AccessTools.FieldRef<RewardsSetSynchronizer, IPlayerCollection?>? RewardsSyncPlayersRef =
        AccessTools.Field(typeof(RewardsSetSynchronizer), "_playerCollection") is { } playersField &&
        playersField.FieldType == typeof(IPlayerCollection)
            ? AccessTools.FieldRefAccess<RewardsSetSynchronizer, IPlayerCollection?>("_playerCollection")
            : null;

    private static readonly FieldInfo? RewardsSyncStatesField =
        AccessTools.Field(typeof(RewardsSetSynchronizer), "_rewardStates");

    /// <summary>
    /// Verifies that <paramref name="player"/> still belongs to the active run's
    /// <see cref="RewardsSetSynchronizer"/> with a valid non-negative slot index so calling
    /// <see cref="RewardsCmd.OfferCustom"/> after an async minigame or selection screen cannot
    /// crash with <see cref="ArgumentOutOfRangeException"/>.
    /// </summary>
    public static bool CanOfferRewardsSafely(Player? player)
    {
        if (player is null || !IsRunActive)
            return false;

        RunManager? runManager = RunManager.Instance;
        RewardsSetSynchronizer? rewardsSync = runManager?.RewardsSetSynchronizer;
        if (runManager is null || rewardsSync is null)
            return false;

        IPlayerCollection? playerCollection = RewardsSyncPlayersRef is not null
            ? RewardsSyncPlayersRef(rewardsSync)
            : runManager.DebugOnlyGetState();
        if (playerCollection is null)
            return false;

        int slotIndex = playerCollection.GetPlayerSlotIndex(player);
        if (slotIndex < 0)
            return false;

        if (RewardsSyncStatesField?.GetValue(rewardsSync) is ICollection rewardStates &&
            slotIndex >= rewardStates.Count)
        {
            return false;
        }

        if (runManager.DebugOnlyGetState() is { } activeState &&
            !ReferenceEquals(activeState, playerCollection) &&
            activeState.GetPlayerSlotIndex(player) < 0)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Safely invokes <see cref="RewardsCmd.OfferCustom"/> only when <paramref name="player"/>
    /// is still registered in the active <see cref="RewardsSetSynchronizer"/>.
    /// Returns <see langword="false"/> without throwing if the run ended, restarted, or detached the player.
    /// </summary>
    public static async Task<bool> TryOfferCustomRewardsAsync(Player? player, List<Reward>? rewards)
    {
        if (player is null || rewards is null || rewards.Count == 0)
            return false;

        if (!CanOfferRewardsSafely(player))
        {
            Log.Warn(
                $"STS2_Things: Skipped RewardsCmd.OfferCustom for stale/detached player {player.NetId} " +
                $"(isRunActive={IsRunActive}, rewardCount={rewards.Count}).");
            return false;
        }

        await RewardsCmd.OfferCustom(player, rewards);
        return true;
    }

    private sealed class State(
        RunLocationTargetedMessageBuffer buffer,
        INetGameService gameService,
        IPlayerCollection playerCollection,
        ulong localPlayerId)
    {
        public readonly RunLocationTargetedMessageBuffer Buffer = buffer;
        public readonly INetGameService GameService = gameService;
        public readonly IPlayerCollection PlayerCollection = playerCollection;
        public readonly ulong LocalPlayerId = localPlayerId;
        public readonly List<(ulong OwnerNetId, Action Cancel)> RemoteOutcomeWaiters = [];
        public readonly HashSet<ulong> DisconnectedPeers = [];
        public RunLobby? SubscribedRunLobby;
        public bool LocalDisconnected;
        public BronzeCauldronMinigame? ActiveCauldron;
        public List<ThingsBronzeCauldronPlayerOutcome>? BufferedCauldronFinal;
        public RunLocation BufferedCauldronFinalLocation;
        private bool _loggedNonHostCauldronAck;
        private bool _loggedNonHostCauldronFinal;

        private bool IsFromSessionHost(ulong senderId) =>
            GameService is INetClientGameService client &&
            client.NetClient is { } netClient &&
            netClient.HostNetId == senderId;

        public void EnsureRunLobbySubscribed()
        {
            RunLobby? lobby = RunManager.Instance?.RunLobby;
            if (lobby == null || ReferenceEquals(SubscribedRunLobby, lobby))
                return;
            if (SubscribedRunLobby != null)
            {
                SubscribedRunLobby.RemotePlayerDisconnected -= HandlePeerDisconnected;
                SubscribedRunLobby.PlayerRejoined -= HandlePlayerRejoined;
            }
            SubscribedRunLobby = lobby;
            lobby.RemotePlayerDisconnected += HandlePeerDisconnected;
            lobby.PlayerRejoined += HandlePlayerRejoined;

            var connectedIds = new HashSet<ulong>(lobby.Players.Count);
            foreach (RunLobbyPlayer connected in lobby.Players)
            {
                connectedIds.Add(connected.id);
                DisconnectedPeers.Remove(connected.id);
            }

            foreach (Player player in PlayerCollection.Players)
            {
                ulong peerId = player.NetId;
                if (peerId == LocalPlayerId || connectedIds.Contains(peerId))
                    continue;
                DisconnectedPeers.Add(peerId);
                CancelWaitersForPeer(peerId);
            }
        }

        public void HandleLocalDisconnected(NetErrorInfo _)
        {
            LocalDisconnected = true;
            CancelAllWaiters();
        }

        public void HandleClientConnected(ulong peerId)
        {
            // Earlier ClientConnected subscribers (e.g. LoadRunLobby/StartRunLobby rejecting with RunInProgress)
            // can synchronously disconnect the peer before our handler runs; never erase that disconnect mark.
            if (GameService is INetHostGameService host && !Config.MultiplayerConfig.IsPeerStillConnected(host, peerId))
                return;
            HandlePeerReconnected(peerId);
        }

        public void HandleClientDisconnected(ulong peerId, NetErrorInfo _)
        {
            HandlePeerDisconnected(peerId);
        }

        public void HandlePlayerRejoined(RunLobbyPlayer player)
        {
            HandlePeerReconnected(player.id);
        }

        public void HandlePeerReconnected(ulong peerId)
        {
            DisconnectedPeers.Remove(peerId);
        }

        public void HandlePeerDisconnected(ulong peerId)
        {
            DisconnectedPeers.Add(peerId);
            CancelWaitersForPeer(peerId);
        }

        public void CancelWaitersForPeer(ulong peerId)
        {
            List<Action>? toCancel = null;
            for (int i = RemoteOutcomeWaiters.Count - 1; i >= 0; i--)
            {
                if (RemoteOutcomeWaiters[i].OwnerNetId == peerId)
                {
                    toCancel ??= [];
                    toCancel.Add(RemoteOutcomeWaiters[i].Cancel);
                    RemoteOutcomeWaiters.RemoveAt(i);
                }
            }

            if (toCancel != null)
            {
                foreach (Action cancel in toCancel)
                    cancel();
            }
        }

        public void CancelAllWaiters()
        {
            if (RemoteOutcomeWaiters.Count > 0)
            {
                Action[] toCancel = new Action[RemoteOutcomeWaiters.Count];
                for (int i = 0; i < RemoteOutcomeWaiters.Count; i++)
                    toCancel[i] = RemoteOutcomeWaiters[i].Cancel;
                RemoteOutcomeWaiters.Clear();
                foreach (Action cancel in toCancel)
                    cancel();
            }

            BronzeCauldronMinigame? cauldron = ActiveCauldron;
            ActiveCauldron = null;
            BufferedCauldronFinal = null;
            cauldron?.CancelAllWaiters();
        }

        public void DetachAndCancelAll()
        {
            LocalDisconnected = true;
            GameService.Disconnected -= HandleLocalDisconnected;
            if (GameService is INetHostGameService hostService)
            {
                hostService.ClientConnected -= HandleClientConnected;
                hostService.ClientDisconnected -= HandleClientDisconnected;
            }
            if (SubscribedRunLobby != null)
            {
                SubscribedRunLobby.RemotePlayerDisconnected -= HandlePeerDisconnected;
                SubscribedRunLobby.PlayerRejoined -= HandlePlayerRejoined;
                SubscribedRunLobby = null;
            }
            DisconnectedPeers.Clear();
            CancelAllWaiters();
        }

        public void HandleBilgeSweep(ThingsBilgeSweepResultMessage message, ulong senderId)
        {
            if (senderId == LocalPlayerId)
                return;
            Player? player = PlayerCollection.GetPlayer(senderId);
            if (player == null)
                return;
            EventModel? ev = RunManager.Instance?.EventSynchronizer.GetEventForPlayer(player);
            if (ev is ThingsBilgeMines bilgeMines)
                bilgeMines.ReceiveRemoteOutcome(message.ToSanitizedOutcome());
        }

        public void HandleRuneLoom(ThingsRuneLoomResultMessage message, ulong senderId)
        {
            if (senderId == LocalPlayerId)
                return;
            Player? player = PlayerCollection.GetPlayer(senderId);
            if (player == null)
                return;
            EventModel? ev = RunManager.Instance?.EventSynchronizer.GetEventForPlayer(player);
            if (ev is ThingsMossRuneLoom runeLoom)
                runeLoom.ReceiveRemoteOutcome(message.ToSanitizedOutcome());
        }

        public void HandleClamClaw(ThingsClamClawResultMessage message, ulong senderId)
        {
            if (senderId == LocalPlayerId)
                return;
            Player? player = PlayerCollection.GetPlayer(senderId);
            if (player == null)
                return;
            EventModel? ev = RunManager.Instance?.EventSynchronizer.GetEventForPlayer(player);
            if (ev is ThingsClamClaw clamClaw)
                clamClaw.ReceiveRemoteOutcome(message.ToSanitizedOutcome());
        }

        public void HandleForestPlinko(ThingsForestPlinkoResultMessage message, ulong senderId)
        {
            if (senderId == LocalPlayerId)
                return;
            Player? player = PlayerCollection.GetPlayer(senderId);
            if (player == null)
                return;
            EventModel? ev = RunManager.Instance?.EventSynchronizer.GetEventForPlayer(player);
            if (ev is ThingsForestPlinko forestPlinko)
                forestPlinko.ReceiveRemoteOutcome(message.ToSanitizedOutcome());
        }

        public void HandleCauldronGrabRequest(ThingsCauldronGrabRequestMessage message, ulong senderId)
        {
            if (senderId == LocalPlayerId || ActiveCauldron == null || !ActiveCauldron.IsHostAuthority)
                return;
            ActiveCauldron.ResolveAuthoritativeGrabIndices(senderId, message.GrabX, message.GrabY);
        }

        public void HandleCauldronGrabAck(ThingsCauldronGrabAckMessage message, ulong senderId)
        {
            if (!IsFromSessionHost(senderId))
            {
                if (senderId != LocalPlayerId && !_loggedNonHostCauldronAck)
                {
                    _loggedNonHostCauldronAck = true;
                    Log.Warn($"STS2_Things: Ignored Bronze Cauldron grab ack from non-host peer {senderId}.");
                }
                return;
            }
            if (ActiveCauldron == null || ActiveCauldron.IsHostAuthority)
                return;
            ActiveCauldron.ApplyResolvedGrab(
                message.GrabberNetId,
                message.GrabX,
                message.GrabY,
                message.ClaimedIndices ?? [],
                message.GrabsRemaining);
        }

        public void HandleCauldronFinal(ThingsCauldronFinalOutcomeMessage message, ulong senderId)
        {
            if (!IsFromSessionHost(senderId))
            {
                if (senderId != LocalPlayerId && !_loggedNonHostCauldronFinal)
                {
                    _loggedNonHostCauldronFinal = true;
                    Log.Warn($"STS2_Things: Ignored Bronze Cauldron final outcome from non-host peer {senderId}.");
                }
                return;
            }
            List<ThingsBronzeCauldronPlayerOutcome> outcomes = message.ToSanitizedOutcomes();
            if (ActiveCauldron != null)
            {
                if (!ActiveCauldron.IsHostAuthority)
                    ActiveCauldron.ApplyFinalOutcomes(outcomes);
            }
            else
            {
                BufferedCauldronFinal = outcomes;
                BufferedCauldronFinalLocation = message.Location;
            }
        }
    }

    /// <summary>
    /// Persistent per-<see cref="INetGameService"/> transport binding for unreliable 20Hz
    /// <see cref="ThingsCauldronHandMessage"/> packets. Mirrors vanilla <c>PeerInputSynchronizer</c>:
    /// registered directly on <see cref="INetGameService"/> and unregistered only when
    /// <see cref="INetGameService.Disconnected"/> fires, so in-flight packets arriving during
    /// <see cref="RunManager.CleanUp"/> or reload transitions are silently dropped instead of hitting
    /// <c>NetMessageBus</c> with zero handlers.
    /// </summary>
    private sealed class CauldronHandTransportBinding(INetGameService gameService)
    {
        private readonly INetGameService _gameService = gameService;
        private State? _activeState;
        private bool _registered;

        public void Attach(State state)
        {
            _activeState = state;
            if (!_registered)
            {
                _gameService.RegisterMessageHandler<ThingsCauldronHandMessage>(HandleCauldronHand);
                _gameService.Disconnected += HandleDisconnected;
                _registered = true;
            }
        }

        public void Detach(State state)
        {
            if (ReferenceEquals(_activeState, state))
                _activeState = null;
        }

        private void HandleCauldronHand(ThingsCauldronHandMessage message, ulong senderId)
        {
            if (!IsRunActive)
                return;

            State? state = _activeState;
            if (state == null || state.LocalDisconnected || senderId == state.LocalPlayerId)
                return;

            BronzeCauldronMinigame? cauldron = state.ActiveCauldron;
            if (cauldron == null || message.Location != state.Buffer.CurrentLocation)
                return;

            cauldron.ApplyRemoteHandPosition(senderId, message.HandX, message.HandY, message.IsClenched);
        }

        private void HandleDisconnected(NetErrorInfo _)
        {
            _activeState = null;
            if (_registered)
            {
                _registered = false;
                _gameService.UnregisterMessageHandler<ThingsCauldronHandMessage>(HandleCauldronHand);
                _gameService.Disconnected -= HandleDisconnected;
            }
            CauldronHandBindings.Remove(_gameService);
        }
    }

    private static readonly ConditionalWeakTable<OneOffSynchronizer, State> States = new();
    private static readonly ConditionalWeakTable<INetGameService, CauldronHandTransportBinding> CauldronHandBindings = new();

    internal static void Bind(
        OneOffSynchronizer synchronizer,
        RunLocationTargetedMessageBuffer buffer,
        INetGameService gameService,
        IPlayerCollection playerCollection,
        ulong localPlayerId)
    {
        var state = new State(buffer, gameService, playerCollection, localPlayerId);
        States.Add(synchronizer, state);
        buffer.RegisterMessageHandler<ThingsBilgeSweepResultMessage>(state.HandleBilgeSweep);
        buffer.RegisterMessageHandler<ThingsRuneLoomResultMessage>(state.HandleRuneLoom);
        buffer.RegisterMessageHandler<ThingsClamClawResultMessage>(state.HandleClamClaw);
        buffer.RegisterMessageHandler<ThingsForestPlinkoResultMessage>(state.HandleForestPlinko);
        buffer.RegisterMessageHandler<ThingsCauldronGrabRequestMessage>(state.HandleCauldronGrabRequest);
        buffer.RegisterMessageHandler<ThingsCauldronGrabAckMessage>(state.HandleCauldronGrabAck);
        buffer.RegisterMessageHandler<ThingsCauldronFinalOutcomeMessage>(state.HandleCauldronFinal);
        CauldronHandTransportBinding handBinding = CauldronHandBindings.GetValue(
            gameService,
            static gs => new CauldronHandTransportBinding(gs));
        handBinding.Attach(state);
        gameService.Disconnected += state.HandleLocalDisconnected;
        if (gameService is INetHostGameService hostService)
        {
            hostService.ClientConnected += state.HandleClientConnected;
            hostService.ClientDisconnected += state.HandleClientDisconnected;
        }
        state.EnsureRunLobbySubscribed();
    }

    internal static void Unbind(OneOffSynchronizer synchronizer)
    {
        if (!States.TryGetValue(synchronizer, out State? state))
            return;
        state.Buffer.UnregisterMessageHandler<ThingsBilgeSweepResultMessage>(state.HandleBilgeSweep);
        state.Buffer.UnregisterMessageHandler<ThingsRuneLoomResultMessage>(state.HandleRuneLoom);
        state.Buffer.UnregisterMessageHandler<ThingsClamClawResultMessage>(state.HandleClamClaw);
        state.Buffer.UnregisterMessageHandler<ThingsForestPlinkoResultMessage>(state.HandleForestPlinko);
        state.Buffer.UnregisterMessageHandler<ThingsCauldronGrabRequestMessage>(state.HandleCauldronGrabRequest);
        state.Buffer.UnregisterMessageHandler<ThingsCauldronGrabAckMessage>(state.HandleCauldronGrabAck);
        state.Buffer.UnregisterMessageHandler<ThingsCauldronFinalOutcomeMessage>(state.HandleCauldronFinal);
        // Keep the persistent INetGameService ThingsCauldronHandMessage handler registered until Disconnected
        // so in-flight 20Hz packets during RunManager.CleanUp / reload are dropped silently instead of logging errors.
        if (CauldronHandBindings.TryGetValue(state.GameService, out CauldronHandTransportBinding? handBinding))
            handBinding.Detach(state);
        state.DetachAndCancelAll();
        States.Remove(synchronizer);
    }

    internal static void OnRunCleanUp(RunManager runManager)
    {
        OneOffSynchronizer? sync = runManager.OneOffSynchronizer;
        if (sync != null)
            Unbind(sync);
    }

    internal static void RegisterRemoteWaiter(ulong ownerNetId, Action cancel)
    {
        OneOffSynchronizer? sync = RunManager.Instance?.OneOffSynchronizer;
        if (sync == null || !States.TryGetValue(sync, out State? state))
            return;
        state.EnsureRunLobbySubscribed();
        if (state.LocalDisconnected || state.DisconnectedPeers.Contains(ownerNetId))
        {
            cancel();
            return;
        }
        state.RemoteOutcomeWaiters.Add((ownerNetId, cancel));
    }

    internal static void UnregisterRemoteWaiter(Action cancel)
    {
        OneOffSynchronizer? sync = RunManager.Instance?.OneOffSynchronizer;
        if (sync == null || !States.TryGetValue(sync, out State? state))
            return;
        for (int i = state.RemoteOutcomeWaiters.Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(state.RemoteOutcomeWaiters[i].Cancel, cancel))
                state.RemoteOutcomeWaiters.RemoveAt(i);
        }
    }

    internal static void AttachCauldronSession(BronzeCauldronMinigame session)
    {
        OneOffSynchronizer? sync = RunManager.Instance?.OneOffSynchronizer;
        if (sync == null || !States.TryGetValue(sync, out State? state))
            return;

        state.EnsureRunLobbySubscribed();
        if (state.LocalDisconnected)
        {
            session.CancelAllWaiters();
            return;
        }

        state.ActiveCauldron = session;
        if (session.IsHostAuthority)
        {
            session.HostGrabResolved += (grabberId, gx, gy, claimedIndices, left) =>
            {
                state.GameService.SendMessage(new ThingsCauldronGrabAckMessage
                {
                    Location = state.Buffer.CurrentLocation,
                    GrabberNetId = grabberId,
                    GrabX = gx,
                    GrabY = gy,
                    ClaimedIndices = claimedIndices,
                    GrabsRemaining = left,
                });
            };
            session.HostFinalizedOutcomes += outcomes =>
            {
                state.GameService.SendMessage(
                    ThingsCauldronFinalOutcomeMessage.FromOutcomes(state.Buffer.CurrentLocation, outcomes));
            };
        }
        else if (state.BufferedCauldronFinal != null)
        {
            List<ThingsBronzeCauldronPlayerOutcome> buffered = state.BufferedCauldronFinal;
            RunLocation bufferedLocation = state.BufferedCauldronFinalLocation;
            state.BufferedCauldronFinal = null;
            if (bufferedLocation == state.Buffer.CurrentLocation)
                session.ApplyFinalOutcomes(buffered);
        }
    }

    internal static void DetachCauldronSession(BronzeCauldronMinigame session)
    {
        OneOffSynchronizer? sync = RunManager.Instance?.OneOffSynchronizer;
        if (sync == null || !States.TryGetValue(sync, out State? state))
            return;
        if (ReferenceEquals(state.ActiveCauldron, session))
        {
            state.ActiveCauldron = null;
            state.BufferedCauldronFinal = null;
        }
    }

    internal static void ClearStaleCauldronBuffer()
    {
        OneOffSynchronizer? sync = RunManager.Instance?.OneOffSynchronizer;
        if (sync == null || !States.TryGetValue(sync, out State? state))
            return;
        if (state.ActiveCauldron == null)
            state.BufferedCauldronFinal = null;
    }

    internal static void SendCauldronHandUpdate(float x, float y, bool isClenched)
    {
        if (!IsRunActive)
            return;
        OneOffSynchronizer? sync = RunManager.Instance?.OneOffSynchronizer;
        if (sync == null || !States.TryGetValue(sync, out State? state))
            return;
        if (state.LocalDisconnected || !state.GameService.IsConnected || state.ActiveCauldron == null)
            return;
        state.GameService.SendMessage(new ThingsCauldronHandMessage
        {
            Location = state.Buffer.CurrentLocation,
            HandX = x,
            HandY = y,
            IsClenched = isClenched,
        });
    }

    internal static void SendCauldronGrabRequest(float x, float y)
    {
        OneOffSynchronizer? sync = RunManager.Instance?.OneOffSynchronizer;
        if (sync == null || !States.TryGetValue(sync, out State? state))
            return;
        state.GameService.SendMessage(new ThingsCauldronGrabRequestMessage
        {
            Location = state.Buffer.CurrentLocation,
            GrabX = x,
            GrabY = y,
        });
    }

    internal static void SendBilgeSweepResult(ThingsBilgeSweepOutcome outcome)
    {
        OneOffSynchronizer? sync = RunManager.Instance?.OneOffSynchronizer;
        if (sync == null || !States.TryGetValue(sync, out State? state))
            return;
        state.GameService.SendMessage(new ThingsBilgeSweepResultMessage
        {
            Location = state.Buffer.CurrentLocation,
            HitMine = outcome.HitMine,
            GoldAmount = outcome.GoldAmount,
            PotionCount = outcome.PotionCount,
            CardCount = outcome.CardCount,
            CommonRelicCount = outcome.CommonRelicCount,
            ProbesUsed = outcome.ProbesUsed,
            CashedOut = outcome.CashedOut,
        });
    }

    internal static void SendRuneLoomResult(ThingsRuneLoomOutcome outcome)
    {
        OneOffSynchronizer? sync = RunManager.Instance?.OneOffSynchronizer;
        if (sync == null || !States.TryGetValue(sync, out State? state))
            return;
        state.GameService.SendMessage(new ThingsRuneLoomResultMessage
        {
            Location = state.Buffer.CurrentLocation,
            Cancelled = outcome.Cancelled,
            DeckCardIndex = outcome.DeckCardIndex,
            UpgradeCard = outcome.UpgradeCard,
            EnchantmentKind = (byte)outcome.EnchantmentKind,
            EnchantmentAmount = outcome.EnchantmentAmount,
            HealAmount = outcome.HealAmount,
            GoldGain = outcome.GoldGain,
            MaxHpGain = outcome.MaxHpGain,
            DamageAmount = outcome.DamageAmount,
            GoldLoss = outcome.GoldLoss,
            MaxHpLoss = outcome.MaxHpLoss,
            CurseCount = outcome.CurseCount,
        });
    }

    internal static void SendClamClawResult(ThingsClamClawOutcome outcome)
    {
        OneOffSynchronizer? sync = RunManager.Instance?.OneOffSynchronizer;
        if (sync == null || !States.TryGetValue(sync, out State? state))
            return;
        state.GameService.SendMessage(new ThingsClamClawResultMessage
        {
            Location = state.Buffer.CurrentLocation,
            GoldAmount = outcome.GoldAmount,
            PotionCount = outcome.PotionCount,
            CardCount = outcome.CardCount,
            CommonRelicCount = outcome.CommonRelicCount,
            RareRelicCount = outcome.RareRelicCount,
            GrabsUsed = outcome.GrabsUsed,
            SlippedCount = outcome.SlippedCount,
        });
    }

    internal static void SendForestPlinkoResult(ThingsForestPlinkoOutcome outcome)
    {
        OneOffSynchronizer? sync = RunManager.Instance?.OneOffSynchronizer;
        if (sync == null || !States.TryGetValue(sync, out State? state))
            return;
        state.GameService.SendMessage(new ThingsForestPlinkoResultMessage
        {
            Location = state.Buffer.CurrentLocation,
            GoldAmount = outcome.GoldAmount,
            HealAmount = outcome.HealAmount,
            MaxHpGain = outcome.MaxHpGain,
            PotionCount = outcome.PotionCount,
            CardCount = outcome.CardCount,
            CommonRelicCount = outcome.CommonRelicCount,
            RareRelicCount = outcome.RareRelicCount,
            UpgradeCount = outcome.UpgradeCount,
            DropsUsed = outcome.DropsUsed,
        });
    }
}

[HarmonyPatch(typeof(OneOffSynchronizer), MethodType.Constructor,
    [typeof(RunLocationTargetedMessageBuffer), typeof(INetGameService), typeof(IPlayerCollection), typeof(ulong)])]
internal static class ThingsEventMinigameSyncBindPatch
{
    private static void Postfix(
        OneOffSynchronizer __instance,
        RunLocationTargetedMessageBuffer messageBuffer,
        INetGameService gameService,
        IPlayerCollection playerCollection,
        ulong localPlayerId)
        => ThingsEventMinigameSync.Bind(__instance, messageBuffer, gameService, playerCollection, localPlayerId);
}

[HarmonyPatch(typeof(OneOffSynchronizer), nameof(OneOffSynchronizer.Dispose))]
internal static class ThingsEventMinigameSyncUnbindPatch
{
    private static void Prefix(OneOffSynchronizer __instance)
        => ThingsEventMinigameSync.Unbind(__instance);
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.CleanUp))]
internal static class ThingsEventMinigameSyncRunCleanUpPatch
{
    [HarmonyPriority(Priority.First)]
    private static void Prefix(RunManager __instance)
    {
        ThingsEventMinigameSync.BeginRunCleanUp();
        ThingsEventMinigameSync.OnRunCleanUp(__instance);
    }

    [HarmonyFinalizer]
    private static void Finalizer()
        => ThingsEventMinigameSync.EndRunCleanUp();
}
