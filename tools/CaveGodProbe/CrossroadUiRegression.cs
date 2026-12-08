using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Map;
using STS2_Things.Modifiers;

public partial class CaveGodProbeNode
{
    private static NHotkeyManager? RoadHotkeys;
    private static bool RoadHotkeyGetter(ref NHotkeyManager? __result){__result=RoadHotkeys;return false;}
    private static bool RoadDrawingMode(ref DrawingMode __result){__result=DrawingMode.None;return false;}
    private static bool RoadPopupFactory(ref NGenericPopup? __result)
    {
        __result=GD.Load<PackedScene>("res://scenes/ui/generic_popup.tscn").Instantiate<NGenericPopup>();
        void HideHints(Node node)
        {
            if(node is NHotkeyIcon hint)hint.Visible=false;
            foreach(var child in node.GetChildren())HideHints(child);
        }
        HideHints(__result);return false;
    }
    private static bool RoadPreviewSetMap(NMapScreen __instance)
    {
        if(__instance is not CrossroadPreviewScreen screen)return true;
        screen.Populate();return false;
    }
    private static bool RoadPreviewInitialize(NMapScreen __instance) => __instance is not CrossroadPreviewScreen;

    private async Task VerifyCrossroadUi()
    {
        string root=Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"),"../.."));
        string output=Path.Combine(root,"build/crossroads-20261003");Directory.CreateDirectory(output);
        Type? atlasType=typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
        ResourceFormatLoader? atlas=atlasType==null?null:(ResourceFormatLoader)Activator.CreateInstance(atlasType)!;
        if(atlas!=null)ResourceLoader.AddResourceFormatLoader(atlas,true);
        SaveManager.Instance.InitPrefsDataForTest();SaveManager.Instance.SettingsSave.Language="zhs";LocManager.Initialize();
        var harmony=new Harmony("Things.Crossroads.UiProbe");
        foreach(var name in new[]{"CrossroadMapOwnerPatch","CrossroadMapDisplayPatch"})
            harmony.CreateClassProcessor(ImplementationAssembly.GetType("STS2_Things.Map."+name,true)!).Patch();
        harmony.Patch(AccessTools.PropertyGetter(typeof(NHotkeyManager),nameof(NHotkeyManager.Instance)),prefix:new HarmonyMethod(typeof(CaveGodProbeNode),nameof(RoadHotkeyGetter)));
        harmony.Patch(AccessTools.Method(typeof(NMapDrawings),nameof(NMapDrawings.GetLocalDrawingMode)),prefix:new HarmonyMethod(typeof(CaveGodProbeNode),nameof(RoadDrawingMode)));
        harmony.Patch(AccessTools.Method(typeof(NGenericPopup),nameof(NGenericPopup.Create)),prefix:new HarmonyMethod(typeof(CaveGodProbeNode),nameof(RoadPopupFactory)));
        harmony.Patch(AccessTools.Method(typeof(NMapScreen),nameof(NMapScreen.SetMap)),prefix:new HarmonyMethod(typeof(CaveGodProbeNode),nameof(RoadPreviewSetMap)));
        harmony.Patch(AccessTools.Method(typeof(NMapScreen),nameof(NMapScreen.Initialize)),prefix:new HarmonyMethod(typeof(CaveGodProbeNode),nameof(RoadPreviewInitialize)));
        var player=Player.CreateForNewRun<Ironclad>(UnlockState.all,1);
        var ledger=ModelDb.Modifier<ThingsCrossroads>().ToMutable();
        var run=RunState.CreateForTest([player],modifiers:[ledger],seed:"crossroads-ui");
        var map=run.Act.CreateMap(run,false);run.Map=map;((ThingsCrossroads)ledger).Bind(run);
        var plan=((ThingsCrossroads)ledger).EnsurePlan(run,map,0)!;var road=plan.Roads[0];
        run.AddVisitedMapCoord(road.A);player.Gold=125;LocalContext.NetId=1;
        var net=new NetSingleplayerGameService();var queue=new ActionQueueSet(run.Players);
        var executor=new ActionExecutor(queue);executor.Unpause();queue.UnpauseAllPlayerQueues();
        var buffer=new RunLocationTargetedMessageBuffer(net);
        var sync=new ActionQueueSynchronizer(run,queue,buffer,net);
        typeof(RunManager).GetProperty(nameof(RunManager.ActionQueueSynchronizer))!.SetValue(RunManager.Instance,sync);

        var viewport=new SubViewport{Size=new Vector2I(1400,1000),Disable3D=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};AddChild(viewport);
        viewport.AddChild(new ColorRect{Size=new Vector2(1400,1000),Color=run.Act.MapBgColor,MouseFilter=Control.MouseFilterEnum.Ignore});
        RoadHotkeys=new NHotkeyManager();viewport.AddChild(RoadHotkeys);
        var screen=new CrossroadPreviewScreen{Run=run,ActMap=map,Size=new Vector2(1400,1000)};viewport.AddChild(screen);
        screen.Initialize(run);screen.SetMap(map,run.Rng.Seed,false);
        var modal=new NModalContainer{Size=new Vector2(1400,1000),MouseFilter=Control.MouseFilterEnum.Ignore};
        modal.AddChild(new ColorRect{Name="Backstop",Size=new Vector2(1400,1000),Color=new Color(0,0,0,0),Visible=false});viewport.AddChild(modal);
        async Task Capture(string name)
        {
            for(int frame=0;frame<24;frame++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            RenderingServer.ForceDraw(false);using var image=viewport.GetTexture().GetImage();image.SavePng(Path.Combine(output,name+".png"));
        }
        NCrossroadButton Button(CrossroadRecord? selected=null)
        {
            selected??=road;
            return screen.GetNode<NCrossroadButton>($"TheMap/Points/ThingsCrossroads/Road_{selected.Row}_{selected.Left}_{selected.Right}");
        }
        async Task SetCurrent(MapCoord? coord)
        {
            run.ClearVisitedMapCoordsDebug();
            if(coord.HasValue)run.AddVisitedMapCoord(coord.Value);
            for(int frame=0;frame<2;frame++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        }
        async Task AssertUnavailable(string state)
        {
            Assert(!Button().IsEnabled&&Button().FocusMode==Control.FocusModeEnum.None&&Button().MouseFilter==Control.MouseFilterEnum.Ignore,
                $"Lock is interactive {state}");
            Task ignored=Button().Activate!();
            Assert(modal.OpenModal==null,$"Lock opens a popup {state}");
            await ignored;
        }
        void AssertAligned()
        {
            var layer=screen.GetNode<NCrossroadLayer>("TheMap/Points/ThingsCrossroads");
            Assert(layer.ZIndex==0&&layer.ZAsRelative,$"Crossroad layer must stay at relative ZIndex 0 (got {layer.ZIndex}, ZAsRelative={layer.ZAsRelative})");
            var nodes=screen.GetNode<Control>("TheMap/Points").GetChildren().OfType<NMapPoint>().ToDictionary(p=>p.Point.coord);
            var segments=plan.Roads.Select(r=>(Start:nodes[r.A].GetGlobalRect().GetCenter(),End:nodes[r.B].GetGlobalRect().GetCenter())).ToArray();
            int minButtonIndex=int.MaxValue;
            foreach(var candidate in plan.Roads)
            {
                var btn=Button(candidate);
                Assert(btn.ZIndex==0&&btn.ZAsRelative,$"Crossroad lock button must stay at relative ZIndex 0 so it never bleeds over Deck View / Capstone screens (got ZIndex={btn.ZIndex}, ZAsRelative={btn.ZAsRelative})");
                minButtonIndex=Math.Min(minButtonIndex,btn.GetIndex());
                Vector2 expected=(nodes[candidate.A].GetGlobalRect().GetCenter()+nodes[candidate.B].GetGlobalRect().GetCenter())/2;
                Assert(btn.GetGlobalRect().GetCenter().DistanceTo(expected)<0.5f,"Lock misses node centers after map scaling/scrolling");
            }
            var visibleDots=layer.GetChildren().OfType<TextureRect>().Where(dot=>dot.Visible).ToArray();
            Assert(visibleDots.Length>0,"Crossroad layer must render visible path dots");
            foreach(var dot in visibleDots)
            {
                Assert(dot.ZIndex==0&&dot.ZAsRelative,$"Crossroad dot must stay at relative ZIndex 0 (got {dot.ZIndex})");
                Assert(dot.GetIndex()<minButtonIndex,$"Crossroad dot (child {dot.GetIndex()}) must stay behind lock buttons (min button child {minButtonIndex})");
                Assert(dot.Texture!=null&&!dot.Texture.ResourcePath.Contains("missing_",StringComparison.OrdinalIgnoreCase)&&dot.Texture.GetWidth()<=64,
                    $"Crossroad dot loaded missing/fallback texture: {dot.Texture?.ResourcePath} ({dot.Texture?.GetWidth()}x{dot.Texture?.GetHeight()})");
                Vector2 center=dot.GetGlobalTransform()*(dot.Size/2);
                float distance=segments.Min(s=>Geometry2D.GetClosestPointToSegment(center,s.Start,s.End).DistanceTo(center));
                Assert(distance<0.5f,"Path dots do not follow the line between node centers");
            }
        }
        ActionExecutor? mpExecutor=null;
        ActionQueueSynchronizer? mpSync=null;
        try
        {
            await Capture("map-locked");
            for(int redraw=0;redraw<3;redraw++)
            {
                var retiring=screen.GetNode<Control>("TheMap/Points").GetChildren().OfType<NMapPoint>()
                    .Where(point=>!point.IsQueuedForDeletion()).ToArray();
                screen.SetMap(map,run.Rng.Seed,false);
                Assert(retiring.All(point=>point.IsQueuedForDeletion()),"Fixture must preserve native deferred map-point deletion");
                var layers=screen.GetNode<Control>("TheMap/Points").GetChildren().OfType<NCrossroadLayer>().ToArray();
                Assert(layers.Length==1&&!layers[0].IsQueuedForDeletion(),"Redrawing leaves a retired crossroad layer attached");
                var attached=(Dictionary<MapCoord,NMapPoint>)typeof(NCrossroadLayer).GetField("_points",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(layers[0])!;
                Assert(attached.Values.All(point=>!point.IsQueuedForDeletion()),"Crossroads retained a map point awaiting deletion");
            }
            await Capture("map-redrawn-same-frame");
            AssertAligned();
            // Verify a sibling Capstone-like screen rendered after NMapScreen at ZIndex 0
            // completely occludes every Crossroad lock button (zero bleed-through over Deck View).
            {
                Color coverColor = new(0.18f, 0.08f, 0.22f, 1f);
                var capstoneCover = new ColorRect
                {
                    Name = "MockCapstoneOverlay",
                    Size = new Vector2(1400, 1000),
                    Color = coverColor,
                    ZIndex = 0,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                viewport.AddChild(capstoneCover);
                for (int frame = 0; frame < 4; frame++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);
                using var coveredImage = viewport.GetTexture().GetImage();
                foreach (var candidate in plan.Roads)
                {
                    Rect2 rect = Button(candidate).GetGlobalRect();
                    for (int dy = -20; dy <= 20; dy += 10)
                    for (int dx = -20; dx <= 20; dx += 10)
                    {
                        int px = Math.Clamp((int)MathF.Round(rect.GetCenter().X) + dx, 0, coveredImage.GetWidth() - 1);
                        int py = Math.Clamp((int)MathF.Round(rect.GetCenter().Y) + dy, 0, coveredImage.GetHeight() - 1);
                        Color sample = coveredImage.GetPixel(px, py);
                        float diff = MathF.Max(MathF.Abs(sample.R - coverColor.R),
                            MathF.Max(MathF.Abs(sample.G - coverColor.G), MathF.Abs(sample.B - coverColor.B)));
                        Assert(diff < 0.02f,
                            $"Crossroad lock bled through ZIndex-0 sibling overlay at ({px},{py}): sample={sample}, expected={coverColor}");
                    }
                }
                viewport.RemoveChild(capstoneCover);
                capstoneCover.Free();
            }
            // The real native map points can shift when their center anchors or
            // viewport layout settle after SetMap. Locks and dotted routes must
            // follow the live room positions, not their initial screen coords.
            var dynamicPoints = screen.GetNode<Control>("TheMap/Points")
                .GetChildren().OfType<NMapPoint>().ToArray();
            foreach (var point in dynamicPoints) point.Position += new Vector2(93, -67);
            for (int frame = 0; frame < 2; frame++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            AssertAligned();
            await Capture("map-layout-shifted");
            foreach (var point in dynamicPoints) point.Position -= new Vector2(93, -67);
            for (int frame = 0; frame < 2; frame++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            AssertAligned();
            var failures=new List<string>();
            var nodes=screen.GetNode<Control>("TheMap/Points").GetChildren().OfType<NMapPoint>().ToDictionary(p=>p.Point.coord);
            foreach(var candidate in plan.Roads)
            {
                Vector2 expected=(nodes[candidate.A].GetGlobalRect().GetCenter()+nodes[candidate.B].GetGlobalRect().GetCenter())/2;
                float offset=Button(candidate).GetGlobalRect().GetCenter().DistanceTo(expected);
                if(offset>0.5f)failures.Add($"Lock/path midpoint misses native node centers by {offset:F2} px");
            }
            var remote=plan.Roads.First(r=>!r.Touches(run.CurrentMapCoord!.Value));
            var remoteButton=Button(remote);
            Task remoteClick=remoteButton.Activate!();
            if(modal.OpenModal is NGenericPopup remotePopup)
            {
                failures.Add("A lock opened a popup before reaching either endpoint");
                var remoteControls=remotePopup.GetNode<NVerticalPopup>("VerticalPopup");
                remoteControls.NoButton.EmitSignal(NClickableControl.SignalName.Released,remoteControls.NoButton);
            }
            await remoteClick;
            if(remoteButton.IsEnabled||remoteButton.FocusMode!=Control.FocusModeEnum.None||remoteButton.MouseFilter!=Control.MouseFilterEnum.Ignore)
                failures.Add("A distant lock still accepts mouse/controller interaction");
            Assert(failures.Count==0,string.Join("; ",failures));
            AssertAligned();
            var mapControl=screen.GetNode<Control>("TheMap");
            mapControl.Position=new Vector2(75,-135);mapControl.Scale=new Vector2(.85f,.85f);
            AssertAligned();
            mapControl.Position=Vector2.Zero;mapControl.Scale=Vector2.One;
            await SetCurrent(null);await AssertUnavailable("before entering the map");
            await SetCurrent(road.B);
            Assert(Button().IsEnabled,"Arrival at the right endpoint did not enable the lock without rebuilding the map");
            Task fromRight=Button().Activate!();
            var rightControls=((NGenericPopup)modal.OpenModal!).GetNode<NVerticalPopup>("VerticalPopup");
            Assert(rightControls.YesButton.IsEnabled,"Right endpoint cannot unlock an affordable route");
            rightControls.NoButton.EmitSignal(NClickableControl.SignalName.Released,rightControls.NoButton);await fromRight;
            await SetCurrent(remote.A);await AssertUnavailable("after leaving its endpoint");
            await SetCurrent(road.A);
            typeof(NMapScreen).GetProperty(nameof(NMapScreen.IsTravelEnabled))!.SetValue(screen,false);
            for(int frame=0;frame<2;frame++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await AssertUnavailable("before finishing the endpoint room");
            typeof(NMapScreen).GetProperty(nameof(NMapScreen.IsTravelEnabled))!.SetValue(screen,true);
            for(int frame=0;frame<2;frame++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Assert(Button().IsEnabled,"Left endpoint did not become interactive after finishing its room");
            Task pending=Button().Activate!();await Capture("popup-confirm");
            var popup=(NGenericPopup)modal.OpenModal!;var controls=popup.GetNode<NVerticalPopup>("VerticalPopup");
            Assert(controls.YesButton.IsEnabled,"Affordable route cannot be confirmed");
            controls.NoButton.EmitSignal(NClickableControl.SignalName.Released,controls.NoButton);await pending;
            Assert(player.Gold==125&&!road.IsOpen,"Cancel changed money or route");
            player.Gold=49;pending=Button().Activate!();await Capture("popup-insufficient");
            controls=((NGenericPopup)modal.OpenModal!).GetNode<NVerticalPopup>("VerticalPopup");
            Assert(!controls.YesButton.IsEnabled,"Insufficient-gold confirm is enabled");
            controls.NoButton.EmitSignal(NClickableControl.SignalName.Released,controls.NoButton);await pending;
            player.Gold=125;pending=Button().Activate!();
            controls=((NGenericPopup)modal.OpenModal!).GetNode<NVerticalPopup>("VerticalPopup");
            controls.YesButton.EmitSignal(NClickableControl.SignalName.Released,controls.YesButton);await pending;
            await executor.FinishedExecutingActions();await Capture("map-unlocked");
            Assert(player.Gold==75&&road.IsOpen&&run.CurrentMapCoord==road.A,"Confirmation did not unlock exactly once without automatic travel");
            AssertAligned();
            run.AddVisitedMapCoord(road.B);
            for(int frame=0;frame<2;frame++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await AssertUnavailable("at the visited destination of an open road");

            // Act 2 pricing (75 Gold) UI verification.
            run.CurrentActIndex=1;
            var act2Map=new CrossroadFixtureMap();
            run.Map=act2Map;screen.ActMap=act2Map;
            var act2Plan=((ThingsCrossroads)ledger).EnsurePlan(run,act2Map,1)!;
            var act2Road=act2Plan.Roads[0];
            screen.SetMap(act2Map,run.Rng.Seed,false);
            await SetCurrent(act2Road.A);
            player.Gold=74;
            pending=Button(act2Road).Activate!();
            for(int frame=0;frame<2;frame++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            controls=((NGenericPopup)modal.OpenModal!).GetNode<NVerticalPopup>("VerticalPopup");
            Assert(!controls.YesButton.IsEnabled,"Act 2 confirm must be disabled below 75 Gold");
            Assert(controls.GetNode<RichTextLabel>("Description").Text.Contains("75",StringComparison.Ordinal),
                "Act 2 popup description did not show 75 Gold price");
            controls.NoButton.EmitSignal(NClickableControl.SignalName.Released,controls.NoButton);await pending;
            player.Gold=75;
            pending=Button(act2Road).Activate!();
            for(int frame=0;frame<2;frame++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            controls=((NGenericPopup)modal.OpenModal!).GetNode<NVerticalPopup>("VerticalPopup");
            Assert(controls.YesButton.IsEnabled,"Act 2 confirm must be enabled at 75 Gold");
            controls.YesButton.EmitSignal(NClickableControl.SignalName.Released,controls.YesButton);await pending;
            await executor.FinishedExecutingActions();
            for(int frame=0;frame<2;frame++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Assert(player.Gold==0&&act2Road.IsOpen,"Act 2 confirm did not deduct 75 Gold and open the road");

            // Multiplayer (2 players) strict all-must-afford UI & dual-deduction verification.
            var mpP1=Player.CreateForNewRun<Ironclad>(UnlockState.all,1);
            var mpP2=Player.CreateForNewRun<Silent>(UnlockState.all,2);
            var mpLedger=(ThingsCrossroads)ModelDb.Modifier<ThingsCrossroads>().ToMutable();
            var mpRun=RunState.CreateForTest([mpP1,mpP2],modifiers:[mpLedger],seed:"crossroads-ui-mp");
            var mpMap=new CrossroadFixtureMap();mpRun.Map=mpMap;mpLedger.Bind(mpRun);
            var mpPlan=mpLedger.EnsurePlan(mpRun,mpMap,0)!;var mpRoad=mpPlan.Roads[0];
            mpRun.AddVisitedMapCoord(mpRoad.A);LocalContext.NetId=1;
            var mpNet=new NetSingleplayerGameService();var mpQueue=new ActionQueueSet(mpRun.Players);
            mpExecutor=new ActionExecutor(mpQueue);mpExecutor.Unpause();mpQueue.UnpauseAllPlayerQueues();
            var mpBuffer=new RunLocationTargetedMessageBuffer(mpNet);
            mpSync=new ActionQueueSynchronizer(mpRun,mpQueue,mpBuffer,mpNet);
            typeof(RunManager).GetProperty(nameof(RunManager.ActionQueueSynchronizer))!.SetValue(RunManager.Instance,mpSync);
            screen.Run=mpRun;screen.ActMap=mpMap;
            screen.Initialize(mpRun);screen.SetMap(mpMap,mpRun.Rng.Seed,false);
            for(int frame=0;frame<2;frame++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            mpP1.Gold=125;mpP2.Gold=49;
            pending=Button(mpRoad).Activate!();
            for(int frame=0;frame<2;frame++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            controls=((NGenericPopup)modal.OpenModal!).GetNode<NVerticalPopup>("VerticalPopup");
            Assert(!controls.YesButton.IsEnabled,"MP confirm must be disabled when a teammate lacks Gold");
            string mpPoorText=controls.GetNode<RichTextLabel>("Description").Text;
            Assert(mpPoorText.Contains("50",StringComparison.Ordinal)&&mpPoorText.Contains("49",StringComparison.Ordinal),
                $"MP insufficient popup must show required toll and short teammate gold, got: {mpPoorText}");
            controls.NoButton.EmitSignal(NClickableControl.SignalName.Released,controls.NoButton);await pending;
            Assert(mpP1.Gold==125&&mpP2.Gold==49&&!mpRoad.IsOpen,"MP cancel mutated gold or road");

            mpP2.Gold=80;
            pending=Button(mpRoad).Activate!();
            for(int frame=0;frame<2;frame++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            controls=((NGenericPopup)modal.OpenModal!).GetNode<NVerticalPopup>("VerticalPopup");
            Assert(controls.YesButton.IsEnabled,"MP confirm must be enabled when all players can afford");
            string mpAskText=controls.GetNode<RichTextLabel>("Description").Text;
            Assert(mpAskText.Contains("50",StringComparison.Ordinal),$"MP confirm popup missing price: {mpAskText}");
            controls.YesButton.EmitSignal(NClickableControl.SignalName.Released,controls.YesButton);await pending;
            await mpExecutor.FinishedExecutingActions();
            Assert(mpRoad.IsOpen&&mpP1.Gold==75&&mpP2.Gold==30,
                $"MP confirm did not deduct 50 Gold from every player (got p1={mpP1.Gold}, p2={mpP2.Gold})");

            await VerifyCrossroadProposalHudPreviewAsync(root, output);

            GD.Print("CROSSROADS_UI_PASS node alignment, scaled/scrolled map, endpoint-only mouse/controller interaction, both endpoints, room completion, native dialog, cancel, insufficient funds, gold spending, act 2 pricing, multiplayer all-afford/dual-deduct UI, proposal HUD preview (zero CanvasLayer / ZIndex 0 / non-overlap / occlusion), unlocked map");
        }
        finally
        {
            viewport.QueueFree();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(atlas!=null)ResourceLoader.RemoveResourceFormatLoader(atlas);
            mpSync?.Dispose();mpExecutor?.Cancel();
            sync.Dispose();executor.Cancel();RoadHotkeys=null;harmony.UnpatchAll(harmony.Id);
        }
    }

    private async Task VerifyCrossroadProposalHudPreviewAsync(string root, string output)
    {
        var hudViewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(hudViewport);

        try
        {
            // Simulated merchant-room backdrop + top bar clearance guide so TopMargin = 98 reads clearly at 1920x1080.
            var backdrop = new ColorRect
            {
                Size = new Vector2(1920f, 1080f),
                Color = new Color(0.075f, 0.088f, 0.118f, 1f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            hudViewport.AddChild(backdrop);

            var merchantRug = new ColorRect
            {
                Position = new Vector2(180f, 220f),
                Size = new Vector2(1180f, 700f),
                Color = new Color(0.165f, 0.102f, 0.114f, 0.72f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            hudViewport.AddChild(merchantRug);

            var rugBorder = new Panel
            {
                Position = new Vector2(180f, 220f),
                Size = new Vector2(1180f, 700f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            rugBorder.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new Color(0f, 0f, 0f, 0f),
                BorderColor = new Color(0.58f, 0.44f, 0.24f, 0.45f),
                BorderWidthLeft = 2,
                BorderWidthTop = 2,
                BorderWidthRight = 2,
                BorderWidthBottom = 2,
                CornerRadiusTopLeft = 10,
                CornerRadiusTopRight = 10,
                CornerRadiusBottomLeft = 10,
                CornerRadiusBottomRight = 10,
            });
            hudViewport.AddChild(rugBorder);

            var topBar = new ColorRect
            {
                Position = Vector2.Zero,
                Size = new Vector2(1920f, 74f),
                Color = new Color(0.045f, 0.055f, 0.078f, 0.92f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            hudViewport.AddChild(topBar);
            hudViewport.AddChild(new ColorRect
            {
                Position = new Vector2(0f, 74f),
                Size = new Vector2(1920f, 2f),
                Color = new Color(0.847f, 0.694f, 0.369f, 0.45f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });

            Font? previewFont = ResourceLoader.Exists("res://fonts/zhs/SourceHanSerifSC-Medium.otf")
                ? ResourceLoader.Load<Font>("res://fonts/zhs/SourceHanSerifSC-Medium.otf", null, ResourceLoader.CacheMode.Reuse)
                : null;
            var topBarLabel = new Label
            {
                Position = new Vector2(36f, 20f),
                Text = "铁甲战士   ·   金币 125   ·   第 1 幕 · 商店（多人 3P，1 名队友掉线）",
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            if (previewFont != null)
                topBarLabel.AddThemeFontOverride("font", previewFont);
            topBarLabel.AddThemeFontSizeOverride("font_size", 20);
            topBarLabel.AddThemeColorOverride("font_color", new Color(0.88f, 0.85f, 0.78f, 0.88f));
            hudViewport.AddChild(topBarLabel);

            var rugHint = new Label
            {
                Position = new Vector2(220f, 540f),
                Size = new Vector2(1100f, 44f),
                HorizontalAlignment = HorizontalAlignment.Center,
                Text = "商店货架区域（模拟 1920×1080 离屏背景，用于核验右上角投票卡与顶部提示条排版）",
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            if (previewFont != null)
                rugHint.AddThemeFontOverride("font", previewFont);
            rugHint.AddThemeFontSizeOverride("font_size", 19);
            rugHint.AddThemeColorOverride("font_color", new Color(0.82f, 0.74f, 0.64f, 0.42f));
            hudViewport.AddChild(rugHint);

            var waitingState = new CrossroadProposalViewState(
                ProposalId: 7U,
                ProposerNetId: 2UL,
                ProposerName: "静默猎手",
                ActIndex: 0,
                From: new MapCoord(2, 3),
                To: new MapCoord(4, 3),
                DestinationRoomType: MapPointType.RestSite,
                DestinationRoomName: "休息处",
                Price: 50,
                RequiredPayerIds: [1UL, 2UL],
                AgreedPayerIds: [2UL],
                TotalRunPlayerCount: 3,
                ExemptedDisconnectedCount: 1,
                RemainingSeconds: 22.4f,
                TotalTimeoutSeconds: 30f,
                IsLocalProposer: false,
                IsLocalRequiredPayer: true,
                HasLocalAgreed: false,
                IsLocalCancelPending: false,
                IsCommitting: false,
                IsLocalShopBusy: false,
                LocalGold: 125);
            const string sampleToast = "已暂锁商店购买与药水使用，等待队友确认开通横路";

            NCrossroadProposalHud hud = NCrossroadProposalHud.CreatePreview(
                waitingState,
                sampleToast,
                CrossroadToastTone.Warning);
            hudViewport.AddChild(hud);

            async Task PumpFrames(int count = 6)
            {
                for (int frame = 0; frame < count; frame++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);
            }

            static void AssertNoCanvasLayerAndZeroZ(Node node)
            {
                Assert(node is not CanvasLayer,
                    $"NCrossroadProposalHud must not use CanvasLayer (found {node.Name})");
                if (node is CanvasItem item)
                {
                    Assert(item.ZIndex == 0 && item.ZAsRelative,
                        $"NCrossroadProposalHud node {node.Name} must keep relative ZIndex 0 (got ZIndex={item.ZIndex}, ZAsRelative={item.ZAsRelative})");
                }
                foreach (Node child in node.GetChildren())
                    AssertNoCanvasLayerAndZeroZ(child);
            }

            await PumpFrames(8);
            AssertNoCanvasLayerAndZeroZ(hud);

            var card = hud.GetNode<PanelContainer>("ProposalCard");
            var toast = hud.GetNode<PanelContainer>("CrossroadToastBanner");
            Assert(card.Visible, "ProposalCard must be visible in waiting-to-vote preview");
            Assert(toast.Visible, "CrossroadToastBanner must be visible when sample toast is set");

            Rect2 cardRect = card.GetGlobalRect();
            Rect2 toastRect = toast.GetGlobalRect();
            Assert(cardRect.Position.Y >= 90f && cardRect.End.X <= 1920f && cardRect.End.Y <= 1080f && cardRect.Size.X >= 400f,
                $"ProposalCard bounds out of 1920x1080 safe area: {cardRect}");
            Assert(toastRect.Position.Y >= 90f && toastRect.Position.X >= 0f && toastRect.End.X <= 1920f,
                $"CrossroadToastBanner bounds out of 1920x1080 safe area: {toastRect}");
            Assert(!toastRect.Intersects(cardRect),
                $"Toast banner overlapped ProposalCard at 1920x1080: toast={toastRect}, card={cardRect}");

            Button agreeBtn = card.FindChild("AgreeButton", recursive: true, owned: false) as Button
                ?? throw new InvalidOperationException("Missing AgreeButton inside NCrossroadProposalHud");
            Button declineBtn = card.FindChild("DeclineButton", recursive: true, owned: false) as Button
                ?? throw new InvalidOperationException("Missing DeclineButton inside NCrossroadProposalHud");
            Button cancelBtn = card.FindChild("CancelButton", recursive: true, owned: false) as Button
                ?? throw new InvalidOperationException("Missing CancelButton inside NCrossroadProposalHud");
            Assert(agreeBtn.Visible && !agreeBtn.Disabled && agreeBtn.Size.Y >= 45.5f &&
                   agreeBtn.Text.Contains("同意并锁店", StringComparison.Ordinal),
                $"AgreeButton contract mismatch: visible={agreeBtn.Visible}, disabled={agreeBtn.Disabled}, size={agreeBtn.Size}, text='{agreeBtn.Text}'");
            Assert(declineBtn.Visible && !declineBtn.Disabled && declineBtn.Size.Y >= 45.5f &&
                   declineBtn.Text.Contains("拒绝", StringComparison.Ordinal),
                $"DeclineButton contract mismatch: visible={declineBtn.Visible}, disabled={declineBtn.Disabled}, size={declineBtn.Size}, text='{declineBtn.Text}'");
            Assert(!cancelBtn.Visible, "CancelButton must be hidden before local player agrees");

            string previewsDir = Path.Combine(root, "docs", "previews");
            Directory.CreateDirectory(previewsDir);
            string canonicalPreviewPath = Path.Combine(previewsDir, "crossroad_mp_proposal_hud_preview.png");
            using (Image waitingImg = hudViewport.GetTexture().GetImage())
            {
                Assert(waitingImg.GetWidth() == 1920 && waitingImg.GetHeight() == 1080,
                    $"Expected 1920x1080 HUD preview, got {waitingImg.GetWidth()}x{waitingImg.GetHeight()}");
                Assert(waitingImg.SavePng(canonicalPreviewPath) == Error.Ok,
                    $"Failed to save {canonicalPreviewPath}");
                Assert(waitingImg.SavePng(Path.Combine(output, "mp-proposal-hud-waiting.png")) == Error.Ok,
                    "Failed to save mp-proposal-hud-waiting.png");
            }

            // Locked / urgent countdown state (<= 6s) -> shows CancelButton only.
            hud.RenderPreviewState(
                waitingState with { HasLocalAgreed = true, RemainingSeconds = 5.2f },
                "已同意横路提议，等待队友确认",
                CrossroadToastTone.Info);
            await PumpFrames(4);
            AssertNoCanvasLayerAndZeroZ(hud);
            Assert(!agreeBtn.Visible && !declineBtn.Visible && cancelBtn.Visible && !cancelBtn.Disabled &&
                   cancelBtn.Text.Contains("取消", StringComparison.Ordinal),
                "Locked HUD state must show enabled CancelButton only");
            using (Image lockedImg = hudViewport.GetTexture().GetImage())
                lockedImg.SavePng(Path.Combine(output, "mp-proposal-hud-locked.png"));

            // Cancel-pending state disables CancelButton while lock remains held awaiting Host ack.
            hud.RenderPreviewState(waitingState with { HasLocalAgreed = true, IsLocalCancelPending = true });
            await PumpFrames(2);
            Assert(cancelBtn.Visible && cancelBtn.Disabled, "CancelButton must disable while cancel request is in flight");

            // Busy / insufficient-gold states disable AgreeButton while keeping DeclineButton active.
            hud.RenderPreviewState(waitingState with { IsLocalShopBusy = true });
            await PumpFrames(2);
            Assert(agreeBtn.Visible && agreeBtn.Disabled && !declineBtn.Disabled,
                "Busy state must disable AgreeButton while keeping DeclineButton enabled");

            hud.RenderPreviewState(waitingState with { LocalGold = 49 });
            await PumpFrames(2);
            Assert(agreeBtn.Visible && agreeBtn.Disabled && !declineBtn.Disabled,
                "Insufficient-gold state must disable AgreeButton while keeping DeclineButton enabled");

            // Committing + success toast state hides action buttons.
            hud.RenderPreviewState(
                waitingState with { AgreedPayerIds = [1UL, 2UL], HasLocalAgreed = true, IsCommitting = true },
                "已开通前往「休息处」的横路（每人 50 金币）",
                CrossroadToastTone.Success);
            await PumpFrames(4);
            Assert(!agreeBtn.IsVisibleInTree() && !declineBtn.IsVisibleInTree() && !cancelBtn.IsVisibleInTree(),
                "Committing state must hide all action buttons");
            using (Image commitImg = hudViewport.GetTexture().GetImage())
                commitImg.SavePng(Path.Combine(output, "mp-proposal-hud-committing.png"));

            // Narrow 1280x720 responsive non-overlap: toast shifts below ProposalCard instead of overlapping.
            hudViewport.Size = new Vector2I(1280, 720);
            await PumpFrames(2);
            hud.RenderPreviewState(waitingState, sampleToast, CrossroadToastTone.Warning);
            await PumpFrames(4);
            Assert(!toast.GetGlobalRect().Intersects(card.GetGlobalRect()),
                $"Toast banner overlapped ProposalCard at 1280x720: toast={toast.GetGlobalRect()}, card={card.GetGlobalRect()}");

            // Verify a ZIndex-0 sibling overlay completely occludes both ProposalCard and toast banner (zero bleed-through).
            Color coverColor = new(0.14f, 0.09f, 0.21f, 1f);
            var cover = new ColorRect
            {
                Name = "MockHudCapstoneCover",
                Size = new Vector2(1280f, 720f),
                Color = coverColor,
                ZIndex = 0,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            hudViewport.AddChild(cover);
            await PumpFrames(4);
            using (Image occluded = hudViewport.GetTexture().GetImage())
            {
                foreach (Rect2 r in new[] { card.GetGlobalRect(), toast.GetGlobalRect() })
                {
                    int px = Math.Clamp((int)MathF.Round(r.GetCenter().X), 0, occluded.GetWidth() - 1);
                    int py = Math.Clamp((int)MathF.Round(r.GetCenter().Y), 0, occluded.GetHeight() - 1);
                    Color sample = occluded.GetPixel(px, py);
                    float diff = MathF.Max(MathF.Abs(sample.R - coverColor.R),
                        MathF.Max(MathF.Abs(sample.G - coverColor.G), MathF.Abs(sample.B - coverColor.B)));
                    Assert(diff < 0.02f,
                        $"NCrossroadProposalHud bled through ZIndex-0 sibling overlay at ({px},{py}): sample={sample}, expected={coverColor}");
                }
            }
            hudViewport.RemoveChild(cover);
            cover.Free();

            // Null state cleanly hides card and toast.
            hud.RenderPreviewState(null, null);
            await PumpFrames(2);
            Assert(!card.Visible && !toast.Visible, "Null preview state must hide ProposalCard and toast banner");
        }
        finally
        {
            hudViewport.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
