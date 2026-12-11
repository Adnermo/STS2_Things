using System.Reflection;
using System.Runtime.Loader;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Debug;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.PotionLab;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;

// Exercises the real ModManager against the exact workshop directory. There is
// deliberately no reference to an implementation DLL and no injected model list.
public partial class UnifiedStartupProbeNode : Node
{
    public override async void _Ready()
    {
        try
        {
            AssemblyLoadContext.Default.Resolving += ResolveDependency;
            TestMode.TurnOnInternal();
            string[] args = OS.GetCmdlineUserArgs();
            Require(args.Length >= 3, "Expected package directory, native PCK, and target.");
            Require(OS.GetUserDataDir().Contains("Things Unified Startup Probe", StringComparison.Ordinal),
                "Startup probe must use isolated user data.");
            Require(ProjectSettings.LoadResourcePack(args[1]), "Native resource pack failed to mount.");
            SaveManager.Instance.InitSettingsDataForTest();
            SaveManager.Instance.InitPrefsDataForTest();
            SaveManager.Instance.SettingsSave.Language = "eng";
            ModManager.ResetForTests();
            // Native test mode skips DLL/PCK loading across both v0.111.1 and v0.115.0.
            // Keep real startup behavior until all initialization has completed.
            TestMode.IsOn = false;
            Require(args[2] is "v111.0" or "v111.1" or "v115.0", $"Invalid target '{args[2]}'; expected 'v111.0', 'v111.1', or 'v115.0'.");
            string semverString = args[2] switch
            {
                "v111.0" => "v0.111.0",
                "v111.1" => "v0.111.1",
                _ => "v0.115.0",
            };
            Require(SemanticVersion.TryFromString(semverString, out var version),
                "Invalid target version.");
            await ModManager.Initialize(new PackageFileIo(args[0]),
                new ModSettings { PlayerAgreedToModLoading = true }, version);
            var mods = ModManager.GetLoadedMods().ToArray();
            Require(mods.Length == 1 && mods[0].manifest?.id == "STS2_Things" &&
                (mods[0].errors == null || mods[0].errors!.Count == 0),
                "Native ModManager failed to initialize the published package.");
            Type bootstrap = AppDomain.CurrentDomain.GetAssemblies()
                .Single(a => a.GetName().Name == "STS2_Things.Bootstrap")
                .GetType("STS2_Things.Bootstrap.UnifiedBootstrap", true)!;
            string expectedSelectedTarget = args[2] == "v111.0" ? "v111.1" : args[2];
            Require((string?)bootstrap.GetProperty("SelectedTarget")!.GetValue(null) == expectedSelectedTarget,
                "Published bootstrap selected the wrong game version.");
            Type[] modTypes = ReflectionHelper.ModTypes;
            Require(modTypes.Any(t => t.FullName == "STS2_Things.Acts.ThingsDepths"), "ThingsDepths was not discovered.");
            Type initType = modTypes.Single(t => t.FullName == "STS2_ThingsInit");
            Require((string?)initType.GetField("ModVersion")?.GetValue(null) == "3.2.1",
                "STS2_ThingsInit.ModVersion is not 3.2.1.");
            Type? assemblyInfo = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Modding.AssemblyInfo");
            assemblyInfo?.GetMethod("Init")?.Invoke(null, null);
            MethodInfo init = typeof(ModelDb).GetMethods().Single(m => m.Name == "Init");
            Type[] models = AbstractModelSubtypes.All.Concat(modTypes.Where(t => !t.IsAbstract &&
                typeof(AbstractModel).IsAssignableFrom(t))).Distinct().ToArray();
            init.Invoke(null, init.GetParameters().Length == 0 ? null : [models]);
            typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Multiplayer.Serialization.ModelIdSerializationCache", true)!
                .GetMethod("Init")!.Invoke(null, null);
            typeof(ModelDb).GetMethod("InitIds")!.Invoke(null, null);
            foreach (string name in new[] { "MegaCrit.Sts2.Core.Multiplayer.Serialization.MessageTypes", "MegaCrit.Sts2.Core.GameActions.Multiplayer.ActionTypes" })
                typeof(ModelDb).Assembly.GetType(name)?.GetMethod("Initialize")?.Invoke(null, null);
            ModelDb.Preload();
            typeof(OneTimeInitialization).GetMethod("PrewarmJit", BindingFlags.NonPublic | BindingFlags.Static)!
                .Invoke(null, null);
            GD.Print($"UNIFIED_STARTUP_LOAD_PASS target={args[2]} models={models.Length}");
            TestMode.TurnOnInternal();
            if (!args.Contains("--load-only"))
            {
                LocManager.Initialize();
                ActModel depths = ModelDb.Acts.Single(a => a.GetType().Name == "ThingsDepths").ToMutable();
                var nativeEvents = ModelDb.AllEvents.Where(e => e.GetType().Assembly == typeof(ActModel).Assembly)
                    .Select(e => e.Id).ToHashSet();
                Require(depths.AllEvents.Any() && depths.AllEvents.All(e => !nativeEvents.Contains(e.Id)),
                    "Depths still inherits native regular events.");
                depths.GenerateRooms(new MegaCrit.Sts2.Core.Random.Rng(1729), UnlockState.all);
                var savedDepths = depths.ToSave();
                Require(savedDepths.SerializableRooms.EventIds.Count > 0 &&
                    savedDepths.SerializableRooms.EventIds.All(id => !nativeEvents.Contains(id)),
                    "Native shared events leaked into the generated Depths pool.");
                ActModel hive = ModelDb.Act<MegaCrit.Sts2.Core.Models.Acts.Hive>().ToMutable();
                hive.GenerateRooms(new MegaCrit.Sts2.Core.Random.Rng(1729), UnlockState.all);
                Require(hive.ToSave().SerializableRooms.EventIds.Any(nativeEvents.Contains),
                    "Removing Depths events affected Hive.");
                savedDepths.SerializableRooms.EventIds.Insert(0, ModelDb.AllSharedEvents.First().Id);
                savedDepths.SerializableRooms.EventsVisited = 0;
                ActModel restoredDepths = ActModel.FromSave(savedDepths);
                var eventPlayer = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
                var eventRun = RunState.CreateForTest([eventPlayer], seed: "DEPTHS_EVENTS_RESTORE");
                Require(!nativeEvents.Contains(restoredDepths.PullNextEvent(eventRun).Id) &&
                    restoredDepths.ToSave().SerializableRooms.EventIds.All(id => !nativeEvents.Contains(id)),
                    "Saved native events survived the Depths draw policy.");
                GD.Print($"UNIFIED_STARTUP_DEPTHS_EVENTS_PASS count={depths.AllEvents.Count()} generated=clean restored=clean hive=preserved");
                Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
                RunState run = RunState.CreateForTest([player], seed: "NEOW_PUBLISHED_STARTUP");
                var neow = (Neow)ModelDb.Event<Neow>().ToMutable();
                MethodInfo begin = typeof(EventModel).GetMethods().Single(m => m.Name == "BeginEvent");
                object?[] values = begin.GetParameters().Select(p => p.ParameterType == typeof(Player)
                    ? (object)player : p.ParameterType == typeof(bool) ? false : null).ToArray();
                await (Task)begin.Invoke(neow, values)!;
                Require(neow.CurrentOptions.Count == 3 && neow.CurrentOptions.All(o => o.Relic != null) && !neow.IsFinished,
                    "Published package skipped Neow's three starting relic choices.");
                Type crossroadsType = modTypes.Single(t => t.FullName == "STS2_Things.Map.Crossroads");
                Require(!run.Modifiers.Any(m => m.GetType().Name == "ThingsCrossroads"),
                    "Internal route ledger leaked into RunState.Modifiers.");
                Require(crossroadsType.GetMethod("Ledger")!.Invoke(null, [run]) != null,
                    "Route ledger disappeared.");
                GD.Print($"UNIFIED_STARTUP_NEOW_PASS choices={neow.CurrentOptions.Count}");
                // The reported save has Neow marked pre-finished without a
                // chosen reward. New-run-only probes do not exercise this path.
                run.AppendToMapPointHistory(MegaCrit.Sts2.Core.Map.MapPointType.Ancient,
                    MegaCrit.Sts2.Core.Rooms.RoomType.Event, neow.Id);
                var resumed = (Neow)ModelDb.Event<Neow>().ToMutable();
                resumed.DebugOption = "BOOMING_CONCH";
                object?[] resumeValues = begin.GetParameters().Select(p => p.ParameterType == typeof(Player)
                    ? (object)player : p.ParameterType == typeof(bool) ? true : null).ToArray();
                await (Task)begin.Invoke(resumed, resumeValues)!;
                Require(resumed.CurrentOptions.Count == 3 && resumed.CurrentOptions.All(o => o.Relic != null) && !resumed.IsFinished,
                    "Unrewarded pre-finished Neow must restore its three relic choices.");
                GD.Print("UNIFIED_STARTUP_NEOW_RESUME_PASS");
                var reward = resumed.CurrentOptions.Single(o => o.Relic is MegaCrit.Sts2.Core.Models.Relics.BoomingConch);
                int relicCount = player.Relics.Count;
                await reward.Chosen();
                Require(player.Relics.Count == relicCount + 1 && player.Relics.Any(r => r.Id == reward.Relic!.Id),
                    "Restored Neow did not grant the selected native relic.");
                await reward.Chosen();
                Require(player.Relics.Count == relicCount + 1, "Repeated selection duplicated the relic.");
                var awarded = (Neow)ModelDb.Event<Neow>().ToMutable();
                await (Task)begin.Invoke(awarded, resumeValues)!;
                Require(awarded.IsFinished && awarded.CurrentOptions.All(o => o.Relic == null),
                    "A rewarded opening must not reopen Neow.");
                GD.Print("UNIFIED_STARTUP_NEOW_AWARD_PASS grant=1 repeat=0 resume=0");
                foreach (string guard in new[] { "chosen", "later-floor", "later-act", "custom-rule" })
                {
                    Player protectedPlayer = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
                    RunState protectedRun = RunState.CreateForTest([protectedPlayer], seed: "NEOW_GUARD");
                    protectedRun.AppendToMapPointHistory(MegaCrit.Sts2.Core.Map.MapPointType.Ancient,
                        MegaCrit.Sts2.Core.Rooms.RoomType.Event, neow.Id);
                    if (guard == "chosen")
                        protectedRun.CurrentMapPointHistoryEntry!.GetEntry(protectedPlayer.NetId).AncientChoices.Add(
                            new MegaCrit.Sts2.Core.Runs.History.AncientChoiceHistoryEntry(reward.Title, true));
                    if (guard == "later-floor")
                        protectedRun.AppendToMapPointHistory(MegaCrit.Sts2.Core.Map.MapPointType.Monster,
                            MegaCrit.Sts2.Core.Rooms.RoomType.Monster, null);
                    if (guard == "later-act") protectedRun.CurrentActIndex = 1;
                    if (guard == "custom-rule") protectedRun.AddModifierDebug(ModelDb.Modifier<MegaCrit.Sts2.Core.Models.Modifiers.Vintage>().ToMutable());
                    var protectedEvent = (Neow)ModelDb.Event<Neow>().ToMutable();
                    object?[] protectedValues = begin.GetParameters().Select(p => p.ParameterType == typeof(Player)
                        ? (object)protectedPlayer : p.ParameterType == typeof(bool) ? true : null).ToArray();
                    await (Task)begin.Invoke(protectedEvent, protectedValues)!;
                    Require(protectedEvent.IsFinished && protectedEvent.CurrentOptions.All(o => o.Relic == null),
                        $"Neow recovery bypassed the {guard} guard.");
                }
                GD.Print("UNIFIED_STARTUP_NEOW_GUARDS_PASS cases=4");

                // Real AtlasResourceLoader (atFront: true) + AtlasManager verification for all 21 mod potions
                // and real Godot Viewport mouse-click regression for NThingsSettingsSubmenu tabs.
                string? captureDir = args.FirstOrDefault(a => a.StartsWith("--capture-dir=", StringComparison.Ordinal))
                    ?.Substring("--capture-dir=".Length);
                await VerifyPotionAtlasAndSettingsTabsAsync(modTypes, args[2], captureDir);
            }
            GD.Print("Unified startup probe: PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private static AtlasResourceLoader? _atlasLoader;

    private async Task VerifyPotionAtlasAndSettingsTabsAsync(Type[] modTypes, string targetVersion, string? captureDir)
    {
        try { Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly); } catch (ArgumentException) { }
        if (_atlasLoader is null)
        {
            _atlasLoader = new AtlasResourceLoader();
            ResourceLoader.AddResourceFormatLoader(_atlasLoader, atFront: true);
        }
        AtlasManager.LoadAllAtlases();

        var modPotions = ModelDb.AllPotions
            .Where(p => string.Equals(p.GetType().Namespace, "STS2_Things.Potions", StringComparison.Ordinal))
            .OrderBy(p => p.Id.Entry, StringComparer.Ordinal)
            .ToList();
        int expectedTotal = 38;
        Require(modPotions.Count == expectedTotal, $"Expected {expectedTotal} STS2_Things potions (25 pool + 13 event), found {modPotions.Count}.");

        foreach (PotionModel potion in modPotions)
        {
            string slug = potion.Id.Entry.ToLowerInvariant();
            string expectedPacked = $"res://images/potions/{slug}_packed.png";
            string expectedOutline = $"res://images/atlases/potion_outline_atlas.sprites/{slug}_outline.png";
            string expectedLarge = $"res://images/potions/large/{slug}.png";

            Require(ResourceLoader.Exists(potion.ImagePath),
                $"AtlasResourceLoader._Exists returned false for {potion.ImagePath}.");
            Texture2D img = potion.Image;
            Texture2D directPacked = ResourceLoader.Load<Texture2D>(expectedPacked, null, ResourceLoader.CacheMode.Ignore);
            Require(img is CompressedTexture2D && img.GetWidth() == 80 && img.GetHeight() == 80 &&
                    PixelsEqual(img, directPacked),
                $"Potion {slug} Image resolved to {img?.GetType().Name} ({img?.GetSize()}) whose pixels did not match '{expectedPacked}' (80x80).");

            Require(potion.OutlinePath != null && ResourceLoader.Exists(potion.OutlinePath),
                $"AtlasResourceLoader._Exists returned false for {potion.OutlinePath ?? "<null>"}.");
            Texture2D? outline = potion.Outline;
            Texture2D directOutline = ResourceLoader.Load<Texture2D>(expectedOutline, null, ResourceLoader.CacheMode.Ignore);
            Require(outline is CompressedTexture2D && outline.GetWidth() == 80 && outline.GetHeight() == 80 &&
                    PixelsEqual(outline, directOutline),
                $"Potion {slug} Outline resolved to {outline?.GetType().Name} ({outline?.GetSize()}) whose pixels did not match '{expectedOutline}' (80x80).");

            Texture2D large = potion.LargeImage;
            Texture2D directLarge = ResourceLoader.Load<Texture2D>(expectedLarge, null, ResourceLoader.CacheMode.Ignore);
            Require(large is CompressedTexture2D && large.GetWidth() == 256 && large.GetHeight() == 256 &&
                    PixelsEqual(large, directLarge),
                $"Potion {slug} LargeImage resolved to {large?.GetType().Name} ({large?.GetSize()}) whose pixels did not match '{expectedLarge}' (256x256).");
        }
        GD.Print($"UNIFIED_STARTUP_POTION_ATLAS_PASS count={modPotions.Count} target={targetVersion}");

        bool prevTestMode = TestMode.IsOn;
        TestMode.IsOn = false;
        try
        {
            // Verify real NPotion instances bind the exact 80x80 packed Image and 80x80 white Outline.
            var sampleHost = new Control { Size = new Vector2(1920, 1080) };
            AddChild(sampleHost);
            try
            {
                var samplePotions = new List<PotionModel>
                {
                    ModelDb.Potion<FirePotion>(),
                    ModelDb.Potion<BlockPotion>(),
                    ModelDb.Potion<StrengthPotion>(),
                };
                samplePotions.AddRange(modPotions);
                foreach (PotionModel canonical in samplePotions)
                {
                    NPotion? node = NPotion.Create(canonical.ToMutable());
                    Require(node != null, $"NPotion.Create returned null for {canonical.Id.Entry}.");
                    sampleHost.AddChild(node!);
                    Require(node!.Image.Texture != null && node.Outline.Texture != null,
                        $"NPotion {canonical.Id.Entry} missing Image or Outline texture.");
                    if (canonical.GetType().Namespace == "STS2_Things.Potions")
                    {
                        string slug = canonical.Id.Entry.ToLowerInvariant();
                        Require(node.Image.Texture!.GetRid() == canonical.Image.GetRid() &&
                                node.Image.Texture.GetSize() == new Vector2(80, 80),
                            $"NPotion {slug} bound wrong Image texture rid={node.Image.Texture.GetRid()} (expected {canonical.Image.GetRid()}).");
                        Require(node.Outline.Texture!.GetRid() == canonical.Outline!.GetRid() &&
                                node.Outline.Texture.GetSize() == new Vector2(80, 80),
                            $"NPotion {slug} bound wrong Outline texture rid={node.Outline.Texture.GetRid()} (expected {canonical.Outline!.GetRid()}).");
                    }
                }
            }
            finally
            {
                sampleHost.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // Optional visual render capture comparing vanilla vs mod potions (top-bar, Lab class outline, NotSeen).
            if (!string.IsNullOrWhiteSpace(captureDir))
            {
                Directory.CreateDirectory(captureDir);
                await CapturePotionComparisonBoardAsync(modPotions, targetVersion, captureDir);
            }

            // Provide lightweight NGame singleton wiring (HotkeyManager + InputManager + ControllerManager)
            // without running full NGame._Ready(), so vanilla NBackButton / NScrollableContainer work cleanly.
            NGame? syntheticGame = null;
            NInputManager? syntheticInput = null;
            NControllerManager? syntheticController = null;
            NHotkeyManager? syntheticHotkey = null;
            if (NGame.Instance is null)
            {
                syntheticGame = new NGame();
                syntheticInput = new NInputManager();
                syntheticController = new NControllerManager();
                syntheticHotkey = new NHotkeyManager();
                typeof(NInputManager).GetProperty(nameof(NInputManager.ControllerManager))!
                    .SetValue(syntheticInput, syntheticController);
                typeof(NGame).GetProperty(nameof(NGame.InputManager))!
                    .SetValue(syntheticGame, syntheticInput);
                typeof(NGame).GetProperty(nameof(NGame.HotkeyManager))!
                    .SetValue(syntheticGame, syntheticHotkey);
                typeof(NGame).GetProperty(nameof(NGame.Instance))!
                    .SetValue(null, syntheticGame);
            }

            // Real Godot Viewport mouse-click regression for NThingsSettingsSubmenu (all 4 tabs).
            Window rootWindow = GetTree().Root;
            rootWindow.Size = new Vector2I(1920, 1080);

            Type submenuType = modTypes.Single(t => t.FullName == "STS2_Things.UI.Config.NThingsSettingsSubmenu");
            var submenu = (Control)Activator.CreateInstance(submenuType)!;
            AddChild(submenu);
            try
            {
                submenuType.GetMethod("OnSubmenuOpened", BindingFlags.Public | BindingFlags.Instance)!.Invoke(submenu, null);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                FieldInfo tabsField = submenuType.GetField("_tabs", BindingFlags.NonPublic | BindingFlags.Instance)!;
                FieldInfo panelsField = submenuType.GetField("_tabPanels", BindingFlags.NonPublic | BindingFlags.Instance)!;
                FieldInfo activeIndexField = submenuType.GetField("_activeTabIndex", BindingFlags.NonPublic | BindingFlags.Instance)!;
                FieldInfo tabBuiltField = submenuType.GetField("_tabBuilt", BindingFlags.NonPublic | BindingFlags.Instance)!;

                var tabs = ((System.Collections.IEnumerable)tabsField.GetValue(submenu)!).Cast<NSettingsTab>().ToList();
                var panels = ((System.Collections.IEnumerable)panelsField.GetValue(submenu)!).Cast<VBoxContainer>().ToList();
                var builtBeforeClick = (bool[])tabBuiltField.GetValue(submenu)!;
                Require(tabs.Count == 4 && panels.Count == 4,
                    $"Expected 4 tabs and 4 tab panels, got {tabs.Count}/{panels.Count}.");
                Require(builtBeforeClick.Length == 4 && builtBeforeClick[0] && !builtBeforeClick[1] && !builtBeforeClick[2] && !builtBeforeClick[3],
                    $"Expected lazy tab building [true,false,false,false] on first open, got [{string.Join(",", builtBeforeClick)}].");

                Node scrollNode = submenu.GetNode("ScrollContainer");
                Node tabBarNode = submenu.GetNode("TabBar");
                Require(tabBarNode.GetIndex() > scrollNode.GetIndex(),
                    $"TabBar (idx={tabBarNode.GetIndex()}) must sit after ScrollContainer (idx={scrollNode.GetIndex()}).");

                Require((int)activeIndexField.GetValue(submenu)! == 0 && panels[0].Visible,
                    "Settings submenu did not initialize on Tab 0.");

                // Suppress SfxCmd audio playback during synthetic mouse clicks (no NAudioManager in headless probe).
                TestMode.IsOn = true;
                foreach (int targetTab in new[] { 1, 2, 3, 0, 2 })
                {
                    NSettingsTab tab = tabs[targetTab];
                    Vector2 clickPos = tab.GetGlobalRect().GetCenter();
                    Require(clickPos.X > 0 && clickPos.Y > 0,
                        $"Tab {targetTab} has degenerate GlobalRect: {tab.GetGlobalRect()}.");

                    var motion = new InputEventMouseMotion
                    {
                        Position = clickPos,
                        GlobalPosition = clickPos,
                    };
                    rootWindow.PushInput(motion);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                    Control? hovered = rootWindow.GuiGetHoveredControl();
                    Require(hovered != null && (hovered == tab || tab.IsAncestorOf(hovered)),
                        $"Mouse over Tab {targetTab} at {clickPos} was stolen by '{hovered?.Name ?? "<null>"}' ({hovered?.GetType().Name ?? "none"}).");

                    var press = new InputEventMouseButton
                    {
                        ButtonIndex = MouseButton.Left,
                        Pressed = true,
                        Position = clickPos,
                        GlobalPosition = clickPos,
                    };
                    rootWindow.PushInput(press);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                    // Keep TestMode off during Release so lazy Tab 2 builds real NPotion/NRelic visuals
                    // (NButton only plays SFX during OnFocus/OnPress, never OnRelease).
                    TestMode.IsOn = false;
                    var release = new InputEventMouseButton
                    {
                        ButtonIndex = MouseButton.Left,
                        Pressed = false,
                        Position = clickPos,
                        GlobalPosition = clickPos,
                    };
                    rootWindow.PushInput(release);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    TestMode.IsOn = true;

                    int active = (int)activeIndexField.GetValue(submenu)!;
                    Require(active == targetTab && panels[targetTab].Visible,
                        $"Real mouse click on Tab {targetTab} failed to switch tab (active={active}, visible={panels[targetTab].Visible}).");
                    for (int p = 0; p < panels.Count; p++)
                    {
                        Require(panels[p].Visible == (p == targetTab),
                            $"Panel {p} visibility mismatch after switching to Tab {targetTab}.");
                    }

                    float panelWidth = panels[targetTab].Size.X;
                    float panelMinWidth = panels[targetTab].GetCombinedMinimumSize().X;
                    Require(panelWidth <= 1121f && panelMinWidth <= 1121f,
                        $"Tab {targetTab} overflowed horizontal ContentWidth (size={panelWidth:F1}, min={panelMinWidth:F1}, limit=1120).");
                }

                var builtAfterClicks = (bool[])tabBuiltField.GetValue(submenu)!;
                Require(builtAfterClicks.All(b => b),
                    $"Expected all 4 tabs built after visiting tabs 1/2/3/0/2, got [{string.Join(",", builtAfterClicks)}].");
                int renderedPotionCount = CountDescendants<NPotion>(panels[2]);
                Require(renderedPotionCount == 25,
                    $"Expected 25 lazily built NPotion visuals in Tab 2, got {renderedPotionCount}.");

                // Verify high-layer external overlay dismissal (Layer > 0 CanvasLayer NSubmenuStack under NGame)
                // pops the overlay without disturbing Layer 0 stacks or RootSceneContainer.
                Type navigatorType = modTypes.Single(t => t.FullName == "STS2_Things.UI.Config.ThingsSettingsNavigator");
                MethodInfo dismissMethod = navigatorType.GetMethod(
                    "DismissOverlaySubmenuStacksInRoot",
                    BindingFlags.NonPublic | BindingFlags.Static)!;
                var syntheticOverlayRoot = new Node { Name = "SyntheticOverlayRoot" };
                AddChild(syntheticOverlayRoot);
                try
                {
                    var fakeRootSceneContainer = new Node { Name = "RootSceneContainer" };
                    var skippedHighLayer = new CanvasLayer { Name = "SkippedHighLayer", Layer = 100 };
                    var skippedStack = new ProbeOverlaySubmenuStack { Name = "SkippedStack" };
                    var skippedSubmenu = new ProbeOverlaySubmenu { Name = "SkippedSubmenu", Visible = false };
                    skippedStack.AddChild(skippedSubmenu);
                    skippedHighLayer.AddChild(skippedStack);
                    fakeRootSceneContainer.AddChild(skippedHighLayer);
                    syntheticOverlayRoot.AddChild(fakeRootSceneContainer);

                    var hostNode = new Node { Name = "SyntheticOverlayHost" };
                    var highLayer = new CanvasLayer { Name = "WorkspaceCanvasLayer", Layer = 100 };
                    var highStack = new ProbeOverlaySubmenuStack { Name = "OverlaySubmenuStack" };
                    var highSubmenu = new ProbeOverlaySubmenu { Name = "OverlayModSettings", Visible = false };
                    highStack.AddChild(highSubmenu);
                    highLayer.AddChild(highStack);
                    hostNode.AddChild(highLayer);
                    syntheticOverlayRoot.AddChild(hostNode);

                    var lowLayer = new CanvasLayer { Name = "Layer0Canvas", Layer = 0 };
                    var lowStack = new ProbeOverlaySubmenuStack { Name = "Layer0Stack" };
                    var lowSubmenu = new ProbeOverlaySubmenu { Name = "Layer0Submenu", Visible = false };
                    lowStack.AddChild(lowSubmenu);
                    lowLayer.AddChild(lowStack);
                    syntheticOverlayRoot.AddChild(lowLayer);

                    skippedStack.Push(skippedSubmenu);
                    highStack.Push(highSubmenu);
                    lowStack.Push(lowSubmenu);
                    Require(skippedStack.SubmenusOpen && highStack.SubmenusOpen && lowStack.SubmenusOpen,
                        "Synthetic overlay/layer0/skipped stacks failed to push dummy submenus.");

                    bool dismissed = (bool)dismissMethod.Invoke(null, [syntheticOverlayRoot, fakeRootSceneContainer])!;
                    Require(dismissed && !highStack.SubmenusOpen && lowStack.SubmenusOpen && skippedStack.SubmenusOpen,
                        $"DismissOverlaySubmenuStacksInRoot contract failed: dismissed={dismissed}, highOpen={highStack.SubmenusOpen}, lowOpen={lowStack.SubmenusOpen}, skippedOpen={skippedStack.SubmenusOpen}.");

                    bool dismissedAgain = (bool)dismissMethod.Invoke(null, [syntheticOverlayRoot, fakeRootSceneContainer])!;
                    Require(!dismissedAgain, "Second DismissOverlaySubmenuStacksInRoot call should return false when no overlay stack is open.");

                    lowStack.Pop();
                    skippedStack.Pop();
                }
                finally
                {
                    syntheticOverlayRoot.QueueFree();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }

                if (!string.IsNullOrWhiteSpace(captureDir))
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    Image img = rootWindow.GetTexture().GetImage();
                    string outPath = Path.Combine(captureDir, $"settings_tab2_{targetVersion}.png");
                    img.SavePng(outPath);
                    GD.Print($"CAPTURED_SETTINGS_UI={outPath}");
                }

                GD.Print($"UNIFIED_STARTUP_SETTINGS_TABS_PASS clicked=1,2,3,0,2 target={targetVersion}");
            }
            finally
            {
                submenu.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (syntheticGame is not null)
                {
                    typeof(NGame).GetProperty(nameof(NGame.Instance))!.SetValue(null, null);
                    syntheticHotkey?.Free();
                    syntheticController?.Free();
                    syntheticInput?.Free();
                    syntheticGame.Free();
                }
            }
        }
        finally
        {
            TestMode.IsOn = prevTestMode;
            AtlasManager.Clear();
            PreloadManager.Cache.UnloadMissedCacheAssets();
            if (_atlasLoader is not null)
            {
                ResourceLoader.RemoveResourceFormatLoader(_atlasLoader);
                _atlasLoader.Dispose();
                _atlasLoader = null;
            }
        }
    }

    private async Task CapturePotionComparisonBoardAsync(List<PotionModel> modPotions, string targetVersion, string captureDir)
    {
        Window rootWindow = GetTree().Root;
        rootWindow.Size = new Vector2I(1920, 1080);

        var board = new ColorRect
        {
            Color = new Color(0.11f, 0.14f, 0.18f, 1f),
            Size = new Vector2(1920, 1080),
        };
        AddChild(board);
        try
        {
            var title = new Label
            {
                Text = $"STS2_Things v2.1.1 Real NPotion & NLabPotionHolder Render ({targetVersion}) - Top: Vanilla + 21 Mod (TopBar 60x60) | Mid: Lab Visible (Class Glow) | Bot: Lab NotSeen",
                Position = new Vector2(36, 20),
            };
            board.AddChild(title);

            var allRow = new List<PotionModel>
            {
                ModelDb.Potion<FirePotion>(),
                ModelDb.Potion<BlockPotion>(),
                ModelDb.Potion<StrengthPotion>(),
            };
            allRow.AddRange(modPotions);

            // Section 1: Real NPotion at 1.0x (60x60) with default dark top-bar outline (2 rows x 12 cols)
            for (int i = 0; i < allRow.Count; i++)
            {
                int col = i % 12;
                int row = i / 12;
                var cell = new Control
                {
                    Position = new Vector2(44 + col * 152, 70 + row * 126),
                    CustomMinimumSize = new Vector2(140, 112),
                };
                board.AddChild(cell);

                NPotion np = NPotion.Create(allRow[i].ToMutable())!;
                np.Position = new Vector2(40, 8);
                np.Scale = Vector2.One * 1.15f;
                cell.AddChild(np);

                var lbl = new Label
                {
                    Text = allRow[i].Id.Entry.Replace("THINGS_", "").ToLowerInvariant(),
                    Position = new Vector2(0, 84),
                    CustomMinimumSize = new Vector2(140, 24),
                    HorizontalAlignment = HorizontalAlignment.Center,
                };
                lbl.AddThemeFontSizeOverride("font_size", 11);
                cell.AddChild(lbl);
            }

            // Section 2: Real NLabPotionHolder (Visible with Character LabOutlineColor)
            var labTitle = new Label
            {
                Text = "Real NLabPotionHolder (ModelVisibility.Visible - Vanilla + Class & Shared Mod Potions):",
                Position = new Vector2(36, 355),
            };
            board.AddChild(labTitle);

            for (int i = 0; i < allRow.Count; i++)
            {
                int col = i % 12;
                int row = i / 12;
                NLabPotionHolder holder = NLabPotionHolder.Create(allRow[i].ToMutable(), ModelVisibility.Visible);
                holder.Position = new Vector2(68 + col * 152, 405 + row * 116);
                holder.Scale = Vector2.One * 1.25f;
                board.AddChild(holder);
            }

            // Section 3: Real NLabPotionHolder (NotSeen silhouette check)
            var unseenTitle = new Label
            {
                Text = "Real NLabPotionHolder (ModelVisibility.NotSeen - Dark Bottle + Half-Transparent White Outline):",
                Position = new Vector2(36, 665),
            };
            board.AddChild(unseenTitle);

            for (int i = 0; i < allRow.Count; i++)
            {
                int col = i % 12;
                int row = i / 12;
                NLabPotionHolder holder = NLabPotionHolder.Create(allRow[i].ToMutable(), ModelVisibility.NotSeen);
                holder.Position = new Vector2(68 + col * 152, 715 + row * 116);
                holder.Scale = Vector2.One * 1.25f;
                board.AddChild(holder);
            }

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Image img = rootWindow.GetTexture().GetImage();
            string outPath = Path.Combine(captureDir, $"potions_compare_{targetVersion}.png");
            img.SavePng(outPath);
            GD.Print($"CAPTURED_POTION_BOARD={outPath}");
        }
        finally
        {
            board.Free();
        }
    }

    private static Assembly? ResolveDependency(AssemblyLoadContext context, AssemblyName name)
    {
        string candidate = Path.Combine(ProjectSettings.GlobalizePath("res://"), ".godot", "mono", "temp", "bin", "Debug", name.Name + ".dll");
        return File.Exists(candidate) ? context.LoadFromAssemblyPath(candidate) : null;
    }

    private static bool PixelsEqual(Texture2D a, Texture2D b)
    {
        using Image? ia = a.GetImage();
        using Image? ib = b.GetImage();
        if (ia == null || ib == null) return false;
        if (ia.GetSize() != ib.GetSize() || ia.GetFormat() != ib.GetFormat()) return false;
        return ia.GetData().AsSpan().SequenceEqual(ib.GetData());
    }

    private static int CountDescendants<T>(Node root) where T : Node
    {
        int count = root is T ? 1 : 0;
        foreach (Node child in root.GetChildren())
            count += CountDescendants<T>(child);
        return count;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    // Only the directory discovery is redirected. Native loading reads the
    // actual manifest, bootstrap and PCK. No user mod or save directory is read.
    private sealed class PackageFileIo(string packageDirectory) : IModManagerFileIo
    {
        private readonly string _package = Path.GetFullPath(packageDirectory);
        private readonly string _virtualRoot = Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "mods");
        private bool IsPackage(string path) => Path.GetFullPath(path).StartsWith(_package + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);
        public string[] GetFilesAt(string path) => path == _package ? Directory.GetFiles(_package) : [];
        public string[] GetDirectoriesAt(string path) => path == _virtualRoot ? [_package] : [];
        public bool FileExists(string path) => IsPackage(path) && File.Exists(path);
        public bool DirectoryExists(string path) => path == _virtualRoot || path == _package;
        public Stream OpenStream(string path, Godot.FileAccess.ModeFlags mode) =>
            IsPackage(path) && mode == Godot.FileAccess.ModeFlags.Read ? File.OpenRead(path) : throw new InvalidOperationException("Unexpected probe file access.");
        public void MakeDirRecursive(string path) => throw new InvalidOperationException("Unexpected probe directory write.");
        public Error CopyFile(string sourcePath, string destinationPath) => throw new InvalidOperationException("Unexpected probe file write.");
    }
}

internal sealed partial class ProbeOverlaySubmenuStack : NSubmenuStack
{
    public override T PushSubmenuType<T>() => throw new NotSupportedException();

    public override T GetSubmenuType<T>() => throw new NotSupportedException();

    public override NSubmenu PushSubmenuType(Type type) => throw new NotSupportedException();

    public override NSubmenu GetSubmenuType(Type type) => throw new NotSupportedException();
}

internal sealed partial class ProbeOverlaySubmenu : NSubmenu
{
    protected override Control? InitialFocusedControl => null;

    public override void _Ready()
    {
    }
}
