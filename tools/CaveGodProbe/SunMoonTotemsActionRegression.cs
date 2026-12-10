// Headless gameplay, cross-turn Aflame/Frozen cycle persistence, sky-switching Dominion & Spine timing regression probe
// for 日之图腾与月之图腾 (ThingsSunMoonTotemsEncounter).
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
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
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
using STS2_Things.Afflictions;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static string SunMoonOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--sun-moon-totems-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/sun-moon-totems-actions", subdir);
    }

    private static readonly List<(string actor, string kind, string clip, float time)> TotemReleases = [];
    private static readonly List<object> TotemHits = [];
    private static readonly List<float> TotemHitTimes = [];
    private static readonly List<string> TotemHitClips = [];
    private static int TotemAttackCommands;

    private static Node2D? TotemSpriteFor(Creature? creature)
    {
        if (creature?.Monster is ThingsSunTotem && ActionSprites.Length >= 1)
            return ActionSprites[0];
        if (creature?.Monster is ThingsMoonTotem && ActionSprites.Length >= 2)
            return ActionSprites[1];
        return null;
    }

    private static void TotemMoment(Creature? creature, string kind)
    {
        if (TotemSpriteFor(creature) is not { } sprite)
            return;
        using var track = new MegaSprite(sprite).GetAnimationState().GetCurrent(0);
        if (track != null)
        {
            string actor = creature!.Monster is ThingsSunTotem ? "sun" : "moon";
            TotemReleases.Add((actor, kind, track.GetAnimationName(), track.GetTrackTime()));
        }
    }

    private static void RecordTotemPower(PowerModel __instance)
    {
        if (__instance is StrengthPower or ThingsArsonistEmberPower or ThingsFrostBindPower or WeakPower)
        {
            Creature? actor = __instance.Applier?.Monster is ThingsSunTotem or ThingsMoonTotem
                ? __instance.Applier
                : (__instance.Owner?.Monster is ThingsSunTotem or ThingsMoonTotem ? __instance.Owner : null);
            TotemMoment(actor, __instance.GetType().Name);
        }
    }

    private static void RecordTotemBlock(Creature creature, decimal amount)
    {
        _ = amount;
        if (creature.Monster is ThingsSunTotem or ThingsMoonTotem)
        {
            TotemMoment(creature, "block");
        }
    }

    private static bool TotemCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not (ThingsSunTotem or ThingsMoonTotem))
            return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static void RecordTotemAttack(AttackCommand __instance)
    {
        if (__instance.Attacker?.Monster is not (ThingsSunTotem or ThingsMoonTotem))
            return;
        TotemAttackCommands++;
        Creature attacker = __instance.Attacker;
        __instance.BeforeDamage(() =>
        {
            if (TotemSpriteFor(attacker) is not { } sprite)
                return Task.CompletedTask;
            var state = new MegaSprite(sprite).GetAnimationState();
            using var track = state.GetCurrent(0);
            float time = track!.GetTrackTime();
            string clip = track.GetAnimationName();
            TotemHitTimes.Add(time);
            TotemHitClips.Add(clip);
            TotemHits.Add(new { actor = attacker.Monster is ThingsSunTotem ? "sun" : "moon", clock = ActionClock, time, clip });
            return Task.CompletedTask;
        });
    }

    private static (CombatState state, ThingsSunTotem sun, ThingsMoonTotem moon) SunMoonScenario(
        int count,
        int ascension = 0,
        string seed = "sun-moon-totems-actions")
    {
        var players = Enumerable.Range(1, count)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);
        var room = new CombatRoom(ModelDb.Encounter<ThingsSunMoonTotemsEncounter>().ToMutable(), run);
        run.PushRoom(room);
        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(10000);
            player.Creature.SetCurrentHpInternal(10000);
        }

        var sun = Add<ThingsSunTotem>(room.CombatState, ThingsSunMoonTotemsEncounter.SunSlot);
        var moon = Add<ThingsMoonTotem>(room.CombatState, ThingsSunMoonTotemsEncounter.MoonSlot);
        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, sun, moon);
    }

    private static async Task ClearPlayerHandForTotemTest(Player player)
    {
        foreach (CardModel card in player.PlayerCombatState!.Hand.Cards.ToArray())
        {
            if (card.Affliction is ThingsAflame or ThingsFrozen)
                CardCmd.ClearAffliction(card);
            await CardPileCmd.Add(card, PileType.Discard, skipVisuals: true);
        }
    }

    private async Task VerifySunMoonTotemsActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = SunMoonOutput(root, "actions");
        Directory.CreateDirectory(output);
        MegaCrit.Sts2.Core.Localization.LocManager.Initialize();
        SaveManager.Instance.InitPrefsDataForTest();
        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        // 1. ModelDb registration, power HUD icons, ThingsFrozen overlay & NFrozenCardOverlay effect scene,
        //    encounter scene slots ("sun", "moon"), and custom Journey Corridor background scene & layers.
        {
            var encounter = ModelDb.Encounter<ThingsSunMoonTotemsEncounter>();
            Assert(encounter.HasScene, "ThingsSunMoonTotemsEncounter must have HasScene == true");
            Assert(encounter.Slots.SequenceEqual([ThingsSunMoonTotemsEncounter.SunSlot, ThingsSunMoonTotemsEncounter.MoonSlot]),
                $"ThingsSunMoonTotemsEncounter slots mismatch: [{string.Join(", ", encounter.Slots)}]");

            var sunProto = ModelDb.Monster<ThingsSunTotem>();
            var moonProto = ModelDb.Monster<ThingsMoonTotem>();
            Assert(sunProto != null && moonProto != null, "Sun/Moon Totem models missing in ModelDb");

            foreach (var power in new PowerModel[]
            {
                ModelDb.Power<ThingsSolarDominionPower>(),
                ModelDb.Power<ThingsLunarDominionPower>(),
                ModelDb.Power<ThingsFrostBindPower>(),
                ModelDb.Power<ThingsArsonistEmberPower>(),
            })
            {
                Assert(ResourceLoader.Exists(power.PackedIconPath) && power.Icon != null,
                    $"Totem power HUD icon missing: {power.Id} ({power.PackedIconPath})");
                Assert(ResourceLoader.Exists(power.ResolvedBigIconPath),
                    $"Totem power big icon missing: {power.Id} ({power.ResolvedBigIconPath})");
            }

            string frozenOverlayPath = ModelDb.Affliction<ThingsFrozen>().OverlayPath;
            Assert(frozenOverlayPath == "res://scenes/cards/overlays/afflictions/things_frozen.tscn" &&
                   ResourceLoader.Exists(frozenOverlayPath),
                $"ThingsFrozen overlay scene missing: {frozenOverlayPath}");
            {
                var packedOverlay = GD.Load<PackedScene>(frozenOverlayPath);
                Assert(packedOverlay != null, $"Failed to load PackedScene {frozenOverlayPath}");
                var overlayInstance = packedOverlay!.Instantiate();
                Assert(overlayInstance != null, $"Failed to instantiate {frozenOverlayPath}");
                overlayInstance!.Free();
            }

            Assert(ResourceLoader.Exists(NFrozenCardOverlay.EffectScenePath),
                $"NFrozenCardOverlay effect scene missing: {NFrozenCardOverlay.EffectScenePath}");
            {
                var packedEffect = GD.Load<PackedScene>(NFrozenCardOverlay.EffectScenePath);
                Assert(packedEffect != null, $"Failed to load PackedScene {NFrozenCardOverlay.EffectScenePath}");
                var effectInstance = packedEffect!.Instantiate();
                Assert(effectInstance != null, $"Failed to instantiate {NFrozenCardOverlay.EffectScenePath}");
                effectInstance!.Free();
            }

            const string encounterScenePath = "res://scenes/encounters/things_sun_moon_totems_encounter.tscn";
            Assert(ResourceLoader.Exists(encounterScenePath), $"Encounter scene missing: {encounterScenePath}");
            {
                var packedEnc = GD.Load<PackedScene>(encounterScenePath);
                Assert(packedEnc != null, $"Failed to load PackedScene {encounterScenePath}");
                var encInstance = packedEnc!.Instantiate();
                Assert(encInstance != null, $"Failed to instantiate {encounterScenePath}");
                Assert(encInstance!.FindChild(ThingsSunMoonTotemsEncounter.SunSlot, recursive: true, owned: false) != null &&
                       encInstance.FindChild(ThingsSunMoonTotemsEncounter.MoonSlot, recursive: true, owned: false) != null,
                    "things_sun_moon_totems_encounter.tscn missing 'sun' or 'moon' slot marker");
                encInstance.Free();
            }

            const string bgPath = "res://scenes/backgrounds/things_sun_moon_totems_encounter/things_sun_moon_totems_encounter_background.tscn";
            Assert(ResourceLoader.Exists(bgPath), $"Sun/Moon background missing: {bgPath}");
            {
                var packedBg = GD.Load<PackedScene>(bgPath);
                Assert(packedBg != null, $"Failed to load PackedScene {bgPath}");
                var bgInstance = packedBg!.Instantiate();
                Assert(bgInstance is NJourneyCorridorBackground,
                    $"things_sun_moon_totems_encounter_background.tscn root must be NJourneyCorridorBackground, got {bgInstance?.GetType().Name}");
                bgInstance!.Free();
            }

            var bgAssets = new BackgroundAssets("things_sun_moon_totems_encounter", new Rng(1u));
            Assert(bgAssets.BackgroundScenePath == bgPath &&
                   bgAssets.BgLayers.Count > 0 &&
                   !string.IsNullOrWhiteSpace(bgAssets.FgLayer),
                $"BackgroundAssets('things_sun_moon_totems_encounter') did not resolve expected layers: bg={bgAssets.BgLayers.Count}, fg={bgAssets.FgLayer}");
        }

        var room = new CaveGodProbeRoom();
        AddChild(room);
        ActionRoom = room;
        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var harmony = new Harmony("ThingsSunMoonTotems.ActionProbe");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.Wait), [typeof(float), typeof(CancellationToken), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionWait)));
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.CustomScaledWait)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionScaledWait)));
        harmony.Patch(AccessTools.Method(typeof(AttackCommand), nameof(AttackCommand.Execute)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordTotemAttack)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TotemCreatureNode)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
        {
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        }
        harmony.Patch(AccessTools.Method(typeof(PowerModel), nameof(PowerModel.ApplyInternal)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordTotemPower)));
        harmony.Patch(AccessTools.Method(typeof(PowerModel), nameof(PowerModel.SetAmount)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordTotemPower)));
        harmony.Patch(AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.GainBlock),
            [typeof(Creature), typeof(decimal), typeof(ValueProp), typeof(CardPlay), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordTotemBlock)));

        var results = new List<object>();
        try
        {
            string[] expectedTriggers = ["Idle", "Attack", "Cast", "Hit", "Dead", "PowerUp", "Revive", "Summon", "Defend"];
            string[] expectedClips = ["idle_loop", "cast", "attack", "power_up", "defend", "hurt", "die", "summon", "revive"];

            foreach (int count in new[] { 1, 2, 4 })
            foreach (var mode in new[] { FastModeType.Normal, FastModeType.Fast, FastModeType.Instant })
            {
                var (state, sun, moon) = SunMoonScenario(count);
                decimal blockFactor = count <= 2 ? count : count * ProbeRuntimeApi.MultiplayerScaling(state.Encounter, state.RunState.CurrentActIndex);

                // Mount both Spine visuals and verify all 9 triggers + all 9 clips exist.
                var sunNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(sunNode, sun.Creature);
                var sunVisuals = GD.Load<PackedScene>("res://scenes/creature_visuals/sun_totem.tscn").Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(sunNode, sunVisuals);

                var moonNode = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(moonNode, moon.Creature);
                var moonVisuals = GD.Load<PackedScene>("res://scenes/creature_visuals/moon_totem.tscn").Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(moonNode, moonVisuals);

                ActionRoom = null;
                nodes.Add(sunNode);
                nodes.Add(moonNode);
                room.AddChild(sunNode);
                room.AddChild(moonNode);
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;

                var sunSprite = sunVisuals.GetNode<Node2D>("Visuals");
                var moonSprite = moonVisuals.GetNode<Node2D>("Visuals");
                long manualMode = ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual");
                sunSprite.Call("set_update_mode", manualMode);
                moonSprite.Call("set_update_mode", manualMode);
                ActionSprites = [sunSprite, moonSprite];

                var sunAnimator = (CreatureAnimator)typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sunNode)!;
                var moonAnimator = (CreatureAnimator)typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(moonNode)!;
                foreach (string trigger in expectedTriggers)
                {
                    Assert(sunAnimator.HasTrigger(trigger), $"ThingsSunTotem animator missing trigger '{trigger}'");
                    Assert(moonAnimator.HasTrigger(trigger), $"ThingsMoonTotem animator missing trigger '{trigger}'");
                }
                GodotObject sunData = sunSprite.Call("get_skeleton").AsGodotObject().Call("get_data").AsGodotObject();
                GodotObject moonData = moonSprite.Call("get_skeleton").AsGodotObject().Call("get_data").AsGodotObject();
                foreach (string clip in expectedClips)
                {
                    Assert(sunData.Call("find_animation", clip).AsGodotObject() != null,
                        $"sun_totem.tscn missing Spine clip '{clip}'");
                    Assert(moonData.Call("find_animation", clip).AsGodotObject() != null,
                        $"moon_totem.tscn missing Spine clip '{clip}'");
                }

                SaveManager.Instance.PrefsSave.FastMode = mode;

                // 2. Encounter spawns in StarryNight; LunarDominion active (+3), SolarDominion dormant (0).
                await sun.BeforeCombatStart();
                await moon.BeforeCombatStart();

                Assert(ThingsTotemSkyState.GetMood(state) == JourneySkyMood.StarryNight,
                    "Combat must initialize in StarryNight");
                var solarDom = sun.Creature.GetPower<ThingsSolarDominionPower>();
                var lunarDom = moon.Creature.GetPower<ThingsLunarDominionPower>();
                Assert(solarDom != null && !solarDom.IsActive && solarDom.DisplayAmount == 0,
                    $"Initial SolarDominion must be dormant (IsActive={solarDom?.IsActive}, Display={solarDom?.DisplayAmount})");
                Assert(lunarDom != null && lunarDom.IsActive && lunarDom.DisplayAmount == 3,
                    $"Initial LunarDominion must be active with +3 (IsActive={lunarDom?.IsActive}, Display={lunarDom?.DisplayAmount})");

                Player p1 = state.Players[0];

                // 3. Turn 1: Sun casts SOLAR_DAWN_MOVE (no direct dmg, sky -> Daylight, +2 Str, 7 Block, pending Ember limit=2);
                //            Moon casts STARLIGHT_WARD_MOVE (7 Block to BOTH totems).
                {
                    await PowerCmd.Apply<ArtifactPower>(Choice, p1.Creature, 2m, p1.Creature, null, silent: true);
                    sunAnimator.SetTrigger("Idle");
                    moonAnimator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    TotemReleases.Clear();
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await (Task)typeof(ThingsSunTotem).GetMethod("SolarDawnMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(sun, [state.PlayerCreatures.ToArray()])!;

                    var sunBlockRel = TotemReleases.First(r => r.actor == "sun" && r.kind == "block");
                    Assert(sunBlockRel.clip == "cast" && Math.Abs(sunBlockRel.time - ThingsSunTotem.CastRelease) < 0.025,
                        $"SolarDawnMove/{mode}: release at {sunBlockRel.clip}@{sunBlockRel.time:F3}; expected cast@{ThingsSunTotem.CastRelease:F3}");
                    AssertClipCompleted(sunSprite, "cast", $"SolarDawnMove/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(state.PlayerCreatures.ElementAt(i).CurrentHp == hpBefore[i],
                            "SolarDawnMove must deal ZERO direct damage");
                    Assert(ThingsTotemSkyState.GetMood(state) == JourneySkyMood.Daylight,
                        "SolarDawnMove must switch sky to Daylight");
                    Assert(solarDom!.IsActive && solarDom.DisplayAmount == 3 && !lunarDom!.IsActive && lunarDom.DisplayAmount == 0,
                        "Daylight must activate SolarDominion (+3) and deactivate LunarDominion (+0)");
                    Assert(sun.Creature.GetPowerAmount<StrengthPower>() == 2,
                        $"SolarDawnMove must grant +2 Strength, got {sun.Creature.GetPowerAmount<StrengthPower>()}");
                    Assert(sun.Creature.Block == (int)(7 * blockFactor),
                        $"SolarDawnMove/{count}P block mismatch: got {sun.Creature.Block}, expected {(int)(7 * blockFactor)}");
                    foreach (Player p in state.Players)
                    {
                        var ember = p.Creature.GetPower<ThingsArsonistEmberPower>();
                        Assert(ember != null && ember.Pending && !ember.Active && ember.PendingIgniteCardLimit == 2 && ember.DisplayAmount == 3,
                            $"SolarDawnMove/{count}P: player {p.NetId} missing pending ThingsArsonistEmberPower(limit=2, ticks=3)");
                    }
                    Assert(p1.Creature.GetPowerAmount<ArtifactPower>() == 2,
                        "ThingsArsonistEmberPower from SolarDawnMove must bypass and preserve ArtifactPower");
                    await PowerCmd.Remove<ArtifactPower>(p1.Creature);

                    // Moon casts StarlightWardMove -> shields BOTH living enemies!
                    // Note: GainBlock natively waits 0.25s between sequential targets; verify first release is at DefendRelease (0.52s)
                    // and Moon's clip completes cleanly.
                    int sunBlockBeforeWard = sun.Creature.Block;
                    int moonBlockBeforeWard = moon.Creature.Block;
                    TotemReleases.Clear();
                    await (Task)typeof(ThingsMoonTotem).GetMethod("StarlightWardMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(moon, [state.PlayerCreatures.ToArray()])!;

                    var moonWardRel = TotemReleases.First(r => r.actor == "moon" && r.kind == "block");
                    bool validFirst = Math.Abs(moonWardRel.time - ThingsMoonTotem.DefendRelease) < 0.025;
                    bool validSecond = TotemReleases.Count >= 2 &&
                                       moonWardRel.time >= ThingsMoonTotem.DefendRelease - 0.025f &&
                                       moonWardRel.time <= ThingsMoonTotem.DefendRelease + 0.28f;
                    Assert(moonWardRel.clip == "defend" && (validFirst || validSecond),
                        $"StarlightWardMove/{mode}: release at {moonWardRel.clip}@{moonWardRel.time:F3}; expected defend@{ThingsMoonTotem.DefendRelease:F3}");
                    AssertClipCompleted(moonSprite, "defend", $"StarlightWardMove/{mode}");
                    int expectedWard = (int)(7 * blockFactor);
                    Assert(sun.Creature.Block == sunBlockBeforeWard + expectedWard &&
                           moon.Creature.Block == moonBlockBeforeWard + expectedWard,
                        $"StarlightWardMove/{count}P must shield BOTH totems by {expectedWard} (sun={sun.Creature.Block - sunBlockBeforeWard}, moon={moon.Creature.Block - moonBlockBeforeWard})");
                    results.Add(new { count, mode = mode.ToString(), move = "Turn1_SolarDawn_StarlightWard", sunRelease = sunBlockRel.time, moonRelease = moonWardRel.time });
                }

                // 4. Player Turn 2: Burning EXACTLY 2 random cards in 5-card Hand + Cross-Turn Discard-Cycle Persistence (NO forced Retain)!
                {
                    await ClearPlayerHandForTotemTest(p1);
                    CardModel[] hand5 =
                    [
                        state.CreateCard<StrikeIronclad>(p1),
                        state.CreateCard<DefendIronclad>(p1),
                        state.CreateCard<DefendIronclad>(p1),
                        state.CreateCard<Inflame>(p1),
                        state.CreateCard<DefendIronclad>(p1),
                    ];
                    foreach (CardModel c in hand5)
                        await CardPileCmd.Add(c, PileType.Hand, skipVisuals: true);

                    await Hook.AfterPlayerTurnStart(state, Choice, p1);
                    var ember = p1.Creature.GetPower<ThingsArsonistEmberPower>();
                    Assert(ember != null && !ember.Pending && ember.Active && ember.TicksRemaining == 3,
                        "Ember must activate on Turn 2 with 3 ticks");
                    CardModel[] burningCards = hand5.Where(c => c.Affliction is ThingsAflame).ToArray();
                    CardModel[] cleanCards = hand5.Where(c => c.Affliction == null).ToArray();
                    Assert(burningCards.Length == 2 && cleanCards.Length == 3,
                        $"SolarDawn must ignite EXACTLY 2 of 5 cards, got {burningCards.Length}");
                    foreach (CardModel bc in burningCards)
                        Assert(bc.Affliction is ThingsAflame { Amount: 3 },
                            $"Freshly ignited card must start with Amount=3, got {bc.Affliction?.Amount}");

                    // Play 1 clean card -> ticks 3 -> 2; both burning cards remain in Hand & aflame(2).
                    CardModel cleanPlay1 = cleanCards.First(c => c is DefendIronclad);
                    await CardCmd.AutoPlay(Choice, cleanPlay1, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    Assert(ember!.TicksRemaining == 2 && ember.DisplayAmount == 2,
                        $"Expected ticks 3 -> 2 after 1 play, got {ember.TicksRemaining}");
                    foreach (CardModel bc in burningCards)
                        Assert(bc.Affliction is ThingsAflame { Amount: 2 },
                            $"Burning card must decrement 3 -> 2, got {bc.Affliction?.Amount}");

                    // End turn flush -> BeforeFlush must NOT grant Retain to Aflame cards; they flush to Discard with Amount=2 intact!
                    await Hook.BeforeFlush(state, p1);
                    foreach (CardModel bc in burningCards)
                        Assert(!bc.ShouldRetainThisTurn, "BeforeFlush must NOT mark Aflame card ShouldRetainThisTurn == true");
                    foreach (CardModel cc in p1.PlayerCombatState!.Hand.Cards.Where(c => c.Affliction == null))
                        Assert(!cc.ShouldRetainThisTurn, "BeforeFlush must NOT retain non-Aflame cards");

                    foreach (CardModel toFlush in p1.PlayerCombatState.Hand.Cards.Where(c => !c.ShouldRetainThisTurn).ToArray())
                        await CardPileCmd.Add(toFlush, PileType.Discard, skipVisuals: true);
                    p1.PlayerCombatState.EndOfTurnCleanup();

                    foreach (CardModel bc in burningCards)
                        Assert(bc.Pile?.Type == PileType.Discard && bc.Affliction is ThingsAflame { Amount: 2 },
                            $"Aflame card must flush to Discard with Amount=2 intact (Pile={bc.Pile?.Type}, Amount={bc.Affliction?.Amount})");
                    Assert(p1.Creature.HasPower<ThingsArsonistEmberPower>() && ember.Active && !ember.Pending && ember.TicksRemaining == 2,
                        "Ember countdown must stay alive across turn flush while Aflame cards wait in Discard at Amount == 2");

                    // Play 1 clean card while burning cards wait in Discard -> MUST NOT decrement their Amount!
                    CardModel discardWaitPlay = state.CreateCard<DefendIronclad>(p1);
                    await CardPileCmd.Add(discardWaitPlay, PileType.Hand, skipVisuals: true);
                    await CardCmd.AutoPlay(Choice, discardWaitPlay, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    foreach (CardModel bc in burningCards)
                        Assert(bc.Pile?.Type == PileType.Discard && bc.Affliction is ThingsAflame { Amount: 2 },
                            $"Card play while Aflame card is in Discard must NOT decrement Amount (Pile={bc.Pile?.Type}, Amount={bc.Affliction?.Amount})");
                    Assert(p1.Creature.HasPower<ThingsArsonistEmberPower>() && ember.TicksRemaining == 2,
                        "Ember power must remain alive with TicksRemaining=2 while cards wait in Discard");

                    // Queue second wave while Wave 1 cards still burn -> MUST NOT reset old cards' Amount!
                    ember.QueueIgnition(2);
                    Assert(ember.Pending && ember.Active && ember.TicksRemaining == 2,
                        "QueueIgnition must keep existing Wave 1 active without resetting TicksRemaining");
                    foreach (CardModel bc in burningCards)
                        Assert(bc.Affliction is ThingsAflame { Amount: 2 },
                            $"QueueIgnition must NOT reset Wave 1 card Amount (got {bc.Affliction?.Amount})");

                    // Move burning cards back to Hand + 1 fresh Wave 2 card, trigger turn start -> Wave 1 stays at 2, Wave 2 starts at 3!
                    foreach (CardModel bc in burningCards)
                        await CardPileCmd.Add(bc, PileType.Hand, skipVisuals: true);
                    CardModel wave2Card = state.CreateCard<DefendIronclad>(p1);
                    await CardPileCmd.Add(wave2Card, PileType.Hand, skipVisuals: true);
                    await Hook.AfterPlayerTurnStart(state, Choice, p1);
                    foreach (CardModel bc in burningCards)
                        Assert(bc.Affliction is ThingsAflame { Amount: 2 },
                            $"Redrawn Wave 1 Aflame card must keep Amount=2 after Wave 2 ignition, got {bc.Affliction?.Amount}");
                    Assert(wave2Card.Affliction is ThingsAflame { Amount: 3 },
                        $"Wave 2 ignited card must start with Amount=3, got {wave2Card.Affliction?.Amount}");

                    // Play 2 fresh clean cards -> Wave 1 cards decrement 2 -> 1 -> 0 (exhaust!), Wave 2 decrements 3 -> 2 -> 1!
                    CardModel nextPlay1 = state.CreateCard<DefendIronclad>(p1);
                    CardModel nextPlay2 = state.CreateCard<DefendIronclad>(p1);
                    await CardPileCmd.Add(nextPlay1, PileType.Hand, skipVisuals: true);
                    await CardPileCmd.Add(nextPlay2, PileType.Hand, skipVisuals: true);
                    await CardCmd.AutoPlay(Choice, nextPlay1, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    Assert(ember.TicksRemaining == 1 && wave2Card.Affliction is ThingsAflame { Amount: 2 },
                        $"Expected TicksRemaining=1 and wave2 Amount=2 after nextPlay1, got ticks={ember.TicksRemaining}, wave2={wave2Card.Affliction?.Amount}");
                    await CardCmd.AutoPlay(Choice, nextPlay2, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    foreach (CardModel bc in burningCards)
                        Assert(bc.Pile?.Type == PileType.Exhaust && bc.Affliction == null,
                            $"Redrawn Wave 1 Aflame card must exhaust at 0 ticks (Pile={bc.Pile?.Type}, Affliction={bc.Affliction})");
                    Assert(wave2Card.Pile?.Type == PileType.Hand && wave2Card.Affliction is ThingsAflame { Amount: 1 } &&
                           p1.Creature.HasPower<ThingsArsonistEmberPower>(),
                        $"Wave 2 card must survive at Amount=1 with power still active (Pile={wave2Card.Pile?.Type}, Amount={wave2Card.Affliction?.Amount})");

                    // Play Wave 2 card -> extinguishes cleanly and removes power!
                    await CardCmd.AutoPlay(Choice, wave2Card, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    Assert(wave2Card.Affliction == null && wave2Card.Pile?.Type == PileType.Discard,
                        "Playing Wave 2 Aflame card must extinguish it into Discard");
                    Assert(!p1.Creature.HasPower<ThingsArsonistEmberPower>(),
                        "ThingsArsonistEmberPower must be removed once all Aflame cards in cycle are cleared");
                }

                // 5. Turn 2: Sun attacks with SOLAR_FLARE_MOVE -> exact 25 base + 3 SolarDominion + 2 Strength = 30 dmg!
                {
                    foreach (var pc in state.PlayerCreatures)
                        pc.LoseBlockInternal(pc.Block);
                    sunAnimator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    TotemHits.Clear(); TotemHitTimes.Clear(); TotemHitClips.Clear(); TotemAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await (Task)typeof(ThingsSunTotem).GetMethod("SolarFlareMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(sun, [state.PlayerCreatures.ToArray()])!;

                    Assert(TotemAttackCommands == 1, $"SolarFlareMove/{mode}: expected 1 attack command");
                    Assert(TotemHitTimes.Count == 1 && TotemHitClips[0] == "attack" && Math.Abs(TotemHitTimes[0] - ThingsSunTotem.AttackContact) < 0.025,
                        $"SolarFlareMove/{mode}: hit at {TotemHitClips.FirstOrDefault()}@{TotemHitTimes.FirstOrDefault():F3}; expected attack@{ThingsSunTotem.AttackContact:F3}");
                    AssertClipCompleted(sunSprite, "attack", $"SolarFlareMove/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                    {
                        int dealt = hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp;
                        Assert(dealt == 30,
                            $"SolarFlareMove/{count}P: expected 25+3(SolarDominion)+2(Strength)=30 dmg, got {dealt}");
                    }
                    results.Add(new { count, mode = mode.ToString(), move = "SolarFlareMove", hits = TotemHits.ToArray() });
                }

                // 6. Turn 3: Moon casts LUNAR_NIGHTFALL_MOVE (no direct dmg, sky -> StarryNight, +2 Str, 7 Block, pending FrostBind);
                //            also verify Sun EmberRecedeMove & Moon LunarGatherMove defend timing.
                {
                    await PowerCmd.Apply<ArtifactPower>(Choice, p1.Creature, 2m, p1.Creature, null, silent: true);
                    moon.Creature.LoseBlockInternal(moon.Creature.Block);
                    moonAnimator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    TotemReleases.Clear();
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await (Task)typeof(ThingsMoonTotem).GetMethod("LunarNightfallMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(moon, [state.PlayerCreatures.ToArray()])!;

                    var moonCastRel = TotemReleases.First(r => r.actor == "moon" && r.kind == "block");
                    Assert(moonCastRel.clip == "cast" && Math.Abs(moonCastRel.time - ThingsMoonTotem.CastRelease) < 0.025,
                        $"LunarNightfallMove/{mode}: release at {moonCastRel.clip}@{moonCastRel.time:F3}; expected cast@{ThingsMoonTotem.CastRelease:F3}");
                    AssertClipCompleted(moonSprite, "cast", $"LunarNightfallMove/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(state.PlayerCreatures.ElementAt(i).CurrentHp == hpBefore[i],
                            "LunarNightfallMove must deal ZERO direct damage");
                    Assert(ThingsTotemSkyState.GetMood(state) == JourneySkyMood.StarryNight,
                        "LunarNightfallMove must switch sky back to StarryNight");
                    Assert(lunarDom!.IsActive && lunarDom.DisplayAmount == 3 && !solarDom!.IsActive && solarDom.DisplayAmount == 0,
                        "StarryNight must activate LunarDominion (+3) and deactivate SolarDominion (+0)");
                    Assert(moon.Creature.GetPowerAmount<StrengthPower>() == 2,
                        $"LunarNightfallMove must grant +2 Strength, got {moon.Creature.GetPowerAmount<StrengthPower>()}");
                    Assert(moon.Creature.Block == (int)(7 * blockFactor),
                        $"LunarNightfallMove/{count}P block mismatch: got {moon.Creature.Block}, expected {(int)(7 * blockFactor)}");
                    foreach (Player p in state.Players)
                    {
                        var fb = p.Creature.GetPower<ThingsFrostBindPower>();
                        Assert(fb != null && fb.Pending && !fb.Active && fb.PendingFreezeCardLimit == 2 && fb.PendingThawPlays == 2 && fb.DisplayAmount == 2,
                            $"LunarNightfallMove/{count}P: player {p.NetId} missing pending ThingsFrostBindPower(limit=2, thaw=2)");
                    }
                    Assert(p1.Creature.GetPowerAmount<ArtifactPower>() == 2,
                        "ThingsFrostBindPower must bypass and preserve ArtifactPower");
                    await PowerCmd.Remove<ArtifactPower>(p1.Creature);

                    // Defend clip check for EmberRecedeMove & SolarChargeMove & LunarGatherMove
                    int sunBlkBefore = sun.Creature.Block;
                    await (Task)typeof(ThingsSunTotem).GetMethod("EmberRecedeMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(sun, [state.PlayerCreatures.ToArray()])!;
                    Assert(sun.Creature.Block == sunBlkBefore + (int)(7 * blockFactor), "EmberRecedeMove block mismatch");
                    AssertClipCompleted(sunSprite, "defend", $"EmberRecedeMove/{mode}");

                    int sunBlkBeforeCharge = sun.Creature.Block;
                    await (Task)typeof(ThingsSunTotem).GetMethod("SolarChargeMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(sun, [state.PlayerCreatures.ToArray()])!;
                    Assert(sun.Creature.Block == sunBlkBeforeCharge + (int)(6 * blockFactor), "SolarChargeMove block mismatch");
                    AssertClipCompleted(sunSprite, "defend", $"SolarChargeMove/{mode}");

                    int moonBlkBeforeGather = moon.Creature.Block;
                    await (Task)typeof(ThingsMoonTotem).GetMethod("LunarGatherMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(moon, [state.PlayerCreatures.ToArray()])!;
                    Assert(moon.Creature.Block == moonBlkBeforeGather + (int)(7 * blockFactor), "LunarGatherMove block mismatch");
                    AssertClipCompleted(moonSprite, "defend", $"LunarGatherMove/{mode}");
                }

                // 7. Player Turn 4: Frozen EXACTLY 2 random cards + Unplayable + Thaw 2 -> 1 -> 0 + Cross-Turn Retain!
                {
                    await ClearPlayerHandForTotemTest(p1);
                    CardModel[] hand5 = Enumerable.Range(0, 5)
                        .Select(_ => (CardModel)state.CreateCard<DefendIronclad>(p1))
                        .ToArray();
                    foreach (CardModel c in hand5)
                        await CardPileCmd.Add(c, PileType.Hand, skipVisuals: true);

                    await Hook.AfterPlayerTurnStart(state, Choice, p1);
                    var frostBind = p1.Creature.GetPower<ThingsFrostBindPower>();
                    Assert(frostBind != null && !frostBind.Pending && frostBind.Active && frostBind.DisplayAmount == 2,
                        $"FrostBind must activate on Turn 4 with DisplayAmount=2 (Pending={frostBind?.Pending}, Active={frostBind?.Active}, Display={frostBind?.DisplayAmount})");

                    CardModel[] frozenCards = hand5.Where(c => c.Affliction is ThingsFrozen).ToArray();
                    CardModel[] freeCards = hand5.Where(c => c.Affliction == null).ToArray();
                    Assert(frozenCards.Length == 2 && freeCards.Length == 3,
                        $"LunarNightfall must freeze EXACTLY 2 of 5 cards, got {frozenCards.Length}");
                    foreach (CardModel fc in frozenCards)
                    {
                        Assert(fc.Affliction is ThingsFrozen { Amount: 2 }, $"Frozen card must start with Amount=2, got {fc.Affliction?.Amount}");
                        Assert(!frostBind!.ShouldPlay(fc, AutoPlayType.None), "FrostBind.ShouldPlay must block frozen card");
                        Assert(!Hook.ShouldPlay(state, fc, out _, AutoPlayType.None), "Hook.ShouldPlay must block frozen card");
                    }
                    foreach (CardModel uc in freeCards)
                    {
                        Assert(Hook.ShouldPlay(state, uc, out _, AutoPlayType.None), "Non-frozen card must remain playable");
                    }

                    // Play 1 non-frozen card -> BOTH frozen cards decrement 2 -> 1 (still unplayable!).
                    await CardCmd.AutoPlay(Choice, freeCards[0], null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    Assert(frostBind!.DisplayAmount == 1 && p1.Creature.HasPower<ThingsFrostBindPower>(),
                        $"After 1 play, FrostBind.DisplayAmount must be 1, got {frostBind.DisplayAmount}");
                    foreach (CardModel fc in frozenCards)
                    {
                        Assert(fc.Affliction is ThingsFrozen { Amount: 1 }, $"Frozen card must decrement 2 -> 1, got {fc.Affliction?.Amount}");
                        Assert(!Hook.ShouldPlay(state, fc, out _, AutoPlayType.None), "Frozen card at Amount=1 must still be unplayable");
                    }

                    // End turn flush -> BeforeFlush must NOT grant Retain to frozen cards; they flush to Discard with Amount=1 intact!
                    await Hook.BeforeFlush(state, p1);
                    foreach (CardModel fc in frozenCards)
                        Assert(!fc.ShouldRetainThisTurn, "BeforeFlush must NOT mark Frozen card ShouldRetainThisTurn == true");
                    foreach (CardModel uc in p1.PlayerCombatState!.Hand.Cards.Where(c => c.Affliction == null))
                        Assert(!uc.ShouldRetainThisTurn, "BeforeFlush must NOT retain non-Frozen cards");

                    foreach (CardModel toFlush in p1.PlayerCombatState.Hand.Cards.Where(c => !c.ShouldRetainThisTurn).ToArray())
                        await CardPileCmd.Add(toFlush, PileType.Discard, skipVisuals: true);
                    p1.PlayerCombatState.EndOfTurnCleanup();

                    foreach (CardModel fc in frozenCards)
                        Assert(fc.Pile?.Type == PileType.Discard && fc.Affliction is ThingsFrozen { Amount: 1 },
                            $"Frozen card must flush to Discard with Amount=1 intact (Pile={fc.Pile?.Type}, Amount={fc.Affliction?.Amount})");
                    Assert(p1.Creature.HasPower<ThingsFrostBindPower>() && frostBind.Active && frostBind.DisplayAmount == 1 &&
                           frostBind.MaxFrozenRemainingInHand == 0 && frostBind.AmountLabelColor != StsColors.blue,
                        $"ThingsFrostBindPower must stay alive while Frozen cards wait in Discard with non-blue label (Display={frostBind.DisplayAmount}, InHand={frostBind.MaxFrozenRemainingInHand})");

                    // Play 1 non-frozen card while frozen cards sit in Discard -> MUST NOT decrement their Amount!
                    CardModel whileFrozenInDiscardPlay = state.CreateCard<DefendIronclad>(p1);
                    await CardPileCmd.Add(whileFrozenInDiscardPlay, PileType.Hand, skipVisuals: true);
                    await CardCmd.AutoPlay(Choice, whileFrozenInDiscardPlay, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    foreach (CardModel fc in frozenCards)
                        Assert(fc.Pile?.Type == PileType.Discard && fc.Affliction is ThingsFrozen { Amount: 1 },
                            $"Card play while Frozen card is in Discard must NOT decrement Amount (Pile={fc.Pile?.Type}, Amount={fc.Affliction?.Amount})");
                    Assert(p1.Creature.HasPower<ThingsFrostBindPower>() && frostBind.DisplayAmount == 1,
                        "ThingsFrostBindPower must remain alive while Frozen cards wait in Discard");

                    // Move frozen cards back to Hand -> label turns blue & playing 1 more non-frozen card shatters them (1 -> 0 -> playable)!
                    foreach (CardModel fc in frozenCards)
                        await CardPileCmd.Add(fc, PileType.Hand, skipVisuals: true);
                    Assert(frostBind.MaxFrozenRemainingInHand == 1 && frostBind.AmountLabelColor == StsColors.blue,
                        "Redrawing Frozen cards into Hand must restore MaxFrozenRemainingInHand=1 and blue label color");
                    CardModel thawTriggerCard = state.CreateCard<DefendIronclad>(p1);
                    await CardPileCmd.Add(thawTriggerCard, PileType.Hand, skipVisuals: true);
                    await CardCmd.AutoPlay(Choice, thawTriggerCard, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);

                    foreach (CardModel fc in frozenCards)
                    {
                        Assert(fc.Pile?.Type == PileType.Hand && fc.Affliction == null,
                            $"Frozen card must thaw cleanly in Hand (Pile={fc.Pile?.Type}, Affliction={fc.Affliction})");
                        Assert(Hook.ShouldPlay(state, fc, out _, AutoPlayType.None),
                            "Thawed card must immediately become playable (Hook.ShouldPlay == true)");
                    }
                    Assert(!p1.Creature.HasPower<ThingsFrostBindPower>(),
                        "ThingsFrostBindPower must be removed after all frozen cards thaw");
                }

                // 8. Turn 4: Moon attacks with LUNAR_CLEAVE_MOVE -> exact 25 base + 3 LunarDominion + 2 Strength = 30 dmg + 1 Weak!
                {
                    foreach (var pc in state.PlayerCreatures)
                        pc.LoseBlockInternal(pc.Block);
                    moonAnimator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    TotemHits.Clear(); TotemHitTimes.Clear(); TotemHitClips.Clear(); TotemAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();
                    var weakBefore = state.PlayerCreatures.Select(c => c.GetPowerAmount<WeakPower>()).ToArray();

                    await (Task)typeof(ThingsMoonTotem).GetMethod("LunarCleaveMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(moon, [state.PlayerCreatures.ToArray()])!;

                    Assert(TotemAttackCommands == 1, $"LunarCleaveMove/{mode}: expected 1 attack command");
                    Assert(TotemHitTimes.Count == 1 && TotemHitClips[0] == "attack" && Math.Abs(TotemHitTimes[0] - ThingsMoonTotem.AttackContact) < 0.025,
                        $"LunarCleaveMove/{mode}: hit at {TotemHitClips.FirstOrDefault()}@{TotemHitTimes.FirstOrDefault():F3}; expected attack@{ThingsMoonTotem.AttackContact:F3}");
                    AssertClipCompleted(moonSprite, "attack", $"LunarCleaveMove/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                    {
                        int dealt = hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp;
                        Assert(dealt == 30,
                            $"LunarCleaveMove/{count}P: expected 25+3(LunarDominion)+2(Strength)=30 dmg, got {dealt}");
                        int weakGained = state.PlayerCreatures.ElementAt(i).GetPowerAmount<WeakPower>() - weakBefore[i];
                        Assert(weakGained == 1,
                            $"LunarCleaveMove/{count}P: expected +1 WeakPower, got +{weakGained}");
                    }
                    results.Add(new { count, mode = mode.ToString(), move = "LunarCleaveMove", hits = TotemHits.ToArray() });
                }

                // 9. Deterministic 5-step state-machine cycles for BOTH totems + death clip trigger verification.
                {
                    var cycleSun = (ThingsSunTotem)ModelDb.Monster<ThingsSunTotem>().ToMutable();
                    state.CreateCreature(cycleSun, CombatSide.Enemy, "sun-cycle");
                    cycleSun.SetUpForCombat();
                    string[] expectedSunCycle =
                    [
                        ThingsSunTotem.SolarDawnMoveId,
                        ThingsSunTotem.SolarFlareMoveId,
                        ThingsSunTotem.EmberRecedeMoveId,
                        ThingsSunTotem.SolarChargeMoveId,
                        ThingsSunTotem.SolarDawnMoveId,
                    ];
                    for (int step = 0; step < expectedSunCycle.Length; step++)
                    {
                        cycleSun.RollMove(state.PlayerCreatures);
                        Assert(cycleSun.NextMove.Id == expectedSunCycle[step],
                            $"Sun cycle step {step}: expected {expectedSunCycle[step]}, got {cycleSun.NextMove.Id}");
                        cycleSun.MoveStateMachine!.OnMovePerformed(cycleSun.NextMove);
                    }

                    var cycleMoon = (ThingsMoonTotem)ModelDb.Monster<ThingsMoonTotem>().ToMutable();
                    state.CreateCreature(cycleMoon, CombatSide.Enemy, "moon-cycle");
                    cycleMoon.SetUpForCombat();
                    string[] expectedMoonCycle =
                    [
                        ThingsMoonTotem.StarlightWardMoveId,
                        ThingsMoonTotem.LunarGatherMoveId,
                        ThingsMoonTotem.LunarNightfallMoveId,
                        ThingsMoonTotem.LunarCleaveMoveId,
                        ThingsMoonTotem.StarlightWardMoveId,
                    ];
                    for (int step = 0; step < expectedMoonCycle.Length; step++)
                    {
                        cycleMoon.RollMove(state.PlayerCreatures);
                        Assert(cycleMoon.NextMove.Id == expectedMoonCycle[step],
                            $"Moon cycle step {step}: expected {expectedMoonCycle[step]}, got {cycleMoon.NextMove.Id}");
                        cycleMoon.MoveStateMachine!.OnMovePerformed(cycleMoon.NextMove);
                    }

                    sunAnimator.SetTrigger("Dead");
                    moonAnimator.SetTrigger("Dead");
                    AdvanceAction(.4);
                    using (var sunDead = new MegaSprite(sunSprite).GetAnimationState().GetCurrent(0))
                        Assert(sunDead != null && sunDead.GetAnimationName() == "die",
                            $"Sun Totem Dead trigger did not enter die clip ({count}P/{mode})");
                    using (var moonDead = new MegaSprite(moonSprite).GetAnimationState().GetCurrent(0))
                        Assert(moonDead != null && moonDead.GetAnimationName() == "die",
                            $"Moon Totem Dead trigger did not enter die clip ({count}P/{mode})");
                }

                // Detach synthetic NCreature nodes before headless teardown!
                nodes.Clear();
                ActionRoom = null;
                sunNode.QueueFree();
                moonNode.QueueFree();
                ActionSprites = [];
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                DeactivateSyntheticCombat();
            }

            // 10. Partner-Death Immediate Switch & Empower (BOTH DIRECTIONS!) + Clean Death Teardown + A9 scaling check!
            foreach (int count in new[] { 1, 2, 4 })
            foreach (int ascension in new[] { 0, 9 })
            {
                int expectedBaseHp = ascension >= 7 ? 104 : 96;
                int expectedStr = ascension >= 9 ? 3 : 2;
                int expectedBaseBlk = ascension >= 7 ? 12 : 10;

                // Scenario A (During Daylight): Kill Sun Totem -> Moon Totem immediately forces StarryNight + LunarDominion + Str + Block!
                {
                    var (stateA, sunA, moonA) = SunMoonScenario(count, ascension, seed: $"totem-death-a-{count}-{ascension}");
                    Assert(sunA.MinInitialHp == expectedBaseHp && moonA.MinInitialHp == expectedBaseHp,
                        $"Scenario A ({count}P/A{ascension}): expected base HP {expectedBaseHp}, got sun={sunA.MinInitialHp}, moon={moonA.MinInitialHp}");
                    decimal factor = count <= 2 ? count : count * ProbeRuntimeApi.MultiplayerScaling(stateA.Encounter, stateA.RunState.CurrentActIndex);
                    await sunA.BeforeCombatStart();
                    await moonA.BeforeCombatStart();
                    ThingsTotemSkyState.SetMood(stateA, JourneySkyMood.Daylight, instant: true);

                    var solarA = sunA.Creature.GetPower<ThingsSolarDominionPower>()!;
                    var lunarA = moonA.Creature.GetPower<ThingsLunarDominionPower>()!;
                    Assert(solarA.IsActive && !lunarA.IsActive, "Scenario A setup failed to enter Daylight");

                    await ThingsArsonistEmberPower.ApplyOrQueueAsync(Choice, stateA.Players[0].Creature, sunA.Creature, 2);
                    await CreatureCmd.Damage(Choice, sunA.Creature, 100000m,
                        ValueProp.Unpowered | ValueProp.Unblockable, stateA.Players[0].Creature);

                    Assert(sunA.Creature.IsDead, "Scenario A: Sun Totem must be dead");
                    Assert(ThingsTotemSkyState.GetMood(stateA) == JourneySkyMood.StarryNight,
                        $"Scenario A ({count}P/A{ascension}): killing Sun Totem must immediately switch sky to StarryNight");
                    Assert(lunarA.IsActive && lunarA.DisplayAmount == 3,
                        $"Scenario A ({count}P/A{ascension}): Moon Totem LunarDominion must activate immediately");
                    Assert(moonA.Creature.GetPowerAmount<StrengthPower>() == expectedStr,
                        $"Scenario A ({count}P/A{ascension}): expected +{expectedStr} Strength on Moon Totem, got {moonA.Creature.GetPowerAmount<StrengthPower>()}");
                    Assert(moonA.Creature.Block == (int)(expectedBaseBlk * factor),
                        $"Scenario A ({count}P/A{ascension}): expected {(int)(expectedBaseBlk * factor)} Block on Moon Totem, got {moonA.Creature.Block}");
                    Assert(!stateA.Players[0].Creature.HasPower<ThingsArsonistEmberPower>(),
                        "Scenario A: killing sole Sun Totem must cancel & remove pending-only ThingsArsonistEmberPower");

                    // Kill remaining Moon Totem -> clean combat-end teardown with zero leaked powers/afflictions.
                    await ThingsFrostBindPower.ApplyOrQueueAsync(Choice, stateA.Players[0].Creature, moonA.Creature, 2, 2);
                    await CreatureCmd.Damage(Choice, moonA.Creature, 100000m,
                        ValueProp.Unpowered | ValueProp.Unblockable, stateA.Players[0].Creature);
                    Assert(moonA.Creature.IsDead, "Scenario A: Moon Totem must be dead");
                    foreach (Player p in stateA.Players)
                    {
                        Assert(!p.Creature.HasPower<ThingsFrostBindPower>() && !p.Creature.HasPower<ThingsArsonistEmberPower>(),
                            "Scenario A teardown leaked FrostBind/Ember power");
                        Assert(!p.PlayerCombatState!.AllCards.Any(c => c.Affliction is ThingsFrozen or ThingsAflame),
                            "Scenario A teardown leaked Frozen/Aflame affliction");
                    }
                    DeactivateSyntheticCombat();
                }

                // Scenario B (During StarryNight): Kill Moon Totem -> Sun Totem immediately forces Daylight + SolarDominion + Str + Block!
                {
                    var (stateB, sunB, moonB) = SunMoonScenario(count, ascension, seed: $"totem-death-b-{count}-{ascension}");
                    decimal factor = count <= 2 ? count : count * ProbeRuntimeApi.MultiplayerScaling(stateB.Encounter, stateB.RunState.CurrentActIndex);
                    await sunB.BeforeCombatStart();
                    await moonB.BeforeCombatStart();

                    var solarB = sunB.Creature.GetPower<ThingsSolarDominionPower>()!;
                    var lunarB = moonB.Creature.GetPower<ThingsLunarDominionPower>()!;
                    Assert(ThingsTotemSkyState.GetMood(stateB) == JourneySkyMood.StarryNight && !solarB.IsActive && lunarB.IsActive,
                        "Scenario B setup failed to start in StarryNight");

                    await ThingsFrostBindPower.ApplyOrQueueAsync(Choice, stateB.Players[0].Creature, moonB.Creature, 2, 2);
                    await CreatureCmd.Damage(Choice, moonB.Creature, 100000m,
                        ValueProp.Unpowered | ValueProp.Unblockable, stateB.Players[0].Creature);

                    Assert(moonB.Creature.IsDead, "Scenario B: Moon Totem must be dead");
                    Assert(ThingsTotemSkyState.GetMood(stateB) == JourneySkyMood.Daylight,
                        $"Scenario B ({count}P/A{ascension}): killing Moon Totem must immediately switch sky to Daylight");
                    Assert(solarB.IsActive && solarB.DisplayAmount == 3,
                        $"Scenario B ({count}P/A{ascension}): Sun Totem SolarDominion must activate immediately");
                    Assert(sunB.Creature.GetPowerAmount<StrengthPower>() == expectedStr,
                        $"Scenario B ({count}P/A{ascension}): expected +{expectedStr} Strength on Sun Totem, got {sunB.Creature.GetPowerAmount<StrengthPower>()}");
                    Assert(sunB.Creature.Block == (int)(expectedBaseBlk * factor),
                        $"Scenario B ({count}P/A{ascension}): expected {(int)(expectedBaseBlk * factor)} Block on Sun Totem, got {sunB.Creature.Block}");
                    Assert(!stateB.Players[0].Creature.HasPower<ThingsFrostBindPower>(),
                        "Scenario B: killing sole Moon Totem must cancel & remove pending-only ThingsFrostBindPower");

                    // Kill remaining Sun Totem -> clean combat-end teardown with zero leaked powers/afflictions.
                    await ThingsArsonistEmberPower.ApplyOrQueueAsync(Choice, stateB.Players[0].Creature, sunB.Creature, 2);
                    await CreatureCmd.Damage(Choice, sunB.Creature, 100000m,
                        ValueProp.Unpowered | ValueProp.Unblockable, stateB.Players[0].Creature);
                    Assert(sunB.Creature.IsDead, "Scenario B: Sun Totem must be dead");
                    foreach (Player p in stateB.Players)
                    {
                        Assert(!p.Creature.HasPower<ThingsFrostBindPower>() && !p.Creature.HasPower<ThingsArsonistEmberPower>(),
                            "Scenario B teardown leaked FrostBind/Ember power");
                        Assert(!p.PlayerCombatState!.AllCards.Any(c => c.Affliction is ThingsFrozen or ThingsAflame),
                            "Scenario B teardown leaked Frozen/Aflame affliction");
                    }
                    DeactivateSyntheticCombat();
                }
            }
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
        }

        File.WriteAllText(Path.Combine(output, "measurements.json"),
            JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print("ThingsSunMoonTotems action regression: PASS");
    }
}
