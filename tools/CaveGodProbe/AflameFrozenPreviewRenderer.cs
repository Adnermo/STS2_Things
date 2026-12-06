// Real Godot 4.5.1 live card VFX preview renderer for redesigned ThingsAflame ("着火")
// and ThingsFrozen ("冻结") card affliction overlays across all lifecycle states:
//   - Aflame: apply -> idle (volumetric blackbody fire + charred parchment) -> extinguish (left) -> burn_up incineration (center)
//   - Frozen: apply -> solid ice encasement (2) -> crack (2 -> 1 spiderweb fracture) -> cracked idle (1) -> shatter (center)
using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using STS2_Things.Afflictions;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private async Task RenderAflameFrozenPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string outBase = Path.Combine(root, "build", "aflame-frozen-preview");
        string outAflame = Path.Combine(outBase, "aflame");
        string outFrozen = Path.Combine(outBase, "frozen");
        Directory.CreateDirectory(outAflame);
        Directory.CreateDirectory(outFrozen);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var (state, _) = ImaginationBeastScenario(1, ascension: 0, seed: "aflame-frozen-preview");
        var p1 = state.Players[0];

        var viewport = new SubViewport
        {
            Size = new Vector2I(1420, 660),
            Disable3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        // Clean neutral dark Journey stone corridor backdrop so both warm blackbody fire & cool sapphire ice pop truthfully
        var backdrop = new ColorRect
        {
            Color = new Color(0.08f, 0.09f, 0.13f, 1.0f),
            Size = new Vector2(1420, 660),
        };
        viewport.AddChild(backdrop);

        var cardScene = GD.Load<PackedScene>("res://scenes/cards/card.tscn");

        // ============================================================
        // PART 1: AFLAME ("着火") — 3 real STS2 cards (Strike, Bash, Defend)
        // ============================================================
        {
            var cL = state.CreateCard<StrikeIronclad>(p1);
            var cM = state.CreateCard<Bash>(p1);
            var cR = state.CreateCard<DefendIronclad>(p1);
            await CardPileCmd.Add(cL, PileType.Hand);
            await CardPileCmd.Add(cM, PileType.Hand);
            await CardPileCmd.Add(cR, PileType.Hand);
            await CardCmd.AfflictAndPreview<ThingsAflame>([cL, cM, cR], ThingsAflame.DefaultEmberPlays, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle.None);

            var nL = cardScene.Instantiate<NCard>(); nL.Model = cL; nL.Position = new Vector2(265f, 350f); nL.Scale = new Vector2(1.02f, 1.02f);
            var nM = cardScene.Instantiate<NCard>(); nM.Model = cM; nM.Position = new Vector2(710f, 350f); nM.Scale = new Vector2(1.02f, 1.02f);
            var nR = cardScene.Instantiate<NCard>(); nR.Model = cR; nR.Position = new Vector2(1155f, 350f); nR.Scale = new Vector2(1.02f, 1.02f);
            viewport.AddChild(nL); viewport.AddChild(nM); viewport.AddChild(nR);

            for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            nL.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            nM.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            nR.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            NAflameCardOverlay FindAflame(NCard nc)
            {
                if (nc.OverlayContainer != null)
                    for (int i = 0; i < nc.OverlayContainer.GetChildCount(); i++)
                        if (nc.OverlayContainer.GetChild(i) is NAflameCardOverlay ov) return ov;
                var inst = GD.Load<PackedScene>(ModelDb.Affliction<ThingsAflame>().OverlayPath).Instantiate<NAflameCardOverlay>();
                (nc.OverlayContainer ?? (Node)nc).AddChild(inst);
                return inst;
            }

            var ovL = FindAflame(nL); var ovM = FindAflame(nM); var ovR = FindAflame(nR);
            ovR.SetUrgency(0.85f); // Show urgent burning intensity on right card!
            var apL = ovL.GetNode<AnimationPlayer>("AflameEffect/AnimationPlayer"); apL.SpeedScale = 0f;
            var apM = ovM.GetNode<AnimationPlayer>("AflameEffect/AnimationPlayer"); apM.SpeedScale = 0f;
            var apR = ovR.GetNode<AnimationPlayer>("AflameEffect/AnimationPlayer"); apR.SpeedScale = 0f;

            const float fps = 20f;
            const float dt = 1f / fps;
            float simT = 0f;
            int idx = 0;
            var manifest = new List<object>();

            async Task StepAflame(string seg, string label, float dur, Action<float>? onT = null)
            {
                int n = Math.Max(1, (int)Math.Ceiling(dur * fps));
                for (int s = 0; s < n; s++)
                {
                    float t = s * dt;
                    onT?.Invoke(t);
                    simT += dt;
                    if (GodotObject.IsInstanceValid(ovL)) ovL.SetDeterministicTime(simT);
                    if (GodotObject.IsInstanceValid(ovM)) ovM.SetDeterministicTime(simT);
                    if (GodotObject.IsInstanceValid(ovR)) ovR.SetDeterministicTime(simT);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    using var img = viewport.GetTexture().GetImage();
                    string fn = $"aflame_{idx:D4}.png";
                    img.SavePng(Path.Combine(outAflame, fn));
                    manifest.Add(new { frame = idx, file = fn, segment = seg, label, t = Math.Round(t, 3) });
                    idx++;
                }
            }

            // 1. Apply
            apL.Play("apply"); apM.Play("apply"); apR.Play("apply");
            await StepAflame("apply", "着火施加 · 纸缘焦灼引燃 + 体积黑体焰流升腾", 0.55f, t =>
            {
                apL.Seek(Math.Min(t, 0.48f), true);
                apM.Seek(Math.Min(Math.Max(0f, t - 0.06f), 0.48f), true);
                apR.Seek(Math.Min(Math.Max(0f, t - 0.12f), 0.48f), true);
            });

            // 2. Idle
            apL.Play("RESET"); apM.Play("RESET"); apR.Play("RESET");
            apL.Seek(0f, true); apM.Seek(0f, true); apR.Seek(0f, true);
            await StepAflame("idle", "常驻 · 焦黑炭缘熔缝 + 实时卷焰与火星轻烟（右卡临界高燃）", 2.00f);

            // 3. Extinguish on Left card
            apL.Play("extinguish");
            await StepAflame("extinguish", "打出熄灭 · 左卡余烬冷灰化烟散逸", 0.50f, t =>
            {
                apL.Seek(Math.Min(t, 0.46f), true);
            });
            CardCmd.ClearAffliction(cL);
            nL.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);

            // 4. Burn-Up on Center card
            apM.Play("burn_up");
            await StepAflame("burn_up", "倒数归零烧毁 · 中卡对角黑体焚烧波吞噬全卡", 0.68f, t =>
            {
                apM.Seek(Math.Min(t, 0.64f), true);
            });

            File.WriteAllText(Path.Combine(outAflame, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));

            nL.QueueFree(); nM.QueueFree(); nR.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // ============================================================
        // PART 2: FROZEN ("冻结") — 3 real STS2 cards (Strike, Bash, Defend)
        // ============================================================
        {
            var cL = state.CreateCard<StrikeIronclad>(p1);
            var cM = state.CreateCard<Bash>(p1);
            var cR = state.CreateCard<DefendIronclad>(p1);
            await CardPileCmd.Add(cL, PileType.Hand);
            await CardPileCmd.Add(cM, PileType.Hand);
            await CardPileCmd.Add(cR, PileType.Hand);
            await CardCmd.AfflictAndPreview<ThingsFrozen>([cL, cM, cR], 2, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle.None);

            var nL = cardScene.Instantiate<NCard>(); nL.Model = cL; nL.Position = new Vector2(265f, 350f); nL.Scale = new Vector2(1.02f, 1.02f);
            var nM = cardScene.Instantiate<NCard>(); nM.Model = cM; nM.Position = new Vector2(710f, 350f); nM.Scale = new Vector2(1.02f, 1.02f);
            var nR = cardScene.Instantiate<NCard>(); nR.Model = cR; nR.Position = new Vector2(1155f, 350f); nR.Scale = new Vector2(1.02f, 1.02f);
            viewport.AddChild(nL); viewport.AddChild(nM); viewport.AddChild(nR);

            for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            nL.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            nM.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            nR.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            NFrozenCardOverlay FindFrozen(NCard nc)
            {
                if (nc.OverlayContainer != null)
                    for (int i = 0; i < nc.OverlayContainer.GetChildCount(); i++)
                        if (nc.OverlayContainer.GetChild(i) is NFrozenCardOverlay ov) return ov;
                var inst = GD.Load<PackedScene>(ModelDb.Affliction<ThingsFrozen>().OverlayPath).Instantiate<NFrozenCardOverlay>();
                (nc.OverlayContainer ?? (Node)nc).AddChild(inst);
                return inst;
            }

            var ovL = FindFrozen(nL); var ovM = FindFrozen(nM); var ovR = FindFrozen(nR);
            ovL.ApplyThawVisualState(2);
            ovM.ApplyThawVisualState(2);
            ovR.ApplyThawVisualState(1); // Right card previews cracked (1 remaining) side-by-side!
            ((ThingsFrozen)cR.Affliction!).Amount = 1;
            nR.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);

            var apL = ovL.GetNode<AnimationPlayer>("FrozenEffect/AnimationPlayer"); apL.SpeedScale = 0f;
            var apM = ovM.GetNode<AnimationPlayer>("FrozenEffect/AnimationPlayer"); apM.SpeedScale = 0f;
            var apR = ovR.GetNode<AnimationPlayer>("FrozenEffect/AnimationPlayer"); apR.SpeedScale = 0f;

            const float fps = 20f;
            const float dt = 1f / fps;
            float simT = 0f;
            int idx = 0;
            var manifest = new List<object>();

            async Task StepFrozen(string seg, string label, float dur, Action<float>? onT = null)
            {
                int n = Math.Max(1, (int)Math.Ceiling(dur * fps));
                for (int s = 0; s < n; s++)
                {
                    float t = s * dt;
                    onT?.Invoke(t);
                    simT += dt;
                    if (GodotObject.IsInstanceValid(ovL)) ovL.SetDeterministicTime(simT);
                    if (GodotObject.IsInstanceValid(ovM)) ovM.SetDeterministicTime(simT);
                    if (GodotObject.IsInstanceValid(ovR)) ovR.SetDeterministicTime(simT);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    using var img = viewport.GetTexture().GetImage();
                    string fn = $"frozen_{idx:D4}.png";
                    img.SavePng(Path.Combine(outFrozen, fn));
                    manifest.Add(new { frame = idx, file = fn, segment = seg, label, t = Math.Round(t, 3) });
                    idx++;
                }
            }

            // 1. Apply freeze-over
            apL.Play("apply"); apM.Play("apply"); apR.Play("apply");
            await StepFrozen("apply", "冻结施加 · 树枝霜花爬蔓 + 高透冰匣封锁与无描边冰晶", 0.52f, t =>
            {
                apL.Seek(Math.Min(t, 0.44f), true);
                apM.Seek(Math.Min(Math.Max(0f, t - 0.06f), 0.44f), true);
                apR.Seek(Math.Min(Math.Max(0f, t - 0.12f), 0.44f), true);
            });

            // 2. Idle: Left/Center = Solid (2 plays), Right = Cracked (1 play)
            apL.Play("RESET"); apM.Play("RESET"); apR.Play("RESET");
            apL.Seek(0f, true); apM.Seek(0f, true); apR.Seek(0f, true);
            ovL.ApplyThawVisualState(2); ovM.ApplyThawVisualState(2); ovR.ApplyThawVisualState(1);
            await StepFrozen("idle", "常驻 · 左中完整冰封（剩2） / 右卡细锐玻璃龟裂网（剩1）", 1.80f);

            // 3. Crack on Center card (2 -> 1)
            ((ThingsFrozen)cM.Affliction!).Amount = 1;
            nM.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            ovM.ApplyThawVisualState(1);
            var crackFx = GD.Load<PackedScene>(NFrozenCardOverlay.EffectScenePath).Instantiate<Control>();
            crackFx.MouseFilter = Control.MouseFilterEnum.Ignore;
            (nM.OverlayContainer ?? (Node)nM).AddChild(crackFx);
            var apCrack = crackFx.GetNode<AnimationPlayer>("AnimationPlayer"); apCrack.SpeedScale = 0f;
            apCrack.Play("crack");
            await StepFrozen("crack", "解冻进程 2→1 · 中卡冰面裂响龟裂 + 冰屑崩飞", 0.46f, t =>
            {
                apCrack.Seek(Math.Min(t, 0.42f), true);
            });
            crackFx.QueueFree();

            // 4. Shatter on Center card (1 -> 0)
            apM.Play("shatter");
            await StepFrozen("shatter", "碎冰解冻 · 中卡 Voronoi 晶格解离 + 360° 蓝宝石冰晶爆散", 0.64f, t =>
            {
                apM.Seek(Math.Min(t, 0.60f), true);
            });
            CardCmd.ClearAffliction(cM);
            nM.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            await StepFrozen("shatter", "碎冰解冻完成 · 中卡彻底释放", 0.16f);

            File.WriteAllText(Path.Combine(outFrozen, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
        }

        DeactivateSyntheticCombat();
        viewport.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GD.Print($"Aflame & Frozen luxury card VFX preview render: PASS -> {outBase}");
    }
}
