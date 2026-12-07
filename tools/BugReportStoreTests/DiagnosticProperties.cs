using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using STS2_Things.Diagnostics;

static partial class Tests
{
    private static async Task DiagnosticProperties(string root)
    {
        foreach (string key in new[] { "PASSWORD", "api-key", "Access_Token", "clientSecret", "cookie", "private_key" })
        foreach (string value in new[] { "", "with spaces", "a\"b", @"a\b", "提示\nnext", "ends\\" })
        {
            var input = new JsonObject { [key] = value, ["status"] = "ready" };
            var result = JsonNode.Parse(LogSanitizer.Scrub(input.ToJsonString()))!.AsObject();
            Check(result[key]!.GetValue<string>() == "<REDACTED>" && (string?)result["status"] == "ready",
                $"quoted credential property failed for {key}, {JsonSerializer.Serialize(value)}");
        }

        var random = new Random(11401);
        string[] tokens = ["", " alpha", "beta ", "\t", "雪", "gamma"];
        string Dump() => string.Join(random.Next(2) == 0 ? "\r\n" : "\n",
            Enumerable.Range(0, random.Next(9)).Select(_ => tokens[random.Next(tokens.Length)]));
        for (int i = 0; i < 256; i++)
        {
            string left = Dump(), right = Dump();
            int limit = random.Next(-2, 11);
            var a = left.Split('\n');
            var b = right.Split('\n');
            var expected = new List<string>();
            for (int n = 0; n < Math.Max(a.Length, b.Length); n++)
            {
                string x = n < a.Length ? a[n].Trim() : "<missing>";
                string y = n < b.Length ? b[n].Trim() : "<missing>";
                if (x != y) expected.Add($"L{n + 1}: local=[{x}] vs remote=[{y}]");
            }
            Check(BugReportSchemaV4.DiffStateDumps(left, right, limit)
                .SequenceEqual(expected.Take(Math.Clamp(limit, 1, 500))), $"diff property seed=11401 sample={i}");
        }

        const string good = """{"generation":1}""";
        string archive = Path.Combine(root, "recovery.json");
        foreach (string primary in new[] { "null", "[]", "[1]", "42", "true", "\"text\"", "{invalid}", "{\"x\":}" })
        {
            File.WriteAllText(archive + ".backup", good);
            File.WriteAllText(archive, primary);
            Check((int?)BugReportStore.ReadObject(archive)?["generation"] == 1, $"read recovery: {primary}");
            BugReportStore.WriteAtomic(archive, """{"generation":2}""");
            Check(File.ReadAllText(archive + ".backup") == good, $"backup rotation: {primary}");
            Check((int?)BugReportStore.ReadObject(archive)?["generation"] == 2, "new primary wins");
        }
        BugReportStore.WriteAtomic(archive, "{}");
        Check((int?)BugReportStore.ReadObject(archive + ".backup")?["generation"] == 2, "rotate previous object");
        BugReportStore.WriteAtomic(archive, good);
        Check(File.ReadAllText(archive + ".backup") == "{}", "empty object remains recoverable");

        // UTF-8 BOM and UTF-16 BOM primaries must rotate cleanly into .backup without throwing or losing data.
        File.WriteAllText(archive, """{"generation":7}""", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        BugReportStore.WriteAtomic(archive, """{"generation":8}""");
        Check((int?)BugReportStore.ReadObject(archive + ".backup")?["generation"] == 7, "UTF-8 BOM primary rotates to backup");
        File.WriteAllText(archive, """{"generation":9}""", Encoding.Unicode);
        BugReportStore.WriteAtomic(archive, """{"generation":10}""");
        Check((int?)BugReportStore.ReadObject(archive + ".backup")?["generation"] == 9, "UTF-16 BOM primary rotates to backup");

        // Exclusive lock on primary must fall back to .backup instead of throwing IOException (W9 audit contract).
        string locked = Path.Combine(root, "locked.json");
        File.WriteAllText(locked + ".backup", """{"generation":42}""");
        File.WriteAllText(locked, """{"generation":99}""");
        if (OperatingSystem.IsWindows())
        {
            using var exclusive = new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            Check((int?)BugReportStore.ReadObject(locked)?["generation"] == 42, "locked primary falls back to backup");
        }

        var store = new BugReportStore(Path.Combine(root, "properties-run"));
        store.Begin("fixture", Metadata(), Snapshot("properties"));
        var journal = store.JournalForUpload();
        using var http = new HttpClient(new Transport());
        var uri = new Uri("http://127.0.0.1/report");
        int index = 0;
        foreach (string description in new[] { "  雪と虹  ", "embedded \"quote\"", "path\\escaped", new string('雪', 250), new string('x', 1700), new string('q', 4050) })
        foreach (string layout in new[] { "current", "run-first", "long-header", "recovered" })
        {
            string dir = Path.Combine(root, "layout-" + index++);
            var box = new BugReportOutbox(dir, http, uri);
            string id = box.Enqueue(journal, description);
            string path = Path.Combine(dir, "pending", id + ".json");
            var saved = JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
            if (layout == "run-first")
            {
                var run = saved["run"]; saved.Remove("run"); saved.Insert(0, "run", run);
            }
            if (layout == "long-header") saved.Insert(0, "padding", new string('h', 4500));
            File.WriteAllText(path, saved.ToJsonString());
            if (layout == "recovered")
            {
                File.Copy(path, path + ".backup");
                File.WriteAllText(path, """{"description":"other","run":""");
            }
            byte[] before = File.ReadAllBytes(path);
            Check(box.Enqueue(journal, description) == id && File.ReadAllBytes(path).SequenceEqual(before),
                $"duplicate must reuse immutable file: {layout}, length={description.Length}");
            var other = (JsonObject)journal.DeepClone();
            other["client_run_id"] = Guid.NewGuid().ToString("N");
            Check(box.Enqueue(other, description) != id, "same text in different run stays independent");
            Check(box.Enqueue(journal, "different") != id && box.PendingCount == 3, "different text stays independent");
        }

        foreach (string broken in new[] { "[]", "{incomplete", "null" })
        foreach (bool single in new[] { false, true })
        {
            string dir = Path.Combine(root, "wire-recovery-" + index++);
            var transport = new Transport();
            using var connection = new HttpClient(transport);
            var box = new BugReportOutbox(dir, connection, uri);
            string id = box.Enqueue(journal, "wire-recovery");
            string file = Path.Combine(dir, "pending", id + ".json");
            string original = File.ReadAllText(file);
            File.Copy(file, file + ".backup");
            File.WriteAllText(file, broken);
            Check((await box.SendAsync(single ? id : null)).Reason == "network_error" && box.PendingCount == 1,
                "failed recovery send remains pending");
            transport.Mode = "success";
            var ok = await box.SendAsync(single ? id : null);
            Check(ok.Success && transport.Bodies.All(b => b == original) &&
                File.ReadAllText(Path.Combine(dir, "reports", id + ".sent.json")) == original,
                "retry and archive use the recovered immutable wire body");
            Check(!File.Exists(file + ".backup"), "uploaded wire recovery deletes orphaned .backup");
        }

        // Oversized pending wire report is quarantined without head-of-line blocking, and deletes orphaned .backup (W9 contract).
        {
            string dir = Path.Combine(root, "oversized-quarantine");
            var transport = new Transport { Mode = "success" };
            using var connection = new HttpClient(transport);
            var box = new BugReportOutbox(dir, connection, uri);
            string bigId = Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(Path.Combine(dir, "pending"));
            string bigPath = Path.Combine(dir, "pending", bigId + ".json");
            string bigBody = "{\"client_report_id\":\"" + bigId + "\",\"pad\":\"" + new string('a', BugReportOutbox.MaxBytes + 128) + "\"}";
            File.WriteAllText(bigPath, bigBody);
            File.WriteAllText(bigPath + ".backup", bigBody);
            var onlyBig = await box.SendAsync(bigId);
            Check(!onlyBig.Success && onlyBig.Reason == "too_large_saved_locally" && onlyBig.Pending == 0,
                "oversized-only send returns too_large_saved_locally and empties queue");
            Check(File.Exists(Path.Combine(dir, "reports", bigId + ".oversized.json")) && !File.Exists(bigPath + ".backup"),
                "oversized report is quarantined and orphaned .backup is removed");
        }

        // PruneOldReports enforces the 100-file cap in reports/.
        {
            string dir = Path.Combine(root, "prune-cap");
            Directory.CreateDirectory(Path.Combine(dir, "reports"));
            for (int i = 0; i < 105; i++)
            {
                string f = Path.Combine(dir, "reports", $"old-{i:D3}.json");
                File.WriteAllText(f, "{}");
                File.SetLastWriteTimeUtc(f, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(i));
            }
            var box = new BugReportOutbox(dir, http, uri);
            box.SaveLocalOnly(journal, "prune-trigger", "test");
            Check(Directory.GetFiles(Path.Combine(dir, "reports"), "*.json").Length <= 100,
                "reports directory stays capped at MaxLocalReportFiles");
        }

        foreach (bool withPrimary in new[] { false, true })
        {
            string dir = Path.Combine(root, "legacy-" + index++);
            var transport = new Transport { Mode = "success" };
            using var connection = new HttpClient(transport);
            var box = new BugReportOutbox(dir, connection, uri);
            string id = box.Enqueue(journal, "legacy");
            string pending = Path.Combine(dir, "pending", id + ".json");
            string legacy = Path.Combine(dir, "pending-report.json");
            File.Move(pending, legacy + ".backup");
            if (withPrimary) File.Copy(legacy + ".backup", legacy);
            Check((await box.SendAsync()).Success && transport.Bodies.Count == 1, "legacy migration reaches receipt");
            Check((await box.SendAsync()).Reason == "nothing_pending" && transport.Bodies.Count == 1,
                "legacy backup is consumed exactly once");
        }

        for (int count = 0; count <= 5; count++)
        for (int failAt = 0; failAt <= count; failAt++)
        {
            string dir = Path.Combine(root, $"drain-{count}-{failAt}");
            var handler = new ReceiptTransport();
            using var client = new HttpClient(handler);
            var box = new BugReportOutbox(dir, client, uri);
            var original = new List<string>();
            for (int i = 0; i < count; i++) original.Add(box.Enqueue(journal, $"item-{i}"));
            // An arrival during the first request belongs to the next drain.
            string? arrived = null;
            handler.Arrive = () => arrived = box.Enqueue(journal, "later");
            handler.FailAt = failAt;
            var result = await box.SendAsync();
            int acknowledged = Math.Min(count, failAt);
            var pending = original.Where(id => File.Exists(Path.Combine(dir, "pending", id + ".json"))).ToList();
            Check(result.Pending == count - acknowledged + (count == 0 ? 0 : 1) && pending.Count == count - acknowledged,
                $"queue conservation count={count}, failAt={failAt}");
            Check(original.Except(pending).All(id => File.Exists(Path.Combine(dir, "reports", id + ".sent.json"))) &&
                (arrived is null || !handler.Seen.Contains(arrived)), "acknowledged IDs and snapshot membership");
            Check(count == 0 ? result.Reason == "nothing_pending" : result.Success == (failAt == count), "receipt outcome");
            handler.FailAt = -1;
            if (count != 0) Check((await box.SendAsync()).Success && box.PendingCount == 0, "retry eventually drains survivors");
        }
    }

    private sealed class ReceiptTransport : HttpMessageHandler
    {
        public Action? Arrive;
        public int FailAt;
        public readonly List<string> Seen = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct))!;
            if (Seen.Count == 0) Arrive?.Invoke();
            int index = Seen.Count;
            Seen.Add((string)body["client_report_id"]!);
            return index == FailAt ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) :
                new HttpResponseMessage(HttpStatusCode.Created) { Content = new StringContent(
                    """{"ok":true,"report_id":"7d360298-4763-40a4-9b12-74873832dc33"}""") };
        }
    }
}
