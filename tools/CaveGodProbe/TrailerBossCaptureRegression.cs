// Unified live 1920x1080 @ 60fps boss attack-peak capture probe for STS2_Things v3.0.0 Trailer Finale.
// Renders BOTH Act 3 "The Journey" Terminal Bosses freshly from Godot 4.5.1 with ZERO HP/intent/orb UI
// and 4 distinct official heroes (Defect, Silent, Regent, Ironclad):
//   - Boss I:  ThingsImaginationBeast (想象之兽) across ALL 8 artistic worlds (Starry Night -> Realism ocean!)
//   - Boss II: ThingsSunAndMoonBossEncounter (杰作 #A0003 月 -> #A0002 日 -> Total Eclipse Convergence -> 未竟之作 #A???? 明 Diamond Ring Strike!)
// Triggered via `-- --trailer-boss-capture [--trailer-out <dir>] [--trailer-only slug1,slug2]`.
using System.Reflection;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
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
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Monsters.ImaginationForms;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private sealed record BeastWorldShotSpec(
        string Slug,
        string FormId,
        ImaginationCorridorStyleSpec Style,
        string AnimClip,
        float ClipTimeAtHit,
        int TotalFrames,
        int HitFrame,
        float BaseTimeSec,
        float SimDt);

    private static void AdvanceBeastPropsDeterministic(Node bossNode, float simTime)
    {
        foreach (Node ch in bossNode.GetChildren())
        {
            MethodInfo? m = ch.GetType().GetMethod("SetDeterministicTime", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (m != null)
            {
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length == 1 && ps[0].ParameterType == typeof(float))
                    m.Invoke(ch, [simTime]);
                else if (ps.Length == 1 && ps[0].ParameterType == typeof(double))
                    m.Invoke(ch, [(double)simTime]);
            }
        }
    }

    private static bool BossSingleplayerFallback(ref bool __result)
    {
        __result = true;
        return false;
    }

    private static float SmoothStep01(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp((x - edge0) / MathF.Max(1e-5f, edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private async Task RenderTrailerBossCapturesAsync()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        var args = OS.GetCmdlineUserArgs();
        int outIdx = Array.IndexOf(args, "--trailer-out");
        string outRoot = outIdx >= 0 && outIdx + 1 < args.Length
            ? Path.GetFullPath(args[outIdx + 1])
            : Path.Combine(root, "build", "trailer_live", "bosses");
        Directory.CreateDirectory(outRoot);

        int onlyIdx = Array.IndexOf(args, "--trailer-only");
        HashSet<string>? onlySet = onlyIdx >= 0 && onlyIdx + 1 < args.Length
            ? new HashSet<string>(args[onlyIdx + 1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.OrdinalIgnoreCase)
            : null;
        bool Want(string slug) => onlySet == null || onlySet.Contains(slug);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        // Desktop GPU defaults to full high-fidelity shaders.

        var spineStatus = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(spineStatus is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine extension missing");
        RegisterAtlasLoaderOnce();
        foreach (string atlasName in new[] { "intent_atlas", "power_atlas", "ui_atlas" })
        {
            if (!AtlasManager.IsAtlasLoaded(atlasName))
                AtlasManager.LoadAtlas(atlasName);
        }

        long manualMode = ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual");
        const float dt60 = 1f / 60f;

        var harmony = new Harmony("Things.TrailerBossCapture");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(typeof(Creature), "GetCreatureNode"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ImaginationBeastCreatureNode)));
        harmony.Patch(AccessTools.Method(typeof(CombatStateTracker), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TrailerSkipUi)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updNav)
            harmony.Patch(updNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TrailerSkipUi)));
        if (AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)) is { } updInt)
            harmony.Patch(updInt, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TrailerSkipUi)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } pFlash)
            harmony.Patch(pFlash, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TrailerSkipUi)));
        if (AccessTools.PropertyGetter(typeof(RunManager), "IsSingleplayerOrFakeMultiplayer") is { } spProp)
            harmony.Patch(spProp, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(BossSingleplayerFallback)));

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var manifest = new List<object>();

        try
        {
            // =========================================================================
            // PART A: BOSS I — THINGS IMAGINATION BEAST (ALL 8 ARTISTIC WORLDS!)
            // =========================================================================
            BeastWorldShotSpec[] beastShots =
            [
                new("ib_01_starry_night", "starry_night", ImaginationCorridorStyleSpec.StarryNight, "starry_deluge", 0.78f, 36, 16, 2.40f, dt60),
                new("ib_02_inkwash",      "inkwash",      ImaginationCorridorStyleSpec.InkWash,     "brush_sweep",   0.56f, 30, 13, 1.80f, dt60),
                new("ib_03_collage",      "collage",      ImaginationCorridorStyleSpec.Collage,     "twin_cleave",   0.48f, 30, 13, 2.10f, dt60),
                new("ib_04_cubism",       "picasso",      ImaginationCorridorStyleSpec.Picasso,     "rewrite_surge", 0.62f, 30, 13, 1.50f, dt60),
                new("ib_05_aero",         "aero",         ImaginationCorridorStyleSpec.Aero,        "impasto_tide",  0.42f, 30, 13, 2.75f, dt60),
                new("ib_06_maximalist",   "maximalist",   ImaginationCorridorStyleSpec.Maximalist,  "tail_slam",     0.48f, 30, 13, 1.95f, dt60),
                new("ib_07_ascii",        "ascii",        ImaginationCorridorStyleSpec.Ascii,       "twin_cleave",   0.48f, 30, 13, 3.10f, dt60),
                // Realism ocean runs a rich 4.20s swell + 7.5s lighthouse cycle; dt=1/40s gives dramatic live wave & beam sweep!
                new("ib_08_realism",      "realism",      ImaginationCorridorStyleSpec.Realism,     "tail_slam",     0.48f, 48, 22, 1.65f, 1f / 42f),
            ];

            if (beastShots.Any(s => Want(s.Slug)))
            {
                List<Player> players =
                [
                    Player.CreateForNewRun<Ironclad>(UnlockState.all, 1UL),
                    Player.CreateForNewRun<Silent>(UnlockState.all, 2UL),
                    Player.CreateForNewRun<Regent>(UnlockState.all, 3UL),
                    Player.CreateForNewRun<Defect>(UnlockState.all, 4UL),
                ];
                var run = ProbeRuntimeApi.CreateForNewRun(
                    players,
                    ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList(),
                    [],
                    GameMode.Standard,
                    0,
                    "trailer-boss-imagination");
                typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
                typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance, new NetSingleplayerGameService());
                typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(0));

                var encModel = ModelDb.Encounter<ThingsImaginationBeastBossEncounter>().ToMutable();
                var combatRoomModel = new CombatRoom(encModel, run);
                run.PushRoom(combatRoomModel);
                foreach (Player p in players)
                {
                    p.ResetCombatState();
                    combatRoomModel.CombatState.AddPlayer(p);
                }

                var viewport = new SubViewport
                {
                    Size = new Vector2I(1920, 1080),
                    Disable3D = true,
                    TransparentBg = false,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(viewport);

                var room = new CaveGodProbeRoom();
                viewport.AddChild(room);
                ActionRoom = null;

                var bg = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn")!
                    .Instantiate<NJourneyCorridorBackground>();
                bg.Position = new Vector2(960f, 540f);
                bg.Scale = Vector2.One * (1080f / NJourneyCorridorBackground.SegmentNominalHeight);
                if (bg.GetNodeOrNull<Control>("Layer_00") is { } l0)
                {
                    var li = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_bg_00_a.tscn")!.Instantiate<Control>();
                    li.Visible = true;
                    l0.AddChild(li);
                }
                if (bg.GetNodeOrNull<Control>("Foreground") is { } fg)
                {
                    var fi = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_fg_a.tscn")!.Instantiate<Control>();
                    fi.Visible = true;
                    fg.AddChild(fi);
                }
                room.AddChild(bg);
                typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

                var creatureNodes = new List<NCreature>();
                typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(room, creatureNodes);

                var allyContainer = new Control { Name = "AllyContainer", Position = new Vector2(960f, 540f), MouseFilter = Control.MouseFilterEnum.Ignore };
                var enemyContainer = new Control { Name = "EnemyContainer", Position = Vector2.Zero, Size = new Vector2(1920f, 1080f), MouseFilter = Control.MouseFilterEnum.Ignore };
                room.AddChild(allyContainer);
                room.AddChild(enemyContainer);

                // Mount 4 diverse heroes back-row-first so painter depth is clean
                var heroOrder = new (Player p, string visPath, Vector2 pos)[]
                {
                    (players[3], "res://scenes/creature_visuals/defect.tscn",   new Vector2(300f, 650f)),
                    (players[2], "res://scenes/creature_visuals/regent.tscn",   new Vector2(540f, 640f)),
                    (players[1], "res://scenes/creature_visuals/silent.tscn",   new Vector2(235f, 770f)),
                    (players[0], "res://scenes/creature_visuals/ironclad.tscn", new Vector2(465f, 770f)),
                };
                var heroNodes = new List<NCreature>();
                NCreature? ironcladNode = null;
                foreach (var (p, visPath, pos) in heroOrder)
                {
                    var hNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn")!.Instantiate<NCreature>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(hNc, p.Creature);
                    var vis = GD.Load<PackedScene>(visPath)!.Instantiate<NCreatureVisuals>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(hNc, vis);
                    hNc.Position = pos - allyContainer.Position;
                    allyContainer.AddChild(hNc);
                    heroNodes.Add(hNc);
                    creatureNodes.Add(hNc);
                    if (p == players[0]) ironcladNode = hNc;
                }

                // Mount ThingsImaginationBeast
                var beast = (ThingsImaginationBeast)ModelDb.Monster<ThingsImaginationBeast>().ToMutable();
                combatRoomModel.CombatState.CreateCreature(beast, CombatSide.Enemy, "imagination_beast");
                var bossNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn")!.Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(bossNode, beast.Creature);
                var bossVis = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn")!.Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(bossNode, bossVis);
                bossNode.Position = new Vector2(1290f, 770f);
                bossNode.Scale = Vector2.One;
                enemyContainer.AddChild(bossNode);
                creatureNodes.Add(bossNode);

                for (int w = 0; w < 6; w++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                ActionRoom = room;
                bg.RefreshBindingsAndApply();

                beast.ConfigureFormsForTest(
                    ImaginationBeastFormCatalog.CreateDefaultForms(),
                    forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
                await beast.BeforeCombatStart();
                var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
                bg.SetProcess(false);

                Node2D bossSpine = FindSpineSprite(bossNode)!;
                bossSpine.Call("set_update_mode", manualMode);
                var heroSpines = new List<(NCreature nc, Node2D sp)>();
                foreach (NCreature h in heroNodes)
                {
                    if (FindSpineSprite(h) is { } hs)
                    {
                        hs.Call("set_update_mode", manualMode);
                        heroSpines.Add((h, hs));
                    }
                }

                ShaderMaterial? whaleMat = bossVis.SpineBody?.GetNormalMaterial() as ShaderMaterial;

                foreach (BeastWorldShotSpec shot in beastShots)
                {
                    if (!Want(shot.Slug)) continue;

                    string shotDir = Path.Combine(outRoot, shot.Slug);
                    if (Directory.Exists(shotDir))
                        Directory.Delete(shotDir, true);
                    Directory.CreateDirectory(shotDir);

                    // Instant clean switch into target artistic world (skin + shader + TheatreStage + BeastProps!)
                    scribbles.TransitionToFormStyle(
                        shot.FormId,
                        shot.Style,
                        triggerRadialWave: true,
                        originCorridorUv: new Vector2(0.65f, 0.44f),
                        waveDurationSeconds: 0f,
                        surge: 0f,
                        instant: true);
                    bg.SetProcess(false);
                    bg.SetDeterministicTime(shot.BaseTimeSec);
                    bg._Process(1.2);

                    for (int w = 0; w < 3; w++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                    // Ensure NO nameplate / HP / intent UI leaks back after form transition
                    foreach (NCreature h in heroNodes) HideAllCreatureUi(h);
                    HideAllCreatureUi(bossNode);
                    if (bossNode.GetNodeOrNull<CanvasItem>(NImaginationNameplateController.NodeName) is { } np)
                        np.Visible = false;

                    // Refresh material handle in case TransitionToFormStyle rebuilt it
                    whaleMat = bossVis.SpineBody?.GetNormalMaterial() as ShaderMaterial;

                    // Reset hero idles
                    for (int hi = 0; hi < heroSpines.Count; hi++)
                    {
                        SetSpineClipSafe(heroSpines[hi].sp, "idle_loop", true, hi * 0.41f + shot.BaseTimeSec * 0.3f);
                        heroSpines[hi].sp.Call("update_skeleton", 0f);
                    }

                    // Align boss attack clip so HitFrame lands EXACTLY on ClipTimeAtHit!
                    float startT = MathF.Max(0f, shot.ClipTimeAtHit - shot.HitFrame * dt60);
                    SetSpineClipSafe(bossSpine, shot.AnimClip, false, startT, "idle_loop");
                    bossSpine.Call("update_skeleton", 0f);

                    for (int f = 0; f < shot.TotalFrames; f++)
                    {
                        float simTime = shot.BaseTimeSec + f * shot.SimDt;
                        float stepSpine = f == 0 ? 0f : dt60;
                        float stepBg = f == 0 ? 0f : shot.SimDt;

                        if (f == shot.HitFrame)
                        {
                            foreach (var (hNc, hSp) in heroSpines)
                            {
                                if (hNc == ironcladNode || shot.Slug == "ib_08_realism")
                                    TriggerHeroFlinch(hSp);
                            }
                        }

                        bossSpine.Call("update_skeleton", stepSpine);
                        foreach (var (_, hSp) in heroSpines)
                            hSp.Call("update_skeleton", stepSpine);

                        bg.SetDeterministicTime(simTime);
                        bg._Process(stepBg);
                        whaleMat?.SetShaderParameter("time_sec", simTime);
                        AdvanceBeastPropsDeterministic(bossNode, simTime);

                        if (f == 0)
                        {
                            foreach (NCreature h in heroNodes) HideAllCreatureUi(h);
                            HideAllCreatureUi(bossNode);
                        }

                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        RenderingServer.ForceDraw(false);
                        using Image img = viewport.GetTexture().GetImage();
                        img.SavePng(Path.Combine(shotDir, $"f_{f:D3}.png"));
                    }

                    manifest.Add(new { slug = shot.Slug, boss = "imagination_beast", form = shot.FormId, clip = shot.AnimClip, frames = shot.TotalFrames, hit_frame = shot.HitFrame });
                    GD.Print($"[BOSS_CAPTURE_OK] imagination_beast  {shot.Slug,-22} frames={shot.TotalFrames} hit={shot.HitFrame}");
                }

                ActionRoom = null;
                viewport.QueueFree();
                for (int w = 0; w < 2; w++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // =========================================================================
            // PART B: BOSS II — SUN & MOON -> SOLUNAR (4 DRAMATIC LIVE SHOTS!)
            // =========================================================================
            string[] smSlugs = ["sm_01_moon_surge", "sm_02_sun_blaze", "sm_03_eclipse_converge", "sm_04_solunar_strike"];
            if (smSlugs.Any(Want))
            {
                List<Player> players =
                [
                    Player.CreateForNewRun<Defect>(UnlockState.all, 1UL),
                    Player.CreateForNewRun<Silent>(UnlockState.all, 2UL),
                    Player.CreateForNewRun<Regent>(UnlockState.all, 3UL),
                    Player.CreateForNewRun<Ironclad>(UnlockState.all, 4UL),
                ];
                var run = ProbeRuntimeApi.CreateForNewRun(
                    players,
                    ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList(),
                    [],
                    GameMode.Standard,
                    0,
                    "trailer-boss-sunmoon");
                typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
                typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance, new NetSingleplayerGameService());
                typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(0));

                var encModel = ModelDb.Encounter<ThingsSunAndMoonBossEncounter>().ToMutable();
                var combatRoomModel = new CombatRoom(encModel, run);
                run.PushRoom(combatRoomModel);
                foreach (Player p in players)
                {
                    p.ResetCombatState();
                    combatRoomModel.CombatState.AddPlayer(p);
                }

                var viewport = new SubViewport
                {
                    Size = new Vector2I(1920, 1080),
                    Disable3D = true,
                    TransparentBg = false,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(viewport);

                var room = new CaveGodProbeRoom();
                viewport.AddChild(room);
                ActionRoom = null;

                var bgAssets = new BackgroundAssets("things_sun_and_moon_boss_encounter", new Rng(902UL));
                var bgNode = NCombatBackground.Create(bgAssets);
                bgNode.Position = new Vector2(960f, 540f);
                room.AddChild(bgNode);
                typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bgNode);

                var creatureNodes = new List<NCreature>();
                typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(room, creatureNodes);

                var allyContainer = new Control { Name = "AllyContainer", Position = new Vector2(960f, 540f), MouseFilter = Control.MouseFilterEnum.Ignore };
                var enemyContainer = new Control { Name = "EnemyContainer", Position = Vector2.Zero, Size = new Vector2(1920f, 1080f), MouseFilter = Control.MouseFilterEnum.Ignore };
                var vfxLayer = new Control { Name = "TrailerVfxLayer", Size = new Vector2(1920f, 1080f), ZIndex = 40, MouseFilter = Control.MouseFilterEnum.Ignore };
                room.AddChild(allyContainer);
                room.AddChild(enemyContainer);
                room.AddChild(vfxLayer);

                var heroSpecs = new (Player p, string visPath, float xOff)[]
                {
                    (players[0], "res://scenes/creature_visuals/defect.tscn",   -342f),
                    (players[1], "res://scenes/creature_visuals/silent.tscn",   -114f),
                    (players[2], "res://scenes/creature_visuals/regent.tscn",    114f),
                    (players[3], "res://scenes/creature_visuals/ironclad.tscn",  342f),
                };
                var heroNodes = new List<NCreature>();
                foreach (var (p, visPath, xOff) in heroSpecs)
                {
                    var hNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn")!.Instantiate<NCreature>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(hNc, p.Creature);
                    var vis = GD.Load<PackedScene>(visPath)!.Instantiate<NCreatureVisuals>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(hNc, vis);
                    hNc.Position = new Vector2(xOff, 200f);
                    allyContainer.AddChild(hNc);
                    heroNodes.Add(hNc);
                    creatureNodes.Add(hNc);
                }

                for (int w = 0; w < 5; w++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                ActionRoom = room;
                var rig = NSunAndMoonBossBackground.Current!;
                rig.SyncChamberTransform();

                var heroSpines = new List<Node2D>();
                foreach (NCreature h in heroNodes)
                {
                    HideAllCreatureUi(h);
                    h.Visuals.Scale = new Vector2(0.67f, 0.67f);
                    if (FindSpineSprite(h) is { } hs)
                    {
                        hs.Call("set_update_mode", manualMode);
                        heroSpines.Add(hs);
                    }
                }

                async Task ClearVfx()
                {
                    foreach (Node ch in vfxLayer.GetChildren())
                        ch.QueueFree();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }

                void ResetHeroIdles(float offset)
                {
                    for (int i = 0; i < heroSpines.Count; i++)
                    {
                        SetSpineClipSafe(heroSpines[i], "idle_loop", true, offset + i * 0.43f);
                        heroSpines[i].Call("update_skeleton", 0f);
                    }
                }

                const float smDt = 1f / 36f; // Slightly richer ocean / telegraph-pole sweep per captured frame!

                // --- SHOT 9: PHASE I — MOON TIDAL SURGE + LUNAR SILVER/FROST BEAMS (36f, hit=16) ---
                if (Want("sm_01_moon_surge"))
                {
                    await ClearVfx();
                    string dir = Path.Combine(outRoot, "sm_01_moon_surge");
                    if (Directory.Exists(dir)) Directory.Delete(dir, true);
                    Directory.CreateDirectory(dir);
                    ResetHeroIdles(0.2f);

                    NSunAndMoonCelestialVfx?[] beams = new NSunAndMoonCelestialVfx?[4];
                    const int total = 36;
                    const int hit = 16;
                    for (int f = 0; f < total; f++)
                    {
                        float t = 4.0f + f * smDt;
                        float u = f / (float)(total - 1);
                        float surgeEnv = SmoothStep01(0.05f, 0.46f, u);
                        float hitEnv = MathF.Exp(-MathF.Pow((f - hit) / 5.5f, 2f));

                        rig.SetDeterministicVisualState(
                            timeSec: t,
                            travelOffset: t * NSunAndMoonBossBackground.BaseTravelUnitsPerSecond * 1.15f,
                            moonRise: 1.0f,
                            bloodMoon: 0f,
                            luminance: 1.16f + 0.95f * hitEnv,
                            frostChill: 0.48f * surgeEnv,
                            tideLevel: 0.45f + 0.45f * surgeEnv,
                            tideFloodLevel: 0.22f + 0.78f * surgeEnv,
                            tideRecede: 0f,
                            tideHitPulse: 0.85f * hitEnv,
                            tideFlowTime: f * smDt * 1.45f,
                            deckWetness: 0.45f + 0.45f * surgeEnv,
                            moonSpin: (0.18f + t * 0.025f) % 1.0f,
                            strikePulse: 0.78f * hitEnv,
                            dawnProgress: 0f,
                            sunDaylightMix: 0f,
                            sunRise: 0f,
                            eclipseMix: 0f,
                            eclipseWarning: 0f,
                            eclipseConvergence: 0f,
                            diamondRingPulse: 0f,
                            cinematicFlash: 0.22f * hitEnv,
                            cinematicVignette: 0.28f + 0.14f * hitEnv,
                            cinematicZoom: 1.0f + 0.024f * hitEnv,
                            cameraShake: 0.65f * hitEnv);
                        rig.SyncChamberTransform();

                        // Fire sweeping lunar beams right across hit frame (f = 10..26)
                        if (f >= 10 && f <= 26)
                        {
                            float bp = (f - 10) / 16f;
                            Vector2 origin = rig.GetMoonCenterGlobalPosition();
                            for (int hi = 0; hi < heroNodes.Count; hi++)
                            {
                                float staggerP = Mathf.Clamp(bp * 1.25f - hi * 0.08f, 0.02f, 0.98f);
                                Vector2 tgt = heroNodes[hi].GlobalPosition + new Vector2(0f, -82f);
                                if (beams[hi] == null)
                                {
                                    beams[hi] = NSunAndMoonCelestialVfx.SpawnCelestialBeam(
                                        origin, tgt,
                                        hi % 2 == 0 ? CelestialBeamStyle.LunarSilver : CelestialBeamStyle.LunarFrost,
                                        parentOverride: vfxLayer,
                                        deterministicProgress: staggerP);
                                }
                                else
                                {
                                    beams[hi]!.SetDeterministicProgress(staggerP);
                                }
                            }
                        }
                        else if (f > 26)
                        {
                            for (int hi = 0; hi < beams.Length; hi++)
                            {
                                beams[hi]?.QueueFree();
                                beams[hi] = null;
                            }
                        }

                        if (f == hit)
                            foreach (Node2D hs in heroSpines) TriggerHeroFlinch(hs);
                        foreach (Node2D hs in heroSpines) hs.Call("update_skeleton", f == 0 ? 0f : dt60);
                        foreach (NCreature h in heroNodes) HideAllCreatureUi(h);

                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        RenderingServer.ForceDraw(false);
                        using Image img = viewport.GetTexture().GetImage();
                        img.SavePng(Path.Combine(dir, $"f_{f:D3}.png"));
                    }
                    manifest.Add(new { slug = "sm_01_moon_surge", boss = "sun_and_moon", phase = 1, frames = total, hit_frame = hit });
                    GD.Print($"[BOSS_CAPTURE_OK] sun_and_moon       {"sm_01_moon_surge",-22} frames={total} hit={hit}");
                }

                // --- SHOT 10: PHASE II — SUN ZENITH BLAZE + SOLAR FLARE (36f, hit=16) ---
                if (Want("sm_02_sun_blaze"))
                {
                    await ClearVfx();
                    string dir = Path.Combine(outRoot, "sm_02_sun_blaze");
                    if (Directory.Exists(dir)) Directory.Delete(dir, true);
                    Directory.CreateDirectory(dir);
                    ResetHeroIdles(1.1f);

                    NSunAndMoonCelestialVfx?[] beams = new NSunAndMoonCelestialVfx?[4];
                    const int total = 36;
                    const int hit = 16;
                    for (int f = 0; f < total; f++)
                    {
                        float t = 12.0f + f * smDt;
                        float u = f / (float)(total - 1);
                        float flareEnv = SmoothStep01(0.04f, 0.45f, u);
                        float hitEnv = MathF.Exp(-MathF.Pow((f - hit) / 5.2f, 2f));

                        rig.SetDeterministicVisualState(
                            timeSec: t,
                            travelOffset: t * NSunAndMoonBossBackground.BaseTravelUnitsPerSecond * 1.32f,
                            moonRise: 0f,
                            tideFloodLevel: 0f,
                            tideHitPulse: 0f,
                            deckWetness: 0f,
                            dawnProgress: 1.0f,
                            sunDaylightMix: 1.0f,
                            sunRise: 1.0f,
                            sunSpin: (0.12f + t * 0.022f) % 1.0f,
                            sunLuminance: 1.24f + 1.40f * hitEnv,
                            zenithBlaze: 0.35f + 0.65f * hitEnv,
                            flareLevel: 0.25f + 0.75f * flareEnv,
                            flareHitPulse: 0.88f * hitEnv,
                            flareFlowTime: f * smDt * 1.45f,
                            deckHeat: 0.45f + 0.48f * flareEnv,
                            strikePulse: 0.90f * hitEnv,
                            syzygyLevel: 0.50f,
                            eclipseMix: 0f,
                            eclipseWarning: 0f,
                            eclipseConvergence: 0f,
                            diamondRingPulse: 0f,
                            cinematicFlash: 0.28f * hitEnv,
                            cinematicVignette: 0.26f + 0.14f * hitEnv,
                            cinematicZoom: 1.0f + 0.028f * hitEnv,
                            cameraShake: 0.78f * hitEnv);
                        rig.SyncChamberTransform();

                        if (f >= 10 && f <= 26)
                        {
                            float bp = (f - 10) / 16f;
                            Vector2 origin = rig.GetSunCenterGlobalPosition();
                            for (int hi = 0; hi < heroNodes.Count; hi++)
                            {
                                float staggerP = Mathf.Clamp(bp * 1.25f - hi * 0.07f, 0.02f, 0.98f);
                                Vector2 tgt = heroNodes[hi].GlobalPosition + new Vector2(0f, -84f);
                                if (beams[hi] == null)
                                {
                                    beams[hi] = NSunAndMoonCelestialVfx.SpawnCelestialBeam(
                                        origin, tgt,
                                        hi is 1 or 2 ? CelestialBeamStyle.SolarZenith : CelestialBeamStyle.SolarGold,
                                        parentOverride: vfxLayer,
                                        deterministicProgress: staggerP);
                                }
                                else
                                {
                                    beams[hi]!.SetDeterministicProgress(staggerP);
                                }
                            }
                        }
                        else if (f > 26)
                        {
                            for (int hi = 0; hi < beams.Length; hi++)
                            {
                                beams[hi]?.QueueFree();
                                beams[hi] = null;
                            }
                        }

                        if (f == hit)
                            foreach (Node2D hs in heroSpines) TriggerHeroFlinch(hs);
                        foreach (Node2D hs in heroSpines) hs.Call("update_skeleton", f == 0 ? 0f : dt60);
                        foreach (NCreature h in heroNodes) HideAllCreatureUi(h);

                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        RenderingServer.ForceDraw(false);
                        using Image img = viewport.GetTexture().GetImage();
                        img.SavePng(Path.Combine(dir, $"f_{f:D3}.png"));
                    }
                    manifest.Add(new { slug = "sm_02_sun_blaze", boss = "sun_and_moon", phase = 2, frames = total, hit_frame = hit });
                    GD.Print($"[BOSS_CAPTURE_OK] sun_and_moon       {"sm_02_sun_blaze",-22} frames={total} hit={hit}");
                }

                // --- SHOT 11: PHASE III REVEAL — TOTAL ECLIPSE CONVERGENCE -> DIAMOND RING (48f, hit=38) ---
                if (Want("sm_03_eclipse_converge"))
                {
                    await ClearVfx();
                    string dir = Path.Combine(outRoot, "sm_03_eclipse_converge");
                    if (Directory.Exists(dir)) Directory.Delete(dir, true);
                    Directory.CreateDirectory(dir);
                    ResetHeroIdles(2.0f);

                    const int total = 48;
                    const int hit = 38;
                    float travel = 8.72f;
                    for (int f = 0; f < total; f++)
                    {
                        float p = 0.16f + 0.84f * (f / (float)(total - 1));
                        // Slow train travel speed near totality for breathtaking time-dilation weight!
                        float speedScale = Mathf.Lerp(1.1f, 0.12f, SmoothStep01(0.45f, 0.96f, p));
                        if (f > 0)
                            travel += smDt * NSunAndMoonBossBackground.BaseTravelUnitsPerSecond * speedScale;
                        float t = 22.0f + f * smDt * speedScale;
                        float eMix = SmoothStep01(0.28f, 0.94f, p);
                        float drPeak = MathF.Exp(-MathF.Pow((p - 0.89f) / 0.065f, 2f));

                        rig.SetDeterministicVisualState(
                            timeSec: t,
                            travelOffset: travel,
                            moonRise: p,
                            sunRise: 1.0f,
                            dawnProgress: 1.0f,
                            sunDaylightMix: 1.0f,
                            tideFloodLevel: 0f,
                            flareLevel: 0f,
                            deckWetness: 0.18f,
                            deckHeat: 0.25f * eMix,
                            moonSpin: (0.30f + t * 0.015f) % 1.0f,
                            sunSpin: (0.25f + t * 0.014f) % 1.0f,
                            eclipseConvergence: p,
                            eclipseMix: eMix,
                            eclipseWarning: (1f - eMix) * 0.65f,
                            syzygyLevel: p,
                            diamondRingPulse: MathF.Max(drPeak * 1.0f, SmoothStep01(0.86f, 1.0f, p) * 0.78f),
                            sunLuminance: 1.06f + drPeak * 1.35f,
                            cinematicZoom: 1.0f + 0.048f * MathF.Sin(p * MathF.PI),
                            cinematicVignette: 0.22f + 0.32f * eMix,
                            cinematicFlash: p >= 0.83f ? 0.42f * drPeak : 0f,
                            cameraShake: 0.55f * drPeak);
                        rig.SyncChamberTransform();

                        foreach (Node2D hs in heroSpines) hs.Call("update_skeleton", f == 0 ? 0f : dt60 * 0.55f);
                        foreach (NCreature h in heroNodes) HideAllCreatureUi(h);

                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        RenderingServer.ForceDraw(false);
                        using Image img = viewport.GetTexture().GetImage();
                        img.SavePng(Path.Combine(dir, $"f_{f:D3}.png"));
                    }
                    manifest.Add(new { slug = "sm_03_eclipse_converge", boss = "sun_and_moon", phase = 3, frames = total, hit_frame = hit });
                    GD.Print($"[BOSS_CAPTURE_OK] sun_and_moon       {"sm_03_eclipse_converge",-22} frames={total} hit={hit}");
                }

                // --- SHOT 12: PHASE III ATTACK PEAK — SOLUNAR DIAMOND RING SLASH + MAELSTROM (42f, hit=18) ---
                if (Want("sm_04_solunar_strike"))
                {
                    await ClearVfx();
                    string dir = Path.Combine(outRoot, "sm_04_solunar_strike");
                    if (Directory.Exists(dir)) Directory.Delete(dir, true);
                    Directory.CreateDirectory(dir);
                    ResetHeroIdles(3.1f);

                    NSunAndMoonCelestialVfx?[] beams = new NSunAndMoonCelestialVfx?[4];
                    const int total = 42;
                    const int hit = 18;
                    for (int f = 0; f < total; f++)
                    {
                        float t = 30.0f + f * smDt * 0.48f;
                        float u = f / (float)(total - 1);
                        float swellEnv = SmoothStep01(0.05f, 0.42f, u);
                        float hitEnv = MathF.Exp(-MathF.Pow((f - hit) / 5.8f, 2f));

                        rig.SetDeterministicVisualState(
                            timeSec: t,
                            travelOffset: 9.0f + f * smDt * NSunAndMoonBossBackground.BaseTravelUnitsPerSecond * 0.42f,
                            moonRise: 1.0f,
                            sunRise: 1.0f,
                            dawnProgress: 1.0f,
                            sunDaylightMix: 1.0f,
                            eclipseMix: 1.0f,
                            eclipseConvergence: 1.0f,
                            eclipseWarning: 0f,
                            syzygyLevel: 1.0f,
                            diamondRingPulse: 0.78f + 0.22f * hitEnv,
                            sunLuminance: 1.65f + 1.05f * hitEnv,
                            strikePulse: 0.88f * hitEnv,
                            tideFloodLevel: 0.28f + 0.58f * swellEnv,
                            tideHitPulse: 0.76f * hitEnv,
                            tideFlowTime: f * smDt * 1.15f,
                            deckWetness: 0.72f,
                            flareLevel: 0.30f + 0.62f * swellEnv,
                            flareHitPulse: 0.84f * hitEnv,
                            flareFlowTime: f * smDt * 1.25f,
                            deckHeat: 0.78f,
                            moonSpin: (0.42f + t * 0.015f) % 1.0f,
                            sunSpin: (0.38f + t * 0.015f) % 1.0f,
                            cinematicFlash: 0.30f * hitEnv,
                            cinematicVignette: 0.38f + 0.08f * hitEnv,
                            cinematicZoom: 1.015f + 0.025f * hitEnv,
                            cameraShake: 0.92f * hitEnv);
                        rig.SyncChamberTransform();

                        // Platinum Diamond-Ring Slash lances firing directly from the 2-o'clock eclipse jewel!
                        if (f >= 10 && f <= 31)
                        {
                            float bp = (f - 10) / 21f;
                            Vector2 drOrigin = rig.GetDiamondRingGlobalPosition();
                            for (int hi = 0; hi < heroNodes.Count; hi++)
                            {
                                float staggerP = Mathf.Clamp(bp * 1.22f - hi * 0.06f, 0.02f, 0.98f);
                                Vector2 tgt = heroNodes[hi].GlobalPosition + new Vector2(0f, -88f);
                                if (beams[hi] == null)
                                {
                                    beams[hi] = NSunAndMoonCelestialVfx.SpawnCelestialBeam(
                                        drOrigin, tgt,
                                        hi is 1 or 2 ? CelestialBeamStyle.DiamondRingSlash : CelestialBeamStyle.EclipseUmbral,
                                        parentOverride: vfxLayer,
                                        deterministicProgress: staggerP);
                                }
                                else
                                {
                                    beams[hi]!.SetDeterministicProgress(staggerP);
                                }
                            }
                        }
                        else if (f > 31)
                        {
                            for (int hi = 0; hi < beams.Length; hi++)
                            {
                                beams[hi]?.QueueFree();
                                beams[hi] = null;
                            }
                        }

                        if (f == hit)
                            foreach (Node2D hs in heroSpines) TriggerHeroFlinch(hs);
                        foreach (Node2D hs in heroSpines) hs.Call("update_skeleton", f == 0 ? 0f : dt60);
                        foreach (NCreature h in heroNodes) HideAllCreatureUi(h);

                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        RenderingServer.ForceDraw(false);
                        using Image img = viewport.GetTexture().GetImage();
                        img.SavePng(Path.Combine(dir, $"f_{f:D3}.png"));
                    }
                    manifest.Add(new { slug = "sm_04_solunar_strike", boss = "sun_and_moon", phase = 3, frames = total, hit_frame = hit });
                    GD.Print($"[BOSS_CAPTURE_OK] sun_and_moon       {"sm_04_solunar_strike",-22} frames={total} hit={hit}");
                }

                ActionRoom = null;
                viewport.QueueFree();
            }

            if (onlySet == null)
            {
                string manPath = Path.Combine(outRoot, "manifest.json");
                File.WriteAllText(manPath, JsonSerializer.Serialize(new { shots = manifest }, new JsonSerializerOptions { WriteIndented = true }));
            }
            GD.Print($"[BOSS_CAPTURE_ALL_DONE] shots={manifest.Count} out={outRoot}");
        }
        finally
        {
            ActionRoom = null;
            harmony.UnpatchAll("Things.TrailerBossCapture");
        }
    }
}
