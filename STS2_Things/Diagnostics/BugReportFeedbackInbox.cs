using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace STS2_Things.Diagnostics;

internal sealed record BugFixNotificationItem(
    string ClientReportId,
    string ReportId,
    string State,
    string FixedInVersion,
    bool IsFixedInCurrentVersion,
    string PlayerReply,
    string Excerpt,
    string SubmittedAt,
    string UpdatedAt,
    string AckKey);

/// <summary>
/// Tracks newly uploaded F2 bug reports in tracked-reports.json (never retroactively importing
/// legacy *.sent.json files) and polls the worker status endpoint for fixed/replied updates.
/// </summary>
internal static class BugReportFeedbackInbox
{
    internal const string TrackedReportsFileName = "tracked-reports.json";
    internal const int TrackedSchemaVersion = 1;
    internal const int MaxTrackedReports = 32;
    internal const int MaxPollIds = 20;
    internal const int MaxExcerptChars = 36;
    internal const int MaxReplyChars = 500;

    private static readonly object FileGate = new();

    private sealed class TrackedReportEntry
    {
        public string ClientReportId { get; set; } = string.Empty;
        public string ReportId { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string ModVersion { get; set; } = string.Empty;
        public string SubmittedAt { get; set; } = string.Empty;
        public string AckKey { get; set; } = string.Empty;
        public bool Closed { get; set; }
        public string LastState { get; set; } = string.Empty;
        public string LastFixedInVersion { get; set; } = string.Empty;
        public string LastPlayerReply { get; set; } = string.Empty;
        public string LastUpdatedAt { get; set; } = string.Empty;
    }

    static BugReportFeedbackInbox()
    {
        BugReportOutbox.OnReportUploaded = RecordSubmitted;
    }

    internal static void RegisterOutboxHook()
    {
        BugReportOutbox.OnReportUploaded = RecordSubmitted;
    }

    internal static string GetTrackedFilePath(string dataDir) =>
        Path.Combine(dataDir, TrackedReportsFileName);

    internal static bool IsValidClientReportId(string? id)
    {
        if (id is not { Length: 32 })
            return false;
        for (int i = 0; i < id.Length; i++)
        {
            if (!char.IsAsciiHexDigit(id[i]))
                return false;
        }
        return true;
    }

    internal static string ComputeAckKey(string state, string fixedInVersion, string playerReply) =>
        $"{state}|{fixedInVersion}|{playerReply}";

    internal static string FormatExcerpt(string? raw, int maxChars = MaxExcerptChars)
    {
        if (string.IsNullOrWhiteSpace(raw) || maxChars <= 0)
            return string.Empty;

        var sb = new StringBuilder(Math.Min(raw.Length, maxChars + 8));
        bool pendingSpace = false;
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                if (sb.Length > 0)
                    pendingSpace = true;
                continue;
            }
            if (pendingSpace)
            {
                sb.Append(' ');
                pendingSpace = false;
            }
            sb.Append(c);
        }

        string compact = sb.ToString().Trim();
        if (compact.Length <= maxChars)
            return compact;
        if (maxChars == 1)
            return "…";

        int cut = maxChars - 1;
        if (cut > 0 && char.IsHighSurrogate(compact[cut - 1]))
            cut--;
        return compact[..cut].TrimEnd() + "…";
    }

    internal static string SanitizeReply(string? raw, int maxChars = MaxReplyChars)
    {
        if (string.IsNullOrWhiteSpace(raw) || maxChars <= 0)
            return string.Empty;

        string normalized = raw.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var sb = new StringBuilder(Math.Min(normalized.Length, maxChars + 8));
        int consecutiveNewlines = 0;
        for (int i = 0; i < normalized.Length; i++)
        {
            char c = normalized[i];
            if (c == '\n')
            {
                consecutiveNewlines++;
                if (consecutiveNewlines <= 2)
                    sb.Append('\n');
                continue;
            }
            consecutiveNewlines = 0;
            if (c == '\t')
            {
                sb.Append(' ');
                continue;
            }
            if (char.IsControl(c))
                continue;
            sb.Append(c);
        }

        string cleaned = sb.ToString().Trim();
        if (cleaned.Length <= maxChars)
            return cleaned;
        if (maxChars == 1)
            return "…";

        int cut = maxChars - 1;
        if (cut > 0 && char.IsHighSurrogate(cleaned[cut - 1]))
            cut--;
        return cleaned[..cut].TrimEnd() + "…";
    }

    internal static string EscapeBbCode(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;
        return text.Replace("[", "[lb]", StringComparison.Ordinal);
    }

    internal static string NormalizeDisplayVersion(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        string trimmed = raw.Trim();
        if (trimmed.StartsWith('v') || trimmed.StartsWith('V'))
            trimmed = trimmed[1..].Trim();

        if (TryParseVersion(trimmed, out int[] parts) && parts.Length == 4 && parts[3] == 0
            && !trimmed.Contains('-', StringComparison.Ordinal)
            && !trimmed.Contains('+', StringComparison.Ordinal))
        {
            return $"{parts[0]}.{parts[1]}.{parts[2]}";
        }

        return trimmed;
    }

    internal static bool TryParseVersion(string? raw, out int[] parts)
    {
        parts = [];
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        string text = raw.Trim();
        if (text.StartsWith('v') || text.StartsWith('V'))
            text = text[1..].Trim();

        int suffixIndex = text.IndexOfAny(['-', '+']);
        if (suffixIndex >= 0)
            text = text[..suffixIndex];

        if (string.IsNullOrEmpty(text))
            return false;

        string[] segments = text.Split('.');
        if (segments.Length is < 1 or > 4)
            return false;

        int[] parsed = new int[segments.Length];
        for (int i = 0; i < segments.Length; i++)
        {
            string seg = segments[i];
            if (seg.Length == 0 || seg.Length > 9)
                return false;
            for (int j = 0; j < seg.Length; j++)
            {
                if (!char.IsAsciiDigit(seg[j]))
                    return false;
            }
            if (!int.TryParse(seg, NumberStyles.None, CultureInfo.InvariantCulture, out int value) || value < 0)
                return false;
            parsed[i] = value;
        }

        parts = parsed;
        return true;
    }

    internal static int? CompareVersions(string? left, string? right)
    {
        if (!TryParseVersion(left, out int[] a) || !TryParseVersion(right, out int[] b))
            return null;

        int maxLen = Math.Max(a.Length, b.Length);
        for (int i = 0; i < maxLen; i++)
        {
            int av = i < a.Length ? a[i] : 0;
            int bv = i < b.Length ? b[i] : 0;
            if (av != bv)
                return av.CompareTo(bv);
        }

        return 0;
    }

    internal static bool IsVersionCoveredByCurrent(string? currentModVersion, string? fixedInVersion)
    {
        if (string.IsNullOrWhiteSpace(fixedInVersion))
            return true;

        int? cmp = CompareVersions(currentModVersion, fixedInVersion);
        return !cmp.HasValue || cmp.Value >= 0;
    }

    /// <summary>
    /// Returns true ONLY when tracked-reports.json has at least one non-closed newly submitted report.
    /// Deliberately never inspects legacy reports/*.sent.json files (Q4=B).
    /// </summary>
    internal static bool HasPendingTrackedReports(string dataDir)
    {
        if (string.IsNullOrWhiteSpace(dataDir))
            return false;

        try
        {
            string path = GetTrackedFilePath(dataDir);
            if (!File.Exists(path) && !File.Exists(path + ".backup"))
                return false;

            lock (FileGate)
            {
                List<TrackedReportEntry> entries = LoadTrackedEntriesLocked(path);
                for (int i = 0; i < entries.Count; i++)
                {
                    if (!entries[i].Closed && IsValidClientReportId(entries[i].ClientReportId))
                        return true;
                }
                return false;
            }
        }
        catch (Exception)
        {
            return false;
        }
    }

    internal static void RecordSubmitted(
        string dataDir,
        string clientReportId,
        string reportId,
        string description,
        string modVersion,
        string submittedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(dataDir))
            return;

        string normalizedClientId = (clientReportId ?? string.Empty).Trim().ToLowerInvariant();
        if (!IsValidClientReportId(normalizedClientId))
            return;

        string normalizedReportId = (reportId ?? string.Empty).Trim();
        string excerpt = FormatExcerpt(description);
        string effectiveVersion = string.IsNullOrWhiteSpace(modVersion)
            ? STS2_ThingsInit.ModVersion
            : NormalizeDisplayVersion(modVersion);
        string effectiveSubmittedAt = string.IsNullOrWhiteSpace(submittedAtUtc)
            ? DateTimeOffset.UtcNow.ToString("O")
            : submittedAtUtc.Trim();

        try
        {
            string path = GetTrackedFilePath(dataDir);
            lock (FileGate)
            {
                List<TrackedReportEntry> entries = LoadTrackedEntriesLocked(path);
                TrackedReportEntry? existing = entries.FirstOrDefault(e =>
                    string.Equals(e.ClientReportId, normalizedClientId, StringComparison.OrdinalIgnoreCase));
                if (existing is not null)
                {
                    if (!string.IsNullOrEmpty(normalizedReportId))
                        existing.ReportId = normalizedReportId;
                    if (!string.IsNullOrEmpty(excerpt))
                        existing.Description = excerpt;
                    if (!string.IsNullOrEmpty(effectiveVersion))
                        existing.ModVersion = effectiveVersion;
                    if (string.IsNullOrEmpty(existing.SubmittedAt))
                        existing.SubmittedAt = effectiveSubmittedAt;
                }
                else
                {
                    entries.Insert(0, new TrackedReportEntry
                    {
                        ClientReportId = normalizedClientId,
                        ReportId = normalizedReportId,
                        Description = excerpt,
                        ModVersion = effectiveVersion,
                        SubmittedAt = effectiveSubmittedAt,
                    });
                }

                OrderAndPrune(entries);
                SaveTrackedEntriesLocked(path, entries);
            }
        }
        catch (Exception)
        {
            // Tracking persistence is best-effort and must never fail an upload.
        }
    }

    internal static async Task<IReadOnlyList<BugFixNotificationItem>> CheckForNotificationsAsync(
        string dataDir,
        HttpClient client,
        Uri endpoint,
        string? currentModVersion = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dataDir) || client is null || endpoint is null)
            return Array.Empty<BugFixNotificationItem>();

        string path = GetTrackedFilePath(dataDir);
        List<string> pollIds;
        try
        {
            if (!File.Exists(path) && !File.Exists(path + ".backup"))
                return Array.Empty<BugFixNotificationItem>();

            lock (FileGate)
            {
                List<TrackedReportEntry> entries = LoadTrackedEntriesLocked(path);
                OrderEntriesMostRecentFirst(entries);
                pollIds = entries
                    .Where(e => !e.Closed && IsValidClientReportId(e.ClientReportId))
                    .Take(MaxPollIds)
                    .Select(e => e.ClientReportId)
                    .ToList();
            }
        }
        catch (Exception)
        {
            return Array.Empty<BugFixNotificationItem>();
        }

        if (pollIds.Count == 0)
            return Array.Empty<BugFixNotificationItem>();

        string requestJson;
        {
            var idArray = new JsonArray();
            for (int i = 0; i < pollIds.Count; i++)
                idArray.Add(pollIds[i]);
            requestJson = new JsonObject { ["client_report_ids"] = idArray }.ToJsonString();
        }

        string responseText;
        try
        {
            using var content = new StringContent(requestJson, Encoding.UTF8, "application/json");
            using var response = await client.PostAsync(endpoint, content, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return Array.Empty<BugFixNotificationItem>();
            responseText = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Completely silent and non-blocking on offline, DNS/HTTP failure, or timeout.
            return Array.Empty<BugFixNotificationItem>();
        }

        JsonObject? root = BugReportStore.ParseObject(responseText);
        if (root is null
            || root["ok"] is not JsonValue okVal
            || !okVal.TryGetValue<bool>(out bool ok)
            || !ok
            || root["items"] is not JsonArray itemsArray)
        {
            return Array.Empty<BugFixNotificationItem>();
        }

        var remoteById = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
        foreach (JsonNode? node in itemsArray)
        {
            if (node is not JsonObject itemObj)
                continue;
            string clientId = ReadString(itemObj, "client_report_id").Trim().ToLowerInvariant();
            if (!IsValidClientReportId(clientId))
                continue;
            remoteById[clientId] = itemObj;
        }

        if (remoteById.Count == 0)
            return Array.Empty<BugFixNotificationItem>();

        string effectiveCurrentVersion = string.IsNullOrWhiteSpace(currentModVersion)
            ? STS2_ThingsInit.ModVersion
            : currentModVersion.Trim();

        var notifications = new List<BugFixNotificationItem>();
        try
        {
            lock (FileGate)
            {
                List<TrackedReportEntry> entries = LoadTrackedEntriesLocked(path);
                OrderEntriesMostRecentFirst(entries);
                bool dirty = false;

                for (int i = 0; i < entries.Count; i++)
                {
                    TrackedReportEntry entry = entries[i];
                    if (entry.Closed || !remoteById.TryGetValue(entry.ClientReportId, out JsonObject? remote))
                        continue;

                    string state = ReadString(remote, "state").Trim().ToLowerInvariant();
                    string rawFixedVersion = ReadString(remote, "fixed_in_version").Trim();
                    string rawReply = SanitizeReply(ReadString(remote, "player_reply"));
                    string remoteReportId = ReadString(remote, "report_id").Trim();
                    string updatedAt = ReadString(remote, "updated_at").Trim();

                    if (!string.IsNullOrEmpty(remoteReportId) && string.IsNullOrEmpty(entry.ReportId))
                    {
                        entry.ReportId = remoteReportId;
                        dirty = true;
                    }

                    if (state == "closed")
                    {
                        entry.Closed = true;
                        entry.LastState = state;
                        entry.LastUpdatedAt = updatedAt;
                        dirty = true;
                        continue;
                    }

                    if (state == "fixed")
                    {
                        string ackKey = ComputeAckKey(state, rawFixedVersion, rawReply);
                        if (!string.Equals(entry.AckKey, ackKey, StringComparison.Ordinal))
                        {
                            string displayVersion = NormalizeDisplayVersion(rawFixedVersion);
                            bool isCurrent = IsVersionCoveredByCurrent(effectiveCurrentVersion, rawFixedVersion);
                            notifications.Add(new BugFixNotificationItem(
                                ClientReportId: entry.ClientReportId,
                                ReportId: !string.IsNullOrEmpty(remoteReportId) ? remoteReportId : entry.ReportId,
                                State: state,
                                FixedInVersion: displayVersion,
                                IsFixedInCurrentVersion: isCurrent,
                                PlayerReply: rawReply,
                                Excerpt: entry.Description,
                                SubmittedAt: entry.SubmittedAt,
                                UpdatedAt: updatedAt,
                                AckKey: ackKey));
                        }
                        continue;
                    }

                    if (state == "replied" && !string.IsNullOrWhiteSpace(rawReply))
                    {
                        string ackKey = ComputeAckKey(state, rawFixedVersion, rawReply);
                        if (!string.Equals(entry.AckKey, ackKey, StringComparison.Ordinal))
                        {
                            notifications.Add(new BugFixNotificationItem(
                                ClientReportId: entry.ClientReportId,
                                ReportId: !string.IsNullOrEmpty(remoteReportId) ? remoteReportId : entry.ReportId,
                                State: state,
                                FixedInVersion: NormalizeDisplayVersion(rawFixedVersion),
                                IsFixedInCurrentVersion: false,
                                PlayerReply: rawReply,
                                Excerpt: entry.Description,
                                SubmittedAt: entry.SubmittedAt,
                                UpdatedAt: updatedAt,
                                AckKey: ackKey));
                        }
                    }
                }

                if (dirty)
                {
                    OrderAndPrune(entries);
                    SaveTrackedEntriesLocked(path, entries);
                }
            }
        }
        catch (Exception)
        {
            // Never surface persistence errors from optional status checks.
        }

        return notifications;
    }

    internal static void AcknowledgeNotifications(string dataDir, IEnumerable<BugFixNotificationItem> items)
    {
        if (string.IsNullOrWhiteSpace(dataDir) || items is null)
            return;

        List<BugFixNotificationItem> list = items.ToList();
        if (list.Count == 0)
            return;

        try
        {
            string path = GetTrackedFilePath(dataDir);
            lock (FileGate)
            {
                List<TrackedReportEntry> entries = LoadTrackedEntriesLocked(path);
                bool dirty = false;

                foreach (BugFixNotificationItem item in list)
                {
                    TrackedReportEntry? entry = entries.FirstOrDefault(e =>
                        string.Equals(e.ClientReportId, item.ClientReportId, StringComparison.OrdinalIgnoreCase));
                    if (entry is null)
                        continue;

                    if (!string.Equals(entry.AckKey, item.AckKey, StringComparison.Ordinal)
                        || !string.Equals(entry.LastState, item.State, StringComparison.Ordinal)
                        || !string.Equals(entry.LastFixedInVersion, item.FixedInVersion, StringComparison.Ordinal)
                        || !string.Equals(entry.LastPlayerReply, item.PlayerReply, StringComparison.Ordinal)
                        || !string.Equals(entry.LastUpdatedAt, item.UpdatedAt, StringComparison.Ordinal))
                    {
                        entry.AckKey = item.AckKey;
                        entry.LastState = item.State;
                        entry.LastFixedInVersion = item.FixedInVersion;
                        entry.LastPlayerReply = item.PlayerReply;
                        entry.LastUpdatedAt = item.UpdatedAt;
                        dirty = true;
                    }
                }

                if (dirty)
                {
                    OrderAndPrune(entries);
                    SaveTrackedEntriesLocked(path, entries);
                }
            }
        }
        catch (Exception)
        {
            // Acknowledgment persistence is best-effort.
        }
    }

    private static List<TrackedReportEntry> LoadTrackedEntriesLocked(string path)
    {
        var result = new List<TrackedReportEntry>();
        JsonObject? doc = BugReportStore.ReadObject(path);
        if (doc?["reports"] is not JsonArray arr)
            return result;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (JsonNode? node in arr)
        {
            if (node is not JsonObject obj)
                continue;
            string clientId = ReadString(obj, "client_report_id").Trim().ToLowerInvariant();
            if (!IsValidClientReportId(clientId) || !seen.Add(clientId))
                continue;

            result.Add(new TrackedReportEntry
            {
                ClientReportId = clientId,
                ReportId = ReadString(obj, "report_id").Trim(),
                Description = FormatExcerpt(ReadString(obj, "description")),
                ModVersion = ReadString(obj, "mod_version").Trim(),
                SubmittedAt = ReadString(obj, "submitted_at").Trim(),
                AckKey = ReadString(obj, "ack_key"),
                Closed = ReadBool(obj, "closed"),
                LastState = ReadString(obj, "last_state").Trim(),
                LastFixedInVersion = ReadString(obj, "last_fixed_in_version").Trim(),
                LastPlayerReply = ReadString(obj, "last_player_reply"),
                LastUpdatedAt = ReadString(obj, "last_updated_at").Trim(),
            });
        }

        return result;
    }

    private static void SaveTrackedEntriesLocked(string path, List<TrackedReportEntry> entries)
    {
        var reports = new JsonArray();
        for (int i = 0; i < entries.Count; i++)
        {
            TrackedReportEntry entry = entries[i];
            reports.Add(new JsonObject
            {
                ["client_report_id"] = entry.ClientReportId,
                ["report_id"] = entry.ReportId,
                ["description"] = entry.Description,
                ["mod_version"] = entry.ModVersion,
                ["submitted_at"] = entry.SubmittedAt,
                ["ack_key"] = entry.AckKey,
                ["closed"] = entry.Closed,
                ["last_state"] = entry.LastState,
                ["last_fixed_in_version"] = entry.LastFixedInVersion,
                ["last_player_reply"] = entry.LastPlayerReply,
                ["last_updated_at"] = entry.LastUpdatedAt,
            });
        }

        var doc = new JsonObject
        {
            ["schema"] = TrackedSchemaVersion,
            ["reports"] = reports,
        };
        BugReportStore.WriteAtomic(path, doc.ToJsonString());
    }

    private static void OrderAndPrune(List<TrackedReportEntry> entries)
    {
        OrderEntriesMostRecentFirst(entries);
        while (entries.Count > MaxTrackedReports)
        {
            int victimIndex = FindEvictionIndex(entries);
            entries.RemoveAt(victimIndex);
        }
    }

    private static void OrderEntriesMostRecentFirst(List<TrackedReportEntry> entries)
    {
        if (entries.Count <= 1)
            return;

        var ordered = entries
            .Select((entry, index) => (Entry: entry, Timestamp: ParseTimestampOrMin(entry.SubmittedAt), Index: index))
            .OrderByDescending(x => x.Timestamp)
            .ThenBy(x => x.Index)
            .Select(x => x.Entry)
            .ToList();
        entries.Clear();
        entries.AddRange(ordered);
    }

    private static int FindEvictionIndex(List<TrackedReportEntry> entries)
    {
        // Entries are ordered most-recent-first, so scanning from the end picks the oldest entry.
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            if (entries[i].Closed)
                return i;
        }
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            if (!string.IsNullOrEmpty(entries[i].AckKey))
                return i;
        }
        return entries.Count - 1;
    }

    private static DateTimeOffset ParseTimestampOrMin(string? value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset parsed)
            ? parsed
            : DateTimeOffset.MinValue;

    private static string ReadString(JsonObject obj, string key) =>
        obj[key] is JsonValue val && val.TryGetValue<string>(out string? s) && s is not null
            ? s
            : string.Empty;

    private static bool ReadBool(JsonObject obj, string key) =>
        obj[key] is JsonValue val && val.TryGetValue<bool>(out bool b) && b;
}
