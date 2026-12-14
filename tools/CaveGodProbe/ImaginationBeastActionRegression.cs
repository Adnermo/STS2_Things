// Headless gameplay, progressive Van Gogh Starry Night sky shader (0% -> 33% -> 66% -> 100%),
// ThingsScribbled cost scramble & turn-end harvest (1P/2P/4P),
// ThingsDoodleCard whimsical play upside & unplayed turn-end spread, Act 3 A0/A7/A9/Dread scaling,
// bilingual localization, Spine clip/event timing, and live Godot 4.5.1 preview GIF renderer
// for 想象之兽 (ThingsImaginationBeast).
using System.Reflection;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Cards;
using STS2_Things.Compatibility;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Hooks;
using STS2_Things.Monsters;
using STS2_Things.Monsters.ImaginationForms;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static string ImaginationBeastOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--imagination-beast-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/imagination-beast-actions", subdir);
    }

    private static readonly List<object> ImaginationHits = [];
    private static readonly List<float> ImaginationHitTimes = [];
    private static readonly List<string> ImaginationHitClips = [];
    private static int ImaginationAttackCommands;

    private static bool ImaginationBeastCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not ThingsImaginationBeast)
            return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static void RecordImaginationBeastAttack(AttackCommand __instance)
    {
        if (__instance.Attacker?.Monster is not ThingsImaginationBeast)
            return;
        ImaginationAttackCommands++;
        __instance.BeforeDamage(() =>
        {
            if (ActionSprites.Length == 0)
                return Task.CompletedTask;
            var state = new MegaSprite(ActionSprites[0]).GetAnimationState();
            using var track = state.GetCurrent(0);
            if (track == null)
                return Task.CompletedTask;
            float time = track.GetTrackTime();
            string clip = track.GetAnimationName();
            ImaginationHitTimes.Add(time);
            ImaginationHitClips.Add(clip);
            ImaginationHits.Add(new { clock = ActionClock, time, clip });
            return Task.CompletedTask;
        });
    }

    private static void PatchScribbledCardHooks(Harmony harmony)
    {
        string[] patchNames =
        [
            "STS2_Things.Hooks.ScribbledDamageHookPatch",
            "STS2_Things.Hooks.ScribbledBlockHookPatch",
            "STS2_Things.Hooks.ScribbledPowerAmountHookPatch",
            "STS2_Things.Hooks.ScribbledCardPreviewPatch",
            "STS2_Things.Hooks.ScribbledCardDescriptionScopePatch",
            "STS2_Things.Hooks.ScribbledDynamicVarHighlightedPatch",
            "STS2_Things.Hooks.ScribbledDynamicVarToStringPatch",
            "STS2_Things.Hooks.ScribbledCardVisualsPatch",
            "STS2_Things.Hooks.CollagedCardOnPlayPatch",
            "STS2_Things.Hooks.CollagedCardTargetTypePatch",
            "STS2_Things.Hooks.DeconstructedCardPlayablePatch",
            "STS2_Things.Hooks.CollagedCardDescriptionPatch",
            "STS2_Things.Hooks.CollagedCardVisualsPatch",
            "STS2_Things.Hooks.PurityBeforeSideTurnEndScopePatch",
            "STS2_Things.Hooks.PurityAfterSideTurnEndScopePatch",
            "STS2_Things.Hooks.CollagedCardUpgradePreviewPatch",
            "STS2_Things.Hooks.CollagedCardDowngradePreviewPatch",
            "STS2_Things.Hooks.AsciiCardOnPlaySnapshotPatch",
            "STS2_Things.Hooks.AsciiDamageHookPatch",
            "STS2_Things.Hooks.AsciiBlockHookPatch",
            "STS2_Things.Hooks.AsciiPowerAmountHookPatch",
            "STS2_Things.Hooks.AsciiCardPreviewPatch",
            "STS2_Things.Hooks.AsciiCardUpgradePreviewPatch",
            "STS2_Things.Hooks.AsciiCardDowngradePreviewPatch",
            "STS2_Things.Hooks.AsciiCardVisualsPatch",
            "STS2_Things.Hooks.ImaginationNameplateSetCreaturePatch",
            "STS2_Things.Hooks.ImaginationNameplateBoundsPatch",
            "STS2_Things.Hooks.ImaginationNameplateRefreshValuesPatch",
            "STS2_Things.Hooks.ImaginationNameplateShowPatch",
            "STS2_Things.Hooks.ImaginationNameplateHidePatch",
            "STS2_Things.Hooks.DisenchantedStrengthDamagePatch",
            "STS2_Things.Hooks.DisenchantedVigorDamagePatch",
            "STS2_Things.Hooks.DisenchantedVigorBeforeAttackPatch",
            "STS2_Things.Hooks.DisenchantedDexterityBlockPatch",
            "STS2_Things.Hooks.DisenchantedVulnerableDamagePatch",
            "STS2_Things.Hooks.DisenchantedWeakDamagePatch",
            "STS2_Things.Hooks.DisenchantedFrailBlockPatch",
            "STS2_Things.Hooks.DisenchantedFocusOrbPatch",
        ];

        foreach (string name in patchNames)
        {
            Type t = ImplementationAssembly.GetType(name, throwOnError: true)!;
            harmony.CreateClassProcessor(t).Patch();
        }
    }

    private static (CombatState state, ThingsImaginationBeast beast) ImaginationBeastScenario(
        int count,
        int ascension = 0,
        string seed = "imagination-beast-actions",
        string? forcedOpeningFormId = null)
    {
        var players = Enumerable.Range(1, count)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);
        var room = new CombatRoom(ModelDb.Encounter<ThingsImaginationBeastBossEncounter>().ToMutable(), run);
        run.PushRoom(room);
        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(10000);
            player.Creature.SetCurrentHpInternal(10000);
        }

        var beast = Add<ThingsImaginationBeast>(room.CombatState, "imagination_beast");
        ActivateSyntheticCombat(room.CombatState);
        if (!string.IsNullOrWhiteSpace(forcedOpeningFormId))
        {
            beast.ConfigureFormsForTest(ImaginationBeastFormCatalog.CreateDefaultForms(), forcedOpeningFormId);
        }
        return (room.CombatState, beast);
    }

    private static void AssertVanGoghShaderState(
        NJourneyCorridorBackground bg,
        bool expectedActive,
        float expectedProgress,
        string context)
    {
        Assert(bg.VanGoghSkyActive == expectedActive,
            $"{context}: expected bg.VanGoghSkyActive=={expectedActive}, got {bg.VanGoghSkyActive}");
        Assert(MathF.Abs(bg.VanGoghSkyProgress - expectedProgress) < 0.01f,
            $"{context}: expected bg.VanGoghSkyProgress=={expectedProgress:F2}, got {bg.VanGoghSkyProgress:F3}");

        ShaderMaterial skyMat = GetCorridorSkyMaterial(bg, context);
        float activeParam = skyMat.GetShaderParameter("van_gogh_active").AsSingle();
        float expectedActiveFloat = expectedActive ? 1.0f : 0.0f;
        Assert(MathF.Abs(activeParam - expectedActiveFloat) < 0.01f,
            $"{context}: expected shader van_gogh_active=={expectedActiveFloat:F2}, got {activeParam:F3}");
    }

    private sealed class SyntheticProbeForm : ImaginationBeastFormBase
    {
        private readonly string[] _cycleMoveIds;
        private readonly List<string>? _eventLog;

        public override string FormId { get; }
        public override ImaginationCorridorStyleSpec CorridorStyle { get; }

        public SyntheticProbeForm(
            string formId,
            string[] cycleMoveIds,
            ImaginationCorridorStyleSpec style,
            List<string>? eventLog = null)
        {
            FormId = formId;
            _cycleMoveIds = cycleMoveIds;
            CorridorStyle = style;
            _eventLog = eventLog;
        }

        public override ImaginationFormMoveSet BuildMoveSet(ThingsImaginationBeast boss)
        {
            var moves = new MoveState[_cycleMoveIds.Length];
            for (int i = 0; i < _cycleMoveIds.Length; i++)
            {
                bool isLast = i == _cycleMoveIds.Length - 1;
                string moveId = _cycleMoveIds[i];
                moves[i] = new MoveState(
                    moveId,
                    async _ =>
                    {
                        _eventLog?.Add($"move:{FormId}:{moveId}");
                        if (isLast)
                        {
                            await boss.CompleteCurrentFormCycleAsync(singleFormSurge: 0.72f, waveDurationSeconds: 1.2f);
                        }
                    },
                    isLast ? new BuffIntent() : new SingleAttackIntent(12));
            }

            return new ImaginationFormMoveSet(FormId, cycleMoves: moves);
        }

        public override Task OnEnterFormAsync(ImaginationFormTransitionContext context)
        {
            _eventLog?.Add($"enter:{FormId}");
            return Task.CompletedTask;
        }

        public override Task OnExitFormAsync(ImaginationFormTransitionContext context)
        {
            _eventLog?.Add($"exit:{FormId}");
            return Task.CompletedTask;
        }

        public override void OnEnterFormSync(ThingsImaginationBeast boss, ThingsFlowingScribblesPower? scribblesPower)
        {
            _eventLog?.Add($"sync_enter:{FormId}");
        }
    }

    private sealed class LoggingStarryNightWrapper : ImaginationBeastFormBase
    {
        private readonly StarryNightImaginationForm _inner = new();
        private readonly List<string> _eventLog;

        public LoggingStarryNightWrapper(List<string> eventLog) => _eventLog = eventLog;

        public override string FormId => _inner.FormId;
        public override string DisplayKey => _inner.DisplayKey;
        public override bool IsOpeningForm => true;
        public override ImaginationCorridorStyleSpec CorridorStyle => _inner.CorridorStyle;

        public override ImaginationFormMoveSet BuildMoveSet(ThingsImaginationBeast boss) => _inner.BuildMoveSet(boss);

        public override Task OnEnterFormAsync(ImaginationFormTransitionContext context)
        {
            _eventLog.Add($"enter:{FormId}");
            return Task.CompletedTask;
        }

        public override Task OnExitFormAsync(ImaginationFormTransitionContext context)
        {
            _eventLog.Add($"exit:{FormId}");
            return Task.CompletedTask;
        }
    }

    private static ShaderMaterial GetCorridorInteriorMaterial(NJourneyCorridorBackground bg, string context)
    {
        var layer00 = bg.GetNodeOrNull<Control>("Layer_00");
        Assert(layer00 != null, $"{context}: missing Layer_00");
        TextureRect? interior = null;
        void Walk(Node n)
        {
            if (interior != null)
                return;
            if (n is TextureRect tr && tr.Name == "CorridorInterior")
            {
                interior = tr;
                return;
            }
            for (int i = 0; i < n.GetChildCount(); i++)
                Walk(n.GetChild(i));
        }
        Walk(layer00!);
        Assert(interior?.Material is ShaderMaterial, $"{context}: missing CorridorInterior ShaderMaterial");
        return (ShaderMaterial)interior!.Material!;
    }

    private async Task VerifyImaginationBeastActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "actions");
        Directory.CreateDirectory(output);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        // 1. ModelDb registration, Boss map icons, Power icon, Status Card portrait, Affliction overlay, Custom Doodle Shader!
        {
            var encounter = ModelDb.Encounter<ThingsImaginationBeastBossEncounter>();
            var beast = ModelDb.Monster<ThingsImaginationBeast>();
            var power = ModelDb.Power<ThingsFlowingScribblesPower>();
            var affliction = ModelDb.Affliction<ThingsScribbled>();
            var collagedAffliction = ModelDb.Affliction<ThingsCollaged>();
            var doodle = ModelDb.Card<ThingsDoodleCard>();

            Assert(encounter.RoomType == RoomType.Boss, "ThingsImaginationBeastBossEncounter must be RoomType.Boss");
            Assert(encounter.BossNodePath == "res://images/map/imagination_beast_boss_icon",
                $"Unexpected BossNodePath: {encounter.BossNodePath}");
            Assert(ResourceLoader.Exists("res://images/map/imagination_beast_boss_icon.png"), "Missing Boss map icon");
            Assert(ResourceLoader.Exists("res://images/map/imagination_beast_boss_icon_outline.png"), "Missing Boss map outline");
            Assert(ResourceLoader.Exists("res://images/ui/run_history/things_imagination_beast_boss_encounter.png"), "Missing run_history icon");
            Assert(ResourceLoader.Exists("res://images/ui/run_history/things_imagination_beast_boss_encounter_outline.png"), "Missing run_history outline");
            Assert(ResourceLoader.Exists(power.ResolvedBigIconPath), $"Missing power big icon: {power.ResolvedBigIconPath}");
            Assert(ResourceLoader.Exists(doodle.PortraitPath), $"Missing doodle card portrait: {doodle.PortraitPath}");
            Assert(ResourceLoader.Exists(affliction.OverlayPath), $"Missing ThingsScribbled overlay: {affliction.OverlayPath}");
            Assert(ResourceLoader.Exists(NScribbledCardOverlay.EffectScenePath), $"Missing NScribbledCardOverlay effect: {NScribbledCardOverlay.EffectScenePath}");
            Assert(ResourceLoader.Exists(collagedAffliction.OverlayPath), $"Missing ThingsCollaged overlay: {collagedAffliction.OverlayPath}");
            Assert(ResourceLoader.Exists(NCollagedCardOverlay.EffectScenePath), $"Missing NCollagedCardOverlay effect: {NCollagedCardOverlay.EffectScenePath}");
            Assert(ResourceLoader.Exists(ImaginationCorridorStyleSpec.Collage.CorridorTexPath), "Missing collage_corridor.png");
            Assert(ResourceLoader.Exists(ImaginationCorridorStyleSpec.Collage.SkyPanoramaTexPath), "Missing collage_sky_panorama.png");
            Assert(ResourceLoader.Exists(ImaginationCorridorStyleSpec.StarryNight.SpineSkinTexPath!), "Missing StarryNight Spine skin atlas page");
            Assert(ResourceLoader.Exists(ImaginationCorridorStyleSpec.Collage.SpineSkinTexPath!), "Missing Collage Spine skin atlas page");
            foreach (string theatreAsset in NCollageTheatreStage.AllTheatreAssetPaths)
                Assert(ResourceLoader.Exists(theatreAsset), $"Missing Collage theatre cutout asset: {theatreAsset}");
            Assert(ResourceLoader.Exists("res://shaders/monsters/imagination_beast_doodle.gdshader"), "Missing whale doodle shader");
            Assert(ResourceLoader.Exists("res://materials/monsters/imagination_beast_doodle.tres"), "Missing whale doodle material");
            Assert(ResourceLoader.Exists("res://scenes/creature_visuals/imagination_beast.tscn"), "Missing imagination_beast.tscn");

            // Confirm standalone Boss encounter does NOT contaminate vanilla Glory pool
            var gloryAct = ModelDb.Act<MegaCrit.Sts2.Core.Models.Acts.Glory>();
            Assert(!gloryAct.AllEncounters.Any(e => e is ThingsImaginationBeastBossEncounter),
                "ThingsImaginationBeastBossEncounter must remain standalone and not mutate vanilla Glory pool!");
        }

        // 2. Standalone NJourneyCorridorBackground.SetVanGoghSky(0 / 0.33 / 0.66 / 1.0) shader verification!
        {
            const string bgPath = "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn";
            var bgAssets = new BackgroundAssets("things_imagination_beast_boss_encounter", new Rng(1u));
            var standaloneRoom = new CaveGodProbeRoom();
            AddChild(standaloneRoom);
            var standaloneBg = MountEclipseDevourerCorridor(standaloneRoom, bgPath, bgAssets);
            try
            {
                foreach (float p in new[] { 0.0f, 0.33f, 0.66f, 1.0f })
                {
                    standaloneBg.SetVanGoghSky(p > 0f, p, surge: p >= 1.0f ? 0.9f : 0f, instant: true, fadeSeconds: 0f);
                    AssertVanGoghShaderState(standaloneBg, p > 0f, p, $"StandaloneVanGogh({p:F2})");
                }
                standaloneBg.SetVanGoghSky(false, 0.0f, surge: 0f, instant: true, fadeSeconds: 0f);
                standaloneBg.SetVanGoghSky(true, 1.0f, surge: 1.0f, instant: false, fadeSeconds: 1.8f);
                standaloneBg._Process(0.9);
                Assert(standaloneBg.VanGoghSkyCurrentProgress > 0.35f && standaloneBg.VanGoghSkyCurrentProgress < 0.99f,
                    $"Smooth SetVanGoghSky fade did not interpolate cleanly: {standaloneBg.VanGoghSkyCurrentProgress:F3}");
            }
            finally
            {
                standaloneRoom.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }

        var room = new CaveGodProbeRoom();
        AddChild(room);
        ActionRoom = room;
        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        const string bossBgPath = "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn";
        var bossBgAssets = new BackgroundAssets("things_imagination_beast_boss_encounter", new Rng(7u));
        var bg = MountEclipseDevourerCorridor(room, bossBgPath, bossBgAssets);

        var harmony = new Harmony("ThingsImaginationBeast.ActionRegression");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ImaginationBeastCreatureNode)));
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.Wait), [typeof(float), typeof(CancellationToken), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionWait)));
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.CustomScaledWait)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionScaledWait)));
        harmony.Patch(AccessTools.Method(typeof(AttackCommand), nameof(AttackCommand.Execute)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordImaginationBeastAttack)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetterReg)
            harmony.Patch(spGetterReg, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        PatchScribbledCardHooks(harmony);

        var results = new List<object>();
        try
        {
            // 3. Full Move Cycle + Spine Event Timing + Progressive Van Gogh Sky (0% -> 33% -> 66% -> 100%) across 1P & 4P!
            foreach (int count in new[] { 1, 4 })
            {
                var (state, beast) = ImaginationBeastScenario(count, ascension: 0, seed: $"imagination-p{count}");
                var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, beast.Creature);
                var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
                ActionRoom = null;
                nodes.Add(node);
                room.AddChild(node);
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;

                var sprite = visuals.GetNode<Node2D>("Visuals");
                sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                ActionSprites = [sprite];
                var animator = beast.GenerateAnimator(new MegaSprite(sprite));
                typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(node, animator);

                // Verify custom flowing-doodle shader is intact (NOT overwritten by NJourneyCorridorBackground!)
                // Explicitly force Standard mode so default-on Low-Perf still exercises the full shader assertion.
                {
                    bool? prevForce = ThingsPerfProfile.ForceLowPerfForProbe;
                    ThingsPerfProfile.ForceLowPerfForProbe = false;
                    try
                    {
                        var normalMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;
                        ThingsPerfProfile.SyncMaterialShaderVariant(
                            normalMat,
                            "res://shaders/monsters/imagination_beast_doodle.gdshader",
                            "res://shaders/monsters/imagination_beast_doodle_lowperf.gdshader");
                        bg.RefreshBindingsAndApply();
                        normalMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;
                        Assert(normalMat != null && normalMat.Shader?.ResourcePath?.EndsWith("imagination_beast_doodle.gdshader") == true,
                            $"Whale custom doodle shader missing or overwritten! Got: {normalMat?.Shader?.ResourcePath}");
                    }
                    finally
                    {
                        ThingsPerfProfile.ForceLowPerfForProbe = prevForce;
                        bg.RefreshBindingsAndApply();
                        if (visuals.SpineBody?.GetNormalMaterial() is ShaderMaterial restoreMat)
                        {
                            ThingsPerfProfile.SyncMaterialShaderVariant(
                                restoreMat,
                                "res://shaders/monsters/imagination_beast_doodle.gdshader",
                                "res://shaders/monsters/imagination_beast_doodle_lowperf.gdshader");
                        }
                    }
                }

                beast.ConfigureFormsForTest(
                    ImaginationBeastFormCatalog.CreateDefaultForms(),
                    forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
                await beast.BeforeCombatStart();
                var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>();
                Assert(scribbles != null && scribbles.PaintStage == 0 && !scribbles.IsStarryMaelstrom,
                    "Boss must start combat with ThingsFlowingScribblesPower at stage 0 (0%)");
                AssertVanGoghShaderState(bg, false, 0f, $"Init/{count}P");

                // T1: BRUSH_SWEEP_MOVE -> 0% -> 100% full Starry Night directly, 2 Sloppy Doodles in Draw, 2 queued Scribbled per player!
                {
                    ImaginationHits.Clear(); ImaginationHitTimes.Clear(); ImaginationHitClips.Clear(); ImaginationAttackCommands = 0;
                    ActionClock = 0;
                    await (Task)typeof(ThingsImaginationBeast).GetMethod("BrushSweepMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(beast, [state.PlayerCreatures.ToArray()])!;

                    Assert(ImaginationAttackCommands == 1 && ImaginationHitTimes.Count == 1, $"BrushSweep/{count}P expected 1 hit");
                    Assert(ImaginationHitClips[0] == "brush_sweep" && Math.Abs(ImaginationHitTimes[0] - ThingsImaginationBeast.BrushSweepContact) < 0.04,
                        $"BrushSweep/{count}P hit at {ImaginationHitClips[0]}@{ImaginationHitTimes[0]:F3}; expected brush_sweep@{ThingsImaginationBeast.BrushSweepContact:F3}");
                    Assert(scribbles!.PaintStage == ThingsFlowingScribblesPower.MaxPaintStage &&
                           scribbles.IsStarryMaelstrom &&
                           MathF.Abs(scribbles.CurrentVanGoghProgress - 1.00f) < 0.01f &&
                           beast.Phase == ImaginationBeastPhase.OpeningPaintOver,
                        $"BrushSweep/{count}P expected full stage 3 (100%) while staying in OpeningPaintOver, got stage={scribbles.PaintStage}, phase={beast.Phase}");
                    AssertVanGoghShaderState(bg, true, 1.00f, $"T1/{count}P");
                    foreach (var p in state.Players)
                    {
                        int doodles = p.PlayerCombatState!.DrawPile.Cards.Count(c => c is ThingsDoodleCard);
                        Assert(doodles == 2, $"T1/{count}P expected 2 Sloppy Doodles in Draw Pile, got {doodles}");
                        Assert(scribbles.GetPendingScribbles(p) == 2, $"T1/{count}P expected 2 pending Scribbles, got {scribbles.GetPendingScribbles(p)}");
                    }
                    results.Add(new { count, move = "BrushSweep", stage = scribbles.PaintStage, hit = ImaginationHitTimes.ToArray() });
                }

                // Player Turn Start: apply ThingsScribbled + scramble cost to 0..2, play 1 scribbled card (washes off!),
                // leave remaining scribbled card(s) unplayed -> BeforeFlush grants Boss Block per card & Strength once/round!
                {
                    await scribbles!.BeforeSideTurnStart(Choice, CombatSide.Player, state.PlayerCreatures, state);
                    int blockBefore = beast.Creature.Block;
                    int strBefore = beast.Creature.GetPowerAmount<StrengthPower>();
                    int totalUnplayedExpected = 0;

                    foreach (var p in state.Players)
                    {
                        await CardPileCmd.Draw(Choice, 5, p);
                        await scribbles.AfterPlayerTurnStartLate(Choice, p);
                        var afflicted = p.PlayerCombatState!.Hand.Cards.Where(c => c.Affliction is ThingsScribbled).ToList();
                        Assert(afflicted.Count == 2, $"Player turn start/{count}P expected 2 Scribbled cards, got {afflicted.Count}");
                        foreach (var c in afflicted)
                        {
                            int cost = c.EnergyCost.GetAmountToSpend();
                            Assert(cost is >= ThingsScribbled.MinScrambledCost and <= ThingsScribbled.MaxScrambledCostInclusive,
                                $"Scribbled cost out of [1..3]: {cost} on {c.Id}");
                        }

                        // Simulate playing the first scribbled card -> must wash off ThingsScribbled cleanly!
                        var played = afflicted[0];
                        int playedCost = played.EnergyCost.GetAmountToSpend();
                        var fakePlay = new CardPlay
                        {
                            Card = played,
                            Player = p,
                            Target = beast.Creature,
                            ResultPile = PileType.Discard,
                            Resources = new ResourceInfo { EnergySpent = playedCost, EnergyValue = playedCost, StarsSpent = 0, StarValue = 0 },
                            IsAutoPlay = false,
                            PlayIndex = 0,
                            PlayCount = 1,
                        };
                        await scribbles.AfterCardPlayed(Choice, fakePlay);
                        Assert(played.Affliction == null, "Playing a Scribbled card must wash off ThingsScribbled!");

                        // Leave the 2nd scribbled card unplayed -> BeforeFlush harvests it!
                        totalUnplayedExpected += 1;
                        await scribbles.BeforeFlush(Choice, p);
                        Assert(!p.PlayerCombatState.Hand.Cards.Any(c => c.Affliction is ThingsScribbled),
                            "BeforeFlush must clear all remaining ThingsScribbled afflictions from Hand!");
                    }

                    int expectedBlockDelta = totalUnplayedExpected * ThingsFlowingScribblesPower.HarvestBlockPerCard;
                    Assert(beast.Creature.Block == blockBefore && scribbles.PendingHarvestBlock == expectedBlockDelta,
                        $"BeforeFlush/{count}P must defer +{expectedBlockDelta} Block across ClearBlock (blk={beast.Creature.Block}, pending={scribbles.PendingHarvestBlock})");
                    await beast.Creature.AfterTurnStart(CombatSide.Enemy);
                    await scribbles.AfterSideTurnStart(CombatSide.Enemy, [beast.Creature], state);
                    Assert(beast.Creature.Block == expectedBlockDelta && scribbles.PendingHarvestBlock == 0,
                        $"AfterSideTurnStart(Enemy)/{count}P expected {expectedBlockDelta} persisted harvest Block after ClearBlock, got blk={beast.Creature.Block}, pending={scribbles.PendingHarvestBlock}");
                    Assert(beast.Creature.GetPowerAmount<StrengthPower>() == strBefore + ThingsFlowingScribblesPower.HarvestStrengthGain,
                        $"BeforeFlush/{count}P expected +{ThingsFlowingScribblesPower.HarvestStrengthGain} Strength (capped once/round even in 4P!), got +{beast.Creature.GetPowerAmount<StrengthPower>() - strBefore}");
                }

                // T2: STAR_TAIL_SLAM_MOVE -> 2 hits + Block + Strength + 1 Sloppy Doodle in Discard -> enters FormCycle & switches form!
                {
                    ImaginationHits.Clear(); ImaginationHitTimes.Clear(); ImaginationHitClips.Clear(); ImaginationAttackCommands = 0;
                    int blkBeforeSlam = beast.Creature.Block;
                    int strBeforeSlam = beast.Creature.GetPowerAmount<StrengthPower>();
                    int[] discardDoodlesBeforeSlam = state.Players
                        .Select(p => p.PlayerCombatState!.DiscardPile.Cards.Count(c => c is ThingsDoodleCard))
                        .ToArray();
                    ActionClock = 0;
                    await (Task)typeof(ThingsImaginationBeast).GetMethod("StarTailSlamMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(beast, [state.PlayerCreatures.ToArray()])!;
                    Assert(ImaginationHitTimes.Count == 2, $"StarTailSlam/{count}P expected 2 hits, got {ImaginationHitTimes.Count}");
                    Assert(scribbles!.PaintStage == 3 && scribbles.IsStarryMaelstrom && beast.Phase == ImaginationBeastPhase.FormCycle,
                        $"StarTailSlam/{count}P expected stage 3 (100% Starry Maelstrom) & FormCycle, got stage={scribbles.PaintStage}, phase={beast.Phase}");
                    Assert(beast.Creature.Block > blkBeforeSlam && (count > 1 || beast.Creature.Block - blkBeforeSlam == 18),
                        $"StarTailSlam/{count}P expected +18 A0 Block (scaled in 4P), got +{beast.Creature.Block - blkBeforeSlam}");
                    Assert(beast.Creature.GetPowerAmount<StrengthPower>() == strBeforeSlam + 1,
                        $"StarTailSlam/{count}P expected +1 RewriteStrength, got +{beast.Creature.GetPowerAmount<StrengthPower>() - strBeforeSlam}");
                    for (int pi = 0; pi < state.Players.Count; pi++)
                    {
                        int afterDoodles = state.Players[pi].PlayerCombatState!.DiscardPile.Cards.Count(c => c is ThingsDoodleCard);
                        Assert(afterDoodles == discardDoodlesBeforeSlam[pi] + 1,
                            $"StarTailSlam/{count}P player {pi} expected +1 Sloppy Doodle in Discard Pile, got +{afterDoodles - discardDoodlesBeforeSlam[pi]}");
                    }
                    Assert(beast.ActiveFormId != StarryNightImaginationForm.StarryNightFormId,
                        $"StarTailSlam/{count}P in multi-form mode must switch out of starry_night, got {beast.ActiveFormId}");
                    AssertVanGoghShaderState(bg, true, 1.00f, $"T2/{count}P");
                }

                // Phase 2 swapped 2-move Starry cycle: M1 IMPASTO_TIDE (3 hits + Block + 1 Draw Doodle + Scribbled) -> M2 STARRY_DELUGE (1 hit + Str + 2 Discard Doodles + switch out)
                {
                    await beast.SwitchToFormAsync(StarryNightImaginationForm.StarryNightFormId, triggerRadialWave: false);

                    ImaginationHits.Clear(); ImaginationHitTimes.Clear(); ImaginationHitClips.Clear(); ImaginationAttackCommands = 0;
                    int blkBeforeImpasto = beast.Creature.Block;
                    int[] drawDoodlesBeforeImpasto = state.Players
                        .Select(p => p.PlayerCombatState!.DrawPile.Cards.Count(c => c is ThingsDoodleCard))
                        .ToArray();
                    int[] pendingBeforeImpasto = state.Players
                        .Select(p => scribbles!.GetPendingScribbles(p))
                        .ToArray();
                    ActionClock = 0;
                    await (Task)typeof(ThingsImaginationBeast).GetMethod("ImpastoTideMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(beast, [state.PlayerCreatures.ToArray()])!;
                    Assert(ImaginationHitTimes.Count == 3 && ImaginationHitClips.All(c => c == "impasto_tide"),
                        $"ImpastoTide/{count}P expected 3 impasto_tide hits, got {ImaginationHitTimes.Count}");
                    Assert(beast.Creature.Block > blkBeforeImpasto && (count > 1 || beast.Creature.Block - blkBeforeImpasto == 26),
                        $"ImpastoTide/{count}P expected +26 A0 Block (scaled in 4P), got +{beast.Creature.Block - blkBeforeImpasto}");
                    for (int pi = 0; pi < state.Players.Count; pi++)
                    {
                        int afterDraw = state.Players[pi].PlayerCombatState!.DrawPile.Cards.Count(c => c is ThingsDoodleCard);
                        Assert(afterDraw == drawDoodlesBeforeImpasto[pi] + 1,
                            $"ImpastoTide/{count}P player {pi} expected +1 Sloppy Doodle in Draw Pile, got +{afterDraw - drawDoodlesBeforeImpasto[pi]}");
                        int afterPending = scribbles!.GetPendingScribbles(state.Players[pi]);
                        Assert(afterPending == pendingBeforeImpasto[pi] + 2,
                            $"ImpastoTide/{count}P player {pi} expected +2 pending Scribbles at A0, got +{afterPending - pendingBeforeImpasto[pi]}");
                    }
                    float[] impastoHits = ImaginationHitTimes.ToArray();

                    ImaginationHits.Clear(); ImaginationHitTimes.Clear(); ImaginationHitClips.Clear(); ImaginationAttackCommands = 0;
                    int strBeforeDeluge = beast.Creature.GetPowerAmount<StrengthPower>();
                    int[] discardDoodlesBeforeDeluge = state.Players
                        .Select(p => p.PlayerCombatState!.DiscardPile.Cards.Count(c => c is ThingsDoodleCard))
                        .ToArray();
                    ActionClock = 0;
                    await (Task)typeof(ThingsImaginationBeast).GetMethod("StarryDelugeMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(beast, [state.PlayerCreatures.ToArray()])!;
                    Assert(ImaginationHitTimes.Count == 1 && ImaginationHitClips[0] == "starry_deluge" &&
                           Math.Abs(ImaginationHitTimes[0] - ThingsImaginationBeast.StarryDelugeContact) < 0.04,
                        $"StarryDeluge/{count}P timing mismatch: {string.Join(",", ImaginationHitClips)}@{string.Join(",", ImaginationHitTimes)}");
                    Assert(beast.Creature.GetPowerAmount<StrengthPower>() == strBeforeDeluge + 1,
                        $"StarryDeluge/{count}P expected +1 ManicDraftStrength, got +{beast.Creature.GetPowerAmount<StrengthPower>() - strBeforeDeluge}");
                    for (int pi = 0; pi < state.Players.Count; pi++)
                    {
                        int afterDiscard = state.Players[pi].PlayerCombatState!.DiscardPile.Cards.Count(c => c is ThingsDoodleCard);
                        Assert(afterDiscard == discardDoodlesBeforeDeluge[pi] + 2,
                            $"StarryDeluge/{count}P player {pi} expected +2 Sloppy Doodles in Discard Pile, got +{afterDiscard - discardDoodlesBeforeDeluge[pi]}");
                        Assert(scribbles!.GetPendingScribbles(state.Players[pi]) == 0,
                            $"StarryDeluge/{count}P in multi-form mode must not queue Scribbled and must clear queues on switch out, got {scribbles.GetPendingScribbles(state.Players[pi])}");
                    }
                    Assert(beast.ActiveFormId != StarryNightImaginationForm.StarryNightFormId,
                        $"StarryDeluge/{count}P in multi-form mode must switch out of starry_night, got {beast.ActiveFormId}");
                    results.Add(new { count, phase2 = "OK", impellerHits = impastoHits });
                }

                // Boss death must restore sky to calm Journey Daylight (VanGoghSkyActive == false, 0%)!
                ActionRoom = null;
                nodes.Clear();
                node.QueueFree();
                ActionSprites = [];
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;

                await CreatureCmd.Damage(Choice, beast.Creature, 100000m,
                    ValueProp.Unpowered | ValueProp.Unblockable, state.Players[0].Creature);
                Assert(beast.Creature.IsDead, $"Killing Beast of Imagination failed ({count}P)");
                Assert(!bg.VanGoghSkyActive && MathF.Abs(bg.VanGoghSkyProgress) < 0.01f,
                    $"Boss death must dissolve Van Gogh sky back to 0%, got active={bg.VanGoghSkyActive} prog={bg.VanGoghSkyProgress:F2}");

                DeactivateSyntheticCombat();
            }

            // 4. Act 3 A0/A8+/Dread HP Scaling, No Half-HP Surge Buff, Full 2-Turn Opening -> 8-Form Deterministic Sequence & ThingsDoodleCard Checks!
            {
                static int ReadBeastInternalInt(ThingsImaginationBeast target, string propertyName) =>
                    (int)typeof(ThingsImaginationBeast).GetProperty(propertyName, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(target)!;

                var (state0, beast0) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-a0-hp");
                await beast0.BeforeCombatStart();
                Assert(beast0.Creature.MaxHp == 600, $"A0 HP must be 600, got {beast0.Creature.MaxHp}");
                Assert(ReadBeastInternalInt(beast0, "BrushSweepDamage") == 17 &&
                       ReadBeastInternalInt(beast0, "StarTailSlamDamage") == 11 &&
                       ReadBeastInternalInt(beast0, "StarTailSlamBlock") == 18 &&
                       ReadBeastInternalInt(beast0, "RewriteStrength") == 1 &&
                       ReadBeastInternalInt(beast0, "ImpastoTideDamage") == 6 &&
                       ReadBeastInternalInt(beast0, "ImpastoTideBlock") == 26 &&
                       ReadBeastInternalInt(beast0, "StarryDelugeDamage") == 23,
                    $"A0 StarryNight stats mismatch: Brush={ReadBeastInternalInt(beast0, "BrushSweepDamage")}, Tail={ReadBeastInternalInt(beast0, "StarTailSlamDamage")}, TailBlk={ReadBeastInternalInt(beast0, "StarTailSlamBlock")}, RewriteStr={ReadBeastInternalInt(beast0, "RewriteStrength")}, Impasto={ReadBeastInternalInt(beast0, "ImpastoTideDamage")}, ImpastoBlk={ReadBeastInternalInt(beast0, "ImpastoTideBlock")}, Deluge={ReadBeastInternalInt(beast0, "StarryDelugeDamage")}");
                Assert(CollageImaginationForm.ScissorSnipDamage == 10 &&
                       CollageImaginationForm.CutoutRebindDamage == 22 &&
                       CollageImaginationForm.CutoutRebindBlock == 26 &&
                       PicassoImaginationForm.PerspectiveCleaveDamage == 6 &&
                       PicassoImaginationForm.PrismRefractDamage == 22 &&
                       PicassoImaginationForm.PrismRefractBlock == 26 &&
                       InkWashImaginationForm.InkCalligraphyDamage == 21 &&
                       InkWashImaginationForm.WaterfallInkDamage == 24 &&
                       InkWashImaginationForm.WaterfallInkBlock == 26 &&
                       AeroImaginationForm.AquaRippleDamage == 6 &&
                       AeroImaginationForm.AquaRippleRevisitVigor == 2 &&
                       AeroImaginationForm.BubbleCascadeDamage == 22 &&
                       AeroImaginationForm.BubbleCascadeBlock == 28 &&
                       MaximalistImaginationForm.GildedMenagerieDamage == 7 &&
                       MaximalistImaginationForm.HoardVigor == 3 &&
                       MaximalistImaginationForm.KaleidoscopeFinaleDamage == 14 &&
                       MaximalistImaginationForm.KaleidoscopeFinaleBlock == 14 &&
                       MaximalistImaginationForm.HoardDistillStrength == 1 &&
                       AsciiImaginationForm.AsciiPulseDamage == 10 &&
                       AsciiImaginationForm.TerminalOverflowDamage == 23 &&
                       AsciiImaginationForm.TerminalOverflowBlock == 26 &&
                       RealismImaginationForm.ColdTideDamage == 13 &&
                       RealismImaginationForm.ColdTideBlock == 11 &&
                       RealismImaginationForm.AbyssalBreachDamage == 26 &&
                       RealismImaginationForm.AbyssalBreachBlock == 18 &&
                       RealismImaginationForm.RealityCrushDamage == 18,
                    $"A0 multi-form stats/I1/I2 mismatch (AeroRevisitVigor={AeroImaginationForm.AquaRippleRevisitVigor}, HoardVigor={MaximalistImaginationForm.HoardVigor}, HoardDistillStr={MaximalistImaginationForm.HoardDistillStrength})");
                DeactivateSyntheticCombat();

#if STS2_V114_0
                {
                    ActModel[] dreadActs =
                    [
                        ModelDb.Act<MegaCrit.Sts2.Core.Models.Acts.Overgrowth>().ToMutable(),
                        ModelDb.Act<STS2_Things.Acts.ThingsDepths>().ToMutable(),
                        ModelDb.Act<MegaCrit.Sts2.Core.Models.Acts.Glory>().ToMutable(),
                    ];
                    foreach (var (asc, expectedHp, expectedAeroRevisitVigor, expectedRewriteStr, expectedHoardVigor, expectedHoardDistillStr) in new[]
                    {
                        (0, 625, 3, 1, 3, 1),
                        (9, 670, 6, 2, 5, 2),
                    })
                    {
                        var dPlayers = new List<Player> { Player.CreateForNewRun<Ironclad>(UnlockState.all, 1) };
                        var dRun = RunState.CreateForNewRun(dPlayers, dreadActs.Select(a => (ActModel)a.MutableClone()).ToList(), Array.Empty<ModifierModel>(), GameMode.Dread, false, asc, $"imagination-dread-a{asc}");
                        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, dRun);
                        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(asc));
                        ProbeRuntimeApi.PrepareSelectors(dRun);
                        var dRoom = new CombatRoom(ModelDb.Encounter<ThingsImaginationBeastBossEncounter>().ToMutable(), dRun);
                        dRun.PushRoom(dRoom);
                        foreach (var pl in dPlayers)
                        {
                            pl.ResetCombatState();
                            dRoom.CombatState.AddPlayer(pl);
                            pl.PopulateCombatState(pl.RunState.Rng.Shuffle, dRoom.CombatState);
                        }
                        var dBeast = Add<ThingsImaginationBeast>(dRoom.CombatState, "imagination_beast");
                        ActivateSyntheticCombat(dRoom.CombatState);
                        await dBeast.BeforeCombatStart();
                        Assert(dBeast.Creature.MaxHp == expectedHp, $"Dread A{asc} HP must be {expectedHp}, got {dBeast.Creature.MaxHp}");
                        Assert(AeroImaginationForm.AquaRippleRevisitVigor == expectedAeroRevisitVigor,
                            $"Dread A{asc} Aero AquaRippleRevisitVigor (I2) must be {expectedAeroRevisitVigor}, got {AeroImaginationForm.AquaRippleRevisitVigor}");
                        Assert(ReadBeastInternalInt(dBeast, "RewriteStrength") == expectedRewriteStr &&
                               MaximalistImaginationForm.HoardVigor == expectedHoardVigor &&
                               MaximalistImaginationForm.HoardDistillStrength == expectedHoardDistillStr,
                            $"Dread A{asc} I1 mismatch: RewriteStr={ReadBeastInternalInt(dBeast, "RewriteStrength")}/{expectedRewriteStr}, HoardVigor={MaximalistImaginationForm.HoardVigor}/{expectedHoardVigor}, HoardDistillStr={MaximalistImaginationForm.HoardDistillStrength}/{expectedHoardDistillStr}");
                        Assert(ReadBeastInternalInt(dBeast, "BrushSweepDamage") == (asc >= 9 ? 23 : 19) &&
                               MaximalistImaginationForm.KaleidoscopeFinaleDamage == (asc >= 9 ? 19 : 16) &&
                               RealismImaginationForm.ColdTideDamage == (asc >= 9 ? 16 : 14) &&
                               RealismImaginationForm.AbyssalBreachDamage == (asc >= 9 ? 32 : 28) &&
                               ReadBeastInternalInt(dBeast, "StarTailSlamBlock") == (asc >= 9 ? 25 : 21) &&
                               ReadBeastInternalInt(dBeast, "ImpastoTideBlock") == (asc >= 9 ? 34 : 30) &&
                               MaximalistImaginationForm.KaleidoscopeFinaleBlock == (asc >= 9 ? 21 : 17) &&
                               RealismImaginationForm.ColdTideBlock == (asc >= 9 ? 15 : 13) &&
                               RealismImaginationForm.AbyssalBreachBlock == (asc >= 9 ? 25 : 21),
                            $"Dread A{asc} damage/block bonus mismatch: Brush={ReadBeastInternalInt(dBeast, "BrushSweepDamage")}, Finale={MaximalistImaginationForm.KaleidoscopeFinaleDamage}, ColdTide={RealismImaginationForm.ColdTideDamage}, Breach={RealismImaginationForm.AbyssalBreachDamage}, TailBlk={ReadBeastInternalInt(dBeast, "StarTailSlamBlock")}, ImpastoBlk={ReadBeastInternalInt(dBeast, "ImpastoTideBlock")}, FinaleBlk={MaximalistImaginationForm.KaleidoscopeFinaleBlock}, ColdTideBlk={RealismImaginationForm.ColdTideBlock}, BreachBlk={RealismImaginationForm.AbyssalBreachBlock}");
                        DeactivateSyntheticCombat();
                    }
                }
#endif

                var (state, beast) = ImaginationBeastScenario(count: 1, ascension: 9, seed: "imagination-a9-seq");
                await beast.BeforeCombatStart();
                Assert(beast.Creature.MaxHp == 645, $"A8+/A9 HP must be 645, got {beast.Creature.MaxHp}");
                Assert(ReadBeastInternalInt(beast, "BrushSweepDamage") == 21 &&
                       ReadBeastInternalInt(beast, "StarTailSlamDamage") == 12 &&
                       ReadBeastInternalInt(beast, "StarTailSlamBlock") == 22 &&
                       ReadBeastInternalInt(beast, "RewriteStrength") == 2 &&
                       ReadBeastInternalInt(beast, "ImpastoTideDamage") == 7 &&
                       ReadBeastInternalInt(beast, "ImpastoTideBlock") == 30 &&
                       ReadBeastInternalInt(beast, "StarryDelugeDamage") == 27,
                    $"A9 StarryNight stats mismatch: Brush={ReadBeastInternalInt(beast, "BrushSweepDamage")}, Tail={ReadBeastInternalInt(beast, "StarTailSlamDamage")}, TailBlk={ReadBeastInternalInt(beast, "StarTailSlamBlock")}, RewriteStr={ReadBeastInternalInt(beast, "RewriteStrength")}, Impasto={ReadBeastInternalInt(beast, "ImpastoTideDamage")}, ImpastoBlk={ReadBeastInternalInt(beast, "ImpastoTideBlock")}, Deluge={ReadBeastInternalInt(beast, "StarryDelugeDamage")}");
                Assert(CollageImaginationForm.ScissorSnipDamage == 11 &&
                       CollageImaginationForm.CutoutRebindDamage == 26 &&
                       CollageImaginationForm.CutoutRebindBlock == 30 &&
                       PicassoImaginationForm.PerspectiveCleaveDamage == 7 &&
                       PicassoImaginationForm.PrismRefractDamage == 25 &&
                       PicassoImaginationForm.PrismRefractBlock == 30 &&
                       InkWashImaginationForm.InkCalligraphyDamage == 24 &&
                       InkWashImaginationForm.WaterfallInkDamage == 28 &&
                       InkWashImaginationForm.WaterfallInkBlock == 30 &&
                       AeroImaginationForm.AquaRippleDamage == 7 &&
                       AeroImaginationForm.AquaRippleRevisitVigor == 5 &&
                       AeroImaginationForm.BubbleCascadeDamage == 25 &&
                       AeroImaginationForm.BubbleCascadeBlock == 32 &&
                       MaximalistImaginationForm.GildedMenagerieDamage == 8 &&
                       MaximalistImaginationForm.HoardVigor == 5 &&
                       MaximalistImaginationForm.KaleidoscopeFinaleDamage == 17 &&
                       MaximalistImaginationForm.KaleidoscopeFinaleBlock == 18 &&
                       MaximalistImaginationForm.HoardDistillStrength == 2 &&
                       AsciiImaginationForm.AsciiPulseDamage == 11 &&
                       AsciiImaginationForm.TerminalOverflowDamage == 26 &&
                       AsciiImaginationForm.TerminalOverflowBlock == 30 &&
                       RealismImaginationForm.ColdTideDamage == 15 &&
                       RealismImaginationForm.ColdTideBlock == 13 &&
                       RealismImaginationForm.AbyssalBreachDamage == 30 &&
                       RealismImaginationForm.AbyssalBreachBlock == 22 &&
                       RealismImaginationForm.RealityCrushDamage == 20,
                    $"A9 multi-form stats/I1/I2 mismatch (AeroRevisitVigor={AeroImaginationForm.AquaRippleRevisitVigor}, HoardVigor={MaximalistImaginationForm.HoardVigor}, HoardDistillStr={MaximalistImaginationForm.HoardDistillStrength})");

                var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
                Assert(scribbles.PaintStage == 0, "Starts at stage 0");

                // Deal >50% damage on Turn 1 -> old half-HP surge buff stays REMOVED (PaintStage=0, Block=0),
                // while NEW Realism climax trigger arms cleanly for next turn / cycle end!
                await CreatureCmd.Damage(Choice, beast.Creature, 350m,
                    ValueProp.Unpowered | ValueProp.Unblockable, state.Players[0].Creature);
                Assert(scribbles.PaintStage == 0 && !scribbles.IsStarryMaelstrom,
                    $"Half-HP damage must not trigger premature paint surge, got stage={scribbles.PaintStage}");
                Assert(beast.Creature.Block == 0, $"Half-HP damage must not grant surge Block, got {beast.Creature.Block}");
                Assert(beast.HasPendingRealismSwitch && !beast.HasTriggeredRealism,
                    "Half-HP damage must arm pending Realism climax trigger!");
                DeactivateSyntheticCombat();

                // Live A9 I1 (StarTailSlam +2 RewriteStrength) & I2 (Aero revisit +5 Vigor) execution verification
                {
                    var (a9State, a9Beast) = ImaginationBeastScenario(count: 1, ascension: 9, seed: "imagination-a9-i1-i2-live");
                    a9Beast.ConfigureFormsForTest(
                        [new StarryNightImaginationForm(), new AeroImaginationForm()],
                        forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
                    await a9Beast.BeforeCombatStart();
                    var a9Target = a9State.Players[0].Creature;
                    int hpBeforeA9Slam = a9Target.CurrentHp;
                    int strBeforeA9Slam = a9Beast.Creature.GetPowerAmount<StrengthPower>();
                    ActionClock = 0;
                    await (Task)typeof(ThingsImaginationBeast).GetMethod("StarTailSlamMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(a9Beast, [a9State.PlayerCreatures.ToArray()])!;
                    Assert(hpBeforeA9Slam - a9Target.CurrentHp == 24 &&
                           a9Beast.Creature.Block == 22 &&
                           a9Beast.Creature.GetPowerAmount<StrengthPower>() == strBeforeA9Slam + 2,
                        $"A9 StarTailSlam expected 24 dmg (12x2), 22 Block & +2 RewriteStrength (I1), got dmg={hpBeforeA9Slam - a9Target.CurrentHp}, blk={a9Beast.Creature.Block}, str=+{a9Beast.Creature.GetPowerAmount<StrengthPower>() - strBeforeA9Slam}");

                    await a9Beast.SwitchToFormAsync(
                        AeroImaginationForm.AeroFormId,
                        triggerRadialWave: false,
                        forceImmediateMove: true,
                        waveDurationSeconds: 0f);
                    Assert(a9Beast.NextMove.Id == AeroImaginationForm.AquaRippleMoveId,
                        $"A9 Aero revisit setup expected AQUA_RIPPLE_MOVE, got {a9Beast.NextMove.Id}");
                    await PowerCmd.Apply<ThingsPurityPower>(Choice, a9Beast.Creature, 1m, a9Beast.Creature, null, silent: true);
                    int hpBeforeA9Ripple = a9Target.CurrentHp;
                    int vigorBeforeA9Ripple = a9Beast.Creature.GetPowerAmount<VigorPower>();
                    ActionClock = 0;
                    await a9Beast.NextMove.PerformMove(a9State.PlayerCreatures.ToArray());
                    Assert(hpBeforeA9Ripple - a9Target.CurrentHp == (7 + 2) * 3 &&
                           a9Beast.Creature.GetPowerAmount<VigorPower>() == vigorBeforeA9Ripple + 5,
                        $"A9 Aero revisit AQUA_RIPPLE expected 27 dmg ((7+2)x3) & +5 Vigor (I2), got dmg={hpBeforeA9Ripple - a9Target.CurrentHp}, vig=+{a9Beast.Creature.GetPowerAmount<VigorPower>() - vigorBeforeA9Ripple}");
                    DeactivateSyntheticCombat();
                }

                // Verify full-HP (>50%) deterministic 8-form Act 3 2-move cadence (9 sequences x 2 = 18 active MoveStates):
                // Fixed StarryNight T1-T2 opening -> Round 1 visits 6 non-Realism worlds randomly -> 7th cycle lands on Realism climax -> Round 2 visits the 7 non-retired forms (excluding one-time Aero)!
                (state, beast) = ImaginationBeastScenario(count: 1, ascension: 9, seed: "imagination-a9-fullhp-seq");
                await beast.BeforeCombatStart();
                scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
                var sm = beast.MoveStateMachine!;
                int activeMoveCount = sm.States.Values.OfType<MoveState>().Count();
                Assert(activeMoveCount == 18, $"Expected 18 active MoveStates across 9 two-move sequences, got {activeMoveCount}");
                string[] starryOpeningMoves =
                [
                    ThingsImaginationBeast.BrushSweepMoveId,
                    ThingsImaginationBeast.StarTailSlamMoveId,
                ];
                string[] collageMoves = [CollageImaginationForm.ScissorSnipMoveId, CollageImaginationForm.CutoutRebindMoveId];
                string[] picassoMoves = [PicassoImaginationForm.PerspectiveCleaveMoveId, PicassoImaginationForm.PrismRefractMoveId];
                string[] inkwashMoves = [InkWashImaginationForm.InkCalligraphyMoveId, InkWashImaginationForm.WaterfallInkMoveId];
                string[] aeroMoves = [AeroImaginationForm.AquaRippleMoveId, AeroImaginationForm.BubbleCascadeMoveId];
                string[] maximalistMoves = [MaximalistImaginationForm.GildedMenagerieMoveId, MaximalistImaginationForm.KaleidoscopeFinaleMoveId];
                string[] asciiMoves = [AsciiImaginationForm.AsciiPulseMoveId, AsciiImaginationForm.TerminalOverflowMoveId];
                string[] realismMoves = [RealismImaginationForm.ColdTideMoveId, RealismImaginationForm.AbyssalBreachMoveId];
                string[] starryCycleMoves = [ThingsImaginationBeast.ImpastoTideMoveId, ThingsImaginationBeast.StarryDelugeMoveId];

                string[] MovesForForm(string formId, bool isOpening) => formId switch
                {
                    StarryNightImaginationForm.StarryNightFormId => isOpening ? starryOpeningMoves : starryCycleMoves,
                    CollageImaginationForm.CollageFormId => collageMoves,
                    PicassoImaginationForm.PicassoFormId => picassoMoves,
                    InkWashImaginationForm.InkWashFormId => inkwashMoves,
                    AeroImaginationForm.AeroFormId => aeroMoves,
                    MaximalistImaginationForm.MaximalistFormId => maximalistMoves,
                    RealismImaginationForm.RealismFormId => realismMoves,
                    _ => asciiMoves,
                };

                string initialOpeningForm = beast.OpeningFormId;
                Assert(initialOpeningForm == StarryNightImaginationForm.StarryNightFormId,
                    $"Canonical combat opening must be fixed to starry_night 2-turn corridor paint-over, got {initialOpeningForm}");
                Assert(beast.ActiveFormId == initialOpeningForm, $"Initial active form must match OpeningFormId {initialOpeningForm}");
                string[] openingMoves = MovesForForm(initialOpeningForm, isOpening: true);
                for (int i = 0; i < openingMoves.Length; i++)
                {
                    Assert(beast.NextMove.Id == openingMoves[i],
                        $"Opening ({initialOpeningForm}) step {i} expected {openingMoves[i]}, got {beast.NextMove.Id}");
                    sm.OnMovePerformed(beast.NextMove);
                    beast.RollMove(state.PlayerCreatures);
                }

                // At full HP (>50%), Round 1 visits the 6 non-Realism independent worlds first (holding Realism back!),
                // then naturally lands on Realism as the 7th climax finale of Round 1!
                string prevCycleForm = initialOpeningForm;
                var seenRound1Others = new HashSet<string>();
                for (int cycle = 0; cycle < 7; cycle++)
                {
                    string formId = beast.ActiveFormId;
                    Assert(formId != initialOpeningForm,
                        $"Round 1 cycle {cycle + 1} must NOT replay opening form '{initialOpeningForm}' before visiting all other 7 forms!");
                    if (cycle < 6)
                    {
                        Assert(formId != RealismImaginationForm.RealismFormId,
                            $"At full HP (>50%), Realism must be held back for climax finale, not drawn early at cycle {cycle + 1}!");
                    }
                    else
                    {
                        Assert(formId == RealismImaginationForm.RealismFormId,
                            $"High-HP slow-fight fallback: cycle 7 must land on Realism as Round 1 climax finale, got {formId}!");
                    }
                    Assert(formId != prevCycleForm,
                        $"Back-to-back repeat detected in Round 1 cycle {cycle + 1}: {formId}");
                    Assert(seenRound1Others.Add(formId),
                        $"8-form GrabBag Round 1 must visit each of the 7 non-opening forms once before refill (duplicate {formId})!");
                    prevCycleForm = formId;

                    string[] cycleExpected = MovesForForm(formId, isOpening: false);
                    for (int m = 0; m < cycleExpected.Length; m++)
                    {
                        Assert(beast.NextMove.Id == cycleExpected[m],
                            $"Form {formId} move[{m}] expected {cycleExpected[m]}, got {beast.NextMove.Id}");
                        sm.OnMovePerformed(beast.NextMove);
                        beast.RollMove(state.PlayerCreatures);
                    }
                }
                Assert(seenRound1Others.Count == 7 &&
                       seenRound1Others.Contains(AeroImaginationForm.AeroFormId) &&
                       beast.HasTriggeredRealism,
                    "Round 1 right after opening T1-T2 must visit all 7 remaining forms (including one-time Aero) ending with Realism climax!");
                var round1AeroForm = beast.RegisteredForms.First(f => f.FormId == AeroImaginationForm.AeroFormId);
                Assert(round1AeroForm.IsRetiredForCombat(beast) && !round1AeroForm.CanEnterForm(beast),
                    "Aero form must be permanently retired for the rest of combat after its single Round 1 visit!");

                // Round 2 (cycles 8..14) refills the 7 non-retired forms (StarryNight uses Cycle moves, Realism joins regular rotation, retired Aero is permanently skipped, zero back-to-back repeats across round boundary!)
                var seenRound2All = new HashSet<string>();
                for (int cycle = 0; cycle < 7; cycle++)
                {
                    string formId = beast.ActiveFormId;
                    Assert(formId != AeroImaginationForm.AeroFormId,
                        $"Round 2 cycle {cycle + 1} must NEVER revisit one-time retired Aero form!");
                    Assert(formId != prevCycleForm,
                        $"Back-to-back repeat detected in Round 2 cycle {cycle + 1}: {formId}");
                    Assert(seenRound2All.Add(formId),
                        $"Round 2 must visit all 7 non-retired forms once without duplicate (got {formId})");
                    prevCycleForm = formId;
                    string[] cycleExpected = MovesForForm(formId, isOpening: false);
                    for (int m = 0; m < cycleExpected.Length; m++)
                    {
                        Assert(beast.NextMove.Id == cycleExpected[m],
                            $"Round 2 Form {formId} move[{m}] expected {cycleExpected[m]}, got {beast.NextMove.Id}");
                        sm.OnMovePerformed(beast.NextMove);
                        beast.RollMove(state.PlayerCreatures);
                    }
                }
                Assert(seenRound2All.Count == 7 &&
                       !seenRound2All.Contains(AeroImaginationForm.AeroFormId) &&
                       seenRound2All.Contains(StarryNightImaginationForm.StarryNightFormId) &&
                       seenRound2All.Contains(RealismImaginationForm.RealismFormId),
                    "Round 2 GrabBag must visit all 7 remaining forms (including starry_night & realism) and permanently skip retired aero!");

                // Round 3 boundary check (cycle 15): verify Round 3 refill also never falls back into retired Aero and never repeats back-to-back!
                string round3FirstForm = beast.ActiveFormId;
                Assert(round3FirstForm != AeroImaginationForm.AeroFormId,
                    $"Round 3 cycle 1 must NEVER fall back into retired Aero form, got {round3FirstForm}!");
                Assert(round3FirstForm != prevCycleForm,
                    $"Back-to-back repeat detected across Round 2 -> Round 3 boundary: {round3FirstForm}");
                string[] round3FirstMoves = MovesForForm(round3FirstForm, isOpening: false);
                for (int m = 0; m < round3FirstMoves.Length; m++)
                {
                    Assert(beast.NextMove.Id == round3FirstMoves[m],
                        $"Round 3 Form {round3FirstForm} move[{m}] expected {round3FirstMoves[m]}, got {beast.NextMove.Id}");
                    sm.OnMovePerformed(beast.NextMove);
                    beast.RollMove(state.PlayerCreatures);
                }
                Assert(beast.ActiveFormId != AeroImaginationForm.AeroFormId &&
                       beast.ActiveFormId != round3FirstForm,
                    $"Round 3 cycle 2 must neither revisit retired Aero nor repeat '{round3FirstForm}', got {beast.ActiveFormId}");

                // Multi-seed verification: EVERY seed opens fixed on StarryNight 2-turn corridor paint-over,
                // while the first post-T2 world at full HP NEVER picks Realism early and covers all 6 non-Realism worlds!
                {
                    var postOpeningForms = new HashSet<string>(StringComparer.Ordinal);
                    for (int sIdx = 0; sIdx < 64; sIdx++)
                    {
                        var (sState, sBeast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: $"imagination-open-div-{sIdx}");
                        Assert(sBeast.OpeningFormId == StarryNightImaginationForm.StarryNightFormId &&
                               sBeast.NextMove.Id == ThingsImaginationBeast.BrushSweepMoveId,
                            $"Seed {sIdx} must open fixed on StarryNight BRUSH_SWEEP_MOVE, got {sBeast.OpeningFormId}/{sBeast.NextMove.Id}");
                        var sSm = sBeast.MoveStateMachine!;
                        for (int step = 0; step < 2; step++)
                        {
                            sSm.OnMovePerformed(sBeast.NextMove);
                            sBeast.RollMove(sState.PlayerCreatures);
                        }
                        Assert(sBeast.ActiveFormId != StarryNightImaginationForm.StarryNightFormId &&
                               sBeast.ActiveFormId != RealismImaginationForm.RealismFormId,
                            $"Seed {sIdx} post-T2 form at full HP must switch out of StarryNight and hold back Realism, got {sBeast.ActiveFormId}!");
                        postOpeningForms.Add(sBeast.ActiveFormId);
                        DeactivateSyntheticCombat();
                        if (sIdx >= 24 && postOpeningForms.Count == 6)
                            break;
                    }
                    Assert(postOpeningForms.Count == 6,
                        $"Post-T2 random draw must cover all 6 non-Realism independent full-bleed worlds across seeds, saw only [{string.Join(", ", postOpeningForms)}]");

                    var (detStateA, detA) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-open-det-42");
                    for (int step = 0; step < 2; step++) { detA.MoveStateMachine!.OnMovePerformed(detA.NextMove); detA.RollMove(detStateA.PlayerCreatures); }
                    string detPostA = detA.ActiveFormId;
                    string detMoveA = detA.NextMove.Id;
                    DeactivateSyntheticCombat();
                    var (detStateB, detB) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-open-det-42");
                    for (int step = 0; step < 2; step++) { detB.MoveStateMachine!.OnMovePerformed(detB.NextMove); detB.RollMove(detStateB.PlayerCreatures); }
                    Assert(detB.ActiveFormId == detPostA && detB.NextMove.Id == detMoveA,
                        "Identical combat seed must roll identical post-T2 form & move (multiplayer determinism)!");
                    DeactivateSyntheticCombat();

                    // Re-activate scenario for following live non-Starry 2-turn opening & doodle checks
                    var (nsState, nsBeast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-ascii-open");
                    nsBeast.ConfigureFormsForTest(
                        ImaginationBeastFormCatalog.CreateDefaultForms(),
                        forcedOpeningFormId: AsciiImaginationForm.AsciiFormId);
                    await nsBeast.BeforeCombatStart();
                    var nsScrib = nsBeast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
                    Assert(nsBeast.OpeningFormId == AsciiImaginationForm.AsciiFormId, "Forced ASCII opening check");
                    Assert(nsScrib.PaintStage == 0 && !nsScrib.IsAsciiFormActive,
                        "ASCII opening must keep PaintStage=0 and IsAsciiFormActive=false before Boss T1 stroke!");
                    Assert(ImaginationCorridorStyleSpec.Ascii.IsFullWorld && !ImaginationCorridorStyleSpec.StarryNight.IsFullWorld,
                        "Only StarryNight uses corridor window mode; other 6 styles must have IsFullWorld=true!");
                    ActionClock = 0;
                    await nsBeast.NextMove.PerformMove(nsState.PlayerCreatures.ToArray());
                    Assert(nsScrib.PaintStage == ThingsFlowingScribblesPower.MaxPaintStage &&
                           nsScrib.IsStarryMaelstrom &&
                           nsScrib.IsAsciiFormActive &&
                           nsBeast.Phase == ImaginationBeastPhase.OpeningPaintOver,
                        $"ASCII opening T1 must advance PaintStage directly to 3 (100%) and activate IsAsciiFormActive while staying in OpeningPaintOver, got stage={nsScrib.PaintStage}, active={nsScrib.IsAsciiFormActive}, phase={nsBeast.Phase}");
                    nsBeast.MoveStateMachine!.OnMovePerformed(nsBeast.NextMove);
                    nsBeast.RollMove(nsState.PlayerCreatures);
                    Assert(nsBeast.NextMove.Id == AsciiImaginationForm.TerminalOverflowMoveId,
                        $"ASCII opening T2 must queue TERMINAL_OVERFLOW_MOVE, got {nsBeast.NextMove.Id}");
                    ActionClock = 0;
                    await nsBeast.NextMove.PerformMove(nsState.PlayerCreatures.ToArray());
                    Assert(nsScrib.PaintStage == 3 && nsBeast.Phase == ImaginationBeastPhase.FormCycle && nsBeast.ActiveFormId != AsciiImaginationForm.AsciiFormId,
                        $"ASCII opening T2 must hit 100% and switch directly out of ascii, got stage={nsScrib.PaintStage}, phase={nsBeast.Phase}, form={nsBeast.ActiveFormId}");
                    DeactivateSyntheticCombat();

                    // Restore `state` & `beast` context cleanly for doodle check below
                    (state, beast) = ImaginationBeastScenario(count: 1, ascension: 9, seed: "imagination-a9-doodle");
                    await beast.BeforeCombatStart();
                    scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
                }

                // Test ThingsDoodleCard pre-rolled fixed effect display, clone preservation, HoverTips, unplayed turn-end spread, and exact execution!
                scribbles.SetOpeningFormStyle(StarryNightImaginationForm.StarryNightFormId, ImaginationCorridorStyleSpec.StarryNight);
                Player p1 = state.Players[0];

                // Canonical prototype stays Unrolled and shows full overview without stale VigorPower tip
                var canonicalDoodle = ModelDb.Card<ThingsDoodleCard>();
                Assert(canonicalDoodle.RolledOutcome == ThingsDoodleCard.DoodleOutcome.Unrolled,
                    $"Canonical ThingsDoodleCard must stay Unrolled, got {canonicalDoodle.RolledOutcome}");
                LocManager.Instance.SetLanguage("zhs");
                string canonicalZhs = canonicalDoodle.GetDescriptionForPile(PileType.None);
                Assert(canonicalZhs.Contains("随机获得") && !canonicalZhs.Contains("{") && !canonicalZhs.Contains("}"),
                    $"Canonical ZHS doodle description must show full overview cleanly, got: {canonicalZhs}");
                LocManager.Instance.SetLanguage("eng");
                string canonicalEng = canonicalDoodle.GetDescriptionForPile(PileType.None);
                Assert(canonicalEng.Contains("Randomly gain") && !canonicalEng.Contains("{") && !canonicalEng.Contains("}"),
                    $"Canonical ENG doodle description must show full overview cleanly, got: {canonicalEng}");
                LocManager.Instance.SetLanguage("zhs");
                Assert(!canonicalDoodle.HoverTips.Any(t => t.Id == ModelDb.Power<VigorPower>().Id.ToString()),
                    "Canonical ThingsDoodleCard must NOT include stale VigorPower HoverTip!");

                await CardPileCmd.AddToCombatAndPreview<ThingsDoodleCard>([p1.Creature], PileType.Hand, 1, null);
                var doodle = p1.PlayerCombatState!.Hand.Cards.OfType<ThingsDoodleCard>().First();
                Assert(doodle.RolledOutcome != ThingsDoodleCard.DoodleOutcome.Unrolled,
                    "Combat ThingsDoodleCard must pre-roll its fixed outcome immediately on creation/entry!");
                var clonedDoodle = (ThingsDoodleCard)state.CloneCard(doodle);
                Assert(clonedDoodle.RolledOutcome == doodle.RolledOutcome,
                    $"Cloned ThingsDoodleCard must preserve RolledOutcome ({doodle.RolledOutcome}), got {clonedDoodle.RolledOutcome}");

                int pendingBefore = scribbles.GetPendingScribbles(p1);
                await (Task)typeof(ThingsDoodleCard).GetMethod("OnTurnEndInHand", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(doodle, [Choice])!;
                Assert(scribbles.GetPendingScribbles(p1) == pendingBefore + 1,
                    "Leaving Sloppy Doodle in Hand at Turn End must queue +1 extra Scribbled card next turn!");

                // Verify all 3 pre-rolled outcomes display their exact fixed card-face text, clean HoverTips, and execute identically!
                var verifiedOutcomes = new HashSet<ThingsDoodleCard.DoodleOutcome>();
                for (int sampleIdx = 0; sampleIdx < 36 && verifiedOutcomes.Count < 3; sampleIdx++)
                {
                    ThingsDoodleCard sampleCard = sampleIdx == 0
                        ? doodle
                        : state.CreateCard<ThingsDoodleCard>(p1);
                    if (sampleIdx > 0)
                        await CardPileCmd.Add(sampleCard, PileType.Hand, CardPilePosition.Bottom, null, skipVisuals: true);

                    var outcome = sampleCard.RolledOutcome;
                    Assert(outcome != ThingsDoodleCard.DoodleOutcome.Unrolled,
                        $"Sample ThingsDoodleCard #{sampleIdx} must be pre-rolled before display!");

                    if (!verifiedOutcomes.Add(outcome))
                    {
                        await CardPileCmd.Add(sampleCard, PileType.Exhaust, CardPilePosition.Bottom, null, skipVisuals: true);
                        continue;
                    }

                    LocManager.Instance.SetLanguage("zhs");
                    string zhsDesc = sampleCard.GetDescriptionForPile(PileType.Hand);
                    LocManager.Instance.SetLanguage("eng");
                    string engDesc = sampleCard.GetDescriptionForPile(PileType.Hand);
                    LocManager.Instance.SetLanguage("zhs");
                    Assert(!zhsDesc.Contains("{") && !zhsDesc.Contains("}") && !zhsDesc.Contains("随机获得"),
                        $"Pre-rolled ZHS doodle ({outcome}) must show fixed text only, got: {zhsDesc}");
                    Assert(!engDesc.Contains("{") && !engDesc.Contains("}") && !engDesc.Contains("Randomly gain"),
                        $"Pre-rolled ENG doodle ({outcome}) must show fixed text only, got: {engDesc}");
                    Assert(!sampleCard.HoverTips.Any(t => t.Id == ModelDb.Power<VigorPower>().Id.ToString()),
                        $"Pre-rolled ThingsDoodleCard ({outcome}) must NOT show VigorPower HoverTip!");

                    // Ensure draw pile has a card so DrawCards outcome is directly observable
                    if (p1.PlayerCombatState.DrawPile.Cards.Count == 0)
                        await CardPileCmd.Add(state.CreateCard<StrikeIronclad>(p1), PileType.Draw, CardPilePosition.Top, null, skipVisuals: true);

                    int pBlock0 = p1.Creature.Block;
                    int pHand0 = p1.PlayerCombatState.Hand.Cards.Count;
                    int bHp0 = beast.Creature.CurrentHp;
                    int bBlk0 = beast.Creature.Block;
                    var playArgs = new CardPlay
                    {
                        Card = sampleCard,
                        Player = p1,
                        Target = null,
                        ResultPile = PileType.Exhaust,
                        Resources = new ResourceInfo { EnergySpent = 1, EnergyValue = 1, StarsSpent = 0, StarValue = 0 },
                        IsAutoPlay = false,
                        PlayIndex = 0,
                        PlayCount = 1,
                    };
                    await (Task)typeof(ThingsDoodleCard).GetMethod("OnPlay", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(sampleCard, [Choice, playArgs])!;

                    switch (outcome)
                    {
                        case ThingsDoodleCard.DoodleOutcome.GainBlock:
                            Assert(zhsDesc.Contains("获得7点[gold]格挡[/gold]。") && engDesc.Contains("Gain 7 [gold]Block[/gold]."),
                                $"GainBlock doodle text mismatch: zhs={zhsDesc} | eng={engDesc}");
                            Assert(p1.Creature.Block == pBlock0 + ThingsDoodleCard.DoodleBlockAmount,
                                $"GainBlock doodle must grant +{ThingsDoodleCard.DoodleBlockAmount} Block, got +{p1.Creature.Block - pBlock0}");
                            break;

                        case ThingsDoodleCard.DoodleOutcome.DrawCards:
                            Assert(zhsDesc.Contains("抽1张牌。") && engDesc.Contains("Draw 1 card."),
                                $"DrawCards doodle text mismatch: zhs={zhsDesc} | eng={engDesc}");
                            Assert(p1.PlayerCombatState.Hand.Cards.Count == pHand0 + ThingsDoodleCard.DoodleDrawAmount,
                                $"DrawCards doodle must draw +{ThingsDoodleCard.DoodleDrawAmount} card, got +{p1.PlayerCombatState.Hand.Cards.Count - pHand0}");
                            break;

                        case ThingsDoodleCard.DoodleOutcome.RandomDamage:
                            Assert(zhsDesc.Contains("对一名随机敌人造成7点伤害。") && engDesc.Contains("Deal 7 damage to a random enemy."),
                                $"RandomDamage doodle text mismatch: zhs={zhsDesc} | eng={engDesc}");
                            int dmgDealt = (bHp0 + bBlk0) - (beast.Creature.CurrentHp + beast.Creature.Block);
                            Assert(dmgDealt == ThingsDoodleCard.DoodleDamageAmount,
                                $"RandomDamage doodle must deal {ThingsDoodleCard.DoodleDamageAmount} damage, got {dmgDealt}");
                            break;
                    }

                    await CardPileCmd.Add(sampleCard, PileType.Exhaust, CardPilePosition.Bottom, null, skipVisuals: true);
                }
                Assert(verifiedOutcomes.Count == 3,
                    $"Expected all 3 ThingsDoodleCard pre-rolled outcomes across samples, verified {verifiedOutcomes.Count}");

                DeactivateSyntheticCombat();
            }

            // 6. Comprehensive ThingsScribbled numeric slash & post-modifier final-value reduction verification!
            {
                var (state, beast) = ImaginationBeastScenario(1, ascension: 0, seed: "imagination-scribble-math", forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
                await beast.AfterAddedToRoom();
                var p1 = state.Players[0];
                var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
                var pcs = p1.PlayerCombatState!;

                // 6a. Priority selection: cards with >1 positive values must be chosen before 1-only cards!
                foreach (var existing in pcs.Hand.Cards.ToArray())
                    await CardPileCmd.Add(existing, PileType.Discard);

                var oneDmgCard = state.CreateCard<StrikeIronclad>(p1);
                oneDmgCard.DynamicVars.Damage.BaseValue = 1m;
                var strikeCard = state.CreateCard<StrikeIronclad>(p1);
                var bashCard = state.CreateCard<Bash>(p1);
                await CardPileCmd.Add(oneDmgCard, PileType.Hand);
                await CardPileCmd.Add(strikeCard, PileType.Hand);
                await CardPileCmd.Add(bashCard, PileType.Hand);

                scribbles.QueuePendingScribbles(p1, 2);
                await scribbles.AfterPlayerTurnStartLate(Choice, p1);
                Assert(strikeCard.Affliction is ThingsScribbled && bashCard.Affliction is ThingsScribbled,
                    "Priority scribble selection must pick >1 numeric cards before 1-only cards!");
                Assert(oneDmgCard.Affliction == null,
                    "1-only card should not be picked ahead of >1 numeric cards when pendingCount == 2!");

                // 6b. Post-Strength + Vulnerable final-value damage reduction & exact preview/execution parity!
                await PowerCmd.Apply<StrengthPower>(Choice, p1.Creature, 4m, p1.Creature, null, silent: true);
                await PowerCmd.Apply<VulnerablePower>(Choice, beast.Creature, 2m, p1.Creature, null, silent: true);
                strikeCard.DynamicVars.ClearPreview();
                strikeCard.UpdateDynamicVarPreview(CardPreviewMode.Normal, beast.Creature, strikeCard.DynamicVars);

                var strikeScribble = (ThingsScribbled)strikeCard.Affliction!;
                Assert(strikeScribble.TryGetDisplayPair("Damage", out int sOrig, out int sPost),
                    "Scribbled Strike must expose a (orig, post) display pair for Damage!");
                Assert(sOrig == 15, $"Strike (+4 Str, Vuln) pre-scribble damage should be 15, got {sOrig}");
                Assert(sPost is >= 9 and <= 11 && sPost < sOrig,
                    $"Scribbled Strike post-modifier damage must be ~60%-70% of 15 ([9..11]), got {sPost}");
                string strikeDesc = strikeCard.GetDescriptionForPile(PileType.Hand, beast.Creature);
                Assert(strikeDesc.Contains($"[things_sc_old slot=0]{sOrig}[/things_sc_old]") &&
                       strikeDesc.Contains($"[things_sc_new slot=0]{sPost}[/things_sc_new]"),
                    $"Scribbled Strike description missing slash BBCode: {strikeDesc}");

                int hpBeforeStrike = beast.Creature.CurrentHp;
                var strikePlay = new CardPlay
                {
                    Card = strikeCard,
                    Player = p1,
                    Target = beast.Creature,
                    ResultPile = PileType.Discard,
                    Resources = new ResourceInfo { EnergySpent = 1, EnergyValue = 1, StarsSpent = 0, StarValue = 0 },
                    IsAutoPlay = false,
                    PlayIndex = 0,
                    PlayCount = 1,
                };
                await DamageCmd.Attack(strikeCard.DynamicVars.Damage.BaseValue)
                    .FromCard(strikeCard, strikePlay)
                    .Targeting(beast.Creature)
                    .Execute(Choice);
                int dealt = hpBeforeStrike - beast.Creature.CurrentHp;
                Assert(dealt == sPost,
                    $"Actual scribbled Strike damage ({dealt}) must exactly match displayed post-modifier value ({sPost})!");

                // 6c. PowerVar reduction (Bash Vulnerable 2 -> 1) + actual PowerCmd execution!
                var bashScribble = (ThingsScribbled)bashCard.Affliction!;
                bashCard.DynamicVars.ClearPreview();
                bashCard.UpdateDynamicVarPreview(CardPreviewMode.Normal, beast.Creature, bashCard.DynamicVars);
                Assert(bashScribble.TryGetDisplayPair("VulnerablePower", out int vOrig, out int vPost) &&
                       vOrig == 2 && vPost == 1,
                    $"Scribbled Bash Vulnerable must be 2 -> 1, got {vOrig} -> {vPost}");
                int vulnBefore = beast.Creature.GetPowerAmount<VulnerablePower>();
                await PowerCmd.Apply<VulnerablePower>(Choice, beast.Creature, bashCard.DynamicVars.Vulnerable.BaseValue, p1.Creature, bashCard, silent: true);
                Assert(beast.Creature.GetPowerAmount<VulnerablePower>() == vulnBefore + 1,
                    $"Scribbled Bash must apply exactly 1 Vulnerable (reduced from 2), got +{beast.Creature.GetPowerAmount<VulnerablePower>() - vulnBefore}");

                // 6d. Post-Dexterity final-value Block reduction (Defend 5 + 3 Dex = 8 -> 5..6)!
                await PowerCmd.Apply<DexterityPower>(Choice, p1.Creature, 3m, p1.Creature, null, silent: true);
                var defendCard = state.CreateCard<DefendIronclad>(p1);
                await CardPileCmd.Add(defendCard, PileType.Hand);
                await CardCmd.AfflictAndPreview<ThingsScribbled>([defendCard], 1, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle.None);
                var defendScribble = (ThingsScribbled)defendCard.Affliction!;
                defendScribble.InitializeScribbledNumbers(defendCard, p1.RunState.Rng.CombatCardSelection);
                defendCard.DynamicVars.ClearPreview();
                defendCard.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, defendCard.DynamicVars);
                Assert(defendScribble.TryGetDisplayPair("Block", out int bOrig, out int bPost) &&
                       bOrig == 8 && bPost is >= 5 and <= 6,
                    $"Scribbled Defend (+3 Dex) must be 8 -> 5..6, got {bOrig} -> {bPost}");
                int pBlkBefore = p1.Creature.Block;
                var defendPlay = new CardPlay
                {
                    Card = defendCard,
                    Player = p1,
                    Target = null,
                    ResultPile = PileType.Discard,
                    Resources = new ResourceInfo { EnergySpent = 1, EnergyValue = 1, StarsSpent = 0, StarValue = 0 },
                    IsAutoPlay = false,
                    PlayIndex = 0,
                    PlayCount = 1,
                };
                await CreatureCmd.GainBlock(p1.Creature, defendCard.DynamicVars.Block, defendPlay, fast: true);
                Assert(p1.Creature.Block == pBlkBefore + bPost,
                    $"Actual scribbled Defend Block (+{p1.Creature.Block - pBlkBefore}) must match displayed {bPost}!");

                // 6e. DirectVar (BattleTrance Cards=3 -> 2) reduction + clean restore on ClearAffliction,
                //     1-value untouched (PommelStrike Cards=1), and HpLossVar exclusion (Hemokinesis HpLoss=2)!
                var pommel = state.CreateCard<PommelStrike>(p1);
                var trance = state.CreateCard<BattleTrance>(p1);
                var hemo = state.CreateCard<Hemokinesis>(p1);
                await CardPileCmd.Add(pommel, PileType.Hand);
                await CardPileCmd.Add(trance, PileType.Hand);
                await CardPileCmd.Add(hemo, PileType.Hand);
                await CardCmd.AfflictAndPreview<ThingsScribbled>([pommel, trance, hemo], 1, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle.None);

                var pommelScribble = (ThingsScribbled)pommel.Affliction!;
                var tranceScribble = (ThingsScribbled)trance.Affliction!;
                var hemoScribble = (ThingsScribbled)hemo.Affliction!;
                pommelScribble.InitializeScribbledNumbers(pommel, p1.RunState.Rng.CombatCardSelection);
                tranceScribble.InitializeScribbledNumbers(trance, p1.RunState.Rng.CombatCardSelection);
                hemoScribble.InitializeScribbledNumbers(hemo, p1.RunState.Rng.CombatCardSelection);

                Assert(pommel.DynamicVars.Cards.IntValue == 1 && !pommelScribble.TryGetDisplayPair("Cards", out _, out _),
                    "PommelStrike Cards=1 must remain 1 and must NOT be slashed!");
                Assert(pommelScribble.TryGetDisplayPair("Damage", out int pOrig, out int pPost) && pOrig == 13 && pPost < pOrig,
                    $"PommelStrike (+4 Str) Damage must be slashed from 13, got {pOrig} -> {pPost}");

                bool hasTrancePair = tranceScribble.TryGetDisplayPair("Cards", out int tOrig, out int tPost);
                Assert(trance.DynamicVars.Cards.IntValue == 2 && hasTrancePair && tOrig == 3 && tPost == 2,
                    $"BattleTrance Cards=3 must be scribbled to 2, got Base={trance.DynamicVars.Cards.IntValue}, pair={tOrig}->{tPost}");
                CardCmd.ClearAffliction(trance);
                Assert(trance.DynamicVars.Cards.IntValue == 3,
                    $"Clearing ThingsScribbled must restore BattleTrance Cards back to 3, got {trance.DynamicVars.Cards.IntValue}");

                Assert(hemo.DynamicVars.HpLoss.IntValue == 2 && !hemoScribble.TryGetDisplayPair("HpLoss", out _, out _),
                    "Hemokinesis HpLossVar (negative self-cost) must NOT be reduced or slashed!");
                Assert(hemoScribble.TryGetDisplayPair("Damage", out int hOrig, out int hPost) && hOrig == 19 && hPost is >= 11 and <= 13,
                    $"Hemokinesis (+4 Str) Damage must be slashed from 19 -> 11..13, got {hOrig} -> {hPost}");

                // 6f. Exhaustive formula boundary check for ComputeScribbledValue across N = 1..50 and ratios 0.60..0.70!
                for (int n = 1; n <= 50; n++)
                {
                    for (int step = 0; step <= 10; step++)
                    {
                        decimal ratio = 0.60m + step * 0.01m;
                        int val = ThingsScribbled.ComputeScribbledValue(n, ratio);
                        if (n == 1)
                            Assert(val == 1, $"N=1 must stay 1, got {val}");
                        else
                            Assert(val >= 1 && val <= n - 1, $"N={n} ratio={ratio} out of [1..{n - 1}]: {val}");
                    }
                }

                DeactivateSyntheticCombat();
            }

            // 7. Multi-Form State Machine Architecture, Deterministic Non-Repeating GrabBag & Beast-Centered Radial Wave Scene Swap!
            {
                // 7a. Default canonical prototype stays immutable (8 live forms: starry_night + collage + picasso + inkwash + aero + maximalist + ascii + realism) and routers stay out of StateLog/Bestiary
                var canonicalBeast = ModelDb.Monster<ThingsImaginationBeast>();
                Assert(canonicalBeast.RegisteredForms.Count == 8 &&
                       canonicalBeast.RegisteredForms[0].FormId == StarryNightImaginationForm.StarryNightFormId &&
                       canonicalBeast.RegisteredForms[1].FormId == CollageImaginationForm.CollageFormId &&
                       canonicalBeast.RegisteredForms[2].FormId == PicassoImaginationForm.PicassoFormId &&
                       canonicalBeast.RegisteredForms[3].FormId == InkWashImaginationForm.InkWashFormId &&
                       canonicalBeast.RegisteredForms[4].FormId == AeroImaginationForm.AeroFormId &&
                       canonicalBeast.RegisteredForms[5].FormId == MaximalistImaginationForm.MaximalistFormId &&
                       canonicalBeast.RegisteredForms[6].FormId == AsciiImaginationForm.AsciiFormId &&
                       canonicalBeast.RegisteredForms[7].FormId == RealismImaginationForm.RealismFormId,
                    $"Canonical ThingsImaginationBeast must default to 8 forms (starry_night..realism), got {canonicalBeast.RegisteredForms.Count}");

                ImaginationCorridorStyleSpec inkStyle = ImaginationCorridorStyleSpec.StarryNight with
                {
                    StyleId = "test_ink_wash",
                    CorridorTint = new Color(0.92f, 0.90f, 0.84f, 1.0f),
                    SkyTint = new Color(0.88f, 0.90f, 0.92f, 1.0f),
                    WaveCrestColor = new Color(0.92f, 0.24f, 0.18f, 1.0f),
                    WaveGlowColor = new Color(0.18f, 0.20f, 0.24f, 1.0f),
                    MonsterStyleTint = new Color(0.88f, 0.88f, 0.86f, 1.0f),
                    FlowSpeedScale = 0.72f,
                };
                ImaginationCorridorStyleSpec crayonStyle = ImaginationCorridorStyleSpec.StarryNight with
                {
                    StyleId = "test_crayon_sketch",
                    CorridorTint = new Color(1.06f, 0.92f, 0.82f, 1.0f),
                    SkyTint = new Color(1.05f, 0.88f, 0.74f, 1.0f),
                    WaveCrestColor = new Color(1.00f, 0.62f, 0.24f, 1.0f),
                    WaveGlowColor = new Color(0.32f, 0.82f, 0.96f, 1.0f),
                    MonsterStyleTint = new Color(1.04f, 0.96f, 0.88f, 1.0f),
                    FlowSpeedScale = 1.35f,
                };

                List<string> RunHeadlessMultiFormTrace(string seed, out List<string> formTrace)
                {
                    var (mState, mBeast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: seed);
                    var forms = new IImaginationBeastForm[]
                    {
                        new StarryNightImaginationForm(),
                        new SyntheticProbeForm("test_ink_wash", ["INK_SLASH_MOVE", "INK_BLOOM_MOVE"], inkStyle),
                        new SyntheticProbeForm("test_crayon_sketch", ["CRAYON_SCRATCH_MOVE", "CRAYON_DOODLE_MOVE", "CRAYON_ERASE_MOVE"], crayonStyle),
                    };
                    mBeast.ConfigureFormsForTest(forms, forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);

                    Assert(mBeast.OpeningFormId == StarryNightImaginationForm.StarryNightFormId,
                        "Forced opening form must be StarryNight");
                    Assert(mBeast.ActiveFormId == StarryNightImaginationForm.StarryNightFormId,
                        "Initial active form must be StarryNight");
                    Assert(mBeast.Phase == ImaginationBeastPhase.OpeningPaintOver,
                        "Must begin in OpeningPaintOver phase");

                    var sm = mBeast.MoveStateMachine!;
                    Assert(!sm.States.ContainsKey(ThingsImaginationBeast.OpeningSelectRouterId) &&
                           sm.States.ContainsKey(ThingsImaginationBeast.OpeningCompleteRouterId) &&
                           sm.States.ContainsKey(ThingsImaginationBeast.FormSwitchRouterId),
                        "Fixed-opening multi-form state machine must omit OpeningSelectRouterId and register OpeningComplete + FormSwitch routers");
                    Assert(!sm.States[ThingsImaginationBeast.OpeningCompleteRouterId].ShouldAppearInLogs &&
                           !sm.States[ThingsImaginationBeast.FormSwitchRouterId].ShouldAppearInLogs,
                        "Router states must stay hidden from StateLog");

                    var moveSeq = new List<string>();
                    formTrace = [mBeast.ActiveFormId];
                    string lastForm = mBeast.ActiveFormId;

                    // Step 32 turns: T1-T2 StarryNight opening (switches out at end of T2!) + Round 1 (other 2 forms) + Rounds 2+ (all 3 forms)!
                    for (int step = 0; step < 32; step++)
                    {
                        moveSeq.Add(mBeast.NextMove.Id);
                        sm.OnMovePerformed(mBeast.NextMove);
                        mBeast.RollMove(mState.PlayerCreatures);
                        if (mBeast.ActiveFormId != lastForm)
                        {
                            Assert(mBeast.ActiveFormId != lastForm, "GrabBag must never repeat the same form back-to-back!");
                            formTrace.Add(mBeast.ActiveFormId);
                            lastForm = mBeast.ActiveFormId;
                        }
                    }

                    // Validate Opening T1-T2 -> switches directly into another registered form on step 2!
                    string[] expectedPrefix =
                    [
                        ThingsImaginationBeast.BrushSweepMoveId,
                        ThingsImaginationBeast.StarTailSlamMoveId,
                    ];
                    for (int i = 0; i < expectedPrefix.Length; i++)
                    {
                        Assert(moveSeq[i] == expectedPrefix[i],
                            $"Multi-form prefix[{i}] expected {expectedPrefix[i]}, got {moveSeq[i]}");
                    }

                    // Validate opening (and retired moves) never replay after T1-T2!
                    for (int i = 2; i < moveSeq.Count; i++)
                    {
                        Assert(moveSeq[i] != ThingsImaginationBeast.BrushSweepMoveId &&
                               moveSeq[i] != ThingsImaginationBeast.RewriteSurgeMoveId &&
                               moveSeq[i] != ThingsImaginationBeast.StarTailSlamMoveId &&
                               moveSeq[i] != ThingsImaginationBeast.ManicDraftMoveId,
                            $"Opening/retired move {moveSeq[i]} must never replay after entering FormCycle (step {i})!");
                    }

                    // Validate fair GrabBag rounds:
                    // index 0 is opening starry_night; indices [1..2] cover both remaining test forms;
                    // every subsequent 3-form round [3 + r*3 .. 5 + r*3] visits all 3 forms once with zero back-to-back repeats!
                    Assert(formTrace.Count >= 9, $"Expected at least 9 visited forms across 32 turns, got {formTrace.Count}");
                    Assert(formTrace[0] == StarryNightImaginationForm.StarryNightFormId,
                        $"Initial form must be starry_night, got {formTrace[0]}");
                    Assert(new HashSet<string>(formTrace.Skip(1).Take(2)).Count == 2 &&
                           !formTrace.Skip(1).Take(2).Contains(StarryNightImaginationForm.StarryNightFormId),
                        $"Round 1 right after opening must visit both remaining test forms, got [{string.Join(", ", formTrace.Skip(1).Take(2))}]");
                    for (int i = 1; i < formTrace.Count; i++)
                    {
                        Assert(formTrace[i] != formTrace[i - 1],
                            $"Back-to-back form repeat at switch {i}: {formTrace[i]}");
                    }
                    for (int round = 0; round < 2; round++)
                    {
                        var roundForms = new HashSet<string>(formTrace.Skip(3 + round * 3).Take(3));
                        Assert(roundForms.Count == 3,
                            $"Shuffle round {round + 2} must visit all 3 distinct forms once, got [{string.Join(", ", formTrace.Skip(3 + round * 3).Take(3))}]");
                    }

                    DeactivateSyntheticCombat();
                    return moveSeq;
                }

                List<string> traceA1 = RunHeadlessMultiFormTrace("imagination-multiform-seed-a", out List<string> formsA1);
                List<string> traceA2 = RunHeadlessMultiFormTrace("imagination-multiform-seed-a", out List<string> formsA2);
                Assert(traceA1.SequenceEqual(traceA2) && formsA1.SequenceEqual(formsA2),
                    "Identical seed must produce 100% deterministic identical multi-form & move sequences!");

                // 7b. Live async move execution + Exit/Enter hook order + Beast-centered radial wave scene replacement!
                {
                    var (wState, wBeast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-wave-live");
                    var hookLog = new List<string>();
                    var waveForms = new IImaginationBeastForm[]
                    {
                        new LoggingStarryNightWrapper(hookLog),
                        new SyntheticProbeForm("test_ink_wash", ["INK_SLASH_MOVE", "INK_BLOOM_MOVE"], inkStyle, hookLog),
                        new SyntheticProbeForm("test_crayon_sketch", ["CRAYON_SCRATCH_MOVE", "CRAYON_DOODLE_MOVE"], crayonStyle, hookLog),
                    };

                    var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, wBeast.Creature);
                    var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
                    node.Position = new Vector2(1290f, 770f);
                    ActionRoom = null;
                    nodes.Add(node);
                    room.AddChild(node);
                    for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    ActionRoom = room;

                    var sprite = visuals.GetNode<Node2D>("Visuals");
                    sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                    ActionSprites = [sprite];
                    var animator = wBeast.GenerateAnimator(new MegaSprite(sprite));
                    typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(node, animator);

                    bg.RefreshBindingsAndApply();
                    wBeast.ConfigureFormsForTest(waveForms, forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
                    await wBeast.BeforeCombatStart();

                    var wScribbles = wBeast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
                    var wSm = wBeast.MoveStateMachine!;
                    var targets = wState.PlayerCreatures.ToArray();

                    // Execute T1-T2 opening -> reaches 100% Starry Night on T1 and immediately triggers 1st radial wave switch out of starry_night on T2!
                    ActionClock = 0;
                    await wBeast.NextMove.PerformMove(targets);
                    wSm.OnMovePerformed(wBeast.NextMove);
                    wBeast.RollMove(targets);
                    Assert(!bg.StyleWaveActive &&
                           wBeast.ActiveFormId == StarryNightImaginationForm.StarryNightFormId &&
                           wBeast.NextMove.Id == ThingsImaginationBeast.StarTailSlamMoveId,
                        $"T1 opening must stay inside starry_night without radial style wave and queue STAR_TAIL_SLAM_MOVE, got wave={bg.StyleWaveActive}, form={wBeast.ActiveFormId}, next={wBeast.NextMove.Id}");

                    ActionClock = 0;
                    await wBeast.NextMove.PerformMove(targets);
                    wSm.OnMovePerformed(wBeast.NextMove);
                    wBeast.RollMove(targets);

                    Assert(wScribbles.PaintStage == ThingsFlowingScribblesPower.MaxPaintStage,
                        "Opening T1-T2 must reach 100% Starry Night before first form transition");
                    Assert(wBeast.Phase == ImaginationBeastPhase.FormCycle,
                        $"After T2 StarTailSlam expected FormCycle phase, got {wBeast.Phase}");

                    string switchedForm = wBeast.ActiveFormId;
                    Assert(switchedForm is "test_ink_wash" or "test_crayon_sketch",
                        $"Expected immediate switch out of starry_night right after T2 StarTailSlam, got {switchedForm}");
                    Assert(wBeast.FormSwitchCount == 1,
                        $"Expected exactly 1 form switch (no double-draw on RollMove!), got {wBeast.FormSwitchCount}");
                    Assert(wScribbles.ActiveFormId == switchedForm && wScribbles.FormSwitchCount == 1,
                        $"FlowingScribblesPower must stay synced to {switchedForm}, got {wScribbles.ActiveFormId} (count={wScribbles.FormSwitchCount})");
                    Assert(hookLog.Count >= 2 &&
                           hookLog[0] == "exit:starry_night" &&
                           hookLog[1] == $"enter:{switchedForm}",
                        $"Expected exact lifecycle hook order [exit:starry_night, enter:{switchedForm}], got [{string.Join(", ", hookLog)}]");

                    string expectedNextMove = switchedForm == "test_ink_wash" ? "INK_SLASH_MOVE" : "CRAYON_SCRATCH_MOVE";
                    Assert(wBeast.NextMove.Id == expectedNextMove,
                        $"RollMove after T2 StarTailSlam must immediately preview {expectedNextMove}, got {wBeast.NextMove.Id}");

                    // Verify one-shot radial wave is active on BOTH corridor and sky shaders, radiating from Beast's center!
                    ShaderMaterial skyMat = GetCorridorSkyMaterial(bg, "MultiFormWave");
                    ShaderMaterial corridorMat = GetCorridorInteriorMaterial(bg, "MultiFormWave");
                    Assert(bg.StyleWaveActive &&
                           bg.ActiveImaginationStyleId == switchedForm &&
                           bg.PreviousImaginationStyleId == StarryNightImaginationForm.StarryNightFormId,
                        $"Expected active radial wave starry_night -> {switchedForm}, got active={bg.StyleWaveActive}, {bg.PreviousImaginationStyleId} -> {bg.ActiveImaginationStyleId}");
                    Assert(MathF.Abs(corridorMat.GetShaderParameter("style_wave_active").AsSingle() - 1.0f) < 0.01f &&
                           MathF.Abs(skyMat.GetShaderParameter("style_wave_active").AsSingle() - 1.0f) < 0.01f,
                        "Both corridor and sky shaders must enable style_wave_active during form switch!");
                    Assert(bg.StyleWaveOrigin.X > 0.05f && bg.StyleWaveOrigin.X < 0.95f &&
                           bg.StyleWaveOrigin.Y > 0.08f && bg.StyleWaveOrigin.Y < 0.92f,
                        $"Invalid radial wave origin UV: {bg.StyleWaveOrigin}");

                    // Advance mid-wave -> progress interpolates smoothly (0.30..0.98)
                    bg._Process(0.60);
                    Assert(bg.StyleWaveActive && bg.StyleWaveProgress > 0.30f && bg.StyleWaveProgress < 0.98f,
                        $"Expected smooth mid-wave progress, got active={bg.StyleWaveActive}, prog={bg.StyleWaveProgress:F3}");

                    // Advance past wave duration -> settles cleanly with style_wave_active == 0 (zero steady-state overhead!)
                    bg._Process(1.20);
                    Assert(!bg.StyleWaveActive && MathF.Abs(bg.StyleWaveProgress - 1.0f) < 0.01f &&
                           bg.PreviousImaginationStyleId == switchedForm,
                        $"Radial wave must settle cleanly at 1.0, got active={bg.StyleWaveActive}, prog={bg.StyleWaveProgress:F3}");
                    Assert(corridorMat.GetShaderParameter("style_wave_active").AsSingle() < 0.01f &&
                           skyMat.GetShaderParameter("style_wave_active").AsSingle() < 0.01f,
                        "Both corridor and sky shaders must disable style_wave_active once the radial wave completes!");

                    // Verify explicit SwitchToFormAsync channel back to StarryNight (must jump to IMPASTO_TIDE, never replay opening!)
                    bool forcedOk = await wBeast.SwitchToFormAsync(
                        StarryNightImaginationForm.StarryNightFormId,
                        triggerRadialWave: true,
                        forceImmediateMove: true,
                        waveDurationSeconds: 1.0f);
                    Assert(forcedOk &&
                           wBeast.ActiveFormId == StarryNightImaginationForm.StarryNightFormId &&
                           wBeast.NextMove.Id == ThingsImaginationBeast.ImpastoTideMoveId &&
                           bg.StyleWaveActive &&
                           bg.PreviousImaginationStyleId == switchedForm &&
                           bg.ActiveImaginationStyleId == StarryNightImaginationForm.StarryNightFormId,
                        $"Explicit SwitchToFormAsync must fire radial wave and jump directly to StarryNight's IMPASTO_TIDE cycle move, got {wBeast.NextMove.Id}!");

                    // Complete StarryNight's swapped 2-move cycle (ImpastoTide -> StarryDeluge) -> cleanly switches back out!
                    bg._Process(1.20);
                    int switchesBeforeCycle = wBeast.FormSwitchCount;
                    string[] starryCycleSeq =
                    [
                        ThingsImaginationBeast.ImpastoTideMoveId,
                        ThingsImaginationBeast.StarryDelugeMoveId,
                    ];
                    foreach (string expectedMoveId in starryCycleSeq)
                    {
                        Assert(wBeast.NextMove.Id == expectedMoveId,
                            $"StarryNight Round 2+ cycle expected {expectedMoveId}, got {wBeast.NextMove.Id}");
                        ActionClock = 0;
                        await wBeast.NextMove.PerformMove(targets);
                        wSm.OnMovePerformed(wBeast.NextMove);
                        wBeast.RollMove(targets);
                    }
                    Assert(wBeast.FormSwitchCount == switchesBeforeCycle + 1 &&
                           wBeast.ActiveFormId != StarryNightImaginationForm.StarryNightFormId &&
                           bg.StyleWaveActive,
                        $"Completing StarryNight's [ImpastoTide -> StarryDeluge] cycle must switch out cleanly, got form={wBeast.ActiveFormId}");

                    // Cleanup live node
                    ActionRoom = null;
                    nodes.Clear();
                    node.QueueFree();
                    ActionSprites = [];
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    ActionRoom = room;
                    DeactivateSyntheticCombat();
                }

                // Confirm canonical prototype remained 100% untouched after test channel usage
                Assert(canonicalBeast.RegisteredForms.Count == 8,
                    "ConfigureFormsForTest must never mutate canonical ModelDb prototype!");

                results.Add(new { multiForm = "PASS", formsA1 });
            }

            // 8. Collage Form (【拼贴形态】) End-to-End Gameplay, Spine Skin, Animated Theatre Stage, & ThingsCollaged Card Overwrite Suite!
            {
                var (cState, cBeast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-collage-e2e", forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
                var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, cBeast.Creature);
                var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
                node.Position = new Vector2(1290f, 770f);
                ActionRoom = null;
                nodes.Add(node);
                room.AddChild(node);
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;

                var sprite = visuals.GetNode<Node2D>("Visuals");
                sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                ActionSprites = [sprite];
                var animator = cBeast.GenerateAnimator(new MegaSprite(sprite));
                typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(node, animator);

                bg.RefreshBindingsAndApply();
                await cBeast.BeforeCombatStart();
                var cScribbles = cBeast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
                var p1 = cState.Players[0];
                var pcs = p1.PlayerCombatState!;

                // Switch live Boss directly into Collage Form with radial wave -> verify skin, motion_mode, and live theatre stage!
                bool switched = await cBeast.SwitchToFormAsync(
                    CollageImaginationForm.CollageFormId,
                    triggerRadialWave: true,
                    forceImmediateMove: true,
                    waveDurationSeconds: 1.0f);
                Assert(switched && cBeast.ActiveFormId == CollageImaginationForm.CollageFormId,
                    $"SwitchToFormAsync(collage) failed! Active={cBeast.ActiveFormId}");
                Assert(cBeast.NextMove.Id == CollageImaginationForm.ScissorSnipMoveId,
                    $"Collage form first move must be SCISSOR_SNIP_MOVE, got {cBeast.NextMove.Id}");
                Assert(bg.CollageTheatreStage.IsMounted && bg.CollageTheatreStage.ActivePropCount >= 18,
                    $"CollageTheatreStage must mount >= 18 animated cutout props, got mounted={bg.CollageTheatreStage.IsMounted}, count={bg.CollageTheatreStage.ActivePropCount}");
                Assert(node.GetNodeOrNull<NCollageBeastTheatreProps>(NCollageBeastTheatreProps.NodeName) is { IsCollageAuraActive: true },
                    "Collage form must mount active NCollageBeastTheatreProps on Boss NCreature!");

                var whaleMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;
                Assert(whaleMat != null && whaleMat.GetShaderParameter("style_motion_mode").AsSingle() > 0.5f,
                    "Collage form must set style_motion_mode == 1.0 on whale shader!");
                var bodyMorph = node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName);
                Assert(bodyMorph != null && bodyMorph.IsMorphActive,
                    "Radial form switch to Collage must start inside-out NImaginationBeastFormMorph on Boss!");
                Assert(whaleMat!.GetShaderParameter("morph_active").AsSingle() > 0.5f &&
                       whaleMat.GetShaderParameter("prev_skin_has_tex").AsSingle() > 0.5f &&
                       whaleMat.GetShaderParameter("prev_motion_mode").AsSingle() < 0.5f,
                    "Entering Collage morph must bind StarryNight previous skin texture and activate inside-out morph!");
                bodyMorph!.SetProcess(false);
                bodyMorph.StepDeterministic(bodyMorph.DurationSeconds * 0.45f);
                Assert(bodyMorph.IsMorphActive && bodyMorph.MorphProgress > 0.25f && bodyMorph.MorphProgress < 0.75f,
                    $"Mid-morph expected active progress in (0.25..0.75), got active={bodyMorph.IsMorphActive}, p={bodyMorph.MorphProgress:F3}");
                bodyMorph.StepDeterministic(bodyMorph.DurationSeconds);
                Assert(!bodyMorph.IsMorphActive && whaleMat.GetShaderParameter("morph_active").AsSingle() < 0.01f,
                    "Completed inside-out body morph must cleanly turn off morph_active!");
                var corridorMat = GetCorridorInteriorMaterial(bg, "CollageForm");
                Assert(corridorMat.GetShaderParameter("style_motion_mode").AsSingle() > 0.5f &&
                       corridorMat.GetShaderParameter("style_full_world").AsSingle() > 0.5f,
                    "Collage form must set style_motion_mode == 1.0 on corridor shader!");

                // Verify native Spine 4.2 'collage' skin is active on skeleton!
                var rawSkel = sprite.Call("get_skeleton").AsGodotObject();
                var rawSkin = rawSkel?.Call("get_skin").AsGodotObject();
                string activeSkinName = rawSkin?.Call("get_name").AsString() ?? string.Empty;
                Assert(activeSkinName == "collage",
                    $"Expected active Spine skin 'collage', got '{activeSkinName}'");

                // Execute Collage Form 2-move cycle: SCISSOR_SNIP -> CUTOUT_REBIND!
                var cSm = cBeast.MoveStateMachine!;
                var cTargets = cState.PlayerCreatures.ToArray();

                // Move 1: SCISSOR_SNIP (2 hits + 1 Doodle in Discard + HeavyScribbleCount pending Collages -> CUTOUT_REBIND)
                ImaginationHits.Clear(); ImaginationHitTimes.Clear(); ImaginationHitClips.Clear(); ImaginationAttackCommands = 0;
                int hpBeforeC1 = p1.Creature.CurrentHp;
                int doodlesBeforeC1 = pcs.DiscardPile.Cards.Count(c => c is ThingsDoodleCard);
                ActionClock = 0;
                await cBeast.NextMove.PerformMove(cTargets);
                cSm.OnMovePerformed(cBeast.NextMove);
                cBeast.RollMove(cTargets);
                int snipHits = ThingsImaginationBeast.TailSlamContacts.Length;
                Assert(ImaginationHitTimes.Count == snipHits, $"SCISSOR_SNIP expected {snipHits} hits, got {ImaginationHitTimes.Count}");
                Assert(hpBeforeC1 - p1.Creature.CurrentHp == CollageImaginationForm.ScissorSnipDamage * snipHits,
                    $"SCISSOR_SNIP expected {CollageImaginationForm.ScissorSnipDamage * snipHits} dmg, took {hpBeforeC1 - p1.Creature.CurrentHp}");
                Assert(pcs.DiscardPile.Cards.Count(c => c is ThingsDoodleCard) == doodlesBeforeC1 + 1,
                    "SCISSOR_SNIP must add 1 ThingsDoodleCard to Discard!");
                Assert(cScribbles.GetPendingCollages(p1) == 2, $"SCISSOR_SNIP expected 2 pending Collages at A0, got {cScribbles.GetPendingCollages(p1)}");
                Assert(cBeast.NextMove.Id == CollageImaginationForm.CutoutRebindMoveId,
                    $"Expected CUTOUT_REBIND_MOVE after SCISSOR_SNIP, got {cBeast.NextMove.Id}");

                // Top up pending Collages 2 -> 4 so the 4-card hand uniqueness check, unplayedStrike harvest check,
                // and 8b's exact 20-card (5 x 4) remainder drain of the 24-scrap Shuffle Bag remain unchanged.
                cScribbles.QueuePendingCollages(p1, 2);

                // Player turn: apply ThingsCollaged, test cost [0..2], TargetType override, live Dex/Str preview & execution parity,
                // Power card Discard redirect, and unplayed Turn-End harvest!
                foreach (var ex in pcs.Hand.Cards.ToArray())
                    await CardPileCmd.Add(ex, PileType.Discard);

                var strikeForBlock = cState.CreateCard<StrikeIronclad>(p1);
                var defendForDmg = cState.CreateCard<DefendIronclad>(p1);
                var inflamePower = cState.CreateCard<Inflame>(p1);
                var unplayedStrike = cState.CreateCard<StrikeIronclad>(p1);
                await CardPileCmd.Add(strikeForBlock, PileType.Hand);
                await CardPileCmd.Add(defendForDmg, PileType.Hand);
                await CardPileCmd.Add(inflamePower, PileType.Hand);
                await CardPileCmd.Add(unplayedStrike, PileType.Hand);

                await cScribbles.BeforeSideTurnStart(Choice, CombatSide.Player, cState.PlayerCreatures, cState);
                await cScribbles.AfterPlayerTurnStartLate(Choice, p1);

                var collagedHand = pcs.Hand.Cards.Where(c => c.Affliction is ThingsCollaged).ToList();
                Assert(collagedHand.Count == 4, $"Expected 4 Collaged cards in Hand, got {collagedHand.Count}");
                var firstHandKinds = new HashSet<CollageScrapKind>();
                foreach (var cc in collagedHand)
                {
                    int cost = cc.EnergyCost.GetAmountToSpend();
                    Assert(cost is >= ThingsCollaged.MinCollageCost and <= ThingsCollaged.MaxCollageCostInclusive,
                        $"Collaged cost out of [0..2]: {cost} on {cc.Id}");
                    firstHandKinds.Add(((ThingsCollaged)cc.Affliction!).ScrapKind);
                }
                Assert(firstHandKinds.Count == 4,
                    $"Same-turn Collaged cards must never duplicate scrap kinds! Got {firstHandKinds.Count} distinct out of 4.");

                // Force deterministic scrap kinds on 3 test cards to test exact preview + OnPlayWrapper execution + Power card safety!
                await PowerCmd.Apply<DexterityPower>(Choice, p1.Creature, 3m, p1.Creature, null, silent: true);
                await PowerCmd.Apply<StrengthPower>(Choice, p1.Creature, 4m, p1.Creature, null, silent: true);

                CardCmd.ClearAffliction(strikeForBlock);
                CardCmd.ClearAffliction(defendForDmg);
                CardCmd.ClearAffliction(inflamePower);
                await CardCmd.AfflictAndPreview<ThingsCollaged>([strikeForBlock, defendForDmg, inflamePower], 1, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle.None);
                strikeForBlock.EnergyCost.SetThisTurnOrUntilPlayed(0);
                ((ThingsCollaged)strikeForBlock.Affliction!).InitializeCollage(strikeForBlock, new Rng(101u), CollageScrapKind.Block6);
                defendForDmg.EnergyCost.SetThisTurnOrUntilPlayed(1);
                ((ThingsCollaged)defendForDmg.Affliction!).InitializeCollage(defendForDmg, new Rng(102u), CollageScrapKind.RandomDamage8);
                inflamePower.EnergyCost.SetThisTurnOrUntilPlayed(0);
                ((ThingsCollaged)inflamePower.Affliction!).InitializeCollage(inflamePower, new Rng(103u), CollageScrapKind.Block6);

                // TargetType & Description overrides!
                Assert(strikeForBlock.TargetType == TargetType.Self,
                    $"Strike pasted with Block6 must have TargetType.Self, got {strikeForBlock.TargetType}");
                Assert(defendForDmg.TargetType == TargetType.RandomEnemy,
                    $"Defend pasted with RandomDamage8 must have TargetType.RandomEnemy, got {defendForDmg.TargetType}");
                string sBlkDesc = strikeForBlock.GetDescriptionForPile(PileType.Hand);
                Assert(sBlkDesc.Contains("9"), $"Block6 (+3 Dex) description must preview 9 Block, got: {sBlkDesc}");
                string dDmgDesc = defendForDmg.GetDescriptionForPile(PileType.Hand);
                Assert(dDmgDesc.Contains("12"), $"RandomDamage8 (+4 Str) description must preview 12 Damage, got: {dDmgDesc}");

                // Play Strike pasted with Block6 via FULL native CardModel.OnPlayWrapper -> Boss takes 0 dmg, Player gains +9 Block, scrap peels off!
                int bossHp0 = cBeast.Creature.CurrentHp;
                int bossBlk0 = cBeast.Creature.Block;
                int playerBlk0 = p1.Creature.Block;
                await strikeForBlock.OnPlayWrapper(Choice, null, isAutoPlay: false,
                    new ResourceInfo { EnergySpent = 0, EnergyValue = 0, StarsSpent = 0, StarValue = 0 },
                    skipCardPileVisuals: true);
                Assert(cBeast.Creature.CurrentHp == bossHp0 && cBeast.Creature.Block == bossBlk0,
                    "Playing a Strike overwritten with Block6 must NOT deal Strike damage!");
                Assert(p1.Creature.Block == playerBlk0 + 9,
                    $"Playing Strike overwritten with Block6 (+3 Dex) must grant +9 Block, got +{p1.Creature.Block - playerBlk0}");
                Assert(strikeForBlock.Affliction == null && strikeForBlock.TargetType == TargetType.AnyEnemy,
                    "After play, ThingsCollaged must peel off and restore Strike's original TargetType.AnyEnemy!");
                Assert(strikeForBlock.EnergyCost.GetAmountToSpend() == 1,
                    $"After peel-off, Strike cost must restore to 1, got {strikeForBlock.EnergyCost.GetAmountToSpend()}");

                // Play Defend pasted with RandomDamage8 via FULL native CardModel.OnPlayWrapper -> Boss loses 12 Block/HP, Player gains 0 Block!
                int bossTotal0 = cBeast.Creature.CurrentHp + cBeast.Creature.Block;
                int playerBlk1 = p1.Creature.Block;
                await defendForDmg.OnPlayWrapper(Choice, null, isAutoPlay: false,
                    new ResourceInfo { EnergySpent = 1, EnergyValue = 1, StarsSpent = 0, StarValue = 0 },
                    skipCardPileVisuals: true);
                Assert(p1.Creature.Block == playerBlk1, "Playing Defend overwritten with RandomDamage8 must NOT grant Defend Block!");
                Assert(bossTotal0 - (cBeast.Creature.CurrentHp + cBeast.Creature.Block) == 12,
                    $"Playing Defend overwritten with RandomDamage8 (+4 Str) must deal 12 damage, got {bossTotal0 - (cBeast.Creature.CurrentHp + cBeast.Creature.Block)}");
                Assert(defendForDmg.Affliction == null, "Defend must clear ThingsCollaged after play!");

                // Play Inflame (Power card!) pasted with Block6 -> MUST redirect to Discard Pile (NOT removed from combat!), must NOT grant Inflame Strength!
                int pStrBeforeInflame = p1.Creature.GetPowerAmount<StrengthPower>();
                int pBlkBeforeInflame = p1.Creature.Block;
                await inflamePower.OnPlayWrapper(Choice, null, isAutoPlay: false,
                    new ResourceInfo { EnergySpent = 0, EnergyValue = 0, StarsSpent = 0, StarValue = 0 },
                    skipCardPileVisuals: true);
                Assert(p1.Creature.GetPowerAmount<StrengthPower>() == pStrBeforeInflame,
                    "Collaged Inflame must NOT execute Inflame's Strength gain!");
                Assert(p1.Creature.Block == pBlkBeforeInflame + 9,
                    $"Collaged Inflame (Block6 + 3 Dex) must grant +9 Block, got +{p1.Creature.Block - pBlkBeforeInflame}");
                Assert(inflamePower.Pile?.Type == PileType.Discard,
                    $"Collaged Power card must redirect to Discard Pile (never lost from combat!), got pile={inflamePower.Pile?.Type}");
                Assert(inflamePower.Affliction == null && inflamePower.EnergyCost.GetAmountToSpend() == 1,
                    "Collaged Power card must peel off cleanly and restore original cost in Discard!");

                // Leave unplayedStrike in Hand -> BeforeFlush defers Block (persists across ClearBlock!) & grants Strength, clearing ThingsCollaged!
                int bBlkHarvest0 = cBeast.Creature.Block;
                int bStrHarvest0 = cBeast.Creature.GetPowerAmount<StrengthPower>();
                await cScribbles.BeforeFlush(Choice, p1);
                Assert(unplayedStrike.Affliction == null, "BeforeFlush must clear unplayed ThingsCollaged cards!");
                Assert(cBeast.Creature.Block == bBlkHarvest0 &&
                       cScribbles.PendingHarvestBlock == ThingsFlowingScribblesPower.HarvestBlockPerCard &&
                       cBeast.Creature.GetPowerAmount<StrengthPower>() == bStrHarvest0 + ThingsFlowingScribblesPower.HarvestStrengthGain,
                    "Unplayed ThingsCollaged card at Turn End must queue deferred harvest Block & grant Strength!");
                await cBeast.Creature.AfterTurnStart(CombatSide.Enemy);
                await cScribbles.AfterSideTurnStart(CombatSide.Enemy, [cBeast.Creature], cState);
                Assert(cBeast.Creature.Block == ThingsFlowingScribblesPower.HarvestBlockPerCard &&
                       cScribbles.PendingHarvestBlock == 0,
                    $"Deferred ThingsCollaged harvest Block must persist across enemy ClearBlock (expected {ThingsFlowingScribblesPower.HarvestBlockPerCard}, got {cBeast.Creature.Block})!");

                // 8b. Anti-Repetition Shuffle Bag Verification:
                // Full cycle across consecutive turns must visit all 24 distinct CollageScrapKind values before repeating,
                // never duplicate within the same Hand (including Retained Collaged cards), and avoid refill boundary repeats!
                {
                    // Drain the rest of the initial bag (20 remaining after the 4 drawn in firstHandKinds) across 5 turns x 4 cards
                    var cycleSeen = new HashSet<CollageScrapKind>(firstHandKinds);
                    CollageScrapKind lastInCycle = default;
                    for (int turnIdx = 0; turnIdx < 5; turnIdx++)
                    {
                        foreach (var ex in pcs.Hand.Cards.ToArray())
                            await CardPileCmd.Add(ex, PileType.Discard);

                        var batch = new List<CardModel>();
                        for (int k = 0; k < 4; k++)
                        {
                            var card = cState.CreateCard<StrikeIronclad>(p1);
                            batch.Add(card);
                            await CardPileCmd.Add(card, PileType.Hand);
                        }

                        cScribbles.QueuePendingCollages(p1, 4);
                        await cScribbles.BeforeSideTurnStart(Choice, CombatSide.Player, cState.PlayerCreatures, cState);
                        await cScribbles.AfterPlayerTurnStartLate(Choice, p1);

                        var turnKinds = new HashSet<CollageScrapKind>();
                        foreach (var card in batch)
                        {
                            Assert(card.Affliction is ThingsCollaged { IsInitialized: true },
                                $"Shuffle bag turn {turnIdx} card missing initialized ThingsCollaged!");
                            CollageScrapKind kind = ((ThingsCollaged)card.Affliction!).ScrapKind;
                            Assert(turnKinds.Add(kind), $"Duplicate CollageScrapKind {kind} in same Hand on turn {turnIdx}!");
                            Assert(cycleSeen.Add(kind), $"CollageScrapKind {kind} repeated before completing full {ThingsCollaged.ScrapKindCount}-card bag cycle!");
                            lastInCycle = kind;
                        }
                    }

                    Assert(cycleSeen.Count == ThingsCollaged.ScrapKindCount,
                        $"Full Shuffle Bag cycle must cover all {ThingsCollaged.ScrapKindCount} unique scraps, got {cycleSeen.Count}!");

                    // Retain 2 existing Collaged cards in Hand and add 3 new Collaged cards on the refill turn:
                    // must produce 5 distinct scrap kinds in Hand AND the first newly refilled draw must not repeat lastInCycle!
                    var keptTwo = pcs.Hand.Cards.Take(2).ToList();
                    foreach (var ex in pcs.Hand.Cards.Skip(2).ToArray())
                        await CardPileCmd.Add(ex, PileType.Discard);

                    var addedThree = new List<CardModel>();
                    for (int k = 0; k < 3; k++)
                    {
                        var card = cState.CreateCard<DefendIronclad>(p1);
                        addedThree.Add(card);
                        await CardPileCmd.Add(card, PileType.Hand);
                    }

                    cScribbles.QueuePendingCollages(p1, 3);
                    await cScribbles.BeforeSideTurnStart(Choice, CombatSide.Player, cState.PlayerCreatures, cState);
                    await cScribbles.AfterPlayerTurnStartLate(Choice, p1);

                    var combinedKinds = new HashSet<CollageScrapKind>();
                    foreach (var hc in pcs.Hand.Cards)
                    {
                        if (hc.Affliction is ThingsCollaged { IsInitialized: true } hcCol)
                        {
                            Assert(combinedKinds.Add(hcCol.ScrapKind),
                                $"Refill + Retained Hand produced duplicate CollageScrapKind {hcCol.ScrapKind}!");
                        }
                    }
                    Assert(combinedKinds.Count == 5,
                        $"Expected 5 distinct CollageScrapKinds across 2 retained + 3 newly pasted cards, got {combinedKinds.Count}");

                    CollageScrapKind firstAfterRefill = ((ThingsCollaged)addedThree[0].Affliction!).ScrapKind;
                    Assert(firstAfterRefill != lastInCycle,
                        $"Shuffle Bag refill boundary repeated previous scrap {lastInCycle}!");

                    foreach (var ex in pcs.Hand.Cards.ToArray())
                        await CardPileCmd.Add(ex, PileType.Discard);
                }

                // 8c. All 24 CollageScrapKind Live Execution, Formatting, HoverTips, & Target Preview Suite!
                {
                    await CreatureCmd.Heal(cBeast.Creature, 400m);
                    for (int d = 0; d < 12; d++)
                        await CardPileCmd.Add(cState.CreateCard<StrikeIronclad>(p1), PileType.Draw);

                    for (int k = 0; k < ThingsCollaged.ScrapKindCount; k++)
                    {
                        CollageScrapKind kind = (CollageScrapKind)k;
                        var testCard = cState.CreateCard<StrikeIronclad>(p1);
                        await CardPileCmd.Add(testCard, PileType.Hand);
                        await CardCmd.AfflictAndPreview<ThingsCollaged>([testCard], 1, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle.None);
                        testCard.EnergyCost.SetThisTurnOrUntilPlayed(0);
                        var col = (ThingsCollaged)testCard.Affliction!;
                        col.InitializeCollage(testCard, new Rng((uint)(500 + k)), forcedKind: kind);

                        string plainText = col.GetFormattedScrapDescription(testCard, darkInkStyle: false);
                        string inkText = col.GetFormattedScrapDescription(testCard, darkInkStyle: true);
                        Assert(!string.IsNullOrWhiteSpace(plainText) && !plainText.Contains('{') && !plainText.Contains('}'),
                            $"Scrap {kind} has empty or unresolved placeholder in plain text: '{plainText}'");
                        Assert(!string.IsNullOrWhiteSpace(inkText) && !inkText.Contains('{') && !inkText.Contains('}'),
                            $"Scrap {kind} has empty or unresolved placeholder in ink text: '{inkText}'");
                        Assert(col.HoverTips.Any(), $"Scrap {kind} returned empty HoverTips!");

                        Creature? playTarget = testCard.TargetType == TargetType.AnyEnemy ? cBeast.Creature : null;
                        int energyBefore = pcs.Energy;
                        int poisonBefore = cBeast.Creature.GetPowerAmount<PoisonPower>();
                        int vulnBefore = cBeast.Creature.GetPowerAmount<VulnerablePower>();
                        int blurBefore = p1.Creature.GetPowerAmount<BlurPower>();
                        int platingBefore = p1.Creature.GetPowerAmount<PlatingPower>();
                        int vigorBefore = p1.Creature.GetPowerAmount<VigorPower>();
                        int thornsBefore = p1.Creature.GetPowerAmount<ThornsPower>();
                        int artifactBefore = p1.Creature.GetPowerAmount<ArtifactPower>();
                        int regenBefore = p1.Creature.GetPowerAmount<RegenPower>();
                        int nextBlkBefore = p1.Creature.GetPowerAmount<BlockNextTurnPower>();
                        int nextEnergyBefore = p1.Creature.GetPowerAmount<EnergyNextTurnPower>();
                        int nextDrawBefore = p1.Creature.GetPowerAmount<DrawCardsNextTurnPower>();

                        await testCard.OnPlayWrapper(Choice, playTarget, isAutoPlay: false,
                            new ResourceInfo { EnergySpent = 0, EnergyValue = 0, StarsSpent = 0, StarValue = 0 },
                            skipCardPileVisuals: true);

                        Assert(testCard.Affliction == null, $"Scrap {kind} failed to peel off after OnPlayWrapper!");

                        switch (kind)
                        {
                            case CollageScrapKind.Damage6Vuln1:
                                Assert(cBeast.Creature.GetPowerAmount<VulnerablePower>() == vulnBefore + 1, "Damage6Vuln1 must apply 1 Vulnerable!");
                                break;
                            case CollageScrapKind.Poison5:
                                Assert(cBeast.Creature.GetPowerAmount<PoisonPower>() == poisonBefore + 5, "Poison5 must apply 5 Poison!");
                                break;
                            case CollageScrapKind.Block5Blur1:
                                Assert(p1.Creature.GetPowerAmount<BlurPower>() == blurBefore + 1, "Block5Blur1 must apply 1 Blur!");
                                break;
                            case CollageScrapKind.Block4NextTurn4:
                                Assert(p1.Creature.GetPowerAmount<BlockNextTurnPower>() == nextBlkBefore + 4, "Block4NextTurn4 must apply 4 BlockNextTurn!");
                                break;
                            case CollageScrapKind.Plating3:
                                Assert(p1.Creature.GetPowerAmount<PlatingPower>() == platingBefore + 3, "Plating3 must apply 3 Plating!");
                                break;
                            case CollageScrapKind.Block3Vigor5:
                                Assert(p1.Creature.GetPowerAmount<VigorPower>() == vigorBefore + 5, "Block3Vigor5 must apply 5 Vigor!");
                                break;
                            case CollageScrapKind.Block4Thorns2:
                                Assert(p1.Creature.GetPowerAmount<ThornsPower>() == thornsBefore + 2, "Block4Thorns2 must apply 2 Thorns!");
                                break;
                            case CollageScrapKind.Block4NextTurnEnergy1:
                                Assert(p1.Creature.GetPowerAmount<EnergyNextTurnPower>() == nextEnergyBefore + 1, "Block4NextTurnEnergy1 must apply 1 EnergyNextTurn!");
                                break;
                            case CollageScrapKind.Energy1NextTurnDraw1:
                                Assert(pcs.Energy == energyBefore + 1 && p1.Creature.GetPowerAmount<DrawCardsNextTurnPower>() == nextDrawBefore + 1,
                                    "Energy1NextTurnDraw1 must grant +1 Energy and 1 DrawCardsNextTurn!");
                                break;
                            case CollageScrapKind.Artifact1Draw1:
                                Assert(p1.Creature.GetPowerAmount<ArtifactPower>() == artifactBefore + 1, "Artifact1Draw1 must apply 1 Artifact!");
                                break;
                            case CollageScrapKind.Block3Regen2:
                                Assert(p1.Creature.GetPowerAmount<RegenPower>() == regenBefore + 2, "Block3Regen2 must apply 2 Regen!");
                                break;
                        }
                    }

                    // Verify AnyEnemy target-specific live preview (Vulnerable target scales Damage6Vuln1 preview!)
                    if (cBeast.Creature.GetPowerAmount<VulnerablePower>() <= 0)
                        await PowerCmd.Apply<VulnerablePower>(Choice, cBeast.Creature, 1m, p1.Creature, null, silent: true);
                    var previewCard = cState.CreateCard<DefendIronclad>(p1);
                    await CardPileCmd.Add(previewCard, PileType.Hand);
                    await CardCmd.AfflictAndPreview<ThingsCollaged>([previewCard], 1, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle.None);
                    ((ThingsCollaged)previewCard.Affliction!).InitializeCollage(previewCard, new Rng(999u), CollageScrapKind.Damage6Vuln1);
                    string noTargetDesc = previewCard.GetDescriptionForPile(PileType.Hand, null);
                    string vulnTargetDesc = previewCard.GetDescriptionForPile(PileType.Hand, cBeast.Creature);
                    Assert(noTargetDesc != vulnTargetDesc,
                        $"AnyEnemy Collage scrap must live-scale preview against Vulnerable target! noTarget='{noTargetDesc}', vulnTarget='{vulnTargetDesc}'");
                    CardCmd.ClearAffliction(previewCard);
                }

                // Move 2: CUTOUT_REBIND -> heavy damage + Block + Strength BEFORE radial wave switches out of Collage!
                if (p1.Creature.Block > 0)
                    await CreatureCmd.LoseBlock(Choice, p1.Creature, p1.Creature.Block, null);
                if (cBeast.Creature.HasPower<WeakPower>())
                    await PowerCmd.Remove<WeakPower>(cBeast.Creature);
                int hpBeforeC2 = p1.Creature.CurrentHp;
                int blkBeforeC2 = cBeast.Creature.Block;
                int strBeforeC2 = cBeast.Creature.GetPowerAmount<StrengthPower>();
                ActionClock = 0;
                await cBeast.NextMove.PerformMove(cTargets);
                cSm.OnMovePerformed(cBeast.NextMove);
                cBeast.RollMove(cTargets);
                Assert(hpBeforeC2 - p1.Creature.CurrentHp == CollageImaginationForm.CutoutRebindDamage + strBeforeC2,
                    $"CUTOUT_REBIND must land {CollageImaginationForm.CutoutRebindDamage + strBeforeC2} dmg before morphing out, dealt {hpBeforeC2 - p1.Creature.CurrentHp}");
                Assert(cBeast.Creature.Block - blkBeforeC2 == CollageImaginationForm.CutoutRebindBlock,
                    $"CUTOUT_REBIND must grant +{CollageImaginationForm.CutoutRebindBlock} Block before morphing out, gained {cBeast.Creature.Block - blkBeforeC2}");
                Assert(cBeast.Creature.GetPowerAmount<StrengthPower>() == strBeforeC2 + CollageImaginationForm.ScrapPatchworkStrength,
                    $"CUTOUT_REBIND must grant +{CollageImaginationForm.ScrapPatchworkStrength} Strength before morphing out, gained {cBeast.Creature.GetPowerAmount<StrengthPower>() - strBeforeC2}");
                bool switchedToStarry = cBeast.ActiveFormId == StarryNightImaginationForm.StarryNightFormId &&
                    cBeast.NextMove.Id == ThingsImaginationBeast.ImpastoTideMoveId;
                bool switchedToPicasso = cBeast.ActiveFormId == PicassoImaginationForm.PicassoFormId &&
                    cBeast.NextMove.Id == PicassoImaginationForm.PerspectiveCleaveMoveId;
                bool switchedToInkWash = cBeast.ActiveFormId == InkWashImaginationForm.InkWashFormId &&
                    cBeast.NextMove.Id == InkWashImaginationForm.InkCalligraphyMoveId;
                bool switchedToAero = cBeast.ActiveFormId == AeroImaginationForm.AeroFormId &&
                    cBeast.NextMove.Id == AeroImaginationForm.AquaRippleMoveId;
                bool switchedToMaximalist = cBeast.ActiveFormId == MaximalistImaginationForm.MaximalistFormId &&
                    cBeast.NextMove.Id == MaximalistImaginationForm.GildedMenagerieMoveId;
                bool switchedToAscii = cBeast.ActiveFormId == AsciiImaginationForm.AsciiFormId &&
                    cBeast.NextMove.Id == AsciiImaginationForm.AsciiPulseMoveId;
                Assert(switchedToStarry || switchedToPicasso || switchedToInkWash || switchedToAero || switchedToMaximalist || switchedToAscii,
                    $"CUTOUT_REBIND must switch cleanly out of Collage to StarryNight, Picasso, InkWash, Aero, Maximalist, or Ascii, got form={cBeast.ActiveFormId}, next={cBeast.NextMove.Id}");
                Assert(bg.StyleWaveActive && bg.ActiveImaginationStyleId == cBeast.ActiveFormId,
                    "CUTOUT_REBIND must fire radial wave transitioning out of Collage!");
                Assert(bodyMorph != null && bodyMorph.IsMorphActive &&
                       whaleMat!.GetShaderParameter("morph_active").AsSingle() > 0.5f &&
                       ImaginationCorridorStyleSpec.IsCollageMotionMode(whaleMat.GetShaderParameter("prev_motion_mode").AsSingle()) &&
                       !ImaginationCorridorStyleSpec.IsCollageMotionMode(whaleMat.GetShaderParameter("style_motion_mode").AsSingle()),
                    "CUTOUT_REBIND must trigger reverse inside-out body morph out of Collage!");
                bodyMorph!.StepDeterministic(bodyMorph.DurationSeconds);
                Assert(!bodyMorph.IsMorphActive && whaleMat.GetShaderParameter("morph_active").AsSingle() < 0.01f,
                    "Reverse inside-out body morph must cleanly complete!");

                ActionRoom = null;
                nodes.Clear();
                node.QueueFree();
                ActionSprites = [];
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;
                DeactivateSyntheticCombat();
                results.Add(new { collageForm = "PASS" });
            }

            // 9. Picasso Cubism Form (【立体主义形态】) End-to-End Gameplay, Spine Skin, Animated Stage & ThingsDeconstructed Split-Card Suite!
            {
                var (pState, pBeast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-picasso-e2e", forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
                var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, pBeast.Creature);
                var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
                node.Position = new Vector2(1290f, 770f);
                ActionRoom = null;
                nodes.Add(node);
                room.AddChild(node);
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;

                var sprite = visuals.GetNode<Node2D>("Visuals");
                sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                ActionSprites = [sprite];
                var animator = pBeast.GenerateAnimator(new MegaSprite(sprite));
                typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(node, animator);

                bg.RefreshBindingsAndApply();
                await pBeast.BeforeCombatStart();
                var pScribbles = pBeast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
                var pSm = pBeast.MoveStateMachine!;
                var p1 = pState.Players[0];
                var pTargets = pState.PlayerCreatures.ToArray();

                // Switch Starry Night -> Picasso Cubism Form with inside-out morph & prismatic wave!
                bool swPicasso = await pBeast.SwitchToFormAsync(
                    PicassoImaginationForm.PicassoFormId,
                    triggerRadialWave: true,
                    forceImmediateMove: true,
                    waveDurationSeconds: 1.0f);
                Assert(swPicasso &&
                       pBeast.ActiveFormId == PicassoImaginationForm.PicassoFormId &&
                       pBeast.NextMove.Id == PicassoImaginationForm.PerspectiveCleaveMoveId,
                    $"Expected immediate switch into PicassoForm/PERSPECTIVE_CLEAVE, got form={pBeast.ActiveFormId}, next={pBeast.NextMove.Id}");

                var skeleton = sprite.Call("get_skeleton").AsGodotObject()!;
                string skinName = skeleton.Call("get_skin").AsGodotObject()!.Call("get_name").AsString();
                Assert(skinName == "picasso", $"Expected native Spine 'picasso' skin, got '{skinName}'");

                var whaleMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;
                Assert(whaleMat != null && ImaginationCorridorStyleSpec.IsPicassoMotionMode(whaleMat.GetShaderParameter("style_motion_mode").AsSingle()),
                    "PicassoForm must set whale shader style_motion_mode == 2.0!");

                var bodyMorph = node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName);
                Assert(bodyMorph != null && bodyMorph.IsMorphActive &&
                       whaleMat!.GetShaderParameter("morph_active").AsSingle() > 0.5f &&
                       whaleMat.GetShaderParameter("prev_skin_has_tex").AsSingle() > 0.5f &&
                       whaleMat.GetShaderParameter("prev_motion_mode").AsSingle() < 0.5f,
                    "Starry Night -> Picasso switch must drive inside-out body morph!");
                bodyMorph!.StepDeterministic(bodyMorph.DurationSeconds * 0.5f);
                Assert(bodyMorph.IsMorphActive && bodyMorph.MorphProgress > 0.25f && bodyMorph.MorphProgress < 0.85f,
                    $"Expected mid-morph progress, got {bodyMorph.MorphProgress:F3}");
                bodyMorph.StepDeterministic(bodyMorph.DurationSeconds);
                Assert(!bodyMorph.IsMorphActive && whaleMat!.GetShaderParameter("morph_active").AsSingle() < 0.01f,
                    "Picasso inside-out body morph must settle cleanly!");

                bg._Process(1.2);
                Assert(bg.PicassoTheatreStage.IsMounted && bg.PicassoTheatreStage.ActivePropCount >= 12 && bg.PicassoTheatreStage.WaveRiderCount >= 16,
                    $"Picasso theatre stage must mount props & prismatic wave riders, got props={bg.PicassoTheatreStage.ActivePropCount}, riders={bg.PicassoTheatreStage.WaveRiderCount}");
                var bossPicassoProps = node.GetNodeOrNull<NPicassoBeastTheatreProps>(NPicassoBeastTheatreProps.NodeName);
                Assert(bossPicassoProps != null && bossPicassoProps.IsPicassoAuraActive,
                    "Boss must mount active NPicassoBeastTheatreProps while in Picasso Form!");
                var bossStarryAura = node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName);
                Assert(bossStarryAura == null || !bossStarryAura.IsStarryAuraActive,
                    "NStarryBeastAuraProps must deactivate while in Picasso Form!");

                // Verify style-matched hurt splash runs cleanly without altering PaintStage or Block
                int stageBeforeHurt = pScribbles.PaintStage;
                int blockBeforeHurt = pBeast.Creature.Block;
                await pBeast.AfterCurrentHpChanged(pBeast.Creature, -12m);
                Assert(pScribbles.PaintStage == stageBeforeHurt && pBeast.Creature.Block == blockBeforeHurt,
                    "AfterCurrentHpChanged hurt VFX must never mutate PaintStage or Block!");

                // Move 1: PERSPECTIVE_CLEAVE -> 3-hit attack (impasto_tide) + 1 Doodle in Discard + queues CubistFacetDeconstructCount Deconstruction -> PRISM_REFRACT!
                ImaginationHits.Clear(); ImaginationHitTimes.Clear(); ImaginationHitClips.Clear(); ImaginationAttackCommands = 0;
                int hpBefore1 = p1.Creature.CurrentHp;
                int strBefore1 = pBeast.Creature.GetPowerAmount<StrengthPower>();
                int doodlesBefore1 = p1.PlayerCombatState!.DiscardPile.Cards.Count(c => c is ThingsDoodleCard);
                ActionClock = 0;
                await pBeast.NextMove.PerformMove(pTargets);
                pSm.OnMovePerformed(pBeast.NextMove);
                pBeast.RollMove(pTargets);
                int cleaveHits = ThingsImaginationBeast.ImpastoTideContacts.Length;
                int expectedCleaveDmg = (PicassoImaginationForm.PerspectiveCleaveDamage + strBefore1) * cleaveHits;
                Assert(ImaginationHitTimes.Count == cleaveHits && ImaginationHitClips.All(c => c == "impasto_tide"),
                    $"PERSPECTIVE_CLEAVE expected {cleaveHits} impasto_tide hits, got {ImaginationHitTimes.Count} ({string.Join(",", ImaginationHitClips)})");
                Assert(p1.Creature.CurrentHp == hpBefore1 - expectedCleaveDmg,
                    $"PERSPECTIVE_CLEAVE expected {expectedCleaveDmg} dmg, took {hpBefore1 - p1.Creature.CurrentHp}");
                Assert(p1.PlayerCombatState!.DiscardPile.Cards.Count(c => c is ThingsDoodleCard) == doodlesBefore1 + 1,
                    "PERSPECTIVE_CLEAVE must add 1 ThingsDoodleCard to Discard!");
                Assert(pScribbles.GetPendingDeconstructions(p1) == PicassoImaginationForm.CubistFacetDeconstructCount &&
                       pBeast.NextMove.Id == PicassoImaginationForm.PrismRefractMoveId,
                    $"PERSPECTIVE_CLEAVE expected pending={PicassoImaginationForm.CubistFacetDeconstructCount}, next=PRISM_REFRACT; got pending={pScribbles.GetPendingDeconstructions(p1)}, next={pBeast.NextMove.Id}");

                // Clear Boss Block before 9a so restored original Bash+ damages Boss HP directly for HP assertion.
                if (pBeast.Creature.Block > 0)
                    await CreatureCmd.LoseBlock(Choice, pBeast.Creature, pBeast.Creature.Block, null);

                // 9a. Full ThingsDeconstructed split -> Retain -> zero-effect play -> exact original Bash+ restored to Hand!
                var pcs = p1.PlayerCombatState!;
                foreach (var hc in pcs.Hand.Cards.ToArray())
                    await CardPileCmd.Add(hc, PileType.Discard);
                int exhaustBefore = pcs.ExhaustPile.Cards.Count;

                var originalBash = pState.CreateCard<Bash>(p1);
                CardCmd.Upgrade(originalBash);
                Assert(originalBash.IsUpgraded, "Test Bash must start upgraded!");
                await CardPileCmd.Add(originalBash, PileType.Hand);

                await pScribbles.AfterPlayerTurnStartLate(Choice, p1);
                Assert(pcs.ExhaustPile.Cards.Count == exhaustBefore,
                    "Splitting a card via ThingsDeconstructed must NEVER trigger Exhaust!");
                Assert(!pcs.Hand.Cards.Contains(originalBash),
                    "Original Bash+ must be temporarily removed from Hand while split!");
                Assert(pcs.Hand.Cards.Count == 2 && pScribbles.ActiveDeconstructedPairs.Count == 1,
                    $"Expected exactly 2 paired fragments in Hand, got hand={pcs.Hand.Cards.Count}, pairs={pScribbles.ActiveDeconstructedPairs.Count}");

                var portraitHalf = pcs.Hand.Cards.Single(c => c.Affliction is ThingsDeconstructed { FragmentKind: DeconstructedFragmentKind.Portrait });
                var descHalf = pcs.Hand.Cards.Single(c => c.Affliction is ThingsDeconstructed { FragmentKind: DeconstructedFragmentKind.Description });

                Assert(portraitHalf.EnergyCost.GetWithModifiers(CostModifiers.All) == 1 &&
                       descHalf.EnergyCost.GetWithModifiers(CostModifiers.All) == 1,
                    "Both Deconstructed fragments must cost 1 Energy!");
                Assert(portraitHalf.Keywords.Contains(CardKeyword.Retain) && descHalf.Keywords.Contains(CardKeyword.Retain),
                    "Both Deconstructed fragments must carry native CardKeyword.Retain!");
                Assert(portraitHalf.TargetType == TargetType.Self && descHalf.TargetType == TargetType.Self,
                    "Both Deconstructed fragments must override TargetType to Self!");

                // Play Portrait Half -> ZERO damage, ZERO Vulnerable, vanishes cleanly to PileType.None (NOT Exhaust!), original NOT yet back!
                pcs.Energy = 6;
                var oneEnergyRes = new ResourceInfo { EnergySpent = 1, EnergyValue = 1, StarsSpent = 0, StarValue = 0 };
                var twoEnergyRes = new ResourceInfo { EnergySpent = 2, EnergyValue = 2, StarsSpent = 0, StarValue = 0 };
                int bossHpBeforeHalf1 = pBeast.Creature.CurrentHp;
                await portraitHalf.OnPlayWrapper(Choice, pBeast.Creature, isAutoPlay: false, oneEnergyRes, skipCardPileVisuals: true);
                Assert(pBeast.Creature.CurrentHp == bossHpBeforeHalf1 && pBeast.Creature.GetPower<VulnerablePower>() == null,
                    "Playing Portrait Half must produce ZERO damage and ZERO Vulnerable!");
                Assert(portraitHalf.Pile == null && pcs.ExhaustPile.Cards.Count == exhaustBefore,
                    "Played Portrait Half must vanish cleanly without entering Discard or Exhaust!");
                Assert(!pcs.Hand.Cards.Contains(originalBash) && pcs.Hand.Cards.Contains(descHalf),
                    "Original Bash+ must NOT restore until BOTH halves are played!");

                // Turn End (BeforeFlush) must NOT strip or harvest ThingsDeconstructed on the retained Description Half!
                int bossBlockBeforeFlush = pBeast.Creature.Block;
                await pScribbles.BeforeFlush(Choice, p1);
                Assert(pBeast.Creature.Block == bossBlockBeforeFlush &&
                       descHalf.Affliction is ThingsDeconstructed { IsInitialized: true } &&
                       pcs.Hand.Cards.Contains(descHalf),
                    "Turn End must NOT harvest or clear ThingsDeconstructed from retained fragments!");

                // Play Description Half -> ZERO effect, AND exact original Bash+ snaps back into Hand!
                await descHalf.OnPlayWrapper(Choice, pBeast.Creature, isAutoPlay: false, oneEnergyRes, skipCardPileVisuals: true);
                Assert(pBeast.Creature.CurrentHp == bossHpBeforeHalf1 && pBeast.Creature.GetPower<VulnerablePower>() == null,
                    "Playing Description Half must produce ZERO damage and ZERO Vulnerable!");
                Assert(descHalf.Pile == null && pcs.ExhaustPile.Cards.Count == exhaustBefore,
                    "Played Description Half must vanish cleanly without entering Discard or Exhaust!");
                Assert(pcs.Hand.Cards.Contains(originalBash) && originalBash.IsUpgraded && !originalBash.HasBeenRemovedFromState &&
                       pScribbles.ActiveDeconstructedPairs.Count == 0,
                    "After BOTH halves are played, the EXACT original upgraded Bash+ must immediately restore to Hand!");

                // Playing restored original Bash+ works 100% natively (deals upgraded Bash+ damage + applies Vulnerable)!
                await originalBash.OnPlayWrapper(Choice, pBeast.Creature, isAutoPlay: false, twoEnergyRes, skipCardPileVisuals: true);
                Assert(pBeast.Creature.CurrentHp < bossHpBeforeHalf1 && pBeast.Creature.GetPower<VulnerablePower>() != null,
                    "Restored original Bash+ must deal full damage and apply Vulnerable when played!");

                // 9b. Conditional-playability card (Clash) + Exhaust-rescue safety check!
                var clashCard = pState.CreateCard<Clash>(p1);
                var defendCard = pState.CreateCard<DefendIronclad>(p1);
                await CardPileCmd.Add(clashCard, PileType.Hand);
                await CardPileCmd.Add(defendCard, PileType.Hand);
                var clashPair = await pScribbles.DeconstructCardInHandAsync(p1, clashCard);
                Assert(clashPair != null && clashPair.PortraitHalf.CanPlay(out _, out _) && clashPair.DescriptionHalf.CanPlay(out _, out _),
                    "Deconstructed fragments of Clash must remain playable even while a Skill (Defend) is in Hand!");
                // Exhausting 1 fragment must rescue original Clash to Discard & silently clean up its sibling!
                await CardCmd.Exhaust(Choice, clashPair!.PortraitHalf, causedByEthereal: false, skipVisuals: true);
                Assert(pcs.DiscardPile.Cards.Contains(clashCard) && clashPair.DescriptionHalf.Pile == null && pScribbles.ActiveDeconstructedPairs.Count == 0,
                    "Exhausting a Deconstructed fragment must cleanly rescue the original card to Discard and remove its sibling!");

                // Move 2: PRISM_REFRACT -> heavy hit + Block + Strength MUST land BEFORE inside-out prismatic morph out of Picasso!
                int hpBefore2 = p1.Creature.CurrentHp;
                int blkBefore2 = pBeast.Creature.Block;
                int strBefore2 = pBeast.Creature.GetPowerAmount<StrengthPower>();
                ActionClock = 0;
                await pBeast.NextMove.PerformMove(pTargets);
                pSm.OnMovePerformed(pBeast.NextMove);
                pBeast.RollMove(pTargets);
                Assert(hpBefore2 - p1.Creature.CurrentHp == PicassoImaginationForm.PrismRefractDamage + strBefore2,
                    $"PRISM_REFRACT must land {PicassoImaginationForm.PrismRefractDamage + strBefore2} dmg before morphing out, dealt {hpBefore2 - p1.Creature.CurrentHp}");
                Assert(pBeast.Creature.Block - blkBefore2 == PicassoImaginationForm.PrismRefractBlock,
                    $"PRISM_REFRACT must grant +{PicassoImaginationForm.PrismRefractBlock} Block before morphing out, gained {pBeast.Creature.Block - blkBefore2}");
                Assert(pBeast.Creature.GetPowerAmount<StrengthPower>() == strBefore2 + PicassoImaginationForm.CubistFacetStrength,
                    $"PRISM_REFRACT must grant +{PicassoImaginationForm.CubistFacetStrength} Strength before morphing out, gained {pBeast.Creature.GetPowerAmount<StrengthPower>() - strBefore2}");
                Assert(pBeast.ActiveFormId != PicassoImaginationForm.PicassoFormId &&
                       bg.StyleWaveActive && bg.ActiveImaginationStyleId == pBeast.ActiveFormId,
                    $"PRISM_REFRACT must switch out of Picasso via radial wave, got form={pBeast.ActiveFormId}");
                Assert(bodyMorph.IsMorphActive &&
                       ImaginationCorridorStyleSpec.IsPicassoMotionMode(whaleMat!.GetShaderParameter("prev_motion_mode").AsSingle()) &&
                       !ImaginationCorridorStyleSpec.IsPicassoMotionMode(whaleMat!.GetShaderParameter("style_motion_mode").AsSingle()),
                    "PRISM_REFRACT must drive reverse inside-out body morph out of Picasso!");
                bodyMorph.StepDeterministic(bodyMorph.DurationSeconds);

                // 9c. Boss death safety: with another enemy keeping combat live, killing Boss in Picasso form cleanly removes surviving fragments & restores original card to Hand!
                await pBeast.SwitchToFormAsync(PicassoImaginationForm.PicassoFormId, triggerRadialWave: false);
                var bystander = pState.CreateCreature(ModelDb.Monster<ThingsLanternFish>().ToMutable(), CombatSide.Enemy, null);
                pState.AddCreature(bystander);
                var inflameCard = pState.CreateCard<Inflame>(p1);
                await CardPileCmd.Add(inflameCard, PileType.Hand);
                var deathPair = await pScribbles.DeconstructCardInHandAsync(p1, inflameCard);
                Assert(deathPair != null && !pcs.Hand.Cards.Contains(inflameCard), "Inflame should be split before Boss death test");
                await CreatureCmd.Kill(pBeast.Creature);
                Assert(pcs.Hand.Cards.Contains(inflameCard) &&
                       deathPair!.PortraitHalf.Pile == null &&
                       deathPair.DescriptionHalf.Pile == null &&
                       pScribbles.ActiveDeconstructedPairs.Count == 0,
                    "Killing Beast of Imagination must remove all surviving Deconstructed fragments and restore the original card!");

                ActionRoom = null;
                nodes.Clear();
                node.QueueFree();
                ActionSprites = [];
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;
                DeactivateSyntheticCombat();
                results.Add(new { picassoForm = "PASS" });
            }

            // 10. Song-Yuan Splash-Ink Form (【水墨写意形态】) End-to-End Gameplay, Spine Skin, Animated Stage & ThingsBlankSpace (【留白】) Suite!
            {
                var (iState, iBeast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-inkwash-e2e", forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
                var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, iBeast.Creature);
                var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
                node.Position = new Vector2(1290f, 770f);
                ActionRoom = null;
                nodes.Add(node);
                room.AddChild(node);
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;

                var sprite = visuals.GetNode<Node2D>("Visuals");
                sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                ActionSprites = [sprite];
                var animator = iBeast.GenerateAnimator(new MegaSprite(sprite));
                typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(node, animator);

                bg.RefreshBindingsAndApply();
                await iBeast.BeforeCombatStart();
                var iScribbles = iBeast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
                var iSm = iBeast.MoveStateMachine!;
                var p1 = iState.Players[0];
                var iTargets = iState.PlayerCreatures.ToArray();

                // Switch Starry Night -> Song-Yuan InkWash Form with inside-out capillary morph & wave!
                bool swInk = await iBeast.SwitchToFormAsync(
                    InkWashImaginationForm.InkWashFormId,
                    triggerRadialWave: true,
                    forceImmediateMove: true,
                    waveDurationSeconds: 1.0f);
                Assert(swInk &&
                       iBeast.ActiveFormId == InkWashImaginationForm.InkWashFormId &&
                       iBeast.NextMove.Id == InkWashImaginationForm.InkCalligraphyMoveId,
                    $"Expected immediate switch into InkWashForm/INK_CALLIGRAPHY, got form={iBeast.ActiveFormId}, next={iBeast.NextMove.Id}");

                var skeleton = sprite.Call("get_skeleton").AsGodotObject()!;
                string skinName = skeleton.Call("get_skin").AsGodotObject()!.Call("get_name").AsString();
                Assert(skinName == "inkwash", $"Expected native Spine 'inkwash' skin, got '{skinName}'");

                var whaleMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;
                Assert(whaleMat != null && ImaginationCorridorStyleSpec.IsInkWashMotionMode(whaleMat.GetShaderParameter("style_motion_mode").AsSingle()),
                    "InkWashForm must set whale shader style_motion_mode == 3.0!");

                var bodyMorph = node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName);
                Assert(bodyMorph != null && bodyMorph.IsMorphActive &&
                       whaleMat!.GetShaderParameter("morph_active").AsSingle() > 0.5f &&
                       whaleMat.GetShaderParameter("prev_skin_has_tex").AsSingle() > 0.5f &&
                       whaleMat.GetShaderParameter("prev_motion_mode").AsSingle() < 0.5f,
                    "Starry Night -> InkWash switch must drive inside-out body morph!");
                bodyMorph!.StepDeterministic(bodyMorph.DurationSeconds * 0.5f);
                Assert(bodyMorph.IsMorphActive && bodyMorph.MorphProgress > 0.25f && bodyMorph.MorphProgress < 0.85f,
                    $"Expected mid-morph progress, got {bodyMorph.MorphProgress:F3}");
                bodyMorph.StepDeterministic(bodyMorph.DurationSeconds);
                Assert(!bodyMorph.IsMorphActive && whaleMat!.GetShaderParameter("morph_active").AsSingle() < 0.01f,
                    "InkWash inside-out body morph must settle cleanly!");

                bg._Process(1.2);
                Assert(bg.InkWashTheatreStage.IsMounted && bg.InkWashTheatreStage.ActivePropCount >= 12 && bg.InkWashTheatreStage.WaveRiderCount >= 16,
                    $"InkWash theatre stage must mount props & wave riders, got props={bg.InkWashTheatreStage.ActivePropCount}, riders={bg.InkWashTheatreStage.WaveRiderCount}");
                var bossInkProps = node.GetNodeOrNull<NInkWashBeastTheatreProps>(NInkWashBeastTheatreProps.NodeName);
                Assert(bossInkProps != null && bossInkProps.IsInkWashAuraActive,
                    "Boss must mount active NInkWashBeastTheatreProps while in InkWash Form!");
                var bossStarryAura = node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName);
                Assert(bossStarryAura == null || !bossStarryAura.IsStarryAuraActive,
                    "NStarryBeastAuraProps must deactivate while in InkWash Form!");

                // Verify style-matched wet-ink hurt splash runs safely without altering PaintStage or Block
                int stageBeforeHurt = iScribbles.PaintStage;
                int blockBeforeHurt = iBeast.Creature.Block;
                await iBeast.AfterCurrentHpChanged(iBeast.Creature, -12m);
                Assert(iScribbles.PaintStage == stageBeforeHurt && iBeast.Creature.Block == blockBeforeHurt,
                    "AfterCurrentHpChanged InkWash hurt VFX must never mutate PaintStage or Block!");

                // Move 1: INK_CALLIGRAPHY -> heavy 1-hit brush sweep + 1 Doodle in Discard + queues InkCalligraphyBlankCount BlankSpace -> transitions to WATERFALL_INK!
                ImaginationHits.Clear(); ImaginationHitTimes.Clear(); ImaginationHitClips.Clear(); ImaginationAttackCommands = 0;
                int hpBefore = p1.Creature.CurrentHp;
                int doodlesBeforeInk1 = p1.PlayerCombatState!.DiscardPile.Cards.OfType<ThingsDoodleCard>().Count();
                ActionClock = 0;
                await iBeast.NextMove.PerformMove(iTargets);
                iSm.OnMovePerformed(iBeast.NextMove);
                iBeast.RollMove(iTargets);
                Assert(ImaginationHitTimes.Count == 1 && ImaginationHitClips[0] == "brush_sweep",
                    $"INK_CALLIGRAPHY expected 1 brush_sweep hit, got {ImaginationHitTimes.Count} ({string.Join(",", ImaginationHitClips)})");
                Assert(p1.Creature.CurrentHp == hpBefore - InkWashImaginationForm.InkCalligraphyDamage,
                    $"INK_CALLIGRAPHY expected {InkWashImaginationForm.InkCalligraphyDamage} dmg, took {hpBefore - p1.Creature.CurrentHp}");
                Assert(p1.PlayerCombatState!.DiscardPile.Cards.OfType<ThingsDoodleCard>().Count() == doodlesBeforeInk1 + 1,
                    "INK_CALLIGRAPHY must add 1 ThingsDoodleCard to Discard!");
                Assert(iScribbles.GetPendingBlankSpaces(p1) == InkWashImaginationForm.InkCalligraphyBlankCount &&
                       iBeast.NextMove.Id == InkWashImaginationForm.WaterfallInkMoveId,
                    $"Expected {InkWashImaginationForm.InkCalligraphyBlankCount} pending BlankSpaces and next=WATERFALL_INK, got pending={iScribbles.GetPendingBlankSpaces(p1)}, next={iBeast.NextMove.Id}");

                // 10a. ThingsBlankSpace eligibility: skips plain Strikes/Defends/Bludgeon/Leap/Inflame, afflicts Bash+/ShrugItOff/IronWave/Impervious!
                var blankModel = ModelDb.Affliction<ThingsBlankSpace>();
                var plainStrike = iState.CreateCard<StrikeIronclad>(p1);
                var plainDefend = iState.CreateCard<DefendIronclad>(p1);
                var plainBludgeon = iState.CreateCard<Bludgeon>(p1);
                var plainLeap = iState.CreateCard<Leap>(p1);
                var nonStatInflame = iState.CreateCard<Inflame>(p1);
                Assert(!blankModel.CanAfflict(plainStrike), "ThingsBlankSpace must skip starter Strike!");
                Assert(!blankModel.CanAfflict(plainDefend), "ThingsBlankSpace must skip starter Defend!");
                Assert(!blankModel.CanAfflict(plainBludgeon), "ThingsBlankSpace must skip plain-damage-only Bludgeon!");
                Assert(!blankModel.CanAfflict(plainLeap), "ThingsBlankSpace must skip plain-block-only Leap!");
                Assert(!blankModel.CanAfflict(nonStatInflame), "ThingsBlankSpace must skip non-damage/non-block Power Inflame!");

                var pcs = p1.PlayerCombatState!;
                foreach (var hc in pcs.Hand.Cards.ToArray())
                    await CardPileCmd.Add(hc, PileType.Discard);

                var bashCard = iState.CreateCard<Bash>(p1);
                CardCmd.Upgrade(bashCard); // Bash+ deals 10 dmg + 3 Vulnerable
                var shrugCard = iState.CreateCard<ShrugItOff>(p1); // 8 Block + Draw 1
                var ironWaveCard = iState.CreateCard<IronWave>(p1); // 5 Dmg + 5 Block -> Attack priority!
                var imperviousCard = iState.CreateCard<Impervious>(p1); // 30 Block + Exhaust!
                var clashCard = iState.CreateCard<Clash>(p1);
                Assert(blankModel.CanAfflict(bashCard) && blankModel.CanAfflict(shrugCard) &&
                       blankModel.CanAfflict(ironWaveCard) && blankModel.CanAfflict(imperviousCard) &&
                       blankModel.CanAfflict(clashCard),
                    "ThingsBlankSpace must accept Attack/Defense cards with secondary effects!");

                // Put plainStrike, plainDefend, bashCard, shrugCard in Hand; pending BlankSpace = 2 -> ONLY bashCard & shrugCard get afflicted!
                await CardPileCmd.Add([plainStrike, plainDefend, bashCard, shrugCard], pcs.Hand, CardPilePosition.Bottom, null, true, true);
                await iScribbles.AfterPlayerTurnStartLate(Choice, p1);
                Assert(plainStrike.Affliction == null && plainDefend.Affliction == null,
                    "Turn-start BlankSpace must skip plain Strike & Defend in Hand!");
                Assert(bashCard.Affliction is ThingsBlankSpace { IsInitialized: true, Mode: BlankSpaceMode.PureAttack } &&
                       shrugCard.Affliction is ThingsBlankSpace { IsInitialized: true, Mode: BlankSpaceMode.PureDefense },
                    "Turn-start BlankSpace must afflict Bash+ (PureAttack) & ShrugItOff (PureDefense)!");

                // Live scaling check: +3 Strength must raise Bash+'s BlankSpace description 10 -> 13!
                await PowerCmd.Apply<StrengthPower>(Choice, p1.Creature, 3m, p1.Creature, null, silent: true);
                string bashDesc = bashCard.GetDescriptionForPile(PileType.Hand, iBeast.Creature);
                Assert(bashDesc.Contains("13"), $"Expected live Strength-scaled BlankSpace Bash+ desc to contain '13', got '{bashDesc}'");

                // Persistence across Turn End (BeforeFlush) and Hand -> Discard -> Hand!
                int bossBlockBeforeFlush = iBeast.Creature.Block;
                await iScribbles.BeforeFlush(Choice, p1);
                Assert(iBeast.Creature.Block == bossBlockBeforeFlush &&
                       bashCard.Affliction is ThingsBlankSpace { IsInitialized: true } &&
                       shrugCard.Affliction is ThingsBlankSpace { IsInitialized: true },
                    "Turn End must NOT harvest or clear ThingsBlankSpace!");
                await CardPileCmd.Add(shrugCard, PileType.Discard);
                Assert(shrugCard.Affliction is ThingsBlankSpace { IsInitialized: true },
                    "Discarding a Blank-Spaced card must preserve ThingsBlankSpace across turns until played once!");
                await CardPileCmd.Add(shrugCard, PileType.Hand);

                // Play Blank-Spaced Bash+: deals exact 13 pure damage, ZERO Vulnerable, AND clears ThingsBlankSpace!
                pcs.Energy = 10;
                var res2 = new ResourceInfo { EnergySpent = 2, EnergyValue = 2, StarsSpent = 0, StarValue = 0 };
                var res1 = new ResourceInfo { EnergySpent = 1, EnergyValue = 1, StarsSpent = 0, StarValue = 0 };
                int bossHp0 = iBeast.Creature.CurrentHp;
                await bashCard.OnPlayWrapper(Choice, iBeast.Creature, isAutoPlay: false, res2, skipCardPileVisuals: true);
                Assert(bossHp0 - iBeast.Creature.CurrentHp == 13 && iBeast.Creature.GetPower<VulnerablePower>() == null,
                    $"Blank-Spaced Bash+ must deal exact 13 dmg with ZERO Vulnerable, got dmg={bossHp0 - iBeast.Creature.CurrentHp}, vuln={iBeast.Creature.GetPowerAmount<VulnerablePower>()}");
                Assert(bashCard.Affliction == null, "Playing a Blank-Spaced card once must immediately clear ThingsBlankSpace!");

                // Playing restored Bash+ a 2nd time restores native Vulnerable!
                await CardPileCmd.Add(bashCard, PileType.Hand);
                await bashCard.OnPlayWrapper(Choice, iBeast.Creature, isAutoPlay: false, res2, skipCardPileVisuals: true);
                Assert(iBeast.Creature.GetPowerAmount<VulnerablePower>() >= 2,
                    $"Restored Bash+ on 2nd play must apply Vulnerable again, got {iBeast.Creature.GetPowerAmount<VulnerablePower>()}");

                // Play Blank-Spaced ShrugItOff: grants exact 8 Block, ZERO draw, and clears ThingsBlankSpace!
                await CardPileCmd.Add(iState.CreateCard<StrikeIronclad>(p1), PileType.Draw);
                int pBlock0 = p1.Creature.Block;
                int handCountBeforeShrug = pcs.Hand.Cards.Count;
                await shrugCard.OnPlayWrapper(Choice, null, isAutoPlay: false, res1, skipCardPileVisuals: true);
                Assert(p1.Creature.Block == pBlock0 + 8 && pcs.Hand.Cards.Count == handCountBeforeShrug - 1 && shrugCard.Affliction == null,
                    $"Blank-Spaced ShrugItOff must grant pure 8 Block with ZERO draw & clear affliction (blockDelta={p1.Creature.Block - pBlock0}, handDelta={pcs.Hand.Cards.Count - handCountBeforeShrug})");

                // Hybrid IronWave -> PureAttack ONLY (deals damage, ZERO Block!)
                await CardPileCmd.Add(ironWaveCard, PileType.Hand);
                var iwAff = (await CardCmd.Afflict<ThingsBlankSpace>(ironWaveCard, 1m))!;
                iwAff.InitializeBlankSpace(ironWaveCard);
                Assert(iwAff.Mode == BlankSpaceMode.PureAttack, "Hybrid IronWave must map to PureAttack!");
                int pBlockIw0 = p1.Creature.Block;
                int bossHpIw0 = iBeast.Creature.CurrentHp;
                await ironWaveCard.OnPlayWrapper(Choice, iBeast.Creature, isAutoPlay: false, res1, skipCardPileVisuals: true);
                Assert(iBeast.Creature.CurrentHp < bossHpIw0 && p1.Creature.Block == pBlockIw0 && ironWaveCard.Affliction == null,
                    "Blank-Spaced IronWave must deal pure damage with ZERO Block and clear itself!");

                // Exhaust Suppression on Impervious: suppresses CardKeyword.Exhaust while afflicted, goes to Discard on play, restores Exhaust after!
                await CardPileCmd.Add(imperviousCard, PileType.Hand);
                Assert(imperviousCard.Keywords.Contains(CardKeyword.Exhaust), "Impervious must start with Exhaust keyword!");
                var impAff = (await CardCmd.Afflict<ThingsBlankSpace>(imperviousCard, 1m))!;
                impAff.InitializeBlankSpace(imperviousCard);
                Assert(!imperviousCard.Keywords.Contains(CardKeyword.Exhaust),
                    "ThingsBlankSpace must suppress CardKeyword.Exhaust dynamically while afflicted!");
                int exhaustImpBefore = pcs.ExhaustPile.Cards.Count;
                int pBlockImp0 = p1.Creature.Block;
                await imperviousCard.OnPlayWrapper(Choice, null, isAutoPlay: false, res2, skipCardPileVisuals: true);
                Assert(p1.Creature.Block == pBlockImp0 + 30 &&
                       pcs.ExhaustPile.Cards.Count == exhaustImpBefore &&
                       pcs.DiscardPile.Cards.Contains(imperviousCard) &&
                       imperviousCard.Affliction == null &&
                       imperviousCard.Keywords.Contains(CardKeyword.Exhaust),
                    "Blank-Spaced Impervious must grant 30 Block, go to Discard (NOT Exhaust!), clear affliction, and restore Exhaust!");

                // Conditional playability card (Clash with Defend in Hand) stays playable while Blank-Spaced!
                await CardPileCmd.Add(clashCard, PileType.Hand);
                var clashBlank = (await CardCmd.Afflict<ThingsBlankSpace>(clashCard, 1m))!;
                clashBlank.InitializeBlankSpace(clashCard);
                Assert(clashCard.CanPlay(out _, out _), "Blank-Spaced Clash must be playable even with Skill (Defend) in Hand!");

                // Move 2: WATERFALL_INK -> heavy waterfall attack + Block + Strength (0 BlankSpace) MUST execute BEFORE capillary radial wave & reverse morph out of InkWash!
                if (p1.Creature.Block > 0)
                    await CreatureCmd.LoseBlock(Choice, p1.Creature, p1.Creature.Block, null);
                int hpBefore2 = p1.Creature.CurrentHp;
                int blockBefore2 = iBeast.Creature.Block;
                int strBefore2 = iBeast.Creature.GetPowerAmount<StrengthPower>();
                ActionClock = 0;
                await iBeast.NextMove.PerformMove(iTargets);
                iSm.OnMovePerformed(iBeast.NextMove);
                iBeast.RollMove(iTargets);
                Assert(hpBefore2 - p1.Creature.CurrentHp == InkWashImaginationForm.WaterfallInkDamage + strBefore2 &&
                       iBeast.Creature.Block == blockBefore2 + InkWashImaginationForm.WaterfallInkBlock &&
                       iBeast.Creature.GetPowerAmount<StrengthPower>() == strBefore2 + InkWashImaginationForm.CloudBlankStrength &&
                       iScribbles.GetPendingBlankSpaces(p1) == 0,
                    $"WATERFALL_INK expected {InkWashImaginationForm.WaterfallInkDamage + strBefore2} dmg, +{InkWashImaginationForm.WaterfallInkBlock} Blk, +{InkWashImaginationForm.CloudBlankStrength} Str, and 0 pending BlankSpace on morph out; got dmg={hpBefore2 - p1.Creature.CurrentHp}, blk={iBeast.Creature.Block - blockBefore2}, str={iBeast.Creature.GetPowerAmount<StrengthPower>() - strBefore2}, pending={iScribbles.GetPendingBlankSpaces(p1)}");
                Assert(iBeast.ActiveFormId != InkWashImaginationForm.InkWashFormId &&
                       bg.StyleWaveActive && bg.ActiveImaginationStyleId == iBeast.ActiveFormId,
                    $"WATERFALL_INK must switch out of InkWash via radial wave after attack & buffs land, got form={iBeast.ActiveFormId}");
                Assert(bodyMorph.IsMorphActive &&
                       ImaginationCorridorStyleSpec.IsInkWashMotionMode(whaleMat!.GetShaderParameter("prev_motion_mode").AsSingle()) &&
                       !ImaginationCorridorStyleSpec.IsInkWashMotionMode(whaleMat!.GetShaderParameter("style_motion_mode").AsSingle()),
                    "WATERFALL_INK must drive reverse inside-out body morph out of InkWash!");
                bodyMorph.StepDeterministic(bodyMorph.DurationSeconds);
                bool switchedInkToAscii = iBeast.ActiveFormId == AsciiImaginationForm.AsciiFormId;
                Assert(clashCard.Affliction is not ThingsBlankSpace && (switchedInkToAscii || clashCard.Affliction == null),
                    $"Form-switch handoff out of InkWash must gently clear surviving ThingsBlankSpace on Clash! Got {clashCard.Affliction?.GetType().Name ?? "null"} in form {iBeast.ActiveFormId}");

                // 10b. Boss death safety: clears surviving ThingsBlankSpace on Clash!
                await iBeast.SwitchToFormAsync(InkWashImaginationForm.InkWashFormId, triggerRadialWave: false);
                var bystander = iState.CreateCreature(ModelDb.Monster<ThingsLanternFish>().ToMutable(), CombatSide.Enemy, null);
                iState.AddCreature(bystander);
                var deathBlank = (await CardCmd.Afflict<ThingsBlankSpace>(clashCard, 1m))!;
                deathBlank.InitializeBlankSpace(clashCard);
                Assert(clashCard.Affliction is ThingsBlankSpace, "Clash should hold ThingsBlankSpace before Boss death");
                await CreatureCmd.Kill(iBeast.Creature);
                Assert(clashCard.Affliction == null, "Killing Beast of Imagination must clear all surviving ThingsBlankSpace cards!");

                ActionRoom = null;
                nodes.Clear();
                node.QueueFree();
                ActionSprites = [];
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;
                DeactivateSyntheticCombat();
                results.Add(new { inkWashForm = "PASS" });
            }

            // 11. Frutiger Aero Form (【Frutiger Aero 生态水光形态】) End-to-End Gameplay, Native 'aero' Spine Skin, Living Glass Stage, ThingsPurityPower (-1 -> -3 Turn End) & Strict One-Time Retirement Suite!
            {
                var (aState, aBeast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-aero-e2e", forcedOpeningFormId: InkWashImaginationForm.InkWashFormId);
                var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, aBeast.Creature);
                var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
                node.Position = new Vector2(1290f, 770f);
                ActionRoom = null;
                nodes.Add(node);
                room.AddChild(node);
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;

                var sprite = visuals.GetNode<Node2D>("Visuals");
                sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                ActionSprites = [sprite];
                var animator = aBeast.GenerateAnimator(new MegaSprite(sprite));
                typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(node, animator);

                bg.RefreshBindingsAndApply();
                await aBeast.BeforeCombatStart();
                var aScribbles = aBeast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
                var p1 = aState.Players[0];
                var aSm = aBeast.MoveStateMachine!;
                var aTargets = aState.PlayerCreatures.ToArray();
                var aeroForm = aBeast.RegisteredForms.First(f => f.FormId == AeroImaginationForm.AeroFormId);
                Assert(!aBeast.HasVisitedForm(AeroImaginationForm.AeroFormId) &&
                       aeroForm.CanEnterForm(aBeast) &&
                       !aeroForm.IsRetiredForCombat(aBeast),
                    "Aero form must be unvisited, eligible, and not retired before Boss enters Aero!");

                // Switch live Boss directly into Frutiger Aero Form with radial bubble-refraction wave!
                bool switched = await aBeast.SwitchToFormAsync(
                    AeroImaginationForm.AeroFormId,
                    triggerRadialWave: true,
                    forceImmediateMove: true,
                    waveDurationSeconds: 1.0f);
                Assert(switched &&
                       aBeast.ActiveFormId == AeroImaginationForm.AeroFormId &&
                       aBeast.NextMove.Id == AeroImaginationForm.AquaRippleMoveId,
                    $"SwitchToFormAsync(aero) failed! Active={aBeast.ActiveFormId}, Next={aBeast.NextMove.Id}");

                var rawSkel = sprite.Call("get_skeleton").AsGodotObject();
                var rawSkin = rawSkel?.Call("get_skin").AsGodotObject();
                string activeSkinName = rawSkin?.Call("get_name").AsString() ?? string.Empty;
                Assert(activeSkinName == "aero",
                    $"Expected native Spine skin 'aero', got '{activeSkinName}'");

                var whaleMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;
                Assert(whaleMat != null && ImaginationCorridorStyleSpec.IsAeroMotionMode(whaleMat.GetShaderParameter("style_motion_mode").AsSingle()),
                    $"Expected style_motion_mode == 4.0 on whale shader, got {whaleMat?.GetShaderParameter("style_motion_mode").AsSingle()}");
                var corridorMat = GetCorridorInteriorMaterial(bg, "AeroForm");
                Assert(ImaginationCorridorStyleSpec.IsAeroMotionMode(corridorMat.GetShaderParameter("style_motion_mode").AsSingle()),
                    $"Expected style_motion_mode == 4.0 on corridor shader, got {corridorMat.GetShaderParameter("style_motion_mode").AsSingle()}");

                var bodyMorph = node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName);
                Assert(bodyMorph != null && bodyMorph.IsMorphActive,
                    "Radial form switch to Aero must start inside-out NImaginationBeastFormMorph!");
                bodyMorph!.SetProcess(false);
                bodyMorph.StepDeterministic(bodyMorph.DurationSeconds * 0.45f);
                Assert(bodyMorph.IsMorphActive && bodyMorph.MorphProgress > 0.25f && bodyMorph.MorphProgress < 0.75f,
                    $"Expected mid-morph progress for Aero, got {bodyMorph.MorphProgress:F3}");
                bodyMorph.StepDeterministic(bodyMorph.DurationSeconds);
                Assert(!bodyMorph.IsMorphActive && whaleMat!.GetShaderParameter("morph_active").AsSingle() < 0.01f,
                    "Aero inside-out body morph must settle cleanly!");

                bg._Process(1.2);
                Assert(bg.AeroTheatreStage.IsMounted && bg.AeroTheatreStage.ActivePropCount >= 12 && bg.AeroTheatreStage.WaveRiderCount >= 16,
                    $"AeroTheatreStage must mount props & wave riders, got props={bg.AeroTheatreStage.ActivePropCount}, riders={bg.AeroTheatreStage.WaveRiderCount}");
                var bossAeroProps = node.GetNodeOrNull<NAeroBeastTheatreProps>(NAeroBeastTheatreProps.NodeName);
                Assert(bossAeroProps != null && bossAeroProps.IsAeroAuraActive,
                    "Boss must mount active NAeroBeastTheatreProps while in Aero Form!");
                var bossStarryAura = node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName);
                Assert(bossStarryAura == null || !bossStarryAura.IsStarryAuraActive,
                    "NStarryBeastAuraProps must deactivate while in Aero Form!");

                // Verify Aero hurt bubble splash runs safely without altering PaintStage or Block
                int stageBeforeHurt = aScribbles.PaintStage;
                int blockBeforeHurt = aBeast.Creature.Block;
                await aBeast.AfterCurrentHpChanged(aBeast.Creature, -14m);
                Assert(aScribbles.PaintStage == stageBeforeHurt && aBeast.Creature.Block == blockBeforeHurt,
                    "AfterCurrentHpChanged Aero hurt VFX must never mutate PaintStage or Block!");

                // Move 1: AQUA_RIPPLE -> 3-hit attack (impasto_tide) + grants permanent ThingsPurityPower + 1 Doodle in Discard + zero hand afflictions!
                var pcs = p1.PlayerCombatState!;
                foreach (var hc in pcs.Hand.Cards.ToArray())
                    await CardPileCmd.Add(hc, PileType.Discard);
                var cleanStrike = aState.CreateCard<StrikeIronclad>(p1);
                var cleanDefend = aState.CreateCard<DefendIronclad>(p1);
                await CardPileCmd.Add([cleanStrike, cleanDefend], pcs.Hand, CardPilePosition.Bottom, null, true, true);

                ImaginationHits.Clear(); ImaginationHitTimes.Clear(); ImaginationHitClips.Clear(); ImaginationAttackCommands = 0;
                int hpBefore = p1.Creature.CurrentHp;
                int doodlesBeforeAero1 = pcs.DiscardPile.Cards.Count(c => c is ThingsDoodleCard);
                ActionClock = 0;
                await aBeast.NextMove.PerformMove(aTargets);
                aSm.OnMovePerformed(aBeast.NextMove);
                aBeast.RollMove(aTargets);
                int aquaHits = ThingsImaginationBeast.ImpastoTideContacts.Length;
                Assert(ImaginationHitTimes.Count == aquaHits && ImaginationHitClips.All(c => c == "impasto_tide"),
                    $"AQUA_RIPPLE expected {aquaHits} impasto_tide hits, got {ImaginationHitTimes.Count} ({string.Join(",", ImaginationHitClips)})");
                Assert(p1.Creature.CurrentHp == hpBefore - AeroImaginationForm.AquaRippleDamage * aquaHits,
                    $"AQUA_RIPPLE expected {AeroImaginationForm.AquaRippleDamage * aquaHits} dmg, took {hpBefore - p1.Creature.CurrentHp}");
                Assert(pcs.DiscardPile.Cards.Count(c => c is ThingsDoodleCard) == doodlesBeforeAero1 + 1,
                    "AQUA_RIPPLE must add 1 ThingsDoodleCard to Discard!");
                Assert(aBeast.Creature.HasPower<ThingsPurityPower>(),
                    "AQUA_RIPPLE must bestow permanent ThingsPurityPower onto the Boss!");
                Assert(!aeroForm.CanEnterForm(aBeast) && aeroForm.IsRetiredForCombat(aBeast),
                    "Once Aero has been entered / Purity granted, Aero must retire for the rest of combat!");
                var aeroHoverTipIds = aScribbles.HoverTips.Select(t => t.Id).ToHashSet();
                Assert(aeroHoverTipIds.Contains(HoverTipFactory.FromPower<ThingsPurityPower>().Id) &&
                       !aeroHoverTipIds.Contains(HoverTipFactory.FromPower<VigorPower>().Id),
                    "Aero FlowingScribbles HoverTips must include ThingsPurityPower and must NOT include VigorPower!");
                Assert(aBeast.NextMove.Id == AeroImaginationForm.BubbleCascadeMoveId,
                    $"Expected next move BUBBLE_CASCADE, got {aBeast.NextMove.Id}");
                await aScribbles.AfterPlayerTurnStartLate(Choice, p1);
                Assert(cleanStrike.Affliction == null && cleanDefend.Affliction == null,
                    "Frutiger Aero form must NOT afflict player hand cards!");

                // 11a. ThingsPurityPower strict turn-end -1 -> -3 acceleration suite!
                await PowerCmd.Apply<VulnerablePower>(Choice, aBeast.Creature, 5m, p1.Creature, null, silent: true);
                await PowerCmd.Apply<WeakPower>(Choice, aBeast.Creature, 2m, p1.Creature, null, silent: true);
                await PowerCmd.Apply<DebilitatePower>(Choice, aBeast.Creature, 4m, p1.Creature, null, silent: true);
                await PowerCmd.Apply<IntangiblePower>(Choice, aBeast.Creature, 4m, aBeast.Creature, null, silent: true);
                await PowerCmd.Apply<PoisonPower>(Choice, aBeast.Creature, 6m, p1.Creature, null, silent: true);
                await PowerCmd.Apply<ArtifactPower>(Choice, aBeast.Creature, 3m, aBeast.Creature, null, silent: true);

                // Ensure duration powers tick on this Enemy Turn End
                aBeast.Creature.GetPower<VulnerablePower>()!.SkipNextDurationTick = false;
                aBeast.Creature.GetPower<WeakPower>()!.SkipNextDurationTick = false;

                // Poison ticks at Enemy Turn Start (AfterSideTurnStart), NOT Turn End -> MUST remain strictly -1 (6 -> 5)!
                await aBeast.Creature.GetPower<PoisonPower>()!.AfterSideTurnStart(CombatSide.Enemy, [aBeast.Creature], aState);
                Assert(aBeast.Creature.GetPowerAmount<PoisonPower>() == 5,
                    $"Poison ticks at turn start and must NOT be accelerated by ThingsPurityPower (expected 5, got {aBeast.Creature.GetPowerAmount<PoisonPower>()})!");

                // Mid-turn Artifact consumption (outside Turn End) -> MUST remain strictly -1 (3 -> 2)!
                await PowerCmd.Apply<FrailPower>(Choice, aBeast.Creature, 2m, p1.Creature, null, silent: true);
                Assert(aBeast.Creature.GetPowerAmount<ArtifactPower>() == 2 && !aBeast.Creature.HasPower<FrailPower>(),
                    $"Mid-turn Artifact consumption must remain strictly -1 (expected 2, got {aBeast.Creature.GetPowerAmount<ArtifactPower>()})!");
                await PowerCmd.Remove<ArtifactPower>(aBeast.Creature);

                // Player-sourced -1 Strength reduction mid-turn (applier != null, outside turn end) -> stays strictly -1!
                await PowerCmd.Apply<StrengthPower>(Choice, aBeast.Creature, 4m, aBeast.Creature, null, silent: true);
                await PowerCmd.Apply<StrengthPower>(Choice, aBeast.Creature, -1m, p1.Creature, null, silent: true);
                Assert(aBeast.Creature.GetPowerAmount<StrengthPower>() == 3,
                    $"Player-sourced -1 Strength must stay strictly -1 (expected 3, got {aBeast.Creature.GetPowerAmount<StrengthPower>()})!");

                // Fire genuine Enemy Turn End hooks (BeforeSideTurnEnd + AfterSideTurnEnd) -> all turn-end -1 powers tick by -3!
                await MegaCrit.Sts2.Core.Hooks.Hook.BeforeSideTurnEnd(aState, CombatSide.Enemy, [aBeast.Creature]);
                await MegaCrit.Sts2.Core.Hooks.Hook.AfterSideTurnEnd(aState, CombatSide.Enemy, [aBeast.Creature]);
                Assert(!ThingsPurityPower.IsInTurnEndHook,
                    "Turn-end scope depth must cleanly return to 0 after AfterSideTurnEnd completes!");
                Assert(aBeast.Creature.GetPowerAmount<VulnerablePower>() == 2,
                    $"Vulnerable(5) must tick down by -3 -> 2 under ThingsPurityPower, got {aBeast.Creature.GetPowerAmount<VulnerablePower>()}!");
                Assert(!aBeast.Creature.HasPower<WeakPower>(),
                    $"Weak(2) must clamp to 0 and cleanly remove under ThingsPurityPower, got {aBeast.Creature.GetPowerAmount<WeakPower>()}!");
                Assert(aBeast.Creature.GetPowerAmount<DebilitatePower>() == 1,
                    $"Debilitate(4) must tick down by -3 -> 1 under ThingsPurityPower, got {aBeast.Creature.GetPowerAmount<DebilitatePower>()}!");
                Assert(aBeast.Creature.GetPowerAmount<IntangiblePower>() == 1,
                    $"Intangible(4) turn-end buff must also tick down by -3 -> 1 under ThingsPurityPower, got {aBeast.Creature.GetPowerAmount<IntangiblePower>()}!");
                Assert(aBeast.Creature.GetPowerAmount<PoisonPower>() == 5,
                    $"Poison(5) must remain untouched at turn end (expected 5, got {aBeast.Creature.GetPowerAmount<PoisonPower>()})!");
                Assert(aBeast.Creature.HasPower<ThingsPurityPower>(),
                    "ThingsPurityPower is permanent and must NOT tick down or remove itself at turn end!");

                // Verify ThingsDoodleCard held at Turn End during Aero grants Boss +DoodleSelfBlock in AfterPlayerTurnStartLate (NO ThingsScribbled leak!).
                var aeroDoodle = aState.CreateCard<ThingsDoodleCard>(p1);
                await CardPileCmd.Add(aeroDoodle, PileType.Hand);
                int pendingScribbleBeforeAeroDoodle = aScribbles.GetPendingScribbles(p1);
                await (Task)typeof(ThingsDoodleCard).GetMethod("OnTurnEndInHand", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(aeroDoodle, [Choice])!;
                Assert(aScribbles.GetPendingScribbles(p1) == pendingScribbleBeforeAeroDoodle,
                    "ThingsDoodleCard held during Aero must NEVER queue ThingsScribbled!");
                int bossBlkBeforeAeroDoodle = aBeast.Creature.Block;
                await aScribbles.AfterPlayerTurnStartLate(Choice, p1);
                Assert(aBeast.Creature.Block == bossBlkBeforeAeroDoodle + ThingsFlowingScribblesPower.DoodleSelfBlock,
                    $"Aero Doodle turn-end must grant Boss +{ThingsFlowingScribblesPower.DoodleSelfBlock} Block at turn start, got +{aBeast.Creature.Block - bossBlkBeforeAeroDoodle}");
                Assert(cleanStrike.Affliction == null && cleanDefend.Affliction == null,
                    "Aero Doodle turn-end must NOT afflict player hand cards!");
                await CardPileCmd.Add(aeroDoodle, PileType.Discard);

                // Move 2: BUBBLE_CASCADE -> heavy single hit + Block + Strength MUST land BEFORE radial wave switches out of Aero!
                int hpBeforeA2 = p1.Creature.CurrentHp;
                int blkBeforeA2 = aBeast.Creature.Block;
                int strBeforeA2 = aBeast.Creature.GetPowerAmount<StrengthPower>();
                ActionClock = 0;
                await aBeast.NextMove.PerformMove(aTargets);
                aSm.OnMovePerformed(aBeast.NextMove);
                aBeast.RollMove(aTargets);
                Assert(hpBeforeA2 - p1.Creature.CurrentHp == AeroImaginationForm.BubbleCascadeDamage + strBeforeA2,
                    $"BUBBLE_CASCADE must land {AeroImaginationForm.BubbleCascadeDamage + strBeforeA2} dmg before morphing out, dealt {hpBeforeA2 - p1.Creature.CurrentHp}");
                Assert(aBeast.Creature.Block - blkBeforeA2 == AeroImaginationForm.BubbleCascadeBlock,
                    $"BUBBLE_CASCADE must grant +{AeroImaginationForm.BubbleCascadeBlock} Block before morphing out, gained {aBeast.Creature.Block - blkBeforeA2}");
                Assert(aBeast.Creature.GetPowerAmount<StrengthPower>() == strBeforeA2 + AeroImaginationForm.GlassAuroraStrength,
                    $"BUBBLE_CASCADE must grant +{AeroImaginationForm.GlassAuroraStrength} Strength before morphing out, gained {aBeast.Creature.GetPowerAmount<StrengthPower>() - strBeforeA2}");
                Assert(aBeast.Creature.HasPower<ThingsPurityPower>(),
                    "ThingsPurityPower must remain active after BUBBLE_CASCADE!");
                Assert(aBeast.ActiveFormId != AeroImaginationForm.AeroFormId &&
                       bg.StyleWaveActive && bg.ActiveImaginationStyleId == aBeast.ActiveFormId,
                    $"BUBBLE_CASCADE must switch out of Aero via radial wave, got form={aBeast.ActiveFormId}");
                Assert(bodyMorph.IsMorphActive &&
                       ImaginationCorridorStyleSpec.IsAeroMotionMode(whaleMat!.GetShaderParameter("prev_motion_mode").AsSingle()) &&
                       !ImaginationCorridorStyleSpec.IsAeroMotionMode(whaleMat!.GetShaderParameter("style_motion_mode").AsSingle()),
                    "BUBBLE_CASCADE must drive reverse inside-out body morph out of Aero!");
                bodyMorph.StepDeterministic(bodyMorph.DurationSeconds);

                // 11b. Strict One-Time Aero Retirement Verification: once entered / Purity granted, Aero permanently retires across 3 full 7-form rounds (21 switches)!
                Assert(!aeroForm.CanEnterForm(aBeast) && aeroForm.IsRetiredForCombat(aBeast),
                    "Aero form must remain permanently retired in GrabBag once entered / Boss holds ThingsPurityPower!");
                string prevRotatedForm = aBeast.ActiveFormId;
                Assert(prevRotatedForm != AeroImaginationForm.AeroFormId,
                    $"Post-BUBBLE_CASCADE active form must not be retired Aero, got {prevRotatedForm}");
                var seenPostAeroForms = new HashSet<string>(StringComparer.Ordinal) { prevRotatedForm };
                for (int sw = 0; sw < 21; sw++)
                {
                    int safety = 0;
                    string startForm = aBeast.ActiveFormId;
                    while (aBeast.ActiveFormId == startForm && safety++ < 6)
                    {
                        aSm.OnMovePerformed(aBeast.NextMove);
                        aBeast.RollMove(aTargets);
                    }
                    Assert(aBeast.ActiveFormId != prevRotatedForm,
                        $"Switch #{sw + 1}: Form rotation repeated '{prevRotatedForm}' back-to-back!");
                    Assert(aBeast.ActiveFormId != AeroImaginationForm.AeroFormId,
                        $"Switch #{sw + 1}: GrabBag rotation must NEVER revisit one-time retired Aero form!");
                    seenPostAeroForms.Add(aBeast.ActiveFormId);
                    prevRotatedForm = aBeast.ActiveFormId;
                }
                Assert(seenPostAeroForms.Count == 7 &&
                       !seenPostAeroForms.Contains(AeroImaginationForm.AeroFormId) &&
                       seenPostAeroForms.Contains(StarryNightImaginationForm.StarryNightFormId) &&
                       seenPostAeroForms.Contains(CollageImaginationForm.CollageFormId) &&
                       seenPostAeroForms.Contains(PicassoImaginationForm.PicassoFormId) &&
                       seenPostAeroForms.Contains(InkWashImaginationForm.InkWashFormId) &&
                       seenPostAeroForms.Contains(MaximalistImaginationForm.MaximalistFormId) &&
                       seenPostAeroForms.Contains(AsciiImaginationForm.AsciiFormId) &&
                       seenPostAeroForms.Contains(RealismImaginationForm.RealismFormId),
                    $"21 post-Aero switches must cleanly rotate across all 7 remaining forms without ever revisiting Aero, got [{string.Join(", ", seenPostAeroForms)}]!");
                Assert(aBeast.Creature.HasPower<ThingsPurityPower>(),
                    "Permanent ThingsPurityPower must remain active throughout all post-Aero rotations!");

                ActionRoom = null;
                nodes.Clear();
                node.QueueFree();
                ActionSprites = [];
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;
                DeactivateSyntheticCombat();
                results.Add(new { aeroForm = "PASS" });
            }

            // 12. Maximalist Form (【极繁主义形态】) End-to-End Gameplay, Native 'maximalist' Spine Skin, Wunderkammer Cathedral Stage,
            //     ThingsMaximalismPower (Dynamic Attack & Move-Block Scaling + Debuff Feeding + Purity Synergy) & Kaleidoscope Morph Suite!
            {
                var (mState, mBeast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-maximalist-e2e", forcedOpeningFormId: AeroImaginationForm.AeroFormId);
                var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, mBeast.Creature);
                var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
                node.Position = new Vector2(1290f, 770f);
                ActionRoom = null;
                nodes.Add(node);
                room.AddChild(node);
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;

                var sprite = visuals.GetNode<Node2D>("Visuals");
                sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                ActionSprites = [sprite];
                var animator = mBeast.GenerateAnimator(new MegaSprite(sprite));
                typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(node, animator);

                bg.RefreshBindingsAndApply();
                await mBeast.BeforeCombatStart();
                var mScribbles = mBeast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
                var p1 = mState.Players[0];
                var mSm = mBeast.MoveStateMachine!;
                var mTargets = mState.PlayerCreatures.ToArray();
                var maxForm = mBeast.RegisteredForms.First(f => f.FormId == MaximalistImaginationForm.MaximalistFormId);
                Assert(maxForm.CanEnterForm(mBeast), "Maximalist form must be eligible in rotation!");

                // Switch live Boss directly into Maximalist Form with inside-out kaleidoscope wave!
                bool switched = await mBeast.SwitchToFormAsync(
                    MaximalistImaginationForm.MaximalistFormId,
                    triggerRadialWave: true,
                    forceImmediateMove: true,
                    waveDurationSeconds: 1.0f);
                Assert(switched &&
                       mBeast.ActiveFormId == MaximalistImaginationForm.MaximalistFormId &&
                       mBeast.NextMove.Id == MaximalistImaginationForm.GildedMenagerieMoveId,
                    $"SwitchToFormAsync(maximalist) failed! Active={mBeast.ActiveFormId}, Next={mBeast.NextMove.Id}");

                var rawSkel = sprite.Call("get_skeleton").AsGodotObject();
                var rawSkin = rawSkel?.Call("get_skin").AsGodotObject();
                string activeSkinName = rawSkin?.Call("get_name").AsString() ?? string.Empty;
                Assert(activeSkinName == "maximalist",
                    $"Expected native Spine skin 'maximalist', got '{activeSkinName}'");

                var whaleMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;
                Assert(whaleMat != null && ImaginationCorridorStyleSpec.IsMaximalistMotionMode(whaleMat.GetShaderParameter("style_motion_mode").AsSingle()),
                    $"Expected style_motion_mode == 5.0 on whale shader, got {whaleMat?.GetShaderParameter("style_motion_mode").AsSingle()}");
                var corridorMat = GetCorridorInteriorMaterial(bg, "MaximalistForm");
                Assert(ImaginationCorridorStyleSpec.IsMaximalistMotionMode(corridorMat.GetShaderParameter("style_motion_mode").AsSingle()),
                    $"Expected style_motion_mode == 5.0 on corridor shader, got {corridorMat.GetShaderParameter("style_motion_mode").AsSingle()}");

                var bodyMorph = node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName);
                Assert(bodyMorph != null && bodyMorph.IsMorphActive,
                    "Radial form switch to Maximalist must start inside-out NImaginationBeastFormMorph!");
                bodyMorph!.SetProcess(false);
                bodyMorph.StepDeterministic(bodyMorph.DurationSeconds * 0.45f);
                Assert(bodyMorph.IsMorphActive && bodyMorph.MorphProgress > 0.25f && bodyMorph.MorphProgress < 0.75f,
                    $"Expected mid-morph progress for Maximalist, got {bodyMorph.MorphProgress:F3}");
                bodyMorph.StepDeterministic(bodyMorph.DurationSeconds);
                Assert(!bodyMorph.IsMorphActive && whaleMat!.GetShaderParameter("morph_active").AsSingle() < 0.01f,
                    "Maximalist inside-out body morph must settle cleanly!");

                bg._Process(1.2);
                Assert(bg.MaximalistTheatreStage.IsMounted && bg.MaximalistTheatreStage.ActivePropCount >= 12 && bg.MaximalistTheatreStage.WaveRiderCount >= 20,
                    $"MaximalistTheatreStage must mount props & wave riders, got props={bg.MaximalistTheatreStage.ActivePropCount}, riders={bg.MaximalistTheatreStage.WaveRiderCount}");
                var bossMaxProps = node.GetNodeOrNull<NMaximalistBeastTheatreProps>(NMaximalistBeastTheatreProps.NodeName);
                Assert(bossMaxProps != null && bossMaxProps.IsMaximalistAuraActive,
                    "Boss must mount active NMaximalistBeastTheatreProps while in Maximalist Form!");
                var bossStarryAura = node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName);
                Assert(bossStarryAura == null || !bossStarryAura.IsStarryAuraActive,
                    "NStarryBeastAuraProps must deactivate while in Maximalist Form!");

                // Verify Maximalist hurt jewel shatter runs safely without altering PaintStage or Block
                int stageBeforeHurt = mScribbles.PaintStage;
                int blockBeforeHurt = mBeast.Creature.Block;
                await mBeast.AfterCurrentHpChanged(mBeast.Creature, -14m);
                Assert(mScribbles.PaintStage == stageBeforeHurt && mBeast.Creature.Block == blockBeforeHurt,
                    "AfterCurrentHpChanged Maximalist hurt VFX must never mutate PaintStage or Block!");

                static int ExpectedNativeScaledAmount<TPower>(Creature creature, int baseAmount) where TPower : PowerModel
                {
                    PowerModel canonical = ModelDb.Power<TPower>();
                    ICombatState? cs = creature.CombatState;
                    if (cs != null && cs.Players.Count > 1 && canonical.ShouldScaleInMultiplayer)
                    {
                        return (int)canonical.GetScaledAmountForMultiplayer(cs, creature, baseAmount, creature, null);
                    }
                    return baseAmount;
                }

                static (string Slot1, string Slot2, string Slot3) AssertMaximalistCuriositySlots(Creature creature, string context)
                {
                    int expectedEnrage = ExpectedNativeScaledAmount<EnragePower>(creature, MaximalistImaginationForm.CuriosityEnrage);
                    int expectedCurlUp = ExpectedNativeScaledAmount<CurlUpPower>(creature, MaximalistImaginationForm.CuriosityCurlUp);
                    int expectedSkittish = ExpectedNativeScaledAmount<SkittishPower>(creature, MaximalistImaginationForm.CuriositySkittish);
                    int enrage = creature.GetPowerAmount<EnragePower>();
                    int curlUp = creature.GetPowerAmount<CurlUpPower>();
                    int skittish = creature.GetPowerAmount<SkittishPower>();
                    int s1Present = (creature.HasPower<EnragePower>() ? 1 : 0)
                        + (creature.HasPower<CurlUpPower>() ? 1 : 0)
                        + (creature.HasPower<SkittishPower>() ? 1 : 0);
                    int s1Exact = (enrage == expectedEnrage ? 1 : 0)
                        + (curlUp == expectedCurlUp ? 1 : 0)
                        + (skittish == expectedSkittish ? 1 : 0);
                    Assert(s1Present == 1 && s1Exact == 1,
                        $"{context}: Slot 1 must grant exactly 1 curiosity at expected native-scaled stacks " +
                        $"(Enrage={enrage}/{expectedEnrage}, CurlUp={curlUp}/{expectedCurlUp}, Skittish={skittish}/{expectedSkittish})!");
                    string slot1Name = creature.HasPower<EnragePower>() ? "Enrage"
                        : creature.HasPower<CurlUpPower>() ? "CurlUp"
                        : "Skittish";

                    Assert(!creature.HasPower<HardToKillPower>(),
                        $"{context}: HardToKillPower was removed from Maximalist Slot 2 and must NEVER be granted!");

                    int suck = creature.GetPowerAmount<SuckPower>();
                    int territorial = creature.GetPowerAmount<TerritorialPower>();
                    int s2Present = (creature.HasPower<SuckPower>() ? 1 : 0)
                        + (creature.HasPower<TerritorialPower>() ? 1 : 0);
                    int s2Exact = (suck == MaximalistImaginationForm.CuriositySuck ? 1 : 0)
                        + (territorial == MaximalistImaginationForm.CuriosityTerritorial ? 1 : 0);
                    Assert(s2Present == 1 && s2Exact == 1,
                        $"{context}: Slot 2 must grant exactly 1 curiosity at exact stacks " +
                        $"(Suck={suck}/{MaximalistImaginationForm.CuriositySuck}, Territorial={territorial}/{MaximalistImaginationForm.CuriosityTerritorial})!");
                    string slot2Name = creature.HasPower<SuckPower>() ? "Suck" : "Territorial";

                    int boilingShell = creature.GetPowerAmount<ThingsBoilingShellPower>();
                    int totalEclipse = creature.GetPowerAmount<ThingsTotalEclipsePower>();
                    int invertedSuspend = creature.GetPowerAmount<ThingsInvertedSuspendPower>();
                    int scaleUp = creature.GetPowerAmount<ThingsScaleUpPower>();
                    int s3Present = (creature.HasPower<ThingsBoilingShellPower>() ? 1 : 0)
                        + (creature.HasPower<ThingsTotalEclipsePower>() ? 1 : 0)
                        + (creature.HasPower<ThingsInvertedSuspendPower>() ? 1 : 0)
                        + (creature.HasPower<ThingsScaleUpPower>() ? 1 : 0);
                    int s3Exact = (boilingShell == MaximalistImaginationForm.CuriosityBoilingShell ? 1 : 0)
                        + (totalEclipse == MaximalistImaginationForm.CuriosityTotalEclipse ? 1 : 0)
                        + (invertedSuspend == MaximalistImaginationForm.CuriosityInvertedSuspend ? 1 : 0)
                        + (scaleUp == MaximalistImaginationForm.CuriosityScaleUp ? 1 : 0);
                    Assert(s3Present == 1 && s3Exact == 1,
                        $"{context}: Slot 3 must grant exactly 1 curiosity at exact stacks " +
                        $"(BoilingShell={boilingShell}/{MaximalistImaginationForm.CuriosityBoilingShell}, TotalEclipse={totalEclipse}/{MaximalistImaginationForm.CuriosityTotalEclipse}, InvertedSuspend={invertedSuspend}/{MaximalistImaginationForm.CuriosityInvertedSuspend}, ScaleUp={scaleUp}/{MaximalistImaginationForm.CuriosityScaleUp})!");
                    string slot3Name = creature.HasPower<ThingsBoilingShellPower>() ? "BoilingShell"
                        : creature.HasPower<ThingsTotalEclipsePower>() ? "TotalEclipse"
                        : creature.HasPower<ThingsInvertedSuspendPower>() ? "InvertedSuspend"
                        : "ScaleUp";

                    return (slot1Name, slot2Name, slot3Name);
                }

                static void AssertNoTransientMaximalistHoardPowers(Creature creature, string context)
                {
                    bool allCleared = !creature.HasPower<ThingsMaximalismPower>() &&
                        !creature.HasPower<RitualPower>() &&
                        !creature.HasPower<BlurPower>() &&
                        !creature.HasPower<VigorPower>() &&
                        !creature.HasPower<PlatingPower>() &&
                        !creature.HasPower<ThornsPower>() &&
                        !creature.HasPower<RegenPower>() &&
                        !creature.HasPower<ArtifactPower>() &&
                        !creature.HasPower<SlipperyPower>() &&
                        !creature.HasPower<EnragePower>() &&
                        !creature.HasPower<CurlUpPower>() &&
                        !creature.HasPower<SkittishPower>() &&
                        !creature.HasPower<SuckPower>() &&
                        !creature.HasPower<TerritorialPower>() &&
                        !creature.HasPower<ThingsBoilingShellPower>() &&
                        !creature.HasPower<ThingsTotalEclipsePower>() &&
                        !creature.HasPower<ThingsInvertedSuspendPower>() &&
                        !creature.HasPower<ThingsScaleUpPower>();
                    Assert(allCleared && !creature.HasPower<HardToKillPower>(),
                        $"{context}: Exiting Maximalist must dissolve ALL 18 transient hoard & curiosity powers! Remaining=[{string.Join(", ", creature.Powers.Select(p => $"{p.GetType().Name}({p.Amount})"))}]");
                }

                // Move 1: GILDED_MENAGERIE -> ThingsMaximalismPower already granted on entry so M1 deals Maximalism-amplified 2-hit attack + Plating/Thorns/Regen/Artifact/Blur/Vigor + guaranteed Slippery(3) + 3 deterministic monster-unique curiosities + 1 Doodle (NO HoardStrength, NO dead RitualPower)!
                Assert(MaximalistImaginationForm.MenagerieSlippery == 3 &&
                       MaximalistImaginationForm.GildedMenagerieDamage == 7 &&
                       MaximalistImaginationForm.HoardVigor == 3 &&
                       MaximalistImaginationForm.KaleidoscopeFinaleDamage == 14 &&
                       MaximalistImaginationForm.KaleidoscopeFinaleBlock == 14 &&
                       MaximalistImaginationForm.HoardDistillStrength == 1,
                    $"Expected A0 Maximalist baseline Slippery=3, MenagerieDmg=7, HoardVigor=3, FinaleDmg=14, FinaleBlk=14, DistillStr=1, got Slippery={MaximalistImaginationForm.MenagerieSlippery}, MenagerieDmg={MaximalistImaginationForm.GildedMenagerieDamage}, HoardVigor={MaximalistImaginationForm.HoardVigor}, FinaleDmg={MaximalistImaginationForm.KaleidoscopeFinaleDamage}, FinaleBlk={MaximalistImaginationForm.KaleidoscopeFinaleBlock}, DistillStr={MaximalistImaginationForm.HoardDistillStrength}");
                var maxPower = mBeast.Creature.GetPower<ThingsMaximalismPower>();
                Assert(maxPower != null && maxPower.Amount == 1,
                    $"Entering Maximalist form must immediately grant ThingsMaximalismPower(1), got {maxPower?.Amount}");

                var pcs = p1.PlayerCombatState!;
                foreach (var hc in pcs.Hand.Cards.ToArray())
                    await CardPileCmd.Add(hc, PileType.Discard);
                var cleanStrike = mState.CreateCard<StrikeIronclad>(p1);
                var cleanDefend = mState.CreateCard<DefendIronclad>(p1);
                await CardPileCmd.Add([cleanStrike, cleanDefend], pcs.Hand, CardPilePosition.Bottom, null, true, true);

                int hpBefore1 = p1.Creature.CurrentHp;
                int doodlesBeforeMax1 = pcs.DiscardPile.Cards.Count(c => c is ThingsDoodleCard);
                int expectedMove1PerHit = MaximalistImaginationForm.GildedMenagerieDamage + maxPower!.CurrentBonus;
                ActionClock = 0;
                await mBeast.NextMove.PerformMove(mTargets);
                mSm.OnMovePerformed(mBeast.NextMove);
                mBeast.RollMove(mTargets);
                Assert(p1.Creature.CurrentHp == hpBefore1 - expectedMove1PerHit * MaximalistImaginationForm.GildedSlashHits,
                    $"GILDED_MENAGERIE expected {expectedMove1PerHit * MaximalistImaginationForm.GildedSlashHits} dmg ({expectedMove1PerHit}x{MaximalistImaginationForm.GildedSlashHits}), took {hpBefore1 - p1.Creature.CurrentHp}");
                Assert(maxForm.CanEnterForm(mBeast),
                    "Maximalist form CanEnterForm must remain true for revisits & bounded distill cycles!");
                Assert(mBeast.Creature.GetPowerAmount<PlatingPower>() == MaximalistImaginationForm.MenageriePlating &&
                       mBeast.Creature.GetPowerAmount<ThornsPower>() == MaximalistImaginationForm.MenagerieThorns &&
                       mBeast.Creature.GetPowerAmount<RegenPower>() == MaximalistImaginationForm.MenagerieRegen &&
                       mBeast.Creature.GetPowerAmount<ArtifactPower>() == MaximalistImaginationForm.MenagerieArtifact &&
                       mBeast.Creature.GetPowerAmount<BlurPower>() == MaximalistImaginationForm.HoardBlur &&
                       mBeast.Creature.GetPowerAmount<VigorPower>() == MaximalistImaginationForm.HoardVigor &&
                       mBeast.Creature.GetPowerAmount<SlipperyPower>() == MaximalistImaginationForm.MenagerieSlippery &&
                       !mBeast.Creature.HasPower<RitualPower>() &&
                       mBeast.Creature.GetPowerAmount<StrengthPower>() == 0,
                    $"GILDED_MENAGERIE must stack Plating, Thorns, Regen, Artifact, Blur(1), Vigor, and exact Slippery({MaximalistImaginationForm.MenagerieSlippery}) onto Boss with NO HoardStrength or dead RitualPower (str={mBeast.Creature.GetPowerAmount<StrengthPower>()}, blur={mBeast.Creature.GetPowerAmount<BlurPower>()}, vig={mBeast.Creature.GetPowerAmount<VigorPower>()}, slip={mBeast.Creature.GetPowerAmount<SlipperyPower>()})!");
                var (m1Slot1, m1Slot2, m1Slot3) = AssertMaximalistCuriositySlots(mBeast.Creature, "Section12-M1");
                Assert(pcs.DiscardPile.Cards.Count(c => c is ThingsDoodleCard) == doodlesBeforeMax1 + 1,
                    "GILDED_MENAGERIE must add 1 ThingsDoodleCard to Discard!");
                int trackedAfterMove1 = maxPower!.GetTrackedPowerCount();
                Assert(trackedAfterMove1 == 12 && maxPower.CurrentBonus == trackedAfterMove1,
                    $"Expected 12 distinct tracked visible powers after GILDED_MENAGERIE (Scribbles + Maximalism + 6 core hoard + Slippery + 3 curiosities, 0 prior Str), got {trackedAfterMove1} (bonus={maxPower.CurrentBonus})");
                Assert(mBeast.NextMove.Id == MaximalistImaginationForm.KaleidoscopeFinaleMoveId,
                    $"Expected next move KALEIDOSCOPE_FINALE, got {mBeast.NextMove.Id}");
                await mScribbles.AfterPlayerTurnStartLate(Choice, p1);
                Assert(cleanStrike.Affliction == null && cleanDefend.Affliction == null,
                    "Maximalist form must NOT afflict player hand cards!");

                // 12a. Unpowered Block must NOT be scaled by ThingsMaximalismPower, while ValueProp.Move Block MUST be scaled (verified on M2 KALEIDOSCOPE_FINALE)!
                int blkPreUnpowered = mBeast.Creature.Block;
                await CreatureCmd.GainBlock(mBeast.Creature, 5m, ValueProp.Unpowered, null);
                Assert(mBeast.Creature.Block == blkPreUnpowered + 5,
                    $"ThingsMaximalismPower must NOT scale ValueProp.Unpowered Block (expected +5, got +{mBeast.Creature.Block - blkPreUnpowered})!");

                // 12b. Player-applied debuffs ALSO count toward ThingsMaximalismPower!
                await PowerCmd.Remove<ArtifactPower>(mBeast.Creature);
                int countNoArtifact = maxPower.GetTrackedPowerCount();
                Assert(countNoArtifact == trackedAfterMove1 - 1,
                    $"Removing Artifact must reduce tracked power count by 1 ({trackedAfterMove1} -> {countNoArtifact})");
                await PowerCmd.Apply<VulnerablePower>(Choice, mBeast.Creature, 2m, p1.Creature, null, silent: true);
                await PowerCmd.Apply<PoisonPower>(Choice, mBeast.Creature, 4m, p1.Creature, null, silent: true);
                Assert(maxPower.GetTrackedPowerCount() == countNoArtifact + 2 &&
                       maxPower.CurrentBonus == (countNoArtifact + 2) * maxPower.Amount,
                    $"Player-applied debuffs must also feed ThingsMaximalismPower (expected {countNoArtifact + 2}, got {maxPower.GetTrackedPowerCount()})!");

                // Verify ThingsDoodleCard held at Turn End during Maximalist grants Boss +DoodleSelfBlock & +1 VigorPower (NO ThingsScribbled leak!).
                var maxDoodle = mState.CreateCard<ThingsDoodleCard>(p1);
                await CardPileCmd.Add(maxDoodle, PileType.Hand);
                int pendingScribbleBeforeMaxDoodle = mScribbles.GetPendingScribbles(p1);
                await (Task)typeof(ThingsDoodleCard).GetMethod("OnTurnEndInHand", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(maxDoodle, [Choice])!;
                Assert(mScribbles.GetPendingScribbles(p1) == pendingScribbleBeforeMaxDoodle,
                    "ThingsDoodleCard held during Maximalist must NEVER queue ThingsScribbled!");
                int bossBlkBeforeMaxDoodle = mBeast.Creature.Block;
                int bossVigBeforeMaxDoodle = mBeast.Creature.GetPowerAmount<VigorPower>();
                await mScribbles.AfterPlayerTurnStartLate(Choice, p1);
                Assert(mBeast.Creature.Block == bossBlkBeforeMaxDoodle + ThingsFlowingScribblesPower.DoodleSelfBlock &&
                       mBeast.Creature.GetPowerAmount<VigorPower>() == bossVigBeforeMaxDoodle + 1,
                    $"Maximalist Doodle turn-end must grant +{ThingsFlowingScribblesPower.DoodleSelfBlock} Blk and +1 Vigor, got blk=+{mBeast.Creature.Block - bossBlkBeforeMaxDoodle}, vig=+{mBeast.Creature.GetPowerAmount<VigorPower>() - bossVigBeforeMaxDoodle}");
                await CardPileCmd.Add(maxDoodle, PileType.Discard);

                // 12c. Emergent Form 5 (【纯净】) × Form 6 (【极繁】) Synergy BEFORE Form Exit:
                //      ThingsPurityPower accelerates Boss's own RegenPower -1 -> -3 at Turn End!
                //      If Slot 2 rolled TerritorialPower, AfterSideTurnEnd(Enemy) also legitimately grants +CuriosityTerritorial Strength!
                await PowerCmd.Apply<ThingsPurityPower>(Choice, mBeast.Creature, 1m, mBeast.Creature, null, silent: true);
                Assert(mBeast.Creature.GetPowerAmount<RegenPower>() == MaximalistImaginationForm.MenagerieRegen,
                    "Expected MenagerieRegen on Boss before Purity turn-end check!");
                int expectedTerritorialStr = mBeast.Creature.GetPowerAmount<TerritorialPower>();
                await MegaCrit.Sts2.Core.Hooks.Hook.BeforeSideTurnEnd(mState, CombatSide.Enemy, [mBeast.Creature]);
                await MegaCrit.Sts2.Core.Hooks.Hook.AfterSideTurnEnd(mState, CombatSide.Enemy, [mBeast.Creature]);
                Assert(!mBeast.Creature.HasPower<RegenPower>(),
                    $"Emergent Purity × Maximalist synergy: RegenPower must tick down by -3 and expire under ThingsPurityPower, got {mBeast.Creature.GetPowerAmount<RegenPower>()}!");

                // Re-apply Blur(1) cleanly after Turn-End tick so Move 2 distill verifies full transient hoard cleanup.
                if (!mBeast.Creature.HasPower<BlurPower>())
                    await PowerCmd.Apply<BlurPower>(Choice, mBeast.Creature, MaximalistImaginationForm.HoardBlur, mBeast.Creature, null, silent: true);

                // Move 2: KALEIDOSCOPE_FINALE -> Supercharged single hit (Maximalism + Strength + Vigor, × ThingsScaleUpPower if rolled)
                //         + Maximalism-scaled Block (accounting for Vigor consumption and SuckPower Strength grant if rolled) MUST land BEFORE OnExitFormAsync distills hoard!
                int hpBefore2 = p1.Creature.CurrentHp;
                int blkBefore2 = mBeast.Creature.Block;
                int strPreExit = mBeast.Creature.GetPowerAmount<StrengthPower>();
                Assert(strPreExit == expectedTerritorialStr,
                    $"Maximalist 2-move cycle must only hold Territorial-earned Strength ({expectedTerritorialStr}) before exit distill (NO HoardStrength), got str={strPreExit}");
                int vigorPreExit = mBeast.Creature.GetPowerAmount<VigorPower>();
                int scaleUpPreExit = mBeast.Creature.GetPowerAmount<ThingsScaleUpPower>();
                int suckPreExit = mBeast.Creature.GetPowerAmount<SuckPower>();
                int trackedPreExit = maxPower.GetTrackedPowerCount();
                int rawDmg2 = MaximalistImaginationForm.KaleidoscopeFinaleDamage
                    + strPreExit
                    + vigorPreExit
                    + maxPower.CurrentBonus;
                int expectedDmg2 = scaleUpPreExit > 0
                    ? (int)((decimal)rawDmg2 * (100m + scaleUpPreExit) / 100m)
                    : rawDmg2;
                int expectedSuckStr = (suckPreExit > 0 && expectedDmg2 > 0) ? suckPreExit : 0;
                // Vigor is consumed right after the attack before GainBlock executes (-1 tracked power when Vigor > 0),
                // while SuckPower.AfterAttack grants Strength on unblocked damage (+1 tracked power if Boss had 0 prior Strength)!
                int trackedForFinaleBlock = trackedPreExit
                    - (vigorPreExit > 0 ? 1 : 0)
                    + (expectedSuckStr > 0 && strPreExit == 0 ? 1 : 0);
                int expectedBlk2 = MaximalistImaginationForm.KaleidoscopeFinaleBlock
                    + trackedForFinaleBlock * maxPower.Amount;
                int expectedFinalStr = strPreExit + expectedSuckStr + MaximalistImaginationForm.HoardDistillStrength;
                ActionClock = 0;
                await mBeast.NextMove.PerformMove(mTargets);
                mSm.OnMovePerformed(mBeast.NextMove);
                mBeast.RollMove(mTargets);
                int dealt2 = hpBefore2 - p1.Creature.CurrentHp;
                int gainedBlk2 = mBeast.Creature.Block - blkBefore2;
                Assert(dealt2 == expectedDmg2,
                    $"KALEIDOSCOPE_FINALE expected supercharged dmg {expectedDmg2} (raw={rawDmg2}, scaleUp={scaleUpPreExit}%, str={strPreExit}, vig={vigorPreExit}, tracked={trackedPreExit}), dealt {dealt2}");
                Assert(gainedBlk2 == expectedBlk2,
                    $"KALEIDOSCOPE_FINALE expected Maximalism-scaled Move Block {expectedBlk2} (trackedPre={trackedPreExit}, trackedForBlk={trackedForFinaleBlock}, suckStr={expectedSuckStr}), gained {gainedBlk2}");

                // Bounded Hoard Distill check: exiting Maximalist must clear all 18 transient hoard & curiosity powers & distill permanent +HoardDistillStrength (+1 A0 / +2 A9+ net, preserving earned Strength & ThingsPurityPower)!
                AssertNoTransientMaximalistHoardPowers(mBeast.Creature, "Section12-M2-ExitDistill");
                Assert(mBeast.Creature.GetPowerAmount<StrengthPower>() == expectedFinalStr,
                    $"Exiting Maximalist must distill +{MaximalistImaginationForm.HoardDistillStrength} permanent Strength on top of earned Strength (pre={strPreExit}, suck={expectedSuckStr}), expected {expectedFinalStr}, got {mBeast.Creature.GetPowerAmount<StrengthPower>()}");
                Assert(mBeast.Creature.HasPower<ThingsPurityPower>(),
                    "Permanent ThingsPurityPower must NOT be stripped by Maximalist hoard distill!");

                Assert(mBeast.ActiveFormId != MaximalistImaginationForm.MaximalistFormId &&
                       bg.StyleWaveActive && bg.ActiveImaginationStyleId == mBeast.ActiveFormId,
                    $"KALEIDOSCOPE_FINALE must switch out of Maximalist via radial wave, got form={mBeast.ActiveFormId}");
                Assert(bodyMorph.IsMorphActive &&
                       ImaginationCorridorStyleSpec.IsMaximalistMotionMode(whaleMat!.GetShaderParameter("prev_motion_mode").AsSingle()) &&
                       !ImaginationCorridorStyleSpec.IsMaximalistMotionMode(whaleMat!.GetShaderParameter("style_motion_mode").AsSingle()),
                    "KALEIDOSCOPE_FINALE must drive reverse inside-out body morph out of Maximalist!");
                bodyMorph.StepDeterministic(bodyMorph.DurationSeconds);

                // 12d. Re-enterable Maximalist Rotation Check: GrabBag must revisit Maximalist cleanly without back-to-back repeats!
                Assert(maxForm.CanEnterForm(mBeast), "Maximalist form must remain eligible in GrabBag after distill!");
                string prevMaxRotatedForm = mBeast.ActiveFormId;
                bool sawMaxRevisit = false;
                for (int sw = 0; sw < 14; sw++)
                {
                    int safety = 0;
                    string startForm = mBeast.ActiveFormId;
                    while (mBeast.ActiveFormId == startForm && safety++ < 6)
                    {
                        mSm.OnMovePerformed(mBeast.NextMove);
                        mBeast.RollMove(mTargets);
                    }
                    Assert(mBeast.ActiveFormId != prevMaxRotatedForm,
                        $"Switch #{sw + 1}: Form rotation repeated '{prevMaxRotatedForm}' back-to-back!");
                    prevMaxRotatedForm = mBeast.ActiveFormId;
                    if (mBeast.ActiveFormId == MaximalistImaginationForm.MaximalistFormId)
                    {
                        sawMaxRevisit = true;
                        break;
                    }
                }
                Assert(sawMaxRevisit, "GrabBag rotation must revisit Maximalist form cleanly!");

                // 12e. Cross-Form Single-Style Exclusivity & Form-Switch Graceful Handoff Verification!
                foreach (var hc in pcs.Hand.Cards.ToArray())
                    await CardPileCmd.Add(hc, PileType.Discard);
                var exclBash = mState.CreateCard<Bash>(p1);
                var exclStrike = mState.CreateCard<StrikeIronclad>(p1);
                await CardPileCmd.Add([exclBash, exclStrike], pcs.Hand, CardPilePosition.Bottom, null, true, true);
                await CardCmd.AfflictAndPreview<ThingsScribbled>([exclBash], 1, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle.None);
                Assert(ThingsFlowingScribblesPower.HasAnyStyleAffliction(exclBash),
                    "HasAnyStyleAffliction must return true for ThingsScribbled!");
                Assert(!ModelDb.Affliction<ThingsCollaged>().CanAfflict(exclBash) &&
                       !ModelDb.Affliction<ThingsDeconstructed>().CanAfflict(exclBash) &&
                       !ModelDb.Affliction<ThingsBlankSpace>().CanAfflict(exclBash) &&
                       !ModelDb.Affliction<ThingsAsciiEncoded>().CanAfflict(exclBash) &&
                       !ModelDb.Affliction<ThingsScribbled>().CanAfflict(exclBash),
                    "Single-style mutual exclusion must block stacking any other painting-style affliction onto an already-afflicted card!");

                // Switch Collage -> InkWash with lingering Collaged card, Deconstructed pair, orphaned cloned Deconstructed fragment, and pending queues!
                CardCmd.ClearAffliction(exclBash);
                var exclDoodle = mState.CreateCard<ThingsDoodleCard>(p1);
                Assert(!ModelDb.Affliction<ThingsCollaged>().CanAfflict(exclDoodle),
                    "ThingsCollaged must exclude ThingsDoodleCard so players can always Exhaust Doodles!");
                await mBeast.SwitchToFormAsync(CollageImaginationForm.CollageFormId, triggerRadialWave: false, forceImmediateMove: true);
                var colAff = (await CardCmd.Afflict<ThingsCollaged>(exclBash, 1m))!;
                colAff.InitializeCollage(exclBash, new Rng(777u), CollageScrapKind.Block6);
                var handoffPair = await mScribbles.DeconstructCardInHandAsync(p1, exclStrike);
                Assert(handoffPair != null && !pcs.Hand.Cards.Contains(exclStrike),
                    "Setup Deconstructed pair before form-switch handoff check");

                // Simulate an orphaned cloned Deconstructed fragment (e.g. Dual Wield / Nightmare) NOT tracked in _deconstructedPairs
                var orphanClone = mState.CloneCard(handoffPair!.PortraitHalf);
                await CardPileCmd.Add([orphanClone], pcs.Hand, CardPilePosition.Bottom, null, true, true);
                Assert(orphanClone.Affliction is ThingsDeconstructed,
                    "Cloned Deconstructed fragment should carry ThingsDeconstructed before form-switch orphan cleanup!");

                // Simulate an unplayed ThingsDoodleCard held at Turn End right before a form switch!
                await CardPileCmd.Add([exclDoodle], pcs.Hand, CardPilePosition.Bottom, null, true, true);
                await (Task)typeof(ThingsDoodleCard).GetMethod("OnTurnEndInHand", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(exclDoodle, [Choice])!;
                await CardPileCmd.Add(exclDoodle, PileType.Discard);

                mScribbles.QueuePendingScribbles(p1, 2);
                mScribbles.QueuePendingCollages(p1, 2);
                mScribbles.QueuePendingDeconstructions(p1, 1);
                mScribbles.QueuePendingBlankSpaces(p1, 2);
                mScribbles.QueuePendingAsciiEncoded(p1, 1);

                await mBeast.SwitchToFormAsync(InkWashImaginationForm.InkWashFormId, triggerRadialWave: false, forceImmediateMove: true);
                Assert(exclBash.Affliction == null,
                    "Switching forms must gracefully clear prior-form card afflictions!");
                Assert(pcs.DiscardPile.Cards.Contains(exclStrike) &&
                       !pcs.Hand.Cards.Contains(exclStrike) &&
                       handoffPair!.PortraitHalf.Pile == null &&
                       handoffPair.DescriptionHalf.Pile == null &&
                       orphanClone.Pile == null &&
                       mScribbles.ActiveDeconstructedPairs.Count == 0,
                    "Switching forms must restore unfinished Deconstructed cards to DiscardPile (no free Hand reassembly!) and purge orphaned cloned fragments!");
                Assert(mScribbles.GetPendingScribbles(p1) == 0 &&
                       mScribbles.GetPendingCollages(p1) == 0 &&
                       mScribbles.GetPendingDeconstructions(p1) == 0 &&
                       mScribbles.GetPendingBlankSpaces(p1) == 1 &&
                       mScribbles.GetPendingAsciiEncoded(p1) == 0,
                    $"Switching forms must clear old move queues while preserving & re-routing unplayed Doodle turn-end penalty (+1) to the newly active form (BlankSpaces={mScribbles.GetPendingBlankSpaces(p1)})!");

                ActionRoom = null;
                nodes.Clear();
                node.QueueFree();
                ActionSprites = [];
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;
                DeactivateSyntheticCombat();

                // 12f. 4-Player Co-op Maximalist Scaling Regression: Plating/Regen/Artifact stay exact while Slippery/CurlUp/Skittish scale natively with player count!
                {
                    var (coopState, coopBeast) = ImaginationBeastScenario(count: 4, ascension: 9, seed: "imagination-maximalist-4p");
                    Assert(MaximalistImaginationForm.GildedMenagerieDamage == 8 &&
                           MaximalistImaginationForm.HoardVigor == 5 &&
                           MaximalistImaginationForm.KaleidoscopeFinaleDamage == 17 &&
                           MaximalistImaginationForm.KaleidoscopeFinaleBlock == 18 &&
                           MaximalistImaginationForm.HoardDistillStrength == 2,
                        $"Expected A9 Maximalist MenagerieDmg=8, HoardVigor=5, FinaleDmg=17, FinaleBlk=18, DistillStr=2, got menagerie={MaximalistImaginationForm.GildedMenagerieDamage}, vig={MaximalistImaginationForm.HoardVigor}, dmg={MaximalistImaginationForm.KaleidoscopeFinaleDamage}, blk={MaximalistImaginationForm.KaleidoscopeFinaleBlock}, distill={MaximalistImaginationForm.HoardDistillStrength}");
                    await coopBeast.BeforeCombatStart();
                    await coopBeast.SwitchToFormAsync(
                        MaximalistImaginationForm.MaximalistFormId,
                        triggerRadialWave: false,
                        forceImmediateMove: true,
                        waveDurationSeconds: 0f);
                    ActionClock = 0;
                    await coopBeast.NextMove.PerformMove(coopState.PlayerCreatures.ToArray());
                    int expectedCoopPlating = MaximalistImaginationForm.GetEffectiveMenageriePlating(4);
                    int expectedCoopSlippery = ExpectedNativeScaledAmount<SlipperyPower>(coopBeast.Creature, MaximalistImaginationForm.MenagerieSlippery);
                    Assert(coopBeast.Creature.GetPowerAmount<PlatingPower>() == expectedCoopPlating &&
                           expectedCoopPlating > coopState.RunState.Players.Count,
                        $"4P co-op Maximalist Plating must floor at max(base, players+1)={expectedCoopPlating} so it survives 1 tick, got {coopBeast.Creature.GetPowerAmount<PlatingPower>()}!");
                    Assert(ThingsMaximalismPower.MaxTrackedDebuffs == 6,
                        $"ThingsMaximalismPower.MaxTrackedDebuffs expected 6, got {ThingsMaximalismPower.MaxTrackedDebuffs}");
                    Assert(coopBeast.Creature.GetPowerAmount<RegenPower>() == MaximalistImaginationForm.MenagerieRegen,
                        $"4P co-op Maximalist Regen must stay exact {MaximalistImaginationForm.MenagerieRegen}, got {coopBeast.Creature.GetPowerAmount<RegenPower>()}!");
                    Assert(coopBeast.Creature.GetPowerAmount<ArtifactPower>() == MaximalistImaginationForm.MenagerieArtifact,
                        $"4P co-op Maximalist Artifact must stay exact {MaximalistImaginationForm.MenagerieArtifact}, got {coopBeast.Creature.GetPowerAmount<ArtifactPower>()}!");
                    Assert(expectedCoopSlippery == MaximalistImaginationForm.MenagerieSlippery * 4 &&
                           coopBeast.Creature.GetPowerAmount<SlipperyPower>() == expectedCoopSlippery,
                        $"4P co-op Maximalist Slippery must scale natively 4x to {expectedCoopSlippery}, got {coopBeast.Creature.GetPowerAmount<SlipperyPower>()}!");
                    _ = AssertMaximalistCuriositySlots(coopBeast.Creature, "Section12f-4P-A9");
                    int coopTracked = coopBeast.Creature.GetPower<ThingsMaximalismPower>()!.GetTrackedPowerCount();
                    Assert(coopTracked == 12,
                        $"4P co-op Maximalist tracked powers after M1 expected 12, got {coopTracked}!");
                    await coopBeast.SwitchToFormAsync(
                        AeroImaginationForm.AeroFormId,
                        triggerRadialWave: false,
                        forceImmediateMove: true,
                        waveDurationSeconds: 0f);
                    AssertNoTransientMaximalistHoardPowers(coopBeast.Creature, "Section12f-4P-Exit");
                    Assert(coopBeast.Creature.GetPowerAmount<StrengthPower>() == MaximalistImaginationForm.HoardDistillStrength,
                        $"4P co-op Maximalist exit distill expected Strength={MaximalistImaginationForm.HoardDistillStrength}, got {coopBeast.Creature.GetPowerAmount<StrengthPower>()}");
                    DeactivateSyntheticCombat();
                }

                // 12g. Wunderkammer Curiosity Pool Multi-Seed Coverage, 4P Native-Scaled Slippery/CurlUp/Skittish, Determinism & Zero-Leak Exit Dissolve!
                int seenCuriositiesTotal;
                {
                    var seenSlot1 = new HashSet<string>(StringComparer.Ordinal);
                    var seenSlot2 = new HashSet<string>(StringComparer.Ordinal);
                    var seenSlot3 = new HashSet<string>(StringComparer.Ordinal);

                    for (int sIdx = 0; sIdx < 48; sIdx++)
                    {
                        var (poolState, poolBeast) = ImaginationBeastScenario(count: 4, ascension: 9, seed: $"imagination-maximalist-pool-{sIdx}");
                        int expectedPoolPlating = MaximalistImaginationForm.GetEffectiveMenageriePlating(4);
                        int expectedPoolSlippery = ExpectedNativeScaledAmount<SlipperyPower>(poolBeast.Creature, MaximalistImaginationForm.MenagerieSlippery);
                        await poolBeast.BeforeCombatStart();
                        await poolBeast.SwitchToFormAsync(
                            MaximalistImaginationForm.MaximalistFormId,
                            triggerRadialWave: false,
                            forceImmediateMove: true,
                            waveDurationSeconds: 0f);
                        ActionClock = 0;
                        await poolBeast.NextMove.PerformMove(poolState.PlayerCreatures.ToArray());

                        Assert(poolBeast.Creature.GetPowerAmount<PlatingPower>() == expectedPoolPlating &&
                               poolBeast.Creature.GetPowerAmount<SlipperyPower>() == expectedPoolSlippery,
                            $"Seed {sIdx} 4P Maximalist must grant exact Plating={expectedPoolPlating} & native 4P Slippery={expectedPoolSlippery}, got Plating={poolBeast.Creature.GetPowerAmount<PlatingPower>()}, Slippery={poolBeast.Creature.GetPowerAmount<SlipperyPower>()}!");
                        var (s1, s2, s3) = AssertMaximalistCuriositySlots(poolBeast.Creature, $"Section12g-4P-seed-{sIdx}");
                        int poolTracked = poolBeast.Creature.GetPower<ThingsMaximalismPower>()!.GetTrackedPowerCount();
                        Assert(poolTracked == 12,
                            $"Seed {sIdx} expected 12 tracked powers after M1, got {poolTracked}!");
                        seenSlot1.Add(s1);
                        seenSlot2.Add(s2);
                        seenSlot3.Add(s3);

                        await poolBeast.SwitchToFormAsync(
                            AeroImaginationForm.AeroFormId,
                            triggerRadialWave: false,
                            forceImmediateMove: true,
                            waveDurationSeconds: 0f);
                        AssertNoTransientMaximalistHoardPowers(poolBeast.Creature, $"Section12g-exit-seed-{sIdx}");
                        Assert(poolBeast.Creature.GetPowerAmount<StrengthPower>() == MaximalistImaginationForm.HoardDistillStrength,
                            $"Seed {sIdx} exit distill must grant exact +{MaximalistImaginationForm.HoardDistillStrength} Strength, got {poolBeast.Creature.GetPowerAmount<StrengthPower>()}!");
                        DeactivateSyntheticCombat();

                        if (sIdx >= 23 && seenSlot1.Count == 3 && seenSlot2.Count == 2 && seenSlot3.Count == 4)
                            break;
                    }

                    Assert(seenSlot1.Count == 3 && seenSlot2.Count == 2 && seenSlot3.Count == 4,
                        $"Wunderkammer curiosity pool must cover all 3+2+4=9 distinct curiosities across deterministic 4P seeds (including native-scaled CurlUp & Skittish, without HardToKillPower)! " +
                        $"Slot1=[{string.Join(", ", seenSlot1)}], Slot2=[{string.Join(", ", seenSlot2)}], Slot3=[{string.Join(", ", seenSlot3)}]");
                    seenCuriositiesTotal = seenSlot1.Count + seenSlot2.Count + seenSlot3.Count;

                    // Identical-seed determinism check (A0 1P): same combat seed must roll the exact same 3 curiosities!
                    (string Slot1, string Slot2, string Slot3) detRollA;
                    {
                        var (detStateA, detBeastA) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-maximalist-det-77");
                        await detBeastA.BeforeCombatStart();
                        await detBeastA.SwitchToFormAsync(MaximalistImaginationForm.MaximalistFormId, triggerRadialWave: false, forceImmediateMove: true, waveDurationSeconds: 0f);
                        ActionClock = 0;
                        await detBeastA.NextMove.PerformMove(detStateA.PlayerCreatures.ToArray());
                        detRollA = AssertMaximalistCuriositySlots(detBeastA.Creature, "Section12g-det-A");
                        DeactivateSyntheticCombat();
                    }
                    {
                        var (detStateB, detBeastB) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-maximalist-det-77");
                        await detBeastB.BeforeCombatStart();
                        await detBeastB.SwitchToFormAsync(MaximalistImaginationForm.MaximalistFormId, triggerRadialWave: false, forceImmediateMove: true, waveDurationSeconds: 0f);
                        ActionClock = 0;
                        await detBeastB.NextMove.PerformMove(detStateB.PlayerCreatures.ToArray());
                        var detRollB = AssertMaximalistCuriositySlots(detBeastB.Creature, "Section12g-det-B");
                        Assert(detRollA == detRollB,
                            $"Identical seed must roll identical Wunderkammer curiosities (multiplayer determinism), got A={detRollA} vs B={detRollB}!");
                        DeactivateSyntheticCombat();
                    }
                }

                results.Add(new
                {
                    maximalistForm = "PASS",
                    maxTrackedPowers = trackedAfterMove1,
                    m1Curiosities = $"{m1Slot1}+{m1Slot2}+{m1Slot3}",
                    superchargedFinaleDamage = dealt2,
                    coopMaximalistExact = true,
                    curiosityPoolCovered = seenCuriositiesTotal,
                });
            }

            // 13. Ascii Form (【纯字符形态】) End-to-End Gameplay, Native 'ascii' Spine Skin, Full-Screen CRT+Fisheye Overlay,
            //     ThingsAsciiEncoded Syntax-Order Compilation & Sovereign ANSI Sonic Moves!
            {
                var (aState, aBeast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-ascii-e2e", forcedOpeningFormId: MaximalistImaginationForm.MaximalistFormId);
                var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, aBeast.Creature);
                var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
                node.Position = new Vector2(1290f, 770f);
                ActionRoom = null;
                nodes.Add(node);
                room.AddChild(node);
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;

                var sprite = visuals.GetNode<Node2D>("Visuals");
                sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                ActionSprites = [sprite];

                await aBeast.BeforeCombatStart();
                var aSm = aBeast.MoveStateMachine!;
                var aTargets = aState.PlayerCreatures.ToArray();
                Player p1 = aState.Players[0];
                var aScribbles = aBeast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
                aScribbles.SetPaintStage(3, surge: 0.2f, instant: true, fadeSeconds: 0f);

                // Verify CRT overlay is completely OFF before entering Ascii Form
                Assert(bg.AsciiCrtIntensity <= 0.001f &&
                       !(bg.AsciiCrtOverlay?.Visible ?? false) &&
                       !(bg.AsciiCrtLowPerfFrameOverlay?.Visible ?? false),
                    $"CRT overlay must be OFF in StarryNight Form, got intensity={bg.AsciiCrtIntensity:F3}");

                var asciiForm = aBeast.RegisteredForms.First(f => f.FormId == AsciiImaginationForm.AsciiFormId);
                Assert(asciiForm.CanEnterForm(aBeast), "Ascii form must be eligible as a regular cyclable form!");

                // Switch live Boss directly into Ascii Form with inside-out stepped ANSI compile wave!
                bool switched = await aBeast.SwitchToFormAsync(
                    AsciiImaginationForm.AsciiFormId,
                    triggerRadialWave: true,
                    forceImmediateMove: true,
                    waveDurationSeconds: 1.0f);
                Assert(switched &&
                       aBeast.ActiveFormId == AsciiImaginationForm.AsciiFormId &&
                       aBeast.NextMove.Id == AsciiImaginationForm.AsciiPulseMoveId,
                    $"SwitchToFormAsync(ascii) failed: active={aBeast.ActiveFormId}, next={aBeast.NextMove.Id}");

                var rawSkel = sprite.Call("get_skeleton").AsGodotObject();
                var rawSkin = rawSkel?.Call("get_skin").AsGodotObject();
                string activeSkinName = rawSkin?.Call("get_name").AsString() ?? string.Empty;
                Assert(activeSkinName == "ascii",
                    $"Expected native Spine skin 'ascii', got '{activeSkinName}'");

                var whaleMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;
                Assert(whaleMat != null && ImaginationCorridorStyleSpec.IsAsciiMotionMode(whaleMat.GetShaderParameter("style_motion_mode").AsSingle()),
                    "Boss shader must switch to MotionModeAscii (6.0) when entering Ascii Form!");
                var corridorMat = GetCorridorInteriorMaterial(bg, "AsciiForm");
                Assert(ImaginationCorridorStyleSpec.IsAsciiMotionMode(corridorMat.GetShaderParameter("style_motion_mode").AsSingle()),
                    "Corridor shader must switch to MotionModeAscii (6.0) when entering Ascii Form!");

                var bodyMorph = node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName);
                Assert(bodyMorph != null && bodyMorph.IsMorphActive,
                    "Radial form switch to Ascii must start inside-out NImaginationBeastFormMorph!");
                bodyMorph!.SetProcess(false);
                bodyMorph.StepDeterministic(bodyMorph.DurationSeconds * 0.45f);
                Assert(bodyMorph.MorphProgress is > 0.20f and < 0.85f,
                    $"Expected mid-morph progress for Ascii, got {bodyMorph.MorphProgress:F3}");
                bodyMorph.StepDeterministic(bodyMorph.DurationSeconds);
                Assert(!bodyMorph.IsMorphActive && whaleMat!.GetShaderParameter("morph_active").AsSingle() < 0.01f,
                    "Ascii inside-out body morph must settle cleanly!");

                // Step corridor background wave through completion and verify CRT+Fisheye ramps cleanly to 1.0
                // under desktop Standard mode, AND live-switches to zero-BackBufferCopy NAsciiCrtLowPerfFrameOverlay under Low-Perf!
                for (int step = 0; step < 30; step++)
                    bg._Process(0.06);
                {
                    bool? prevForce = ThingsPerfProfile.ForceLowPerfForProbe;
                    try
                    {
                        ThingsPerfProfile.ForceLowPerfForProbe = false;
                        bg._Process(0.0);
                        Assert(bg.AsciiCrtIntensity >= 0.98f && bg.AsciiCrtOverlay != null && bg.AsciiCrtOverlay.Visible,
                            $"Full-screen CRT+Fisheye overlay must ramp to full intensity in Ascii Form, got intensity={bg.AsciiCrtIntensity:F3}, visible={bg.AsciiCrtOverlay?.Visible}");
                        Assert(!(bg.AsciiCrtLowPerfFrameOverlay?.Visible ?? false) &&
                               (bg.AsciiCrtLowPerfFrameOverlay?.Intensity ?? 0f) <= 0.001f,
                            $"NAsciiCrtLowPerfFrameOverlay must hide/zero when toggled to Standard mode, got visible={bg.AsciiCrtLowPerfFrameOverlay?.Visible}, intensity={bg.AsciiCrtLowPerfFrameOverlay?.Intensity:F3}");

                        ThingsPerfProfile.ForceLowPerfForProbe = true;
                        bg._Process(0.0);
                        var fullCrt = bg.GetNodeOrNull<NAsciiCrtScreenOverlay>(NAsciiCrtScreenOverlay.NodeName);
                        Assert(fullCrt == null || (!fullCrt.Visible && fullCrt.CrtIntensity <= 0.001f),
                            $"NAsciiCrtScreenOverlay (BackBufferCopy) must be unmounted or hidden/zeroed under Low-Perf mode, got visible={fullCrt?.Visible}, intensity={fullCrt?.CrtIntensity:F3}");
                        Node? lowPerfCrtNode = bg.GetNodeOrNull(NAsciiCrtLowPerfFrameOverlay.NodeName);
                        Assert(lowPerfCrtNode is NAsciiCrtLowPerfFrameOverlay lowPerfCrt &&
                               lowPerfCrt.Visible &&
                               lowPerfCrt.Intensity >= 0.98f &&
                               bg.AsciiCrtIntensity >= 0.98f &&
                               lowPerfCrtNode is not BackBufferCopy,
                            $"NAsciiCrtLowPerfFrameOverlay must be mounted and visible with Intensity >= 0.98 under Low-Perf mode, got type={lowPerfCrtNode?.GetType().Name}, visible={(lowPerfCrtNode as CanvasItem)?.Visible}, intensity={(lowPerfCrtNode as NAsciiCrtLowPerfFrameOverlay)?.Intensity:F3}, bgIntensity={bg.AsciiCrtIntensity:F3}");
                    }
                    finally
                    {
                        ThingsPerfProfile.ForceLowPerfForProbe = prevForce;
                        bg._Process(0.0);
                    }
                }
                Assert(bg.AsciiTheatreStage.IsMounted && bg.AsciiTheatreStage.IsActive,
                    "NAsciiTheatreStage must be mounted and active while in Ascii Form!");
                var bossAsciiProps = node.GetNodeOrNull<NAsciiBeastTheatreProps>(NAsciiBeastTheatreProps.NodeName);
                Assert(bossAsciiProps != null && bossAsciiProps.IsAsciiAuraActive,
                    "Boss must mount active NAsciiBeastTheatreProps while in Ascii Form!");
                var starryAura = node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName);
                Assert(starryAura == null || !starryAura.IsStarryAuraActive,
                    "NStarryBeastAuraProps must deactivate while in Ascii Form!");

                // Verify Ascii hurt RGB glitch shatter runs safely without altering PaintStage or Block
                int stageBeforeHurt = aScribbles.PaintStage;
                int blkBeforeHurt = aBeast.Creature.Block;
                await aBeast.AfterCurrentHpChanged(aBeast.Creature, -18m);
                Assert(aScribbles.PaintStage == stageBeforeHurt && aBeast.Creature.Block == blkBeforeHurt,
                    "AfterCurrentHpChanged Ascii hurt VFX must never mutate PaintStage or Block!");

                // 13a. Whole-hand real-time ThingsAsciiEncoded affliction at turn start + dynamic cost cap & scaling!
                Assert(ThingsAsciiEncoded.ComputeDoubledCost(0m) == 0m &&
                       ThingsAsciiEncoded.ComputeDoubledCost(1m) == 2m &&
                       ThingsAsciiEncoded.ComputeDoubledCost(2m) == 3m &&
                       ThingsAsciiEncoded.ComputeDoubledCost(3m) == 3m &&
                       ThingsAsciiEncoded.ComputeDoubledCost(4m) == 4m,
                    "ComputeDoubledCost must double cost capped at 3 without discounting >=4-cost cards!");

                await CardPileCmd.Add(
                    [
                        aState.CreateCard<StrikeIronclad>(p1),
                        aState.CreateCard<DefendIronclad>(p1),
                        aState.CreateCard<StrikeIronclad>(p1),
                        aState.CreateCard<DefendIronclad>(p1),
                        aState.CreateCard<Bash>(p1),
                    ],
                    p1.PlayerCombatState!.Hand, CardPilePosition.Bottom, null, true, true);
                await aScribbles.AfterPlayerTurnStartLate(Choice, p1);
                var initialEncoded = ThingsAsciiEncoded.GetEncodedCardsInHand(p1);
                Assert(initialEncoded.Count == 5,
                    $"Ascii Form turn start must afflict ALL 5 playable hand cards with ThingsAsciiEncoded, got {initialEncoded.Count}");
                for (int idx = 0; idx < initialEncoded.Count; idx++)
                {
                    var enc = (ThingsAsciiEncoded)initialEncoded[idx].Affliction!;
                    Assert(enc.GetSyntaxOrderIndex() == idx + 1,
                        $"Encoded hand card[{idx}] expected order {idx + 1}, got {enc.GetSyntaxOrderIndex()}");
                    Assert(enc.ResolveActiveMode() == (idx == 0 ? AsciiScaleMode.HeadDouble : AsciiScaleMode.TailHalf),
                        $"Encoded hand card[{idx}] mode mismatch: {enc.ResolveActiveMode()}");
                }

                // 13b. Deterministic 4-card Whole-Hand Scaling & Live Promotion test:
                //      [0: Bash (2->3 cost, 8->16 dmg, 2->4 Vuln), 1: PommelStrike (1 cost, 9->4 dmg, Draw 1->1),
                //       2: Strike (1 cost, 6->3 dmg), 3: Defend (1 cost, 5->2 blk)]
                foreach (var oldCard in p1.PlayerCombatState.Hand.Cards.ToArray())
                    await CardPileCmd.Add(oldCard, PileType.Discard, CardPilePosition.Bottom, null, true);

                var encBash = aState.CreateCard<Bash>(p1);
                var encPommel = aState.CreateCard<PommelStrike>(p1);
                var encStrike = aState.CreateCard<StrikeIronclad>(p1);
                var encDefend = aState.CreateCard<DefendIronclad>(p1);
                // Seed DrawPile with 2 cards so playing promoted PommelStrike (Draw 1->2) actually draws 2 cards mid-turn!
                await CardPileCmd.Add([aState.CreateCard<StrikeIronclad>(p1), aState.CreateCard<DefendIronclad>(p1)],
                    p1.PlayerCombatState.DrawPile, CardPilePosition.Top, null, true, true);
                await CardPileCmd.Add([encBash, encPommel, encStrike, encDefend],
                    p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);

                Assert(encBash.Affliction is ThingsAsciiEncoded && encPommel.Affliction is ThingsAsciiEncoded &&
                       encStrike.Affliction is ThingsAsciiEncoded && encDefend.Affliction is ThingsAsciiEncoded,
                    "All 4 playable cards in Hand must be afflicted with ThingsAsciiEncoded!");

                // Verify Energy Cost doubling (capped at 3) on leftmost ONLY, untouched on rest!
                Assert(encBash.EnergyCost.GetWithModifiers(CostModifiers.All) == 3,
                    $"Leftmost 2-cost Bash must double to capped cost 3, got {encBash.EnergyCost.GetWithModifiers(CostModifiers.All)}");
                Assert(encPommel.EnergyCost.GetWithModifiers(CostModifiers.All) == 1 &&
                       encStrike.EnergyCost.GetWithModifiers(CostModifiers.All) == 1 &&
                       encDefend.EnergyCost.GetWithModifiers(CostModifiers.All) == 1,
                    "Non-leftmost cards must keep original energy cost unchanged!");

                // Verify live Hand preview doubling on leftmost & halving on rest (Damage, Block, Power, DirectValue)!
                encBash.UpdateDynamicVarPreview(CardPreviewMode.Normal, aBeast.Creature, encBash.DynamicVars);
                encPommel.UpdateDynamicVarPreview(CardPreviewMode.Normal, aBeast.Creature, encPommel.DynamicVars);
                encStrike.UpdateDynamicVarPreview(CardPreviewMode.Normal, aBeast.Creature, encStrike.DynamicVars);
                encDefend.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, encDefend.DynamicVars);
                Assert(encBash.DynamicVars.Damage.PreviewValue == 16m && encBash.DynamicVars.Vulnerable.PreviewValue == 4m,
                    $"Leftmost Bash must preview 16 dmg / 4 Vuln, got {encBash.DynamicVars.Damage.PreviewValue} / {encBash.DynamicVars.Vulnerable.PreviewValue}");
                Assert(encPommel.DynamicVars.Damage.PreviewValue == 4m && encPommel.DynamicVars.Cards.PreviewValue == 1m,
                    $"Trailing PommelStrike must preview 4 dmg / 1 draw, got {encPommel.DynamicVars.Damage.PreviewValue} / {encPommel.DynamicVars.Cards.PreviewValue}");
                Assert(encStrike.DynamicVars.Damage.PreviewValue == 3m,
                    $"Trailing Strike must preview 3 dmg, got {encStrike.DynamicVars.Damage.PreviewValue}");
                Assert(encDefend.DynamicVars.Block.PreviewValue == 2m,
                    $"Trailing Defend must preview 2 blk, got {encDefend.DynamicVars.Block.PreviewValue}");

                // Detached Upgrade preview clone must NOT inherit ASCII scaling deltas!
                var upgradeClone = encPommel.CreateClone();
                upgradeClone.UpgradeInternal();
                Assert(upgradeClone.DynamicVars.Cards.BaseValue == 2m,
                    $"Detached PommelStrike+ upgrade preview must have clean BaseValue=2 cards, got {upgradeClone.DynamicVars.Cards.BaseValue}");

                var threeEnergyRes = new ResourceInfo { EnergySpent = 3, EnergyValue = 3, StarsSpent = 0, StarValue = 0 };
                var twoEnergyRes = new ResourceInfo { EnergySpent = 2, EnergyValue = 2, StarsSpent = 0, StarValue = 0 };
                var oneEnergyRes = new ResourceInfo { EnergySpent = 1, EnergyValue = 1, StarsSpent = 0, StarValue = 0 };

                // Play leftmost Bash -> deals 16 dmg + applies 4 Vulnerable, clears cleanly, promotes PommelStrike to HEAD ×2!
                int bossHpBeforeBash = aBeast.Creature.CurrentHp;
                await encBash.OnPlayWrapper(Choice, aBeast.Creature, isAutoPlay: false, threeEnergyRes, skipCardPileVisuals: true);
                Assert(aBeast.Creature.CurrentHp == bossHpBeforeBash - 16,
                    $"Leftmost Bash must deal DOUBLED 16 damage, dealt {bossHpBeforeBash - aBeast.Creature.CurrentHp}");
                Assert(aBeast.Creature.GetPowerAmount<VulnerablePower>() == 4,
                    $"Leftmost Bash must apply DOUBLED 4 Vulnerable, applied {aBeast.Creature.GetPowerAmount<VulnerablePower>()}");
                Assert(encBash.Affliction == null, "Played Encoded card must clear its affliction cleanly!");

                // PommelStrike is now leftmost -> cost 1->2, damage 9->18 (×1.5 Vuln = 26 or 27), Draw 1->2 (lossless round-trip!)
                Assert(((ThingsAsciiEncoded)encPommel.Affliction!).ResolveActiveMode() == AsciiScaleMode.HeadDouble,
                    "After Bash leaves Hand, PommelStrike must immediately promote to HeadDouble!");
                Assert(encPommel.EnergyCost.GetWithModifiers(CostModifiers.All) == 2,
                    $"Promoted 1-cost PommelStrike must double cost to 2, got {encPommel.EnergyCost.GetWithModifiers(CostModifiers.All)}");
                Assert(encPommel.DynamicVars.Cards.BaseValue == 2m,
                    $"Promoted PommelStrike must double Draw 1->2, got {encPommel.DynamicVars.Cards.BaseValue}");

                int handCountBeforePommel = p1.PlayerCombatState.Hand.Cards.Count;
                await encPommel.OnPlayWrapper(Choice, aBeast.Creature, isAutoPlay: false, twoEnergyRes, skipCardPileVisuals: true);
                Assert(encPommel.Affliction == null && encPommel.DynamicVars.Cards.BaseValue == 1m,
                    $"Played PommelStrike must restore original Draw BaseValue=1, got {encPommel.DynamicVars.Cards.BaseValue}");
                // Played 1 card, drew 2 new cards -> net +1 card in Hand, and ALL newly drawn cards are auto-Encoded!
                Assert(p1.PlayerCombatState.Hand.Cards.Count == handCountBeforePommel + 1,
                    $"Promoted PommelStrike must draw 2 cards (net +1 hand size), before={handCountBeforePommel}, after={p1.PlayerCombatState.Hand.Cards.Count}");
                Assert(p1.PlayerCombatState.Hand.Cards.All(static c => c.Affliction is ThingsAsciiEncoded),
                    "Newly drawn cards mid-turn during Ascii form must automatically receive ThingsAsciiEncoded!");

                // Play trailing Defend -> grants HALVED 2 Block (cost unchanged 1) & clears cleanly!
                int pBlkBeforeTailDef = p1.Creature.Block;
                await encDefend.OnPlayWrapper(Choice, null, isAutoPlay: false, oneEnergyRes, skipCardPileVisuals: true);
                Assert(p1.Creature.Block == pBlkBeforeTailDef + 2 && encDefend.Affliction == null,
                    $"Trailing Defend must grant HALVED +2 Block, got +{p1.Creature.Block - pBlkBeforeTailDef}");

                // Clear Vulnerable from Boss before Move checks
                if (aBeast.Creature.GetPower<VulnerablePower>() is { } vulnPwr)
                    await PowerCmd.Remove(vulnPwr);

                // 13b-2. F2 483b3706 & Cross-Version Scaling Audit Regression:
                //        Plain CalculatedVar scaling (NoEscape, BeatIntoShape, Synchronize),
                //        inverted-polarity / unread-constant / non-integer exclusions
                //        (NoEscape.DoomThreshold, TheBomb.Turns, HeavenlyDrill.Energy, PactsEnd.Cards,
                //         Tank decimal multipliers, KnifeTrap, MyShinies), HitCountVar non-double-scaling
                //        (TwinStrike), and wrapper-power preview/execution parity + zero temp-stat leak
                //        (DemonForm, Anticipate, Shroud, Friendship)!
                {
                    var zeroEnergyRes = new ResourceInfo { EnergySpent = 0, EnergyValue = 0, StarsSpent = 0, StarValue = 0 };

                    async Task ClearHandToDiscardAsync()
                    {
                        foreach (var c in p1.PlayerCombatState!.Hand.Cards.ToArray())
                            await CardPileCmd.Add(c, PileType.Discard, CardPilePosition.Bottom, null, true);
                    }

                    // (i) NoEscape HeadDouble (×2): CalculationBase 10->20, CalculationExtra 5->10, DoomThreshold stays 10;
                    //     on a 20-Doom target, CalculatedDoom previews & applies exact 40 (20 + 2*10), then restores cleanly!
                    await ClearHandToDiscardAsync();
                    if (aBeast.Creature.GetPower<DoomPower>() is { } oldDoom0)
                        await PowerCmd.Remove(oldDoom0);
                    await PowerCmd.Apply<DoomPower>(Choice, aBeast.Creature, 20m, p1.Creature, null, silent: true);

                    var noEscapeHead = aState.CreateCard<NoEscape>(p1);
                    await CardPileCmd.Add([noEscapeHead], p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                    await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                    noEscapeHead.UpdateDynamicVarPreview(CardPreviewMode.Normal, aBeast.Creature, noEscapeHead.DynamicVars);
                    Assert(noEscapeHead.DynamicVars.CalculationBase.BaseValue == 20m &&
                           noEscapeHead.DynamicVars.CalculationExtra.BaseValue == 10m &&
                           noEscapeHead.DynamicVars["DoomThreshold"].BaseValue == 10m &&
                           noEscapeHead.DynamicVars["CalculatedDoom"].PreviewValue == 40m,
                        $"HeadDouble NoEscape must scale Base 10->20, Extra 5->10, keep DoomThreshold=10, and preview 40 Doom on 20-Doom target; got Base={noEscapeHead.DynamicVars.CalculationBase.BaseValue}, Extra={noEscapeHead.DynamicVars.CalculationExtra.BaseValue}, Threshold={noEscapeHead.DynamicVars["DoomThreshold"].BaseValue}, Preview={noEscapeHead.DynamicVars["CalculatedDoom"].PreviewValue}");

                    await noEscapeHead.OnPlayWrapper(Choice, aBeast.Creature, isAutoPlay: false, twoEnergyRes, skipCardPileVisuals: true);
                    Assert(aBeast.Creature.GetPowerAmount<DoomPower>() == 60,
                        $"HeadDouble NoEscape on 20-Doom target must apply +40 Doom (total 60), got {aBeast.Creature.GetPowerAmount<DoomPower>()}");
                    Assert(noEscapeHead.Affliction == null &&
                           noEscapeHead.DynamicVars.CalculationBase.BaseValue == 10m &&
                           noEscapeHead.DynamicVars.CalculationExtra.BaseValue == 5m &&
                           noEscapeHead.DynamicVars["DoomThreshold"].BaseValue == 10m,
                        $"Played HeadDouble NoEscape must restore Base=10/Extra=5/Threshold=10, got {noEscapeHead.DynamicVars.CalculationBase.BaseValue}/{noEscapeHead.DynamicVars.CalculationExtra.BaseValue}/{noEscapeHead.DynamicVars["DoomThreshold"].BaseValue}");

                    // (ii) NoEscape TailHalf (÷2): CalculationBase 10->5, CalculationExtra 5->2, DoomThreshold stays 10;
                    //      on a 20-Doom target, CalculatedDoom previews & applies exact 9 (5 + 2*2), then restores cleanly!
                    await ClearHandToDiscardAsync();
                    if (aBeast.Creature.GetPower<DoomPower>() is { } oldDoom1)
                        await PowerCmd.Remove(oldDoom1);
                    await PowerCmd.Apply<DoomPower>(Choice, aBeast.Creature, 20m, p1.Creature, null, silent: true);

                    var anchorHead = aState.CreateCard<StrikeIronclad>(p1);
                    var noEscapeTail = aState.CreateCard<NoEscape>(p1);
                    await CardPileCmd.Add([anchorHead, noEscapeTail], p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                    await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                    noEscapeTail.UpdateDynamicVarPreview(CardPreviewMode.Normal, aBeast.Creature, noEscapeTail.DynamicVars);
                    Assert(noEscapeTail.DynamicVars.CalculationBase.BaseValue == 5m &&
                           noEscapeTail.DynamicVars.CalculationExtra.BaseValue == 2m &&
                           noEscapeTail.DynamicVars["DoomThreshold"].BaseValue == 10m &&
                           noEscapeTail.DynamicVars["CalculatedDoom"].PreviewValue == 9m,
                        $"TailHalf NoEscape must scale Base 10->5, Extra 5->2, keep DoomThreshold=10, and preview 9 Doom on 20-Doom target; got Base={noEscapeTail.DynamicVars.CalculationBase.BaseValue}, Extra={noEscapeTail.DynamicVars.CalculationExtra.BaseValue}, Threshold={noEscapeTail.DynamicVars["DoomThreshold"].BaseValue}, Preview={noEscapeTail.DynamicVars["CalculatedDoom"].PreviewValue}");

                    await noEscapeTail.OnPlayWrapper(Choice, aBeast.Creature, isAutoPlay: false, oneEnergyRes, skipCardPileVisuals: true);
                    Assert(aBeast.Creature.GetPowerAmount<DoomPower>() == 29,
                        $"TailHalf NoEscape on 20-Doom target must apply +9 Doom (total 29), got {aBeast.Creature.GetPowerAmount<DoomPower>()}");
                    Assert(noEscapeTail.Affliction == null &&
                           noEscapeTail.DynamicVars.CalculationBase.BaseValue == 10m &&
                           noEscapeTail.DynamicVars.CalculationExtra.BaseValue == 5m &&
                           noEscapeTail.DynamicVars["DoomThreshold"].BaseValue == 10m,
                        $"Played TailHalf NoEscape must restore Base=10/Extra=5/Threshold=10, got {noEscapeTail.DynamicVars.CalculationBase.BaseValue}/{noEscapeTail.DynamicVars.CalculationExtra.BaseValue}/{noEscapeTail.DynamicVars["DoomThreshold"].BaseValue}");

                    if (aBeast.Creature.GetPower<DoomPower>() is { } oldDoom2)
                        await PowerCmd.Remove(oldDoom2);

                    // (iii) Plain CalculatedVar cards: BeatIntoShape & Synchronize scale CalculationBase / CalculationExtra cleanly!
                    await ClearHandToDiscardAsync();
                    var beatHead = aState.CreateCard<BeatIntoShape>(p1);
                    var syncTail = aState.CreateCard<Synchronize>(p1);
                    await CardPileCmd.Add([beatHead, syncTail], p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                    await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                    Assert(beatHead.DynamicVars.CalculationBase.BaseValue == 10m &&
                           beatHead.DynamicVars.CalculationExtra.BaseValue == 10m,
                        $"HeadDouble BeatIntoShape must scale Base 5->10 & Extra 5->10, got {beatHead.DynamicVars.CalculationBase.BaseValue}/{beatHead.DynamicVars.CalculationExtra.BaseValue}");
                    Assert(syncTail.DynamicVars.CalculationBase.BaseValue == 0m &&
                           syncTail.DynamicVars.CalculationExtra.BaseValue == 1m,
                        $"TailHalf Synchronize must keep Base=0 & Extra=1, got {syncTail.DynamicVars.CalculationBase.BaseValue}/{syncTail.DynamicVars.CalculationExtra.BaseValue}");

                    await ClearHandToDiscardAsync();
                    var syncHead = aState.CreateCard<Synchronize>(p1);
                    var beatTail = aState.CreateCard<BeatIntoShape>(p1);
                    await CardPileCmd.Add([syncHead, beatTail], p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                    await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                    Assert(syncHead.DynamicVars.CalculationBase.BaseValue == 0m &&
                           syncHead.DynamicVars.CalculationExtra.BaseValue == 2m,
                        $"HeadDouble Synchronize must keep Base=0 & scale Extra 1->2, got {syncHead.DynamicVars.CalculationBase.BaseValue}/{syncHead.DynamicVars.CalculationExtra.BaseValue}");
                    Assert(beatTail.DynamicVars.CalculationBase.BaseValue == 2m &&
                           beatTail.DynamicVars.CalculationExtra.BaseValue == 2m,
                        $"TailHalf BeatIntoShape must scale Base 5->2 & Extra 5->2, got {beatTail.DynamicVars.CalculationBase.BaseValue}/{beatTail.DynamicVars.CalculationExtra.BaseValue}");

                    // (iv) Inverted-polarity / unread-constant / non-integer exclusions:
                    //      TheBomb (BombDamage scales, Turns stays 3), HeavenlyDrill (Energy stays 4),
                    //      PactsEnd (Cards stays 3), Tank (1.5m/0.5m untouched), KnifeTrap (CalculationExtra stays 1),
                    //      and dynamic MyShinies (Gold stays 25 on v114.0 without #if)!
                    await ClearHandToDiscardAsync();
                    var bombHead = aState.CreateCard<TheBomb>(p1);
                    var drillTail = aState.CreateCard<HeavenlyDrill>(p1);
                    var pactsTail = aState.CreateCard<PactsEnd>(p1);
                    var tankTail = aState.CreateCard<Tank>(p1);
                    var knifeTail = aState.CreateCard<KnifeTrap>(p1);
                    await CardPileCmd.Add([bombHead, drillTail, pactsTail, tankTail, knifeTail],
                        p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                    await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                    Assert(bombHead.DynamicVars["BombDamage"].BaseValue == 80m &&
                           bombHead.DynamicVars["Turns"].BaseValue == 3m,
                        $"HeadDouble TheBomb must scale BombDamage 40->80 while keeping Turns=3, got {bombHead.DynamicVars["BombDamage"].BaseValue}/{bombHead.DynamicVars["Turns"].BaseValue}");
                    Assert(drillTail.DynamicVars.Energy.BaseValue == 4m,
                        $"TailHalf HeavenlyDrill must keep Energy threshold=4, got {drillTail.DynamicVars.Energy.BaseValue}");
                    Assert(pactsTail.DynamicVars.Cards.BaseValue == 3m,
                        $"TailHalf PactsEnd must keep Exhaust Cards requirement=3, got {pactsTail.DynamicVars.Cards.BaseValue}");
                    Assert(tankTail.DynamicVars["DamageIncrease"].BaseValue == 1.5m &&
                           tankTail.DynamicVars["DamageDecrease"].BaseValue == 0.5m,
                        $"TailHalf Tank must preserve non-integer multipliers 1.5/0.5, got {tankTail.DynamicVars["DamageIncrease"].BaseValue}/{tankTail.DynamicVars["DamageDecrease"].BaseValue}");
                    Assert(knifeTail.DynamicVars.CalculationExtra.BaseValue == 1m,
                        $"TailHalf KnifeTrap must keep unread CalculationExtra=1, got {knifeTail.DynamicVars.CalculationExtra.BaseValue}");

                    // Also verify HeadDouble exclusion on HeavenlyDrill, PactsEnd, Tank, KnifeTrap, TheBomb TailHalf, and v114 MyShinies!
                    await ClearHandToDiscardAsync();
                    var drillHead = aState.CreateCard<HeavenlyDrill>(p1);
                    var bombTail = aState.CreateCard<TheBomb>(p1);
                    await CardPileCmd.Add([drillHead, bombTail], p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                    await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                    Assert(drillHead.DynamicVars.Energy.BaseValue == 4m,
                        $"HeadDouble HeavenlyDrill must keep Energy threshold=4, got {drillHead.DynamicVars.Energy.BaseValue}");
                    Assert(bombTail.DynamicVars["BombDamage"].BaseValue == 20m &&
                           bombTail.DynamicVars["Turns"].BaseValue == 3m,
                        $"TailHalf TheBomb must halve BombDamage 40->20 while keeping Turns=3, got {bombTail.DynamicVars["BombDamage"].BaseValue}/{bombTail.DynamicVars["Turns"].BaseValue}");

                    await ClearHandToDiscardAsync();
                    var tankHead = aState.CreateCard<Tank>(p1);
                    var knifeHead = aState.CreateCard<KnifeTrap>(p1);
                    var pactsHead = aState.CreateCard<PactsEnd>(p1);
                    await CardPileCmd.Add([tankHead], p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                    await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                    Assert(tankHead.DynamicVars["DamageIncrease"].BaseValue == 1.5m &&
                           tankHead.DynamicVars["DamageDecrease"].BaseValue == 0.5m,
                        $"HeadDouble Tank must preserve 1.5/0.5, got {tankHead.DynamicVars["DamageIncrease"].BaseValue}/{tankHead.DynamicVars["DamageDecrease"].BaseValue}");

                    await ClearHandToDiscardAsync();
                    await CardPileCmd.Add([knifeHead], p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                    await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                    Assert(knifeHead.DynamicVars.CalculationExtra.BaseValue == 1m,
                        $"HeadDouble KnifeTrap must keep CalculationExtra=1, got {knifeHead.DynamicVars.CalculationExtra.BaseValue}");

                    await ClearHandToDiscardAsync();
                    await CardPileCmd.Add([pactsHead], p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                    await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                    Assert(pactsHead.DynamicVars.Cards.BaseValue == 3m,
                        $"HeadDouble PactsEnd must keep Cards=3, got {pactsHead.DynamicVars.Cards.BaseValue}");

                    if (ModelDb.AllCards.FirstOrDefault(static c => c.Id.Entry == "MY_SHINIES") is { } myShiniesCanonical)
                    {
                        await ClearHandToDiscardAsync();
                        var shiniesHead = aState.CreateCard(myShiniesCanonical, p1);
                        await CardPileCmd.Add([shiniesHead], p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                        await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                        Assert(shiniesHead.DynamicVars["Gold"].BaseValue == 25m &&
                               shiniesHead.DynamicVars.CalculationBase.BaseValue == 1m &&
                               shiniesHead.DynamicVars.CalculationExtra.BaseValue == 1m,
                            $"HeadDouble MyShinies must keep Gold=25 and CalculatedHitCount Base/Extra=1/1, got Gold={shiniesHead.DynamicVars["Gold"].BaseValue}, Base={shiniesHead.DynamicVars.CalculationBase.BaseValue}, Extra={shiniesHead.DynamicVars.CalculationExtra.BaseValue}");
                    }

                    // (v) TwinStrike HitCountVar non-double-scaling guard: Damage doubles 5->10, HitCount stays 2 on v114.0 -> 20 dmg (not 40)!
                    await ClearHandToDiscardAsync();
                    var twinHead = aState.CreateCard<TwinStrike>(p1);
                    await CardPileCmd.Add([twinHead], p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                    await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                    if (twinHead.DynamicVars.TryGetValue("HitCount", out var twinHitsVar))
                    {
                        Assert(twinHitsVar.BaseValue == 2m,
                            $"HeadDouble TwinStrike must NOT double-scale HitCountVar on v114.0 (expected 2, got {twinHitsVar.BaseValue})");
                    }

                    int bossHpBeforeTwin = aBeast.Creature.CurrentHp;
                    await twinHead.OnPlayWrapper(Choice, aBeast.Creature, isAutoPlay: false, twoEnergyRes, skipCardPileVisuals: true);
                    Assert(aBeast.Creature.CurrentHp == bossHpBeforeTwin - 20,
                        $"HeadDouble TwinStrike must deal 20 damage (10x2, not 40), dealt {bossHpBeforeTwin - aBeast.Creature.CurrentHp}");

                    // (vi) Wrapper-power preview/execution parity & zero temporary-stat leak (DemonForm, Anticipate, Shroud, Friendship)!
                    await ClearHandToDiscardAsync();
                    var demonHead = aState.CreateCard<DemonForm>(p1);
                    await CardPileCmd.Add([demonHead], p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                    await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                    demonHead.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, demonHead.DynamicVars);
                    Assert(demonHead.DynamicVars["StrengthPower"].BaseValue == 6m &&
                           demonHead.DynamicVars["StrengthPower"].PreviewValue == 6m,
                        $"HeadDouble DemonForm must scale & preview 6 Strength/turn, got Base={demonHead.DynamicVars["StrengthPower"].BaseValue}, Preview={demonHead.DynamicVars["StrengthPower"].PreviewValue}");
                    await demonHead.OnPlayWrapper(Choice, null, isAutoPlay: false, threeEnergyRes, skipCardPileVisuals: true);
                    Assert(p1.Creature.GetPowerAmount<DemonFormPower>() == 6 &&
                           demonHead.DynamicVars["StrengthPower"].BaseValue == 3m,
                        $"HeadDouble DemonForm must apply 6 DemonFormPower and restore BaseValue=3, got Power={p1.Creature.GetPowerAmount<DemonFormPower>()}, Base={demonHead.DynamicVars["StrengthPower"].BaseValue}");
                    if (p1.Creature.GetPower<DemonFormPower>() is { } dfPwr)
                        await PowerCmd.Remove(dfPwr);

                    await ClearHandToDiscardAsync();
                    var antHead = aState.CreateCard<Anticipate>(p1);
                    await CardPileCmd.Add([antHead], p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                    await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                    antHead.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, antHead.DynamicVars);
                    Assert(antHead.DynamicVars.Dexterity.BaseValue == 4m &&
                           antHead.DynamicVars.Dexterity.PreviewValue == 4m,
                        $"HeadDouble Anticipate must scale & preview 4 temp Dexterity, got Base={antHead.DynamicVars.Dexterity.BaseValue}, Preview={antHead.DynamicVars.Dexterity.PreviewValue}");
                    await antHead.OnPlayWrapper(Choice, null, isAutoPlay: false, zeroEnergyRes, skipCardPileVisuals: true);
                    Assert(p1.Creature.GetPowerAmount<AnticipatePower>() == 4 &&
                           p1.Creature.GetPowerAmount<DexterityPower>() == 4 &&
                           antHead.DynamicVars.Dexterity.BaseValue == 2m,
                        $"HeadDouble Anticipate must grant 4 AnticipatePower + 4 Dexterity (no mismatch) and restore Base=2, got Ant={p1.Creature.GetPowerAmount<AnticipatePower>()}, Dex={p1.Creature.GetPowerAmount<DexterityPower>()}, Base={antHead.DynamicVars.Dexterity.BaseValue}");
                    await p1.Creature.GetPower<AnticipatePower>()!.AfterSideTurnEnd(Choice, CombatSide.Player, [p1.Creature]);
                    Assert(p1.Creature.GetPowerAmount<DexterityPower>() == 0 &&
                           p1.Creature.GetPower<AnticipatePower>() == null,
                        $"Anticipate turn-end revert must leave 0 permanent Dexterity leak, got Dex={p1.Creature.GetPowerAmount<DexterityPower>()}");

                    await ClearHandToDiscardAsync();
                    var shroudHead = aState.CreateCard<Shroud>(p1);
                    await CardPileCmd.Add([shroudHead], p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                    await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                    shroudHead.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, shroudHead.DynamicVars);
                    Assert(shroudHead.DynamicVars.Block.BaseValue == 6m &&
                           shroudHead.DynamicVars.Block.PreviewValue == 6m,
                        $"HeadDouble Shroud must scale & preview 6 Block/Doom, got Base={shroudHead.DynamicVars.Block.BaseValue}, Preview={shroudHead.DynamicVars.Block.PreviewValue}");
                    await shroudHead.OnPlayWrapper(Choice, null, isAutoPlay: false, twoEnergyRes, skipCardPileVisuals: true);
                    Assert(p1.Creature.GetPowerAmount<ShroudPower>() == 6 &&
                           shroudHead.DynamicVars.Block.BaseValue == 3m,
                        $"HeadDouble Shroud must apply 6 ShroudPower and restore Base=3, got Power={p1.Creature.GetPowerAmount<ShroudPower>()}, Base={shroudHead.DynamicVars.Block.BaseValue}");
                    if (p1.Creature.GetPower<ShroudPower>() is { } shPwr)
                        await PowerCmd.Remove(shPwr);

                    await ClearHandToDiscardAsync();
                    var friendHead = aState.CreateCard<Friendship>(p1);
                    await CardPileCmd.Add([friendHead], p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                    await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                    friendHead.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, friendHead.DynamicVars);
                    Assert(friendHead.DynamicVars["StrengthPower"].BaseValue == 4m &&
                           friendHead.DynamicVars["StrengthPower"].PreviewValue == 4m &&
                           friendHead.DynamicVars.Energy.BaseValue == 2m,
                        $"HeadDouble Friendship must preview & scale StrengthPower=4 and Energy=2, got Str={friendHead.DynamicVars["StrengthPower"].BaseValue}/{friendHead.DynamicVars["StrengthPower"].PreviewValue}, Energy={friendHead.DynamicVars.Energy.BaseValue}");
                    await friendHead.OnPlayWrapper(Choice, null, isAutoPlay: false, twoEnergyRes, skipCardPileVisuals: true);
                    Assert(p1.Creature.GetPowerAmount<StrengthPower>() == -4 &&
                           p1.Creature.GetPowerAmount<FriendshipPower>() == 2 &&
                           friendHead.DynamicVars["StrengthPower"].BaseValue == 2m &&
                           friendHead.DynamicVars.Energy.BaseValue == 1m,
                        $"HeadDouble Friendship must apply -4 Strength + 2 FriendshipPower and restore Base=2/1, got Str={p1.Creature.GetPowerAmount<StrengthPower>()}, Friend={p1.Creature.GetPowerAmount<FriendshipPower>()}, Base={friendHead.DynamicVars["StrengthPower"].BaseValue}/{friendHead.DynamicVars.Energy.BaseValue}");
                    if (p1.Creature.GetPower<StrengthPower>() is { } fStrPwr)
                        await PowerCmd.Remove(fStrPwr);
                    if (p1.Creature.GetPower<FriendshipPower>() is { } fPwr)
                        await PowerCmd.Remove(fPwr);

                    // Leave an encoded card in Hand so 13c genuinely tests turn-end flush cleanup!
                    await ClearHandToDiscardAsync();
                    await CardPileCmd.Add([aState.CreateCard<StrikeIronclad>(p1), aState.CreateCard<DefendIronclad>(p1)],
                        p1.PlayerCombatState.Hand, CardPilePosition.Bottom, null, true, true);
                    await aScribbles.ApplyAsciiEncodingToWholeHandAsync(p1);
                    Assert(p1.PlayerCombatState.Hand.Cards.Count == 2 &&
                           p1.PlayerCombatState.Hand.Cards.All(static c => c.Affliction is ThingsAsciiEncoded),
                        "Expected 2 encoded hand cards ready for 13c flush test.");
                }

                // 13c. Verify Turn-End cleanup clears unplayed ThingsAsciiEncoded WITHOUT triggering Scribbled/Collaged harvest!
                int bossStrBeforeFlush = aBeast.Creature.GetPowerAmount<StrengthPower>();
                int bossBlkBeforeFlush = aBeast.Creature.Block;
                await aScribbles.BeforeFlush(Choice, p1);
                Assert(p1.PlayerCombatState.Hand.Cards.All(static c => c.Affliction == null) &&
                       aBeast.Creature.GetPowerAmount<StrengthPower>() == bossStrBeforeFlush &&
                       aBeast.Creature.Block == bossBlkBeforeFlush,
                    "Turn-end flush must cleanly clear unplayed ThingsAsciiEncoded without triggering Scribbled/Collaged harvest!");

                // 13d. Move 1: ASCII_PULSE_MOVE -> 9x2 A0 sonic pulse + 1 Sloppy Doodle in Discard (no redundant pending encoded queue!)
                if (p1.Creature.Block > 0)
                    await CreatureCmd.LoseBlock(Choice, p1.Creature, p1.Creature.Block, null);
                int hpBeforeA1 = p1.Creature.CurrentHp;
                int discardBeforeA1 = p1.PlayerCombatState.DiscardPile.Cards.OfType<ThingsDoodleCard>().Count();
                await aBeast.NextMove.PerformMove(aTargets);
                Assert(p1.Creature.CurrentHp == hpBeforeA1 - AsciiImaginationForm.AsciiPulseDamage * AsciiImaginationForm.AsciiPulseHits,
                    $"ASCII_PULSE expected {AsciiImaginationForm.AsciiPulseDamage * AsciiImaginationForm.AsciiPulseHits} dmg, took {hpBeforeA1 - p1.Creature.CurrentHp}");
                Assert(p1.PlayerCombatState.DiscardPile.Cards.OfType<ThingsDoodleCard>().Count() == discardBeforeA1 + 1,
                    "ASCII_PULSE must add 1 ThingsDoodleCard to Discard!");
                aSm.OnMovePerformed(aBeast.NextMove);
                aBeast.RollMove(aTargets);
                Assert(aBeast.NextMove.Id == AsciiImaginationForm.TerminalOverflowMoveId,
                    $"Expected TERMINAL_OVERFLOW_MOVE next, got {aBeast.NextMove.Id}");

                // 13d-2. Verify Dynamic Boss Title across all 7 forms + NImaginationNameplateController 5-phase loop!
                Assert(aBeast.Title.GetFormattedText() == "字符之兽",
                    $"Ascii Form Boss Title must be '字符之兽', got '{aBeast.Title.GetFormattedText()}'");
                var nameCtrl = new NImaginationNameplateController();
                nameCtrl.StartMorph("想象之兽", "字符之兽", targetIsStyleName: true);
                Assert(nameCtrl.CurrentPhase == NameplateMorphPhase.ScrambleOld, "Morph must begin in ScrambleOld");
                string scrambleTxt = NImaginationNameplateController.ComputeMorphText(NameplateMorphPhase.ScrambleOld, 0.25f, 0.25f, "想象之兽", "字符之兽");
                Assert(scrambleTxt.Length == 4 && scrambleTxt != "想象之兽", $"ScrambleOld must mutate to 4-char gibberish, got '{scrambleTxt}'");
                nameCtrl.Advance(NImaginationNameplateController.ScrambleOldDuration + 0.05f);
                Assert(nameCtrl.CurrentPhase == NameplateMorphPhase.BackspaceDelete, "Must advance to BackspaceDelete");
                string delEnd = NImaginationNameplateController.ComputeMorphText(NameplateMorphPhase.BackspaceDelete, NImaginationNameplateController.BackspaceDeleteDuration * 0.92f, 0.70f, "想象之兽", "字符之兽");
                Assert(delEnd.Length <= 2 && (delEnd.EndsWith('_') || delEnd.EndsWith('|')), $"BackspaceDelete must erase down to cursor, got '{delEnd}'");
                nameCtrl.Advance(NImaginationNameplateController.BackspaceDeleteDuration);
                Assert(nameCtrl.CurrentPhase == NameplateMorphPhase.TypeNewGlitch, "Must advance to TypeNewGlitch");
                nameCtrl.Advance(NImaginationNameplateController.TypeNewGlitchDuration);
                Assert(nameCtrl.CurrentPhase == NameplateMorphPhase.ResolveNewName, "Must advance to ResolveNewName");
                nameCtrl.Advance(NImaginationNameplateController.ResolveNewNameDuration + 0.05f);
                Assert(nameCtrl.CurrentPhase == NameplateMorphPhase.Hold && nameCtrl.TargetName == "字符之兽",
                    $"After resolve must hold target '字符之兽', got phase={nameCtrl.CurrentPhase}, target='{nameCtrl.TargetName}'");
                nameCtrl.QueueFree();

                // 13e. Move 2: TERMINAL_OVERFLOW_MOVE -> 23 dmg + 26 Block + 1 Strength (A0) + reverse inside-out morph cleanly turns CRT+Fisheye OFF!
                if (aBeast.Creature.Block > 0)
                    await CreatureCmd.LoseBlock(Choice, aBeast.Creature, aBeast.Creature.Block, null);
                int hpBeforeA2 = p1.Creature.CurrentHp;
                int strBeforeA2 = aBeast.Creature.GetPowerAmount<StrengthPower>();
                await aBeast.NextMove.PerformMove(aTargets);
                int expectedA2Dmg = AsciiImaginationForm.TerminalOverflowDamage + strBeforeA2;
                Assert(p1.Creature.CurrentHp == hpBeforeA2 - expectedA2Dmg,
                    $"TERMINAL_OVERFLOW expected {expectedA2Dmg} dmg, took {hpBeforeA2 - p1.Creature.CurrentHp}");
                Assert(aBeast.Creature.Block == AsciiImaginationForm.TerminalOverflowBlock,
                    $"TERMINAL_OVERFLOW expected {AsciiImaginationForm.TerminalOverflowBlock} Block, got {aBeast.Creature.Block}");
                Assert(aBeast.Creature.GetPowerAmount<StrengthPower>() == strBeforeA2 + AsciiImaginationForm.SyntaxCompileStrength,
                    $"TERMINAL_OVERFLOW expected +{AsciiImaginationForm.SyntaxCompileStrength} Strength, got +{aBeast.Creature.GetPowerAmount<StrengthPower>() - strBeforeA2}");
                aSm.OnMovePerformed(aBeast.NextMove);
                aBeast.RollMove(aTargets);
                Assert(aBeast.ActiveFormId != AsciiImaginationForm.AsciiFormId &&
                       bg.StyleWaveActive && bg.ActiveImaginationStyleId == aBeast.ActiveFormId,
                    $"TERMINAL_OVERFLOW must switch cleanly out of Ascii Form, got form={aBeast.ActiveFormId}");
                Assert(bodyMorph.IsMorphActive &&
                       ImaginationCorridorStyleSpec.IsAsciiMotionMode(whaleMat!.GetShaderParameter("prev_motion_mode").AsSingle()) &&
                       !ImaginationCorridorStyleSpec.IsAsciiMotionMode(whaleMat!.GetShaderParameter("style_motion_mode").AsSingle()),
                    "TERMINAL_OVERFLOW must drive reverse inside-out body morph out of Ascii!");
                bodyMorph.StepDeterministic(bodyMorph.DurationSeconds);
                for (int step = 0; step < 30; step++)
                    bg._Process(0.06);
                Assert(bg.AsciiCrtIntensity <= 0.001f &&
                       !(bg.AsciiCrtOverlay?.Visible ?? false) &&
                       !(bg.AsciiCrtLowPerfFrameOverlay?.Visible ?? false),
                    $"Leaving Ascii Form must cleanly disable CRT overlay, got intensity={bg.AsciiCrtIntensity:F3}, stdVisible={bg.AsciiCrtOverlay?.Visible}, lowPerfVisible={bg.AsciiCrtLowPerfFrameOverlay?.Visible}");

                // 13g. Verify Ascii is a regular cyclable form (re-visited cleanly across subsequent rounds!)
                bool revisitedAscii = false;
                for (int sw = 0; sw < 20; sw++)
                {
                    int safety = 0;
                    string startForm = aBeast.ActiveFormId;
                    while (aBeast.ActiveFormId == startForm && safety++ < 6)
                    {
                        aSm.OnMovePerformed(aBeast.NextMove);
                        aBeast.RollMove(aTargets);
                    }
                    if (aBeast.ActiveFormId == AsciiImaginationForm.AsciiFormId)
                    {
                        revisitedAscii = true;
                        break;
                    }
                }
                Assert(revisitedAscii, "Ascii Form must remain a regular cyclable form and be revisited in GrabBag rotation!");

                ActionRoom = null;
                nodes.Clear();
                node.QueueFree();
                ActionSprites = [];
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;
                DeactivateSyntheticCombat();
                results.Add(new { asciiForm = "PASS", crtVerified = true, syntaxOrderVerified = true });
            }

            // 14. Realism Form (【现实主义形态】) Climax <=50% HP Next-Turn Trigger, Native 'realism' Spine Skin,
            //     Stormy Atlantic Coast Stage, MotionMode 7.0 & ThingsDisenchantedPower 7-Stat Zero-Loss Suppression Suite!
            {
                var (rState, rBeast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-realism-e2e");
                var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, rBeast.Creature);
                var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
                node.Position = new Vector2(1290f, 770f);
                ActionRoom = null;
                nodes.Add(node);
                room.AddChild(node);
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;

                var sprite = visuals.GetNode<Node2D>("Visuals");
                sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                ActionSprites = [sprite];
                var animator = rBeast.GenerateAnimator(new MegaSprite(sprite));
                typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(node, animator);

                bg.RefreshBindingsAndApply();
                await rBeast.BeforeCombatStart();

                var p1 = rState.Players[0];
                var rSm = rBeast.MoveStateMachine!;
                var rTargets = rState.PlayerCreatures.ToArray();

                Assert(!rBeast.HasTriggeredRealism && !rBeast.HasPendingRealismSwitch && !ThingsDisenchantedPower.IsActiveInCombat(rState),
                    "Realism climax must start unarmed and Disenchanted inactive at full HP!");

                // Stack ALL 7 vanilla stat powers across Player and Boss BEFORE entering Realism!
                await PowerCmd.Apply<StrengthPower>(Choice, p1.Creature, 5m, p1.Creature, null, silent: true);
                await PowerCmd.Apply<DexterityPower>(Choice, p1.Creature, 4m, p1.Creature, null, silent: true);
                await PowerCmd.Apply<FocusPower>(Choice, p1.Creature, 4m, p1.Creature, null, silent: true);
                await PowerCmd.Apply<VigorPower>(Choice, p1.Creature, 6m, p1.Creature, null, silent: true);
                await PowerCmd.Apply<VulnerablePower>(Choice, p1.Creature, 2m, rBeast.Creature, null, silent: true);
                await PowerCmd.Apply<WeakPower>(Choice, p1.Creature, 2m, rBeast.Creature, null, silent: true);
                await PowerCmd.Apply<FrailPower>(Choice, p1.Creature, 2m, rBeast.Creature, null, silent: true);
                await PowerCmd.Apply<StrengthPower>(Choice, rBeast.Creature, 8m, rBeast.Creature, null, silent: true);
                await PowerCmd.Apply<VulnerablePower>(Choice, rBeast.Creature, 2m, p1.Creature, null, silent: true);
                await PowerCmd.Apply<WeakPower>(Choice, rBeast.Creature, 2m, p1.Creature, null, silent: true);

                var frostOrb = (FrostOrb)ModelDb.Orb<FrostOrb>().ToMutable();
                frostOrb.Owner = p1;
                decimal prePlayerDmg = Hook.ModifyDamage(rState.RunState, rState, rBeast.Creature, p1.Creature, 12m, ValueProp.Move, null, null, ModifyDamageHookType.All, CardPreviewMode.Normal, out _);
                decimal preBossDmg = Hook.ModifyDamage(rState.RunState, rState, p1.Creature, rBeast.Creature, 25m, ValueProp.Move, null, null, ModifyDamageHookType.All, CardPreviewMode.Normal, out _);
                decimal prePlayerBlock = Hook.ModifyBlock(rState, p1.Creature, 10m, ValueProp.Move, null, null, out _);
                decimal preFrostVal = Hook.ModifyOrbValue(rState, frostOrb, 2m);
                Assert(prePlayerDmg != 12m && preBossDmg != 25m && prePlayerBlock != 10m && preFrostVal == 6m,
                    $"Pre-Realism stats must modify values (pDmg={prePlayerDmg}, bDmg={preBossDmg}, blk={prePlayerBlock}, frost={preFrostVal})");

                // Drop Boss HP <= 50%: MUST arm _pendingRealismSwitch WITHOUT interrupting mid-player-turn!
                int targetHp = rBeast.Creature.MaxHp / 2;
                int drop = rBeast.Creature.CurrentHp - targetHp;
                rBeast.Creature.SetCurrentHpInternal(targetHp);
                await rBeast.AfterCurrentHpChanged(rBeast.Creature, -drop);
                Assert(rBeast.HasPendingRealismSwitch && !rBeast.HasTriggeredRealism &&
                       rBeast.ActiveFormId == StarryNightImaginationForm.StarryNightFormId,
                    $"Crossing <=50% HP must arm pending Realism switch for next turn start without mid-turn interrupt! pending={rBeast.HasPendingRealismSwitch}, form={rBeast.ActiveFormId}");

                // Next player turn start (after PrepareForNextTurn/RollMove): MUST deterministically snap into Realism M1 (COLD_TIDE_MOVE)!
                await rBeast.AfterSideTurnStart(CombatSide.Player, rState.Creatures.ToList(), rState);
                Assert(rBeast.ActiveFormId == RealismImaginationForm.RealismFormId &&
                       rBeast.NextMove.Id == RealismImaginationForm.ColdTideMoveId &&
                       rBeast.HasTriggeredRealism && !rBeast.HasPendingRealismSwitch,
                    $"AfterSideTurnStart(Player) must snap cleanly into Realism M1 (COLD_TIDE_MOVE), got form={rBeast.ActiveFormId}, move={rBeast.NextMove.Id}");

                var disenchanted = rBeast.Creature.GetPower<ThingsDisenchantedPower>();
                Assert(disenchanted != null && disenchanted.Amount == 1 && ThingsDisenchantedPower.IsActiveInCombat(rState),
                    "Entering Realism must apply ThingsDisenchantedPower(1)!");

                // Verify native Spine 'realism' skin, shader MotionMode 7.0, and NRealismTheatreStage!
                var rawSkel = sprite.Call("get_skeleton").AsGodotObject();
                var rawSkin = rawSkel?.Call("get_skin").AsGodotObject();
                string activeSkinName = rawSkin?.Call("get_name").AsString() ?? string.Empty;
                Assert(activeSkinName == "realism", $"Expected native Spine skin 'realism', got '{activeSkinName}'");
                var whaleMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;
                Assert(whaleMat != null && ImaginationCorridorStyleSpec.IsRealismMotionMode(whaleMat.GetShaderParameter("style_motion_mode").AsSingle()),
                    $"Expected style_motion_mode == 7.0 on whale shader, got {whaleMat?.GetShaderParameter("style_motion_mode").AsSingle()}");
                var corridorMat = GetCorridorInteriorMaterial(bg, "RealismForm");
                Assert(ImaginationCorridorStyleSpec.IsRealismMotionMode(corridorMat.GetShaderParameter("style_motion_mode").AsSingle()),
                    $"Expected style_motion_mode == 7.0 on corridor shader, got {corridorMat.GetShaderParameter("style_motion_mode").AsSingle()}");
                bg.SetDeterministicTime(1.5f);
                bg._Process(0.05);
                Assert(bg.RealismTheatreStage != null && bg.RealismTheatreStage.ActivePropCount > 0,
                    $"Expected live NRealismTheatreStage active props > 0, got {bg.RealismTheatreStage?.ActivePropCount}");

                // Verify ALL 7 vanilla stat powers are suppressed to EXACT bare math (zero decimal truncation, zero negative Focus loss, zero stack mutation!)
                decimal midPlayerDmg = Hook.ModifyDamage(rState.RunState, rState, rBeast.Creature, p1.Creature, 12m, ValueProp.Move, null, null, ModifyDamageHookType.All, CardPreviewMode.Normal, out _);
                decimal midBossDmg = Hook.ModifyDamage(rState.RunState, rState, p1.Creature, rBeast.Creature, 25m, ValueProp.Move, null, null, ModifyDamageHookType.All, CardPreviewMode.Normal, out _);
                decimal midPlayerBlock = Hook.ModifyBlock(rState, p1.Creature, 10m, ValueProp.Move, null, null, out _);
                decimal midFrostPos = Hook.ModifyOrbValue(rState, frostOrb, 2m);
                Assert(midPlayerDmg == 12m, $"Disenchanted player damage must be exact bare 12m, got {midPlayerDmg}");
                Assert(midBossDmg == 25m, $"Disenchanted boss damage must be exact bare 25m, got {midBossDmg}");
                Assert(midPlayerBlock == 10m, $"Disenchanted player block must be exact bare 10m, got {midPlayerBlock}");
                Assert(midFrostPos == 2m, $"Disenchanted Frost (+4 Focus) must be exact bare 2m, got {midFrostPos}");

                // Negative Focus regression (-5 Focus must STILL yield exact bare 2m, never clamped to 0!)
                await PowerCmd.Apply<FocusPower>(Choice, p1.Creature, -9m, p1.Creature, null, silent: true); // 4 - 9 = -5 Focus
                Assert(p1.Creature.GetPowerAmount<FocusPower>() == -5, "Negative Focus setup failed");
                decimal midFrostNeg = Hook.ModifyOrbValue(rState, frostOrb, 2m);
                Assert(midFrostNeg == 2m, $"Disenchanted Frost (-5 Focus) must be exact bare 2m (zero clamp loss!), got {midFrostNeg}");
                await PowerCmd.Apply<FocusPower>(Choice, p1.Creature, 9m, p1.Creature, null, silent: true); // restore +4 Focus

                // Vigor preservation check: attacking while Disenchanted must NOT consume Vigor stacks!
                var vigorPower = p1.Creature.GetPower<VigorPower>()!;
                await vigorPower.BeforeAttack(new AttackCommand(12m));
                Assert(p1.Creature.GetPowerAmount<VigorPower>() == 6,
                    $"Vigor must remain unconsumed (6) while Disenchanted, got {p1.Creature.GetPowerAmount<VigorPower>()}");

                // Verify rebalanced A0 Realism base damages (13 / 26; retired RealityCrush remains 18) and Blocks (11 / 18) and execute both moves (M1 COLD_TIDE -> M2 ABYSSAL_BREACH -> switches out!)
                Assert(RealismImaginationForm.RealityCrushDamage == 18 &&
                       RealismImaginationForm.ColdTideDamage == 13 &&
                       RealismImaginationForm.AbyssalBreachDamage == 26 &&
                       RealismImaginationForm.ColdTideBlock == 11 &&
                       RealismImaginationForm.AbyssalBreachBlock == 18,
                    $"A0 Realism base stats expected dmg 18/13/26 & blk 11/18, got dmg={RealismImaginationForm.RealityCrushDamage}/{RealismImaginationForm.ColdTideDamage}/{RealismImaginationForm.AbyssalBreachDamage}, blk={RealismImaginationForm.ColdTideBlock}/{RealismImaginationForm.AbyssalBreachBlock}");
                ActionClock = 0;
                int hpBeforeR1 = p1.Creature.CurrentHp;
                int doodlesBefore = p1.PlayerCombatState!.DiscardPile.Cards.Count(c => c is ThingsDoodleCard);
                await rBeast.NextMove.PerformMove(rTargets);
                int doodlesAfter = p1.PlayerCombatState!.DiscardPile.Cards.Count(c => c is ThingsDoodleCard);
                Assert(hpBeforeR1 - p1.Creature.CurrentHp == RealismImaginationForm.ColdTideDamage * RealismImaginationForm.ColdTideHits,
                    $"COLD_TIDE_MOVE under Disenchanted expected bare {RealismImaginationForm.ColdTideDamage * RealismImaginationForm.ColdTideHits} dmg, took {hpBeforeR1 - p1.Creature.CurrentHp}");
                Assert(rBeast.Creature.Block == RealismImaginationForm.ColdTideBlock,
                    $"COLD_TIDE_MOVE expected {RealismImaginationForm.ColdTideBlock} Block, got {rBeast.Creature.Block}");
                Assert(doodlesAfter == doodlesBefore + 1, "COLD_TIDE_MOVE must add 1 ThingsDoodleCard to Discard!");
                rSm.OnMovePerformed(rBeast.NextMove);
                rBeast.RollMove(rTargets);
                Assert(rBeast.NextMove.Id == RealismImaginationForm.AbyssalBreachMoveId, $"Expected ABYSSAL_BREACH_MOVE, got {rBeast.NextMove.Id}");

                ActionClock = 0;
                int hpBeforeR2 = p1.Creature.CurrentHp;
                int blkBeforeR2 = rBeast.Creature.Block;
                await rBeast.NextMove.PerformMove(rTargets);
                Assert(hpBeforeR2 - p1.Creature.CurrentHp == RealismImaginationForm.AbyssalBreachDamage,
                    $"ABYSSAL_BREACH_MOVE under Disenchanted expected bare {RealismImaginationForm.AbyssalBreachDamage} dmg, took {hpBeforeR2 - p1.Creature.CurrentHp}");
                Assert(rBeast.Creature.Block - blkBeforeR2 == RealismImaginationForm.AbyssalBreachBlock,
                    $"ABYSSAL_BREACH_MOVE expected +{RealismImaginationForm.AbyssalBreachBlock} Block, gained {rBeast.Creature.Block - blkBeforeR2}");
                rSm.OnMovePerformed(rBeast.NextMove);
                rBeast.RollMove(rTargets);
                Assert(rBeast.ActiveFormId != RealismImaginationForm.RealismFormId &&
                       rBeast.Creature.GetPower<ThingsDisenchantedPower>() == null &&
                       !ThingsDisenchantedPower.IsActiveInCombat(rState),
                    $"ABYSSAL_BREACH must exit Realism cleanly and remove ThingsDisenchantedPower, got form={rBeast.ActiveFormId}");

                // Verify 100% lossless stat restoration after leaving Realism!
                Assert(p1.Creature.GetPowerAmount<StrengthPower>() == 5 &&
                       p1.Creature.GetPowerAmount<DexterityPower>() == 4 &&
                       p1.Creature.GetPowerAmount<FocusPower>() == 4 &&
                       p1.Creature.GetPowerAmount<VigorPower>() == 6 &&
                       p1.Creature.GetPowerAmount<VulnerablePower>() == 2 &&
                       p1.Creature.GetPowerAmount<WeakPower>() == 2 &&
                       p1.Creature.GetPowerAmount<FrailPower>() == 2 &&
                       rBeast.Creature.GetPowerAmount<StrengthPower>() == 8,
                    "Exiting Realism must preserve 100% of all 7 stat stacks unmutated!");
                decimal postFrostVal = Hook.ModifyOrbValue(rState, frostOrb, 2m);
                decimal postPlayerBlock = Hook.ModifyBlock(rState, p1.Creature, 10m, ValueProp.Move, null, null, out _);
                Assert(postFrostVal == 6m && postPlayerBlock == prePlayerBlock,
                    $"Exiting Realism must immediately restore live stat math (frost={postFrostVal}, blk={postPlayerBlock}, expBlk={prePlayerBlock})!");

                ActionRoom = null;
                nodes.Clear();
                node.QueueFree();
                ActionSprites = [];
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;
                DeactivateSyntheticCombat();
                results.Add(new { realismForm = "PASS", disenchanted7StatsVerified = true, halfHpClimaxVerified = true });
            }

            // 5. Bilingual localization check (zhs & eng)
            {
                string prevLang = SaveManager.Instance.SettingsSave.Language ?? "eng";
                foreach (var (lang, expBoss, expPower, expCard, expAff, expCollage, expSnip, expDecon, expCleave, expBlank, expInkMove, expPurity, expAeroMove, expMaximalism, expMaxMove, expEncoded, expAsciiMove, expDisenchanted, expRealismMove, expStarryName, expAsciiName, expRealismName) in new[]
                {
                    ("zhs", "想象之兽", "流笔星潮", "潦草涂鸦", "涂鸦", "拼贴", "剪开", "解构", "错位斩", "留白", "泼墨", "纯净", "水波", "极繁主义", "炫宝", "字符化", "脉冲", "祛魅", "重压", "星夜之兽", "字符之兽", "现实之兽"),
                    ("eng", "Beast of Imagination", "Flowing Scribbles", "Sloppy Doodle", "Scribbled", "Collaged", "Snip", "Deconstructed", "Skew Slash", "Blank Space", "Ink Splash", "Purity", "Ripple", "Maximalism", "Show Off", "Encoded", "Pulse", "Disenchanted", "Cold Impact", "Beast of Starry Night", "Beast of ASCII", "Beast of Realism"),
                })
                {
                    SaveManager.Instance.SettingsSave.Language = lang;
                    LocManager.Instance.SetLanguage(lang);
                    Assert(new LocString("monsters", "THINGS_IMAGINATION_BEAST.name").GetFormattedText() == expBoss, $"[{lang}] Boss name mismatch");
                    Assert(new LocString("monsters", "THINGS_IMAGINATION_BEAST.formName.starry_night").GetFormattedText() == expStarryName, $"[{lang}] StarryNight formName mismatch");
                    Assert(new LocString("monsters", "THINGS_IMAGINATION_BEAST.formName.ascii").GetFormattedText() == expAsciiName, $"[{lang}] Ascii formName mismatch");
                    Assert(new LocString("monsters", "THINGS_IMAGINATION_BEAST.formName.realism").GetFormattedText() == expRealismName, $"[{lang}] Realism formName mismatch");
                    foreach (string fid in new[] { "starry_night", "collage", "picasso", "inkwash", "aero", "maximalist", "ascii", "realism" })
                    {
                        Assert(!string.IsNullOrWhiteSpace(new LocString("monsters", $"THINGS_IMAGINATION_BEAST.formName.{fid}").GetFormattedText()),
                            $"[{lang}] Missing formName.{fid}");
                    }
                    Assert(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.REALITY_CRUSH.title").GetFormattedText() == expRealismMove, $"[{lang}] REALITY_CRUSH title mismatch");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.COLD_TIDE.title").GetRawText()), $"[{lang}] Missing COLD_TIDE title");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.ABYSSAL_BREACH.title").GetRawText()), $"[{lang}] Missing ABYSSAL_BREACH title");
                    Assert(new LocString("powers", "THINGS_DISENCHANTED_POWER.title").GetFormattedText() == expDisenchanted, $"[{lang}] Disenchanted power title mismatch");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("powers", "THINGS_DISENCHANTED_POWER.description").GetRawText()), $"[{lang}] Missing THINGS_DISENCHANTED_POWER.description");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("powers", "THINGS_DISENCHANTED_POWER.smartDescription").GetRawText()), $"[{lang}] Missing THINGS_DISENCHANTED_POWER.smartDescription");
                    Assert(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.SCISSOR_SNIP.title").GetFormattedText() == expSnip, $"[{lang}] SCISSOR_SNIP title mismatch");
                    Assert(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.PERSPECTIVE_CLEAVE.title").GetFormattedText() == expCleave, $"[{lang}] PERSPECTIVE_CLEAVE title mismatch");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.CUBIST_FACET.title").GetRawText()), $"[{lang}] Missing CUBIST_FACET title");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.PRISM_REFRACT.title").GetRawText()), $"[{lang}] Missing PRISM_REFRACT title");
                    Assert(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.INK_CALLIGRAPHY.title").GetFormattedText() == expInkMove, $"[{lang}] INK_CALLIGRAPHY title mismatch");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.CLOUD_BLANK.title").GetRawText()), $"[{lang}] Missing CLOUD_BLANK title");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.WATERFALL_INK.title").GetRawText()), $"[{lang}] Missing WATERFALL_INK title");
                    Assert(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.AQUA_RIPPLE.title").GetFormattedText() == expAeroMove, $"[{lang}] AQUA_RIPPLE title mismatch");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.GLASS_AURORA.title").GetRawText()), $"[{lang}] Missing GLASS_AURORA title");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.BUBBLE_CASCADE.title").GetRawText()), $"[{lang}] Missing BUBBLE_CASCADE title");
                    Assert(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.GILDED_MENAGERIE.title").GetFormattedText() == expMaxMove, $"[{lang}] GILDED_MENAGERIE title mismatch");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.WUNDERKAMMER_HOARD.title").GetRawText()), $"[{lang}] Missing WUNDERKAMMER_HOARD title");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.KALEIDOSCOPE_FINALE.title").GetRawText()), $"[{lang}] Missing KALEIDOSCOPE_FINALE title");
                    Assert(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.ASCII_PULSE.title").GetFormattedText() == expAsciiMove, $"[{lang}] ASCII_PULSE title mismatch");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.SYNTAX_COMPILE.title").GetRawText()), $"[{lang}] Missing SYNTAX_COMPILE title");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("monsters", "THINGS_IMAGINATION_BEAST.moves.TERMINAL_OVERFLOW.title").GetRawText()), $"[{lang}] Missing TERMINAL_OVERFLOW title");
                    Assert(new LocString("powers", "THINGS_FLOWING_SCRIBBLES_POWER.title").GetFormattedText() == expPower, $"[{lang}] Power title mismatch");
                    Assert(!new LocString("powers", "THINGS_FLOWING_SCRIBBLES_POWER.description").GetFormattedText().Contains("50%"),
                        $"[{lang}] Power description must not mention removed 50% HP surge!");
                    foreach (string scribbleSuffix in new[]
                    {
                        "smartDescription", "starryDescription", "collageDescription",
                        "picassoDescription", "inkwashDescription", "aeroDescription",
                        "maximalistDescription", "asciiDescription",
                        "realismDescription",
                    })
                    {
                        var loc = new LocString("powers", $"THINGS_FLOWING_SCRIBBLES_POWER.{scribbleSuffix}");
                        loc.Add("PaintPct", 33);
                        loc.Add("BlockGain", 3);
                        loc.Add("StrengthGain", 1);
                        string rendered = loc.GetFormattedText();
                        Assert(!string.IsNullOrWhiteSpace(rendered) && !rendered.Contains('{') && !rendered.Contains('}'),
                            $"[{lang}] Bad THINGS_FLOWING_SCRIBBLES_POWER.{scribbleSuffix}: {rendered}");
                    }
                    Assert(ModelDb.Power<ThingsFlowingScribblesPower>().HoverTips.Count() == 1,
                        $"[{lang}] Canonical FlowingScribbles should emit 0 ExtraHoverTips");
                    Assert(ModelDb.Power<ThingsDisenchantedPower>().HoverTips.Count() == 1,
                        $"[{lang}] Disenchanted should emit 0 ExtraHoverTips");
                    Assert(new LocString("powers", "THINGS_PURITY_POWER.title").GetFormattedText() == expPurity, $"[{lang}] Purity power title mismatch");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("powers", "THINGS_PURITY_POWER.description").GetRawText()), $"[{lang}] Missing THINGS_PURITY_POWER.description");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("powers", "THINGS_PURITY_POWER.smartDescription").GetRawText()), $"[{lang}] Missing THINGS_PURITY_POWER.smartDescription");
                    Assert(new LocString("powers", "THINGS_MAXIMALISM_POWER.title").GetFormattedText() == expMaximalism, $"[{lang}] Maximalism power title mismatch");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("powers", "THINGS_MAXIMALISM_POWER.description").GetRawText()), $"[{lang}] Missing THINGS_MAXIMALISM_POWER.description");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("powers", "THINGS_MAXIMALISM_POWER.smartDescription").GetRawText()), $"[{lang}] Missing THINGS_MAXIMALISM_POWER.smartDescription");
                    Assert(new LocString("cards", "THINGS_DOODLE_CARD.title").GetFormattedText() == expCard, $"[{lang}] Card title mismatch");
                    Assert(new LocString("afflictions", "THINGS_SCRIBBLED.title").GetFormattedText() == expAff, $"[{lang}] Affliction title mismatch");
                    Assert(new LocString("afflictions", "THINGS_COLLAGED.title").GetFormattedText() == expCollage, $"[{lang}] Collaged title mismatch");
                    Assert(new LocString("afflictions", "THINGS_DECONSTRUCTED.title").GetFormattedText() == expDecon, $"[{lang}] Deconstructed title mismatch");
                    Assert(new LocString("afflictions", "THINGS_BLANK_SPACE.title").GetFormattedText() == expBlank, $"[{lang}] BlankSpace title mismatch");
                    Assert(new LocString("afflictions", "THINGS_ASCII_ENCODED.title").GetFormattedText() == expEncoded, $"[{lang}] AsciiEncoded title mismatch");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("afflictions", "THINGS_ASCII_ENCODED.description").GetRawText()), $"[{lang}] Missing THINGS_ASCII_ENCODED.description");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("afflictions", "THINGS_ASCII_ENCODED.badge.head").GetRawText()), $"[{lang}] Missing THINGS_ASCII_ENCODED.badge.head");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("afflictions", "THINGS_ASCII_ENCODED.badge.tail").GetRawText()), $"[{lang}] Missing THINGS_ASCII_ENCODED.badge.tail");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("afflictions", "THINGS_BLANK_SPACE.effect.attack").GetRawText()), $"[{lang}] Missing THINGS_BLANK_SPACE.effect.attack");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("afflictions", "THINGS_BLANK_SPACE.effect.defense").GetRawText()), $"[{lang}] Missing THINGS_BLANK_SPACE.effect.defense");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("afflictions", "THINGS_DECONSTRUCTED.badge.portrait").GetRawText()), $"[{lang}] Missing THINGS_DECONSTRUCTED.badge.portrait");
                    Assert(!string.IsNullOrWhiteSpace(new LocString("afflictions", "THINGS_DECONSTRUCTED.badge.description").GetRawText()), $"[{lang}] Missing THINGS_DECONSTRUCTED.badge.description");
                    for (int k = 0; k < ThingsCollaged.ScrapKindCount; k++)
                    {
                        string scrapKey = ThingsCollaged.GetScrapLocKey((CollageScrapKind)k);
                        Assert(!string.IsNullOrWhiteSpace(new LocString("afflictions", scrapKey).GetRawText()),
                            $"[{lang}] Missing {scrapKey}");
                    }
                }
                SaveManager.Instance.SettingsSave.Language = prevLang;
                LocManager.Instance.SetLanguage(prevLang);
            }

            // 6. Out-of-band preview/advisor FollowUpState.GetNextState safety (F2 desync regression)
            await VerifyOutOfBandRouterPeekSafetyAsync();
            results.Add(new { outOfBandRouterPeekSafety = "PASS" });

            // 7. 8-form flashback death animation unit/regression assertions
            VerifyImaginationDeathFlashbackAssertions();
            results.Add(new { deathFlashbackAssertions = "PASS" });
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        File.WriteAllText(Path.Combine(output, "measurements.json"),
            JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print("ThingsImaginationBeast action regression: PASS");
    }

    private async Task RenderImaginationBeastPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "preview");
        Directory.CreateDirectory(output);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var (state, beast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-preview");
        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        const string bgPath = "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;

        // Add Boss whale on right side of the arched Journey corridor
        var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, beast.Creature);
        var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
        node.Position = new Vector2(1290f, 770f);

        // Also add Ironclad player on the left for true combat framing & scale grounding!
        var playerNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(playerNode, state.Players[0].Creature);
        var playerVisuals = state.Players[0].Character.CreateVisuals();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(playerNode, playerVisuals);
        playerNode.Position = new Vector2(470f, 785f);

        var harmony = new Harmony("ThingsImaginationBeast.PreviewRender");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ImaginationBeastCreatureNode)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        PatchScribbledCardHooks(harmony);

        try
        {
            ActionRoom = null;
            nodes.Add(playerNode);
            nodes.Add(node);
            room.AddChild(playerNode);
            room.AddChild(node);
            for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ActionRoom = room;

            bg.SetMood(JourneySkyMood.Daylight, instant: true);
            bg.SetVanGoghSky(false, 0f, surge: 0f, instant: true, fadeSeconds: 0f);
            bg.RefreshBindingsAndApply();

            var sprite = visuals.GetNode<Node2D>("Visuals");
            sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            ActionSprites = [sprite];

            var stateDisplay = (NCreatureStateDisplay?)typeof(NCreature)
                .GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(node);
            var refreshValues = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            NImaginationNameplateController? nameplateCtrl = stateDisplay != null
                ? NImaginationNameplateController.EnsureAttached(stateDisplay, beast.Creature)
                : null;
            nameplateCtrl?.SetDeterministicMorphProgress(
                StarryNightImaginationForm.StarryNightFormId,
                "想象之兽",
                "星夜之兽",
                NImaginationNameplateController.TotalMorphDuration + 0.5f,
                targetIsStyleName: true);

            await beast.BeforeCombatStart();
            if (stateDisplay != null)
            {
                stateDisplay.Modulate = Colors.White;
                refreshValues?.Invoke(stateDisplay, null);
            }
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
            var skeleton = sprite.Call("get_skeleton").AsGodotObject()!;
            var animState = sprite.Call("get_animation_state").AsGodotObject()!;
            var whaleMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;

            const float fps = 20f;
            const float dt = 1f / fps;
            float simTime = 0f;
            int globalFrame = 0;
            var manifest = new List<object>();
            var closeupRect = new Rect2I(720, 110, 1080, 608);
            bool firstAnimatedSeg = true;

            var activeStarryVfx = new List<(Node2D Node, float Start, float Dur, Action<float> SetProg)>();
            void SpawnStarryPreviewVfx(Node2D vfxNode, float dur, Action<float> setProg)
            {
                setProg(0f);
                room.AddChild(vfxNode);
                activeStarryVfx.Add((vfxNode, simTime, dur, setProg));
            }
            void StepStarryPreviewVfx()
            {
                for (int vi = activeStarryVfx.Count - 1; vi >= 0; vi--)
                {
                    var item = activeStarryVfx[vi];
                    if (!GodotObject.IsInstanceValid(item.Node))
                    {
                        activeStarryVfx.RemoveAt(vi);
                        continue;
                    }
                    float p = (simTime - item.Start) / item.Dur;
                    if (p >= 1.0f)
                    {
                        item.Node.QueueFree();
                        activeStarryVfx.RemoveAt(vi);
                    }
                    else
                    {
                        item.SetProg(p);
                    }
                }
            }

            async Task CaptureSegment(
                string segId,
                string label,
                string animName,
                float playDuration,
                bool loop,
                bool saveCloseup,
                Func<float, Task>? onTime = null,
                (float atT, string fullName)? saveFullStill = null)
            {
                if (firstAnimatedSeg)
                {
                    animState.Call("clear_tracks");
                    skeleton.Call("set_to_setup_pose");
                    using Variant entryVar = animState.Call("set_animation", animName, loop, 0);
                    entryVar.AsGodotObject()!.Call("set_mix_duration", 0f);
                    firstAnimatedSeg = false;
                }
                else
                {
                    // True live Spine 0.15s crisp combat crossfade matching imagination_beast_skel_data.tres
                    using Variant entryVar = animState.Call("set_animation", animName, loop, 0);
                    entryVar.AsGodotObject()!.Call("set_mix_duration", 0.15f);
                }

                using Variant curVar = animState.Call("get_current", 0);
                float clipEnd = curVar.AsGodotObject()!.Call("get_animation_end").AsSingle();
                float dur = playDuration > 0f ? playDuration : clipEnd;

                int steps = Math.Max(1, (int)Math.Ceiling(dur * fps));
                float prevT = 0f;
                bool savedStill = false;
                for (int s = 0; s < steps; s++)
                {
                    float t = Math.Min(s * dt, dur);
                    if (onTime != null)
                        await onTime(t);
                    float stepDt = s == 0 ? dt : Math.Max(0.0001f, t - prevT);
                    simTime += stepDt;
                    sprite.Call("update_skeleton", stepDt);
                    bg.SetDeterministicTime(simTime);
                    bg._Process(dt);
                    if (node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName) is { } starryAura)
                        starryAura.SetDeterministicTime(simTime);
                    whaleMat?.SetShaderParameter("time_sec", simTime);
                    whaleMat?.SetShaderParameter("starry_intensity", bg.VanGoghSkyCurrentProgress);
                    whaleMat?.SetShaderParameter("paint_surge", bg.VanGoghSkySurge);
                    StepStarryPreviewVfx();
                    prevT = t;
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using var fullImg = viewport.GetTexture().GetImage();
                    if (saveFullStill.HasValue && !savedStill && t >= saveFullStill.Value.atT)
                    {
                        savedStill = true;
                        fullImg.SavePng(Path.Combine(output, saveFullStill.Value.fullName));
                    }
                    using var wideImg = (Image)fullImg.Duplicate();
                    wideImg.Resize(960, 540, Image.Interpolation.Lanczos);
                    string wideName = $"wide_{globalFrame:D4}.png";
                    wideImg.SavePng(Path.Combine(output, wideName));

                    string? closeName = null;
                    if (saveCloseup)
                    {
                        using var cropped = fullImg.GetRegion(closeupRect);
                        cropped.Resize(768, 432, Image.Interpolation.Lanczos);
                        closeName = $"close_{globalFrame:D4}.png";
                        cropped.SavePng(Path.Combine(output, closeName));
                    }

                    manifest.Add(new
                    {
                        frame = globalFrame,
                        wide = wideName,
                        closeup = closeName,
                        segment = segId,
                        label,
                        anim = animName,
                        t = Math.Round(t, 3),
                        vgProgress = Math.Round(bg.VanGoghSkyCurrentProgress, 3),
                    });
                    globalFrame++;
                }
            }

            // Capture crisp 4-stage Van Gogh sky comparison snapshots (0%, 33%, 66%, 100%)
            async Task CaptureStageHero(int stage, string filename, string anim, float atTime)
            {
                scribbles.SetPaintStage(stage, surge: stage == 3 ? 0.35f : 0f, instant: true, fadeSeconds: 0f);
                animState.Call("clear_tracks");
                skeleton.Call("set_to_setup_pose");
                using Variant ev = animState.Call("set_animation", anim, true, 0);
                ev.AsGodotObject()!.Call("set_mix_duration", 0f);
                sprite.Call("update_skeleton", Math.Max(0.01f, atTime));
                float snapT = 1.4f + stage * 1.1f;
                bg.SetDeterministicTime(snapT);
                bg._Process(0.016);
                whaleMat?.SetShaderParameter("time_sec", snapT);
                whaleMat?.SetShaderParameter("starry_intensity", bg.VanGoghSkyCurrentProgress);
                whaleMat?.SetShaderParameter("paint_surge", stage == 3 ? 0.35f : 0f);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);
                using var img = viewport.GetTexture().GetImage();
                img.Resize(1280, 720, Image.Interpolation.Lanczos);
                img.SavePng(Path.Combine(output, filename));
            }

            await CaptureStageHero(0, "sky_stage_0.png", "idle_loop", 0.4f);
            await CaptureStageHero(1, "sky_stage_1.png", "idle_loop", 1.1f);
            await CaptureStageHero(2, "sky_stage_2.png", "idle_loop", 1.9f);
            await CaptureStageHero(3, "sky_stage_3.png", "idle_loop", 2.5f);

            // Capture REAL Starry Night -> Collage radial torn-paper wave & multi-frame living stop-motion Collage Hero!
            {
                Vector2 beastOrigin = bg.ResolveCreatureCorridorUv(node);
                foreach (float waveT in new[] { 0.22f, 0.48f, 0.76f })
                {
                    scribbles.SetOpeningFormStyle(StarryNightImaginationForm.StarryNightFormId, ImaginationCorridorStyleSpec.StarryNight);
                    bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.StarryNight, true, 1.0f, surge: 0.2f, instant: true, fadeSeconds: 0f);
                    scribbles.TransitionToFormStyle(
                        CollageImaginationForm.CollageFormId,
                        ImaginationCorridorStyleSpec.Collage,
                        triggerRadialWave: true,
                        originCorridorUv: beastOrigin,
                        waveDurationSeconds: 1.0f,
                        surge: 0.85f,
                        instant: false);
                    bg._Process(waveT);
                    bg.SetDeterministicTime(3.2f + waveT);
                    bg._Process(0.001);
                    sprite.Call("update_skeleton", 0.001f);
                    if (node.GetNodeOrNull<NCollageBeastTheatreProps>(NCollageBeastTheatreProps.NodeName) is { } bpWave)
                        bpWave.SetDeterministicTime(3.2f + waveT);
                    whaleMat?.SetShaderParameter("time_sec", 3.2f + waveT);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    using var wImg = viewport.GetTexture().GetImage();
                    wImg.Resize(1280, 720, Image.Interpolation.Lanczos);
                    wImg.SavePng(Path.Combine(output, $"collage_wave_{(int)Math.Round(waveT * 100)}.png"));
                }

                // Full living animated Collage Form across 3 distinct 7-FPS stop-motion timestamps (t=0.00s, 0.57s, 1.14s)
                // so we can visually confirm real motion across gears, arch pendulums, sky clouds, armillary, scraps & whale!
                scribbles.TransitionToFormStyle(
                    CollageImaginationForm.CollageFormId,
                    ImaginationCorridorStyleSpec.Collage,
                    triggerRadialWave: false,
                    surge: 0.25f,
                    instant: true);
                var beastProps = node.GetNodeOrNull<NCollageBeastTheatreProps>(NCollageBeastTheatreProps.NodeName);
                float[] collageTimes = [0.00f, 0.57f, 1.14f];
                for (int ci = 0; ci < collageTimes.Length; ci++)
                {
                    float ct = collageTimes[ci];
                    animState.Call("clear_tracks");
                    skeleton.Call("set_to_setup_pose");
                    using Variant ev = animState.Call("set_animation", "idle_loop", true, 0);
                    ev.AsGodotObject()!.Call("set_mix_duration", 0f);
                    sprite.Call("update_skeleton", Math.Max(0.01f, 0.35f + ct));
                    bg.SetDeterministicTime(ct);
                    bg._Process(0.016);
                    beastProps?.SetDeterministicTime(ct);
                    whaleMat?.SetShaderParameter("time_sec", ct);
                    whaleMat?.SetShaderParameter("starry_intensity", 1.0f);
                    whaleMat?.SetShaderParameter("paint_surge", 0.20f);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    using var cImg = viewport.GetTexture().GetImage();
                    cImg.Resize(1280, 720, Image.Interpolation.Lanczos);
                    cImg.SavePng(Path.Combine(output, $"collage_hero_t{ci}.png"));
                }

                // Capture live antique cutout tailor's scissors snip VFX mid-snap during SCISSOR_SNIP!
                {
                    var snipVfx = NCollageScissorSnipVfx.Create(playerNode.Position + new Vector2(85f, -155f));
                    room.AddChild(snipVfx);
                    snipVfx._Process(0.27);
                    bg.SetDeterministicTime(0.85f);
                    bg._Process(0.016);
                    beastProps?.SetDeterministicTime(0.85f);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    using var sImg = viewport.GetTexture().GetImage();
                    sImg.Resize(1280, 720, Image.Interpolation.Lanczos);
                    sImg.SavePng(Path.Combine(output, "collage_scissor_snip.png"));
                    snipVfx.QueueFree();
                }

                // Restore clean Starry Night Stage 0 before recording standard opening animation sequence
                beastProps?.SetDeterministicTime(null);
                bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.StarryNight, false, 0f, surge: 0f, instant: true, fadeSeconds: 0f);
                scribbles.SetOpeningFormStyle(StarryNightImaginationForm.StarryNightFormId, ImaginationCorridorStyleSpec.StarryNight);
            }

            // Reset to Stage 0 Daylight and capture full continuous animated Boss sequence!
            scribbles.SetPaintStage(0, surge: 0f, instant: true, fadeSeconds: 0f);
            refreshValues?.Invoke(stateDisplay, null);

            Vector2 playerHitLocal = playerNode.Position + new Vector2(18f, -135f);
            Vector2 beastCenterLocal = node.Position + new Vector2(0f, -310f);
            Vector2 beastJawLocal = node.Position + new Vector2(-175f, -315f);

            // 1. Stage 0 Idle (Daylight 0%)
            await CaptureSegment("stage0_idle", "想象之兽 · 0% 征程白昼初临 (600 HP)", "idle_loop", 1.25f, loop: true, saveCloseup: false);

            // 2. T1 Brush Sweep (0% -> 33%: Starry windows + Van Gogh impasto calligraphy slash!)
            bool didStage1 = false;
            await CaptureSegment("brush_sweep", "笔触初涌 · 140° 挥鳍笔触斩 + 拱窗星夜 0% → 33%", "brush_sweep", 1.45f, loop: false, saveCloseup: true, t =>
            {
                if (!didStage1 && t >= ThingsImaginationBeast.BrushSweepContact)
                {
                    didStage1 = true;
                    scribbles.SetPaintStage(1, surge: 0.45f, instant: false, fadeSeconds: 1.2f);
                    var slash = NStarryBrushSlashVfx.Create(playerHitLocal, beat: 0, isTailWave: false);
                    SpawnStarryPreviewVfx(slash, 0.64f, p => slash.SetDeterministicProgress(p));
                    node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName)?.TriggerPulse(0.95f);
                    refreshValues?.Invoke(stateDisplay, null);
                }
                return Task.CompletedTask;
            });

            // 3. T2 Rewrite Surge (33% -> 66%: Sky-rearing cosmic roar + dual-ring brushstroke shockwave!)
            bool didStage2 = false;
            await CaptureSegment("rewrite_surge", "逆笔重绘 · 昂首穹顶咆哮 + 星云旋涡震波 33% → 66%", "rewrite_surge", 1.55f, loop: false, saveCloseup: true, async t =>
            {
                if (!didStage2 && t >= ThingsImaginationBeast.RewriteSurgeRelease)
                {
                    didStage2 = true;
                    scribbles.SetPaintStage(2, surge: 0.65f, instant: false, fadeSeconds: 1.2f);
                    var vortex = NStarryRewriteVortexVfx.Create(beastJawLocal + new Vector2(45f, -45f), isShieldMode: false);
                    SpawnStarryPreviewVfx(vortex, 0.92f, p => vortex.SetDeterministicProgress(p));
                    node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName)?.TriggerPulse(1.35f);
                    await CreatureCmd.GainBlock(beast.Creature, 24m, ValueProp.Move, null);
                    await PowerCmd.Apply<StrengthPower>(Choice, beast.Creature, 2m, beast.Creature, null, silent: true);
                    refreshValues?.Invoke(stateDisplay, null);
                }
            });

            // 4. T3 Star Tail Slam (66% -> 100%: Twin overhead whale tail-whip + dual crescent shockwaves!)
            bool didStage3 = false;
            bool didTail2 = false;
            await CaptureSegment("tail_slam", "星漩拍击 · 过顶双甩尾 + 双重星月弧波 66% → 100%", "tail_slam", 1.60f, loop: false, saveCloseup: true, t =>
            {
                if (!didStage3 && t >= ThingsImaginationBeast.TailSlamContacts[0])
                {
                    didStage3 = true;
                    scribbles.SetPaintStage(3, surge: 1.0f, instant: false, fadeSeconds: 1.2f);
                    var w1 = NStarryBrushSlashVfx.Create(playerHitLocal, beat: 0, isTailWave: true);
                    SpawnStarryPreviewVfx(w1, 0.64f, p => w1.SetDeterministicProgress(p));
                    node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName)?.TriggerPulse(1.0f);
                    refreshValues?.Invoke(stateDisplay, null);
                }
                if (!didTail2 && t >= ThingsImaginationBeast.TailSlamContacts[1])
                {
                    didTail2 = true;
                    var w2 = NStarryBrushSlashVfx.Create(playerHitLocal, beat: 1, isTailWave: true);
                    SpawnStarryPreviewVfx(w2, 0.64f, p => w2.SetDeterministicProgress(p));
                    node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName)?.TriggerPulse(1.25f);
                }
                return Task.CompletedTask;
            }, saveFullStill: (0.98f, "starry_full_tail_slam.png"));

            // 5. Phase 2 Starry Cathedral Idle Swimming Showcase (with living NStarryBeastAuraProps!)
            await CaptureSegment("starry_idle", "星夜狂潮 · 100% 梵高星夜回廊与星云光环待机", "idle_loop", 2.40f, loop: true, saveCloseup: true,
                saveFullStill: (1.10f, "starry_full_hero.png"));

            // 6. Phase 2 Starry Deluge (High Breach Charge -> Predatory Dive-Chomp + Cosmic Deluge Torrent!)
            bool didDelugeCharge = false;
            bool didDelugeTorrent = false;
            await CaptureSegment("starry_deluge", "星夜鲸吞 · 跃空蓄星 → 俯冲噬咬星潮奔涌", "starry_deluge", 1.85f, loop: false, saveCloseup: true, t =>
            {
                if (!didDelugeCharge && t >= ThingsImaginationBeast.StarryDelugeCast)
                {
                    didDelugeCharge = true;
                    scribbles.TriggerPaintSurgePulse(surge: 1.0f, decaySeconds: 1.4f);
                    var charge = NStarryDelugeChargeVfx.Create(beastJawLocal + new Vector2(18f, -68f));
                    SpawnStarryPreviewVfx(charge, 0.46f, p => charge.SetDeterministicProgress(p));
                    node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName)?.TriggerPulse(1.20f);
                }
                if (!didDelugeTorrent && t >= ThingsImaginationBeast.StarryDelugeContact)
                {
                    didDelugeTorrent = true;
                    var torrent = NStarryDelugeTorrentVfx.Create(beastJawLocal + new Vector2(-115f, 35f), playerHitLocal);
                    SpawnStarryPreviewVfx(torrent, 0.86f, p => torrent.SetDeterministicProgress(p));
                    node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName)?.TriggerPulse(1.55f);
                }
                return Task.CompletedTask;
            }, saveFullStill: (1.02f, "starry_full_deluge.png"));

            // 7. Phase 2 Impasto Tide (3-beat serpentine barrage with Cobalt / Gold / Crimson impasto waves!)
            bool didImp0 = false, didImp1 = false, didImp2 = false;
            await CaptureSegment("impasto_tide", "油彩叠浪 · 三段蛇形俯仰三色厚涂连斩", "impasto_tide", 1.65f, loop: false, saveCloseup: true, t =>
            {
                if (!didImp0 && t >= ThingsImaginationBeast.ImpastoTideContacts[0])
                {
                    didImp0 = true;
                    var v = NStarryBrushSlashVfx.Create(playerHitLocal, beat: 0, isImpastoBeat: true);
                    SpawnStarryPreviewVfx(v, 0.64f, p => v.SetDeterministicProgress(p));
                }
                if (!didImp1 && t >= ThingsImaginationBeast.ImpastoTideContacts[1])
                {
                    didImp1 = true;
                    var v = NStarryBrushSlashVfx.Create(playerHitLocal, beat: 1, isImpastoBeat: true);
                    SpawnStarryPreviewVfx(v, 0.64f, p => v.SetDeterministicProgress(p));
                }
                if (!didImp2 && t >= ThingsImaginationBeast.ImpastoTideContacts[2])
                {
                    didImp2 = true;
                    var v = NStarryBrushSlashVfx.Create(playerHitLocal, beat: 2, isImpastoBeat: true);
                    SpawnStarryPreviewVfx(v, 0.64f, p => v.SetDeterministicProgress(p));
                }
                return Task.CompletedTask;
            });

            // 8. Crisp V3 Knockback Hurt + Paint Splatter Reaction!
            bool didHurtSplash = false;
            await CaptureSegment("starry_hurt", "受击反馈 · 迅捷后仰震颤 + 颜料飞溅", "hurt", 0.60f, loop: false, saveCloseup: true, t =>
            {
                if (!didHurtSplash && t >= 0.04f)
                {
                    didHurtSplash = true;
                    var sp = NStarryHurtSplashVfx.Create(beastCenterLocal);
                    SpawnStarryPreviewVfx(sp, 0.54f, p => sp.SetDeterministicProgress(p));
                    node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName)?.TriggerPulse(0.90f, isHurt: true);
                }
                return Task.CompletedTask;
            });

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ThingsImaginationBeast preview render: PASS ({globalFrame} frames -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            nodes.Clear();
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task RenderScribbledCardPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "card-preview");
        Directory.CreateDirectory(output);
        foreach (string old in Directory.GetFiles(output, "*.png"))
            File.Delete(old);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var harmony = new Harmony("ThingsScribbled.CardPreview");
        PatchScribbledCardHooks(harmony);

        var (state, _) = ImaginationBeastScenario(1, ascension: 0, seed: "scribbled-card-vfx-v5");
        var player = state.Players[0];
        // Give +4 Strength so we showcase post-modifier final-value scribbling (6+4=10->6, 8+4=12->8, 9+4=13->8)!
        await PowerCmd.Apply<StrengthPower>(Choice, player.Creature, 4m, player.Creature, null, silent: true);

        var cardLeft = state.CreateCard<StrikeIronclad>(player);
        var cardMid = state.CreateCard<Bash>(player);
        var cardRight = state.CreateCard<PommelStrike>(player);
        await CardPileCmd.Add(cardLeft, PileType.Hand);
        await CardPileCmd.Add(cardMid, PileType.Hand);
        await CardPileCmd.Add(cardRight, PileType.Hand);

        await CardCmd.AfflictAndPreview<ThingsScribbled>([cardLeft, cardMid, cardRight], 1, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle.None);
        var rng = new Rng(42u);
        ((ThingsScribbled)cardLeft.Affliction!).InitializeScribbledNumbers(cardLeft, rng);
        ((ThingsScribbled)cardMid.Affliction!).InitializeScribbledNumbers(cardMid, rng);
        ((ThingsScribbled)cardRight.Affliction!).InitializeScribbledNumbers(cardRight, rng);
        cardLeft.EnergyCost.SetThisTurn(2);
        cardMid.EnergyCost.SetThisTurn(3);
        cardRight.EnergyCost.SetThisTurn(1);

        var viewport = new SubViewport
        {
            Size = new Vector2I(1420, 660),
            Disable3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        // Rich dark Starry Night cathedral corridor backdrop so gold, vermilion slash & cobalt rim pop authentically
        var backdrop = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://images/rooms/imagination_beast/van_gogh_oil_corridor.png"),
            Size = new Vector2(1420, 660),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            Modulate = new Color(0.42f, 0.48f, 0.62f, 1.0f),
        };
        viewport.AddChild(backdrop);

        var cardScene = GD.Load<PackedScene>("res://scenes/cards/card.tscn");
        var nLeft = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        var nMid = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        var nRight = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        nLeft.Model = cardLeft;
        nMid.Model = cardMid;
        nRight.Model = cardRight;
        nLeft.Position = new Vector2(265f, 355f);
        nMid.Position = new Vector2(710f, 355f);
        nRight.Position = new Vector2(1155f, 355f);
        nLeft.Scale = new Vector2(1.02f, 1.02f);
        nMid.Scale = new Vector2(1.02f, 1.02f);
        nRight.Scale = new Vector2(1.02f, 1.02f);
        viewport.AddChild(nLeft);
        viewport.AddChild(nMid);
        viewport.AddChild(nRight);

        for (int i = 0; i < 3; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        nLeft.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
        nMid.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
        nRight.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);

        // Wait 4 frames so deferred ReloadOverlay() & AdjustFontSize() settle cleanly!
        for (int i = 0; i < 4; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        NScribbledCardOverlay FindNativeOverlay(MegaCrit.Sts2.Core.Nodes.Cards.NCard nc)
        {
            var container = nc.OverlayContainer;
            if (container != null)
            {
                for (int i = 0; i < container.GetChildCount(); i++)
                {
                    if (container.GetChild(i) is NScribbledCardOverlay existing)
                        return existing;
                }
            }
            var ov = GD.Load<PackedScene>(ModelDb.Affliction<ThingsScribbled>().OverlayPath).Instantiate<NScribbledCardOverlay>();
            (container ?? (Node)nc).AddChild(ov);
            return ov;
        }

        NScribbleSlashLayer? FindSlashLayer(MegaCrit.Sts2.Core.Nodes.Cards.NCard nc) =>
            nc.GetNodeOrNull<MegaCrit.Sts2.addons.mega_text.MegaRichTextLabel>("%DescriptionLabel")
                ?.GetNodeOrNull<NScribbleSlashLayer>(NScribbleSlashLayer.NodeName);

        var ovLeft = FindNativeOverlay(nLeft);
        var ovMid = FindNativeOverlay(nMid);
        var ovRight = FindNativeOverlay(nRight);
        var slLeft = FindSlashLayer(nLeft);
        var slMid = FindSlashLayer(nMid);
        var slRight = FindSlashLayer(nRight);
        Assert(slLeft != null && slMid != null && slRight != null,
            "All 3 scribbled preview cards must mount NScribbleSlashLayer on %DescriptionLabel!");

        var apLeft = ovLeft.GetNode<AnimationPlayer>("ScribbledEffect/AnimationPlayer");
        var apMid = ovMid.GetNode<AnimationPlayer>("ScribbledEffect/AnimationPlayer");
        var apRight = ovRight.GetNode<AnimationPlayer>("ScribbledEffect/AnimationPlayer");
        apLeft.SpeedScale = 0f;
        apMid.SpeedScale = 0f;
        apRight.SpeedScale = 0f;

        for (int i = 0; i < 4; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        const float fps = 20f;
        const float dt = 1f / fps;
        float simTime = 0f;
        int frameIdx = 0;
        var manifest = new List<object>();

        async Task StepFrames(string segId, string label, float dur, Action<float>? onTime = null)
        {
            int count = Math.Max(1, (int)Math.Ceiling(dur * fps));
            for (int s = 0; s < count; s++)
            {
                float t = s * dt;
                onTime?.Invoke(t);
                simTime += dt;
                if (GodotObject.IsInstanceValid(ovLeft)) ovLeft.SetDeterministicTime(simTime);
                if (GodotObject.IsInstanceValid(ovMid)) ovMid.SetDeterministicTime(simTime);
                if (GodotObject.IsInstanceValid(ovRight)) ovRight.SetDeterministicTime(simTime);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);

                using var img = viewport.GetTexture().GetImage();
                string fname = $"card_{frameIdx:D4}.png";
                img.SavePng(Path.Combine(output, fname));
                manifest.Add(new { frame = frameIdx, file = fname, segment = segId, label, t = Math.Round(t, 3) });
                frameIdx++;
            }
        }

        try
        {
            // 1. Apply: Clockwise painter's-brush sweep + diagonal vermilion-gold brush slashes swiping across old numbers!
            apLeft.Play("apply");
            apMid.Play("apply");
            apRight.Play("apply");
            await StepFrames("apply", "涂鸦施加 · 顺时针描框 + 斜线笔触划掉旧数字并浮现新数字", 0.70f, t =>
            {
                apLeft.Seek(Math.Min(t, 0.56f), true);
                apMid.Seek(Math.Min(Math.Max(0f, t - 0.08f), 0.56f), true);
                apRight.Seek(Math.Min(Math.Max(0f, t - 0.16f), 0.56f), true);
                slLeft?.SetDeterministicTiming(simTime, t);
                slMid?.SetDeterministicTiming(simTime, Math.Max(0f, t - 0.08f));
                slRight?.SetDeterministicTiming(simTime, Math.Max(0f, t - 0.16f));
            });

            // 2. Idle: Living Van Gogh rim + diagonal slashes & luminous scribbled numbers (10->6, 12->8 & 2->1, 13->8 & 1 untouched)
            apLeft.Play("RESET");
            apMid.Play("RESET");
            apRight.Play("RESET");
            apLeft.Seek(0f, true);
            apMid.Seek(0f, true);
            apRight.Seek(0f, true);
            await StepFrames("idle", "常驻 · 笔触流场 + 斜线划去旧数与流金新数（1 不改）", 2.40f, _ =>
            {
                slLeft?.SetDeterministicTiming(simTime, 2.0f);
                slMid?.SetDeterministicTiming(simTime, 2.0f);
                slRight?.SetDeterministicTiming(simTime, 2.0f);
            });

            // 3. Wash Off on Left card (cerulean watercolor rinse + clean number restoration!)
            CardCmd.ClearAffliction(cardLeft);
            cardLeft.EnergyCost.EndOfTurnCleanup();
            nLeft.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
            var washEffect = GD.Load<PackedScene>(NScribbledCardOverlay.EffectScenePath).Instantiate<Control>();
            washEffect.MouseFilter = Control.MouseFilterEnum.Ignore;
            (nLeft.OverlayContainer ?? (Node)nLeft).AddChild(washEffect);
            var apWash = washEffect.GetNode<AnimationPlayer>("AnimationPlayer");
            apWash.SpeedScale = 0f;
            apWash.Play("wash_off");
            await StepFrames("wash_off", "左卡打出洗净 · 蔚蓝水彩冲刷并恢复原数值", 0.55f, t =>
            {
                apWash.Seek(Math.Min(t, 0.44f), true);
                slMid?.SetDeterministicTiming(simTime, 2.0f);
                slRight?.SetDeterministicTiming(simTime, 2.0f);
            });
            washEffect.QueueFree();

            // 4. Harvest on Center card (golden vortex burst!)
            apMid.Play("harvest");
            await StepFrames("harvest", "中卡回合末收割 · 灼金星漩爆发", 0.68f, t =>
            {
                apMid.Seek(Math.Min(t, 0.58f), true);
                slMid?.SetDeterministicTiming(simTime, 2.0f);
                slRight?.SetDeterministicTiming(simTime, 2.0f);
            });

            // 5. Render ThingsCollaged ("拼贴") card previews: 3 pasted torn-paper cards + stop-motion idle + mid-peel-off flutter!
            {
                backdrop.Texture = GD.Load<Texture2D>("res://images/rooms/imagination_beast/collage_corridor.png");
                backdrop.Modulate = new Color(0.55f, 0.52f, 0.48f, 1.0f);

                await PowerCmd.Apply<DexterityPower>(Choice, player.Creature, 3m, player.Creature, null, silent: true);

                var cStrike = state.CreateCard<StrikeIronclad>(player);
                var cBash = state.CreateCard<Bash>(player);
                var cInflame = state.CreateCard<Inflame>(player);
                await CardPileCmd.Add(cStrike, PileType.Hand);
                await CardPileCmd.Add(cBash, PileType.Hand);
                await CardPileCmd.Add(cInflame, PileType.Hand);
                await CardCmd.AfflictAndPreview<ThingsCollaged>([cStrike, cBash, cInflame], 1, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle.None);

                cStrike.EnergyCost.SetThisTurnOrUntilPlayed(0);
                ((ThingsCollaged)cStrike.Affliction!).InitializeCollage(cStrike, new Rng(201u), CollageScrapKind.Block6);
                cBash.EnergyCost.SetThisTurnOrUntilPlayed(2);
                ((ThingsCollaged)cBash.Affliction!).InitializeCollage(cBash, new Rng(202u), CollageScrapKind.RandomDamage5Weak1);
                cInflame.EnergyCost.SetThisTurnOrUntilPlayed(1);
                ((ThingsCollaged)cInflame.Affliction!).InitializeCollage(cInflame, new Rng(203u), CollageScrapKind.Block4Draw1);

                nLeft.Model = cStrike;
                nMid.Model = cBash;
                nRight.Model = cInflame;
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                nLeft.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
                nMid.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
                nRight.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
                for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                NCollagedCardOverlay? FindCollageOverlay(MegaCrit.Sts2.Core.Nodes.Cards.NCard nc)
                {
                    var container = nc.OverlayContainer;
                    if (container != null)
                    {
                        for (int i = 0; i < container.GetChildCount(); i++)
                        {
                            if (container.GetChild(i) is NCollagedCardOverlay existing)
                                return existing;
                        }
                    }
                    return null;
                }

                var covL = FindCollageOverlay(nLeft);
                var covM = FindCollageOverlay(nMid);
                var covR = FindCollageOverlay(nRight);
                Assert(covL != null && covM != null && covR != null,
                    "All 3 Collaged preview cards must mount NCollagedCardOverlay!");

                covL!.SetDeterministicTime(0.0f);
                covM!.SetDeterministicTime(0.0f);
                covR!.SetDeterministicTime(0.0f);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);
                using (var img0 = viewport.GetTexture().GetImage())
                    img0.SavePng(Path.Combine(output, "collage_cards_idle_t0.png"));

                covL.SetDeterministicTime(0.50f);
                covM.SetDeterministicTime(0.50f);
                covR.SetDeterministicTime(0.50f);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);
                using (var img1 = viewport.GetTexture().GetImage())
                    img1.SavePng(Path.Combine(output, "collage_cards_idle_t1.png"));

                // Mid-peel-off flutter: play left card -> paper scraps loosen & flutter downward revealing clean original Strike underneath!
                var peelVfx = covL.CreateDetachedPreviewVfx(harvestTowardBoss: false);
                peelVfx.Position = nLeft.Position;
                peelVfx.Scale = nLeft.Scale;
                peelVfx.ZIndex = 12;
                CardCmd.ClearAffliction(cStrike);
                nLeft.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
                viewport.AddChild(peelVfx);
                peelVfx.SetDeterministicProgress(0.64f);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);
                using (var imgPeel = viewport.GetTexture().GetImage())
                    imgPeel.SavePng(Path.Combine(output, "collage_cards_peeloff.png"));
                peelVfx.QueueFree();
            }

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ThingsScribbled card VFX preview render: PASS ({frameIdx} frames + Collage cards -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task RenderCollageShowcasePreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "collage-preview");
        Directory.CreateDirectory(output);
        foreach (string old in Directory.GetFiles(output, "*.png"))
            File.Delete(old);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var (state, beast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-collage-showcase");
        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        const string bgPath = "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;

        var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, beast.Creature);
        var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
        node.Position = new Vector2(1290f, 770f);

        var playerNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(playerNode, state.Players[0].Creature);
        var playerVisuals = state.Players[0].Character.CreateVisuals();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(playerNode, playerVisuals);
        playerNode.Position = new Vector2(470f, 785f);

        var harmony = new Harmony("ThingsImaginationBeast.CollageShowcase");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ImaginationBeastCreatureNode)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        PatchScribbledCardHooks(harmony);

        try
        {
            ActionRoom = null;
            nodes.Add(playerNode);
            nodes.Add(node);
            room.AddChild(playerNode);
            room.AddChild(node);
            for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ActionRoom = room;

            bg.RefreshBindingsAndApply();
            var sprite = visuals.GetNode<Node2D>("Visuals");
            sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            ActionSprites = [sprite];

            var stateDisplay = (NCreatureStateDisplay?)typeof(NCreature)
                .GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(node);
            var refreshValues = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            NImaginationNameplateController? nameplateCtrl = stateDisplay != null
                ? NImaginationNameplateController.EnsureAttached(stateDisplay, beast.Creature)
                : null;
            nameplateCtrl?.SetDeterministicMorphProgress(
                StarryNightImaginationForm.StarryNightFormId,
                "想象之兽",
                "星夜之兽",
                NImaginationNameplateController.TotalMorphDuration + 0.5f,
                targetIsStyleName: true);

            await beast.BeforeCombatStart();
            if (stateDisplay != null)
            {
                stateDisplay.Modulate = Colors.White;
                refreshValues?.Invoke(stateDisplay, null);
            }
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
            var skeleton = sprite.Call("get_skeleton").AsGodotObject()!;
            var animState = sprite.Call("get_animation_state").AsGodotObject()!;
            var whaleMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;

            // Start from 100% Starry Night so the radial torn-paper deckle wave showcase reads dramatically!
            scribbles.SetOpeningFormStyle(StarryNightImaginationForm.StarryNightFormId, ImaginationCorridorStyleSpec.StarryNight);
            scribbles.SetPaintStage(3, surge: 0.2f, instant: true, fadeSeconds: 0f);
            refreshValues?.Invoke(stateDisplay, null);
            // Drive background strictly at deterministic dt = 1/20s so radial torn-paper waves span full 21 silky frames!
            bg.SetProcess(false);

            Vector2 beastOrigin = bg.ResolveCreatureCorridorUv(node);
            const float fps = 20f;
            const float dt = 1f / fps;
            float simTime = 0f;
            int globalFrame = 0;
            var manifest = new List<object>();
            var closeupRect = new Rect2I(720, 100, 1080, 608);
            bool firstSeg = true;

            NCollageScissorSnipVfx? activeSnipPlayer = null;
            NCollageScissorSnipVfx? activeSnipBeast = null;
            float snipPlayerStart = -1f;
            float snipBeastStart = -1f;
            NCollageScrapBurstVfx? activeBurst = null;
            float burstStart = -1f;
            NCollageCutoutRebindVfx? activeRebindWave = null;
            float rebindWaveStart = -1f;
            NImaginationMorphBurstVfx? activeMorphBurst = null;
            float morphBurstStart = -1f;

            void UpdateActiveVfx()
            {
                if (activeSnipPlayer != null && GodotObject.IsInstanceValid(activeSnipPlayer))
                {
                    float p = (simTime - snipPlayerStart) / 0.78f;
                    if (p >= 1.0f) { activeSnipPlayer.QueueFree(); activeSnipPlayer = null; }
                    else activeSnipPlayer.SetDeterministicProgress(p);
                }
                if (activeSnipBeast != null && GodotObject.IsInstanceValid(activeSnipBeast))
                {
                    float p = (simTime - snipBeastStart) / 0.78f;
                    if (p >= 1.0f) { activeSnipBeast.QueueFree(); activeSnipBeast = null; }
                    else activeSnipBeast.SetDeterministicProgress(p);
                }
                if (activeBurst != null && GodotObject.IsInstanceValid(activeBurst))
                {
                    float p = (simTime - burstStart) / 0.92f;
                    if (p >= 1.0f) { activeBurst.QueueFree(); activeBurst = null; }
                    else activeBurst.SetDeterministicProgress(p);
                }
                if (activeRebindWave != null && GodotObject.IsInstanceValid(activeRebindWave))
                {
                    float p = (simTime - rebindWaveStart) / 0.88f;
                    if (p >= 1.0f) { activeRebindWave.QueueFree(); activeRebindWave = null; }
                    else activeRebindWave.SetDeterministicProgress(p);
                }
                if (activeMorphBurst != null && GodotObject.IsInstanceValid(activeMorphBurst))
                {
                    float p = (simTime - morphBurstStart) / 0.74f;
                    if (p >= 1.0f) { activeMorphBurst.QueueFree(); activeMorphBurst = null; }
                    else activeMorphBurst.SetDeterministicProgress(p);
                }
            }

            async Task CaptureSegment(
                string segId,
                string label,
                string animName,
                float playDuration,
                bool loop,
                bool saveCloseup,
                Func<float, Task>? onTime = null,
                (float atT, string fullName)? saveFullStill = null)
            {
                if (firstSeg)
                {
                    animState.Call("clear_tracks");
                    skeleton.Call("set_to_setup_pose");
                    using Variant ev = animState.Call("set_animation", animName, loop, 0);
                    ev.AsGodotObject()!.Call("set_mix_duration", 0f);
                    firstSeg = false;
                }
                else
                {
                    using Variant ev = animState.Call("set_animation", animName, loop, 0);
                    ev.AsGodotObject()!.Call("set_mix_duration", 0.15f);
                }

                int steps = Math.Max(1, (int)Math.Ceiling(playDuration * fps));
                bool savedStill = false;
                for (int s = 0; s < steps; s++)
                {
                    float t = Math.Min(s * dt, playDuration);
                    if (onTime != null)
                        await onTime(t);
                    simTime += dt;
                    sprite.Call("update_skeleton", dt);
                    bg.SetDeterministicTime(simTime);
                    bg._Process(dt);
                    if (node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName) is { } bm)
                        bm.StepDeterministic(dt);
                    if (node.GetNodeOrNull<NCollageBeastTheatreProps>(NCollageBeastTheatreProps.NodeName) is { } bp)
                        bp.SetDeterministicTime(simTime);
                    if (node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName) is { } spAura)
                        spAura.SetDeterministicTime(simTime);
                    whaleMat?.SetShaderParameter("time_sec", simTime);
                    whaleMat?.SetShaderParameter("starry_intensity", bg.VanGoghSkyCurrentProgress);
                    whaleMat?.SetShaderParameter("paint_surge", bg.VanGoghSkySurge);
                    UpdateActiveVfx();

                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using var fullImg = viewport.GetTexture().GetImage();
                    if (saveFullStill.HasValue && !savedStill && t >= saveFullStill.Value.atT)
                    {
                        savedStill = true;
                        fullImg.SavePng(Path.Combine(output, saveFullStill.Value.fullName));
                    }

                    using var wideImg = (Image)fullImg.Duplicate();
                    wideImg.Resize(960, 540, Image.Interpolation.Lanczos);
                    string wideName = $"wide_{globalFrame:D4}.png";
                    wideImg.SavePng(Path.Combine(output, wideName));

                    string? closeName = null;
                    if (saveCloseup)
                    {
                        using var cropped = fullImg.GetRegion(closeupRect);
                        cropped.Resize(768, 432, Image.Interpolation.Lanczos);
                        closeName = $"close_{globalFrame:D4}.png";
                        cropped.SavePng(Path.Combine(output, closeName));
                    }

                    var morphNode = node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName);
                    manifest.Add(new
                    {
                        frame = globalFrame,
                        wide = wideName,
                        closeup = closeName,
                        segment = segId,
                        label,
                        anim = animName,
                        t = Math.Round(t, 3),
                        form = bg.ActiveImaginationStyleId,
                        waveProgress = Math.Round(bg.StyleWaveProgress, 3),
                        morphProgress = Math.Round(morphNode?.MorphProgress ?? 1.0, 3),
                        morphActive = morphNode?.IsMorphActive ?? false,
                    });
                    globalFrame++;
                }
            }

            // 1. Pre-switch 100% Starry Night beat (0.60s)
            await CaptureSegment("starry_pre", "星夜形态 · 形态切换前夕", "idle_loop", 0.60f, loop: true, saveCloseup: false);

            // 2. Radial torn-paper deckle wave + Boss inside-out chest-to-tail morph -> Living Vintage Collage Paper-Theatre! (1.35s)
            bool didWaveToCollage = false;
            await CaptureSegment("radial_to_collage", "由内而外变身 · 巨鲸胸核撕纸向外绽放并同步席卷回廊", "rewrite_surge", 1.35f, loop: false, saveCloseup: true, t =>
            {
                if (!didWaveToCollage && t >= 0.05f)
                {
                    didWaveToCollage = true;
                    scribbles.TransitionToFormStyle(
                        CollageImaginationForm.CollageFormId,
                        ImaginationCorridorStyleSpec.Collage,
                        triggerRadialWave: true,
                        originCorridorUv: beastOrigin,
                        waveDurationSeconds: 1.05f,
                        surge: 0.90f,
                        instant: false);
                    node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName)?.SetProcess(false);
                    activeMorphBurst?.QueueFree();
                    activeMorphBurst = NImaginationMorphBurstVfx.Create(node.Position + new Vector2(0f, -310f), styleMode: 1);
                    activeMorphBurst.SetDeterministicProgress(0f);
                    morphBurstStart = simTime;
                    room.AddChild(activeMorphBurst);
                    activeBurst = NCollageScrapBurstVfx.Create(node.Position + new Vector2(-10f, -245f), 14);
                    activeBurst.SetDeterministicProgress(0f);
                    burstStart = simTime;
                    room.AddChild(activeBurst);
                }
                return Task.CompletedTask;
            }, saveFullStill: (0.30f, "collage_full_wave.png"));

            // 3. Full Living 7 FPS Collage Corridor + Collage Whale Skin + 21 Animated Cutout Props Idle (2.40s)
            await CaptureSegment("collage_idle", "拼贴形态 · 7FPS 停格齿盘/浑天仪/挂坠与巨鲸待机", "idle_loop", 2.40f, loop: true, saveCloseup: true,
                saveFullStill: (1.10f, "collage_full_hero.png"));

            // 4. SCISSOR_SNIP_MOVE (twin_cleave!): 2-beat counter-angled vintage tailor's scissors + confetti! (1.60s)
            bool didSnipBeat0 = false;
            bool didSnipBeat1 = false;
            await CaptureSegment("scissor_snip", "剪影裁切 · twin_cleave 双段交叉剪刀连剪 + 预约拼贴", "twin_cleave", 1.60f, loop: false, saveCloseup: true, t =>
            {
                if (!didSnipBeat0 && t >= 0.45f)
                {
                    didSnipBeat0 = true;
                    activeSnipPlayer = NCollageScissorSnipVfx.Create(playerNode.Position + new Vector2(45f, -145f), beat: 0);
                    activeSnipPlayer.SetDeterministicProgress(0f);
                    snipPlayerStart = simTime;
                    room.AddChild(activeSnipPlayer);
                    node.GetNodeOrNull<NCollageBeastTheatreProps>(NCollageBeastTheatreProps.NodeName)?.TriggerPulse(0.95f);
                }
                if (!didSnipBeat1 && t >= 0.90f)
                {
                    didSnipBeat1 = true;
                    activeSnipBeast = NCollageScissorSnipVfx.Create(playerNode.Position + new Vector2(30f, -150f), beat: 1);
                    activeSnipBeast.SetDeterministicProgress(0f);
                    snipBeastStart = simTime;
                    room.AddChild(activeSnipBeast);
                    node.GetNodeOrNull<NCollageBeastTheatreProps>(NCollageBeastTheatreProps.NodeName)?.TriggerPulse(1.25f);
                }
                return Task.CompletedTask;
            }, saveFullStill: (1.06f, "collage_full_snip.png"));

            // 5. SCRAP_PATCHWORK_MOVE: manic_draft Block + Strength + Sloppy Doodle + Scrap Burst! (1.50s)
            bool didPatchwork = false;
            await CaptureSegment("scrap_patchwork", "碎纸补丁 · manic_draft 筑甲 + 力量 + 纸屑爆发与手牌拼贴", "manic_draft", 1.50f, loop: false, saveCloseup: true, async t =>
            {
                if (!didPatchwork && t >= ThingsImaginationBeast.ManicDraftRelease)
                {
                    didPatchwork = true;
                    await CreatureCmd.GainBlock(beast.Creature, CollageImaginationForm.ScrapPatchworkBlock, ValueProp.Move, null);
                    await PowerCmd.Apply<StrengthPower>(Choice, beast.Creature, CollageImaginationForm.ScrapPatchworkStrength, beast.Creature, null, silent: true);
                    refreshValues?.Invoke(stateDisplay, null);
                    node.GetNodeOrNull<NCollageBeastTheatreProps>(NCollageBeastTheatreProps.NodeName)?.TriggerPulse(1.30f);
                    activeBurst?.QueueFree();
                    activeBurst = NCollageScrapBurstVfx.Create(node.Position + new Vector2(-10f, -245f), 16);
                    activeBurst.SetDeterministicProgress(0f);
                    burstStart = simTime;
                    room.AddChild(activeBurst);
                    scribbles.TriggerPaintSurgePulse(surge: 0.78f, decaySeconds: 1.4f);
                }
            });

            // 6. CUTOUT_REBIND_MOVE: Crisp brush_sweep scissor lunge -> Torn-Page Barrage + Block -> post-hit Reverse morph! (1.85s)
            bool didRebindHit = false;
            bool didRebindMorph = false;
            await CaptureSegment("cutout_rebind", "剪贴重装 · brush_sweep 裁切重击 + 撕纸潮涌 → 命中后切回星夜", "brush_sweep", 1.85f, loop: false, saveCloseup: true, t =>
            {
                if (!didRebindHit && t >= ThingsImaginationBeast.BrushSweepContact)
                {
                    didRebindHit = true;
                    activeRebindWave?.QueueFree();
                    activeRebindWave = NCollageCutoutRebindVfx.Create(
                        node.Position + new Vector2(-180f, -295f),
                        playerNode.Position + new Vector2(20f, -135f));
                    activeRebindWave.SetDeterministicProgress(0f);
                    rebindWaveStart = simTime;
                    room.AddChild(activeRebindWave);
                    activeBurst?.QueueFree();
                    activeBurst = NCollageScrapBurstVfx.Create(node.Position + new Vector2(-10f, -245f), 16);
                    activeBurst.SetDeterministicProgress(0f);
                    burstStart = simTime;
                    room.AddChild(activeBurst);
                }
                if (!didRebindMorph && t >= 0.94f)
                {
                    didRebindMorph = true;
                    activeMorphBurst?.QueueFree();
                    activeMorphBurst = NImaginationMorphBurstVfx.Create(node.Position + new Vector2(0f, -310f), styleMode: 0);
                    activeMorphBurst.SetDeterministicProgress(0f);
                    morphBurstStart = simTime;
                    room.AddChild(activeMorphBurst);
                    scribbles.TransitionToFormStyle(
                        StarryNightImaginationForm.StarryNightFormId,
                        ImaginationCorridorStyleSpec.StarryNight,
                        triggerRadialWave: true,
                        originCorridorUv: beastOrigin,
                        waveDurationSeconds: 0.90f,
                        surge: 0.90f,
                        instant: false);
                    node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName)?.SetProcess(false);
                }
                return Task.CompletedTask;
            }, saveFullStill: (0.82f, "collage_full_rebind_wave.png"));

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"CollageForm showcase render: PASS ({globalFrame} frames -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            nodes.Clear();
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task RenderCollagedCardShowcasePreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "collage-card-preview");
        Directory.CreateDirectory(output);
        foreach (string old in Directory.GetFiles(output, "*.png"))
            File.Delete(old);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var harmony = new Harmony("ThingsCollaged.CardShowcase");
        PatchScribbledCardHooks(harmony);

        var (state, _) = ImaginationBeastScenario(1, ascension: 0, seed: "collaged-card-vfx-v1");
        var player = state.Players[0];
        // Live +3 Dexterity & +4 Strength so pasted collage scrap descriptions show live-scaled numbers!
        await PowerCmd.Apply<DexterityPower>(Choice, player.Creature, 3m, player.Creature, null, silent: true);
        await PowerCmd.Apply<StrengthPower>(Choice, player.Creature, 4m, player.Creature, null, silent: true);

        var cLeft = state.CreateCard<StrikeIronclad>(player);
        var cMid = state.CreateCard<Bash>(player);
        var cRight = state.CreateCard<Inflame>(player);
        await CardPileCmd.Add(cLeft, PileType.Hand);
        await CardPileCmd.Add(cMid, PileType.Hand);
        await CardPileCmd.Add(cRight, PileType.Hand);
        await CardCmd.AfflictAndPreview<ThingsCollaged>([cLeft, cMid, cRight], 1, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle.None);

        cLeft.EnergyCost.SetThisTurnOrUntilPlayed(0);
        ((ThingsCollaged)cLeft.Affliction!).InitializeCollage(cLeft, new Rng(201u), CollageScrapKind.Damage5Block5);
        cMid.EnergyCost.SetThisTurnOrUntilPlayed(2);
        ((ThingsCollaged)cMid.Affliction!).InitializeCollage(cMid, new Rng(202u), CollageScrapKind.Block3Vigor5);
        cRight.EnergyCost.SetThisTurnOrUntilPlayed(1);
        ((ThingsCollaged)cRight.Affliction!).InitializeCollage(cRight, new Rng(203u), CollageScrapKind.Block4NextTurnEnergy1);

        var viewport = new SubViewport
        {
            Size = new Vector2I(1420, 660),
            Disable3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var backdrop = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://images/rooms/imagination_beast/collage_corridor.png"),
            Size = new Vector2(1420, 660),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            Modulate = new Color(0.54f, 0.50f, 0.46f, 1.0f),
        };
        viewport.AddChild(backdrop);

        var cardScene = GD.Load<PackedScene>("res://scenes/cards/card.tscn");
        var nLeft = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        var nMid = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        var nRight = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        nLeft.Model = cLeft;
        nMid.Model = cMid;
        nRight.Model = cRight;
        nLeft.Position = new Vector2(265f, 345f);
        nMid.Position = new Vector2(710f, 345f);
        nRight.Position = new Vector2(1155f, 345f);
        nLeft.Scale = new Vector2(1.02f, 1.02f);
        nMid.Scale = new Vector2(1.02f, 1.02f);
        nRight.Scale = new Vector2(1.02f, 1.02f);
        viewport.AddChild(nLeft);
        viewport.AddChild(nMid);
        viewport.AddChild(nRight);

        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        nLeft.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
        nMid.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
        nRight.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
        for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        NCollagedCardOverlay? FindOverlay(MegaCrit.Sts2.Core.Nodes.Cards.NCard nc)
        {
            var container = nc.OverlayContainer;
            if (container != null)
            {
                for (int i = 0; i < container.GetChildCount(); i++)
                {
                    if (container.GetChild(i) is NCollagedCardOverlay existing)
                        return existing;
                }
            }
            return null;
        }

        NCollagedCardOverlay covL = FindOverlay(nLeft) ?? throw new InvalidOperationException("Left Collaged card missing NCollagedCardOverlay!");
        NCollagedCardOverlay covM = FindOverlay(nMid) ?? throw new InvalidOperationException("Mid Collaged card missing NCollagedCardOverlay!");
        NCollagedCardOverlay covR = FindOverlay(nRight) ?? throw new InvalidOperationException("Right Collaged card missing NCollagedCardOverlay!");

        const float fps = 20f;
        const float dt = 1f / fps;
        float simTime = 0f;
        int frameIdx = 0;
        var manifest = new List<object>();

        async Task StepFrames(string segId, string label, float dur, Action<float>? onTime = null)
        {
            int count = Math.Max(1, (int)Math.Ceiling(dur * fps));
            for (int s = 0; s < count; s++)
            {
                float t = s * dt;
                onTime?.Invoke(t);
                simTime += dt;
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);
                using var img = viewport.GetTexture().GetImage();
                string fname = $"collage_card_{frameIdx:D4}.png";
                img.SavePng(Path.Combine(output, fname));
                manifest.Add(new { frame = frameIdx, file = fname, segment = segId, label, t = Math.Round(t, 3) });
                frameIdx++;
            }
        }

        try
        {
            // 1. Slap-paste stepped entry (staggered across 3 cards)
            await StepFrames("slap_apply", "拼贴施加 · 撕纸补丁与费用剪纸逐卡拍贴覆写", 0.65f, t =>
            {
                covL.SetDeterministicTime(simTime, Math.Clamp(t, 0f, 0.28f));
                covM.SetDeterministicTime(simTime, Math.Clamp(t - 0.10f, 0f, 0.28f));
                covR.SetDeterministicTime(simTime, Math.Clamp(t - 0.20f, 0f, 0.28f));
            });

            // 2. Alive 6 FPS stop-motion idle boil across 3 distinct pasted scraps!
            await StepFrames("idle_boil", "常驻 · 6FPS 停格抖动纸片（0费9伤8挡 / 2费6挡5活力 / 1费7挡下回+1能）", 2.20f, _ =>
            {
                covL.SetDeterministicTime(simTime);
                covM.SetDeterministicTime(simTime);
                covR.SetDeterministicTime(simTime);
            });

            // 3. Play Peel-Off on Left card (Strike): adhesive loosens & paper scraps flutter gently DOWNWARD revealing clean Strike!
            var peelVfx = covL.CreateDetachedPreviewVfx(harvestTowardBoss: false);
            peelVfx.Position = nLeft.Position;
            peelVfx.Scale = nLeft.Scale;
            peelVfx.ZIndex = 12;
            CardCmd.ClearAffliction(cLeft);
            cLeft.EnergyCost.EndOfTurnCleanup();
            nLeft.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
            viewport.AddChild(peelVfx);
            await StepFrames("peel_off", "左卡打出剥落 · 胶带松脱、碎纸向下翻飞飘散并还原原版打击", 0.90f, t =>
            {
                peelVfx.SetDeterministicProgress(Math.Clamp(t / 0.85f, 0f, 1f));
                covM.SetDeterministicTime(simTime);
                covR.SetDeterministicTime(simTime);
            });
            peelVfx.QueueFree();

            // 4. Turn-End Harvest on Center card (Bash): unplayed scraps peel UPWARD toward Boss!
            var harvestVfx = covM.CreateDetachedPreviewVfx(harvestTowardBoss: true);
            harvestVfx.Position = nMid.Position;
            harvestVfx.Scale = nMid.Scale;
            harvestVfx.ZIndex = 12;
            CardCmd.ClearAffliction(cMid);
            cMid.EnergyCost.EndOfTurnCleanup();
            nMid.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
            viewport.AddChild(harvestVfx);
            await StepFrames("harvest", "中卡回合末收割 · 碎纸向上剥离飞向想象之兽（强化格挡与力量）", 0.90f, t =>
            {
                harvestVfx.SetDeterministicProgress(Math.Clamp(t / 0.85f, 0f, 1f));
                covR.SetDeterministicTime(simTime);
            });
            harvestVfx.QueueFree();

            // 5. Render ALL 24 distinct CollageScrapKind cards (canonical base values) across 8 crisp 3-card variety gallery rows!
            if (player.Creature.GetPower<DexterityPower>() is { } dexP) await PowerCmd.Remove(dexP);
            if (player.Creature.GetPower<StrengthPower>() is { } strP) await PowerCmd.Remove(strP);
            for (int row = 0; row < ThingsCollaged.ScrapKindCount / 3; row++)
            {
                var rowCards = new CardModel[3];
                for (int colIdx = 0; colIdx < 3; colIdx++)
                {
                    int kindIdx = row * 3 + colIdx;
                    CardModel card = (kindIdx % 4) switch
                    {
                        0 => state.CreateCard<StrikeIronclad>(player),
                        1 => state.CreateCard<DefendIronclad>(player),
                        2 => state.CreateCard<Bash>(player),
                        _ => state.CreateCard<Inflame>(player),
                    };
                    await CardPileCmd.Add(card, PileType.Hand);
                    await CardCmd.AfflictAndPreview<ThingsCollaged>([card], 1, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle.None);
                    int displayCost = (kindIdx * 2 + row) % 3;
                    card.EnergyCost.SetThisTurnOrUntilPlayed(displayCost);
                    ((ThingsCollaged)card.Affliction!).InitializeCollage(card, new Rng((uint)(700 + kindIdx * 17)), (CollageScrapKind)kindIdx);
                    rowCards[colIdx] = card;
                }

                nLeft.Model = rowCards[0];
                nMid.Model = rowCards[1];
                nRight.Model = rowCards[2];
                for (int f = 0; f < 2; f++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                nLeft.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
                nMid.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
                nRight.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
                for (int f = 0; f < 3; f++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                FindOverlay(nLeft)?.SetDeterministicTime(0.6f + row * 0.25f, 0.28f);
                FindOverlay(nMid)?.SetDeterministicTime(0.9f + row * 0.25f, 0.28f);
                FindOverlay(nRight)?.SetDeterministicTime(1.2f + row * 0.25f, 0.28f);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);
                using var rowImg = viewport.GetTexture().GetImage();
                rowImg.SavePng(Path.Combine(output, $"variety_row_{row:D2}.png"));
            }

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ThingsCollaged card VFX showcase render: PASS ({frameIdx} frames + {ThingsCollaged.ScrapKindCount / 3} variety rows -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task RenderPicassoShowcasePreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "picasso-preview");
        Directory.CreateDirectory(output);
        foreach (string old in Directory.GetFiles(output, "*.png"))
            File.Delete(old);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var (state, beast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-picasso-showcase");
        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        const string bgPath = "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;

        var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, beast.Creature);
        var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
        node.Position = new Vector2(1290f, 770f);

        var playerNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(playerNode, state.Players[0].Creature);
        var playerVisuals = state.Players[0].Character.CreateVisuals();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(playerNode, playerVisuals);
        playerNode.Position = new Vector2(470f, 785f);

        var harmony = new Harmony("ThingsImaginationBeast.PicassoShowcase");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ImaginationBeastCreatureNode)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        PatchScribbledCardHooks(harmony);

        try
        {
            ActionRoom = null;
            nodes.Add(playerNode);
            nodes.Add(node);
            room.AddChild(playerNode);
            room.AddChild(node);
            for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ActionRoom = room;

            bg.RefreshBindingsAndApply();
            var sprite = visuals.GetNode<Node2D>("Visuals");
            sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            ActionSprites = [sprite];

            var stateDisplay = (NCreatureStateDisplay?)typeof(NCreature)
                .GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(node);
            var refreshValues = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            NImaginationNameplateController? nameplateCtrl = stateDisplay != null
                ? NImaginationNameplateController.EnsureAttached(stateDisplay, beast.Creature)
                : null;
            nameplateCtrl?.SetDeterministicMorphProgress(
                StarryNightImaginationForm.StarryNightFormId,
                "想象之兽",
                "星夜之兽",
                NImaginationNameplateController.TotalMorphDuration + 0.5f,
                targetIsStyleName: true);

            await beast.BeforeCombatStart();
            if (stateDisplay != null)
            {
                stateDisplay.Modulate = Colors.White;
                refreshValues?.Invoke(stateDisplay, null);
            }
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
            var skeleton = sprite.Call("get_skeleton").AsGodotObject()!;
            var animState = sprite.Call("get_animation_state").AsGodotObject()!;
            var whaleMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;

            scribbles.SetOpeningFormStyle(StarryNightImaginationForm.StarryNightFormId, ImaginationCorridorStyleSpec.StarryNight);
            scribbles.SetPaintStage(3, surge: 0.2f, instant: true, fadeSeconds: 0f);
            refreshValues?.Invoke(stateDisplay, null);
            bg.SetProcess(false);

            const float fps = 20f;
            const float dt = 1f / fps;
            float simTime = 0f;
            int globalFrame = 0;
            bool firstSeg = true;
            var manifest = new List<object>();

            NPicassoPerspectiveCleaveVfx? activeCleavePlayer = null;
            float cleavePlayerStart = 0f;
            NPicassoPerspectiveCleaveVfx? activeCleaveMid = null;
            float cleaveMidStart = 0f;
            NPicassoPerspectiveCleaveVfx? activeCleaveBeast = null;
            float cleaveBeastStart = 0f;
            NPicassoPrismBurstVfx? activeBurst = null;
            float burstStart = 0f;
            NPicassoPrismLanceVfx? activeLance = null;
            float lanceStart = 0f;
            NImaginationMorphBurstVfx? activeMorphBurst = null;
            float morphBurstStart = 0f;
            NPicassoHurtPrismSplashVfx? activeHurtSplash = null;
            float hurtSplashStart = 0f;

            Vector2 beastOrigin = bg.ResolveCreatureCorridorUv(node);
            Rect2I closeupRect = new(740, 210, 1080, 608);

            void UpdateActiveVfx()
            {
                if (activeCleavePlayer != null && GodotObject.IsInstanceValid(activeCleavePlayer))
                {
                    float p = (simTime - cleavePlayerStart) / 0.74f;
                    if (p >= 1.0f) { activeCleavePlayer.QueueFree(); activeCleavePlayer = null; }
                    else activeCleavePlayer.SetDeterministicProgress(p);
                }
                if (activeCleaveMid != null && GodotObject.IsInstanceValid(activeCleaveMid))
                {
                    float p = (simTime - cleaveMidStart) / 0.74f;
                    if (p >= 1.0f) { activeCleaveMid.QueueFree(); activeCleaveMid = null; }
                    else activeCleaveMid.SetDeterministicProgress(p);
                }
                if (activeCleaveBeast != null && GodotObject.IsInstanceValid(activeCleaveBeast))
                {
                    float p = (simTime - cleaveBeastStart) / 0.74f;
                    if (p >= 1.0f) { activeCleaveBeast.QueueFree(); activeCleaveBeast = null; }
                    else activeCleaveBeast.SetDeterministicProgress(p);
                }
                if (activeBurst != null && GodotObject.IsInstanceValid(activeBurst))
                {
                    float p = (simTime - burstStart) / 0.88f;
                    if (p >= 1.0f) { activeBurst.QueueFree(); activeBurst = null; }
                    else activeBurst.SetDeterministicProgress(p);
                }
                if (activeLance != null && GodotObject.IsInstanceValid(activeLance))
                {
                    float p = (simTime - lanceStart) / 0.84f;
                    if (p >= 1.0f) { activeLance.QueueFree(); activeLance = null; }
                    else activeLance.SetDeterministicProgress(p);
                }
                if (activeMorphBurst != null && GodotObject.IsInstanceValid(activeMorphBurst))
                {
                    float p = (simTime - morphBurstStart) / 0.74f;
                    if (p >= 1.0f) { activeMorphBurst.QueueFree(); activeMorphBurst = null; }
                    else activeMorphBurst.SetDeterministicProgress(p);
                }
                if (activeHurtSplash != null && GodotObject.IsInstanceValid(activeHurtSplash))
                {
                    float p = (simTime - hurtSplashStart) / 0.55f;
                    if (p >= 1.0f) { activeHurtSplash.QueueFree(); activeHurtSplash = null; }
                    else activeHurtSplash.SetDeterministicProgress(p);
                }
            }

            async Task CaptureSegment(
                string segId,
                string label,
                string animName,
                float playDuration,
                bool loop,
                bool saveCloseup,
                Func<float, Task>? onTime = null,
                (float atT, string fullName)? saveFullStill = null)
            {
                if (firstSeg)
                {
                    animState.Call("clear_tracks");
                    skeleton.Call("set_to_setup_pose");
                    using Variant ev = animState.Call("set_animation", animName, loop, 0);
                    ev.AsGodotObject()!.Call("set_mix_duration", 0f);
                    firstSeg = false;
                }
                else
                {
                    using Variant ev = animState.Call("set_animation", animName, loop, 0);
                    ev.AsGodotObject()!.Call("set_mix_duration", 0.15f);
                }

                int steps = Math.Max(1, (int)Math.Ceiling(playDuration * fps));
                bool savedStill = false;
                for (int s = 0; s < steps; s++)
                {
                    float t = Math.Min(s * dt, playDuration);
                    if (onTime != null)
                        await onTime(t);
                    simTime += dt;
                    sprite.Call("update_skeleton", dt);
                    bg.SetDeterministicTime(simTime);
                    bg._Process(dt);
                    if (node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName) is { } bm)
                        bm.StepDeterministic(dt);
                    if (node.GetNodeOrNull<NPicassoBeastTheatreProps>(NPicassoBeastTheatreProps.NodeName) is { } pp)
                        pp.SetDeterministicTime(simTime);
                    if (node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName) is { } spAura)
                        spAura.SetDeterministicTime(simTime);
                    whaleMat?.SetShaderParameter("time_sec", simTime);
                    whaleMat?.SetShaderParameter("starry_intensity", bg.VanGoghSkyCurrentProgress);
                    whaleMat?.SetShaderParameter("paint_surge", bg.VanGoghSkySurge);
                    UpdateActiveVfx();

                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using var fullImg = viewport.GetTexture().GetImage();
                    if (saveFullStill.HasValue && !savedStill && t >= saveFullStill.Value.atT)
                    {
                        savedStill = true;
                        fullImg.SavePng(Path.Combine(output, saveFullStill.Value.fullName));
                    }

                    using var wideImg = (Image)fullImg.Duplicate();
                    wideImg.Resize(960, 540, Image.Interpolation.Lanczos);
                    string wideName = $"wide_{globalFrame:D4}.png";
                    wideImg.SavePng(Path.Combine(output, wideName));

                    string? closeName = null;
                    if (saveCloseup)
                    {
                        using var cropped = fullImg.GetRegion(closeupRect);
                        cropped.Resize(768, 432, Image.Interpolation.Lanczos);
                        closeName = $"close_{globalFrame:D4}.png";
                        cropped.SavePng(Path.Combine(output, closeName));
                    }

                    var morphNode = node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName);
                    manifest.Add(new
                    {
                        frame = globalFrame,
                        wide = wideName,
                        closeup = closeName,
                        segment = segId,
                        label,
                        anim = animName,
                        t = Math.Round(t, 3),
                        form = bg.ActiveImaginationStyleId,
                        waveProgress = Math.Round(bg.StyleWaveProgress, 3),
                        morphProgress = Math.Round(morphNode?.MorphProgress ?? 1.0, 3),
                        morphActive = morphNode?.IsMorphActive ?? false,
                    });
                    globalFrame++;
                }
            }

            // 1. Pre-switch 100% Starry Night beat (0.55s)
            await CaptureSegment("starry_pre", "星夜形态 · 形态切换前夕", "idle_loop", 0.55f, loop: true, saveCloseup: false);

            // 2. Inside-Out Prismatic Shatter Morph -> Picasso Synthetic Cubism Form! (1.35s)
            bool didWaveToPicasso = false;
            await CaptureSegment("radial_to_picasso", "由内而外变身 · 巨鲸胸核几何棱镜裂变并同步席卷回廊", "rewrite_surge", 1.35f, loop: false, saveCloseup: true, t =>
            {
                if (!didWaveToPicasso && t >= 0.05f)
                {
                    didWaveToPicasso = true;
                    scribbles.TransitionToFormStyle(
                        PicassoImaginationForm.PicassoFormId,
                        ImaginationCorridorStyleSpec.Picasso,
                        triggerRadialWave: true,
                        originCorridorUv: beastOrigin,
                        waveDurationSeconds: 1.05f,
                        surge: 0.92f,
                        instant: false);
                    node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName)?.SetProcess(false);
                    activeMorphBurst?.QueueFree();
                    activeMorphBurst = NImaginationMorphBurstVfx.Create(node.Position + new Vector2(0f, -310f), styleMode: 2);
                    activeMorphBurst.SetDeterministicProgress(0f);
                    morphBurstStart = simTime;
                    room.AddChild(activeMorphBurst);
                    activeBurst = NPicassoPrismBurstVfx.Create(node.Position + new Vector2(-10f, -245f), 14);
                    activeBurst.SetDeterministicProgress(0f);
                    burstStart = simTime;
                    room.AddChild(activeBurst);
                }
                return Task.CompletedTask;
            }, saveFullStill: (0.30f, "picasso_full_wave.png"));

            // 3. Full Living 9 FPS Picasso Cubism Corridor + Stained-Glass Sunbeams + Multi-Perspective Boss Aura (2.20s)
            await CaptureSegment("picasso_idle", "立体主义形态 · 彩窗光柱/多视角色面/八角灯晕与巨鲸待机", "idle_loop", 2.20f, loop: true, saveCloseup: true,
                saveFullStill: (1.05f, "picasso_full_hero.png"));

            // 4. CUBIST_FACET_MOVE (M1): Sky-rearing roar + 24 Block + 2 Strength + Prism Burst! (1.50s)
            bool didFacet = false;
            await CaptureSegment("cubist_facet", "多面重构 · 昂首咆哮 + 24 格挡 + 2 力量 + 棱镜爆发", "rewrite_surge", 1.50f, loop: false, saveCloseup: true, async t =>
            {
                if (!didFacet && t >= 0.56f)
                {
                    didFacet = true;
                    await CreatureCmd.GainBlock(beast.Creature, PicassoImaginationForm.CubistFacetBlock, ValueProp.Move, null);
                    await PowerCmd.Apply<StrengthPower>(Choice, beast.Creature, PicassoImaginationForm.CubistFacetStrength, beast.Creature, null, silent: true);
                    refreshValues?.Invoke(stateDisplay, null);
                    node.GetNodeOrNull<NPicassoBeastTheatreProps>(NPicassoBeastTheatreProps.NodeName)?.TriggerPulse(1.35f);
                    activeBurst?.QueueFree();
                    activeBurst = NPicassoPrismBurstVfx.Create(node.Position + new Vector2(-10f, -245f), 16);
                    activeBurst.SetDeterministicProgress(0f);
                    burstStart = simTime;
                    room.AddChild(activeBurst);
                    scribbles.TriggerPaintSurgePulse(surge: 0.80f, decaySeconds: 1.4f);
                }
            });

            // 5. PERSPECTIVE_CLEAVE_MOVE (M2, impasto_tide!): 3-beat serpentine Cubist prism cleaves! (1.65s)
            bool didCleaveBeat0 = false;
            bool didCleaveBeat1 = false;
            bool didCleaveBeat2 = false;
            await CaptureSegment("perspective_cleave", "透视裂切 · impasto_tide 三段蛇形棱镜弧刃连斩 + 预约解构", "impasto_tide", 1.65f, loop: false, saveCloseup: true, t =>
            {
                if (!didCleaveBeat0 && t >= ThingsImaginationBeast.ImpastoTideContacts[0])
                {
                    didCleaveBeat0 = true;
                    activeCleavePlayer = NPicassoPerspectiveCleaveVfx.Create(playerNode.Position + new Vector2(36f, -145f), beat: 0);
                    activeCleavePlayer.SetDeterministicProgress(0f);
                    cleavePlayerStart = simTime;
                    room.AddChild(activeCleavePlayer);
                    node.GetNodeOrNull<NPicassoBeastTheatreProps>(NPicassoBeastTheatreProps.NodeName)?.TriggerPulse(0.95f);
                }
                if (!didCleaveBeat1 && t >= ThingsImaginationBeast.ImpastoTideContacts[1])
                {
                    didCleaveBeat1 = true;
                    activeCleaveMid = NPicassoPerspectiveCleaveVfx.Create(playerNode.Position + new Vector2(28f, -152f), beat: 1);
                    activeCleaveMid.SetDeterministicProgress(0f);
                    cleaveMidStart = simTime;
                    room.AddChild(activeCleaveMid);
                    node.GetNodeOrNull<NPicassoBeastTheatreProps>(NPicassoBeastTheatreProps.NodeName)?.TriggerPulse(1.12f);
                }
                if (!didCleaveBeat2 && t >= ThingsImaginationBeast.ImpastoTideContacts[2])
                {
                    didCleaveBeat2 = true;
                    activeCleaveBeast = NPicassoPerspectiveCleaveVfx.Create(playerNode.Position + new Vector2(20f, -146f), beat: 1);
                    activeCleaveBeast.SetDeterministicProgress(0f);
                    cleaveBeastStart = simTime;
                    room.AddChild(activeCleaveBeast);
                    node.GetNodeOrNull<NPicassoBeastTheatreProps>(NPicassoBeastTheatreProps.NodeName)?.TriggerPulse(1.35f);
                }
                return Task.CompletedTask;
            }, saveFullStill: (1.12f, "picasso_full_cleave.png"));

            // 5b. Crisp V3 Knockback Hurt + Geometric Prism Shatter! (0.55s)
            bool didPicassoHurt = false;
            await CaptureSegment("picasso_hurt", "立体主义受击 · 后仰震颤 + 几何彩窗碎裂", "hurt", 0.55f, loop: false, saveCloseup: true, t =>
            {
                if (!didPicassoHurt && t >= 0.04f)
                {
                    didPicassoHurt = true;
                    activeHurtSplash = NPicassoHurtPrismSplashVfx.Create(node.Position + new Vector2(0f, -310f));
                    activeHurtSplash.SetDeterministicProgress(0f);
                    hurtSplashStart = simTime;
                    room.AddChild(activeHurtSplash);
                    node.GetNodeOrNull<NPicassoBeastTheatreProps>(NPicassoBeastTheatreProps.NodeName)?.TriggerPulse(0.95f, isHurt: true);
                }
                return Task.CompletedTask;
            });

            // 6. PRISM_REFRACT_MOVE (M3): Prism Lance hits BEFORE post-hit Reverse inside-out morph! (1.95s)
            bool didRefract = false;
            bool didRefractLance = false;
            bool didReverseMorph = false;
            await CaptureSegment("prism_refract", "棱镜重塑 · 彩窗光矛贯穿 → 后手星夜破镜切出", "starry_deluge", 1.95f, loop: false, saveCloseup: true, t =>
            {
                if (!didRefract && t >= 0.40f)
                {
                    didRefract = true;
                    activeBurst?.QueueFree();
                    activeBurst = NPicassoPrismBurstVfx.Create(node.Position + new Vector2(-10f, -245f), 16);
                    activeBurst.SetDeterministicProgress(0f);
                    burstStart = simTime;
                    room.AddChild(activeBurst);
                }
                if (!didRefractLance && t >= 0.78f)
                {
                    didRefractLance = true;
                    activeLance?.QueueFree();
                    activeLance = NPicassoPrismLanceVfx.Create(
                        node.Position + new Vector2(-195f, -305f),
                        playerNode.Position + new Vector2(20f, -135f));
                    activeLance.SetDeterministicProgress(0f);
                    lanceStart = simTime;
                    room.AddChild(activeLance);
                }
                if (!didReverseMorph && t >= 1.12f)
                {
                    didReverseMorph = true;
                    activeMorphBurst?.QueueFree();
                    activeMorphBurst = NImaginationMorphBurstVfx.Create(node.Position + new Vector2(0f, -310f), styleMode: 0);
                    activeMorphBurst.SetDeterministicProgress(0f);
                    morphBurstStart = simTime;
                    room.AddChild(activeMorphBurst);
                    scribbles.TransitionToFormStyle(
                        StarryNightImaginationForm.StarryNightFormId,
                        ImaginationCorridorStyleSpec.StarryNight,
                        triggerRadialWave: true,
                        originCorridorUv: beastOrigin,
                        waveDurationSeconds: 0.90f,
                        surge: 0.90f,
                        instant: false);
                    node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName)?.SetProcess(false);
                }
                return Task.CompletedTask;
            }, saveFullStill: (0.98f, "picasso_full_lance.png"));

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"PicassoForm showcase render: PASS ({globalFrame} frames -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            nodes.Clear();
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task RenderDeconstructedCardShowcasePreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "deconstructed-card-preview");
        Directory.CreateDirectory(output);
        foreach (string old in Directory.GetFiles(output, "*.png"))
            File.Delete(old);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var harmony = new Harmony("ThingsDeconstructed.CardShowcase");
        PatchScribbledCardHooks(harmony);

        var (state, _) = ImaginationBeastScenario(1, ascension: 0, seed: "deconstructed-card-vfx-v1");
        var player = state.Players[0];

        var originalBash = state.CreateCard<Bash>(player);
        CardCmd.Upgrade(originalBash);
        await CardPileCmd.Add(originalBash, PileType.Hand);

        var portraitHalf = state.CloneCard(originalBash);
        portraitHalf.ClearEnchantmentInternal();
        portraitHalf.RemoveKeyword(CardKeyword.Ethereal);
        portraitHalf.AddKeyword(CardKeyword.Retain);
        portraitHalf.EnergyCost.SetThisCombat(1);
        portraitHalf.InvokeEnergyCostChanged();
        var affP = (await CardCmd.Afflict<ThingsDeconstructed>(portraitHalf, 1m))!;
        affP.InitializeFragment(1, DeconstructedFragmentKind.Portrait);

        var descHalf = state.CloneCard(originalBash);
        descHalf.ClearEnchantmentInternal();
        descHalf.RemoveKeyword(CardKeyword.Ethereal);
        descHalf.AddKeyword(CardKeyword.Retain);
        descHalf.EnergyCost.SetThisCombat(1);
        descHalf.InvokeEnergyCostChanged();
        var affD = (await CardCmd.Afflict<ThingsDeconstructed>(descHalf, 1m))!;
        affD.InitializeFragment(1, DeconstructedFragmentKind.Description);

        await CardPileCmd.Add([portraitHalf, descHalf], player.PlayerCombatState!.Hand, CardPilePosition.Bottom, null, true, true);

        var viewport = new SubViewport
        {
            Size = new Vector2I(1420, 660),
            Disable3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var backdrop = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://images/rooms/imagination_beast/picasso_corridor.png"),
            Size = new Vector2(1420, 660),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            Modulate = new Color(0.56f, 0.52f, 0.48f, 1.0f),
        };
        viewport.AddChild(backdrop);

        var cardScene = GD.Load<PackedScene>("res://scenes/cards/card.tscn");
        var nOrig = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        var nPort = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        var nDesc = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        nOrig.Model = originalBash;
        nPort.Model = portraitHalf;
        nDesc.Model = descHalf;
        nOrig.Scale = new Vector2(1.04f, 1.04f);
        nPort.Scale = new Vector2(1.04f, 1.04f);
        nDesc.Scale = new Vector2(1.04f, 1.04f);
        viewport.AddChild(nOrig);
        viewport.AddChild(nPort);
        viewport.AddChild(nDesc);

        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        nOrig.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
        nPort.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
        nDesc.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
        for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        NDeconstructedCardOverlay? FindDeconOverlay(MegaCrit.Sts2.Core.Nodes.Cards.NCard nc)
        {
            var container = nc.OverlayContainer;
            if (container != null)
            {
                for (int i = 0; i < container.GetChildCount(); i++)
                {
                    if (container.GetChild(i) is NDeconstructedCardOverlay existing)
                        return existing;
                }
            }
            return null;
        }

        NDeconstructedCardOverlay ovPort = FindDeconOverlay(nPort) ?? throw new InvalidOperationException("Portrait Half missing NDeconstructedCardOverlay!");
        NDeconstructedCardOverlay ovDesc = FindDeconOverlay(nDesc) ?? throw new InvalidOperationException("Description Half missing NDeconstructedCardOverlay!");

        try
        {
            // 0. Save crisp 3-up hero comparison still: [Original Bash+ | Portrait Half (Art Only) | Description Half (Text Only)]
            nOrig.Visible = true;
            nPort.Visible = true;
            nDesc.Visible = true;
            nOrig.Position = new Vector2(265f, 345f);
            nPort.Position = new Vector2(710f, 345f);
            nDesc.Position = new Vector2(1155f, 345f);
            ovPort.SetDeterministicTime(0.6f, 0.28f);
            ovDesc.SetDeterministicTime(0.9f, 0.28f);
            for (int f = 0; f < 3; f++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            RenderingServer.ForceDraw(false);
            using (var cmpImg = viewport.GetTexture().GetImage())
            {
                cmpImg.SavePng(Path.Combine(output, "deconstructed_comparison.png"));
            }

            const float fps = 20f;
            const float dt = 1f / fps;
            float simTime = 0f;
            int frameIdx = 0;
            var manifest = new List<object>();

            async Task StepFrames(string segId, string label, float dur, Action<float>? onTime = null)
            {
                int count = Math.Max(1, (int)Math.Ceiling(dur * fps));
                for (int s = 0; s < count; s++)
                {
                    float t = s * dt;
                    onTime?.Invoke(t);
                    simTime += dt;
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    using var img = viewport.GetTexture().GetImage();
                    string fname = $"decon_card_{frameIdx:D4}.png";
                    img.SavePng(Path.Combine(output, fname));
                    manifest.Add(new { frame = frameIdx, file = fname, segment = segId, label, t = Math.Round(t, 3) });
                    frameIdx++;
                }
            }

            Vector2 centerPos = new(710f, 345f);
            Vector2 leftSplitPos = new(440f, 345f);
            Vector2 rightSplitPos = new(980f, 345f);

            // 1. Original Bash+ centered (0.65s)
            nOrig.Visible = true;
            nOrig.Position = centerPos;
            nOrig.Modulate = Colors.White;
            nPort.Visible = false;
            nDesc.Visible = false;
            await StepFrames("orig_hold", "原牌 · 2费升级版痛击+（完整卡面与描述）", 0.65f);

            // 2. Split Cleave VFX: Bash+ splits cleanly into Portrait Half (left) + Description Half (right)! (0.75s)
            nOrig.Visible = false;
            nPort.Visible = true;
            nDesc.Visible = true;
            var splitVfx = NDeconstructedSplitVfx.Create(centerPos);
            viewport.AddChild(splitVfx);
            await StepFrames("split_cleave", "解构拆分 · 棱镜刃劈开原牌为 1费保留 卡面片 + 描述片", 0.75f, t =>
            {
                float p = Math.Clamp(t / 0.68f, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - p, 2.4f);
                nPort.Position = centerPos.Lerp(leftSplitPos, ease);
                nDesc.Position = centerPos.Lerp(rightSplitPos, ease);
                ovPort.SetDeterministicTime(simTime, Math.Clamp(t, 0f, 0.28f));
                ovDesc.SetDeterministicTime(simTime, Math.Clamp(t, 0f, 0.28f));
                splitVfx.SetDeterministicProgress(p);
            });
            splitVfx.QueueFree();

            // 3. Living 8 FPS Synthetic Cubism side-by-side hold (2.00s)
            nPort.Position = leftSplitPos;
            nDesc.Position = rightSplitPos;
            await StepFrames("split_idle", "手牌常驻 · 左：卡面片（保留·仅卡面） / 右：描述片（保留·仅文本）", 2.00f, _ =>
            {
                ovPort.SetDeterministicTime(simTime);
                ovDesc.SetDeterministicTime(simTime);
            });

            // 4. Play Portrait Half -> 0 effect, shatters upward in Cubist prisms while Description Half stays retained! (0.75s)
            nPort.Visible = false;
            var asm1 = NDeconstructedAssembleVfx.Create(leftSplitPos, DeconstructedFragmentKind.Portrait);
            viewport.AddChild(asm1);
            await StepFrames("play_portrait", "打出卡面片 · 耗1费无效果，棱镜消散并记录第一片", 0.75f, t =>
            {
                asm1.SetDeterministicProgress(Math.Clamp(t / 0.64f, 0f, 1f));
                ovDesc.SetDeterministicTime(simTime);
            });
            asm1.QueueFree();

            // 5. Play Description Half -> 0 effect, shatters upward in Cubist prisms! (0.75s)
            nDesc.Visible = false;
            var asm2 = NDeconstructedAssembleVfx.Create(rightSplitPos, DeconstructedFragmentKind.Description);
            viewport.AddChild(asm2);
            await StepFrames("play_desc", "打出描述片 · 耗1费无效果，双片集齐触发几何拼合！", 0.75f, t =>
            {
                asm2.SetDeterministicProgress(Math.Clamp(t / 0.64f, 0f, 1f));
            });
            asm2.QueueFree();

            // 6. Inward Geometric Reassembly -> exact original Bash+ snaps back into Hand! (1.25s)
            var reasm = NDeconstructedReassembleVfx.Create(centerPos);
            viewport.AddChild(reasm);
            await StepFrames("reassemble", "拼合还原 · 棱镜向心聚拢，原版 2费痛击+ 完整回到手牌！", 1.25f, t =>
            {
                float rp = Math.Clamp(t / 0.76f, 0f, 1f);
                reasm.SetDeterministicProgress(rp);
                if (t >= 0.36f)
                {
                    nOrig.Visible = true;
                    float pop = Math.Clamp((t - 0.36f) / 0.24f, 0f, 1f);
                    float sc = pop < 0.6f
                        ? Mathf.Lerp(0.74f, 1.12f, pop / 0.6f)
                        : Mathf.Lerp(1.12f, 1.04f, (pop - 0.6f) / 0.4f);
                    nOrig.Position = centerPos;
                    nOrig.Scale = new Vector2(sc, sc);
                }
            });
            reasm.QueueFree();

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ThingsDeconstructed card VFX showcase render: PASS ({frameIdx} frames -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task RenderInkWashShowcasePreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "inkwash-preview");
        Directory.CreateDirectory(output);
        foreach (string old in Directory.GetFiles(output, "*.png"))
            File.Delete(old);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var (state, beast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-inkwash-showcase");
        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        const string bgPath = "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;

        var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, beast.Creature);
        var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
        node.Position = new Vector2(1290f, 770f);

        var playerNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(playerNode, state.Players[0].Creature);
        var playerVisuals = state.Players[0].Character.CreateVisuals();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(playerNode, playerVisuals);
        playerNode.Position = new Vector2(470f, 785f);

        var harmony = new Harmony("ThingsImaginationBeast.InkWashShowcase");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ImaginationBeastCreatureNode)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        PatchScribbledCardHooks(harmony);

        try
        {
            ActionRoom = null;
            nodes.Add(playerNode);
            nodes.Add(node);
            room.AddChild(playerNode);
            room.AddChild(node);
            for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ActionRoom = room;

            bg.RefreshBindingsAndApply();
            var sprite = visuals.GetNode<Node2D>("Visuals");
            sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            ActionSprites = [sprite];

            var stateDisplay = (NCreatureStateDisplay?)typeof(NCreature)
                .GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(node);
            var refreshValues = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            NImaginationNameplateController? nameplateCtrl = stateDisplay != null
                ? NImaginationNameplateController.EnsureAttached(stateDisplay, beast.Creature)
                : null;
            nameplateCtrl?.SetDeterministicMorphProgress(
                StarryNightImaginationForm.StarryNightFormId,
                "想象之兽",
                "星夜之兽",
                NImaginationNameplateController.TotalMorphDuration + 0.5f,
                targetIsStyleName: true);

            await beast.BeforeCombatStart();
            if (stateDisplay != null)
            {
                stateDisplay.Modulate = Colors.White;
                refreshValues?.Invoke(stateDisplay, null);
            }
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
            var skeleton = sprite.Call("get_skeleton").AsGodotObject()!;
            var animState = sprite.Call("get_animation_state").AsGodotObject()!;
            var whaleMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;

            scribbles.SetOpeningFormStyle(StarryNightImaginationForm.StarryNightFormId, ImaginationCorridorStyleSpec.StarryNight);
            scribbles.SetPaintStage(3, surge: 0.2f, instant: true, fadeSeconds: 0f);
            refreshValues?.Invoke(stateDisplay, null);
            bg.SetProcess(false);

            const float fps = 20f;
            const float dt = 1f / fps;
            float simTime = 0f;
            int globalFrame = 0;
            bool firstSeg = true;
            var manifest = new List<object>();

            NInkWashBrushSweepVfx? activeSweep0 = null;
            float sweep0Start = 0f;
            NInkWashBrushSweepVfx? activeSweep1 = null;
            float sweep1Start = 0f;
            NInkWashBlankMistVfx? activeMist = null;
            float mistStart = 0f;
            NInkWashSumiTorrentVfx? activeTorrent = null;
            float torrentStart = 0f;
            NImaginationMorphBurstVfx? activeMorphBurst = null;
            float morphBurstStart = 0f;
            NInkWashHurtSplashVfx? activeHurtSplash = null;
            float hurtSplashStart = 0f;

            Vector2 beastOrigin = bg.ResolveCreatureCorridorUv(node);
            Rect2I closeupRect = new(740, 210, 1080, 608);

            void UpdateActiveVfx()
            {
                if (activeSweep0 != null && GodotObject.IsInstanceValid(activeSweep0))
                {
                    float p = (simTime - sweep0Start) / 0.72f;
                    if (p >= 1.0f) { activeSweep0.QueueFree(); activeSweep0 = null; }
                    else activeSweep0.SetDeterministicProgress(p);
                }
                if (activeSweep1 != null && GodotObject.IsInstanceValid(activeSweep1))
                {
                    float p = (simTime - sweep1Start) / 0.72f;
                    if (p >= 1.0f) { activeSweep1.QueueFree(); activeSweep1 = null; }
                    else activeSweep1.SetDeterministicProgress(p);
                }
                if (activeMist != null && GodotObject.IsInstanceValid(activeMist))
                {
                    float p = (simTime - mistStart) / 0.96f;
                    if (p >= 1.0f) { activeMist.QueueFree(); activeMist = null; }
                    else activeMist.SetDeterministicProgress(p);
                }
                if (activeTorrent != null && GodotObject.IsInstanceValid(activeTorrent))
                {
                    float p = (simTime - torrentStart) / 0.94f;
                    if (p >= 1.0f) { activeTorrent.QueueFree(); activeTorrent = null; }
                    else activeTorrent.SetDeterministicProgress(p);
                }
                if (activeMorphBurst != null && GodotObject.IsInstanceValid(activeMorphBurst))
                {
                    float p = (simTime - morphBurstStart) / 0.74f;
                    if (p >= 1.0f) { activeMorphBurst.QueueFree(); activeMorphBurst = null; }
                    else activeMorphBurst.SetDeterministicProgress(p);
                }
                if (activeHurtSplash != null && GodotObject.IsInstanceValid(activeHurtSplash))
                {
                    float p = (simTime - hurtSplashStart) / 0.58f;
                    if (p >= 1.0f) { activeHurtSplash.QueueFree(); activeHurtSplash = null; }
                    else activeHurtSplash.SetDeterministicProgress(p);
                }
            }

            async Task CaptureSegment(
                string segId,
                string label,
                string animName,
                float playDuration,
                bool loop,
                bool saveCloseup,
                Func<float, Task>? onTime = null,
                (float atT, string fullName)? saveFullStill = null)
            {
                if (firstSeg)
                {
                    animState.Call("clear_tracks");
                    skeleton.Call("set_to_setup_pose");
                    using Variant ev = animState.Call("set_animation", animName, loop, 0);
                    ev.AsGodotObject()!.Call("set_mix_duration", 0f);
                    firstSeg = false;
                }
                else
                {
                    using Variant ev = animState.Call("set_animation", animName, loop, 0);
                    ev.AsGodotObject()!.Call("set_mix_duration", 0.15f);
                }

                int steps = Math.Max(1, (int)Math.Ceiling(playDuration * fps));
                bool savedStill = false;
                for (int s = 0; s < steps; s++)
                {
                    float t = Math.Min(s * dt, playDuration);
                    if (onTime != null)
                        await onTime(t);
                    simTime += dt;
                    sprite.Call("update_skeleton", dt);
                    bg.SetDeterministicTime(simTime);
                    bg._Process(dt);
                    if (node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName) is { } bm)
                        bm.StepDeterministic(dt);
                    if (node.GetNodeOrNull<NInkWashBeastTheatreProps>(NInkWashBeastTheatreProps.NodeName) is { } ip)
                        ip.SetDeterministicTime(simTime);
                    if (node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName) is { } spAura)
                        spAura.SetDeterministicTime(simTime);
                    whaleMat?.SetShaderParameter("time_sec", simTime);
                    whaleMat?.SetShaderParameter("starry_intensity", bg.VanGoghSkyCurrentProgress);
                    whaleMat?.SetShaderParameter("paint_surge", bg.VanGoghSkySurge);
                    UpdateActiveVfx();

                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using var fullImg = viewport.GetTexture().GetImage();
                    if (saveFullStill.HasValue && !savedStill && t >= saveFullStill.Value.atT)
                    {
                        savedStill = true;
                        fullImg.SavePng(Path.Combine(output, saveFullStill.Value.fullName));
                    }

                    using var wideImg = (Image)fullImg.Duplicate();
                    wideImg.Resize(960, 540, Image.Interpolation.Lanczos);
                    string wideName = $"wide_{globalFrame:D4}.png";
                    wideImg.SavePng(Path.Combine(output, wideName));

                    string? closeName = null;
                    if (saveCloseup)
                    {
                        using var cropped = fullImg.GetRegion(closeupRect);
                        cropped.Resize(768, 432, Image.Interpolation.Lanczos);
                        closeName = $"close_{globalFrame:D4}.png";
                        cropped.SavePng(Path.Combine(output, closeName));
                    }

                    var morphNode = node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName);
                    manifest.Add(new
                    {
                        frame = globalFrame,
                        wide = wideName,
                        closeup = closeName,
                        segment = segId,
                        label,
                        anim = animName,
                        t = Math.Round(t, 3),
                        form = bg.ActiveImaginationStyleId,
                        waveProgress = Math.Round(bg.StyleWaveProgress, 3),
                        morphProgress = Math.Round(morphNode?.MorphProgress ?? 1.0, 3),
                        morphActive = morphNode?.IsMorphActive ?? false,
                    });
                    globalFrame++;
                }
            }

            // 1. Pre-switch 100% Starry Night beat (0.55s)
            await CaptureSegment("starry_pre", "星夜形态 · 形态切换前夕", "idle_loop", 0.55f, loop: true, saveCloseup: false);

            // 2. Inside-Out Capillary Xuan-Paper Ink-Bleed Morph -> Song-Yuan InkWash Form! (1.35s)
            bool didWaveToInk = false;
            await CaptureSegment("radial_to_inkwash", "由内而外变身 · 宣纸毛细晕染从巨鲸胸核席卷宋元山水回廊", "rewrite_surge", 1.35f, loop: false, saveCloseup: true, t =>
            {
                if (!didWaveToInk && t >= 0.05f)
                {
                    didWaveToInk = true;
                    scribbles.TransitionToFormStyle(
                        InkWashImaginationForm.InkWashFormId,
                        ImaginationCorridorStyleSpec.InkWash,
                        triggerRadialWave: true,
                        originCorridorUv: beastOrigin,
                        waveDurationSeconds: 1.05f,
                        surge: 0.92f,
                        instant: false);
                    node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName)?.SetProcess(false);
                    activeMorphBurst?.QueueFree();
                    activeMorphBurst = NImaginationMorphBurstVfx.Create(node.Position + new Vector2(0f, -310f), styleMode: 3);
                    activeMorphBurst.SetDeterministicProgress(0f);
                    morphBurstStart = simTime;
                    room.AddChild(activeMorphBurst);
                    activeMist = NInkWashBlankMistVfx.Create(node.Position + new Vector2(-10f, -245f), 14);
                    activeMist.SetDeterministicProgress(0f);
                    mistStart = simTime;
                    room.AddChild(activeMist);
                }
                return Task.CompletedTask;
            }, saveFullStill: (0.34f, "inkwash_full_wave.png"));

            // 3. Living 60 FPS Song-Yuan Ink-Wash Corridor + Gliding Cranes + Mist Bands + Zen Enso Halo (2.20s)
            await CaptureSegment("inkwash_idle", "水墨写意形态 · 宣纸留白/飞鹤云岚/朱砂赤日与禅圆水墨巨鲸待机", "idle_loop", 2.20f, loop: true, saveCloseup: true,
                saveFullStill: (1.05f, "inkwash_full_hero.png"));

            // 4. INK_CALLIGRAPHY_MOVE (M1, brush_sweep!): Single heavy 140-deg calligraphic sumi sweep + queues 2 BlankSpace! (1.45s)
            bool didSweep0 = false;
            await CaptureSegment("ink_calligraphy", "泼墨重挥 · brush_sweep 重墨挥鳍一击 + 预约手牌【留白】", "brush_sweep", 1.45f, loop: false, saveCloseup: true, t =>
            {
                if (!didSweep0 && t >= ThingsImaginationBeast.BrushSweepContact)
                {
                    didSweep0 = true;
                    activeSweep0 = NInkWashBrushSweepVfx.Create(playerNode.Position + new Vector2(30f, -145f), beat: 0);
                    activeSweep0.SetDeterministicProgress(0f);
                    sweep0Start = simTime;
                    room.AddChild(activeSweep0);
                    node.GetNodeOrNull<NInkWashBeastTheatreProps>(NInkWashBeastTheatreProps.NodeName)?.TriggerPulse(1.25f);
                }
                return Task.CompletedTask;
            }, saveFullStill: (0.90f, "inkwash_full_sweep.png"));

            // 5. WATERFALL_INK_MOVE (M2): 泼墨飞瀑 Dragon Torrent (pure InkWash form!) (1.70s)
            bool didWaterfall = false;
            bool didTorrent = false;
            await CaptureSegment("waterfall_ink", "飞瀑泼墨 · 焦墨飞瀑墨浪贯穿 + 水墨筑甲", "starry_deluge", 1.70f, loop: false, saveCloseup: true, t =>
            {
                if (!didWaterfall && t >= 0.40f)
                {
                    didWaterfall = true;
                    activeMist?.QueueFree();
                    activeMist = NInkWashBlankMistVfx.Create(node.Position + new Vector2(-10f, -245f), 16);
                    activeMist.SetDeterministicProgress(0f);
                    mistStart = simTime;
                    room.AddChild(activeMist);
                    node.GetNodeOrNull<NInkWashBeastTheatreProps>(NInkWashBeastTheatreProps.NodeName)?.TriggerPulse(1.30f);
                }
                if (!didTorrent && t >= 0.78f)
                {
                    didTorrent = true;
                    activeTorrent?.QueueFree();
                    activeTorrent = NInkWashSumiTorrentVfx.Create(
                        node.Position + new Vector2(-195f, -305f),
                        playerNode.Position + new Vector2(20f, -135f));
                    activeTorrent.SetDeterministicProgress(0f);
                    torrentStart = simTime;
                    room.AddChild(activeTorrent);
                }
                return Task.CompletedTask;
            }, saveFullStill: (1.02f, "inkwash_full_torrent.png"));

            // 5b. Wet Sumi-Ink Hurt Splatter! (0.55s)
            bool didInkHurt = false;
            await CaptureSegment("inkwash_hurt", "水墨受击 · 浓墨四溅 + 朱砂火星飞散", "hurt", 0.55f, loop: false, saveCloseup: true, t =>
            {
                if (!didInkHurt && t >= 0.04f)
                {
                    didInkHurt = true;
                    activeHurtSplash = NInkWashHurtSplashVfx.Create(node.Position + new Vector2(0f, -310f));
                    activeHurtSplash.SetDeterministicProgress(0f);
                    hurtSplashStart = simTime;
                    room.AddChild(activeHurtSplash);
                    node.GetNodeOrNull<NInkWashBeastTheatreProps>(NInkWashBeastTheatreProps.NodeName)?.TriggerPulse(0.95f, isHurt: true);
                }
                return Task.CompletedTask;
            });

            // 6. CLOUD_BLANK_MOVE (M3): manic_draft 26 Block + 2 Strength + Blank Mist + post-cast Reverse morph out! (1.95s)
            bool didCloudBlank = false;
            bool didInkReverseMorph = false;
            await CaptureSegment("cloud_blank", "留白云岚 · manic_draft 筑甲 + 力量 + 墨雾绽放 → 施放后切回星夜", "manic_draft", 1.95f, loop: false, saveCloseup: true, async t =>
            {
                if (!didCloudBlank && t >= ThingsImaginationBeast.ManicDraftRelease)
                {
                    didCloudBlank = true;
                    await CreatureCmd.GainBlock(beast.Creature, InkWashImaginationForm.CloudBlankBlock, ValueProp.Move, null);
                    await PowerCmd.Apply<StrengthPower>(Choice, beast.Creature, InkWashImaginationForm.CloudBlankStrength, beast.Creature, null, silent: true);
                    refreshValues?.Invoke(stateDisplay, null);
                    node.GetNodeOrNull<NInkWashBeastTheatreProps>(NInkWashBeastTheatreProps.NodeName)?.TriggerPulse(1.35f);
                    activeMist?.QueueFree();
                    activeMist = NInkWashBlankMistVfx.Create(node.Position + new Vector2(-10f, -245f), 16);
                    activeMist.SetDeterministicProgress(0f);
                    mistStart = simTime;
                    room.AddChild(activeMist);
                    scribbles.TriggerPaintSurgePulse(surge: 0.80f, decaySeconds: 1.4f);
                }
                if (!didInkReverseMorph && t >= 0.96f)
                {
                    didInkReverseMorph = true;
                    activeMorphBurst?.QueueFree();
                    activeMorphBurst = NImaginationMorphBurstVfx.Create(node.Position + new Vector2(0f, -310f), styleMode: 0);
                    activeMorphBurst.SetDeterministicProgress(0f);
                    morphBurstStart = simTime;
                    room.AddChild(activeMorphBurst);
                    scribbles.TransitionToFormStyle(
                        StarryNightImaginationForm.StarryNightFormId,
                        ImaginationCorridorStyleSpec.StarryNight,
                        triggerRadialWave: true,
                        originCorridorUv: beastOrigin,
                        waveDurationSeconds: 0.90f,
                        surge: 0.90f,
                        instant: false);
                    node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName)?.SetProcess(false);
                }
            });

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"InkWashForm showcase render: PASS ({globalFrame} frames -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            nodes.Clear();
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task RenderBlankSpaceCardShowcasePreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "blankspace-card-preview");
        Directory.CreateDirectory(output);
        foreach (string old in Directory.GetFiles(output, "*.png"))
            File.Delete(old);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var harmony = new Harmony("ThingsBlankSpace.CardShowcase");
        PatchScribbledCardHooks(harmony);

        var (state, _) = ImaginationBeastScenario(1, ascension: 0, seed: "blankspace-card-vfx-v1");
        var player = state.Players[0];

        var origBash = state.CreateCard<Bash>(player);
        CardCmd.Upgrade(origBash);
        var blankBash = state.CreateCard<Bash>(player);
        CardCmd.Upgrade(blankBash);
        var origShrug = state.CreateCard<ShrugItOff>(player);
        var blankShrug = state.CreateCard<ShrugItOff>(player);

        await CardPileCmd.Add([origBash, blankBash, origShrug, blankShrug], player.PlayerCombatState!.Hand, CardPilePosition.Bottom, null, true, true);

        var affBash = (await CardCmd.Afflict<ThingsBlankSpace>(blankBash, 1m))!;
        affBash.InitializeBlankSpace(blankBash);
        var affShrug = (await CardCmd.Afflict<ThingsBlankSpace>(blankShrug, 1m))!;
        affShrug.InitializeBlankSpace(blankShrug);

        var viewport = new SubViewport
        {
            Size = new Vector2I(1520, 660),
            Disable3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var backdrop = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://images/rooms/imagination_beast/inkwash_corridor.png"),
            Size = new Vector2(1520, 660),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            Modulate = new Color(0.68f, 0.66f, 0.62f, 1.0f),
        };
        viewport.AddChild(backdrop);

        var cardScene = GD.Load<PackedScene>("res://scenes/cards/card.tscn");
        var nOrigBash = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        var nBlankBash = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        var nOrigShrug = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        var nBlankShrug = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        nOrigBash.Model = origBash;
        nBlankBash.Model = blankBash;
        nOrigShrug.Model = origShrug;
        nBlankShrug.Model = blankShrug;

        foreach (var nc in new[] { nOrigBash, nBlankBash, nOrigShrug, nBlankShrug })
        {
            nc.Scale = new Vector2(1.00f, 1.00f);
            viewport.AddChild(nc);
        }

        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        foreach (var nc in new[] { nOrigBash, nBlankBash, nOrigShrug, nBlankShrug })
            nc.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
        for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        NBlankSpaceCardOverlay? FindBlankOverlay(MegaCrit.Sts2.Core.Nodes.Cards.NCard nc)
        {
            var container = nc.OverlayContainer;
            if (container != null)
            {
                for (int i = 0; i < container.GetChildCount(); i++)
                {
                    if (container.GetChild(i) is NBlankSpaceCardOverlay existing)
                        return existing;
                }
            }
            return null;
        }

        NBlankSpaceCardOverlay ovBash = FindBlankOverlay(nBlankBash) ?? throw new InvalidOperationException("BlankSpace Bash+ missing NBlankSpaceCardOverlay!");
        NBlankSpaceCardOverlay ovShrug = FindBlankOverlay(nBlankShrug) ?? throw new InvalidOperationException("BlankSpace ShrugItOff missing NBlankSpaceCardOverlay!");

        try
        {
            // 0. Crisp 4-up comparison hero still: [痛击+ 原牌 | 痛击+ 留白 | 耸肩无视 原牌 | 耸肩无视 留白]
            nOrigBash.Position = new Vector2(215f, 340f);
            nBlankBash.Position = new Vector2(575f, 340f);
            nOrigShrug.Position = new Vector2(945f, 340f);
            nBlankShrug.Position = new Vector2(1305f, 340f);
            ovBash.SetDeterministicTime(0.6f, 0.36f);
            ovShrug.SetDeterministicTime(0.9f, 0.36f);
            for (int f = 0; f < 3; f++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            RenderingServer.ForceDraw(false);
            using (var cmpImg = viewport.GetTexture().GetImage())
            {
                cmpImg.SavePng(Path.Combine(output, "blankspace_comparison.png"));
            }

            const float fps = 20f;
            const float dt = 1f / fps;
            float simTime = 0f;
            int frameIdx = 0;
            var manifest = new List<object>();

            async Task StepFrames(string segId, string label, float dur, Action<float>? onTime = null)
            {
                int count = Math.Max(1, (int)Math.Ceiling(dur * fps));
                for (int s = 0; s < count; s++)
                {
                    float t = s * dt;
                    onTime?.Invoke(t);
                    simTime += dt;
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    using var img = viewport.GetTexture().GetImage();
                    string fname = $"blank_card_{frameIdx:D4}.png";
                    img.SavePng(Path.Combine(output, fname));
                    manifest.Add(new { frame = frameIdx, file = fname, segment = segId, label, t = Math.Round(t, 3) });
                    frameIdx++;
                }
            }

            Vector2 leftCardPos = new(495f, 340f);
            Vector2 rightCardPos = new(1025f, 340f);
            nOrigBash.Scale = new Vector2(1.06f, 1.06f);
            nBlankBash.Scale = new Vector2(1.06f, 1.06f);
            nOrigShrug.Scale = new Vector2(1.06f, 1.06f);
            nBlankShrug.Scale = new Vector2(1.06f, 1.06f);

            // 1. Original cards side by side: 痛击+ & 耸肩无视 (0.75s)
            nOrigBash.Visible = true;
            nOrigShrug.Visible = true;
            nBlankBash.Visible = false;
            nBlankShrug.Visible = false;
            nOrigBash.Position = leftCardPos;
            nOrigShrug.Position = rightCardPos;
            await StepFrames("orig_hold", "原牌 · 左：痛击+（伤害+易伤） / 右：耸肩无视（格挡+抽牌）", 0.75f);

            // 2. Xuan Rice-Paper BlankSpace Wash & Cinnabar "留白" Chop Stamp settle (0.85s)
            nOrigBash.Visible = false;
            nOrigShrug.Visible = false;
            nBlankBash.Visible = true;
            nBlankShrug.Visible = true;
            nBlankBash.Position = leftCardPos;
            nBlankShrug.Position = rightCardPos;
            await StepFrames("stamp_in", "施加【留白】· 宣纸云岚洗去附加效果，落款朱砂「留白」方印", 0.85f, t =>
            {
                ovBash.SetDeterministicTime(simTime, Math.Clamp(t, 0f, 0.36f));
                ovShrug.SetDeterministicTime(simTime, Math.Clamp(t - 0.12f, 0f, 0.36f));
            });

            // 3. Living 60 FPS serene mist breathing in Hand (1.35s)
            await StepFrames("blank_idle", "手牌留白常驻 · 仅保留纯粹伤害与纯粹格挡，宣纸水墨缓缓呼吸", 1.35f, _ =>
            {
                ovBash.SetDeterministicTime(simTime, 0.36f);
                ovShrug.SetDeterministicTime(simTime, 0.36f);
            });

            // 4. Live Strength (+3) & Dexterity (+2) scaling turns inked numbers jade-green! (1.25s)
            await PowerCmd.Apply<StrengthPower>(Choice, player.Creature, 3m, player.Creature, null, silent: true);
            await PowerCmd.Apply<DexterityPower>(Choice, player.Creature, 2m, player.Creature, null, silent: true);
            nBlankBash.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
            nBlankShrug.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
            await StepFrames("live_scaling", "实时属性联动 · +3力量/+2敏捷同步放大留白墨字（10→13、8→10）", 1.25f, _ =>
            {
                ovBash.SetDeterministicTime(simTime, 0.36f);
                ovShrug.SetDeterministicTime(simTime, 0.36f);
            });

            // 5. Play once -> mountain-cloud ink lift VFX reveals clean restored original cards! (1.10s)
            var liftBash = ovBash.CreateDetachedPreviewVfx();
            liftBash.Position = leftCardPos;
            liftBash.Scale = new Vector2(1.06f, 1.06f);
            viewport.AddChild(liftBash);
            var liftShrug = ovShrug.CreateDetachedPreviewVfx();
            liftShrug.Position = rightCardPos;
            liftShrug.Scale = new Vector2(1.06f, 1.06f);
            viewport.AddChild(liftShrug);

            nBlankBash.Visible = false;
            nBlankShrug.Visible = false;
            nOrigBash.Visible = true;
            nOrigShrug.Visible = true;
            nOrigBash.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
            nOrigShrug.UpdateVisuals(PileType.Hand, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);

            await StepFrames("ink_lift", "打出一次即散墨复原 · 留白云气与朱砂印消散，原牌完整回归！", 1.10f, t =>
            {
                liftBash.SetDeterministicProgress(Math.Clamp(t / 0.78f, 0f, 1f));
                liftShrug.SetDeterministicProgress(Math.Clamp((t - 0.12f) / 0.78f, 0f, 1f));
            });
            liftBash.QueueFree();
            liftShrug.QueueFree();

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ThingsBlankSpace card VFX showcase render: PASS ({frameIdx} frames -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task RenderAeroShowcasePreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "aero-preview");
        Directory.CreateDirectory(output);
        foreach (string old in Directory.GetFiles(output, "*.png"))
            File.Delete(old);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var (state, beast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-aero-showcase");
        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        const string bgPath = "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;

        var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, beast.Creature);
        var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
        node.Position = new Vector2(1290f, 770f);

        var playerNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(playerNode, state.Players[0].Creature);
        var playerVisuals = state.Players[0].Character.CreateVisuals();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(playerNode, playerVisuals);
        playerNode.Position = new Vector2(470f, 785f);

        var harmony = new Harmony("ThingsImaginationBeast.AeroShowcase");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ImaginationBeastCreatureNode)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        PatchScribbledCardHooks(harmony);

        try
        {
            ActionRoom = null;
            nodes.Add(playerNode);
            nodes.Add(node);
            room.AddChild(playerNode);
            room.AddChild(node);
            for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ActionRoom = room;

            bg.RefreshBindingsAndApply();
            var sprite = visuals.GetNode<Node2D>("Visuals");
            sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            ActionSprites = [sprite];

            var stateDisplay = (NCreatureStateDisplay?)typeof(NCreature)
                .GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(node);
            var refreshValues = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            NImaginationNameplateController? nameplateCtrl = stateDisplay != null
                ? NImaginationNameplateController.EnsureAttached(stateDisplay, beast.Creature)
                : null;
            nameplateCtrl?.SetDeterministicMorphProgress(
                StarryNightImaginationForm.StarryNightFormId,
                "想象之兽",
                "星夜之兽",
                NImaginationNameplateController.TotalMorphDuration + 0.5f,
                targetIsStyleName: true);

            await beast.BeforeCombatStart();
            if (stateDisplay != null)
            {
                stateDisplay.Modulate = Colors.White;
                refreshValues?.Invoke(stateDisplay, null);
            }
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
            var skeleton = sprite.Call("get_skeleton").AsGodotObject()!;
            var animState = sprite.Call("get_animation_state").AsGodotObject()!;
            var whaleMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;

            scribbles.SetOpeningFormStyle(StarryNightImaginationForm.StarryNightFormId, ImaginationCorridorStyleSpec.StarryNight);
            scribbles.SetPaintStage(3, surge: 0.2f, instant: true, fadeSeconds: 0f);
            refreshValues?.Invoke(stateDisplay, null);
            bg.SetProcess(false);

            const float fps = 20f;
            const float dt = 1f / fps;
            float simTime = 0f;
            int globalFrame = 0;
            bool firstSeg = true;
            var manifest = new List<object>();

            NAeroAquaSlashVfx? activeSlash0 = null;
            float slash0Start = 0f;
            NAeroAquaSlashVfx? activeSlash1 = null;
            float slash1Start = 0f;
            NAeroAquaSlashVfx? activeSlash2 = null;
            float slash2Start = 0f;
            NAeroAuroraBloomVfx? activeBloom = null;
            float bloomStart = 0f;
            NAeroTidalPrismVfx? activePrism = null;
            float prismStart = 0f;
            NImaginationMorphBurstVfx? activeMorphBurst = null;
            float morphBurstStart = 0f;
            NAeroHurtBubbleSplashVfx? activeHurtSplash = null;
            float hurtSplashStart = 0f;

            Vector2 beastOrigin = bg.ResolveCreatureCorridorUv(node);
            Rect2I closeupRect = new(740, 210, 1080, 608);

            void UpdateActiveVfx()
            {
                if (activeSlash0 != null && GodotObject.IsInstanceValid(activeSlash0))
                {
                    float p = (simTime - slash0Start) / 0.68f;
                    if (p >= 1.0f) { activeSlash0.QueueFree(); activeSlash0 = null; }
                    else activeSlash0.SetDeterministicProgress(p);
                }
                if (activeSlash1 != null && GodotObject.IsInstanceValid(activeSlash1))
                {
                    float p = (simTime - slash1Start) / 0.68f;
                    if (p >= 1.0f) { activeSlash1.QueueFree(); activeSlash1 = null; }
                    else activeSlash1.SetDeterministicProgress(p);
                }
                if (activeSlash2 != null && GodotObject.IsInstanceValid(activeSlash2))
                {
                    float p = (simTime - slash2Start) / 0.68f;
                    if (p >= 1.0f) { activeSlash2.QueueFree(); activeSlash2 = null; }
                    else activeSlash2.SetDeterministicProgress(p);
                }
                if (activeBloom != null && GodotObject.IsInstanceValid(activeBloom))
                {
                    float p = (simTime - bloomStart) / 0.94f;
                    if (p >= 1.0f) { activeBloom.QueueFree(); activeBloom = null; }
                    else activeBloom.SetDeterministicProgress(p);
                }
                if (activePrism != null && GodotObject.IsInstanceValid(activePrism))
                {
                    float p = (simTime - prismStart) / 0.96f;
                    if (p >= 1.0f) { activePrism.QueueFree(); activePrism = null; }
                    else activePrism.SetDeterministicProgress(p);
                }
                if (activeMorphBurst != null && GodotObject.IsInstanceValid(activeMorphBurst))
                {
                    float p = (simTime - morphBurstStart) / 0.74f;
                    if (p >= 1.0f) { activeMorphBurst.QueueFree(); activeMorphBurst = null; }
                    else activeMorphBurst.SetDeterministicProgress(p);
                }
                if (activeHurtSplash != null && GodotObject.IsInstanceValid(activeHurtSplash))
                {
                    float p = (simTime - hurtSplashStart) / 0.42f;
                    if (p >= 1.0f) { activeHurtSplash.QueueFree(); activeHurtSplash = null; }
                    else activeHurtSplash.SetDeterministicProgress(p);
                }
            }

            async Task CaptureSegment(
                string segId,
                string label,
                string animName,
                float playDuration,
                bool loop,
                bool saveCloseup,
                Func<float, Task>? onTime = null,
                (float atT, string fullName)? saveFullStill = null)
            {
                if (firstSeg)
                {
                    animState.Call("clear_tracks");
                    skeleton.Call("set_to_setup_pose");
                    using Variant ev = animState.Call("set_animation", animName, loop, 0);
                    ev.AsGodotObject()!.Call("set_mix_duration", 0f);
                    firstSeg = false;
                }
                else
                {
                    using Variant ev = animState.Call("set_animation", animName, loop, 0);
                    ev.AsGodotObject()!.Call("set_mix_duration", 0.15f);
                }

                int steps = Math.Max(1, (int)Math.Ceiling(playDuration * fps));
                bool savedStill = false;
                for (int s = 0; s < steps; s++)
                {
                    float t = Math.Min(s * dt, playDuration);
                    if (onTime != null)
                        await onTime(t);
                    simTime += dt;
                    sprite.Call("update_skeleton", dt);
                    bg.SetDeterministicTime(simTime);
                    bg._Process(dt);
                    if (node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName) is { } bm)
                        bm.StepDeterministic(dt);
                    if (node.GetNodeOrNull<NAeroBeastTheatreProps>(NAeroBeastTheatreProps.NodeName) is { } ap)
                        ap.SetDeterministicTime(simTime);
                    if (node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName) is { } spAura)
                        spAura.SetDeterministicTime(simTime);
                    whaleMat?.SetShaderParameter("time_sec", simTime);
                    whaleMat?.SetShaderParameter("starry_intensity", bg.VanGoghSkyCurrentProgress);
                    whaleMat?.SetShaderParameter("paint_surge", bg.VanGoghSkySurge);
                    UpdateActiveVfx();

                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using var fullImg = viewport.GetTexture().GetImage();
                    if (saveFullStill.HasValue && !savedStill && t >= saveFullStill.Value.atT)
                    {
                        savedStill = true;
                        fullImg.SavePng(Path.Combine(output, saveFullStill.Value.fullName));
                    }

                    using var wideImg = (Image)fullImg.Duplicate();
                    wideImg.Resize(960, 540, Image.Interpolation.Lanczos);
                    string wideName = $"wide_{globalFrame:D4}.png";
                    wideImg.SavePng(Path.Combine(output, wideName));

                    string? closeName = null;
                    if (saveCloseup)
                    {
                        using var cropped = fullImg.GetRegion(closeupRect);
                        cropped.Resize(768, 432, Image.Interpolation.Lanczos);
                        closeName = $"close_{globalFrame:D4}.png";
                        cropped.SavePng(Path.Combine(output, closeName));
                    }

                    var morphNode = node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName);
                    manifest.Add(new
                    {
                        frame = globalFrame,
                        wide = wideName,
                        closeup = closeName,
                        segment = segId,
                        label,
                        anim = animName,
                        t = Math.Round(t, 3),
                        form = bg.ActiveImaginationStyleId,
                        waveProgress = Math.Round(bg.StyleWaveProgress, 3),
                        morphProgress = Math.Round(morphNode?.MorphProgress ?? 1.0, 3),
                        morphActive = morphNode?.IsMorphActive ?? false,
                    });
                    globalFrame++;
                }
            }

            // 1. Pre-switch 100% Starry Night beat (0.55s)
            await CaptureSegment("starry_pre", "星夜形态 · 形态切换前夕", "idle_loop", 0.55f, loop: true, saveCloseup: false);

            // 2. Inside-Out Iridescent Soap-Bubble & Frosted-Glass Refraction Morph -> Frutiger Aero Form! (1.35s)
            bool didWaveToAero = false;
            await CaptureSegment("radial_to_aero", "由内而外变身 · 虹彩肥皂泡折射波从晶水巨鲸胸核席卷生态温室", "rewrite_surge", 1.35f, loop: false, saveCloseup: true, t =>
            {
                if (!didWaveToAero && t >= 0.05f)
                {
                    didWaveToAero = true;
                    scribbles.TransitionToFormStyle(
                        AeroImaginationForm.AeroFormId,
                        ImaginationCorridorStyleSpec.Aero,
                        triggerRadialWave: true,
                        originCorridorUv: beastOrigin,
                        waveDurationSeconds: 1.05f,
                        surge: 0.92f,
                        instant: false);
                    node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName)?.SetProcess(false);
                    activeMorphBurst?.QueueFree();
                    activeMorphBurst = NImaginationMorphBurstVfx.Create(node.Position + new Vector2(0f, -310f), styleMode: 4);
                    activeMorphBurst.SetDeterministicProgress(0f);
                    morphBurstStart = simTime;
                    room.AddChild(activeMorphBurst);
                    activeBloom = NAeroAuroraBloomVfx.Create(node.Position + new Vector2(-10f, -260f));
                    activeBloom.SetDeterministicProgress(0f);
                    bloomStart = simTime;
                    room.AddChild(activeBloom);
                }
                return Task.CompletedTask;
            }, saveFullStill: (0.34f, "aero_full_wave.png"));

            // 3. Living 60 FPS Frutiger Aero Eco-Glass Conservatory + Gliding Tropical Fish + Sunlit Water Caustics (2.20s)
            await CaptureSegment("aero_idle", "Frutiger Aero 生态水光形态 · 透明玻璃温室/热带鱼/极光飘带与晶水巨鲸待机", "idle_loop", 2.20f, loop: true, saveCloseup: true,
                saveFullStill: (1.05f, "aero_full_hero.png"));

            // 4. AQUA_RIPPLE_MOVE (M1, impasto_tide!): 3-beat crystal-water crescent barrage + bestows 【纯净】! (1.65s)
            bool didSlash0 = false;
            bool didSlash1 = false;
            bool didSlash2 = false;
            await CaptureSegment("aqua_ripple", "水光三漪 · impasto_tide 三段晶水月牙连斩 + 获得【纯净】", "impasto_tide", 1.65f, loop: false, saveCloseup: true, async t =>
            {
                if (!didSlash0 && t >= ThingsImaginationBeast.ImpastoTideContacts[0])
                {
                    didSlash0 = true;
                    activeSlash0 = NAeroAquaSlashVfx.Create(playerNode.Position + new Vector2(36f, -145f), beat: 0);
                    activeSlash0.SetDeterministicProgress(0f);
                    slash0Start = simTime;
                    room.AddChild(activeSlash0);
                    node.GetNodeOrNull<NAeroBeastTheatreProps>(NAeroBeastTheatreProps.NodeName)?.TriggerPulse(0.95f);
                }
                if (!didSlash1 && t >= ThingsImaginationBeast.ImpastoTideContacts[1])
                {
                    didSlash1 = true;
                    activeSlash1 = NAeroAquaSlashVfx.Create(playerNode.Position + new Vector2(28f, -152f), beat: 1);
                    activeSlash1.SetDeterministicProgress(0f);
                    slash1Start = simTime;
                    room.AddChild(activeSlash1);
                    node.GetNodeOrNull<NAeroBeastTheatreProps>(NAeroBeastTheatreProps.NodeName)?.TriggerPulse(1.12f);
                }
                if (!didSlash2 && t >= ThingsImaginationBeast.ImpastoTideContacts[2])
                {
                    didSlash2 = true;
                    activeSlash2 = NAeroAquaSlashVfx.Create(playerNode.Position + new Vector2(20f, -146f), beat: 1);
                    activeSlash2.SetDeterministicProgress(0f);
                    slash2Start = simTime;
                    room.AddChild(activeSlash2);
                    node.GetNodeOrNull<NAeroBeastTheatreProps>(NAeroBeastTheatreProps.NodeName)?.TriggerPulse(1.35f);
                    if (!beast.Creature.HasPower<ThingsPurityPower>())
                    {
                        await PowerCmd.Apply<ThingsPurityPower>(Choice, beast.Creature, 1m, beast.Creature, null, silent: true);
                        refreshValues?.Invoke(stateDisplay, null);
                    }
                }
            }, saveFullStill: (1.10f, "aero_full_slash.png"));

            // 5. GLASS_AURORA_MOVE (M2): Vista Aurora Bloom + 28 Block + 2 Strength! (1.50s)
            bool didAurora = false;
            await CaptureSegment("glass_aurora", "极光折影 · 28 格挡 + 2 力量 + Vista 极光彩泡绽放", "rewrite_surge", 1.50f, loop: false, saveCloseup: true, async t =>
            {
                if (!didAurora && t >= 0.56f)
                {
                    didAurora = true;
                    await CreatureCmd.GainBlock(beast.Creature, AeroImaginationForm.GlassAuroraBlock, ValueProp.Move, null);
                    await PowerCmd.Apply<StrengthPower>(Choice, beast.Creature, AeroImaginationForm.GlassAuroraStrength, beast.Creature, null, silent: true);
                    refreshValues?.Invoke(stateDisplay, null);
                    node.GetNodeOrNull<NAeroBeastTheatreProps>(NAeroBeastTheatreProps.NodeName)?.TriggerPulse(1.35f);
                    activeBloom?.QueueFree();
                    activeBloom = NAeroAuroraBloomVfx.Create(node.Position + new Vector2(-10f, -260f));
                    activeBloom.SetDeterministicProgress(0f);
                    bloomStart = simTime;
                    room.AddChild(activeBloom);
                    scribbles.TriggerPaintSurgePulse(surge: 0.80f, decaySeconds: 1.4f);
                }
            });

            // 5b. Crystal-Water Hurt Bubble Splash! (0.55s)
            bool didAeroHurt = false;
            await CaptureSegment("aero_hurt", "水光受击 · 晶水飞沫与虹彩肥皂泡炸裂", "hurt", 0.55f, loop: false, saveCloseup: true, t =>
            {
                if (!didAeroHurt && t >= 0.04f)
                {
                    didAeroHurt = true;
                    activeHurtSplash = NAeroHurtBubbleSplashVfx.Create(node.Position + new Vector2(0f, -310f));
                    activeHurtSplash.SetDeterministicProgress(0f);
                    hurtSplashStart = simTime;
                    room.AddChild(activeHurtSplash);
                    node.GetNodeOrNull<NAeroBeastTheatreProps>(NAeroBeastTheatreProps.NodeName)?.TriggerPulse(0.95f, isHurt: true);
                }
                return Task.CompletedTask;
            });

            // 6. BUBBLE_CASCADE_MOVE (M3): Tidal Prism Tropical-Fish & Aurora Torrent BEFORE Reverse morph! (1.95s)
            bool didCascade = false;
            bool didPrism = false;
            bool didAeroReverseMorph = false;
            await CaptureSegment("bubble_cascade", "虹泡涌潮 · 热带鱼群极光水瀑贯穿 → 后手水泡波切出", "starry_deluge", 1.95f, loop: false, saveCloseup: true, t =>
            {
                if (!didCascade && t >= 0.40f)
                {
                    didCascade = true;
                    activeBloom?.QueueFree();
                    activeBloom = NAeroAuroraBloomVfx.Create(node.Position + new Vector2(-10f, -260f));
                    activeBloom.SetDeterministicProgress(0f);
                    bloomStart = simTime;
                    room.AddChild(activeBloom);
                }
                if (!didPrism && t >= 0.78f)
                {
                    didPrism = true;
                    activePrism?.QueueFree();
                    activePrism = NAeroTidalPrismVfx.Create(
                        node.Position + new Vector2(-195f, -305f),
                        playerNode.Position + new Vector2(20f, -135f));
                    activePrism.SetDeterministicProgress(0f);
                    prismStart = simTime;
                    room.AddChild(activePrism);
                }
                if (!didAeroReverseMorph && t >= 1.12f)
                {
                    didAeroReverseMorph = true;
                    activeMorphBurst?.QueueFree();
                    activeMorphBurst = NImaginationMorphBurstVfx.Create(node.Position + new Vector2(0f, -310f), styleMode: 0);
                    activeMorphBurst.SetDeterministicProgress(0f);
                    morphBurstStart = simTime;
                    room.AddChild(activeMorphBurst);
                    scribbles.TransitionToFormStyle(
                        StarryNightImaginationForm.StarryNightFormId,
                        ImaginationCorridorStyleSpec.StarryNight,
                        triggerRadialWave: true,
                        originCorridorUv: beastOrigin,
                        waveDurationSeconds: 0.90f,
                        surge: 0.90f,
                        instant: false);
                    node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName)?.SetProcess(false);
                }
                return Task.CompletedTask;
            }, saveFullStill: (1.02f, "aero_full_torrent.png"));

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"AeroForm showcase render: PASS ({globalFrame} frames -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            nodes.Clear();
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task RenderMaximalistShowcasePreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "maximalist-preview");
        Directory.CreateDirectory(output);
        foreach (string old in Directory.GetFiles(output, "*.png"))
            File.Delete(old);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var (state, beast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-maximalist-showcase");
        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        const string bgPath = "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;

        var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, beast.Creature);
        var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
        node.Position = new Vector2(1290f, 770f);

        var playerNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(playerNode, state.Players[0].Creature);
        var playerVisuals = state.Players[0].Character.CreateVisuals();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(playerNode, playerVisuals);
        playerNode.Position = new Vector2(470f, 785f);

        var harmony = new Harmony("ThingsImaginationBeast.MaximalistShowcase");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ImaginationBeastCreatureNode)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        PatchScribbledCardHooks(harmony);

        try
        {
            ActionRoom = null;
            nodes.Add(playerNode);
            nodes.Add(node);
            room.AddChild(playerNode);
            room.AddChild(node);
            for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ActionRoom = room;

            bg.RefreshBindingsAndApply();
            var sprite = visuals.GetNode<Node2D>("Visuals");
            sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            ActionSprites = [sprite];

            var stateDisplay = (NCreatureStateDisplay?)typeof(NCreature)
                .GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(node);
            var refreshValues = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            NImaginationNameplateController? nameplateCtrl = stateDisplay != null
                ? NImaginationNameplateController.EnsureAttached(stateDisplay, beast.Creature)
                : null;
            nameplateCtrl?.SetDeterministicMorphProgress(
                StarryNightImaginationForm.StarryNightFormId,
                "想象之兽",
                "星夜之兽",
                NImaginationNameplateController.TotalMorphDuration + 0.5f,
                targetIsStyleName: true);

            await beast.BeforeCombatStart();
            if (stateDisplay != null)
            {
                stateDisplay.Modulate = Colors.White;
                refreshValues?.Invoke(stateDisplay, null);
            }
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
            var skeleton = sprite.Call("get_skeleton").AsGodotObject()!;
            var animState = sprite.Call("get_animation_state").AsGodotObject()!;
            var whaleMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;

            scribbles.SetOpeningFormStyle(StarryNightImaginationForm.StarryNightFormId, ImaginationCorridorStyleSpec.StarryNight);
            scribbles.SetPaintStage(3, surge: 0.2f, instant: true, fadeSeconds: 0f);
            refreshValues?.Invoke(stateDisplay, null);
            bg.SetProcess(false);

            const float fps = 20f;
            const float dt = 1f / fps;
            float simTime = 0f;
            int globalFrame = 0;
            bool firstSeg = true;
            var manifest = new List<object>();

            NMaximalistGildedSlashVfx? activeSlash0 = null;
            float slash0Start = 0f;
            NMaximalistGildedSlashVfx? activeSlash1 = null;
            float slash1Start = 0f;
            NMaximalistHoardBloomVfx? activeBloom = null;
            float bloomStart = 0f;
            NMaximalistKaleidoscopeFinaleVfx? activeFinale = null;
            float finaleStart = 0f;
            NImaginationMorphBurstVfx? activeMorphBurst = null;
            float morphBurstStart = 0f;
            NMaximalistHurtJewelShatterVfx? activeHurtShatter = null;
            float hurtShatterStart = 0f;

            Vector2 beastOrigin = bg.ResolveCreatureCorridorUv(node);
            Rect2I closeupRect = new(740, 210, 1080, 608);

            void UpdateActiveVfx()
            {
                if (activeSlash0 != null && GodotObject.IsInstanceValid(activeSlash0))
                {
                    float p = (simTime - slash0Start) / 0.72f;
                    if (p >= 1.0f) { activeSlash0.QueueFree(); activeSlash0 = null; }
                    else activeSlash0.SetDeterministicProgress(p);
                }
                if (activeSlash1 != null && GodotObject.IsInstanceValid(activeSlash1))
                {
                    float p = (simTime - slash1Start) / 0.72f;
                    if (p >= 1.0f) { activeSlash1.QueueFree(); activeSlash1 = null; }
                    else activeSlash1.SetDeterministicProgress(p);
                }
                if (activeBloom != null && GodotObject.IsInstanceValid(activeBloom))
                {
                    float p = (simTime - bloomStart) / 0.96f;
                    if (p >= 1.0f) { activeBloom.QueueFree(); activeBloom = null; }
                    else activeBloom.SetDeterministicProgress(p);
                }
                if (activeFinale != null && GodotObject.IsInstanceValid(activeFinale))
                {
                    float p = (simTime - finaleStart) / 1.24f;
                    if (p >= 1.0f) { activeFinale.QueueFree(); activeFinale = null; }
                    else activeFinale.SetDeterministicProgress(p);
                }
                if (activeMorphBurst != null && GodotObject.IsInstanceValid(activeMorphBurst))
                {
                    float p = (simTime - morphBurstStart) / 0.74f;
                    if (p >= 1.0f) { activeMorphBurst.QueueFree(); activeMorphBurst = null; }
                    else activeMorphBurst.SetDeterministicProgress(p);
                }
                if (activeHurtShatter != null && GodotObject.IsInstanceValid(activeHurtShatter))
                {
                    float p = (simTime - hurtShatterStart) / 0.42f;
                    if (p >= 1.0f) { activeHurtShatter.QueueFree(); activeHurtShatter = null; }
                    else activeHurtShatter.SetDeterministicProgress(p);
                }
            }

            async Task CaptureSegment(
                string segId,
                string label,
                string animName,
                float playDuration,
                bool loop,
                bool saveCloseup,
                Func<float, Task>? onTime = null,
                (float atT, string fullName)? saveFullStill = null)
            {
                if (firstSeg)
                {
                    animState.Call("clear_tracks");
                    skeleton.Call("set_to_setup_pose");
                    using Variant ev = animState.Call("set_animation", animName, loop, 0);
                    ev.AsGodotObject()!.Call("set_mix_duration", 0f);
                    firstSeg = false;
                }
                else
                {
                    using Variant ev = animState.Call("set_animation", animName, loop, 0);
                    ev.AsGodotObject()!.Call("set_mix_duration", 0.15f);
                }

                int steps = Math.Max(1, (int)Math.Ceiling(playDuration * fps));
                bool savedStill = false;
                for (int s = 0; s < steps; s++)
                {
                    float t = Math.Min(s * dt, playDuration);
                    if (onTime != null)
                        await onTime(t);
                    simTime += dt;
                    sprite.Call("update_skeleton", dt);
                    bg.SetDeterministicTime(simTime);
                    bg._Process(dt);
                    if (node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName) is { } bm)
                        bm.StepDeterministic(dt);
                    if (node.GetNodeOrNull<NMaximalistBeastTheatreProps>(NMaximalistBeastTheatreProps.NodeName) is { } mp)
                        mp.SetDeterministicTime(simTime);
                    if (node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName) is { } spAura)
                        spAura.SetDeterministicTime(simTime);
                    whaleMat?.SetShaderParameter("time_sec", simTime);
                    whaleMat?.SetShaderParameter("starry_intensity", bg.VanGoghSkyCurrentProgress);
                    whaleMat?.SetShaderParameter("paint_surge", bg.VanGoghSkySurge);
                    UpdateActiveVfx();

                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using var fullImg = viewport.GetTexture().GetImage();
                    if (saveFullStill.HasValue && !savedStill && t >= saveFullStill.Value.atT)
                    {
                        savedStill = true;
                        fullImg.SavePng(Path.Combine(output, saveFullStill.Value.fullName));
                    }

                    using var wideImg = (Image)fullImg.Duplicate();
                    wideImg.Resize(960, 540, Image.Interpolation.Lanczos);
                    string wideName = $"wide_{globalFrame:D4}.png";
                    wideImg.SavePng(Path.Combine(output, wideName));

                    string? closeName = null;
                    if (saveCloseup)
                    {
                        using var cropped = fullImg.GetRegion(closeupRect);
                        cropped.Resize(768, 432, Image.Interpolation.Lanczos);
                        closeName = $"close_{globalFrame:D4}.png";
                        cropped.SavePng(Path.Combine(output, closeName));
                    }

                    var morphNode = node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName);
                    manifest.Add(new
                    {
                        frame = globalFrame,
                        wide = wideName,
                        closeup = closeName,
                        segment = segId,
                        label,
                        anim = animName,
                        t = Math.Round(t, 3),
                        form = bg.ActiveImaginationStyleId,
                        waveProgress = Math.Round(bg.StyleWaveProgress, 3),
                        morphProgress = Math.Round(morphNode?.MorphProgress ?? 1.0, 3),
                        morphActive = morphNode?.IsMorphActive ?? false,
                    });
                    globalFrame++;
                }
            }

            // 1. Pre-switch 100% Starry Night beat (0.55s)
            await CaptureSegment("starry_pre", "星夜形态 · 形态切换前夕", "idle_loop", 0.55f, loop: true, saveCloseup: false);

            // 2. Inside-Out 8-Fold Gothic Rose-Window Kaleidoscope & Gold-Leaf Morph -> Maximalist Form! (1.35s)
            bool didWaveToMax = false;
            await CaptureSegment("radial_to_maximalist", "由内而外变身 · 八瓣哥特彩窗万花筒泥金波从鎏金巨鲸胸核席卷奇珍教堂", "rewrite_surge", 1.35f, loop: false, saveCloseup: true, t =>
            {
                if (!didWaveToMax && t >= 0.05f)
                {
                    didWaveToMax = true;
                    scribbles.TransitionToFormStyle(
                        MaximalistImaginationForm.MaximalistFormId,
                        ImaginationCorridorStyleSpec.Maximalist,
                        triggerRadialWave: true,
                        originCorridorUv: beastOrigin,
                        waveDurationSeconds: 1.05f,
                        surge: 0.94f,
                        instant: false);
                    node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName)?.SetProcess(false);
                    activeMorphBurst?.QueueFree();
                    activeMorphBurst = NImaginationMorphBurstVfx.Create(node.Position + new Vector2(0f, -310f), styleMode: 5);
                    activeMorphBurst.SetDeterministicProgress(0f);
                    morphBurstStart = simTime;
                    room.AddChild(activeMorphBurst);
                    activeBloom = NMaximalistHoardBloomVfx.Create(node.Position + new Vector2(14f, -332f));
                    activeBloom.SetDeterministicProgress(0f);
                    bloomStart = simTime;
                    room.AddChild(activeBloom);
                }
                return Task.CompletedTask;
            }, saveFullStill: (0.34f, "maximalist_full_wave.png"));

            // 3. Living 60 FPS Luxury Wunderkammer Cathedral + Sainte-Chapelle Rose Window + Floor Caustics + Gilded Whale (2.20s)
            await CaptureSegment("maximalist_idle", "极繁主义形态 · 精修哥特彩窗大教堂/地面玫瑰窗焦散/烛火暖晕与鎏金奇珍巨鲸待机", "idle_loop", 2.20f, loop: true, saveCloseup: true,
                saveFullStill: (1.05f, "maximalist_full_hero.png"));

            // 4. GILDED_MENAGERIE_MOVE: tail_slam Twin Whale-Song Low-Frequency Sonic Pulses + 【极繁主义】 + 4 colorful vanilla buffs! (1.60s)
            bool didSlash0 = false;
            bool didSlash1 = false;
            await CaptureSegment("gilded_menagerie", "百宝鎏斩 · tail_slam 双拍鲸鸣低频脉冲声波 + 施加【极繁主义】与 4 种原版增益", "tail_slam", 1.60f, loop: false, saveCloseup: true, async t =>
            {
                if (!didSlash0 && t >= ThingsImaginationBeast.TailSlamContacts[0])
                {
                    didSlash0 = true;
                    Vector2 mouthPos = NStarryBeastVfx.ResolveMouthOriginGlobal(node);
                    activeSlash0 = NMaximalistGildedSlashVfx.Create(mouthPos, playerNode.Position + new Vector2(20f, -145f), beat: 0);
                    activeSlash0.SetDeterministicProgress(0f);
                    slash0Start = simTime;
                    room.AddChild(activeSlash0);
                    node.GetNodeOrNull<NMaximalistBeastTheatreProps>(NMaximalistBeastTheatreProps.NodeName)?.TriggerPulse(0.95f);
                }
                if (!didSlash1 && t >= ThingsImaginationBeast.TailSlamContacts[1])
                {
                    didSlash1 = true;
                    Vector2 mouthPos = NStarryBeastVfx.ResolveMouthOriginGlobal(node);
                    activeSlash1 = NMaximalistGildedSlashVfx.Create(mouthPos, playerNode.Position + new Vector2(18f, -148f), beat: 1);
                    activeSlash1.SetDeterministicProgress(0f);
                    slash1Start = simTime;
                    room.AddChild(activeSlash1);
                    node.GetNodeOrNull<NMaximalistBeastTheatreProps>(NMaximalistBeastTheatreProps.NodeName)?.TriggerPulse(1.30f);
                    await PowerCmd.Apply<ThingsMaximalismPower>(Choice, beast.Creature, 1m, beast.Creature, null, silent: true);
                    await PowerCmd.Apply<PlatingPower>(Choice, beast.Creature, MaximalistImaginationForm.MenageriePlating, beast.Creature, null, silent: true);
                    await PowerCmd.Apply<ThornsPower>(Choice, beast.Creature, MaximalistImaginationForm.MenagerieThorns, beast.Creature, null, silent: true);
                    await PowerCmd.Apply<RegenPower>(Choice, beast.Creature, MaximalistImaginationForm.MenagerieRegen, beast.Creature, null, silent: true);
                    await PowerCmd.Apply<ArtifactPower>(Choice, beast.Creature, MaximalistImaginationForm.MenagerieArtifact, beast.Creature, null, silent: true);
                    refreshValues?.Invoke(stateDisplay, null);
                }
            }, saveFullStill: (1.06f, "maximalist_full_slash.png"));

            // 5. WUNDERKAMMER_HOARD_MOVE: manic_draft Behind-Body Precision Astrolabe Harmonic Chord Mandala + 9 Rainbow Buffs! (1.50s)
            bool didHoard = false;
            await CaptureSegment("wunderkammer_hoard", "奇珍叠藏 · manic_draft 鲸后星盘共鸣光轮 + 叠满 9 种彩虹增益（零遮挡本体）", "manic_draft", 1.50f, loop: false, saveCloseup: true, async t =>
            {
                if (!didHoard && t >= ThingsImaginationBeast.ManicDraftRelease)
                {
                    didHoard = true;
                    await CreatureCmd.GainBlock(beast.Creature, MaximalistImaginationForm.WunderkammerHoardBlock, ValueProp.Move, null);
                    await PowerCmd.Apply<StrengthPower>(Choice, beast.Creature, MaximalistImaginationForm.HoardStrength, beast.Creature, null, silent: true);
                    await PowerCmd.Apply<BlurPower>(Choice, beast.Creature, MaximalistImaginationForm.HoardBlur, beast.Creature, null, silent: true);
                    await PowerCmd.Apply<VigorPower>(Choice, beast.Creature, MaximalistImaginationForm.HoardVigor, beast.Creature, null, silent: true);
                    refreshValues?.Invoke(stateDisplay, null);
                    node.GetNodeOrNull<NMaximalistBeastTheatreProps>(NMaximalistBeastTheatreProps.NodeName)?.TriggerPulse(1.38f, dramatic: true);
                    activeBloom?.QueueFree();
                    activeBloom = NMaximalistHoardBloomVfx.Create(node.Position + new Vector2(14f, -332f));
                    activeBloom.SetDeterministicProgress(0f);
                    bloomStart = simTime;
                    room.AddChild(activeBloom);
                    scribbles.TriggerPaintSurgePulse(surge: 0.84f, decaySeconds: 1.4f);
                }
            }, saveFullStill: (0.86f, "maximalist_full_hoard.png"));

            // 5b. Crisp Faceted Stained-Glass Hurt Chime & Shatter! (0.55s)
            bool didMaxHurt = false;
            await CaptureSegment("maximalist_hurt", "彩玻受击 · 精切彩窗棱片飞溅与玻璃清鸣振波", "hurt", 0.55f, loop: false, saveCloseup: true, t =>
            {
                if (!didMaxHurt && t >= 0.04f)
                {
                    didMaxHurt = true;
                    activeHurtShatter = NMaximalistHurtJewelShatterVfx.Create(node.Position + new Vector2(0f, -310f));
                    activeHurtShatter.SetDeterministicProgress(0f);
                    hurtShatterStart = simTime;
                    room.AddChild(activeHurtShatter);
                    node.GetNodeOrNull<NMaximalistBeastTheatreProps>(NMaximalistBeastTheatreProps.NodeName)?.TriggerPulse(0.95f, dramatic: true);
                }
                return Task.CompletedTask;
            });

            // 6. KALEIDOSCOPE_FINALE_MOVE: Throat-Vortex Vacuum Inhale (0.42..0.78s) -> Cathedral Pipe-Organ Sonic Cannon (0.78..1.66s) + Reverse Morph! (2.00s)
            bool didFinaleCast = false;
            bool didVacuumStill = false;
            bool didReverseMorph = false;
            await CaptureSegment("kaleidoscope_finale", "万花彩潮 · 喉腔炼金漩涡真空吸光蓄能 → 贯穿全场的管风琴共鸣声波炮 + 反波切回星夜", "starry_deluge", 2.00f, loop: false, saveCloseup: true, t =>
            {
                if (!didFinaleCast && t >= 0.42f)
                {
                    didFinaleCast = true;
                    activeBloom?.QueueFree();
                    activeBloom = NMaximalistHoardBloomVfx.Create(node.Position + new Vector2(14f, -332f));
                    activeBloom.SetDeterministicProgress(0f);
                    bloomStart = simTime;
                    room.AddChild(activeBloom);
                    Vector2 mouthPos = NStarryBeastVfx.ResolveMouthOriginGlobal(node);
                    activeFinale?.QueueFree();
                    activeFinale = NMaximalistKaleidoscopeFinaleVfx.Create(
                        mouthPos,
                        playerNode.Position + new Vector2(20f, -140f));
                    activeFinale.SetDeterministicProgress(0f);
                    finaleStart = simTime;
                    room.AddChild(activeFinale);
                }
                if (!didVacuumStill && t >= 0.64f)
                {
                    didVacuumStill = true;
                    using var vacImg = viewport.GetTexture().GetImage();
                    vacImg.SavePng(Path.Combine(output, "maximalist_full_vacuum.png"));
                }
                if (!didReverseMorph && t >= 1.12f)
                {
                    didReverseMorph = true;
                    activeMorphBurst?.QueueFree();
                    activeMorphBurst = NImaginationMorphBurstVfx.Create(node.Position + new Vector2(0f, -310f), styleMode: 0);
                    activeMorphBurst.SetDeterministicProgress(0f);
                    morphBurstStart = simTime;
                    room.AddChild(activeMorphBurst);
                    scribbles.TransitionToFormStyle(
                        StarryNightImaginationForm.StarryNightFormId,
                        ImaginationCorridorStyleSpec.StarryNight,
                        triggerRadialWave: true,
                        originCorridorUv: beastOrigin,
                        waveDurationSeconds: 0.90f,
                        surge: 0.90f,
                        instant: false);
                    node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName)?.SetProcess(false);
                }
                return Task.CompletedTask;
            }, saveFullStill: (0.98f, "maximalist_full_finale.png"));

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"MaximalistForm showcase render: PASS ({globalFrame} frames -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            nodes.Clear();
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task RenderAsciiShowcasePreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "ascii-preview");
        Directory.CreateDirectory(output);
        foreach (string old in Directory.GetFiles(output, "*.png"))
            File.Delete(old);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var (state, beast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-ascii-showcase");
        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        const string bgPath = "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;

        var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, beast.Creature);
        var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
        node.Position = new Vector2(1290f, 770f);

        var playerNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(playerNode, state.Players[0].Creature);
        var playerVisuals = state.Players[0].Character.CreateVisuals();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(playerNode, playerVisuals);
        playerNode.Position = new Vector2(470f, 785f);

        var harmony = new Harmony("ThingsImaginationBeast.AsciiShowcase");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ImaginationBeastCreatureNode)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        PatchScribbledCardHooks(harmony);

        try
        {
            ActionRoom = null;
            nodes.Add(playerNode);
            nodes.Add(node);
            room.AddChild(playerNode);
            room.AddChild(node);
            for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ActionRoom = room;

            bg.RefreshBindingsAndApply();
            var sprite = visuals.GetNode<Node2D>("Visuals");
            sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            ActionSprites = [sprite];

            var stateDisplay = (NCreatureStateDisplay?)typeof(NCreature)
                .GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(node);
            var refreshValues = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            NImaginationNameplateController? nameplateCtrl = stateDisplay != null
                ? NImaginationNameplateController.EnsureAttached(stateDisplay, beast.Creature)
                : null;
            nameplateCtrl?.SetDeterministicMorphProgress(
                StarryNightImaginationForm.StarryNightFormId,
                "想象之兽",
                "星夜之兽",
                NImaginationNameplateController.TotalMorphDuration + 0.5f,
                targetIsStyleName: true);

            await beast.BeforeCombatStart();
            if (stateDisplay != null)
            {
                stateDisplay.Modulate = Colors.White;
                refreshValues?.Invoke(stateDisplay, null);
            }
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
            var skeleton = sprite.Call("get_skeleton").AsGodotObject()!;
            var animState = sprite.Call("get_animation_state").AsGodotObject()!;
            var whaleMat = visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;

            scribbles.SetOpeningFormStyle(StarryNightImaginationForm.StarryNightFormId, ImaginationCorridorStyleSpec.StarryNight);
            scribbles.SetPaintStage(3, surge: 0.2f, instant: true, fadeSeconds: 0f);
            refreshValues?.Invoke(stateDisplay, null);
            bg.SetProcess(false);

            const float fps = 20f;
            const float dt = 1f / fps;
            float simTime = 0f;
            int globalFrame = 0;
            bool firstSeg = true;
            var manifest = new List<object>();

            NAsciiSonicPulseVfx? activePulse0 = null;
            float pulse0Start = 0f;
            NAsciiSonicPulseVfx? activePulse1 = null;
            float pulse1Start = 0f;
            NAsciiSyntaxCompileBloomVfx? activeBloom = null;
            float bloomStart = 0f;
            NAsciiTerminalOverflowCannonVfx? activeCannon = null;
            float cannonStart = 0f;
            NImaginationMorphBurstVfx? activeMorphBurst = null;
            float morphBurstStart = 0f;
            NAsciiHurtGlitchShatterVfx? activeHurtGlitch = null;
            float hurtGlitchStart = 0f;

            Vector2 beastOrigin = bg.ResolveCreatureCorridorUv(node);
            Rect2I closeupRect = new(740, 210, 1080, 608);

            void UpdateActiveVfx()
            {
                if (activePulse0 != null && GodotObject.IsInstanceValid(activePulse0))
                {
                    float p = (simTime - pulse0Start) / 0.68f;
                    if (p >= 1.0f) { activePulse0.QueueFree(); activePulse0 = null; }
                    else activePulse0.SetDeterministicProgress(p);
                }
                if (activePulse1 != null && GodotObject.IsInstanceValid(activePulse1))
                {
                    float p = (simTime - pulse1Start) / 0.68f;
                    if (p >= 1.0f) { activePulse1.QueueFree(); activePulse1 = null; }
                    else activePulse1.SetDeterministicProgress(p);
                }
                if (activeBloom != null && GodotObject.IsInstanceValid(activeBloom))
                {
                    float p = (simTime - bloomStart) / 0.94f;
                    if (p >= 1.0f) { activeBloom.QueueFree(); activeBloom = null; }
                    else activeBloom.SetDeterministicProgress(p);
                }
                if (activeCannon != null && GodotObject.IsInstanceValid(activeCannon))
                {
                    float p = (simTime - cannonStart) / 1.24f;
                    if (p >= 1.0f) { activeCannon.QueueFree(); activeCannon = null; }
                    else activeCannon.SetDeterministicProgress(p);
                }
                if (activeMorphBurst != null && GodotObject.IsInstanceValid(activeMorphBurst))
                {
                    float p = (simTime - morphBurstStart) / 0.74f;
                    if (p >= 1.0f) { activeMorphBurst.QueueFree(); activeMorphBurst = null; }
                    else activeMorphBurst.SetDeterministicProgress(p);
                }
                if (activeHurtGlitch != null && GodotObject.IsInstanceValid(activeHurtGlitch))
                {
                    float p = (simTime - hurtGlitchStart) / 0.42f;
                    if (p >= 1.0f) { activeHurtGlitch.QueueFree(); activeHurtGlitch = null; }
                    else activeHurtGlitch.SetDeterministicProgress(p);
                }
            }

            async Task CaptureSegment(
                string segId,
                string label,
                string animName,
                float playDuration,
                bool loop,
                bool saveCloseup,
                Func<float, Task>? onTime = null,
                (float atT, string fullName)? saveFullStill = null)
            {
                if (firstSeg)
                {
                    animState.Call("clear_tracks");
                    skeleton.Call("set_to_setup_pose");
                    using Variant ev = animState.Call("set_animation", animName, loop, 0);
                    ev.AsGodotObject()!.Call("set_mix_duration", 0f);
                    firstSeg = false;
                }
                else
                {
                    using Variant ev = animState.Call("set_animation", animName, loop, 0);
                    ev.AsGodotObject()!.Call("set_mix_duration", 0.15f);
                }

                int steps = Math.Max(1, (int)Math.Ceiling(playDuration * fps));
                bool savedStill = false;
                for (int s = 0; s < steps; s++)
                {
                    float t = Math.Min(s * dt, playDuration);
                    if (onTime != null)
                        await onTime(t);
                    simTime += dt;
                    sprite.Call("update_skeleton", dt);
                    bg.SetDeterministicTime(simTime);
                    bg._Process(dt);
                    if (node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName) is { } bm)
                        bm.StepDeterministic(dt);
                    if (node.GetNodeOrNull<NAsciiBeastTheatreProps>(NAsciiBeastTheatreProps.NodeName) is { } ap)
                        ap.SetDeterministicTime(simTime);
                    if (node.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName) is { } spAura)
                        spAura.SetDeterministicTime(simTime);
                    whaleMat?.SetShaderParameter("time_sec", simTime);
                    whaleMat?.SetShaderParameter("starry_intensity", bg.VanGoghSkyCurrentProgress);
                    whaleMat?.SetShaderParameter("paint_surge", bg.VanGoghSkySurge);
                    UpdateActiveVfx();

                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using var fullImg = viewport.GetTexture().GetImage();
                    if (saveFullStill.HasValue && !savedStill && t >= saveFullStill.Value.atT)
                    {
                        savedStill = true;
                        fullImg.SavePng(Path.Combine(output, saveFullStill.Value.fullName));
                    }

                    using var wideImg = (Image)fullImg.Duplicate();
                    wideImg.Resize(960, 540, Image.Interpolation.Lanczos);
                    string wideName = $"wide_{globalFrame:D4}.png";
                    wideImg.SavePng(Path.Combine(output, wideName));

                    string? closeName = null;
                    if (saveCloseup)
                    {
                        using var cropped = fullImg.GetRegion(closeupRect);
                        cropped.Resize(768, 432, Image.Interpolation.Lanczos);
                        closeName = $"close_{globalFrame:D4}.png";
                        cropped.SavePng(Path.Combine(output, closeName));
                    }

                    var morphNode = node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName);
                    manifest.Add(new
                    {
                        frame = globalFrame,
                        wide = wideName,
                        closeup = closeName,
                        segment = segId,
                        label,
                        t = Math.Round(t, 3),
                        morph = Math.Round(morphNode?.MorphProgress ?? 0f, 3),
                        crt = Math.Round(bg.AsciiCrtIntensity, 3),
                    });
                    globalFrame++;
                }
            }

            // 1. Starry Night opening hold (0.40s, CRT = 0.0 -> crisp clean baseline!)
            await CaptureSegment("starry_hold", "星夜起点 · 切换纯字符画风前（无 CRT 曲面）", "idle_loop", 0.40f, loop: true, saveCloseup: true);

            // 2. Inside-Out Stepped ANSI Compile Morph + Trinitron CRT Glass Power-On + Live Glitch Nameplate Morph! (1.35s)
            bool didMorphToAscii = false;
            await CaptureSegment("morph_to_ascii", "纯字符画风切入 · 字符编译波扩散 + CRT 拉起 + 名牌乱码重打", "rewrite_surge", 1.35f, loop: false, saveCloseup: true, t =>
            {
                if (!didMorphToAscii && t >= 0.14f)
                {
                    didMorphToAscii = true;
                    scribbles.TransitionToFormStyle(
                        AsciiImaginationForm.AsciiFormId,
                        ImaginationCorridorStyleSpec.Ascii,
                        triggerRadialWave: true,
                        originCorridorUv: beastOrigin,
                        waveDurationSeconds: 1.05f,
                        surge: 0.96f,
                        instant: false);
                    node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName)?.SetProcess(false);
                    activeMorphBurst?.QueueFree();
                    activeMorphBurst = NImaginationMorphBurstVfx.Create(node.Position + new Vector2(0f, -310f), styleMode: 6);
                    activeMorphBurst.SetDeterministicProgress(0f);
                    morphBurstStart = simTime;
                    room.AddChild(activeMorphBurst);
                }
                if (t >= 0.10f)
                {
                    // Drive live 4-phase nameplate morph: 星夜之兽 -> 乱码 -> 退格删空 -> 新乱码 -> 字符之兽
                    float morphElapsed = (t - 0.10f) * (NImaginationNameplateController.TotalMorphDuration / 1.20f);
                    nameplateCtrl?.SetDeterministicMorphProgress(
                        AsciiImaginationForm.AsciiFormId,
                        "星夜之兽",
                        "字符之兽",
                        morphElapsed,
                        targetIsStyleName: true);
                }
                return Task.CompletedTask;
            }, saveFullStill: (0.64f, "ascii_full_wave.png"));

            nameplateCtrl?.SetDeterministicMorphProgress(
                AsciiImaginationForm.AsciiFormId,
                "星夜之兽",
                "字符之兽",
                NImaginationNameplateController.TotalMorphDuration + 0.5f,
                targetIsStyleName: true);

            // 3. Full ANSI BBS CRT Hero Idle (0.90s)
            await CaptureSegment("ascii_idle", "纯字符主舞台 · 光雕塑 ANSI BBS 大教堂、字符鲸与星盘光环", "idle_loop", 0.90f, loop: true, saveCloseup: true,
                saveFullStill: (0.45f, "ascii_full_hero.png"));

            // 4. ASCII_PULSE_MOVE: Dual Baritone-to-Soprano ANSI Sonic Pulse (1.50s, synced to TwinCleave live contact timestamps)
            bool didPulse0 = false;
            bool didPulse1 = false;
            await CaptureSegment("ascii_pulse", "字符脉冲 · 双重高密 ANSI 字符月牙声波", "twin_cleave", 1.50f, loop: false, saveCloseup: false, t =>
            {
                if (!didPulse0 && t >= ThingsImaginationBeast.TailSlamContacts[0])
                {
                    didPulse0 = true;
                    Vector2 mouthPos = NStarryBeastVfx.ResolveMouthOriginGlobal(node);
                    activePulse0 = NAsciiSonicPulseVfx.Create(mouthPos, playerNode.Position + new Vector2(20f, -145f), beat: 0);
                    activePulse0.BindSourceBoss(node);
                    activePulse0.SetDeterministicProgress(0f);
                    pulse0Start = simTime;
                    room.AddChild(activePulse0);
                    node.GetNodeOrNull<NAsciiBeastTheatreProps>(NAsciiBeastTheatreProps.NodeName)?.TriggerPulse(0.95f);
                }
                if (!didPulse1 && t >= ThingsImaginationBeast.TailSlamContacts[1])
                {
                    didPulse1 = true;
                    Vector2 mouthPos = NStarryBeastVfx.ResolveMouthOriginGlobal(node);
                    activePulse1 = NAsciiSonicPulseVfx.Create(mouthPos, playerNode.Position + new Vector2(18f, -148f), beat: 1);
                    activePulse1.BindSourceBoss(node);
                    activePulse1.SetDeterministicProgress(0f);
                    pulse1Start = simTime;
                    room.AddChild(activePulse1);
                    node.GetNodeOrNull<NAsciiBeastTheatreProps>(NAsciiBeastTheatreProps.NodeName)?.TriggerPulse(1.25f);
                }
                return Task.CompletedTask;
            }, saveFullStill: (1.06f, "ascii_full_pulse.png"));

            // 5. SYNTAX_COMPILE_MOVE: Strictly Behind-Body Octagonal ANSI Mandala Bloom + Block & Strength (1.25s)
            bool didCompile = false;
            await CaptureSegment("syntax_compile", "语法编译 · 背后八角星盘编译阵 + 护甲/力量增益", "rewrite_surge", 1.25f, loop: false, saveCloseup: false, async t =>
            {
                if (!didCompile && t >= 0.42f)
                {
                    didCompile = true;
                    await CreatureCmd.GainBlock(beast.Creature, AsciiImaginationForm.SyntaxCompileBlock, ValueProp.Move, null);
                    await PowerCmd.Apply<StrengthPower>(Choice, beast.Creature, AsciiImaginationForm.SyntaxCompileStrength, beast.Creature, null, silent: true);
                    refreshValues?.Invoke(stateDisplay, null);
                    node.GetNodeOrNull<NAsciiBeastTheatreProps>(NAsciiBeastTheatreProps.NodeName)?.TriggerPulse(1.30f);
                    activeBloom?.QueueFree();
                    Vector2 chestOffset = new(10f, -315f);
                    activeBloom = NAsciiSyntaxCompileBloomVfx.Create(chestOffset);
                    activeBloom.SetDeterministicProgress(0f);
                    bloomStart = simTime;
                    node.AddChild(activeBloom);
                    node.MoveChild(activeBloom, 0);
                    activeBloom.MountForegroundLayer(room, node.Position + chestOffset);
                }
            }, saveFullStill: (0.76f, "ascii_full_compile.png"));

            // 6. Hurt RGB Scanline Glitch Scatter + CRT Degauss Recoil (0.55s)
            bool didHurt = false;
            await CaptureSegment("ascii_hurt", "受击反馈 · CP437 撕裂闪断 + CRT 径向消磁波 + 字符碎片飞散", "hurt", 0.55f, loop: false, saveCloseup: true, t =>
            {
                if (!didHurt && t >= 0.08f)
                {
                    didHurt = true;
                    activeHurtGlitch?.QueueFree();
                    activeHurtGlitch = NAsciiHurtGlitchShatterVfx.Create(node.Position + new Vector2(0f, -310f));
                    activeHurtGlitch.SetDeterministicProgress(0f);
                    hurtGlitchStart = simTime;
                    room.AddChild(activeHurtGlitch);
                    node.GetNodeOrNull<NAsciiBeastTheatreProps>(NAsciiBeastTheatreProps.NodeName)?.TriggerHurtRecoil(1.08f);
                }
                float deg = t >= 0.08f ? MathF.Max(0f, 0.85f * (1.0f - (t - 0.08f) / 0.36f)) : 0f;
                bg.AsciiCrtOverlay?.SetDeterministicDegauss(deg);
                return Task.CompletedTask;
            }, saveFullStill: (0.22f, "ascii_full_hurt.png"));
            bg.AsciiCrtOverlay?.SetDeterministicDegauss(0f);
            node.GetNodeOrNull<NAsciiBeastTheatreProps>(NAsciiBeastTheatreProps.NodeName)?.SetDeterministicEnergy(0f, 0f);

            // 7. TERMINAL_OVERFLOW_MOVE: 3-Phase Curved-Spiral Inhale (0.42..0.77s) -> ANSI Organ Cannon + Degauss -> Reverse Morph! (2.15s)
            bool didCannon = false;
            bool didVacuumStill = false;
            bool didReverseMorph = false;
            await CaptureSegment("terminal_overflow", "终端溢出 · 咽喉螺旋吸扯 → 同步命中 ANSI 巨型谐振光炮 + 切回星夜平滑关闭 CRT", "starry_deluge", 2.15f, loop: false, saveCloseup: true, t =>
            {
                if (!didCannon && t >= ThingsImaginationBeast.StarryDelugeCast)
                {
                    didCannon = true;
                    Vector2 mouthPos = NStarryBeastVfx.ResolveMouthOriginGlobal(node);
                    activeCannon?.QueueFree();
                    activeCannon = NAsciiTerminalOverflowCannonVfx.Create(
                        mouthPos,
                        playerNode.Position + new Vector2(20f, -135f));
                    activeCannon.BindSourceBoss(node);
                    activeCannon.SetDeterministicProgress(0f);
                    cannonStart = simTime;
                    room.AddChild(activeCannon);
                }
                float cannonDegauss = (t >= 0.77f && t <= 1.15f) ? MathF.Max(0f, 0.92f * (1.0f - (t - 0.77f) / 0.38f)) : 0f;
                bg.AsciiCrtOverlay?.SetDeterministicDegauss(cannonDegauss);
                if (!didVacuumStill && t >= 0.64f)
                {
                    didVacuumStill = true;
                    using var vacImg = viewport.GetTexture().GetImage();
                    vacImg.SavePng(Path.Combine(output, "ascii_full_vacuum.png"));
                }
                if (!didReverseMorph && t >= 1.24f)
                {
                    didReverseMorph = true;
                    activeMorphBurst?.QueueFree();
                    activeMorphBurst = NImaginationMorphBurstVfx.Create(node.Position + new Vector2(0f, -310f), styleMode: 0);
                    activeMorphBurst.SetDeterministicProgress(0f);
                    morphBurstStart = simTime;
                    room.AddChild(activeMorphBurst);
                    scribbles.TransitionToFormStyle(
                        StarryNightImaginationForm.StarryNightFormId,
                        ImaginationCorridorStyleSpec.StarryNight,
                        triggerRadialWave: true,
                        originCorridorUv: beastOrigin,
                        waveDurationSeconds: 0.90f,
                        surge: 0.90f,
                        instant: false);
                    node.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName)?.SetProcess(false);
                }
                if (t >= 1.24f)
                {
                    float revElapsed = (t - 1.24f) * (NImaginationNameplateController.TotalMorphDuration / 0.88f);
                    nameplateCtrl?.SetDeterministicMorphProgress(
                        StarryNightImaginationForm.StarryNightFormId,
                        "字符之兽",
                        "星夜之兽",
                        revElapsed,
                        targetIsStyleName: true);
                }
                return Task.CompletedTask;
            }, saveFullStill: (1.04f, "ascii_full_cannon.png"));
            bg.AsciiCrtOverlay?.SetDeterministicDegauss(null);

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"AsciiForm showcase render: PASS ({globalFrame} frames -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            nodes.Clear();
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task RenderAsciiCardShowcasePreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "ascii-card-preview");
        Directory.CreateDirectory(output);
        foreach (string old in Directory.GetFiles(output, "*.png"))
            File.Delete(old);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var (state, beast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-ascii-card-showcase");
        var player = state.Players[0];

        var harmony = new Harmony("ThingsAsciiEncoded.CardShowcase");
        PatchScribbledCardHooks(harmony);

        var cardBash = state.CreateCard<Bash>(player);
        cardBash.UpgradeInternal();
        var cardPommel = state.CreateCard<PommelStrike>(player);
        var cardStrike = state.CreateCard<StrikeIronclad>(player);
        var cardShrug = state.CreateCard<ShrugItOff>(player);

        await CardPileCmd.Add([cardBash, cardPommel, cardStrike, cardShrug],
            player.PlayerCombatState!.Hand, CardPilePosition.Bottom, null, true, true);
        await CardCmd.AfflictAndPreview<ThingsAsciiEncoded>(
            [cardBash, cardPommel, cardStrike, cardShrug], 1, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle.None);
        ThingsAsciiEncoded.SyncHandScaling(player, refreshVisuals: false);

        var viewport = new SubViewport
        {
            Size = new Vector2I(1520, 660),
            Disable3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var backdrop = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://images/rooms/imagination_beast/ascii_corridor.png"),
            Size = new Vector2(1520, 660),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            Modulate = new Color(0.52f, 0.56f, 0.68f, 1.0f),
        };
        viewport.AddChild(backdrop);

        var cardScene = GD.Load<PackedScene>("res://scenes/cards/card.tscn");
        var nBash = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        var nPommel = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        var nStrike = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        var nShrug = cardScene.Instantiate<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
        nBash.Model = cardBash;
        nPommel.Model = cardPommel;
        nStrike.Model = cardStrike;
        nShrug.Model = cardShrug;

        foreach (var nc in new[] { nBash, nPommel, nStrike, nShrug })
        {
            nc.Scale = new Vector2(1.00f, 1.00f);
            viewport.AddChild(nc);
        }

        nBash.Position = new Vector2(215f, 340f);
        nPommel.Position = new Vector2(575f, 340f);
        nStrike.Position = new Vector2(945f, 340f);
        nShrug.Position = new Vector2(1305f, 340f);

        try
        {
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            void RefreshShowcaseCards()
            {
                ThingsAsciiEncoded.SyncHandScaling(player, refreshVisuals: false);
                cardBash.UpdateDynamicVarPreview(CardPreviewMode.Normal, beast.Creature, cardBash.DynamicVars);
                cardPommel.UpdateDynamicVarPreview(CardPreviewMode.Normal, beast.Creature, cardPommel.DynamicVars);
                cardStrike.UpdateDynamicVarPreview(CardPreviewMode.Normal, beast.Creature, cardStrike.DynamicVars);
                cardShrug.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, cardShrug.DynamicVars);
                foreach (var nc in new[] { nBash, nPommel, nStrike, nShrug })
                {
                    nc.Model?.InvokeEnergyCostChanged();
                    nc.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
                }
            }

            RefreshShowcaseCards();

            NAsciiCardOverlay? FindAsciiOverlay(MegaCrit.Sts2.Core.Nodes.Cards.NCard nc)
            {
                var container = nc.OverlayContainer;
                if (container != null)
                {
                    for (int i = 0; i < container.GetChildCount(); i++)
                    {
                        if (container.GetChild(i) is NAsciiCardOverlay existing)
                            return existing;
                    }
                }
                return null;
            }

            var ovBash = FindAsciiOverlay(nBash) ?? throw new InvalidOperationException("Bash+ missing NAsciiCardOverlay!");
            var ovPommel = FindAsciiOverlay(nPommel) ?? throw new InvalidOperationException("PommelStrike missing NAsciiCardOverlay!");
            var ovStrike = FindAsciiOverlay(nStrike) ?? throw new InvalidOperationException("Strike missing NAsciiCardOverlay!");
            var ovShrug = FindAsciiOverlay(nShrug) ?? throw new InvalidOperationException("ShrugItOff missing NAsciiCardOverlay!");

            Assert(ovBash.LastSyncedOrderIndex == 1 && !ovBash.LastSyncedOutOfOrder && ovBash.LastBadgeText.Contains("×2"),
                $"Expected Bash+ [首位 ×2], got idx={ovBash.LastSyncedOrderIndex}, text={ovBash.LastBadgeText}");
            Assert(ovPommel.LastSyncedOutOfOrder && ovPommel.LastBadgeText.Contains("÷2"),
                $"Expected PommelStrike [其余 ÷2], got text={ovPommel.LastBadgeText}");
            Assert(cardBash.EnergyCost.GetWithModifiers(CostModifiers.All) == 3 && cardBash.DynamicVars.Damage.PreviewValue == 20m,
                $"Bash+ HEAD must show cost=3, dmg=20, got cost={cardBash.EnergyCost.GetWithModifiers(CostModifiers.All)}, dmg={cardBash.DynamicVars.Damage.PreviewValue}");

            // Render a real 48-frame 16 FPS live animated sequence (card_0000..card_0047) PLUS both crisp hero stills!
            const int totalFrames = 48;
            const float cardFps = 16f;
            const float cardDt = 1f / cardFps;
            NAsciiCardFlashVfx? headFlash = null;
            NAsciiCardFlashVfx? shiftFlash = null;

            for (int f = 0; f < totalFrames; f++)
            {
                float ct = f * cardDt;

                // Frame 16: Play leftmost Bash+ (20 dmg / 6 Vuln / 3 cost) -> PommelStrike IMMEDIATELY promotes to [首位 ×2] (cost 1->2, dmg 4->18, Draw 1->2)!
                if (f == 16)
                {
                    await CardPileCmd.Add(cardBash, PileType.Discard, CardPilePosition.Bottom, null, true);
                    CardCmd.ClearAffliction(cardBash);
                    RefreshShowcaseCards();

                    Assert(ovPommel.LastSyncedOrderIndex == 1 && !ovPommel.LastSyncedOutOfOrder &&
                           cardPommel.EnergyCost.GetWithModifiers(CostModifiers.All) == 2 &&
                           cardPommel.DynamicVars.Damage.PreviewValue == 18m &&
                           cardPommel.DynamicVars.Cards.PreviewValue == 2m,
                        $"After Bash+ leaves Hand, PommelStrike must promote live to [首位 ×2] (cost 2, 18 dmg, Draw 2), got cost={cardPommel.EnergyCost.GetWithModifiers(CostModifiers.All)}, dmg={cardPommel.DynamicVars.Damage.PreviewValue}, draw={cardPommel.DynamicVars.Cards.PreviewValue}");

                    headFlash = NAsciiCardFlashVfx.Create(syntaxError: false, "[首位 ×2]", null);
                    headFlash.Position = nBash.Position;
                    headFlash.ZAsRelative = false;
                    headFlash.ZIndex = 12;
                    headFlash.SetDeterministicProgress(0f);
                    viewport.AddChild(headFlash);
                }

                // Frame 32: Play promoted PommelStrike -> Strike IMMEDIATELY promotes to [首位 ×2] (cost 1->2, dmg 3->12)!
                if (f == 32)
                {
                    await CardPileCmd.Add(cardPommel, PileType.Discard, CardPilePosition.Bottom, null, true);
                    CardCmd.ClearAffliction(cardPommel);
                    RefreshShowcaseCards();

                    Assert(ovStrike.LastSyncedOrderIndex == 1 && !ovStrike.LastSyncedOutOfOrder &&
                           cardStrike.EnergyCost.GetWithModifiers(CostModifiers.All) == 2 &&
                           cardStrike.DynamicVars.Damage.PreviewValue == 12m,
                        $"After PommelStrike leaves Hand, Strike must promote live to [首位 ×2] (cost 2, 12 dmg), got cost={cardStrike.EnergyCost.GetWithModifiers(CostModifiers.All)}, dmg={cardStrike.DynamicVars.Damage.PreviewValue}");

                    shiftFlash = NAsciiCardFlashVfx.Create(syntaxError: false, "[首位 ×2]", null);
                    shiftFlash.Position = nPommel.Position;
                    shiftFlash.ZAsRelative = false;
                    shiftFlash.ZIndex = 12;
                    shiftFlash.SetDeterministicProgress(0f);
                    viewport.AddChild(shiftFlash);
                }

                if (headFlash != null && GodotObject.IsInstanceValid(headFlash))
                {
                    float fp = (f - 16) / 10f;
                    if (fp >= 1.0f) { headFlash.QueueFree(); headFlash = null; }
                    else headFlash.SetDeterministicProgress(fp);
                }
                if (shiftFlash != null && GodotObject.IsInstanceValid(shiftFlash))
                {
                    float sp = (f - 32) / 10f;
                    if (sp >= 1.0f) { shiftFlash.QueueFree(); shiftFlash = null; }
                    else shiftFlash.SetDeterministicProgress(sp);
                }

                ovBash.SetDeterministicTime(ct);
                ovPommel.SetDeterministicTime(ct);
                ovStrike.SetDeterministicTime(ct);
                ovShrug.SetDeterministicTime(ct);

                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);
                using var frameImg = viewport.GetTexture().GetImage();
                frameImg.SavePng(Path.Combine(output, $"card_{f:D4}.png"));

                if (f == 6)
                {
                    frameImg.SavePng(Path.Combine(output, "ascii_cards_hero.png"));
                }
                else if (f == 20)
                {
                    frameImg.SavePng(Path.Combine(output, "ascii_cards_shift_and_err.png"));
                }
            }

            GD.Print($"ThingsAsciiEncoded card VFX showcase render: PASS ({totalFrames} animated frames + 2 hero stills -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task RenderNameplateShowcasePreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "nameplate-preview");
        Directory.CreateDirectory(output);
        foreach (string old in Directory.GetFiles(output, "*.png"))
            File.Delete(old);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var (state, beast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-nameplate-showcase");
        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        const string bgPath = "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, beast.Creature);
        var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
        node.Position = new Vector2(1290f, 770f);

        var harmony = new Harmony("ThingsImaginationBeast.NameplateShowcase");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ImaginationBeastCreatureNode)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        PatchScribbledCardHooks(harmony);

        try
        {
            ActionRoom = null;
            nodes.Add(node);
            room.AddChild(node);
            for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ActionRoom = room;

            bg.RefreshBindingsAndApply();
            var sprite = visuals.GetNode<Node2D>("Visuals");
            sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            ActionSprites = [sprite];

            var stateDisplay = (NCreatureStateDisplay?)typeof(NCreature)
                .GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(node);
            await beast.BeforeCombatStart();
            if (stateDisplay != null) stateDisplay.Modulate = Colors.White;

            var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
            var nameplateCtrl = stateDisplay != null
                ? NImaginationNameplateController.EnsureAttached(stateDisplay, beast.Creature)
                : null;
            Assert(nameplateCtrl != null, "NImaginationNameplateController must attach to ImaginationBeast!");

            var animState = sprite.Call("get_animation_state").AsGodotObject()!;
            var skeleton = sprite.Call("get_skeleton").AsGodotObject()!;
            animState.Call("clear_tracks");
            skeleton.Call("set_to_setup_pose");
            animState.Call("set_animation", "idle_loop", true, 0);

            var whaleMat = visuals.GetNode<Node2D>("Visuals").Material as ShaderMaterial;
            var manifest = new List<object>();
            var cropRect = new Rect2I(720, 220, 1120, 740);
            int globalFrame = 0;
            float simTime = 0f;
            const float fps = 16f;
            const float dt = 1f / fps;

            var transitions = new[]
            {
                (FormId: StarryNightImaginationForm.StarryNightFormId, Style: ImaginationCorridorStyleSpec.StarryNight, From: "想象之兽", To: "星夜之兽", TargetIsStyle: true, Label: "想象之兽 → 乱码 → 退格删除 → 新乱码 → 星夜之兽"),
                (FormId: MaximalistImaginationForm.MaximalistFormId, Style: ImaginationCorridorStyleSpec.Maximalist, From: "星夜之兽", To: "极繁之兽", TargetIsStyle: true, Label: "星夜之兽 → 乱码 → 退格删除 → 新乱码 → 极繁之兽"),
                (FormId: AsciiImaginationForm.AsciiFormId, Style: ImaginationCorridorStyleSpec.Ascii, From: "极繁之兽", To: "字符之兽", TargetIsStyle: true, Label: "极繁之兽 → 乱码 → 退格删除 → 新乱码 → 字符之兽"),
                (FormId: AsciiImaginationForm.AsciiFormId, Style: ImaginationCorridorStyleSpec.Ascii, From: "字符之兽", To: "想象之兽", TargetIsStyle: false, Label: "形态内循环：字符之兽 → 乱码 → 退格删除 → 新乱码 → 想象之兽"),
            };

            foreach (var tr in transitions)
            {
                scribbles.TransitionToFormStyle(tr.FormId, tr.Style, triggerRadialWave: false, instant: true);
                bg.SetDeterministicTime(simTime);
                bg._Process(dt);

                // 6 hold-from + 28 morph frames (full 1.72s sequence) + 8 hold-to = 42 frames per leg -> sample 32 crisp frames!
                float totalDur = 0.25f + NImaginationNameplateController.TotalMorphDuration + 0.45f;
                int steps = Math.Max(1, (int)Math.Round(totalDur * fps));
                for (int s = 0; s < steps; s++)
                {
                    float localT = s * dt;
                    simTime += dt;
                    sprite.Call("update_skeleton", dt);
                    bg.SetDeterministicTime(simTime);
                    bg._Process(dt);
                    whaleMat?.SetShaderParameter("time_sec", simTime);

                    if (localT < 0.25f)
                    {
                        nameplateCtrl!.SetDeterministicMorphProgress(tr.FormId, tr.From, tr.From, NImaginationNameplateController.TotalMorphDuration + 0.5f, targetIsStyleName: tr.From != "想象之兽");
                    }
                    else
                    {
                        nameplateCtrl!.SetDeterministicMorphProgress(tr.FormId, tr.From, tr.To, localT - 0.25f, targetIsStyleName: tr.TargetIsStyle);
                    }

                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    using var fullImg = viewport.GetTexture().GetImage();
                    using var crop = fullImg.GetRegion(cropRect);
                    crop.Resize(840, 555, Image.Interpolation.Lanczos);
                    string fname = $"np_{globalFrame:D4}.png";
                    crop.SavePng(Path.Combine(output, fname));

                    manifest.Add(new
                    {
                        frame = globalFrame,
                        file = fname,
                        form = tr.FormId,
                        phase = nameplateCtrl!.CurrentPhase.ToString(),
                        text = nameplateCtrl!.CurrentRenderedText,
                        label = tr.Label,
                    });
                    globalFrame++;
                }
            }

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ImaginationBeast nameplate morph showcase render: PASS ({globalFrame} frames -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            nodes.Clear();
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    /// <summary>
    /// Renders a continuous headless Godot showcase proving BOTH new requirements end-to-end:
    ///   1. Random non-Starry 3-turn progressive opening paint-over (0% stone corridor -&gt; 33% -&gt; 66% -&gt; 100% into InkWash mountain scroll);
    ///   2. Direct world-to-world radial transition chain across ALL 7 art styles WITHOUT using Van Gogh as a transit hub:
    ///      inkwash -&gt; collage -&gt; picasso -&gt; aero -&gt; maximalist -&gt; ascii -&gt; starry_night -&gt; inkwash;
    ///   3. 1P hero stills, mid-wave cross-world transition stills, AND 4-player grounding verification stills
    ///      at canonical vanilla STS2 coordinates (back row Y=620px, front row Y=740px) for all 7 styles.
    /// </summary>
    private async Task RenderSevenWorldsChainShowcasePreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "worlds-preview");
        Directory.CreateDirectory(output);
        foreach (string old in Directory.GetFiles(output, "*.png"))
            File.Delete(old);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var (state, beast) = ImaginationBeastScenario(count: 4, ascension: 0, seed: "imagination-worlds-chain-4p");
        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        const string bgPath = "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;

        // Canonical vanilla STS2 4-player layout: back row Y=620px, front row Y=740px!
        Vector2[] fourPlayerPositions =
        [
            new(490f, 740f), // Front-right (also 1P solo position!)
            new(260f, 740f), // Front-left
            new(580f, 620f), // Back-right
            new(340f, 620f), // Back-left
        ];
        var playerNodes = new List<NCreature>(4);
        for (int i = 0; i < Math.Min(4, state.Players.Count); i++)
        {
            var pNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(pNode, state.Players[i].Creature);
            var pVisuals = state.Players[i].Character.CreateVisuals();
            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(pNode, pVisuals);
            pNode.Position = fourPlayerPositions[i];
            playerNodes.Add(pNode);
        }

        var bossNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(bossNode, beast.Creature);
        var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(bossNode, visuals);
        bossNode.Position = new Vector2(1290f, 770f);

        var harmony = new Harmony("ThingsImaginationBeast.WorldsChainShowcase");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ImaginationBeastCreatureNode)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        PatchScribbledCardHooks(harmony);

        try
        {
            ActionRoom = null;
            // Add back-row before front-row for proper painter order
            for (int i = playerNodes.Count - 1; i >= 0; i--)
            {
                nodes.Add(playerNodes[i]);
                room.AddChild(playerNodes[i]);
            }
            nodes.Add(bossNode);
            room.AddChild(bossNode);
            for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ActionRoom = room;

            bg.RefreshBindingsAndApply();
            var sprite = visuals.GetNode<Node2D>("Visuals");
            sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            ActionSprites = [sprite];

            var stateDisplay = (NCreatureStateDisplay?)typeof(NCreature)
                .GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(bossNode);
            beast.ConfigureFormsForTest(
                ImaginationBeastFormCatalog.CreateDefaultForms(),
                forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
            await beast.BeforeCombatStart();
            if (stateDisplay != null) stateDisplay.Modulate = Colors.White;
            bg.SetProcess(false);

            var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
            var nameplateCtrl = stateDisplay != null
                ? NImaginationNameplateController.EnsureAttached(stateDisplay, beast.Creature)
                : null;
            var animState = sprite.Call("get_animation_state").AsGodotObject()!;
            var skeleton = sprite.Call("get_skeleton").AsGodotObject()!;
            animState.Call("clear_tracks");
            skeleton.Call("set_to_setup_pose");
            animState.Call("set_animation", "idle_loop", true, 0);
            var whaleMat = visuals.GetNode<Node2D>("Visuals").Material as ShaderMaterial;

            // Hide P2-P4 during main 1P cinematic chain; enable them for 4P grounding shots!
            void SetFourPlayerVisible(bool showAll)
            {
                for (int i = 1; i < playerNodes.Count; i++)
                    playerNodes[i].Visible = showAll;
            }

            float simTime = 0f;
            int globalFrame = 0;
            const float dt = 1f / 12f;
            var manifest = new List<object>();

            async Task StepAndCapture(string label, string? fullStillName = null, bool addAnimFrame = true)
            {
                simTime += dt;
                sprite.Call("update_skeleton", dt);
                bg.SetDeterministicTime(simTime);
                bg._Process(dt);
                whaleMat?.SetShaderParameter("time_sec", simTime);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);
                using var fullImg = viewport.GetTexture().GetImage();
                if (!string.IsNullOrEmpty(fullStillName))
                {
                    fullImg.SavePng(Path.Combine(output, fullStillName));
                }
                if (addAnimFrame)
                {
                    using var scaled = (Image)fullImg.Duplicate();
                    scaled.Resize(960, 540, Image.Interpolation.Lanczos);
                    string fname = $"wf_{globalFrame:D4}.png";
                    scaled.SavePng(Path.Combine(output, fname));
                    manifest.Add(new { frame = globalFrame, file = fname, label });
                    globalFrame++;
                }
            }

            // PART 1: 4-Player Grounding verification stills across ALL 8 styles (back row Y=620, front row Y=740)!
            var chain = new[]
            {
                (Id: StarryNightImaginationForm.StarryNightFormId, Spec: ImaginationCorridorStyleSpec.StarryNight, Zh: "星夜之兽", Tag: "STARRY · 梵高星夜走廊（固定3回合开场）"),
                (Id: InkWashImaginationForm.InkWashFormId,         Spec: ImaginationCorridorStyleSpec.InkWash,     Zh: "水墨之兽", Tag: "INKWASH · 宋元山水长卷"),
                (Id: CollageImaginationForm.CollageFormId,         Spec: ImaginationCorridorStyleSpec.Collage,     Zh: "拼贴之兽", Tag: "COLLAGE · 维多利亚剪报戏台"),
                (Id: PicassoImaginationForm.PicassoFormId,         Spec: ImaginationCorridorStyleSpec.Picasso,     Zh: "立体之兽", Tag: "PICASSO · 立体主义地中海画室"),
                (Id: AeroImaginationForm.AeroFormId,               Spec: ImaginationCorridorStyleSpec.Aero,        Zh: "千禧之兽", Tag: "AERO · 手绘 Frutiger 晴空浅海"),
                (Id: MaximalistImaginationForm.MaximalistFormId,   Spec: ImaginationCorridorStyleSpec.Maximalist,  Zh: "极繁之兽", Tag: "MAXIMALIST · 鎏金天球珍奇阁"),
                (Id: AsciiImaginationForm.AsciiFormId,             Spec: ImaginationCorridorStyleSpec.Ascii,       Zh: "字符之兽", Tag: "ASCII · 轨道线框主机深渊"),
                (Id: RealismImaginationForm.RealismFormId,         Spec: ImaginationCorridorStyleSpec.Realism,     Zh: "现实之兽", Tag: "REALISM · 暴风雨大西洋灯塔海岸（压轴）"),
            };

            SetFourPlayerVisible(true);
            foreach (var item in chain)
            {
                scribbles.TransitionToFormStyle(item.Id, item.Spec, triggerRadialWave: false, surge: 0f, instant: true);
                nameplateCtrl?.SetDeterministicMorphProgress(item.Id, "想象之兽", item.Zh, NImaginationNameplateController.TotalMorphDuration + 0.5f, targetIsStyleName: true);
                bg.SetDeterministicTime(simTime);
                bg._Process(1.2);
                await StepAndCapture(item.Tag, fullStillName: $"world_{item.Id}_4p.png", addAnimFrame: false);
            }

            // PART 2: Fixed 3-Turn StarryNight Corridor Opening (0% stone corridor -> T1 33% -> T2 66% -> T3 100% StarryNight!)
            SetFourPlayerVisible(false);
            scribbles.SetOpeningFormStyle(StarryNightImaginationForm.StarryNightFormId, ImaginationCorridorStyleSpec.StarryNight);
            var stageStops = new (int Stage, string Still, string Label, string Name, bool IsStyle)[]
            {
                (0, "open_starry_00.png", "固定开场 · 0% 原始石廊（想象之兽）", "想象之兽", false),
                (1, "open_starry_33.png", "固定开场 · T1 33% 绘入星夜走廊", "星夜之兽", true),
                (2, "open_starry_66.png", "固定开场 · T2 66% 绘入星夜走廊", "星夜之兽", true),
                (3, "open_starry_100.png", "固定开场 · T3 100% 星夜走廊完成", "星夜之兽", true),
            };
            foreach (var st in stageStops)
            {
                scribbles.SetPaintStage(st.Stage, surge: st.Stage == 0 ? 0f : 0.35f, instant: true, fadeSeconds: 0f);
                nameplateCtrl?.SetDeterministicMorphProgress(
                    StarryNightImaginationForm.StarryNightFormId, "想象之兽", st.Name,
                    NImaginationNameplateController.TotalMorphDuration + 0.5f, targetIsStyleName: st.IsStyle);
                for (int k = 0; k < 4; k++)
                {
                    await StepAndCapture(st.Label, fullStillName: k == 1 ? st.Still : null, addAnimFrame: true);
                }
            }

            // PART 3: Direct World-to-World Radial Wave Chain (NO Van Gogh transit hub after T3!)
            // starry_night -> inkwash -> collage -> picasso -> aero -> maximalist -> ascii -> starry_night
            var originUv = new Vector2(0.65f, 0.44f);
            const float waveDur = 1.15f;
            int waveFrames = 11;
            int holdFrames = 12;

            // Capture StarryNight 1P hero first
            scribbles.TransitionToFormStyle(chain[0].Id, chain[0].Spec, triggerRadialWave: false, surge: 0f, instant: true);
            nameplateCtrl?.SetDeterministicMorphProgress(chain[0].Id, "想象之兽", chain[0].Zh, NImaginationNameplateController.TotalMorphDuration + 0.5f, targetIsStyleName: true);
            bg._Process(1.2);
            await StepAndCapture($"[{chain[0].Zh}] {chain[0].Tag}", fullStillName: $"world_{chain[0].Id}_hero.png", addAnimFrame: false);

            for (int idx = 0; idx < chain.Length; idx++)
            {
                var prev = chain[idx];
                var next = chain[(idx + 1) % chain.Length];

                scribbles.TransitionToFormStyle(
                    next.Id,
                    next.Spec,
                    triggerRadialWave: true,
                    originCorridorUv: originUv,
                    waveDurationSeconds: waveDur,
                    surge: 0.92f,
                    instant: false);
                bg.SetProcess(false);
                var bodyMorph = bossNode.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName);
                bodyMorph?.SetProcess(false);

                float stepDt = waveDur / waveFrames;
                for (int w = 0; w < waveFrames; w++)
                {
                    float frac = (w + 1f) / waveFrames;
                    float morphSec = frac * NImaginationNameplateController.TotalMorphDuration;
                    nameplateCtrl?.SetDeterministicMorphProgress(next.Id, prev.Zh, next.Zh, morphSec, targetIsStyleName: true);
                    simTime += stepDt;
                    sprite.Call("update_skeleton", stepDt);
                    bg.SetDeterministicTime(simTime);
                    bg._Process(stepDt);
                    bodyMorph?.StepDeterministic(stepDt);
                    whaleMat?.SetShaderParameter("time_sec", simTime);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    using var fullImg = viewport.GetTexture().GetImage();
                    if (w == 4)
                    {
                        GD.Print($"  [wave-still] {prev.Id} -> {next.Id} w={w}/{waveFrames} bgWaveProg={bg.StyleWaveProgress:F3}");
                        fullImg.SavePng(Path.Combine(output, $"wave_{prev.Id}_to_{next.Id}.png"));
                    }
                    using var scaled = (Image)fullImg.Duplicate();
                    scaled.Resize(960, 540, Image.Interpolation.Lanczos);
                    string fname = $"wf_{globalFrame:D4}.png";
                    scaled.SavePng(Path.Combine(output, fname));
                    manifest.Add(new { frame = globalFrame, file = fname, label = $"直连切换：{prev.Zh} → {next.Zh}" });
                    globalFrame++;
                }

                // Finish wave cleanly & hold target world
                bodyMorph?.StepDeterministic(waveDur);
                for (int h = 0; h < holdFrames; h++)
                {
                    nameplateCtrl?.SetDeterministicMorphProgress(next.Id, prev.Zh, next.Zh, NImaginationNameplateController.TotalMorphDuration + 0.5f, targetIsStyleName: true);
                    string? heroFile = (h == holdFrames - 1 && next.Id != chain[0].Id) ? $"world_{next.Id}_hero.png" : null;
                    await StepAndCapture($"[{next.Zh}] {next.Tag}", fullStillName: heroFile, addAnimFrame: true);
                }
            }

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ImaginationBeast seven worlds direct-chain showcase render: PASS ({globalFrame} frames -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            nodes.Clear();
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    /// <summary>
    /// Fast 60-frame seamless looping North Atlantic storm-ocean render probe (<c>4.20s</c> exact
    /// primary swell period at <c>dt = 4.20 / 60 = 0.070s</c>, ~14.3 FPS) locked immediately into
    /// <see cref="ImaginationCorridorStyleSpec.Realism"/> (<c>现实之兽</c>):
    ///   - 60 scaled <c>960x540</c> steady-state loop frames (<c>ro_0000.png..ro_0059.png</c>) + <c>frames.json</c>
    ///   - 6 full <c>1920x1080</c> evenly-spaced keyframe stills (<c>ocean_t0.png..ocean_t5.png</c>)
    ///   - 1 full <c>1920x1080</c> 4-player grounding still at peak cliff &amp; basalt-shelf slap (<c>ocean_4p_mid_slap.png</c>).
    /// </summary>
    private async Task RenderRealismOceanShowcasePreview()
    {
        const float swellPeriod = 4.20f;
        const float obliqueK = 0.52f;
        const int totalFrames = 60;
        const float dt = swellPeriod / totalFrames; // exact 0.070s -> seamless 4.20s loop (~14.3 FPS)

        static float Wrap01(float v) => v - MathF.Floor(v);
        static float PhaseA(float xNorm, float t) => Wrap01(t / swellPeriod - (1.0f - xNorm) * obliqueK);

        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "realism-ocean-preview");
        Directory.CreateDirectory(output);
        foreach (string old in Directory.GetFiles(output, "*.png"))
            File.Delete(old);
        string oldManifest = Path.Combine(output, "frames.json");
        if (File.Exists(oldManifest))
            File.Delete(oldManifest);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Instant;

        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var (state, beast) = ImaginationBeastScenario(count: 4, ascension: 0, seed: "imagination-realism-ocean-4p");
        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        const string bgPath = "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;

        // Canonical vanilla STS2 4-player layout: back row Y=620px, front row Y=740px
        Vector2[] fourPlayerPositions =
        [
            new(490f, 740f), // Front-right (1P solo position)
            new(260f, 740f), // Front-left
            new(580f, 620f), // Back-right
            new(340f, 620f), // Back-left
        ];
        var playerNodes = new List<NCreature>(4);
        for (int i = 0; i < Math.Min(4, state.Players.Count); i++)
        {
            var pNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(pNode, state.Players[i].Creature);
            var pVisuals = state.Players[i].Character.CreateVisuals();
            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(pNode, pVisuals);
            pNode.Position = fourPlayerPositions[i];
            playerNodes.Add(pNode);
        }

        var bossNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(bossNode, beast.Creature);
        var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(bossNode, visuals);
        bossNode.Position = new Vector2(1290f, 770f);

        var harmony = new Harmony("ThingsImaginationBeast.RealismOceanShowcase");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ImaginationBeastCreatureNode)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        PatchScribbledCardHooks(harmony);

        try
        {
            ActionRoom = null;
            for (int i = playerNodes.Count - 1; i >= 0; i--)
            {
                nodes.Add(playerNodes[i]);
                room.AddChild(playerNodes[i]);
            }
            nodes.Add(bossNode);
            room.AddChild(bossNode);
            for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ActionRoom = room;

            bg.RefreshBindingsAndApply();
            var sprite = visuals.GetNode<Node2D>("Visuals");
            sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            ActionSprites = [sprite];

            var stateDisplayField = typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic);
            var showHideTweenField = typeof(NCreatureStateDisplay).GetField("_showHideTween", BindingFlags.Instance | BindingFlags.NonPublic);
            var origPosField = typeof(NCreatureStateDisplay).GetField("_originalPosition", BindingFlags.Instance | BindingFlags.NonPublic);
            var refreshValuesMethod = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var powerAnimTweenField = typeof(NPower).GetField("_animInTween", BindingFlags.Instance | BindingFlags.NonPublic);

            void SnapPowerIconsImmediate(NCreatureStateDisplay sd)
            {
                Node? powerContainer = sd.GetNodeOrNull<Node>("%PowerContainer");
                if (powerContainer == null || !GodotObject.IsInstanceValid(powerContainer))
                    return;

                void Walk(Node parent)
                {
                    foreach (Node child in parent.GetChildren())
                    {
                        if (child is NPower powerNode && GodotObject.IsInstanceValid(powerNode))
                        {
                            if (powerAnimTweenField?.GetValue(powerNode) is Tween pTween && GodotObject.IsInstanceValid(pTween))
                                pTween.Kill();
                            powerAnimTweenField?.SetValue(powerNode, null);
                            powerNode.Modulate = Colors.White;
                            if (powerNode.GetNodeOrNull<Control>("%Icon") is { } icon && GodotObject.IsInstanceValid(icon))
                                icon.Position = new Vector2(icon.Position.X, 0f);
                        }
                        else if (child.GetChildCount() > 0)
                        {
                            Walk(child);
                        }
                    }
                }
                Walk(powerContainer);
            }

            void SnapCreatureHudImmediate(NCreature cNode)
            {
                var sd = (NCreatureStateDisplay?)stateDisplayField?.GetValue(cNode);
                if (sd == null || !GodotObject.IsInstanceValid(sd))
                    return;

                if (showHideTweenField?.GetValue(sd) is Tween sdTween && GodotObject.IsInstanceValid(sdTween))
                    sdTween.Kill();
                showHideTweenField?.SetValue(sd, null);

                if (origPosField?.GetValue(sd) is Vector2 origPos)
                    sd.Position = origPos;
                sd.Visible = true;
                sd.Modulate = Colors.White;
                refreshValuesMethod?.Invoke(sd, null);
                SnapPowerIconsImmediate(sd);
            }

            var stateDisplay = (NCreatureStateDisplay?)stateDisplayField?.GetValue(bossNode);
            beast.ConfigureFormsForTest(
                ImaginationBeastFormCatalog.CreateDefaultForms(),
                forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
            await beast.BeforeCombatStart();
            SnapCreatureHudImmediate(bossNode);
            foreach (var pNode in playerNodes)
                SnapCreatureHudImmediate(pNode);
            bg.SetProcess(false);

            var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
            var nameplateCtrl = stateDisplay != null
                ? NImaginationNameplateController.EnsureAttached(stateDisplay, beast.Creature)
                : null;
            var animState = sprite.Call("get_animation_state").AsGodotObject()!;
            var skeleton = sprite.Call("get_skeleton").AsGodotObject()!;
            animState.Call("clear_tracks");
            skeleton.Call("set_to_setup_pose");
            animState.Call("set_animation", "idle_loop", true, 0);
            var whaleMat = visuals.GetNode<Node2D>("Visuals").Material as ShaderMaterial
                ?? visuals.SpineBody?.GetNormalMaterial() as ShaderMaterial;

            // Lock immediately into steady-state Realism Form (现实之兽, surge = 0f)
            scribbles.TransitionToFormStyle(
                RealismImaginationForm.RealismFormId,
                ImaginationCorridorStyleSpec.Realism,
                triggerRadialWave: false,
                surge: 0f,
                instant: true);
            bg.SetProcess(false);
            nameplateCtrl?.SetDeterministicMorphProgress(
                RealismImaginationForm.RealismFormId,
                "想象之兽",
                "现实之兽",
                NImaginationNameplateController.TotalMorphDuration + 0.5f,
                targetIsStyleName: true);
            if (stateDisplay != null && GodotObject.IsInstanceValid(stateDisplay))
                SnapPowerIconsImmediate(stateDisplay);

            // Settle steady-state weights cleanly before capturing frame 0 at t = 0.000s
            bg.SetDeterministicTime(0f);
            bg._Process(1.2);
            NRealismBeastTheatreProps.Find(beast.Creature)?.SetDeterministicTime(0f);
            Assert(bg.RealismTheatreStage.IsMounted && bg.RealismTheatreStage.IsActive && bg.RealismTheatreStage.ActivePropCount > 0,
                $"Expected active mounted NRealismTheatreStage, got mounted={bg.RealismTheatreStage.IsMounted}, active={bg.RealismTheatreStage.IsActive}, props={bg.RealismTheatreStage.ActivePropCount}");

            void SetFourPlayerVisible(bool showAll)
            {
                for (int i = 1; i < playerNodes.Count; i++)
                    playerNodes[i].Visible = showAll;
            }

            // 1. Capture 60 seamless steady-state loop frames across exact [0.000s, 4.130s] (wraps to 4.200s == 0.000s!)
            SetFourPlayerVisible(false);
            var manifest = new List<object>(totalFrames);
            for (int f = 0; f < totalFrames; f++)
            {
                float simTime = f * dt;
                sprite.Call("update_skeleton", f == 0 ? 0f : dt);
                bg.SetDeterministicTime(simTime);
                bg._Process(dt);
                NRealismBeastTheatreProps.Find(beast.Creature)?.SetDeterministicTime(simTime);
                whaleMat?.SetShaderParameter("time_sec", simTime);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);

                using var fullImg = viewport.GetTexture().GetImage();
                if (f % 10 == 0)
                {
                    int keyIdx = f / 10; // ocean_t0.png..ocean_t5.png evenly spaced every 0.70s across 4.20s!
                    fullImg.SavePng(Path.Combine(output, $"ocean_t{keyIdx}.png"));
                }

                using var scaled = (Image)fullImg.Duplicate();
                scaled.Resize(960, 540, Image.Interpolation.Lanczos);
                string fname = $"ro_{f:D4}.png";
                scaled.SavePng(Path.Combine(output, fname));
                manifest.Add(new
                {
                    frame = f,
                    file = fname,
                    timeSec = MathF.Round(simTime, 4),
                    phaseRight = MathF.Round(PhaseA(0.89f, simTime), 4),
                    phaseCove = MathF.Round(PhaseA(0.325f, simTime), 4),
                    phaseLeft = MathF.Round(PhaseA(0.135f, simTime), 4),
                    label = $"[现实之兽] 北大西洋风暴涌浪 t={simTime:F2}s / {swellPeriod:F2}s",
                });
            }

            // 2. Capture full 1920x1080 4-player grounding shot at peak lighthouse-cove & left basalt-shelf slap (t = 2.240s)
            //    At t=2.240s: cove geyser (x=0.325) pA=0.182 towering billow, inner cliff (x=0.225) pA=0.130 sharp peak,
            //    left basalt shelf (x=0.24) pA=0.138 peak slap directly behind the 4P Ironclad party!
            const float midSlapTime = 32 * dt; // 2.240s
            SetFourPlayerVisible(true);
            bg.SetDeterministicTime(midSlapTime);
            bg._Process(dt);
            NRealismBeastTheatreProps.Find(beast.Creature)?.SetDeterministicTime(midSlapTime);
            whaleMat?.SetShaderParameter("time_sec", midSlapTime);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            RenderingServer.ForceDraw(false);
            using (var fourPImg = viewport.GetTexture().GetImage())
            {
                fourPImg.SavePng(Path.Combine(output, "ocean_4p_mid_slap.png"));
            }

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ImaginationBeast realism ocean loop showcase render: PASS ({totalFrames} frames @ dt={dt:F3}s -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            nodes.Clear();
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private static async Task VerifyOutOfBandRouterPeekSafetyAsync()
    {
        // (a) Round 2 opening (STAR_TAIL_SLAM_MOVE -> OpeningCompleteRouterId) with _switchedDuringCurrentCycle == false
        // and hand cards afflicted with ThingsScribbled + scrambled energy costs:
        // out-of-band FollowUpState.GetNextState (XiaoSpireHint / intentgraph2) must mutate ZERO boss/card/RNG state,
        // and the subsequent real RollMove must still execute the full committed transition cleanly!
        {
            var (state, beast) = ImaginationBeastScenario(
                count: 1,
                ascension: 0,
                seed: "imagination-oob-round2-peek",
                forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
            try
            {
                await beast.BeforeCombatStart();
                var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
                var sm = beast.MoveStateMachine!;
                Player p1 = state.Players[0];

                // Apply ThingsScribbled + scrambled costs to 2 hand cards before entering Round 2.
                scribbles.QueuePendingScribblesForAllLivingPlayers(2);
                await scribbles.BeforeSideTurnStart(Choice, CombatSide.Player, state.PlayerCreatures, state);
                await CardPileCmd.Draw(Choice, 5, p1);
                await scribbles.AfterPlayerTurnStartLate(Choice, p1);

                Assert(beast.NextMove.Id == ThingsImaginationBeast.BrushSweepMoveId,
                    $"OOB Round2 setup expected T1 BRUSH_SWEEP_MOVE, got {beast.NextMove.Id}");
                sm.OnMovePerformed(beast.NextMove);
                beast.RollMove(state.PlayerCreatures);
                Assert(beast.NextMove.Id == ThingsImaginationBeast.StarTailSlamMoveId &&
                       beast.Phase == ImaginationBeastPhase.OpeningPaintOver,
                    $"OOB Round2 setup expected T2 STAR_TAIL_SLAM_MOVE in OpeningPaintOver, got {beast.NextMove.Id}/{beast.Phase}");

                var handSnapshot = p1.PlayerCombatState!.Hand.Cards
                    .Select(c => (Card: c, IsScribbled: c.Affliction is ThingsScribbled, Cost: c.EnergyCost.GetAmountToSpend()))
                    .ToArray();
                int scribbledCountBefore = handSnapshot.Count(static x => x.IsScribbled);
                Assert(scribbledCountBefore == 2,
                    $"OOB Round2 setup expected 2 ThingsScribbled hand cards, got {scribbledCountBefore}");

                var openingRouter = beast.NextMove.FollowUpState as ImaginationFormRouterState;
                Assert(openingRouter != null &&
                       openingRouter.Id == ThingsImaginationBeast.OpeningCompleteRouterId &&
                       !openingRouter.IsEntered,
                    $"OOB Round2 expected unentered OpeningCompleteRouterId, got {beast.NextMove.FollowUpState?.Id}");

                int formSwitchedEvents = 0;
                beast.FormSwitched += _ => formSwitchedEvents++;
                string activeFormBefore = beast.ActiveFormId;
                ImaginationBeastPhase phaseBefore = beast.Phase;
                int switchCountBefore = beast.FormSwitchCount;
                string[] bagBefore = beast.RemainingFormBag.ToArray();
                string[] visitedBefore = beast.VisitedFormHistory.ToArray();
                string scribblesFormBefore = scribbles.ActiveFormId;
                int scribblesSwitchCountBefore = scribbles.FormSwitchCount;
                SerializableRng liveRngBefore = beast.RunRng.MonsterAi.ToSerializable();

                // Out-of-band peek with cloned RNG (exact XiaoSpireHint / intentgraph2 call pattern)
                var clonedRng = new Rng(liveRngBefore);
                string peekedMove1 = openingRouter!.GetNextState(beast.Creature, clonedRng);
                Assert(!string.IsNullOrWhiteSpace(peekedMove1) && sm.States.ContainsKey(peekedMove1),
                    $"OOB Round2 peek returned invalid move ID: '{peekedMove1}'");
                Assert(clonedRng.ToSerializable() == liveRngBefore,
                    "OOB Round2 peek must NOT mutate caller's clonedRng!");

                // Out-of-band peek passing live RunRng.MonsterAi directly must STILL be read-only because !IsEntered!
                string peekedMove2 = openingRouter.GetNextState(beast.Creature, beast.RunRng.MonsterAi);
                Assert(peekedMove2 == peekedMove1,
                    $"Repeated OOB Round2 peek must be deterministic ({peekedMove1} vs {peekedMove2})!");

                Assert(beast.ActiveFormId == activeFormBefore &&
                       beast.Phase == phaseBefore &&
                       beast.FormSwitchCount == switchCountBefore &&
                       beast.RemainingFormBag.SequenceEqual(bagBefore) &&
                       beast.VisitedFormHistory.SequenceEqual(visitedBefore) &&
                       scribbles.ActiveFormId == scribblesFormBefore &&
                       scribbles.FormSwitchCount == scribblesSwitchCountBefore &&
                       beast.RunRng.MonsterAi.ToSerializable() == liveRngBefore &&
                       formSwitchedEvents == 0 &&
                       !openingRouter.IsEntered,
                    $"OOB Round2 FollowUpState.GetNextState mutated live boss state! form={beast.ActiveFormId}, phase={beast.Phase}, switches={beast.FormSwitchCount}, events={formSwitchedEvents}");

                foreach (var snap in handSnapshot)
                {
                    Assert((snap.Card.Affliction is ThingsScribbled) == snap.IsScribbled &&
                           snap.Card.EnergyCost.GetAmountToSpend() == snap.Cost,
                        $"OOB Round2 peek mutated hand card '{snap.Card.Id}'! scribbled={snap.Card.Affliction is ThingsScribbled} (expected {snap.IsScribbled}), cost={snap.Card.EnergyCost.GetAmountToSpend()} (expected {snap.Cost})");
                }

                // Subsequent real committed RollMove must match the peeked move and perform the full transition cleanly!
                sm.OnMovePerformed(beast.NextMove);
                beast.RollMove(state.PlayerCreatures);
                Assert(beast.NextMove.Id == peekedMove1,
                    $"Committed RollMove after OOB Round2 peek must match peeked move '{peekedMove1}', got '{beast.NextMove.Id}'");
                Assert(beast.Phase == ImaginationBeastPhase.FormCycle &&
                       beast.ActiveFormId != StarryNightImaginationForm.StarryNightFormId &&
                       beast.ActiveFormId != RealismImaginationForm.RealismFormId &&
                       beast.FormSwitchCount == switchCountBefore + 1 &&
                       formSwitchedEvents == 1 &&
                       !openingRouter.IsEntered &&
                       beast.RunRng.MonsterAi.ToSerializable() != liveRngBefore,
                    $"Committed RollMove after OOB Round2 peek failed full transition! form={beast.ActiveFormId}, phase={beast.Phase}, switches={beast.FormSwitchCount}, events={formSwitchedEvents}");
                Assert(!p1.PlayerCombatState.Hand.Cards.Any(c => c.Affliction is ThingsScribbled),
                    "Committed fallback RollMove on form switch must still clear ThingsScribbled afflictions cleanly!");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // (b) When _pendingRealismSwitch == true: out-of-band FollowUpState.GetNextState must return Realism's
        // first cycle move (COLD_TIDE_MOVE) without flipping _realismTriggered or switching forms,
        // and the subsequent real RollMove must still transition cleanly to Realism!
        {
            var (state, beast) = ImaginationBeastScenario(
                count: 1,
                ascension: 0,
                seed: "imagination-oob-realism-peek",
                forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
            try
            {
                await beast.BeforeCombatStart();
                var sm = beast.MoveStateMachine!;

                // Advance to T2 STAR_TAIL_SLAM_MOVE (FollowUpState == OpeningCompleteRouterId)
                sm.OnMovePerformed(beast.NextMove);
                beast.RollMove(state.PlayerCreatures);
                Assert(beast.NextMove.Id == ThingsImaginationBeast.StarTailSlamMoveId,
                    $"OOB Realism setup expected STAR_TAIL_SLAM_MOVE, got {beast.NextMove.Id}");

                int halfHp = beast.Creature.MaxHp / 2;
                int hpDrop = beast.Creature.CurrentHp - halfHp;
                beast.Creature.SetCurrentHpInternal(halfHp);
                await beast.AfterCurrentHpChanged(beast.Creature, -hpDrop);
                Assert(beast.HasPendingRealismSwitch && !beast.HasTriggeredRealism,
                    "OOB Realism setup failed to arm _pendingRealismSwitch!");

                var openingRouter = beast.NextMove.FollowUpState as ImaginationFormRouterState;
                Assert(openingRouter != null && !openingRouter.IsEntered,
                    "OOB Realism setup expected unentered OpeningCompleteRouterId!");

                string activeFormBefore = beast.ActiveFormId;
                ImaginationBeastPhase phaseBefore = beast.Phase;
                int switchCountBefore = beast.FormSwitchCount;
                string[] bagBefore = beast.RemainingFormBag.ToArray();
                SerializableRng liveRngBefore = beast.RunRng.MonsterAi.ToSerializable();

                var clonedRng = new Rng(liveRngBefore);
                string peekedCloned = openingRouter!.GetNextState(beast.Creature, clonedRng);
                string peekedLive = openingRouter.GetNextState(beast.Creature, beast.RunRng.MonsterAi);

                Assert(peekedCloned == RealismImaginationForm.ColdTideMoveId &&
                       peekedLive == RealismImaginationForm.ColdTideMoveId,
                    $"OOB Realism peek must return COLD_TIDE_MOVE, got '{peekedCloned}' / '{peekedLive}'");
                Assert(beast.HasPendingRealismSwitch &&
                       !beast.HasTriggeredRealism &&
                       beast.ActiveFormId == activeFormBefore &&
                       beast.Phase == phaseBefore &&
                       beast.FormSwitchCount == switchCountBefore &&
                       beast.RemainingFormBag.SequenceEqual(bagBefore) &&
                       beast.RunRng.MonsterAi.ToSerializable() == liveRngBefore &&
                       clonedRng.ToSerializable() == liveRngBefore &&
                       !openingRouter.IsEntered,
                    $"OOB Realism peek mutated boss state! pending={beast.HasPendingRealismSwitch}, triggered={beast.HasTriggeredRealism}, form={beast.ActiveFormId}, switches={beast.FormSwitchCount}");

                // Subsequent real committed RollMove transitions cleanly into Realism!
                sm.OnMovePerformed(beast.NextMove);
                beast.RollMove(state.PlayerCreatures);
                Assert(beast.NextMove.Id == RealismImaginationForm.ColdTideMoveId &&
                       beast.ActiveFormId == RealismImaginationForm.RealismFormId &&
                       beast.HasTriggeredRealism &&
                       !beast.HasPendingRealismSwitch &&
                       beast.Phase == ImaginationBeastPhase.FormCycle &&
                       beast.FormSwitchCount == switchCountBefore + 1 &&
                       !openingRouter.IsEntered,
                    $"Committed RollMove after OOB Realism peek failed to enter Realism! form={beast.ActiveFormId}, move={beast.NextMove.Id}, triggered={beast.HasTriggeredRealism}, pending={beast.HasPendingRealismSwitch}");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // (c) Random-opening OpeningSelectRouterId (initiallyEntered initial state) + FormSwitchRouterId
        // with _switchedDuringCurrentCycle == true (out-of-band peek before RollMove must not clear flag or double-switch!)
        {
            var (state, beast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-oob-open-select");
            try
            {
                var forms = new IImaginationBeastForm[]
                {
                    new SyntheticProbeForm("oob_alpha", ["OOB_ALPHA_1", "OOB_ALPHA_2"], ImaginationCorridorStyleSpec.Collage),
                    new SyntheticProbeForm("oob_beta", ["OOB_BETA_1", "OOB_BETA_2"], ImaginationCorridorStyleSpec.Picasso),
                };
                beast.ConfigureFormsForTest(forms, forcedOpeningFormId: null);
                await beast.BeforeCombatStart();

                var sm = beast.MoveStateMachine!;
                Assert(sm.States.TryGetValue(ThingsImaginationBeast.OpeningSelectRouterId, out MonsterState? rawOpenRouter) &&
                       rawOpenRouter is ImaginationFormRouterState openRouter &&
                       !openRouter.IsEntered,
                    "Random-opening setup must register OpeningSelectRouterId and exit it after Turn 1 RollMove!");

                string openFormBefore = beast.OpeningFormId;
                string activeFormBefore = beast.ActiveFormId;
                string[] bagBefore = beast.RemainingFormBag.ToArray();
                string[] visitedBefore = beast.VisitedFormHistory.ToArray();
                SerializableRng rngBeforeOpenPeek = beast.RunRng.MonsterAi.ToSerializable();

                var openClonedRng = new Rng(rngBeforeOpenPeek);
                string peekedOpen1 = ((ImaginationFormRouterState)rawOpenRouter!).GetNextState(beast.Creature, openClonedRng);
                string peekedOpen2 = ((ImaginationFormRouterState)rawOpenRouter).GetNextState(beast.Creature, beast.RunRng.MonsterAi);
                Assert((peekedOpen1 is "OOB_ALPHA_1" or "OOB_BETA_1") && peekedOpen2 == peekedOpen1,
                    $"OpeningSelectRouterId OOB peek returned unexpected/non-deterministic move: '{peekedOpen1}' / '{peekedOpen2}'");
                Assert(beast.OpeningFormId == openFormBefore &&
                       beast.ActiveFormId == activeFormBefore &&
                       beast.RemainingFormBag.SequenceEqual(bagBefore) &&
                       beast.VisitedFormHistory.SequenceEqual(visitedBefore) &&
                       beast.RunRng.MonsterAi.ToSerializable() == rngBeforeOpenPeek &&
                       openClonedRng.ToSerializable() == rngBeforeOpenPeek,
                    "OpeningSelectRouterId OOB peek mutated boss opening/bag/RNG state!");

                // Advance to M2 of active synthetic form (FollowUpState == FormSwitchRouterId), commit switch via CompleteCurrentFormCycleAsync,
                // then peek FormSwitchRouterId out-of-band before RollMove: must return new form's M1 without double-switching on real RollMove!
                sm.OnMovePerformed(beast.NextMove);
                beast.RollMove(state.PlayerCreatures);
                var formRouter = beast.NextMove.FollowUpState as ImaginationFormRouterState;
                Assert(formRouter != null && formRouter.Id == ThingsImaginationBeast.FormSwitchRouterId && !formRouter.IsEntered,
                    $"Expected unentered FormSwitchRouterId on M2, got {beast.NextMove.FollowUpState?.Id}");

                bool switched = await beast.CompleteCurrentFormCycleAsync();
                Assert(switched && beast.FormSwitchCount == 1 && beast.ActiveFormId != activeFormBefore,
                    $"CompleteCurrentFormCycleAsync failed to switch synthetic form! form={beast.ActiveFormId}, count={beast.FormSwitchCount}");
                string expectedNewMove = beast.ActiveFormId == "oob_alpha" ? "OOB_ALPHA_1" : "OOB_BETA_1";
                SerializableRng rngAfterCycleSwitch = beast.RunRng.MonsterAi.ToSerializable();

                string peekAfterSwitch1 = formRouter!.GetNextState(beast.Creature, new Rng(rngAfterCycleSwitch));
                string peekAfterSwitch2 = formRouter.GetNextState(beast.Creature, beast.RunRng.MonsterAi);
                Assert(peekAfterSwitch1 == expectedNewMove && peekAfterSwitch2 == expectedNewMove &&
                       beast.FormSwitchCount == 1 &&
                       beast.RunRng.MonsterAi.ToSerializable() == rngAfterCycleSwitch,
                    $"OOB FormSwitchRouterId peek after CompleteCurrentFormCycleAsync mutated state! peek={peekAfterSwitch1}/{peekAfterSwitch2}, count={beast.FormSwitchCount}");

                sm.OnMovePerformed(beast.NextMove);
                beast.RollMove(state.PlayerCreatures);
                Assert(beast.NextMove.Id == expectedNewMove &&
                       beast.FormSwitchCount == 1 &&
                       beast.RunRng.MonsterAi.ToSerializable() == rngAfterCycleSwitch &&
                       !formRouter.IsEntered,
                    $"Committed RollMove after OOB peek must preserve _switchedDuringCurrentCycle (no double-switch)! move={beast.NextMove.Id}, count={beast.FormSwitchCount}");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // (d) ExternalCombatSimulationGuard blocks private boss/card mutation even when MoveStateMachine.RollMove enters the router!
        {
            var (state, beast) = ImaginationBeastScenario(
                count: 1,
                ascension: 0,
                seed: "imagination-oob-sim-guard",
                forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
            try
            {
                await beast.BeforeCombatStart();
                var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
                var sm = beast.MoveStateMachine!;
                Player p1 = state.Players[0];

                scribbles.QueuePendingScribblesForAllLivingPlayers(2);
                await scribbles.BeforeSideTurnStart(Choice, CombatSide.Player, state.PlayerCreatures, state);
                await CardPileCmd.Draw(Choice, 5, p1);
                await scribbles.AfterPlayerTurnStartLate(Choice, p1);

                sm.OnMovePerformed(beast.NextMove);
                beast.RollMove(state.PlayerCreatures);
                var openingRouter = (ImaginationFormRouterState)beast.NextMove.FollowUpState!;

                string[] bagBefore = beast.RemainingFormBag.ToArray();
                SerializableRng rngBeforeSim = beast.RunRng.MonsterAi.ToSerializable();
                int scribbledBefore = p1.PlayerCombatState!.Hand.Cards.Count(c => c.Affliction is ThingsScribbled);

                sm.OnMovePerformed(beast.NextMove);
                using (ExternalCombatSimulationGuard.BeginSimulatedExternalPreviewForTest())
                {
                    beast.RollMove(state.PlayerCreatures);
                }

                Assert(beast.ActiveFormId == StarryNightImaginationForm.StarryNightFormId &&
                       beast.Phase == ImaginationBeastPhase.OpeningPaintOver &&
                       beast.FormSwitchCount == 0 &&
                       beast.RemainingFormBag.SequenceEqual(bagBefore) &&
                       beast.RunRng.MonsterAi.ToSerializable() == rngBeforeSim &&
                       p1.PlayerCombatState.Hand.Cards.Count(c => c.Affliction is ThingsScribbled) == scribbledBefore &&
                       !openingRouter.IsEntered,
                    $"ExternalCombatSimulationGuard failed to block live RollMove router mutation! form={beast.ActiveFormId}, phase={beast.Phase}, switches={beast.FormSwitchCount}");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // (e) ThingsBloodwingMoth NoRepeatBagBranchState (BAG_BRANCH) out-of-band peek safety across T1->T2 and bag refill boundaries!
        {
            var (mothState, _) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "bloodwing-moth-oob-peek");
            try
            {
                var moth = Add<ThingsBloodwingMoth>(mothState, "bloodwing_moth_oob");
                var mothSm = moth.MoveStateMachine!;
                Assert(moth.NextMove.Id == ThingsBloodwingMoth.SilkBindMoveId,
                    $"BloodwingMoth OOB setup expected SILK_BIND_MOVE, got {moth.NextMove.Id}");
                MonsterState? bagBranch = moth.NextMove.FollowUpState;
                Assert(bagBranch != null && bagBranch.Id == "BAG_BRANCH",
                    $"BloodwingMoth OOB setup expected BAG_BRANCH FollowUpState, got {bagBranch?.Id}");

                SerializableRng mothRngBefore = moth.RunRng.MonsterAi.ToSerializable();
                var mothClonedRng = new Rng(mothRngBefore);
                string peekedT2 = bagBranch!.GetNextState(moth.Creature, mothClonedRng);
                Assert(peekedT2 is ThingsBloodwingMoth.BiteMoveId or ThingsBloodwingMoth.RazorWingMoveId,
                    $"BloodwingMoth OOB T2 peek must never return COCOON_MOVE, got '{peekedT2}'");
                Assert(mothClonedRng.ToSerializable() == mothRngBefore,
                    "BloodwingMoth OOB peek must NOT mutate caller's clonedRng!");

                for (int i = 0; i < 4; i++)
                {
                    string again = bagBranch.GetNextState(moth.Creature, mothClonedRng);
                    Assert(again == peekedT2 && mothClonedRng.ToSerializable() == mothRngBefore,
                        $"BloodwingMoth repeated OOB T2 peek diverged or mutated clonedRng ({peekedT2} vs {again})!");
                }

                string peekLiveRng = bagBranch.GetNextState(moth.Creature, moth.RunRng.MonsterAi);
                Assert(peekLiveRng == peekedT2 && moth.RunRng.MonsterAi.ToSerializable() == mothRngBefore,
                    $"BloodwingMoth OOB peek with live RunRng.MonsterAi diverged or mutated RNG ({peekedT2} vs {peekLiveRng})!");

                // Perform real T2..T4 rolls: T2 must match peekedT2 and {T2, T3, T4} must be an exact 3-move bag permutation!
                var bagCycle = new List<string>(3);
                for (int t = 0; t < 3; t++)
                {
                    mothSm.OnMovePerformed(moth.NextMove);
                    moth.RollMove(mothState.PlayerCreatures);
                    bagCycle.Add(moth.NextMove.Id);
                }

                Assert(bagCycle[0] == peekedT2,
                    $"BloodwingMoth real T2 RollMove expected '{peekedT2}', got '{bagCycle[0]}'");
                Assert(bagCycle.Distinct().Count() == 3 &&
                       bagCycle.Contains(ThingsBloodwingMoth.BiteMoveId) &&
                       bagCycle.Contains(ThingsBloodwingMoth.RazorWingMoveId) &&
                       bagCycle.Contains(ThingsBloodwingMoth.CocoonMoveId),
                    $"BloodwingMoth real T2..T4 cycle corrupted after OOB peeks: [{string.Join(", ", bagCycle)}]");

                // Across the T4 -> T5 bag refill boundary, repeated OOB peeks must stay non-repeating & zero-mutation!
                string t4Move = bagCycle[2];
                SerializableRng rngBeforeRefill = moth.RunRng.MonsterAi.ToSerializable();
                var refillClonedRng = new Rng(rngBeforeRefill);
                string peekedT5 = bagBranch.GetNextState(moth.Creature, refillClonedRng);
                Assert(peekedT5 != t4Move && refillClonedRng.ToSerializable() == rngBeforeRefill,
                    $"BloodwingMoth OOB refill peek repeated T4 '{t4Move}' or mutated clonedRng!");
                for (int i = 0; i < 4; i++)
                {
                    Assert(bagBranch.GetNextState(moth.Creature, refillClonedRng) == peekedT5 &&
                           moth.RunRng.MonsterAi.ToSerializable() == rngBeforeRefill,
                        "BloodwingMoth repeated OOB refill peek mutated bag or RNG!");
                }

                mothSm.OnMovePerformed(moth.NextMove);
                moth.RollMove(mothState.PlayerCreatures);
                Assert(moth.NextMove.Id == peekedT5 && moth.NextMove.Id != t4Move,
                    $"BloodwingMoth real T5 RollMove after OOB refill peeks expected '{peekedT5}', got '{moth.NextMove.Id}'");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }
    }

    private static void VerifyImaginationDeathFlashbackAssertions()
    {
        HashSet<string> validFormIds = new(StringComparer.Ordinal)
        {
            ImaginationCorridorStyleSpec.StarryNightStyleId,
            ImaginationCorridorStyleSpec.CollageStyleId,
            ImaginationCorridorStyleSpec.PicassoStyleId,
            ImaginationCorridorStyleSpec.InkWashStyleId,
            ImaginationCorridorStyleSpec.AeroStyleId,
            ImaginationCorridorStyleSpec.MaximalistStyleId,
            ImaginationCorridorStyleSpec.AsciiStyleId,
            ImaginationCorridorStyleSpec.RealismStyleId,
        };

        void AssertDistinctEightValid(IEnumerable<string> slice, string label)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in slice)
            {
                Assert(validFormIds.Contains(id), $"[{label}] Unexpected invalid form ID '{id}'.");
                Assert(seen.Add(id), $"[{label}] Duplicate form ID '{id}'.");
            }
            Assert(seen.Count == 8, $"[{label}] Expected 8 distinct valid form IDs, got {seen.Count}.");
        }

        // Monster death fade/doom flags on both immutable template and mutable combat instance.
        var templateBeast = ModelDb.Monster<ThingsImaginationBeast>();
        Assert(!templateBeast.ShouldFadeAfterDeath, "ThingsImaginationBeast.ShouldFadeAfterDeath must be false.");
        Assert(!templateBeast.ShouldDisappearFromDoom, "ThingsImaginationBeast.ShouldDisappearFromDoom must be false.");

        var (_, beast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-death-assert");
        try
        {
            Assert(!beast.ShouldFadeAfterDeath, "Mutable ThingsImaginationBeast.ShouldFadeAfterDeath must be false.");
            Assert(!beast.ShouldDisappearFromDoom, "Mutable ThingsImaginationBeast.ShouldDisappearFromDoom must be false.");
            Assert(!beast.WillPlayDeathFlashback(wasRemovalPrevented: false),
                "WillPlayDeathFlashback(false) must return false when no live/dying NCreature node exists.");
            Assert(!beast.WillPlayDeathFlashback(wasRemovalPrevented: true),
                "WillPlayDeathFlashback(true) must return false when removal was prevented.");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }

        // Non-starry default canonical flashback sequence (length 8).
        IReadOnlyList<string> seqRealismDefault = NImaginationDeathController.BuildFlashbackSequence("realism", null);
        Assert(seqRealismDefault.Count == 8, $"Expected 8 forms for realism/null, got {seqRealismDefault.Count}.");
        Assert(seqRealismDefault[0] == "realism", $"Expected first=='realism', got '{seqRealismDefault[0]}'.");
        Assert(seqRealismDefault[7] == "starry_night", $"Expected last=='starry_night', got '{seqRealismDefault[7]}'.");
        AssertDistinctEightValid(seqRealismDefault, "realism/null");

        // Reverse-chronological visited history starting from realism (length 8).
        IReadOnlyList<string> seqRealismHist = NImaginationDeathController.BuildFlashbackSequence(
            "realism",
            new[] { "starry_night", "inkwash", "aero", "realism" });
        Assert(seqRealismHist.Count == 8, $"Expected 8 forms for realism/hist, got {seqRealismHist.Count}.");
        Assert(seqRealismHist[0] == "realism", $"Expected [0]=='realism', got '{seqRealismHist[0]}'.");
        Assert(seqRealismHist[1] == "aero", $"Expected [1]=='aero', got '{seqRealismHist[1]}'.");
        Assert(seqRealismHist[2] == "inkwash", $"Expected [2]=='inkwash', got '{seqRealismHist[2]}'.");
        Assert(seqRealismHist[7] == "starry_night", $"Expected [7]=='starry_night', got '{seqRealismHist[7]}'.");
        AssertDistinctEightValid(seqRealismHist, "realism/hist");

        // Reverse-chronological visited history starting from inkwash (length 8).
        IReadOnlyList<string> seqInkWashHist = NImaginationDeathController.BuildFlashbackSequence(
            "inkwash",
            new[] { "starry_night", "collage", "picasso" });
        Assert(seqInkWashHist.Count == 8, $"Expected 8 forms for inkwash/hist, got {seqInkWashHist.Count}.");
        Assert(seqInkWashHist[0] == "inkwash", $"Expected [0]=='inkwash', got '{seqInkWashHist[0]}'.");
        Assert(seqInkWashHist[1] == "picasso", $"Expected [1]=='picasso', got '{seqInkWashHist[1]}'.");
        Assert(seqInkWashHist[2] == "collage", $"Expected [2]=='collage', got '{seqInkWashHist[2]}'.");
        Assert(seqInkWashHist[7] == "starry_night", $"Expected [7]=='starry_night', got '{seqInkWashHist[7]}'.");
        AssertDistinctEightValid(seqInkWashHist, "inkwash/hist");

        // Starry Night kill loops through all 7 other worlds back to Starry Night (length 9).
        IReadOnlyList<string> seqStarry = NImaginationDeathController.BuildFlashbackSequence("starry_night", null);
        Assert(seqStarry.Count == 9, $"Expected 9 forms for starry_night/null, got {seqStarry.Count}.");
        Assert(seqStarry[0] == "starry_night" && seqStarry[8] == "starry_night",
            $"Expected starry_night start & end, got '{seqStarry[0]}' -> '{seqStarry[8]}'.");
        AssertDistinctEightValid(seqStarry.Take(8), "starry_night/null[0..7]");

        // Unknown / empty form IDs normalize cleanly to starry_night start & end (length 9).
        foreach (string badId in new[] { "unknown_xyz", "" })
        {
            IReadOnlyList<string> seqBad = NImaginationDeathController.BuildFlashbackSequence(badId, null);
            Assert(seqBad.Count == 9, $"Expected 9 forms for '{badId}', got {seqBad.Count}.");
            Assert(seqBad[0] == "starry_night" && seqBad[8] == "starry_night",
                $"Expected '{badId}' normalized to starry_night start & end, got '{seqBad[0]}' -> '{seqBad[8]}'.");
            AssertDistinctEightValid(seqBad.Take(8), $"normalized('{badId}')[0..7]");
        }

        // Mobile visited-only low-perf flashback sequence (0 extra VRAM, minimum 2 entries) & variable beat durations.
        IReadOnlyList<string> mobileRealismMin = NImaginationDeathController.BuildLowPerfFlashbackSequence("realism", null);
        Assert(mobileRealismMin.SequenceEqual(["realism", "starry_night"]),
            $"Unexpected mobile unvisited realism sequence: [{string.Join(", ", mobileRealismMin)}].");
        IReadOnlyList<string> mobileRealismVisited = NImaginationDeathController.BuildLowPerfFlashbackSequence(
            "realism",
            ["starry_night", "inkwash", "aero", "inkwash", "realism", "unknown_xyz"]);
        Assert(mobileRealismVisited.SequenceEqual(["realism", "inkwash", "aero", "starry_night"]),
            $"Unexpected mobile visited realism sequence: [{string.Join(", ", mobileRealismVisited)}].");
        IReadOnlyList<string> mobileStarryMin = NImaginationDeathController.BuildLowPerfFlashbackSequence("starry_night", ["starry_night"]);
        Assert(mobileStarryMin.SequenceEqual(["starry_night", "starry_night"]),
            $"Unexpected mobile unvisited starry sequence: [{string.Join(", ", mobileStarryMin)}].");
        IReadOnlyList<string> mobileStarryVisited = NImaginationDeathController.BuildLowPerfFlashbackSequence(
            "starry_night",
            ["starry_night", "collage", "picasso"]);
        Assert(mobileStarryVisited.SequenceEqual(["starry_night", "picasso", "collage", "starry_night"]),
            $"Unexpected mobile visited starry sequence: [{string.Join(", ", mobileStarryVisited)}].");

        float expectedFlashbackSpan = NImaginationDeathController.FlashbackEndSec - NImaginationDeathController.HitstopEndSec;
        for (int beatCount = 1; beatCount <= 8; beatCount++)
        {
            float[] durs = NImaginationDeathController.BuildLowPerfBeatDurations(beatCount);
            Assert(durs.Length == beatCount, $"BuildLowPerfBeatDurations({beatCount}) returned length {durs.Length}.");
            Assert(durs.All(static d => d > 0.05f && float.IsFinite(d)),
                $"BuildLowPerfBeatDurations({beatCount}) produced non-positive/non-finite entry.");
            float sum = durs.Sum();
            Assert(MathF.Abs(sum - expectedFlashbackSpan) < 1e-4f,
                $"BuildLowPerfBeatDurations({beatCount}) sum={sum:F5}, expected {expectedFlashbackSpan:F5}.");
        }

        // Deterministic ASCII-glitch title helper checks (repeatability, resolution, empty strings).
        string glitchA = NImaginationNameplateController.BuildDeterministicGlitchTitle("现实之兽", "字符之兽", 0.35f, 7);
        string glitchB = NImaginationNameplateController.BuildDeterministicGlitchTitle("现实之兽", "字符之兽", 0.35f, 7);
        Assert(string.Equals(glitchA, glitchB, StringComparison.Ordinal),
            $"BuildDeterministicGlitchTitle must be deterministic: '{glitchA}' != '{glitchB}'.");
        Assert(!string.IsNullOrEmpty(glitchA), "BuildDeterministicGlitchTitle at t=0.35 must not be empty.");

        string glitchResolved = NImaginationNameplateController.BuildDeterministicGlitchTitle("现实之兽", "字符之兽", 0.85f, 7);
        Assert(string.Equals(glitchResolved, "字符之兽", StringComparison.Ordinal),
            $"Expected resolved title '字符之兽' at t01=0.85, got '{glitchResolved}'.");

        foreach (float probeT in new[] { 0.0f, 0.20f, 0.35f, 0.55f, 0.85f, 1.0f })
        {
            Assert(NImaginationNameplateController.BuildDeterministicGlitchTitle("", "", probeT, 7) == string.Empty,
                $"Expected empty string for ('', '') at t={probeT:F2}.");
            _ = NImaginationNameplateController.BuildDeterministicGlitchTitle("", "字符之兽", probeT, 7);
            _ = NImaginationNameplateController.BuildDeterministicGlitchTitle("现实之兽", "", probeT, 7);
        }
        Assert(NImaginationNameplateController.BuildDeterministicGlitchTitle("", "字符之兽", 0.85f, 7) == "字符之兽",
            "Empty fromTitle must resolve to toTitle at t01=0.85.");
        Assert(NImaginationNameplateController.BuildDeterministicGlitchTitle("现实之兽", "", 0.85f, 7) == string.Empty,
            "Empty toTitle must resolve to empty string at t01=0.85.");
    }

    /// <summary>
    /// Renders a deterministic <c>1920x1080</c> offscreen showcase of <see cref="ThingsImaginationBeast"/>'s
    /// 4.40s 8-form flashback death animation (<see cref="NImaginationDeathController"/> /
    /// <see cref="NImaginationDeathVfx"/>): 89 scaled <c>960x540</c> Lanczos frames
    /// (<c>frame_000.png..frame_088.png</c> @ <c>dt = 0.050s</c>), 14 native <c>1920x1080</c> keyframe stills
    /// (<c>death_k01..death_k13</c>), and <c>frames.json</c>.
    /// </summary>
    private async Task RenderDeathFlashbackShowcasePreview()
    {
        const int totalFrames = 89;
        const float dt = 0.050f; // i = 0..88 -> exact 0.000s..4.400s

        static float SmoothStep01(float edge0, float edge1, float x)
        {
            if (edge1 <= edge0)
                return x >= edge1 ? 1f : 0f;
            float u = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
            return u * u * (3f - 2f * u);
        }

            var keyframeFiles = new Dictionary<int, string>
        {
            [2] = "death_k01_hitstop_realism.png",
            [8] = "death_k02_wave_shutter.png",
            [12] = "death_k02b_hold_ascii.png",
            [15] = "death_k02c_wave_ascii.png",
            [18] = "death_k03_maximalist.png",
            [25] = "death_k04_aero.png",
            [32] = "death_k05_inkwash.png",
            [38] = "death_k06_picasso.png",
            [43] = "death_k07_collage.png",
            [49] = "death_k08_starry_home.png",
            [53] = "death_k09a_prism_spiral.png",
            [57] = "death_k09_prism_climax.png",
            [65] = "death_k10_dissolve_early.png",
            [72] = "death_k11_dissolve_mid.png",
            [81] = "death_k12_calm_embers.png",
            [87] = "death_k13_calm_end.png",
        };

        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ImaginationBeastOutput(root, "death-preview");
        Directory.CreateDirectory(output);
        foreach (string old in Directory.GetFiles(output, "frame_*.png"))
            File.Delete(old);
        foreach (string old in Directory.GetFiles(output, "death_k*.png"))
            File.Delete(old);
        string oldManifest = Path.Combine(output, "frames.json");
        if (File.Exists(oldManifest))
            File.Delete(oldManifest);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Instant;

        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var (state, beast) = ImaginationBeastScenario(count: 1, ascension: 0, seed: "imagination-death-preview-1p");
        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        // Match live NCombatRoom Z-layering:
        // SceneContainer (-10) wraps bg (-10; Layer_00=-12, Foreground=-7) and creatures (-10; BackHalo=-11).
        // CombatVfxContainer (-9) hosts NImaginationDeathVfx (ZAsRelative=true, ZIndex=6 -> -3) and
        // DeathTitleBanner (ZAsRelative=true, ZIndex=2 -> -1), straddling NAsciiCrtScreenOverlay (-2).
        var sceneContainer = new Control
        {
            Name = "SceneContainer",
            Position = Vector2.Zero,
            Size = new Vector2(1920f, 1080f),
            ZAsRelative = false,
            ZIndex = -10,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        room.AddChild(sceneContainer);

        var vfxContainer = new Control
        {
            Name = "CombatVfxContainer",
            Position = Vector2.Zero,
            Size = new Vector2(1920f, 1080f),
            ZAsRelative = false,
            ZIndex = -9,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        room.AddChild(vfxContainer);

        const string bgPath = "res://scenes/backgrounds/things_imagination_beast_boss_encounter/things_imagination_beast_boss_encounter_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_imagination_beast_boss_encounter/layers/things_imagination_beast_boss_encounter_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        sceneContainer.AddChild(bg);

        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.SceneContainer), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(room, sceneContainer);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(room, bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.CombatVfxContainer), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(room, vfxContainer);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;

        // 1P Ironclad front hero (490, 740) leaving the left landscape unobstructed.
        var playerNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(playerNode, state.Players[0].Creature);
        var playerVisuals = state.Players[0].Character.CreateVisuals();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(playerNode, playerVisuals);
        playerNode.Position = new Vector2(490f, 740f);

        var bossNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(bossNode, beast.Creature);
        var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/imagination_beast.tscn").Instantiate<NCreatureVisuals>();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(bossNode, visuals);
        bossNode.Position = new Vector2(1290f, 770f);

        var harmony = new Harmony("ThingsImaginationBeast.DeathFlashbackShowcase");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ImaginationBeastCreatureNode)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        PatchScribbledCardHooks(harmony);

        try
        {
            ActionRoom = null;
            nodes.Add(playerNode);
            sceneContainer.AddChild(playerNode);
            nodes.Add(bossNode);
            sceneContainer.AddChild(bossNode);
            for (int i = 0; i < 6; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ActionRoom = room;

            bg.RefreshBindingsAndApply();
            var sprite = visuals.GetNode<Node2D>("Visuals");
            sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            ActionSprites = [sprite];

            var stateDisplayField = typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic);
            var showHideTweenField = typeof(NCreatureStateDisplay).GetField("_showHideTween", BindingFlags.Instance | BindingFlags.NonPublic);
            var origPosField = typeof(NCreatureStateDisplay).GetField("_originalPosition", BindingFlags.Instance | BindingFlags.NonPublic);
            var refreshValuesMethod = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var powerAnimTweenField = typeof(NPower).GetField("_animInTween", BindingFlags.Instance | BindingFlags.NonPublic);

            void SnapPowerIconsImmediate(NCreatureStateDisplay sd)
            {
                Node? powerContainer = sd.GetNodeOrNull<Node>("%PowerContainer");
                if (powerContainer == null || !GodotObject.IsInstanceValid(powerContainer))
                    return;

                void Walk(Node parent)
                {
                    foreach (Node child in parent.GetChildren())
                    {
                        if (child is NPower powerNode && GodotObject.IsInstanceValid(powerNode))
                        {
                            if (powerAnimTweenField?.GetValue(powerNode) is Tween pTween && GodotObject.IsInstanceValid(pTween))
                                pTween.Kill();
                            powerAnimTweenField?.SetValue(powerNode, null);
                            powerNode.Modulate = Colors.White;
                            if (powerNode.GetNodeOrNull<Control>("%Icon") is { } icon && GodotObject.IsInstanceValid(icon))
                                icon.Position = new Vector2(icon.Position.X, 0f);
                        }
                        else if (child.GetChildCount() > 0)
                        {
                            Walk(child);
                        }
                    }
                }
                Walk(powerContainer);
            }

            void SnapCreatureHudImmediate(NCreature cNode)
            {
                var sd = (NCreatureStateDisplay?)stateDisplayField?.GetValue(cNode);
                if (sd == null || !GodotObject.IsInstanceValid(sd))
                    return;

                if (showHideTweenField?.GetValue(sd) is Tween sdTween && GodotObject.IsInstanceValid(sdTween))
                    sdTween.Kill();
                showHideTweenField?.SetValue(sd, null);

                if (origPosField?.GetValue(sd) is Vector2 origPos)
                    sd.Position = origPos;
                sd.Visible = true;
                sd.Modulate = Colors.White;
                refreshValuesMethod?.Invoke(sd, null);
                SnapPowerIconsImmediate(sd);
            }

            var stateDisplay = (NCreatureStateDisplay?)stateDisplayField?.GetValue(bossNode)
                ?? bossNode.GetNodeOrNull<NCreatureStateDisplay>("%HealthBar");
            beast.ConfigureFormsForTest(
                ImaginationBeastFormCatalog.CreateDefaultForms(),
                forcedOpeningFormId: StarryNightImaginationForm.StarryNightFormId);
            await beast.BeforeCombatStart();
            SnapCreatureHudImmediate(bossNode);
            SnapCreatureHudImmediate(playerNode);
            bg.SetProcess(false);

            var scribbles = beast.Creature.GetPower<ThingsFlowingScribblesPower>()!;
            var nameplateCtrl = stateDisplay != null
                ? NImaginationNameplateController.EnsureAttached(stateDisplay, beast.Creature)
                : null;
            Assert(nameplateCtrl != null, "Expected NImaginationNameplateController attached to Boss %HealthBar.");

            var animState = sprite.Call("get_animation_state").AsGodotObject()!;
            var skeleton = sprite.Call("get_skeleton").AsGodotObject()!;
            animState.Call("clear_tracks");
            skeleton.Call("set_to_setup_pose");
            using (Variant _idle = animState.Call("set_animation", "idle_loop", true, 0)) { }

            // Lock into steady-state Realism world (default -> realism skin) before starting death flashback.
            scribbles.TransitionToFormStyle(
                RealismImaginationForm.RealismFormId,
                ImaginationCorridorStyleSpec.Realism,
                triggerRadialWave: false,
                surge: 0f,
                instant: true);
            bg.SetImaginationStyleProgress(
                ImaginationCorridorStyleSpec.Realism,
                active: true,
                progress: 1f,
                surge: 0f,
                instant: true);
            bg.SetProcess(false);

            nameplateCtrl!.SetDeterministicMorphProgress(
                RealismImaginationForm.RealismFormId,
                "想象之兽",
                "现实之兽",
                NImaginationNameplateController.TotalMorphDuration + 0.5f,
                targetIsStyleName: true);
            if (stateDisplay != null && GodotObject.IsInstanceValid(stateDisplay))
                SnapPowerIconsImmediate(stateDisplay);

            // Let Control layout finalize so CaptureDeathBannerAnchor() grabs the exact nameplate rect & font.
            for (int i = 0; i < 2; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            SnapCreatureHudImmediate(bossNode);
            SnapCreatureHudImmediate(playerNode);

            (Vector2 anchorCheck, _, _) = nameplateCtrl.CaptureDeathBannerAnchor();
            Assert(anchorCheck != Vector2.Zero, "CaptureDeathBannerAnchor() returned Vector2.Zero.");

            // Hide Boss intents & drop displayed HP bar to 0 on lethal blow (matching live StartDeathAnim timing).
            if (bossNode.IntentContainer is { } intentContainer && GodotObject.IsInstanceValid(intentContainer))
                intentContainer.Visible = false;
#if STS2_V113_1
            beast.Creature.LoseHpInternal(beast.Creature.CurrentHp);
#else
            beast.Creature.LoseHpInternal(beast.Creature.CurrentHp, ValueProp.Unblockable);
#endif
            if (stateDisplay != null && GodotObject.IsInstanceValid(stateDisplay)
                && AccessTools.Field(typeof(NCreatureStateDisplay), "_healthBar")?.GetValue(stateDisplay) is NHealthBar bossHpBar
                && GodotObject.IsInstanceValid(bossHpBar))
            {
                bossHpBar.RefreshValues();
            }

            // Settle initial Realism world state cleanly at t = 0.000s.
            bg.SetDeterministicTime(0f);
            bg._Process(1.2);
            NRealismBeastTheatreProps.Find(beast.Creature)?.SetDeterministicTime(0f);
            Assert(bg.RealismTheatreStage.IsMounted && bg.RealismTheatreStage.IsActive,
                $"Expected active mounted NRealismTheatreStage before death, got mounted={bg.RealismTheatreStage.IsMounted}, active={bg.RealismTheatreStage.IsActive}");

            SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

            // Trigger Spine "die" animation on track 0 before starting deterministic death controller.
            using (Variant _die = animState.Call("set_animation", "die", false, 0)) { }

            // Verify Standard mode (8-form showcase render) AND desktop Low-Perf mode (8-form streaming flashback below).
            bool? prevDeathForce = ThingsPerfProfile.ForceLowPerfForProbe;
            try
            {
                ThingsPerfProfile.ForceLowPerfForProbe = false;
                bg._Process(0.0);

                var deathCtrl = NImaginationDeathController.Start(
                    bossNode,
                    bg,
                    vfxContainer,
                    ImaginationCorridorStyleSpec.RealismStyleId,
                    visitedHistory: null,
                    fastMode: false,
                    deterministicMode: true);
                Assert(deathCtrl.Sequence.Count == 8 && deathCtrl.BeatDurations.Count == 7,
                    $"Unexpected Standard death sequence shape: seq={deathCtrl.Sequence.Count}, beats={deathCtrl.BeatDurations.Count}");

                var manifest = new List<object>(totalFrames);
                NImaginationDeathBackHaloVfx? backHaloNode = bossNode.GetChildren().OfType<NImaginationDeathBackHaloVfx>().FirstOrDefault()
                    ?? bossNode.Visuals?.GetChildren().OfType<NImaginationDeathBackHaloVfx>().FirstOrDefault();
                NImaginationDeathVfx? fgVfxNode = vfxContainer.GetChildren().OfType<NImaginationDeathVfx>().FirstOrDefault();
                int peakBackIcalls = 0;
                int peakFgIcalls = 0;
                int peakTotalIcalls = 0;
                int peakTotalFrame = -1;
                int act3PeakBackIcalls = 0;
                long sumTotalIcalls = 0;
                for (int i = 0; i < totalFrames; i++)
                {
                    float t = i * dt;

                    // 1. Fade Boss %HealthBar cleanly (0.18s..0.55s) while the floating death title banner stays bright.
                    if (stateDisplay != null && GodotObject.IsInstanceValid(stateDisplay))
                    {
                        float bossHudAlpha = 1.0f - SmoothStep01(0.18f, 0.55f, t);
                        stateDisplay.Visible = bossHudAlpha > 0.001f;
                        stateDisplay.Modulate = new Color(1f, 1f, 1f, bossHudAlpha);
                    }

                    // 2. Step deterministic death controller (scrubs Spine "die", shader morph/dissolve, back halo & VFX).
                    deathCtrl.StepDeterministic(t);
                    if (t < NImaginationDeathController.HitstopEndSec)
                        NRealismBeastTheatreProps.Find(beast.Creature)?.SetDeterministicTime(t);

                    // 3. Advance corridor background & active wave wipes deterministically.
                    bg.SetDeterministicTime(t);
                    bg._Process(i == 0 ? 0.0 : dt);
                    if (bg.AsciiCrtOverlay is { } crt && GodotObject.IsInstanceValid(crt))
                    {
                        crt.SetDeterministicTime(t);
                        crt.ZIndex = -2;
                    }
                    if (bg.AsciiCrtLowPerfFrameOverlay is { } crtLow && GodotObject.IsInstanceValid(crtLow))
                    {
                        crtLow.SetDeterministicTime(t);
                        crtLow.ZIndex = -2;
                    }

                    // 4. Flush frame & enforce live-combat CRT Z-index (-2: above VFX -3, below title banner -1).
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    if (bg.AsciiCrtOverlay is { } crtAfter && GodotObject.IsInstanceValid(crtAfter))
                        crtAfter.ZIndex = -2;
                    if (bg.AsciiCrtLowPerfFrameOverlay is { } crtLowAfter && GodotObject.IsInstanceValid(crtLowAfter))
                        crtLowAfter.ZIndex = -2;
                    RenderingServer.ForceDraw(false);
                    int backIcalls = backHaloNode != null && GodotObject.IsInstanceValid(backHaloNode) ? backHaloNode.LastDrawIcalls : 0;
                    int fgIcalls = fgVfxNode != null && GodotObject.IsInstanceValid(fgVfxNode) ? fgVfxNode.LastDrawIcalls : 0;
                    int totalIcalls = backIcalls + fgIcalls;
                    if (backIcalls > peakBackIcalls) peakBackIcalls = backIcalls;
                    if (fgIcalls > peakFgIcalls) peakFgIcalls = fgIcalls;
                    if (totalIcalls > peakTotalIcalls) { peakTotalIcalls = totalIcalls; peakTotalFrame = i; }
                    if (t >= 2.52f && t <= 3.00f && backIcalls > act3PeakBackIcalls) act3PeakBackIcalls = backIcalls;
                    sumTotalIcalls += totalIcalls;

                    // 5. Capture frame (960x540 Lanczos sequence + native 1920x1080 keyframes).
                    using var fullImg = viewport.GetTexture().GetImage();
                    if (keyframeFiles.TryGetValue(i, out string? keyFile))
                        fullImg.SavePng(Path.Combine(output, keyFile));

                    using var scaled = (Image)fullImg.Duplicate();
                    scaled.Resize(960, 540, Image.Interpolation.Lanczos);
                    string frameFile = $"frame_{i:D3}.png";
                    scaled.SavePng(Path.Combine(output, frameFile));

                    int act = t < NImaginationDeathController.HitstopEndSec
                        ? 1
                        : (t < NImaginationDeathController.FlashbackEndSec
                            ? 2
                            : (t < NImaginationDeathController.ClimaxEndSec ? 3 : 4));
                    int beat = deathCtrl.CurrentBeatIndex;
                    string styleId = act >= 3
                        ? ImaginationCorridorStyleSpec.StarryNightStyleId
                        : deathCtrl.Sequence[Math.Clamp(beat, 0, deathCtrl.Sequence.Count - 1)];

                    manifest.Add(new
                    {
                        index = i,
                        file = frameFile,
                        t = MathF.Round(t, 4),
                        beat,
                        style_id = styleId,
                        act,
                    });
                }

                File.WriteAllText(Path.Combine(output, "frames.json"),
                    JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));

                deathCtrl.FinishAndCleanup(snapBackgroundToCalm: true);
                Assert(deathCtrl.IsFinished, "Expected NImaginationDeathController.IsFinished after FinishAndCleanup.");
                Assert(deathCtrl.CompletionTask.IsCompletedSuccessfully,
                    "Expected IDeathDelayer CompletionTask to complete after FinishAndCleanup.");
                Assert(!bg.VanGoghSkyActive && MathF.Abs(bg.VanGoghSkyProgress) < 0.01f,
                    $"Expected calm daylight background after FinishAndCleanup, got active={bg.VanGoghSkyActive} prog={bg.VanGoghSkyProgress:F3}");

                // Also verify desktop Low-Perf preserves the full 8-form (7-beat) streaming flashback & VRAM eviction!
                ThingsPerfProfile.ForceLowPerfForProbe = true;
                bg.SetImaginationStyleProgress(ImaginationCorridorStyleSpec.Realism, true, 1.0f, surge: 0f, instant: true);
                bg._Process(0.0);
                using (Variant _dieLow = animState.Call("set_animation", "die", false, 0)) { }
                var lowPerfDeathCtrl = NImaginationDeathController.Start(
                    bossNode,
                    bg,
                    vfxContainer,
                    ImaginationCorridorStyleSpec.RealismStyleId,
                    visitedHistory: null,
                    fastMode: false,
                    deterministicMode: true);
                if (!ThingsPerfProfile.IsMobileHardware())
                {
                    Assert(lowPerfDeathCtrl.Sequence.Count == 8 && lowPerfDeathCtrl.BeatDurations.Count == 7,
                        $"Desktop Low-Perf must preserve full 8-form death flashback: seq={lowPerfDeathCtrl.Sequence.Count}, beats={lowPerfDeathCtrl.BeatDurations.Count}");
                }
                else
                {
                    Assert(lowPerfDeathCtrl.Sequence.Count >= 2 && lowPerfDeathCtrl.BeatDurations.Count == lowPerfDeathCtrl.Sequence.Count - 1,
                        $"Mobile Low-Perf death flashback shape mismatch: seq={lowPerfDeathCtrl.Sequence.Count}, beats={lowPerfDeathCtrl.BeatDurations.Count}");
                }
                foreach (float sampleT in new[] { 0.35f, 1.10f, 2.40f })
                {
                    lowPerfDeathCtrl.StepDeterministic(sampleT);
                    bg.SetDeterministicTime(sampleT);
                    bg._Process(0.05);
                }
                lowPerfDeathCtrl.FinishAndCleanup(snapBackgroundToCalm: true);
                Assert(lowPerfDeathCtrl.IsFinished && lowPerfDeathCtrl.CompletionTask.IsCompletedSuccessfully,
                    "Expected low-perf NImaginationDeathController to complete cleanly after FinishAndCleanup.");
                if (GodotObject.IsInstanceValid(lowPerfDeathCtrl))
                {
                    lowPerfDeathCtrl.GetParent()?.RemoveChild(lowPerfDeathCtrl);
                    lowPerfDeathCtrl.QueueFree();
                }

                double avgTotalIcalls = totalFrames > 0 ? sumTotalIcalls / (double)totalFrames : 0.0;
                GD.Print($"DEATH_PERF_ICALLS peak_total={peakTotalIcalls} (frame={peakTotalFrame}, t={peakTotalFrame * dt:F2}s) peak_back={peakBackIcalls} peak_fg={peakFgIcalls} act3_back={act3PeakBackIcalls} avg_total={avgTotalIcalls:F1}");
                GD.Print($"DEATH_PREVIEW_OK frames={totalFrames} out={output}");
                GD.Print($"ImaginationBeast death flashback showcase render: PASS ({totalFrames} frames @ dt={dt:F3}s -> {output})");
            }
            finally
            {
                ThingsPerfProfile.ForceLowPerfForProbe = prevDeathForce;
            }
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            nodes.Clear();
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
