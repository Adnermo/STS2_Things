// Native 1920x1080 @ 60fps smooth direct-pipe capture probe for STS2_Things v3.0.0 Trailer (Final v3).
// Pipes EVERY SINGLE 1/60s unique live Godot 4.5.1 frame as rawvideo straight into ffmpeg (libx264 CRF 10, BT.709):
//   1. ib_8worlds_sweep_1080p60.mp4     (990f / 16.500s) — Opening 0%->33%->66%->100% stone-to-Starry-Night corridor
//      corruption (f=0..200) -> full Starry Night breath -> 6 accelerating GPU SDF radial waves (f=240..565)
//      -> real GPU 6-blade SLR optical shutter aperture wave (f=594) -> 35mm Realism living ocean + tail!
//   2. sm_01_moon_rise_1080p60.mp4      (390f /  6.500s) — Silky zero-hitch C2 Moon rise (ScrollSpeed=0, shake=0, zoom=1,
//      exact inverse 1-(1-u)^(1/2.35) curve eliminating abrupt launch kink & 1e-4f zoom cache deadband!).
//   3. sm_02_sun_rise_1080p60.mp4       (480f /  8.000s) — 26-frame live overlap lead-in + pre-dawn crepuscular shafts
//      -> silky C2 colossal 3D Sun rise (+79% area, exact inverse 1/2.55 curve, zero cameraShake jitter!).
//   4. sm_03_eclipse_fusion_1080p60.mp4 (846f / 14.100s) — 26-frame live overlap lead-in + continuous C2 twilight warning
//      (ZERO sLum snap!) -> slow-mo pole-free Eclipse convergence -> Diamond Ring peak at exact trailer 99.174s (-9.7 dB)!
//   5. settings_showcase_1080p60.mp4    (384f /  6.400s) — 100% live Chinese NThingsSettingsSubmenu (381 keys):
//      Tab 0 常规 (live toggle 低性能模式 + 手机模式) -> Tab 1 遭遇 + live NThingsTuningPopup (animated 出现权重 100->320%,
//      整体数值倍率 100->70->160%, 必定遭遇) -> Tab 3 事件 (81 events smooth scroll + live act-share readout).
//      ThingsModConfig.Save() is Harmony-suppressed so zero user config files on disk are touched!
// Triggered via `-- --trailer-boss-60fps [--trailer-out <dir>] [--trailer-only clip1,clip2]`.
using System.Diagnostics;
using System.Reflection;
using System.Text;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Monsters.ImaginationForms;
using STS2_Things.Powers;
using STS2_Things.UI.Config;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private sealed class RawFfmpegPipe : IDisposable
    {
        private readonly string _outPath;
        private readonly int _w;
        private readonly int _h;
        private readonly int _fps;
        private readonly StringBuilder _stderr = new();
        private Process? _proc;
        private Stream? _stdin;
        private bool _needRgbConvert;

        public RawFfmpegPipe(string outPath, int w = 1920, int h = 1080, int fps = 60)
        {
            _outPath = outPath;
            _w = w;
            _h = h;
            _fps = fps;
        }

        public void WriteImage(Image img)
        {
            if (_proc == null)
            {
                string pixFmt;
                var fmt = img.GetFormat();
                if (fmt == Image.Format.Rgb8)
                {
                    pixFmt = "rgb24";
                    _needRgbConvert = false;
                }
                else if (fmt == Image.Format.Rgba8)
                {
                    pixFmt = "rgba";
                    _needRgbConvert = false;
                }
                else
                {
                    pixFmt = "rgb24";
                    _needRgbConvert = true;
                }

                var psi = new ProcessStartInfo
                {
                    FileName = "ffmpeg",
                    Arguments =
                        $"-y -v warning -f rawvideo -pixel_format {pixFmt} -video_size {_w}x{_h} -framerate {_fps} -i pipe:0 " +
                        "-vf scale=out_color_matrix=bt709:out_range=tv,format=yuv420p " +
                        "-c:v libx264 -preset fast -crf 10 -profile:v high -level:v 4.2 " +
                        "-x264-params aq-mode=3:colorprim=bt709:transfer=bt709:colormatrix=bt709 " +
                        "-color_primaries bt709 -color_trc bt709 -colorspace bt709 -color_range tv " +
                        $"-movflags +faststart \"{_outPath}\"",
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                _proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start ffmpeg process.");
                _proc.ErrorDataReceived += (_, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        lock (_stderr)
                            _stderr.AppendLine(e.Data);
                    }
                };
                _proc.BeginErrorReadLine();
                _stdin = _proc.StandardInput.BaseStream;
            }

            if (_needRgbConvert && img.GetFormat() != Image.Format.Rgb8)
                img.Convert(Image.Format.Rgb8);

            byte[] raw = img.GetData();
            _stdin!.Write(raw, 0, raw.Length);
        }

        public void Finish()
        {
            if (_proc == null) return;
            try
            {
                _stdin?.Flush();
                _stdin?.Close();
            }
            catch { }

            _proc.WaitForExit();
            int rc = _proc.ExitCode;
            string err;
            lock (_stderr) err = _stderr.ToString().Trim();
            _proc.Dispose();
            _proc = null;
            _stdin = null;
            if (rc != 0)
                throw new InvalidOperationException($"ffmpeg failed (exit {rc}) for {_outPath}: {err}");
        }

        public void Dispose()
        {
            if (_proc != null)
            {
                try { _stdin?.Close(); } catch { }
                try { if (!_proc.HasExited) _proc.Kill(); } catch { }
                _proc.Dispose();
                _proc = null;
            }
        }
    }

    private sealed record BeastWaveStep(
        int StartFrame,
        string FormId,
        ImaginationCorridorStyleSpec Spec,
        float WaveDur,
        float Surge);

    /// <summary>C2-continuous quintic smootherstep (zero velocity AND zero acceleration at both ends!).</summary>
    private static float SmootherStep01(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp((x - edge0) / MathF.Max(1e-5f, edge1 - edge0), 0f, 1f);
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    /// <summary>Invert NSunAndMoonBossBackground's `1 - (1 - r)^pow` so actual on-screen elevation equals `targetEased`!</summary>
    private static float InvertRiseEase(float targetEased, float power)
    {
        float y = Mathf.Clamp(targetEased, 0f, 1f);
        if (y <= 0f) return 0f;
        if (y >= 1f) return 1f;
        return 1f - MathF.Pow(1f - y, 1f / power);
    }

    private static Vector3 EvalStarryMoodWeights(float p)
    {
        // Smooth continuous interpolation matching ThingsFlowingScribblesPower.GetStageSkyMood:
        //   0.00 -> (1.00, 0.00, 0.00) Daylight
        //   0.33 -> (0.34, 0.24, 0.42) Dusk
        //   0.66 -> (0.06, 0.12, 0.82) StarryNight
        //   1.00 -> (0.00, 0.06, 0.94) StarryNight
        Vector3 w0 = new(1.00f, 0.00f, 0.00f);
        Vector3 w1 = new(0.34f, 0.24f, 0.42f);
        Vector3 w2 = new(0.06f, 0.12f, 0.82f);
        Vector3 w3 = new(0.00f, 0.06f, 0.94f);
        if (p <= 0.33f)
            return w0.Lerp(w1, SmootherStep01(0f, 0.33f, p));
        if (p <= 0.66f)
            return w1.Lerp(w2, SmootherStep01(0.33f, 0.66f, p));
        return w2.Lerp(w3, SmootherStep01(0.66f, 1.00f, p));
    }

    private static void StepAsciiCrtRecursive(Node root, float simTime)
    {
        if (root is NAsciiCrtScreenOverlay crt)
        {
            crt.SetDeterministicTime(simTime);
            return;
        }
        int cnt = root.GetChildCount();
        for (int i = 0; i < cnt; i++)
            StepAsciiCrtRecursive(root.GetChild(i), simTime);
    }

    private async Task RenderTrailerBoss60FpsAsync()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        var args = OS.GetCmdlineUserArgs();
        int outIdx = Array.IndexOf(args, "--trailer-out");
        string outRoot = outIdx >= 0 && outIdx + 1 < args.Length
            ? Path.GetFullPath(args[outIdx + 1])
            : Path.Combine(root, "build", "trailer_live", "bosses_60fps");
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

        var harmony = new Harmony("Things.TrailerBoss60Fps");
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
        // Never touch the user's real STS2_Things.cfg file on disk during trailer UI capture!
        if (AccessTools.Method(typeof(ThingsModConfig), nameof(ThingsModConfig.Save)) is { } saveCfg)
            harmony.Patch(saveCfg, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TrailerSkipUi)));

        GetTree().Root.Size = new Vector2I(1920, 1080);

        try
        {
            // =========================================================================
            // CLIP 1: BOSS I — IMAGINATION BEAST (CORRIDOR CORRUPTION 0%->100% + 8-WORLD WAVE SWEEP!)
            // Exact timeline aligned to trailer t = 61.526s (104B @ 102.0 BPM):
            //   f=0..15    (0.000..0.250s): Pristine sunlit Daylight arched stone corridor (0%)!
            //   f=16..202  (0.267..3.367s): Live 60fps 3-pulse brushstroke corruption (0%->33%->66%->100% Starry Night!)
            //                               with continuous Daylight->Dusk->StarryNight mood weights & oil surge rims!
            //   f=203..239 (3.383..3.983s): Full 100% swirling Van Gogh Starry Night triumph hold!
            //   f=240..312 (1.217s, wave 0.74s): -> 02 Ink Wash   (capillary Xuan-paper bleed SDF)
            //   f=313..375 (1.050s, wave 0.66s): -> 03 Collage    (hand-torn deckle paper SDF)
            //   f=376..430 (0.917s, wave 0.58s): -> 04 Cubism     (geometric faceted prism SDF)
            //   f=431..478 (0.800s, wave 0.52s): -> 05 Aero       (iridescent soap-bubble SDF)
            //   f=479..522 (0.733s, wave 0.46s): -> 06 Maximalist (8-fold Gothic rose kaleidoscope SDF)
            //   f=523..593 (1.183s, wave 0.42s): -> 07 ASCII      (quantized CRT cell compiler SDF + curved CRT)
            //   f=594..989 (6.600s, wave 0.68s): -> 08 Realism    (REAL GPU 6-blade SLR aperture wave + living tail!)
            // =========================================================================
            if (Want("ib_8worlds_sweep"))
            {
                var sw = Stopwatch.StartNew();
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
                    "trailer-boss60-imagination");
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

                var heroOrder = new (Player p, string visPath, Vector2 pos)[]
                {
                    (players[3], "res://scenes/creature_visuals/defect.tscn",   new Vector2(300f, 650f)),
                    (players[2], "res://scenes/creature_visuals/regent.tscn",   new Vector2(540f, 640f)),
                    (players[1], "res://scenes/creature_visuals/silent.tscn",   new Vector2(235f, 770f)),
                    (players[0], "res://scenes/creature_visuals/ironclad.tscn", new Vector2(465f, 770f)),
                };
                var heroNodes = new List<NCreature>();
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
                }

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
                bg.PrewarmAllImaginationStyleTextures();

                beast.ConfigureFormsForTest(
                    ImaginationBeastFormCatalog.CreateDefaultForms(),
                    forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
                await beast.BeforeCombatStart();
                var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;

                // Trigger lazy shader upgrade BEFORE frame 0 so there is ZERO frame-1 hitch when corruption starts!
                scribbles.SetOpeningFormStyle(StarryNightImaginationForm.StarryNightFormId, ImaginationCorridorStyleSpec.StarryNight);
                bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.StarryNight, true, 0.02f, surge: 0f, instant: true, fadeSeconds: 0f);
                bg.SetProcess(false);
                bg.SetDeterministicTime(1.50f);
                bg._Process(0.016);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                // Reset cleanly to 0% pristine sunlit Daylight stone arched corridor at frame 0!
                scribbles.SetPaintStage(0, surge: 0f, instant: true, fadeSeconds: 0f);
                bg.SetMoodWeights(new Vector3(1.0f, 0.0f, 0.0f), JourneySkyMood.Daylight, instant: true, fadeSeconds: 0f, apply: true);
                bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.StarryNight, false, 0f, surge: 0f, instant: true, fadeSeconds: 0f);
                bg.SetProcess(false);
                bg.SetDeterministicTime(1.50f);
                bg._Process(0.016);
                for (int w = 0; w < 2; w++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                void SuppressAllUi()
                {
                    foreach (NCreature h in heroNodes) HideAllCreatureUi(h);
                    HideAllCreatureUi(bossNode);
                    if (bossNode.GetNodeOrNull<CanvasItem>(NImaginationNameplateController.NodeName) is { } np)
                        np.Visible = false;
                }
                SuppressAllUi();

                Node2D bossSpine = FindSpineSprite(bossNode)!;
                bossSpine.Call("set_update_mode", manualMode);
                SetSpineClipSafe(bossSpine, "idle_loop", true, 0.25f);
                bossSpine.Call("update_skeleton", 0f);

                var heroSpines = new List<Node2D>();
                for (int hi = 0; hi < heroNodes.Count; hi++)
                {
                    if (FindSpineSprite(heroNodes[hi]) is { } hs)
                    {
                        hs.Call("set_update_mode", manualMode);
                        SetSpineClipSafe(hs, "idle_loop", true, hi * 0.47f);
                        hs.Call("update_skeleton", 0f);
                        heroSpines.Add(hs);
                    }
                }

                var originUv = new Vector2(0.65f, 0.44f);
                var steps = new Dictionary<int, BeastWaveStep>
                {
                    [240] = new(240, InkWashImaginationForm.InkWashFormId,       ImaginationCorridorStyleSpec.InkWash,    0.74f, 0.96f),
                    [313] = new(313, CollageImaginationForm.CollageFormId,       ImaginationCorridorStyleSpec.Collage,    0.66f, 0.96f),
                    [376] = new(376, PicassoImaginationForm.PicassoFormId,       ImaginationCorridorStyleSpec.Picasso,    0.58f, 0.96f),
                    [431] = new(431, AeroImaginationForm.AeroFormId,             ImaginationCorridorStyleSpec.Aero,       0.52f, 0.96f),
                    [479] = new(479, MaximalistImaginationForm.MaximalistFormId, ImaginationCorridorStyleSpec.Maximalist, 0.46f, 0.96f),
                    [523] = new(523, AsciiImaginationForm.AsciiFormId,           ImaginationCorridorStyleSpec.Ascii,      0.42f, 0.96f),
                    // Real in-game 6-blade SLR shutter aperture wave opening into 35mm Realism ocean!
                    [594] = new(594, RealismImaginationForm.RealismFormId,       ImaginationCorridorStyleSpec.Realism,    0.68f, 1.00f),
                };

                const int totalFrames = 990;
                const int corrStartF = 12;
                const int corrEndF = 204; // 0.20s -> 3.40s smooth 3-pulse brushstroke corruption!
                bool syncedFullStarry = false;
                string outMp4 = Path.Combine(outRoot, "ib_8worlds_sweep_1080p60.mp4");
                ShaderMaterial? whaleMat = bossVis.SpineBody?.GetNormalMaterial() as ShaderMaterial;
                NImaginationBeastFormMorph? activeMorph = null;
                int activeWaveStartF = -1;
                float activeWaveDur = 1f;
                float simTime = 1.50f;

                using (var pipe = new RawFfmpegPipe(outMp4, 1920, 1080, 60))
                {
                    for (int f = 0; f < totalFrames; f++)
                    {
                        if (f < 240)
                        {
                            // Continuous silky 60fps 3-pulse painting corruption: 0% stone corridor -> 33% -> 66% -> 100% Starry Night!
                            float u = Mathf.Clamp((f - corrStartF) / (float)(corrEndF - corrStartF), 0f, 1f);
                            // Blend steady C2 progression with subtle 3-turn rhythmic surges (strictly monotonic forward!)
                            float pBase = SmootherStep01(0f, 1f, u);
                            float pWaves =
                                0.33f * SmootherStep01(0.00f, 0.34f, u)
                                + 0.33f * SmootherStep01(0.32f, 0.67f, u)
                                + 0.34f * SmootherStep01(0.65f, 1.00f, u);
                            float vgProg = f < corrStartF ? 0f : (f >= corrEndF ? 1f : Mathf.Lerp(pBase, pWaves, 0.55f));

                            // 3 warm luminous paint-surge blooms matching the 3 brushstroke waves
                            float s1 = 0.54f * MathF.Exp(-MathF.Pow((u - 0.16f) / 0.10f, 2f));
                            float s2 = 0.72f * MathF.Exp(-MathF.Pow((u - 0.50f) / 0.10f, 2f));
                            float s3 = 0.96f * MathF.Exp(-MathF.Pow((u - 0.84f) / 0.11f, 2f));
                            float tailFade = f >= corrEndF ? MathF.Exp(-MathF.Pow((f - corrEndF) / 22f, 2f)) * 0.42f : 0f;
                            float surge = f < corrStartF ? 0f : MathF.Min(1.0f, s1 + s2 + s3 + tailFade);

                            Vector3 mw = EvalStarryMoodWeights(vgProg);
                            JourneySkyMood lm = vgProg < 0.22f
                                ? JourneySkyMood.Daylight
                                : (vgProg < 0.50f ? JourneySkyMood.Dusk : JourneySkyMood.StarryNight);
                            bg.SetMoodWeights(mw, lm, instant: true, fadeSeconds: 0f, apply: false);
                            bg.SetImaginationStyleProgress(
                                ImaginationCorridorStyleSpec.StarryNight,
                                active: vgProg > 0.002f,
                                progress: vgProg,
                                surge: surge,
                                instant: true,
                                fadeSeconds: 0f,
                                surgeDecaySeconds: 0f);
                            whaleMat?.SetShaderParameter("paint_surge", surge);

                            if (f == corrEndF && !syncedFullStarry)
                            {
                                syncedFullStarry = true;
                                scribbles.SetPaintStage(3, surge: 0.42f, instant: true, fadeSeconds: 0f);
                                bg.SetProcess(false);
                                SuppressAllUi();
                            }
                        }
                        else if (steps.TryGetValue(f, out BeastWaveStep? st))
                        {
                            scribbles.TransitionToFormStyle(
                                st.FormId,
                                st.Spec,
                                triggerRadialWave: true,
                                originCorridorUv: originUv,
                                waveDurationSeconds: st.WaveDur,
                                surge: st.Surge,
                                instant: false);
                            bg.SetProcess(false);
                            activeMorph = bossNode.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName);
                            activeMorph?.SetProcess(false);
                            activeWaveStartF = f;
                            activeWaveDur = st.WaveDur;
                            whaleMat = bossVis.SpineBody?.GetNormalMaterial() as ShaderMaterial;
                            whaleMat?.SetShaderParameter("style_wave_sdf_mode", 0.0f);
                            SuppressAllUi();
                            GD.Print($"  [ib60-wave] f={f,3} t={f * dt60:F3}s -> {st.FormId,-12} waveDur={st.WaveDur:F2}s");
                        }

                        if (f > 0)
                            simTime += dt60;

                        bossSpine.Call("update_skeleton", f == 0 ? 0f : dt60);
                        foreach (Node2D hs in heroSpines)
                            hs.Call("update_skeleton", f == 0 ? 0f : dt60);

                        bg.SetDeterministicTime(simTime);
                        bg._Process(f == 0 ? 0.0 : dt60);

                        if (activeMorph != null && GodotObject.IsInstanceValid(activeMorph) && activeWaveStartF >= 0)
                        {
                            float el = (f - activeWaveStartF) * dt60;
                            float mp = Mathf.Clamp(el / MathF.Max(0.14f, activeWaveDur * 0.64f), 0f, 1f);
                            activeMorph.SetDeterministicMorphProgress(mp);
                            activeMorph.SetDeterministicTime(simTime);
                        }

                        whaleMat?.SetShaderParameter("time_sec", simTime);
                        AdvanceBeastPropsDeterministic(bossNode, simTime);
                        StepAsciiCrtRecursive(room, simTime);
                        SuppressAllUi();

                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        RenderingServer.ForceDraw(false);
                        using Image img = viewport.GetTexture().GetImage();
                        pipe.WriteImage(img);

                        if ((f + 1) % 180 == 0 || f + 1 == totalFrames)
                            GD.Print($"  [ib60] {f + 1,3}/{totalFrames}  elapsed={sw.Elapsed.TotalSeconds:F1}s");
                    }
                    pipe.Finish();
                }

                long bytes = new FileInfo(outMp4).Length;
                GD.Print($"[BOSS60_OK] ib_8worlds_sweep frames={totalFrames} size={bytes / 1048576.0:F2} MiB time={sw.Elapsed.TotalSeconds:F1}s");

                ActionRoom = null;
                viewport.QueueFree();
                for (int w = 0; w < 2; w++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // =========================================================================
            // CLIPS 2–4: BOSS II — SUN & MOON -> SOLUNAR (SILKY ZERO-HITCH STEADICAM 60FPS!)
            // All 6 micro-stutter root causes eliminated:
            //   (1) rig.ScrollSpeed = 0f -> disables +1.25px periodic rail-joint double-clack jolts
            //       (travelOffset is still driven smoothly every frame!).
            //   (2) cinematicZoom = 1.0f -> avoids SyncChamberTransformInternal 1e-4f deadband alternating-frame snap!
            //   (3) cameraShake = 0f -> eliminates 9.23Hz/7.48Hz high-freq sawtooth jitter!
            //   (4) Exact inverse-eased Moon (1/2.35) & Sun (1/2.55) rise curves -> true C2 zero-jerk SmootherStep!
            //   (5) Single continuous C2 sLum/conv/warn/eMix curve in sm_03 -> ZERO f=107 brightness pop or slope kink!
            //   (6) 26-frame (0.433s) live overlap lead-in on sm_02 & sm_03 -> ZERO frozen get(0) cross-dissolves!
            // =========================================================================
            const int overlapLeadF = 26;
            const float overlapLeadSec = overlapLeadF / 60f; // 0.4333s

            if (Want("sm_01_moon_rise") || Want("sm_02_sun_rise") || Want("sm_03_eclipse_fusion"))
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
                    "trailer-boss60-sunmoon");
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
                room.AddChild(allyContainer);
                room.AddChild(enemyContainer);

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
                // Steadicam smooth: suppress periodic +1.25px rail-joint clack bump while travelOffset glides continuously!
                rig.ScrollSpeed = 0.0f;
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

                void ResetHeroIdles(float off)
                {
                    for (int i = 0; i < heroSpines.Count; i++)
                    {
                        SetSpineClipSafe(heroSpines[i], "idle_loop", true, off + i * 0.43f);
                        heroSpines[i].Call("update_skeleton", 0f);
                    }
                }

                // --- CLIP 2: 月的登场 (390f / 6.500s @ 60fps, covers 77.997 -> 83.879s = 353f + tail cushion) ---
                if (Want("sm_01_moon_rise"))
                {
                    var sw = Stopwatch.StartNew();
                    ResetHeroIdles(0.4f);
                    const int total = 390;
                    string outMp4 = Path.Combine(outRoot, "sm_01_moon_rise_1080p60.mp4");
                    // Smooth constant glide keeping moon unobstructed across rise & zenith
                    float travel = 2.08f;
                    float moonSpin = 0.08f;

                    using (var pipe = new RawFfmpegPipe(outMp4, 1920, 1080, 60))
                    {
                        for (int f = 0; f < total; f++)
                        {
                            float tl = f * dt60;
                            float simT = 1.20f + tl;
                            // Pure C2 zero-jerk SmootherStep elevation via exact inverse of 1 - (1-r)^2.35!
                            float elevTarget = SmootherStep01(0.22f, 3.85f, tl);
                            float mRise = InvertRiseEase(elevTarget, 2.35f);
                            float crestGlow = MathF.Exp(-MathF.Pow((tl - 3.75f) / 1.05f, 2f));
                            float lum = 0.94f + 0.14f * SmootherStep01(0.4f, 3.8f, tl) + 0.14f * crestGlow;
                            float speedScale = Mathf.Lerp(0.68f, 0.56f, SmootherStep01(0.0f, 5.5f, tl));
                            if (f > 0)
                            {
                                travel += dt60 * NSunAndMoonBossBackground.BaseTravelUnitsPerSecond * speedScale;
                                moonSpin = (moonSpin + dt60 * 0.0185f * (0.45f + 0.55f * elevTarget)) % 1.0f;
                            }

                            rig.SetDeterministicVisualState(
                                timeSec: simT,
                                travelOffset: travel,
                                moonRise: mRise,
                                bloodMoon: 0f,
                                luminance: lum,
                                frostChill: 0.08f * SmootherStep01(2.2f, 4.4f, tl),
                                tideLevel: Mathf.Lerp(0.20f, 0.40f, elevTarget),
                                tideFloodLevel: 0f,
                                deckWetness: Mathf.Lerp(0.10f, 0.22f, elevTarget),
                                moonSpin: moonSpin,
                                dawnProgress: 0f,
                                sunDaylightMix: 0f,
                                sunRise: 0f,
                                flareLevel: 0f,
                                deckHeat: 0f,
                                eclipseMix: 0f,
                                eclipseWarning: 0f,
                                eclipseConvergence: 0f,
                                diamondRingPulse: 0f,
                                syzygyLevel: 0f,
                                cinematicFlash: 0f,
                                cinematicVignette: Mathf.Lerp(0.20f, 0.10f, elevTarget),
                                cinematicZoom: 1.0f,
                                cameraShake: 0f);

                            foreach (Node2D hs in heroSpines) hs.Call("update_skeleton", f == 0 ? 0f : dt60);
                            foreach (NCreature h in heroNodes) HideAllCreatureUi(h);

                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                            RenderingServer.ForceDraw(false);
                            using Image img = viewport.GetTexture().GetImage();
                            pipe.WriteImage(img);
                        }
                        pipe.Finish();
                    }
                    long bytes = new FileInfo(outMp4).Length;
                    GD.Print($"[BOSS60_OK] sm_01_moon_rise  frames={total} size={bytes / 1048576.0:F2} MiB time={sw.Elapsed.TotalSeconds:F1}s");
                }

                // --- CLIP 3: 日的登场 (480f / 8.000s @ 60fps; f=26 maps to trailer T_SM_MOON_END = 83.879s!) ---
                if (Want("sm_02_sun_rise"))
                {
                    var sw = Stopwatch.StartNew();
                    ResetHeroIdles(1.6f);
                    const int total = 480;
                    string outMp4 = Path.Combine(outRoot, "sm_02_sun_rise_1080p60.mp4");
                    float travel = 4.55f;
                    float sunSpin = 0.14f;

                    using (var pipe = new RawFfmpegPipe(outMp4, 1920, 1080, 60))
                    {
                        for (int f = 0; f < total; f++)
                        {
                            // tl=0 aligns to trailer T_SM_MOON_END (83.879s); f=0..25 is live moving overlap lead-in!
                            float tl = (f - overlapLeadF) * dt60;
                            float simT = 10.0f + f * dt60;
                            float dawn = 0.30f + 0.70f * SmootherStep01(-overlapLeadSec, 2.05f, tl);
                            // Pure C2 zero-jerk SmootherStep elevation via exact inverse of 1 - (1-r)^2.55!
                            float elevTarget = SmootherStep01(1.15f, 4.95f, tl);
                            float sRise = InvertRiseEase(elevTarget, 2.55f);
                            float daylight = SmootherStep01(0.95f, 4.85f, tl);
                            float burstGlow = MathF.Exp(-MathF.Pow((tl - 4.70f) / 1.05f, 2f));
                            float sLum = 0.94f + 0.14f * SmootherStep01(1.0f, 4.8f, tl) + 0.20f * burstGlow;
                            float speedScale = Mathf.Lerp(0.56f, 0.88f, SmootherStep01(0.8f, 5.2f, tl));
                            if (f > 0)
                            {
                                travel += dt60 * NSunAndMoonBossBackground.BaseTravelUnitsPerSecond * speedScale;
                                sunSpin = (sunSpin + dt60 * 0.0145f * (0.45f + 0.55f * elevTarget)) % 1.0f;
                            }

                            rig.SetDeterministicVisualState(
                                timeSec: simT,
                                travelOffset: travel,
                                moonRise: 0f,
                                luminance: 0.90f,
                                tideLevel: 0.15f,
                                tideFloodLevel: 0f,
                                deckWetness: Mathf.Lerp(0.14f, 0.0f, daylight),
                                dawnProgress: dawn,
                                sunDaylightMix: daylight,
                                sunRise: sRise,
                                sunSpin: sunSpin,
                                sunLuminance: sLum,
                                zenithBlaze: 0.14f * burstGlow,
                                flareLevel: 0f,
                                deckHeat: 0.24f * elevTarget,
                                eclipseMix: 0f,
                                eclipseWarning: 0f,
                                eclipseConvergence: 0f,
                                diamondRingPulse: 0f,
                                syzygyLevel: 0f,
                                cinematicFlash: 0.06f * burstGlow,
                                cinematicVignette: Mathf.Lerp(0.16f, 0.06f, daylight),
                                cinematicZoom: 1.0f,
                                cameraShake: 0f);

                            foreach (Node2D hs in heroSpines) hs.Call("update_skeleton", f == 0 ? 0f : dt60);
                            foreach (NCreature h in heroNodes) HideAllCreatureUi(h);

                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                            RenderingServer.ForceDraw(false);
                            using Image img = viewport.GetTexture().GetImage();
                            pipe.WriteImage(img);
                        }
                        pipe.Finish();
                    }
                    long bytes = new FileInfo(outMp4).Length;
                    GD.Print($"[BOSS60_OK] sm_02_sun_rise   frames={total} size={bytes / 1048576.0:F2} MiB time={sw.Elapsed.TotalSeconds:F1}s");
                }

                // --- CLIP 4: 二者的合体 (846f / 14.100s @ 60fps; f=26 maps to trailer T_SM_SUN_END = 90.938s!) ---
                // Diamond Ring peak hits EXACTLY at tl = 8.235s (f = 520 -> trailer 99.174s = 168B = -9.7 dB PEAK!)
                // Single C2-continuous analytical curves for ALL uniforms -> ZERO brightness pop & ZERO velocity kink!
                if (Want("sm_03_eclipse_fusion"))
                {
                    var sw = Stopwatch.StartNew();
                    ResetHeroIdles(2.8f);
                    const int total = 846;
                    string outMp4 = Path.Combine(outRoot, "sm_03_eclipse_fusion_1080p60.mp4");
                    // Pre-integrate travel delta so travel lands right at 9.015 (pole on far-right, zero eclipse overlap!) at tl=8.235s!
                    static float EclSpeed(float tl) =>
                        Mathf.Lerp(0.42f, 0.14f, SmootherStep01(-0.44f, 2.20f, tl)) * (1f - SmootherStep01(2.20f, 7.60f, tl))
                        + 0.032f * SmootherStep01(2.20f, 7.60f, tl);
                    float deltaToPeak = 0f;
                    for (int k = 1; k <= overlapLeadF + 494; k++)
                        deltaToPeak += dt60 * NSunAndMoonBossBackground.BaseTravelUnitsPerSecond * EclSpeed((k - overlapLeadF) * dt60);
                    float travel = 9.015f - deltaToPeak;
                    float moonSpin = 0.24f;
                    float sunSpin = 0.28f;

                    using (var pipe = new RawFfmpegPipe(outMp4, 1920, 1080, 60))
                    {
                        for (int f = 0; f < total; f++)
                        {
                            float tl = (f - overlapLeadF) * dt60;
                            float simT = 20.0f + f * dt60;

                            // Single C2-continuous warning envelope (rises 0->1 across -0.2..2.2s, eases gently 1->0 across 2.2..6.8s)
                            float warn = SmootherStep01(-0.20f, 2.20f, tl) * (1.0f - SmootherStep01(2.20f, 6.80f, tl));
                            // Single C2-continuous convergence curve crossing conv=0.90 RIGHT at tl=8.235s!
                            // SmootherStep01(1.30, 9.82, 8.235) = SmootherStep01(0.8140) = 0.949; calibrate endT = 10.22 -> u=0.7775 -> 0.922,
                            // use smooth Hermite/quintic blend: endT = 10.50 -> u=(8.235-1.30)/9.20 = 0.7538 -> SmootherStep = 0.9001 EXACT!
                            float conv = SmootherStep01(1.30f, 10.50f, tl);
                            float eMix = SmootherStep01(0.28f, 0.95f, conv);
                            float syz = SmootherStep01(0.45f, 1.00f, conv);
                            float daylight = 1.00f - 0.14f * warn;

                            float drBurst = MathF.Exp(-MathF.Pow((tl - 8.235f) / 0.42f, 2f));
                            float drHold = SmootherStep01(8.05f, 9.45f, tl) * (0.74f + 0.10f * MathF.Sin((tl - 8.235f) * 2.1f));
                            float drPulse = MathF.Max(drBurst * 0.98f, drHold);
                            // Completely continuous sLum (ZERO piecewise step at tl=1.80s!)
                            float sLum = 1.08f - 0.24f * warn + 0.08f * eMix + 1.08f * drBurst;
                            float cinVig = 0.08f + 0.34f * MathF.Sin(conv * MathF.PI * 0.84f) * (1f - SmootherStep01(8.4f, 10.0f, tl))
                                           + 0.14f * warn * (1f - eMix)
                                           + 0.14f * SmootherStep01(8.4f, 10.0f, tl);
                            float cinFlash = 0.30f * drBurst;

                            if (f > 0)
                            {
                                travel += dt60 * NSunAndMoonBossBackground.BaseTravelUnitsPerSecond * EclSpeed(tl);
                                moonSpin = (moonSpin + dt60 * 0.011f) % 1.0f;
                                sunSpin = (sunSpin + dt60 * 0.010f) % 1.0f;
                            }

                            rig.SetDeterministicVisualState(
                                timeSec: simT,
                                travelOffset: travel,
                                moonRise: conv,
                                luminance: 1.0f,
                                tideLevel: 0.22f,
                                tideFloodLevel: 0f,
                                deckWetness: 0.18f * eMix,
                                moonSpin: moonSpin,
                                dawnProgress: 1.0f,
                                sunDaylightMix: daylight,
                                sunRise: 1.0f,
                                sunSpin: sunSpin,
                                sunLuminance: sLum,
                                flareLevel: 0f,
                                deckHeat: 0.22f * (1f - 0.3f * eMix),
                                eclipseMix: eMix,
                                eclipseWarning: warn,
                                eclipseConvergence: conv,
                                diamondRingPulse: drPulse,
                                syzygyLevel: syz,
                                cinematicFlash: cinFlash,
                                cinematicVignette: cinVig,
                                cinematicZoom: 1.0f,
                                cameraShake: 0f);

                            float heroStep = f == 0 ? 0f : dt60 * Mathf.Lerp(1.0f, 0.58f, SmootherStep01(0.35f, 0.95f, conv));
                            foreach (Node2D hs in heroSpines) hs.Call("update_skeleton", heroStep);
                            foreach (NCreature h in heroNodes) HideAllCreatureUi(h);

                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                            RenderingServer.ForceDraw(false);
                            using Image img = viewport.GetTexture().GetImage();
                            pipe.WriteImage(img);

                            if ((f + 1) % 180 == 0 || f + 1 == total)
                                GD.Print($"  [sm03] {f + 1,3}/{total} tl={tl:F2}s conv={conv:F3} travel={travel:F3} elapsed={sw.Elapsed.TotalSeconds:F1}s");
                        }
                        pipe.Finish();
                    }
                    long bytes = new FileInfo(outMp4).Length;
                    GD.Print($"[BOSS60_OK] sm_03_eclipse_fusion frames={total} size={bytes / 1048576.0:F2} MiB time={sw.Elapsed.TotalSeconds:F1}s");
                }

                rig.ScrollSpeed = 1.0f;
                ActionRoom = null;
                viewport.QueueFree();
                for (int w = 0; w < 2; w++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // =========================================================================
            // CLIP 5: LIVE MOD SETTINGS PAGE SHOWCASE (384f / 6.400s @ 60fps, 100% REAL ZHS UI!)
            //   Act 1 (f=0..119):   Tab 0 常规 — scroll smoothly to 低性能模式 & 手机模式, live-toggle both ON!
            //   Act 2 (f=120..249): Tab 1 遭遇 — Boss/Encounter grid + live NThingsTuningPopup animated slider drag
            //                       (出现权重 100->320%, 整体数值倍率 100->70[aqua]->160[coral]%, 必定遭遇 ON)!
            //   Act 3 (f=250..383): Tab 3 事件 — 81 events smooth scroll showing switches & live 预估出现概率!
            // =========================================================================
            if (Want("settings_showcase"))
            {
                var sw = Stopwatch.StartNew();
                bool createdGame = false;
                if (NGame.Instance is null)
                {
                    var syntheticGame = new NGame();
                    var syntheticInput = new NInputManager();
                    var syntheticController = new NControllerManager();
                    var syntheticHotkey = new NHotkeyManager();
                    typeof(NInputManager).GetProperty(nameof(NInputManager.ControllerManager))!.SetValue(syntheticInput, syntheticController);
                    typeof(NGame).GetProperty(nameof(NGame.InputManager))!.SetValue(syntheticGame, syntheticInput);
                    typeof(NGame).GetProperty(nameof(NGame.HotkeyManager))!.SetValue(syntheticGame, syntheticHotkey);
                    typeof(NGame).GetProperty(nameof(NGame.Instance))!.SetValue(null, syntheticGame);
                    createdGame = true;
                }

                // Start cleanly with default mobile=false, lowperf=false (in-memory only; Save() is Harmony-suppressed!)
                ThingsModConfig.SetValue("FeatureLowPerfModeEnabled", false);
                ThingsModConfig.SetValue("FeatureMobileModeEnabled", false);
                BossConfigItem ibItem = ThingsSettingsCatalog.Bosses.First(
                    b => b.EnabledKey.Contains("Imagination", StringComparison.OrdinalIgnoreCase));
                ThingsModConfig.SetValue(ibItem.WeightKey, 100);
                ThingsModConfig.SetValue(ibItem.StatKey, 100);
                ThingsModConfig.SetValue(ibItem.ForcedKey, false);

                var viewport = new SubViewport
                {
                    Size = new Vector2I(1920, 1080),
                    Disable3D = true,
                    TransparentBg = false,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(viewport);

                // Official dark navy-slate STS2 settings backing
                var backdrop = new ColorRect
                {
                    Color = new Color(0.059f, 0.082f, 0.110f, 1.0f),
                    Size = new Vector2(1920f, 1080f),
                };
                viewport.AddChild(backdrop);

                var submenu = new NThingsSettingsSubmenu();
                submenu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                submenu.Size = new Vector2(1920f, 1080f);
                viewport.AddChild(submenu);

                bool prevTestMode = TestMode.IsOn;
                TestMode.IsOn = false; // Allow full live visuals & icons to instantiate!
                submenu.OnSubmenuOpened();
                for (int w = 0; w < 4; w++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                Type smType = typeof(NThingsSettingsSubmenu);
                var panels = ((System.Collections.IEnumerable)smType.GetField("_tabPanels", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(submenu)!).Cast<VBoxContainer>().ToList();
                var scrollCont = (NScrollableContainer)smType.GetField("_scrollContainer", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(submenu)!;
                var scrollbar = (NScrollbar)smType.GetField("_scrollbar", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(submenu)!;
                var popup = (NThingsTuningPopup)smType.GetField("_tuningPopup", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(submenu)!;
                MethodInfo switchTab = smType.GetMethod("SwitchTab", BindingFlags.NonPublic | BindingFlags.Instance)!;
                MethodInfo refreshTab = smType.GetMethod("RefreshTab", BindingFlags.NonPublic | BindingFlags.Instance)!;

                FieldInfo targetDragField = typeof(NScrollableContainer).GetField("_targetDragPosY", BindingFlags.NonPublic | BindingFlags.Instance)!;
                FieldInfo contentField = typeof(NScrollableContainer).GetField("_content", BindingFlags.NonPublic | BindingFlags.Instance)!;
                scrollCont.SetProcess(false);

                void SetScrollY(VBoxContainer panel, float y)
                {
                    // Use inner visible mask height (~815px below header + tab bar) rather than full 1080px parent!
                    float viewH = scrollCont.GetNodeOrNull<Control>("Mask") is { Size.Y: > 50f } maskCtrl
                        ? maskCtrl.Size.Y
                        : MathF.Min(scrollCont.Size.Y > 50f ? scrollCont.Size.Y : 810f, 810f);
                    float maxScroll = MathF.Max(0f, (14f + 24f + panel.Size.Y) - viewH);
                    float cy = Mathf.Clamp(y, 0f, maxScroll);
                    targetDragField.SetValue(scrollCont, -cy);
                    if (contentField.GetValue(scrollCont) is Control c)
                        c.Position = new Vector2(c.Position.X, 14f - cy);
                    float pct = maxScroll > 1f ? (cy / maxScroll) * 100f : 0f;
                    scrollbar.SetValueWithoutAnimation(pct);
                }

                // Popup reflection handles for exact animated real slider drags
                Type popType = typeof(NThingsTuningPopup);
                MethodInfo onWeightChanged = popType.GetMethod("OnWeightSliderChanged", BindingFlags.NonPublic | BindingFlags.Instance)!;
                MethodInfo onStatChanged = popType.GetMethod("OnStatSliderChanged", BindingFlags.NonPublic | BindingFlags.Instance)!;
                MethodInfo onForcedToggled = popType.GetMethod("OnForcedToggled", BindingFlags.NonPublic | BindingFlags.Instance)!;
                var weightSlider = (NSlider)popType.GetField("_weightSlider", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(popup)!;
                var statSlider = (NSlider)popType.GetField("_statSlider", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(popup)!;

                // Scroll Tab 0 so BOTH 手机模式（触屏适配） AND 低性能模式（第三幕画质节能） sit cleanly in view!
                float tab0ViewH = scrollCont.GetNodeOrNull<Control>("Mask") is { Size.Y: > 50f } mc0
                    ? mc0.Size.Y
                    : MathF.Min(scrollCont.Size.Y > 50f ? scrollCont.Size.Y : 810f, 810f);
                float tab0Max = MathF.Max(0f, (14f + 24f + panels[0].Size.Y) - tab0ViewH);
                float tab0StartY = MathF.Min(tab0Max, 190f);
                float tab0EndY = MathF.Min(tab0Max, 520f);
                GD.Print($"  [cfg60] Tab0 h={panels[0].Size.Y:F0} viewH={tab0ViewH:F0} scroll={tab0StartY:F0}->{tab0EndY:F0}");

                const int totalFrames = 384;
                string outMp4 = Path.Combine(outRoot, "settings_showcase_1080p60.mp4");
                int lastW = 100;
                int lastS = 100;
                bool forcedSet = false;
                bool evtToggled = false;
                EventConfigItem? sampleEvt = ThingsSettingsCatalog.Events.FirstOrDefault();

                using (var pipe = new RawFfmpegPipe(outMp4, 1920, 1080, 60))
                {
                    for (int f = 0; f < totalFrames; f++)
                    {
                        if (f < 120)
                        {
                            // ACT 1: Tab 0 常规 — smooth scroll framing BOTH 手机模式 & 低性能模式, live toggle both ON!
                            float sy = Mathf.Lerp(tab0StartY, tab0EndY, SmootherStep01(4f, 58f, f));
                            if (f == 42)
                            {
                                ThingsModConfig.SetValue("FeatureMobileModeEnabled", true);
                                refreshTab.Invoke(submenu, [0]);
                            }
                            else if (f == 76)
                            {
                                ThingsModConfig.SetValue("FeatureLowPerfModeEnabled", true);
                                refreshTab.Invoke(submenu, [0]);
                            }
                            SetScrollY(panels[0], sy);
                        }
                        else if (f < 250)
                        {
                            // ACT 2: Tab 1 遭遇 + live NThingsTuningPopup animated slider drag!
                            if (f == 120)
                            {
                                // Keep mobile mode ON so viewers ALSO see the touch-friendly 「调参」 badge on encounter cards!
                                TestMode.IsOn = true;
                                switchTab.Invoke(submenu, [1, false, true]);
                                TestMode.IsOn = false;
                                for (int w = 0; w < 3; w++)
                                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                                scrollCont.SetProcess(false);
                                SetScrollY(panels[1], 0f);
                            }
                            int lf = f - 120;
                            if (lf < 36)
                            {
                                SetScrollY(panels[1], Mathf.Lerp(0f, 44f, SmootherStep01(0f, 35f, lf)));
                            }
                            if (lf == 36)
                            {
                                popup.OpenForBoss(ibItem);
                                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                            }
                            if (lf > 36)
                            {
                                // Smoothly drag 出现权重: 100% -> 320% (10% real steps)
                                float wu = SmootherStep01(42f, 88f, lf);
                                int wVal = (int)(MathF.Round(Mathf.Lerp(100f, 320f, wu) / 10f) * 10f);
                                if (wVal != lastW)
                                {
                                    lastW = wVal;
                                    weightSlider.SetValueWithoutAnimation(wVal);
                                    TestMode.IsOn = true;
                                    onWeightChanged.Invoke(popup, [(double)wVal]);
                                    TestMode.IsOn = false;
                                }
                                // Smoothly drag 整体数值倍率: 100% -> 70% (aqua nerf) -> 160% (coral buff) (5% real steps)
                                float sTarget = lf < 84
                                    ? Mathf.Lerp(100f, 70f, SmootherStep01(50f, 84f, lf))
                                    : Mathf.Lerp(70f, 160f, SmootherStep01(84f, 116f, lf));
                                int sVal = (int)(MathF.Round(sTarget / 5f) * 5f);
                                if (sVal != lastS)
                                {
                                    lastS = sVal;
                                    statSlider.SetValueWithoutAnimation(sVal - 50);
                                    TestMode.IsOn = true;
                                    onStatChanged.Invoke(popup, [(double)(sVal - 50)]);
                                    TestMode.IsOn = false;
                                }
                                if (lf >= 102 && !forcedSet)
                                {
                                    forcedSet = true;
                                    TestMode.IsOn = true;
                                    onForcedToggled.Invoke(popup, [true]);
                                    TestMode.IsOn = false;
                                    popup.RefreshFromConfig();
                                }
                            }
                        }
                        else
                        {
                            // ACT 3: Tab 3 事件 — 81 events smooth scroll + live toggle recomputing act probability shares!
                            if (f == 250)
                            {
                                popup.ClosePopup();
                                ThingsModConfig.SetValue("FeatureMobileModeEnabled", false);
                                TestMode.IsOn = true;
                                switchTab.Invoke(submenu, [3, false, true]);
                                TestMode.IsOn = false;
                                for (int w = 0; w < 3; w++)
                                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                                scrollCont.SetProcess(false);
                                SetScrollY(panels[3], 0f);
                            }
                            int lf = f - 250;
                            float tab3Max = MathF.Max(0f, (14f + 24f + panels[3].Size.Y) - MathF.Max(10f, scrollCont.Size.Y));
                            float sy = Mathf.Lerp(0f, MathF.Min(tab3Max, 680f), SmootherStep01(0f, 126f, lf));
                            if (lf == 58 && !evtToggled && sampleEvt != null)
                            {
                                evtToggled = true;
                                ThingsModConfig.SetValue(sampleEvt.EnabledKey, false);
                                refreshTab.Invoke(submenu, [3]);
                            }
                            SetScrollY(panels[3], sy);
                        }

                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        RenderingServer.ForceDraw(false);
                        using Image img = viewport.GetTexture().GetImage();
                        pipe.WriteImage(img);
                    }
                    pipe.Finish();
                }

                long bytes = new FileInfo(outMp4).Length;
                GD.Print($"[BOSS60_OK] settings_showcase frames={totalFrames} size={bytes / 1048576.0:F2} MiB time={sw.Elapsed.TotalSeconds:F1}s");

                TestMode.IsOn = prevTestMode;
                viewport.QueueFree();
                if (createdGame)
                    typeof(NGame).GetProperty(nameof(NGame.Instance))!.SetValue(null, null);
                for (int w = 0; w < 2; w++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            GD.Print($"[BOSS60_ALL_DONE] out={outRoot}");
        }
        finally
        {
            ActionRoom = null;
            harmony.UnpatchAll("Things.TrailerBoss60Fps");
        }
    }
}
