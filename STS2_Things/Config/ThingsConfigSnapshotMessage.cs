using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace STS2_Things.Config;

/// <summary>A bounded, host-only snapshot on the same reliable channel as run start.</summary>
public struct ThingsConfigSnapshotMessage : INetMessage
{
    public const int Protocol = 3;
    public static readonly uint Schema = BinaryPrimitives.ReadUInt32LittleEndian(SHA256.HashData(
        Encoding.UTF8.GetBytes(string.Join("|", ThingsModConfig.SyncedEntries.Select(entry => $"{entry.Key}:{entry.Default.GetType().Name}")))));
    private static readonly Dictionary<string, int> KeyIndices = BuildKeyIndices();

    public int Version;
    public uint SchemaHash;
    public uint Revision;
    public bool Locked;
    public int[] Values;

    public bool ShouldBroadcast => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => false;

    public void Serialize(PacketWriter writer)
    {
        int[] values = Values ?? [];
        writer.WriteInt(Version);
        writer.WriteUInt(SchemaHash);
        writer.WriteUInt(Revision);
        writer.WriteBool(Locked);
        writer.WriteInt(values.Length);
        foreach (int value in values) writer.WriteInt(value);
    }

    public void Deserialize(PacketReader reader)
    {
        Values = [];
        if (reader.Buffer.Length * 8 - reader.BitPosition < 129) return;
        Version = reader.ReadInt();
        SchemaHash = reader.ReadUInt();
        Revision = reader.ReadUInt();
        Locked = reader.ReadBool();
        int count = reader.ReadInt();
        if (count != ThingsModConfig.SyncedEntries.Count || reader.Buffer.Length * 8 - reader.BitPosition < count * 32) return;
        Values = new int[count];
        for (int i = 0; i < count; i++) Values[i] = reader.ReadInt();
    }

    public bool IsValid()
    {
        if (Version != Protocol || SchemaHash != Schema || Revision == 0 || Values?.Length != ThingsModConfig.SyncedEntries.Count)
            return false;
        var forcedSlots = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Values.Length; i++)
        {
            ThingsModConfig.Entry entry = ThingsModConfig.SyncedEntries[i];
            if (entry.Default is bool ? Values[i] is not (0 or 1) : Values[i] < entry.Min || Values[i] > entry.Max)
                return false;
            if (Values[i] == 1 && entry.Slot is { } slot && entry.Key.EndsWith("Forced", StringComparison.Ordinal))
            {
                string enabled = entry.Key[..^"Forced".Length] + "Enabled";
                if (!forcedSlots.Add(slot) || !KeyIndices.TryGetValue(enabled, out int index) || Values[index] != 1)
                    return false;
            }
        }
        return true;
    }

    private static Dictionary<string, int> BuildKeyIndices()
    {
        var map = new Dictionary<string, int>(ThingsModConfig.SyncedEntries.Count, StringComparer.Ordinal);
        for (int i = 0; i < ThingsModConfig.SyncedEntries.Count; i++)
            map[ThingsModConfig.SyncedEntries[i].Key] = i;
        return map;
    }
}
