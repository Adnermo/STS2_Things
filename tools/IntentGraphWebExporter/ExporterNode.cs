using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Debug;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;

public partial class ExporterNode : Node
{
    private static readonly List<string> CapturedIgWarns = new();
    private static readonly List<string> CapturedIgErrors = new();
    private static AtlasResourceLoader? _atlasLoader;
    private static string _modsBuildResBin = "";

    private static readonly Dictionary<int, string> IntentBasePaths = new()
    {
        [0] = "res://images/packed/intents/attack/intent_attack_1.png",
        [1] = "res://images/packed/intents/intent_buff.png",
        [2] = "res://images/packed/intents/debuff/intent_megadebuff_01.png",
        [3] = "res://images/packed/intents/debuff/intent_megadebuff_01.png",
        [4] = "res://images/packed/intents/intent_defend.png",
        [5] = "res://images/packed/intents/intent_escape.png",
        [6] = "res://images/packed/intents/intent_heal.png",
        [7] = "res://images/packed/intents/intent_hidden.png",
        [8] = "res://images/packed/intents/intent_summon.png",
        [9] = "res://images/packed/intents/intent_sleep.png",
        [10] = "res://images/packed/intents/intent_stun.png",
        [11] = "res://images/packed/intents/intent_status_card.png",
        [12] = "res://images/packed/intents/intent_card_debuff.png",
        [13] = "res://images/packed/intents/intent_death_blow.png",
        [14] = "res://images/packed/intents/intent_unknown.png",
    };

    private static readonly string[] UiAssetPaths =
    [
        "res://intentgraph2/images/blank.png",
        "res://intentgraph2/images/ui/arrow.png",
        "res://intentgraph2/images/ui/groupborder.png",
        "res://images/packed/intents/attack/intent_attack_1.png",
        "res://images/packed/intents/attack/intent_attack_2.png",
        "res://images/packed/intents/attack/intent_attack_3.png",
        "res://images/packed/intents/attack/intent_attack_4.png",
        "res://images/packed/intents/attack/intent_attack_5.png",
    ];

    public override async void _Ready()
    {
        try
        {
            AssemblyLoadContext.Default.Resolving += ResolveDependency;
            string[] args = OS.GetCmdlineUserArgs();
            Require(args.Length >= 5, "Args: <thingsDir> <ig2Dir> <gamePck> <outAssetsDir> <outRawJsonPath> [repoSourceDir]");
            string thingsDir = Path.GetFullPath(args[0]);
            string ig2Dir = Path.GetFullPath(args[1]);
            string gamePck = Path.GetFullPath(args[2]);
            string outAssetsDir = Path.GetFullPath(args[3]);
            string outRawJsonPath = Path.GetFullPath(args[4]);
            string? repoSourceDir = args.Length >= 6 && !string.IsNullOrWhiteSpace(args[5]) ? Path.GetFullPath(args[5]) : null;

            Directory.CreateDirectory(outAssetsDir);
            Directory.CreateDirectory(Path.Combine(outAssetsDir, "icons"));
            Directory.CreateDirectory(Path.Combine(outAssetsDir, "ui"));
            Directory.CreateDirectory(Path.GetDirectoryName(outRawJsonPath)!);

            _modsBuildResBin = Path.Combine(ProjectSettings.GlobalizePath("res://"), ".godot", "mono", "temp", "bin", "Debug");

            Require(ProjectSettings.LoadResourcePack(gamePck), $"Native PCK failed to mount: {gamePck}");

            string gameVersion = "v0.115.0";
            string releaseInfoPath = Path.Combine(Path.GetDirectoryName(gamePck)!, "release_info.json");
            if (File.Exists(releaseInfoPath))
            {
                var releaseInfo = JsonSerializer.Deserialize<ReleaseInfo>(
                    File.ReadAllText(releaseInfoPath),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (!string.IsNullOrWhiteSpace(releaseInfo?.Version))
                    gameVersion = releaseInfo.Version;
                var rim = ReleaseInfoManager.Instance;
                typeof(ReleaseInfoManager).GetField("<ReleaseInfo>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.SetValue(rim, releaseInfo);
                if (releaseInfo?.Version != null && SemanticVersion.TryFromString(releaseInfo.Version, out var parsedRimVer))
                {
                    typeof(ReleaseInfoManager).GetField("<SemVer>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                        ?.SetValue(rim, parsedRimVer);
                }
                GD.Print($"RELEASE_INFO version={gameVersion}");
            }

            TestMode.TurnOnInternal();
            SaveManager.Instance.InitSettingsDataForTest();
            SaveManager.Instance.InitPrefsDataForTest();
            SaveManager.Instance.SettingsSave.Language = "zhs";
            ModManager.ResetForTests();
            TestMode.IsOn = false;

            Require(SemanticVersion.TryFromString(gameVersion, out var semver), $"Invalid game semver: {gameVersion}");
            await ModManager.Initialize(new MultiModFileIo([thingsDir, ig2Dir]),
                new ModSettings { PlayerAgreedToModLoading = true }, semver);

            var loadedMods = ModManager.GetLoadedMods().ToArray();
            string modVersion = "unknown";
            string ig2Version = "unknown";
            foreach (var m in loadedMods)
            {
                string errs = m.errors is { Count: > 0 } ? string.Join("; ", m.errors) : "none";
                GD.Print($"LOADED_MOD id={m.manifest?.id} version={m.manifest?.version} errors={errs}");
                Require(m.errors == null || m.errors.Count == 0, $"Mod {m.manifest?.id} load error: {errs}");
                if (m.manifest?.id == "STS2_Things") modVersion = m.manifest.version ?? modVersion;
                if (m.manifest?.id == "intentgraph2") ig2Version = m.manifest.version ?? ig2Version;
            }
            Require(loadedMods.Any(m => m.manifest?.id == "STS2_Things") &&
                    loadedMods.Any(m => m.manifest?.id == "intentgraph2"),
                "Expected both STS2_Things and intentgraph2 to load.");

            Type[] modTypes = ReflectionHelper.ModTypes;
            typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Modding.AssemblyInfo")?.GetMethod("Init")?.Invoke(null, null);
            MethodInfo initDb = typeof(ModelDb).GetMethods().Single(m => m.Name == "Init");
            Type[] allModels = AbstractModelSubtypes.All.Concat(modTypes.Where(t => !t.IsAbstract &&
                typeof(AbstractModel).IsAssignableFrom(t))).Distinct().ToArray();
            initDb.Invoke(null, initDb.GetParameters().Length == 0 ? null : [allModels]);
            typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Multiplayer.Serialization.ModelIdSerializationCache", true)!
                .GetMethod("Init")!.Invoke(null, null);
            typeof(ModelDb).GetMethod("InitIds")!.Invoke(null, null);
            foreach (string n in new[] { "MegaCrit.Sts2.Core.Multiplayer.Serialization.MessageTypes", "MegaCrit.Sts2.Core.GameActions.Multiplayer.ActionTypes" })
                typeof(ModelDb).Assembly.GetType(n)?.GetMethod("Initialize")?.Invoke(null, null);
            ModelDb.Preload();
            typeof(OneTimeInitialization).GetMethod("PrewarmJit", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);

            Assembly ig2Core = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name is "intentgraph2core" or "intentgraph2core-lt-0.113.0")
                ?? throw new InvalidOperationException("intentgraph2core assembly not found.");
            GD.Print($"IG2_CORE loc={Path.GetFileName(ig2Core.Location)}");

            Type igLoggerType = ig2Core.GetType("IntentGraph2.Utils.IgLogger", true)!;
            var probeHarmony = new Harmony("STS2_Things.IntentGraphWebExporter.Logger");
            probeHarmony.Patch(AccessTools.Method(igLoggerType, "Warn", [typeof(string)]),
                prefix: new HarmonyMethod(typeof(ExporterNode).GetMethod(nameof(OnIgWarn), BindingFlags.NonPublic | BindingFlags.Static)));
            probeHarmony.Patch(AccessTools.Method(igLoggerType, "Error", [typeof(string)]),
                prefix: new HarmonyMethod(typeof(ExporterNode).GetMethod(nameof(OnIgError), BindingFlags.NonPublic | BindingFlags.Static)));

            LocManager.Initialize();
            LocManager.Instance.SetLanguage("zhs");

            if (_atlasLoader is null)
            {
                _atlasLoader = new AtlasResourceLoader();
                ResourceLoader.AddResourceFormatLoader(_atlasLoader, atFront: true);
            }
            AtlasManager.LoadAllAtlases();

            if (NGame.Instance is null)
            {
                var game = new NGame();
                var input = new NInputManager();
                var ctrl = new NControllerManager();
                var hotkey = new NHotkeyManager();
                typeof(NInputManager).GetProperty(nameof(NInputManager.ControllerManager))!.SetValue(input, ctrl);
                typeof(NGame).GetProperty(nameof(NGame.InputManager))!.SetValue(game, input);
                typeof(NGame).GetProperty(nameof(NGame.HotkeyManager))!.SetValue(game, hotkey);
                typeof(NGame).GetProperty(nameof(NGame.Instance))!.SetValue(null, game);
            }

            Type igModType = ig2Core.GetType("IntentGraph2.IntentGraphMod", true)!;
            object config = igModType.GetProperty("Config")!.GetValue(null)!;
            config.GetType().GetProperty("ShowMoveDetail")!.SetValue(config, true);
            config.GetType().GetProperty("ShowMonsterMoveNames")!.SetValue(config, true);
            config.GetType().GetProperty("UseAnimatedIntentIcon")!.SetValue(config, false);

            var defsDict = (IDictionary)igModType.GetField("IntentDefinitions")!.GetValue(null)!;
            var stringsDict = (IDictionary<string, string>)igModType.GetField("IntentGraphStrings")!.GetValue(null)!;
            MethodInfo loadStringsMethod = igModType.GetMethod("LoadIntentStrings", BindingFlags.Public | BindingFlags.Static)!;
            MethodInfo? loadDefsFromFile = igModType.GetMethod("LoadIntentDefinitionsFromFile", BindingFlags.Public | BindingFlags.Static);
            MethodInfo? loadStringsFromFile = igModType.GetMethod("LoadIntentStringsFromFile", BindingFlags.Public | BindingFlags.Static);

            // Live overlay from repo STS2_Things/intentgraph.json so edits reflect immediately without PCK export
            if (!string.IsNullOrEmpty(repoSourceDir) && loadDefsFromFile != null)
            {
                string liveIgJson = Path.Combine(repoSourceDir, "intentgraph.json");
                if (File.Exists(liveIgJson) && loadDefsFromFile.Invoke(null, [liveIgJson]) is IDictionary liveDefs)
                {
                    foreach (DictionaryEntry de in liveDefs)
                        defsDict[de.Key] = de.Value;
                    GD.Print($"LIVE_OVERLAY defs={liveDefs.Count} from {liveIgJson}");
                }
            }

            Type igGenType = ig2Core.GetType("IntentGraph2.Utils.GraphGenerator.IntentGraphGenerator", true)!;
            MethodInfo genForBestiary = igGenType.GetMethod("GenerateGraphForBestiary", BindingFlags.Public | BindingFlags.Static)!;
            MethodInfo genDirect = igGenType.GetMethod("GenerateGraph", BindingFlags.Public | BindingFlags.Static)!;

            Type ascPatchType = ig2Core.GetType("IntentGraph2.Patches.HasAscensionLevelPatches", true)!;
            FieldInfo? overAscField = AccessTools.Field(ascPatchType, "OverwriteAsensionLevel");
            Type? dreadPatchType = ig2Core.GetType("IntentGraph2.Patches.IsDreadPatches", false);
            FieldInfo? overDreadField = dreadPatchType != null ? AccessTools.Field(dreadPatchType, "OverwriteIsDread") : null;

            Font? auditFont = ResourceLoader.Load<Font>("res://themes/kreon_bold_glyph_space_one.tres");

            Assembly thingsAsm = modTypes.First(t => t.Namespace == "STS2_Things.Monsters").Assembly;

            var modMonsters = modTypes
                .Where(t => !t.IsAbstract && typeof(MonsterModel).IsAssignableFrom(t) && t.Namespace == "STS2_Things.Monsters")
                .Select(t => ModelDb.GetByIdOrNull<MonsterModel>(ModelDb.GetId(t)))
                .Where(m => m != null)
                .Select(m => m!)
                .OrderBy(m => m.GetType().Name, StringComparer.Ordinal)
                .ToList();

            var modEncounters = modTypes
                .Where(t => !t.IsAbstract && typeof(EncounterModel).IsAssignableFrom(t) && t.Namespace == "STS2_Things.Encounters")
                .Select(t => ModelDb.GetByIdOrNull<EncounterModel>(ModelDb.GetId(t)))
                .Where(e => e != null)
                .Select(e => e!)
                .OrderBy(e => e.GetType().Name, StringComparer.Ordinal)
                .ToList();

            GD.Print($"DISCOVERED monsters={modMonsters.Count} encounters={modEncounters.Count}");

            // Build Encounter -> Act/Pool classification map
            var encounterPoolMap = BuildEncounterPoolMap(thingsAsm, modEncounters);

            // Build Power & Card reverse lookup by IconPath / PortraitPath
            var powerByIcon = new Dictionary<string, List<PowerModel>>(StringComparer.OrdinalIgnoreCase);
            foreach (PowerModel p in ModelDb.AllPowers)
            {
                string ip = SafeGet(() => p.IconPath, "");
                if (!string.IsNullOrEmpty(ip))
                {
                    if (!powerByIcon.TryGetValue(ip, out var list))
                        powerByIcon[ip] = list = new List<PowerModel>();
                    list.Add(p);
                }
            }
            var cardByPortrait = new Dictionary<string, List<CardModel>>(StringComparer.OrdinalIgnoreCase);
            foreach (CardModel c in ModelDb.AllCards)
            {
                string pp = SafeGet(() => c.PortraitPath, "");
                if (!string.IsNullOrEmpty(pp))
                {
                    if (!cardByPortrait.TryGetValue(pp, out var list))
                        cardByPortrait[pp] = list = new List<CardModel>();
                    list.Add(c);
                }
            }

            // Icon extraction tracking (with cached decompressed atlas sheets for AtlasTexture)
            var extractedIcons = new Dictionary<string, string>(StringComparer.Ordinal);
            var failedIcons = new HashSet<string>(StringComparer.Ordinal);
            var decompressedAtlasCache = new Dictionary<Texture2D, Image>();

            Image? ExtractTextureImage(Texture2D tex)
            {
                if (tex is AtlasTexture at && at.Atlas != null)
                {
                    if (!decompressedAtlasCache.TryGetValue(at.Atlas, out Image? atlasImg))
                    {
                        atlasImg = at.Atlas.GetImage();
                        if (atlasImg != null && atlasImg.IsCompressed())
                            atlasImg.Decompress();
                        if (atlasImg != null)
                            decompressedAtlasCache[at.Atlas] = atlasImg;
                    }
                    if (atlasImg == null || atlasImg.IsEmpty())
                        return null;
                    Rect2 r = at.Region;
                    int rx = Math.Clamp((int)Math.Round(r.Position.X), 0, Math.Max(0, atlasImg.GetWidth() - 1));
                    int ry = Math.Clamp((int)Math.Round(r.Position.Y), 0, Math.Max(0, atlasImg.GetHeight() - 1));
                    int rw = Math.Clamp((int)Math.Round(r.Size.X), 1, atlasImg.GetWidth() - rx);
                    int rh = Math.Clamp((int)Math.Round(r.Size.Y), 1, atlasImg.GetHeight() - ry);
                    return atlasImg.GetRegion(new Rect2I(rx, ry, rw, rh));
                }

                Image? direct = tex.GetImage();
                if (direct != null && direct.IsCompressed())
                    direct.Decompress();
                return direct;
            }

            string RegisterIcon(string resPath, bool isUi = false)
            {
                if (string.IsNullOrWhiteSpace(resPath))
                    return "";
                if (extractedIcons.TryGetValue(resPath, out string? rel))
                    return rel;
                if (failedIcons.Contains(resPath))
                    return "";

                try
                {
                    Texture2D? tex = ResourceLoader.Load<Texture2D>(resPath);
                    if (tex == null)
                    {
                        failedIcons.Add(resPath);
                        return "";
                    }
                    using Image? img = ExtractTextureImage(tex);
                    if (img == null || img.IsEmpty())
                    {
                        failedIcons.Add(resPath);
                        return "";
                    }

                    string subdir = isUi ? "ui" : "icons";
                    string fileName = SanitizeAssetName(resPath) + ".png";
                    string absPath = Path.Combine(outAssetsDir, subdir, fileName);
                    Error err = img.SavePng(absPath);
                    if (err != Error.Ok)
                    {
                        failedIcons.Add(resPath);
                        return "";
                    }
                    string relWebPath = $"assets/{subdir}/{fileName}";
                    extractedIcons[resPath] = relWebPath;
                    return relWebPath;
                }
                catch
                {
                    failedIcons.Add(resPath);
                    return "";
                }
            }

            // Pre-extract base intent icons & UI assets
            foreach (string p in UiAssetPaths) RegisterIcon(p, p.Contains("/ui/") || p.EndsWith("blank.png"));
            foreach (string p in IntentBasePaths.Values.Distinct()) RegisterIcon(p, false);

            // Track referenced Powers & Cards for tooltip catalog
            var referencedPowers = new Dictionary<string, PowerModel>(StringComparer.Ordinal);
            var referencedCards = new Dictionary<string, CardModel>(StringComparer.Ordinal);

            // Collect bilingual names & HP metadata per monster
            var monsterMeta = new Dictionary<string, Dictionary<string, object?>>(StringComparer.Ordinal);
            var encounterNames = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            var dummyEnc = ModelDb.AllEncounters.First();

            // Pre-populate encounter -> monsters map
            var monsterToEncounters = new Dictionary<string, List<EncounterModel>>(StringComparer.Ordinal);
            foreach (EncounterModel enc in modEncounters)
            {
                foreach (MonsterModel m in enc.AllPossibleMonsters)
                {
                    string cls = m.GetType().Name;
                    if (!monsterToEncounters.TryGetValue(cls, out var list))
                        monsterToEncounters[cls] = list = new List<EncounterModel>();
                    if (!list.Contains(enc))
                        list.Add(enc);
                }
            }

            // Pre-collect localized names in zhs & eng
            var monsterNames = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);
                foreach (MonsterModel m in modMonsters)
                {
                    string cls = m.GetType().Name;
                    if (!monsterNames.TryGetValue(cls, out var d))
                        monsterNames[cls] = d = new Dictionary<string, string>();
                    d[lang] = SafeGet(() => StripBbCode(m.Title.GetFormattedText()), cls);
                }
                foreach (EncounterModel e in modEncounters)
                {
                    string cls = e.GetType().Name;
                    if (!encounterNames.TryGetValue(cls, out var d))
                        encounterNames[cls] = d = new Dictionary<string, string>();
                    d[lang] = SafeGet(() => StripBbCode(e.Title.GetFormattedText()), cls);
                }
            }

            // Collect HP at A0 and A8
            var monsterHp = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
            foreach (MonsterModel m in modMonsters)
            {
                string cls = m.GetType().Name;
                overAscField?.SetValue(null, AscensionLevel.None);
                int min0 = SafeGet(() => m.MinInitialHp, 0);
                int max0 = SafeGet(() => m.MaxInitialHp, 0);
                overAscField?.SetValue(null, AscensionLevel.ToughEnemies);
                int min8 = SafeGet(() => m.MinInitialHp, min0);
                int max8 = SafeGet(() => m.MaxInitialHp, max0);
                overAscField?.SetValue(null, null);
                monsterHp[cls] = new Dictionary<string, int>
                {
                    ["minA0"] = min0,
                    ["maxA0"] = max0,
                    ["minA8"] = min8,
                    ["maxA8"] = max8,
                };
            }

            // Prepare per-monster variants
            var monsterVariantsData = new Dictionary<string, List<Dictionary<string, object?>>>(StringComparer.Ordinal);
            foreach (MonsterModel canonical in modMonsters)
            {
                string cls = canonical.GetType().Name;
                var specs = BuildVariantSpecs(cls, thingsAsm);
                var list = new List<Dictionary<string, object?>>();
                foreach (VariantSpec spec in specs)
                {
                    list.Add(new Dictionary<string, object?>
                    {
                        ["id"] = spec.Id,
                        ["label"] = new Dictionary<string, string> { ["zhs"] = spec.LabelZhs, ["eng"] = spec.LabelEng },
                        ["inBestiary"] = spec.InBestiary,
                        ["accent"] = spec.Accent,
                        ["isOverview"] = spec.IsOverview,
                        ["graphs"] = new Dictionary<string, Dictionary<string, object?>>
                        {
                            ["zhs"] = new Dictionary<string, object?>(),
                            ["eng"] = new Dictionary<string, object?>(),
                        },
                    });
                }
                monsterVariantsData[cls] = list;
            }

            // Export all graphs across zhs & eng and A0/A8/A9/Dread
            var modes = new (string key, AscensionLevel asc, bool dread)[]
            {
                ("a0", AscensionLevel.None, false),
                ("a8", AscensionLevel.ToughEnemies, false),
                ("a9", AscensionLevel.DeadlyEnemies, false),
                ("dread", AscensionLevel.DeadlyEnemies, true),
            };

            int exportedGraphCount = 0;
            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);
                loadStringsMethod.Invoke(null, [lang]);
                if (!string.IsNullOrEmpty(repoSourceDir) && loadStringsFromFile != null)
                {
                    string liveLocJson = Path.Combine(repoSourceDir, "localization", lang, "intentgraph.json");
                    if (File.Exists(liveLocJson) && loadStringsFromFile.Invoke(null, [liveLocJson]) is IDictionary<string, string> liveStrs)
                    {
                        foreach (var kv in liveStrs)
                            stringsDict[kv.Key] = kv.Value;
                    }
                }

                foreach (var mode in modes)
                {
                    overAscField?.SetValue(null, mode.asc);
                    overDreadField?.SetValue(null, mode.dread);
                    try
                    {
                        foreach (MonsterModel canonical in modMonsters)
                        {
                            string cls = canonical.GetType().Name;
                            string fullKey = canonical.GetType().FullName!;
                            var defsList = GetDefsList(defsDict, fullKey);
                            var specs = BuildVariantSpecs(cls, thingsAsm);
                            var variantEntries = monsterVariantsData[cls];

                            for (int vi = 0; vi < specs.Count; vi++)
                            {
                                VariantSpec spec = specs[vi];
                                object? graphObj = GenerateVariantGraph(
                                    canonical, spec, dummyEnc, genForBestiary, genDirect);

                                var serialized = SerializeGraph(
                                    graphObj,
                                    canonical,
                                    defsList,
                                    auditFont,
                                    RegisterIcon,
                                    powerByIcon,
                                    cardByPortrait,
                                    referencedPowers,
                                    referencedCards,
                                    allowEmpty: cls == "ThingsCombatPropMonster" && spec.Id == "inactive_prop");

                                var gMap = (Dictionary<string, Dictionary<string, object?>>)variantEntries[vi]["graphs"]!;
                                gMap[lang][mode.key] = serialized;
                                exportedGraphCount++;
                            }
                        }
                    }
                    finally
                    {
                        overAscField?.SetValue(null, null);
                        overDreadField?.SetValue(null, null);
                    }
                }
            }

            // Build bilingual Power & Card tooltip catalog
            var detailsCatalog = new Dictionary<string, Dictionary<string, object?>>(StringComparer.Ordinal);
            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);

                foreach (var kv in referencedPowers)
                {
                    PowerModel p = kv.Value;
                    if (!detailsCatalog.TryGetValue(kv.Key, out var entry))
                    {
                        string ip = SafeGet(() => p.IconPath, "");
                        if (!string.IsNullOrEmpty(ip)) RegisterIcon(ip, false);
                        entry = new Dictionary<string, object?>
                        {
                            ["kind"] = "Power",
                            ["id"] = kv.Key,
                            ["typeName"] = p.GetType().Name,
                            ["powerType"] = SafeGet(() => p.Type.ToString(), "None"),
                            ["iconRes"] = ip,
                            ["title"] = new Dictionary<string, string>(),
                            ["desc"] = new Dictionary<string, string>(),
                        };
                        detailsCatalog[kv.Key] = entry;
                    }
                    ((Dictionary<string, string>)entry["title"]!)[lang] =
                        SafeGet(() => StripBbCode(p.Title.GetFormattedText()), p.Id.Entry);
                    ((Dictionary<string, string>)entry["desc"]!)[lang] = GetPowerDescription(p);
                }

                foreach (var kv in referencedCards)
                {
                    CardModel c = kv.Value;
                    if (!detailsCatalog.TryGetValue(kv.Key, out var entry))
                    {
                        string pp = SafeGet(() => c.PortraitPath, "");
                        if (!string.IsNullOrEmpty(pp)) RegisterIcon(pp, false);
                        entry = new Dictionary<string, object?>
                        {
                            ["kind"] = "Card",
                            ["id"] = kv.Key,
                            ["typeName"] = c.GetType().Name,
                            ["cardType"] = SafeGet(() => c.Type.ToString(), "Status"),
                            ["rarity"] = SafeGet(() => c.Rarity.ToString(), "Status"),
                            ["cost"] = SafeGet(() => c.EnergyCost.Canonical, -1),
                            ["iconRes"] = pp,
                            ["title"] = new Dictionary<string, string>(),
                            ["desc"] = new Dictionary<string, string>(),
                        };
                        detailsCatalog[kv.Key] = entry;
                    }
                    ((Dictionary<string, string>)entry["title"]!)[lang] =
                        SafeGet(() => StripBbCode(c.Title), c.Id.Entry);
                    ((Dictionary<string, string>)entry["desc"]!)[lang] = GetCardDescription(c);
                }
            }

            // Assemble final monster list
            var monstersOut = new List<Dictionary<string, object?>>();
            foreach (MonsterModel canonical in modMonsters)
            {
                string cls = canonical.GetType().Name;
                var encs = monsterToEncounters.TryGetValue(cls, out var eList) ? eList : new List<EncounterModel>();
                var (actKey, actZhs, actEng, roomType, isBoss) = ClassifyMonster(cls, encs, encounterPoolMap);

                var encDtos = encs.Select(e =>
                {
                    string eCls = e.GetType().Name;
                    string pool = encounterPoolMap.TryGetValue(eCls, out var p) ? p.actKey : "event_special";
                    return new Dictionary<string, object?>
                    {
                        ["cls"] = eCls,
                        ["roomType"] = e.RoomType.ToString(),
                        ["name"] = encounterNames.TryGetValue(eCls, out var en) ? en : new Dictionary<string, string> { ["zhs"] = eCls, ["eng"] = eCls },
                        ["pool"] = pool,
                    };
                }).ToList();

                monstersOut.Add(new Dictionary<string, object?>
                {
                    ["cls"] = cls,
                    ["fullName"] = canonical.GetType().FullName,
                    ["id"] = canonical.Id.ToString(),
                    ["name"] = monsterNames[cls],
                    ["act"] = actKey,
                    ["actLabel"] = new Dictionary<string, string> { ["zhs"] = actZhs, ["eng"] = actEng },
                    ["roomType"] = roomType,
                    ["isBoss"] = isBoss,
                    ["hp"] = monsterHp[cls],
                    ["splitForms"] = cls == "ThingsImaginationBeast",
                    ["encounters"] = encDtos,
                    ["variants"] = monsterVariantsData[cls],
                });
            }

            var filteredWarns = CapturedIgWarns
                .Where(w => !w.Contains("BaseLib") && !w.Contains("RitsuLib") && !w.Contains("default config"))
                .ToList();

            var payload = new Dictionary<string, object?>
            {
                ["meta"] = new Dictionary<string, object?>
                {
                    ["modId"] = "STS2_Things",
                    ["modVersion"] = modVersion,
                    ["gameVersion"] = gameVersion,
                    ["ig2Version"] = ig2Version,
                    ["exportedAt"] = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"),
                    ["monsterCount"] = monstersOut.Count,
                    ["exportedGraphInstances"] = exportedGraphCount,
                    ["iconCount"] = extractedIcons.Count,
                    ["failedIcons"] = failedIcons.OrderBy(x => x).ToList(),
                    ["ig2Warns"] = filteredWarns,
                    ["ig2Errors"] = CapturedIgErrors,
                },
                ["icons"] = extractedIcons,
                ["details"] = detailsCatalog,
                ["monsters"] = monstersOut,
            };

            var jsonOpts = new JsonSerializerOptions
            {
                WriteIndented = false,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            };
            File.WriteAllText(outRawJsonPath, JsonSerializer.Serialize(payload, jsonOpts), new UTF8Encoding(false));

            GD.Print($"EXPORT_SUMMARY monsters={monstersOut.Count} graphs={exportedGraphCount} icons={extractedIcons.Count} failedIcons={failedIcons.Count} details={detailsCatalog.Count} igWarns={filteredWarns.Count} igErrors={CapturedIgErrors.Count}");
            foreach (string fi in failedIcons.Take(20)) GD.Print($"FAILED_ICON: {fi}");
            foreach (string w in filteredWarns.Take(10)) GD.Print($"IG_WARN: {w}");
            foreach (string e in CapturedIgErrors.Take(10)) GD.Print($"IG_ERR: {e}");
            GD.Print("IG2_WEB_EXPORT_PASS");
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }

    private sealed record VariantSpec(
        string Id,
        string LabelZhs,
        string LabelEng,
        bool InBestiary,
        string? SlotName = null,
        Action<MonsterModel, Creature>? Configure = null,
        string? ForceConditionContains = null,
        string? Accent = null,
        bool IsOverview = false);

    private static List<VariantSpec> BuildVariantSpecs(string cls, Assembly thingsAsm)
    {
        var list = new List<VariantSpec>();

        if (cls == "ThingsCombatPropMonster")
        {
            list.Add(new VariantSpec("parallel_turret", "并行武装车厢", "Parallel Armed Car", false, Configure: (m, _) =>
            {
                ConfigureParallelTrainProp(m, thingsAsm);
            }));
            list.Add(new VariantSpec("inactive_prop", "普通场景道具（隐藏）", "Standard Prop (Hidden)", true));
            return list;
        }

        if (cls == "ThingsImaginationBeast")
        {
            static Action<MonsterModel, Creature> PreviewPage(int pageIdx) => (m, _) =>
            {
                m.GetType()
                    .GetMethod("ConfigureIntentGraphPreviewState", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                    ?.Invoke(m, [pageIdx]);
            };

            // 10 dedicated per-form state machines (identical to in-game Bestiary pagination & live combat)
            list.Add(new VariantSpec("form0_starry_open", "01 · 开篇粉刷（星夜）", "01 · Opening (Starry)", true, Configure: PreviewPage(0), Accent: "#f5c842"));
            list.Add(new VariantSpec("form1_starry", "02 · 星夜之兽（重访）", "02 · Starry Night (Revisit)", true, Configure: PreviewPage(1), Accent: "#eab308"));
            list.Add(new VariantSpec("form2_collage", "03 · 拼贴之兽", "03 · Collage", true, Configure: PreviewPage(2), Accent: "#fb7185"));
            list.Add(new VariantSpec("form3_picasso", "04 · 立体之兽", "04 · Cubism", true, Configure: PreviewPage(3), Accent: "#a78bfa"));
            list.Add(new VariantSpec("form4_inkwash", "05 · 水墨之兽", "05 · Ink Wash", true, Configure: PreviewPage(4), Accent: "#94a3b8"));
            list.Add(new VariantSpec("form5_aero", "06 · 千禧之兽（首至）", "06 · Aero (First Visit)", true, Configure: PreviewPage(5), Accent: "#38bdf8"));
            list.Add(new VariantSpec("form5_aero_purity", "07 · 千禧之兽（含纯净）", "07 · Aero (+Purity)", true, Configure: PreviewPage(6), Accent: "#06b6d4"));
            list.Add(new VariantSpec("form6_maximalist", "08 · 极繁之兽", "08 · Maximalism", true, Configure: PreviewPage(7), Accent: "#f59e0b"));
            list.Add(new VariantSpec("form7_ascii", "09 · 字符之兽", "09 · ASCII", true, Configure: PreviewPage(8), Accent: "#34d399"));
            list.Add(new VariantSpec("form8_realism", "10 · 现实之兽", "10 · Realism", true, Configure: PreviewPage(9), Accent: "#ef4444"));
            list.Add(new VariantSpec("overview_all", "9 行总览合图（备选）", "9-Row Overview (Fallback)", true, IsOverview: true));
            return list;
        }

        // Standard default (Bestiary) first
        list.Add(new VariantSpec("default", "图鉴默认", "Default (Bestiary)", true));

        switch (cls)
        {
            case "ThingsAbyssalInkmaw":
                list.Add(new VariantSpec("phase2", "二阶段（半血后）", "Phase 2 (≤50% HP)", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "<Phase>k__BackingField", 2);
                }));
                break;

            case "ThingsCaveGodLeftHand":
            case "ThingsCaveGodRightHand":
                list.Add(new VariantSpec("phase2", "二阶段（本体半血后）", "Phase 2 (Body P2)", false, ForceConditionContains: "m.IgBodyPhase >= 2"));
                break;

            case "ThingsHumanFaceTowerBastion":
                list.Add(new VariantSpec("unbolted", "战斗 · 解栓态", "Live · Unbolted", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "<IsBolted>k__BackingField", false);
                }));
                break;

            case "ThingsTheLegacy":
                list.Add(new VariantSpec("stage2", "战斗 · 阶段 2", "Live · Stage 2", false, ForceConditionContains: "THINGS_LEGACY_PROGRESS_POWER == 2"));
                list.Add(new VariantSpec("stage3", "战斗 · 阶段 3", "Live · Stage 3", false, ForceConditionContains: "THINGS_LEGACY_PROGRESS_POWER == 3"));
                list.Add(new VariantSpec("stage4", "战斗 · 阶段 4+", "Live · Stage 4+", false, ForceConditionContains: "THINGS_LEGACY_PROGRESS_POWER >= 4"));
                break;

            case "ThingsMoonCelestial":
                list.Add(new VariantSpec("live", "战斗态", "Live Combat", false));
                list.Add(new VariantSpec("dawn_intermission", "破晓过渡", "Dawn Intermission", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "_inDawnIntermission", true);
                }));
                break;

            case "ThingsSunCelestial":
                list.Add(new VariantSpec("live", "战斗态", "Live Combat", false));
                list.Add(new VariantSpec("eclipse_pending", "日食临近", "Eclipse Pending", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "_eclipsePending", true);
                }));
                break;

            case "ThingsVakuuRemnant":
                list.Add(new VariantSpec("live", "战斗动态手牌", "Live Combat", false));
                break;

            case "ThingsTetraConstruct":
                list.Add(new VariantSpec("live", "战斗 · 四面体", "Live · Tetra", false));
                list.Add(new VariantSpec("reviving", "战斗 · 坍缩重折", "Live · Refolding", false, ForceConditionContains: "m.IgIsReviving"));
                list.Add(new VariantSpec("hexa", "战斗 · 六面体", "Live · Hexa Form", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "_isHexaForm", true);
                }));
                break;

            case "ThingsTwinAstrolabe":
                list.Add(new VariantSpec("live_sun", "战斗 · 阳面", "Live · Sun Face", false));
                list.Add(new VariantSpec("live_sun_flip", "战斗 · 阳面（本回合被翻）", "Live · Sun (Force-Flipped)", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "_hasForceFlippedThisTurn", true);
                }));
                list.Add(new VariantSpec("live_moon", "战斗 · 阴面", "Live · Moon Face", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "_isMoonFace", true);
                }));
                list.Add(new VariantSpec("live_moon_flip", "战斗 · 阴面（本回合被翻）", "Live · Moon (Force-Flipped)", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "_isMoonFace", true);
                    SetFieldOrProp(m, "_hasForceFlippedThisTurn", true);
                }));
                break;

            case "ThingsCorsairGalleon":
                list.Add(new VariantSpec("live", "战斗 · 常规", "Live · Normal", false));
                list.Add(new VariantSpec("fury", "战斗 · 狂暴态", "Live · Fury Mode", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "_inFuryMode", true);
                }));
                list.Add(new VariantSpec("fury_reeling", "战斗 · 狂暴晕眩", "Live · Fury Reeling", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "_inFuryMode", true);
                    SetFieldOrProp(m, "_isReelingStunned", true);
                }));
                break;

            case "ThingsCoalbellyFurnace":
                list.Add(new VariantSpec("live", "战斗 · 炉门完好", "Live · Door Intact", false));
                list.Add(new VariantSpec("blown_0", "破门 · 接炉渣喷涌", "Blown · Resume Slag", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "_isDoorBlownOpen", true);
                    SetFieldOrProp(m, "_resumeAfterVentMoveId", "STOKER_SHOVEL");
                }));
                list.Add(new VariantSpec("blown_1", "破门 · 接余烬横扫", "Blown · Resume Cinder", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "_isDoorBlownOpen", true);
                    SetFieldOrProp(m, "_resumeAfterVentMoveId", "CINDER_RAKE");
                }));
                list.Add(new VariantSpec("blown_2", "破门 · 接汽笛重炮", "Blown · Resume Cannon", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "_isDoorBlownOpen", true);
                    SetFieldOrProp(m, "_resumeAfterVentMoveId", "WHISTLE_CANNON");
                }));
                break;

            case "ThingsUnframedPortrait":
                list.Add(new VariantSpec("live_solo", "战斗 · 陪框已毁", "Live · Frame Destroyed", false, ForceConditionContains: "powerAmount_THINGS_CANVAS_RETREAT_POWER == 0"));
                break;

            case "ThingsMycorrhizalBulwark":
            case "ThingsMycorrhizalVanguard":
                list.Add(new VariantSpec("live", "战斗态", "Live Combat", false));
                list.Add(new VariantSpec("live_fury", "战斗 · 同伴阵亡狂暴", "Live · Twin Dead (Fury)", false, ForceConditionContains: "m.IsFurious"));
                break;

            case "ThingsLagavulinHatchling":
                list.Add(new VariantSpec("live_awake", "战斗 · 已苏醒", "Live · Awake", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "_isAwake", true);
                }));
                break;

            case "ThingsCrystalSnail":
                list.Add(new VariantSpec("live_bare", "战斗 · 已破壳", "Live · Shell Broken", false, ForceConditionContains: "!m.HasShell"));
                break;

            case "ThingsDiningCarWaiter":
                list.Add(new VariantSpec("live", "战斗 · 餐车完好", "Live · Cart Intact", false));
                list.Add(new VariantSpec("cartless", "战斗 · 餐车已毁", "Live · Cart Destroyed", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "_cartDestroyed", true);
                }));
                break;

            case "ThingsTicketInspector":
            case "ThingsTicketSeller":
                list.Add(new VariantSpec("provoked", "战斗 · 已激怒", "Live · Provoked", false, Configure: (m, _) =>
                {
                    SetFieldOrProp(m, "_isProvoked", true);
                }));
                break;

            case "ThingsTeapotHermitCrab":
                list.Add(new VariantSpec("crab_front", "前排槽位（crab_front）", "Front Slot (crab_front)", true, SlotName: "crab_front"));
                break;

            case "ThingsMisprintTypeImp":
                list.Add(new VariantSpec("imp_rear", "后排槽位（imp_rear）", "Rear Slot (imp_rear)", true, SlotName: "imp_rear"));
                break;

            case "ThingsRockSnail":
                list.Add(new VariantSpec("two_crawls", "石蚓双蜗（2 爬开局）", "2-Crawl Opener", true, Configure: (m, _) =>
                {
                    m.GetType().GetMethod("SetOpeningCrawls")?.Invoke(m, [2]);
                }));
                break;

            case "ThingsSoulRoe":
                list.Add(new VariantSpec("p0", "战斗 · 相位 0", "Live · Phase 0", false, Configure: (m, _) => { SetFieldOrProp(m, "_startMovePhase", 0); SetFieldOrProp(m, "_startStunned", false); }));
                list.Add(new VariantSpec("p1", "战斗 · 相位 1", "Live · Phase 1", false, Configure: (m, _) => { SetFieldOrProp(m, "_startMovePhase", 1); SetFieldOrProp(m, "_startStunned", false); }));
                list.Add(new VariantSpec("p2", "战斗 · 相位 2", "Live · Phase 2", false, Configure: (m, _) => { SetFieldOrProp(m, "_startMovePhase", 2); SetFieldOrProp(m, "_startStunned", false); }));
                list.Add(new VariantSpec("p0_stun", "战斗 · 相位 0（入场眩晕）", "Live · Phase 0 (Stunned)", false, Configure: (m, _) => { SetFieldOrProp(m, "_startMovePhase", 0); SetFieldOrProp(m, "_startStunned", true); }));
                break;

            case "ThingsOriginEyeWithTeeth":
                list.Add(new VariantSpec("live", "战斗态（凝视开局）", "Live (Gaze Opener)", false));
                list.Add(new VariantSpec("bite_start", "噬咬开局", "Bite Opener", true, ForceConditionContains: "mm.startsWith_BITE_MOVE"));
                break;

            case "ThingsGravetideCorpseSlug":
                list.Add(new VariantSpec("glomp", "吞噬开局", "Glomp Opener", true, ForceConditionContains: "mm.startsWith_GLOMP_MOVE"));
                list.Add(new VariantSpec("goop", "淤泥开局", "Goop Opener", true, ForceConditionContains: "mm.startsWith_GOOP_MOVE"));
                break;

            case "ThingsLanternFish":
                list.Add(new VariantSpec("flash", "强光开局", "Flash Opener", true, ForceConditionContains: "mm.startsWith_FLASH_MOVE"));
                list.Add(new VariantSpec("tail", "甩尾开局", "Tail Opener", true, ForceConditionContains: "mm.startsWith_TAIL_MOVE"));
                list.Add(new VariantSpec("guard", "潜伏开局", "Guard Opener", true, ForceConditionContains: "mm.startsWith_GUARD_MOVE"));
                break;

            case "ThingsRadioJellyfish":
            case "ThingsScalePeeler":
            case "ThingsBrakeFiend":
                list.Add(new VariantSpec("live", "战斗态", "Live Combat", false));
                break;
        }

        return list;
    }

    private static object? GenerateVariantGraph(
        MonsterModel canonical,
        VariantSpec spec,
        EncounterModel dummyEnc,
        MethodInfo genForBestiary,
        MethodInfo genDirect)
    {
        MonsterModel m = canonical.ToMutable();
        m.Rng = new Rng(1729);
        spec.Configure?.Invoke(m, null!);

        if (spec.ForceConditionContains != null)
        {
            m.SetUpForCombat();
            var c = new Creature(m, CombatSide.Enemy, null)
            {
                CombatState = new NullCombatState(),
                SlotName = spec.SlotName ?? "",
            };
            spec.Configure?.Invoke(m, c);

            // Pick the most specific matching IntentDefinition for current Ascension/Dread + ForceConditionContains
            object? matchedDef = FindMatchingForcedDefinition(m, spec.ForceConditionContains, spec.InBestiary);
            if (matchedDef != null)
                return genDirect.Invoke(null, [m, matchedDef, null, spec.InBestiary]);
            return genDirect.Invoke(null, [m, null, null, spec.InBestiary]);
        }

        if (spec.InBestiary && spec.Configure == null)
        {
            return genForBestiary.Invoke(null, [m, dummyEnc, spec.SlotName ?? ""]);
        }

        m.SetUpForCombat();
        var creature = new Creature(m, CombatSide.Enemy, null)
        {
            CombatState = new NullCombatState(),
            SlotName = spec.SlotName ?? "",
        };
        spec.Configure?.Invoke(m, creature);
        return genDirect.Invoke(null, [m, null, null, spec.InBestiary]);
    }

    private static object? FindMatchingForcedDefinition(MonsterModel m, string needle, bool inBestiary)
    {
        Assembly ig2Core = AppDomain.CurrentDomain.GetAssemblies()
            .First(a => a.GetName().Name is "intentgraph2core" or "intentgraph2core-lt-0.113.0");
        Type igModType = ig2Core.GetType("IntentGraph2.IntentGraphMod", true)!;
        var defsDict = (IDictionary)igModType.GetField("IntentDefinitions")!.GetValue(null)!;
        var defs = GetDefsList(defsDict, m.GetType().FullName!);
        if (defs.Count == 0) return null;

        Type ascPatchType = ig2Core.GetType("IntentGraph2.Patches.HasAscensionLevelPatches", true)!;
        var overAsc = (AscensionLevel?)AccessTools.Field(ascPatchType, "OverwriteAsensionLevel")?.GetValue(null);
        int ascNum = overAsc switch
        {
            AscensionLevel.DeadlyEnemies => 9,
            AscensionLevel.ToughEnemies => 8,
            _ => 0,
        };
        Type? dreadPatchType = ig2Core.GetType("IntentGraph2.Patches.IsDreadPatches", false);
        bool isDread = (bool?)AccessTools.Field(dreadPatchType, "OverwriteIsDread")?.GetValue(null) == true;

        // IntentGraph2 picks the LAST matching definition in the array!
        object? best = null;
        foreach (object def in defs)
        {
            string cond = (string)(def.GetType().GetProperty("Condition")?.GetValue(def) ?? "true");
            if (!cond.Contains(needle, StringComparison.Ordinal))
                continue;
            // Filter out more-specific extra power conditions unless needle asks for it
            if (cond.Contains("hasPower_") && !needle.Contains("hasPower_"))
                continue;
            if (cond.Contains("isDread") && !isDread)
                continue;
            if (cond.Contains("ascension >= 9") && ascNum < 9)
                continue;
            if (cond.Contains("ascension >= 8") && ascNum < 8)
                continue;
            if (cond.Contains("!inBestiary") && inBestiary)
                continue;
            best = def;
        }
        return best;
    }

    private static void ConfigureParallelTrainProp(MonsterModel m, Assembly thingsAsm)
    {
        Type? catalogType = thingsAsm.GetType("STS2_Things.Features.JourneyProps.ThingsJourneyPropCatalog");
        if (catalogType == null) return;
        FieldInfo? byIdField = catalogType.GetField("ById", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (byIdField?.GetValue(null) is IDictionary byId && byId.Contains("parallel_train_car_cargo"))
        {
            object? spec = byId["parallel_train_car_cargo"];
            m.GetType().GetMethod("ConfigureProp")?.Invoke(m, [spec]);
        }
    }

    private static void SetFieldOrProp(object target, string name, object? value)
    {
        Type t = target.GetType();
        for (Type? cur = t; cur != null; cur = cur.BaseType)
        {
            FieldInfo? fi = cur.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (fi != null)
            {
                fi.SetValue(target, value);
                return;
            }
            PropertyInfo? pi = cur.GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (pi != null && pi.CanWrite)
            {
                pi.SetValue(target, value);
                return;
            }
        }
    }

    private static List<object> GetDefsList(IDictionary defsDict, string fullKey)
    {
        if (!defsDict.Contains(fullKey)) return new List<object>();
        object? entry = defsDict[fullKey];
        if (entry == null) return new List<object>();
        // IntentDefinitionList implements IEnumerable<IntentDefinition>
        if (entry is IEnumerable en)
            return en.Cast<object>().ToList();
        return new List<object> { entry };
    }

    private static Dictionary<string, object?> SerializeGraph(
        object? graphObj,
        MonsterModel monster,
        List<object> defsList,
        Font? font,
        Func<string, bool, string> registerIcon,
        Dictionary<string, List<PowerModel>> powerByIcon,
        Dictionary<string, List<CardModel>> cardByPortrait,
        Dictionary<string, PowerModel> referencedPowers,
        Dictionary<string, CardModel> referencedCards,
        bool allowEmpty)
    {
        var audit = new List<Dictionary<string, object?>>();
        if (graphObj == null)
        {
            if (!allowEmpty)
                audit.Add(MakeAudit("EMPTY_GRAPH", "error", "Generated null Graph", null));
            return new Dictionary<string, object?>
            {
                ["w"] = 1f,
                ["h"] = 1f,
                ["warn"] = allowEmpty ? null : "Null graph",
                ["cond"] = null,
                ["entryIdx"] = -1,
                ["moves"] = Array.Empty<object>(),
                ["icons"] = Array.Empty<object>(),
                ["groups"] = Array.Empty<object>(),
                ["arrows"] = Array.Empty<object>(),
                ["labels"] = Array.Empty<object>(),
                ["audit"] = audit,
            };
        }

        Type gt = graphObj.GetType();
        float gw = (float)(gt.GetProperty("Width")?.GetValue(graphObj) ?? 1f);
        float gh = (float)(gt.GetProperty("Height")?.GetValue(graphObj) ?? 1f);
        string? warn = (string?)gt.GetProperty("Warning")?.GetValue(graphObj);
        object? matchedDef = gt.GetProperty("IntentDefinition")?.GetValue(graphObj);
        string? matchedCond = (string?)matchedDef?.GetType().GetProperty("Condition")?.GetValue(matchedDef);
        int entryIdx = matchedDef != null ? defsList.FindIndex(d => ReferenceEquals(d, matchedDef)) : -1;

        if (!string.IsNullOrEmpty(warn))
            audit.Add(MakeAudit("GRAPH_WARN", "error", $"Graph.Warning: {warn}", null));

        var rawMoves = ((IEnumerable)gt.GetProperty("Moves")!.GetValue(graphObj)!).Cast<object>().ToList();
        var rawIcons = ((IEnumerable)gt.GetProperty("Icons")!.GetValue(graphObj)!).Cast<object>().ToList();
        var rawGroups = ((IEnumerable)gt.GetProperty("IconGroups")!.GetValue(graphObj)!).Cast<object>().ToList();
        var rawArrows = ((IEnumerable)gt.GetProperty("Arrows")!.GetValue(graphObj)!).Cast<object>().ToList();
        var rawLabels = ((IEnumerable)gt.GetProperty("Labels")!.GetValue(graphObj)!).Cast<object>().ToList();

        if (!allowEmpty && rawMoves.Count == 0 && rawLabels.Count == 0 && rawIcons.Count == 0)
            audit.Add(MakeAudit("EMPTY_GRAPH", "error", "0 moves, 0 icons, 0 labels", null));

        Dictionary<string, object?> SerializeIcon(object iconObj, string where)
        {
            Type it = iconObj.GetType();
            float ix = (float)(it.GetProperty("X")?.GetValue(iconObj) ?? 0f);
            float iy = (float)(it.GetProperty("Y")?.GetValue(iconObj) ?? 0f);
            object intentEnum = it.GetProperty("IntentType")!.GetValue(iconObj)!;
            int intentId = Convert.ToInt32(intentEnum);
            string intentName = intentEnum.ToString() ?? intentId.ToString();
            int? val = (int?)it.GetProperty("Value")?.GetValue(iconObj);
            int times = (int)(it.GetProperty("Times")?.GetValue(iconObj) ?? 1);
            string vText = (string)(it.GetProperty("ValueText")?.GetValue(iconObj) ?? "");
            string tText = (string)(it.GetProperty("TimesText")?.GetValue(iconObj) ?? "");
            string vvText = (string)(it.GetProperty("VolatileValueText")?.GetValue(iconObj) ?? "");
            string? rel = (string?)it.GetProperty("RelativeTo")?.GetValue(iconObj);
            string imgRes = (string)(it.GetProperty("ImageResourcePath")?.GetValue(iconObj) ?? "");
            string detailType = it.GetProperty("MoveDetailType")?.GetValue(iconObj)?.ToString() ?? "None";

            // Exact formatted text matching NIntentGraphCanvas.DrawIcon
            string t1 = !string.IsNullOrEmpty(vText) ? vText : (val?.ToString() ?? "");
            string t2 = (string.IsNullOrEmpty(t1) || (times <= 1 && string.IsNullOrEmpty(tText)))
                ? ""
                : (!string.IsNullOrEmpty(tText) ? tText : times.ToString());
            string displayText = !string.IsNullOrEmpty(t2) ? $"{t1}x{t2}" : t1;

            // Compute base intent texture path (exact attack tier formula from NIntentGraphCanvas)
            string baseRes;
            if (intentId == 0)
            {
                int total = (val ?? 0) * Math.Max(1, times);
                int tier = total < 5 ? 1 : total < 10 ? 2 : total < 20 ? 3 : total < 40 ? 4 : 5;
                baseRes = $"res://images/packed/intents/attack/intent_attack_{tier}.png";
            }
            else
            {
                baseRes = IntentBasePaths.TryGetValue(intentId, out var p) ? p : "res://intentgraph2/images/blank.png";
            }
            registerIcon(baseRes, false);

            string? detailId = null;
            if (!string.IsNullOrEmpty(imgRes))
            {
                string extracted = registerIcon(imgRes, false);
                if (string.IsNullOrEmpty(extracted))
                {
                    audit.Add(MakeAudit("MISSING_ICON", "error", $"Missing icon texture ({where}): {imgRes}",
                        [ix * 80f, iy * 80f, (ix + 1f) * 80f, (iy + 1f) * 80f]));
                }
                if (detailType == "Power" && powerByIcon.TryGetValue(imgRes, out var pList))
                {
                    PowerModel chosen = PickBestPower(pList, monster);
                    detailId = $"POWER:{chosen.Id.Entry}";
                    referencedPowers[detailId] = chosen;
                }
                else if (detailType == "Card" && cardByPortrait.TryGetValue(imgRes, out var cList))
                {
                    CardModel chosen = cList[0];
                    detailId = $"CARD:{chosen.Id.Entry}";
                    referencedCards[detailId] = chosen;
                }
            }
            else if (detailType != "None")
            {
                audit.Add(MakeAudit("MISSING_ICON", "error", $"Empty icon path for {detailType} ({where})",
                    [ix * 80f, iy * 80f, (ix + 1f) * 80f, (iy + 1f) * 80f]));
            }

            return new Dictionary<string, object?>
            {
                ["x"] = Round3(ix),
                ["y"] = Round3(iy),
                ["intent"] = intentName,
                ["intentId"] = intentId,
                ["val"] = val,
                ["times"] = times,
                ["vText"] = vText,
                ["tText"] = tText,
                ["vvText"] = vvText,
                ["text"] = displayText,
                ["detailType"] = detailType,
                ["detailId"] = detailId,
                ["imgRes"] = imgRes,
                ["baseRes"] = baseRes,
                ["rel"] = rel,
            };
        }

        // Decode orthogonal arrow segments (exact NIntentGraphCanvas.DrawArrow algorithm)
        var arrowSegments = new List<(float x0, float y0, float x1, float y1)>();
        var arrowsOut = new List<Dictionary<string, object?>>();
        foreach (object arr in rawArrows)
        {
            Type at = arr.GetType();
            float[] path = (float[]?)at.GetProperty("Path")?.GetValue(arr) ?? Array.Empty<float>();
            string? rel = (string?)at.GetProperty("RelativeTo")?.GetValue(arr);
            arrowsOut.Add(new Dictionary<string, object?>
            {
                ["path"] = path.Select(Round3).ToArray(),
                ["rel"] = rel,
            });
            if (path.Length > 3)
            {
                bool horiz = path[0] == 0f;
                float cx = path[1];
                float cy = path[2];
                for (int i = 3; i < path.Length; i++)
                {
                    float nx = horiz ? path[i] : cx;
                    float ny = horiz ? cy : path[i];
                    float sx0 = Math.Min(cx, nx) * 80f - 5f;
                    float sx1 = Math.Max(cx, nx) * 80f + 5f;
                    float sy0 = Math.Min(cy, ny) * 80f - 5f;
                    float sy1 = Math.Max(cy, ny) * 80f + 5f;
                    arrowSegments.Add((sx0, sy0, sx1, sy1));
                    horiz = !horiz;
                    cx = nx;
                    cy = ny;
                }
            }
        }

        var moveBoxes = new List<(string id, float x0, float y0, float x1, float y1)>();
        var movesOut = new List<Dictionary<string, object?>>();
        foreach (object mv in rawMoves)
        {
            Type mt = mv.GetType();
            string mid = (string)(mt.GetProperty("Id")?.GetValue(mv) ?? "");
            string[]? mids = (string[]?)mt.GetProperty("Ids")?.GetValue(mv);
            float mx = (float)(mt.GetProperty("X")?.GetValue(mv) ?? 0f);
            float my = (float)(mt.GetProperty("Y")?.GetValue(mv) ?? 0f);
            string? rel = (string?)mt.GetProperty("RelativeTo")?.GetValue(mv);
            var mIconsRaw = ((IEnumerable?)mt.GetProperty("Icons")?.GetValue(mv))?.Cast<object>().ToList() ?? new List<object>();

            var mIconsOut = new List<Dictionary<string, object?>>();
            for (int ii = 0; ii < mIconsRaw.Count; ii++)
            {
                var dto = SerializeIcon(mIconsRaw[ii], $"{mid}[{ii}]");
                mIconsOut.Add(dto);
            }

            if (font != null)
            {
                for (int ii = 0; ii + 1 < mIconsOut.Count; ii++)
                {
                    string curTxt = (string)(mIconsOut[ii]["text"] ?? "");
                    string nxtTxt = (string)(mIconsOut[ii + 1]["text"] ?? "");
                    if (!string.IsNullOrEmpty(curTxt) && !string.IsNullOrEmpty(nxtTxt))
                    {
                        float pxW = font.GetStringSize(curTxt, HorizontalAlignment.Left, -1f, 22).X;
                        if (pxW > 48f)
                        {
                            float ix = Convert.ToSingle(mIconsOut[ii]["x"]);
                            float iy = Convert.ToSingle(mIconsOut[ii]["y"]);
                            audit.Add(MakeAudit("ICON_TEXT_TIGHT", "warn",
                                $"{mid}[{ii}] 数值 '{curTxt}' 宽 {pxW:F1}px (>48px) 邻近 '{nxtTxt}'",
                                [ix * 80f + 12f, iy * 80f + 50f, ix * 80f + 12f + pxW, iy * 80f + 74f]));
                        }
                    }
                }
            }

            if (mIconsRaw.Count > 0)
            {
                float mw = mIconsRaw.Count + (mIconsRaw.Count - 1) * -0.33f;
                moveBoxes.Add((mid, mx * 80f + 6f, my * 80f + 16f, (mx + mw) * 80f - 6f, (my + 1f) * 80f - 4f));
            }

            movesOut.Add(new Dictionary<string, object?>
            {
                ["id"] = mid,
                ["ids"] = mids ?? [mid],
                ["title"] = ResolveMoveTitle(monster, mid),
                ["x"] = Round3(mx),
                ["y"] = Round3(my),
                ["rel"] = rel,
                ["icons"] = mIconsOut,
            });
        }

        var looseIconsOut = rawIcons.Select((ic, idx) => SerializeIcon(ic, $"loose[{idx}]")).ToList();

        var groupsOut = rawGroups.Select(g =>
        {
            Type t = g.GetType();
            return new Dictionary<string, object?>
            {
                ["x"] = Round3((float)(t.GetProperty("X")?.GetValue(g) ?? 0f)),
                ["y"] = Round3((float)(t.GetProperty("Y")?.GetValue(g) ?? 0f)),
                ["w"] = Round3((float)(t.GetProperty("Width")?.GetValue(g) ?? 1f)),
                ["h"] = Round3((float)(t.GetProperty("Height")?.GetValue(g) ?? 1f)),
                ["rel"] = (string?)t.GetProperty("RelativeTo")?.GetValue(g),
            };
        }).ToList();

        var labelsOut = new List<Dictionary<string, object?>>();
        foreach (object lbl in rawLabels)
        {
            Type lt = lbl.GetType();
            float lx = (float)(lt.GetProperty("X")?.GetValue(lbl) ?? 0f);
            float ly = (float)(lt.GetProperty("Y")?.GetValue(lbl) ?? 0f);
            string text = (string)(lt.GetProperty("Text")?.GetValue(lbl) ?? "");
            string align = (string)(lt.GetProperty("Align")?.GetValue(lbl) ?? "left");
            int fs = (int)(lt.GetProperty("FontSize")?.GetValue(lbl) ?? 18);
            string? rel = (string?)lt.GetProperty("RelativeTo")?.GetValue(lbl);

            float estW = 0f;
            if (!string.IsNullOrEmpty(text))
            {
                string[] lines = text.Split('\n');
                if (font != null)
                    estW = lines.Max(l => font.GetStringSize(l, HorizontalAlignment.Left, -1f, fs).X);
                else
                    estW = lines.Max(l => l.Length) * fs * 0.65f;

                float pxX = lx * 80f;
                float pxY = ly * 80f;
                float x0 = align == "right" ? pxX - estW : (align == "left" ? pxX : pxX - estW / 2f);
                float x1 = x0 + estW;
                float y0 = pxY - fs * 0.85f;
                float y1 = pxY + (lines.Length - 1) * (fs + 2f) + fs * 0.25f;
                float[] box = [Round3(x0), Round3(y0), Round3(x1), Round3(y1)];

                if (text.StartsWith("things.", StringComparison.Ordinal) ||
                    text.StartsWith("branch.", StringComparison.Ordinal) ||
                    text.StartsWith("THINGS_", StringComparison.Ordinal) ||
                    text == "条件?" || text == "Condition?" ||
                    text.Contains("[n]") || text.Contains("TODO") ||
                    (text.Contains("???") && !text.Contains("#A????")))
                {
                    audit.Add(MakeAudit("BAD_LABEL", "error", $"异常标签文本: '{text}'", box));
                }
                if (text.Contains('{') && text.Contains('}'))
                {
                    audit.Add(MakeAudit("BAD_LABEL", "error", $"未解析占位符: '{text}'", box));
                }

                if (fs <= 14 && (text.Length >= 16 || text.Contains('\n')))
                {
                    if (x0 < -4f)
                        audit.Add(MakeAudit("LABEL_LEFT_CLIP", "warn", $"注释左侧越界 (x0={x0:F1}px): '{lines[0]}'", box));

                    foreach (var mb in moveBoxes)
                    {
                        if (x0 < mb.x1 && x1 > mb.x0 && y0 < mb.y1 && y1 > mb.y0)
                        {
                            audit.Add(MakeAudit("LABEL_HIT_MOVE", "warn",
                                $"注释重叠招式 {mb.id}: '{lines[0][..Math.Min(24, lines[0].Length)]}'", box));
                        }
                    }

                    foreach (var seg in arrowSegments)
                    {
                        if (seg.x1 >= x0 && seg.x0 <= x1 && seg.y1 >= y0 && seg.y0 <= y1)
                        {
                            audit.Add(MakeAudit("LABEL_HIT_ARROW", "warn",
                                $"注释穿过箭头: '{lines[0][..Math.Min(24, lines[0].Length)]}'", box));
                            break;
                        }
                    }
                }
            }

            labelsOut.Add(new Dictionary<string, object?>
            {
                ["x"] = Round3(lx),
                ["y"] = Round3(ly),
                ["text"] = text,
                ["align"] = align,
                ["fs"] = fs,
                ["rel"] = rel,
                ["estW"] = Round3(estW),
            });
        }

        return new Dictionary<string, object?>
        {
            ["w"] = Round3(gw),
            ["h"] = Round3(gh),
            ["warn"] = warn,
            ["cond"] = matchedCond,
            ["entryIdx"] = entryIdx,
            ["moves"] = movesOut,
            ["icons"] = looseIconsOut,
            ["groups"] = groupsOut,
            ["arrows"] = arrowsOut,
            ["labels"] = labelsOut,
            ["audit"] = audit,
        };
    }

    private static Dictionary<string, object?> MakeAudit(string code, string severity, string msg, float[]? box) =>
        new()
        {
            ["code"] = code,
            ["severity"] = severity,
            ["msg"] = msg,
            ["box"] = box,
        };

    private static PowerModel PickBestPower(List<PowerModel> candidates, MonsterModel monster)
    {
        if (candidates.Count == 1) return candidates[0];
        // Prefer vanilla power if multiple share icon (e.g. TemporaryFocus reusing focus_power.png),
        // unless a Things power matches monster prefix closely.
        string monStem = monster.GetType().Name.Replace("Things", "", StringComparison.Ordinal);
        PowerModel? matchedThings = candidates.FirstOrDefault(p =>
            p.GetType().Name.Contains(monStem, StringComparison.OrdinalIgnoreCase));
        if (matchedThings != null) return matchedThings;
        PowerModel? vanilla = candidates.FirstOrDefault(p => !p.GetType().Name.StartsWith("Things", StringComparison.Ordinal));
        return vanilla ?? candidates[0];
    }

    private static string ResolveMoveTitle(MonsterModel monster, string moveId)
    {
        if (string.IsNullOrWhiteSpace(moveId)) return "";
        string entry = monster.Id.Entry;
        string trimmed = moveId.EndsWith("_MOVE", StringComparison.Ordinal)
            ? moveId[..^5]
            : moveId;
        foreach (string key in new[] { $"{entry}.moves.{trimmed}.title", $"{entry}.moves.{moveId}.title" })
        {
            if (LocString.Exists("monsters", key))
            {
                string val = SafeGet(() => StripBbCode(new LocString("monsters", key).GetFormattedText()), "");
                if (!string.IsNullOrWhiteSpace(val)) return val;
            }
        }
        return "";
    }

    private static string GetPowerDescription(PowerModel p)
    {
        string d = SafeGet(() => p.Description.GetFormattedText(), "");
        if (!string.IsNullOrWhiteSpace(d)) return d;
        string s = SafeGet(() => p.SmartDescription.GetFormattedText(), "");
        if (!string.IsNullOrWhiteSpace(s)) return s;
        string rawKey = $"{p.Id.Entry}.description";
        if (LocString.Exists("powers", rawKey))
            return SafeGet(() => new LocString("powers", rawKey).GetRawText(), "");
        return "";
    }

    private static string GetCardDescription(CardModel c)
    {
        string d = SafeGet(() => c.GetDescriptionForPile(PileType.Hand, null), "");
        if (!string.IsNullOrWhiteSpace(d)) return d;
        string d2 = SafeGet(() => c.Description.GetFormattedText(), "");
        if (!string.IsNullOrWhiteSpace(d2)) return d2;
        string rawKey = $"{c.Id.Entry}.description";
        if (LocString.Exists("cards", rawKey))
            return SafeGet(() => new LocString("cards", rawKey).GetRawText(), "");
        return "";
    }

    private static Dictionary<string, (string actKey, string actZhs, string actEng, bool isWeak)> BuildEncounterPoolMap(
        Assembly thingsAsm, List<EncounterModel> modEncounters)
    {
        var map = new Dictionary<string, (string, string, string, bool)>(StringComparer.Ordinal);

        void AddEncs(IEnumerable<EncounterModel>? encs, string actKey, string zhs, string eng, bool isWeak = false)
        {
            if (encs == null) return;
            foreach (EncounterModel e in encs)
                map[e.GetType().Name] = (actKey, zhs, eng, isWeak);
        }

        // Act 3 Journey explicit pools
        Type? journeyType = thingsAsm.GetType("STS2_Things.Acts.ThingsJourney");
        if (journeyType != null)
        {
            AddEncs(GetStaticEncList(journeyType, "AllCorridorWeakEncounters"), "act3_journey_corridor", "第三幕 · 征程长廊", "Act 3 · Journey Corridor", true);
            AddEncs(GetStaticEncList(journeyType, "AllCorridorRegularEncounters"), "act3_journey_corridor", "第三幕 · 征程长廊", "Act 3 · Journey Corridor", false);
            AddEncs(GetStaticEncList(journeyType, "AllCorridorEliteEncounters"), "act3_journey_corridor", "第三幕 · 征程长廊", "Act 3 · Journey Corridor", false);
            AddEncs(GetStaticEncList(journeyType, "AllCorridorBossEncounters"), "act3_journey_corridor", "第三幕 · 征程长廊", "Act 3 · Journey Corridor", false);
            AddEncs(GetStaticEncList(journeyType, "AllTrainWeakEncounters"), "act3_journey_train", "第三幕 · 征程列车", "Act 3 · Journey Train", true);
            AddEncs(GetStaticEncList(journeyType, "AllTrainRegularEncounters"), "act3_journey_train", "第三幕 · 征程列车", "Act 3 · Journey Train", false);
            AddEncs(GetStaticEncList(journeyType, "AllTrainEliteEncounters"), "act3_journey_train", "第三幕 · 征程列车", "Act 3 · Journey Train", false);
            AddEncs(GetStaticEncList(journeyType, "AllRailBossEncounters"), "act3_journey_train", "第三幕 · 征程列车", "Act 3 · Journey Train", false);
        }

        // Act 2 Depths pools
        Type? depthsType = thingsAsm.GetType("STS2_Things.Acts.ThingsDepths");
        if (depthsType != null)
        {
            var depthsAct = ModelDb.Acts.FirstOrDefault(a => a.GetType() == depthsType);
            if (depthsAct != null)
            {
                AddEncs(SafeGet(() => depthsAct.GenerateAllEncounters().ToList(), new List<EncounterModel>()),
                    "act2_depths", "第二幕 · 深处", "Act 2 · The Depths", false);
                // Mark weak encounters explicitly
                if (depthsType.GetField("_weakEncounters", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) is IEnumerable<EncounterModel> weakList)
                    AddEncs(weakList, "act2_depths", "第二幕 · 深处", "Act 2 · The Depths", true);
            }
        }

        // Vanilla acts (Act 1 Overgrowth/Underdocks, Act 2 Hive, Act 3 Glory)
        foreach (ActModel act in ModelDb.Acts)
        {
            string an = act.GetType().Name;
            (string key, string zhs, string eng)? info = an switch
            {
                "Overgrowth" => ("act1", "第一幕 · 原版池", "Act 1 · Vanilla Pools"),
                "Underdocks" => ("act1", "第一幕 · 原版池", "Act 1 · Vanilla Pools"),
                "Hive" => ("act2_hive", "第二幕 · 蜂巢", "Act 2 · Hive"),
                "Glory" => ("act3_glory", "第三幕 · 荣耀", "Act 3 · Glory"),
                _ => null,
            };
            if (info == null) continue;
            var allEnc = SafeGet(() => act.GenerateAllEncounters().ToList(), new List<EncounterModel>());
            foreach (EncounterModel e in allEnc)
            {
                if (e.GetType().Namespace == "STS2_Things.Encounters" && !map.ContainsKey(e.GetType().Name))
                    map[e.GetType().Name] = (info.Value.key, info.Value.zhs, info.Value.eng, e.IsWeak);
            }
        }

        // Remaining mod encounters (Events / Special / Legacy Act 1/2/3 bosses)
        foreach (EncounterModel e in modEncounters)
        {
            string eCls = e.GetType().Name;
            if (map.ContainsKey(eCls)) continue;
            if (e.RoomType == RoomType.Event)
                map[eCls] = ("event_special", "事件 / 特殊遭遇", "Event / Special", false);
            else if (eCls.Contains("Lagavulin") || eCls.Contains("Bowlbug") || eCls.Contains("Origin") || eCls.Contains("Gravetide") || eCls.Contains("SoulRoe") || eCls.Contains("ScaleBeetle") || eCls.Contains("Quirky"))
                map[eCls] = ("act1", "第一幕 · 原版池", "Act 1 · Vanilla Pools", e.IsWeak);
            else if (eCls.Contains("Legacy"))
                map[eCls] = ("act3_glory", "第三幕 · 荣耀", "Act 3 · Glory", false);
            else
                map[eCls] = ("event_special", "事件 / 特殊遭遇", "Event / Special", e.IsWeak);
        }

        return map;
    }

    private static IEnumerable<EncounterModel>? GetStaticEncList(Type t, string propName) =>
        t.GetProperty(propName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) as IEnumerable<EncounterModel>;

    private static (string actKey, string actZhs, string actEng, string roomType, bool isBoss) ClassifyMonster(
        string cls,
        List<EncounterModel> encs,
        Dictionary<string, (string actKey, string actZhs, string actEng, bool isWeak)> poolMap)
    {
        if (cls == "ThingsCombatPropMonster")
            return ("act3_journey_train", "第三幕 · 征程列车", "Act 3 · Journey Train", "Prop", false);

        if (encs.Count == 0)
        {
            // Summoned minions / detached phases not listed in AllPossibleMonsters
            if (cls.Contains("CaveGod"))
                return ("act2_depths", "第二幕 · 深处", "Act 2 · The Depths", "Boss", true);
            if (cls.Contains("Abyssal"))
                return ("act2_depths", "第二幕 · 深处", "Act 2 · The Depths", "Boss", true);
            if (cls.Contains("Moon") || cls.Contains("Sun") || cls.Contains("Eclipse"))
                return ("act3_journey_train", "第三幕 · 征程列车", "Act 3 · Journey Train", "Boss", true);
            if (cls.Contains("Origin"))
                return ("act1", "第一幕 · 原版池", "Act 1 · Vanilla Pools", "Boss", true);
            if (cls.Contains("Gravetide") || cls.Contains("SoulRoe"))
                return ("act1", "第一幕 · 原版池", "Act 1 · Vanilla Pools", "Minion", false);
            if (cls.Contains("Corsair") || cls.Contains("DiningCart"))
                return ("act3_journey_train", "第三幕 · 征程列车", "Act 3 · Journey Train", "Minion", false);
            if (cls.Contains("StillLife"))
                return ("act3_journey_corridor", "第三幕 · 征程长廊", "Act 3 · Journey Corridor", "Minion", false);
            if (cls.Contains("Leech") || cls.Contains("ChromaticSlime"))
                return ("act2_depths", "第二幕 · 深处", "Act 2 · The Depths", "Minion", false);
            return ("event_special", "事件 / 特殊遭遇", "Event / Special", "Minion", false);
        }

        // Priority: Boss > Elite > Event > Regular > Weak
        int Rank(EncounterModel e) => e.RoomType switch
        {
            RoomType.Boss => 5,
            RoomType.Elite => 4,
            RoomType.Event => 3,
            _ => e.IsWeak ? 1 : 2,
        };
        EncounterModel primary = encs.OrderByDescending(Rank).First();
        string pCls = primary.GetType().Name;
        (string actKey, string actZhs, string actEng, bool isWeak) pool = poolMap.TryGetValue(pCls, out var pi)
            ? pi
            : ("event_special", "事件 / 特殊遭遇", "Event / Special", primary.IsWeak);

        bool isBoss = primary.RoomType == RoomType.Boss;
        string roomType = primary.RoomType switch
        {
            RoomType.Boss => "Boss",
            RoomType.Elite => "Elite",
            RoomType.Event => "Event",
            _ => pool.isWeak ? "Weak" : "Normal",
        };
        return (pool.actKey, pool.actZhs, pool.actEng, roomType, isBoss);
    }

    private static string SanitizeAssetName(string resPath)
    {
        string baseName = Path.GetFileNameWithoutExtension(resPath);
        string cleanBase = new string(baseName.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' ? ch : '_').ToArray());
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(resPath));
        string shortHash = Convert.ToHexString(hash)[..6].ToLowerInvariant();
        return $"{cleanBase}_{shortHash}";
    }

    private static string StripBbCode(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return System.Text.RegularExpressions.Regex.Replace(s, @"\[/?[a-zA-Z0-9_=,#\- ]+\]", "");
    }

    private static float Round3(float v) => (float)Math.Round(v, 3);

    private static T SafeGet<T>(Func<T> fn, T fallback)
    {
        try { return fn(); }
        catch { return fallback; }
    }

    private static void OnIgWarn(string message) => CapturedIgWarns.Add(message);
    private static void OnIgError(string message) => CapturedIgErrors.Add(message);

    private static Assembly? ResolveDependency(AssemblyLoadContext context, AssemblyName name)
    {
        string candidate = Path.Combine(_modsBuildResBin, name.Name + ".dll");
        return File.Exists(candidate) ? context.LoadFromAssemblyPath(candidate) : null;
    }

    private static void Require(bool cond, string msg)
    {
        if (!cond) throw new InvalidOperationException(msg);
    }

    private sealed class MultiModFileIo(string[] modDirs) : IModManagerFileIo
    {
        private readonly string[] _modDirs = modDirs.Select(Path.GetFullPath).ToArray();
        private readonly string _virtualRoot = Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "mods");

        private bool IsAllowedFile(string path)
        {
            string full = Path.GetFullPath(path);
            return _modDirs.Any(d => full.StartsWith(d + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) && File.Exists(full);
        }

        private string? MatchDir(string path)
        {
            string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return _modDirs.FirstOrDefault(d => string.Equals(d.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), full, StringComparison.OrdinalIgnoreCase));
        }

        public string[] GetFilesAt(string path) => MatchDir(path) is { } d ? Directory.GetFiles(d) : [];
        public string[] GetDirectoriesAt(string path) =>
            string.Equals(Path.GetFullPath(path).TrimEnd('\\', '/'), _virtualRoot.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)
                ? _modDirs
                : [];
        public bool FileExists(string path) => IsAllowedFile(path);
        public bool DirectoryExists(string path) =>
            string.Equals(Path.GetFullPath(path).TrimEnd('\\', '/'), _virtualRoot.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)
            || MatchDir(path) != null;
        public Stream OpenStream(string path, Godot.FileAccess.ModeFlags mode) =>
            IsAllowedFile(path) && mode == Godot.FileAccess.ModeFlags.Read
                ? File.OpenRead(path)
                : throw new InvalidOperationException($"Unexpected file access: {path}");
        public void MakeDirRecursive(string path) => throw new InvalidOperationException("Unexpected dir write.");
        public Error CopyFile(string s, string d) => throw new InvalidOperationException("Unexpected file write.");
    }
}
