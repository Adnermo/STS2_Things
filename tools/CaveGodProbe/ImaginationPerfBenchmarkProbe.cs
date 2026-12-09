using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using STS2_Things.Afflictions;
using STS2_Things.Cards;
using STS2_Things.Config;
using STS2_Things.Monsters.ImaginationForms;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private sealed record PerfBenchmarkSample(
        string Mode,
        string Scenario,
        string CorridorShader,
        string SkyShader,
        string BeastShader,
        double WallMsPerFrame,
        double GpuMsPerFrame,
        double CpuMsPerFrame,
        int DrawCalls,
        int ObjectsInFrame,
        int PrimitivesInFrame);

    private async Task RunImaginationPerfBenchmarkAsync()
    {
        string[] args = OS.GetCmdlineUserArgs();
        int outIdx = Array.IndexOf(args, "--imagination-perf-output");
        string outputDir = (outIdx >= 0 && outIdx + 1 < args.Length)
            ? args[outIdx + 1]
            : Path.GetFullPath("build/imagination-perf-benchmark");
        Directory.CreateDirectory(outputDir);

        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var spineStatus = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(spineStatus is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine extension unavailable");

        bool? prevForceLowPerf = ThingsPerfProfile.ForceLowPerfForProbe;
        bool prevMobileOverride = NJourneyCorridorBackground.ForceLightweightImaginationShadersForProbe;

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var vp = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(vp);
        Rid vpRid = vp.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(vpRid, true);

        var (state, beast) = ImaginationBeastScenario(count: 4, ascension: 0, seed: "imagination-perf-benchmark");
        var room = new CaveGodProbeRoom();
        vp.AddChild(room);
        ActionRoom = room;

        const string bgPath = "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        Vector2[] fourPlayerPositions =
        [
            new(490f, 740f),
            new(260f, 740f),
            new(580f, 620f),
            new(340f, 620f),
        ];
        var playerNodes = new List<NCreature>(4);
        for (int i = 0; i < Math.Min(4, state.Players.Count); i++)
        {
            var pNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(pNode, state.Players[i].Creature);
            var pVisuals = state.Players[i].Character.CreateVisuals();
            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(pNode, pVisuals);
            pNode.Position = fourPlayerPositions[i];
            playerNodes.Add(pNode);
        }

        var bossNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(bossNode, beast.Creature);
        var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(bossNode, visuals);
        bossNode.Position = new Vector2(1290f, 770f);

        // Add 4 live afflicted cards in lower hand area to measure full combat card overlay cost too
        var p0 = state.Players[0];
        var cardDefs = new (CardModel Card, string AfflictionType)[]
        {
            (state.CreateCard<Bash>(p0), nameof(ThingsScribbled)),
            (state.CreateCard<StrikeIronclad>(p0), nameof(ThingsCollaged)),
            (state.CreateCard<DefendIronclad>(p0), nameof(ThingsDeconstructed)),
            (state.CreateCard<Bash>(p0), nameof(ThingsAsciiEncoded)),
        };
        await CardCmd.Afflict<ThingsScribbled>(cardDefs[0].Card, 1m);
        await CardCmd.Afflict<ThingsCollaged>(cardDefs[1].Card, 1m);
        await CardCmd.Afflict<ThingsDeconstructed>(cardDefs[2].Card, 1m);
        await CardCmd.Afflict<ThingsAsciiEncoded>(cardDefs[3].Card, 1m);
        var cardScene = GD.Load<PackedScene>("res://scenes/cards/card.tscn");
        var handCards = new List<NCard>(4);
        for (int c = 0; c < cardDefs.Length; c++)
        {
            var nCard = cardScene.Instantiate<NCard>();
            nCard.Model = cardDefs[c].Card;
            nCard.Position = new Vector2(560f + c * 220f, 945f);
            nCard.Scale = Vector2.One * 0.78f;
            vp.AddChild(nCard);
            handCards.Add(nCard);
        }

        var harmony = new Harmony("ThingsImaginationBeast.PerfBenchmark");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ImaginationBeastCreatureNode)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        PatchScribbledCardHooks(harmony);

        var samples = new List<PerfBenchmarkSample>();
        try
        {
            ActionRoom = null;
            for (int i = playerNodes.Count - 1; i >= 0; i--)
            {
                nodes.Add(playerNodes[i]);
                room.AddChild(playerNodes[i]);
            }
            nodes.Add(bossNode);
            room.AddChild(bossNode);
            await WaitRenderFrames(4);
            ActionRoom = room;

            foreach (var nCard in handCards)
                nCard.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            await WaitRenderFrames(3);

            bg.RefreshBindingsAndApply();
            var sprite = visuals.GetNode<Node2D>("Visuals");
            sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            ActionSprites = [sprite];

            beast.ConfigureFormsForTest(
                ImaginationBeastFormCatalog.CreateDefaultForms(),
                forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
            await beast.BeforeCombatStart();

            var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
            var animState = sprite.Call("get_animation_state").AsGodotObject()!;
            var skeleton = sprite.Call("get_skeleton").AsGodotObject()!;
            animState.Call("clear_tracks");
            skeleton.Call("set_to_setup_pose");
            animState.Call("set_animation", "idle_loop", true, 0);

            TextureRect? interior = FindFirstChildNamed<TextureRect>(bg, "CorridorInterior");
            var interiorMat = interior?.Material as ShaderMaterial;
            TextureRect? skyRect = FindFirstChildNamed<TextureRect>(bg, "SkyBackdrop");
            ColorRect? skyColorRect = skyRect == null ? FindFirstChildNamed<ColorRect>(bg, "SkyBackdrop") : null;
            ShaderMaterial? skyMat = (skyRect?.Material ?? skyColorRect?.Material) as ShaderMaterial;
            ShaderMaterial? whaleMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;

            async Task<PerfBenchmarkSample> MeasureScenarioAsync(string modeName, string scenarioName, Action stepInit, Action<int> stepFrame)
            {
                stepInit();
                for (int w = 0; w < 10; w++)
                {
                    stepFrame(w);
                    sprite.Call("update_skeleton", 1f / 60f);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                }

                const int measureFrames = 24;
                double gpuSum = 0.0;
                double cpuSum = 0.0;
                var sw = Stopwatch.StartNew();
                for (int f = 0; f < measureFrames; f++)
                {
                    stepFrame(10 + f);
                    sprite.Call("update_skeleton", 1f / 60f);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    gpuSum += RenderingServer.ViewportGetMeasuredRenderTimeGpu(vpRid);
                    cpuSum += RenderingServer.ViewportGetMeasuredRenderTimeCpu(vpRid);
                }
                sw.Stop();

                int drawCalls = (int)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
                int objectsInFrame = (int)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalObjectsInFrame);
                int primitives = (int)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);

                ShaderMaterial? liveWhaleMat = (visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial) ?? whaleMat;
                var sample = new PerfBenchmarkSample(
                    modeName,
                    scenarioName,
                    interiorMat?.Shader?.ResourcePath ?? "",
                    skyMat?.Shader?.ResourcePath ?? "",
                    liveWhaleMat?.Shader?.ResourcePath ?? "",
                    sw.Elapsed.TotalMilliseconds / measureFrames,
                    gpuSum / measureFrames,
                    cpuSum / measureFrames,
                    drawCalls,
                    objectsInFrame,
                    primitives);

                GD.Print($"[PerfBench] {modeName,-14} {scenarioName,-22} wall={sample.WallMsPerFrame:F2}ms gpu={sample.GpuMsPerFrame:F2}ms cpu={sample.CpuMsPerFrame:F2}ms dc={sample.DrawCalls} corr={Path.GetFileName(sample.CorridorShader)} beast={Path.GetFileName(sample.BeastShader)}");
                return sample;
            }

            var worlds = new (string Label, string Id, ImaginationCorridorStyleSpec Spec)[]
            {
                ("0_Starry_100", StarryNightImaginationForm.StarryNightFormId, ImaginationCorridorStyleSpec.StarryNight),
                ("1_Collage", CollageImaginationForm.CollageFormId, ImaginationCorridorStyleSpec.Collage),
                ("2_Picasso", PicassoImaginationForm.PicassoFormId, ImaginationCorridorStyleSpec.Picasso),
                ("3_InkWash", InkWashImaginationForm.InkWashFormId, ImaginationCorridorStyleSpec.InkWash),
                ("4_Aero", AeroImaginationForm.AeroFormId, ImaginationCorridorStyleSpec.Aero),
                ("5_Maximalist", MaximalistImaginationForm.MaximalistFormId, ImaginationCorridorStyleSpec.Maximalist),
                ("6_Ascii", AsciiImaginationForm.AsciiFormId, ImaginationCorridorStyleSpec.Ascii),
                ("7_Realism", RealismImaginationForm.RealismFormId, ImaginationCorridorStyleSpec.Realism),
            };

            (string Name, bool LowPerf, bool Mobile)[] profiles =
            [
                ("Standard", false, false),
                ("DesktopLowPerf", true, false),
                ("Mobile", true, true),
            ];

            FieldInfo? waveProgField = typeof(NJourneyCorridorBackground).GetField("_styleWaveProgress", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo? waveElapsedField = typeof(NJourneyCorridorBackground).GetField("_styleWaveElapsed", BindingFlags.Instance | BindingFlags.NonPublic);

            foreach (var profile in profiles)
            {
                ThingsPerfProfile.ForceLowPerfForProbe = profile.LowPerf;
                NJourneyCorridorBackground.ForceLightweightImaginationShadersForProbe = profile.Mobile;
                bg.RefreshBindingsAndApply();
                await WaitRenderFrames(2);

                samples.Add(await MeasureScenarioAsync(
                    profile.Name,
                    "0_Starry_33",
                    () =>
                    {
                        bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.StarryNight, true, 0.33f, surge: 0.35f, instant: true);
                    },
                    i => bg.SetDeterministicTime(1.5f + i * (1f / 60f))));

                foreach (var w in worlds)
                {
                    samples.Add(await MeasureScenarioAsync(
                        profile.Name,
                        w.Label,
                        () =>
                        {
                            bg.TriggerImaginationStyleWave(w.Spec, instant: true);
                            scribbles.TransitionToFormStyle(w.Id, w.Spec, triggerRadialWave: false, surge: 0.25f, instant: true);
                            bg.SetImaginationStyleProgress(w.Spec, true, 1.0f, surge: 0.25f, instant: true);
                            bg.RefreshBindingsAndApply();
                        },
                        i => bg.SetDeterministicTime(2.0f + i * (1f / 60f))));
                    if (w.Label is "6_Ascii" or "7_Realism")
                    {
                        var atlasType = typeof(NAsciiTheatreStage).Assembly.GetType("STS2_Things.Visuals.AsciiGlyphAtlas");
                        bool atlasReady = (bool)(atlasType?.GetProperty("IsReady")?.GetValue(null) ?? false);
                        bool bakeInFlight = (bool)(atlasType?.GetProperty("IsBakeInFlight")?.GetValue(null) ?? false);
                        bool bakeUnavail = (bool)(atlasType?.GetField("_bakeUnavailable", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) ?? false);
                        GD.Print($"[PerfBenchDebug] {profile.Name}/{w.Label}: display={DisplayServer.GetName()} atlasReady={atlasReady} inFlight={bakeInFlight} unavail={bakeUnavail} active={scribbles.ActiveFormId}");
                    }
                }

                samples.Add(await MeasureScenarioAsync(
                    profile.Name,
                    "Wave_CollageToPicasso",
                    () =>
                    {
                        scribbles.TransitionToFormStyle(CollageImaginationForm.CollageFormId, ImaginationCorridorStyleSpec.Collage, triggerRadialWave: false, surge: 0f, instant: true);
                        bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.Collage, true, 1.0f, surge: 0f, instant: true);
                        bg.TriggerImaginationStyleWave(ImaginationCorridorStyleSpec.Picasso, new Vector2(0.65f, 0.48f), 1.35f, 0.85f, instant: false);
                        waveElapsedField?.SetValue(bg, 0.50f * 1.35f);
                        waveProgField?.SetValue(bg, 0.50f);
                    },
                    i => bg.SetDeterministicTime(3.0f + i * (1f / 60f))));

                samples.Add(await MeasureScenarioAsync(
                    profile.Name,
                    "Wave_StarryToRealism",
                    () =>
                    {
                        scribbles.TransitionToFormStyle(StarryNightImaginationForm.StarryNightFormId, ImaginationCorridorStyleSpec.StarryNight, triggerRadialWave: false, surge: 0f, instant: true);
                        bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.StarryNight, true, 1.0f, surge: 0f, instant: true);
                        bg.TriggerImaginationStyleWave(ImaginationCorridorStyleSpec.Realism, new Vector2(0.65f, 0.48f), 1.35f, 0.85f, instant: false);
                        waveElapsedField?.SetValue(bg, 0.50f * 1.35f);
                        waveProgField?.SetValue(bg, 0.50f);
                    },
                    i => bg.SetDeterministicTime(4.0f + i * (1f / 60f))));
            }

            string json = JsonSerializer.Serialize(samples, new JsonSerializerOptions { WriteIndented = true });
            string jsonPath = Path.Combine(outputDir, "benchmark.json");
            File.WriteAllText(jsonPath, json);
            GD.Print($"[PerfBench] Wrote {samples.Count} samples -> {jsonPath}");
            GD.Print("ImaginationBeast perf benchmark: PASS");
        }
        finally
        {
            harmony.UnpatchAll("ThingsImaginationBeast.PerfBenchmark");
            ActionRoom = null;
            ActionSprites = [];
            ThingsPerfProfile.ForceLowPerfForProbe = prevForceLowPerf;
            NJourneyCorridorBackground.ForceLightweightImaginationShadersForProbe = prevMobileOverride;
            if (GodotObject.IsInstanceValid(vp))
                vp.QueueFree();
        }
    }
}
