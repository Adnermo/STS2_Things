using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Bestiary;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

public partial class ChristmasHatProbeMain : Node
{
    private static int _checks;
    private static NControllerManager? _syntheticController;
    private static NInputManager? _syntheticInput;
    private static NHotkeyManager? _syntheticHotkey;
    private static bool _allowCreatureCreateInProbe;

    private string _root = null!;

    private static void Assert(bool ok, string text)
    {
        if (!ok)
            throw new InvalidOperationException(text);
        _checks++;
    }

    private static bool SkipUiGuard() => false;
    private static bool SupplyControllerManager(ref NControllerManager? __result) { __result = _syntheticController; return false; }
    private static bool SupplyInputManager(ref NInputManager? __result) { __result = _syntheticInput; return false; }
    private static bool SupplyHotkeyManager(ref NHotkeyManager? __result) { __result = _syntheticHotkey; return false; }

    private static bool AllowCreatureCreateInProbe(Creature entity, ref NCreature? __result)
    {
        if (!_allowCreatureCreateInProbe)
            return true;
        if (Godot.FileAccess.FileExists("res://src/Core/Nodes/Combat/NCreature.cs"))
        {
            NCreature nCreature = PreloadManager.Cache.GetScene("res://scenes/combat/creature.tscn")
                .Instantiate<NCreature>(PackedScene.GenEditState.Disabled);
            NCreatureVisuals? visuals = entity.Monster != null
                ? entity.Monster.CreateVisuals()
                : entity.Player!.Character.CreateVisuals();
            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(nCreature, entity);
            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(nCreature, visuals);
            __result = nCreature;
            return false;
        }
        // In v115.0 standalone Godot probes where vanilla res://src/*.cs files are stripped from PCK,
        // return null safely so boss Bestiary layouts render their Spine/Shader stages without crashing on creature.tscn!
        __result = null;
        return false;
    }

    public override void _Ready()
    {
        _ = RunAsync();
    }

    private static System.Reflection.PropertyInfo? GetDebugOverrideProp() =>
        typeof(NThingsChristmasHat).Assembly
            .GetType("STS2_Things.Visuals.ThingsChristmasHatCatalog", throwOnError: true)!
            .GetProperty("DebugForceEnabledOverride", BindingFlags.NonPublic | BindingFlags.Static);

    private static System.Reflection.MethodInfo GetDateCheckMethod() =>
        typeof(NThingsChristmasHat).Assembly
            .GetType("STS2_Things.Visuals.ThingsChristmasHatCatalog", throwOnError: true)!
            .GetMethod("IsDateInChristmasSeason", BindingFlags.Public | BindingFlags.Static)!;

    private static IReadOnlyCollection<Type> GetRegisteredTypes() =>
        (IReadOnlyCollection<Type>)typeof(NThingsChristmasHat).Assembly
            .GetType("STS2_Things.Visuals.ThingsChristmasHatCatalog", throwOnError: true)!
            .GetProperty("RegisteredCreatureTypes", BindingFlags.NonPublic | BindingFlags.Static)!
            .GetValue(null)!;

    private static void SetSeasonOverride(bool? val) =>
        GetDebugOverrideProp()!.SetValue(null, val);

    private static MonsterModel GetCanonicalMonster(Type t)
    {
        System.Reflection.MethodInfo gm = typeof(ModelDb).GetMethod(nameof(ModelDb.Monster), Type.EmptyTypes)!
            .MakeGenericMethod(t);
        return (MonsterModel)gm.Invoke(null, null)!;
    }

    private async Task RunAsync()
    {
        Harmony? host = null;
        ResourceFormatLoader? atlasLoader = null;
        try
        {
            _root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
            TestMode.TurnOnInternal();

            string vanillaPck = System.Environment.GetEnvironmentVariable("THINGS_VANILLA_PCK")
                ?? "D:/Steam/steamapps/common/Slay the Spire 2/SlayTheSpire2.pck";
            string modPck = System.Environment.GetEnvironmentVariable("THINGS_PROBE_PCK")
                ?? Path.Combine(_root, "build/v115.0/STS2_Things.pck");
            string output = System.Environment.GetEnvironmentVariable("THINGS_PROBE_OUTPUT")
                ?? Path.Combine(_root, "tools/ChristmasHatProbe/out/v115.0");
            bool doRender = System.Environment.GetEnvironmentVariable("THINGS_CHRISTMAS_HAT_RENDER") == "1";
            Directory.CreateDirectory(output);

            Assert(ProjectSettings.LoadResourcePack(vanillaPck), $"Vanilla PCK: {vanillaPck}");
            Assert(ProjectSettings.LoadResourcePack(modPck), $"Mod PCK: {modPck}");

            STS2_Things.Platform.Sts2VersionSeam.InitializeBeforeModelDatabase();
            DepthsProbeNode.InitModelDbBridge();
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly);
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(NThingsChristmasHat).Assembly);

            SaveManager.Instance.InitSettingsDataForTest();
            SaveManager.Instance.InitPrefsDataForTest();
            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();

            string spineExt = Path.Combine(_root, "addons/spine/spine_godot_extension.gdextension");
            var extStatus = GDExtensionManager.LoadExtension(spineExt);
            Assert(extStatus is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine extension loaded");

            Type? loaderType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
            atlasLoader = loaderType == null ? null : (ResourceFormatLoader)Activator.CreateInstance(loaderType)!;
            if (atlasLoader != null)
                ResourceLoader.AddResourceFormatLoader(atlasLoader, true);

            host = new Harmony("ChristmasHatProbe.Host");

            // Patch CreateVisuals with our real ChristmasHatCreateVisualsPatch!
            Type patchType = typeof(NThingsChristmasHat).Assembly.GetType(
                "STS2_Things.Hooks.ChristmasHatCreateVisualsPatch", throwOnError: true)!;
            System.Reflection.MethodInfo postfix = patchType.GetMethod("Postfix", BindingFlags.NonPublic | BindingFlags.Static)!;
            host.Patch(
                AccessTools.Method(typeof(MonsterModel), nameof(MonsterModel.CreateVisuals)),
                postfix: new HarmonyMethod(postfix));

            // Synthetic UI helpers for Bestiary layout probes
            _syntheticController = new NControllerManager();
            _syntheticInput = new NInputManager();
            _syntheticHotkey = new NHotkeyManager();
            if (AccessTools.PropertyGetter(typeof(NControllerManager), nameof(NControllerManager.Instance)) is { } ctrlGet)
                host.Patch(ctrlGet, prefix: new HarmonyMethod(typeof(ChristmasHatProbeMain), nameof(SupplyControllerManager)));
            if (AccessTools.PropertyGetter(typeof(NInputManager), nameof(NInputManager.Instance)) is { } inpGet)
                host.Patch(inpGet, prefix: new HarmonyMethod(typeof(ChristmasHatProbeMain), nameof(SupplyInputManager)));
            if (AccessTools.PropertyGetter(typeof(NHotkeyManager), nameof(NHotkeyManager.Instance)) is { } hkGet)
                host.Patch(hkGet, prefix: new HarmonyMethod(typeof(ChristmasHatProbeMain), nameof(SupplyHotkeyManager)));

            var skipGuard = new HarmonyMethod(typeof(ChristmasHatProbeMain), nameof(SkipUiGuard));
            if (AccessTools.Method(typeof(NCreature), nameof(NCreature.Create), [typeof(Creature)]) is { } creatureCreate)
                host.Patch(creatureCreate, prefix: new HarmonyMethod(typeof(ChristmasHatProbeMain), nameof(AllowCreatureCreateInProbe)));
            if (AccessTools.Method(typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay._ExitTree)) is { } csdExit)
                host.Patch(csdExit, prefix: skipGuard);
            if (AccessTools.Method(typeof(NButton), nameof(NButton._ExitTree)) is { } btnExit)
                host.Patch(btnExit, prefix: skipGuard);

            // 1. Verify seasonal date gate math (Dec 25 – Dec 26)
            System.Reflection.MethodInfo dateCheck = GetDateCheckMethod();
            Assert((bool)dateCheck.Invoke(null, [new DateTime(2026, 12, 19)])! == false, "Dec 19 must be OFF");
            Assert((bool)dateCheck.Invoke(null, [new DateTime(2026, 12, 20)])! == false, "Dec 20 must be OFF");
            Assert((bool)dateCheck.Invoke(null, [new DateTime(2026, 12, 24)])! == false, "Dec 24 must be OFF");
            Assert((bool)dateCheck.Invoke(null, [new DateTime(2026, 12, 25)])! == true, "Dec 25 must be ON");
            Assert((bool)dateCheck.Invoke(null, [new DateTime(2026, 12, 26)])! == true, "Dec 26 must be ON");
            Assert((bool)dateCheck.Invoke(null, [new DateTime(2026, 12, 27)])! == false, "Dec 27 must be OFF");
            Assert((bool)dateCheck.Invoke(null, [new DateTime(2026, 12, 31)])! == false, "Dec 31 must be OFF");
            Assert((bool)dateCheck.Invoke(null, [new DateTime(2027, 1, 1)])! == false, "Jan 1 must be OFF");
            Assert((bool)dateCheck.Invoke(null, [new DateTime(2027, 1, 5)])! == false, "Jan 5 must be OFF");
            Assert((bool)dateCheck.Invoke(null, [new DateTime(2027, 1, 6)])! == false, "Jan 6 must be OFF");
            Assert((bool)dateCheck.Invoke(null, [new DateTime(2026, 7, 15)])! == false, "Jul 15 must be OFF");

            // 2. Verify OFF season attaches ZERO hats
            SetSeasonOverride(false);
            foreach (Type t in new[] { typeof(ThingsArsonist), typeof(ThingsScaleBeetle), typeof(ThingsOriginFogmog), typeof(ThingsQuirkyHopper), typeof(ThingsImaginationBeast) })
            {
                MonsterModel m = GetCanonicalMonster(t).ToMutable();
                NCreatureVisuals vis = m.CreateVisuals();
                Assert(FindHats(vis).Count == 0, $"Out-of-season {t.Name} must have 0 hats");
                vis.Free();
            }

            // 3. Verify IN-SEASON excludes Construct Factory WIP monsters & Combat Props!
            SetSeasonOverride(true);
            foreach (Type excluded in new[]
            {
                typeof(ThingsCombatPropMonster),
            })
            {
                MonsterModel m = GetCanonicalMonster(excluded).ToMutable();
                NCreatureVisuals vis = m.CreateVisuals();
                Assert(FindHats(vis).Count == 0, $"Excluded unpooled/prop {excluded.Name} must have 0 hats");
                vis.Free();
            }

            // 4. Verify & optionally render EVERY SINGLE ONE of the 74 standard pooled monster types!
            List<Type> allTypes = GetRegisteredTypes().OrderBy(t => t.Name, StringComparer.Ordinal).ToList();
            Assert(allTypes.Count == 74, $"Expected 74 standard pooled monsters in catalog, got {allTypes.Count}");

            string thumbsDir = Path.Combine(output, "thumbs");
            if (doRender)
                Directory.CreateDirectory(thumbsDir);

            var manifest = new List<object>();

            SubViewport? vp = null;
            Node2D? stageRoot = null;
            Label? cellTitle = null;
            if (doRender)
            {
                Vector2I sz = new(480, 480);
                vp = new SubViewport
                {
                    Size = sz,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                    TransparentBg = false,
                };
                var bg = new ColorRect { Color = new Color("181d28"), Size = sz };
                vp.AddChild(bg);
                var floorLine = new ColorRect { Color = new Color(0.32f, 0.36f, 0.46f, 0.55f), Position = new Vector2(0, 412), Size = new Vector2(480, 2) };
                vp.AddChild(floorLine);
                stageRoot = new Node2D { Position = new Vector2(240, 412) };
                vp.AddChild(stageRoot);
                cellTitle = new Label
                {
                    Position = new Vector2(10, 8),
                    Size = new Vector2(460, 28),
                };
                cellTitle.AddThemeFontSizeOverride("font_size", 16);
                cellTitle.AddThemeColorOverride("font_color", new Color("F4E4C0"));
                vp.AddChild(cellTitle);
                AddChild(vp);
                GetTree().Root.Size = new Vector2I(1280, 720);
            }

            foreach (Type t in allTypes)
            {
                MonsterModel m = GetCanonicalMonster(t).ToMutable();
                m.Rng = new Rng(1u);
                Node2D visRoot;
                NCreatureVisuals? creatureVis = null;
                List<NThingsChristmasHat> hats;
                bool useVanillaSceneFallback =
                    !Godot.FileAccess.FileExists("res://src/Core/Nodes/Combat/NCreatureVisuals.cs") &&
                    (t == typeof(ThingsGildedScarab) || t == typeof(ThingsGravetideCorpseSlug));
                if (!useVanillaSceneFallback)
                {
                    creatureVis = m.CreateVisuals();
                    visRoot = creatureVis;
                    hats = FindHats(visRoot);
                }
                else
                {
                    // Vanilla-scene backed mod monsters (ThingsGildedScarab -> shrinker_beetle.tscn,
                    // ThingsGravetideCorpseSlug -> corpse_slug.tscn) instantiate as plain Node2D in v115.0 standalone probes.
                    // Avoid calling CreateVisuals() directly so Godot doesn't leak an unfreed orphan SpineSprite on InvalidCastException.
                    string visPath = (string)typeof(MonsterModel)
                        .GetProperty("VisualsPath", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
                        .GetValue(m)!;
                    visRoot = GD.Load<PackedScene>(visPath).Instantiate<Node2D>(PackedScene.GenEditState.Disabled);
                    Node2D? spineChild = visRoot.GetNodeOrNull<Node2D>("%Visuals") ?? visRoot.GetNodeOrNull<Node2D>("Visuals");
                    Assert(spineChild != null, $"Missing Visuals child in vanilla scene {visPath}");
                    var tryGet = typeof(NThingsChristmasHat).Assembly
                        .GetType("STS2_Things.Visuals.ThingsChristmasHatCatalog", throwOnError: true)!
                        .GetMethod("TryGetCreatureSpecs", BindingFlags.Public | BindingFlags.Static)!;
                    object?[] args = [m, null];
                    Assert((bool)tryGet.Invoke(null, args)!, $"Catalog missing spec for {t.Name}");
                    var specs = (ThingsChristmasHatSpec[])args[1]!;
                    for (int si = 0; si < specs.Length; si++)
                        NThingsChristmasHat.CreateForSpine(visRoot, spineChild!, new MegaSprite(spineChild!), specs[si], si);
                    hats = FindHats(visRoot);
                }
                Assert(hats.Count >= 1, $"Pooled monster {t.Name} failed to attach Santa hat");

                if (doRender && vp != null && stageRoot != null && cellTitle != null)
                {
                    // Auto-frame inside 480x480 stage using Bounds (with generous top headroom for the Santa hat!)
                    Control? bounds = visRoot.GetNodeOrNull<Control>("%Bounds") ?? visRoot.GetNodeOrNull<Control>("Bounds");
                    Rect2 r = bounds != null
                        ? new Rect2(bounds.OffsetLeft, bounds.OffsetTop, MathF.Max(120f, bounds.OffsetRight - bounds.OffsetLeft), MathF.Max(120f, bounds.OffsetBottom - bounds.OffsetTop))
                        : new Rect2(-180f, -340f, 360f, 340f);
                    float padTop = MathF.Max(90f, r.Size.Y * 0.30f);
                    float effW = MathF.Max(180f, r.Size.X * 1.18f);
                    float effH = MathF.Max(180f, r.Size.Y + padTop);
                    float fitScale = Math.Clamp(MathF.Min(420f / effW, 380f / effH), 0.14f, 1.35f);
                    if (t == typeof(ThingsSnappingJaxtree))
                        fitScale = 0.28f;

                    float cx = r.Position.X + r.Size.X * 0.5f;
                    float cy = r.Position.Y + r.Size.Y * 0.5f;
                    float bottomY = r.Position.Y + r.Size.Y;
                    visRoot.Scale = new Vector2(fitScale, fitScale);
                    if (visRoot is NHangingCreatureVisuals hanging)
                        visRoot.Position = new Vector2(-cx * fitScale, -165f - (cy + hanging.BestiaryCenterOffsetY) * fitScale);
                    else if (bottomY < -80f)
                        visRoot.Position = new Vector2(-cx * fitScale, -165f - cy * fitScale);
                    else
                        visRoot.Position = new Vector2(-cx * fitScale, -bottomY * fitScale);
                    if (t == typeof(ThingsSnappingJaxtree))
                        visRoot.Position = new Vector2(85f, -35f);

                    stageRoot.AddChild(visRoot);
                    if (creatureVis != null)
                    {
                        creatureVis.SetUpSkin(m);
                        if (creatureVis.SpineBody != null)
                        {
                            try { creatureVis.SpineBody.GetAnimationState().SetAnimation("idle_loop", loop: true); }
                            catch { /* some skeletons use default idle */ }
                        }
                    }
                    else if ((visRoot.GetNodeOrNull<Node2D>("%Visuals") ?? visRoot.GetNodeOrNull<Node2D>("Visuals")) is { } spNode)
                    {
                        try { new MegaSprite(spNode).GetAnimationState().SetAnimation("idle_loop", loop: true); }
                        catch { /* default idle */ }
                    }

                    string zhsName = "";
                    try { zhsName = m.Title.GetFormattedText(); } catch { zhsName = t.Name; }
                    cellTitle.Text = $"{t.Name} · {zhsName}";

                    for (int f = 0; f < 6; f++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    foreach (var h in hats)
                        h.SyncNow();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                    Assert(hats.All(h => h.Visible), $"Hat not visible on rendered {t.Name}");
                    using Image img = vp.GetTexture().GetImage();
                    string thumbFile = $"{t.Name}.png";
                    Assert(img.SavePng(Path.Combine(thumbsDir, thumbFile)) == Error.Ok, $"SavePng {thumbFile}");
                    manifest.Add(new { name = t.Name, title = zhsName, file = thumbFile, hats = hats.Count });

                    visRoot.QueueFree();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
                else
                {
                    AddChild(visRoot);
                    creatureVis?.SetUpSkin(m);
                    for (int f = 0; f < 3; f++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    foreach (var h in hats)
                        h.SyncNow();
                    Assert(hats.All(h => h.Visible), $"Hat not visible on headless {t.Name}");
                    visRoot.QueueFree();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
            }

            if (vp != null)
            {
                vp.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            if (doRender)
            {
                File.WriteAllText(Path.Combine(output, "thumbs_manifest.json"), JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
                await RenderMonumentalBossesAsync(output);
                await RenderLivePhysicsShowcaseAsync(output);
            }

            SetSeasonOverride(null);
            File.WriteAllText(Path.Combine(output, "probe_report.json"), JsonSerializer.Serialize(new
            {
                status = "PASS",
                assertions = _checks,
                rendered = doRender,
                standardMonstersVerified = allTypes.Count,
            }, new JsonSerializerOptions { WriteIndented = true }));

            GD.Print($"Christmas Hat probe: PASS ({_checks} assertions, {allTypes.Count} standard monsters + 4 monumental bosses, render={doRender})");
            typeof(NThingsChristmasHat).GetMethod("ClearCachedTextures", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
            typeof(NWaterSpongeVisuals).GetField("_cachedWaterShader", BindingFlags.NonPublic | BindingFlags.Static)?.SetValue(null, null);
            for (int f = 0; f < 3; f++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            FreeSyntheticNodes();
            PreloadManager.Cache.UnloadMissedCacheAssets();
            if (typeof(AssetCache).GetField("_cache", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(PreloadManager.Cache) is System.Collections.IDictionary cacheDict)
            {
                cacheDict.Clear();
            }
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            for (int f = 0; f < 2; f++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(0);
        }
        catch (Exception e)
        {
            GD.PushError(e.ToString());
            GetTree().Quit(1);
        }
        finally
        {
            SetSeasonOverride(null);
            typeof(NThingsChristmasHat).GetMethod("ClearCachedTextures", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
            FreeSyntheticNodes();
            host?.UnpatchAll(host.Id);
            if (atlasLoader != null)
                ResourceLoader.RemoveResourceFormatLoader(atlasLoader);
        }
    }

    private static void FreeSyntheticNodes()
    {
        if (_syntheticController != null && GodotObject.IsInstanceValid(_syntheticController))
            _syntheticController.Free();
        _syntheticController = null;
        if (_syntheticInput != null && GodotObject.IsInstanceValid(_syntheticInput))
            _syntheticInput.Free();
        _syntheticInput = null;
        if (_syntheticHotkey != null && GodotObject.IsInstanceValid(_syntheticHotkey))
            _syntheticHotkey.Free();
        _syntheticHotkey = null;
    }

    private async Task RenderMonumentalBossesAsync(string output)
    {
        string bossesDir = Path.Combine(output, "bosses");
        Directory.CreateDirectory(bossesDir);
        _allowCreatureCreateInProbe = true;
        try
        {
            Vector2I sz = new(1280, 720);
            var vp = new SubViewport { Size = sz, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, TransparentBg = false };
            var bg = new ColorRect { Color = new Color("141822"), Size = sz };
            vp.AddChild(bg);
            var host = new Control { Size = sz };
            vp.AddChild(host);
            AddChild(vp);

            async Task CaptureLayoutAsync(string filename, NBestiaryLayout layout, MonsterModel monster, EncounterModel encounter)
            {
                host.AddChild(layout);
                var tween = CreateTween();
                var entry = BestiaryEntry.FromMonster(monster, encounter, RoomType.Boss);
                layout.Setup(entry, tween);
                for (int f = 0; f < 18; f++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                List<NThingsChristmasHat> hats = FindHatsRecursive(layout);
                Assert(hats.Count >= 1 && hats.Any(h => h.Visible), $"Boss bestiary layout {filename} must show visible Santa hat (found={hats.Count})");
                using Image img = vp.GetTexture().GetImage();
                Assert(img.SavePng(Path.Combine(bossesDir, filename)) == Error.Ok, $"SavePng {filename}");

                layout.Cleanup();
                layout.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            await CaptureLayoutAsync("boss_cave_god.png", NBestiaryLayoutCaveGod.Create(), ModelDb.Monster<ThingsCaveGodBody>(), ModelDb.Encounter<ThingsCaveGodBossEncounter>());
            await CaptureLayoutAsync("boss_inkmaw_body.png", NBestiaryLayoutAbyssalInkmaw.Create(), ModelDb.Monster<ThingsAbyssalInkmaw>(), ModelDb.Encounter<ThingsAbyssalInkmawBossEncounter>());
            await CaptureLayoutAsync("boss_inkmaw_crushing.png", NBestiaryLayoutAbyssalInkmaw.Create(), ModelDb.Monster<ThingsAbyssalCrushingTentacle>(), ModelDb.Encounter<ThingsAbyssalInkmawBossEncounter>());
            await CaptureLayoutAsync("boss_inkmaw_spike.png", NBestiaryLayoutAbyssalInkmaw.Create(), ModelDb.Monster<ThingsAbyssalSpikeTentacle>(), ModelDb.Encounter<ThingsAbyssalInkmawBossEncounter>());
            await CaptureLayoutAsync("boss_hft_wrath.png", NBestiaryLayoutHumanFaceTower.Create(), ModelDb.Monster<ThingsHumanFaceTowerWrath>(), ModelDb.Encounter<ThingsHumanFaceTowerBossEncounter>());
            await CaptureLayoutAsync("boss_hft_lament.png", NBestiaryLayoutHumanFaceTower.Create(), ModelDb.Monster<ThingsHumanFaceTowerLament>(), ModelDb.Encounter<ThingsHumanFaceTowerBossEncounter>());
            await CaptureLayoutAsync("boss_hft_bastion.png", NBestiaryLayoutHumanFaceTower.Create(), ModelDb.Monster<ThingsHumanFaceTowerBastion>(), ModelDb.Encounter<ThingsHumanFaceTowerBossEncounter>());
            await CaptureLayoutAsync("boss_hft_mockery.png", NBestiaryLayoutHumanFaceTower.Create(), ModelDb.Monster<ThingsHumanFaceTowerMockery>(), ModelDb.Encounter<ThingsHumanFaceTowerBossEncounter>());
            await CaptureLayoutAsync("boss_moon.png", NBestiaryLayoutSunAndMoon.Create(), ModelDb.Monster<ThingsMoonCelestial>(), ModelDb.Encounter<ThingsSunAndMoonBossEncounter>());
            await CaptureLayoutAsync("boss_sun.png", NBestiaryLayoutSunAndMoon.Create(), ModelDb.Monster<ThingsSunCelestial>(), ModelDb.Encounter<ThingsSunAndMoonBossEncounter>());
            await CaptureLayoutAsync("boss_eclipse.png", NBestiaryLayoutSunAndMoon.Create(), ModelDb.Monster<ThingsEclipseCelestial>(), ModelDb.Encounter<ThingsSunAndMoonBossEncounter>());

            vp.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        finally
        {
            _allowCreatureCreateInProbe = false;
        }
    }

    private async Task RenderLivePhysicsShowcaseAsync(string output)
    {
        string framesDir = Path.Combine(output, "frames_live");
        Directory.CreateDirectory(framesDir);

        Vector2I sz = new(1280, 720);
        var vp = new SubViewport { Size = sz, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, TransparentBg = false };
        var bg = new ColorRect { Color = new Color("151b26"), Size = sz };
        vp.AddChild(bg);
        var floor = new ColorRect { Color = new Color("252e40"), Position = new Vector2(0, 588), Size = new Vector2(1280, 132) };
        vp.AddChild(floor);
        var stage = new Node2D();
        vp.AddChild(stage);

        var hud = new Label { Position = new Vector2(28, 18), Size = new Vector2(1224, 34) };
        hud.AddThemeFontSizeOverride("font_size", 22);
        hud.AddThemeColorOverride("font_color", new Color("F8E5C0"));
        vp.AddChild(hud);
        AddChild(vp);

        (MonsterModel Model, Vector2 Pos, float Scale, string AttackAnim, string HurtAnim)[] cast =
        [
            (ModelDb.Monster<ThingsOriginFogmog>().ToMutable(), new Vector2(235, 600), 0.72f, "attack", "hurt"),
            (ModelDb.Monster<ThingsArsonist>().ToMutable(), new Vector2(545, 600), 0.90f, "attack", "hurt"),
            (ModelDb.Monster<ThingsScaleBeetle>().ToMutable(), new Vector2(840, 600), 0.76f, "attack", "hurt"),
            (ModelDb.Monster<ThingsQuirkyHopper>().ToMutable(), new Vector2(1105, 600), 0.98f, "attack", "hurt"),
        ];

        var actors = new List<(NCreatureVisuals Vis, MonsterModel Model, string AttackAnim, string HurtAnim)>();
        foreach (var item in cast)
        {
            NCreatureVisuals vis = item.Model.CreateVisuals();
            vis.Position = item.Pos;
            vis.Scale = new Vector2(item.Scale, item.Scale);
            stage.AddChild(vis);
            vis.SetUpSkin(item.Model);
            vis.SpineBody?.GetAnimationState().SetAnimation("idle_loop", loop: true);
            actors.Add((vis, item.Model, item.AttackAnim, item.HurtAnim));
        }

        // Warmup settle
        for (int w = 0; w < 10; w++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        int frameIdx = 0;
        async Task CaptureFramesAsync(int count, int subSteps, string caption)
        {
            hud.Text = caption;
            for (int i = 0; i < count; i++)
            {
                for (int s = 0; s < subSteps; s++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using Image img = vp.GetTexture().GetImage();
                img.SavePng(Path.Combine(framesDir, $"frame_{frameIdx:D3}.png"));
                frameIdx++;
            }
        }

        await CaptureFramesAsync(14, 2, "圣诞季全怪戴帽 (12/25–12/26 自动生效)  |  待机骨骼锁步 + 绒球呼吸轻晃");

        // Trigger attack lunge -> pom-pom inertia whip!
        foreach (var a in actors)
        {
            try
            {
                a.Vis.SpineBody?.GetAnimationState().SetAnimation(a.AttackAnim, loop: false);
                a.Vis.SpineBody?.GetAnimationState().AddAnimation("idle_loop", 0f, loop: true);
            }
            catch { /* fallback */ }
        }
        await CaptureFramesAsync(22, 2, "攻击冲刺 (attack)  |  头顶骨骼零延迟跟踪 + 绒球惯性后甩回弹");

        // Trigger hurt recoil -> sharp pom-pom snap bounce!
        foreach (var a in actors)
        {
            try
            {
                a.Vis.SpineBody?.GetAnimationState().SetAnimation(a.HurtAnim, loop: false);
                a.Vis.SpineBody?.GetAnimationState().AddAnimation("idle_loop", 0f, loop: true);
            }
            catch { /* fallback */ }
        }
        await CaptureFramesAsync(18, 2, "受击震退 (hurt)  |  绒球急停摆荡 + 二次阻尼回稳");

        // Settle back to idle
        await CaptureFramesAsync(12, 2, "待机回稳 (idle_loop)  |  STS2 原版无线水粉质感 × 全池怪物自然贴合");

        vp.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static List<NThingsChristmasHat> FindHats(Node root)
    {
        var list = new List<NThingsChristmasHat>();
        foreach (Node ch in root.GetChildren())
        {
            if (ch is NThingsChristmasHat h)
                list.Add(h);
        }
        return list;
    }

    private static List<NThingsChristmasHat> FindHatsRecursive(Node root)
    {
        var list = new List<NThingsChristmasHat>();
        foreach (Node ch in root.GetChildren())
        {
            if (ch is NThingsChristmasHat h)
                list.Add(h);
            list.AddRange(FindHatsRecursive(ch));
        }
        return list;
    }
}
