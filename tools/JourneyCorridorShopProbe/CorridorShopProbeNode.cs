using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using STS2_Things.Audio;
using STS2_Things.Hooks;
using STS2_Things.Visuals;

namespace JourneyCorridorShopProbe;

public partial class CorridorShopProbeNode : Control
{
    private int _assertions;
    private readonly List<string> _failures = [];

    private OverlayNode? _overlay;
    private int _overlayMode; // 0 = none, 1 = room 4P/Merchant/Proceed guides, 2 = shop v115 slot guides
    private TopRightDeckFlyShowcaseNode? _deckFlyShowcase;
    private readonly List<MockShopSlot> _mockSlots = [];

    private sealed class MockShopSlot
    {
        public required Control Root;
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
            GD.PushError($"[CorridorShopProbe FAIL] {message}");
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
            string outDir = GetArg("--out", @"d:\Things\Things-Workspace\STS2_Things\tmp\corridor_shop_probe");
            bool renderAnim = GetArg("--anim", "1") == "1";

            Directory.CreateDirectory(outDir);
            string animDir = Path.Combine(outDir, "anim");
            if (renderAnim)
                Directory.CreateDirectory(animDir);

            Check(File.Exists(pckPath), $"PCK must exist at {pckPath}");
            bool mounted = ProjectSettings.LoadResourcePack(pckPath, replaceFiles: false);
            Check(mounted, $"Failed to mount PCK {pckPath}");

            // =========================================================================
            // 1. Verify dual-route selection truth table
            // =========================================================================
            Check(JourneyRailIceCellarMerchantPatch.ResolveMerchantSkin(true, false, 8, 3) == JourneyMerchantShopSkin.CorridorSkybridge, "Journey Corridor node -> CorridorSkybridge");
            Check(JourneyRailIceCellarMerchantPatch.ResolveMerchantSkin(true, true, 2, 3) == JourneyMerchantShopSkin.CorridorSkybridge, "Journey pre-split row < StartRow -> CorridorSkybridge");
            Check(JourneyRailIceCellarMerchantPatch.ResolveMerchantSkin(true, true, 3, 3) == JourneyMerchantShopSkin.RailwayIceCellar, "Journey Railway row==StartRow -> RailwayIceCellar");
            Check(JourneyRailIceCellarMerchantPatch.ResolveMerchantSkin(true, true, 9, 3) == JourneyMerchantShopSkin.RailwayIceCellar, "Journey Railway mid-act -> RailwayIceCellar");
            Check(JourneyRailIceCellarMerchantPatch.ResolveMerchantSkin(false, false, 8, 3) == JourneyMerchantShopSkin.Vanilla, "Non-Journey act -> Vanilla");
            Check(JourneyRailIceCellarMerchantPatch.ResolveMerchantSkin(false, true, 8, 3) == JourneyMerchantShopSkin.Vanilla, "Non-Journey act rail=true -> Vanilla");
            Check(JourneyRailIceCellarMerchantPatch.ResolveMerchantSkin(null) == JourneyMerchantShopSkin.Vanilla, "Null run state -> Vanilla");

            Check(JourneyRailIceCellarMerchantPatch.ShouldUseCorridorSkybridgeSkin(true, false, 6, 3), "Bool helper corridor -> true");
            Check(JourneyRailIceCellarMerchantPatch.ShouldUseCorridorSkybridgeSkin(true, true, 1, 3), "Bool helper pre-split -> true");
            Check(!JourneyRailIceCellarMerchantPatch.ShouldUseCorridorSkybridgeSkin(true, true, 6, 3), "Bool helper railway -> false");
            Check(!JourneyRailIceCellarMerchantPatch.ShouldUseCorridorSkybridgeSkin(null), "Bool helper null -> false");

            // =========================================================================
            // 2. Verify all 14 Corridor Sky-Bridge Shop assets in PCK (4 textures + 3 shaders + 7 QOA SFX)
            // =========================================================================
            Check(JourneyRailIceCellarMerchantPatch.CorridorPreloadAssetPaths.Length == 14,
                $"Expected 14 preloaded Corridor Shop assets (got {JourneyRailIceCellarMerchantPatch.CorridorPreloadAssetPaths.Length})");

            (string Path, int W, int H)[] expectedTex =
            [
                (NJourneyCorridorShopRoomVisual.BgTexturePath, 2560, 1200),
                (NJourneyCorridorShopRoomVisual.SkyMaskTexturePath, 2560, 1200),
                (NJourneyCorridorShopVisual.ShopRugPath, 1920, 1075),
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
            Check(ResourceLoader.Exists(NJourneyCorridorShopRoomVisual.CloudTileTexturePath), "Shared cloud_billow_tile.png exists in PCK");
            Check(ResourceLoader.Load<Texture2D>(NJourneyCorridorShopRoomVisual.CloudTileTexturePath) != null, "Shared cloud_billow_tile.png loads cleanly");

            foreach (string shPath in new[] { NJourneyCorridorShopRoomVisual.BgShaderPath, NJourneyCorridorShopRoomVisual.SkyShaderPath, NJourneyCorridorShopVisual.RugShaderPath })
            {
                Check(ResourceLoader.Exists(shPath), $"Shader exists in PCK: {shPath}");
                Check(ResourceLoader.Load<Shader>(shPath) != null, $"Shader loads cleanly: {shPath}");
            }

            Check(ThingsSfx.JourneyCorridorShopSfxAssetPaths.Length == 7, "7 Corridor Shop SFX declared");
            foreach (string sfxPath in ThingsSfx.JourneyCorridorShopSfxAssetPaths)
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
            // 3. Build exact vanilla merchant_room.tscn + merchant_inventory.tscn tree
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

            var roomVisual = new NJourneyCorridorShopRoomVisual();
            bgContainer.AddChild(roomVisual);
            roomVisual.SetProcess(false);
            roomVisual.ConfigureDeterminism(0xC0441D07UL, JourneySkyMood.Dusk, enableAudio: false);
            Check(roomVisual.HasAllAssetsLoaded, "NJourneyCorridorShopRoomVisual loaded BG, sky mask, cloud tile & both shaders");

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

            var shopVisual = new NJourneyCorridorShopVisual();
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

            shopVisual.BindInventoryNodes(backstop, slotsRug, roomVisual, 0xC0445409UL, JourneySkyMood.Dusk, enableSfx: false);
            Check(shopVisual.HasAllAssetsLoaded, "NJourneyCorridorShopVisual loaded curio velvet tray & shader");
            Check(slotsRug.Texture != null, "SlotsContainer received corridor_shop_rug.png texture");
            Check(slotsRug.Material is ShaderMaterial, "SlotsContainer received gold-filigree shader material");

            PopulateMockShopSlots(slotsRug);
            Check(_mockSlots.Count == 14, $"Mounted all 14 shop slots (got {_mockSlots.Count})");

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
            // 4. Capture 8 static 1920x1080 Vulkan Forward+ verification frames
            // =========================================================================
            roomVisual.SetStateForProbe(timeSec: 1.2f, mood: JourneySkyMood.Dusk);
            backstop.Modulate = new Color(1f, 1f, 1f, 0f);
            slotsRug.Position = new Vector2(118f, -1000f);
            shopVisual.SetStateForProbe(timeSec: 1.2f, backdropVis: 0f, mood: JourneySkyMood.Dusk);
            _deckFlyShowcase.SetState(visible: false, startPos: _mockSlots[2].ScreenCenter, elapsedSincePurchase: -1f);

            Image imgDuskClean = await CaptureAsync(outDir, "01_corridor_room_dusk_clean.png", overlayMode: 0);
            _ = await CaptureAsync(outDir, "02_corridor_room_dusk_guides.png", overlayMode: 1);

            // Second timestamp (t = 12.0s) to quantitatively verify continuous 7-bank cloud-sea scroll
            roomVisual.SetStateForProbe(timeSec: 12.0f, mood: JourneySkyMood.Dusk);
            Image imgDuskMoved = await CaptureAsync(outDir, "03_corridor_room_dusk_motion.png", overlayMode: 0);

            // Daylight & StarryNight 3-mood sky parity captures
            roomVisual.SetStateForProbe(timeSec: 2.0f, mood: JourneySkyMood.Daylight);
            Image imgDaylight = await CaptureAsync(outDir, "04_corridor_room_daylight.png", overlayMode: 0);

            roomVisual.SetStateForProbe(timeSec: 2.0f, mood: JourneySkyMood.StarryNight);
            Image imgNight = await CaptureAsync(outDir, "05_corridor_room_starry_night.png", overlayMode: 0);

            // Open Curio Velvet Tapestry Tray (Dusk)
            roomVisual.SetStateForProbe(timeSec: 2.6f, mood: JourneySkyMood.Dusk);
            backstop.Modulate = new Color(1f, 1f, 1f, 0.80f);
            slotsRug.Position = new Vector2(118f, 80f);
            shopVisual.ClearBurstParticles();
            ResetMockSlots();
            shopVisual.SetStateForProbe(timeSec: 2.6f, backdropVis: 1.0f, mood: JourneySkyMood.Dusk, rugGlintPos: 0.56f);
            _deckFlyShowcase.SetState(visible: true, startPos: _mockSlots[2].ScreenCenter, elapsedSincePurchase: -1f);
            Image imgShopClean = await CaptureAsync(outDir, "06_corridor_shop_open_clean.png", overlayMode: 0);

            // Interactive gilded astrolabe ring + starlight burst + native top-right deck fly showcase!
            _mockSlots[2].Root.Visible = false;
            shopVisual.TriggerBurstForProbe(_mockSlots[2].ScreenCenter, isLarge: true, elapsedSec: 0.24f);
            _deckFlyShowcase.SetState(visible: true, startPos: _mockSlots[2].ScreenCenter, elapsedSincePurchase: 0.30f);
            Check(shopVisual.ActiveSparkCount >= 16, $"Gilded purchase burst spawns active starlight sparks (got {shopVisual.ActiveSparkCount})");
            Image imgShopBurst = await CaptureAsync(outDir, "07_corridor_shop_purchase_burst.png", overlayMode: 0);

            // Clean slots + v115 alignment guide overlay
            shopVisual.ClearBurstParticles();
            ResetMockSlots();
            _deckFlyShowcase.SetState(visible: true, startPos: _mockSlots[2].ScreenCenter, elapsedSincePurchase: -1f);
            _ = await CaptureAsync(outDir, "08_corridor_shop_slots_guide.png", overlayMode: 2);

            // =========================================================================
            // 5. Quantitative Vulkan pixel assertions
            // =========================================================================
            float duskLum = MeanLum(imgDuskClean, 0, 1920, 0, 1080);
            Check(duskLum is >= 0.16f and <= 0.44f, $"Dusk viaduct room luminance in [0.16..0.44]: got {duskLum:F3}");

            // 3-Mood sky separation (sample unobstructed upper-right open sky x=1725..1895 far from Dome & Moon halo, plus verify bright crescent moon at x=850, y=115!):
            float skyDayLum = MeanLum(imgDaylight, 1725, 1895, 22, 155);
            float skyDuskLum = MeanLum(imgDuskClean, 1725, 1895, 22, 155);
            float skyNightLum = MeanLum(imgNight, 1725, 1895, 22, 155);
            float moonNightLum = MeanLum(imgNight, 820, 880, 85, 145);
            Check(skyDayLum > skyDuskLum + 0.14f, $"Daylight open sky brighter than Dusk (day={skyDayLum:F3}, dusk={skyDuskLum:F3})");
            Check(skyNightLum < skyDuskLum - 0.12f, $"StarryNight open sky darker than Dusk (night={skyNightLum:F3}, dusk={skyDuskLum:F3})");
            Check(moonNightLum > skyNightLum + 0.14f, $"StarryNight crescent moon glows cleanly above night sky (moon={moonNightLum:F3}, sky={skyNightLum:F3})");

            // Cloud-sea motion verification BOTH in open valley AND straight through the open pavilion behind Merchant!
            float valleyCloudDiff = MeanAbsDiff(imgDuskClean, imgDuskMoved, 860, 970, 385, 505);
            float pavilionCloudDiff = MeanAbsDiff(imgDuskClean, imgDuskMoved, 1215, 1425, 385, 505);
            Check(valleyCloudDiff > 0.018f, $"Open valley cloud sea visibly drifts between t=1.2s and t=12.0s (diff={valleyCloudDiff:F4})");
            Check(pavilionCloudDiff > 0.018f, $"Cloud sea straight through open velvet pavilion visibly drifts (diff={pavilionCloudDiff:F4})");

            // Static blue-slate bridge flagstones remain calm & solid while clouds drift
            float floorStaticDiff = MeanAbsDiff(imgDuskClean, imgDuskMoved, 260, 740, 700, 880);
            Check(floorStaticDiff < 0.025f, $"Bridge blue-slate flagstones stay rock-solid while clouds drift (diff={floorStaticDiff:F4})");

            // Open velvet tray calm readability between Card Row 1 and Row 2 (x=720..1200, y=535..605)
            float velvetLum = MeanLum(imgShopClean, 720, 1200, 535, 605);
            Check(velvetLum is >= 0.14f and <= 0.36f, $"Curio velvet field readability lum in [0.14..0.36]: got {velvetLum:F3}");

            // Outer twilight backstop stays clearly separated & dark
            float outerLum = MeanLum(imgShopClean, 8, 76, 120, 920);
            Check(outerLum < 0.14f, $"Outer twilight backstop stays calm & dark: lum={outerLum:F3}");

            // Purchase burst visibly modifies Card #2 area
            float burstDiff = MeanAbsDiff(imgShopClean, imgShopBurst, 820, 1100, 220, 540);
            Check(burstDiff > 0.045f, $"Gilded astrolabe purchase burst visibly animates card #2 area (diff={burstDiff:F4})");

            // Zero bright chroma-green leaks anywhere inside corridor_shop_rug.png!
            int greenLeaks = 0;
            Texture2D? rugCheck = ResourceLoader.Load<Texture2D>(NJourneyCorridorShopVisual.ShopRugPath);
            Image? rugImg = rugCheck?.GetImage();
            Check(rugImg != null, "corridor_shop_rug.png image readable for chroma audit");
            if (rugImg != null)
            {
                if (rugImg.IsCompressed())
                    rugImg.Decompress();
                for (int y = 0; y < rugImg.GetHeight(); y++)
                {
                    for (int x = 0; x < rugImg.GetWidth(); x++)
                    {
                        Color c = rugImg.GetPixel(x, y);
                        if (c.A > 0.4f && c.G > 0.60f && (c.G - c.R) > 0.22f && (c.G - c.B) > 0.22f)
                            greenLeaks++;
                    }
                }
            }
            Check(greenLeaks == 0, $"Zero chroma-green leaks in corridor_shop_rug.png (found {greenLeaks})");

            // =========================================================================
            // 6. Render smooth 48-frame Vulkan looping animation sequence (Dusk room -> open tray -> gilded purchase & deck fly -> return)
            // =========================================================================
            if (renderAnim)
            {
                const int totalFrames = 48;
                for (int f = 0; f < totalFrames; f++)
                {
                    float t = f * 0.24f;
                    float vis = 0f;
                    float rugY = -1000f;
                    float glint = -1.0f;
                    bool showDeckBadge = false;
                    float purchaseElapsed = -1f;
                    bool cardPurchased = false;

                    if (f < 18)
                    {
                        vis = 0f;
                        rugY = -1000f;
                    }
                    else if (f < 24)
                    {
                        float u = (f - 18) / 6f;
                        float ease = 1f - (1f - u) * (1f - u) * (1f - u);
                        vis = ease;
                        rugY = Mathf.Lerp(-1000f, 80f, ease);
                        glint = Mathf.Lerp(-0.35f, 0.20f, ease);
                        showDeckBadge = true;
                    }
                    else if (f < 42)
                    {
                        vis = 1f;
                        rugY = 80f;
                        glint = Mathf.Lerp(0.20f, 1.35f, (f - 24) / 17f);
                        showDeckBadge = true;

                        if (f >= 29)
                        {
                            cardPurchased = true;
                            purchaseElapsed = (f - 29) * 0.085f;
                        }
                    }
                    else
                    {
                        float u = (f - 42) / 6f;
                        float ease = u * u;
                        vis = 1f - ease;
                        rugY = Mathf.Lerp(80f, -1000f, ease);
                        glint = 1.4f;
                        showDeckBadge = vis > 0.1f;
                        cardPurchased = true;
                        purchaseElapsed = 1.5f;
                    }

                    roomVisual.SetStateForProbe(timeSec: t, mood: JourneySkyMood.Dusk);
                    backstop.Modulate = new Color(1f, 1f, 1f, 0.80f * vis);
                    slotsRug.Position = new Vector2(118f, rugY);
                    shopVisual.SetStateForProbe(timeSec: t, backdropVis: vis, mood: JourneySkyMood.Dusk, rugGlintPos: glint);

                    ResetMockSlots();
                    if (cardPurchased)
                    {
                        _mockSlots[2].Root.Visible = false;
                        if (purchaseElapsed >= 0f && purchaseElapsed <= 0.80f)
                            shopVisual.TriggerBurstForProbe(_mockSlots[2].ScreenCenter, isLarge: true, elapsedSec: purchaseElapsed);
                        else
                            shopVisual.ClearBurstParticles();
                    }
                    else
                    {
                        shopVisual.ClearBurstParticles();
                    }

                    _deckFlyShowcase.SetState(visible: showDeckBadge, startPos: _mockSlots[2].ScreenCenter, elapsedSincePurchase: purchaseElapsed);
                    _ = await CaptureAsync(animDir, $"frame_{f:D2}.png", overlayMode: 0);
                }
            }

            GD.Print($"[CorridorShopProbe] Assertions: {_assertions - _failures.Count}/{_assertions} passed.");
            if (_failures.Count > 0)
            {
                GD.PushError($"[CorridorShopProbe] FAILED with {_failures.Count} failures.");
                GetTree().Quit(1);
                return;
            }

            GD.Print("[CorridorShopProbe] ALL CHECKS PASSED.");
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PushError($"[CorridorShopProbe] Unhandled exception: {ex}");
            GetTree().Quit(1);
        }
    }

    private void ResetMockSlots()
    {
        foreach (MockShopSlot slot in _mockSlots)
        {
            slot.Root.Visible = true;
            slot.Root.Scale = Vector2.One * 0.65f;
            slot.Root.ZIndex = 0;
        }
    }

    private void PopulateMockShopSlots(Control slotsRug)
    {
        (string Portrait, string Title, int Cost, int Gold, Color FrameTint, bool OnSale)[] classCards =
        [
            ("res://images/packed/card_portraits/ironclad/things_collision.png", "COLLISION", 2, 74, new Color(0.48f, 0.17f, 0.16f), false),
            ("res://images/packed/card_portraits/silent/things_pack_up.png", "PACK UP", 1, 52, new Color(0.16f, 0.42f, 0.26f), false),
            ("res://images/packed/card_portraits/defect/things_reuse.png", "REUSE", 1, 95, new Color(0.16f, 0.30f, 0.48f), true),
            ("res://images/packed/card_portraits/necrobinder/things_pamper.png", "PAMPER", 1, 68, new Color(0.38f, 0.20f, 0.46f), false),
            ("res://images/packed/card_portraits/defect/things_gene_reprogramming.png", "REPROGRAM", 2, 138, new Color(0.16f, 0.30f, 0.48f), false),
        ];
        float[] classX = [-13f, 250f, 511f, 770f, 1036f];
        for (int i = 0; i < classCards.Length; i++)
        {
            var c = classCards[i];
            AddCardSlot(slotsRug, new Vector2(450f + classX[i] - 118f, 383f - 80f), c.Portrait, c.Title, c.Cost, c.Gold, c.FrameTint, c.OnSale);
        }

        (string Portrait, string Title, int Cost, int Gold)[] colorlessCards =
        [
            ("res://images/packed/card_portraits/silent/things_destroy_evidence.png", "ERASE", 0, 88),
            ("res://images/packed/card_portraits/necrobinder/things_soul_plunder.png", "PLUNDER", 1, 146),
        ];
        float[] colorlessX = [-13f, 261f];
        for (int i = 0; i < colorlessCards.Length; i++)
        {
            var c = colorlessCards[i];
            AddCardSlot(slotsRug, new Vector2(467f + colorlessX[i] - 118f, 756f - 80f), c.Portrait, c.Title, c.Cost, c.Gold, new Color(0.32f, 0.34f, 0.39f), false);
        }

        (string TexPath, int Gold)[] relics =
        [
            ("res://images/relics/things_borrowed_ember.png", 162),
            ("res://images/relics/things_narrow_viewfinder.png", 248),
            ("res://images/relics/things_chilled_wax_parcel.png", 195),
        ];
        float[] rpX = [0f, 150f, 300f];
        for (int i = 0; i < relics.Length; i++)
            AddItemSlot(slotsRug, new Vector2(957f + rpX[i] - 118f, 683f - 80f), relics[i].TexPath, relics[i].Gold, 88f);

        (string TexPath, int Gold)[] potions =
        [
            ("res://images/potions/large/things_starlight_quench.png", 54),
            ("res://images/potions/large/things_prism_phial.png", 78),
            ("res://images/potions/large/things_sealing_wax.png", 98),
        ];
        for (int i = 0; i < potions.Length; i++)
            AddItemSlot(slotsRug, new Vector2(957f + rpX[i] - 118f, 827f - 80f), potions[i].TexPath, potions[i].Gold, 82f);

        AddRemovalSlot(slotsRug, new Vector2(1469f - 118f, 710f - 80f), 75);
    }

    private void AddCardSlot(Control slotsRug, Vector2 pos, string portraitPath, string title, int cost, int gold, Color frameTint, bool onSale)
    {
        var slotRoot = new Control { Position = pos, Scale = Vector2.One * 0.65f };
        slotsRug.AddChild(slotRoot);

        Texture2D? art = ResourceLoader.Exists(portraitPath) ? ResourceLoader.Load<Texture2D>(portraitPath) : null;
        slotRoot.AddChild(new MockCardNode(art, title, cost, frameTint));
        slotRoot.AddChild(new MockPriceBadge(new Vector2(0f, 245f), gold, onSale));

        _mockSlots.Add(new MockShopSlot { Root = slotRoot, BasePosInSlotsContainer = pos });
    }

    private void AddItemSlot(Control slotsRug, Vector2 pos, string iconPath, int gold, float iconSize)
    {
        var slotRoot = new Control { Position = pos, Scale = Vector2.One * 0.65f };
        slotsRug.AddChild(slotRoot);

        if (ResourceLoader.Exists(iconPath) && ResourceLoader.Load<Texture2D>(iconPath) is { } tex)
        {
            float sz = iconSize;
            var tr = new TextureRect
            {
                Texture = tex,
                Position = new Vector2(-sz * 0.5f, -sz * 0.5f),
                Size = new Vector2(sz, sz),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            };
            slotRoot.AddChild(tr);
        }
        slotRoot.AddChild(new MockPriceBadge(new Vector2(0f, 88f), gold, false));
        _mockSlots.Add(new MockShopSlot { Root = slotRoot, BasePosInSlotsContainer = pos });
    }

    private void AddRemovalSlot(Control slotsRug, Vector2 pos, int gold)
    {
        var slotRoot = new Control { Position = pos, Scale = Vector2.One * 0.65f };
        slotsRug.AddChild(slotRoot);
        slotRoot.AddChild(new MockRemovalNode());
        slotRoot.AddChild(new MockPriceBadge(new Vector2(0f, 165f), gold, false));
        _mockSlots.Add(new MockShopSlot { Root = slotRoot, BasePosInSlotsContainer = pos });
    }

    private static float MeanLum(Image img, int x0, int x1, int y0, int y1)
    {
        double sum = 0.0;
        long count = 0;
        for (int y = y0; y < y1; y += 2)
        {
            for (int x = x0; x < x1; x += 2)
            {
                Color c = img.GetPixel(x, y);
                sum += 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
                count++;
            }
        }
        return count > 0 ? (float)(sum / count) : 0f;
    }

    private static float MeanAbsDiff(Image a, Image b, int x0, int x1, int y0, int y1)
    {
        double sum = 0.0;
        long count = 0;
        for (int y = y0; y < y1; y += 2)
        {
            for (int x = x0; x < x1; x += 2)
            {
                Color ca = a.GetPixel(x, y);
                Color cb = b.GetPixel(x, y);
                sum += (Math.Abs(ca.R - cb.R) + Math.Abs(ca.G - cb.G) + Math.Abs(ca.B - cb.B)) / 3.0;
                count++;
            }
        }
        return count > 0 ? (float)(sum / count) : 0f;
    }

    internal sealed partial class MockCardNode : Node2D
    {
        private readonly Texture2D? _art;
        private readonly string _title = "";
        private readonly int _cost;
        private readonly Color _tint = Colors.DarkSlateGray;

        public MockCardNode() { }
        public MockCardNode(Texture2D? art, string title, int cost, Color tint)
        {
            _art = art;
            _title = title;
            _cost = cost;
            _tint = tint;
        }

        public override void _Draw()
        {
            Rect2 body = new(-148, -208, 296, 416);
            DrawRect(body, new Color(0.11f, 0.12f, 0.15f), true);
            DrawRect(body.Grow(-8), _tint, true);
            DrawRect(body, new Color(0.74f, 0.68f, 0.52f), false, 6f);
            Rect2 artRect = new(-124, -142, 248, 188);
            if (_art != null)
                DrawTextureRect(_art, artRect, false);
            else
                DrawRect(artRect, new Color(0.22f, 0.26f, 0.34f), true);
            DrawRect(artRect, new Color(0.12f, 0.10f, 0.08f), false, 4f);
            DrawRect(new Rect2(-120, 62, 240, 126), new Color(0.14f, 0.13f, 0.16f, 0.92f), true);
            DrawCircle(new Vector2(-126, -184), 34f, new Color(0.88f, 0.64f, 0.22f));
            DrawArc(new Vector2(-126, -184), 34f, 0f, Mathf.Tau, 24, new Color(1.0f, 0.90f, 0.58f), 4f, true);
            Font? font = ThemeDB.FallbackFont;
            if (font != null)
            {
                DrawString(font, new Vector2(-137, -172), _cost.ToString(), HorizontalAlignment.Left, -1, 34, Colors.White);
                DrawString(font, new Vector2(-106, -158), _title, HorizontalAlignment.Left, -1, 24, new Color(0.96f, 0.94f, 0.88f));
            }
        }
    }

    internal sealed partial class MockRemovalNode : Node2D
    {
        public override void _Draw()
        {
            Rect2 card = new(-94, -124, 188, 248);
            DrawRect(card, new Color(0.22f, 0.18f, 0.26f), true);
            DrawRect(card, new Color(0.86f, 0.68f, 0.36f), false, 6f);
            DrawCircle(Vector2.Zero, 48f, new Color(0.88f, 0.32f, 0.24f, 0.88f));
            DrawLine(new Vector2(-34, -34), new Vector2(34, 34), Colors.White, 10f, true);
            DrawLine(new Vector2(34, -34), new Vector2(-34, 34), Colors.White, 10f, true);
        }
    }

    internal sealed partial class MockPriceBadge : Node2D
    {
        private readonly Vector2 _pos;
        private readonly int _gold;
        private readonly bool _onSale;

        public MockPriceBadge() { }
        public MockPriceBadge(Vector2 pos, int gold, bool onSale)
        {
            _pos = pos;
            _gold = gold;
            _onSale = onSale;
        }

        public override void _Draw()
        {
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

    internal sealed partial class TopRightDeckFlyShowcaseNode : Node2D
    {
        private static readonly Vector2 DeckTargetPos = new(1836f, 44f);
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

            if (!visible || _elapsed < 0f || _elapsed >= FlyDur)
            {
                _cardHolder.Visible = false;
            }
            else
            {
                float rawT = _elapsed / FlyDur;
                float u = Mathf.Clamp(rawT * rawT * 0.65f + rawT * 0.35f, 0f, 1f);
                Vector2 ctrl = EvalControlPoint(_startPos, DeckTargetPos);
                Vector2 pos = EvalBezier(_startPos, DeckTargetPos, ctrl, u);
                Vector2 ahead = EvalBezier(_startPos, DeckTargetPos, ctrl, Math.Min(1f, u + 0.04f));
                float angle = (ahead - pos).Angle() + Mathf.Pi * 0.5f;

                _cardHolder.Visible = true;
                _cardHolder.Position = pos;
                _cardHolder.Rotation = Mathf.LerpAngle(0f, angle, Mathf.Clamp(u * 4.5f, 0f, 1f));
                _cardHolder.Scale = Vector2.One * Mathf.Lerp(0.76f, 0.12f, Mathf.Clamp(u * 1.15f, 0f, 1f));
                _cardHolder.Modulate = Colors.White.Lerp(new Color(1.0f, 0.90f, 0.58f, 1f), Mathf.Clamp(u * 0.65f, 0f, 0.55f));
            }
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (!Visible)
                return;

            if (_elapsed >= 0f && _elapsed < FlyDur + 0.36f)
            {
                Vector2 ctrl = EvalControlPoint(_startPos, DeckTargetPos);
                float rawT = Mathf.Clamp(_elapsed / FlyDur, 0f, 1f);
                float headU = rawT * rawT * 0.65f + rawT * 0.35f;
                float postFade = _elapsed > FlyDur
                    ? Mathf.Clamp(1f - (_elapsed - FlyDur) / 0.36f, 0f, 1f)
                    : 1f;
                float tailU = MathF.Max(0f, headU - 0.52f);

                const int segs = 22;
                Vector2 prev = EvalBezier(_startPos, DeckTargetPos, ctrl, tailU);
                for (int i = 1; i <= segs; i++)
                {
                    float frac = i / (float)segs;
                    float su = Mathf.Lerp(tailU, headU, frac);
                    Vector2 cur = EvalBezier(_startPos, DeckTargetPos, ctrl, su);
                    DrawLine(prev, cur, new Color(1.0f, 0.80f, 0.38f, 0.42f * frac * postFade), Mathf.Lerp(4f, 28f, frac) * (0.45f + 0.55f * postFade), true);
                    DrawLine(prev, cur, new Color(1.0f, 0.96f, 0.82f, 0.82f * frac * postFade), Mathf.Lerp(2f, 11f, frac) * (0.45f + 0.55f * postFade), true);
                    prev = cur;
                }
            }

            bool arrived = _elapsed >= FlyDur;
            float arrivalPulse = arrived ? Mathf.Clamp(1f - (_elapsed - FlyDur) / 0.45f, 0f, 1f) : 0f;
            if (arrivalPulse > 0.01f)
            {
                DrawArc(DeckTargetPos, Mathf.Lerp(28f, 74f, 1f - arrivalPulse), 0f, Mathf.Tau, 32, new Color(1.0f, 0.88f, 0.52f, 0.78f * arrivalPulse), 4.5f, true);
                DrawCircle(DeckTargetPos, 40f * arrivalPulse, new Color(1.0f, 0.84f, 0.44f, 0.30f * arrivalPulse));
            }

            float badgeScale = 1f + 0.18f * arrivalPulse;
            Vector2 bs = new(44f * badgeScale, 56f * badgeScale);
            DrawRect(new Rect2(DeckTargetPos - bs * 0.5f + new Vector2(4f, 4f), bs), new Color(0.14f, 0.14f, 0.22f, 0.85f), true);
            DrawRect(new Rect2(DeckTargetPos - bs * 0.5f, bs), new Color(0.24f, 0.22f, 0.38f, 0.95f), true);
            DrawRect(new Rect2(DeckTargetPos - bs * 0.5f, bs), new Color(0.96f, 0.82f, 0.48f, 0.95f), false, 3f);

            Font? font = ThemeDB.FallbackFont;
            if (font != null)
            {
                string countStr = arrived ? "19" : "18";
                Vector2 numPos = DeckTargetPos + new Vector2(-14f, 10f);
                DrawStringOutline(font, numPos, countStr, HorizontalAlignment.Left, -1, 24, 6, new Color(0.04f, 0.05f, 0.10f, 0.95f));
                DrawString(font, numPos, countStr, HorizontalAlignment.Left, -1, 24, arrived ? new Color(1.0f, 0.90f, 0.56f) : Colors.White);
            }
        }

        private static Vector2 EvalControlPoint(Vector2 start, Vector2 end)
        {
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
        public OverlayNode(Func<int> modeGetter) => _modeGetter = modeGetter;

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
