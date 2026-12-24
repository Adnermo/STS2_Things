using System.Collections;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Saves;

public partial class BaseLibBridgeProbeNode : Node
{
    public override void _Ready()
    {
        try
        {
            Assert(OS.GetUserDataDir().Contains("BaseLib Bridge Probe", StringComparison.Ordinal),
                "Refusing to change settings outside the isolated probe profile.");
            string[] args = OS.GetCmdlineUserArgs();
            Assert(args.Length == 3,
                "Probe requires BaseLib.dll, the implementation DLL and the bridge DLL paths.");
            string baseLibPath = Path.GetFullPath(args[0]);
            string implementationPath = Path.GetFullPath(args[1]);
            string bridgePath = Path.GetFullPath(args[2]);
            Assert(File.Exists(baseLibPath), $"BaseLib.dll was not found: {baseLibPath}");
            Assert(File.Exists(implementationPath), $"Implementation DLL was not found: {implementationPath}");
            Assert(File.Exists(bridgePath), $"Bridge DLL was not found: {bridgePath}");

            // 与真实游戏一致：BaseLib 先装入游戏 ALC（官方加载器把全部模组 DLL 都放进
            // 游戏程序集上下文；探针里即 sts2/ModelDb 所在上下文）。
            AssemblyLoadContext gameContext =
                AssemblyLoadContext.GetLoadContext(typeof(ModelDb).Assembly)
                ?? AssemblyLoadContext.Default;
            Assembly baseLib = gameContext.LoadFromAssemblyPath(baseLibPath);

            // ---- ALC 拓扑回归（真实游戏失败模式）----
            // 真实游戏日志（2026-08-16）确认：旧实现用 Assembly.LoadFrom 加载桥，桥落入
            // 默认上下文，解析不到 BaseLib → FileNotFoundException。这里显式用
            // AssemblyLoadContext.Default.LoadFromAssemblyPath 复现同一条路径（无上下文
            // 反射时 Assembly.LoadFrom 与它等价），断言它确实失败——防止有人改回朴素加载。
            Assembly naiveBridge = AssemblyLoadContext.Default.LoadFromAssemblyPath(bridgePath);
            Type? naiveEntry = naiveBridge.GetType(
                "STS2_Things.BaseLibBridge.BridgeEntry", throwOnError: true);
            MethodInfo? naiveRegister = naiveEntry?.GetMethod(
                "Register", BindingFlags.Public | BindingFlags.Static);
            Assert(naiveRegister is not null, "BridgeEntry.Register was not found.");
            try
            {
                naiveRegister!.Invoke(null, null);
                throw new InvalidOperationException(
                    "BaseLib bridge probe: naive default-ALC load unexpectedly resolved BaseLib " +
                    "(ALC topology regression: the real game fails this way).");
            }
            catch (TargetInvocationException exception) when (
                exception.InnerException is FileNotFoundException fileNotFound &&
                (fileNotFound.Message.Contains("BaseLib", StringComparison.Ordinal) ||
                 fileNotFound.Message.Contains("0Harmony", StringComparison.Ordinal)))
            {
                // 预期失败：桥在默认上下文解析不到游戏 ALC 中的 BaseLib / 0Harmony。
            }

            // ---- 端到端：走主模组 LibraryIntegration 的真实代码路径 ----
            // Godot 探针主机会把脚本程序集从流加载（Location 为空），因此这里显式从路径
            // 加载实现程序集（与官方加载器一致），使 FindModDirectory 能定位模组目录；
            // 再把桥 DLL 放进该目录（FindModDirectory 的预期位置），经反射调用
            // LibraryIntegration.Initialize()：它必须找到 BaseLib 程序集、按 BaseLib
            // 所在上下文加载桥并注册成功。
            Assembly implementation = gameContext.LoadFromAssemblyPath(implementationPath);
            Type thingsConfig = implementation.GetType("STS2_Things.Config.ThingsModConfig", true)!;
            string sharedPath = (string)thingsConfig.GetProperty("ConfigPath")!.GetValue(null)!;
            Directory.CreateDirectory(Path.GetDirectoryName(sharedPath)!);

            // Simulate an older v1 config containing legacy alias keys and JSON primitives.
            // Main startup must migrate it cleanly to SchemaVersion=5 with all registered entries.
            File.WriteAllText(sharedPath,
                """{"SchemaVersion":"1","CustomBgmEnabled":"False","MerchantBargainEnabled":"False","BossScaleBeetleWeightPercent":240}""");
            thingsConfig.GetMethod("Load")!.Invoke(null, null);
            object[] entries = ((IEnumerable)thingsConfig.GetField("Entries")!.GetValue(null)!).Cast<object>().ToArray();
            Assert(entries.Length >= 204, $"Expected at least 204 ThingsModConfig entries, got {entries.Length}.");
            using (JsonDocument migratedDoc = JsonDocument.Parse(File.ReadAllText(sharedPath)))
            {
                Assert(migratedDoc.RootElement.GetProperty("SchemaVersion").GetString() == "5",
                    "ThingsModConfig.Load did not migrate SchemaVersion to 5.");
                Assert(migratedDoc.RootElement.GetProperty("FeatureCustomBgmEnabled").GetString() == "False" &&
                       migratedDoc.RootElement.GetProperty("FeatureMerchantBargainEnabled").GetString() == "False" &&
                       migratedDoc.RootElement.GetProperty("BossScaleBeetleWeightPercent").GetString() == "240",
                    "ThingsModConfig.Load did not migrate legacy alias keys or preserve numeric values.");
                Assert(!migratedDoc.RootElement.TryGetProperty("CustomBgmEnabled", out _) &&
                       !migratedDoc.RootElement.TryGetProperty("MerchantBargainEnabled", out _),
                    "ThingsModConfig.Load left legacy v1 alias keys on disk.");
                Assert(migratedDoc.RootElement.GetProperty("BossScaleBeetleStatPercent").GetString() == "100" &&
                       migratedDoc.RootElement.GetProperty("EncounterLanternFishWeakEnabled").GetString() == "True" &&
                       migratedDoc.RootElement.GetProperty("EventBackroomsWeightPercent").GetString() == "100" &&
                       migratedDoc.RootElement.EnumerateObject().Count() == entries.Length + 1 &&
                       migratedDoc.RootElement.EnumerateObject().All(property => property.Value.ValueKind == JsonValueKind.String),
                    $"Migrated v5 config did not persist all {entries.Length} string entries + SchemaVersion.");
            }

            string modDir = Path.GetDirectoryName(implementationPath)!;
            string stagedBridgePath = Path.Combine(modDir, "STS2_Things.BaseLibBridge.dll");
            if (!string.Equals(stagedBridgePath, bridgePath, StringComparison.OrdinalIgnoreCase))
                File.Copy(bridgePath, stagedBridgePath, overwrite: true);

            Type? integration = implementation.GetType(
                "STS2_Things.Config.LibraryIntegration", throwOnError: true);
            MethodInfo? initialize = integration?.GetMethod(
                "Initialize", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            Assert(initialize is not null, "LibraryIntegration.Initialize was not found.");
            initialize!.Invoke(null, null);

            Type registry = baseLib.GetType("BaseLib.Config.ModConfigRegistry", throwOnError: true)!;
            MethodInfo? get = registry.GetMethod(
                "Get", BindingFlags.Public | BindingFlags.Static, binder: null,
                types: [typeof(string)], modifiers: null);
            Assert(get is not null, "ModConfigRegistry.Get(string) was not found.");
            object? config = get!.Invoke(null, ["STS2_Things"]);
            Assert(config is not null,
                "BaseLib registry has no STS2_Things config after LibraryIntegration.Initialize.");

            // 桥必须被加载进游戏 ALC（而不是默认上下文）。
            Assembly? bridge = null;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetName().Name != "STS2_Things.BaseLibBridge")
                    continue;
                if (AssemblyLoadContext.GetLoadContext(assembly) == gameContext)
                {
                    bridge = assembly;
                    break;
                }
            }

            if (bridge is null)
                throw new InvalidOperationException(
                    "BaseLib bridge probe: Bridge was not loaded into the game ALC.");

            // ---- 验证 0 属性启动器配置契约（ThingsBaseLibConfig : ModConfig）----
            Type modConfigType = baseLib.GetType("BaseLib.Config.ModConfig", throwOnError: true)!;
            Type? simpleModConfigType = baseLib.GetType("BaseLib.Config.SimpleModConfig", throwOnError: false);
            Type configType = config!.GetType();
            Assert(configType.Assembly == bridge &&
                   configType.FullName == "STS2_Things.BaseLibBridge.ThingsBaseLibConfig",
                $"Expected ThingsBaseLibConfig from game-ALC bridge, got {configType.FullName}.");
            Assert(modConfigType.IsAssignableFrom(configType),
                "ThingsBaseLibConfig must subclass BaseLib.Config.ModConfig.");
            Assert(simpleModConfigType is null || !simpleModConfigType.IsAssignableFrom(configType),
                "ThingsBaseLibConfig must not subclass SimpleModConfig.");
            Assert((bool)configType.GetMethod("VisibleInModList")!.Invoke(config, null)!,
                "ThingsBaseLibConfig.VisibleInModList() must return true.");

            PropertyInfo[] staticConfigProps = configType.GetProperties(
                BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
            Assert(staticConfigProps.Length == 0,
                $"ThingsBaseLibConfig must declare 0 static config properties so RitsuLib never mirrors it (found {staticConfigProps.Length}).");
            PropertyInfo? discoveredPropsInfo = modConfigType.GetProperty(
                "ConfigProperties", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (discoveredPropsInfo is not null)
            {
                int discoveredCount = ((IEnumerable)discoveredPropsInfo.GetValue(config)!).Cast<object>().Count();
                Assert(discoveredCount == 0,
                    $"BaseLib discovered {discoveredCount} ConfigProperties on ThingsBaseLibConfig; expected 0.");
            }

            // ---- 验证 Harmony 补丁：显式点击跳转 + 文件 I/O 抑制 ----
            Type submenuType = baseLib.GetType("BaseLib.Config.UI.NModConfigSubmenu", throwOnError: true)!;
            Type modListButtonType = baseLib.GetType("BaseLib.Config.UI.NModListButton", throwOnError: true)!;
            MethodInfo? modButtonClicked = submenuType.GetMethod(
                "ModButtonClicked",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                binder: null,
                types: [modListButtonType, modConfigType],
                modifiers: null);
            Assert(modButtonClicked is not null, "BaseLib NModConfigSubmenu.ModButtonClicked was not found.");
            Patches? redirectPatches = Harmony.GetPatchInfo(modButtonClicked!);
            Assert(redirectPatches is not null && redirectPatches.Postfixes.Any(patch =>
                       patch.owner == "Adnermo.STS2_Things.BaseLibConfigRedirect" &&
                       patch.PatchMethod.DeclaringType?.FullName == "STS2_Things.BaseLibBridge.BridgeEntry" &&
                       patch.PatchMethod.Name == "OnModButtonClicked"),
                "NModConfigSubmenu.ModButtonClicked is missing the BridgeEntry.OnModButtonClicked redirect postfix.");

            MethodInfo? saveInternal = modConfigType.GetMethod("SaveInternal", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo? loadInternal = modConfigType.GetMethod("LoadInternal", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert(saveInternal is not null && loadInternal is not null,
                "BaseLib ModConfig.SaveInternal / LoadInternal were not found.");
            Assert(Harmony.GetPatchInfo(saveInternal!)?.Prefixes.Any(patch =>
                       patch.owner == "Adnermo.STS2_Things.BaseLibConfigSave" &&
                       patch.PatchMethod.Name == "SuppressBaseLibFileIo") == true &&
                   Harmony.GetPatchInfo(loadInternal!)?.Prefixes.Any(patch =>
                       patch.owner == "Adnermo.STS2_Things.BaseLibConfigSave" &&
                       patch.PatchMethod.Name == "SuppressBaseLibFileIo") == true,
                "ModConfig.SaveInternal/LoadInternal are missing the SuppressBaseLibFileIo prefix.");

            // ---- 验证 BridgeEntry.GetSummaryText() 与 SetupConfigUI(container) 启动器卡片 ----
            MountProbeAssetsAndLocalization(gameContext, baseLibPath, baseLib);

            Type bridgeEntryType = bridge.GetType("STS2_Things.BaseLibBridge.BridgeEntry", throwOnError: true)!;
            MethodInfo getSummaryText = bridgeEntryType.GetMethod("GetSummaryText", BindingFlags.Public | BindingFlags.Static)!;
            MethodInfo openVisualConfig = bridgeEntryType.GetMethod("OpenVisualConfig", BindingFlags.Public | BindingFlags.Static)!;

            Type catalogType = implementation.GetType("STS2_Things.Config.ThingsSettingsCatalog", throwOnError: true)!;
            object encountersVal = catalogType.GetProperty("Encounters", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
                ?? catalogType.GetField("Encounters", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
                ?? throw new InvalidOperationException("ThingsSettingsCatalog.Encounters member was not found.");
            int encounterCount = ((IEnumerable)encountersVal).Cast<object>().Count();
            Assert(encounterCount >= 44, $"Expected at least 44 cataloged encounters, got {encounterCount}.");
            object potionsVal = catalogType.GetProperty("Potions", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
                ?? catalogType.GetField("Potions", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
                ?? throw new InvalidOperationException("ThingsSettingsCatalog.Potions member was not found.");
            int potionCount = ((IEnumerable)potionsVal).Cast<object>().Count();
            Assert(potionCount >= 15, $"Expected at least 15 cataloged potions, got {potionCount}.");
            object cardsVal = catalogType.GetProperty("Cards", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
                ?? catalogType.GetField("Cards", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
                ?? throw new InvalidOperationException("ThingsSettingsCatalog.Cards member was not found.");
            int cardCount = ((IEnumerable)cardsVal).Cast<object>().Count();
            Assert(cardCount >= 5, $"Expected at least 5 cataloged cards, got {cardCount}.");
            string summaryText = (string)getSummaryText.Invoke(null, null)!;
            Assert(!string.IsNullOrWhiteSpace(summaryText),
                "BridgeEntry.GetSummaryText() returned empty text.");
            foreach (string expectedCount in new[] { "11/11", $"{encounterCount}/{encounterCount}", $"{potionCount}/{potionCount}", "3/3", "81/81", $"{cardCount}/{cardCount}" })
            {
                Assert(summaryText.Contains(expectedCount, StringComparison.Ordinal),
                    $"BridgeEntry.GetSummaryText() is missing expected default count '{expectedCount}': {summaryText}");
            }

            // Headless probe has no active main-menu/in-run submenu stack; OpenVisualConfig must safely return false without throwing.
            Assert(openVisualConfig.Invoke(null, null) is false,
                "BridgeEntry.OpenVisualConfig() should return false cleanly when no submenu stack is active.");

            var container = new VBoxContainer { Name = "ProbeOptionContainer" };
            try
            {
                MethodInfo setupConfigUi = configType.GetMethod(
                    "SetupConfigUI", BindingFlags.Public | BindingFlags.Instance, [typeof(Control)])!;
                setupConfigUi.Invoke(config, [container]);

                PanelContainer? card = container.GetNodeOrNull<PanelContainer>("ThingsVisualConfigLauncherCard");
                Assert(card is not null, "SetupConfigUI did not create ThingsVisualConfigLauncherCard.");
                VBoxContainer? layout = card!.GetNodeOrNull<VBoxContainer>("LauncherLayout");
                Assert(layout is not null, "SetupConfigUI did not create LauncherLayout.");

                RichTextLabel[] directLabels = layout!.GetChildren().OfType<RichTextLabel>().ToArray();
                Assert(directLabels.Length == 3,
                    $"Expected 3 direct RichTextLabel children (title, description, multiplayer policy), got {directLabels.Length}.");
                Assert(!string.IsNullOrWhiteSpace(directLabels[0].Text), "Launcher title label is empty.");
                Assert(!string.IsNullOrWhiteSpace(directLabels[1].Text), "Launcher description label is empty.");
                Assert(!string.IsNullOrWhiteSpace(directLabels[2].Text), "Launcher multiplayer policy label is empty.");
                Assert(directLabels[0].Text != directLabels[1].Text && directLabels[1].Text != directLabels[2].Text,
                    "Launcher title, description, and multiplayer policy labels must carry distinct copy.");

                PanelContainer? summaryPanel = layout.GetNodeOrNull<PanelContainer>("SummaryPanel");
                Assert(summaryPanel is not null, "SetupConfigUI did not create SummaryPanel.");
                RichTextLabel? summaryLabel = summaryPanel!.GetChildren().OfType<RichTextLabel>().FirstOrDefault();
                Assert(summaryLabel is not null && summaryLabel.Text == summaryText,
                    $"SummaryPanel label mismatch: expected '{summaryText}', got '{summaryLabel?.Text}'.");

                MarginContainer? buttonHolder = layout.GetNodeOrNull<MarginContainer>("LaunchButtonHolder");
                Assert(buttonHolder is not null, "SetupConfigUI did not create LaunchButtonHolder.");
                Control? launchButton = buttonHolder!.GetNodeOrNull<Control>("OpenVisualConfigButton");
                Assert(launchButton is not null &&
                       launchButton.GetType().FullName == "BaseLib.Config.UI.NConfigButton",
                    $"SetupConfigUI did not create BaseLib NConfigButton 'OpenVisualConfigButton' (got {launchButton?.GetType().FullName}).");
                Label? buttonLabel = launchButton!.GetNodeOrNull<Label>("Label");
                Assert(buttonLabel is not null && !string.IsNullOrWhiteSpace(buttonLabel.Text),
                    "OpenVisualConfigButton is missing a non-empty Label.");
            }
            finally
            {
                container.Free();
            }

            // Summary text reflects live ThingsModConfig changes.
            MethodInfo setValue = thingsConfig.GetMethod("SetValue")!;
            MethodInfo getInt = thingsConfig.GetMethod("GetInt")!;
            MethodInfo getBool = thingsConfig.GetMethod("GetBool")!;
            setValue.Invoke(null, ["BossOriginFogmogEnabled", false]);
            string reducedSummary = (string)getSummaryText.Invoke(null, null)!;
            Assert(reducedSummary.Contains("10/11", StringComparison.Ordinal),
                $"BridgeEntry.GetSummaryText() did not reflect disabled boss (expected 10/11): {reducedSummary}");
            setValue.Invoke(null, ["BossOriginFogmogEnabled", true]);

            // ---- 验证 BaseLib Save() / Load() / SaveDebounced(0) 永不覆写 STS2_Things.cfg ----
            setValue.Invoke(null, ["BossScaleBeetleWeightPercent", 370]);
            setValue.Invoke(null, ["BossScaleBeetleStatPercent", 150]);
            setValue.Invoke(null, ["FeatureCustomBgmEnabled", true]);
            thingsConfig.GetMethod("Save")!.Invoke(null, null);
            string personalFile = File.ReadAllText(sharedPath);

            InvokeBridge(config, "Save");
            InvokeBridge(config, "Load");
            configType.GetMethod("SaveDebounced", BindingFlags.Public | BindingFlags.Instance, [typeof(int)])!
                .Invoke(config, [0]);
            System.Threading.Thread.Sleep(150);
            Assert(File.ReadAllText(sharedPath) == personalFile,
                "BaseLib Save()/Load()/SaveDebounced(0) modified user://mod_configs/STS2_Things.cfg in standalone mode.");
            Assert((int)getInt.Invoke(null, ["BossScaleBeetleWeightPercent"])! == 370 &&
                   (int)getInt.Invoke(null, ["BossScaleBeetleStatPercent"])! == 150,
                "BaseLib file I/O altered live ThingsModConfig values.");

            // Even when MultiplayerConfig is active with a Protocol=3 host snapshot, BaseLib I/O must never overwrite local preferences.
            Type multiplayer = implementation.GetType("STS2_Things.Config.MultiplayerConfig", true)!;
            var (client, wire) = ConfigNetworkFake.Peer();
            multiplayer.GetMethod("Bind")!.Invoke(null, [client, false]);
            try
            {
                object[] syncedEntries = ((IEnumerable)thingsConfig.GetProperty("SyncedEntries")!.GetValue(null)!).Cast<object>().ToArray();
                string Key(object entry) => (string)entry.GetType().GetProperty("Key")!.GetValue(entry)!;
                int[] values = syncedEntries.Select(entry => Convert.ToInt32(thingsConfig.GetMethod("GetValue")!.Invoke(null, [Key(entry)]))).ToArray();
                values[Array.FindIndex(syncedEntries, entry => Key(entry) == "BossScaleBeetleWeightPercent")] = 900;
                values[Array.FindIndex(syncedEntries, entry => Key(entry) == "BossScaleBeetleStatPercent")] = 200;
                values[Array.FindIndex(syncedEntries, entry => Key(entry) == "BossOriginFogmogEnabled")] = 0;
                values[Array.FindIndex(syncedEntries, entry => Key(entry) == "FeatureCustomBgmEnabled")] = 0;
                values[Array.FindIndex(syncedEntries, entry => Key(entry) == "FeatureGuaranteedDepthsEnabled")] = 1;

                Type messageType = implementation.GetType("STS2_Things.Config.ThingsConfigSnapshotMessage", true)!;
                int protocolVersion = (int)messageType.GetField("Protocol")!.GetValue(null)!;
                Assert(protocolVersion == 3, $"Expected ThingsConfigSnapshotMessage.Protocol=3, got {protocolVersion}.");
                object snapshot = Activator.CreateInstance(messageType)!;
                foreach (var pair in new Dictionary<string, object>
                {
                    ["Version"] = protocolVersion,
                    ["SchemaHash"] = messageType.GetField("Schema")!.GetValue(null)!,
                    ["Revision"] = 1u,
                    ["Locked"] = true,
                    ["Values"] = values,
                })
                {
                    messageType.GetField(pair.Key)!.SetValue(snapshot, pair.Value);
                }

                wire.Deliver((INetMessage)snapshot);
                Assert((int)getInt.Invoke(null, ["BossScaleBeetleWeightPercent"])! == 900 &&
                       (int)getInt.Invoke(null, ["BossScaleBeetleStatPercent"])! == 200 &&
                       (bool)getBool.Invoke(null, ["FeatureGuaranteedDepthsEnabled"])!,
                    "Host Protocol=3 snapshot did not take effect on ThingsModConfig.");
                Assert(((string)getSummaryText.Invoke(null, null)!).Contains("10/11", StringComparison.Ordinal),
                    "BridgeEntry.GetSummaryText() did not reflect active MP host snapshot.");

                InvokeBridge(config, "Save");
                InvokeBridge(config, "Load");
                configType.GetMethod("SaveDebounced", BindingFlags.Public | BindingFlags.Instance, [typeof(int)])!
                    .Invoke(config, [0]);
                System.Threading.Thread.Sleep(150);
                Assert(File.ReadAllText(sharedPath) == personalFile,
                    "BaseLib Save()/Load()/SaveDebounced(0) overwrote STS2_Things.cfg while MP host snapshot was active.");
            }
            finally
            {
                multiplayer.GetMethod("Clear")!.Invoke(null, null);
            }

            Assert((int)getInt.Invoke(null, ["BossScaleBeetleWeightPercent"])! == 370 &&
                   (int)getInt.Invoke(null, ["BossScaleBeetleStatPercent"])! == 150 &&
                   !(bool)getBool.Invoke(null, ["FeatureGuaranteedDepthsEnabled"])!,
                "Leaving multiplayer did not restore personal preferences.");

            thingsConfig.GetMethod("ResetAllToDefaults")!.Invoke(null, null);
            GD.Print("BaseLib bridge probe: PASS");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PushError(exception.ToString());
            GetTree().Quit(1);
        }
    }

    private static void MountProbeAssetsAndLocalization(AssemblyLoadContext gameContext, string baseLibPath, Assembly baseLib)
    {
        gameContext.Resolving += ResolveProbeRuntimeDependency;
        if (!ReferenceEquals(gameContext, AssemblyLoadContext.Default))
            AssemblyLoadContext.Default.Resolving += ResolveProbeRuntimeDependency;
        EnsureProbeRuntimeDependency(gameContext, "Sentry");
        EnsureProbeRuntimeDependency(gameContext, "Sentry.Godot");
        EnsureProbeRuntimeDependency(gameContext, "SmartFormat");
        EnsureProbeRuntimeDependency(gameContext, "SmartFormat.ZString");

        string? gamePck = System.Environment.GetEnvironmentVariable("THINGS_PROBE_GAME_PCK");
        if (!string.IsNullOrWhiteSpace(gamePck) && File.Exists(gamePck))
        {
            Assert(ProjectSettings.LoadResourcePack(gamePck, replaceFiles: false),
                $"Could not mount game PCK: {gamePck}");
        }

        string baseLibPck = Path.Combine(Path.GetDirectoryName(baseLibPath)!, "BaseLib.pck");
        if (File.Exists(baseLibPck))
        {
            Assert(ProjectSettings.LoadResourcePack(baseLibPck, replaceFiles: false),
                $"Could not mount BaseLib PCK: {baseLibPck}");
        }

        string? modPck = System.Environment.GetEnvironmentVariable("THINGS_PROBE_PCK");
        if (!string.IsNullOrWhiteSpace(modPck) && File.Exists(modPck))
        {
            Assert(ProjectSettings.LoadResourcePack(modPck, replaceFiles: true),
                $"Could not mount mod PCK: {modPck}");
        }

        try { Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly); } catch (ArgumentException) { }
        try { Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(baseLib); } catch (ArgumentException) { }

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "eng";
        LocManager.Initialize();
    }

    private static void EnsureProbeRuntimeDependency(AssemblyLoadContext context, string assemblyName)
    {
        if (AppDomain.CurrentDomain.GetAssemblies().Any(
                assembly => string.Equals(assembly.GetName().Name, assemblyName, StringComparison.Ordinal)))
        {
            return;
        }

        string? path = FindProbeRuntimeDependencyPath(assemblyName);
        if (path is not null)
            context.LoadFromAssemblyPath(path);
    }

    private static Assembly? ResolveProbeRuntimeDependency(AssemblyLoadContext context, AssemblyName assemblyName)
    {
        if (string.IsNullOrWhiteSpace(assemblyName.Name) ||
            string.Equals(assemblyName.Name, "BaseLib", StringComparison.Ordinal))
        {
            return null;
        }

        string? path = FindProbeRuntimeDependencyPath(assemblyName.Name);
        return path is null ? null : context.LoadFromAssemblyPath(path);
    }

    private static string? FindProbeRuntimeDependencyPath(string assemblyName)
    {
        string projectRoot = ProjectSettings.GlobalizePath("res://");
        string? assemblyDirectory = Path.GetDirectoryName(typeof(BaseLibBridgeProbeNode).Assembly.Location);
        string[] candidates =
        [
            Path.Combine(projectRoot, ".godot", "mono", "temp", "bin", "Debug", $"{assemblyName}.dll"),
            Path.Combine(projectRoot, ".godot", "mono", "temp", "bin", "Release", $"{assemblyName}.dll"),
            Path.Combine(assemblyDirectory ?? string.Empty, $"{assemblyName}.dll"),
        ];
        return candidates.FirstOrDefault(File.Exists);
    }

    private static void InvokeBridge(object config, string method)
    {
        MethodInfo? target = config.GetType().GetMethod(
            method, BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic, Type.EmptyTypes);
        Assert(target is not null, $"Bridge config {method}() was not found.");
        target!.Invoke(config, null);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("BaseLib bridge probe: " + message);
    }
}
