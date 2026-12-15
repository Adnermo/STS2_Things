// Native headless gameplay + Spine 4.2 + Overgrowth Boss regression for Act 1A Overgrowth Boss:
//   - ThingsSnappingJaxtreeBossEncounter (1x ThingsSnappingJaxtree "闪光贾克斯树 / Snapping Jaxtree")
//   - ThingsRipeJaxfruitPower ("硕果累累 / Ripe Jaxfruits", non-knockable Combo Turn 1 indicator)
//   - Combat start (BeforeCombatStart): applies 1 Frail directly to all living players (live on Player T1 vs VINE_SWEEP, expires end of Enemy T1)
//   - 4-turn deterministic loop: T1 VINE_SWEEP (巨藤砸地 / Vine Slam, 14/16 + 1 Weak) -> T2 FRUIT_BLOOM (BuffIntent only,
//     blooms 4 fruits) -> T3 CRUSH_ABSORB (HealIntent + BuffIntent, sap-siphons fruits dry -> +24/28*effP heal &
//     +3/4 permanent Strength) -> T4 OVERDRIVE_SLAM (25/28 + Str)
//   - Ascension A0/A8/A9 + Dread (+25 HP, +1 starting Strength on v115.0) + 2P/4P multiplayer heal scaling + Overgrowth Boss pool isolation + Spine 4.2 live rig
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Hooks;
using STS2_Things.Monsters;
using STS2_Things.Powers;

public partial class CaveGodProbeNode
{
    private static CombatState BuildSnappingJaxtreeScenario(
        int playerCount,
        int ascension,
        string seed,
        out ThingsSnappingJaxtree jaxtree)
    {
        var players = Enumerable.Range(1, playerCount)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);

        var mutableEnc = (EncounterModel)ModelDb.Encounter<ThingsSnappingJaxtreeBossEncounter>().ToMutable();
        mutableEnc.GenerateMonstersWithSlots(run);
        var room = new CombatRoom(mutableEnc, run);
        run.PushRoom(room);

        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(1000);
            player.Creature.SetCurrentHpInternal(1000);
        }

        ThingsSnappingJaxtree? found = null;
        foreach (var (monster, slot) in mutableEnc.MonstersWithSlots)
        {
            var creature = room.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
            room.CombatState.AddCreature(creature);
            if (monster is ThingsSnappingJaxtree j)
                found = j;
        }

        if (found == null)
            throw new InvalidOperationException("ThingsSnappingJaxtreeBossEncounter did not spawn ThingsSnappingJaxtree.");

        jaxtree = found;
        ActivateSyntheticCombat(room.CombatState);
        return room.CombatState;
    }

    private static async Task StartSnappingJaxtreeCombatAsync(CombatState state, ThingsSnappingJaxtree jaxtree)
    {
        await jaxtree.AfterAddedToRoom();
        await jaxtree.BeforeCombatStart();
        jaxtree.SetUpForCombat();
        jaxtree.Creature.OnSideSwitch();
        jaxtree.RollMove(state.PlayerCreatures);

        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
    }

    private static async Task StepJaxtreeEnemyTurnAsync(CombatState state, ThingsSnappingJaxtree jaxtree)
    {
        await Hook.BeforeSideTurnEnd(state, CombatSide.Player, state.PlayerCreatures);
        await Hook.AfterSideTurnEnd(state, CombatSide.Player, state.PlayerCreatures);

        state.CurrentSide = CombatSide.Enemy;
        Creature[] living = state.Enemies.Where(e => e.IsAlive).ToArray();
        foreach (Creature e in living) e.BeforeTurnStart(CombatSide.Enemy);
        await Hook.BeforeSideTurnStart(state, CombatSide.Enemy, living);

        foreach (Creature e in living)
        {
            if (!e.IsAlive) continue;
            await e.AfterTurnStart(CombatSide.Enemy);
            await Hook.AfterBlockCleared(state, e);
        }

        await Hook.AfterSideTurnStart(state, CombatSide.Enemy, living);

        if (jaxtree.Creature.IsAlive)
            await jaxtree.Creature.TakeTurn();

        await Hook.BeforeSideTurnEnd(state, CombatSide.Enemy, state.Enemies.Where(e => e.IsAlive).ToArray());
        await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, state.Enemies.Where(e => e.IsAlive).ToArray());

        if (jaxtree.Creature.IsAlive)
        {
            jaxtree.Creature.OnSideSwitch();
            jaxtree.RollMove(state.PlayerCreatures);
        }

        state.RoundNumber++;
        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        foreach (Creature p in state.PlayerCreatures)
        {
            if (!p.IsAlive) continue;
            await p.AfterTurnStart(CombatSide.Player);
            await Hook.AfterBlockCleared(state, p);
        }
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
    }

    private async Task VerifySnappingJaxtreeActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");

        var spineStatus = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        if (spineStatus is not (GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded))
            throw new InvalidOperationException($"Spine GDExtension failed to load: {spineStatus}");

        var checks = new List<string>();
        void Assert(bool cond, string msg)
        {
            if (!cond) throw new InvalidOperationException("ASSERT FAILED: " + msg);
            checks.Add("OK: " + msg);
        }

        void AssertPowerTipClean(PowerModel power, string label, int? expectedHeal = null, int? expectedStr = null)
        {
            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);
                HoverTip[] tips = power.HoverTips.OfType<HoverTip>().ToArray();
                Assert(tips.Length > 0, $"{label} ({lang}) exposes HoverTips");
                foreach (HoverTip tip in tips)
                {
                    string desc = tip.Description;
                    Assert(!string.IsNullOrWhiteSpace(desc) && !desc.Contains('{') && !desc.Contains('}'),
                        $"{label} ({lang}) tip '{tip.Title}' formatted cleanly: {desc}");
                }
                if (expectedHeal.HasValue)
                {
                    Assert(tips[0].Description.Contains(expectedHeal.Value.ToString()),
                        $"{label} ({lang}) tip shows live heal {expectedHeal.Value}: {tips[0].Description}");
                }
                if (expectedStr.HasValue)
                {
                    Assert(tips[0].Description.Contains(expectedStr.Value.ToString()),
                        $"{label} ({lang}) tip shows live Strength {expectedStr.Value}: {tips[0].Description}");
                }
            }
            LocManager.Instance.SetLanguage("zhs");
        }

        // =====================================================================
        // Suite 0: Static Catalog, Overgrowth Boss Pool, Config, Assets, Loc & Live Spine 4.2
        // =====================================================================
        {
            var enc = ModelDb.Encounter<ThingsSnappingJaxtreeBossEncounter>();
            var mon = ModelDb.Monster<ThingsSnappingJaxtree>();
            var ripePow = ModelDb.Power<ThingsRipeJaxfruitPower>();
            var overgrowth = ModelDb.Act<Overgrowth>();
            var underdocks = ModelDb.Act<Underdocks>();
            var hive = ModelDb.Act<Hive>();

            Assert(enc.RoomType == RoomType.Boss && enc.HasScene,
                "Suite 0: ThingsSnappingJaxtreeBossEncounter is RoomType.Boss with HasScene=true");
            Assert(enc.Slots.SequenceEqual(["jaxtree"]),
                "Suite 0: Encounter declares single slot 'jaxtree'");
            Assert(enc.BossNodePath == "res://images/map/snapping_jaxtree_boss_icon",
                $"Suite 0: BossNodePath={enc.BossNodePath}");
            Assert(enc.AllPossibleMonsters.Any(m => m.Id == mon.Id),
                "Suite 0: AllPossibleMonsters contains ThingsSnappingJaxtree");

            // Pool inclusion, config toggle & Act isolation via actual Overgrowth Harmony patches
            var ogHarmony = new Harmony("Things.SnappingJaxtree.Verify");
            try
            {
                Type ogPoolPatch = AccessTools.TypeByName("STS2_Things.Hooks.OvergrowthEncounterPoolPatch")!;
                Type ogBossPatch = AccessTools.TypeByName("STS2_Things.Hooks.OvergrowthBossDiscoveryPatch")!;
                ogHarmony.Patch(AccessTools.Method(typeof(Overgrowth), nameof(Overgrowth.GenerateAllEncounters)),
                    postfix: new HarmonyMethod(AccessTools.Method(ogPoolPatch, "Postfix")!));
                ogHarmony.Patch(AccessTools.PropertyGetter(typeof(Overgrowth), nameof(Overgrowth.BossDiscoveryOrder)),
                    postfix: new HarmonyMethod(AccessTools.Method(ogBossPatch, "Postfix")!));

                ThingsModConfig.SetValue(ThingsModConfig.BossSnappingJaxtreeEnabled, true);
                ThingsModConfig.SetValue(ThingsModConfig.BossSnappingJaxtreeForced, false);
                Assert(overgrowth.GenerateAllEncounters().Any(e => e.Id == enc.Id),
                    "Suite 0: Overgrowth.GenerateAllEncounters() includes ThingsSnappingJaxtreeBossEncounter when enabled");
                Assert(overgrowth.BossDiscoveryOrder.Any(e => e.Id == enc.Id),
                    "Suite 0: Overgrowth.BossDiscoveryOrder includes ThingsSnappingJaxtreeBossEncounter when enabled");

                ThingsModConfig.SetValue(ThingsModConfig.BossSnappingJaxtreeForced, true);
                var forcedBosses = overgrowth.BossDiscoveryOrder.ToList();
                Assert(forcedBosses.Count == 1 && forcedBosses[0].Id == enc.Id,
                    $"Suite 0: BossSnappingJaxtreeForced restricts Overgrowth bosses exclusively to SnappingJaxtree (count={forcedBosses.Count})");
                ThingsModConfig.SetValue(ThingsModConfig.BossSnappingJaxtreeForced, false);

                ThingsModConfig.SetValue(ThingsModConfig.BossSnappingJaxtreeEnabled, false);
                Assert(!overgrowth.GenerateAllEncounters().Any(e => e.Id == enc.Id),
                    "Suite 0: BossSnappingJaxtreeEnabled=false excludes SnappingJaxtree from Overgrowth encounters");
                ThingsModConfig.SetValue(ThingsModConfig.BossSnappingJaxtreeEnabled, true);

                Assert(!underdocks.GenerateAllEncounters().Any(e => e.Id == enc.Id),
                    "Suite 0: Underdocks does NOT leak ThingsSnappingJaxtreeBossEncounter");
                Assert(!hive.GenerateAllEncounters().Any(e => e.Id == enc.Id),
                    "Suite 0: Hive does NOT leak ThingsSnappingJaxtreeBossEncounter");
            }
            finally
            {
                ogHarmony.UnpatchAll(ogHarmony.Id);
            }

            // Config & SettingsCatalog wiring
            Assert(EncounterSelectionPolicy.EnabledKey(enc) == ThingsModConfig.BossSnappingJaxtreeEnabled,
                "Suite 0: EnabledKey resolves BossSnappingJaxtreeEnabled");
            Assert(EncounterSelectionPolicy.WeightKey(enc) == ThingsModConfig.BossSnappingJaxtreeWeightPercent,
                "Suite 0: WeightKey resolves BossSnappingJaxtreeWeightPercent");
            Assert(EncounterSelectionPolicy.StatKey(enc) == ThingsModConfig.BossSnappingJaxtreeStatPercent,
                "Suite 0: StatKey resolves BossSnappingJaxtreeStatPercent");
            Assert(ThingsSettingsCatalog.Bosses.Any(b => b.Id == "snapping_jaxtree"),
                "Suite 0: ThingsSettingsCatalog.Bosses registers snapping_jaxtree");

            // Required textures, scenes, custom background & Spine skeleton resource
            foreach (string resPath in new[]
            {
                "res://images/map/snapping_jaxtree_boss_icon.png",
                "res://images/map/snapping_jaxtree_boss_icon_outline.png",
                "res://images/ui/run_history/things_snapping_jaxtree_boss_encounter.png",
                "res://images/ui/run_history/things_snapping_jaxtree_boss_encounter_outline.png",
                "res://images/backgrounds/snapping_jaxtree/snapping_jaxtree_stage.png",
                "res://images/backgrounds/snapping_jaxtree/snapping_jaxtree_fg.png",
                "res://images/powers/things_ripe_jaxfruit_power.png",
                "res://scenes/creature_visuals/snapping_jaxtree.tscn",
                "res://scenes/encounters/things_snapping_jaxtree_boss_encounter.tscn",
                "res://scenes/backgrounds/things_snapping_jaxtree_boss_encounter/things_snapping_jaxtree_boss_encounter_background.tscn",
                "res://scenes/backgrounds/things_snapping_jaxtree_boss_encounter/layers/things_snapping_jaxtree_boss_encounter_bg_00_a.tscn",
                "res://scenes/backgrounds/things_snapping_jaxtree_boss_encounter/layers/things_snapping_jaxtree_boss_encounter_bg_01_a.tscn",
                "res://scenes/backgrounds/things_snapping_jaxtree_boss_encounter/layers/things_snapping_jaxtree_boss_encounter_fg_a.tscn",
                "res://STS2_Things/animations/monsters/snapping_jaxtree/snapping_jaxtree_skel_data.tres",
            })
            {
                Assert(ResourceLoader.Exists(resPath), $"Suite 0: Resource exists -> {resPath}");
            }
            var bgAssets = new BackgroundAssets("things_snapping_jaxtree_boss_encounter", new MegaCrit.Sts2.Core.Random.Rng(1u));
            Assert(bgAssets.BackgroundScenePath == "res://scenes/backgrounds/things_snapping_jaxtree_boss_encounter/things_snapping_jaxtree_boss_encounter_background.tscn"
                && bgAssets.BgLayers.Count == 2
                && bgAssets.FgLayer == "res://scenes/backgrounds/things_snapping_jaxtree_boss_encounter/layers/things_snapping_jaxtree_boss_encounter_fg_a.tscn",
                $"Suite 0: BackgroundAssets('things_snapping_jaxtree_boss_encounter') resolves 2 bg layers + fg (bg={bgAssets.BgLayers.Count}, fg={bgAssets.FgLayer})");
            foreach (string layerScenePath in bgAssets.BgLayers.Concat([bgAssets.FgLayer!]))
            {
                var layerNode = GD.Load<PackedScene>(layerScenePath)!.Instantiate<Control>();
                Assert(layerNode != null, $"Suite 0: Layer scene instantiates cleanly -> {layerScenePath}");
                layerNode!.Free();
            }
            string bgSceneText = Godot.FileAccess.GetFileAsString(bgAssets.BackgroundScenePath);
            Assert(bgSceneText.Contains("NThingsCombatBackground.cs")
                && bgSceneText.Contains("\"Layer_00\"")
                && bgSceneText.Contains("\"Layer_01\"")
                && bgSceneText.Contains("\"Foreground\""),
                "Suite 0: Background root scene declares NThingsCombatBackground + Layer_00/Layer_01/Foreground");

            // Localization across BOTH zhs & eng
            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);
                string mName = mon.Title.GetFormattedText();
                string eTitle = enc.Title.GetFormattedText();
                string pTitle = ripePow.Title.GetFormattedText();
                Assert(!string.IsNullOrWhiteSpace(mName) && !mName.Contains("THINGS_"),
                    $"Suite 0 ({lang}): Monster Title='{mName}'");
                Assert(!string.IsNullOrWhiteSpace(eTitle) && !eTitle.Contains("THINGS_"),
                    $"Suite 0 ({lang}): Encounter Title='{eTitle}'");
                Assert(!string.IsNullOrWhiteSpace(pTitle) && !pTitle.Contains("THINGS_"),
                    $"Suite 0 ({lang}): Power Title='{pTitle}'");

                foreach (string moveKey in new[]
                {
                    "THINGS_SNAPPING_JAXTREE.moves.VINE_SWEEP.title",
                    "THINGS_SNAPPING_JAXTREE.moves.FRUIT_BLOOM.title",
                    "THINGS_SNAPPING_JAXTREE.moves.CRUSH_ABSORB.title",
                    "THINGS_SNAPPING_JAXTREE.moves.OVERDRIVE_SLAM.title",
                })
                {
                    string mv = new LocString("monsters", moveKey).GetRawText();
                    Assert(!string.IsNullOrWhiteSpace(mv) && !mv.Contains("THINGS_"),
                        $"Suite 0 ({lang}): {moveKey}='{mv}'");
                }
                string lossText = new LocString("encounters", "THINGS_SNAPPING_JAXTREE_BOSS_ENCOUNTER.loss").GetRawText();
                Assert(!string.IsNullOrWhiteSpace(lossText) && lossText.Contains("{encounter}"),
                    $"Suite 0 ({lang}): Loss text valid");
            }
            LocManager.Instance.SetLanguage("zhs");

            // Live Spine 4.2 skeleton + live stepping of ALL 16 clips + tracker bones
            var visualsScene = ResourceLoader.Load<PackedScene>("res://scenes/creature_visuals/snapping_jaxtree.tscn");
            Assert(visualsScene != null, "Suite 0: Loaded snapping_jaxtree.tscn PackedScene");
            var visualsNode = visualsScene!.Instantiate<STS2_Things.Visuals.NThingsSpineCreatureVisuals>();
            AddChild(visualsNode);
            try
            {
                Assert(visualsNode.GetNodeOrNull<Node2D>("%Visuals") != null, "Suite 0: %Visuals SpineSprite exists");
                Assert(visualsNode.GetNodeOrNull<Control>("%Bounds") != null, "Suite 0: %Bounds Control exists");
                Assert(visualsNode.GetNodeOrNull<Marker2D>("%CenterPos") != null, "Suite 0: %CenterPos Marker2D exists");
                Assert(visualsNode.GetNodeOrNull<Marker2D>("%IntentPos") != null, "Suite 0: %IntentPos Marker2D exists");

                Node spineNode = visualsNode.GetNode("%Visuals");
                GodotObject? skelData = spineNode.Get("skeleton_data_res").AsGodotObject();
                Assert(skelData != null, "Suite 0: SpineSkeletonDataResource loaded");
                GodotObject? animState = spineNode.Call("get_animation_state").AsGodotObject();
                Assert(animState != null, "Suite 0: SpineSprite get_animation_state() active");

                foreach (string animName in new[]
                {
                    "idle_loop", "idle_fruited_loop", "idle_overcharged_loop",
                    "fruit_bloom", "crush_absorb", "attack_vine", "attack_heavy_slam",
                    "hurt", "hurt_fruited", "hurt_overcharged", "die",
                    "attack", "cast", "power_up", "summon", "revive",
                })
                {
                    GodotObject? entry = animState!.Call("set_animation", animName, false, 0).AsGodotObject();
                    Assert(entry != null, $"Suite 0: Spine 4.2 live stepped -> '{animName}'");
                    spineNode.Call("update_skeleton", 0.05f);
                }

                foreach (string boneName in new[] { "trunk_core", "vine_tip", "vine_0", "vine_7", "fruit_1_b", "fruit_4_b", "entry_crater_b", "emerge_root", "ev1_2", "ev2_2", "ev3_2", "ev4_2" })
                {
                    Variant foundBone = skelData!.Call("find_bone", boneName);
                    Assert(foundBone.Obj != null, $"Suite 0: Spine 4.2 bone exists -> '{boneName}'");
                }
            }
            finally
            {
                visualsNode.QueueFree();
            }
        }

        // =====================================================================
        // Suite 1: A0 1P Full 8-Turn (2 Complete 4-Turn Cycles) Combat Simulation
        // =====================================================================
        {
            CombatState state = BuildSnappingJaxtreeScenario(playerCount: 1, ascension: 0, seed: "JAXTREE_A0_1P", out var jax);
            await StartSnappingJaxtreeCombatAsync(state, jax);
            Creature player = state.PlayerCreatures[0];

            Assert(jax.Creature.MaxHp == 225 && jax.Creature.CurrentHp == 225,
                $"Suite 1: A0 initial HP={jax.Creature.MaxHp}");
            Assert(player.GetPowerAmount<FrailPower>() == 1,
                $"Suite 1: Combat start applied opening Frail={player.GetPowerAmount<FrailPower>()} (expected 1, live on Player T1)");
            Assert(jax.NextMove.Id == ThingsSnappingJaxtree.VineSweepMoveId,
                $"Suite 1: T1 intent={jax.NextMove.Id}");
            Assert(jax.NextMove.Intents.Any(i => i is SingleAttackIntent) && jax.NextMove.Intents.Any(i => i is DebuffIntent),
                "Suite 1: T1 displays SingleAttackIntent + DebuffIntent");

            // T1: VINE_SWEEP (14 dmg + 1 Weak active during Player T2; opening 1 Frail expires at end of Enemy T1)
            int hpBefore = player.CurrentHp;
            await StepJaxtreeEnemyTurnAsync(state, jax);
            Assert(hpBefore - player.CurrentHp == 14,
                $"Suite 1: T1 VINE_SWEEP dealt {hpBefore - player.CurrentHp} dmg (expected 14)");
            Assert(player.GetPowerAmount<WeakPower>() == 1,
                $"Suite 1: T1 applied Weak={player.GetPowerAmount<WeakPower>()} (expected 1, live on Player T2)");
            Assert(player.GetPowerAmount<FrailPower>() == 0,
                $"Suite 1: Opening 1-turn Frail expired cleanly after Enemy T1 (got {player.GetPowerAmount<FrailPower>()})");
            Assert(jax.ComboPhase == ThingsSnappingJaxtree.JaxtreeComboPhase.Normal,
                "Suite 1: After T1 ComboPhase == Normal");

            // T2: FRUIT_BLOOM (BuffIntent ONLY!)
            Assert(jax.NextMove.Id == ThingsSnappingJaxtree.FruitBloomMoveId,
                $"Suite 1: T2 intent={jax.NextMove.Id}");
            Assert(jax.NextMove.Intents.Count == 1 && jax.NextMove.Intents[0] is BuffIntent,
                "Suite 1: T2 displays BuffIntent ONLY");
            hpBefore = player.CurrentHp;
            await StepJaxtreeEnemyTurnAsync(state, jax);
            Assert(player.CurrentHp == hpBefore,
                "Suite 1: T2 FRUIT_BLOOM deals 0 dmg");
            Assert(player.GetPowerAmount<WeakPower>() == 0,
                $"Suite 1: T1 1-turn Weak expires cleanly after Enemy T2 (got {player.GetPowerAmount<WeakPower>()})");
            Assert(jax.Creature.HasPower<ThingsRipeJaxfruitPower>(),
                "Suite 1: T2 grants ThingsRipeJaxfruitPower");
            Assert(jax.ComboPhase == ThingsSnappingJaxtree.JaxtreeComboPhase.Fruited,
                "Suite 1: After T2 ComboPhase == Fruited");
            AssertPowerTipClean(jax.Creature.GetPower<ThingsRipeJaxfruitPower>()!, "Suite 1 RipeJaxfruit A0 1P", expectedHeal: 24, expectedStr: 3);

            // Player Turn 3: Hit Boss hard (55 dmg) -> fruits are NON-KNOCKABLE!
            Assert(jax.NextMove.Id == ThingsSnappingJaxtree.CrushAbsorbMoveId,
                $"Suite 1: T3 intent={jax.NextMove.Id}");
            Assert(jax.NextMove.Intents.Any(i => i is HealIntent) && jax.NextMove.Intents.Any(i => i is BuffIntent),
                "Suite 1: T3 displays HealIntent + BuffIntent");
            await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), jax.Creature, 55m, ValueProp.Move, null, null);
            Assert(jax.Creature.CurrentHp == 170,
                $"Suite 1: After 55 dmg Boss HP={jax.Creature.CurrentHp} (expected 170)");
            Assert(jax.Creature.HasPower<ThingsRipeJaxfruitPower>() && jax.NextMove.Id == ThingsSnappingJaxtree.CrushAbsorbMoveId,
                "Suite 1: Fruits are NON-KNOCKABLE under heavy player damage (power & T3 intent persist)");

            // T3: CRUSH_ABSORB (+24 heal & +3 permanent Strength -> Overcharged!)
            await StepJaxtreeEnemyTurnAsync(state, jax);
            Assert(!jax.Creature.HasPower<ThingsRipeJaxfruitPower>(),
                "Suite 1: T3 CRUSH_ABSORB consumes ThingsRipeJaxfruitPower");
            Assert(jax.Creature.CurrentHp == 194,
                $"Suite 1: T3 healed 24 HP (170 -> {jax.Creature.CurrentHp}, expected 194)");
            Assert(jax.Creature.GetPowerAmount<StrengthPower>() == 3,
                $"Suite 1: T3 granted +3 Strength (got {jax.Creature.GetPowerAmount<StrengthPower>()})");
            Assert(jax.ComboPhase == ThingsSnappingJaxtree.JaxtreeComboPhase.Overcharged,
                "Suite 1: After T3 ComboPhase == Overcharged");

            // T4: OVERDRIVE_SLAM (25 + 3 Str = 28 dmg -> returns to Normal -> loops to T5 VINE_SWEEP!)
            Assert(jax.NextMove.Id == ThingsSnappingJaxtree.OverdriveSlamMoveId,
                $"Suite 1: T4 intent={jax.NextMove.Id}");
            hpBefore = player.CurrentHp;
            await StepJaxtreeEnemyTurnAsync(state, jax);
            Assert(hpBefore - player.CurrentHp == 28,
                $"Suite 1: T4 OVERDRIVE_SLAM dealt {hpBefore - player.CurrentHp} dmg (expected 28 = 25+3 Str)");
            Assert(jax.ComboPhase == ThingsSnappingJaxtree.JaxtreeComboPhase.Normal,
                "Suite 1: After T4 ComboPhase resets to Normal");

            // Cycle 2 (T5..T8) with +3 -> +6 scaling
            Assert(jax.NextMove.Id == ThingsSnappingJaxtree.VineSweepMoveId,
                $"Suite 1: T5 loops cleanly to {jax.NextMove.Id}");
            hpBefore = player.CurrentHp;
            await StepJaxtreeEnemyTurnAsync(state, jax); // T5 VINE_SWEEP: 14+3 = 17
            Assert(hpBefore - player.CurrentHp == 17,
                $"Suite 1: T5 Cycle 2 VINE_SWEEP dealt {hpBefore - player.CurrentHp} (expected 17)");
            Assert(player.GetPowerAmount<FrailPower>() == 0 && player.GetPowerAmount<WeakPower>() == 1,
                $"Suite 1: T5 applies Weak=1 without re-applying opening Frail (Frail={player.GetPowerAmount<FrailPower>()}, Weak={player.GetPowerAmount<WeakPower>()})");

            await StepJaxtreeEnemyTurnAsync(state, jax); // T6 FRUIT_BLOOM
            Assert(jax.Creature.HasPower<ThingsRipeJaxfruitPower>(),
                "Suite 1: T6 Cycle 2 re-blooms ThingsRipeJaxfruitPower");

            await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), jax.Creature, 40m, ValueProp.Move, null, null);
            int hpBeforeHeal2 = jax.Creature.CurrentHp;
            await StepJaxtreeEnemyTurnAsync(state, jax); // T7 CRUSH_ABSORB: +24 heal, Str 3 -> 6
            Assert(jax.Creature.CurrentHp == hpBeforeHeal2 + 24,
                $"Suite 1: T7 Cycle 2 healed +24 ({hpBeforeHeal2} -> {jax.Creature.CurrentHp})");
            Assert(jax.Creature.GetPowerAmount<StrengthPower>() == 6,
                $"Suite 1: T7 Cycle 2 Strength == 6 (got {jax.Creature.GetPowerAmount<StrengthPower>()})");

            hpBefore = player.CurrentHp;
            await StepJaxtreeEnemyTurnAsync(state, jax); // T8 OVERDRIVE_SLAM: 25+6 = 31
            Assert(hpBefore - player.CurrentHp == 31,
                $"Suite 1: T8 Cycle 2 OVERDRIVE_SLAM dealt {hpBefore - player.CurrentHp} (expected 31)");
        }

        // =====================================================================
        // Suite 2: Ascension A8 (ToughEnemies) & A9 (DeadlyEnemies)
        // =====================================================================
        {
            CombatState state8 = BuildSnappingJaxtreeScenario(playerCount: 1, ascension: 8, seed: "JAXTREE_A8", out var jax8);
            await StartSnappingJaxtreeCombatAsync(state8, jax8);
            Assert(jax8.Creature.MaxHp == 240, $"Suite 2: A8 MaxHp={jax8.Creature.MaxHp} (expected 240)");
            Assert(jax8.CrushHealAmount == 28 && jax8.CrushStrengthAmount == 3,
                $"Suite 2: A8 heal={jax8.CrushHealAmount}, str={jax8.CrushStrengthAmount} (expected 28, 3)");

            CombatState state9 = BuildSnappingJaxtreeScenario(playerCount: 1, ascension: 9, seed: "JAXTREE_A9", out var jax9);
            await StartSnappingJaxtreeCombatAsync(state9, jax9);
            Creature p9 = state9.PlayerCreatures[0];
            Assert(jax9.Creature.MaxHp == 240, $"Suite 2: A9 MaxHp={jax9.Creature.MaxHp} (expected 240)");
            Assert(p9.GetPowerAmount<FrailPower>() == 1, $"Suite 2: A9 combat start applied opening Frail={p9.GetPowerAmount<FrailPower>()} (expected 1)");

            int hp = p9.CurrentHp;
            await StepJaxtreeEnemyTurnAsync(state9, jax9); // T1: 16 dmg + 1 Weak (opening Frail expires)
            Assert(hp - p9.CurrentHp == 16, $"Suite 2: A9 T1 dealt {hp - p9.CurrentHp} (expected 16)");
            Assert(p9.GetPowerAmount<FrailPower>() == 0 && p9.GetPowerAmount<WeakPower>() == 1,
                $"Suite 2: A9 T1 cleared opening Frail and applied Weak=1 (Frail={p9.GetPowerAmount<FrailPower>()}, Weak={p9.GetPowerAmount<WeakPower>()})");

            await StepJaxtreeEnemyTurnAsync(state9, jax9); // T2: Fruit Bloom
            AssertPowerTipClean(jax9.Creature.GetPower<ThingsRipeJaxfruitPower>()!, "Suite 2 RipeJaxfruit A9 1P", expectedHeal: 28, expectedStr: 4);

            await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), jax9.Creature, 60m, ValueProp.Move, null, null);
            await StepJaxtreeEnemyTurnAsync(state9, jax9); // T3: +28 heal, +4 Str
            Assert(jax9.Creature.CurrentHp == 208, $"Suite 2: A9 T3 healed 28 (180 -> {jax9.Creature.CurrentHp})");
            Assert(jax9.Creature.GetPowerAmount<StrengthPower>() == 4, $"Suite 2: A9 T3 Str={jax9.Creature.GetPowerAmount<StrengthPower>()} (expected 4)");

            hp = p9.CurrentHp;
            await StepJaxtreeEnemyTurnAsync(state9, jax9); // T4: 28+4 = 32 dmg
            Assert(hp - p9.CurrentHp == 32, $"Suite 2: A9 T4 dealt {hp - p9.CurrentHp} (expected 32)");
        }

        // =====================================================================
        // Suite 3: Multiplayer 2P & 4P Crush Heal Scaling
        // =====================================================================
        {
            CombatState state2p = BuildSnappingJaxtreeScenario(playerCount: 2, ascension: 0, seed: "JAXTREE_2P", out var jax2);
            await StartSnappingJaxtreeCombatAsync(state2p, jax2);
            Assert(state2p.PlayerCreatures.All(c => c.GetPowerAmount<FrailPower>() == 1),
                "Suite 3: 2P A0 combat start applies 1 Frail to ALL living players");
            Assert(jax2.CrushHealAmount == 48, $"Suite 3: 2P A0 CrushHealAmount={jax2.CrushHealAmount} (expected 48)");
            await StepJaxtreeEnemyTurnAsync(state2p, jax2); // T1
            await StepJaxtreeEnemyTurnAsync(state2p, jax2); // T2 Fruit Bloom
            AssertPowerTipClean(jax2.Creature.GetPower<ThingsRipeJaxfruitPower>()!, "Suite 3 RipeJaxfruit 2P A0", expectedHeal: 48, expectedStr: 3);
            await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), jax2.Creature, 80m, ValueProp.Move, null, null);
            int before2 = jax2.Creature.CurrentHp;
            await StepJaxtreeEnemyTurnAsync(state2p, jax2); // T3 Crush
            Assert(jax2.Creature.CurrentHp == before2 + 48,
                $"Suite 3: 2P A0 T3 healed +48 ({before2} -> {jax2.Creature.CurrentHp})");

            CombatState state4p = BuildSnappingJaxtreeScenario(playerCount: 4, ascension: 8, seed: "JAXTREE_4P", out var jax4);
            await StartSnappingJaxtreeCombatAsync(state4p, jax4);
            Assert(state4p.PlayerCreatures.All(c => c.GetPowerAmount<FrailPower>() == 1),
                "Suite 3: 4P A8 combat start applies 1 Frail to ALL 4 living players");
            Assert(jax4.CrushHealAmount == 112, $"Suite 3: 4P A8 CrushHealAmount={jax4.CrushHealAmount} (expected 112)");
            await StepJaxtreeEnemyTurnAsync(state4p, jax4); // T1
            await StepJaxtreeEnemyTurnAsync(state4p, jax4); // T2 Fruit Bloom
            AssertPowerTipClean(jax4.Creature.GetPower<ThingsRipeJaxfruitPower>()!, "Suite 3 RipeJaxfruit 4P A8", expectedHeal: 112, expectedStr: 3);
            await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), jax4.Creature, 150m, ValueProp.Move, null, null);
            int before4 = jax4.Creature.CurrentHp;
            await StepJaxtreeEnemyTurnAsync(state4p, jax4); // T3 Crush
            Assert(jax4.Creature.CurrentHp == before4 + 112,
                $"Suite 3: 4P A8 T3 healed +112 ({before4} -> {jax4.Creature.CurrentHp})");
        }

#if STS2_V113_1
        // =====================================================================
        // Suite 4: Dread Mode A10 (+25 HP -> 265, +1 starting Strength)
        // =====================================================================
        {
            var dreadParty = new List<Player> { Player.CreateForNewRun<Ironclad>(UnlockState.all, 1) };
            ActModel[] dreadActs =
            [
                ModelDb.Act<Overgrowth>().ToMutable(),
                ModelDb.Act<Hive>().ToMutable(),
                ModelDb.Act<Glory>().ToMutable(),
            ];
            RunState dreadRun = RunState.CreateForNewRun(
                dreadParty, dreadActs, Array.Empty<ModifierModel>(), GameMode.Dread, false, 10, "JAXTREE_DREAD_A10");
            typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, dreadRun);
            typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, new MegaCrit.Sts2.Core.Entities.Ascension.AscensionManager(GameMode.Dread, 10));
            ProbeRuntimeApi.PrepareSelectors(dreadRun);

            var dreadEnc = (EncounterModel)ModelDb.Encounter<ThingsSnappingJaxtreeBossEncounter>().ToMutable();
            dreadEnc.GenerateMonstersWithSlots(dreadRun);
            var dreadRoom = new CombatRoom(dreadEnc, dreadRun);
            dreadRun.PushRoom(dreadRoom);

            Player dreadPlayer = dreadParty[0];
            dreadPlayer.ResetCombatState();
            dreadRoom.CombatState.AddPlayer(dreadPlayer);
            dreadPlayer.PopulateCombatState(dreadPlayer.RunState.Rng.Shuffle, dreadRoom.CombatState);
            dreadPlayer.Creature.SetMaxHpInternal(1000);
            dreadPlayer.Creature.SetCurrentHpInternal(1000);

            ThingsSnappingJaxtree? dreadJax = null;
            foreach (var (monster, slot) in dreadEnc.MonstersWithSlots)
            {
                var creature = dreadRoom.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
                dreadRoom.CombatState.AddCreature(creature);
                if (monster is ThingsSnappingJaxtree j)
                    dreadJax = j;
            }
            Assert(dreadJax != null, "Suite 4: Dread encounter spawned ThingsSnappingJaxtree");
            ActivateSyntheticCombat(dreadRoom.CombatState);
            await StartSnappingJaxtreeCombatAsync(dreadRoom.CombatState, dreadJax!);

            Assert(dreadJax!.Creature.MaxHp == 265,
                $"Suite 4: Dread A10 MaxHp={dreadJax.Creature.MaxHp} (expected 265 = 240 + 25)");
            Assert(dreadJax.Creature.GetPowerAmount<StrengthPower>() == 1,
                $"Suite 4: Dread A10 starts with +1 Strength (got {dreadJax.Creature.GetPowerAmount<StrengthPower>()})");
            Assert(dreadPlayer.Creature.GetPowerAmount<FrailPower>() == 1,
                $"Suite 4: Dread A10 combat start applied opening Frail={dreadPlayer.Creature.GetPowerAmount<FrailPower>()} (expected 1)");

            int hp = dreadPlayer.Creature.CurrentHp;
            await StepJaxtreeEnemyTurnAsync(dreadRoom.CombatState, dreadJax); // T1: 16 + 1 = 17 dmg + 1 Weak (opening Frail expires)
            Assert(hp - dreadPlayer.Creature.CurrentHp == 17,
                $"Suite 4: Dread A10 T1 dealt {hp - dreadPlayer.Creature.CurrentHp} (expected 17 = 16 + 1 Str)");
            Assert(dreadPlayer.Creature.GetPowerAmount<FrailPower>() == 0 && dreadPlayer.Creature.GetPowerAmount<WeakPower>() == 1,
                $"Suite 4: Dread A10 T1 cleared opening Frail and applied Weak=1");

            await StepJaxtreeEnemyTurnAsync(dreadRoom.CombatState, dreadJax); // T2: Fruit Bloom
            await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), dreadJax.Creature, 60m, ValueProp.Move, null, null);
            await StepJaxtreeEnemyTurnAsync(dreadRoom.CombatState, dreadJax); // T3: +28 heal, Str 1 -> 5
            Assert(dreadJax.Creature.CurrentHp == 233,
                $"Suite 4: Dread A10 T3 healed 28 (205 -> {dreadJax.Creature.CurrentHp})");
            Assert(dreadJax.Creature.GetPowerAmount<StrengthPower>() == 5,
                $"Suite 4: Dread A10 T3 Str={dreadJax.Creature.GetPowerAmount<StrengthPower>()} (expected 5 = 1 + 4)");

            hp = dreadPlayer.Creature.CurrentHp;
            await StepJaxtreeEnemyTurnAsync(dreadRoom.CombatState, dreadJax); // T4: 28 + 5 = 33 dmg
            Assert(hp - dreadPlayer.Creature.CurrentHp == 33,
                $"Suite 4: Dread A10 T4 dealt {hp - dreadPlayer.Creature.CurrentHp} (expected 33 = 28 + 5 Str)");
        }
#endif

        string? captureDir = System.Environment.GetEnvironmentVariable("THINGS_JAXTREE_BG_CAPTURE_DIR");
        if (!string.IsNullOrWhiteSpace(captureDir))
        {
            await CaptureJaxtreeBackgroundShowcaseAsync(captureDir);
        }

        GD.Print($"ThingsSnappingJaxtree action regression: PASS ({checks.Count} checks)");
    }

    private async Task CaptureJaxtreeBackgroundShowcaseAsync(string outDir)
    {
        Directory.CreateDirectory(outDir);
        string animDir = Path.Combine(outDir, "anim");
        Directory.CreateDirectory(animDir);

        var enc = ModelDb.Encounter<ThingsSnappingJaxtreeBossEncounter>();
        var overgrowth = ModelDb.Act<Overgrowth>();
        var harmony = new Harmony("Things.JaxtreeBgCapture");
        ActionRoom = null;
        harmony.Patch(AccessTools.PropertyGetter(typeof(MegaCrit.Sts2.Core.Nodes.Rooms.NCombatRoom), nameof(MegaCrit.Sts2.Core.Nodes.Rooms.NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        if (AccessTools.Method(typeof(MegaCrit.Sts2.Core.Nodes.Rooms.NCombatRoom), "UpdateCreatureNavigation") is { } updNav)
            harmony.Patch(updNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TrailerSkipUi)));
        if (AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)) is { } updInt)
            harmony.Patch(updInt, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TrailerSkipUi)));

        try
        {
            await RenderJaxtreeBgSnapshotAsync(enc, overgrowth, new Vector2I(1920, 1080), 1, Path.Combine(outDir, "godot_1p_16x9.png"), null);
            await RenderJaxtreeBgSnapshotAsync(enc, overgrowth, new Vector2I(1920, 1080), 4, Path.Combine(outDir, "godot_4p_16x9.png"), animDir);
            await RenderJaxtreeBgSnapshotAsync(enc, overgrowth, new Vector2I(2560, 1080), 4, Path.Combine(outDir, "godot_4p_21x9.png"), null);
            await RenderJaxtreeBgSnapshotAsync(enc, overgrowth, new Vector2I(1440, 1080), 1, Path.Combine(outDir, "godot_1p_4x3.png"), null);
            GD.Print($"ThingsSnappingJaxtree live background captures saved -> {outDir}");
        }
        finally
        {
            ActionRoom = null;
            harmony.UnpatchAll(harmony.Id);
        }
    }

    private async Task RenderJaxtreeBgSnapshotAsync(
        EncounterModel enc,
        ActModel act,
        Vector2I size,
        int playerCount,
        string pngOut,
        string? animDir)
    {
        Player[] roster =
        [
            Player.CreateForNewRun<Ironclad>(UnlockState.all, 1UL),
            Player.CreateForNewRun<Silent>(UnlockState.all, 2UL),
            Player.CreateForNewRun<Defect>(UnlockState.all, 3UL),
            Player.CreateForNewRun<Regent>(UnlockState.all, 4UL),
        ];
        List<Player> players = roster.Take(playerCount).ToList();
        var run = ProbeRuntimeApi.CreateForNewRun(
            players, ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList(), [], GameMode.Standard, 0, $"jax-bg-{playerCount}");
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(0));

        var mutableEnc = (EncounterModel)enc.ToMutable();
        mutableEnc.GenerateMonstersWithSlots(run);
        var combatRoomModel = new CombatRoom(mutableEnc, run);
        run.PushRoom(combatRoomModel);
        foreach (Player p in players)
        {
            p.ResetCombatState();
            combatRoomModel.CombatState.AddPlayer(p);
        }

        var viewport = new SubViewport
        {
            Size = size,
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);
        try
        {
            var room = new CaveGodProbeRoom();
            viewport.AddChild(room);

            float camScale = enc.GetCameraScaling();
            Vector2 camOff = enc.GetCameraOffset();
            var sceneContainer = new Control
            {
                Name = "CombatSceneContainer",
                Position = camOff,
                Size = size,
                PivotOffset = new Vector2(size.X * 0.5f, size.Y * 0.5f),
                Scale = Vector2.One * camScale,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            room.AddChild(sceneContainer);

            var bgContainer = new Control
            {
                Name = "BgContainer",
                Position = new Vector2(size.X * 0.5f + 23f, size.Y * 0.5f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            sceneContainer.AddChild(bgContainer);

            var bgAssets = new BackgroundAssets("things_snapping_jaxtree_boss_encounter", new MegaCrit.Sts2.Core.Random.Rng(1u));
            var bg = new STS2_Things.Visuals.NThingsCombatBackground { MouseFilter = Control.MouseFilterEnum.Ignore };
            for (int li = 0; li < bgAssets.BgLayers.Count; li++)
            {
                var layerHost = new Control { Name = $"Layer_{li:D2}", MouseFilter = Control.MouseFilterEnum.Ignore };
                bg.AddChild(layerHost);
                var layerScene = GD.Load<PackedScene>(bgAssets.BgLayers[li])!.Instantiate<Control>();
                layerScene.Visible = true;
                layerHost.AddChild(layerScene);
            }
            var fgHost = new Control { Name = "Foreground", MouseFilter = Control.MouseFilterEnum.Ignore };
            bg.AddChild(fgHost);
            if (!string.IsNullOrEmpty(bgAssets.FgLayer))
            {
                var fgScene = GD.Load<PackedScene>(bgAssets.FgLayer)!.Instantiate<Control>();
                fgScene.Visible = true;
                fgHost.AddChild(fgScene);
            }
            bgContainer.AddChild(bg);
            typeof(MegaCrit.Sts2.Core.Nodes.Rooms.NCombatRoom).GetProperty(nameof(MegaCrit.Sts2.Core.Nodes.Rooms.NCombatRoom.Background))!.SetValue(room, bg);

            var allyContainer = new Control
            {
                Name = "AllyContainer",
                Position = new Vector2(size.X * 0.5f, size.Y * 0.5f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            var enemyContainer = new Control
            {
                Name = "EnemyContainer",
                Position = new Vector2(size.X * 0.5f, size.Y * 0.5f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            sceneContainer.AddChild(allyContainer);
            sceneContainer.AddChild(enemyContainer);

            Control slotsScene = mutableEnc.CreateScene()!;
            slotsScene.Position -= new Vector2(960f, 540f);
            enemyContainer.AddChild(slotsScene);

            Vector2[] heroOffsets = playerCount == 1
                ? [new Vector2(-545f, 200f)]
                : [new Vector2(-390f, 200f), new Vector2(-700f, 200f), new Vector2(-548f, 80f), new Vector2(-858f, 80f)];

            var spines = new List<Node2D>();
            long manualMode = ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual");
            for (int hi = 0; hi < players.Count; hi++)
            {
                string visPath = $"res://scenes/creature_visuals/{players[hi].Character.Id.Entry.ToLowerInvariant()}.tscn";
                if (GD.Load<PackedScene>(visPath)?.Instantiate<Node2D>() is { } hVis)
                {
                    hVis.Position = heroOffsets[Math.Min(hi, heroOffsets.Length - 1)];
                    if (playerCount > 1 && hi >= 2)
                        hVis.Modulate = new Color(0.5f, 0.5f, 0.5f);
                    allyContainer.AddChild(hVis);
                    if ((hVis.GetNodeOrNull<Node2D>("%Visuals") ?? hVis.GetNodeOrNull<Node2D>("Visuals")) is { } hSp && hSp.HasMethod("set_update_mode"))
                    {
                        hSp.Call("set_update_mode", manualMode);
                        SetSpineClipSafe(hSp, "idle_loop", true, hi * 0.37f);
                        hSp.Call("update_skeleton", 0f);
                        spines.Add(hSp);
                    }
                }
            }

            MonsterModel boss = ModelDb.Monster<ThingsSnappingJaxtree>().ToMutable();
            Node2D bossVis = boss.CreateVisuals();
            bossVis.Position = slotsScene.GetNode<Marker2D>("jaxtree").Position - new Vector2(960f, 540f);
            enemyContainer.AddChild(bossVis);

            for (int w = 0; w < 4; w++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            if ((bossVis.GetNodeOrNull<Node2D>("%Visuals") ?? bossVis.GetNodeOrNull<Node2D>("Visuals")) is { } bSp && bSp.HasMethod("set_update_mode"))
            {
                bSp.Call("set_update_mode", manualMode);
                SetSpineClipSafe(bSp, "idle_loop", true, 0.4f);
                bSp.Call("update_skeleton", 0f);
                spines.Add(bSp);
            }

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            RenderingServer.ForceDraw(false);
            using (Image snap = viewport.GetTexture().GetImage())
            {
                Assert(snap.SavePng(pngOut) == Error.Ok, $"Capture SavePng failed: {pngOut}");
            }

            if (!string.IsNullOrEmpty(animDir))
            {
                const float dt = 1f / 12f;
                for (int f = 0; f < 24; f++)
                {
                    foreach (Node2D sp in spines)
                        sp.Call("update_skeleton", dt);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    using Image frame = viewport.GetTexture().GetImage();
                    string fp = Path.Combine(animDir, $"f_{f:D3}.png");
                    Assert(frame.SavePng(fp) == Error.Ok, $"Anim SavePng failed: {fp}");
                }
            }
        }
        finally
        {
            if (viewport.GetParent() == this)
                RemoveChild(viewport);
            viewport.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
