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
            GD.PushError($"[JourneyTreasureProbe FAIL] {message}");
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

    private async Task<Image> CaptureAsync(string outDir, string fileName, int overlayMode = 0)
    {
        _overlayMode = overlayMode;
        _overlay?.QueueRedraw();
        await WaitFramesAsync(2);
        Image img = GetViewport().GetTexture().GetImage();
        Check(img.GetWidth() == 1920 && img.GetHeight() == 1080,
            $"Capture {fileName} is 1920x1080 (got {img.GetWidth()}x{img.GetHeight()})");
        string full = Path.Combine(outDir, fileName);
        Error err = img.SavePng(full);
        Check(err == Error.Ok, $"SavePng {fileName} -> {err}");
        return img;
    }

    private async Task RunProbeAsync()
    {
        try
        {
            string pckPath = GetArg("--pck", @"d:\Things\Things-Workspace\STS2_Things\build\v115.0\STS2_Things.pck");
            string railOutDir = GetArg("--out", @"d:\Things\Things-Workspace\STS2_Things\tmp\rail_chest_probe");
            string corridorOutDir = GetArg("--corridor-out", @"d:\Things\Things-Workspace\STS2_Things\tmp\corridor_chest_probe");
            bool renderRailAnim = GetArg("--anim-rail", "0") == "1";
            bool renderCorridorAnim = GetArg("--anim", "1") == "1";

            Directory.CreateDirectory(railOutDir);
            Directory.CreateDirectory(corridorOutDir);

            Check(File.Exists(pckPath), $"PCK must exist at {pckPath}");
            bool mounted = ProjectSettings.LoadResourcePack(pckPath, replaceFiles: false);
            Check(mounted, $"Failed to mount PCK {pckPath}");

            // =========================================================================
            // 1. Verify dual-route truth table (Railway vs Corridor vs Vanilla None!)
            // =========================================================================
            Check(JourneyRailTreasureChestPatch.ResolveChestTheme(true, true, 3, 3) == JourneyTreasureChestTheme.Railway, "Journey rail row==StartRow -> Railway");
            Check(JourneyRailTreasureChestPatch.ResolveChestTheme(true, true, 7, 3) == JourneyTreasureChestTheme.Railway, "Journey mid-act rail treasure -> Railway");
            Check(JourneyRailTreasureChestPatch.ResolveChestTheme(true, true, 11, 3) == JourneyTreasureChestTheme.Railway, "Journey late rail ? treasure -> Railway");
            Check(JourneyRailTreasureChestPatch.ResolveChestTheme(true, true, 2, 3) == JourneyTreasureChestTheme.Corridor, "Journey pre-split row < StartRow -> Corridor");
            Check(JourneyRailTreasureChestPatch.ResolveChestTheme(true, false, 7, 3) == JourneyTreasureChestTheme.Corridor, "Journey Corridor mid-act treasure -> Corridor");
            Check(JourneyRailTreasureChestPatch.ResolveChestTheme(true, false, 11, 3) == JourneyTreasureChestTheme.Corridor, "Journey Corridor late ? treasure -> Corridor");
            Check(JourneyRailTreasureChestPatch.ResolveChestTheme(false, true, 7, 3) == JourneyTreasureChestTheme.None, "Non-Journey act rail=true -> None");
            Check(JourneyRailTreasureChestPatch.ResolveChestTheme(false, false, 7, 3) == JourneyTreasureChestTheme.None, "Non-Journey act rail=false -> None");
            Check(JourneyRailTreasureChestPatch.ResolveChestTheme(null) == JourneyTreasureChestTheme.None, "Null run state -> None");

            // Backwards-compatible bool helpers
            Check(JourneyRailTreasureChestPatch.ShouldUseRailTreasureChest(true, true, 7, 3), "ShouldUseRailTreasureChest railway -> true");
            Check(!JourneyRailTreasureChestPatch.ShouldUseRailTreasureChest(true, false, 7, 3), "ShouldUseRailTreasureChest corridor -> false");
            Check(!JourneyRailTreasureChestPatch.ShouldUseRailTreasureChest(null), "ShouldUseRailTreasureChest null -> false");
            Check(JourneyRailTreasureChestPatch.ShouldUseCorridorTreasureChest(true, false, 7, 3), "ShouldUseCorridorTreasureChest corridor -> true");
            Check(JourneyRailTreasureChestPatch.ShouldUseCorridorTreasureChest(true, true, 2, 3), "ShouldUseCorridorTreasureChest pre-split -> true");
            Check(!JourneyRailTreasureChestPatch.ShouldUseCorridorTreasureChest(true, true, 7, 3), "ShouldUseCorridorTreasureChest railway -> false");
            Check(!JourneyRailTreasureChestPatch.ShouldUseCorridorTreasureChest(false, false, 7, 3), "ShouldUseCorridorTreasureChest non-Journey -> false");
            Check(!JourneyRailTreasureChestPatch.ShouldUseCorridorTreasureChest(null), "ShouldUseCorridorTreasureChest null -> false");

            ulong nullHash = JourneyRailTreasureChestPatch.ComputeVisualHash(null);
            Check(nullHash == 0x5A17C0A5UL, "Null run state visual hash constant");

            // =========================================================================
            // 2. Verify all runtime textures, shaders & QOA SFX for BOTH chests in PCK
            // =========================================================================
            VerifyTextureSet(NJourneyRailChestVisual.AssetDir, NJourneyRailChestVisual.RequiredTexturePaths,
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
            ]);
            Check(ResourceLoader.Exists(NJourneyRailChestVisual.ShaderPath), "Rail shader exists in PCK");
            Check(ResourceLoader.Load<Shader>(NJourneyRailChestVisual.ShaderPath) != null, "Rail shader loads cleanly");
            VerifySfxSet(ThingsSfx.JourneyRailChestAssetPaths, "rail");

            VerifyTextureSet(NJourneyCorridorChestVisual.AssetDir, NJourneyCorridorChestVisual.RequiredTexturePaths,
            [
                ("corridor_floor_pool.png", 1320, 520),
                ("coffer_closed.png", 1218, 804),
                ("coffer_stroke.png", 1218, 804),
                ("coffer_base.png", 1218, 804),
                ("coffer_interior_cavity.png", 1218, 804),
                ("coffer_lid_closed.png", 1218, 804),
                ("coffer_lid_open.png", 1218, 804),
                ("coffer_shine.png", 1040, 680),
                ("astrolabe_dial.png", 220, 220),
                ("prop_amber_prism.png", 180, 220),
                ("prop_sapphire_pane.png", 170, 220),
                ("prop_gallery_bookmark.png", 140, 280),
            ]);
            Check(ResourceLoader.Exists(NJourneyCorridorChestVisual.ShaderPath), "Corridor shader exists in PCK");
            Check(ResourceLoader.Load<Shader>(NJourneyCorridorChestVisual.ShaderPath) != null, "Corridor shader loads cleanly");
            VerifySfxSet(ThingsSfx.JourneyCorridorChestAssetPaths, "corridor");

            // =========================================================================
            // 3. Build exact 1920x1080 vanilla treasure_room.tscn / chest.tscn frame
            // =========================================================================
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

            _overlay = new OverlayNode(() => _overlayMode) { Name = "LayoutOverlay", ZIndex = 100 };
            AddChild(_overlay);

            // =========================================================================
            // 4. Probe A: Railway Chest regression check (all states + Vulkan pixels)
            // =========================================================================
            var railVisual = new NJourneyRailChestVisual();
            _chestHost.AddChild(railVisual);
            railVisual.SetProcess(false); // must be AFTER AddChild!

            Check(railVisual.HasAllTexturesLoaded, "NJourneyRailChestVisual loaded all 15 textures");
            railVisual.ConfigureDeterminism(0x123456789ABCDEFUL, actFloor: 6, enableSfx: false);
            Check(railVisual.PostmarkCount == 1, $"Early railway floor postmarks == 1 (got {railVisual.PostmarkCount})");
            railVisual.ConfigureDeterminism(0x123456789ABCDEFUL, actFloor: 11, enableSfx: false);
            Check(railVisual.PostmarkCount == 2, $"Deep railway floor postmarks == 2 (got {railVisual.PostmarkCount})");

            await WaitFramesAsync(3);

            railVisual.SetStateForProbe(idleTime: 0.4f, hovered: false, opened: false, openElapsed: 0f, dimmed: false);
            Image railClosed = await CaptureAsync(railOutDir, "01_closed_idle.png");

            railVisual.SetStateForProbe(idleTime: 0.9f, hovered: true, opened: false, openElapsed: 0f, dimmed: false);
            Image railHover = await CaptureAsync(railOutDir, "02_hover_stroke.png");

            railVisual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 0.42f, dimmed: false);
            Image railBurst = await CaptureAsync(railOutDir, "06_open_burst_042.png");

            railVisual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 1.70f, dimmed: true, dimBlendOverride: 1f);
            Image railDimClean = await CaptureAsync(railOutDir, "08a_dimmed_clean.png");

            railVisual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 1.85f, dimmed: false, dimBlendOverride: 0f);
            Image railRestored = await CaptureAsync(railOutDir, "10_restored_open.png");

            VerifyCommonVulkanPixels("Rail", railClosed, railHover, railBurst, railDimClean, railRestored,
                baseDiffBox: (820, 1040, 620, 740),
                velvetBox: (700, 1240, 290, 480),
                minVelvetLum: 0.16f);

            if (renderRailAnim)
            {
                await RenderAnimationSequenceAsync(railVisual, Path.Combine(railOutDir, "anim"), 0x123456789ABCDEFUL, 11);
            }

            railVisual.QueueFree();
            await WaitFramesAsync(2);

            // =========================================================================
            // 5. Probe B: Corridor Square Chest full Vulkan verification + 20fps GIF
            // =========================================================================
            var corridorVisual = new NJourneyCorridorChestVisual();
            _chestHost.AddChild(corridorVisual);
            corridorVisual.SetProcess(false); // must be AFTER AddChild!

            Check(corridorVisual.HasAllTexturesLoaded, "NJourneyCorridorChestVisual loaded all 12 textures");
            corridorVisual.ConfigureDeterminism(0xC0441D04A5700L, actFloor: 7, enableSfx: false);

            await WaitFramesAsync(3);

            corridorVisual.SetStateForProbe(idleTime: 0.4f, hovered: false, opened: false, openElapsed: 0f, dimmed: false);
            float dialClosedDeg = corridorVisual.DialAngleDeg;
            Check(MathF.Abs(dialClosedDeg) < 5f, $"Corridor closed idle dial angle near 0 deg (got {dialClosedDeg:F1})");
            Image corClosed = await CaptureAsync(corridorOutDir, "01_closed_idle.png");

            corridorVisual.SetStateForProbe(idleTime: 0.9f, hovered: true, opened: false, openElapsed: 0f, dimmed: false);
            float dialHoverDeg = corridorVisual.DialAngleDeg;
            Check(dialHoverDeg is >= 18f and <= 30f, $"Corridor hover dial detent near +24 deg (got {dialHoverDeg:F1})");
            Image corHover = await CaptureAsync(corridorOutDir, "02_hover_stroke.png");

            corridorVisual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 0.105f, dimmed: false);
            _ = await CaptureAsync(corridorOutDir, "03_open_spin_010.png");

            corridorVisual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 0.200f, dimmed: false);
            _ = await CaptureAsync(corridorOutDir, "04_open_crack_020.png");

            corridorVisual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 0.300f, dimmed: false);
            _ = await CaptureAsync(corridorOutDir, "05_open_flip_030.png");

            corridorVisual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 0.440f, dimmed: false);
            Image corBurst = await CaptureAsync(corridorOutDir, "06_open_burst_044.png");

            corridorVisual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 0.880f, dimmed: false);
            _ = await CaptureAsync(corridorOutDir, "07_open_settle_088.png");

            corridorVisual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 1.75f, dimmed: true, dimBlendOverride: 1f);
            Image corDimClean = await CaptureAsync(corridorOutDir, "08a_dimmed_clean.png", overlayMode: 0);
            _ = await CaptureAsync(corridorOutDir, "08_dimmed_1p_guide.png", overlayMode: 1);
            _ = await CaptureAsync(corridorOutDir, "09_dimmed_4p_guide.png", overlayMode: 2);

            corridorVisual.SetStateForProbe(idleTime: 1.0f, hovered: false, opened: true, openElapsed: 1.90f, dimmed: false, dimBlendOverride: 0f);
            float dialOpenDeg = corridorVisual.DialAngleDeg;
            Check(dialOpenDeg is >= 140f and <= 170f, $"Corridor unlocked dial settled near +156 deg (got {dialOpenDeg:F1})");
            Image corRestored = await CaptureAsync(corridorOutDir, "10_restored_open.png", overlayMode: 0);

            // Base diff check over lower-right stained-glass lancet & wood panel away from spinning dial
            (int corStroke, float corBurstLum, float corBaseDiff, float corDimRatio) = VerifyCommonVulkanPixels(
                "Corridor", corClosed, corHover, corBurst, corDimClean, corRestored,
                baseDiffBox: (930, 1110, 665, 765),
                velvetBox: (780, 1260, 280, 480),
                minVelvetLum: 0.13f);

            if (renderCorridorAnim)
            {
                await RenderAnimationSequenceAsync(corridorVisual, Path.Combine(corridorOutDir, "anim"), 0xC0441D04A5700L, 7);
            }

            GD.Print($"[JourneyTreasureProbe] SUMMARY: assertions={_assertions}, failures={_failures.Count}, corridorStroke={corStroke}, corridorBurstSky={corBurstLum:F3}, corridorBaseDiff={corBaseDiff:F4}, corridorDimRatio={corDimRatio:F3}, dialDeg={dialClosedDeg:F1}->{dialHoverDeg:F1}->{dialOpenDeg:F1}");
            if (_failures.Count == 0)
            {
                GD.Print($"[JourneyTreasureProbe] PASS ({_assertions} assertions)");
                GetTree().Quit(0);
            }
            else
            {
                GD.PushError($"[JourneyTreasureProbe] FAIL ({_failures.Count}/{_assertions} failed)");
                GetTree().Quit(1);
            }
        }
        catch (Exception ex)
        {
            GD.PushError($"[JourneyTreasureProbe EXCEPTION] {ex}");
            GetTree().Quit(2);
        }
    }

    private void VerifyTextureSet(string assetDir, string[] requiredPaths, (string Name, int W, int H)[] expectedTex)
    {
        Check(requiredPaths.Length == expectedTex.Length,
            $"Expected {expectedTex.Length} required textures in {assetDir} (got {requiredPaths.Length})");
        foreach ((string name, int w, int h) in expectedTex)
        {
            string path = assetDir + name;
            Check(ResourceLoader.Exists(path), $"Texture exists in PCK: {path}");
            Texture2D? tex = ResourceLoader.Load<Texture2D>(path);
            Check(tex != null, $"Texture loads as Texture2D: {path}");
            if (tex != null)
            {
                Check(tex.GetWidth() == w && tex.GetHeight() == h,
                    $"Texture size {name}: expected {w}x{h}, got {tex.GetWidth()}x{tex.GetHeight()}");
            }
        }
    }

    private void VerifySfxSet(string[] assetPaths, string label)
    {
        Check(assetPaths.Length == 4, $"4 custom {label} chest SFX assets declared");
        foreach (string sfxPath in assetPaths)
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
    }

    private (int StrokeDelta, float BurstSkyLum, float BaseDiff, float DimRatio) VerifyCommonVulkanPixels(
        string label,
        Image imgClosed,
        Image imgHover,
        Image imgBurst,
        Image imgDimClean,
        Image imgRestored,
        (int X0, int X1, int Y0, int Y1) baseDiffBox,
        (int X0, int X1, int Y0, int Y1) velvetBox,
        float minVelvetLum)
    {
        (int X, int Y)[] corners = [(16, 16), (1904, 16), (16, 1064), (1904, 1064), (960, 14), (960, 1066)];
        foreach ((int cx, int cy) in corners)
        {
            Color c = imgClosed.GetPixel(cx, cy);
            Check(c.R < 0.01f && c.G < 0.01f && c.B < 0.01f,
                $"{label}: Outer void pixel ({cx},{cy}) must be pure black, got {c}");
        }

        int brightWhiteDelta = 0;
        for (int y = 300; y < 860; y += 2)
        {
            for (int x = 520; x < 1410; x += 2)
            {
                Color h = imgHover.GetPixel(x, y);
                Color c = imgClosed.GetPixel(x, y);
                if (h.R > 0.90f && h.G > 0.90f && h.B > 0.90f && (c.R < 0.35f && c.G < 0.35f && c.B < 0.35f))
                    brightWhiteDelta++;
            }
        }
        Check(brightWhiteDelta > 800, $"{label}: Hover white sticker stroke delta count > 800 (got {brightWhiteDelta})");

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
        Check(floorWhiteLeak == 0, $"{label}: Floor pool must have ZERO white hover stroke leak (got {floorWhiteLeak})");

        float burstSkyLum = MeanLum(imgBurst, 680, 1240, 140, 360);
        float closedSkyLum = MeanLum(imgClosed, 680, 1240, 140, 360);
        Check(burstSkyLum > closedSkyLum + 0.14f,
            $"{label}: Open burst bright above chest: closed={closedSkyLum:F3}, burst={burstSkyLum:F3}");

        float openVelvetLum = MeanLum(imgRestored, velvetBox.X0, velvetBox.X1, velvetBox.Y0, velvetBox.Y1);
        Check(openVelvetLum > minVelvetLum,
            $"{label}: Opened velvet interior readable: lum={openVelvetLum:F3} (min={minVelvetLum:F3})");

        float baseDiff = MeanRgbDiff(imgClosed, imgRestored, baseDiffBox.X0, baseDiffBox.X1, baseDiffBox.Y0, baseDiffBox.Y1);
        Check(baseDiff < 0.055f, $"{label}: Lower box stays pixel-locked closed->open: diff={baseDiff:F4}");

        float restoredLum = MeanLum(imgRestored, 560, 1380, 260, 860);
        float dimmedLum = MeanLum(imgDimClean, 560, 1380, 260, 860);
        float dimRatio = dimmedLum / MathF.Max(0.001f, restoredLum);
        Check(dimRatio is >= 0.44f and <= 0.62f,
            $"{label}: AnimOut dimming ratio within [0.44..0.62]: got {dimRatio:F3} (dim={dimmedLum:F3}, full={restoredLum:F3})");

        return (brightWhiteDelta, burstSkyLum, baseDiff, dimRatio);
    }

    private async Task RenderAnimationSequenceAsync(IJourneyTreasureChestVisual visual, string animDir, ulong seedHash, int actFloor)
    {
        Directory.CreateDirectory(animDir);
        _overlayMode = 0;
        _overlay?.QueueRedraw();
        visual.ConfigureDeterminism(seedHash, actFloor, enableSfx: false);
        visual.ResetToClosed();

        const float frameDt = 0.05f; // 20 fps
        const int totalFrames = 76;  // 3.80 s: idle(0.55s) -> hover(0.50s) -> open burst & settle(2.75s)
        for (int f = 0; f < totalFrames; f++)
        {
            if (f == 11) // t = 0.55s: hover mouse enter
                visual.SetHovered(true);
            else if (f == 21) // t = 1.05s: click release -> open chest!
                visual.PlayOpenSequence(playSfx: false);

            for (int s = 0; s < 6; s++)
                visual.Step(frameDt / 6f);

            await WaitFramesAsync(1);
            Image frameImg = GetViewport().GetTexture().GetImage();
            frameImg.Resize(960, 540, Image.Interpolation.Bilinear);
            string fp = Path.Combine(animDir, $"f_{f:D3}.png");
            Error ferr = frameImg.SavePng(fp);
            Check(ferr == Error.Ok, $"Save anim frame {f:D3}: {ferr}");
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
