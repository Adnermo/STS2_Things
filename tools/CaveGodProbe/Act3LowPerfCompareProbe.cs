using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Afflictions;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private async Task VerifyAct3LowPerfCompareAsync()
    {
        string[] args = OS.GetCmdlineUserArgs();
        int outIdx = Array.IndexOf(args, "--act3-lowperf-output");
        string outputDir = (outIdx >= 0 && outIdx + 1 < args.Length)
            ? args[outIdx + 1]
            : Path.GetFullPath("build/act3-lowperf-compare");
        Directory.CreateDirectory(outputDir);

        bool? prevForce = ThingsPerfProfile.ForceLowPerfForProbe;
        bool prevMobile = NJourneyCorridorBackground.ForceLightweightImaginationShadersForProbe;

        try
        {
            LocManager.Instance.SetLanguage("zhs");
            NJourneyCorridorBackground.ForceLightweightImaginationShadersForProbe = false;

            // 1. Config contract: local-only key preserves 379 synced keys
            Assert(ThingsModConfig.SyncedEntries.Count == 379,
                $"Expected 379 synced config keys, got {ThingsModConfig.SyncedEntries.Count}");
            Assert(ThingsModConfig.Entries.Count == 381,
                $"Expected 381 total config keys, got {ThingsModConfig.Entries.Count}");
            Assert(!ThingsModConfig.SyncedEntries.Any(e => e.Key == ThingsModConfig.FeatureLowPerfModeEnabled),
                "FeatureLowPerfModeEnabled must be LocalOnly (excluded from SyncedEntries).");

            // 2. Compile & finite-pixel smoke check for ALL 19 lightweight shaders under gl_compatibility
            string[] allLightweightShaders =
            [
                "res://shaders/monsters/imagination_beast_doodle_lowperf.gdshader",
                "res://shaders/backgrounds/sun_and_moon_sea_backdrop_lowperf.gdshader",
                "res://shaders/backgrounds/sun_and_moon_celestial_orb_lowperf.gdshader",
                "res://shaders/backgrounds/sun_and_moon_tidal_wave_lowperf.gdshader",
                "res://shaders/backgrounds/train_ocean_backdrop_lowperf.gdshader",
                "res://shaders/backgrounds/train_snowy_forest_backdrop_lowperf.gdshader",
                "res://shaders/backgrounds/train_parallel_forest_backdrop_lowperf.gdshader",
                "res://shaders/backgrounds/journey_actor_lighting_lowperf.gdshader",
                "res://shaders/backgrounds/journey_prop_lighting_lowperf.gdshader",
                "res://shaders/backgrounds/journey_tyndall_rays_lowperf.gdshader",
                "res://shaders/backgrounds/train_tyndall_rays_lowperf.gdshader",
                "res://shaders/backgrounds/journey_corridor_rest_sky_lowperf.gdshader",
                "res://shaders/cards/melting_paper_burn_lowperf.gdshader",
                "res://shaders/cards/frozen_glaze_lowperf.gdshader",
                "res://shaders/cards/frozen_rim_lowperf.gdshader",
                "res://shaders/backgrounds/journey_corridor_lighting_mobile.gdshader",
                "res://shaders/backgrounds/journey_sky_backdrop_mobile.gdshader",
                "res://shaders/vfx/ascii_crt_frame_lowperf.gdshader",
                "res://shaders/vfx/journey_rest_site_heat_haze_lowperf.gdshader",
            ];

            Texture2D? voronoiLut = ResourceLoader.Load<Texture2D>(NFrozenCardOverlay.VoronoiLutPath);
            Assert(voronoiLut != null && GodotObject.IsInstanceValid(voronoiLut),
                $"Missing Voronoi LUT texture: {NFrozenCardOverlay.VoronoiLutPath}");
            Assert(voronoiLut!.GetWidth() == 256 && voronoiLut.GetHeight() == 256,
                $"Expected 256x256 Voronoi LUT, got {voronoiLut.GetWidth()}x{voronoiLut.GetHeight()}");

            var smokeVp = new SubViewport
            {
                Size = new Vector2I(64, 64),
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                TransparentBg = true,
            };
            var smokeRect = new ColorRect { Size = new Vector2(64f, 64f), Color = Colors.White };
            smokeVp.AddChild(smokeRect);
            AddChild(smokeVp);
            try
            {
                foreach (string shaderPath in allLightweightShaders)
                {
                    Assert(ResourceLoader.Exists(shaderPath), $"Shader missing in PCK: {shaderPath}");
                    Shader? sh = ResourceLoader.Load<Shader>(shaderPath);
                    Assert(sh != null && GodotObject.IsInstanceValid(sh), $"Failed to load shader: {shaderPath}");
                    var mat = new ShaderMaterial { Shader = sh };
                    if (shaderPath.Contains("frozen_", StringComparison.Ordinal))
                        mat.SetShaderParameter("voronoi_lut", voronoiLut);
                    smokeRect.Material = mat;
                    await WaitRenderFrames(2);
                    using Image img = smokeVp.GetTexture().GetImage();
                    Assert(img != null && img.GetWidth() == 64, $"Smoke capture failed: {shaderPath}");
                    for (int y = 0; y < 64; y += 8)
                    {
                        for (int x = 0; x < 64; x += 8)
                        {
                            Color c = img!.GetPixel(x, y);
                            Assert(float.IsFinite(c.R) && float.IsFinite(c.G) && float.IsFinite(c.B) && float.IsFinite(c.A),
                                $"Non-finite pixel in {shaderPath} at ({x},{y})");
                        }
                    }
                }
                GD.Print($"[LowPerfCompare] Compiled & rendered all {allLightweightShaders.Length}/19 lightweight shaders with 0 non-finite pixels.");
            }
            finally
            {
                smokeVp.QueueFree();
            }

            // 3. Encounter ExtraAssetPaths checks
            ThingsPerfProfile.ForceLowPerfForProbe = false;
            var smEnc = ModelDb.Encounter<ThingsSunAndMoonBossEncounter>();
            var ibEnc = ModelDb.Encounter<ThingsImaginationBeastBossEncounter>();
            string[] smStdAssets = smEnc.ExtraAssetPaths.ToArray();
            string[] ibStdAssets = ibEnc.ExtraAssetPaths.ToArray();
            Assert(smStdAssets.Contains("res://shaders/backgrounds/sun_and_moon_sea_backdrop.gdshader"), "SM std sea shader missing");
            Assert(ibStdAssets.Contains("res://shaders/monsters/imagination_beast_doodle.gdshader"), "IB std doodle shader missing");
            Assert(ibStdAssets.Contains("res://shaders/backgrounds/journey_tyndall_rays.gdshader"), "IB std tyndall shader missing");

            Assert(ibStdAssets.Contains(NAsciiCrtScreenOverlay.ShaderPath), "IB std ASCII CRT shader missing");
            Assert(!ibStdAssets.Contains(NAsciiCrtLowPerfFrameOverlay.ShaderPath), "IB std should not preload lowperf ASCII CRT shader");

            ThingsPerfProfile.ForceLowPerfForProbe = true;
            string[] smLowAssets = smEnc.ExtraAssetPaths.ToArray();
            string[] ibLowAssets = ibEnc.ExtraAssetPaths.ToArray();
            Assert(smLowAssets.Contains("res://shaders/backgrounds/sun_and_moon_sea_backdrop_lowperf.gdshader"), "SM lowperf sea shader missing");
            Assert(smLowAssets.Contains("res://shaders/backgrounds/sun_and_moon_celestial_orb_lowperf.gdshader"), "SM lowperf orb shader missing");
            Assert(smLowAssets.Contains("res://shaders/backgrounds/sun_and_moon_tidal_wave_lowperf.gdshader"), "SM lowperf wave shader missing");
            Assert(ibLowAssets.Contains("res://shaders/monsters/imagination_beast_doodle_lowperf.gdshader"), "IB lowperf doodle shader missing");
            Assert(ibLowAssets.Contains("res://shaders/backgrounds/journey_tyndall_rays_lowperf.gdshader"), "IB lowperf tyndall shader missing");
            Assert(ibLowAssets.Contains(NAsciiCrtLowPerfFrameOverlay.ShaderPath), "IB lowperf ASCII CRT frame shader missing");
            Assert(!ibLowAssets.Contains(NAsciiCrtScreenOverlay.ShaderPath), "IB lowperf should not preload BackBufferCopy ASCII CRT shader");
            Assert(!ibLowAssets.Contains("res://shaders/monsters/imagination_beast_doodle.gdshader"), "IB lowperf should not preload full doodle shader");
            Assert(!ibLowAssets.Contains("res://shaders/backgrounds/journey_tyndall_rays.gdshader"), "IB lowperf should not preload full tyndall shader");
            Assert(!smLowAssets.Contains("res://shaders/backgrounds/sun_and_moon_sea_backdrop.gdshader"), "SM lowperf should not preload full sea shader");
            Assert(!smLowAssets.Contains("res://shaders/backgrounds/sun_and_moon_celestial_orb.gdshader"), "SM lowperf should not preload full orb shader");
            Assert(!smLowAssets.Contains("res://shaders/backgrounds/sun_and_moon_tidal_wave.gdshader"), "SM lowperf should not preload full wave shader");
            GD.Print("[LowPerfCompare] Encounter ExtraAssetPaths switch checks: PASS");

            // Helper for exact frame capture + non-blank / finite audit
            async Task<(float R, float G, float B)> CaptureAsync(SubViewport vp, string fileName, int w, int h)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using Image img = vp.GetTexture().GetImage();
                Assert(img != null && img.GetWidth() == w && img.GetHeight() == h, $"[{fileName}] Bad size");
                double sr = 0, sg = 0, sb = 0;
                int samples = 0, nonBlack = 0;
                for (int y = 0; y < h; y += 8)
                {
                    for (int x = 0; x < w; x += 8)
                    {
                        Color c = img!.GetPixel(x, y);
                        Assert(float.IsFinite(c.R) && float.IsFinite(c.G) && float.IsFinite(c.B) && float.IsFinite(c.A),
                            $"[{fileName}] Non-finite pixel ({x},{y})");
                        sr += c.R; sg += c.G; sb += c.B;
                        if (c.R + c.G + c.B > 0.04f) nonBlack++;
                        samples++;
                    }
                }
                string full = Path.Combine(outputDir, fileName);
                Assert(img!.SavePng(full) == Error.Ok, $"Failed to save {full}");
                Assert(nonBlack > samples / 4, $"[{fileName}] Mostly black ({nonBlack}/{samples})");
                return ((float)(sr / samples), (float)(sg / samples), (float)(sb / samples));
            }

            async Task<double> MeasureAvgFrameMsAsync(SubViewport vp, Action<int> step, int warmup = 4, int frames = 16)
            {
                for (int i = 0; i < warmup; i++)
                {
                    step(i);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                }
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < frames; i++)
                {
                    step(warmup + i);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                }
                sw.Stop();
                _ = vp;
                return sw.Elapsed.TotalMilliseconds / frames;
            }

            // 4. Imagination Beast (Corridor + Doodle Whale + Live Toggle false -> true -> false)
            {
                ThingsPerfProfile.ForceLowPerfForProbe = false;
                var vp = new SubViewport
                {
                    Size = new Vector2I(1280, 600),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(vp);
                try
                {
                    var root = new Control { Size = new Vector2(1280f, 600f) };
                    vp.AddChild(root);

                    var bg = GD.Load<PackedScene>(
                        "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn")
                        .Instantiate<NJourneyCorridorBackground>();
                    var bgLayer = GD.Load<PackedScene>(
                        "res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_bg_00_a.tscn")
                        .Instantiate<Control>();
                    bgLayer.Visible = true;
                    bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
                    var fgLayer = GD.Load<PackedScene>(
                        "res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_fg_a.tscn")
                        .Instantiate<Control>();
                    fgLayer.Visible = true;
                    bg.GetNode<Control>("Foreground").AddChild(fgLayer);

                    bg.Position = new Vector2(640f, 300f);
                    float fitScale = 1280f / NJourneyCorridorBackground.SegmentNominalWidth;
                    bg.Scale = new Vector2(fitScale, fitScale);
                    root.AddChild(bg);
                    bg.SetDeterministicTime(2.5f);

                    ShaderMaterial whaleMat = (ShaderMaterial)GD.Load<ShaderMaterial>(
                        "res://materials/monsters/imagination_beast_doodle.tres").Duplicate();
                    Texture2D? starrySkin = ResourceLoader.Load<Texture2D>(
                        ImaginationCorridorStyleSpec.StarryNight.SpineSkinTexPath!);
                    Assert(starrySkin != null && GodotObject.IsInstanceValid(starrySkin), "Starry whale skin texture missing");
                    var whaleRect = new TextureRect
                    {
                        Texture = starrySkin,
                        Material = whaleMat,
                        Position = new Vector2(815f, 110f),
                        Size = new Vector2(410f, 380f),
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    };
                    root.AddChild(whaleRect);

                    await WaitRenderFrames(3);
                    TextureRect? interior = FindFirstChildNamed<TextureRect>(bg, "CorridorInterior");
                    Assert(interior != null, "CorridorInterior missing");
                    Rect2 ir = interior!.GetGlobalRect();
                    if (ir.Size.X > 10f && ir.Size.Y > 10f)
                    {
                        float s = MathF.Min(1280f / ir.Size.X, 600f / ir.Size.Y);
                        bg.Scale *= s;
                        await WaitRenderFrames(1);
                        bg.Position += (new Vector2(640f, 300f) - interior.GetGlobalRect().GetCenter());
                    }

                    var interiorMat = (ShaderMaterial)interior.Material;
                    var tyndallBack = FindFirstChildNamed<ColorRect>(bg, "TyndallShaftsBack");
                    var tyndallMat = tyndallBack?.Material as ShaderMaterial;
                    var motes = FindFirstChildNamed<CpuParticles2D>(bg, "SunbeamDustMotes");
                    int baseMoteAmount = motes?.Amount ?? -1;

                    // Standard Starry Night (100%)
                    bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.StarryNight, true, 1.0f, surge: 0.35f, instant: true);
                    whaleMat.SetShaderParameter("starry_intensity", 1.0f);
                    whaleMat.SetShaderParameter("time_sec", 2.5f);
                    bg._Process(0.016);
                    await WaitRenderFrames(3);
                    Assert(interiorMat.Shader!.ResourcePath == "res://shaders/backgrounds/journey_corridor_steady_starry.gdshader",
                        $"IB std corridor shader mismatch: {interiorMat.Shader.ResourcePath}");
                    Assert(tyndallMat?.Shader?.ResourcePath == "res://shaders/backgrounds/journey_tyndall_rays.gdshader",
                        $"IB std tyndall shader mismatch: {tyndallMat?.Shader?.ResourcePath}");
                    Assert(whaleMat.Shader!.ResourcePath == "res://shaders/monsters/imagination_beast_doodle.gdshader",
                        $"IB std doodle shader mismatch: {whaleMat.Shader.ResourcePath}");
                    await CaptureAsync(vp, "imagination_starry_std.png", 1280, 600);
                    double ibStdMs = await MeasureAvgFrameMsAsync(vp, i =>
                    {
                        float t = 2.5f + i * 0.05f;
                        bg.SetDeterministicTime(t);
                        whaleMat.SetShaderParameter("time_sec", t);
                    });

                    // ASCII Standard (full BackBufferCopy CRT)
                    whaleRect.Visible = false;
                    bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.Ascii, true, 1.0f, surge: 0.25f, instant: true);
                    bg.SetDeterministicTime(2.5f);
                    await WaitRenderFrames(3);
                    await CaptureAsync(vp, "imagination_ascii_std.png", 1280, 600);

                    // Realism Standard (hide atlas overlay so corridor comparison is full-bleed)
                    bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.Realism, true, 1.0f, surge: 0.1f, instant: true);
                    whaleMat.SetShaderParameter("style_motion_mode", ImaginationCorridorStyleSpec.Realism.MotionMode);
                    bg.SetDeterministicTime(2.5f);
                    await WaitRenderFrames(3);
                    await CaptureAsync(vp, "imagination_realism_std.png", 1280, 600);

                    // Live toggle ON -> Low-Perf!
                    ThingsPerfProfile.ForceLowPerfForProbe = true;
                    ThingsPerfProfile.SyncMaterialShaderVariant(
                        whaleMat,
                        "res://shaders/monsters/imagination_beast_doodle.gdshader",
                        "res://shaders/monsters/imagination_beast_doodle_lowperf.gdshader");
                    await WaitRenderFrames(3);
                    Assert(interiorMat.Shader!.ResourcePath == "res://shaders/backgrounds/journey_corridor_lighting_mobile.gdshader",
                        $"IB low corridor shader mismatch: {interiorMat.Shader.ResourcePath}");
                    Assert(tyndallMat?.Shader?.ResourcePath == "res://shaders/backgrounds/journey_tyndall_rays_lowperf.gdshader",
                        $"IB low tyndall shader mismatch: {tyndallMat?.Shader?.ResourcePath}");
                    Assert(whaleMat.Shader!.ResourcePath == "res://shaders/monsters/imagination_beast_doodle_lowperf.gdshader",
                        $"IB low doodle shader mismatch: {whaleMat.Shader.ResourcePath}");
                    int lowMoteAmount = motes?.Amount ?? -1;
                    if (motes != null)
                        Assert(lowMoteAmount < baseMoteAmount, $"Expected SunbeamDustMotes scaled down: {lowMoteAmount} vs {baseMoteAmount}");
                    await CaptureAsync(vp, "imagination_realism_low.png", 1280, 600);

                    // ASCII Low-Perf (zero-BackBufferCopy CRT bezel + reactive degauss ring)
                    bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.Ascii, true, 1.0f, surge: 0.25f, instant: true);
                    bg.SetDeterministicTime(2.5f);
                    await WaitRenderFrames(3);
                    Node? lowCrtNode = bg.AsciiCrtLowPerfFrameOverlay;
                    Assert(bg.AsciiCrtLowPerfFrameOverlay != null && bg.AsciiCrtLowPerfFrameOverlay.Visible && bg.AsciiCrtLowPerfFrameOverlay.Intensity >= 0.98f,
                        "Expected NAsciiCrtLowPerfFrameOverlay active in Low-Perf ASCII mode.");
                    Assert(lowCrtNode is not BackBufferCopy,
                        "NAsciiCrtLowPerfFrameOverlay must not inherit BackBufferCopy.");
                    await CaptureAsync(vp, "imagination_ascii_low.png", 1280, 600);
                    NAsciiCrtScreenOverlay.TriggerActiveDegauss(1.0f);
                    bg.AsciiCrtLowPerfFrameOverlay!.SetDeterministicTime(null);
                    bg.AsciiCrtLowPerfFrameOverlay!._Process(0.14);
                    bg.AsciiCrtLowPerfFrameOverlay!.SetDeterministicTime(2.64f);
                    await WaitRenderFrames(2);
                    await CaptureAsync(vp, "imagination_ascii_low_degauss.png", 1280, 600);

                    // Starry Night Low-Perf (with whale doodle shader overlay visible again!)
                    whaleRect.Visible = true;
                    bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.StarryNight, true, 1.0f, surge: 0.35f, instant: true);
                    whaleMat.SetShaderParameter("style_motion_mode", 0.0f);
                    bg.SetDeterministicTime(2.5f);
                    whaleMat.SetShaderParameter("time_sec", 2.5f);
                    await WaitRenderFrames(3);
                    await CaptureAsync(vp, "imagination_starry_low.png", 1280, 600);
                    double ibLowMs = await MeasureAvgFrameMsAsync(vp, i =>
                    {
                        float t = 2.5f + i * 0.05f;
                        bg.SetDeterministicTime(t);
                        whaleMat.SetShaderParameter("time_sec", t);
                    });

                    // Live toggle OFF -> exact restoration!
                    ThingsPerfProfile.ForceLowPerfForProbe = false;
                    ThingsPerfProfile.SyncMaterialShaderVariant(
                        whaleMat,
                        "res://shaders/monsters/imagination_beast_doodle.gdshader",
                        "res://shaders/monsters/imagination_beast_doodle_lowperf.gdshader");
                    await WaitRenderFrames(2);
                    Assert(interiorMat.Shader!.ResourcePath == "res://shaders/backgrounds/journey_corridor_steady_starry.gdshader",
                        $"IB live toggle OFF failed to restore full corridor shader (got {interiorMat.Shader.ResourcePath}).");
                    Assert(tyndallMat?.Shader?.ResourcePath == "res://shaders/backgrounds/journey_tyndall_rays.gdshader",
                        "IB live toggle OFF failed to restore full tyndall shader.");
                    if (motes != null)
                        Assert(motes.Amount == baseMoteAmount, $"Expected SunbeamDustMotes restored to {baseMoteAmount}, got {motes.Amount}");

                    GD.Print($"[LowPerfCompare] ImaginationBeast PASS (motes={baseMoteAmount}->{lowMoteAmount}->{motes?.Amount ?? -1}, std={ibStdMs:F2}ms low={ibLowMs:F2}ms)");
                }
                finally
                {
                    vp.QueueFree();
                }
            }

            // 5. Sun & Moon Eclipse + Tidal Wave (Standard vs Low-Perf + 24 animation frames)
            {
                ThingsPerfProfile.ForceLowPerfForProbe = false;
                var vp = new SubViewport
                {
                    Size = new Vector2I(1280, 720),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(vp);
                try
                {
                    var world = new Control { Size = new Vector2(1280f, 720f) };
                    vp.AddChild(world);
                    var bgAssets = new BackgroundAssets("things_sun_and_moon_boss_encounter", new Rng(909UL));
                    var bgNode = NCombatBackground.Create(bgAssets);
                    bgNode.Position = new Vector2(640f, 360f);
                    float s = 1280f / 1920f;
                    bgNode.Scale = new Vector2(s, s);
                    world.AddChild(bgNode);
                    await WaitRenderFrames(4);
                    var rig = NSunAndMoonBossBackground.Current;
                    Assert(rig != null, "NSunAndMoonBossBackground.Current missing");

                    void ApplyEclipseState(float t)
                    {
                        rig!.SetDeterministicVisualState(
                            timeSec: t,
                            travelOffset: t * 0.14f,
                            moonRise: 1.0f,
                            bloodMoon: 0.20f,
                            luminance: 1.45f,
                            tideLevel: 0.48f,
                            tideFlowTime: t * 1.15f,
                            deckWetness: 0.45f,
                            dawnProgress: 0.25f,
                            sunDaylightMix: 0.35f,
                            sunRise: 1.0f,
                            sunLuminance: 1.65f,
                            eclipseMix: 0.94f,
                            eclipseConvergence: 1.0f,
                            diamondRingPulse: 0.62f + 0.18f * MathF.Sin(t * MathF.Tau / 2.4f),
                            syzygyLevel: 0.72f);
                    }

                    ApplyEclipseState(1.2f);
                    await WaitRenderFrames(3);
                    await CaptureAsync(vp, "sunmoon_eclipse_std.png", 1280, 720);
                    double smStdMs = await MeasureAvgFrameMsAsync(vp, i => ApplyEclipseState(1.2f + i * 0.05f));

                    string smAnimDir = Path.Combine(outputDir, "anim_sunmoon");
                    Directory.CreateDirectory(smAnimDir);
                    for (int f = 0; f < 24; f++)
                    {
                        ApplyEclipseState(f * 0.10f);
                        await CaptureAsync(vp, Path.Combine("anim_sunmoon", $"std_{f:D2}.png"), 1280, 720);
                    }

                    // Live toggle ON -> Low-Perf!
                    ThingsPerfProfile.ForceLowPerfForProbe = true;
                    ApplyEclipseState(1.2f);
                    await WaitRenderFrames(3);
                    // Verify at least the 3 lowperf shaders are actually bound inside bgNode
                    var boundLowShaders = new HashSet<string>(StringComparer.Ordinal);
                    CollectShaderPaths(bgNode, boundLowShaders);
                    Assert(boundLowShaders.Contains("res://shaders/backgrounds/sun_and_moon_sea_backdrop_lowperf.gdshader"), "SM live lowperf sea shader not active");
                    Assert(boundLowShaders.Contains("res://shaders/backgrounds/sun_and_moon_celestial_orb_lowperf.gdshader"), "SM live lowperf orb shader not active");
                    Assert(boundLowShaders.Contains("res://shaders/backgrounds/sun_and_moon_tidal_wave_lowperf.gdshader"), "SM live lowperf tidal wave shader not active");

                    await CaptureAsync(vp, "sunmoon_eclipse_low.png", 1280, 720);
                    double smLowMs = await MeasureAvgFrameMsAsync(vp, i => ApplyEclipseState(1.2f + i * 0.05f));
                    for (int f = 0; f < 24; f++)
                    {
                        ApplyEclipseState(f * 0.10f);
                        await CaptureAsync(vp, Path.Combine("anim_sunmoon", $"low_{f:D2}.png"), 1280, 720);
                    }

                    // Live toggle OFF -> verify restoration
                    ThingsPerfProfile.ForceLowPerfForProbe = false;
                    await WaitRenderFrames(2);
                    var restoredShaders = new HashSet<string>(StringComparer.Ordinal);
                    CollectShaderPaths(bgNode, restoredShaders);
                    Assert(restoredShaders.Contains("res://shaders/backgrounds/sun_and_moon_sea_backdrop.gdshader"), "SM live toggle OFF failed to restore sea shader");
                    Assert(restoredShaders.Contains("res://shaders/backgrounds/sun_and_moon_celestial_orb.gdshader"), "SM live toggle OFF failed to restore orb shader");
                    GD.Print($"[LowPerfCompare] SunAndMoon Eclipse PASS (std={smStdMs:F2}ms low={smLowMs:F2}ms, 24 anim pairs saved)");
                }
                finally
                {
                    vp.QueueFree();
                }
            }

            // 6. Journey Trains (Coastal Ocean, Snowy Forest, Parallel Forest — Standard vs Low-Perf)
            (string Tag, string Folder, string ExpectedLowShader)[] trainCases =
            [
                ("ocean", "journey_train_intact", "res://shaders/backgrounds/train_ocean_backdrop_lowperf.gdshader"),
                ("snow", "journey_train_snow_forest_intact", "res://shaders/backgrounds/train_snowy_forest_backdrop_lowperf.gdshader"),
                ("parallel", "journey_train_parallel_forest_open_deck", "res://shaders/backgrounds/train_parallel_forest_backdrop_lowperf.gdshader"),
            ];
            foreach (var tc in trainCases)
            {
                ThingsPerfProfile.ForceLowPerfForProbe = false;
                var vp = new SubViewport
                {
                    Size = new Vector2I(1280, 600),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(vp);
                try
                {
                    var root = new Control { Size = new Vector2(1280f, 600f) };
                    vp.AddChild(root);
                    var bg = GD.Load<PackedScene>($"res://scenes/backgrounds/{tc.Folder}/{tc.Folder}_background.tscn")
                        .Instantiate<NJourneyTrainBackground>();
                    var bgL = GD.Load<PackedScene>($"res://scenes/backgrounds/{tc.Folder}/layers/{tc.Folder}_bg_00_a.tscn")
                        .Instantiate<Control>();
                    bgL.Visible = true;
                    bg.GetNode<Control>("Layer_00").AddChild(bgL);
                    var fgL = GD.Load<PackedScene>($"res://scenes/backgrounds/{tc.Folder}/layers/{tc.Folder}_fg_a.tscn")
                        .Instantiate<Control>();
                    fgL.Visible = true;
                    bg.GetNode<Control>("Foreground").AddChild(fgL);
                    bg.Position = new Vector2(640f, 300f);
                    float fit = 1280f / 2764.8f;
                    bg.Scale = new Vector2(fit, fit);
                    root.AddChild(bg);
                    bg.SetDeterministicState(3.2f, 0.42f);
                    await WaitRenderFrames(3);
                    await CaptureAsync(vp, $"train_{tc.Tag}_std.png", 1280, 600);

                    ThingsPerfProfile.ForceLowPerfForProbe = true;
                    bg.SetDeterministicState(3.2f, 0.42f);
                    await WaitRenderFrames(3);
                    var trainShaders = new HashSet<string>(StringComparer.Ordinal);
                    CollectShaderPaths(bg, trainShaders);
                    Assert(trainShaders.Contains(tc.ExpectedLowShader), $"Train {tc.Tag} missing expected lowperf shader: {tc.ExpectedLowShader}");
                    await CaptureAsync(vp, $"train_{tc.Tag}_low.png", 1280, 600);

                    ThingsPerfProfile.ForceLowPerfForProbe = false;
                    await WaitRenderFrames(1);
                    GD.Print($"[LowPerfCompare] Train '{tc.Tag}' PASS ({Path.GetFileName(tc.ExpectedLowShader)})");
                }
                finally
                {
                    vp.QueueFree();
                }
            }

            // 7. Journey Corridor Rest Site Sky (56-tap standard vs 4-band early-exit lowperf)
            {
                ThingsPerfProfile.ForceLowPerfForProbe = false;
                var vp = new SubViewport
                {
                    Size = new Vector2I(1280, 720),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(vp);
                try
                {
                    var site = GD.Load<PackedScene>("res://scenes/rest_site/things_journey_corridor_rest_site.tscn")
                        .Instantiate<Control>();
                    float s = 1280f / 1920f;
                    site.Scale = new Vector2(s, s);
                    vp.AddChild(site);
                    await WaitRenderFrames(3);
                    var skyOverlay = site.GetNode<CanvasItem>("CorridorSkyCloudsOverlay");
                    var skyMat = (ShaderMaterial)skyOverlay.Material;
                    skyMat.SetShaderParameter("mood_weights", new Vector3(0f, 1f, 0f)); // Dusk cloud sea
                    skyMat.SetShaderParameter("time_sec", 2.0f);
                    await WaitRenderFrames(3);
                    await CaptureAsync(vp, "rest_corridor_std.png", 1280, 720);
                    double restStdMs = await MeasureAvgFrameMsAsync(vp, i => skyMat.SetShaderParameter("time_sec", 2.0f + i * 0.05f));

                    ThingsPerfProfile.ForceLowPerfForProbe = true;
                    bool swapped = ThingsPerfProfile.SyncMaterialShaderVariant(
                        skyMat,
                        "res://shaders/backgrounds/journey_corridor_rest_sky.gdshader",
                        "res://shaders/backgrounds/journey_corridor_rest_sky_lowperf.gdshader");
                    Assert(swapped, "Corridor rest sky shader failed to swap to lowperf");
                    if (site.GetNodeOrNull<CanvasItem>("RestSiteLighting/BrazierHeatHaze") is { } haze &&
                        haze.Material is ShaderMaterial hazeMat)
                    {
                        bool hazeSwapped = ThingsPerfProfile.SyncMaterialShaderVariant(
                            hazeMat,
                            "res://shaders/backgrounds/journey_rest_site_heat_haze.gdshader",
                            "res://shaders/vfx/journey_rest_site_heat_haze_lowperf.gdshader");
                        Assert(hazeSwapped, "Corridor rest site BrazierHeatHaze failed to swap to zero-backbuffer lowperf shimmer");
                        hazeMat.SetShaderParameter("time_sec", 2.0f);
                        haze.Visible = true;
                    }
                    skyMat.SetShaderParameter("mood_weights", new Vector3(0f, 1f, 0f));
                    skyMat.SetShaderParameter("time_sec", 2.0f);
                    await WaitRenderFrames(3);
                    await CaptureAsync(vp, "rest_corridor_low.png", 1280, 720);
                    double restLowMs = await MeasureAvgFrameMsAsync(vp, i => skyMat.SetShaderParameter("time_sec", 2.0f + i * 0.05f));
                    GD.Print($"[LowPerfCompare] CorridorRestSite sky PASS (std={restStdMs:F2}ms low={restLowMs:F2}ms)");
                }
                finally
                {
                    vp.QueueFree();
                }
            }

            // 8. Real Afflicted Hand Cards: NMeltingCardOverlay (real transparent burn hole!) + NFrozenCardOverlay (Voronoi LUT)
            {
                ThingsPerfProfile.ForceLowPerfForProbe = false;
                var (state, _) = SunAndMoonScenario(playerCount: 1, ascension: 0, seed: "lowperf-card-compare");
                var p0 = state.Players[0];
                var meltCard = state.CreateCard<Bash>(p0);
                var frozenCard = state.CreateCard<DefendIronclad>(p0);
                await CardCmd.Afflict<ThingsMelting>(meltCard, 1m);
                await CardCmd.Afflict<ThingsFrozen>(frozenCard, 1m); // cracked stage 1 highlights Voronoi fracture lines!

                var vp = new SubViewport
                {
                    Size = new Vector2I(920, 560),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(vp);
                try
                {
                    // Vivid teal-cyan backdrop so the real transparent burning hole is mathematically unmistakable!
                    var bgColor = new Color(0.08f, 0.72f, 0.88f, 1.0f);
                    vp.AddChild(new ColorRect { Size = new Vector2(920f, 560f), Color = bgColor });
                    // Subtle diagonal stripe hint behind cards
                    string eclPath = Path.Combine(outputDir, "sunmoon_eclipse_std.png");
                    var cardScene = GD.Load<PackedScene>("res://scenes/cards/card.tscn");
                    var nMelt = cardScene.Instantiate<NCard>();
                    nMelt.Model = meltCard;
                    nMelt.Position = new Vector2(250f, 280f);
                    var nFroz = cardScene.Instantiate<NCard>();
                    nFroz.Model = frozenCard;
                    nFroz.Position = new Vector2(670f, 280f);
                    vp.AddChild(nMelt);
                    vp.AddChild(nFroz);
                    await WaitRenderFrames(3);
                    nMelt.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
                    nFroz.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
                    await WaitRenderFrames(4);

                    NMeltingCardOverlay? ovMelt = FindFirstChildOfType<NMeltingCardOverlay>(nMelt);
                    if (ovMelt == null)
                    {
                        ovMelt = GD.Load<PackedScene>(ModelDb.Affliction<ThingsMelting>().OverlayPath).Instantiate<NMeltingCardOverlay>();
                        (nMelt.OverlayContainer ?? (Node)nMelt).AddChild(ovMelt);
                    }
                    NFrozenCardOverlay? ovFroz = FindFirstChildOfType<NFrozenCardOverlay>(nFroz);
                    if (ovFroz == null)
                    {
                        ovFroz = GD.Load<PackedScene>(ModelDb.Affliction<ThingsFrozen>().OverlayPath).Instantiate<NFrozenCardOverlay>();
                        (nFroz.OverlayContainer ?? (Node)nFroz).AddChild(ovFroz);
                    }
                    ovMelt.AttachBurnViewport();
                    ovFroz.ApplyThawVisualState(1);
                    var holeCenter = new Vector2(0.62f, 0.36f);
                    ovMelt.SetDeterministicBurn(0.16f, 1.15f, timeSeconds: 1.4f, burnCenterUv: holeCenter, burnSeed: 0.37f);
                    ovFroz.SetDeterministicTime(1.4f);
                    await WaitRenderFrames(4);

                    SubViewport? burnVp = FindFirstChildNamed<SubViewport>(nMelt, "MeltingBurnSubViewport");
                    Assert(burnVp != null, "MeltingBurnSubViewport not found");
                    Assert(burnVp!.RenderTargetUpdateMode == SubViewport.UpdateMode.Once,
                        $"Expected UpdateMode.Once on MeltingBurnSubViewport, got {burnVp.RenderTargetUpdateMode}");
                    Assert(burnVp.Size == new Vector2I(570, 750),
                        $"Expected 570x750 in Standard mode, got {burnVp.Size}");

                    // Sample cyan hole pixel through Standard card
                    using (Image probeStd = vp.GetTexture().GetImage())
                    {
                        // Card origin is (250, 280), viewport visual size 380x500 centered on card
                        int hx = (int)(250f + (holeCenter.X - 0.5f) * 380f);
                        int hy = (int)(280f + (holeCenter.Y - 0.5f) * 500f);
                        Color hc = probeStd.GetPixel(hx, hy);
                        Assert(hc.B > 0.72f && hc.G > 0.58f && hc.R < 0.25f,
                            $"Standard melting burn hole not transparent at ({hx},{hy}): {hc}");
                        GD.Print($"[LowPerfCompare] Standard burn hole pixel ({hx},{hy}) = ({hc.R:F2},{hc.G:F2},{hc.B:F2}) [transparent PASS]");
                    }

                    // Overlay Eclipse backdrop nicely behind cards for pretty side-by-side comparison PNGs & GIF!
                    TextureRect? prettyBg = null;
                    if (File.Exists(eclPath))
                    {
                        using Image bgImg = Image.LoadFromFile(eclPath);
                        prettyBg = new TextureRect
                        {
                            Texture = ImageTexture.CreateFromImage(bgImg),
                            Size = new Vector2(920f, 560f),
                            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                        };
                        vp.AddChild(prettyBg);
                        vp.MoveChild(prettyBg, 1);
                    }
                    await WaitRenderFrames(2);
                    await CaptureAsync(vp, "cards_std.png", 920, 560);

                    string cardAnimDir = Path.Combine(outputDir, "anim_cards");
                    Directory.CreateDirectory(cardAnimDir);
                    for (int f = 0; f < 20; f++)
                    {
                        float t = f * 0.10f;
                        float rad = 0.08f + 0.14f * (0.5f - 0.5f * MathF.Cos(f * MathF.Tau / 20f));
                        ovMelt.SetDeterministicBurn(rad, 1.15f, timeSeconds: t, burnCenterUv: holeCenter, burnSeed: 0.37f);
                        ovFroz.SetDeterministicTime(t);
                        await CaptureAsync(vp, Path.Combine("anim_cards", $"std_{f:D2}.png"), 920, 560);
                    }

                    // Live toggle ON -> Low-Perf! Verify 380x500 (-55.6% fillrate/VRAM), lowperf shaders, AND transparent hole!
                    ThingsPerfProfile.ForceLowPerfForProbe = true;
                    ovMelt.SetDeterministicBurn(0.16f, 1.15f, timeSeconds: 1.4f, burnCenterUv: holeCenter, burnSeed: 0.37f);
                    ovFroz.SetDeterministicTime(1.4f);
                    await WaitRenderFrames(4);

                    Assert(burnVp.Size == new Vector2I(380, 500),
                        $"Expected 380x500 in Low-Perf mode, got {burnVp.Size}");
                    Assert(burnVp.RenderTargetUpdateMode == SubViewport.UpdateMode.Once,
                        $"Expected UpdateMode.Once in Low-Perf mode, got {burnVp.RenderTargetUpdateMode}");

                    var cardLowShaders = new HashSet<string>(StringComparer.Ordinal);
                    CollectShaderPaths(nMelt, cardLowShaders);
                    CollectShaderPaths(nFroz, cardLowShaders);
                    Assert(cardLowShaders.Contains("res://shaders/cards/melting_paper_burn_lowperf.gdshader"), "Melting lowperf shader not active");
                    Assert(cardLowShaders.Contains("res://shaders/cards/frozen_glaze_lowperf.gdshader"), "Frozen glaze lowperf shader not active");
                    Assert(cardLowShaders.Contains("res://shaders/cards/frozen_rim_lowperf.gdshader"), "Frozen rim lowperf shader not active");

                    if (prettyBg != null) prettyBg.Visible = false;
                    await WaitRenderFrames(2);
                    using (Image probeLow = vp.GetTexture().GetImage())
                    {
                        int hx = (int)(250f + (holeCenter.X - 0.5f) * 380f);
                        int hy = (int)(280f + (holeCenter.Y - 0.5f) * 500f);
                        Color hc = probeLow.GetPixel(hx, hy);
                        Assert(hc.B > 0.72f && hc.G > 0.58f && hc.R < 0.25f,
                            $"Low-Perf melting burn hole NOT transparent at ({hx},{hy}): {hc}");
                        GD.Print($"[LowPerfCompare] Low-Perf burn hole pixel ({hx},{hy}) = ({hc.R:F2},{hc.G:F2},{hc.B:F2}) [real hole preserved PASS]");
                    }
                    if (prettyBg != null) prettyBg.Visible = true;
                    await WaitRenderFrames(2);
                    await CaptureAsync(vp, "cards_low.png", 920, 560);

                    for (int f = 0; f < 20; f++)
                    {
                        float t = f * 0.10f;
                        float rad = 0.08f + 0.14f * (0.5f - 0.5f * MathF.Cos(f * MathF.Tau / 20f));
                        ovMelt.SetDeterministicBurn(rad, 1.15f, timeSeconds: t, burnCenterUv: holeCenter, burnSeed: 0.37f);
                        ovFroz.SetDeterministicTime(t);
                        await CaptureAsync(vp, Path.Combine("anim_cards", $"low_{f:D2}.png"), 920, 560);
                    }

                    // Live toggle OFF -> verify 570x750 restored cleanly!
                    ThingsPerfProfile.ForceLowPerfForProbe = false;
                    await WaitRenderFrames(3);
                    Assert(burnVp.Size == new Vector2I(570, 750),
                        $"Expected 570x750 restored after toggle OFF, got {burnVp.Size}");
                    GD.Print("[LowPerfCompare] Cards (Melting 570x750 <-> 380x500 transparent hole + Frozen Voronoi LUT) PASS");
                }
                finally
                {
                    vp.QueueFree();
                }
            }

            GD.Print("Act3 low-perf comparison probe: PASS");
        }
        finally
        {
            ThingsPerfProfile.ForceLowPerfForProbe = prevForce;
            NJourneyCorridorBackground.ForceLightweightImaginationShadersForProbe = prevMobile;
        }
    }

    private static void CollectShaderPaths(Node root, HashSet<string> target)
    {
        if (root is CanvasItem ci &&
            ci.Material is ShaderMaterial sm &&
            GodotObject.IsInstanceValid(sm) &&
            sm.Shader != null &&
            GodotObject.IsInstanceValid(sm.Shader) &&
            !string.IsNullOrEmpty(sm.Shader.ResourcePath))
        {
            target.Add(sm.Shader.ResourcePath);
        }
        int n = root.GetChildCount();
        for (int i = 0; i < n; i++)
            CollectShaderPaths(root.GetChild(i), target);
    }

    private static T? FindFirstChildOfType<T>(Node root) where T : Node
    {
        if (root is T hit)
            return hit;
        int n = root.GetChildCount();
        for (int i = 0; i < n; i++)
        {
            T? found = FindFirstChildOfType<T>(root.GetChild(i));
            if (found != null)
                return found;
        }
        return null;
    }
}
