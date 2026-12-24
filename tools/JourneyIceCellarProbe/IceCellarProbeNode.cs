using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using STS2_Things.Audio;
using STS2_Things.Hooks;
using STS2_Things.Visuals;

namespace JourneyIceCellarProbe;

public partial class IceCellarProbeNode : Control
{
    private int _assertions;
    private readonly List<string> _failures = [];

    private OverlayNode? _overlay;
    private int _overlayMode; // 0 = none, 1 = room 4P/Merchant/Proceed guides, 2 = shop v115 slot guides
    private TopRightDeckFlyShowcaseNode? _deckFlyShowcase;

    private readonly List<MockFrozenSlot> _mockSlots = [];

    private sealed class MockFrozenSlot
    {
        public required Control Root;
        public required NJourneyRailFrozenSlotVisual FrozenVisual;
        public required Vector2 BasePosInSlotsContainer;
        public Vector2 ScreenCenter => BasePosInSlotsContainer + new Vector2(118f, 80f);
    }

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
            GD.PushError($"[IceCellarProbe FAIL] {message}");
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
            string outDir = GetArg("--out", @"d:\Things\Things-Workspace\STS2_Things\tmp\ice_cellar_probe");
            bool renderAnim = GetArg("--anim", "1") == "1";

            Directory.CreateDirectory(outDir);
            string animDir = Path.Combine(outDir, "anim");
            if (renderAnim)
                Directory.CreateDirectory(animDir);

            Check(File.Exists(pckPath), $"PCK must exist at {pckPath}");
            bool mounted = ProjectSettings.LoadResourcePack(pckPath, replaceFiles: false);
            Check(mounted, $"Failed to mount PCK {pckPath}");

            // =========================================================================
            // 1. Verify dual-route selection truth table (Railway -> IceCellar; Corridor/pre-split -> CorridorSkybridge; non-Journey -> Vanilla!)
            // =========================================================================
            Check(JourneyRailIceCellarMerchantPatch.ResolveMerchantSkin(true, true, 3, 3) == JourneyMerchantShopSkin.RailwayIceCellar, "Journey rail row==StartRow -> RailwayIceCellar");
            Check(JourneyRailIceCellarMerchantPatch.ResolveMerchantSkin(true, true, 8, 3) == JourneyMerchantShopSkin.RailwayIceCellar, "Journey mid-act rail shop -> RailwayIceCellar");
            Check(JourneyRailIceCellarMerchantPatch.ResolveMerchantSkin(true, true, 2, 3) == JourneyMerchantShopSkin.CorridorSkybridge, "Journey pre-split row < StartRow -> CorridorSkybridge");
            Check(JourneyRailIceCellarMerchantPatch.ResolveMerchantSkin(true, false, 8, 3) == JourneyMerchantShopSkin.CorridorSkybridge, "Journey Corridor shop -> CorridorSkybridge");
            Check(JourneyRailIceCellarMerchantPatch.ResolveMerchantSkin(false, true, 8, 3) == JourneyMerchantShopSkin.Vanilla, "Non-Journey act rail=true -> Vanilla");
            Check(JourneyRailIceCellarMerchantPatch.ResolveMerchantSkin(false, false, 8, 3) == JourneyMerchantShopSkin.Vanilla, "Non-Journey act rail=false -> Vanilla");
            Check(JourneyRailIceCellarMerchantPatch.ResolveMerchantSkin(null) == JourneyMerchantShopSkin.Vanilla, "Null run state -> Vanilla");

            Check(JourneyRailIceCellarMerchantPatch.ShouldUseRailIceCellarSkin(true, true, 6, 3), "Bool helper railway -> true");
            Check(!JourneyRailIceCellarMerchantPatch.ShouldUseRailIceCellarSkin(true, false, 6, 3), "Bool helper corridor -> false");
            Check(!JourneyRailIceCellarMerchantPatch.ShouldUseRailIceCellarSkin(null), "Bool helper null -> false");
            Check(JourneyRailIceCellarMerchantPatch.ShouldUseCorridorSkybridgeSkin(true, false, 6, 3), "Corridor helper corridor -> true");
            Check(JourneyRailIceCellarMerchantPatch.ShouldUseCorridorSkybridgeSkin(true, true, 2, 3), "Corridor helper pre-split -> true");
            Check(!JourneyRailIceCellarMerchantPatch.ShouldUseCorridorSkybridgeSkin(true, true, 6, 3), "Corridor helper railway -> false");
            Check(!JourneyRailIceCellarMerchantPatch.ShouldUseCorridorSkybridgeSkin(null), "Corridor helper null -> false");

            // =========================================================================
            // 2. Verify all 21 runtime assets: 11 bespoke Ice Cellar PNGs (incl. 2 seamless 3072x384 window vistas) + 3 shaders + 7 QOA SFX
            // =========================================================================
            Check(JourneyRailIceCellarMerchantPatch.PreloadAssetPaths.Length == 21,
                $"Expected 21 preloaded Ice Cellar assets (got {JourneyRailIceCellarMerchantPatch.PreloadAssetPaths.Length})");

            (string Path, int W, int H)[] expectedTex =
            [
                (NJourneyRailIceCellarRoomVisual.BgTexturePath, 2560, 1200),
                (NJourneyRailIceCellarRoomVisual.WindowVistaFarPath, 3840, 480),
                (NJourneyRailIceCellarRoomVisual.WindowVistaNearPath, 3072, 480),
                (NJourneyRailIceCellarShopVisual.ShopRugPath, 1920, 1075),
                (NJourneyRailFrozenSlotVisual.CardVeilPaths[0], 344, 462),
                (NJourneyRailFrozenSlotVisual.CardVeilPaths[1], 344, 462),
                (NJourneyRailFrozenSlotVisual.CardVeilPaths[2], 344, 462),
                (NJourneyRailFrozenSlotVisual.ItemVeilPaths[0], 210, 210),
                (NJourneyRailFrozenSlotVisual.ItemVeilPaths[1], 210, 210),
                (NJourneyRailFrozenSlotVisual.CardBackPath, 344, 462),
                (NJourneyRailFrozenSlotVisual.ItemBackPath, 210, 210),
            ];
            foreach ((string path, int w, int h) in expectedTex)
            {
                Check(ResourceLoader.Exists(path), $"Texture exists in PCK: {path}");
                Texture2D? tex = ResourceLoader.Load<Texture2D>(path);
                Check(tex != null, $"Texture loads as Texture2D: {path}");
                if (tex != null)
                {
                    Check(tex.GetWidth() == w && tex.GetHeight() == h,
                        $"Texture size {path}: expected {w}x{h}, got {tex.GetWidth()}x{tex.GetHeight()}");
                }
            }

            foreach (string shPath in new[] { NJourneyRailIceCellarRoomVisual.BgShaderPath, NJourneyRailIceCellarRoomVisual.WindowSnowShaderPath, NJourneyRailIceCellarShopVisual.RugShaderPath })
            {
                Check(ResourceLoader.Exists(shPath), $"Shader exists in PCK: {shPath}");
                Check(ResourceLoader.Load<Shader>(shPath) != null, $"Shader loads cleanly: {shPath}");
            }

            Check(ThingsSfx.JourneyRailIceCellarSfxAssetPaths.Length == 7, "7 Ice Cellar SFX declared");
            foreach (string sfxPath in ThingsSfx.JourneyRailIceCellarSfxAssetPaths)
            {
                Check(ResourceLoader.Exists(sfxPath), $"SFX exists in PCK: {sfxPath}");
                AudioStreamWav? wav = ResourceLoader.Load<AudioStreamWav>(sfxPath);
                Check(wav != null, $"SFX loads as AudioStreamWav: {sfxPath}");
                if (wav != null)
                {
                    bool isAmbience = sfxPath.Contains("ambience", StringComparison.Ordinal);
                    Check(wav.MixRate == 44100, $"SFX 44100Hz: {sfxPath}");
                    Check(wav.Stereo, $"SFX stereo: {sfxPath}");
                    Check(wav.Format == AudioStreamWav.FormatEnum.Qoa, $"SFX QOA format: {sfxPath}");
                    if (isAmbience)
                    {
                        Check(wav.LoopMode == AudioStreamWav.LoopModeEnum.Forward, $"Ambience loop forward: {sfxPath}");
                        Check(wav.GetLength() is >= 9.5 and <= 10.5, $"Ambience ~10s length: {wav.GetLength():F2}s");
                    }
                    else
                    {
                        Check(wav.LoopMode == AudioStreamWav.LoopModeEnum.Disabled, $"One-shot loop disabled: {sfxPath}");
                        Check(wav.GetLength() is >= 0.30 and <= 0.85, $"One-shot length reasonable: {wav.GetLength():F2}s");
                    }
                }
            }

            // =========================================================================
            // 3. Build EXACT vanilla merchant_room.tscn + merchant_inventory.tscn tree
            //    + 14 Frozen-In-Ice Shop Goods using real packed STS2_Things card/relic/potion PNGs
            // =========================================================================
            var sceneContainer = new Control
            {
                Name = "SceneContainer",
                Position = Vector2.Zero,
                Size = new Vector2(1920, 1080),
            };
            AddChild(sceneContainer);

            var bgContainer = new Control
            {
                Name = "BgContainer",
                Position = new Vector2(-10f, 20f),
                Size = new Vector2(2560f, 1200f),
                Scale = new Vector2(1.01f, 1.01f),
            };
            sceneContainer.AddChild(bgContainer);

            var roomVisual = new NJourneyRailIceCellarRoomVisual();
            bgContainer.AddChild(roomVisual);
            roomVisual.SetProcess(false);
            roomVisual.ConfigureDeterminism(0x1CE0CA44UL, enableAudio: false);
            Check(roomVisual.HasAllAssetsLoaded, "NJourneyRailIceCellarRoomVisual loaded BG & shader");

            var inventoryRoot = new Control
            {
                Name = "Inventory",
                Position = Vector2.Zero,
                Size = new Vector2(1920, 1080),
            };
            AddChild(inventoryRoot);

            var backstop = new ColorRect
            {
                Name = "Backstop",
                Position = Vector2.Zero,
                Size = new Vector2(1920, 1080),
                Color = Colors.Black,
                Modulate = new Color(1f, 1f, 1f, 0f),
            };
            inventoryRoot.AddChild(backstop);

            var shopVisual = new NJourneyRailIceCellarShopVisual();
            inventoryRoot.AddChild(shopVisual);
            shopVisual.SetProcess(false);

            var slotsRug = new TextureRect
            {
                Name = "SlotsContainer",
                Position = new Vector2(118f, -1000f),
                Size = new Vector2(1747f, 978f),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            };
            inventoryRoot.AddChild(slotsRug);

            shopVisual.BindInventoryNodes(backstop, slotsRug, roomVisual, 0x1CE05409UL, enableSfx: false);
            Check(shopVisual.HasAllAssetsLoaded, "NJourneyRailIceCellarShopVisual loaded ice-pit tray, shader & 4 frozen block PNGs");
            Check(slotsRug.Texture != null, "SlotsContainer received ice_cellar_rug.png texture");
            Check(slotsRug.Material is ShaderMaterial, "SlotsContainer received frost shader material");

            PopulateMockFrozenShopSlots(slotsRug);
            Check(_mockSlots.Count == 14, $"Mounted all 14 frozen shop slots (got {_mockSlots.Count})");

            // Top-right Deck pile badge + vanilla-accurate NCardFlyVfx Bezier curve + trail renderer for 2-beat purchase showcase!
            Texture2D? reuseArt = ResourceLoader.Exists("res://images/packed/card_portraits/defect/things_reuse.png")
                ? ResourceLoader.Load<Texture2D>("res://images/packed/card_portraits/defect/things_reuse.png")
                : null;
            _deckFlyShowcase = new TopRightDeckFlyShowcaseNode(reuseArt)
            {
                Name = "TopRightDeckFlyShowcase",
                ZIndex = 40,
            };
            AddChild(_deckFlyShowcase);

            _overlay = new OverlayNode(() => _overlayMode) { Name = "GuidesOverlay", ZIndex = 100 };
            AddChild(_overlay);

            await WaitFramesAsync(3);

            // =========================================================================
            // 4. Capture 6 static 1920x1080 Vulkan Forward+ verification frames
            // =========================================================================
            roomVisual.SetStateForProbe(timeSec: 1.2f);
            backstop.Modulate = new Color(1f, 1f, 1f, 0f);
            slotsRug.Position = new Vector2(118f, -1000f);
            shopVisual.SetStateForProbe(timeSec: 1.2f, backdropVis: 0f);
            _deckFlyShowcase.SetState(visible: false, startPos: _mockSlots[2].ScreenCenter, elapsedSincePurchase: -1f);

            Image imgRoomClean = await CaptureAsync(outDir, "01_carriage_room_clean.png", overlayMode: 0);
            _ = await CaptureAsync(outDir, "02_carriage_room_guides.png", overlayMode: 1);

            // Second carriage timestamp (t = 4.6s) to quantitatively prove the bespoke 3072x384 glacial vistas & sparse trackside landmarks visibly scroll across all 5 windows
            roomVisual.SetStateForProbe(timeSec: 4.6f);
            Image imgRoomScrolled = await CaptureAsync(outDir, "01b_carriage_room_scrolled.png", overlayMode: 0);
            roomVisual.SetStateForProbe(timeSec: 1.2f);

            // Mid-opening transition frame
            backstop.Modulate = new Color(1f, 1f, 1f, 0.44f);
            slotsRug.Position = new Vector2(118f, -260f);
            shopVisual.SetStateForProbe(timeSec: 2.0f, backdropVis: 0.55f, rugGlintPos: 0.28f);
            _deckFlyShowcase.SetState(visible: true, startPos: _mockSlots[2].ScreenCenter, elapsedSincePurchase: -1f);
            _ = await CaptureAsync(outDir, "03_shop_pit_opening_mid.png", overlayMode: 0);

            // Fully open Sapphire Ice-Cellar Pit with ALL 14 frozen goods intact!
            backstop.Modulate = new Color(1f, 1f, 1f, 0.80f);
            slotsRug.Position = new Vector2(118f, 80f);
            shopVisual.ClearShatterParticles();
            ResetMockSlots(1.8f);
            shopVisual.SetStateForProbe(timeSec: 2.6f, backdropVis: 1.0f, rugGlintPos: 0.58f);
            _deckFlyShowcase.SetState(visible: true, startPos: _mockSlots[2].ScreenCenter, elapsedSincePurchase: -1f);
            Image imgShopClean = await CaptureAsync(outDir, "04_shop_pit_open_clean.png", overlayMode: 0);

            // Interactive showcase: Card #1 (BLIGHT) hovered (scaled 0.80 + glowing frost hairline cracks)
            // + Card #2 (REUSE) ice veil MID-SHATTER while the freed card arcs along vanilla NCardFlyVfx Bezier to Top-Right Deck!
            _mockSlots[1].Root.Scale = Vector2.One * 0.80f;
            _mockSlots[1].Root.ZIndex = 12;
            _mockSlots[1].FrozenVisual.SetStateForProbe(timeSec: 2.9f, hoverWeight: 1.0f);
            _mockSlots[2].Root.Visible = false;
            shopVisual.TriggerShatterForProbe(_mockSlots[2].ScreenCenter, isLarge: true, elapsedSec: 0.34f);
            _deckFlyShowcase.SetState(visible: true, startPos: _mockSlots[2].ScreenCenter, elapsedSincePurchase: 0.48f);
            Check(shopVisual.ActiveShatterShardCount >= 16,
                $"Shatter burst spawns active faceted ice shards (got {shopVisual.ActiveShatterShardCount})");
            Image imgShatter = await CaptureAsync(outDir, "05_shop_pit_hover_and_shatter.png", overlayMode: 0);

            // Restore clean slots for exact v115 slot alignment overlay capture
            shopVisual.ClearShatterParticles();
            ResetMockSlots(2.6f);
            _deckFlyShowcase.SetState(visible: true, startPos: _mockSlots[2].ScreenCenter, elapsedSincePurchase: -1f);
            _ = await CaptureAsync(outDir, "06_shop_pit_open_slots_guide.png", overlayMode: 2);

            // =========================================================================
            // 5. Quantitative Vulkan pixel assertions
            // =========================================================================
            float roomLum = MeanLum(imgRoomClean, 0, 1920, 0, 1080);
            Check(roomLum is >= 0.08f and <= 0.28f,
                $"Carriage room theatrical dark luminance in [0.08..0.28]: got {roomLum:F3}");

            // Relocated floor ice-pit center around (924, 790) must glow cool glacial cyan (B > R)
            (float pitR, float pitG, float pitB) = MeanRgb(imgRoomClean, 855, 995, 755, 825);
            Check(pitB > pitR + 0.04f && pitB > 0.24f,
                $"Carriage floor ice-pit glows cool cyan: RGB=({pitR:F3},{pitG:F3},{pitB:F3})");

            // Open shop pit calm velvety sapphire floor bed between card row 1 and row 2 (x=720..1200, y=535..605)
            float bedLum = MeanLum(imgShopClean, 720, 1200, 535, 605);
            Check(bedLum is >= 0.10f and <= 0.40f,
                $"Ice-pit recessed sapphire floor bed readability lum in [0.10..0.40]: got {bedLum:F3}");

            // Outer darkened backstop margin must clearly separate from the pit collar
            float outerLum = MeanLum(imgShopClean, 8, 76, 120, 920);
            Check(outerLum < 0.14f, $"Outer chilled carriage backstop stays dark & calm: lum={outerLum:F3}");

            // Window exterior bespoke alpine panorama motion assertion across all 5 arched windows
            (int X0, int X1)[] windowSpans = [(315, 446), (602, 734), (892, 1026), (1184, 1315), (1472, 1602)];
            float windowMotionSum = 0f;
            foreach ((int wx0, int wx1) in windowSpans)
            {
                float d = MeanAbsDiff(imgRoomClean, imgRoomScrolled, wx0, wx1, 256, 430);
                Check(d > 0.025f, $"Window [{wx0}..{wx1}] bespoke winter panorama visibly scrolls between t=1.2s and t=4.6s (diff={d:F4})");
                windowMotionSum += d;
            }
            float windowMotionMean = windowMotionSum / windowSpans.Length;
            Check(windowMotionMean > 0.045f, $"Mean 5-window winter panorama parallax diff > 0.045 (got {windowMotionMean:F4})");

            float woodStaticDiff = MeanAbsDiff(imgRoomClean, imgRoomScrolled, 50, 240, 480, 720);
            Check(woodStaticDiff < 0.030f, $"Carriage wooden wall outside windows remains steady while snow scrolls (diff={woodStaticDiff:F4})");

            // Shatter frame must visibly differ from intact frame around shattered card #2
            float shatterDiff = MeanAbsDiff(imgShopClean, imgShatter, 820, 1100, 220, 540);
            Check(shatterDiff > 0.045f,
                $"Mid-shatter burst clearly modifies card #2 region vs intact frame (diff={shatterDiff:F4})");

            // Zero bright chroma green leaks anywhere across the ice-pit tray, all 7 delicate crystal-ice veils & both 3072x384 window vistas!
            int greenLeaks = 0;
            List<string> rgbaCheckPaths =
            [
                NJourneyRailIceCellarShopVisual.ShopRugPath,
                NJourneyRailIceCellarRoomVisual.WindowVistaFarPath,
                NJourneyRailIceCellarRoomVisual.WindowVistaNearPath,
                .. NJourneyRailFrozenSlotVisual.AllVeilTexturePaths,
            ];
            foreach (string texPath in rgbaCheckPaths)
            {
                Image? texImg = ResourceLoader.Load<Texture2D>(texPath)?.GetImage();
                if (texImg != null)
                    greenLeaks += CountBrightChromaGreen(texImg);
            }
            Check(greenLeaks == 0, $"Ice-pit tray, both 3072x384 window vistas & all 7 crystal-ice veil RGBA textures must have ZERO chroma green leaks (got {greenLeaks})");

            // =========================================================================
            // 6. Render smooth 120-frame 20fps seamless loop animation (6.00s)
            //    1.60s Moving Snowy Windows in Carriage Room -> Ice-Pit Opens -> Hover Cracks
            //    -> Beat 1: Ice Shatters + Freed Card Pop -> Beat 2: Vanilla NCardFlyVfx Arc to Top-Right Deck -> Close
            // =========================================================================
            if (renderAnim)
            {
                _overlayMode = 0;
                _overlay.QueueRedraw();
                const float dt = 0.05f; // 20fps
                const int totalFrames = 120;

                for (int f = 0; f < totalFrames; f++)
                {
                    float t = f * dt;
                    float openVis;
                    float rugY;

                    if (f < 32) // 0.00..1.60s: Live Refrigerated Carriage Room with 5 scrolling snowy parallax windows!
                    {
                        openVis = 0f;
                        rugY = -1000f;
                    }
                    else if (f < 46) // 1.60..2.30s: Quint Out open of Sapphire Ice-Cellar Pit
                    {
                        float p = (f - 32) / 14f;
                        float easeRug = 1f - MathF.Pow(1f - p, 5f);
                        float easeBg = 0.5f - 0.5f * Mathf.Cos(p * Mathf.Pi);
                        openVis = easeBg;
                        rugY = Mathf.Lerp(-1000f, 80f, easeRug);
                    }
                    else if (f < 104) // 2.30..5.20s: Open Pit -> Hover Cracks -> Ice Shatter -> Fly to Top-Right Deck!
                    {
                        openVis = 1f;
                        rugY = 80f;
                    }
                    else // 5.20..6.00s: Cubic Out close back into Carriage Room
                    {
                        float p = (f - 104) / 16f;
                        float easeRug = 1f - MathF.Pow(1f - p, 3f);
                        float easeBg = 0.5f - 0.5f * Mathf.Cos(p * Mathf.Pi);
                        openVis = 1f - easeBg;
                        rugY = Mathf.Lerp(80f, -1000f, easeRug);
                    }

                    backstop.Modulate = new Color(1f, 1f, 1f, openVis * 0.80f);
                    slotsRug.Position = new Vector2(118f, rugY);

                    ResetMockSlots(t);
                    float deckElapsed = -1f;
                    if (f is >= 48 and < 60) // Hover Card #2 (REUSE): zoom + glowing hairline frost cracks
                    {
                        float hp = Mathf.Clamp((f - 48) / 5f, 0f, 1f);
                        float eased = 1f - (1f - hp) * (1f - hp);
                        _mockSlots[2].Root.Scale = Vector2.One * Mathf.Lerp(0.65f, 0.80f, eased);
                        _mockSlots[2].Root.ZIndex = 12;
                        _mockSlots[2].FrozenVisual.SetStateForProbe(t, hoverWeight: eased);
                        shopVisual.ClearShatterParticles();
                    }
                    else if (f >= 60) // Purchase at f=60: Beat 1 (0..0.22s) Ice Shatters + Card Pops; Beat 2 (0.22..0.92s) Flies to Top-Right Deck!
                    {
                        _mockSlots[2].Root.Visible = false;
                        deckElapsed = (f - 60) * dt;
                        if (deckElapsed < 0.82f)
                            shopVisual.TriggerShatterForProbe(_mockSlots[2].ScreenCenter, isLarge: true, elapsedSec: deckElapsed);
                        else
                            shopVisual.ClearShatterParticles();
                    }
                    else
                    {
                        shopVisual.ClearShatterParticles();
                    }

                    _deckFlyShowcase.SetState(visible: openVis > 0.15f, startPos: _mockSlots[2].ScreenCenter, elapsedSincePurchase: deckElapsed);

                    float glintPos = f is >= 44 and <= 68
                        ? Mathf.Lerp(-0.35f, 1.85f, (f - 44) / 24f)
                        : -1.2f;

                    roomVisual.SetStateForProbe(t);
                    shopVisual.SetStateForProbe(t, openVis, glintPos);

                    await WaitFramesAsync(1);
                    Image frameImg = GetViewport().GetTexture().GetImage();
                    frameImg.Resize(960, 540, Image.Interpolation.Bilinear);
                    string fp = Path.Combine(animDir, $"f_{f:D3}.png");
                    Error ferr = frameImg.SavePng(fp);
                    Check(ferr == Error.Ok, $"Save anim frame {f:D3}: {ferr}");
                }
            }

            GD.Print($"[IceCellarProbe] SUMMARY: assertions={_assertions}, failures={_failures.Count}, roomLum={roomLum:F3}, winMotion={windowMotionMean:F4}, woodStatic={woodStaticDiff:F4}, pitRGB=({pitR:F2},{pitG:F2},{pitB:F2}), bedLum={bedLum:F3}, outerLum={outerLum:F3}, shatterDiff={shatterDiff:F4}, greenLeaks={greenLeaks}");
            if (_failures.Count == 0)
            {
                GD.Print($"[IceCellarProbe] PASS ({_assertions} assertions)");
                GetTree().Quit(0);
            }
            else
            {
                GD.PushError($"[IceCellarProbe] FAIL ({_failures.Count}/{_assertions} failed)");
                GetTree().Quit(1);
            }
        }
        catch (Exception ex)
        {
            GD.PushError($"[IceCellarProbe EXCEPTION] {ex}");
            GetTree().Quit(2);
        }
    }

    private void PopulateMockFrozenShopSlots(Control slotsContainer)
    {
        (string ArtPath, string Name, int Cost, int Gold, Color FrameCol, bool OnSale)[] cards =
        [
            ("res://images/packed/card_portraits/ironclad/things_collision.png", "COLLISION", 2, 75, new Color(0.46f, 0.16f, 0.14f), false),
            ("res://images/packed/card_portraits/silent/things_soulfysh_disease.png", "BLIGHT", 1, 48, new Color(0.16f, 0.36f, 0.24f), true),
            ("res://images/packed/card_portraits/defect/things_reuse.png", "REUSE", 1, 68, new Color(0.16f, 0.30f, 0.48f), false),
            ("res://images/packed/card_portraits/necrobinder/things_soul_plunder.png", "PLUNDER", 2, 95, new Color(0.38f, 0.18f, 0.42f), false),
            ("res://images/packed/card_portraits/defect/things_gene_reprogramming.png", "RECODE", 1, 145, new Color(0.18f, 0.32f, 0.50f), false),
            ("res://images/packed/card_portraits/necrobinder/things_pamper.png", "PAMPER", 0, 82, new Color(0.32f, 0.32f, 0.35f), false),
            ("res://images/packed/card_portraits/quest/things_bounty_notice.png", "BOUNTY", 1, 112, new Color(0.34f, 0.33f, 0.36f), false),
        ];

        Vector2[] cardCenters =
        [
            new(450 - 13, 383), new(450 + 250, 383), new(450 + 511, 383), new(450 + 770, 383), new(450 + 1036, 383),
            new(467 - 13, 756), new(467 + 261, 756),
        ];

        for (int i = 0; i < cards.Length; i++)
        {
            var c = cards[i];
            Vector2 localPos = cardCenters[i] - new Vector2(118f, 80f);
            var slot = new Control
            {
                Name = $"MockCard_{i}",
                Position = localPos,
                Scale = Vector2.One * 0.65f,
            };
            slotsContainer.AddChild(slot);

            Texture2D? artTex = ResourceLoader.Exists(c.ArtPath) ? ResourceLoader.Load<Texture2D>(c.ArtPath) : null;
            var cardVisual = new MockCardNode(artTex, c.Name, c.Cost, c.FrameCol) { Name = "CardHolder" };
            slot.AddChild(cardVisual);

            var frozen = NJourneyRailFrozenSlotVisual.AttachToMockContainer(
                slot,
                cardVisual,
                JourneyFrozenSlotKind.Card,
                variantIndex: i % 3,
                new Vector2(0f, -2f),
                new Vector2(1.00f, 1.00f),
                flipH: false,
                rotDeg: (i % 3 - 1) * 0.65f,
                phase: i * 0.85f);

            var priceNode = new MockPriceBadgeNode(c.Gold, new Vector2(0f, 246f), c.OnSale) { Name = "Cost" };
            slot.AddChild(priceNode);

            _mockSlots.Add(new MockFrozenSlot { Root = slot, FrozenVisual = frozen, BasePosInSlotsContainer = localPos });
        }

        string[] relicPaths =
        [
            "res://images/relics/things_chilled_wax_parcel_packed.png",
            "res://images/relics/things_amber_comb_core_packed.png",
            "res://images/relics/things_bottled_echo_packed.png",
        ];
        int[] relicPrices = [165, 245, 198];
        for (int i = 0; i < 3; i++)
        {
            Vector2 localPos = new Vector2(957 + i * 150, 683) - new Vector2(118f, 80f);
            var slot = new Control { Name = $"MockRelic_{i}", Position = localPos, Scale = Vector2.One * 0.65f };
            slotsContainer.AddChild(slot);

            Texture2D? rTex = ResourceLoader.Exists(relicPaths[i]) ? ResourceLoader.Load<Texture2D>(relicPaths[i]) : null;
            var relicVisual = new MockIconItemNode(rTex, 134f, new Vector2(0f, -14f), new Color(0.88f, 0.66f, 0.25f)) { Name = "RelicHolder" };
            slot.AddChild(relicVisual);

            var frozen = NJourneyRailFrozenSlotVisual.AttachToMockContainer(
                slot,
                relicVisual,
                JourneyFrozenSlotKind.Relic,
                variantIndex: i & 1,
                new Vector2(0f, -14f),
                new Vector2(0.94f, 0.94f),
                flipH: (i == 2),
                rotDeg: (i - 1) * 3.5f,
                phase: 2.1f + i * 0.9f);

            slot.AddChild(new MockPriceBadgeNode(relicPrices[i], new Vector2(0f, 82f), false) { Name = "Cost" });
            _mockSlots.Add(new MockFrozenSlot { Root = slot, FrozenVisual = frozen, BasePosInSlotsContainer = localPos });
        }

        string[] potionPaths =
        [
            "res://images/potions/things_vitreous_serum_packed.png",
            "res://images/potions/things_venom_catalyst_packed.png",
            "res://images/potions/things_tetra_core_plasma_packed.png",
        ];
        int[] potionPrices = [52, 74, 102];
        for (int i = 0; i < 3; i++)
        {
            Vector2 localPos = new Vector2(957 + i * 150, 827) - new Vector2(118f, 80f);
            var slot = new Control { Name = $"MockPotion_{i}", Position = localPos, Scale = Vector2.One * 0.65f };
            slotsContainer.AddChild(slot);

            Texture2D? pTex = ResourceLoader.Exists(potionPaths[i]) ? ResourceLoader.Load<Texture2D>(potionPaths[i]) : null;
            var potionVisual = new MockIconItemNode(pTex, 108f, new Vector2(0f, -5f), new Color(0.45f, 0.82f, 0.72f)) { Name = "PotionHolder" };
            slot.AddChild(potionVisual);

            var frozen = NJourneyRailFrozenSlotVisual.AttachToMockContainer(
                slot,
                potionVisual,
                JourneyFrozenSlotKind.Potion,
                variantIndex: (i + 1) & 1,
                new Vector2(0f, -5f),
                new Vector2(0.76f, 0.76f),
                flipH: (i == 1),
                rotDeg: (1 - i) * 4.2f,
                phase: 4.0f + i * 0.7f);

            slot.AddChild(new MockPriceBadgeNode(potionPrices[i], new Vector2(0f, 76f), false) { Name = "Cost" });
            _mockSlots.Add(new MockFrozenSlot { Root = slot, FrozenVisual = frozen, BasePosInSlotsContainer = localPos });
        }

        // Card Removal service frozen in an ice block at (1469, 710)
        Vector2 remPos = new Vector2(1469, 710) - new Vector2(118f, 80f);
        var remSlot = new Control { Name = "MockCardRemoval", Position = remPos, Scale = Vector2.One * 0.65f };
        slotsContainer.AddChild(remSlot);

        var remVisual = new MockCardRemovalNode { Name = "Visual" };
        remSlot.AddChild(remVisual);
        var remFrozen = NJourneyRailFrozenSlotVisual.AttachToMockContainer(
            remSlot,
            remVisual,
            JourneyFrozenSlotKind.CardRemoval,
            variantIndex: 0,
            new Vector2(1.5f, -2.0f),
            new Vector2(0.84f, 0.76f),
            flipH: false,
            rotDeg: -0.7f,
            phase: 5.2f);
        remSlot.AddChild(new MockPriceBadgeNode(75, new Vector2(0f, 204f), false) { Name = "Cost" });
        _mockSlots.Add(new MockFrozenSlot { Root = remSlot, FrozenVisual = remFrozen, BasePosInSlotsContainer = remPos });
    }

    private void ResetMockSlots(float timeSec)
    {
        for (int i = 0; i < _mockSlots.Count; i++)
        {
            _mockSlots[i].Root.Visible = true;
            _mockSlots[i].Root.Scale = Vector2.One * 0.65f;
            _mockSlots[i].Root.ZIndex = 0;
            _mockSlots[i].FrozenVisual.SetStateForProbe(timeSec, hoverWeight: 0f, visible: true);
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

    private static (float R, float G, float B) MeanRgb(Image img, int x0, int x1, int y0, int y1)
    {
        double sr = 0, sg = 0, sb = 0;
        int cnt = 0;
        for (int y = y0; y < y1; y += 3)
        {
            for (int x = x0; x < x1; x += 3)
            {
                Color c = img.GetPixel(x, y);
                sr += c.R;
                sg += c.G;
                sb += c.B;
                cnt++;
            }
        }
        return cnt > 0 ? ((float)(sr / cnt), (float)(sg / cnt), (float)(sb / cnt)) : (0f, 0f, 0f);
    }

    private static float MeanAbsDiff(Image a, Image b, int x0, int x1, int y0, int y1)
    {
        double sum = 0;
        int cnt = 0;
        for (int y = y0; y < y1; y += 3)
        {
            for (int x = x0; x < x1; x += 3)
            {
                Color ca = a.GetPixel(x, y);
                Color cb = b.GetPixel(x, y);
                sum += (MathF.Abs(ca.R - cb.R) + MathF.Abs(ca.G - cb.G) + MathF.Abs(ca.B - cb.B)) / 3f;
                cnt++;
            }
        }
        return cnt > 0 ? (float)(sum / cnt) : 0f;
    }

    private static int CountBrightChromaGreen(Image img)
    {
        int cnt = 0;
        for (int y = 0; y < img.GetHeight(); y += 2)
        {
            for (int x = 0; x < img.GetWidth(); x += 2)
            {
                Color c = img.GetPixel(x, y);
                if (c.A > 0.12f && c.G > 0.62f && (c.G - c.R) > 0.22f && (c.G - c.B) > 0.22f)
                    cnt++;
            }
        }
        return cnt;
    }

    internal sealed partial class MockCardNode : Node2D
    {
        private readonly Texture2D? _art;
        private readonly string _title;
        private readonly int _energy;
        private readonly Color _frame;

        public MockCardNode() { _title = ""; _frame = Colors.Gray; }

        public MockCardNode(Texture2D? art, string title, int energy, Color frame)
        {
            _art = art;
            _title = title;
            _energy = energy;
            _frame = frame;
        }

        public override void _Draw()
        {
            // Authentic 300x422 STS2 card frame geometry
            DrawRect(new Rect2(-146, -206, 292, 412), _frame, true);
            DrawRect(new Rect2(-146, -206, 292, 412), new Color(0.76f, 0.62f, 0.38f), false, 8f);
            DrawRect(new Rect2(-132, -148, 264, 186), new Color(0.11f, 0.14f, 0.19f), true);
            if (_art != null)
                DrawTextureRect(_art, new Rect2(-130, -146, 260, 182), false);
            DrawRect(new Rect2(-132, -148, 264, 186), new Color(0.64f, 0.54f, 0.36f), false, 4f);

            // Title ribbon & description box
            DrawRect(new Rect2(-118, -192, 236, 34), new Color(0.20f, 0.17f, 0.15f, 0.92f), true);
            DrawRect(new Rect2(-128, 52, 256, 138), new Color(0.16f, 0.14f, 0.13f, 0.94f), true);
            DrawRect(new Rect2(-128, 52, 256, 138), new Color(0.48f, 0.42f, 0.32f, 0.75f), false, 3f);

            // Stylized crisp description lines
            DrawRect(new Rect2(-94, 86, 188, 12), new Color(0.88f, 0.85f, 0.78f, 0.82f), true);
            DrawRect(new Rect2(-76, 114, 152, 12), new Color(0.82f, 0.80f, 0.74f, 0.75f), true);
            DrawRect(new Rect2(-52, 142, 104, 12), new Color(0.68f, 0.88f, 0.96f, 0.78f), true);

            // Top-left Energy Cost Orb
            DrawCircle(new Vector2(-124, -184), 32f, new Color(0.82f, 0.34f, 0.18f));
            DrawArc(new Vector2(-124, -184), 32f, 0f, Mathf.Tau, 24, new Color(0.95f, 0.84f, 0.52f), 4f, true);
            Font? font = ThemeDB.FallbackFont;
            if (font != null)
            {
                DrawString(font, new Vector2(-134, -172), _energy.ToString(), HorizontalAlignment.Left, -1, 34, Colors.White);
                DrawString(font, new Vector2(-84, -166), _title, HorizontalAlignment.Left, -1, 22, new Color(0.98f, 0.94f, 0.82f));
            }
        }
    }

    internal sealed partial class MockIconItemNode : Node2D
    {
        private readonly Texture2D? _tex;
        private readonly float _size;
        private readonly Vector2 _center;
        private readonly Color _fallback;

        public MockIconItemNode() { _fallback = Colors.Gold; }

        public MockIconItemNode(Texture2D? tex, float size, Vector2 center, Color fallback)
        {
            _tex = tex;
            _size = size;
            _center = center;
            _fallback = fallback;
        }

        public override void _Draw()
        {
            if (_tex != null)
            {
                float h = _size * 0.5f;
                DrawTextureRect(_tex, new Rect2(_center.X - h, _center.Y - h, _size, _size), false);
            }
            else
            {
                DrawCircle(_center, _size * 0.38f, _fallback);
            }
        }
    }

    internal sealed partial class MockCardRemovalNode : Node2D
    {
        public override void _Draw()
        {
            // Stylized vanilla-like card removal plaque (240x308)
            DrawRect(new Rect2(-120, -154, 240, 308), new Color(0.28f, 0.17f, 0.16f), true);
            DrawRect(new Rect2(-120, -154, 240, 308), new Color(0.80f, 0.65f, 0.42f), false, 7f);
            DrawCircle(Vector2.Zero, 68f, new Color(0.58f, 0.18f, 0.18f, 0.92f));
            DrawLine(new Vector2(-42, -42), new Vector2(42, 42), new Color(0.96f, 0.88f, 0.72f), 14f, true);
            DrawLine(new Vector2(42, -42), new Vector2(-42, 42), new Color(0.96f, 0.88f, 0.72f), 14f, true);
        }
    }

    internal sealed partial class MockPriceBadgeNode : Node2D
    {
        private readonly int _gold;
        private readonly Vector2 _pos;
        private readonly bool _onSale;

        public MockPriceBadgeNode() { }

        public MockPriceBadgeNode(int gold, Vector2 pos, bool onSale)
        {
            _gold = gold;
            _pos = pos;
            _onSale = onSale;
        }

        public override void _Draw()
        {
            // Gold coin + legible price strictly ON TOP of the frozen ice block!
            DrawCircle(_pos + new Vector2(-34f, 0f), 19f, new Color(0.96f, 0.78f, 0.24f));
            DrawArc(_pos + new Vector2(-34f, 0f), 19f, 0f, Mathf.Tau, 20, new Color(0.52f, 0.34f, 0.08f), 3.5f, true);
            Font? font = ThemeDB.FallbackFont;
            if (font != null)
            {
                Color textCol = _onSale ? new Color(0.45f, 0.96f, 0.48f) : new Color(0.98f, 0.94f, 0.84f);
                DrawStringOutline(font, _pos + new Vector2(-6f, 12f), _gold.ToString(), HorizontalAlignment.Left, -1, 36, 10, new Color(0.05f, 0.06f, 0.09f, 0.92f));
                DrawString(font, _pos + new Vector2(-6f, 12f), _gold.ToString(), HorizontalAlignment.Left, -1, 36, textCol);
            }

            if (_onSale)
            {
                Vector2 sp = new(144f, -152f);
                DrawCircle(sp, 34f, new Color(0.92f, 0.46f, 0.14f));
                DrawArc(sp, 34f, 0f, Mathf.Tau, 20, new Color(1.0f, 0.88f, 0.45f), 4f, true);
                if (font != null)
                    DrawString(font, sp + new Vector2(-14f, 12f), "%", HorizontalAlignment.Left, -1, 36, Colors.White);
            }
        }
    }

    /// <summary>
    /// Renders the top-right Deck pile badge + the exact 2-beat Ice-Shatter -> Vanilla NCardFlyVfx
    /// quadratic Bezier card-flight &amp; glowing ribbon trail choreography in Vulkan probes!
    /// </summary>
    internal sealed partial class TopRightDeckFlyShowcaseNode : Node2D
    {
        private static readonly Vector2 DeckTargetPos = new(1836f, 44f);
        private const float BreakFreeDur = 0.22f;
        private const float FlyDur = 0.68f;

        private readonly Texture2D? _cardArt;
        private readonly Node2D _cardHolder;
        private Vector2 _startPos;
        private float _elapsed = -1f;

        public TopRightDeckFlyShowcaseNode()
        {
            _cardHolder = new Node2D();
        }

        public TopRightDeckFlyShowcaseNode(Texture2D? cardArt)
        {
            _cardArt = cardArt;
            _cardHolder = new Node2D { Name = "FlyingCard", Visible = false };
            AddChild(_cardHolder);
            _cardHolder.AddChild(new MockCardNode(_cardArt, "REUSE", 1, new Color(0.16f, 0.30f, 0.48f)));
        }

        public void SetState(bool visible, Vector2 startPos, float elapsedSincePurchase)
        {
            Visible = visible;
            _startPos = startPos;
            _elapsed = elapsedSincePurchase;

            if (!visible || _elapsed < 0f || _elapsed >= BreakFreeDur + FlyDur)
            {
                _cardHolder.Visible = false;
            }
            else if (_elapsed < BreakFreeDur)
            {
                // Beat 1: Freed card pops cleanly right out of the shattering ice!
                float u = _elapsed / BreakFreeDur;
                float pop = u < 0.5f
                    ? Mathf.Lerp(0.80f, 0.92f, 1f - (1f - u * 2f) * (1f - u * 2f))
                    : Mathf.Lerp(0.92f, 0.84f, (u - 0.5f) * 2f);
                _cardHolder.Visible = true;
                _cardHolder.Position = _startPos + new Vector2(0f, -24f * (1f - (1f - u) * (1f - u)));
                _cardHolder.Scale = Vector2.One * pop;
                _cardHolder.Rotation = 0f;
                float flash = 1f - u;
                _cardHolder.Modulate = new Color(1f + 0.30f * flash, 1f + 0.42f * flash, 1f + 0.55f * flash, 1f);
            }
            else
            {
                // Beat 2: Exact vanilla NCardFlyVfx quadratic Bezier curve into Top-Right Deck!
                float rawT = (_elapsed - BreakFreeDur) / FlyDur;
                // Vanilla accelerating speed progression (~ease-in quad)
                float u = Mathf.Clamp(rawT * rawT * 0.65f + rawT * 0.35f, 0f, 1f);
                Vector2 p0 = _startPos + new Vector2(0f, -24f);
                Vector2 ctrl = EvalControlPoint(p0, DeckTargetPos);
                Vector2 pos = EvalBezier(p0, DeckTargetPos, ctrl, u);
                Vector2 ahead = EvalBezier(p0, DeckTargetPos, ctrl, Math.Min(1f, u + 0.04f));
                float angle = (ahead - pos).Angle() + Mathf.Pi * 0.5f;

                _cardHolder.Visible = true;
                _cardHolder.Position = pos;
                _cardHolder.Rotation = Mathf.LerpAngle(0f, angle, Mathf.Clamp(u * 4.5f, 0f, 1f));
                float sc = Mathf.Lerp(0.84f, 0.12f, Mathf.Clamp(u * 1.15f, 0f, 1f));
                _cardHolder.Scale = Vector2.One * sc;
                float darken = Mathf.Clamp(u * 1.25f, 0f, 0.72f);
                _cardHolder.Modulate = Colors.White.Lerp(new Color(0.55f, 0.86f, 1.0f, 1f), darken);
            }

            QueueRedraw();
        }

        public override void _Draw()
        {
            if (!Visible)
                return;

            // 1. Glowing tapered NCardFlyVfx ribbon trail along the Bezier curve during Beat 2 (and brief fade after arrival!)
            if (_elapsed >= BreakFreeDur && _elapsed < BreakFreeDur + FlyDur + 0.36f)
            {
                Vector2 p0 = _startPos + new Vector2(0f, -24f);
                Vector2 ctrl = EvalControlPoint(p0, DeckTargetPos);
                float rawT = Mathf.Clamp((_elapsed - BreakFreeDur) / FlyDur, 0f, 1f);
                float headU = rawT * rawT * 0.65f + rawT * 0.35f;
                float postFade = _elapsed > BreakFreeDur + FlyDur
                    ? Mathf.Clamp(1f - (_elapsed - (BreakFreeDur + FlyDur)) / 0.36f, 0f, 1f)
                    : 1f;
                float tailU = MathF.Max(0f, headU - 0.52f);

                const int segs = 22;
                Vector2 prev = EvalBezier(p0, DeckTargetPos, ctrl, tailU);
                for (int i = 1; i <= segs; i++)
                {
                    float frac = i / (float)segs;
                    float su = Mathf.Lerp(tailU, headU, frac);
                    Vector2 cur = EvalBezier(p0, DeckTargetPos, ctrl, su);
                    float wOuter = Mathf.Lerp(4f, 30f, frac) * (0.45f + 0.55f * postFade);
                    float wCore = Mathf.Lerp(2f, 12f, frac) * (0.45f + 0.55f * postFade);
                    Color outerCol = new(0.36f, 0.82f, 1.0f, 0.42f * frac * postFade);
                    Color coreCol = new(0.92f, 0.98f, 1.0f, 0.82f * frac * postFade);
                    DrawLine(prev, cur, outerCol, wOuter, true);
                    DrawLine(prev, cur, coreCol, wCore, true);
                    prev = cur;
                }
            }

            // 2. Vanilla-style Top-Right Deck Pile Icon (1836, 44) with live card counter (18 -> 19) & arrival pulse!
            bool arrived = _elapsed >= BreakFreeDur + FlyDur;
            float arrivalPulse = arrived
                ? Mathf.Clamp(1f - (_elapsed - (BreakFreeDur + FlyDur)) / 0.45f, 0f, 1f)
                : 0f;

            if (arrivalPulse > 0.01f)
            {
                float ringR = Mathf.Lerp(28f, 74f, 1f - arrivalPulse);
                DrawArc(DeckTargetPos, ringR, 0f, Mathf.Tau, 32, new Color(0.74f, 0.94f, 1.0f, 0.78f * arrivalPulse), 4.5f, true);
                DrawCircle(DeckTargetPos, 40f * arrivalPulse, new Color(0.60f, 0.90f, 1.0f, 0.32f * arrivalPulse));
            }

            float badgeScale = 1f + 0.18f * arrivalPulse;
            Vector2 bs = new(44f * badgeScale, 56f * badgeScale);
            DrawRect(new Rect2(DeckTargetPos - bs * 0.5f + new Vector2(4f, 4f), bs), new Color(0.14f, 0.18f, 0.26f, 0.85f), true);
            DrawRect(new Rect2(DeckTargetPos - bs * 0.5f, bs), new Color(0.24f, 0.32f, 0.44f, 0.95f), true);
            DrawRect(new Rect2(DeckTargetPos - bs * 0.5f, bs), new Color(0.92f, 0.80f, 0.48f, 0.95f), false, 3f);

            Font? font = ThemeDB.FallbackFont;
            if (font != null)
            {
                string countStr = arrived ? "19" : "18";
                Vector2 numPos = DeckTargetPos + new Vector2(-14f, 10f);
                DrawStringOutline(font, numPos, countStr, HorizontalAlignment.Left, -1, 24, 6, new Color(0.04f, 0.06f, 0.10f, 0.95f));
                DrawString(font, numPos, countStr, HorizontalAlignment.Left, -1, 24, arrived ? new Color(0.62f, 0.98f, 1.0f) : Colors.White);
            }
        }

        private static Vector2 EvalControlPoint(Vector2 start, Vector2 end)
        {
            // Mirrors vanilla NCardFlyVfx: _arcDir = -500 when end.Y < viewport.H * 0.5 -> c.Y -= (-500) = +500!
            Vector2 c = start + (end - start) * 0.5f;
            c.Y += 440f;
            return c;
        }

        private static Vector2 EvalBezier(Vector2 p0, Vector2 p2, Vector2 p1, float t)
        {
            float omt = 1f - t;
            return omt * omt * p0 + 2f * omt * t * p1 + t * t * p2;
        }
    }

    internal sealed partial class OverlayNode : Node2D
    {
        private readonly Func<int>? _modeGetter;

        public OverlayNode() { }

        public OverlayNode(Func<int> modeGetter)
        {
            _modeGetter = modeGetter;
        }

        public override void _Draw()
        {
            int mode = _modeGetter?.Invoke() ?? 0;
            if (mode == 0)
                return;

            if (mode == 1)
            {
                Vector2[] players = [new(564, 766), new(289, 766), new(424, 716), new(149, 716)];
                for (int i = 0; i < players.Length; i++)
                {
                    Color col = i == 0 ? new Color(1.0f, 0.42f, 0.35f, 0.92f) : new Color(1.0f, 0.65f, 0.35f, 0.78f);
                    DrawCircle(players[i], 14f, col);
                    DrawArc(players[i], 22f, 0f, Mathf.Tau, 24, col, 2.5f);
                }
                DrawRect(new Rect2(1206, 468, 270, 330), new Color(0.25f, 0.92f, 1.0f, 0.12f), true);
                DrawRect(new Rect2(1206, 468, 270, 330), new Color(0.25f, 0.92f, 1.0f, 0.92f), false, 3f);
                DrawRect(new Rect2(1583, 764, 269, 108), new Color(0.35f, 0.96f, 0.45f, 0.12f), true);
                DrawRect(new Rect2(1583, 764, 269, 108), new Color(0.35f, 0.96f, 0.45f, 0.90f), false, 3f);
            }
            else if (mode == 2)
            {
                float[] classX = [-13, 250, 511, 770, 1036];
                foreach (float cx in classX)
                {
                    Rect2 r = new(450 + cx - 98, 383 - 137, 196, 274);
                    DrawRect(r, new Color(1.0f, 0.90f, 0.52f, 0.10f), true);
                    DrawRect(r, new Color(1.0f, 0.90f, 0.52f, 0.88f), false, 3f);
                }
                float[] colorlessX = [-13, 261];
                foreach (float cx in colorlessX)
                {
                    Rect2 r = new(467 + cx - 98, 756 - 137, 196, 274);
                    DrawRect(r, new Color(0.75f, 0.90f, 1.0f, 0.10f), true);
                    DrawRect(r, new Color(0.75f, 0.90f, 1.0f, 0.88f), false, 3f);
                }
                float[] rpX = [0, 150, 300];
                foreach (float rx in rpX)
                {
                    DrawCircle(new Vector2(957 + rx, 683), 42f, new Color(0.45f, 0.96f, 0.82f, 0.14f));
                    DrawArc(new Vector2(957 + rx, 683), 42f, 0f, Mathf.Tau, 28, new Color(0.45f, 0.96f, 0.82f, 0.90f), 3f);
                    DrawCircle(new Vector2(957 + rx, 827), 40f, new Color(1.0f, 0.58f, 0.84f, 0.14f));
                    DrawArc(new Vector2(957 + rx, 827), 40f, 0f, Mathf.Tau, 28, new Color(1.0f, 0.58f, 0.84f, 0.90f), 3f);
                }
                DrawRect(new Rect2(1469 - 70, 710 - 88, 140, 176), new Color(1.0f, 0.48f, 0.48f, 0.12f), true);
                DrawRect(new Rect2(1469 - 70, 710 - 88, 140, 176), new Color(1.0f, 0.48f, 0.48f, 0.90f), false, 3f);
                DrawRect(new Rect2(0, 726, 160, 110), new Color(0.35f, 0.96f, 0.45f, 0.14f), true);
                DrawRect(new Rect2(0, 726, 160, 110), new Color(0.35f, 0.96f, 0.45f, 0.90f), false, 3f);
            }
        }
    }
}
