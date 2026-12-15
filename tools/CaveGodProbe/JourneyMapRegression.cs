// Comprehensive verification & 1080p native NMapScreen preview renderer for Act 3 “征程” (ThingsJourney):
//   - 9-column x +1-floor ThingsJourneyActMap topology across 20 seeds (SP, MP, BigGameHunter, Save/Load)
//   - Railway Line (row 3 -> terminal RestSite -> Rail Boss “日与月”) vs Corridor (-> Corridor Boss “想象之兽”)
//   - Deterministic Train vs Corridor encounter routing, Corridor cursor isolation, and mid-combat reload stability
//   - Dual-Boss travelability, A10 twin-boss unlock in either order, and ThingsGreedyTomeElite Infinite Library BG
//   - Real native NMapScreen (map_screen.tscn + NMapBg + NNormalMapPoint + NBossMapPoint + NJourneyRailwayLayer + NCrossroadLayer) 1080p captures

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Modifiers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game.PeerInput;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.MapDrawing;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Acts;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Hooks;
using STS2_Things.Map;
using STS2_Things.Map.Journey;
using STS2_Things.Modifiers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static string JourneyMapOutput(string root, string subdir)
    {
        string[] args = OS.GetCmdlineUserArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--journey-map-output")
                return args[i + 1];
        }
        return Path.Combine(root, "build", "journey-map-verify", subdir);
    }

    private static bool SkipHeadlessVoid() => false;
    private static bool ReturnFalseHeadless(ref bool __result) { __result = false; return false; }
    private static MegaCrit.Sts2.Core.Nodes.Screens.Capstones.NCapstoneContainer? DummyCapstone;
    private static bool DummyCapstoneGetter(ref MegaCrit.Sts2.Core.Nodes.Screens.Capstones.NCapstoneContainer? __result)
    {
        __result = DummyCapstone;
        return false;
    }

    private static Harmony ApplyJourneyMapPatches()
    {
        var harmony = new Harmony("Things.JourneyMap.Probe");
        // Apply all Act registration + Journey Map + Crossroad map patches from STS2_Things.dll
        string[] patchTypes =
        [
            "STS2_Things.Hooks.DepthsActCatalogPatch",
            "STS2_Things.Hooks.DepthsEventPool",
            "STS2_Things.Hooks.ThingsJourneyEncounterPoolPatch",
            "STS2_Things.Hooks.ThingsDepthsEncounterPoolPatch",
            "STS2_Things.Hooks.ConfiguredEncounterDrawPatch",
            "STS2_Things.Hooks.ConfiguredActGenerateRoomsBossFallbackPatch",
            "STS2_Things.Hooks.ConfiguredValidateRoomsBossFallbackPatch",
            "STS2_Things.Hooks.ConfiguredRunGenerateRoomsSecondBossFallbackPatch",
            "STS2_Things.Hooks.ConfiguredSingleBossSecondEncounterPatch",
            "STS2_Things.Map.Journey.JourneyActCreateMapPatch",
            "STS2_Things.Map.Journey.JourneyBigGameHunterPatch",
            "STS2_Things.Map.Journey.JourneyGenerateRoomsDoubleBossCapturePatch",
            "STS2_Things.Map.Journey.JourneySetSecondBossCapturePatch",
            "STS2_Things.Map.Journey.JourneyGenerateRoomsPatch",
            "STS2_Things.Map.Journey.JourneyPullNextEncounterPatch",
            "STS2_Things.Map.Journey.JourneyMarkRoomVisitedPatch",
            "STS2_Things.Map.Journey.JourneyPullNextEventPatch",
            "STS2_Things.Map.Journey.JourneyMapTravelabilityPatch",
            "STS2_Things.Map.Journey.JourneyHorizontalRailTravelPatch",
            "STS2_Things.Map.Journey.JourneyRewardsProceedPatch",
            "STS2_Things.Map.Journey.JourneyBossWinTimePatch",
            "STS2_Things.Map.Journey.JourneyWingedBootsDualBossPatch",
            "STS2_Things.Map.Journey.JourneyMapSetMapVisualPatch",
            "STS2_Things.Map.Journey.JourneyNormalMapPointIconPatch",
            "STS2_Things.Map.Journey.JourneyMapPointHoverTipPatch",
            "STS2_Things.Map.Journey.JourneyMapOpenCloseGuardPatch",
            "STS2_Things.Map.CrossroadMapOwnerPatch",
            "STS2_Things.Map.CrossroadMapDisplayPatch",
        ];

        foreach (string typeName in patchTypes)
        {
            Type? t = ImplementationAssembly.GetType(typeName, throwOnError: false);
            if (t != null)
            {
                try
                {
                    harmony.CreateClassProcessor(t).Patch();
                }
                catch (Exception ex)
                {
                    GD.PrintErr($"[JourneyProbe] Patch skipped for {typeName}: {ex.Message}");
                }
            }
        }

        Type? mapLifecycleGuard = ImplementationAssembly.GetType("STS2_Things.Hooks.DefensiveGuards.MapScreenLifecycleGuard", throwOnError: false);
        if (mapLifecycleGuard != null)
        {
            foreach (Type nested in mapLifecycleGuard.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (nested.GetCustomAttributes(typeof(HarmonyPatch), inherit: false).Length == 0)
                    continue;
                try
                {
                    harmony.CreateClassProcessor(nested).Patch();
                }
                catch (Exception ex)
                {
                    GD.PrintErr($"[JourneyProbe] Patch skipped for {nested.FullName}: {ex.Message}");
                }
            }
        }

        // Invalidate ActsByIndex cache so ModelDb.Acts includes ThingsJourney
        MethodInfo? invalidate = ImplementationAssembly.GetType("STS2_Things.Hooks.DepthsActCatalogPatch", false)
            ?.GetMethod("InvalidateActsByIndexCache", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        invalidate?.Invoke(null, null);

        // Guard headless-only UI singletons (NHotkeyManager, NCapstoneContainer, NMapDrawings)
        harmony.Patch(
            AccessTools.PropertyGetter(typeof(NHotkeyManager), nameof(NHotkeyManager.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RoadHotkeyGetter)));
        MethodInfo? capReady = AccessTools.Method(typeof(MegaCrit.Sts2.Core.Nodes.Screens.Capstones.NCapstoneContainer), "_Ready");
        if (capReady != null)
            harmony.Patch(capReady, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipHeadlessVoid)));
        harmony.Patch(
            AccessTools.PropertyGetter(typeof(MegaCrit.Sts2.Core.Nodes.Screens.Capstones.NCapstoneContainer), nameof(MegaCrit.Sts2.Core.Nodes.Screens.Capstones.NCapstoneContainer.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(DummyCapstoneGetter)));
        harmony.Patch(
            AccessTools.Method(typeof(NMapDrawings), nameof(NMapDrawings.GetLocalDrawingMode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RoadDrawingMode)));
        foreach (string mName in new[] { "_Ready", "Initialize", "ClearAllLines", "RepositionBasedOnBackground", "SetDrawingModeLocal", "StopLineLocal" })
        {
            MethodInfo? m = AccessTools.Method(typeof(NMapDrawings), mName);
            if (m != null)
                harmony.Patch(m, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipHeadlessVoid)));
        }
        MethodInfo? isDrawing = AccessTools.Method(typeof(NMapDrawings), "IsDrawing");
        if (isDrawing != null)
            harmony.Patch(isDrawing, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ReturnFalseHeadless)));
        foreach (string btnTypeName in new[]
        {
            "MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapDrawButton",
            "MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapEraseButton",
            "MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapClearButton",
            "MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapShareButton",
        })
        {
            Type? bt = typeof(NMapScreen).Assembly.GetType(btnTypeName, false);
            if (bt != null)
            {
                foreach (string bm in new[] { "_Ready", "Initialize", "OnControllerUpdated" })
                {
                    MethodInfo? m = AccessTools.DeclaredMethod(bt, bm);
                    if (m != null)
                        harmony.Patch(m, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipHeadlessVoid)));
                }
            }
        }
        // Also provide NControllerManager.Instance if queried by NButton/NMapPoint/NBackButton
        Type? ctrlMgrType = typeof(NMapScreen).Assembly.GetType("MegaCrit.Sts2.Core.Nodes.CommonUi.NControllerManager", false);
        if (ctrlMgrType != null)
        {
            MethodInfo? ctrlReady = AccessTools.DeclaredMethod(ctrlMgrType, "_Ready");
            if (ctrlReady != null)
                harmony.Patch(ctrlReady, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipHeadlessVoid)));
            MethodInfo? ctrlInst = AccessTools.PropertyGetter(ctrlMgrType, "Instance");
            if (ctrlInst != null)
                harmony.Patch(ctrlInst, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(DummyControllerManagerGetter)));
        }

        MethodInfo? updateCtrlBtn = AccessTools.DeclaredMethod(typeof(MegaCrit.Sts2.Core.Nodes.GodotExtensions.NButton), "UpdateControllerButton");
        if (updateCtrlBtn != null)
            harmony.Patch(updateCtrlBtn, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipHeadlessVoid)));
        MethodInfo? unregHotkeys = AccessTools.DeclaredMethod(typeof(MegaCrit.Sts2.Core.Nodes.GodotExtensions.NButton), "UnregisterHotkeys");
        if (unregHotkeys != null)
            harmony.Patch(unregHotkeys, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipHeadlessVoid)));
        MethodInfo? updateHotkeyIcon = AccessTools.DeclaredMethod(typeof(NHotkeyIcon), "UpdateInput");
        if (updateHotkeyIcon != null)
            harmony.Patch(updateHotkeyIcon, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipHeadlessVoid)));
        MethodInfo? hotkeyReady = AccessTools.DeclaredMethod(typeof(NHotkeyIcon), "_Ready");
        if (hotkeyReady != null)
            harmony.Patch(hotkeyReady, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipHeadlessVoid)));

        Type? inputMgrType = typeof(NMapScreen).Assembly.GetType("MegaCrit.Sts2.Core.Nodes.CommonUi.NInputManager", false);
        if (inputMgrType != null)
        {
            MethodInfo? inpInst = AccessTools.PropertyGetter(inputMgrType, "Instance");
            if (inpInst != null)
                harmony.Patch(inpInst, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(DummyInputManagerGetter)));
        }
        MethodInfo? updateHotkeyDisp = AccessTools.DeclaredMethod(typeof(NMapScreen), "UpdateHotkeyDisplay");
        if (updateHotkeyDisp != null)
            harmony.Patch(updateHotkeyDisp, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipHeadlessVoid)));

        MethodInfo? initVotes = AccessTools.DeclaredMethod(typeof(NMapScreen), "InitMapVotes");
        if (initVotes != null)
            harmony.Patch(initVotes, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipHeadlessVoid)));
        MethodInfo? mapScreenInst = AccessTools.PropertyGetter(typeof(NMapScreen), nameof(NMapScreen.Instance));
        if (mapScreenInst != null)
            harmony.Patch(mapScreenInst, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActiveMapScreenGetter)));
        MethodInfo? isInputAllowed = AccessTools.DeclaredMethod(typeof(NMapPoint), "IsInputAllowed");
        if (isInputAllowed != null)
            harmony.Patch(isInputAllowed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ReturnFalseHeadless)));
        // Headless Godot CLI lacks the C++ SpineSprite node class used inside boss_map_point.tscn;
        // construct an exact pixel-identical NBossMapPoint with a Node2D SpineSprite placeholder so real NBossMapPoint._Ready() runs cleanly.
        MethodInfo? bossCreate = AccessTools.Method(typeof(NBossMapPoint), nameof(NBossMapPoint.Create));
        if (bossCreate != null)
            harmony.Patch(bossCreate, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(CreateHeadlessBossMapPoint)));
        MethodInfo? validateSpine = AccessTools.Method(
            typeof(NMapScreen).Assembly.GetType("MegaCrit.Sts2.Core.Bindings.MegaSpine.MegaSpineBinding", false),
            "ValidateBoundObject");
        if (validateSpine != null)
            harmony.Patch(validateSpine, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipHeadlessVoid)));

        MethodInfo? circleCreate = AccessTools.Method(typeof(MegaCrit.Sts2.Core.Nodes.Vfx.NMapCircleVfx), nameof(MegaCrit.Sts2.Core.Nodes.Vfx.NMapCircleVfx.Create));
        if (circleCreate != null)
            harmony.Patch(circleCreate, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(CreateHeadlessCircleVfx)));

        return harmony;
    }

    private static bool CreateHeadlessCircleVfx(
        object[] __args,
        ref MegaCrit.Sts2.Core.Nodes.Vfx.NMapCircleVfx? __result)
    {
        IRunState runState = (IRunState)__args[0];
        MapCoord mapCoord = (MapCoord)__args[1];
        var vfx = PreloadManager.Cache.GetScene("res://scenes/vfx/map_circle_vfx.tscn")
            .Instantiate<MegaCrit.Sts2.Core.Nodes.Vfx.NMapCircleVfx>(PackedScene.GenEditState.Disabled);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(MegaCrit.Sts2.Core.Nodes.Vfx.NMapCircleVfx).GetField("_playAnim", flags)?.SetValue(vfx, false);
        typeof(MegaCrit.Sts2.Core.Nodes.Vfx.NMapCircleVfx).GetField("_mapCoord", flags)?.SetValue(vfx, mapCoord);
        typeof(MegaCrit.Sts2.Core.Nodes.Vfx.NMapCircleVfx).GetField("_runState", flags)?.SetValue(vfx, runState);
        if (__args.Length >= 5)
        {
            typeof(MegaCrit.Sts2.Core.Nodes.Vfx.NMapCircleVfx).GetField("_minScale", flags)?.SetValue(vfx, __args[3]);
            typeof(MegaCrit.Sts2.Core.Nodes.Vfx.NMapCircleVfx).GetField("_maxScale", flags)?.SetValue(vfx, __args[4]);
        }
        __result = vfx;
        return false;
    }

    private static bool CreateHeadlessBossMapPoint(
        object[] __args,
        ref NBossMapPoint __result)
    {
        MapPoint point = (MapPoint)__args[0];
        NMapScreen screen = (NMapScreen)__args[1];
        EncounterModel? bossEncounter = __args.OfType<EncounterModel>().FirstOrDefault();
        IRunState runState = __args.OfType<IRunState>().First();
        bossEncounter ??= runState.Act.BossEncounter;
        var node = new NBossMapPoint
        {
            Name = "BossMapPoint",
            AnchorLeft = 0.5f,
            AnchorTop = 0.5f,
            AnchorRight = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = -187f,
            OffsetTop = -153f,
            OffsetRight = 187f,
            OffsetBottom = 153f,
            PivotOffset = new Vector2(187f, 153f),
            FocusMode = Control.FocusModeEnum.All,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        var spriteContainer = new Node2D { Name = "SpriteContainer", Position = new Vector2(187f, 153f) };
        node.AddChild(spriteContainer);
        spriteContainer.Owner = node;
        spriteContainer.UniqueNameInOwner = true;

        var spineStub = new Node2D { Name = "SpineSprite", Position = new Vector2(-187f, -153f), Scale = new Vector2(0.19f, 0.19f) };
        spriteContainer.AddChild(spineStub);
        spineStub.Owner = node;
        spineStub.UniqueNameInOwner = true;

        var img = new TextureRect
        {
            Name = "PlaceholderImage",
            CustomMinimumSize = new Vector2(374f, 350f),
            OffsetLeft = -187f,
            OffsetTop = -175f,
            OffsetRight = 187f,
            OffsetBottom = 175f,
            PivotOffset = new Vector2(187f, 175f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        spriteContainer.AddChild(img);
        img.Owner = node;
        img.UniqueNameInOwner = true;

        var outline = new TextureRect
        {
            Name = "PlaceholderOutline",
            ShowBehindParent = true,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            PivotOffset = new Vector2(187f, 175f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        img.AddChild(outline);
        outline.Owner = node;
        outline.UniqueNameInOwner = true;

        var vote = GD.Load<PackedScene>("res://scenes/ui/multiplayer_vote_container.tscn").Instantiate<Control>();
        vote.Name = "MapPointVoteContainer";
        node.AddChild(vote);
        vote.Owner = node;
        vote.UniqueNameInOwner = true;

        var reticle = GD.Load<PackedScene>("res://scenes/ui/selection_reticle.tscn").Instantiate<Control>();
        reticle.Name = "SelectionReticle";
        node.AddChild(reticle);
        reticle.Owner = node;
        reticle.UniqueNameInOwner = true;

        typeof(NMapPoint).GetProperty(nameof(NMapPoint.Point), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(node, point);
        typeof(NMapPoint).GetField("_screen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(node, screen);
        typeof(NMapPoint).GetField("_runState", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(node, runState);
        typeof(NBossMapPoint).GetField("_act", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(node, runState.Act);
        typeof(NBossMapPoint).GetField("_bossEncounter", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(node, bossEncounter);
        __result = node;
        return false;
    }

    private static NMapScreen? ActiveProbeMapScreen;
    private static bool ActiveMapScreenGetter(ref NMapScreen? __result)
    {
        if (ActiveProbeMapScreen != null && GodotObject.IsInstanceValid(ActiveProbeMapScreen))
        {
            __result = ActiveProbeMapScreen;
            return false;
        }
        return true;
    }

    private static Node? DummyInputManager;
    private static bool DummyInputManagerGetter(ref object? __result)
    {
        if (DummyInputManager == null)
        {
            Type? inputMgrType = typeof(NMapScreen).Assembly.GetType("MegaCrit.Sts2.Core.Nodes.CommonUi.NInputManager", false);
            if (inputMgrType != null)
                DummyInputManager = (Node?)Activator.CreateInstance(inputMgrType);
        }
        __result = DummyInputManager;
        return false;
    }

    private static Node? DummyControllerManager;
    private static bool DummyControllerManagerGetter(ref object? __result)
    {
        if (DummyControllerManager == null)
        {
            Type? ctrlMgrType = typeof(NMapScreen).Assembly.GetType("MegaCrit.Sts2.Core.Nodes.CommonUi.NControllerManager", false);
            if (ctrlMgrType != null)
                DummyControllerManager = (Node?)Activator.CreateInstance(ctrlMgrType);
        }
        __result = DummyControllerManager;
        return false;
    }

    private static void RegisterAtlasLoaderOnce()
    {
        Type? atlasType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
        if (atlasType != null)
        {
            var atlas = (ResourceFormatLoader)Activator.CreateInstance(atlasType)!;
            ResourceLoader.AddResourceFormatLoader(atlas, true);
        }
    }

    private static (RunState run, ThingsJourney journey, ThingsJourneyActMap map) BuildJourneyRun(
        string seed,
        int playerCount,
        int ascension,
        bool replaceTreasureWithElites = false)
    {
        var players = Enumerable.Range(1, playerCount)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToList();
        MegaCrit.Sts2.Core.Context.LocalContext.NetId = 1;

        var acts = new List<ActModel>
        {
            ModelDb.Act<Overgrowth>().ToMutable(),
            ModelDb.Act<Hive>().ToMutable(),
            ModelDb.Act<ThingsJourney>().ToMutable(),
        };

        var ledger = (ThingsCrossroads)ModelDb.Modifier<ThingsCrossroads>().ToMutable();
        var run = ProbeRuntimeApi.CreateForNewRun(players, acts, [], GameMode.Standard, ascension, seed);
        var net = new NetSingleplayerGameService();
        var queue = new MegaCrit.Sts2.Core.GameActions.Multiplayer.ActionQueueSet(run.Players);
        var buffer = new MegaCrit.Sts2.Core.Multiplayer.Game.RunLocationTargetedMessageBuffer(net);
        var sync = new MegaCrit.Sts2.Core.GameActions.Multiplayer.ActionQueueSynchronizer(run, queue, buffer, net);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance, net);
        typeof(RunManager).GetProperty("ActionQueueSynchronizer")!.SetValue(RunManager.Instance, sync);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        // Ensure MapSelectionSynchronizer & FlavorSynchronizer match the current run for NMapScreen._Ready()
        var mapSelProp = typeof(RunManager).GetProperty("MapSelectionSynchronizer");
        if (mapSelProp != null)
        {
            var ctor = mapSelProp.PropertyType.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).FirstOrDefault();
            if (ctor != null)
            {
                var ps = ctor.GetParameters();
                object?[] args = ps.Select<ParameterInfo, object?>(p =>
                    p.ParameterType.IsInstanceOfType(net) ? net :
                    p.ParameterType.IsInstanceOfType(sync) ? sync :
                    p.ParameterType.IsInstanceOfType(run) ? run : null).ToArray();
                mapSelProp.SetValue(RunManager.Instance, ctor.Invoke(args));
            }
        }
        var flavorProp = typeof(RunManager).GetProperty("FlavorSynchronizer");
        if (flavorProp != null)
        {
            var ctor = flavorProp.PropertyType.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).FirstOrDefault();
            if (ctor != null)
            {
                var ps = ctor.GetParameters();
                object?[] args = ps.Select<ParameterInfo, object?>(p =>
                    p.ParameterType.IsInstanceOfType(net) ? net :
                    p.ParameterType.IsInstanceOfType(run) ? run : null).ToArray();
                flavorProp.SetValue(RunManager.Instance, ctor.Invoke(args));
            }
        }

        // Advance to Act 3 (index 2 = ThingsJourney)
        typeof(RunState).GetProperty(nameof(RunState.CurrentActIndex))!.SetValue(run, 2);
        while (run.MapPointHistory.Count <= 2)
        {
            var historyList = (List<List<MegaCrit.Sts2.Core.Runs.History.MapPointHistoryEntry>>)run.MapPointHistory;
            historyList.Add([]);
        }

        var journey = (ThingsJourney)run.Act;
        journey.GenerateRooms(run.Rng.UpFront, UnlockState.all, playerCount > 1);
        var ensureDual = typeof(ThingsJourney).GetMethod("EnsureDualBossesAssigned", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!;
        ensureDual.Invoke(journey, [run.Rng.UpFront]);

        ActMap created = journey.CreateMap(run, replaceTreasureWithElites);
        Assert(created is ThingsJourneyActMap, $"Expected ThingsJourneyActMap for seed {seed}, got {created.GetType().Name}");
        var jmap = (ThingsJourneyActMap)created;
        run.Map = jmap;
        ledger.Bind(run);
        ledger.EnsurePlan(run, jmap, 2);
        return (run, journey, jmap);
    }

    private static void VerifyCorridorAndBossPlanarity(ActMap map, JourneyRailwayPlan plan, string context)
    {
        int rows = map.GetRowCount();
        int topRow = rows - 1;
        for (int row = 1; row < rows; row++)
        {
            var corridorEdges = new List<(int fromCol, int toCol)>();
            var railEdges = new List<(int fromCol, int toCol)>();
            var topBossEdges = new List<(int fromCol, int toCol)>();
            foreach (MapPoint p in map.GetPointsInRow(row))
            {
                foreach (MapPoint child in p.Children)
                {
                    if (child.coord.row != row + 1)
                        continue;

                    if (row == topRow)
                    {
                        topBossEdges.Add((p.coord.col, child.coord.col));
                    }
                    else if (plan.IsRailEdge(p.coord, child.coord))
                    {
                        railEdges.Add((p.coord.col, child.coord.col));
                    }
                    else
                    {
                        corridorEdges.Add((p.coord.col, child.coord.col));
                    }
                }
            }

            AssertNoCrossings(corridorEdges, row, $"{context} Corridor-vs-Corridor");
            AssertNoCrossings(railEdges, row, $"{context} Rail-vs-Rail");
            AssertNoCrossings(topBossEdges, row, $"{context} TopRow-vs-DualBoss");
        }
    }

    private static void AssertNoCrossings(List<(int fromCol, int toCol)> edges, int row, string label)
    {
        for (int i = 0; i < edges.Count; i++)
        {
            for (int j = i + 1; j < edges.Count; j++)
            {
                var a = edges[i];
                var b = edges[j];
                bool crosses = (a.fromCol < b.fromCol && a.toCol > b.toCol)
                            || (a.fromCol > b.fromCol && a.toCol < b.toCol);
                Assert(!crosses, $"[{label}] Edge crossing on row {row}: ({a.fromCol}->{a.toCol}) crosses ({b.fromCol}->{b.toCol})");
            }
        }
    }

    private static void VerifyStrictDagNoCycles(ActMap map, string context)
    {
        var allPoints = new List<MapPoint> { map.StartingMapPoint, map.BossMapPoint };
        if (map.SecondBossMapPoint != null)
            allPoints.Add(map.SecondBossMapPoint);
        allPoints.AddRange(map.GetAllMapPoints());

        // 0 = unvisited, 1 = visiting (on active DFS stack), 2 = finished
        var color = new Dictionary<MapCoord, int>(allPoints.Count);

        void Dfs(MapPoint node)
        {
            color[node.coord] = 1;
            foreach (MapPoint child in node.Children)
            {
                int state = color.TryGetValue(child.coord, out int c) ? c : 0;
                Assert(state != 1, $"[{context}] Directed cycle detected via edge {node.coord} -> {child.coord}!");
                if (state == 0)
                    Dfs(child);
            }
            color[node.coord] = 2;
        }

        foreach (MapPoint pt in allPoints)
        {
            if (!color.ContainsKey(pt.coord))
                Dfs(pt);
        }
    }

    private static void AssertRailwayPlansEqual(JourneyRailwayPlan expected, JourneyRailwayPlan? actual, string context)
    {
        Assert(actual != null, $"[{context}] JourneyRailwayPlan was null");
        Assert(actual!.RailBossCoord == expected.RailBossCoord && actual.CorridorBossCoord == expected.CorridorBossCoord,
            $"[{context}] Dual boss coords diverged!");
        Assert(actual.StationCoords.SequenceEqual(expected.StationCoords),
            $"[{context}] Mainline StationCoords diverged!");
        Assert(actual.StationSet.SetEquals(expected.StationSet),
            $"[{context}] Multi-branch StationSet diverged!");
        Assert(actual.RailEdges.SetEquals(expected.RailEdges),
            $"[{context}] Multi-branch RailEdges (including horizontal edges) diverged!");
        Assert(actual.JunctionSet.SetEquals(expected.JunctionSet),
            $"[{context}] JunctionSet diverged!");
        Assert(actual.Branches.Count == expected.Branches.Count,
            $"[{context}] Branch count diverged: expected {expected.Branches.Count}, got {actual.Branches.Count}");
        for (int b = 0; b < expected.Branches.Count; b++)
        {
            JourneyRailBranch eb = expected.Branches[b];
            JourneyRailBranch ab = actual.Branches[b];
            Assert(ab.EntryEdgeSide == eb.EntryEdgeSide && ab.ConnectsToRailBoss == eb.ConnectsToRailBoss,
                $"[{context}] Branch[{b}] metadata diverged!");
            Assert(ab.Nodes.SequenceEqual(eb.Nodes),
                $"[{context}] Branch[{b}] node sequence diverged!");
        }
    }

    private static HashSet<MapCoord> ComputeReachableFromStart(ActMap map)
    {
        var visited = new HashSet<MapCoord>();
        var queue = new Queue<MapPoint>();
        queue.Enqueue(map.StartingMapPoint);
        visited.Add(map.StartingMapPoint.coord);
        while (queue.Count > 0)
        {
            MapPoint cur = queue.Dequeue();
            foreach (MapPoint child in cur.Children)
            {
                if (visited.Add(child.coord))
                    queue.Enqueue(child);
            }
        }
        return visited;
    }

    private static NMapScreen MountRealMapScreen(SubViewport viewport, RunState run, ActMap map)
    {
        // Preload Act map backgrounds and boss icons into PreloadManager.Cache
        foreach (string path in run.Act.AssetPaths)
        {
            if (ResourceLoader.Exists(path))
            {
                var res = ResourceLoader.Load(path);
                if (res != null)
                {
                    // Ensure AssetCache holds it if LoadActAssets didn't run under TestMode
                    var dictField = typeof(AssetCache).GetField("_cache", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (dictField?.GetValue(PreloadManager.Cache) is System.Collections.IDictionary dict && !dict.Contains(path))
                    {
                        dict[path] = res;
                    }
                }
            }
        }

        // Also cache map_dot, normal_map_point, circle VFX, boss icons, ancient icons
        string[] extraPaths =
        [
            "res://scenes/ui/map_dot.tscn",
            "res://scenes/vfx/map_circle_vfx.tscn",
            "res://images/atlases/compressed_atlas.sprites/map_circle_0.tres",
            "res://images/atlases/compressed_atlas.sprites/map_circle_1.tres",
            "res://images/atlases/compressed_atlas.sprites/map_circle_2.tres",
            "res://images/atlases/compressed_atlas.sprites/map_circle_3.tres",
            "res://images/atlases/compressed_atlas.sprites/map_circle_4.tres",
            "res://images/map/sun_and_moon_boss_icon.png",
            "res://images/map/sun_and_moon_boss_icon_outline.png",
            "res://images/map/imagination_beast_boss_icon.png",
            "res://images/map/imagination_beast_boss_icon_outline.png",
            "res://images/packed/map/map_bgs/things_journey/map_top_things_journey.png",
            "res://images/packed/map/map_bgs/things_journey/map_middle_things_journey.png",
            "res://images/packed/map/map_bgs/things_journey/map_bottom_things_journey.png",
        ];
        foreach (string p in extraPaths)
        {
            if (ResourceLoader.Exists(p))
            {
                var res = ResourceLoader.Load(p);
                var dictField = typeof(AssetCache).GetField("_cache", BindingFlags.Instance | BindingFlags.NonPublic);
                if (res != null && dictField?.GetValue(PreloadManager.Cache) is System.Collections.IDictionary dict && !dict.Contains(p))
                    dict[p] = res;
            }
        }

        PackedScene mapScene = GD.Load<PackedScene>("res://scenes/screens/map/map_screen.tscn");
        var screen = mapScene.Instantiate<NMapScreen>();
        ActiveProbeMapScreen = screen;
        screen.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        viewport.AddChild(screen);

        // Disable NMapScreen._Process so UpdateScrollPosition never touches NGame.Instance in headless probe
        screen.SetProcess(false);
        screen.Visible = true;
        typeof(NMapScreen).GetProperty(nameof(NMapScreen.IsOpen))!.SetValue(screen, true);
        typeof(NMapScreen).GetProperty(nameof(NMapScreen.IsTravelEnabled))!.SetValue(screen, true);

        screen.Initialize(run);
        screen.SetMap(map, run.Rng.Seed, clearDrawings: true);

        // Force NMapBg to load textures immediately
        var mapBg = screen.GetNodeOrNull<NMapBg>("TheMap/MapBg");
        if (mapBg != null)
        {
            mapBg.Visible = false;
            mapBg.Visible = true;
        }

        // Hide the dark dim backstop/drawings bar if needed, keep Legend visible
        var backstop = screen.GetNodeOrNull<Control>("Backstop");
        if (backstop != null)
            backstop.Modulate = new Color(0.08f, 0.07f, 0.09f, 1.0f);

        return screen;
    }

    private async Task VerifyJourneyMap()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = JourneyMapOutput(root, "verify");
        Directory.CreateDirectory(output);

        RegisterAtlasLoaderOnce();
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();

        var harmony = ApplyJourneyMapPatches();
        RoadHotkeys = new NHotkeyManager();
        AddChild(RoadHotkeys);
        DummyCapstone = new MegaCrit.Sts2.Core.Nodes.Screens.Capstones.NCapstoneContainer();
        AddChild(DummyCapstone);

        try
        {
            // 1. Act 3 registration & required scenes check
            Assert(ModelDb.Acts.Any(a => a is ThingsJourney), "ModelDb.Acts must contain ThingsJourney");
            var canonicalJourney = ModelDb.Act<ThingsJourney>();
            Assert(canonicalJourney.Index == 2, $"ThingsJourney.Index expected 2, got {canonicalJourney.Index}");
            Assert(!canonicalJourney.IsDefault, "ThingsJourney.IsDefault must be false");
            Assert(canonicalJourney.GetNumberOfRooms(false) == 14 && canonicalJourney.GetNumberOfRooms(true) == 13, "SP/MP room counts mismatch (expected 14 SP / 13 MP)");
            Assert(canonicalJourney.GetNumberOfFloors(false) == 16, "SP floor count should be 16");

            // Rest site scene check (must instantiate and expose %RestSiteLighting)
            Assert(ResourceLoader.Exists(canonicalJourney.RestSiteBackgroundPath), $"Missing {canonicalJourney.RestSiteBackgroundPath}");
            var restScene = GD.Load<PackedScene>(canonicalJourney.RestSiteBackgroundPath).Instantiate<Control>();
            Assert(restScene != null, "things_journey_rest_site.tscn failed to instantiate");
            Assert(restScene!.GetNodeOrNull("%RestSiteLighting") != null, "things_journey_rest_site.tscn missing %RestSiteLighting");
            restScene.QueueFree();

            // Fallback act background scene check
            Assert(ResourceLoader.Exists(canonicalJourney.BackgroundScenePath), $"Missing {canonicalJourney.BackgroundScenePath}");
            var actBgScene = GD.Load<PackedScene>(canonicalJourney.BackgroundScenePath).Instantiate<Control>();
            Assert(actBgScene is NJourneyCorridorBackground, "things_journey_background.tscn must use NJourneyCorridorBackground");
            actBgScene.QueueFree();

            // Greedy Tome Infinite Library background check
            var greedyTome = (ThingsGreedyTomeElite)ModelDb.Encounter<ThingsGreedyTomeElite>().ToMutable();
            string greedyBgPath = "res://scenes/backgrounds/things_greedy_tome_elite/things_greedy_tome_elite_background.tscn";
            Assert(ResourceLoader.Exists(greedyBgPath), $"Missing {greedyBgPath}");
            var greedyBg = GD.Load<PackedScene>(greedyBgPath).Instantiate<Control>();
            Assert(greedyBg is NJourneyLibraryBackground, "GreedyTome background must use NJourneyLibraryBackground");
            greedyBg.QueueFree();
            GD.Print("[JourneyVerify] 1/5 Act registration, RestSite, Act BG & GreedyTome Library BG: PASS");

            // 2. 20-seed SP + MP + Save/Load + BigGameHunter topology & invariant stress test
            int leftRailCount = 0;
            int rightRailCount = 0;
            int sumTotalNodes = 0, sumInteriorNodes = 0, sumRestInterior = 0, sumUnknown = 0, sumMonster = 0, sumTreasure = 0, sumElite = 0, sumShop = 0;
            for (int i = 0; i < 20; i++)
            {
                bool isMp = i % 4 == 3;
                string seed = $"JOURNEY_RAIL_{i:D2}_V1";
                var (run, journey, map) = BuildJourneyRun(seed, isMp ? 2 : 1, ascension: 0);

                Assert(map.GetColumnCount() == 9, $"[{seed}] Expected 9 cols, got {map.GetColumnCount()}");
                int expectedRows = isMp ? 14 : 15;
                Assert(map.GetRowCount() == expectedRows, $"[{seed}] Expected {expectedRows} rows, got {map.GetRowCount()}");
                Assert(map.SecondBossMapPoint != null, $"[{seed}] SecondBossMapPoint must exist");
                Assert(map.BossMapPoint.coord.row == expectedRows && map.SecondBossMapPoint!.coord.row == expectedRows,
                    $"[{seed}] Dual bosses must share row {expectedRows}");
                Assert(map.BossMapPoint.coord.col != map.SecondBossMapPoint!.coord.col, $"[{seed}] Dual bosses must be side-by-side");
                Assert(journey.BossEncounter is ThingsImaginationBeastBossEncounter, $"[{seed}] BossEncounter should be Corridor Boss");
                Assert(journey.SecondBossEncounter is ThingsSunAndMoonBossEncounter, $"[{seed}] SecondBossEncounter should be Rail Boss");

                var plan = JourneyRailwayPlan.Resolve(run, map);
                Assert(plan != null, $"[{seed}] JourneyRailwayPlan.Resolve returned null");
                Assert(plan!.StartRow == 3, $"[{seed}] StartRow expected 3, got {plan.StartRow}");
                Assert(plan.Branches.Count >= 3, $"[{seed}] Expected >=3 railway branches (Mainline + Cross-Express + Switch Loop), got {plan.Branches.Count}");
                Assert(plan.Branches.Count(b => b.ConnectsToRailBoss) == 1, $"[{seed}] Expected exactly 1 mainline branch connecting to Rail Boss");
                Assert(plan.Branches.Any(b => b.EntryEdgeSide == -plan.EntryEdgeSide), $"[{seed}] Missing opposite-margin Cross-Express branch!");
                Assert(plan.Branches.Any(b => b.EntryEdgeSide == 0), $"[{seed}] Missing internal Upper Switch Loop branch!");
                Assert(plan.JunctionSet.Count >= 2, $"[{seed}] Expected >=2 Grand Junction stations, got {plan.JunctionSet.Count}");
                Assert(plan.StationCoords.Count > expectedRows - 3, $"[{seed}] Mainline expected horizontal stretches (> {expectedRows - 3} stations), got {plan.StationCoords.Count}");
                Assert(plan.StationCoords[0].row == 3 && plan.StationCoords[^1].row == expectedRows - 1, $"[{seed}] Mainline row span mismatch");

                if (plan.RailBossCoord.col < plan.CorridorBossCoord.col) leftRailCount++;
                else rightRailCount++;

                // Check every branch's consecutive rail links exist on map & in RailEdges
                foreach (JourneyRailBranch branch in plan.Branches)
                {
                    Assert(branch.Nodes.Count >= 3, $"[{seed}] Railway branch too short: {branch.Nodes.Count}");
                    for (int s = 0; s < branch.Nodes.Count - 1; s++)
                    {
                        MapPoint? a = map.GetPoint(branch.Nodes[s]);
                        MapPoint? b = map.GetPoint(branch.Nodes[s + 1]);
                        Assert(a != null && b != null, $"[{seed}] Missing branch station on grid");
                        Assert(a!.Children.Contains(b!), $"[{seed}] Broken rail link {a.coord} -> {b!.coord}");
                        Assert(plan.IsRailEdge(a.coord, b.coord), $"[{seed}] Missing rail edge {a.coord} -> {b.coord} in RailEdges");
                    }
                }

                // Verify genuine horizontal railway segments & strict row/direction invariants
                int topRow = expectedRows - 1;
                int midTreasureRow = expectedRows - 7;
                int lateTreasureRow = topRow - 1;
                var horizEdges = plan.RailEdges.Where(e => e.From.row == e.To.row).ToList();
                Assert(horizEdges.Count > 0, $"[{seed}] Expected horizontal railway edges on every seed!");
                foreach (var he in horizEdges)
                {
                    Assert(plan.IsHorizontalRailEdge(he.From, he.To), $"[{seed}] IsHorizontalRailEdge returned false for {he.From}->{he.To}");
                    Assert(Math.Abs(he.To.col - he.From.col) == 1, $"[{seed}] Non-adjacent horizontal rail edge {he.From}->{he.To}");
                    Assert(he.From.row != 1 && he.From.row != 2 && he.From.row != topRow &&
                           he.From.row != midTreasureRow && he.From.row != lateTreasureRow && he.From.row != topRow - 7,
                        $"[{seed}] Horizontal rail edge on forbidden row {he.From.row}");
                }

                // Dual Treasure rows: both midTreasureRow and lateTreasureRow must be fixed Treasure rows
                var midTreasurePts = map.GetPointsInRow(midTreasureRow).ToList();
                var lateTreasurePts = map.GetPointsInRow(lateTreasureRow).ToList();
                Assert(midTreasurePts.Count > 0 && midTreasurePts.All(p => p.PointType == MapPointType.Treasure && !p.CanBeModified),
                    $"[{seed}] midTreasureRow ({midTreasureRow}) must be all fixed Treasure points");
                Assert(lateTreasurePts.Count > 0 && lateTreasurePts.All(p => p.PointType == MapPointType.Treasure && !p.CanBeModified),
                    $"[{seed}] lateTreasureRow ({lateTreasureRow}) must be all fixed Treasure points");

                var allPts = map.GetAllMapPoints().ToList();
                int interiorRest = allPts.Count(p => p.CanBeModified && p.PointType == MapPointType.RestSite);
                int interiorUnknown = allPts.Count(p => p.CanBeModified && p.PointType == MapPointType.Unknown);
                int totalMonster = allPts.Count(p => p.PointType == MapPointType.Monster);
                int totalTreasure = allPts.Count(p => p.PointType == MapPointType.Treasure);
                int totalElite = allPts.Count(p => p.PointType == MapPointType.Elite);
                int totalShop = allPts.Count(p => p.PointType == MapPointType.Shop);
                sumTotalNodes += allPts.Count;
                sumInteriorNodes += allPts.Count(p => p.CanBeModified);
                sumRestInterior += interiorRest;
                sumUnknown += interiorUnknown;
                sumMonster += totalMonster;
                sumTreasure += totalTreasure;
                sumElite += totalElite;
                sumShop += totalShop;
                Assert(interiorRest >= 10, $"[{seed}] Expected boosted interior RestSites >= 10, got {interiorRest}");
                Assert(interiorUnknown >= 18, $"[{seed}] Expected boosted interior Unknowns >= 18, got {interiorUnknown}");
                foreach (var rowGroup in horizEdges.GroupBy(e => e.From.row))
                {
                    var dirs = rowGroup.Select(e => Math.Sign(e.To.col - e.From.col)).Distinct().ToList();
                    Assert(dirs.Count == 1, $"[{seed}] Row {rowGroup.Key} has opposite-direction horizontal rail edges!");
                    Assert(rowGroup.Count() <= 2, $"[{seed}] Row {rowGroup.Key} exceeds max 2 horizontal hops ({rowGroup.Count()})");
                }

                // Wide horizontal spread across the 9 columns (both total network AND mainline alone)
                int minRailCol = plan.StationSet.Min(c => c.col);
                int maxRailCol = plan.StationSet.Max(c => c.col);
                Assert(maxRailCol - minRailCol >= 5, $"[{seed}] Railway col span too narrow: {minRailCol}..{maxRailCol}");
                int minMainCol = plan.StationCoords.Min(c => c.col);
                int maxMainCol = plan.StationCoords.Max(c => c.col);
                Assert(maxMainCol - minMainCol >= 5, $"[{seed}] Mainline col span too narrow: {minMainCol}..{maxMainCol}");

                // Node budget balance: railway stations ~17..24, Corridor nodes >= 55% of grid
                int totalGridNodes = map.GetAllMapPoints().Count();
                int railNodeCount = plan.StationSet.Count;
                int corridorNodeCount = totalGridNodes - railNodeCount;
                Assert(railNodeCount >= 16 && railNodeCount <= 26,
                    $"[{seed}] Railway station budget out of range: {railNodeCount} (total={totalGridNodes})");
                Assert(corridorNodeCount * 100 >= totalGridNodes * 55,
                    $"[{seed}] Corridor node share < 55%: {corridorNodeCount}/{totalGridNodes} ({corridorNodeCount * 100.0 / totalGridNodes:F1}%)");

                // Strict top-row boss split
                MapCoord terminalCoord = plan.StationCoords[^1];
                int corridorRestCount = 0;
                foreach (MapPoint topPt in map.GetPointsInRow(topRow))
                {
                    Assert(topPt.PointType == MapPointType.RestSite, $"[{seed}] Top row {topPt.coord} must be RestSite");
                    if (topPt.coord == terminalCoord)
                    {
                        Assert(topPt.Children.Count == 1 && topPt.Children.Contains(map.SecondBossMapPoint),
                            $"[{seed}] Rail terminal {topPt.coord} must connect ONLY to Rail Boss");
                    }
                    else
                    {
                        corridorRestCount++;
                        Assert(topPt.Children.Count == 1 && topPt.Children.Contains(map.BossMapPoint),
                            $"[{seed}] Corridor RestSite {topPt.coord} must connect ONLY to Corridor Boss");
                    }
                }
                Assert(corridorRestCount >= 2, $"[{seed}] Expected >=2 Corridor RestSites on top row, got {corridorRestCount}");

                // Strict DAG (zero cycles), Corridor-vs-Corridor & TopRow-vs-Boss planarity, and full reachability
                VerifyStrictDagNoCycles(map, seed);
                VerifyCorridorAndBossPlanarity(map, plan, seed);
                var reachable = ComputeReachableFromStart(map);
                Assert(reachable.Contains(map.BossMapPoint.coord), $"[{seed}] Corridor Boss unreachable!");
                Assert(reachable.Contains(map.SecondBossMapPoint.coord), $"[{seed}] Rail Boss unreachable!");
                foreach (JourneyRailBranch branch in plan.Branches)
                {
                    if (branch.EntryEdgeSide != 0)
                        Assert(reachable.Contains(branch.Nodes[0]), $"[{seed}] Border-entry rail station {branch.Nodes[0]} unreachable!");
                }

                int railMonsterCount = plan.StationSet.Count(c => map.GetPoint(c)?.PointType == MapPointType.Monster);
                Assert(railMonsterCount >= 4, $"[{seed}] Expected >=4 Monster stations across rail network, got {railMonsterCount}");

                // CrossroadPlan must NEVER overlap a horizontal railway edge (or any direct existing edge)
                var crossroads = CrossroadPlan.Generate(map, run.Rng.Seed, 2);
                foreach (CrossroadRecord road in crossroads)
                {
                    Assert(!plan.IsHorizontalRailEdge(road.A, road.B) && !plan.IsHorizontalRailEdge(road.B, road.A),
                        $"[{seed}] Crossroad {road.A}<->{road.B} overlapped a horizontal railway edge!");
                    MapPoint ptA = map.GetPoint(road.A)!;
                    MapPoint ptB = map.GetPoint(road.B)!;
                    Assert(!ptA.Children.Contains(ptB) && !ptB.Children.Contains(ptA),
                        $"[{seed}] Crossroad {road.A}<->{road.B} overlapped an existing direct map edge!");
                }

                // SerializableActMap -> SavedActMap roundtrip must preserve EVERY branch, junction, and horizontal edge!
                var serialized = SerializableActMap.FromActMap(map);
                var savedMap = new SavedActMap(serialized);
                run.Map = savedMap;
                var restoredPlan = JourneyRailwayPlan.Resolve(run, savedMap);
                AssertRailwayPlansEqual(plan, restoredPlan, $"{seed} SavedActMap");
                Assert(restoredPlan != null && !restoredPlan.IsTopologyFallback,
                    $"[{seed}] unmutated SavedActMap should resolve via deterministic replay, not topology fallback");
                // A baked paid road and a native rail can both be horizontal on the saved map.
                foreach (var paid in crossroads.Take(1))
                {
                    var from = i % 2 == 0 ? paid.A : paid.B;
                    var to = i % 2 == 0 ? paid.B : paid.A;
                    var copy = new SavedActMap(serialized);
                    copy.GetPoint(from)!.AddChildPoint(copy.GetPoint(to)!);
                    var ledger = (ThingsCrossroads)ModelDb.Modifier<ThingsCrossroads>().ToMutable();
                    var restored = ledger.EnsurePlan(run, copy, 2)!;
                    Assert(restored.Roads.Any(r => r.Touches(from) && r.Touches(to) && r.FromColumn == from.col),
                        $"[{seed}] paid side road disappeared on a saved railway map");
                    Assert(restored.Roads.All(r => !plan.IsRailEdge(r.A, r.B) && !plan.IsRailEdge(r.B, r.A)),
                        $"[{seed}] native rail entered the purchase ledger");
                }
                // Mutating a railway forward edge (like ThingsTidalSmugglerTunnel sealing a track) forces Strategy 2 fallback;
                // missing secondary branch horizontal rail edges must NOT leak into the Crossroad purchase ledger.
                if (i < 2)
                {
                    var forwardRail = plan.RailEdges.FirstOrDefault(e => e.To.row > e.From.row && e.To != plan.RailBossCoord);
                    if (forwardRail != default)
                    {
                        var mutated = new SavedActMap(serialized);
                        MapPoint? parentPt = mutated.GetPoint(forwardRail.From);
                        MapPoint? childPt = mutated.GetPoint(forwardRail.To);
                        if (parentPt != null && childPt != null && parentPt.Children.Contains(childPt))
                        {
                            parentPt.RemoveChildPoint(childPt);
                            run.Map = mutated;
                            var fallbackPlan = JourneyRailwayPlan.Resolve(run, mutated);
                            Assert(fallbackPlan == null || fallbackPlan.IsTopologyFallback,
                                $"[{seed}] broken railway map must mark IsTopologyFallback");
                            var fallbackLedger = (ThingsCrossroads)ModelDb.Modifier<ThingsCrossroads>().ToMutable();
                            var fallbackRestored = fallbackLedger.EnsurePlan(run, mutated, 2)!;
                            Assert(fallbackRestored.Roads.All(r => !plan.IsRailEdge(r.A, r.B) && !plan.IsRailEdge(r.B, r.A)),
                                $"[{seed}] topology fallback leaked secondary native rail edge into Crossroad purchase ledger");
                            run.Map = savedMap;
                        }
                    }
                }

                // ReplaceTreasureWithElites test on first 2 seeds (Warden Ascension replaces BOTH Treasure rows with Elites)
                if (i < 2)
                {
                    var (_, _, eliteReplacedMap) = BuildJourneyRun(seed, isMp ? 2 : 1, ascension: 0, replaceTreasureWithElites: true);
                    Assert(eliteReplacedMap.GetPointsInRow(midTreasureRow).All(p => p.PointType == MapPointType.Elite && !p.CanBeModified),
                        $"[{seed}] replaceTreasureWithElites must replace midTreasureRow with fixed Elites");
                    Assert(eliteReplacedMap.GetPointsInRow(lateTreasureRow).All(p => p.PointType == MapPointType.Elite && !p.CanBeModified),
                        $"[{seed}] replaceTreasureWithElites must replace lateTreasureRow with fixed Elites");
                }

                // BigGameHunter test on first 2 seeds
                if (i < 2)
                {
                    run.Map = map;
                    var bgh = (BigGameHunter)ModelDb.Modifier<BigGameHunter>().ToMutable();
                    ActMap bghMap = bgh.ModifyGeneratedMap(run, map, 2);
                    Assert(bghMap is ThingsJourneyActMap, $"[{seed}] BigGameHunter broke ThingsJourneyActMap");
                    var bghPlan = JourneyRailwayPlan.Resolve(run, bghMap);
                    AssertRailwayPlansEqual(plan, bghPlan, $"{seed} BigGameHunter");
                    var bghSaved = new SavedActMap(SerializableActMap.FromActMap(bghMap));
                    var bghRestored = JourneyRailwayPlan.Resolve(run, bghSaved);
                    AssertRailwayPlansEqual(plan, bghRestored, $"{seed} BigGameHunter SavedActMap");
                }
            }
            Assert(leftRailCount > 0 && rightRailCount > 0, $"Expected both left & right rail layouts across 20 seeds (L={leftRailCount}, R={rightRailCount})");
            GD.Print($"[JourneyVerify] 20-seed avg distribution: total={sumTotalNodes / 20.0:F1}, interior={sumInteriorNodes / 20.0:F1}, rest(int)={sumRestInterior / 20.0:F1}, unknown={sumUnknown / 20.0:F1}, treasure={sumTreasure / 20.0:F1}, elite={sumElite / 20.0:F1}, shop={sumShop / 20.0:F1}, monster(all)={sumMonster / 20.0:F1} ({sumMonster * 100.0 / sumTotalNodes:F1}%)");
            GD.Print($"[JourneyVerify] 2/5 20-seed 9-col crisscrossing 3-branch railway, DAG, planarity, Crossroads, SavedActMap & BigGameHunter (L={leftRailCount}, R={rightRailCount}): PASS");

            // 3. Encounter routing: Corridor vs Train, cursor isolation, mid-combat reload stability, and Dual-Boss dispatch
            {
                var (run, journey, map) = BuildJourneyRun("JOURNEY_ROUTE_TEST", 1, ascension: 0);
                var plan = JourneyRailwayPlan.Resolve(run, map)!;
                var trainNormalIds = ThingsJourney.AllTrainRegularEncounters.Select(e => e.Id).ToHashSet();

                // Row 1 Weak (always Corridor)
                MapPoint row1 = map.GetPointsInRow(1).First();
                run.AddVisitedMapCoord(row1.coord);
                EncounterModel weakEnc = journey.PullNextEncounter(RoomType.Monster);
                Assert(!trainNormalIds.Contains(weakEnc.Id), $"Row 1 weak rolled Train encounter: {weakEnc.Id}");
                Assert(ThingsJourney.AllCorridorWeakEncounters.Any(e => e.Id == weakEnc.Id), $"Row 1 expected Corridor Weak, got {weakEnc.Id}");
                journey.MarkRoomVisited(RoomType.Monster);
                run.AppendToMapPointHistory(row1.PointType, RoomType.Monster, weakEnc.Id);

                // Row 2 second weak
                MapPoint row2 = map.GetPointsInRow(2).First();
                run.AddVisitedMapCoord(row2.coord);
                EncounterModel weak2 = journey.PullNextEncounter(RoomType.Monster);
                Assert(!trainNormalIds.Contains(weak2.Id), $"Row 2 weak rolled Train encounter: {weak2.Id}");
                journey.MarkRoomVisited(RoomType.Monster);
                run.AppendToMapPointHistory(row2.PointType, RoomType.Monster, weak2.Id);

                var roomsProp = typeof(ThingsJourney).GetProperty("Rooms", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!;
                RoomSet journeyRooms = (RoomSet)roomsProp.GetValue(journey)!;
                int corridorCursorBefore = journeyRooms.normalEncountersVisited;
                Assert(corridorCursorBefore == 2, $"Expected Corridor cursor == 2 after 2 weaks, got {corridorCursorBefore}");

                // Enter 3 Railway Station Monster encounters -> MUST be Train Regular, NO consecutive repeat, Corridor cursor UNCHANGED!
                var railStations = plan.StationCoords.Where(c => c.row >= 3 && c.row < map.GetRowCount() - 1).Take(3).ToList();
                ModelId? prevTrainId = null;
                foreach (MapCoord railCoord in railStations)
                {
                    run.AddVisitedMapCoord(railCoord);
                    EncounterModel tEnc1 = journey.PullNextEncounter(RoomType.Monster);
                    Assert(trainNormalIds.Contains(tEnc1.Id), $"Rail station {railCoord} did NOT route to Train pool: got {tEnc1.Id}");
                    if (prevTrainId != null)
                        Assert(tEnc1.Id != prevTrainId, $"Back-to-back duplicate Train encounter on rail: {tEnc1.Id}");

                    // Simulate mid-combat save/reload BEFORE MarkRoomVisited/AppendToMapPointHistory -> MUST return exact same Train encounter!
                    EncounterModel tEncReload = journey.PullNextEncounter(RoomType.Monster);
                    Assert(tEncReload.Id == tEnc1.Id, $"Reload on rail station {railCoord} drifted: {tEnc1.Id} vs {tEncReload.Id}");

                    journey.MarkRoomVisited(RoomType.Monster);
                    Assert(journeyRooms.normalEncountersVisited == corridorCursorBefore,
                        $"Train encounter illegally advanced Corridor cursor from {corridorCursorBefore} to {journeyRooms.normalEncountersVisited}!");
                    run.AppendToMapPointHistory(MapPointType.Monster, RoomType.Monster, tEnc1.Id);
                    prevTrainId = tEnc1.Id;
                }

                // Enter a Corridor regular Monster node -> MUST be Corridor Regular (NOT Train), AND advances Corridor cursor!
                MapPoint corrNode = map.GetAllMapPoints().First(p => p.coord.row >= 3 && p.coord.row < map.GetRowCount() - 1 && !plan.IsRailStation(p.coord));
                run.AddVisitedMapCoord(corrNode.coord);
                EncounterModel cEnc = journey.PullNextEncounter(RoomType.Monster);
                Assert(!trainNormalIds.Contains(cEnc.Id), $"Corridor node {corrNode.coord} leaked Train encounter {cEnc.Id}!");
                Assert(ThingsJourney.AllCorridorRegularEncounters.Any(e => e.Id == cEnc.Id), $"Corridor node expected Corridor Regular, got {cEnc.Id}");
                journey.MarkRoomVisited(RoomType.Monster);
                Assert(journeyRooms.normalEncountersVisited == corridorCursorBefore + 1, "Corridor encounter failed to advance Corridor cursor!");

                // Rail Boss vs Corridor Boss dispatch
                run.AddVisitedMapCoord(map.SecondBossMapPoint!.coord);
                EncounterModel railBoss = journey.PullNextEncounter(RoomType.Boss);
                Assert(railBoss is ThingsSunAndMoonBossEncounter, $"Rail Boss coord returned {railBoss.Id}");

                run.AddVisitedMapCoord(map.BossMapPoint.coord);
                EncounterModel corrBoss = journey.PullNextEncounter(RoomType.Boss);
                Assert(corrBoss is ThingsImaginationBeastBossEncounter, $"Corridor Boss coord returned {corrBoss.Id}");
            }
            GD.Print("[JourneyVerify] 3/5 Train vs Corridor routing, anti-repeat, reload stability, cursor isolation & Dual Boss dispatch: PASS");

            // 4. Real native NMapScreen travelability & A10 twin-boss unlock (both orders!)
            {
                var viewport = new SubViewport
                {
                    Size = new Vector2I(1920, 1080),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
                };
                AddChild(viewport);

                var (run, journey, map) = BuildJourneyRun("JOURNEY_TRAVEL_A10", 1, ascension: 10);
                var plan = JourneyRailwayPlan.Resolve(run, map)!;
                NMapScreen screen = MountRealMapScreen(viewport, run, map);
                for (int f = 0; f < 4; f++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                var bossField = typeof(NMapScreen).GetField("_bossPointNode", BindingFlags.Instance | BindingFlags.NonPublic)!;
                var secondBossField = typeof(NMapScreen).GetField("_secondBossPointNode", BindingFlags.Instance | BindingFlags.NonPublic)!;
                var recalc = typeof(NMapScreen).GetMethod("RecalculateTravelability", BindingFlags.Instance | BindingFlags.NonPublic)!;

                var corrBossNode = (NBossMapPoint)bossField.GetValue(screen)!;
                var railBossNode = (NBossMapPoint)secondBossField.GetValue(screen)!;
                Assert(corrBossNode != null && railBossNode != null, "Both NBossMapPoint nodes must exist on Journey NMapScreen");

                // Verify side-by-side placement (same Y, >= 400px apart horizontally!)
                float bossDy = Math.Abs(corrBossNode!.Position.Y - railBossNode!.Position.Y);
                float bossDx = Math.Abs(corrBossNode.Position.X - railBossNode.Position.X);
                Assert(bossDy < 2f, $"Dual bosses should be side-by-side (dY={bossDy:F1})");
                Assert(bossDx >= 400f, $"Dual bosses too close horizontally (dX={bossDx:F1})");

                // Standing at a horizontal railway station -> same-row horizontal rail child must be Travelable!
                var horizEdge = plan.RailEdges.First(e => e.From.row == e.To.row);
                var pointDictField = typeof(NMapScreen).GetField("_mapPointDictionary", BindingFlags.Instance | BindingFlags.NonPublic)!;
                var pointDict = (Dictionary<MapCoord, NMapPoint>)pointDictField.GetValue(screen)!;
                run.ClearVisitedMapCoordsDebug();
                run.AddVisitedMapCoord(horizEdge.From);
                recalc.Invoke(screen, null);
                Assert(pointDict[horizEdge.To].State == MapPointState.Travelable,
                    $"Horizontal rail child {horizEdge.To} must be Travelable from {horizEdge.From}");

                // Standing at Railway Terminal -> ONLY Rail Boss travelable
                run.ClearVisitedMapCoordsDebug();
                run.AddVisitedMapCoord(plan.StationCoords[^1]);
                recalc.Invoke(screen, null);
                Assert(railBossNode.State == MapPointState.Travelable, "Rail terminal must unlock Rail Boss");
                Assert(corrBossNode.State != MapPointState.Travelable, "Rail terminal must NOT unlock Corridor Boss");

                // Standing at Corridor RestSite -> ONLY Corridor Boss travelable
                MapPoint corrTop = map.GetPointsInRow(map.GetRowCount() - 1).First(p => p.coord != plan.StationCoords[^1]);
                run.ClearVisitedMapCoordsDebug();
                run.AddVisitedMapCoord(corrTop.coord);
                recalc.Invoke(screen, null);
                Assert(corrBossNode.State == MapPointState.Travelable, "Corridor RestSite must unlock Corridor Boss");
                Assert(railBossNode.State != MapPointState.Travelable, "Corridor RestSite must NOT unlock Rail Boss");

                // A10 Order 1: beat Rail Boss first -> Corridor Boss unlocks (even if an earlier non-boss node logged RoomType.Boss)!
                run.AppendToMapPointHistory(MapPointType.Unknown, RoomType.Boss, journey.BossEncounter.Id);
                run.AddVisitedMapCoord(map.SecondBossMapPoint!.coord);
                run.AppendToMapPointHistory(MapPointType.Boss, RoomType.Boss, journey.SecondBossEncounter!.Id);
                Assert(JourneyRailwayPlan.GetBossesDefeatedInCurrentAct(run) == 1,
                    $"Earlier non-boss RoomType.Boss entry must not inflate terminal boss count (got {JourneyRailwayPlan.GetBossesDefeatedInCurrentAct(run)})");
                recalc.Invoke(screen, null);
                Assert(corrBossNode.State == MapPointState.Travelable, "A10 after Rail Boss must unlock Corridor Boss");
                Assert(railBossNode.State == MapPointState.Traveled, "Rail Boss should be Traveled");
                var travelFromRail = MapTravel.GetTravelablePointsFrom(run, map.SecondBossMapPoint).ToList();
                Assert(travelFromRail.Count == 1 && travelFromRail[0].coord == map.BossMapPoint.coord,
                    "MapTravel.GetTravelablePointsFrom must yield Corridor Boss from Rail Boss on A10");

                // Active (un-finished) Boss #1 CombatRoom must keep bridge locked until MarkPreFinished()
                MethodInfo isUnlockedMethod = typeof(JourneyRailwayPlan).GetMethod(
                    "IsA10SecondBossUnlocked", BindingFlags.Static | BindingFlags.NonPublic)!;
                var activeBossRoom = new CombatRoom(journey.SecondBossEncounter.ToMutable(), run);
                run.PushRoom(activeBossRoom);
                Assert(!(bool)isUnlockedMethod.Invoke(null, [run])!,
                    "A10 bridge/unlocked tip must stay inactive during active Boss #1 combat");
                activeBossRoom.MarkPreFinished();
                Assert((bool)isUnlockedMethod.Invoke(null, [run])!,
                    "A10 bridge/unlocked tip must activate once Boss #1 CombatRoom is pre-finished");
                run.PopCurrentRoom();

                // After defeating Boss #2 on A10 -> BOTH Traveled, NEITHER Travelable (no loop!)
                run.AddVisitedMapCoord(map.BossMapPoint.coord);
                run.AppendToMapPointHistory(MapPointType.Boss, RoomType.Boss, journey.BossEncounter.Id);
                Assert(JourneyRailwayPlan.GetBossesDefeatedInCurrentAct(run) == 2,
                    "After beating both A10 bosses, terminal boss count must be 2");
                recalc.Invoke(screen, null);
                Assert(corrBossNode.State == MapPointState.Traveled && railBossNode.State == MapPointState.Traveled,
                    "After A10 Boss #2, both bosses must be Traveled");
                Assert(!MapTravel.GetTravelablePointsFrom(run, map.BossMapPoint).Any(),
                    "After A10 Boss #2, MapTravel must not loop back to Rail Boss");

                // Hidden path ticks exist between both bosses in both directions
                var pathsField = typeof(NMapScreen).GetField("_paths", BindingFlags.Instance | BindingFlags.NonPublic)!;
                var pathsDict = (Dictionary<(MapCoord, MapCoord), IReadOnlyList<TextureRect>>)pathsField.GetValue(screen)!;
                Assert(pathsDict.ContainsKey((map.BossMapPoint.coord, map.SecondBossMapPoint.coord)) &&
                       pathsDict.ContainsKey((map.SecondBossMapPoint.coord, map.BossMapPoint.coord)),
                    "Hidden bidirectional boss-to-boss path ticks must be seeded for TravelToMapCoord");

                // A10 Order 2: beat Corridor Boss first -> Rail Boss unlocks!
                ((List<MegaCrit.Sts2.Core.Runs.History.MapPointHistoryEntry>)run.MapPointHistory[2]).Clear();
                run.ClearVisitedMapCoordsDebug();
                run.AddVisitedMapCoord(corrTop.coord);
                run.AddVisitedMapCoord(map.BossMapPoint.coord);
                run.AppendToMapPointHistory(MapPointType.Boss, RoomType.Boss, journey.BossEncounter.Id);
                recalc.Invoke(screen, null);
                Assert(railBossNode.State == MapPointState.Travelable, "A10 after Corridor Boss must unlock Rail Boss");
                var travelFromCorr = MapTravel.GetTravelablePointsFrom(run, map.BossMapPoint).ToList();
                Assert(travelFromCorr.Count == 1 && travelFromCorr[0].coord == map.SecondBossMapPoint.coord,
                    "MapTravel.GetTravelablePointsFrom must yield Rail Boss from Corridor Boss on A10");

                // SavedActMap reload between Boss #1 and Boss #2 preserves dual-boss identity and unlock
                var savedMap = new SavedActMap(MegaCrit.Sts2.Core.Saves.Runs.SerializableActMap.FromActMap(map));
                Assert(JourneyRailwayPlan.IsJourneyDualBossMap(run, savedMap),
                    "SavedActMap roundtrip must preserve Journey dual-boss identity");

                // A0-A9 must NOT unlock opposite boss after Boss #1 (both orders)
                var (runA9, journeyA9, mapA9) = BuildJourneyRun("JOURNEY_TRAVEL_A9", 1, ascension: 9);
                var screenA9 = MountRealMapScreen(viewport, runA9, mapA9);
                var corrA9 = (NBossMapPoint)bossField.GetValue(screenA9)!;
                var railA9 = (NBossMapPoint)secondBossField.GetValue(screenA9)!;
                runA9.AddVisitedMapCoord(mapA9.BossMapPoint.coord);
                recalc.Invoke(screenA9, null);
                Assert(railA9.State != MapPointState.Travelable && corrA9.State == MapPointState.Traveled,
                    "A9 after Corridor Boss must NOT unlock Rail Boss");
                runA9.ClearVisitedMapCoordsDebug();
                runA9.AddVisitedMapCoord(mapA9.SecondBossMapPoint!.coord);
                recalc.Invoke(screenA9, null);
                Assert(corrA9.State != MapPointState.Travelable && railA9.State == MapPointState.Traveled,
                    "A9 after Rail Boss must NOT unlock Corridor Boss");
                screenA9.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActiveProbeMapScreen = screen;

                // ActLikeIt2 swapped-boss normalization: swaps in place without advancing RNG
                journey.SetBossEncounter(ModelDb.Encounter<ThingsSunAndMoonBossEncounter>().ToMutable());
                journey.SetSecondBossEncounter(ModelDb.Encounter<ThingsImaginationBeastBossEncounter>().ToMutable());
                var rngProbe = new Rng(12345u);
                var rngRef = new Rng(12345u);
                MethodInfo ensureDualMethod = typeof(ThingsJourney).GetMethod(
                    "EnsureDualBossesAssigned", BindingFlags.Instance | BindingFlags.NonPublic)!;
                ensureDualMethod.Invoke(journey, [rngProbe]);
                Assert(journey.BossEncounter is ThingsImaginationBeastBossEncounter &&
                       journey.SecondBossEncounter is ThingsSunAndMoonBossEncounter &&
                       rngProbe.NextInt(int.MaxValue) == rngRef.NextInt(int.MaxValue),
                    "EnsureDualBossesAssigned must normalize swapped dual bosses in place without consuming RNG");

                // Verify NJourneyRailwayLayer attached cleanly with zero queued-for-deletion points
                var trackLayer = screen.GetNodeOrNull<NJourneyRailwayLayer>("TheMap/Paths/ThingsJourneyRailwayTracks");
                var stationLayer = screen.GetNodeOrNull<NJourneyRailwayLayer>("TheMap/Points/ThingsJourneyRailwayStations");
                Assert(trackLayer != null && stationLayer != null, "NJourneyRailwayLayer sublayers missing");
                Assert(stationLayer!.GetIndex() == 0, "Station ring layer must be at index 0 behind room icons");

                // Verify redraw stability (3 rapid SetMap calls leave exactly 1 track & 1 station layer)
                for (int r = 0; r < 3; r++)
                    screen.SetMap(map, run.Rng.Seed, clearDrawings: false);
                int trackCount = screen.GetNode("TheMap/Paths").GetChildren().OfType<NJourneyRailwayLayer>().Count();
                int stationCount = screen.GetNode("TheMap/Points").GetChildren().OfType<NJourneyRailwayLayer>().Count();
                Assert(trackCount == 1 && stationCount == 1, $"Redraw leaked railway layers (tracks={trackCount}, stations={stationCount})");

                // 4b. Multi-act / Act 4 (e.g. Act4Heart) A10 Double-Boss compatibility regression
                await VerifyAct4MultiActDoubleBossCompatibilityAsync(viewport);
                ActiveProbeMapScreen = screen;

                viewport.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            GD.Print("[JourneyVerify] 4/5 Native NMapScreen side-by-side bosses, travelability, A10 twin-boss, Act4 compat & layer lifecycle: PASS");

            // 5. Encounter pool live-deferred evaluation (simulated RitsuLib eager startup ToArray) & MapScreenLifecycleGuard
            await VerifyJourneyEncounterIsolationAndMapLifecycleAsync();
            GD.Print("[JourneyVerify] 5/5 Journey/Depths live deferred pools, v3.0.4.0 polluted save scrub & MapScreenLifecycleGuard: PASS");

            GD.Print("Journey 9-col Railway & Dual-Boss verification: PASS");
        }
        finally
        {
            harmony.UnpatchAll("Things.JourneyMap.Probe");
        }
    }

    private static void SimulateRitsuLibEagerToArrayPostfix(ref IEnumerable<EncounterModel> __result)
    {
        __result = __result.ToArray();
    }

    private static void ClearActEncounterCaches(ActModel act)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        foreach (string fieldName in new[]
        {
            "_allEncounters",
            "_allWeakEncounters",
            "_allRegularEncounters",
            "_allEliteEncounters",
            "_allBossEncounters",
            "_allMonsters",
        })
        {
            typeof(ActModel).GetField(fieldName, flags)?.SetValue(act, null);
        }
    }

    private async Task VerifyAct4MultiActDoubleBossCompatibilityAsync(SubViewport viewport)
    {
        MethodInfo isDualA10Method = typeof(JourneyRailwayPlan).GetMethod(
            "IsDualBossA10Active", BindingFlags.Static | BindingFlags.NonPublic, null, [typeof(IRunState)], null)!;
        MethodInfo isUnlockedMethod = typeof(JourneyRailwayPlan).GetMethod(
            "IsA10SecondBossUnlocked", BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo beginCaptureMethod = typeof(JourneyRailwayPlan).GetMethod(
            "BeginGenerateRoomsCapture", BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo recordTargetMethod = typeof(JourneyRailwayPlan).GetMethod(
            "RecordGenerateRoomsSecondBossTarget", BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo endCaptureMethod = typeof(JourneyRailwayPlan).GetMethod(
            "EndGenerateRoomsCapture", BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo isRecordingMethod = typeof(JourneyRailwayPlan).GetMethod(
            "IsRecordingGenerateRoomsFor", BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo recalc = typeof(NMapScreen).GetMethod("RecalculateTravelability", BindingFlags.Instance | BindingFlags.NonPublic)!;
        FieldInfo bossField = typeof(NMapScreen).GetField("_bossPointNode", BindingFlags.Instance | BindingFlags.NonPublic)!;
        FieldInfo secondBossField = typeof(NMapScreen).GetField("_secondBossPointNode", BindingFlags.Instance | BindingFlags.NonPublic)!;

        static RunState BuildMultiActJourneyRun(
            string seed,
            int ascension,
            List<ActModel> acts,
            int journeyIndex,
            out ThingsJourney journey,
            out ThingsJourneyActMap jmap)
        {
            var players = new List<Player> { Player.CreateForNewRun<Ironclad>(UnlockState.all, 1UL) };
            MegaCrit.Sts2.Core.Context.LocalContext.NetId = 1;
            var run = ProbeRuntimeApi.CreateForNewRun(players, acts, [], GameMode.Standard, ascension, seed);
            var net = new NetSingleplayerGameService();
            var queue = new MegaCrit.Sts2.Core.GameActions.Multiplayer.ActionQueueSet(run.Players);
            var buffer = new MegaCrit.Sts2.Core.Multiplayer.Game.RunLocationTargetedMessageBuffer(net);
            var sync = new MegaCrit.Sts2.Core.GameActions.Multiplayer.ActionQueueSynchronizer(run, queue, buffer, net);
            typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
            typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance, net);
            typeof(RunManager).GetProperty("ActionQueueSynchronizer")!.SetValue(RunManager.Instance, sync);
            typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
            typeof(RunState).GetProperty(nameof(RunState.CurrentActIndex))!.SetValue(run, journeyIndex);
            while (run.MapPointHistory.Count <= journeyIndex)
            {
                ((List<List<MegaCrit.Sts2.Core.Runs.History.MapPointHistoryEntry>>)run.MapPointHistory).Add([]);
            }

            journey = (ThingsJourney)run.Act;
            journey.GenerateRooms(run.Rng.UpFront, UnlockState.all, isMultiplayer: false);
            typeof(ThingsJourney).GetMethod("EnsureDualBossesAssigned", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
                .Invoke(journey, [run.Rng.UpFront]);
            jmap = (ThingsJourneyActMap)journey.CreateMap(run, replaceTreasureWithElites: false);
            run.Map = jmap;
            return run;
        }

        // Case 1 (Layer 2 structural fallback — save/reload / upgraded Act-4 save with trailing Act 4 without SecondBoss):
        var trailingAct4 = ModelDb.Act<Glory>().ToMutable();
        var acts4 = new List<ActModel>
        {
            ModelDb.Act<Overgrowth>().ToMutable(),
            ModelDb.Act<Hive>().ToMutable(),
            ModelDb.Act<ThingsJourney>().ToMutable(),
            trailingAct4,
        };
        RunState run4 = BuildMultiActJourneyRun("JOURNEY_ACT4_A10", 10, acts4, journeyIndex: 2, out ThingsJourney journey4, out ThingsJourneyActMap map4);
        trailingAct4.GenerateRooms(run4.Rng.UpFront, UnlockState.all, isMultiplayer: false);
        Assert(!trailingAct4.HasSecondBoss, "Trailing Act 4 epilogue must have HasSecondBoss == false.");

        Assert((bool)isDualA10Method.Invoke(null, [run4])!,
            "4-act A10 run with non-DoubleBoss Act 4 must keep IsDualBossA10Active=true on Act 3 ThingsJourney (Layer 2).");

        // Real NMapScreen + MapTravel verification in BOTH orders (Rail-first and Corridor-first)
        var screen4 = MountRealMapScreen(viewport, run4, map4);
        var corr4 = (NBossMapPoint)bossField.GetValue(screen4)!;
        var rail4 = (NBossMapPoint)secondBossField.GetValue(screen4)!;

        // Order A: beat Rail Boss first -> Corridor Boss unlocks, WinTime stays 0 (not final act!)
        RunManager.Instance.WinTime = 0;
        run4.AddVisitedMapCoord(map4.SecondBossMapPoint!.coord);
        run4.AppendToMapPointHistory(MapPointType.Boss, RoomType.Boss, journey4.SecondBossEncounter!.Id);
        var railRoom = new CombatRoom(journey4.SecondBossEncounter.ToMutable(), run4);
        run4.PushRoom(railRoom);
        railRoom.MarkPreFinished();
        Assert(RunManager.Instance.WinTime == 0,
            "Act 3 Boss #1 in a 4-act run must NOT prematurely stamp WinTime.");
        Assert((bool)isUnlockedMethod.Invoke(null, [run4])!,
            "4-act A10 run must activate IsA10SecondBossUnlocked after Boss #1 pre-finish.");
        recalc.Invoke(screen4, null);
        Assert(corr4.State == MapPointState.Travelable && rail4.State == MapPointState.Traveled,
            "4-act A10 after Rail Boss #1 must unlock Corridor Boss #2 on NMapScreen.");
        var travel4FromRail = MapTravel.GetTravelablePointsFrom(run4, map4.SecondBossMapPoint).ToList();
        Assert(travel4FromRail.Count == 1 && travel4FromRail[0].coord == map4.BossMapPoint.coord,
            "4-act A10 MapTravel from Rail Boss #1 must yield Corridor Boss #2.");
        run4.PopCurrentRoom();

        // Beat Boss #2 -> both bosses Traveled, neither travelable (proceeds to Act 4 / KeyDoor), WinTime still 0
        run4.AddVisitedMapCoord(map4.BossMapPoint.coord);
        run4.AppendToMapPointHistory(MapPointType.Boss, RoomType.Boss, journey4.BossEncounter.Id);
        var corrRoom = new CombatRoom(journey4.BossEncounter.ToMutable(), run4);
        run4.PushRoom(corrRoom);
        corrRoom.MarkPreFinished();
        Assert(RunManager.Instance.WinTime == 0,
            "Act 3 Boss #2 in a 4-act run must NOT stamp WinTime before Act 4.");
        recalc.Invoke(screen4, null);
        Assert(corr4.State == MapPointState.Traveled && rail4.State == MapPointState.Traveled,
            "4-act A10 after Boss #2 must leave both Journey bosses Traveled.");
        Assert(!MapTravel.GetTravelablePointsFrom(run4, map4.BossMapPoint).Any(),
            "4-act A10 after Boss #2 must have no intra-act boss travel targets so Proceed enters Act 4.");
        run4.PopCurrentRoom();

        // Order B: beat Corridor Boss first -> Rail Boss unlocks
        ((List<MegaCrit.Sts2.Core.Runs.History.MapPointHistoryEntry>)run4.MapPointHistory[2]).Clear();
        run4.ClearVisitedMapCoordsDebug();
        run4.AddVisitedMapCoord(map4.BossMapPoint.coord);
        run4.AppendToMapPointHistory(MapPointType.Boss, RoomType.Boss, journey4.BossEncounter.Id);
        recalc.Invoke(screen4, null);
        Assert(rail4.State == MapPointState.Travelable && corr4.State == MapPointState.Traveled,
            "4-act A10 after Corridor Boss #1 must unlock Rail Boss #2 on NMapScreen.");
        var travel4FromCorr = MapTravel.GetTravelablePointsFrom(run4, map4.BossMapPoint).ToList();
        Assert(travel4FromCorr.Count == 1 && travel4FromCorr[0].coord == map4.SecondBossMapPoint.coord,
            "4-act A10 MapTravel from Corridor Boss #1 must yield Rail Boss #2.");
        screen4.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        // Case 2 (Layer 1 exact runtime capture from RunManager.GenerateRooms):
        beginCaptureMethod.Invoke(null, [run4]);
        Assert((bool)isRecordingMethod.Invoke(null, [run4])!, "IsRecordingGenerateRoomsFor must be true during capture.");
        recordTargetMethod.Invoke(null, [run4.Acts[2]]);
        endCaptureMethod.Invoke(null, [run4]);
        Assert(!(bool)isRecordingMethod.Invoke(null, [run4])!, "IsRecordingGenerateRoomsFor must reset after capture.");
        Assert((bool)isDualA10Method.Invoke(null, [run4])!,
            "Layer 1 capture recording Act 3 (index 2) must report IsDualBossA10Active=true on Act 3.");

        // If another mod recorded ONLY Act 4 (index 3) as the Double Boss act, Act 3 must return false:
        beginCaptureMethod.Invoke(null, [run4]);
        recordTargetMethod.Invoke(null, [run4.Acts[3]]);
        endCaptureMethod.Invoke(null, [run4]);
        Assert(!(bool)isDualA10Method.Invoke(null, [run4])!,
            "Layer 1 capture recording only Act 4 (index 3) must report IsDualBossA10Active=false on Act 3.");

        // Case 3 (4-act A9 run with trailing Act 4): A10 Double Boss must stay false
        var trailingAct4A9 = ModelDb.Act<Glory>().ToMutable();
        RunState run4A9 = BuildMultiActJourneyRun(
            "JOURNEY_ACT4_A9",
            9,
            [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<Hive>().ToMutable(), ModelDb.Act<ThingsJourney>().ToMutable(), trailingAct4A9],
            journeyIndex: 2,
            out _,
            out _);
        trailingAct4A9.GenerateRooms(run4A9.Rng.UpFront, UnlockState.all, isMultiplayer: false);
        Assert(!(bool)isDualA10Method.Invoke(null, [run4A9])!,
            "4-act A9 run must keep IsDualBossA10Active=false.");

        // Case 4 (Layer 2 — 4-act A10 where trailing Act 4 DOES have HasSecondBoss=true): Act 3 must return false
        var trailingDoubleBossAct4 = ModelDb.Act<Glory>().ToMutable();
        RunState run4Act4Double = BuildMultiActJourneyRun(
            "JOURNEY_ACT4_DOUBLE",
            10,
            [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<Hive>().ToMutable(), ModelDb.Act<ThingsJourney>().ToMutable(), trailingDoubleBossAct4],
            journeyIndex: 2,
            out _,
            out _);
        trailingDoubleBossAct4.GenerateRooms(run4Act4Double.Rng.UpFront, UnlockState.all, isMultiplayer: false);
        trailingDoubleBossAct4.SetSecondBossEncounter(trailingDoubleBossAct4.AllBossEncounters.First(e => e.Id != trailingDoubleBossAct4.BossEncounter.Id));
        Assert(!(bool)isDualA10Method.Invoke(null, [run4Act4Double])!,
            "Layer 2 must return false on Act 3 when trailing Act 4 holds HasSecondBoss=true.");

        // Case 5 (Layer 2 — ThingsJourney placed at Act 2 with Glory at Act 3, both ungenerated and generated-with-SecondBoss):
        var trailingGlory = ModelDb.Act<Glory>().ToMutable();
        RunState runJourneyAct2 = BuildMultiActJourneyRun(
            "JOURNEY_ACT2_BEFORE_GLORY",
            10,
            [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<ThingsJourney>().ToMutable(), trailingGlory],
            journeyIndex: 1,
            out _,
            out _);
        Assert(!(bool)isDualA10Method.Invoke(null, [runJourneyAct2])!,
            "Layer 2 must return false when ThingsJourney is at Act 2 ahead of an ungenerated multi-boss Act 3.");
        trailingGlory.GenerateRooms(runJourneyAct2.Rng.UpFront, UnlockState.all, isMultiplayer: false);
        trailingGlory.SetSecondBossEncounter(trailingGlory.AllBossEncounters.First(e => e.Id != trailingGlory.BossEncounter.Id));
        Assert(!(bool)isDualA10Method.Invoke(null, [runJourneyAct2])!,
            "Layer 2 must return false when ThingsJourney is at Act 2 ahead of a Double-Boss Act 3.");

        // Case 6 (Verify live RunManager.GenerateRooms capture hooks clear recording before JourneyGenerateRoomsPatch):
        FieldInfo tableField = typeof(JourneyRailwayPlan).GetField(
            "DoubleBossActIndicesByRun", BindingFlags.Static | BindingFlags.NonPublic)!;
        var tableObj = tableField.GetValue(null)!;
        MethodInfo tryGetMethod = tableObj.GetType().GetMethod("TryGetValue")!;

        var acts3 = new List<ActModel>
        {
            ModelDb.Act<Overgrowth>().ToMutable(),
            ModelDb.Act<Hive>().ToMutable(),
            ModelDb.Act<ThingsJourney>().ToMutable(),
        };
        RunState run3Live = BuildMultiActJourneyRun("JOURNEY_LIVE_GENROOMS_A9", 9, acts3, journeyIndex: 2, out _, out _);
        RunManager.Instance.GenerateRooms();
        Assert(!(bool)isRecordingMethod.Invoke(null, [run3Live])!,
            "RunManager.GenerateRooms must leave capture state cleared.");
        object?[] tryArgsA9 = [run3Live, null];
        Assert((bool)tryGetMethod.Invoke(tableObj, tryArgsA9)! && ((HashSet<int>)tryArgsA9[1]!).Count == 0,
            "A9 RunManager.GenerateRooms must record 0 double-boss act indices (JourneyGenerateRoomsPatch must not leak into capture).");
        Assert(!(bool)isDualA10Method.Invoke(null, [run3Live])!,
            "A9 RunManager.GenerateRooms must NOT report A10 Double Boss.");

        var acts3A10 = new List<ActModel>
        {
            ModelDb.Act<Overgrowth>().ToMutable(),
            ModelDb.Act<Hive>().ToMutable(),
            ModelDb.Act<ThingsJourney>().ToMutable(),
        };
        RunState run3LiveA10 = BuildMultiActJourneyRun("JOURNEY_LIVE_GENROOMS_A10", 10, acts3A10, journeyIndex: 2, out _, out _);
        RunManager.Instance.GenerateRooms();
        object?[] tryArgsA10 = [run3LiveA10, null];
        Assert((bool)tryGetMethod.Invoke(tableObj, tryArgsA10)! && ((HashSet<int>)tryArgsA10[1]!).Contains(2),
            "A10 RunManager.GenerateRooms must capture Act 3 (index 2) into DoubleBossActIndicesByRun.");
        Assert((bool)isDualA10Method.Invoke(null, [run3LiveA10])!,
            "A10 RunManager.GenerateRooms must report IsDualBossA10Active=true.");

        // Case 7 (ConfiguredSingleBossSecondEncounterPatch on Act 3 when Acts.Count == 4 during GenerateRooms capture):
        var gloryAct3 = ModelDb.Act<Glory>().ToMutable();
        var act4Stub = ModelDb.Act<Glory>().ToMutable();
        RunState run4SingleBoss = BuildMultiActJourneyRun(
            "JOURNEY_ACT4_SINGLE_BOSS_ACT3",
            10,
            [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<Hive>().ToMutable(), ModelDb.Act<ThingsJourney>().ToMutable(), act4Stub],
            journeyIndex: 2,
            out _,
            out _);
        gloryAct3.GenerateRooms(run4SingleBoss.Rng.UpFront, UnlockState.all, isMultiplayer: false);
        beginCaptureMethod.Invoke(null, [run4SingleBoss]);
        Assert((bool)isRecordingMethod.Invoke(null, [run4SingleBoss])!, "Capture must be active before SetSecondBossEncounter test.");
        endCaptureMethod.Invoke(null, [run4SingleBoss]);

        GD.Print("[JourneyVerify] 4b. Multi-act / Act 4 (Act4Heart) A10 Double-Boss compatibility (Layers 1 & 2, both orders, WinTime, A9, Act2/Act4 negative guards): PASS");
    }

    private async Task VerifyJourneyEncounterIsolationAndMapLifecycleAsync()
    {
        Type catalogType = ImplementationAssembly.GetType("STS2_Things.Hooks.MonsterEncounterCatalog", throwOnError: true)!;
        MethodInfo enterUnfiltered = catalogType.GetMethod("EnterUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
        MethodInfo exitUnfiltered = catalogType.GetMethod("ExitUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
        MethodInfo enterCorridorGen = catalogType.GetMethod("EnterJourneyCorridorRoomGenScope", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
        MethodInfo exitCorridorGen = catalogType.GetMethod("ExitJourneyCorridorRoomGenScope", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
        PropertyInfo isCorridorGenProp = catalogType.GetProperty("IsJourneyCorridorRoomGenScope", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
        FieldInfo actRoomsField = typeof(ActModel).GetField("_rooms", BindingFlags.Instance | BindingFlags.NonPublic)!;

        // 5a. Simulate STS2-RitsuLib's DynamicActContentPatcher eagerly calling ToArray() inside startup UnfilteredCatalogScope
        var ritsuSimHarmony = new Harmony("Things.JourneyMap.Probe.RitsuSim");
        try
        {
            var eagerPostfix = new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SimulateRitsuLibEagerToArrayPostfix))
            {
                priority = Priority.Normal,
            };
            ritsuSimHarmony.Patch(AccessTools.Method(typeof(ThingsJourney), nameof(ThingsJourney.GenerateAllEncounters)), postfix: eagerPostfix);
            ritsuSimHarmony.Patch(AccessTools.Method(typeof(ThingsDepths), nameof(ThingsDepths.GenerateAllEncounters)), postfix: eagerPostfix);

            // Verify Journey:
            // - Unfiltered catalog & normal runtime AllEncounters/ModelDb.AllEncounters both expose enabled Train encounters
            //   (preventing third-party mods from treating railway combats as orphaned event combats);
            // - Corridor room-generation scope & GenerateRooms() still produce ZERO Train-exclusive non-boss encounters.
            for (int s = 0; s < 5; s++)
            {
                var journey = (ThingsJourney)ModelDb.Act<ThingsJourney>().ToMutable();
                ClearActEncounterCaches(journey);

                enterUnfiltered.Invoke(null, null);
                EncounterModel[] unfilteredCatalog;
                try
                {
                    unfilteredCatalog = journey.AllEncounters.ToArray();
                }
                finally
                {
                    exitUnfiltered.Invoke(null, null);
                }

                Assert(unfilteredCatalog.Any(ThingsJourney.IsTrainExclusiveNonBossEncounter),
                    $"[{s}] Unfiltered catalog must include Train-exclusive encounters for Bestiary/Progress");

                EncounterModel[] liveRuntime = journey.AllEncounters.ToArray();
                Assert(ThingsJourney.AllTrainRegularEncounters.All(te => liveRuntime.Any(e => e.Id == te.Id)),
                    $"[{s}] Journey.AllEncounters must expose all enabled Train Regular encounters at runtime");
                Assert(ThingsJourney.AllTrainEliteEncounters.All(te => liveRuntime.Any(e => e.Id == te.Id)),
                    $"[{s}] Journey.AllEncounters must expose all enabled Train Elite encounters at runtime");
                Assert(ThingsJourney.AllTrainRegularEncounters.All(te => ModelDb.AllEncounters.Any(e => e.Id == te.Id)) &&
                       ThingsJourney.AllTrainEliteEncounters.All(te => ModelDb.AllEncounters.Any(e => e.Id == te.Id)),
                    $"[{s}] ModelDb.AllEncounters must expose all enabled Journey Train encounters at runtime");

                enterCorridorGen.Invoke(null, null);
                EncounterModel[] corridorScoped;
                try
                {
                    corridorScoped = journey.AllEncounters.ToArray();
                }
                finally
                {
                    exitCorridorGen.Invoke(null, null);
                }
                Assert(corridorScoped.All(e => !ThingsJourney.IsTrainExclusiveNonBossEncounter(e)),
                    $"[{s}] Journey.AllEncounters leaked Train-exclusive encounter inside CorridorRoomGenScope: " +
                    string.Join(", ", corridorScoped.Where(ThingsJourney.IsTrainExclusiveNonBossEncounter).Select(e => e.Id.Entry)));

                journey.GenerateRooms(new Rng((ulong)(9001 + s * 37)), UnlockState.all, isMultiplayer: s % 2 == 1);
                Assert(!(bool)isCorridorGenProp.GetValue(null)!,
                    $"[{s}] IsJourneyCorridorRoomGenScope leaked true after GenerateRooms()");
                var rooms = (RoomSet)actRoomsField.GetValue(journey)!;
                Assert(rooms.normalEncounters.Count > 0 && rooms.normalEncounters.All(e => !ThingsJourney.IsTrainExclusiveNonBossEncounter(e)),
                    $"[{s}] Journey GenerateRooms leaked Train-exclusive encounter into normalEncounters: " +
                    string.Join(", ", rooms.normalEncounters.Where(ThingsJourney.IsTrainExclusiveNonBossEncounter).Select(e => e.Id.Entry)));
                Assert(rooms.eliteEncounters.Count > 0 && rooms.eliteEncounters.All(e => !ThingsJourney.IsTrainExclusiveNonBossEncounter(e)),
                    $"[{s}] Journey GenerateRooms leaked Train-exclusive encounter into eliteEncounters: " +
                    string.Join(", ", rooms.eliteEncounters.Where(ThingsJourney.IsTrainExclusiveNonBossEncounter).Select(e => e.Id.Entry)));

                // Post-GenerateRooms runtime queries must still expose Train encounters (separate corridor cache)
                EncounterModel[] postGenRuntime = journey.AllEncounters.ToArray();
                Assert(ThingsJourney.AllTrainRegularEncounters.All(te => postGenRuntime.Any(e => e.Id == te.Id)) &&
                       ThingsJourney.AllTrainEliteEncounters.All(te => postGenRuntime.Any(e => e.Id == te.Id)),
                    $"[{s}] Journey.AllEncounters lost Train encounters after GenerateRooms()");
            }

            // Verify Train encounter config toggle is reflected dynamically in Journey.AllEncounters
            // while remaining visible under UnfilteredCatalogScope.
            {
                var signalmanId = ModelDb.Encounter<ThingsFoghornSignalmanEncounter>().Id;
                var toggledJourney = (ThingsJourney)ModelDb.Act<ThingsJourney>().ToMutable();
                ClearActEncounterCaches(toggledJourney);
                object? prevSignalman = ThingsModConfig.GetValue(ThingsModConfig.EncounterFoghornSignalmanEnabled);
                try
                {
                    ThingsModConfig.SetValue(ThingsModConfig.EncounterFoghornSignalmanEnabled, false);
                    Assert(toggledJourney.AllEncounters.All(e => e.Id != signalmanId),
                        "Disabling Signalman should omit it from filtered Journey.AllEncounters");
                    enterUnfiltered.Invoke(null, null);
                    try
                    {
                        Assert(toggledJourney.AllEncounters.Any(e => e.Id == signalmanId),
                            "Disabled Signalman must still appear in UnfilteredCatalogScope");
                    }
                    finally
                    {
                        exitUnfiltered.Invoke(null, null);
                    }
                }
                finally
                {
                    ThingsModConfig.SetValue(ThingsModConfig.EncounterFoghornSignalmanEnabled, prevSignalman);
                }
                Assert(toggledJourney.AllEncounters.Any(e => e.Id == signalmanId),
                    "Re-enabling Signalman should restore it to Journey.AllEncounters");
            }

            // Verify DrawEncounter empty-bag refill fallback stays strictly Corridor-only even when all Corridor Regulars are disabled
            var savedCorridorRegulars = new Dictionary<string, object?>(StringComparer.Ordinal);
            var disableCorridorRegulars = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (EncounterModel corrReg in ThingsJourney.AllCorridorRegularEncounters)
            {
                if (EncounterSelectionPolicy.EnabledKey(corrReg) is { } key)
                {
                    savedCorridorRegulars[key] = ThingsModConfig.GetValue(key);
                    disableCorridorRegulars[key] = false;
                }
            }
            try
            {
                ThingsModConfig.SetValues(disableCorridorRegulars);
                var fallbackJourney = (ThingsJourney)ModelDb.Act<ThingsJourney>().ToMutable();
                ClearActEncounterCaches(fallbackJourney);
                fallbackJourney.GenerateRooms(new Rng(7777UL), UnlockState.all, isMultiplayer: false);
                var fallbackRooms = (RoomSet)actRoomsField.GetValue(fallbackJourney)!;
                Assert(fallbackRooms.normalEncounters.All(e => !ThingsJourney.IsTrainExclusiveNonBossEncounter(e)),
                    "Empty-bag DrawEncounter fallback leaked Train-exclusive encounter into Journey Corridor normalEncounters");
                Assert(fallbackRooms.eliteEncounters.All(e => !ThingsJourney.IsTrainExclusiveNonBossEncounter(e)),
                    "Empty-bag DrawEncounter fallback leaked Train-exclusive encounter into Journey Corridor eliteEncounters");
            }
            finally
            {
                ThingsModConfig.SetValues(savedCorridorRegulars);
            }

            // Verify ValidateRoomsAfterLoad deterministically scrubs unvisited Train-exclusive entries from polluted v3.0.4.0 saves
            // while preserving visited prefix and never consuming the passed Rng.
            ThingsJourney BuildPollutedJourney()
            {
                var j = (ThingsJourney)ModelDb.Act<ThingsJourney>().ToMutable();
                j.GenerateRooms(new Rng(112233UL), UnlockState.all, isMultiplayer: false);
                var r = (RoomSet)actRoomsField.GetValue(j)!;
                r.normalEncountersVisited = 1;
                r.normalEncounters[0] = ModelDb.Encounter<ThingsTicketInspectorEncounter>();
                r.normalEncounters[3] = ModelDb.Encounter<ThingsDiningCarWaiterEncounter>();
                r.eliteEncountersVisited = 1;
                r.eliteEncounters[0] = ModelDb.Encounter<ThingsBrakeFiendEncounter>();
                r.eliteEncounters[2] = ModelDb.Encounter<ThingsCoalbellyFurnaceEncounter>();
                return j;
            }

            ThingsJourney pollutedA = BuildPollutedJourney();
            ThingsJourney pollutedB = BuildPollutedJourney();
            var loadRngA = new Rng(54321UL);
            var loadRngB = new Rng(54321UL);
            var loadRngRef = new Rng(54321UL);

            pollutedA.ValidateRoomsAfterLoad(loadRngA);
            pollutedB.ValidateRoomsAfterLoad(loadRngB);

            var roomsA = (RoomSet)actRoomsField.GetValue(pollutedA)!;
            var roomsB = (RoomSet)actRoomsField.GetValue(pollutedB)!;
            Assert(roomsA.normalEncounters[0] is ThingsTicketInspectorEncounter,
                "ValidateRoomsAfterLoad must preserve already-visited normalEncounters prefix");
            Assert(roomsA.eliteEncounters[0] is ThingsBrakeFiendEncounter,
                "ValidateRoomsAfterLoad must preserve already-visited eliteEncounters prefix");
            Assert(roomsA.normalEncounters.Skip(roomsA.normalEncountersVisited).All(e => !ThingsJourney.IsTrainExclusiveNonBossEncounter(e)),
                "ValidateRoomsAfterLoad failed to scrub unvisited Train-exclusive encounter from normalEncounters");
            Assert(roomsA.eliteEncounters.Skip(roomsA.eliteEncountersVisited).All(e => !ThingsJourney.IsTrainExclusiveNonBossEncounter(e)),
                "ValidateRoomsAfterLoad failed to scrub unvisited Train-exclusive encounter from eliteEncounters");
            Assert(roomsA.normalEncounters.Select(e => e.Id).SequenceEqual(roomsB.normalEncounters.Select(e => e.Id)) &&
                   roomsA.eliteEncounters.Select(e => e.Id).SequenceEqual(roomsB.eliteEncounters.Select(e => e.Id)),
                "ValidateRoomsAfterLoad scrub was not deterministic across peers");
            Assert(loadRngA.NextInt(int.MaxValue) == loadRngRef.NextInt(int.MaxValue),
                "ValidateRoomsAfterLoad scrub illegally consumed the run's UpFront Rng");

            // 5b. Verify ThingsDepths.AllEncounters reflects dynamic ThingsModConfig changes after startup unfiltered ToArray()
            var depths = (ThingsDepths)ModelDb.Act<ThingsDepths>().ToMutable();
            ClearActEncounterCaches(depths);

            enterUnfiltered.Invoke(null, null);
            EncounterModel[] depthsStartup;
            try
            {
                depthsStartup = depths.AllEncounters.ToArray();
            }
            finally
            {
                exitUnfiltered.Invoke(null, null);
            }

            EncounterModel lanternFish = ModelDb.Encounter<ThingsLanternFishEncounter>();
            Assert(depthsStartup.Any(e => e.Id == lanternFish.Id),
                "ThingsDepths startup unfiltered catalog missing ThingsLanternFishEncounter");

            object? origLanternFish = ThingsModConfig.GetValue(ThingsModConfig.EncounterLanternFishEnabled);
            try
            {
                ThingsModConfig.SetValue(ThingsModConfig.EncounterLanternFishEnabled, true);
                Assert(depths.AllEncounters.Any(e => e.Id == lanternFish.Id),
                    "ThingsDepths.AllEncounters missing enabled ThingsLanternFishEncounter after startup unfiltered enumeration");

                ThingsModConfig.SetValue(ThingsModConfig.EncounterLanternFishEnabled, false);
                Assert(!depths.AllEncounters.Any(e => e.Id == lanternFish.Id),
                    "ThingsDepths.AllEncounters ignored disabling ThingsLanternFishEncounter after startup unfiltered enumeration");

                enterUnfiltered.Invoke(null, null);
                try
                {
                    Assert(depths.AllEncounters.Any(e => e.Id == lanternFish.Id),
                        "ThingsDepths.AllEncounters must still expose disabled encounter inside UnfilteredCatalogScope");
                }
                finally
                {
                    exitUnfiltered.Invoke(null, null);
                }

                ThingsModConfig.SetValue(ThingsModConfig.EncounterLanternFishEnabled, true);
                Assert(depths.AllEncounters.Any(e => e.Id == lanternFish.Id),
                    "ThingsDepths.AllEncounters failed to reflect re-enabling ThingsLanternFishEncounter");
            }
            finally
            {
                ThingsModConfig.SetValue(ThingsModConfig.EncounterLanternFishEnabled, origLanternFish);
            }
        }
        finally
        {
            ritsuSimHarmony.UnpatchAll("Things.JourneyMap.Probe.RitsuSim");
        }

        // 5c. Verify MapScreenLifecycleGuard detaches zombie NMapScreen, skips disposed SetMap, and sanitizes PeerInputSynchronizer
        object? origGuardsEnabled = ThingsModConfig.GetValue(ThingsModConfig.FeatureDefensiveEngineGuardsEnabled);
        PropertyInfo inputSyncProp = typeof(RunManager).GetProperty(nameof(RunManager.InputSynchronizer), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        object? origInputSync = inputSyncProp.GetValue(RunManager.Instance);
        PeerInputSynchronizer? probeInputSync = null;
        SubViewport? lifecycleViewport = null;
        try
        {
            ThingsModConfig.SetValue(ThingsModConfig.FeatureDefensiveEngineGuardsEnabled, true);

            lifecycleViewport = new SubViewport
            {
                Size = new Vector2I(1920, 1080),
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
            };
            AddChild(lifecycleViewport);

            var (run, _, map) = BuildJourneyRun("JOURNEY_MAP_LIFECYCLE_GUARD", 1, ascension: 0);
            probeInputSync = new PeerInputSynchronizer(RunManager.Instance.NetService)
            {
                mockDelay = _ => Task.CompletedTask,
                mockWaitSmall = () => Task.CompletedTask,
            };
            inputSyncProp.SetValue(RunManager.Instance, probeInputSync);

            NMapScreen zombieScreen = MountRealMapScreen(lifecycleViewport, run, map);
            for (int f = 0; f < 2; f++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            probeInputSync.StartOverridingCursorPositioning(zombieScreen);
            FieldInfo translatorField = typeof(PeerInputSynchronizer).GetField("_cursorTranslator", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Assert(ReferenceEquals(translatorField.GetValue(probeInputSync), zombieScreen),
                "Probe failed to register zombieScreen as PeerInputSynchronizer._cursorTranslator");

            FieldInfo? mapChangedField = typeof(RunManager).GetField("MapChanged", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo? invokeMapChanged = typeof(RunManager).GetMethod("InvokeMapChanged", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            bool HasMapChangedTarget(object target) =>
                mapChangedField?.GetValue(RunManager.Instance) is Delegate d &&
                d.GetInvocationList().Any(item => ReferenceEquals(item.Target, target));

            if (mapChangedField != null)
            {
                Assert(HasMapChangedTarget(zombieScreen),
                    "Expected zombieScreen.OnMapChanged to be subscribed to RunManager.MapChanged after Initialize");
            }

            // Simulate abrupt MP reload / QuickSL teardown WITHOUT calling NMapScreen.CleanUp().
            lifecycleViewport.RemoveChild(zombieScreen);
            zombieScreen.QueueFree();

            if (mapChangedField != null)
            {
                Assert(!HasMapChangedTarget(zombieScreen),
                    "MapScreenLifecycleGuard failed to detach zombieScreen from RunManager.MapChanged on ExitTree");
            }
            Assert(translatorField.GetValue(probeInputSync) == null,
                "MapScreenLifecycleGuard failed to clear PeerInputSynchronizer._cursorTranslator on ExitTree");

            // Queued-for-deletion SetMap and InvokeMapChanged must both no-op cleanly without throwing.
            zombieScreen.SetMap(map, run.Rng.Seed, clearDrawings: false);
            invokeMapChanged?.Invoke(RunManager.Instance, [false]);

            // Wait for Godot to flush QueueFree and dispose zombieScreen (NotificationPredelete).
            for (int f = 0; f < 3; f++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Assert(!GodotObject.IsInstanceValid(zombieScreen),
                "Expected zombieScreen to be fully disposed after QueueFree + process frames");

            // Disposed SetMap must short-circuit cleanly without throwing ObjectDisposedException.
            zombieScreen.SetMap(map, run.Rng.Seed, clearDrawings: false);

            // StartOverridingCursorPositioning must refuse a disposed NMapScreen translator.
            probeInputSync.StartOverridingCursorPositioning(zombieScreen);
            Assert(translatorField.GetValue(probeInputSync) == null,
                "StartOverridingCursorPositioning must reject a disposed NMapScreen cursor translator");

            // Even if a stale disposed NMapScreen remains in _cursorTranslator, PeerInputSynchronizer must sanitize and fall back cleanly.
            var liveRoot = new Control { Size = new Vector2(1920f, 1080f) };
            lifecycleViewport.AddChild(liveRoot);

            translatorField.SetValue(probeInputSync, zombieScreen);
            probeInputSync.SyncLocalMousePos(new Vector2(640f, 360f), liveRoot);
            Assert(translatorField.GetValue(probeInputSync) == null,
                "SyncLocalMousePos failed to clear disposed NMapScreen cursor translator");

            translatorField.SetValue(probeInputSync, zombieScreen);
            probeInputSync.SyncLocalControllerFocus(new Vector2(640f, 360f), liveRoot);
            Assert(translatorField.GetValue(probeInputSync) == null,
                "SyncLocalControllerFocus failed to clear disposed NMapScreen cursor translator");

            translatorField.SetValue(probeInputSync, zombieScreen);
            _ = probeInputSync.GetControlSpaceFocusPosition(RunManager.Instance.NetService.NetId, liveRoot);
            Assert(translatorField.GetValue(probeInputSync) == null,
                "GetControlSpaceFocusPosition failed to clear disposed NMapScreen cursor translator");
        }
        finally
        {
            ThingsModConfig.SetValue(ThingsModConfig.FeatureDefensiveEngineGuardsEnabled, origGuardsEnabled);
            inputSyncProp.SetValue(RunManager.Instance, origInputSync);
            probeInputSync?.Dispose();
            if (lifecycleViewport != null && GodotObject.IsInstanceValid(lifecycleViewport))
            {
                lifecycleViewport.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
    }

    private async Task RenderJourneyMapPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = JourneyMapOutput(root, "preview");
        Directory.CreateDirectory(output);

        RegisterAtlasLoaderOnce();
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();

        var harmony = ApplyJourneyMapPatches();
        RoadHotkeys = new NHotkeyManager();
        AddChild(RoadHotkeys);
        DummyCapstone = new MegaCrit.Sts2.Core.Nodes.Screens.Capstones.NCapstoneContainer();
        AddChild(DummyCapstone);

        try
        {
            var viewport = new SubViewport
            {
                Size = new Vector2I(1920, 1080),
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            };
            AddChild(viewport);

            async Task Capture(string fileName, int waitFrames = 8)
            {
                for (int f = 0; f < waitFrames; f++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);
                using Image img = viewport.GetTexture().GetImage();
                img.SavePng(Path.Combine(output, fileName));
            }

            // Pick a Left-Rail seed AND a Right-Rail seed so we visually audit BOTH mirror orientations!
            string leftSeed = "JOURNEY_RAIL_00_V1";
            string rightSeed = "JOURNEY_RAIL_01_V1";
            for (int k = 0; k < 20; k++)
            {
                string cand = $"JOURNEY_RAIL_{k:D2}_V1";
                var (rTest, _, mTest) = BuildJourneyRun(cand, 1, 0);
                var pTest = JourneyRailwayPlan.Resolve(rTest, mTest)!;
                if (pTest.RailBossCoord.col < pTest.CorridorBossCoord.col) leftSeed = cand;
                else rightSeed = cand;
            }

            // 1. Primary 1080p scroll captures (with mid-journey traveled progress along the railway!)
            var (run, journey, map) = BuildJourneyRun(leftSeed, 1, ascension: 0);
            var plan = JourneyRailwayPlan.Resolve(run, map)!;

            // Simulate having traveled up through Row 1 -> Row 2 -> Mainline stations (including its first horizontal stretch!)
            // so both traveled bronze-glint & untraveled horizontal/vertical rail ink show cleanly!
            var startPath = FindPathToCoord(map, plan.StationCoords[0]);
            foreach (MapCoord c in startPath)
                run.AddVisitedMapCoord(c);
            for (int s = 1; s <= 6 && s < plan.StationCoords.Count; s++)
                run.AddVisitedMapCoord(plan.StationCoords[s]);

            NMapScreen screen = MountRealMapScreen(viewport, run, map);
            var mapContainer = screen.GetNode<Control>("TheMap");

            // Top view (Dual Bosses + Railway into Sun & Moon + Corridor into Imagination Beast + Map Legend)
            mapContainer.Position = new Vector2(0f, 1760f);
            await Capture("journey_map_top_1080p.png", 10);

            // Middle view (9-col scroll + curving double rails + wooden sleepers + station medallions + crossroad locks)
            mapContainer.Position = new Vector2(0f, 640f);
            await Capture("journey_map_mid_1080p.png", 10);

            // Bottom view (Row 1-5 + incoming margin railway stub curving into Row 3 Starting Station + Ancient)
            mapContainer.Position = new Vector2(0f, -460f);
            await Capture("journey_map_bot_1080p.png", 10);

            // 2. A10 Double-Boss Celestial Bridge preview (after defeating Rail Boss “日与月”, Corridor Boss unlocks!)
            var (runA10, journeyA10, mapA10) = BuildJourneyRun(leftSeed, 1, ascension: 10);
            var planA10 = JourneyRailwayPlan.Resolve(runA10, mapA10)!;
            foreach (MapCoord c in FindPathToCoord(mapA10, planA10.StationCoords[0]))
                runA10.AddVisitedMapCoord(c);
            for (int s = 1; s < planA10.StationCoords.Count; s++)
                runA10.AddVisitedMapCoord(planA10.StationCoords[s]);
            runA10.AddVisitedMapCoord(mapA10.SecondBossMapPoint!.coord);
            runA10.AppendToMapPointHistory(MapPointType.Boss, RoomType.Boss, journeyA10.SecondBossEncounter!.Id);

            screen.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            screen = MountRealMapScreen(viewport, runA10, mapA10);
            screen.GetNode<Control>("TheMap").Position = new Vector2(0f, 1760f);
            await Capture("journey_map_a10_bridge_1080p.png", 10);

            // 3. Opposite-side (Right-Rail) Top View check
            var (runR, _, mapR) = BuildJourneyRun(rightSeed, 1, ascension: 0);
            screen.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            screen = MountRealMapScreen(viewport, runR, mapR);
            screen.GetNode<Control>("TheMap").Position = new Vector2(0f, 1760f);
            await Capture("journey_map_alt_side_top_1080p.png", 10);

            // 4. Full-height scroll overview: 3 exact real-1080p scroll slices (dy = 1080px each) with Legend/UI hidden for seamless stitching!
            screen.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            screen = MountRealMapScreen(viewport, run, map);
            foreach (string uiName in new[] { "MapLegend", "DrawingTools", "ShareButton", "Back" })
            {
                if (screen.GetNodeOrNull<Control>(uiName) is { } uiCtrl)
                    uiCtrl.Visible = false;
            }
            var mcFull = screen.GetNode<Control>("TheMap");
            mcFull.Position = new Vector2(0f, 1760f);
            await Capture("scroll_slice_0.png", 8);
            mcFull.Position = new Vector2(0f, 680f);
            await Capture("scroll_slice_1.png", 8);
            mcFull.Position = new Vector2(0f, -400f);
            await Capture("scroll_slice_2.png", 8);

            // 5. Bonus: Greedy Tome Infinite Library Background 1080p capture
            var bgViewport = new SubViewport
            {
                Size = new Vector2I(1920, 1080),
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            };
            AddChild(bgViewport);
            var greedyBg = GD.Load<PackedScene>("res://scenes/backgrounds/things_greedy_tome_elite/things_greedy_tome_elite_background.tscn").Instantiate<Control>();
            var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_greedy_tome_elite/layers/things_greedy_tome_elite_bg_00_a.tscn").Instantiate<Control>();
            var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_greedy_tome_elite/layers/things_greedy_tome_elite_fg_a.tscn").Instantiate<Control>();
            bgViewport.AddChild(greedyBg);
            greedyBg.GetNode<Control>("%Layer_00").AddChild(bgLayer);
            greedyBg.GetNode<Control>("%Foreground").AddChild(fgLayer);
            greedyBg.Position = new Vector2(960f, 540f);
            for (int f = 0; f < 8; f++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            RenderingServer.ForceDraw(false);
            using (Image libImg = bgViewport.GetTexture().GetImage())
            {
                libImg.SavePng(Path.Combine(output, "greedy_tome_library_1080p.png"));
            }
            bgViewport.QueueFree();
            viewport.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            GD.Print($"Journey 9-col Railway & Dual-Boss preview render: PASS (6 captures -> {output})");
        }
        finally
        {
            harmony.UnpatchAll("Things.JourneyMap.Probe");
        }
    }

    private static List<MapCoord> FindPathToCoord(ActMap map, MapCoord target)
    {
        var parentOf = new Dictionary<MapCoord, MapCoord>();
        var queue = new Queue<MapPoint>();
        queue.Enqueue(map.StartingMapPoint);
        parentOf[map.StartingMapPoint.coord] = map.StartingMapPoint.coord;

        while (queue.Count > 0)
        {
            MapPoint cur = queue.Dequeue();
            if (cur.coord == target)
                break;
            foreach (MapPoint child in cur.Children)
            {
                if (!parentOf.ContainsKey(child.coord))
                {
                    parentOf[child.coord] = cur.coord;
                    queue.Enqueue(child);
                }
            }
        }

        var result = new List<MapCoord>();
        if (!parentOf.ContainsKey(target))
            return result;

        MapCoord walk = target;
        while (walk != map.StartingMapPoint.coord)
        {
            result.Add(walk);
            walk = parentOf[walk];
        }
        result.Add(map.StartingMapPoint.coord);
        result.Reverse();
        return result;
    }
}
