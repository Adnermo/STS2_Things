using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json.Nodes;
using NetHttpClient = System.Net.Http.HttpClient;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Replay;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Cards;
using STS2_Things.Diagnostics;

public partial class BugReportProbeNode : Node
{
    private static int _checks;
    private static readonly Assembly ModAssembly = typeof(NThingsStartupNotice).Assembly;
    private static readonly Type Recorder = ModAssembly.GetType("STS2_Things.Diagnostics.BugRunRecorder")!;
    private static string DirectoryPath => Path.Combine(OS.GetUserDataDir(), "mod_data/STS2_Things/bug_reports");

    public override void _Ready()
    {
        AssemblyLoadContext.Default.Resolving += ResolveRuntimeDependency;
        _ = Run();
    }

    private static object? Invoke(string method, params object?[] args) =>
        Recorder.GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, args);

    private static JsonObject Current()
    {
        // Reading the durable artifact is an explicit barrier in this probe.
        // Production event callbacks deliberately do not force per-event IO.
        Invoke("DrainRuntimeErrors");
        Recorder.GetMethod("FlushJournal", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, [true]);
        return JsonNode.Parse(File.ReadAllText(Path.Combine(DirectoryPath, "current-run.json")))!.AsObject();
    }

    private static void Check(bool test, string name)
    {
        if (!test) throw new Exception(name);
        _checks++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ProbePatchedFaultTarget()
    {
        var inner = new ArgumentException("Inner failure from 10.20.30.40:7777");
        throw new InvalidOperationException(
            "Outer failure in C:\\Users\\ProbeSecret\\SavedGames\\run.json for 76561198011111111",
            inner);
    }

    private static void ProbeHarmonyNoopPrefix() { }

    private async Task Run()
    {
        try
        {
            TestMode.TurnOnInternal();
            Check(OS.GetUserDataDir().Contains("ReportTest"), "probe uses independent user directory");
            ProjectSettings.LoadResourcePack(System.Environment.GetEnvironmentVariable("THINGS_PROBE_GAME_PCK")
                ?? "D:/Steam/steamapps/common/Slay the Spire 2/SlayTheSpire2.pck");
            InitializeModelDb();
            SaveManager.Instance.InitSettingsDataForTest();
            SaveManager.Instance.InitPrefsDataForTest();

            if (OS.GetCmdlineUserArgs().Contains("--performance"))
            {
                await VerifyRecorderPerformance();
                GetTree().Quit();
                return;
            }

            string[] userArgs = OS.GetCmdlineUserArgs();
            int previewArgIdx = Array.IndexOf(userArgs, "--render-thankyou-preview");
            if (previewArgIdx >= 0 && previewArgIdx + 1 < userArgs.Length)
            {
                await RenderThankYouPopupPreviewsAsync(userArgs[previewArgIdx + 1]);
                GetTree().Quit();
                return;
            }

            // Startup notice Schema v4 / 2.0 assertions
            Check(NThingsStartupNotice.MajorVersion == "2.0"
                && NThingsStartupNotice.NoticeAckVirtualPath == "user://STS2_Things/diagnostics/notice-ack.json",
                "startup notice uses 2.0 major-version acknowledgment path");
            bool suppressed = (bool)typeof(NThingsStartupNotice)
                .GetMethod("IsSuppressed", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null)!;
            Check(suppressed, "startup notice automatically suppressed under TestMode/headless");

            var first = await Scenario("report-first");
            Invoke("Initialize");
            var initial = Current();
            string firstId = initial["client_run_id"]!.GetValue<string>();
            Check(initial["schema"]!.GetValue<int>() == 4, "Schema v4 diagnostic journal");
            Check(initial["game_code_mvid"]!.GetValue<string>().Length == 32, "actual game code identity recorded");
            Check(initial["state"]!["local_player_index"]!.GetValue<int>() == 0, "local identity is an anonymous player slot");
            Check(initial["state"]!["rng"]?["rngs"] is JsonObject || initial["state"]!["rng"]?["counters"] is JsonObject, "full current RNG streams recorded");

            foreach (var act in first.Run.Acts) act.GenerateRooms(first.Run.Rng.UpFront, first.Run.UnlockState, false);
            var replay = ModAssembly.GetType("STS2_Things.Diagnostics.BugReplayCapture")!;
            var captureRoom = replay.GetMethod("Capture", BindingFlags.NonPublic | BindingFlags.Static)!;
            captureRoom.Invoke(null, [first.Run.CurrentRoom]);

            var checkpoint = Current()["checkpoint"]!.AsObject();
            Check(checkpoint["available"]!.GetValue<bool>(), "native pre-combat checkpoint can be captured");
            Check(checkpoint["schema"]!.GetValue<int>() == 2 && checkpoint["schema_version"]!.GetValue<int>() == 2, "checkpoint uses Schema 2");
            Check(checkpoint["entry_kind"]?.GetValue<string>() == "combat_entry"
                && checkpoint["room_type"]?.GetValue<string>() == "Monster"
                && checkpoint["encounter_id"]?.GetValue<string>() == "ENCOUNTER.SLIMES_WEAK",
                "Checkpoint Schema 2 records combat room metadata");

            using (var zipped = new MemoryStream(Convert.FromBase64String(checkpoint["data"]!.GetValue<string>())))
            using (var gzip = new System.IO.Compression.GZipStream(zipped, System.IO.Compression.CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip))
            {
                string native = reader.ReadToEnd();
                var save = JsonNode.Parse(native)!;
                Check(save["rng"]!["seed"]!.GetValue<string>() == "report-first", "checkpoint preserves original seed");
                Check(save["players"]![0]!["net_id"]!.GetValue<ulong>() == 1, "checkpoint contains portable local identity");
                Check(save["rng"]?["rngs"] is JsonObject || save["rng"]?["counters"] is JsonObject, "checkpoint contains native RNG state");
                var parsed = System.Text.Json.JsonSerializer.Deserialize(native, JsonSerializationUtility.GetTypeInfo<SerializableRun>())!;
                var restored = RunState.FromSerializable(parsed);
                var restoredRng = System.Text.Json.JsonSerializer.SerializeToNode(
                    restored.Rng.ToSerializable(),
                    JsonSerializationUtility.GetTypeInfo<MegaCrit.Sts2.Core.Saves.Runs.SerializableRunRngSet>());
                Check(JsonNode.DeepEquals(restoredRng, save["rng"]), "native load restores full RNG bits and counters exactly");
                Check(restored.Players[0].Deck.Cards.Count == first.Player.Deck.Cards.Count, "native load restores actual deck");
            }

            // Universal pre-entry room checkpoints (non-combat Event & Merchant rooms)
            var sampleEvent = ModelDb.AllEvents.First(e => e is not AncientEventModel);
            captureRoom.Invoke(null, [new EventRoom(sampleEvent)]);
            var eventCp = Current()["checkpoint"]!.AsObject();
            Check(eventCp["available"]!.GetValue<bool>()
                && eventCp["schema"]!.GetValue<int>() == 2
                && eventCp["entry_kind"]?.GetValue<string>() == "event_entry"
                && eventCp["room_type"]?.GetValue<string>() == "Event"
                && eventCp["event_id"]?.GetValue<string>() == sampleEvent.Id.ToString(),
                "Checkpoint Schema 2 captures non-combat EventRoom pre-entry save");

            captureRoom.Invoke(null, [new MerchantRoom()]);
            var merchantCp = Current()["checkpoint"]!.AsObject();
            Check(merchantCp["available"]!.GetValue<bool>()
                && merchantCp["schema"]!.GetValue<int>() == 2
                && merchantCp["entry_kind"]?.GetValue<string>() == "merchant_entry"
                && merchantCp["room_type"]?.GetValue<string>() == "Shop",
                "Checkpoint Schema 2 captures non-combat MerchantRoom pre-entry save safely");

            // Native anonymized CombatReplay encoding
            var sampleReplay = new CombatReplay
            {
                version = "v2.0.0-probe",
                gitCommit = "probe",
                modelIdHash = 0x1234abcd,
                serializableRun = RunManager.Instance.ToSave(null),
            };
            var encodedReplay = (JsonObject)replay.GetMethod("EncodeCombatReplayInstance", BindingFlags.NonPublic | BindingFlags.Static)!
                .Invoke(null, [sampleReplay])!;
            Check(encodedReplay["available"]?.GetValue<bool>() == true
                && encodedReplay["format"]?.GetValue<string>() == "sts2-combat-replay"
                && encodedReplay["sha256"]?.GetValue<string>().Length == 64,
                "native anonymized CombatReplay encodes to sts2-combat-replay envelope");

            var hand = initial["state"]!["players"]![0]!["combat"]!["hand"]!.AsArray();
            Check(hand.Count == 2, "actual model hand captured");
            Check(hand[0]!["instance_id"]!.GetValue<string>() != hand[1]!["instance_id"]!.GetValue<string>(), "same-name cards have distinct IDs");
            Check(hand[0]!["energy"]!.GetValue<int>() == 3, "native temporary cost recorded");
            Check(initial["state"]!["players"]![0]!["powers"]![0]!["amount"]!.GetValue<int>() == 3, "Power amounts recorded");

            var oldExecutor = RunManager.Instance.ActionExecutor;
            var action = new PlayCardAction(first.Player.PlayerCombatState!.Hand.Cards[0], null);
            Invoke("BeforeAction", action);
            Check(Current()["events"]!.AsArray().Any(e => e?["kind"]?.GetValue<string>() == "action_started"), "unfinished actions have a starting event");
            Invoke("BeforeChoice", action);
            Check(Current()["events"]!.AsArray().Any(e => e?["kind"]?.GetValue<string>() == "action_waiting_for_choice"), "waiting choice is retained before completion");

            var second = await Scenario("report-second");
            Invoke("OnStarted", second.Run);
            var current = Current();
            Check(current["client_run_id"]!.GetValue<string>() != firstId, "second run gets a distinct ID without recursive serialization");
            var previous = JsonNode.Parse(File.ReadAllText(Path.Combine(DirectoryPath, "last-run.json")))!;
            Check(previous["client_run_id"]!.GetValue<string>() == firstId, "previous run is archived correctly");
            var handler = typeof(ActionExecutor).GetField("BeforeActionExecuted", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(oldExecutor) as Delegate;
            Check(handler?.GetInvocationList().All(d => d.Method.DeclaringType != Recorder) != false, "old executor is detached");
            Check(current["initial_state"]!["seed"]!.GetValue<string>() == "report-second", "new initial snapshot belongs to second run");

            // Room/turn startup tasks run outside ActionExecutor. Exercise the actual
            // game's error logger while no action is running, just like a faulted
            // fire-and-forget combat-start task.
            Log.Error("System.MissingMethodException: Method not found: 'UInt32 MegaCrit.Sts2.Core.Runs.RunRngSet.get_Seed()'.\n"
                + "   at ExampleMod.CombatStart.BeforeHandDraw(Player player) in C:\\PrivatePlayer\\Game\\test.cs:line 42\n"
                + "Authorization: Bearer PRIVATE_TEST_CREDENTIAL\nSteamId: 76561199999999999");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Invoke("PollFailedAction");
            var faults = Current()["events"]!.AsArray().Where(e => e?["kind"]?.GetValue<string>() == "runtime_error").ToArray();
            Check(faults.Length == 1, "startup error outside action queue must be recorded");
            string serialized = faults[0]!.ToJsonString();
            Check(serialized.Contains("MissingMethodException") && serialized.Contains("ExampleMod.CombatStart.BeforeHandDraw"), "fault type and useful frames retained");
            Check(!serialized.Contains("PrivatePlayer") && !serialized.Contains("PRIVATE_TEST_CREDENTIAL") && !serialized.Contains("76561199999999999"), "paths, auth and Steam identity excluded");
            Check(faults[0]?["detail"]?["member"]?.GetValue<string>()?.Contains("get_Seed") == true, "missing API signature retained");

            GD.PushError("System.InvalidOperationException: private engine error\n at ExampleSkin.Orb.UpdateVisuals() in C:\\PrivatePlayer\\skin.cs:line 9");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Invoke("PollFailedAction");
            Check(Current()["events"]!.AsArray().Any(e => e?["kind"]?.GetValue<string>() == "runtime_error" && e?["detail"]?["type"]?.GetValue<string>() == "System.InvalidOperationException"), "native Godot errors also recorded");

            try
            {
                await MegaCrit.Sts2.Core.Helpers.TaskHelper.RunSafely(Task.FromException(new MissingMethodException("Method not found: 'Example.Mod.Draw()'.")));
            }
            catch (MissingMethodException)
            {
                // Expected probe exception.
            }
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Invoke("PollFailedAction");
            Check(Current()["runtime_faults"]!.AsArray().Any(e => e?["member"]?.GetValue<string>() == "Example.Mod.Draw()"), "real native fire-and-forget task fault reaches runtime_faults");

            // Scrubbed real exception chain + Harmony patch owner attribution + awaited fingerprints + assemblies MVID + desync
            var probeHarmony = new Harmony("things.probe.harmony.owner");
            try
            {
                probeHarmony.Patch(
                    AccessTools.Method(typeof(BugReportProbeNode), nameof(ProbePatchedFaultTarget)),
                    prefix: new HarmonyMethod(typeof(BugReportProbeNode), nameof(ProbeHarmonyNoopPrefix)));

                Exception? capturedEx = null;
                try { ProbePatchedFaultTarget(); }
                catch (Exception ex) { capturedEx = ex; }

                ModAssembly.GetType("STS2_Things.Diagnostics.BugRuntimeFaults")!
                    .GetMethod("CaptureException", BindingFlags.NonPublic | BindingFlags.Static)!
                    .Invoke(null, [capturedEx, 0]);
                Invoke("PollFailedAction");

                var runtimeFaults = Current()["runtime_faults"]!.AsArray();
                var chainRecord = runtimeFaults.OfType<JsonObject>().FirstOrDefault(f =>
                    f["message"]?.GetValue<string>()?.Contains("<USER_HOME>/SavedGames/run.json") == true);
                Check(chainRecord is not null, "real Exception message preserved with <USER_HOME>/ scrubbing");
                Check(!chainRecord!.ToJsonString().Contains("ProbeSecret") && !chainRecord.ToJsonString().Contains("76561198011111111"),
                    "user home directory name and SteamID scrubbed from Exception chain");
                Check(chainRecord["inner_exceptions"] is JsonArray inners && inners.Count == 1
                    && inners[0]?["message"]?.GetValue<string>()?.Contains("<IP_ADDR>") == true,
                    "InnerException message preserved with IPv4 scrubbing");
                Check(chainRecord["harmony_owners"] is JsonArray hOwners
                    && hOwners.Select(o => o?.GetValue<string>()).Contains("things.probe.harmony.owner"),
                    "Harmony owner attributed on patched stack frame");

                // LogSanitizer res:// / user:// / https:// URI preservation regression (must not mangle res:// into re<LOCAL_PATH>)
                MethodInfo scrubMethod = ModAssembly.GetType("STS2_Things.Diagnostics.LogSanitizer", throwOnError: true)!
                    .GetMethod("Scrub", BindingFlags.NonPublic | BindingFlags.Static)!;
                string scrubbedRes = (string)scrubMethod.Invoke(null,
                    ["ResourceFormatImporter::load - res://scenes/creature_visuals/soul_roes.tscn:1", 2000])!;
                Check(scrubbedRes.Contains("res://scenes/creature_visuals/soul_roes.tscn:1", StringComparison.Ordinal)
                    && !scrubbedRes.Contains("re<LOCAL_PATH>", StringComparison.Ordinal),
                    "LogSanitizer preserves res:// resource paths without mangling into re<LOCAL_PATH>");
                string scrubbedMixed = (string)scrubMethod.Invoke(null,
                    ["user://mod_configs/STS2_Things.cfg https://example.com/cb?token=secret_tok C:\\Users\\Alice\\foo.txt D:\\Private\\bar.cs E:/secret/baz.txt", 2000])!;
                Check(scrubbedMixed.Contains("user://mod_configs/STS2_Things.cfg", StringComparison.Ordinal)
                    && scrubbedMixed.Contains("https://example.com/cb?token=<REDACTED>", StringComparison.Ordinal)
                    && scrubbedMixed.Contains("<USER_HOME>/foo.txt", StringComparison.Ordinal)
                    && scrubbedMixed.Contains("<LOCAL_PATH>/bar.cs", StringComparison.Ordinal)
                    && scrubbedMixed.Contains("<LOCAL_PATH>/baz.txt", StringComparison.Ordinal)
                    && !scrubbedMixed.Contains("Alice", StringComparison.Ordinal)
                    && !scrubbedMixed.Contains("Private", StringComparison.Ordinal)
                    && !scrubbedMixed.Contains("secret_tok", StringComparison.Ordinal),
                    "LogSanitizer preserves URI schemes while still scrubbing Windows drive paths and tokens");

                // Multiplayer state divergence capture
                var localNetState = NetFullCombatState.FromRun(second.Run, null);
                second.Player.Creature.SetCurrentHpInternal(41);
                var remoteNetState = NetFullCombatState.FromRun(second.Run, null);
                second.Player.Creature.SetCurrentHpInternal(70);
                Recorder.GetMethod("RecordStateDivergence", BindingFlags.NonPublic | BindingFlags.Static)!
                    .Invoke(null, [localNetState, remoteNetState, (uint?)9u, "ProbeDivergenceTest", (uint?)0x11112222u, (uint?)0x33334444u]);
                var desyncObj = Current()["desync"]?.AsObject();
                Check(desyncObj?["detected"]?.GetValue<bool>() == true
                    && (desyncObj["field_diffs"] as JsonArray)?.Count > 0,
                    "multiplayer state divergence recorded with field diffs");

                // Delayed StateDiverged alignment regression (4c3a87a4):
                // Match remoteState against RecentChecksums by (lastExecutedActionId, lastExecutedHookId)
                // or turn/phase boundary instead of blindly diffing against RecentChecksums[^1].
                MethodInfo onChecksumGenerated = Recorder.GetMethod("OnChecksumGenerated", BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo handleNativeDiverged = Recorder.GetMethod("HandleNativeStateDiverged", BindingFlags.NonPublic | BindingFlags.Static)!;
                FieldInfo recentChecksumsField = Recorder.GetField("RecentChecksums", BindingFlags.NonPublic | BindingFlags.Static)!;
                var recentList = (System.Collections.IList)recentChecksumsField.GetValue(null)!;
                recentList.Clear();

                // Case 1: action-bound match (action 32 CARD.OPTIMISM already followed locally by action 33 CARD.BRACE)
                var localAction32 = NetFullCombatState.FromRun(second.Run, null);
                localAction32.lastExecutedActionId = 32u;
                localAction32.lastExecutedHookId = null;

                second.Player.Creature.SetCurrentHpInternal(55);
                var localAction33 = NetFullCombatState.FromRun(second.Run, null);
                localAction33.lastExecutedActionId = 33u;
                localAction33.lastExecutedHookId = null;

                second.Player.Creature.SetCurrentHpInternal(63);
                var remoteAction32 = NetFullCombatState.FromRun(second.Run, null);
                remoteAction32.lastExecutedActionId = 32u;
                remoteAction32.lastExecutedHookId = null;
                second.Player.Creature.SetCurrentHpInternal(70);

                onChecksumGenerated.Invoke(null, [new NetChecksumData { id = 27u, checksum = 0xF3D126DCu }, "finished action execution PlayCardAction card: CARD.OPTIMISM", localAction32]);
                onChecksumGenerated.Invoke(null, [new NetChecksumData { id = 28u, checksum = 0xAA001122u }, "finished action execution PlayCardAction card: CARD.BRACE", localAction33]);
                handleNativeDiverged.Invoke(null, [remoteAction32]);

                var alignedDesync = Current()["desync"]?.AsObject();
                var alignedDiffs = alignedDesync?["field_diffs"]?.AsArray();
                Check(alignedDesync?["state_id"]?.GetValue<uint>() == 27u
                    && alignedDesync["context"]?.GetValue<string>()?.Contains("CARD.OPTIMISM", StringComparison.Ordinal) == true
                    && alignedDesync["context"]?.GetValue<string>()?.Contains("CARD.BRACE", StringComparison.Ordinal) != true,
                    "delayed HandleNativeStateDiverged aligns to matching lastExecutedActionId (state_id=27 CARD.OPTIMISM, not latest state_id=28 CARD.BRACE)");
                Check(alignedDiffs != null
                    && alignedDiffs.Count > 0
                    && !alignedDiffs.ToJsonString().Contains("Last executed action ID", StringComparison.Ordinal),
                    "aligned action-bound divergence diff contains real state diff without spurious Last executed action ID mismatch");

                // Case 2: turn/phase-boundary match (lastExecutedActionId == null)
                recentList.Clear();
                var localTurn1 = NetFullCombatState.FromRun(second.Run, null);
                localTurn1.lastExecutedActionId = null;
                localTurn1.lastExecutedHookId = null;
                if (localTurn1.Players.Count > 0)
                {
                    var p0 = localTurn1.Players[0];
                    p0.turnNumber = 1;
                    p0.phase = PlayerTurnPhase.Play;
                    localTurn1.Players[0] = p0;
                }

                var localTurn2 = NetFullCombatState.FromRun(second.Run, null);
                localTurn2.lastExecutedActionId = null;
                localTurn2.lastExecutedHookId = null;
                if (localTurn2.Players.Count > 0)
                {
                    var p0 = localTurn2.Players[0];
                    p0.turnNumber = 2;
                    p0.phase = PlayerTurnPhase.Play;
                    localTurn2.Players[0] = p0;
                }

                var remoteTurn1 = NetFullCombatState.FromRun(second.Run, null);
                remoteTurn1.lastExecutedActionId = null;
                remoteTurn1.lastExecutedHookId = null;
                if (remoteTurn1.Players.Count > 0)
                {
                    var p0 = remoteTurn1.Players[0];
                    p0.turnNumber = 1;
                    p0.phase = PlayerTurnPhase.Play;
                    p0.gold += 17;
                    remoteTurn1.Players[0] = p0;
                }

                onChecksumGenerated.Invoke(null, [new NetChecksumData { id = 10u, checksum = 0x10101010u }, "Turn 1 boundary", localTurn1]);
                onChecksumGenerated.Invoke(null, [new NetChecksumData { id = 11u, checksum = 0x20202020u }, "Turn 2 boundary", localTurn2]);
                handleNativeDiverged.Invoke(null, [remoteTurn1]);
                var turnAlignedDesync = Current()["desync"]?.AsObject();
                Check(turnAlignedDesync?["state_id"]?.GetValue<uint>() == 10u
                    && turnAlignedDesync["context"]?.GetValue<string>() == "Turn 1 boundary",
                    "delayed HandleNativeStateDiverged aligns turn-boundary checksums by (turnNumber, phase)");

                // Case 3: fallback to latest checksum when aged out of ring buffer
                var remoteEvicted = NetFullCombatState.FromRun(second.Run, null);
                remoteEvicted.lastExecutedActionId = 999u;
                handleNativeDiverged.Invoke(null, [remoteEvicted]);
                var fallbackDesync = Current()["desync"]?.AsObject();
                Check(fallbackDesync?["state_id"]?.GetValue<uint>() == 11u,
                    "HandleNativeStateDiverged falls back to latest local checksum when remote action is not in ring buffer");
                recentList.Clear();

                // Awaited CaptureSnapshotAsync (FlushPendingAsync + assemblies MVID + harmony_patches + Schema v4 validation)
                var snapshotTask = (Task<JsonObject>)Recorder.GetMethod("CaptureSnapshotAsync", BindingFlags.NonPublic | BindingFlags.Static)!
                    .Invoke(null, [1500])!;
                var snapshotJournal = await snapshotTask;
                Check(snapshotJournal["game_file"]?["state"]?.GetValue<string>() == "complete",
                    "CaptureSnapshotAsync awaits FlushPendingAsync so sts2.dll hash is complete");
                Check(snapshotJournal["things_files"] is JsonArray tf && tf.Count > 0
                    && tf.All(f => f?["fingerprint"]?["state"]?.GetValue<string>() == "complete"),
                    "STS2_Things.dll/pck hashes are never pending in captured snapshot");

                var assemblies = snapshotJournal["assemblies"]!.AsArray();
                var thingsAsm = assemblies.OfType<JsonObject>().FirstOrDefault(a => a["name"]?.GetValue<string>() == "STS2_Things");
                Check(thingsAsm is not null
                    && Guid.TryParseExact(thingsAsm["mvid"]?.GetValue<string>(), "D", out _)
                    && thingsAsm["sha256"]?.GetValue<string>()?.Length == 64,
                    "loaded assemblies record MVID (GUID D) and mod DLL SHA-256");

                var patches = snapshotJournal["harmony_patches"]!.AsArray();
                Check(patches.OfType<JsonObject>().Any(p =>
                    p["owners"] is JsonArray owners && owners.Select(o => o?.GetValue<string>()).Contains("things.probe.harmony.owner")),
                    "harmony_patches lists active Harmony patch targets and owners");

                var schemaValidator = ModAssembly.GetType("STS2_Things.Diagnostics.BugReportSchemaV4")!
                    .GetMethod("ValidateReportPayload", BindingFlags.NonPublic | BindingFlags.Static)!;
                var fullEnvelope = new JsonObject
                {
                    ["schema"] = 4,
                    ["source"] = "sts2_things",
                    ["client_report_id"] = Guid.NewGuid().ToString("N"),
                    ["description"] = "Native probe Schema v4 validation check",
                    ["run"] = snapshotJournal,
                };
                object?[] valArgs = [fullEnvelope, null];
                bool validEnvelope = (bool)schemaValidator.Invoke(null, valArgs)!;
                Check(validEnvelope, $"captured native Schema v4 snapshot passes Worker v2 validation ({valArgs[1]})");
            }
            finally
            {
                probeHarmony.UnpatchAll(probeHarmony.Id);
            }

            using (var image = Image.CreateEmpty(1200, 700, false, Image.Format.Rgb8))
            {
                image.Fill(Colors.CornflowerBlue);
                using var png = new MemoryStream(image.SavePngToBuffer());
                var screenshot = ModAssembly.GetType("STS2_Things.Diagnostics.BugScreenshotCapture")!
                    .GetMethod("Capture", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [png]) as JsonObject;
                Check(screenshot?["available"]?.GetValue<bool>() == true && screenshot["bytes"]!.GetValue<int>() <= 60_000, "native F2 image encodes a bounded screenshot");
                Check(screenshot!["width"]!.GetValue<int>() == 960, "F2 thumbnail preserves aspect ratio within native size limit");
            }

            foreach (string name in new[]
            {
                "ThingsFeedbackCategoryPatch",
                "ThingsFeedbackSelectionPatch",
                "ThingsFeedbackSendPatch",
                "ThingsFeedbackReceiptPatch",
                "ThingsFeedbackFailurePatch",
                "ThingsReportCombatCheckpointPatch",
                "ThingsReportPreRoomSavePatch",
                "ThingsStartupNoticePatch",
                "ThingsFixThankYouNoticePatch",
            })
            {
                Check(ModAssembly.GetType("STS2_Things.Diagnostics." + name) is not null, "shipping diagnostic patch exists: " + name);
            }

            var send = typeof(MegaCrit.Sts2.Core.Nodes.Screens.FeedbackScreen.NSendFeedbackScreen)
                .GetMethod("SendFeedback", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
#if STS2_V111_1
            Check(send.GetParameters().Length == 3, "v111.1 native F2 signature includes both owned streams");
#else
            Check(send.GetParameters().Length == 5 && send.GetParameters()[1].ParameterType == typeof(byte[]),
                "v113.1 native F2 signature carries screenshot bytes and owned FeedbackLogFiles");
#endif
            // Verify ThingsFeedbackSelectionPatch handles both v111.1 (NMegaTextEdit : TextEdit) and v113.1 (NMegaTextEdit : Control wrapper) without InvalidCastException.
            {
                var screen = new MegaCrit.Sts2.Core.Nodes.Screens.FeedbackScreen.NSendFeedbackScreen();
                var dropdown = new MegaCrit.Sts2.Core.Nodes.Screens.FeedbackScreen.NFeedbackCategoryDropdown();
                var megaInput = new MegaCrit.Sts2.Core.Nodes.GodotExtensions.NMegaTextEdit();
                TextEdit innerTextEdit;
#if STS2_V111_1
                innerTextEdit = megaInput;
#else
                innerTextEdit = new TextEdit { Name = "TextEdit" };
                megaInput.AddChild(innerTextEdit);
                megaInput.TextEdit = innerTextEdit;
#endif
                innerTextEdit.PlaceholderText = "ORIGINAL_PLACEHOLDER";
                bool textChangedEmitted = false;
                innerTextEdit.Connect(TextEdit.SignalName.TextChanged, Callable.From(() => textChangedEmitted = true));

                screen.AddChild(megaInput);
                screen.AddChild(dropdown);
                typeof(MegaCrit.Sts2.Core.Nodes.Screens.FeedbackScreen.NSendFeedbackScreen)
                    .GetField("_descriptionInput", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(screen, megaInput);
                typeof(MegaCrit.Sts2.Core.Nodes.Screens.FeedbackScreen.NFeedbackCategoryDropdown)
                    .GetField("_categories", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(dropdown, new[] { "bug", "things_bug", "things_bug_retry" });
                var currentIdxField = typeof(MegaCrit.Sts2.Core.Nodes.Screens.FeedbackScreen.NFeedbackCategoryDropdown)
                    .GetField("_currentCategoryIndex", BindingFlags.Instance | BindingFlags.NonPublic)!;
                var postfix = ModAssembly.GetType("STS2_Things.Diagnostics.ThingsFeedbackSelectionPatch")!
                    .GetMethod("Postfix", BindingFlags.Static | BindingFlags.NonPublic)!;

                currentIdxField.SetValue(dropdown, 1); // things_bug
                postfix.Invoke(null, [dropdown]);
                Check(innerTextEdit.PlaceholderText != "ORIGINAL_PLACEHOLDER", "selecting things_bug updates feedback placeholder without cast error");

                currentIdxField.SetValue(dropdown, 0); // bug
                postfix.Invoke(null, [dropdown]);
                Check(innerTextEdit.PlaceholderText == "ORIGINAL_PLACEHOLDER", "switching back to vanilla category restores original placeholder");

                currentIdxField.SetValue(dropdown, 2); // things_bug_retry
                postfix.Invoke(null, [dropdown]);
                Check(innerTextEdit.Text == "Retry pending Things reports" && textChangedEmitted,
                    "selecting things_bug_retry populates text and emits TextChanged on inner TextEdit");

                textChangedEmitted = false;
                currentIdxField.SetValue(dropdown, 1); // switch back to things_bug
                postfix.Invoke(null, [dropdown]);
                Check(innerTextEdit.Text == string.Empty && textChangedEmitted,
                    "switching from things_bug_retry back to things_bug clears auto-filled retry text");

                currentIdxField.SetValue(dropdown, 2); // things_bug_retry again
                postfix.Invoke(null, [dropdown]);
                textChangedEmitted = false;
                currentIdxField.SetValue(dropdown, 0); // switch to vanilla bug
                postfix.Invoke(null, [dropdown]);
                Check(innerTextEdit.Text == string.Empty && textChangedEmitted,
                    "switching from things_bug_retry to vanilla category clears auto-filled retry text");

                innerTextEdit.Text = "user typed description";
                currentIdxField.SetValue(dropdown, 2); // things_bug_retry with user text
                postfix.Invoke(null, [dropdown]);
                currentIdxField.SetValue(dropdown, 1); // switch back to things_bug
                postfix.Invoke(null, [dropdown]);
                Check(innerTextEdit.Text == "user typed description",
                    "switching away from things_bug_retry preserves user-typed description text");

                screen.Free();
            }

            await VerifyBugFixThankYouNotificationsAsync();

            Invoke("DetachExecutor");
            DeactivateSyntheticCombat();
            GD.Print($"BugReport native probe: PASS ({_checks} assertions)");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }

    private static async Task<(RunState Run, Player Player)> Scenario(string seed)
    {
        DeactivateSyntheticCombat();
        var player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
        var run = ProbeRuntimeApi.CreateForNewRun(
            [player],
            ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList(),
            PerformanceModifiers(),
            GameMode.Standard,
            false,
            0,
            seed);
        RunManager.Instance.PlayerChoiceSynchronizer?.Dispose();
        RunManager.Instance.RewardsSetSynchronizer?.Dispose();
        var netService = new NetSingleplayerGameService();
        var locationBuffer = new RunLocationTargetedMessageBuffer(netService);
        typeof(RunManager).GetProperty("State", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance, netService);
        typeof(RunManager).GetProperty("RunLocationTargetedBuffer")!.SetValue(RunManager.Instance, locationBuffer);
        typeof(RunManager).GetProperty("PlayerChoiceSynchronizer")!.SetValue(RunManager.Instance, new PlayerChoiceSynchronizer(netService, run));
        typeof(RunManager).GetProperty("RewardsSetSynchronizer")!.SetValue(RunManager.Instance, new RewardsSetSynchronizer(locationBuffer, netService, run, netService.NetId));
        typeof(RunManager).GetProperty("ActionExecutor")!.SetValue(RunManager.Instance, new ActionExecutor(new ActionQueueSet([player])));
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(
            RunManager.Instance,
            typeof(AscensionManager).GetConstructor([typeof(int)]) is { } legacyAscension
                ? legacyAscension.Invoke([0])
                : typeof(AscensionManager).GetConstructor([typeof(GameMode), typeof(int)])!.Invoke([GameMode.Standard, 0]));
        foreach (var modifier in run.Modifiers) modifier.OnRunCreated(run);
        var encounter = ModelDb.AllEncounters.First(e => e.Id.Entry == "SLIMES_WEAK").ToMutable();
        var room = new CombatRoom(encounter, run);
        run.PushRoom(room);
        room.CombatState.AddPlayer(player);
        player.ResetCombatState();
        player.Creature.SetMaxHpInternal(70);
        player.Creature.SetCurrentHpInternal(70);
        encounter.GenerateMonstersWithSlots(run);
        foreach (var (monster, slot) in encounter.MonstersWithSlots)
        {
            var creature = room.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
            room.CombatState.AddCreature(creature);
            monster.SetUpForCombat();
            monster.RollMove([player.Creature]);
        }
        room.CombatState.CurrentSide = CombatSide.Player;
        ActivateSyntheticCombat(room.CombatState);
        var card = room.CombatState.CreateCard<ThingsLeechParasite>(player);
        card.EnergyCost.SetUntilPlayed(3);
        player.PlayerCombatState!.Hand.AddInternal(card, silent: true);
        player.PlayerCombatState.Hand.AddInternal(room.CombatState.CreateCard<ThingsLeechParasite>(player), silent: true);
        player.PlayerCombatState.Energy = 3;
        player.PlayerCombatState.Phase = PlayerTurnPhase.Play;
        NetCombatCardDb.Instance.StartCombat([player]);
        await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), player.Creature, 3, player.Creature, null, silent: true);
        return (run, player);
    }

    private sealed class MockStatusHttpHandler(Func<HttpRequestMessage, string, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }
        public List<string> RequestBodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            string body = request.Content is not null
                ? await request.Content.ReadAsStringAsync(cancellationToken)
                : string.Empty;
            RequestBodies.Add(body);
            return await responder(request, body, cancellationToken);
        }
    }

    private async Task VerifyBugFixThankYouNotificationsAsync()
    {
        Type inboxType = ModAssembly.GetType("STS2_Things.Diagnostics.BugReportFeedbackInbox", throwOnError: true)!;
        Type outboxType = ModAssembly.GetType("STS2_Things.Diagnostics.BugReportOutbox", throwOnError: true)!;
        Type noticeType = typeof(NThingsFixThankYouNotice);
        Type itemType = ModAssembly.GetType("STS2_Things.Diagnostics.BugFixNotificationItem", throwOnError: true)!;

        MethodInfo hasPendingMethod = inboxType.GetMethod("HasPendingTrackedReports", BindingFlags.NonPublic | BindingFlags.Static)!;
        MethodInfo recordSubmittedMethod = inboxType.GetMethod("RecordSubmitted", BindingFlags.NonPublic | BindingFlags.Static)!;
        MethodInfo checkMethod = inboxType.GetMethod("CheckForNotificationsAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
        MethodInfo ackMethod = inboxType.GetMethod("AcknowledgeNotifications", BindingFlags.NonPublic | BindingFlags.Static)!;
        MethodInfo compareVersionsMethod = inboxType.GetMethod("CompareVersions", BindingFlags.NonPublic | BindingFlags.Static)!;
        MethodInfo isCoveredMethod = inboxType.GetMethod("IsVersionCoveredByCurrent", BindingFlags.NonPublic | BindingFlags.Static)!;
        MethodInfo buildPopupMethod = noticeType.GetMethod("BuildPopupContent", BindingFlags.NonPublic | BindingFlags.Static)!;
        MethodInfo isSuppressedMethod = noticeType.GetMethod("IsSuppressed", BindingFlags.NonPublic | BindingFlags.Static)!;
        MethodInfo shouldAttachMethod = noticeType.GetMethod("ShouldAttach", BindingFlags.NonPublic | BindingFlags.Static)!;
        MethodInfo resolveStatusEndpointMethod = Recorder.GetMethod("ResolveStatusEndpoint", BindingFlags.NonPublic | BindingFlags.Static)!;

        // 0. Suppression and status endpoint override rules
        Check((bool)isSuppressedMethod.Invoke(null, null)!,
            "fix thank-you notice automatically suppressed under TestMode/headless");
        Check(!(bool)shouldAttachMethod.Invoke(null, null)!,
            "fix thank-you notice does not attach when suppressed");

        Uri directTestUri = (Uri)resolveStatusEndpointMethod.Invoke(null,
            ["C:/Temp/ReportTest", "http://127.0.0.1:18787/api/reports/status", "http://127.0.0.1:18787/api/reports"])!;
        Check(directTestUri.AbsoluteUri == "http://127.0.0.1:18787/api/reports/status",
            "StatusEndpoint honors STS2_THINGS_REPORT_STATUS_TEST_URL under ReportTest");
        Uri derivedTestUri = (Uri)resolveStatusEndpointMethod.Invoke(null,
            ["C:/Temp/ReportTest", null, "http://127.0.0.1:18787/api/reports/"])!;
        Check(derivedTestUri.AbsoluteUri == "http://127.0.0.1:18787/api/reports/status",
            "StatusEndpoint derives /status from STS2_THINGS_REPORT_TEST_URL under ReportTest");
        Uri prodFromNonTestDir = (Uri)resolveStatusEndpointMethod.Invoke(null,
            ["C:/Users/Player/AppData/Roaming/SlayTheSpire2", "http://127.0.0.1:18787/api/reports/status", null])!;
        Check(prodFromNonTestDir.AbsoluteUri == "https://reports.adnermo.online/api/reports/status",
            "StatusEndpoint ignores test override outside ReportTest user directory");
        Uri prodFromRemoteHost = (Uri)resolveStatusEndpointMethod.Invoke(null,
            ["C:/Temp/ReportTest", "https://evil.example/api/reports/status", null])!;
        Check(prodFromRemoteHost.AbsoluteUri == "https://reports.adnermo.online/api/reports/status",
            "StatusEndpoint rejects non-loopback override URL");

        // 1. Version comparator accuracy
        Check((int?)compareVersionsMethod.Invoke(null, ["3.3.1", "v3.3.1.0"]) == 0,
            "version comparator treats 3.3.1 and v3.3.1.0 as equal");
        Check((int?)compareVersionsMethod.Invoke(null, ["3.3.1", "3.3.2"]) < 0,
            "version comparator detects 3.3.1 < 3.3.2");
        Check((int?)compareVersionsMethod.Invoke(null, ["3.3.2", "3.10.0"]) < 0,
            "version comparator compares minor segment numerically (3.3.2 < 3.10.0)");
        Check((int?)compareVersionsMethod.Invoke(null, ["3.10.0", "3.3.2"]) > 0,
            "version comparator compares 3.10.0 > 3.3.2");
        Check((int?)compareVersionsMethod.Invoke(null, ["3.3.1", "3.3.1.1"]) < 0,
            "version comparator detects non-zero 4th segment (3.3.1 < 3.3.1.1)");
        Check((bool)isCoveredMethod.Invoke(null, ["3.3.1", "v3.3.1.0"])!,
            "IsVersionCoveredByCurrent returns true when current >= fixed_in_version");
        Check(!(bool)isCoveredMethod.Invoke(null, ["3.3.1", "3.3.2"])!,
            "IsVersionCoveredByCurrent returns false when current < fixed_in_version");
        Check((bool)isCoveredMethod.Invoke(null, ["3.3.1", ""])!,
            "IsVersionCoveredByCurrent returns true when fixed_in_version is empty");

        string probeRoot = Path.Combine(DirectoryPath, "fix-thank-you-probe-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(probeRoot);
        try
        {
            Uri statusUri = new("http://127.0.0.1:18787/api/reports/status");

            // 2. Q4 = B: pre-existing *.sent.json files must NOT trigger tracking or any HTTP request
            string q4Dir = Path.Combine(probeRoot, "q4-legacy");
            string legacyReportsDir = Path.Combine(q4Dir, "reports");
            Directory.CreateDirectory(legacyReportsDir);
            string legacyId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
            File.WriteAllText(
                Path.Combine(legacyReportsDir, legacyId + ".sent.json"),
                $$$"""{"schema":4,"client_report_id":"{{{legacyId}}}","description":"legacy bug","run":{"schema":4,"mod_version":"3.2.0"}}""",
                Encoding.UTF8);
            File.WriteAllText(
                Path.Combine(q4Dir, "last-receipt.json"),
                """{"ok":true,"report_id":"11111111-1111-4111-8111-111111111111"}""",
                Encoding.UTF8);

            Check(!(bool)hasPendingMethod.Invoke(null, [q4Dir])!,
                "Q4=B: pre-existing *.sent.json files do not make HasPendingTrackedReports return true");
            var zeroCallHandler = new MockStatusHttpHandler((_, _, _) =>
                throw new InvalidOperationException("HTTP request must not fire for legacy-only reports"));
            using (var zeroClient = new NetHttpClient(zeroCallHandler))
            {
                var legacyResult = await InvokeCheckAsync(checkMethod, q4Dir, zeroClient, statusUri, "3.3.1");
                Check(legacyResult.Count == 0 && zeroCallHandler.RequestCount == 0,
                    "Q4=B: CheckForNotificationsAsync makes zero HTTP requests when tracked-reports.json is absent");
            }

            // 3. BugReportOutbox.SendAsync records newly uploaded report into tracked-reports.json with sanitized single-line excerpt
            string expectedServerReportId = "22222222-2222-4222-8222-222222222222";
            var uploadHandler = new MockStatusHttpHandler((_, _, _) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = new StringContent(
                        $$"""{"ok":true,"report_id":"{{expectedServerReportId}}"}""",
                        Encoding.UTF8,
                        "application/json"),
                }));
            string uploadedClientId;
            using (var uploadClient = new NetHttpClient(uploadHandler))
            {
                object outbox = Activator.CreateInstance(
                    outboxType,
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
                    binder: null,
                    args: [q4Dir, uploadClient, new Uri("http://127.0.0.1:18787/api/reports"), null],
                    culture: null)!;
                var minimalJournal = new JsonObject
                {
                    ["schema"] = 4,
                    ["schema_version"] = 4,
                    ["client_run_id"] = Guid.NewGuid().ToString("N"),
                    ["mod_version"] = "3.3.1.0",
                    ["events"] = new JsonArray(),
                    ["state"] = new JsonObject { ["seed"] = "fix-notice-probe" },
                };
                string rawMultiLineDesc = "  [color=red]卡死[/color]\r\n第二行   超长反馈内容用来验证三十六字单行截断是否准确生效  ";
                uploadedClientId = (string)outboxType.GetMethod("Enqueue", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(outbox, [minimalJournal, rawMultiLineDesc])!;
                object sendTaskObj = outboxType.GetMethod("SendAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(outbox, [uploadedClientId])!;
                await (Task)sendTaskObj;
                object submission = sendTaskObj.GetType().GetProperty("Result")!.GetValue(sendTaskObj)!;
                Check((bool)submission.GetType().GetProperty("Success")!.GetValue(submission)!,
                    "BugReportOutbox.SendAsync succeeds against mock HttpMessageHandler");
            }

            Check((bool)hasPendingMethod.Invoke(null, [q4Dir])!,
                "BugReportOutbox.SendAsync marks newly uploaded report as pending in tracked-reports.json");
            string trackedPath = Path.Combine(q4Dir, "tracked-reports.json");
            Check(File.Exists(trackedPath), "tracked-reports.json created upon successful upload");
            JsonObject trackedDoc = JsonNode.Parse(File.ReadAllText(trackedPath, Encoding.UTF8))!.AsObject();
            JsonArray trackedReports = trackedDoc["reports"]!.AsArray();
            Check(trackedReports.Count == 1,
                "tracked-reports.json records only newly uploaded report without importing legacy *.sent.json");
            JsonObject firstTracked = trackedReports[0]!.AsObject();
            string savedExcerpt = firstTracked["description"]!.GetValue<string>();
            Check(firstTracked["client_report_id"]!.GetValue<string>() == uploadedClientId
                && firstTracked["report_id"]!.GetValue<string>() == expectedServerReportId
                && !savedExcerpt.Contains('\n') && !savedExcerpt.Contains('\r')
                && savedExcerpt.Length <= 36
                && savedExcerpt.EndsWith('…')
                && savedExcerpt.StartsWith("[color=red]卡死[/color] 第二行", StringComparison.Ordinal),
                "tracked-reports.json stores sanitized single-line excerpt <= 36 chars");

            // 4a. fixed (current >= fixed_in_version) + ack duplicate suppression + brand-new player_reply re-notifies
            string nextStatusResponse = $$"""
                {
                  "ok": true,
                  "items": [
                    {
                      "client_report_id": "{{uploadedClientId}}",
                      "report_id": "{{expectedServerReportId}}",
                      "state": "fixed",
                      "fixed_in_version": "v3.3.1.0",
                      "player_reply": "",
                      "updated_at": "2026-12-15T18:05:00Z"
                    }
                  ]
                }
                """;
            var statusHandler = new MockStatusHttpHandler((_, _, _) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(nextStatusResponse, Encoding.UTF8, "application/json"),
                }));
            using (var statusClient = new NetHttpClient(statusHandler))
            {
                var fixedCurrentItems = await InvokeCheckAsync(checkMethod, q4Dir, statusClient, statusUri, "3.3.1");
                Check(fixedCurrentItems.Count == 1,
                    "fixed (current >= fixed_in_version) produces one notification");
                Check(statusHandler.RequestBodies[^1].Contains(uploadedClientId, StringComparison.Ordinal)
                    && !statusHandler.RequestBodies[^1].Contains(legacyId, StringComparison.Ordinal),
                    "status poll sends only newly tracked client_report_id and excludes legacy *.sent.json");
                Check((string)itemType.GetProperty("State")!.GetValue(fixedCurrentItems[0])! == "fixed"
                    && (bool)itemType.GetProperty("IsFixedInCurrentVersion")!.GetValue(fixedCurrentItems[0])!
                    && (string)itemType.GetProperty("FixedInVersion")!.GetValue(fixedCurrentItems[0])! == "3.3.1",
                    "fixed-in-current notification normalizes v3.3.1.0 -> 3.3.1 and marks current coverage");

                var (zhsTitle, zhsBody, zhsConfirm) = InvokeBuildPopup(buildPopupMethod, fixedCurrentItems, "zhs");
                var (engTitle, engBody, engConfirm) = InvokeBuildPopup(buildPopupMethod, fixedCurrentItems, "eng");
                Check(!string.IsNullOrWhiteSpace(zhsTitle) && !string.IsNullOrWhiteSpace(zhsConfirm)
                    && zhsBody.Contains("已在此版本（[gold]v3.3.1[/gold]）修复", StringComparison.Ordinal)
                    && !zhsBody.Contains("更新模组", StringComparison.Ordinal)
                    && zhsBody.Contains("[lb]color=red]卡死[lb]/color]", StringComparison.Ordinal)
                    && !zhsBody.Contains("[color=red]", StringComparison.Ordinal),
                    "ZHS fixed-in-current popup body formats warmly and escapes player BBCode");
                Check(!string.IsNullOrWhiteSpace(engTitle) && !string.IsNullOrWhiteSpace(engConfirm)
                    && engBody.Contains("fixed in this version ([gold]v3.3.1[/gold])", StringComparison.Ordinal)
                    && engBody.Contains("[lb]color=red]卡死[lb]/color]", StringComparison.Ordinal),
                    "ENG fixed-in-current popup body formats cleanly and escapes player BBCode");

                ackMethod.Invoke(null, [q4Dir, fixedCurrentItems]);
                var duplicateItems = await InvokeCheckAsync(checkMethod, q4Dir, statusClient, statusUri, "3.3.1");
                Check(duplicateItems.Count == 0,
                    "acknowledging fixed notification suppresses duplicate on second check");

                // Brand-new player_reply on an already-acknowledged fixed report triggers once
                nextStatusResponse = $$"""
                    {
                      "ok": true,
                      "items": [
                        {
                          "client_report_id": "{{uploadedClientId}}",
                          "report_id": "{{expectedServerReportId}}",
                          "state": "fixed",
                          "fixed_in_version": "v3.3.1.0",
                          "player_reply": "顺便修了 [b]联机[/b] 边界！",
                          "updated_at": "2026-12-15T18:10:00Z"
                        }
                      ]
                    }
                    """;
                var addedReplyItems = await InvokeCheckAsync(checkMethod, q4Dir, statusClient, statusUri, "3.3.1");
                Check(addedReplyItems.Count == 1,
                    "adding a new player_reply after ack updates ack_key and notifies once");
                var (_, addedReplyBody, _) = InvokeBuildPopup(buildPopupMethod, addedReplyItems, "zhs");
                Check(addedReplyBody.Contains("[lb]b]联机[lb]/b]", StringComparison.Ordinal)
                    && !addedReplyBody.Contains("[b]联机[/b]", StringComparison.Ordinal),
                    "author reply appended on fixed notification is BBCode-escaped");
                ackMethod.Invoke(null, [q4Dir, addedReplyItems]);

                // 4b. fixed (current < fixed_in_version) update-hint notification
                string newerId = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
                recordSubmittedMethod.Invoke(null, [q4Dir, newerId, "33333333-3333-4333-8333-333333333333", "商店横路按钮异常", "3.3.1", "2026-12-15T18:11:00Z"]);
                nextStatusResponse = $$"""
                    {
                      "ok": true,
                      "items": [
                        {
                          "client_report_id": "{{newerId}}",
                          "report_id": "33333333-3333-4333-8333-333333333333",
                          "state": "fixed",
                          "fixed_in_version": "3.3.2",
                          "player_reply": "",
                          "updated_at": "2026-12-15T18:12:00Z"
                        }
                      ]
                    }
                    """;
                var newerItems = await InvokeCheckAsync(checkMethod, q4Dir, statusClient, statusUri, "3.3.1");
                Check(newerItems.Count == 1
                    && !(bool)itemType.GetProperty("IsFixedInCurrentVersion")!.GetValue(newerItems[0])!,
                    "fixed (current < fixed_in_version) marks IsFixedInCurrentVersion=false");
                var (_, zhsNewerBody, _) = InvokeBuildPopup(buildPopupMethod, newerItems, "zhs");
                var (_, engNewerBody, _) = InvokeBuildPopup(buildPopupMethod, newerItems, "eng");
                Check(zhsNewerBody.Contains("已在 [gold]v3.3.2[/gold] 修复，更新模组后即可生效", StringComparison.Ordinal)
                    && engNewerBody.Contains("Update the mod to get the fix", StringComparison.Ordinal),
                    "fixed-in-newer popup body displays update hint in both ZHS and ENG");
                ackMethod.Invoke(null, [q4Dir, newerItems]);

                // 4c. fixed with empty fixed_in_version
                string noVerId = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbc";
                recordSubmittedMethod.Invoke(null, [q4Dir, noVerId, "33333333-3333-4333-8333-333333333334", "无版本号修复", "3.3.1", "2026-12-15T18:12:30Z"]);
                nextStatusResponse = $$"""
                    {
                      "ok": true,
                      "items": [
                        {
                          "client_report_id": "{{noVerId}}",
                          "report_id": "33333333-3333-4333-8333-333333333334",
                          "state": "fixed",
                          "fixed_in_version": "",
                          "player_reply": "",
                          "updated_at": "2026-12-15T18:12:40Z"
                        }
                      ]
                    }
                    """;
                var noVerItems = await InvokeCheckAsync(checkMethod, q4Dir, statusClient, statusUri, "3.3.1");
                var (_, zhsNoVerBody, _) = InvokeBuildPopup(buildPopupMethod, noVerItems, "zhs");
                Check(noVerItems.Count == 1
                    && zhsNoVerBody.Contains("已在此版本修复", StringComparison.Ordinal)
                    && !zhsNoVerBody.Contains("（）", StringComparison.Ordinal),
                    "fixed with empty fixed_in_version renders clean copy without empty parentheses");
                ackMethod.Invoke(null, [q4Dir, noVerItems]);

                // 4d. replied (non-fixed with player_reply) + BBCode escape
                string repliedId = "cccccccccccccccccccccccccccccccc";
                recordSubmittedMethod.Invoke(null, [q4Dir, repliedId, "44444444-4444-4444-8444-444444444444", "手牌 [wave]异常[/wave]", "3.3.1", "2026-12-15T18:13:00Z"]);
                nextStatusResponse = $$"""
                    {
                      "ok": true,
                      "items": [
                        {
                          "client_report_id": "{{repliedId}}",
                          "report_id": "44444444-4444-4444-8444-444444444444",
                          "state": "replied",
                          "fixed_in_version": "",
                          "player_reply": "收到！请留意 [url=https://example.invalid]下版[/url] {0}",
                          "updated_at": "2026-12-15T18:14:00Z"
                        }
                      ]
                    }
                    """;
                var repliedItems = await InvokeCheckAsync(checkMethod, q4Dir, statusClient, statusUri, "3.3.1");
                Check(repliedItems.Count == 1
                    && (string)itemType.GetProperty("State")!.GetValue(repliedItems[0])! == "replied",
                    "replied status produces reply notification");
                var (_, zhsRepliedBody, _) = InvokeBuildPopup(buildPopupMethod, repliedItems, "zhs");
                var (_, engRepliedBody, _) = InvokeBuildPopup(buildPopupMethod, repliedItems, "eng");
                Check(zhsRepliedBody.Contains("作者回复了你", StringComparison.Ordinal)
                    && zhsRepliedBody.Contains("[lb]wave]异常[lb]/wave]", StringComparison.Ordinal)
                    && zhsRepliedBody.Contains("[lb]url=https://example.invalid]下版[lb]/url]", StringComparison.Ordinal)
                    && !zhsRepliedBody.Contains("[wave]", StringComparison.Ordinal)
                    && !zhsRepliedBody.Contains("[url=", StringComparison.Ordinal)
                    && engRepliedBody.Contains("The author replied to your previous feedback:", StringComparison.Ordinal),
                    "replied popup escapes BBCode in both excerpt and author reply");
                ackMethod.Invoke(null, [q4Dir, repliedItems]);
            }

            // 4e. closed marks entry closed without notifying and excludes it from subsequent polls
            string closedDir = Path.Combine(probeRoot, "closed-case");
            string closedId = "dddddddddddddddddddddddddddddddd";
            recordSubmittedMethod.Invoke(null, [closedDir, closedId, "55555555-5555-4555-8555-555555555555", "第三方模组冲突", "3.3.1", "2026-12-15T18:15:00Z"]);
            var closedHandler = new MockStatusHttpHandler((_, _, _) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        $$"""{"ok":true,"items":[{"client_report_id":"{{closedId}}","report_id":"55555555-5555-4555-8555-555555555555","state":"closed","fixed_in_version":"","player_reply":"","updated_at":"2026-12-15T18:16:00Z"}]}""",
                        Encoding.UTF8,
                        "application/json"),
                }));
            using (var closedClient = new NetHttpClient(closedHandler))
            {
                var firstClosed = await InvokeCheckAsync(checkMethod, closedDir, closedClient, statusUri, "3.3.1");
                Check(firstClosed.Count == 0 && closedHandler.RequestCount == 1,
                    "closed status produces zero notifications");
                Check(!(bool)hasPendingMethod.Invoke(null, [closedDir])!,
                    "closed status marks entry closed so HasPendingTrackedReports becomes false");
                var secondClosed = await InvokeCheckAsync(checkMethod, closedDir, closedClient, statusUri, "3.3.1");
                Check(secondClosed.Count == 0 && closedHandler.RequestCount == 1,
                    "closed entry is excluded from subsequent status polls without network call");
            }

            // 4f. Multiple ready reports merge into ONE popup body capped at 5 items + overflow summary
            string mergeDir = Path.Combine(probeRoot, "merge-case");
            var mergeIds = new List<string>();
            var mergeItemsJson = new JsonArray();
            for (int i = 0; i < 7; i++)
            {
                string id = $"{i + 1:x32}";
                mergeIds.Add(id);
                recordSubmittedMethod.Invoke(null, [mergeDir, id, Guid.NewGuid().ToString("D"), $"批量反馈 #{i + 1}", "3.3.1", $"2026-12-15T18:2{i}:00Z"]);
                mergeItemsJson.Add(new JsonObject
                {
                    ["client_report_id"] = id,
                    ["report_id"] = Guid.NewGuid().ToString("D"),
                    ["state"] = i == 6 ? "replied" : "fixed",
                    ["fixed_in_version"] = i == 6 ? "" : "3.3.1",
                    ["player_reply"] = i == 6 ? "感谢提供复现存档" : "",
                    ["updated_at"] = $"2026-12-15T18:3{i}:00Z",
                });
            }
            string mergePayload = new JsonObject { ["ok"] = true, ["items"] = mergeItemsJson }.ToJsonString();
            var mergeHandler = new MockStatusHttpHandler((_, _, _) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(mergePayload, Encoding.UTF8, "application/json"),
                }));
            using (var mergeClient = new NetHttpClient(mergeHandler))
            {
                var merged = await InvokeCheckAsync(checkMethod, mergeDir, mergeClient, statusUri, "3.3.1");
                Check(merged.Count == 7, "all 7 unacknowledged fixed/replied items returned in single poll");
                var (_, zhsMerged, _) = InvokeBuildPopup(buildPopupMethod, merged, "zhs");
                var (_, engMerged, _) = InvokeBuildPopup(buildPopupMethod, merged, "eng");
                int bulletCount = zhsMerged.Split("• ", StringSplitOptions.None).Length - 1;
                Check(bulletCount == 3
                    && zhsMerged.Contains("感谢你之前的 F2 反馈", StringComparison.Ordinal)
                    && zhsMerged.Contains("[gold]4[/gold]", StringComparison.Ordinal)
                    && engMerged.Contains("Thanks for your F2 feedback!", StringComparison.Ordinal)
                    && engMerged.Contains("[gold]4[/gold] more updated report", StringComparison.Ordinal),
                    "multiple ready reports merge into one popup showing 3 compact items plus +4 overflow summary");
            }

            // 4g. Network error / HTTP 500 / timeout / invalid JSON fail silently without losing tracked entries
            foreach ((string label, Func<HttpRequestMessage, string, CancellationToken, Task<HttpResponseMessage>> responder) in
                new (string, Func<HttpRequestMessage, string, CancellationToken, Task<HttpResponseMessage>>)[]
                {
                    ("network_error", (_, _, _) => throw new HttpRequestException("offline-probe")),
                    ("http_500", (_, _, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError))),
                    ("timeout", (_, _, _) => throw new TaskCanceledException("timeout-probe")),
                    ("invalid_json", (_, _, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{broken") })),
                })
            {
                using var errClient = new NetHttpClient(new MockStatusHttpHandler(responder));
                var errItems = await InvokeCheckAsync(checkMethod, mergeDir, errClient, statusUri, "3.3.1");
                JsonArray afterErr = JsonNode.Parse(File.ReadAllText(Path.Combine(mergeDir, "tracked-reports.json"), Encoding.UTF8))!["reports"]!.AsArray();
                Check(errItems.Count == 0 && afterErr.Count == 7,
                    $"status check fails silently on {label} without losing tracked entries");
            }

            // 4h. Tracked report list caps at 32 entries, pruning oldest closed entries first
            string capDir = Path.Combine(probeRoot, "cap-case");
            string oldestClosedId = "f0000000000000000000000000000001";
            recordSubmittedMethod.Invoke(null, [capDir, oldestClosedId, Guid.NewGuid().ToString("D"), "oldest-closed", "3.3.1", "2026-12-01T00:00:00Z"]);
            using (var closeOldClient = new NetHttpClient(new MockStatusHttpHandler((_, _, _) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($$"""{"ok":true,"items":[{"client_report_id":"{{oldestClosedId}}","state":"closed"}]}""", Encoding.UTF8, "application/json"),
                }))))
            {
                await InvokeCheckAsync(checkMethod, capDir, closeOldClient, statusUri, "3.3.1");
            }
            for (int i = 0; i < 34; i++)
            {
                string id = $"e{i + 1:x31}";
                recordSubmittedMethod.Invoke(null, [capDir, id, Guid.NewGuid().ToString("D"), $"open-{i}", "3.3.1", $"2026-12-10T00:{i:D2}:00Z"]);
            }
            JsonArray capped = JsonNode.Parse(File.ReadAllText(Path.Combine(capDir, "tracked-reports.json"), Encoding.UTF8))!["reports"]!.AsArray();
            Check(capped.Count == 32
                && !capped.Any(n => n?["client_report_id"]?.GetValue<string>() == oldestClosedId),
                "tracked-reports.json caps at 32 entries and evicts oldest closed entries first");

            // 5. Localization parity & formatting check across both zhs and eng settings_ui.json
            string repoRoot = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", ".."));
            string[] expectedNoticeKeys =
            [
                "THINGS_BUG_FIX_NOTICE.title",
                "THINGS_BUG_FIX_NOTICE.body",
                "THINGS_BUG_FIX_NOTICE.intro",
                "THINGS_BUG_FIX_NOTICE.fixed_current",
                "THINGS_BUG_FIX_NOTICE.fixed_current_no_version",
                "THINGS_BUG_FIX_NOTICE.fixed_newer",
                "THINGS_BUG_FIX_NOTICE.replied",
                "THINGS_BUG_FIX_NOTICE.multi_fixed_current",
                "THINGS_BUG_FIX_NOTICE.multi_fixed_current_no_version",
                "THINGS_BUG_FIX_NOTICE.multi_fixed_newer",
                "THINGS_BUG_FIX_NOTICE.multi_replied",
                "THINGS_BUG_FIX_NOTICE.excerpt",
                "THINGS_BUG_FIX_NOTICE.author_reply",
                "THINGS_BUG_FIX_NOTICE.more_count",
                "THINGS_BUG_FIX_NOTICE.confirm",
            ];
            EnsureRuntimeDependency("SmartFormat");
            Assembly smartAsm = AppDomain.CurrentDomain.GetAssemblies()
                .First(a => string.Equals(a.GetName().Name, "SmartFormat", StringComparison.Ordinal));
            Type smartType = smartAsm.GetType("SmartFormat.Smart", throwOnError: true)!;
            MethodInfo smartFormatMethod = smartType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .First(m => m.Name == "Format"
                    && m.GetParameters() is [{ ParameterType: var p0 }, { ParameterType: var p1 }]
                    && p0 == typeof(string)
                    && p1 == typeof(object[]));

            var sampleVars = new Dictionary<string, object>
            {
                ["Body"] = "sample body",
                ["Version"] = "3.3.2",
                ["Excerpt"] = "sample excerpt",
                ["Reply"] = "sample reply",
                ["Count"] = 3,
            };
            HashSet<string>? prevNoticeKeys = null;
            foreach (string lang in new[] { "zhs", "eng" })
            {
                string locPath = Path.Combine(repoRoot, "STS2_Things", "localization", lang, "settings_ui.json");
                Check(File.Exists(locPath), $"localization table exists for {lang}: settings_ui.json");
                JsonObject locObj = JsonNode.Parse(File.ReadAllText(locPath, Encoding.UTF8))!.AsObject();
                var actualNoticeKeys = locObj
                    .Where(kv => kv.Key.StartsWith("THINGS_BUG_FIX_NOTICE.", StringComparison.Ordinal))
                    .Select(kv => kv.Key)
                    .ToHashSet(StringComparer.Ordinal);
                if (prevNoticeKeys is not null)
                {
                    Check(prevNoticeKeys.SetEquals(actualNoticeKeys),
                        "zhs and eng THINGS_BUG_FIX_NOTICE.* keysets are strictly symmetric");
                }
                prevNoticeKeys = actualNoticeKeys;

                foreach (string key in expectedNoticeKeys)
                {
                    string? raw = locObj[key]?.GetValue<string>();
                    Check(!string.IsNullOrWhiteSpace(raw), $"{lang} localization key {key} exists and is non-empty");
                    Check(!raw!.Contains("[n]", StringComparison.OrdinalIgnoreCase),
                        $"{lang} localization key {key} contains no invalid [n] BBCode");
                    string formatted = (string)smartFormatMethod.Invoke(null, [raw, new object[] { sampleVars }])!;
                    Check(!string.IsNullOrWhiteSpace(formatted)
                        && !formatted.Contains('{')
                        && !formatted.Contains('}'),
                        $"{lang} localization key {key} formats cleanly with SmartFormat");
                }
            }
        }
        finally
        {
            if (Directory.Exists(probeRoot))
                Directory.Delete(probeRoot, recursive: true);
        }
    }

    private static async Task<System.Collections.IList> InvokeCheckAsync(
        MethodInfo checkMethod,
        string dataDir,
        NetHttpClient client,
        Uri endpoint,
        string currentModVersion)
    {
        object taskObj = checkMethod.Invoke(null, [dataDir, client, endpoint, currentModVersion, CancellationToken.None])!;
        await (Task)taskObj;
        object result = taskObj.GetType().GetProperty("Result")!.GetValue(taskObj)!;
        var list = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(
            ModAssembly.GetType("STS2_Things.Diagnostics.BugFixNotificationItem", throwOnError: true)!))!;
        foreach (object item in (System.Collections.IEnumerable)result)
            list.Add(item);
        return list;
    }

    private static (string Title, string Body, string Confirm) InvokeBuildPopup(
        MethodInfo buildPopupMethod,
        System.Collections.IList items,
        string languageOverride)
    {
        object content = buildPopupMethod.Invoke(null, [items, languageOverride])!;
        Type contentType = content.GetType();
        return (
            (string)contentType.GetProperty("Title")!.GetValue(content)!,
            (string)contentType.GetProperty("Body")!.GetValue(content)!,
            (string)contentType.GetProperty("Confirm")!.GetValue(content)!);
    }

    private async Task RenderThankYouPopupPreviewsAsync(string outDir)
    {
        Directory.CreateDirectory(outDir);
        string? modPck = System.Environment.GetEnvironmentVariable("THINGS_PROBE_PCK");
        if (!string.IsNullOrWhiteSpace(modPck) && File.Exists(modPck))
        {
            ProjectSettings.LoadResourcePack(modPck, replaceFiles: true);
        }

        // Load localization tables from the mounted mod PCK into LocManager.
        SaveManager.Instance.SettingsSave.Language = "zhs";
        MegaCrit.Sts2.Core.Localization.LocManager.Initialize();

        Type itemType = ModAssembly.GetType("STS2_Things.Diagnostics.BugFixNotificationItem", throwOnError: true)!;
        Type noticeType = ModAssembly.GetType("STS2_Things.Diagnostics.NThingsFixThankYouNotice", throwOnError: true)!;
        MethodInfo buildPopupMethod = noticeType.GetMethod("BuildPopupContent", BindingFlags.NonPublic | BindingFlags.Static)!;

        object MakeItem(string id, string state, string ver, bool covered, string excerpt, string reply)
        {
            return Activator.CreateInstance(
                itemType,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                null,
                [id, Guid.NewGuid().ToString("D"), state, ver, covered, reply, excerpt, "2026-12-16T00:00:00Z", "2026-12-16T01:00:00Z", $"{state}|{ver}|{reply}"],
                null)!;
        }

        System.Collections.IList MakeList(params object[] elems)
        {
            var list = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(itemType))!;
            foreach (object e in elems) list.Add(e);
            return list;
        }

        var scenarios = new (string Name, string Lang, System.Collections.IList Items)[]
        {
            ("zhs_single_fixed", "zhs", MakeList(
                MakeItem("a1000000000000000000000000000001", "fixed", "3.3.1", true, "战斗中敌方偶尔不显示攻击意图", ""))),
            ("zhs_multi_merged", "zhs", MakeList(
                MakeItem("a1000000000000000000000000000002", "fixed", "3.3.1", true, "战斗中敌方偶尔不显示攻击意图", "非常感谢提供截图，这次一并修好了！"),
                MakeItem("a1000000000000000000000000000003", "fixed", "3.3.2", false, "第三幕列车精英战斗读档黑屏", ""))),
            ("eng_single_reply", "eng", MakeList(
                MakeItem("a1000000000000000000000000000004", "fixed", "3.3.1", true, "Enemy attack intent icon missing in combat", "Thanks a ton for the F2 report & screenshot!"))),
        };

        var rootWin = GetTree().Root;
        rootWin.Size = new Vector2I(1920, 1080);

        var bg = new ColorRect
        {
            Color = new Color(0.08f, 0.10f, 0.13f, 1.0f),
            Size = new Vector2(1920, 1080),
        };
        AddChild(bg);

        PackedScene popupScene = ResourceLoader.Load<PackedScene>("res://scenes/ui/generic_popup.tscn")
            ?? throw new InvalidOperationException("Failed to load res://scenes/ui/generic_popup.tscn");

        foreach (var (name, lang, items) in scenarios)
        {
            MegaCrit.Sts2.Core.Localization.LocManager.Instance.SetLanguage(lang);
            var (title, body, confirm) = InvokeBuildPopup(buildPopupMethod, items, lang);

            var popup = popupScene.Instantiate<Control>();
            popup.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            bg.AddChild(popup);

            Control vp = popup.GetNode<Control>("VerticalPopup");
            vp.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
            vp.Position = new Vector2(960f, 560f);
            if (vp.GetNodeOrNull<Label>("Header") is { } hdrLbl)
                hdrLbl.Text = title;

            if (vp.GetNodeOrNull<RichTextLabel>("Description") is { } bodyRtl)
            {
                bodyRtl.BbcodeEnabled = true;
                bodyRtl.Text = body
                    .Replace("[gold]", "[color=#EFC851]", StringComparison.Ordinal)
                    .Replace("[/gold]", "[/color]", StringComparison.Ordinal);
            }
            if (vp.GetNodeOrNull<Control>("NoButton") is { } noBtn)
                noBtn.Visible = false;
            if (vp.GetNodeOrNull<Control>("YesButton") is { } yesBtn)
            {
                // Center single confirm button horizontally like HideNoButton() does visually.
                yesBtn.Position = new Vector2((vp.Size.X - yesBtn.Size.X) * 0.5f, yesBtn.Position.Y);
                if (FindDescendant<Label>(yesBtn, "Label") is { } yesLbl)
                    yesLbl.Text = confirm;
                else if (FindDescendant<RichTextLabel>(yesBtn, "Label") is { } yesRtl)
                    yesRtl.Text = confirm;
            }

            for (int f = 0; f < 6; f++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            if (vp.GetNodeOrNull<RichTextLabel>("Description") is { } bodyMetrics)
            {
                int contentH = bodyMetrics.GetContentHeight();
                float boxH = bodyMetrics.Size.Y;
                GD.Print($"PREVIEW_METRICS {name}: box=({bodyMetrics.Size.X:F0}x{boxH:F0}) contentH={contentH} overflow={contentH > boxH + 2}");
            }

            Image img = GetViewport().GetTexture().GetImage();
            string outPath = Path.Combine(outDir, name + ".png");
            img.SavePng(outPath);
            GD.Print($"PREVIEW_SAVED {outPath} ({img.GetWidth()}x{img.GetHeight()})");

            popup.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private static T? FindDescendant<T>(Node root, string nameContains) where T : Node
    {
        foreach (Node child in root.GetChildren())
        {
            if (child is T typed && child.Name.ToString().Contains(nameContains, StringComparison.OrdinalIgnoreCase))
                return typed;
            T? nested = FindDescendant<T>(child, nameContains);
            if (nested != null)
                return nested;
        }
        return null;
    }
}
