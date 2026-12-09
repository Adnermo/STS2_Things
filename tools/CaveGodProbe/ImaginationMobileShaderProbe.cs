using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private async Task VerifyImaginationMobileShaders()
    {
        string[] args = OS.GetCmdlineUserArgs();
        int outIdx = Array.IndexOf(args, "--imagination-beast-output");
        string outputDir = (outIdx >= 0 && outIdx + 1 < args.Length)
            ? args[outIdx + 1]
            : Path.GetFullPath("build/imagination-beast-actions/mobile-preview");
        Directory.CreateDirectory(outputDir);

        bool prevOverride = NJourneyCorridorBackground.ForceLightweightImaginationShadersForProbe;
        bool? prevForceLowPerf = ThingsPerfProfile.ForceLowPerfForProbe;
        SubViewport? vp = null;
        try
        {
            // 1. Desktop baseline check: explicitly force Standard mode so default-on low-perf does not skip this assertion.
            NJourneyCorridorBackground.ForceLightweightImaginationShadersForProbe = false;
            ThingsPerfProfile.ForceLowPerfForProbe = false;
            var encounter = ModelDb.Encounter<ThingsImaginationBeastBossEncounter>();
            Assert(!NJourneyCorridorBackground.IsMobileRuntime(),
                "IsMobileRuntime() must return false when ForceLowPerfForProbe is false.");
            string[] desktopAssets = encounter.ExtraAssetPaths.ToArray();
            Assert(desktopAssets.Contains("res://shaders/backgrounds/journey_corridor_lighting.gdshader"),
                "Desktop ExtraAssetPaths must keep full journey_corridor_lighting.gdshader.");
            Assert(desktopAssets.Contains("res://shaders/backgrounds/journey_sky_backdrop.gdshader"),
                "Desktop ExtraAssetPaths must keep full journey_sky_backdrop.gdshader.");
            Assert(desktopAssets.Contains(NAsciiCrtScreenOverlay.ShaderPath),
                "Desktop ExtraAssetPaths must preload full NAsciiCrtScreenOverlay shader.");
            Assert(!desktopAssets.Contains("res://shaders/backgrounds/journey_corridor_lighting_mobile.gdshader"),
                "Desktop ExtraAssetPaths must not preload mobile corridor shader.");
            Assert(!desktopAssets.Contains(NAsciiCrtLowPerfFrameOverlay.ShaderPath),
                "Desktop ExtraAssetPaths must not preload low-perf ASCII CRT frame shader.");

            // 2. Clear explicit ForceLowPerfForProbe, enable mobile probe override & verify ExtraAssetPaths switch to lightweight shaders.
            ThingsPerfProfile.ForceLowPerfForProbe = null;
            NJourneyCorridorBackground.ForceLightweightImaginationShadersForProbe = true;
            Assert(NJourneyCorridorBackground.IsMobileRuntime(),
                "IsMobileRuntime() must return true when ForceLightweightImaginationShadersForProbe is set.");

            string[] mobileAssets = encounter.ExtraAssetPaths.ToArray();
            Assert(mobileAssets.Contains("res://shaders/backgrounds/journey_corridor_lighting_mobile.gdshader"),
                "Mobile ExtraAssetPaths must preload journey_corridor_lighting_mobile.gdshader.");
            Assert(mobileAssets.Contains("res://shaders/backgrounds/journey_sky_backdrop_mobile.gdshader"),
                "Mobile ExtraAssetPaths must preload journey_sky_backdrop_mobile.gdshader.");
            Assert(mobileAssets.Contains(NAsciiCrtLowPerfFrameOverlay.ShaderPath),
                "Mobile/Low-Perf ExtraAssetPaths must preload NAsciiCrtLowPerfFrameOverlay shader.");
            Assert(!mobileAssets.Contains("res://shaders/backgrounds/journey_corridor_lighting.gdshader"),
                "Mobile ExtraAssetPaths must NOT preload full 3,229-line corridor uber-shader.");
            Assert(!mobileAssets.Contains("res://shaders/backgrounds/journey_sky_backdrop.gdshader"),
                "Mobile ExtraAssetPaths must NOT preload full 1,918-line sky uber-shader.");
            Assert(!mobileAssets.Contains(NAsciiCrtScreenOverlay.ShaderPath),
                "Mobile/Low-Perf ExtraAssetPaths must NOT preload BackBufferCopy NAsciiCrtScreenOverlay shader.");

            // 3. Instantiate actual Imagination Beast corridor scene inside a 1280x600 (32:15) SubViewport.
            vp = new SubViewport
            {
                Size = new Vector2I(1280, 600),
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                RenderTargetClearMode = SubViewport.ClearMode.Always,
                TransparentBg = false,
            };
            AddChild(vp);

            var bgRoot = new Control { Size = new Vector2(1280f, 600f) };
            vp.AddChild(bgRoot);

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
            bgRoot.AddChild(bg);
            bg.SetDeterministicTime(2.5f);

            await WaitRenderFrames(3);

            // Auto-center CorridorInterior rect inside 1280x600 viewport if segment origin differs from center.
            TextureRect? interior = FindFirstChildNamed<TextureRect>(bg, "CorridorInterior");
            Assert(interior != null, "CorridorInterior node not found in Imagination Beast background.");
            Rect2 ir = interior!.GetGlobalRect();
            if (ir.Size.X > 10f && ir.Size.Y > 10f)
            {
                float sx = 1280f / ir.Size.X;
                float sy = 600f / ir.Size.Y;
                float s = MathF.Min(sx, sy);
                bg.Scale *= s;
                await WaitRenderFrames(1);
                Rect2 ir2 = interior.GetGlobalRect();
                bg.Position += (new Vector2(640f, 300f) - ir2.GetCenter());
            }

            // 4. Verify initial base shaders before style activation.
            var interiorMat = interior.Material as ShaderMaterial;
            Assert(interiorMat?.Shader != null, "CorridorInterior missing ShaderMaterial.");
            TextureRect? skyRect = FindFirstChildNamed<TextureRect>(bg, "SkyBackdrop");
            ColorRect? skyColorRect = skyRect == null ? FindFirstChildNamed<ColorRect>(bg, "SkyBackdrop") : null;
            ShaderMaterial? skyMat = (skyRect?.Material ?? skyColorRect?.Material) as ShaderMaterial;
            Assert(skyMat?.Shader != null, "SkyBackdrop missing ShaderMaterial.");
            GD.Print($"[MobileProbe] Initial shaders: corridor={interiorMat!.Shader!.ResourcePath}, sky={skyMat!.Shader!.ResourcePath}");

            // 5. Activate Starry Night at 33% -> triggers EnsureImaginationStyleRuntimeReady() on mobile path.
            bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.StarryNight, true, 0.33f, surge: 0.45f, instant: true);
            bg._Process(0.016);
            await WaitRenderFrames(3);

            Assert(interiorMat.Shader!.ResourcePath == "res://shaders/backgrounds/journey_corridor_lighting_mobile.gdshader",
                $"Expected mobile corridor shader, got: {interiorMat.Shader.ResourcePath}");
            Assert(skyMat.Shader!.ResourcePath == "res://shaders/backgrounds/journey_sky_backdrop_mobile.gdshader",
                $"Expected mobile sky shader, got: {skyMat.Shader.ResourcePath}");

            // Zero theatre stages should be mounted on mobile during Starry Night!
            Assert(CountMountedTheatreStages(bg) == 0,
                $"Expected 0 mounted theatre stages in Starry Night on mobile, got {CountMountedTheatreStages(bg)}.");
            Assert(bg.GetNodeOrNull<NAsciiCrtScreenOverlay>(NAsciiCrtScreenOverlay.NodeName) == null,
                "NAsciiCrtScreenOverlay must NOT be eagerly mounted in Starry Night.");

            (float r33, float g33, float b33) = await CaptureAndCheckFrame(vp, Path.Combine(outputDir, "mobile_starry_33.png"), "starry_33");

            // 6. Full Starry Night (100%).
            bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.StarryNight, true, 1.0f, surge: 0.25f, instant: true);
            bg._Process(0.016);
            await WaitRenderFrames(3);
            await CaptureAndCheckFrame(vp, Path.Combine(outputDir, "mobile_world_0_starry_night.png"), "starry_night");
            Assert(CountMountedTheatreStages(bg) == 0,
                $"Starry Night 100% on mobile must keep 0 mounted theatre stages, got {CountMountedTheatreStages(bg)}.");

            // 7. Trigger Starry Night -> Realism radial wave (exact DEBUFF_WEAK -> Turn 2 crash transition!) and freeze mid-wave.
            bg.TriggerImaginationStyleWave(
                ImaginationCorridorStyleSpec.Realism,
                originCorridorUv: new Vector2(0.65f, 0.48f),
                durationSeconds: 1.35f,
                surge: 0.85f,
                instant: false);
            FieldInfo? waveProgField = typeof(NJourneyCorridorBackground).GetField("_styleWaveProgress", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo? waveElapsedField = typeof(NJourneyCorridorBackground).GetField("_styleWaveElapsed", BindingFlags.Instance | BindingFlags.NonPublic);
            waveElapsedField?.SetValue(bg, 0.52f * 1.35f);
            waveProgField?.SetValue(bg, 0.52f);
            bg._Process(0.0);
            await WaitRenderFrames(3);
            await CaptureAndCheckFrame(vp, Path.Combine(outputDir, "mobile_wave_starry_to_realism.png"), "wave_starry_to_realism");

            // Only RealismTheatreStage should be mounted now (1 of 7, not all 7)!
            Assert(bg.RealismTheatreStage.IsMounted, "RealismTheatreStage must mount lazily when switching to Realism.");
            Assert(CountMountedTheatreStages(bg) == 1,
                $"Expected ONLY RealismTheatreStage mounted (1/7) on mobile, got {CountMountedTheatreStages(bg)}.");

            // 8. Complete Realism 100% (exact crash mode == 7.0; finish in-flight wave cleanly).
            bg.TriggerImaginationStyleWave(ImaginationCorridorStyleSpec.Realism, instant: true);
            bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.Realism, true, 1.0f, surge: 0.15f, instant: true);
            bg._Process(0.016);
            await WaitRenderFrames(3);
            (float rReal, float gReal, float bReal) = await CaptureAndCheckFrame(vp, Path.Combine(outputDir, "mobile_world_7_realism.png"), "realism");

            // 9. Sweep all remaining 6 full worlds (Collage, Picasso, InkWash, Aero, Maximalist, Ascii).
            (string key, int idx, ImaginationCorridorStyleSpec spec)[] remaining =
            [
                ("collage", 1, ImaginationCorridorStyleSpec.Collage),
                ("picasso", 2, ImaginationCorridorStyleSpec.Picasso),
                ("inkwash", 3, ImaginationCorridorStyleSpec.InkWash),
                ("aero", 4, ImaginationCorridorStyleSpec.Aero),
                ("maximalist", 5, ImaginationCorridorStyleSpec.Maximalist),
                ("ascii", 6, ImaginationCorridorStyleSpec.Ascii),
            ];
            var means = new List<(string Key, float R, float G, float B)>
            {
                ("starry_33", r33, g33, b33),
                ("realism", rReal, gReal, bReal),
            };
            foreach (var (key, idx, spec) in remaining)
            {
                bg.SetDeterministicTime(2.5f + idx * 0.7f);
                bg.SetImaginationStyleProgress(spec, true, 1.0f, surge: 0.25f, instant: true);
                bg._Process(0.016);
                await WaitRenderFrames(3);
                Assert(interiorMat.Shader!.ResourcePath == "res://shaders/backgrounds/journey_corridor_steady_mobile.gdshader",
                    $"[MobileProbe] Expected SteadyMobile shader for {key}, got {interiorMat.Shader.ResourcePath}");
                (float mr, float mg, float mb) = await CaptureAndCheckFrame(vp, Path.Combine(outputDir, $"mobile_world_{idx}_{key}.png"), key);
                means.Add((key, mr, mg, mb));
            }

            // Even after entering Ascii mode, NAsciiCrtScreenOverlay (BackBufferCopy) MUST remain unmounted on mobile,
            // while the zero-BackBufferCopy NAsciiCrtLowPerfFrameOverlay IS mounted and visible!
            Assert(bg.GetNodeOrNull<NAsciiCrtScreenOverlay>(NAsciiCrtScreenOverlay.NodeName) == null,
                "NAsciiCrtScreenOverlay (BackBufferCopy) must NOT mount on mobile even in Ascii mode.");
            Node? lowPerfCrtNode = bg.GetNodeOrNull(NAsciiCrtLowPerfFrameOverlay.NodeName);
            Assert(lowPerfCrtNode is NAsciiCrtLowPerfFrameOverlay lowPerfCrtOverlay &&
                   lowPerfCrtOverlay.Visible &&
                   lowPerfCrtOverlay.Intensity >= 0.98f &&
                   lowPerfCrtNode is not BackBufferCopy,
                $"NAsciiCrtLowPerfFrameOverlay (non-BackBufferCopy) must be mounted and visible in Ascii mode on mobile/low-perf, got type={lowPerfCrtNode?.GetType().Name}, visible={(lowPerfCrtNode as CanvasItem)?.Visible}, intensity={(lowPerfCrtNode as NAsciiCrtLowPerfFrameOverlay)?.Intensity:F3}.");

            // Check that styles produced genuinely distinct rendered outputs (not frozen/blank).
            float maxDelta = 0f;
            for (int i = 0; i < means.Count; i++)
            {
                for (int j = i + 1; j < means.Count; j++)
                {
                    float d = MathF.Abs(means[i].R - means[j].R) + MathF.Abs(means[i].G - means[j].G) + MathF.Abs(means[i].B - means[j].B);
                    if (d > maxDelta) maxDelta = d;
                }
            }
            Assert(maxDelta > 0.15f, $"Expected distinct color signatures across 8 mobile worlds, maxDelta={maxDelta:F4}");

            // 10. Verify scribbled_rim.gdshader GLSL ES 3.00 NaN fix (dissolve_mode=0, effect_amount=0.45 where coord < front).
            var rimShader = GD.Load<Shader>("res://shaders/cards/scribbled_rim.gdshader");
            var rimTex = GD.Load<Texture2D>("res://images/vfx/ui/card/scribbled/scribbled_card_rim.png");
            var rimFlow = GD.Load<Texture2D>("res://images/vfx/ui/card/scribbled/scribbled_card_flow.png");
            Assert(rimShader != null && rimTex != null && rimFlow != null, "Failed to load scribbled_rim assets.");
            var rimMat = new ShaderMaterial { Shader = rimShader };
            rimMat.SetShaderParameter("flow_tex", rimFlow!);
            rimMat.SetShaderParameter("has_flow_tex", 1.0f);
            rimMat.SetShaderParameter("dissolve_mode", 0.0f);
            rimMat.SetShaderParameter("effect_amount", 0.45f);
            rimMat.SetShaderParameter("time_sec", 1.8f);
            var rimVp = new SubViewport
            {
                Size = new Vector2I(256, 340),
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                RenderTargetClearMode = SubViewport.ClearMode.Always,
                TransparentBg = true,
            };
            var rimRect = new TextureRect
            {
                Texture = rimTex,
                Material = rimMat,
                Size = new Vector2(256, 340),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            };
            rimVp.AddChild(rimRect);
            AddChild(rimVp);
            try
            {
                await WaitRenderFrames(3);
                Image rimImg = rimVp.GetTexture().GetImage();
                int opaqueCount = 0;
                for (int y = 0; y < rimImg.GetHeight(); y += 4)
                {
                    for (int x = 0; x < rimImg.GetWidth(); x += 4)
                    {
                        Color c = rimImg.GetPixel(x, y);
                        Assert(float.IsFinite(c.R) && float.IsFinite(c.G) && float.IsFinite(c.B) && float.IsFinite(c.A),
                            $"Non-finite pixel in scribbled_rim at ({x},{y})!");
                        if (c.A > 0.1f) opaqueCount++;
                    }
                }
                Assert(opaqueCount > 20, $"scribbled_rim rendered too few visible pixels: {opaqueCount}");
                rimImg.SavePng(Path.Combine(outputDir, "mobile_scribbled_rim_check.png"));
                GD.Print($"[MobileProbe] scribbled_rim PASS: sampledOpaque={opaqueCount}, 0 non-finite pixels.");
            }
            finally
            {
                rimVp.QueueFree();
            }

            GD.Print($"[MobileProbe] All 8 mobile worlds + radial wave + lazy stage mounting + CRT skip + scribbled_rim verified (maxDelta={maxDelta:F3}).");
            GD.Print("ImaginationBeast mobile shaders probe: PASS");
        }
        finally
        {
            ThingsPerfProfile.ForceLowPerfForProbe = prevForceLowPerf;
            NJourneyCorridorBackground.ForceLightweightImaginationShadersForProbe = prevOverride;
            if (vp != null && GodotObject.IsInstanceValid(vp))
            {
                vp.QueueFree();
            }
        }
    }

    private async Task WaitRenderFrames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private static int CountMountedTheatreStages(NJourneyCorridorBackground bg)
    {
        int n = 0;
        if (bg.CollageTheatreStage.IsMounted) n++;
        if (bg.PicassoTheatreStage.IsMounted) n++;
        if (bg.InkWashTheatreStage.IsMounted) n++;
        if (bg.AeroTheatreStage.IsMounted) n++;
        if (bg.MaximalistTheatreStage.IsMounted) n++;
        if (bg.AsciiStage?.IsMounted == true) n++;
        if (bg.RealismTheatreStage.IsMounted) n++;
        return n;
    }

    private static T? FindFirstChildNamed<T>(Node root, string targetName) where T : Node
    {
        if (root is T typed && string.Equals(root.Name, targetName, StringComparison.Ordinal))
            return typed;
        int count = root.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            T? found = FindFirstChildNamed<T>(root.GetChild(i), targetName);
            if (found != null) return found;
        }
        return null;
    }

    private static async Task<(float R, float G, float B)> CaptureAndCheckFrame(SubViewport vp, string pngPath, string label)
    {
        await Task.Yield();
        Image img = vp.GetTexture().GetImage();
        Assert(img != null && img.GetWidth() == 1280 && img.GetHeight() == 600,
            $"[{label}] Unexpected SubViewport image size.");
        double sr = 0, sg = 0, sb = 0;
        int samples = 0;
        int nonBlack = 0;
        for (int y = 0; y < img!.GetHeight(); y += 8)
        {
            for (int x = 0; x < img.GetWidth(); x += 8)
            {
                Color c = img.GetPixel(x, y);
                Assert(float.IsFinite(c.R) && float.IsFinite(c.G) && float.IsFinite(c.B) && float.IsFinite(c.A),
                    $"[{label}] Non-finite pixel at ({x},{y})!");
                sr += c.R;
                sg += c.G;
                sb += c.B;
                if (c.R + c.G + c.B > 0.06f) nonBlack++;
                samples++;
            }
        }
        float mr = (float)(sr / samples);
        float mg = (float)(sg / samples);
        float mb = (float)(sb / samples);
        float luma = mr * 0.299f + mg * 0.587f + mb * 0.114f;
        Assert(nonBlack > samples / 2 && luma > 0.04f,
            $"[{label}] Frame looks blank/black! luma={luma:F4}, nonBlack={nonBlack}/{samples}");
        Error saveErr = img.SavePng(pngPath);
        Assert(saveErr == Error.Ok, $"[{label}] Failed to save PNG {pngPath}: {saveErr}");
        GD.Print($"[MobileProbe] {label}: rgb=({mr:F3},{mg:F3},{mb:F3}) luma={luma:F3} nonBlack={nonBlack}/{samples} -> {Path.GetFileName(pngPath)}");
        return (mr, mg, mb);
    }
}
