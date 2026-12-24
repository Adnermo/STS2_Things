using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace STS2_Things.Diagnostics;

/// <summary>Immutable Schema v4 JSON snapshots and durable files; never queries live game state.</summary>
internal sealed class BugReportStore(string directory)
{
    internal const int SchemaVersion = BugReportSchemaV4.SchemaVersion;
    internal const int MaxEvents = 700;

    internal string DirectoryPath { get; } = directory;
    internal JsonObject? Current { get; private set; }
    private string CurrentPath => Path.Combine(DirectoryPath, "current-run.json");
    private string LastRunPath => Path.Combine(DirectoryPath, "last-run.json");
    private readonly object _writeGate = new();
    private string? _pendingCurrentWrite;
    private string? _pendingArchiveWrite;
    private Task _writeTask = Task.CompletedTask;
    private bool _writing;
    private Exception? _writeFailure;

    internal static void WriteAtomic(string path, string value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, value, new UTF8Encoding(false));
            if (CanBackUp(path))
            {
                // A torn/truncated primary must not overwrite the good recovery copy.
                File.Copy(path, path + ".backup", true);
            }
            File.Move(temporary, path, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static string ReadAllTextShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    private static bool CanBackUp(string path)
    {
        if (!File.Exists(path)) return false;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (stream.Length < 2) return false;
            Span<byte> bom = stackalloc byte[(int)Math.Min(3, stream.Length)];
            int read = stream.Read(bom);
            if (read >= 2 && ((bom[0] == 0xFF && bom[1] == 0xFE) || (bom[0] == 0xFE && bom[1] == 0xFF)))
            {
                // Legacy text may carry a UTF-16 BOM; decode once via StreamReader.
                stream.Position = 0;
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                return ParseObject(reader.ReadToEnd()) is not null;
            }
            stream.Position = (read >= 3 && bom[0] == 0xEF && bom[1] == 0xBB && bom[2] == 0xBF) ? 3 : 0;
            using var document = JsonDocument.Parse(stream);
            return document.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static JsonObject? ReadSingleObject(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            return ParseObject(ReadAllTextShared(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    internal static JsonObject? ParseObject(string json)
    {
        try { return JsonNode.Parse(json) as JsonObject; }
        catch (JsonException) { return null; }
    }

    internal static JsonObject? ReadObject(string path) =>
        ReadSingleObject(path) ?? ReadSingleObject(path + ".backup");

    internal bool Begin(string runKey, JsonObject metadata, JsonObject snapshot, bool syncArchive = true)
    {
        if (Current?["local_run_key"]?.GetValue<string>() == runKey) return true;
        // Capture/serialize is deliberately pure. Archiving cannot initialize another run.
        bool hadCurrent = Current is not null;
        if (hadCurrent)
        {
            if (syncArchive) Archive();
            else _ = ArchiveAsync();
        }

        // Only inspect current-run.json when starting from a cold store (process boot / restore).
        // When switching runs in-process, Current already held the previous run and was just archived.
        JsonObject? disk = hadCurrent ? null : ReadObject(CurrentPath);
        bool restored = disk?["local_run_key"]?.GetValue<string>() == runKey;
        if (restored)
        {
            Current = disk;
        }
        else
        {
            if (disk is not null)
            {
                string diskJson = disk.ToJsonString();
                if (syncArchive) WriteAtomic(LastRunPath, diskJson);
                else _ = EnqueueWrite(currentJson: null, archiveJson: diskJson);
            }
            Current = new JsonObject
            {
                ["schema"] = SchemaVersion,
                ["schema_version"] = SchemaVersion,
                ["client_run_id"] = Guid.NewGuid().ToString("N"),
                ["local_run_key"] = runKey,
                ["started_at"] = DateTimeOffset.UtcNow.ToString("O"),
                ["events"] = new JsonArray(),
                ["initial_state"] = snapshot.DeepClone(),
                ["initial_state_kind"] = "first_observed",
                ["state"] = null,
                ["dropped_events"] = 0,
            };
        }
        foreach (var item in metadata) Current![item.Key] = item.Value?.DeepClone();
        Current!["schema"] = SchemaVersion;
        Current["schema_version"] = SchemaVersion;
        if (Current["events"] is not JsonArray) Current["events"] = new JsonArray();
        Update(snapshot, clone: false);
        return restored;
    }

    internal void Update(JsonObject snapshot, bool clone = true)
    {
        if (Current is null) return;
        Current["state"] = clone || snapshot.Parent is not null ? snapshot.DeepClone() : snapshot;
        Current["updated_at"] = DateTimeOffset.UtcNow.ToString("O");
    }

    internal void Track(JsonObject record) => AppendEvent(record.DeepClone());

    /// <summary>Appends a freshly constructed event record without redundant DeepClone overhead.</summary>
    internal void TrackOwned(JsonObject record) =>
        AppendEvent(record.Parent is not null ? record.DeepClone() : record);

    private void AppendEvent(JsonNode record)
    {
        if (Current is null) return;
        var events = Current["events"] as JsonArray ?? new JsonArray();
        Current["events"] = events;
        events.Add(record);
        while (events.Count > MaxEvents)
        {
            events.RemoveAt(0);
            Current["dropped_events"] = (Current["dropped_events"]?.GetValue<int>() ?? 0) + 1;
        }
    }

    internal void Persist()
    {
        QueuePersist().GetAwaiter().GetResult();
        lock (_writeGate)
        {
            if (_writeFailure is { } failure) throw new IOException("Unable to persist the local report journal.", failure);
        }
    }

    internal Task QueuePersist()
    {
        // Serialize structural JSON once on the caller thread without cloning 50k+ JsonNodes.
        // The worker never reads game/Godot objects, and superseded pending writes coalesce.
        if (Current is null) return Task.CompletedTask;
        string frozenJson = Current.ToJsonString();
        return EnqueueWrite(currentJson: frozenJson, archiveJson: null);
    }

    internal Task ArchiveAsync()
    {
        if (Current is null) return Task.CompletedTask;
        string frozenJson = Current.ToJsonString();
        return EnqueueWrite(currentJson: frozenJson, archiveJson: frozenJson);
    }

    internal async Task FlushPendingWritesAsync(int timeoutMs = 1500)
    {
        Task pending;
        lock (_writeGate)
        {
            pending = _writeTask;
        }
        if (pending.IsCompleted) return;
        try
        {
            await pending
                .WaitAsync(TimeSpan.FromMilliseconds(Math.Clamp(timeoutMs, 50, 15_000)))
                .ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // Bounded barrier: never stall caller indefinitely on slow disks.
        }
    }

    private Task EnqueueWrite(string? currentJson, string? archiveJson)
    {
        lock (_writeGate)
        {
            if (archiveJson is not null)
            {
                _pendingArchiveWrite = archiveJson;
            }
            if (currentJson is not null)
            {
                _pendingCurrentWrite = currentJson;
            }
            if (!_writing && (_pendingArchiveWrite is not null || _pendingCurrentWrite is not null))
            {
                _writing = true;
                try
                {
                    _writeTask = Task.Run(WritePending);
                }
                catch (Exception ex)
                {
                    _writing = false;
                    _writeFailure = ex;
                    throw;
                }
            }
            return _writeTask;
        }
    }

    private void WritePending()
    {
        bool released = false;
        try
        {
            while (true)
            {
                string? archiveJson = null;
                string? currentJson = null;
                lock (_writeGate)
                {
                    if (_pendingArchiveWrite is not null)
                    {
                        archiveJson = _pendingArchiveWrite;
                        _pendingArchiveWrite = null;
                    }
                    else if (_pendingCurrentWrite is not null)
                    {
                        currentJson = _pendingCurrentWrite;
                        _pendingCurrentWrite = null;
                    }
                    else
                    {
                        _writing = false;
                        released = true;
                        return;
                    }
                }
                try
                {
                    if (archiveJson is not null)
                    {
                        WriteAtomic(LastRunPath, archiveJson);
                    }
                    else if (currentJson is not null)
                    {
                        WriteAtomic(CurrentPath, currentJson);
                    }
                    lock (_writeGate) _writeFailure = null;
                }
                catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
                {
                    lock (_writeGate) _writeFailure = failure;
                }
            }
        }
        catch (Exception ex)
        {
            lock (_writeGate) _writeFailure = ex;
            throw;
        }
        finally
        {
            if (!released)
            {
                lock (_writeGate) _writing = false;
            }
        }
    }

    internal void Archive()
    {
        if (Current is null) return;
        ArchiveAsync().GetAwaiter().GetResult();
        lock (_writeGate)
        {
            if (_writeFailure is { } failure) throw new IOException("Unable to archive the local report journal.", failure);
        }
    }

    internal JsonObject JournalForUpload()
    {
        var journal = (JsonObject)(Current?.DeepClone()
            ?? ReadObject(CurrentPath)
            ?? ReadObject(LastRunPath)
            ?? new JsonObject { ["schema"] = SchemaVersion, ["events"] = new JsonArray(), ["state"] = null });
        journal.Remove("local_run_key");
        journal["schema"] = SchemaVersion;
        journal["schema_version"] = SchemaVersion;
        if (journal["events"] is not JsonArray) journal["events"] = new JsonArray();
        return journal;
    }
}

internal sealed record ReportSubmission(bool Success, string? ReportId, string Reason, int Pending);

/// <summary>Each explicit submission has an independent, immutable retry body and ID.</summary>
internal sealed class BugReportOutbox(string directory, HttpClient client, Uri endpoint, Action<string>? warn = null)
{
    internal const int MaxBytes = 1_200_000;
    internal const int MaxLocalReportFiles = 100;
    internal static Action<string, string, string, string, string, string>? OnReportUploaded { get; set; }
    private readonly SemaphoreSlim _sending = new(1);
    private string PendingDir => Path.Combine(directory, "pending");
    private string ReportsDir => Path.Combine(directory, "reports");
    internal int PendingCount => GetPendingCountSafe();

    internal int GetPendingCountSafe()
    {
        try
        {
            return Directory.Exists(PendingDir) ? Directory.GetFiles(PendingDir, "*.json").Length : 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return 0;
        }
    }

    private void Warn(string message)
    {
        if (warn is not null)
            warn(message);
        else
            System.Diagnostics.Trace.TraceWarning(message);
    }

    private void PruneOldReports()
    {
        try
        {
            if (!Directory.Exists(ReportsDir))
                return;
            string[] files = Directory.GetFiles(ReportsDir, "*.json");
            if (files.Length <= MaxLocalReportFiles)
                return;
            var ordered = files
                .Select(path => (Path: path, Timestamp: File.GetLastWriteTimeUtc(path)))
                .OrderBy(entry => entry.Timestamp)
                .ThenBy(entry => entry.Path, StringComparer.Ordinal)
                .ToArray();
            int toDelete = ordered.Length - MaxLocalReportFiles;
            for (int i = 0; i < toDelete; i++)
            {
                string victim = ordered[i].Path;
                try
                {
                    File.Delete(victim);
                    string backup = victim + ".backup";
                    if (File.Exists(backup))
                        File.Delete(backup);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Warn($"[Things BugReport] Failed to prune old report {Path.GetFileName(victim)}: {ex.Message}");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Warn($"[Things BugReport] Failed to enumerate reports directory for pruning: {ex.Message}");
        }
    }

    internal string Enqueue(JsonObject journal, string description)
    {
        string trimmed = description.Trim();
        string normalized = trimmed[..Math.Min(4000, trimmed.Length)];
        string[] pending = Directory.Exists(PendingDir) ? Directory.GetFiles(PendingDir, "*.json") : [];
        if (pending.Length > 0)
        {
            byte[] expected = Encoding.UTF8.GetBytes(normalized);
            // Enqueue creates immutable files. Only recovery copies already on disk need a full fallback read.
            var backups = Directory.EnumerateFiles(PendingDir, "*.json.backup")
                .Select(path => path[..^".backup".Length]).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (string file in pending)
            {
                if (!backups.Contains(file) && HasDifferentDescription(file, expected)) continue;
                var prior = ReadPending(file);
                if (prior?["description"]?.GetValue<string>() == normalized
                    && prior["run"]?["client_run_id"]?.GetValue<string>() == journal["client_run_id"]?.GetValue<string>())
                {
                    return prior["client_report_id"]!.GetValue<string>();
                }
            }
        }

        string id = Guid.NewGuid().ToString("N");
        var runCopy = (JsonObject)journal.DeepClone();
        runCopy["schema"] = BugReportStore.SchemaVersion;
        runCopy["schema_version"] = BugReportStore.SchemaVersion;
        if (runCopy["events"] is not JsonArray) runCopy["events"] = new JsonArray();

        var payload = new JsonObject
        {
            ["schema"] = BugReportStore.SchemaVersion,
            ["schema_version"] = BugReportStore.SchemaVersion,
            ["source"] = "sts2_things",
            ["client_report_id"] = id,
            ["reported_at"] = DateTimeOffset.UtcNow.ToString("O"),
            ["description"] = trimmed,
            ["run"] = runCopy,
        };

        string complete = payload.ToJsonString();
        // Always preserve the full description/evidence before applying wire-size limits.
        BugReportStore.WriteAtomic(Path.Combine(ReportsDir, id + ".json"), complete);
        PruneOldReports();

        payload["description"] = normalized;
        if (trimmed.Length > 4000) payload["description_truncated"] = true;
        Reduce(payload);
        BugReportStore.WriteAtomic(Path.Combine(PendingDir, id + ".json"), payload.ToJsonString());
        return id;
    }

    // Current wire files put the description before the potentially large run payload.
    // A positive match, an older layout, or a recovery copy still uses the complete reader.
    private static bool HasDifferentDescription(string file, ReadOnlySpan<byte> expected)
    {
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, bufferSize: 1);
            Span<byte> prefix = stackalloc byte[4096];
            int length = stream.ReadAtLeast(prefix, prefix.Length, throwOnEndOfStream: false);
            var span = prefix[..length];
            if (span.Length >= 3 && span[0] == 0xEF && span[1] == 0xBB && span[2] == 0xBF)
                span = span[3..];
            var reader = new Utf8JsonReader(span, isFinalBlock: false, state: default);
            while (reader.Read())
            {
                if (reader.CurrentDepth != 1 || reader.TokenType != JsonTokenType.PropertyName) continue;
                if (reader.ValueTextEquals("run"u8)) return false;
                if (reader.ValueTextEquals("description"u8))
                    return reader.Read() && reader.TokenType == JsonTokenType.String
                        && !reader.ValueTextEquals(expected);
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException) { }
        return false;
    }

    /// <summary>
    /// Saves a complete local diagnostic bundle without enqueuing a duplicate network upload.
    /// Used by the 5-minute duplicate F2 submission guard.
    /// </summary>
    internal string SaveLocalOnly(JsonObject journal, string description, string reason, string? priorReportId = null)
    {
        string id = Guid.NewGuid().ToString("N");
        var runCopy = (JsonObject)journal.DeepClone();
        runCopy["schema"] = BugReportStore.SchemaVersion;
        runCopy["schema_version"] = BugReportStore.SchemaVersion;
        if (runCopy["events"] is not JsonArray) runCopy["events"] = new JsonArray();

        var payload = new JsonObject
        {
            ["schema"] = BugReportStore.SchemaVersion,
            ["schema_version"] = BugReportStore.SchemaVersion,
            ["source"] = "sts2_things",
            ["client_report_id"] = id,
            ["reported_at"] = DateTimeOffset.UtcNow.ToString("O"),
            ["description"] = description.Trim(),
            ["local_only"] = true,
            ["local_only_reason"] = reason,
            ["duplicate_of_report_id"] = priorReportId,
            ["run"] = runCopy,
        };
        BugReportStore.WriteAtomic(Path.Combine(ReportsDir, id + ".local.json"), payload.ToJsonString());
        PruneOldReports();
        return id;
    }

    private static JsonObject? ReadPending(string path)
    {
        try
        {
            return BugReportStore.ReadObject(path);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool ExceedsWireBudget(JsonObject payload) =>
        BugReportSchemaV4.ExceedsJsonNodeLimit(payload, 55_000)
        || Encoding.UTF8.GetByteCount(payload.ToJsonString()) > MaxBytes;

    private static void RemoveLeadingItems(JsonArray array, int count)
    {
        if (count <= 0 || array.Count == 0) return;
        int actual = Math.Min(count, array.Count);
        if (actual >= array.Count)
        {
            array.Clear();
            return;
        }
        if (actual < 16)
        {
            for (int i = 0; i < actual; i++) array.RemoveAt(0);
            return;
        }
        int keepCount = array.Count - actual;
        var kept = new JsonNode?[keepCount];
        for (int i = 0; i < keepCount; i++)
        {
            kept[i] = array[actual + i];
        }
        array.Clear();
        for (int i = 0; i < kept.Length; i++)
        {
            array.Add(kept[i]);
        }
    }

    private static void RemoveLeadingEvents(JsonObject run, JsonArray events, int count)
    {
        if (count <= 0 || events.Count == 0) return;
        int actual = Math.Min(count, events.Count);
        RemoveLeadingItems(events, actual);
        run["dropped_events"] = (run["dropped_events"]?.GetValue<int>() ?? 0) + actual;
    }

    private static void Reduce(JsonObject payload)
    {
        var run = (JsonObject)payload["run"]!;
        bool clamped = BugReportSchemaV4.EnforceBoundedTree(payload);
        bool exceeds = ExceedsWireBudget(payload);
        if (!clamped && !exceeds) return;

        var changes = run["upload_truncation"] as JsonArray ?? new JsonArray();
        run["upload_truncation"] = changes;
        if (clamped) changes.Add("bounded_tree_field_clamps");
        if (!exceeds) return;

        if (run["initial_state"] is JsonObject initial)
        {
            initial.Remove("route");
            initial.Remove("ui");
            changes.Add("initial_state.route/ui");
        }

        var events = run["events"] as JsonArray;
        bool droppedEvents = false;
        exceeds = ExceedsWireBudget(payload);
        while (exceeds && events is { Count: > 100 })
        {
            int excess = events.Count - 100;
            // Drop excess events in batches (halving remaining excess, minimum 25) instead of
            // 1 event per full 1.2 MB ToJsonString() + 55k-node walk.
            int drop = excess <= 25 ? excess : Math.Max(25, (excess + 1) / 2);
            RemoveLeadingEvents(run, events, drop);
            droppedEvents = true;
            exceeds = ExceedsWireBudget(payload);
        }
        if (droppedEvents) changes.Add("oldest events if needed");
        if (!exceeds) return;

        if (run["state"] is JsonObject state && state["route"] is JsonArray route)
        {
            foreach (var act in route.OfType<JsonObject>())
            {
                if (act["points"] is JsonArray points && points.Count > 15)
                {
                    RemoveLeadingItems(points, points.Count - 15);
                }
            }
            changes.Add("oldest route points");
        }

        if (ExceedsWireBudget(payload))
        {
            run.Remove("initial_state");
            if (run["state"] is JsonObject lastState) lastState.Remove("route");
            changes.Add("initial_state/full route retained in local reports file");
        }

        if (ExceedsWireBudget(payload) && run["state"] is JsonObject largeState)
        {
            // Preserve the native checkpoint and latest faults before secondary duplicate history.
            if (events is { Count: > 10 })
            {
                RemoveLeadingEvents(run, events, events.Count - 10);
            }
            foreach (var player in (largeState["players"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if (player["combat"] is JsonObject combat)
                {
                    foreach (string pile in new[] { "draw_pile", "discard_pile", "exhaust_pile", "play_pile" })
                    {
                        if (combat[pile] is JsonArray cards && cards.Count > 50)
                        {
                            combat[pile + "_total"] = cards.Count;
                            while (cards.Count > 50) cards.RemoveAt(cards.Count - 1);
                        }
                    }
                }
            }
            if (run["harmony_patches"] is JsonArray patches && patches.Count > 120)
            {
                while (patches.Count > 120) patches.RemoveAt(patches.Count - 1);
            }
            if (run["assemblies"] is JsonArray assemblies && assemblies.Count > 150)
            {
                while (assemblies.Count > 150) assemblies.RemoveAt(assemblies.Count - 1);
            }
            changes.Add("older events and oversized duplicate live piles; native checkpoint preserved");
        }

        if (ExceedsWireBudget(payload) && run["screenshot"] is JsonObject image)
        {
            image.Remove("data");
            image["available"] = false;
            image["reason"] = "upload_size_limit";
            changes.Add("screenshot retained in local reports file");
        }

        if (ExceedsWireBudget(payload) && run["combat_replay"] is JsonObject replay)
        {
            replay.Remove("data");
            replay["available"] = false;
            replay["reason"] = "upload_size_limit";
            changes.Add("combat_replay retained in local reports file");
        }

        BugReportSchemaV4.EnforceBoundedTree(payload);
    }

    internal async Task<ReportSubmission> SendAsync(string? requestedId = null)
    {
        await _sending.WaitAsync().ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(PendingDir);
            Directory.CreateDirectory(ReportsDir);
            // Migration keeps the previous version's unsent report instead of overwriting it.
            string legacy = Path.Combine(directory, "pending-report.json");
            string legacyBackup = legacy + ".backup";
            var old = BugReportStore.ReadObject(legacy);
            string? oldId = old?["client_report_id"]?.GetValue<string>();
            if (oldId is not null && System.Text.RegularExpressions.Regex.IsMatch(oldId, "^[a-fA-F0-9]{32}$"))
            {
                string target = Path.Combine(PendingDir, oldId + ".json");
                if (!File.Exists(target)) BugReportStore.WriteAtomic(target, old!.ToJsonString());
                if (File.Exists(legacyBackup)) File.Move(legacyBackup, legacyBackup + ".migrated", true);
                if (File.Exists(legacy)) File.Move(legacy, legacy + ".migrated", true);
            }

            var pending = Directory.EnumerateFiles(PendingDir, "*.json");
            var files = requestedId is null
                ? pending.OrderBy(File.GetCreationTimeUtc).ToArray()
                : pending.Where(p => Path.GetFileNameWithoutExtension(p) == requestedId).ToArray();

            string? lastId = null;
            bool skippedOversized = false;
            foreach (string file in files)
            {
                string body = File.ReadAllText(file, Encoding.UTF8);
                string backup = file + ".backup";
                string reportName = Path.GetFileNameWithoutExtension(file);
                if (File.Exists(backup) && BugReportStore.ParseObject(body) is null)
                {
                    string recovered = File.ReadAllText(backup, Encoding.UTF8);
                    if (BugReportStore.ParseObject(recovered)?["client_report_id"] is JsonValue idVal &&
                        idVal.TryGetValue<string>(out string? recoveredId) &&
                        string.Equals(recoveredId, reportName, StringComparison.OrdinalIgnoreCase))
                    {
                        BugReportStore.WriteAtomic(file, recovered);
                        body = recovered;
                    }
                }
                int byteCount = Encoding.UTF8.GetByteCount(body);
                if (byteCount > MaxBytes)
                {
                    skippedOversized = true;
                    string archivedOversized = Path.Combine(ReportsDir, reportName + ".oversized.json");
                    try
                    {
                        File.Move(file, archivedOversized, true);
                        DeleteBackupQuietly(backup);
                        PruneOldReports();
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        Warn($"[Things BugReport] Failed to quarantine oversized pending report {reportName} ({byteCount} bytes): {ex.Message}");
                    }
                    Warn($"[Things BugReport] Skipping oversized pending report {reportName} ({byteCount} > {MaxBytes} bytes) to avoid head-of-line blocking.");
                    continue;
                }
                try
                {
                    using var content = new StringContent(body, Encoding.UTF8, "application/json");
                    using var response = await client.PostAsync(endpoint, content).ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        return new(false, null, "http_" + (int)response.StatusCode, PendingCount);
                    }
                    string receiptText = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var receipt = JsonNode.Parse(receiptText) as JsonObject;
                    string? reportId = receipt?["report_id"]?.GetValue<string>();
                    if (receipt?["ok"]?.GetValue<bool>() != true || !Guid.TryParseExact(reportId, "D", out _))
                    {
                        return new(false, null, "invalid_receipt", PendingCount);
                    }
                    BugReportStore.WriteAtomic(Path.Combine(directory, "last-receipt.json"), receiptText);
                    NotifyUploadedQuietly(reportName, reportId!, body);
                    File.Move(file, Path.Combine(ReportsDir, reportName + ".sent.json"), true);
                    DeleteBackupQuietly(backup);
                    PruneOldReports();
                    lastId = reportId;
                }
                catch (HttpRequestException)
                {
                    return new(false, null, "network_error", PendingCount);
                }
                catch (TaskCanceledException)
                {
                    return new(false, null, "timeout", PendingCount);
                }
                catch (JsonException)
                {
                    return new(false, null, "invalid_receipt", PendingCount);
                }
                catch (InvalidOperationException)
                {
                    return new(false, null, "invalid_receipt", PendingCount);
                }
            }
            if (lastId is not null)
                return new(true, lastId, "uploaded", PendingCount);
            if (skippedOversized)
                return new(false, null, "too_large_saved_locally", PendingCount);
            return new(true, null, "nothing_pending", PendingCount);
        }
        finally
        {
            _sending.Release();
        }
    }

    private void NotifyUploadedQuietly(string reportName, string reportId, string body)
    {
        var callback = OnReportUploaded;
        if (callback is null) return;
        try
        {
            JsonObject? parsed = BugReportStore.ParseObject(body);
            string clientReportId = parsed?["client_report_id"] is JsonValue idVal
                && idVal.TryGetValue<string>(out string? parsedId)
                && !string.IsNullOrWhiteSpace(parsedId)
                ? parsedId.Trim()
                : reportName;
            string description = parsed?["description"] is JsonValue descVal
                && descVal.TryGetValue<string>(out string? parsedDesc)
                && parsedDesc is not null
                ? parsedDesc
                : string.Empty;
            string modVersion = parsed?["run"]?["mod_version"] is JsonValue verVal
                && verVal.TryGetValue<string>(out string? parsedVer)
                && !string.IsNullOrWhiteSpace(parsedVer)
                ? parsedVer.Trim()
                : string.Empty;
            string submittedAtUtc = DateTimeOffset.UtcNow.ToString("O");
            callback(directory, clientReportId, reportId, description, modVersion, submittedAtUtc);
        }
        catch (Exception)
        {
            // Best-effort tracking must never fail or interrupt a completed bug report upload.
        }
    }

    private static void DeleteBackupQuietly(string backupPath)
    {
        try
        {
            if (File.Exists(backupPath)) File.Delete(backupPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
