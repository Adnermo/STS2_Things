// Unified live 1920x1080 @ 60fps attack-peak capture probe for STS2_Things v3.0.0 Trailer Part 1.
// Renders all 16 new Weak/Normal encounters (13 Journey + 3 Overgrowth Hanging) and all 6 new Act 3
// Elite encounters (including Greedy Tome's first live render!) with a diverse 4-hero official party
// (Ironclad, Silent, Regent, Defect) and clean hidden HP/intent UI, centered on each monster's exact
// Spine attack contact frame. Triggered via `-- --trailer-live-capture [--trailer-out <dir>]`.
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
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private sealed record TrailerEnemySpec(
        Func<MonsterModel> Factory,
        string VisualsPath,
        Vector2 Pos,
        string AnimClip,
        float ClipTimeAtHit,
        string? Skin = null,
        string? Track1Clip = null,
        float Scale = 1.0f,
        int ZIndex = 0,
        string? SlotName = null);

    private sealed record TrailerShotSpec(
        string Slug,
        string Category,
        string ZhsTitle,
        string EngTitle,
        string TagZhs,
        string BgKind,          // "corridor" | "library" | "train" | "overgrowth"
        string BgId,            // encounter snake id or scene path
        string? BgLayerOverride,
        string? FgLayerOverride,
        string? HangingScenePath,
        int TotalFrames,
        int HitFrame,
        JourneySkyMood CorridorMood,
        bool StainedGlass,
        float EclipseProg,
        int LitLanterns,
        float? CelestialPhase,
        int TrainGear,
        float TrainTravelSpeed,
        string? SpecialVfx,     // "paint" | "stamp" | "whistle" | "corsair" | null
        TrailerEnemySpec[] Enemies);

    private static readonly FieldInfo CreatureStateDisplayField =
        typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static bool TrailerSkipUi() => false;

    private static void HideAllCreatureUi(NCreature nc)
    {
        if (CreatureStateDisplayField.GetValue(nc) is CanvasItem sd)
            sd.Visible = false;
        if (nc.IntentContainer is CanvasItem ic)
            ic.Visible = false;
        foreach (string childName in new[] { "HealthBar", "StateDisplay", "IntentContainer", "OrbManager", "Hitbox", "DeathPrevention" })
        {
            if (nc.GetNodeOrNull<CanvasItem>(childName) is { } ci)
                ci.Visible = false;
        }
        // Hide any nested NCreatureStateDisplay just in case
        foreach (Node ch in nc.GetChildren())
        {
            if (ch is NCreatureStateDisplay nsd)
                nsd.Visible = false;
        }
    }

    private static Node2D? FindSpineSprite(NCreature nc)
    {
        if (nc.Visuals.Body is Node2D b && b.HasMethod("set_update_mode"))
            return b;
        if (nc.Visuals.GetNodeOrNull<Node2D>("Visuals") is { } v && v.HasMethod("set_update_mode"))
            return v;
        foreach (Node ch in nc.Visuals.GetChildren())
        {
            if (ch is Node2D n && n.HasMethod("set_update_mode"))
                return n;
        }
        return null;
    }

    private static bool SpineHasAnim(Node2D sprite, string anim)
    {
        GodotObject? skel = sprite.Call("get_skeleton").AsGodotObject();
        GodotObject? data = skel?.Call("get_data").AsGodotObject();
        return data != null && data.Call("find_animation", anim).AsGodotObject() != null;
    }

    private static void SetSpineClipSafe(Node2D sprite, string preferred, bool loop, float startTime, string? chainLoop = "idle_loop", string? track1 = null)
    {
        string chosen = SpineHasAnim(sprite, preferred)
            ? preferred
            : (SpineHasAnim(sprite, "attack") ? "attack"
                : (SpineHasAnim(sprite, "cast") ? "cast" : "idle_loop"));
        var state = new MegaSprite(sprite).GetAnimationState();
        state.SetAnimation(chosen, loop, 0);
        if (startTime > 0f)
        {
            using var entry = state.GetCurrent(0);
            entry?.SetTrackTime(startTime);
        }
        if (!loop && !string.IsNullOrEmpty(chainLoop) && SpineHasAnim(sprite, chainLoop))
            state.AddAnimation(chainLoop, 0f, true, 0);
        if (!string.IsNullOrEmpty(track1) && SpineHasAnim(sprite, track1))
            state.SetAnimation(track1, true, 1);
    }

    private static void TriggerHeroFlinch(Node2D sprite)
    {
        string? clip = SpineHasAnim(sprite, "hurt") ? "hurt"
            : (SpineHasAnim(sprite, "hit") ? "hit" : null);
        if (clip == null) return;
        var st = new MegaSprite(sprite).GetAnimationState();
        st.SetAnimation(clip, false, 0);
        if (SpineHasAnim(sprite, "idle_loop"))
            st.AddAnimation("idle_loop", 0f, true, 0);
    }

    private static Vector2 ReadMarkerOrDefault(string encScenePath, string markerName, Vector2 fallback)
    {
        if (!ResourceLoader.Exists(encScenePath))
            return fallback;
        Node inst = GD.Load<PackedScene>(encScenePath)!.Instantiate();
        Vector2 res = inst.GetNodeOrNull<Marker2D>(markerName)?.Position ?? fallback;
        inst.Free();
        return res;
    }

    private async Task RenderTrailerLiveCapturesAsync()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        var args = OS.GetCmdlineUserArgs();
        int outIdx = Array.IndexOf(args, "--trailer-out");
        string outRoot = outIdx >= 0 && outIdx + 1 < args.Length
            ? Path.GetFullPath(args[outIdx + 1])
            : Path.Combine(root, "build", "trailer_live", "monsters");
        Directory.CreateDirectory(outRoot);

        int onlyIdx = Array.IndexOf(args, "--trailer-only");
        HashSet<string>? onlySet = onlyIdx >= 0 && onlyIdx + 1 < args.Length
            ? new HashSet<string>(args[onlyIdx + 1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.OrdinalIgnoreCase)
            : null;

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
        const float dt = 1f / 60f;
        const int normFrames = 24;
        const int normHit = 11;
        const int eliteFrames = 36;
        const int eliteHit = 16;

        static TrailerEnemySpec E(Func<MonsterModel> f, string vis, float x, float y, string anim, float hitSec,
            string? skin = null, string? t1 = null, float sc = 1.0f, int z = 0, string? slot = null)
            => new(f, $"res://scenes/creature_visuals/{vis}.tscn", new Vector2(x, y), anim, hitSec, skin, t1, sc, z, slot);

        TrailerShotSpec[] shots =
        [
            // ================= 16 NORMAL / WEAK ENCOUNTERS =================
            new("stained_glass_sparrows", "normal", "彩窗残翼", "STAINED-GLASS SPARROWS", "拱窗走廊 · 弱敌",
                "corridor", "things_stained_glass_sparrows_weak", null, null, null,
                normFrames, normHit, JourneySkyMood.Daylight, true, 0f, 3, null, 0, 0f, null,
                [
                    E(() => ModelDb.Monster<ThingsStainedGlassSparrow>().ToMutable(), "stained_glass_sparrow", 1135, 765, "flurry", 0.40f),
                    E(() => ModelDb.Monster<ThingsStainedGlassSparrow>().ToMutable(), "stained_glass_sparrow", 1420, 695, "attack", 0.44f),
                    E(() => ModelDb.Monster<ThingsStainedGlassSparrow>().ToMutable(), "stained_glass_sparrow", 1705, 755, "flurry", 0.34f),
                ]),
            new("unframed_portrait", "normal", "越框肖像画与静物陪框", "UNFRAMED PORTRAIT & STILL-LIFE", "拱窗走廊 · 常规",
                "corridor", "things_unframed_portrait_encounter", null, null, null,
                normFrames, normHit, JourneySkyMood.Dusk, false, 0f, 3, null, 0, 0f, "paint",
                [
                    E(() => ModelDb.Monster<ThingsStillLifeFrame>().ToMutable(), "still_life_frame", 1185, 760, "attack", 0.46f),
                    E(() => ModelDb.Monster<ThingsUnframedPortrait>().ToMutable(), "unframed_portrait", 1585, 745, "slash_double", 0.42f),
                ]),
            new("arsonist", "normal", "纵火者", "ARSONIST", "拱窗走廊 · 常规",
                "corridor", "things_arsonist_encounter", null, null, null,
                normFrames, normHit, JourneySkyMood.Dusk, false, 0f, 3, null, 0, 0f, null,
                [
                    E(() => ModelDb.Monster<ThingsArsonist>().ToMutable(), "arsonist", 1410, 750, "flame_burst", 0.46f),
                ]),
            new("timewarp_pocketwatch", "normal", "时间扭曲之怀表", "TIMEWARP POCKETWATCH", "拱窗走廊 · 常规",
                "corridor", "things_timewarp_pocketwatch_encounter", null, null, null,
                normFrames, normHit, JourneySkyMood.Dusk, false, 0f, 3, 0.72f, 0, 0f, null,
                [
                    E(() => ModelDb.Monster<ThingsTimewarpPocketwatch>().ToMutable(), "timewarp_pocketwatch", 1420, 745, "pendulum_slam", 0.58f),
                ]),
            new("sun_moon_totems", "normal", "日之图腾与月之图腾", "SUN & MOON TOTEMS", "拱窗走廊 · 常规",
                "corridor", "things_sun_moon_totems_encounter", null, null, null,
                normFrames, normHit, JourneySkyMood.StarryNight, false, 0f, 3, null, 0, 0f, null,
                [
                    E(() => ModelDb.Monster<ThingsSunTotem>().ToMutable(), "sun_totem", 1210, 750, "attack", 0.54f),
                    E(() => ModelDb.Monster<ThingsMoonTotem>().ToMutable(), "moon_totem", 1610, 740, "attack", 0.50f),
                ]),
            new("lantern_snuffer", "normal", "巡夜熄灯吏", "LANTERN SNUFFER", "拱窗走廊 · 常规",
                "corridor", "things_lantern_snuffer_encounter", null, null, null,
                normFrames, normHit, JourneySkyMood.StarryNight, false, 0f, 1, null, 0, 0f, null,
                [
                    E(() => ModelDb.Monster<ThingsLanternSnuffer>().ToMutable(), "lantern_snuffer", 1410, 752, "dark_swipe", 0.44f),
                ]),
            new("twin_astrolabe", "normal", "双面星盘卫", "TWIN-FACED ASTROLABE", "拱窗走廊 · 常规",
                "corridor", "things_twin_astrolabe_encounter", null, null, null,
                normFrames, normHit, JourneySkyMood.Daylight, false, 0f, 3, null, 0, 0f, null,
                [
                    E(() => ModelDb.Monster<ThingsTwinAstrolabe>().ToMutable(), "twin_astrolabe", 1420, 742, "attack_sun", 0.50f),
                ]),
            new("corridor_mason", "normal", "残廊石匠与拱柱", "CORRIDOR MASON & PILLAR", "拱窗走廊 · 常规",
                "corridor", "things_corridor_mason_encounter", null, null, null,
                normFrames, normHit, JourneySkyMood.Dusk, false, 0f, 2, null, 0, 0f, null,
                [
                    E(() => ModelDb.Monster<ThingsCrumblingPillar>().ToMutable(), "crumbling_pillar", 1195, 760, "collapse", 0.58f),
                    E(() => ModelDb.Monster<ThingsCorridorMason>().ToMutable(), "corridor_mason", 1615, 748, "attack", 0.46f),
                ]),
            new("tetra_construct", "normal", "失败作#C1001 四体", "FAILED SUBJECT #C1001: TETRA", "拱窗走廊 · 弱敌",
                "corridor", "things_tetra_construct_weak", null, null, null,
                normFrames, normHit, JourneySkyMood.Daylight, false, 0f, 3, null, 0, 0f, null,
                [
                    E(() => ModelDb.Monster<ThingsTetraConstruct>().ToMutable(), "tetra_construct", 1420, 748, "attack", 0.54f),
                ]),
            new("misprint_type_imps", "normal", "错印活字偶 ×2", "MISPRINT TYPE-IMPS", "无尽书库 · 弱敌",
                "library", "things_misprint_type_imps_weak", null, null, null,
                normFrames, normHit, JourneySkyMood.Daylight, false, 0f, 3, null, 0, 0f, "stamp",
                [
                    E(() => ModelDb.Monster<ThingsMisprintTypeImp>().ToMutable(), "misprint_type_imp", 1195, 760, "roller", 0.42f),
                    E(() => ModelDb.Monster<ThingsMisprintTypeImp>().ToMutable(), "misprint_type_imp", 1595, 748, "roller_shield", 0.38f),
                ]),
            new("ticket_inspector", "normal", "列车检票员与售票员", "TICKET INSPECTOR & SELLER", "海滨铁道 · 常规",
                "train", "things_ticket_inspector_encounter",
                "res://scenes/backgrounds/things_ticket_inspector_encounter/layers/things_ticket_inspector_encounter_bg_00_a.tscn", null, null,
                normFrames, normHit, JourneySkyMood.Daylight, false, 0f, 3, null, 2, 0.32f, null,
                [
                    E(() => ModelDb.Monster<ThingsTicketInspector>().ToMutable(), "ticket_inspector", 1160, 792, "multi_attack", 0.36f),
                    E(() => ModelDb.Monster<ThingsTicketSeller>().ToMutable(), "ticket_seller", 1675, 782, "cast", 0.58f),
                ]),
            new("dining_car_waiter", "normal", "餐车侍者", "DINING CAR WAITER", "海滨铁道 · 常规",
                "train", "things_dining_car_waiter_encounter",
                "res://scenes/backgrounds/things_dining_car_waiter_encounter/layers/things_dining_car_waiter_encounter_bg_00_a.tscn", null, null,
                normFrames, normHit, JourneySkyMood.Daylight, false, 0f, 3, null, 2, 0.30f, null,
                [
                    E(() => ModelDb.Monster<ThingsDiningCart>().ToMutable(), "dining_cart", 1105, 796, "cast", 0.48f),
                    E(() => ModelDb.Monster<ThingsDiningCarWaiter>().ToMutable(), "dining_car_waiter", 1610, 792, "serve", 0.54f),
                ]),
            new("teapot_seagull", "normal", "茶壶蟹与煤烟海鸥", "TEAPOT CRABS & SOOT GULL", "海滨铁道 · 常规",
                "train", "things_teapot_crab_seagull_encounter",
                "res://scenes/backgrounds/things_teapot_crab_seagull_encounter/layers/things_teapot_crab_seagull_encounter_bg_00_a.tscn", null, null,
                normFrames, normHit, JourneySkyMood.Daylight, false, 0f, 3, null, 2, 0.34f, null,
                [
                    E(() => ModelDb.Monster<ThingsTeapotHermitCrab>().ToMutable(), "teapot_hermit_crab", 1115, 800, "multi_attack", 0.36f),
                    E(() => ModelDb.Monster<ThingsTeapotHermitCrab>().ToMutable(), "teapot_hermit_crab", 1375, 788, "attack", 0.40f),
                    E(() => ModelDb.Monster<ThingsSootSeagull>().ToMutable(), "soot_seagull", 1650, 792, "attack", 0.38f),
                ]),
            new("bloodwing_moth", "normal", "血翼悬蛾", "BLOODWING MOTH", "茂林 · 倒悬常规",
                "overgrowth", "overgrowth", null, null, "res://scenes/encounters/things_bloodwing_moth_normal.tscn",
                normFrames, normHit, JourneySkyMood.Daylight, false, 0f, 3, null, 0, 0f, null,
                [
                    E(() => ModelDb.Monster<ThingsBloodwingMoth>().ToMutable(), "bloodwing_moth", 1415, 702, "attack_razor", 0.48f, slot: "center"),
                ]),
            new("hanging_worms", "normal", "倒挂绒虫 ×2", "HANGING WORMS", "茂林 · 倒悬弱敌",
                "overgrowth", "overgrowth", null, null, "res://scenes/encounters/things_hanging_worms_weak.tscn",
                normFrames, normHit, JourneySkyMood.Daylight, false, 0f, 3, null, 0, 0f, null,
                [
                    E(() => ModelDb.Monster<ThingsHangingWorm>().ToMutable(), "hanging_worm", 1235, 706, "attack", 0.50f, slot: "left"),
                    E(() => ModelDb.Monster<ThingsHangingWorm>().ToMutable(), "hanging_worm", 1545, 700, "attack", 0.62f, skin: "moss", slot: "right"),
                ]),
            new("hanging_cocoon", "normal", "倒悬茧", "HANGING COCOON", "茂林 · 倒悬弱敌",
                "overgrowth", "overgrowth", null, null, "res://scenes/encounters/things_hanging_cocoon_weak.tscn",
                normFrames, normHit, JourneySkyMood.Daylight, false, 0f, 3, null, 0, 0f, null,
                [
                    E(() => ModelDb.Monster<ThingsHangingCocoon>().ToMutable(), "hanging_cocoon", 1415, 702, "attack", 0.58f, slot: "center"),
                ]),

            // ================= 6 ACT 3 ELITE ENCOUNTERS =================
            new("eclipse_devourer", "elite", "衔日食影兽", "ECLIPSE DEVOURER", "走廊精英 · 实时日食",
                "corridor", "things_eclipse_devourer_encounter", null, null, null,
                eliteFrames, eliteHit, JourneySkyMood.Dusk, false, 0.90f, 1, null, 0, 0f, null,
                [
                    E(() => ModelDb.Monster<ThingsEclipseDevourer>().ToMutable(), "eclipse_devourer", 1415, 742, "eclipse_rend", 0.44f),
                ]),
            new("greedy_tome", "elite", "贪婪巨著", "GREEDY TOME", "无尽书库 · 精英",
                "library", "things_greedy_tome_elite", null, null, null,
                eliteFrames, eliteHit, JourneySkyMood.Daylight, false, 0f, 3, null, 0, 0f, null,
                [
                    E(() => ModelDb.Monster<ThingsGreedyTome>().ToMutable(), "greedy_tome", 1420, 745, "devour_snap", 0.36f),
                ]),
            new("vakuu_remnant", "elite", "我（瓦库之余孽）", "ME (REMNANT OF VAKUU)", "无尽书库 · 反客为主",
                "library", "things_vakuu_remnant_elite", null, null, null,
                eliteFrames, eliteHit, JourneySkyMood.Daylight, false, 0f, 3, null, 0, 0f, null,
                [
                    E(() => ModelDb.Monster<ThingsVakuuRemnant>().ToMutable(), "vakuu_remnant", 1380, 752, "attack", 0.56f),
                ]),
            new("brake_fiend", "elite", "司闸鬼", "BRAKE FIEND", "铁道精英 · 雪林红线",
                "train", "things_brake_fiend_encounter", null, null, null,
                eliteFrames, eliteHit, JourneySkyMood.Daylight, false, 0f, 3, null, 5, 0.95f, null,
                [
                    E(() => ModelDb.Monster<ThingsBrakeFiend>().ToMutable(), "brake_fiend", 1385, 792, "pull_brake", 0.54f, t1: "gauge_5"),
                ]),
            new("coalbelly_furnace", "elite", "燃煤胃炉", "COALBELLY FURNACE", "铁道精英 · 平行武装列车",
                "train", "things_coalbelly_furnace_encounter", null, null, null,
                eliteFrames, eliteHit, JourneySkyMood.Daylight, false, 0f, 3, null, 3, 0.48f, "whistle",
                [
                    E(() => ModelDb.Monster<ThingsCoalbellyFurnace>().ToMutable(), "coalbelly_furnace", 1624, 864, "whistle_cannon", 0.62f, t1: "gauge_5"),
                ]),
            new("corsair_galleon", "elite", "铁帆海盗船", "IRONCLAD CORSAIR", "铁道精英 · 281 骨骼海战",
                "train", "things_corsair_galleon_encounter", null, null, null,
                eliteFrames, eliteHit, JourneySkyMood.Daylight, false, 0f, 3, null, 2, 0.40f, "corsair",
                [
                    E(() => ModelDb.Monster<ThingsCorsairGalleon>().ToMutable(), "corsair_galleon", 1235, 488, "attack_rapid", 0.37f, z: -4),
                    E(() => ModelDb.Monster<ThingsCorsairZipline>().ToMutable(), "corsair_zipline", 862, 600, "idle_loop", 0.20f, z: 2),
                    E(() => ModelDb.Monster<ThingsCorsairZipline>().ToMutable(), "corsair_zipline", 1768, 604, "idle_loop", 0.50f, z: 2),
                    E(() => ModelDb.Monster<ThingsCorsairCutlassBot>().ToMutable(), "corsair_cutlass_bot", 1120, 818, "attack", 0.34f, z: 6),
                    E(() => ModelDb.Monster<ThingsCorsairGunnerBot>().ToMutable(), "corsair_gunner_bot", 1490, 828, "attack", 0.38f, z: 6),
                    E(() => ModelDb.Monster<ThingsCorsairPowderBot>().ToMutable(), "corsair_powderkeg_bot", 1305, 868, "attack", 0.44f, z: 8),
                ]),
        ];

        var harmony = new Harmony("Things.TrailerLiveCapture");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(typeof(CombatStateTracker), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TrailerSkipUi)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updNav)
            harmony.Patch(updNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TrailerSkipUi)));
        if (AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)) is { } updInt)
            harmony.Patch(updInt, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TrailerSkipUi)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } pFlash)
            harmony.Patch(pFlash, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TrailerSkipUi)));

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var manifest = new List<object>();

        try
        {
            foreach (TrailerShotSpec shot in shots)
            {
                if (onlySet != null && !onlySet.Contains(shot.Slug))
                    continue;

                string shotDir = Path.Combine(outRoot, shot.Slug);
                if (Directory.Exists(shotDir))
                    Directory.Delete(shotDir, true);
                Directory.CreateDirectory(shotDir);

                // Fresh diverse 4-player official party: Ironclad, Silent, Regent, Defect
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
                    $"trailer-{shot.Slug}");
                typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
                typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance, new NetSingleplayerGameService());
                typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(0));

                var encDummy = ModelDb.Encounter<ThingsScaleBeetleBossEncounter>().ToMutable();
                var combatRoomModel = new CombatRoom(encDummy, run);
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
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(viewport);

                var room = new CaveGodProbeRoom();
                viewport.AddChild(room);
                ActionRoom = null;

                // Mount authentic encounter background
                NJourneyCorridorBackground? corridorBg = null;
                NJourneyLibraryBackground? libraryBg = null;
                NJourneyTrainBackground? trainBg = null;

                if (shot.BgKind == "overgrowth")
                {
                    var bg = GD.Load<PackedScene>("res://scenes/backgrounds/overgrowth/overgrowth_background.tscn")!.Instantiate<Control>();
                    bg.Position = new Vector2(960f, 540f);
                    bg.Scale = Vector2.One * 0.9f;
                    bg.ZIndex = -20;
                    foreach (var (slot, path) in new[]
                    {
                        ("Layer_00", "res://scenes/backgrounds/overgrowth/layers/overgrowth_bg_00_a.tscn"),
                        ("Layer_01", "res://scenes/backgrounds/overgrowth/layers/overgrowth_bg_01_a.tscn"),
                        ("Layer_02", "res://scenes/backgrounds/overgrowth/layers/overgrowth_bg_02_a.tscn"),
                        ("Layer_03", "res://scenes/backgrounds/overgrowth/layers/overgrowth_bg_03_a.tscn"),
                        ("Layer_04", "res://scenes/backgrounds/overgrowth/layers/overgrowth_bg_04_a.tscn"),
                        ("Foreground", "res://scenes/backgrounds/overgrowth/layers/overgrowth_fg_a.tscn"),
                    })
                    {
                        if (ResourceLoader.Exists(path) && bg.GetNodeOrNull<Control>(slot) is { } sn)
                        {
                            var li = GD.Load<PackedScene>(path)!.Instantiate<Control>();
                            li.Visible = true;
                            sn.AddChild(li);
                        }
                    }
                    room.AddChild(bg);
                    if (bg.GetNodeOrNull<Control>("Foreground") is { } fgCtrl) fgCtrl.ZIndex = 20;
                }
                else
                {
                    string bgScenePath = $"res://scenes/backgrounds/{shot.BgId}/{shot.BgId}_background.tscn";
                    string bgLayerPath = shot.BgLayerOverride ?? $"res://scenes/backgrounds/{shot.BgId}/layers/{shot.BgId}_bg_00_a.tscn";
                    string fgLayerPath = shot.FgLayerOverride ?? $"res://scenes/backgrounds/{shot.BgId}/layers/{shot.BgId}_fg_a.tscn";
                    Control rawBg = GD.Load<PackedScene>(bgScenePath)!.Instantiate<Control>();
                    float fitScale = rawBg switch
                    {
                        NJourneyLibraryBackground => (1080f / NJourneyLibraryBackground.NominalHeight) * NThingsBackgroundViewportFitter.OverscanMargin,
                        NJourneyTrainBackground => 1080f / NJourneyTrainBackground.SegmentNominalHeight,
                        _ => 1080f / NJourneyCorridorBackground.SegmentNominalHeight,
                    };
                    rawBg.Position = new Vector2(960f, 540f);
                    rawBg.Scale = new Vector2(fitScale, fitScale);
                    if (ResourceLoader.Exists(bgLayerPath) && rawBg.GetNodeOrNull<Control>("Layer_00") is { } l0)
                    {
                        var li = GD.Load<PackedScene>(bgLayerPath)!.Instantiate<Control>();
                        li.Visible = true;
                        l0.AddChild(li);
                    }
                    if (ResourceLoader.Exists(fgLayerPath) && rawBg.GetNodeOrNull<Control>("Foreground") is { } fg)
                    {
                        var fi = GD.Load<PackedScene>(fgLayerPath)!.Instantiate<Control>();
                        fi.Visible = true;
                        fg.AddChild(fi);
                    }
                    room.AddChild(rawBg);
                    if (rawBg is NCombatBackground ncb)
                        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, ncb);

                    corridorBg = rawBg as NJourneyCorridorBackground;
                    libraryBg = rawBg as NJourneyLibraryBackground;
                    trainBg = rawBg as NJourneyTrainBackground;
                }

                var allyContainer = new Control { Name = "AllyContainer", Position = new Vector2(960f, 540f), MouseFilter = Control.MouseFilterEnum.Ignore };
                var enemyContainer = new Control { Name = "EnemyContainer", Position = Vector2.Zero, Size = new Vector2(1920f, 1080f), MouseFilter = Control.MouseFilterEnum.Ignore };
                var vfxLayer = new Control { Name = "PreviewVfxContainer", Position = Vector2.Zero, Size = new Vector2(1920f, 1080f), ZIndex = 44, MouseFilter = Control.MouseFilterEnum.Ignore };
                room.AddChild(allyContainer);
                room.AddChild(enemyContainer);
                room.AddChild(vfxLayer);

                if (!string.IsNullOrEmpty(shot.HangingScenePath) && ResourceLoader.Exists(shot.HangingScenePath))
                {
                    var branch = GD.Load<PackedScene>(shot.HangingScenePath)!.Instantiate<NHangingBranchEncounterVisuals>();
                    enemyContainer.AddChild(branch);
                }

                var creatureNodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
                var heroNodes = new List<NCreature>();
                var heroSpines = new List<Node2D>();
                for (int hi = 0; hi < players.Count; hi++)
                {
                    Player p = players[hi];
                    var hNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn")!.Instantiate<NCreature>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(hNc, p.Creature);
                    typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(hNc, p.Character.CreateVisuals());
                    allyContainer.AddChild(hNc);
                    heroNodes.Add(hNc);
                    creatureNodes.Add(hNc);
                }
                NCombatRoom.PositionPlayersAndPets(heroNodes, 1.0f, false);

                var enemyNodes = new List<NCreature>();
                var enemySpines = new List<(Node2D sprite, TrailerEnemySpec spec)>();
                foreach (TrailerEnemySpec es in shot.Enemies)
                {
                    MonsterModel m = es.Factory();
                    combatRoomModel.CombatState.CreateCreature(m, CombatSide.Enemy, es.SlotName);
                    var eNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn")!.Instantiate<NCreature>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(eNc, m.Creature);
                    var vis = GD.Load<PackedScene>(es.VisualsPath)!.Instantiate<NCreatureVisuals>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(eNc, vis);
                    eNc.Position = es.Pos;
                    if (Math.Abs(es.Scale - 1.0f) > 0.001f) eNc.Scale = Vector2.One * es.Scale;
                    if (es.ZIndex != 0) eNc.ZIndex = es.ZIndex;
                    enemyContainer.AddChild(eNc);
                    enemyNodes.Add(eNc);
                    creatureNodes.Add(eNc);
                }

                // Warm up _Ready on backgrounds & creatures
                for (int w = 0; w < 4; w++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                // Configure exact dramatic background atmosphere
                if (corridorBg != null)
                {
                    corridorBg.SetMood(shot.CorridorMood, instant: true, fadeSeconds: 0f);
                    if (shot.StainedGlass)
                    {
                        corridorBg.SetStainedGlassWindows(true, instant: true, fadeSeconds: 0f);
                        corridorBg.PulseStainedGlassRefraction(0.88f, 0.85f);
                    }
                    if (shot.EclipseProg > 0.01f)
                    {
                        corridorBg.SetMoodWeights(new Vector3(0.02f, 0.42f, 0.56f), JourneySkyMood.StarryNight, instant: true, fadeSeconds: 0f);
                        corridorBg.SetSolarEclipse(true, shot.EclipseProg, instant: true, fadeSeconds: 0f);
                    }
                    if (shot.LitLanterns < 3)
                        corridorBg.SetLitLanternGroupCount(shot.LitLanterns);
                    if (shot.CelestialPhase.HasValue)
                    {
                        corridorBg.SetCelestialCycle(true, 18f);
                        corridorBg.SetCelestialPhase(shot.CelestialPhase.Value);
                    }
                }
                if (trainBg != null)
                {
                    if (shot.TrainGear > 0)
                        trainBg.SetTrainSpeedGear(shot.TrainGear, immediate: true);
                    if (shot.TrainGear >= 5)
                        trainBg.TriggerRedlineWarningFx();
                }

                // Attach Corsair zip-lines if Corsair Galleon shot!
                NCorsairZiplineCable? zipline = null;
                if (shot.SpecialVfx == "corsair" && enemyNodes.Count >= 3)
                {
                    zipline = NCorsairZiplineCable.EnsureAttachedToContainer(
                        enemyContainer, enemyNodes[0], enemyNodes[1], enemyNodes[2], trainBg);
                    if (zipline != null)
                    {
                        zipline.ManualStepOnly = true;
                        zipline.AdvanceDeterministicForPreview(0.25f);
                    }
                }

                // Hide ALL HP bars / intents / orb UI cleanly!
                foreach (NCreature h in heroNodes)
                {
                    HideAllCreatureUi(h);
                    if (FindSpineSprite(h) is { } hs)
                    {
                        hs.Call("set_update_mode", manualMode);
                        SetSpineClipSafe(hs, "idle_loop", true, heroSpines.Count * 0.41f);
                        hs.Call("update_skeleton", 0f);
                        heroSpines.Add(hs);
                    }
                }

                // Set each monster's Spine clip so frame `shot.HitFrame` lands EXACTLY at `spec.ClipTimeAtHit`!
                float preHitSec = shot.HitFrame * dt;
                for (int ei = 0; ei < enemyNodes.Count; ei++)
                {
                    NCreature e = enemyNodes[ei];
                    TrailerEnemySpec es = shot.Enemies[ei];
                    HideAllCreatureUi(e);
                    if (FindSpineSprite(e) is { } sp)
                    {
                        if (!string.IsNullOrEmpty(es.Skin))
                        {
                            GodotObject? sk = sp.Call("get_skeleton").AsGodotObject();
                            GodotObject? sd = sk?.Call("get_data").AsGodotObject();
                            if (sd?.Call("find_skin", es.Skin).AsGodotObject() != null)
                            {
                                sk!.Call("set_skin_by_name", es.Skin);
                                sk.Call("set_slots_to_setup_pose");
                            }
                        }
                        sp.Call("set_update_mode", manualMode);
                        float startT = MathF.Max(0f, es.ClipTimeAtHit - preHitSec);
                        bool isLoop = es.AnimClip.Contains("idle", StringComparison.OrdinalIgnoreCase);
                        SetSpineClipSafe(sp, es.AnimClip, isLoop, startT, "idle_loop", es.Track1Clip);
                        sp.Call("update_skeleton", 0f);
                        enemySpines.Add((sp, es));
                    }
                }

                Vector2 frontHeroPos = heroNodes[0].GlobalPosition + new Vector2(0f, -125f);
                var paintFx = new List<NPaintSplashVfx>();
                var stampFx = new List<NMisprintStampVfx>();
                var boilerFx = new List<NBoilerSteamVfx>();
                var corsairFx = new List<NCorsairBattleVfx>();

                for (int f = 0; f < shot.TotalFrames; f++)
                {
                    // Re-assert hidden UI in case any node refreshed lazily
                    if (f == 0)
                    {
                        foreach (NCreature h in heroNodes) HideAllCreatureUi(h);
                        foreach (NCreature e in enemyNodes) HideAllCreatureUi(e);
                    }

                    // Trigger Ironclad flinch + custom mod combat VFX on exact attack impact frame!
                    if (f == shot.HitFrame)
                    {
                        if (heroSpines.Count > 0) TriggerHeroFlinch(heroSpines[0]);
                        if (shot.SpecialVfx == "paint")
                        {
                            if (NPaintSplashVfx.PlayAt(vfxLayer, frontHeroPos, 3, addImmediately: true, manualStepOnly: true) is { } p1)
                                paintFx.Add(p1);
                            if (NPaintSplashVfx.PlayAt(vfxLayer, frontHeroPos + new Vector2(42, -18), 2, addImmediately: true, manualStepOnly: true) is { } p2)
                                paintFx.Add(p2);
                        }
                        else if (shot.SpecialVfx == "stamp")
                        {
                            if (NMisprintStampVfx.PlayAt(vfxLayer, frontHeroPos, true, 0, addImmediately: true, manualStepOnly: true) is { } s1)
                                stampFx.Add(s1);
                        }
                        else if (shot.SpecialVfx == "whistle")
                        {
                            if (NBoilerSteamVfx.PlayAt(vfxLayer, frontHeroPos + new Vector2(30, -10), 2, addImmediately: true, manualStepOnly: true) is { } b1)
                                boilerFx.Add(b1);
                            if (NBoilerSteamVfx.PlayAt(vfxLayer, new Vector2(1290f, 640f), 4, addImmediately: true, manualStepOnly: true) is { } b2)
                                boilerFx.Add(b2);
                        }
                        else if (shot.SpecialVfx == "corsair")
                        {
                            if (NCorsairBattleVfx.PlayAt(vfxLayer, NCorsairBattleVfx.EffectMode.BroadsideShot, new Vector2(1140f, 470f), frontHeroPos, addImmediately: true, manualStepOnly: true) is { } c1)
                                corsairFx.Add(c1);
                            if (NCorsairBattleVfx.PlayAt(vfxLayer, NCorsairBattleVfx.EffectMode.CannonImpact, frontHeroPos, frontHeroPos, addImmediately: true, manualStepOnly: true) is { } c2)
                                corsairFx.Add(c2);
                            if (heroSpines.Count > 1) TriggerHeroFlinch(heroSpines[1]);
                        }
                    }
                    else if (shot.SpecialVfx == "corsair" && f == shot.HitFrame - 6)
                    {
                        if (NCorsairBattleVfx.PlayAt(vfxLayer, NCorsairBattleVfx.EffectMode.BroadsideShot, new Vector2(1280f, 468f), frontHeroPos + new Vector2(-110, -25), addImmediately: true, manualStepOnly: true) is { } c0)
                            corsairFx.Add(c0);
                    }

                    // Step manual Spine animations & deterministic backgrounds at exact 60Hz
                    float stepDt = f == 0 ? 0f : dt;
                    if (stepDt > 0f)
                    {
                        foreach (Node2D hs in heroSpines)
                            hs.Call("update_skeleton", stepDt);
                        foreach (var (sp, _) in enemySpines)
                            sp.Call("update_skeleton", stepDt);
                        foreach (var fx in paintFx) if (GodotObject.IsInstanceValid(fx)) fx.StepManual(stepDt);
                        foreach (var fx in stampFx) if (GodotObject.IsInstanceValid(fx)) fx.Advance(stepDt);
                        foreach (var fx in boilerFx) if (GodotObject.IsInstanceValid(fx)) fx.StepManual(stepDt);
                        foreach (var fx in corsairFx) if (GodotObject.IsInstanceValid(fx)) fx.StepManual(stepDt);
                        if (zipline != null && GodotObject.IsInstanceValid(zipline))
                            zipline.AdvanceDeterministicForPreview(stepDt);
                    }
                    float simT = 1.6f + f * dt;
                    trainBg?.SetDeterministicState(simT, 0.35f + f * dt * shot.TrainTravelSpeed);
                    libraryBg?.SetDeterministicState(simT * 2.0f, (simT * 0.045f) % 1.0f);
                    if (corridorBg != null && shot.CelestialPhase.HasValue)
                        corridorBg.SetCelestialPhase((shot.CelestialPhase.Value + f * dt * 0.14f) % 1.0f);

                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    using Image img = viewport.GetTexture().GetImage();
                    string fPath = Path.Combine(shotDir, $"f_{f:D3}.png");
                    Assert(img.SavePng(fPath) == Error.Ok, $"SavePng failed: {fPath}");
                }

                // Cleanup viewport & scene cleanly between shots
                ActionRoom = null;
                RemoveChild(viewport);
                viewport.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                manifest.Add(new
                {
                    slug = shot.Slug,
                    category = shot.Category,
                    zhs = shot.ZhsTitle,
                    eng = shot.EngTitle,
                    tag = shot.TagZhs,
                    frames = shot.TotalFrames,
                    hit_frame = shot.HitFrame,
                    fps = 60,
                });
                GD.Print($"[TRAILER_CAPTURE_OK] {shot.Category,-6} {shot.Slug,-24} frames={shot.TotalFrames} hit={shot.HitFrame}");
            }
        }
        finally
        {
            ActionRoom = null;
            harmony.UnpatchAll(harmony.Id);
        }

        string mPath = Path.Combine(outRoot, "manifest.json");
        File.WriteAllText(mPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"[TRAILER_CAPTURE_ALL_DONE] shots={manifest.Count} out={outRoot}");
    }
}
