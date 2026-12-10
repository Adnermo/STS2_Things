// Native headless gameplay regression, Spine timing parity & live Infinite Library 1080p preview / 20 FPS GIF renderer
// for 错印活字偶 ×2 (Misprint Type-Imps): ThingsMisprintTypeImpsWeak + ThingsMisprintTypeImp.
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
    private const string MisprintVisualsScenePath = "res://scenes/creature_visuals/misprint_type_imp.tscn";
    private const string MisprintEncounterScenePath = "res://scenes/encounters/things_misprint_type_imps_weak.tscn";
    private const string MisprintBackgroundScenePath = "res://scenes/backgrounds/things_misprint_type_imps_weak/things_misprint_type_imps_weak_background.tscn";
    private const string MisprintBgLayerPath = "res://scenes/backgrounds/things_misprint_type_imps_weak/layers/things_misprint_type_imps_weak_bg_00_a.tscn";
    private const string MisprintFgLayerPath = "res://scenes/backgrounds/things_misprint_type_imps_weak/layers/things_misprint_type_imps_weak_fg_a.tscn";

    private static readonly string[] MisprintRequiredSpineClips =
    [
        "idle_loop",
        "idle_shield",
        "attack",
        "attack_shield",
        "roller",
        "roller_shield",
        "press",
        "press_shield",
        "swap_to_shield",
        "swap_to_blade",
        "hurt",
        "hurt_shield",
        "die",
        "die_shield",
    ];

    private static Creature? MisprintTimedTarget;
    private static Node2D? MisprintTimedSprite;
    private static int MisprintAttackCommands;
    private static readonly List<(string clip, float time)> MisprintHitEvents = [];
    private static readonly List<(string power, string clip, float time)> MisprintPowerEvents = [];
    private static readonly List<(decimal amount, string clip, float time)> MisprintBlockEvents = [];

    private static string MisprintTypeImpsOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--misprint-type-imps-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/misprint-type-imps-verify", subdir);
    }

    private static bool MisprintCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not ThingsMisprintTypeImp && !__instance.IsPlayer)
            return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static void RecordMisprintAttack(AttackCommand __instance)
    {
        if (__instance.Attacker == null || !ReferenceEquals(__instance.Attacker, MisprintTimedTarget))
            return;

        MisprintAttackCommands++;
        __instance.BeforeDamage(() =>
        {
            if (MisprintTimedSprite == null || !GodotObject.IsInstanceValid(MisprintTimedSprite))
                return Task.CompletedTask;

            var animState = new MegaSprite(MisprintTimedSprite).GetAnimationState();
            using var track = animState.GetCurrent(0);
            if (track != null)
            {
                MisprintHitEvents.Add((track.GetAnimationName(), track.GetTrackTime()));
            }
            return Task.CompletedTask;
        });
    }

    private static void RecordMisprintPower(PowerModel __instance)
    {
        if (__instance is not (ThingsBladeTypeStampPower or ThingsShieldTypeStampPower))
            return;
        if (MisprintTimedSprite == null || !GodotObject.IsInstanceValid(MisprintTimedSprite))
            return;

        var animState = new MegaSprite(MisprintTimedSprite).GetAnimationState();
        using var track = animState.GetCurrent(0);
        if (track != null)
        {
            MisprintPowerEvents.Add((__instance.GetType().Name, track.GetAnimationName(), track.GetTrackTime()));
        }
    }

    private static void RecordMisprintBlock(Creature creature, decimal amount)
    {
        if (!ReferenceEquals(creature, MisprintTimedTarget))
            return;
        if (MisprintTimedSprite == null || !GodotObject.IsInstanceValid(MisprintTimedSprite))
            return;

        var animState = new MegaSprite(MisprintTimedSprite).GetAnimationState();
        using var track = animState.GetCurrent(0);
        if (track != null)
        {
            MisprintBlockEvents.Add((amount, track.GetAnimationName(), track.GetTrackTime()));
        }
    }

    private static void AssertMisprintClipCompleted(Node2D sprite, string clip, string expectedIdle, string label)
    {
        using var finished = new MegaSprite(sprite).GetAnimationState().GetCurrent(0);
        Assert(finished == null ||
               finished.GetAnimationName() == expectedIdle ||
               (finished.GetAnimationName() == clip && finished.GetTrackTime() >= finished.GetAnimationEnd() - 0.002f),
            $"{label}: animation '{finished?.GetAnimationName()}' stopped early at {finished?.GetTrackTime():F3}/{finished?.GetAnimationEnd():F3} (expected '{expectedIdle}' or completed '{clip}')");
    }

    private static (CombatState state, ThingsMisprintTypeImp front, ThingsMisprintTypeImp rear) BuildMisprintTypeImpsScenario(
        int playerCount,
        int ascension = 0,
        string seed = "misprint-type-imps-probe",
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

        var mutableEnc = (ThingsMisprintTypeImpsWeak)ModelDb.Encounter<ThingsMisprintTypeImpsWeak>().ToMutable();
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

        ThingsMisprintTypeImp? front = null;
        ThingsMisprintTypeImp? rear = null;
        foreach (var (monster, slot) in mutableEnc.MonstersWithSlots)
        {
            var creature = room.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
            room.CombatState.AddCreature(creature);
            if (slot == "imp_front")
                front = (ThingsMisprintTypeImp)monster;
            else if (slot == "imp_rear")
                rear = (ThingsMisprintTypeImp)monster;
        }

        Assert(front != null && rear != null, "ThingsMisprintTypeImpsWeak must spawn both imp_front and imp_rear");
        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, front!, rear!);
    }

    private static async Task StartMisprintCombatAsync(CombatState state, params ThingsMisprintTypeImp[] imps)
    {
        foreach (ThingsMisprintTypeImp imp in imps)
        {
            await imp.BeforeCombatStart();
            await imp.AfterAddedToRoom();
            imp.SetUpForCombat();
            imp.Creature.OnSideSwitch();
            imp.RollMove(state.PlayerCreatures);
        }

        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
    }

    private static async Task FireMisprintCardPlayAsync(
        CombatState state,
        Player player,
        CardModel card,
        Creature? target = null,
        int playIndex = 0,
        int playCount = 1)
    {
        var play = new CardPlay
        {
            Card = card,
            Player = player,
            Target = target,
            ResultPile = PileType.Discard,
            Resources = new ResourceInfo { EnergySpent = 1, EnergyValue = 1, StarsSpent = 0, StarValue = 0 },
            IsAutoPlay = false,
            PlayIndex = playIndex,
            PlayCount = playCount,
        };
        await Hook.AfterCardPlayed(state, Choice, play);
    }

    private static async Task StepMisprintEnemyTurnAsync(
        CombatState state,
        IReadOnlyList<ThingsMisprintTypeImp> imps,
        Action<ThingsMisprintTypeImp>? afterMonsterTurn = null)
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

        foreach (ThingsMisprintTypeImp imp in imps)
        {
            if (!imp.Creature.IsAlive)
                continue;
            await imp.Creature.TakeTurn();
            afterMonsterTurn?.Invoke(imp);
        }

        Creature[] livingEnd = state.Enemies.Where(e => e.IsAlive).ToArray();
        await Hook.BeforeSideTurnEnd(state, CombatSide.Enemy, livingEnd);
        await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, livingEnd);

        foreach (ThingsMisprintTypeImp imp in imps)
        {
            if (!imp.Creature.IsAlive)
                continue;
            imp.Creature.OnSideSwitch();
            imp.RollMove(state.PlayerCreatures);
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

    private static void PatchMisprintProbeHarmony(Harmony harmony, bool includeTimingHooks)
    {
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(MisprintCreatureNode)));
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
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordMisprintAttack)));
            harmony.Patch(AccessTools.Method(typeof(PowerModel), nameof(PowerModel.ApplyInternal)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordMisprintPower)));
            harmony.Patch(AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.GainBlock),
                [typeof(Creature), typeof(decimal), typeof(ValueProp), typeof(CardPlay), typeof(bool)]),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordMisprintBlock)));
        }
    }

    private async Task VerifyMisprintTypeImpsActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = MisprintTypeImpsOutput(root, "actions");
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

        // =========================================================================
        // SUITE 0 — Catalog, Pool, Config, Icons, Localization, Scenes & 14 Clips
        // =========================================================================
        {
            var encounter = ModelDb.Encounter<ThingsMisprintTypeImpsWeak>();
            var monster = ModelDb.Monster<ThingsMisprintTypeImp>();

            Check(encounter.RoomType == RoomType.Monster && encounter.IsWeak && encounter.HasScene,
                "Suite 0: ThingsMisprintTypeImpsWeak is a Weak Monster encounter with custom scene");
            Check(encounter.Slots.SequenceEqual(["imp_front", "imp_rear"]),
                $"Suite 0: Slots match [imp_front, imp_rear] (got [{string.Join(", ", encounter.Slots)}])");
            Check(encounter.AllPossibleMonsters.Count() == 1 && encounter.AllPossibleMonsters.Single() is ThingsMisprintTypeImp,
                "Suite 0: AllPossibleMonsters contains only ThingsMisprintTypeImp");

            IReadOnlyList<EncounterModel> corridorWeak = ThingsJourney.AllCorridorWeakEncounters;
            Check(corridorWeak.Count == 3 && corridorWeak.Any(e => e.Id == encounter.Id),
                $"Suite 0: Registered in ThingsJourney.AllCorridorWeakEncounters (count={corridorWeak.Count})");
            Check(!ModelDb.Act<Glory>().AllEncounters.Any(e => e is ThingsMisprintTypeImpsWeak),
                "Suite 0: ThingsMisprintTypeImpsWeak does NOT pollute vanilla Glory act pool");

            Check(EncounterSelectionPolicy.EnabledKey(encounter) == ThingsModConfig.EncounterMisprintTypeImpsWeakEnabled &&
                  EncounterSelectionPolicy.WeightKey(encounter) == ThingsModConfig.EncounterMisprintTypeImpsWeakWeightPercent &&
                  EncounterSelectionPolicy.StatKey(encounter) == ThingsModConfig.EncounterMisprintTypeImpsWeakStatPercent,
                "Suite 0: EncounterSelectionPolicy Enabled/Weight/Stat config keys resolve cleanly");

            PowerModel[] customPowers =
            [
                ModelDb.Power<ThingsBladeTypeStampPower>(),
                ModelDb.Power<ThingsShieldTypeStampPower>(),
                ModelDb.Power<ThingsMisprintTempStrengthPower>(),
            ];
            string[] assetPaths = monster.AssetPaths.ToArray();
            foreach (PowerModel power in customPowers)
            {
                Check(ResourceLoader.Exists(power.PackedIconPath),
                    $"Suite 0: {power.GetType().Name} PackedIconPath exists ({power.PackedIconPath})");
                Check(ResourceLoader.Exists(power.ResolvedBigIconPath),
                    $"Suite 0: {power.GetType().Name} ResolvedBigIconPath exists ({power.ResolvedBigIconPath})");
                Check(power.Icon != null,
                    $"Suite 0: {power.GetType().Name} HUD Icon texture loads non-null");
                Check(assetPaths.Contains(power.ResolvedBigIconPath),
                    $"Suite 0: ThingsMisprintTypeImp.AssetPaths preloads {power.GetType().Name} big icon");
            }

            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);
                string mTitle = monster.Title.GetFormattedText();
                string eTitle = encounter.Title.GetFormattedText();
                Check(!string.IsNullOrWhiteSpace(mTitle) && !mTitle.Contains("THINGS_"),
                    $"Suite 0: Monster title localized ({lang}): {mTitle}");
                Check(!string.IsNullOrWhiteSpace(eTitle) && !eTitle.Contains("THINGS_"),
                    $"Suite 0: Encounter title localized ({lang}): {eTitle}");
                foreach (PowerModel power in customPowers)
                {
                    string pTitle = power.Title.GetFormattedText();
                    Check(!string.IsNullOrWhiteSpace(pTitle) && !pTitle.Contains("THINGS_"),
                        $"Suite 0: {power.GetType().Name} title localized ({lang}): {pTitle}");
                }
            }
            LocManager.Instance.SetLanguage("zhs");

            // Background scene & layers
            Check(ResourceLoader.Exists(MisprintBackgroundScenePath),
                $"Suite 0: Background scene exists ({MisprintBackgroundScenePath})");
            {
                Node bgInst = GD.Load<PackedScene>(MisprintBackgroundScenePath)!.Instantiate();
                try
                {
                    Check(bgInst is NJourneyLibraryBackground,
                        $"Suite 0: Background instantiates NJourneyLibraryBackground (got {bgInst.GetType().Name})");
                }
                finally
                {
                    bgInst.Free();
                }
            }
            foreach (string layerPath in new[] { MisprintBgLayerPath, MisprintFgLayerPath })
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
                var bgAssets = new BackgroundAssets("things_misprint_type_imps_weak", new Rng(1u));
                Check(bgAssets.BackgroundScenePath == MisprintBackgroundScenePath &&
                      bgAssets.BgLayers.Count > 0 &&
                      !string.IsNullOrWhiteSpace(bgAssets.FgLayer),
                    $"Suite 0: BackgroundAssets resolves background + {bgAssets.BgLayers.Count} bg layer(s) + fg layer");
            }

            // Encounter layout scene
            Check(ResourceLoader.Exists(MisprintEncounterScenePath),
                $"Suite 0: Encounter scene exists ({MisprintEncounterScenePath})");
            {
                Node encInst = GD.Load<PackedScene>(MisprintEncounterScenePath)!.Instantiate();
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

            // Creature visuals & all 14 Spine animation clips
            Check(ResourceLoader.Exists(MisprintVisualsScenePath),
                $"Suite 0: Creature visuals scene exists ({MisprintVisualsScenePath})");
            {
                Node visInst = GD.Load<PackedScene>(MisprintVisualsScenePath)!.Instantiate();
                try
                {
                    Check(visInst is NThingsSpineCreatureVisuals,
                        $"Suite 0: misprint_type_imp.tscn uses NThingsSpineCreatureVisuals (got {visInst.GetType().Name})");
                    Node? spineNode = visInst.GetNodeOrNull("Visuals");
                    Check(spineNode != null && spineNode.GetClass() == "SpineSprite",
                        "Suite 0: misprint_type_imp.tscn has SpineSprite 'Visuals'");
                    GodotObject? skelData = spineNode!.Get("skeleton_data_res").AsGodotObject();
                    Check(skelData != null, "Suite 0: misprint_type_imp.tscn skeleton_data_res loaded");

                    foreach (string clip in MisprintRequiredSpineClips)
                    {
                        Check(skelData!.Call("find_animation", clip).AsGodotObject() != null,
                            $"Suite 0: Spine skeleton exposes animation clip '{clip}'");
                    }
                }
                finally
                {
                    visInst.Free();
                }
            }
        }
        GD.Print("[MisprintTypeImps] Suite 0 (Catalog, Pool, Config, Icons, Scenes & 14 Spine Clips): PASS");

        // =========================================================================
        // SUITE 1 — Solo A0 & A9+ Mechanics
        // =========================================================================
        {
            var harmony1 = new Harmony("ThingsMisprintTypeImps.Suite1");
            PatchMisprintProbeHarmony(harmony1, includeTimingHooks: false);
            try
            {
                foreach (int ascension in new[] { 0, 9 })
                {
                    int expectedMinHp = ascension >= 9 ? 64 : 58;
                    int expectedMaxHp = ascension >= 9 ? 68 : 62;
                    int expectedBladeStr = 2;
                    int expectedShieldBlk = ascension >= 9 ? 4 : 3;
                    int expectedTypeSlam = ascension >= 9 ? 16 : 13;
                    int expectedProofDmg = ascension >= 9 ? 9 : 8;
                    int expectedProofBlk = ascension >= 9 ? 8 : 6;
                    int expectedInkRollerDmg = ascension >= 9 ? 6 : 5;

                    var (state, front, rear) = BuildMisprintTypeImpsScenario(
                        playerCount: 1,
                        ascension: ascension,
                        seed: $"misprint-solo-a{ascension}");
                    try
                    {
                        await StartMisprintCombatAsync(state, front, rear);
                        Player player = state.Players[0];
                        CardModel strike = player.PlayerCombatState!.AllCards.OfType<StrikeIronclad>().First();
                        CardModel defend = player.PlayerCombatState!.AllCards.OfType<DefendIronclad>().First();

                        // Initial HP, opposite stamps & staggered opening moves
                        Check(front.Creature.MaxHp >= expectedMinHp && front.Creature.MaxHp <= expectedMaxHp,
                            $"Suite 1 (A{ascension}): front HP {front.Creature.MaxHp} in [{expectedMinHp}, {expectedMaxHp}]");
                        Check(rear.Creature.MaxHp >= expectedMinHp && rear.Creature.MaxHp <= expectedMaxHp,
                            $"Suite 1 (A{ascension}): rear HP {rear.Creature.MaxHp} in [{expectedMinHp}, {expectedMaxHp}]");
                        Check(front.IsBladeStamp && !front.IsShieldStamp &&
                              front.Creature.GetPowerAmount<ThingsBladeTypeStampPower>() == expectedBladeStr &&
                              !front.Creature.HasPower<ThingsShieldTypeStampPower>(),
                            $"Suite 1 (A{ascension}): front starts Blade Glyph ({expectedBladeStr})");
                        Check(rear.IsShieldStamp && !rear.IsBladeStamp &&
                              rear.Creature.GetPowerAmount<ThingsShieldTypeStampPower>() == expectedShieldBlk &&
                              !rear.Creature.HasPower<ThingsBladeTypeStampPower>(),
                            $"Suite 1 (A{ascension}): rear starts Shield Glyph ({expectedShieldBlk})");
                        Check(front.NextMove.Id == ThingsMisprintTypeImp.TypeSlamMoveId &&
                              rear.NextMove.Id == ThingsMisprintTypeImp.ProofPressMoveId,
                            $"Suite 1 (A{ascension}): staggered opening moves (front={front.NextMove.Id}, rear={rear.NextMove.Id})");

                        // Powered Attack #1 hitting Blade-Stamp front -> +2 Temp Strength & Strength
                        await DamageCmd.Attack(6m)
                            .FromCard(strike, null)
                            .Targeting(front.Creature)
                            .WithNoAttackerAnim()
                            .Execute(Choice);
                        Check(front.Creature.GetPowerAmount<ThingsMisprintTempStrengthPower>() == expectedBladeStr &&
                              front.Creature.GetPowerAmount<StrengthPower>() == expectedBladeStr,
                            $"Suite 1 (A{ascension}): 1st powered Attack grants +{expectedBladeStr} TempStr & Str");

                        // Powered Attack #2 stacks cleanly -> +4
                        await DamageCmd.Attack(6m)
                            .FromCard(strike, null)
                            .Targeting(front.Creature)
                            .WithNoAttackerAnim()
                            .Execute(Choice);
                        Check(front.Creature.GetPowerAmount<ThingsMisprintTempStrengthPower>() == expectedBladeStr * 2 &&
                              front.Creature.GetPowerAmount<StrengthPower>() == expectedBladeStr * 2,
                            $"Suite 1 (A{ascension}): 2nd powered Attack stacks to +{expectedBladeStr * 2} TempStr & Str");

                        // Unpowered damage to Blade-Stamp front does NOT trigger Blade Glyph or consume a cap slot
                        int frontHpBeforeUnp = front.Creature.CurrentHp;
                        await CreatureCmd.Damage(Choice, front.Creature, 5m, ValueProp.Unpowered, player.Creature);
                        Check(frontHpBeforeUnp - front.Creature.CurrentHp == 5 &&
                              front.Creature.GetPowerAmount<ThingsMisprintTempStrengthPower>() == expectedBladeStr * 2 &&
                              front.Creature.GetPowerAmount<StrengthPower>() == expectedBladeStr * 2,
                            $"Suite 1 (A{ascension}): Unpowered damage does NOT trigger Blade Glyph");

                        // Powered Attack #3 reaches solo 1P MaxTriggersPerTurn=3 cap -> +6
                        Check(ThingsBladeTypeStampPower.MaxTriggersPerTurn == 3,
                            $"Suite 1 (A{ascension}): MaxTriggersPerTurn == 3");
                        await DamageCmd.Attack(4m)
                            .FromCard(strike, null)
                            .Targeting(front.Creature)
                            .WithNoAttackerAnim()
                            .Execute(Choice);
                        Check(front.Creature.GetPowerAmount<ThingsMisprintTempStrengthPower>() == expectedBladeStr * 3 &&
                              front.Creature.GetPowerAmount<StrengthPower>() == expectedBladeStr * 3,
                            $"Suite 1 (A{ascension}): 3rd powered Attack reaches solo cap +{expectedBladeStr * 3} TempStr & Str");

                        // Powered Attack #4 in solo 1P stays capped at 3 procs/turn!
                        await DamageCmd.Attack(4m)
                            .FromCard(strike, null)
                            .Targeting(front.Creature)
                            .WithNoAttackerAnim()
                            .Execute(Choice);
                        Check(front.Creature.GetPowerAmount<ThingsMisprintTempStrengthPower>() == expectedBladeStr * 3 &&
                              front.Creature.GetPowerAmount<StrengthPower>() == expectedBladeStr * 3,
                            $"Suite 1 (A{ascension}): 4th powered Attack stays capped at MaxTriggersPerTurn=3 (+{expectedBladeStr * 3}) in solo 1P");

                        // Powered Attack hitting Shield-Stamp rear does NOT trigger Blade Glyph
                        await DamageCmd.Attack(6m)
                            .FromCard(strike, null)
                            .Targeting(rear.Creature)
                            .WithNoAttackerAnim()
                            .Execute(Choice);
                        Check(!rear.Creature.HasPower<ThingsMisprintTempStrengthPower>() &&
                              rear.Creature.GetPowerAmount<StrengthPower>() == 0,
                            $"Suite 1 (A{ascension}): Attacking Shield-Stamp rear grants 0 Strength");

                        // Skill card (PlayIndex == 0) grants Shield-Stamp rear +3/+4 Block; Blade-Stamp front gets 0
                        await FireMisprintCardPlayAsync(state, player, defend, playIndex: 0, playCount: 1);
                        Check(rear.Creature.Block == expectedShieldBlk && front.Creature.Block == 0,
                            $"Suite 1 (A{ascension}): Skill PlayIndex=0 grants rear +{expectedShieldBlk} Block (front=0)");

                        // Attack card does NOT grant Block to Shield-Stamp rear
                        await FireMisprintCardPlayAsync(state, player, strike, target: rear.Creature, playIndex: 0, playCount: 1);
                        Check(rear.Creature.Block == expectedShieldBlk,
                            $"Suite 1 (A{ascension}): Attack card does NOT grant Block to Shield-Stamp rear");

                        // Skill replay (PlayIndex == 1) does NOT double-trigger Shield Glyph
                        await FireMisprintCardPlayAsync(state, player, defend, playIndex: 1, playCount: 2);
                        Check(rear.Creature.Block == expectedShieldBlk,
                            $"Suite 1 (A{ascension}): Skill replay PlayIndex=1 does NOT double-trigger Shield Glyph");

                        // Enemy Turn 1: front TYPE_SLAM deals base + boosted Strength; rear PROOF_PRESS deals dmg + Block
                        int hpStartT1 = player.Creature.CurrentHp;
                        int frontDealtT1 = 0;
                        int rearDealtT1 = 0;
                        int hpAfterFrontT1 = hpStartT1;
                        await StepMisprintEnemyTurnAsync(state, [front, rear], acted =>
                        {
                            if (ReferenceEquals(acted, front))
                            {
                                frontDealtT1 = hpStartT1 - player.Creature.CurrentHp;
                                hpAfterFrontT1 = player.Creature.CurrentHp;
                            }
                            else if (ReferenceEquals(acted, rear))
                            {
                                rearDealtT1 = hpAfterFrontT1 - player.Creature.CurrentHp;
                            }
                        });

                        int expectedBoostedSlam = expectedTypeSlam + expectedBladeStr * 3;
                        Check(frontDealtT1 == expectedBoostedSlam,
                            $"Suite 1 (A{ascension}): T1 front boosted TYPE_SLAM dealt {frontDealtT1} (expected {expectedBoostedSlam})");
                        Check(rearDealtT1 == expectedProofDmg && rear.Creature.Block == expectedProofBlk,
                            $"Suite 1 (A{ascension}): T1 rear PROOF_PRESS dealt {rearDealtT1} (expected {expectedProofDmg}) & gained {rear.Creature.Block} Block (expected {expectedProofBlk})");

                        // End of Enemy Turn 1: Temp Strength removed & Strength reverted to 0; BOTH imps flip stamps!
                        Check(!front.Creature.HasPower<ThingsMisprintTempStrengthPower>() &&
                              front.Creature.GetPowerAmount<StrengthPower>() == 0,
                            $"Suite 1 (A{ascension}): T1 end reverted front TempStr & Strength back to 0");
                        Check(front.IsShieldStamp &&
                              front.Creature.GetPowerAmount<ThingsShieldTypeStampPower>() == expectedShieldBlk &&
                              !front.Creature.HasPower<ThingsBladeTypeStampPower>(),
                            $"Suite 1 (A{ascension}): T1 end flipped front Blade -> Shield ({expectedShieldBlk})");
                        Check(rear.IsBladeStamp &&
                              rear.Creature.GetPowerAmount<ThingsBladeTypeStampPower>() == expectedBladeStr &&
                              !rear.Creature.HasPower<ThingsShieldTypeStampPower>(),
                            $"Suite 1 (A{ascension}): T1 end flipped rear Shield -> Blade ({expectedBladeStr})");
                        Check(front.NextMove.Id == ThingsMisprintTypeImp.ProofPressMoveId &&
                              rear.NextMove.Id == ThingsMisprintTypeImp.InkRollerMoveId,
                            $"Suite 1 (A{ascension}): T2 staggered cycle advanced (front={front.NextMove.Id}, rear={rear.NextMove.Id})");

                        // Turn 2: Verify flipped roles!
                        // Hitting rear (now Blade-Stamp) triggers Blade Glyph; hitting front (now Shield-Stamp) does not.
                        await DamageCmd.Attack(12m)
                            .FromCard(strike, null)
                            .Targeting(rear.Creature)
                            .WithNoAttackerAnim()
                            .Execute(Choice);
                        Check(rear.Creature.GetPowerAmount<ThingsMisprintTempStrengthPower>() == expectedBladeStr &&
                              rear.Creature.GetPowerAmount<StrengthPower>() == expectedBladeStr,
                            $"Suite 1 (A{ascension}): T2 hitting flipped rear triggers Blade Glyph (+{expectedBladeStr} Str)");

                        await DamageCmd.Attack(6m)
                            .FromCard(strike, null)
                            .Targeting(front.Creature)
                            .WithNoAttackerAnim()
                            .Execute(Choice);
                        Check(!front.Creature.HasPower<ThingsMisprintTempStrengthPower>() &&
                              front.Creature.GetPowerAmount<StrengthPower>() == 0,
                            $"Suite 1 (A{ascension}): T2 hitting flipped front (Shield) grants 0 Str");

                        // Playing Skill now gives front (Shield-Stamp) Block; rear (Blade-Stamp) gets 0 extra Block.
                        int rearBlockBeforeT2Skill = rear.Creature.Block;
                        await FireMisprintCardPlayAsync(state, player, defend, playIndex: 0, playCount: 1);
                        Check(front.Creature.Block == expectedShieldBlk && rear.Creature.Block == rearBlockBeforeT2Skill,
                            $"Suite 1 (A{ascension}): T2 Skill grants flipped front +{expectedShieldBlk} Block (rear unchanged={rear.Creature.Block})");

                        // Enemy Turn 2: rear boosted INK_ROLLER deals (base + Str) * 2, then reverts & flips back!
                        int hpStartT2 = player.Creature.CurrentHp;
                        int rearDealtT2 = 0;
                        int hpAfterFrontT2 = hpStartT2;
                        await StepMisprintEnemyTurnAsync(state, [front, rear], acted =>
                        {
                            if (ReferenceEquals(acted, front))
                                hpAfterFrontT2 = player.Creature.CurrentHp;
                            else if (ReferenceEquals(acted, rear))
                                rearDealtT2 = hpAfterFrontT2 - player.Creature.CurrentHp;
                        });

                        int expectedBoostedRoller = (expectedInkRollerDmg + expectedBladeStr) * ThingsMisprintTypeImp.InkRollerHits;
                        Check(rearDealtT2 == expectedBoostedRoller,
                            $"Suite 1 (A{ascension}): T2 rear boosted INK_ROLLER dealt {rearDealtT2} (expected {expectedBoostedRoller})");
                        Check(!rear.Creature.HasPower<ThingsMisprintTempStrengthPower>() &&
                              rear.Creature.GetPowerAmount<StrengthPower>() == 0,
                            $"Suite 1 (A{ascension}): T2 end reverted rear TempStr & Strength back to 0");
                        Check(front.IsBladeStamp && front.Creature.HasPower<ThingsBladeTypeStampPower>() &&
                              rear.IsShieldStamp && rear.Creature.HasPower<ThingsShieldTypeStampPower>(),
                            $"Suite 1 (A{ascension}): T2 end flipped stamps back (front=Blade, rear=Shield)");
                        Check(front.NextMove.Id == ThingsMisprintTypeImp.InkRollerMoveId &&
                              rear.NextMove.Id == ThingsMisprintTypeImp.TypeSlamMoveId,
                            $"Suite 1 (A{ascension}): T3 cycle wrapped cleanly (front={front.NextMove.Id}, rear={rear.NextMove.Id})");
                    }
                    finally
                    {
                        DeactivateSyntheticCombat();
                    }
                }
            }
            finally
            {
                harmony1.UnpatchAll(harmony1.Id);
            }
        }
        GD.Print("[MisprintTypeImps] Suite 1 (Solo A0 & A9+ Mechanics, Stacking, Unpowered/Replay Guards, Revert & Flip): PASS");

        // =========================================================================
        // SUITE 2 — 1v1 Survivor & 4-Player Multiplayer
        // =========================================================================
        {
            var harmony2 = new Harmony("ThingsMisprintTypeImps.Suite2");
            PatchMisprintProbeHarmony(harmony2, includeTimingHooks: false);
            try
            {
                // 2A. 1v1 Survivor: kill front imp -> rear survivor flips stamps cleanly across consecutive turns
                {
                    var (state, front, rear) = BuildMisprintTypeImpsScenario(playerCount: 1, ascension: 0, seed: "misprint-survivor");
                    try
                    {
                        await StartMisprintCombatAsync(state, front, rear);
                        Player player = state.Players[0];
                        CardModel strike = player.PlayerCombatState!.AllCards.OfType<StrikeIronclad>().First();

                        await CreatureCmd.Kill(front.Creature, force: true);
                        Check(!front.Creature.IsAlive && rear.Creature.IsAlive,
                            "Suite 2A: front imp killed, rear imp survives");
                        Check(rear.IsShieldStamp, "Suite 2A: surviving rear starts as Shield-Stamp");

                        // Turn 1 end: rear Shield -> Blade
                        await StepMisprintEnemyTurnAsync(state, [front, rear]);
                        Check(rear.IsBladeStamp && rear.Creature.HasPower<ThingsBladeTypeStampPower>() &&
                              !rear.Creature.HasPower<ThingsShieldTypeStampPower>(),
                            "Suite 2A: surviving rear flipped Shield -> Blade cleanly after T1");

                        // Turn 2: hit rear -> Temp Strength +2 -> Turn 2 end reverts & flips Blade -> Shield
                        await DamageCmd.Attack(12m)
                            .FromCard(strike, null)
                            .Targeting(rear.Creature)
                            .WithNoAttackerAnim()
                            .Execute(Choice);
                        Check(rear.Creature.GetPowerAmount<ThingsMisprintTempStrengthPower>() == 2 &&
                              rear.Creature.GetPowerAmount<StrengthPower>() == 2,
                            "Suite 2A: surviving rear Blade Glyph grants +2 TempStr");

                        await StepMisprintEnemyTurnAsync(state, [front, rear]);
                        Check(!rear.Creature.HasPower<ThingsMisprintTempStrengthPower>() &&
                              rear.Creature.GetPowerAmount<StrengthPower>() == 0 &&
                              rear.IsShieldStamp && rear.Creature.HasPower<ThingsShieldTypeStampPower>(),
                            "Suite 2A: surviving rear reverted TempStr and flipped Blade -> Shield after T2");

                        // Turn 3 end: flips Shield -> Blade again
                        await StepMisprintEnemyTurnAsync(state, [front, rear]);
                        Check(rear.IsBladeStamp && rear.Creature.HasPower<ThingsBladeTypeStampPower>(),
                            "Suite 2A: surviving rear flipped Shield -> Blade again after T3");
                    }
                    finally
                    {
                        DeactivateSyntheticCombat();
                    }
                }

                // 2B. 4-Player Co-op Combat: HP scaling, multi-player Attack/Skill triggers, revert & flip
                {
                    var (state, front, rear) = BuildMisprintTypeImpsScenario(
                        playerCount: 4,
                        ascension: 0,
                        seed: "misprint-4p-coop",
                        mixedCharacters: true);
                    try
                    {
                        await StartMisprintCombatAsync(state, front, rear);

                        int expectedMin4P = (int)Creature.ScaleHpForMultiplayer(front.MinInitialHp, state.Encounter, 4, state.RunState.CurrentActIndex);
                        int expectedMax4P = (int)Creature.ScaleHpForMultiplayer(front.MaxInitialHp, state.Encounter, 4, state.RunState.CurrentActIndex);
                        Check(front.Creature.MaxHp >= expectedMin4P && front.Creature.MaxHp <= expectedMax4P &&
                              rear.Creature.MaxHp >= expectedMin4P && rear.Creature.MaxHp <= expectedMax4P &&
                              front.Creature.MaxHp > front.MaxInitialHp,
                            $"Suite 2B: 4P HP scaling applied (front={front.Creature.MaxHp}, rear={rear.Creature.MaxHp}, expected {expectedMin4P}..{expectedMax4P})");
                        Check(front.Creature.GetPowerAmount<ThingsBladeTypeStampPower>() == 2 &&
                              rear.Creature.GetPowerAmount<ThingsShieldTypeStampPower>() == 3,
                            "Suite 2B: stamp power amounts do NOT scale in 4P multiplayer (Blade=2, Shield=3)");

                        Player p1 = state.Players[0];
                        Player p2 = state.Players[1];
                        Player p3 = state.Players[2];
                        Player p4 = state.Players[3];
                        CardModel p1Atk = p1.PlayerCombatState!.AllCards.First(c => c.Type == CardType.Attack);
                        CardModel p2Atk = p2.PlayerCombatState!.AllCards.First(c => c.Type == CardType.Attack);
                        CardModel p3Atk = p3.PlayerCombatState!.AllCards.First(c => c.Type == CardType.Attack);
                        CardModel p4Atk = p4.PlayerCombatState!.AllCards.First(c => c.Type == CardType.Attack);
                        CardModel p3Skill = p3.PlayerCombatState!.AllCards.First(c => c.Type == CardType.Skill);
                        CardModel p4Skill = p4.PlayerCombatState!.AllCards.First(c => c.Type == CardType.Skill);

                        // Attacks in 4P trigger Blade Glyph up to MaxTriggersPerTurn (3 -> +6 A0) and cap thereafter
                        await DamageCmd.Attack(6m)
                            .FromCard(p1Atk, null)
                            .Targeting(front.Creature)
                            .WithNoAttackerAnim()
                            .Execute(Choice);
                        Check(front.Creature.GetPowerAmount<ThingsMisprintTempStrengthPower>() == 2 &&
                              front.Creature.GetPowerAmount<StrengthPower>() == 2,
                            "Suite 2B: 4P Player 1 attack triggers front Blade Glyph (+2)");

                        await DamageCmd.Attack(6m)
                            .FromCard(p2Atk, null)
                            .Targeting(front.Creature)
                            .WithNoAttackerAnim()
                            .Execute(Choice);
                        Check(front.Creature.GetPowerAmount<ThingsMisprintTempStrengthPower>() == 4 &&
                              front.Creature.GetPowerAmount<StrengthPower>() == 4,
                            "Suite 2B: 4P Player 2 attack stacks front Blade Glyph (+4)");

                        await DamageCmd.Attack(6m)
                            .FromCard(p3Atk, null)
                            .Targeting(front.Creature)
                            .WithNoAttackerAnim()
                            .Execute(Choice);
                        Check(front.Creature.GetPowerAmount<ThingsMisprintTempStrengthPower>() == 6 &&
                              front.Creature.GetPowerAmount<StrengthPower>() == 6,
                            "Suite 2B: 4P Player 3 attack stacks front Blade Glyph to multiplayer cap (+6)");

                        await DamageCmd.Attack(6m)
                            .FromCard(p4Atk, null)
                            .Targeting(front.Creature)
                            .WithNoAttackerAnim()
                            .Execute(Choice);
                        Check(front.Creature.GetPowerAmount<ThingsMisprintTempStrengthPower>() == 6 &&
                              front.Creature.GetPowerAmount<StrengthPower>() == 6,
                            "Suite 2B: 4P Player 4 attack stays capped at MaxTriggersPerTurn=3 (+6)");

                        // Skills from Player 3 and Player 4 both trigger Shield Glyph on rear (unpowered +3 each)
                        await FireMisprintCardPlayAsync(state, p3, p3Skill, playIndex: 0, playCount: 1);
                        Check(rear.Creature.Block == 3, $"Suite 2B: 4P Player 3 skill grants rear +3 Block (got {rear.Creature.Block})");
                        await FireMisprintCardPlayAsync(state, p4, p4Skill, playIndex: 0, playCount: 1);
                        Check(rear.Creature.Block == 6, $"Suite 2B: 4P Player 4 skill stacks rear Block to 6 (got {rear.Creature.Block})");

                        int[] hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();
                        await StepMisprintEnemyTurnAsync(state, [front, rear]);
                        // Every living player took front capped boosted TYPE_SLAM (13+6=19) + rear PROOF_PRESS (8) = 27
                        for (int i = 0; i < state.PlayerCreatures.Count; i++)
                        {
                            int lost = hpBefore[i] - state.PlayerCreatures[i].CurrentHp;
                            Check(lost == 27, $"Suite 2B: 4P player[{i}] took 27 dmg (19+8), got {lost}");
                        }

                        decimal blockFactor = 4m * ProbeRuntimeApi.MultiplayerScaling(state.Encounter, state.RunState.CurrentActIndex);
                        int expectedRearBlock4P = (int)(rear.ProofPressBlock * blockFactor);
                        Check(rear.Creature.Block == expectedRearBlock4P,
                            $"Suite 2B: 4P rear Proof Press Block scaled to {expectedRearBlock4P} (got {rear.Creature.Block})");
                        Check(!front.Creature.HasPower<ThingsMisprintTempStrengthPower>() &&
                              front.Creature.GetPowerAmount<StrengthPower>() == 0 &&
                              front.IsShieldStamp && rear.IsBladeStamp,
                            "Suite 2B: 4P enemy turn end cleanly reverted front TempStr and flipped both stamps");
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
        GD.Print("[MisprintTypeImps] Suite 2 (1v1 Survivor & 4-Player Multiplayer): PASS");

        // =========================================================================
        // SUITE 3 — Spine Animation Timing Parity (Normal, Fast, Instant)
        // =========================================================================
        var timingResults = new List<object>();
        {
            var room = new CaveGodProbeRoom();
            AddChild(room);
            ActionRoom = room;
            var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;

            var harmony3 = new Harmony("ThingsMisprintTypeImps.Suite3");
            PatchMisprintProbeHarmony(harmony3, includeTimingHooks: true);

            MethodInfo typeSlamMethod = typeof(ThingsMisprintTypeImp).GetMethod("TypeSlamMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo inkRollerMethod = typeof(ThingsMisprintTypeImp).GetMethod("InkRollerMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo proofPressMethod = typeof(ThingsMisprintTypeImp).GetMethod("ProofPressMove", BindingFlags.Instance | BindingFlags.NonPublic)!;

            try
            {
                foreach (FastModeType mode in new[] { FastModeType.Normal, FastModeType.Fast, FastModeType.Instant })
                {
                    var (state, front, rear) = BuildMisprintTypeImpsScenario(
                        playerCount: 1,
                        ascension: 0,
                        seed: $"misprint-timing-{mode}");

                    var frontNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(frontNc, front.Creature);
                    var frontVis = GD.Load<PackedScene>(MisprintVisualsScenePath).Instantiate<NCreatureVisuals>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(frontNc, frontVis);

                    ActionRoom = null;
                    nodes.Clear();
                    nodes.Add(frontNc);
                    room.AddChild(frontNc);
                    for (int f = 0; f < 3; f++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    ActionRoom = room;

                    var sprite = frontVis.GetNode<Node2D>("Visuals");
                    sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                    ActionSprites = [sprite];
                    MisprintTimedTarget = front.Creature;
                    MisprintTimedSprite = sprite;

                    var animator = (CreatureAnimator)typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(frontNc)!;
                    foreach (string trig in new[]
                    {
                        CreatureAnimator.idleTrigger,
                        CreatureAnimator.attackTrigger,
                        CreatureAnimator.castTrigger,
                        CreatureAnimator.hitTrigger,
                        CreatureAnimator.deathTrigger,
                        CreatureAnimator.powerUpTrigger,
                        ThingsMisprintTypeImp.RollerTrigger,
                        ThingsMisprintTypeImp.PressTrigger,
                        ThingsMisprintTypeImp.SwapToShieldTrigger,
                        ThingsMisprintTypeImp.SwapToBladeTrigger,
                    })
                    {
                        Check(animator.HasTrigger(trig), $"Suite 3 ({mode}): animator exposes trigger '{trig}'");
                    }

                    SaveManager.Instance.PrefsSave.FastMode = mode;
                    await StartMisprintCombatAsync(state, front, rear);

                    Creature playerCreature = state.PlayerCreatures[0];
                    IReadOnlyList<Creature> targets = [playerCreature];

                    // 3a. TypeSlamMove (Blade stance -> "attack" @ TypeSlamContact)
                    {
                        animator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        ActionClock = 0;
                        MisprintAttackCommands = 0;
                        MisprintHitEvents.Clear();
                        int hp0 = playerCreature.CurrentHp;

                        await (Task)typeSlamMethod.Invoke(front, [targets])!;

                        Check(hp0 - playerCreature.CurrentHp == front.TypeSlamDamage,
                            $"Suite 3 ({mode}): Blade TypeSlam dealt {front.TypeSlamDamage} dmg");
                        Check(MisprintAttackCommands == 1 && MisprintHitEvents.Count == 1 &&
                              MisprintHitEvents[0].clip == "attack" &&
                              Math.Abs(MisprintHitEvents[0].time - ThingsMisprintTypeImp.TypeSlamContact) < 0.03f,
                            $"Suite 3 ({mode}): Blade TypeSlam hit at {MisprintHitEvents.FirstOrDefault().clip}@{MisprintHitEvents.FirstOrDefault().time:F3} (expected attack@{ThingsMisprintTypeImp.TypeSlamContact:F3})");
                        AssertMisprintClipCompleted(sprite, "attack", "idle_loop", $"TypeSlam/Blade/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), move = "TypeSlam_Blade", clip = MisprintHitEvents[0].clip, hitTime = Math.Round(MisprintHitEvents[0].time, 3) });
                    }

                    // 3b. InkRollerMove (Blade stance -> "roller" @ RollerFirstContact, 2 hits)
                    {
                        animator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        ActionClock = 0;
                        MisprintAttackCommands = 0;
                        MisprintHitEvents.Clear();
                        int hp0 = playerCreature.CurrentHp;

                        await (Task)inkRollerMethod.Invoke(front, [targets])!;

                        Check(hp0 - playerCreature.CurrentHp == front.InkRollerDamage * ThingsMisprintTypeImp.InkRollerHits,
                            $"Suite 3 ({mode}): Blade InkRoller dealt {front.InkRollerDamage * ThingsMisprintTypeImp.InkRollerHits} dmg (2 hits)");
                        Check(MisprintAttackCommands == 1 && MisprintHitEvents.Count == ThingsMisprintTypeImp.InkRollerHits &&
                              MisprintHitEvents[0].clip == "roller" &&
                              Math.Abs(MisprintHitEvents[0].time - ThingsMisprintTypeImp.RollerFirstContact) < 0.03f &&
                              MisprintHitEvents[1].clip == "roller" &&
                              MisprintHitEvents[1].time >= MisprintHitEvents[0].time - 0.005f,
                            $"Suite 3 ({mode}): Blade InkRoller hits={string.Join(",", MisprintHitEvents.Select(h => $"{h.clip}@{h.time:F3}"))}");
                        AssertMisprintClipCompleted(sprite, "roller", "idle_loop", $"InkRoller/Blade/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), move = "InkRoller_Blade", hits = MisprintHitEvents.Select(h => new { h.clip, time = Math.Round(h.time, 3) }).ToArray() });
                    }

                    // 3c. ProofPressMove (Blade stance -> "press" @ ProofPressContact, hit + Block)
                    {
                        animator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        ActionClock = 0;
                        MisprintAttackCommands = 0;
                        MisprintHitEvents.Clear();
                        MisprintBlockEvents.Clear();
                        int hp0 = playerCreature.CurrentHp;
                        int blk0 = front.Creature.Block;

                        await (Task)proofPressMethod.Invoke(front, [targets])!;

                        Check(hp0 - playerCreature.CurrentHp == front.ProofPressDamage &&
                              front.Creature.Block - blk0 == front.ProofPressBlock,
                            $"Suite 3 ({mode}): Blade ProofPress dealt {front.ProofPressDamage} dmg & +{front.ProofPressBlock} Block");
                        Check(MisprintAttackCommands == 1 && MisprintHitEvents.Count == 1 &&
                              MisprintHitEvents[0].clip == "press" &&
                              Math.Abs(MisprintHitEvents[0].time - ThingsMisprintTypeImp.ProofPressContact) < 0.03f,
                            $"Suite 3 ({mode}): Blade ProofPress hit at {MisprintHitEvents.FirstOrDefault().clip}@{MisprintHitEvents.FirstOrDefault().time:F3}");
                        Check(MisprintBlockEvents.Count == 1 && MisprintBlockEvents[0].amount == front.ProofPressBlock &&
                              MisprintBlockEvents[0].clip == "press",
                            $"Suite 3 ({mode}): Blade ProofPress block applied during 'press'");
                        AssertMisprintClipCompleted(sprite, "press", "idle_loop", $"ProofPress/Blade/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), move = "ProofPress_Blade", clip = MisprintHitEvents[0].clip, hitTime = Math.Round(MisprintHitEvents[0].time, 3) });
                    }

                    // 3d. FlipStampAsync (Blade -> Shield: "swap_to_shield" @ SwapSnapMoment -> settles into "idle_shield")
                    {
                        animator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        MisprintPowerEvents.Clear();

                        await front.FlipStampAsync(Choice);

                        Check(front.IsShieldStamp && front.Creature.HasPower<ThingsShieldTypeStampPower>() &&
                              !front.Creature.HasPower<ThingsBladeTypeStampPower>(),
                            $"Suite 3 ({mode}): FlipStampAsync switched front Blade -> Shield");
                        Check(MisprintPowerEvents.Count == 1 &&
                              MisprintPowerEvents[0].power == nameof(ThingsShieldTypeStampPower) &&
                              MisprintPowerEvents[0].clip == "swap_to_shield" &&
                              Math.Abs(MisprintPowerEvents[0].time - ThingsMisprintTypeImp.SwapSnapMoment) < 0.03f,
                            $"Suite 3 ({mode}): swap_to_shield applied power at {MisprintPowerEvents.FirstOrDefault().clip}@{MisprintPowerEvents.FirstOrDefault().time:F3} (expected {ThingsMisprintTypeImp.SwapSnapMoment:F3})");
                        AssertMisprintClipCompleted(sprite, "swap_to_shield", "idle_shield", $"FlipToShield/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), move = "FlipToShield", clip = MisprintPowerEvents[0].clip, snapTime = Math.Round(MisprintPowerEvents[0].time, 3) });
                    }

                    // 3e. Shield-stance moves ("attack_shield", "roller_shield", "press_shield") & FlipStampAsync back to Blade
                    {
                        animator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        MisprintAttackCommands = 0;
                        MisprintHitEvents.Clear();
                        await (Task)typeSlamMethod.Invoke(front, [targets])!;
                        Check(MisprintHitEvents.Count == 1 && MisprintHitEvents[0].clip == "attack_shield" &&
                              Math.Abs(MisprintHitEvents[0].time - ThingsMisprintTypeImp.TypeSlamContact) < 0.03f,
                            $"Suite 3 ({mode}): Shield TypeSlam played 'attack_shield' @ {MisprintHitEvents.FirstOrDefault().time:F3}");
                        AssertMisprintClipCompleted(sprite, "attack_shield", "idle_shield", $"TypeSlam/Shield/{mode}");

                        animator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        MisprintAttackCommands = 0;
                        MisprintHitEvents.Clear();
                        await (Task)inkRollerMethod.Invoke(front, [targets])!;
                        Check(MisprintHitEvents.Count == ThingsMisprintTypeImp.InkRollerHits &&
                              MisprintHitEvents[0].clip == "roller_shield" &&
                              Math.Abs(MisprintHitEvents[0].time - ThingsMisprintTypeImp.RollerFirstContact) < 0.03f,
                            $"Suite 3 ({mode}): Shield InkRoller played 'roller_shield' @ {MisprintHitEvents.FirstOrDefault().time:F3}");
                        AssertMisprintClipCompleted(sprite, "roller_shield", "idle_shield", $"InkRoller/Shield/{mode}");

                        animator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        MisprintAttackCommands = 0;
                        MisprintHitEvents.Clear();
                        await (Task)proofPressMethod.Invoke(front, [targets])!;
                        Check(MisprintHitEvents.Count == 1 && MisprintHitEvents[0].clip == "press_shield" &&
                              Math.Abs(MisprintHitEvents[0].time - ThingsMisprintTypeImp.ProofPressContact) < 0.03f,
                            $"Suite 3 ({mode}): Shield ProofPress played 'press_shield' @ {MisprintHitEvents.FirstOrDefault().time:F3}");
                        AssertMisprintClipCompleted(sprite, "press_shield", "idle_shield", $"ProofPress/Shield/{mode}");

                        // Verify hurt_shield trigger in Shield stance before flipping back to Blade
                        animator.SetTrigger(CreatureAnimator.hitTrigger);
                        AdvanceAction(0.10);
                        using (var hurtShieldTrack = new MegaSprite(sprite).GetAnimationState().GetCurrent(0))
                            Check(hurtShieldTrack != null && hurtShieldTrack.GetAnimationName() == "hurt_shield",
                                $"Suite 3 ({mode}): Shield Hit trigger entered 'hurt_shield'");

                        // Flip Shield -> Blade ("swap_to_blade" @ SwapSnapMoment -> settles into "idle_loop")
                        animator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        MisprintPowerEvents.Clear();
                        await front.FlipStampAsync(Choice);
                        Check(front.IsBladeStamp && front.Creature.HasPower<ThingsBladeTypeStampPower>(),
                            $"Suite 3 ({mode}): FlipStampAsync switched front Shield -> Blade");
                        Check(MisprintPowerEvents.Count == 1 &&
                              MisprintPowerEvents[0].power == nameof(ThingsBladeTypeStampPower) &&
                              MisprintPowerEvents[0].clip == "swap_to_blade" &&
                              Math.Abs(MisprintPowerEvents[0].time - ThingsMisprintTypeImp.SwapSnapMoment) < 0.03f,
                            $"Suite 3 ({mode}): swap_to_blade applied power at {MisprintPowerEvents.FirstOrDefault().clip}@{MisprintPowerEvents.FirstOrDefault().time:F3}");
                        AssertMisprintClipCompleted(sprite, "swap_to_blade", "idle_loop", $"FlipToBlade/{mode}");

                        // Verify hurt & die triggers switch clips cleanly
                        animator.SetTrigger(CreatureAnimator.hitTrigger);
                        AdvanceAction(0.10);
                        using (var hurtTrack = new MegaSprite(sprite).GetAnimationState().GetCurrent(0))
                            Check(hurtTrack != null && hurtTrack.GetAnimationName() == "hurt",
                                $"Suite 3 ({mode}): Hit trigger entered 'hurt'");

                        animator.SetTrigger(CreatureAnimator.deathTrigger);
                        AdvanceAction(0.15);
                        using (var dieTrack = new MegaSprite(sprite).GetAnimationState().GetCurrent(0))
                            Check(dieTrack != null && dieTrack.GetAnimationName() == "die",
                                $"Suite 3 ({mode}): Dead trigger entered 'die'");
                    }

                    // Clean up this mode's creature node before resetting synthetic combat
                    nodes.Clear();
                    ActionSprites = [];
                    MisprintTimedTarget = null;
                    MisprintTimedSprite = null;
                    ActionRoom = null;
                    frontNc.QueueFree();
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
                MisprintTimedTarget = null;
                MisprintTimedSprite = null;
                room.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                DeactivateSyntheticCombat();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        GD.Print("[MisprintTypeImps] Suite 3 (Spine Animation Timing Parity Normal/Fast/Instant): PASS");

        File.WriteAllLines(Path.Combine(output, "checks.txt"), checks);
        File.WriteAllText(Path.Combine(output, "summary.json"),
            JsonSerializer.Serialize(new
            {
                result = "PASS",
                assertions = checks.Count,
                requiredSpineClips = MisprintRequiredSpineClips,
                timing = timingResults,
            }, new JsonSerializerOptions { WriteIndented = true }));

        GD.Print($"ThingsMisprintTypeImp action regression: PASS ({checks.Count} assertions)");
    }

    // =========================================================================
    // Shared Live Infinite Library Stage Builder (4-Player Left Lineup + Both Imps)
    // =========================================================================
    private sealed class MisprintLiveStage
    {
        public required SubViewport Viewport { get; init; }
        public required CaveGodProbeRoom Room { get; init; }
        public required NJourneyLibraryBackground Background { get; init; }
        public required Control VfxLayer { get; init; }
        public required CombatState State { get; init; }
        public required ThingsMisprintTypeImp Front { get; init; }
        public required ThingsMisprintTypeImp Rear { get; init; }
        public required List<NCreature> AllNodes { get; init; }
        public required List<NCreature> HeroNodes { get; init; }
        public required List<(Node2D sprite, GodotObject animState, GodotObject skel)> HeroRigs { get; init; }
        public required NCreature FrontNode { get; init; }
        public required NCreature RearNode { get; init; }
        public required (Node2D sprite, GodotObject animState, GodotObject skel) FrontRig { get; init; }
        public required (Node2D sprite, GodotObject animState, GodotObject skel) RearRig { get; init; }
        public required Harmony Harmony { get; init; }
        public required Action RefreshDisplays { get; init; }
        public float LibraryTime { get; set; } = 2.0f;
        public float LibraryAscent { get; set; } = 0.08f;

        public Vector2 AnchorOf(NCreature nc)
        {
            Vector2 vfxPos = nc.VfxSpawnPosition;
            return vfxPos.LengthSquared() > 1f ? vfxPos : nc.GlobalPosition + new Vector2(0f, -110f);
        }

        public void AdvanceLibrary(float dt)
        {
            LibraryTime += dt;
            LibraryAscent = (LibraryAscent + dt * 0.055f) % 1000.0f;
            Background.SetDeterministicState(LibraryTime, LibraryAscent);
        }

        public void StepRigsAndVfx(float dt)
        {
            foreach (var rig in HeroRigs)
                rig.sprite.Call("update_skeleton", dt);
            FrontRig.sprite.Call("update_skeleton", dt);
            RearRig.sprite.Call("update_skeleton", dt);

            foreach (Node child in VfxLayer.GetChildren())
            {
                if (child is NMisprintStampVfx fx && GodotObject.IsInstanceValid(fx))
                    fx.Advance(dt);
            }
            AdvanceLibrary(dt);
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

    private async Task<MisprintLiveStage> CreateMisprintLiveStageAsync(string tag, string seed)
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

        var (state, front, rear) = BuildMisprintTypeImpsScenario(
            playerCount: 4,
            ascension: 0,
            seed: seed,
            mixedCharacters: true);

        // Set realistic hero HP values for authentic 4-player combat HUD bars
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

        var bgAssets = new BackgroundAssets("things_misprint_type_imps_weak", new Rng(777UL));
        var rawBg = NCombatBackground.Create(bgAssets);
        if (rawBg is not NJourneyLibraryBackground bg)
            throw new InvalidOperationException(
                $"Expected NJourneyLibraryBackground for things_misprint_type_imps_weak, got {rawBg?.GetType().Name}");
        float fitScale = (1080f / NJourneyLibraryBackground.NominalHeight) * NThingsBackgroundViewportFitter.OverscanMargin;
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = new Vector2(fitScale, fitScale);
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
            ZIndex = 42,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        room.AddChild(vfxLayer);

        // Read exact slot positions from the real encounter scene
        Vector2 frontSlotPos = new(1195f, 760f);
        Vector2 rearSlotPos = new(1595f, 748f);
        {
            Node encScene = GD.Load<PackedScene>(MisprintEncounterScenePath)!.Instantiate();
            if (encScene.GetNodeOrNull<Marker2D>("imp_front") is { } mFront)
                frontSlotPos = mFront.Position;
            if (encScene.GetNodeOrNull<Marker2D>("imp_rear") is { } mRear)
                rearSlotPos = mRear.Position;
            encScene.Free();
        }

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var harmony = new Harmony($"ThingsMisprintTypeImps.{tag}");
        PatchMisprintProbeHarmony(harmony, includeTimingHooks: false);

        // Detach ActionRoom while mounting NCreature nodes so _EnterTree skips live HUD hooks cleanly
        ActionRoom = null;

        var heroNodes = new List<NCreature>();
        foreach (Player p in state.Players)
        {
            var heroNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(heroNc, p.Creature);
            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(heroNc, p.Character.CreateVisuals());
            allyContainer.AddChild(heroNc);
            heroNodes.Add(heroNc);
            nodes.Add(heroNc);
        }
        NCombatRoom.PositionPlayersAndPets(heroNodes, state.Encounter!.GetCameraScaling(), state.Encounter.FullyCenterPlayers);

        NCreature MountImp(ThingsMisprintTypeImp imp, Vector2 pos)
        {
            var nc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(nc, imp.Creature);
            var vis = GD.Load<PackedScene>(MisprintVisualsScenePath).Instantiate<NCreatureVisuals>();
            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(nc, vis);
            nc.Position = pos;
            enemyContainer.AddChild(nc);
            nodes.Add(nc);
            return nc;
        }

        NCreature frontNc = MountImp(front, frontSlotPos);
        NCreature rearNc = MountImp(rear, rearSlotPos);

        for (int f = 0; f < 5; f++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        ActionRoom = room;

        foreach (ThingsMisprintTypeImp imp in new[] { front, rear })
        {
            await imp.BeforeCombatStart();
            await imp.AfterAddedToRoom();
            imp.SetUpForCombat();
            imp.Creature.OnSideSwitch();
            imp.RollMove(state.PlayerCreatures);
        }

        // Fire player turn-start hooks (e.g. Defect CrackedCore) with ActionRoom temporarily detached
        // so lightweight preview hero NOrbManagers do not attempt AddOrbAnim before slot instantiation.
        ActionRoom = null;
        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        ActionRoom = room;

        // Apply front/rear imp scale & cool-depth tint via real SetupSkins
        if (frontNc.Visuals.SpineBody is { } fSb && fSb.GetSkeleton() is { } fSkel)
            front.SetupSkins(fSb, fSkel);
        if (rearNc.Visuals.SpineBody is { } rSb && rSb.GetSkeleton() is { } rSkel)
            rear.SetupSkins(rSb, rSkel);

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
                MisprintLiveStage.TryPlayFirstAvailableClip(hRig, ["idle_loop", "idle"], loop: true, mix: 0f, startTime: i * 0.37f);
                hRig.sprite.Call("update_skeleton", 0.001f);
                heroRigs.Add(hRig);
            }
        }

        var frontRig = TrySetupManualRig(frontNc)
            ?? throw new InvalidOperationException("Front MisprintTypeImp missing SpineSprite");
        var rearRig = TrySetupManualRig(rearNc)
            ?? throw new InvalidOperationException("Rear MisprintTypeImp missing SpineSprite");

        MisprintLiveStage.PlayClip(frontRig, "idle_loop", loop: true, mix: 0f, startTime: 0.0f);
        frontRig.sprite.Call("update_skeleton", 0.001f);
        MisprintLiveStage.PlayClip(rearRig, "idle_shield", loop: true, mix: 0f, startTime: 0.72f);
        rearRig.sprite.Call("update_skeleton", 0.001f);

        // Configure deterministic rotating Infinite Library background & bind all 6 actors (4 heroes + 2 imps)
        bg.SetProcess(false);
        bg.SetRotationSeed(10.0f);
        bg.SetInfiniteAscent(true, 0.036f);
        bg.SetDeterministicState(2.0f, 0.08f);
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

        return new MisprintLiveStage
        {
            Viewport = viewport,
            Room = room,
            Background = bg,
            VfxLayer = vfxLayer,
            State = state,
            Front = front,
            Rear = rear,
            AllNodes = nodes,
            HeroNodes = heroNodes,
            HeroRigs = heroRigs,
            FrontNode = frontNc,
            RearNode = rearNc,
            FrontRig = frontRig,
            RearRig = rearRig,
            Harmony = harmony,
            RefreshDisplays = RefreshDisplays,
        };
    }

    private async Task DisposeMisprintLiveStageAsync(MisprintLiveStage stage)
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
    // LIVE 1080p PREVIEW RENDERER (--misprint-type-imps-preview)
    // =========================================================================
    private async Task RenderMisprintTypeImpsPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = MisprintTypeImpsOutput(root, "preview");
        Directory.CreateDirectory(output);

        var stage = await CreateMisprintLiveStageAsync("PreviewRender", "misprint-preview-1080p");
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

            // Still 1: 01_idle_dual_stamps.png — Dual opposing stamps (Red Blade front + Blue Shield rear) + 4-player left lineup
            await StepSecAsync(0.25f);
            using Image shot01 = await CaptureStillAsync("01_idle_dual_stamps.png");

            // Still 2: 02_type_slam_impact.png — Front Type Slam impact @ 0.48s + crimson woodblock seal VFX on lead Ironclad + Inked Might (+2 Str)
            await PowerCmd.Apply<ThingsMisprintTempStrengthPower>(Choice, stage.Front.Creature, 2m, stage.Front.Creature, null, silent: true);
            MisprintLiveStage.PlayClip(stage.FrontRig, "attack", loop: false, chainLoop: "idle_loop", mix: 0f);
            await StepSecAsync(ThingsMisprintTypeImp.TypeSlamContact - 0.11f);
            NMisprintStampVfx.PlayAt(
                stage.VfxLayer,
                stage.AnchorOf(stage.HeroNodes[0]),
                isBlade: true,
                modeIndex: 0,
                addImmediately: true,
                manualStepOnly: true);
            NMisprintStampVfx.PlayAt(
                stage.VfxLayer,
                stage.AnchorOf(stage.FrontNode) + new Vector2(-38f, -66f),
                isBlade: true,
                modeIndex: 2,
                addImmediately: true,
                manualStepOnly: true);
            await StepSecAsync(0.11f);
            using Image shot02 = await CaptureStillAsync("02_type_slam_impact.png");

            // Still 3: 03_ink_roller_flurry.png — Rear Ink Roller flurry ("roller_shield") + cobalt stamp impact VFX + Front Proof Press Block
            stage.ClearVfx();
            await CreatureCmd.GainBlock(stage.Rear.Creature, 4m, ValueProp.Unpowered, null);
            await CreatureCmd.GainBlock(stage.Front.Creature, 8m, ValueProp.Move, null);
            MisprintLiveStage.PlayClip(stage.FrontRig, "press", loop: false, chainLoop: "idle_loop", mix: 0f);
            MisprintLiveStage.PlayClip(stage.RearRig, "roller_shield", loop: false, chainLoop: "idle_shield", mix: 0f);
            await StepSecAsync(ThingsMisprintTypeImp.RollerFirstContact);
            NMisprintStampVfx.PlayAt(
                stage.VfxLayer,
                stage.AnchorOf(stage.HeroNodes[1]),
                isBlade: false,
                modeIndex: 0,
                addImmediately: true,
                manualStepOnly: true);
            await StepSecAsync(0.13f);
            using Image shot03 = await CaptureStillAsync("03_ink_roller_flurry.png");

            // Still 4: 04_stamp_swap_midflip.png — Simultaneous dual Stamp Swap hop flip mid-air @ 0.36s with peak snap-flash diamond rings!
            stage.ClearVfx();
            if (stage.Front.Creature.GetPower<ThingsMisprintTempStrengthPower>() is { } tempStr)
            {
                await PowerCmd.Remove(tempStr);
                int curStr = stage.Front.Creature.GetPowerAmount<StrengthPower>();
                if (curStr != 0)
                    await PowerCmd.Apply<StrengthPower>(Choice, stage.Front.Creature, -curStr, stage.Front.Creature, null, silent: true);
            }
            MisprintLiveStage.PlayClip(stage.FrontRig, "swap_to_shield", loop: false, chainLoop: "idle_shield", mix: 0f);
            MisprintLiveStage.PlayClip(stage.RearRig, "swap_to_blade", loop: false, chainLoop: "idle_loop", mix: 0f);
            await StepSecAsync(ThingsMisprintTypeImp.SwapSnapMoment - 0.22f);
            NMisprintStampVfx.PlayAt(
                stage.VfxLayer,
                stage.AnchorOf(stage.FrontNode) + new Vector2(-10f, -78f),
                isBlade: false,
                modeIndex: 1,
                addImmediately: true,
                manualStepOnly: true);
            NMisprintStampVfx.PlayAt(
                stage.VfxLayer,
                stage.AnchorOf(stage.RearNode) + new Vector2(-10f, -74f),
                isBlade: true,
                modeIndex: 1,
                addImmediately: true,
                manualStepOnly: true);
            await StepSecAsync(0.22f);
            using Image shot04 = await CaptureStillAsync("04_stamp_swap_midflip.png");

            // Still 5: 05_swapped_and_die.png — Rear settled in swapped red Blade stance while Front collapses onto floor in die_shield!
            stage.ClearVfx();
            if (stage.Front.Creature.GetPower<ThingsBladeTypeStampPower>() is { } oldFrontBlade)
                await PowerCmd.Remove(oldFrontBlade);
            if (!stage.Front.Creature.HasPower<ThingsShieldTypeStampPower>())
                await PowerCmd.Apply<ThingsShieldTypeStampPower>(Choice, stage.Front.Creature, ThingsShieldTypeStampPower.BaseBlockGain, stage.Front.Creature, null, silent: true);
            if (stage.Rear.Creature.GetPower<ThingsShieldTypeStampPower>() is { } oldRearShield)
                await PowerCmd.Remove(oldRearShield);
            if (!stage.Rear.Creature.HasPower<ThingsBladeTypeStampPower>())
                await PowerCmd.Apply<ThingsBladeTypeStampPower>(Choice, stage.Rear.Creature, ThingsBladeTypeStampPower.BaseStrengthGain, stage.Rear.Creature, null, silent: true);

            MisprintLiveStage.PlayClip(stage.RearRig, "idle_loop", loop: true, mix: 0f, startTime: 0.30f);
            MisprintLiveStage.PlayClip(stage.FrontRig, "die_shield", loop: false, chainLoop: null, mix: 0f);
            stage.Front.Creature.SetCurrentHpInternal(0);
            await StepSecAsync(0.88f);
            using (await CaptureStillAsync("05_swapped_and_die.png")) { }

            // Compose crisp 1920x1080 2x2 4-panel contact sheet of flagship stills (01..04)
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
            // Crisp 4px dark charcoal crosshair divider between the 4 panels
            contactSheet.FillRect(new Rect2I(958, 0, 4, 1080), new Color(0.10f, 0.08f, 0.07f, 1f));
            contactSheet.FillRect(new Rect2I(0, 538, 1920, 4), new Color(0.10f, 0.08f, 0.07f, 1f));
            Assert(contactSheet.SavePng(Path.Combine(output, "contact_sheet_2x2.png")) == Error.Ok,
                "Failed to save contact_sheet_2x2.png");

            GD.Print($"ThingsMisprintTypeImp preview render: PASS (5 stills + contact_sheet_2x2.png -> {output})");
        }
        finally
        {
            await DisposeMisprintLiveStageAsync(stage);
        }
    }

    // =========================================================================
    // LIVE 20 FPS ANIMATED GIF FRAME RENDERER (--misprint-type-imps-gif)
    // =========================================================================
    private async Task RenderMisprintTypeImpsGif()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = MisprintTypeImpsOutput(root, "gif");
        string gifFramesDir = Path.Combine(output, "gif_frames");
        Directory.CreateDirectory(gifFramesDir);
        foreach (string old in Directory.GetFiles(gifFramesDir, "frame_*.png"))
            File.Delete(old);

        var stage = await CreateMisprintLiveStageAsync("GifRender", "misprint-gif-showcase");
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

            // 1. Idle Dual Stamps (1.00s = 20 frames): Red Blade Front + Blue Shield Rear in rotating Infinite Library
            await RecordSegmentAsync("idle_dual_stamps", 1.00f);

            // 2. Front Type Slam with Crimson Ink Seal VFX (1.30s = 26 frames)
            bool slamGlyphTriggered = false;
            bool slamImpactSpawned = false;
            MisprintLiveStage.PlayClip(stage.FrontRig, "attack", loop: false, chainLoop: "idle_loop", mix: 0.06f);
            await RecordSegmentAsync("front_type_slam", 1.30f, async t =>
            {
                if (!slamGlyphTriggered && t >= 0.08f)
                {
                    slamGlyphTriggered = true;
                    await PowerCmd.Apply<ThingsMisprintTempStrengthPower>(Choice, stage.Front.Creature, 2m, stage.Front.Creature, null, silent: true);
                    NMisprintStampVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.FrontNode) + new Vector2(-10f, -72f),
                        isBlade: true,
                        modeIndex: 2,
                        addImmediately: true,
                        manualStepOnly: true);
                }
                if (!slamImpactSpawned && t >= ThingsMisprintTypeImp.TypeSlamContact - 0.02f)
                {
                    slamImpactSpawned = true;
                    NMisprintStampVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.HeroNodes[0]),
                        isBlade: true,
                        modeIndex: 0,
                        addImmediately: true,
                        manualStepOnly: true);
                    stage.State.Players[0].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[0].Creature.CurrentHp - 15));
                    if (stage.HeroRigs.Count > 0)
                        MisprintLiveStage.TryPlayFirstAvailableClip(stage.HeroRigs[0], ["hurt", "hit"], loop: false, chainLoop: "idle_loop", mix: 0.05f);
                }
            });

            // 3. Rear Ink Roller Flurry with Dual Cobalt Seal Impacts (1.45s = 29 frames)
            bool rollerGlyphTriggered = false;
            bool rollerHit1Spawned = false;
            bool rollerHit2Spawned = false;
            MisprintLiveStage.PlayClip(stage.RearRig, "roller_shield", loop: false, chainLoop: "idle_shield", mix: 0.06f);
            await RecordSegmentAsync("rear_ink_roller", 1.45f, async t =>
            {
                if (!rollerGlyphTriggered && t >= 0.08f)
                {
                    rollerGlyphTriggered = true;
                    await CreatureCmd.GainBlock(stage.Rear.Creature, 4m, ValueProp.Unpowered, null);
                    NMisprintStampVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.RearNode) + new Vector2(-10f, -68f),
                        isBlade: false,
                        modeIndex: 2,
                        addImmediately: true,
                        manualStepOnly: true);
                }
                if (!rollerHit1Spawned && t >= ThingsMisprintTypeImp.RollerFirstContact - 0.02f)
                {
                    rollerHit1Spawned = true;
                    NMisprintStampVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.HeroNodes[0]) + new Vector2(12f, -10f),
                        isBlade: false,
                        modeIndex: 0,
                        addImmediately: true,
                        manualStepOnly: true);
                    stage.State.Players[0].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[0].Creature.CurrentHp - 5));
                }
                if (!rollerHit2Spawned && t >= ThingsMisprintTypeImp.RollerSecondContact - 0.02f)
                {
                    rollerHit2Spawned = true;
                    Vector2 hit2Pos = stage.HeroNodes.Count > 1
                        ? stage.AnchorOf(stage.HeroNodes[1])
                        : stage.AnchorOf(stage.HeroNodes[0]) + new Vector2(-18f, 12f);
                    NMisprintStampVfx.PlayAt(
                        stage.VfxLayer,
                        hit2Pos,
                        isBlade: false,
                        modeIndex: 0,
                        addImmediately: true,
                        manualStepOnly: true);
                    if (stage.State.Players.Count > 1)
                        stage.State.Players[1].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[1].Creature.CurrentHp - 5));
                    if (stage.HeroRigs.Count > 1)
                        MisprintLiveStage.TryPlayFirstAvailableClip(stage.HeroRigs[1], ["hurt", "hit"], loop: false, chainLoop: "idle_loop", mix: 0.05f);
                }
            });

            // 4. Simultaneous Dual Stamp Swap Hop Flip (Red <-> Blue!) (1.20s = 24 frames)
            if (stage.Front.Creature.GetPower<ThingsMisprintTempStrengthPower>() is { } tempStr)
            {
                await PowerCmd.Remove(tempStr);
                int curStr = stage.Front.Creature.GetPowerAmount<StrengthPower>();
                if (curStr != 0)
                    await PowerCmd.Apply<StrengthPower>(Choice, stage.Front.Creature, -curStr, stage.Front.Creature, null, silent: true);
            }
            bool swapVfxSpawned = false;
            bool swapPowersApplied = false;
            MisprintLiveStage.PlayClip(stage.FrontRig, "swap_to_shield", loop: false, chainLoop: "idle_shield", mix: 0.05f);
            MisprintLiveStage.PlayClip(stage.RearRig, "swap_to_blade", loop: false, chainLoop: "idle_loop", mix: 0.05f);
            await RecordSegmentAsync("dual_stamp_swap", 1.20f, async t =>
            {
                if (!swapVfxSpawned && t >= 0.12f)
                {
                    swapVfxSpawned = true;
                    NMisprintStampVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.FrontNode) + new Vector2(-10f, -78f),
                        isBlade: false,
                        modeIndex: 1,
                        addImmediately: true,
                        manualStepOnly: true);
                    NMisprintStampVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.RearNode) + new Vector2(-10f, -74f),
                        isBlade: true,
                        modeIndex: 1,
                        addImmediately: true,
                        manualStepOnly: true);
                }
                if (!swapPowersApplied && t >= ThingsMisprintTypeImp.SwapSnapMoment - 0.01f)
                {
                    swapPowersApplied = true;
                    if (stage.Front.Creature.GetPower<ThingsBladeTypeStampPower>() is { } oldFrontBlade)
                        await PowerCmd.Remove(oldFrontBlade);
                    if (!stage.Front.Creature.HasPower<ThingsShieldTypeStampPower>())
                        await PowerCmd.Apply<ThingsShieldTypeStampPower>(Choice, stage.Front.Creature, ThingsShieldTypeStampPower.BaseBlockGain, stage.Front.Creature, null, silent: true);

                    if (stage.Rear.Creature.GetPower<ThingsShieldTypeStampPower>() is { } oldRearShield)
                        await PowerCmd.Remove(oldRearShield);
                    if (!stage.Rear.Creature.HasPower<ThingsBladeTypeStampPower>())
                        await PowerCmd.Apply<ThingsBladeTypeStampPower>(Choice, stage.Rear.Creature, ThingsBladeTypeStampPower.BaseStrengthGain, stage.Rear.Creature, null, silent: true);
                }
            });

            // 5. Settled Swapped Idle (1.15s = 23 frames): Blue Front + Red Rear settled in rotating Infinite Library
            await RecordSegmentAsync("settled_swapped_idle", 1.15f);

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(new
                {
                    fps,
                    width = outW,
                    height = outH,
                    frameCount = frameIdx,
                    frames = manifest,
                }, new JsonSerializerOptions { WriteIndented = true }));

            GD.Print($"ThingsMisprintTypeImp gif render: PASS ({frameIdx} frames -> {gifFramesDir})");
        }
        finally
        {
            await DisposeMisprintLiveStageAsync(stage);
        }
    }
}
