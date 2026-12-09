using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace STS2_Things.Config;

/// <summary>
/// Compact, CRC32-verified, versioned share code codec (<c>THINGS1:&lt;base64url&gt;</c>)
/// for exporting and importing synced <see cref="ThingsModConfig"/> gameplay settings.
/// Strictly excludes <c>LocalOnly</c> preferences.
/// </summary>
public static class ThingsConfigShareCode
{
    public const string Prefix = "THINGS1:";

    private const byte FormatVersion = 1;
    private const byte ModeRaw = 0;
    private const byte ModeDeflate = 1;
    private const byte TypeBoolFalse = 0;
    private const byte TypeBoolTrue = 1;
    private const byte TypeInt = 2;

    private const int MinEnvelopeBytes = 6; // 1 mode + >=1 body + 4 CRC32
    private const int MaxTokenChars = 32768;
    private const int MaxDecompressedBytes = 256 * 1024;
    private const int MaxOverrideCount = 4096;
    private const int MaxKeyBytes = 256;
    private const int MaxBoundaryBacktracks = 16;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly uint[] Crc32Table = BuildCrc32Table();

    public enum ShareCodeImportStatus
    {
        Success,
        EmptyInput,
        InvalidFormat,
        UnsupportedVersion,
        CorruptedChecksum,
        BlockedByMultiplayerLock,
    }

    public readonly record struct ShareCodeImportResult(
        ShareCodeImportStatus Status,
        int AppliedOverrideCount,
        int SkippedUnknownCount,
        bool AnyValueChanged);

    /// <summary>
    /// Exports the current effective synced configuration as a sparse diff against defaults.
    /// When connected as a multiplayer client, exports the active effective host session config.
    /// </summary>
    public static string ExportCurrent()
    {
        IReadOnlyList<ThingsModConfig.Entry> syncedEntries = ThingsModConfig.SyncedEntries;
        var overrides = new List<KeyValuePair<string, object>>();

        for (int i = 0; i < syncedEntries.Count; i++)
        {
            ThingsModConfig.Entry entry = syncedEntries[i];
            if (entry.Default is bool defaultBool)
            {
                bool current = ThingsModConfig.GetBool(entry.Key);
                if (current != defaultBool)
                    overrides.Add(new KeyValuePair<string, object>(entry.Key, current));
            }
            else if (entry.Default is int defaultInt)
            {
                int current = ThingsModConfig.GetInt(entry.Key);
                if (current != defaultInt)
                    overrides.Add(new KeyValuePair<string, object>(entry.Key, current));
            }
        }

        return EncodeOverrides(overrides, FormatVersion, flags: 0, forceMode: null);
    }

    /// <summary>
    /// Parses, verifies, and applies a <c>THINGS1:</c> share code onto synced local settings.
    /// Missing synced keys reset to their defaults; <c>LocalOnly</c> keys are never modified.
    /// </summary>
    public static ShareCodeImportResult TryImport(string? rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
            return new ShareCodeImportResult(ShareCodeImportStatus.EmptyInput, 0, 0, false);

        if (!ThingsModConfig.CanEditGameplayConfig())
            return new ShareCodeImportResult(ShareCodeImportStatus.BlockedByMultiplayerLock, 0, 0, false);

        if (!TryExtractToken(rawInput, out string fullToken, out List<int> boundaries))
            return new ShareCodeImportResult(ShareCodeImportStatus.InvalidFormat, 0, 0, false);

        if (!TryDecodeToken(fullToken, out List<(string Key, object Value)> decodedOverrides, out ShareCodeImportStatus status))
        {
            bool recovered = false;
            if (status != ShareCodeImportStatus.UnsupportedVersion && boundaries.Count > 0)
            {
                int attempts = 0;
                for (int i = boundaries.Count - 1; i >= 0 && attempts < MaxBoundaryBacktracks; i--, attempts++)
                {
                    string candidate = fullToken[..boundaries[i]];
                    if (TryDecodeToken(candidate, out List<(string Key, object Value)> candidateOverrides, out ShareCodeImportStatus candidateStatus) &&
                        candidateStatus == ShareCodeImportStatus.Success)
                    {
                        decodedOverrides = candidateOverrides;
                        status = ShareCodeImportStatus.Success;
                        recovered = true;
                        break;
                    }
                }
            }

            if (!recovered)
                return new ShareCodeImportResult(status, 0, 0, false);
        }

        IReadOnlyList<ThingsModConfig.Entry> syncedEntries = ThingsModConfig.SyncedEntries;
        var batch = new Dictionary<string, object?>(syncedEntries.Count, StringComparer.Ordinal);
        for (int i = 0; i < syncedEntries.Count; i++)
        {
            ThingsModConfig.Entry entry = syncedEntries[i];
            batch[entry.Key] = entry.Default;
        }

        var appliedKeys = new HashSet<string>(StringComparer.Ordinal);
        int skippedUnknown = 0;
        for (int i = 0; i < decodedOverrides.Count; i++)
        {
            (string key, object value) = decodedOverrides[i];
            if (ThingsModConfig.TryResolveSyncedEntry(key, out ThingsModConfig.Entry entry) &&
                ThingsModConfig.TryNormalizeForExternal(entry.Key, value, out object normalized))
            {
                batch[entry.Key] = normalized;
                appliedKeys.Add(entry.Key);
            }
            else
            {
                skippedUnknown++;
            }
        }

        bool anyChanged = ThingsModConfig.ApplyValues(batch);
        if (anyChanged)
            ThingsModConfig.Save();

        return new ShareCodeImportResult(
            ShareCodeImportStatus.Success,
            appliedKeys.Count,
            skippedUnknown,
            anyChanged);
    }

    /// <summary>
    /// Diagnostic helper for headless probes: encodes an arbitrary override list (including
    /// unknown future keys or alternate version/mode headers) into a CRC32-signed share code.
    /// </summary>
    public static string BuildCustomCodeForProbe(
        IEnumerable<KeyValuePair<string, object>> overrides,
        byte formatVersion = FormatVersion,
        byte flags = 0,
        byte? forceMode = null)
    {
        ArgumentNullException.ThrowIfNull(overrides);
        return EncodeOverrides(overrides.ToList(), formatVersion, flags, forceMode);
    }

    private static string EncodeOverrides(
        IReadOnlyList<KeyValuePair<string, object>> overrides,
        byte formatVersion,
        byte flags,
        byte? forceMode)
    {
        byte[] rawPayload = SerializePayload(overrides, formatVersion, flags);

        byte mode;
        byte[] body;
        if (forceMode is { } explicitMode)
        {
            mode = explicitMode;
            body = explicitMode == ModeDeflate ? CompressDeflate(rawPayload) : rawPayload;
        }
        else
        {
            byte[] compressed = CompressDeflate(rawPayload);
            if (compressed.Length < rawPayload.Length)
            {
                mode = ModeDeflate;
                body = compressed;
            }
            else
            {
                mode = ModeRaw;
                body = rawPayload;
            }
        }

        int dataLength = 1 + body.Length;
        byte[] envelope = new byte[dataLength + 4];
        envelope[0] = mode;
        Buffer.BlockCopy(body, 0, envelope, 1, body.Length);
        uint crc = ComputeCrc32(envelope.AsSpan(0, dataLength));
        BinaryPrimitives.WriteUInt32LittleEndian(envelope.AsSpan(dataLength, 4), crc);

        return Prefix + EncodeBase64Url(envelope);
    }

    private static byte[] SerializePayload(
        IReadOnlyList<KeyValuePair<string, object>> overrides,
        byte formatVersion,
        byte flags)
    {
        using var stream = new MemoryStream(Math.Max(16, overrides.Count * 24));
        stream.WriteByte(formatVersion);
        stream.WriteByte(flags);
        WriteVarUInt(stream, (uint)overrides.Count);

        for (int i = 0; i < overrides.Count; i++)
        {
            (string key, object value) = overrides[i];
            byte[] keyBytes = StrictUtf8.GetBytes(key);
            WriteVarUInt(stream, (uint)keyBytes.Length);
            stream.Write(keyBytes, 0, keyBytes.Length);

            if (value is bool boolValue)
            {
                stream.WriteByte(boolValue ? TypeBoolTrue : TypeBoolFalse);
            }
            else if (value is int intValue)
            {
                stream.WriteByte(TypeInt);
                WriteVarUInt(stream, ZigZagEncode(intValue));
            }
            else
            {
                throw new ArgumentException(
                    $"Unsupported share code value type '{value?.GetType().Name ?? "null"}' for key '{key}'.",
                    nameof(overrides));
            }
        }

        return stream.ToArray();
    }

    private static bool TryExtractToken(
        string rawInput,
        out string fullToken,
        out List<int> whitespaceBoundaryLengths)
    {
        fullToken = string.Empty;
        whitespaceBoundaryLengths = [];

        int prefixIndex = rawInput.IndexOf(Prefix, StringComparison.OrdinalIgnoreCase);
        if (prefixIndex < 0)
            return false;

        int pos = prefixIndex + Prefix.Length;
        var builder = new StringBuilder();
        bool sawWhitespaceAfterTokenChar = false;

        while (pos < rawInput.Length)
        {
            char c = rawInput[pos++];
            if (IsBase64UrlChar(c))
            {
                if (sawWhitespaceAfterTokenChar && builder.Length > 0)
                {
                    whitespaceBoundaryLengths.Add(builder.Length);
                    sawWhitespaceAfterTokenChar = false;
                }

                if (builder.Length >= MaxTokenChars)
                    return false;

                builder.Append(c);
            }
            else if (char.IsWhiteSpace(c))
            {
                if (builder.Length > 0)
                    sawWhitespaceAfterTokenChar = true;
            }
            else
            {
                break;
            }
        }

        if (builder.Length == 0)
            return false;

        fullToken = builder.ToString();
        return true;
    }

    private static bool TryDecodeToken(
        string token,
        out List<(string Key, object Value)> decodedOverrides,
        out ShareCodeImportStatus status)
    {
        decodedOverrides = [];

        if (!TryDecodeBase64Url(token, out byte[] envelope) || envelope.Length < MinEnvelopeBytes)
        {
            status = ShareCodeImportStatus.InvalidFormat;
            return false;
        }

        int dataLength = envelope.Length - 4;
        uint expectedCrc = BinaryPrimitives.ReadUInt32LittleEndian(envelope.AsSpan(dataLength, 4));
        uint actualCrc = ComputeCrc32(envelope.AsSpan(0, dataLength));
        if (actualCrc != expectedCrc || !string.Equals(EncodeBase64Url(envelope), token, StringComparison.Ordinal))
        {
            status = ShareCodeImportStatus.CorruptedChecksum;
            return false;
        }

        byte mode = envelope[0];
        ReadOnlySpan<byte> body = envelope.AsSpan(1, dataLength - 1);
        byte[] payload;
        if (mode == ModeRaw)
        {
            if (body.Length > MaxDecompressedBytes)
            {
                status = ShareCodeImportStatus.InvalidFormat;
                return false;
            }
            payload = body.ToArray();
        }
        else if (mode == ModeDeflate)
        {
            if (!TryDecompressDeflate(body, out payload))
            {
                status = ShareCodeImportStatus.InvalidFormat;
                return false;
            }
        }
        else
        {
            status = ShareCodeImportStatus.UnsupportedVersion;
            return false;
        }

        if (payload.Length < 1)
        {
            status = ShareCodeImportStatus.InvalidFormat;
            return false;
        }

        if (payload[0] != FormatVersion)
        {
            status = ShareCodeImportStatus.UnsupportedVersion;
            return false;
        }

        if (payload.Length < 3)
        {
            status = ShareCodeImportStatus.InvalidFormat;
            return false;
        }

        if (payload[1] != 0)
        {
            status = ShareCodeImportStatus.UnsupportedVersion;
            return false;
        }

        int offset = 2;
        if (!TryReadVarUInt(payload, ref offset, out uint overrideCount) || overrideCount > MaxOverrideCount)
        {
            status = ShareCodeImportStatus.InvalidFormat;
            return false;
        }

        var entries = new List<(string Key, object Value)>((int)Math.Min(overrideCount, 512u));
        for (uint i = 0; i < overrideCount; i++)
        {
            if (!TryReadVarUInt(payload, ref offset, out uint keyLen) ||
                keyLen == 0 ||
                keyLen > MaxKeyBytes ||
                keyLen > (uint)(payload.Length - offset))
            {
                status = ShareCodeImportStatus.InvalidFormat;
                return false;
            }

            string key;
            try
            {
                key = StrictUtf8.GetString(payload, offset, (int)keyLen);
            }
            catch (DecoderFallbackException)
            {
                status = ShareCodeImportStatus.InvalidFormat;
                return false;
            }

            offset += (int)keyLen;
            if (offset >= payload.Length)
            {
                status = ShareCodeImportStatus.InvalidFormat;
                return false;
            }

            byte typeTag = payload[offset++];
            object value;
            switch (typeTag)
            {
                case TypeBoolFalse:
                    value = false;
                    break;
                case TypeBoolTrue:
                    value = true;
                    break;
                case TypeInt:
                    if (!TryReadVarUInt(payload, ref offset, out uint zigzag))
                    {
                        status = ShareCodeImportStatus.InvalidFormat;
                        return false;
                    }
                    value = ZigZagDecode(zigzag);
                    break;
                default:
                    status = ShareCodeImportStatus.InvalidFormat;
                    return false;
            }

            entries.Add((key, value));
        }

        if (offset != payload.Length)
        {
            status = ShareCodeImportStatus.InvalidFormat;
            return false;
        }

        decodedOverrides = entries;
        status = ShareCodeImportStatus.Success;
        return true;
    }

    private static byte[] CompressDeflate(byte[] rawPayload)
    {
        using var output = new MemoryStream(rawPayload.Length);
        using (var deflate = new DeflateStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            deflate.Write(rawPayload, 0, rawPayload.Length);
        }
        return output.ToArray();
    }

    private static bool TryDecompressDeflate(ReadOnlySpan<byte> compressed, out byte[] decompressed)
    {
        decompressed = Array.Empty<byte>();
        try
        {
            using var input = new MemoryStream(compressed.ToArray(), writable: false);
            using var deflate = new DeflateStream(input, CompressionMode.Decompress, leaveOpen: false);
            using var output = new MemoryStream(Math.Min(Math.Max(compressed.Length * 2, 32), MaxDecompressedBytes));
            byte[] buffer = new byte[4096];
            int totalRead = 0;

            while (true)
            {
                int remaining = MaxDecompressedBytes - totalRead;
                int toRead = Math.Min(buffer.Length, remaining + 1);
                int read = deflate.Read(buffer, 0, toRead);
                if (read == 0)
                    break;

                totalRead += read;
                if (totalRead > MaxDecompressedBytes)
                    return false;

                output.Write(buffer, 0, read);
            }

            decompressed = output.ToArray();
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static bool IsBase64UrlChar(char c) =>
        (c >= 'A' && c <= 'Z') ||
        (c >= 'a' && c <= 'z') ||
        (c >= '0' && c <= '9') ||
        c == '-' ||
        c == '_';

    private static string EncodeBase64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

    private static bool TryDecodeBase64Url(string token, out byte[] bytes)
    {
        bytes = Array.Empty<byte>();
        if (token.Length == 0 || token.Length > MaxTokenChars)
            return false;

        int mod = token.Length % 4;
        if (mod == 1)
            return false;

        int paddedLength = mod == 0 ? token.Length : token.Length + (4 - mod);
        char[] chars = new char[paddedLength];
        for (int i = 0; i < token.Length; i++)
        {
            char c = token[i];
            if (!IsBase64UrlChar(c))
                return false;

            chars[i] = c switch
            {
                '-' => '+',
                '_' => '/',
                _ => c,
            };
        }

        for (int i = token.Length; i < paddedLength; i++)
            chars[i] = '=';

        int maxBytes = (paddedLength / 4) * 3;
        byte[] buffer = new byte[maxBytes];
        if (!Convert.TryFromBase64Chars(chars, buffer, out int bytesWritten))
            return false;

        if (bytesWritten == buffer.Length)
        {
            bytes = buffer;
        }
        else
        {
            bytes = new byte[bytesWritten];
            Buffer.BlockCopy(buffer, 0, bytes, 0, bytesWritten);
        }

        return true;
    }

    private static void WriteVarUInt(Stream stream, uint value)
    {
        while (value >= 0x80u)
        {
            stream.WriteByte((byte)((value & 0x7Fu) | 0x80u));
            value >>= 7;
        }
        stream.WriteByte((byte)value);
    }

    private static bool TryReadVarUInt(ReadOnlySpan<byte> data, ref int offset, out uint value)
    {
        value = 0;
        int shift = 0;
        for (int i = 0; i < 5; i++)
        {
            if (offset >= data.Length)
                return false;

            byte b = data[offset++];
            if (i == 4 && (b & 0xF0) != 0)
                return false;

            value |= (uint)(b & 0x7F) << shift;
            if ((b & 0x80) == 0)
                return true;

            shift += 7;
        }

        return false;
    }

    private static uint ZigZagEncode(int value) =>
        unchecked((uint)((value << 1) ^ (value >> 31)));

    private static int ZigZagDecode(uint zigzag) =>
        unchecked((int)((zigzag >> 1) ^ (uint)-(int)(zigzag & 1u)));

    private static uint[] BuildCrc32Table()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint crc = i;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc & 1u) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            table[i] = crc;
        }
        return table;
    }

    internal static uint ComputeCrc32(ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFFu;
        for (int i = 0; i < data.Length; i++)
            crc = Crc32Table[(crc ^ data[i]) & 0xFFu] ^ (crc >> 8);
        return ~crc;
    }
}
