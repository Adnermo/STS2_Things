using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using Godot;
using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

public partial class DepthsProbeNode : Node
{
    private static int _checks;
    private string _root = null!;

    private static void Assert(bool ok, string text)
    {
        if (!ok)
            throw new InvalidOperationException(text);
        _checks++;
    }

    private static bool SkipUiGuard() => false;

    public override void _Ready()
    {
        AssemblyLoadContext.Default.Resolving += ResolveRuntimeDependency;
        EnsureRuntimeDependency("Sentry");
        EnsureRuntimeDependency("Sentry.Godot");
        _ = Run();
    }

    private async Task CaptureAsync(SubViewport view, string filePath)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using Image img = view.GetTexture().GetImage();
        Assert(img.SavePng(filePath) == Error.Ok, $"Save PNG: {filePath}");
    }

    private async Task Run()
    {
        try
        {
            _root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
            TestMode.TurnOnInternal();
            Assert(ProjectSettings.LoadResourcePack("D:/Steam/steamapps/common/Slay the Spire 2/SlayTheSpire2.pck"), "Vanilla pack");
            Assert(ProjectSettings.LoadResourcePack(System.Environment.GetEnvironmentVariable("THINGS_PROBE_PCK")!), "Mod pack");

            InitializeModelDb();
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly);
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(NJourneyCorridorBackground).Assembly);

            SaveManager.Instance.InitSettingsDataForTest();
            SaveManager.Instance.InitPrefsDataForTest();
            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();

            var ext = GDExtensionManager.LoadExtension(Path.Combine(_root, "addons/spine/spine_godot_extension.gdextension"));
            Assert(ext is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine extension");

            var loaderType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
            var loader = loaderType == null ? null : (ResourceFormatLoader)Activator.CreateInstance(loaderType)!;
            if (loader != null)
                ResourceLoader.AddResourceFormatLoader(loader, true);

            var host = new Harmony("JourneyCorridorPreviewProbe.UiHost");
            host.Patch(
                AccessTools.Method(typeof(CombatStateTracker), "NotifyCombatStateChanged"),
                prefix: new HarmonyMethod(typeof(DepthsProbeNode), nameof(SkipUiGuard)));

            string output = System.Environment.GetEnvironmentVariable("THINGS_PROBE_OUTPUT")!;
            Directory.CreateDirectory(output);

            var view = new SubViewport
            {
                Size = new Vector2I(1920, 1080),
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            };
            AddChild(view);
            GetTree().Root.Size = view.Size;

            DeactivateSyntheticCombat();
            var players = Enumerable.Range(1, 4)
                .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
                .ToList();
            var run = ProbeRuntimeApi.CreateForNewRun(
                players,
                ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList(),
                [],
                GameMode.Standard,
                0,
                "journey-corridor-preview");
            typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
            typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance, new NetSingleplayerGameService());
            typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(0));
            var encounter = ModelDb.Encounter<ThingsScaleBeetleBossEncounter>().ToMutable();
            var room = new CombatRoom(encounter, run);
            run.PushRoom(room);
            foreach (var p in players)
            {
                p.ResetCombatState();
                room.CombatState.AddPlayer(p);
            }
            ActivateSyntheticCombat(room.CombatState);

            NCreature CreatePlayerNode(Creature creature)
            {
                var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, creature);
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, creature.Player!.Character.CreateVisuals());
                return node;
            }

            float fitScale = (1080f / NJourneyCorridorBackground.SegmentNominalHeight) * NThingsBackgroundViewportFitter.OverscanMargin;

            if (string.Equals(System.Environment.GetEnvironmentVariable("THINGS_EXPORT_CREATURE_REFS"), "1", StringComparison.Ordinal))
            {
                await ExportVanillaCreatureRefsAsync(output);
                view.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                DeactivateSyntheticCombat();
                host.UnpatchAll(host.Id);
                if (loader != null)
                    ResourceLoader.RemoveResourceFormatLoader(loader);
                GD.Print($"Journey corridor preview probe: PASS ({_checks} assertions)");
                GetTree().Quit(0);
                return;
            }

            if (string.Equals(System.Environment.GetEnvironmentVariable("THINGS_JOURNEY_MONSTERS_GIF"), "1", StringComparison.Ordinal))
            {
                await RenderJourneyMonstersShowcaseAsync(view, room, players, encounter, fitScale, output);
                view.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                DeactivateSyntheticCombat();
                host.UnpatchAll(host.Id);
                if (loader != null)
                    ResourceLoader.RemoveResourceFormatLoader(loader);
                GD.Print($"Journey monsters showcase render: PASS ({_checks} assertions)");
                GetTree().Quit(0);
                return;
            }

            if (string.Equals(System.Environment.GetEnvironmentVariable("THINGS_JOURNEY_TRAIN_MODE"), "1", StringComparison.Ordinal))
            {
                await RenderJourneyTrainShowcaseAsync(view, players, encounter, fitScale, output);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                view.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                DeactivateSyntheticCombat();
                host.UnpatchAll(host.Id);
                if (loader != null)
                    ResourceLoader.RemoveResourceFormatLoader(loader);
                GD.Print($"Journey train preview probe: PASS ({_checks} assertions)");
                GetTree().Quit(0);
                return;
            }

            // --- Part 0: Native BackgroundAssets discovery across all 6 corridors + Architect gate + infinite library ---
            string[] allBgIds =
            [
                "journey_corridor_01",
                "journey_corridor_02",
                "journey_corridor_worn_01",
                "journey_corridor_worn_02",
                "journey_corridor_ruined_01",
                "journey_corridor_ruined_02",
                "journey_architect_gate",
                "journey_infinite_library",
            ];
            for (int i = 0; i < allBgIds.Length; i++)
            {
                var probeAssets = new BackgroundAssets(allBgIds[i], new Rng((ulong)(101 + i)));
                Assert(probeAssets.BgLayers.Count == 1 && probeAssets.FgLayer != null, $"{allBgIds[i]} native BackgroundAssets discovery");
            }

            // --- Part 1: Sun-Moon Celestial Cycle with Dynamically Rotating Light Direction ---
            bool architectGateOnly = string.Equals(System.Environment.GetEnvironmentVariable("THINGS_ARCHITECT_GATE_ONLY"), "1", StringComparison.Ordinal);
            var cycleTargets = architectGateOnly
                ? new[] { ("journey_architect_gate", "cycle_architect_gate", 36) }
                : new[]
                {
                    ("journey_corridor_ruined_02", "cycle_ruined02", 40),
                    ("journey_corridor_01", "cycle_corridor01", 36),
                    ("journey_architect_gate", "cycle_architect_gate", 36),
                };
            foreach (var (bgId, prefix, animFrames) in cycleTargets)
            {
                var assets = new BackgroundAssets(bgId, new Rng(501UL));
                var world = new Control { Size = view.Size };
                view.AddChild(world);

                var bg = (NJourneyCorridorBackground)NCombatBackground.Create(assets);
                bg.Position = new Vector2(960f, 540f);
                bg.Scale = new Vector2(fitScale, fitScale);
                world.AddChild(bg);

                var team = new Node2D { Position = new Vector2(960f, 540f) };
                world.AddChild(team);
                var heroNodes = new List<NCreature>();
                foreach (var p in players)
                {
                    var hero = CreatePlayerNode(p.Creature);
                    team.AddChild(hero);
                    heroNodes.Add(hero);
                }
                NCombatRoom.PositionPlayersAndPets(heroNodes, encounter.GetCameraScaling(), encounter.FullyCenterPlayers);

                await ToSignal(GetTree().CreateTimer(0.18), SceneTreeTimer.SignalName.Timeout);
                bg.RefreshBindingsAndApply();
                Assert(bg.LitActorCount == 4, $"{bgId} cycle binds 4 players");

                // Key phase stills proving continuous Sun/Moon arc + sweeping ray & cast shadow direction!
                var keyPhases = new (string Name, float Phase, float MinRayX, float MaxRayX)[]
                {
                    ("dawn",     0.065f,  0.30f,  0.50f),
                    ("noon",     0.250f, -0.05f,  0.05f),
                    ("sunset",   0.435f, -0.50f, -0.30f),
                    ("moonrise", 0.580f,  0.22f,  0.40f),
                    ("midnight", 0.750f, -0.05f,  0.05f),
                    ("moonset",  0.920f, -0.40f, -0.22f),
                };

                foreach (var (name, phase, minRx, maxRx) in keyPhases)
                {
                    bg.SetCelestialPhase(phase);
                    bg.SetDeterministicTime(phase * 28.0f);
                    Assert(bg.CurrentRayVector.X >= minRx && bg.CurrentRayVector.X <= maxRx,
                        $"{bgId} phase={name} ray.X={bg.CurrentRayVector.X:F3} expected [{minRx:F2},{maxRx:F2}]");
                    await CaptureAsync(view, Path.Combine(output, $"{prefix}_{name}_4p.png"));
                }

                // Also capture a clean (actor-free) Dusk/Dawn architectural still for the Architect Gate!
                if (bgId == "journey_architect_gate")
                {
                    team.Visible = false;
                    bg.SetCelestialPhase(0.085f);
                    bg.SetDeterministicTime(2.4f);
                    await CaptureAsync(view, Path.Combine(output, $"{prefix}_clean_dawn.png"));
                    bg.SetCelestialPhase(0.435f);
                    bg.SetDeterministicTime(12.2f);
                    await CaptureAsync(view, Path.Combine(output, $"{prefix}_clean_sunset.png"));
                    team.Visible = true;
                }

                // Full seamless 0.00 -> 1.00 Sun-Moon cycle animation frames!
                string animDir = Path.Combine(output, $"anim_{prefix}");
                Directory.CreateDirectory(animDir);
                for (int f = 0; f < animFrames; f++)
                {
                    float phase = f / (float)animFrames;
                    bg.SetCelestialPhase(phase);
                    bg.SetDeterministicTime(phase * 28.0f);
                    for (int step = 0; step < 2; step++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await CaptureAsync(view, Path.Combine(animDir, $"f_{f:D2}.png"));
                }

                // Live 30-frame 1080p render benchmark (without PNG disk I/O)
                bg.SetCelestialPhase(null);
                bg.SetDeterministicTime(null);
                var swCor = System.Diagnostics.Stopwatch.StartNew();
                const int benchFrames = 30;
                for (int b = 0; b < benchFrames; b++)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                }
                swCor.Stop();
                GD.Print($"Bench {bgId} (1920x1080, 4P live): {swCor.Elapsed.TotalMilliseconds / benchFrames:F2} ms/frame");

                world.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // --- Part 2: Infinitely Upward-Extending Cylindrical Library (Static Gaze + Dual-Mode Infinite Ascent!) ---
            if (!architectGateOnly)
            {
                var assets = new BackgroundAssets("journey_infinite_library", new Rng(601UL));
                var world = new Control { Size = view.Size };
                view.AddChild(world);

                var rawBg = NCombatBackground.Create(assets);
                Assert(rawBg is NJourneyLibraryBackground, "journey_infinite_library root is NJourneyLibraryBackground");
                var lib = (NJourneyLibraryBackground)rawBg;
                lib.Position = new Vector2(960f, 540f);
                lib.Scale = new Vector2(fitScale, fitScale);
                world.AddChild(lib);

                var team = new Node2D { Position = new Vector2(960f, 540f) };
                world.AddChild(team);
                var heroNodes = new List<NCreature>();
                foreach (var p in players)
                {
                    var hero = CreatePlayerNode(p.Creature);
                    team.AddChild(hero);
                    heroNodes.Add(hero);
                }
                NCombatRoom.PositionPlayersAndPets(heroNodes, encounter.GetCameraScaling(), encounter.FullyCenterPlayers);

                await ToSignal(GetTree().CreateTimer(0.20), SceneTreeTimer.SignalName.Timeout);
                lib.RefreshBindingsAndApply();
                Assert(lib.LitActorCount == 4, $"Library binds all 4 players (actual={lib.LitActorCount})");

                // Mode A: Static Monumental Towering Gaze (clean + 4P Ironclads)
                lib.SetRotationSeed(10.0f);
                lib.SetInfiniteAscent(false);
                lib.SetDeterministicState(2.2f, 0.0f);
                team.Visible = true;
                await CaptureAsync(view, Path.Combine(output, "library_static_4p.png"));
                team.Visible = false;
                await CaptureAsync(view, Path.Combine(output, "library_static_clean.png"));

                // Mode B: Slow separated horizontal counter-rotating tiers (56 frames looping 0.0 -> 1.0 seamlessly!)
                lib.SetRotationSeed(10.0f);
                lib.SetInfiniteAscent(true, 0.028f);
                team.Visible = true;
                string libAnimDir = Path.Combine(output, "anim_infinite_library");
                if (Directory.Exists(libAnimDir))
                    Directory.Delete(libAnimDir, true);
                Directory.CreateDirectory(libAnimDir);
                const int libFrames = 56;
                for (int f = 0; f < libFrames; f++)
                {
                    float frac = f / (float)libFrames;
                    lib.SetDeterministicState(frac * 18.0f, frac);
                    for (int step = 0; step < 2; step++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await CaptureAsync(view, Path.Combine(libAnimDir, $"f_{f:D2}.png"));
                }

                // Live 30-frame 1080p render benchmark (without PNG disk I/O)
                lib.SetDeterministicState(null, null);
                var swLib = System.Diagnostics.Stopwatch.StartNew();
                const int libBenchFrames = 30;
                for (int b = 0; b < libBenchFrames; b++)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                }
                swLib.Stop();
                GD.Print($"Bench journey_infinite_library (1920x1080, 4P live): {swLib.Elapsed.TotalMilliseconds / libBenchFrames:F2} ms/frame");

                world.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            view.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            DeactivateSyntheticCombat();
            host.UnpatchAll(host.Id);
            if (loader != null)
                ResourceLoader.RemoveResourceFormatLoader(loader);

            File.WriteAllText(
                Path.Combine(output, "report.json"),
                JsonSerializer.Serialize(new
                {
                    assertions = _checks,
                    corridors = allBgIds,
                    features = new[] { "SunMoonCelestialCycle", "DynamicRotatingLight", "InfiniteCylindricalLibrary" },
                    status = "PASS",
                }));
            GD.Print($"Journey corridor preview probe: PASS ({_checks} assertions)");
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }

    private async Task RenderJourneyMonstersShowcaseAsync(
        SubViewport view,
        CombatRoom room,
        IReadOnlyList<Player> partyPlayers,
        EncounterModel encounter,
        float fitScale,
        string output)
    {
        Player heroPlayer = partyPlayers[0];
        long manualMode = ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual");
        const float dt = 0.05f;

        NCreature CreatePlayerNode(Creature creature)
        {
            var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, creature);
            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, creature.Player!.Character.CreateVisuals());
            return node;
        }

        NCreature CreateMonsterNode(MonsterModel monster, string scenePath)
        {
            room.CombatState.CreateCreature(monster, CombatSide.Enemy, null);
            var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, monster.Creature);
            var visuals = GD.Load<PackedScene>(scenePath).Instantiate<NCreatureVisuals>();
            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
            return node;
        }

        static void HideUiBars(NCreature creatureNode)
        {
            foreach (string childName in new[] { "HealthBar", "StateDisplay", "IntentContainer", "OrbManager", "Hitbox" })
            {
                if (creatureNode.GetNodeOrNull<CanvasItem>(childName) is { } ci)
                    ci.Visible = false;
            }
        }

        static Node2D GetSpine(NCreature node) => node.Visuals.GetNode<Node2D>("Visuals");

        static void SetAnim(Node2D sprite, string clip, bool loop)
        {
            new MegaSprite(sprite).GetAnimationState().SetAnimation(clip, loop, 0);
        }

        static void TryFlinch(Node2D sprite)
        {
            GodotObject data = sprite.Call("get_skeleton").AsGodotObject().Call("get_data").AsGodotObject();
            string? clip = data.Call("find_animation", "hurt").AsGodotObject() != null
                ? "hurt"
                : (data.Call("find_animation", "hit").AsGodotObject() != null ? "hit" : null);
            if (clip != null)
            {
                var animState = new MegaSprite(sprite).GetAnimationState();
                animState.SetAnimation(clip, false, 0);
                animState.AddAnimation("idle_loop", 0f, true, 0);
            }
        }

        string? onlySeq = System.Environment.GetEnvironmentVariable("THINGS_JOURNEY_ONLY");
        bool runTotems = string.IsNullOrWhiteSpace(onlySeq) || string.Equals(onlySeq, "all", StringComparison.OrdinalIgnoreCase) || string.Equals(onlySeq, "totems", StringComparison.OrdinalIgnoreCase);
        bool runArsonist = string.IsNullOrWhiteSpace(onlySeq) || string.Equals(onlySeq, "all", StringComparison.OrdinalIgnoreCase) || string.Equals(onlySeq, "arsonist", StringComparison.OrdinalIgnoreCase);
        bool runSnuffer = string.IsNullOrWhiteSpace(onlySeq) || string.Equals(onlySeq, "all", StringComparison.OrdinalIgnoreCase) || string.Equals(onlySeq, "snuffer", StringComparison.OrdinalIgnoreCase);
        bool runEclipse = string.IsNullOrWhiteSpace(onlySeq) || string.Equals(onlySeq, "all", StringComparison.OrdinalIgnoreCase) || string.Equals(onlySeq, "eclipse", StringComparison.OrdinalIgnoreCase);
        bool runPocketwatch = string.IsNullOrWhiteSpace(onlySeq) || string.Equals(onlySeq, "all", StringComparison.OrdinalIgnoreCase) || string.Equals(onlySeq, "pocketwatch", StringComparison.OrdinalIgnoreCase);
        bool runVakuuLibrary = string.Equals(onlySeq, "vakuu_library", StringComparison.OrdinalIgnoreCase);

        // --- Sequence 1: Sun & Moon Totems Duo inside StarryNight <-> Daylight Journey Corridor ---
        if (runTotems)
        {
            string seqDir = Path.Combine(output, "seq_sun_moon_totems");
            if (Directory.Exists(seqDir))
                Directory.Delete(seqDir, true);
            Directory.CreateDirectory(seqDir);

            var assets = new BackgroundAssets("things_sun_moon_totems_encounter", new Rng(777UL));
            var world = new Control { Size = view.Size };
            view.AddChild(world);

            var bg = (NJourneyCorridorBackground)NCombatBackground.Create(assets);
            bg.Position = new Vector2(960f, 540f);
            bg.Scale = new Vector2(fitScale, fitScale);
            world.AddChild(bg);

            var team = new Node2D { Position = new Vector2(960f, 540f) };
            world.AddChild(team);
            var hero = CreatePlayerNode(heroPlayer.Creature);
            team.AddChild(hero);
            NCombatRoom.PositionPlayersAndPets([hero], encounter.GetCameraScaling(), encounter.FullyCenterPlayers);

            var enemies = new Node2D { Position = Vector2.Zero };
            world.AddChild(enemies);
            var sunNode = CreateMonsterNode(ModelDb.Monster<ThingsSunTotem>().ToMutable(), "res://scenes/creature_visuals/sun_totem.tscn");
            sunNode.Position = new Vector2(1210f, 750f);
            enemies.AddChild(sunNode);
            var moonNode = CreateMonsterNode(ModelDb.Monster<ThingsMoonTotem>().ToMutable(), "res://scenes/creature_visuals/moon_totem.tscn");
            moonNode.Position = new Vector2(1610f, 740f);
            enemies.AddChild(moonNode);

            for (int i = 0; i < 4; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            HideUiBars(hero);
            HideUiBars(sunNode);
            HideUiBars(moonNode);

            bg.SetProcess(false);
            bg.SetMood(JourneySkyMood.StarryNight, instant: true);
            bg.RefreshBindingsAndApply();
            Assert(bg.LitActorCount == 3, $"Sun/Moon showcase bound {bg.LitActorCount} actors, expected 3");

            Node2D heroSp = GetSpine(hero);
            Node2D sunSp = GetSpine(sunNode);
            Node2D moonSp = GetSpine(moonNode);
            heroSp.Call("set_update_mode", manualMode);
            sunSp.Call("set_update_mode", manualMode);
            moonSp.Call("set_update_mode", manualMode);
            SetAnim(heroSp, "idle_loop", true);
            SetAnim(sunSp, "idle_loop", true);
            SetAnim(moonSp, "idle_loop", true);

            const int totalFrames = 186;
            for (int f = 0; f < totalFrames; f++)
            {
                if (f == 18) { SetAnim(sunSp, "cast", false); SetAnim(moonSp, "defend", false); }
                if (f == 30) { bg.SetMood(JourneySkyMood.Daylight, instant: false, fadeSeconds: 1.35f); }
                if (f == 42) { SetAnim(moonSp, "idle_loop", true); }
                if (f == 47) { SetAnim(sunSp, "attack", false); }
                if (f == 58) { TryFlinch(heroSp); }
                if (f == 74) { SetAnim(sunSp, "defend", false); SetAnim(moonSp, "cast", false); }
                if (f == 86) { bg.SetMood(JourneySkyMood.StarryNight, instant: false, fadeSeconds: 1.35f); }
                if (f == 98) { SetAnim(sunSp, "idle_loop", true); }
                if (f == 103) { SetAnim(moonSp, "attack", false); }
                if (f == 114) { TryFlinch(heroSp); }
                if (f == 130) { SetAnim(sunSp, "die", false); SetAnim(moonSp, "idle_loop", true); }
                if (f == 135) { SetAnim(moonSp, "power_up", false); }
                if (f == 161) { SetAnim(sunSp, "revive", false); SetAnim(moonSp, "idle_loop", true); }
                if (f == 177) { SetAnim(sunSp, "idle_loop", true); }

                heroSp.Call("update_skeleton", dt);
                sunSp.Call("update_skeleton", dt);
                moonSp.Call("update_skeleton", dt);
                bg._Process(dt);

                await CaptureAsync(view, Path.Combine(seqDir, $"f_{f:D3}.png"));
            }

            world.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // --- Sequence 2: Arsonist V2 inside Sunlit Journey Corridor ---
        if (runArsonist)
        {
            string seqDir = Path.Combine(output, "seq_arsonist");
            if (Directory.Exists(seqDir))
                Directory.Delete(seqDir, true);
            Directory.CreateDirectory(seqDir);

            var assets = new BackgroundAssets("things_arsonist_encounter", new Rng(888UL));
            var world = new Control { Size = view.Size };
            view.AddChild(world);

            var bg = (NJourneyCorridorBackground)NCombatBackground.Create(assets);
            bg.Position = new Vector2(960f, 540f);
            bg.Scale = new Vector2(fitScale, fitScale);
            world.AddChild(bg);

            var team = new Node2D { Position = new Vector2(960f, 540f) };
            world.AddChild(team);
            var hero = CreatePlayerNode(heroPlayer.Creature);
            team.AddChild(hero);
            NCombatRoom.PositionPlayersAndPets([hero], encounter.GetCameraScaling(), encounter.FullyCenterPlayers);

            var enemies = new Node2D { Position = Vector2.Zero };
            world.AddChild(enemies);
            var arsonNode = CreateMonsterNode(ModelDb.Monster<ThingsArsonist>().ToMutable(), "res://scenes/creature_visuals/arsonist.tscn");
            arsonNode.Position = new Vector2(1340f, 750f);
            enemies.AddChild(arsonNode);

            for (int i = 0; i < 4; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            HideUiBars(hero);
            HideUiBars(arsonNode);

            bg.SetProcess(false);
            bg.SetMood(JourneySkyMood.Daylight, instant: true);
            bg.RefreshBindingsAndApply();
            Assert(bg.LitActorCount == 2, $"Arsonist showcase bound {bg.LitActorCount} actors, expected 2");

            Node2D heroSp = GetSpine(hero);
            Node2D arsonSp = GetSpine(arsonNode);
            heroSp.Call("set_update_mode", manualMode);
            arsonSp.Call("set_update_mode", manualMode);
            SetAnim(heroSp, "idle_loop", true);
            SetAnim(arsonSp, "idle_loop", true);

            const int totalFrames = 188;
            for (int f = 0; f < totalFrames; f++)
            {
                if (f == 17) { SetAnim(arsonSp, "cast", false); }
                if (f == 30) { TryFlinch(heroSp); }
                if (f == 49) { SetAnim(arsonSp, "power_up", false); }
                if (f == 76) { SetAnim(arsonSp, "attack", false); }
                if (f == 87) { TryFlinch(heroSp); }
                if (f == 105) { SetAnim(arsonSp, "flame_burst", false); }
                if (f == 114 || f == 124) { TryFlinch(heroSp); }
                if (f == 136) { SetAnim(arsonSp, "hurt", false); }
                if (f == 147) { SetAnim(arsonSp, "die", false); }
                if (f == 173) { SetAnim(arsonSp, "revive", false); }

                heroSp.Call("update_skeleton", dt);
                arsonSp.Call("update_skeleton", dt);
                bg._Process(dt);

                await CaptureAsync(view, Path.Combine(seqDir, $"f_{f:D3}.png"));
            }

            world.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // --- Sequence 3: Non-Humanoid Lantern Snuffer inside Dusk -> Night (3->2->1->0 Permanent Blackout) -> Golden Sunrise Stun Corridor ---
        if (runSnuffer)
        {
            string seqDir = Path.Combine(output, "seq_lantern_snuffer");
            if (Directory.Exists(seqDir))
                Directory.Delete(seqDir, true);
            Directory.CreateDirectory(seqDir);

            var assets = new BackgroundAssets("things_lantern_snuffer_encounter", new Rng(999UL));
            var world = new Control { Size = view.Size };
            view.AddChild(world);

            var bg = (NJourneyCorridorBackground)NCombatBackground.Create(assets);
            bg.Position = new Vector2(960f, 540f);
            bg.Scale = new Vector2(fitScale, fitScale);
            world.AddChild(bg);

            var team = new Node2D { Position = new Vector2(960f, 540f) };
            world.AddChild(team);
            var hero = CreatePlayerNode(heroPlayer.Creature);
            team.AddChild(hero);
            NCombatRoom.PositionPlayersAndPets([hero], encounter.GetCameraScaling(), encounter.FullyCenterPlayers);

            var enemies = new Node2D { Position = Vector2.Zero };
            world.AddChild(enemies);
            var snufferNode = CreateMonsterNode(ModelDb.Monster<ThingsLanternSnuffer>().ToMutable(), "res://scenes/creature_visuals/lantern_snuffer.tscn");
            snufferNode.Position = new Vector2(1380f, 755f);
            enemies.AddChild(snufferNode);

            for (int i = 0; i < 4; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            HideUiBars(hero);
            HideUiBars(snufferNode);

            bg.SetProcess(false);
            bg.SetMood(JourneySkyMood.Dusk, instant: true);
            bg.SetLitLanternGroupCount(3);
            bg.RefreshBindingsAndApply();
            Assert(bg.LitActorCount == 2, $"Lantern Snuffer showcase bound {bg.LitActorCount} actors, expected 2");
            Assert(bg.LitLanternGroupCount == 3, "Lantern Snuffer starts with 3 lit corridor wall-lantern pairs");

            Node2D heroSp = GetSpine(hero);
            Node2D snufferSp = GetSpine(snufferNode);
            heroSp.Call("set_update_mode", manualMode);
            snufferSp.Call("set_update_mode", manualMode);
            SetAnim(heroSp, "idle_loop", true);
            SetAnim(snufferSp, "idle_loop", true);

            const int totalFrames = 224;
            for (int f = 0; f < totalFrames; f++)
            {
                // Dusk idle (0..15) -> T1 Snuff #1 (3->2 lanterns)
                if (f == 16) { SetAnim(snufferSp, "cast", false); }
                if (f == 28) { bg.SetLitLanternGroupCount(2); TryFlinch(heroSp); }
                // T2 Snuff #2 (2->1 lanterns + Dusk -> StarryNight crossfade)
                if (f == 46) { SetAnim(snufferSp, "cast", false); }
                if (f == 58)
                {
                    bg.SetLitLanternGroupCount(1);
                    bg.SetMood(JourneySkyMood.StarryNight, instant: false, fadeSeconds: 1.25f);
                    TryFlinch(heroSp);
                }
                // T3 Snuff #3 (1->0 permanent total blackout!)
                if (f == 76) { SetAnim(snufferSp, "cast", false); }
                if (f == 88) { bg.SetLitLanternGroupCount(0); TryFlinch(heroSp); }
                // T4 Blackout Thrash (2-hit dark_swipe in pitch darkness)
                if (f == 106) { SetAnim(snufferSp, "dark_swipe", false); }
                if (f == 115 || f == 124) { TryFlinch(heroSp); }
                // T5 Sunrise Stun (Golden Daylight floods in, 0 lanterns remain unlit, bell-visor dazzle stun!)
                if (f == 137)
                {
                    bg.SetMood(JourneySkyMood.Daylight, instant: false, fadeSeconds: 1.25f);
                    SetAnim(snufferSp, "stun", false);
                }
                // T6 Daylight Squint & Defend
                if (f == 167) { SetAnim(snufferSp, "defend", false); }
                // Die collapse onto stone floor
                if (f == 193) { SetAnim(snufferSp, "die", false); }

                heroSp.Call("update_skeleton", dt);
                snufferSp.Call("update_skeleton", dt);
                bg._Process(dt);

                await CaptureAsync(view, Path.Combine(seqDir, $"f_{f:D3}.png"));
            }

            Assert(bg.LitLanternGroupCount == 0, "Corridor wall lanterns remain permanently 0 after Sunrise");
            world.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // --- Sequence 4: Solar Eclipse Devourer (Act 3 Elite) — Daylight 0% -> 38% -> 74% -> 100% Total Solar Eclipse -> Solar Exhale! ---
        if (runEclipse)
        {
            string seqDir = Path.Combine(output, "seq_eclipse_devourer");
            if (Directory.Exists(seqDir))
                Directory.Delete(seqDir, true);
            Directory.CreateDirectory(seqDir);

            var assets = new BackgroundAssets("things_eclipse_devourer_encounter", new Rng(1024UL));
            var world = new Control { Size = view.Size };
            view.AddChild(world);

            var bg = (NJourneyCorridorBackground)NCombatBackground.Create(assets);
            bg.Position = new Vector2(960f, 540f);
            bg.Scale = new Vector2(fitScale, fitScale);
            world.AddChild(bg);

            var team = new Node2D { Position = new Vector2(960f, 540f) };
            world.AddChild(team);
            var hero = CreatePlayerNode(heroPlayer.Creature);
            team.AddChild(hero);
            NCombatRoom.PositionPlayersAndPets([hero], encounter.GetCameraScaling(), encounter.FullyCenterPlayers);

            var enemies = new Node2D { Position = Vector2.Zero };
            world.AddChild(enemies);
            var devNode = CreateMonsterNode(ModelDb.Monster<ThingsEclipseDevourer>().ToMutable(), "res://scenes/creature_visuals/eclipse_devourer.tscn");
            devNode.Position = new Vector2(1380f, 755f);
            enemies.AddChild(devNode);

            for (int i = 0; i < 4; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            HideUiBars(hero);
            HideUiBars(devNode);

            bg.SetProcess(false);
            bg.SetMoodWeights(new Vector3(1f, 0f, 0f), JourneySkyMood.Daylight, instant: true, fadeSeconds: 0f);
            bg.SetSolarEclipse(true, 0f, instant: true, fadeSeconds: 0f);
            bg.RefreshBindingsAndApply();
            Assert(bg.LitActorCount == 2, $"Eclipse Devourer showcase bound {bg.LitActorCount} actors, expected 2");
            Assert(bg.SolarEclipseActive && bg.SolarEclipseProgress < 0.01f, "Eclipse Devourer starts in Radiant Daylight 0%");

            Node2D heroSp = GetSpine(hero);
            Node2D devSp = GetSpine(devNode);
            heroSp.Call("set_update_mode", manualMode);
            devSp.Call("set_update_mode", manualMode);
            SetAnim(heroSp, "idle_loop", true);
            SetAnim(devSp, "idle_loop", true);

            const int totalFrames = 268;
            for (int f = 0; f < totalFrames; f++)
            {
                // Two complete 1.30s V5 2.5D dorsal/ventral wingbeat cycles in Radiant Daylight (f=0..51 = 2.60s @ 20fps)
                // -> T1 Solar Peck 1 (0% -> 38% Partial Bite Dusk)
                if (f == 52) { SetAnim(devSp, "solar_bite", false); }
                if (f == 63)
                {
                    bg.SetSolarEclipse(true, 0.38f, instant: false, fadeSeconds: 1.10f);
                    bg.SetMoodWeights(new Vector3(0.20f, 0.80f, 0f), JourneySkyMood.Dusk, instant: false, fadeSeconds: 1.10f);
                    TryFlinch(heroSp);
                }
                // T2 Solar Peck 2 (38% -> 74% Blood-Crimson Crescent)
                if (f == 82) { SetAnim(devSp, "solar_bite", false); }
                if (f == 93)
                {
                    bg.SetSolarEclipse(true, 0.74f, instant: false, fadeSeconds: 1.10f);
                    bg.SetMoodWeights(new Vector3(0f, 0.55f, 0.45f), JourneySkyMood.Dusk, instant: false, fadeSeconds: 1.10f);
                    TryFlinch(heroSp);
                }
                // T3 Eclipse Descent (74% -> 100% TOTAL SOLAR ECLIPSE! Dark dorsal mantle cloak -> towering imperial wingspan!)
                if (f == 112) { SetAnim(devSp, "eclipse_ascend", false); }
                if (f == 125)
                {
                    bg.SetSolarEclipse(true, 1.00f, instant: false, fadeSeconds: 1.00f);
                    bg.SetMoodWeights(new Vector3(0f, 0.08f, 0.92f), JourneySkyMood.StarryNight, instant: false, fadeSeconds: 1.00f);
                    TryFlinch(heroSp);
                }
                // T4 Eclipse Rend (Hit 1 low peregrine talon swoop -> vault -> Hit 2 overhead dorsal wing-buffet cleave!)
                if (f == 146) { SetAnim(devSp, "eclipse_rend", false); }
                if (f == 155 || f == 164) { TryFlinch(heroSp); }
                // T5 Solar Exhale (strike + towering wing-spread Sun regurgitation back to 0% Radiant Daylight!)
                if (f == 180) { SetAnim(devSp, "solar_exhale", false); }
                if (f == 191) { TryFlinch(heroSp); }
                if (f == 199)
                {
                    bg.SetSolarEclipse(true, 0.00f, instant: false, fadeSeconds: 1.15f);
                    bg.SetMoodWeights(new Vector3(1f, 0f, 0f), JourneySkyMood.Daylight, instant: false, fadeSeconds: 1.15f);
                }
                // Smooth 1-cycle Daylight hover recovery (f=214..239) before Die collapse onto stone corridor floor
                if (f == 214) { SetAnim(devSp, "idle_loop", true); }
                if (f == 240) { SetAnim(devSp, "die", false); }

                heroSp.Call("update_skeleton", dt);
                devSp.Call("update_skeleton", dt);
                bg._Process(dt);

                await CaptureAsync(view, Path.Combine(seqDir, $"f_{f:D3}.png"));
            }

            Assert(bg.SolarEclipseProgress < 0.05f, "Solar Exhale restored corridor sky back to 0% Radiant Daylight");
            world.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // --- Sequence 5: Timewarp Pocketwatch (时间扭曲之怀表) — Real-Time 24-Hour Celestial Cycle & Live Clock Hands! ---
        if (runPocketwatch)
        {
            string seqDir = Path.Combine(output, "seq_timewarp_pocketwatch");
            if (Directory.Exists(seqDir))
                Directory.Delete(seqDir, true);
            Directory.CreateDirectory(seqDir);

            var assets = new BackgroundAssets("things_timewarp_pocketwatch_encounter", new Rng(2400UL));
            var world = new Control { Size = view.Size };
            view.AddChild(world);

            var bg = (NJourneyCorridorBackground)NCombatBackground.Create(assets);
            bg.Position = new Vector2(960f, 540f);
            bg.Scale = new Vector2(fitScale, fitScale);
            world.AddChild(bg);

            var team = new Node2D { Position = new Vector2(960f, 540f) };
            world.AddChild(team);
            var hero = CreatePlayerNode(heroPlayer.Creature);
            team.AddChild(hero);
            NCombatRoom.PositionPlayersAndPets([hero], encounter.GetCameraScaling(), encounter.FullyCenterPlayers);

            var enemies = new Node2D { Position = Vector2.Zero };
            world.AddChild(enemies);
            var watchNode = CreateMonsterNode(ModelDb.Monster<ThingsTimewarpPocketwatch>().ToMutable(), "res://scenes/creature_visuals/timewarp_pocketwatch.tscn");
            watchNode.Position = new Vector2(1380f, 755f);
            enemies.AddChild(watchNode);

            for (int i = 0; i < 4; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            HideUiBars(hero);
            HideUiBars(watchNode);

            var clockSync = watchNode.Visuals.GetNodeOrNull<NTimewarpPocketwatchClockSync>("ClockSync");
            Assert(clockSync != null, "Timewarp Pocketwatch scene has ClockSync child node");
            clockSync!.SetProcess(false);
            clockSync.SetStopped(false);

            bg.SetProcess(false);
            bg.SetSolarEclipse(false, 0f, instant: true);
            bg.SetLitLanternGroupCount(3);
            bg.SetCelestialPhaseSmooth(STS2_Things.Powers.ThingsTimewarpClockPower.HourToCelestialPhase(0), durationSeconds: 0f);
            bg.RefreshBindingsAndApply();
            Assert(bg.LitActorCount == 2, $"Timewarp Pocketwatch showcase bound {bg.LitActorCount} actors, expected 2");

            Node2D heroSp = GetSpine(hero);
            Node2D watchSp = GetSpine(watchNode);
            heroSp.Call("set_update_mode", manualMode);
            watchSp.Call("set_update_mode", manualMode);
            SetAnim(heroSp, "idle_loop", true);
            SetAnim(watchSp, "summon", false);
            clockSync.SetHourImmediate(0f);
            clockSync.SetEscapementTime(0f);

            static float StepAdvanceHours(float frame, float startFrame, float endFrame, float startHour, float endHour)
            {
                float u = Math.Clamp((frame - startFrame) / (endFrame - startFrame), 0f, 1f);
                float span = endHour - startHour;
                float raw = u * span;
                float whole = MathF.Floor(raw);
                float frac = raw - whole;
                float s = frac * frac * (3f - 2f * frac);
                float eased = s * s * (3f - 2f * s);
                return startHour + MathF.Min(span, whole + eased);
            }

            const int totalFrames = 260;
            for (int f = 0; f < totalFrames; f++)
            {
                // Smoothly-stepped card-play 24h cycle:
                // 00:00 hold (f=0..38) -> 00:00..06:00 (f=38..62) -> 06:00..12:00 (f=74..94)
                // -> 12:00..18:00 (f=108..124) -> 18:00..24:00 (f=138..162) -> 24:00 hold (f=162..259)
                float liveHours = f <= 38 ? 0f
                    : f <= 62 ? StepAdvanceHours(f, 38f, 62f, 0f, 6f)
                    : f <= 74 ? 6f
                    : f <= 94 ? StepAdvanceHours(f, 74f, 94f, 6f, 12f)
                    : f <= 108 ? 12f
                    : f <= 124 ? StepAdvanceHours(f, 108f, 124f, 12f, 18f)
                    : f <= 138 ? 18f
                    : f <= 162 ? StepAdvanceHours(f, 138f, 162f, 18f, 24f)
                    : 24f;
                float phase = ((liveHours + 18f) % 24f) / 24f;
                bg.SetCelestialPhaseSmooth(phase, durationSeconds: 0f, forceForward: false);

                // f=0..17 (0.85s): summon (LID SHUT -> crown press -> 3D hunter lid pops wide open at 00:00!)
                // f=18..57 (2.00s): full 1-cycle idle_loop (top-suspended poise, 4-beat escapement tick-tock, live 2Hz second hand!)
                if (f == 18) { SetAnim(watchSp, "idle_loop", true); }

                // f=58..87 (1.45s): reverberate around 06:00 Dawn ("Tick — Tock — CLAP!" 3 escalating lid-snap hits!)
                if (f == 58) { SetAnim(watchSp, "reverberate", false); }
                if (f == 65 || f == 72 || f == 78) { TryFlinch(heroSp); }

                // f=88..115 (1.35s): ripple around 12:00 High Noon (3-click crown wind -> armored lid shut -> fling open burst!)
                if (f == 88) { SetAnim(watchSp, "ripple", false); }
                if (f == 99) { TryFlinch(heroSp); }

                // f=116..144 (1.40s): pendulum_slam around 18:00 Sunset (untangled back-hoist -> crescent hammer cleave!)
                if (f == 116) { SetAnim(watchSp, "pendulum_slam", false); }
                if (f == 128) { TryFlinch(heroSp); }

                // f=145..159 (0.70s): hurt around 22:00 Late Night (brass top-bow clang & lid clatter -> brief idle_loop!)
                if (f == 145)
                {
                    var animState = new MegaSprite(watchSp).GetAnimationState();
                    animState.SetAnimation("hurt", false, 0);
                    animState.AddAnimation("idle_loop", 0f, true, 0);
                }

                // f=160..191 (1.55s): midnight_chime at 24:00 Midnight (overwound tremor -> cathedral lid-pop & twin shockwaves!)
                if (f == 160) { SetAnim(watchSp, "midnight_chime", false); }
                if (f == 170) { TryFlinch(heroSp); }

                // f=192..219 (1.40s): settled post-midnight idle_loop hold at 24:00 before death
                if (f == 192) { SetAnim(watchSp, "idle_loop", true); }

                // f=220..259 (2.00s): die (1.35s) + closed-lid floor rest; halt live 2Hz escapement second hand on death!
                if (f == 220)
                {
                    clockSync.SetStopped(true);
                    SetAnim(watchSp, "die", false);
                }

                if (f < 220)
                    clockSync.SetHourImmediate(liveHours);
                clockSync.SetEscapementTime(f < 220 ? f * dt : 220 * dt);

                heroSp.Call("update_skeleton", dt);
                watchSp.Call("update_skeleton", dt);
                bg._Process(dt);

                await CaptureAsync(view, Path.Combine(seqDir, $"f_{f:D3}.png"));
            }

            world.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // --- Sequence 6: Vakuu's Hand (我·瓦库之余孽) Installed inside Act 3 Infinite Rotating Wooden Library! ---
        if (runVakuuLibrary)
        {
            string seqDir = Path.Combine(output, "seq_vakuu_library");
            if (Directory.Exists(seqDir))
                Directory.Delete(seqDir, true);
            Directory.CreateDirectory(seqDir);

            var vakuuEncounter = (ThingsVakuuRemnantElite)ModelDb.Encounter<ThingsVakuuRemnantElite>().ToMutable();
            var bgAssets = new BackgroundAssets("things_vakuu_remnant_elite", new Rng(3100UL));
            Assert(bgAssets.BgLayers.Count == 1 && bgAssets.FgLayer != null, "things_vakuu_remnant_elite native BackgroundAssets discovery");

            // Load actual Marker2D positions directly from things_vakuu_remnant_elite.tscn!
            var encScene = GD.Load<PackedScene>("res://scenes/encounters/things_vakuu_remnant_elite.tscn");
            Assert(encScene != null, "things_vakuu_remnant_elite.tscn loads");
            Control encLayout = encScene!.Instantiate<Control>();
            Vector2[] handMarkers = new[] { "hand_0", "hand_1", "hand_2", "hand_3" }
                .Select(slot => encLayout.GetNode<Marker2D>(slot).Position)
                .ToArray();
            encLayout.Free();

            // 6A. 4P Formation Grounding & UI Safe-Zone Audit (4 Ironclads vs 4 Ghost Hands on Circular Library Dais!)
            {
                var world4 = new Control { Size = view.Size };
                view.AddChild(world4);

                var rawBg4 = NCombatBackground.Create(bgAssets);
                Assert(rawBg4 is NJourneyLibraryBackground, "things_vakuu_remnant_elite instantiates NJourneyLibraryBackground (4P)");
                var bg4 = (NJourneyLibraryBackground)rawBg4;
                bg4.Position = new Vector2(960f, 540f);
                bg4.Scale = new Vector2(fitScale, fitScale);
                world4.AddChild(bg4);

                var team4 = new Node2D { Position = new Vector2(960f, 540f) };
                world4.AddChild(team4);
                var heroNodes4 = new List<NCreature>();
                foreach (var p in partyPlayers)
                {
                    var hn = CreatePlayerNode(p.Creature);
                    team4.AddChild(hn);
                    heroNodes4.Add(hn);
                }
                NCombatRoom.PositionPlayersAndPets(heroNodes4, vakuuEncounter.GetCameraScaling(), vakuuEncounter.FullyCenterPlayers);

                var enemies4 = new Node2D { Position = Vector2.Zero };
                world4.AddChild(enemies4);
                var handNodes4 = new List<NCreature>();
                for (int i = 0; i < 4; i++)
                {
                    var handMonster = (ThingsVakuuRemnant)ModelDb.Monster<ThingsVakuuRemnant>().ToMutable();
                    handMonster.PartyCountForHpSplit = 4;
                    var hn = CreateMonsterNode(handMonster, "res://scenes/creature_visuals/vakuu_remnant.tscn");
                    hn.Position = handMarkers[i];
                    enemies4.AddChild(hn);
                    handNodes4.Add(hn);
                }

                for (int i = 0; i < 4; i++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                bg4.SetProcess(false);
                bg4.SetRotationSeed(10.0f);
                bg4.SetInfiniteAscent(true, 0.036f);
                bg4.SetDeterministicState(2.2f, 0.12f);
                bg4.RefreshBindingsAndApply();
                Assert(bg4.LitActorCount == 8, $"Vakuu Library 4P bound {bg4.LitActorCount} actors, expected 8");

                // Save 4P capture with live HP bars visible for exact safe-zone audit, then clean 4P capture
                await CaptureAsync(view, Path.Combine(output, "vakuu_library_4p_ui.png"));
                foreach (var hn in heroNodes4) HideUiBars(hn);
                foreach (var en in handNodes4) HideUiBars(en);
                await CaptureAsync(view, Path.Combine(output, "vakuu_library_4p.png"));

                world4.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // 6B. 1P Live Rotating Library Battle Sequence (160 frames: summon -> idle -> plan_card -> attack -> power_up -> cast -> fumble)
            {
                var world1 = new Control { Size = view.Size };
                view.AddChild(world1);

                var rawBg1 = NCombatBackground.Create(bgAssets);
                Assert(rawBg1 is NJourneyLibraryBackground, "things_vakuu_remnant_elite instantiates NJourneyLibraryBackground (1P)");
                var bg1 = (NJourneyLibraryBackground)rawBg1;
                bg1.Position = new Vector2(960f, 540f);
                bg1.Scale = new Vector2(fitScale, fitScale);
                world1.AddChild(bg1);

                var team1 = new Node2D { Position = new Vector2(960f, 540f) };
                world1.AddChild(team1);
                var hero1 = CreatePlayerNode(heroPlayer.Creature);
                team1.AddChild(hero1);
                NCombatRoom.PositionPlayersAndPets([hero1], vakuuEncounter.GetCameraScaling(), vakuuEncounter.FullyCenterPlayers);

                var enemies1 = new Node2D { Position = Vector2.Zero };
                world1.AddChild(enemies1);
                var hand1 = CreateMonsterNode(ModelDb.Monster<ThingsVakuuRemnant>().ToMutable(), "res://scenes/creature_visuals/vakuu_remnant.tscn");
                hand1.Position = handMarkers[0];
                enemies1.AddChild(hand1);

                for (int i = 0; i < 4; i++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                bg1.SetProcess(false);
                bg1.SetRotationSeed(10.0f);
                bg1.SetInfiniteAscent(true, 0.036f);
                bg1.SetDeterministicState(2.2f, 0.10f);
                bg1.RefreshBindingsAndApply();
                Assert(bg1.LitActorCount == 2, $"Vakuu Library 1P bound {bg1.LitActorCount} actors, expected 2");

                await CaptureAsync(view, Path.Combine(output, "vakuu_library_1p_ui.png"));
                HideUiBars(hero1);
                HideUiBars(hand1);

                Node2D heroSp = GetSpine(hero1);
                Node2D handSp = GetSpine(hand1);
                heroSp.Call("set_update_mode", manualMode);
                handSp.Call("set_update_mode", manualMode);
                SetAnim(heroSp, "idle_loop", true);
                SetAnim(handSp, "summon", false);

                const int totalFrames = 160;
                for (int f = 0; f < totalFrames; f++)
                {
                    if (f == 16) { SetAnim(handSp, "idle_loop", true); }
                    if (f == 42) { SetAnim(handSp, "plan_card", false); }
                    if (f == 58) { SetAnim(handSp, "idle_loop", true); }
                    if (f == 64) { SetAnim(handSp, "attack", false); }
                    if (f == 75) { TryFlinch(heroSp); }
                    if (f == 92) { SetAnim(handSp, "power_up", false); }
                    if (f == 118) { SetAnim(handSp, "cast", false); }
                    if (f == 130) { TryFlinch(heroSp); }
                    if (f == 145) { SetAnim(handSp, "fumble", false); }

                    heroSp.Call("update_skeleton", dt);
                    handSp.Call("update_skeleton", dt);
                    float elapsed = f * dt;
                    bg1.SetDeterministicState(elapsed, (elapsed * 0.042f) % 1.0f);
                    await CaptureAsync(view, Path.Combine(seqDir, $"f_{f:D3}.png"));
                }

                world1.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
    }

    private async Task ExportVanillaCreatureRefsAsync(string output)
    {
        string refOut = Path.Combine(output, "creature_refs");
        Directory.CreateDirectory(refOut);

        var refView = new SubViewport
        {
            Size = new Vector2I(1536, 1536),
            Disable3D = true,
            TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(refView);

        long manualMode = ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual");
        var targets = new (string Id, string ScenePath, float Scale, float OffsetY)[]
        {
            ("vanilla_ironclad", "res://scenes/creature_visuals/ironclad.tscn", 3.4f, 1260f),
            ("vanilla_silent", "res://scenes/creature_visuals/silent.tscn", 3.6f, 1260f),
            ("vanilla_defect", "res://scenes/creature_visuals/defect.tscn", 3.5f, 1260f),
            ("vanilla_necrobinder", "res://scenes/creature_visuals/necrobinder.tscn", 3.5f, 1260f),
            ("vanilla_osty", "res://scenes/creature_visuals/osty.tscn", 3.4f, 1220f),
            ("vanilla_regent", "res://scenes/creature_visuals/regent.tscn", 3.3f, 1260f),
            ("vanilla_flyconid", "res://scenes/creature_visuals/flyconid.tscn", 3.2f, 1260f),
            ("mod_sanguine_leech", "res://scenes/creature_visuals/sanguine_leech.tscn", 3.4f, 1220f),
        };

        static void HideParticlesRecursive(Node node)
        {
            if (node is GpuParticles2D gp)
            {
                gp.Emitting = false;
                gp.Visible = false;
            }
            else if (node is CpuParticles2D cp)
            {
                cp.Emitting = false;
                cp.Visible = false;
            }
            else if (node is CanvasItem ci && (node.Name.ToString().Contains("Vfx", StringComparison.OrdinalIgnoreCase) || node.Name.ToString().Contains("EyeFire", StringComparison.OrdinalIgnoreCase)))
            {
                ci.Visible = false;
            }
            for (int i = 0; i < node.GetChildCount(); i++)
                HideParticlesRecursive(node.GetChild(i));
        }

        foreach (var (id, scenePath, scale, offsetY) in targets)
        {
            var packed = GD.Load<PackedScene>(scenePath);
            Assert(packed != null, $"Load creature ref scene: {scenePath}");
            var inst = packed!.Instantiate<Node2D>();
            inst.Position = new Vector2(768f, offsetY);
            inst.Scale = new Vector2(scale, scale);
            refView.AddChild(inst);

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            HideParticlesRecursive(inst);

            if (inst.GetNodeOrNull<Node2D>("Visuals") is { } spine)
            {
                spine.Call("set_update_mode", manualMode);
                var animState = new MegaSprite(spine).GetAnimationState();
                animState.SetAnimation("idle_loop", true, 0);
                spine.Call("update_skeleton", 0.25f);
            }

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using Image img = refView.GetTexture().GetImage();
            string outPath = Path.Combine(refOut, $"{id}_raw_rgba.png");
            Assert(img.SavePng(outPath) == Error.Ok, $"Save creature ref PNG: {outPath}");
            GD.Print($"Exported ref: {id} -> {outPath}");

            inst.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        refView.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task RenderJourneyTrainShowcaseAsync(
        SubViewport view,
        IReadOnlyList<Player> partyPlayers,
        EncounterModel encounter,
        float fitScale,
        string output)
    {
        NCreature CreatePlayerNode(Creature creature)
        {
            var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, creature);
            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, creature.Player!.Character.CreateVisuals());
            return node;
        }

        bool skipAnim = string.Equals(System.Environment.GetEnvironmentVariable("THINGS_JOURNEY_TRAIN_SKIP_ANIM"), "1", StringComparison.Ordinal);

        // 1) Native BackgroundAssets discovery for ALL SEVEN Vintage Train scenic presets (Bay + Snow Forest + Parallel Forest Train)!
        var intactAssets = new BackgroundAssets("journey_train_intact", new Rng(701UL));
        Assert(intactAssets.BgLayers.Count == 1 && intactAssets.FgLayer != null, "journey_train_intact native BackgroundAssets discovery");
        var ruinedAssets = new BackgroundAssets("journey_train_ruined", new Rng(702UL));
        Assert(ruinedAssets.BgLayers.Count == 1 && ruinedAssets.FgLayer != null, "journey_train_ruined native BackgroundAssets discovery");
        var snowIntactAssets = new BackgroundAssets("journey_train_snow_forest_intact", new Rng(703UL));
        Assert(snowIntactAssets.BgLayers.Count == 1 && snowIntactAssets.FgLayer != null, "journey_train_snow_forest_intact native BackgroundAssets discovery");
        var snowRuinedAssets = new BackgroundAssets("journey_train_snow_forest_ruined", new Rng(704UL));
        Assert(snowRuinedAssets.BgLayers.Count == 1 && snowRuinedAssets.FgLayer != null, "journey_train_snow_forest_ruined native BackgroundAssets discovery");
        var parallelOpenDeckAssets = new BackgroundAssets("journey_train_parallel_forest_open_deck", new Rng(705UL));
        Assert(parallelOpenDeckAssets.BgLayers.Count == 1 && parallelOpenDeckAssets.FgLayer != null, "journey_train_parallel_forest_open_deck native BackgroundAssets discovery");
        var parallelIntactAssets = new BackgroundAssets("journey_train_parallel_forest_intact", new Rng(706UL));
        Assert(parallelIntactAssets.BgLayers.Count == 1 && parallelIntactAssets.FgLayer != null, "journey_train_parallel_forest_intact native BackgroundAssets discovery");
        var parallelRuinedAssets = new BackgroundAssets("journey_train_parallel_forest_ruined", new Rng(707UL));
        Assert(parallelRuinedAssets.BgLayers.Count == 1 && parallelRuinedAssets.FgLayer != null, "journey_train_parallel_forest_ruined native BackgroundAssets discovery");

        // Verify Act 3 Journey passenger-car train encounters natively discover ALL THREE scenic variants (_bg_00_a Bay, _bg_00_b Snow Forest, _bg_00_c Parallel Forest Train)!
        // Note: things_brake_fiend_encounter is locked to its dedicated Snowfield Steam Locomotive Cab (InitialPreset=LocomotiveCab, InitialTheme=SnowyConiferForest).
        foreach (string encBgId in new[] { "things_ticket_inspector_encounter", "things_dining_car_waiter_encounter", "things_teapot_crab_seagull_encounter" })
        {
            bool sawA = false;
            bool sawB = false;
            bool sawC = false;
            BackgroundAssets? snowVariantAssets = null;
            BackgroundAssets? parallelVariantAssets = null;
            for (ulong seed = 1UL; seed <= 80UL && (!sawA || !sawB || !sawC); seed++)
            {
                var encAssets = new BackgroundAssets(encBgId, new Rng(seed));
                string layer0 = encAssets.BgLayers.Count > 0 ? encAssets.BgLayers[0] : "";
                if (layer0.EndsWith("_bg_00_a.tscn", StringComparison.OrdinalIgnoreCase))
                    sawA = true;
                else if (layer0.EndsWith("_bg_00_b.tscn", StringComparison.OrdinalIgnoreCase))
                {
                    sawB = true;
                    snowVariantAssets = encAssets;
                }
                else if (layer0.EndsWith("_bg_00_c.tscn", StringComparison.OrdinalIgnoreCase))
                {
                    sawC = true;
                    parallelVariantAssets = encAssets;
                }
            }
            Assert(sawA && sawB && sawC, $"{encBgId} discovers all 3 stops: Bay (_bg_00_a), Snow Forest (_bg_00_b), Parallel Forest Train (_bg_00_c)");
            if (snowVariantAssets != null)
            {
                var probeBg = NCombatBackground.Create(snowVariantAssets);
                view.AddChild(probeBg);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                var trainProbe = probeBg as NJourneyTrainBackground;
                Assert(trainProbe != null, $"{encBgId} _bg_00_b instantiates NJourneyTrainBackground");
                trainProbe?.RefreshBindingsAndApply();
                Assert(trainProbe?.CurrentTheme == NJourneyTrainBackground.TrainBackdropTheme.SnowyConiferForest,
                    $"{encBgId} _bg_00_b auto-detects SnowyConiferForest theme (actual={trainProbe?.CurrentTheme})");
                probeBg.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            if (parallelVariantAssets != null)
            {
                var probeBg = NCombatBackground.Create(parallelVariantAssets);
                view.AddChild(probeBg);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                var trainProbe = probeBg as NJourneyTrainBackground;
                Assert(trainProbe != null, $"{encBgId} _bg_00_c instantiates NJourneyTrainBackground");
                trainProbe?.RefreshBindingsAndApply();
                Assert(trainProbe?.CurrentTheme == NJourneyTrainBackground.TrainBackdropTheme.ParallelForestTrain,
                    $"{encBgId} _bg_00_c auto-detects ParallelForestTrain theme (actual={trainProbe?.CurrentTheme})");
                Assert(trainProbe?.CurrentPreset == NJourneyTrainBackground.TrainDamagePreset.OpenDeck,
                    $"{encBgId} _bg_00_c auto-detects OpenDeck preset (actual={trainProbe?.CurrentPreset})");
                probeBg.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }

        string? onlyParallel = System.Environment.GetEnvironmentVariable("THINGS_JOURNEY_TRAIN_ONLY_PARALLEL");
        bool parallelOnlyMode = string.Equals(onlyParallel, "1", StringComparison.Ordinal);
        string? onlySnow = System.Environment.GetEnvironmentVariable("THINGS_JOURNEY_TRAIN_ONLY_SNOW");
        bool snowOnlyMode = string.Equals(onlySnow, "1", StringComparison.Ordinal);
        string? onlyCoastal = System.Environment.GetEnvironmentVariable("THINGS_JOURNEY_TRAIN_ONLY_COASTAL");
        bool coastalOnlyMode = string.Equals(onlyCoastal, "1", StringComparison.Ordinal);

        var presets = parallelOnlyMode
            ? new (
                string BgId,
                string Prefix,
                NJourneyTrainBackground.TrainDamagePreset ExpectedPreset,
                NJourneyTrainBackground.TrainBackdropTheme ExpectedTheme,
                float HeroTravelOffset,
                int AnimFrames,
                float AnimTravelSpan,
                BackgroundAssets Assets)[]
            {
                ("journey_train_parallel_forest_open_deck", "train_parallel_open_deck", NJourneyTrainBackground.TrainDamagePreset.OpenDeck, NJourneyTrainBackground.TrainBackdropTheme.ParallelForestTrain, 0.92f, 96, NJourneyTrainBackground.PoleLoopTravelPeriod * 2.5f, parallelOpenDeckAssets),
            }
            : coastalOnlyMode
                ? new (
                    string BgId,
                    string Prefix,
                    NJourneyTrainBackground.TrainDamagePreset ExpectedPreset,
                    NJourneyTrainBackground.TrainBackdropTheme ExpectedTheme,
                    float HeroTravelOffset,
                    int AnimFrames,
                    float AnimTravelSpan,
                    BackgroundAssets Assets)[]
                {
                    ("journey_train_intact", "train_intact", NJourneyTrainBackground.TrainDamagePreset.Intact, NJourneyTrainBackground.TrainBackdropTheme.SparklingBlueSea, 4.93f, 96, NJourneyTrainBackground.PoleLoopTravelPeriod * 2.0f, intactAssets),
                    ("journey_train_ruined", "train_ruined", NJourneyTrainBackground.TrainDamagePreset.Ruined, NJourneyTrainBackground.TrainBackdropTheme.SparklingBlueSea, 4.93f, 96, NJourneyTrainBackground.PoleLoopTravelPeriod * 2.0f, ruinedAssets),
                }
                : snowOnlyMode
                ? new (
                    string BgId,
                    string Prefix,
                    NJourneyTrainBackground.TrainDamagePreset ExpectedPreset,
                    NJourneyTrainBackground.TrainBackdropTheme ExpectedTheme,
                    float HeroTravelOffset,
                    int AnimFrames,
                    float AnimTravelSpan,
                    BackgroundAssets Assets)[]
                {
                    ("journey_train_snow_forest_intact", "train_snow_intact", NJourneyTrainBackground.TrainDamagePreset.Intact, NJourneyTrainBackground.TrainBackdropTheme.SnowyConiferForest, 0.25f, 96, NJourneyTrainBackground.PoleLoopTravelPeriod * 5.0f, snowIntactAssets),
                    ("journey_train_snow_forest_ruined", "train_snow_ruined", NJourneyTrainBackground.TrainDamagePreset.Ruined, NJourneyTrainBackground.TrainBackdropTheme.SnowyConiferForest, 0.25f, 96, NJourneyTrainBackground.PoleLoopTravelPeriod * 5.0f, snowRuinedAssets),
                }
                : new (
                    string BgId,
                    string Prefix,
                    NJourneyTrainBackground.TrainDamagePreset ExpectedPreset,
                    NJourneyTrainBackground.TrainBackdropTheme ExpectedTheme,
                    float HeroTravelOffset,
                    int AnimFrames,
                    float AnimTravelSpan,
                    BackgroundAssets Assets)[]
                {
                    ("journey_train_intact", "train_intact", NJourneyTrainBackground.TrainDamagePreset.Intact, NJourneyTrainBackground.TrainBackdropTheme.SparklingBlueSea, 0.24f, 52, NJourneyTrainBackground.PoleLoopTravelPeriod, intactAssets),
                    ("journey_train_ruined", "train_ruined", NJourneyTrainBackground.TrainDamagePreset.Ruined, NJourneyTrainBackground.TrainBackdropTheme.SparklingBlueSea, 0.24f, 52, NJourneyTrainBackground.PoleLoopTravelPeriod, ruinedAssets),
                    ("journey_train_snow_forest_intact", "train_snow_intact", NJourneyTrainBackground.TrainDamagePreset.Intact, NJourneyTrainBackground.TrainBackdropTheme.SnowyConiferForest, 0.25f, 96, NJourneyTrainBackground.PoleLoopTravelPeriod * 5.0f, snowIntactAssets),
                    ("journey_train_snow_forest_ruined", "train_snow_ruined", NJourneyTrainBackground.TrainDamagePreset.Ruined, NJourneyTrainBackground.TrainBackdropTheme.SnowyConiferForest, 0.25f, 96, NJourneyTrainBackground.PoleLoopTravelPeriod * 5.0f, snowRuinedAssets),
                    ("journey_train_parallel_forest_open_deck", "train_parallel_open_deck", NJourneyTrainBackground.TrainDamagePreset.OpenDeck, NJourneyTrainBackground.TrainBackdropTheme.ParallelForestTrain, 0.92f, 96, NJourneyTrainBackground.PoleLoopTravelPeriod * 2.5f, parallelOpenDeckAssets),
                };

        var benchResults = new Dictionary<string, double>();

        foreach (var (bgId, prefix, expectedPreset, expectedTheme, heroTravelOffset, animFrames, animTravelSpan, assets) in presets)
        {
            var world = new Control { Size = view.Size };
            view.AddChild(world);

            var rawBg = NCombatBackground.Create(assets);
            Assert(rawBg is NJourneyTrainBackground, $"{bgId} root is NJourneyTrainBackground");
            var train = (NJourneyTrainBackground)rawBg;
            train.Position = new Vector2(960f, 540f);
            train.Scale = new Vector2(fitScale, fitScale);
            world.AddChild(train);

            var team = new Node2D { Position = new Vector2(960f, 540f) };
            world.AddChild(team);
            var heroNodes = new List<NCreature>();
            foreach (var p in partyPlayers)
            {
                var hero = CreatePlayerNode(p.Creature);
                team.AddChild(hero);
                heroNodes.Add(hero);
            }
            NCombatRoom.PositionPlayersAndPets(heroNodes, encounter.GetCameraScaling(), encounter.FullyCenterPlayers);

            await ToSignal(GetTree().CreateTimer(0.18), SceneTreeTimer.SignalName.Timeout);
            train.RefreshBindingsAndApply();

            Assert(train.CurrentPreset == expectedPreset, $"{bgId} InitialPreset={train.CurrentPreset} expected {expectedPreset}");
            Assert(train.CurrentTheme == expectedTheme, $"{bgId} InitialTheme={train.CurrentTheme} expected {expectedTheme}");
            Assert(train.LitActorCount == 4, $"{bgId} binds all 4 players (actual={train.LitActorCount})");

            // Capture crisp 1920x1080 hero stills (with 4P Ironclads + clean architectural view)
            train.SetDeterministicState(1.8f, heroTravelOffset);
            for (int step = 0; step < 3; step++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            team.Visible = true;
            await CaptureAsync(view, Path.Combine(output, $"{prefix}_4p.png"));
            team.Visible = false;
            await CaptureAsync(view, Path.Combine(output, $"{prefix}_clean.png"));

            // For Coastal Sea Train, capture 4 distinct stops proving STRICTLY <=1 wonder per frame + calm quiet open-ocean interval
            // (Hero=Solo Inverted Obelisk, Stop A=Solo Veiled Colossus, Stop B=Solo Twin Rift Gates, Stop C=Solo Sundered Spire, Stop D=Pure Quiet Open Sea)!
            if (expectedTheme == NJourneyTrainBackground.TrainBackdropTheme.SparklingBlueSea)
            {
                var coastalStops = new (string Suffix, float TimeSec, float Travel)[]
                {
                    ("colossus",  2.4f, 22.51f),
                    ("portals",   3.6f, 54.87f),
                    ("spire",     4.8f, 70.51f),
                    ("quiet_sea", 6.0f, 34.00f),
                };
                foreach (var (suffix, ts, tr) in coastalStops)
                {
                    train.SetDeterministicState(ts, tr);
                    for (int step = 0; step < 3; step++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    team.Visible = true;
                    await CaptureAsync(view, Path.Combine(output, $"{prefix}_{suffix}_4p.png"));
                    team.Visible = false;
                    await CaptureAsync(view, Path.Combine(output, $"{prefix}_{suffix}_clean.png"));
                }
            }

            // For Snow Forest, capture 3 additional distinct regional stops proving rich non-repeating diversity across
            // Fallen Titan Gauntlet, Glacial Ice Waterfall Arch + Creek Bridge, Giant Clockwork Wheel, and Shattered Viaduct + Observatory!
            if (expectedTheme == NJourneyTrainBackground.TrainBackdropTheme.SnowyConiferForest)
            {
                var snowStops = new (string Suffix, float TimeSec, float Travel)[]
                {
                    ("ice", 2.6f, 0.99f),
                    ("mech", 3.4f, 1.59f),
                    ("viaduct", 4.3f, 2.23f),
                };
                foreach (var (suffix, ts, tr) in snowStops)
                {
                    train.SetDeterministicState(ts, tr);
                    for (int step = 0; step < 3; step++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    team.Visible = true;
                    await CaptureAsync(view, Path.Combine(output, $"{prefix}_{suffix}_4p.png"));
                    team.Visible = false;
                    await CaptureAsync(view, Path.Combine(output, $"{prefix}_{suffix}_clean.png"));
                }
            }

            // For Parallel Forest Train, capture ALL 3 states (Matching / Accelerating / Decelerating) across multiple cars!
            if (expectedTheme == NJourneyTrainBackground.TrainBackdropTheme.ParallelForestTrain)
            {
                // Hero 1: Matching alongside GrandPassenger (car 1.0, twin of player's carriage!)
                train.SetDeterministicState(1.8f, heroTravelOffset);
                train.SetDeterministicParallelState(NJourneyTrainBackground.ParallelTrainMotionState.Matching, 1.0f, 0.0f);
                for (int step = 0; step < 3; step++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                team.Visible = true;
                await CaptureAsync(view, Path.Combine(output, $"{prefix}_match_passenger_4p.png"));
                team.Visible = false;
                await CaptureAsync(view, Path.Combine(output, $"{prefix}_match_passenger_clean.png"));

                // Hero 2: Matching alongside RelicFlatbed + DiningSalon (car 2.45 — hollow bronze astrolabe + vaulted dome!)
                train.SetDeterministicState(2.9f, heroTravelOffset + 0.56f);
                train.SetDeterministicParallelState(NJourneyTrainBackground.ParallelTrainMotionState.Matching, 2.45f, 0.0f);
                for (int step = 0; step < 3; step++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                team.Visible = true;
                await CaptureAsync(view, Path.Combine(output, $"{prefix}_match_flatbed_dining_4p.png"));

                // Hero 3: ACCELERATING past Locomotive (car 4.65 — roaring steam plume, furnace embers & bright headlamp!)
                train.SetDeterministicState(4.2f, heroTravelOffset + 1.12f);
                train.SetDeterministicParallelState(NJourneyTrainBackground.ParallelTrainMotionState.Accelerating, 4.65f, 1.0f);
                for (int step = 0; step < 8; step++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                team.Visible = true;
                await CaptureAsync(view, Path.Combine(output, $"{prefix}_accel_loco_4p.png"));

                // Hero 4: DECELERATING alongside Guard Caboose & Container A (car 0.55 — fiery undercarriage bogie brake sparks & brake mist!)
                train.SetDeterministicState(5.4f, heroTravelOffset + 1.64f);
                train.SetDeterministicParallelState(NJourneyTrainBackground.ParallelTrainMotionState.Decelerating, 0.55f, 1.0f);
                for (int step = 0; step < 8; step++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                team.Visible = true;
                await CaptureAsync(view, Path.Combine(output, $"{prefix}_brake_caboose_4p.png"));

                // Hero 5: ENEMY BAY + ROOFTOP STAGING PROOF!
                // Places live STS2 actor visual silhouettes directly INSIDE Container 3's open side bay AND ON TOP OF
                // Container 3's dead-flat rooftop via GetParallelCarBaySlotGlobalPos / GetParallelCarRoofSlotGlobalPos!
                train.SetDeterministicState(2.5f, heroTravelOffset + 0.42f);
                train.SetDeterministicParallelState(NJourneyTrainBackground.ParallelTrainMotionState.Matching, 2.75f, 0.0f);
                for (int step = 0; step < 3; step++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                Vector2 bayLeft = train.GetParallelCarBaySlotGlobalPos(3, 0.30f);
                Vector2 bayRight = train.GetParallelCarBaySlotGlobalPos(3, 0.72f);
                Vector2 roofMid = train.GetParallelCarRoofSlotGlobalPos(3, 0.50f);
                Vector2 wingBay = train.GetParallelCarBaySlotGlobalPos(2, 0.55f);
                Assert(bayLeft.Y > roofMid.Y + 180f, $"{bgId} bay floor sits cleanly below flat roof deck (bayY={bayLeft.Y:F1}, roofY={roofMid.Y:F1})");
                Assert(roofMid.Y > 175f && roofMid.Y < 320f, $"{bgId} flat roof leaves generous ~20%+ top headroom (roofY={roofMid.Y:F1})");

                var demoEnemies = new Node2D { Name = "ParallelContainerStagingDemo" };
                world.AddChild(demoEnemies);
                foreach (var (pos, scaleFactor) in new[] { (bayLeft, 0.82f), (bayRight, 0.82f), (roofMid, 0.72f), (wingBay, 0.82f) })
                {
                    var sampleVis = partyPlayers[0].Character.CreateVisuals();
                    sampleVis.Position = pos;
                    sampleVis.Scale = new Vector2(-scaleFactor, scaleFactor);
                    demoEnemies.AddChild(sampleVis);
                }
                for (int step = 0; step < 3; step++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                team.Visible = true;
                await CaptureAsync(view, Path.Combine(output, $"{prefix}_enemy_staging_4p.png"));
                demoEnemies.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                // Verify live API state transitions & multi-car target alignment!
                train.SetDeterministicParallelState(null, null, null);
                train.SetParallelAutoChoreography(false);
                train.SetParallelTargetCar(NJourneyTrainBackground.ParallelTrainCarKind.Locomotive, snapImmediate: true);
                Assert(train.CurrentAlignedCarKind == NJourneyTrainBackground.ParallelTrainCarKind.Locomotive, $"{bgId} snaps to Locomotive");
                Assert(train.CurrentParallelState == NJourneyTrainBackground.ParallelTrainMotionState.Matching, $"{bgId} settles into Matching after snap");
                train.SetParallelTargetCar(NJourneyTrainBackground.ParallelTrainCarKind.ObservationCaboose, snapImmediate: false);
                Assert(train.CurrentParallelState == NJourneyTrainBackground.ParallelTrainMotionState.Accelerating, $"{bgId} accelerates when targeting rear car");
                train.SetParallelTargetCar(NJourneyTrainBackground.ParallelTrainCarKind.RelicFlatbed, snapImmediate: true);
                train.SetParallelTargetCar(NJourneyTrainBackground.ParallelTrainCarKind.DiningSalon, snapImmediate: false);
                Assert(train.CurrentParallelState == NJourneyTrainBackground.ParallelTrainMotionState.Decelerating, $"{bgId} decelerates when targeting forward car");
                train.SetParallelTrainState(NJourneyTrainBackground.ParallelTrainMotionState.Accelerating, immediate: true);
                Assert(train.CurrentParallelState == NJourneyTrainBackground.ParallelTrainMotionState.Accelerating, $"{bgId} explicit Accelerating state");
                train.SetParallelTrainState(NJourneyTrainBackground.ParallelTrainMotionState.Decelerating, immediate: true);
                Assert(train.CurrentParallelState == NJourneyTrainBackground.ParallelTrainMotionState.Decelerating, $"{bgId} explicit Decelerating state");
                train.SetParallelTrainState(NJourneyTrainBackground.ParallelTrainMotionState.Matching, immediate: true);
                Assert(train.CurrentParallelState == NJourneyTrainBackground.ParallelTrainMotionState.Matching, $"{bgId} explicit Matching state");
                train.SetParallelAutoChoreography(true);
            }

            // Capture smooth 20fps seamless scrolling sequence!
            if (!skipAnim)
            {
                string animDir = Path.Combine(output, $"anim_{prefix}");
                if (Directory.Exists(animDir))
                    Directory.Delete(animDir, true);
                Directory.CreateDirectory(animDir);

                team.Visible = true;
                float cycleDurationSec = animTravelSpan / NJourneyTrainBackground.BaseTravelUnitsPerSecond;
                for (int f = 0; f < animFrames; f++)
                {
                    float frac = f / (float)animFrames;
                    float simTime = frac * cycleDurationSec;
                    float simTravel = heroTravelOffset - animTravelSpan * 0.35f + frac * animTravelSpan;
                    train.SetDeterministicState(simTime, simTravel);

                    if (expectedTheme == NJourneyTrainBackground.TrainBackdropTheme.ParallelForestTrain)
                    {
                        // 96-frame 3-state multi-car showcase:
                        //   0..15  Matching on GrandPassenger (1.0)
                        //  16..43  Decelerating (braking sparks!) from Passenger (1.0) -> RelicFlatbed (2) -> Dining (3) -> Locomotive (4.65)
                        //  44..55  Matching on Locomotive + Dining (4.65)
                        //  56..83  Accelerating (roaring steam & furnace cinders!) from Locomotive (4.65) -> Caboose (0.35)
                        //  84..95  Decelerating smoothly back from Caboose (0.35) -> GrandPassenger (1.0)
                        NJourneyTrainBackground.ParallelTrainMotionState pState;
                        float pCar;
                        float pFx;
                        if (f < 16)
                        {
                            pState = NJourneyTrainBackground.ParallelTrainMotionState.Matching;
                            pCar = 1.0f;
                            pFx = 0.0f;
                        }
                        else if (f < 44)
                        {
                            float u = (f - 16) / 28.0f;
                            float s = u * u * (3.0f - 2.0f * u);
                            pState = NJourneyTrainBackground.ParallelTrainMotionState.Decelerating;
                            pCar = Mathf.Lerp(1.0f, 4.65f, s);
                            pFx = Mathf.Sin(u * MathF.PI);
                        }
                        else if (f < 56)
                        {
                            pState = NJourneyTrainBackground.ParallelTrainMotionState.Matching;
                            pCar = 4.65f;
                            pFx = 0.0f;
                        }
                        else if (f < 84)
                        {
                            float u = (f - 56) / 28.0f;
                            float s = u * u * (3.0f - 2.0f * u);
                            pState = NJourneyTrainBackground.ParallelTrainMotionState.Accelerating;
                            pCar = Mathf.Lerp(4.65f, 0.35f, s);
                            pFx = Mathf.Sin(u * MathF.PI);
                        }
                        else
                        {
                            float u = (f - 84) / 12.0f;
                            float s = u * u * (3.0f - 2.0f * u);
                            pState = NJourneyTrainBackground.ParallelTrainMotionState.Decelerating;
                            pCar = Mathf.Lerp(0.35f, 1.0f, s);
                            pFx = Mathf.Sin(u * MathF.PI) * 0.75f;
                        }
                        train.SetDeterministicParallelState(pState, pCar, pFx);
                    }

                    for (int step = 0; step < 2; step++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await CaptureAsync(view, Path.Combine(animDir, $"f_{f:D2}.png"));
                }

                if (expectedTheme == NJourneyTrainBackground.TrainBackdropTheme.ParallelForestTrain)
                    train.SetDeterministicParallelState(null, null, null);
            }

            // Verify runtime preset switching (Intact <-> Ruined) & theme switching (Bay <-> Snow Forest <-> Parallel Forest)!
            if (bgId == "journey_train_intact")
            {
                train.SetPreset(NJourneyTrainBackground.TrainDamagePreset.Ruined);
                Assert(train.CurrentPreset == NJourneyTrainBackground.TrainDamagePreset.Ruined, "Runtime swap Intact -> Ruined");
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                train.SetPreset(NJourneyTrainBackground.TrainDamagePreset.Intact);
                Assert(train.CurrentPreset == NJourneyTrainBackground.TrainDamagePreset.Intact, "Runtime swap Ruined -> Intact");

                train.SetTheme(NJourneyTrainBackground.TrainBackdropTheme.SnowyConiferForest);
                Assert(train.CurrentTheme == NJourneyTrainBackground.TrainBackdropTheme.SnowyConiferForest, "Runtime swap Sea -> SnowyConiferForest");
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                train.SetTheme(NJourneyTrainBackground.TrainBackdropTheme.ParallelForestTrain);
                Assert(train.CurrentTheme == NJourneyTrainBackground.TrainBackdropTheme.ParallelForestTrain, "Runtime swap SnowyConiferForest -> ParallelForestTrain");
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                train.SetTheme(NJourneyTrainBackground.TrainBackdropTheme.SparklingBlueSea);
                Assert(train.CurrentTheme == NJourneyTrainBackground.TrainBackdropTheme.SparklingBlueSea, "Runtime swap ParallelForestTrain -> Sea");
            }

            // Live continuous scroll verification + 30-frame 1080p performance benchmark
            train.SetDeterministicState(null, null);
            train.SetScrollSpeed(1.0f);
            float travelStart = train.CurrentTravelOffset;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            const int benchFrames = 30;
            for (int b = 0; b < benchFrames; b++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            }
            sw.Stop();
            float travelEnd = train.CurrentTravelOffset;
            Assert(travelEnd > travelStart + 0.01f, $"{bgId} live scrolling advances travel_offset ({travelStart:F3} -> {travelEnd:F3})");

            double msPerFrame = sw.Elapsed.TotalMilliseconds / benchFrames;
            benchResults[bgId] = msPerFrame;
            GD.Print($"Bench {bgId} (1920x1080, 4P live): {msPerFrame:F2} ms/frame, travelDelta={travelEnd - travelStart:F4}");

            world.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        File.WriteAllText(
            Path.Combine(output, "train_report.json"),
            JsonSerializer.Serialize(new
            {
                assertions = _checks,
                presets = new[]
                {
                    "journey_train_intact",
                    "journey_train_ruined",
                    "journey_train_snow_forest_intact",
                    "journey_train_snow_forest_ruined",
                    "journey_train_parallel_forest_open_deck",
                },
                bench_ms = benchResults,
                status = "PASS",
            }));
    }
}
