// Native 1920x1080 @ 60fps pure living-background capture probe for Imagination Beast (8 art styles).
// Renders ZERO heroes, ZERO boss, ZERO UI — preserving every authentic in-game corridor shader,
// full-world animated TheatreStage (Collage 7fps, Picasso 9fps, InkWash, Aero, Maximalist,
// ASCII 12fps + curved CRT BackBufferCopy overlay, Realism stormy North Atlantic ocean & lighthouse),
// lighting mood weights, and desktop full-quality perf profile (no low-perf / mobile downgrade).
//
// Triggered via:
//   -- --imagination-bg-60fps [--bg-out <dir>] [--bg-only starry_night,collage,...]
//      [--bg-seconds <float>] [--bg-warmup <int>] [--bg-crf <int>]
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using STS2_Things.Config;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private sealed record ImaginationBgStyleTarget(
        string FileSlug,
        string ShortKey,
        string DisplayZh,
        ImaginationCorridorStyleSpec Spec,
        float DefaultStartSimTime);

    private static readonly ImaginationBgStyleTarget[] ImaginationBgStyles =
    [
        new("01_starry_night", "starry_night", "星夜之兽", ImaginationCorridorStyleSpec.StarryNight, 1.50f),
        new("02_collage",      "collage",      "拼贴之兽", ImaginationCorridorStyleSpec.Collage,     1.50f),
        new("03_picasso",      "picasso",      "立体之兽", ImaginationCorridorStyleSpec.Picasso,     1.50f),
        new("04_inkwash",      "inkwash",      "水墨之兽", ImaginationCorridorStyleSpec.InkWash,     1.50f),
        new("05_aero",         "aero",         "千禧之兽", ImaginationCorridorStyleSpec.Aero,        1.50f),
        new("06_maximalist",   "maximalist",   "极繁之兽", ImaginationCorridorStyleSpec.Maximalist,  1.50f),
        new("07_ascii",        "ascii",        "字符之兽", ImaginationCorridorStyleSpec.Ascii,       1.50f),
        new("08_realism",      "realism",      "现实之兽", ImaginationCorridorStyleSpec.Realism,     1.50f),
    ];

    private static bool ForceFullQualityPerfGetter(ref bool __result)
    {
        __result = false;
        return false;
    }

    private sealed class BgFfmpegPipe : IDisposable
    {
        private readonly string _outPath;
        private readonly int _w;
        private readonly int _h;
        private readonly int _fps;
        private readonly int _crf;
        private readonly StringBuilder _stderr = new();
        private Process? _proc;
        private Stream? _stdin;
        private bool _needRgbConvert;

        public BgFfmpegPipe(string outPath, int w = 1920, int h = 1080, int fps = 60, int crf = 11)
        {
            _outPath = outPath;
            _w = w;
            _h = h;
            _fps = fps;
            _crf = crf;
        }

        public void WriteImage(Image img)
        {
            if (_proc == null)
            {
                string pixFmt;
                Image.Format fmt = img.GetFormat();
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
                        $"-c:v libx264 -preset fast -crf {_crf} -profile:v high -level:v 4.2 " +
                        "-x264-params aq-mode=3:colorprim=bt709:transfer=bt709:colormatrix=bt709 " +
                        "-color_primaries bt709 -color_trc bt709 -colorspace bt709 -color_range tv " +
                        $"-movflags +faststart \"{_outPath}\"",
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                _proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start ffmpeg for background capture.");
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

            if (_needRgbConvert)
            {
                img.Convert(Image.Format.Rgb8);
            }

            byte[] data = img.GetData();
            _stdin!.Write(data, 0, data.Length);
        }

        public void Finish()
        {
            if (_stdin != null)
            {
                _stdin.Flush();
                _stdin.Dispose();
                _stdin = null;
            }

            if (_proc != null)
            {
                _proc.WaitForExit();
                int code = _proc.ExitCode;
                _proc.Dispose();
                _proc = null;
                if (code != 0)
                {
                    throw new InvalidOperationException($"ffmpeg failed (exit={code}) for {_outPath}:\n{_stderr}");
                }
            }
        }

        public void Dispose()
        {
            if (_stdin != null)
            {
                try { _stdin.Dispose(); } catch { }
                _stdin = null;
            }
            if (_proc != null)
            {
                try
                {
                    if (!_proc.HasExited)
                        _proc.Kill(entireProcessTree: true);
                }
                catch { }
                _proc.Dispose();
                _proc = null;
            }
        }
    }

    private static string? ReadArgValue(string[] args, string flag)
    {
        int idx = Array.IndexOf(args, flag);
        return idx >= 0 && idx + 1 < args.Length ? args[idx + 1] : null;
    }

    private async Task RenderImaginationBg60FpsAsync()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string[] args = OS.GetCmdlineUserArgs();

        string outRoot = ReadArgValue(args, "--bg-out") is { Length: > 0 } rawOut
            ? Path.GetFullPath(rawOut)
            : Path.Combine(root, "build", "imagination-beast-videos", "raw_loops");
        Directory.CreateDirectory(outRoot);

        HashSet<string>? onlySet = ReadArgValue(args, "--bg-only") is { Length: > 0 } rawOnly
            ? new HashSet<string>(
                rawOnly.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                StringComparer.OrdinalIgnoreCase)
            : null;
        bool Want(ImaginationBgStyleTarget t) =>
            onlySet == null || onlySet.Contains(t.ShortKey) || onlySet.Contains(t.FileSlug);

        float clipSeconds = 33.0f;
        if (ReadArgValue(args, "--bg-seconds") is { Length: > 0 } rawSec &&
            float.TryParse(rawSec, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedSec) &&
            parsedSec >= 1.0f)
        {
            clipSeconds = parsedSec;
        }

        int warmupFrames = 90;
        if (ReadArgValue(args, "--bg-warmup") is { Length: > 0 } rawWarm &&
            int.TryParse(rawWarm, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedWarm) &&
            parsedWarm >= 4)
        {
            warmupFrames = parsedWarm;
        }

        int crf = 11;
        if (ReadArgValue(args, "--bg-crf") is { Length: > 0 } rawCrf &&
            int.TryParse(rawCrf, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedCrf) &&
            parsedCrf is >= 0 and <= 30)
        {
            crf = parsedCrf;
        }

        const int width = 1920;
        const int height = 1080;
        const int fps = 60;
        const float dt60 = 1f / fps;
        int totalFrames = Math.Max(1, (int)MathF.Round(clipSeconds * fps));

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var harmony = new Harmony("Things.ImaginationBg60Fps");
        harmony.Patch(
            AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        if (AccessTools.Method(typeof(ThingsModConfig), nameof(ThingsModConfig.Save)) is { } saveCfg)
        {
            harmony.Patch(saveCfg, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TrailerSkipUi)));
        }
        if (AccessTools.PropertyGetter(typeof(ThingsPerfProfile), nameof(ThingsPerfProfile.IsLowPerfEnabled)) is { } lowPerfProp)
        {
            harmony.Patch(lowPerfProp, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ForceFullQualityPerfGetter)));
        }

        GetTree().Root.Size = new Vector2I(width, height);
        PackedScene bgScene = GD.Load<PackedScene>(
            "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn")!;
        PackedScene bgLayerScene = GD.Load<PackedScene>(
            "res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_bg_00_a.tscn")!;
        PackedScene fgLayerScene = GD.Load<PackedScene>(
            "res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_fg_a.tscn")!;

        GD.Print($"[IB_BG60_START] out={outRoot} seconds={clipSeconds:F2} frames={totalFrames} warmup={warmupFrames} crf={crf} lowPerf={ThingsPerfProfile.IsLowPerfEnabled}");
        var batchSw = Stopwatch.StartNew();

        try
        {
            foreach (ImaginationBgStyleTarget target in ImaginationBgStyles)
            {
                if (!Want(target))
                    continue;

                var sw = Stopwatch.StartNew();
                var viewport = new SubViewport
                {
                    Size = new Vector2I(width, height),
                    Disable3D = true,
                    TransparentBg = false,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(viewport);

                var room = new CaveGodProbeRoom();
                viewport.AddChild(room);
                ActionRoom = null;

                NJourneyCorridorBackground bg = bgScene.Instantiate<NJourneyCorridorBackground>();
                bg.Position = new Vector2(width * 0.5f, height * 0.5f);
                bg.Scale = Vector2.One * (height / NJourneyCorridorBackground.SegmentNominalHeight);

                if (bg.GetNodeOrNull<Control>("Layer_00") is { } l0)
                {
                    Control li = bgLayerScene.Instantiate<Control>();
                    li.Visible = true;
                    l0.AddChild(li);
                }
                if (bg.GetNodeOrNull<Control>("Foreground") is { } fg)
                {
                    Control fi = fgLayerScene.Instantiate<Control>();
                    fi.Visible = true;
                    fg.AddChild(fi);
                }

                room.AddChild(bg);
                typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);
                ActionRoom = room;

                for (int w = 0; w < 4; w++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                bg.RefreshBindingsAndApply();
                bg.SetMoodWeights(target.Spec.FullMoodWeights, target.Spec.FullLogicalMood, instant: true, fadeSeconds: 0f, apply: false);
                bg.SetImaginationStyleProgress(
                    target.Spec,
                    active: true,
                    progress: 1.0f,
                    surge: 0f,
                    instant: true,
                    fadeSeconds: 0f,
                    surgeDecaySeconds: 0f);
                bg.SetProcess(false);

                // Warm up ambient CPU dust motes, lazy shaders, TheatreStage mounts, and BackBufferCopy CRT layout.
                float warmStart = MathF.Max(0f, target.DefaultStartSimTime - warmupFrames * dt60);
                for (int w = 0; w < warmupFrames; w++)
                {
                    float wt = warmStart + w * dt60;
                    bg.SetDeterministicTime(wt);
                    bg._Process(dt60);
                    StepAsciiCrtRecursive(room, wt);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    if (w >= warmupFrames - 4)
                        RenderingServer.ForceDraw(false);
                }

                string outMp4 = Path.Combine(outRoot, $"{target.FileSlug}_raw_1080p60.mp4");
                string checkPng = Path.Combine(outRoot, $"check_{target.FileSlug}.png");
                int checkFrame = Math.Min(240, Math.Max(0, totalFrames / 2));
                float simTime = target.DefaultStartSimTime;

                using (var pipe = new BgFfmpegPipe(outMp4, width, height, fps, crf))
                {
                    for (int f = 0; f < totalFrames; f++)
                    {
                        if (f > 0)
                            simTime += dt60;

                        bg.SetDeterministicTime(simTime);
                        bg._Process(f == 0 ? 0.0 : dt60);
                        StepAsciiCrtRecursive(room, simTime);

                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        RenderingServer.ForceDraw(false);
                        using Image img = viewport.GetTexture().GetImage();
                        if (f == checkFrame)
                            img.SavePng(checkPng);
                        pipe.WriteImage(img);

                        if ((f + 1) % 300 == 0 || f + 1 == totalFrames)
                        {
                            double rate = (f + 1) / Math.Max(0.01, sw.Elapsed.TotalSeconds);
                            GD.Print($"  [bg60:{target.ShortKey,-10}] {f + 1,4}/{totalFrames}  elapsed={sw.Elapsed.TotalSeconds,5:F1}s  rate={rate,4:F1} fps");
                        }
                    }
                    pipe.Finish();
                }

                long bytes = new FileInfo(outMp4).Length;
                double avgFps = totalFrames / Math.Max(0.01, sw.Elapsed.TotalSeconds);
                GD.Print($"[IB_BG60_OK] {target.FileSlug} ({target.DisplayZh}) frames={totalFrames} dur={totalFrames * dt60:F3}s crt={bg.AsciiCrtIntensity:F2} size={bytes / 1048576.0:F2} MiB time={sw.Elapsed.TotalSeconds:F1}s avg={avgFps:F1}fps");

                ActionRoom = null;
                viewport.QueueFree();
                for (int w = 0; w < 3; w++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        finally
        {
            ActionRoom = null;
            harmony.UnpatchAll("Things.ImaginationBg60Fps");
        }

        GD.Print($"[IB_BG60_DONE] total_elapsed={batchSw.Elapsed.TotalSeconds:F1}s");
    }
}
