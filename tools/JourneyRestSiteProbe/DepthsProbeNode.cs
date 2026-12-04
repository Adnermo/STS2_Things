using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using Godot;
using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.addons.mega_text;
using STS2_Things.Acts;
using STS2_Things.Hooks;
using STS2_Things.Platform;
using STS2_Things.Visuals;

public partial class DepthsProbeNode : Node
{
    private static int _checks;
    private string _root = null!;
    private double _lastProcessDelta;
    private double _accumulatedProcessDelta;
    private bool _trackingDelta;

    public override void _Process(double delta)
    {
        _lastProcessDelta = delta;
        if (_trackingDelta)
            _accumulatedProcessDelta += delta;
    }

    private static void Assert(bool ok, string message)
    {
        if (!ok)
            throw new InvalidOperationException($"[JourneyRestSiteProbe FAIL] {message}");
        _checks++;
    }

    public override void _Ready()
    {
        AssemblyLoadContext.Default.Resolving += ResolveRuntimeDependency;
        EnsureRuntimeDependency("Sentry");
        EnsureRuntimeDependency("Sentry.Godot");
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        Harmony? modHarmony = null;
        ResourceFormatLoader? atlasLoader = null;
        try
        {
            _root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
            TestMode.TurnOnInternal();

            string gamePck = System.Environment.GetEnvironmentVariable("THINGS_PROBE_GAME_PCK")
                ?? "D:/Steam/steamapps/common/Slay the Spire 2/SlayTheSpire2.pck";
            Assert(ProjectSettings.LoadResourcePack(gamePck), $"Load vanilla PCK: {gamePck}");

            string? modPck = System.Environment.GetEnvironmentVariable("THINGS_PROBE_PCK");
            if (!string.IsNullOrWhiteSpace(modPck) && File.Exists(modPck))
                Assert(ProjectSettings.LoadResourcePack(modPck), $"Load mod PCK: {modPck}");

            string? videoOutPath = System.Environment.GetEnvironmentVariable("THINGS_REST_VIDEO_OUT");
            if (!string.IsNullOrWhiteSpace(videoOutPath) &&
                string.Equals(System.Environment.GetEnvironmentVariable("THINGS_REST_VIDEO_OVERRIDE_LIVE"), "1", StringComparison.Ordinal))
            {
                MountLiveJourneyRestSiteOverrides(_root);
            }

            Sts2VersionSeam.InitializeBeforeModelDatabase();
            InitializeModelDb();
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly);
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(ThingsJourney).Assembly);

            var ext = GDExtensionManager.LoadExtension(Path.Combine(_root, "addons/spine/spine_godot_extension.gdextension"));
            Assert(ext is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine extension");

            Type? loaderType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
            atlasLoader = loaderType == null ? null : (ResourceFormatLoader)Activator.CreateInstance(loaderType)!;
            if (atlasLoader != null)
                ResourceLoader.AddResourceFormatLoader(atlasLoader, true);

            SaveManager.Instance.InitSettingsDataForTest();
            SaveManager.Instance.InitPrefsDataForTest();
            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();

            modHarmony = new Harmony("JourneyRestSiteProbe.ModPatches");
            modHarmony.PatchAll(typeof(ThingsJourney).Assembly);

            string output = System.Environment.GetEnvironmentVariable("THINGS_PROBE_OUTPUT")
                ?? Path.Combine(_root, "build/journey-rest-site/measure");
            Directory.CreateDirectory(output);

            if (!string.IsNullOrWhiteSpace(videoOutPath))
            {
                await ExportAmbientVideoAsync(videoOutPath);
            }
            else if (string.Equals(System.Environment.GetEnvironmentVariable("THINGS_REST_MEASURE_ONLY"), "1", StringComparison.Ordinal))
            {
                await MeasureVanillaCharactersAsync(output);
            }
            else
            {
                await VerifyFullJourneyRestSiteAsync(output);
            }

            modHarmony.UnpatchAll(modHarmony.Id);
            if (atlasLoader != null)
                ResourceLoader.RemoveResourceFormatLoader(atlasLoader);
            GD.Print($"Journey rest site probe: PASS ({_checks} assertions)");
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            modHarmony?.UnpatchAll(modHarmony.Id);
            if (atlasLoader != null)
                ResourceLoader.RemoveResourceFormatLoader(atlasLoader);
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }

    private RunState CreateJourneyRun(IReadOnlyList<CharacterModel> characters, string seed)
    {
        List<Player> players = [];
        for (int i = 0; i < characters.Count; i++)
            players.Add(Player.CreateForNewRun(characters[i], UnlockState.all, (ulong)(i + 1)));

        List<ActModel> acts = ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList();
        acts[2] = ModelDb.Act<ThingsJourney>().ToMutable();
        RunState run = ProbeRuntimeApi.CreateForNewRun(players, acts, [], GameMode.Standard, 0, seed);
        run.CurrentActIndex = 2;
        var netService = new NetSingleplayerGameService();
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance, netService);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(0));
        var msgBuffer = typeof(RunManager).GetProperty("RunLocationTargetedBuffer")?.GetValue(RunManager.Instance)
            as MegaCrit.Sts2.Core.Multiplayer.Game.RunLocationTargetedMessageBuffer
            ?? new MegaCrit.Sts2.Core.Multiplayer.Game.RunLocationTargetedMessageBuffer(netService);
        typeof(RunManager).GetProperty("RunLocationTargetedBuffer")?.SetValue(RunManager.Instance, msgBuffer);
        var sync = new MegaCrit.Sts2.Core.Multiplayer.Game.RestSiteSynchronizer(msgBuffer, netService, run, netService.NetId, null);
        typeof(RunManager).GetProperty("RestSiteSynchronizer")!.SetValue(RunManager.Instance, sync);
        return run;
    }

    private async Task MeasureVanillaCharactersAsync(string output)
    {
        var view = new SubViewport
        {
            Size = new Vector2I(900, 900),
            Disable3D = true,
            TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(view);

        (string Name, CharacterModel Model, int CharIdx, bool Flip, bool LightOff)[] specs =
        [
            ("ironclad_unflipped", ModelDb.Character<Ironclad>(), 0, false, false),
            ("ironclad_flipped", ModelDb.Character<Ironclad>(), 1, true, false),
            ("ironclad_flipped_off", ModelDb.Character<Ironclad>(), 1, true, true),
            ("silent_unflipped", ModelDb.Character<Silent>(), 0, false, false),
            ("silent_unflipped_off", ModelDb.Character<Silent>(), 0, false, true),
            ("silent_flipped", ModelDb.Character<Silent>(), 1, true, false),
            ("defect_unflipped", ModelDb.Character<Defect>(), 0, false, false),
            ("defect_flipped", ModelDb.Character<Defect>(), 1, true, false),
            ("defect_flipped_off", ModelDb.Character<Defect>(), 1, true, true),
            ("necro_idx0_flipped", ModelDb.Character<Necrobinder>(), 0, true, false),
            ("necro_idx0_flipped_off", ModelDb.Character<Necrobinder>(), 0, true, true),
            ("necro_idx2_flipped", ModelDb.Character<Necrobinder>(), 2, true, false),
            ("regent_unflipped", ModelDb.Character<Regent>(), 0, false, false),
            ("regent_flipped", ModelDb.Character<Regent>(), 1, true, false),
            ("regent_flipped_off", ModelDb.Character<Regent>(), 1, true, true),
        ];

        var metrics = new Dictionary<string, object>();
        const float OriginX = 450f;
        const float OriginY = 520f;

        foreach (var spec in specs)
        {
            RunState run = CreateJourneyRun([spec.Model], "measure-" + spec.Name);
            var holder = new Control { Position = new Vector2(OriginX, OriginY), Scale = new Vector2(0.5f, 0.5f) };
            view.AddChild(holder);

            NRestSiteCharacter ch = NRestSiteCharacter.Create(run.Players[0], spec.CharIdx);
            holder.AddChild(ch);
            ch.Position = Vector2.Zero;
            if (spec.Flip)
                ch.FlipX();
            if (spec.LightOff)
                ch.HideFlameGlow();

            for (int f = 0; f < 6; f++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

            using Image img = view.GetTexture().GetImage();
            string pngPath = Path.Combine(output, spec.Name + ".png");
            Assert(img.SavePng(pngPath) == Error.Ok, $"Save {pngPath}");

            int minX = img.GetWidth(), minY = img.GetHeight(), maxX = -1, maxY = -1;
            for (int y = 0; y < img.GetHeight(); y++)
            {
                for (int x = 0; x < img.GetWidth(); x++)
                {
                    if (img.GetPixel(x, y).A > 0.05f)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            metrics[spec.Name] = new
            {
                dx_min = minX - (int)OriginX,
                dx_max = maxX - (int)OriginX,
                dy_min = minY - (int)OriginY,
                dy_max = maxY - (int)OriginY,
                width = maxX - minX + 1,
                height = maxY - minY + 1,
            };
            GD.Print($"MEASURE {spec.Name}: dx=[{minX - (int)OriginX}..{maxX - (int)OriginX}] dy=[{minY - (int)OriginY}..{maxY - (int)OriginY}] size={maxX - minX + 1}x{maxY - minY + 1}");

            view.RemoveChild(holder);
            holder.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // Also render official Mega Crit near-eye-level Regent-on-throne (merchant relaxed_loop)
        PackedScene? merchScene = ResourceLoader.Load<PackedScene>("res://scenes/merchant/characters/regent_merchant.tscn");
        if (merchScene != null)
        {
            foreach (bool flipX in new[] { false, true })
            {
                Node2D merch = merchScene.Instantiate<Node2D>();
                Node2D? sp = merch.GetNodeOrNull<Node2D>("SpineSprite");
                if (sp != null)
                {
                    merch.RemoveChild(sp);
                    var holder = new Node2D
                    {
                        Position = new Vector2(OriginX, 700f),
                        Scale = flipX ? new Vector2(-1f, 1f) : Vector2.One,
                    };
                    holder.AddChild(sp);
                    view.AddChild(holder);
                    var mega = new MegaCrit.Sts2.Core.Bindings.MegaSpine.MegaSprite(sp);
                    if (mega.HasAnimation("relaxed_loop"))
                        mega.GetAnimationState().SetAnimation("relaxed_loop", loop: true, 0);
                    for (int f = 0; f < 10; f++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    using Image mImg = view.GetTexture().GetImage();
                    string mName = flipX ? "regent_merchant_flipped.png" : "regent_merchant_unflipped.png";
                    Assert(mImg.SavePng(Path.Combine(output, mName)) == Error.Ok, $"Save {mName}");
                    view.RemoveChild(holder);
                    holder.QueueFree();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
                merch.Free();
            }
        }

        File.WriteAllText(Path.Combine(output, "actor_metrics.json"),
            JsonSerializer.Serialize(metrics, new JsonSerializerOptions { WriteIndented = true }));

        view.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task VerifyFullJourneyRestSiteAsync(string output)
    {
        Directory.CreateDirectory(output);
        CharacterModel ironclad = ModelDb.Character<Ironclad>();
        CharacterModel silent = ModelDb.Character<Silent>();
        CharacterModel defect = ModelDb.Character<Defect>();
        CharacterModel necro = ModelDb.Character<Necrobinder>();
        CharacterModel regent = ModelDb.Character<Regent>();
        CharacterModel[] allFive = [ironclad, silent, defect, necro, regent];

        string mode = (System.Environment.GetEnvironmentVariable("THINGS_REST_SITE_MODE") ?? "all").Trim().ToLowerInvariant();
        if (mode != "corridor")
        {
            // 1. Empty station: lit vs lights-out
            await CaptureCaseAsync(output, "journey_empty_lit", [], new Vector2I(1920, 1080), withUi: false, lit: true);
            await CaptureCaseAsync(output, "journey_empty_lights_out", [], new Vector2I(1920, 1080), withUi: false, lit: false);

            // 2. All 5 solo characters with real native RestSiteRoom UI
            await CaptureCaseAsync(output, "solo_ironclad", [ironclad], new Vector2I(1920, 1080), withUi: true, lit: true);
            await CaptureCaseAsync(output, "solo_silent", [silent], new Vector2I(1920, 1080), withUi: true, lit: true);
            await CaptureCaseAsync(output, "solo_defect", [defect], new Vector2I(1920, 1080), withUi: true, lit: true);
            await CaptureCaseAsync(output, "solo_necrobinder", [necro], new Vector2I(1920, 1080), withUi: true, lit: true);
            await CaptureCaseAsync(output, "solo_regent", [regent], new Vector2I(1920, 1080), withUi: true, lit: true);

            // 3. Full 5-character hero showcases (lit beauty, with native UI, lights-out twilight)
            await CaptureCaseAsync(output, "journey_5p_all_lit", allFive, new Vector2I(1920, 1080), withUi: false, lit: true);
            await CaptureCaseAsync(output, "journey_5p_all_ui", allFive, new Vector2I(1920, 1080), withUi: true, lit: true);
            await CaptureCaseAsync(output, "journey_5p_lights_out", allFive, new Vector2I(1920, 1080), withUi: false, lit: false);

            // 4. Multiplayer edge cases: 4P standard, 4P duplicates, 8P stacked extended party (Sts2Unlimited pattern)
            await CaptureCaseAsync(output, "party_4p_standard", [ironclad, silent, defect, necro], new Vector2I(1920, 1080), withUi: true, lit: true);
            await CaptureCaseAsync(output, "party_4p_duplicates", [ironclad, ironclad, defect, defect], new Vector2I(1920, 1080), withUi: false, lit: true);
            await CaptureCaseAsync(output, "party_8p_extended", [ironclad, silent, defect, necro, regent, ironclad, silent, defect],
                new Vector2I(1920, 1080), withUi: false, lit: true, stackedExtended: true);

            // 5. Multi-aspect framing verification (21:9 ultrawide + 4:3)
            await CaptureCaseAsync(output, "aspect_21x9_ultrawide", allFive, new Vector2I(2560, 1080), withUi: false, lit: true);
            await CaptureCaseAsync(output, "aspect_4x3", allFive, new Vector2I(1440, 1080), withUi: false, lit: true);

            // 6. Export 60 looping animation frames (4.0s @ 15fps) of the live 5-character coastal station scene!
            string framesDir = Path.Combine(output, "anim_frames");
            Directory.CreateDirectory(framesDir);
            await CaptureLoopingAnimationFramesAsync(framesDir, allFive, frameCount: 60, durationSec: 4.0f);
        }

        if (mode != "station")
        {
            VerifyDualRouteAndMoodContract();
            string corridorOut = Path.Combine(output, "corridor");
            Directory.CreateDirectory(corridorOut);

            // 1. Empty sky-bridge across all 3 deterministic moods + lights-out
            await CaptureCaseAsync(corridorOut, "corridor_empty_daylight", [], new Vector2I(1920, 1080), withUi: false, lit: true, isCorridor: true, corridorMood: JourneySkyMood.Daylight);
            await CaptureCaseAsync(corridorOut, "corridor_empty_dusk", [], new Vector2I(1920, 1080), withUi: false, lit: true, isCorridor: true, corridorMood: JourneySkyMood.Dusk);
            await CaptureCaseAsync(corridorOut, "corridor_empty_starry", [], new Vector2I(1920, 1080), withUi: false, lit: true, isCorridor: true, corridorMood: JourneySkyMood.StarryNight);
            await CaptureCaseAsync(corridorOut, "corridor_empty_lights_out", [], new Vector2I(1920, 1080), withUi: false, lit: false, isCorridor: true, corridorMood: JourneySkyMood.Dusk);

            // 2. All 5 solo heroes with native RestSiteRoom UI
            await CaptureCaseAsync(corridorOut, "corridor_solo_ironclad", [ironclad], new Vector2I(1920, 1080), withUi: true, lit: true, isCorridor: true, corridorMood: JourneySkyMood.Dusk);
            await CaptureCaseAsync(corridorOut, "corridor_solo_silent", [silent], new Vector2I(1920, 1080), withUi: true, lit: true, isCorridor: true, corridorMood: JourneySkyMood.Dusk);
            await CaptureCaseAsync(corridorOut, "corridor_solo_defect", [defect], new Vector2I(1920, 1080), withUi: true, lit: true, isCorridor: true, corridorMood: JourneySkyMood.Dusk);
            await CaptureCaseAsync(corridorOut, "corridor_solo_necrobinder", [necro], new Vector2I(1920, 1080), withUi: true, lit: true, isCorridor: true, corridorMood: JourneySkyMood.Dusk);
            await CaptureCaseAsync(corridorOut, "corridor_solo_regent", [regent], new Vector2I(1920, 1080), withUi: true, lit: true, isCorridor: true, corridorMood: JourneySkyMood.Dusk);

            // 3. Full 5-hero showcases across all 3 moods, native UI safe zone, and serene Lights-Out
            await CaptureCaseAsync(corridorOut, "corridor_5p_daylight", allFive, new Vector2I(1920, 1080), withUi: false, lit: true, isCorridor: true, corridorMood: JourneySkyMood.Daylight);
            await CaptureCaseAsync(corridorOut, "corridor_5p_dusk_lit", allFive, new Vector2I(1920, 1080), withUi: false, lit: true, isCorridor: true, corridorMood: JourneySkyMood.Dusk);
            await CaptureCaseAsync(corridorOut, "corridor_5p_starry", allFive, new Vector2I(1920, 1080), withUi: false, lit: true, isCorridor: true, corridorMood: JourneySkyMood.StarryNight);
            await CaptureCaseAsync(corridorOut, "corridor_5p_dusk_ui", allFive, new Vector2I(1920, 1080), withUi: true, lit: true, isCorridor: true, corridorMood: JourneySkyMood.Dusk);
            await CaptureCaseAsync(corridorOut, "corridor_5p_lights_out", allFive, new Vector2I(1920, 1080), withUi: false, lit: false, isCorridor: true, corridorMood: JourneySkyMood.Dusk);

            // 4. Multiplayer edge cases: 4P standard, 4P duplicates, 8P stacked extended party
            await CaptureCaseAsync(corridorOut, "corridor_4p_standard", [ironclad, silent, defect, necro], new Vector2I(1920, 1080), withUi: true, lit: true, isCorridor: true, corridorMood: JourneySkyMood.Dusk);
            await CaptureCaseAsync(corridorOut, "corridor_4p_duplicates", [ironclad, ironclad, defect, defect], new Vector2I(1920, 1080), withUi: false, lit: true, isCorridor: true, corridorMood: JourneySkyMood.Dusk);
            await CaptureCaseAsync(corridorOut, "corridor_8p_extended", [ironclad, silent, defect, necro, regent, ironclad, silent, defect],
                new Vector2I(1920, 1080), withUi: false, lit: true, stackedExtended: true, isCorridor: true, corridorMood: JourneySkyMood.Dusk);

            // 5. Multi-aspect framing verification (21:9 ultrawide + 4:3)
            await CaptureCaseAsync(corridorOut, "corridor_aspect_21x9", allFive, new Vector2I(2560, 1080), withUi: false, lit: true, isCorridor: true, corridorMood: JourneySkyMood.Dusk);
            await CaptureCaseAsync(corridorOut, "corridor_aspect_4x3", allFive, new Vector2I(1440, 1080), withUi: false, lit: true, isCorridor: true, corridorMood: JourneySkyMood.Dusk);

            // 6. Export 60 seamless looping animation frames (4.0s @ 15fps) of the live 5-hero Corridor Sky-Bridge!
            if ((System.Environment.GetEnvironmentVariable("THINGS_SKIP_CORRIDOR_FRAMES") ?? "0") != "1")
            {
                string cFramesDir = Path.Combine(corridorOut, "anim_frames");
                Directory.CreateDirectory(cFramesDir);
                await CaptureLoopingAnimationFramesAsync(cFramesDir, allFive, frameCount: 60, durationSec: 4.0f, isCorridor: true, corridorMood: JourneySkyMood.Dusk);
            }
        }
    }

    private static void VerifyDualRouteAndMoodContract()
    {
        // Null state preserves Coastal Station backwards compatibility
        Assert(!JourneyCorridorRestSitePatch.ShouldUseCorridorRestSite(null),
            "Null run state must default to Coastal Station rest site");
        // Rail stations at/after StartRow -> Coastal Station (false)
        Assert(!JourneyCorridorRestSitePatch.ShouldUseCorridorRestSite(isRailStation: true, coordRow: 6, railStartRow: 6),
            "Rail station at StartRow must route to Coastal Station");
        Assert(!JourneyCorridorRestSitePatch.ShouldUseCorridorRestSite(isRailStation: true, coordRow: 12, railStartRow: 6),
            "Rail station past StartRow must route to Coastal Station");
        // Corridor nodes & rows before StartRow -> Corridor Sky-Bridge (true)
        Assert(JourneyCorridorRestSitePatch.ShouldUseCorridorRestSite(isRailStation: true, coordRow: 5, railStartRow: 6),
            "Pre-StartRow node must route to Corridor rest site");
        Assert(JourneyCorridorRestSitePatch.ShouldUseCorridorRestSite(isRailStation: false, coordRow: 10, railStartRow: 6),
            "Non-rail Corridor node must route to Corridor rest site");
        Assert(JourneyCorridorRestSitePatch.PickDeterministicCorridorMood(null) == JourneySkyMood.Dusk,
            "Null state deterministic Corridor mood fallback should be Dusk");
        // Verify ActModel.CreateRestSiteBackground Harmony target exists identically
        System.Reflection.MethodInfo? createBgMethod = AccessTools.Method(typeof(ActModel), nameof(ActModel.CreateRestSiteBackground));
        Assert(createBgMethod != null, "ActModel.CreateRestSiteBackground must exist for Harmony dual-route patch");
        GD.Print("PASS dual-route & deterministic mood contract checks");
    }

    private (SubViewport View, NRestSiteRoom Room, Control JourneyBg) BuildJourneyRoomViewport(
        IReadOnlyList<CharacterModel> party,
        string seed,
        Vector2I viewportSize,
        bool withUi,
        bool lit,
        bool stackedExtended,
        bool isCorridor = false,
        JourneySkyMood corridorMood = JourneySkyMood.Dusk)
    {
        var view = new SubViewport
        {
            Size = viewportSize,
            Disable3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(view);
        GetTree().Root.Size = viewportSize;

        var room = new NRestSiteRoom
        {
            Name = "RestSiteRoom",
        };
        view.AddChild(room);
        room.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var bgContainer = new Control
        {
            Name = "BgContainer",
            AnchorLeft = 0.5f,
            AnchorTop = 0.5f,
            AnchorRight = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = -934f,
            OffsetTop = -466f,
            OffsetRight = -933.55f,
            OffsetBottom = -465.55f,
        };
        room.AddChild(bgContainer);
        float expectedBgX = viewportSize.X * 0.5f - 934f;
        float expectedBgY = viewportSize.Y * 0.5f - 466f;
        Assert(MathF.Abs(bgContainer.Position.X - expectedBgX) < 2f && MathF.Abs(bgContainer.Position.Y - expectedBgY) < 2f,
            $"BgContainer layout mismatch: actual={bgContainer.Position} expected=({expectedBgX},{expectedBgY}) roomSize={room.Size}");

        Control journeyBg;
        if (isCorridor)
        {
            Control? created = JourneyCorridorRestSitePatch.CreateCorridorRestSiteBackground();
            Assert(created != null, "Failed to instantiate things_journey_corridor_rest_site.tscn");
            journeyBg = created!;
            Assert(journeyBg.Name == "ThingsJourneyCorridorRestSite", $"Unexpected corridor rest site root: {journeyBg.Name}");
            Assert(journeyBg.GetNodeOrNull<Control>("%RestSiteLighting") != null, "Corridor missing %RestSiteLighting");
            Assert(journeyBg.GetNodeOrNull<TextureRect>("CorridorSkybridgeBg")?.Texture != null, "Missing CorridorSkybridgeBg texture");
            Assert(journeyBg.GetNodeOrNull<TextureRect>("CorridorSkybridgeBg")?.Material is ShaderMaterial, "Missing CorridorSkybridgeBg shader");
            Assert(journeyBg.GetNodeOrNull<TextureRect>("CorridorSkyCloudsOverlay")?.Material is ShaderMaterial, "Missing CorridorSkyCloudsOverlay shader");
            Assert(journeyBg.GetNodeOrNull<TextureRect>("CorridorLightShaftsOverlay")?.Material is ShaderMaterial, "Missing CorridorLightShaftsOverlay shader");
            Assert(journeyBg.GetNodeOrNull<TextureRect>("DistantSpireBeacon")?.Material is ShaderMaterial, "Missing DistantSpireBeacon shader");
            Assert(journeyBg.GetNodeOrNull<TextureRect>("%RestSiteLighting/BrazierHeatHaze")?.Material is ShaderMaterial, "Corridor missing BrazierHeatHaze shader");
            Assert(journeyBg.GetNodeOrNull<Sprite2D>("CorridorBench") == null, "CorridorBench should be removed from Corridor rest site");
            Assert(journeyBg.GetNodeOrNull<Sprite2D>("CorridorHearth")?.Texture != null, "Missing CorridorHearth texture");
            JourneyCorridorRestSitePatch.ApplyCorridorSkyMood(journeyBg, corridorMood);
        }
        else
        {
            journeyBg = ModelDb.Act<ThingsJourney>().CreateRestSiteBackground();
            Assert(journeyBg.Name == "ThingsJourneyRestSite", $"Unexpected rest site root: {journeyBg.Name}");
            Assert(journeyBg.GetNodeOrNull<Control>("%RestSiteLighting") != null, "Missing %RestSiteLighting");
            Assert(journeyBg.GetNodeOrNull<TextureRect>("CoastalStationBg")?.Texture != null, "Missing CoastalStationBg texture");
            Assert(journeyBg.GetNodeOrNull<TextureRect>("OceanWaterOverlay")?.Material is ShaderMaterial, "Missing OceanWaterOverlay shader");
            Assert(journeyBg.GetNodeOrNull<TextureRect>("CoastalAtmosphereOverlay")?.Material is ShaderMaterial, "Missing CoastalAtmosphereOverlay shader");
            Assert(journeyBg.GetNodeOrNull<TextureRect>("DistantSeaBeacon")?.Material is ShaderMaterial, "Missing DistantSeaBeacon shader");
            Assert(journeyBg.GetNodeOrNull<TextureRect>("SemaphoreSignalLamp")?.Material is ShaderMaterial, "Missing SemaphoreSignalLamp shader");
            Assert(journeyBg.GetNodeOrNull<TextureRect>("%RestSiteLighting/BrazierHeatHaze")?.Material is ShaderMaterial, "Missing BrazierHeatHaze shader");
            Assert(journeyBg.GetNodeOrNull<Sprite2D>("StationBench")?.Texture != null, "Missing StationBench texture");
            Assert(journeyBg.GetNodeOrNull<Sprite2D>("StationHearth")?.Texture != null, "Missing StationHearth texture");
        }
        bgContainer.AddChild(journeyBg);
        bgContainer.MoveChild(journeyBg, 0);

        Vector2[] vanillaPositions = [new(624.775f, 641.775f), new(1238.78f, 648.775f), new(749.775f, 584.775f), new(1091.78f, 582.775f)];
        var charContainers = new List<Control>();
        for (int i = 0; i < 4; i++)
        {
            var c = new Control
            {
                Name = $"Character_{i + 1}",
                Position = vanillaPositions[i],
                Scale = new Vector2(0.5f, 0.5f),
            };
            bgContainer.AddChild(c);
            charContainers.Add(c);
        }

        if (party.Count > 0)
        {
            RunState run = CreateJourneyRun(party, seed);
            for (int i = 0; i < run.Players.Count; i++)
            {
                NRestSiteCharacter ch = NRestSiteCharacter.Create(run.Players[i], i);
                Control targetParent;
                if (i < 4)
                {
                    targetParent = charContainers[i];
                }
                else if (stackedExtended)
                {
                    targetParent = charContainers[3];
                }
                else
                {
                    targetParent = new Control
                    {
                        Name = $"Character_{i + 1}",
                        Position = vanillaPositions[i % 4],
                        Scale = new Vector2(0.5f, 0.5f),
                    };
                    bgContainer.AddChild(targetParent);
                }

                targetParent.AddChild(ch);
                ch.Position = Vector2.Zero;
                if (i % 2 == 1)
                    ch.FlipX();
                room.Characters.Add(ch);
            }

            JourneyRestSiteLayoutPatch.ApplyJourneyRestSiteLayout(room);
            Assert(journeyBg.GetNodeOrNull("JourneyRestSiteLayoutApplied") != null, $"Layout marker missing for {seed}");

            foreach (NRestSiteCharacter ch in room.Characters)
            {
                Node2D? customRoot = ch.GetNodeOrNull<Node2D>("JourneyCustomActor");
                Assert(customRoot != null, $"Missing JourneyCustomActor on {ch.Player?.Character?.Id}");
                Sprite2D? actorSprite = customRoot!.GetNodeOrNull<Sprite2D>("ActorSprite");
                Assert(actorSprite?.Texture != null, $"Missing ActorSprite texture on {ch.Player?.Character?.Id}");
                Assert(actorSprite?.Material is ShaderMaterial, $"Missing actor shader on {ch.Player?.Character?.Id}");
                if (ch.Player?.Character is Necrobinder)
                {
                    Sprite2D? necroFire = customRoot!.GetNodeOrNull<Sprite2D>("NecroSoulFire");
                    Assert(necroFire?.Material is ShaderMaterial, "Missing live animated NecroSoulFire shader on Necrobinder");
                    Assert(necroFire!.GetIndex() > actorSprite!.GetIndex(), "NecroSoulFire must layer strictly above Necrobinder ActorSprite");
                    Node2D? ostyRoot = customRoot.GetNodeOrNull<Node2D>("OstyRoot");
                    Assert(ostyRoot != null, "Missing separated OstyRoot on Necrobinder");
                    Assert(ostyRoot!.GetNodeOrNull<Sprite2D>("OstySprite")?.Texture != null, "Missing OstySprite texture");
                    Assert(ostyRoot.GetNodeOrNull<Sprite2D>("OstySoulFire")?.Material is ShaderMaterial, "Missing live animated OstySoulFire shader on Osty");
                }
                if (ch.GetNodeOrNull<Control>("ControlRoot") is { } ctrlRoot)
                    Assert(ctrlRoot.Scale.X > 0f, $"ControlRoot negative FlipX scale not normalized on {ch.Player?.Character?.Id}");
            }
        }

        Control lighting = journeyBg.GetNode<Control>("%RestSiteLighting");
        lighting.Visible = lit;
        if (!lit)
        {
            foreach (NRestSiteCharacter ch in room.Characters)
                ch.HideFlameGlow();
        }
        JourneyRestSiteLayoutPatch.SyncJourneyLightingState(room, lit);
        if (isCorridor)
            JourneyCorridorRestSitePatch.ApplyCorridorSkyMood(room, corridorMood);

        if (withUi)
        {
            AttachNativeRestSiteUiPreview(room, viewportSize, lit);
        }

        return (view, room, journeyBg);
    }

    private static void AttachNativeRestSiteUiPreview(NRestSiteRoom room, Vector2I viewportSize, bool lit)
    {
        PackedScene? roomScene = ResourceLoader.Load<PackedScene>("res://scenes/rooms/rest_site_room.tscn");
        if (roomScene == null)
            return;

        Control template = roomScene.Instantiate<Control>();
        Control? choicesScreen = template.GetNodeOrNull<Control>("ChoicesScreen");
        if (choicesScreen != null)
        {
            template.RemoveChild(choicesScreen);
            room.AddChild(choicesScreen);
            choicesScreen.Size = viewportSize;

            if (choicesScreen.GetNodeOrNull<Label>("Header") is { } header)
            {
                string prompt = new LocString("rest_site_ui", "PROMPT").GetFormattedText();
                if (!string.IsNullOrWhiteSpace(prompt))
                    header.Text = prompt;
            }

            if (choicesScreen.GetNodeOrNull<HBoxContainer>("ChoicesContainer") is { } choicesBox)
            {
                string[] icons =
                [
                    "res://images/ui/rest_site/option_heal.png",
                    "res://images/ui/rest_site/option_smith.png",
                ];
                string[] labels = ["休息", "锻造"];
                for (int i = 0; i < icons.Length; i++)
                {
                    if (ResourceLoader.Exists(icons[i]))
                    {
                        var vbox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
                        vbox.AddThemeConstantOverride("separation", 6);
                        vbox.AddChild(new TextureRect
                        {
                            Texture = ResourceLoader.Load<Texture2D>(icons[i]),
                            CustomMinimumSize = new Vector2(128, 128),
                            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        });
                        var lbl = new Label
                        {
                            Text = labels[i],
                            HorizontalAlignment = HorizontalAlignment.Center,
                        };
                        lbl.AddThemeFontSizeOverride("font_size", 28);
                        lbl.AddThemeColorOverride("font_color", new Color(1f, 0.965f, 0.886f, 1f));
                        lbl.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.65f));
                        lbl.AddThemeConstantOverride("outline_size", 8);
                        vbox.AddChild(lbl);
                        choicesBox.AddChild(vbox);
                    }
                }
            }

            if (choicesScreen.GetNodeOrNull<RichTextLabel>("Description") is { } desc)
            {
                desc.Modulate = Colors.Transparent;
            }
        }

        template.Free();
    }

    private async Task CaptureCaseAsync(
        string output,
        string name,
        IReadOnlyList<CharacterModel> party,
        Vector2I size,
        bool withUi,
        bool lit,
        bool stackedExtended = false,
        bool isCorridor = false,
        JourneySkyMood corridorMood = JourneySkyMood.Dusk)
    {
        var (view, room, _) = BuildJourneyRoomViewport(party, "probe-" + name, size, withUi, lit, stackedExtended, isCorridor, corridorMood);
        JourneyRestSiteLayoutPatch.SetDeterministicPreviewTime(room, 1.25f);

        for (int f = 0; f < 10; f++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

        using Image img = view.GetTexture().GetImage();
        Assert(img.GetWidth() == size.X && img.GetHeight() == size.Y, $"Unexpected capture size for {name}: {img.GetSize()}");
        string path = Path.Combine(output, name + ".png");
        Assert(img.SavePng(path) == Error.Ok, $"Save {path}");
        GD.Print($"CAPTURED {name}.png ({img.GetWidth()}x{img.GetHeight()}, party={party.Count}, ui={withUi}, lit={lit})");

        RemoveChild(view);
        view.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task CaptureLoopingAnimationFramesAsync(
        string framesDir,
        IReadOnlyList<CharacterModel> party,
        int frameCount,
        float durationSec,
        bool isCorridor = false,
        JourneySkyMood corridorMood = JourneySkyMood.Dusk)
    {
        var (view, room, _) = BuildJourneyRoomViewport(party, "probe-anim-loop", new Vector2I(1920, 1080), withUi: false, lit: true, stackedExtended: false, isCorridor, corridorMood);
        // Warm up fire & sea-breeze particles before recording
        for (int w = 0; w < 24; w++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        for (int i = 0; i < frameCount; i++)
        {
            float t = (i / (float)frameCount) * durationSec;
            JourneyRestSiteLayoutPatch.SetDeterministicPreviewTime(room, t);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

            using Image img = view.GetTexture().GetImage();
            string framePath = Path.Combine(framesDir, $"frame_{i:D3}.png");
            Assert(img.SavePng(framePath) == Error.Ok, $"Save anim frame {framePath}");
        }

        GD.Print($"CAPTURED {frameCount} animation frames -> {framesDir}");
        RemoveChild(view);
        view.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static void MountLiveJourneyRestSiteOverrides(string root)
    {
        string overrideDir = Path.Combine(root, "build/journey-rest-site");
        Directory.CreateDirectory(overrideDir);
        string overridePck = Path.Combine(overrideDir, "live_rest_site_override.pck");

        var packer = new PckPacker();
        Assert(packer.PckStart(overridePck) == Error.Ok, $"Start live override PCK: {overridePck}");

        int added = 0;
        foreach (string sceneFile in new[] { "things_journey_rest_site.tscn", "things_journey_corridor_rest_site.tscn" })
        {
            string sceneDisk = Path.Combine(root, "scenes/rest_site", sceneFile);
            if (!File.Exists(sceneDisk))
                continue;
            Assert(packer.AddFile($"res://scenes/rest_site/{sceneFile}", sceneDisk) == Error.Ok,
                $"Pack live scene: {sceneDisk}");
            added++;
        }

        string shaderDir = Path.Combine(root, "shaders/backgrounds");
        foreach (string pattern in new[] { "journey_rest_site_*.gdshader", "journey_corridor_rest_*.gdshader" })
        {
            foreach (string shaderDisk in Directory.GetFiles(shaderDir, pattern))
            {
                string fileName = Path.GetFileName(shaderDisk);
                string resPath = $"res://shaders/backgrounds/{fileName}";
                Assert(packer.AddFile(resPath, shaderDisk) == Error.Ok, $"Pack live shader: {resPath}");
                added++;
            }
        }

        Assert(packer.Flush(verbose: false) == Error.Ok, "Flush live override PCK");
        Assert(ProjectSettings.LoadResourcePack(overridePck, replaceFiles: true),
            $"Mount live override PCK: {overridePck}");
        GD.Print($"Mounted live Journey rest-site override PCK ({added} files) -> {overridePck}");
    }

    private static double ParseDoubleEnv(string name, double fallback)
    {
        string? raw = System.Environment.GetEnvironmentVariable(name);
        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;
    }

    private static int ParseIntEnv(string name, int fallback)
    {
        string? raw = System.Environment.GetEnvironmentVariable(name);
        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;
    }

    private static double SmoothStep01(double x)
    {
        double t = Math.Clamp(x, 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    private async Task ExportAmbientVideoAsync(string videoOutPath)
    {
        int width = ParseIntEnv("THINGS_REST_VIDEO_WIDTH", 1920);
        int height = ParseIntEnv("THINGS_REST_VIDEO_HEIGHT", 1080);
        int fps = ParseIntEnv("THINGS_REST_VIDEO_FPS", 60);
        double durationSec = ParseDoubleEnv("THINGS_REST_VIDEO_DURATION", 94.0);
        double fadeInSec = ParseDoubleEnv("THINGS_REST_VIDEO_FADE_IN", 2.4);
        double fadeOutSec = ParseDoubleEnv("THINGS_REST_VIDEO_FADE_OUT", 3.8);
        int warmupFrames = ParseIntEnv("THINGS_REST_VIDEO_WARMUP", 240);
        string? audioPath = System.Environment.GetEnvironmentVariable("THINGS_REST_VIDEO_AUDIO");
        string? stillsDir = System.Environment.GetEnvironmentVariable("THINGS_REST_VIDEO_STILLS_DIR");

        int totalFrames = Math.Max(1, (int)Math.Round(durationSec * fps));
        string? outParent = Path.GetDirectoryName(Path.GetFullPath(videoOutPath));
        if (!string.IsNullOrWhiteSpace(outParent))
            Directory.CreateDirectory(outParent);
        if (!string.IsNullOrWhiteSpace(stillsDir))
            Directory.CreateDirectory(stillsDir);

        CharacterModel[] allFive =
        [
            ModelDb.Character<Ironclad>(),
            ModelDb.Character<Silent>(),
            ModelDb.Character<Defect>(),
            ModelDb.Character<Necrobinder>(),
            ModelDb.Character<Regent>(),
        ];

        var (view, room, journeyBg) = BuildJourneyRoomViewport(
            allFive,
            seed: "ambient-video-5p",
            viewportSize: new Vector2I(width, height),
            withUi: false,
            lit: true,
            stackedExtended: false);

        // Verify all latest 02:27-03:15 atmospheric scene layers & updated shaders are active!
        Assert(journeyBg.GetNodeOrNull<TextureRect>("CoastalAtmosphereOverlay")?.Material is ShaderMaterial atmoMat
               && atmoMat.Shader != null
               && atmoMat.Shader.Code.Contains("star_point", StringComparison.Ordinal)
               && atmoMat.Shader.Code.Contains("distant_seabird", StringComparison.Ordinal),
            "Latest CoastalAtmosphereOverlay shader (stars + gliding seabirds + semaphore mist) missing");
        Assert(journeyBg.GetNodeOrNull<TextureRect>("DistantSeaBeacon")?.Material is ShaderMaterial,
            "Latest DistantSeaBeacon missing");
        Assert(journeyBg.GetNodeOrNull<TextureRect>("SemaphoreSignalLamp")?.Material is ShaderMaterial,
            "Latest SemaphoreSignalLamp missing");
        Assert(journeyBg.GetNodeOrNull<TextureRect>("CoastalStationBg")?.Material is ShaderMaterial bgMat
               && bgMat.Shader != null
               && bgMat.Shader.Code.Contains("grass_zone", StringComparison.Ordinal)
               && bgMat.Shader.Code.Contains("cat_sway", StringComparison.Ordinal),
            "Latest bg_grade shader with grass rustle, telegraph wire sway & lantern shimmer missing");
        Assert(journeyBg.GetNodeOrNull<TextureRect>("OceanWaterOverlay")?.Material is ShaderMaterial seaMat
               && seaMat.Shader != null
               && seaMat.Shader.Code.Contains("dusk_shimmer", StringComparison.Ordinal)
               && seaMat.Shader.Code.Contains("wet_glint_col", StringComparison.Ordinal),
            "Latest sea shader with dusk sky reflection & wet-sand shoreline glints missing");
        Assert(journeyBg.GetNodeOrNull<TextureRect>("RestSiteLighting/BrazierHeatHaze")?.Material is ShaderMaterial hazeMat
               && hazeMat.Shader != null && hazeMat.Shader.Code.Contains("heat_strength", StringComparison.Ordinal),
            "Latest BrazierHeatHaze refraction shader missing");
        Assert(journeyBg.GetNodeOrNull<Node>("RestSiteLighting/BrazierSmoke") != null, "Latest BrazierSmoke missing");
        Assert(journeyBg.GetNodeOrNull<Node>("RestSiteLighting/CurbFireSheen") != null, "Latest CurbFireSheen missing");
        Assert(journeyBg.GetNodeOrNull<Node>("RestSiteLighting/LanternMotesNear") != null, "Latest LanternMotesNear missing");
        Assert(journeyBg.GetNodeOrNull<Node>("RestSiteLighting/LanternMotesFar") != null, "Latest LanternMotesFar missing");
        foreach (NRestSiteCharacter ch in room.Characters)
        {
            if (ch.Player?.Character is Defect &&
                ch.GetNodeOrNull<Sprite2D>("JourneyCustomActor/ActorSprite")?.Material is ShaderMaterial defMat)
            {
                Assert(defMat.Shader != null && defMat.Shader.Code.Contains("cape_wind_strength", StringComparison.Ordinal),
                    "Latest Defect billowing cape cloth-wave shader missing");
            }
            if (ch.Player?.Character is Necrobinder &&
                ch.GetNodeOrNull<Sprite2D>("JourneyCustomActor/NecroSoulFire")?.Material is ShaderMaterial sfMat)
            {
                Assert(sfMat.Shader != null && sfMat.Shader.Code.Contains("skull_fade", StringComparison.Ordinal),
                    "Latest vanilla-faithful Necrobinder soulfire skull_fade shader missing");
            }
        }

        var fadeOverlay = new ColorRect
        {
            Name = "CinemaFadeOverlay",
            Color = new Color(0f, 0f, 0f, 0f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        room.AddChild(fadeOverlay);
        fadeOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        GD.Print($"Warming up coastal station particles & shaders for {warmupFrames} frames...");
        for (int w = 0; w < warmupFrames; w++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        var stillFrameIndices = new HashSet<int>();
        if (!string.IsNullOrWhiteSpace(stillsDir))
        {
            double[] sampleFracs = [0.006, 0.16, 0.40, 0.72, 0.975];
            foreach (double frac in sampleFracs)
            {
                int idx = Math.Clamp((int)Math.Round(frac * (totalFrames - 1)), 0, totalFrames - 1);
                stillFrameIndices.Add(idx);
            }
        }

        Process? ffmpeg = null;
        Stream? ffmpegStdin = null;
        var stderrLines = new List<string>();
        bool needConvertRgb8 = false;
        var sw = Stopwatch.StartNew();

        _accumulatedProcessDelta = 0.0;
        _trackingDelta = true;

        try
        {
            for (int i = 0; i < totalFrames; i++)
            {
                double t = i / (double)fps;
                double fadeAlpha = 0.0;
                if (fadeInSec > 0.0 && t < fadeInSec)
                    fadeAlpha = Math.Max(fadeAlpha, 1.0 - SmoothStep01(t / fadeInSec));
                if (fadeOutSec > 0.0 && t > (durationSec - fadeOutSec))
                    fadeAlpha = Math.Max(fadeAlpha, SmoothStep01((t - (durationSec - fadeOutSec)) / fadeOutSec));

                fadeOverlay.Visible = fadeAlpha > 0.0004;
                if (fadeOverlay.Visible)
                    fadeOverlay.Color = new Color(0f, 0f, 0f, (float)fadeAlpha);

                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                using Image img = view.GetTexture().GetImage();
                Assert(img.GetWidth() == width && img.GetHeight() == height,
                    $"Unexpected video frame size: {img.GetSize()} expected {width}x{height}");

                if (ffmpeg == null)
                {
                    string pixFmt;
                    if (img.GetFormat() == Image.Format.Rgb8)
                    {
                        pixFmt = "rgb24";
                    }
                    else if (img.GetFormat() == Image.Format.Rgba8)
                    {
                        pixFmt = "rgba";
                    }
                    else
                    {
                        needConvertRgb8 = true;
                        pixFmt = "rgb24";
                    }

                    var psi = new ProcessStartInfo
                    {
                        FileName = "ffmpeg",
                        UseShellExecute = false,
                        RedirectStandardInput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true,
                    };
                    psi.ArgumentList.Add("-y");
                    psi.ArgumentList.Add("-hide_banner");
                    psi.ArgumentList.Add("-loglevel");
                    psi.ArgumentList.Add("warning");
                    psi.ArgumentList.Add("-f");
                    psi.ArgumentList.Add("rawvideo");
                    psi.ArgumentList.Add("-pixel_format");
                    psi.ArgumentList.Add(pixFmt);
                    psi.ArgumentList.Add("-video_size");
                    psi.ArgumentList.Add($"{width}x{height}");
                    psi.ArgumentList.Add("-framerate");
                    psi.ArgumentList.Add(fps.ToString(CultureInfo.InvariantCulture));
                    psi.ArgumentList.Add("-i");
                    psi.ArgumentList.Add("pipe:0");

                    bool hasAudio = !string.IsNullOrWhiteSpace(audioPath) && File.Exists(audioPath);
                    if (hasAudio)
                    {
                        psi.ArgumentList.Add("-i");
                        psi.ArgumentList.Add(audioPath!);
                        psi.ArgumentList.Add("-map");
                        psi.ArgumentList.Add("0:v:0");
                        psi.ArgumentList.Add("-map");
                        psi.ArgumentList.Add("1:a:0");
                    }

                    psi.ArgumentList.Add("-vf");
                    psi.ArgumentList.Add("scale=out_color_matrix=bt709:out_range=tv");
                    psi.ArgumentList.Add("-c:v");
                    psi.ArgumentList.Add("libx264");
                    psi.ArgumentList.Add("-preset");
                    psi.ArgumentList.Add("medium");
                    psi.ArgumentList.Add("-crf");
                    psi.ArgumentList.Add("15");
                    psi.ArgumentList.Add("-profile:v");
                    psi.ArgumentList.Add("high");
                    psi.ArgumentList.Add("-level:v");
                    psi.ArgumentList.Add("4.2");
                    psi.ArgumentList.Add("-pix_fmt");
                    psi.ArgumentList.Add("yuv420p");
                    psi.ArgumentList.Add("-color_primaries");
                    psi.ArgumentList.Add("bt709");
                    psi.ArgumentList.Add("-color_trc");
                    psi.ArgumentList.Add("bt709");
                    psi.ArgumentList.Add("-colorspace");
                    psi.ArgumentList.Add("bt709");
                    psi.ArgumentList.Add("-color_range");
                    psi.ArgumentList.Add("tv");
                    psi.ArgumentList.Add("-x264-params");
                    psi.ArgumentList.Add("aq-mode=3:aq-strength=1.0:deblock=-1,-1:bframes=4:ref=4:psy-rd=1.0,0.15:colorprim=bt709:transfer=bt709:colormatrix=bt709");

                    if (hasAudio)
                    {
                        psi.ArgumentList.Add("-c:a");
                        psi.ArgumentList.Add("aac");
                        psi.ArgumentList.Add("-b:a");
                        psi.ArgumentList.Add("320k");
                        psi.ArgumentList.Add("-ar");
                        psi.ArgumentList.Add("44100");
                        psi.ArgumentList.Add("-shortest");
                    }

                    psi.ArgumentList.Add("-movflags");
                    psi.ArgumentList.Add("+faststart");
                    psi.ArgumentList.Add(videoOutPath);

                    ffmpeg = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start ffmpeg.");
                    ffmpeg.ErrorDataReceived += (_, e) =>
                    {
                        if (!string.IsNullOrEmpty(e.Data))
                        {
                            lock (stderrLines)
                                stderrLines.Add(e.Data);
                        }
                    };
                    ffmpeg.BeginErrorReadLine();
                    ffmpegStdin = ffmpeg.StandardInput.BaseStream;
                    GD.Print($"Started ffmpeg ({width}x{height}@{fps}fps, fmt={img.GetFormat()}->{pixFmt}, frames={totalFrames}, audio={hasAudio}) -> {videoOutPath}");
                }

                if (needConvertRgb8)
                    img.Convert(Image.Format.Rgb8);

                if (stillFrameIndices.Contains(i) && !string.IsNullOrWhiteSpace(stillsDir))
                {
                    string stillPath = Path.Combine(stillsDir, $"still_f{i:D4}_t{t:F2}s.png");
                    Assert(img.SavePng(stillPath) == Error.Ok, $"Save still {stillPath}");
                }

                byte[] raw = img.GetData();
                ffmpegStdin!.Write(raw, 0, raw.Length);

                if ((i + 1) % 300 == 0 || i + 1 == totalFrames)
                {
                    double elapsed = Math.Max(0.001, sw.Elapsed.TotalSeconds);
                    double effFps = (i + 1) / elapsed;
                    GD.Print($"VIDEO_PROGRESS {i + 1}/{totalFrames} ({(i + 1) * 100.0 / totalFrames:F1}%) wall={elapsed:F1}s speed={effFps:F1}fps engineTime={_accumulatedProcessDelta:F3}s lastDt={_lastProcessDelta:F5}s");
                }
            }

            _trackingDelta = false;
            ffmpegStdin?.Flush();
            ffmpegStdin?.Close();
            ffmpegStdin = null;

            if (ffmpeg != null)
            {
                ffmpeg.WaitForExit();
                if (ffmpeg.ExitCode != 0)
                {
                    string errText = string.Join("\n", stderrLines);
                    throw new InvalidOperationException($"ffmpeg failed with exit code {ffmpeg.ExitCode}:\n{errText}");
                }
            }

            long sizeBytes = new FileInfo(videoOutPath).Length;
            GD.Print($"VIDEO_EXPORT_OK path={videoOutPath} frames={totalFrames} engineTime={_accumulatedProcessDelta:F3}s expectedTime={durationSec:F3}s size={sizeBytes / (1024.0 * 1024.0):F2}MiB wall={sw.Elapsed.TotalSeconds:F1}s");
        }
        finally
        {
            _trackingDelta = false;
            try { ffmpegStdin?.Close(); } catch { }
            try
            {
                if (ffmpeg != null && !ffmpeg.HasExited)
                    ffmpeg.Kill(entireProcessTree: true);
            }
            catch { }
            ffmpeg?.Dispose();
            RemoveChild(view);
            view.QueueFree();
        }

        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
