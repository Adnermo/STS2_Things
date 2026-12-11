using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using STS2_Things.Audio;
using STS2_Things.Hooks;
using STS2_Things.Visuals;

namespace JourneyTreasureProbe;

public partial class RailChestProbeNode : Control
{
    private int _assertions;
    private readonly List<string> _failures = [];

    private ColorRect? _bg;
    private Control? _chestHost;
    private NJourneyRailChestVisual? _visual;
    private OverlayNode? _overlay;
    private int _overlayMode; // 0 = none, 1 = 1P guide, 2 = 4P guide

    public override void _Ready()
    {
        CallDeferred(nameof(RunAsyncEntry));
    }

    private void RunAsyncEntry()
    {
        _ = RunProbeAsync();
    }

    private void Check(bool cond, string message)
    {
        _assertions++;
        if (!cond)
        {
            _failures.Add(message);
            GD.PushError($"[RailChestProbe FAIL] {message}");
        }
    }

    private static string GetArg(string key, string fallback)
    {
        string[] args = OS.GetCmdlineUserArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == key)
                return args[i + 1];
        }
        return fallback;
    }

    private async Task WaitFramesAsync(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task RunProbeAsync()
    {
        try
        {
            string pckPath = GetArg("--pck", @"d:\Things\Things-Workspace\STS2_Things\build\v115.0\STS2_Things.pck");
            string outDir = GetArg("--out", @"d:\Things\Things-Workspace\STS2_Things\tmp\rail_chest_probe");
            bool renderAnim = GetArg("--anim", "1") == "1";

            Directory.CreateDirectory(outDir);
            string animDir = Path.Combine(outDir, "anim");
            if (renderAnim)
                Directory.CreateDirectory(animDir);

            Check(File.Exists(pckPath), $"PCK must exist at {pckPath}");
            bool mounted = ProjectSettings.LoadResourcePack(pckPath, replaceFiles: false);
            Check(mounted, $"Failed to mount PCK {pckPath}");

            // 1. Verify all 15 runtime textures load with expected dimensions & valid alpha
            (string Name, int W, int H)[] expectedTex =
            [
                ("platform_pool.png", 1320, 520),
                ("trunk_closed.png", 1218, 804),
                ("trunk_stroke.png", 1218, 804),
                ("trunk_base.png", 1218, 804),
                ("trunk_base_open.png", 1218, 804),
                ("trunk_interior_cavity.png", 1218, 804),
                ("trunk_lid_closed.png", 1218, 804),
                ("trunk_lid_open.png", 1218, 804),
                ("trunk_strap_left.png", 69, 148),
                ("trunk_strap_right.png", 78, 162),
                ("chest_shine.png", 1040, 680),
                ("ticket_tag_hanging.png", 145, 300),
                ("ticket_burst_ochre.png", 220, 140),
                ("ticket_burst_coral.png", 190, 131),
                ("ticket_burst_teal.png", 220, 132),
            ];
            Check(NJourneyRailChestVisual.RequiredTexturePaths.Length == expectedTex.Length,
                $"Expected {expectedTex.Length} required textures");
            foreach ((string name, int w, int h) in expectedTex)
            {
                string path = NJourneyRailChestVisual.AssetDir + name;
                Check(ResourceLoader.Exists(path), $"Texture exists in PCK: {path}");
                Texture2D? tex = ResourceLoader.Load<Texture2D>(path);
                Check(tex != null, $"Texture loads as Texture2D: {path}");
                if (tex != null)
                {
                    Check(tex.GetWidth() == w && tex.GetHeight() == h,
                        $"Texture size {name}: expected {w}x{h}, got {tex.GetWidth()}x{tex.GetHeight()}");
                }
            }

            // 2. Verify antique-brass shader loads cleanly
            Check(ResourceLoader.Exists(NJourneyRailChestVisual.ShaderPath), "Shader exists in PCK");
            Shader? sh = ResourceLoader.Load<Shader>(NJourneyRailChestVisual.ShaderPath);
            Check(sh != null, "Shader loads cleanly");

            // 3. Verify all 4 custom WAV one-shot QOA assets from PCK
            Check(ThingsSfx.JourneyRailChestAssetPaths.Length == 4, "4 custom rail chest SFX assets declared");
            foreach (string sfxPath in ThingsSfx.JourneyRailChestAssetPaths)
            {
                Check(ResourceLoader.Exists(sfxPath), $"SFX exists in PCK: {sfxPath}");
                AudioStreamWav? wav = ResourceLoader.Load<AudioStreamWav>(sfxPath);
                Check(wav != null, $"SFX loads as AudioStreamWav: {sfxPath}");
                if (wav != null)
                {
                    Check(wav.LoopMode == AudioStreamWav.LoopModeEnum.Disabled, $"SFX one-shot loop disabled: {sfxPath}");
                    Check(wav.MixRate == 44100, $"SFX 44100Hz: {sfxPath} got {wav.MixRate}");
                    Check(wav.Stereo, $"SFX stereo: {sfxPath}");
                    Check(wav.Format == AudioStreamWav.FormatEnum.Qoa, $"SFX QOA compressed: {sfxPath} got {wav.Format}");
                    double len = wav.GetLength();
                    bool expectedHover = sfxPath.Contains("hover", StringComparison.Ordinal);
                    Check(expectedHover ? (len is >= 0.18 and <= 0.35) : (len is >= 1.40 and <= 1.95),
                        $"SFX length reasonable for {sfxPath}: {len:F3}s");
                }
            }

            // 4. Verify pure route-selection truth table (Railway ONLY; Corridor & non-Journey untouched!)
            Check(JourneyRailTreasureChestPatch.ShouldUseRailTreasureChest(true, true, 3, 3), "Journey rail row==StartRow -> true");
            Check(JourneyRailTreasureChestPatch.ShouldUseRailTreasureChest(true, true, 7, 3), "Journey mid-act rail treasure -> true");
            Check(JourneyRailTreasureChestPatch.ShouldUseRailTreasureChest(true, true, 11, 3), "Journey late rail ? treasure -> true");
            Check(!JourneyRailTreasureChestPatch.ShouldUseRailTreasureChest(true, true, 2, 3), "Journey pre-split row < StartRow -> false");
            Check(!JourneyRailTreasureChestPatch.ShouldUseRailTreasureChest(true, false, 7, 3), "Journey Corridor treasure -> false");
            Check(!JourneyRailTreasureChestPatch.ShouldUseRailTreasureChest(false, true, 7, 3), "Non-Journey act -> false");
            Check(!JourneyRailTreasureChestPatch.ShouldUseRailTreasureChest(null), "Null run state -> false");

            // 5. Build exact 1920x1080 vanilla treasure_room.tscn / chest.tscn coordinate frame
            _bg = new ColorRect
            {
                Color = Colors.Black,
                Position = Vector2.Zero,
                Size = new Vector2(1920, 1080),
            };
            AddChild(_bg);

            // NTreasureButton (%Chest): center-anchored offsets (-358, -173)..(442, 327) -> (602, 367) size (800, 500)
            _chestHost = new Control
            {
                Name = "Chest",
                Position = new Vector2(602f, 367f),
                Size = new Vector2(800f, 500f),
            };
            AddChild(_chestHost);

            _visual = new NJourneyRailChestVisual();
            _chestHost.AddChild(_visual);
            _visual.SetProcess(false); // must be AFTER AddChild so Godot does not re-enable _Process!

            Check(_visual.HasAllTexturesLoaded, "NJourneyRailChestVisual loaded all 15 textures");

            // Check deterministic postmark scaling by actFloor
            _visual.ConfigureDeterminism(0x123456789ABCDEFUL, actFloor: 6, enableSfx: false);
            Check(_visual.PostmarkCount == 1, $"Early railway floor postmarks == 1 (got {_visual.PostmarkCount})");
            _visual.ConfigureDeterminism(0x123456789ABCDEFUL, actFloor: 11, enableSfx: false);
            Check(_visual.PostmarkCount == 2, $"Deep railway floor postmarks == 2 (got {_visual.PostmarkCount})");
            ulong nullHash = JourneyRailTreasureChestPatch.ComputeVisualHash(null);
            Check(nullHash == 0x5A17C0A5UL, "Null run state visual hash constant");

            _overlay = new OverlayNode(() => _overlayMode) { Name = "LayoutOverlay", ZIndex = 100 };
            AddChild(_overlay);

            // Let Vulkan compile pipeline & shader on first frames
            await WaitFramesAsync(3);

            // Helper to render & capture a 1920x1080 Image
            async Task<Image> CaptureAsync(string fileName, int overlayMode = 0)
            {
                _overlayMode = overlayMode;
                _overlay.QueueRedraw();
                await WaitFramesAsync(2);
                Image img = GetViewport().GetTexture().GetImage();
                Check(img.GetWidth() == 1920 && img.GetHeight() == 1080,
                    $"Capture {fileName} is 1920x1080 (got {img.GetWidth()}x{img.GetHeight()})");
                string full = Path.Combine(outDir, fileName);
                Error err = img.SavePng(full);
                Check(err == Error.Ok, $"SavePng {fileName} -> {err}");
                return img;
            }

            // Capture key static states
            _visual.SetStateForProbe(idleTime: 0.4f, hovered: false, opened: false, openElapsed: 0f, dimmed: false);
            Image imgClosed = await CaptureAsync("01_closed_idle.png");

            _visual.SetStateForProbe(idleTime: 0.9f, hovered: true, opened: false, openElapsed: 0f, dimmed: false);
            Image imgHover = await CaptureAsync("02_hover_stroke.png");

            _visual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 0.085f, dimmed: false);
            _ = await CaptureAsync("03_open_squash_008.png");

            _visual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 0.185f, dimmed: false);
            _ = await CaptureAsync("04_open_crack_018.png");

            _visual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 0.285f, dimmed: false);
            _ = await CaptureAsync("05_open_flip_028.png");

            _visual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 0.42f, dimmed: false);
            Image imgBurst = await CaptureAsync("06_open_burst_042.png");

            _visual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 0.85f, dimmed: false);
            _ = await CaptureAsync("07_open_settle_085.png");

            _visual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 1.70f, dimmed: true, dimBlendOverride: 1f);
            Image imgDimClean = await CaptureAsync("08a_dimmed_clean.png", overlayMode: 0);
            _ = await CaptureAsync("08_dimmed_1p_guide.png", overlayMode: 1);
            _ = await CaptureAsync("09_dimmed_4p_guide.png", overlayMode: 2);

            _visual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 1.85f, dimmed: false, dimBlendOverride: 0f);
            Image imgRestored = await CaptureAsync("10_restored_open.png", overlayMode: 0);

            // 6. Quantitative pixel assertions on real Vulkan renders
            (int X, int Y)[] corners = [(16, 16), (1904, 16), (16, 1064), (1904, 1064), (960, 14), (960, 1066)];
            foreach ((int cx, int cy) in corners)
            {
                Color c = imgClosed.GetPixel(cx, cy);
                Check(c.R < 0.01f && c.G < 0.01f && c.B < 0.01f,
                    $"Outer void pixel ({cx},{cy}) must be pure black, got {c}");
            }

            // Hover stroke must produce pure-white (#FFFFFF) outer silhouette pixels around closed trunk
            int brightWhiteDelta = 0;
            for (int y = 320; y < 860; y += 2)
            {
                for (int x = 520; x < 1410; x += 2)
                {
                    Color h = imgHover.GetPixel(x, y);
                    Color c = imgClosed.GetPixel(x, y);
                    if (h.R > 0.90f && h.G > 0.90f && h.B > 0.90f && (c.R < 0.35f && c.G < 0.35f && c.B < 0.35f))
                        brightWhiteDelta++;
                }
            }
            Check(brightWhiteDelta > 800, $"Hover white sticker stroke delta count > 800 (got {brightWhiteDelta})");

            // Hover stroke must NOT outline the lower platform pool border
            int floorWhiteLeak = 0;
            for (int y = 900; y < 1020; y += 2)
            {
                for (int x = 320; x < 1600; x += 2)
                {
                    Color h = imgHover.GetPixel(x, y);
                    if (h.R > 0.85f && h.G > 0.85f && h.B > 0.85f)
                        floorWhiteLeak++;
                }
            }
            Check(floorWhiteLeak == 0, $"Floor pool must have ZERO white hover stroke leak (got {floorWhiteLeak})");

            // Burst frame must show strong warm golden light pouring above the open lid
            float burstSkyLum = MeanLum(imgBurst, 680, 1240, 140, 360);
            float closedSkyLum = MeanLum(imgClosed, 680, 1240, 140, 360);
            Check(burstSkyLum > closedSkyLum + 0.14f,
                $"Open burst golden glow bright above trunk: closed={closedSkyLum:F3}, burst={burstSkyLum:F3}");

            // Open restored state reveals vivid warm burgundy/gold velvet lining above the lower box
            float openVelvetLum = MeanLum(imgRestored, 700, 1240, 290, 480);
            Check(openVelvetLum > 0.16f, $"Opened velvet interior readable: lum={openVelvetLum:F3}");

            // Lower front-center panel (near wave sticker / keyhole) stays pixel-locked (zero base jump!)
            float baseDiff = MeanRgbDiff(imgClosed, imgRestored, 820, 1040, 620, 740);
            Check(baseDiff < 0.055f, $"Lower trunk front box stays pixel-locked closed->open: diff={baseDiff:F4}");

            // AnimOut dim ratio vs AnimIn restored (~0.52x)
            float restoredLum = MeanLum(imgRestored, 560, 1380, 280, 860);
            float dimmedLum = MeanLum(imgDimClean, 560, 1380, 280, 860);
            float dimRatio = dimmedLum / MathF.Max(0.001f, restoredLum);
            Check(dimRatio is >= 0.44f and <= 0.62f,
                $"AnimOut dimming ratio within [0.44..0.62]: got {dimRatio:F3} (dim={dimmedLum:F3}, full={restoredLum:F3})");

            // 7. Render smooth sequential 20fps frames for real decoded looping GIF (76 frames = 3.80s)
            if (renderAnim)
            {
                _overlayMode = 0;
                _overlay.QueueRedraw();
                _visual.ConfigureDeterminism(0x123456789ABCDEFUL, actFloor: 11, enableSfx: false);
                _visual.ResetToClosed();

                const float frameDt = 0.05f; // 20 fps
                const int totalFrames = 76;  // 3.80 s: idle(0.55s) -> hover(0.50s) -> open burst & settle(2.05s) -> dim preview(0.35s) -> restore(0.35s)
                for (int f = 0; f < totalFrames; f++)
                {
                    float simT = f * frameDt;
                    if (f == 11) // t = 0.55s: hover mouse enter
                        _visual.SetHovered(true);
                    else if (f == 21) // t = 1.05s: click release -> open steamer trunk!
                        _visual.PlayOpenSequence(playSfx: false);

                    // Step in fine 1/120s sub-steps for crisp physical spring accuracy
                    for (int s = 0; s < 6; s++)
                        _visual.Step(frameDt / 6f);

                    await WaitFramesAsync(1);
                    Image frameImg = GetViewport().GetTexture().GetImage();
                    frameImg.Resize(960, 540, Image.Interpolation.Bilinear);
                    string fp = Path.Combine(animDir, $"f_{f:D3}.png");
                    Error ferr = frameImg.SavePng(fp);
                    Check(ferr == Error.Ok, $"Save anim frame {f:D3}: {ferr}");
                }
            }

            GD.Print($"[RailChestProbe] SUMMARY: assertions={_assertions}, failures={_failures.Count}, whiteStroke={brightWhiteDelta}, burstSky={burstSkyLum:F3}, baseDiff={baseDiff:F4}, dimRatio={dimRatio:F3}");
            if (_failures.Count == 0)
            {
                GD.Print($"[RailChestProbe] PASS ({_assertions} assertions)");
                GetTree().Quit(0);
            }
            else
            {
                GD.PushError($"[RailChestProbe] FAIL ({_failures.Count}/{_assertions} failed)");
                GetTree().Quit(1);
            }
        }
        catch (Exception ex)
        {
            GD.PushError($"[RailChestProbe EXCEPTION] {ex}");
            GetTree().Quit(2);
        }
    }

    private static float MeanLum(Image img, int x0, int x1, int y0, int y1)
    {
        double sum = 0;
        int cnt = 0;
        for (int y = y0; y < y1; y += 4)
        {
            for (int x = x0; x < x1; x += 4)
            {
                Color c = img.GetPixel(x, y);
                sum += 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
                cnt++;
            }
        }
        return cnt > 0 ? (float)(sum / cnt) : 0f;
    }

    private static float MeanRgbDiff(Image a, Image b, int x0, int x1, int y0, int y1)
    {
        double sum = 0;
        int cnt = 0;
        for (int y = y0; y < y1; y += 3)
        {
            for (int x = x0; x < x1; x += 3)
            {
                Color ca = a.GetPixel(x, y);
                Color cb = b.GetPixel(x, y);
                sum += (Math.Abs(ca.R - cb.R) + Math.Abs(ca.G - cb.G) + Math.Abs(ca.B - cb.B)) / 3.0;
                cnt++;
            }
        }
        return cnt > 0 ? (float)(sum / cnt) : 0f;
    }

    internal sealed partial class OverlayNode : Node2D
    {
        private readonly Func<int>? _modeGetter;

        public OverlayNode()
        {
        }

        public OverlayNode(Func<int> modeGetter)
        {
            _modeGetter = modeGetter;
        }

        public override void _Draw()
        {
            int mode = _modeGetter?.Invoke() ?? 0;
            if (mode == 0)
                return;

            // Native NTreasureButton hitbox (602, 367, 800x500)
            DrawRect(new Rect2(602, 367, 800, 500), new Color(0.2f, 0.9f, 1.0f, 0.45f), false, 2f);
            // GoldExplosion emitter (937, 512) & GoldExplosionCollider floor bounce line (y=842)
            DrawLine(new Vector2(220, 842), new Vector2(1700, 842), new Color(1.0f, 0.84f, 0.25f, 0.72f), 2.5f);
            DrawCircle(new Vector2(937, 512), 14f, new Color(1.0f, 0.86f, 0.25f, 0.35f));
            DrawArc(new Vector2(937, 512), 18f, 0f, Mathf.Tau, 24, new Color(1.0f, 0.88f, 0.30f, 0.92f), 2.5f);

            if (mode == 1)
            {
                // SingleplayerRelicHolder centered at (960, 459), 204x204
                Rect2 r = new(960 - 102, 459 - 102, 204, 204);
                DrawRect(r, new Color(1.0f, 0.95f, 0.78f, 0.14f), true);
                DrawRect(r, new Color(1.0f, 0.94f, 0.64f, 0.92f), false, 3f);
                DrawCircle(new Vector2(960, 459), 52f, new Color(1.0f, 0.94f, 0.74f, 0.26f));
            }
            else if (mode == 2)
            {
                // MultiplayerRelicHolder1..4 inside RelicCollection x=572..1348, y=360..720
                Vector2[] centers =
                [
                    new(664, 515),
                    new(861, 465),
                    new(1059, 465),
                    new(1256, 515),
                ];
                foreach (Vector2 c in centers)
                {
                    Rect2 r = new(c.X - 88, c.Y - 88, 176, 176);
                    DrawRect(r, new Color(0.65f, 0.92f, 1.0f, 0.14f), true);
                    DrawRect(r, new Color(0.68f, 0.95f, 1.0f, 0.90f), false, 3f);
                    DrawCircle(c, 44f, new Color(1.0f, 0.95f, 0.76f, 0.24f));
                }
            }
        }
    }
}
