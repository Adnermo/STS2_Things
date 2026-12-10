// Native headless gameplay regression, Spine timing parity & live Journey Gothic Corridor 1080p preview /
// 20 FPS GIF renderer for 越框肖像画与静物陪框 (Unframed Portrait & Still-Life):
// ThingsUnframedPortraitEncounter + ThingsUnframedPortrait + ThingsStillLifeFrame.
using System.Reflection;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Acts;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Hooks;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private const string UnframedPortraitVisualsScenePath = "res://scenes/creature_visuals/unframed_portrait.tscn";
    private const string StillLifeFrameVisualsScenePath = "res://scenes/creature_visuals/still_life_frame.tscn";
    private const string UnframedPortraitEncounterScenePath = "res://scenes/encounters/things_unframed_portrait_encounter.tscn";
    private const string UnframedPortraitBackgroundScenePath = "res://scenes/backgrounds/things_unframed_portrait_encounter/things_unframed_portrait_encounter_background.tscn";
    private const string UnframedPortraitBgLayerAPath = "res://scenes/backgrounds/things_unframed_portrait_encounter/layers/things_unframed_portrait_encounter_bg_00_a.tscn";
    private const string UnframedPortraitFgLayerPath = "res://scenes/backgrounds/things_unframed_portrait_encounter/layers/things_unframed_portrait_encounter_fg_a.tscn";
    private const string CanvasRetreatAtlasSpritePath = "res://images/atlases/power_atlas.sprites/things_canvas_retreat_power.tres";
    private const string CompositionAnchorAtlasSpritePath = "res://images/atlases/power_atlas.sprites/things_composition_anchor_power.tres";

    private static readonly string[] UnframedPortraitBgLayerPaths =
    [
        "res://scenes/backgrounds/things_unframed_portrait_encounter/layers/things_unframed_portrait_encounter_bg_00_a.tscn",
        "res://scenes/backgrounds/things_unframed_portrait_encounter/layers/things_unframed_portrait_encounter_bg_00_b.tscn",
        "res://scenes/backgrounds/things_unframed_portrait_encounter/layers/things_unframed_portrait_encounter_bg_00_c.tscn",
    ];

    private static readonly string[] PortraitRequiredSpineClips =
    [
        "idle_loop",
        "idle_framed",
        "retreat",
        "emerge_attack",
        "emerge_stagger",
        "attack",
        "slash_double",
        "hurt",
        "hurt_framed",
        "die",
        "cast",
        "power_up",
        "summon",
        "revive",
    ];

    private static readonly string[] StillLifeRequiredSpineClips =
    [
        "idle_loop",
        "cast",
        "attack",
        "hurt",
        "die",
        "power_up",
        "summon",
        "revive",
    ];

    private static readonly FieldInfo PortraitIsInsideFrameField =
        typeof(ThingsUnframedPortrait).GetField("_isInsideFrame", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo PortraitGrantedIntangibleField =
        typeof(ThingsUnframedPortrait).GetField("_grantedIntangibleWhileFramed", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly MethodInfo CanvasRetreatRefreshDisplayMethod =
        typeof(ThingsCanvasRetreatPower).GetMethod("RefreshDisplay", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly MethodInfo CanvasRetreatResetCounterMethod =
        typeof(ThingsCanvasRetreatPower).GetMethod("ResetTurnCounter", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static Creature? UnframedTimedAttacker;
    private static Creature? UnframedTimedBlockTarget;
    private static Node2D? UnframedTimedSprite;
    private static int UnframedAttackCommands;
    private static readonly List<(string clip, float time)> UnframedHitEvents = [];
    private static readonly List<(string power, string clip, float time)> UnframedPowerEvents = [];
    private static readonly List<(decimal amount, string clip, float time)> UnframedBlockEvents = [];

    private static string UnframedPortraitOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--unframed-portrait-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/unframed-portrait-verify", subdir);
    }

    private static void SetPortraitFramedFlags(ThingsUnframedPortrait portrait, bool isInsideFrame, bool grantedIntangibleWhileFramed)
    {
        PortraitIsInsideFrameField.SetValue(portrait, isInsideFrame);
        PortraitGrantedIntangibleField.SetValue(portrait, grantedIntangibleWhileFramed);
    }

    private static void RefreshCanvasRetreatDisplay(ThingsCanvasRetreatPower? power)
    {
        if (power != null)
            CanvasRetreatRefreshDisplayMethod.Invoke(power, null);
    }

    private static void ResetCanvasRetreatCounter(ThingsCanvasRetreatPower? power, int? newThreshold = null)
    {
        if (power != null)
            CanvasRetreatResetCounterMethod.Invoke(power, [newThreshold]);
    }

    private static bool UnframedPortraitCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not (ThingsUnframedPortrait or ThingsStillLifeFrame) && !__instance.IsPlayer)
            return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static void RecordUnframedAttack(AttackCommand __instance)
    {
        if (__instance.Attacker == null || !ReferenceEquals(__instance.Attacker, UnframedTimedAttacker))
            return;

        UnframedAttackCommands++;
        __instance.BeforeDamage(() =>
        {
            if (UnframedTimedSprite == null || !GodotObject.IsInstanceValid(UnframedTimedSprite))
                return Task.CompletedTask;

            var animState = new MegaSprite(UnframedTimedSprite).GetAnimationState();
            using var track = animState.GetCurrent(0);
            if (track != null)
            {
                UnframedHitEvents.Add((track.GetAnimationName(), track.GetTrackTime()));
            }
            return Task.CompletedTask;
        });
    }

    private static void RecordUnframedPower(PowerModel __instance)
    {
        if (__instance is not (IntangiblePower or VulnerablePower or StrengthPower or WeakPower or FrailPower))
            return;
        if (UnframedTimedSprite == null || !GodotObject.IsInstanceValid(UnframedTimedSprite))
            return;

        var animState = new MegaSprite(UnframedTimedSprite).GetAnimationState();
        using var track = animState.GetCurrent(0);
        if (track != null)
        {
            UnframedPowerEvents.Add((__instance.GetType().Name, track.GetAnimationName(), track.GetTrackTime()));
        }
    }

    private static void RecordUnframedBlock(Creature creature, decimal amount)
    {
        if (UnframedTimedBlockTarget == null || !ReferenceEquals(creature, UnframedTimedBlockTarget))
            return;
        if (UnframedTimedSprite == null || !GodotObject.IsInstanceValid(UnframedTimedSprite))
            return;

        var animState = new MegaSprite(UnframedTimedSprite).GetAnimationState();
        using var track = animState.GetCurrent(0);
        if (track != null)
        {
            UnframedBlockEvents.Add((amount, track.GetAnimationName(), track.GetTrackTime()));
        }
    }

    private static void AssertUnframedClipCompleted(Node2D sprite, string clip, string expectedIdle, string label)
    {
        using var finished = new MegaSprite(sprite).GetAnimationState().GetCurrent(0);
        Assert(finished == null ||
               finished.GetAnimationName() == expectedIdle ||
               (finished.GetAnimationName() == clip && finished.GetTrackTime() >= finished.GetAnimationEnd() - 0.002f),
            $"{label}: animation '{finished?.GetAnimationName()}' stopped early at {finished?.GetTrackTime():F3}/{finished?.GetAnimationEnd():F3} (expected '{expectedIdle}' or completed '{clip}')");
    }

    private static (CombatState state, ThingsStillLifeFrame stillLife, ThingsUnframedPortrait portrait) BuildUnframedPortraitScenario(
        int playerCount,
        int ascension = 0,
        string seed = "unframed-portrait-probe",
        bool mixedCharacters = false)
    {
        var players = Enumerable.Range(1, playerCount)
            .Select(i => !mixedCharacters
                ? Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)
                : i switch
                {
                    2 => Player.CreateForNewRun<Silent>(UnlockState.all, (ulong)i),
                    3 => Player.CreateForNewRun<Regent>(UnlockState.all, (ulong)i),
                    4 => Player.CreateForNewRun<Defect>(UnlockState.all, (ulong)i),
                    _ => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i),
                })
            .ToArray();

        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);

        var mutableEnc = (ThingsUnframedPortraitEncounter)ModelDb.Encounter<ThingsUnframedPortraitEncounter>().ToMutable();
        mutableEnc.GenerateMonstersWithSlots(run);
        var room = new CombatRoom(mutableEnc, run);
        run.PushRoom(room);

        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(10000);
            player.Creature.SetCurrentHpInternal(10000);
        }

        ThingsStillLifeFrame? stillLife = null;
        ThingsUnframedPortrait? portrait = null;
        foreach (var (monster, slot) in mutableEnc.MonstersWithSlots)
        {
            var creature = room.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
            room.CombatState.AddCreature(creature);
            if (slot == ThingsUnframedPortraitEncounter.StillLifeSlot)
                stillLife = (ThingsStillLifeFrame)monster;
            else if (slot == ThingsUnframedPortraitEncounter.PortraitSlot)
                portrait = (ThingsUnframedPortrait)monster;
        }

        Assert(stillLife != null && portrait != null, "ThingsUnframedPortraitEncounter must spawn both still_life and portrait");
        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, stillLife!, portrait!);
    }

    private static async Task StartUnframedPortraitCombatAsync(
        CombatState state,
        ThingsStillLifeFrame stillLife,
        ThingsUnframedPortrait portrait)
    {
        MonsterModel[] ordered = [stillLife, portrait];
        foreach (MonsterModel monster in ordered)
        {
            await monster.BeforeCombatStart();
            await monster.AfterAddedToRoom();
            monster.SetUpForCombat();
            monster.Creature.OnSideSwitch();
            monster.RollMove(state.PlayerCreatures);
        }

        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
    }

    private static async Task StepUnframedPortraitEnemyTurnAsync(
        CombatState state,
        IReadOnlyList<MonsterModel> monsters,
        Action<MonsterModel>? afterMonsterTurn = null,
        Action<MonsterModel>? beforeMonsterTurn = null)
    {
        // End player turn -> Start enemy turn (mirrors vanilla CombatManager ordering)
        await Hook.BeforeSideTurnEnd(state, CombatSide.Player, state.PlayerCreatures);
        await Hook.AfterSideTurnEnd(state, CombatSide.Player, state.PlayerCreatures);

        state.CurrentSide = CombatSide.Enemy;
        Creature[] livingStart = state.Enemies.Where(e => e.IsAlive).ToArray();
        foreach (Creature e in livingStart)
            e.BeforeTurnStart(CombatSide.Enemy);
        await Hook.BeforeSideTurnStart(state, CombatSide.Enemy, livingStart);

        foreach (Creature e in livingStart)
        {
            if (!e.IsAlive)
                continue;
            await e.AfterTurnStart(CombatSide.Enemy);
            await Hook.AfterBlockCleared(state, e);
        }

        await Hook.AfterSideTurnStart(state, CombatSide.Enemy, livingStart);

        foreach (MonsterModel monster in monsters)
        {
            if (!monster.Creature.IsAlive)
                continue;
            beforeMonsterTurn?.Invoke(monster);
            await monster.Creature.TakeTurn();
            afterMonsterTurn?.Invoke(monster);
        }

        Creature[] livingEnd = state.Enemies.Where(e => e.IsAlive).ToArray();
        await Hook.BeforeSideTurnEnd(state, CombatSide.Enemy, livingEnd);
        await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, livingEnd);

        foreach (MonsterModel monster in monsters)
        {
            if (!monster.Creature.IsAlive)
                continue;
            monster.Creature.OnSideSwitch();
            monster.RollMove(state.PlayerCreatures);
        }

        state.RoundNumber++;
        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        foreach (Creature p in state.PlayerCreatures)
        {
            if (!p.IsAlive)
                continue;
            await p.AfterTurnStart(CombatSide.Player);
            await Hook.AfterBlockCleared(state, p);
        }
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
    }

    private static void PatchUnframedPortraitProbeHarmony(Harmony harmony, bool includeTimingHooks)
    {
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(UnframedPortraitCreatureNode)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCreature), nameof(NCreature.RefreshIntents)) is { } refreshIntents)
            harmony.Patch(refreshIntents, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onPowerFlashed)
            harmony.Patch(onPowerFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));

        if (includeTimingHooks)
        {
            harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.Wait), [typeof(float), typeof(CancellationToken), typeof(bool)]),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionWait)));
            harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.CustomScaledWait)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionScaledWait)));
            harmony.Patch(AccessTools.Method(typeof(AttackCommand), nameof(AttackCommand.Execute)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordUnframedAttack)));
            harmony.Patch(AccessTools.Method(typeof(PowerModel), nameof(PowerModel.ApplyInternal)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordUnframedPower)));
            harmony.Patch(AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.GainBlock),
                [typeof(Creature), typeof(decimal), typeof(ValueProp), typeof(CardPlay), typeof(bool)]),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordUnframedBlock)));
        }
    }

    private async Task VerifyUnframedPortraitActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = UnframedPortraitOutput(root, "actions");
        Directory.CreateDirectory(output);

        var checks = new List<string>();
        void Check(bool cond, string msg)
        {
            Assert(cond, msg);
            checks.Add("OK: " + msg);
        }

        LocManager.Initialize();
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var spineStatus = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Check(spineStatus is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded,
            $"Suite 0: Spine GDExtension loaded ({spineStatus})");

        var portraitEvents = new List<string>();
        var stillLifeEvents = new List<string>();

        // =========================================================================
        // SUITE 0 — Catalog, Pool, Config, Icons, Localization, Scenes & Spine Clips
        // =========================================================================
        {
            var encounter = ModelDb.Encounter<ThingsUnframedPortraitEncounter>();
            var portraitModel = ModelDb.Monster<ThingsUnframedPortrait>();
            var stillLifeModel = ModelDb.Monster<ThingsStillLifeFrame>();

            Check(encounter.RoomType == RoomType.Monster && !encounter.IsWeak && encounter.HasScene,
                "Suite 0: ThingsUnframedPortraitEncounter is a non-weak Regular Monster encounter with custom scene");
            Check(encounter.Slots.SequenceEqual([ThingsUnframedPortraitEncounter.StillLifeSlot, ThingsUnframedPortraitEncounter.PortraitSlot]),
                $"Suite 0: Slots match [still_life, portrait] (got [{string.Join(", ", encounter.Slots)}])");

            MonsterModel[] possibleMonsters = encounter.AllPossibleMonsters.ToArray();
            Check(possibleMonsters.Length == 2 &&
                  possibleMonsters.Any(m => m is ThingsStillLifeFrame) &&
                  possibleMonsters.Any(m => m is ThingsUnframedPortrait),
                "Suite 0: AllPossibleMonsters contains ThingsStillLifeFrame and ThingsUnframedPortrait");

            IReadOnlyList<EncounterModel> corridorRegular = ThingsJourney.AllCorridorRegularEncounters;
            Check(corridorRegular.Count >= 7 && corridorRegular.Any(e => e.Id == encounter.Id),
                $"Suite 0: Registered in ThingsJourney.AllCorridorRegularEncounters (count={corridorRegular.Count})");
            Check(!ModelDb.Act<Glory>().AllEncounters.Any(e => e is ThingsUnframedPortraitEncounter),
                "Suite 0: ThingsUnframedPortraitEncounter does NOT pollute vanilla Glory act pool");

            Check(EncounterSelectionPolicy.EnabledKey(encounter) == ThingsModConfig.EncounterUnframedPortraitEnabled &&
                  EncounterSelectionPolicy.WeightKey(encounter) == ThingsModConfig.EncounterUnframedPortraitWeightPercent &&
                  EncounterSelectionPolicy.StatKey(encounter) == ThingsModConfig.EncounterUnframedPortraitStatPercent,
                "Suite 0: EncounterSelectionPolicy Enabled/Weight/Stat config keys resolve cleanly");

            var retreatPower = ModelDb.Power<ThingsCanvasRetreatPower>();
            var anchorPower = ModelDb.Power<ThingsCompositionAnchorPower>();
            (PowerModel power, string atlasPath, string[] ownerAssets, string ownerName)[] powerSpecs =
            [
                (retreatPower, CanvasRetreatAtlasSpritePath, portraitModel.AssetPaths.ToArray(), nameof(ThingsUnframedPortrait)),
                (anchorPower, CompositionAnchorAtlasSpritePath, stillLifeModel.AssetPaths.ToArray(), nameof(ThingsStillLifeFrame)),
            ];
            foreach (var (power, atlasPath, ownerAssets, ownerName) in powerSpecs)
            {
                Check(ResourceLoader.Exists(power.PackedIconPath),
                    $"Suite 0: {power.GetType().Name} PackedIconPath exists ({power.PackedIconPath})");
                Check(ResourceLoader.Exists(power.ResolvedBigIconPath),
                    $"Suite 0: {power.GetType().Name} ResolvedBigIconPath exists ({power.ResolvedBigIconPath})");
                Check(power.Icon != null,
                    $"Suite 0: {power.GetType().Name} HUD Icon texture loads non-null");
                Check(ResourceLoader.Exists(atlasPath) && GD.Load<Texture2D>(atlasPath) != null,
                    $"Suite 0: {power.GetType().Name} power_atlas sprite .tres loads non-null ({atlasPath})");
                Check(ownerAssets.Contains(power.ResolvedBigIconPath),
                    $"Suite 0: {ownerName}.AssetPaths preloads {power.GetType().Name} big icon");
            }

            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);
                string eTitle = encounter.Title.GetFormattedText();
                string pTitle = portraitModel.Title.GetFormattedText();
                string sTitle = stillLifeModel.Title.GetFormattedText();
                Check(!string.IsNullOrWhiteSpace(eTitle) && !eTitle.Contains("THINGS_"),
                    $"Suite 0: Encounter title localized ({lang}): {eTitle}");
                Check(!string.IsNullOrWhiteSpace(pTitle) && !pTitle.Contains("THINGS_"),
                    $"Suite 0: Portrait monster title localized ({lang}): {pTitle}");
                Check(!string.IsNullOrWhiteSpace(sTitle) && !sTitle.Contains("THINGS_"),
                    $"Suite 0: Still-Life monster title localized ({lang}): {sTitle}");

                foreach (PowerModel power in new PowerModel[] { retreatPower, anchorPower })
                {
                    string powTitle = power.Title.GetFormattedText();
                    string powDesc = new LocString("powers", $"{power.Id.Entry}.description").GetFormattedText();
                    Check(!string.IsNullOrWhiteSpace(powTitle) && !powTitle.Contains("THINGS_"),
                        $"Suite 0: {power.GetType().Name} title localized ({lang}): {powTitle}");
                    Check(!string.IsNullOrWhiteSpace(powDesc) && !powDesc.Contains("THINGS_"),
                        $"Suite 0: {power.GetType().Name} description localized ({lang})");
                }

                string framedDesc = new LocString("powers", "THINGS_CANVAS_RETREAT_POWER.framedDescription").GetFormattedText();
                Check(!string.IsNullOrWhiteSpace(framedDesc) && !framedDesc.Contains("THINGS_"),
                    $"Suite 0: ThingsCanvasRetreatPower framedDescription localized ({lang})");
            }
            LocManager.Instance.SetLanguage("zhs");

            // Corridor background scene & layers
            Check(ResourceLoader.Exists(UnframedPortraitBackgroundScenePath),
                $"Suite 0: Background scene exists ({UnframedPortraitBackgroundScenePath})");
            {
                Node bgInst = GD.Load<PackedScene>(UnframedPortraitBackgroundScenePath)!.Instantiate();
                try
                {
                    Check(bgInst is NJourneyCorridorBackground,
                        $"Suite 0: Background instantiates NJourneyCorridorBackground (got {bgInst.GetType().Name})");
                }
                finally
                {
                    bgInst.Free();
                }
            }
            foreach (string layerPath in UnframedPortraitBgLayerPaths.Append(UnframedPortraitFgLayerPath))
            {
                Check(ResourceLoader.Exists(layerPath), $"Suite 0: Background layer exists ({layerPath})");
                Node layerInst = GD.Load<PackedScene>(layerPath)!.Instantiate();
                try
                {
                    Check(layerInst != null, $"Suite 0: Background layer instantiates ({layerPath})");
                }
                finally
                {
                    layerInst.Free();
                }
            }
            {
                var bgAssets = new BackgroundAssets("things_unframed_portrait_encounter", new Rng(1u));
                Check(bgAssets.BackgroundScenePath == UnframedPortraitBackgroundScenePath &&
                      bgAssets.BgLayers.Count > 0 &&
                      !string.IsNullOrWhiteSpace(bgAssets.FgLayer),
                    $"Suite 0: BackgroundAssets resolves background + {bgAssets.BgLayers.Count} bg layer(s) + fg layer");
            }

            // Encounter layout scene
            Check(ResourceLoader.Exists(UnframedPortraitEncounterScenePath),
                $"Suite 0: Encounter scene exists ({UnframedPortraitEncounterScenePath})");
            {
                Node encInst = GD.Load<PackedScene>(UnframedPortraitEncounterScenePath)!.Instantiate();
                try
                {
                    foreach (string slot in encounter.Slots)
                    {
                        Marker2D? marker = encInst.GetNodeOrNull<Marker2D>(slot);
                        Check(marker != null, $"Suite 0: Encounter scene exposes Marker2D '{slot}'");
                    }
                }
                finally
                {
                    encInst.Free();
                }
            }

            // Creature visuals & Spine clip/event contracts for both Portrait (14 clips) & Still-Life (8 clips)
            void VerifySpineVisuals(
                string slug,
                string scenePath,
                string[] requiredClips,
                (string clip, float minDuration)[] minDurations,
                List<string> eventNamesOut)
            {
                Check(ResourceLoader.Exists(scenePath), $"Suite 0: Creature visuals scene exists ({scenePath})");
                Node visInst = GD.Load<PackedScene>(scenePath)!.Instantiate();
                try
                {
                    Check(visInst is NThingsSpineCreatureVisuals,
                        $"Suite 0: {slug}.tscn uses NThingsSpineCreatureVisuals (got {visInst.GetType().Name})");
                    Node? spineNode = visInst.GetNodeOrNull("Visuals");
                    Check(spineNode != null && spineNode.GetClass() == "SpineSprite",
                        $"Suite 0: {slug}.tscn has SpineSprite 'Visuals'");
                    GodotObject? skelData = spineNode!.Get("skeleton_data_res").AsGodotObject();
                    Check(skelData != null, $"Suite 0: {slug}.tscn skeleton_data_res loaded");

                    foreach (string clip in requiredClips)
                    {
                        GodotObject? anim = skelData!.Call("find_animation", clip).AsGodotObject();
                        Check(anim != null, $"Suite 0: {slug} Spine skeleton exposes animation clip '{clip}'");
                        if (anim != null && anim.HasMethod("get_duration"))
                        {
                            float dur = anim.Call("get_duration").AsSingle();
                            Check(dur > 0f, $"Suite 0: {slug} clip '{clip}' has positive duration ({dur:F3}s)");
                            foreach (var (targetClip, minDur) in minDurations)
                            {
                                if (clip == targetClip)
                                {
                                    Check(dur >= minDur - 0.005f,
                                        $"Suite 0: {slug} clip '{clip}' duration {dur:F3}s >= contact moment {minDur:F3}s");
                                }
                            }
                        }
                    }
                }
                finally
                {
                    visInst.Free();
                }

                // Inspect raw .spjson when present in workspace for animation & event definitions
                string spjsonDiskPath = Path.Combine(root, "STS2_Things", "animations", "monsters", slug, $"{slug}.spjson");
                if (File.Exists(spjsonDiskPath))
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(spjsonDiskPath));
                    JsonElement rootElem = doc.RootElement;
                    Check(rootElem.TryGetProperty("animations", out JsonElement animsElem) &&
                          animsElem.ValueKind == JsonValueKind.Object,
                        $"Suite 0: {slug}.spjson contains valid 'animations' object");
                    foreach (string clip in requiredClips)
                    {
                        Check(animsElem.TryGetProperty(clip, out _),
                            $"Suite 0: {slug}.spjson defines animation '{clip}'");
                    }
                    if (rootElem.TryGetProperty("events", out JsonElement eventsElem))
                    {
                        Check(eventsElem.ValueKind == JsonValueKind.Object,
                            $"Suite 0: {slug}.spjson 'events' block is a valid JSON object");
                        foreach (JsonProperty prop in eventsElem.EnumerateObject())
                            eventNamesOut.Add(prop.Name);
                    }
                }
            }

            VerifySpineVisuals(
                "unframed_portrait",
                UnframedPortraitVisualsScenePath,
                PortraitRequiredSpineClips,
                [
                    ("attack", ThingsUnframedPortrait.AttackContact),
                    ("slash_double", ThingsUnframedPortrait.DoubleHit1),
                    ("retreat", ThingsUnframedPortrait.RetreatSnapMoment),
                    ("emerge_attack", ThingsUnframedPortrait.EmergeAttackContact),
                    ("emerge_stagger", ThingsUnframedPortrait.EmergeStaggerSnap),
                ],
                portraitEvents);

            VerifySpineVisuals(
                "still_life_frame",
                StillLifeFrameVisualsScenePath,
                StillLifeRequiredSpineClips,
                [
                    ("attack", ThingsStillLifeFrame.AttackContact),
                    ("cast", ThingsStillLifeFrame.CastContact),
                ],
                stillLifeEvents);
        }
        GD.Print("[UnframedPortrait] Suite 0 (Catalog, Pool, Config, Icons, Scenes & Spine Clips): PASS");

        // =========================================================================
        // SUITE 1 — Solo A0 & A9+ Mechanics (Paths A, B, C & Still-Life Cycle)
        // =========================================================================
        {
            var harmony1 = new Harmony("ThingsUnframedPortrait.Suite1");
            PatchUnframedPortraitProbeHarmony(harmony1, includeTimingHooks: false);
            try
            {
                foreach (int ascension in new[] { 0, 9 })
                {
                    bool tough = ascension >= 7;
                    bool deadly = ascension >= 9;

                    int pMinHp = tough ? 182 : 166;
                    int pMaxHp = tough ? 190 : 174;
                    int sMinHp = tough ? 62 : 56;
                    int sMaxHp = tough ? 66 : 60;

                    int expectedCleaveDmg = deadly ? 18 : 15;
                    int expectedDripDmg = deadly ? 8 : 7;
                    int expectedDripBlk = tough ? 9 : 7;
                    int expectedWithdrawDmg = deadly ? 13 : 11;
                    int expectedFrenzyDmg = deadly ? 12 : 10;
                    int expectedBreachDmg = deadly ? 26 : 22;

                    int expectedGlazeBlk = tough ? 13 : 10;
                    int expectedRottenDmg = deadly ? 10 : 8;
                    int expectedVarnishBlk = tough ? 9 : 7;
                    int expectedVarnishDmg = deadly ? 9 : 7;

                    // -------------------------------------------------------------
                    // Path A — Reactive Threshold Retreat during Player Turn
                    // -------------------------------------------------------------
                    {
                        var (state, stillLife, portrait) = BuildUnframedPortraitScenario(
                            playerCount: 1,
                            ascension: ascension,
                            seed: $"portrait-pathA-a{ascension}");
                        try
                        {
                            await StartUnframedPortraitCombatAsync(state, stillLife, portrait);
                            Player player = state.Players[0];
                            CardModel strike = player.PlayerCombatState!.AllCards.OfType<StrikeIronclad>().First();

                            Check(portrait.Creature.MaxHp >= pMinHp && portrait.Creature.MaxHp <= pMaxHp,
                                $"Suite 1A (A{ascension}): Portrait HP {portrait.Creature.MaxHp} in [{pMinHp}, {pMaxHp}]");
                            Check(stillLife.Creature.MaxHp >= sMinHp && stillLife.Creature.MaxHp <= sMaxHp,
                                $"Suite 1A (A{ascension}): Still-Life HP {stillLife.Creature.MaxHp} in [{sMinHp}, {sMaxHp}]");

                            var retreatPow = portrait.Creature.GetPower<ThingsCanvasRetreatPower>();
                            Check(retreatPow != null &&
                                  retreatPow.Amount == ThingsCanvasRetreatPower.BaseThreshold &&
                                  retreatPow.DisplayAmount == ThingsCanvasRetreatPower.BaseThreshold,
                                $"Suite 1A (A{ascension}): Portrait starts with ThingsCanvasRetreatPower (55, DisplayAmount={retreatPow?.DisplayAmount})");
                            Check(stillLife.Creature.GetPowerAmount<ThingsCompositionAnchorPower>() == 1,
                                $"Suite 1A (A{ascension}): Still-Life starts with ThingsCompositionAnchorPower (1)");
                            Check(!portrait.IsInsideFrame && !portrait.Creature.HasPower<IntangiblePower>(),
                                $"Suite 1A (A{ascension}): Portrait starts emerged without Intangible");
                            Check(stillLife.NextMove?.Id == ThingsStillLifeFrame.GildedGlazeMoveId &&
                                  portrait.NextMove?.Id == ThingsUnframedPortrait.PaletteCleaveMoveId,
                                $"Suite 1A (A{ascension}): Opening intents (stillLife={stillLife.NextMove?.Id}, portrait={portrait.NextMove?.Id})");

                            // Deal 30 unblocked HP loss -> DisplayAmount 55 -> 25, NOT framed, NO Intangible
                            int pHp0 = portrait.Creature.CurrentHp;
                            await DamageCmd.Attack(30m)
                                .FromCard(strike, null)
                                .Targeting(portrait.Creature)
                                .WithNoAttackerAnim()
                                .Execute(Choice);
                            Check(pHp0 - portrait.Creature.CurrentHp == 30 &&
                                  retreatPow!.DisplayAmount == 25 &&
                                  !portrait.IsInsideFrame &&
                                  !portrait.Creature.HasPower<IntangiblePower>() &&
                                  portrait.NextMove?.Id == ThingsUnframedPortrait.PaletteCleaveMoveId,
                                $"Suite 1A (A{ascension}): After 30 dmg -> DisplayAmount={retreatPow!.DisplayAmount} (25), emerged, no Intangible");

                            // Deal 25 more unblocked HP loss -> crosses 55 threshold -> immediate retreat + Intangible(1) + FRAME_BREACH
                            int pHp1 = portrait.Creature.CurrentHp;
                            await DamageCmd.Attack(25m)
                                .FromCard(strike, null)
                                .Targeting(portrait.Creature)
                                .WithNoAttackerAnim()
                                .Execute(Choice);
                            Check(pHp1 - portrait.Creature.CurrentHp == 25,
                                $"Suite 1A (A{ascension}): Threshold hit dealt 25 dmg (total 55)");
                            Check(portrait.IsInsideFrame &&
                                  portrait.Creature.GetPowerAmount<IntangiblePower>() == 1 &&
                                  retreatPow.DisplayAmount == 0 &&
                                  portrait.NextMove?.Id == ThingsUnframedPortrait.FrameBreachMoveId,
                                $"Suite 1A (A{ascension}): Retreated into frame with Intangible(1), DisplayAmount=0, intent=FRAME_BREACH");

                            // Massive 40 dmg powered attack during SAME Player Turn -> strictly capped to 1 by native Intangible!
                            int pHpFramed = portrait.Creature.CurrentHp;
                            await DamageCmd.Attack(40m)
                                .FromCard(strike, null)
                                .Targeting(portrait.Creature)
                                .WithNoAttackerAnim()
                                .Execute(Choice);
                            int cappedLoss = pHpFramed - portrait.Creature.CurrentHp;
                            Check(cappedLoss == 1,
                                $"Suite 1A (A{ascension}): 40-dmg powered attack vs framed Portrait capped to {cappedLoss} (expected 1)");

                            // Step Enemy Turn 1: Still-Life plays GILDED_GLAZE (+Block, +1 Str to Portrait),
                            // then Portrait executes FRAME_BREACH (base + 1 Str), bursts OUT & removes Intangible completely!
                            int playerHpBefore = player.Creature.CurrentHp;
                            int portraitDealt = 0;
                            await StepUnframedPortraitEnemyTurnAsync(state, [stillLife, portrait], acted =>
                            {
                                if (ReferenceEquals(acted, portrait))
                                    portraitDealt = playerHpBefore - player.Creature.CurrentHp;
                            });
                            int expectedBoostedBreach = expectedBreachDmg + ThingsStillLifeFrame.GildedGlazeStrength;
                            Check(portraitDealt == expectedBoostedBreach,
                                $"Suite 1A (A{ascension}): FRAME_BREACH dealt {portraitDealt} (expected {expectedBoostedBreach} = {expectedBreachDmg} + 1 Str from Gilded Glaze)");
                            Check(!portrait.IsInsideFrame &&
                                  !portrait.Creature.HasPower<IntangiblePower>() &&
                                  portrait.Creature.GetPowerAmount<IntangiblePower>() == 0,
                                $"Suite 1A (A{ascension}): Portrait emerged after FRAME_BREACH with Intangible completely removed (0)");
                            Check(portrait.Creature.GetPower<ThingsCanvasRetreatPower>()?.DisplayAmount == ThingsCanvasRetreatPower.BaseThreshold,
                                $"Suite 1A (A{ascension}): Next Player Turn reset Canvas Retreat DisplayAmount to 55");
                            Check(portrait.NextMove?.Id == ThingsUnframedPortrait.PaletteCleaveMoveId,
                                $"Suite 1A (A{ascension}): Post-FRAME_BREACH intent cycled back to PALETTE_CLEAVE");
                        }
                        finally
                        {
                            DeactivateSyntheticCombat();
                        }
                    }

                    // -------------------------------------------------------------
                    // Path B — Proactive Scripted Retreat on T3 (CANVAS_WITHDRAW) + Full Still-Life Cycle
                    // -------------------------------------------------------------
                    {
                        var (state, stillLife, portrait) = BuildUnframedPortraitScenario(
                            playerCount: 1,
                            ascension: ascension,
                            seed: $"portrait-pathB-a{ascension}");
                        try
                        {
                            await StartUnframedPortraitCombatAsync(state, stillLife, portrait);
                            Player player = state.Players[0];
                            CardModel strike = player.PlayerCombatState!.AllCards.OfType<StrikeIronclad>().First();

                            // Enemy T1: Still-Life GILDED_GLAZE (10/13 Block + 1 Str to Portrait) -> Portrait PALETTE_CLEAVE (15/18 + 1 Str, +1 Weak)
                            int hpStartT1 = player.Creature.CurrentHp;
                            int stillT1Dmg = 0;
                            int portT1Dmg = 0;
                            int hpAfterStillT1 = hpStartT1;
                            await StepUnframedPortraitEnemyTurnAsync(state, [stillLife, portrait], acted =>
                            {
                                if (ReferenceEquals(acted, stillLife))
                                {
                                    stillT1Dmg = hpStartT1 - player.Creature.CurrentHp;
                                    hpAfterStillT1 = player.Creature.CurrentHp;
                                }
                                else if (ReferenceEquals(acted, portrait))
                                {
                                    portT1Dmg = hpAfterStillT1 - player.Creature.CurrentHp;
                                }
                            });
                            Check(stillT1Dmg == 0 &&
                                  portrait.Creature.Block == expectedGlazeBlk &&
                                  portrait.Creature.GetPowerAmount<StrengthPower>() == 1,
                                $"Suite 1B (A{ascension}): T1 Still-Life GILDED_GLAZE gave Portrait {portrait.Creature.Block} Block ({expectedGlazeBlk}) & +1 Str");
                            Check(portT1Dmg == expectedCleaveDmg + 1 &&
                                  player.Creature.GetPowerAmount<WeakPower>() == ThingsUnframedPortrait.PaletteCleaveWeakStacks,
                                $"Suite 1B (A{ascension}): T1 Portrait PALETTE_CLEAVE dealt {portT1Dmg} (expected {expectedCleaveDmg + 1}) & applied 1 Weak");
                            Check(stillLife.NextMove?.Id == ThingsStillLifeFrame.RottenStillLifeMoveId &&
                                  portrait.NextMove?.Id == ThingsUnframedPortrait.PigmentDripMoveId,
                                $"Suite 1B (A{ascension}): T2 intents (stillLife={stillLife.NextMove?.Id}, portrait={portrait.NextMove?.Id})");

                            // Enemy T2: Still-Life ROTTEN_STILL_LIFE (8/10 + 1 Weak + 1 Frail) -> Portrait PIGMENT_DRIP ((7/8 + 1 Str)x2 + 7/9 Block)
                            int hpStartT2 = player.Creature.CurrentHp;
                            int stillT2Dmg = 0;
                            int portT2Dmg = 0;
                            int hpAfterStillT2 = hpStartT2;
                            int weakBeforeRotten = 0;
                            int frailBeforeRotten = 0;
                            int weakAfterRotten = 0;
                            int frailAfterRotten = 0;
                            await StepUnframedPortraitEnemyTurnAsync(state, [stillLife, portrait],
                                afterMonsterTurn: acted =>
                                {
                                    if (ReferenceEquals(acted, stillLife))
                                    {
                                        stillT2Dmg = hpStartT2 - player.Creature.CurrentHp;
                                        hpAfterStillT2 = player.Creature.CurrentHp;
                                        weakAfterRotten = player.Creature.GetPowerAmount<WeakPower>();
                                        frailAfterRotten = player.Creature.GetPowerAmount<FrailPower>();
                                    }
                                    else if (ReferenceEquals(acted, portrait))
                                    {
                                        portT2Dmg = hpAfterStillT2 - player.Creature.CurrentHp;
                                    }
                                },
                                beforeMonsterTurn: acting =>
                                {
                                    if (ReferenceEquals(acting, stillLife))
                                    {
                                        weakBeforeRotten = player.Creature.GetPowerAmount<WeakPower>();
                                        frailBeforeRotten = player.Creature.GetPowerAmount<FrailPower>();
                                    }
                                });
                            Check(stillT2Dmg == expectedRottenDmg &&
                                  weakAfterRotten - weakBeforeRotten == ThingsStillLifeFrame.RottenWeakStacks &&
                                  frailAfterRotten - frailBeforeRotten == ThingsStillLifeFrame.RottenFrailStacks,
                                $"Suite 1B (A{ascension}): T2 Still-Life ROTTEN_STILL_LIFE dealt {stillT2Dmg} ({expectedRottenDmg}) +1 Weak ({weakBeforeRotten}->{weakAfterRotten}) +1 Frail ({frailBeforeRotten}->{frailAfterRotten})");
                            int expectedDripTotal = (expectedDripDmg + 1) * ThingsUnframedPortrait.PigmentDripHits;
                            Check(portT2Dmg == expectedDripTotal && portrait.Creature.Block == expectedDripBlk,
                                $"Suite 1B (A{ascension}): T2 Portrait PIGMENT_DRIP dealt {portT2Dmg} ({expectedDripTotal}) & gained {portrait.Creature.Block} Block ({expectedDripBlk})");
                            Check(stillLife.NextMove?.Id == ThingsStillLifeFrame.VarnishCoatMoveId &&
                                  portrait.NextMove?.Id == ThingsUnframedPortrait.CanvasWithdrawMoveId,
                                $"Suite 1B (A{ascension}): T3 intents (stillLife={stillLife.NextMove?.Id}, portrait={portrait.NextMove?.Id})");

                            // Enemy T3: Still-Life VARNISH_COAT (7/9 dmg + 7/9 Block all) -> Portrait CANVAS_WITHDRAW (11/13 + 1 Str + retreat with Intangible 2 -> ticks to 1)
                            int hpStartT3 = player.Creature.CurrentHp;
                            int stillT3Dmg = 0;
                            int portT3Dmg = 0;
                            int hpAfterStillT3 = hpStartT3;
                            int intangibleRightAfterWithdraw = 0;
                            await StepUnframedPortraitEnemyTurnAsync(state, [stillLife, portrait], acted =>
                            {
                                if (ReferenceEquals(acted, stillLife))
                                {
                                    stillT3Dmg = hpStartT3 - player.Creature.CurrentHp;
                                    hpAfterStillT3 = player.Creature.CurrentHp;
                                }
                                else if (ReferenceEquals(acted, portrait))
                                {
                                    portT3Dmg = hpAfterStillT3 - player.Creature.CurrentHp;
                                    intangibleRightAfterWithdraw = portrait.Creature.GetPowerAmount<IntangiblePower>();
                                }
                            });
                            Check(stillT3Dmg == expectedVarnishDmg &&
                                  stillLife.Creature.Block == expectedVarnishBlk &&
                                  portrait.Creature.Block == expectedVarnishBlk,
                                $"Suite 1B (A{ascension}): T3 Still-Life VARNISH_COAT dealt {stillT3Dmg} ({expectedVarnishDmg}) & gave both {expectedVarnishBlk} Block");
                            Check(portT3Dmg == expectedWithdrawDmg + 1 && intangibleRightAfterWithdraw == 2,
                                $"Suite 1B (A{ascension}): T3 Portrait CANVAS_WITHDRAW dealt {portT3Dmg} ({expectedWithdrawDmg + 1}) & applied Intangible(2) before turn-end tick");

                            // Player Turn 4: AfterSideTurnEnd(Enemy) ticked Intangible 2 -> 1; Portrait STILL hidden inside frame!
                            Check(portrait.IsInsideFrame &&
                                  portrait.Creature.GetPowerAmount<IntangiblePower>() == 1 &&
                                  portrait.Creature.GetPower<ThingsCanvasRetreatPower>()?.DisplayAmount == 0 &&
                                  portrait.NextMove?.Id == ThingsUnframedPortrait.FrameBreachMoveId,
                                $"Suite 1B (A{ascension}): On Player Turn 4 Portrait stays framed with Intangible(1), DisplayAmount=0, intent=FRAME_BREACH");
                            Check(stillLife.NextMove?.Id == ThingsStillLifeFrame.GildedGlazeMoveId,
                                $"Suite 1B (A{ascension}): Still-Life wrapped back to GILDED_GLAZE for T4");

                            // Verify 40-dmg attack capped to 1 against Block AND capped to 1 against unblocked HP!
                            int blkBefore = portrait.Creature.Block;
                            int hpBeforeBlkHit = portrait.Creature.CurrentHp;
                            await DamageCmd.Attack(40m)
                                .FromCard(strike, null)
                                .Targeting(portrait.Creature)
                                .WithNoAttackerAnim()
                                .Execute(Choice);
                            int totalBlockedAndHp = (blkBefore - portrait.Creature.Block) + (hpBeforeBlkHit - portrait.Creature.CurrentHp);
                            Check(totalBlockedAndHp == 1,
                                $"Suite 1B (A{ascension}): T4 40-dmg hit vs framed Portrait with Block strictly capped to {totalBlockedAndHp} (expected 1)");

                            portrait.Creature.LoseBlockInternal(portrait.Creature.Block);
                            int hpBeforeUnblkHit = portrait.Creature.CurrentHp;
                            await DamageCmd.Attack(40m)
                                .FromCard(strike, null)
                                .Targeting(portrait.Creature)
                                .WithNoAttackerAnim()
                                .Execute(Choice);
                            Check(hpBeforeUnblkHit - portrait.Creature.CurrentHp == 1,
                                $"Suite 1B (A{ascension}): T4 40-dmg unblocked hit vs framed Portrait strictly capped to 1");

                            // Enemy Turn 4: Still-Life GILDED_GLAZE (+1 Str -> total 2 Str) -> Portrait FRAME_BREACH -> emerges & Intangible == 0!
                            int hpStartT4 = player.Creature.CurrentHp;
                            int portT4Dmg = 0;
                            await StepUnframedPortraitEnemyTurnAsync(state, [stillLife, portrait], acted =>
                            {
                                if (ReferenceEquals(acted, portrait))
                                    portT4Dmg = hpStartT4 - player.Creature.CurrentHp;
                            });
                            Check(portT4Dmg == expectedBreachDmg + 2,
                                $"Suite 1B (A{ascension}): T4 FRAME_BREACH dealt {portT4Dmg} (expected {expectedBreachDmg + 2} = {expectedBreachDmg} + 2 Str)");
                            Check(!portrait.IsInsideFrame &&
                                  !portrait.Creature.HasPower<IntangiblePower>() &&
                                  portrait.Creature.GetPowerAmount<IntangiblePower>() == 0 &&
                                  portrait.Creature.GetPower<ThingsCanvasRetreatPower>()?.DisplayAmount == ThingsCanvasRetreatPower.BaseThreshold,
                                $"Suite 1B (A{ascension}): T4 emergence stripped Intangible(0) and reset Canvas Retreat to 55");
                        }
                        finally
                        {
                            DeactivateSyntheticCombat();
                        }
                    }

                    // -------------------------------------------------------------
                    // Path C — Tactical Counterplay: Shattering Still-Life while Portrait Hides Inside!
                    // -------------------------------------------------------------
                    {
                        var (state, stillLife, portrait) = BuildUnframedPortraitScenario(
                            playerCount: 1,
                            ascension: ascension,
                            seed: $"portrait-pathC-a{ascension}");
                        try
                        {
                            await StartUnframedPortraitCombatAsync(state, stillLife, portrait);
                            Player player = state.Players[0];
                            CardModel strike = player.PlayerCombatState!.AllCards.OfType<StrikeIronclad>().First();

                            // Force reactive retreat during Player Turn 1
                            await DamageCmd.Attack(55m)
                                .FromCard(strike, null)
                                .Targeting(portrait.Creature)
                                .WithNoAttackerAnim()
                                .Execute(Choice);
                            Check(portrait.IsInsideFrame &&
                                  portrait.Creature.GetPowerAmount<IntangiblePower>() == 1 &&
                                  portrait.NextMove?.Id == ThingsUnframedPortrait.FrameBreachMoveId,
                                $"Suite 1C (A{ascension}): Portrait retreated into frame before shattering Still-Life");

                            // Shatter ThingsStillLifeFrame with real lethal damage
                            await DamageCmd.Attack(stillLife.Creature.MaxHp + 25m)
                                .FromCard(strike, null)
                                .Targeting(stillLife.Creature)
                                .WithNoAttackerAnim()
                                .Execute(Choice);

                            Check(!stillLife.Creature.IsAlive && portrait.Creature.IsAlive,
                                $"Suite 1C (A{ascension}): Still-Life shattered while Portrait remains alive");
                            Check(!portrait.Creature.HasPower<ThingsCanvasRetreatPower>(),
                                $"Suite 1C (A{ascension}): (1) ThingsCanvasRetreatPower permanently removed from Portrait");
                            Check(!portrait.IsInsideFrame,
                                $"Suite 1C (A{ascension}): (2) Portrait immediately yanked OUT of frame");
                            Check(!portrait.Creature.HasPower<IntangiblePower>() &&
                                  portrait.Creature.GetPowerAmount<IntangiblePower>() == 0,
                                $"Suite 1C (A{ascension}): (3) IntangiblePower immediately stripped (0)");
                            Check(portrait.Creature.GetPowerAmount<VulnerablePower>() == ThingsUnframedPortrait.StillLifeShatterVulnerableStacks,
                                $"Suite 1C (A{ascension}): (4) Portrait gained 1 VulnerablePower");
                            Check(portrait.NextMove?.Id == ThingsUnframedPortrait.PaletteCleaveMoveId,
                                $"Suite 1C (A{ascension}): (5) FRAME_BREACH intent interrupted cleanly to PALETTE_CLEAVE");

                            // Subsequent 40-dmg powered attack deals FULL 40 * 1.5 = 60 unblocked dmg & never re-triggers retreat!
                            int hpBeforePunish = portrait.Creature.CurrentHp;
                            await DamageCmd.Attack(40m)
                                .FromCard(strike, null)
                                .Targeting(portrait.Creature)
                                .WithNoAttackerAnim()
                                .Execute(Choice);
                            int punishDmg = hpBeforePunish - portrait.Creature.CurrentHp;
                            Check(punishDmg == 60,
                                $"Suite 1C (A{ascension}): (6) Subsequent 40-dmg attack dealt full Vulnerable damage {punishDmg} (expected 60)");
                            Check(!portrait.IsInsideFrame &&
                                  !portrait.Creature.HasPower<IntangiblePower>() &&
                                  !portrait.Creature.HasPower<ThingsCanvasRetreatPower>(),
                                $"Suite 1C (A{ascension}): Portrait stays emerged without Canvas Retreat after 60 more HP loss");

                            // Advance solo Portrait: T1 PALETTE_CLEAVE -> T2 PIGMENT_DRIP -> T3 UNBOUND_FRENZY (NOT CANVAS_WITHDRAW!)
                            await StepUnframedPortraitEnemyTurnAsync(state, [stillLife, portrait]);
                            Check(portrait.NextMove?.Id == ThingsUnframedPortrait.PigmentDripMoveId,
                                $"Suite 1C (A{ascension}): Solo Portrait T2 intent is PIGMENT_DRIP");

                            await StepUnframedPortraitEnemyTurnAsync(state, [stillLife, portrait]);
                            Check(portrait.NextMove?.Id == ThingsUnframedPortrait.UnboundFrenzyMoveId,
                                $"Suite 1C (A{ascension}): (7) Without Still-Life, Portrait T3 intent switches to UNBOUND_FRENZY");

                            int hpBeforeFrenzy = player.Creature.CurrentHp;
                            await StepUnframedPortraitEnemyTurnAsync(state, [stillLife, portrait]);
                            int frenzyDealt = hpBeforeFrenzy - player.Creature.CurrentHp;
                            int expectedFrenzyTotal = expectedFrenzyDmg * ThingsUnframedPortrait.UnboundFrenzyHits;
                            Check(frenzyDealt == expectedFrenzyTotal &&
                                  portrait.Creature.GetPowerAmount<StrengthPower>() == ThingsUnframedPortrait.UnboundFrenzyStrength &&
                                  !portrait.IsInsideFrame,
                                $"Suite 1C (A{ascension}): UNBOUND_FRENZY dealt {frenzyDealt} ({expectedFrenzyTotal}) & gained +{ThingsUnframedPortrait.UnboundFrenzyStrength} Strength");
                        }
                        finally
                        {
                            DeactivateSyntheticCombat();
                        }
                    }

                    // -------------------------------------------------------------
                    // Path C2 — Shattering Still-Life while Portrait is Emerged & Intending CANVAS_WITHDRAW
                    // -------------------------------------------------------------
                    if (ascension == 0)
                    {
                        var (state, stillLife, portrait) = BuildUnframedPortraitScenario(
                            playerCount: 1,
                            ascension: 0,
                            seed: "portrait-pathC2-a0");
                        try
                        {
                            await StartUnframedPortraitCombatAsync(state, stillLife, portrait);
                            await StepUnframedPortraitEnemyTurnAsync(state, [stillLife, portrait]); // T1 -> T2
                            await StepUnframedPortraitEnemyTurnAsync(state, [stillLife, portrait]); // T2 -> T3
                            Check(!portrait.IsInsideFrame && portrait.NextMove?.Id == ThingsUnframedPortrait.CanvasWithdrawMoveId,
                                "Suite 1C2: Portrait emerged and intending CANVAS_WITHDRAW on T3");

                            await CreatureCmd.Kill(stillLife.Creature, force: true);
                            Check(!portrait.Creature.HasPower<ThingsCanvasRetreatPower>() &&
                                  portrait.NextMove?.Id == ThingsUnframedPortrait.UnboundFrenzyMoveId &&
                                  !portrait.Creature.HasPower<VulnerablePower>(),
                                "Suite 1C2: Killing Still-Life while Portrait emerged flips CANVAS_WITHDRAW -> UNBOUND_FRENZY without Vulnerable");
                        }
                        finally
                        {
                            DeactivateSyntheticCombat();
                        }
                    }

                    // -------------------------------------------------------------
                    // Path D — Still-Life Solo Fallback when Portrait Dies First
                    // -------------------------------------------------------------
                    {
                        var (state, stillLife, portrait) = BuildUnframedPortraitScenario(
                            playerCount: 1,
                            ascension: ascension,
                            seed: $"portrait-pathD-solo-still-a{ascension}");
                        try
                        {
                            await StartUnframedPortraitCombatAsync(state, stillLife, portrait);
                            Player player = state.Players[0];

                            await CreatureCmd.Kill(portrait.Creature, force: true);
                            Check(!portrait.Creature.IsAlive && stillLife.Creature.IsAlive,
                                $"Suite 1D (A{ascension}): Portrait killed first; Still-Life survives solo");

                            // T1: GILDED_GLAZE falls back cleanly to self (Block + 1 Str)
                            await StepUnframedPortraitEnemyTurnAsync(state, [stillLife, portrait]);
                            Check(stillLife.Creature.Block == expectedGlazeBlk &&
                                  stillLife.Creature.GetPowerAmount<StrengthPower>() == 1 &&
                                  stillLife.NextMove?.Id == ThingsStillLifeFrame.RottenStillLifeMoveId,
                                $"Suite 1D (A{ascension}): Solo Still-Life T1 GILDED_GLAZE buffed self ({stillLife.Creature.Block} Block, +1 Str)");

                            // T2: ROTTEN_STILL_LIFE (base + 1 Str)
                            int hpBeforeRotten = player.Creature.CurrentHp;
                            await StepUnframedPortraitEnemyTurnAsync(state, [stillLife, portrait]);
                            Check(hpBeforeRotten - player.Creature.CurrentHp == expectedRottenDmg + 1 &&
                                  stillLife.NextMove?.Id == ThingsStillLifeFrame.VarnishCoatMoveId,
                                $"Suite 1D (A{ascension}): Solo Still-Life T2 ROTTEN_STILL_LIFE dealt {hpBeforeRotten - player.Creature.CurrentHp} ({expectedRottenDmg + 1})");

                            // T3: VARNISH_COAT (base + 1 Str, self Block) -> wraps to GILDED_GLAZE
                            int hpBeforeVarnish = player.Creature.CurrentHp;
                            await StepUnframedPortraitEnemyTurnAsync(state, [stillLife, portrait]);
                            Check(hpBeforeVarnish - player.Creature.CurrentHp == expectedVarnishDmg + 1 &&
                                  stillLife.Creature.Block == expectedVarnishBlk &&
                                  stillLife.NextMove?.Id == ThingsStillLifeFrame.GildedGlazeMoveId,
                                $"Suite 1D (A{ascension}): Solo Still-Life T3 VARNISH_COAT dealt {hpBeforeVarnish - player.Creature.CurrentHp} ({expectedVarnishDmg + 1}), gained {stillLife.Creature.Block} Block & looped cleanly");
                        }
                        finally
                        {
                            DeactivateSyntheticCombat();
                        }
                    }
                }
            }
            finally
            {
                harmony1.UnpatchAll(harmony1.Id);
            }
        }
        GD.Print("[UnframedPortrait] Suite 1 (A0 & A9+ Reactive Retreat, T3 Withdraw, Anchor Shatter & Still-Life Solo Fallback): PASS");

        // =========================================================================
        // SUITE 2 — 4-Player Multiplayer Scaling (floor(ScaleHpForMultiplayer(55, encounter, effPlayers, actIndex)))
        // =========================================================================
        {
            var harmony2 = new Harmony("ThingsUnframedPortrait.Suite2");
            PatchUnframedPortraitProbeHarmony(harmony2, includeTimingHooks: false);
            try
            {
                var (state, stillLife, portrait) = BuildUnframedPortraitScenario(
                    playerCount: 4,
                    ascension: 0,
                    seed: "unframed-portrait-4p-coop",
                    mixedCharacters: true);
                try
                {
                    await StartUnframedPortraitCombatAsync(state, stillLife, portrait);

                    int expectedPortMin4P = (int)Creature.ScaleHpForMultiplayer(portrait.MinInitialHp, state.Encounter, 4, state.RunState.CurrentActIndex);
                    int expectedPortMax4P = (int)Creature.ScaleHpForMultiplayer(portrait.MaxInitialHp, state.Encounter, 4, state.RunState.CurrentActIndex);
                    int expectedStillMin4P = (int)Creature.ScaleHpForMultiplayer(stillLife.MinInitialHp, state.Encounter, 4, state.RunState.CurrentActIndex);
                    int expectedStillMax4P = (int)Creature.ScaleHpForMultiplayer(stillLife.MaxInitialHp, state.Encounter, 4, state.RunState.CurrentActIndex);

                    Check(portrait.Creature.MaxHp >= expectedPortMin4P && portrait.Creature.MaxHp <= expectedPortMax4P &&
                          stillLife.Creature.MaxHp >= expectedStillMin4P && stillLife.Creature.MaxHp <= expectedStillMax4P,
                        $"Suite 2: 4P HP scaling applied (portrait={portrait.Creature.MaxHp}, stillLife={stillLife.Creature.MaxHp})");

                    int expectedThreshold4P = (int)Math.Floor(Creature.ScaleHpForMultiplayer(
                        ThingsCanvasRetreatPower.BaseThreshold, state.Encounter, 4, state.RunState.CurrentActIndex));
                    int remainingAfter100 = expectedThreshold4P - 100;
                    var retreatPow = portrait.Creature.GetPower<ThingsCanvasRetreatPower>();
                    Check(retreatPow != null && retreatPow.Amount == expectedThreshold4P && retreatPow.DisplayAmount == expectedThreshold4P,
                        $"Suite 2: 4P Canvas Retreat threshold scaled to {expectedThreshold4P} (act={state.RunState.CurrentActIndex}, Amount={retreatPow?.Amount}, DisplayAmount={retreatPow?.DisplayAmount})");
                    Check(stillLife.Creature.GetPowerAmount<ThingsCompositionAnchorPower>() == 1,
                        "Suite 2: 4P Composition Anchor remains 1 stack (unscaled)");

                    Player p1 = state.Players[0];
                    Player p2 = state.Players[1];
                    Player p3 = state.Players[2];
                    Player p4 = state.Players[3];
                    CardModel p1Atk = p1.PlayerCombatState!.AllCards.First(c => c.Type == CardType.Attack);
                    CardModel p2Atk = p2.PlayerCombatState!.AllCards.First(c => c.Type == CardType.Attack);
                    CardModel p3Atk = p3.PlayerCombatState!.AllCards.First(c => c.Type == CardType.Attack);
                    CardModel p4Atk = p4.PlayerCombatState!.AllCards.First(c => c.Type == CardType.Attack);

                    // Dealing 100 does NOT trigger retreat (DisplayAmount expectedThreshold4P -> expectedThreshold4P - 100)
                    await DamageCmd.Attack(100m)
                        .FromCard(p1Atk, null)
                        .Targeting(portrait.Creature)
                        .WithNoAttackerAnim()
                        .Execute(Choice);
                    Check(retreatPow!.DisplayAmount == remainingAfter100 &&
                          !portrait.IsInsideFrame &&
                          !portrait.Creature.HasPower<IntangiblePower>(),
                        $"Suite 2: 4P P1 100 dmg does NOT trigger retreat (DisplayAmount={retreatPow.DisplayAmount}, expected {remainingAfter100})");

                    // Dealing remaining threshold reaches exact expectedThreshold4P -> triggers retreat + Intangible(1) + FRAME_BREACH!
                    await DamageCmd.Attack(remainingAfter100)
                        .FromCard(p2Atk, null)
                        .Targeting(portrait.Creature)
                        .WithNoAttackerAnim()
                        .Execute(Choice);
                    Check(portrait.IsInsideFrame &&
                          portrait.Creature.GetPowerAmount<IntangiblePower>() == 1 &&
                          retreatPow.DisplayAmount == 0 &&
                          portrait.NextMove?.Id == ThingsUnframedPortrait.FrameBreachMoveId,
                        $"Suite 2: 4P P2 +{remainingAfter100} dmg (total {expectedThreshold4P}) triggered retreat + native Intangible(1) + FRAME_BREACH");

                    // Remaining players P3 & P4 attacks in the SAME turn are strictly capped to 1 each!
                    int hpBeforeP3 = portrait.Creature.CurrentHp;
                    await DamageCmd.Attack(40m)
                        .FromCard(p3Atk, null)
                        .Targeting(portrait.Creature)
                        .WithNoAttackerAnim()
                        .Execute(Choice);
                    Check(hpBeforeP3 - portrait.Creature.CurrentHp == 1,
                        $"Suite 2: 4P P3 40-dmg attack capped to {hpBeforeP3 - portrait.Creature.CurrentHp} (expected 1)");

                    int hpBeforeP4 = portrait.Creature.CurrentHp;
                    await DamageCmd.Attack(40m)
                        .FromCard(p4Atk, null)
                        .Targeting(portrait.Creature)
                        .WithNoAttackerAnim()
                        .Execute(Choice);
                    Check(hpBeforeP4 - portrait.Creature.CurrentHp == 1,
                        $"Suite 2: 4P P4 40-dmg attack capped to {hpBeforeP4 - portrait.Creature.CurrentHp} (expected 1)");

                    // Step 4P Enemy Turn 1: all 4 players take FRAME_BREACH (22 + 1 Str = 23), Block scales, Intangible removed, counter resets to expectedThreshold4P
                    int[] playerHpsBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();
                    await StepUnframedPortraitEnemyTurnAsync(state, [stillLife, portrait]);
                    for (int i = 0; i < state.PlayerCreatures.Count; i++)
                    {
                        int lost = playerHpsBefore[i] - state.PlayerCreatures[i].CurrentHp;
                        Check(lost == 23, $"Suite 2: 4P player[{i}] took 23 dmg (22 + 1 Str), got {lost}");
                    }
                    decimal blockFactor = 4m * ProbeRuntimeApi.MultiplayerScaling(state.Encounter, state.RunState.CurrentActIndex);
                    int expectedGlazeBlock4P = (int)(stillLife.GildedGlazeBlock * blockFactor);
                    Check(portrait.Creature.Block == expectedGlazeBlock4P,
                        $"Suite 2: 4P Portrait Gilded Glaze Block scaled to {expectedGlazeBlock4P} (got {portrait.Creature.Block})");
                    Check(!portrait.IsInsideFrame &&
                          !portrait.Creature.HasPower<IntangiblePower>() &&
                          portrait.Creature.GetPower<ThingsCanvasRetreatPower>()?.DisplayAmount == expectedThreshold4P,
                        $"Suite 2: 4P emergence cleared Intangible and reset Canvas Retreat DisplayAmount to {expectedThreshold4P}");
                }
                finally
                {
                    DeactivateSyntheticCombat();
                }

                // Explicit Act 3 (CurrentActIndex = 2, M = 1.2) threshold checks across 1P-4P: 55 / 132 / 198 / 264
                foreach (var (pCount, expectedAct3) in new[] { (1, 55), (2, 132), (3, 198), (4, 264) })
                {
                    var (act3State, act3Still, act3Portrait) = BuildUnframedPortraitScenario(
                        playerCount: pCount,
                        ascension: 0,
                        seed: $"unframed-portrait-act3-{pCount}p");
                    try
                    {
                        ((RunState)act3State.RunState).CurrentActIndex = 2;
                        await StartUnframedPortraitCombatAsync(act3State, act3Still, act3Portrait);
                        var act3Retreat = act3Portrait.Creature.GetPower<ThingsCanvasRetreatPower>();
                        Check(ThingsCanvasRetreatPower.ComputeTurnThreshold(act3State) == expectedAct3 &&
                              act3Retreat != null &&
                              act3Retreat.Amount == expectedAct3 &&
                              act3Retreat.DisplayAmount == expectedAct3,
                            $"Suite 2: Act 3 {pCount}P Canvas Retreat threshold expected {expectedAct3} (Amount={act3Retreat?.Amount}, DisplayAmount={act3Retreat?.DisplayAmount})");
                    }
                    finally
                    {
                        DeactivateSyntheticCombat();
                    }
                }
            }
            finally
            {
                harmony2.UnpatchAll(harmony2.Id);
            }
        }
        GD.Print("[UnframedPortrait] Suite 2 (4-Player Multiplayer Scaling): PASS");

        // =========================================================================
        // SUITE 3 — Spine Animation Timing Parity (Normal, Fast, Instant)
        // =========================================================================
        var timingResults = new List<object>();
        {
            var room = new CaveGodProbeRoom();
            AddChild(room);
            ActionRoom = room;
            var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;

            var harmony3 = new Harmony("ThingsUnframedPortrait.Suite3");
            PatchUnframedPortraitProbeHarmony(harmony3, includeTimingHooks: true);

            MethodInfo paletteCleaveMethod = typeof(ThingsUnframedPortrait).GetMethod("PaletteCleaveMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo pigmentDripMethod = typeof(ThingsUnframedPortrait).GetMethod("PigmentDripMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo canvasWithdrawMethod = typeof(ThingsUnframedPortrait).GetMethod("CanvasWithdrawMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo unboundFrenzyMethod = typeof(ThingsUnframedPortrait).GetMethod("UnboundFrenzyMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo frameBreachMethod = typeof(ThingsUnframedPortrait).GetMethod("FrameBreachMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo enterFromDamageMethod = typeof(ThingsUnframedPortrait).GetMethod("EnterFrameFromDamageAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo onStillDestroyedMethod = typeof(ThingsUnframedPortrait).GetMethod("OnStillLifeDestroyedAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            MethodInfo gildedGlazeMethod = typeof(ThingsStillLifeFrame).GetMethod("GildedGlazeMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo rottenStillMethod = typeof(ThingsStillLifeFrame).GetMethod("RottenStillLifeMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo varnishCoatMethod = typeof(ThingsStillLifeFrame).GetMethod("VarnishCoatMove", BindingFlags.Instance | BindingFlags.NonPublic)!;

            try
            {
                foreach (FastModeType mode in new[] { FastModeType.Normal, FastModeType.Fast, FastModeType.Instant })
                {
                    var (state, stillLife, portrait) = BuildUnframedPortraitScenario(
                        playerCount: 1,
                        ascension: 0,
                        seed: $"portrait-timing-{mode}");

                    NCreature portraitNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn")!.Instantiate<NCreature>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(portraitNc, portrait.Creature);
                    var portraitVis = GD.Load<PackedScene>(UnframedPortraitVisualsScenePath)!.Instantiate<NCreatureVisuals>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(portraitNc, portraitVis);

                    NCreature stillNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn")!.Instantiate<NCreature>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(stillNc, stillLife.Creature);
                    var stillVis = GD.Load<PackedScene>(StillLifeFrameVisualsScenePath)!.Instantiate<NCreatureVisuals>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(stillNc, stillVis);

                    ActionRoom = null;
                    nodes.Clear();
                    nodes.Add(stillNc);
                    nodes.Add(portraitNc);
                    room.AddChild(stillNc);
                    room.AddChild(portraitNc);
                    for (int f = 0; f < 3; f++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    ActionRoom = room;

                    var portraitSprite = portraitVis.GetNode<Node2D>("Visuals");
                    var stillSprite = stillVis.GetNode<Node2D>("Visuals");
                    long manualMode = ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual");
                    portraitSprite.Call("set_update_mode", manualMode);
                    stillSprite.Call("set_update_mode", manualMode);
                    ActionSprites = [stillSprite, portraitSprite];

                    var portraitAnimator = (CreatureAnimator)typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(portraitNc)!;
                    var stillAnimator = (CreatureAnimator)typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(stillNc)!;

                    foreach (string trig in new[]
                    {
                        CreatureAnimator.idleTrigger,
                        CreatureAnimator.attackTrigger,
                        CreatureAnimator.castTrigger,
                        CreatureAnimator.hitTrigger,
                        CreatureAnimator.deathTrigger,
                        CreatureAnimator.powerUpTrigger,
                        ThingsUnframedPortrait.RetreatTrigger,
                        ThingsUnframedPortrait.EmergeAttackTrigger,
                        ThingsUnframedPortrait.EmergeStaggerTrigger,
                        ThingsUnframedPortrait.SlashDoubleTrigger,
                    })
                    {
                        Check(portraitAnimator.HasTrigger(trig), $"Suite 3 ({mode}): Portrait animator exposes trigger '{trig}'");
                    }

                    foreach (string trig in new[]
                    {
                        CreatureAnimator.idleTrigger,
                        CreatureAnimator.attackTrigger,
                        CreatureAnimator.castTrigger,
                        CreatureAnimator.hitTrigger,
                        CreatureAnimator.deathTrigger,
                        CreatureAnimator.powerUpTrigger,
                        CreatureAnimator.reviveTrigger,
                        "Summon",
                    })
                    {
                        Check(stillAnimator.HasTrigger(trig), $"Suite 3 ({mode}): Still-Life animator exposes trigger '{trig}'");
                    }

                    SaveManager.Instance.PrefsSave.FastMode = mode;
                    await StartUnframedPortraitCombatAsync(state, stillLife, portrait);

                    Creature playerCreature = state.PlayerCreatures[0];
                    IReadOnlyList<Creature> targets = [playerCreature];

                    // --- Portrait Spine Timing Checks ---
                    UnframedTimedAttacker = portrait.Creature;
                    UnframedTimedBlockTarget = portrait.Creature;
                    UnframedTimedSprite = portraitSprite;

                    // 3a. PaletteCleaveMove ("attack" @ AttackContact -> "idle_loop")
                    {
                        portraitAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        ActionClock = 0;
                        UnframedAttackCommands = 0;
                        UnframedHitEvents.Clear();
                        int hp0 = playerCreature.CurrentHp;

                        await (Task)paletteCleaveMethod.Invoke(portrait, [targets])!;

                        Check(hp0 - playerCreature.CurrentHp == portrait.PaletteCleaveDamage,
                            $"Suite 3 ({mode}): PaletteCleave dealt {portrait.PaletteCleaveDamage} dmg");
                        Check(UnframedAttackCommands == 1 && UnframedHitEvents.Count == 1 &&
                              UnframedHitEvents[0].clip == "attack" &&
                              Math.Abs(UnframedHitEvents[0].time - ThingsUnframedPortrait.AttackContact) < 0.03f,
                            $"Suite 3 ({mode}): PaletteCleave hit at {UnframedHitEvents.FirstOrDefault().clip}@{UnframedHitEvents.FirstOrDefault().time:F3} (expected attack@{ThingsUnframedPortrait.AttackContact:F3})");
                        AssertUnframedClipCompleted(portraitSprite, "attack", "idle_loop", $"PaletteCleave/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), actor = "Portrait", move = "PaletteCleave", clip = UnframedHitEvents[0].clip, hitTime = Math.Round(UnframedHitEvents[0].time, 3) });
                    }

                    // 3b. PigmentDripMove ("slash_double" @ DoubleHit1, 2 hits + Block -> "idle_loop")
                    {
                        portraitAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        ActionClock = 0;
                        UnframedAttackCommands = 0;
                        UnframedHitEvents.Clear();
                        UnframedBlockEvents.Clear();
                        int hp0 = playerCreature.CurrentHp;
                        int blk0 = portrait.Creature.Block;

                        await (Task)pigmentDripMethod.Invoke(portrait, [targets])!;

                        Check(hp0 - playerCreature.CurrentHp == portrait.PigmentDripDamage * ThingsUnframedPortrait.PigmentDripHits &&
                              portrait.Creature.Block - blk0 == portrait.PigmentDripBlock,
                            $"Suite 3 ({mode}): PigmentDrip dealt {portrait.PigmentDripDamage * ThingsUnframedPortrait.PigmentDripHits} dmg & +{portrait.PigmentDripBlock} Block");
                        Check(UnframedAttackCommands == 1 && UnframedHitEvents.Count == ThingsUnframedPortrait.PigmentDripHits &&
                              UnframedHitEvents[0].clip == "slash_double" &&
                              Math.Abs(UnframedHitEvents[0].time - ThingsUnframedPortrait.DoubleHit1) < 0.03f &&
                              UnframedHitEvents[1].clip == "slash_double" &&
                              UnframedHitEvents[1].time >= UnframedHitEvents[0].time - 0.005f,
                            $"Suite 3 ({mode}): PigmentDrip hits={string.Join(",", UnframedHitEvents.Select(h => $"{h.clip}@{h.time:F3}"))}");
                        AssertUnframedClipCompleted(portraitSprite, "slash_double", "idle_loop", $"PigmentDrip/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), actor = "Portrait", move = "PigmentDrip", hits = UnframedHitEvents.Select(h => new { h.clip, time = Math.Round(h.time, 3) }).ToArray() });
                    }

                    // 3c. EnterFrameFromDamageAsync ("retreat" @ RetreatSnapMoment -> "idle_framed")
                    {
                        portraitAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        UnframedPowerEvents.Clear();

                        await (Task)enterFromDamageMethod.Invoke(portrait, [Choice])!;

                        var intangEv = UnframedPowerEvents.FirstOrDefault(e => e.power == nameof(IntangiblePower));
                        Check(portrait.IsInsideFrame && portrait.Creature.GetPowerAmount<IntangiblePower>() == 1,
                            $"Suite 3 ({mode}): EnterFrameFromDamageAsync entered frame with Intangible(1)");
                        Check(intangEv.clip == "retreat" &&
                              Math.Abs(intangEv.time - ThingsUnframedPortrait.RetreatSnapMoment) < 0.03f,
                            $"Suite 3 ({mode}): retreat applied Intangible at {intangEv.clip}@{intangEv.time:F3} (expected retreat@{ThingsUnframedPortrait.RetreatSnapMoment:F3})");
                        AssertUnframedClipCompleted(portraitSprite, "retreat", "idle_framed", $"RetreatFromDamage/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), actor = "Portrait", move = "Retreat", clip = intangEv.clip, snapTime = Math.Round(intangEv.time, 3) });
                    }

                    // 3d. Framed hitTrigger -> "hurt_framed" -> returns to "idle_framed"
                    {
                        portraitAnimator.SetTrigger(CreatureAnimator.hitTrigger);
                        AdvanceAction(0.10);
                        using (var hurtFramedTrack = new MegaSprite(portraitSprite).GetAnimationState().GetCurrent(0))
                        {
                            Check(hurtFramedTrack != null && hurtFramedTrack.GetAnimationName() == "hurt_framed",
                                $"Suite 3 ({mode}): Framed Hit trigger entered 'hurt_framed' (got '{hurtFramedTrack?.GetAnimationName()}')");
                        }
                        AdvanceAction(1.50);
                        AssertUnframedClipCompleted(portraitSprite, "hurt_framed", "idle_framed", $"HurtFramed/{mode}");
                    }

                    // 3e. FrameBreachMove ("emerge_attack" @ EmergeAttackContact -> strips Intangible -> "idle_loop")
                    {
                        portraitAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        UnframedAttackCommands = 0;
                        UnframedHitEvents.Clear();
                        int hp0 = playerCreature.CurrentHp;

                        await (Task)frameBreachMethod.Invoke(portrait, [targets])!;

                        Check(hp0 - playerCreature.CurrentHp == portrait.FrameBreachDamage &&
                              !portrait.IsInsideFrame &&
                              !portrait.Creature.HasPower<IntangiblePower>(),
                            $"Suite 3 ({mode}): FrameBreach dealt {portrait.FrameBreachDamage} dmg, emerged & removed Intangible");
                        Check(UnframedAttackCommands == 1 && UnframedHitEvents.Count == 1 &&
                              UnframedHitEvents[0].clip == "emerge_attack" &&
                              Math.Abs(UnframedHitEvents[0].time - ThingsUnframedPortrait.EmergeAttackContact) < 0.03f,
                            $"Suite 3 ({mode}): FrameBreach hit at {UnframedHitEvents.FirstOrDefault().clip}@{UnframedHitEvents.FirstOrDefault().time:F3} (expected emerge_attack@{ThingsUnframedPortrait.EmergeAttackContact:F3})");
                        AssertUnframedClipCompleted(portraitSprite, "emerge_attack", "idle_loop", $"FrameBreach/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), actor = "Portrait", move = "FrameBreach", clip = UnframedHitEvents[0].clip, hitTime = Math.Round(UnframedHitEvents[0].time, 3) });
                    }

                    // 3f. CanvasWithdrawMove ("attack" @ AttackContact, then "retreat" @ RetreatSnapMoment -> "idle_framed")
                    {
                        portraitAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        UnframedAttackCommands = 0;
                        UnframedHitEvents.Clear();
                        UnframedPowerEvents.Clear();
                        int hp0 = playerCreature.CurrentHp;

                        await (Task)canvasWithdrawMethod.Invoke(portrait, [targets])!;

                        var intangEv = UnframedPowerEvents.FirstOrDefault(e => e.power == nameof(IntangiblePower));
                        Check(hp0 - playerCreature.CurrentHp == portrait.CanvasWithdrawDamage &&
                              portrait.IsInsideFrame &&
                              portrait.Creature.GetPowerAmount<IntangiblePower>() == 2,
                            $"Suite 3 ({mode}): CanvasWithdraw dealt {portrait.CanvasWithdrawDamage} dmg & retreated with Intangible(2)");
                        Check(UnframedHitEvents.Count == 1 && UnframedHitEvents[0].clip == "attack" &&
                              Math.Abs(UnframedHitEvents[0].time - ThingsUnframedPortrait.AttackContact) < 0.03f,
                            $"Suite 3 ({mode}): CanvasWithdraw hit at {UnframedHitEvents.FirstOrDefault().clip}@{UnframedHitEvents.FirstOrDefault().time:F3}");
                        Check(intangEv.clip == "retreat" &&
                              Math.Abs(intangEv.time - ThingsUnframedPortrait.RetreatSnapMoment) < 0.03f,
                            $"Suite 3 ({mode}): CanvasWithdraw retreat snapped at {intangEv.clip}@{intangEv.time:F3}");
                        AssertUnframedClipCompleted(portraitSprite, "retreat", "idle_framed", $"CanvasWithdraw/{mode}");
                    }

                    // 3g. OnStillLifeDestroyedAsync while framed ("emerge_stagger" @ EmergeStaggerSnap -> "idle_loop")
                    {
                        UnframedPowerEvents.Clear();
                        await (Task)onStillDestroyedMethod.Invoke(portrait, [Choice])!;

                        var vulnEv = UnframedPowerEvents.FirstOrDefault(e => e.power == nameof(VulnerablePower));
                        Check(!portrait.IsInsideFrame &&
                              !portrait.Creature.HasPower<IntangiblePower>() &&
                              !portrait.Creature.HasPower<ThingsCanvasRetreatPower>() &&
                              portrait.Creature.GetPowerAmount<VulnerablePower>() == 1,
                            $"Suite 3 ({mode}): OnStillLifeDestroyedAsync yanked Portrait out, stripped Intangible & applied Vulnerable(1)");
                        Check(vulnEv.clip == "emerge_stagger" &&
                              Math.Abs(vulnEv.time - ThingsUnframedPortrait.EmergeStaggerSnap) < 0.03f,
                            $"Suite 3 ({mode}): emerge_stagger applied Vulnerable at {vulnEv.clip}@{vulnEv.time:F3} (expected emerge_stagger@{ThingsUnframedPortrait.EmergeStaggerSnap:F3})");
                        AssertUnframedClipCompleted(portraitSprite, "emerge_stagger", "idle_loop", $"EmergeStagger/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), actor = "Portrait", move = "EmergeStagger", clip = vulnEv.clip, snapTime = Math.Round(vulnEv.time, 3) });
                    }

                    // 3h. UnboundFrenzyMove ("slash_double" @ DoubleHit1, 2 hits + 2 Str -> "idle_loop")
                    {
                        portraitAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        UnframedAttackCommands = 0;
                        UnframedHitEvents.Clear();
                        int hp0 = playerCreature.CurrentHp;

                        await (Task)unboundFrenzyMethod.Invoke(portrait, [targets])!;

                        Check(hp0 - playerCreature.CurrentHp == portrait.UnboundFrenzyDamage * ThingsUnframedPortrait.UnboundFrenzyHits &&
                              portrait.Creature.GetPowerAmount<StrengthPower>() == ThingsUnframedPortrait.UnboundFrenzyStrength,
                            $"Suite 3 ({mode}): UnboundFrenzy dealt {portrait.UnboundFrenzyDamage * ThingsUnframedPortrait.UnboundFrenzyHits} dmg & +{ThingsUnframedPortrait.UnboundFrenzyStrength} Str");
                        Check(UnframedHitEvents.Count == ThingsUnframedPortrait.UnboundFrenzyHits &&
                              UnframedHitEvents[0].clip == "slash_double" &&
                              Math.Abs(UnframedHitEvents[0].time - ThingsUnframedPortrait.DoubleHit1) < 0.03f,
                            $"Suite 3 ({mode}): UnboundFrenzy played 'slash_double' @ {UnframedHitEvents.FirstOrDefault().time:F3}");
                        AssertUnframedClipCompleted(portraitSprite, "slash_double", "idle_loop", $"UnboundFrenzy/{mode}");
                    }

                    // --- Still-Life Frame Spine Timing Checks ---
                    UnframedTimedAttacker = stillLife.Creature;
                    UnframedTimedBlockTarget = portrait.Creature;
                    UnframedTimedSprite = stillSprite;

                    // 3i. GildedGlazeMove ("cast" @ CastContact -> Block + Str to Portrait -> "idle_loop")
                    {
                        stillAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        UnframedBlockEvents.Clear();
                        UnframedPowerEvents.Clear();
                        int portBlk0 = portrait.Creature.Block;
                        int portStr0 = portrait.Creature.GetPowerAmount<StrengthPower>();

                        await (Task)gildedGlazeMethod.Invoke(stillLife, [targets])!;

                        Check(portrait.Creature.Block - portBlk0 == stillLife.GildedGlazeBlock &&
                              portrait.Creature.GetPowerAmount<StrengthPower>() - portStr0 == ThingsStillLifeFrame.GildedGlazeStrength,
                            $"Suite 3 ({mode}): GildedGlaze gave Portrait +{stillLife.GildedGlazeBlock} Block & +1 Str");
                        Check(UnframedBlockEvents.Count == 1 &&
                              UnframedBlockEvents[0].clip == "cast" &&
                              Math.Abs(UnframedBlockEvents[0].time - ThingsStillLifeFrame.CastContact) < 0.03f,
                            $"Suite 3 ({mode}): GildedGlaze snapped at {UnframedBlockEvents.FirstOrDefault().clip}@{UnframedBlockEvents.FirstOrDefault().time:F3} (expected cast@{ThingsStillLifeFrame.CastContact:F3})");
                        AssertUnframedClipCompleted(stillSprite, "cast", "idle_loop", $"GildedGlaze/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), actor = "StillLife", move = "GildedGlaze", clip = UnframedBlockEvents[0].clip, castTime = Math.Round(UnframedBlockEvents[0].time, 3) });
                    }

                    // 3j. RottenStillLifeMove ("attack" @ AttackContact -> dmg + Weak + Frail -> "idle_loop")
                    {
                        stillAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        UnframedAttackCommands = 0;
                        UnframedHitEvents.Clear();
                        int hp0 = playerCreature.CurrentHp;

                        await (Task)rottenStillMethod.Invoke(stillLife, [targets])!;

                        Check(hp0 - playerCreature.CurrentHp == stillLife.RottenStillLifeDamage,
                            $"Suite 3 ({mode}): RottenStillLife dealt {stillLife.RottenStillLifeDamage} dmg");
                        Check(UnframedAttackCommands == 1 && UnframedHitEvents.Count == 1 &&
                              UnframedHitEvents[0].clip == "attack" &&
                              Math.Abs(UnframedHitEvents[0].time - ThingsStillLifeFrame.AttackContact) < 0.03f,
                            $"Suite 3 ({mode}): RottenStillLife hit at {UnframedHitEvents.FirstOrDefault().clip}@{UnframedHitEvents.FirstOrDefault().time:F3} (expected attack@{ThingsStillLifeFrame.AttackContact:F3})");
                        AssertUnframedClipCompleted(stillSprite, "attack", "idle_loop", $"RottenStillLife/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), actor = "StillLife", move = "RottenStillLife", clip = UnframedHitEvents[0].clip, hitTime = Math.Round(UnframedHitEvents[0].time, 3) });
                    }

                    // 3k. VarnishCoatMove ("cast" @ CastContact -> dmg + Block all -> "idle_loop")
                    {
                        stillAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        UnframedAttackCommands = 0;
                        UnframedHitEvents.Clear();
                        UnframedTimedBlockTarget = stillLife.Creature;
                        UnframedBlockEvents.Clear();
                        int hp0 = playerCreature.CurrentHp;
                        int stillBlk0 = stillLife.Creature.Block;
                        int portBlk0 = portrait.Creature.Block;

                        await (Task)varnishCoatMethod.Invoke(stillLife, [targets])!;

                        Check(hp0 - playerCreature.CurrentHp == stillLife.VarnishCoatDamage &&
                              stillLife.Creature.Block - stillBlk0 == stillLife.VarnishCoatBlock &&
                              portrait.Creature.Block - portBlk0 == stillLife.VarnishCoatBlock,
                            $"Suite 3 ({mode}): VarnishCoat dealt {stillLife.VarnishCoatDamage} dmg & +{stillLife.VarnishCoatBlock} Block to both enemies");
                        Check(UnframedAttackCommands == 1 && UnframedHitEvents.Count == 1 &&
                              UnframedHitEvents[0].clip == "cast" &&
                              Math.Abs(UnframedHitEvents[0].time - ThingsStillLifeFrame.CastContact) < 0.03f,
                            $"Suite 3 ({mode}): VarnishCoat hit at {UnframedHitEvents.FirstOrDefault().clip}@{UnframedHitEvents.FirstOrDefault().time:F3}");
                        AssertUnframedClipCompleted(stillSprite, "cast", "idle_loop", $"VarnishCoat/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), actor = "StillLife", move = "VarnishCoat", clip = UnframedHitEvents[0].clip, castTime = Math.Round(UnframedHitEvents[0].time, 3) });
                    }

                    // 3l. Emerged hurt & die triggers for both Portrait & Still-Life
                    {
                        portraitAnimator.SetTrigger(CreatureAnimator.hitTrigger);
                        stillAnimator.SetTrigger(CreatureAnimator.hitTrigger);
                        AdvanceAction(0.10);
                        using (var pHurt = new MegaSprite(portraitSprite).GetAnimationState().GetCurrent(0))
                            Check(pHurt != null && pHurt.GetAnimationName() == "hurt",
                                $"Suite 3 ({mode}): Portrait Hit trigger entered 'hurt'");
                        using (var sHurt = new MegaSprite(stillSprite).GetAnimationState().GetCurrent(0))
                            Check(sHurt != null && sHurt.GetAnimationName() == "hurt",
                                $"Suite 3 ({mode}): Still-Life Hit trigger entered 'hurt'");

                        AdvanceAction(1.50);
                        AssertUnframedClipCompleted(portraitSprite, "hurt", "idle_loop", $"PortraitHurt/{mode}");
                        AssertUnframedClipCompleted(stillSprite, "hurt", "idle_loop", $"StillLifeHurt/{mode}");

                        portraitAnimator.SetTrigger(CreatureAnimator.deathTrigger);
                        stillAnimator.SetTrigger(CreatureAnimator.deathTrigger);
                        AdvanceAction(0.15);
                        using (var pDie = new MegaSprite(portraitSprite).GetAnimationState().GetCurrent(0))
                            Check(pDie != null && pDie.GetAnimationName() == "die",
                                $"Suite 3 ({mode}): Portrait Death trigger entered 'die'");
                        using (var sDie = new MegaSprite(stillSprite).GetAnimationState().GetCurrent(0))
                            Check(sDie != null && sDie.GetAnimationName() == "die",
                                $"Suite 3 ({mode}): Still-Life Death trigger entered 'die'");
                    }

                    // Clean up this mode's creature nodes before resetting synthetic combat
                    nodes.Clear();
                    ActionSprites = [];
                    UnframedTimedAttacker = null;
                    UnframedTimedBlockTarget = null;
                    UnframedTimedSprite = null;
                    ActionRoom = null;
                    portraitNc.QueueFree();
                    stillNc.QueueFree();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    DeactivateSyntheticCombat();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    ActionRoom = room;
                }
            }
            finally
            {
                SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;
                harmony3.UnpatchAll(harmony3.Id);
                nodes.Clear();
                ActionRoom = null;
                ActionSprites = [];
                UnframedTimedAttacker = null;
                UnframedTimedBlockTarget = null;
                UnframedTimedSprite = null;
                room.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                DeactivateSyntheticCombat();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        GD.Print("[UnframedPortrait] Suite 3 (Spine Animation Timing Parity Normal/Fast/Instant): PASS");

        File.WriteAllLines(Path.Combine(output, "checks.txt"), checks);
        File.WriteAllText(Path.Combine(output, "summary.json"),
            JsonSerializer.Serialize(new
            {
                result = "PASS",
                assertions = checks.Count,
                portraitRequiredSpineClips = PortraitRequiredSpineClips,
                stillLifeRequiredSpineClips = StillLifeRequiredSpineClips,
                portraitEvents,
                stillLifeEvents,
                timing = timingResults,
            }, new JsonSerializerOptions { WriteIndented = true }));

        GD.Print($"ThingsUnframedPortrait action regression: PASS ({checks.Count} assertions)");
    }

    // =========================================================================
    // Shared Live Journey Gothic Corridor Stage (Dusk Mood + 4 Heroes + Duo)
    // =========================================================================
    private sealed class UnframedPortraitLiveStage
    {
        public required SubViewport Viewport { get; init; }
        public required CaveGodProbeRoom Room { get; init; }
        public required NJourneyCorridorBackground Background { get; init; }
        public required Control VfxLayer { get; init; }
        public required CombatState State { get; init; }
        public required ThingsStillLifeFrame StillLife { get; init; }
        public required ThingsUnframedPortrait Portrait { get; init; }
        public required List<NCreature> AllNodes { get; init; }
        public required List<NCreature> HeroNodes { get; init; }
        public required List<(Node2D sprite, GodotObject animState, GodotObject skel)> HeroRigs { get; init; }
        public required NCreature StillLifeNode { get; init; }
        public required NCreature PortraitNode { get; init; }
        public required (Node2D sprite, GodotObject animState, GodotObject skel) StillLifeRig { get; init; }
        public required (Node2D sprite, GodotObject animState, GodotObject skel) PortraitRig { get; init; }
        public required Harmony Harmony { get; init; }
        public required Action RefreshDisplays { get; init; }
        public float CorridorTime { get; set; } = 2.0f;

        public Vector2 AnchorOf(NCreature nc)
        {
            Vector2 vfxPos = nc.VfxSpawnPosition;
            return vfxPos.LengthSquared() > 1f ? vfxPos : nc.GlobalPosition + new Vector2(0f, -120f);
        }

        public void SetPortraitFramedVisual(bool framed, float shimmerPhase = 0f)
        {
            if (framed)
            {
                float alpha = 0.86f + 0.05f * MathF.Sin(shimmerPhase * 7.0f);
                PortraitNode.Visuals.Modulate = new Color(0.86f, 0.94f, 1.0f, alpha);
            }
            else
            {
                PortraitNode.Visuals.Modulate = Colors.White;
            }
        }

        public void StepRigsAndVfx(float dt)
        {
            foreach (var rig in HeroRigs)
                rig.sprite.Call("update_skeleton", dt);
            StillLifeRig.sprite.Call("update_skeleton", dt);
            PortraitRig.sprite.Call("update_skeleton", dt);

            foreach (Node child in VfxLayer.GetChildren())
            {
                if (child is NPaintSplashVfx fx && GodotObject.IsInstanceValid(fx))
                    fx.Advance(dt);
            }

            CorridorTime += dt;
            Background.SetDeterministicTime(CorridorTime);
        }

        public void ClearVfx()
        {
            foreach (Node child in VfxLayer.GetChildren())
            {
                if (GodotObject.IsInstanceValid(child))
                {
                    VfxLayer.RemoveChild(child);
                    child.QueueFree();
                }
            }
        }

        public static void PlayClip(
            (Node2D sprite, GodotObject animState, GodotObject skel) rig,
            string clip,
            bool loop,
            string? chainLoop = null,
            float mix = 0.06f,
            float startTime = 0f)
        {
            if (mix <= 0f)
            {
                rig.animState.Call("clear_tracks");
                rig.skel.Call("set_to_setup_pose");
            }

            using Variant ev = rig.animState.Call("set_animation", clip, loop, 0);
            GodotObject? track = ev.AsGodotObject();
            track?.Call("set_mix_duration", mix);
            if (startTime > 0f)
                track?.Call("set_track_time", startTime);

            if (!loop && !string.IsNullOrEmpty(chainLoop))
            {
                rig.animState.Call("add_animation", chainLoop, 0f, true, 0);
            }
        }

        public static bool TryPlayFirstAvailableClip(
            (Node2D sprite, GodotObject animState, GodotObject skel) rig,
            string[] candidates,
            bool loop,
            string? chainLoop = null,
            float mix = 0.06f,
            float startTime = 0f)
        {
            GodotObject? skelData = rig.skel.Call("get_data").AsGodotObject();
            if (skelData == null)
                return false;

            foreach (string candidate in candidates)
            {
                if (skelData.Call("find_animation", candidate).AsGodotObject() != null)
                {
                    string? resolvedChain = !string.IsNullOrEmpty(chainLoop) &&
                        skelData.Call("find_animation", chainLoop).AsGodotObject() != null
                        ? chainLoop
                        : null;
                    PlayClip(rig, candidate, loop, resolvedChain, mix, startTime);
                    return true;
                }
            }
            return false;
        }
    }

    private async Task<UnframedPortraitLiveStage> CreateUnframedPortraitLiveStageAsync(string tag, string seed)
    {
        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        var spineStatus = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(spineStatus is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine extension unavailable");

        foreach (string atlasName in new[] { "intent_atlas", "power_atlas", "ui_atlas" })
        {
            if (!AtlasManager.IsAtlasLoaded(atlasName))
                AtlasManager.LoadAtlas(atlasName);
        }

        var (state, stillLife, portrait) = BuildUnframedPortraitScenario(
            playerCount: 4,
            ascension: 0,
            seed: seed,
            mixedCharacters: true);

        // Realistic hero HP bars for authentic 4-player combat presentation
        int[] heroMaxHps = [80, 70, 75, 75];
        int[] heroCurHps = [74, 66, 71, 68];
        for (int i = 0; i < state.Players.Count; i++)
        {
            state.Players[i].Creature.SetMaxHpInternal(heroMaxHps[i]);
            state.Players[i].Creature.SetCurrentHpInternal(heroCurHps[i]);
        }

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        // Mount real Journey Gothic Corridor background (intact bay A + foreground) at Dusk mood
        var bg = GD.Load<PackedScene>(UnframedPortraitBackgroundScenePath)!.Instantiate<NJourneyCorridorBackground>();
        float fitScale = 1080f / NJourneyCorridorBackground.SegmentNominalHeight;
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = new Vector2(fitScale, fitScale);
        var bgLayer = GD.Load<PackedScene>(UnframedPortraitBgLayerAPath)!.Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>(UnframedPortraitFgLayerPath)!.Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var allyContainer = new Control
        {
            Name = "AllyContainer",
            Position = new Vector2(960f, 540f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        room.AddChild(allyContainer);

        var enemyContainer = new Control
        {
            Name = "EnemyContainer",
            Position = Vector2.Zero,
            Size = new Vector2(1920f, 1080f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        room.AddChild(enemyContainer);

        var vfxLayer = new Control
        {
            Name = "PreviewVfxContainer",
            Position = Vector2.Zero,
            Size = new Vector2(1920f, 1080f),
            ZIndex = 44,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        room.AddChild(vfxLayer);

        // Read exact slot positions from the real encounter scene (defaults match 1185,760 & 1585,745)
        Vector2 stillLifePos = new(1185f, 760f);
        Vector2 portraitPos = new(1585f, 745f);
        {
            Node encScene = GD.Load<PackedScene>(UnframedPortraitEncounterScenePath)!.Instantiate();
            if (encScene.GetNodeOrNull<Marker2D>(ThingsUnframedPortraitEncounter.StillLifeSlot) is { } mStill)
                stillLifePos = mStill.Position;
            if (encScene.GetNodeOrNull<Marker2D>(ThingsUnframedPortraitEncounter.PortraitSlot) is { } mPort)
                portraitPos = mPort.Position;
            encScene.Free();
        }

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var harmony = new Harmony($"ThingsUnframedPortrait.{tag}");
        PatchUnframedPortraitProbeHarmony(harmony, includeTimingHooks: false);

        // Detach ActionRoom while mounting NCreature nodes so _EnterTree skips live HUD hooks cleanly
        ActionRoom = null;

        var heroNodes = new List<NCreature>();
        foreach (Player p in state.Players)
        {
            var heroNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn")!.Instantiate<NCreature>();
            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(heroNc, p.Creature);
            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(heroNc, p.Character.CreateVisuals());
            allyContainer.AddChild(heroNc);
            heroNodes.Add(heroNc);
            nodes.Add(heroNc);
        }
        NCombatRoom.PositionPlayersAndPets(heroNodes, state.Encounter!.GetCameraScaling(), state.Encounter.FullyCenterPlayers);

        NCreature MountEnemy(Creature entity, string scenePath, Vector2 pos)
        {
            var nc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn")!.Instantiate<NCreature>();
            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(nc, entity);
            var vis = GD.Load<PackedScene>(scenePath)!.Instantiate<NCreatureVisuals>();
            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(nc, vis);
            nc.Position = pos;
            enemyContainer.AddChild(nc);
            nodes.Add(nc);
            return nc;
        }

        NCreature stillLifeNc = MountEnemy(stillLife.Creature, StillLifeFrameVisualsScenePath, stillLifePos);
        NCreature portraitNc = MountEnemy(portrait.Creature, UnframedPortraitVisualsScenePath, portraitPos);

        for (int f = 0; f < 5; f++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        ActionRoom = room;

        foreach (MonsterModel monster in new MonsterModel[] { stillLife, portrait })
        {
            await monster.BeforeCombatStart();
            await monster.AfterAddedToRoom();
            monster.SetUpForCombat();
            monster.Creature.OnSideSwitch();
            monster.RollMove(state.PlayerCreatures);
        }

        // Fire player turn-start hooks (e.g. Defect CrackedCore) with ActionRoom temporarily detached
        // so lightweight preview hero NOrbManagers do not crash inside AddOrbAnim before slot instantiation.
        ActionRoom = null;
        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        ActionRoom = room;

        static (Node2D sprite, GodotObject animState, GodotObject skel)? TrySetupManualRig(NCreature nc)
        {
            Node2D? sp = nc.Visuals.Body ?? nc.Visuals.GetNodeOrNull<Node2D>("Visuals");
            if (sp == null || sp.GetClass() != "SpineSprite")
                return null;
            sp.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            GodotObject animState = sp.Call("get_animation_state").AsGodotObject()!;
            GodotObject skel = sp.Call("get_skeleton").AsGodotObject()!;
            return (sp, animState, skel);
        }

        var heroRigs = new List<(Node2D sprite, GodotObject animState, GodotObject skel)>();
        for (int i = 0; i < heroNodes.Count; i++)
        {
            if (TrySetupManualRig(heroNodes[i]) is { } hRig)
            {
                UnframedPortraitLiveStage.TryPlayFirstAvailableClip(hRig, ["idle_loop", "idle"], loop: true, mix: 0f, startTime: i * 0.37f);
                hRig.sprite.Call("update_skeleton", 0.001f);
                heroRigs.Add(hRig);
            }
        }

        var stillLifeRig = TrySetupManualRig(stillLifeNc)
            ?? throw new InvalidOperationException("ThingsStillLifeFrame missing SpineSprite");
        var portraitRig = TrySetupManualRig(portraitNc)
            ?? throw new InvalidOperationException("ThingsUnframedPortrait missing SpineSprite");

        UnframedPortraitLiveStage.PlayClip(stillLifeRig, "idle_loop", loop: true, mix: 0f, startTime: 0.45f);
        stillLifeRig.sprite.Call("update_skeleton", 0.001f);
        UnframedPortraitLiveStage.PlayClip(portraitRig, "idle_loop", loop: true, mix: 0f, startTime: 0.0f);
        portraitRig.sprite.Call("update_skeleton", 0.001f);

        // Lock Journey Gothic Corridor to Dusk mood & bind all 6 actors (4 heroes + 2 framed paintings)
        bg.SetProcess(false);
        bg.SetMood(JourneySkyMood.Dusk, instant: true);
        bg.SetDeterministicTime(2.0f);
        bg.RefreshBindingsAndApply();

        var refreshValues = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        void RefreshDisplays()
        {
            foreach (NCreature nc in nodes)
            {
                if (typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(nc) is NCreatureStateDisplay disp)
                {
                    disp.Visible = true;
                    disp.Modulate = Colors.White;
                    disp.ZIndex = 4;
                    refreshValues?.Invoke(disp, null);
                }
            }
        }
        RefreshDisplays();

        for (int f = 0; f < 3; f++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        return new UnframedPortraitLiveStage
        {
            Viewport = viewport,
            Room = room,
            Background = bg,
            VfxLayer = vfxLayer,
            State = state,
            StillLife = stillLife,
            Portrait = portrait,
            AllNodes = nodes,
            HeroNodes = heroNodes,
            HeroRigs = heroRigs,
            StillLifeNode = stillLifeNc,
            PortraitNode = portraitNc,
            StillLifeRig = stillLifeRig,
            PortraitRig = portraitRig,
            Harmony = harmony,
            RefreshDisplays = RefreshDisplays,
        };
    }

    private async Task DisposeUnframedPortraitLiveStageAsync(UnframedPortraitLiveStage stage)
    {
        stage.ClearVfx();
        stage.Harmony.UnpatchAll(stage.Harmony.Id);
        stage.AllNodes.Clear();
        ActionRoom = null;
        ActionSprites = [];
        stage.Room.QueueFree();
        stage.Viewport.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        DeactivateSyntheticCombat();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    // =========================================================================
    // LIVE 1080p PREVIEW RENDERER (--unframed-portrait-preview)
    // =========================================================================
    private async Task RenderUnframedPortraitPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = UnframedPortraitOutput(root, "preview");
        Directory.CreateDirectory(output);

        var stage = await CreateUnframedPortraitLiveStageAsync("PreviewRender", "unframed-portrait-preview-1080p");
        try
        {
            async Task StepSecAsync(float duration, float stepDt = 1f / 60f)
            {
                int steps = Math.Max(1, (int)Math.Round(duration / stepDt));
                for (int s = 0; s < steps; s++)
                    stage.StepRigsAndVfx(stepDt);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            async Task<Image> CaptureStillAsync(string fileName)
            {
                stage.RefreshDisplays();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);
                Image img = stage.Viewport.GetTexture().GetImage();
                img.Convert(Image.Format.Rgba8);
                Assert(img.SavePng(Path.Combine(output, fileName)) == Error.Ok, $"Failed to save {fileName}");
                return img;
            }

            // Still 1: 01_idle_duo_corridor.png — Both frames hovering in Dusk gothic corridor with 构图锚点 + 遁入画境 icons
            await StepSecAsync(0.25f);
            using Image shot01 = await CaptureStillAsync("01_idle_duo_corridor.png");

            // Still 2: 02_palette_cleave_and_glaze.png — Still-Life pours golden glaze (cast + GildedGlaze) while Portrait strikes (attack @ 0.48s + CanvasBreach on Ironclad)
            await CreatureCmd.GainBlock(stage.Portrait.Creature, stage.StillLife.GildedGlazeBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(Choice, stage.Portrait.Creature, 1m, stage.StillLife.Creature, null, silent: true);
            UnframedPortraitLiveStage.PlayClip(stage.StillLifeRig, "cast", loop: false, chainLoop: "idle_loop", mix: 0f);
            UnframedPortraitLiveStage.PlayClip(stage.PortraitRig, "attack", loop: false, chainLoop: "idle_loop", mix: 0f);
            await StepSecAsync(0.32f);
            NPaintSplashVfx.PlayAt(
                stage.VfxLayer,
                stage.AnchorOf(stage.PortraitNode) + new Vector2(0f, -12f),
                modeIndex: 2, // GildedGlaze
                addImmediately: true,
                manualStepOnly: true);
            NPaintSplashVfx.PlayAt(
                stage.VfxLayer,
                stage.AnchorOf(stage.HeroNodes[0]),
                modeIndex: 1, // CanvasBreach vermilion slash
                addImmediately: true,
                manualStepOnly: true);
            await StepSecAsync(0.10f);
            stage.State.Players[0].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[0].Creature.CurrentHp - 15));
            if (stage.HeroRigs.Count > 0)
                UnframedPortraitLiveStage.TryPlayFirstAvailableClip(stage.HeroRigs[0], ["hurt", "hit"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
            await StepSecAsync(0.06f); // exact 0.48s on both attack & cast
            using Image shot02 = await CaptureStillAsync("02_palette_cleave_and_glaze.png");

            // Still 3: 03_retreat_intangible_framed.png — HERO MECHANIC SHOT!
            // Portrait hidden FLAT INSIDE frame (idle_framed + ghostly Intangible shimmer + native Intangible(1) icon + CanvasRetreat vortex)
            // while Still-Life spits rotten pigment (attack @ 0.46s + PigmentSplash on Silent).
            stage.ClearVfx();
            if (stage.HeroRigs.Count > 0)
                UnframedPortraitLiveStage.TryPlayFirstAvailableClip(stage.HeroRigs[0], ["idle_loop", "idle"], loop: true, mix: 0f, startTime: 0.15f);
            stage.Portrait.Creature.LoseBlockInternal(stage.Portrait.Creature.Block);
            stage.Portrait.Creature.SetCurrentHpInternal(Math.Max(1, stage.Portrait.Creature.MaxHp - 220));
            SetPortraitFramedFlags(stage.Portrait, isInsideFrame: true, grantedIntangibleWhileFramed: true);
            RefreshCanvasRetreatDisplay(stage.Portrait.Creature.GetPower<ThingsCanvasRetreatPower>());
            await PowerCmd.Apply<IntangiblePower>(Choice, stage.Portrait.Creature, 1m, stage.Portrait.Creature, null, silent: true);
            stage.SetPortraitFramedVisual(true, shimmerPhase: 0.25f);

            UnframedPortraitLiveStage.PlayClip(stage.PortraitRig, "idle_framed", loop: true, mix: 0f, startTime: 0.35f);
            UnframedPortraitLiveStage.PlayClip(stage.StillLifeRig, "attack", loop: false, chainLoop: "idle_loop", mix: 0f);
            await StepSecAsync(0.28f);
            NPaintSplashVfx.PlayAt(
                stage.VfxLayer,
                stage.AnchorOf(stage.PortraitNode) + new Vector2(0f, -24f),
                modeIndex: 0, // CanvasRetreat swirling vortex
                addImmediately: true,
                manualStepOnly: true);
            await StepSecAsync(0.06f);
            Vector2 silentPos = stage.HeroNodes.Count > 1
                ? stage.AnchorOf(stage.HeroNodes[1])
                : stage.AnchorOf(stage.HeroNodes[0]);
            NPaintSplashVfx.PlayAt(
                stage.VfxLayer,
                silentPos,
                modeIndex: 3, // PigmentSplash
                addImmediately: true,
                manualStepOnly: true);
            await StepSecAsync(0.06f);
            if (stage.State.Players.Count > 1)
                stage.State.Players[1].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[1].Creature.CurrentHp - 8));
            if (stage.HeroRigs.Count > 1)
                UnframedPortraitLiveStage.TryPlayFirstAvailableClip(stage.HeroRigs[1], ["hurt", "hit"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
            await StepSecAsync(0.06f); // exact 0.46s on Still-Life attack
            using Image shot03 = await CaptureStillAsync("03_retreat_intangible_framed.png");

            // Still 4: 04_frame_breach_burst.png — Portrait exploding violently OUT of gilded frame (emerge_attack @ 0.50s + impasto slash on Ironclad)
            stage.ClearVfx();
            if (stage.HeroRigs.Count > 1)
                UnframedPortraitLiveStage.TryPlayFirstAvailableClip(stage.HeroRigs[1], ["idle_loop", "idle"], loop: true, mix: 0f, startTime: 0.32f);
            SetPortraitFramedFlags(stage.Portrait, isInsideFrame: false, grantedIntangibleWhileFramed: false);
            if (stage.Portrait.Creature.GetPower<IntangiblePower>() is { } activeIntangible)
                await PowerCmd.Remove(activeIntangible);
            ResetCanvasRetreatCounter(stage.Portrait.Creature.GetPower<ThingsCanvasRetreatPower>(), 220);
            stage.SetPortraitFramedVisual(false);

            UnframedPortraitLiveStage.PlayClip(stage.StillLifeRig, "idle_loop", loop: true, mix: 0f, startTime: 0.35f);
            UnframedPortraitLiveStage.PlayClip(stage.PortraitRig, "emerge_attack", loop: false, chainLoop: "idle_loop", mix: 0f);
            await StepSecAsync(0.34f);
            NPaintSplashVfx.PlayAt(
                stage.VfxLayer,
                stage.AnchorOf(stage.HeroNodes[0]),
                modeIndex: 1, // CanvasBreach big impasto slash
                addImmediately: true,
                manualStepOnly: true);
            await StepSecAsync(0.10f);
            stage.State.Players[0].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[0].Creature.CurrentHp - 22));
            if (stage.HeroRigs.Count > 0)
                UnframedPortraitLiveStage.TryPlayFirstAvailableClip(stage.HeroRigs[0], ["hurt", "hit"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
            await StepSecAsync(0.06f); // exact 0.50s on emerge_attack
            using Image shot04 = await CaptureStillAsync("04_frame_breach_burst.png");

            // Still 5: 05_still_life_shattered_exposed.png — Still-Life collapsed (die @ 0.90s, 死亡) while Portrait yanked out (emerge_stagger @ 0.28s + FrameShatter + Vulnerable 1, Intangible stripped)
            stage.ClearVfx();
            if (stage.HeroRigs.Count > 0)
                UnframedPortraitLiveStage.TryPlayFirstAvailableClip(stage.HeroRigs[0], ["idle_loop", "idle"], loop: true, mix: 0f, startTime: 0.20f);
            if (stage.Portrait.Creature.GetPower<ThingsCanvasRetreatPower>() is { } oldRetreat)
                await PowerCmd.Remove(oldRetreat);
            if (stage.Portrait.Creature.GetPower<IntangiblePower>() is { } oldIntang)
                await PowerCmd.Remove(oldIntang);
            await PowerCmd.Apply<VulnerablePower>(Choice, stage.Portrait.Creature, 1m, stage.Portrait.Creature, null, silent: true);
            stage.SetPortraitFramedVisual(false);

            stage.StillLife.Creature.SetCurrentHpInternal(0);
            UnframedPortraitLiveStage.PlayClip(stage.StillLifeRig, "die", loop: false, chainLoop: null, mix: 0f, startTime: 0.62f);
            UnframedPortraitLiveStage.PlayClip(stage.PortraitRig, "emerge_stagger", loop: false, chainLoop: "idle_loop", mix: 0f);
            await StepSecAsync(0.11f);
            NPaintSplashVfx.PlayAt(
                stage.VfxLayer,
                stage.AnchorOf(stage.PortraitNode) + new Vector2(0f, -28f),
                modeIndex: 4, // FrameShatter splinters on Portrait
                addImmediately: true,
                manualStepOnly: true);
            NPaintSplashVfx.PlayAt(
                stage.VfxLayer,
                stage.AnchorOf(stage.StillLifeNode) + new Vector2(0f, -20f),
                modeIndex: 4, // FrameShatter splinters on shattered Still-Life
                addImmediately: true,
                manualStepOnly: true);
            await StepSecAsync(0.17f); // Still-Life die @ 0.90s, Portrait emerge_stagger @ 0.28s
            using (await CaptureStillAsync("05_still_life_shattered_exposed.png")) { }

            // Compose crisp 1920x1080 2x2 4-panel contact sheet of flagship stills (01..04) with 4px dark divider
            using Image contactSheet = Image.CreateEmpty(1920, 1080, false, Image.Format.Rgba8);
            contactSheet.Fill(new Color(0.08f, 0.07f, 0.06f, 1f));
            Image[] panelSources = [shot01, shot02, shot03, shot04];
            Vector2I[] panelOffsets = [new(0, 0), new(960, 0), new(0, 540), new(960, 540)];
            for (int p = 0; p < 4; p++)
            {
                using Image tile = (Image)panelSources[p].Duplicate();
                tile.Resize(960, 540, Image.Interpolation.Lanczos);
                tile.Convert(Image.Format.Rgba8);
                contactSheet.BlitRect(tile, new Rect2I(0, 0, 960, 540), panelOffsets[p]);
            }
            contactSheet.FillRect(new Rect2I(958, 0, 4, 1080), new Color(0.10f, 0.08f, 0.07f, 1f));
            contactSheet.FillRect(new Rect2I(0, 538, 1920, 4), new Color(0.10f, 0.08f, 0.07f, 1f));
            Assert(contactSheet.SavePng(Path.Combine(output, "contact_sheet_2x2.png")) == Error.Ok,
                "Failed to save contact_sheet_2x2.png");

            GD.Print($"ThingsUnframedPortrait preview render: PASS (5 stills + contact_sheet_2x2.png -> {output})");
        }
        finally
        {
            await DisposeUnframedPortraitLiveStageAsync(stage);
        }
    }

    // =========================================================================
    // LIVE 20 FPS ANIMATED GIF FRAME RENDERER (--unframed-portrait-gif)
    // =========================================================================
    private async Task RenderUnframedPortraitGif()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = UnframedPortraitOutput(root, "gif");
        string gifFramesDir = Path.Combine(output, "gif_frames");
        Directory.CreateDirectory(gifFramesDir);
        foreach (string old in Directory.GetFiles(gifFramesDir, "frame_*.png"))
            File.Delete(old);

        var stage = await CreateUnframedPortraitLiveStageAsync("GifRender", "unframed-portrait-gif-showcase");
        try
        {
            const float fps = 20f;
            const float dt = 1f / fps;
            const int outW = 960;
            const int outH = 540;
            int frameIdx = 0;
            var manifest = new List<object>();

            async Task RecordSegmentAsync(string segId, float durationSec, Func<float, Task>? onTime = null)
            {
                int steps = Math.Max(1, (int)Math.Round(durationSec * fps));
                for (int s = 0; s < steps; s++)
                {
                    float t = s * dt;
                    if (onTime != null)
                        await onTime(t);

                    stage.StepRigsAndVfx(dt);
                    stage.RefreshDisplays();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using Image frame = stage.Viewport.GetTexture().GetImage();
                    frame.Resize(outW, outH, Image.Interpolation.Lanczos);
                    string fileName = $"frame_{frameIdx:D4}.png";
                    Assert(frame.SavePng(Path.Combine(gifFramesDir, fileName)) == Error.Ok, $"Failed to save {fileName}");
                    manifest.Add(new { frame = frameIdx, file = fileName, segment = segId, t = Math.Round(t, 3) });
                    frameIdx++;
                }
            }

            // 1. idle_duo (1.20s = 24f): Both frames hovering smoothly in the Dusk gothic corridor
            await RecordSegmentAsync("idle_duo", 1.20f);

            // 2. still_life_glaze_and_cleave (1.25s = 25f): Still-Life levitates pitcher & pours golden glaze (cast) + Portrait braces off frame rail & slashes Ironclad (attack)
            bool glazeTriggered = false;
            bool cleaveImpactSpawned = false;
            UnframedPortraitLiveStage.PlayClip(stage.StillLifeRig, "cast", loop: false, chainLoop: "idle_loop", mix: 0.06f);
            UnframedPortraitLiveStage.PlayClip(stage.PortraitRig, "attack", loop: false, chainLoop: "idle_loop", mix: 0.06f);
            await RecordSegmentAsync("still_life_glaze_and_cleave", 1.25f, async t =>
            {
                if (!glazeTriggered && t >= 0.44f)
                {
                    glazeTriggered = true;
                    await CreatureCmd.GainBlock(stage.Portrait.Creature, stage.StillLife.GildedGlazeBlock, ValueProp.Move, null);
                    await PowerCmd.Apply<StrengthPower>(Choice, stage.Portrait.Creature, 1m, stage.StillLife.Creature, null, silent: true);
                    NPaintSplashVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.PortraitNode) + new Vector2(0f, -12f),
                        modeIndex: 2, // GildedGlaze
                        addImmediately: true,
                        manualStepOnly: true);
                }
                if (!cleaveImpactSpawned && t >= ThingsUnframedPortrait.AttackContact - 0.04f)
                {
                    cleaveImpactSpawned = true;
                    NPaintSplashVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.HeroNodes[0]),
                        modeIndex: 1, // CanvasBreach vermilion slash
                        addImmediately: true,
                        manualStepOnly: true);
                    stage.State.Players[0].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[0].Creature.CurrentHp - 15));
                    if (stage.HeroRigs.Count > 0)
                        UnframedPortraitLiveStage.TryPlayFirstAvailableClip(stage.HeroRigs[0], ["hurt", "hit"], loop: false, chainLoop: "idle_loop", mix: 0.05f);
                }
            });

            // 3. retreat_into_painting (1.30s = 26f): Portrait takes burst damage -> sequential viscous suck-in (retreat) -> native Intangible(1) + idle_framed eye-darts
            bool retreatVortexSpawned = false;
            bool retreatIntangibleApplied = false;
            stage.Portrait.Creature.LoseBlockInternal(stage.Portrait.Creature.Block);
            stage.Portrait.Creature.SetCurrentHpInternal(Math.Max(1, stage.Portrait.Creature.MaxHp - 220));
            if (stage.HeroRigs.Count > 0)
                UnframedPortraitLiveStage.TryPlayFirstAvailableClip(stage.HeroRigs[0], ["attack", "attack_slash"], loop: false, chainLoop: "idle_loop", mix: 0.05f);
            UnframedPortraitLiveStage.PlayClip(stage.PortraitRig, "retreat", loop: false, chainLoop: "idle_framed", mix: 0.04f);
            await RecordSegmentAsync("retreat_into_painting", 1.30f, async t =>
            {
                if (!retreatVortexSpawned && t >= 0.04f)
                {
                    retreatVortexSpawned = true;
                    NPaintSplashVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.PortraitNode) + new Vector2(0f, -24f),
                        modeIndex: 0, // CanvasRetreat vortex pulling inward
                        addImmediately: true,
                        manualStepOnly: true);
                }
                if (!retreatIntangibleApplied && t >= ThingsUnframedPortrait.RetreatSnapMoment - 0.02f)
                {
                    retreatIntangibleApplied = true;
                    SetPortraitFramedFlags(stage.Portrait, isInsideFrame: true, grantedIntangibleWhileFramed: true);
                    RefreshCanvasRetreatDisplay(stage.Portrait.Creature.GetPower<ThingsCanvasRetreatPower>());
                    await PowerCmd.Apply<IntangiblePower>(Choice, stage.Portrait.Creature, 1m, stage.Portrait.Creature, null, silent: true);
                }
                if (retreatIntangibleApplied)
                    stage.SetPortraitFramedVisual(true, shimmerPhase: t);
            });

            // 4. framed_intangible_and_spit (1.15s = 23f): Silent hits Intangible Portrait for 1 dmg (hurt_framed nail rattle) while Still-Life skull lunges out & spits pigment (attack)!
            bool framedHitTriggered = false;
            bool spitStarted = false;
            bool spitImpactSpawned = false;
            if (stage.HeroRigs.Count > 1)
                UnframedPortraitLiveStage.TryPlayFirstAvailableClip(stage.HeroRigs[1], ["attack", "attack_slash"], loop: false, chainLoop: "idle_loop", mix: 0.05f);
            await RecordSegmentAsync("framed_intangible_and_spit", 1.15f, t =>
            {
                if (!framedHitTriggered && t >= 0.14f)
                {
                    framedHitTriggered = true;
                    UnframedPortraitLiveStage.PlayClip(stage.PortraitRig, "hurt_framed", loop: false, chainLoop: "idle_framed", mix: 0.03f);
                    stage.Portrait.Creature.SetCurrentHpInternal(Math.Max(1, stage.Portrait.Creature.CurrentHp - 1));
                    NPaintSplashVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.PortraitNode) + new Vector2(0f, -22f),
                        modeIndex: 0, // Ghostly Intangible deflection ripple
                        addImmediately: true,
                        manualStepOnly: true);
                }
                if (!spitStarted && t >= 0.08f)
                {
                    spitStarted = true;
                    UnframedPortraitLiveStage.PlayClip(stage.StillLifeRig, "attack", loop: false, chainLoop: "idle_loop", mix: 0.05f);
                }
                if (!spitImpactSpawned && t >= 0.08f + ThingsStillLifeFrame.AttackContact - 0.02f)
                {
                    spitImpactSpawned = true;
                    if (stage.HeroNodes.Count > 1)
                    {
                        NPaintSplashVfx.PlayAt(
                            stage.VfxLayer,
                            stage.AnchorOf(stage.HeroNodes[1]),
                            modeIndex: 3, // PigmentSplash burst
                            addImmediately: true,
                            manualStepOnly: true);
                        stage.State.Players[1].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[1].Creature.CurrentHp - 8));
                    }
                    if (stage.HeroRigs.Count > 1)
                        UnframedPortraitLiveStage.TryPlayFirstAvailableClip(stage.HeroRigs[1], ["hurt", "hit"], loop: false, chainLoop: "idle_loop", mix: 0.05f);
                }
                stage.SetPortraitFramedVisual(true, shimmerPhase: 1.30f + t);
                return Task.CompletedTask;
            });

            // 5. emerge_frame_breach (1.35s = 27f): Portrait eyes flare -> claw slams onto rim -> explosive emerge_attack + big vermilion impasto slash on Ironclad, Intangible removed!
            bool breachImpactSpawned = false;
            UnframedPortraitLiveStage.PlayClip(stage.PortraitRig, "emerge_attack", loop: false, chainLoop: "idle_loop", mix: 0.04f);
            await RecordSegmentAsync("emerge_frame_breach", 1.35f, async t =>
            {
                if (t < 0.36f)
                {
                    float u = Mathf.Clamp(t / 0.36f, 0f, 1f);
                    stage.PortraitNode.Visuals.Modulate = new Color(
                        Mathf.Lerp(0.86f, 1.0f, u),
                        Mathf.Lerp(0.94f, 1.0f, u),
                        1.0f,
                        Mathf.Lerp(0.86f, 1.0f, u));
                }
                else
                {
                    stage.SetPortraitFramedVisual(false);
                }

                if (!breachImpactSpawned && t >= ThingsUnframedPortrait.EmergeAttackContact - 0.05f)
                {
                    breachImpactSpawned = true;
                    SetPortraitFramedFlags(stage.Portrait, isInsideFrame: false, grantedIntangibleWhileFramed: false);
                    if (stage.Portrait.Creature.GetPower<IntangiblePower>() is { } activeIntangible)
                        await PowerCmd.Remove(activeIntangible);
                    ResetCanvasRetreatCounter(stage.Portrait.Creature.GetPower<ThingsCanvasRetreatPower>(), 220);

                    NPaintSplashVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.HeroNodes[0]),
                        modeIndex: 1, // Big vermilion impasto slash
                        addImmediately: true,
                        manualStepOnly: true);
                    stage.State.Players[0].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[0].Creature.CurrentHp - 22));
                    if (stage.HeroRigs.Count > 0)
                        UnframedPortraitLiveStage.TryPlayFirstAvailableClip(stage.HeroRigs[0], ["hurt", "hit"], loop: false, chainLoop: "idle_loop", mix: 0.05f);
                }
            });

            // 6. still_life_hurt_and_shatter (1.60s = 32f): Still-Life shelf-rattle hurt (0.48s) -> full Vanitas candle-snuff & prop-tumble floor crash (die) + Portrait recoil!
            bool stillLifeRattled = false;
            bool stillLifeShattered = false;
            await RecordSegmentAsync("still_life_hurt_and_shatter", 1.60f, async t =>
            {
                if (!stillLifeRattled && t >= 0.04f)
                {
                    stillLifeRattled = true;
                    stage.StillLife.Creature.SetCurrentHpInternal(Math.Max(1, stage.StillLife.Creature.MaxHp / 2));
                    UnframedPortraitLiveStage.PlayClip(stage.StillLifeRig, "hurt", loop: false, chainLoop: "idle_loop", mix: 0.03f);
                    if (stage.HeroRigs.Count > 2)
                        UnframedPortraitLiveStage.TryPlayFirstAvailableClip(stage.HeroRigs[2], ["attack", "attack_slash"], loop: false, chainLoop: "idle_loop", mix: 0.05f);
                }
                if (!stillLifeShattered && t >= 0.54f)
                {
                    stillLifeShattered = true;
                    stage.StillLife.Creature.SetCurrentHpInternal(0);
                    UnframedPortraitLiveStage.PlayClip(stage.StillLifeRig, "die", loop: false, chainLoop: null, mix: 0.04f);
                    UnframedPortraitLiveStage.PlayClip(stage.PortraitRig, "hurt", loop: false, chainLoop: "idle_loop", mix: 0.04f);
                    if (stage.Portrait.Creature.GetPower<ThingsCanvasRetreatPower>() is { } retreatPow)
                        await PowerCmd.Remove(retreatPow);
                    NPaintSplashVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.StillLifeNode) + new Vector2(0f, -20f),
                        modeIndex: 4, // FrameShatter splinters
                        addImmediately: true,
                        manualStepOnly: true);
                }
            });

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(new
                {
                    fps,
                    width = outW,
                    height = outH,
                    frameCount = frameIdx,
                    frames = manifest,
                }, new JsonSerializerOptions { WriteIndented = true }));

            GD.Print($"ThingsUnframedPortrait gif render: PASS ({frameIdx} frames -> {gifFramesDir})");
        }
        finally
        {
            await DisposeUnframedPortraitLiveStageAsync(stage);
        }
    }
}
