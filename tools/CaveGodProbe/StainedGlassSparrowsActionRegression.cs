// Native headless gameplay, Prism Refraction mechanic & Spine timing regression + live Godot preview
// for ThingsStainedGlassSparrow x3 (Act 3 Weak Encounter: 彩窗残翼).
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
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static string StainedGlassSparrowsOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--stained-glass-sparrows-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/stained-glass-sparrows-actions", subdir);
    }

    private static readonly List<(string clip, float time)> SparrowHitEvents = [];
    private static int SparrowAttackCommands;

    private static bool SparrowCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not ThingsStainedGlassSparrow) return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static void RecordSparrowAttack(AttackCommand __instance)
    {
        if (__instance.Attacker?.Monster is not ThingsStainedGlassSparrow sparrow) return;
        SparrowAttackCommands++;
        __instance.BeforeDamage(() =>
        {
            var node = ActionRoom?.GetCreatureNode(sparrow.Creature);
            var sprite = node?.Visuals?.GetNodeOrNull<Node2D>("Visuals");
            if (sprite == null) return Task.CompletedTask;
            var state = new MegaSprite(sprite).GetAnimationState();
            using var track = state.GetCurrent(0);
            if (track != null)
            {
                SparrowHitEvents.Add((track.GetAnimationName(), track.GetTrackTime()));
            }
            return Task.CompletedTask;
        });
    }

    private static (CombatState state, ThingsStainedGlassSparrow[] sparrows) StainedGlassSparrowsScenario(
        int playerCount,
        int ascension = 0,
        string seed = "stained-glass-sparrows-probe")
    {
        var players = Enumerable.Range(1, playerCount)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);

        var encounter = (ThingsStainedGlassSparrowsWeak)ModelDb.Encounter<ThingsStainedGlassSparrowsWeak>().ToMutable();
        var room = new CombatRoom(encounter, run);
        run.PushRoom(room);
        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(10000);
            player.Creature.SetCurrentHpInternal(10000);
        }

        string[] slots = ["sparrow_front", "sparrow_mid", "sparrow_rear"];
        var sparrows = new ThingsStainedGlassSparrow[3];
        for (int i = 0; i < 3; i++)
        {
            var m = (ThingsStainedGlassSparrow)ModelDb.Monster<ThingsStainedGlassSparrow>().ToMutable();
            m.SetOpeningPhase(i);
            var c = room.CombatState.CreateCreature(m, CombatSide.Enemy, slots[i]);
            room.CombatState.AddCreature(c);
            sparrows[i] = m;
        }
        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, sparrows);
    }

    private async Task VerifyStainedGlassSparrowsActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = StainedGlassSparrowsOutput(root, "actions");
        Directory.CreateDirectory(output);
        LocManager.Initialize();
        SaveManager.Instance.InitPrefsDataForTest();
        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        // 1. Encounter contract, Glory pool isolation, Power icons, Scenes, and Background layers
        var encounter = ModelDb.Encounter<ThingsStainedGlassSparrowsWeak>();
        Assert(encounter.IsWeak && encounter.RoomType == RoomType.Monster && encounter.HasScene,
            "ThingsStainedGlassSparrowsWeak must be a Weak Monster encounter with a scene");
        Assert(encounter.Slots.SequenceEqual(["sparrow_front", "sparrow_mid", "sparrow_rear"]),
            $"Unexpected slots: {string.Join(",", encounter.Slots)}");
        Assert(encounter.AllPossibleMonsters.Count() == 1 && encounter.AllPossibleMonsters.Single() is ThingsStainedGlassSparrow,
            "ThingsStainedGlassSparrowsWeak.AllPossibleMonsters must contain only ThingsStainedGlassSparrow");
        Assert(!ModelDb.Act<Glory>().AllEncounters.Any(e => e is ThingsStainedGlassSparrowsWeak),
            "ThingsStainedGlassSparrowsWeak must NOT pollute vanilla Glory act pool");

        var prismPowerModel = ModelDb.Power<ThingsPrismRefractionPower>();
        Assert(ResourceLoader.Exists(prismPowerModel.PackedIconPath) && prismPowerModel.Icon != null,
            $"ThingsPrismRefractionPower packed HUD icon missing: {prismPowerModel.PackedIconPath}");
        Assert(ResourceLoader.Exists(prismPowerModel.ResolvedBigIconPath),
            $"ThingsPrismRefractionPower big icon missing: {prismPowerModel.ResolvedBigIconPath}");

        const string visualsPath = "res://scenes/creature_visuals/stained_glass_sparrow.tscn";
        Assert(ResourceLoader.Exists(visualsPath), $"Creature visuals scene missing: {visualsPath}");
        {
            var packedVis = GD.Load<PackedScene>(visualsPath);
            Assert(packedVis != null, "Failed to load stained_glass_sparrow.tscn");
            var visInst = packedVis!.Instantiate();
            Assert(visInst is NThingsSpineCreatureVisuals, $"Expected NThingsSpineCreatureVisuals, got {visInst?.GetType().Name}");
            Assert(visInst!.GetNodeOrNull<Node2D>("Visuals/RoseCoreSocket") != null, "RoseCoreSocket missing");
            visInst.Free();
        }

        const string encScenePath = "res://scenes/encounters/things_stained_glass_sparrows_weak.tscn";
        Assert(ResourceLoader.Exists(encScenePath), $"Encounter scene missing: {encScenePath}");
        {
            var encInst = GD.Load<PackedScene>(encScenePath)!.Instantiate();
            foreach (string slot in encounter.Slots)
                Assert(encInst.GetNodeOrNull<Marker2D>(slot) != null, $"Encounter marker missing: {slot}");
            encInst.Free();
        }

        const string bgPath = "res://scenes/backgrounds/things_stained_glass_sparrows_weak/things_stained_glass_sparrows_weak_background.tscn";
        Assert(ResourceLoader.Exists(bgPath), $"Background scene missing: {bgPath}");
        {
            var bgInst = GD.Load<PackedScene>(bgPath)!.Instantiate();
            Assert(bgInst is NJourneyCorridorBackground, $"Expected NJourneyCorridorBackground, got {bgInst?.GetType().Name}");
            Assert(((NJourneyCorridorBackground)bgInst!).EnableStainedGlassWindows,
                "ThingsStainedGlassSparrowsWeakBackground must enable stained-glass cathedral windows!");
            bgInst!.Free();
        }
        foreach (string assetPath in new[]
        {
            "res://shaders/backgrounds/journey_stained_glass_pane.gdshader",
            "res://shaders/vfx/prism_refraction_beam.gdshader",
            "res://shaders/vfx/prism_refraction_burst.gdshader",
            "res://images/rooms/journey_corridor/stained_glass_pane_01.png",
            "res://images/rooms/journey_corridor/stained_glass_pane_02.png",
            "res://images/rooms/journey_corridor/stained_glass_pane_worn_01.png",
            "res://images/rooms/journey_corridor/stained_glass_light_01.png",
            "res://images/rooms/journey_corridor/stained_glass_light_02.png",
            "res://images/rooms/journey_corridor/stained_glass_light_worn_01.png",
        })
        {
            Assert(ResourceLoader.Exists(assetPath), $"Stained-glass / refraction asset missing from PCK: {assetPath}");
        }
        foreach (string layerPath in new[]
        {
            "res://scenes/backgrounds/things_stained_glass_sparrows_weak/layers/things_stained_glass_sparrows_weak_bg_00_a.tscn",
            "res://scenes/backgrounds/things_stained_glass_sparrows_weak/layers/things_stained_glass_sparrows_weak_bg_00_b.tscn",
            "res://scenes/backgrounds/things_stained_glass_sparrows_weak/layers/things_stained_glass_sparrows_weak_bg_00_c.tscn",
            "res://scenes/backgrounds/things_stained_glass_sparrows_weak/layers/things_stained_glass_sparrows_weak_fg_a.tscn",
        })
        {
            Assert(ResourceLoader.Exists(layerPath), $"Background layer missing: {layerPath}");
            var layerInst = GD.Load<PackedScene>(layerPath)!.Instantiate();
            Assert(layerInst != null, $"Failed to instantiate layer {layerPath}");
            layerInst!.Free();
        }
        {
            var bgAssets = new BackgroundAssets("things_stained_glass_sparrows_weak", new Rng(1u));
            Assert(bgAssets.BackgroundScenePath == bgPath && bgAssets.BgLayers.Count > 0 && !string.IsNullOrWhiteSpace(bgAssets.FgLayer),
                $"BackgroundAssets failed for things_stained_glass_sparrows_weak");
        }

        // Verify ZHS & ENG localization keys exist cleanly and aloneDescription is removed
        foreach (string lang in new[] { "zhs", "eng" })
        {
            LocManager.Instance.SetLanguage(lang);
            string mTitle = ModelDb.Monster<ThingsStainedGlassSparrow>().Title.GetFormattedText();
            string pTitle = ModelDb.Power<ThingsPrismRefractionPower>().Title.GetFormattedText();
            string pDesc = ModelDb.Power<ThingsPrismRefractionPower>().Description.GetFormattedText();
            string eTitle = ModelDb.Encounter<ThingsStainedGlassSparrowsWeak>().Title.GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(mTitle) && !mTitle.Contains("THINGS_"), $"Missing monster title ({lang}): {mTitle}");
            Assert(!string.IsNullOrWhiteSpace(pTitle) && !pTitle.Contains("THINGS_"), $"Missing power title ({lang}): {pTitle}");
            Assert(!string.IsNullOrWhiteSpace(pDesc) && !pDesc.Contains("THINGS_"), $"Missing power desc ({lang}): {pDesc}");
            Assert(!pDesc.Contains("没有队友") && !pDesc.Contains("没有存活队友") && !pDesc.Contains("No living allies"),
                $"Buff description ({lang}) must NOT mention removing/no allies: {pDesc}");
            Assert(!string.IsNullOrWhiteSpace(eTitle) && !eTitle.Contains("THINGS_"), $"Missing encounter title ({lang}): {eTitle}");
        }
        LocManager.Instance.SetLanguage("zhs");

        var room = new CaveGodProbeRoom();
        AddChild(room);
        ActionRoom = room;
        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var harmony = new Harmony("ThingsStainedGlassSparrows.ActionProbe");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.Wait), [typeof(float), typeof(CancellationToken), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionWait)));
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.CustomScaledWait)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionScaledWait)));
        harmony.Patch(AccessTools.Method(typeof(AttackCommand), nameof(AttackCommand.Execute)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordSparrowAttack)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SparrowCreatureNode)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onPowerFlashed)
            harmony.Patch(onPowerFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));

        var syntheticCreatureNodes = new List<NCreature>();
        try
        {
            // 2. A0 Staggered Trio Initialization + Spine Setup + Hover Preview Safety
            var (state, sparrows) = StainedGlassSparrowsScenario(playerCount: 1, ascension: 0, seed: "sparrow-core-01");
            var player = state.Players[0];
            var spriteList = new List<Node2D>();

            for (int i = 0; i < 3; i++)
            {
                var sp = sparrows[i];
                Assert(sp.Creature.MaxHp is >= 34 and <= 38, $"A0 sparrow[{i}] HP out of range: {sp.Creature.MaxHp}");
                var nc = new NCreature();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(nc, sp.Creature);
                var vis = GD.Load<PackedScene>(visualsPath).Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(nc, vis);
                ActionRoom = null;
                nodes.Add(nc);
                syntheticCreatureNodes.Add(nc);
                room.AddChild(vis);
                var anim = sp.GenerateAnimator(vis.SpineBody!);
                vis.SetUpSkin(sp);
                typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(nc, anim);
                var sprite = vis.GetNode<Node2D>("Visuals");
                sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;
                spriteList.Add(sprite);

                await sp.BeforeCombatStart();
                await sp.AfterAddedToRoom();
                Assert(sp.Creature.HasPower<ThingsPrismRefractionPower>(), $"Sparrow[{i}] missing ThingsPrismRefractionPower");
                sp.SetUpForCombat();
                sp.RollMove(state.PlayerCreatures);
            }
            ActionSprites = spriteList.ToArray();

            // Verify staggered opening moves: 0=SHARD_PECK, 1=GLASS_FLURRY, 2=PRISM_CHIME
            Assert(sparrows[0].NextMove.StateId == ThingsStainedGlassSparrow.ShardPeckMoveId,
                $"sparrow_front opening move expected SHARD_PECK, got {sparrows[0].NextMove.StateId}");
            Assert(sparrows[1].NextMove.StateId == ThingsStainedGlassSparrow.GlassFlurryMoveId,
                $"sparrow_mid opening move expected GLASS_FLURRY, got {sparrows[1].NextMove.StateId}");
            Assert(sparrows[2].NextMove.StateId == ThingsStainedGlassSparrow.PrismChimeMoveId,
                $"sparrow_rear opening move expected PRISM_CHIME, got {sparrows[2].NextMove.StateId}");

            // TEST 1: Hover Preview Safety (NEVER mutates hit counter, NEVER consumes CombatTargets RNG!)
            ThingsPrismRefractionPower.ResetProbeCounters();
            var sp0Power = sparrows[0].Creature.GetPower<ThingsPrismRefractionPower>()!;
            Assert(sp0Power.DisplayAmount == 0 && !sp0Power.IsPrimed,
                $"Initial Prism Refraction must start at 0 hits unprimed, got {sp0Power.DisplayAmount}");
            int rngCounterBefore = player.RunState.Rng.CombatTargets.ToSerializable().counter;
            CardModel previewStrike = player.PlayerCombatState!.AllCards.OfType<StrikeIronclad>().First();
            for (int k = 0; k < 10; k++)
            {
                decimal previewDmg = Hook.ModifyDamage(
                    player.RunState, state, sparrows[0].Creature, player.Creature, 14m, ValueProp.Move,
                    previewStrike, null, ModifyDamageHookType.All, CardPreviewMode.Normal, out _);
                Assert(previewDmg == 14m, $"Unprimed hover preview #{k} returned {previewDmg} instead of 14m!");
            }
            Assert(player.RunState.Rng.CombatTargets.ToSerializable().counter == rngCounterBefore,
                "Hover preview consumed CombatTargets RNG!");
            Assert(sp0Power.DisplayAmount == 0, $"Hover preview mutated hit counter to {sp0Power.DisplayAmount}!");

            // TEST 2: Deterministic 4-Hit Cycle (3 full hits -> primed -> 4th hit 50% reduced & reflected to random ally -> reset!)
            foreach (var sp in sparrows)
            {
                sp.Creature.SetMaxHpInternal(2000);
                sp.Creature.SetCurrentHpInternal(2000);
            }
            ThingsPrismRefractionPower.ResetProbeCounters();
            for (int cycle = 0; cycle < 2; cycle++)
            {
                for (int hitIdx = 1; hitIdx <= 3; hitIdx++)
                {
                    int hp0Before = sparrows[0].Creature.CurrentHp;
                    int alliesBefore = sparrows[1].Creature.CurrentHp + sparrows[2].Creature.CurrentHp;
                    await DamageCmd.Attack(14m)
                        .FromCard(previewStrike, null)
                        .Targeting(sparrows[0].Creature)
                        .WithNoAttackerAnim()
                        .Execute(Choice);
                    Assert(hp0Before - sparrows[0].Creature.CurrentHp == 14,
                        $"Cycle {cycle} hit #{hitIdx} expected 14 owner dmg, got {hp0Before - sparrows[0].Creature.CurrentHp}");
                    Assert(sparrows[1].Creature.CurrentHp + sparrows[2].Creature.CurrentHp == alliesBefore,
                        $"Cycle {cycle} hit #{hitIdx} must not reflect before primed");
                    Assert(sp0Power.DisplayAmount == hitIdx,
                        $"Cycle {cycle} hit #{hitIdx} expected counter={hitIdx}, got {sp0Power.DisplayAmount}");
                }

                // Primed! Verify hover preview accurately shows halved 7m without mutating state or RNG!
                Assert(sp0Power.IsPrimed, $"Cycle {cycle}: power must be primed after 3 hits");
                foreach (string lang in new[] { "zhs", "eng" })
                {
                    LocManager.Instance.SetLanguage(lang);
                    string sd = sp0Power.HoverTips.OfType<HoverTip>().First().Description;
                    Assert(!string.IsNullOrWhiteSpace(sd) && !sd.Contains("{") && !sd.Contains("没有存活队友") && !sd.Contains("No living allies"),
                        $"Primed smartDescription ({lang}) malformed: {sd}");
                    if (lang == "zhs")
                        Assert(sd.Contains("下一次伤害将触发"), $"Primed ZHS hover tip missing primed text: {sd}");
                    else
                        Assert(sd.Contains("triggers on next hit"), $"Primed ENG hover tip missing primed text: {sd}");
                }
                LocManager.Instance.SetLanguage("zhs");

                int primedRngBefore = player.RunState.Rng.CombatTargets.ToSerializable().counter;
                decimal primedPreview = Hook.ModifyDamage(
                    player.RunState, state, sparrows[0].Creature, player.Creature, 14m, ValueProp.Move,
                    previewStrike, null, ModifyDamageHookType.All, CardPreviewMode.Normal, out _);
                Assert(primedPreview == 7m, $"Primed hover preview expected 7m (50% reduced), got {primedPreview}");
                Assert(player.RunState.Rng.CombatTargets.ToSerializable().counter == primedRngBefore && sp0Power.DisplayAmount == 3,
                    "Primed hover preview must not consume RNG or counter!");

                // 4th hit: 50% reduced to owner (7) AND 50% reflected to exactly one living ally (7), counter resets to 0!
                int hp0Pre4 = sparrows[0].Creature.CurrentHp;
                int hp1Pre4 = sparrows[1].Creature.CurrentHp;
                int hp2Pre4 = sparrows[2].Creature.CurrentHp;
                await DamageCmd.Attack(14m)
                    .FromCard(previewStrike, null)
                    .Targeting(sparrows[0].Creature)
                    .WithNoAttackerAnim()
                    .Execute(Choice);
                int d0 = hp0Pre4 - sparrows[0].Creature.CurrentHp;
                int d1 = hp1Pre4 - sparrows[1].Creature.CurrentHp;
                int d2 = hp2Pre4 - sparrows[2].Creature.CurrentHp;
                Assert(d0 == 7 && ((d1 == 7 && d2 == 0) || (d1 == 0 && d2 == 7)),
                    $"Cycle {cycle} 4th hit expected 7 self & 7 to one ally, got d0={d0}, d1={d1}, d2={d2}");
                Assert(sp0Power.DisplayAmount == 0 && !sp0Power.IsPrimed,
                    $"Cycle {cycle}: counter must reset to 0 after refraction, got {sp0Power.DisplayAmount}");
                // Reflected damage must NOT increment the receiving ally's hit counter!
                Assert(sparrows[1].Creature.GetPower<ThingsPrismRefractionPower>()!.DisplayAmount == 0 &&
                       sparrows[2].Creature.GetPower<ThingsPrismRefractionPower>()!.DisplayAmount == 0,
                    "Reflected damage must not increment ally hit counter (non-recursive)!");
            }
            Assert(ThingsPrismRefractionPower.TotalRefractionsTriggeredForProbe == 2,
                $"Expected 2 refractions across 2 cycles, got {ThingsPrismRefractionPower.TotalRefractionsTriggeredForProbe}");

            // TEST 3: Multi-Hit Attack (6 hits x 10 dmg from counter=0 -> hits 1,2,3=10, hit 4=5+5 ally, hits 5,6=10 -> 55 self, 5 ally, counter=2!)
            ThingsPrismRefractionPower.ResetProbeCounters();
            int sumBefore = sparrows.Sum(s => s.Creature.CurrentHp);
            int frontBeforeMulti = sparrows[0].Creature.CurrentHp;
            await DamageCmd.Attack(10m)
                .WithHitCount(6)
                .FromCard(previewStrike, null)
                .Targeting(sparrows[0].Creature)
                .WithNoAttackerAnim()
                .Execute(Choice);
            int sumAfter = sparrows.Sum(s => s.Creature.CurrentHp);
            int frontMultiDmg = frontBeforeMulti - sparrows[0].Creature.CurrentHp;
            int allyMultiDmg = (sumBefore - sumAfter) - frontMultiDmg;
            Assert(ThingsPrismRefractionPower.TotalRefractionsTriggeredForProbe == 1,
                $"6-hit attack expected exactly 1 refraction (on hit #4), got {ThingsPrismRefractionPower.TotalRefractionsTriggeredForProbe}");
            Assert(frontMultiDmg == 55, $"Multi-hit owner damage expected 55, got {frontMultiDmg}");
            Assert(allyMultiDmg == 5, $"Multi-hit reflected ally damage expected 5, got {allyMultiDmg}");
            Assert(sp0Power.DisplayAmount == 2, $"After 6 hits expected counter=2, got {sp0Power.DisplayAmount}");

            // TEST 4: Block Reduction & Ally Block Absorption + Vulnerable 1.5x Post-Modifier Reflection!
            // sp0Power currently at counter=2 -> 1 more hit primes it to 3!
            await CreatureCmd.GainBlock(sparrows[0].Creature, 100m, ValueProp.Move, null);
            await CreatureCmd.GainBlock(sparrows[1].Creature, 30m, ValueProp.Move, null);
            await CreatureCmd.GainBlock(sparrows[2].Creature, 30m, ValueProp.Move, null);
            // Hit #3 against 100 Block (blocked damage > 0 still counts!) -> primes to 3
            await DamageCmd.Attack(4m)
                .FromCard(previewStrike, null)
                .Targeting(sparrows[0].Creature)
                .WithNoAttackerAnim()
                .Execute(Choice);
            Assert(sp0Power.DisplayAmount == 3 && sp0Power.IsPrimed,
                $"Blocked 4-dmg hit #3 should prime counter to 3, got {sp0Power.DisplayAmount}");
            {
                int b0Before = sparrows[0].Creature.Block;
                int hp0Before = sparrows[0].Creature.CurrentHp;
                int b1Before = sparrows[1].Creature.Block;
                int b2Before = sparrows[2].Creature.Block;
                int hp1Before = sparrows[1].Creature.CurrentHp;
                int hp2Before = sparrows[2].Creature.CurrentHp;
                await DamageCmd.Attack(12m)
                    .FromCard(previewStrike, null)
                    .Targeting(sparrows[0].Creature)
                    .WithNoAttackerAnim()
                    .Execute(Choice);
                Assert(b0Before - sparrows[0].Creature.Block == 6 && sparrows[0].Creature.CurrentHp == hp0Before,
                    $"Primed owner with Block expected 6 Block lost (50% of 12), lost {b0Before - sparrows[0].Creature.Block}");
                int allyBlockUsed = (b1Before - sparrows[1].Creature.Block) + (b2Before - sparrows[2].Creature.Block);
                Assert(allyBlockUsed == 6 && sparrows[1].Creature.CurrentHp == hp1Before && sparrows[2].Creature.CurrentHp == hp2Before,
                    $"Ally Block expected to absorb 6 reflected dmg, absorbed {allyBlockUsed}");
            }
            foreach (var sp in sparrows)
                sp.Creature.LoseBlockInternal(sp.Creature.Block);

            // TEST 4b: Post-modifier Vulnerable 1.5x + Unpowered/Non-Attack Damage Counting & Reflection!
            // Advance 3 times using Unpowered damage (like Orbs/Poison/Thorns) -> primes counter to 3!
            for (int u = 1; u <= 3; u++)
            {
                int hp0U = sparrows[0].Creature.CurrentHp;
                await CreatureCmd.Damage(Choice, sparrows[0].Creature, 4m, ValueProp.Unpowered, player.Creature, null, null);
                Assert(hp0U - sparrows[0].Creature.CurrentHp == 4 && sp0Power.DisplayAmount == u,
                    $"Unpowered hit #{u} expected 4 dmg & counter={u}, got dmg={hp0U - sparrows[0].Creature.CurrentHp}, counter={sp0Power.DisplayAmount}");
            }
            Assert(sp0Power.IsPrimed, "3 unpowered damage hits must prime Prism Refraction!");
            // Trigger primed Vulnerable 14 * 1.5 = 21 -> 50% = 10 to owner AND 10 reflected to ally!
            await PowerCmd.Apply<VulnerablePower>(Choice, sparrows[0].Creature, 2m, player.Creature, null, silent: true);
            {
                int hp0Before = sparrows[0].Creature.CurrentHp;
                int allySumBefore = sparrows[1].Creature.CurrentHp + sparrows[2].Creature.CurrentHp;
                await DamageCmd.Attack(14m)
                    .FromCard(previewStrike, null)
                    .Targeting(sparrows[0].Creature)
                    .WithNoAttackerAnim()
                    .Execute(Choice);
                Assert(hp0Before - sparrows[0].Creature.CurrentHp == 10,
                    $"Vulnerable primed 14*1.5=21 -> expected 10 self dmg, got {hp0Before - sparrows[0].Creature.CurrentHp}");
                Assert(allySumBefore - (sparrows[1].Creature.CurrentHp + sparrows[2].Creature.CurrentHp) == 10,
                    $"Vulnerable primed 14*1.5=21 -> expected 10 reflected ally dmg, got {allySumBefore - (sparrows[1].Creature.CurrentHp + sparrows[2].Creature.CurrentHp)}");
            }
            if (sparrows[0].Creature.GetPower<VulnerablePower>() is { } vulnPower)
                await PowerCmd.Remove(vulnPower);

            // TEST 5: Primed Unpowered Unblockable Damage (e.g. Poison) Halves & Reflects Unblockable to Ally!
            for (int u = 0; u < 3; u++)
                await CreatureCmd.Damage(Choice, sparrows[0].Creature, 2m, ValueProp.Unpowered, player.Creature, null, null);
            Assert(sp0Power.IsPrimed, "Expected sp0Power primed before unblockable test");
            await CreatureCmd.GainBlock(sparrows[1].Creature, 20m, ValueProp.Move, null);
            await CreatureCmd.GainBlock(sparrows[2].Creature, 20m, ValueProp.Move, null);
            {
                int hp0Before = sparrows[0].Creature.CurrentHp;
                int allyHpBefore = sparrows[1].Creature.CurrentHp + sparrows[2].Creature.CurrentHp;
                await CreatureCmd.Damage(Choice, sparrows[0].Creature, 10m, ValueProp.Unpowered | ValueProp.Unblockable, null, null, null);
                Assert(hp0Before - sparrows[0].Creature.CurrentHp == 5,
                    $"Primed unblockable 10 dmg expected 5 self HP lost, got {hp0Before - sparrows[0].Creature.CurrentHp}");
                Assert(allyHpBefore - (sparrows[1].Creature.CurrentHp + sparrows[2].Creature.CurrentHp) == 5,
                    "Reflected unblockable damage must pierce ally Block for 5 HP!");
            }
            foreach (var sp in sparrows)
                sp.Creature.LoseBlockInternal(sp.Creature.Block);

            // TEST 6: AOE Attack with Mixed States (sp0 primed=3, sp1=2, sp2=0 -> 10 dmg AOE => sp0 takes 5+reflects 5, sp1 takes 10->primed, sp2 takes 10->1!)
            for (int u = 0; u < 3; u++)
                await CreatureCmd.Damage(Choice, sparrows[0].Creature, 1m, ValueProp.Unpowered, player.Creature, null, null);
            for (int u = 0; u < 2; u++)
                await CreatureCmd.Damage(Choice, sparrows[1].Creature, 1m, ValueProp.Unpowered, player.Creature, null, null);
            var sp1Power = sparrows[1].Creature.GetPower<ThingsPrismRefractionPower>()!;
            var sp2Power = sparrows[2].Creature.GetPower<ThingsPrismRefractionPower>()!;
            Assert(sp0Power.DisplayAmount == 3 && sp1Power.DisplayAmount == 2 && sp2Power.DisplayAmount == 0,
                $"Pre-AOE counters expected (3,2,0), got ({sp0Power.DisplayAmount},{sp1Power.DisplayAmount},{sp2Power.DisplayAmount})");
            ThingsPrismRefractionPower.ResetProbeCounters();
            int aoeSumBefore = sparrows.Sum(s => s.Creature.CurrentHp);
            int sp0PreAoe = sparrows[0].Creature.CurrentHp;
            await DamageCmd.Attack(10m)
                .FromCard(previewStrike, null)
                .TargetingAllOpponents(state)
                .WithNoAttackerAnim()
                .Execute(Choice);
            int aoeSumAfter = sparrows.Sum(s => s.Creature.CurrentHp);
            Assert(ThingsPrismRefractionPower.TotalRefractionsTriggeredForProbe == 1,
                $"AOE expected exactly 1 refraction (from sp0), got {ThingsPrismRefractionPower.TotalRefractionsTriggeredForProbe}");
            Assert(sp0PreAoe - sparrows[0].Creature.CurrentHp == 5,
                $"AOE primed sp0 expected 5 self dmg, got {sp0PreAoe - sparrows[0].Creature.CurrentHp}");
            Assert(aoeSumBefore - aoeSumAfter == 30,
                $"AOE 10x3 total flock damage expected 30 (5+5+10+10), got {aoeSumBefore - aoeSumAfter}");
            Assert(sp0Power.DisplayAmount == 0 && sp1Power.DisplayAmount == 3 && sp2Power.DisplayAmount == 1,
                $"Post-AOE counters expected (0,3,1), got ({sp0Power.DisplayAmount},{sp1Power.DisplayAmount},{sp2Power.DisplayAmount})");

            // TEST 7: All 3 Staggered Sparrow Moves & Spine Contact Timing!
            SparrowHitEvents.Clear();
            SparrowAttackCommands = 0;

            // 7a. sparrow_front: SHARD_PECK (SingleAttack 9, attack clip @ 0.48s)
            int playerHpBeforePeck = player.Creature.CurrentHp;
            await sparrows[0].PerformMove();
            Assert(playerHpBeforePeck - player.Creature.CurrentHp == 9,
                $"Shard Peck expected 9 dmg, dealt {playerHpBeforePeck - player.Creature.CurrentHp}");
            Assert(SparrowHitEvents.Count == 1 && SparrowHitEvents[0].clip == "attack" &&
                   Math.Abs(SparrowHitEvents[0].time - ThingsStainedGlassSparrow.AttackContact) < 0.05f,
                $"Shard Peck contact timing mismatch: {string.Join(",", SparrowHitEvents)}");

            // 7b. sparrow_mid: GLASS_FLURRY (MultiAttack 3x2 = 6, flurry clip @ 0.40s)
            SparrowHitEvents.Clear();
            int playerHpBeforeFlurry = player.Creature.CurrentHp;
            await sparrows[1].PerformMove();
            Assert(playerHpBeforeFlurry - player.Creature.CurrentHp == 6,
                $"Glass Flurry expected 3x2=6 dmg, dealt {playerHpBeforeFlurry - player.Creature.CurrentHp}");
            Assert(SparrowHitEvents.Count >= 1 && SparrowHitEvents[0].clip == "flurry",
                $"Glass Flurry animation mismatch: {string.Join(",", SparrowHitEvents)}");

            // 7c. sparrow_rear: PRISM_CHIME (+1 Strength to ALL 3 living sparrows + 5 Block to self!)
            int rearBlockBefore = sparrows[2].Creature.Block;
            await sparrows[2].PerformMove();
            Assert(sparrows[2].Creature.Block - rearBlockBefore == 5,
                $"Prism Chime expected +5 Block on caster, got {sparrows[2].Creature.Block - rearBlockBefore}");
            for (int i = 0; i < 3; i++)
            {
                Assert(sparrows[i].Creature.GetPowerAmount<StrengthPower>() == 1,
                    $"Prism Chime expected +1 Strength on sparrow[{i}], got {sparrows[i].Creature.GetPowerAmount<StrengthPower>()}");
            }

            // TEST 8: Primed Survival (50% Reduction Saves Owner) & Lethal Hit Still Reflects 50% to Living Ally!
            ActionSprites = [];
            ActionRoom = null;
            {
                DeactivateSyntheticCombat();
                var (lState, lSparrows) = StainedGlassSparrowsScenario(1, 0, seed: "sparrow-lethal-50");
                var lPlayer = lState.Players[0];
                CardModel lStrike = lPlayer.PlayerCombatState!.AllCards.OfType<StrikeIronclad>().First();
                foreach (var sp in lSparrows) await sp.BeforeCombatStart();
                // Prime sparrow[0] with 3 hits
                for (int u = 0; u < 3; u++)
                    await CreatureCmd.Damage(Choice, lSparrows[0].Creature, 1m, ValueProp.Unpowered, lPlayer.Creature, null, null);

                // 8a. At 10 HP, 16-dmg hit is halved to 8 -> survives at 2 HP and reflects 8 to an ally!
                lSparrows[0].Creature.SetCurrentHpInternal(10);
                int alliesHpBefore = lSparrows[1].Creature.CurrentHp + lSparrows[2].Creature.CurrentHp;
                await DamageCmd.Attack(16m)
                    .FromCard(lStrike, null)
                    .Targeting(lSparrows[0].Creature)
                    .WithNoAttackerAnim()
                    .Execute(Choice);
                Assert(lSparrows[0].Creature.IsAlive && lSparrows[0].Creature.CurrentHp == 2,
                    $"Primed 10 HP hit by 16 expected survival at 2 HP, got alive={lSparrows[0].Creature.IsAlive}, hp={lSparrows[0].Creature.CurrentHp}");
                Assert(alliesHpBefore - (lSparrows[1].Creature.CurrentHp + lSparrows[2].Creature.CurrentHp) == 8,
                    "Expected 8 reflected damage to surviving ally!");

                // 8b. Re-prime sparrow[0] at 4 HP: 16-dmg hit halves to 8 (kills sparrow[0]) AND STILL reflects 8 to an ally!
                lSparrows[0].Creature.SetCurrentHpInternal(20);
                for (int u = 0; u < 3; u++)
                    await CreatureCmd.Damage(Choice, lSparrows[0].Creature, 1m, ValueProp.Unpowered, lPlayer.Creature, null, null);
                lSparrows[0].Creature.SetCurrentHpInternal(4);
                int alliesBeforeKill = lSparrows[1].Creature.CurrentHp + lSparrows[2].Creature.CurrentHp;
                await DamageCmd.Attack(16m)
                    .FromCard(lStrike, null)
                    .Targeting(lSparrows[0].Creature)
                    .WithNoAttackerAnim()
                    .Execute(Choice);
                Assert(lSparrows[0].Creature.IsDead, "4 HP sparrow taking halved 8 dmg must die");
                Assert(alliesBeforeKill - (lSparrows[1].Creature.CurrentHp + lSparrows[2].Creature.CurrentHp) == 8,
                    "Lethal primed hit must still reflect 8 dmg to a surviving ally!");
                // With 2 sparrows remaining, both survivors keep Prism Refraction!
                Assert(lSparrows[1].Creature.HasPower<ThingsPrismRefractionPower>() &&
                       lSparrows[2].Creature.HasPower<ThingsPrismRefractionPower>(),
                    "With 2 living sparrows remaining, both must retain Prism Refraction!");
            }

            // TEST 9: Auto-Remove Buff When Last Teammate Dies (both direct kill & reflected-damage kill)!
            {
                DeactivateSyntheticCombat();
                var (sState, sSparrows) = StainedGlassSparrowsScenario(1, 0, seed: "sparrow-alone");
                CardModel sStrike = sState.Players[0].PlayerCombatState!.AllCards.OfType<StrikeIronclad>().First();
                foreach (var sp in sSparrows) await sp.BeforeCombatStart();

                await CreatureCmd.Kill(sSparrows[0].Creature, force: true);
                Assert(sSparrows[1].Creature.HasPower<ThingsPrismRefractionPower>() &&
                       sSparrows[2].Creature.HasPower<ThingsPrismRefractionPower>(),
                    "After 1st sparrow dies, remaining 2 must keep Prism Refraction!");

                await CreatureCmd.Kill(sSparrows[1].Creature, force: true);
                Assert(!sSparrows[2].Creature.HasPower<ThingsPrismRefractionPower>(),
                    "Last surviving sparrow MUST immediately have ThingsPrismRefractionPower removed!");

                sSparrows[2].Creature.SetMaxHpInternal(500);
                sSparrows[2].Creature.SetCurrentHpInternal(500);
                ThingsPrismRefractionPower.ResetProbeCounters();
                for (int k = 0; k < 5; k++)
                {
                    int hpBefore = sSparrows[2].Creature.CurrentHp;
                    await DamageCmd.Attack(12m)
                        .FromCard(sStrike, null)
                        .Targeting(sSparrows[2].Creature)
                        .WithNoAttackerAnim()
                        .Execute(Choice);
                    Assert(hpBefore - sSparrows[2].Creature.CurrentHp == 12,
                        $"Solo sparrow hit #{k} should take full 12 dmg, took {hpBefore - sSparrows[2].Creature.CurrentHp}");
                }
                Assert(ThingsPrismRefractionPower.TotalRefractionsTriggeredForProbe == 0,
                    "Solo sparrow must never trigger refraction!");
            }

            // TEST 9b: Auto-Remove Buff When Reflection Itself Kills the Last Teammate!
            {
                DeactivateSyntheticCombat();
                var (rState, rSparrows) = StainedGlassSparrowsScenario(1, 0, seed: "sparrow-reflect-kill-alone");
                var rPlayer = rState.Players[0];
                CardModel rStrike = rPlayer.PlayerCombatState!.AllCards.OfType<StrikeIronclad>().First();
                foreach (var sp in rSparrows) await sp.BeforeCombatStart();

                await CreatureCmd.Kill(rSparrows[2].Creature, force: true);
                Assert(rSparrows[0].Creature.HasPower<ThingsPrismRefractionPower>(), "Expected sp0 to keep power while sp1 lives");
                for (int u = 0; u < 3; u++)
                    await CreatureCmd.Damage(Choice, rSparrows[0].Creature, 1m, ValueProp.Unpowered, rPlayer.Creature, null, null);
                rSparrows[1].Creature.SetCurrentHpInternal(3);

                await DamageCmd.Attack(10m)
                    .FromCard(rStrike, null)
                    .Targeting(rSparrows[0].Creature)
                    .WithNoAttackerAnim()
                    .Execute(Choice);
                Assert(rSparrows[1].Creature.IsDead, "Reflected 5 dmg must kill 3 HP teammate");
                Assert(rSparrows[0].Creature.IsAlive && !rSparrows[0].Creature.HasPower<ThingsPrismRefractionPower>(),
                    "Once reflection kills the last teammate, Prism Refraction MUST be removed from the lone survivor!");
            }

            // TEST 10: High-Ascension (A9) & 4-Player Multiplayer Scaling / Determinism Check
            {
                DeactivateSyntheticCombat();
                var (a9State, a9Sparrows) = StainedGlassSparrowsScenario(playerCount: 4, ascension: 9, seed: "sparrow-a9-mp4");
                CardModel a9Strike = a9State.Players[0].PlayerCombatState!.AllCards.OfType<StrikeIronclad>().First();
                foreach (var sp in a9Sparrows) await sp.BeforeCombatStart();
                Assert(a9Sparrows[0].MinInitialHp == 38 && a9Sparrows[0].MaxInitialHp == 42,
                    $"A9 HP expected 38..42, got {a9Sparrows[0].MinInitialHp}..{a9Sparrows[0].MaxInitialHp}");
                Assert(a9Sparrows[0].ShardPeckDamage == 11 && a9Sparrows[0].GlassFlurryDamage == 4 && a9Sparrows[0].PrismChimeBlock == 6,
                    $"A9 move scaling mismatch: peck={a9Sparrows[0].ShardPeckDamage}, flurry={a9Sparrows[0].GlassFlurryDamage}, block={a9Sparrows[0].PrismChimeBlock}");

                // Verify deterministic 4-player attack execution
                await DamageCmd.Attack(10m)
                    .FromCard(a9Strike, null)
                    .Targeting(a9Sparrows[0].Creature)
                    .WithNoAttackerAnim()
                    .Execute(Choice);
            }

            // TEST 11: F2 40dbe1c5 regression — NJourneyCorridorBackground.EnsureStainedGlassBindings recovers cleanly
            // when CompressedTexture2D / Shader / StainedGlassPane objects are disposed externally (e.g. QuickSL / AssetCache eviction).
            {
                const string disposalBgPath = "res://scenes/backgrounds/things_stained_glass_sparrows_weak/things_stained_glass_sparrows_weak_background.tscn";
                var testBg = GD.Load<PackedScene>(disposalBgPath).Instantiate<NJourneyCorridorBackground>();
                var testBgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_stained_glass_sparrows_weak/layers/things_stained_glass_sparrows_weak_bg_00_a.tscn").Instantiate<Control>();
                testBgLayer.Visible = true;
                testBg.GetNode<Control>("Layer_00").AddChild(testBgLayer);
                var testFgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_stained_glass_sparrows_weak/layers/things_stained_glass_sparrows_weak_fg_a.tscn").Instantiate<Control>();
                testFgLayer.Visible = true;
                testBg.GetNode<Control>("Foreground").AddChild(testFgLayer);
                room.AddChild(testBg);
                try
                {
                    testBg._Process(0.016);
                    var bgType = typeof(NJourneyCorridorBackground);
                    var segList = (System.Collections.IList)bgType.GetField("_activeSegmentMasks", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(testBg)!;
                    Assert(segList.Count >= 1, "TEST 11: expected at least 1 active corridor segment mask.");
                    object seg0 = segList[0]!;
                    Type segType = seg0.GetType();
                    PropertyInfo lightProp = segType.GetProperty("StainedGlassLight")!;
                    PropertyInfo maskProp = segType.GetProperty("WindowMask")!;
                    PropertyInfo paneNodeProp = segType.GetProperty("StainedGlassPaneNode")!;
                    PropertyInfo paneMatProp = segType.GetProperty("StainedGlassPaneMaterial")!;
                    FieldInfo paneShaderField = bgType.GetField("_stainedGlassPaneShader", BindingFlags.Instance | BindingFlags.NonPublic)!;
                    var frontVeils = (List<ShaderMaterial>)bgType.GetField("_frontVeilMaterials", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(testBg)!;

                    var origLight = lightProp.GetValue(seg0) as Texture2D;
                    var origMask = maskProp.GetValue(seg0) as Texture2D;
                    var origPaneNode = paneNodeProp.GetValue(seg0) as TextureRect;
                    var origPaneTex = origPaneNode?.Texture;
                    var origShader = paneShaderField.GetValue(testBg) as Shader;
                    Assert(origLight != null && GodotObject.IsInstanceValid(origLight), "TEST 11: initial StainedGlassLight invalid.");
                    Assert(origMask != null && GodotObject.IsInstanceValid(origMask), "TEST 11: initial WindowMask invalid.");
                    Assert(origPaneNode != null && GodotObject.IsInstanceValid(origPaneNode), "TEST 11: initial StainedGlassPaneNode invalid.");
                    Assert(origPaneTex != null && GodotObject.IsInstanceValid(origPaneTex), "TEST 11: initial StainedGlassPane texture invalid.");
                    Assert(origShader != null && GodotObject.IsInstanceValid(origShader), "TEST 11: initial pane shader invalid.");

                    // Simulate external C# disposal of cached CompressedTexture2D & Shader handles (as seen in QuickSL / AssetCache eviction).
                    origLight!.Dispose();
                    origMask!.Dispose();
                    origPaneTex!.Dispose();
                    origShader!.Dispose();
                    Assert(!GodotObject.IsInstanceValid(origLight), "TEST 11: StainedGlassLight should report invalid after Dispose().");
                    Assert(!GodotObject.IsInstanceValid(origMask), "TEST 11: WindowMask should report invalid after Dispose().");

                    // Must recover without throwing ObjectDisposedException across repeated _Process ticks.
                    testBg._Process(0.016);
                    testBg._Process(0.016);

                    var recoveredLight = lightProp.GetValue(seg0) as Texture2D;
                    var recoveredMask = maskProp.GetValue(seg0) as Texture2D;
                    var recoveredPaneNode = paneNodeProp.GetValue(seg0) as TextureRect;
                    var recoveredPaneMat = paneMatProp.GetValue(seg0) as ShaderMaterial;
                    var recoveredShader = paneShaderField.GetValue(testBg) as Shader;
                    Assert(recoveredLight != null && GodotObject.IsInstanceValid(recoveredLight), "TEST 11: StainedGlassLight did not recover after Dispose().");
                    Assert(recoveredMask != null && GodotObject.IsInstanceValid(recoveredMask), "TEST 11: WindowMask did not recover after Dispose().");
                    Assert(recoveredPaneNode != null && GodotObject.IsInstanceValid(recoveredPaneNode) &&
                           recoveredPaneNode.Texture != null && GodotObject.IsInstanceValid(recoveredPaneNode.Texture),
                        "TEST 11: StainedGlassPane texture did not recover after Dispose().");
                    Assert(recoveredPaneMat != null && GodotObject.IsInstanceValid(recoveredPaneMat) &&
                           recoveredPaneMat.Shader != null && GodotObject.IsInstanceValid(recoveredPaneMat.Shader),
                        "TEST 11: StainedGlassPane material/shader did not recover after Dispose().");
                    Assert(recoveredShader != null && GodotObject.IsInstanceValid(recoveredShader), "TEST 11: _stainedGlassPaneShader did not recover after Dispose().");

                    foreach (ShaderMaterial fmat in frontVeils)
                    {
                        var veilLight = fmat.GetShaderParameter("stained_glass_light").AsGodotObject() as Texture2D;
                        var veilMask = fmat.GetShaderParameter("window_mask").AsGodotObject() as Texture2D;
                        Assert(veilLight != null && GodotObject.IsInstanceValid(veilLight), "TEST 11: front veil stained_glass_light invalid after recovery.");
                        Assert(veilMask != null && GodotObject.IsInstanceValid(veilMask), "TEST 11: front veil window_mask invalid after recovery.");
                    }

                    // Also verify freeing the StainedGlassPane node itself cleanly recreates it behind CorridorInterior.
                    recoveredPaneNode!.Free();
                    testBg._Process(0.016);
                    var recreatedPaneNode = paneNodeProp.GetValue(seg0) as TextureRect;
                    var interiorRect = (TextureRect)segType.GetProperty("InteriorRect")!.GetValue(seg0)!;
                    Assert(recreatedPaneNode != null && GodotObject.IsInstanceValid(recreatedPaneNode) &&
                           recreatedPaneNode.GetIndex() < interiorRect.GetIndex(),
                        "TEST 11: StainedGlassPane was not recreated behind CorridorInterior after Free().");
                }
                finally
                {
                    testBg.QueueFree();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
            }

            var summary = new
            {
                result = "PASS",
                verified_hover_preview_safe = true,
                verified_three_hit_cycle_and_fifty_percent_refract = true,
                verified_multi_hit_deterministic = true,
                verified_owner_and_ally_block_behavior = true,
                verified_vulnerable_post_modifier_refract = true,
                verified_unpowered_and_unblockable_counted_and_refracted = true,
                verified_aoe_mixed_counter_state = true,
                verified_lethal_and_survival_refract = true,
                verified_auto_remove_when_alone = true,
                verified_auto_remove_when_refract_kills_last_ally = true,
                verified_a9_and_4p_multiplayer = true,
                verified_stained_glass_disposal_recovery = true,
            };
            File.WriteAllText(Path.Combine(output, "summary.json"),
                JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print("ThingsStainedGlassSparrow action regression: PASS (3-hit 50% refract + auto-remove when alone)");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            nodes.Clear();
            foreach (var nc in syntheticCreatureNodes)
            {
                if (GodotObject.IsInstanceValid(nc)) nc.Free();
            }
            syntheticCreatureNodes.Clear();
            ActionRoom = null;
            ActionSprites = [];
            // Free probe room BEFORE deactivating combat so NCreatureStateDisplay._ExitTree() unsubscribes cleanly
            room.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task RenderStainedGlassSparrowsPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = StainedGlassSparrowsOutput(root, "preview");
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

        var (state, sparrows) = StainedGlassSparrowsScenario(playerCount: 1, ascension: 0, seed: "sparrow-preview");
        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        const string bgPath = "res://scenes/backgrounds/things_stained_glass_sparrows_weak/things_stained_glass_sparrows_weak_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_stained_glass_sparrows_weak/layers/things_stained_glass_sparrows_weak_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_stained_glass_sparrows_weak/layers/things_stained_glass_sparrows_weak_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var vfxLayer = new Control { Name = "PreviewVfxContainer", MouseFilter = Control.MouseFilterEnum.Ignore };
        room.AddChild(vfxLayer);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        Vector2[] slotPositions = [new(1135f, 765f), new(1420f, 695f), new(1705f, 755f)];
        var creatureNodes = new NCreature[3];
        var sprites = new Node2D[3];
        var skeletons = new GodotObject[3];
        var animStates = new GodotObject[3];
        var displays = new NCreatureStateDisplay?[3];

        var harmony = new Harmony("ThingsStainedGlassSparrows.PreviewRender");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SparrowCreatureNode)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));

        try
        {
            var refreshValues = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < 3; i++)
            {
                var nc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(nc, sparrows[i].Creature);
                var vis = GD.Load<PackedScene>("res://scenes/creature_visuals/stained_glass_sparrow.tscn").Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(nc, vis);
                nc.Position = slotPositions[i];
                ActionRoom = null;
                nodes.Add(nc);
                room.AddChild(nc);
                creatureNodes[i] = nc;
            }
            for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ActionRoom = room;

            bg.SetCelestialPhase(0.14f);
            bg.SetStainedGlassWindows(true, instant: true);
            bg.RefreshBindingsAndApply();

            for (int i = 0; i < 3; i++)
            {
                sprites[i] = creatureNodes[i].Visuals.GetNode<Node2D>("Visuals");
                sprites[i].Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                skeletons[i] = sprites[i].Call("get_skeleton").AsGodotObject()!;
                animStates[i] = sprites[i].Call("get_animation_state").AsGodotObject()!;
                displays[i] = (NCreatureStateDisplay?)typeof(NCreature)
                    .GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(creatureNodes[i]);

                await sparrows[i].BeforeCombatStart();
                await sparrows[i].AfterAddedToRoom();
                if (displays[i] != null)
                {
                    displays[i]!.Modulate = Colors.White;
                    refreshValues?.Invoke(displays[i], null);
                }

                // Start staggered idle_loop (120° across the 1.68s 2-beat agile little-bird loop)
                animStates[i].Call("clear_tracks");
                skeletons[i].Call("set_to_setup_pose");
                using Variant ev = animStates[i].Call("set_animation", "idle_loop", true, 0);
                var tr = ev.AsGodotObject()!;
                tr.Call("set_mix_duration", 0f);
                tr.Call("set_track_time", i * 0.56f);
                sprites[i].Call("update_skeleton", 0.0001f);
            }
            ActionSprites = sprites;
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            // Capture full 1920x1080 wide snapshots across Daylight / Dusk / Starry Night moods!
            async Task CaptureFullShot(string fileName)
            {
                bg._Process(0.016);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);
                using var fullShot = viewport.GetTexture().GetImage();
                fullShot.SavePng(Path.Combine(output, fileName));
            }
            bg.SetCelestialPhase(0.14f);
            await CaptureFullShot("full_day_01.png");
            bg.SetMood(JourneySkyMood.Dusk, instant: true);
            await CaptureFullShot("full_dusk_01.png");
            bg.SetMood(JourneySkyMood.StarryNight, instant: true);
            await CaptureFullShot("full_night_01.png");
            // Restore sunlit diagonal morning cathedral shafts for the animated combat showcase!
            bg.SetCelestialPhase(0.14f);
            bg._Process(0.016);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            const float fps = 20f;
            const float dt = 1f / fps;
            int globalFrame = 0;
            var manifest = new List<object>();
            // Wide 16:9 crop framing full Gothic stained-glass rose windows, colored shafts, floor caustics & all 3 sparrows!
            var cropRect = new Rect2I(420, 20, 1480, 833);
            var closeupRect = new Rect2I(920, 470, 740, 416);

            void PlayClip(int idx, string clip, bool loop)
            {
                animStates[idx].Call("clear_tracks");
                skeletons[idx].Call("set_to_setup_pose");
                using Variant ev = animStates[idx].Call("set_animation", clip, loop, 0);
                var tr = ev.AsGodotObject()!;
                tr.Call("set_mix_duration", 0f);
                if (!loop && clip != "die")
                {
                    animStates[idx].Call("add_animation", "idle_loop", 0f, true, 0);
                }
            }

            Vector2 AnchorOf(int idx) => creatureNodes[idx].VfxSpawnPosition;

            async Task StepSegment(string segId, string label, float dur, Func<float, Task>? onTime = null)
            {
                int steps = Math.Max(1, (int)Math.Ceiling(dur * fps));
                for (int s = 0; s <= steps; s++)
                {
                    float t = Math.Min(s * dt, dur);
                    if (onTime != null)
                        await onTime(t);
                    float stepDt = s == 0 ? 0.0001f : dt;
                    for (int i = 0; i < 3; i++)
                        sprites[i].Call("update_skeleton", stepDt);
                    bg._Process(dt);
                    foreach (Node child in vfxLayer.GetChildren())
                    {
                        if (child is NPrismRefractionBeamVfx beam)
                            beam.Advance(dt);
                    }
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using var fullImg = viewport.GetTexture().GetImage();
                    using var cropped = fullImg.GetRegion(cropRect);
                    cropped.Resize(960, 540, Image.Interpolation.Lanczos);
                    string fname = $"frame_{globalFrame:D4}.png";
                    cropped.SavePng(Path.Combine(output, fname));
                    manifest.Add(new { frame = globalFrame, file = fname, segment = segId, label, t = Math.Round(t, 3) });
                    globalFrame++;
                }
            }

            // 1. Staggered 3-Sparrow Flock Hover Idle (full 1.68s 2-beat poised avian 3D dual-face wingbeat!)
            await StepSegment("trio_idle", "彩窗残翼 ×3 · 荣耀手绘厚涂 × 错相平稳振翼悬停", 1.70f);

            // 2. Front Sparrow Shard Peck (attack)
            PlayClip(0, "attack", loop: false);
            await StepSegment("shard_peck", "碎晶啄击 · 灵巧扑啄 (10 伤害)", 1.05f);

            // 3. LIVE Prism Refraction Beam (front raises twin wings to block -> 0 self-damage! -> refracts 7 to mid!)
            bool beam1Fired = false;
            bool midHurtFired = false;
            int closeupIdx = 0;
            float[] closeupTimes = [0.16f, 0.22f, 0.30f, 0.42f];
            await StepSegment("prism_refract_1", "彩窗折射触发 · 双翼格挡本体免伤 (0) 并折半折射至队友!", 0.90f, async t =>
            {
                if (!beam1Fired && t >= 0.08f)
                {
                    beam1Fired = true;
                    // Twin stained-glass wings snap forward in front to shield -> owner takes 0 damage!
                    PlayClip(0, "hurt", loop: false);
                    bg.PulseStainedGlassRefraction(0.85f);
                    NPrismRefractionBeamVfx.PlayAt(
                        vfxLayer,
                        AnchorOf(0) + new Vector2(-18f, -6f),
                        AnchorOf(1),
                        addImmediately: true,
                        manualStepOnly: true);
                }
                if (!midHurtFired && t >= 0.19f)
                {
                    midHurtFired = true;
                    PlayClip(1, "hurt", loop: false);
                    sparrows[1].Creature.SetCurrentHpInternal(Math.Max(1, sparrows[1].Creature.CurrentHp - 7));
                    refreshValues?.Invoke(displays[1], null);
                }
                if (closeupIdx < closeupTimes.Length && t >= closeupTimes[closeupIdx])
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    using var fullRef = viewport.GetTexture().GetImage();
                    using var closeRef = fullRef.GetRegion(closeupRect);
                    closeRef.SavePng(Path.Combine(output, $"refract_closeup_{closeupIdx}.png"));
                    closeupIdx++;
                }
                await Task.CompletedTask;
            });

            // 4. Mid Sparrow Glass Flurry (2-hit banking wing slash)
            PlayClip(1, "flurry", loop: false);
            await StepSegment("glass_flurry", "彩羽连掠 · 双段振翼斜斩 (4×2 伤害)", 1.30f);

            // 5. Rear Sparrow Prism Chime (cast: Gothic cruciform sunburst -> +1 Str all allies + 8 Block)
            PlayClip(2, "cast", loop: false);
            bool chimeApplied = false;
            await StepSegment("prism_chime", "折光共鸣 · 全队 +1 力量 & 自身 +8 格挡", 1.15f, async t =>
            {
                if (!chimeApplied && t >= 0.54f)
                {
                    chimeApplied = true;
                    await CreatureCmd.GainBlock(sparrows[2].Creature, 8m, ValueProp.Move, null);
                    for (int i = 0; i < 3; i++)
                    {
                        await PowerCmd.Apply<StrengthPower>(Choice, sparrows[i].Creature, 1m, sparrows[2].Creature, null, silent: true);
                        refreshValues?.Invoke(displays[i], null);
                    }
                }
            });

            // 6. Second Prism Refraction Beam (mid shields for 0 dmg -> rear takes refracted half) + Front Shatter Collapse (die)
            bool beam2Fired = false;
            bool rearHurtFired = false;
            bool dieFired = false;
            await StepSegment("die_shatter", "碎窗陨落 · 彩璃残片坠地", 1.25f, async t =>
            {
                if (!beam2Fired && t >= 0.05f)
                {
                    beam2Fired = true;
                    PlayClip(1, "hurt", loop: false);
                    bg.PulseStainedGlassRefraction(0.85f);
                    NPrismRefractionBeamVfx.PlayAt(
                        vfxLayer,
                        AnchorOf(1) + new Vector2(-18f, -6f),
                        AnchorOf(2),
                        addImmediately: true,
                        manualStepOnly: true);
                }
                if (!rearHurtFired && t >= 0.16f)
                {
                    rearHurtFired = true;
                    PlayClip(2, "hurt", loop: false);
                    sparrows[2].Creature.SetCurrentHpInternal(Math.Max(1, sparrows[2].Creature.CurrentHp - 6));
                    refreshValues?.Invoke(displays[2], null);
                }
                if (!dieFired && t >= 0.15f)
                {
                    dieFired = true;
                    PlayClip(0, "die", loop: false);
                    sparrows[0].Creature.SetCurrentHpInternal(0);
                    refreshValues?.Invoke(displays[0], null);
                    PlayClip(2, "hurt", loop: false);
                    sparrows[2].Creature.SetCurrentHpInternal(Math.Max(1, sparrows[2].Creature.CurrentHp - 6));
                    refreshValues?.Invoke(displays[2], null);
                }
                await Task.CompletedTask;
            });

            // Capture full 1920x1080 wide snapshots of bg_00_b (6-window variant 02) & bg_00_c (shattered worn_01)!
            var layer00 = bg.GetNode<Control>("Layer_00");
            foreach (var (layerPath, shotName) in new[]
            {
                ("res://scenes/backgrounds/things_stained_glass_sparrows_weak/layers/things_stained_glass_sparrows_weak_bg_00_b.tscn", "full_day_02.png"),
                ("res://scenes/backgrounds/things_stained_glass_sparrows_weak/layers/things_stained_glass_sparrows_weak_bg_00_c.tscn", "full_day_worn_01.png"),
            })
            {
                for (int c = layer00.GetChildCount() - 1; c >= 0; c--)
                {
                    var child = layer00.GetChild(c);
                    if (child.Name != "ActorFloorShadows")
                    {
                        layer00.RemoveChild(child);
                        child.QueueFree();
                    }
                }
                var nextLayer = GD.Load<PackedScene>(layerPath).Instantiate<Control>();
                nextLayer.Visible = true;
                layer00.AddChild(nextLayer);
                layer00.MoveChild(nextLayer, 0);
                bg.RefreshBindingsAndApply();
                bg.SetCelestialPhase(0.14f);
                await CaptureFullShot(shotName);
            }

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ThingsStainedGlassSparrow preview render: PASS ({globalFrame} frames -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            nodes.Clear();
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            viewport.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
