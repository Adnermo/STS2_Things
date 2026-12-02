using System.Collections;
using System.Reflection;
using System.Runtime.Loader;
using Godot;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Config;

public partial class RitsuLibInteropProbeNode : Node
{
    public override void _Ready()
    {
        try
        {
            Assert(OS.GetUserDataDir().Contains("RitsuLib Interop Probe", StringComparison.Ordinal),
                "Refusing to change settings outside the isolated probe profile.");
            ResetDefaults();
            string[] args = OS.GetCmdlineUserArgs();
            Assert(args.Length == 1, "Probe requires the RitsuLib DLL path.");
            string ritsuLibPath = Path.GetFullPath(args[0]);
            Assert(File.Exists(ritsuLibPath), $"RitsuLib DLL was not found: {ritsuLibPath}");

            // ---- 验证双去重 AssemblyMetadata 属性 ----
            AssemblyMetadataAttribute[] metadata = typeof(ThingsModConfig).Assembly
                .GetCustomAttributes<AssemblyMetadataAttribute>()
                .ToArray();
            Assert(HasMetadata(metadata, "RitsuLib.ModSettingsInterop.ProviderType", typeof(RitsuLibInteropProvider).FullName!),
                "Missing RitsuLib.ModSettingsInterop.ProviderType assembly metadata.");
            Assert(HasMetadata(metadata, "RitsuLib.ModSettingsMirror.Mod.STS2_Things.DisableSources", "baselib"),
                "Missing RitsuLib.ModSettingsMirror.Mod.STS2_Things.DisableSources = 'baselib' assembly metadata.");
            Assert(HasMetadata(metadata, "RitsuLib.BaseLibShortcut.Mod.STS2_Things.Enabled", "false"),
                "Missing RitsuLib.BaseLibShortcut.Mod.STS2_Things.Enabled = 'false' assembly metadata.");

            AssemblyLoadContext loadContext =
                AssemblyLoadContext.GetLoadContext(typeof(ModelDb).Assembly)
                ?? AssemblyLoadContext.Default;
            // Modular RitsuLib keeps Settings and its dependencies together.
            loadContext.Resolving += (context, name) =>
            {
                string candidate = Path.Combine(Path.GetDirectoryName(ritsuLibPath)!, name.Name + ".dll");
                return File.Exists(candidate) ? context.LoadFromAssemblyPath(candidate) : null;
            };
            Assembly ritsuLib = loadContext.LoadFromAssemblyPath(ritsuLibPath);

            // Exercise the actual production discovery path, including split assemblies.
            Type integration = typeof(ThingsModConfig).Assembly.GetType("STS2_Things.Config.LibraryIntegration", true)!;
            integration.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null);

            // 注册表必须包含 STS2_Things::things 页面。
            Type? registry = ritsuLib.GetType(
                "STS2RitsuLib.Settings.ModSettingsRegistry", throwOnError: true);
            MethodInfo? tryGetPage = registry?
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .FirstOrDefault(method =>
                    method.Name == "TryGetPage" &&
                    method.GetParameters().Length == 3 &&
                    method.GetParameters()[2].IsOut);
            Assert(tryGetPage is not null, "ModSettingsRegistry.TryGetPage was not found.");
            object?[] pageArgs = ["STS2_Things", "things", null];
            bool pageFound = (bool)tryGetPage!.Invoke(null, pageArgs)!;
            Assert(pageFound && pageArgs[2] is not null,
                "Registered page STS2_Things::things is missing from the registry.");

            // ---- 验证启动器 Schema 结构与语言码（en/zhs/zht，禁用 zh-CN）----
            IDictionary<string, object?> schema =
                RitsuLibInteropProvider.CreateRitsuLibSettingsSchema();
            Assert(schema["modId"] as string == "STS2_Things" && schema["pageId"] as string == "things",
                "Provider schema modId/pageId mismatch.");
            AssertLangMap(schema["title"], "schema.title");
            AssertLangMap(schema["description"], "schema.description");

            object[] schemaSections = AssertArray(schema["sections"], "schema.sections");
            Assert(schemaSections.Length == 1,
                $"Expected 1 launcher section in schema, got {schemaSections.Length}.");
            IDictionary<string, object?> launcherSchemaSection = AssertMap(schemaSections[0], "schema.sections[0]");
            Assert(launcherSchemaSection["id"] as string == "launcher",
                $"Expected launcher section id 'launcher', got '{launcherSchemaSection["id"]}'.");
            AssertLangMap(launcherSchemaSection["title"], "launcher.title");

            object[] schemaEntries = AssertArray(launcherSchemaSection["entries"], "launcher.entries");
            Assert(schemaEntries.Length == 2,
                $"Expected 2 entries in launcher section (info-card + button), got {schemaEntries.Length}.");

            IDictionary<string, object?> introSchema = AssertMap(schemaEntries[0], "launcher.entries[0]");
            Assert(introSchema["id"] as string == "visual_config_intro" &&
                   introSchema["type"] as string == "info-card",
                "Launcher entry 0 must be info-card 'visual_config_intro'.");
            AssertLangMap(introSchema["label"], "visual_config_intro.label");
            AssertLangMap(introSchema["description"], "visual_config_intro.description");
            AssertLangMap(introSchema["body"], "visual_config_intro.body");

            IDictionary<string, object?> buttonSchema = AssertMap(schemaEntries[1], "launcher.entries[1]");
            Assert(buttonSchema["id"] as string == "open_visual_config" &&
                   buttonSchema["type"] as string == "button" &&
                   buttonSchema["key"] as string == "open_visual_config",
                "Launcher entry 1 must be button 'open_visual_config' with key 'open_visual_config'.");
            AssertLangMap(buttonSchema["label"], "open_visual_config.label");
            AssertLangMap(buttonSchema["description"], "open_visual_config.description");
            AssertLangMap(buttonSchema["buttonText"], "open_visual_config.buttonText");

            // ---- 验证真实 RitsuLib 注册的启动器页与按钮动作 ----
            object page = pageArgs[2]!;
            object[] sections = ((IEnumerable)Get(page, "Sections")).Cast<object>().ToArray();
            Assert(sections.Length == 1, $"Expected 1 registered RitsuLib launcher section, got {sections.Length}.");
            Assert((string)Get(sections[0], "Id") == "launcher",
                $"Expected registered section id 'launcher', got '{Get(sections[0], "Id")}'.");

            object[] decoratedEntries = sections
                .SelectMany(section => ((IEnumerable)Get(section, "Entries")).Cast<object>())
                .ToArray();
            object[] actualEntries = decoratedEntries.Select(Unwrap).ToArray();
            Assert(actualEntries.Length == 2,
                $"Expected 2 registered RitsuLib launcher entries (info-card + button), got {actualEntries.Length}.");

            object infoCardEntry = actualEntries[0];
            object buttonEntry = actualEntries[1];
            Assert(infoCardEntry.GetType().Name == "InfoCardModSettingsEntryDefinition" &&
                   (string)Get(infoCardEntry, "Id") == "visual_config_intro",
                $"Expected InfoCardModSettingsEntryDefinition 'visual_config_intro', got {infoCardEntry.GetType().Name} '{Get(infoCardEntry, "Id")}'.");
            Assert(buttonEntry.GetType().Name == "ButtonModSettingsEntryDefinition" &&
                   (string)Get(buttonEntry, "Id") == "open_visual_config",
                $"Expected ButtonModSettingsEntryDefinition 'open_visual_config', got {buttonEntry.GetType().Name} '{Get(buttonEntry, "Id")}'.");

            // Headless probe has no active UI stack: both direct action and registered RitsuLib button callback must not throw.
            RitsuLibInteropProvider.InvokeRitsuLibSettingAction("open_visual_config");
            RitsuLibInteropProvider.InvokeRitsuLibSettingAction("unknown_noop_action");
            ((Action)Get(buttonEntry, "Action"))();

            // ---- 向后兼容：静态值访问器与可见性谓词往返（共享 ThingsModConfig 内存态）----
            Assert(RitsuLibInteropProvider.GetRitsuLibSettingBool(ThingsModConfig.BossOriginFogmogEnabled),
                "Provider default bool read for BossOriginFogmogEnabled is false.");
            RitsuLibInteropProvider.SetRitsuLibSettingBool(ThingsModConfig.BossOriginFogmogEnabled, false);
            Assert(!RitsuLibInteropProvider.GetRitsuLibSettingBool(ThingsModConfig.BossOriginFogmogEnabled) &&
                   !ThingsModConfig.GetBool(ThingsModConfig.BossOriginFogmogEnabled),
                "SetRitsuLibSettingBool did not round-trip to ThingsModConfig.");

            RitsuLibInteropProvider.SetRitsuLibSettingValue(ThingsModConfig.BossOriginFogmogEnabled, true);
            Assert(RitsuLibInteropProvider.GetRitsuLibSettingValue(ThingsModConfig.BossOriginFogmogEnabled) is true &&
                   ThingsModConfig.GetBool(ThingsModConfig.BossOriginFogmogEnabled),
                "Object bool accessor did not round-trip.");

            Assert(RitsuLibInteropProvider.GetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleWeightPercent) == 100 &&
                   RitsuLibInteropProvider.GetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleStatPercent) == 100,
                "Provider default int reads did not return 100.");
            RitsuLibInteropProvider.SetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleWeightPercent, 370);
            RitsuLibInteropProvider.SetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleStatPercent, 150);
            Assert(RitsuLibInteropProvider.GetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleWeightPercent) == 370 &&
                   ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleWeightPercent) == 370 &&
                   RitsuLibInteropProvider.GetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleStatPercent) == 150 &&
                   ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleStatPercent) == 150 &&
                   ThingsModConfig.HasAnyMonsterStatOverride,
                "SetRitsuLibSettingInt did not round-trip weight/stat values to ThingsModConfig.");

            RitsuLibInteropProvider.SetRitsuLibSettingValue(ThingsModConfig.BossScaleBeetleStatPercent, 999);
            Assert(RitsuLibInteropProvider.GetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleStatPercent) == 300,
                "SetRitsuLibSettingValue did not clamp StatPercent upper bound to 300.");
            RitsuLibInteropProvider.SetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleStatPercent, 10);
            Assert(RitsuLibInteropProvider.GetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleStatPercent) == 50,
                "SetRitsuLibSettingInt did not clamp StatPercent lower bound to 50.");
            RitsuLibInteropProvider.SetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleWeightPercent, 100);
            RitsuLibInteropProvider.SetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleStatPercent, 100);

            // 卡牌 / 药水总开关可见性契约。
            RitsuLibInteropProvider.SetRitsuLibSettingBool(ThingsModConfig.CardsEnabled, false);
            Assert(!RitsuLibInteropProvider.IsSettingVisible(ThingsModConfig.CardCollisionEnabled) &&
                   RitsuLibInteropProvider.IsSettingVisible(ThingsModConfig.CardsEnabled),
                "Individual card toggle must hide when CardsEnabled is false.");
            RitsuLibInteropProvider.SetRitsuLibSettingBool(ThingsModConfig.CardsEnabled, true);
            Assert(RitsuLibInteropProvider.IsSettingVisible(ThingsModConfig.CardCollisionEnabled),
                "Individual card toggle did not reappear when CardsEnabled returned to true.");

            RitsuLibInteropProvider.SetRitsuLibSettingBool(ThingsModConfig.PotionsEnabled, false);
            Assert(!RitsuLibInteropProvider.IsSettingVisible(ThingsModConfig.PotionSealingWaxEnabled) &&
                   RitsuLibInteropProvider.IsSettingVisible(ThingsModConfig.PotionsEnabled),
                "Individual potion toggle must hide when PotionsEnabled is false.");
            RitsuLibInteropProvider.SetRitsuLibSettingBool(ThingsModConfig.PotionsEnabled, true);
            Assert(RitsuLibInteropProvider.IsSettingVisible(ThingsModConfig.PotionSealingWaxEnabled),
                "Individual potion toggle did not reappear when PotionsEnabled returned to true.");

            // 冲突可见方法可经 RitsuLib 的 visibleWhenMethod 契约调用。
            Assert(RitsuLibInteropProvider.IsBossForceVisible(ThingsModConfig.BossScaleBeetleForced) &&
                   RitsuLibInteropProvider.IsSettingVisible(ThingsModConfig.BossScaleBeetleForced),
                "IsBossForceVisible(Scale Beetle) must be true while nothing is forced.");
            RitsuLibInteropProvider.SetRitsuLibSettingBool(ThingsModConfig.BossOriginFogmogForced, true);
            Assert(!RitsuLibInteropProvider.IsBossForceVisible(ThingsModConfig.BossScaleBeetleForced) &&
                   !RitsuLibInteropProvider.IsSettingVisible(ThingsModConfig.BossScaleBeetleForced) &&
                   RitsuLibInteropProvider.IsBossForceVisible(ThingsModConfig.BossOriginFogmogForced),
                "IsBossForceVisible(Scale Beetle) must hide when Origin Fogmog is forced.");
            RitsuLibInteropProvider.SetRitsuLibSettingBool(ThingsModConfig.BossOriginFogmogForced, false);

            // ---- 多人客户端锁定：读取房主快照、禁止客户端覆写、退出后恢复 ----
            var (client, wire) = ConfigNetworkFake.Peer();
            MultiplayerConfig.Bind(client);
            try
            {
                Assert(ThingsConfigSnapshotMessage.Protocol == 3 && ThingsModConfig.SyncedEntries.Count >= 204,
                    $"Expected Protocol=3 with at least 204 synced entries, got Protocol={ThingsConfigSnapshotMessage.Protocol}, SyncedEntries={ThingsModConfig.SyncedEntries.Count}.");
                int[] hostValues = ThingsModConfig.SyncedEntries.Select(entry => Convert.ToInt32(entry.Default)).ToArray();
                int weightIndex = ThingsModConfig.SyncedEntries.ToList().FindIndex(entry => entry.Key == ThingsModConfig.BossScaleBeetleWeightPercent);
                int statIndex = ThingsModConfig.SyncedEntries.ToList().FindIndex(entry => entry.Key == ThingsModConfig.BossScaleBeetleStatPercent);
                int depthsIndex = ThingsModConfig.SyncedEntries.ToList().FindIndex(entry => entry.Key == ThingsModConfig.FeatureGuaranteedDepthsEnabled);
                hostValues[weightIndex] = 610;
                hostValues[statIndex] = 150;
                hostValues[depthsIndex] = 1;
                wire.Deliver(new ThingsConfigSnapshotMessage
                {
                    Version = ThingsConfigSnapshotMessage.Protocol,
                    SchemaHash = ThingsConfigSnapshotMessage.Schema,
                    Revision = 1,
                    Locked = true,
                    Values = hostValues,
                });

                Assert(RitsuLibInteropProvider.GetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleWeightPercent) == 610 &&
                       RitsuLibInteropProvider.GetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleStatPercent) == 150 &&
                       RitsuLibInteropProvider.GetRitsuLibSettingBool(ThingsModConfig.FeatureGuaranteedDepthsEnabled),
                    "RitsuLib accessors did not reflect active MP host snapshot.");

                foreach (string key in new[]
                {
                    ThingsModConfig.BossScaleBeetleWeightPercent,
                    ThingsModConfig.BossScaleBeetleStatPercent,
                    ThingsModConfig.BossOriginFogmogEnabled,
                    ThingsModConfig.FeatureGuaranteedDepthsEnabled,
                    ThingsModConfig.FeatureCustomBgmEnabled,
                })
                {
                    Assert(!RitsuLibInteropProvider.IsSettingVisible(key),
                        $"IsSettingVisible({key}) must return false for locked MP client.");
                }
                Assert(RitsuLibInteropProvider.IsSettingVisible(ThingsModConfig.FeatureMobileModeEnabled),
                    "IsSettingVisible(FeatureMobileModeEnabled) must remain true for locked MP client.");

                RitsuLibInteropProvider.SetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleWeightPercent, 0);
                RitsuLibInteropProvider.SetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleStatPercent, 50);
                RitsuLibInteropProvider.SetRitsuLibSettingBool(ThingsModConfig.FeatureGuaranteedDepthsEnabled, false);
                RitsuLibInteropProvider.SetRitsuLibSettingValue(ThingsModConfig.BossScaleBeetleWeightPercent, 100);
                Assert(RitsuLibInteropProvider.GetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleWeightPercent) == 610 &&
                       RitsuLibInteropProvider.GetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleStatPercent) == 150 &&
                       RitsuLibInteropProvider.GetRitsuLibSettingBool(ThingsModConfig.FeatureGuaranteedDepthsEnabled),
                    "Client writes through RitsuLibInteropProvider overrode host values.");
            }
            finally
            {
                MultiplayerConfig.Clear();
            }

            Assert(RitsuLibInteropProvider.GetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleWeightPercent) == 100 &&
                   RitsuLibInteropProvider.GetRitsuLibSettingInt(ThingsModConfig.BossScaleBeetleStatPercent) == 100 &&
                   !RitsuLibInteropProvider.GetRitsuLibSettingBool(ThingsModConfig.FeatureGuaranteedDepthsEnabled) &&
                   RitsuLibInteropProvider.IsSettingVisible(ThingsModConfig.BossScaleBeetleWeightPercent) &&
                   RitsuLibInteropProvider.IsSettingVisible(ThingsModConfig.FeatureCustomBgmEnabled),
                "Leaving multiplayer did not restore local defaults and edit visibility.");

            ResetDefaults();
            RitsuLibInteropProvider.SaveRitsuLibSettings();

            GD.Print("RitsuLib interop probe: PASS");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PushError(exception.ToString());
            GetTree().Quit(1);
        }
    }

    private static void ResetDefaults() =>
        ThingsModConfig.SetValues(ThingsModConfig.Entries.ToDictionary(entry => entry.Key, entry => (object?)entry.Default));

    private static bool HasMetadata(AssemblyMetadataAttribute[] metadata, string key, string expectedValue) =>
        metadata.Any(attr => string.Equals(attr.Key, key, StringComparison.Ordinal) &&
                             string.Equals(attr.Value, expectedValue, StringComparison.Ordinal));

    private static void AssertLangMap(object? value, string path)
    {
        Assert(value is IDictionary<string, object?> map &&
               map.ContainsKey("en") &&
               map.ContainsKey("zhs") &&
               map.ContainsKey("zht") &&
               !map.ContainsKey("zh-CN") &&
               !string.IsNullOrWhiteSpace(map["en"] as string) &&
               !string.IsNullOrWhiteSpace(map["zhs"] as string) &&
               !string.IsNullOrWhiteSpace(map["zht"] as string),
            $"Text map '{path}' must carry non-empty en/zhs/zht game language codes and never zh-CN.");
    }

    private static object[] AssertArray(object? value, string path)
    {
        Assert(value is object[], $"Expected object[] at '{path}'.");
        return (object[])value!;
    }

    private static IDictionary<string, object?> AssertMap(object? value, string path)
    {
        Assert(value is IDictionary<string, object?>, $"Expected dictionary at '{path}'.");
        return (IDictionary<string, object?>)value!;
    }

    private static object Get(object target, string property) => target.GetType().GetProperty(property)!.GetValue(target)!;

    private static object Unwrap(object entry)
    {
        for (Type? type = entry.GetType(); type is not null; type = type.BaseType)
            if (type.GetProperty("Inner", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly) is { } inner)
                return Unwrap(inner.GetValue(entry)!);
        return entry;
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("RitsuLib interop probe: " + message);
    }
}
