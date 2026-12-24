using System.Collections;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using Godot;
using GodotFileAccess = Godot.FileAccess;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.PotionPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things;
using STS2_Things.Acts;
using STS2_Things.Afflictions;
using STS2_Things.Cards;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Events;
using STS2_Things.Events.Minigames;
using STS2_Things.Hooks;
using STS2_Things.Modifiers;
using STS2_Things.Monsters;
using STS2_Things.Potions;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class ThingsConfigProbeNode : Node
{
    public override void _Ready()
    {
        AssemblyLoadContext.Default.Resolving += ResolveRuntimeDependency;
        EnsureRuntimeDependency("Sentry");
        EnsureRuntimeDependency("Sentry.Godot");
        _ = RunProbeAsync();
    }

    private async System.Threading.Tasks.Task RunProbeAsync()
    {
        try
        {
            TestMode.TurnOnInternal();
            MountPublishedPck();
            Assembly implementationAssembly = typeof(STS2_ThingsInit).Assembly;
            EnsureRuntimeDependency("System.IO.Hashing");
            RegisterSyntheticMod(implementationAssembly);
            STS2_ThingsInit.Initialize();
            InitializeModelDb(implementationAssembly);
            Assert(OS.GetUserDataDir().Contains("Things Config Probe", StringComparison.OrdinalIgnoreCase),
                "Probe must use an isolated user-data directory.");

            // 归一化：清掉上次探针运行遗留的配置写入，从默认值开始。
            ResetAll();
            ThingsModConfig.Save();

            if (OS.GetCmdlineUserArgs().Contains("--neow-only"))
            {
                await NeowOptionRegression.Run();
                GD.Print("Things Neow probe: PASS");
                GetTree().Quit(0);
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--potions-only"))
            {
                string nativePck = System.Environment.GetEnvironmentVariable("STS2_NEOW_NATIVE_PCK")
                    ?? throw new InvalidOperationException("STS2_NEOW_NATIVE_PCK must name the native game pack.");
                Assert(ProjectSettings.LoadResourcePack(nativePck, replaceFiles: false),
                    "Native localization pack did not load.");
                SaveManager.Instance.InitSettingsDataForTest();
                SaveManager.Instance.InitPrefsDataForTest();
                SaveManager.Instance.SettingsSave.Language = "eng";
                MegaCrit.Sts2.Core.Localization.LocManager.Initialize();
                await VerifyPotionPoolGatingAndSealingWaxAsync(this);
                int catalogPotionCount = ThingsSettingsCatalog.Potions.Count;
                Assert(catalogPotionCount == 25,
                    $"Expected 25 cataloged mod potions, got {catalogPotionCount}.");
                Assert(ThingsModConfig.Entries.Count(entry =>
                           entry.Category == ThingsModConfig.Category.Potion &&
                           entry.Default is true) == catalogPotionCount + 1,
                    $"Expected {catalogPotionCount + 1} default-enabled entries in Category.Potion.");
                Assert(ThingsModConfig.Entries.Count(entry => ThingsModConfig.IsIndividualPotionKey(entry.Key)) == catalogPotionCount,
                    $"Expected {catalogPotionCount} individual potion keys in ThingsModConfig.Entries.");
                BugFixRegressions.VerifyPotionAtlasAndSettingsTabLayering(this);
                GD.Print("Things potions probe: PASS");
                GetTree().Quit(0);
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--cards-only"))
            {
                Assert(ThingsSettingsCatalog.Cards.Count == 9,
                    $"Expected 9 cataloged custom cards, got {ThingsSettingsCatalog.Cards.Count}.");
                Assert(ThingsModConfig.Entries.Count(entry =>
                           entry.Category == ThingsModConfig.Category.Card &&
                           entry.Default is true) == 10,
                    "Expected 10 default-enabled entries in Category.Card.");
                Assert(ThingsModConfig.Entries.Count(entry => ThingsModConfig.IsIndividualCardKey(entry.Key)) == 9,
                    "Expected 9 individual card keys in ThingsModConfig.Entries.");
                Assert(ThingsModConfig.Entries.All(entry => entry.Key != "CardRecallEnabled"),
                    "Retired CardRecallEnabled must not appear in ThingsModConfig.Entries.");
                VerifyCardPoolGating();
                GD.Print("Things cards config probe: PASS");
                GetTree().Quit(0);
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--bugfix-async-only"))
            {
                string nativePck = System.Environment.GetEnvironmentVariable("STS2_NEOW_NATIVE_PCK")
                    ?? throw new InvalidOperationException("STS2_NEOW_NATIVE_PCK must name the native game pack.");
                Assert(ProjectSettings.LoadResourcePack(nativePck, replaceFiles: false),
                    "Native localization pack did not load.");
                SaveManager.Instance.InitSettingsDataForTest();
                SaveManager.Instance.InitPrefsDataForTest();
                SaveManager.Instance.SettingsSave.Language = "eng";
                MegaCrit.Sts2.Core.Localization.LocManager.Initialize();
                BugFixRegressions.VerifySfxOverridesAndGravetideUid();
                BugFixRegressions.VerifyCorsairAndSignalmanDepthFailSafe(this);
                await BugFixRegressions.RunAsync(ActivateSyntheticCombatForPotion, DeactivateSyntheticCombatForPotion);
                await VerifyPorcelainSealCombatAsync();
                GD.Print("Things bugfix async probe: PASS");
                GetTree().Quit(0);
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--bugfix-only"))
            {
                string nativePck = System.Environment.GetEnvironmentVariable("STS2_NEOW_NATIVE_PCK")
                    ?? throw new InvalidOperationException("STS2_NEOW_NATIVE_PCK must name the native game pack.");
                Assert(ProjectSettings.LoadResourcePack(nativePck, replaceFiles: false),
                    "Native localization pack did not load.");
                SaveManager.Instance.InitSettingsDataForTest();
                SaveManager.Instance.InitPrefsDataForTest();
                SaveManager.Instance.SettingsSave.Language = "eng";
                MegaCrit.Sts2.Core.Localization.LocManager.Initialize();
                BugFixRegressions.RunHeadlessCoreRegressions();
                GD.Print("Things bugfix probe: PASS");
                GetTree().Quit(0);
                return;
            }

            if (OS.GetCmdlineUserArgs().Length > 1)
            {
                AddChild(new ConfigNetworkLiveProbe());
                return;
            }

            VerifyConfigDefaultsAndFile();
            await NeowOptionRegression.Run();
            VerifyConfigRoundTrip();
            VerifyTypedConfigMigration();
            VerifyConflictRule();
            VerifyForceImpliesEnabled();
            VerifyGuaranteedDepths();
            VerifyGuaranteedJourneyAndNewSystemToggles();
            VerifyDepthsOrderingAndPity();
            VerifyCatalogGating();
            VerifyDepthsEncounterGatingAndFallback();
            VerifyBossForcing();
            VerifyBossWeightOverridesIsolation();
            VerifyActualBossSelection();
            VerifyWeightedSelection();
            VerifyEliteFrequency();
            VerifyMonsterStatScaling();
            VerifyMusicSetting();
            VerifyEventGating();
            VerifyEventWeightedShuffleAndShareEstimates();
            VerifyCardPoolGating();
            await VerifyPotionPoolGatingAndSealingWaxAsync(this);
            MultiplayerConfigChecks.Run();
            VerifyConfigBulkActionsAndShareCode();
            BugFixRegressions.Run(this);
            await BugFixRegressions.RunAsync(ActivateSyntheticCombatForPotion, DeactivateSyntheticCombatForPotion);
            await VerifyMinigameCleanupAndCardForegroundHostRegressionsAsync();

            GD.Print("Things config probe: PASS");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PushError(exception.ToString());
            GetTree().Quit(1);
        }
    }

    // ---- 配置模型 ----

    private static void VerifyConfigDefaultsAndFile()
    {
        Assert(ThingsModConfig.CurrentSchemaVersion == "5",
            $"Expected CurrentSchemaVersion=5, got {ThingsModConfig.CurrentSchemaVersion}.");
        Assert(ThingsConfigSnapshotMessage.Protocol == 3,
            $"Expected ThingsConfigSnapshotMessage.Protocol=3, got {ThingsConfigSnapshotMessage.Protocol}.");
        Assert(ThingsModConfig.Entries.Count >= 204,
            $"Expected at least 204 config entries, got {ThingsModConfig.Entries.Count}.");
        Assert(ThingsModConfig.Entries.Any(entry =>
                   entry.Key == ThingsModConfig.FeatureGuaranteedDepthsEnabled &&
                   entry.Category == ThingsModConfig.Category.Act &&
                   entry.Default is false),
            "Missing FeatureGuaranteedDepthsEnabled entry in Category.Act.");
        Assert(!ThingsModConfig.GuaranteedDepthsEnabled,
            "GuaranteedDepthsEnabled hot cache must default to false.");
        Assert(!ThingsModConfig.HasAnyMonsterStatOverride,
            "HasAnyMonsterStatOverride hot cache must default to false.");
        Assert(ThingsModConfig.Entries.Any(entry =>
                   entry.Key == ThingsModConfig.FeatureDefensiveEngineGuardsEnabled &&
                   entry.Category == ThingsModConfig.Category.Stability &&
                   entry.Default is true),
            "Missing FeatureDefensiveEngineGuardsEnabled entry in Category.Stability.");
        Assert(ThingsModConfig.Entries.Any(entry =>
                   entry.Key == ThingsModConfig.FeatureLowPerfModeEnabled &&
                   entry.Category == ThingsModConfig.Category.Feature &&
                   entry.Default is true &&
                   entry.LocalOnly),
            "Missing LocalOnly default-true FeatureLowPerfModeEnabled entry in Category.Feature.");
        Assert(ThingsModConfig.IsLowPerfModeEnabled,
            "IsLowPerfModeEnabled hot cache must default to true.");
        Assert(ThingsModConfig.Entries.Count(entry =>
                   entry.Category == ThingsModConfig.Category.Card &&
                   entry.Default is true) == 10,
            "Expected 10 default-enabled entries in Category.Card.");
        int potionCount = ThingsSettingsCatalog.Potions.Count;
        Assert(potionCount >= 15,
            $"Expected at least 15 cataloged mod potions, got {potionCount}.");
        Assert(ThingsModConfig.Entries.Count(entry =>
                   entry.Category == ThingsModConfig.Category.Potion &&
                   entry.Default is true) == potionCount + 1,
            $"Expected {potionCount + 1} default-enabled entries in Category.Potion (master + {potionCount} potions).");
        Assert(ThingsModConfig.Entries.Count(entry => ThingsModConfig.IsIndividualPotionKey(entry.Key)) == potionCount,
            $"Expected {potionCount} individual potion keys in ThingsModConfig.Entries.");
        int expectedStatCount = ThingsSettingsCatalog.Bosses.Count + ThingsSettingsCatalog.Encounters.Count;
        ThingsModConfig.Entry[] statEntries = ThingsModConfig.Entries
            .Where(entry => entry.Key.EndsWith("StatPercent", StringComparison.Ordinal)).ToArray();
        Assert(statEntries.Length == expectedStatCount &&
               statEntries.All(entry => entry.Default is 100 && entry.Min == 50 && entry.Max == 300),
            $"Expected {expectedStatCount} *StatPercent entries (default=100, range 50..300), got {statEntries.Length}.");
        int expectedWeightCount = statEntries.Length + ThingsSettingsCatalog.Events.Count;
        ThingsModConfig.Entry[] weightEntries = ThingsModConfig.Entries
            .Where(entry => entry.Key.EndsWith("WeightPercent", StringComparison.Ordinal)).ToArray();
        Assert(weightEntries.Length == expectedWeightCount &&
               weightEntries.All(entry => entry.Default is 100 && entry.Min == 0 && entry.Max == 1000),
            $"Expected {expectedWeightCount} *WeightPercent entries (default=100, range 0..1000), got {weightEntries.Length}.");
        int expectedForcedCount = ThingsSettingsCatalog.Bosses.Count;
        ThingsModConfig.Entry[] forcedEntries = ThingsModConfig.Entries
            .Where(entry => entry.Key.EndsWith("Forced", StringComparison.Ordinal)).ToArray();
        Assert(forcedEntries.Length == expectedForcedCount &&
               forcedEntries.All(entry => entry.Default is false && !string.IsNullOrEmpty(entry.Slot)),
            $"Expected {expectedForcedCount} *Forced boss entries with slots, got {forcedEntries.Length}.");

        foreach (ThingsModConfig.Entry entry in ThingsModConfig.Entries)
        {
            Assert(Equals(ThingsModConfig.GetValue(entry.Key), entry.Default),
                $"{entry.Key} default is {ThingsModConfig.GetValue(entry.Key)}, expected {entry.Default}.");
        }

        string path = ThingsModConfig.ConfigPath;
        Assert(File.Exists(path), $"Config file was not created at {path}.");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        Assert(document.RootElement.ValueKind == JsonValueKind.Object, "Config file is not an object.");
        foreach (ThingsModConfig.Entry entry in ThingsModConfig.Entries)
        {
            Assert(document.RootElement.TryGetProperty(entry.Key, out _),
                $"Config file misses key {entry.Key}.");
        }

        Assert(document.RootElement.TryGetProperty(ThingsModConfig.SchemaVersion, out JsonElement schema) &&
              schema.GetString() == "5",
            "Config file misses SchemaVersion=5.");
        Assert(document.RootElement.EnumerateObject().All(property => property.Value.ValueKind == JsonValueKind.String),
            "Shared config must remain readable by BaseLib's string dictionary.");
    }

    private static void VerifyConfigRoundTrip()
    {
        ThingsModConfig.SetValue(ThingsModConfig.BossOriginFogmogEnabled, false);
        ThingsModConfig.Save();
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(ThingsModConfig.ConfigPath));
        Assert(document.RootElement.GetProperty(ThingsModConfig.BossOriginFogmogEnabled).GetString() == "False",
            "Config file did not persist BossOriginFogmogEnabled=false.");
        ThingsModConfig.Load();
        Assert(!ThingsModConfig.IsEnabled(ThingsModConfig.BossOriginFogmogEnabled),
            "Load() did not restore BossOriginFogmogEnabled=false.");
        ResetAll();
    }

    private static void VerifyTypedConfigMigration()
    {
        // v1 -> v5: legacy aliases migrate to canonical keys and all entries + SchemaVersion=5 persist.
        File.WriteAllText(ThingsModConfig.ConfigPath,
            "{\"SchemaVersion\":\"1\",\"CustomBgmEnabled\":\"False\",\"MerchantBargainEnabled\":\"False\"," +
            "\"DefensiveEngineGuardsEnabled\":\"False\"}");
        ThingsModConfig.Load();
        Assert(!ThingsModConfig.GetBool(ThingsModConfig.FeatureCustomBgmEnabled),
            "Legacy CustomBgmEnabled alias did not migrate to FeatureCustomBgmEnabled.");
        Assert(!ThingsModConfig.GetBool(ThingsModConfig.FeatureMerchantBargainEnabled),
            "Legacy MerchantBargainEnabled alias did not migrate to FeatureMerchantBargainEnabled.");
        Assert(!ThingsModConfig.GetBool(ThingsModConfig.FeatureDefensiveEngineGuardsEnabled),
            "Legacy DefensiveEngineGuardsEnabled alias did not migrate to FeatureDefensiveEngineGuardsEnabled.");
        Assert(ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleStatPercent) == 100 &&
               ThingsModConfig.GetInt(ThingsModConfig.EventBackroomsWeightPercent) == 100 &&
               ThingsModConfig.IsEnabled(ThingsModConfig.EncounterLanternFishWeakEnabled),
            "Migrated v1 config did not populate new v5 defaults.");
        using (JsonDocument migrated = JsonDocument.Parse(File.ReadAllText(ThingsModConfig.ConfigPath)))
        {
            Assert(migrated.RootElement.GetProperty(ThingsModConfig.SchemaVersion).GetString() == "5",
                "Migrated v1 config did not upgrade SchemaVersion to 5.");
            Assert(migrated.RootElement.GetProperty(ThingsModConfig.FeatureCustomBgmEnabled).GetString() == "False" &&
                   migrated.RootElement.GetProperty(ThingsModConfig.FeatureMerchantBargainEnabled).GetString() == "False" &&
                   migrated.RootElement.GetProperty(ThingsModConfig.FeatureDefensiveEngineGuardsEnabled).GetString() == "False",
                "Migrated v1 config did not persist canonical v5 feature keys.");
            Assert(!migrated.RootElement.TryGetProperty("CustomBgmEnabled", out _) &&
                   !migrated.RootElement.TryGetProperty("MerchantBargainEnabled", out _) &&
                   !migrated.RootElement.TryGetProperty("DefensiveEngineGuardsEnabled", out _),
                "Migrated v1 config left deprecated alias keys on disk.");
            Assert(migrated.RootElement.EnumerateObject().Count() == ThingsModConfig.Entries.Count + 1,
                $"Migrated v1 config did not materialize all {ThingsModConfig.Entries.Count} entries + SchemaVersion.");
        }

        // v2 -> v5: secondary Enable* aliases migrate cleanly and fill v5 defaults.
        File.WriteAllText(ThingsModConfig.ConfigPath,
            "{\"SchemaVersion\":\"2\",\"EnableCustomBgm\":\"False\",\"EnableMerchantBargain\":\"False\"}");
        ThingsModConfig.Load();
        Assert(!ThingsModConfig.GetBool(ThingsModConfig.FeatureCustomBgmEnabled) &&
               !ThingsModConfig.GetBool(ThingsModConfig.FeatureMerchantBargainEnabled),
            "Secondary Enable* legacy aliases did not migrate cleanly.");
        using (JsonDocument migratedV2 = JsonDocument.Parse(File.ReadAllText(ThingsModConfig.ConfigPath)))
        {
            Assert(migratedV2.RootElement.GetProperty(ThingsModConfig.SchemaVersion).GetString() == "5" &&
                   migratedV2.RootElement.EnumerateObject().Count() == ThingsModConfig.Entries.Count + 1,
                "Migrated v2 config did not upgrade to SchemaVersion=5 with full v5 defaults.");
        }

        // v3 -> v5: realistic v3 preferences (95 legacy keys) survive intact while newer keys default cleanly.
        var v3LegacyOverrides = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ThingsModConfig.SchemaVersion] = "3",
            [ThingsModConfig.FeatureCustomBgmEnabled] = "False",
            [ThingsModConfig.FeatureGuaranteedDepthsEnabled] = "True",
            [ThingsModConfig.BossOriginFogmogEnabled] = "False",
            [ThingsModConfig.BossScaleBeetleWeightPercent] = "275",
            [ThingsModConfig.EncounterSoulRoesWeightPercent] = "50",
            [ThingsModConfig.EventBackroomsEnabled] = "False",
            [ThingsModConfig.PotionSealingWaxEnabled] = "False",
            [ThingsModConfig.CardCollisionEnabled] = "False",
            [ThingsModConfig.NeowRelicWhiteFlagEnabled] = "False",
        };
        File.WriteAllText(ThingsModConfig.ConfigPath, JsonSerializer.Serialize(v3LegacyOverrides));
        ThingsModConfig.Load();
        Assert(!ThingsModConfig.GetBool(ThingsModConfig.FeatureCustomBgmEnabled) &&
               ThingsModConfig.GetBool(ThingsModConfig.FeatureGuaranteedDepthsEnabled) &&
               !ThingsModConfig.GetBool(ThingsModConfig.BossOriginFogmogEnabled) &&
               ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleWeightPercent) == 275 &&
               ThingsModConfig.GetInt(ThingsModConfig.EncounterSoulRoesWeightPercent) == 50 &&
               !ThingsModConfig.GetBool(ThingsModConfig.EventBackroomsEnabled) &&
               !ThingsModConfig.GetBool(ThingsModConfig.PotionSealingWaxEnabled) &&
               !ThingsModConfig.GetBool(ThingsModConfig.CardCollisionEnabled) &&
               !ThingsModConfig.GetBool(ThingsModConfig.NeowRelicWhiteFlagEnabled),
            "v3 -> v5 migration did not preserve existing v3 user preferences.");
        int filledNewDefaults = 0;
        foreach (ThingsModConfig.Entry entry in ThingsModConfig.Entries)
        {
            if (v3LegacyOverrides.ContainsKey(entry.Key))
                continue;
            Assert(Equals(ThingsModConfig.GetValue(entry.Key), entry.Default),
                $"v3 -> v5 migration did not fill default for {entry.Key} (got {ThingsModConfig.GetValue(entry.Key)}, expected {entry.Default}).");
            filledNewDefaults++;
        }
        Assert(filledNewDefaults == ThingsModConfig.Entries.Count - (v3LegacyOverrides.Count - 1),
            "v3 -> v5 migration default-fill accounting mismatch.");
        Assert(!ThingsModConfig.HasAnyMonsterStatOverride,
            "v3 -> v5 migration must initialize all 30 *StatPercent entries to 100 (HasAnyMonsterStatOverride=false).");
        using (JsonDocument migratedV3 = JsonDocument.Parse(File.ReadAllText(ThingsModConfig.ConfigPath)))
        {
            Assert(migratedV3.RootElement.GetProperty(ThingsModConfig.SchemaVersion).GetString() == "5",
                "Migrated v3 config did not upgrade SchemaVersion to 5.");
            Assert(migratedV3.RootElement.EnumerateObject().Count() == ThingsModConfig.Entries.Count + 1,
                $"Migrated v3 config did not write all {ThingsModConfig.Entries.Count} v5 keys + SchemaVersion.");
            Assert(migratedV3.RootElement.GetProperty(ThingsModConfig.BossScaleBeetleStatPercent).GetString() == "100" &&
                   migratedV3.RootElement.GetProperty(ThingsModConfig.EncounterLanternFishWeakEnabled).GetString() == "True" &&
                   migratedV3.RootElement.GetProperty(ThingsModConfig.EventEchoingWellWeightPercent).GetString() == "100",
                "Migrated v3 config did not persist new v5 defaults to disk.");
        }

        // v4 -> v5: one-time migration flips old default FeatureLowPerfModeEnabled="False" to true under SchemaVersion="5".
        File.WriteAllText(ThingsModConfig.ConfigPath,
            "{\"SchemaVersion\":\"4\",\"FeatureLowPerfModeEnabled\":\"False\",\"FeatureCustomBgmEnabled\":\"False\"}");
        ThingsModConfig.Load();
        Assert(ThingsModConfig.IsLowPerfModeEnabled &&
               ThingsModConfig.GetBool(ThingsModConfig.FeatureLowPerfModeEnabled),
            "v4 -> v5 migration did not flip legacy FeatureLowPerfModeEnabled=False to true.");
        Assert(!ThingsModConfig.GetBool(ThingsModConfig.FeatureCustomBgmEnabled),
            "v4 -> v5 migration did not preserve unrelated v4 preferences.");
        using (JsonDocument migratedV4 = JsonDocument.Parse(File.ReadAllText(ThingsModConfig.ConfigPath)))
        {
            Assert(migratedV4.RootElement.GetProperty(ThingsModConfig.SchemaVersion).GetString() == "5",
                "Migrated v4 config did not upgrade SchemaVersion to 5.");
            Assert(migratedV4.RootElement.GetProperty(ThingsModConfig.FeatureLowPerfModeEnabled).GetString() == "True",
                "Migrated v4 config did not persist FeatureLowPerfModeEnabled=True on disk.");
        }

        // v5 stays v5: explicit FeatureLowPerfModeEnabled="False" saved under SchemaVersion="5" is strictly preserved.
        File.WriteAllText(ThingsModConfig.ConfigPath,
            "{\"SchemaVersion\":\"5\",\"FeatureLowPerfModeEnabled\":\"False\"}");
        ThingsModConfig.Load();
        Assert(!ThingsModConfig.IsLowPerfModeEnabled &&
               !ThingsModConfig.GetBool(ThingsModConfig.FeatureLowPerfModeEnabled),
            "SchemaVersion=5 load must preserve explicit FeatureLowPerfModeEnabled=False.");
        using (JsonDocument persistedV5 = JsonDocument.Parse(File.ReadAllText(ThingsModConfig.ConfigPath)))
        {
            Assert(persistedV5.RootElement.GetProperty(ThingsModConfig.SchemaVersion).GetString() == "5" &&
                   persistedV5.RootElement.GetProperty(ThingsModConfig.FeatureLowPerfModeEnabled).GetString() == "False",
                "SchemaVersion=5 config did not keep FeatureLowPerfModeEnabled=False on disk.");
        }
        ThingsModConfig.Load();
        Assert(!ThingsModConfig.IsLowPerfModeEnabled &&
               !ThingsModConfig.GetBool(ThingsModConfig.FeatureLowPerfModeEnabled),
            "Reloading full SchemaVersion=5 file must keep FeatureLowPerfModeEnabled=False.");

        File.WriteAllText(ThingsModConfig.ConfigPath,
            "{\"SchemaVersion\":true,\"FeatureCustomBgmEnabled\":false,\"BossOriginFogmogEnabled\":false," +
            "\"BossScaleBeetleWeightPercent\":\"275\",\"EncounterSoulRoesWeightPercent\":50}");
        ThingsModConfig.Load();
        Assert(!ThingsModConfig.GetBool(ThingsModConfig.FeatureCustomBgmEnabled), "Legacy bool preference was lost.");
        Assert(!ThingsModConfig.GetBool(ThingsModConfig.BossOriginFogmogEnabled), "Existing disabled boss was re-enabled.");
        Assert(ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleWeightPercent) == 275, "String integer did not load.");
        Assert(ThingsModConfig.GetInt(ThingsModConfig.EncounterSoulRoesWeightPercent) == 50, "JSON number did not load.");
        Assert(ThingsModConfig.GetInt(ThingsModConfig.BossCaveGodWeightPercent) == 100, "Missing weight did not default to 100.");
        ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleWeightPercent, -1);
        Assert(ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleWeightPercent) == 0, "Negative rate was not clamped.");
        ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleWeightPercent, 50000.0);
        Assert(ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleWeightPercent) == 1000, "Large rate was not clamped.");
        ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleWeightPercent, double.NaN);
        Assert(ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleWeightPercent) == 1000, "NaN changed a valid rate.");
        ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleWeightPercent, "125.5");
        ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleStatPercent, 10);
        Assert(ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleStatPercent) == 50, "Low stat percent was not clamped to 50.");
        ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleStatPercent, 999);
        Assert(ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleStatPercent) == 300, "High stat percent was not clamped to 300.");
        ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleStatPercent, "175.5");
        ThingsModConfig.Save();
        ThingsModConfig.Load();
        Assert(ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleWeightPercent) == 126, "Fractional input did not normalize deterministically.");
        Assert(ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleStatPercent) == 176, "Fractional stat percent did not normalize deterministically.");
        ResetAll();
        ThingsModConfig.Save();
    }

    private static void VerifyConflictRule()
    {
        // 同槽位（Overgrowth）两个强制：规范顺序先到先得，后者降级。
        ThingsModConfig.SetValue(ThingsModConfig.BossOriginFogmogForced, true);
        ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleForced, true);
        Assert(ThingsModConfig.IsForced(ThingsModConfig.BossOriginFogmogForced),
            "First forced boss (Origin Fogmog) was demoted.");
        Assert(!ThingsModConfig.IsForced(ThingsModConfig.BossScaleBeetleForced),
            "Second forced boss (Scale Beetle) was not demoted.");
        Assert(ThingsModConfig.GetForcedBossKeyForSlot(ThingsModConfig.SlotOvergrowth) ==
               ThingsModConfig.BossOriginFogmogForced,
            "Overgrowth slot reports the wrong forced boss.");
        Assert(!ThingsModConfig.CanForce(ThingsModConfig.BossScaleBeetleForced),
            "CanForce(Scale Beetle) must be false while Origin Fogmog is forced.");
        Assert(ThingsModConfig.CanForce(ThingsModConfig.BossOriginFogmogForced),
            "CanForce(Origin Fogmog) must stay true.");

        // 不同槽位可同时强制。
        ThingsModConfig.SetValue(ThingsModConfig.BossGravetideSlugForced, true);
        Assert(ThingsModConfig.IsForced(ThingsModConfig.BossGravetideSlugForced),
            "Gravetide Slug (Underdocks) was demoted by an Overgrowth force.");
        Assert(ThingsModConfig.GetForcedBossKeyForSlot(ThingsModConfig.SlotUnderdocks) ==
               ThingsModConfig.BossGravetideSlugForced,
            "Underdocks slot reports the wrong forced boss.");
        ResetAll();

        // P2 回归：同槽位两个 Boss 同时 Forced=true 且后者 Enabled=false 时，
        // 降级后者的 Forced 不得顺带把其 Enabled=false 翻成 true。
        ThingsModConfig.SetValues(new Dictionary<string, object?>
        {
            [ThingsModConfig.BossOriginFogmogForced] = true,
            [ThingsModConfig.BossScaleBeetleEnabled] = false,
            [ThingsModConfig.BossScaleBeetleForced] = true,
        });
        Assert(ThingsModConfig.IsForced(ThingsModConfig.BossOriginFogmogForced) &&
               ThingsModConfig.IsEnabled(ThingsModConfig.BossOriginFogmogEnabled),
            "First forced boss (Origin Fogmog) must remain forced and enabled.");
        Assert(!ThingsModConfig.IsForced(ThingsModConfig.BossScaleBeetleForced),
            "Second forced boss (Scale Beetle) must be demoted.");
        Assert(!ThingsModConfig.IsEnabled(ThingsModConfig.BossScaleBeetleEnabled),
            "Demoted duplicate forced boss must preserve Enabled=false instead of flipping to true.");

        File.WriteAllText(ThingsModConfig.ConfigPath,
            "{\"SchemaVersion\":\"5\",\"BossOriginFogmogForced\":\"True\",\"BossOriginFogmogEnabled\":\"False\"," +
            "\"BossScaleBeetleForced\":\"True\",\"BossScaleBeetleEnabled\":\"False\"}");
        ThingsModConfig.Load();
        Assert(ThingsModConfig.IsForced(ThingsModConfig.BossOriginFogmogForced) &&
               ThingsModConfig.IsEnabled(ThingsModConfig.BossOriginFogmogEnabled),
            "Load() must promote the winning forced boss to Enabled=true.");
        Assert(!ThingsModConfig.IsForced(ThingsModConfig.BossScaleBeetleForced) &&
               !ThingsModConfig.IsEnabled(ThingsModConfig.BossScaleBeetleEnabled),
            "Load() must demote the duplicate forced boss without flipping its Enabled=false to true.");
        ResetAll();
        ThingsModConfig.Save();
    }

    private static void VerifyForceImpliesEnabled()
    {
        ThingsModConfig.SetValue(ThingsModConfig.BossCaveGodEnabled, false);
        ThingsModConfig.SetValue(ThingsModConfig.BossCaveGodForced, true);
        Assert(ThingsModConfig.IsEnabled(ThingsModConfig.BossCaveGodEnabled),
            "Forcing Cave God must imply enabled.");
        ResetAll();
    }

    private static void VerifyGuaranteedDepths()
    {
        // 1) Stale ModelDb._actsByIndex cache invalidation (if another mod populated it before our patch).
        FieldInfo actsByIndexField = typeof(ModelDb).GetField("_actsByIndex", BindingFlags.NonPublic | BindingFlags.Static)!;
        actsByIndexField.SetValue(null, new List<List<ActModel>>
        {
            new() { ModelDb.Act<Overgrowth>(), ModelDb.Act<Underdocks>() },
            new() { ModelDb.Act<Hive>() },
            new() { ModelDb.Act<Glory>() },
        });
        typeof(STS2_ThingsInit).Assembly
            .GetType("STS2_Things.Hooks.DepthsActCatalogPatch", throwOnError: true)!
            .GetMethod("InvalidateActsByIndexCache", BindingFlags.NonPublic | BindingFlags.Static)!
            .Invoke(null, null);
        Assert(ModelDb.ActsByIndex[1].Any(act => act is ThingsDepths),
            "InvalidateActsByIndexCache did not restore ThingsDepths to ModelDb.ActsByIndex[1].");

        // 2) Default false: Act 2 still rolls both Hive and ThingsDepths across seeds.
        ResetAll();
        var seenDefaultAct2 = new HashSet<Type>();
        var baselineBySeed = new Dictionary<uint, (List<ActModel> Acts, int NextRng)>();
        for (uint seed = 1; seed <= 64; seed++)
        {
            var rng = new Rng(seed);
            List<ActModel> acts = ActModel.GetRandomList(rng, UnlockState.all, isMultiplayer: true).ToList();
            Assert(acts.Count >= 3, $"Expected at least 3 acts from GetRandomList, got {acts.Count}.");
            seenDefaultAct2.Add(acts[1].GetType());
            baselineBySeed[seed] = (acts, rng.NextInt());
        }
        Assert(seenDefaultAct2.Contains(typeof(Hive)) && seenDefaultAct2.Contains(typeof(ThingsDepths)),
            "Default ActModel.GetRandomList did not roll both Hive and ThingsDepths for Act 2.");

        // 3) Enabled true: Act 2 is ALWAYS ThingsDepths while preserving Act 1, Act 3, and exact RNG consumption.
        ThingsModConfig.SetValue(ThingsModConfig.FeatureGuaranteedDepthsEnabled, true);
        Assert(ThingsModConfig.GuaranteedDepthsEnabled &&
               ThingsModConfig.IsEnabled(ThingsModConfig.FeatureGuaranteedDepthsEnabled),
            "FeatureGuaranteedDepthsEnabled did not update hot cache.");
        for (uint seed = 1; seed <= 64; seed++)
        {
            var rng = new Rng(seed);
            List<ActModel> acts = ActModel.GetRandomList(rng, UnlockState.all, isMultiplayer: true).ToList();
            int nextRng = rng.NextInt();
            var (baselineActs, baselineNextRng) = baselineBySeed[seed];
            Assert(acts.Count == baselineActs.Count,
                $"Guaranteed Depths altered act count for seed {seed}: {acts.Count} != {baselineActs.Count}.");
            Assert(acts[1] is ThingsDepths,
                $"Guaranteed Depths failed to force Act 2 to ThingsDepths for seed {seed} (got {acts[1].Id}).");
            Assert(acts[0].Id == baselineActs[0].Id && acts[2].Id == baselineActs[2].Id,
                $"Guaranteed Depths altered Act 1 or Act 3 for seed {seed}.");
            Assert(nextRng == baselineNextRng,
                $"Guaranteed Depths drifted downstream RNG consumption for seed {seed}.");
        }

        ResetAll();
        Assert(!ThingsModConfig.GuaranteedDepthsEnabled,
            "ResetAll did not restore GuaranteedDepthsEnabled to false.");
    }

    private static void VerifyDepthsOrderingAndPity()
    {
        const BindingFlags NonPublicStatic = BindingFlags.NonPublic | BindingFlags.Static;
        Assembly implAssembly = typeof(STS2_ThingsInit).Assembly;
        Type catalogPatchType = implAssembly.GetType("STS2_Things.Hooks.DepthsActCatalogPatch", throwOnError: true)!;
        MethodInfo buildCatalog = catalogPatchType.GetMethod(
            "BuildDeterministicCatalog",
            NonPublicStatic,
            null,
            [typeof(IEnumerable<ActModel>)],
            null)!;
        MethodInfo catalogPostfix = catalogPatchType.GetMethod("Postfix", NonPublicStatic)!;
        MethodInfo invalidateActsByIndex = catalogPatchType.GetMethod("InvalidateActsByIndexCache", NonPublicStatic)!;

        // 1) Multi-mod Act 2 ordering determinism (load-order independence + in-place mutation cache safety).
        var alphaAct2 = new SyntheticAlphaAct2();
        var zuluAct2 = new SyntheticZuluAct2();
        ActModel overgrowth = ModelDb.Act<Overgrowth>();
        ActModel underdocks = ModelDb.Act<Underdocks>();
        ActModel hive = ModelDb.Act<Hive>();
        ActModel depths = ModelDb.Act<ThingsDepths>();
        ActModel glory = ModelDb.Act<Glory>();

        ActModel[] loadOrderA = [overgrowth, underdocks, hive, zuluAct2, depths, alphaAct2, glory];
        ActModel[] loadOrderB = [glory, alphaAct2, depths, zuluAct2, hive, underdocks, overgrowth];
        ActModel[] sortedA = (ActModel[])buildCatalog.Invoke(null, [loadOrderA])!;
        ActModel[] sortedB = (ActModel[])buildCatalog.Invoke(null, [loadOrderB])!;
        Assert(sortedA.Select(a => a.Id).SequenceEqual(sortedB.Select(a => a.Id)),
            "DepthsActCatalogPatch produced different act orders for opposite multi-mod load orders.");
        ActModel[] act2Order = sortedA.Where(a => a.Index == 1).ToArray();
        Assert(act2Order.SequenceEqual([hive, alphaAct2, zuluAct2, depths]),
            $"Act 2 deterministic order mismatch: [{string.Join(", ", act2Order.Select(a => a.Id.Entry))}].");

        // In-place mutation of the same List<ActModel> with identical Count must NOT serve a stale cached array.
        var mutableSource = new List<ActModel> { overgrowth, underdocks, hive, alphaAct2, glory };
        object?[] firstPostfixArgs = [mutableSource];
        catalogPostfix.Invoke(null, firstPostfixArgs);
        ActModel[] firstResult = ((IEnumerable<ActModel>)firstPostfixArgs[0]!).ToArray();
        Assert(firstResult.Contains(alphaAct2) && !firstResult.Contains(zuluAct2) && firstResult.Contains(depths),
            "DepthsActCatalogPatch.Postfix did not include initial Act 2 set.");

        mutableSource[3] = zuluAct2;
        object?[] secondPostfixArgs = [mutableSource];
        catalogPostfix.Invoke(null, secondPostfixArgs);
        ActModel[] secondResult = ((IEnumerable<ActModel>)secondPostfixArgs[0]!).ToArray();
        Assert(secondResult.Contains(zuluAct2) && !secondResult.Contains(alphaAct2) && secondResult.Contains(depths),
            "DepthsActCatalogPatch.Postfix served a stale cached array after in-place element replacement.");

        // Out-of-order cached ModelDb._actsByIndex (even when ThingsDepths is present) must be invalidated.
        FieldInfo actsByIndexField = typeof(ModelDb).GetField("_actsByIndex", NonPublicStatic)!;
        actsByIndexField.SetValue(null, new List<List<ActModel>>
        {
            new() { overgrowth, underdocks },
            new() { depths, hive },
            new() { glory },
        });
        invalidateActsByIndex.Invoke(null, null);
        Assert(ModelDb.ActsByIndex[1][0] is Hive && ModelDb.ActsByIndex[1][1] is ThingsDepths,
            "InvalidateActsByIndexCache did not rebuild out-of-order Act 2 cache.");

        // 2) Anti-streak pity threshold = 2, 100-seed determinism, Daily exemption, and disk persistence.
        Assert(DepthsActPityTracker.PityMissThreshold == 2,
            $"Expected PityMissThreshold=2, got {DepthsActPityTracker.PityMissThreshold}.");
        Assert(DepthsActPityTracker.ConsecutiveNonDepthsAct2Visits == 0 && !DepthsActPityTracker.IsPityTriggered,
            "TestMode must keep DepthsActPityTracker isolated at 0 by default.");

        Type pityType = typeof(DepthsActPityTracker);
        MethodInfo configureForTest = pityType.GetMethod("ConfigureForTest", NonPublicStatic)!;
        MethodInfo reloadFromDiskForTest = pityType.GetMethod("ReloadFromDiskForTest", NonPublicStatic)!;
        MethodInfo resetForTest = pityType.GetMethod("ResetForTest", NonPublicStatic)!;
        MethodInfo recordAct2Outcome = pityType.GetMethod("RecordAct2Outcome", NonPublicStatic)!;
        MethodInfo recordAct2Entry = pityType.GetMethod("RecordAct2Entry", NonPublicStatic)!;
        MethodInfo pushRunStartGameMode = pityType.GetMethod("PushRunStartGameMode", NonPublicStatic)!;
        MethodInfo popRunStartGameMode = pityType.GetMethod("PopRunStartGameMode", NonPublicStatic)!;
        MethodInfo prepareRunForGameMode = typeof(MultiplayerConfig).GetMethod("PrepareRunForGameMode", NonPublicStatic)!;

        string pityStatePath = Path.Combine(OS.GetUserDataDir(), "mod_configs", "test_depths_pity.json");
        if (File.Exists(pityStatePath))
            File.Delete(pityStatePath);

        ResetAll();
        MultiplayerConfig.Clear();

        try
        {
            // Baseline (misses=0): normal 50/50 across 100 random seeds.
            configureForTest.Invoke(null, [true, pityStatePath, 0, null, true]);
            Assert(!DepthsActPityTracker.IsPityTriggered, "Misses=0 must not trigger pity.");
            var seenMiss0 = new HashSet<Type>();
            var baseline100 = new Dictionary<uint, (List<ActModel> Acts, int NextRng)>();
            for (uint seed = 1; seed <= 100; seed++)
            {
                var rng = new Rng(seed + 1000);
                List<ActModel> acts = ActModel.GetRandomList(rng, UnlockState.all, isMultiplayer: false).ToList();
                seenMiss0.Add(acts[1].GetType());
                baseline100[seed] = (acts, rng.NextInt());
            }
            Assert(seenMiss0.Contains(typeof(Hive)) && seenMiss0.Contains(typeof(ThingsDepths)),
                "Misses=0 did not roll both Hive and ThingsDepths across 100 seeds.");

            // Misses=1: still normal 50/50 matching baseline identically.
            configureForTest.Invoke(null, [true, pityStatePath, 1, null, true]);
            Assert(!DepthsActPityTracker.IsPityTriggered, "Misses=1 must not trigger pity.");
            var seenMiss1 = new HashSet<Type>();
            for (uint seed = 1; seed <= 100; seed++)
            {
                var rng = new Rng(seed + 1000);
                List<ActModel> acts = ActModel.GetRandomList(rng, UnlockState.all, isMultiplayer: false).ToList();
                seenMiss1.Add(acts[1].GetType());
                var (baseActs, baseRng) = baseline100[seed];
                Assert(acts[1].Id == baseActs[1].Id && rng.NextInt() == baseRng,
                    $"Misses=1 altered normal roll or RNG for seed {seed}.");
            }
            Assert(seenMiss1.Contains(typeof(Hive)) && seenMiss1.Contains(typeof(ThingsDepths)),
                "Misses=1 did not roll both Hive and ThingsDepths across 100 seeds.");

            // Misses=2: ALWAYS ThingsDepths across 100 random seeds with zero RNG drift.
            configureForTest.Invoke(null, [true, pityStatePath, 2, null, true]);
            Assert(DepthsActPityTracker.IsPityTriggered, "Misses=2 must activate pity.");
            for (uint seed = 1; seed <= 100; seed++)
            {
                var rng = new Rng(seed + 1000);
                List<ActModel> acts = ActModel.GetRandomList(rng, UnlockState.all, isMultiplayer: false).ToList();
                int nextRng = rng.NextInt();
                var (baseActs, baseRng) = baseline100[seed];
                Assert(acts[1] is ThingsDepths,
                    $"Misses=2 failed to force ThingsDepths for seed {seed} (got {acts[1].Id}).");
                Assert(acts[0].Id == baseActs[0].Id && acts[2].Id == baseActs[2].Id,
                    $"Misses=2 altered Act 1 or Act 3 for seed {seed}.");
                Assert(nextRng == baseRng,
                    $"Misses=2 drifted downstream RNG consumption for seed {seed}.");
            }

            // Daily run exemption: even with misses=2, GameMode.Daily does NOT force Depths.
            object dailyScope = pushRunStartGameMode.Invoke(null, [GameMode.Daily])!;
            try
            {
                var seenDaily = new HashSet<Type>();
                for (uint seed = 1; seed <= 64; seed++)
                {
                    List<ActModel> acts = ActModel.GetRandomList(new Rng(seed + 1000), UnlockState.all, isMultiplayer: false).ToList();
                    seenDaily.Add(acts[1].GetType());
                }
                Assert(seenDaily.Contains(typeof(Hive)) && seenDaily.Contains(typeof(ThingsDepths)),
                    "GameMode.Daily was unexpectedly overridden by Depths anti-streak pity.");
            }
            finally
            {
                popRunStartGameMode.Invoke(null, [dailyScope]);
            }

            // 3) Commit timing, Act 1 death preservation, save/reload dedup, Daily neutrality, and reset on Depths.
            configureForTest.Invoke(null, [true, pityStatePath, 0, null, true]);
            Assert((bool)recordAct2Outcome.Invoke(null, [hive, "PITY_RUN_1|1000", null])! &&
                   DepthsActPityTracker.ConsecutiveNonDepthsAct2Visits == 1,
                "First non-Depths Act 2 entry did not increment counter to 1.");
            Assert(!(bool)recordAct2Outcome.Invoke(null, [hive, "PITY_RUN_1|1000", null])! &&
                   DepthsActPityTracker.ConsecutiveNonDepthsAct2Visits == 1,
                "Re-entering the same Act 2 run key double-incremented the counter.");

            // Reload from disk and verify counter + runKey dedup survive restart.
            reloadFromDiskForTest.Invoke(null, null);
            Assert(DepthsActPityTracker.ConsecutiveNonDepthsAct2Visits == 1,
                "Disk reload did not restore ConsecutiveNonDepthsAct2Visits=1.");
            Assert(!(bool)recordAct2Outcome.Invoke(null, [hive, "PITY_RUN_1|1000", null])! &&
                   DepthsActPityTracker.ConsecutiveNonDepthsAct2Visits == 1,
                "Disk-reloaded LastRecordedRunKey failed to prevent duplicate count.");

            Assert((bool)recordAct2Outcome.Invoke(null, [hive, "PITY_RUN_2|2000", null])! &&
                   DepthsActPityTracker.ConsecutiveNonDepthsAct2Visits == 2 &&
                   DepthsActPityTracker.IsPityTriggered,
                "Second consecutive non-Depths Act 2 entry did not reach pity threshold 2.");

            // Act 1 death / never entering Act 2 must NOT consume or reset pity; Daily Act 2 is neutral;
            // entering Depths resets to 0; same RunState re-entry does not double-increment.
            RunState depthsRun = ProbeRuntimeApi.CreateForNewRun(
                [Player.CreateForNewRun<Ironclad>(UnlockState.all, 1UL)],
                [overgrowth.ToMutable(), depths.ToMutable(), glory.ToMutable()],
                [],
                GameMode.Standard,
                0,
                "PITY_ACT1_DEATH");
            RunState dailyDepthsRun = ProbeRuntimeApi.CreateForNewRun(
                [Player.CreateForNewRun<Ironclad>(UnlockState.all, 1UL)],
                [overgrowth.ToMutable(), depths.ToMutable(), glory.ToMutable()],
                [],
                GameMode.Daily,
                0,
                "PITY_DAILY_NEUTRAL");
            RunState sameHiveRun = ProbeRuntimeApi.CreateForNewRun(
                [Player.CreateForNewRun<Ironclad>(UnlockState.all, 1UL)],
                [overgrowth.ToMutable(), hive.ToMutable(), glory.ToMutable()],
                [],
                GameMode.Standard,
                0,
                "PITY_SAME_STATE");
            try
            {
                SetRunManagerStateForTest(depthsRun);
                recordAct2Entry.Invoke(null, [RunManager.Instance, 0]);
                Assert(DepthsActPityTracker.ConsecutiveNonDepthsAct2Visits == 2 && DepthsActPityTracker.IsPityTriggered,
                    "Entering Act 1 (without reaching Act 2) unexpectedly altered pity counter.");

                SetRunManagerStateForTest(dailyDepthsRun);
                recordAct2Entry.Invoke(null, [RunManager.Instance, 1]);
                Assert(DepthsActPityTracker.ConsecutiveNonDepthsAct2Visits == 2 && DepthsActPityTracker.IsPityTriggered,
                    "Entering Act 2 in GameMode.Daily unexpectedly altered pity counter.");

                SetRunManagerStateForTest(depthsRun);
                recordAct2Entry.Invoke(null, [RunManager.Instance, 1]);
                Assert(DepthsActPityTracker.ConsecutiveNonDepthsAct2Visits == 0 && !DepthsActPityTracker.IsPityTriggered,
                    "Reaching ThingsDepths in Act 2 did not reset pity counter to 0.");

                SetRunManagerStateForTest(sameHiveRun);
                recordAct2Entry.Invoke(null, [RunManager.Instance, 1]);
                recordAct2Entry.Invoke(null, [RunManager.Instance, 1]);
                Assert(DepthsActPityTracker.ConsecutiveNonDepthsAct2Visits == 1,
                    "Repeated Act 2 entry on the same RunState double-incremented the counter.");
            }
            finally
            {
                SetRunManagerStateForTest(null);
            }

            // 4) Multiplayer host pity sync round-trip via native NetMessageBus.
            typeof(MessageTypes).GetMethod("Initialize")?.Invoke(null, null);
            var bus = new NetMessageBus(new PacketReader(), new PacketWriter());
            TMessage RoundTripNet<TMessage>(TMessage message) where TMessage : struct, INetMessage
            {
                byte[] bytes = bus.SerializeMessage(1, message, out int length)[..length];
                Assert(bus.TryDeserializeMessage(bytes, out INetMessage? decoded, out ulong? sender) && sender == 1,
                    $"Native message bus could not round-trip {typeof(TMessage).Name}.");
                return (TMessage)decoded!;
            }

            // Case A: Host misses=2, Client misses=0 -> BOTH force ThingsDepths identically without toggling config.
            configureForTest.Invoke(null, [true, null, 2, null, true]);
            var (hostOn, hostOnWire) = ConfigNetworkFake.Host();
            MultiplayerConfig.Bind(hostOn);
            Assert(MultiplayerConfig.PrepareRun(hostOn), "Host could not prepare run with pity active.");
            Assert(hostOnWire.Sent.Last() is ThingsConfigSnapshotMessage,
                "PrepareRun must send ThingsConfigSnapshotMessage last on the wire.");
            ThingsDepthsPityMessage hostPityOn = hostOnWire.Sent.OfType<ThingsDepthsPityMessage>().Last();
            var hostFinalSnapOn = (ThingsConfigSnapshotMessage)hostOnWire.Sent.Last();
            Assert(hostPityOn.ForceDepths && MultiplayerConfig.SessionDepthsPityActive,
                "Host with misses=2 did not activate SessionDepthsPityActive.");
            Assert(!ThingsModConfig.GuaranteedDepthsEnabled,
                "Host Depths pity must not mutate the user-facing FeatureGuaranteedDepthsEnabled setting.");

            var hostOnResults = new List<(ModelId Act0, ModelId Act1, ModelId Act2, int NextRng)>();
            for (uint seed = 1; seed <= 64; seed++)
            {
                var rng = new Rng(seed + 5000);
                List<ActModel> acts = ActModel.GetRandomList(rng, UnlockState.all, isMultiplayer: true).ToList();
                Assert(acts[1] is ThingsDepths,
                    $"MP Host with pity=true failed to force ThingsDepths on seed {seed}.");
                hostOnResults.Add((acts[0].Id, acts[1].Id, acts[2].Id, rng.NextInt()));
            }
            MultiplayerConfig.Clear();

            configureForTest.Invoke(null, [true, null, 0, null, true]);
            var (clientOn, clientOnWire) = ConfigNetworkFake.Peer();
            MultiplayerConfig.Bind(clientOn);
            clientOnWire.Deliver(RoundTripNet(new ThingsDepthsPityMessage { Revision = 99, ForceDepths = false }), sender: 999);
            Assert(!MultiplayerConfig.HasDepthsPity, "Non-host sender was allowed to set Depths pity state.");
            clientOnWire.Deliver(RoundTripNet(hostPityOn));
            clientOnWire.Deliver(RoundTripNet(hostFinalSnapOn));
            Assert(MultiplayerConfig.PrepareRun(clientOn) && MultiplayerConfig.SessionDepthsPityActive &&
                   !ThingsModConfig.GuaranteedDepthsEnabled,
                "Client did not apply Host's active Depths pity snapshot cleanly.");
            for (uint seed = 1; seed <= 64; seed++)
            {
                var rng = new Rng(seed + 5000);
                List<ActModel> acts = ActModel.GetRandomList(rng, UnlockState.all, isMultiplayer: true).ToList();
                var expected = hostOnResults[(int)(seed - 1)];
                Assert(acts[0].Id == expected.Act0 &&
                       acts[1].Id == expected.Act1 &&
                       acts[2].Id == expected.Act2 &&
                       rng.NextInt() == expected.NextRng,
                    $"MP Client diverged from Host under active pity on seed {seed}.");
            }
            clientOnWire.Deliver(RoundTripNet(new ThingsDepthsPityMessage
            {
                Revision = hostPityOn.Revision + 1,
                ForceDepths = false,
            }));
            Assert(clientOnWire.DisconnectReason == NetError.ModMismatch && !MultiplayerConfig.IsActive,
                "Client accepted an illegal post-lock Depths pity flip.");
            MultiplayerConfig.Clear();

            // Case B: Host misses=0, Client misses=2 -> Client MUST follow Host (ForceDepths=false).
            configureForTest.Invoke(null, [true, null, 0, null, true]);
            var (hostOff, hostOffWire) = ConfigNetworkFake.Host();
            MultiplayerConfig.Bind(hostOff);
            Assert(MultiplayerConfig.PrepareRun(hostOff), "Host could not prepare run with pity inactive.");
            ThingsDepthsPityMessage hostPityOff = hostOffWire.Sent.OfType<ThingsDepthsPityMessage>().Last();
            var hostFinalSnapOff = (ThingsConfigSnapshotMessage)hostOffWire.Sent.Last();
            Assert(!hostPityOff.ForceDepths && !MultiplayerConfig.SessionDepthsPityActive,
                "Host with misses=0 unexpectedly activated SessionDepthsPityActive.");

            var hostOffResults = new List<(ModelId Act0, ModelId Act1, ModelId Act2, int NextRng)>();
            var seenHostOffAct2 = new HashSet<Type>();
            for (uint seed = 1; seed <= 64; seed++)
            {
                var rng = new Rng(seed + 7000);
                List<ActModel> acts = ActModel.GetRandomList(rng, UnlockState.all, isMultiplayer: true).ToList();
                seenHostOffAct2.Add(acts[1].GetType());
                hostOffResults.Add((acts[0].Id, acts[1].Id, acts[2].Id, rng.NextInt()));
            }
            Assert(seenHostOffAct2.Contains(typeof(Hive)) && seenHostOffAct2.Contains(typeof(ThingsDepths)),
                "MP Host with misses=0 did not roll both Hive and ThingsDepths.");
            MultiplayerConfig.Clear();

            configureForTest.Invoke(null, [true, null, 2, null, true]);
            Assert(DepthsActPityTracker.IsPityTriggered, "Client local pity setup failed.");
            var (clientOff, clientOffWire) = ConfigNetworkFake.Peer();
            MultiplayerConfig.Bind(clientOff);
            clientOffWire.Deliver(RoundTripNet(hostPityOff));
            clientOffWire.Deliver(RoundTripNet(hostFinalSnapOff));
            Assert(MultiplayerConfig.PrepareRun(clientOff) && !MultiplayerConfig.SessionDepthsPityActive,
                "Client did not follow Host's ForceDepths=false.");
            for (uint seed = 1; seed <= 64; seed++)
            {
                var rng = new Rng(seed + 7000);
                List<ActModel> acts = ActModel.GetRandomList(rng, UnlockState.all, isMultiplayer: true).ToList();
                var expected = hostOffResults[(int)(seed - 1)];
                Assert(acts[0].Id == expected.Act0 &&
                       acts[1].Id == expected.Act1 &&
                       acts[2].Id == expected.Act2 &&
                       rng.NextInt() == expected.NextRng,
                    $"MP Client with local misses=2 desynced from Host (misses=0) on seed {seed}.");
            }
            MultiplayerConfig.Clear();

            // Case C: Host misses=2 in GameMode.Daily -> Host sends ForceDepths=false.
            configureForTest.Invoke(null, [true, null, 2, null, true]);
            var (dailyHost, dailyHostWire) = ConfigNetworkFake.Host();
            Assert((bool)prepareRunForGameMode.Invoke(null, [dailyHost, GameMode.Daily, false])!,
                "Host could not prepare Daily run.");
            ThingsDepthsPityMessage dailyPity = dailyHostWire.Sent.OfType<ThingsDepthsPityMessage>().Last();
            Assert(!dailyPity.ForceDepths && !MultiplayerConfig.SessionDepthsPityActive,
                "MP Host unexpectedly activated Depths pity for GameMode.Daily.");
            MultiplayerConfig.Clear();

            GD.Print("Depths ordering & anti-streak pity: PASS");
        }
        finally
        {
            SetRunManagerStateForTest(null);
            MultiplayerConfig.Clear();
            resetForTest.Invoke(null, null);
            if (File.Exists(pityStatePath))
                File.Delete(pityStatePath);
            ResetAll();
        }
    }

    private void VerifyGuaranteedJourneyAndNewSystemToggles()
    {
        ResetAll();
        try
        {
            // 1. ActDepthsEnabled / ActJourneyEnabled <-> Guaranteed* linkage
            ThingsModConfig.SetValue(ThingsModConfig.FeatureGuaranteedDepthsEnabled, true);
            Assert(ThingsModConfig.IsActDepthsEnabled && ThingsModConfig.GuaranteedDepthsEnabled,
                "Guaranteed Depths must keep ActDepthsEnabled true.");
            ThingsModConfig.SetValue(ThingsModConfig.ActDepthsEnabled, false);
            Assert(!ThingsModConfig.IsActDepthsEnabled && !ThingsModConfig.GuaranteedDepthsEnabled,
                "Disabling ActDepthsEnabled must clear FeatureGuaranteedDepthsEnabled.");
            ThingsModConfig.SetValue(ThingsModConfig.FeatureGuaranteedDepthsEnabled, true);
            Assert(ThingsModConfig.IsActDepthsEnabled && ThingsModConfig.GuaranteedDepthsEnabled,
                "Enabling FeatureGuaranteedDepthsEnabled must auto-enable ActDepthsEnabled.");

            ThingsModConfig.SetValue(ThingsModConfig.FeatureGuaranteedJourneyEnabled, true);
            Assert(ThingsModConfig.IsActJourneyEnabled && ThingsModConfig.GuaranteedJourneyEnabled,
                "Guaranteed Journey must keep ActJourneyEnabled true.");
            ThingsModConfig.SetValue(ThingsModConfig.ActJourneyEnabled, false);
            Assert(!ThingsModConfig.IsActJourneyEnabled && !ThingsModConfig.GuaranteedJourneyEnabled,
                "Disabling ActJourneyEnabled must clear FeatureGuaranteedJourneyEnabled.");
            ThingsModConfig.SetValue(ThingsModConfig.FeatureGuaranteedJourneyEnabled, true);
            Assert(ThingsModConfig.IsActJourneyEnabled && ThingsModConfig.GuaranteedJourneyEnabled,
                "Enabling FeatureGuaranteedJourneyEnabled must auto-enable ActJourneyEnabled.");

            // 2. ActModel.GetRandomList honors Guaranteed Journey & Act disable while preserving RNG
            ResetAll();
            var baselineRng = new int[48];
            for (uint seed = 1; seed <= 48; seed++)
            {
                var rng = new Rng(seed + 4200);
                _ = ActModel.GetRandomList(rng, UnlockState.all, isMultiplayer: false).ToList();
                baselineRng[seed - 1] = rng.NextInt();
            }

            ThingsModConfig.SetValue(ThingsModConfig.FeatureGuaranteedJourneyEnabled, true);
            for (uint seed = 1; seed <= 48; seed++)
            {
                var rng = new Rng(seed + 4200);
                List<ActModel> acts = ActModel.GetRandomList(rng, UnlockState.all, isMultiplayer: false).ToList();
                Assert(acts[2] is STS2_Things.Acts.ThingsJourney,
                    $"Expected Act 3 ThingsJourney when guaranteed (seed={seed}, got {acts[2].GetType().Name}).");
                Assert(rng.NextInt() == baselineRng[seed - 1],
                    $"Guaranteed Journey drifted downstream RNG on seed {seed}.");
            }

            ThingsModConfig.SetValue(ThingsModConfig.ActDepthsEnabled, false);
            ThingsModConfig.SetValue(ThingsModConfig.ActJourneyEnabled, false);
            for (uint seed = 1; seed <= 48; seed++)
            {
                var rng = new Rng(seed + 4200);
                List<ActModel> acts = ActModel.GetRandomList(rng, UnlockState.all, isMultiplayer: false).ToList();
                Assert(acts[1] is not STS2_Things.Acts.ThingsDepths,
                    $"ActDepthsEnabled=false leaked ThingsDepths on seed {seed}.");
                Assert(acts[2] is not STS2_Things.Acts.ThingsJourney,
                    $"ActJourneyEnabled=false leaked ThingsJourney on seed {seed}.");
                Assert(rng.NextInt() == baselineRng[seed - 1],
                    $"Disabling custom acts drifted downstream RNG on seed {seed}.");
            }

            // 3. Crossroads toggle gates fresh runs without removing model registration
            ResetAll();
            RunState runWithCrossroads = RunState.CreateForTest(seed: "cfg-crossroads-on");
            Assert(STS2_Things.Map.Crossroads.Ledger(runWithCrossroads) is not null,
                "FeatureCrossroadsEnabled=true must attach ThingsCrossroads ledger.");
            ThingsModConfig.SetValue(ThingsModConfig.FeatureCrossroadsEnabled, false);
            RunState runWithoutCrossroads = RunState.CreateForTest(seed: "cfg-crossroads-off");
            Assert(STS2_Things.Map.Crossroads.Ledger(runWithoutCrossroads) is null,
                "FeatureCrossroadsEnabled=false must skip attaching ThingsCrossroads ledger.");

            // 4. Journey combat props toggle hot cache
            ThingsModConfig.SetValue(ThingsModConfig.FeatureJourneyCombatPropsEnabled, false);
            Assert(!ThingsModConfig.JourneyCombatPropsEnabled,
                "FeatureJourneyCombatPropsEnabled hot cache did not update to false.");

            // 5. Train encounter custom WeightPercent strongly biases JourneyEncounterRouter.PickFromSeededCycle
            ResetAll();
            MethodInfo pickMethod = typeof(STS2_Things.Map.Journey.JourneyEncounterRouter)
                .GetMethod("PickFromSeededCycle", BindingFlags.NonPublic | BindingFlags.Static)!;
            IReadOnlyList<EncounterModel> trainElites = STS2_Things.Acts.ThingsJourney.AllTrainEliteEncounters;
            Assert(trainElites.Count >= 3, $"Expected >= 3 train elites, got {trainElites.Count}.");
            ThingsModConfig.SetValue(ThingsModConfig.EncounterCorsairGalleonWeightPercent, 1000);
            int corsairHits = 0;
            for (uint s = 1; s <= 120; s++)
            {
                var picked = (EncounterModel?)pickMethod.Invoke(null, [trainElites, new Rng(s + 9100), 0]);
                if (picked is STS2_Things.Encounters.ThingsCorsairGalleonEncounter)
                    corsairHits++;
            }
            Assert(corsairHits >= 75,
                $"Expected CorsairGalleon weight=1000 to dominate train elite draws (>=75/120), got {corsairHits}.");

            // 6. ThingsWeightlessScale ActScopeKeys & Journey Train event UI grouping
            var scaleItem = ThingsSettingsCatalog.Events
                .First(e => e.Id == "weightless_scale");
            Assert(scaleItem.ActScopeKeys.Length == 2 && scaleItem.ActScopeKeys[0] == "journey",
                $"Expected weightless_scale ActScopeKeys[0] == 'journey', got '{string.Join(",", scaleItem.ActScopeKeys)}'.");
            int trainGroupCount = ThingsSettingsCatalog.Events
                .Count(e => e.GroupKey == "THINGS_CFG_ACT_JOURNEY_TRAIN");
            Assert(trainGroupCount == 9,
                $"Expected 9 events in THINGS_CFG_ACT_JOURNEY_TRAIN, got {trainGroupCount}.");
            var postbox = ThingsSettingsCatalog.Events
                .First(e => e.Id == "sunken_postbox");
            IReadOnlyList<(string ActScopeKey, double SharePercent)> postboxShares =
                ThingsSettingsCatalog.EstimateEventSharesByAct(postbox);
            Assert(postboxShares.Any(s => s.ActScopeKey == "journey_train"),
                "Expected sunken_postbox EstimateEventSharesByAct to tag its journey scope as 'journey_train'.");

            // 7. Journey AllEncounters / ModelDb.AllEncounters / UnlockState.all expose enabled Train
            // encounters during normal runtime (preventing third-party mods from misclassifying
            // railway combats as orphaned event combats), while ActModel.GenerateRooms isolates Corridor RoomSet.
            ResetAll();
            Type catalogType = typeof(STS2_ThingsInit).Assembly
                .GetType("STS2_Things.Hooks.MonsterEncounterCatalog", throwOnError: true)!;
            PropertyInfo isCorridorGenProp = catalogType.GetProperty(
                "IsJourneyCorridorRoomGenScope", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
            MethodInfo enterUnfiltered = catalogType.GetMethod(
                "EnterUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
            MethodInfo exitUnfiltered = catalogType.GetMethod(
                "ExitUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
            FieldInfo actRoomsField = typeof(ActModel).GetField("_rooms", BindingFlags.Instance | BindingFlags.NonPublic)!;

            var journeyPoolCheck = (STS2_Things.Acts.ThingsJourney)ModelDb.Act<STS2_Things.Acts.ThingsJourney>().ToMutable();
            EncounterModel[] runtimeJourney = journeyPoolCheck.AllEncounters.ToArray();
            foreach (EncounterModel trainEnc in STS2_Things.Acts.ThingsJourney.AllTrainRegularEncounters
                .Concat(STS2_Things.Acts.ThingsJourney.AllTrainEliteEncounters))
            {
                Assert(runtimeJourney.Any(e => e.Id == trainEnc.Id),
                    $"ThingsJourney.AllEncounters missing Train encounter {trainEnc.Id} during normal runtime.");
                Assert(ModelDb.AllEncounters.Any(e => e.Id == trainEnc.Id),
                    $"ModelDb.AllEncounters missing Train encounter {trainEnc.Id} during normal runtime.");
                Assert(UnlockState.all.HasSeenEncounter(trainEnc),
                    $"UnlockState.all missing Train encounter {trainEnc.Id}.");
            }

            journeyPoolCheck.GenerateRooms(new Rng(88421UL), UnlockState.all);
            Assert(!(bool)isCorridorGenProp.GetValue(null)!,
                "IsJourneyCorridorRoomGenScope leaked true after ThingsJourney.GenerateRooms.");
            var generatedRooms = (MegaCrit.Sts2.Core.Rooms.RoomSet)actRoomsField.GetValue(journeyPoolCheck)!;
            Assert(generatedRooms.normalEncounters.Count > 0 &&
                   generatedRooms.normalEncounters.All(e => !STS2_Things.Acts.ThingsJourney.IsTrainExclusiveNonBossEncounter(e)),
                "ThingsJourney.GenerateRooms leaked a Train-exclusive encounter into Corridor normalEncounters.");
            Assert(generatedRooms.eliteEncounters.Count > 0 &&
                   generatedRooms.eliteEncounters.All(e => !STS2_Things.Acts.ThingsJourney.IsTrainExclusiveNonBossEncounter(e)),
                "ThingsJourney.GenerateRooms leaked a Train-exclusive encounter into Corridor eliteEncounters.");

            // Post-GenerateRooms runtime queries must keep Train encounters visible (corridor cache stays isolated)
            Assert(journeyPoolCheck.AllEncounters.Any(e => e.Id == ModelDb.Encounter<ThingsFoghornSignalmanEncounter>().Id) &&
                   journeyPoolCheck.AllEncounters.Any(e => e.Id == ModelDb.Encounter<ThingsCoalbellyFurnaceEncounter>().Id),
                "ThingsJourney.AllEncounters lost Train encounters after GenerateRooms().");

            // Disabling a Train encounter hides it from filtered AllEncounters while UnfilteredCatalogScope keeps it
            ModelId signalmanId = ModelDb.Encounter<ThingsFoghornSignalmanEncounter>().Id;
            ThingsModConfig.SetValue(ThingsModConfig.EncounterFoghornSignalmanEnabled, false);
            Assert(journeyPoolCheck.AllEncounters.All(e => e.Id != signalmanId),
                "Disabling Signalman did not omit it from filtered ThingsJourney.AllEncounters.");
            enterUnfiltered.Invoke(null, null);
            try
            {
                Assert(journeyPoolCheck.AllEncounters.Any(e => e.Id == signalmanId),
                    "UnfilteredCatalogScope hid disabled Signalman.");
            }
            finally
            {
                exitUnfiltered.Invoke(null, null);
            }
            ResetAll();
            Assert(journeyPoolCheck.AllEncounters.Any(e => e.Id == signalmanId),
                "ResetAll did not restore Signalman to ThingsJourney.AllEncounters.");

            GD.Print("Guaranteed Journey, Act/Feature toggles & train encounter weights: PASS");
        }
        finally
        {
            ResetAll();
        }
    }

    private static void SetRunManagerStateForTest(RunState? state)
    {
        FieldInfo? stateField = typeof(RunManager).GetField("_state", BindingFlags.NonPublic | BindingFlags.Instance);
        if (stateField is not null)
        {
            stateField.SetValue(RunManager.Instance, state);
            return;
        }

        PropertyInfo? stateProp = typeof(RunManager).GetProperty("State", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        stateProp?.SetValue(RunManager.Instance, state);
    }

    private abstract class SyntheticModAct2 : ActModel
    {
        public override int Index => 1;
        public override bool IsDefault => false;
        public override Color MapTraveledColor => Colors.White;
        public override Color MapUntraveledColor => Colors.White;
        public override Color MapBgColor => Colors.White;
        public override string[] BgMusicOptions => [];
        public override string[] MusicBankPaths => [];
        public override string AmbientSfx => string.Empty;
        protected override int BaseNumberOfRooms => 14;
        public override string ChestSpineSkinNameNormal => string.Empty;
        public override string ChestSpineSkinNameStroke => string.Empty;
        public override string ChestOpenSfx => string.Empty;
        public override IEnumerable<EncounterModel> BossDiscoveryOrder => [];
        public override IEnumerable<AncientEventModel> AllAncients => [];
        public override IEnumerable<EventModel> AllEvents => [];
        public override IEnumerable<EncounterModel> GenerateAllEncounters() => [];
        public override bool IsUnlocked(UnlockState unlockState) => true;
        public override IEnumerable<AncientEventModel> GetUnlockedAncients(UnlockState state) => [];
        protected override void ApplyActDiscoveryOrderModifications(UnlockState unlockState) { }
        public override MapPointTypeCounts GetMapPointTypes(Rng mapRng) => ModelDb.Act<Hive>().GetMapPointTypes(mapRng);
    }

    private sealed class SyntheticAlphaAct2 : SyntheticModAct2 { }

    private sealed class SyntheticZuluAct2 : SyntheticModAct2 { }


    // ---- 门控集成（补丁已随 STS2_ThingsInit.Initialize 安装）----

    private static void VerifyCatalogGating()
    {
        Overgrowth act = (Overgrowth)ModelDb.Act<Overgrowth>().ToMutable();
        List<EncounterModel> encounters = act.GenerateAllEncounters().ToList();
        Assert(encounters.Any(e => e.Id == ModelDb.Encounter<ThingsOriginFogmogBossEncounter>().Id),
            "Origin Fogmog is missing from the default Overgrowth encounter pool.");
        Assert(encounters.Any(e => e.Id == ModelDb.Encounter<ThingsScaleBeetleBossEncounter>().Id),
            "Scale Beetle is missing from the default Overgrowth encounter pool.");

        ThingsModConfig.SetValue(ThingsModConfig.BossOriginFogmogEnabled, false);
        encounters = act.GenerateAllEncounters().ToList();
        Assert(encounters.All(e => e.Id != ModelDb.Encounter<ThingsOriginFogmogBossEncounter>().Id),
            "Disabled Origin Fogmog is still in the Overgrowth encounter pool.");
        Assert(encounters.Any(e => e.Id == ModelDb.Encounter<ThingsScaleBeetleBossEncounter>().Id),
            "Disabling Origin Fogmog removed Scale Beetle.");
        ResetAll();
    }

    private static void VerifyDepthsEncounterGatingAndFallback()
    {
        ResetAll();
        Type catalogType = typeof(STS2_ThingsInit).Assembly
            .GetType("STS2_Things.Hooks.MonsterEncounterCatalog", throwOnError: true)!;
        MethodInfo enterUnfiltered = catalogType.GetMethod(
            "EnterUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo exitUnfiltered = catalogType.GetMethod(
            "ExitUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;
        PropertyInfo isUnfilteredProp = catalogType.GetProperty(
            "IsUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;

        ModelId[] allSixWeakIds =
        [
            ModelDb.Encounter<ThingsLanternFishWeak>().Id,
            ModelDb.Encounter<ThingsSanguineLeechWeak>().Id,
            ModelDb.Encounter<ThingsCaveMawWeak>().Id,
            ModelDb.Encounter<ThingsFleetingEchoWeak>().Id,
            ModelDb.Encounter<ThingsSnailTrioWeak>().Id,
            ModelDb.Encounter<ThingsScalePeelerWeak>().Id,
        ];
        ModelId lanternWeakId = allSixWeakIds[0];

        try
        {
            ThingsDepths depths = (ThingsDepths)ModelDb.Act<ThingsDepths>().ToMutable();
            HashSet<ModelId> defaultIds = depths.GenerateAllEncounters().Select(e => e.Id).ToHashSet();
            foreach (ModelId weakId in allSixWeakIds)
            {
                Assert(defaultIds.Contains(weakId),
                    $"Default ThingsDepths.GenerateAllEncounters() is missing weak encounter {weakId}.");
            }

            // Disable 1 weak encounter -> omitted normally, kept under IsUnfilteredCatalogScope.
            ThingsModConfig.SetValue(ThingsModConfig.EncounterLanternFishWeakEnabled, false);
            HashSet<ModelId> filteredIds = depths.GenerateAllEncounters().Select(e => e.Id).ToHashSet();
            Assert(!filteredIds.Contains(lanternWeakId),
                "Disabled ThingsLanternFishWeak was not omitted from ThingsDepths.GenerateAllEncounters().");
            foreach (ModelId otherWeakId in allSixWeakIds.Skip(1))
            {
                Assert(filteredIds.Contains(otherWeakId),
                    $"Disabling ThingsLanternFishWeak unexpectedly removed {otherWeakId}.");
            }

            enterUnfiltered.Invoke(null, null);
            try
            {
                Assert((bool)isUnfilteredProp.GetValue(null)!,
                    "MonsterEncounterCatalog.IsUnfilteredCatalogScope did not become true.");
                HashSet<ModelId> unfilteredIds = depths.GenerateAllEncounters().Select(e => e.Id).ToHashSet();
                Assert(unfilteredIds.Contains(lanternWeakId),
                    "Unfiltered catalog scope hid disabled ThingsLanternFishWeak in ThingsDepths.");
            }
            finally
            {
                exitUnfiltered.Invoke(null, null);
            }
            Assert(!(bool)isUnfilteredProp.GetValue(null)!,
                "MonsterEncounterCatalog.IsUnfilteredCatalogScope leaked after exit.");
            Assert(depths.GenerateAllEncounters().All(e => e.Id != lanternWeakId),
                "Exiting unfiltered scope did not restore Depths encounter gating.");

            // Disable ALL 6 Depths weak encounters -> fallback yields all 6 weak encounters (never empty).
            ThingsModConfig.SetValues(new Dictionary<string, object?>
            {
                [ThingsModConfig.EncounterLanternFishWeakEnabled] = false,
                [ThingsModConfig.EncounterSanguineLeechWeakEnabled] = false,
                [ThingsModConfig.EncounterCaveMawWeakEnabled] = false,
                [ThingsModConfig.EncounterFleetingEchoWeakEnabled] = false,
                [ThingsModConfig.EncounterSnailTrioWeakEnabled] = false,
                [ThingsModConfig.EncounterScalePeelerWeakEnabled] = false,
            });
            HashSet<ModelId> fallbackIds = depths.GenerateAllEncounters().Select(e => e.Id).ToHashSet();
            foreach (ModelId weakId in allSixWeakIds)
            {
                Assert(fallbackIds.Contains(weakId),
                    $"All-disabled Depths weak bucket fallback failed to yield {weakId}.");
            }

            ThingsDepths generatedDepths = (ThingsDepths)ModelDb.Act<ThingsDepths>().ToMutable();
            generatedDepths.GenerateRooms(new Rng(42), UnlockState.all);
            EncounterModel firstMonster = generatedDepths.PullNextEncounter(RoomType.Monster);
            Assert(firstMonster is not null && allSixWeakIds.Contains(firstMonster.Id),
                $"All-disabled Depths weak fallback did not populate a playable weak encounter (got {firstMonster?.Id}).");
        }
        finally
        {
            ResetAll();
        }
    }

    private static void VerifyBossWeightOverridesIsolation()
    {
        ResetAll();
        try
        {
            Assert(!ThingsModConfig.HasBossWeightOverrides(ThingsModConfig.SlotOvergrowth),
                "Default config must report HasBossWeightOverrides(Overgrowth)=false.");
            ThingsModConfig.SetValue(ThingsModConfig.BossOriginFogmogStatPercent, 150);
            Assert(ThingsModConfig.HasAnyMonsterStatOverride,
                "Setting BossOriginFogmogStatPercent=150 must set HasAnyMonsterStatOverride=true.");
            Assert(!ThingsModConfig.HasBossWeightOverrides(ThingsModConfig.SlotOvergrowth),
                "Changing ONLY BossOriginFogmogStatPercent must NOT trigger HasBossWeightOverrides(Overgrowth).");
            Assert(ModelDb.Act<Overgrowth>().BossDiscoveryOrder.Any(),
                "Changing ONLY BossOriginFogmogStatPercent unexpectedly emptied Overgrowth.BossDiscoveryOrder.");

            ThingsModConfig.SetValue(ThingsModConfig.BossOriginFogmogWeightPercent, 200);
            Assert(ThingsModConfig.HasBossWeightOverrides(ThingsModConfig.SlotOvergrowth),
                "Changing BossOriginFogmogWeightPercent=200 must report HasBossWeightOverrides(Overgrowth)=true.");
        }
        finally
        {
            ResetAll();
        }
    }

    private static void VerifyMonsterStatScaling()
    {
        ResetAll();
        PropertyInfo? ascensionProp = typeof(RunManager).GetProperty("AscensionManager");
        object? originalAscension = ascensionProp?.GetValue(RunManager.Instance);
        ulong? originalNetId = LocalContext.NetId;

        static (RunState Run, CombatState Combat, Player Player, Creature Boss) CreateScaleBeetleCombat(string seed)
        {
            Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 701UL);
            RunState run = RunState.CreateForTest([player], seed: seed);
#if STS2_V113_1
            foreach (RunModel runModel in run.RunModels)
                runModel.OnRunCreated(run);
#endif
            SetRunManagerStateForTest(run);
            var encounter = (ThingsScaleBeetleBossEncounter)ModelDb.Encounter<ThingsScaleBeetleBossEncounter>().ToMutable();
            var room = new CombatRoom(encounter, run);
            run.PushRoom(room);
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            Creature boss = room.CombatState.CreateCreature(
                ModelDb.Monster<ThingsScaleBeetle>().ToMutable(), CombatSide.Enemy, "scale_beetle");
            room.CombatState.AddCreature(boss);
            return (run, room.CombatState, player, boss);
        }

        try
        {
            ascensionProp?.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(0));
            EncounterModel canonicalEncounter = ModelDb.Encounter<ThingsScaleBeetleBossEncounter>();
            Assert(!ThingsModConfig.HasAnyMonsterStatOverride,
                "Default config must report HasAnyMonsterStatOverride=false.");
            Assert(EncounterSelectionPolicy.GetStatMultiplier(canonicalEncounter) == 1m,
                $"Default Scale Beetle stat multiplier must be 1m, got {EncounterSelectionPolicy.GetStatMultiplier(canonicalEncounter)}.");

            var (_, combat100, player100, boss100) = CreateScaleBeetleCombat("STAT_SCALING_PROBE");
            Assert(boss100.MaxHp > 0 && boss100.CurrentHp == boss100.MaxHp &&
                   boss100.MonsterMaxHpBeforeModification == boss100.MaxHp,
                $"Baseline 100% Scale Beetle HP invariants failed: MaxHp={boss100.MaxHp}, Cur={boss100.CurrentHp}, BeforeMod={boss100.MonsterMaxHpBeforeModification}.");
            LocalContext.NetId = player100.NetId;
            Assert(new SingleAttackIntent(12).GetSingleDamage([player100.Creature], boss100) == 12,
                "Baseline 100% intent preview did not report 12 damage.");
            Assert(Hook.ModifyBlock(combat100, boss100, 14m, ValueProp.Move, null, null, out _) == 14m,
                "Baseline 100% Hook.ModifyBlock did not report 14 block.");

            // Scale Scale Beetle to 150% overall stats.
            ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleStatPercent, 150);
            Assert(ThingsModConfig.HasAnyMonsterStatOverride,
                "Setting BossScaleBeetleStatPercent=150 did not flip HasAnyMonsterStatOverride to true.");
            Assert(EncounterSelectionPolicy.GetStatMultiplier(canonicalEncounter) == 1.5m,
                $"Expected GetStatMultiplier=1.5m, got {EncounterSelectionPolicy.GetStatMultiplier(canonicalEncounter)}.");

            var (run150, combat150, player150, boss150) = CreateScaleBeetleCombat("STAT_SCALING_PROBE");
            int expectedMaxHp = Math.Max(1, (int)Math.Round(boss100.MaxHp * 1.5m, MidpointRounding.AwayFromZero));
            int expectedBeforeMod = Math.Max(1, (int)Math.Round(boss100.MonsterMaxHpBeforeModification!.Value * 1.5m, MidpointRounding.AwayFromZero));
            Assert(boss150.MaxHp == expectedMaxHp && boss150.CurrentHp == expectedMaxHp,
                $"150% Scale Beetle HP mismatch: expected {expectedMaxHp}, got MaxHp={boss150.MaxHp}, Cur={boss150.CurrentHp}.");
            Assert(boss150.MonsterMaxHpBeforeModification == expectedBeforeMod,
                $"150% Scale Beetle MonsterMaxHpBeforeModification mismatch: expected {expectedBeforeMod}, got {boss150.MonsterMaxHpBeforeModification}.");

            // Direct ThingsMonsterStatScalingPolicy checks.
            ThingsMonsterStatScalingPolicy policy = ModelDb.Modifier<ThingsMonsterStatScalingPolicy>();
            Assert(policy.ModifyDamageMultiplicative(player150.Creature, 12m, ValueProp.Move, boss150, null, null) == 1.5m,
                "ThingsMonsterStatScalingPolicy must return 1.5m for enemy ValueProp.Move attack.");
            Assert(policy.ModifyDamageMultiplicative(boss150, 12m, ValueProp.Move, player150.Creature, null, null) == 1m,
                "ThingsMonsterStatScalingPolicy must return 1m for player attacks.");
            Assert(policy.ModifyDamageMultiplicative(player150.Creature, 12m, ValueProp.Unpowered, boss150, null, null) == 1m,
                "ThingsMonsterStatScalingPolicy must return 1m for ValueProp.Unpowered damage.");
            Assert(policy.ModifyBlockMultiplicative(boss150, 14m, ValueProp.Move, null, null) == 1.5m,
                "ThingsMonsterStatScalingPolicy must return 1.5m for enemy ValueProp.Move block.");
            Assert(policy.ModifyBlockMultiplicative(boss150, 14m, ValueProp.Unpowered, null, null) == 1m,
                "ThingsMonsterStatScalingPolicy must return 1m for enemy ValueProp.Unpowered block.");
            Assert(policy.ModifyBlockMultiplicative(player150.Creature, 14m, ValueProp.Move, null, null) == 1m,
                "ThingsMonsterStatScalingPolicy must return 1m for player block.");

            // Native CombatState hook dispatch + Intent preview checks.
            CombatManager.Instance.SetUpCombat(combat150);
            LocalContext.NetId = player150.NetId;
            int scaledIntent = new SingleAttackIntent(12).GetSingleDamage([player150.Creature], boss150);
            Assert(scaledIntent == 18,
                $"150% Scale Beetle intent preview expected 18 damage (12 * 1.5), got {scaledIntent}.");
            decimal scaledDamage = Hook.ModifyDamage(
                run150, combat150, player150.Creature, boss150, 12m, ValueProp.Move, null, null,
                ModifyDamageHookType.All, CardPreviewMode.None, out _);
            decimal unpoweredDamage = Hook.ModifyDamage(
                run150, combat150, player150.Creature, boss150, 12m, ValueProp.Unpowered, null, null,
                ModifyDamageHookType.All, CardPreviewMode.None, out _);
            decimal playerDamage = Hook.ModifyDamage(
                run150, combat150, boss150, player150.Creature, 12m, ValueProp.Move, null, null,
                ModifyDamageHookType.All, CardPreviewMode.None, out _);
            decimal scaledBlock = Hook.ModifyBlock(combat150, boss150, 14m, ValueProp.Move, null, null, out _);
            decimal unpoweredBlock = Hook.ModifyBlock(combat150, boss150, 14m, ValueProp.Unpowered, null, null, out _);
            decimal playerBlock = Hook.ModifyBlock(combat150, player150.Creature, 14m, ValueProp.Move, null, null, out _);
            Assert(scaledDamage == 18m && unpoweredDamage == 12m && playerDamage == 12m,
                $"150% Hook.ModifyDamage mismatch: enemyMove={scaledDamage}, unpowered={unpoweredDamage}, player={playerDamage}.");
            Assert(scaledBlock == 21m && unpoweredBlock == 14m && playerBlock == 14m,
                $"150% Hook.ModifyBlock mismatch: enemyMove={scaledBlock}, unpowered={unpoweredBlock}, player={playerBlock}.");

            // Reset single key via ResetKeysToDefaults -> active combat keeps its spawn-time 150% snapshot,
            // while global config and any newly spawned combat return to 100% (HasAnyMonsterStatOverride=false).
            ThingsModConfig.ResetKeysToDefaults(ThingsModConfig.BossScaleBeetleStatPercent);
            Assert(ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleStatPercent) == 100 &&
                   !ThingsModConfig.HasAnyMonsterStatOverride &&
                   EncounterSelectionPolicy.GetStatMultiplier(canonicalEncounter) == 1m,
                "ResetKeysToDefaults(BossScaleBeetleStatPercent) did not restore 100% / HasAnyMonsterStatOverride=false.");
            Assert(new SingleAttackIntent(12).GetSingleDamage([player150.Creature], boss150) == 18,
                "Active combat intent preview drifted mid-combat instead of keeping spawn-time 150% snapshot.");

            try
            {
                CombatManager.Instance.Reset(graceful: false);
            }
            catch (NullReferenceException)
            {
                // Headless config probe does not initialize full combat UI/action queues.
            }
            Player player100After = Player.CreateForNewRun<Ironclad>(UnlockState.all, 913UL);
            RunState run100After = RunState.CreateForTest([player100After], seed: "STAT_SCALE_100_AFTER");
            var encounter100After = (EncounterModel)canonicalEncounter.ToMutable();
            var combat100After = new CombatState(encounter100After, run100After, [], []);
            combat100After.AddPlayer(player100After);
            Creature boss100After = combat100After.CreateCreature(
                ModelDb.Monster<ThingsScaleBeetle>().ToMutable(), CombatSide.Enemy, "boss");
            combat100After.AddCreature(boss100After);
            CombatManager.Instance.SetUpCombat(combat100After);
            LocalContext.NetId = player100After.NetId;
            Assert(new SingleAttackIntent(12).GetSingleDamage([player100After.Creature], boss100After) == 12,
                "Newly spawned combat after ResetKeysToDefaults did not return to 12 damage.");
        }
        finally
        {
            try
            {
                try
            {
                CombatManager.Instance.Reset(graceful: false);
            }
            catch (NullReferenceException)
            {
                // Headless config probe does not initialize full combat UI/action queues.
            }
            }
            catch (NullReferenceException)
            {
                // Headless config probe does not initialize full combat UI/action queues;
                // CancelCombat already nulled _turnState/_state before touching room queues.
            }
            LocalContext.NetId = originalNetId;
            SetRunManagerStateForTest(null);
            if (ascensionProp is not null && originalAscension is not null)
                ascensionProp.SetValue(RunManager.Instance, originalAscension);
            ResetAll();
        }
    }

    private static void VerifyBossForcing()
    {
        Overgrowth act = (Overgrowth)ModelDb.Act<Overgrowth>().ToMutable();
        ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleForced, true);
        List<EncounterModel> bosses = act.BossDiscoveryOrder.ToList();
        Assert(bosses.Count == 1 &&
               bosses[0].Id == ModelDb.Encounter<ThingsScaleBeetleBossEncounter>().Id,
            $"Forced Scale Beetle produced {bosses.Count} boss candidate(s); expected only Scale Beetle.");
        ResetAll();

        // 无强制时：禁用项从 Boss 候选移除，其余保留。
        ThingsModConfig.SetValue(ThingsModConfig.BossOriginFogmogEnabled, false);
        bosses = act.BossDiscoveryOrder.ToList();
        Assert(bosses.All(b => b.Id != ModelDb.Encounter<ThingsOriginFogmogBossEncounter>().Id),
            "Disabled Origin Fogmog is still a boss candidate.");
        Assert(bosses.Any(b => b.Id == ModelDb.Encounter<ThingsScaleBeetleBossEncounter>().Id),
            "Disabling Origin Fogmog removed Scale Beetle from boss candidates.");
        ResetAll();
    }

    private static void VerifyEventGating()
    {
        Overgrowth act = (Overgrowth)ModelDb.Act<Overgrowth>().ToMutable();
        List<EventModel> events = act.AllEvents.ToList();
        Assert(events.Any(e => e.Id == ModelDb.Event<ThingsBackrooms>().Id),
            "The ThingsBackrooms event is missing from the default Overgrowth events.");
        Assert(events.Any(e => e.Id == ModelDb.Event<ThingsCuttingItClose>().Id),
            "Cutting It Close is missing from the default Overgrowth events.");

        ThingsModConfig.SetValue(ThingsModConfig.EventBackroomsEnabled, false);
        events = act.AllEvents.ToList();
        Assert(events.All(e => e.Id != ModelDb.Event<ThingsBackrooms>().Id),
            "The disabled ThingsBackrooms event is still offered in Overgrowth events.");
        Assert(events.Any(e => e.Id == ModelDb.Event<ThingsCuttingItClose>().Id),
            "Disabling the ThingsBackrooms event removed Cutting It Close.");
        ResetAll();

        Hive hive = (Hive)ModelDb.Act<Hive>().ToMutable();
        Assert(hive.AllEvents.Any(e => e.Id == ModelDb.Event<ThingsMedusa>().Id),
            "The ThingsMedusa event is missing from the default Hive events.");
        ThingsModConfig.SetValue(ThingsModConfig.EventMedusaEnabled, false);
        Assert(hive.AllEvents.All(e => e.Id != ModelDb.Event<ThingsMedusa>().Id),
            "The disabled ThingsMedusa event is still offered in Hive events.");
        ResetAll();
    }

    private static void VerifyEventWeightedShuffleAndShareEstimates()
    {
        ResetAll();
        try
        {
            EventModel[] depthsEvents = ModelDb.Act<ThingsDepths>().AllEvents.ToArray();
            EventModel[] overgrowthEvents = ModelDb.Act<Overgrowth>().AllEvents.ToArray();
            Assert(depthsEvents.Length >= 10 && overgrowthEvents.Length >= 5,
                $"Unexpected event pool sizes: depths={depthsEvents.Length}, overgrowth={overgrowthEvents.Length}.");

            // 1) Default weights (100): WeightedShuffleEvents matches vanilla UnstableShuffle identically with zero RNG drift.
            foreach (EventModel[] pool in new[] { depthsEvents, overgrowthEvents })
            {
                for (uint seed = 1; seed <= 20; seed++)
                {
                    List<EventModel> weighted = [.. pool];
                    List<EventModel> vanilla = [.. pool];
                    var weightedRng = new Rng(seed + 300);
                    var vanillaRng = new Rng(seed + 300);
                    EventSelectionPolicy.WeightedShuffleEvents(weighted, weightedRng);
                    vanilla.UnstableShuffle(vanillaRng);
                    Assert(weighted.Select(e => e.Id).SequenceEqual(vanilla.Select(e => e.Id)),
                        $"Default-weight WeightedShuffleEvents diverged from UnstableShuffle on seed {seed}.");
                    Assert(weightedRng.NextInt() == vanillaRng.NextInt(),
                        $"Default-weight WeightedShuffleEvents drifted RNG state on seed {seed}.");
                }
            }

            // 2) Boosted 10x weight (1000) across 100 seeds: lands in first 3 positions >3x baseline (and deterministic).
            ModelId targetEventId = ModelDb.Event<ThingsEchoingWell>().Id;
            int baselineTop3 = 0;
            var baselineNextRng = new Dictionary<uint, int>(100);
            for (uint seed = 1; seed <= 100; seed++)
            {
                List<EventModel> list = [.. depthsEvents];
                var rng = new Rng(seed + 1700);
                EventSelectionPolicy.WeightedShuffleEvents(list, rng);
                baselineNextRng[seed] = rng.NextInt();
                if (list.Take(3).Any(e => e.Id == targetEventId))
                    baselineTop3++;
            }

            ThingsModConfig.SetValue(ThingsModConfig.EventEchoingWellWeightPercent, 1000);
            int boostedTop3 = 0;
            for (uint seed = 1; seed <= 100; seed++)
            {
                List<EventModel> listA = [.. depthsEvents];
                List<EventModel> listB = [.. depthsEvents];
                var rngA = new Rng(seed + 1700);
                var rngB = new Rng(seed + 1700);
                EventSelectionPolicy.WeightedShuffleEvents(listA, rngA);
                EventSelectionPolicy.WeightedShuffleEvents(listB, rngB);
                int nextRngA = rngA.NextInt();
                int nextRngB = rngB.NextInt();
                Assert(listA.Select(e => e.Id).SequenceEqual(listB.Select(e => e.Id)) && nextRngA == nextRngB,
                    $"WeightedShuffleEvents is not seed-deterministic on seed {seed}.");
#if STS2_V114_0
                Assert(nextRngA == baselineNextRng[seed],
                    $"Custom-weight WeightedShuffleEvents drifted parent RNG on seed {seed}.");
#endif
                if (listA.Take(3).Any(e => e.Id == targetEventId))
                    boostedTop3++;
            }
            Assert(boostedTop3 > baselineTop3 * 3 && boostedTop3 >= 50,
                $"10x event weight did not significantly boost top-3 frequency: baseline={baselineTop3}/100, boosted={boostedTop3}/100.");
            GD.Print($"Event weighted shuffle: baseline top-3={baselineTop3}/100, 10x boosted top-3={boostedTop3}/100");
            ThingsModConfig.SetValue(ThingsModConfig.EventEchoingWellWeightPercent, 100);

            // 3) Zero weight excludes event from ActModel.AllEvents.
            ThingsModConfig.SetValue(ThingsModConfig.EventBackroomsWeightPercent, 0);
            Assert(ModelDb.Act<Overgrowth>().AllEvents.All(e => e.Id != ModelDb.Event<ThingsBackrooms>().Id),
                "Zero-weight ThingsBackrooms was not excluded from Overgrowth.AllEvents.");
            ThingsModConfig.SetValue(ThingsModConfig.EventEchoingWellWeightPercent, 0);
            Assert(ModelDb.Act<ThingsDepths>().AllEvents.All(e => e.Id != targetEventId),
                "Zero-weight ThingsEchoingWell was not excluded from ThingsDepths.AllEvents.");
            ThingsModConfig.SetValue(ThingsModConfig.EventBackroomsWeightPercent, 100);
            ThingsModConfig.SetValue(ThingsModConfig.EventEchoingWellWeightPercent, 100);
            Assert(ModelDb.Act<Overgrowth>().AllEvents.Any(e => e.Id == ModelDb.Event<ThingsBackrooms>().Id) &&
                   ModelDb.Act<ThingsDepths>().AllEvents.Any(e => e.Id == targetEventId),
                "Restoring event weight to 100 did not restore events to ActModel.AllEvents.");

            // 4) ThingsSettingsCatalog.EstimateEventSharePercent: 0 when off/0-weight, monotonic with weight, Depths sum ~100%.
            EventConfigItem echoingWellItem = ThingsSettingsCatalog.Events.Single(e => e.Id == "echoing_well");
            double share100 = ThingsSettingsCatalog.EstimateEventSharePercent(echoingWellItem);
            Assert(share100 > 0.0, $"Enabled event share must be positive, got {share100}.");

            ThingsModConfig.SetValue(ThingsModConfig.EventEchoingWellEnabled, false);
            Assert(ThingsSettingsCatalog.EstimateEventSharePercent(echoingWellItem) == 0.0,
                "Disabled event must estimate 0.0% share.");
            ThingsModConfig.SetValue(ThingsModConfig.EventEchoingWellEnabled, true);

            ThingsModConfig.SetValue(ThingsModConfig.EventEchoingWellWeightPercent, 0);
            Assert(ThingsSettingsCatalog.EstimateEventSharePercent(echoingWellItem) == 0.0,
                "Zero-weight event must estimate 0.0% share.");

            ThingsModConfig.SetValue(ThingsModConfig.EventEchoingWellWeightPercent, 500);
            double share500 = ThingsSettingsCatalog.EstimateEventSharePercent(echoingWellItem);
            Assert(share500 > share100,
                $"Raising event weight from 100 to 500 did not increase estimated share: 100->{share100:F2}%, 500->{share500:F2}%.");
            ThingsModConfig.SetValue(ThingsModConfig.EventEchoingWellWeightPercent, 100);

            EventConfigItem[] depthsCatalogItems = ThingsSettingsCatalog.Events
                .Where(e => e.ActScopeKeys.Contains("depths"))
                .ToArray();
            double defaultDepthsShareSum = depthsCatalogItems
                .Sum(item => ThingsSettingsCatalog.EstimateEventSharePercent(item, "depths"));
            Assert(Math.Abs(defaultDepthsShareSum - 100.0) <= 0.5,
                $"Enabled Depths event shares must sum to ~100% (±0.5%), got {defaultDepthsShareSum:F3}%.");

            ThingsModConfig.SetValue(ThingsModConfig.EventEchoingWellEnabled, false);
            ThingsModConfig.SetValue(ThingsModConfig.EventPoliteMawWeightPercent, 400);
            double customDepthsShareSum = depthsCatalogItems
                .Sum(item => ThingsSettingsCatalog.EstimateEventSharePercent(item, "depths"));
            Assert(Math.Abs(customDepthsShareSum - 100.0) <= 0.5,
                $"Custom-weight enabled Depths event shares must still sum to ~100% (±0.5%), got {customDepthsShareSum:F3}%.");
        }
        finally
        {
            ResetAll();
        }
    }

    private static void VerifyCardPoolGating()
    {
        CardPoolModel ironclad = ModelDb.CardPool<IroncladCardPool>();
        CardPoolModel defect = ModelDb.CardPool<DefectCardPool>();
        CardPoolModel silent = ModelDb.CardPool<SilentCardPool>();
        CardPoolModel necrobinder = ModelDb.CardPool<NecrobinderCardPool>();
        CardPoolModel eventPool = ModelDb.CardPool<EventCardPool>();
        CardPoolModel tokenPool = ModelDb.CardPool<TokenCardPool>();

        ModelId collisionId = ModelDb.Card<ThingsCollision>().Id;
        ModelId reuseId = ModelDb.Card<ThingsReuse>().Id;
        ModelId geneReprogrammingId = ModelDb.Card<ThingsGeneReprogramming>().Id;
        ModelId computeReallocationId = ModelDb.Card<ThingsComputeReallocation>().Id;
        ModelId soulfyshId = ModelDb.Card<ThingsSoulfyshDisease>().Id;
        ModelId packUpId = ModelDb.Card<ThingsPackUp>().Id;
        ModelId destroyEvidenceId = ModelDb.Card<ThingsDestroyEvidence>().Id;
        ModelId pamperId = ModelDb.Card<ThingsPamper>().Id;
        ModelId soulPlunderId = ModelDb.Card<ThingsSoulPlunder>().Id;
        ModelId surrenderId = ModelDb.Card<ThingsSurrender>().Id;
        ModelId leechParasiteId = ModelDb.Card<ThingsLeechParasite>().Id;

        static bool HasCard(CardPoolModel pool, ModelId id) =>
            pool.GetUnlockedCards(UnlockState.all, CardMultiplayerConstraint.None).Any(card => card.Id == id);

        // 1) 默认状态：9 张自制职业牌均在各自卡池中。
        Assert(HasCard(ironclad, collisionId), "ThingsCollision missing from default IroncladCardPool.");
        Assert(HasCard(defect, reuseId) && HasCard(defect, geneReprogrammingId) && HasCard(defect, computeReallocationId),
            "Defect custom cards missing from default DefectCardPool.");
        Assert(HasCard(silent, soulfyshId) && HasCard(silent, packUpId) && HasCard(silent, destroyEvidenceId),
            "Silent custom cards missing from default SilentCardPool.");
        Assert(HasCard(necrobinder, pamperId) && HasCard(necrobinder, soulPlunderId),
            "Necrobinder custom cards missing from default NecrobinderCardPool.");
        Assert(HasCard(eventPool, surrenderId), "ThingsSurrender missing from EventCardPool.");
        Assert(HasCard(tokenPool, leechParasiteId), "ThingsLeechParasite missing from TokenCardPool.");

        // 2) 单卡禁用：仅移除对应卡牌，其余自制牌、AllCards 与 ModelDb.AllCards 保持完整。
        ThingsModConfig.SetValue(ThingsModConfig.CardSoulfyshDiseaseEnabled, false);
        Assert(!HasCard(silent, soulfyshId), "Disabled ThingsSoulfyshDisease still appeared in SilentCardPool.");
        Assert(HasCard(silent, packUpId) && HasCard(silent, destroyEvidenceId),
            "Disabling ThingsSoulfyshDisease removed other Silent custom cards.");
        Assert(HasCard(ironclad, collisionId) && HasCard(defect, reuseId) && HasCard(defect, geneReprogrammingId) && HasCard(defect, computeReallocationId) && HasCard(necrobinder, pamperId) && HasCard(necrobinder, soulPlunderId),
            "Disabling ThingsSoulfyshDisease affected other character pools.");
        Assert(silent.AllCards.Any(card => card.Id == soulfyshId) &&
               ModelDb.AllCards.Any(card => card.Id == soulfyshId),
            "Disabling a custom card must not mutate AllCards or ModelDb.AllCards.");

        // 2b) 销毁证据单卡禁用隔离验证。
        ThingsModConfig.SetValue(ThingsModConfig.CardDestroyEvidenceEnabled, false);
        Assert(!HasCard(silent, destroyEvidenceId), "Disabled ThingsDestroyEvidence still appeared in SilentCardPool.");
        Assert(HasCard(silent, packUpId), "Disabling ThingsDestroyEvidence removed ThingsPackUp.");
        ThingsModConfig.SetValue(ThingsModConfig.CardDestroyEvidenceEnabled, true);
        Assert(HasCard(silent, destroyEvidenceId), "Re-enabling ThingsDestroyEvidence did not restore it to SilentCardPool.");

        // 2c) 基因重编程单卡禁用隔离验证。
        ThingsModConfig.SetValue(ThingsModConfig.CardGeneReprogrammingEnabled, false);
        Assert(!HasCard(defect, geneReprogrammingId), "Disabled ThingsGeneReprogramming still appeared in DefectCardPool.");
        Assert(HasCard(defect, reuseId) && HasCard(defect, computeReallocationId), "Disabling ThingsGeneReprogramming removed other Defect custom cards.");
        ThingsModConfig.SetValue(ThingsModConfig.CardGeneReprogrammingEnabled, true);
        Assert(HasCard(defect, geneReprogrammingId), "Re-enabling ThingsGeneReprogramming did not restore it to DefectCardPool.");

        // 2d) 算力重分配单卡禁用隔离验证。
        ThingsModConfig.SetValue(ThingsModConfig.CardComputeReallocationEnabled, false);
        Assert(!HasCard(defect, computeReallocationId), "Disabled ThingsComputeReallocation still appeared in DefectCardPool.");
        Assert(HasCard(defect, reuseId) && HasCard(defect, geneReprogrammingId), "Disabling ThingsComputeReallocation removed other Defect custom cards.");
        ThingsModConfig.SetValue(ThingsModConfig.CardComputeReallocationEnabled, true);
        Assert(HasCard(defect, computeReallocationId), "Re-enabling ThingsComputeReallocation did not restore it to DefectCardPool.");

        // 2e) 呵护（亡灵契约师）单卡禁用隔离验证。
        ThingsModConfig.SetValue(ThingsModConfig.CardPamperEnabled, false);
        Assert(!HasCard(necrobinder, pamperId), "Disabled ThingsPamper still appeared in NecrobinderCardPool.");
        Assert(HasCard(necrobinder, soulPlunderId) && HasCard(defect, computeReallocationId) && HasCard(silent, packUpId),
            "Disabling ThingsPamper affected other cards.");
        ThingsModConfig.SetValue(ThingsModConfig.CardPamperEnabled, true);
        Assert(HasCard(necrobinder, pamperId), "Re-enabling ThingsPamper did not restore it to NecrobinderCardPool.");

        // 2f) 灵魂掠夺（亡灵契约师）单卡禁用隔离验证。
        ThingsModConfig.SetValue(ThingsModConfig.CardSoulPlunderEnabled, false);
        Assert(!HasCard(necrobinder, soulPlunderId), "Disabled ThingsSoulPlunder still appeared in NecrobinderCardPool.");
        Assert(HasCard(necrobinder, pamperId) && HasCard(defect, computeReallocationId) && HasCard(silent, packUpId),
            "Disabling ThingsSoulPlunder affected other cards.");
        ThingsModConfig.SetValue(ThingsModConfig.CardSoulPlunderEnabled, true);
        Assert(HasCard(necrobinder, soulPlunderId), "Re-enabling ThingsSoulPlunder did not restore it to NecrobinderCardPool.");

        // 3) 总开关关闭：移除全部 9 张自制职业牌，但不影响事件牌/衍生牌及卡牌图鉴。
        ThingsModConfig.SetValue(ThingsModConfig.CardsEnabled, false);
        Assert(!HasCard(ironclad, collisionId) &&
               !HasCard(defect, reuseId) &&
               !HasCard(defect, geneReprogrammingId) &&
               !HasCard(defect, computeReallocationId) &&
               !HasCard(silent, soulfyshId) &&
               !HasCard(silent, packUpId) &&
               !HasCard(silent, destroyEvidenceId) &&
               !HasCard(necrobinder, pamperId) &&
               !HasCard(necrobinder, soulPlunderId),
            "Disabling CardsEnabled left custom class cards in unlocked pools.");
        Assert(HasCard(eventPool, surrenderId),
            "Disabling CardsEnabled unexpectedly affected EventCardPool (ThingsSurrender).");
        Assert(HasCard(tokenPool, leechParasiteId),
            "Disabling CardsEnabled unexpectedly affected TokenCardPool (ThingsLeechParasite).");
        Assert(ironclad.AllCards.Any(card => card.Id == collisionId) &&
               defect.AllCards.Any(card => card.Id == reuseId) &&
               defect.AllCards.Any(card => card.Id == geneReprogrammingId) &&
               defect.AllCards.Any(card => card.Id == computeReallocationId) &&
               silent.AllCards.Any(card => card.Id == packUpId) &&
               silent.AllCards.Any(card => card.Id == destroyEvidenceId) &&
               necrobinder.AllCards.Any(card => card.Id == pamperId) &&
               necrobinder.AllCards.Any(card => card.Id == soulPlunderId),
            "Disabling CardsEnabled must not mutate CardPoolModel.AllCards.");

        // 4) 卡牌图鉴豁免：NCardLibraryGrid.RefreshVisibility 期间保持已解锁，退出后恢复过滤。
        SaveManager.Instance.InitProfileId(1);
        SaveManager.Instance.InitProgressData();
        var libraryGrid = new NCardLibraryGrid();
        try
        {
            libraryGrid.RefreshVisibility();
            object unlockedObj = typeof(NCardLibraryGrid)
                .GetField("_unlockedCards", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(libraryGrid)!;
            HashSet<ModelId> libraryUnlockedIds = unlockedObj switch
            {
                HashSet<ModelId> ids => ids,
                HashSet<CardModel> cards => cards.Select(card => card.Id).ToHashSet(),
                _ => throw new InvalidOperationException($"Unexpected _unlockedCards type: {unlockedObj.GetType().FullName}"),
            };
            foreach (ModelId id in new[] { collisionId, reuseId, geneReprogrammingId, computeReallocationId, soulfyshId, packUpId, destroyEvidenceId, pamperId, soulPlunderId })
            {
                Assert(libraryUnlockedIds.Contains(id),
                    $"Card Library hid or locked disabled custom card {id}.");
            }
        }
        finally
        {
            libraryGrid.Free();
        }
        Assert(!HasCard(ironclad, collisionId) && !HasCard(necrobinder, pamperId) && !HasCard(necrobinder, soulPlunderId),
            "Card Library unfiltered scope leaked after RefreshVisibility completed.");

        // 5) 重新开启总开关后，单卡偏好仍保留（仅异鱼症保持禁用）。
        ThingsModConfig.SetValue(ThingsModConfig.CardsEnabled, true);
        Assert(HasCard(ironclad, collisionId) &&
               HasCard(defect, reuseId) &&
               HasCard(defect, geneReprogrammingId) &&
               HasCard(defect, computeReallocationId) &&
               HasCard(silent, packUpId) &&
               HasCard(silent, destroyEvidenceId) &&
               HasCard(necrobinder, pamperId) &&
               HasCard(necrobinder, soulPlunderId) &&
               !HasCard(silent, soulfyshId),
            "Re-enabling CardsEnabled did not preserve individual card toggle state.");

        ResetAll();
    }

    private static async System.Threading.Tasks.Task VerifyPotionPoolGatingAndSealingWaxAsync(Node host)
    {
        ResetAll();
        var sharedPool = ModelDb.PotionPool<SharedPotionPool>();
        PotionModel canonical = ModelDb.Potion<ThingsSealingWax>();
        ModelId waxId = canonical.Id;

        Assert(waxId.Entry == "THINGS_SEALING_WAX",
            $"Expected THINGS_SEALING_WAX ModelId, got {waxId.Entry}.");
        Assert(canonical.Rarity == PotionRarity.Common &&
               canonical.Usage == PotionUsage.CombatOnly &&
               canonical.TargetType == TargetType.AnyPlayer,
            "ThingsSealingWax rarity/usage/target contract drifted.");
        Assert(canonical.DynamicVars.Block.BaseValue == 8m &&
               canonical.DynamicVars["Blur"].BaseValue == 1m,
            "ThingsSealingWax canonical vars must be 8 Block and 1 Blur.");
        Assert(canonical.ExtraHoverTips.Any(),
            "ThingsSealingWax must expose the Block hover tip.");
        string titleText = canonical.Title.GetFormattedText();
        string descText = canonical.DynamicDescription.GetFormattedText();
        Assert(!string.IsNullOrWhiteSpace(titleText) && !titleText.Contains("THINGS_SEALING_WAX"),
            $"ThingsSealingWax title failed to resolve localization: {titleText}");
        Assert(descText.Contains("8") && !descText.Contains("{Block}"),
            $"ThingsSealingWax description failed to format {{Block}}: {descText}");

        // 1) PCK texture loading contract (Image 80x80, Outline 80x80, LargeImage 256x256).
        Assert(ResourceLoader.Exists(canonical.ImagePath) &&
               ResourceLoader.Exists(canonical.OutlinePath) &&
               ResourceLoader.Exists(canonical.LargeImagePath),
            $"ThingsSealingWax texture paths missing in mounted PCK: {canonical.ImagePath}, {canonical.OutlinePath}, {canonical.LargeImagePath}");
        Assert(canonical.Image.GetWidth() == 80 && canonical.Image.GetHeight() == 80,
            $"ThingsSealingWax Image size drifted: {canonical.Image.GetSize()}");
        Assert(canonical.Outline is { } outline && outline.GetWidth() == 80 && outline.GetHeight() == 80,
            $"ThingsSealingWax Outline size drifted: {canonical.Outline?.GetSize()}");
        Assert(canonical.LargeImage.GetWidth() == 256 && canonical.LargeImage.GetHeight() == 256,
            $"ThingsSealingWax LargeImage size drifted: {canonical.LargeImage.GetSize()}");

        // 2) Serialization round-trip.
        PotionModel serializedRoundTrip = PotionModel.FromSerializable(canonical.ToMutable().ToSerializable(0));
        Assert(serializedRoundTrip is ThingsSealingWax && serializedRoundTrip.Id == waxId,
            "ThingsSealingWax serialization round-trip failed.");

        bool HasPotion(PotionPoolModel pool, ModelId id) =>
            pool.GetUnlockedPotions(UnlockState.all).Any(potion => potion.Id == id);

        // 3) Config gating: default enabled -> individual off -> master off -> unfiltered catalog -> restore.
        Assert(HasPotion(sharedPool, waxId),
            "Default config should include ThingsSealingWax in SharedPotionPool.");
        ThingsModConfig.SetValue(ThingsModConfig.PotionSealingWaxEnabled, false);
        Assert(!HasPotion(sharedPool, waxId),
            "Disabling PotionSealingWaxEnabled left ThingsSealingWax in SharedPotionPool.");
        Assert(sharedPool.AllPotions.Any(potion => potion.Id == waxId) &&
               ModelDb.AllPotions.Any(potion => potion.Id == waxId),
            "Disabling PotionSealingWaxEnabled must not mutate AllPotions or ModelDb.AllPotions.");

        ThingsModConfig.SetValue(ThingsModConfig.PotionsEnabled, false);
        Assert(!HasPotion(sharedPool, waxId),
            "Disabling PotionsEnabled left ThingsSealingWax in SharedPotionPool.");

        MethodInfo enterCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("EnterUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo exitCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("ExitUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;
        enterCatalog.Invoke(null, null);
        try
        {
            Assert(UnlockState.all.Potions.Any(potion => potion.Id == waxId),
                "Unfiltered Potion Lab scope hid disabled ThingsSealingWax.");
        }
        finally
        {
            exitCatalog.Invoke(null, null);
        }
        Assert(!HasPotion(sharedPool, waxId),
            "Unfiltered Potion Lab scope leaked after exit.");

        // Re-enabling master preserves individual toggle (still disabled).
        ThingsModConfig.SetValue(ThingsModConfig.PotionsEnabled, true);
        Assert(!HasPotion(sharedPool, waxId),
            "Re-enabling PotionsEnabled did not preserve disabled PotionSealingWaxEnabled state.");
        ThingsModConfig.SetValue(ThingsModConfig.PotionSealingWaxEnabled, true);
        Assert(HasPotion(sharedPool, waxId),
            "Re-enabling PotionSealingWaxEnabled did not restore ThingsSealingWax.");

        // 4) Real combat behavior: self-use + Blur block retention/decrement + multiplayer ally throw.
        await VerifySealingWaxCombatUseAsync(targetAlly: false);
        await VerifySealingWaxCombatUseAsync(targetAlly: true);

        // 5) All 5 class-specific potions: pool unlock patch, config gating, assets, localization, and combat behavior.
        await VerifyAllFiveClassPotionsAsync(host);

        // 6) 4 new shared potions: Porcelain Seal, Prism Phial, Hearthside Brew, Cinder Jar.
        await VerifyFourNewSharedPotionsAsync();

        // 7) 5 new batch potions: Sifting Tonic, Quicksilver Drop, Supercoolant, Toll Ash, Starlight Quench.
        await VerifyFiveNewBatchPotionsAsync();

        // 8) 3 new class batch potions: Starforge Grit, Miasma Sac, Sleight Ink.
        await VerifyThreeClassBatchPotionsAsync();

        // 9) 2 new rare shared potions: Shared Kettle (+ ThingsSharedKettlePower) and Negentropy.
        await VerifySharedKettleAndNegentropyPotionsAsync();

        // 10) 4 brand-new potions: Tetra-Core Plasma, Clarifying Tonic, Venom Catalyst, Merchant's Rebate.
        await VerifyFourBrandNewPotionsAsync();

        ResetAll();
    }

    private sealed class FirstNCardSelector(int count) : ICardSelector
    {
        public System.Threading.Tasks.Task<IEnumerable<CardModel>> GetSelectedCards(
            IEnumerable<CardModel> options,
            int minSelect,
            int maxSelect)
        {
            int take = Math.Clamp(count, minSelect, maxSelect);
            return System.Threading.Tasks.Task.FromResult<IEnumerable<CardModel>>(options.Take(take).ToList());
        }

        public CardRewardSelection GetSelectedCardReward(
            IReadOnlyList<CardCreationResult> options,
            IReadOnlyList<CardRewardAlternative> alternatives) =>
            throw new NotSupportedException();
    }

    private static IDisposable PushProbeCardSelector(RunState runState, Player player, ICardSelector selector)
    {
        PropertyInfo? stackProp = typeof(RunManager).GetProperty(
            "CardSelectorStack", BindingFlags.Instance | BindingFlags.Public);
        if (stackProp is not null)
        {
            object stack = Activator.CreateInstance(stackProp.PropertyType, [runState])
                ?? throw new InvalidOperationException("Failed to construct CardSelectorStack.");
            stackProp.SetValue(RunManager.Instance, stack);
            MethodInfo push = stack.GetType().GetMethod(
                "PushSelector", BindingFlags.Instance | BindingFlags.Public, [typeof(Player), typeof(ICardSelector)])
                ?? throw new MissingMethodException(stack.GetType().FullName, "PushSelector");
            return (IDisposable)push.Invoke(stack, [player, selector])!;
        }

        PropertyInfo? netServiceProp = typeof(RunManager).GetProperty(
            "NetService", BindingFlags.Instance | BindingFlags.Public);
        if (netServiceProp is not null && netServiceProp.GetValue(RunManager.Instance) is null)
        {
            netServiceProp.SetValue(RunManager.Instance, new NetSingleplayerGameService());
        }

        MethodInfo legacyPush = typeof(CardSelectCmd).GetMethod(
            "PushSelector", BindingFlags.Static | BindingFlags.Public, [typeof(ICardSelector), typeof(bool)])
            ?? throw new MissingMethodException(typeof(CardSelectCmd).FullName, "PushSelector");
        return (IDisposable)legacyPush.Invoke(null, [selector, false])!;
    }

    private static async System.Threading.Tasks.Task VerifyAllFiveClassPotionsAsync(Node host)
    {
        ResetAll();
        (PotionPoolModel Pool, PotionModel Canonical, string ConfigKey, PotionRarity Rarity, TargetType Target)[] classPotions =
        [
            (ModelDb.PotionPool<IroncladPotionPool>(), ModelDb.Potion<ThingsScaldingDraught>(), ThingsModConfig.PotionScaldingDraughtEnabled, PotionRarity.Uncommon, TargetType.AnyPlayer),
            (ModelDb.PotionPool<SilentPotionPool>(), ModelDb.Potion<ThingsSlickOil>(), ThingsModConfig.PotionSlickOilEnabled, PotionRarity.Uncommon, TargetType.AnyPlayer),
            (ModelDb.PotionPool<DefectPotionPool>(), ModelDb.Potion<ThingsVitreousSerum>(), ThingsModConfig.PotionVitreousSerumEnabled, PotionRarity.Uncommon, TargetType.AnyPlayer),
            (ModelDb.PotionPool<NecrobinderPotionPool>(), ModelDb.Potion<ThingsKnellOil>(), ThingsModConfig.PotionKnellOilEnabled, PotionRarity.Rare, TargetType.AnyEnemy),
            (ModelDb.PotionPool<RegentPotionPool>(), ModelDb.Potion<ThingsSovereignPolish>(), ThingsModConfig.PotionSovereignPolishEnabled, PotionRarity.Rare, TargetType.AnyPlayer),
        ];

        MethodInfo enterCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("EnterUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo exitCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("ExitUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;

        foreach (var (pool, canonical, configKey, expectedRarity, expectedTarget) in classPotions)
        {
            Assert(canonical.Rarity == expectedRarity &&
                   canonical.Usage == PotionUsage.CombatOnly &&
                   canonical.TargetType == expectedTarget,
                $"{canonical.Id.Entry} rarity/usage/target contract drifted.");
            Assert(ResourceLoader.Exists(canonical.ImagePath) &&
                   ResourceLoader.Exists(canonical.OutlinePath) &&
                   ResourceLoader.Exists(canonical.LargeImagePath),
                $"{canonical.Id.Entry} texture assets missing from mounted PCK.");
            Assert(canonical.Image.GetWidth() == 80 && canonical.Image.GetHeight() == 80 &&
                   canonical.Outline is { } ol && ol.GetWidth() == 80 && ol.GetHeight() == 80 &&
                   canonical.LargeImage.GetWidth() == 256 && canonical.LargeImage.GetHeight() == 256,
                $"{canonical.Id.Entry} texture sizes drifted.");
            string title = canonical.Title.GetFormattedText();
            string desc = canonical.DynamicDescription.GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(title) && !title.Contains(canonical.Id.Entry),
                $"{canonical.Id.Entry} title failed to localize: {title}");
            Assert(!string.IsNullOrWhiteSpace(desc) && !desc.Contains('{'),
                $"{canonical.Id.Entry} description left unresolved placeholder: {desc}");
            PotionModel rt = PotionModel.FromSerializable(canonical.ToMutable().ToSerializable(0));
            Assert(rt.Id == canonical.Id, $"{canonical.Id.Entry} serialization round-trip failed.");

            // Both UnlockState.all and UnlockState.none must expose enabled mod class potions (fixing vanilla GenerateAllPotions bypass).
            Assert(pool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"{canonical.Id.Entry} missing from {pool.GetType().Name}.GetUnlockedPotions(all).");
            Assert(pool.GetUnlockedPotions(UnlockState.none).Any(p => p.Id == canonical.Id),
                $"{canonical.Id.Entry} missing from {pool.GetType().Name}.GetUnlockedPotions(none).");

            // Disabling individual toggle removes from runtime unlocked pool, preserves AllPotions & Potion Lab catalog.
            ThingsModConfig.SetValue(configKey, false);
            Assert(!pool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"Disabling {configKey} left {canonical.Id.Entry} in {pool.GetType().Name}.GetUnlockedPotions.");
            Assert(pool.AllPotions.Any(p => p.Id == canonical.Id),
                $"Disabling {configKey} mutated {pool.GetType().Name}.AllPotions.");
            enterCatalog.Invoke(null, null);
            try
            {
                Assert(UnlockState.all.Potions.Any(p => p.Id == canonical.Id),
                    $"Unfiltered Potion Lab scope hid disabled {canonical.Id.Entry}.");
            }
            finally
            {
                exitCatalog.Invoke(null, null);
            }
            ThingsModConfig.SetValue(configKey, true);
        }

        // Master PotionsEnabled = false hides all 5 class potions from unlocked pools.
        ThingsModConfig.SetValue(ThingsModConfig.PotionsEnabled, false);
        foreach (var (pool, canonical, _, _, _) in classPotions)
        {
            Assert(!pool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"PotionsEnabled=false left {canonical.Id.Entry} unlocked in {pool.GetType().Name}.");
        }
        ResetAll();

        // Combat behavior tests for all 5 class potions:
        await VerifyScaldingDraughtCombatAsync();
        await VerifySlickOilCombatAsync(host);
        await VerifyVitreousSerumCombatAsync();
        await VerifyKnellOilCombatAsync();
        await VerifySovereignPolishCombatAsync();
    }

    private static async System.Threading.Tasks.Task VerifyScaldingDraughtCombatAsync()
    {
        Player[] players =
        [
            Player.CreateForNewRun<Ironclad>(UnlockState.all, 401UL),
            Player.CreateForNewRun<Silent>(UnlockState.all, 402UL),
        ];
        RunState runState = RunState.CreateForTest(players, seed: "SCALDING_DRAUGHT_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        foreach (Player p in players)
        {
            p.ResetCombatState();
            room.CombatState.AddPlayer(p);
        }
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "scalding_enemy");
        room.CombatState.AddCreature(enemy);

        Player actor = players[0];
        Player ally = players[1];

        ActivateSyntheticCombatForPotion(room.CombatState, actor);
        try
        {
            for (int i = 0; i < 4; i++)
                await CardPileCmd.Add(room.CombatState.CreateCard<StrikeIronclad>(actor), PileType.Draw);
            int hpBefore = actor.Creature.CurrentHp;
            int energyBefore = actor.PlayerCombatState!.Energy;
            int handBefore = PileType.Hand.GetPile(actor).Cards.Count;

            PotionModel draught = ModelDb.Potion<ThingsScaldingDraught>().ToMutable();
            await PotionCmd.TryToProcure(draught, actor);
            await draught.OnUseWrapper(new BlockingPlayerChoiceContext(), actor.Creature);

            Assert(actor.Creature.CurrentHp == hpBefore - 4,
                $"Scalding Draught HP loss expected {hpBefore - 4}, got {actor.Creature.CurrentHp}.");
            Assert(actor.PlayerCombatState.Energy == energyBefore + 2,
                $"Scalding Draught Energy expected {energyBefore + 2}, got {actor.PlayerCombatState.Energy}.");
            Assert(PileType.Hand.GetPile(actor).Cards.Count == handBefore + 2,
                $"Scalding Draught Draw expected {handBefore + 2}, got {PileType.Hand.GetPile(actor).Cards.Count}.");
            Assert(actor.Creature.GetPowerAmount<StrengthPower>() == 2,
                $"Scalding Draught Strength expected 2, got {actor.Creature.GetPowerAmount<StrengthPower>()}.");

            // Lethal self-loss guard in multiplayer: ally at 3 HP dies from 4 HP loss and does NOT gain energy/strength.
            ally.Creature.SetCurrentHpInternal(3m);
            int allyEnergyBefore = ally.PlayerCombatState!.Energy;
            PotionModel lethalDraught = ModelDb.Potion<ThingsScaldingDraught>().ToMutable();
            await PotionCmd.TryToProcure(lethalDraught, actor);
            await lethalDraught.OnUseWrapper(new BlockingPlayerChoiceContext(), ally.Creature);
            Assert(ally.Creature.IsDead, "Scalding Draught at 3 HP must kill recipient.");
            Assert(ally.PlayerCombatState.Energy == allyEnergyBefore &&
                   ally.Creature.GetPowerAmount<StrengthPower>() == 0,
                "Scalding Draught must not grant Energy or Strength after killing the target.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifySlickOilCombatAsync(Node host)
    {
        Player actor = Player.CreateForNewRun<Silent>(UnlockState.all, 411UL);
        RunState runState = RunState.CreateForTest([actor], seed: "SLICK_OIL_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        actor.ResetCombatState();
        room.CombatState.AddPlayer(actor);
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "slick_enemy");
        room.CombatState.AddCreature(enemy);

        CardModel defend = room.CombatState.CreateCard<DefendSilent>(actor);

        ActivateSyntheticCombatForPotion(room.CombatState, actor);
        try
        {
            await CardPileCmd.Add(defend, PileType.Hand);
            await CardPileCmd.Add(room.CombatState.CreateCard<StrikeSilent>(actor), PileType.Draw);
            PotionModel oil = ModelDb.Potion<ThingsSlickOil>().ToMutable();
            await PotionCmd.TryToProcure(oil, actor);
            using IDisposable selectorScope = PushProbeCardSelector(runState, actor, new FirstNCardSelector(1));
            await oil.OnUseWrapper(new BlockingPlayerChoiceContext(), actor.Creature);

            Assert(defend.IsSlyThisTurn, "Slick Oil did not apply single-turn Sly to the chosen card.");
            Assert(actor.Creature.Block == 5,
                $"Expected Sly-discarded DefendSilent to auto-play for 5 Block, got {actor.Creature.Block}.");
            Assert(PileType.Hand.GetPile(actor).Cards.Count == 1,
                $"Expected Slick Oil discard+draw to replace the discarded card, hand count={PileType.Hand.GetPile(actor).Cards.Count}.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }

        await SlickOilUiRegression.RunAsync(host, ActivateSyntheticCombatForPotion, DeactivateSyntheticCombatForPotion);
    }


    private static async System.Threading.Tasks.Task VerifyVitreousSerumCombatAsync()
    {
        Player defect = Player.CreateForNewRun<Defect>(UnlockState.all, 421UL);
        Player ironclad = Player.CreateForNewRun<Ironclad>(UnlockState.all, 422UL);
        RunState runState = RunState.CreateForTest([defect, ironclad], seed: "VITREOUS_SERUM_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        foreach (Player p in new[] { defect, ironclad })
        {
            p.ResetCombatState();
            room.CombatState.AddPlayer(p);
        }
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "vitreous_enemy");
        room.CombatState.AddCreature(enemy);

        ActivateSyntheticCombatForPotion(room.CombatState, defect);
        try
        {
            int enemyHpBefore = enemy.CurrentHp;
            PotionModel serum = ModelDb.Potion<ThingsVitreousSerum>().ToMutable();
            await PotionCmd.TryToProcure(serum, defect);
            await serum.OnUseWrapper(new BlockingPlayerChoiceContext(), defect.Creature);

            Assert(enemy.CurrentHp < enemyHpBefore,
                "Vitreous Serum Evoke of GlassOrb did not deal damage to the enemy.");
            Assert(defect.PlayerCombatState!.OrbQueue.Orbs.Count == 1 &&
                   defect.PlayerCombatState.OrbQueue.Orbs[0] is GlassOrb,
                $"Expected Defect to retain 1 GlassOrb after channeling 2 and evoking 1, got {defect.PlayerCombatState.OrbQueue.Orbs.Count}.");

            // Multiplayer ally throw to 0-orb-slot Ironclad: auto-adds 1 slot, evokes both Glass Orbs cleanly.
            int enemyHpBeforeAlly = enemy.CurrentHp;
            PotionModel allySerum = ModelDb.Potion<ThingsVitreousSerum>().ToMutable();
            await PotionCmd.TryToProcure(allySerum, defect);
            await allySerum.OnUseWrapper(new BlockingPlayerChoiceContext(), ironclad.Creature);
            Assert(ironclad.PlayerCombatState!.OrbQueue.Capacity >= 1,
                "Vitreous Serum thrown at 0-slot ally did not auto-create an Orb slot.");
            Assert(enemy.CurrentHp < enemyHpBeforeAlly,
                "Vitreous Serum thrown at 0-slot ally did not evoke Glass Orb damage.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifyKnellOilCombatAsync()
    {
        Player necro = Player.CreateForNewRun<Necrobinder>(UnlockState.all, 431UL);
        RunState runState = RunState.CreateForTest([necro], seed: "KNELL_OIL_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        necro.ResetCombatState();
        room.CombatState.AddPlayer(necro);
        Creature sturdy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "knell_sturdy");
        Creature doomedTarget = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "knell_lethal");
        room.CombatState.AddCreature(sturdy);
        room.CombatState.AddCreature(doomedTarget);
        sturdy.SetCurrentHpInternal(50m);
        doomedTarget.SetCurrentHpInternal(20m);

        ActivateSyntheticCombatForPotion(room.CombatState, necro);
        try
        {
            var choiceContext = new BlockingPlayerChoiceContext();

            // Non-lethal: 50 HP vs 15 Doom -> survives with 15 Doom.
            PotionModel knell1 = ModelDb.Potion<ThingsKnellOil>().ToMutable();
            await PotionCmd.TryToProcure(knell1, necro);
            await knell1.OnUseWrapper(choiceContext, sturdy);
            Assert(sturdy.IsAlive && sturdy.GetPowerAmount<DoomPower>() == 15,
                $"Expected sturdy enemy to survive with 15 Doom, alive={sturdy.IsAlive}, doom={sturdy.GetPowerAmount<DoomPower>()}.");

            // Lethal with existing Doom: 20 HP with 5 existing Doom + 15 Doom = 20 >= 20 -> immediate DoomKill!
            await PowerCmd.Apply<DoomPower>(choiceContext, doomedTarget, 5m, necro.Creature, null);
            PotionModel knell2 = ModelDb.Potion<ThingsKnellOil>().ToMutable();
            await PotionCmd.TryToProcure(knell2, necro);
            await knell2.OnUseWrapper(choiceContext, doomedTarget);
            Assert(doomedTarget.IsDead,
                "Knell Oil failed to immediately execute an enemy whose Doom reached its HP.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifySovereignPolishCombatAsync()
    {
        Player regent = Player.CreateForNewRun<Regent>(UnlockState.all, 441UL);
        RunState runState = RunState.CreateForTest([regent], seed: "SOVEREIGN_POLISH_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        regent.ResetCombatState();
        room.CombatState.AddPlayer(regent);
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "polish_enemy");
        room.CombatState.AddCreature(enemy);

        ActivateSyntheticCombatForPotion(room.CombatState, regent);
        try
        {
            PotionModel polish = ModelDb.Potion<ThingsSovereignPolish>().ToMutable();
            await PotionCmd.TryToProcure(polish, regent);
            await polish.OnUseWrapper(new BlockingPlayerChoiceContext(), regent.Creature);

            Assert(regent.Creature.GetPowerAmount<SwordSagePower>() == 1,
                $"Expected SwordSagePower=1 after Sovereign Polish, got {regent.Creature.GetPowerAmount<SwordSagePower>()}.");
            SovereignBlade? blade = regent.PlayerCombatState!.AllCards.OfType<SovereignBlade>().FirstOrDefault();
            Assert(blade is not null, "Sovereign Polish Forge(6) did not create a Sovereign Blade.");
            Assert(blade!.BaseReplayCount == 1,
                $"Expected SovereignBlade BaseReplayCount=1, got {blade.BaseReplayCount}.");
            Assert(blade.DynamicVars.Damage.BaseValue == 16m,
                $"Expected SovereignBlade forged damage 10+6=16, got {blade.DynamicVars.Damage.BaseValue}.");

            // Future Sovereign Blade entering combat later also gets Replay 1 automatically via SwordSagePower.
            CardModel secondBlade = room.CombatState.CreateCard<SovereignBlade>(regent);
            await CardPileCmd.AddGeneratedCardToCombat(secondBlade, PileType.Hand, regent);
            Assert(secondBlade.BaseReplayCount == 1,
                $"Future SovereignBlade did not inherit BaseReplayCount=1 from SwordSagePower, got {secondBlade.BaseReplayCount}.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifyFourNewSharedPotionsAsync()
    {
        ResetAll();
        var sharedPool = ModelDb.PotionPool<SharedPotionPool>();
        (PotionModel Canonical, string ConfigKey, PotionRarity Rarity, PotionUsage Usage, TargetType Target)[] sharedPotions =
        [
            (ModelDb.Potion<ThingsPorcelainSeal>(), ThingsModConfig.PotionPorcelainSealEnabled, PotionRarity.Rare, PotionUsage.Automatic, TargetType.Self),
            (ModelDb.Potion<ThingsPrismPhial>(), ThingsModConfig.PotionPrismPhialEnabled, PotionRarity.Rare, PotionUsage.CombatOnly, TargetType.AnyPlayer),
            (ModelDb.Potion<ThingsHearthsideBrew>(), ThingsModConfig.PotionHearthsideBrewEnabled, PotionRarity.Uncommon, PotionUsage.CombatOnly, TargetType.AllAllies),
            (ModelDb.Potion<ThingsCinderJar>(), ThingsModConfig.PotionCinderJarEnabled, PotionRarity.Uncommon, PotionUsage.CombatOnly, TargetType.AnyPlayer),
        ];

        MethodInfo enterCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("EnterUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo exitCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("ExitUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;

        foreach (var (canonical, configKey, expectedRarity, expectedUsage, expectedTarget) in sharedPotions)
        {
            Assert(canonical.Rarity == expectedRarity &&
                   canonical.Usage == expectedUsage &&
                   canonical.TargetType == expectedTarget,
                $"{canonical.Id.Entry} rarity/usage/target contract drifted.");
            Assert(ResourceLoader.Exists(canonical.ImagePath) &&
                   ResourceLoader.Exists(canonical.OutlinePath) &&
                   ResourceLoader.Exists(canonical.LargeImagePath),
                $"{canonical.Id.Entry} texture assets missing from mounted PCK.");
            Assert(canonical.Image.GetWidth() == 80 && canonical.Image.GetHeight() == 80 &&
                   canonical.Outline is { } ol && ol.GetWidth() == 80 && ol.GetHeight() == 80 &&
                   canonical.LargeImage.GetWidth() == 256 && canonical.LargeImage.GetHeight() == 256,
                $"{canonical.Id.Entry} texture sizes drifted.");
            string title = canonical.Title.GetFormattedText();
            string desc = canonical.DynamicDescription.GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(title) && !title.Contains(canonical.Id.Entry),
                $"{canonical.Id.Entry} title failed to localize: {title}");
            Assert(!string.IsNullOrWhiteSpace(desc) && !desc.Contains('{'),
                $"{canonical.Id.Entry} description left unresolved placeholder: {desc}");
            PotionModel rt = PotionModel.FromSerializable(canonical.ToMutable().ToSerializable(0));
            Assert(rt.Id == canonical.Id, $"{canonical.Id.Entry} serialization round-trip failed.");

            Assert(sharedPool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"{canonical.Id.Entry} missing from SharedPotionPool.GetUnlockedPotions(all).");
            ThingsModConfig.SetValue(configKey, false);
            Assert(!sharedPool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"Disabling {configKey} left {canonical.Id.Entry} in SharedPotionPool.");
            Assert(sharedPool.AllPotions.Any(p => p.Id == canonical.Id),
                $"Disabling {configKey} mutated SharedPotionPool.AllPotions.");
            enterCatalog.Invoke(null, null);
            try
            {
                Assert(UnlockState.all.Potions.Any(p => p.Id == canonical.Id),
                    $"Unfiltered Potion Lab scope hid disabled {canonical.Id.Entry}.");
            }
            finally
            {
                exitCatalog.Invoke(null, null);
            }
            ThingsModConfig.SetValue(configKey, true);
        }

        ThingsModConfig.SetValue(ThingsModConfig.PotionsEnabled, false);
        foreach (var (canonical, _, _, _, _) in sharedPotions)
        {
            Assert(!sharedPool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"PotionsEnabled=false left {canonical.Id.Entry} unlocked in SharedPotionPool.");
        }
        ResetAll();

        await VerifyPorcelainSealCombatAsync();
        await VerifyPrismPhialCombatAsync();
        await VerifyHearthsideBrewCombatAsync();
        await VerifyCinderJarCombatAsync();
    }

    private static async System.Threading.Tasks.Task VerifyPorcelainSealCombatAsync()
    {
        // Case 1: 10 Block vs 25 enemy attack -> Seal breaks, +16 Block absorbs the SAME hit -> 1 Block left, 0 HP lost, 2 Weak.
        {
            Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 501UL);
            RunState runState = RunState.CreateForTest([player], seed: "PORCELAIN_SEAL_OVERFLOW");
            var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
            runState.PushRoom(room);
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            Creature enemy = room.CombatState.CreateCreature(
                ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "seal_enemy_1");
            room.CombatState.AddCreature(enemy);

            ActivateSyntheticCombatForPotion(room.CombatState, player);
            try
            {
                var choiceContext = new BlockingPlayerChoiceContext();
                await PotionCmd.TryToProcure(ModelDb.Potion<ThingsPorcelainSeal>().ToMutable(), player);
                await CreatureCmd.GainBlock(player.Creature, 10m, ValueProp.Unpowered, null);
                int hpBefore = player.Creature.CurrentHp;

                await CreatureCmd.Damage(choiceContext, player.Creature, 25m, ValueProp.Move, enemy);

                Assert(!player.Potions.OfType<ThingsPorcelainSeal>().Any(),
                    "Porcelain Seal was not discarded after Block break.");
                Assert(player.Creature.Block == 1,
                    $"Porcelain Seal 10+16 vs 25 expected Block=1, got {player.Creature.Block}.");
                Assert(player.Creature.CurrentHp == hpBefore,
                    $"Porcelain Seal failed to block overflow damage on the same hit: HP {hpBefore} -> {player.Creature.CurrentHp}.");
                Assert(enemy.GetPowerAmount<WeakPower>() == 2,
                    $"Porcelain Seal expected 2 Weak on attacker, got {enemy.GetPowerAmount<WeakPower>()}.");
            }
            finally
            {
                DeactivateSyntheticCombatForPotion();
            }
        }

        // Case 2: 10 Block vs 30 enemy attack (1 Seal) -> 10+16=26 absorbed, 0 Block left, 4 HP lost, 2 Weak.
        {
            Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 502UL);
            RunState runState = RunState.CreateForTest([player], seed: "PORCELAIN_SEAL_HEAVY");
            var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
            runState.PushRoom(room);
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            Creature enemy = room.CombatState.CreateCreature(
                ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "seal_enemy_2");
            room.CombatState.AddCreature(enemy);

            ActivateSyntheticCombatForPotion(room.CombatState, player);
            try
            {
                var choiceContext = new BlockingPlayerChoiceContext();
                await PotionCmd.TryToProcure(ModelDb.Potion<ThingsPorcelainSeal>().ToMutable(), player);
                await CreatureCmd.GainBlock(player.Creature, 10m, ValueProp.Unpowered, null);
                int hpBefore = player.Creature.CurrentHp;

                await CreatureCmd.Damage(choiceContext, player.Creature, 30m, ValueProp.Move, enemy);

                Assert(!player.Potions.OfType<ThingsPorcelainSeal>().Any(),
                    "Porcelain Seal was not discarded on heavy overflow.");
                Assert(player.Creature.Block == 0,
                    $"Porcelain Seal 10+16 vs 30 expected Block=0, got {player.Creature.Block}.");
                Assert(player.Creature.CurrentHp == hpBefore - 4,
                    $"Porcelain Seal 10+16 vs 30 expected 4 HP loss, got {hpBefore - player.Creature.CurrentHp}.");
                Assert(enemy.GetPowerAmount<WeakPower>() == 2,
                    $"Porcelain Seal heavy overflow expected 2 Weak, got {enemy.GetPowerAmount<WeakPower>()}.");
            }
            finally
            {
                DeactivateSyntheticCombatForPotion();
            }
        }

        // Case 3: Exact break (10 Block vs 10 dmg) -> Seal breaks, 16 Block left, 0 HP lost, 2 Weak.
        {
            Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 503UL);
            RunState runState = RunState.CreateForTest([player], seed: "PORCELAIN_SEAL_EXACT");
            var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
            runState.PushRoom(room);
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            Creature enemy = room.CombatState.CreateCreature(
                ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "seal_enemy_3");
            room.CombatState.AddCreature(enemy);

            ActivateSyntheticCombatForPotion(room.CombatState, player);
            try
            {
                var choiceContext = new BlockingPlayerChoiceContext();
                await PotionCmd.TryToProcure(ModelDb.Potion<ThingsPorcelainSeal>().ToMutable(), player);
                await CreatureCmd.GainBlock(player.Creature, 10m, ValueProp.Unpowered, null);
                int hpBefore = player.Creature.CurrentHp;

                await CreatureCmd.Damage(choiceContext, player.Creature, 10m, ValueProp.Move, enemy);

                Assert(!player.Potions.OfType<ThingsPorcelainSeal>().Any(),
                    "Porcelain Seal did not trigger on exact Block break.");
                Assert(player.Creature.Block == 16 && player.Creature.CurrentHp == hpBefore,
                    $"Porcelain Seal exact break expected Block=16 & 0 HP loss, got Block={player.Creature.Block}, HP loss={hpBefore - player.Creature.CurrentHp}.");
                Assert(enemy.GetPowerAmount<WeakPower>() == 2,
                    $"Porcelain Seal exact break expected 2 Weak, got {enemy.GetPowerAmount<WeakPower>()}.");
            }
            finally
            {
                DeactivateSyntheticCombatForPotion();
            }
        }

        // Case 4: Dual Seals on 10 Block vs 25 dmg -> ONLY 1 Seal consumed, 1 Seal stays; then on 30 dmg with 10 Block, BOTH Seals cascade.
        {
            Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 504UL);
            RunState runState = RunState.CreateForTest([player], seed: "PORCELAIN_SEAL_DUAL");
            var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
            runState.PushRoom(room);
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            Creature enemy = room.CombatState.CreateCreature(
                ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "seal_enemy_4");
            room.CombatState.AddCreature(enemy);

            ActivateSyntheticCombatForPotion(room.CombatState, player);
            try
            {
                var choiceContext = new BlockingPlayerChoiceContext();
                await PotionCmd.TryToProcure(ModelDb.Potion<ThingsPorcelainSeal>().ToMutable(), player);
                await PotionCmd.TryToProcure(ModelDb.Potion<ThingsPorcelainSeal>().ToMutable(), player);
                await CreatureCmd.GainBlock(player.Creature, 10m, ValueProp.Unpowered, null);
                int hpBefore = player.Creature.CurrentHp;

                await CreatureCmd.Damage(choiceContext, player.Creature, 25m, ValueProp.Move, enemy);

                Assert(player.Potions.OfType<ThingsPorcelainSeal>().Count() == 1,
                    $"Dual Seals vs 25 dmg should consume only 1 Seal, remaining={player.Potions.OfType<ThingsPorcelainSeal>().Count()}.");
                Assert(player.Creature.Block == 1 && player.Creature.CurrentHp == hpBefore,
                    $"Dual Seals vs 25 dmg expected Block=1 & 0 HP loss, got Block={player.Creature.Block}.");

                // Refill second Seal and test cascade on 10 Block vs 30 dmg (after removing Weak from enemy).
                await PowerCmd.Remove(enemy.GetPower<WeakPower>()!);
                await PotionCmd.TryToProcure(ModelDb.Potion<ThingsPorcelainSeal>().ToMutable(), player);
                await CreatureCmd.GainBlock(player.Creature, 9m, ValueProp.Unpowered, null); // total Block = 10
                await CreatureCmd.Damage(choiceContext, player.Creature, 30m, ValueProp.Move, enemy);

                Assert(!player.Potions.OfType<ThingsPorcelainSeal>().Any(),
                    "Dual Seals vs 30 dmg should cascade and consume both Seals.");
                Assert(player.Creature.Block == 12 && player.Creature.CurrentHp == hpBefore,
                    $"Dual Seals cascade 10+16+16 vs 30 expected Block=12 & 0 HP loss, got Block={player.Creature.Block}, HP loss={hpBefore - player.Creature.CurrentHp}.");
                Assert(enemy.GetPowerAmount<WeakPower>() == 4,
                    $"Dual Seals cascade expected 4 Weak, got {enemy.GetPowerAmount<WeakPower>()}.");
            }
            finally
            {
                DeactivateSyntheticCombatForPotion();
            }
        }

        // Case 5: Non-trigger guards (0 Block, non-breaking hit, Unblockable hit, self-damage) + direct enemy LoseBlock fallback.
        {
            Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 505UL);
            RunState runState = RunState.CreateForTest([player], seed: "PORCELAIN_SEAL_GUARDS");
            var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
            runState.PushRoom(room);
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            Creature enemy = room.CombatState.CreateCreature(
                ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "seal_enemy_5");
            room.CombatState.AddCreature(enemy);

            ActivateSyntheticCombatForPotion(room.CombatState, player);
            try
            {
                var choiceContext = new BlockingPlayerChoiceContext();
                await PotionCmd.TryToProcure(ModelDb.Potion<ThingsPorcelainSeal>().ToMutable(), player);

                // 0 Block vs 15 dmg -> Seal must NOT trigger.
                await CreatureCmd.Damage(choiceContext, player.Creature, 15m, ValueProp.Move, enemy);
                Assert(player.Potions.OfType<ThingsPorcelainSeal>().Count() == 1 && player.Creature.Block == 0,
                    "Porcelain Seal must not trigger when player had 0 Block.");

                // 10 Block vs 9 dmg -> Block not broken -> Seal must NOT trigger.
                await CreatureCmd.GainBlock(player.Creature, 10m, ValueProp.Unpowered, null);
                await CreatureCmd.Damage(choiceContext, player.Creature, 9m, ValueProp.Move, enemy);
                Assert(player.Potions.OfType<ThingsPorcelainSeal>().Count() == 1 && player.Creature.Block == 1,
                    "Porcelain Seal must not trigger when Block is not broken.");

                // 10 Block vs 15 Unblockable dmg -> Block not broken -> Seal must NOT trigger.
                await CreatureCmd.GainBlock(player.Creature, 9m, ValueProp.Unpowered, null);
                await CreatureCmd.Damage(choiceContext, player.Creature, 15m, ValueProp.Unblockable | ValueProp.Unpowered, enemy);
                Assert(player.Potions.OfType<ThingsPorcelainSeal>().Count() == 1 && player.Creature.Block == 10,
                    "Porcelain Seal must not trigger on Unblockable damage.");

                // 10 Block vs 15 self-damage -> dealer is player, not enemy -> Seal must NOT trigger.
                await CreatureCmd.Damage(choiceContext, player.Creature, 15m, ValueProp.Unpowered, player.Creature);
                Assert(player.Potions.OfType<ThingsPorcelainSeal>().Count() == 1 && player.Creature.Block == 0,
                    "Porcelain Seal must not trigger on self-inflicted Block break.");

                // Direct enemy Block-strip (CreatureCmd.LoseBlock with enemy remover) -> AfterBlockBroken fallback triggers Seal.
                await CreatureCmd.GainBlock(player.Creature, 8m, ValueProp.Unpowered, null);
                await CreatureCmd.LoseBlock(choiceContext, player.Creature, 8m, enemy);
                Assert(!player.Potions.OfType<ThingsPorcelainSeal>().Any() &&
                       player.Creature.Block == 16 &&
                       enemy.GetPowerAmount<WeakPower>() == 2,
                    "Porcelain Seal did not trigger on direct enemy LoseBlock break.");
            }
            finally
            {
                DeactivateSyntheticCombatForPotion();
            }
        }

        // Case 6 (F2 08f97ea1 & ae1284de regression): 4-player AoE enemy CreatureCmd.Damage where P2 (3rd target,
        // after P0 and P1) holds Porcelain Seal + 5 Block + BufferPower(2), while interleaved Hook.ModifyDamage(...,
        // CardPreviewMode.None, out _) queries fire between targets AND right before Hook.AfterModifyingDamageAmount.
        // Verifies P2's Seal still shatters pre-damage (Buffer stays 2, 0 HP lost, 1 Block left), applies 2 Weak to
        // the attacker BEFORE hitting P3, and P3 receives weakened damage (15 instead of 20).
        {
            Player p0 = Player.CreateForNewRun<Ironclad>(UnlockState.all, 5061UL);
            Player p1 = Player.CreateForNewRun<Silent>(UnlockState.all, 5062UL);
            Player p2 = Player.CreateForNewRun<Defect>(UnlockState.all, 5063UL);
            Player p3 = Player.CreateForNewRun<Regent>(UnlockState.all, 5064UL);
            RunState runState = RunState.CreateForTest([p0, p1, p2, p3], seed: "PORCELAIN_SEAL_MP_AOE_INTERLEAVE");
            var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
            runState.PushRoom(room);
            foreach (Player p in new[] { p0, p1, p2, p3 })
            {
                p.ResetCombatState();
                room.CombatState.AddPlayer(p);
            }
            Creature enemy = room.CombatState.CreateCreature(
                ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "seal_enemy_6");
            room.CombatState.AddCreature(enemy);

            ActivateSyntheticCombatForPotion(room.CombatState, p0);
            Harmony? interleaver = null;
            int interleavedBetweenTargets = 0;
            int interleavedBeforeAfterMod = 0;
            Action<int, int>? onP1HpChanged = null;
            try
            {
                var choiceContext = new BlockingPlayerChoiceContext();
                await PotionCmd.TryToProcure(ModelDb.Potion<ThingsPorcelainSeal>().ToMutable(), p2);
                await CreatureCmd.GainBlock(p2.Creature, 5m, ValueProp.Unpowered, null);
                await PowerCmd.Apply<BufferPower>(choiceContext, p2.Creature, 2m, p2.Creature, null);

                int p2HpBefore = p2.Creature.CurrentHp;
                int p3HpBefore = p3.Creature.CurrentHp;

                onP1HpChanged = (_, _) =>
                {
                    interleavedBetweenTargets++;
                    _ = Hook.ModifyDamage(
                        runState,
                        room.CombatState,
                        p0.Creature,
                        enemy,
                        20m,
                        ValueProp.Move,
                        null,
                        null,
                        ModifyDamageHookType.All,
                        CardPreviewMode.None,
                        out _);
                };
                p1.Creature.CurrentHpChanged += onP1HpChanged;

                _porcelainSealInterleaveCallback = () =>
                {
                    interleavedBeforeAfterMod++;
                    _ = Hook.ModifyDamage(
                        runState,
                        room.CombatState,
                        p0.Creature,
                        enemy,
                        20m,
                        ValueProp.Move,
                        null,
                        null,
                        ModifyDamageHookType.All,
                        CardPreviewMode.None,
                        out _);
                };
                interleaver = new Harmony($"ThingsConfigProbe.PorcelainInterleave.{Guid.NewGuid():N}");
                MethodInfo afterModMethod = AccessTools.Method(
                    typeof(Hook),
                    nameof(Hook.AfterModifyingDamageAmount),
                    [
                        typeof(IRunState),
                        typeof(ICombatState),
                        typeof(CardModel),
                        typeof(IEnumerable<AbstractModel>),
                    ])
                    ?? throw new MissingMethodException(typeof(Hook).FullName, nameof(Hook.AfterModifyingDamageAmount));
                interleaver.Patch(
                    afterModMethod,
                    prefix: new HarmonyMethod(typeof(ThingsConfigProbeNode), nameof(PorcelainSealInterleavePrefix)));

                await CreatureCmd.Damage(
                    choiceContext,
                    new[] { p0.Creature, p1.Creature, p2.Creature, p3.Creature },
                    20m,
                    ValueProp.Move,
                    enemy);

                Assert(interleavedBetweenTargets > 0 && interleavedBeforeAfterMod > 0,
                    $"Porcelain Seal 4P AoE interleave probe did not fire expected preview queries (between={interleavedBetweenTargets}, preAfterMod={interleavedBeforeAfterMod}).");
                Assert(!p2.Potions.OfType<ThingsPorcelainSeal>().Any(),
                    "Porcelain Seal on P2 was not discarded during 4P AoE with interleaved ModifyDamage.");
                Assert(p2.Creature.Block == 1,
                    $"Porcelain Seal on P2 (5+16 vs 20) expected Block=1, got {p2.Creature.Block}.");
                Assert(p2.Creature.CurrentHp == p2HpBefore,
                    $"Porcelain Seal on P2 expected 0 HP loss, got {p2HpBefore - p2.Creature.CurrentHp}.");
                Assert(p2.Creature.GetPowerAmount<BufferPower>() == 2,
                    $"Porcelain Seal on P2 must shatter pre-damage without consuming BufferPower(2), got {p2.Creature.GetPowerAmount<BufferPower>()}.");
                Assert(enemy.GetPowerAmount<WeakPower>() == 2,
                    $"Porcelain Seal on P2 expected 2 Weak on attacker, got {enemy.GetPowerAmount<WeakPower>()}.");
                Assert(p3HpBefore - p3.Creature.CurrentHp == 15,
                    $"Porcelain Seal on P2 must apply Weak before hitting P3 (expected 15 dmg on P3, got {p3HpBefore - p3.Creature.CurrentHp}).");
            }
            finally
            {
                if (onP1HpChanged is not null)
                    p1.Creature.CurrentHpChanged -= onP1HpChanged;
                if (interleaver is not null)
                    interleaver.UnpatchAll(interleaver.Id);
                _porcelainSealInterleaveCallback = null;
                DeactivateSyntheticCombatForPotion();
            }
        }
    }

    private static Action? _porcelainSealInterleaveCallback;

    private static void PorcelainSealInterleavePrefix()
    {
        Action? callback = _porcelainSealInterleaveCallback;
        if (callback is null)
            return;

        _porcelainSealInterleaveCallback = null;
        try
        {
            callback();
        }
        finally
        {
            _porcelainSealInterleaveCallback = callback;
        }
    }

    private static async System.Threading.Tasks.Task VerifyPrismPhialCombatAsync()
    {
        Player actor = Player.CreateForNewRun<Ironclad>(UnlockState.all, 511UL);
        Player ally = Player.CreateForNewRun<Silent>(UnlockState.all, 512UL);
        RunState runState = RunState.CreateForTest([actor, ally], seed: "PRISM_PHIAL_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        foreach (Player p in new[] { actor, ally })
        {
            p.ResetCombatState();
            room.CombatState.AddPlayer(p);
        }
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "prism_enemy");
        room.CombatState.AddCreature(enemy);

        ActivateSyntheticCombatForPotion(room.CombatState, actor);
        try
        {
            CardModel original = room.CombatState.CreateCard<StrikeIronclad>(actor);
            CardCmd.Upgrade(original);
            await CardPileCmd.Add(original, PileType.Hand);

            PotionModel phial = ModelDb.Potion<ThingsPrismPhial>().ToMutable();
            await PotionCmd.TryToProcure(phial, actor);
            using (PushProbeCardSelector(runState, actor, new FirstNCardSelector(1)))
            {
                await phial.OnUseWrapper(new BlockingPlayerChoiceContext(), actor.Creature);
            }

            IReadOnlyList<CardModel> hand = PileType.Hand.GetPile(actor).Cards;
            Assert(hand.Count == 3,
                $"Prism Phial expected 3 cards in hand (1 original + 2 copies), got {hand.Count}.");
            Assert(!original.Keywords.Contains(CardKeyword.Exhaust) && !original.Keywords.Contains(CardKeyword.Ethereal),
                "Prism Phial mutated the original card's keywords.");
            List<CardModel> copies = hand.Where(c => !ReferenceEquals(c, original)).ToList();
            Assert(copies.Count == 2 &&
                   copies.All(c => c is StrikeIronclad &&
                                   c.IsUpgraded &&
                                   c.Keywords.Contains(CardKeyword.Exhaust) &&
                                   c.Keywords.Contains(CardKeyword.Ethereal)),
                "Prism Phial copies must preserve upgrade state and carry both Exhaust and Ethereal.");

            // Multiplayer ally throw: actor throws Prism Phial at ally -> ally gets 2 Exhaust+Ethereal copies in ally's Hand.
            CardModel allyOriginal = room.CombatState.CreateCard<DefendSilent>(ally);
            await CardPileCmd.Add(allyOriginal, PileType.Hand);
            PotionModel allyPhial = ModelDb.Potion<ThingsPrismPhial>().ToMutable();
            await PotionCmd.TryToProcure(allyPhial, actor);
            using (PushProbeCardSelector(runState, ally, new FirstNCardSelector(1)))
            {
                await allyPhial.OnUseWrapper(new BlockingPlayerChoiceContext(), ally.Creature);
            }
            IReadOnlyList<CardModel> allyHand = PileType.Hand.GetPile(ally).Cards;
            Assert(allyHand.Count == 3 &&
                   allyHand.Count(c => !ReferenceEquals(c, allyOriginal) &&
                                       c is DefendSilent &&
                                       c.Keywords.Contains(CardKeyword.Exhaust) &&
                                       c.Keywords.Contains(CardKeyword.Ethereal)) == 2,
                $"Prism Phial ally throw failed, ally hand count={allyHand.Count}.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifyHearthsideBrewCombatAsync()
    {
        Player p1 = Player.CreateForNewRun<Ironclad>(UnlockState.all, 521UL);
        Player p2 = Player.CreateForNewRun<Silent>(UnlockState.all, 522UL);
        Player deadAlly = Player.CreateForNewRun<Defect>(UnlockState.all, 523UL);
        RunState runState = RunState.CreateForTest([p1, p2, deadAlly], seed: "HEARTHSIDE_BREW_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        foreach (Player p in new[] { p1, p2, deadAlly })
        {
            p.ResetCombatState();
            room.CombatState.AddPlayer(p);
        }
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "hearth_enemy");
        room.CombatState.AddCreature(enemy);
        deadAlly.Creature.SetCurrentHpInternal(0m);

        ActivateSyntheticCombatForPotion(room.CombatState, p1);
        try
        {
            await CardPileCmd.Add(room.CombatState.CreateCard<StrikeIronclad>(p1), PileType.Draw);
            await CardPileCmd.Add(room.CombatState.CreateCard<StrikeSilent>(p2), PileType.Draw);
            await CardPileCmd.Add(room.CombatState.CreateCard<StrikeDefect>(deadAlly), PileType.Draw);

            PotionModel brew = ModelDb.Potion<ThingsHearthsideBrew>().ToMutable();
            await PotionCmd.TryToProcure(brew, p1);
            Assert(!brew.CanThrowAtAlly(),
                "Hearthside Brew (AllAllies) should not require throwing at a single ally.");

            await brew.OnUseWrapper(new BlockingPlayerChoiceContext(), null);

            Assert(p1.Creature.Block == 10 && PileType.Hand.GetPile(p1).Cards.Count == 1,
                $"Hearthside Brew failed for owner: Block={p1.Creature.Block}, Hand={PileType.Hand.GetPile(p1).Cards.Count}.");
            Assert(p2.Creature.Block == 10 && PileType.Hand.GetPile(p2).Cards.Count == 1,
                $"Hearthside Brew failed for living ally: Block={p2.Creature.Block}, Hand={PileType.Hand.GetPile(p2).Cards.Count}.");
            Assert(deadAlly.Creature.Block == 0 && PileType.Hand.GetPile(deadAlly).Cards.Count == 0,
                $"Hearthside Brew should skip dead allies: Block={deadAlly.Creature.Block}, Hand={PileType.Hand.GetPile(deadAlly).Cards.Count}.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifyCinderJarCombatAsync()
    {
        Player actor = Player.CreateForNewRun<Ironclad>(UnlockState.all, 531UL);
        RunState runState = RunState.CreateForTest([actor], seed: "CINDER_JAR_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        actor.ResetCombatState();
        room.CombatState.AddPlayer(actor);
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "cinder_enemy");
        room.CombatState.AddCreature(enemy);

        ActivateSyntheticCombatForPotion(room.CombatState, actor);
        try
        {
            CardModel exhausted = room.CombatState.CreateCard<Bash>(actor);
            await CardPileCmd.Add(exhausted, PileType.Exhaust);
            Assert(PileType.Exhaust.GetPile(actor).Cards.Count == 1,
                "Probe setup failed to place card in Exhaust pile.");

            PotionModel jar = ModelDb.Potion<ThingsCinderJar>().ToMutable();
            await PotionCmd.TryToProcure(jar, actor);
            using (PushProbeCardSelector(runState, actor, new FirstNCardSelector(1)))
            {
                await jar.OnUseWrapper(new BlockingPlayerChoiceContext(), actor.Creature);
            }

            Assert(PileType.Exhaust.GetPile(actor).Cards.Count == 0,
                "Cinder Jar did not remove the selected card from Exhaust pile.");
            Assert(PileType.Hand.GetPile(actor).Cards.Contains(exhausted),
                "Cinder Jar did not put the selected exhausted card into Hand.");

            // Empty Exhaust pile should safely no-op without throwing.
            PotionModel emptyJar = ModelDb.Potion<ThingsCinderJar>().ToMutable();
            await PotionCmd.TryToProcure(emptyJar, actor);
            using (PushProbeCardSelector(runState, actor, new FirstNCardSelector(1)))
            {
                await emptyJar.OnUseWrapper(new BlockingPlayerChoiceContext(), actor.Creature);
            }
            Assert(PileType.Hand.GetPile(actor).Cards.Count == 1,
                "Cinder Jar on empty Exhaust pile altered Hand unexpectedly.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifyFiveNewBatchPotionsAsync()
    {
        ResetAll();
        (PotionPoolModel Pool, PotionModel Canonical, string ConfigKey, PotionRarity Rarity, TargetType Target, bool IsClassPool)[] batchPotions =
        [
            (ModelDb.PotionPool<SharedPotionPool>(), ModelDb.Potion<ThingsSiftingTonic>(), ThingsModConfig.PotionSiftingTonicEnabled, PotionRarity.Common, TargetType.AnyPlayer, false),
            (ModelDb.PotionPool<SharedPotionPool>(), ModelDb.Potion<ThingsQuicksilverDrop>(), ThingsModConfig.PotionQuicksilverDropEnabled, PotionRarity.Uncommon, TargetType.AnyEnemy, false),
            (ModelDb.PotionPool<DefectPotionPool>(), ModelDb.Potion<ThingsSupercoolant>(), ThingsModConfig.PotionSupercoolantEnabled, PotionRarity.Common, TargetType.AnyPlayer, true),
            (ModelDb.PotionPool<NecrobinderPotionPool>(), ModelDb.Potion<ThingsTollAsh>(), ThingsModConfig.PotionTollAshEnabled, PotionRarity.Common, TargetType.AllEnemies, true),
            (ModelDb.PotionPool<RegentPotionPool>(), ModelDb.Potion<ThingsStarlightQuench>(), ThingsModConfig.PotionStarlightQuenchEnabled, PotionRarity.Uncommon, TargetType.AnyPlayer, true),
        ];

        MethodInfo enterCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("EnterUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo exitCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("ExitUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;

        foreach (var (pool, canonical, configKey, expectedRarity, expectedTarget, isClassPool) in batchPotions)
        {
            Assert(canonical.Rarity == expectedRarity &&
                   canonical.Usage == PotionUsage.CombatOnly &&
                   canonical.TargetType == expectedTarget,
                $"{canonical.Id.Entry} rarity/usage/target contract drifted.");
            Assert(ResourceLoader.Exists(canonical.ImagePath) &&
                   ResourceLoader.Exists(canonical.OutlinePath) &&
                   ResourceLoader.Exists(canonical.LargeImagePath),
                $"{canonical.Id.Entry} texture assets missing from mounted PCK.");
            Assert(canonical.Image.GetWidth() == 80 && canonical.Image.GetHeight() == 80 &&
                   canonical.Outline is { } ol && ol.GetWidth() == 80 && ol.GetHeight() == 80 &&
                   canonical.LargeImage.GetWidth() == 256 && canonical.LargeImage.GetHeight() == 256,
                $"{canonical.Id.Entry} texture sizes drifted.");
            string title = canonical.Title.GetFormattedText();
            string desc = canonical.DynamicDescription.GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(title) && !title.Contains(canonical.Id.Entry),
                $"{canonical.Id.Entry} title failed to localize: {title}");
            Assert(!string.IsNullOrWhiteSpace(desc) && !desc.Contains('{'),
                $"{canonical.Id.Entry} description left unresolved placeholder: {desc}");
            PotionModel rt = PotionModel.FromSerializable(canonical.ToMutable().ToSerializable(0));
            Assert(rt.Id == canonical.Id, $"{canonical.Id.Entry} serialization round-trip failed.");

            Assert(pool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"{canonical.Id.Entry} missing from {pool.GetType().Name}.GetUnlockedPotions(all).");
            if (isClassPool)
            {
                Assert(pool.GetUnlockedPotions(UnlockState.none).Any(p => p.Id == canonical.Id),
                    $"{canonical.Id.Entry} missing from {pool.GetType().Name}.GetUnlockedPotions(none).");
            }

            ThingsModConfig.SetValue(configKey, false);
            Assert(!pool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"Disabling {configKey} left {canonical.Id.Entry} in {pool.GetType().Name}.");
            Assert(pool.AllPotions.Any(p => p.Id == canonical.Id),
                $"Disabling {configKey} mutated {pool.GetType().Name}.AllPotions.");
            enterCatalog.Invoke(null, null);
            try
            {
                Assert(UnlockState.all.Potions.Any(p => p.Id == canonical.Id),
                    $"Unfiltered Potion Lab scope hid disabled {canonical.Id.Entry}.");
            }
            finally
            {
                exitCatalog.Invoke(null, null);
            }
            ThingsModConfig.SetValue(configKey, true);
        }

        // Verify Quicksilver Drop custom Power assets & localization.
        PowerModel qsPower = ModelDb.Power<ThingsQuicksilverDropPower>();
        Assert(ResourceLoader.Exists(qsPower.ResolvedBigIconPath) && ResourceLoader.Exists(qsPower.PackedIconPath),
            $"ThingsQuicksilverDropPower icon assets missing: {qsPower.ResolvedBigIconPath}, {qsPower.PackedIconPath}");
        Texture2D bigIcon = ResourceLoader.Load<Texture2D>(qsPower.ResolvedBigIconPath);
        Assert(bigIcon.GetWidth() == 256 && bigIcon.GetHeight() == 256 &&
               qsPower.Icon.GetWidth() == 64 && qsPower.Icon.GetHeight() == 64,
            $"ThingsQuicksilverDropPower icon sizes drifted: big={bigIcon.GetSize()}, icon={qsPower.Icon.GetSize()}");
        string powerTitle = qsPower.Title.GetFormattedText();
        Assert(!string.IsNullOrWhiteSpace(powerTitle) && !powerTitle.Contains(qsPower.Id.Entry),
            $"ThingsQuicksilverDropPower title failed to localize: {powerTitle}");

        ThingsModConfig.SetValue(ThingsModConfig.PotionsEnabled, false);
        foreach (var (pool, canonical, _, _, _, _) in batchPotions)
        {
            Assert(!pool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"PotionsEnabled=false left {canonical.Id.Entry} unlocked in {pool.GetType().Name}.");
        }
        ResetAll();

        await VerifySiftingTonicCombatAsync();
        await VerifyQuicksilverDropCombatAsync();
        await VerifySupercoolantCombatAsync();
        await VerifyTollAshCombatAsync();
        await VerifyStarlightQuenchCombatAsync();
    }

    private static async System.Threading.Tasks.Task VerifySiftingTonicCombatAsync()
    {
        Player actor = Player.CreateForNewRun<Ironclad>(UnlockState.all, 601UL);
        RunState runState = RunState.CreateForTest([actor], seed: "SIFTING_TONIC_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        actor.ResetCombatState();
        room.CombatState.AddPlayer(actor);
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "sifting_enemy");
        room.CombatState.AddCreature(enemy);

        ActivateSyntheticCombatForPotion(room.CombatState, actor);
        try
        {
            CardModel strike = room.CombatState.CreateCard<StrikeIronclad>(actor);
            await CardPileCmd.Add(strike, PileType.Hand);
            await CardPileCmd.Add(room.CombatState.CreateCard<Dazed>(actor), PileType.Hand);
            await CardPileCmd.Add(room.CombatState.CreateCard<Burn>(actor), PileType.Hand);
            await CardPileCmd.Add(room.CombatState.CreateCard<Injury>(actor), PileType.Hand);
            await CardPileCmd.Add(room.CombatState.CreateCard<Clumsy>(actor), PileType.Hand);

            // 4 eligible Status/Curse cards + 1 Attack: selector requests 5 -> capped at 3 by CardSelectorPrefs!
            PotionModel tonic = ModelDb.Potion<ThingsSiftingTonic>().ToMutable();
            await PotionCmd.TryToProcure(tonic, actor);
            Assert(tonic.PassesCustomUsabilityCheck,
                "Sifting Tonic should be usable in solo combat when Hand contains Status/Curse cards.");
            using (PushProbeCardSelector(runState, actor, new FirstNCardSelector(5)))
            {
                await tonic.OnUseWrapper(new BlockingPlayerChoiceContext(), actor.Creature);
            }

            Assert(PileType.Exhaust.GetPile(actor).Cards.Count == 3,
                $"Sifting Tonic should exhaust at most 3 Status/Curse cards, got {PileType.Exhaust.GetPile(actor).Cards.Count}.");
            Assert(PileType.Hand.GetPile(actor).Cards.Contains(strike),
                "Sifting Tonic must never exhaust non-Status/non-Curse cards.");
            Assert(PileType.Hand.GetPile(actor).Cards.Count == 2,
                $"Expected 2 cards left in Hand (1 Strike + 1 unexhausted Status/Curse), got {PileType.Hand.GetPile(actor).Cards.Count}.");
            Assert(actor.Creature.Block == 15,
                $"Sifting Tonic expected 3*5=15 Block, got {actor.Creature.Block}.");

            // Third-party compatibility: a modded Exhaust patch returning null after exhausting must still grant Block.
            PotionModel tonic2 = ModelDb.Potion<ThingsSiftingTonic>().ToMutable();
            await PotionCmd.TryToProcure(tonic2, actor);
            var exhaustHarmony = new Harmony("ThingsConfigProbe.SiftingTonicNullExhaust");
            try
            {
                MethodInfo exhaustMethod = typeof(CardCmd).GetMethod(
                    nameof(CardCmd.Exhaust),
                    BindingFlags.Public | BindingFlags.Static)!;
                MethodInfo nullExhaustPrefix = typeof(ThingsConfigProbeNode).GetMethod(
                    nameof(SiftingTonicNullResultExhaustPrefix),
                    BindingFlags.NonPublic | BindingFlags.Static)!;
                exhaustHarmony.Patch(exhaustMethod, prefix: new HarmonyMethod(nullExhaustPrefix));

                using (PushProbeCardSelector(runState, actor, new FirstNCardSelector(3)))
                {
                    await tonic2.OnUseWrapper(new BlockingPlayerChoiceContext(), actor.Creature);
                }
            }
            finally
            {
                exhaustHarmony.UnpatchAll("ThingsConfigProbe.SiftingTonicNullExhaust");
            }
            Assert(actor.Creature.Block == 20 && PileType.Hand.GetPile(actor).Cards.Count == 1,
                $"Second Sifting Tonic (with null-returning Exhaust patch) expected Block=20 & Hand=1, got Block={actor.Creature.Block}, Hand={PileType.Hand.GetPile(actor).Cards.Count}.");

            // Third-party pseudo-Status/Curse cards (Rarity=Status/Curse but non-Status/Curse CardType) must be recognized.
            var pseudoStatus = new ProbePseudoStatusCard();
            var pseudoCurse = new ProbePseudoCurseCard();
            Assert(ThingsSiftingTonic.IsEligibleStatusOrCurse(pseudoStatus),
                "Sifting Tonic must recognize third-party cards with CardRarity.Status even when CardType != Status.");
            Assert(ThingsSiftingTonic.IsEligibleStatusOrCurse(pseudoCurse),
                "Sifting Tonic must recognize third-party cards with CardRarity.Curse even when CardType != Curse.");
            Assert(!ThingsSiftingTonic.IsEligibleStatusOrCurse(strike),
                "Sifting Tonic must not treat normal Strike cards as Status/Curse.");

            // Solo with 0 eligible Status/Curse cards: usability check disables drinking, and direct OnUse safely no-ops.
            PotionModel emptyTonic = ModelDb.Potion<ThingsSiftingTonic>().ToMutable();
            await PotionCmd.TryToProcure(emptyTonic, actor);
            Assert(!emptyTonic.PassesCustomUsabilityCheck,
                "Sifting Tonic must report PassesCustomUsabilityCheck == false in solo when Hand has no Status/Curse cards.");
            using (PushProbeCardSelector(runState, actor, new FirstNCardSelector(3)))
            {
                await emptyTonic.OnUseWrapper(new BlockingPlayerChoiceContext(), actor.Creature);
            }
            Assert(actor.Creature.Block == 20 && PileType.Hand.GetPile(actor).Cards.Count == 1,
                "Sifting Tonic with 0 Status/Curse cards in Hand should cleanly no-op.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }

        // Multiplayer: PassesCustomUsabilityCheck stays true even when the owner's own Hand has no Status/Curse
        // cards so the potion can still be thrown at a teammate.
        Player mpOwner = Player.CreateForNewRun<Ironclad>(UnlockState.all, 602UL);
        Player mpAlly = Player.CreateForNewRun<Silent>(UnlockState.all, 603UL);
        RunState mpRun = RunState.CreateForTest([mpOwner, mpAlly], seed: "SIFTING_TONIC_MP_USABILITY");
        var mpRoom = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), mpRun);
        mpRun.PushRoom(mpRoom);
        mpOwner.ResetCombatState();
        mpAlly.ResetCombatState();
        mpRoom.CombatState.AddPlayer(mpOwner);
        mpRoom.CombatState.AddPlayer(mpAlly);
        ActivateSyntheticCombatForPotion(mpRoom.CombatState, mpOwner);
        try
        {
            PotionModel mpTonic = ModelDb.Potion<ThingsSiftingTonic>().ToMutable();
            await PotionCmd.TryToProcure(mpTonic, mpOwner);
            Assert(mpTonic.PassesCustomUsabilityCheck,
                "Sifting Tonic must remain usable in multiplayer even if the owner's own Hand has no Status/Curse cards.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static bool SiftingTonicNullResultExhaustPrefix(
        CardModel card,
        bool skipVisuals,
        ref System.Threading.Tasks.Task<CardPileAddResult?> __result)
    {
        __result = ExhaustAndReturnNullAsync(card, skipVisuals);
        return false;
    }

    private static async System.Threading.Tasks.Task<CardPileAddResult?> ExhaustAndReturnNullAsync(
        CardModel card,
        bool skipVisuals)
    {
        await CardPileCmd.Add(card, PileType.Exhaust, CardPilePosition.Bottom, null, skipVisuals);
        return null;
    }

    private sealed class ProbePseudoStatusCard : CardModel
    {
        public ProbePseudoStatusCard() : base(1, CardType.Skill, CardRarity.Status, TargetType.None) { }
    }

    private sealed class ProbePseudoCurseCard : CardModel
    {
        public ProbePseudoCurseCard() : base(-1, CardType.None, CardRarity.Curse, TargetType.None) { }
    }

    private static async System.Threading.Tasks.Task VerifyQuicksilverDropCombatAsync()
    {
        Player actor = Player.CreateForNewRun<Ironclad>(UnlockState.all, 611UL);
        RunState runState = RunState.CreateForTest([actor], seed: "QUICKSILVER_DROP_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        actor.ResetCombatState();
        room.CombatState.AddPlayer(actor);
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "quicksilver_enemy");
        room.CombatState.AddCreature(enemy);
        enemy.SetMaxHpInternal(200m);
        enemy.SetCurrentHpInternal(200m);

        ActivateSyntheticCombatForPotion(room.CombatState, actor);
        try
        {
            var choiceContext = new BlockingPlayerChoiceContext();
            PotionModel drop1 = ModelDb.Potion<ThingsQuicksilverDrop>().ToMutable();
            await PotionCmd.TryToProcure(drop1, actor);
            await drop1.OnUseWrapper(choiceContext, enemy);

            ThingsQuicksilverDropPower? power = enemy.GetPower<ThingsQuicksilverDropPower>();
            Assert(power is not null && power.Amount == 4,
                $"Quicksilver Drop expected 4 stacks of ThingsQuicksilverDropPower, got {power?.Amount ?? 0}.");

            // Powered Attack hit #1: 6 + 4 = 10.
            int hp0 = enemy.CurrentHp;
            await CreatureCmd.Damage(choiceContext, enemy, 6m, ValueProp.Move, actor.Creature);
            Assert(hp0 - enemy.CurrentHp == 10,
                $"Quicksilver Drop powered attack #1 expected 10 dmg, got {hp0 - enemy.CurrentHp}.");

            // Powered Attack hit #2 (multi-hit): 3 + 4 = 7.
            int hp1 = enemy.CurrentHp;
            await CreatureCmd.Damage(choiceContext, enemy, 3m, ValueProp.Move, actor.Creature);
            Assert(hp1 - enemy.CurrentHp == 7,
                $"Quicksilver Drop powered attack #2 expected 7 dmg, got {hp1 - enemy.CurrentHp}.");

            // Unpowered damage (e.g., Orb / Thorns / Potion): must NOT receive +4!
            int hp2 = enemy.CurrentHp;
            await CreatureCmd.Damage(choiceContext, enemy, 5m, ValueProp.Unpowered, actor.Creature);
            Assert(hp2 - enemy.CurrentHp == 5,
                $"Quicksilver Drop must not amplify Unpowered damage: expected 5, got {hp2 - enemy.CurrentHp}.");

            // Stacking a second Quicksilver Drop -> 8 stacks -> 6 + 8 = 14.
            PotionModel drop2 = ModelDb.Potion<ThingsQuicksilverDrop>().ToMutable();
            await PotionCmd.TryToProcure(drop2, actor);
            await drop2.OnUseWrapper(choiceContext, enemy);
            Assert(enemy.GetPowerAmount<ThingsQuicksilverDropPower>() == 8,
                $"Stacking two Quicksilver Drops expected 8 stacks, got {enemy.GetPowerAmount<ThingsQuicksilverDropPower>()}.");
            int hp3 = enemy.CurrentHp;
            await CreatureCmd.Damage(choiceContext, enemy, 6m, ValueProp.Move, actor.Creature);
            Assert(hp3 - enemy.CurrentHp == 14,
                $"Stacked Quicksilver Drop expected 14 dmg, got {hp3 - enemy.CurrentHp}.");

            // Enemy turn end must NOT remove it; Player turn end MUST remove it cleanly.
            await power!.AfterSideTurnEnd(choiceContext, CombatSide.Enemy, [enemy]);
            Assert(enemy.HasPower<ThingsQuicksilverDropPower>(),
                "Quicksilver Drop should expire on Player turn end, not Enemy turn end.");
            await power.AfterSideTurnEnd(choiceContext, CombatSide.Player, [actor.Creature]);
            Assert(!enemy.HasPower<ThingsQuicksilverDropPower>(),
                "Quicksilver Drop did not expire at end of Player turn.");

            int hp4 = enemy.CurrentHp;
            await CreatureCmd.Damage(choiceContext, enemy, 6m, ValueProp.Move, actor.Creature);
            Assert(hp4 - enemy.CurrentHp == 6,
                $"Post-expiry attack expected normal 6 dmg, got {hp4 - enemy.CurrentHp}.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifySupercoolantCombatAsync()
    {
        Player defect = Player.CreateForNewRun<Defect>(UnlockState.all, 621UL);
        RunState runState = RunState.CreateForTest([defect], seed: "SUPERCOOLANT_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        defect.ResetCombatState();
        room.CombatState.AddPlayer(defect);
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "coolant_enemy");
        room.CombatState.AddCreature(enemy);
        enemy.SetMaxHpInternal(100m);
        enemy.SetCurrentHpInternal(100m);

        ActivateSyntheticCombatForPotion(room.CombatState, defect);
        try
        {
            var choiceContext = new BlockingPlayerChoiceContext();

            // 0-orb guard: should cleanly no-op without throwing.
            PotionModel emptyCoolant = ModelDb.Potion<ThingsSupercoolant>().ToMutable();
            await PotionCmd.TryToProcure(emptyCoolant, defect);
            await emptyCoolant.OnUseWrapper(choiceContext, defect.Creature);

            // Channel Frost (2 Block) + Dark (6->12->18 Evoke) + Plasma (1 Energy) -> Supercoolant triggers all passives twice.
            await OrbCmd.Channel<FrostOrb>(choiceContext, defect);
            await OrbCmd.Channel<DarkOrb>(choiceContext, defect);
            await OrbCmd.Channel<PlasmaOrb>(choiceContext, defect);

            int energyBefore = defect.PlayerCombatState!.Energy;
            int blockBefore = defect.Creature.Block;
            DarkOrb dark = defect.PlayerCombatState.OrbQueue.Orbs.OfType<DarkOrb>().Single();
            decimal darkEvokeBefore = dark.EvokeVal;

            PotionModel coolant = ModelDb.Potion<ThingsSupercoolant>().ToMutable();
            await PotionCmd.TryToProcure(coolant, defect);
            await coolant.OnUseWrapper(choiceContext, defect.Creature);

            Assert(defect.PlayerCombatState.OrbQueue.Orbs.Count == 3,
                "Supercoolant must trigger passives without evoking orbs.");
            Assert(defect.Creature.Block == blockBefore + 4,
                $"Supercoolant Frost passive x2 expected +4 Block, got +{defect.Creature.Block - blockBefore}.");
            Assert(dark.EvokeVal == darkEvokeBefore + 12m,
                $"Supercoolant Dark passive x2 expected EvokeVal {darkEvokeBefore + 12m}, got {dark.EvokeVal}.");
            Assert(defect.PlayerCombatState.Energy == energyBefore + 2,
                $"Supercoolant Plasma passive x2 expected +2 Energy, got +{defect.PlayerCombatState.Energy - energyBefore}.");

            // GlassOrb passive mutates PassiveVal (4 -> 3 -> 2) cleanly across double trigger (total 7 dmg).
            await OrbCmd.AddSlots(defect, 1);
            await OrbCmd.Channel<GlassOrb>(choiceContext, defect);
            GlassOrb glass = defect.PlayerCombatState.OrbQueue.Orbs.OfType<GlassOrb>().Single();
            int enemyHpBefore = enemy.CurrentHp;
            PotionModel glassCoolant = ModelDb.Potion<ThingsSupercoolant>().ToMutable();
            await PotionCmd.TryToProcure(glassCoolant, defect);
            await glassCoolant.OnUseWrapper(choiceContext, defect.Creature);
            Assert(enemyHpBefore - enemy.CurrentHp == 7 && glass.PassiveVal == 2m,
                $"Supercoolant GlassOrb passive x2 expected 4+3=7 dmg & PassiveVal=2, got dmg={enemyHpBefore - enemy.CurrentHp}, passive={glass.PassiveVal}.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifyTollAshCombatAsync()
    {
        Player necro = Player.CreateForNewRun<Necrobinder>(UnlockState.all, 631UL);
        RunState runState = RunState.CreateForTest([necro], seed: "TOLL_ASH_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        necro.ResetCombatState();
        room.CombatState.AddPlayer(necro);
        Creature enemyA = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "toll_enemy_a");
        Creature enemyB = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "toll_enemy_b");
        room.CombatState.AddCreature(enemyA);
        room.CombatState.AddCreature(enemyB);
        enemyA.SetCurrentHpInternal(50m);
        enemyB.SetCurrentHpInternal(10m);

        ActivateSyntheticCombatForPotion(room.CombatState, necro);
        try
        {
            PotionModel ash = ModelDb.Potion<ThingsTollAsh>().ToMutable();
            await PotionCmd.TryToProcure(ash, necro);
            Assert(!ash.CanThrowAtAlly(), "Toll Ash (AllEnemies) must not throw at allies.");

            await ash.OnUseWrapper(new BlockingPlayerChoiceContext(), null);

            Assert(enemyA.GetPowerAmount<DoomPower>() == 12 && enemyB.GetPowerAmount<DoomPower>() == 12,
                $"Toll Ash expected 12 Doom on both enemies, got A={enemyA.GetPowerAmount<DoomPower>()}, B={enemyB.GetPowerAmount<DoomPower>()}.");
            Assert(enemyA.IsAlive && enemyB.IsAlive,
                "Toll Ash (Common, like PotionOfDoom) should apply Doom without triggering immediate DoomKill.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifyStarlightQuenchCombatAsync()
    {
        Player regent = Player.CreateForNewRun<Regent>(UnlockState.all, 641UL);
        Player ally = Player.CreateForNewRun<Ironclad>(UnlockState.all, 642UL);
        RunState runState = RunState.CreateForTest([regent, ally], seed: "STARLIGHT_QUENCH_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        foreach (Player p in new[] { regent, ally })
        {
            p.ResetCombatState();
            room.CombatState.AddPlayer(p);
        }
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "quench_enemy");
        room.CombatState.AddCreature(enemy);

        ActivateSyntheticCombatForPotion(room.CombatState, regent);
        try
        {
            var choiceContext = new BlockingPlayerChoiceContext();

            // Case 1: Sovereign Blade is sitting in Exhaust pile -> rescued into Hand (no duplicate!), forged +6, costs 0 this turn.
            SovereignBlade exhaustedBlade = room.CombatState.CreateCard<SovereignBlade>(regent);
            await CardPileCmd.Add(exhaustedBlade, PileType.Exhaust);

            PotionModel quench1 = ModelDb.Potion<ThingsStarlightQuench>().ToMutable();
            await PotionCmd.TryToProcure(quench1, regent);
            await quench1.OnUseWrapper(choiceContext, regent.Creature);

            Assert(regent.PlayerCombatState!.AllCards.OfType<SovereignBlade>().Count() == 1,
                $"Starlight Quench should rescue Exhausted SovereignBlade without duplicating it, count={regent.PlayerCombatState.AllCards.OfType<SovereignBlade>().Count()}.");
            Assert(PileType.Hand.GetPile(regent).Cards.Contains(exhaustedBlade),
                "Starlight Quench did not pull SovereignBlade from Exhaust pile into Hand.");
            Assert(exhaustedBlade.DynamicVars.Damage.BaseValue == 16m,
                $"Starlight Quench Forge(6) expected SovereignBlade damage 10+6=16, got {exhaustedBlade.DynamicVars.Damage.BaseValue}.");
            Assert(exhaustedBlade.EnergyCost.GetWithModifiers(CostModifiers.All) == 0,
                $"Starlight Quench expected SovereignBlade to cost 0 this turn, got {exhaustedBlade.EnergyCost.GetWithModifiers(CostModifiers.All)}.");

            // Case 2: Sovereign Blades in Draw and Discard piles -> both pulled into Hand, forged +6, cost 0 this turn.
            await CardPileCmd.Add(exhaustedBlade, PileType.Draw);
            SovereignBlade discardBlade = room.CombatState.CreateCard<SovereignBlade>(regent);
            await CardPileCmd.Add(discardBlade, PileType.Discard);

            PotionModel quench2 = ModelDb.Potion<ThingsStarlightQuench>().ToMutable();
            await PotionCmd.TryToProcure(quench2, regent);
            await quench2.OnUseWrapper(choiceContext, regent.Creature);

            Assert(PileType.Hand.GetPile(regent).Cards.Contains(exhaustedBlade) &&
                   PileType.Hand.GetPile(regent).Cards.Contains(discardBlade),
                "Starlight Quench did not pull SovereignBlades from Draw & Discard into Hand.");
            Assert(exhaustedBlade.DynamicVars.Damage.BaseValue == 22m &&
                   discardBlade.DynamicVars.Damage.BaseValue == 16m,
                $"Second Starlight Quench Forge(6) damage mismatch: {exhaustedBlade.DynamicVars.Damage.BaseValue}, {discardBlade.DynamicVars.Damage.BaseValue}.");
            Assert(exhaustedBlade.EnergyCost.GetWithModifiers(CostModifiers.All) == 0 &&
                   discardBlade.EnergyCost.GetWithModifiers(CostModifiers.All) == 0,
                "Second Starlight Quench did not set both pulled SovereignBlades to cost 0 this turn.");

            // Case 3: Thrown at Ironclad ally with 0 SovereignBlades anywhere -> Forge(6) spawns one into Hand at 16 dmg costing 0 this turn.
            PotionModel allyQuench = ModelDb.Potion<ThingsStarlightQuench>().ToMutable();
            await PotionCmd.TryToProcure(allyQuench, regent);
            await allyQuench.OnUseWrapper(choiceContext, ally.Creature);

            SovereignBlade? allyBlade = PileType.Hand.GetPile(ally).Cards.OfType<SovereignBlade>().SingleOrDefault();
            Assert(allyBlade is not null,
                "Starlight Quench thrown at 0-blade ally did not forge a SovereignBlade into ally's Hand.");
            Assert(allyBlade!.DynamicVars.Damage.BaseValue == 16m &&
                   allyBlade.EnergyCost.GetWithModifiers(CostModifiers.All) == 0,
                $"Starlight Quench ally SovereignBlade mismatch: dmg={allyBlade.DynamicVars.Damage.BaseValue}, cost={allyBlade.EnergyCost.GetWithModifiers(CostModifiers.All)}.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifyThreeClassBatchPotionsAsync()
    {
        ResetAll();
        (PotionPoolModel Pool, PotionModel Canonical, string ConfigKey, PotionRarity Rarity, TargetType Target)[] batchPotions =
        [
            (ModelDb.PotionPool<IroncladPotionPool>(), ModelDb.Potion<ThingsLancetVinegar>(), ThingsModConfig.PotionLancetVinegarEnabled, PotionRarity.Common, TargetType.AnyPlayer),
            (ModelDb.PotionPool<RegentPotionPool>(), ModelDb.Potion<ThingsStarforgeGrit>(), ThingsModConfig.PotionStarforgeGritEnabled, PotionRarity.Common, TargetType.AnyPlayer),
            (ModelDb.PotionPool<SilentPotionPool>(), ModelDb.Potion<ThingsMiasmaSac>(), ThingsModConfig.PotionMiasmaSacEnabled, PotionRarity.Common, TargetType.AllEnemies),
            (ModelDb.PotionPool<SilentPotionPool>(), ModelDb.Potion<ThingsSleightInk>(), ThingsModConfig.PotionSleightInkEnabled, PotionRarity.Rare, TargetType.AnyPlayer),
        ];

        MethodInfo enterCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("EnterUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo exitCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("ExitUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;

        foreach (var (pool, canonical, configKey, expectedRarity, expectedTarget) in batchPotions)
        {
            Assert(canonical.Rarity == expectedRarity &&
                   canonical.Usage == PotionUsage.CombatOnly &&
                   canonical.TargetType == expectedTarget,
                $"{canonical.Id.Entry} rarity/usage/target contract drifted.");
            Assert(ResourceLoader.Exists(canonical.ImagePath) &&
                   ResourceLoader.Exists(canonical.OutlinePath) &&
                   ResourceLoader.Exists(canonical.LargeImagePath),
                $"{canonical.Id.Entry} texture assets missing from mounted PCK.");
            Assert(canonical.Image.GetWidth() == 80 && canonical.Image.GetHeight() == 80 &&
                   canonical.Outline is { } ol && ol.GetWidth() == 80 && ol.GetHeight() == 80 &&
                   canonical.LargeImage.GetWidth() == 256 && canonical.LargeImage.GetHeight() == 256,
                $"{canonical.Id.Entry} texture sizes drifted.");
            string title = canonical.Title.GetFormattedText();
            string desc = canonical.DynamicDescription.GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(title) && !title.Contains(canonical.Id.Entry),
                $"{canonical.Id.Entry} title failed to localize: {title}");
            Assert(!string.IsNullOrWhiteSpace(desc) && !desc.Contains('{'),
                $"{canonical.Id.Entry} description left unresolved placeholder: {desc}");
            PotionModel rt = PotionModel.FromSerializable(canonical.ToMutable().ToSerializable(0));
            Assert(rt.Id == canonical.Id, $"{canonical.Id.Entry} serialization round-trip failed.");

            Assert(pool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id) &&
                   pool.GetUnlockedPotions(UnlockState.none).Any(p => p.Id == canonical.Id),
                $"{canonical.Id.Entry} missing from {pool.GetType().Name}.GetUnlockedPotions.");

            ThingsModConfig.SetValue(configKey, false);
            Assert(!pool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"Disabling {configKey} left {canonical.Id.Entry} in {pool.GetType().Name}.");
            Assert(pool.AllPotions.Any(p => p.Id == canonical.Id),
                $"Disabling {configKey} mutated {pool.GetType().Name}.AllPotions.");
            enterCatalog.Invoke(null, null);
            try
            {
                Assert(UnlockState.all.Potions.Any(p => p.Id == canonical.Id),
                    $"Unfiltered Potion Lab scope hid disabled {canonical.Id.Entry}.");
            }
            finally
            {
                exitCatalog.Invoke(null, null);
            }
            ThingsModConfig.SetValue(configKey, true);
        }

        ThingsModConfig.SetValue(ThingsModConfig.PotionsEnabled, false);
        foreach (var (pool, canonical, _, _, _) in batchPotions)
        {
            Assert(!pool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"PotionsEnabled=false left {canonical.Id.Entry} unlocked in {pool.GetType().Name}.");
        }
        ResetAll();

        await VerifyLancetVinegarCombatAsync();
        await VerifyStarforgeGritCombatAsync();
        await VerifyMiasmaSacCombatAsync();
        await VerifySleightInkCombatAsync();
    }

    private static async System.Threading.Tasks.Task VerifyLancetVinegarCombatAsync()
    {
        Player ironclad = Player.CreateForNewRun<Ironclad>(UnlockState.all, 691UL);
        RunState runState = RunState.CreateForTest([ironclad], seed: "LANCET_VINEGAR_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        ironclad.ResetCombatState();
        room.CombatState.AddPlayer(ironclad);
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "lancet_enemy");
        room.CombatState.AddCreature(enemy);

        ActivateSyntheticCombatForPotion(room.CombatState, ironclad);
        try
        {
            var choiceContext = new BlockingPlayerChoiceContext();
            // Give Block first to confirm HP loss is unblockable.
            await CreatureCmd.GainBlock(ironclad.Creature, 10m, ValueProp.Unpowered, null);
            int hpBefore = ironclad.Creature.CurrentHp;
            int energyBefore = ironclad.PlayerCombatState!.Energy;
            int strBefore = ironclad.Creature.GetPowerAmount<StrengthPower>();

            PotionModel vinegar = ModelDb.Potion<ThingsLancetVinegar>().ToMutable();
            await PotionCmd.TryToProcure(vinegar, ironclad);
            await vinegar.OnUseWrapper(choiceContext, ironclad.Creature);

            Assert(ironclad.Creature.CurrentHp == hpBefore - 3,
                $"Lancet Vinegar expected -3 unblockable HP loss, got {hpBefore - ironclad.Creature.CurrentHp}.");
            Assert(ironclad.Creature.Block == 10,
                $"Lancet Vinegar should bypass Block, got Block={ironclad.Creature.Block}.");
            Assert(ironclad.PlayerCombatState.Energy == energyBefore + 2,
                $"Lancet Vinegar expected +2 Energy, got {ironclad.PlayerCombatState.Energy - energyBefore}.");
            Assert(ironclad.Creature.GetPowerAmount<StrengthPower>() == strBefore + 1,
                $"Lancet Vinegar expected +1 Strength, got {ironclad.Creature.GetPowerAmount<StrengthPower>() - strBefore}.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifyStarforgeGritCombatAsync()
    {
        Player regent = Player.CreateForNewRun<Regent>(UnlockState.all, 701UL);
        Player ally = Player.CreateForNewRun<Ironclad>(UnlockState.all, 702UL);
        RunState runState = RunState.CreateForTest([regent, ally], seed: "STARFORGE_GRIT_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        foreach (Player p in new[] { regent, ally })
        {
            p.ResetCombatState();
            room.CombatState.AddPlayer(p);
        }
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "starforge_enemy");
        room.CombatState.AddCreature(enemy);

        ActivateSyntheticCombatForPotion(room.CombatState, regent);
        try
        {
            var choiceContext = new BlockingPlayerChoiceContext();
            int starsBefore = regent.PlayerCombatState!.Stars;

            PotionModel grit1 = ModelDb.Potion<ThingsStarforgeGrit>().ToMutable();
            await PotionCmd.TryToProcure(grit1, regent);
            await grit1.OnUseWrapper(choiceContext, regent.Creature);

            Assert(regent.PlayerCombatState.Stars == starsBefore + 2,
                $"Starforge Grit expected +2 Stars, got {regent.PlayerCombatState.Stars - starsBefore}.");
            SovereignBlade? blade = PileType.Hand.GetPile(regent).Cards.OfType<SovereignBlade>().SingleOrDefault();
            Assert(blade is not null && blade.DynamicVars.Damage.BaseValue == 18m,
                $"Starforge Grit Forge(8) SovereignBlade mismatch: dmg={blade?.DynamicVars.Damage.BaseValue}.");

            // Multiplayer ally target check
            int allyStarsBefore = ally.PlayerCombatState!.Stars;
            PotionModel gritAlly = ModelDb.Potion<ThingsStarforgeGrit>().ToMutable();
            await PotionCmd.TryToProcure(gritAlly, regent);
            await gritAlly.OnUseWrapper(choiceContext, ally.Creature);

            Assert(ally.PlayerCombatState.Stars == allyStarsBefore + 2,
                $"Starforge Grit on ally expected +2 Stars, got {ally.PlayerCombatState.Stars - allyStarsBefore}.");
            SovereignBlade? allyBlade = PileType.Hand.GetPile(ally).Cards.OfType<SovereignBlade>().SingleOrDefault();
            Assert(allyBlade is not null && allyBlade.DynamicVars.Damage.BaseValue == 18m,
                $"Starforge Grit on ally Forge(8) mismatch: dmg={allyBlade?.DynamicVars.Damage.BaseValue}.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifyMiasmaSacCombatAsync()
    {
        Player silent = Player.CreateForNewRun<Silent>(UnlockState.all, 711UL);
        RunState runState = RunState.CreateForTest([silent], seed: "MIASMA_SAC_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        silent.ResetCombatState();
        room.CombatState.AddPlayer(silent);
        Creature enemyA = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "miasma_enemy_a");
        Creature enemyB = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "miasma_enemy_b");
        room.CombatState.AddCreature(enemyA);
        room.CombatState.AddCreature(enemyB);

        ActivateSyntheticCombatForPotion(room.CombatState, silent);
        try
        {
            PotionModel sac = ModelDb.Potion<ThingsMiasmaSac>().ToMutable();
            await PotionCmd.TryToProcure(sac, silent);
            await sac.OnUseWrapper(new BlockingPlayerChoiceContext(), null);

            foreach (Creature enemy in new[] { enemyA, enemyB })
            {
                Assert(enemy.GetPowerAmount<PoisonPower>() == 4,
                    $"Miasma Sac expected 4 Poison on {enemy.Name}, got {enemy.GetPowerAmount<PoisonPower>()}.");
                Assert(enemy.GetPowerAmount<WeakPower>() == 1,
                    $"Miasma Sac expected 1 Weak on {enemy.Name}, got {enemy.GetPowerAmount<WeakPower>()}.");
            }
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifySleightInkCombatAsync()
    {
        Player silent = Player.CreateForNewRun<Silent>(UnlockState.all, 721UL);
        RunState runState = RunState.CreateForTest([silent], seed: "SLEIGHT_INK_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        silent.ResetCombatState();
        room.CombatState.AddPlayer(silent);
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "sleight_enemy");
        room.CombatState.AddCreature(enemy);

        ActivateSyntheticCombatForPotion(room.CombatState, silent);
        try
        {
            CardModel dazed = room.CombatState.CreateCard<Dazed>(silent);
            CardModel defend = room.CombatState.CreateCard<DefendSilent>(silent);
            await CardPileCmd.Add(dazed, PileType.Hand);
            await CardPileCmd.Add(defend, PileType.Hand);

            var choiceContext = new BlockingPlayerChoiceContext();
            PotionModel ink = ModelDb.Potion<ThingsSleightInk>().ToMutable();
            await PotionCmd.TryToProcure(ink, silent);
            using (PushProbeCardSelector(runState, silent, new FirstNCardSelector(1)))
            {
                await ink.OnUseWrapper(choiceContext, silent.Creature);
            }

            Assert(!dazed.Keywords.Contains(CardKeyword.Sly) && PileType.Hand.GetPile(silent).Cards.Contains(dazed),
                "Sleight Ink should filter out Unplayable cards like Dazed.");
            Assert(defend.Keywords.Contains(CardKeyword.Sly),
                "Sleight Ink did not permanently add CardKeyword.Sly to selected card.");
            Assert(silent.Creature.Block == 5,
                $"Sleight Ink immediate Sly discard auto-play expected 5 Block, got {silent.Creature.Block}.");
            Assert(PileType.Discard.GetPile(silent).Cards.Contains(defend),
                "Sleight Ink selected card did not end up in Discard after auto-play.");

            // Verify combat-long Sly persists on a subsequent discard.
            await CardPileCmd.Add(defend, PileType.Hand);
            await CardCmd.Discard(choiceContext, defend);
            Assert(silent.Creature.Block == 10,
                $"Sleight Ink persistent Sly did not auto-play on second discard: block={silent.Creature.Block}.");

            // Edge case: only Unplayable card in hand -> clean no-op without throwing.
            PotionModel emptyInk = ModelDb.Potion<ThingsSleightInk>().ToMutable();
            await PotionCmd.TryToProcure(emptyInk, silent);
            using (PushProbeCardSelector(runState, silent, new FirstNCardSelector(1)))
            {
                await emptyInk.OnUseWrapper(choiceContext, silent.Creature);
            }
            Assert(PileType.Hand.GetPile(silent).Cards.Contains(dazed),
                "Sleight Ink on Unplayable-only hand altered Hand unexpectedly.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifySharedKettleAndNegentropyPotionsAsync()
    {
        ResetAll();
        (PotionPoolModel Pool, PotionModel Canonical, string ConfigKey)[] rareSharedPotions =
        [
            (ModelDb.PotionPool<SharedPotionPool>(), ModelDb.Potion<ThingsSharedKettle>(), ThingsModConfig.PotionSharedKettleEnabled),
            (ModelDb.PotionPool<SharedPotionPool>(), ModelDb.Potion<ThingsNegentropy>(), ThingsModConfig.PotionNegentropyEnabled),
        ];

        MethodInfo enterCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("EnterUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo exitCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("ExitUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;

        foreach (var (pool, canonical, configKey) in rareSharedPotions)
        {
            Assert(canonical.Rarity == PotionRarity.Rare &&
                   canonical.Usage == PotionUsage.CombatOnly &&
                   canonical.TargetType == TargetType.AnyPlayer,
                $"{canonical.Id.Entry} rarity/usage/target contract drifted.");
            Assert(ResourceLoader.Exists(canonical.ImagePath) &&
                   ResourceLoader.Exists(canonical.OutlinePath) &&
                   ResourceLoader.Exists(canonical.LargeImagePath),
                $"{canonical.Id.Entry} texture assets missing from mounted PCK.");
            Assert(canonical.Image.GetWidth() == 80 && canonical.Image.GetHeight() == 80 &&
                   canonical.Outline is { } ol && ol.GetWidth() == 80 && ol.GetHeight() == 80 &&
                   canonical.LargeImage.GetWidth() == 256 && canonical.LargeImage.GetHeight() == 256,
                $"{canonical.Id.Entry} texture sizes drifted.");
            string title = canonical.Title.GetFormattedText();
            string desc = canonical.DynamicDescription.GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(title) && !title.Contains(canonical.Id.Entry),
                $"{canonical.Id.Entry} title failed to localize: {title}");
            Assert(!string.IsNullOrWhiteSpace(desc) && !desc.Contains('{'),
                $"{canonical.Id.Entry} description left unresolved placeholder: {desc}");
            PotionModel rt = PotionModel.FromSerializable(canonical.ToMutable().ToSerializable(0));
            Assert(rt.Id == canonical.Id, $"{canonical.Id.Entry} serialization round-trip failed.");

            Assert(pool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"{canonical.Id.Entry} missing from SharedPotionPool.GetUnlockedPotions(all).");

            ThingsModConfig.SetValue(configKey, false);
            Assert(!pool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"Disabling {configKey} left {canonical.Id.Entry} in SharedPotionPool.");
            Assert(pool.AllPotions.Any(p => p.Id == canonical.Id),
                $"Disabling {configKey} mutated SharedPotionPool.AllPotions.");
            enterCatalog.Invoke(null, null);
            try
            {
                Assert(UnlockState.all.Potions.Any(p => p.Id == canonical.Id),
                    $"Unfiltered Potion Lab scope hid disabled {canonical.Id.Entry}.");
            }
            finally
            {
                exitCatalog.Invoke(null, null);
            }
            ThingsModConfig.SetValue(configKey, true);
        }

        // Verify Shared Kettle custom Power assets & localization.
        PowerModel kettlePower = ModelDb.Power<ThingsSharedKettlePower>();
        Assert(kettlePower.Type == PowerType.Buff && !kettlePower.ShouldScaleInMultiplayer,
            "ThingsSharedKettlePower type/multiplayer scaling contract drifted.");
        Assert(ResourceLoader.Exists(kettlePower.ResolvedBigIconPath) && ResourceLoader.Exists(kettlePower.PackedIconPath),
            $"ThingsSharedKettlePower icon assets missing: {kettlePower.ResolvedBigIconPath}, {kettlePower.PackedIconPath}");
        Texture2D bigIcon = ResourceLoader.Load<Texture2D>(kettlePower.ResolvedBigIconPath);
        Assert(bigIcon.GetWidth() == 256 && bigIcon.GetHeight() == 256 &&
               kettlePower.Icon.GetWidth() == 64 && kettlePower.Icon.GetHeight() == 64,
            $"ThingsSharedKettlePower icon sizes drifted: big={bigIcon.GetSize()}, icon={kettlePower.Icon.GetSize()}");
        string powerTitle = kettlePower.Title.GetFormattedText();
        Assert(!string.IsNullOrWhiteSpace(powerTitle) && !powerTitle.Contains(kettlePower.Id.Entry),
            $"ThingsSharedKettlePower title failed to localize: {powerTitle}");

        ThingsModConfig.SetValue(ThingsModConfig.PotionsEnabled, false);
        foreach (var (pool, canonical, _) in rareSharedPotions)
        {
            Assert(!pool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"PotionsEnabled=false left {canonical.Id.Entry} unlocked in SharedPotionPool.");
        }
        ResetAll();

        await VerifySharedKettleCombatAsync();
        await VerifyNegentropyCombatAsync();
        VerifyMultiplayerOnlyPotionGating();
    }

    private static void VerifyMultiplayerOnlyPotionGating()
    {
        ResetAll();

        // Model & catalog contracts.
        Assert(ModelDb.Potion<ThingsHearthsideBrew>().IsMultiplayerOnly &&
               ModelDb.Potion<ThingsSharedKettle>().IsMultiplayerOnly &&
               !ModelDb.Potion<ThingsSiftingTonic>().IsMultiplayerOnly &&
               !ModelDb.Potion<ThingsNegentropy>().IsMultiplayerOnly,
            "Multiplayer-only potion flags drifted on ThingsPotionModel subclasses.");

        PotionConfigItem[] coopCatalogItems = ThingsSettingsCatalog.Potions.Where(p => p.IsCoopOnly).ToArray();
        Assert(coopCatalogItems.Length == 2 &&
               coopCatalogItems.Any(p => p.Id == "hearthside_brew") &&
               coopCatalogItems.Any(p => p.Id == "shared_kettle"),
            $"Expected exactly hearthside_brew and shared_kettle marked IsCoopOnly in ThingsSettingsCatalog, got [{string.Join(", ", coopCatalogItems.Select(p => p.Id))}].");

        ModelId hearthId = ModelDb.Potion<ThingsHearthsideBrew>().Id;
        ModelId kettleId = ModelDb.Potion<ThingsSharedKettle>().Id;
        ModelId siftingId = ModelDb.Potion<ThingsSiftingTonic>().Id;
        ModelId negentropyId = ModelDb.Potion<ThingsNegentropy>().Id;

        // Path A: PotionFactory.GetPotionOptions(Player) gates by player.RunState.Players.Count.
        Player soloPlayer = Player.CreateForNewRun<Ironclad>(UnlockState.all, 751UL);
        RunState soloRun = RunState.CreateForTest([soloPlayer], seed: "COOP_POTION_GATE_SOLO");
        List<PotionModel> soloOptions = PotionFactory.GetPotionOptions(soloPlayer).ToList();
        Assert(!soloOptions.Any(p => p.Id == hearthId) && !soloOptions.Any(p => p.Id == kettleId),
            "Single-player PotionFactory.GetPotionOptions must exclude Hearthside Brew and Shared Kettle.");
        Assert(soloOptions.Any(p => p.Id == siftingId) && soloOptions.Any(p => p.Id == negentropyId),
            "Single-player PotionFactory.GetPotionOptions must keep non-coop shared mod potions.");

        Player mpP1 = Player.CreateForNewRun<Ironclad>(UnlockState.all, 752UL);
        Player mpP2 = Player.CreateForNewRun<Silent>(UnlockState.all, 753UL);
        RunState mpRun = RunState.CreateForTest([mpP1, mpP2], seed: "COOP_POTION_GATE_MP");
        List<PotionModel> mpOptions = PotionFactory.GetPotionOptions(mpP1).ToList();
        Assert(mpOptions.Any(p => p.Id == hearthId) && mpOptions.Any(p => p.Id == kettleId),
            "Multiplayer PotionFactory.GetPotionOptions must include Hearthside Brew and Shared Kettle when enabled.");

        ThingsModConfig.SetValue(ThingsModConfig.PotionHearthsideBrewEnabled, false);
        ThingsModConfig.SetValue(ThingsModConfig.PotionSharedKettleEnabled, false);
        List<PotionModel> mpDisabledOptions = PotionFactory.GetPotionOptions(mpP1).ToList();
        Assert(!mpDisabledOptions.Any(p => p.Id == hearthId) && !mpDisabledOptions.Any(p => p.Id == kettleId),
            "Disabling Hearthside Brew / Shared Kettle must still exclude them in multiplayer.");
        ResetAll();

        // Path B: direct SharedPotionPool.GetUnlockedPotions(UnlockState) calls from vanilla events
        // must exclude multiplayer-only potions during an active single-player run, while keeping
        // Potion Lab (unfiltered catalog scope) and out-of-run lookups unaffected.
        var sharedPool = ModelDb.PotionPool<SharedPotionPool>();
        MethodInfo enterCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("EnterUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo exitCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("ExitUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;

        SetRunManagerStateForTest(soloRun);
        try
        {
            List<PotionModel> activeSoloShared = sharedPool.GetUnlockedPotions(UnlockState.all).ToList();
            Assert(!activeSoloShared.Any(p => p.Id == hearthId) && !activeSoloShared.Any(p => p.Id == kettleId),
                "Active single-player SharedPotionPool.GetUnlockedPotions must exclude Hearthside Brew and Shared Kettle.");
            Assert(activeSoloShared.Any(p => p.Id == siftingId) && activeSoloShared.Any(p => p.Id == negentropyId),
                "Active single-player SharedPotionPool.GetUnlockedPotions must keep solo-eligible shared potions.");

            enterCatalog.Invoke(null, null);
            try
            {
                List<PotionModel> labPotions = UnlockState.all.Potions.ToList();
                Assert(labPotions.Any(p => p.Id == hearthId) && labPotions.Any(p => p.Id == kettleId),
                    "Unfiltered Potion Lab scope must keep Hearthside Brew and Shared Kettle visible during a solo run.");
            }
            finally
            {
                exitCatalog.Invoke(null, null);
            }

            SetRunManagerStateForTest(mpRun);
            List<PotionModel> activeMpShared = sharedPool.GetUnlockedPotions(UnlockState.all).ToList();
            Assert(activeMpShared.Any(p => p.Id == hearthId) && activeMpShared.Any(p => p.Id == kettleId),
                "Active multiplayer SharedPotionPool.GetUnlockedPotions must include Hearthside Brew and Shared Kettle.");
        }
        finally
        {
            SetRunManagerStateForTest(null);
        }

        List<PotionModel> outOfRunShared = sharedPool.GetUnlockedPotions(UnlockState.all).ToList();
        Assert(outOfRunShared.Any(p => p.Id == hearthId) && outOfRunShared.Any(p => p.Id == kettleId),
            "Out-of-run SharedPotionPool.GetUnlockedPotions must include Hearthside Brew and Shared Kettle.");
    }

    private static async System.Threading.Tasks.Task VerifySharedKettleCombatAsync()
    {
        Player ironclad = Player.CreateForNewRun<Ironclad>(UnlockState.all, 701UL);
        Player silent = Player.CreateForNewRun<Silent>(UnlockState.all, 702UL);
        RunState runState = RunState.CreateForTest([ironclad, silent], seed: "SHARED_KETTLE_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        ironclad.ResetCombatState();
        silent.ResetCombatState();
        room.CombatState.AddPlayer(ironclad);
        room.CombatState.AddPlayer(silent);
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "kettle_enemy");
        room.CombatState.AddCreature(enemy);
        enemy.SetMaxHpInternal(200m);
        enemy.SetCurrentHpInternal(200m);

        ActivateSyntheticCombatForPotion(room.CombatState, ironclad);
        try
        {
            var choiceContext = new BlockingPlayerChoiceContext();

            // Give Ironclad +5 Dexterity to verify Shared Kettle grants strictly Unpowered Block.
            await PowerCmd.Apply<DexterityPower>(choiceContext, ironclad.Creature, 5m, ironclad.Creature, null);

            // Throw Shared Kettle at Silent (testing TargetType.AnyPlayer in co-op).
            PotionModel kettle1 = ModelDb.Potion<ThingsSharedKettle>().ToMutable();
            await PotionCmd.TryToProcure(kettle1, ironclad);
            Assert(kettle1.CanThrowAtAlly(), "ThingsSharedKettle must allow throwing at an ally in multiplayer.");
            await kettle1.OnUseWrapper(choiceContext, silent.Creature);

            ThingsSharedKettlePower? power = silent.Creature.GetPower<ThingsSharedKettlePower>();
            Assert(power is not null && power.Amount == 3,
                $"Shared Kettle expected 3 stacks of ThingsSharedKettlePower on Silent, got {power?.Amount ?? 0}.");
            Assert(!ironclad.Creature.HasPower<ThingsSharedKettlePower>(),
                "Shared Kettle should only apply its power to the targeted player.");

            // When Silent plays a card, BOTH Silent and Ironclad gain +3 unpowered Block.
            CardModel silentStrike = room.CombatState.CreateCard<StrikeSilent>(silent);
            await CardPileCmd.Add(silentStrike, PileType.Hand);
            await CardCmd.AutoPlay(choiceContext, silentStrike, enemy);
            Assert(silent.Creature.Block == 3 && ironclad.Creature.Block == 3,
                $"Shared Kettle after Silent played 1 card expected Block=(3,3), got ({silent.Creature.Block},{ironclad.Creature.Block}).");

            // When Ironclad (non-bearer) plays a card, Shared Kettle must NOT trigger.
            CardModel ironcladStrike = room.CombatState.CreateCard<StrikeIronclad>(ironclad);
            await CardPileCmd.Add(ironcladStrike, PileType.Hand);
            await CardCmd.AutoPlay(choiceContext, ironcladStrike, enemy);
            Assert(silent.Creature.Block == 3 && ironclad.Creature.Block == 3,
                $"Non-bearer card play should not trigger Shared Kettle: got ({silent.Creature.Block},{ironclad.Creature.Block}).");

            // Stacking a 2nd Shared Kettle -> 6 stacks -> Silent plays another card -> BOTH gain +6 Block (total 9).
            PotionModel kettle2 = ModelDb.Potion<ThingsSharedKettle>().ToMutable();
            await PotionCmd.TryToProcure(kettle2, ironclad);
            await kettle2.OnUseWrapper(choiceContext, silent.Creature);
            Assert(silent.Creature.GetPowerAmount<ThingsSharedKettlePower>() == 6,
                $"Stacked Shared Kettle expected 6 stacks, got {silent.Creature.GetPowerAmount<ThingsSharedKettlePower>()}.");

            CardModel silentStrike2 = room.CombatState.CreateCard<StrikeSilent>(silent);
            await CardPileCmd.Add(silentStrike2, PileType.Hand);
            await CardCmd.AutoPlay(choiceContext, silentStrike2, enemy);
            Assert(silent.Creature.Block == 9 && ironclad.Creature.Block == 9,
                $"Stacked Shared Kettle after Silent card play expected Block=(9,9), got ({silent.Creature.Block},{ironclad.Creature.Block}).");

            // Enemy turn end must NOT remove it; Player turn end MUST remove it cleanly.
            await power!.AfterSideTurnEnd(choiceContext, CombatSide.Enemy, [enemy]);
            Assert(silent.Creature.HasPower<ThingsSharedKettlePower>(),
                "Shared Kettle should expire on Player turn end, not Enemy turn end.");
            await power.AfterSideTurnEnd(choiceContext, CombatSide.Player, [ironclad.Creature, silent.Creature]);
            Assert(!silent.Creature.HasPower<ThingsSharedKettlePower>(),
                "Shared Kettle did not expire at end of Player turn.");

            CardModel silentStrike3 = room.CombatState.CreateCard<StrikeSilent>(silent);
            await CardPileCmd.Add(silentStrike3, PileType.Hand);
            await CardCmd.AutoPlay(choiceContext, silentStrike3, enemy);
            Assert(silent.Creature.Block == 9 && ironclad.Creature.Block == 9,
                $"Post-expiry card play must not grant Block: got ({silent.Creature.Block},{ironclad.Creature.Block}).");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifyNegentropyCombatAsync()
    {
        Player ironclad = Player.CreateForNewRun<Ironclad>(UnlockState.all, 711UL);
        RunState runState = RunState.CreateForTest([ironclad], seed: "NEGENTROPY_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        ironclad.ResetCombatState();
        room.CombatState.AddPlayer(ironclad);
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "negentropy_enemy");
        room.CombatState.AddCreature(enemy);

        ActivateSyntheticCombatForPotion(room.CombatState, ironclad);
        try
        {
            var choiceContext = new BlockingPlayerChoiceContext();

            // Edge case 1: Empty Hand must cleanly no-op without throwing.
            PotionModel emptyNegentropy = ModelDb.Potion<ThingsNegentropy>().ToMutable();
            await PotionCmd.TryToProcure(emptyNegentropy, ironclad);
            await emptyNegentropy.OnUseWrapper(choiceContext, ironclad.Creature);
            Assert(PileType.Hand.GetPile(ironclad).Cards.Count == 0,
                "Negentropy on empty Hand altered Hand unexpectedly.");

            // Case 2: Mixed Hand (Basic, Attack, Status, Curse) across 2 uses (16 transforms) to verify
            // cross-class pool membership, zero original card survival, and upgraded + unupgraded mix.
            HashSet<CardPoolModel> classPools = ironclad.UnlockState.CharacterCardPools.ToHashSet();
            HashSet<CardPoolModel> observedPools = [];
            int upgradedCount = 0;
            int unupgradedCount = 0;

            for (int round = 0; round < 2; round++)
            {
                List<CardModel> originals =
                [
                    room.CombatState.CreateCard<StrikeIronclad>(ironclad),
                    room.CombatState.CreateCard<DefendIronclad>(ironclad),
                    room.CombatState.CreateCard<Bash>(ironclad),
                    room.CombatState.CreateCard<Dazed>(ironclad),
                    room.CombatState.CreateCard<Burn>(ironclad),
                    room.CombatState.CreateCard<Injury>(ironclad),
                    room.CombatState.CreateCard<Clumsy>(ironclad),
                    room.CombatState.CreateCard<StrikeIronclad>(ironclad),
                ];
                foreach (CardModel card in originals)
                    await CardPileCmd.Add(card, PileType.Hand);

                ModelId[] originalIds = originals.Select(c => c.Id).ToArray();
                PotionModel negentropy = ModelDb.Potion<ThingsNegentropy>().ToMutable();
                await PotionCmd.TryToProcure(negentropy, ironclad);
                await negentropy.OnUseWrapper(choiceContext, ironclad.Creature);

                List<CardModel> transformed = PileType.Hand.GetPile(ironclad).Cards.ToList();
                Assert(transformed.Count == originals.Count,
                    $"Negentropy changed Hand size from {originals.Count} to {transformed.Count}.");

                for (int i = 0; i < transformed.Count; i++)
                {
                    CardModel card = transformed[i];
                    Assert(!originals.Contains(card),
                        "Negentropy left an original card instance in Hand.");
                    Assert(card.Id != originalIds[i],
                        $"Negentropy transformed {originalIds[i]} into the exact same card ID.");
                    Assert(classPools.Contains(card.Pool),
                        $"Negentropy generated non-class card {card.Id.Entry} from pool {card.Pool.GetType().Name}.");
                    Assert(card.CanBeGeneratedInCombat &&
                           card.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare,
                        $"Negentropy generated disallowed rarity/card {card.Id.Entry} ({card.Rarity}).");

                    observedPools.Add(card.Pool);
                    if (card.IsUpgraded)
                        upgradedCount++;
                    else
                        unupgradedCount++;
                }

                // Clear hand before next round.
                foreach (CardModel card in transformed)
                    await CardPileCmd.Add(card, PileType.Discard);
            }

            Assert(observedPools.Count >= 2,
                $"Negentropy across 16 transforms with UnlockState.all should sample multiple character pools, got {observedPools.Count}.");
            Assert(upgradedCount > 0 && unupgradedCount > 0,
                $"Negentropy across 16 transforms should produce both upgraded and unupgraded cards, got upgraded={upgradedCount}, unupgraded={unupgradedCount}.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static async System.Threading.Tasks.Task VerifyFourBrandNewPotionsAsync()
    {
        ResetAll();
        (PotionPoolModel Pool, PotionModel Canonical, string ConfigKey, PotionRarity Rarity, PotionUsage Usage, TargetType Target)[] specs =
        [
            (ModelDb.PotionPool<DefectPotionPool>(), ModelDb.Potion<ThingsTetraCorePlasma>(), ThingsModConfig.PotionTetraCorePlasmaEnabled, PotionRarity.Rare, PotionUsage.CombatOnly, TargetType.AnyPlayer),
            (ModelDb.PotionPool<SharedPotionPool>(), ModelDb.Potion<ThingsClarifyingTonic>(), ThingsModConfig.PotionClarifyingTonicEnabled, PotionRarity.Common, PotionUsage.CombatOnly, TargetType.AnyPlayer),
            (ModelDb.PotionPool<SilentPotionPool>(), ModelDb.Potion<ThingsVenomCatalyst>(), ThingsModConfig.PotionVenomCatalystEnabled, PotionRarity.Uncommon, PotionUsage.CombatOnly, TargetType.AnyEnemy),
            (ModelDb.PotionPool<SharedPotionPool>(), ModelDb.Potion<ThingsMerchantsRebate>(), ThingsModConfig.PotionMerchantsRebateEnabled, PotionRarity.Uncommon, PotionUsage.AnyTime, TargetType.TargetedNoCreature),
        ];

        MethodInfo enterCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("EnterUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo exitCatalog = typeof(CustomPotionPoolPolicy)
            .GetMethod("ExitUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.NonPublic)!;

        foreach (var (pool, canonical, configKey, rarity, usage, targetType) in specs)
        {
            Assert(canonical.Rarity == rarity && canonical.Usage == usage && canonical.TargetType == targetType,
                $"{canonical.Id.Entry} rarity/usage/target contract drifted.");
            Assert(ResourceLoader.Exists(canonical.ImagePath) &&
                   ResourceLoader.Exists(canonical.OutlinePath) &&
                   ResourceLoader.Exists(canonical.LargeImagePath),
                $"{canonical.Id.Entry} texture assets missing from mounted PCK.");
            Assert(canonical.Image.GetWidth() == 80 && canonical.Image.GetHeight() == 80 &&
                   canonical.Outline is { } ol && ol.GetWidth() == 80 && ol.GetHeight() == 80 &&
                   canonical.LargeImage.GetWidth() == 256 && canonical.LargeImage.GetHeight() == 256,
                $"{canonical.Id.Entry} texture sizes drifted.");

            string title = canonical.Title.GetFormattedText();
            string desc = canonical.DynamicDescription.GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(title) && !title.Contains(canonical.Id.Entry),
                $"{canonical.Id.Entry} title failed to localize: {title}");
            Assert(!string.IsNullOrWhiteSpace(desc) && !desc.Contains('{'),
                $"{canonical.Id.Entry} description left unresolved placeholder: {desc}");

            PotionModel rt = PotionModel.FromSerializable(canonical.ToMutable().ToSerializable(0));
            Assert(rt.Id == canonical.Id, $"{canonical.Id.Entry} serialization round-trip failed.");

            Assert(pool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"{canonical.Id.Entry} missing from pool GetUnlockedPotions(all).");

            ThingsModConfig.SetValue(configKey, false);
            Assert(!pool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"Disabling {configKey} left {canonical.Id.Entry} in pool.");
            Assert(pool.AllPotions.Any(p => p.Id == canonical.Id),
                $"Disabling {configKey} mutated AllPotions.");
            enterCatalog.Invoke(null, null);
            try
            {
                Assert(UnlockState.all.Potions.Any(p => p.Id == canonical.Id),
                    $"Unfiltered Potion Lab scope hid disabled {canonical.Id.Entry}.");
            }
            finally
            {
                exitCatalog.Invoke(null, null);
            }
            ThingsModConfig.SetValue(configKey, true);
        }

        Assert(ModelDb.Potion<ThingsMerchantsRebate>().CanBeGeneratedInCombat,
            "ThingsMerchantsRebate must set CanBeGeneratedInCombat = true.");

        ThingsModConfig.SetValue(ThingsModConfig.PotionsEnabled, false);
        foreach (var (pool, canonical, _, _, _, _) in specs)
        {
            Assert(!pool.GetUnlockedPotions(UnlockState.all).Any(p => p.Id == canonical.Id),
                $"PotionsEnabled=false left {canonical.Id.Entry} unlocked.");
        }
        ResetAll();

        await VerifyTetraCorePlasmaCombatAsync();
        await VerifyClarifyingTonicCombatAsync();
        await VerifyVenomCatalystCombatAsync();
        await VerifyMerchantsRebateShopAsync();
    }

    private static async System.Threading.Tasks.Task VerifyTetraCorePlasmaCombatAsync()
    {
        Player defect = Player.CreateForNewRun<Defect>(UnlockState.all, 801UL);
        Player ironclad = Player.CreateForNewRun<Ironclad>(UnlockState.all, 802UL);
        RunState runState = RunState.CreateForTest([defect, ironclad], seed: "TETRA_CORE_PLASMA_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        foreach (Player p in new[] { defect, ironclad })
        {
            p.ResetCombatState();
            room.CombatState.AddPlayer(p);
        }
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "tetra_enemy");
        room.CombatState.AddCreature(enemy);
        enemy.SetMaxHpInternal(200m);
        enemy.SetCurrentHpInternal(200m);

        ActivateSyntheticCombatForPotion(room.CombatState, defect);
        try
        {
            var choiceContext = new BlockingPlayerChoiceContext();
            int enemyHpBefore = enemy.CurrentHp;

            PotionModel potion = ModelDb.Potion<ThingsTetraCorePlasma>().ToMutable();
            await PotionCmd.TryToProcure(potion, defect);
            await potion.OnUseWrapper(choiceContext, defect.Creature);

            Assert(enemy.CurrentHp < enemyHpBefore,
                "Tetra-Core Plasma channeling Plasma as 4th orb into 3 slots must Evoke Lightning damage.");
            IReadOnlyList<OrbModel> orbs = defect.PlayerCombatState!.OrbQueue.Orbs;
            Assert(orbs.Count == 3 &&
                   orbs[0] is FrostOrb &&
                   orbs[1] is DarkOrb &&
                   orbs[2] is PlasmaOrb,
                $"Expected remaining orbs [Frost, Dark, Plasma], got [{string.Join(", ", orbs.Select(o => o.GetType().Name))}].");

            // Multiplayer ally throw at 0-orb-slot Ironclad: auto-creates 1 slot and evokes cleanly.
            int enemyHpBeforeAlly = enemy.CurrentHp;
            PotionModel allyPotion = ModelDb.Potion<ThingsTetraCorePlasma>().ToMutable();
            await PotionCmd.TryToProcure(allyPotion, defect);
            await allyPotion.OnUseWrapper(choiceContext, ironclad.Creature);
            Assert(ironclad.PlayerCombatState!.OrbQueue.Capacity >= 1,
                "Tetra-Core Plasma thrown at 0-slot ally must create at least 1 Orb slot.");
            Assert(enemy.CurrentHp < enemyHpBeforeAlly,
                "Tetra-Core Plasma thrown at 0-slot ally did not evoke Lightning/Dark damage.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }

    private static async System.Threading.Tasks.Task VerifyClarifyingTonicCombatAsync()
    {
        Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 811UL);
        RunState runState = RunState.CreateForTest([player], seed: "CLARIFYING_TONIC_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        player.ResetCombatState();
        room.CombatState.AddPlayer(player);
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "clarify_enemy");
        room.CombatState.AddCreature(enemy);

        ActivateSyntheticCombatForPotion(room.CombatState, player);
        try
        {
            var choiceContext = new BlockingPlayerChoiceContext();

            CardModel aflameCard = room.CombatState.CreateCard<StrikeIronclad>(player);
            CardModel asciiCard = room.CombatState.CreateCard<DefendIronclad>(player);
            CardModel deconCard = room.CombatState.CreateCard<StrikeIronclad>(player);
            await CardPileCmd.Add(aflameCard, PileType.Hand);
            await CardPileCmd.Add(asciiCard, PileType.Hand);
            await CardPileCmd.Add(deconCard, PileType.Hand);

            await CardCmd.Afflict<ThingsAflame>(aflameCard, 2m);
            await CardCmd.Afflict<ThingsAsciiEncoded>(asciiCard, 1m);
            ThingsDeconstructed decon = (await CardCmd.Afflict<ThingsDeconstructed>(deconCard, 1m))!;
            decon.InitializeFragment(42, DeconstructedFragmentKind.Portrait);

            await CardPileCmd.Add(room.CombatState.CreateCard<Bash>(player), PileType.Draw);
            await CardPileCmd.Add(room.CombatState.CreateCard<StrikeIronclad>(player), PileType.Draw);

            await PowerCmd.Apply<WeakPower>(choiceContext, player.Creature, 5m, player.Creature, null);
            await PowerCmd.Apply<FrailPower>(choiceContext, player.Creature, 1m, player.Creature, null);
            await PowerCmd.Apply<VulnerablePower>(choiceContext, player.Creature, 2m, player.Creature, null);

            PotionModel tonic = ModelDb.Potion<ThingsClarifyingTonic>().ToMutable();
            await PotionCmd.TryToProcure(tonic, player);
            await tonic.OnUseWrapper(choiceContext, player.Creature);

            Assert(aflameCard.Affliction is null, "Clarifying Tonic failed to clear ThingsAflame.");
            Assert(asciiCard.Affliction is null, "Clarifying Tonic failed to clear ThingsAsciiEncoded.");
            Assert(deconCard.Affliction is ThingsDeconstructed,
                "Clarifying Tonic must preserve structural ThingsDeconstructed fragments.");
            Assert(player.Creature.GetPowerAmount<WeakPower>() == 3,
                $"Clarifying Tonic Weak 5 -> expected 3, got {player.Creature.GetPowerAmount<WeakPower>()}.");
            Assert(player.Creature.GetPowerAmount<FrailPower>() == 0,
                $"Clarifying Tonic Frail 1 -> expected 0, got {player.Creature.GetPowerAmount<FrailPower>()}.");
            Assert(player.Creature.GetPowerAmount<VulnerablePower>() == 0,
                $"Clarifying Tonic Vulnerable 2 -> expected 0, got {player.Creature.GetPowerAmount<VulnerablePower>()}.");
            Assert(PileType.Hand.GetPile(player).Cards.Count == 4,
                $"Clarifying Tonic expected +1 draw (4 cards in Hand), got {PileType.Hand.GetPile(player).Cards.Count}.");

            // Drinkable cleanly even when Hand has 0 removable afflictions and 0 debuffs.
            PotionModel tonic2 = ModelDb.Potion<ThingsClarifyingTonic>().ToMutable();
            await PotionCmd.TryToProcure(tonic2, player);
            await tonic2.OnUseWrapper(choiceContext, player.Creature);
            Assert(PileType.Hand.GetPile(player).Cards.Count == 5,
                $"Clean Clarifying Tonic use expected 5 cards in Hand, got {PileType.Hand.GetPile(player).Cards.Count}.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }

    private static async System.Threading.Tasks.Task VerifyVenomCatalystCombatAsync()
    {
        Player silent = Player.CreateForNewRun<Silent>(UnlockState.all, 821UL);
        RunState runState = RunState.CreateForTest([silent], seed: "VENOM_CATALYST_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        silent.ResetCombatState();
        room.CombatState.AddPlayer(silent);
        Creature enemyA = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "venom_enemy_a");
        Creature enemyB = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "venom_enemy_b");
        Creature enemyC = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "venom_enemy_c");
        room.CombatState.AddCreature(enemyA);
        room.CombatState.AddCreature(enemyB);
        room.CombatState.AddCreature(enemyC);
        enemyA.SetMaxHpInternal(200m);
        enemyA.SetCurrentHpInternal(200m);
        enemyB.SetMaxHpInternal(200m);
        enemyB.SetCurrentHpInternal(200m);
        enemyC.SetMaxHpInternal(3m);
        enemyC.SetCurrentHpInternal(3m);

        ActivateSyntheticCombatForPotion(room.CombatState, silent);
        try
        {
            var choiceContext = new BlockingPlayerChoiceContext();

            // A) 0 initial Poison -> +5 applied then triggers once for 5 damage, leaving 4 Poison.
            PotionModel p1 = ModelDb.Potion<ThingsVenomCatalyst>().ToMutable();
            await PotionCmd.TryToProcure(p1, silent);
            await p1.OnUseWrapper(choiceContext, enemyA);
            Assert(enemyA.CurrentHp == 195 && enemyA.GetPowerAmount<PoisonPower>() == 4,
                $"Venom Catalyst on unpoisoned target expected (HP=195, Poison=4), got (HP={enemyA.CurrentHp}, Poison={enemyA.GetPowerAmount<PoisonPower>()}).");

            // B) Existing 6 Poison + Accelerant 1 -> +5 = 11 Poison, triggers 2 times (11 + 10 = 21 dmg -> 179 HP, 9 Poison left).
            await PowerCmd.Apply<PoisonPower>(choiceContext, enemyB, 6m, silent.Creature, null);
            await PowerCmd.Apply<AccelerantPower>(choiceContext, silent.Creature, 1m, silent.Creature, null);
            PotionModel p2 = ModelDb.Potion<ThingsVenomCatalyst>().ToMutable();
            await PotionCmd.TryToProcure(p2, silent);
            await p2.OnUseWrapper(choiceContext, enemyB);
            Assert(enemyB.CurrentHp == 179 && enemyB.GetPowerAmount<PoisonPower>() == 9,
                $"Venom Catalyst with Accelerant expected (HP=179, Poison=9), got (HP={enemyB.CurrentHp}, Poison={enemyB.GetPowerAmount<PoisonPower>()}).");

            // C) Lethal kill (3 HP target, 5 Poison).
            PotionModel p3 = ModelDb.Potion<ThingsVenomCatalyst>().ToMutable();
            await PotionCmd.TryToProcure(p3, silent);
            await p3.OnUseWrapper(choiceContext, enemyC);
            Assert(!enemyC.IsAlive, "Venom Catalyst lethal Poison trigger should kill 3 HP enemy cleanly.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }

    private static async System.Threading.Tasks.Task VerifyMerchantsRebateShopAsync()
    {
        Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 831UL);
        Player ally = Player.CreateForNewRun<Silent>(UnlockState.all, 832UL);
        RunState runState = ProbeRuntimeApi.CreateForNewRun(
            [player, ally],
            ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList(),
            [],
            GameMode.Standard,
            0,
            "MERCHANTS_REBATE_PROBE");

        PropertyInfo? ascensionProp = typeof(RunManager).GetProperty("AscensionManager");
        object? prevAscension = ascensionProp?.GetValue(RunManager.Instance);
        ascensionProp?.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(0));
        PropertyInfo? netServiceProp = typeof(RunManager).GetProperty(nameof(RunManager.NetService));
        object? prevNetService = netServiceProp?.GetValue(RunManager.Instance);
        PropertyInfo? rewardSyncProp = typeof(RunManager).GetProperty(nameof(RunManager.RewardSynchronizer));
        object? prevRewardSync = rewardSyncProp?.GetValue(RunManager.Instance);
        var (netService, netWire) = ConfigNetworkFake.Host();
        netWire.Id = player.NetId;
        netServiceProp?.SetValue(RunManager.Instance, netService);
        var locBuffer = new RunLocationTargetedMessageBuffer(netService);
        using var rewardSync = new RewardSynchronizer(locBuffer, netService, runState, player.NetId);
        rewardSyncProp?.SetValue(RunManager.Instance, rewardSync);
        SetRunManagerStateForTest(runState);
        LocalContext.NetId = player.NetId;
        try
        {
            var choiceContext = new BlockingPlayerChoiceContext();
            ThingsMerchantsRebate rebate = (ThingsMerchantsRebate)ModelDb.Potion<ThingsMerchantsRebate>().ToMutable();
            await PotionCmd.TryToProcure(rebate, player);

            // 1) Reject in combat even if target is null or Creature.
            var combatRoom = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
            runState.PushRoom(combatRoom);
            player.ResetCombatState();
            combatRoom.CombatState.AddPlayer(player);
            ActivateSyntheticCombatForPotion(combatRoom.CombatState, player);
            try
            {
                Assert(!ThingsMerchantsRebate.CanThrowAtMerchantRoom(rebate),
                    "ThingsMerchantsRebate must disallow throwing in combat.");
                Assert(!rebate.IsValidTarget(null) && !rebate.IsValidTarget(player.Creature),
                    "ThingsMerchantsRebate IsValidTarget must return false during combat.");
            }
            finally
            {
                DeactivateSyntheticCombatForPotion();
            }

            // 2) Reject out of combat in non-shop rooms (e.g., RestSiteRoom).
            LocalContext.NetId = player.NetId;
            runState.PushRoom(new RestSiteRoom());
            Assert(!ThingsMerchantsRebate.CanThrowAtMerchantRoom(rebate) && !rebate.IsValidTarget(null),
                "ThingsMerchantsRebate must disallow throwing in non-Merchant rooms.");

#if STS2_V113_1
            // 3) Reject in Blitz runs even inside MerchantRoom.
            Player blitzPlayer = Player.CreateForNewRun<Ironclad>(UnlockState.all, 833UL);
            RunState blitzRun = ProbeRuntimeApi.CreateForNewRun(
                [blitzPlayer],
                ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList(),
                [],
                GameMode.Blitz,
                0,
                "MERCHANTS_REBATE_BLITZ_PROBE");
            blitzRun.PushRoom(new MerchantRoom());
            ThingsMerchantsRebate blitzRebate = (ThingsMerchantsRebate)ModelDb.Potion<ThingsMerchantsRebate>().ToMutable();
            await PotionCmd.TryToProcure(blitzRebate, blitzPlayer);
            Assert(!ThingsMerchantsRebate.CanThrowAtMerchantRoom(blitzRebate),
                "ThingsMerchantsRebate must reject Blitz mode.");
#endif

            // 4) Real MerchantRoom: accept null target, reject Creature target, discount all slot types by 50%.
            var shopRoom1 = new MerchantRoom();
            runState.PushRoom(shopRoom1);
            Assert(ThingsMerchantsRebate.CanThrowAtMerchantRoom(rebate),
                "ThingsMerchantsRebate must allow throwing inside MerchantRoom out of combat.");
            Assert(rebate.IsValidTarget(null),
                "ThingsMerchantsRebate must accept null target (MerchantButton) in MerchantRoom.");
            Assert(!rebate.IsValidTarget(player.Creature),
                "ThingsMerchantsRebate must reject Creature targets.");

            MerchantInventory pInv = MerchantInventory.CreateForNormalMerchant(player);
            MerchantInventory aInv = MerchantInventory.CreateForNormalMerchant(ally);
            MerchantCardEntry pCard = pInv.CharacterCardEntries.First();
            MerchantRelicEntry pRelic = pInv.RelicEntries.First();
            MerchantPotionEntry pPotion = pInv.PotionEntries.First();
            MerchantCardRemovalEntry pRemoval = pInv.CardRemovalEntry!;
            MerchantRelicEntry aRelic = aInv.RelicEntries.First();

            FieldInfo costField = typeof(MerchantEntry).GetField("_cost", BindingFlags.Instance | BindingFlags.NonPublic)!;
            costField.SetValue(pCard, 101);
            costField.SetValue(pRelic, 151);
            costField.SetValue(pPotion, 55);
            costField.SetValue(pRemoval, 75);
            costField.SetValue(aRelic, 151);
            PropertyInfo goldProp = typeof(Player).GetProperty(nameof(Player.Gold))!;
            goldProp.SetValue(player, 500);

            await rebate.OnUseWrapper(choiceContext, null);

            Assert(pCard.Cost == 50 && pRelic.Cost == 75 && pPotion.Cost == 27 && pRemoval.Cost == 37,
                $"Merchant's Rebate expected 50% integer prices (50, 75, 27, 37), got ({pCard.Cost}, {pRelic.Cost}, {pPotion.Cost}, {pRemoval.Cost}).");
            Assert(aRelic.Cost == 151,
                $"Co-op ally shop prices must remain untouched (151), got {aRelic.Cost}.");

            // Cannot stack a 2nd rebate potion in the same shop while discount is active.
            ThingsMerchantsRebate rebate2 = (ThingsMerchantsRebate)ModelDb.Potion<ThingsMerchantsRebate>().ToMutable();
            await PotionCmd.TryToProcure(rebate2, player);
            Assert(!ThingsMerchantsRebate.CanThrowAtMerchantRoom(rebate2) && !rebate2.IsValidTarget(null),
                "ThingsMerchantsRebate must disallow stacking while discount is already active.");

            // Coexistence with won Merchant Bargain fight: preserve exact Bargain override price without halving it.
            Type bargainManagerType = typeof(ThingsMerchantBargainPricePolicy).Assembly
                .GetType("STS2_Things.Features.MerchantBargain.MerchantBargainManager", throwOnError: true)!;
            MethodInfo setBargainOverride = bargainManagerType
                .GetMethod("SetPriceOverride", BindingFlags.NonPublic | BindingFlags.Static)!;
            MethodInfo clearBargainOverride = bargainManagerType
                .GetMethod("ClearPriceOverride", BindingFlags.NonPublic | BindingFlags.Static)!;
            setBargainOverride.Invoke(null, [pCard, 42]);
            try
            {
                Assert(pCard.Cost == 42,
                    $"Won Merchant Bargain price (42) must not be doubled-discounted by Merchant's Rebate, got {pCard.Cost}.");
            }
            finally
            {
                clearBargainOverride.Invoke(null, [pCard]);
            }
            Assert(pCard.Cost == 50,
                $"Clearing Bargain override while Rebate active should restore 50% Rebate cost (50), got {pCard.Cost}.");

            // Failed purchase (insufficient gold) keeps discount active.
            goldProp.SetValue(player, 10);
            bool failedPurchase =
#if STS2_V113_1
                await pRelic.OnTryPurchaseUnsynchronized(pInv);
#else
                await pRelic.OnTryPurchaseWrapper(pInv);
#endif
            Assert(!failedPurchase && pRelic.IsStocked && pCard.Cost == 50,
                "Failed shop purchase must not consume Merchant's Rebate discount.");

            // Successful purchase of pRelic clears discount immediately for all remaining slots.
            goldProp.SetValue(player, 200);
            bool purchased =
#if STS2_V113_1
                await pRelic.OnTryPurchaseUnsynchronized(pInv);
#else
                await pRelic.OnTryPurchaseWrapper(pInv);
#endif
            Assert(purchased && !pRelic.IsStocked && player.Gold == 125,
                $"Expected discounted purchase for 75G leaving 125G, got ok={purchased}, stocked={pRelic.IsStocked}, gold={player.Gold}.");
            Assert(pCard.Cost == 101 && pPotion.Cost == 55 && pRemoval.Cost == 75,
                $"Remaining shop slots must snap back to 100% after 1 purchase, got ({pCard.Cost}, {pPotion.Cost}, {pRemoval.Cost}).");

            // Leaving the shop without buying expires active discount cleanly.
            Assert(ThingsMerchantsRebate.CanThrowAtMerchantRoom(rebate2),
                "After consuming the 1st discount, a 2nd rebate potion may be thrown.");
            await rebate2.OnUseWrapper(choiceContext, null);
            Assert(pCard.Cost == 50, "2nd rebate should discount Card slot to 50.");
            runState.PushRoom(new RestSiteRoom());
            runState.PushRoom(new MerchantRoom());
            Assert(pCard.Cost == 101,
                $"Leaving shop without buying must expire rebate discount (expected 101, got {pCard.Cost}).");
        }
        finally
        {
            LocalContext.NetId = null;
            SetRunManagerStateForTest(null);
            rewardSyncProp?.SetValue(RunManager.Instance, prevRewardSync);
            netServiceProp?.SetValue(RunManager.Instance, prevNetService);
            ascensionProp?.SetValue(RunManager.Instance, prevAscension);
        }
    }

    private static async System.Threading.Tasks.Task VerifySealingWaxCombatUseAsync(bool targetAlly)
    {
        Player[] players =
        [
            Player.CreateForNewRun<Ironclad>(UnlockState.all, 301UL),
            Player.CreateForNewRun<Silent>(UnlockState.all, 302UL),
        ];
        RunState runState = RunState.CreateForTest(players, seed: targetAlly ? "SEALING_WAX_ALLY" : "SEALING_WAX_SELF");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        foreach (Player player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
        }
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "wax_probe_enemy");
        room.CombatState.AddCreature(enemy);

        Player actor = players[0];
        Player ally = players[1];
        Creature recipient = targetAlly ? ally.Creature : actor.Creature;
        Creature bystander = targetAlly ? actor.Creature : ally.Creature;

        ActivateSyntheticCombatForPotion(room.CombatState, actor);
        try
        {
            PotionModel wax = ModelDb.Potion<ThingsSealingWax>().ToMutable();
            await PotionCmd.TryToProcure(wax, actor);
            Assert(wax.CanThrowAtAlly(),
                "ThingsSealingWax must allow throwing at an ally in multiplayer combat.");

            var choiceContext = new BlockingPlayerChoiceContext();
            await wax.OnUseWrapper(choiceContext, recipient);

            Assert(recipient.Block == 8,
                $"Expected recipient Block=8 after Sealing Wax (targetAlly={targetAlly}), got {recipient.Block}.");
            Assert(bystander.Block == 0,
                $"Expected bystander Block=0 after Sealing Wax (targetAlly={targetAlly}), got {bystander.Block}.");

            BlurPower? blur = recipient.GetPower<BlurPower>();
            Assert(blur is not null && blur.Amount == 1,
                $"Expected recipient BlurPower=1 after Sealing Wax (targetAlly={targetAlly}), got {blur?.Amount ?? 0}.");
            Assert(!bystander.HasPower<BlurPower>(),
                $"Expected bystander to have no BlurPower (targetAlly={targetAlly}).");
            Assert(!blur!.ShouldClearBlock(recipient),
                "BlurPower must prevent Block from clearing at start of recipient's next turn.");
            Assert(blur.ShouldClearBlock(bystander),
                "BlurPower must not prevent Block clearing on non-owner creatures.");

            await blur.AfterSideTurnStart(CombatSide.Player, [actor.Creature, ally.Creature], room.CombatState);
            Assert(!recipient.HasPower<BlurPower>(),
                "BlurPower should decrement to 0 and be removed after recipient's next turn starts.");
        }
        finally
        {
            DeactivateSyntheticCombatForPotion();
        }
    }


    private static void ActivateSyntheticCombatForPotion(CombatState state, Player localPlayer)
    {
        LocalContext.NetId = localPlayer.NetId;
        CombatManager manager = CombatManager.Instance;
        FieldInfo? legacyStateField = typeof(CombatManager).GetField(
            "_state", BindingFlags.NonPublic | BindingFlags.Instance);
        if (legacyStateField != null)
        {
            legacyStateField.SetValue(manager, state);
            typeof(CombatManager).GetField(
                    "<IsInProgress>k__BackingField",
                    BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(manager, true);
        }
        else
        {
            FieldInfo turnStateField = typeof(CombatManager).GetField(
                    "_turnState", BindingFlags.NonPublic | BindingFlags.Instance)
                ?? throw new MissingFieldException(typeof(CombatManager).FullName, "_turnState");
            object turnState = Activator.CreateInstance(
                    turnStateField.FieldType,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    binder: null,
                    args: [state],
                    culture: null)
                ?? throw new InvalidOperationException("Could not create V113 combat turn state.");
            turnState.GetType().GetProperty("IsInProgress")!.SetValue(turnState, true);
            turnState.GetType().GetProperty("IsStarting")!.SetValue(turnState, false);
            turnStateField.SetValue(manager, turnState);
        }
        manager.StateTracker.SetState(state);

        // On v115.0+, RunState.CreateForTest populates RunModels (e.g. MultiplayerScalingModel)
        // without running RunManager.InitializeShared; bind _runState and _combatState so enemy
        // ValueProp.Move Block scaling works identically to a live run.
        if (state.RunState is RunState concreteRunState &&
            typeof(RunState).GetProperty("RunModels", BindingFlags.Public | BindingFlags.Instance)
                ?.GetValue(concreteRunState) is System.Collections.IEnumerable runModels)
        {
            foreach (object? rm in runModels)
            {
                if (rm == null)
                    continue;
                Type rmType = rm.GetType();
                FieldInfo? runField = rmType.BaseType?.GetField("_runState", BindingFlags.NonPublic | BindingFlags.Instance)
                    ?? rmType.GetField("_runState", BindingFlags.NonPublic | BindingFlags.Instance);
                if (runField != null && runField.GetValue(rm) == null)
                    runField.SetValue(rm, concreteRunState);
                rmType.GetMethod("OnCombatEntered", BindingFlags.Public | BindingFlags.Instance)
                    ?.Invoke(rm, [state]);
            }
        }
    }

    private static void DeactivateSyntheticCombatForPotion()
    {
        LocalContext.NetId = null;
        CombatManager manager = CombatManager.Instance;
        FieldInfo? legacyStateField = typeof(CombatManager).GetField(
            "_state", BindingFlags.NonPublic | BindingFlags.Instance);
        if (legacyStateField != null)
        {
            typeof(CombatManager).GetField(
                    "<IsInProgress>k__BackingField",
                    BindingFlags.NonPublic | BindingFlags.Instance)?
                .SetValue(manager, false);
            legacyStateField.SetValue(manager, null);
            return;
        }
        FieldInfo turnStateField = typeof(CombatManager).GetField(
                "_turnState", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new MissingFieldException(typeof(CombatManager).FullName, "_turnState");
        object? turnState = turnStateField.GetValue(manager);
        turnState?.GetType().GetMethod("Cancel", BindingFlags.Public | BindingFlags.Instance)?
            .Invoke(turnState, null);
        turnStateField.SetValue(manager, null);
    }

    private static void VerifyActualBossSelection()
    {
        ResetAll();
        Overgrowth cached = (Overgrowth)ModelDb.Act<Overgrowth>().ToMutable();
        _ = cached.AllBossEncounters.ToList();
        ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleForced, true);
        ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleWeightPercent, 0);
        for (uint seed = 0; seed < 24; seed++)
        {
            Overgrowth act = seed == 0 ? cached : (Overgrowth)ModelDb.Act<Overgrowth>().ToMutable();
            act.GenerateRooms(new Rng(seed), UnlockState.all);
            act.ApplyDiscoveryOrderModifications(UnlockState.all);
            Assert(act.BossEncounter is ThingsScaleBeetleBossEncounter, "Forced boss was not selected after actual room generation/discovery.");
            act.SetSecondBossEncounter(null);
            Assert(act.SecondBossEncounter is ThingsScaleBeetleBossEncounter, "Single-boss mode removed the Double Boss fight.");
        }
        ResetAll();
        ThingsModConfig.SetValue(ThingsModConfig.BossOnlyModBosses, true);
        foreach (ActModel canonical in new ActModel[] { ModelDb.Act<Overgrowth>(), ModelDb.Act<Underdocks>(), ModelDb.Act<Hive>() })
        {
            for (uint seed = 0; seed < 12; seed++)
            {
                ActModel act = (ActModel)canonical.ToMutable();
                act.GenerateRooms(new Rng(seed), UnlockState.all);
                act.ApplyDiscoveryOrderModifications(UnlockState.all);
                Assert(EncounterSelectionPolicy.IsOwnedBoss(act.BossEncounter), "Only-mod mode selected a vanilla boss.");
            }
        }
        ThingsModConfig.SetValues(new Dictionary<string, object?>
        {
            [ThingsModConfig.BossOriginFogmogWeightPercent] = 0,
            [ThingsModConfig.BossScaleBeetleEnabled] = false,
            [ThingsModConfig.BossSnappingJaxtreeEnabled] = false,
        });
        var fallback = (Overgrowth)ModelDb.Act<Overgrowth>().ToMutable();
        fallback.GenerateRooms(new Rng(36), UnlockState.all);
        Assert(fallback.BossEncounter is not null && !EncounterSelectionPolicy.IsOwnedBoss(fallback.BossEncounter),
            "All-disabled / only-mod mode failed to keep a playable fallback.");
        ResetAll();

        ThingsModConfig.SetValue(ThingsModConfig.BossHumanFaceTowerForced, true);
        ThingsModConfig.SetValue(ThingsModConfig.BossHumanFaceTowerWeightPercent, 0);
        for (uint seed = 0; seed < 12; seed++)
        {
            var depths = (ThingsDepths)ModelDb.Act<ThingsDepths>().ToMutable();
            depths.GenerateRooms(new Rng(seed + 500), UnlockState.all);
            depths.ApplyDiscoveryOrderModifications(UnlockState.all);
            Assert(depths.BossEncounter is ThingsHumanFaceTowerBossEncounter,
                "Forced Human-Faced Tower was not selected in Depths.");
            depths.SetSecondBossEncounter(null);
            Assert(depths.SecondBossEncounter is ThingsHumanFaceTowerBossEncounter,
                "Forced Human-Faced Tower did not populate Double Boss in Depths.");
        }
        ResetAll();

        ThingsModConfig.SetValues(new Dictionary<string, object?>
        {
            [ThingsModConfig.BossHumanFaceTowerForced] = true,
            [ThingsModConfig.BossCaveGodForced] = true,
            [ThingsModConfig.BossHumanFaceTowerWeightPercent] = 0,
            [ThingsModConfig.BossCaveGodWeightPercent] = 0,
        });
        for (uint seed = 0; seed < 12; seed++)
        {
            var depths = (ThingsDepths)ModelDb.Act<ThingsDepths>().ToMutable();
            Assert(depths.AllBossEncounters.Select(e => e.GetType()).SequenceEqual(
                [typeof(ThingsHumanFaceTowerBossEncounter)]),
                "Depths-slot forced boss did not take precedence over Hive-slot BossCaveGodForced in Depths.");
            var rng = new Rng(seed + 900);
            depths.GenerateRooms(rng, UnlockState.all);
            depths.ApplyDiscoveryOrderModifications(UnlockState.all);
            Assert(depths.BossEncounter is ThingsHumanFaceTowerBossEncounter,
                "Dual-forced Depths + Hive bosses did not guarantee Human-Faced Tower in Depths.");
        }
        ResetAll();
        ThingsModConfig.SetValue(ThingsModConfig.BossAbyssalInkmawForced, true);
        ThingsModConfig.SetValue(ThingsModConfig.BossAbyssalInkmawWeightPercent, 0);
        for (uint seed = 0; seed < 12; seed++)
        {
            var depths = (ThingsDepths)ModelDb.Act<ThingsDepths>().ToMutable();
            depths.GenerateRooms(new Rng(seed + 600), UnlockState.all);
            depths.ApplyDiscoveryOrderModifications(UnlockState.all);
            Assert(depths.BossEncounter is ThingsAbyssalInkmawBossEncounter,
                "Forced Abyssal Inkmaw was not selected in Depths.");
            depths.SetSecondBossEncounter(null);
            Assert(depths.SecondBossEncounter is ThingsAbyssalInkmawBossEncounter,
                "Forced Abyssal Inkmaw did not populate Double Boss in Depths.");
        }
        ResetAll();
        ThingsModConfig.SetValues(new Dictionary<string, object?>
        {
            [ThingsModConfig.BossCaveGodEnabled] = false,
            [ThingsModConfig.BossHumanFaceTowerEnabled] = false,
            [ThingsModConfig.BossAbyssalInkmawEnabled] = false,
        });
        var depthsFallback = (ThingsDepths)ModelDb.Act<ThingsDepths>().ToMutable();
        depthsFallback.GenerateRooms(new Rng(777), UnlockState.all);
        Assert(depthsFallback.BossEncounter is KaiserCrabBoss,
            "Disabling all three Depths bosses did not fall back to Kaiser Crab.");
        ResetAll();
    }

    private static void VerifyWeightedSelection()
    {
        EncounterModel mod = ModelDb.Encounter<ThingsOriginFogmogBossEncounter>();
        EncounterModel vanilla = ModelDb.Act<Overgrowth>().BossDiscoveryOrder.First(encounter => !EncounterSelectionPolicy.IsOwnedBoss(encounter));
        EncounterModel[] pool = [mod, vanilla];
        var actualRng = new Rng(901);
        var expectedRng = new Rng(901);
        for (int i = 0; i < 100; i++)
            Assert(EncounterSelectionPolicy.ChooseBoss(actualRng, pool) == expectedRng.NextItem(pool), "Defaults changed seeded selection.");
        Assert(actualRng.NextInt() == expectedRng.NextInt(), "Defaults consumed extra randomness.");
        ThingsModConfig.SetValue(ThingsModConfig.BossOriginFogmogWeightPercent, 900);
        var first = new Rng(761);
        var second = new Rng(761);
        int selected = 0;
        for (int i = 0; i < 2000; i++)
        {
            EncounterModel? pick = EncounterSelectionPolicy.ChooseBoss(first, pool);
            Assert(pick == EncounterSelectionPolicy.ChooseBoss(second, pool), "Weighted selection is not seed-deterministic.");
            if (pick == mod) selected++;
        }
        Assert(selected is > 1680 and < 1900, $"900:100 weights produced {selected}/2000 mod bosses.");
        ThingsModConfig.SetValue(ThingsModConfig.BossOriginFogmogWeightPercent, 0);
        for (int i = 0; i < 100; i++)
            Assert(EncounterSelectionPolicy.ChooseBoss(first, pool) == vanilla, "Zero-weight boss was selected.");
        ResetAll();
    }

    private static void VerifyEliteFrequency()
    {
        static int CountAtRate(int rate)
        {
            ThingsModConfig.SetValue(ThingsModConfig.EncounterSoulRoesWeightPercent, rate);
            int count = 0;
            for (uint seed = 0; seed < 64; seed++)
            {
                Underdocks act = (Underdocks)ModelDb.Act<Underdocks>().ToMutable();
                act.GenerateRooms(new Rng(seed + 124), UnlockState.all);
                Underdocks replay = (Underdocks)ModelDb.Act<Underdocks>().ToMutable();
                replay.GenerateRooms(new Rng(seed + 124), UnlockState.all);
                EncounterModel? previous = null;
                for (int room = 0; room < 15; room++)
                {
                    EncounterModel next = act.PullNextEncounter(RoomType.Elite);
                    Assert(next.Id == replay.PullNextEncounter(RoomType.Elite).Id,
                        "Elite selection is not seed-deterministic.");
                    if (rate is not (0 or 100))
                        Assert(next != previous && !next.SharesTagsWith(previous),
                            "Custom elite frequency repeated a consecutive encounter or tag.");
                    if (next is ThingsSoulRoesEncounter) count++;
                    previous = next;
                    // PullNextEncounter peeks; the game advances on room entry.
                    act.MarkRoomVisited(RoomType.Elite);
                    replay.MarkRoomVisited(RoomType.Elite);
                }
            }
            return count;
        }
        int zero = CountAtRate(0), low = CountAtRate(10), standard = CountAtRate(100), high = CountAtRate(1000);
        Assert(zero == 0, $"Zero-weight elite appeared {zero} times.");
        Assert(high > low * 3 && high > standard && low < standard,
            $"Elite weights only reordered bags instead of changing frequency: low={low}, default={standard}, high={high}.");
        GD.Print($"Elite sampling: disabled={zero}, 10%={low}, default={standard}, 1000%={high} / 960 slots");
        ResetAll();
    }

    private static void VerifyMusicSetting()
    {
        EncounterModel[] bosses = [ModelDb.Encounter<ThingsOriginFogmogBossEncounter>(), ModelDb.Encounter<ThingsScaleBeetleBossEncounter>(),
            ModelDb.Encounter<ThingsGravetideSlugBossEncounter>(), ModelDb.Encounter<ThingsTheLegacyBossEncounter>(),
            ModelDb.Encounter<ThingsBowlbugProgenitorBossEncounter>(), ModelDb.Encounter<ThingsCaveGodBossEncounter>(),
            ModelDb.Encounter<ThingsHumanFaceTowerBossEncounter>(), ModelDb.Encounter<ThingsAbyssalInkmawBossEncounter>()];
        string[] original = bosses.Select(boss => boss.CustomBgm).ToArray();
        Assert(original.All(track => !string.IsNullOrEmpty(track)), "Default boss music disappeared.");
        ThingsModConfig.SetValue(ThingsModConfig.FeatureCustomBgmEnabled, false);
        Assert(bosses.All(boss => boss.CustomBgm == string.Empty && !boss.HasBgm), "Music off did not use the native empty-track sentinel.");
        ThingsModConfig.SetValue(ThingsModConfig.FeatureCustomBgmEnabled, true);
        Assert(bosses.Select(boss => boss.CustomBgm).SequenceEqual(original), "Music on did not restore the original tracks.");
    }

    private static void VerifyConfigBulkActionsAndShareCode()
    {
        try
        {
            VerifySetAllModContentEnabled();
            VerifyUniformAndBulkEncounterStatPercent();
            VerifyConfigShareCode();
            GD.Print("Config bulk actions & share code: PASS");
        }
        finally
        {
            MultiplayerConfig.Clear();
            ResetAll();
            ThingsModConfig.Save();
        }
    }

    private static void VerifySetAllModContentEnabled()
    {
        MultiplayerConfig.Clear();
        ResetAll();
        ThingsModConfig.Save();

        int expectedToggleTotal =
            2 +
            ThingsSettingsCatalog.Bosses.Count +
            ThingsSettingsCatalog.Encounters.Count +
            ThingsSettingsCatalog.Events.Count +
            (1 + ThingsSettingsCatalog.Cards.Count) +
            (1 + ThingsSettingsCatalog.Potions.Count) +
            ThingsSettingsCatalog.Relics.Count +
            3 +
            1;

        var initialState = ThingsModConfig.GetAllModContentToggleState();
        Assert(initialState.TotalCount == expectedToggleTotal && initialState.EnabledCount == expectedToggleTotal,
            $"Expected default AllModContentToggleState=({expectedToggleTotal}/{expectedToggleTotal}), got ({initialState.EnabledCount}/{initialState.TotalCount}).");

        ThingsModConfig.SetValues(new Dictionary<string, object?>
        {
            [ThingsModConfig.BossOnlyModBosses] = true,
            [ThingsModConfig.FeatureGuaranteedDepthsEnabled] = true,
            [ThingsModConfig.FeatureGuaranteedJourneyEnabled] = true,
            [ThingsModConfig.BossOriginFogmogForced] = true,
            [ThingsModConfig.BossGravetideSlugForced] = true,
            [ThingsModConfig.BossCaveGodForced] = true,
            [ThingsModConfig.BossHumanFaceTowerForced] = true,
            [ThingsModConfig.BossImaginationBeastForced] = true,
            [ThingsModConfig.BossScaleBeetleWeightPercent] = 350,
            [ThingsModConfig.EncounterSoulRoesWeightPercent] = 225,
            [ThingsModConfig.EventBackroomsWeightPercent] = 700,
            [ThingsModConfig.BossScaleBeetleStatPercent] = 140,
            [ThingsModConfig.EncounterSoulRoesStatPercent] = 85,
            [ThingsModConfig.FeatureDefensiveEngineGuardsEnabled] = false,
            [ThingsModConfig.FeatureMobileModeEnabled] = true,
            [ThingsModConfig.FeatureLowPerfModeEnabled] = false,
        });

        Assert(ThingsModConfig.SetAllModContentEnabled(false),
            "SetAllModContentEnabled(false) must report changed=true.");

        var disabledState = ThingsModConfig.GetAllModContentToggleState();
        Assert(disabledState.EnabledCount == 0 && disabledState.TotalCount == expectedToggleTotal,
            $"SetAllModContentEnabled(false) left {disabledState.EnabledCount}/{disabledState.TotalCount} toggles enabled.");

        Assert(!ThingsModConfig.IsActDepthsEnabled && !ThingsModConfig.IsActJourneyEnabled,
            "SetAllModContentEnabled(false) did not disable both acts.");
        Assert(!ThingsModConfig.CustomBgmEnabled &&
               !ThingsModConfig.MerchantBargainEnabled &&
               !ThingsModConfig.CrossroadsEnabled &&
               !ThingsModConfig.JourneyCombatPropsEnabled,
            "SetAllModContentEnabled(false) did not disable synced features and BGM.");
        Assert(!ThingsModConfig.GetBool(ThingsModConfig.CardsEnabled) &&
               !ThingsModConfig.GetBool(ThingsModConfig.CardCollisionEnabled) &&
               !ThingsModConfig.GetBool(ThingsModConfig.PotionsEnabled) &&
               !ThingsModConfig.GetBool(ThingsModConfig.PotionSealingWaxEnabled) &&
               !ThingsModConfig.GetBool(ThingsModConfig.NeowRelicWhiteFlagEnabled),
            "SetAllModContentEnabled(false) did not disable cards, potions, and Neow relics.");
        Assert(!ThingsModConfig.BossOnlyModBossesEnabled &&
               !ThingsModConfig.GuaranteedDepthsEnabled &&
               !ThingsModConfig.GuaranteedJourneyEnabled,
            "SetAllModContentEnabled(false) did not clear BossOnlyModBosses and Guaranteed* toggles.");
        foreach (ThingsModConfig.Entry entry in ThingsModConfig.Entries)
        {
            if (entry.Key.EndsWith("Forced", StringComparison.Ordinal))
            {
                Assert(!ThingsModConfig.IsForced(entry.Key),
                    $"SetAllModContentEnabled(false) did not clear {entry.Key}.");
            }
            else if (entry.Category is ThingsModConfig.Category.Boss
                         or ThingsModConfig.Category.Encounter
                         or ThingsModConfig.Category.Event &&
                     entry.Key.EndsWith("Enabled", StringComparison.Ordinal))
            {
                Assert(!ThingsModConfig.GetBool(entry.Key),
                    $"SetAllModContentEnabled(false) left {entry.Key} enabled.");
            }
        }

        Assert(ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleWeightPercent) == 350 &&
               ThingsModConfig.GetInt(ThingsModConfig.EncounterSoulRoesWeightPercent) == 225 &&
               ThingsModConfig.GetInt(ThingsModConfig.EventBackroomsWeightPercent) == 700 &&
               ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleStatPercent) == 140 &&
               ThingsModConfig.GetInt(ThingsModConfig.EncounterSoulRoesStatPercent) == 85 &&
               !ThingsModConfig.DefensiveEngineGuardsEnabled &&
               ThingsModConfig.IsMobileModeEnabled &&
               !ThingsModConfig.IsLowPerfModeEnabled,
            "SetAllModContentEnabled(false) mutated excluded weight/stat/stability/LocalOnly keys.");

        ThingsModConfig.Load();
        Assert(ThingsModConfig.GetAllModContentToggleState().EnabledCount == 0,
            "SetAllModContentEnabled(false) did not persist to disk.");
        Assert(!ThingsModConfig.SetAllModContentEnabled(false),
            "Repeated SetAllModContentEnabled(false) must return changed=false.");

        Assert(ThingsModConfig.SetAllModContentEnabled(true),
            "SetAllModContentEnabled(true) must report changed=true.");
        var reEnabledState = ThingsModConfig.GetAllModContentToggleState();
        Assert(reEnabledState.EnabledCount == expectedToggleTotal && reEnabledState.TotalCount == expectedToggleTotal,
            $"SetAllModContentEnabled(true) resulted in {reEnabledState.EnabledCount}/{reEnabledState.TotalCount}.");
        Assert(!ThingsModConfig.BossOnlyModBossesEnabled &&
               !ThingsModConfig.GuaranteedDepthsEnabled &&
               !ThingsModConfig.GuaranteedJourneyEnabled &&
               ThingsModConfig.Entries
                   .Where(entry => entry.Key.EndsWith("Forced", StringComparison.Ordinal))
                   .All(entry => !ThingsModConfig.IsForced(entry.Key)),
            "SetAllModContentEnabled(true) must NOT enable BossOnlyModBosses, Guaranteed*, or Boss*Forced.");
        Assert(ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleWeightPercent) == 350 &&
               ThingsModConfig.GetInt(ThingsModConfig.EncounterSoulRoesWeightPercent) == 225 &&
               ThingsModConfig.GetInt(ThingsModConfig.EventBackroomsWeightPercent) == 700 &&
               ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleStatPercent) == 140 &&
               ThingsModConfig.GetInt(ThingsModConfig.EncounterSoulRoesStatPercent) == 85 &&
               !ThingsModConfig.DefensiveEngineGuardsEnabled &&
               ThingsModConfig.IsMobileModeEnabled &&
               !ThingsModConfig.IsLowPerfModeEnabled,
            "SetAllModContentEnabled(true) mutated excluded weight/stat/stability/LocalOnly keys.");
        Assert(!ThingsModConfig.SetAllModContentEnabled(true),
            "Repeated SetAllModContentEnabled(true) must return changed=false.");

        ResetAll();
        ThingsModConfig.Save();
    }

    private static void VerifyUniformAndBulkEncounterStatPercent()
    {
        MultiplayerConfig.Clear();
        ResetAll();
        ThingsModConfig.Save();

        ThingsModConfig.Entry[] statEntries = ThingsModConfig.Entries
            .Where(entry => entry.Key.EndsWith("StatPercent", StringComparison.Ordinal))
            .ToArray();
        int expectedStatCount = ThingsSettingsCatalog.Bosses.Count + ThingsSettingsCatalog.Encounters.Count;
        Assert(statEntries.Length == expectedStatCount,
            $"Expected {expectedStatCount} *StatPercent entries, got {statEntries.Length}.");

        Assert(ThingsModConfig.GetUniformEncounterStatPercent(out int min0, out int max0) == 100 &&
               min0 == 100 && max0 == 100 && !ThingsModConfig.HasAnyMonsterStatOverride,
            "Default uniform encounter stat percent must be 100.");

        Assert(ThingsModConfig.SetAllEncounterStatPercent(150),
            "SetAllEncounterStatPercent(150) must return changed=true.");
        Assert(statEntries.All(entry => ThingsModConfig.GetInt(entry.Key) == 150),
            $"SetAllEncounterStatPercent(150) did not update all {expectedStatCount} *StatPercent entries.");
        Assert(ThingsModConfig.GetUniformEncounterStatPercent(out int min1, out int max1) == 150 &&
               min1 == 150 && max1 == 150 && ThingsModConfig.HasAnyMonsterStatOverride,
            $"Expected uniform 150 (min=150, max=150, HasAny=true), got min={min1}, max={max1}.");
        Assert(!ThingsModConfig.SetAllEncounterStatPercent(150),
            "Repeated SetAllEncounterStatPercent(150) must return changed=false.");

        ThingsModConfig.Load();
        Assert(ThingsModConfig.GetUniformEncounterStatPercent(out _, out _) == 150,
            "SetAllEncounterStatPercent(150) did not persist to disk.");

        ThingsModConfig.SetValue(ThingsModConfig.BossOriginFogmogStatPercent, 80);
        Assert(ThingsModConfig.GetUniformEncounterStatPercent(out int min2, out int max2) is null &&
               min2 == 80 && max2 == 150,
            $"Mixed stat percents must return null with min=80, max=150 (got min={min2}, max={max2}).");

        Assert(ThingsModConfig.SetAllEncounterStatPercent(100),
            "SetAllEncounterStatPercent(100) must return changed=true.");
        Assert(statEntries.All(entry => ThingsModConfig.GetInt(entry.Key) == 100) &&
               ThingsModConfig.GetUniformEncounterStatPercent(out int min3, out int max3) == 100 &&
               min3 == 100 && max3 == 100 &&
               !ThingsModConfig.HasAnyMonsterStatOverride,
            $"SetAllEncounterStatPercent(100) did not reset all {expectedStatCount} entries and HasAnyMonsterStatOverride.");

        Assert(ThingsModConfig.SetAllEncounterStatPercent(10) &&
               ThingsModConfig.GetUniformEncounterStatPercent(out int minLow, out int maxLow) == 50 &&
               minLow == 50 && maxLow == 50,
            "SetAllEncounterStatPercent(10) did not clamp to 50.");
        Assert(ThingsModConfig.SetAllEncounterStatPercent(999) &&
               ThingsModConfig.GetUniformEncounterStatPercent(out int minHigh, out int maxHigh) == 300 &&
               minHigh == 300 && maxHigh == 300,
            "SetAllEncounterStatPercent(999) did not clamp to 300.");

        Assert(ThingsModConfig.SetAllEncounterStatPercent(120, save: false) &&
               ThingsModConfig.GetUniformEncounterStatPercent(out _, out _) == 120,
            "SetAllEncounterStatPercent(120, save: false) did not apply in memory.");
        ThingsModConfig.Load();
        Assert(ThingsModConfig.GetUniformEncounterStatPercent(out _, out _) == 300,
            "SetAllEncounterStatPercent(save: false) unexpectedly wrote to disk.");

        ResetAll();
        ThingsModConfig.Save();
    }

    private static void VerifyConfigShareCode()
    {
        MultiplayerConfig.Clear();
        ResetAll();
        ThingsModConfig.Save();

        // 1) Default config exports short THINGS1: code (< 40 chars) and imports cleanly.
        string defaultCode = ThingsConfigShareCode.ExportCurrent();
        Assert(defaultCode.StartsWith(ThingsConfigShareCode.Prefix, StringComparison.Ordinal) &&
               defaultCode.Length < 40,
            $"Default share code expected to start with {ThingsConfigShareCode.Prefix} and be <40 chars, got '{defaultCode}' (len={defaultCode.Length}).");

        ThingsConfigShareCode.ShareCodeImportResult defaultNoOp = ThingsConfigShareCode.TryImport(defaultCode);
        Assert(defaultNoOp.Status == ThingsConfigShareCode.ShareCodeImportStatus.Success &&
               defaultNoOp.AppliedOverrideCount == 0 &&
               defaultNoOp.SkippedUnknownCount == 0 &&
               !defaultNoOp.AnyValueChanged,
            $"Re-importing default share code returned unexpected result: {defaultNoOp}.");

        ThingsModConfig.SetValue(ThingsModConfig.BossOriginFogmogEnabled, false);
        ThingsConfigShareCode.ShareCodeImportResult defaultRestore = ThingsConfigShareCode.TryImport(defaultCode);
        Assert(defaultRestore.Status == ThingsConfigShareCode.ShareCodeImportStatus.Success &&
               defaultRestore.AppliedOverrideCount == 0 &&
               defaultRestore.SkippedUnknownCount == 0 &&
               defaultRestore.AnyValueChanged &&
               ThingsModConfig.IsEnabled(ThingsModConfig.BossOriginFogmogEnabled),
            $"Importing default share code did not restore modified config: {defaultRestore}.");

        // 2) Rich config round-trips bit-for-bit across all 379 synced keys while leaving LocalOnly untouched.
        ThingsModConfig.SetValues(new Dictionary<string, object?>
        {
            [ThingsModConfig.FeatureCustomBgmEnabled] = false,
            [ThingsModConfig.FeatureGuaranteedDepthsEnabled] = true,
            [ThingsModConfig.ActJourneyEnabled] = false,
            [ThingsModConfig.BossOnlyModBosses] = true,
            [ThingsModConfig.BossOriginFogmogEnabled] = false,
            [ThingsModConfig.BossScaleBeetleForced] = true,
            [ThingsModConfig.BossScaleBeetleWeightPercent] = 650,
            [ThingsModConfig.BossScaleBeetleStatPercent] = 185,
            [ThingsModConfig.BossGravetideSlugForced] = true,
            [ThingsModConfig.EncounterSoulRoesEnabled] = false,
            [ThingsModConfig.EncounterLanternFishWeakWeightPercent] = 20,
            [ThingsModConfig.EncounterLanternFishWeakStatPercent] = 75,
            [ThingsModConfig.EventBackroomsEnabled] = false,
            [ThingsModConfig.EventCuttingItCloseWeightPercent] = 825,
            [ThingsModConfig.CardsEnabled] = false,
            [ThingsModConfig.CardCollisionEnabled] = false,
            [ThingsModConfig.PotionSealingWaxEnabled] = false,
            [ThingsModConfig.FeatureMerchantBargainEnabled] = false,
            [ThingsModConfig.FeatureCrossroadsEnabled] = false,
            [ThingsModConfig.NeowRelicWhiteFlagEnabled] = false,
            [ThingsModConfig.FeatureDefensiveEngineGuardsEnabled] = false,
            [ThingsModConfig.FeatureMobileModeEnabled] = true,
            [ThingsModConfig.FeatureLowPerfModeEnabled] = false,
        });

        Dictionary<string, object?> expectedRich = SnapshotSyncedConfig();
        string richCode = ThingsConfigShareCode.ExportCurrent();
        Assert(richCode.StartsWith(ThingsConfigShareCode.Prefix, StringComparison.Ordinal),
            "Rich share code is missing THINGS1: prefix.");

        // Reset to different values AND opposite LocalOnly settings before importing.
        ResetAll();
        ThingsModConfig.SetValues(new Dictionary<string, object?>
        {
            [ThingsModConfig.BossCaveGodEnabled] = false,
            [ThingsModConfig.BossCaveGodStatPercent] = 250,
            [ThingsModConfig.FeatureMobileModeEnabled] = false,
            [ThingsModConfig.FeatureLowPerfModeEnabled] = true,
        });

        ThingsConfigShareCode.ShareCodeImportResult richImport = ThingsConfigShareCode.TryImport(richCode);
        Assert(richImport.Status == ThingsConfigShareCode.ShareCodeImportStatus.Success &&
               richImport.SkippedUnknownCount == 0 &&
               richImport.AppliedOverrideCount >= 20 &&
               richImport.AnyValueChanged,
            $"Rich share code import failed: {richImport}.");
        AssertSyncedConfigMatches(expectedRich, "Rich share code round-trip");
        Assert(!ThingsModConfig.IsMobileModeEnabled && ThingsModConfig.IsLowPerfModeEnabled,
            "Share code import mutated LocalOnly settings.");

        ThingsModConfig.Load();
        AssertSyncedConfigMatches(expectedRich, "Rich share code disk persistence");

        // 3) Chat-wrapped, line-wrapped, lowercase prefix, and trailing English prose paste.
        string payloadPart = richCode[ThingsConfigShareCode.Prefix.Length..];
        int split = payloadPart.Length / 2;
        string chatWrapped = $"给你配置码：\n  {ThingsConfigShareCode.Prefix}{payloadPart[..split]}\r\n  {payloadPart[split..]}  拿去用";
        ResetAll();
        ThingsConfigShareCode.ShareCodeImportResult wrappedImport = ThingsConfigShareCode.TryImport(chatWrapped);
        Assert(wrappedImport.Status == ThingsConfigShareCode.ShareCodeImportStatus.Success &&
               wrappedImport.AnyValueChanged,
            $"Chat-wrapped share code import failed: {wrappedImport}.");
        AssertSyncedConfigMatches(expectedRich, "Chat-wrapped share code import");

        string lowerPrefixWrapped = $"我的配置：things1:{payloadPart}\n欢迎使用";
        ResetAll();
        Assert(ThingsConfigShareCode.TryImport(lowerPrefixWrapped).Status == ThingsConfigShareCode.ShareCodeImportStatus.Success,
            "Lowercase things1: prefix share code failed to import.");
        AssertSyncedConfigMatches(expectedRich, "Lowercase prefix share code import");

        string englishWrapped = $"Here is my build: {richCode} enjoy!";
        ResetAll();
        Assert(ThingsConfigShareCode.TryImport(englishWrapped).Status == ThingsConfigShareCode.ShareCodeImportStatus.Success,
            "English chat-wrapped share code with trailing prose failed to import.");
        AssertSyncedConfigMatches(expectedRich, "English trailing prose share code import");

        // 4) Error handling must return exact error statuses without mutating config.
        Dictionary<string, object?> beforeErrors = SnapshotSyncedConfig();
        Assert(ThingsConfigShareCode.TryImport(null).Status == ThingsConfigShareCode.ShareCodeImportStatus.EmptyInput &&
               ThingsConfigShareCode.TryImport("   \r\n\t ").Status == ThingsConfigShareCode.ShareCodeImportStatus.EmptyInput,
            "Empty/whitespace input did not return EmptyInput.");
        Assert(ThingsConfigShareCode.TryImport("totally invalid text").Status == ThingsConfigShareCode.ShareCodeImportStatus.InvalidFormat &&
               ThingsConfigShareCode.TryImport("THINGS1:   ").Status == ThingsConfigShareCode.ShareCodeImportStatus.InvalidFormat &&
               ThingsConfigShareCode.TryImport("THINGS1:" + new string('A', 33000)).Status == ThingsConfigShareCode.ShareCodeImportStatus.InvalidFormat,
            "Malformed or oversized input did not return InvalidFormat.");

        char[] mutatedMiddle = richCode.ToCharArray();
        int midIdx = ThingsConfigShareCode.Prefix.Length + payloadPart.Length / 2;
        mutatedMiddle[midIdx] = mutatedMiddle[midIdx] == 'A' ? 'B' : 'A';
        Assert(ThingsConfigShareCode.TryImport(new string(mutatedMiddle)).Status == ThingsConfigShareCode.ShareCodeImportStatus.CorruptedChecksum,
            "Single-character middle mutation did not return CorruptedChecksum.");

        char[] mutatedTail = richCode.ToCharArray();
        int tailIdx = mutatedTail.Length - 1;
        mutatedTail[tailIdx] = mutatedTail[tailIdx] == 'A' ? 'B' : 'A';
        Assert(ThingsConfigShareCode.TryImport(new string(mutatedTail)).Status == ThingsConfigShareCode.ShareCodeImportStatus.CorruptedChecksum,
            "Single-character tail mutation did not return CorruptedChecksum.");

        string futureVersionCode = ThingsConfigShareCode.BuildCustomCodeForProbe(
            [new KeyValuePair<string, object>(ThingsModConfig.BossOriginFogmogEnabled, false)],
            formatVersion: 2);
        Assert(ThingsConfigShareCode.TryImport(futureVersionCode).Status == ThingsConfigShareCode.ShareCodeImportStatus.UnsupportedVersion,
            "Unsupported format version 2 did not return UnsupportedVersion.");

        string futureModeCode = ThingsConfigShareCode.BuildCustomCodeForProbe(
            [new KeyValuePair<string, object>(ThingsModConfig.BossOriginFogmogEnabled, false)],
            forceMode: 2);
        Assert(ThingsConfigShareCode.TryImport(futureModeCode).Status == ThingsConfigShareCode.ShareCodeImportStatus.UnsupportedVersion,
            "Unsupported compression mode 2 did not return UnsupportedVersion.");

        AssertSyncedConfigMatches(beforeErrors, "Error paths must not mutate config");

        // 5) Forward compatibility: unknown future keys are skipped cleanly while valid keys apply.
        ResetAll();
        ThingsModConfig.SetValues(new Dictionary<string, object?>
        {
            [ThingsModConfig.FeatureMobileModeEnabled] = false,
            [ThingsModConfig.FeatureLowPerfModeEnabled] = true,
        });

        string forwardCompatCode = ThingsConfigShareCode.BuildCustomCodeForProbe(
        [
            new KeyValuePair<string, object>(ThingsModConfig.BossScaleBeetleStatPercent, 210),
            new KeyValuePair<string, object>(ThingsModConfig.EventBackroomsEnabled, false),
            new KeyValuePair<string, object>("FutureFeatureXEnabled", true),
        ]);
        ThingsConfigShareCode.ShareCodeImportResult forwardResult = ThingsConfigShareCode.TryImport(forwardCompatCode);
        Assert(forwardResult.Status == ThingsConfigShareCode.ShareCodeImportStatus.Success &&
               forwardResult.AppliedOverrideCount == 2 &&
               forwardResult.SkippedUnknownCount == 1 &&
               forwardResult.AnyValueChanged &&
               ThingsModConfig.GetInt(ThingsModConfig.BossScaleBeetleStatPercent) == 210 &&
               !ThingsModConfig.IsEnabled(ThingsModConfig.EventBackroomsEnabled),
            $"Forward compatibility share code import failed: {forwardResult}.");

        string localOnlyAttemptCode = ThingsConfigShareCode.BuildCustomCodeForProbe(
        [
            new KeyValuePair<string, object>("CustomBgmEnabled", false),
            new KeyValuePair<string, object>(ThingsModConfig.FeatureMobileModeEnabled, true),
            new KeyValuePair<string, object>(ThingsModConfig.FeatureLowPerfModeEnabled, false),
        ]);
        ThingsConfigShareCode.ShareCodeImportResult localOnlyResult = ThingsConfigShareCode.TryImport(localOnlyAttemptCode);
        Assert(localOnlyResult.Status == ThingsConfigShareCode.ShareCodeImportStatus.Success &&
               localOnlyResult.AppliedOverrideCount == 1 &&
               localOnlyResult.SkippedUnknownCount == 2 &&
               !ThingsModConfig.CustomBgmEnabled &&
               !ThingsModConfig.IsMobileModeEnabled &&
               ThingsModConfig.IsLowPerfModeEnabled,
            $"Hand-crafted LocalOnly keys must be ignored while legacy aliases resolve: {localOnlyResult}.");

        // 6) Multiplayer lock: client & locked host reject TryImport / bulk edits; client ExportCurrent exports host config.
        ResetAll();
        ThingsModConfig.SetValues(new Dictionary<string, object?>
        {
            [ThingsModConfig.BossScaleBeetleStatPercent] = 190,
            [ThingsModConfig.BossOriginFogmogEnabled] = false,
            [ThingsModConfig.FeatureGuaranteedDepthsEnabled] = true,
            [ThingsModConfig.EventBackroomsEnabled] = false,
            [ThingsModConfig.FeatureCustomBgmEnabled] = false,
        });
        Dictionary<string, object?> hostExpected = SnapshotSyncedConfig();

        var (host, hostWire) = ConfigNetworkFake.Host();
        MultiplayerConfig.Bind(host);
        Assert(MultiplayerConfig.PrepareRun(host), "Host failed to prepare locked session for share code probe.");
        var hostFinalSnapshot = (ThingsConfigSnapshotMessage)hostWire.Sent.Last();

        Assert(ThingsConfigShareCode.TryImport(defaultCode).Status == ThingsConfigShareCode.ShareCodeImportStatus.BlockedByMultiplayerLock,
            "Locked MP host must reject share code import with BlockedByMultiplayerLock.");
        Assert(!ThingsModConfig.SetAllModContentEnabled(true) && !ThingsModConfig.CustomBgmEnabled,
            "Locked MP host must reject SetAllModContentEnabled(true) without partially toggling BGM.");
        Assert(!ThingsModConfig.SetAllModContentEnabled(false) && ThingsModConfig.IsActDepthsEnabled,
            "Locked MP host must reject SetAllModContentEnabled(false).");
        Assert(!ThingsModConfig.SetAllEncounterStatPercent(150),
            "Locked MP host must reject SetAllEncounterStatPercent.");
        MultiplayerConfig.Clear();

        ResetAll();
        ThingsModConfig.SetValues(new Dictionary<string, object?>
        {
            [ThingsModConfig.BossCaveGodEnabled] = false,
            [ThingsModConfig.BossCaveGodStatPercent] = 120,
            [ThingsModConfig.FeatureMobileModeEnabled] = true,
        });
        ThingsModConfig.Save();
        Dictionary<string, object?> clientLocalBefore = SnapshotSyncedConfig();

        var (client, clientWire) = ConfigNetworkFake.Peer();
        MultiplayerConfig.Bind(client);
        clientWire.Deliver(hostFinalSnapshot);

        ThingsConfigShareCode.ShareCodeImportResult clientBlocked = ThingsConfigShareCode.TryImport(defaultCode);
        Assert(clientBlocked.Status == ThingsConfigShareCode.ShareCodeImportStatus.BlockedByMultiplayerLock &&
               !clientBlocked.AnyValueChanged,
            $"MP client must reject TryImport with BlockedByMultiplayerLock, got {clientBlocked}.");
        Assert(!ThingsModConfig.SetAllModContentEnabled(false) &&
               !ThingsModConfig.SetAllEncounterStatPercent(150),
            "MP client must reject SetAllModContentEnabled and SetAllEncounterStatPercent.");

        string exportedHostCode = ThingsConfigShareCode.ExportCurrent();
        MultiplayerConfig.Clear();

        AssertSyncedConfigMatches(clientLocalBefore, "MP client local config must stay untouched after blocked imports/bulk edits");
        Assert(ThingsModConfig.IsMobileModeEnabled,
            "MP client LocalOnly setting was altered.");

        ResetAll();
        ThingsConfigShareCode.ShareCodeImportResult importedHostCode = ThingsConfigShareCode.TryImport(exportedHostCode);
        Assert(importedHostCode.Status == ThingsConfigShareCode.ShareCodeImportStatus.Success,
            $"Exported MP host share code failed to import locally: {importedHostCode}.");
        AssertSyncedConfigMatches(hostExpected, "MP client ExportCurrent() must export active effective host config");
    }

    private static Dictionary<string, object?> SnapshotSyncedConfig()
    {
        var snapshot = new Dictionary<string, object?>(ThingsModConfig.SyncedEntries.Count, StringComparer.Ordinal);
        foreach (ThingsModConfig.Entry entry in ThingsModConfig.SyncedEntries)
            snapshot[entry.Key] = entry.Default is bool ? ThingsModConfig.GetBool(entry.Key) : ThingsModConfig.GetInt(entry.Key);
        return snapshot;
    }

    private static void AssertSyncedConfigMatches(Dictionary<string, object?> expected, string context)
    {
        int expectedSyncedCount = ThingsModConfig.Entries.Count(entry => !entry.LocalOnly);
        Assert(ThingsModConfig.SyncedEntries.Count == expectedSyncedCount &&
               ThingsModConfig.SyncedEntries.Count == expected.Count,
            $"Expected {expectedSyncedCount} SyncedEntries (snapshot={expected.Count}), got {ThingsModConfig.SyncedEntries.Count}.");
        foreach (ThingsModConfig.Entry entry in ThingsModConfig.SyncedEntries)
        {
            object actual = entry.Default is bool ? ThingsModConfig.GetBool(entry.Key) : ThingsModConfig.GetInt(entry.Key);
            Assert(Equals(actual, expected[entry.Key]),
                $"{context}: mismatch on {entry.Key} (got {actual}, expected {expected[entry.Key]}).");
        }
    }

    private static void ResetAll()
    {
        ThingsModConfig.SetValues(ThingsModConfig.Entries.ToDictionary(entry => entry.Key, entry => (object?)entry.Default));
    }

    // ---- 脚手架（沿用 ModelId 探针模式）----

    private static void MountPublishedPck()
    {
        string[] args = OS.GetCmdlineUserArgs();
        Assert(args.Length >= 1, "Probe requires an absolute PCK path.");
        Assert(ProjectSettings.LoadResourcePack(args[0], replaceFiles: true),
            $"Could not mount published PCK: {args[0]}");
    }

    private static void RegisterSyntheticMod(Assembly implementationAssembly)
    {
        IList mods = (IList)typeof(ModManager).GetField("_mods", BindingFlags.NonPublic | BindingFlags.Static)!
            .GetValue(null)!;
        mods.Clear();
        mods.Add(CreateSyntheticMod("STS2_Things", "STS2_Things Config Probe", implementationAssembly));
        if (OS.GetCmdlineUserArgs().Length > 1 && !OS.GetCmdlineUserArgs().Contains("--neow-only"))
            mods.Add(CreateSyntheticMod("ConfigNetworkProbe", "Config Network Probe", typeof(ThingsConfigProbeNode).Assembly));
    }

    private static object CreateSyntheticMod(string id, string name, Assembly assembly)
    {
        Assembly gameAssembly = typeof(ModManager).Assembly;
        Type modType = gameAssembly.GetType("MegaCrit.Sts2.Core.Modding.Mod", throwOnError: true)!;
        Type manifestType = gameAssembly.GetType("MegaCrit.Sts2.Core.Modding.ModManifest", throwOnError: true)!;
        object mod = Activator.CreateInstance(modType)!;
        object manifest = Activator.CreateInstance(manifestType)!;
        manifestType.GetField("id")!.SetValue(manifest, id);
        manifestType.GetField("name")?.SetValue(manifest, name);
        manifestType.GetField("affectsGameplay")?.SetValue(manifest, true);
        modType.GetField("path")!.SetValue(mod, $"probe://{id}");
        modType.GetField("manifest")!.SetValue(mod, manifest);
        FieldInfo state = modType.GetField("state")!;
        state.SetValue(mod, Enum.Parse(state.FieldType, "Loaded"));
        if (modType.GetField("assemblies")?.GetValue(mod) is IList assemblies)
            assemblies.Add(assembly);
        else
            modType.GetField("assembly")!.SetValue(mod, assembly);
        return mod;
    }

    private static void InitializeModelDb(Assembly implementationAssembly)
    {
        Type[] implementationTypes = implementationAssembly.GetTypes();
        Type[] modTypes = OS.GetCmdlineUserArgs().Length > 1 && !OS.GetCmdlineUserArgs().Contains("--neow-only")
            ? [.. implementationTypes, typeof(ConfigNetworkProbeMessage)] : implementationTypes;
        Type[] modelTypes = [
            .. AbstractModelSubtypes.All,
            .. implementationTypes.Where(type => !type.IsAbstract && typeof(AbstractModel).IsAssignableFrom(type))
        ];
        modelTypes = modelTypes.Distinct().ToArray();
        typeof(ReflectionHelper).GetField("_modTypes", BindingFlags.NonPublic | BindingFlags.Static)!
            .SetValue(null, modTypes);
        SetModManagerStateInitialized();
        Type? assemblyInfo = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Modding.AssemblyInfo");
        assemblyInfo?.GetMethod("Init", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
        typeof(ModelDb).GetMethod("ResetForTest", BindingFlags.Public | BindingFlags.Static)?
            .Invoke(null, null);
        MethodInfo init = typeof(ModelDb).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(method => method.Name == "Init");
        init.Invoke(null, init.GetParameters().Length == 0 ? null : [modelTypes]);
        Type serializationCache = typeof(ModelDb).Assembly.GetType(
            "MegaCrit.Sts2.Core.Multiplayer.Serialization.ModelIdSerializationCache",
            throwOnError: true)!;
        serializationCache.GetMethod("Init", BindingFlags.Public | BindingFlags.Static)!
            .Invoke(null, null);
        typeof(ModelDb).GetMethod("InitIds", BindingFlags.Public | BindingFlags.Static)!
            .Invoke(null, null);
    }

    private static void SetModManagerStateInitialized()
    {
        PropertyInfo? state = typeof(ModManager).GetProperty("State", BindingFlags.Public | BindingFlags.Static);
        if (state != null)
        {
            state.SetValue(null, Enum.Parse(state.PropertyType, "Initialized"));
        }
    }

    private static void EnsureRuntimeDependency(string assemblyName)
    {
        if (AppDomain.CurrentDomain.GetAssemblies().Any(
                assembly => string.Equals(assembly.GetName().Name, assemblyName, StringComparison.Ordinal)))
        {
            return;
        }

        string? path = FindRuntimeDependencyPath(assemblyName);
        if (path != null)
            AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
    }

    private static Assembly? ResolveRuntimeDependency(AssemblyLoadContext context, AssemblyName assemblyName)
    {
        if (string.IsNullOrWhiteSpace(assemblyName.Name))
            return null;
        string? path = FindRuntimeDependencyPath(assemblyName.Name);
        return path == null ? null : context.LoadFromAssemblyPath(path);
    }

    private static string? FindRuntimeDependencyPath(string assemblyName)
    {
        string projectRoot = ProjectSettings.GlobalizePath("res://");
        string? assemblyDirectory = Path.GetDirectoryName(typeof(ThingsConfigProbeNode).Assembly.Location);
        string[] candidates =
        [
            Path.Combine(projectRoot, ".godot", "mono", "temp", "bin", "Debug", $"{assemblyName}.dll"),
            Path.Combine(projectRoot, ".godot", "mono", "temp", "bin", "Release", $"{assemblyName}.dll"),
            Path.Combine(assemblyDirectory ?? string.Empty, $"{assemblyName}.dll"),
        ];
        return candidates.FirstOrDefault(File.Exists);
    }

    private sealed partial class ProbeBlackoutVeilStub : NInkBlackoutCardVeil
    {
        public override void _EnterTree() { }
        public override void _Ready() { }
        public override void _ExitTree() { }
    }

    private async System.Threading.Tasks.Task VerifyMinigameCleanupAndCardForegroundHostRegressionsAsync()
    {
        // ---- Bug C.1: ThingsEventMinigameSync cleanup flag gates IsRunActive ----
        PropertyInfo isRunActiveProp = typeof(ThingsEventMinigameSync).GetProperty(
            "IsRunActive",
            BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Missing ThingsEventMinigameSync.IsRunActive");
        MethodInfo beginCleanUpMethod = typeof(ThingsEventMinigameSync).GetMethod(
            "BeginRunCleanUp",
            BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Missing ThingsEventMinigameSync.BeginRunCleanUp");
        MethodInfo endCleanUpMethod = typeof(ThingsEventMinigameSync).GetMethod(
            "EndRunCleanUp",
            BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Missing ThingsEventMinigameSync.EndRunCleanUp");

        bool GetIsRunActive() => (bool)isRunActiveProp.GetValue(null)!;

        Player cleanupPlayer = Player.CreateForNewRun<Ironclad>(UnlockState.all, 9901UL);
        RunState cleanupRun = ProbeRuntimeApi.CreateForNewRun(
            [cleanupPlayer],
            ActModel.GetDefaultList().Select(act => act.ToMutable()).ToList(),
            [],
            GameMode.Standard,
            0,
            "things-bugc-cleanup-flag");
        try
        {
            SetRunManagerStateForTest(cleanupRun);
            Assert(GetIsRunActive(), "IsRunActive must be true while run is active and cleanup flag is clear.");
            beginCleanUpMethod.Invoke(null, null);
            Assert(!GetIsRunActive(),
                "IsRunActive must immediately become false once ThingsEventMinigameSyncRunCleanUpPatch sets _isRunCleaningUp.");
            endCleanUpMethod.Invoke(null, null);
            Assert(GetIsRunActive(), "IsRunActive must recover once _isRunCleaningUp is cleared.");
        }
        finally
        {
            endCleanUpMethod.Invoke(null, null);
            SetRunManagerStateForTest(null);
        }
        Assert(!GetIsRunActive(), "IsRunActive must be false when no run is active.");

        // ---- Bug C.2: Async TCS continuations on BilgeSweepMinigame & all siblings ----
        static async System.Threading.Tasks.Task AssertCancelsAsynchronouslyAsync(
            System.Threading.Tasks.Task task,
            Action triggerCancel,
            string label)
        {
            bool insideTrigger = false;
            bool ranSynchronously = false;
            System.Threading.Tasks.Task cont = task.ContinueWith(_ =>
            {
                if (insideTrigger)
                    ranSynchronously = true;
            }, System.Threading.Tasks.TaskContinuationOptions.ExecuteSynchronously);

            insideTrigger = true;
            try
            {
                triggerCancel();
            }
            finally
            {
                insideTrigger = false;
            }

            await cont;
            Assert(!ranSynchronously, $"{label} ran continuation synchronously on caller stack.");
            Assert(task.IsCanceled, $"{label} did not transition to Canceled when run is inactive.");
        }

        Player minigamePlayer = Player.CreateForNewRun<Ironclad>(UnlockState.all, 9902UL);
        var bilgeGame = new BilgeSweepMinigame(minigamePlayer, new Rng(101u, "probe_bilge"), BilgeSweepMinigame.FreeProbes);
        await AssertCancelsAsynchronouslyAsync(bilgeGame.CompletionTask, bilgeGame.ForceEnd, "BilgeSweepMinigame");

        var clamGame = new ClamClawMinigame(minigamePlayer, new Rng(102u, "probe_clam"), ClamClawMinigame.Tier1Grabs);
        await AssertCancelsAsynchronouslyAsync(clamGame.CompletionTask, clamGame.ForceEnd, "ClamClawMinigame");

        var plinkoGame = new ForestPlinkoMinigame(minigamePlayer, new Rng(103u, "probe_plinko"), ForestPlinkoMinigame.Tier1Drops);
        await AssertCancelsAsynchronouslyAsync(plinkoGame.CompletionTask, plinkoGame.ForceEnd, "ForestPlinkoMinigame");

        CardModel loomCard = minigamePlayer.Deck.Cards[0];
        var loomGame = new RuneLoomMinigame(minigamePlayer, loomCard, 0, new Rng(104u, "probe_loom"));
        await AssertCancelsAsynchronouslyAsync(loomGame.CompletionTask, loomGame.ForceEnd, "RuneLoomMinigame");

        var cauldronGame = new BronzeCauldronMinigame([minigamePlayer], minigamePlayer.NetId, isHostAuthority: true, sharedSeed: 105u);
        System.Threading.Tasks.Task cauldronOutcomeTask = cauldronGame.WaitForPlayerOutcomeAsync(minigamePlayer.NetId);
        await AssertCancelsAsynchronouslyAsync(cauldronGame.UiDismissedTask, cauldronGame.ForceEnd, "BronzeCauldronMinigame.UiDismissedTask");
        Assert(cauldronOutcomeTask.IsCanceled, "BronzeCauldronMinigame outcome waiter must cancel when run is inactive.");

        // ---- Bug C.3: Esc / MegaInput.pauseAndBack propagation check ----
        Type themeType = typeof(NBilgeSweepScreen).Assembly.GetType(
            "STS2_Things.Events.Minigames.ThingsMinigameUiTheme",
            throwOnError: true)!;
        MethodInfo isCancelMethod = themeType.GetMethod("IsCancelPressed", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Missing ThingsMinigameUiTheme.IsCancelPressed");
        MethodInfo isPauseOrEscMethod = themeType.GetMethod("IsPauseOrEscapeEvent", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Missing ThingsMinigameUiTheme.IsPauseOrEscapeEvent");

        var escKey = new InputEventKey { Pressed = true, Keycode = Key.Escape };
        Assert(isPauseOrEscMethod.Invoke(null, [escKey]) is true,
            "Key.Escape must be recognized by IsPauseOrEscapeEvent.");
        Assert(isCancelMethod.Invoke(null, [escKey]) is false,
            "Key.Escape must not be treated as minigame cancel so NPauseMenu can open.");

        var joyB = new InputEventJoypadButton { Pressed = true, ButtonIndex = JoyButton.B };
        Assert(isPauseOrEscMethod.Invoke(null, [joyB]) is false,
            "Controller JoyButton.B must not be treated as pause/escape.");
        Assert(isCancelMethod.Invoke(null, [joyB]) is true,
            "Controller JoyButton.B must remain recognized by IsCancelPressed.");

        if (InputMap.HasAction(MegaInput.pauseAndBack))
        {
            var pauseAction = new InputEventAction { Action = MegaInput.pauseAndBack, Pressed = true };
            Assert(isPauseOrEscMethod.Invoke(null, [pauseAction]) is true,
                "MegaInput.pauseAndBack must be recognized by IsPauseOrEscapeEvent.");
            Assert(isCancelMethod.Invoke(null, [pauseAction]) is false,
                "MegaInput.pauseAndBack must not be treated as minigame cancel.");
        }

        // ---- Bug D: Pooled NCard / Body tree-entry foreground host zero-error & ordering check ----
        MethodInfo tryEnsureHostMethod = typeof(NCollagedCardOverlay).GetMethod(
            "TryEnsureCardForegroundHost",
            BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Missing NCollagedCardOverlay.TryEnsureCardForegroundHost");
        PropertyInfo cardBodyProp = typeof(NCard).GetProperty(nameof(NCard.Body), BindingFlags.Public | BindingFlags.Instance)
            ?? throw new InvalidOperationException("Missing NCard.Body property");

        FieldInfo collagedBoundCardField = typeof(NCollagedCardOverlay).GetField("_boundCard", BindingFlags.Instance | BindingFlags.NonPublic)!;
        FieldInfo collagedFgHostField = typeof(NCollagedCardOverlay).GetField("_foregroundHost", BindingFlags.Instance | BindingFlags.NonPublic)!;
        FieldInfo collagedQueuedField = typeof(NCollagedCardOverlay).GetField("_foregroundMountQueued", BindingFlags.Instance | BindingFlags.NonPublic)!;

        FieldInfo deconBoundCardField = typeof(NDeconstructedCardOverlay).GetField("_boundCard", BindingFlags.Instance | BindingFlags.NonPublic)!;
        FieldInfo deconFgHostField = typeof(NDeconstructedCardOverlay).GetField("_foregroundHost", BindingFlags.Instance | BindingFlags.NonPublic)!;
        FieldInfo deconQueuedField = typeof(NDeconstructedCardOverlay).GetField("_foregroundMountQueued", BindingFlags.Instance | BindingFlags.NonPublic)!;

        FieldInfo asciiBoundCardField = typeof(NAsciiCardOverlay).GetField("_boundCard", BindingFlags.Instance | BindingFlags.NonPublic)!;
        FieldInfo asciiFgHostField = typeof(NAsciiCardOverlay).GetField("_foregroundHost", BindingFlags.Instance | BindingFlags.NonPublic)!;
        FieldInfo asciiQueuedField = typeof(NAsciiCardOverlay).GetField("_foregroundMountQueued", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var fakeCard = new NCard();
        var body = new Control { Name = "CardContainer", Size = new Vector2(300f, 422f) };
        cardBodyProp.SetValue(fakeCard, body);
        var overlayContainer = new Control { Name = "OverlayContainer" };
        body.AddChild(overlayContainer);
        var veil = new ProbeBlackoutVeilStub { Name = "AbyssalInkBlackoutVeil" };
        body.AddChild(veil);

        try
        {
            // Warm up body so body.IsNodeReady() == true (exact pooled NCard invariant).
            AddChild(body);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Assert(body.IsInsideTree() && body.IsNodeReady(), "Pooled CardContainer warm-up failed.");

            // Direct TryEnsureCardForegroundHost deferral + ordering check.
            var directOverlay = new Control { Name = "DirectProbeOverlay" };
            var directEffect = new Control { Name = "DirectProbeEffect", Size = new Vector2(300f, 422f) };
            var directChild = new Control { Name = "DirectProbeChild" };
            directEffect.AddChild(directChild);
            directOverlay.AddChild(directEffect);
            overlayContainer.AddChild(directOverlay);

            object?[] deferredArgs =
            [
                directOverlay,
                directEffect,
                null,
                "ThingsDirectProbeFgHost",
                fakeCard,
                false,
                new Control?[] { directChild },
            ];
            bool deferredOk = (bool)tryEnsureHostMethod.Invoke(null, deferredArgs)!;
            Assert(!deferredOk, "TryEnsureCardForegroundHost(allowImmediateBodyMutation: false) must defer on in-tree ready body.");
            Assert(deferredArgs[2] == null && body.GetNodeOrNull("ThingsDirectProbeFgHost") == null,
                "Deferred TryEnsureCardForegroundHost must not allocate or attach a foreground host.");
            Assert(ReferenceEquals(directChild.GetParent(), directEffect),
                "Deferred TryEnsureCardForegroundHost must not reparent overlay children.");

            object?[] immediateArgs =
            [
                directOverlay,
                directEffect,
                null,
                "ThingsDirectProbeFgHost",
                fakeCard,
                true,
                new Control?[] { directChild },
            ];
            bool immediateOk = (bool)tryEnsureHostMethod.Invoke(null, immediateArgs)!;
            Control? directHost = immediateArgs[2] as Control;
            Assert(immediateOk && directHost != null && ReferenceEquals(directHost.GetParent(), body),
                "Immediate TryEnsureCardForegroundHost must mount host directly under CardContainer.");
            Assert(directHost!.ZIndex == 0 && directHost.ZAsRelative,
                "Foreground host must preserve ZIndex = 0 and ZAsRelative = true.");
            Assert(directHost.GetIndex() < veil.GetIndex(),
                "Foreground host must mount strictly before NInkBlackoutCardVeil.");
            Assert(ReferenceEquals(directChild.GetParent(), directHost),
                "Foreground child must reparent into foreground host on immediate mount.");

            // Move host past veil, verify allowImmediateBodyMutation: false defers MoveChild cleanly.
            body.MoveChild(directHost, body.GetChildCount() - 1);
            Assert(directHost.GetIndex() > veil.GetIndex(), "Setup failed to place directHost after veil.");
            object?[] reorderDeferredArgs =
            [
                directOverlay,
                directEffect,
                directHost,
                "ThingsDirectProbeFgHost",
                fakeCard,
                false,
                new Control?[] { directChild },
            ];
            Assert(!(bool)tryEnsureHostMethod.Invoke(null, reorderDeferredArgs)!,
                "Reorder check must defer when allowImmediateBodyMutation is false.");
            Assert(directHost.GetIndex() > veil.GetIndex(),
                "Deferred reorder check must not invoke MoveChild synchronously.");

            object?[] reorderImmediateArgs =
            [
                directOverlay,
                directEffect,
                directHost,
                "ThingsDirectProbeFgHost",
                fakeCard,
                true,
                new Control?[] { directChild },
            ];
            Assert((bool)tryEnsureHostMethod.Invoke(null, reorderImmediateArgs)!,
                "Immediate reorder check must succeed.");
            Assert(directHost.GetIndex() < veil.GetIndex(),
                "Immediate reorder must restore sibling index strictly before NInkBlackoutCardVeil.");

            overlayContainer.RemoveChild(directOverlay);
            directOverlay.Free();
            body.RemoveChild(directHost);
            directHost.Free();

            // Pooled NCard/Body tree re-entry simulation across all 3 overlays.
            RemoveChild(body);
            Assert(body.IsNodeReady() && !body.IsInsideTree(),
                "Detached pooled CardContainer must retain IsNodeReady() == true.");

            var collaged = new NCollagedCardOverlay { Name = "ProbeCollagedOverlay" };
            var collagedEffect = new Control { Name = "CollagedEffect", Size = new Vector2(300f, 422f) };
            var cornerScrap = new Control { Name = "CornerScrap" };
            var costPatchRoot = new Control { Name = "CostPatchRoot" };
            collagedEffect.AddChild(cornerScrap);
            collagedEffect.AddChild(costPatchRoot);
            collaged.AddChild(collagedEffect);
            collagedBoundCardField.SetValue(collaged, fakeCard);
            overlayContainer.AddChild(collaged);

            var deconstructed = new NDeconstructedCardOverlay { Name = "ProbeDeconstructedOverlay" };
            var deconEffect = new Control { Name = "DeconstructedEffect", Size = new Vector2(300f, 422f) };
            var cornerShard = new Control { Name = "CornerShard" };
            var costBadgeRoot = new Control { Name = "CostBadgeRoot" };
            deconEffect.AddChild(cornerShard);
            deconEffect.AddChild(costBadgeRoot);
            deconstructed.AddChild(deconEffect);
            deconBoundCardField.SetValue(deconstructed, fakeCard);
            overlayContainer.AddChild(deconstructed);

            var ascii = new NAsciiCardOverlay { Name = "ProbeAsciiOverlay" };
            asciiBoundCardField.SetValue(ascii, fakeCard);
            overlayContainer.AddChild(ascii);

            // Re-enter pooled body into live SceneTree (body.IsNodeReady() == true while body->data.blocked > 0).
            AddChild(body);
            Assert(collagedFgHostField.GetValue(collaged) == null && collagedQueuedField.GetValue(collaged) is true,
                "NCollagedCardOverlay must defer foreground host mount during pooled tree entry.");
            Assert(deconFgHostField.GetValue(deconstructed) == null && deconQueuedField.GetValue(deconstructed) is true,
                "NDeconstructedCardOverlay must defer foreground host mount during pooled tree entry.");
            Assert(asciiFgHostField.GetValue(ascii) == null && asciiQueuedField.GetValue(ascii) is true,
                "NAsciiCardOverlay must defer foreground host mount during pooled tree entry.");

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            static void AssertMountedBeforeVeil(Control bodyNode, Control veilNode, Control? host, bool queued, string label)
            {
                Assert(host != null && GodotObject.IsInstanceValid(host) && ReferenceEquals(host.GetParent(), bodyNode),
                    $"{label} did not mount foreground host under CardContainer after deferred flush.");
                Assert(!queued, $"{label} did not clear _foregroundMountQueued after deferred flush.");
                Assert(host!.ZIndex == 0 && host.ZAsRelative,
                    $"{label} foreground host must keep ZIndex = 0 and ZAsRelative = true.");
                Assert(host.GetIndex() < veilNode.GetIndex(),
                    $"{label} foreground host index {host.GetIndex()} must precede NInkBlackoutCardVeil index {veilNode.GetIndex()}.");
            }

            AssertMountedBeforeVeil(body, veil, collagedFgHostField.GetValue(collaged) as Control, (bool)collagedQueuedField.GetValue(collaged)!, "NCollagedCardOverlay");
            AssertMountedBeforeVeil(body, veil, deconFgHostField.GetValue(deconstructed) as Control, (bool)deconQueuedField.GetValue(deconstructed)!, "NDeconstructedCardOverlay");
            AssertMountedBeforeVeil(body, veil, asciiFgHostField.GetValue(ascii) as Control, (bool)asciiQueuedField.GetValue(ascii)!, "NAsciiCardOverlay");

            // Second recycle cycle: exercises _EnterTree() on already-readied overlays inside already-readied pooled body.
            RemoveChild(body);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            collagedBoundCardField.SetValue(collaged, fakeCard);
            deconBoundCardField.SetValue(deconstructed, fakeCard);
            asciiBoundCardField.SetValue(ascii, fakeCard);

            AddChild(body);
            Assert(collagedFgHostField.GetValue(collaged) == null && collagedQueuedField.GetValue(collaged) is true,
                "Recycled NCollagedCardOverlay must defer foreground host remount on _EnterTree.");
            Assert(deconFgHostField.GetValue(deconstructed) == null && deconQueuedField.GetValue(deconstructed) is true,
                "Recycled NDeconstructedCardOverlay must defer foreground host remount on _EnterTree.");
            Assert(asciiFgHostField.GetValue(ascii) == null && asciiQueuedField.GetValue(ascii) is true,
                "Recycled NAsciiCardOverlay must defer foreground host remount on _EnterTree.");

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            AssertMountedBeforeVeil(body, veil, collagedFgHostField.GetValue(collaged) as Control, (bool)collagedQueuedField.GetValue(collaged)!, "NCollagedCardOverlay (recycled)");
            AssertMountedBeforeVeil(body, veil, deconFgHostField.GetValue(deconstructed) as Control, (bool)deconQueuedField.GetValue(deconstructed)!, "NDeconstructedCardOverlay (recycled)");
            AssertMountedBeforeVeil(body, veil, asciiFgHostField.GetValue(ascii) as Control, (bool)asciiQueuedField.GetValue(ascii)!, "NAsciiCardOverlay (recycled)");
        }
        finally
        {
            if (GodotObject.IsInstanceValid(body))
            {
                body.GetParent()?.RemoveChild(body);
                body.Free();
            }
            if (GodotObject.IsInstanceValid(fakeCard))
                fakeCard.Free();
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("Things config probe: " + message);
    }
}
