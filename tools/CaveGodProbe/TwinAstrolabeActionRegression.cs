// Native headless gameplay regression + live Godot 4.5.1 preview renderer
// for ThingsTwinAstrolabe (Act 3 Normal Encounter: 双面星盘卫).
using System.Reflection;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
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
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static string TwinAstrolabeOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--twin-astrolabe-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/twin-astrolabe-actions", subdir);
    }

    private static bool TwinAstrolabeCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not ThingsTwinAstrolabe) return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static (CombatState state, ThingsTwinAstrolabe astrolabe) TwinAstrolabeScenario(
        int playerCount,
        int ascension = 0,
        string seed = "twin-astrolabe-probe")
    {
        var players = Enumerable.Range(1, playerCount)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);

        var encounter = (ThingsTwinAstrolabeEncounter)ModelDb.Encounter<ThingsTwinAstrolabeEncounter>().ToMutable();
        var room = new CombatRoom(encounter, run);
        run.PushRoom(room);
        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(1000);
            player.Creature.SetCurrentHpInternal(1000);
        }

        var astrolabe = (ThingsTwinAstrolabe)ModelDb.Monster<ThingsTwinAstrolabe>().ToMutable();
        var creature = room.CombatState.CreateCreature(astrolabe, CombatSide.Enemy, null);
        room.CombatState.AddCreature(creature);

        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, astrolabe);
    }

    private async Task VerifyTwinAstrolabeActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = TwinAstrolabeOutput(root, "actions");
        Directory.CreateDirectory(output);

        // 1. Encounter contract, Glory isolation & asset existence
        var enc = ModelDb.Encounter<ThingsTwinAstrolabeEncounter>();
        Assert(enc.RoomType == RoomType.Monster && !enc.IsWeak, "TwinAstrolabe must be Normal Act 3 Monster encounter");
        Assert(!ModelDb.Act<Glory>().AllEncounters.Any(e => e.Id == enc.Id), "Encounter must NOT alter vanilla Glory pool");
        Assert(ResourceLoader.Exists("res://scenes/creature_visuals/twin_astrolabe.tscn"), "Missing twin_astrolabe.tscn");
        Assert(ResourceLoader.Exists("res://scenes/backgrounds/things_twin_astrolabe_encounter/things_twin_astrolabe_encounter_background.tscn"), "Missing background scene");
        Assert(ResourceLoader.Exists("res://STS2_Things/animations/monsters/twin_astrolabe/twin_astrolabe_skel_data.tres"), "Missing Spine skel data");
        Assert(ResourceLoader.Exists("res://images/powers/things_astrolabe_sun_face_power.png"), "Missing Sun Face icon");
        Assert(ResourceLoader.Exists("res://images/powers/things_astrolabe_moon_face_power.png"), "Missing Moon Face icon");

        // 2. Live A0 gameplay: Sun start -> forced damage flip -> Moon Glance -> Lunar Veil -> natural flip -> Sun!
        var (state, astro) = TwinAstrolabeScenario(playerCount: 1, ascension: 0, seed: "astrolabe-a0-core");
        try
        {
            Player player = state.Players[0];
            Creature playerCreature = player.Creature;
            await astro.BeforeCombatStart();
            await astro.AfterAddedToRoom();
            astro.SetUpForCombat();
            astro.Creature.OnSideSwitch();
            astro.RollMove([playerCreature]);

            Assert(astro.Creature.MaxHp == 192, $"Expected A0 HP 192, got {astro.Creature.MaxHp}");
            Assert(astro.SolarSearDamage == 23 && astro.SunGlanceDamage == 14 &&
                   astro.LunarVeilDamage == 14 && astro.LunarVeilBlock == 17 &&
                   astro.MoonGlanceDamage == 12 && astro.MoonGlanceBlock == 9,
                $"Expected A0 moves SolarSear=23, SunGlance=14, LunarVeil=14/17, MoonGlance=12/9, got {astro.SolarSearDamage}, {astro.SunGlanceDamage}, {astro.LunarVeilDamage}/{astro.LunarVeilBlock}, {astro.MoonGlanceDamage}/{astro.MoonGlanceBlock}");
            Assert(!astro.IsMoonFace, "Must start on Sun-Lit hemisphere");
            Assert(astro.NextMove.Id == ThingsTwinAstrolabe.SolarSearMoveId, $"Expected SOLAR_SEAR_MOVE, got {astro.NextMove.Id}");
            Assert(astro.Creature.HasPower<ThingsAstrolabeSunFacePower>(), "Must have Sun Face power at start");
            Assert(ThingsTotemSkyState.GetMood(state) == JourneySkyMood.Daylight, "Must start in Daylight sky mood");

            // Deal 28 unblocked damage in one player turn -> forces mid-turn flip Sun -> Moon & cancels into MoonGlance!
            await CreatureCmd.Damage(Choice, [astro.Creature], 28m, ValueProp.Move, playerCreature, null, null);
            Assert(astro.IsMoonFace, "28 unblocked damage must force flip to Moon Face");
            Assert(astro.HasForceFlippedThisTurn, "Must lock forced flip for rest of player turn");
            Assert(astro.Creature.HasPower<ThingsAstrolabeMoonFacePower>(), "Must swap to Moon Face power");
            Assert(!astro.Creature.HasPower<ThingsAstrolabeSunFacePower>(), "Sun Face power must be removed");
            Assert(astro.NextMove.Id == ThingsTwinAstrolabe.MoonGlanceMoveId, $"Expected MOON_GLANCE_MOVE after interrupt, got {astro.NextMove.Id}");
            Assert(ThingsTotemSkyState.GetMood(state) == JourneySkyMood.StarryNight, "Sky mood must switch to StarryNight");

            // Additional 28 damage same turn must NOT flip back!
            await CreatureCmd.Damage(Choice, [astro.Creature], 28m, ValueProp.Move, playerCreature, null, null);
            Assert(astro.IsMoonFace, "Second 28 dmg in same turn must NOT force-flip again");

            // Enemy Turn 1: executes interrupted MoonGlanceMove (12 dmg + 9 Block, stays Moon Face for next turn's Lunar Veil!)
            int hpBefore = playerCreature.CurrentHp;
            await astro.Creature.TakeTurn();
            Assert(hpBefore - playerCreature.CurrentHp == 12, $"Expected MoonGlance 12 dmg, dealt {hpBefore - playerCreature.CurrentHp}");
            Assert(astro.Creature.Block == 9, $"Expected MoonGlance 9 Block, got {astro.Creature.Block}");
            Assert(astro.IsMoonFace, "MoonGlance recovery must stay on Moon Face");

            // Turn 2: rolls LunarVeilMove (14 dmg + 17 Block + 2 Weak) and naturally flips Moon -> Sun!
            astro.Creature.OnSideSwitch();
            await astro.BeforeSideTurnStart(Choice, CombatSide.Player, state.Players.Select(p => p.Creature).ToList(), state);
            Assert(!astro.HasForceFlippedThisTurn, "Player turn start must unlock forced flip");
            astro.RollMove([playerCreature]);
            Assert(astro.NextMove.Id == ThingsTwinAstrolabe.LunarVeilMoveId, $"Expected LUNAR_VEIL_MOVE, got {astro.NextMove.Id}");
            hpBefore = playerCreature.CurrentHp;
            await astro.Creature.TakeTurn();
            Assert(hpBefore - playerCreature.CurrentHp == 14, $"Expected LunarVeil 14 dmg, dealt {hpBefore - playerCreature.CurrentHp}");
            Assert(playerCreature.GetPowerAmount<WeakPower>() == ThingsTwinAstrolabe.LunarVeilWeakAmount, "LunarVeil must apply 2 Weak");
            Assert(!astro.IsMoonFace, "LunarVeil must naturally rotate back to Sun Face");
            Assert(ThingsTotemSkyState.GetMood(state) == JourneySkyMood.Daylight, "Sky mood must return to Daylight");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }

        // 3. Sun-Face retaliation Aflame lifecycle: Amount=3, NO forced Retain, Discard persistence, per-card ownership isolation.
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Instant;
        var aflameHarmony = new Harmony("ThingsTwinAstrolabe.AflameProbe");
        aflameHarmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        aflameHarmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.Wait), [typeof(float), typeof(CancellationToken), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionWait)));
        aflameHarmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.CustomScaledWait)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionScaledWait)));
        var (stateAflame, astroAflame) = TwinAstrolabeScenario(playerCount: 1, ascension: 0, seed: "astrolabe-aflame-cycle");
        try
        {
            ActionSprites = [];
            Player player = stateAflame.Players[0];
            await astroAflame.BeforeCombatStart();
            await astroAflame.AfterAddedToRoom();
            astroAflame.SetUpForCombat();

            foreach (CardModel existing in player.PlayerCombatState!.Hand.Cards.ToArray())
                await CardPileCmd.Add(existing, PileType.Discard, skipVisuals: true);

            CardModel strike = stateAflame.CreateCard<StrikeIronclad>(player);
            CardModel astroBurn = stateAflame.CreateCard<DefendIronclad>(player);
            await CardPileCmd.Add(strike, PileType.Hand, skipVisuals: true);
            await CardPileCmd.Add(astroBurn, PileType.Hand, skipVisuals: true);

            // Powered attack triggers Sun-Face retaliation ignition at Amount=3 without decrementing on the triggering Strike itself.
            await CardCmd.AutoPlay(Choice, strike, astroAflame.Creature, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
            Assert(astroBurn.Pile?.Type == PileType.Hand && astroBurn.Affliction is ThingsAflame { Amount: 3 },
                $"Sun-Face retaliation must afflict ThingsAflame(3) without ticking on trigger card (Pile={astroBurn.Pile?.Type}, Amount={astroBurn.Affliction?.Amount})");

            // Co-existence with ThingsArsonistEmberPower owning a different card: each controller ticks only its own card!
            CardModel emberBurn = stateAflame.CreateCard<DefendIronclad>(player);
            await CardPileCmd.Add(emberBurn, PileType.Hand, skipVisuals: true);
            await ThingsArsonistEmberPower.ApplyOrQueueAsync(Choice, player.Creature, astroAflame.Creature, igniteCardLimit: 1);
            await Hook.AfterPlayerTurnStart(stateAflame, Choice, player);
            var ember = player.Creature.GetPower<ThingsArsonistEmberPower>()!;
            Assert(ember.OwnsCard(emberBurn) && !ember.OwnsCard(astroBurn),
                "ThingsArsonistEmberPower.OwnsCard must track only its own ignited card");

            CardModel play1 = stateAflame.CreateCard<DefendIronclad>(player);
            await CardPileCmd.Add(play1, PileType.Hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, play1, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
            Assert(astroBurn.Affliction is ThingsAflame { Amount: 2 } && emberBurn.Affliction is ThingsAflame { Amount: 2 },
                $"Both controllers must tick their own card 3 -> 2 once (astro={astroBurn.Affliction?.Amount}, ember={emberBurn.Affliction?.Amount})");

            // BeforeFlush must NOT force Retain; flushing to Discard preserves Amount=2 across plays!
            await Hook.BeforeFlush(stateAflame, player);
            Assert(!astroBurn.ShouldRetainThisTurn && !emberBurn.ShouldRetainThisTurn,
                "BeforeFlush must NOT grant forced Retain to Aflame cards");
            foreach (CardModel toFlush in player.PlayerCombatState.Hand.Cards.Where(c => !c.ShouldRetainThisTurn).ToArray())
                await CardPileCmd.Add(toFlush, PileType.Discard, skipVisuals: true);
            player.PlayerCombatState.EndOfTurnCleanup();

            Assert(astroBurn.Pile?.Type == PileType.Discard && astroBurn.Affliction is ThingsAflame { Amount: 2 },
                $"Astrolabe Aflame card must flush to Discard keeping Amount=2 (Pile={astroBurn.Pile?.Type}, Amount={astroBurn.Affliction?.Amount})");
            Assert(emberBurn.Pile?.Type == PileType.Discard && emberBurn.Affliction is ThingsAflame { Amount: 2 },
                $"Ember Aflame card must flush to Discard keeping Amount=2 (Pile={emberBurn.Pile?.Type}, Amount={emberBurn.Affliction?.Amount})");

            CardModel playWhileDiscarded = stateAflame.CreateCard<DefendIronclad>(player);
            await CardPileCmd.Add(playWhileDiscarded, PileType.Hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, playWhileDiscarded, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
            Assert(astroBurn.Affliction is ThingsAflame { Amount: 2 } && emberBurn.Affliction is ThingsAflame { Amount: 2 },
                $"Playing while cards wait in Discard must NOT decrement Amount (astro={astroBurn.Affliction?.Amount}, ember={emberBurn.Affliction?.Amount})");

            // Redraw only astroBurn into Hand -> resumes countdown 2 -> 1 -> 0 (Exhaust) while emberBurn remains untouched in Discard.
            await CardPileCmd.Add(astroBurn, PileType.Hand, skipVisuals: true);
            CardModel play2 = stateAflame.CreateCard<DefendIronclad>(player);
            CardModel play3 = stateAflame.CreateCard<DefendIronclad>(player);
            await CardPileCmd.Add(play2, PileType.Hand, skipVisuals: true);
            await CardPileCmd.Add(play3, PileType.Hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, play2, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
            Assert(astroBurn.Pile?.Type == PileType.Hand && astroBurn.Affliction is ThingsAflame { Amount: 1 },
                $"Redrawn Astrolabe Aflame card must decrement 2 -> 1 (Amount={astroBurn.Affliction?.Amount})");
            await CardCmd.AutoPlay(Choice, play3, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
            Assert(astroBurn.Pile?.Type == PileType.Exhaust && astroBurn.Affliction == null,
                $"Redrawn Astrolabe Aflame card must exhaust on 1 -> 0 (Pile={astroBurn.Pile?.Type}, Affliction={astroBurn.Affliction})");
            Assert(emberBurn.Pile?.Type == PileType.Discard && emberBurn.Affliction is ThingsAflame { Amount: 2 } &&
                   player.Creature.HasPower<ThingsArsonistEmberPower>(),
                "Unrelated Ember Aflame card waiting in Discard must stay untouched with power alive");
        }
        finally
        {
            aflameHarmony.UnpatchAll(aflameHarmony.Id);
            DeactivateSyntheticCombat();
        }

        // 4. A9 + 4P scaling check
        var (stateA9, astroA9) = TwinAstrolabeScenario(playerCount: 4, ascension: 9, seed: "astrolabe-a9-4p");
        try
        {
            await astroA9.BeforeCombatStart();
            await astroA9.AfterAddedToRoom();
            Assert(astroA9.MinInitialHp == 210, $"Expected A9 base HP 210, got {astroA9.MinInitialHp}");
            Assert(astroA9.FlipThreshold == 32, $"Expected A9 FlipThreshold 32, got {astroA9.FlipThreshold}");
            Assert(astroA9.SolarSearDamage == 27, $"Expected A9 SolarSear 27, got {astroA9.SolarSearDamage}");
            Assert(astroA9.SunGlanceDamage == 17, $"Expected A9 SunGlance 17, got {astroA9.SunGlanceDamage}");
            Assert(astroA9.LunarVeilDamage == 17 && astroA9.LunarVeilBlock == 20,
                $"Expected A9 LunarVeil 17 dmg / 20 Block, got {astroA9.LunarVeilDamage} / {astroA9.LunarVeilBlock}");
            Assert(astroA9.MoonGlanceDamage == 14 && astroA9.MoonGlanceBlock == 11,
                $"Expected A9 MoonGlance 14 dmg / 11 Block, got {astroA9.MoonGlanceDamage} / {astroA9.MoonGlanceBlock}");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }

        File.WriteAllText(Path.Combine(output, "summary.json"), JsonSerializer.Serialize(new
        {
            pass = true,
            a0Hp = 192,
            a9Hp = 210,
            a0FlipThreshold = 28,
            a9FlipThreshold = 32,
            a0SolarSear = 23,
            a9SolarSear = 27,
            a0SunGlance = 14,
            a9SunGlance = 17,
            a0LunarVeilDmg = 14,
            a9LunarVeilDmg = 17,
            a0LunarVeilBlock = 17,
            a9LunarVeilBlock = 20,
            a0MoonGlanceDmg = 12,
            a9MoonGlanceDmg = 14,
            a0MoonGlanceBlock = 9,
            a9MoonGlanceBlock = 11,
            skyMoodSync = true,
        }, new JsonSerializerOptions { WriteIndented = true }));

        GD.Print("ThingsTwinAstrolabe action regression: PASS (Sun<->Moon flip=28/32, SolarSear=23/27, LunarVeil=14/17+17/20Blk+2Weak, SkySync+A9+4P OK)");
    }

    private async Task RenderTwinAstrolabePreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = TwinAstrolabeOutput(root, "preview");
        Directory.CreateDirectory(output);
        foreach (string f in Directory.GetFiles(output, "frame_*.png")) File.Delete(f);
        foreach (string f in Directory.GetFiles(output, "flip_closeup_*.png")) File.Delete(f);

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

        var (state, astro) = TwinAstrolabeScenario(playerCount: 1, ascension: 0, seed: "astrolabe-preview");
        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        const string bgPath = "res://scenes/backgrounds/things_twin_astrolabe_encounter/things_twin_astrolabe_encounter_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_twin_astrolabe_encounter/layers/things_twin_astrolabe_encounter_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_twin_astrolabe_encounter/layers/things_twin_astrolabe_encounter_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var vfxLayer = new Control { Name = "PreviewVfxContainer", MouseFilter = Control.MouseFilterEnum.Ignore };
        room.AddChild(vfxLayer);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        Vector2 astroPos = new(1375f, 755f);

        var harmony = new Harmony("ThingsTwinAstrolabe.PreviewRender");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TwinAstrolabeCreatureNode)));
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

            var nc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(nc, astro.Creature);
            var vis = GD.Load<PackedScene>("res://scenes/creature_visuals/twin_astrolabe.tscn").Instantiate<NCreatureVisuals>();
            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(nc, vis);
            nc.Position = astroPos;
            ActionRoom = null;
            nodes.Add(nc);
            room.AddChild(nc);

            for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ActionRoom = room;

            bg.SetMood(JourneySkyMood.Daylight, instant: true);
            bg.RefreshBindingsAndApply();

            var astroSprite = nc.Visuals.GetNode<Node2D>("Visuals");
            astroSprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            var astroSkel = astroSprite.Call("get_skeleton").AsGodotObject()!;
            var astroState = astroSprite.Call("get_animation_state").AsGodotObject()!;
            var astroDisplay = (NCreatureStateDisplay?)typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(nc);

            await astro.BeforeCombatStart();
            await astro.AfterAddedToRoom();
            if (astroDisplay != null)
            {
                astroDisplay.Modulate = Colors.White;
                refreshValues?.Invoke(astroDisplay, null);
            }

            void PlayClip(string clip, bool loop, string? chainLoop = "idle_loop")
            {
                astroState.Call("clear_tracks");
                astroSkel.Call("set_to_setup_pose");
                using Variant ev = astroState.Call("set_animation", clip, loop, 0);
                var tr = ev.AsGodotObject()!;
                tr.Call("set_mix_duration", 0f);
                if (!loop && chainLoop != null)
                    astroState.Call("add_animation", chainLoop, 0f, true, 0);
            }

            PlayClip("idle_loop", loop: true);
            astroSprite.Call("update_skeleton", 0.0001f);
            ActionSprites = [astroSprite];
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            // Capture full 1920x1080 Daylight Sun-Lit wide shot
            bg._Process(0.016);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            RenderingServer.ForceDraw(false);
            using (var fullSun = viewport.GetTexture().GetImage())
                fullSun.SavePng(Path.Combine(output, "full_daylight_sun.png"));

            const float fps = 20f;
            const float dt = 1f / fps;
            int globalFrame = 0;
            var manifest = new List<object>();
            var cropRect = new Rect2I(540, 125, 1344, 756);
            var closeupRect = new Rect2I(975, 290, 768, 432);

            async Task StepSegment(string segId, string label, float dur, Func<float, Task>? onTime = null)
            {
                int steps = Math.Max(1, (int)Math.Ceiling(dur * fps));
                for (int s = 0; s <= steps; s++)
                {
                    float t = Math.Min(s * dt, dur);
                    if (onTime != null) await onTime(t);
                    float stepDt = s == 0 ? 0.0001f : dt;
                    astroSprite.Call("update_skeleton", stepDt);
                    bg._Process(dt);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using var full = viewport.GetTexture().GetImage();
                    using var cropped = full.GetRegion(cropRect);
                    cropped.Resize(960, 540, Image.Interpolation.Lanczos);
                    string fname = $"frame_{globalFrame:D4}.png";
                    cropped.SavePng(Path.Combine(output, fname));
                    manifest.Add(new { frame = globalFrame, file = fname, segment = segId, label, t = Math.Round(t, 3) });
                    globalFrame++;
                }
            }

            // 1. Sun-Lit Gyroscopic Idle (Daylight corridor)
            await StepSegment("sun_idle", "烈日面待机 · 独立青铜星盘环进动与异步熔岩双星", 1.50f);

            // 2. Solar Sear heavy lunge + Solar Flare Crescent Slash (`attack_sun`)
            PlayClip("attack_sun", loop: false, chainLoop: "idle_loop");
            await StepSegment("solar_sear", "烈日焚斩 · 锁角蓄力、流星猛扑与灼热日弧斩击", 1.30f);

            // 3. Nightfall 180° 3D Planetary + Astrolabe Ring Turn (`flip_to_moon` 1.20s, flip_snap @ 0.54s) + Daylight -> StarryNight sky fade + 4-panel closeups!
            PlayClip("flip_to_moon", loop: false, chainLoop: "idle_moon");
            bool skyToNight = false;
            int closeIdx = 0;
            float[] closeTimes = [0.28f, 0.44f, 0.56f, 0.78f];
            await StepSegment("flip_to_moon", "暮光入夜 · 星球 180° 自转与星环 3D 旋转入静月", 1.25f, async t =>
            {
                if (!skyToNight && t >= 0.54f)
                {
                    skyToNight = true;
                    bg.SetMood(JourneySkyMood.StarryNight, instant: false, fadeSeconds: 0.75f);
                    if (astro.Creature.GetPower<ThingsAstrolabeSunFacePower>() is { } sp)
                        await PowerCmd.Remove(sp);
                    if (!astro.Creature.HasPower<ThingsAstrolabeMoonFacePower>())
                        await PowerCmd.Apply<ThingsAstrolabeMoonFacePower>(Choice, astro.Creature, 28m, astro.Creature, null);
                    refreshValues?.Invoke(astroDisplay, null);
                }
                if (closeIdx < closeTimes.Length && t >= closeTimes[closeIdx])
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    using var fullRef = viewport.GetTexture().GetImage();
                    using var closeRef = fullRef.GetRegion(closeupRect);
                    closeRef.SavePng(Path.Combine(output, $"flip_closeup_{closeIdx}.png"));
                    closeIdx++;
                }
            });

            // Capture full 1920x1080 StarryNight Moon-Lit wide shot!
            bg.SetMood(JourneySkyMood.StarryNight, instant: true);
            bg._Process(0.016);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            RenderingServer.ForceDraw(false);
            using (var fullMoon = viewport.GetTexture().GetImage())
                fullMoon.SavePng(Path.Combine(output, "full_starry_moon.png"));

            // 4. Moon-Lit Idle -> Lunar Veil (`cast_moon`) with concentric icy frost barrier wave!
            await StepSegment("moon_idle", "静月面待机 · 星海夜空与银环冰晶轨道呼吸", 0.90f);
            PlayClip("cast_moon", loop: false, chainLoop: "idle_moon");
            await StepSegment("lunar_veil", "静月障幕 · 银环平举聚能与径向冰霜结界展开", 1.35f);

            // 5. Dawn Sunrise Reverse 180° 3D Turn (`flip_to_sun` 1.20s, flip_snap @ 0.54s) + StarryNight -> Daylight sky fade!
            PlayClip("flip_to_sun", loop: false, chainLoop: "idle_loop");
            bool skyToDay = false;
            await StepSegment("flip_to_sun", "破晓日出 · 反向 180° 星球与星环旋转重返烈日", 1.25f, async t =>
            {
                if (!skyToDay && t >= 0.54f)
                {
                    skyToDay = true;
                    bg.SetMood(JourneySkyMood.Daylight, instant: false, fadeSeconds: 0.75f);
                    if (astro.Creature.GetPower<ThingsAstrolabeMoonFacePower>() is { } mp)
                        await PowerCmd.Remove(mp);
                    if (!astro.Creature.HasPower<ThingsAstrolabeSunFacePower>())
                        await PowerCmd.Apply<ThingsAstrolabeSunFacePower>(Choice, astro.Creature, 28m, astro.Creature, null);
                    refreshValues?.Invoke(astroDisplay, null);
                }
            });

            // 6. Gravitational Collapse Death (`die_sun`): quadratic ½gt² floor crash + off-axis ring clatter + debris bounce!
            PlayClip("die_sun", loop: false, chainLoop: null);
            await StepSegment("die_sun", "引力崩解 · 裂纹熄灭、重力砸地与星盘环错位倾倒", 1.30f);

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ThingsTwinAstrolabe preview render: PASS ({globalFrame} frames -> {output})");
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
