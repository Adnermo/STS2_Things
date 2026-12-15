// Native headless gameplay regression, Spine timing parity & live Parallel-Forest Train 1080p preview /
// 20 FPS dual GIF renderer for 燃煤胃炉 (Coalbelly Furnace):
// ThingsCoalbellyFurnaceEncounter + ThingsCoalbellyFurnace + ThingsBoilerPressurePower + ThingsSlagCoal.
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
using MegaCrit.Sts2.Core.Models.CardPools;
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
using STS2_Things.Acts;
using STS2_Things.Cards;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Hooks;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private const string CoalbellyVisualsScenePath = "res://scenes/creature_visuals/coalbelly_furnace.tscn";
    private const string CoalbellyEncounterScenePath = "res://scenes/encounters/things_coalbelly_furnace_encounter.tscn";
    private const string CoalbellyBackgroundScenePath = "res://scenes/backgrounds/things_coalbelly_furnace_encounter/things_coalbelly_furnace_encounter_background.tscn";
    private const string CoalbellyBgLayerAPath = "res://scenes/backgrounds/things_coalbelly_furnace_encounter/layers/things_coalbelly_furnace_encounter_bg_00_a.tscn";
    private const string CoalbellyFgLayerPath = "res://scenes/backgrounds/things_coalbelly_furnace_encounter/layers/things_coalbelly_furnace_encounter_fg_a.tscn";
    private const string BoilerPressureAtlasSpritePath = "res://images/atlases/power_atlas.sprites/things_boiler_pressure_power.tres";
    private const string SlagCoalExpectedPortraitPath = "res://images/packed/card_portraits/token/things_slag_coal.png";

    private static readonly string[] CoalbellyRequiredTrack0Clips =
    [
        "idle_loop",
        "idle_open",
        "attack",
        "rake_double",
        "rake_triple",
        "whistle_cannon",
        "blowout",
        "reclose",
        "hurt",
        "hurt_open",
        "die",
        "cast",
        "power_up",
        "summon",
        "revive",
    ];

    private static readonly string[] CoalbellyRequiredGaugeClips =
    [
        "gauge_0",
        "gauge_1",
        "gauge_2",
        "gauge_3",
        "gauge_4",
        "gauge_5",
    ];

    private static readonly FieldInfo CoalbellyDoorOpenField =
        typeof(ThingsCoalbellyFurnace).GetField("_isDoorBlownOpen", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly MethodInfo SlagCoalTurnEndMethod =
        typeof(ThingsSlagCoal).GetMethod("OnTurnEndInHand", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static Creature? CoalbellyTimedAttacker;
    private static Creature? CoalbellyTimedBlockTarget;
    private static Node2D? CoalbellyTimedSprite;
    private static int CoalbellyAttackCommands;
    private static readonly List<(string clip, float time)> CoalbellyHitEvents = [];
    private static readonly List<(string power, string clip, float time)> CoalbellyPowerEvents = [];
    private static readonly List<(decimal amount, string clip, float time)> CoalbellyBlockEvents = [];
    private static readonly List<(string clip, float time)> CoalbellyBlowoutSnapEvents = [];
    private static readonly List<(string clip, float time)> CoalbellyVentResetEvents = [];

    private static string CoalbellyFurnaceOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--coalbelly-furnace-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/coalbelly-furnace-verify", subdir);
    }

    private static void SetCoalbellyDoorOpenFlag(ThingsCoalbellyFurnace furnace, bool isOpen)
        => CoalbellyDoorOpenField.SetValue(furnace, isOpen);

    private static Task InvokeSlagCoalTurnEndAsync(ThingsSlagCoal card, PlayerChoiceContext choiceContext)
        => (Task)SlagCoalTurnEndMethod.Invoke(card, [choiceContext])!;

    private static bool CoalbellyFurnaceCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not ThingsCoalbellyFurnace && !__instance.IsPlayer)
            return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static void RecordCoalbellyAttack(AttackCommand __instance)
    {
        if (__instance.Attacker == null || !ReferenceEquals(__instance.Attacker, CoalbellyTimedAttacker))
            return;

        CoalbellyAttackCommands++;
        __instance.BeforeDamage(() =>
        {
            if (CoalbellyTimedSprite == null || !GodotObject.IsInstanceValid(CoalbellyTimedSprite))
                return Task.CompletedTask;

            var animState = new MegaSprite(CoalbellyTimedSprite).GetAnimationState();
            using var track = animState.GetCurrent(0);
            if (track != null)
            {
                CoalbellyHitEvents.Add((track.GetAnimationName(), track.GetTrackTime()));
            }
            return Task.CompletedTask;
        });
    }

    private static void RecordCoalbellyPower(PowerModel __instance)
    {
        if (__instance is not (VulnerablePower or StrengthPower))
            return;
        if (CoalbellyTimedSprite == null || !GodotObject.IsInstanceValid(CoalbellyTimedSprite))
            return;

        var animState = new MegaSprite(CoalbellyTimedSprite).GetAnimationState();
        using var track = animState.GetCurrent(0);
        if (track != null)
        {
            CoalbellyPowerEvents.Add((__instance.GetType().Name, track.GetAnimationName(), track.GetTrackTime()));
        }
    }

    private static void RecordCoalbellyBlock(Creature creature, decimal amount)
    {
        if (CoalbellyTimedBlockTarget == null || !ReferenceEquals(creature, CoalbellyTimedBlockTarget))
            return;
        if (CoalbellyTimedSprite == null || !GodotObject.IsInstanceValid(CoalbellyTimedSprite))
            return;

        var animState = new MegaSprite(CoalbellyTimedSprite).GetAnimationState();
        using var track = animState.GetCurrent(0);
        if (track != null)
        {
            CoalbellyBlockEvents.Add((amount, track.GetAnimationName(), track.GetTrackTime()));
        }
    }

    private static void RecordCoalbellyBlowoutDisplay(ThingsBoilerPressurePower __instance)
    {
        if (CoalbellyTimedSprite == null || !GodotObject.IsInstanceValid(CoalbellyTimedSprite))
            return;
        if (CoalbellyTimedAttacker != null && !ReferenceEquals(__instance.Owner, CoalbellyTimedAttacker))
            return;

        var animState = new MegaSprite(CoalbellyTimedSprite).GetAnimationState();
        using var track = animState.GetCurrent(0);
        if (track != null)
        {
            CoalbellyBlowoutSnapEvents.Add((track.GetAnimationName(), track.GetTrackTime()));
        }
    }

    private static void RecordCoalbellyVentReset(ThingsBoilerPressurePower __instance)
    {
        if (CoalbellyTimedSprite == null || !GodotObject.IsInstanceValid(CoalbellyTimedSprite))
            return;
        if (CoalbellyTimedAttacker != null && !ReferenceEquals(__instance.Owner, CoalbellyTimedAttacker))
            return;

        var animState = new MegaSprite(CoalbellyTimedSprite).GetAnimationState();
        using var track = animState.GetCurrent(0);
        if (track != null)
        {
            CoalbellyVentResetEvents.Add((track.GetAnimationName(), track.GetTrackTime()));
        }
    }

    private static string? ReadCoalbellyTrackAnimName(Node2D sprite, int trackId)
    {
        using var entry = new MegaSprite(sprite).GetAnimationState().GetCurrent(trackId);
        return entry?.GetAnimationName();
    }

    private static void AssertCoalbellyClipCompleted(Node2D sprite, string clip, string expectedIdle, string label)
    {
        using var finished = new MegaSprite(sprite).GetAnimationState().GetCurrent(0);
        Assert(finished == null ||
               finished.GetAnimationName() == expectedIdle ||
               (finished.GetAnimationName() == clip && finished.GetTrackTime() >= finished.GetAnimationEnd() - 0.002f),
            $"{label}: animation '{finished?.GetAnimationName()}' stopped early at {finished?.GetTrackTime():F3}/{finished?.GetAnimationEnd():F3} (expected '{expectedIdle}' or completed '{clip}')");
    }

    private static (CombatState state, ThingsCoalbellyFurnace furnace) BuildCoalbellyFurnaceScenario(
        int playerCount,
        int ascension = 0,
        string seed = "coalbelly-furnace-probe",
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

        var mutableEnc = (ThingsCoalbellyFurnaceEncounter)ModelDb.Encounter<ThingsCoalbellyFurnaceEncounter>().ToMutable();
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

        ThingsCoalbellyFurnace? furnace = null;
        foreach (var (monster, slot) in mutableEnc.MonstersWithSlots)
        {
            var creature = room.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
            room.CombatState.AddCreature(creature);
            if (slot == ThingsCoalbellyFurnaceEncounter.FurnaceSlot)
                furnace = (ThingsCoalbellyFurnace)monster;
        }

        Assert(furnace != null, "ThingsCoalbellyFurnaceEncounter must spawn slot 'furnace'");
        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, furnace!);
    }

    private static async Task StartCoalbellyCombatAsync(CombatState state, ThingsCoalbellyFurnace furnace)
    {
        await furnace.BeforeCombatStart();
        await furnace.AfterAddedToRoom();
        furnace.SetUpForCombat();
        furnace.Creature.OnSideSwitch();
        furnace.RollMove(state.PlayerCreatures);

        // Detach ActionRoom around player turn-start hooks (e.g. Defect CrackedCore safety).
        NCombatRoom? savedRoom = ActionRoom;
        ActionRoom = null;
        try
        {
            state.CurrentSide = CombatSide.Player;
            await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
            await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        }
        finally
        {
            ActionRoom = savedRoom;
        }
    }

    private static async Task StepCoalbellyEnemyTurnAsync(CombatState state, ThingsCoalbellyFurnace furnace)
    {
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

        if (furnace.Creature.IsAlive)
            await furnace.Creature.TakeTurn();

        Creature[] livingEnd = state.Enemies.Where(e => e.IsAlive).ToArray();
        await Hook.BeforeSideTurnEnd(state, CombatSide.Enemy, livingEnd);
        await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, livingEnd);

        if (furnace.Creature.IsAlive)
        {
            furnace.Creature.OnSideSwitch();
            furnace.RollMove(state.PlayerCreatures);
        }

        state.RoundNumber++;
        state.CurrentSide = CombatSide.Player;
        NCombatRoom? savedRoom = ActionRoom;
        ActionRoom = null;
        try
        {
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
        finally
        {
            ActionRoom = savedRoom;
        }
    }

    private static async Task EnsureCoalbellyDrawAndHandHeadroomAsync(CombatState state, Player player, int minDraw = 2, int maxHand = 7)
    {
        CardPile hand = PileType.Hand.GetPile(player);
        while (hand.Cards.Count > maxHand)
        {
            CardModel? nonCoal = hand.Cards.FirstOrDefault(c => c is not ThingsSlagCoal) ?? hand.Cards[0];
            await CardPileCmd.Add(nonCoal, PileType.Discard, skipVisuals: true);
        }

        CardPile draw = PileType.Draw.GetPile(player);
        while (draw.Cards.Count < minDraw)
        {
            CardModel filler = state.CreateCard<DefendIronclad>(player);
            await CardPileCmd.Add(filler, PileType.Draw, skipVisuals: true);
        }
    }

    private static async Task<ThingsSlagCoal> ObtainSlagCoalInHandAsync(CombatState state, Player player, bool preferExisting = true)
    {
        await EnsureCoalbellyDrawAndHandHeadroomAsync(state, player, minDraw: 3, maxHand: 7);

        ThingsSlagCoal? existing = preferExisting
            ? PileType.Hand.GetPile(player).Cards.OfType<ThingsSlagCoal>().FirstOrDefault()
              ?? PileType.Draw.GetPile(player).Cards.OfType<ThingsSlagCoal>().FirstOrDefault()
              ?? PileType.Discard.GetPile(player).Cards.OfType<ThingsSlagCoal>().FirstOrDefault()
            : null;

        ThingsSlagCoal coal = existing ?? (ThingsSlagCoal)state.CreateCard<ThingsSlagCoal>(player);
        if (coal.Pile?.Type != PileType.Hand)
            await CardPileCmd.Add(coal, PileType.Hand, skipVisuals: true);

        await EnsureCoalbellyDrawAndHandHeadroomAsync(state, player, minDraw: 2, maxHand: 8);
        return coal;
    }

    private static void PatchCoalbellyProbeHarmony(Harmony harmony, bool patchWaits, bool includeTimingHooks)
    {
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(CoalbellyFurnaceCreatureNode)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCreature), nameof(NCreature.RefreshIntents)) is { } refreshIntents)
            harmony.Patch(refreshIntents, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onPowerFlashed)
            harmony.Patch(onPowerFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));

        // Skip CardCmd.PreviewCardPileAdd UI spawning so CaveGodProbeRoom (null Ui) never NREs on Status shuffles.
        foreach (MethodInfo previewMethod in typeof(CardCmd)
                     .GetMethods(BindingFlags.Public | BindingFlags.Static)
                     .Where(m => m.Name == nameof(CardCmd.PreviewCardPileAdd)))
        {
            harmony.Patch(previewMethod, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        }

        if (patchWaits)
        {
            harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.Wait), [typeof(float), typeof(CancellationToken), typeof(bool)]),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionWait)));
            harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.CustomScaledWait)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionScaledWait)));
        }

        if (includeTimingHooks)
        {
            harmony.Patch(AccessTools.Method(typeof(AttackCommand), nameof(AttackCommand.Execute)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordCoalbellyAttack)));
            harmony.Patch(AccessTools.Method(typeof(PowerModel), nameof(PowerModel.ApplyInternal)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordCoalbellyPower)));
            harmony.Patch(AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.GainBlock),
                [typeof(Creature), typeof(decimal), typeof(ValueProp), typeof(CardPlay), typeof(bool)]),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordCoalbellyBlock)));
            harmony.Patch(AccessTools.Method(typeof(ThingsBoilerPressurePower), nameof(ThingsBoilerPressurePower.RefreshDisplay)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordCoalbellyBlowoutDisplay)));
            harmony.Patch(AccessTools.Method(typeof(ThingsBoilerPressurePower), nameof(ThingsBoilerPressurePower.ResetAfterVentAsync)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordCoalbellyVentReset)));
        }
    }

    private async Task VerifyCoalbellyFurnaceActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = CoalbellyFurnaceOutput(root, "actions");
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

        var furnaceEvents = new List<string>();

        // =========================================================================
        // SUITE 0 — Catalog, Pool, Config, Card, Icons, Scenes & Spine Clips
        // =========================================================================
        {
            var encounter = ModelDb.Encounter<ThingsCoalbellyFurnaceEncounter>();
            var brakeFiendEnc = ModelDb.Encounter<ThingsBrakeFiendEncounter>();
            var furnaceModel = ModelDb.Monster<ThingsCoalbellyFurnace>();
            var boilerPower = ModelDb.Power<ThingsBoilerPressurePower>();
            var slagCoal = ModelDb.Card<ThingsSlagCoal>();
            var journeyAct = ModelDb.Act<ThingsJourney>();

            Check(encounter.RoomType == RoomType.Elite && !encounter.IsWeak && encounter.HasScene,
                "Suite 0: ThingsCoalbellyFurnaceEncounter is a non-weak Elite encounter with custom scene");
            Check(encounter.Slots.SequenceEqual([ThingsCoalbellyFurnaceEncounter.FurnaceSlot]),
                $"Suite 0: Slots match ['furnace'] (got [{string.Join(", ", encounter.Slots)}])");

            MonsterModel[] possibleMonsters = encounter.AllPossibleMonsters.ToArray();
            Check(possibleMonsters.Length == 1 && possibleMonsters[0] is ThingsCoalbellyFurnace,
                "Suite 0: AllPossibleMonsters contains solely ThingsCoalbellyFurnace");

            IReadOnlyList<EncounterModel> trainElites = ThingsJourney.AllTrainEliteEncounters;
            var corsairGalleonEnc = ModelDb.Encounter<ThingsCorsairGalleonEncounter>();
            Check(trainElites.Count == 3 &&
                  trainElites.Any(e => e.Id == brakeFiendEnc.Id) &&
                  trainElites.Any(e => e.Id == encounter.Id) &&
                  trainElites.Any(e => e.Id == corsairGalleonEnc.Id),
                $"Suite 0: ThingsJourney.AllTrainEliteEncounters count == 3 containing ThingsBrakeFiendEncounter, ThingsCoalbellyFurnaceEncounter & ThingsCorsairGalleonEncounter (count={trainElites.Count})");
            Check(journeyAct.GenerateAllEncounters().Any(e => e.Id == encounter.Id),
                "Suite 0: Runtime ThingsJourney.GenerateAllEncounters() includes enabled ThingsCoalbellyFurnaceEncounter for Act/ModelDb lookup");
            Check(ThingsJourney.IsTrainExclusiveNonBossEncounter(encounter),
                "Suite 0: ThingsCoalbellyFurnaceEncounter is marked Train-exclusive non-boss (excluded during Corridor GenerateRooms)");
            Check(!ModelDb.Act<Glory>().AllEncounters.Any(e => e.Id == encounter.Id),
                "Suite 0: Vanilla Glory act pool untouched by ThingsCoalbellyFurnaceEncounter");

            Check(EncounterSelectionPolicy.EnabledKey(encounter) == ThingsModConfig.EncounterCoalbellyFurnaceEnabled &&
                  EncounterSelectionPolicy.WeightKey(encounter) == ThingsModConfig.EncounterCoalbellyFurnaceWeightPercent &&
                  EncounterSelectionPolicy.StatKey(encounter) == ThingsModConfig.EncounterCoalbellyFurnaceStatPercent,
                "Suite 0: EncounterSelectionPolicy Enabled/Weight/Stat config keys resolve cleanly");
            bool cfgEnabled = ThingsModConfig.IsEnabled(ThingsModConfig.EncounterCoalbellyFurnaceEnabled);
            int cfgWeight = ThingsModConfig.GetInt(ThingsModConfig.EncounterCoalbellyFurnaceWeightPercent);
            int cfgStat = ThingsModConfig.GetInt(ThingsModConfig.EncounterCoalbellyFurnaceStatPercent);
            Check(cfgEnabled &&
                  cfgWeight == 100 &&
                  cfgStat == 100 &&
                  EncounterSelectionPolicy.IsAvailable(encounter) &&
                  Math.Abs(EncounterSelectionPolicy.GetWeight(encounter) - 1.0) < 0.001 &&
                  EncounterSelectionPolicy.GetStatMultiplier(encounter) == 1m,
                $"Suite 0: Config defaults match Enabled=true, WeightPercent=100, StatPercent=100 (got Enabled={cfgEnabled}, Weight={cfgWeight}, Stat={cfgStat})");

            // ThingsSlagCoal TokenCardPool card contract & portrait
            // (CaveGodProbe bootstraps ModelDb without invoking STS2_ThingsInit.Initialize's ModHelper.AddModelToPool,
            // matching DiningCarWaiter/SunAndMoon/TicketInspector probes; check Pool + ModelDb registration.)
            Check(slagCoal.Pool is TokenCardPool &&
                  ReferenceEquals(ModelDb.Card<ThingsSlagCoal>(), slagCoal),
                "Suite 0: ThingsSlagCoal uses TokenCardPool and resolves via ModelDb.Card<ThingsSlagCoal>()");
            Check(slagCoal.EnergyCost.Canonical == 1 &&
                  slagCoal.Type == CardType.Status &&
                  slagCoal.Rarity == CardRarity.Status &&
                  slagCoal.MaxUpgradeLevel == 0 &&
                  !slagCoal.CanBeGeneratedInCombat &&
                  slagCoal.CanonicalKeywords.Contains(CardKeyword.Exhaust) &&
                  slagCoal.HasTurnEndInHandEffect,
                "Suite 0: ThingsSlagCoal is 1-cost Status, Exhaust, non-upgradeable, HasTurnEndInHandEffect == true");
            Check(slagCoal.PortraitPath == SlagCoalExpectedPortraitPath &&
                  ResourceLoader.Exists(slagCoal.PortraitPath) &&
                  GD.Load<Texture2D>(slagCoal.PortraitPath) != null,
                $"Suite 0: ThingsSlagCoal portrait exists & loads ({slagCoal.PortraitPath})");

            // ThingsBoilerPressurePower icon (256x256 + packed + power_atlas .tres)
            Check(ResourceLoader.Exists(boilerPower.PackedIconPath),
                $"Suite 0: ThingsBoilerPressurePower PackedIconPath exists ({boilerPower.PackedIconPath})");
            Check(ResourceLoader.Exists(boilerPower.ResolvedBigIconPath),
                $"Suite 0: ThingsBoilerPressurePower ResolvedBigIconPath exists ({boilerPower.ResolvedBigIconPath})");
            Texture2D? bigIconTex = GD.Load<Texture2D>(boilerPower.ResolvedBigIconPath);
            Check(bigIconTex != null && bigIconTex.GetWidth() == 256 && bigIconTex.GetHeight() == 256,
                $"Suite 0: ThingsBoilerPressurePower big icon is 256x256 (got {bigIconTex?.GetWidth()}x{bigIconTex?.GetHeight()})");
            Check(boilerPower.Icon != null,
                "Suite 0: ThingsBoilerPressurePower HUD Icon texture loads non-null");
            Check(ResourceLoader.Exists(BoilerPressureAtlasSpritePath) && GD.Load<Texture2D>(BoilerPressureAtlasSpritePath) != null,
                $"Suite 0: ThingsBoilerPressurePower power_atlas sprite .tres loads non-null ({BoilerPressureAtlasSpritePath})");

            string[] furnaceAssets = furnaceModel.AssetPaths.ToArray();
            Check(furnaceAssets.Contains(boilerPower.ResolvedBigIconPath) &&
                  furnaceAssets.Contains(slagCoal.PortraitPath),
                "Suite 0: ThingsCoalbellyFurnace.AssetPaths preloads boiler pressure icon and slag coal portrait");

            // Upgraded balance & multiplayer scaling constant contract
            Check(ThingsCoalbellyFurnace.BaseMinInitialHp == 300 &&
                  ThingsCoalbellyFurnace.BaseMaxInitialHp == 316 &&
                  ThingsCoalbellyFurnace.AscensionMinInitialHp == 324 &&
                  ThingsCoalbellyFurnace.AscensionMaxInitialHp == 340 &&
                  ThingsCoalbellyFurnace.BaseHighPressureAttackBonus == 6 &&
                  ThingsCoalbellyFurnace.AscensionHighPressureAttackBonus == 8 &&
                  ThingsCoalbellyFurnace.BaseStokerShovelDamage == 18 &&
                  ThingsCoalbellyFurnace.AscensionStokerShovelDamage == 21 &&
                  ThingsCoalbellyFurnace.BaseStokerShovelBlock == 18 &&
                  ThingsCoalbellyFurnace.AscensionStokerShovelBlock == 22 &&
                  ThingsCoalbellyFurnace.BaseCinderRakeDamage == 10 &&
                  ThingsCoalbellyFurnace.AscensionCinderRakeDamage == 12 &&
                  ThingsCoalbellyFurnace.BaseWhistleCannonDamage == 28 &&
                  ThingsCoalbellyFurnace.AscensionWhistleCannonDamage == 32 &&
                  ThingsCoalbellyFurnace.BaseWhistleCannonStrengthGain == 3 &&
                  ThingsCoalbellyFurnace.AscensionWhistleCannonStrengthGain == 4 &&
                  ThingsCoalbellyFurnace.BlowoutVulnerableStacks == 1 &&
                  ThingsSlagCoal.BaseSmolderDamage == 5 &&
                  ThingsSlagCoal.AscensionSmolderDamage == 6,
                "Suite 0: Coalbelly Furnace & Slag Coal balance constants match A0/A8/A9 spec");
            Check(ThingsBoilerPressurePower.ComputeMaxPressure(1) == 4 &&
                  ThingsBoilerPressurePower.ComputeMaxPressure(2) == 6 &&
                  ThingsBoilerPressurePower.ComputeMaxPressure(3) == 8 &&
                  ThingsBoilerPressurePower.ComputeMaxPressure(4) == 10 &&
                  ThingsBoilerPressurePower.ComputeMaxPressure(8) == 18 &&
                  boilerPower.DynamicVars.ContainsKey("HighPressureBonus") &&
                  boilerPower.DynamicVars.ContainsKey("RakePressureGain"),
                "Suite 0: BoilerPressure MaxPressure formula (2+2N) & DynamicVars (HighPressureBonus, RakePressureGain) verified");

            // Static gauge bucket mapping sanity check
            Check(ThingsCoalbellyFurnace.ComputeGaugeBucket(0, 4, false) == 0 &&
                  ThingsCoalbellyFurnace.ComputeGaugeBucket(1, 4, false) == 1 &&
                  ThingsCoalbellyFurnace.ComputeGaugeBucket(2, 4, false) == 2 &&
                  ThingsCoalbellyFurnace.ComputeGaugeBucket(3, 4, false) == 4 &&
                  ThingsCoalbellyFurnace.ComputeGaugeBucket(4, 4, false) == 5 &&
                  ThingsCoalbellyFurnace.ComputeGaugeBucket(4, 4, true) == 0,
                "Suite 0: ComputeGaugeBucket maps solo 0..4 and blown-open -> 0 cleanly");

            // Localization audit (zhs + eng): zero missing keys / unresolved placeholders
            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);
                string eTitle = encounter.Title.GetFormattedText();
                string mTitle = furnaceModel.Title.GetFormattedText();
                Check(!string.IsNullOrWhiteSpace(eTitle) && !eTitle.Contains("THINGS_") && !eTitle.Contains('{') && !eTitle.Contains('}'),
                    $"Suite 0: Encounter title localized ({lang}): {eTitle}");
                Check(!string.IsNullOrWhiteSpace(mTitle) && !mTitle.Contains("THINGS_") && !mTitle.Contains('{') && !mTitle.Contains('}'),
                    $"Suite 0: Monster title localized ({lang}): {mTitle}");

                var lossLoc = new LocString("encounters", "THINGS_COALBELLY_FURNACE_ENCOUNTER.loss");
                lossLoc.Add("character", "Ironclad");
                lossLoc.Add("encounter", eTitle);
                string lossText = lossLoc.GetFormattedText();
                Check(!string.IsNullOrWhiteSpace(lossText) && !lossText.Contains("THINGS_") && !lossText.Contains('{') && !lossText.Contains('}'),
                    $"Suite 0: Encounter loss line localized ({lang})");

                foreach (string moveId in new[]
                {
                    ThingsCoalbellyFurnace.StokerShovelMoveId,
                    ThingsCoalbellyFurnace.CinderRakeMoveId,
                    ThingsCoalbellyFurnace.WhistleCannonMoveId,
                    ThingsCoalbellyFurnace.PressureVentMoveId,
                })
                {
                    string moveTitle = new LocString("monsters", $"THINGS_COALBELLY_FURNACE.moves.{moveId}.title").GetFormattedText();
                    Check(!string.IsNullOrWhiteSpace(moveTitle) && !moveTitle.Contains("THINGS_") && !moveTitle.Contains('{') && !moveTitle.Contains('}'),
                        $"Suite 0: Move title '{moveId}' localized ({lang}): {moveTitle}");
                }

                string cardTitle = new LocString("cards", "THINGS_SLAG_COAL.title").GetFormattedText();
                var cardDescLoc = new LocString("cards", "THINGS_SLAG_COAL.description");
                slagCoal.DynamicVars.AddTo(cardDescLoc);
                string cardDesc = cardDescLoc.GetFormattedText();
                Check(!string.IsNullOrWhiteSpace(cardTitle) && !cardTitle.Contains("THINGS_") && !cardTitle.Contains('{') && !cardTitle.Contains('}'),
                    $"Suite 0: ThingsSlagCoal title localized ({lang}): {cardTitle}");
                Check(!string.IsNullOrWhiteSpace(cardDesc) && !cardDesc.Contains("THINGS_") && !cardDesc.Contains('{') && !cardDesc.Contains('}'),
                    $"Suite 0: ThingsSlagCoal description localized ({lang})");

                string powTitle = boilerPower.Title.GetFormattedText();
                string powDesc = new LocString("powers", $"{boilerPower.Id.Entry}.description").GetFormattedText();
                Check(!string.IsNullOrWhiteSpace(powTitle) && !powTitle.Contains("THINGS_") && !powTitle.Contains('{') && !powTitle.Contains('}'),
                    $"Suite 0: ThingsBoilerPressurePower title localized ({lang}): {powTitle}");
                Check(!string.IsNullOrWhiteSpace(powDesc) && !powDesc.Contains("THINGS_") && !powDesc.Contains('{') && !powDesc.Contains('}'),
                    $"Suite 0: ThingsBoilerPressurePower description localized ({lang})");

                foreach (string descSuffix in new[] { "smartDescription", "highDescription", "openDescription" })
                {
                    var pLoc = new LocString("powers", $"{boilerPower.Id.Entry}.{descSuffix}");
                    boilerPower.DynamicVars.AddTo(pLoc);
                    string formatted = pLoc.GetFormattedText();
                    Check(!string.IsNullOrWhiteSpace(formatted) && !formatted.Contains("THINGS_") && !formatted.Contains('{') && !formatted.Contains('}'),
                        $"Suite 0: ThingsBoilerPressurePower.{descSuffix} localized ({lang})");
                }
            }
            LocManager.Instance.SetLanguage("zhs");

            // Background scene (Ruined = 1, ParallelForestTrain = 2) & layers
            Check(ResourceLoader.Exists(CoalbellyBackgroundScenePath),
                $"Suite 0: Background scene exists ({CoalbellyBackgroundScenePath})");
            {
                Node bgInst = GD.Load<PackedScene>(CoalbellyBackgroundScenePath)!.Instantiate();
                try
                {
                    Check(bgInst is NJourneyTrainBackground,
                        $"Suite 0: Background instantiates NJourneyTrainBackground (got {bgInst.GetType().Name})");
                    var trainBg = (NJourneyTrainBackground)bgInst;
                    Check((int)trainBg.InitialPreset == 1 &&
                          trainBg.InitialPreset == NJourneyTrainBackground.TrainDamagePreset.Ruined,
                        $"Suite 0: Background InitialPreset == 1 / Ruined (got {(int)trainBg.InitialPreset} / {trainBg.InitialPreset})");
                    Check((int)trainBg.InitialTheme == 2 &&
                          trainBg.InitialTheme == NJourneyTrainBackground.TrainBackdropTheme.ParallelForestTrain,
                        $"Suite 0: Background InitialTheme == 2 / ParallelForestTrain (got {(int)trainBg.InitialTheme} / {trainBg.InitialTheme})");
                }
                finally
                {
                    bgInst.Free();
                }
            }

            foreach (string layerPath in new[] { CoalbellyBgLayerAPath, CoalbellyFgLayerPath })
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
                var bgAssets = new BackgroundAssets("things_coalbelly_furnace_encounter", new Rng(1u));
                Check(bgAssets.BackgroundScenePath == CoalbellyBackgroundScenePath &&
                      bgAssets.BgLayers.Count > 0 &&
                      !string.IsNullOrWhiteSpace(bgAssets.FgLayer),
                    $"Suite 0: BackgroundAssets resolves background + {bgAssets.BgLayers.Count} bg layer(s) + fg layer");
            }

            // Encounter layout scene
            Check(ResourceLoader.Exists(CoalbellyEncounterScenePath),
                $"Suite 0: Encounter scene exists ({CoalbellyEncounterScenePath})");
            {
                Node encInst = GD.Load<PackedScene>(CoalbellyEncounterScenePath)!.Instantiate();
                try
                {
                    Marker2D? marker = encInst.GetNodeOrNull<Marker2D>(ThingsCoalbellyFurnaceEncounter.FurnaceSlot);
                    Check(marker != null, "Suite 0: Encounter scene exposes Marker2D 'furnace'");
                }
                finally
                {
                    encInst.Free();
                }
            }

            // Creature visuals & Spine 4.2 clip contracts: ALL 15 Track-0 clips + ALL 6 Track-1 gauge clips
            Check(ResourceLoader.Exists(CoalbellyVisualsScenePath),
                $"Suite 0: Creature visuals scene exists ({CoalbellyVisualsScenePath})");
            (string clip, float minDuration)[] minDurations =
            [
                ("attack", ThingsCoalbellyFurnace.AttackContact),
                ("rake_double", ThingsCoalbellyFurnace.RakeDoubleHit2),
                ("rake_triple", ThingsCoalbellyFurnace.RakeTripleHit3),
                ("whistle_cannon", ThingsCoalbellyFurnace.WhistleContact),
                ("blowout", ThingsCoalbellyFurnace.BlowoutSnap),
                ("reclose", ThingsCoalbellyFurnace.RecloseSnap),
            ];
            string[] allRequiredClips = [.. CoalbellyRequiredTrack0Clips, .. CoalbellyRequiredGaugeClips];
            {
                Node visInst = GD.Load<PackedScene>(CoalbellyVisualsScenePath)!.Instantiate();
                try
                {
                    Check(visInst is NThingsSpineCreatureVisuals,
                        $"Suite 0: coalbelly_furnace.tscn uses NThingsSpineCreatureVisuals (got {visInst.GetType().Name})");
                    Node? spineNode = visInst.GetNodeOrNull("Visuals");
                    Check(spineNode != null && spineNode.GetClass() == "SpineSprite",
                        "Suite 0: coalbelly_furnace.tscn has SpineSprite 'Visuals'");
                    GodotObject? skelData = spineNode!.Get("skeleton_data_res").AsGodotObject();
                    Check(skelData != null, "Suite 0: coalbelly_furnace.tscn skeleton_data_res loaded");

                    foreach (string clip in allRequiredClips)
                    {
                        GodotObject? anim = skelData!.Call("find_animation", clip).AsGodotObject();
                        Check(anim != null, $"Suite 0: coalbelly_furnace Spine skeleton exposes clip '{clip}'");
                        if (anim != null && anim.HasMethod("get_duration"))
                        {
                            float dur = anim.Call("get_duration").AsSingle();
                            Check(dur > 0f, $"Suite 0: clip '{clip}' has positive duration ({dur:F3}s)");
                            foreach (var (targetClip, minDur) in minDurations)
                            {
                                if (clip == targetClip)
                                {
                                    Check(dur >= minDur - 0.005f,
                                        $"Suite 0: clip '{clip}' duration {dur:F3}s >= required moment {minDur:F3}s");
                                }
                            }
                        }
                    }
                }
                finally
                {
                    visInst.Free();
                }
            }

            string spjsonDiskPath = Path.Combine(root, "STS2_Things", "animations", "monsters", "coalbelly_furnace", "coalbelly_furnace.spjson");
            if (File.Exists(spjsonDiskPath))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(spjsonDiskPath));
                JsonElement rootElem = doc.RootElement;
                Check(rootElem.TryGetProperty("animations", out JsonElement animsElem) &&
                      animsElem.ValueKind == JsonValueKind.Object,
                    "Suite 0: coalbelly_furnace.spjson contains valid 'animations' object");
                foreach (string clip in allRequiredClips)
                {
                    Check(animsElem.TryGetProperty(clip, out _),
                        $"Suite 0: coalbelly_furnace.spjson defines animation '{clip}'");
                }
                if (rootElem.TryGetProperty("events", out JsonElement eventsElem))
                {
                    Check(eventsElem.ValueKind == JsonValueKind.Object,
                        "Suite 0: coalbelly_furnace.spjson 'events' block is a valid JSON object");
                    foreach (JsonProperty prop in eventsElem.EnumerateObject())
                        furnaceEvents.Add(prop.Name);
                }
            }
        }
        GD.Print("[CoalbellyFurnace] Suite 0 (Catalog, Pool, Config, Card, Icons, Scenes & 15+6 Spine Clips): PASS");

        // =========================================================================
        // SUITE 1 — A0 & A9+ Core Mechanics (Solo MaxPressure = 4)
        // =========================================================================
        {
            var harmony1 = new Harmony("ThingsCoalbellyFurnace.Suite1");
            PatchCoalbellyProbeHarmony(harmony1, patchWaits: true, includeTimingHooks: false);
            try
            {
                foreach (int ascension in new[] { 0, 9 })
                {
                    bool tough = ascension >= 8;
                    bool deadly = ascension >= 9;

                    int minHp = tough ? ThingsCoalbellyFurnace.AscensionMinInitialHp : ThingsCoalbellyFurnace.BaseMinInitialHp;
                    int maxHp = tough ? ThingsCoalbellyFurnace.AscensionMaxInitialHp : ThingsCoalbellyFurnace.BaseMaxInitialHp;
                    int hpBonus = deadly ? ThingsCoalbellyFurnace.AscensionHighPressureAttackBonus : ThingsCoalbellyFurnace.BaseHighPressureAttackBonus;
                    int shovelDmg = deadly ? ThingsCoalbellyFurnace.AscensionStokerShovelDamage : ThingsCoalbellyFurnace.BaseStokerShovelDamage;
                    int shovelBlk = tough ? ThingsCoalbellyFurnace.AscensionStokerShovelBlock : ThingsCoalbellyFurnace.BaseStokerShovelBlock;
                    int rakeDmg = deadly ? ThingsCoalbellyFurnace.AscensionCinderRakeDamage : ThingsCoalbellyFurnace.BaseCinderRakeDamage;
                    int whistleDmg = deadly ? ThingsCoalbellyFurnace.AscensionWhistleCannonDamage : ThingsCoalbellyFurnace.BaseWhistleCannonDamage;
                    int whistleStr = deadly ? ThingsCoalbellyFurnace.AscensionWhistleCannonStrengthGain : ThingsCoalbellyFurnace.BaseWhistleCannonStrengthGain;
                    int smolderDmg = deadly ? ThingsSlagCoal.AscensionSmolderDamage : ThingsSlagCoal.BaseSmolderDamage;

                    // -------------------------------------------------------------
                    // 1A — Cycle (STOKER_SHOVEL -> CINDER_RAKE -> WHISTLE_CANNON),
                    //      Slag Coal OnPlay & OnTurnEndInHand, Redline self-stoke clamp & 3-hit flip
                    // -------------------------------------------------------------
                    {
                        var (state, furnace) = BuildCoalbellyFurnaceScenario(
                            playerCount: 1,
                            ascension: ascension,
                            seed: $"coalbelly-cycle-a{ascension}");
                        try
                        {
                            await StartCoalbellyCombatAsync(state, furnace);
                            Player player = state.Players[0];

                            Check(furnace.Creature.MaxHp >= minHp && furnace.Creature.MaxHp <= maxHp,
                                $"Suite 1A (A{ascension}): HP {furnace.Creature.MaxHp} in [{minHp}, {maxHp}]");

                            var boiler = furnace.Creature.GetPower<ThingsBoilerPressurePower>();
                            Check(boiler != null &&
                                  boiler.CurrentPressure == 1 &&
                                  boiler.DisplayAmount == 1 &&
                                  boiler.MaxPressure == 4 &&
                                  !boiler.IsHighPressure &&
                                  !boiler.IsDoorBlownOpen &&
                                  !furnace.IsHighPressure &&
                                  !furnace.IsDoorBlownOpen &&
                                  furnace.CurrentCinderRakeHits == 2,
                                $"Suite 1A (A{ascension}): Starts with Boiler Pressure 1/4, DisplayAmount=1, !IsHighPressure, !IsDoorBlownOpen");

                            Check(furnace.NextMove?.Id == ThingsCoalbellyFurnace.StokerShovelMoveId,
                                $"Suite 1A (A{ascension}): T1 intent is STOKER_SHOVEL (got {furnace.NextMove?.Id})");
                            SingleAttackIntent? t1Atk = furnace.NextMove!.Intents.OfType<SingleAttackIntent>().SingleOrDefault();
                            Check(t1Atk != null &&
                                  t1Atk.GetTotalDamage(state.PlayerCreatures, furnace.Creature) == shovelDmg &&
                                  furnace.NextMove.Intents.Any(i => i is DefendIntent) &&
                                  furnace.NextMove.Intents.Any(i => i is StatusIntent),
                                $"Suite 1A (A{ascension}): STOKER_SHOVEL advertises {shovelDmg} dmg + Defend + Status");

                            // T1 STOKER_SHOVEL: 18/21 dmg, 18/22 Block, +2 ThingsSlagCoal to Draw Pile
                            int hp0 = player.Creature.CurrentHp;
                            int drawTotal0 = PileType.Draw.GetPile(player).Cards.Count;
                            await StepCoalbellyEnemyTurnAsync(state, furnace);
                            int drawCoalsAfterT1 = PileType.Draw.GetPile(player).Cards.OfType<ThingsSlagCoal>().Count();
                            Check(hp0 - player.Creature.CurrentHp == shovelDmg &&
                                  furnace.Creature.Block == shovelBlk &&
                                  drawCoalsAfterT1 == 2 &&
                                  PileType.Draw.GetPile(player).Cards.Count == drawTotal0 + 2,
                                $"Suite 1A (A{ascension}): T1 STOKER_SHOVEL dealt {hp0 - player.Creature.CurrentHp} ({shovelDmg}), Block={furnace.Creature.Block} ({shovelBlk}), added {drawCoalsAfterT1} Slag Coal to Draw");

                            Check(furnace.NextMove?.Id == ThingsCoalbellyFurnace.CinderRakeMoveId,
                                $"Suite 1A (A{ascension}): T2 intent is CINDER_RAKE");
                            MultiAttackIntent rakeLowIntent = furnace.NextMove!.Intents.OfType<MultiAttackIntent>().Single();
                            Check(rakeLowIntent.Repeats == 2 &&
                                  rakeLowIntent.GetTotalDamage(state.PlayerCreatures, furnace.Creature) == rakeDmg * 2,
                                $"Suite 1A (A{ascension}): Low-pressure CINDER_RAKE intent is 2x{rakeDmg}");

                            // ThingsSlagCoal.OnPlay: draw 1, exhaust, pressure 1 -> 2
                            ThingsSlagCoal coal1 = await ObtainSlagCoalInHandAsync(state, player, preferExisting: true);
                            string liveCoalDesc = coal1.GetDescriptionForPile(PileType.Hand);
                            string canonicalHoverDesc = ModelDb.Card<ThingsSlagCoal>().GetDescriptionForPile(PileType.None);
                            Check(coal1.DynamicVars.Damage.BaseValue == smolderDmg &&
                                  ModelDb.Card<ThingsSlagCoal>().DynamicVars.Damage.BaseValue == ThingsSlagCoal.BaseSmolderDamage &&
                                  !string.IsNullOrWhiteSpace(liveCoalDesc) && !liveCoalDesc.Contains('{') && !liveCoalDesc.Contains('}') &&
                                  liveCoalDesc.Contains(smolderDmg.ToString()) &&
                                  canonicalHoverDesc.Contains(smolderDmg.ToString()),
                                $"Suite 1A (A{ascension}): Live & hover-tip ThingsSlagCoal descriptions display smolder={smolderDmg} without mutating canonical DynamicVars");

                            int drawBeforePlay = PileType.Draw.GetPile(player).Cards.Count;
                            int handBeforePlay = PileType.Hand.GetPile(player).Cards.Count;
                            int exhaustBeforePlay = PileType.Exhaust.GetPile(player).Cards.Count;
                            await CardCmd.AutoPlay(Choice, coal1, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                            Check(coal1.Pile?.Type == PileType.Exhaust &&
                                  PileType.Exhaust.GetPile(player).Cards.Count == exhaustBeforePlay + 1 &&
                                  PileType.Draw.GetPile(player).Cards.Count == drawBeforePlay - 1 &&
                                  PileType.Hand.GetPile(player).Cards.Count == handBeforePlay &&
                                  boiler!.CurrentPressure == 2 &&
                                  boiler.DisplayAmount == 2 &&
                                  !boiler.IsHighPressure &&
                                  !furnace.IsDoorBlownOpen,
                                $"Suite 1A (A{ascension}): SlagCoal.OnPlay drew 1, exhausted, pressure 1 -> {boiler!.CurrentPressure}");

                            // ThingsSlagCoal.OnTurnEndInHand: 5 (A9+: 6) unpowered dmg (unblocked HP, partial Block, full Block), does NOT exhaust
                            ThingsSlagCoal smolderCoal = await ObtainSlagCoalInHandAsync(state, player, preferExisting: true);
                            player.Creature.LoseBlockInternal(player.Creature.Block);
                            int hpBeforeUnblk = player.Creature.CurrentHp;
                            await InvokeSlagCoalTurnEndAsync(smolderCoal, Choice);
                            Check(hpBeforeUnblk - player.Creature.CurrentHp == smolderDmg &&
                                  smolderCoal.Pile?.Type == PileType.Hand,
                                $"Suite 1A (A{ascension}): OnTurnEndInHand dealt {hpBeforeUnblk - player.Creature.CurrentHp} ({smolderDmg}) unblocked dmg and stayed in Hand");

                            await CreatureCmd.GainBlock(player.Creature, 2m, ValueProp.Unpowered, null);
                            int hpBeforePartBlk = player.Creature.CurrentHp;
                            await InvokeSlagCoalTurnEndAsync(smolderCoal, Choice);
                            Check(player.Creature.Block == 0 &&
                                  hpBeforePartBlk - player.Creature.CurrentHp == smolderDmg - 2 &&
                                  smolderCoal.Pile?.Type == PileType.Hand,
                                $"Suite 1A (A{ascension}): OnTurnEndInHand respected 2 Block ({smolderDmg - 2} HP lost) and did NOT exhaust");

                            await CreatureCmd.GainBlock(player.Creature, 8m, ValueProp.Unpowered, null);
                            int hpBeforeFullBlk = player.Creature.CurrentHp;
                            await InvokeSlagCoalTurnEndAsync(smolderCoal, Choice);
                            Check(player.Creature.Block == 8 - smolderDmg &&
                                  hpBeforeFullBlk == player.Creature.CurrentHp &&
                                  smolderCoal.Pile?.Type == PileType.Hand,
                                $"Suite 1A (A{ascension}): OnTurnEndInHand fully absorbed by 8 Block ({8 - smolderDmg} left) and did NOT exhaust");
                            player.Creature.LoseBlockInternal(player.Creature.Block);

                            // T2 CINDER_RAKE (at pressure 2): hits 2x rakeDmg, self-stokes +1 (1P) -> 3 (Redline!)
                            Check(ThingsCoalbellyFurnace.ComputeCinderRakePressureGain(state) == 1 &&
                                  boiler.DynamicVars["HighPressureBonus"].IntValue == hpBonus &&
                                  boiler.DynamicVars["RakePressureGain"].IntValue == 1,
                                $"Suite 1A (A{ascension}): 1P CINDER_RAKE self-stoke gain == 1 & HighPressureBonus == {hpBonus}");
                            int hpBeforeRake2 = player.Creature.CurrentHp;
                            await StepCoalbellyEnemyTurnAsync(state, furnace);
                            Check(hpBeforeRake2 - player.Creature.CurrentHp == rakeDmg * 2 &&
                                  boiler.CurrentPressure == 3 &&
                                  boiler.DisplayAmount == 3 &&
                                  boiler.IsHighPressure &&
                                  furnace.IsHighPressure &&
                                  !furnace.IsDoorBlownOpen &&
                                  furnace.CurrentCinderRakeHits == 3,
                                $"Suite 1A (A{ascension}): T2 CINDER_RAKE (low) hit 2x{rakeDmg} and self-stoked 2 -> 3 (Redline)");
                            LocString highLoc = boiler.SmartDescription;
                            boiler.DynamicVars.AddTo(highLoc);
                            string highDesc = highLoc.GetFormattedText();
                            Check(!string.IsNullOrWhiteSpace(highDesc) && !highDesc.Contains('{') && !highDesc.Contains('}'),
                                $"Suite 1A (A{ascension}): Redline SmartDescription formats cleanly");

                            // T3 WHISTLE_CANNON (at Redline 3/4!): 28+6=34 (A9+: 32+8=40) dmg, +3/4 Strength, +2 Slag Coal, wraps to STOKER_SHOVEL
                            Check(furnace.NextMove?.Id == ThingsCoalbellyFurnace.WhistleCannonMoveId,
                                $"Suite 1A (A{ascension}): T3 intent is WHISTLE_CANNON");
                            int expectedRedlineWhistle = whistleDmg + hpBonus;
                            SingleAttackIntent t3WhistleIntent = furnace.NextMove!.Intents.OfType<SingleAttackIntent>().Single();
                            Check(t3WhistleIntent.GetTotalDamage(state.PlayerCreatures, furnace.Creature) == expectedRedlineWhistle &&
                                  furnace.CurrentWhistleCannonDamage == expectedRedlineWhistle,
                                $"Suite 1A (A{ascension}): Redline WHISTLE_CANNON intent dynamically boosted to {expectedRedlineWhistle}");
                            int hpBeforeWhistle = player.Creature.CurrentHp;
                            int coalsInDrawBeforeT3 = PileType.Draw.GetPile(player).Cards.OfType<ThingsSlagCoal>().Count();
                            await StepCoalbellyEnemyTurnAsync(state, furnace);
                            int coalsInDrawAfterT3 = PileType.Draw.GetPile(player).Cards.OfType<ThingsSlagCoal>().Count();
                            Check(hpBeforeWhistle - player.Creature.CurrentHp == expectedRedlineWhistle &&
                                  furnace.Creature.GetPowerAmount<StrengthPower>() == whistleStr &&
                                  coalsInDrawAfterT3 == coalsInDrawBeforeT3 + ThingsCoalbellyFurnace.WhistleCannonCoalCount &&
                                  furnace.NextMove?.Id == ThingsCoalbellyFurnace.StokerShovelMoveId,
                                $"Suite 1A (A{ascension}): T3 Redline WHISTLE_CANNON dealt {expectedRedlineWhistle}, +{whistleStr} Str, +2 Slag Coal to Draw, wrapped to STOKER_SHOVEL");

                            // T4 STOKER_SHOVEL (at Redline 3/4 + Strength) -> T5 CINDER_RAKE already at Redline (3):
                            // Dynamic intent empowers STOKER_SHOVEL by +hpBonus (+Str), flips CINDER_RAKE to 3 hits & CLAMPS at 3!
                            int expectedRedlineShovelT4 = shovelDmg + hpBonus + whistleStr;
                            SingleAttackIntent t4ShovelIntent = furnace.NextMove!.Intents.OfType<SingleAttackIntent>().Single();
                            Check(t4ShovelIntent.GetTotalDamage(state.PlayerCreatures, furnace.Creature) == expectedRedlineShovelT4,
                                $"Suite 1A (A{ascension}): Redline STOKER_SHOVEL intent dynamically boosted to {expectedRedlineShovelT4} ({shovelDmg}+{hpBonus}+{whistleStr} Str)");
                            int hpBeforeShovelT4 = player.Creature.CurrentHp;
                            await StepCoalbellyEnemyTurnAsync(state, furnace);
                            Check(hpBeforeShovelT4 - player.Creature.CurrentHp == expectedRedlineShovelT4 &&
                                  furnace.Creature.Block == shovelBlk,
                                $"Suite 1A (A{ascension}): T4 Redline STOKER_SHOVEL dealt {expectedRedlineShovelT4} & gained {shovelBlk} Block");
                            Check(furnace.NextMove?.Id == ThingsCoalbellyFurnace.CinderRakeMoveId,
                                $"Suite 1A (A{ascension}): T5 intent is CINDER_RAKE while at Redline pressure 3");
                            MultiAttackIntent rakeHighIntent = furnace.NextMove!.Intents.OfType<MultiAttackIntent>().Single();
                            int expectedBoostedRake = rakeDmg + whistleStr;
                            Check(rakeHighIntent.Repeats == 3 &&
                                  rakeHighIntent.GetTotalDamage(state.PlayerCreatures, furnace.Creature) == expectedBoostedRake * 3,
                                $"Suite 1A (A{ascension}): Redline CINDER_RAKE intent dynamically flipped to 3x{expectedBoostedRake}");

                            int hpBeforeRake3 = player.Creature.CurrentHp;
                            await StepCoalbellyEnemyTurnAsync(state, furnace);
                            Check(hpBeforeRake3 - player.Creature.CurrentHp == expectedBoostedRake * 3 &&
                                  boiler.CurrentPressure == 3 &&
                                  boiler.DisplayAmount == 3 &&
                                  boiler.IsHighPressure &&
                                  !furnace.IsDoorBlownOpen &&
                                  !furnace.Creature.HasPower<VulnerablePower>() &&
                                  furnace.NextMove?.Id == ThingsCoalbellyFurnace.WhistleCannonMoveId,
                                $"Suite 1A (A{ascension}): T5 Redline CINDER_RAKE dealt 3x{expectedBoostedRake} & self-stoke CLAMPED at 3 (no self-blowout!)");
                        }
                        finally
                        {
                            DeactivateSyntheticCombat();
                        }
                    }

                    // -------------------------------------------------------------
                    // 1B — Player-Triggered Overpressure Blowout (while intending WHISTLE_CANNON),
                    //      Block strip, Vulnerable 1, Stun flip, extra coal no-double-blowout,
                    //      PRESSURE_VENT reset to 0 (power retained!) & cursor preservation!
                    // -------------------------------------------------------------
                    {
                        var (state, furnace) = BuildCoalbellyFurnaceScenario(
                            playerCount: 1,
                            ascension: ascension,
                            seed: $"coalbelly-blowout-a{ascension}");
                        try
                        {
                            await StartCoalbellyCombatAsync(state, furnace);
                            Player player = state.Players[0];
                            var boiler = furnace.Creature.GetPower<ThingsBoilerPressurePower>()!;

                            await StepCoalbellyEnemyTurnAsync(state, furnace); // T1 STOKER_SHOVEL (pressure 1)
                            await StepCoalbellyEnemyTurnAsync(state, furnace); // T2 CINDER_RAKE (pressure 1 -> 2)
                            Check(boiler.CurrentPressure == 2 &&
                                  furnace.NextMove?.Id == ThingsCoalbellyFurnace.WhistleCannonMoveId &&
                                  furnace.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(state.PlayerCreatures, furnace.Creature) == whistleDmg,
                                $"Suite 1B (A{ascension}): Setup reached pressure 2 intending normal WHISTLE_CANNON ({whistleDmg} dmg)");

                            // Feed 1 Slag Coal: 2 -> 3 (Redline, NOT blown open yet; WHISTLE_CANNON intent jumps by +hpBonus!)
                            ThingsSlagCoal redlineCoal = await ObtainSlagCoalInHandAsync(state, player);
                            await CardCmd.AutoPlay(Choice, redlineCoal, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                            Check(boiler.CurrentPressure == 3 &&
                                  boiler.IsHighPressure &&
                                  !furnace.IsDoorBlownOpen &&
                                  furnace.NextMove!.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(state.PlayerCreatures, furnace.Creature) == whistleDmg + hpBonus,
                                $"Suite 1B (A{ascension}): Shoveling coal 2 -> 3 entered Redline & jumped WHISTLE_CANNON intent to {whistleDmg + hpBonus}");

                            // Grant 22 Block to verify full strip on blowout
                            await CreatureCmd.GainBlock(furnace.Creature, 22m, ValueProp.Move, null);
                            Check(furnace.Creature.Block == 22,
                                $"Suite 1B (A{ascension}): Furnace holds 22 Block prior to blowout");

                            // Shove final Slag Coal: 3 -> 4 == MaxPressure -> Overpressure Blowout!
                            ThingsSlagCoal blowoutCoal = await ObtainSlagCoalInHandAsync(state, player);
                            int drawBeforeBlow = PileType.Draw.GetPile(player).Cards.Count;
                            await CardCmd.AutoPlay(Choice, blowoutCoal, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);

                            Check(blowoutCoal.Pile?.Type == PileType.Exhaust &&
                                  PileType.Draw.GetPile(player).Cards.Count == drawBeforeBlow - 1,
                                $"Suite 1B (A{ascension}): Blowout Slag Coal drew 1 and exhausted");
                            Check(furnace.IsDoorBlownOpen && boiler.IsDoorBlownOpen && !furnace.IsHighPressure,
                                $"Suite 1B (A{ascension}): Overpressure Blowout opened firebox door (IsDoorBlownOpen == true)");
                            Check(furnace.Creature.Block == 0,
                                $"Suite 1B (A{ascension}): Blowout stripped ALL 22 Block immediately (Block={furnace.Creature.Block})");
                            Check(furnace.Creature.GetPowerAmount<VulnerablePower>() == ThingsCoalbellyFurnace.BlowoutVulnerableStacks,
                                $"Suite 1B (A{ascension}): Blowout applied {ThingsCoalbellyFurnace.BlowoutVulnerableStacks} native VulnerablePower (got {furnace.Creature.GetPowerAmount<VulnerablePower>()})");
                            Check(furnace.NextMove?.Id == ThingsCoalbellyFurnace.PressureVentMoveId &&
                                  furnace.NextMove.Intents.Any(i => i is StunIntent) &&
                                  furnace.ResumeAfterVentMoveId == ThingsCoalbellyFurnace.WhistleCannonMoveId,
                                $"Suite 1B (A{ascension}): Intent flipped live to PRESSURE_VENT (StunIntent), saving WHISTLE_CANNON");
                            LocString openLoc = boiler.SmartDescription;
                            boiler.DynamicVars.AddTo(openLoc);
                            string openDesc = openLoc.GetFormattedText();
                            Check(!string.IsNullOrWhiteSpace(openDesc) && !openDesc.Contains('{') && !openDesc.Contains('}'),
                                $"Suite 1B (A{ascension}): Blown-open SmartDescription formats cleanly");

                            // Extra Slag Coal while door is blown open: draws 1 & exhausts, NO double blowout / extra Vulnerable!
                            ThingsSlagCoal extraCoal = await ObtainSlagCoalInHandAsync(state, player, preferExisting: false);
                            int drawBeforeExtra = PileType.Draw.GetPile(player).Cards.Count;
                            await CardCmd.AutoPlay(Choice, extraCoal, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                            Check(extraCoal.Pile?.Type == PileType.Exhaust &&
                                  PileType.Draw.GetPile(player).Cards.Count == drawBeforeExtra - 1 &&
                                  furnace.IsDoorBlownOpen &&
                                  furnace.Creature.GetPowerAmount<VulnerablePower>() == ThingsCoalbellyFurnace.BlowoutVulnerableStacks &&
                                  furnace.NextMove?.Id == ThingsCoalbellyFurnace.PressureVentMoveId &&
                                  furnace.ResumeAfterVentMoveId == ThingsCoalbellyFurnace.WhistleCannonMoveId,
                                $"Suite 1B (A{ascension}): Extra Slag Coal while blown open drew 1 & exhausted without double-blowout or extra Vulnerable");

                            // Execute PRESSURE_VENT -> 0 dmg, closes door, resets pressure to 0 (power STILL present!), Vulnerable ticks 1->0, resumes WHISTLE_CANNON!
                            int hpBeforeVent = player.Creature.CurrentHp;
                            await StepCoalbellyEnemyTurnAsync(state, furnace);
                            Check(player.Creature.CurrentHp == hpBeforeVent,
                                $"Suite 1B (A{ascension}): PRESSURE_VENT dealt 0 damage");
                            Check(!furnace.IsDoorBlownOpen && !boiler.IsDoorBlownOpen,
                                $"Suite 1B (A{ascension}): PRESSURE_VENT closed firebox door");
                            Check(furnace.Creature.HasPower<ThingsBoilerPressurePower>() &&
                                  boiler.CurrentPressure == 0 &&
                                  boiler.DisplayAmount == 0 &&
                                  boiler.Amount >= 1 &&
                                  furnace.Creature.GetPowerAmount<VulnerablePower>() == 0,
                                $"Suite 1B (A{ascension}): Pressure reset to 0 while retaining power & 1-turn Vulnerable expired (Amount={boiler.Amount})");
                            Check(furnace.NextMove?.Id == ThingsCoalbellyFurnace.WhistleCannonMoveId &&
                                  furnace.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(state.PlayerCreatures, furnace.Creature) == whistleDmg,
                                $"Suite 1B (A{ascension}): Exact interrupted move WHISTLE_CANNON resumed at normal {whistleDmg} dmg (got {furnace.NextMove?.Id})");

                            // Execute resumed WHISTLE_CANNON -> deals exact un-empowered damage, +3/4 Str, +2 Slag Coal, wraps to STOKER_SHOVEL
                            int hpBeforeResumedWhistle = player.Creature.CurrentHp;
                            int coalsBeforeResumedWhistle = PileType.Draw.GetPile(player).Cards.OfType<ThingsSlagCoal>().Count();
                            await StepCoalbellyEnemyTurnAsync(state, furnace);
                            Check(hpBeforeResumedWhistle - player.Creature.CurrentHp == whistleDmg &&
                                  furnace.Creature.GetPowerAmount<StrengthPower>() == whistleStr &&
                                  PileType.Draw.GetPile(player).Cards.OfType<ThingsSlagCoal>().Count() == coalsBeforeResumedWhistle + 2 &&
                                  furnace.NextMove?.Id == ThingsCoalbellyFurnace.StokerShovelMoveId,
                                $"Suite 1B (A{ascension}): Resumed WHISTLE_CANNON dealt {whistleDmg}, +{whistleStr} Str, +2 Slag Coal & wrapped to STOKER_SHOVEL");
                        }
                        finally
                        {
                            DeactivateSyntheticCombat();
                        }
                    }
                }

                // -------------------------------------------------------------
                // 1C (A0) — Live CINDER_RAKE 2 -> 3 hit flip on coal play,
                //           CINDER_RAKE cursor preservation & graceful no-op when no furnace is alive
                // -------------------------------------------------------------
                {
                    var (state, furnace) = BuildCoalbellyFurnaceScenario(
                        playerCount: 1,
                        ascension: 0,
                        seed: "coalbelly-noop-and-rake-cursor");
                    try
                    {
                        await StartCoalbellyCombatAsync(state, furnace);
                        Player player = state.Players[0];
                        var boiler = furnace.Creature.GetPower<ThingsBoilerPressurePower>()!;

                        // Live STOKER_SHOVEL intent responds dynamically to Redline (18 -> 24 -> 18)
                        Check(furnace.NextMove!.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(state.PlayerCreatures, furnace.Creature) == 18,
                            "Suite 1C: STOKER_SHOVEL starts at 18 dmg when pressure == 1");
                        boiler.SetPressureDirectForTest(3);
                        Check(furnace.IsHighPressure &&
                              furnace.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(state.PlayerCreatures, furnace.Creature) == 24,
                            "Suite 1C: STOKER_SHOVEL live intent flips immediately to 24 dmg at Redline (3/4)");
                        boiler.SetPressureDirectForTest(1);

                        await StepCoalbellyEnemyTurnAsync(state, furnace); // T1 STOKER_SHOVEL -> T2 CINDER_RAKE
                        Check(furnace.NextMove?.Id == ThingsCoalbellyFurnace.CinderRakeMoveId &&
                              furnace.NextMove.Intents.OfType<MultiAttackIntent>().Single().Repeats == 2,
                            "Suite 1C: CINDER_RAKE starts at 2 hits when pressure == 1");

                        // Shovel 2 coals (1 -> 2 -> 3): live CINDER_RAKE intent flips immediately 2 -> 3!
                        ThingsSlagCoal cA = await ObtainSlagCoalInHandAsync(state, player);
                        await CardCmd.AutoPlay(Choice, cA, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                        Check(boiler.CurrentPressure == 2 &&
                              furnace.NextMove!.Intents.OfType<MultiAttackIntent>().Single().Repeats == 2,
                            "Suite 1C: At pressure 2, CINDER_RAKE stays 2 hits");

                        ThingsSlagCoal cB = await ObtainSlagCoalInHandAsync(state, player);
                        await CardCmd.AutoPlay(Choice, cB, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                        Check(boiler.CurrentPressure == 3 &&
                              furnace.IsHighPressure &&
                              furnace.NextMove!.Intents.OfType<MultiAttackIntent>().Single().Repeats == 3,
                            "Suite 1C: At pressure 3 (Redline), live CINDER_RAKE intent flipped immediately to 3 hits");

                        // Blowout during CINDER_RAKE -> PRESSURE_VENT -> resumes CINDER_RAKE (reset to 2 hits at pressure 0)
                        ThingsSlagCoal cC = await ObtainSlagCoalInHandAsync(state, player, preferExisting: false);
                        await CardCmd.AutoPlay(Choice, cC, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                        Check(furnace.IsDoorBlownOpen &&
                              furnace.NextMove?.Id == ThingsCoalbellyFurnace.PressureVentMoveId &&
                              furnace.ResumeAfterVentMoveId == ThingsCoalbellyFurnace.CinderRakeMoveId,
                            "Suite 1C: Blowout during CINDER_RAKE preserved CINDER_RAKE cursor");

                        await StepCoalbellyEnemyTurnAsync(state, furnace);
                        Check(!furnace.IsDoorBlownOpen &&
                              boiler.CurrentPressure == 0 &&
                              furnace.NextMove?.Id == ThingsCoalbellyFurnace.CinderRakeMoveId &&
                              furnace.NextMove.Intents.OfType<MultiAttackIntent>().Single().Repeats == 2,
                            "Suite 1C: Post-vent resumed CINDER_RAKE at pressure 0 (2 hits)");

                        // Graceful no-op feed when NO Coalbelly Furnace is alive (while another enemy keeps combat alive)
                        Creature dummyEnemy = state.CreateCreature(
                            (MonsterModel)ModelDb.Monster<ThingsMisprintTypeImp>().ToMutable(),
                            CombatSide.Enemy,
                            "dummy");
                        state.AddCreature(dummyEnemy);
                        furnace.Creature.SetCurrentHpInternal(0);
                        Check(!furnace.Creature.IsAlive && dummyEnemy.IsAlive,
                            "Suite 1C: Marked furnace dead (0 HP) with dummy enemy alive for no-op feed check");

                        // Keep Hand below cap (10) & ensure Draw has a fresh card so Draw 1 is deterministic without reshuffle
                        var handPile = PileType.Hand.GetPile(player);
                        foreach (CardModel extra in handPile.Cards.ToList())
                            await CardPileCmd.Add(extra, PileType.Discard, CardPilePosition.Bottom, skipVisuals: true);
                        await CardPileCmd.Add(
                            state.CreateCard<StrikeIronclad>(player),
                            PileType.Draw,
                            CardPilePosition.Top,
                            skipVisuals: true);

                        ThingsSlagCoal orphanCoal = await ObtainSlagCoalInHandAsync(state, player, preferExisting: false);
                        int drawBeforeOrphan = PileType.Draw.GetPile(player).Cards.Count;
                        await CardCmd.AutoPlay(Choice, orphanCoal, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                        await furnace.FeedSlagCoalAsync(Choice, player.Creature);
                        int drawAfterOrphan = PileType.Draw.GetPile(player).Cards.Count;
                        Check(orphanCoal.Pile?.Type == PileType.Exhaust &&
                              drawAfterOrphan == drawBeforeOrphan - 1 &&
                              boiler.CurrentPressure == 0 &&
                              !furnace.IsDoorBlownOpen,
                            $"Suite 1C: Playing ThingsSlagCoal with no living furnace drew 1, exhausted & no-oped pressure cleanly (pile={orphanCoal.Pile?.Type}, draw={drawBeforeOrphan}->{drawAfterOrphan}, bp={boiler.CurrentPressure})");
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
        GD.Print("[CoalbellyFurnace] Suite 1 (A0 & A9+ Core Mechanics, Blowout, Vent Cursor & No-Op Feed): PASS");

        // =========================================================================
        // SUITE 2 — 4-Player Multiplayer Scaling (MaxPressure = 2 + 2 * 4 = 10)
        // =========================================================================
        {
            var harmony2 = new Harmony("ThingsCoalbellyFurnace.Suite2");
            PatchCoalbellyProbeHarmony(harmony2, patchWaits: true, includeTimingHooks: false);
            try
            {
                var (state, furnace) = BuildCoalbellyFurnaceScenario(
                    playerCount: 4,
                    ascension: 0,
                    seed: "coalbelly-furnace-4p-coop",
                    mixedCharacters: true);
                try
                {
                    await StartCoalbellyCombatAsync(state, furnace);

                    int expectedMin4P = (int)Creature.ScaleHpForMultiplayer(
                        furnace.MinInitialHp, state.Encounter, 4, state.RunState.CurrentActIndex);
                    int expectedMax4P = (int)Creature.ScaleHpForMultiplayer(
                        furnace.MaxInitialHp, state.Encounter, 4, state.RunState.CurrentActIndex);
                    Check(furnace.Creature.MaxHp >= expectedMin4P && furnace.Creature.MaxHp <= expectedMax4P,
                        $"Suite 2: 4P HP scaling applied ({furnace.Creature.MaxHp} in [{expectedMin4P}, {expectedMax4P}])");

                    var boiler = furnace.Creature.GetPower<ThingsBoilerPressurePower>();
                    Check(boiler != null &&
                          boiler.MaxPressure == 10 &&
                          boiler.MaxPressure - 1 == 9 &&
                          boiler.CurrentPressure == 1 &&
                          !boiler.IsHighPressure &&
                          !furnace.IsDoorBlownOpen,
                        $"Suite 2: 4P Boiler Pressure starts at 1/10 (Redline threshold = 9)");

                    // T1 STOKER_SHOVEL: adds 2 ThingsSlagCoal to EACH of the 4 living players (8 total, 2 each!)
                    int[] hpsBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();
                    await StepCoalbellyEnemyTurnAsync(state, furnace);

                    int totalCoals = 0;
                    for (int i = 0; i < state.Players.Count; i++)
                    {
                        int lost = hpsBefore[i] - state.PlayerCreatures[i].CurrentHp;
                        Check(lost == furnace.StokerShovelDamage,
                            $"Suite 2: 4P player[{i}] took {lost} dmg (expected {furnace.StokerShovelDamage})");
                        int playerCoals = PileType.Draw.GetPile(state.Players[i]).Cards.OfType<ThingsSlagCoal>().Count();
                        Check(playerCoals == ThingsCoalbellyFurnace.StokerShovelCoalCount,
                            $"Suite 2: 4P player[{i}] Draw Pile received exact 2 ThingsSlagCoal (got {playerCoals})");
                        totalCoals += playerCoals;
                    }
                    Check(totalCoals == 8, $"Suite 2: 4P STOKER_SHOVEL distributed 8 total ThingsSlagCoal (got {totalCoals})");

                    decimal blockFactor = 4m * ProbeRuntimeApi.MultiplayerScaling(state.Encounter, state.RunState.CurrentActIndex);
                    int expectedBlock4P = (int)(furnace.StokerShovelBlock * blockFactor);
                    Check(furnace.Creature.Block == expectedBlock4P && expectedBlock4P > furnace.StokerShovelBlock,
                        $"Suite 2: 4P STOKER_SHOVEL Block scaled to {expectedBlock4P} (got {furnace.Creature.Block})");

                    // Different players shovel 9 coals (1 -> 2 -> ... -> 9 Redline -> 10 Blowout!)
                    int[] feeders = [0, 1, 2, 3, 0, 1, 2, 3, 0];
                    for (int step = 0; step < feeders.Length; step++)
                    {
                        int pIdx = feeders[step];
                        Player feeder = state.Players[pIdx];
                        ThingsSlagCoal coal = await ObtainSlagCoalInHandAsync(state, feeder, preferExisting: true);
                        int[] drawBefore = state.Players.Select(p => PileType.Draw.GetPile(p).Cards.Count).ToArray();

                        await CardCmd.AutoPlay(Choice, coal, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);

                        Check(coal.Pile?.Type == PileType.Exhaust,
                            $"Suite 2: Step {step + 1} player[{pIdx}] Slag Coal exhausted");

                        for (int j = 0; j < state.Players.Count; j++)
                        {
                            int expectedDraw = j == pIdx ? drawBefore[j] - 1 : drawBefore[j];
                            int actualDraw = PileType.Draw.GetPile(state.Players[j]).Cards.Count;
                            Check(actualDraw == expectedDraw,
                                $"Suite 2: Step {step + 1} ONLY player[{pIdx}] drew 1 card (player[{j}] draw {drawBefore[j]}->{actualDraw})");
                        }

                        int expectedPressure = 2 + step;
                        Check(boiler!.CurrentPressure == expectedPressure,
                            $"Suite 2: Step {step + 1} shared boiler pressure reached {expectedPressure}/10 (got {boiler.CurrentPressure})");

                        if (expectedPressure < 9)
                        {
                            Check(!furnace.IsHighPressure && !furnace.IsDoorBlownOpen &&
                                  furnace.NextMove!.Intents.OfType<MultiAttackIntent>().Single().Repeats == 2,
                                $"Suite 2: At {expectedPressure}/10 not yet Redline (CINDER_RAKE == 2 hits)");
                        }
                        else if (expectedPressure == 9)
                        {
                            Check(furnace.IsHighPressure && !furnace.IsDoorBlownOpen &&
                                  furnace.NextMove!.Intents.OfType<MultiAttackIntent>().Single().Repeats == 3,
                                "Suite 2: At 9/10 (Redline threshold) CINDER_RAKE flipped live to 3 hits without premature blowout");
                        }
                    }

                    // At 10/10: single shared Overpressure Blowout stripped all scaled Block & applied 1 Vulnerable
                    Check(furnace.IsDoorBlownOpen &&
                          furnace.Creature.Block == 0 &&
                          furnace.Creature.GetPowerAmount<VulnerablePower>() == ThingsCoalbellyFurnace.BlowoutVulnerableStacks &&
                          furnace.NextMove?.Id == ThingsCoalbellyFurnace.PressureVentMoveId &&
                          furnace.NextMove.Intents.Any(i => i is StunIntent) &&
                          furnace.ResumeAfterVentMoveId == ThingsCoalbellyFurnace.CinderRakeMoveId,
                        $"Suite 2: 4P 10/10 shared Overpressure Blowout stripped all scaled Block, applied {ThingsCoalbellyFurnace.BlowoutVulnerableStacks} Vulnerable & flipped to PRESSURE_VENT");

                    // Extra coal by player[2] while blown open: draws 1 ONLY for player[2], no double blowout
                    Player p2 = state.Players[2];
                    ThingsSlagCoal extra4PCoal = await ObtainSlagCoalInHandAsync(state, p2, preferExisting: true);
                    int[] drawBeforeExtra4P = state.Players.Select(p => PileType.Draw.GetPile(p).Cards.Count).ToArray();
                    await CardCmd.AutoPlay(Choice, extra4PCoal, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    Check(extra4PCoal.Pile?.Type == PileType.Exhaust &&
                          PileType.Draw.GetPile(p2).Cards.Count == drawBeforeExtra4P[2] - 1 &&
                          PileType.Draw.GetPile(state.Players[0]).Cards.Count == drawBeforeExtra4P[0] &&
                          furnace.Creature.GetPowerAmount<VulnerablePower>() == ThingsCoalbellyFurnace.BlowoutVulnerableStacks,
                        "Suite 2: Extra 4P coal during blowout drew 1 only for player[2] without double Vulnerable");

                    // Step PRESSURE_VENT -> 0 dmg to all 4 players, resets 0/10, resumes CINDER_RAKE (2 hits)
                    int[] hpsBeforeVent4P = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();
                    await StepCoalbellyEnemyTurnAsync(state, furnace);
                    Check(state.PlayerCreatures.Select((c, idx) => c.CurrentHp == hpsBeforeVent4P[idx]).All(ok => ok) &&
                          !furnace.IsDoorBlownOpen &&
                          furnace.Creature.HasPower<ThingsBoilerPressurePower>() &&
                          boiler!.CurrentPressure == 0 &&
                          furnace.NextMove?.Id == ThingsCoalbellyFurnace.CinderRakeMoveId &&
                          furnace.NextMove.Intents.OfType<MultiAttackIntent>().Single().Repeats == 2,
                        "Suite 2: 4P PRESSURE_VENT dealt 0 dmg, closed door, reset pressure 0/10 & resumed CINDER_RAKE (2 hits)");

                    // Resumed 4P CINDER_RAKE self-stokes by +4 (not +1!): 0/10 -> 4/10
                    Check(ThingsCoalbellyFurnace.ComputeCinderRakePressureGain(state) == 4,
                        "Suite 2: 4P ComputeCinderRakePressureGain == 4");
                    await StepCoalbellyEnemyTurnAsync(state, furnace);
                    Check(boiler!.CurrentPressure == 4 && !boiler.IsHighPressure,
                        $"Suite 2: 4P CINDER_RAKE self-stoked 0 -> 4/10 (+4, got {boiler.CurrentPressure})");
                }
                finally
                {
                    DeactivateSyntheticCombat();
                }

                // -------------------------------------------------------------
                // 2B — Passive T5 Redline in 4P (1 -> 5 -> 9/10 with zero coals played)
                // -------------------------------------------------------------
                {
                    var (state2B, furnace2B) = BuildCoalbellyFurnaceScenario(
                        playerCount: 4,
                        ascension: 0,
                        seed: "coalbelly-4p-passive-redline",
                        mixedCharacters: false);
                    try
                    {
                        await StartCoalbellyCombatAsync(state2B, furnace2B);
                        var boiler2B = furnace2B.Creature.GetPower<ThingsBoilerPressurePower>()!;
                        Check(boiler2B.CurrentPressure == 1 && boiler2B.MaxPressure == 10,
                            "Suite 2B: 4P passive scenario starts at 1/10");

                        await StepCoalbellyEnemyTurnAsync(state2B, furnace2B); // T1 STOKER_SHOVEL (1/10)
                        await StepCoalbellyEnemyTurnAsync(state2B, furnace2B); // T2 CINDER_RAKE (1 -> 5/10)
                        Check(boiler2B.CurrentPressure == 5 && !boiler2B.IsHighPressure,
                            $"Suite 2B: T2 4P CINDER_RAKE self-stoked 1 -> 5/10 (got {boiler2B.CurrentPressure})");

                        await StepCoalbellyEnemyTurnAsync(state2B, furnace2B); // T3 WHISTLE_CANNON (5/10, +3 Str)
                        await StepCoalbellyEnemyTurnAsync(state2B, furnace2B); // T4 STOKER_SHOVEL (5/10)
                        await StepCoalbellyEnemyTurnAsync(state2B, furnace2B); // T5 CINDER_RAKE (5 -> 9/10 Redline!)
                        Check(boiler2B.CurrentPressure == 9 &&
                              boiler2B.IsHighPressure &&
                              !furnace2B.IsDoorBlownOpen &&
                              furnace2B.NextMove?.Id == ThingsCoalbellyFurnace.WhistleCannonMoveId &&
                              furnace2B.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(state2B.PlayerCreatures, furnace2B.Creature) == 37,
                            $"Suite 2B: T5 4P CINDER_RAKE hit Redline 9/10 passively & boosted T6 WHISTLE_CANNON to 37 (28+6+3 Str)");
                    }
                    finally
                    {
                        DeactivateSyntheticCombat();
                    }
                }

                // -------------------------------------------------------------
                // 2C — Teammate-Death MaxPressure Overflow Clamp (Bug B: 8/10 -> 7/8, 7/8 -> 5/6)
                // -------------------------------------------------------------
                {
                    var (state2C, furnace2C) = BuildCoalbellyFurnaceScenario(
                        playerCount: 4,
                        ascension: 0,
                        seed: "coalbelly-4p-death-clamp",
                        mixedCharacters: false);
                    try
                    {
                        await StartCoalbellyCombatAsync(state2C, furnace2C);
                        var boiler2C = furnace2C.Creature.GetPower<ThingsBoilerPressurePower>()!;

                        // Set pressure to 8/10 (!IsHighPressure) and kill 1 teammate -> 3P MaxPressure = 8, clamps 8 -> 7/8 Redline!
                        boiler2C.SetPressureDirectForTest(8);
                        Check(boiler2C.CurrentPressure == 8 && boiler2C.MaxPressure == 10 && !boiler2C.IsHighPressure &&
                              furnace2C.NextMove!.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(state2C.PlayerCreatures, furnace2C.Creature) == 18,
                            "Suite 2C: Pre-death 4P pressure is 8/10 (!IsHighPressure, STOKER_SHOVEL=18)");

                        // Simulate enemy-turn teammate death so v111.1 synthetic combat runs full CreatureCmd.Kill -> Hook.AfterDeath
                        // without invoking PlayerCmd.EndTurn on an unstarted CombatTurnState.
                        state2C.CurrentSide = CombatSide.Enemy;
                        await CreatureCmd.Kill(state2C.PlayerCreatures[3], force: true);
                        state2C.CurrentSide = CombatSide.Player;
                        Check(boiler2C.MaxPressure == 8 &&
                              boiler2C.CurrentPressure == 7 &&
                              boiler2C.DisplayAmount == 7 &&
                              boiler2C.Amount == 7 &&
                              boiler2C.IsHighPressure &&
                              furnace2C.IsHighPressure &&
                              !furnace2C.IsDoorBlownOpen &&
                              ThingsCoalbellyFurnace.ComputeCinderRakePressureGain(state2C) == 3 &&
                              boiler2C.DynamicVars["Remaining"].IntValue == 1 &&
                              boiler2C.DynamicVars["RakePressureGain"].IntValue == 3 &&
                              furnace2C.NextMove!.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(state2C.PlayerCreatures, furnace2C.Creature) == 24,
                            $"Suite 2C: After 1 teammate death (4P->3P), pressure clamped 8/10 -> {boiler2C.CurrentPressure}/{boiler2C.MaxPressure} Redline (STOKER_SHOVEL=24)");

                        // Kill 2nd teammate -> 2P MaxPressure = 6, clamps 7/8 -> 5/6 Redline!
                        state2C.CurrentSide = CombatSide.Enemy;
                        await CreatureCmd.Kill(state2C.PlayerCreatures[2], force: true);
                        state2C.CurrentSide = CombatSide.Player;
                        Check(boiler2C.MaxPressure == 6 &&
                              boiler2C.CurrentPressure == 5 &&
                              boiler2C.DisplayAmount == 5 &&
                              boiler2C.Amount == 5 &&
                              boiler2C.IsHighPressure &&
                              !furnace2C.IsDoorBlownOpen &&
                              ThingsCoalbellyFurnace.ComputeCinderRakePressureGain(state2C) == 2,
                            $"Suite 2C: After 2nd teammate death (3P->2P), pressure clamped 7/8 -> {boiler2C.CurrentPressure}/{boiler2C.MaxPressure} Redline");
                    }
                    finally
                    {
                        DeactivateSyntheticCombat();
                    }
                }

                // -------------------------------------------------------------
                // 2D — SyncEnvironmentVisuals Respects IsParallelTrainCombatControlled (Bug A)
                // -------------------------------------------------------------
                {
                    var (state2D, furnace2D) = BuildCoalbellyFurnaceScenario(
                        playerCount: 1,
                        ascension: 0,
                        seed: "coalbelly-parallel-train-guard");
                    var bgRoom = new CaveGodProbeRoom();
                    var bg = GD.Load<PackedScene>(CoalbellyBackgroundScenePath)!.Instantiate<NJourneyTrainBackground>();
                    bgRoom.AddChild(bg);
                    NCombatRoom? prevRoom = ActionRoom;
                    ActionRoom = bgRoom;
                    try
                    {
                        await StartCoalbellyCombatAsync(state2D, furnace2D);

                        FieldInfo combatCtrlField = typeof(NJourneyTrainBackground).GetField("_parallelCombatControlled", BindingFlags.Instance | BindingFlags.NonPublic)!;
                        FieldInfo targetCarField = typeof(NJourneyTrainBackground).GetField("_parallelTargetCarIndex", BindingFlags.Instance | BindingFlags.NonPublic)!;
                        FieldInfo alarmTimerField = typeof(NJourneyTrainBackground).GetField("_alarmFlashTimer", BindingFlags.Instance | BindingFlags.NonPublic)!;

                        bg.SetParallelTargetCar(2, snapImmediate: true); // RelicFlatbed interior carriage
                        bg.SetParallelAutoChoreography(true);
                        combatCtrlField.SetValue(bg, true);
                        Check(bg.IsParallelTrainCombatControlled &&
                              (int?)targetCarField.GetValue(bg) == 2 &&
                              bg.CurrentParallelState == NJourneyTrainBackground.ParallelTrainMotionState.Matching,
                            "Suite 2D: Parallel train background locked under combat control on car 2 (Matching)");

                        // Redline sync: speed gear & redline alarm MUST update; parallel car/state/choreography MUST NOT!
                        alarmTimerField.SetValue(bg, 0f);
                        furnace2D.SyncEnvironmentVisuals(3, 4, isBlownOpen: false, triggerRedlineFx: true);
                        Check(bg.ActiveSpeedGear == 4 &&
                              (float)alarmTimerField.GetValue(bg)! > 0f &&
                              (int?)targetCarField.GetValue(bg) == 2 &&
                              bg.CurrentParallelState == NJourneyTrainBackground.ParallelTrainMotionState.Matching &&
                              bg.ParallelAutoChoreography,
                            "Suite 2D: Redline SyncEnvironmentVisuals kept speedGear=4 + alarm FX without moving combat-controlled car 2");

                        // Blowout sync: speed gear -> 0 & emergency brake alarm MUST update; parallel car MUST NOT move to Locomotive!
                        alarmTimerField.SetValue(bg, 0f);
                        furnace2D.SyncEnvironmentVisuals(4, 4, isBlownOpen: true, triggerBlowoutFx: true);
                        Check(bg.ActiveSpeedGear == 0 &&
                              (float)alarmTimerField.GetValue(bg)! > 0f &&
                              (int?)targetCarField.GetValue(bg) == 2 &&
                              bg.CurrentParallelState == NJourneyTrainBackground.ParallelTrainMotionState.Matching &&
                              bg.ParallelAutoChoreography,
                            "Suite 2D: Blowout SyncEnvironmentVisuals kept speedGear=0 + brake FX without moving combat-controlled car 2");

                        // Zero-pressure sync: car still untouched while combat-controlled
                        furnace2D.SyncEnvironmentVisuals(0, 4, isBlownOpen: false);
                        Check(bg.ActiveSpeedGear == 0 &&
                              (int?)targetCarField.GetValue(bg) == 2 &&
                              bg.CurrentParallelState == NJourneyTrainBackground.ParallelTrainMotionState.Matching,
                            "Suite 2D: Zero-pressure SyncEnvironmentVisuals preserved combat-controlled car 2");

                        // Release combat control: choreography resumes and Blowout targets Locomotive (index 5)
                        combatCtrlField.SetValue(bg, false);
                        furnace2D.SyncEnvironmentVisuals(4, 4, isBlownOpen: true);
                        Check(!bg.ParallelAutoChoreography &&
                              (int?)targetCarField.GetValue(bg) == 5,
                            $"Suite 2D: Uncontrolled SyncEnvironmentVisuals resumed driving parallel train to Locomotive (targetCar={targetCarField.GetValue(bg)})");
                    }
                    finally
                    {
                        ActionRoom = prevRoom;
                        bgRoom.Free();
                        DeactivateSyntheticCombat();
                    }
                }
            }
            finally
            {
                harmony2.UnpatchAll(harmony2.Id);
            }
        }
        GD.Print("[CoalbellyFurnace] Suite 2 (4-Player Multiplayer Scaling): PASS");

        // =========================================================================
        // SUITE 3 — Spine Animation Timing Parity (Normal, Fast, Instant)
        // =========================================================================
        var timingResults = new List<object>();
        {
            var room = new CaveGodProbeRoom();
            AddChild(room);
            ActionRoom = room;
            var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;

            var harmony3 = new Harmony("ThingsCoalbellyFurnace.Suite3");
            PatchCoalbellyProbeHarmony(harmony3, patchWaits: true, includeTimingHooks: true);

            MethodInfo stokerShovelMethod = typeof(ThingsCoalbellyFurnace).GetMethod("StokerShovelMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo cinderRakeMethod = typeof(ThingsCoalbellyFurnace).GetMethod("CinderRakeMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo whistleCannonMethod = typeof(ThingsCoalbellyFurnace).GetMethod("WhistleCannonMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo pressureVentMethod = typeof(ThingsCoalbellyFurnace).GetMethod("PressureVentMove", BindingFlags.Instance | BindingFlags.NonPublic)!;

            try
            {
                foreach (FastModeType mode in new[] { FastModeType.Normal, FastModeType.Fast, FastModeType.Instant })
                {
                    var (state, furnace) = BuildCoalbellyFurnaceScenario(
                        playerCount: 1,
                        ascension: 0,
                        seed: $"coalbelly-timing-{mode}");

                    NCreature furnaceNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn")!.Instantiate<NCreature>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(furnaceNc, furnace.Creature);
                    var furnaceVis = GD.Load<PackedScene>(CoalbellyVisualsScenePath)!.Instantiate<NCreatureVisuals>();
                    typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(furnaceNc, furnaceVis);

                    ActionRoom = null;
                    nodes.Clear();
                    nodes.Add(furnaceNc);
                    room.AddChild(furnaceNc);
                    for (int f = 0; f < 3; f++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    ActionRoom = room;

                    var furnaceSprite = furnaceVis.GetNode<Node2D>("Visuals");
                    long manualMode = ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual");
                    furnaceSprite.Call("set_update_mode", manualMode);
                    ActionSprites = [furnaceSprite];

                    var furnaceAnimator = (CreatureAnimator)typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(furnaceNc)!;

                    foreach (string trig in new[]
                    {
                        CreatureAnimator.idleTrigger,
                        CreatureAnimator.attackTrigger,
                        CreatureAnimator.castTrigger,
                        CreatureAnimator.hitTrigger,
                        CreatureAnimator.deathTrigger,
                        ThingsCoalbellyFurnace.RakeDoubleTrigger,
                        ThingsCoalbellyFurnace.RakeTripleTrigger,
                        ThingsCoalbellyFurnace.WhistleCannonTrigger,
                        ThingsCoalbellyFurnace.BlowoutTrigger,
                        ThingsCoalbellyFurnace.RecloseTrigger,
                    })
                    {
                        Check(furnaceAnimator.HasTrigger(trig), $"Suite 3 ({mode}): Animator exposes trigger '{trig}'");
                    }

                    string? initialGauge = ReadCoalbellyTrackAnimName(furnaceSprite, ThingsCoalbellyFurnace.GaugeOverlayTrackId);
                    Check(initialGauge == "gauge_1",
                        $"Suite 3 ({mode}): Initial Track-1 gauge overlay is 'gauge_1' (got '{initialGauge}')");

                    SaveManager.Instance.PrefsSave.FastMode = mode;
                    await StartCoalbellyCombatAsync(state, furnace);

                    Creature playerCreature = state.PlayerCreatures[0];
                    IReadOnlyList<Creature> targets = [playerCreature];
                    var boiler = furnace.Creature.GetPower<ThingsBoilerPressurePower>()!;

                    CoalbellyTimedAttacker = furnace.Creature;
                    CoalbellyTimedBlockTarget = furnace.Creature;
                    CoalbellyTimedSprite = furnaceSprite;

                    // 3a. STOKER_SHOVEL ("attack" @ 0.48s -> Block + 2 Slag Coal -> "idle_loop")
                    {
                        furnaceAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        ActionClock = 0;
                        CoalbellyAttackCommands = 0;
                        CoalbellyHitEvents.Clear();
                        CoalbellyBlockEvents.Clear();
                        int hp0 = playerCreature.CurrentHp;
                        int blk0 = furnace.Creature.Block;

                        await (Task)stokerShovelMethod.Invoke(furnace, [targets])!;

                        Check(hp0 - playerCreature.CurrentHp == furnace.StokerShovelDamage &&
                              furnace.Creature.Block - blk0 == furnace.StokerShovelBlock &&
                              CoalbellyBlockEvents.Any(b => b.amount == furnace.StokerShovelBlock),
                            $"Suite 3 ({mode}): STOKER_SHOVEL dealt {furnace.StokerShovelDamage} dmg & +{furnace.StokerShovelBlock} Block");
                        Check(CoalbellyAttackCommands == 1 && CoalbellyHitEvents.Count == 1 &&
                              CoalbellyHitEvents[0].clip == "attack" &&
                              Math.Abs(CoalbellyHitEvents[0].time - ThingsCoalbellyFurnace.AttackContact) < 0.03f,
                            $"Suite 3 ({mode}): STOKER_SHOVEL hit at {CoalbellyHitEvents.FirstOrDefault().clip}@{CoalbellyHitEvents.FirstOrDefault().time:F3} (expected attack@{ThingsCoalbellyFurnace.AttackContact:F3})");
                        AssertCoalbellyClipCompleted(furnaceSprite, "attack", "idle_loop", $"StokerShovel/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), move = "STOKER_SHOVEL", clip = CoalbellyHitEvents[0].clip, hitTime = Math.Round(CoalbellyHitEvents[0].time, 3) });
                    }

                    // 3b. CINDER_RAKE 2-hit ("rake_double" @ 0.40s / 0.78s window -> "idle_loop")
                    {
                        boiler.SetPressureDirectForTest(1);
                        furnaceAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        ActionClock = 0;
                        CoalbellyAttackCommands = 0;
                        CoalbellyHitEvents.Clear();
                        int hp0 = playerCreature.CurrentHp;

                        await (Task)cinderRakeMethod.Invoke(furnace, [targets])!;

                        Check(hp0 - playerCreature.CurrentHp == furnace.CinderRakeDamage * ThingsCoalbellyFurnace.BaseCinderRakeHits &&
                              boiler.CurrentPressure == 2,
                            $"Suite 3 ({mode}): CINDER_RAKE (2-hit) dealt {furnace.CinderRakeDamage * 2} dmg & raised pressure 1 -> 2");
                        Check(CoalbellyAttackCommands == 1 && CoalbellyHitEvents.Count == 2 &&
                              CoalbellyHitEvents[0].clip == "rake_double" &&
                              Math.Abs(CoalbellyHitEvents[0].time - ThingsCoalbellyFurnace.RakeDoubleHit1) < 0.03f &&
                              CoalbellyHitEvents[1].clip == "rake_double" &&
                              CoalbellyHitEvents[1].time >= CoalbellyHitEvents[0].time - 0.005f,
                            $"Suite 3 ({mode}): CINDER_RAKE (2-hit) hits={string.Join(",", CoalbellyHitEvents.Select(h => $"{h.clip}@{h.time:F3}"))}");
                        AssertCoalbellyClipCompleted(furnaceSprite, "rake_double", "idle_loop", $"CinderRake2/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), move = "CINDER_RAKE_2", hits = CoalbellyHitEvents.Select(h => new { h.clip, time = Math.Round(h.time, 3) }).ToArray() });
                    }

                    // 3c. CINDER_RAKE 3-hit ("rake_triple" @ 0.36s / 0.68s / 1.00s window -> "idle_loop", clamped at 3)
                    {
                        boiler.SetPressureDirectForTest(3);
                        string? highGauge = ReadCoalbellyTrackAnimName(furnaceSprite, ThingsCoalbellyFurnace.GaugeOverlayTrackId);
                        string expectedHighGauge = $"gauge_{ThingsCoalbellyFurnace.ComputeGaugeBucket(3, 4, false)}";
                        Check(highGauge == expectedHighGauge,
                            $"Suite 3 ({mode}): Track-1 gauge at pressure 3/4 is '{expectedHighGauge}' (got '{highGauge}')");

                        furnaceAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        ActionClock = 0;
                        CoalbellyAttackCommands = 0;
                        CoalbellyHitEvents.Clear();
                        int hp0 = playerCreature.CurrentHp;

                        await (Task)cinderRakeMethod.Invoke(furnace, [targets])!;

                        Check(hp0 - playerCreature.CurrentHp == furnace.CinderRakeDamage * ThingsCoalbellyFurnace.HighPressureCinderRakeHits &&
                              boiler.CurrentPressure == 3 &&
                              !furnace.IsDoorBlownOpen,
                            $"Suite 3 ({mode}): CINDER_RAKE (3-hit) dealt {furnace.CinderRakeDamage * 3} dmg & clamped pressure at 3");
                        Check(CoalbellyAttackCommands == 1 && CoalbellyHitEvents.Count == 3 &&
                              CoalbellyHitEvents[0].clip == "rake_triple" &&
                              Math.Abs(CoalbellyHitEvents[0].time - ThingsCoalbellyFurnace.RakeTripleHit1) < 0.03f &&
                              CoalbellyHitEvents[1].clip == "rake_triple" &&
                              CoalbellyHitEvents[1].time >= CoalbellyHitEvents[0].time - 0.005f &&
                              CoalbellyHitEvents[2].clip == "rake_triple" &&
                              CoalbellyHitEvents[2].time >= CoalbellyHitEvents[1].time - 0.005f,
                            $"Suite 3 ({mode}): CINDER_RAKE (3-hit) hits={string.Join(",", CoalbellyHitEvents.Select(h => $"{h.clip}@{h.time:F3}"))}");
                        AssertCoalbellyClipCompleted(furnaceSprite, "rake_triple", "idle_loop", $"CinderRake3/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), move = "CINDER_RAKE_3", hits = CoalbellyHitEvents.Select(h => new { h.clip, time = Math.Round(h.time, 3) }).ToArray() });
                    }

                    // 3d. WHISTLE_CANNON ("whistle_cannon" @ 0.62s -> Redline +hpBonus dmg + 3 Str + 2 Slag Coal -> "idle_loop")
                    {
                        furnaceAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        ActionClock = 0;
                        CoalbellyAttackCommands = 0;
                        CoalbellyHitEvents.Clear();
                        CoalbellyPowerEvents.Clear();
                        int hp0 = playerCreature.CurrentHp;
                        int str0 = furnace.Creature.GetPowerAmount<StrengthPower>();
                        int expectedWhistleDmg = furnace.CurrentWhistleCannonDamage;

                        await (Task)whistleCannonMethod.Invoke(furnace, [targets])!;

                        Check(hp0 - playerCreature.CurrentHp == expectedWhistleDmg &&
                              furnace.Creature.GetPowerAmount<StrengthPower>() == str0 + furnace.WhistleCannonStrengthGain &&
                              CoalbellyPowerEvents.Any(p => p.power == nameof(StrengthPower)),
                            $"Suite 3 ({mode}): WHISTLE_CANNON dealt {expectedWhistleDmg} dmg & +{furnace.WhistleCannonStrengthGain} Str");
                        Check(CoalbellyAttackCommands == 1 && CoalbellyHitEvents.Count == 1 &&
                              CoalbellyHitEvents[0].clip == "whistle_cannon" &&
                              Math.Abs(CoalbellyHitEvents[0].time - ThingsCoalbellyFurnace.WhistleContact) < 0.03f,
                            $"Suite 3 ({mode}): WHISTLE_CANNON hit at {CoalbellyHitEvents.FirstOrDefault().clip}@{CoalbellyHitEvents.FirstOrDefault().time:F3} (expected whistle_cannon@{ThingsCoalbellyFurnace.WhistleContact:F3})");
                        AssertCoalbellyClipCompleted(furnaceSprite, "whistle_cannon", "idle_loop", $"WhistleCannon/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), move = "WHISTLE_CANNON", clip = CoalbellyHitEvents[0].clip, hitTime = Math.Round(CoalbellyHitEvents[0].time, 3) });
                    }

                    // 3e. blowout ("blowout" @ BlowoutSnap 0.32s -> "idle_open", Track-1 -> "gauge_0")
                    {
                        furnaceAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        await CreatureCmd.GainBlock(furnace.Creature, 20m, ValueProp.Move, null);
                        CoalbellyBlowoutSnapEvents.Clear();

                        await furnace.TriggerOverpressureBlowoutAsync(Choice);

                        var blowSnap = CoalbellyBlowoutSnapEvents.FirstOrDefault();
                        Check(furnace.IsDoorBlownOpen &&
                              furnace.Creature.Block == 0 &&
                              furnace.Creature.GetPowerAmount<VulnerablePower>() == ThingsCoalbellyFurnace.BlowoutVulnerableStacks &&
                              furnace.NextMove?.Id == ThingsCoalbellyFurnace.PressureVentMoveId,
                            $"Suite 3 ({mode}): TriggerOverpressureBlowoutAsync opened door, stripped Block & applied {ThingsCoalbellyFurnace.BlowoutVulnerableStacks} Vulnerable");
                        Check(blowSnap.clip == "blowout" &&
                              Math.Abs(blowSnap.time - ThingsCoalbellyFurnace.BlowoutSnap) < 0.03f,
                            $"Suite 3 ({mode}): blowout snapped at {blowSnap.clip}@{blowSnap.time:F3} (expected blowout@{ThingsCoalbellyFurnace.BlowoutSnap:F3})");
                        string? openGauge = ReadCoalbellyTrackAnimName(furnaceSprite, ThingsCoalbellyFurnace.GaugeOverlayTrackId);
                        Check(openGauge == "gauge_0",
                            $"Suite 3 ({mode}): Track-1 gauge snapped to 'gauge_0' on blowout (got '{openGauge}')");
                        AssertCoalbellyClipCompleted(furnaceSprite, "blowout", "idle_open", $"Blowout/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), move = "blowout", clip = blowSnap.clip, snapTime = Math.Round(blowSnap.time, 3) });
                    }

                    // 3f. Open-door hurt ("hurt_open" -> "idle_open")
                    {
                        furnaceAnimator.SetTrigger(CreatureAnimator.hitTrigger);
                        AdvanceAction(0.10);
                        string? hurtOpenName = ReadCoalbellyTrackAnimName(furnaceSprite, 0);
                        Check(hurtOpenName == "hurt_open",
                            $"Suite 3 ({mode}): Blown-open Hit trigger entered 'hurt_open' (got '{hurtOpenName}')");
                        AdvanceAction(1.50);
                        AssertCoalbellyClipCompleted(furnaceSprite, "hurt_open", "idle_open", $"HurtOpen/{mode}");
                    }

                    // 3g. reclose / PRESSURE_VENT ("reclose" @ RecloseSnap 0.42s -> resets pressure 0 -> "idle_loop")
                    {
                        furnaceAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.25);
                        CoalbellyVentResetEvents.Clear();

                        await (Task)pressureVentMethod.Invoke(furnace, [targets])!;

                        var recloseSnap = CoalbellyVentResetEvents.FirstOrDefault();
                        Check(!furnace.IsDoorBlownOpen &&
                              furnace.Creature.HasPower<ThingsBoilerPressurePower>() &&
                              boiler.CurrentPressure == 0,
                            $"Suite 3 ({mode}): PRESSURE_VENT closed door & reset pressure to 0 (retained power)");
                        Check(recloseSnap.clip == "reclose" &&
                              Math.Abs(recloseSnap.time - ThingsCoalbellyFurnace.RecloseSnap) < 0.03f,
                            $"Suite 3 ({mode}): reclose snapped at {recloseSnap.clip}@{recloseSnap.time:F3} (expected reclose@{ThingsCoalbellyFurnace.RecloseSnap:F3})");
                        AssertCoalbellyClipCompleted(furnaceSprite, "reclose", "idle_loop", $"Reclose/{mode}");
                        timingResults.Add(new { mode = mode.ToString(), move = "reclose", clip = recloseSnap.clip, snapTime = Math.Round(recloseSnap.time, 3) });
                    }

                    // 3h. Closed hurt ("hurt" -> "idle_loop") & death ("die")
                    {
                        furnaceAnimator.SetTrigger(CreatureAnimator.hitTrigger);
                        AdvanceAction(0.10);
                        string? hurtName = ReadCoalbellyTrackAnimName(furnaceSprite, 0);
                        Check(hurtName == "hurt",
                            $"Suite 3 ({mode}): Closed Hit trigger entered 'hurt' (got '{hurtName}')");
                        AdvanceAction(1.50);
                        AssertCoalbellyClipCompleted(furnaceSprite, "hurt", "idle_loop", $"Hurt/{mode}");

                        furnaceAnimator.SetTrigger(CreatureAnimator.deathTrigger);
                        AdvanceAction(0.15);
                        float dieEnd;
                        using (var dieTrack = new MegaSprite(furnaceSprite).GetAnimationState().GetCurrent(0))
                        {
                            Check(dieTrack != null && dieTrack.GetAnimationName() == "die",
                                $"Suite 3 ({mode}): Death trigger entered 'die' (got '{dieTrack?.GetAnimationName()}')");
                            dieEnd = dieTrack?.GetAnimationEnd() ?? 1.5f;
                        }
                        AdvanceAction(Math.Max(0.1, dieEnd));
                        using (var dieFinished = new MegaSprite(furnaceSprite).GetAnimationState().GetCurrent(0))
                        {
                            Check(dieFinished != null &&
                                  dieFinished.GetAnimationName() == "die" &&
                                  dieFinished.GetTrackTime() >= dieFinished.GetAnimationEnd() - 0.002f,
                                $"Suite 3 ({mode}): 'die' completed cleanly ({dieFinished?.GetTrackTime():F3}/{dieFinished?.GetAnimationEnd():F3})");
                        }
                        timingResults.Add(new { mode = mode.ToString(), move = "die", clip = "die", duration = Math.Round(dieEnd, 3) });
                    }

                    // Clean up this mode's node before resetting synthetic combat
                    nodes.Clear();
                    ActionSprites = [];
                    CoalbellyTimedAttacker = null;
                    CoalbellyTimedBlockTarget = null;
                    CoalbellyTimedSprite = null;
                    ActionRoom = null;
                    furnaceNc.QueueFree();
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
                CoalbellyTimedAttacker = null;
                CoalbellyTimedBlockTarget = null;
                CoalbellyTimedSprite = null;
                room.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                DeactivateSyntheticCombat();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        GD.Print("[CoalbellyFurnace] Suite 3 (Spine Animation Timing Parity Normal/Fast/Instant): PASS");

        File.WriteAllLines(Path.Combine(output, "checks.txt"), checks);
        File.WriteAllText(Path.Combine(output, "summary.json"),
            JsonSerializer.Serialize(new
            {
                result = "PASS",
                assertions = checks.Count,
                requiredTrack0Clips = CoalbellyRequiredTrack0Clips,
                requiredGaugeClips = CoalbellyRequiredGaugeClips,
                events = furnaceEvents,
                timing = timingResults,
            }, new JsonSerializerOptions { WriteIndented = true }));

        GD.Print($"ThingsCoalbellyFurnace action regression: PASS ({checks.Count} assertions)");
    }

    // =========================================================================
    // Shared Live Ruined Parallel-Forest Train Stage (4 Heroes + Boiler Wall)
    // =========================================================================
    private sealed class CoalbellyFurnaceLiveStage
    {
        public required SubViewport Viewport { get; init; }
        public required CaveGodProbeRoom Room { get; init; }
        public required NJourneyTrainBackground Background { get; init; }
        public required Control VfxLayer { get; init; }
        public required CombatState State { get; init; }
        public required ThingsCoalbellyFurnace Furnace { get; init; }
        public required ThingsBoilerPressurePower Boiler { get; init; }
        public required List<NCreature> AllNodes { get; init; }
        public required List<NCreature> HeroNodes { get; init; }
        public required List<(Node2D sprite, GodotObject animState, GodotObject skel)> HeroRigs { get; init; }
        public required NCreature FurnaceNode { get; init; }
        public required (Node2D sprite, GodotObject animState, GodotObject skel) FurnaceRig { get; init; }
        public required Harmony Harmony { get; init; }
        public required Action RefreshDisplays { get; init; }

        public int CurrentGaugeBucket { get; set; } = 1;
        public float TrainTime { get; set; } = 2.4f;
        public float TravelOffset { get; set; } = 0.65f;
        public float TravelSpeedFactor { get; set; } = 1.0f;
        public NJourneyTrainBackground.ParallelTrainMotionState ParallelState { get; set; } = NJourneyTrainBackground.ParallelTrainMotionState.Matching;
        public float ParallelCarPos { get; set; } = 1.25f;
        public float ParallelEffectIntensity { get; set; }
        public float AlarmStrength { get; set; }
        public float BrakeLurch { get; set; }

        public Vector2 AnchorOf(NCreature nc)
        {
            Vector2 vfxPos = nc.VfxSpawnPosition;
            return vfxPos.LengthSquared() > 1f ? vfxPos : nc.GlobalPosition + new Vector2(0f, -120f);
        }

        public void SetGaugeTrack(int bucket, float mix = 0.08f)
        {
            int clamped = Math.Clamp(bucket, 0, ThingsCoalbellyFurnace.MaxGaugeBucket);
            CurrentGaugeBucket = clamped;
            using Variant gv = FurnaceRig.animState.Call(
                "set_animation",
                $"gauge_{clamped}",
                true,
                ThingsCoalbellyFurnace.GaugeOverlayTrackId);
            gv.AsGodotObject()?.Call("set_mix_duration", mix);
        }

        public void PlayFurnaceClip(
            string clip,
            bool loop,
            string? chainLoop = null,
            int? gaugeBucket = null,
            float mix = 0.06f,
            float startTime = 0f)
        {
            bool clearedTracks = mix <= 0f;
            if (clearedTracks)
            {
                FurnaceRig.animState.Call("clear_tracks");
                FurnaceRig.skel.Call("set_to_setup_pose");
            }

            using Variant ev = FurnaceRig.animState.Call("set_animation", clip, loop, 0);
            GodotObject? track = ev.AsGodotObject();
            track?.Call("set_mix_duration", mix);
            if (startTime > 0f)
                track?.Call("set_track_time", startTime);

            if (!loop && !string.IsNullOrEmpty(chainLoop))
            {
                FurnaceRig.animState.Call("add_animation", chainLoop, 0f, true, 0);
            }

            if (clearedTracks || gaugeBucket.HasValue)
            {
                SetGaugeTrack(gaugeBucket ?? CurrentGaugeBucket, clearedTracks ? 0f : 0.08f);
            }
        }

        public void ApplyTrainBackdrop()
        {
            Background.SetParallelAutoChoreography(false);
            Background.SetDeterministicBrakeFx(AlarmStrength, BrakeLurch);
            Background.SetDeterministicParallelState(ParallelState, ParallelCarPos, ParallelEffectIntensity);
            Background.SetDeterministicState(TrainTime, TravelOffset);
        }

        public void ConfigureTrainBackdrop(
            NJourneyTrainBackground.ParallelTrainMotionState motionState,
            float carPos,
            float effectIntensity,
            float speedFactor,
            float alarmStrength = 0f,
            float brakeLurch = 0f)
        {
            ParallelState = motionState;
            ParallelCarPos = carPos;
            ParallelEffectIntensity = effectIntensity;
            TravelSpeedFactor = speedFactor;
            AlarmStrength = alarmStrength;
            BrakeLurch = brakeLurch;
            ApplyTrainBackdrop();
        }

        public void StepRigsAndVfx(float dt)
        {
            foreach (var rig in HeroRigs)
                rig.sprite.Call("update_skeleton", dt);
            FurnaceRig.sprite.Call("update_skeleton", dt);

            foreach (Node child in VfxLayer.GetChildren())
            {
                if (child is NBoilerSteamVfx fx && GodotObject.IsInstanceValid(fx))
                    fx.Advance(dt);
            }

            TrainTime += dt;
            TravelOffset += dt * NJourneyTrainBackground.BaseTravelUnitsPerSecond * MathF.Max(0f, TravelSpeedFactor);
            ApplyTrainBackdrop();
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

        public static bool TryPlayFirstAvailableHeroClip(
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
                    if (mix <= 0f)
                    {
                        rig.animState.Call("clear_tracks");
                        rig.skel.Call("set_to_setup_pose");
                    }

                    using Variant ev = rig.animState.Call("set_animation", candidate, loop, 0);
                    GodotObject? track = ev.AsGodotObject();
                    track?.Call("set_mix_duration", mix);
                    if (startTime > 0f)
                        track?.Call("set_track_time", startTime);

                    if (!loop && !string.IsNullOrEmpty(chainLoop) &&
                        skelData.Call("find_animation", chainLoop).AsGodotObject() != null)
                    {
                        rig.animState.Call("add_animation", chainLoop, 0f, true, 0);
                    }
                    return true;
                }
            }
            return false;
        }
    }

    private async Task<CoalbellyFurnaceLiveStage> CreateCoalbellyFurnaceLiveStageAsync(string tag, string seed)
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

        var (state, furnace) = BuildCoalbellyFurnaceScenario(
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

        // Mount real Ruined Parallel-Forest Train background (InitialPreset = 1 / Ruined, InitialTheme = 2 / ParallelForestTrain)
        var bg = GD.Load<PackedScene>(CoalbellyBackgroundScenePath)!.Instantiate<NJourneyTrainBackground>();
        float fitScale = 1080f / NJourneyTrainBackground.SegmentNominalHeight;
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = new Vector2(fitScale, fitScale);
        var bgLayer = GD.Load<PackedScene>(CoalbellyBgLayerAPath)!.Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>(CoalbellyFgLayerPath)!.Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);
        bg.GetNode<Control>("Foreground").ZIndex = 20;

        var allyContainer = new Control
        {
            Name = "AllyContainer",
            Position = new Vector2(960f, 540f),
            ZIndex = 10,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        room.AddChild(allyContainer);

        var enemyContainer = new Control
        {
            Name = "EnemyContainer",
            Position = Vector2.Zero,
            Size = new Vector2(1920f, 1080f),
            ZIndex = 11,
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

        // Read exact slot marker from real encounter scene (1495, 816)
        Vector2 furnacePos = new(1495f, 816f);
        {
            Node encScene = GD.Load<PackedScene>(CoalbellyEncounterScenePath)!.Instantiate();
            if (encScene.GetNodeOrNull<Marker2D>(ThingsCoalbellyFurnaceEncounter.FurnaceSlot) is { } mFurnace)
                furnacePos = mFurnace.Position;
            encScene.Free();
        }

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var harmony = new Harmony($"ThingsCoalbellyFurnace.{tag}");
        PatchCoalbellyProbeHarmony(harmony, patchWaits: false, includeTimingHooks: false);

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

        var furnaceNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn")!.Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(furnaceNc, furnace.Creature);
        var furnaceVis = GD.Load<PackedScene>(CoalbellyVisualsScenePath)!.Instantiate<NCreatureVisuals>();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(furnaceNc, furnaceVis);
        furnaceNc.Position = furnacePos;
        enemyContainer.AddChild(furnaceNc);
        nodes.Add(furnaceNc);

        for (int f = 0; f < 5; f++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        ActionRoom = room;

        await furnace.BeforeCombatStart();
        await furnace.AfterAddedToRoom();
        furnace.SetUpForCombat();
        furnace.Creature.OnSideSwitch();
        furnace.RollMove(state.PlayerCreatures);

        // Fire player turn-start hooks (e.g. Defect CrackedCore) with ActionRoom temporarily detached
        // so lightweight preview hero NOrbManagers do not crash inside AddOrbAnim before slot instantiation.
        ActionRoom = null;
        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        ActionRoom = room;

        var boiler = furnace.Creature.GetPower<ThingsBoilerPressurePower>()
            ?? throw new InvalidOperationException("ThingsCoalbellyFurnace missing innate ThingsBoilerPressurePower");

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
                CoalbellyFurnaceLiveStage.TryPlayFirstAvailableHeroClip(hRig, ["idle_loop", "idle"], loop: true, mix: 0f, startTime: i * 0.37f);
                hRig.sprite.Call("update_skeleton", 0.001f);
                heroRigs.Add(hRig);
            }
        }

        var furnaceRig = TrySetupManualRig(furnaceNc)
            ?? throw new InvalidOperationException("ThingsCoalbellyFurnace missing SpineSprite");

        var refreshValues = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        void RefreshDisplays()
        {
            foreach (NCreature nc in nodes)
            {
                if (typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(nc) is NCreatureStateDisplay disp)
                {
                    disp.Visible = true;
                    disp.Modulate = Colors.White;
                    disp.ZAsRelative = false;
                    disp.ZIndex = 30;
                    refreshValues?.Invoke(disp, null);
                }
            }
        }

        var stage = new CoalbellyFurnaceLiveStage
        {
            Viewport = viewport,
            Room = room,
            Background = bg,
            VfxLayer = vfxLayer,
            State = state,
            Furnace = furnace,
            Boiler = boiler,
            AllNodes = nodes,
            HeroNodes = heroNodes,
            HeroRigs = heroRigs,
            FurnaceNode = furnaceNc,
            FurnaceRig = furnaceRig,
            Harmony = harmony,
            RefreshDisplays = RefreshDisplays,
        };

        stage.PlayFurnaceClip("idle_loop", loop: true, gaugeBucket: 1, mix: 0f, startTime: 0.15f);
        furnaceRig.sprite.Call("update_skeleton", 0.001f);

        // Lock Parallel-Forest Train to deterministic state & bind actor ground shadows/lighting
        bg.SetProcess(false);
        bg.SetParallelAutoChoreography(false);
        bg.SetTrainSpeedGear(1, immediate: true);
        stage.ConfigureTrainBackdrop(
            NJourneyTrainBackground.ParallelTrainMotionState.Matching,
            carPos: 1.25f, // GrandPassenger centered cleanly in the open center-left breach (x ≈ 745px)
            effectIntensity: 0f,
            speedFactor: 1.0f,
            alarmStrength: 0f,
            brakeLurch: 0f);
        bg.RefreshBindingsAndApply();
        stage.ApplyTrainBackdrop();
        RefreshDisplays();

        for (int f = 0; f < 3; f++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        return stage;
    }

    private async Task DisposeCoalbellyFurnaceLiveStageAsync(CoalbellyFurnaceLiveStage stage)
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
    // LIVE 1080p PREVIEW RENDERER (--coalbelly-furnace-preview)
    // =========================================================================
    private async Task RenderCoalbellyFurnacePreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = CoalbellyFurnaceOutput(root, "preview");
        Directory.CreateDirectory(output);

        var stage = await CreateCoalbellyFurnaceLiveStageAsync("PreviewRender", "coalbelly-furnace-preview-1080p");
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

            // Still 1: 01_idle_wall_parallel_train.png
            // 4 heroes vs monumental right-half boiler wall, gauge_1, parallel GrandPassenger aligned left-center, BoilerPressure = 1
            stage.Boiler.SetPressureDirectForTest(1);
            stage.SetGaugeTrack(1, mix: 0f);
            stage.ConfigureTrainBackdrop(
                NJourneyTrainBackground.ParallelTrainMotionState.Matching,
                carPos: 1.25f,
                effectIntensity: 0f,
                speedFactor: 1.0f,
                alarmStrength: 0f,
                brakeLurch: 0f);
            await StepSecAsync(0.20f);
            using Image shot01 = await CaptureStillAsync("01_idle_wall_parallel_train.png");

            // Still 2: 02_stoker_shovel_slam.png
            // STOKER_SHOVEL impact peak (attack@0.48s, gauge_2, ShovelSlam VFX on Ironclad, Furnace gained Block!)
            stage.ClearVfx();
            await CreatureCmd.GainBlock(stage.Furnace.Creature, stage.Furnace.StokerShovelBlock, ValueProp.Move, null);
            stage.Boiler.SetPressureDirectForTest(2);
            stage.PlayFurnaceClip("attack", loop: false, chainLoop: "idle_loop", gaugeBucket: 2, mix: 0f);
            stage.ConfigureTrainBackdrop(
                NJourneyTrainBackground.ParallelTrainMotionState.Decelerating,
                carPos: 0.86f,
                effectIntensity: 0.35f,
                speedFactor: 1.35f,
                alarmStrength: 0f,
                brakeLurch: 0f);
            await StepSecAsync(0.34f);
            NBoilerSteamVfx.PlayAt(
                stage.VfxLayer,
                stage.AnchorOf(stage.HeroNodes[0]),
                modeIndex: 1, // ShovelSlam
                addImmediately: true,
                manualStepOnly: true);
            await StepSecAsync(0.08f);
            stage.State.Players[0].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[0].Creature.CurrentHp - 14));
            if (stage.HeroRigs.Count > 0)
                CoalbellyFurnaceLiveStage.TryPlayFirstAvailableHeroClip(stage.HeroRigs[0], ["hurt", "hit"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
            await StepSecAsync(0.06f); // exact 0.48s on attack
            using Image shot02 = await CaptureStillAsync("02_stoker_shovel_slam.png");

            // Still 3: 03_whistle_cannon_redline.png
            // High-pressure redline (gauge_5, red carriage alarm tint, whistle_cannon@0.62s, WhistleBlast VFX, parallel Caboose as we surge ahead!)
            stage.ClearVfx();
            if (stage.HeroRigs.Count > 0)
                CoalbellyFurnaceLiveStage.TryPlayFirstAvailableHeroClip(stage.HeroRigs[0], ["idle_loop", "idle"], loop: true, mix: 0f, startTime: 0.18f);
            stage.Boiler.SetPressureDirectForTest(stage.Furnace.MaxPressure - 1); // 6/7 red pulsing redline counter
            await PowerCmd.Apply<StrengthPower>(Choice, stage.Furnace.Creature, 2m, stage.Furnace.Creature, null, silent: true);
            stage.PlayFurnaceClip("whistle_cannon", loop: false, chainLoop: "idle_loop", gaugeBucket: 5, mix: 0f);
            stage.ConfigureTrainBackdrop(
                NJourneyTrainBackground.ParallelTrainMotionState.Decelerating,
                carPos: 0.22f, // ObservationCaboose framed left-center as our redlined boiler surges ahead
                effectIntensity: 0.88f,
                speedFactor: 2.25f,
                alarmStrength: 0.68f,
                brakeLurch: 0f);
            await StepSecAsync(0.46f);
            NBoilerSteamVfx.PlayAt(
                stage.VfxLayer,
                stage.AnchorOf(stage.HeroNodes[0]) + new Vector2(14f, -8f),
                modeIndex: 2, // WhistleBlast
                addImmediately: true,
                manualStepOnly: true);
            await StepSecAsync(0.10f);
            stage.State.Players[0].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[0].Creature.CurrentHp - 24));
            if (stage.HeroRigs.Count > 0)
                CoalbellyFurnaceLiveStage.TryPlayFirstAvailableHeroClip(stage.HeroRigs[0], ["hurt", "hit"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
            await StepSecAsync(0.06f); // exact 0.62s on whistle_cannon
            using Image shot03 = await CaptureStillAsync("03_whistle_cannon_redline.png");

            // Still 4: 04_overpressure_blowout_open.png
            // Overpressure Blowout! (blowout@0.56s wide-open grate door, Blowout steam burst VFX, Block stripped to 0, Vulnerable 2, parallel Locomotive overtaking left-center!)
            stage.ClearVfx();
            if (stage.HeroRigs.Count > 0)
                CoalbellyFurnaceLiveStage.TryPlayFirstAvailableHeroClip(stage.HeroRigs[0], ["idle_loop", "idle"], loop: true, mix: 0f, startTime: 0.30f);
            stage.Furnace.Creature.LoseBlockInternal(stage.Furnace.Creature.Block);
            SetCoalbellyDoorOpenFlag(stage.Furnace, true);
            stage.Boiler.SetPressureDirectForTest(stage.Furnace.MaxPressure);
            stage.Boiler.RefreshDisplay();
            await PowerCmd.Apply<VulnerablePower>(Choice, stage.Furnace.Creature, ThingsCoalbellyFurnace.BlowoutVulnerableStacks, stage.Furnace.Creature, null, silent: true);
            stage.PlayFurnaceClip("blowout", loop: false, chainLoop: "idle_open", gaugeBucket: 0, mix: 0f);
            stage.ConfigureTrainBackdrop(
                NJourneyTrainBackground.ParallelTrainMotionState.Accelerating,
                carPos: 5.26f, // Heavy brass-banded Locomotive roaring past left-center breach!
                effectIntensity: 0.95f,
                speedFactor: 0.35f,
                alarmStrength: 0.28f,
                brakeLurch: 0.72f);
            await StepSecAsync(0.34f);
            NBoilerSteamVfx.PlayAt(
                stage.VfxLayer,
                stage.AnchorOf(stage.FurnaceNode) + new Vector2(-100f, 45f),
                modeIndex: 3, // Blowout billowing steam & glowing slag shards
                addImmediately: true,
                manualStepOnly: true);
            await StepSecAsync(0.22f); // exact 0.56s on blowout (door swung wide open!)
            using Image shot04 = await CaptureStillAsync("04_overpressure_blowout_open.png");

            // Still 5: 05_die_door_fallen_extinguished.png
            // die@1.08s: hinged grate door torn off & flat on floor, cold dark ash, curling smoke, 死亡 HP label
            stage.ClearVfx();
            SetCoalbellyDoorOpenFlag(stage.Furnace, false);
            stage.Furnace.Creature.SetCurrentHpInternal(0);
            stage.PlayFurnaceClip("die", loop: false, chainLoop: null, gaugeBucket: 0, mix: 0f);
            stage.ConfigureTrainBackdrop(
                NJourneyTrainBackground.ParallelTrainMotionState.Accelerating,
                carPos: 4.68f,
                effectIntensity: 0.28f,
                speedFactor: 0.75f,
                alarmStrength: 0f,
                brakeLurch: 0f);
            await StepSecAsync(1.08f);
            using (await CaptureStillAsync("05_die_door_fallen_extinguished.png")) { }

            // Compose crisp 1920x1080 2x2 contact sheet of flagship stills (01..04) with 4px dark divider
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

            GD.Print($"ThingsCoalbellyFurnace preview render: PASS (5 stills + contact_sheet_2x2.png -> {output})");
        }
        finally
        {
            await DisposeCoalbellyFurnaceLiveStageAsync(stage);
        }
    }

    // =========================================================================
    // LIVE 20 FPS DUAL GIF FRAME RENDERER (--coalbelly-furnace-gif)
    // Continuous 8.00s = 160 frames @ 20 FPS (960x540)
    // =========================================================================
    private async Task RenderCoalbellyFurnaceGif()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = CoalbellyFurnaceOutput(root, "gif");
        string gifFramesDir = Path.Combine(output, "gif_frames");
        Directory.CreateDirectory(gifFramesDir);
        foreach (string old in Directory.GetFiles(gifFramesDir, "frame_*.png"))
            File.Delete(old);

        var stage = await CreateCoalbellyFurnaceLiveStageAsync("GifRender", "coalbelly-furnace-gif-showcase");
        try
        {
            const float fps = 20f;
            const float dt = 1f / fps;
            const int outW = 960;
            const int outH = 540;
            int frameIdx = 0;
            var manifest = new List<object>();

            // Start aligned beside GrandPassenger car 4 (4.12) right behind Locomotive (5)
            // so the entire 8.00s story arc scrolls continuously with zero cuts & loops seamlessly back to 4.12!
            stage.Boiler.SetPressureDirectForTest(1);
            stage.PlayFurnaceClip("idle_loop", loop: true, gaugeBucket: 1, mix: 0f, startTime: 0f);
            stage.ConfigureTrainBackdrop(
                NJourneyTrainBackground.ParallelTrainMotionState.Matching,
                carPos: 4.12f,
                effectIntensity: 0f,
                speedFactor: 1.0f,
                alarmStrength: 0f,
                brakeLurch: 0f);

            async Task RecordSegmentAsync(string segId, int frameCount, Func<int, float, Task>? onFrame = null)
            {
                for (int s = 0; s < frameCount; s++)
                {
                    float t = s * dt;
                    if (onFrame != null)
                        await onFrame(s, t);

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

            // 1. idle_breathe (1.00s = 20f): Massive wall breathing, gangway bellows pumping, Track 1 gauge_1, parallel GrandPassenger gliding alongside.
            await RecordSegmentAsync("idle_breathe", 20, (s, _) =>
            {
                float u = s / 19f;
                stage.ConfigureTrainBackdrop(
                    NJourneyTrainBackground.ParallelTrainMotionState.Matching,
                    carPos: Mathf.Lerp(4.12f, 4.22f, u),
                    effectIntensity: 0f,
                    speedFactor: 1.0f);
                return Task.CompletedTask;
            });

            // 2. stoker_shovel (1.20s = 24f): attack coal-shovel slam onto Ironclad + Block gain + gauge_1 -> gauge_2 (train accelerates slightly).
            bool shovelHitSpawned = false;
            stage.PlayFurnaceClip("attack", loop: false, chainLoop: "idle_loop", gaugeBucket: 1, mix: 0.06f);
            await RecordSegmentAsync("stoker_shovel", 24, async (s, t) =>
            {
                float u = s / 23f;
                stage.ConfigureTrainBackdrop(
                    NJourneyTrainBackground.ParallelTrainMotionState.Decelerating,
                    carPos: Mathf.Lerp(4.22f, 4.68f, u * u * (3f - 2f * u)),
                    effectIntensity: Mathf.Lerp(0.10f, 0.40f, u),
                    speedFactor: Mathf.Lerp(1.05f, 1.45f, u));

                if (!shovelHitSpawned && t >= ThingsCoalbellyFurnace.AttackContact - 0.04f)
                {
                    shovelHitSpawned = true;
                    await CreatureCmd.GainBlock(stage.Furnace.Creature, stage.Furnace.StokerShovelBlock, ValueProp.Move, null);
                    stage.Boiler.SetPressureDirectForTest(2);
                    stage.SetGaugeTrack(2, mix: 0.10f);
                    NBoilerSteamVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.HeroNodes[0]),
                        modeIndex: 1, // ShovelSlam
                        addImmediately: true,
                        manualStepOnly: true);
                    stage.State.Players[0].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[0].Creature.CurrentHp - 14));
                    if (stage.HeroRigs.Count > 0)
                        CoalbellyFurnaceLiveStage.TryPlayFirstAvailableHeroClip(stage.HeroRigs[0], ["hurt", "hit"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
                }
            });

            // 3. rake_redline (1.45s = 29f): gauge_4 -> gauge_5 redline alarm glow! rake_triple furious 3-hit barrage + parallel train falling behind!
            bool redlinePeakGauge = false;
            bool rakeHit1 = false;
            bool rakeHit2 = false;
            bool rakeHit3 = false;
            stage.Boiler.SetPressureDirectForTest(stage.Furnace.MaxPressure - 2); // 5/7 -> gauge_4
            stage.PlayFurnaceClip("rake_triple", loop: false, chainLoop: "idle_loop", gaugeBucket: 4, mix: 0.05f);
            await RecordSegmentAsync("rake_redline", 29, (s, t) =>
            {
                float u = s / 28f;
                float alarm = Mathf.Lerp(0.28f, 0.72f, Mathf.SmoothStep(0f, 0.45f, u));
                stage.ConfigureTrainBackdrop(
                    NJourneyTrainBackground.ParallelTrainMotionState.Decelerating,
                    carPos: Mathf.Lerp(4.68f, 5.32f, u),
                    effectIntensity: Mathf.Lerp(0.55f, 0.92f, u),
                    speedFactor: Mathf.Lerp(1.65f, 2.25f, u),
                    alarmStrength: alarm);

                if (!redlinePeakGauge && t >= 0.25f)
                {
                    redlinePeakGauge = true;
                    stage.Boiler.SetPressureDirectForTest(stage.Furnace.MaxPressure - 1); // 6/7 Redline!
                    stage.SetGaugeTrack(5, mix: 0.10f);
                }

                void TriggerRakeSlash(int heroIndex, int dmg)
                {
                    int safeIdx = Math.Min(heroIndex, stage.HeroNodes.Count - 1);
                    NBoilerSteamVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.HeroNodes[safeIdx]),
                        modeIndex: 1, // ShovelSlam
                        addImmediately: true,
                        manualStepOnly: true);
                    stage.State.Players[safeIdx].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[safeIdx].Creature.CurrentHp - dmg));
                    if (safeIdx < stage.HeroRigs.Count)
                        CoalbellyFurnaceLiveStage.TryPlayFirstAvailableHeroClip(stage.HeroRigs[safeIdx], ["hurt", "hit"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
                }

                if (!rakeHit1 && t >= ThingsCoalbellyFurnace.RakeTripleHit1 - 0.03f)
                {
                    rakeHit1 = true;
                    TriggerRakeSlash(0, 8);
                }
                if (!rakeHit2 && t >= ThingsCoalbellyFurnace.RakeTripleHit2 - 0.03f)
                {
                    rakeHit2 = true;
                    TriggerRakeSlash(1, 8);
                }
                if (!rakeHit3 && t >= ThingsCoalbellyFurnace.RakeTripleHit3 - 0.03f)
                {
                    rakeHit3 = true;
                    TriggerRakeSlash(0, 8);
                }

                return Task.CompletedTask;
            });

            // 4. coal_feed_and_blowout (1.45s = 29f): CoalFeed molten coal arcs from hero into furnace -> BOOM! blowout -> idle_open!
            //    Block stripped, Vulnerable 2, gauge snaps gauge_0, brake lurch shake, parallel Locomotive roars past overtaking us!
            bool coalLaunched = false;
            bool blowoutFired = false;
            await RecordSegmentAsync("coal_feed_and_blowout", 29, async (_, t) =>
            {
                if (!coalLaunched)
                {
                    coalLaunched = true;
                    if (stage.HeroRigs.Count > 2)
                        CoalbellyFurnaceLiveStage.TryPlayFirstAvailableHeroClip(stage.HeroRigs[2], ["attack", "cast", "attack_slash"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
                    NBoilerSteamVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.FurnaceNode) + new Vector2(-115f, 55f),
                        modeIndex: 0, // CoalFeed molten coal lob into grate
                        addImmediately: true,
                        manualStepOnly: true);
                }

                if (!blowoutFired && t >= 0.35f)
                {
                    blowoutFired = true;
                    stage.Furnace.Creature.LoseBlockInternal(stage.Furnace.Creature.Block);
                    SetCoalbellyDoorOpenFlag(stage.Furnace, true);
                    stage.Boiler.SetPressureDirectForTest(stage.Furnace.MaxPressure);
                    stage.Boiler.RefreshDisplay();
                    await PowerCmd.Apply<VulnerablePower>(Choice, stage.Furnace.Creature, ThingsCoalbellyFurnace.BlowoutVulnerableStacks, stage.Furnace.Creature, null, silent: true);
                    stage.PlayFurnaceClip("blowout", loop: false, chainLoop: "idle_open", gaugeBucket: 0, mix: 0.03f);
                    stage.SetGaugeTrack(0, mix: 0f);
                    NBoilerSteamVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.FurnaceNode) + new Vector2(-100f, 45f),
                        modeIndex: 3, // Blowout explosive billowing steam + slag shards
                        addImmediately: true,
                        manualStepOnly: true);
                }

                if (t < 0.35f)
                {
                    float preU = t / 0.35f;
                    stage.ConfigureTrainBackdrop(
                        NJourneyTrainBackground.ParallelTrainMotionState.Decelerating,
                        carPos: Mathf.Lerp(5.32f, 5.35f, preU),
                        effectIntensity: 0.78f,
                        speedFactor: 2.15f,
                        alarmStrength: 0.72f);
                }
                else
                {
                    float postU = Mathf.Clamp((t - 0.35f) / 1.05f, 0f, 1f);
                    float decay = MathF.Pow(1f - postU, 1.8f);
                    stage.ConfigureTrainBackdrop(
                        NJourneyTrainBackground.ParallelTrainMotionState.Accelerating,
                        carPos: Mathf.Lerp(5.35f, 4.78f, postU), // Locomotive surges RIGHTWARD overtaking us!
                        effectIntensity: 0.95f,
                        speedFactor: Mathf.Lerp(0.28f, 0.48f, postU),
                        alarmStrength: 0.65f * decay,
                        brakeLurch: 0.90f * decay);
                }
            });

            // 5. hurt_open_and_reclose (1.00s = 20f): Silent strikes exposed firebox (hurt_open swinging door clang!) -> reclose slamming heavy grate door shut!
            bool silentHitOpen = false;
            bool recloseStarted = false;
            bool recloseReset = false;
            if (stage.HeroRigs.Count > 1)
                CoalbellyFurnaceLiveStage.TryPlayFirstAvailableHeroClip(stage.HeroRigs[1], ["attack", "attack_slash"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
            await RecordSegmentAsync("hurt_open_and_reclose", 20, (s, t) =>
            {
                float u = s / 19f;
                stage.ConfigureTrainBackdrop(
                    NJourneyTrainBackground.ParallelTrainMotionState.Accelerating,
                    carPos: Mathf.Lerp(4.78f, 4.30f, u),
                    effectIntensity: Mathf.Lerp(0.65f, 0.35f, u),
                    speedFactor: Mathf.Lerp(0.50f, 0.95f, u));

                if (!silentHitOpen && t >= 0.10f)
                {
                    silentHitOpen = true;
                    stage.PlayFurnaceClip("hurt_open", loop: false, chainLoop: "idle_open", gaugeBucket: 0, mix: 0.03f);
                    stage.Furnace.Creature.SetCurrentHpInternal(Math.Max(1, stage.Furnace.Creature.MaxHp / 3));
                    NBoilerSteamVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.FurnaceNode) + new Vector2(-95f, 35f),
                        modeIndex: 1, // ShovelSlam spark impact on exposed firebox
                        addImmediately: true,
                        manualStepOnly: true);
                }
                if (!recloseStarted && t >= 0.42f)
                {
                    recloseStarted = true;
                    stage.PlayFurnaceClip("reclose", loop: false, chainLoop: "idle_loop", gaugeBucket: 0, mix: 0.04f);
                    NBoilerSteamVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.FurnaceNode) + new Vector2(-20f, -155f),
                        modeIndex: 4, // SteamVent rising relief steam
                        addImmediately: true,
                        manualStepOnly: true);
                }
                if (!recloseReset && t >= 0.80f)
                {
                    recloseReset = true;
                    SetCoalbellyDoorOpenFlag(stage.Furnace, false);
                    stage.Boiler.SetPressureDirectForTest(0);
                    stage.SetGaugeTrack(0, mix: 0f);
                }

                return Task.CompletedTask;
            });

            // 6. whistle_and_die (1.90s = 38f): whistle_cannon (0.85s capturing dramatic inflation & fire-blast peak @ 0.62s!)
            //    -> killing blow triggering die (1.05s capturing full door tear-off crash, cold ash extinguishment & curling smoke!).
            bool whistleBlastSpawned = false;
            bool dieStarted = false;
            stage.Boiler.SetPressureDirectForTest(stage.Furnace.MaxPressure - 1);
            stage.PlayFurnaceClip("whistle_cannon", loop: false, chainLoop: "idle_loop", gaugeBucket: 5, mix: 0.04f);
            await RecordSegmentAsync("whistle_and_die", 38, async (_, t) =>
            {
                if (!whistleBlastSpawned && t >= ThingsCoalbellyFurnace.WhistleContact - 0.04f)
                {
                    whistleBlastSpawned = true;
                    await PowerCmd.Apply<StrengthPower>(Choice, stage.Furnace.Creature, 2m, stage.Furnace.Creature, null, silent: true);
                    NBoilerSteamVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.HeroNodes[0]) + new Vector2(14f, -8f),
                        modeIndex: 2, // WhistleBlast
                        addImmediately: true,
                        manualStepOnly: true);
                    stage.State.Players[0].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[0].Creature.CurrentHp - 24));
                    if (stage.HeroRigs.Count > 0)
                        CoalbellyFurnaceLiveStage.TryPlayFirstAvailableHeroClip(stage.HeroRigs[0], ["hurt", "hit"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
                }

                if (!dieStarted && t >= 0.85f)
                {
                    dieStarted = true;
                    if (stage.HeroRigs.Count > 0)
                        CoalbellyFurnaceLiveStage.TryPlayFirstAvailableHeroClip(stage.HeroRigs[0], ["attack", "attack_slash"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
                    stage.Furnace.Creature.SetCurrentHpInternal(0);
                    stage.PlayFurnaceClip("die", loop: false, chainLoop: null, gaugeBucket: 0, mix: 0.03f);
                    stage.SetGaugeTrack(0, mix: 0.08f);
                    NBoilerSteamVfx.PlayAt(
                        stage.VfxLayer,
                        stage.AnchorOf(stage.FurnaceNode) + new Vector2(-30f, -120f),
                        modeIndex: 4, // Final extinguishing steam vent puff
                        addImmediately: true,
                        manualStepOnly: true);
                }

                if (t < 0.85f)
                {
                    float wU = t / 0.85f;
                    stage.ConfigureTrainBackdrop(
                        NJourneyTrainBackground.ParallelTrainMotionState.Decelerating,
                        carPos: Mathf.Lerp(4.30f, 4.58f, wU),
                        effectIntensity: Mathf.Lerp(0.30f, 0.72f, wU),
                        speedFactor: Mathf.Lerp(1.05f, 1.80f, wU),
                        alarmStrength: Mathf.Lerp(0.18f, 0.56f, wU));
                }
                else
                {
                    float dU = Mathf.Clamp((t - 0.85f) / 1.00f, 0f, 1f);
                    stage.ConfigureTrainBackdrop(
                        NJourneyTrainBackground.ParallelTrainMotionState.Accelerating,
                        carPos: Mathf.Lerp(4.58f, 4.12f, dU), // Seamless loop back to carPos 4.12!
                        effectIntensity: Mathf.Lerp(0.35f, 0.0f, dU),
                        speedFactor: Mathf.Lerp(1.30f, 0.95f, dU),
                        alarmStrength: 0.45f * MathF.Pow(1f - dU, 2.0f));
                }
            });

            Assert(frameIdx == 160, $"Expected exact 160 GIF frames (8.00s @ 20 FPS), rendered {frameIdx}");

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(new
                {
                    fps,
                    width = outW,
                    height = outH,
                    frameCount = frameIdx,
                    frames = manifest,
                }, new JsonSerializerOptions { WriteIndented = true }));

            GD.Print($"ThingsCoalbellyFurnace gif render: PASS ({frameIdx} frames -> {gifFramesDir})");
        }
        finally
        {
            await DisposeCoalbellyFurnaceLiveStageAsync(stage);
        }
    }
}
